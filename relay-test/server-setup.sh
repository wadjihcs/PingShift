#!/bin/bash
# Relay for League of Legends, for a new Ubuntu 24.04 server. The PingShift app fills in the @...@ parts and copies the
# result: paste it into the start-up script box ("Custom data", "User data" or "cloud-init") while creating the server.
# pathrelay receives the packets of up to 8 PCs over many paths and hands them to WireGuard. Every PC has its own WireGuard
# interface, addresses and keys, so nobody can get another's packets. The first place is for the PC that made this text.
# Which addresses use the relay is decided on the PC, by AllowedIPs in its tunnel, so a new Riot address needs no
# change here. The log is /root/setup.log and ends with READY.
set -euo pipefail
if [ "$(id -u)" != 0 ]; then echo "Run it with sudo."; exit 1; fi
exec > >(tee -a /root/setup.log) 2>&1

SERVER_KEY='@SERVER_KEY@'
CLIENT_PUB='@CLIENT_PUB@'
PSK='@PSK@'
RELAY_KEY='@RELAY_KEY@'
RIOT_IP=162.249.72.5          # only for the route test at the end; all 38 logged matches used it
CLIENTS=8                     # how many PCs can use the server; an unused place costs nothing
PORT=51820                    # WireGuard for the first PC, then one more for each. Reached only through pathrelay
RELAY_PORT=51900              # pathrelay, open to the internet

if [ -e /root/relay/route.txt ]; then echo "Already set up."; exit 0; fi

export DEBIAN_FRONTEND=noninteractive
apt-get -o DPkg::Lock::Timeout=300 update
apt-get -o DPkg::Lock::Timeout=300 install -y wireguard iptables mtr-tiny cargo

umask 077
mkdir -p /root/relay
base64 -d <<'SOURCE' | tar xz -C /root/relay
@SOURCE@
SOURCE
# Small servers have 1 GB of memory, and the compiler is killed without more. The swap is in fstab so a restart keeps it.
if [ -e /swap ]; then swapoff /swap || true; fi     # left over from a build that failed
fallocate -l 2G /swap
chmod 600 /swap
mkswap /swap
swapon /swap
grep -q '^/swap ' /etc/fstab || echo '/swap none swap sw 0 0' >> /etc/fstab
if ! cargo build --release --manifest-path /root/relay/Cargo.toml --target-dir /root/target > /root/relay/build.log 2>&1; then
  echo "pathrelay could not be built. The end of /root/relay/build.log:"
  tail -n 40 /root/relay/build.log
  exit 1
fi
# Only the build needs it. A running relay should never wait for a disk.
swapoff /swap
sed -i '\#^/swap #d' /etc/fstab
rm /swap
install -m 755 /root/target/release/pathrelay /usr/local/bin/pathrelay

route=$(ip -4 route get 1.1.1.1)
IFACE=$(sed -n 's/.* dev \([^ ]*\).*/\1/p' <<<"$route" | head -n1)
if [ -z "$IFACE" ]; then echo "Could not find the network interface."; exit 1; fi

echo 'net.ipv4.ip_forward=1' > /etc/sysctl.d/99-relay.conf
sysctl -q -p /etc/sysctl.d/99-relay.conf

# Keys for the other PCs, in the form of the app's own key file. Made once: a second run must not lock anybody out.
for ((n = 1; n < CLIENTS; n++)); do
  if [ ! -s /root/relay/pc$n.txt ]; then
    { echo "number=$n"; echo "client=$(wg genkey)"; echo "server=$(wg genkey)"; echo "shared=$(wg genpsk)"
      echo "relay=$(od -An -N16 -tx1 /dev/urandom | tr -d ' \n')"; } > /root/relay/pc.new
    mv /root/relay/pc.new /root/relay/pc$n.txt
  fi
done

echo "listen 0.0.0.0:$RELAY_PORT" > /root/relay/clients.new
for ((n = 0; n < CLIENTS; n++)); do
  server_key=$SERVER_KEY client_pub=$CLIENT_PUB psk=$PSK token=$RELAY_KEY
  if [ $n != 0 ]; then
    value() { sed -n "s/^$1=//p" /root/relay/pc$n.txt; }
    server_key=$(value server) client_pub=$(value client | wg pubkey) psk=$(value shared) token=$(value relay)
  fi
  echo "client $token 127.0.0.1:$((PORT + n))" >> /root/relay/clients.new
  cat > /etc/wireguard/wg$n.conf <<EOF
[Interface]
Address = 10.66.$n.1/24
ListenPort = $((PORT + n))
MTU = 1360
PrivateKey = $server_key
# Lets the PC ping this server through the tunnel. Some images, like Oracle's, reject everything but SSH, and a working
# tunnel would look dead.
PostUp = iptables -I INPUT -i wg$n -p icmp -j ACCEPT
PostDown = iptables -D INPUT -i wg$n -p icmp -j ACCEPT
# Replies find their way back by themselves: the address of each PC belongs to one interface only.
PostUp = iptables -I FORWARD -i wg$n -o $IFACE -s 10.66.$n.2 -j ACCEPT
PostUp = iptables -t nat -A POSTROUTING -s 10.66.$n.2 -o $IFACE -j MASQUERADE
PostDown = iptables -D FORWARD -i wg$n -o $IFACE -s 10.66.$n.2 -j ACCEPT
PostDown = iptables -t nat -D POSTROUTING -s 10.66.$n.2 -o $IFACE -j MASQUERADE

[Peer]
PublicKey = $client_pub
PresharedKey = $psk
AllowedIPs = 10.66.$n.2/32
EOF
done
# A second run keeps the list as it is, so a PC that was taken off stays off.
if [ -s /root/relay/clients.conf ]; then rm /root/relay/clients.new; else mv /root/relay/clients.new /root/relay/clients.conf; fi

# Private networks and the addresses where clouds keep a server's own settings. This text, with everybody's keys, can be
# read there.
PRIVATE=10.0.0.0/8,172.16.0.0/12,192.168.0.0/16,100.64.0.0/10,169.254.0.0/16,168.63.129.16
cat > /etc/systemd/system/pathrelay.service <<EOF
[Unit]
After=network-online.target
Wants=network-online.target

[Service]
# Copied for each start and reload. LoadCredential would keep the old list on a reload: Ubuntu 24.04 only reads it at a start.
# Only the service can enter this folder.
RuntimeDirectory=pathrelay
RuntimeDirectoryMode=0700
ExecStartPre=+/usr/bin/install -m 444 /root/relay/clients.conf /run/pathrelay/clients.conf
# Oracle's images reject everything but SSH in iptables, so the port is opened while the relay runs.
ExecStartPre=+/usr/sbin/iptables -I INPUT -p udp --dport $RELAY_PORT -j ACCEPT
# The rules for all interfaces together. They are here and not in one interface's file, because restarting that one would
# move them above the rules of the others and cut everybody off.
ExecStartPre=+/usr/sbin/iptables -A FORWARD -i wg+ -j DROP
ExecStartPre=+/usr/sbin/iptables -I FORWARD -i $IFACE -o wg+ -m conntrack --ctstate RELATED,ESTABLISHED -j ACCEPT
ExecStartPre=+/usr/sbin/iptables -t mangle -A FORWARD -i wg+ -d $PRIVATE -j DROP
ExecStopPost=-+/usr/sbin/iptables -D INPUT -p udp --dport $RELAY_PORT -j ACCEPT
ExecStopPost=-+/usr/sbin/iptables -D FORWARD -i wg+ -j DROP
ExecStopPost=-+/usr/sbin/iptables -D FORWARD -i $IFACE -o wg+ -m conntrack --ctstate RELATED,ESTABLISHED -j ACCEPT
ExecStopPost=-+/usr/sbin/iptables -t mangle -D FORWARD -i wg+ -d $PRIVATE -j DROP
ExecStart=/usr/local/bin/pathrelay server /run/pathrelay/clients.conf
ExecReload=+/usr/bin/install -m 444 /root/relay/clients.conf /run/pathrelay/clients.conf
ExecReload=/bin/kill -HUP \$MAINPID
DynamicUser=yes
NoNewPrivileges=yes
Restart=always
RestartSec=1

[Install]
WantedBy=multi-user.target
EOF

# Some images use ufw. This only adds a rule; it never enables ufw.
if command -v ufw >/dev/null; then ufw allow "$RELAY_PORT/udp"; fi
systemctl daemon-reload
for ((n = 0; n < CLIENTS; n++)); do systemctl enable --now wg-quick@wg$n; done
systemctl enable --now pathrelay
sleep 2
systemctl is-active --quiet pathrelay || { journalctl -u pathrelay -n 20 --no-pager; exit 1; }

# How the server itself reaches Riot. The match server does not answer pings, so the last visible hop is the guide.
mtr -n -r -w -c 60 "$RIOT_IP" > /root/relay/route.txt || echo "mtr failed" > /root/relay/route.txt
echo "READY"

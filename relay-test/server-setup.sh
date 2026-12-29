#!/bin/bash
# Relay for League of Legends, for a new Ubuntu 24.04 server. The PingShift app fills in the @...@ parts and copies the
# result: paste it into the start-up script box ("Custom data", "User data" or "cloud-init") while creating the server.
# pathrelay receives the client's packets over many paths and hands them to WireGuard, which forwards one client.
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
PORT=51820                    # WireGuard, reached only through pathrelay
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
printf %s "$RELAY_KEY" > /root/relay/relay.key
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

cat > /etc/wireguard/wg0.conf <<EOF
[Interface]
Address = 10.66.0.1/24
ListenPort = $PORT
MTU = 1360
PrivateKey = $SERVER_KEY
# Lets the PC ping this server through the tunnel. Some images, like Oracle's, reject everything but SSH, and a working
# tunnel would look dead.
PostUp = iptables -I INPUT -i wg0 -p icmp -j ACCEPT
PostDown = iptables -D INPUT -i wg0 -p icmp -j ACCEPT
# Inserted at the top, so the last line here is checked first.
PostUp = iptables -I FORWARD -i wg0 -j DROP
PostUp = iptables -I FORWARD -i $IFACE -o wg0 -m conntrack --ctstate RELATED,ESTABLISHED -j ACCEPT
PostUp = iptables -I FORWARD -i wg0 -o $IFACE -s 10.66.0.2 -j ACCEPT
PostUp = iptables -t nat -A POSTROUTING -s 10.66.0.2 -o $IFACE -j MASQUERADE
PostDown = iptables -D FORWARD -i wg0 -j DROP
PostDown = iptables -D FORWARD -i $IFACE -o wg0 -m conntrack --ctstate RELATED,ESTABLISHED -j ACCEPT
PostDown = iptables -D FORWARD -i wg0 -o $IFACE -s 10.66.0.2 -j ACCEPT
PostDown = iptables -t nat -D POSTROUTING -s 10.66.0.2 -o $IFACE -j MASQUERADE

[Peer]
PublicKey = $CLIENT_PUB
PresharedKey = $PSK
AllowedIPs = 10.66.0.2/32
EOF

cat > /etc/systemd/system/pathrelay.service <<EOF
[Unit]
After=network-online.target wg-quick@wg0.service
Wants=network-online.target

[Service]
LoadCredential=key:/root/relay/relay.key
# Oracle's images reject everything but SSH in iptables, so the port is opened while the relay runs.
ExecStartPre=+/usr/sbin/iptables -I INPUT -p udp --dport $RELAY_PORT -j ACCEPT
ExecStopPost=+/usr/sbin/iptables -D INPUT -p udp --dport $RELAY_PORT -j ACCEPT
ExecStart=/usr/local/bin/pathrelay server 0.0.0.0:$RELAY_PORT 127.0.0.1:$PORT \${CREDENTIALS_DIRECTORY}/key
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
systemctl enable --now wg-quick@wg0 pathrelay
sleep 2
systemctl is-active --quiet pathrelay || { journalctl -u pathrelay -n 20 --no-pager; exit 1; }

# How the server itself reaches Riot. The match server does not answer pings, so the last visible hop is the guide.
mtr -n -r -w -c 60 "$RIOT_IP" > /root/relay/route.txt || echo "mtr failed" > /root/relay/route.txt
echo "READY"

#!/bin/bash
# Test relay for League of Legends. Runs once as root on a new Ubuntu 24.04 server.
# pathrelay receives the client's packets over many paths and hands them to WireGuard, which forwards one client
# to Riot's match server network and nowhere else. Needs pathrelay's src and Cargo.toml in the same folder as this script.
# Works on a plain server (as root) and on Oracle Cloud (sudo bash server-setup.sh as user ubuntu).
# Results in the folder "client" next to this script: league.conf (import into WireGuard), relay.key, route.txt (server to Riot).
set -euo pipefail
if [ "$(id -u)" != 0 ]; then echo "Run it with sudo."; exit 1; fi
HERE=$(cd "$(dirname "$0")" && pwd)
OWNER=$(stat -c %U "$HERE")
exec > >(tee -a /root/setup.log) 2>&1

RIOT_NET=162.249.72.0/24      # all 38 logged matches used 162.249.72.5
RIOT_IP=162.249.72.5
PORT=51820                    # WireGuard, reached only through pathrelay
RELAY_PORT=51900              # pathrelay, open to the internet

if [ -e /root/client/route.txt ]; then echo "Already set up."; exit 0; fi
if [ ! -f "$HERE/Cargo.toml" ]; then echo "Copy src and Cargo.toml next to this script first."; exit 1; fi

export DEBIAN_FRONTEND=noninteractive
apt-get -o DPkg::Lock::Timeout=300 update
apt-get -o DPkg::Lock::Timeout=300 install -y wireguard iptables mtr-tiny cargo

cargo build --release --manifest-path "$HERE/Cargo.toml" --target-dir /root/target
install -m 755 /root/target/release/pathrelay /usr/local/bin/pathrelay

route=$(ip -4 route get 1.1.1.1)
IFACE=$(sed -n 's/.* dev \([^ ]*\).*/\1/p' <<<"$route" | head -n1)
if [ -z "$IFACE" ]; then echo "Could not find the network interface."; exit 1; fi

# The keys are made here and stay out of chat and out of the project folder.
umask 077
mkdir -p /root/client
od -An -N16 -tx1 /dev/urandom | tr -d ' \n' > /root/client/relay.key
server_key=$(wg genkey); client_key=$(wg genkey); psk=$(wg genpsk)
server_pub=$(wg pubkey <<<"$server_key"); client_pub=$(wg pubkey <<<"$client_key")

echo 'net.ipv4.ip_forward=1' > /etc/sysctl.d/99-relay.conf
sysctl -q -p /etc/sysctl.d/99-relay.conf

cat > /etc/wireguard/wg0.conf <<EOF
[Interface]
Address = 10.66.0.1/24
ListenPort = $PORT
MTU = 1360
PrivateKey = $server_key
# Inserted at the top, so the last line here is checked first.
PostUp = iptables -I FORWARD -i wg0 -j DROP
PostUp = iptables -I FORWARD -i $IFACE -o wg0 -m conntrack --ctstate RELATED,ESTABLISHED -j ACCEPT
PostUp = iptables -I FORWARD -i wg0 -o $IFACE -s 10.66.0.2 -d $RIOT_NET -j ACCEPT
PostUp = iptables -t nat -A POSTROUTING -s 10.66.0.2 -d $RIOT_NET -o $IFACE -j MASQUERADE
PostDown = iptables -D FORWARD -i wg0 -j DROP
PostDown = iptables -D FORWARD -i $IFACE -o wg0 -m conntrack --ctstate RELATED,ESTABLISHED -j ACCEPT
PostDown = iptables -D FORWARD -i wg0 -o $IFACE -s 10.66.0.2 -d $RIOT_NET -j ACCEPT
PostDown = iptables -t nat -D POSTROUTING -s 10.66.0.2 -d $RIOT_NET -o $IFACE -j MASQUERADE

[Peer]
PublicKey = $client_pub
PresharedKey = $psk
AllowedIPs = 10.66.0.2/32
EOF

# Only the relay and Riot's network use the tunnel. Everything else keeps its normal route.
cat > /root/client/league.conf <<EOF
[Interface]
PrivateKey = $client_key
Address = 10.66.0.2/32
MTU = 1360

[Peer]
PublicKey = $server_pub
PresharedKey = $psk
Endpoint = 127.0.0.1:51821
AllowedIPs = 10.66.0.1/32, $RIOT_NET
PersistentKeepalive = 25
EOF

cat > /etc/systemd/system/pathrelay.service <<EOF
[Unit]
After=network-online.target wg-quick@wg0.service
Wants=network-online.target

[Service]
LoadCredential=key:/root/client/relay.key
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
mtr -n -r -w -c 60 "$RIOT_IP" > /root/client/route.txt || echo "mtr failed" > /root/client/route.txt
if [ "$HERE" != /root ]; then
  rm -rf "$HERE/client"
  cp -r /root/client "$HERE/client"
  chown -R "$OWNER" "$HERE/client"
fi
echo "READY"

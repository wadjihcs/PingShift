#!/bin/bash
# Test relay for League of Legends. Runs once as root on a new Ubuntu 24.04 server.
# It forwards one WireGuard client to Riot's match server network and nowhere else.
# Results on the server: /root/league.conf (import into WireGuard), /root/route.txt (server to Riot).
set -euo pipefail
exec > >(tee -a /root/setup.log) 2>&1

RIOT_NET=162.249.72.0/24      # all 38 logged matches used 162.249.72.5
RIOT_IP=162.249.72.5
PORT=51820

if [ -e /etc/wireguard/wg0.conf ]; then echo "Already set up."; exit 0; fi

export DEBIAN_FRONTEND=noninteractive
apt-get -o DPkg::Lock::Timeout=300 update
apt-get -o DPkg::Lock::Timeout=300 install -y wireguard iptables mtr-tiny

route=$(ip -4 route get 1.1.1.1)
IFACE=$(sed -n 's/.* dev \([^ ]*\).*/\1/p' <<<"$route" | head -n1)
PUBLIC_IP=$(sed -n 's/.* src \([^ ]*\).*/\1/p' <<<"$route" | head -n1)
if [ -z "$IFACE" ] || [ -z "$PUBLIC_IP" ]; then echo "Could not find the network interface or address."; exit 1; fi

# The keys are made here and stay out of chat and out of the project folder.
umask 077
server_key=$(wg genkey); client_key=$(wg genkey); psk=$(wg genpsk)
server_pub=$(wg pubkey <<<"$server_key"); client_pub=$(wg pubkey <<<"$client_key")

echo 'net.ipv4.ip_forward=1' > /etc/sysctl.d/99-relay.conf
sysctl -q -p /etc/sysctl.d/99-relay.conf

cat > /etc/wireguard/wg0.conf <<EOF
[Interface]
Address = 10.66.0.1/24
ListenPort = $PORT
MTU = 1380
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
cat > /root/league.conf <<EOF
[Interface]
PrivateKey = $client_key
Address = 10.66.0.2/32
MTU = 1380

[Peer]
PublicKey = $server_pub
PresharedKey = $psk
Endpoint = $PUBLIC_IP:$PORT
AllowedIPs = 10.66.0.1/32, $RIOT_NET
PersistentKeepalive = 25
EOF

# Vultr's Ubuntu images block everything but SSH by default. This only adds a rule; it never enables ufw.
if command -v ufw >/dev/null; then ufw allow "$PORT/udp"; fi
systemctl enable --now wg-quick@wg0

# How the server itself reaches Riot. The match server does not answer pings, so the last visible hop is the guide.
mtr -n -r -w -c 60 "$RIOT_IP" > /root/route.txt || echo "mtr failed" > /root/route.txt
echo "READY"

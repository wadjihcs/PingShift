#!/bin/bash
# Relay for League of Legends, for an Ubuntu 24.04 server. The Skippr app fills in the @...@ parts:
#   Skippr.exe --server-setup FILE    for a new server: paste it into the start-up script box ("Custom data", "User data"
#                                        or "cloud-init") while creating it. It holds this PC's key.
#   Skippr.exe --server-update FILE   for a server that is already set up. It holds no key: the server's own ones stay.
# The server decrypts the packets of up to 8 PCs and passes them to Riot from ordinary sockets. It forwards nothing else, and
# pathrelay runs without any special rights. Every PC has its own key. The first place is for the PC that made this text.
# The log is /root/setup.log and ends with READY.
set -euo pipefail
if [ "$(id -u)" != 0 ]; then echo "Run it with sudo."; exit 1; fi
exec > >(tee -a /root/setup.log) 2>&1

KEY='@KEY@'
CLIENTS=8                     # how many PCs can use the server; an unused place costs nothing
RELAY_PORT=51900              # open to the internet
DETOUR='@DETOUR@'             # the database that leads around a slow direct way; empty for none

DIR=/root/relay
umask 077
mkdir -p $DIR
if [ -z "$KEY" ]; then
  KEY=$(sed -n '1,/^client /s/^client \([0-9a-f]\{64\}\)$/\1/p' $DIR/clients.conf 2>/dev/null || true)
  # A server from the time with WireGuard. The first PC's key is one of the keys it already shares with this server.
  if [ -z "$KEY" ] && [ -f /etc/wireguard/wg0.conf ]; then
    KEY=$(sed -n 's/^PresharedKey = //p' /etc/wireguard/wg0.conf | base64 -d | od -An -v -tx1 | tr -d ' \n')
  fi
fi
if ! [[ $KEY =~ ^[0-9a-f]{64}$ ]]; then echo "This server has no key yet. Use the text from --server-setup."; exit 1; fi

if ! command -v cargo >/dev/null; then
  export DEBIAN_FRONTEND=noninteractive
  apt-get -o DPkg::Lock::Timeout=300 update
  apt-get -o DPkg::Lock::Timeout=300 install -y --no-install-recommends cargo
fi

rm -rf $DIR/source
mkdir $DIR/source
base64 -d <<'SOURCE' | tar xz -C $DIR/source
@SOURCE@
SOURCE
# Small servers have 1 GB of memory, and the compiler is killed without more. The swap is in fstab so a restart keeps it.
if [ -e /swap ]; then swapoff /swap || true; fi     # left over from a build that failed
fallocate -l 2G /swap
chmod 600 /swap
mkswap /swap
swapon /swap
grep -q '^/swap ' /etc/fstab || echo '/swap none swap sw 0 0' >> /etc/fstab
if ! cargo build --release --manifest-path $DIR/source/Cargo.toml --target-dir /root/target > $DIR/build.log 2>&1; then
  echo "pathrelay could not be built. The end of $DIR/build.log:"
  tail -n 40 $DIR/build.log
  exit 1
fi
# Only the build needs it. A running relay should never wait for a disk.
swapoff /swap
sed -i '\#^/swap #d' /etc/fstab
rm /swap

# The first PC's key in the form of the app's own key file, in case that PC ever loses it.
if [ ! -s $DIR/pc0.txt ]; then
  { echo "number=0"; echo "shared=$(printf "$(sed 's/../\\x&/g' <<< "$KEY")" | base64 -w0)"; } > $DIR/pc.new
  mv $DIR/pc.new $DIR/pc0.txt
fi
# Keys for the other PCs, in the same form. Made once: a second run must not lock anybody out.
for ((n = 1; n < CLIENTS; n++)); do
  if [ ! -s $DIR/pc$n.txt ]; then
    { echo "number=$n"; echo "shared=$(head -c 32 /dev/urandom | base64 -w0)"; } > $DIR/pc.new
    mv $DIR/pc.new $DIR/pc$n.txt
  fi
done
# A second run keeps the list as it is, so a PC that was taken off stays off. Lists with addresses are from the time with WireGuard.
if [ ! -s $DIR/clients.conf ] || grep -q '^client .*:' $DIR/clients.conf; then
  { echo "listen 0.0.0.0:$RELAY_PORT"
    echo "client $KEY"
    for ((n = 1; n < CLIENTS; n++)); do
      echo "client $(sed -n 's/^shared=//p' $DIR/pc$n.txt | base64 -d | od -An -v -tx1 | tr -d ' \n')"
    done; } > $DIR/clients.new
  mv $DIR/clients.new $DIR/clients.conf
fi

systemctl stop pathrelay 2>/dev/null || true
if ls /etc/wireguard/wg[0-7].conf >/dev/null 2>&1; then
  for conf in /etc/wireguard/wg[0-7].conf; do systemctl disable --now wg-quick@"$(basename "$conf" .conf)" || true; done
  rm -f /etc/wireguard/wg[0-7].conf /etc/sysctl.d/99-relay.conf
  sysctl -q -w net.ipv4.ip_forward=0
fi
install -m 755 /root/target/release/pathrelay /usr/local/bin/pathrelay

cat > /etc/systemd/system/pathrelay.service <<EOF
[Unit]
After=network-online.target
Wants=network-online.target

[Service]
# Copied for each start and reload. LoadCredential would keep the old list on a reload: Ubuntu 24.04 only reads it at a start.
# Only the service can enter this folder.
RuntimeDirectory=pathrelay
RuntimeDirectoryMode=0700
ExecStartPre=+/usr/bin/install -m 444 $DIR/clients.conf /run/pathrelay/clients.conf
# Oracle's images reject everything but SSH in iptables, so the port is opened while the relay runs. Others may have no iptables.
ExecStartPre=-+/usr/sbin/iptables -I INPUT -p udp --dport $RELAY_PORT -j ACCEPT
ExecStopPost=-+/usr/sbin/iptables -D INPUT -p udp --dport $RELAY_PORT -j ACCEPT
ExecStart=/usr/local/bin/pathrelay server /run/pathrelay/clients.conf
ExecReload=+/usr/bin/install -m 444 $DIR/clients.conf /run/pathrelay/clients.conf
ExecReload=/bin/kill -HUP \$MAINPID
# No rights at all: it can't see anybody's files or change anything outside its own folder.
DynamicUser=yes
NoNewPrivileges=yes
CapabilityBoundingSet=
ProtectSystem=strict
ProtectHome=yes
PrivateDevices=yes
RestrictAddressFamilies=AF_INET AF_INET6
# Runs before everything else that waits, so a busy moment on the server doesn't become lag.
Nice=-10
Restart=always
RestartSec=1

[Install]
WantedBy=multi-user.target
EOF

# Some images use ufw. This only adds a rule; it never enables ufw.
if command -v ufw >/dev/null; then ufw allow "$RELAY_PORT/udp"; fi
systemctl daemon-reload
systemctl enable pathrelay
systemctl restart pathrelay
sleep 2
systemctl is-active --quiet pathrelay || { journalctl -u pathrelay -n 20 --no-pager; exit 1; }

# The detour. It only learns names that are made from the keys, never a key.
if [ -n "$DETOUR" ]; then
  install -d -m 755 /usr/local/lib/skippr
  install -m 644 $DIR/source/detour.py /usr/local/lib/skippr/detour.py
  cat > /etc/systemd/system/skippr-detour.service <<EOF
[Unit]
After=network-online.target pathrelay.service
Wants=network-online.target

[Service]
RuntimeDirectory=skippr-detour
ExecStartPre=+/bin/sh -c 'umask 022; /usr/bin/python3 /usr/local/lib/skippr/detour.py rooms $DIR/clients.conf > /run/skippr-detour/rooms'
ExecStart=/usr/bin/python3 /usr/local/lib/skippr/detour.py run $DETOUR /run/skippr-detour/rooms
DynamicUser=yes
NoNewPrivileges=yes
CapabilityBoundingSet=
ProtectSystem=strict
ProtectHome=yes
PrivateDevices=yes
RestrictAddressFamilies=AF_INET AF_INET6 AF_UNIX
Nice=-10
Restart=always
RestartSec=2

[Install]
WantedBy=multi-user.target
EOF
  systemctl daemon-reload
  systemctl enable skippr-detour
  systemctl restart skippr-detour
  sleep 4
  # The relay works without it, so a detour that fails is only reported.
  journalctl -u skippr-detour -n 6 --no-pager -o cat
fi
echo "READY"

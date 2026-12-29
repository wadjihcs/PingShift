# Turns one player's relay on: the real client, then real WireGuard with the app's own file.
tr -d '\r' < /lab/pc$1.conf > /etc/wireguard/league.conf; cp /lab/pathrelay /usr/local/bin/pathrelay; chmod +x /usr/local/bin/pathrelay
nohup pathrelay client --lines 162.249.72.10:51900 /lab/pc$1.key > /tmp/relay.log 2>&1 &
sleep 2; wg-quick up league > /tmp/wg.log 2>&1 || cat /tmp/wg.log
sleep 1; wg show league | grep -E 'handshake|transfer'; ping -c 3 -i 0.3 -W 1 10.66.$1.1 | grep -E 'received'; tail -1 /tmp/relay.log | cut -c1-90

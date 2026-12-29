# Your own relay

`pathrelay` keeps 16 connections open to a server abroad, measures all of them four times a second, and sends League's
traffic over the best two at once. WireGuard encrypts the traffic and drops the extra copies.
Only traffic to Riot's match servers uses it: 162.249.72.0/24, or the exact server once a match is running. The router is not touched.

You need a server outside the country: your PC cannot leave the congested links without something on the other side.

Whoever plays only presses the power button. Steps 1 and 2 are done once, by whoever adds the server.

## 1. Create the server (once)

1. Run `app\PingShift.exe --server-setup FILE`. It writes the text that sets up a server, with the keys the app made. The text
   holds the server's keys: don't share it, and delete it afterwards.
2. Create an **Ubuntu Server 24.04** machine with a public IPv4 address, outside the country. On Oracle, the shape must be
   **Ampere A1 (ARM)**, not the AMD micro: that one has 1 GB of memory, too little to build the relay comfortably.
3. Paste the text into the start-up script box. Azure calls it **Custom data** (on the **Advanced** page); others say "User data" or
   "cloud-init". It only runs when the server is created. On an existing server, run it with `sudo bash FILE`.
4. In the server's network settings, allow incoming **UDP port 51900** from anywhere.
5. Wait about 10 minutes. The log on the server is `/root/setup.log`, and ends with READY.

## 2. Build the server into the app (once)

Write its address and city into `app\server.txt`, as one line: `203.0.113.7 Madrid`. Restart the app. The file stays off GitHub.

### Add another PC (up to 8 in all)

The server has 8 places. Place 0 belongs to the PC that made the text in step 1. The server made the keys for places 1 to 7
itself, and every place has its own keys, addresses and interface. Never copy the first PC's keys to another PC: the two would
keep throwing each other out.

1. On the server, run `sudo cat /root/relay/pc1.txt`. The next PC gets `pc2.txt`, and so on. It holds keys, so send it privately.
2. On the new PC, save that text as `%LOCALAPPDATA%\PingShift\keys.txt` **before** opening PingShift for the first time.
3. Copy the whole `app` folder to it, with `server.txt`.

To take a PC off, put a `#` before its `client` line in `/root/relay/clients.conf` and run `sudo systemctl reload pathrelay`. The
first line belongs to place 0, the second to place 1. A reload keeps everybody else connected, but do it between matches anyway.
Restarting pathrelay instead cuts everybody off for a moment.

Only give a place to people you trust. The server passes on whatever their PC sends, so they could use it as a normal VPN, and
their traffic would carry your server's address.

## 3. Use it

1. Turn off ShadowPing and Cloudflare. Only one can carry the game.
2. Press the power button before champion select, and again when you finish.

The first time, Windows asks for permission once: the app installs WireGuard and its own tunnel. After that, on and off ask
nothing. I found no official Riot statement about WireGuard and Vanguard. It is your account, so this is your decision.

The app shows League's ping, jitter and packet loss during any match, even without a server. Closing the window leaves it
in the tray, next to the clock. Right-click the icon to quit. If the server stops answering, the app switches the relay off
by itself, says so, and your normal connection is back.

If your internet provider gives you a new address while you play, the app switches the relay off. Wait a minute before you turn it
on again: the relay's key belongs to one address, until that address has been silent for a minute.

To rebuild the app: `cargo build --release` in `pathrelay`, then `desktop\build.ps1`.

## 4. Test it before a real match

Use the Practice Tool: switching the relay can disconnect the game for a moment.

1. Start `relay-test/log-relay.ps1 -Relay RELAY_IP`.
2. Play 3 minutes with the relay off, 3 minutes on, then repeat both. Do it in the evening, when it lags.
3. Run `python relay-test/compare.py <the log>`.

**Pass:** p95 ping at least 15 ms lower through the relay, or clearly less packet loss.

## 5. Later: a second server

Only after one server passes step 4. The user asked for it: another city and another provider, with every packet sent
through both and the first copy used, and automatic failover.

- Both servers can receive the game's packets, but one of them must talk to Riot: League expects a match to come from a
  single address. The second server passes its copies to the first.
- That covers bad paths to one server. If the server that talks to Riot fails, the game has to reconnect through the other.

## 6. Undo

Turn the relay off in the app, switch off "Open when Windows starts" in its settings, run
`wireguard /uninstalltunnelservice league` as administrator, uninstall WireGuard, delete `C:\Program Files\PingShift`,
`%LOCALAPPDATA%\PingShift` and the desktop shortcut, and **destroy** the server.
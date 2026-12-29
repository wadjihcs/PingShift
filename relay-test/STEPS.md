# Your own relay

`pathrelay` keeps 16 connections open to a server abroad, measures all of them four times a second, and sends League's
traffic over the best two at once. WireGuard encrypts the traffic and drops the extra copies.
Only traffic to Riot's match network (162.249.72.0/24) uses it. The router is not touched.

You need a server outside the country: your PC cannot leave the congested links without something on the other side.

## 1. Set up the PC (you)

1. Open PingShift, go to **Relay** and press **Install** next to WireGuard. Don't import anything into WireGuard.
2. Press **Copy** next to Server setup. The app has made all keys itself. The text holds your server's keys: don't share it.

I found no official Riot statement about WireGuard and Vanguard. It is your account, so this is your decision.

## 2. Create the server

Azure for Students, if your university email is accepted: 100 dollars of credit and no card. The regions differ per account.

1. Create an **Ubuntu Server 24.04** virtual machine with a public IPv4 address.
2. On the **Advanced** page, paste the copied text into **Custom data**. Other providers call it "User data" or "cloud-init".
3. In the server's network settings, allow incoming **UDP port 51900** from anywhere.
4. Create it and wait about 10 minutes. The log on the server is `/root/setup.log`, and ends with READY.

Custom data only runs when the server is created. On a server that already exists, save the text as a file and run it
with `sudo bash`.

## 3. Connect the app

On the **Relay** page, type the server's public address into **Server address** and pick its city. That's the last step.

## 4. Use it

1. Turn off ShadowPing and Cloudflare. Only one can carry the game.
2. Press the big power button on the **Dashboard** before champion select, and allow the Windows permission prompt. Press it
   again when you finish.

The app shows League's ping, jitter and packet loss during any match, even without a server. Closing the window leaves it
in the tray, next to the clock. Right-click the icon to quit. If the server stops answering, the app says so. Turn the
relay off to go back to your normal connection.

To rebuild the app: `cargo build --release` in `pathrelay`, then `desktop\build.ps1`.

## 5. Test it before a real match

Use the Practice Tool: switching the relay can disconnect the game for a moment.

1. Claude starts `relay-test/log-relay.ps1 -Relay RELAY_IP`.
2. Play 3 minutes with the relay off, 3 minutes on, then repeat both. Do it in the evening, when it lags.
3. Claude runs `python relay-test/compare.py <the log>`.

**Pass:** p95 ping at least 15 ms lower through the relay, or clearly less packet loss.

## 6. Later: a second server

Only after one server passes step 5. The user asked for it: another city and another provider, with every packet sent
through both and the first copy used, and automatic failover.

- Both servers can receive the game's packets, but one of them must talk to Riot: League expects a match to come from a
  single address. The second server passes its copies to the first.
- That covers bad paths to one server. If the server that talks to Riot fails, the game has to reconnect through the other.

## 7. Undo

Turn the relay off in the app, switch off "Open when Windows starts" in its settings, uninstall WireGuard, delete
`%LOCALAPPDATA%\PingShift` and the desktop shortcut, and **destroy** the server.
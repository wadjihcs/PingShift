# Your own relay

`pathrelay` keeps 16 connections open to a server abroad, measures all of them four times a second, and sends League's
traffic over the best two at once. WireGuard encrypts the traffic and drops the extra copies.
Only traffic to Riot's match network (162.249.72.0/24) uses it. The router is not touched.

You need a rented server outside the country: your PC cannot leave the congested links without something on the other side.

## 1. Rent the server (you)

**Pick: Hetzner Cloud, location Falkenstein (Germany).** On 2026-12-26, 60 % of new connections there took under 70 ms.
Madrid had 39 %, Paris 35 %, Frankfurt 27 %. The leg from Hetzner to Riot is not measured until the server exists.

1. Create a Hetzner Cloud account. It may ask for a payment method or to verify who you are.
2. Create the cheapest server in Falkenstein with **Ubuntu 24.04** and a **public IPv4** address. Check the hourly price
   on the order page. Skip backups and other extras.
3. Send Claude the server's IP address. Never send the password.
4. Claude tests that address from several ports. If too few are fast, delete the server and stop here.

**Switching a server off does not stop the charges. Only deleting it does.** Time is billed by the started hour.

## 2. Set up the server (you, in the Terminal panel, in this project's folder)

Replace RELAY_IP. First run `ssh root@RELAY_IP`, type `yes`, then the root password (it stays invisible). If the server
asks for a new password, set one, then type `exit`. Then run:

    scp -r pathrelay/src pathrelay/Cargo.toml relay-test/server-setup.sh root@RELAY_IP:/root/
    ssh root@RELAY_IP bash /root/server-setup.sh
    scp -r root@RELAY_IP:/root/client "$HOME\Downloads\league-relay"

The second command takes a few minutes and ends with READY. The `league-relay` folder holds private keys: don't share it.
Claude checks `route.txt`, the server's own route to Riot, before you go on.

## 3. Set up the PC (you)

1. Install WireGuard for Windows from https://www.wireguard.com/install/.
2. Don't import anything into it. The League Relay app does that when you turn the relay on.

I found no official Riot statement about WireGuard and Vanguard. It is your account, so this is your decision.

## 4. Use it

1. Open **League Relay** from the desktop. It shows League's ping during any match, even without a server.
2. Type the server's address. The key folder is found by itself if it is `Downloads\league-relay`.
3. Press **Turn on** before champion select, and allow the Windows permission prompt. Press **Turn off** when you finish.

If the server stops answering, the app says so. Turn the relay off to go back to your normal connection.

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

Turn the relay off in the app, uninstall WireGuard, delete the `league-relay` folder and the desktop shortcut, and
**destroy** the server.
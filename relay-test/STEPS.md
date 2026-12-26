# Your own relay

`pathrelay` keeps 16 connections open to a server abroad, measures all of them four times a second, and sends League's
traffic over the best two at once. WireGuard encrypts the traffic and drops the extra copies.
Only traffic to Riot's match network (162.249.72.0/24) uses it. The router is not touched.

You need a server outside the country: your PC cannot leave the congested links without something on the other side.

## 1. Get the free server

**Oracle Cloud, home region France South (Marseille).** 72 % and 90 % of new connections there took under 70 ms on
2026-12-26. Paris and Milan had none. **The home region cannot be changed later,** and free servers only run there.

1. You: sign up at https://signup.oraclecloud.com/. It needs a real credit or debit card to check who you are. Prepaid,
   virtual and single-use cards are refused. Stay on the free account: never choose "Upgrade".
2. Create an "Always Free eligible" server: Ubuntu 24.04, shape VM.Standard.E2.1.Micro, with a public IPv4 address and
   an SSH key. "Out of capacity" means trying again later.
3. In the server's network, allow incoming **UDP port 51900** from anywhere.
4. Claude tests the address from several ports before you go on.

Oracle may take back free servers that stay mostly idle for 7 days. If that happens, it has to be created again.

## 2. Set up the server

Replace RELAY_IP and KEY (the private SSH key file).

    scp -i KEY -r pathrelay/src pathrelay/Cargo.toml relay-test/server-setup.sh ubuntu@RELAY_IP:
    ssh -i KEY ubuntu@RELAY_IP sudo bash server-setup.sh
    scp -i KEY -r ubuntu@RELAY_IP:client "$HOME\Downloads\league-relay"

The second command can take 10 minutes or more on the small free server, and ends with READY. The `league-relay` folder
holds private keys: don't share it. Claude checks `route.txt`, the server's own route to Riot, before you go on.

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
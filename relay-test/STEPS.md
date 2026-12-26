# Your own relay

`pathrelay` keeps 16 connections open to a server abroad, measures all of them four times a second, and sends League's
traffic over the best two at once. WireGuard encrypts the traffic and drops the extra copies.
Only traffic to Riot's match network (162.249.72.0/24) uses it. The router is not touched.

You need a rented server outside the country: your PC cannot leave the congested links without something on the other side.

## 1. Rent the server (you)

**Wait until Claude has read tonight's 16-path log.** If all paths go bad at the same time, a relay cannot help.

1. Create a Vultr account and deploy the cheapest regular Cloud Compute server: **Ubuntu 24.04**, with IPv4,
   in the city Claude names. Check the hourly price on the order page. Skip paid extras such as backups.
2. Send Claude the server's IP address. Never send the password.

**Stopping a server does not stop the charges. Only destroying it does.** The minimum charge is one hour.

## 2. Set up the server (you, in the Terminal panel, in this project's folder)

Replace RELAY_IP. Type `yes` the first time, then the root password from Vultr (it stays invisible).

    scp -r pathrelay/src pathrelay/Cargo.toml relay-test/server-setup.sh root@RELAY_IP:/root/
    ssh root@RELAY_IP bash /root/server-setup.sh
    scp -r root@RELAY_IP:/root/client "$HOME\Downloads\league-relay"

The second command takes a few minutes and ends with READY. The `league-relay` folder holds private keys: don't share it.
Claude checks `route.txt`, the server's own route to Riot, before you go on.

## 3. Set up the PC (you)

1. Install WireGuard for Windows from https://www.wireguard.com/install/.
2. Choose "Import tunnel(s) from file" and pick `league.conf` in `Downloads\league-relay`.

I found no official Riot statement about WireGuard and Vanguard. It is your account, so this is your decision.

## 4. Use it

1. Start the relay and leave its window open. If Windows Firewall asks, private networks are enough.

       pathrelay\target\release\pathrelay.exe client RELAY_IP:51900 "$HOME\Downloads\league-relay\relay.key"

2. Activate `league` in WireGuard **before champion select**. Afterwards, deactivate it first, then press Ctrl+C.

If the relay window closes while WireGuard is on, League has no connection. Deactivate WireGuard to go back to normal.

## 5. Test it before a real match

Use the Practice Tool: switching the relay can disconnect the game for a moment.

1. Claude starts `relay-test/log-relay.ps1 -Relay RELAY_IP`.
2. Play 3 minutes with WireGuard off, 3 minutes on, then repeat both. Do it in the evening, when it lags.
3. Claude runs `python relay-test/compare.py <the log>`.

**Pass:** p95 ping at least 15 ms lower through the relay, or clearly less packet loss.

## 6. Later: a second server

Only after one server passes step 5. The user asked for it: another city and another provider, with every packet sent
through both and the first copy used, and automatic failover.

- Both servers can receive the game's packets, but one of them must talk to Riot: League expects a match to come from a
  single address. The second server passes its copies to the first.
- That covers bad paths to one server. If the server that talks to Riot fails, the game has to reconnect through the other.

## 7. Undo

Deactivate and delete the tunnel in WireGuard, uninstall WireGuard, delete the `league-relay` folder, and **destroy** the
server in Vultr.
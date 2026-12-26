# Relay test (Paris or Madrid)

Do this after the 21:30 checks. It answers one question: is League's ping lower through the relay?
Only traffic to Riot's match network (162.249.72.0/24) uses the relay. The router is not touched.

## 0. Free trial first (you)

1. Close Opera, so freezes and ping can be judged separately.
2. Try a gaming VPN's free trial in the Practice Tool on a laggy evening. ExitLag's help page lists 3 days on PC
   without a card. GearUP's asks for a payment method. Check the terms on screen before you sign up.
3. If ping drops, there may be nothing to build. If it doesn't, try another of its routes before giving up.

I found no official Riot statement about these apps and Vanguard. It is your account, so this is your decision.

## 1. Rent the server (you)

**Wait until Claude names the city.** Each connection gets its own fast or slow path, so the city alone does not
make a relay clean.

1. Create a Vultr account and deploy the cheapest regular Cloud Compute server: **the city Claude named**, **Ubuntu 24.04**, with IPv4.
   Check the hourly price on the order page. Skip paid extras such as backups.
2. Send Claude the server's IP address. Never send the password.
3. Claude tests that address from several ports first. If no port is fast, destroy the server and stop here.

**Stopping a server does not stop the charges. Only destroying it does.** The minimum charge is one hour.

## 2. Set up the server (you, in the Terminal panel)

Replace RELAY_IP. Type `yes` the first time, then the root password from Vultr (it stays invisible).

    scp relay-test/server-setup.sh root@RELAY_IP:/root/
    ssh root@RELAY_IP bash /root/server-setup.sh
    scp root@RELAY_IP:/root/league.conf root@RELAY_IP:/root/route.txt "$HOME\Downloads"

The second command takes a few minutes and ends with READY. `league.conf` holds a private key: don't share it.
`route.txt` shows the server's own route to Riot. If that is slow, stop here.

## 3. Set up the PC (you)

1. Install WireGuard for Windows from https://www.wireguard.com/install/.
2. Choose "Import tunnel(s) from file" and pick `league.conf` in Downloads. Don't activate it yet.

I found no official Riot statement about WireGuard and Vanguard. It is your account, so this is your decision.

## 4. Test

Use the Practice Tool, not a real match: switching the relay can disconnect the game for a moment.

1. Claude starts `relay-test/log-relay.ps1 -Relay RELAY_IP`. If the tunnel ping is slow, switch WireGuard off and on:
   that should pick a new port, and so perhaps a new path.
2. Play 3 minutes with WireGuard off, 3 minutes on, then repeat both. Do it in the evening, when it lags.
3. Claude runs `python relay-test/compare.py <the log>`.

**Pass:** p95 ping at least 15 ms lower through the relay, or clearly less packet loss.
**Fail, or no lag during the test:** nothing is proven. Test again on a laggy evening or stop.

## 5. Undo

Deactivate and delete the tunnel in WireGuard, uninstall WireGuard, delete `league.conf`, and **destroy** the server in Vultr.
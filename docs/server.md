# Your own relay

`pathrelay` keeps 16 connections open to a server abroad, measures all of them four times a second, and sends League's
traffic over the best two at once. It is a tunnel of its own: no WireGuard, no driver and nothing to download.

- **On the PC,** a small Windows service gives the PC the address of Riot's match server (162.249.72.5) while the relay is on. Windows
  then hands the game's packets to pathrelay, which encrypts them (ChaCha20-Poly1305) and sends them off.
- **On the server,** pathrelay decrypts them, drops the extra copies, and passes them to Riot. It refuses every other destination.

Only the match uses it. The router is not touched, and the rest of the PC's internet goes its normal way.

You need a server outside the country: your PC cannot leave the congested links without something on the other side.

Whoever plays only presses the power button. Steps 1 and 2 are done once, by whoever adds the server.

## 1. Create the server (once)

1. Run `app\Skippr.exe --server-setup FILE`. It writes the text that sets up a server, with the key the app made. The text
   holds that key: don't share it, and delete it afterwards.
2. Create an **Ubuntu Server 24.04** machine with a public IPv4 address, outside the country. 1 GB of memory is enough.
   Ours is on Azure for Students: size B2ats_v2 in Belgium Central, standard address, no SSH port.
3. Paste the text into the start-up script box. Azure calls it **Custom data** (on the **Advanced** page); others say "User data" or
   "cloud-init". It only runs when the server is created. On an existing server, run it with `sudo bash FILE`.
   The box must take 48 KB of base64: Azure takes 64 KB, Oracle only 32 KB.
4. In the server's network settings, allow incoming **UDP port 51900** from anywhere.
5. Wait about 10 minutes. The log on the server is `/root/setup.log`, and ends with READY.

### Update a server

`app\Skippr.exe --server-update FILE` writes a text without any key. In the Azure portal: the server, **Operations**, **Run command**,
**RunShellScript**, empty the box, paste, **Run**. Line 1 must be `#!/bin/bash` and nothing else, or the server stops at line 9. It takes a minute or two, keeps all keys, and is a gap of about 1.3 seconds for a running match.

### The detour through Google (free, no card)

It is for evenings when the direct way to the server is slow. Without it everything else works the same.

1. In the [Firebase console](https://console.firebase.google.com), make a project on the free Spark plan, and in it a **Realtime Database** near the server.
2. On its **Rules** page, replace everything with `server/detour-rules.json`, and press **Publish**.
3. Add a second line to `app\server.txt`: `detour` and the database's address without `https://`. Then set up or update the server.

`systemctl status skippr-detour` on the server says whether it is connected. After a change in `clients.conf`, run `sudo systemctl restart skippr-detour` too.
Anyone who gets the database's address could waste its free 10 GB, but not read or change a match. The address is in the installer, so only give that to
people you trust. All PCs share these 10 GB: about 45 hours a month if the whole match goes through Google, about 300 while the paths are only measured.

## 2. Build the server into the app (once)

Write its address and city into `app\server.txt`, as one line: `203.0.113.7 Madrid`. Restart the app. The file stays off GitHub.

### Add another PC (up to 8 in all)

The server has 8 places. Place 0 belongs to the PC that made the text in step 1. The server made the keys for places 1 to 7
itself. Never copy the first PC's key to another PC: the two would keep throwing each other out.

1. Get a key for it. In the Azure portal: the server, **Operations**, **Run command**, **RunShellScript**, type `cat /root/relay/pc1.txt`, **Run**. The next
   PC gets `pc2.txt`, and so on up to `pc7.txt`. Copy the two lines `number=...` and `shared=...`.
2. Send that PC's user the two lines, privately, and `dist\Skippr-Setup.exe`. The installer is the same for everybody.
3. They start the installer, paste the two lines and press **Install**. Windows may warn about an unknown app, because the file has no paid
   signature: **More info**, then **Run anyway**.

**A PC that lost its key** needs the same one again, because the server knows no other. Get it as in step 1, from the file with that PC's number, and
paste it into the installer. The PC that made the server has number 0: `cat /root/relay/pc0.txt`. A server that was set up or updated before version
0.6.0 doesn't have that file yet. There, this line reads the key from the server's list:

```text
python3 -c "import base64,re; k=re.findall(r'client ([0-9a-f]{64})', open('/root/relay/clients.conf').read())[0]; print('number=0'); print('shared='+base64.b64encode(bytes.fromhex(k)).decode())"
```

To take a PC off, put a `#` before its `client` line in `/root/relay/clients.conf` and run `sudo systemctl reload pathrelay`. The
first line belongs to place 0, the second to place 1. A reload keeps everybody else connected, but do it between matches anyway.
Restarting pathrelay instead cuts everybody off for a moment.

Whoever has a key can only reach Riot's networks through your server, nothing else on the internet.

## 3. Use it

1. Turn off ShadowPing and Cloudflare. Only one can carry the game.
2. Press the power button once, whenever you like. Every match then gets the faster way. It starts on your normal route, and changes to the relay after about a minute if that is faster.

The first time, Windows asks for permission once, to install Skippr's own service. After that, on and off ask nothing. The service
only runs while the relay is on, and only accepts Riot's addresses. I found no official Riot statement about relays and Vanguard. It is
your account, so this is your decision.

The app shows League's ping, jitter and packet loss during any match, even without a server. Closing the window leaves it
in the tray, next to the clock. Right-click the icon to quit. If the relay gets slower than your normal connection was for half a
minute, your normal connection takes over, and the two are compared again. If the server stops answering during a match, the app switches
the relay off and says so.

The same happens if pathrelay or the app crashes, because the service gives the address back as soon as pathrelay ends.

How to rebuild the app is in the [README](../README.md).

## 4. Test it before a real match

Since version 0.6 the app collects the better proof by itself during normal matches: `python tools\proof.py` reads it. The steps below are the older way, by hand.

Use the Practice Tool: switching the relay can disconnect the game for a moment.

1. Start `tools/log-relay.ps1 -Relay RELAY_IP`.
2. Play 3 minutes with the relay off, 3 minutes on, then repeat both. Do it in the evening, when it lags.
3. Run `python tools/compare.py <the log>`.

**Pass:** p95 ping at least 15 ms lower through the relay, or clearly less packet loss.

## 5. Later: a second server

Only after one server passes step 4. The user asked for it: another city and another provider, with every packet sent
through both and the first copy used, and automatic failover.

- Both servers can receive the game's packets, but one of them must talk to Riot: League expects a match to come from a
  single address. The second server passes its copies to the first.
- That covers bad paths to one server. If the server that talks to Riot fails, the game has to reconnect through the other.

## 6. Undo

If Skippr was installed: Windows' settings, **Apps**, **Installed apps**, Skippr, **Uninstall**. Then **destroy** the server.

If it was started from the `app` folder: turn the relay off in the app, switch off "Open when Windows starts" in its settings, quit it, run `app\Skippr.exe --uninstall`, delete
`%LOCALAPPDATA%\Skippr` and the desktop shortcut, and **destroy** the server.

## 7. Updates, and ending Skippr

From version 0.7.0 on, Skippr updates itself. Older ones need the installer once more by hand. The commands run in this project's folder, on the PC that holds the key that signs.

**Put out a new version:** raise the number in `desktop\src\AssemblyInfo.cs`, commit and push, then:

```powershell
powershell -ExecutionPolicy Bypass -File release\release.ps1 new
```

It runs all tests first, builds the update without your server's address, puts it on GitHub, and signs the notice. Each Skippr offers it when it starts, or within six hours while it runs.

**End Skippr for everybody**, and take that back:

```powershell
powershell -ExecutionPolicy Bypass -File release\release.ps1 end
```

```powershell
powershell -ExecutionPolicy Bypass -File release\release.ps1 reopen
```

GitHub shows a changed notice after about five minutes. To stop everybody at once, stop the server. To stop one person, take their key off the server (part 2).

- **Keep the key that signs.** It is `.skippr\release-key.xml` in your user folder. Copy it to a USB stick, and never send it to anybody. Without it, no installed Skippr takes an update or an ending any more.
- **Keep the project public on GitHub.** While it is private, no Skippr can see the notice. They go on working as they are.
- **A new server needs the installer again.** An update never brings an address, because everybody can download it.

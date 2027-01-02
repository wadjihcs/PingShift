# Decisions

## M-1 (2026-12-26)

1. **Past matches used instead of eight new ones.** League already logs server address, RTT, jitter,
   loss and adapter every 10 s in `GameLogs\*\*_netstats.csv`. All rows in `matches.csv` come from
   those files, read-only. Nothing in the Riot folders was changed.
2. **Log path.** The install is on `D:\Riot Games\League of Legends`, not `C:`.
3. **Server address source.** The text `Game server address` does not occur in these logs, so the
   address is taken from `network.peer_address` in the netstats file.
4. **Ping source.** `ping_at_5min` and `ping_at_15min` are `network.rtt_average` at the sample nearest
   300 s and 900 s of game time (within 15 s), not the on-screen figure.
5. **Night window.** The brief left it blank; its example, 21:00-01:00 local, is used. A match counts as
   night if any part of it overlaps the window. This matters for one match: 2026-12-22 started 20:52.
   Day = started 06:00-18:00, evening = 18:00-21:00, late = after 01:00.
6. **Reconnects.** Log folders sharing a GameID are one match.
7. **Exclusions from `matches.csv`.** Two games that ended before 5 minutes, and one folder
   (2026-12-02) with no netstats file. The two short games are still in `match_stats.csv`.
8. **Unknown columns.** `household_streaming` and `match_outcome` are not recorded in the logs and are
   written `unknown`, not guessed.
9. **Queue type.** Client logs from 2026-12-21 on show only queue 2400 (ARAM: Mayhem). Older client
   logs are gone, so the queue of earlier matches is not confirmed.
10. **Extra file.** `match_stats.csv` holds whole-match figures, because readings at 5 and 15 minutes
    miss spikes between them.
11. **Region.** EUW, read from the game's launch parameters. Location, ISP and budget are still blank.
12. **No cable test.** The PC and router are in different rooms. Router pings during a match (32 and
    1400 bytes, 300 each) replace it, starting with the 21:30 run on 2026-12-26.
13. **Wi-Fi band.** 5 GHz, reported by the user and consistent with the link rates. Windows blocks
    `netsh wlan` while Location services are off, so channel and signal are unknown. 25 samples at
    18:47 gave 288, 408 and 432 Mbps. Those are 802.11ax rates for 80 MHz with two streams (or 160 MHz
    with one), where the 80 MHz maximum is 1201. The channel is therefore already wide, and the low
    rate suggests weak signal or interference. This replaces an earlier note that read 288 as 20 MHz.
14. **No router or adapter changes before the 21:30 run.** At 18:46 the adapter still had no preferred
    band and had not reconnected since 08:41. Link speed is sampled during the run.
15. **Checks also run at 20:07, at the user's request,** during a match; the 21:30 run stays. Per-second
    logs of the router, ISP and later hops run until 21:29.
16. **League deletes its oldest logs.** The 12-04 07:00 file vanished when a new match started, so copies
    are kept in `docs/diag/raw/netstats` without the player id. `matches.csv` keeps that row.
17. **Verdict set to NETWORK-EDGE** from the 20:10 lag, pending the 21:30 run. M0 not started: the brief says stop.
18. **If M0 is approved, test Madrid or Paris, not Frankfurt.** The brief asks for a VPS in the game's
    datacenter city, but during the 20:15 lag Frankfurt took 260 ms and Madrid 28 ms.
19. **Lighter logger** (one row every 2 s, until 22:30) replaces the two per-second loggers, in case they
    added to the freezes.
20. **User chose the Madrid relay test.** Files are in `relay-test/`; the user rents the server and installs
    WireGuard after the 21:30 run. League's own ping log replaces the brief's `crates/measure` UDP probe,
    because the match server is not expected to answer probes. The relay carries only 162.249.72.0/24.
21. **City left open: Paris or Madrid.** Madrid held 27-31 ms from 20:15 to 20:19, then rose to about 100 at
    20:20. Paris stayed at 31-38 throughout. The log until 22:30 decides, before anything is rented.
22. **Replaces 18 and 21: the port matters more than the city.** Each connection keeps its own fast or slow
    path, to Frankfurt as well. The city is chosen after the trial.
23. **Free gaming-VPN trial before any server,** as the text the user pasted suggests. A failed trial does not
    rule out a relay, because it may only have used a slow path.
24. **The user wants their own tool, not a gaming VPN.** This replaces 23.
25. **`pathrelay` replaces the brief's M1-M3 design.** It wraps WireGuard, which already encrypts and drops
    repeated packets, so there is no custom encryption or Windows driver to write. It uses the brief's 250 ms
    probes, 2 s dead time and score. It switches after 0.75 s instead of 3 s, since two copies make that safe.
26. **Known limit:** the 16-byte key in each packet is not encrypted. Someone on the route could copy it and
    misuse the relay port, but not read or change the game traffic, which WireGuard protects.
27. **Second server comes after the first passes its test.** The user asked for it "after you finish", and the
    brief says no second VPS until there is a measured gain. Sending two copies already works with one server.
28. **Desktop app built now, at the user's request,** ahead of the brief's "no GUI before M3". It is C# built with
    the compiler in Windows, so there is nothing to install. It only reads League's logs.
29. **The WireGuard tunnel is set to manual start,** so a restart can't leave League on a tunnel with no relay.
30. **Server pick: Hetzner, Falkenstein, without waiting for 22:30.** From 20:37 to 20:50 the second-best of 16
    test paths never went above 63 ms, also while the game sat near 160 ms at 20:41. Hourly billing keeps the risk low.
31. **The user wants a free server.** At 20:54, 85 % of new connections to AWS Paris took under 70 ms (Milan 87 %,
    Oracle Marseille 72 %, Hetzner 42 %; `raw/2026-12-26T20-55_free-servers.txt`). AWS Paris on its free plan comes
    first, then Oracle Marseille. These are AWS and Oracle service addresses, not a server of ours.
32. **The user chose Oracle's free server.** Home region: Marseille (72 % and 90 % fast in two tests). It is
    permanent. The setup script now also handles Oracle's sudo user and firewall; not yet run on a server.
33. **Oracle paused, Cloudflare WARP tested first.** The user only has crypto cards, and Oracle's FAQ refuses virtual
    and prepaid ones. WARP is already installed but not connected.
34. **Hetzner is no longer the pick (replaces 30).** Its share of fast connections fell from 54 % to 25 % over the
    evening. Choose a server by testing its own address on 16 ports at night, not by city.
35. **WARP stays on its default protocol and is only switched between matches.** Searching for a faster
    connection gained nothing and disconnected the game.
36. **The user now uses ShadowPing Beta.** Our relay stays ready as the backup. Only one of ShadowPing, WARP and
    our relay may be on at a time.
37. **Server for the relay: free and without a card, or none.** The user turned down Edahabia and CIB. Azure for
    Students is the most trusted option if the user is a student (its regions differ per account). Small free-VPS sites
    are out: GratisVPS and AlaVPS have many scam reports, and VPSFree could not be checked.
38. **Everything goes to GitHub.** At the user's request the project is in the private repo `wadjihcs/league-relay`,
    including the brief, the measurement scripts and the built app. Left out: keys and Rust's `target/` build cache,
    which `cargo build` recreates.
39. **The app makes the keys itself; no file or folder to choose.** At the user's request. They are kept in
    `%LOCALAPPDATA%\LeagueRelay`, outside the repo, and are never replaced once made, because the server knows them.
    The PC's private key no longer leaves the PC. "Copy" gives one text that sets up a new server through its start-up
    script box. The text holds the server's own keys, so it is not shared. Not yet run on a real server.
40. **The look is the user's choice.** `docs/design/options.html` has four, three of them modelled on real apps. Until
    then `app\` keeps the old window, and the new code in `desktop/` has a draft window (option D, wide).
41. **The app refuses to turn on while ShadowPing or Cloudflare is on.** Only one can carry the game.
42. **Preview of the user's own design brief.** `docs/design/dashboard.html` is a clickable dark dashboard with example
    numbers, built by `build.py` from `dashboard.src.html`, `dots.json` and `fonts.css`. The live app is unchanged. The brief's green limit of
    40 ms is kept in the preview; the user's best measured ping is about 48 ms, so the real app would never turn green.
43. **The app is now PingShift.** The user approved the preview of decision 42. The program, window and data folder
    (`%LOCALAPPDATA%\PingShift`) use the new name; the repo keeps its name. The draft window of decision 40 is gone.
44. **Only measured numbers.** Ping, jitter and loss come from League's own log. "ISP" in the comparison is the average of
    League's last match over the normal route, saved by the app, and is left out until one was seen. After a match the last
    values stay, in grey. Green is under 60 ms (not 40), amber up to 90.
45. **The map is a picture, not a measurement.** The match server's city is the one ShadowPing names, your relay's city is
    picked by the user, and the place of ShadowPing's or Cloudflare's server is a guess, which the app says.
46. **Game pictures are read from this PC** (Riot's icons, Steam's saved artwork) and are not in the app or the repo. Each game
    says "Works with the relay" or "Relay not added yet", and whether it is installed.
47. **The comparison box sits at the bottom of the map**, not the top as in the preview, where it covered northern cities.
48. **Left out of the user's design brief:** a match region list (League picks the server) and a global shortcut key (a slip
    during a match could cut the connection). Corner messages never show during a match.
49. **The diagnostics are light**: 20 pings and 48 small DNS questions to 9.9.9.9, so they can run during a match. A route
    counts as fast under 70 ms.
50. **Only on and off.** The user asked for the settings and the server to be integrated. The setup steps, address box, copy
    button and city list are gone from the window. This replaces the setup parts of decisions 40 and 45.
51. **The server is one line in `app\server.txt`** (address and city), next to the program and not on GitHub. The text that sets up a
    server comes from `PingShift.exe --server-setup FILE`. One server knows one PC's keys; more PCs need more work.
52. **One permission prompt, ever.** The first "on" installs WireGuard (with winget, which checks the download) and the tunnel, and lets this
    user start and stop that one service. The tunnel's file is a copy in `C:\Program Files\PingShift` that only administrators can read or
    change, because the service has full rights. Not tested with the real WireGuard: that needs a server first.
53. **The project now lives in `Desktop\PingShift`.** The work of decisions 50 to 52 is on the branch `one-button-relay`.
54. **Public as `wadjihcs/PingShift`.** The user asked for a public repo without their email and without co-author lines. The history was
    cleaned and published as a new repo, because GitHub keeps old versions of a repo reachable. `league-relay` stays private.
55. **The tunnel's health no longer depends on pings.** Turning on succeeds when the "league" interface has received bytes and the
    relay answers, within 15 seconds. WireGuard's Windows driver adds to that counter only after its key check (`UpdateRxStats` in
    `receive.c`). While on, the relay's own answers decide. They don't test WireGuard itself: if only WireGuard stops on the server, the
    app keeps showing "Connected". `Tunnel.Answers()` stays, but nothing calls it now.
56. **The app switches a dead relay off by itself** after three misses (about 6 s). If Windows refuses, it stops trying and says so,
    because each try would put a permission prompt over the game.
57. **The server swaps while it builds, and only then.** A failed build prints the end of its log.
58. **The match server comes from League's own log** while a match runs, up to 8 addresses, and is forgotten after it. A running tunnel is
    not replaced, because that cuts the match off: a new address counts the next time the relay is turned on, with one Windows prompt.
59. **Riot's public settings are not used to find servers before a match.** The namespace `keystone.league_platform.league_edge` returned
    `{}` on 2026-12-29 with and without region, app and version. None of the 2,488 public settings contains "keld" or a server's IP address.
60. **"Nothing is reaching your match yet" needs a running match and under 1000 bytes in 20 s.** Outside a match silence is normal, and
    "Connected" already needs a handshake, so any-growth-at-all would never or always warn.
61. **The first address to use the relay's key keeps it for 24 hours.** If the home connection gets a new address within that day, the server
    ignores this PC until the day is over or `systemctl restart pathrelay` runs on the server.
62. **Replaces the 24 hours in 61: the key is free after a minute of silence.** The user chose it, so that a new home address doesn't lock
    them out for a day. The price: someone who copied the key could take it while the owner is offline, and lock them out while they
    keep sending. They still can't read or join the tunnel, because WireGuard has its own keys.
63. **Up to 8 PCs on one server,** each with its own token, WireGuard interface (`wg0` to `wg7`), addresses (`10.66.N.x`) and keys. The
    user asked for it with a design; `client.rs` and `select.rs` are unchanged. No policy routing: each address belongs to one interface.
64. **Not `LoadCredential`, as the design says.** systemd only refreshes credentials on a reload since `RefreshOnReload=`, which 255 (Ubuntu
    24.04) does not have, so a reload would read the old list. The list is copied to a folder only the service can enter.
65. **The two rules for all interfaces belong to pathrelay's service,** not to `wg0`: restarting `wg0` would put its DROP above the other
    interfaces' rules and cut everybody else off.
66. **The app had to change a little.** `10.66.0.2` was written into it, so a second PC could not have used its own place. The key file
    now may hold `number=N`.
67. **Forwarding to private and cloud-settings addresses is blocked.** Since 58 the server forwards to any address, and with several
    people one of them could have read the setup text, with everybody's keys, from the cloud's settings address.
68. **The design's two-client test does not notice replies sent to everybody,** because a client drops packets with another token. A
    test that watches the wire was added, and fails when the path lists are shared.
69. **The setup text leaves out pathrelay's tests.** With them it passed Oracle's limit of 32 KB.
70. **The whole server was tested on Ubuntu 24.04** (2026-12-29, in Docker: systemd 255, cargo 1.75, 1 GB of memory, a firewall that rejects
    everything, throwaway keys; files in `docs/diag/scripts/lab`). The setup text ended with READY. Two PCs with real WireGuard each got
    500 of 500 packets back while playing at once, and none of the other's. A reload, a broken list, a restart of another PC's interface
    and a second setup run cost a running game nothing. Restarting pathrelay was a gap of 0.36 s. A copied key got no answer, and a new
    home address was let in after 61 s. After a reboot everything came back. Swap could not be tested there: containers can't use it.
71. **The first server is on Azure for Students in Belgium Central,** size B2ats_v2. The subscription only allows five regions, and among
    them this was the only place where a free size was available. Only UDP 51900 is open, and there is no SSH: changes go through Azure's
    Run command. First measurement (2026-12-29, 14:48): best two routes 41 to 43 ms, no loss, all 16 routes 41 to 64 ms.
72. **PingShift has its own tunnel, and WireGuard is gone.** The user asked for one from scratch, without downloads. This replaces 25, 29,
    52, 61, 62, 65 and the WireGuard parts of 63.
73. **The PC takes the match server's address instead of using a virtual network card.** A card needs a driver, Windows only loads
    drivers signed through Microsoft, and test mode could stop Vanguard. With 162.249.72.5/32 on the loopback card, Windows itself hands
    the game's packets to an ordinary socket. Tried with 127.x addresses: 0.1 ms there and back. Also considered: Windows' built-in
    VPN client against a local server (needs a trusted certificate for the whole PC), and capture drivers (ruled out by the brief).
74. **Only the match server's address is taken, on UDP ports 7000-7500 and 5000-5500.** All 40 logged matches used 162.249.72.5 with ports
    7002 to 7497. Riot's help page only names 5000-5500. Other servers are learned from League's log, as in 58, but without a new prompt:
    the addresses are given to the service at each start. If a match uses a taken address and gets no answer for 20 seconds, the relay
    is switched off, so a port nobody listens on can't keep a match dead.
75. **The service holds the address only while pathrelay runs, and pathrelay ends after 10 silent seconds.** So a dead server, a crash and
    a killed app all end in the normal route, without the app. The address is never stored: a restart of Windows clears it.
76. **The service only accepts Riot's networks** (AS6507, from RIPEstat). It runs with full rights and any program of this user can start
    it, so otherwise it could be used to pose as any website. The server has the same list, so a stolen key only reaches Riot.
77. **The encryption is the published standard, written here:** ChaCha20-Poly1305 (RFC 8439), and HChaCha20 for making keys. It passes the
    RFC's vectors, and 204 random packets are byte for byte the same as OpenSSL's (`docs/diag/scripts/cryptocheck.py`). Each PC shares
    one key with the server, both add random numbers to each connection, and every packet number is accepted once. What WireGuard
    had and this has not: if the shared key is stolen, recorded traffic can be decrypted later. League encrypts its own traffic too.
78. **The key is the one both sides already had** (WireGuard's preshared key), so the server could be updated without sending it a key.
79. **Matches survive a restart of either end's connection,** because the server keeps each conversation with Riot for a minute. A new
    home address works at once: what counts is the key, not the address, unlike in 62.
80. **Tested on a copy of the real server in Docker** (2026-12-29): updated from the WireGuard version, then two PCs at once with 500 of 500
    packets each and none of the other's. A reload, a removed PC and a broken list cost the other PC nothing. A restart of the
    server's relay is a gap of 1.3 s.
81. **The real server was updated on 2026-12-29 at 15:19.** The first try did nothing: 95 characters of an older command were left in front of
    the pasted text, so it ran in the wrong shell and stopped at line 9. Its output still showed READY, from that older command. After
    the update, from this PC for 40 seconds: best route 47 ms (47 to 59), no loss. That is the way to the server only, not to Riot.
82. **The first real match through PingShift's own tunnel** (ARAM, 2026-12-29, 15:30, port 7359). Windows accepted the match server's address
    on the loopback card, all 999 free ports opened, League connected, and Windows showed no firewall rule for pathrelay. The user
    switched the relay off and on again during the match: 1 packet of 6445 lost, no reconnect. League's own ping was 57 to 60 ms
    with the relay and 43 ms without it. So in the afternoon the normal route is faster. Whether the relay wins in the evening is
    still to be measured. Bad evening matches, mostly on the normal route: 2026-12-26 20:20, median 121 ms, 62 % of the readings
    over 80 ms; 2026-12-28 19:35, median 71 ms, 37 % over 80 ms.
    The next 15 minutes with the relay stayed at 56 to 63 ms, with 1 more packet lost. Switching it off at 15:45 brought 43 ms back
    without a lost packet. The way to the server was 47 ms just before the match, so roughly 10 ms are the server's way to Riot and back.

## New look and name (preview only)

83. **`docs/design/skippr.html` is a preview, not the app.** The user chose the name Skippr and sent four pictures (dark technical windows with
    cut corners, a night map with one orange route). `desktop/` and `app/` stay as they are until the user approves it.
84. **The map is the design.** With the relay off everything is steel blue; with it on, the route jumps over the map in orange and the land
    under it warms up, so the state is visible at a glance and also behind the other pages. Orange only means the relay, stripes only mean
    crowded, and every number and tick is a real value. Nothing moves once it is connected, so it costs no frames during a match.
85. **Lettering: Bahnschrift,** which every Windows 10 and 11 has, in the narrow width the pictures use. WPF can use it too, so the app would
    need no font files of its own.
86. **Changed on purpose:** the pages moved from a side list to the title bar, "Find a game" moved to the Games page, the round power button
    became a labelled one, and the map's World view is gone, because every place on it is in this region. When the relay is slower than the
    normal route, the text next to the button says so. Diagnostics names the first step that is slow.
87. **The preview's numbers are marked.** 121, 43 and 58 ms are measured; the rest are examples, and the page says so under the window.
88. **Design skill added on this PC:** `unslop` by Damir Sokolovsky (CC BY 4.0), only its texts, without its scripts.
89. **Second round of logos.** The user liked none of the first three (Split S, Open gate, Marker), which were all flat geometric signs. The
    preview now has five that differ in kind: Fennec (animal), Captain (character), Flying fish, Folded S and the skipped e (lettering). They
    are my own drawings, checked at 16, 32 and 48 pixels. The rest of the design is unchanged.
90. **Two rejected designs, then the city.** The first design came back with "different approach", the second one (seven small windows, green) as
    too crowded, in bad colours and with the wrong layout. The user picked the night city from their pictures as the one to follow, so
    `docs/design/skippr-city.html` is one city, one box and one button. The second design was never committed.
91. **The city is drawn by our own code.** `docs/design/city/city.rs` is a small ray tracer without crates, `grade.py` adds the glow. It makes two
    pictures of the same city, normal route and relay route, and the app only uncovers the second one. That costs nothing while a game runs
    and works in WPF as two images and a mask. Nothing was downloaded.
92. **The city is not a map.** The buildings, the way the route bends and the red lights are a picture. Only the numbers in the box are measured,
    and the page says so.
93. **Colours:** navy and light blue, orange only for the relay and its button, red only for crowded links. No green.
94. **No logo for now.** The user asked for the name alone and a logo later.
95. **The app keeps its current design.** The user didn't take the city either and will send an example when they find one they like. The
    previews in `docs/design` stay as drafts only, and the rename to Skippr waits with the redesign.

## New structure

96. **The project was rebuilt in layers on 2026-12-29,** because the user asked for a good file structure, no repeated code, clean architecture and
    the SOLID principles. [architecture.md](architecture.md) describes it. For this job that replaced the older rule not to rename files.
    What the app does, says and looks like stayed the same, and so did the messages between PC and server.
97. **Checked against the old version:** the old PC program works with the new server program and the other way round, with 200 of 200 packets back
    each time. The messages are the same byte for byte. All 19 pictures of the app's pages match the old ones, apart from shades in some
    letters that differ by at most 3 of 255, and the tray picture, where the old script had drawn the wrong state.
98. **Riot's networks are one file,** `pathrelay/src/domain/riot.txt`. The app had a list of its own before.
99. **The tests of the app are part of it now** (`desktop/tests`) and replace the loose scripts. They also check the layers. They leave the real
    service alone, because a match may run through it.
100. **The server's setup text grew from 43 to 48 KB,** because the source has more files. Azure takes 64 KB. The running server needs no
    update: it does the same as before.
101. **Older entries use the old paths.** `relay-test/` is now `tools/` and `docs/server.md`, `docs/diag/scripts/lab` is `server/lab`, `cryptocheck.py` is
    `pathrelay/tests/openssl.py`, and `docs/design/dots.json` is `desktop/assets/dots.txt`. The scripts in `docs/diag/scripts` stay as they
    were used, repeats included, because they are the record of the measurements.
102. **Small differences on purpose.** If turning on fails early, the app now closes the tunnel too, which matters when a relay left on is picked up
    again. An address from League's log only counts if it is Riot's; before, any public address did. A switch in the settings shows its
    real state after each click. The list of games is read when its page is opened.
103. **Checked with the real server and the installed service** (2026-12-29, no match running): the server answered, the service took the match
    server's address, 999 ports opened, and the address was given back both when switched off and when pathrelay simply ended.
    Still open: a real match with this version.

## The name Skippr

104. **PingShift is now called Skippr** (2026-12-29). The user picked the name and asked for it now; the new design comes later, so the look is unchanged.
    The spelling is the one the user chose first and has in their own picture files. This ends the part of 95 that kept the old name.
105. **The app moves its own things over.** `%LOCALAPPDATA%\PingShift` becomes `%LOCALAPPDATA%\Skippr` at the first start, because the server only knows the key
    inside. If Windows refuses, the old folder is used as it is. An entry in Windows' start-up list gets the new name too.
106. **The Windows service is new,** so Windows asks for permission once more, the next time the relay is turned on. The same step removes the old service and
    its copy in Program Files.
107. **Four labels in the encryption still say "pingshift".** Both ends must use the same ones, and changing them would mean updating the server for
    something nobody sees. So the server needs no update.
108. **The name is written once,** in `Domain/Product.cs`; every sentence takes it from there. Older entries here and the drafts in `docs/design` keep the old name.

## The installer

109. **`Skippr-Setup.exe` is our own program,** not made with an installer kit, because nothing may be downloaded. It has the app's look and is
    one file of about 1 MB. Windows 10 and 11 have everything it needs.
110. **It installs for one user, without permission,** into `%LOCALAPPDATA%\Programs\Skippr`, as many apps do. Only the Windows service needs permission, and the
    app asks for that when the relay is turned on for the first time, as before.
111. **The same file for everybody, and a key for each PC.** The file holds the server's address but never a key. On a new PC it asks for the key the
    server made for it, and doesn't install without one, because a key of its own would be useless to the server.
112. **It closes the app by itself,** but never during a match. Removing keeps the key and the settings unless the user says otherwise.
113. **It isn't signed.** A signature costs money every year, so Windows warns on other PCs that the app is unknown.

## A crowded evening (2026-12-29, 21:42 to 22:12)

114. **The relay would not have helped tonight.** Match over the normal route: median 102 ms, 48 to 175, 136 of 95,920 packets lost. The relay's
    best two paths to Brussels were 131 and 160 ms at 21:49 and 70 to 110 ms at 22:08, before the roughly 10 ms from there to Riot. The
    first evening measurement of decision 82 is therefore: no gain with the server in Brussels.
115. **No other place our Azure account allows is better.** Three rounds at 22:05, 22:07 and 22:08 (`tools/servers.py`, `raw/2026-12-29T22-*_servers.txt`),
    best two of 16 paths: London 74 to 95 ms, Frankfurt 97 to 105, Copenhagen 100 to 127, Brussels 121 to 122, Vienna 118 to 132. An ordinary
    path to all five took 140 to 175 ms with up to 21 % unanswered, so it looks like the way into Microsoft's network that is crowded, not the city.
    AWS Paris had 49 to 61 ms and AWS Spain 60 to 61 in the same rounds. These were TCP connections; the relay uses UDP.
116. **AWS without a card doesn't get us Paris.** Since September 2026 most new AWS customers can sign up without a card, but AWS then picks the
    region by country: Algeria gets Stockholm. At 22:11 that was 88 ms, about the same as Brussels at that moment (95) and farther from Riot.
117. **Untested idea: Azure's "Internet" routing.** An address with that setting is reached over ordinary carriers instead of Microsoft's own
    network, which is where the crowd seems to be. Microsoft lists Frankfurt and London for it, not Brussels. It can only be chosen when an address is made.
118. **ShadowPing was not connected tonight.** Its own log says "connect_failed ... Not found (HTTP 404)" at 21:56:43, and Cloudflare and our relay were
    off. The good five minutes in that match (48 to 57 ms from about 21:55) were the normal route clearing by itself. On 2026-12-28 it was
    connected through Paris from 20:18 to 20:41, and the match in that time had a median of 48 ms, against 71 and 72 in the two before.
119. **Azure's "Internet" routing, first measurement: not faster, but fewer lost tries** (22:52, two rounds, `raw/2026-12-29T22-51_servers-azure-routing.txt`). Three empty
    storage accounts, in Frankfurt, London and Brussels, answer over both routes, so one city can be compared with itself. Best two paths, Microsoft's
    network against ordinary carriers: Frankfurt 51 and 55 ms, London 46 and 52, Brussels 54 and 61. Unanswered: London 15 % against 1 %, Brussels
    11 % against 0 %, Frankfurt 7 % against 12 %. The crowd had eased by then: the relay itself had fallen from 90 to about 50 ms. So this says
    nothing yet about the worst hour. The accounts stay (resource group `skippr-test`, empty) until they were measured around 21:45.
120. **A server in Brussels can't have that setting.** Azure answered RegionNotEnabledForRoutingPreferenceFeature. It would take a new server in
    London or Frankfurt.

## A detour into Microsoft's network (2026-12-31, 21:48 to 22:10)

121. **The relay made a match unplayable.** It was on from the start: 337 to 395 ms, flat and with nothing lost. When the user switched it off, the ping
    fell to 64 ms within 20 seconds, with 2 packets lost and no reconnect. All five Azure regions took about 350 ms from this line at that moment, and so did
    Quad9, while Google took 40 and AWS Paris 58 to 125. A flat time like that is a detour, not a crowd (`raw/2026-12-31T21-52_detour-during-match.txt`).
122. **The app now compares speeds.** So far it only switched off when nothing came back. It doesn't turn on if the fastest path is more than 30 ms slower than
    the normal route in its last minute of a match. Once on, it switches off if the path or League's own ping is more than 100 ms slower for 30 seconds.
    The second limit is wide on purpose: the normal route can't be measured while the relay is on, because Riot's servers don't answer pings, and it
    may have become slow as well. If no normal ping is known, both limits are 200 ms.
123. **Azure's "Internet" routing avoids the detour.** This answers 119. Best two of 16 paths at 22:09 and 22:10: London 54 and 54 ms, Frankfurt 55 and 62, against
    376 to 385 over Microsoft's network to the same cities and to Brussels. AWS Paris had 58 (`raw/2026-12-31T22-*_servers-detour.txt`).
124. **The normal route was not good either.** After the restart, the same match had a median of 113 ms, 97 to 192, 6 of 40,886 packets lost. League had
    crashed at 21:54:39 because the graphics card was gone for a moment (`DXGI_ERROR_DEVICE_REMOVED`), with 0.8 GB of memory free. That has nothing to do with the relay.
125. **London is the place for the next server.** Of the five regions our account allows, only London and Frankfurt can have the routing setting. At 22:15, Azure
    offered a free size in London and none in Frankfurt: B2pts_v2, an Arm machine, in two of three zones. pathrelay is built on the server and uses nothing that is tied to one
    kind of processor, but it hasn't run on Arm yet. It would replace Brussels rather than join it. Making it waits for the user's yes, because it uses the account's credit.
126. **London is not good enough, so 125 is on hold.** Three more rounds from 22:17 to 22:18, best two of 16 paths: Azure London 96, 102 and 104 ms and Frankfurt 109, 97
    and 107, after 54 to 62 at 22:09. In the same rounds AWS Paris had 54, 56 and 57, AWS Spain 61, 58 and 55, AWS Milan 44, 54 and 60, and Oracle Marseille
    59, 67 and 61 (`raw/2026-12-31T22-1*_servers-paid.txt`). AWS Paris is the steadiest: 48 to 69 ms in every round of both evenings. Nothing was built in London.
127. **Our Azure account can't have the "Internet" routing at all.** The user said yes to a server in London, and Azure refused its address: first because an address in one
    zone can't have that setting, then with IPv4InternetRoutingPreferencePublicIpCountLimitReached. The limit is 0 in all five regions. Storage accounts
    aren't under that limit, which is why 119 and 123 could measure a route that a server can't get. This should have been checked before 125.
128. **So Azure is no way around a detour into Microsoft's network.** At 22:41 and 22:42, best two of 16 paths over that network were 287 and 305 ms to London and 229 and 248 to Brussels, against
    71 and 56 to AWS Paris (`raw/2026-12-31T22-41_servers-azure-all.txt`). No second Azure server. Only the empty resource group `skippr-london` was made.
129. **AWS Paris is the next try, chosen by the user.** At 22:59, best two of 16 paths: BuyVM Luxembourg 51 ms, AWS Paris 57, Vultr Madrid 57, AWS Milan 63, OVH
    Strasbourg 75, AWS Stockholm 86, Scaleway Paris 139, and 292 to 355 for Linode Milan, DigitalOcean Frankfurt and Linode Paris, which take a detour too
    (`raw/2026-12-31T22-59_servers-hosts.txt`). An ordinary path to AWS Paris took 64, to Luxembourg 131 and to Madrid 296, so Paris is the steady one.
    The account starts without a card and with $100 of credit. AWS only opens other regions on its paid plan, which needs a payment method, with "advanced
    features" switched on, which can't be undone. Whether the user's prepaid card is accepted is unknown.
130. **AWS is out (replaces 129).** It asked for a card and a $1 hold at sign-up, which the user doesn't want. From now on only things that cost nothing and
    ask for no card.
131. **Next try: reach the Brussels server through Firebase.** Its Realtime Database passes messages between programs, runs in Belgium, and its Spark plan is free without a payment
    method. Over kept-open HTTPS connections, the first answer of two had a median of 58 and 56 ms from the PC, 95 of 100 under 63 and 61, worst 211 and 205. New
    connections straight to Azure Brussels had 195 at that time. From the server it is 17 ms (`raw/2026-12-31T23-10_free-middle-stops.txt`, `raw/2026-12-31T23-12_firebase-road.txt`).
    Added up with the 10 ms to Riot that is about 80 to 90 ms, an estimate: how long the database takes to pass a message on is not measured. So a test with
    a real database comes before any code. Weak points: TCP, so a lost packet holds up the ones behind it, and 10 GB a month, roughly 30 hours of play with two copies.
132. **Cloudflare Workers or Tunnel and Railway are out as a middle stop.** Their terms forbid running a proxy or VPN on them. Google's acceptable use policy has no such line.
133. **The road through Firebase works.** `tools/firebase_road.py` sent 64 messages a second for 30 s from the PC over the database to our Brussels server and back, the size of a match's
    packets, over two connections with the first copy counting. Median 83 ms, 95 of 100 under 99, 99 of 100 under 113, worst 135, 0 of 1920 lost. One
    connection alone reached 226 to 236. New connections straight to Azure Brussels had a median of 275 at that time (`raw/2026-12-31T23-20_firebase-there-and-back.txt`).
    With the 10 ms to Riot that is about 93 ms in the game. It is one half minute on one evening, and no match has run over it.
134. **What it is worth.** Better than tonight's bad stretches (113 median, up to 192, or 135 to 150 at the start of the last match), worse than a good normal route (64 to 74) and than
    Cloudflare's app (71 to 82 on 28 December). So it would be a second road that Skippr only takes when both the normal route and the direct road are slow.
    The free project `skippr` was made with the user's yes, without a card, Analytics or Gemini. Its database is in Belgium and locked again after the test.
135. **The road through Google is always on, as four more paths.** The user asked for the best route in every situation, not only when it is slow. The choice between
    16 direct paths and 4 lanes is pathrelay's usual one, so the wire protocol and pathrelay's server stay as they are. This replaces "only when both are slow" in 134.
136. **A lane is one connection to the database and one port on this PC.** The app holds the lanes, not pathrelay: TLS is part of Windows, and pathrelay has no libraries.
    On the server it is a Python program without rights that never sees a key.
137. **PC and server meet under a hash of the PC's key.** 64 characters that nobody can guess, so the database needs no accounts. The packets are encrypted anyway.
    What remains: whoever has the database's address can use up its free 10 GB.
138. **The power button means "take the faster way".** Before, the relay could be 30 ms slower and was still taken, and it was only given up at 100 ms slower. Now a match starts on the
    normal route, because that can only be measured while the game uses it. After a minute the relay takes over if it is 5 ms faster for 10 s, and gives the
    game back when it is 15 ms slower for 30 s. The gaps keep it from going back and forth, since each change costs about two packets.
139. **What that can't do.** While the relay carries the match, the normal route isn't measured. If it recovers in the middle of a match, Skippr only notices when the
    relay gets slower or the next match starts. The 10 ms from the server to Riot are a fixed number, measured from Brussels.
140. **Nothing is measured outside a match.** Four idle lanes take about 23 MB an hour by estimate, which is about 16 GB a month if left on all day, more than the free 10 GB.
141. **Windows never asks during a match.** The service is installed when the button is pressed. If it fails later, the relay goes off, and the next press repairs it.
142. **pathrelay now sees a recovery as fast as a setback.** A path that fell from 281 to 31 ms took about 6 s to win the game back, because the average fell slowly
    (`t7 178, t8 117, t9 82, t10 61, t11 49`). Now three faster answers in a row count at once, as three slower ones already did. Found by the detour's test.
143. **The simulated network lost packets by itself.** Its sockets stopped waiting after 20 ms, just when the next packet came. Plain sockets without pathrelay: 6 of 16000 lost with a
    wait of 20 ms, 0 of 16000 with 200 ms. The untouched tests of fc04fc8 failed too, in one of two runs tonight; whether from this alone or also from a busy PC isn't known. They wait 200 ms now.
144. **The road through Google works in Skippr itself.** With the user's yes, the database's rules were published and checked from outside: a room with a 64-character name opens, and listing, other
    places, shorter names, long texts and anything that is no text are refused. For 39 s at 23:51 the best path in use had a median of 84 ms to the server (worst 155), and the best direct path 156
    (worst 191). A match's load over two lanes lost 0 of 1600 packets (`raw/2026-12-31T23-51_google-lanes-in-skippr.txt`). With the 10 ms to Riot that is about 94 ms in the game. No match has been played over it yet.
145. **The server only got `detour.py` and its service.** pathrelay's server half didn't change, so it kept running and no match could notice. The whole text from `--server-update`
    has not run on a server since the detour was added to it.

## Logos, third round

146. **Four logos that start from the word "skip",** because the user asked for some that don't look made by an AI: Rope (the S is a skipping
    rope), Mudskipper (a fish that takes the land), Signal flags (the ships' code for S K I P P R) and Hop (the dot of the i lands on the r).
    The shapes and letters are written by hand in `docs/design/logos/draw.py`: flat colours, no font, no image generator, no glow and no
    orange. `render.ps1` and `sheet.py` make `logos.png` from them.
147. **Each icon is checked at 16 pixels.** So the fish shows only its head there, and the flags only four of the six. The app keeps its current icon
    until the user picks one.
148. **Only the lettering of Mudskipper stays.** The user likes its letters and no fish at all, neither the first one nor the three that followed
    (those are in commit 7082618). `docs/design/logos/word.py` draws the name alone in three versions, with the S as the icon, and `word.png`
    shows them on the app's dark background and on the green-blue that the lettering was picked on.
149. **The logo moves: it lags, then it is fixed.** That was the user's idea. The first try (torn strips with a red trail, in commits dc86b98 and 6dfa5cc) looked made by an AI, because it was
    the glitch effect that everyone uses. `docs/design/logos/lag.py` has no effect at all: the letters fall into place along their own slant, and only their clock lags. It stops, so the
    word hangs in the air like a staircase, it jumps, falls back, and then everything lands at once. Where nothing can move, the logo is the plain name, and the icon is the S.
150. **Loading: the letters skip.** One after the other, as the name says, and every second round lags the same way. `loading.gif` and `loading-s.gif` are one round each that repeats without a
    seam. The letters are never stretched while they hang, because the lettering is what the user picked.
151. **The animation belongs to the start of the app, and it fills the window.** The first preview (commit f07342e) had it small in the top bar and in the power button, and the user turned it down:
    the loading animation was meant for when the app starts. `docs/design/logos/startup.html` shows that: one flat colour and the name as large as it goes. It falls, lags and lands at once, and that hit
    opens the window along the letters' own slant, while the name goes to its place in the top bar. It takes 2 seconds. Behind it is a picture of the app's real window, from a copy of its code
    that has the name in the top bar and the logo's teal in place of the bright blue. The app itself is unchanged until the user says yes.
152. **Animations are off in this PC's Windows settings,** as the first preview found out. An app that respects that shows no movement here. The user asked for this one, so Skippr should play it anyway.
153. **The app's new look is made from the logo.** The user: the app's design doesn't match the logo. The logo is flat, heavy and slanted, and the app had thin lines, glow and round cards. The preview
    `docs/design/app/app.html` (made by `app.py`) uses only what the logo has: its two flat colours and white, its slant (1 in 5), its cut corners and its lettering, which `letters.py` extends with the numbers
    and the letters for titles. The ping is the largest thing in the window. Its history is a row of slanted bars. Normal text is Bahnschrift, which is part of Windows and has the same build as the lettering.
154. **Colour as the switch was turned down.** The first version (commit d968507) had a large teal block that said TURN ON and turned the whole window teal. The user didn't like it at all, nor the plain list
    of games. Decisions 156 to 158 replace it.
155. **A Google server would be faster than Azure at night, but none is free without a card.** Right after the third match (2027-01-01, 21:42 and 21:44) Google's cities answered in 42 to 61 ms (Milan 42, Netherlands and
    Frankfurt 50 to 55) and every Azure city in 343 to 370 ms with 22 to 36 % unanswered. Skippr's way through Google avoids that: in the match the normal route took 129 ms (median of the first 1.7 minutes, 11 packets lost)
    and the relay 89 ms (median of 20 minutes, never above 100, 6 lost). A server at Google in the Netherlands or Frankfurt might bring about 60 ms; that is an estimate (50 plus about 10 to Riot, which was
    measured from Brussels only). Google asks for a payment method, so the server stays in Brussels. Raw: `docs/diag/raw/2027-01-01T21-42_google-azure-after-match.txt`.
156. **The power button is where your way begins.** Home is one map in the logo's flat colours that leans like its letters, with coasts cut into corners. The button sits at the PC's end of the way, with the usual
    power sign drawn from the lettering's strokes, and pressing it sends the teal way out of it to the server and on to the match server. The blocks on both ways have the shape of the I. As before, the map is a
    picture: the normal route's real course isn't known.
157. **The loading is one movement.** A hold in the middle was meant as the lag from decision 150, but the user saw a glitch, and then "like it stopped then continues". Now the letters drop in one after the other
    and the window opens while the last one is still landing, in 1.3 s, and nothing stands still or runs backwards (checked at 60 steps a second). `logos/startup.html` and the GIFs there still show the old one.
158. **Games are cards with their pictures again, as in the app, and pages change with a slanted teal edge:** forward from the right, back from the left, in about half a second. It can be interrupted by the next click.
    Still not drawn: "Server not answering", the small tray window and the installer. The installed app is unchanged until the user says yes.
159. **The app's colours are the four of the picture the user sent:** black #070103, ink #1F3235, green #5E8779 and cream #E6EAD7, used as in the picture: black behind everything, ink for land and cards, green for what
    Skippr does, cream for text. Steps between them only where one thing has to stand out from another. Small text is never green on ink (3.3 to 1 is too little). They replace the teal in the app; the logo's own
    files and the app icon still have the teal and follow when the design is built.
160. **Three on/off buttons in one preview.** The user turned down the large TURN ON block and the power sign, and said everything else is good. So the page has three to try in place: a large switch like those in
    Settings, a choice between Normal and Skippr with the menu's marker, and a plain button that says Connect or Disconnect. All fill up while it connects, and pressing again stops it. The PC is now a mark on
    the map like the two servers, where the power button of decision 156 was.
161. **The switch, the two-sided choice and the plain button were turned down too; everything else stays.** All three were ordinary controls, so the next three each have an idea of their own: a sunburst like the one in
    the user's colour picture, whose rays light up one by one; a keyboard key that goes down and stays down while Skippr is on, like Caps Lock; and two pieces, "Your PC" and "Server", that fit into each other.
    In the preview the sunburst's rays have example lengths; in the app each would be one of the last pings. The line below the button is always one line long, or the button would jump when pressed.
162. **A second design stands next to the first: `docs/design/steel/`.** The user kept the first one and sent five pictures (a dark map, a silver plate with blue lettering, layered grey panels, a white and blue circuit, a radial
    display). What they share became one machine: a silver plate with a dial, a dark body and a black screen, all cut with the same corners and lit from the top left. There are only black, silver and one electric blue. The dial
    is the on/off button, and the plate with the dial and the ping stays on every page. The map's land, borders and city lights are real (Natural Earth); every route runs straight or at 45 degrees, like a circuit.
163. **The ping display turns blue only when the match really uses Skippr.** A match begins on its normal route and Skippr takes over after about a minute, so pressing the dial first says "It takes over in about a minute" and
    keeps showing the normal ping; the preview shortens that minute. Without a match the display keeps the last match, whatever the dial does. Games that don't work with Skippr yet are grey and show their colours under the mouse.
164. **The start animation tells what Skippr does: it lags, Skippr kicks in, then it's fast.** It began as a new drawing after the user's example (the preloader of Cosmos Studio: rings, a number, a line, a door); the user then
    asked for the app's own story in it, then for a stronger glitch, then for half of that. For 2 seconds the rings and the number lag the way a game does: they slide on, snap back, freeze and tear across the whole window, with solid
    blocks, smeared strips and garbled digits, only in white and grey, with the dashed arc the map uses for the normal route. Then the arc turns solid blue, twenty streaks shoot out (one per route) and the number runs from 22
    to 100 in half a second. The rings tip over into a line, SKIPPR shoots out of it, takes a hard hit and a smaller one, locks, and the line opens the app like a door. It plays once after installing (4.4 seconds); every other
    start gets a 2.3-second version without the number. A click skips the lag. The jerks are drawn, never left to the PC: everything heavy is painted once before it begins. Strips move, they are never doubled: the user finds
    red ghost copies of the name AI-made.
165. **The silver design gets a detailed version, next to the plain one.** The user asked for small details like in the five pictures, and to see old and new. Both are the same page: the details are their own
    layer, switched by the class `rich` and a button under the window. Each detail either shows something real or is a part a machine has. Real: twenty squares in the dial (one per route, the two in use are white), the
    engraved line from the dial to the ping display that turns blue while Skippr carries the match, crosses on every fifth degree with their true positions, squares where a route bends, 79 and 10 ms on the two parts of the
    route, a scale on the routes, a line from the slow step to the answer of the test, and SKIPPR as a Code 39 barcode. Parts: screws, slots, rulers, corner marks. No invented codes or small print, and blue stays Skippr's colour.
166. **`PROJECT.md` tells the whole project in one file.** The user asked for it on 2027-01-02. It repeats what the other documents say in short and links to them, so a change of a rule or a number has to reach it
    too. It names no key, no address of the server or the database, and no mail address. While writing it, `tests/server.rs` failed in 2 of 4 runs, each time in another test, and never with one test at a time (2 runs).
167. **On Windows, pathrelay now looks at a packet before it takes it.** Two reasons made `tests/server.rs` fail (decision 166). The tests waited only 20 ms for an answer: a fresh server's first one took 0.6 ms on a calm PC,
    but 109 ms and up to 928 on an overloaded one. They now wait until it is there. And a wait that runs out on Windows can swallow a packet that arrives at that moment, as decision 143 saw in the simulated network. Side by side
    on a busy PC, 26 of 2016 replies were lost that way, all where a wait of 200 ms ended, and 0 of 2016 when `net::receive` peeks first. In a match this hardly matters, because packets come far more often than every 200 ms.
    Linux doesn't need it, so the server stays as it is. Before, 1 of 6 runs of these tests passed on an overloaded PC, now 12 of 12. `tests/paths.rs` measures real milliseconds and still needs a PC that isn't busy.
168. **An outside review of version 0.4 was checked point by point, and only what fits went in.** The user sent it on 2027-01-02 and didn't want it simply added. The text was cut off at the start of its chapter 5. It was
    written from the document alone, so some points only showed that the document was unclear. Right: one server is a single point of failure, Google's 10 GB are a real limit, a second program should check the messages, and a fair
    comparison is still missing. Already there, and now written down in `PROJECT.md`: a tag over the whole packet, a number that is never used twice, each number accepted once, no answer for strangers. Wrong: that the way through
    Google asks again and again, that each PC needs a second connection, and that a stranger can make the server do expensive public-key work. There is none in it: turning a forged hello away takes 4.4 microseconds with 8 keys.
169. **What the way through Google uses was measured, which replaces the estimates in 131 and 140.** 40 logged matches: 5.1 KB/s in 30 packets down, 1.0 KB/s in 31 packets up, 41 minutes in the middle. Google counts everything it
    sends, with the WebSocket and the encryption around it (<https://firebase.google.com/docs/database/usage/billing>). A packet of 181 bytes is 415 to the reader and 47 back to the writer, one of 34 is 219 and 47, a probe or its
    answer 169 and 46, each message plus 22 to 40 for TLS. So a match costs 20 to 23 MB while the lanes are only measured and 140 to 155 MB when both copies go through Google. The review's 22 MB for a match is only right for the
    first case. `detour.py` with 8 players on all lanes (612 messages a second in, 596 out, a stand-in database on the same PC) used 17 % of one core of an i5-11400H; a message took 4.3 ms in the middle, 99 of 100 under 8.7.
170. **`pathrelay/tests/wire.py` checks the messages from outside.** It has its own ChaCha20, Poly1305 and HChaCha20, tested with the published examples, and needs only Python. As the PC it checks the handshake, a probe, a game packet in
    both directions, a copy, a forbidden address, every single byte changed, and how late a packet may be. As the server it checks that the client never uses a number for two different packets, sends each game packet over two paths,
    and starts anew after a second of silence. To test the test, two mistakes were planted in copies: both ends leaving the readable head out of the tag, and a counter that starts over. It caught both.
171. **These stay as they are, although the review suggests otherwise.** No version byte: a new format gets a new kind or label, and the other side ignores it. No new keys during a match: a match uses about 300,000 of 2^64 numbers. No
    shorter packet: the suggested one leaves out the connection and Riot's address, which the server needs. No check for copies that marks a number before the tag is checked: a forged number could then shut out real packets. Google
    isn't limited to packet loss, because on the evening it was made for (31 December, 21:48) League lost 0 of 8,878 packets while its ping was over 280 ms. And it keeps two copies: one connection alone reached 226 and 236 ms, two together 135.
172. **No second server for now.** If the one in Brussels fails, pathrelay ends after 10 silent seconds and the normal route carries the match. Amsterdam, as suggested, isn't among the five regions the account allows, and those five share the
    way into Microsoft's network (128), so a second one there would only help against a broken machine. It makes sense once there is a free place without a card outside that network, or regular players who rely on it. Then the app has to
    choose the server first and the paths second, and `server.txt` has to hold more than one.
173. **The repo is public again.** The user asked for it on 2027-01-02. Before that, every version of every file was searched for the keys (as hex, base64 and raw bytes), the server's and the database's address, and mail addresses. None was
    there, and every commit carries GitHub's own no-reply address. The installer stays off GitHub, because it holds both addresses. The older repo with the first history stays private.
174. **A second review, this time of the code, was checked the same way (2027-01-02).** It was cut off again, at "Threads". Of its points about the program none was a fault that a player could meet. Already there: 2 GB of swap while the
    server builds (57), `rust-version = "1.75"` (clippy finds nothing newer in the code, and does when it is planted), a restart of the service half a second after a crash, no rights for `detour.py`, threads of its own for the way through
    Google. Wrong: that `net::receive` still loses packets (0 of 2016, see 167), that one slow answer counts as the path's time (a 40 ms path with one answer of 300 is taken for 72, 68 and 65 ms, then for 40 again), that the door can
    fail unseen (20 silent seconds switch the relay off with a message), and that numbers run out after a minute (2^32 of them last over a year, and there are 2^64). Not needed: a firewall rule. Windows has none for Skippr or
    pathrelay, and matches ran through it.
175. **A port for each socket stays.** The review feared a limit of 1024 sockets for one wait on Windows and wanted one socket for each range of ports. Tried with pathrelay's own `poll::wait`: a packet for the last of 6000 sockets was found
    200 of 200 times. `FD_SETSIZE` only belongs to `select`. What does grow is the time: 0.2 ms with the 501 sockets each door has, 0.6 with 1002, 15 with 6000, so more ports should mean more doors. And one socket can't stand for many
    ports: a packet for the next port doesn't reach it, and `IN_PKTINFO` tells the address and the card, not the port.
176. **No limit for hellos.** A server with 8 keys and one player with 16 paths on the same PC, 5 seconds each: 0.20 ms without false hellos and with 10,000 a second, 0.25 with 30,000, 0.29 with 60,000, 5.9 with 120,000, and no probe lost.
    The review's cookie would save a part of the 4 microseconds each one costs, but not the time to take it in, and a flood that fills the line can't be stopped on the server at all. With 8 places a table for looking up connections
    gains nothing either.
177. **What the reviews found was mostly in the documents.** `PROJECT.md` said that another match server counts from the next match, but since decision 138 each match starts on its normal route, and the relay takes the new server in the same
    match (test `ANewMatchServerIsTakenToo`). It read as if all PCs had one key, and didn't say what the service does after a crash or what is stored about players. One point is right and still open: while Skippr carries a match, it
    compares with the normal ping from before. Going back for 20 seconds every 3 minutes, as suggested, would put a ninth of a bad evening on the bad route. A short look every 10 minutes, and only if there is much to win, would do.
178. **While Skippr carries a match, it now looks back at the normal route, which ends the limit in 139.** Only League can measure that route, so the match has to go back to it for a moment: the service gives the
    address back, pathrelay keeps running and measuring, and League's next reading, at most ten seconds later, is about the normal route. If that isn't at least 5 ms better, Skippr takes the match again at once. Two good readings in
    a row keep the match on the normal route, and two that are more than 15 ms worse than Skippr was bring Skippr back without another minute of measuring. A look ends after 30 seconds at the latest. Tried with the real pathrelay:
    the address went back and came again 3 of 3 times within 0.05 s, and 50 of 50 packets arrived afterwards on the same sockets.
179. **The first look comes after 2 minutes, the next ones every 20, and only if the ping through Skippr is 70 ms or more.** The review suggested 20 seconds every 3 minutes, and the first plan here was every 10 minutes. 63 of League's logs
    (16.8 hours on the normal route) said otherwise. There were 20 bad stretches, and the route recovered within the same match in 10 of them. 6 of 8 recoveries after a takeover began within 50 seconds, so an early look finds most of
    them. And 7 of 13 good moments of 20 seconds were over again within 260 seconds, so more looks mostly cost time.
180. **What it wins is small.** 55 logged matches were played again through the app's own code, with a steady ping through Skippr. At 65 ms it never looks. At 71, 75, 80 and 89 ms the average ping falls by 1.6, 2.1, 2.5 and 4.2 ms. Without the
    one match that gained most it is only 0.2, 0.4, 0.6 and 2.0. The worst match lost 1.4 to 1.7 ms. Each match has 1.2 looks and 10 to 15 seconds over 90 ms because of them. The logs hold few bad evenings, so this has to be
    looked at again after some real ones.
181. **What a reviewer found in it, and what was done.** A log that fell silent after a relapse ended the app with an error. The button, pressed while a look began, could be undone. One bad reading could raise what Skippr has to beat. And
    a look could be undone by an estimate: the fastest path plus 10 ms can promise less than League really shows. Now the way from the server to Riot counts as what League showed through Skippr in this match, but at least 10 ms. Each
    of these had a failing test first. 12 mistakes planted in the rules were all noticed by the tests.
182. **An idea that isn't built: look while the player is dead.** Riot's own interface on the PC (Live Client Data) tells when the player respawns, so a look could cost nothing that matters. It needs a check of Riot's rules first.
183. **The silver design is the app's look from now on (2027-01-02).** The user chose it from the previews ("build this ui": `docs/design/steel/steel.html`, with the small details). The app draws everything itself, so it needs no pictures
    of metal and stays sharp at any size. The old window, its two fonts and its map of dots are gone. Normal text is Bahnschrift, which every Windows 10 and 11 has, and Segoe UI if it is missing.
184. **The window has the shape of its metal.** Windows cuts its corners off with a region. A see-through window would have given soft edges and a shadow, but Windows then copies the whole window each time something in it changes, which
    costs most exactly when the map moves. The small windows are see-through, because they hardly ever change. The shape always includes the two blue plates behind the window. A shape that changes with each press would flicker.
185. **The window keeps its proportions** and can't get smaller than 784 x 501. On a small screen it starts smaller.
186. **A press while it connects cancels.** Before, the button was dead until the server had answered or ten seconds were over.
187. **On means what the user wants, not which way the game takes.** While the app changes between both ways it used to say "Connecting", as if it had been off. `Status.TurnedOn` keeps the dial blue during such a change.
188. **The app remembers which readings went through Skippr** (`Ways`), because League's log doesn't say that. So the strip of the last minutes shows both ways in two colours. A reading right after a change still belongs to the old way:
    the display then says "Your route just changed" instead of a gain that isn't real yet.
189. **Only measured times are on the map and the Routes page.** The preview had a time for the stretch from the server to Riot. The app shows it as the difference between League's ping and the path's time, and only while both are known.
190. **Things only move while the window is used.** Behind a game nothing moves. The look every two seconds then takes less than 10 ms of one processor core, measured with the window open and hidden.
191. **A scale that is too short grows.** The strip ends at 150 ms and the Routes page at 180 ms, but real bad evenings had over 300. Then the whole scale changes, so that no bar is cut off unseen.
192. **Messages are at most two lines long.** That is the room under the dial. "So Skippr was turned off" went, because the line above already says that Skippr is off.
193. **The long start animation is only shown once,** after installing. `settings.txt` remembers it (`greeted`). After that there is the short one. It only plays when the window opens, not when Windows starts Skippr in the tray.
194. **Up to 90 ms to the Skippr server counts as good in the lag test.** The limit was 60 ms, and the real paths take 61 to 79, so the test called a normal server slow. 90 ms is where the lag begins that Skippr is there for.
195. **If nothing answers at all, the test blames nobody.** Router, provider and the links abroad all silent means that the PC is offline. A router that ignores pings while the internet works is no fault either.
196. **What the old window had and the new one hasn't:** the search field at the top (it is on the page Games now), the map of the world, the comparison with the last match without Skippr, the share of steady readings, and the list of parts on
    the page Relay. None of them helped to decide anything. Messages in the corner stay 10 seconds instead of 5, and wait while the mouse is on them.
197. **A question has the safe answer as its blue button,** which also Enter and Esc press. The other button says what it does: "Turn off and quit".
198. **Blue means it really works, everywhere.** The review found a blue dial while the server was silent, and a gain on the display that belonged to the other route. Now `Status` alone says whether Skippr is on and works (`Works`) and whether
    the match goes through it (`Carries`), and the dial, the map, the small window and the icon all ask it.
199. **A server that doesn't answer is said after 10 seconds.** "Finding the fastest routes" stayed on the screen for as long as the server was silent. After 10 seconds it says that the server doesn't answer and that the game keeps its normal route.
200. **Skippr notices when a match doesn't come through it.** The address can be taken while League still sends its packets past it. Then nothing is blue, and the line says "Your match isn't using Skippr yet."
201. **A message that comes during a match is told after it.** Before, it was lost, for example that Skippr had been turned off. Only the last one is kept.
202. **Quitting while it connects waits for that.** The app used to end in the middle of it, which could leave the service running.
203. **One lost ping of ten is no fault in the lag test.** Routers answer pings last, so one can always get lost. Two are a fault.
204. **A route is known by its time and by whether it goes through Google.** Two routes can take the same milliseconds, and the wrong one was marked as in use.
205. **The small window next to the clock was 2 pixels wide the first time it opened, and that ended the app.** It was moved into its corner before Windows had given it a size. No test had ever opened it, they only drew it. Now one opens it,
    closes it, opens it again and takes pictures of it, and another one opens the installer's window.
206. **The app's tests run in six groups at the same time.** One group had grown to over 80 seconds, mostly for the pictures. All together now take about 45.
207. **Version 0.5.0.** The new app and the one before both said 0.4.0, so nobody could see which one is installed.
208. **Skippr keeps its own proof.** An outside review was right that two good matches prove nothing. During every match it now notes each of League's readings next to what Skippr measured in the same ten seconds: the two paths in use, the
    fastest direct one and the fastest one through Google. That is a file a month on this PC (`proof-2027-01.csv`, about 1 MB), without any address. `tools/proof.py` draws the conclusion.
209. **The first look of a match comes in any case until there are eight.** What the normal route took before Skippr took over flatters Skippr, because it only takes over in a bad moment: replayed on 12 matches with Skippr at a steady 89 ms, that
    promised 27 ms and the rest of the match gave 11. One reading of the normal route two minutes later had the right sign in 11 of 12. So the first eight matches that Skippr takes over get their look even below 70 ms (see 179). Each costs about
    ten seconds on the normal route and about four packets. The review's own test, changing every two minutes, would have made the good matches worse: 53 to 68 ms on average.
210. **What counts as proof was fixed before there was any.** In the first 8 looks, from at least 4 evenings, the normal route has to be 5 ms slower in at least 7. Luck does that in 3.5 % of all tries. A tie counts against Skippr. With three or four
    bad matches a week this takes three to five weeks.
211. **League is found wherever it is installed.** Skippr only looked for `Riot Games\League of Legends` at the top of each drive. Now it first reads the folder that Riot's client has noted in `ProgramData`, which the Games page used already, and
    nothing there is changed. The folder counts even before the first match has made its log folder.
212. **A lost key can be had again, and a wrong one isn't made in silence.** Without `keys.txt`, the app made a new key that the server didn't know, so nothing ever answered and nobody could see why. Now it only makes one while there is no server
    built in. Otherwise it says that the key is missing, and the installer asks for it. The server keeps the first PC's key in `pc0.txt` like the others, and the installer takes place 0 too.
213. **Removing the key takes a second question.** It was one switch in the removal window, and it happened by mistake once. The second window says what it costs, and its main button keeps the key.
214. **A friend can send a report with one button.** After the lag test, **Copy report** puts one chat message on the clipboard: versions, state, ping, the four results, the routes and the last 30 readings. It holds no address, folder,
    name or key, and is under 2000 characters, which is what Discord takes. It is never sent by itself. The button only shows once there is a result, so nobody sends a report without the test.
215. **Version 0.6.0:** the proof log, and what other PCs need: League in any folder, a key that can be had again, the report.
216. **Skippr updates itself, from GitHub.** A friend's PC could only get a new version by hand. GitHub costs nothing and needs no card. Every Skippr reads one small text there, `release/notice.txt`, at its start and every six hours, and
    after half an hour if that failed. The update is the installer without `server.txt`, because everybody can download it. It leaves the address, the key and the settings that are there.
217. **Only the maker's signature counts.** The notice is signed with RSA (3072 bits, SHA-256), which .NET already has, so nothing new was written for it. It names the update's size and SHA-256, and a number that only goes up. So a page that
    somebody took over can neither bring another program nor an older, weaker version. The key lies outside the project's folder, so that no copy of the folder holds it.
218. **The update is there before the question.** It is about 1 MB. So "Update now" starts it at once, and no window has to show a download. Out of sight it only says once that there is an update, and "Later" means tomorrow.
219. **A suggestion has its "yes" on the blue button,** unlike a question (197). Esc still changes nothing.
220. **Ending Skippr is a polite ending, not a lock.** After the notice says so, a running Skippr turns itself off and closes, and from then on only a goodbye comes. It remembers that without internet, and asks again at each start, because it can
    be taken back. Started by Windows it stays silent. Whoever changes the program can get around this, but not around a key that was taken off the server.
221. **Nothing of this happens during a match.** Not the look for a notice, not the download, not the question, not the ending.
222. **`release.ps1` publishes nothing that failed a test.** A version that can't start could never update itself again, so this matters more than speed. It also refuses if the update holds the server's address, if something isn't
    committed or pushed, or if the key doesn't belong to the app.
223. **It was rehearsed with real programs under another name** (`SkipprRehearsal`), so that this PC's Skippr stayed untouched: installed 0.7.0, updated to 0.7.1, ended, opened again, ended without internet, removed. 48 seconds.
224. **Version 0.7.0.** It has to be installed by hand once more. All after it can come by themselves.
225. **The first notice is there before the first update.** A PC with 0.7.0 already listens, so Skippr has to be able to end before a 0.7.1 exists. The notice names 0.7.0 itself. No PC asks GitHub for that file, because only 0.7.0 and
    later can read a notice.
226. **A third review was checked point by point, and most of it was wrong.** It said itself that it couldn't open many of the files. Wrong, each tried out: that a quiet game makes Skippr connect again (one connection in 48 seconds without a game),
    that 20 copies of a hello get 20 different answers (one), that a slow PC sends more probes (fewer), that a label with a letter too few goes unnoticed (it doesn't compile), and that the encryption's arithmetic may be off (3,238 tags like
    Python's, most of them at the edge where the numbers wrap around). Right: the next four points. Not taken over: starting the 750 ms again when another spare leads. With two equal spares the game then stays on a path of 300 ms for the
    whole minute of the test, and now it leaves after 1.25 seconds.
227. **An evening counts once in the proof. This replaces 210 and the number in 209.** The looks of one evening aren't independent, because the same route is slow in all of its matches. Eight looks from four evenings could be passed by luck in 6 to
    25 % of all tries, and not in 3.5. Now it takes the first look of each of the first eight evenings, and the normal route has to be 5 ms slower on seven. Later looks of an evening don't count, because the app only asks for them while
    its ping is high. An evening ends at 4 in the morning. This could still be changed fairly, because there was no look yet. The review's own rule, over four evenings, could never have proven anything: its best result is 6.25 %, and the limit is 5.
228. **A damaged line costs the proof that line.** After a power cut the last line can be cut off, glued to the next one, or full of zeros, and `proof.py` ended with an error. Now it leaves such lines out and says how many. Tried with a line cut off at
    every possible place.
229. **Trading a bad port is tested now.** Nothing noticed when it was switched off. Which port to trade is a rule in `select.rs`, and how long a port is tried is a setting like the number of paths, so that a test doesn't take half a minute. What
    Skippr does is the same: 30 seconds, one and a half times the best. Eight planted mistakes were all noticed. The lanes through Google are traded too if they are that slow, which was so in 1 % of the 108 readings so far. That
    costs a new connection to Google each time, so it has to be looked at again if it turns out to be common.
230. **The README says what Skippr can't do,** above all that it isn't proven yet.
231. **Version 0.7.1:** the proof counts evenings. The server stays as it is.

# Skippr: the whole project in one file

As of 2 January 2027, version 0.6. This file explains the project from start to finish. Keys, passwords, the server's address and the
database's address are left out on purpose.

**Contents**

1. [In short](#1-in-short)
2. [The problem](#2-the-problem)
3. [The idea](#3-the-idea)
4. [What happens during a match](#4-what-happens-during-a-match)
5. [The parts](#5-the-parts)
6. [The rules and numbers](#6-the-rules-and-numbers)
7. [The messages between PC and server](#7-the-messages-between-pc-and-server)
8. [Security](#8-security)
9. [The app](#9-the-app)
10. [The installer](#10-the-installer)
11. [The server](#11-the-server)
12. [The way through Google](#12-the-way-through-google)
13. [The code](#13-the-code)
14. [Build and test](#14-build-and-test)
15. [Results so far](#15-results-so-far)
16. [The design](#16-the-design)
17. [What was tried and dropped](#17-what-was-tried-and-dropped)
18. [History](#18-history)
19. [Limits, risks and open points](#19-limits-risks-and-open-points)
20. [What comes next](#20-what-comes-next)
21. [Words used here](#21-words-used-here)

---

## 1. In short

| | |
|---|---|
| **What it is** | A Windows app with one button that gives League of Legends a faster way out of the country when the provider's links are crowded |
| **Who it is for** | One player in Algeria on EUW, and up to 7 more PCs on the same server |
| **How** | A relay of its own: the PC sends the match over the 2 fastest of 20 paths to a server in Brussels, which passes it to Riot |
| **What it touches** | Only League's match traffic. Browsing, downloads and the router stay as they are |
| **What it costs** | Nothing, and no card: a student account at Azure and Google's free Firebase plan |
| **Made with** | C# and WPF (app), Rust (relay), Python and Bash (server). No libraries, drivers or downloads |
| **State** | In use. The new silver design is built into the app, and the new installer is ready |
| **Code** | <https://github.com/wadjihcs/Skippr> (public) |

Former names: League Relay, then PingShift, and Skippr since 29 December 2026.

## 2. The problem

The ping was fine during the day and bad on some evenings. Three things could cause that: a farther match server, something at home, or
crowded links outside. So the first step was measuring, before anything was built.

**What the 38 logged matches from December said**

| Time of day | Matches | Typical ping | Matches with many readings over 100 ms |
|---|---|---|---|
| Day, 06-18 | 26 | 45 ms | 0 |
| Evening, 18-21 | 7 | 41 (cable) and 65 ms (Wi-Fi) | 1 |
| Night, 21-01 | 4 | 63 ms | 2 |
| After 01 | 1 | 49 ms | 0 |

League's log also says how the PC was connected. Two of the evening matches used a cable, all others Wi-Fi.

**Two lags caught live on 26 December**

| Place | During the lag |
|---|---|
| The game | 120 to 150 ms |
| The router | 1 to 2 ms |
| The provider's first device | 3 to 6 ms |
| The links abroad | 115 to 355 ms, many pings unanswered |

**Verdict: `NETWORK-EDGE`.** The server was always the same one, and the home and the first part of the provider's network were fine. The delay begins
where the provider's network meets the links abroad.

**The discovery that made the relay possible:** the provider spreads connections over several links. A connection keeps its link, and some links are fast
while others are crowded. Over a whole evening, at least 2 of 16 connections were under 70 ms in 99.6 % of 678 rounds. League only has one
connection, so each match is a matter of luck.

More: [verdict](docs/diag/verdict.md), [evidence](docs/diag/evidence.md).

## 3. The idea

Open many connections instead of one, measure them all the time, and send the match over the best two.

```text
                                   16 direct paths
                          ┌──────────────────────────────┐
  League ──► Skippr ──────┤                              ├──► Server in ──► Riot's
  (your PC)  (your PC)    └── 4 paths through Google ────┘    Brussels      match server
                              (Firebase, in Belgium)

  Every packet goes out twice, over the two fastest paths. The first copy counts, the second is dropped.
```

A server abroad is needed because the PC can't leave the crowded links without something on the other side.

There is also a picture: [docs/parts.svg](docs/parts.svg).

## 4. What happens during a match

1. **You press the button once.** Skippr checks that the server answers. The very first time, Windows asks for permission to install Skippr's service.
   Then the app says "Ready", and nothing runs until a match starts.
2. **The match starts on your normal route.** Skippr opens its 20 paths next to it and measures each one four times a second. After a minute it also knows
   how fast your normal route is, from League's own log.
3. **If Skippr is faster, it takes over.** It has to be at least 5 ms faster for 10 seconds. The change costs about two packets and no reconnect.
4. **Your packets** are encrypted, sent over the two fastest paths, decrypted on the server and passed to Riot. The answers come back the same way.
5. **It keeps checking.** If a path gets worse, another one replaces it. If Skippr is more than 15 ms slower than your normal route was for 30 seconds, the
   normal route takes over and the comparison starts again.
6. **It looks back at your normal route.** If your ping through Skippr is 70 ms or more, the match goes back to its normal route for about ten seconds: two minutes
   after Skippr took over, then every 20 minutes. If that route has recovered, the match stays there. If not, Skippr takes it again at once. On the first eight
   evenings one look comes in any case, because Skippr is collecting proof (chapter 15).
7. **The match ends.** The paths close and the app is "Ready" again.

**If something breaks, you are back on your normal route.** pathrelay ends after 10 silent seconds, and the Windows service gives the address back as soon as
pathrelay ends. That covers a dead server, a crash and a killed app. If the service itself crashes, Windows starts it again after half a second, and the first thing it
does is give the address back.

### How Windows hands the game's packets to Skippr

Riot's match server has the address 162.249.72.5. While Skippr carries the match, its Windows service gives **your own PC** that address, on the network
card that only exists inside Windows (loopback). Windows then delivers the game's packets to the program that listens there: pathrelay.

So there is no driver, no capturing of packets and nothing inside the game. Windows' firewall needs no rule, because these packets never
leave the PC. The address is never saved, so a restart of Windows clears it.

## 5. The parts

| Part | Runs on | Made with | What it does |
|---|---|---|---|
| **Skippr.exe** | PC | C#, WPF | The window, the tray icon, the decisions, and the PC's end of the way through Google |
| **Skippr's Windows service** | PC | The same program | Takes and gives back the match server's address |
| **pathrelay.exe** | PC | Rust | Listens for the game, encrypts, measures, and sends over the best two paths |
| **pathrelay** | Server | The same Rust code | Decrypts, drops the second copy, talks to Riot |
| **detour.py** | Server | Python | The server's end of the way through Google |
| **Realtime Database** | Google, Belgium | Firebase, free plan | Passes encrypted messages between the two |
| **Skippr-Setup.exe** | PC | C# | Installs, updates and removes the app |

## 6. The rules and numbers

**When the way changes** (`Domain/SpeedCheck.cs`)

| Rule | Value |
|---|---|
| Time on the normal route before it can be compared | 1 minute |
| Skippr takes over if it is faster by at least | 5 ms, for 10 seconds |
| Skippr gives the match back if it is slower by more than | 15 ms, for 30 seconds |
| Too slow if the normal ping isn't known | over 200 ms |
| Added for the last part, from the server to Riot | 10 ms (measured from Brussels), or more if League showed more through Skippr in this match |

**When it looks back at the normal route** (`Domain/LookBack.cs`)

| Rule | Value |
|---|---|
| Only if the ping through Skippr is at least | 70 ms. On the first eight evenings, the first look of a match comes in any case, once an evening (`UseCases/Proof.cs`) |
| First look, and the ones after it | after 2 minutes, then every 20 |
| The normal route keeps the match if it is better by at least | 5 ms, in two of League's readings in a row |
| Skippr gets it back later if the route is worse than Skippr was by more than | 15 ms, in two readings in a row |
| A look ends at the latest after | 30 seconds |

**When something is wrong** (`Domain/RelayHealth.cs`)

| Rule | Value |
|---|---|
| The app looks at everything | every 2 s, or every 10 s when it is hidden and off |
| The server counts as gone after | 3 misses in a row, about 6 s |
| The match gets no answer | under 1,000 bytes in 20 s during a match |
| pathrelay ends by itself after | 10 silent seconds |

**How the paths are chosen** (`pathrelay/src/domain`, `client/prober.rs`)

| Rule | Value |
|---|---|
| Paths | 16 direct and 4 through Google |
| Copies of each packet | 2 |
| Measured | every 250 ms |
| A path is dead after | 2 s without an answer |
| Cost of a path | its time + 4 × its jitter + 200 × its loss (0 to 1) |
| A spare path replaces one in use if it is | 10 % and 5 ms better, for 0.75 s |
| The worst unused path gets a new port if | it costs over 1.5 times the best and is 30 s old, checked every 5 s |

**What counts as good in the app** (`Domain/Grade.cs`)

| | Good | Fair | Bad |
|---|---|---|---|
| Ping | under 60 ms | up to 90 | over 90 |
| Jitter | under 5 ms | under 15 | 15 and more |
| Packet loss | under 0.5 % | under 2 % | 2 % and more |

**Ports:** the game uses UDP 7000-7500 and 5000-5500, the server listens on UDP 51900, and the way through Google uses TCP 443.

## 7. The messages between PC and server

Everything is UDP. **Each PC has its own secret key** of 32 bytes. Only that PC and the server have it, and it is never sent.

| Packet | Contents | Size |
|---|---|---|
| Hello, from the PC | kind, 16 random bytes, tag | 33 bytes |
| Welcome, from the server | kind, first 8 of those bytes, 16 random bytes of its own, tag | 41 bytes |
| Data | kind, connection (8), number (8), encrypted message, tag (16) | 33 bytes + message |

All 32 random bytes go into the keys of the new connection. The PC's first 8 are also the connection's name, so the server knows whose packet it is.

There are three kinds of message inside a data packet:

| Message | Contents |
|---|---|
| Game | the game's port, Riot's address and port, and the game's own packet |
| Probe | a number, and whether this path should carry the game |
| Answer | the same number |

So a game packet grows by 42 bytes: 33 for the data packet around it, and 9 that say which of the game's ports and which server of Riot's it belongs to.

**What these messages can rely on**

| Rule | How |
|---|---|
| Nothing can be changed on the way | The tag covers the whole packet, also the first 17 bytes that anyone can read (kind, connection, number) |
| A number never stands for two different packets | It counts up from 1, and each connection and each direction has its own key. The second copy is the same packet byte for byte |
| Each number is accepted once | That drops the second copy, and also stops anyone who recorded packets and sends them again. A late packet counts up to 1,984 numbers back, about 18 seconds |
| A forged packet can't shut out a real one | A number only counts as used after the tag was checked |
| Strangers get no answer | Without a key there is only silence. Turning one away costs the server about 4 millionths of a second, even with 8 keys to try. In a test, 60,000 false hellos a second made a player's way 0.1 ms slower |
| The keys don't wear out | They are new for every match, and after any second of silence. A match uses about 300,000 numbers, and there are 2^64 |
| A new version can't be mixed up with the old one | There is no version number. A new format gets a new kind or new labels, and each side ignores what it doesn't know |

The code is in `protocol.rs` and `session.rs`. PC and server have to be updated together if it changes. The labels inside still say "pingshift", because the
server knows them by that name.

## 8. Security

- **Encryption:** ChaCha20-Poly1305 (RFC 8439), written for this project. It passes the standard's own test values, and 204 random packets matched OpenSSL's byte
  for byte.
- **Checked by a second program.** `pathrelay/tests/wire.py` speaks the same messages without using any of pathrelay's code, once as the PC and once as the server. A mistake
  that both ends of pathrelay share would show there.
- **New keys for every connection,** and a different one for each direction.
- **A key for each PC.** One PC can't see or disturb another one's match.
- **Only Riot can be reached.** The server and the Windows service both accept only Riot's 12 networks (`riot.txt`). A stolen key could play through the server
  and do nothing else.
- **Both server programs have no rights.** pathrelay and `detour.py` can't read other files or change anything outside their own folders. `detour.py` never sees a key, and there is no
  Google login on the server that could be stolen. There is no remote login (SSH); only UDP 51900 is open.
- **The Windows service checks every order,** because any program of this user could start it. Its copy lies in a folder only administrators can change.
- **Nobody else can send an update.** The notice about a new version is signed with a key that is only on the maker's PC (RSA, 3072 bits), and it names the file's SHA-256. The app starts no other file, and an old notice
  never replaces a newer one.
- **Google can't read anything.** Packets are encrypted before they get there. PC and server meet under a name of 64 characters that is a one-way hash of the key.

**What is stored about players:** on the server no names, no matches and no addresses. The server's log only says when something starts or fails. Google's database keeps the last encrypted message of each path.
As with any internet service, Microsoft and Google can see which addresses connect, and so can GitHub, where Skippr looks for updates. The notes for the proof stay on the player's own PC.

**Weak points, honestly:**

- If a PC's key is stolen, traffic recorded earlier can be decrypted. League encrypts its own traffic as well.
- Whoever knows the database's address could use up its free 10 GB a month. They couldn't read or change a match.
- Somebody who knows the server's address could flood it. With 120,000 false hellos a second a player's way got 6 ms slower in a test; a flood that fills the line would stop it. Then the normal route
  takes over.
- The programs have no signature that Windows knows, because that costs money. Windows warns about it on other PCs. An update that Skippr gets by itself brings no such warning.
- Whoever steals the key that signs updates, and can also change this project on GitHub, could send a program of their own to every PC. Losing that key is less bad: then updates go out by hand again.

**What never goes to GitHub:** keys, `server.txt` (the server's and the database's address), `server-setup.txt` (holds keys), the installer in `dist/`
(holds the addresses), and the key that signs updates (`.skippr` in the user's folder). The update itself is on GitHub, and holds none of them.

## 9. The app

### Pages

| Page | What is on it |
|---|---|
| **Home** | The map with your normal route and the one through Skippr, and the times measured on them |
| **Games** | League of Legends and your other games. Only League works with Skippr so far |
| **Routes** | How fast each of the 20 routes to the server is, and which two your game uses |
| **Test** | The lag test |
| **Settings** | Three switches, see below |

The left side is the same on every page: the dial that turns Skippr on and off, what it does right now, and your ping. Below the pages are the last five minutes, with
how much the ping jumps and the lost packets.

Next to the clock there is an icon with a small window: ping, on and off, open and quit. Messages in the corner stay for ten seconds. During a match none comes: the last one waits for its end.

### What the dial shows

| State | Text | Dial | Meaning |
|---|---|---|---|
| Off | Skippr is off | grey | Your game uses its normal route |
| Connecting | Connecting | white, turning | It checks the server. A press cancels it |
| On, no match | Skippr is on. Ready for your next match | blue | Your next match gets the faster way |
| On, your normal route is as fast | Skippr is on, and both times | blue | Your match stays on its normal route |
| On, and it carries the match | Skippr is on. Your game uses the two fastest routes | blue, and the ping too | The match goes through Skippr |
| On, but the server is silent | Skippr is on. The Skippr server doesn't answer | white | Your match keeps its normal route |
| The server stopped during a match | Skippr has a problem | white | It couldn't be switched off cleanly. Press the dial |
| Turning off | Turning off | grey | Your normal route comes back |

**Blue always means that Skippr is on and works.** The ping display only turns blue while the newest reading really went through Skippr.

If ShadowPing or Cloudflare is on, Skippr says so and stays off. Only one of them can carry the game.

### The lag test

It looks at four places, from your home outwards, and is light enough to run during a match.

| Step | What it does | Good is |
|---|---|---|
| Your router | 10 pings | under 10 ms, and at most one lost |
| Your provider | 10 pings to its first device | under 30 ms |
| Links abroad | 16 connections at once to a public DNS server | 12 or more under 70 ms |
| Skippr server | The fastest path in use | up to 90 ms |

After the test, **Copy report** puts everything a helper needs on the clipboard, as one chat message: versions, state, ping, the four results, the routes and the last 30
readings. It holds no address, no folder, no name and no key. Skippr never sends it anywhere.

### Settings

| Switch | At first |
|---|---|
| Open when Windows starts (waits in the tray) | off |
| Tell me when League opens | on |
| Keep running when I close the window | on |

### Where the numbers come from

Ping, jitter and loss come from League's own log, `GameLogs\...\*_netstats.csv`, which League writes every 10 seconds. Skippr only reads it. The times of the routes
come from pathrelay, and the last stretch on the map is the difference of the two. Nothing in the app is estimated, except the lines on the map: they are a picture, because
nobody knows the real course of the cables.

### Files on the PC

| Place | What |
|---|---|
| `%LOCALAPPDATA%\Programs\Skippr` | The app, pathrelay, `server.txt`, and a copy of the installer |
| `%LOCALAPPDATA%\Skippr\keys.txt`, `relay.key` | This PC's key. **Don't delete it:** the server only knows this one |
| `%LOCALAPPDATA%\Skippr\settings.txt` | The settings, the average of your normal route, and whether the long start animation was shown |
| `%LOCALAPPDATA%\Skippr\proof-2027-01.csv`, one for each month | The notes for the proof: League's readings next to Skippr's. About 1 MB a month |
| `%LOCALAPPDATA%\Skippr\notice.txt` | The newest notice from GitHub: which version is out, and whether Skippr has ended |
| `C:\Program Files\Skippr\Skippr.exe` | The service's own copy |
| Windows service `Skippr` | Only runs while a match goes through Skippr. "Stopped" is normal otherwise |

### Words it can be started with

| Word | What it does |
|---|---|
| `--tray` | Opens in the tray |
| `--server-setup FILE` | Writes the text that sets up a new server. It holds this PC's key |
| `--server-update FILE` | Writes the text that updates a server. It holds no key |
| `--install`, `--uninstall` | Puts the Windows service in, or takes it out |
| `--service` | Used by Windows only |

## 10. The installer

`Skippr-Setup.exe` is one file of about 1 MB and a program of its own. The newest is version 0.7.1. From 0.7.0 on, Skippr updates itself.

- It installs for one user and needs no permission. Only the Windows service asks, the first time you turn Skippr on.
- It is the same file for everybody. It holds the server's address but never a key.
- On a new PC it asks for the key the server made for it, and doesn't install without one.
- It closes the running app by itself, but never during a match.
- Removing works from Windows' **Installed apps**. It keeps your key and settings unless you say otherwise, and asks once more before it deletes a key.

**Updates.** Skippr reads `release/notice.txt` on GitHub when it starts, and every six hours while it runs, but never during a match. If there is a newer version, it gets the file first
and then asks: **Update now** or **Later**, which means tomorrow. The update is the same installer without the server's address, so the one on the PC stays, like the key and the settings.

**Ending Skippr.** The same notice can say that Skippr has ended. Then a running Skippr turns itself off and closes, after the match if there is one. From then on only a goodbye comes, with a button to remove it,
even without internet. It can be taken back. This is no lock against somebody who changes the program: for that, take their key off the server.

One command does each of these: `release\release.ps1 new`, `end` or `reopen`. See [docs/server.md](docs/server.md), part 7. **It only works while this project is public on GitHub.**

**Giving Skippr to someone else:** get their key from the server (`pc1.txt` to `pc7.txt`), and send them the two lines privately together with the installer.
Never send them your own key. The steps are in [docs/server.md](docs/server.md), also for a PC that lost its key.

## 11. The server

| | |
|---|---|
| Where | Microsoft Azure, Belgium Central (Brussels) |
| Account | Azure for Students, without a card |
| Machine | B2ats_v2, 1 GB of memory, Ubuntu Server 24.04 |
| Open to the internet | UDP 51900 only |
| Access | Azure's **Run command**. There is no SSH |
| Places | 8 PCs. Place 0 is the first PC, places 1 to 7 have keys the server made |

**On the server**

| Place | What |
|---|---|
| `/root/relay/clients.conf` | The list of keys. A `#` in front of a line takes that PC off |
| `/root/relay/pc1.txt` to `pc7.txt` | Keys for the other PCs |
| `/root/relay/pc0.txt` | The first PC's key, in case it gets lost. Comes with the next server update |
| `/root/setup.log` | The setup's log. It ends with READY |
| Service `pathrelay` | The relay |
| Service `skippr-detour` | The way through Google |

**Useful commands there**

```text
systemctl status pathrelay
systemctl status skippr-detour
systemctl reload pathrelay        after a change in clients.conf; running matches go on
systemctl restart skippr-detour   also needed after that change
```

The whole setup is one script, `server/setup.sh`. It compiles pathrelay on the server itself, so nothing ready-made is downloaded except Rust from
Ubuntu. For that it makes 2 GB of extra memory on the disk (swap) and removes it again afterwards. An update is a gap of about 1.3 seconds for a running match.

**There is only this one server.** All 20 paths end there, also the ones through Google. If it fails, nobody is left in a dead match: the normal route comes back after about
10 seconds, but without Skippr's help. A second server would have to be free, without a card, and **not reached through Microsoft's network**. Another city at Azure
would only help if this machine fails, because on bad evenings all the cities this account allows were crowded together.

## 12. The way through Google

Some evenings **every** direct connection to Azure takes 280 to 390 ms, while Google answers in about 40 to 60. Then 16 direct paths don't help, because all of them are
bad, sometimes without losing a single packet. So 4 more paths go through Google.

1. pathrelay sends an encrypted packet to a port on the PC.
2. The app writes it as a short text into a Firebase Realtime Database in Belgium.
3. `detour.py` on the server reads it there, and hands it to pathrelay. Answers come back the same way.

Nobody has to ask "is there something new?" again and again. Every connection stays open, and Google passes a message on the moment it is written. The server needs 4
connections in all, which every PC shares.

For pathrelay these are ordinary paths, so they are only used while they are among the best two. Both copies may go through Google: one connection alone had moments of 226 and 236 ms,
two together never more than 135.

Measured on 31 December: 84 ms to the server through Google while the best direct path took 156, and 0 of 1,600 packets lost.

**What it uses of the free 10 GB a month.** A packet of League's average size (167 bytes coming, 34 going) costs 490 to 520 and 310 to 350 bytes at Google, because of the text form and
the encryption around it. So the paths are open only during a match.

| | In a 41-minute match | 10 GB are enough for |
|---|---|---|
| Only measured, while the game uses direct paths | 20 to 23 MB | over 400 matches |
| The whole match through Google, both copies | 140 to 155 MB | about 65 matches, or 45 hours |

That is plenty for one player. **All PCs share it, though:** with 8 players it is about 8 matches each on bad evenings. Once it is used up, Google switches the database off until the next month.
The 16 direct paths don't need it.

The server can keep up: with 8 simulated players who all play through Google at once, `detour.py` used 17 % of one core (on the PC, an i5-11400H) and added 4 ms.

## 13. The code

### Folders

| Folder | What is in it |
|---|---|
| `app/` | The finished program |
| `desktop/` | The app's code, its installer (`setup/`) and its tests (`tests/`) |
| `pathrelay/` | The relay, for the PC and the server |
| `server/` | Server setup, the way through Google, and a test lab in Docker |
| `release/` | The notice for every PC, and the script that signs and publishes it |
| `tools/` | Measuring scripts |
| `docs/` | Guides, decisions, measurements and design previews |
| `dist/` | The finished installer. Not on GitHub |

### Size

| Part | Lines |
|---|---|
| App (C#, XAML) | 9,865 |
| Installer | 605 |
| App tests | 4,018 |
| pathrelay (Rust), with the tests inside its files | 2,341 |
| pathrelay's tests with real connections | 615 |
| pathrelay's checks by other programs (Python) | 273 |
| Server scripts | 401 |
| Measuring scripts | 552 |
| Publishing script | 93 |

### How it is arranged

Both programs are built in layers, and **code only knows the layers further inside**. So a rule can be tested without Windows, files or the network.

```text
desktop/src/
  Domain/           What things are, and rules that need nothing else
  UseCases/         What the app does. Ports/ lists what it needs from outside
  Infrastructure/   Windows, files, League's log, pathrelay, the network
  Presentation/     Window, dial, map, pages, start animation and tray
  Composition.cs    Puts the pieces together
  Program.cs        Start-up

pathrelay/src/
  domain/           Encryption, messages, measuring, choosing paths, Riot's networks
  client/           The PC's side
  server/           The server's side
  os/, net.rs       The few things Rust's own library doesn't have
  main.rs           The command line
```

What every file does, and what has to change together: [docs/architecture.md](docs/architecture.md).

### Rules for the code

- No driver, no packet capture, nothing inside the game. League's files are only read.
- No libraries: no NuGet in the app, no crates in pathrelay.
- C# 5, because that compiler is part of every Windows. Rust 1.75, because Ubuntu 24.04 has it.
- IPv4 only, and never all of the PC's traffic.
- Every public function is documented, and errors are returned instead of crashing.

### Tools

| Script | What for |
|---|---|
| `tools/proof.py` | Does Skippr help? Reads the notes the app keeps about every match |
| `tools/log-relay.ps1`, `compare.py` | The older comparison by hand, with Skippr on and off in turns |
| `tools/paths.py` | Does each connection get its own fast or slow path? |
| `tools/servers.py` | Which place would be fastest for a server right now? |
| `tools/firebase_road.py` | How fast is the way through Google, there and back? |

## 14. Build and test

Needs Rust, and Python for two of the checks. The C# compiler is part of Windows. Quit Skippr from the tray first.

```powershell
cargo build --release --manifest-path pathrelay\Cargo.toml
cargo test --manifest-path pathrelay\Cargo.toml
python pathrelay\tests\wire.py
python tools\test_proof.py
powershell -ExecutionPolicy Bypass -File desktop\build.ps1
powershell -ExecutionPolicy Bypass -File desktop\tests\test.ps1
powershell -ExecutionPolicy Bypass -File desktop\setup\build.ps1
```

**Test results, run for this file on 2 January 2027**

| Tests | Result |
|---|---|
| App: rules, windows, start animation, pictures, start, real relay | 172 of 172 passed, and all layers stand on their own |
| App: a whole life with real programs under another name | Installed, updated from 0.7.0 to 0.7.1, ended, opened again and removed. Key and server address stayed |
| pathrelay: inside its files | 34 of 34 passed |
| pathrelay: simulated networks | 6 of 6 passed. One of them trades a slow port for a new one during a match: from 151 to 41 ms, and no packet lost |
| pathrelay: real server with players | 8 of 8 passed. Also in all 12 runs on an overloaded PC |
| pathrelay: against a program without its code | 8 of 8 steps passed. It also caught both mistakes that were planted in a copy to test it |
| `tools/proof.py`, with made-up and damaged notes | 17 of 17 passed |

The simulated networks measure real milliseconds, so they need a PC that isn't busy. With every core overloaded they can fail although nothing is wrong.

The whole server was also tested on Ubuntu 24.04 in Docker with two PCs at once: 500 of 500 packets back for each, and none of the other's.

## 15. Results so far

Ping as League measured it. "Median" is the middle value.

| Match | Normal route | With Skippr | What happened |
|---|---|---|---|
| 29 Dec, 15:30 | 43 ms | 57 to 60 ms | In the afternoon the normal route was faster. This version didn't compare yet |
| 29 Dec, 21:41 | 102 ms median | not used | Skippr's paths were as slow that evening |
| 31 Dec, 21:48 | 64 ms after switching off | 337 to 395 ms | Every way to Azure was bad. This led to the comparison and the way through Google |
| 1 Jan, 20:59 | 100 ms before the change | **91 ms** | Took over by itself. A small gain |
| 1 Jan, 21:19 | 129 ms (first 1.7 min) | **89 ms** (20 min) | Took over by itself |
| 1 Jan, 23:29 | 159 ms at the start, 66 ms at the end | **65 ms** | Took over by itself. The normal route recovered later |

**What this shows:** on 1 January Skippr took over in three matches, and the ping after that was about 10, 40 and 90 ms lower. That isn't proof yet. What the normal route took before
the change flatters Skippr, because it only takes over in a bad moment, and in the last match the normal route recovered at an unknown time.

**How it gets proven.** From version 0.6 on, Skippr notes every reading of League's next to its own measurements. On the first eight evenings on which it takes over, it also gives the game back to the
normal route for one reading after two minutes. That is the fair comparison: the same match, seconds apart. The rule was fixed before there was any data:

- **Skippr helps** if the normal route was at least 5 ms slower on 7 of the first 8 evenings. Only the first look of each evening counts. Luck alone does that in 3.5 % of all tries.
- **Its estimate is good** if half of the readings are within 5 ms of it, and 90 % within 15.

The matches of one evening resemble each other. That is why they count as one: the first version of this rule counted matches, and luck could have passed it in up to a quarter of all tries.

`python tools\proof.py` gives the verdict at any time. With two bad evenings a week it takes four weeks. The verdict is about the matches that Skippr takes over, not about all matches.

**The best that can be expected:** the match server takes about 42 ms on a perfect day. Skippr's way over Brussels adds about 10 ms, so it can't beat a good normal route.
It is for the bad evenings.

## 16. The design

![The window while Skippr carries a match](docs/window.png)

*The app's own window, drawn by its tests. The numbers are made up.*

The app looks like one silver machine with a dial, a black screen, and one electric blue. It was first drawn as a clickable preview, `docs/design/steel/steel.html`. Before
it the app was dark blue, with cyan and green. Another preview, `docs/design/app/app.html`, wasn't built. `docs/design/friend/friend.html` is a click-through of what a friend sees,
from the installer to the first match. It also shows an update, and how Skippr ends.

- The dial turns Skippr on and off, and stays visible on every page. 20 small squares show the 20 routes.
- The window has the shape of its metal: its corners are really cut off. Two blue plates come out behind it while Skippr is on.
- The map has real coasts, borders and positions. The routes are drawn, because their real course isn't known.
- A metal blade wipes from one page to the next.
- The start animation tells Skippr's story: it lags, Skippr kicks in, then it runs fast. 4.4 seconds after installing, 2.3 seconds on other days. A click skips the
  lag.
- Things only move while you use the window. Next to a running game it stands still and costs almost nothing.
- The lettering of SKIPPR is drawn for this project. Normal text is Bahnschrift, which is part of Windows.

**Wishes that apply:** simple and easy to use, no orange, no glow, no animals, no torn red copies of the name, nothing that looks made by an AI.

## 17. What was tried and dropped

| Idea | Why not |
|---|---|
| Changing the router | Not wanted, and the router was never the cause |
| Cloudflare WARP | Held 71 to 82 ms, but it uses a single tunnel, so it can land on a slow path too |
| ShadowPing | Worked well (48 ms), but the goal is a tool of our own |
| WireGuard inside Skippr | Replaced by our own tunnel, so nothing has to be downloaded |
| Oracle, AWS, Hetzner and other hosts | They ask for a card or money |
| Azure in London or Frankfurt | The same crowd on the way into Microsoft's network. The setting that avoids it isn't allowed for student accounts |
| A server at Google | Would probably be fastest at night (about 60 ms by estimate), but Google asks for a payment method |
| Cloudflare Workers or Railway as a middle stop | Their rules forbid relays |
| A virtual network card | Needs a signed driver, and could upset Vanguard |
| Google only when packets get lost | On 31 December League lost 0 of 8,878 packets while its ping was over 280 ms. Skippr counts both, time and loss |
| Only one copy through Google | Half the data, but the worst moments go from 135 to over 226 ms |
| A shorter packet | Saves a few bytes of about 209, and every PC and the server would have to change on the same day |

All 231 decisions with their reasons: [docs/decisions.md](docs/decisions.md).

## 18. History

| Date | What happened |
|---|---|
| 26 Dec 2026 | Measured first, caught two lags live, found the cause, first version of pathrelay and the app |
| 28 Dec | Tried Cloudflare WARP and ShadowPing |
| 29 Dec | The server in Brussels, our own encrypted tunnel, the first real match, the new structure, the name Skippr, the installer |
| 31 Dec | A bad evening: Skippr now compares both ways, and has 4 paths through Google |
| 1 Jan 2027 | Two evening matches where Skippr took over by itself. Logo, start animation and the silver design |
| 2 Jan | This file. Two outside reviews were checked point by point against the code and new measurements. Skippr now looks back at the normal route. The silver design is built into the app. Skippr collects its own proof, and is ready for other PCs: League in any folder, lost keys, a report to send. From 0.7.0 on it updates itself, and can be ended for everybody. A third review: the proof now counts evenings (0.7.1) |

## 19. Limits, risks and open points

**Limits**

- Skippr fixes a bad route. It doesn't fix a slow PC, short freezes or a far-away server.
- While Skippr carries a match, it can't measure the normal route next to it. It has to look back for about ten seconds, which is a short lag on a bad evening. That
  wins little: 55 logged matches, played again through the app's code, got 1.6 to 4.2 ms lower on average, and half of that or more came from one match.
- It knows one match server by itself. If a match uses another one of Riot's, Skippr reads that in League's log and takes it in the same match, after its usual minute of measuring.
- League only. What other games would need is in [docs/other-games.md](docs/other-games.md).

**Risks**

- **No official word from Riot** about relays like this and Vanguard was found. Skippr stays out of the game on purpose, but using it is the account owner's decision.
- There is one server, and it depends on the student account. If either ends, Skippr needs a new server, and the normal route keeps working meanwhile.
- All PCs share Google's free 10 GB a month. With more than a few regular players that gets tight on bad evenings (chapter 12).

**Open**

- The proof from chapter 15. Skippr is collecting it.
- The full text from `--server-update` hasn't run on a server since the way through Google was added. Only that part was installed by hand.
- The secret keys should be replaced once, because they were shown in a chat during the work. Best before anyone else gets a key.
- No real update has come from GitHub yet. The rehearsal used a page on this PC.
- Two empty resource groups in Azure can be deleted.

## 20. What comes next

1. Install the new version and try it in a match.
2. See on real bad evenings what the looks back at the normal route win and cost (decision 180).
3. Play normally until eight evenings had their look, then run `tools\proof.py`.
4. Before friends play with it regularly: let the paths through Google use less, for example two instead of four while they aren't needed.
5. Later: more games, starting with Teamfight Tactics. A second server only if it costs nothing and isn't reached through Microsoft's network.

## 21. Words used here

| Word | Meaning |
|---|---|
| Ping | The time a packet takes there and back, in milliseconds (ms) |
| Jitter | How much the ping jumps around |
| Packet loss | Packets that never arrive |
| Relay | A server in the middle that passes your packets on |
| Path | One connection to the server, with a port of its own |
| Normal route | The way your provider picks |
| Loopback | A network card that only exists inside Windows |
| UDP, TCP | Two ways to send data. Games use UDP, websites mostly TCP |
| Median | The middle value: half the readings are lower, half are higher |
| Firebase | Google's service whose database carries the 4 extra paths |
| Vanguard | Riot's protection against cheating |

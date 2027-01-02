# How Skippr is built

Two programs work together. **The app** (`desktop/`, C#) is what the user sees: it decides when the relay runs. **pathrelay**
(`pathrelay/`, Rust) carries the packets, on the PC and on the server.

![The parts](parts.svg)

## The one rule

Both programs are built in layers, and **code only knows the layers further inside**. The inner layers hold the rules, the outer ones
the details: Windows, files, the network, the screen. So a rule can be tested without any of them, and a detail can be replaced
without touching a rule.

`desktop/tests/test.ps1` proves it for the app: it compiles each layer without the ones it must not know.

## The app

```
desktop/src/
  Domain/           What things are, and rules that need nothing else
  UseCases/         What the app does. Ports/ lists what it needs from outside, as interfaces
  Infrastructure/   Windows, files, League's log, pathrelay, the network: the ports made real
  Presentation/     Window, pages and tray
  Composition.cs    Puts the pieces together. The only file that knows them all
  Program.cs        Start-up: app, Windows service or installer, by the first word it is started with
```

| Where | File | Its one job |
|---|---|---|
| Domain | `RelayHealth` | Is the relay still doing its job, or does it have to be switched off? |
| | `SpeedCheck` | Which way is faster, the relay or the normal route? |
| | `LookBack` | When does a match on the relay look back at its normal route, and does it stay there? |
| | `MatchServers`, `Networks` | Which servers the relay takes, and which addresses are Riot's |
| | `MatchReadings`, `Statistics`, `Ways` | League's readings, what they add up to, and which of them went through Skippr |
| | `Note` | One reading next to what Skippr measured at the same time, for the proof |
| | `Notice` | What Skippr's maker tells every PC: the newest version, and whether Skippr has ended |
| | `RelayServer`, `PathStatus`, `Route`, `RelayState`, `Finding`, `Grade`, `Game` | What the rest talks about |
| UseCases | `RelaySwitch` | The power button, the change to the faster way, and switching off when something is wrong |
| | `RelayConnection` | Relay first, then the tunnel to it; closing it again |
| | `Overview` | One look every two seconds, and everything there is to show (`Status`) |
| | `Proof` | Notes every reading, and asks for a look at the normal route on the first eight evenings |
| | `Updates` | When to look for a notice, when to offer an update, and when the app has to end |
| | `NormalRoute`, `Announcer`, `Diagnosis` | The ping to compare with, the message when League opens, the lag test |
| Infrastructure | `Service/` | The Windows service: install it, switch it, take and give back the address |
| | `Relay/` | Runs pathrelay and reads its status line; the PC's end of the detour through Google |
| | `League/`, `Games/` | Reads League's log and programs, and where Riot's client has installed them; finds installed games |
| | `Files/` | Where the app's folder is; settings, notes for the proof, key, server address, and what is built into the program |
| | `Updates/` | Reads the notice and checks who signed it (`Seal`); gets the update and starts it |
| | `Network/`, `AutoStart`, `SystemClock`, `Versions` | Pings, other programs' tunnels, start with Windows, time, what runs here |
| Presentation | `Theme` | Colours and the look of buttons, switches and text, once for all windows |
| | `Wording` | Every sentence about a state, once for window and tray |
| | `Steel/` | What everything drawn by hand is made of: metal plates, edges, the lettering, the curves things move by |
| | `Shell/` | The window: its metal and its shape, the menu, the change of pages, the question window. `DesktopApp` connects it all with the use cases |
| | `Instruments/` | What is on the metal: the dial, the state, the ping, the last minutes |
| | `Home/`, `Pages/` | The map; the pages Games, Routes, Test and Settings. `Report` is what the Test page copies |
| | `Start/` | The start animation |
| | `Tray/` | The icon next to the clock, its small window and the messages in the corner |

### The installer

`desktop/setup` is a program of its own that uses the app's inner layers and its look. `Skippr-Setup.exe` carries the app's files inside.

| File | Its one job |
|---|---|
| `AppInstaller` | The steps for installing, updating and removing, and what stops them: a match, an open app, a wrong key |
| `Places` | Where everything goes: the user's own `Programs` folder, so that installing needs no permission |
| `Payload`, `Shortcut`, `AppList` | The packed files, the shortcuts, the entry under Installed apps |
| `Ports`, `ThisPc` | The running app and the Windows service, as interfaces and for real |
| `SetupWindow`, `Emblem` | The window: one question or result at a time, with the app's dial as its picture |

### Where the SOLID principles show

- **One job each:** see the table. Most classes have under 150 lines.
- **Open for more:** a new page, game shop, step of the lag test or tunnel to look out for is one more entry in a list.
- **Replaceable:** the tests run the same use cases with fakes in place of Windows, League and the relay.
- **Small interfaces:** a class asks only for what it uses. The settings page knows `IAutoStart`, not the registry.
- **Dependencies point inwards:** use cases define the interfaces, Infrastructure and Presentation fulfil them.

## pathrelay

```
pathrelay/src/
  domain/     cipher, key, session     Encryption, and refusing copies and old packets
              protocol                 What the messages look like
              measure, select          How fast each path is, which two to use, and which one to trade for a new port
              network, riot.txt        Riot's networks
  client/     door, path, prober       The PC's side: the game's ports, the 16 connections, measuring them
              state, report            What they share, and what the app is told
  server/     config, link             The server's side: who may use it, one PC's connections
              flows, pc                The conversations with Riot, one for each match
  os/, net    Random numbers, waiting for many sockets, the few calls Rust's own library doesn't have
  main.rs     The command line
```

`domain` uses no network and no clock of its own. `client` and `server` don't know each other. All `unsafe` code is in `os`.

## What happens when the button is pressed

1. `RelaySwitch` checks that nothing else carries the game. `RelayConnection` checks that the server answers. The first time, the
   Windows service has to be installed, and Windows asks. Then nothing runs until a match starts.
2. Each match begins on the normal route. pathrelay starts next to it, opens 16 connections to the server and 4 lanes of the detour, and
   measures each four times a second. After a minute League's own ping over the normal route is known too.
3. If the relay has been at least 5 ms faster for 10 seconds, the service gives this PC the address of Riot's match server. From then on,
   Windows hands the game's packets to pathrelay instead of sending them out.
4. pathrelay encrypts each packet and sends it over the two fastest paths. The server drops the copy that comes second, decrypts the
   other one and passes it to Riot. Answers come back the same way.
5. Every two seconds the app looks whether it all still works. If the relay has been 15 ms slower than the normal route was for half a
   minute, the normal route takes over and step 2 starts again. If the relay takes 70 ms or more, the match goes back to its normal route for
   a moment now and then (`LookBack`), and stays there if that has recovered. If the relay stops working, the app switches it off and says why.

pathrelay ends by itself after 10 silent seconds, and the service gives the address back as soon as pathrelay ends. So a dead server,
a crash or a killed app all end in the normal route.

### The detour through Google

Some evenings every direct connection to the server takes 280 ms or more, while Google answers fast. So four of pathrelay's paths don't go
straight to the server. `Detour` opens a port on this PC for each of them, and writes what comes in as a short text into a Firebase
Realtime Database in Belgium. `server/detour.py` listens there, and hands the packets to the pathrelay on its own machine. Answers come back
the same way. For pathrelay these are ordinary paths: it measures them like the others, and uses them while they are among the best two.

The packets are encrypted before they get there. PC and server meet under a name of 64 characters that is a one-way hash of the PC's key.
The database's rules (`server/detour-rules.json`) only open a place to somebody who knows its name, and list no names. The free plan allows
10 GB a month, so the lanes are only open during a match.

## What has to change together

| If this changes | Change this too |
|---|---|
| The messages between PC and server (`protocol.rs`, `session.rs`) | Update the server at the same time. A test compares them byte by byte with the version in use, and `tests/wire.py` speaks them without pathrelay's code, so it has to change too. |
| pathrelay's status line (`client/report.rs`) | `Relay/StatusLine.cs` |
| The names of the app's files (`desktop/build.ps1`) | `Get-SetupFiles` in `desktop/compiler.ps1`, `setup/Places.cs` |
| The lines of the notice (`Updates/Seal.cs`), or where it and the update are | `release/release.ps1`. Versions that are out must still understand it, or they never update again |
| The key that signs updates (`desktop/assets/release-key.xml`) | Nothing can: installed versions only believe the old one. They need the new installer by hand |
| pathrelay's command line (`main.rs`) | `Relay/RelayProcess.cs`, `server/setup.sh` |
| The detour's names, texts or number of lanes (`Relay/Detour.cs`, `Relay/DetourLane.cs`) | `server/detour.py`, `server/detour-rules.json`, and the server |
| Riot's networks (`riot.txt`) | Nothing: app, service and server read this one file. Rebuild, raise `ServiceInstaller.Version`, update the server. |
| What the service does or is started with | Raise `ServiceInstaller.Version`, so that the app replaces the installed one |
| `settings.txt`, `keys.txt`, `server.txt` | Old files must still be read |
| The notes for the proof (`Files/NotesFile.cs`), or what counts as one evening (`Proof.cs`) | `tools/proof.py`. `tools/test_proof.py` compares the columns |
| What decides between the ways (`SpeedCheck.cs`: 5 ms, 10 ms) | The same numbers in `tools/proof.py`, but not while it is collecting: the rule was fixed before the data |
| The app's name (`Domain/Product.cs`) | The old name goes into `FormerName`, so that PCs move over; `desktop/build.ps1`; raise `ServiceInstaller.Version`. Not the labels in `protocol.rs` and `session.rs`: the server knows those. |

## Limits on purpose

No driver, no capture of packets, nothing inside the game: League's files are only read. Only Riot's addresses can use the relay. The C# is
version 5, because that is the compiler every Windows has. pathrelay uses no libraries and builds with Rust 1.75, which Ubuntu 24.04 has.

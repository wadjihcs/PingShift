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
| | `SpeedCheck` | Is the relay slower than the normal route? |
| | `MatchServers`, `Networks` | Which servers the relay takes, and which addresses are Riot's |
| | `MatchReadings`, `Grade`, `Statistics` | League's readings, what they add up to, and what counts as good |
| | `RelayServer`, `PathStatus`, `RelayState`, `Finding`, `Game` | What the rest talks about |
| UseCases | `RelaySwitch` | The power button, and switching off when something is wrong |
| | `RelayConnection` | Relay first, then the tunnel to it; closing it again |
| | `Overview` | One look every two seconds, and everything there is to show (`Status`) |
| | `NormalRoute`, `Announcer`, `Diagnosis` | The ping to compare with, the message when League opens, the lag test |
| Infrastructure | `Service/` | The Windows service: install it, switch it, take and give back the address |
| | `Relay/` | Runs pathrelay and reads its status line |
| | `League/`, `Games/` | Reads League's log and programs; finds installed games |
| | `Files/` | Where the app's folder is; settings, key, server address, and what is built into the program |
| | `Network/`, `AutoStart`, `SystemClock` | Pings, other programs' tunnels, start with Windows, time |
| Presentation | `Theme` | Colours, fonts and shapes, once for all windows |
| | `Wording` | Every sentence about a state, once for window and tray |
| | `Dashboard/`, `Pages/` | One class and one XAML file for each part of the screen |
| | `Shell/`, `Tray/` | The window around the pages; the icon, its small window and the messages |

### The installer

`desktop/setup` is a program of its own that uses the app's inner layers and its look. `Skippr-Setup.exe` carries the app's files inside.

| File | Its one job |
|---|---|
| `AppInstaller` | The steps for installing, updating and removing, and what stops them: a match, an open app, a wrong key |
| `Places` | Where everything goes: the user's own `Programs` folder, so that installing needs no permission |
| `Payload`, `Shortcut`, `AppList` | The packed files, the shortcuts, the entry under Installed apps |
| `Ports`, `ThisPc` | The running app and the Windows service, as interfaces and for real |
| `SetupWindow` | The window: one question or result at a time |

### Where the SOLID principles show

- **One job each:** see the table. The biggest class has under 150 lines.
- **Open for more:** a new page, game shop, step of the lag test or tunnel to look out for is one more entry in a list.
- **Replaceable:** the tests run the same use cases with fakes in place of Windows, League and the relay.
- **Small interfaces:** a class asks only for what it uses. The settings page knows `IAutoStart`, not the registry.
- **Dependencies point inwards:** use cases define the interfaces, Infrastructure and Presentation fulfil them.

## pathrelay

```
pathrelay/src/
  domain/     cipher, key, session     Encryption, and refusing copies and old packets
              protocol                 What the messages look like
              measure, select          How fast each path is, and which two to use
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

1. `RelaySwitch` checks that nothing else carries the game and, during a match, asks first.
2. `RelayConnection` starts pathrelay, which opens 16 connections to the server and measures each four times a second.
3. As soon as one answers, and it isn't slower than the normal route just was, the Windows service gives this PC the address of Riot's match server. From then on, Windows hands the
   game's packets to pathrelay instead of sending them out. The first time, the service has to be installed, and Windows asks.
4. pathrelay encrypts each packet and sends it over the two fastest paths. The server drops the copy that comes second, decrypts the
   other one and passes it to Riot. Answers come back the same way.
5. Every two seconds the app looks whether it all still works, and whether the ping became far worse than without the relay. If
   something is wrong for long enough, it switches the relay off and says why.

pathrelay ends by itself after 10 silent seconds, and the service gives the address back as soon as pathrelay ends. So a dead server,
a crash or a killed app all end in the normal route.

## What has to change together

| If this changes | Change this too |
|---|---|
| The messages between PC and server (`protocol.rs`, `session.rs`) | Update the server at the same time. A test compares them byte by byte with the version in use. |
| pathrelay's status line (`client/report.rs`) | `Relay/StatusLine.cs` |
| The names of the app's files (`desktop/build.ps1`) | `Get-SetupFiles` in `desktop/compiler.ps1`, `setup/Places.cs` |
| pathrelay's command line (`main.rs`) | `Relay/RelayProcess.cs`, `server/setup.sh` |
| Riot's networks (`riot.txt`) | Nothing: app, service and server read this one file. Rebuild, raise `ServiceInstaller.Version`, update the server. |
| What the service does or is started with | Raise `ServiceInstaller.Version`, so that the app replaces the installed one |
| `settings.txt`, `keys.txt`, `server.txt` | Old files must still be read |
| The app's name (`Domain/Product.cs`) | The old name goes into `FormerName`, so that PCs move over; `desktop/build.ps1`; raise `ServiceInstaller.Version`. Not the labels in `protocol.rs` and `session.rs`: the server knows those. |

## Limits on purpose

No driver, no capture of packets, nothing inside the game: League's files are only read. Only Riot's addresses can use the relay. The C# is
version 5, because that is the compiler every Windows has. pathrelay uses no libraries and builds with Rust 1.75, which Ubuntu 24.04 has.

# Skippr

A Windows app with one button that gives League of Legends a faster way out of the country in the evening, when the provider's
links are crowded. It keeps 16 connections open to a server of its own abroad, and sends every packet of the match over the two
fastest. Four more go through Google, for evenings when the direct way is slow. Everything else on the PC keeps its normal route. The router is not touched.

![The window while Skippr carries a match](docs/window.png)

*The app's own window, drawn by its tests. The numbers are made up.*

![The parts](docs/parts.svg)

## What it can't do

- **It isn't proven yet that it helps.** Three evening matches looked good, which proves nothing. Skippr now compares both ways during
  normal matches, and the rule for the verdict was fixed before the first comparison ([chapter 15](PROJECT.md#15-results-so-far)).
- **It only helps when the way out of the country is bad.** It adds about 10 ms of its own, so it can't beat a good normal route.
  A slow PC, bad Wi-Fi or a match server that is far away stay as they are.
- **It can make a few seconds worse.** On the first eight evenings, and later while the ping is high, a match goes back to its normal
  route for about ten seconds, to see which way is better.
- **League of Legends only,** and Windows only.
- **One server, with 8 places.** If it fails, the match goes back to its normal route by itself.
- **Riot hasn't said anything official** about relays like this. Skippr stays out of the game, but using it is your own decision.
- **It doesn't run from this page alone.** It needs a server and a key, and neither is on GitHub.

## The folders

| Folder | What is in it |
|---|---|
| `app/` | The finished program. `Skippr.exe` starts it. |
| `desktop/` | The app: window, tray icon and Windows service (C#, WPF). `desktop/setup` is its installer. |
| `pathrelay/` | The relay: the same program runs on the PC and on the server (Rust, no libraries). |
| `server/` | The script that sets up a server, and a small test lab for it in Docker. |
| `tools/` | Measurements: is the relay faster, and does each connection get its own path? |
| `docs/` | How it is built, how to add a server, why things are as they are, and the measurements behind it. |

## Build and test

Needs Rust, and Python for the two `.py` files. The C# compiler is part of Windows.

```powershell
cargo build --release --manifest-path pathrelay\Cargo.toml
cargo test --manifest-path pathrelay\Cargo.toml
python pathrelay\tests\wire.py
python tools\test_proof.py
powershell -ExecutionPolicy Bypass -File desktop\build.ps1
powershell -ExecutionPolicy Bypass -File desktop\tests\test.ps1
powershell -ExecutionPolicy Bypass -File desktop\setup\build.ps1
```

The last one makes the installer, `dist\Skippr-Setup.exe`. It holds the server's address from `app\server.txt`, so it isn't on GitHub.

The app can't be replaced while it runs: quit it from the tray first, or build it elsewhere with `-Out FOLDER`.

## Read more

- [The whole project in one file](PROJECT.md): the problem, how it works, the numbers, the results and what is open.
- [How it is built](docs/architecture.md): the layers, what each file does, and what has to change together.
- [Server](docs/server.md): add one, update it, give Skippr to somebody else, undo everything.
- [Other games](docs/other-games.md): what it would take.
- [Decisions](docs/decisions.md) and [the diagnosis](docs/diag/verdict.md) that started it all.

# Skippr

A Windows app with one button that gives League of Legends a faster way out of the country in the evening, when the provider's
links are crowded. It keeps 16 connections open to a server of its own abroad, and sends every packet of the match over the two
fastest. Four more go through Google, for evenings when the direct way is slow. Everything else on the PC keeps its normal route. The router is not touched.

![The window while Skippr carries a match](docs/window.png)

*The app's own window, drawn by its tests. The numbers are made up.*

![The parts](docs/parts.svg)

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

Needs Rust, and Python for `wire.py`. The C# compiler is part of Windows.

```powershell
cargo build --release --manifest-path pathrelay\Cargo.toml
cargo test --manifest-path pathrelay\Cargo.toml
python pathrelay\tests\wire.py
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

# Using the relay for other games

The relay itself (`pathrelay`, 16 paths, best 2 used, first copy wins) does not know anything about League. Four small
things around it do. ShadowPing is built the same way: its diagnostics of 2026-12-29 name a profile
("league-of-legends/paris"), keep two paths to its relays (39.8 and 68.0 ms) and count which one arrives first.

## What is tied to League today

| Part | Where | What another game needs |
|---|---|---|
| Which addresses use the tunnel | `Domain/MatchServers.cs`, and `pathrelay/src/domain/riot.txt` for the networks | that game's server addresses |
| Ping shown in the app | `Infrastructure/League/LeagueLog.cs` reads League's log | a ping to the game's server, or the relay's own ping |
| Is a match running | `Infrastructure/League/LeaguePrograms.cs` | that game's program name |
| Where the server should be | chosen for Riot's match server | a server near that game's servers |

## Plan

1. **A game list.** One line per game: name, program, server addresses. League moves into it first, nothing changes for
   the player. The app writes the tunnel's addresses from the list.
2. **The server accepts more addresses.** It only passes packets to Riot now, so the game's networks join the list in `riot.txt`,
   which the app, its service and the server all use. The server needs an update after that.
3. **Games with known server addresses** then work by adding a line.
4. **Games on shared clouds** change address every match. Windows can report where a program sends its UDP traffic
   (kernel network events: process and destination address), with no driver and no contact with the game. The app sees the
   match server, and sends only that one address through the tunnel. It needs administrator rights.
5. **Measure each game** in the evening, with and without the relay, before calling it supported.

## Games shown in the app

Only League of Legends and Teamfight Tactics are installed (checked 2026-12-29). The Steam games have leftover folders or
artwork on this PC, but no installation record. The Games page shows this under each game, with "Relay not added yet".

| Game | How it finds its servers | Difficulty |
|---|---|---|
| Teamfight Tactics | expected to use Riot's network like League; not checked | easy, check first |
| Counter-Strike 2, Deadlock | Valve relays, addresses published by Steam (46 and 34 places on 2026-12-29, both with Madrid) | medium: Steam picks a relay itself, so it may gain little |
| Marvel Rivals, The Finals, Rust, Where Winds Meet | not checked | step 4 |
| Street Fighter 6, Warframe | expected to connect players to each other; not checked | poor fit: the other side changes every match |

## Limits

- One server helps games whose servers are near it. Another region needs another server.
- Every game has its own anti-cheat. Check each game's rules before using a tunnel with it.
- A relay fixes bad routes. It does not fix a far-away server or slow frames.

Sources: Microsoft's UdpIp event class (https://learn.microsoft.com/en-us/windows/win32/etw/udpip), Steam's relay list
(https://api.steampowered.com/ISteamApps/GetSDRConfig/v1/?appid=730).

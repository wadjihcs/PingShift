# BRIEF.md — League of Legends night-latency project

One user, one machine, Windows. Read the whole file. **Do M-1 only, then stop.**

Fill before starting:
- REGION: {{EUW | EUNE | NA | other}}
- LOCATION / ISP / ACCESS: {{city, ISP, fibre/cable/5G, wired or wifi}}
- NIGHT WINDOW: {{e.g. 21:00–01:00}}
- BUDGET: {{€/month for VPS}}

## Rules

1. Decide anything unspecified, log it in `docs/decisions.md`, continue. No clarifying questions.
2. No stubs. A milestone is done only when its done-criteria pass.
3. Instrument, don't guess.
4. Commit every increment. Report ≤10 lines per milestone.
5. Errors as values, no `unwrap()` outside tests, every public fn documented.
6. No kernel driver on Linux. No process injection. IPv4 only.

## The case

Ping is fine all day and unusable at night. For LoL that has **two** causes with opposite answers:

- **Matchmaker widening.** Late night the MMR pool shrinks, the search widens, and you get a server in
  another datacenter. It's a genuinely further server. **A relay cannot fix this.**
- **Network congestion.** Peak-hour saturation on your line, your Wi-Fi, or your ISP's peering. A relay
  helps *only* if the bad hop is past your ISP's edge.

So the first question is not "how do we build a relay", it's **is the bad ping on the same server or on
a different, further one.** M-1 answers that. Nothing else gets built until it does.

Riot also runs Riot Direct and peers broadly, so the path into their network is already short. Expect
less headroom than with other games; the realistic win is spikes and loss, not a lower floor.

## M-1 — Discriminate. No code.

Per match, log to `docs/diag/matches.csv`:
`timestamp, server_ip, ping_at_5min, ping_at_15min, wired_or_wifi, household_streaming, match_outcome`

Get the server IP from the newest file in
`C:\Riot Games\League of Legends\Logs\GameLogs\` — search for `Game server address`. Ping is the
top-right in-game figure, read at 5 and 15 minutes.

Do this for **at least 4 night games** in the night window and **4 daytime games**. Same queue type
both times. Don't change anything else — no new router settings, no VPN, no DNS changes mid-test.

Also, once at night and once by day:
- `ping -n 200 <router>`
- `ping -n 200 <first ISP hop>`
- `pathping -n <that match's server ip>`
- `tracert -d <that match's server ip>`
- bufferbloat at `waveform.com/tools/bufferbloat`, while streaming something

**Verdict in `docs/diag/verdict.md`, one line, one of:**

| Evidence | Verdict |
|---|---|
| night server IPs are different subnets/DCs and further | `MATCHMAKING` — stop, relay won't help |
| same subnet or same IP, ping markedly worse at night | `NETWORK-EDGE` — proceed to M0 |
| same server, ping *spikes* not elevated, bufferbloat C or worse | `BUFFERBLOAT` — fix locally first, then re-test |
| bad only on wifi, fine wired | `WIFI` — fix the radio, relay won't help |

**Done:** `matches.csv` has 8+ rows across both windows and `verdict.md` names one of the four. Stop
and report. Do not start M0 without a `NETWORK-EDGE` verdict.

## M0 — Only on NETWORK-EDGE

`crates/measure --server <ip:port> --seconds 600`: sends UDP probes at game cadence (100 pps, 90–200 B,
matching LoL's own traffic), reports per second RTT min/avg/max/p95, jitter (RFC 3550), loss %,
reordering. Run in the night window, direct, then through plain WireGuard on one candidate VPS, same
session, same server. One VPS, in the region's game datacenter city, on a different AS from your ISP.

**Done:** `docs/measure.md` table, direct vs VPS. Under 15 ms p95 improvement and no material loss
reduction on at least one run → stop, say so. Otherwise proceed.

## M1 — Protocol (`crates/proto`, no I/O)

22-byte header, big-endian, cleartext but authenticated:

| off | len | field |
|---|---|---|
| 0 | 1 | `ver_flags`: hi nibble version 1; bit0 DUP, bit1 CHAIN, bit2 DOWN |
| 1 | 1 | `type`: 0x01 DATA, 0x02 PROBE, 0x03 PROBE_ACK, 0x04 KEEPALIVE, 0x05 CLOSE |
| 2 | 4 | `session_id` random, clear, so the relay routes before decrypting |
| 6 | 4 | `seq_num` per session per direction; copies share it |
| 10 | 1 | `path_id` |
| 11 | 1 | `hop`, 0 from client, ++ per transit relay, drop > 3 |
| 12 | 8 | `timestamp_us` monotonic sender-local |
| 20 | 2 | `payload_len` |

Payload, then 16-byte Poly1305 tag. ChaCha20-Poly1305, RFC 8439, header as AAD, 32-byte PSK.

Nonce, 12 bytes: `session_id(4) ‖ seq_num(4) ‖ path_id(1) ‖ copy(1) ‖ dir(1) ‖ type(1)`

`copy` is the duplicate index, so resending on the *same* path can't repeat a nonce. Test for zero
collisions under one key in every duplication mode, single-path included.

128-bit sliding dedupe window per direction, O(1), first packet wins, no reorder buffer. Drop
`seq ≤ max − 128`. Inner MTU 1380, outer datagram ≤ 1418.

**Done:** tests green including nonce collision, RFC 8439 vector passes, fuzz clean 60 s.

## M2 — Relay (`crates/relay`)

Roles `egress` and `transit`. Sessions by `session_id`; NAT by `(session_id, inner_src, dst_ip,
dst_port)` with a stable local port for the session's life. Anti-replay before learning a return
address. Retired ids remembered 24 h. Flow expiry 60 s, session 180 s, sweep 10 s, abort a flow's task
on expiry. Destination allow-list. Limits 256 sessions, 64 flows/session, size check before auth.
Transit increments `hop`, forwards, never dedupes, holds no NAT state.

**Done:** loopback test — duplicate dropped at egress, lost copy covered, server sees one stable source
port, expiry reclaims every socket.

## M3 — Client (`crates/client`)

Wintun (signed DLL), TUN on Linux. **LoL's server changes every match**, so route by learned /32:
a watcher tails `GameLogs`, extracts `Game server address`, installs a /32 through the tunnel, and
removes it at match end. Add the relay's own /32 via the physical gateway first so the tunnel doesn't
eat itself. MTU 1380. Persist routes, restore after a hard kill.

Duplication `off | selective | always`; selective = duplicate DATA when payload < 512 B, or loss
> 0.5 %, or jitter > 15 ms on the best path. Probe 250 ms in match, 500 ms idle; srtt EWMA /8, jitter
RFC 3550 /16, loss over last 64 probes; score `srtt + 4·jitter + 200 ms·loss`; switch on 10 % sustained
3 s. Path dead after 2 s without PROBE_ACK, failover without tearing down the session. KEEPALIVE for NAT.

**Done:** a full match runs tunnelled with no Vanguard complaint and no visible stutter; routes gone
after normal exit *and* `taskkill /f`.

## M4 — Lab and soak

`tc netem`: good (8 ms, 1 ms, 0.1 %), bad (80 ms, 10 ms, 2 %), awful (110 ms, 25 ms, 5 %). Prove 2 %
per-path loss becomes < 0.1 % at the simulated game, own latency added < 1 ms, failover < 2 s. Then a
30-minute soak and one real match.

**Done:** assertions green; no memory growth, socket leak, or logged nonce reuse.

## Don't

- No capture drivers, no WinDivert, no injection — Vanguard.
- No GUI before M3. No config file before M2.
- No `0.0.0.0/0` route.
- No second VPS until M0 shows a gain.
- Don't change router/DNS/VPN settings mid-diagnosis.
- Don't touch the Riot client's files or settings.

## Notes

- LoL game traffic is UDP 5000–5500; the login and lobby legs are TCP 2099/5223/80/443 and stay direct.
- The tunnel must be up **before champ select**, because the client measures candidate-server ping
  during it and will otherwise pick against the wrong numbers.
- Datacenter IPs aren't blocked by Riot, but the matchmaker weights measured latency, so a bad tunnel
  makes server selection *worse*. M0 exists to catch that before it costs you games.
- If the verdict is MATCHMAKING, the fix is queueing earlier, not software.

Start at M-1.
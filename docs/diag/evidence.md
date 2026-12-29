# M-1 evidence, 2026-12-26

Source: 38 past matches from League's own logs (`matches.csv`, `match_stats.csv`) and `raw/`.
RTT below is the median of each match's median, in ms.

| window | link | matches | RTT | range | matches with >5 % of samples over 100 ms |
|---|---|---|---|---|---|
| day 06-18 | wifi | 26 | 45 | 37-58 | 0 |
| evening 18-21 | wifi | 5 | 65 | 44-158 | 1 |
| evening 18-21 | wired | 2 | 41 | 39-42 | 0 |
| night 21-01 | wifi | 4 | 63 | 47-160 | 2 |
| night 21-01 | wired | **0** | - | - | - |
| after 01 | wifi | 1 | 49 | - | 0 |

- **Not MATCHMAKING.** Every match, good or bad, used 162.249.72.5. Caveat: if Riot fronts several
  sites with one address, the logs could not show it.
- **The bad ping is real but not nightly.** Bad: 12-04 21:57 (median 160), 12-12 19:54 (158),
  12-22 20:52 (jumps between about 70 and 170). Fine: 12-23 22:10 (47).
- **Fits NETWORK-EDGE:** same server, worse at night, packet loss near zero.
- **Fits WIFI:** every bad match was on Wi-Fi. On 12-12 a wired match at 19:32 held 42 ms; the next
  match, on Wi-Fi at 19:54, ran at 158. Only two wired matches exist, so this could be chance.
- **BUFFERBLOAT not shown:** grade A at 18:35, but not tested at night or while streaming.
- **Route at 18:29:** router 1 ms average, 0/200 lost. First ISP hop 0/200 lost, with 3 replies over
  50 ms (one 3580 ms). Hop 7 (195.22.205.13) left 9/200 unanswered at 38 ms average; the 16:12 match
  the same day logged 0 % loss, so that may be the hop limiting ping replies. Nothing past hop 7 answers, so tracert and pathping cannot see Riot's side.

## Lag caught live, 20:10 on 2026-12-26 (5 GHz Wi-Fi, in a match)

Medians per 10 s from League's log, `raw/*_matchlog.csv` and `raw/*_lag-per-hop.csv`; times are within about a second.

| time | game | router | first ISP hop | Sparkle hops 6-7 | 1.1.1.1 / 8.8.8.8 |
|---|---|---|---|---|---|
| 20:06:17-20:10:07 | 39-42 | 1-2 | 4-6 | hop 7 already 200-355 from 20:07:30 | not measured |
| 20:10:07-20:10:47 | **147-150** | 1 | 4-5 | hop 7 still 200-355 | not measured |
| 20:10:47-20:10:57 | 119 | 1 | 4 | about 260, many unanswered | 13 / 15 |
| 20:10:57-20:11:17 | 51, then 44 | 1 | 4 | almost all unanswered | 13 / 16 |
| after 20:11:17 | 40-41 | 1 | 4-6 | still 205-306, many unanswered | 13 / 15 |

- **Not WIFI for this lag:** no router or first-hop ping was lost or slow while the game sat at 150.
- **Not BUFFERBLOAT for this lag:** a full home line would also have slowed the first ISP hop.
- **Where it starts:** hop 5 (172.29.23.10, ISP) 6-8 ms, hop 6 (195.22.198.20, Sparkle) 115-280 ms.
  At 18:29 those Sparkle hops were 15 and 32 ms. 9.9.9.9, which also goes through Sparkle, was slow too;
  1.1.1.1, which does not, was normal.
- **Not explained:** the Sparkle hops were slow before the lag and stayed slow after the game recovered.
  So they show congestion on that route, but do not prove the game's packets were in it.
- **Same level as earlier bad matches:** 12-04 (160) and 12-12 (158).
- **Limits:** one lag of about 50 s, before the 21:00 night window. A relay helps only if its own route avoids the congestion.
## Second lag, from 20:15:05, and where the congestion is

Game 139-148 ms from 20:15:05 to 20:16:25, 122-123 at 20:16:45 (last row read). Router 1-2 ms, first ISP hop 3-6 ms.
Same line and Wi-Fi, 36 samples from 20:15:41 to 20:16:51 (`raw/*_routelog.csv`):

| destination | median ms | unanswered of 36 |
|---|---|---|
| ISP hop 5 (172.29.23.10) | 7 | 0 |
| 8.8.8.8 / 1.1.1.1 | 17 / 22 | 4 / 1 |
| **Vultr Madrid** | **28** | 1 |
| **Vultr Paris** | **31** | 2 |
| OVH | 105 | 9 |
| Hetzner Falkenstein | 150 | 12 |
| Vultr Frankfurt | 260 | 22 |
| Sparkle hops 6 / 7 (toward the match server) | 275 / 243 | 19 / 24 |

- The delay appears between the ISP's inside network and several foreign carriers, not only Sparkle
  (`raw/2026-12-26T20-13_routes.txt`: 193.251.154.82, 80.84.23.86 and 130.117.49.189 were slow too).
  Congested international links at the ISP fit this; the ISP's own load data would be needed to prove it.
- Madrid and Paris stayed clean, so a cleaner way out exists. **Not measured:** Madrid or Paris to the match server.
- The game moves between about 40 and 145 ms in steps, so its traffic probably changes route. Not proven.

## Correction, 20:28: the path depends on the connection, not the city

Ping alone was misleading. From 20:25:47 to 20:26:19 Madrid answered ping in 28 ms (median), but new TCP connections took
28 to 366 ms (median 280). Paris: ping 33, TCP median 249 (`raw/2026-12-26T20-25_tcp-vs-ping.csv`).

Tests with fixed source ports show why. Most ports stay fast or slow in every round, while ports to the same server differ:

- TCP (`raw/2026-12-26T20-27_path-per-port.txt`): Paris port 40101 took 40-44 ms, port 40104 took 325-368.
  Frankfurt also has fast ports, at 38-40 ms.
- UDP to 9.9.9.9 (`raw/2026-12-26T20-28_udp-path-per-port.txt`): a few ports are fast and most are slow, on every round.

This fits a network that spreads connections over several international links, some of them congested.

- It explains why one match is fine and the next is bad on the same server. League's own path was not tested directly.
- Paths also change over time: the game went from 47 to 147 ms and back at 20:25 within one match.
- "Madrid and Paris are clean" (above) described one ping path each, not the cities.
- A relay is not clean because of its city. It needs a port on a good path, and may need to change it during a match.
## Separate problem: short freezes

League's frame times fit single freezes of about 0.5 s in 32 % of this match's 10 s windows by 20:14 (usually 1-5 %).
At 20:13:38, when the user reported lag, ping was 40 ms, so that one fits a freeze. Free RAM was 1.6 of 15.7 GB,
with Opera using 6.4 GB. The cause is unknown: switching windows to chat, low RAM, or this diagnosis's own loggers.
The two per-second loggers were stopped about 20:15 and replaced with one lighter logger.
## Still missing

1. Night run of ping, pathping, tracert and bufferbloat (while streaming).
2. (Done once, 20:10; repeat at 21:30.) Router pings taken during a bad match, on Wi-Fi (5 GHz). Slow router = local;
   clean router = our own line or the ISP, which bufferbloat at night then separates.
3. `household_streaming` for new matches.
4. After the 21:30 run: one night match on 2.4 GHz, compared with 5 GHz.

## The 21:30 run (no match running)

| Median ping, ms | 18:29 | 20:07 | 21:30 |
|---|---|---|---|
| Router | 1 | 1 | 1 |
| First ISP hop | 4 | 3 | 4 |
| Last visible hop (overseas) | 36 | 283 | 412 |
| Last visible hop, no reply | 9 of 200 | 40 of 200 | 39 of 200 |

- Pathping: 0 of 100 lost at the router and at the first ISP hop.
- 16 UDP paths to 9.9.9.9, 21:30:02 to 21:36:02 (37 rounds): the best two always answered in 38 to 61 ms.
- Limits: no game ping for this run, because no match was running. A slow hop alone does not prove a slow game, so the
  two live lags from 20:10 stay the main evidence. The 16 paths were not measured toward Riot.

## Paths over the whole evening (until 22:30)

**16 UDP paths to 9.9.9.9,** 678 rounds from 20:37:01 to 22:29:53: at least two paths were under 70 ms in 675 rounds
(99.6 %). The best path never went above 63 ms, the second best never above 92 ms.

**New TCP connections under 70 ms,** 727 rounds from 20:26:50 to 22:29:50:

| Time | Madrid | Paris | Frankfurt | Hetzner | OVH |
|---|---|---|---|---|---|
| 20:26-21:00 | 41 % | 34 % | 26 % | 54 % | 27 % |
| 21:00-21:30 | 31 % | 32 % | 20 % | 32 % | 31 % |
| 21:30-22:00 | 33 % | 35 % | 19 % | 28 % | 21 % |
| 22:00-22:30 | 75 % | 72 % | 44 % | 25 % | 74 % |

- No city stays best. Hetzner led at first and was last after 22:00. What stays good is having many paths.
- Not measured toward Riot. No match ran after 21:30, so there is no game ping to compare with.

## Live lag on 2026-12-28 (19:44)

- The game went from 50 ms to 151-164 ms, came back to 55 for two readings, then stayed at 138-156 ms.
- At the same time the router averaged 1 ms and the first ISP hop 5 ms, both with 0 of 25 lost.
- 9 or 10 of 16 UDP paths to 9.9.9.9 were under 70 ms in each of three rounds. WARP was not set up. Same match server.
- Free memory was 1.1 of 15.7 GB. That could matter for freezes, not for this ping.

## Cloudflare WARP, first try (2026-12-28 19:51, during a match)

- Turned on at 19:51:05. It exits in Madrid (`colo=MAD`) and the match server's route goes through it. No disconnect.
- Game ping: 50-51 ms just before, 69-74 ms after. In the lag a few minutes earlier it was 144-165 ms.
- Not yet known: whether it stays near 70 ms when the lag comes back. The lag had already ended before the switch.
- WARP uses one tunnel, so it could land on a slow path too.

## Looking for a faster WARP connection (2026-12-28 19:54 to 19:55, during the match)

- WireGuard: 43 to 51 ms to Cloudflare in Madrid. MASQUE: 38 to 44 ms. Nothing clearly faster than the 40 ms it had.
- 4 of 9 MASQUE tries gave no usable connection, after many reconnects in a row.
- The switching broke the game's connection: a 0.9 s reading, a reading of 0 and 3 session disconnects. The game
  reconnected by itself, and the match later ended normally.
- With WARP off at 19:56 the game was at 121 to 131 ms, so the lag was back. WARP had held 71 to 80 ms until 19:54.
  The match ended before WARP could be compared in that lag.

## WARP for a whole stretch, then ShadowPing Beta (2026-12-28, matches from 19:59 and 20:22)

- 19:59 match: 71 to 76 ms while WARP was on, then a jump to 116 and 47 to 66 ms after the user changed to ShadowPing.
- 20:22 match with ShadowPing 0.8.4-beta: 46 to 50 ms, nothing lost.
- It adds a tunnel (wintun) and sends only game address ranges through it, including 162.249.72.0/21. Web traffic
  stays on Wi-Fi. No proxy, new root certificate or start-up entry found. Defender found nothing in the installer.
- Its files are not signed. Its site gives no company, privacy policy or word on Vanguard.
- Not proven: that it holds in a lag. At 20:23, 12 or 13 of 16 normal paths were fast, so the line may have been fine.

## WARP against ShadowPing over whole matches (2026-12-28)

- 19:59 match, first 100 readings on WARP: 71 to 82 ms, none over 100.
- 20:22 match on ShadowPing: 110 readings, median 48, p95 53, max 57 ms, none over 100.
- 19:35 match, mostly on the normal route: 43 of 124 readings at 100 ms or more. Some of those came from switching WARP.
- WARP's leg to Madrid took about 40 ms, so about 31 ms was left for the rest. The fastest direct TCP connection to
  Madrid on 26 December took 26 ms. ShadowPing's own leg was not measured: it was off when checked at 20:57.

## ShadowPing's own diagnostics, 2026-12-29 (pasted by the user, no match running)

- Profile `league-of-legends/paris`, two paths ready: 39.8 ms and 68.0 ms, 0 % loss. It counts which path wins and has
  fields for error correction ("fec"), late packets and gaps. Sending over two paths and keeping the first copy is what
  `pathrelay` does too.
- Its tunnel (10.77.0.23) routes 162.249.72.0/21, 185.40.64.0/22, 192.64.168.0/21, 151.106.246.0/23, 151.106.248.0/22,
  151.106.252.0/23 and 151.106.254.0/24. A traceroute through it shows no hops, so where its relays are stays unknown.

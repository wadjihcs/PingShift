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

## Still missing

1. Night run of ping, pathping, tracert and bufferbloat (while streaming).
2. Router pings taken during a bad match, on Wi-Fi (5 GHz). Slow router = local;
   clean router = our own line or the ISP, which bufferbloat at night then separates.
3. `household_streaming` for new matches.
4. After the 21:30 run: one night match on 2.4 GHz, compared with 5 GHz.

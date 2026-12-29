# Measurement scripts

The scripts behind the measurements in `docs/diag/`, kept as they were used. Most were written for one evening, repeat each other
and have this PC's paths or addresses in them. The ones to use again are in `tools/`. Run them from the repo root.

- `manyports.py <end ISO time> <out csv>`: 16 UDP paths at once, one row every 10 s.
- `tls.py`, `free.py`, `oracle.py`: connection times to candidate server cities.
- `hoplog.ps1`, `matchlog.ps1`, `routelog.ps1`, `tcplog.ps1`, `night.ps1`, `night2.ps1`: evening loggers.
- `warp.ps1`: Cloudflare route search. **Do not run it during a match: it disconnects the game.**
- `write.py`: rebuilds `matches.csv`. **Do not run it now: League has deleted old logs, so rows would be lost.**

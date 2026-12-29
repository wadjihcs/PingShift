"""Line up League's 10 s ping rows with the per-second ping logs. Run from the repo root."""
import csv, glob, os, statistics as st, sys
from datetime import datetime, timedelta

LOGS = r"D:\Riot Games\League of Legends\Logs\GameLogs"
RAW = os.path.join("docs", "diag", "raw")
DAY = "2026-12-26"

files = sorted(glob.glob(os.path.join(LOGS, "*", "*_netstats.csv")), key=os.path.getmtime)
game = sys.argv[1] if len(sys.argv) > 1 else files[-1]
rows = [r for r in csv.DictReader(open(game, encoding="utf-8", errors="replace")) if r.get("network.rtt_average")]
end = datetime.fromtimestamp(os.path.getmtime(game))
# Each row covers stats.duration seconds; the last row was written at the file's modification time.
t = end
spans = []
for r in reversed(rows):
    d = timedelta(seconds=float(r["stats.duration"]))
    spans.append((t - d, t, r))
    t -= d
spans.reverse()

def load(pattern):
    out = []
    for f in sorted(glob.glob(os.path.join(RAW, pattern))):
        for r in csv.DictReader(open(f, encoding="utf-8-sig")):
            try:
                out.append((datetime.strptime(f"{DAY} {r['time']}", "%Y-%m-%d %H:%M:%S"), r))
            except (ValueError, KeyError, TypeError):
                pass
    return out

routes = load("*_routelog.csv")
near, hops = load("*_matchlog.csv") + routes, load("*_lag-per-hop.csv") + load("*_hoplog.csv") + routes

def cell(data, a, b, col):
    v = [int(r[col]) for (x, r) in data if a <= x < b and r.get(col) not in (None, "")]
    ok = [x for x in v if x >= 0]
    if not v:
        return "."
    return f"{st.median(ok):.0f}/{len(v)-len(ok)}" if ok else f"-/{len(v)}"

print(os.path.basename(game), "rows", len(rows), "- cells are median ms / unanswered")
print("ends      game jit lost | router isp1 | hop3 hop5 sparkle6 sparkle7 | 1.1.1.1 8.8.8.8 9.9.9.9 | madrid paris frankfurt hetzner ovh")
for a, b, r in spans:
    print(b.strftime("%H:%M:%S"), f"{1000*float(r['network.rtt_average']):5.0f}",
          f"{1000*float(r['network.rtt_jitter']):4.1f}", f"{r['network.packets_lost']:>3} |",
          cell(near, a, b, "router32_ms"), cell(near, a, b, "isp_hop_ms"), "|",
          *[cell(hops, a, b, c) for c in ("10.104.25.5", "172.29.23.10", "195.22.198.20", "195.22.205.13")], "|",
          *[cell(hops, a, b, c) for c in ("1.1.1.1", "8.8.8.8", "9.9.9.9")], "|", *[cell(routes, a, b, c) for c in ("madrid", "paris", "frankfurt", "hetzner", "ovh")])

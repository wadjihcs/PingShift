"""Estimate freezes from League's frame time average and variance (one row per 10 s).
A single long frame T among N frames gives variance ~ T^2/N, so T ~ sqrt(variance * N). Assumes variance is in s^2."""
import csv, glob, math, os, statistics as st
from datetime import datetime, timedelta

LOGS = r"D:\Riot Games\League of Legends\Logs\GameLogs"
files = sorted(glob.glob(os.path.join(LOGS, "*", "*_netstats.csv")), key=os.path.getmtime)

def load(f):
    rows = [r for r in csv.DictReader(open(f, encoding="utf-8", errors="replace")) if r.get("network.rtt_average")]
    t = datetime.fromtimestamp(os.path.getmtime(f)); out = []
    for r in reversed(rows):
        d = float(r["stats.duration"]); a = float(r["game.frametime_average"]); v = float(r["game.frametime_variance"])
        n = d / a if a else 0
        out.append((t, float(r["game.time"]), 1000 * a, 1000 * math.sqrt(v * n), 1000 * float(r["network.rtt_average"])))
        t -= timedelta(seconds=d)
    return out[::-1]

print("this match: window end, avg frame ms, longest-freeze estimate ms, game ping")
for t, g, a, h, p in load(files[-1]):
    if h > 100 and g > 5:
        print(t.strftime("%H:%M:%S"), f"{a:5.1f} {h:6.0f} {p:5.0f}")
print("\nper match, after the first minute: start, 10 s windows, % with a freeze over 200 ms, worst ms, median fps, median ping")
for f in files:
    x = [r for r in load(f) if r[1] > 60]
    if len(x) < 12:
        continue
    h = [r[3] for r in x]
    print(os.path.basename(f)[:16], f"{len(x):4d} {100*sum(v > 200 for v in h)/len(h):5.0f} {max(h):6.0f} {1000/st.median(r[2] for r in x):5.0f} {st.median(r[4] for r in x):5.0f}")

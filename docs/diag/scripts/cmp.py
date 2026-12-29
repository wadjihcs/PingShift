import csv, glob, os
from datetime import datetime, timedelta
L=r"D:\Riot Games\League of Legends\Logs\GameLogs"; paths={}
rows=list(csv.DictReader(open(r"docs\diag\raw\2026-12-26T20-40_manyports.csv")))
P=[(datetime.strptime("2026-12-26 "+r["time"],"%Y-%m-%d %H:%M:%S"),sorted(int(v) for k,v in r.items() if k!="time" and v and int(v)>=0)) for r in rows if r["time"]]
tot=lag=good=0; worst=0
for f in sorted(glob.glob(L+r"\2026-12-26T20*\*_netstats.csv")):
    g=[r for r in csv.DictReader(open(f,errors="replace")) if r.get("network.rtt_average")]; t=datetime.fromtimestamp(os.path.getmtime(f))
    for r in reversed(g):
        a=t-timedelta(seconds=float(r["stats.duration"])); ms=1000*float(r["network.rtt_average"])
        s=[p[1][0] for tt,p1 in [] ] if False else [v[1] if len(v)>1 else 999 for x,v in P if a<=x<t]
        if s and ms>0:
            tot+=1
            if ms>=100: lag+=1; good+=max(s)<70; worst=max(worst,max(s))
        t=a
print(f"game: {tot} rows compared, {lag} with ping 100+; two paths under 70 ms in {good} of those; worst second-best {worst} ms")

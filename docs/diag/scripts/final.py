import csv
def pct(v): return f"{100*sum(0<=x<70 for x in v)/len(v):.0f}%"
rows=list(csv.DictReader(open(r"docs\diag\raw\2026-12-26T20-27_tcplog.csv",encoding="utf-8-sig")))
H=("madrid","paris","frankfurt","hetzner","ovh")
print("tcp",len(rows),rows[0]["time"],rows[-1]["time"])
W=[("20:26","21:00"),("21:00","21:30"),("21:30","22:00"),("22:00","22:31")]
for a,b in W:
    r=[x for x in rows if a<=x["time"]<b]
    if r: print(a,b,len(r),{h:pct([int(x[h+"_tcp"] or -1) for x in r]) for h in H})
rows=list(csv.DictReader(open(r"docs\diag\raw\2026-12-26T20-40_manyports.csv",encoding="utf-8-sig")))
print("16 paths",len(rows),rows[0]["time"],rows[-1]["time"])
for a,b in W:
    s=[]
    for x in rows:
        if a<=x["time"]<b:
            v=sorted(int(q) for k,q in x.items() if k!="time" and q and int(q)>=0); s.append((v[0] if v else 999, v[1] if len(v)>1 else 999, sum(q<70 for q in v)))
    if s: print(a,b,len(s),"worst best",max(q[0] for q in s),"worst second",max(q[1] for q in s),"rounds with 2 under 70:",sum(q[2]>=2 for q in s),"fewest under 70",min(q[2] for q in s))

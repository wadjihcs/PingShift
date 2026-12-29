import re,glob,os,statistics as st
for f in sorted(glob.glob(r"docs\diag\raw\2026-12-26T*_ping-*.txt")):
    t=open(f,encoding="utf-8-sig",errors="replace").read()
    v=[int(x) for x in re.findall(r"(?:time|temps|durée)\s*[=<]\s*(\d+)",t)]
    m=re.search(r"Sent = (\d+), Received = (\d+)",t)
    n=os.path.basename(f)
    if v:
        s=sorted(v); print(f"{n}: replies {len(v)}{' of '+m.group(1) if m else ''}, median {st.median(v):.0f}, p95 {s[int(.95*(len(s)-1))]}, max {s[-1]}")
    else: print(n,"no replies",m.groups() if m else "")

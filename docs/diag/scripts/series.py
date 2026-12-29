import csv,glob,os,re
G=r'D:\Riot Games\League of Legends\Logs\GameLogs'
print('id | GameID tail | map | adapters(rows) | end')
for d in sorted(glob.glob(G+r'\*')):
    n=os.path.basename(d); r=glob.glob(d+r'\*r3dlog.txt'); x=open(r[0],encoding='utf-8',errors='replace').read() if r else ''
    gid=re.search(r'GameID[=(](\d+)',x); m=sorted(set(re.findall(r'(?i)\bmap(\d{2})\b',x)))[:4]
    end=re.findall(r'for reason ([^\n]{0,45})',x)[-3:]
    f=glob.glob(d+r'\*netstats.csv'); ad={}
    if f:
        for q in csv.DictReader(open(f[0],encoding='utf-8',errors='replace')): ad[q['network.adapter']]=ad.get(q['network.adapter'],0)+1
    print(n,gid and gid.group(1)[-6:],m,ad,[e.strip()[:28] for e in end][:2])
for n in ['2026-12-04T21-57-26','2026-12-12T19-32-20','2026-12-12T19-54-00','2026-12-15T22-50-19','2026-12-19T19-42-37','2026-12-21T19-18-31','2026-12-22T20-52-03']:
    R=[q for q in csv.DictReader(open(glob.glob(G+'\\'+n+r'\*netstats.csv')[0],encoding='utf-8',errors='replace')) if q.get('game.time')]
    print(n,[round(float(q['network.rtt_average'] or 0)*1000) for q in R][::3])

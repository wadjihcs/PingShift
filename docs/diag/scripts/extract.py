import csv,glob,os,re,statistics as st,json,sys
G=r'D:\Riot Games\League of Legends\Logs\GameLogs'
out=[]
for d in sorted(glob.glob(G+r'\*')):
    n=os.path.basename(d); f=glob.glob(d+r'\*netstats.csv')
    if not f: print(n,'no netstats',os.listdir(d)); continue
    rows=[r for r in csv.DictReader(open(f[0],encoding='utf-8',errors='replace')) if r.get('game.time')]
    def fl(r,k):
        try: return float(r[k])
        except: return None
    t=[fl(r,'game.time') for r in rows]; rtt=[(fl(r,'network.rtt_average') or 0)*1000 for r in rows]
    jit=[(fl(r,'network.rtt_jitter') or 0)*1000 for r in rows]
    lost=sum(fl(r,'network.packets_lost') or 0 for r in rows); sent=sum(fl(r,'network.packets_sent') or 0 for r in rows)
    good=[x for x in rtt if x>0]
    if not good: print(n,'no rtt'); continue
    def at(s):
        c=[(abs(a-s),b) for a,b in zip(t,rtt) if a is not None and b>0]
        m=min(c); return round(m[1]) if m[0]<=15 else None
    q=sorted(good); r3=glob.glob(d+r'\*r3dlog.txt'); x=open(r3[0],encoding='utf-8',errors='replace').read() if r3 else ''
    skin=re.search(r'mapskin = (\w*)',x); mode=re.findall(r'(?i)(?:game ?mode|mutator|queue ?(?:id|type)?)\W{1,4}(\w+)',x)[:4]
    end=re.findall(r'(?i)(?:exit ?code|end ?of ?game|gameresult|victory|defeat)[^\n]{0,60}',x)[-2:]
    out.append(dict(n=n,ips=sorted({r['network.peer_address'] for r in rows}),ad=sorted({r['network.adapter'] for r in rows}),dur=round(max(a or 0 for a in t)/60,1),p5=at(300),p15=at(900),med=round(st.median(good),1),mn=round(q[0],1),p95=round(q[int(.95*(len(q)-1))],1),mx=round(q[-1],1),jit=round(st.median(jit),1),jmx=round(max(jit),1),loss=round(100*lost/sent,2) if sent else None,skin=skin and skin.group(1),mode=mode,end=end))
json.dump(out,open(sys.argv[1],'w'))
for o in out: print(o['n'],','.join(o['ips']),'/'.join(o['ad'])[:12],f"{o['dur']}m 5m={o['p5']} 15m={o['p15']} med={o['med']} min={o['mn']} p95={o['p95']} max={o['mx']} jit={o['jit']}/{o['jmx']} loss%={o['loss']}",o['skin'],o['mode'],o['end'])

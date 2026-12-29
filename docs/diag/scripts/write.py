import csv,glob,os,re,statistics as st
from datetime import datetime,timedelta
G=r'D:\Riot Games\League of Legends\Logs\GameLogs'
games={}
for d in sorted(glob.glob(G+r'\*')):
    n=os.path.basename(d); f=glob.glob(d+r'\*netstats.csv'); r=glob.glob(d+r'\*r3dlog.txt')
    if not f or not r: continue
    gid=re.search(r'GameID[=(](\d+)',open(r[0],encoding='utf-8',errors='replace').read()).group(1)
    g=games.setdefault(gid,dict(start=datetime.strptime(n,'%Y-%m-%dT%H-%M-%S'),s=[],segs=0)); g['segs']+=1
    for q in csv.DictReader(open(f[0],encoding='utf-8',errors='replace')):
        try: t=float(q['game.time']); v=float(q['network.rtt_average'])*1000
        except (TypeError,ValueError): continue
        if v>0: g['s'].append((t,v,float(q['network.rtt_jitter'])*1000,float(q['network.packets_lost']),float(q['network.packets_sent']),q['network.adapter'],q['network.peer_address']))
def at(s,x):
    m=min(s,key=lambda a:abs(a[0]-x)); return round(m[1]) if abs(m[0]-x)<=15 else ''
def window(a,b):
    # night = overlaps 21:00-01:00; day = starts 06:00-18:00; else evening / late
    for k in (-1,0):
        lo=a.replace(hour=21,minute=0,second=0)+timedelta(days=k)
        if a<lo+timedelta(hours=4) and b>lo: return 'night'
    return 'day' if 6<=a.hour<18 else 'evening' if a.hour>=18 else 'late'
M=[];X=[]
for g in games.values():
    s=g['s']; v=sorted(a[1] for a in s); dur=max(a[0] for a in s); end=g['start']+timedelta(seconds=dur)
    ts=g['start'].strftime('%Y-%m-%dT%H:%M:%S'); ip='|'.join(sorted({a[6] for a in s})); ad='|'.join(sorted({a[5] for a in s})).replace('Wireless','wifi').replace('Ethernet','wired')
    p5,p15=at(s,300),at(s,900); w=window(g['start'],end)
    if p5!='' and p15!='': M.append([ts,ip,p5,p15,ad,'unknown','unknown'])
    X.append([ts,w,ad,round(dur/60,1),g['segs'],round(v[0],1),round(st.median(v),1),round(v[int(.95*(len(v)-1))],1),round(v[-1],1),round(100*sum(x>=100 for x in v)/len(v),1),round(st.median(a[2] for a in s),1),round(100*sum(a[3] for a in s)/sum(a[4] for a in s),3)])
for p,h,R in(('docs/diag/matches.csv','timestamp,server_ip,ping_at_5min,ping_at_15min,wired_or_wifi,household_streaming,match_outcome',M),('docs/diag/match_stats.csv','timestamp,window,adapter,minutes,sessions,rtt_min_ms,rtt_median_ms,rtt_p95_ms,rtt_max_ms,pct_samples_over_100ms,jitter_median_ms,loss_pct',X)):
    with open(p,'w',newline='',encoding='utf-8') as o: o.write(h+'\n'); csv.writer(o,lineterminator='\n').writerows(R)
print(len(M),'rows in matches.csv;',len(X),'games in match_stats')
full={m[0] for m in M}
for w in('day','evening','night','late'):
    for a in('wifi','wired'):
        q=[x for x in X if x[1]==w and x[2]==a and x[0] in full]
        if q: print(w,a,'n=',len(q),'median of medians',round(st.median(x[6] for x in q),1),'range',min(x[6] for x in q),'-',max(x[6] for x in q),'games with any >=100ms:',sum(x[9]>0 for x in q),'games >5% samples over 100:',[(x[0],x[9]) for x in q if x[9]>5])
for x in X:
    if x[1]!='day': print(x)

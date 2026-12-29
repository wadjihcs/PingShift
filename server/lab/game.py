# One player: 50 packets a second to the match server. python3 game.py NAME SECONDS
import socket,sys,time
name=sys.argv[1].encode(); n=int(float(sys.argv[2])*50); s=socket.socket(socket.AF_INET,socket.SOCK_DGRAM); s.settimeout(0.001)
got={}; wrong=0; src=set(); t0=time.time(); sent={}; i=0
while time.time()<t0+n/50+1:
    if i<n and time.time()>=t0+i/50:
        try: s.sendto(b"%s|%d"%(name,i),("162.249.72.5",7024))
        except OSError: pass
        sent[i]=time.time(); i+=1
    try: d=s.recv(2048).split(b"|")
    except OSError: continue
    if d[0]!=name: wrong+=1
    else: got[int(d[1])]=time.time(); src.add(d[2].decode())
miss=[k for k in range(n) if k not in got]; run=best=0
for k in range(n): run=0 if k in got else run+1; best=max(best,run)
print(sys.argv[1],"sent",n,"back",len(got),"lost",len(miss),"longest gap",best*20,"ms, someone else's:",wrong,"seen by Riot as",sorted(src))

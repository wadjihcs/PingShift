import socket, struct, sys, time, statistics as st
from concurrent.futures import ThreadPoolExecutor
H = {"Oracle Frankfurt":"objectstorage.eu-frankfurt-1.oraclecloud.com","Oracle Paris":"objectstorage.eu-paris-1.oraclecloud.com","Oracle Marseille":"objectstorage.eu-marseille-1.oraclecloud.com","Oracle Madrid":"objectstorage.eu-madrid-1.oraclecloud.com","Oracle Milan":"objectstorage.eu-milan-1.oraclecloud.com","Oracle Amsterdam":"objectstorage.eu-amsterdam-1.oraclecloud.com","Oracle Zurich":"objectstorage.eu-zurich-1.oraclecloud.com","AWS Frankfurt":"ec2.eu-central-1.amazonaws.com","AWS Paris":"ec2.eu-west-3.amazonaws.com","AWS Milan":"ec2.eu-south-1.amazonaws.com","AWS Spain":"ec2.eu-south-2.amazonaws.com","Hetzner Falkenstein":"fsn1-speed.hetzner.com"}
def one(ip):
    s = socket.socket(); s.settimeout(0.9); t = time.perf_counter()
    try: s.connect((ip, 443)); return 1000*(time.perf_counter()-t)
    except OSError: return None
    finally: s.close()
def run(item):
    name, host = item
    try: ip = socket.gethostbyname(host)
    except OSError: return name, None, []
    r = []
    for _ in range(40): r.append(one(ip)); time.sleep(0.25)
    return name, ip, r
with ThreadPoolExecutor(12) as ex: res = list(ex.map(run, H.items()))
print(time.strftime("%H:%M:%S"), "40 new connections each"); print("| place | fastest | median | under 70 ms | no answer |\n|---|---|---|---|---|")
for n, ip, r in sorted(res, key=lambda x: -sum(v is not None and v < 70 for v in x[2])):
    ok = sorted(v for v in r if v is not None)
    print(f"| {n} | {ok[0]:.0f} | {st.median(ok):.0f} | {100*sum(v<70 for v in ok)//len(r)} % | {len(r)-len(ok)} |" if ok else f"| {n} | - | - | - | {len(r)} |")

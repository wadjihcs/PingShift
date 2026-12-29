import socket, ssl, sys, time, statistics as st
from concurrent.futures import ThreadPoolExecutor
H = {"Madrid":"objectstorage.eu-madrid-1.oraclecloud.com","Marseille":"objectstorage.eu-marseille-1.oraclecloud.com","Frankfurt":"objectstorage.eu-frankfurt-1.oraclecloud.com","Amsterdam":"objectstorage.eu-amsterdam-1.oraclecloud.com","AWS Paris":"ec2.eu-west-3.amazonaws.com"}
ctx = ssl.create_default_context()
def one(ip, host):
    # The handshake must reach the real server, so a proxy answering the connect cannot fake it.
    try:
        with socket.create_connection((ip, 443), 2) as s:
            t = time.perf_counter()
            with ctx.wrap_socket(s, server_hostname=host): return 1000*(time.perf_counter()-t)
    except OSError: return None
def run(i):
    n, h = i
    try: ip = socket.gethostbyname(h)
    except OSError: return n, []
    r = []
    for _ in range(20): r.append(one(ip, h)); time.sleep(0.3)
    return n, r
with ThreadPoolExecutor(5) as ex: res = list(ex.map(run, H.items()))
for n, r in res:
    ok = sorted(v for v in r if v is not None)
    print(f"{n}: fastest {ok[0]:.0f}, median {st.median(ok):.0f}, slowest {ok[-1]:.0f}, failed {len(r)-len(ok)}" if ok else f"{n}: no answer")

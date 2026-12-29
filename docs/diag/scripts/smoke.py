import os, socket, statistics, subprocess, sys, tempfile, threading, time
exe = sys.argv[1]; key = os.path.join(tempfile.mkdtemp(), "k"); open(key, "w").write(os.urandom(16).hex() + "\n")
echo = socket.socket(socket.AF_INET, socket.SOCK_DGRAM); echo.bind(("127.0.0.1", 0)); hits = []
def loop():
    seen = set()
    while True:
        d, a = echo.recvfrom(2048); hits.append(d)
        if d not in seen: seen.add(d); echo.sendto(d, a)
threading.Thread(target=loop, daemon=True).start()
s = subprocess.Popen([exe, "server", "127.0.0.1:51900", "127.0.0.1:%d" % echo.getsockname()[1], key])
c = subprocess.Popen([exe, "client", "127.0.0.1:51900", key], stdout=subprocess.PIPE, text=True)
try:
    time.sleep(1.5); g = socket.socket(socket.AF_INET, socket.SOCK_DGRAM); g.settimeout(1); r = []; lost = 0
    for i in range(300):
        m = i.to_bytes(4, "big") + bytes(1388 if i % 10 == 0 else 100); t = time.perf_counter(); g.sendto(m, ("127.0.0.1", 51821))
        try:
            while g.recv(2048) != m: pass
            r.append(1000 * (time.perf_counter() - t))
        except socket.timeout: lost += 1
        time.sleep(0.015)
    r.sort(); print(f"added delay median {statistics.median(r):.2f} ms, p95 {r[int(.95*len(r))]:.2f} ms, lost {lost}, copies per packet {len(hits)/300:.2f}")
    print(c.stdout.readline().strip()); print(c.stdout.readline().strip())
finally: c.kill(); s.kill()
for a in (["client", "nonsense", key], ["client", "127.0.0.1:1", "missing"], []):
    p = subprocess.run([exe, *a], capture_output=True, text=True); print(p.returncode, p.stderr.splitlines()[0])

"""Is some path fast at every moment? 16 fixed UDP ports, one small DNS lookup each to 9.9.9.9 every 10 s."""
import os, select, socket, sys, time
from datetime import datetime

end, out = datetime.fromisoformat(sys.argv[1]), sys.argv[2]
QUESTION = b"\x07example\x03com\x00\x00\x01\x00\x01"
socks = []
for _ in range(16):
    s = socket.socket(socket.AF_INET, socket.SOCK_DGRAM); s.connect(("9.9.9.9", 53)); socks.append(s)
with open(out, "w", newline="\n") as f:
    f.write("time," + ",".join(f"port{s.getsockname()[1]}" for s in socks) + "\n")
    while datetime.now() < end:
        began, sent, got = time.time(), {}, {}
        for s in socks:
            tag = os.urandom(2)
            try:
                s.send(tag + b"\x01\x00\x00\x01\x00\x00\x00\x00\x00\x00" + QUESTION); sent[s] = (tag, time.perf_counter())
            except OSError:
                pass
            time.sleep(0.03)
            limit = 0
            while True:
                ready = select.select([x for x in sent if x not in got], [], [], limit)[0] if len(got) < len(sent) else []
                if not ready: break
                for x in ready:
                    try:
                        if x.recv(1500)[:2] == sent[x][0]: got[x] = round(1000 * (time.perf_counter() - sent[x][1]))
                    except OSError: pass
        stop = time.perf_counter() + 0.9
        while len(got) < len(sent) and time.perf_counter() < stop:
            for x in select.select([x for x in sent if x not in got], [], [], max(0, stop - time.perf_counter()))[0]:
                try:
                    if x.recv(1500)[:2] == sent[x][0]: got[x] = round(1000 * (time.perf_counter() - sent[x][1]))
                except OSError: pass
        f.write(datetime.now().strftime("%H:%M:%S") + "," + ",".join(str(got.get(s, -1)) for s in socks) + "\n"); f.flush()
        time.sleep(max(0, 10 - (time.time() - began)))

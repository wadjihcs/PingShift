"""Same question as path_test.py, for UDP, which is what League uses.

Sends small DNS lookups for example.com to public DNS servers from fixed source ports, several rounds in a row.
9.9.9.9 is reached over the congested international routes; 1.1.1.1 is the nearby comparison.

usage: python relay-test/path_test_udp.py [dns server ...]
"""
import os, socket, statistics as st, sys, time

PORTS = range(40200, 40212)
ROUNDS = 5
QUESTION = b"\x07example\x03com\x00\x00\x01\x00\x01"

for ip in sys.argv[1:] or ["9.9.9.9", "1.1.1.1"]:
    socks = {}
    for p in PORTS:
        s = socket.socket(socket.AF_INET, socket.SOCK_DGRAM)
        s.bind(("", p))
        s.connect((ip, 53))
        s.settimeout(0.9)
        socks[p] = s
    got = {p: [] for p in PORTS}
    for _ in range(ROUNDS):
        for p, s in socks.items():
            tag = os.urandom(2)
            t = time.perf_counter()
            ms = None
            try:
                s.send(tag + b"\x01\x00\x00\x01\x00\x00\x00\x00\x00\x00" + QUESTION)
                while s.recv(1500)[:2] != tag:      # ignore late answers to earlier lookups
                    pass
                ms = round(1000 * (time.perf_counter() - t))
            except OSError:
                pass
            got[p].append(ms)
            time.sleep(0.05)
    for s in socks.values():
        s.close()
    print(f"UDP to {ip} at {time.strftime('%H:%M:%S')}, ms per round")
    for p, v in got.items():
        print(f"  source port {p}: " + " ".join("-".rjust(4) if x is None else str(x).rjust(4) for x in v))
    ok = [st.median([x for x in v if x is not None]) for v in got.values() if any(x is not None for x in v)]
    if ok:
        print(f"  port medians, sorted: {sorted(ok)}")

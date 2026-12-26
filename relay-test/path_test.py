"""Does each connection get its own fast or slow path?

Opens TCP connections to one host from a set of fixed source ports, several rounds in a row.
If the network assigns a path per connection, a port stays fast or slow in every round, while ports differ.
If it is only random delay, every port is a mix.

usage: python relay-test/path_test.py [host ...]
"""
import socket, statistics as st, struct, sys, time

PORTS = range(40100, 40110)
ROUNDS = 4


def connect_ms(ip, port):
    s = socket.socket(socket.AF_INET, socket.SOCK_STREAM)
    try:
        # Close with a reset so the same source port can be used again straight away.
        s.setsockopt(socket.SOL_SOCKET, socket.SO_LINGER, struct.pack("hh", 1, 0))
        s.bind(("", port))
        s.settimeout(0.9)
        t = time.perf_counter()
        s.connect((ip, 443))
        return round(1000 * (time.perf_counter() - t))
    except OSError:
        return None
    finally:
        s.close()


for host in sys.argv[1:] or ["mad-es-ping.vultr.com", "par-fr-ping.vultr.com"]:
    ip = socket.gethostbyname(host)
    got = {p: [] for p in PORTS}
    for _ in range(ROUNDS):
        for p in PORTS:
            got[p].append(connect_ms(ip, p))
            time.sleep(0.05)
    print(f"{host} ({ip}) at {time.strftime('%H:%M:%S')}, ms per round")
    for p, v in got.items():
        print(f"  source port {p}: " + " ".join("-".rjust(4) if x is None else str(x).rjust(4) for x in v))
    ok = [st.median([x for x in v if x is not None]) for v in got.values() if any(x is not None for x in v)]
    if ok:
        print(f"  port medians, sorted: {sorted(ok)}")

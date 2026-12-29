"""Does each connection get its own fast or slow path?

Asks one server from a set of fixed source ports, several rounds in a row. If the network gives every connection a path of its own,
a port stays fast or slow in every round, while ports differ. If it is only random delay, every port is a mix.

tcp opens connections to port 443. udp, which is what League uses, sends small DNS lookups. 9.9.9.9 is reached over the congested
international routes; 1.1.1.1 is the nearby comparison.

usage: python tools/paths.py tcp|udp [server ...]
"""
import os, socket, statistics as st, struct, sys, time

ROUNDS, PATIENCE = 4, 0.9
QUESTION = b"\x01\x00\x00\x01\x00\x00\x00\x00\x00\x00\x07example\x03com\x00\x00\x01\x00\x01"


def tcp(ip, port):
    with socket.socket(socket.AF_INET, socket.SOCK_STREAM) as s:
        # Close with a reset so the same source port can be used again straight away.
        s.setsockopt(socket.SOL_SOCKET, socket.SO_LINGER, struct.pack("hh", 1, 0))
        s.bind(("", port))
        s.settimeout(PATIENCE)
        s.connect((ip, 443))


def udp(ip, port):
    with socket.socket(socket.AF_INET, socket.SOCK_DGRAM) as s:
        s.bind(("", port))
        s.connect((ip, 53))
        s.settimeout(PATIENCE)
        tag = os.urandom(2)
        s.send(tag + QUESTION)
        while s.recv(1500)[:2] != tag:      # ignore late answers to earlier lookups
            pass


KINDS = {"tcp": (tcp, range(40100, 40110), ["mad-es-ping.vultr.com", "par-fr-ping.vultr.com"]), "udp": (udp, range(40200, 40212), ["9.9.9.9", "1.1.1.1"])}


def ms(ask, ip, port):
    began = time.perf_counter()
    try:
        ask(ip, port)
        return round(1000 * (time.perf_counter() - began))
    except OSError:
        return None
    finally:
        time.sleep(0.05)


def main():
    if len(sys.argv) < 2 or sys.argv[1] not in KINDS:
        sys.exit(__doc__)
    ask, ports, usual = KINDS[sys.argv[1]]
    for server in sys.argv[2:] or usual:
        ip = socket.gethostbyname(server)
        rounds = [[ms(ask, ip, p) for p in ports] for _ in range(ROUNDS)]
        print(f"{sys.argv[1]} to {server} ({ip}) at {time.strftime('%H:%M:%S')}, ms per round")
        middle = []
        for port, times in zip(ports, zip(*rounds)):
            print(f"  source port {port}: " + " ".join("-".rjust(4) if t is None else str(t).rjust(4) for t in times))
            answered = [t for t in times if t is not None]
            if answered:
                middle.append(st.median(answered))
        print(f"  port medians, sorted: {sorted(middle)}")


if __name__ == "__main__":
    main()

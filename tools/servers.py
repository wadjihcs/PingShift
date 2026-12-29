"""Where would a server for the relay be fastest right now?

Opens small connections to every place at the same moment, 16 paths each, like the relay does. The first half of the rounds picks each
place's best two paths. The second half shows what those two then give, so a lucky first answer doesn't count.

The numbers are the way to the place only. From there it is about 10 ms more to Riot (docs/decisions.md, 82).
Run it outside a match: it opens about a hundred connections a second for half a minute.

usage: python tools/servers.py [name=host ...]
"""
import socket, statistics as st, sys, time
from concurrent.futures import ThreadPoolExecutor

from paths import ms, tcp

PATHS, ROUNDS, FIRST_PORT = 16, 6, 41000
AZURE = "{}.handler.control.monitor.azure.com"     # exists in every region and answers from a machine in that region
PLACES = {
    # The five regions our Azure subscription allows. Brussels is where the server is.
    "Azure Brussels": AZURE.format("belgiumcentral"), "Azure Frankfurt": AZURE.format("germanywestcentral"),
    "Azure London": AZURE.format("uksouth"), "Azure Vienna": AZURE.format("austriaeast"),
    "Azure Copenhagen": AZURE.format("denmarkeast"),
    # Other companies, to see whether the place or the company makes the difference.
    "AWS Milan": "ec2.eu-south-1.amazonaws.com", "AWS Paris": "ec2.eu-west-3.amazonaws.com",
    "AWS Spain": "ec2.eu-south-2.amazonaws.com", "AWS Frankfurt": "ec2.eu-central-1.amazonaws.com",
    "Oracle Marseille": "iaas.eu-marseille-1.oraclecloud.com", "Oracle Madrid": "iaas.eu-madrid-1.oraclecloud.com",
    "Vultr Madrid": "mad-es-ping.vultr.com", "Vultr Paris": "par-fr-ping.vultr.com",
    "Google's nearest": "8.8.8.8", "Cloudflare's nearest": "1.1.1.1",
}


def middle(times):
    """The median, or None if fewer than half of the tries were answered."""
    answered = [t for t in times if t is not None]
    return st.median(answered) if times and 2 * len(answered) >= len(times) else None


def measure(number, host):
    try:
        ip = socket.gethostbyname(host)
    except OSError:
        return None
    ports = range(FIRST_PORT + number * PATHS, FIRST_PORT + (number + 1) * PATHS)
    rounds = [[ms(tcp, ip, p) for p in ports] for _ in range(ROUNDS)]
    pick, check = rounds[:ROUNDS // 2], rounds[ROUNDS // 2:]
    usual = [middle(times) for times in zip(*pick)]
    best = sorted((i for i in range(PATHS) if usual[i] is not None), key=lambda i: usual[i])[:2]
    # The relay sends every packet over both paths and the first copy counts.
    first = [min((r[i] for i in best if r[i] is not None), default=None) for r in check]
    every = [t for r in rounds for t in r]
    return middle(first), middle(every), sum(t is None for t in every)


def shown(value):
    return "-" if value is None else f"{value:.0f}"


def main():
    places = dict(a.split("=", 1) for a in sys.argv[1:]) or PLACES
    print(f"{time.strftime('%Y-%m-%d %H:%M:%S')}, ms to each place, {PATHS} paths, {ROUNDS} rounds\n")
    with ThreadPoolExecutor(len(places)) as pool:
        found = dict(zip(places, pool.map(measure, range(len(places)), places.values())))
    print("| place | best two paths | an ordinary path | no answer |\n|---|---|---|---|")
    for name, r in sorted(found.items(), key=lambda x: (x[1] is None or x[1][0] is None, x[1] and x[1][0])):
        print(f"| {name} | " + (f"{shown(r[0])} | {shown(r[1])} | {100 * r[2] // (PATHS * ROUNDS)} % |" if r else "not found | | |"))


if __name__ == "__main__":
    main()

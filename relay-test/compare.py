"""Compare League's own ping with the relay on and off.

usage: python relay-test/compare.py docs/diag/raw/<time>_relay.csv [folder with League's GameLogs]

League writes one ping row every 10 s. A row counts as "relay" only if WireGuard was on during all of it,
and as "direct" only if it was off during all of it. Rows near a switch are skipped.
"""
import csv, glob, os, sys
from datetime import datetime, timedelta

LOGS = r"D:\Riot Games\League of Legends\Logs\GameLogs"
SETTLE = timedelta(seconds=10)      # League averages its ping, so ignore the first seconds after a switch
MIN_ROWS = 12                       # two minutes each way
GAIN_MS = 15                        # the brief's threshold


def game_rows(path):
    with open(path, encoding="utf-8", errors="replace", newline="") as f:
        rows = [r for r in csv.DictReader(f) if r.get("network.rtt_average")]
    t, out = datetime.fromtimestamp(os.path.getmtime(path)), []
    for r in reversed(rows):
        d = timedelta(seconds=float(r["stats.duration"]))
        out.append((t - d, t, 1000 * float(r["network.rtt_average"]), int(r["network.packets_lost"]),
                    int(r["network.packets_sent"]), float(r["game.time"])))
        t -= d
    return out[::-1]


def state(samples, a, b):
    s = [on for t, on in samples if a - SETTLE <= t < b]
    if len(s) < 5:
        return None
    return "relay" if all(s) else "direct" if not any(s) else None


def pct(v, p):
    v = sorted(v)
    return v[min(len(v) - 1, int(p * len(v)))]


def main():
    if len(sys.argv) < 2:
        sys.exit(__doc__)
    logs = sys.argv[2] if len(sys.argv) > 2 else LOGS
    with open(sys.argv[1], encoding="utf-8-sig", newline="") as f:
        samples = [(datetime.fromisoformat(r["time"]), r["relay_on"] == "1") for r in csv.DictReader(f)]
    if not samples:
        sys.exit("The relay log is empty.")
    got, skipped = {"direct": [], "relay": []}, 0
    for path in glob.glob(os.path.join(logs, "*", "*_netstats.csv")):
        if datetime.fromtimestamp(os.path.getmtime(path)) < samples[0][0]:
            continue
        for a, b, rtt, lost, sent, game_time in game_rows(path):
            if game_time < 5 or a < samples[0][0] or b > samples[-1][0]:
                continue
            s = state(samples, a, b)
            if s:
                got[s].append((rtt, lost, sent))
            else:
                skipped += 1
    print("| route | rows of 10 s | median ms | p95 ms | worst ms | loss % |\n|---|---|---|---|---|---|")
    for name, v in got.items():
        if v:
            r = [x[0] for x in v]
            loss = 100 * sum(x[1] for x in v) / max(1, sum(x[2] for x in v))
            print(f"| {name} | {len(v)} | {pct(r, .5):.0f} | {pct(r, .95):.0f} | {max(r):.0f} | {loss:.2f} |")
        else:
            print(f"| {name} | 0 | - | - | - | - |")
    print(f"\n{skipped} rows skipped near a switch.")
    if min(len(v) for v in got.values()) < MIN_ROWS:
        print(f"Not enough data: each route needs at least {MIN_ROWS} rows.")
        return
    gain = pct([x[0] for x in got["direct"]], .95) - pct([x[0] for x in got["relay"]], .95)
    print(f"The relay changed p95 ping by {-gain:+.0f} ms. " +
          ("That passes the 15 ms threshold." if gain >= GAIN_MS else "That does not pass the 15 ms threshold."))


if __name__ == "__main__":
    main()

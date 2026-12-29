import csv, os, subprocess, sys
from datetime import datetime, timedelta
t = sys.argv[1]; tool = sys.argv[2]
end = datetime.now().replace(microsecond=0); start = end - timedelta(minutes=12)
def run(name, relay_ping, on_for):
    # 3 min off, 3 on, repeated; direct 145 ms
    with open(os.path.join(t, name), "w", newline="") as f:
        w = csv.writer(f); w.writerow(["time", "relay_on", "tunnel"])
        for i in range(0, 721, 2):
            on = on_for(i); w.writerow([(start + timedelta(seconds=i)).isoformat(), int(on), 28 if on and i % 6 else -1])
    p = os.path.join(t, "logs", "a", "x_netstats.csv")
    with open(p, "w", newline="") as f:
        w = csv.writer(f); w.writerow(["game.time", "network.packets_lost", "network.packets_sent", "network.rtt_average", "stats.duration"])
        for i in range(10, 721, 10):
            w.writerow([i, 1, 500, (relay_ping if on_for(i - 1) else 145) / 1000, 10])
    os.utime(p, (end.timestamp(), end.timestamp()))
    print("=====", name); print(subprocess.run([sys.executable, tool, os.path.join(t, name), os.path.join(t, "logs")], capture_output=True, text=True).stdout)
alt = lambda i: (i // 180) % 2 == 1
run("faster.csv", 60, alt); run("same.csv", 140, alt); run("nodata.csv", 60, lambda i: False)

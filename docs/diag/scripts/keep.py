import csv, glob, os
src = r"D:\Riot Games\League of Legends\Logs\GameLogs"
dst = os.path.join("docs", "diag", "raw", "netstats")
os.makedirs(dst, exist_ok=True)
n = 0
for f in sorted(glob.glob(os.path.join(src, "*", "*_netstats.csv"))):
    rows = list(csv.reader(open(f, encoding="utf-8", errors="replace")))
    if not rows or "player.id" not in rows[0]:
        continue
    k = rows[0].index("player.id")
    with open(os.path.join(dst, os.path.basename(f)), "w", newline="", encoding="utf-8") as o:
        csv.writer(o, lineterminator="\n").writerows([r[:k] + r[k+1:] for r in rows])
    n += 1
print("copied", n)

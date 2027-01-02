"""Say whether Skippr helps, from the notes it keeps about every match.

usage: python tools/proof.py [folder with the proof-*.csv files]

Skippr writes one line for each of League's readings, every 10 s (NotesFile.cs, so both have to change together). On the first
evenings it also gives the game back to the normal route for one reading, 2 minutes after it took over. That look is the only fair
comparison: the same match, seconds apart. What the normal route took BEFORE Skippr took over flatters Skippr, because it only
takes over in a bad moment.

The rule was fixed on 2027-01-02, before there was any look. It takes the first look of each of the first 8 evenings. The matches of
one evening resemble each other, so more looks don't prove more, and the app asks for the later ones only while its ping is high:
  Skippr helps    if the normal route was at least 5 ms slower on so many evenings that luck would do it in less than 1 of 20 tries.
                  With 8 evenings that takes 7. A tie counts against Skippr.
  Its estimate    (the path to the server plus 10 ms) is good if half of it is within 5 ms of League's ping, and 90 % within 15.
"""
import glob, itertools, os, statistics, sys
from datetime import datetime, timedelta, timezone
from math import comb

FIELDS = "time,way,since,ping,jitter,lost,sent,first,second,direct,google,through_google".split(",")
PATHS = FIELDS[7:11]                # empty while Skippr is off
EVENINGS, LUCK = 8, 0.05
GAIN = 5                            # ms, the same as in SpeedCheck.cs
BEYOND = 10                         # ms from the server on to Riot, the same as in SpeedCheck.cs
WHOLE = 6                           # seconds; with less, a reading belongs mostly to the way before
BEFORE = 6                          # so many readings through Skippr are compared with the look
NEW_MATCH = timedelta(seconds=60)
EARLY = timedelta(minutes=3)        # a takeover before that means that the match began badly


def reading(line):
    """One line of the notes, or None if it is damaged. Only the paths can be unknown."""
    values = line.split(",")
    if len(values) != len(FIELDS):
        return None
    try:
        row = {name: float(v) if v or name not in PATHS else None for name, v in zip(FIELDS[2:], values[2:])}
        return dict(row, way=values[1], time=datetime.strptime(values[0], "%Y-%m-%dT%H:%M:%SZ").replace(tzinfo=timezone.utc).astimezone())
    except ValueError:
        return None


def read(folder):
    """All readings in order, and how many lines are damaged. After a power cut, a line can be cut off or full of zeros."""
    lines = []
    for path in sorted(glob.glob(os.path.join(folder, "proof-*.csv"))):
        with open(path, encoding="utf-8", errors="replace") as f:
            lines += [line for line in f.read().replace("\0", "").splitlines() if line and line != ",".join(FIELDS)]
    rows = [r for r in map(reading, lines) if r]
    return sorted(rows, key=lambda r: r["time"]), len(lines) - len(rows)


def matches(rows):
    out = []
    for r in rows:
        if not out or r["time"] - out[-1][-1]["time"] > NEW_MATCH:
            out.append([])
        out[-1].append(r)
    return out


def first_look(match):
    """(time, takeover, ping through Skippr, ping right after that on the normal route) of the match's first look, or None.

    It also counts if Skippr gave the match back because it was too slow."""
    rest = list(itertools.dropwhile(lambda r: r["way"] != "Skippr", match))
    through = list(itertools.takewhile(lambda r: r["way"] == "Skippr", rest))
    after = itertools.takewhile(lambda r: r["way"] == "Normal", rest[len(through):])
    skippr = [r["ping"] for r in through if r["since"] >= WHOLE][-BEFORE:]
    normal = next((r for r in after if r["since"] >= WHOLE), None)
    return (normal["time"], rest[0]["time"] - match[0]["time"], statistics.mean(skippr), normal["ping"]) if skippr and normal else None


def evening(time):
    """A match after midnight still belongs to the evening before, the same as in Proof.cs."""
    return (time - timedelta(hours=4)).date()


def counted(looks):
    """The looks that the rule is about."""
    return [next(same) for _, same in itertools.groupby(looks, key=lambda look: evening(look[0]))][:EVENINGS]


def luck(wins, of):
    """How often a coin would do as well."""
    return sum(comb(of, k) for k in range(wins, of + 1)) / 2 ** of


def verdict(looks):
    first = counted(looks)
    if len(first) < EVENINGS:
        return f"Not enough yet: {len(first)} evenings with a look, and it takes {EVENINGS}. Keep playing with Skippr on."
    wins = sum(normal - skippr >= GAIN for _, _, skippr, normal in first)
    said = f"The normal route was at least {GAIN} ms slower on {wins} of the first {EVENINGS} evenings. Luck alone does that in {100 * luck(wins, EVENINGS):.1f} % of all tries."
    return ("PROVEN: Skippr helps in the matches that it takes over. " if luck(wins, EVENINGS) < LUCK else "NOT PROVEN: this could be luck. ") + said


def share(part, of):
    return f"{100 * part / of:.0f} %" if of else "-"


def loss(rows):
    sent = sum(r["sent"] for r in rows)
    return f"{100 * sum(r['lost'] for r in rows) / sent:.2f} %" if sent else "-"


def main():
    sys.stdout.reconfigure(encoding="utf-8")
    folder = sys.argv[1] if len(sys.argv) > 1 else os.path.join(os.environ["LOCALAPPDATA"], "Skippr")
    rows, damaged = read(folder)
    if not rows:
        sys.exit(f"There are no notes in {folder} yet. Skippr writes them during a match.")
    played = matches(rows)
    looks = [l for l in map(first_look, played) if l]
    print(verdict(looks))
    if looks:
        print("\n| look | Skippr ms | normal ms | gain ms | match began badly | counts |\n|---|---|---|---|---|---|")
        for look in looks:
            time, after, skippr, normal = look
            print(f"| {time:%d %b %H:%M} | {skippr:.0f} | {normal:.0f} | {normal - skippr:+.0f} | {'yes' if after <= EARLY else 'no'} | {'yes' if look in counted(looks) else 'no'} |")
        for name, early in (("began badly", True), ("got bad later", False)):
            gains = [n - s for _, after, s, n in looks if (after <= EARLY) == early]
            if gains:
                print(f"\nMatches that {name}: {len(gains)}, gain {statistics.mean(gains):+.0f} ms on average.", end="")
        print()

    whole = [r for r in rows if r["since"] >= WHOLE]
    carried = [r for r in whole if r["way"] == "Skippr"]
    off = [abs(r["ping"] - r["first"] - BEYOND) for r in carried if r["first"] is not None]
    print(f"\n{len(played)} matches from {rows[0]['time']:%d %b} to {rows[-1]['time']:%d %b}, {sum(any(r['way'] == 'Skippr' for r in m) for m in played)} of them through Skippr.")
    if off:
        good = statistics.median(off) <= 5 and sum(e <= 15 for e in off) >= 0.9 * len(off)
        print(f"Skippr's estimate is {'good' if good else 'NOT good'}: half of it is within {statistics.median(off):.0f} ms, and {share(sum(e <= 15 for e in off), len(off))} within 15.")
    normal = [r for r in whole if r["way"] == "Normal"]
    known = [r for r in normal if r["first"] is not None]
    if known:
        better = sum(r["ping"] - r["first"] - BEYOND >= GAIN for r in known)
        print(f"On the normal route, Skippr would have been at least {GAIN} ms faster in {share(better, len(known))} of the readings, by that estimate.")
    print("Packets lost: " + ", ".join(f"{loss(part)} {name}" for name, part in (("through Skippr", carried), ("on the normal route", normal)) if part) + ".")
    google = sum(r["through_google"] > 0 for r in carried)
    if google:
        print(f"Skippr used Google in {share(google, len(carried))} of its readings.")
    if damaged:
        print(f"{damaged} damaged {'line was' if damaged == 1 else 'lines were'} left out.")


if __name__ == "__main__":
    main()

"""The new look of the whole app, made from the logo: its flat colours, its slant, its cut corners and its lettering. Puts the letters, the map
and the games' pictures into app.src.html and writes app.html, a single file to click through. usage: python app.py"""
import json, math, os
from letters import GAP, LEAN, SHAPES
HERE = os.path.dirname(os.path.abspath(__file__))
HOME, SCALE = (3.06, 36.75, 640, 590), 23        # Algiers and where it is in the window; pixels per degree

def up(lat): return math.degrees(math.log(math.tan(math.radians(45 + lat / 2))))
def place(lon, lat):
    """A place in the window. The map leans like the letters."""
    rise = (up(lat) - up(HOME[1])) * SCALE
    return round(HOME[2] + (lon - HOME[0]) * SCALE + LEAN * rise, 1), round(HOME[3] - rise, 1)
def chop(points, slack):
    """Leaves out every point that is less than this far off the line (Douglas-Peucker), so the coasts get corners like the letters."""
    (ax, ay), (bx, by) = points[0], points[-1]
    far, at = max(((abs((bx - ax) * (ay - y) - (ax - x) * (by - ay)) / (math.hypot(bx - ax, by - ay) or 1) if (ax, ay) != (bx, by) else math.hypot(x - ax, y - ay)), i)
                  for i, (x, y) in enumerate(points[1:-1], 1)) if len(points) > 2 else (0, 0)
    return chop(points[:at + 1], slack)[:-1] + chop(points[at:], slack) if far > slack else [points[0], points[-1]]
def size(ring): return abs(sum(a[0] * b[1] - b[0] * a[1] for a, b in zip(ring, ring[1:]))) / 2

old = json.load(open(os.path.join(HERE, "..", "skippr.json"), encoding="utf-8"))        # the map (Natural Earth, public domain) and the games
coasts = [chop([place(*p) for p in zip(r[0::2], r[1::2])], 4) for r in old["map"]["land"]]
land = "".join("M" + "L".join("%g %g" % p for p in r) + "Z" for r in coasts if len(r) > 3 and size(r) > 160 and any(-50 < x < 1100 and -50 < y < 730 for x, y in r))
games = [{**g, "works": g["name"] == "League of Legends"} for g in old["games"]]
data = {"gap": GAP, "lean": LEAN, "shapes": SHAPES, "land": land, "home": place(*HOME[:2]), "brussels": place(4.35, 50.85), "paris": place(2.35, 48.86), "games": games}
page = open(os.path.join(HERE, "app.src.html"), encoding="utf-8").read()
open(os.path.join(HERE, "app.html"), "w", encoding="utf-8", newline="\n").write(page.replace("/*DATA*/", json.dumps(data, separators=(",", ":"))))
print(len(land), "map,", data["brussels"], data["paris"])

"""The second new look: Skippr as one machine, a silver plate with a dial next to a black screen. Puts the lettering, the map, the grain of
the metal and the games' pictures into steel.src.html and writes steel.html, a single file to click through. usage: python steel.py"""
import base64, io, json, math, os, random, sys
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(HERE, "..", "app"))
from letters import GAP, LEAN, SHAPES
from PIL import Image

# The camera over the map: where it looks, how far north is turned to the right, how steep it looks down, and its distance in degrees.
LOOK, TURN, STEEP, FAR, ZOOM = (8.2, 44.6), math.radians(38), math.radians(50), 60, 1560
MIDDLE, THICK = (396, 272), .6                  # where LOOK is on the screen, and how thick the land is
LIGHT = (-.45, .9)

def up(lat): return math.degrees(math.log(math.tan(math.radians(45 + lat / 2))))
def ground(lon, lat):
    x, y = lon - LOOK[0], up(lat) - up(LOOK[1])
    return x * math.cos(TURN) + y * math.sin(TURN), y * math.cos(TURN) - x * math.sin(TURN)
def see(u, v, high=0.0):
    """A point on the ground, or above it, as the camera sees it."""
    k = ZOOM / (FAR + v * math.cos(STEEP) - high * math.sin(STEEP))
    return round(MIDDLE[0] + u * k, 1), round(MIDDLE[1] - (v * math.sin(STEEP) + high * math.cos(STEEP)) * k, 1)
def keep(ring, side):
    """The part of a ring where side(u, v) is above 0."""
    out = []
    for p, q in zip(ring, ring[1:] + ring[:1]):
        a, b = side(*p), side(*q)
        if a > 0: out.append(p)
        if (a > 0) != (b > 0): out.append((p[0] + (q[0] - p[0]) * a / (a - b), p[1] + (q[1] - p[1]) * a / (a - b)))
    return out
def chop(points, slack):
    """Leaves out every point that is less than this far off the line (Douglas-Peucker), so the coasts get corners like the plates."""
    if len(points) < 3: return points
    (ax, ay), (bx, by) = points[0], points[-1]; long = math.hypot(bx - ax, by - ay)
    off = [abs((bx - ax) * (ay - y) - (ax - x) * (by - ay)) / long if long > 1e-9 else math.hypot(x - ax, y - ay) for x, y in points[1:-1]]
    far = max(off); at = off.index(far) + 1
    return chop(points[:at + 1], slack)[:-1] + chop(points[at:], slack) if far > slack else [points[0], points[-1]]
def area(ring): return sum(a[0] * b[1] - b[0] * a[1] for a, b in zip(ring, ring[1:] + ring[:1])) / 2
def inside(p, ring):
    hit = False
    for (ax, ay), (bx, by) in zip(ring, ring[1:] + ring[:1]):
        if (ay > p[1]) != (by > p[1]) and p[0] < (bx - ax) * (p[1] - ay) / (by - ay) + ax: hit = not hit
    return hit
def line(points, end=""): return "M" + "L".join("%g %g" % p for p in points) + end

old = json.load(open(os.path.join(HERE, "..", "skippr.json"), encoding="utf-8"))       # the map (Natural Earth, public domain) and the games
WALLS = [lambda u, v: u + 21, lambda u, v: 21 - u, lambda u, v: v + 17, lambda u, v: 23 - v]
land = []
for r in old["map"]["land"]:
    ring = chop([ground(*p) for p in zip(r[0::2], r[1::2])], .16)
    if ring[0] == ring[-1]: ring = ring[:-1]
    for wall in WALLS: ring = keep(ring, wall) if ring else ring
    if len(ring) > 2 and abs(area(ring)) > .12: land.append(ring if area(ring) > 0 else ring[::-1])
tops = "".join(line([see(u, v, THICK) for u, v in r], "Z") for r in land)
sides = ["", "", ""]                             # the edges that face the camera, from dark to light
for r in land:
    for p, q in zip(r, r[1:] + r[:1]):
        long = math.hypot(q[0] - p[0], q[1] - p[1]) or 1; n = ((q[1] - p[1]) / long, (p[0] - q[0]) / long)
        if n[1] < .25: sides[0 if n[0] > .35 else 2 if n[0] < -.35 else 1] += line([see(*p, THICK), see(*q, THICK), see(*q), see(*p)], "Z")
# The land at night: a grid of lights, brighter and larger the closer a big city is. The cities and their sizes are real (Natural Earth).
cities = [(*ground(c[0], c[1]), c[2]) for c in old["map"]["cities"]]
dots = ["", "", "", "", ""]
for a in range(-52, 53):
    for b in range(-42, 58):
        p = (a * .4 + (b % 2) * .2, b * .4); x, y = see(*p, THICK)
        if -5 < x < 747 and -5 < y < 532 and any(inside(p, r) for r in land):
            glow = sum(size ** .6 / (.35 + (p[0] - u) ** 2 + (p[1] - v) ** 2) for u, v, size in cities)
            dots[0 if glow < .55 else 1 if glow < 1.1 else 2 if glow < 2.2 else 3 if glow < 4.4 else 4] += "M%g %gh.1" % (x, y)
seams = ""
for b in old["map"]["borders"]:
    pts = chop([ground(*p) for p in zip(b[0::2], b[1::2])], .14); run = []
    for p in pts + [None]:
        if p and all(w(*p) > 0 for w in WALLS): run.append(see(*p, THICK))
        else:
            if len(run) > 1: seams += line(run)
            run = []

# A cross on every fifth degree: [x, y, longitude, latitude, on land].
crosses = []
for lon in range(-15, 36, 5):
    for lat in range(30, 61, 5):
        p = ground(lon, lat); dry = any(inside(p, r) for r in land); x, y = see(*p, THICK if dry else 0)
        if 24 < x < 722 and 14 < y < 500: crosses.append([x, y, lon, lat, dry])

def way(start, *steps):
    """A way over the map that only runs straight or at 45 degrees on the screen, like a trace on a circuit board."""
    out = [start]
    for x, y in steps: out.append((round(out[-1][0] + x, 1), round(out[-1][1] + y, 1)))
    return out
pc, server, match = ground(3.06, 36.75), ground(4.35, 50.85), ground(2.35, 48.86)
a, b, c = (see(*p, THICK) for p in (pc, server, match))
up = (a[1] - b[1]) / 2; fast = way(a, (up, -up), (b[0] - a[0] - 2 * up, 0), (up, -up))
down = c[1] - b[1]; last = way(b, (c[0] - b[0] + down, 0), (-down, down))
up = a[1] - c[1]; slow = way(a, (-50, -50), (0, -60), (up - 110, 110 - up), (c[0] - a[0] + 160 - up, 0))
rings = [line([see(pc[0] + r * math.cos(a / 60 * math.pi), pc[1] + r * math.sin(a / 60 * math.pi), THICK) for a in range(120)], "Z") for r in (3, 6, 9, 12, 15, 18)]

random.seed(7); tile = Image.new("LA", (128, 128))
tile.putdata([(255, int(a * 255)) if (v := random.gauss(0, 1)) > 0 else (0, int(a * 255)) for _ in range(128 * 128) if (a := min(.16, abs(random.gauss(0, .055)))) is not None])
grain = io.BytesIO(); tile.save(grain, "PNG", optimize=True)
def grey(art):
    """The same picture in the machine's grey."""
    picture = Image.open(io.BytesIO(base64.b64decode(art.split(",")[1]))).convert("RGBA"); light, clear = picture.convert("L").point(lambda v: int(v * .8)), picture.getchannel("A")
    out = io.BytesIO(); Image.merge("LA", (light, clear)).convert("RGBA").save(out, "WEBP", quality=78)
    return "data:image/webp;base64," + base64.b64encode(out.getvalue()).decode()
games = [{**g, "works": g["name"] == "League of Legends", **({} if g["name"] == "League of Legends" else {"grey": grey(g["art"])})} for g in old["games"]]
data = {"gap": GAP, "lean": LEAN, "shapes": SHAPES, "tops": tops, "sides": sides, "dots": dots, "seams": seams, "rings": rings, "crosses": crosses, "pc": see(*pc, THICK), "server": see(*server, THICK), "match": see(*match, THICK),
        "fast": fast, "last": last, "slow": slow, "grain": "data:image/png;base64," + base64.b64encode(grain.getvalue()).decode(), "games": games}
if __name__ == "__main__":
    page = open(os.path.join(HERE, "steel.src.html"), encoding="utf-8").read()
    open(os.path.join(HERE, "steel.html"), "w", encoding="utf-8", newline="\n").write(page.replace("/*DATA*/", json.dumps(data, separators=(",", ":"))))
    print({k: len(json.dumps(v)) for k, v in data.items()}, fast, last, slow)

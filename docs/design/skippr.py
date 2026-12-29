"""Makes docs/design/skippr.html, the clickable preview of the Skippr design, from skippr.src.html.

Run: python docs/design/skippr.py          puts the parts together
     python docs/design/skippr.py data     first reads the map and the game pictures again (skippr.json)

The map is Natural Earth's public-domain data. The game pictures are the ones Steam and Riot keep on this PC, made small.
"""
import base64, glob, io, json, os, re, sys, urllib.request

HERE = os.path.dirname(os.path.abspath(__file__))
SRC = "https://raw.githubusercontent.com/nvkelso/natural-earth-vector/master/geojson/"
WEST, EAST, SOUTH, NORTH = -22, 52, 22, 68
GAMES = [("league_of_legends.live", "League of Legends"), ("teamfighttactics.live", "Teamfight Tactics"), ("730", "Counter-Strike 2"), ("570", "Dota 2"),
         ("1422450", "Deadlock"), ("2767030", "Marvel Rivals"), ("2073850", "The Finals"), ("1172470", "Apex Legends"), ("578080", "PUBG"),
         ("359550", "Rainbow Six Siege"), ("252490", "Rust"), ("1938090", "Call of Duty"), ("2357570", "Overwatch 2"), ("1364780", "Street Fighter 6"),
         ("230410", "Warframe"), ("3564740", "Where Winds Meet"), ("1085660", "Destiny 2")]


def load(name, folder):
    path = os.path.join(folder, name + ".json") if folder else ""
    if os.path.exists(path): return json.load(open(path, encoding="utf-8"))
    return json.load(urllib.request.urlopen(SRC + name + ".geojson", timeout=60))


def clip(ring):
    """Cuts a closed ring to the map's edges (Sutherland-Hodgman)."""
    for axis, edge, keep in ((0, WEST, 1), (0, EAST, -1), (1, SOUTH, 1), (1, NORTH, -1)):
        out = []
        for a, b in zip(ring, ring[1:] + ring[:1]):
            ina, inb = (a[axis] - edge) * keep >= 0, (b[axis] - edge) * keep >= 0
            if ina != inb:
                t = (edge - a[axis]) / (b[axis] - a[axis]); cut = [a[0] + t * (b[0] - a[0]), a[1] + t * (b[1] - a[1])]
            if ina: out.append(a)
            if ina != inb: out.append(cut)
        ring = out
        if not ring: break
    return ring


def thin(points, slack):
    """Drops points that change a line by less than slack degrees (Douglas-Peucker)."""
    if len(points) < 3: return points
    (ax, ay), (bx, by) = points[0], points[-1]; dx, dy = bx - ax, by - ay; size = (dx * dx + dy * dy) ** .5
    far, at = max(((abs(dy * (x - ax) - dx * (y - ay)) / size if size else ((x - ax) ** 2 + (y - ay) ** 2) ** .5), i) for i, (x, y) in enumerate(points[1:-1], 1))
    return thin(points[:at + 1], slack)[:-1] + thin(points[at:], slack) if far > slack else [points[0], points[-1]]


def flat(points): return [round(v, 2) for p in points for v in p]


def maps(folder):
    land, borders, cities = [], [], []
    for f in load("ne_50m_land", folder)["features"]:
        g = f["geometry"]
        for poly in g["coordinates"] if g["type"] == "MultiPolygon" else [g["coordinates"]]:
            for ring in poly:
                ring = clip([p[:2] for p in ring[:-1]])
                if len(ring) < 3: continue
                w, h = (max(p[i] for p in ring) - min(p[i] for p in ring) for i in (0, 1))
                if max(w, h) > .35: land.append(flat(thin(ring + ring[:1], .035)))
    for f in load("ne_50m_admin_0_boundary_lines_land", folder)["features"]:
        g = f["geometry"]
        for line in g["coordinates"] if g["type"] == "MultiLineString" else [g["coordinates"]]:
            part = []
            for x, y, *_ in line + [[999, 999]]:
                if WEST <= x <= EAST and SOUTH <= y <= NORTH: part.append([x, y])
                else:
                    if len(part) > 1: borders.append(flat(thin(part, .04)))
                    part = []
    for f in load("ne_50m_populated_places_simple", folder)["features"]:
        p = f["properties"]; x, y = f["geometry"]["coordinates"][:2]
        if WEST < x < EAST and SOUTH < y < NORTH and p["pop_max"] > 700000: cities.append([round(x, 2), round(y, 2), round(p["pop_max"] / 1e6, 1), p["name"]])
    return {"land": land, "borders": borders, "cities": sorted(cities, key=lambda c: -c[2])}


def pictures():
    import winreg
    from PIL import Image
    steam = winreg.QueryValueEx(winreg.OpenKey(winreg.HKEY_CURRENT_USER, r"Software\Valve\Steam"), "SteamPath")[0]
    apps = {re.search(r"appmanifest_(\d+)", f).group(1) for d in [steam] + re.findall(r'"path"\s+"([^"]+)"', open(os.path.join(steam, "steamapps", "libraryfolders.vdf"), encoding="utf-8").read())
            for f in glob.glob(os.path.join(d.replace("\\\\", "\\"), "steamapps", "appmanifest_*.acf"))}
    out = []
    for key, name in GAMES:
        riot = key.endswith(".live")
        if riot: found = [os.path.join(os.environ["ProgramData"], "Riot Games", "Metadata", key, key + ".ico")]
        else: found = sorted(glob.glob(os.path.join(steam, "appcache", "librarycache", key, "**", "*header*.jpg"), recursive=True), key=os.path.getsize, reverse=True)
        art = None
        if found and os.path.exists(found[0]):
            im = Image.open(found[0]); buf = io.BytesIO()
            if riot: im = im.convert("RGBA"); im.thumbnail((144, 144)); im.save(buf, "WEBP", quality=88)
            else: im = im.convert("RGB"); im.thumbnail((300, 140)); im.save(buf, "WEBP", quality=72)
            art = "data:image/webp;base64," + base64.b64encode(buf.getvalue()).decode()
        out.append({"name": name, "art": art, "icon": riot, "installed": riot or key in apps})
    return out


if __name__ == "__main__":
    store = os.path.join(HERE, "skippr.json")
    if "data" in sys.argv:
        data = {"map": maps(sys.argv[2] if len(sys.argv) > 2 else ""), "games": pictures()}
        json.dump(data, open(store, "w", encoding="utf-8"), separators=(",", ":"))
        print(len(data["map"]["land"]), "coasts,", len(data["map"]["borders"]), "borders,", len(data["map"]["cities"]), "cities,", sum(1 for g in data["games"] if g["art"]), "of", len(data["games"]), "pictures,", [g["name"] for g in data["games"] if g["installed"]])
    page = open(os.path.join(HERE, "skippr.src.html"), encoding="utf-8").read()
    open(os.path.join(HERE, "skippr.html"), "w", encoding="utf-8", newline="\n").write(page.replace("@DATA@", open(store, encoding="utf-8").read()))

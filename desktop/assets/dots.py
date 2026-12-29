"""Makes dots.txt, the two maps on the dashboard, from Natural Earth's public-domain land outlines. The first line is
Europe and North Africa, the second one the world. Only needed again if the map changes. Run: python desktop/assets/dots.py"""
import json, pathlib, urllib.request
SRC = "https://raw.githubusercontent.com/nvkelso/natural-earth-vector/master/geojson/ne_110m_land.geojson"
W, H = 620, 360
rings = []
for f in json.load(urllib.request.urlopen(SRC, timeout=30))["features"]:
    g = f["geometry"]
    for poly in (g["coordinates"] if g["type"] == "MultiPolygon" else [g["coordinates"]]): rings += poly
def land(x, y):
    inside = False
    for r in rings:
        for (x1, y1, *_), (x2, y2, *_) in zip(r, r[1:]):
            if (y1 > y) != (y2 > y) and x < (x2 - x1) * (y - y1) / (y2 - y1) + x1: inside = not inside
    return inside
def view(lon0, lon1, lat0, lat1, step):
    out = []; y = step / 2; row = 0
    while y < H:
        x = step / 2 + (step / 2 if row % 2 else 0)
        while x < W:
            if land(lon0 + (lon1 - lon0) * x / W, lat1 - (lat1 - lat0) * y / H): out.append("M%g %gh0" % (round(x, 1), round(y, 1)))
            x += step
        y += step * .87; row += 1
    return "".join(out)
# Europe and North Africa; a degree of latitude is drawn 1.35 times as tall as one of longitude, as it is near 42 degrees north
views = [view(-26, 36, 28.5, 55.2, 8), view(-170, 180, -57, 78, 6.5)]
pathlib.Path(__file__).with_name("dots.txt").write_text("\n".join(views) + "\n", newline="\n"); print([len(v) for v in views])

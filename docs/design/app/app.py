"""The new look of the whole app, made from the logo: its two flat colours, its slant, its cut corners and its lettering. Puts the letters and the
movement into app.src.html and writes app.html, a page to click through. usage: python app.py"""
import json, os, re
from letters import GAP, LEAN, SHAPES, outline       # finds ../logos too
import lag
HERE = os.path.dirname(os.path.abspath(__file__))
CLOCK = [(0, .05, 1), (.40, .45, 0), (.76, .49, 0), (.83, .432, 0), (1.13, .45, 0), (1.18, .45, 2.5), (1.24, .60, 1)]     # as in ../logos/startup.py
words = ["129", "89", "GAMES", "ROUTES", "TEST", "SETTINGS", "TURN", "ON", "OFF"]
data = {"words": {w: outline(w) for w in words}, "gap": GAP, "lean": LEAN, "clock": CLOCK, "opens": 1.44, "load": lag.LOAD_CLOCK, "round": lag.ROUND, "length": lag.LOAD_LENGTH,
        "shapes": {c: [SHAPES[c][0], "".join("M" + "L".join("%g %g" % p for p in part) + "Z" for part in SHAPES[c][1])] for c in "SKIPR"}}
page = open(os.path.join(HERE, "app.src.html"), encoding="utf-8").read()
open(os.path.join(HERE, "app.html"), "w", encoding="utf-8", newline="\n").write(page.replace("/*DATA*/", json.dumps(data)))

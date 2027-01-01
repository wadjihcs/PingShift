"""The name alone, in the lettering that the user picked. Run it the way draw.py is run."""
import sys
from draw import NIGHT, TEAL, place, save
DARK, LIGHT = "#090B10", "#E8ECF5"      # the app's own background and text

# Each letter is 100 high and one clean shape: its outline first, then its hole.
SHAPES = {"S": (76, [[(19, 0), (57, 0), (76, 19), (76, 31), (51, 31), (51, 29), (47, 25), (29, 25), (25, 29), (25, 33.5), (29, 37.5), (57, 37.5), (76, 56.5), (76, 81), (57, 100),
                      (19, 100), (0, 81), (0, 69), (25, 69), (25, 71), (29, 75), (47, 75), (51, 71), (51, 66.5), (47, 62.5), (19, 62.5), (0, 43.5), (0, 19)]]),
          "K": (80, [[(0, 0), (25, 0), (25, 38), (49, 0), (78, 0), (48, 47), (80, 100), (50, 100), (31, 67), (25, 76), (25, 100), (0, 100)]]),
          "I": (25, [[(0, 0), (25, 0), (25, 100), (0, 100)]]),
          "P": (76, [[(0, 0), (57, 0), (76, 19), (76, 53.5), (57, 72.5), (25, 72.5), (25, 100), (0, 100)], [(25, 25), (47, 25), (51, 29), (51, 43.5), (47, 47.5), (25, 47.5)]]),
          "R": (79, [[(0, 0), (57, 0), (76, 19), (76, 52), (60, 67), (79, 100), (50, 100), (35, 70.5), (25, 70.5), (25, 100), (0, 100)], [(25, 25), (47, 25), (51, 29), (51, 41.5), (47, 45.5), (25, 45.5)]])}
GAP, LEAN = 11, .2

def keep(points, side):
    """The part of a shape where side(x, y) is above 0."""
    out = []
    for (x0, y0), (x1, y1) in zip(points, points[1:] + points[:1]):
        a, b = side(x0, y0), side(x1, y1)
        if a > 0: out.append((x0, y0))
        if (a > 0) != (b > 0): out.append((x0 + (x1 - x0) * a / (a - b), y0 + (y1 - y0) * a / (a - b)))
    return out
def name(word, color, cut=False):
    """The word as shapes. "color" gives each letter's colour. With "cut", a slit runs through it and the upper half is one step ahead."""
    out, at = [], 0
    for i, c in enumerate(word):
        width, shape = SHAPES[c]
        shape = [[(at + x - LEAN * y, y) for x, y in part] for part in shape]
        halves = [shape]
        if cut:
            def line(x): return 51 - .03 * x
            upper = [[(x + 10, y) for x, y in keep(part, lambda x, y: line(x) - 2.5 - y)] for part in shape]
            halves = [upper, [keep(part, lambda x, y: y - line(x) - 2.5) for part in shape]]
        d = "".join("M" + "L".join("%.2f %.2f" % p for p in part) + "Z" for half in halves for part in half if part)
        out.append({"d": d, "fill": color(i)})
        at += width + GAP
    return out
def one(color): return lambda i: color
def two(first, rest): return lambda i: first if i < 4 else rest

def logo(key, dark, teal, cut=False):
    return {key: ((150, 150), TEAL, place(name("S", one(NIGHT), cut), 46 - 4 * cut, 23, 1.04)),
            key + "-name": ((530, 130), DARK, place(name("SKIPPR", dark, cut), 41, 15)), key + "-teal": ((530, 130), TEAL, place(name("SKIPPR", teal, cut), 41, 15))}
LOGOS = {**logo("word", one(LIGHT), one(NIGHT)), **logo("word-cut", one(LIGHT), one(NIGHT), True), **logo("word-two", two(LIGHT, TEAL), two(NIGHT, "#FFFFFF"))}
TEXT = {"word": ("1  Plain", "Only the letters."), "word-cut": ("2  Cut", "A slit, and the top half is one step ahead."), "word-two": ("3  SKIP + PR", "The word skip stands out.")}
if __name__ == "__main__": save(LOGOS, sys.argv[1])

"""Draws the Skippr logos: an SVG file for each one, and the same shapes as XAML for render.ps1. All shapes are written by hand."""
import math, os, sys
HERE = os.path.dirname(os.path.abspath(__file__))
def fill(d, color): return {"d": d, "fill": color}
def line(d, color, width): return {"d": d, "stroke": color, "w": width}
def poly(points): return "M" + "L".join("%.2f %.2f " % p for p in points) + "Z"
def circle(x, y, r): return f"M{x-r} {y}A{r} {r} 0 1 1 {x+r} {y}A{r} {r} 0 1 1 {x-r} {y}Z"
def place(shapes, x, y, scale=1, turn=0, lean=0):
    """Moves shapes to x, y, after making them larger, turning them (degrees) and leaning them to the right."""
    c, n = math.cos(math.radians(turn)) * scale, math.sin(math.radians(turn)) * scale
    a = (c, n, -n - lean * c, c - lean * n, x, y)
    def both(b): return (a[0]*b[0]+a[2]*b[1], a[1]*b[0]+a[3]*b[1], a[0]*b[2]+a[2]*b[3], a[1]*b[2]+a[3]*b[3], a[0]*b[4]+a[2]*b[5]+a[4], a[1]*b[4]+a[3]*b[5]+a[5])
    return [dict(s, m=both(s.get("m", (1, 0, 0, 1, 0, 0)))) for s in shapes]

# Small letters: 80 high, standing on y = 150. The p has a flat shoulder, so that something can land on it.
def small(letter, ink, dot=None):
    stem = fill("M0 70H20V150H0Z", ink)
    return {"s": ([line("M51 93C47 82 37 79 26 79C12 79 3 85 3 94C3 104 12 107 26 109.500C41 112 52 115 52 126C52 136 42 141 27 141C13 141 4 137 0 126", ink, 20)], 62),
            "k": ([fill("M0 34H20V98L41 70H66L42 101L69 150H44L28 120L20 130V150H0Z", ink)], 69),
            "i": ([stem] + ([fill(circle(10, 46, 13), dot)] if dot else []), 20),
            "p": ([fill("M0 70H20V190H0Z", ink), fill("M19 70H41V90H19Z", ink), fill(circle(41, 110, 40) + circle(41, 110, 20), ink)], 81),
            "r": ([stem, line("M10 112C10 90 22 80 44 80", ink, 20)], 44)}[letter]
def write(word, letters, gap):
    out, x = [], 0
    for c in word:
        shapes, width = letters(c)
        out += place(shapes, x, 0)
        x += width + gap
    return out

# Capitals with cut corners, 100 high, like the ones on a sports shirt.
def capital(letter, ink):
    def strokes(d): return line(d, ink, 25)
    return {"S": ([strokes("M63 33V25L50 12.500H25L12.500 25V38L25 50H50L63 62V75L50 87.500H25L12.500 75V67")], 76),
            "K": ([fill("M0 0H25V38L49 0H78L48 47L80 100H50L31 67L25 76V100H0Z", ink)], 80), "I": ([fill("M0 0H25V100H0Z", ink)], 25),
            "P": ([strokes("M12.500 100V12.500H50L63 25V47L50 60H12.500")], 76),
            "R": ([strokes("M12.500 100V12.500H50L63 25V45L50 58H12.500"), fill("M30 60H57L79 100H50Z", ink)], 79)}[letter]

# 1. Rope: the S is a skipping rope with its two handles.
INK, RED, YELLOW = "#17140F", "#DE1029", "#FFCC00"
def rope(ink=INK, grip=RED):
    handle = [fill("M-4 -7.200L21 -8.600C26 -8.800 29 -5 29 0C29 5 26 8.800 21 8.600L-4 7.200Z", grip), fill("M4 -7.700L7.500 -7.900V7.900L4 7.700Z", ink)]
    return [line("M63 19.500C45 11 23 17 23 34C23 55 77 45 77 66C77 83 55 89 37 80.500", ink, 13.300)] + place(handle, 63, 19.5, 1, 27) + place(handle, 37, 80.5, 1, 207)
def rope_name(): return place(rope(), 2, 14, 1.5) + place(write("kippr", lambda c: small(c, INK, RED), 15), 158, 0)

# 2. Mudskipper: a fish that leaves the water and takes the land when its own way is blocked.
TEAL, NIGHT, CORAL, PAPER = "#12B5A5", "#0E1F26", "#FF4A3D", "#FFFFFF"
def mudskipper(body=NIGHT, fin=CORAL, gap=TEAL):
    return place([
        fill("M77 46C76 33 73 20 68 9C65 16 62 19 58 20C57 15 54 11 50 8C50 17 48 22 45 25C42 22 39 20 35 19C37 27 36 33 33 38C30 37 27 37 24 38C30 46 33 54 35 64C48 54 62 48 77 46Z", fin),
        fill("M115 63C115 54 110 48 103 45C105 35 98 27 89 28C81 29 77 36 78 43C63 45 51 52 41 60C34 66 27 65 21 57C18 53 14 50 8 49C11 54 12 58 11 63C10 69 7 73 3 76C12 79 19 80 26 82C37 85 50 86 62 84.500"
             "C61 90 55 94 44 97C49 99 51 101 52 106C56 103 60 104 64 109C67 104 72 103 78 105C80 97 84 90 89 85C104 84 115 76 115 63Z", body),
        fill("M84.600 34.400L99.500 38.500A8 8 0 1 1 84.600 34.400Z", PAPER), fill("M92.070 36.450L98.400 38.190A4.300 4.300 0 1 1 92.070 36.450Z", body),
        line("M113.500 65C105 70 94 71.500 83 66", gap, 3.4),
        fill(circle(69, 57, 3.6), gap), fill(circle(57, 63, 3.1), gap), fill(circle(68, 70, 2.8), gap), fill(circle(46, 70, 2.5), gap)], 0, 16, 1, -9)
def mudskipper_head():
    """Only the head and a part of the fin, which is all that an icon has room for."""
    return place([s for i, s in enumerate(mudskipper()) if i < 5], -80, -18, 1.64)
def mudskipper_name(): return place(mudskipper(), 4, 0, 1.55) + place(write("SKIPPR", lambda c: capital(c, NIGHT), 11), 236, 52, 1, 0, .2)

# 3. Signal flags: the code that ships spell words with. These six say S K I P P R.
BLUE, GOLD, WHITE, BLACK, SIGNAL = "#0A3FA8", "#FFD21F", "#FFFFFF", "#111318", "#D9142F"
def wave(x, y, size): return x, y + size * 0.075 * math.sin(x / size * 1.9 + 0.6)
def cloth(x0, y0, x1, y1, size):
    top = [wave(x0 + (x1 - x0) * i / 12, y0, size) for i in range(13)]
    return poly(top + [wave(x1 - (x1 - x0) * i / 12, y1, size) for i in range(13)])
def disc(x, y, r, size): return poly([wave(x + r * math.cos(a / 24 * math.pi), y + r * math.sin(a / 24 * math.pi), size) for a in range(48)])
def flag(letter, x, y, s):
    def box(a, b, c, d): return cloth(x + a * s, y + b * s, x + c * s, y + d * s, s)
    base = {"S": WHITE, "K": BLUE, "I": GOLD, "P": BLUE, "R": SIGNAL}[letter]
    sign = {"S": [fill(box(.3, .3, .7, .7), BLUE)], "K": [fill(box(0, 0, .52, 1), GOLD), fill(box(.5, 0, 1, 1), BLUE)], "I": [fill(disc(x + s / 2, y + s / 2, s * .23, s), BLACK)],
            "P": [fill(box(.3, .3, .7, .7), WHITE)], "R": [fill(box(.4, 0, .6, 1), GOLD), fill(box(0, .4, 1, .6), GOLD)]}[letter]
    return [fill(box(0, 0, 1, 1), base)] + sign
def flags():
    """Four of them, because six turn to mud in a taskbar."""
    return sum((flag(c, 9 + i % 2 * 105, 5 + i // 2 * 105, 100) for i, c in enumerate("SKPR")), [])
def flags_name():
    """The six flags in a row, with the letter that each one stands for."""
    out = []
    for i, c in enumerate("SKIPPR"):
        shapes, width = capital(c, WHITE)
        out += flag(c, 10 + i * 101, 12, 96) + place(shapes, 58 + i * 101 - width * .11, 132, .22)
    return out

# 4. Hop: the dot of the i has skipped over both p's, and is now the arm of the r.
DEEP, ICE, CHERRY = "#0B1B2B", "#BFE4F6", "#F5243C"
def hop(ink=DEEP, dot=CHERRY): return [fill("M26 29H50V86H26Z", ink), fill(circle(73, 42, 17), dot)]
def hop_name(ink=DEEP, dot=CHERRY):
    def letter(c): return ([fill("M0 70H20V150H0Z", ink), fill(circle(41, 83, 15.5), dot)], 56) if c == "r" else small(c, ink)
    return place(write("skippr", letter, 15), 18, 0)

# The size of each picture, the colour that it stands on, and its shapes.
LOGOS = {"rope": ((100, 100), YELLOW, rope()), "rope-name": ((560, 204), YELLOW, rope_name()),
         "mudskipper": ((124, 124), TEAL, mudskipper_head()), "mudskipper-name": ((750, 196), TEAL, mudskipper_name()),
         "flags": ((223, 223), BLACK, flags()), "flags-name": ((620, 166), BLACK, flags_name()),
         "hop": ((92, 92), ICE, place(hop(), -12, -11)), "hop-name": ((470, 224), ICE, hop_name())}
# What the page says about each one.
TEXT = {"rope": ("1  Rope", "The S is a skipping rope."), "mudskipper": ("2  Mudskipper", "A real fish. When the water is blocked, it takes the land."),
        "flags": ("3  Signal flags", "How ships spell a word. These six say S K I P P R."), "hop": ("4  Hop", "The dot of the i skips over both p's and lands on the r.")}

def svg(size, shapes):
    out = [f'<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 {size[0]} {size[1]}">']
    for s in shapes:
        move = ' transform="matrix(%s)"' % " ".join("%.4g" % v for v in s["m"]) if "m" in s else ""
        if "fill" in s: out.append(f'  <path{move} fill="{s["fill"]}" fill-rule="evenodd" d="{s["d"]}"/>')
        else: out.append(f'  <path{move} fill="none" stroke="{s["stroke"]}" stroke-width="{s["w"]}" d="{s["d"]}"/>')
    return "\n".join(out) + "\n</svg>\n"
def xaml(size, shapes):
    out = [f'<Canvas xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation" Width="{size[0]}" Height="{size[1]}">']
    for s in shapes:
        paint = f'Data="F0 {s["d"]}" Fill="{s["fill"]}"' if "fill" in s else f'Data="{s["d"]}" Stroke="{s["stroke"]}" StrokeThickness="{s["w"]}"'
        move = ' RenderTransform="%s"' % ",".join("%.5f" % v for v in s["m"]) if "m" in s else ""
        out.append(f"<Path {paint}{move}/>")
    return "\n".join(out) + "\n</Canvas>\n"
def save(logos, work):
    """Writes the SVG files next to this script, and the XAML files into the folder "work"."""
    os.makedirs(work, exist_ok=True)
    for name, (size, _, shapes) in logos.items():
        open(os.path.join(HERE, name + ".svg"), "w", newline="\n").write(svg(size, shapes))
        open(os.path.join(work, name + ".xaml"), "w").write(xaml(size, shapes))
if __name__ == "__main__": save(LOGOS, sys.argv[1])

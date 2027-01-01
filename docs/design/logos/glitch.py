"""
The moving logo: the name lags, then it is fixed. Writes glitch.gif, and one picture with all steps if a file name is given.
Red is the lag and green-blue is the fix, as in the rest of the logo. The steps are written by hand, because real lag isn't even either:
it freezes, jumps ahead and falls back.
"""
import os, sys
from PIL import Image, ImageChops, ImageDraw
from draw import CORAL, HERE, TEAL
from word import DARK, GAP, LEAN, LIGHT, SHAPES
W, H, LEFT, TOP, SIZE, FINE = 900, 300, 112, 78, 1.45, 3        # FINE: drawn this much larger, then made smaller, for smooth edges

# How long (ms), how far each letter is off (None: it hasn't arrived), the strips (share of the height, how far off), and the trail's length.
LAG = [(80, [0] * 6, [(.34, -18), (.12, 26), (.54, 4)], 8),
       (50, [0, 0, 0, 10, 18, 28], [(.2, 8), (.25, -30), (.1, 30), (.45, -6)], 14),
       (190, [0, 0, -6, 12, 26, None], [(.5, 0), (.08, 24), (.42, 0)], 5),
       (50, [0] * 6, [(.15, 48), (.3, -14), (.2, 24), (.35, -34)], 18),
       (70, [0, None, 9, 0, 30, 0], [(.6, -8), (.4, 12)], 8),
       (240, [0, 0, 0, -10, None, 18], [(.28, 0), (.14, 34), (.58, 0)], 4),
       (50, [22] * 6, [(.1, -42), (.35, 14), (.15, -22), (.4, 30)], 16),
       (60, [-18] * 6, [(.45, 10), (.1, -38), (.45, 0)], 10),
       (150, [0] * 6, [(.7, 0), (.1, 22), (.2, -10)], 5)]
SNAP = [(30, .45), (30, -.2), (30, .08)]                          # the last step again, closer and closer to its place
FIXED = [(140, 1), (40, .7), (40, .4), (40, .15), (2200, 0)]      # how green-blue the finished name still is

def letters(offsets):
    """The name in white on black."""
    mask, at = Image.new("L", (W * FINE, H * FINE)), 0
    for c, off in zip("SKIPPR", offsets):
        width, parts = SHAPES[c]
        if off is not None:
            one = Image.new("L", mask.size)
            for i, part in enumerate(parts):
                ImageDraw.Draw(one).polygon([((LEFT + (at + off + x + LEAN * (100 - y)) * SIZE) * FINE, (TOP + y * SIZE) * FINE) for x, y in part], 0 if i else 255)
            mask = ImageChops.lighter(mask, one)
        at += width + GAP
    return mask
def torn(mask, strips, more=0):
    """Moves each strip of the name sideways."""
    out, y = Image.new("L", mask.size), 0
    for share, off in strips:
        top, end = round((TOP + y * 100 * SIZE) * FINE), round((TOP + (y + share) * 100 * SIZE) * FINE)
        out.paste(mask.crop((0, top, mask.width, end)), (round((off + more) * SIZE * FINE), top))
        y += share
    return out
def mix(a, b, share):
    a, b = [[int(c[i:i + 2], 16) for i in (1, 3, 5)] for c in (a, b)]
    return tuple(round(x + (y - x) * share) for x, y in zip(a, b))
def picture(offsets, strips, trail=0, color=LIGHT):
    page, mask = Image.new("RGB", (W * FINE, H * FINE), DARK), letters(offsets)
    if trail:
        page.paste(mix(DARK, CORAL, .45), mask=torn(mask, strips, -2 * trail))
        page.paste(mix(DARK, CORAL, 1), mask=torn(mask, strips, -trail))
    page.paste(color, mask=torn(mask, strips))
    return page.resize((W, H), Image.LANCZOS)

still = [(1, 0)]
frames = [(picture([0] * 6, still), 700)] + [(picture(o, s, t), ms) for ms, o, s, t in LAG]
_, offsets, strips, trail = LAG[-1]
frames += [(picture(offsets, [(share, off * k) for share, off in strips], 0, mix(LIGHT, TEAL, 1 - abs(k))), ms) for ms, k in SNAP]
frames += [(picture([0] * 6, still, 0, mix(LIGHT, TEAL, k)), ms) for ms, k in FIXED]
colors = Image.new("RGB", (W, H * len(frames)))
for i, (p, _) in enumerate(frames): colors.paste(p, (0, H * i))
palette = colors.quantize(96, dither=Image.Dither.NONE)
flat = [p.quantize(palette=palette, dither=Image.Dither.NONE) for p, _ in frames]
flat[0].save(os.path.join(HERE, "glitch.gif"), save_all=True, append_images=flat[1:], duration=[ms for _, ms in frames], loop=0, disposal=1)
if len(sys.argv) > 1:
    sheet = Image.new("RGB", (3 * 460, (len(frames) + 2) // 3 * 160), "#555555")
    for i, (p, _) in enumerate(frames): sheet.paste(p.resize((450, 150), Image.LANCZOS), (5 + i % 3 * 460, 5 + i // 3 * 160))
    sheet.save(sys.argv[1])

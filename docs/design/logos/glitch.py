"""
The moving logo and the loading animation: lag, and then it is fixed. Writes glitch.gif, loading.gif and loading-s.gif, and pictures with
all their steps into a folder if one is given. Red is the lag and green-blue is the fix, as in the rest of the logo. The steps are
written by hand, because real lag isn't even either: it freezes, jumps ahead and falls back.
"""
import os, sys
from PIL import Image, ImageChops, ImageDraw
from draw import CORAL, HERE, TEAL
from word import DARK, GAP, LEAN, LIGHT, SHAPES
FINE, EMPTY = 3, "#2B3654"        # drawn this much larger, then made smaller, for smooth edges; the colour of what hasn't loaded yet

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

# Loading: how long, how much has arrived (it also falls back), the strips, and the trail's length.
WHOLE = [(1, 0)]
LOAD = [(90, .1, WHOLE, 0), (50, .2, [(.3, 10), (.2, -8), (.5, 3)], 6), (230, .24, WHOLE, 0), (50, .52, [(.2, -12), (.3, 16), (.1, -20), (.4, 6)], 10),
        (60, .55, [(.55, 0), (.1, 14), (.35, 0)], 4), (300, .55, WHOLE, 0), (50, .4, [(.4, -14), (.15, 10), (.45, -4)], 8), (160, .42, WHOLE, 0),
        (50, .74, [(.25, 18), (.1, -16), (.65, 5)], 12), (70, .82, [(.7, 0), (.1, 12), (.2, 0)], 4), (210, .82, WHOLE, 0), (50, .97, [(.5, 8), (.12, -14), (.38, 2)], 8), (120, 1, WHOLE, 0)]
AGAIN = [(50, 1, [(.3, 16), (.15, -20), (.55, 8)], 10), (50, .3, [(.45, -18), (.1, 12), (.45, -8)], 8), (70, 0, WHOLE, 0)]

class Stage:
    """A dark page with the name, or a part of it."""
    def __init__(self, word, width, height, left, top, size):
        self.word, self.page, self.left, self.top, self.size = word, (width, height), left, top, size
        self.still = [0] * len(word)
        self.length = sum(SHAPES[c][0] + GAP for c in word) - GAP

    def at(self, x, y):
        """A place in the word, as one on the page."""
        return (self.left + (x + LEAN * (100 - y)) * self.size) * FINE, (self.top + y * self.size) * FINE
    def blank(self, mode="L", color=0): return Image.new(mode, [n * FINE for n in self.page], color)

    def letters(self, offsets):
        """The word in white on black."""
        mask, start = self.blank(), 0
        for c, off in zip(self.word, offsets):
            width, parts = SHAPES[c]
            if off is not None:
                one = self.blank()
                for i, part in enumerate(parts): ImageDraw.Draw(one).polygon([self.at(start + off + x, y) for x, y in part], 0 if i else 255)
                mask = ImageChops.lighter(mask, one)
            start += width + GAP
        return mask

    def torn(self, mask, strips, more=0):
        """Moves each strip of the word sideways."""
        out, y = self.blank(), 0
        for share, off in strips:
            top, end = self.at(0, y * 100)[1], self.at(0, (y + share) * 100)[1]
            out.paste(mask.crop((0, round(top), mask.width, round(end))), (round((off + more) * self.size * FINE), round(top)))
            y += share
        return out

    def picture(self, mask, strips, trail=0, color=LIGHT, under=None):
        page = self.blank("RGB", DARK)
        if under: page.paste(EMPTY, mask=under)
        if trail:
            page.paste(mix(DARK, CORAL, .45), mask=self.torn(mask, strips, -2 * trail))
            page.paste(mix(DARK, CORAL, 1), mask=self.torn(mask, strips, -trail))
        page.paste(color, mask=self.torn(mask, strips))
        return page.resize(self.page, Image.LANCZOS)

    def fixed(self, strips):
        """Snaps into place from these strips, and is done."""
        name = self.letters(self.still)
        return ([(self.picture(name, [(share, off * k) for share, off in strips], 0, mix(LIGHT, TEAL, 1 - abs(k))), ms) for ms, k in SNAP]
                + [(self.picture(name, WHOLE, 0, mix(LIGHT, TEAL, k)), ms) for ms, k in FIXED])
    def glitch(self):
        steps = [(self.picture(self.letters(offsets), strips, trail), ms) for ms, offsets, strips, trail in LAG]
        return [(self.picture(self.letters(self.still), WHOLE), 700)] + steps + self.fixed(LAG[-1][2])
    def loading(self):
        name = self.letters(self.still)
        def step(ms, share, strips, trail):
            arrived, front = self.blank(), share * (self.length + 4) - 2
            ImageDraw.Draw(arrived).polygon([(0, 0), self.at(front, -50), self.at(front, 150), (0, arrived.height)], 255)
            return self.picture(ImageChops.multiply(name, arrived), strips, trail, under=name), ms
        once = [step(*s) for s in LOAD]
        return once + [step(*s) for s in AGAIN] + once + self.fixed([(.4, 14), (.15, -22), (.45, 8)])

def mix(a, b, share):
    a, b = [[int(c[i:i + 2], 16) for i in (1, 3, 5)] for c in (a, b)]
    return tuple(round(x + (y - x) * share) for x, y in zip(a, b))
def save(name, frames):
    w, h = frames[0][0].size
    colors = Image.new("RGB", (w, h * len(frames)))
    for i, (p, _) in enumerate(frames): colors.paste(p, (0, h * i))
    palette = colors.quantize(96, dither=Image.Dither.NONE)
    flat = [p.quantize(palette=palette, dither=Image.Dither.NONE) for p, _ in frames]
    flat[0].save(os.path.join(HERE, name + ".gif"), save_all=True, append_images=flat[1:], duration=[ms for _, ms in frames], loop=0, disposal=1)
    if len(sys.argv) > 1:
        across = max(3, 1400 // (w // 2 + 10))
        sheet = Image.new("RGB", (across * (w // 2 + 10), (len(frames) + across - 1) // across * (h // 2 + 10)), "#555555")
        for i, (p, _) in enumerate(frames): sheet.paste(p.resize((w // 2, h // 2), Image.LANCZOS), (5 + i % across * (w // 2 + 10), 5 + i // across * (h // 2 + 10)))
        sheet.save(os.path.join(sys.argv[1], name + ".png"))

if __name__ == "__main__":
    name = Stage("SKIPPR", 900, 300, 112, 78, 1.45)
    save("glitch", name.glitch())
    save("loading", name.loading())
    save("loading-s", Stage("S", 240, 240, 51, 48, 1.44).loading())

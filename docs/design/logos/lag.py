"""
The moving logo and the loading animation. There is no effect in them: the letters fall and skip along their own slant, and only their
clock lags. It stops, jumps, falls back, and then everything that was late happens at once. Writes logo.gif, loading.gif and loading-s.gif, and
pictures of the steps into a folder if one is given. Names after the folder make only those.
"""
import ctypes, math, os, sys
from PIL import Image, ImageChops, ImageDraw
from draw import HERE, NIGHT, TEAL
from word import DARK, GAP, LEAN, LIGHT, SHAPES
FRAME, FINE = .02, 2              # seconds per picture; drawn this much larger, then made smaller, for smooth edges
HEIGHT, FALL, NEXT = 268, .4, .02    # a letter falls from this far up (a letter is 100 high), for this long, and the next one starts a little later

# The clock: from when on (s), what it shows then, and how fast it runs. 0 is frozen.
LOGO_CLOCK = [(0, 0, 1), (.44, .45, 0), (.86, .49, 0), (.94, .432, 0), (1.32, .45, 0), (1.38, .45, 2.5), (1.44, .58, 1)]
LOAD_CLOCK = [(0, 0, 1), (1.36, 1.36, 0), (1.72, 1.44, 0), (1.80, 1.33, 0), (2.06, 1.33, 3.2), (2.25, 1.94, 1)]
LOAD_LENGTH, ROUND = 2.24, .97        # the loop is two rounds of skipping, and the second one lags

def clock(steps, t):
    """What the clock shows at t, and how fast it runs."""
    start, shown, speed = [s for s in steps if s[0] <= t + 1e-9][-1]
    return shown + (t - start) * speed, speed
def landing(since, strength=1):
    """The small bounce after a letter hits the ground: how high it is, and how much it is pressed."""
    if since < 0: return 0, 1
    if since < .07: return 0, 1 - .13 * strength * math.sin(since / .07 * math.pi)
    u = (since - .07) / .15
    return (7 * strength * 4 * u * (1 - u), 1) if u < 1 else (0, 1)
def falling(i, t):
    """Letter i falls into place: how high it is, and how much it is pressed."""
    since = t - .05 - NEXT * i
    if since < 0: return None
    return (HEIGHT * (1 - (since / FALL) ** 2), 1) if since < FALL else landing(since - FALL, 1.3)
def skipping(i, t):
    """Letter i skips, just after the one before it."""
    since = (t - .1 * i) % ROUND
    if since < .09: return 0, 1 - .12 * math.sin(since / .09 * math.pi)
    u = (since - .09) / .38
    return (58 * 4 * u * (1 - u), 1) if u < 1 else landing(since - .47, .6)

class Stage:
    def __init__(self, word, width, height, left, ground, size, paper, ink):
        self.word, self.page, self.left, self.ground, self.size = word, (width, height), left, ground, size
        self.palette = [round(a + (b - a) * k / 63) for k in range(64) for a, b in zip(rgb(paper), rgb(ink))]
    def moment(self, move, t, frozen=False):
        """All letters at one moment, white on black. While the clock is frozen, each keeps its own shape."""
        mask, start = Image.new("L", [n * FINE for n in self.page]), 0
        for i, c in enumerate(self.word):
            width, parts = SHAPES[c]
            state = move(i, t)
            if state:
                high, pressed = state[0], 1 if frozen else state[1]
                wide, one = 1 + (1 - pressed) * .7, Image.new("L", mask.size)
                for k, part in enumerate(parts):
                    ImageDraw.Draw(one).polygon([((self.left + (start + width / 2 + (x - width / 2) * wide + LEAN * ((100 - y) * pressed + high)) * self.size) * FINE,
                                                  (self.ground - ((100 - y) * pressed + high) * self.size) * FINE) for x, y in part], 0 if k else 255)
                mask = ImageChops.lighter(mask, one)
            start += width + GAP
        return mask
    def picture(self, move, steps, t):
        shown, speed = clock(steps, t)
        mixed, moments = self.moment(move, shown, speed == 0), 0 if speed == 0 else 4 if speed == 1 else 12     # what moves is blurred, as in a camera
        for k in range(1, moments): mixed = Image.blend(mixed, self.moment(move, max(0, shown - speed * FRAME * .6 * k / moments)), 1 / (k + 1))
        flat = Image.frombytes("P", self.page, mixed.resize(self.page, Image.BOX).point(lambda v: v >> 2).tobytes())
        flat.putpalette(self.palette)
        return flat
def rgb(color): return [int(color[i:i + 2], 16) for i in (1, 3, 5)]

def play(stage, move, steps, seconds): return [stage.picture(move, steps, n * FRAME) for n in range(round(seconds / FRAME))]
def save(name, frames, hold):
    """Equal pictures in a row become one that stays longer."""
    shown, times = [], []
    for f in frames:
        if shown and f.tobytes() == shown[-1].tobytes(): times[-1] += round(FRAME * 1000)
        else: shown.append(f); times.append(round(FRAME * 1000))
    times[-1] += hold
    shown[0].save(os.path.join(HERE, name + ".gif"), save_all=True, append_images=shown[1:], duration=times, loop=0, optimize=False, disposal=1)
    print(name, len(shown), "pictures,", sum(times) / 1000, "s")
    if len(sys.argv) > 1:
        picked = frames[::3]; w, h = frames[0].size; w, h = w * 220 // max(w, 220), h * 220 // max(w, 220)
        sheet = Image.new("RGB", (6 * (w + 6), (len(picked) + 5) // 6 * (h + 6)), "#FFFFFF")
        for i, p in enumerate(picked): sheet.paste(p.convert("RGB").resize((w, h), Image.LANCZOS), (3 + i % 6 * (w + 6), 3 + i // 6 * (h + 6)))
        sheet.save(os.path.join(sys.argv[1], name + ".png"))

if __name__ == "__main__":
    if os.name == "nt": ctypes.windll.kernel32.SetPriorityClass(ctypes.c_void_p(-1), 0x40)         # a game that runs comes first
    wanted = sys.argv[2:] or ["logo", "loading", "loading-s"]
    if "logo" in wanted: save("logo", play(Stage("SKIPPR", 900, 512, 158, 316, 1.2, TEAL, NIGHT), falling, LOGO_CLOCK, 2.0), 1700)
    if "loading" in wanted: save("loading", play(Stage("SKIPPR", 900, 360, 98, 260, 1.45, DARK, LIGHT), skipping, LOAD_CLOCK, LOAD_LENGTH), 0)
    if "loading-s" in wanted: save("loading-s", play(Stage("S", 240, 240, 52, 190, 1.3, DARK, LIGHT), skipping, LOAD_CLOCK, LOAD_LENGTH), 0)

"""Puts the pictures that render.ps1 made on one page: every logo with its name, and its icon in the sizes that Windows uses."""
import os, sys
from PIL import Image, ImageDraw, ImageFont
from draw import HERE, LOGOS
WORK, W, H, BAR = sys.argv[1], 900, 430, 150
TEXT = {"rope": ("1  Rope", "The S is a skipping rope."), "mudskipper": ("2  Mudskipper", "A real fish. When the water is blocked, it takes the land."),
        "flags": ("3  Signal flags", "How ships spell a word. These six say S K I P P R."), "hop": ("4  Hop", "The dot of the i skips over both p's and lands on the r.")}
def font(name, size): return ImageFont.truetype("C:/Windows/Fonts/" + name, size)
def picture(name, width):
    (w, h), paper, _ = LOGOS[name]
    drawn = Image.open(f"{WORK}/{name}.png").convert("RGBA").resize((width, round(width * h / w)), Image.LANCZOS)
    out = Image.new("RGBA", drawn.size, paper); out.alpha_composite(drawn)
    return out.convert("RGB")
def icon(name, size):
    mask = Image.new("L", (size * 8, size * 8)); ImageDraw.Draw(mask).rounded_rectangle((0, 0, size * 8 - 1, size * 8 - 1), size * 8 * .18, 255)
    return picture(name, size), mask.resize((size, size), Image.LANCZOS)
page = Image.new("RGB", (2 * W + 60, 2 * (H + BAR) + 60), "#FFFFFF"); pen = ImageDraw.Draw(page)
for i, (name, (title, idea)) in enumerate(TEXT.items()):
    x, y = 20 + i % 2 * (W + 20), 20 + i // 2 * (H + BAR + 20)
    pen.rectangle((x, y, x + W - 1, y + H - 1), LOGOS[name][1]); pen.rectangle((x, y + H, x + W - 1, y + H + BAR - 1), "#202020")
    big = picture(name + "-name", {"rope": 720, "mudskipper": 810, "flags": 800, "hop": 660}[name])
    page.paste(big, (x + (W - big.width) // 2, y + (H - big.height) // 2 + (18 if name == "hop" else 0)))
    pen.text((x + 30, y + H + 34), title, "#FFFFFF", font("seguisb.ttf", 32)); pen.text((x + 30, y + H + 84), idea, "#C4C4C4", font("segoeui.ttf", 21))
    at = x + W - 30
    for size in (72, 40, 24, 16):
        drawn, mask = icon(name, size); at -= size; page.paste(drawn, (at, y + H + (BAR - size) // 2), mask); at -= 18
page.save(os.path.join(HERE, "logos.png"), optimize=True)

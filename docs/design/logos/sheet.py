"""
Puts the pictures that render.ps1 made on one page: every logo with its name, and its icon in the sizes that Windows uses.
sheet.py <folder of the pictures> <draw or word> <name of the page>
"""
import importlib, os, sys
from PIL import Image, ImageDraw, ImageFont
from draw import HERE
WORK, W, H, BAR = sys.argv[1], 900, 430, 150
LOGOS, TEXT = importlib.import_module(sys.argv[2]).LOGOS, importlib.import_module(sys.argv[2]).TEXT
def font(name, size): return ImageFont.truetype("C:/Windows/Fonts/" + name, size)
def picture(name, width):
    (w, h), paper, _ = LOGOS[name]
    drawn = Image.open(f"{WORK}/{name}.png").convert("RGBA").resize((width, round(width * h / w)), Image.LANCZOS)
    out = Image.new("RGBA", drawn.size, paper); out.alpha_composite(drawn)
    return out.convert("RGB")
def icon(name, size):
    mask = Image.new("L", (size * 8, size * 8)); ImageDraw.Draw(mask).rounded_rectangle((0, 0, size * 8 - 1, size * 8 - 1), size * 8 * .18, 255)
    return picture(name, size), mask.resize((size, size), Image.LANCZOS)
across = 2 if len(TEXT) % 2 == 0 else 1
page = Image.new("RGB", (across * (W + 20) + 20, len(TEXT) // across * (H + BAR + 20) + 20), "#FFFFFF"); pen = ImageDraw.Draw(page)
for i, (name, (title, idea)) in enumerate(TEXT.items()):
    x, y = 20 + i % across * (W + 20), 20 + i // across * (H + BAR + 20)
    pen.rectangle((x, y, x + W - 1, y + H - 1), LOGOS[name][1]); pen.rectangle((x, y + H, x + W - 1, y + H + BAR - 1), "#202020")
    both = [n for n in (name + "-name", name + "-teal") if n in LOGOS]         # some are shown on two colours
    for j, n in enumerate(both):
        (w, h), paper, _ = LOGOS[n]
        part = H // len(both)
        big = picture(n, min(810, round(part * .74 * w / h)))
        pen.rectangle((x, y + j * part, x + W - 1, y + (j + 1) * part - 1), paper)
        page.paste(big, (x + (W - big.width) // 2, y + j * part + (part - big.height) // 2))
    pen.text((x + 30, y + H + 34), title, "#FFFFFF", font("seguisb.ttf", 32)); pen.text((x + 30, y + H + 84), idea, "#C4C4C4", font("segoeui.ttf", 21))
    at = x + W - 30
    for size in (72, 40, 24, 16):
        drawn, mask = icon(name, size); at -= size; page.paste(drawn, (at, y + H + (BAR - size) // 2), mask); at -= 18
page.save(os.path.join(HERE, sys.argv[3] + ".png"), optimize=True)

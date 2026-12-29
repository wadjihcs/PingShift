"""grade.py <raw> <width> <picture>: glow, contrast and colour, like a photo of the city."""
import sys, numpy as np
from PIL import Image, ImageFilter
w = int(sys.argv[2]); h = w * 680 // 1050; a = np.fromfile(sys.argv[1], np.float32).reshape(h, w, 3)
def blur(x, r):
    out = np.empty_like(x); k = max(1, int(r)); t = np.arange(-3 * k, 3 * k + 1); g = np.exp(-t * t / (2 * k * k)); g /= g.sum()
    for c in range(3):
        m = np.pad(x[..., c], ((0, 0), (3 * k, 3 * k)), "edge"); f = np.fft.irfft(np.fft.rfft(m, 2 * m.shape[1]) * np.fft.rfft(g, 2 * m.shape[1]), 2 * m.shape[1])[:, 6 * k:6 * k + w]
        m = np.pad(f, ((3 * k, 3 * k), (0, 0)), "edge").T; out[..., c] = np.fft.irfft(np.fft.rfft(m, 2 * m.shape[1]) * np.fft.rfft(g, 2 * m.shape[1]), 2 * m.shape[1])[:, 6 * k:6 * k + h].T
    return out
b = np.maximum(a - .55, 0); s = w / 1050
a = a + .30 * blur(b, 3 * s) + .22 * blur(b, 10 * s) + .16 * blur(b, 34 * s)
a = 1 - np.exp(-a * 1.35); a = np.clip(a, 0, 1) ** (1 / 2.2)
a = np.clip((a - .035) / .965, 0, 1); a = a * a * (3 - 2 * a) * .35 + a * .65
y, x = np.mgrid[0:h, 0:w]; v = 1 - .42 * np.clip(np.hypot((x / w - .54) * 1.15, y / h - .5) * 1.35 - .28, 0, 1) ** 1.4; a = a * v[..., None]
a += np.random.default_rng(1).normal(0, .004, a.shape[:2])[..., None]
im = Image.fromarray((np.clip(a, 0, 1) * 255 + .5).astype(np.uint8)); im.save(sys.argv[3], **({"quality": 86, "method": 6} if sys.argv[3].endswith("webp") else {"quality": 90}))

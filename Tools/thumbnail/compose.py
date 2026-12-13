import sys
import numpy as np
from PIL import Image, ImageDraw, ImageFont, ImageFilter, ImageChops
FONT = "/home/claude/thumb/CounterFont.ttf"

def bloom(img, thr=0.78, radius=18, k=0.55):
    a = np.asarray(img.convert("RGB"), dtype=np.float32) / 255.0
    lum = a.max(-1)
    bright = np.clip((lum - thr) / (1 - thr), 0, 1)[..., None] * a
    b = Image.fromarray((bright * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(radius))
    out = np.clip(a + np.asarray(b, dtype=np.float32) / 255.0 * k, 0, 1)
    return Image.fromarray((out * 255).astype(np.uint8))

def grade(img, sat=1.12, contrast=1.06):
    a = np.asarray(img, dtype=np.float32) / 255.0
    g = a.mean(-1, keepdims=True)
    a = g + (a - g) * sat
    a = 0.5 + (a - 0.5) * contrast
    return Image.fromarray((np.clip(a, 0, 1) * 255).astype(np.uint8))

def text_mask(text, size, stroke=0):
    f = ImageFont.truetype(FONT, size)
    l, t, r, b = f.getbbox(text, stroke_width=stroke)
    m = Image.new("L", (r - l + 4, b - t + 4), 0)
    ImageDraw.Draw(m).text((2 - l, 2 - t), text, font=f, fill=255, stroke_width=stroke, stroke_fill=255)
    return m

def vgrad(w, h, stops):
    ys = np.linspace(0, 1, h)[:, None]
    out = np.zeros((h, w, 3), np.float32)
    for i in range(len(stops) - 1):
        p0, c0 = stops[i]; p1, c1 = stops[i + 1]
        m = (ys >= p0) & (ys <= p1)
        t = np.clip((ys - p0) / max(p1 - p0, 1e-6), 0, 1)
        col = np.array(c0)[None, None] * (1 - t[..., None]) + np.array(c1)[None, None] * t[..., None]
        out = np.where(m[..., None], np.broadcast_to(col, (h, w, 3)), out)
    return Image.fromarray((out * 255).astype(np.uint8))

def paste_layer(base, mask, color_img, x, y):
    layer = Image.new("RGBA", base.size, (0, 0, 0, 0))
    ci = color_img if isinstance(color_img, Image.Image) else Image.new("RGB", mask.size, color_img)
    rgba = ci.convert("RGBA"); rgba.putalpha(mask)
    layer.paste(rgba, (x, y), rgba)
    return Image.alpha_composite(base, layer)

def word(base, text, size, cx, top, fill, outline, depth, depth_col, glow=None, highlight=True):
    """stilizirani natpis: sjaj, 3D dubina, debeo obrub, punjenje (boja ili gradijent), odsjaj gore"""
    st = max(6, size // 11)
    inner = text_mask(text, size, 0)
    outer = text_mask(text, size, st)
    ox = int(cx - outer.width / 2); oy = int(top)
    ix = ox + (outer.width - inner.width) // 2; iy = oy + (outer.height - inner.height) // 2
    if glow:
        g = outer.filter(ImageFilter.GaussianBlur(size // 6))
        base = paste_layer(base, g.point(lambda v: int(v * 0.75)), glow, ox, oy)
    # sjena
    sh = outer.filter(ImageFilter.GaussianBlur(size // 18))
    base = paste_layer(base, sh.point(lambda v: int(v * 0.55)), (0, 0, 0), ox + size // 30, oy + size // 10)
    # 3D dubina
    for d in range(depth, 0, -1):
        base = paste_layer(base, outer, depth_col, ox, oy + d)
    base = paste_layer(base, outer, outline, ox, oy)
    fill_img = fill if isinstance(fill, tuple) else fill(inner.width, inner.height)
    base = paste_layer(base, inner, fill_img, ix, iy)
    if highlight:
        # tanki svijetli rub na gornjoj strani slova
        sh_m = ImageChops.subtract(inner, inner.transform(inner.size, Image.AFFINE, (1, 0, 0, 0, 1, -max(2, size // 40))))
        base = paste_layer(base, sh_m.point(lambda v: int(v * 0.8)), (255, 255, 255), ix, iy)
    return base, oy + outer.height

GREEN = lambda w, h: vgrad(w, h, [(0, (0.86, 1.0, 0.62)), (0.45, (0.38, 1.0, 0.36)), (1.0, (0.03, 0.62, 0.2))])

def logo(base, cx, top, s):
    base, y = word(base, "WASH THE", int(150 * s), cx, top, (255, 255, 255), (12, 22, 40), int(10 * s), (8, 14, 28))
    base, y = word(base, "PARKING LOT", int(235 * s), cx, y - int(6 * s), GREEN, (4, 40, 14), int(16 * s), (2, 26, 9), glow=(60, 255, 90))
    return base

mode, src, out = sys.argv[1], sys.argv[2], sys.argv[3]
img = grade(bloom(Image.open(src).convert("RGB")))
base = img.convert("RGBA")
if mode == "discord":
    # malo tamnije nebo gore, da tekst iskoci
    w, h = base.size
    vig = vgrad(w, h, [(0, (0, 0, 0)), (0.45, (0, 0, 0)), (1, (0, 0, 0))])
    shade = Image.fromarray((np.clip(1 - np.linspace(0, 1, h)[:, None] / 0.42, 0, 1) * 70).astype(np.uint8).repeat(w, 1))
    base = paste_layer(base, shade, (0, 8, 30), 0, 0)
    base = logo(base, w // 2, 28, 1.0)
else:
    w, h = base.size
    shade = Image.fromarray((np.clip((np.linspace(0, 1, w)[None, :] - 0.45) / 0.55, 0, 1) * 95).astype(np.uint8).repeat(h, 0))
    base = paste_layer(base, shade, (0, 8, 30), 0, 0)
    base = logo(base, int(w * 0.745), 95, 0.7)
base.convert("RGB").save(out, quality=95)
print("ok", out)

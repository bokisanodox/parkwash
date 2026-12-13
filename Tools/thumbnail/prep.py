# teksture parkinga za thumbnail: albedo + roughness. parking 80 x 60 m, 25 px/m. y gore = sjever (prodavnica)
import numpy as np
from PIL import Image
PX = 25; W, H = 80 * PX, 60 * PX
rng = np.random.default_rng(4)

def noise(scale_px, seed):
    r = np.random.default_rng(seed)
    w, h = max(2, W // scale_px + 2), max(2, H // scale_px + 2)
    small = Image.fromarray((r.random((h, w)) * 255).astype(np.uint8))
    return np.asarray(small.resize((W + scale_px, H + scale_px), Image.BICUBIC), dtype=np.float32)[:H, :W] / 255.0

def fbm(base, seed):
    return noise(base, seed) * 0.55 + noise(base // 2, seed + 1) * 0.27 + noise(max(2, base // 5), seed + 2) * 0.18

ys, xs = np.mgrid[0:H, 0:W]
wx = xs / PX - 40.0                 # svijet x
wy = 30.0 - ys / PX                 # svijet y (sjever gore)

# ---------- asfalt ----------
g = 0.30 + 0.07 * fbm(60, 1) + (rng.random((H, W)) - 0.5) * 0.06
alb = np.stack([g, g, g * 1.03], -1)

# linije: redovi mjesta 3 x 5 m kao u igri (redovi od juga: 6-16, 23-33, 40-50; x od 4 do 76)
py = wy + 30.0; px_ = wx + 40.0
inrow = ((py > 6) & (py < 16)) | ((py > 23) & (py < 33)) | ((py > 40) & (py < 50))
inx = (px_ > 3.93) & (px_ < 76.07)
sep = (np.abs(((px_ - 4) / 3.0 + 0.5) % 1.0 - 0.5) * 3.0) < 0.07
mid = (np.abs(py - 11) < 0.07) | (np.abs(py - 28) < 0.07) | (np.abs(py - 45) < 0.07)
white = inx & ((inrow & sep) | mid)
alb[white] = [0.85, 0.85, 0.82]
lane = np.minimum(np.minimum(np.abs(py - 3), np.abs(py - 19.5)), np.minimum(np.abs(py - 36.5), np.abs(py - 53.5)))
yel = (lane < 0.08) & ((px_ / 2.0) % 1.0 < 0.5)
alb[yel] = [0.9, 0.68, 0.1]
side = py > 57      # plocnik
alb[side] = np.stack([0.62 + 0.05 * fbm(30, 9)] * 3, -1)[side]

# ---------- blato ----------
n = fbm(110, 20) * 0.65 + fbm(26, 30) * 0.35
thr = 0.40 - 0.12 * np.clip(-wy / 25.0, 0, 1)
mud = np.clip((n - thr) / 0.08, 0, 1)
mud[side] = 0

# ocisceno: pruga koja vijuga od kamere do mjesta gdje mlaz udara + nekoliko vec opranih mrlja
clean = np.zeros((H, W), np.float32)
wet = np.zeros((H, W), np.float32)
def stroke(pts, r, wetv):
    global clean, wet
    for (ax, ay), (bx, by) in zip(pts[:-1], pts[1:]):
        for t in np.linspace(0, 1, 40):
            cx, cy = ax + (bx - ax) * t, ay + (by - ay) * t
            d = np.sqrt((wx - cx) ** 2 + (wy - cy) ** 2)
            edge = r + (noise(8, 50)[...] - 0.5) * 0.25 if False else r
            m = d < edge
            clean[m] = 1
            wet[m] = np.maximum(wet[m], wetv)
# glavna mokra pruga (S)
path = [(6.5, -13.5), (5.0, -11.5), (2.0, -10.2), (0.0, -8.5), (1.0, -6.6), (2.6, -5.4)]
stroke(path, 1.05, 1.0)
# starije, suhe ocisene staze
stroke([(-8, -12), (-4, -8), (-7, -3), (-3, 2)], 1.2, 0.0)
stroke([(9, -2), (13, 3), (10, 8)], 1.3, 0.0)
mud = mud * (1 - clean)
# nazubljen rub blata
mud = np.clip(mud * (0.85 + 0.3 * fbm(6, 60)), 0, 1)
mud = (mud > 0.5).astype(np.float32) * np.clip(mud * 1.4, 0, 1)

mudcol = np.stack([0.50, 0.33, 0.15]) * 1.0
dark = np.stack([0.24, 0.15, 0.07])
v = fbm(40, 70)[..., None]
mc = mudcol * (1 - v) + dark * v
mc *= (0.8 + 0.4 * fbm(8, 80))[..., None]
alb = alb * (1 - mud[..., None]) + mc * mud[..., None]
# mokro: tamnije
alb *= (1 - 0.35 * wet)[..., None]

rough = 0.75 - 0.15 * mud
rough = rough * (1 - wet) + 0.06 * wet
# lokvice u mokroj pruzi
pud = (fbm(12, 90) > 0.62) & (wet > 0.5)
rough[pud] = 0.02

Image.fromarray((np.clip(alb, 0, 1) ** (1 / 1.0) * 255).astype(np.uint8)).save("lot_albedo.png")
Image.fromarray((np.clip(rough, 0, 1) * 255).astype(np.uint8)).save("lot_rough.png")
Image.fromarray((np.clip(mud, 0, 1) * 255).astype(np.uint8)).save("lot_mud.png")
print("ok", W, H)

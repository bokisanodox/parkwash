"""Parking Wash modeli: vozila, prodavnica i okolina, perac u ruci.
Unity koordinate (x desno, y gore, z naprijed), metri, tlo y = 0, prednja strana vozila +z.
Boja karoserije auta je utor "A" (igra je bira), ostalo su prave boje."""
from kit import *
import math, random
from math import sin, cos, pi, tau
M = {}
def model(name, **fin):
    def d(f):
        def run(): m = Model(name); f(m); return finish(m, **fin)
        M[name] = run; return f
    return d

TYRE, RIM, HUB = rgb(38, 40, 50), rgb(206, 212, 224), rgb(150, 158, 174)
GLASS, GLASS2 = rgb(52, 86, 132), rgb(70, 112, 160)
HEAD, TAIL, AMBER = rgb(255, 244, 205), rgb(232, 36, 40), rgb(255, 160, 30)
CHROME, PLATE, BUMP, GRILL = rgb(226, 232, 242), rgb(246, 240, 222), rgb(58, 62, 76), rgb(30, 32, 42)
NEON = rgb(110, 255, 90)

# ---------------- vozila ----------------
def wheel(m, x, y, z, r, w, rim=RIM):
    s = 1 if x > 0 else -1
    m.cyl((x - w / 2, y, z), (x + w / 2, y, z), r, r, TYRE, seg=30, bev=r * .34, gloss=.2)
    m.cyl((x + s * (w / 2 - .03), y, z), (x + s * (w / 2 + .025), y, z), r * .6, r * .56, rim, seg=26, bev=.025, gloss=.85)
    m.cyl((x + s * (w / 2 + .02), y, z), (x + s * (w / 2 + .055), y, z), r * .2, r * .16, HUB, seg=14, bev=.012, gloss=.9)
    for k in range(5):
        a = k / 5 * tau; m.ball((x + s * (w / 2 + .03), y + cos(a) * r * .38, z + sin(a) * r * .38), .028, HUB, seg=8, rings=6, gloss=.9)

def lights(m, W, yf, zf, yb, zb, h=.16):
    for s in (-1, 1):
        m.ball((s * W * .33, yf, zf), (.2, h, .08), HEAD, seg=16, rings=10, glow=.6, gloss=.9)
        m.ball((s * W * .36, yb, zb), (.2, h * .8, .07), TAIL, seg=14, rings=8, glow=.35, gloss=.9)

def car(m, L=4.3, W=1.9, low=.32, bodyH=.62, cabL=2.3, cabH=.55, cabZ=-.25, cabTop=.82, wr=.38, kind='sedan'):
    y0 = low; y1 = low + bodyH
    # karoserija: debela, zaobljena
    m.box((0, (y0 + y1) / 2, 0), (W, bodyH, L), "A", b=.24, seg=4, gloss=.75)
    # kabina od stakla + krov u boji auta
    cw = W * cabTop
    m.box((0, y1 + cabH / 2 - .02, cabZ), (cw, cabH, cabL), GLASS, b=.2, seg=3, gloss=.95)
    m.box((0, y1 + cabH - .02, cabZ), (cw + .04, .12, cabL - .25), "A", b=.06, seg=2, gloss=.75)
    for z in (cabZ + cabL / 2 - .18, cabZ - cabL / 2 + .18, cabZ):        # stupovi izmedju stakala
        m.box((0, y1 + cabH / 2, z), (cw + .03, cabH - .06, .1 if z != cabZ else .08), "A", b=.03, gloss=.75)
    # branici, maska, tablice
    for s in (-1, 1):
        m.box((0, y0 + .12, s * (L / 2 + .02)), (W * .96, .22, .2), BUMP, b=.09, seg=2, gloss=.35)
        m.box((0, y0 + .14, s * (L / 2 + .12)), (.52, .14, .03), PLATE, b=.015, gloss=.3)
    m.box((0, y0 + bodyH * .55, L / 2 + .01), (W * .42, bodyH * .32, .08), GRILL, b=.04, gloss=.5)
    lights(m, W, y0 + bodyH * .62, L / 2 - .02, y0 + bodyH * .66, -L / 2 + .02)
    # retrovizori
    for s in (-1, 1): m.ball((s * (cw / 2 + .1), y1 + .12, cabZ + cabL / 2 - .3), (.11, .08, .06), "A", seg=12, rings=8, gloss=.75)
    # tamne udubine iza kotaca
    zw = L / 2 - .82
    for z in (zw, -zw):
        for s in (-1, 1):
            m.cyl((s * (W / 2 - .02), wr, z), (s * (W / 2 + .01), wr, z), wr + .08, wr + .08, GRILL, seg=24, bev=.01, gloss=.1)
            wheel(m, s * (W / 2 - .1), wr, z, wr, .32)
    # lajsna, linije vrata i kvake
    for s in (-1, 1):
        m.box((s * (W / 2 + .005), y0 + bodyH * .42, 0), (.03, .06, L * .62), CHROME, b=.01, gloss=.9)
        for z in (cabZ + cabL / 2 - .1, cabZ - .02, cabZ - cabL / 2 + .15):
            m.box((s * (W / 2 + .004), y0 + bodyH * .55, z), (.02, bodyH * .78, .025), GRILL, b=0, gloss=.3)
        for z in (cabZ + .25, cabZ - cabL / 2 + .45):
            m.box((s * (W / 2 + .02), y0 + bodyH * .72, z), (.04, .05, .2), CHROME, b=.015, gloss=.9)

@model('car_sedan', ground=0)
def _(m): car(m)
@model('car_hatch', ground=0)
def _(m): car(m, L=3.9, cabL=2.15, cabZ=-.55, cabH=.6)
@model('car_suv', ground=0)
def _(m):
    car(m, L=4.5, W=2.0, low=.4, bodyH=.78, cabL=2.75, cabH=.66, cabZ=-.45, wr=.44)
    for s in (-1, 1): m.box((s * .7, .4 + .78 + .66 + .04, -.45), (.06, .06, 2.3), CHROME, b=.02, gloss=.9)
@model('car_van', ground=0)
def _(m):
    L, W = 4.6, 2.0
    m.box((0, .36 + .7, -.3), (W, 1.4, L - .6), "A", b=.3, seg=4, gloss=.75)          # visoka kutija
    m.box((0, .36 + .38, L / 2 - .5), (W, .76, 1.2), "A", b=.28, seg=4, gloss=.75)      # nos
    with m.push((0, 1.32, L / 2 - .78), (-32, 0, 0)): m.box((0, 0, 0), (W * .86, .7, .1), GLASS, b=.04, gloss=.95)
    for s in (-1, 1):
        m.box((s * (W / 2 + .005), 1.3, .9), (.03, .5, .9), GLASS, b=.02, gloss=.95)
        m.box((s * (W / 2 + .005), 1.3, -.35), (.03, .5, 1.3), GLASS2, b=.02, gloss=.95)
        m.box((0, .48, s * (L / 2 + .02)), (W * .96, .22, .2), BUMP, b=.09, seg=2, gloss=.35)
    m.box((0, .5, -L / 2 - .1), (.52, .14, .03), PLATE, b=.015)
    lights(m, W, .78, L / 2 + .08, 1.0, -L / 2 + .03)
    for z in (L / 2 - .85, -L / 2 + .8):
        for s in (-1, 1): wheel(m, s * (W / 2 - .1), .4, z, .4, .32)
@model('car_pickup', ground=0)
def _(m):
    L, W, y0 = 4.8, 2.0, .42
    m.box((0, y0 + .36, 0), (W, .72, L), "A", b=.24, seg=4, gloss=.75)
    m.box((0, y0 + .72 + .3, .55), (W * .86, .62, 1.6), GLASS, b=.2, seg=3, gloss=.95)
    m.box((0, y0 + .72 + .6, .55), (W * .86, .12, 1.45), "A", b=.06, gloss=.75)
    for s in (-1, 1):
        m.box((s * (W / 2 - .05), y0 + .72 + .18, -1.3), (.1, .36, 2.1), "A", b=.05, gloss=.75)    # sanduk
        m.box((0, y0 + .12, s * (L / 2 + .02)), (W * .96, .22, .2), BUMP, b=.09, seg=2, gloss=.35)
    m.box((0, y0 + .72 + .18, -L / 2 + .06), (W - .1, .36, .1), "A", b=.05, gloss=.75)
    m.box((0, y0 + .735, -1.15), (W - .2, .06, 2.3), GRILL, b=.01, gloss=.2)
    lights(m, W, y0 + .48, L / 2 - .02, y0 + .52, -L / 2 + .02)
    for z in (L / 2 - .85, -L / 2 + .85):
        for s in (-1, 1): wheel(m, s * (W / 2 - .1), .44, z, .44, .34)
@model('car_taxi', ground=0)
def _(m):
    car(m)
    m.box((0, .32 + .62 + .55 + .14, -.25), (.62, .2, .3), rgb(255, 214, 40), b=.05, glow=.55, gloss=.5)
    for s in (-1, 1): m.box((0, .32 + .62 * .5, 0), (1.93, .1, 3.0), GRILL, b=.02) if False else None

# smetlarski kamion: 8.5 m, zelen, kabina naprijed
@model('garbage_truck', ground=0)
def _(m):
    G, G2, WH = rgb(46, 160, 78), rgb(30, 118, 58), rgb(240, 244, 248)
    m.box((0, .75, 0), (2.3, .5, 8.1), BUMP, b=.12, gloss=.3)                              # sasija
    m.box((0, 1.75, 2.9), (2.4, 2.0, 2.0), WH, b=.38, seg=4, gloss=.6)                       # kabina
    m.box((0, 2.15, 3.89), (1.8, .8, .06), GLASS, b=.03, gloss=.95)
    for s in (-1, 1): m.box((s * 1.2, 2.15, 2.95), (.06, .62, 1.0), GLASS, b=.03, gloss=.95)
    m.box((0, 1.1, 3.95), (2.3, .4, .24), BUMP, b=.1, gloss=.35); m.box((0, 1.55, 3.92), (1.2, .4, .08), GRILL, b=.04)
    for s in (-1, 1): m.ball((s * .82, 1.5, 3.93), (.18, .14, .07), HEAD, seg=14, rings=8, glow=.6, gloss=.9)
    m.box((0, 2.2, -1.2), (2.5, 2.9, 5.2), G, b=.42, seg=4, gloss=.6)                          # kontejner
    for z in (-2.9, -1.9, -.9, .1, 1.0): m.box((0, 2.2, z), (2.56, 2.96, .14), G2, b=.06, gloss=.6)
    m.box((0, 1.9, -4.05), (2.4, 2.4, .7), G2, b=.3, seg=3, gloss=.6)                           # straznji usipnik
    for i in range(5):                                                                          # trake upozorenja
        x = -1.0 + i * .5; m.prism([(x, 1.0), (x + .25, 1.0), (x + .45, 1.3), (x + .2, 1.3)], .04, AMBER if i % 2 == 0 else GRILL, b=.005, c=(0, 0, -4.42))
    for s in (-1, 1): m.ball((s * .9, 2.9, -4.42), (.12, .12, .06), TAIL, seg=12, rings=8, glow=.4)
    m.lathe([(0, 0), (.22, 0), (.22, .14), (.16, .3), (0, .32)], AMBER, seg=16, a=(0, 2.73, 2.9), glow=.7, gloss=.8)   # rotirka
    for z in (2.9, -.6, -2.0):
        for s in (-1, 1): wheel(m, s * 1.05, .55, z, .55, .42)

# vatrogasni kamion: 8 m, crven, top (zaseban model) na krovu
@model('fire_truck', ground=0)
def _(m):
    R, R2, WH = rgb(214, 34, 36), rgb(170, 22, 28), rgb(246, 246, 240)
    m.box((0, .75, 0), (2.3, .5, 7.7), BUMP, b=.12, gloss=.3)
    m.box((0, 1.8, 2.7), (2.4, 2.1, 2.2), R, b=.4, seg=4, gloss=.7)
    m.box((0, 2.25, 3.79), (1.8, .8, .06), GLASS, b=.03, gloss=.95)
    for s in (-1, 1): m.box((s * 1.2, 2.25, 2.75), (.06, .62, 1.1), GLASS, b=.03, gloss=.95)
    m.box((0, 1.1, 3.82), (2.3, .4, .24), CHROME, b=.1, gloss=.9); m.box((0, 1.6, 3.82), (1.3, .5, .08), CHROME, b=.04, gloss=.9)
    for s in (-1, 1): m.ball((s * .85, 1.55, 3.83), (.18, .14, .07), HEAD, seg=14, rings=8, glow=.6, gloss=.9)
    m.box((0, 3.0, 2.7), (1.5, .16, .4), GRILL, b=.06, gloss=.5)                                 # nosac rotirki
    m.box((0, 1.85, -1.2), (2.5, 2.2, 5.0), R, b=.36, seg=4, gloss=.7)                           # nadogradnja
    for s in (-1, 1):
        m.box((s * 1.255, 1.35, -1.2), (.02, .22, 4.8), WH, b=.01, gloss=.5)                      # bijela traka
        for z in (-3.0, -1.8, -.6, .6):                                                           # rolo vrata
            m.box((s * 1.26, 2.0, z), (.03, 1.2, 1.0), R2, b=.03, gloss=.55)
            for k in range(4): m.box((s * 1.28, 1.55 + k * .3, z), (.02, .04, .95), WH, b=.005, gloss=.6)
    # ljestve na krovu
    for s in (-1, 1): m.box((s * .55, 3.08, -1.4), (.1, .1, 4.4), CHROME, b=.03, gloss=.9)
    for i in range(12): m.cyl((-.55, 3.08, -3.4 + i * .36), (.55, 3.08, -3.4 + i * .36), .03, .03, CHROME, seg=8, bev=.005, gloss=.9)
    m.box((0, 2.98, .9), (1.3, .2, 1.1), R2, b=.08, gloss=.6)                                     # postolje topa
    m.box((0, 1.1, -3.72), (2.3, .3, .2), CHROME, b=.08, gloss=.9)
    for s in (-1, 1): m.ball((s * .9, 2.6, -3.72), (.13, .13, .06), TAIL, seg=12, rings=8, glow=.4)
    for z in (2.7, -1.6, -2.9):
        for s in (-1, 1): wheel(m, s * 1.05, .55, z, .55, .42)
# top: ishodiste u osi okretanja (dno), cijev gleda +z, vrh mlaznice na (0, .62, 1.45)
@model('fire_turret')
def _(m):
    m.cyl((0, 0, 0), (0, .3, 0), .38, .34, rgb(70, 74, 88), seg=24, bev=.06, gloss=.7)
    m.ball((0, .45, 0), (.3, .26, .3), rgb(210, 214, 222), seg=20, rings=12, gloss=.85)
    m.cyl((0, .5, -.1), (0, .62, 1.2), .13, .1, rgb(210, 214, 222), seg=18, bev=.03, gloss=.9)
    m.cyl((0, .615, 1.15), (0, .62, 1.45), .14, .09, rgb(255, 196, 40), seg=18, bev=.03, gloss=.8)
# rotirka (bez boje: igra joj da crveni/plavi materijal koji trepce)
@model('fire_lamp', ao=False)
def _(m): m.lathe([(0, 0), (.2, 0), (.2, .06), (.17, .22), (.08, .3), (0, .31)], WHITE, seg=18, gloss=.9)

# helikopter: nos +z, rotori zasebni. glavni rotor na (0, 2.55, .6), repni na (.32, 1.95, -6.05) i vrti se oko x
HELI_BODY = rgb(255, 122, 18)
@model('heli_body', ground=-.02)
def _(m):
    O, O2, D = HELI_BODY, rgb(220, 110, 20), rgb(46, 52, 66)
    m.ball((0, 1.25, .8), (1.45, 1.25, 2.4), O, seg=34, rings=22, gloss=.75)                       # trup
    m.ball((0, 1.45, 1.9), (1.25, .95, 1.45), GLASS, seg=30, rings=18, gloss=.95)                 # kokpit
    m.ball((0, 1.05, 2.2), (1.15, .6, 1.25), O, seg=28, rings=16, gloss=.75)                      # brada ispod stakla
    m.tube([(0, 1.5, -1.1), (0, 1.75, -3.2), (0, 1.95, -5.8)], lambda t: .48 - .3 * t, O, seg=18, smooth=6, gloss=.75)   # rep
    m.prism([(-.0, 0), (.9, 0), (.4, 1.4), (-.1, 1.4)], .12, O2, b=.05, axis='x', c=(0, 1.9, -6.0))   # repna peraja (u ravnini yz)
    m.box((0, 1.98, -5.3), (1.8, .1, .55), O2, b=.05, gloss=.7)                                        # horizontalni stabilizator
    m.box((0, 2.45, .5), (1.3, .5, 2.2), O2, b=.22, seg=3, gloss=.7)                                  # motor
    m.cyl((0, 2.55, .6), (0, 2.8, .6), .18, .16, D, seg=16, bev=.04, gloss=.7)                        # osovina
    for s in (-1, 1):
        m.tube([(s * 1.05, .1, 2.2), (s * 1.05, .05, 1.4), (s * 1.05, .05, -1.1), (s * 1.05, .12, -1.6)], .08, D, seg=10, gloss=.7)   # skije
        for z in (1.4, -.6): m.cyl((s * 1.05, .08, z), (s * .65, .6, z), .055, .055, D, seg=8, bev=.01, gloss=.7)
        m.box((s * 1.43, 1.25, .1), (.04, .7, 1.1), GLASS, b=.03, gloss=.95)                       # prozori sa strane
        m.box((s * 1.47, .75, .6), (.03, .1, 3.0), rgb(250, 250, 245), b=.01, gloss=.6)            # traka
    m.ball((0, .35, 2.95), (.14, .1, .06), HEAD, seg=12, rings=8, glow=.6)
    m.ball((0, 2.0, -6.4), (.08, .08, .08), TAIL, seg=10, rings=6, glow=.6)
@model('heli_rotor', ao=False)
def _(m):
    D = rgb(46, 52, 66)
    m.cyl((0, -.05, 0), (0, .12, 0), .3, .26, D, seg=18, bev=.05, gloss=.7)
    for k in range(4):
        with m.push((0, .04, 0), (0, k * 90, 0)): m.box((0, 0, 2.95), (.42, .06, 5.4), D, b=.025, gloss=.5); m.box((0, .01, 5.55), (.43, .07, .3), rgb(255, 196, 40), b=.025)
@model('heli_tail', ao=False)
def _(m):
    D = rgb(46, 52, 66)
    m.cyl((-.06, 0, 0), (.08, 0, 0), .12, .12, D, seg=14, bev=.03, gloss=.7)
    for k in range(2):
        with m.push((0, 0, 0), (k * 90, 0, 0)): m.box((0, .62, 0), (.05, 1.2, .18), D, b=.02, gloss=.5); m.box((0, 1.17, 0), (.06, .14, .19), rgb(255, 196, 40), b=.02)

# ---------------- prodavnica i okolina ----------------
WALL, WALL2, TRIM, ROOF = rgb(50, 56, 70), rgb(70, 78, 96), rgb(34, 38, 48), rgb(92, 96, 108)
WARM = rgb(255, 226, 170)
def winrow(m, x0, x1, y, h, z, n):
    w = (x1 - x0) / n; cx = (x0 + x1) / 2
    m.box((cx, y, z + .12), (x1 - x0 + .5, h + .5, .2), TRIM, b=.08, gloss=.4)                 # okvir iza
    m.box((cx, y, z - .04), (x1 - x0, h, .1), WARM, b=0, glow=.6)                              # osvijetljena unutrasnjost
    rnd = random.Random(int(x0 * 7))
    prod = [rgb(230, 70, 60), rgb(255, 200, 50), rgb(70, 130, 230), rgb(250, 140, 40), rgb(80, 190, 90), rgb(240, 240, 235)]
    for row in range(2):                                                                         # police s robom iza stakla
        yy = y - h / 2 + .7 + row * 1.25
        m.box((cx, yy - .18, z - .1), (x1 - x0 - .2, .08, .04), rgb(200, 204, 214), b=0, glow=.3)
        xx = x0 + .25
        while xx < x1 - .4:
            bw = rnd.uniform(.25, .55); bh = rnd.uniform(.3, .75)
            m.box((xx + bw / 2, yy - .14 + bh / 2, z - .11), (bw - .05, bh, .04), rnd.choice(prod), b=0, glow=.35)
            xx += bw
    for i in range(n + 1): m.box((x0 + i * w, y, z - .19), (.2, h + .1, .16), TRIM, b=.05, gloss=.5)
    m.box((cx, y + h / 2 + .05, z - .19), (x1 - x0 + .2, .2, .16), TRIM, b=.05, gloss=.5)
    m.box((cx, y - h / 2 - .32, z - .5), (x1 - x0 + .6, .16, .8), ROOF, b=.06, gloss=.2)
@model('store', ground=0, maxedge=4, rays=24)
def _(m):
    W, D, H = 70, 30, 12
    m.box((0, H / 2, D / 2), (W, H, D), WALL, b=.6, seg=3, gloss=.25)
    for x in range(-33, 34, 6): m.box((x, H / 2, -.06), (.5, H - .4, .3), WALL2, b=.12, gloss=.3)        # pilastri
    m.box((0, H + .5, D / 2), (W + .6, 1.0, D + .6), TRIM, b=.3, seg=2, gloss=.3)                         # atika
    m.box((0, H + .05, -.25), (W, .16, .2), NEON, b=.05, glow=.9)                                          # neon rub
    m.box((0, .25, -.2), (W, .5, .4), ROOF, b=.12, gloss=.2)                                                # sokl
    for x in (-34.7, 34.7): m.box((x, H / 2, -.2), (.25, H - .6, .25), NEON, b=.08, glow=.9)                # neon uglovi
    # ulaz: staklena vrata, nadstresnica
    m.box((0, 2.9, -.1), (14, 5.4, .3), TRIM, b=.12)
    m.box((0, 2.75, -.25), (13, 5.0, .12), WARM, b=0, glow=.62)
    for x in (-4.6, -1.6, 1.6, 4.6): m.box((x, 2.75, -.35), (.22, 5.0, .2), CHROME, b=.05, gloss=.9)
    m.box((0, 2.6, -.36), (13, .12, .16), CHROME, b=.03, gloss=.9)
    m.box((0, 6.0, -2.4), (18, .5, 5.0), NEON, b=.18, seg=2, glow=.25, gloss=.6)                           # nadstresnica
    m.box((0, 5.72, -2.4), (17.6, .1, 4.6), rgb(240, 250, 236), b=.03, glow=.55)
    for x in (-8.4, 8.4): m.cyl((x, 0, -4.6), (x, 5.8, -4.6), .2, .2, TRIM, seg=14, bev=.04, gloss=.6)
    # izlozi lijevo i desno
    winrow(m, -32, -9, 3.2, 3.6, 0, 6); winrow(m, 9, 32, 3.2, 3.6, 0, 6)
    # veliki natpis TIKKIT (neon) na tamnoj ploci
    m.box((0, 9.0, -.3), (30, 4.4, .4), TRIM, b=.3, seg=2, gloss=.35)
    m.box((0, 9.0, -.5), (29.2, 3.8, .1), rgb(26, 30, 40), b=.05)
    m.text("TIKKIT", (-1.2, 9.05, -.66), 3.0, .3, NEON, glow=.95)
    m.ball((10.2, 8.0, -.62), (.48, .48, .18), NEON, seg=18, rings=10, glow=.95)                            # zelena tocka iz loga
    m.text("MARKET", (-21.5, 7.2, -.3), .9, .12, WHITE, glow=.8); m.text("OPEN 24/7", (21.5, 7.2, -.3), .9, .12, WHITE, glow=.8)
    # krov: klime, ventilacija
    rnd = random.Random(4)
    for i in range(7):
        x = -28 + i * 9.3 + rnd.uniform(-1, 1); z = 9 + rnd.uniform(-2, 8)
        m.box((x, H + 1.6, z), (3.2, 1.6, 2.4), rgb(196, 202, 214), b=.25, seg=2, gloss=.5)
        m.cyl((x, H + 2.42, z), (x, H + 2.5, z), .8, .8, TRIM, seg=20, bev=.02)
        for k in range(3): m.box((x - .9 + k * .9, H + 1.6, z - 1.22), (.5, 1.0, .06), TRIM, b=.02)
    m.cyl((26, H + 1, 20), (26, H + 6, 20), .08, .06, CHROME, seg=8, bev=.01)
    # utovarna rampa na istocnoj strani
    m.box((W / 2 + 1.5, .6, 20), (3, 1.2, 8), ROOF, b=.15, gloss=.2)
    for z in (17.5, 22.5): m.box((W / 2 + .05, 2.6, z), (.2, 4.0, 3.6), rgb(170, 176, 188), b=.08, gloss=.4)
    # zardinjere i klupe uz ulaz
    for x in (-12, 12):
        m.box((x, .45, -2.2), (2.4, .9, 1.2), WALL2, b=.2, seg=2, gloss=.3)
        for k in range(3): m.ball((x - .7 + k * .7, 1.05, -2.2), .5, rgb(70, 160, 70), seg=16, rings=10, lump=.15, seed=k + x, gloss=.15)
@model('cart', ground=0)
def _(m):
    C, G = rgb(214, 220, 232), rgb(60, 200, 80)
    # kosara: okvir od cijevi i resetke
    for y in (.5, .95):
        m.tube([(-.3, y, -.38), (.3, y, -.38), (.33, y, .5), (-.33, y, .5)], .022, C, seg=8, closed=True, smooth=1, gloss=.9)
    for i in range(7):
        x = -.3 + i * .1
        m.cyl((x, .5, -.38), (x * 1.08, .95, -.38), .012, .012, C, seg=6, bev=0, gloss=.9)
        m.cyl((x, .5, .5), (x * 1.1, .95, .5), .012, .012, C, seg=6, bev=0, gloss=.9)
    for j in range(9):
        z = -.38 + j * .11
        for s in (-1, 1): m.cyl((s * .3, .5, z), (s * .33, .95, z), .012, .012, C, seg=6, bev=0, gloss=.9)
    m.box((0, .5, .06), (.6, .03, .88), C, b=.01, gloss=.8)
    m.tube([(-.3, .95, -.38), (-.3, 1.08, -.5), (.3, 1.08, -.5), (.3, .95, -.38)], .025, C, seg=8, smooth=3, gloss=.9)
    m.cyl((-.28, 1.08, -.5), (.28, 1.08, -.5), .045, .045, G, seg=12, bev=.02, gloss=.5)                       # rucka
    for z in (-.38, .42):
        for s in (-1, 1):
            m.cyl((s * .26, .12, z), (s * .28, .5, z), .022, .022, C, seg=8, bev=0, gloss=.9)
            m.cyl((s * .29, .07, z), (s * .24, .07, z), .07, .07, TYRE, seg=14, bev=.02, gloss=.2)
@model('lamp', ground=0)
def _(m):
    P = rgb(78, 84, 98)
    m.cyl((0, 0, 0), (0, .5, 0), .4, .32, ROOF, seg=20, bev=.08, gloss=.3)
    m.cyl((0, .4, 0), (0, 8.1, 0), .14, .1, P, seg=16, bev=.03, gloss=.6)
    m.box((0, 8.05, 0), (3.3, .16, .2), P, b=.06, gloss=.6)
    for s in (-1, 1):
        m.box((s * 1.45, 7.92, 0), (1.0, .22, .55), P, b=.09, seg=2, gloss=.6)
        m.box((s * 1.45, 7.8, 0), (.86, .04, .44), rgb(255, 246, 214), b=.015, glow=.95)
@model('cone', ground=0)
def _(m):
    O = rgb(255, 110, 20)
    m.box((0, .03, 0), (.5, .06, .5), O, b=.025, gloss=.4)
    m.lathe([(.19, .06), (.16, .25), (.12, .45), (.08, .62), (.05, .7), (0, .71)], O, seg=20, gloss=.5, paint=lambda co, no: WHITE if .3 < co[1] < .42 or .52 < co[1] < .6 else O)

# ---------------- perac u ruci ----------------
# mlaznica gleda +z, vrh na (0, .04, 1.05); drska dolje
@model('washer_gun')
def _(m):
    Y, K, S = rgb(255, 196, 30), rgb(40, 42, 52), rgb(206, 212, 224)
    m.box((0, 0, 0), (.1, .14, .3), Y, b=.045, seg=3, gloss=.5)                                     # tijelo
    with m.push((0, -.1, -.08), (18, 0, 0)): m.box((0, -.04, 0), (.085, .2, .085), K, b=.035, seg=2, gloss=.3)   # drska
    m.tube([(0, -.04, .06), (0, -.1, .07), (0, -.12, .02)], .012, K, seg=8, smooth=4, gloss=.4)       # okidac
    m.tube([(0, -.02, .12), (0, -.17, .13), (0, -.2, -.02), (0, -.07, -.18)], .01, K, seg=6, smooth=4)   # stitnik okidaca
    m.cyl((0, .04, .14), (0, .04, .22), .03, .03, S, seg=14, bev=.01, gloss=.9)                     # spojka
    m.cyl((0, .04, .21), (0, .04, .95), .018, .018, S, seg=12, bev=.005, gloss=.95)                 # cijev
    m.cyl((0, .04, .55), (0, .04, .63), .022, .022, K, seg=12, bev=.008, gloss=.3)                  # drska na cijevi
    m.cyl((0, .04, .94), (0, .04, 1.05), .024, .016, rgb(232, 40, 40), seg=14, bev=.008, gloss=.7)  # mlaznica
    m.cyl((0, -.18, -.12), (0, -.24, -.2), .02, .02, K, seg=10, bev=.005)
    m.tube([(0, -.24, -.2), (0, -.42, -.32), (.05, -.7, -.38)], .022, K, seg=10, smooth=5, gloss=.35)   # crijevo

# ---------------- blatno cudoviste ----------------
# golem od blata i smeca: tijelo iz jedne "koze" (glatko stopljene kugle), cunj kao kapa, ljute oci, zubi.
# oci, obrve i ruke su zasebni modeli jer se micu
import numpy as _np
def _sdf_mesh(f, lo, hi, step):
    from skimage.measure import marching_cubes
    ax = [_np.arange(lo[i], hi[i] + step, step) for i in range(3)]
    X, Y, Z = _np.meshgrid(*ax, indexing='ij')
    v, t, _, _ = marching_cubes(f(X, Y, Z), 0.0, spacing=(step,) * 3)
    v += _np.array(lo); bm = bmesh.new(); vs = [bm.verts.new(p) for p in v.tolist()]
    for a, b, c in t.tolist():
        try: bm.faces.new((vs[a], vs[b], vs[c]))
        except ValueError: pass
    bmesh.ops.smooth_vert(bm, verts=bm.verts, factor=.5, use_axis_x=True, use_axis_y=True, use_axis_z=True)
    return bm
def _el(X, Y, Z, c, r):
    q = _np.sqrt(((X - c[0]) / r[0]) ** 2 + ((Y - c[1]) / r[1]) ** 2 + ((Z - c[2]) / r[2]) ** 2)
    return (q - 1) * min(r)
def _sm(a, b, k):
    h = _np.clip(.5 + .5 * (b - a) / k, 0, 1); return b * (1 - h) + a * h - k * h * (1 - h)
def _lump(X, Y, Z, a=.05): return a * (_np.sin(X * 3.1 + 1) * _np.sin(Y * 2.7 + 2) * _np.sin(Z * 3.3) + .5 * _np.sin(X * 7 + Y * 5) * _np.sin(Z * 6.5 + Y * 3))
MUD, MUDD, MUDL, MOSS = rgb(112, 76, 46), rgb(70, 46, 30), rgb(146, 104, 66), rgb(104, 142, 52)
def _mudpaint(co, no):
    n = math.sin(co[0] * 2.3 + 1.2) * math.sin(co[1] * 3.1) * math.sin(co[2] * 2.7 + .6)
    return MUD                # nijanse dodje poslije, po tocki (_shade), da prelazi budu meki

@model('mm_body', ground=0)
def _(m):
    def f(X, Y, Z):
        d = _el(X, Y, Z, (0, .1, 0), (2.25, .38, 2.0))                      # lokva
        for a in range(7):                                                  # jezicci blata po rubu
            t = a * .897 + .3; d = _sm(d, _el(X, Y, Z, (math.cos(t) * 2.0, .1, math.sin(t) * 1.8), (.55, .24, .5)), .3)
        d = _sm(d, _el(X, Y, Z, (0, 1.0, 0), (1.5, 1.25, 1.3)), .7)
        d = _sm(d, _el(X, Y, Z, (0, 2.45, .05), (1.22, 1.05, 1.08)), .35)
        for s in (-1, 1):
            d = _sm(d, _el(X, Y, Z, (s * 1.35, 1.75, 0), (.55, .5, .55)), .35)     # ramena
            d = _sm(d, _el(X, Y, Z, (s * .45, 3.02, .82), (.5, .2, .3)), .15)      # celo nad ocima
        d = _sm(d, _el(X, Y, Z, (0, 1.62, .98), (.8, .3, .42)), .25)              # donja vilica
        d = d + _lump(X, Y, Z)
        mouth = _el(X, Y, Z, (0, 2.0, 1.25), (.78, .3, .55))
        return -_sm(-d, mouth, .1)
    m.add(_sdf_mesh(f, (-3, -.12, -2.8), (3, 3.9, 2.8), .085), MUD, gloss=.55, paint=lambda co, no: rgb(46, 16, 18) if abs(co[0]) < .74 and 1.76 < co[1] < 2.25 and co[2] > .5 and co[2] < 1.16 else _mudpaint(co, no))
    T = rgb(244, 236, 206)
    for x, h in ((-.5, .2), (-.22, .26), (.1, .22), (.42, .26)): m.lathe([(.11, 0), (.09, -h * .5), (0, -h)], T, seg=12, a=(x, 2.24, 1.12 - abs(x) * .18), gloss=.7)
    for x, h in ((-.34, .24), (.0, .2), (.3, .26)): m.lathe([(.12, 0), (.09, h * .5), (0, h)], T, seg=12, a=(x, 1.77, 1.16 - abs(x) * .16), gloss=.7)
    # cunj kao kapa, malo nakrivljen
    with m.push((.18, 3.38, -.1), (-6, 0, -13), 2.0):
        O = rgb(255, 110, 20)
        m.box((0, .03, 0), (.5, .06, .5), O, b=.025, gloss=.4)
        P = [(.19, .06), (.155, .28), (.118, .42), (.098, .52), (.075, .6), (.05, .7)]
        for k in range(5): m.lathe([P[k], P[k + 1]], WHITE if k in (1, 3) else O, seg=22, gloss=.5)
        m.lathe([(.05, .7), (0, .71)], O, seg=22, gloss=.5)
    # smece zaglavljeno u blatu
    with m.push((1.02, 1.1, .92), (20, 40, 60)): m.cyl((0, -.2, 0), (0, .2, 0), .14, .14, rgb(214, 38, 44), seg=16, bev=.03, gloss=.8); m.cyl((0, .19, 0), (0, .22, 0), .11, .11, STEEL, seg=16, bev=.01, gloss=.9)
    with m.push((-1.12, .95, .85), (-30, -30, 25)): m.lathe([(.13, 0), (.14, .3), (.05, .46), (.05, .56), (0, .56)], rgb(60, 170, 90), seg=16, gloss=.95)
    with m.push((-.9, .5, 1.45), (60, 10, 20)): m.torus((0, 0, 0), .26, .1, rgb(36, 38, 44), seg=20, sm=10, gloss=.3)
    for x, y, z, r in ((.75, .42, 1.55, .2), (1.55, .5, .55, .24), (-1.6, .55, .2, .26), (-.35, .6, 1.42, .13)): m.ball((x, y, z), r, rgb(128, 132, 140), seg=14, rings=10, lump=.12, seed=int(x * 9 + 40), gloss=.25)

@model('mm_eye')
def _(m):                                                                    # gleda +z, sredina u nuli
    m.ball((0, 0, 0), .33, rgb(250, 250, 244), seg=26, rings=18, gloss=.95)
    with m.push((0, 0, 0), (90, 0, 0)):                                      # sarenica i zjenica: kape kugle
        cap = lambda R, a: [(R * math.sin(math.radians(a * k / 5)), R * math.cos(math.radians(a * k / 5))) for k in range(5, -1, -1)]
        m.lathe([(R0, H0 - .02) for R0, H0 in cap(.337, 36)[:1]] + cap(.337, 36), rgb(255, 176, 20), seg=26, gloss=.95)
        m.lathe([(R0, H0 - .02) for R0, H0 in cap(.343, 20)[:1]] + cap(.343, 20), rgb(22, 20, 24), seg=22, gloss=.95)
    m.ball((.09, .12, .29), .05, WHITE, seg=10, rings=8, glow=.6)

@model('mm_brow')
def _(m): m.tube([(-.3, .1, 0), (-.05, .02, .05), (.3, -.1, .02)], .1, MUDD, seg=12, smooth=5, gloss=.5)

@model('mm_arm')
def _(m):                                                                    # rame u nuli, ruka visi dolje (-y), saka s 3 prsta
    def f(X, Y, Z):
        d = _el(X, Y, Z, (0, -.05, 0), (.42, .42, .42))
        d = _sm(d, _el(X, Y, Z, (.04, -.6, .05), (.3, .5, .3)), .25)
        d = _sm(d, _el(X, Y, Z, (.02, -1.2, .14), (.48, .44, .44)), .22)
        for x, z in ((-.28, .36), (0, .46), (.28, .36)): d = _sm(d, _el(X, Y, Z, (x, -1.52, z), (.15, .28, .16)), .07)
        d = _sm(d, _el(X, Y, Z, (-.46, -1.18, .3), (.17, .15, .26)), .08)     # palac
        return d + _lump(X, Y, Z, .03)
    m.add(_sdf_mesh(f, (-.95, -2.0, -.7), (.8, .6, 1.0), .055), MUD, gloss=.55, paint=lambda co, no: MUD)

@model('mm_blob')
def _(m): m.ball((0, 0, 0), .5, MUD, seg=18, rings=12, lump=.14, seed=5, gloss=.6, paint=lambda co, no: MUDD if math.sin(co[0] * 9) * math.sin(co[1] * 8) > .3 else MUD)

# meke nijanse blata po tocki: tamnije pri dnu, svjetlije mrlje, mahovina na vrhu ramena i glave
def _shade(name, dark):
    base = M[name]
    def g():
        d = base(); V, N, C = d['V'], d['N'], d['C']; mud = _np.abs(C - _np.array(MUD)).max(1) < .02
        x, y, z = V[:, 0], V[:, 1], V[:, 2]
        st = lambda e0, e1, t: (lambda q: q * q * (3 - 2 * q))(_np.clip((t - e0) / (e1 - e0), 0, 1))
        n = _np.sin(x * 2.3 + 1.2) * _np.sin(y * 3.1) * _np.sin(z * 2.7 + .6)
        def mix(c, a): C[mud] = (C * (1 - a[:, None]) + _np.array(c) * a[:, None])[mud]
        mix(MUDL, st(.12, .5, -n) * .6); mix(MUDD, dark(y, st) * .9)
        if name == 'mm_body': mix(MOSS, st(.5, .85, N[:, 1]) * st(1.4, 1.9, y) * st(-.1, .3, n) * .75)
        d['C'] = C; return d
    M[name] = g
_shade('mm_body', lambda y, st: 1 - st(.12, .75, y))
_shade('mm_arm', lambda y, st: 1 - st(-1.75, -1.1, y))

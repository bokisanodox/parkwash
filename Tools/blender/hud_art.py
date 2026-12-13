import cairocffi as cairo, math

def shield_path(c, cx, top, w, h):
    c.move_to(cx, top)
    c.curve_to(cx + w*0.30, top + h*0.08, cx + w*0.42, top + h*0.06, cx + w*0.5, top + h*0.04)
    c.curve_to(cx + w*0.52, top + h*0.45, cx + w*0.38, top + h*0.78, cx, top + h)
    c.curve_to(cx - w*0.38, top + h*0.78, cx - w*0.52, top + h*0.45, cx - w*0.5, top + h*0.04)
    c.curve_to(cx - w*0.42, top + h*0.06, cx - w*0.30, top + h*0.08, cx, top)
    c.close_path()

# ---------- stit s peracem ----------
W, H = 640, 740
s = cairo.ImageSurface(cairo.FORMAT_ARGB32, W, H); c = cairo.Context(s)
cx = W / 2
# vanjski sjaj
for k in range(14, 0, -1):
    shield_path(c, cx, 30 - k*1.2, 560 + k*4, 680 + k*3)
    c.set_source_rgba(0.5, 0.9, 1.0, 0.025); c.fill()
# rub: srebrno-plavi gradijent
shield_path(c, cx, 30, 560, 680)
g = cairo.LinearGradient(0, 30, 0, 710); g.add_color_stop_rgb(0, 0.92, 0.97, 1); g.add_color_stop_rgb(0.5, 0.55, 0.75, 0.95); g.add_color_stop_rgb(1, 0.85, 0.93, 1)
c.set_source(g); c.fill()
# zlatna linija
shield_path(c, cx, 58, 500, 620); c.set_source_rgb(0.95, 0.78, 0.25); c.fill()
# unutra tamnoplavo
shield_path(c, cx, 68, 480, 596)
g = cairo.RadialGradient(cx, 300, 30, cx, 330, 360); g.add_color_stop_rgb(0, 0.16, 0.42, 0.85); g.add_color_stop_rgb(1, 0.03, 0.12, 0.38)
c.set_source(g); c.fill()
# odsjaj gore lijevo
c.save(); shield_path(c, cx, 68, 480, 596); c.clip()
c.move_to(cx - 260, 60); c.line_to(cx + 40, 60); c.line_to(cx - 260, 360); c.close_path()
c.set_source_rgba(1, 1, 1, 0.08); c.fill(); c.restore()

# perac (pistolj s cijevi) u sredini, bijel s tirkiznim detaljima, ukoso
c.save(); shield_path(c, cx, 68, 480, 596); c.clip()
c.save(); c.translate(cx - 5, 390); c.rotate(math.radians(-30)); c.scale(0.68, 0.68)
def rr(x, y, w, h, r):
    c.new_sub_path(); c.arc(x + w - r, y + r, r, -math.pi/2, 0); c.arc(x + w - r, y + h - r, r, 0, math.pi/2)
    c.arc(x + r, y + h - r, r, math.pi/2, math.pi); c.arc(x + r, y + r, r, math.pi, 1.5*math.pi); c.close_path()
white = (0.97, 0.99, 1.0); teal = (0.25, 0.9, 0.85)
c.set_source_rgb(*white); rr(-150, -22, 300, 44, 18); c.fill()                 # cijev
c.set_source_rgb(*teal); rr(140, -30, 60, 60, 14); c.fill()                    # mlaznica
c.set_source_rgb(*white); rr(-210, -45, 90, 90, 22); c.fill()                  # tijelo
c.save(); c.translate(-180, 30); c.rotate(math.radians(18)); rr(-28, 0, 56, 140, 20); c.fill(); c.restore()   # rucka
c.set_source_rgb(*teal); c.save(); c.translate(-142, 46); c.rotate(math.radians(18)); rr(-10, 0, 22, 50, 8); c.fill(); c.restore()  # okidac
c.set_source_rgb(*teal); rr(-60, -26, 26, 52, 8); c.fill(); rr(40, -26, 26, 52, 8); c.fill()                 # obruci
c.restore()
# mlaz vode iz mlaznice (desno gore)
c.save(); c.translate(cx - 5, 390); c.rotate(math.radians(-30)); c.scale(0.68, 0.68)
for i, (ang, ln, wd) in enumerate([(0, 210, 14), (-7, 180, 8), (7, 175, 8), (-14, 140, 5), (14, 140, 5)]):
    c.save(); c.translate(205, 0); c.rotate(math.radians(ang))
    g = cairo.LinearGradient(0, 0, ln, 0); g.add_color_stop_rgba(0, 0.85, 0.97, 1, 1); g.add_color_stop_rgba(1, 0.6, 0.9, 1, 0)
    c.set_source(g); c.move_to(0, -wd/2); c.line_to(ln, -wd*1.6); c.line_to(ln, wd*1.6); c.line_to(0, wd/2); c.close_path(); c.fill(); c.restore()
c.restore()
c.restore()
# kapljice
import random; random.seed(3)
for i in range(18):
    x = cx + random.uniform(80, 190); y = random.uniform(160, 300); r = random.uniform(4, 9)
    c.arc(x, y, r, 0, 2*math.pi); c.set_source_rgba(0.8, 0.95, 1, 0.85); c.fill()
# iskrice (zvijezde) na rubu
def star(x, y, r):
    c.move_to(x, y - r); c.line_to(x + r*0.18, y - r*0.18); c.line_to(x + r, y); c.line_to(x + r*0.18, y + r*0.18)
    c.line_to(x, y + r); c.line_to(x - r*0.18, y + r*0.18); c.line_to(x - r, y); c.line_to(x - r*0.18, y - r*0.18); c.close_path()
    c.set_source_rgba(1, 1, 1, 0.95); c.fill()
for (x, y, r) in [(cx - 250, 70, 26), (cx + 255, 80, 22), (cx + 225, 470, 18), (cx - 230, 430, 14)]:
    star(x, y, r)
s.write_to_png("Shield.png")

# ---------- zamjenska slika gifta: poklon s upitnikom ----------
W = H = 512
s = cairo.ImageSurface(cairo.FORMAT_ARGB32, W, H); c = cairo.Context(s)
def box(x, y, w, h, col):
    c.rectangle(x, y, w, h); c.set_source_rgb(*col); c.fill()
# sjena
c.save(); c.translate(256, 460); c.scale(1, 0.22); c.arc(0, 0, 180, 0, 2*math.pi); c.restore(); c.set_source_rgba(0, 0, 0, 0.25); c.fill()
# kutija
g = cairo.LinearGradient(0, 230, 0, 450); g.add_color_stop_rgb(0, 0.98, 0.35, 0.62); g.add_color_stop_rgb(1, 0.78, 0.15, 0.45)
c.rectangle(96, 230, 320, 220); c.set_source(g); c.fill()
g = cairo.LinearGradient(0, 170, 0, 240); g.add_color_stop_rgb(0, 1, 0.5, 0.72); g.add_color_stop_rgb(1, 0.92, 0.3, 0.58)
c.rectangle(76, 170, 360, 72); c.set_source(g); c.fill()
# vrpca
box(228, 170, 56, 280, (1, 0.86, 0.25)); box(76, 192, 360, 30, (1, 0.86, 0.25))
# masna
c.set_source_rgb(1, 0.8, 0.15)
for sx in (-1, 1):
    c.save(); c.translate(256, 168); c.scale(sx, 1)
    c.move_to(0, 0); c.curve_to(40, -90, 140, -70, 110, -10); c.curve_to(90, 20, 30, 10, 0, 0); c.fill(); c.restore()
c.arc(256, 168, 22, 0, 2*math.pi); c.set_source_rgb(1, 0.9, 0.35); c.fill()
# upitnik
c.select_font_face("DejaVu Sans", cairo.FONT_SLANT_NORMAL, cairo.FONT_WEIGHT_BOLD); c.set_font_size(170)
xb, yb, ew, eh, _, _ = c.text_extents("?"); x = 256 - ew/2 - xb; y = 345 - eh/2 - yb
c.move_to(x, y); c.text_path("?"); c.set_source_rgb(0.15, 0.05, 0.2); c.set_line_width(14); c.stroke_preserve(); c.set_source_rgb(1, 1, 1); c.fill()
s.write_to_png("SaveGift.png")
print("ok")

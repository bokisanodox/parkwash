# Blender: TIKKIT prodavnica, "Tikkit stil": tamna fasada, neon zelena, osvijetljena unutrasnjost kroz izloge.
# fasada gleda prema -Y, ishodiste na tlu na sredini fasade, +Z gore, metri. empty "Front" ispred fasade.
# materijali "Glow..." Unity zamijeni svijetlecim (unlit HDR) materijalom.
import bpy, bmesh, math, sys, random
random.seed(7)
args = sys.argv[sys.argv.index("--") + 1:]
out_fbx, out_cart, out_png = args[0], args[1], args[2]

bpy.ops.wm.read_factory_settings(use_empty=True)
scn = bpy.context.scene
MATS = {}

def mat(name, rgb, rough=0.6, metal=0.0, emit=0.0):
    m = bpy.data.materials.new(name); m.use_nodes = True
    b = m.node_tree.nodes["Principled BSDF"]
    b.inputs["Base Color"].default_value = (*rgb, 1)
    b.inputs["Roughness"].default_value = rough
    b.inputs["Metallic"].default_value = metal
    if emit:
        b.inputs["Emission Color"].default_value = (*rgb, 1)
        b.inputs["Emission Strength"].default_value = emit
    m.diffuse_color = (*rgb, 1)
    MATS[name] = m
    return m

DARK   = mat("FacadeDark", (0.075, 0.08, 0.09), 0.55)
PANEL  = mat("FacadePanel", (0.13, 0.14, 0.15), 0.5)
SEAM   = mat("Seam", (0.03, 0.03, 0.035), 0.7)
CONC   = mat("Concrete", (0.55, 0.55, 0.53), 0.85)
ROOF   = mat("RoofTop", (0.34, 0.34, 0.35), 0.9)
METAL  = mat("Metal", (0.62, 0.64, 0.66), 0.35, 0.6)
MDARK  = mat("MetalDark", (0.22, 0.23, 0.25), 0.45, 0.4)
FRAME  = mat("Frame", (0.04, 0.04, 0.045), 0.35, 0.5)
ROLL   = mat("RollDoor", (0.56, 0.58, 0.61), 0.5, 0.3)
YEL    = mat("Yellow", (0.95, 0.7, 0.05), 0.5)
RUB    = mat("Rubber", (0.03, 0.03, 0.03), 0.9)
CARTM  = mat("CartMetal", (0.72, 0.74, 0.77), 0.3, 0.7)
CARTH  = mat("CartHandle", (0.15, 0.8, 0.28), 0.4)
G_GREEN = mat("GlowGreen", (0.25, 1.0, 0.35), 0.4, 0, 6)
G_WHITE = mat("GlowWhite", (1.0, 1.0, 0.97), 0.4, 0, 5)
G_INT   = mat("GlowInterior", (0.95, 0.93, 0.88), 0.5, 0, 1.2)
G_FLOOR = mat("GlowFloor", (0.72, 0.72, 0.7), 0.5, 0, 0.8)
G_SHELF = mat("GlowShelf", (0.82, 0.84, 0.86), 0.5, 0, 0.9)
PRODS = [mat("GlowProdRed", (0.85, 0.15, 0.12), 0.5, 0, 0.9), mat("GlowProdYellow", (0.95, 0.78, 0.15), 0.5, 0, 0.9),
         mat("GlowProdBlue", (0.15, 0.35, 0.85), 0.5, 0, 0.9), mat("GlowProdOrange", (0.95, 0.45, 0.1), 0.5, 0, 0.9),
         mat("GlowProdGreen", (0.25, 0.7, 0.3), 0.5, 0, 0.9), mat("GlowProdWhite", (0.92, 0.92, 0.9), 0.5, 0, 0.9)]

root = bpy.data.objects.new("TikkitStore", None); scn.collection.objects.link(root)
objs = []

def mk(name, bm, m, parent=root):
    me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free()
    ob = bpy.data.objects.new(name, me); scn.collection.objects.link(ob)
    ob.data.materials.append(m); ob.parent = parent; objs.append(ob)
    return ob

def box(x0, x1, y0, y1, z0, z1, m, name="b", parent=root):
    bm = bmesh.new(); bmesh.ops.create_cube(bm, size=1)
    for v in bm.verts:
        v.co.x = x0 + (v.co.x + 0.5) * (x1 - x0); v.co.y = y0 + (v.co.y + 0.5) * (y1 - y0); v.co.z = z0 + (v.co.z + 0.5) * (z1 - z0)
    return mk(name, bm, m, parent)

def cylz(x, y, z0, z1, r, m, seg=16, name="c", parent=root):
    bm = bmesh.new(); bmesh.ops.create_cone(bm, cap_ends=True, segments=seg, radius1=r, radius2=r, depth=z1 - z0)
    for v in bm.verts: v.co.x += x; v.co.y += y; v.co.z += (z0 + z1) / 2
    ob = mk(name, bm, m, parent)
    for p in ob.data.polygons: p.use_smooth = True
    return ob

def text(body, size, x, y, z, m, depth=0.2, bevel=0.0):
    cu = bpy.data.curves.new("t", "FONT"); cu.body = body; cu.size = size; cu.extrude = depth
    cu.bevel_depth = bevel; cu.align_x = "CENTER"; cu.align_y = "CENTER"; cu.space_character = 1.08
    ob = bpy.data.objects.new("t", cu); scn.collection.objects.link(ob)
    ob.location = (x, y, z); ob.rotation_euler = (math.radians(90), 0, 0)
    bpy.ops.object.select_all(action="DESELECT"); ob.select_set(True); bpy.context.view_layer.objects.active = ob
    bpy.ops.object.convert(target="MESH")
    ob = bpy.context.view_layer.objects.active
    ob.data.materials.clear(); ob.data.materials.append(m); ob.parent = root; objs.append(ob)
    return ob

W, D, H = 70.0, 30.0, 10.0
IN = 4.0                 # dubina vidljive unutrasnjosti iza izloga
EW, EH = 12.0, 15.0      # pola sirine i visina ulaznog bloka

# ---------- unutrasnjost (vidi se kroz staklo) ----------
def interior(x0, x1, y0, y1, ztop, shelves=True, checkout=False):
    box(x0, x1, y0, y1, -0.02, 0.0, G_FLOOR)
    box(x0, x1, y1 - 0.05, y1, 0, ztop, G_INT)                      # zadnji zid
    box(x0, x1, y0, y1, ztop, ztop + 0.05, SEAM)                    # strop
    for ly in (y0 + (y1 - y0) * 0.3, y0 + (y1 - y0) * 0.75):       # svjetla na stropu
        box(x0 + 0.3, x1 - 0.3, ly - 0.12, ly + 0.12, ztop - 0.06, ztop, G_WHITE)
    if checkout:
        for k, cx in enumerate([x0 + 2.5 + i * 3.2 for i in range(int((x1 - x0 - 3) / 3.2))]):
            box(cx - 0.4, cx + 0.4, y0 + 1.2, y0 + 3.0, 0, 0.95, FRAME)
            box(cx - 0.42, cx + 0.42, y0 + 1.2, y0 + 3.0, 0.95, 1.0, G_SHELF)
            cylz(cx + 0.3, y0 + 1.4, 1.0, 2.3, 0.04, FRAME)
            box(cx + 0.1, cx + 0.5, y0 + 1.36, y0 + 1.44, 2.3, 2.75, G_GREEN)   # broj kase
    if not shelves: return
    sy0, sy1 = y1 - 1.6, y1 - 0.7
    x = x0 + 0.4
    while x < x1 - 0.4:
        xe = min(x + 2.6, x1 - 0.4)
        box(x, xe, sy0, sy1, 0, 0.12, G_SHELF)
        box(x, xe, sy1 - 0.08, sy1, 0, 2.0, G_SHELF)
        for lv in range(4):
            z = 0.12 + lv * 0.47
            box(x, xe, sy0, sy1, z, z + 0.04, G_SHELF)
            px = x + 0.08
            while px < xe - 0.15:
                w = random.uniform(0.15, 0.35)
                h = random.uniform(0.2, 0.38)
                box(px, min(px + w, xe - 0.05), sy0 + 0.1, sy1 - 0.12, z + 0.04, z + 0.04 + h, random.choice(PRODS))
                px += w + 0.04
        x = xe + 0.5

# ---------- glavna zgrada iza ----------
box(-W / 2, W / 2, IN, D, 0, H, DARK, "Main")
box(-W / 2 + 0.6, W / 2 - 0.6, IN + 0.6, D - 0.6, H - 0.2, H + 0.05, ROOF, "Roof")
box(-W / 2, W / 2, D - 0.6, D, H, H + 0.9, DARK)                       # zadnji parapet
for s in (-1, 1):
    box(s * W / 2 - (0.6 if s > 0 else 0), s * W / 2 + (0 if s > 0 else 0.6), IN, D, H, H + 0.9, DARK)

# ---------- krila s izlozima ----------
for s in (-1, 1):
    xa, xb = (EW, W / 2) if s > 0 else (-W / 2, -EW)
    n, ww = 4, 4.3
    pier = ((xb - xa) - n * ww) / (n + 1)
    box(xa, xb, -0.35, IN, 0, 0.6, CONC)                                # sokl
    box(xa, xb, -0.35, IN, 4.6, H, DARK)                                # traka iznad izloga
    for k in range(int((xb - xa) / 2.2)):                               # okomiti spojevi panela
        sx = xa + 1.1 + k * 2.2
        box(sx - 0.03, sx + 0.03, -0.38, -0.34, 4.6, H, SEAM)
    box(xa, xb, -0.5, IN, H, H + 0.9, DARK)                             # prednji parapet
    box(xa, xb, -0.56, -0.48, H + 0.55, H + 0.7, G_GREEN)               # neon linija gore
    box(xa, xb, -0.42, -0.35, 4.55, 4.62, G_GREEN)                      # neon linija iznad izloga
    for i in range(n + 1):
        px = xa + i * (pier + ww)
        box(px, px + pier, -0.35, IN, 0.6, 4.6, PANEL)                  # stupovi
    for i in range(n):
        wx0 = xa + pier + i * (pier + ww); wx1 = wx0 + ww
        interior(wx0, wx1, -0.2, IN, 4.6)
        box(wx0, wx1, -0.3, -0.2, 0.6, 0.7, FRAME)                      # okvir izloga
        box(wx0, wx1, -0.3, -0.2, 4.5, 4.6, FRAME)
        box(wx0, wx0 + 0.08, -0.3, -0.2, 0.6, 4.6, FRAME); box(wx1 - 0.08, wx1, -0.3, -0.2, 0.6, 4.6, FRAME)
        mx = (wx0 + wx1) / 2
        box(mx - 0.04, mx + 0.04, -0.3, -0.2, 0.6, 4.6, FRAME)
        box(wx0, wx1, -0.3, -0.2, 3.3, 3.37, FRAME)
    label = "PHARMACY" if s > 0 else "GROCERY"
    text(label, 1.5, (xa + xb) / 2, -0.42, 7.3, G_WHITE, depth=0.08)

# ---------- ulazni blok ----------
box(-EW, EW, -2.0, IN, 5.5, EH, DARK, "Entry")
box(-EW - 0.3, EW + 0.3, -2.3, IN, EH, EH + 0.6, FRAME)
box(-EW - 0.3, EW + 0.3, -2.36, -2.28, EH + 0.2, EH + 0.36, G_GREEN)
for s in (-1, 1):
    box(s * EW - (1.8 if s > 0 else 0), s * EW + (0 if s > 0 else 1.8), -2.0, IN, 0, EH, PANEL)   # bocni stupovi
    box(s * (EW - 0.9) - 0.08, s * (EW - 0.9) + 0.08, -2.08, -1.98, 0.3, EH - 0.3, G_GREEN)      # okomiti neon
# unutrasnjost iza staklene stijene, kase
interior(-EW + 1.8, EW - 1.8, -1.7, IN, 5.5, shelves=True, checkout=True)
box(-EW + 1.8, EW - 1.8, -2.0, -1.7, 0, 0.08, CONC)
# staklena stijena: okviri
gx0, gx1 = -EW + 1.8, EW - 1.8
box(gx0, gx1, -1.95, -1.85, 5.35, 5.5, FRAME)
box(gx0, gx1, -1.95, -1.85, 3.3, 3.4, FRAME)
k = 0
x = gx0
while x <= gx1 + 0.01:
    box(x - 0.06, x + 0.06, -1.95, -1.85, 0, 5.5, FRAME); x += (gx1 - gx0) / 8
for dx in (-4.2, 4.2):                                                   # klizna vrata
    box(dx - 1.9, dx + 1.9, -2.05, -1.95, 2.9, 3.05, FRAME)
    box(dx - 0.05, dx + 0.05, -2.05, -1.95, 0, 2.9, FRAME)
    box(dx - 1.9, dx + 1.9, -6.0, -2.0, 0.0, 0.025, RUB)                # otirac
    box(dx - 1.0, dx + 1.0, -2.07, -2.05, 3.1, 3.3, G_GREEN)            # "ulaz" svjetlo iznad vrata
# natpis
box(-10.5, 10.5, -2.1, -2.0, 6.6, 14.2, FRAME)
for (a0, a1, b0, b1) in [(-10.5, 10.5, 14.0, 14.2), (-10.5, 10.5, 6.6, 6.8), (-10.5, -10.3, 6.6, 14.2), (10.3, 10.5, 6.6, 14.2)]:
    box(a0, a1, -2.2, -2.1, b0, b1, G_GREEN)                            # neon okvir
text("TIKKIT", 4.2, 0, -2.25, 10.9, G_GREEN, depth=0.25, bevel=0.03)
text("SUPERCENTER", 1.0, 0, -2.15, 8.0, G_WHITE, depth=0.06)
# nadstresnica
box(-11, 11, -7.5, -2.0, 5.5, 5.9, FRAME)
box(-11.05, 11.05, -7.56, -7.46, 5.55, 5.7, G_GREEN)
for s in (-1, 1): box(s * 11.0 - 0.05, s * 11.0 + 0.05, -7.5, -2.0, 5.55, 5.7, G_GREEN)
for gx in range(-9, 10, 3):
    for gy in (-6.2, -3.8):
        cylz(gx, gy, 5.45, 5.5, 0.22, G_WHITE, 12)
for s in (-1, 1): cylz(s * 9.5, -7.0, 0, 5.5, 0.16, FRAME)

# ---------- plocnik ispred: stupici s neon prstenom ----------
for x in [-11, -8, -1.5, 1.5, 8, 11]:
    cylz(x, -7.8, 0, 0.95, 0.16, FRAME)
    cylz(x, -7.8, 0.75, 0.85, 0.165, G_GREEN)

# ---------- kolica ----------
def cart(x, y, yaw, parent=root):
    parts = []
    def P(o): parts.append(o); return o
    c, s_ = math.cos(yaw), math.sin(yaw)
    L, Wd = 0.95, 0.56
    def bx(x0, x1, y0, y1, z0, z1, m): return P(box(x0, x1, y0, y1, z0, z1, m, "cart", parent))
    bx(-Wd / 2, Wd / 2, -L / 2, L / 2, 0.42, 0.45, CARTM)
    for sx in (-1, 1):
        bx(sx * Wd / 2 - 0.015, sx * Wd / 2 + 0.015, -L / 2, L / 2, 0.45, 0.95, CARTM)
    bx(-Wd / 2, Wd / 2, -L / 2 - 0.015, -L / 2 + 0.015, 0.5, 0.95, CARTM)
    bx(-Wd / 2, Wd / 2, L / 2 - 0.015, L / 2 + 0.015, 0.45, 0.95, CARTM)
    bx(-Wd / 2 - 0.02, Wd / 2 + 0.02, L / 2 + 0.12, L / 2 + 0.17, 0.98, 1.03, CARTH)
    for sx in (-1, 1):
        bx(sx * (Wd / 2 - 0.02) - 0.015, sx * (Wd / 2 - 0.02) + 0.015, L / 2, L / 2 + 0.15, 0.93, 1.0, CARTM)
        bx(sx * (Wd / 2 - 0.05) - 0.015, sx * (Wd / 2 - 0.05) + 0.015, -L / 2 + 0.05, L / 2 - 0.05, 0.1, 0.13, CARTM)
        for sy in (-1, 1):
            bx(sx * (Wd / 2 - 0.05) - 0.012, sx * (Wd / 2 - 0.05) + 0.012, sy * (L / 2 - 0.08) - 0.012, sy * (L / 2 - 0.08) + 0.012, 0.1, 0.45, CARTM)
            w = P(cylz(sx * (Wd / 2 - 0.05), sy * (L / 2 - 0.08), 0.0, 0.05, 0.055, RUB, 10, "cart", parent))
            w.rotation_euler = (0, math.radians(90), 0); w.location.z = 0.055; w.location.x += 0; 
    for p in parts:
        p.rotation_euler.z += yaw
        lx, ly = p.location.x, p.location.y
        p.location.x = x + lx * c - ly * s_; p.location.y = y + lx * s_ + ly * c
        # mesh je u lokalnim koordinatama oko (0,0): okreni oko ishodista dijela
    return parts

def place_cart(x, y, yaw):
    ps = cart(0, 0, 0)
    bpy.ops.object.select_all(action="DESELECT")
    for p in ps: p.select_set(True)
    bpy.context.view_layer.objects.active = ps[0]
    bpy.ops.object.join()
    o = bpy.context.view_layer.objects.active
    o.rotation_euler = (0, 0, yaw); o.location = (x, y, 0)
    return o

# ograda za kolica ispred lijevog krila + kolica u nizu
cx0, cx1, cy = -21.0, -15.0, -2.6
for yy in (cy - 0.55, cy + 0.55):
    box(cx0, cx1, yy - 0.03, yy + 0.03, 0.95, 1.01, CARTM)
    box(cx0, cx1, yy - 0.03, yy + 0.03, 0.45, 0.5, CARTM)
for xx in (cx0, cx1):
    for yy in (cy - 0.55, cy + 0.55): cylz(xx, yy, 0, 1.01, 0.04, CARTM)
box(cx0 - 0.05, cx0 + 0.05, cy - 0.6, cy + 0.6, 1.0, 1.8, FRAME)
box(cx0 - 0.1, cx0 - 0.05, cy - 0.5, cy + 0.5, 1.15, 1.7, G_GREEN)
for i in range(5): place_cart(cx0 + 0.7 + i * 0.32, cy, math.radians(-90))
for i in range(4): place_cart(15.5 + i * 0.32, -1.2, math.radians(-90))     # niz kolica desno od ulaza

# ---------- krov: klime ----------
for i, (x, y) in enumerate([(-26, 9), (-14, 16), (-2, 22), (10, 12), (22, 19), (29, 8), (-30, 24)]):
    box(x - 1.6, x + 1.6, y - 1.2, y + 1.2, H, H + 1.6, METAL)
    box(x - 1.6, x + 1.6, y - 1.25, y - 1.15, H + 0.2, H + 1.4, MDARK)
    cylz(x - 0.7, y, H + 1.6, H + 1.68, 0.55, MDARK, 20); cylz(x + 0.8, y, H + 1.6, H + 1.68, 0.55, MDARK, 20)
    cylz(x - 0.7, y, H + 1.68, H + 1.7, 0.12, METAL, 10); cylz(x + 0.8, y, H + 1.68, H + 1.7, 0.12, METAL, 10)
    box(x + 1.6, x + 2.6, y - 0.3, y + 0.3, H, H + 0.6, MDARK)
for x in (-18, 6, 24): box(x - 0.5, x + 0.5, IN + 2, IN + 3, H, H + 2.5, MDARK)  # ventilacija

# ---------- utovarna rampa na desnoj (istocnoj) strani ----------
RX = W / 2
box(RX, RX + 4.0, 10, 27, 0, 1.25, CONC)
box(RX + 3.9, RX + 4.02, 10, 27, 1.1, 1.25, YEL)
for dy in (14.0, 22.0):
    box(RX - 0.05, RX + 0.05, dy - 1.9, dy + 1.9, 1.25, 5.0, FRAME)
    box(RX + 0.02, RX + 0.1, dy - 1.75, dy + 1.75, 1.25, 4.85, ROLL)
    z = 1.4
    while z < 4.8: box(RX + 0.1, RX + 0.14, dy - 1.75, dy + 1.75, z, z + 0.05, MDARK); z += 0.3
    for s in (-1, 1): box(RX + 4.0, RX + 4.3, dy + s * 1.5 - 0.25, dy + s * 1.5 + 0.25, 0.4, 1.15, RUB)
    box(RX + 0.05, RX + 0.4, dy - 2.4, dy - 2.1, 5.3, 5.5, G_WHITE)
    box(RX + 4.3, RX + 12, dy - 0.06 - 2, dy + 0.06 - 2, 0, 0.02, YEL); box(RX + 4.3, RX + 12, dy - 0.06 + 2, dy + 0.06 + 2, 0, 0.02, YEL)
for k in range(4): box(RX + 1.2 + k * 0.6, RX + 1.7 + k * 0.6, 10.0 - 0.0, 11.4, 0, 1.25 - k * 0.3, CONC)   # stepenice
box(RX, RX + 0.05, 5, 9, 6.5, 8.3, FRAME); text("LOADING", 0.9, RX + 0.08, 7, 7.4, G_WHITE, depth=0.04)
bpy.data.objects[objs[-1].name].rotation_euler = (math.radians(90), 0, math.radians(90))

front = bpy.data.objects.new("Front", None); scn.collection.objects.link(front); front.parent = root; front.location = (0, -10, 0)

# ---------- export prodavnice ----------
bpy.ops.object.select_all(action="SELECT")
bpy.ops.export_scene.fbx(filepath=out_fbx, use_selection=False, use_mesh_modifiers=True,
    apply_scale_options="FBX_SCALE_ALL", axis_forward="-Z", axis_up="Y", bake_space_transform=True,
    object_types={"EMPTY", "MESH"}, add_leaf_bones=False, mesh_smooth_type="FACE")
print("store objects", len(root.children), "verts", sum(len(o.data.vertices) for o in root.children if o.type == "MESH"))

# ---------- samostalna kolica za parking ----------
cs = bpy.data.scenes.new("cart"); bpy.context.window.scene = cs
ps = cart(0, 0, 0, parent=None)
for p in ps:
    for c_ in list(p.users_collection): c_.objects.unlink(p)
    cs.collection.objects.link(p)
bpy.ops.object.select_all(action="DESELECT")
for p in ps: p.select_set(True)
bpy.context.view_layer.objects.active = ps[0]
bpy.ops.object.join(); co = bpy.context.view_layer.objects.active; co.name = "Cart"
bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
bpy.ops.export_scene.fbx(filepath=out_cart, use_selection=True, apply_scale_options="FBX_SCALE_ALL",
    axis_forward="-Z", axis_up="Y", bake_space_transform=True, object_types={"MESH"}, add_leaf_bones=False, mesh_smooth_type="FACE")
bpy.context.window.scene = scn

# ---------- pregled ----------
box(-90, 90, -60, 0 - 0.0001 - 8, -0.05, 0, mat("Asphalt", (0.25, 0.25, 0.26), 0.9))
box(-90, 90, -8, 60, -0.06, -0.01, CONC)
for name, loc, tgt, fn in [("a", (-20, -42, 2.0), (2, 0, 6), out_png), ("b", (48, -30, 14), (14, 6, 4), out_png.replace(".png", "_b.png"))]:
    cam = bpy.data.objects.new("cam" + name, bpy.data.cameras.new("c")); cam.data.lens = 26; scn.collection.objects.link(cam)
    t = bpy.data.objects.new("t" + name, None); scn.collection.objects.link(t); t.location = tgt
    cam.location = loc; cc = cam.constraints.new("TRACK_TO"); cc.target = t; cc.track_axis = "TRACK_NEGATIVE_Z"; cc.up_axis = "UP_Y"
    scn.camera = cam
    if name == "a":
        sun = bpy.data.objects.new("sun", bpy.data.lights.new("sun", "SUN")); sun.data.energy = 3.5
        sun.rotation_euler = (math.radians(50), math.radians(10), math.radians(-35)); scn.collection.objects.link(sun)
        w = bpy.data.worlds.new("w"); w.use_nodes = True
        w.node_tree.nodes["Background"].inputs[0].default_value = (0.55, 0.7, 0.9, 1); w.node_tree.nodes["Background"].inputs[1].default_value = 0.9
        scn.world = w
        scn.render.engine = "BLENDER_EEVEE"; scn.render.resolution_x = 1280; scn.render.resolution_y = 720; scn.view_settings.view_transform = "Standard"
        try: scn.eevee.use_bloom = True
        except Exception: pass
    scn.render.filepath = fn; bpy.ops.render.render(write_still=True)
print("done")

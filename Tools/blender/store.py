# Blender: americka velika prodavnica "TIKKIT"
# prednja strana gleda prema -Y, ishodiste je na tlu na sredini fasade, gore je +Z, metri
# empty "Front" stoji ispred fasade, po njemu Unity okrene model
import bpy, bmesh, math, sys

out_fbx = sys.argv[sys.argv.index("--") + 1]
out_png = sys.argv[sys.argv.index("--") + 2]

bpy.ops.wm.read_factory_settings(use_empty=True)
scn = bpy.context.scene


def mat(name, rgb, rough=0.6, metal=0.0):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    b = m.node_tree.nodes["Principled BSDF"]
    b.inputs["Base Color"].default_value = (*rgb, 1)
    b.inputs["Roughness"].default_value = rough
    b.inputs["Metallic"].default_value = metal
    m.diffuse_color = (*rgb, 1)
    return m


WHITE = mat("White", (0.86, 0.86, 0.84), 0.7)
LIGHT = mat("LightGrey", (0.7, 0.7, 0.69), 0.7)
DARK = mat("DarkGrey", (0.22, 0.22, 0.23), 0.6)
BEIGE = mat("Beige", (0.74, 0.66, 0.54), 0.8)
BRICK = mat("Brick", (0.3, 0.15, 0.1), 0.85)
DOORGLASS = mat("DoorGlass", (0.16, 0.22, 0.27), 0.06, 0.2)
BLUE = mat("SignBlue", (0.02, 0.22, 0.62), 0.4)
GLASS = mat("Glass", (0.05, 0.09, 0.13), 0.08, 0.2)
FRAME = mat("Frame", (0.55, 0.56, 0.58), 0.4, 0.6)
YELLOW = mat("Yellow", (0.95, 0.68, 0.05), 0.45)
RED = mat("Red", (0.65, 0.03, 0.04), 0.5)
LETTER = mat("Letter", (0.97, 0.97, 0.97), 0.35)

root = bpy.data.objects.new("TikkitStore", None)
scn.collection.objects.link(root)


def add(ob, m, bevel=0.0, smooth=False):
    if ob.name not in scn.collection.objects:
        scn.collection.objects.link(ob)
    ob.data.materials.clear()
    ob.data.materials.append(m)
    ob.parent = root
    if smooth:
        for p in ob.data.polygons:
            p.use_smooth = True
    if bevel > 0:
        md = ob.modifiers.new("bevel", "BEVEL")
        md.width = bevel
        md.segments = 2
        md.limit_method = "ANGLE"
    return ob


def box(name, x0, x1, y0, y1, z0, z1, m, bevel=0.0):
    me = bpy.data.meshes.new(name)
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    for v in bm.verts:
        v.co.x *= (x1 - x0); v.co.y *= (y1 - y0); v.co.z *= (z1 - z0)
    bm.to_mesh(me); bm.free()
    ob = bpy.data.objects.new(name, me)
    ob.location = ((x0 + x1) / 2, (y0 + y1) / 2, (z0 + z1) / 2)
    return add(ob, m, bevel)


def cyl(name, r, h, loc, m, verts=20):
    me = bpy.data.meshes.new(name)
    bm = bmesh.new()
    bmesh.ops.create_cone(bm, cap_ends=True, segments=verts, radius1=r, radius2=r, depth=h)
    bm.to_mesh(me); bm.free()
    ob = bpy.data.objects.new(name, me)
    ob.location = loc
    return add(ob, m, smooth=True)


def sphere(name, r, loc, m):
    me = bpy.data.meshes.new(name)
    bm = bmesh.new()
    bmesh.ops.create_uvsphere(bm, u_segments=20, v_segments=12, radius=r)
    bm.to_mesh(me); bm.free()
    ob = bpy.data.objects.new(name, me)
    ob.location = loc
    return add(ob, m, smooth=True)


def text(name, body, size, loc, m, depth=0.15, align="CENTER"):
    cu = bpy.data.curves.new(name, "FONT")
    cu.body = body
    cu.size = size
    cu.extrude = depth
    cu.align_x = align
    cu.align_y = "CENTER"
    cu.space_character = 1.05
    ob = bpy.data.objects.new(name, cu)
    scn.collection.objects.link(ob)
    ob.location = loc
    ob.rotation_euler = (math.radians(90), 0, 0)   # stoji uspravno, cita se gledajuci prema +Y
    bpy.context.view_layer.objects.active = ob
    for o in bpy.context.selected_objects:
        o.select_set(False)
    ob.select_set(True)
    bpy.ops.object.convert(target="MESH")
    ob = bpy.context.view_layer.objects.active
    return add(ob, m)


W, D, H = 70.0, 30.0, 9.0          # sirina, dubina, visina glavne zgrade
F = 0.0                            # fasada na y = 0, zgrada ide prema +Y

# ---------- glavna zgrada ----------
box("Main", -W / 2, W / 2, F, F + D, 0, H, BEIGE)
box("Parapet", -W / 2 - 0.2, W / 2 + 0.2, F - 0.2, F + D + 0.2, H, H + 0.6, LIGHT)
box("BaseBand", -W / 2 - 0.05, W / 2 + 0.05, F - 0.05, F + D, 0, 0.6, DARK)

# bocna krila od cigle
for side, label in [(-1, "GROCERY"), (1, "PHARMACY")]:
    x0, x1 = (-W / 2, -15) if side < 0 else (15, W / 2)
    box("Brick" + label, x0, x1, F - 0.25, F + 0.2, 0.6, H - 1.6, BRICK)
    box("BrickCap" + label, x0, x1, F - 0.35, F + 0.2, H - 1.6, H - 0.9, LIGHT)
    cx = (x0 + x1) / 2
    text("Sign" + label, label, 1.6, (cx, F - 0.3, H - 3.1), RED, depth=0.12)
    # izlozi
    for k in range(4):
        wx = x0 + 2.5 + k * ((x1 - x0) - 5) / 3.0
        box("Win%s%d" % (label, k), wx - 1.6, wx + 1.6, F - 0.3, F - 0.2, 1.0, 3.6, GLASS)
        box("WinFrame%s%d" % (label, k), wx - 1.75, wx + 1.75, F - 0.29, F - 0.21, 0.9, 3.7, FRAME)

# ---------- sredisnji ulazni blok (bijeli toranj) ----------
TW, TH = 30.0, 15.5
box("Tower", -TW / 2, TW / 2, F - 1.5, F + 2, 0, TH, WHITE)
box("TowerCap", -TW / 2 - 0.3, TW / 2 + 0.3, F - 1.8, F + 2, TH, TH + 0.5, LIGHT)
# stupovi s prozorcicima kao na americkim trgovinama
for side in (-1, 1):
    px = side * (TW / 2 - 2.2)
    box("Pilaster%d" % side, px - 2.2, px + 2.2, F - 2.2, F - 1.5, 0, TH + 0.8, LIGHT)
    box("PilasterCap%d" % side, px - 2.4, px + 2.4, F - 2.4, F - 1.5, TH + 0.8, TH + 1.3, DARK)
    for k in range(3):
        wx = px - 1.2 + k * 1.2
        box("Sq%d_%d" % (side, k), wx - 0.35, wx + 0.35, F - 2.3, F - 2.2, TH - 1.6, TH - 0.9, DARK)

# plava tabla s natpisom
box("SignPanel", -11.5, 11.5, F - 1.9, F - 1.5, 8.2, 13.8, BLUE)
text("Logo", "TIKKIT", 3.6, (-1.6, F - 2.05, 11.0), LETTER, depth=0.35)

# nas logo: zuta karta s izrezima i zvijezdom
TX, TZ = 8.4, 11.0
box("Ticket", TX - 1.6, TX + 1.6, F - 2.2, F - 1.9, TZ - 1.1, TZ + 1.1, YELLOW, bevel=0.25)
for s in (-1, 1):
    cyl("Notch%d" % s, 0.4, 0.32, (TX + s * 1.6, F - 2.05, TZ), BLUE)
    ob = scn.collection.objects["Notch%d" % s]
    ob.rotation_euler = (math.radians(90), 0, 0)
text("TicketStar", "*", 3.2, (TX, F - 2.3, TZ - 1.0), BLUE, depth=0.1)

# ---------- nadstresnica i ulaz ----------
CW = 26.0
box("Canopy", -CW / 2, CW / 2, F - 6.5, F - 1.5, 5.2, 5.8, WHITE)
box("CanopyUnder", -CW / 2 + 0.2, CW / 2 - 0.2, F - 6.3, F - 1.5, 5.05, 5.2, DARK)
box("CanopyStripe", -CW / 2 - 0.02, CW / 2 + 0.02, F - 6.52, F - 6.3, 5.25, 5.45, BLUE)
for s in (-1, 1):   # kose sajle/nosaci
    box("Hanger%d" % s, s * 8 - 0.25, s * 8 + 0.25, F - 2.0, F - 1.5, 5.8, 8.0, DARK)

# staklena fasada s vratima
box("GlassWall", -11, 11, F - 1.62, F - 1.52, 0.6, 5.0, GLASS)
for k in range(12):
    x = -11 + k * 2.0
    box("Mullion%d" % k, x - 0.06, x + 0.06, F - 1.68, F - 1.55, 0.6, 5.0, FRAME)
box("Transom", -11, 11, F - 1.68, F - 1.55, 3.1, 3.22, FRAME)
for dx in (-5.0, 5.0):   # klizna vrata
    box("DoorFrame%d" % dx, dx - 2.25, dx + 2.25, F - 1.75, F - 1.6, 0.6, 3.2, FRAME)
    box("Door%d" % dx, dx - 1.95, dx + 1.95, F - 1.8, F - 1.72, 0.6, 3.05, DOORGLASS)
    box("DoorSplit%d" % dx, dx - 0.04, dx + 0.04, F - 1.85, F - 1.75, 0.6, 3.05, FRAME)
    box("Mat%d" % dx, dx - 2.2, dx + 2.2, F - 3.5, F - 1.6, 0.0, 0.03, DARK)

# ---------- plocnik ispred: stupici, kugle, zuti rub ----------
for k in range(14):
    x = -13 + k * 2.0
    if abs(x - 5) < 1.5 or abs(x + 5) < 1.5:
        continue
    cyl("Bollard%d" % k, 0.17, 1.0, (x, F - 6.6, 0.5), WHITE)
    sphere("BollardTop%d" % k, 0.17, (x, F - 6.6, 1.0), WHITE)
for x in (-22, -18, 18, 22):
    sphere("RedBall%d" % x, 0.55, (x, F - 2.8, 0.55), RED)
box("YellowCurb", -W / 2, W / 2, F - 3.2 - 0.25, F - 3.2, 0, 0.02, YELLOW)

# ---------- krov: klima uredaji ----------
for i, (x, y) in enumerate([(-25, 8), (-12, 14), (2, 20), (20, 10), (28, 22)]):
    box("HVAC%d" % i, x - 1.5, x + 1.5, y - 1.2, y + 1.2, H + 0.6, H + 2.0, LIGHT, bevel=0.05)
    box("HVACTop%d" % i, x - 1.0, x + 1.0, y - 0.8, y + 0.8, H + 2.0, H + 2.15, DARK)

front = bpy.data.objects.new("Front", None)
scn.collection.objects.link(front)
front.parent = root
front.location = (0, -10, 0)

# ---------- export ----------
bpy.ops.object.select_all(action="SELECT")
bpy.ops.export_scene.fbx(
    filepath=out_fbx, use_selection=False, use_mesh_modifiers=True,
    apply_scale_options="FBX_SCALE_ALL", axis_forward="-Z", axis_up="Y",
    bake_space_transform=True, object_types={"EMPTY", "MESH"}, add_leaf_bones=False,
    mesh_smooth_type="FACE",
)

# ---------- render za pregled ----------
ground = box("PreviewGround", -80, 80, -60, 60, -0.05, 0, mat("Asphalt", (0.25, 0.25, 0.26), 0.9))
cam_d = bpy.data.cameras.new("cam")
cam_d.lens = 28
cam = bpy.data.objects.new("cam", cam_d)
scn.collection.objects.link(cam)
cam.location = (-24, -42, 6)
tgt = bpy.data.objects.new("tgt", None)
scn.collection.objects.link(tgt)
tgt.location = (2, 0, 7)
c = cam.constraints.new("TRACK_TO")
c.target = tgt; c.track_axis = "TRACK_NEGATIVE_Z"; c.up_axis = "UP_Y"
scn.camera = cam

sun_d = bpy.data.lights.new("sun", "SUN")
sun_d.energy = 3.2
sun_d.angle = math.radians(3)
sun = bpy.data.objects.new("sun", sun_d)
sun.rotation_euler = (math.radians(50), math.radians(10), math.radians(-35))
scn.collection.objects.link(sun)

world = bpy.data.worlds.new("w")
world.use_nodes = True
world.node_tree.nodes["Background"].inputs[0].default_value = (0.55, 0.7, 0.9, 1)
world.node_tree.nodes["Background"].inputs[1].default_value = 0.8
scn.world = world
scn.view_settings.view_transform = "Standard"

scn.render.engine = "CYCLES"
scn.cycles.device = "CPU"
scn.cycles.samples = 40
scn.cycles.use_denoising = True
scn.render.resolution_x = 1280
scn.render.resolution_y = 720
scn.render.filepath = out_png
bpy.ops.render.render(write_still=True)
print("done")

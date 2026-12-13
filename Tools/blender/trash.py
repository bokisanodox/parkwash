# Blender: smece za parking. svaki komad ide u svoj .fbx, lezi na tlu (z=0), mjere u metrima
import bpy, bmesh, math, sys, os, random
from mathutils import Vector, Matrix

out_dir = sys.argv[sys.argv.index("--") + 1]
out_png = sys.argv[sys.argv.index("--") + 2]
os.makedirs(out_dir, exist_ok=True)
random.seed(4)

bpy.ops.wm.read_factory_settings(use_empty=True)
scn = bpy.context.scene


def mat(name, rgb, rough=0.6, metal=0.0):
    m = bpy.data.materials.get(name)
    if m:
        return m
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    b = m.node_tree.nodes["Principled BSDF"]
    b.inputs["Base Color"].default_value = (*rgb, 1)
    b.inputs["Roughness"].default_value = rough
    b.inputs["Metallic"].default_value = metal
    m.diffuse_color = (*rgb, 1)
    return m


def mesh_obj(name, bm, m, parent, smooth=True):
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    ob = bpy.data.objects.new(name, me)
    scn.collection.objects.link(ob)
    ob.data.materials.append(m)
    ob.parent = parent
    if smooth:
        for p in me.polygons:
            p.use_smooth = True
    return ob


def lathe(profile, segs=24):
    """profile: lista (r, z). vrati bmesh tijela okretanja oko z"""
    bm = bmesh.new()
    rings = []
    for r, z in profile:
        ring = []
        for k in range(segs):
            a = 2 * math.pi * k / segs
            ring.append(bm.verts.new((math.cos(a) * r, math.sin(a) * r, z)))
        rings.append(ring)
    for a, b in zip(rings, rings[1:]):
        for k in range(segs):
            bm.faces.new((a[k], a[(k + 1) % segs], b[(k + 1) % segs], b[k]))
    bm.faces.new(list(reversed(rings[0])))
    bm.faces.new(rings[-1])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return bm


def cylinder(r, h, z0=0, segs=24):
    return lathe([(r, z0), (r, z0 + h)], segs)


def tf(bm, mat4):
    bmesh.ops.transform(bm, matrix=mat4, verts=bm.verts)
    return bm


ROT_X90 = Matrix.Rotation(math.radians(90), 4, "X")
ROT_Y90 = Matrix.Rotation(math.radians(90), 4, "Y")

items = {}


def item(name):
    root = bpy.data.objects.new(name, None)
    scn.collection.objects.link(root)
    items[name] = root
    return root


SILVER = mat("CanSilver", (0.75, 0.76, 0.78), 0.3, 0.9)

# ---------- limenke ----------
def can(name, color, crushed=False):
    root = item(name)
    body = mat(name + "Paint", color, 0.35, 0.3)
    prof = [(0.026, 0.0), (0.033, 0.01), (0.033, 0.11), (0.027, 0.122)]
    bm = lathe(prof)
    if crushed:
        for v in bm.verts:
            z = v.co.z
            squeeze = 1.0 - 0.45 * math.exp(-((z - 0.06) / 0.025) ** 2)
            v.co.x *= squeeze
            v.co.y *= 0.65 + 0.35 * squeeze
            v.co.z *= 0.8
            v.co.x += 0.004 * math.sin(z * 120)
    mesh_obj(name + "Body", bm, body, root)
    # srebrni vrh i dno
    top = lathe([(0.027, 0.121 * (0.8 if crushed else 1)), (0.024, 0.125 * (0.8 if crushed else 1))])
    mesh_obj(name + "Top", top, SILVER, root)
    bot = lathe([(0.024, -0.002), (0.027, 0.004)])
    mesh_obj(name + "Bottom", bot, SILVER, root)
    # bijela traka
    band = lathe([(0.0335, 0.05), (0.0335, 0.07)])
    if crushed:
        for v in band.verts:
            v.co.x *= 0.62; v.co.y *= 0.8; v.co.z *= 0.8
    mesh_obj(name + "Band", band, mat("White", (0.92, 0.92, 0.9), 0.4), root)
    # lezi na boku
    for c in root.children:
        c.matrix_parent_inverse = Matrix.Identity(4)
        c.data.transform(Matrix.Translation((0, 0, 0.033)) @ ROT_Y90 @ Matrix.Translation((0, 0, -0.06)))


can("can_red", (0.7, 0.03, 0.04))
can("can_green", (0.05, 0.42, 0.15))
can("can_blue_crushed", (0.05, 0.2, 0.6), crushed=True)

# ---------- kora od banane ----------
root = item("banana_peel")
YEL = mat("BananaYellow", (0.92, 0.74, 0.12), 0.55)
BRN = mat("BananaBrown", (0.3, 0.2, 0.08), 0.7)
INNER = mat("BananaInner", (0.95, 0.9, 0.7), 0.7)
for k in range(4):
    ang = k * math.pi / 2 + random.uniform(-0.25, 0.25)
    L = random.uniform(0.13, 0.17)
    bm = bmesh.new()
    segs = 10
    prev = None
    for s in range(segs + 1):
        t = s / segs
        w = 0.022 * math.sin(math.pi * (0.15 + 0.85 * t)) + 0.004
        x = t * L
        z = 0.018 * math.sin(math.pi * t * 0.9) + 0.003
        row = [bm.verts.new((x, -w, z)), bm.verts.new((x, 0, z + 0.006)), bm.verts.new((x, w, z))]
        if prev:
            bm.faces.new((prev[0], prev[1], row[1], row[0]))
            bm.faces.new((prev[1], prev[2], row[2], row[1]))
        prev = row
    bmesh.ops.solidify(bm, geom=bm.faces[:], thickness=0.004)
    tf(bm, Matrix.Rotation(ang, 4, "Z"))
    mesh_obj("Petal%d" % k, bm, YEL, root)
    tipbm = bmesh.new()
    bmesh.ops.create_uvsphere(tipbm, u_segments=8, v_segments=6, radius=0.006)
    tf(tipbm, Matrix.Rotation(ang, 4, "Z") @ Matrix.Translation((L, 0, 0.006)))
    mesh_obj("PetalTip%d" % k, tipbm, BRN, root)
stub = lathe([(0.012, 0.0), (0.016, 0.02), (0.01, 0.045), (0.006, 0.06)], 12)
tf(stub, Matrix.Rotation(math.radians(-60), 4, "Y"))
mesh_obj("Stub", stub, YEL, root)
st = cylinder(0.005, 0.02, 0.0, 8)
tf(st, Matrix.Translation((-0.045, 0, 0.03)) @ Matrix.Rotation(math.radians(-60), 4, "Y"))
mesh_obj("StubEnd", st, BRN, root)

# ---------- ogrizak jabuke ----------
root = item("apple_core")
prof = [(0.0, 0.0), (0.022, 0.004), (0.03, 0.014), (0.016, 0.03), (0.013, 0.045), (0.016, 0.06), (0.03, 0.074), (0.024, 0.084), (0.0, 0.088)]
bm = lathe(prof, 20)
for v in bm.verts:
    n = 1 + 0.08 * math.sin(v.co.z * 260 + math.atan2(v.co.y, v.co.x) * 3)
    v.co.x *= n; v.co.y *= n
mesh_obj("Flesh", bm, mat("AppleFlesh", (0.93, 0.85, 0.62), 0.7), root)
for z0, z1 in [(0.0, 0.01), (0.076, 0.086)]:
    cap = lathe([(0.026, z0), (0.031, (z0 + z1) / 2), (0.022, z1)], 20)
    mesh_obj("Skin", cap, mat("AppleRed", (0.65, 0.05, 0.05), 0.45), root)
stem = cylinder(0.0025, 0.022, 0.086, 6)
mesh_obj("Stem", stem, mat("Stem", (0.25, 0.15, 0.07), 0.8), root)
for k in range(3):
    seed_bm = bmesh.new()
    bmesh.ops.create_uvsphere(seed_bm, u_segments=6, v_segments=4, radius=0.004)
    a = k * 2.1
    tf(seed_bm, Matrix.Translation((math.cos(a) * 0.013, math.sin(a) * 0.013, 0.045)) @ Matrix.Diagonal((1, 1, 1.8, 1)))
    mesh_obj("Seed%d" % k, seed_bm, mat("Seed", (0.12, 0.06, 0.02), 0.5), root)
for c in root.children:   # lezi na boku
    c.data.transform(Matrix.Translation((0, 0, 0.028)) @ ROT_Y90 @ Matrix.Translation((0, 0, -0.044)))

# ---------- plasticna flasa ----------
root = item("bottle")
prof = [(0.0, 0.0), (0.03, 0.002), (0.032, 0.02), (0.031, 0.15), (0.028, 0.17), (0.014, 0.2), (0.012, 0.215)]
bm = lathe(prof)
for v in bm.verts:   # malo zgnjecena
    v.co.y *= 0.8 + 0.2 * math.cos(v.co.z * 30)
mesh_obj("Plastic", bm, mat("Plastic", (0.55, 0.78, 0.9), 0.15), root)
mesh_obj("Label", lathe([(0.0325, 0.06), (0.0325, 0.12)]), mat("Label", (0.1, 0.35, 0.85), 0.5), root)
mesh_obj("Cap", cylinder(0.0135, 0.014, 0.214, 16), mat("CapWhite", (0.95, 0.95, 0.95), 0.5), root)
for c in root.children:
    c.data.transform(Matrix.Translation((0, 0, 0.03)) @ ROT_Y90 @ Matrix.Translation((0, 0, -0.11)))

# ---------- papirnata casa s poklopcem ----------
root = item("cup")
bm = lathe([(0.0, 0.0), (0.03, 0.0), (0.042, 0.13)], 20)
mesh_obj("Paper", bm, mat("CupWhite", (0.93, 0.93, 0.9), 0.7), root)
mesh_obj("CupBand", lathe([(0.0365, 0.05), (0.0395, 0.09)], 20), mat("CupRed", (0.75, 0.06, 0.08), 0.6), root)
mesh_obj("Lid", lathe([(0.044, 0.128), (0.045, 0.136), (0.03, 0.142), (0.0, 0.142)], 20), mat("Lid", (0.15, 0.15, 0.16), 0.4), root)
straw = cylinder(0.003, 0.09, 0.13, 8)
tf(straw, Matrix.Translation((0.01, 0, 0)) @ Matrix.Rotation(math.radians(10), 4, "Y"))
mesh_obj("Straw", straw, mat("Straw", (0.95, 0.3, 0.3), 0.5), root)
for c in root.children:
    c.data.transform(Matrix.Translation((0, 0, 0.037)) @ ROT_Y90 @ Matrix.Translation((0, 0, -0.07)))

# ---------- kesica cipsa ----------
def chips(name, color):
    root = item(name)
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    bmesh.ops.subdivide_edges(bm, edges=bm.edges[:], cuts=6, use_grid_fill=True)
    for v in bm.verts:
        x, y, z = v.co
        # jastuk: debljina pada prema rubovima, krajevi stisnuti
        pinch = (1 - (2 * x) ** 8)
        v.co = Vector((x * 0.16, y * 0.11 * (0.9 + 0.1 * pinch), z * 0.05 * pinch * (1 - (2 * y) ** 6) + 0.012))
        v.co.z += 0.004 * math.sin(x * 60) * math.sin(y * 40)
    mesh_obj(name + "Bag", bm, mat(name + "Foil", color, 0.25, 0.5), root)
    for s in (-1, 1):
        cr = bmesh.new()
        bmesh.ops.create_cube(cr, size=1.0)
        tf(cr, Matrix.Translation((s * 0.083, 0, 0.012)) @ Matrix.Diagonal((0.014, 0.112, 0.004, 1)))
        mesh_obj(name + "Crimp", cr, mat("Silver2", (0.7, 0.7, 0.72), 0.3, 0.8), root, smooth=False)


chips("chips_orange", (0.95, 0.45, 0.05))
chips("chips_purple", (0.4, 0.1, 0.55))

# ---------- zguzvani papir ----------
root = item("paper_ball")
bm = bmesh.new()
bmesh.ops.create_icosphere(bm, subdivisions=2, radius=0.04)
for v in bm.verts:
    v.co *= 0.75 + 0.35 * random.random()
    v.co.z = v.co.z * 0.85 + 0.034
mesh_obj("Paper", bm, mat("PaperWhite", (0.9, 0.9, 0.86), 0.9), root, smooth=False)

# ---------- export: svaki komad posebno ----------
for name, root in items.items():
    for o in bpy.context.selected_objects:
        o.select_set(False)
    root.select_set(True)
    for c in root.children_recursive:
        c.select_set(True)
    bpy.ops.export_scene.fbx(
        filepath=os.path.join(out_dir, name + ".fbx"), use_selection=True, use_mesh_modifiers=True,
        apply_scale_options="FBX_SCALE_ALL", axis_forward="-Z", axis_up="Y",
        bake_space_transform=True, object_types={"EMPTY", "MESH"}, add_leaf_bones=False,
        mesh_smooth_type="FACE",
    )

# ---------- pregled: sve u red ----------
for i, (name, root) in enumerate(items.items()):
    root.location = ((i % 5) * 0.3 - 0.6, (i // 5) * 0.32, 0)
    root.rotation_euler = (0, 0, random.uniform(-0.6, 0.6))

gbm = bmesh.new()
bmesh.ops.create_grid(gbm, x_segments=1, y_segments=1, size=3)
mesh_obj("Ground", gbm, mat("Asphalt", (0.22, 0.22, 0.23), 0.9), None)

cam_d = bpy.data.cameras.new("cam")
cam_d.lens = 45
cam = bpy.data.objects.new("cam", cam_d)
scn.collection.objects.link(cam)
cam.location = (0.0, -1.25, 0.95)
tgt = bpy.data.objects.new("tgt", None)
scn.collection.objects.link(tgt)
tgt.location = (0, 0.16, 0.02)
c = cam.constraints.new("TRACK_TO")
c.target = tgt; c.track_axis = "TRACK_NEGATIVE_Z"; c.up_axis = "UP_Y"
scn.camera = cam

sun_d = bpy.data.lights.new("sun", "SUN")
sun_d.energy = 3.0
sun = bpy.data.objects.new("sun", sun_d)
sun.rotation_euler = (math.radians(45), math.radians(15), math.radians(-30))
scn.collection.objects.link(sun)
world = bpy.data.worlds.new("w")
world.use_nodes = True
world.node_tree.nodes["Background"].inputs[0].default_value = (0.6, 0.7, 0.85, 1)
world.node_tree.nodes["Background"].inputs[1].default_value = 0.7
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
print("done", list(items))

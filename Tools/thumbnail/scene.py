# scena za thumbnailove. argumenti: -- <mode discord|banner> <out.png> <engine EEVEE|CYCLES> <scale %>
import bpy, math, sys, os, random, bmesh
from mathutils import Vector, Matrix
args = sys.argv[sys.argv.index("--") + 1:]
mode, out_png, engine, pct = args[0], args[1], args[2], int(args[3])
random.seed(5)
import time; T0 = time.time()
def lap(x): print('T', x, round(time.time() - T0, 1), flush=True)
OUT = "/mnt/user-data/outputs"; CARS = "/mnt/user-data/uploads/Peracina/Assets/Resources/Cars"
COLORMAP = CARS + "/Textures/colormap.png"
bpy.ops.wm.read_factory_settings(use_empty=True)
scn = bpy.context.scene

def mat(name, rgb, rough=0.6, metal=0.0, emit=0.0, alpha=1.0):
    m = bpy.data.materials.new(name); m.use_nodes = True
    b = m.node_tree.nodes["Principled BSDF"]
    b.inputs["Base Color"].default_value = (*rgb, 1); b.inputs["Roughness"].default_value = rough; b.inputs["Metallic"].default_value = metal
    if emit: b.inputs["Emission Color"].default_value = (*rgb, 1); b.inputs["Emission Strength"].default_value = emit
    if alpha < 1: b.inputs["Alpha"].default_value = alpha; m.blend_method = "BLEND" if hasattr(m, "blend_method") else None
    return m

def boxo(x0, x1, y0, y1, z0, z1, m):
    bm = bmesh.new(); bmesh.ops.create_cube(bm, size=1)
    for v in bm.verts:
        v.co.x = x0 + (v.co.x + .5) * (x1 - x0); v.co.y = y0 + (v.co.y + .5) * (y1 - y0); v.co.z = z0 + (v.co.z + .5) * (z1 - z0)
    me = bpy.data.meshes.new("b"); bm.to_mesh(me); bm.free()
    o = bpy.data.objects.new("b", me); scn.collection.objects.link(o); o.data.materials.append(m); return o

def cyl(x, y, z0, z1, r, m, seg=16):
    bm = bmesh.new(); bmesh.ops.create_cone(bm, cap_ends=True, segments=seg, radius1=r, radius2=r, depth=z1 - z0)
    for v in bm.verts: v.co += Vector((x, y, (z0 + z1) / 2))
    me = bpy.data.meshes.new("c"); bm.to_mesh(me); bm.free()
    o = bpy.data.objects.new("c", me); scn.collection.objects.link(o); o.data.materials.append(m)
    for p in me.polygons: p.use_smooth = True
    return o

def imp(path, loc, rot_z=0.0, size=None, by="len"):
    before = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=path)
    new = [o for o in bpy.data.objects if o not in before]
    for o in new:
        if o.type == "MESH":
            for ms in o.data.materials:
                if ms and ms.use_nodes:
                    for nd in ms.node_tree.nodes:
                        if nd.type == "TEX_IMAGE" and nd.image and "colormap" in nd.image.name.lower():
                            nd.image.filepath = COLORMAP; nd.image.reload()
    holder = bpy.data.objects.new("holder", None); scn.collection.objects.link(holder)
    for r in [o for o in new if o.parent is None]: r.parent = holder
    bpy.context.view_layer.update()
    if size:
        pts = [o.matrix_world @ Vector(c) for o in new if o.type == "MESH" for c in o.bound_box]
        mn = Vector((min(p.x for p in pts), min(p.y for p in pts), min(p.z for p in pts)))
        mx = Vector((max(p.x for p in pts), max(p.y for p in pts), max(p.z for p in pts)))
        ext = (mx - mn)
        cur = max(ext.x, ext.y) if by == "len" else ext.z
        s = size / max(cur, 1e-4)
        holder.scale = (s, s, s)
        holder.location = Vector(loc) - Vector(((mn.x + mx.x) / 2 * s, (mn.y + mx.y) / 2 * s, mn.z * s))
        # okret oko sredine: stavi u drugi holder
        h2 = bpy.data.objects.new("h2", None); scn.collection.objects.link(h2)
        h2.location = Vector(loc); holder.parent = h2; holder.location = holder.location - Vector(loc)
        h2.rotation_euler = (0, 0, rot_z)
        return h2, new
    holder.location = Vector(loc); holder.rotation_euler = (0, 0, rot_z)
    return holder, new

# ---------- tlo ----------
grass = boxo(-200, 200, -200, 200, -0.08, -0.02, mat("Grass", (0.2, 0.33, 0.12), 0.9))
bpy.ops.mesh.primitive_plane_add(size=1, location=(0, 0, 0))
lot = bpy.context.active_object; lot.scale = (80, 60, 1)
lm = bpy.data.materials.new("Lot"); lm.use_nodes = True; nt = lm.node_tree; b = nt.nodes["Principled BSDF"]
ta = nt.nodes.new("ShaderNodeTexImage"); ta.image = bpy.data.images.load("/home/claude/thumb/lot_albedo.png")
tr = nt.nodes.new("ShaderNodeTexImage"); tr.image = bpy.data.images.load("/home/claude/thumb/lot_rough.png"); tr.image.colorspace_settings.name = "Non-Color"
tm = nt.nodes.new("ShaderNodeTexImage"); tm.image = bpy.data.images.load("/home/claude/thumb/lot_mud.png"); tm.image.colorspace_settings.name = "Non-Color"
nt.links.new(ta.outputs["Color"], b.inputs["Base Color"]); nt.links.new(tr.outputs["Color"], b.inputs["Roughness"])
bump = nt.nodes.new("ShaderNodeBump"); bump.inputs["Strength"].default_value = 0.35
noi = nt.nodes.new("ShaderNodeTexNoise"); noi.inputs["Scale"].default_value = 120
mul = nt.nodes.new("ShaderNodeMath"); mul.operation = "MULTIPLY"
nt.links.new(noi.outputs["Fac"], mul.inputs[0]); nt.links.new(tm.outputs["Color"], mul.inputs[1])
nt.links.new(mul.outputs[0], bump.inputs["Height"]); nt.links.new(bump.outputs["Normal"], b.inputs["Normal"])
lot.data.materials.append(lm)

lap('prodavnica ------')
# ---------- prodavnica ----------
store, sobjs = imp(OUT + "/TikkitStore.fbx", (0, 34, 0))
GLOW = {"GlowGreen": ((0.25, 1, 0.32), 14), "GlowWhite": ((1, 1, 0.97), 6), "GlowInterior": ((0.95, 0.93, 0.88), 1.6),
        "GlowFloor": ((0.72, 0.72, 0.7), 1.0), "GlowShelf": ((0.82, 0.84, 0.86), 1.1)}
for ms in bpy.data.materials:
    key = ms.name.split(".")[0]
    if key.startswith("Glow") and ms.use_nodes:
        bs = ms.node_tree.nodes.get("Principled BSDF")
        if not bs: continue
        col, st = GLOW.get(key, (tuple(bs.inputs["Base Color"].default_value)[:3], 1.4))
        bs.inputs["Emission Color"].default_value = (*col, 1); bs.inputs["Emission Strength"].default_value = st

lap('zid ----------')
# ---------- zid ----------
conc = mat("Concrete", (0.58, 0.58, 0.56), 0.85)
for (x0, x1, y0, y1) in [(-40.4, -40, -30.8, 34), (40, 40.4, -30.8, 34), (-40.4, 40.4, -30.8, -30.4), (-40.4, -35, 34, 34.4), (35, 40.4, 34, 34.4)]:
    boxo(x0, x1, y0, y1, 0, 3, conc)
    boxo(x0 - 0.06, x1 + 0.06, y0 - 0.06, y1 + 0.06, 3, 3.12, mat("Cap", (0.66, 0.66, 0.64), 0.8))
# blato na zidu (mrlje)
wmud = mat("WallMud", (0.4, 0.28, 0.14), 0.7)
for k in range(40):
    side = random.choice([-1, 1]); y = random.uniform(-28, 30); h = random.uniform(0.6, 2.2); w = random.uniform(1.2, 4)
    boxo(side * 39.98 - 0.01, side * 39.98 + 0.01, y - w / 2, y + w / 2, 0.05, h, wmud)

# ---------- lampe ----------
lgrey = mat("Lamp", (0.4, 0.42, 0.45), 0.5, 0.3); lhead = mat("LampHead", (0.95, 0.93, 0.8), 0.4, 0, 2)
for y in (-19, -2, 15):
    for x in (-30, -15, 0, 15, 30):
        if x == 0: continue   # ne zaklanja natpis i ulaz
        cyl(x, y, 0, 8, 0.13, lgrey); boxo(x - 1.6, x + 1.6, y - 0.12, y + 0.12, 7.9, 8.08, lgrey)
        for dx in (-1.4, 1.4): boxo(x + dx - 0.45, x + dx + 0.45, y - 0.25, y + 0.25, 7.75, 7.9, lhead)

lap('parkirani auti --')
# ---------- parkirani auti ----------
rows = [-21.5, -16.5, -4.5, 0.5, 12.5, 17.5]
models = ["sedan", "suv", "taxi", "van", "sedan-sports"]
for r_i, ry in enumerate(rows):
    for k in range(24):
        x = -36 + 1.5 + 3 * k
        if random.random() > 0.33: continue
        if ry < 5 and -16 < x < 18: continue           # sredina otvorena, da se vidi blato i mlaz
        if ry < -10 and x > 18 and mode == 'banner': continue
        nose = 1 if r_i % 2 == 0 else -1               # gleda prema svojoj traci
        imp(CARS + "/" + random.choice(models) + ".fbx", (x, ry, 0), rot_z=(0 if nose < 0 else math.pi) + random.uniform(-0.05, 0.05), size=4.2)

lap('kamion za smece i')
# ---------- kamion za smece istresa ----------
imp(CARS + "/garbage-truck.fbx", (-13.5, 3.0, 0), rot_z=math.radians(-25), size=8.5)
for k in range(10):
    imp(OUT + "/Bags/" + random.choice(["bag_black", "bag_green", "bag_white"]) + ".fbx", (-11 + random.uniform(-3.5, 3.5), -2 + random.uniform(-3, 3), 0), rot_z=random.uniform(0, 6.28), size=1.0, by="h")
trash = [f[:-4] for f in os.listdir(OUT + "/Trash") if f.endswith(".fbx")]
for k in range(28):
    x = random.uniform(-14, 12); y = random.uniform(-12, 2)
    imp(OUT + "/Trash/" + random.choice(trash) + ".fbx", (x, y, 0), rot_z=random.uniform(0, 6.28), size=random.uniform(0.3, 0.5))
for k in range(4):
    imp(OUT + "/Bags/" + random.choice(["bag_black", "bag_green", "bag_white"]) + ".fbx", (random.uniform(5, 13), random.uniform(-9, -3), 0), rot_z=random.uniform(0, 6.28), size=1.0, by="h")
imp(OUT + "/Robots/robot_tikkit.fbx", (-3.2, -9.5, 0), rot_z=0.6, size=0.9)
imp(OUT + "/Robots/robot_white.fbx", (9.5, -6.5, 0), rot_z=2.0, size=0.9)
imp(OUT + "/Cart.fbx", (-17, 26.5, 0), rot_z=0.5, size=1.03, by="h")
imp(OUT + "/Cart.fbx", (14, -11, 0), rot_z=2.2, size=1.03, by="h")
for x in (-10, -8, 8, 10): imp(CARS + "/cone.fbx", (x, 26.5, 0), rot_z=random.uniform(0, 6), size=0.7, by="h")

lap('kamera ----------')
# ---------- kamera ----------
if mode == "discord":
    cam_loc, look, lens, rx, ry_ = Vector((3.6, -16.5, 2.5)), Vector((-0.5, 34, 6.5)), 19, 1920, 1080
else:
    cam_loc, look, lens, rx, ry_ = Vector((5.5, -22.0, 2.4)), Vector((13.0, 34, 4.6)), 17, 2400, 600
cam = bpy.data.objects.new("cam", bpy.data.cameras.new("c")); cam.data.lens = lens; scn.collection.objects.link(cam)
cam.location = cam_loc
cam.rotation_euler = (look - cam_loc).to_track_quat("-Z", "Y").to_euler()
scn.camera = cam
bpy.context.view_layer.update()
cr = cam.matrix_world.to_3x3()
right, up, fwd = cr @ Vector((1, 0, 0)), cr @ Vector((0, 1, 0)), cr @ Vector((0, 0, -1))

# ---------- perac u rukama + mlaz ----------
impact = Vector((2.6, -5.4, 0))
gun, gobjs = imp(OUT + "/WasherGun.fbx", (0, 0, 0))
gun.scale = (0.8, 0.8, 0.8)
bpy.context.view_layer.update()
gp = cam_loc + right * 0.42 - up * 0.36 + fwd * 0.8 if mode == 'discord' else cam_loc + right * 0.06 - up * 0.2 + fwd * 1.0
d = (impact - gp).normalized()
gun.location = gp
gun.rotation_euler = d.to_track_quat("-Y", "Z").to_euler()
bpy.context.view_layer.update()
tip = next((o for o in gobjs if o.name.startswith("Tip")), None)
tipw = tip.matrix_world.translation.copy() if tip else gp + d * 0.9

def cone(a, bpt, r0, r1, m, seg=24):
    L = (bpt - a).length
    bm = bmesh.new(); bmesh.ops.create_cone(bm, cap_ends=False, segments=seg, radius1=r0, radius2=r1, depth=L)
    me = bpy.data.meshes.new("jet"); bm.to_mesh(me); bm.free()
    o = bpy.data.objects.new("jet", me); scn.collection.objects.link(o); o.data.materials.append(m)
    q = (bpt - a).normalized().to_track_quat("Z", "Y")
    o.matrix_world = Matrix.Translation((a + bpt) / 2) @ q.to_matrix().to_4x4()
    for p in me.polygons: p.use_smooth = True
    return o

def glassy(name, rgb, emit, alpha):
    m = bpy.data.materials.new(name); m.use_nodes = True; t = m.node_tree
    bs = t.nodes["Principled BSDF"]; bs.inputs["Base Color"].default_value = (*rgb, 1)
    bs.inputs["Emission Color"].default_value = (*rgb, 1); bs.inputs["Emission Strength"].default_value = emit
    bs.inputs["Alpha"].default_value = alpha
    try: m.surface_render_method = "BLENDED"
    except Exception: pass
    return m
core = glassy("JetCore", (0.88, 0.96, 1.0), 4.0, 0.9)
mist = glassy("JetMist", (0.8, 0.92, 1.0), 1.5, 0.22)
cone(tipw, impact + Vector((0, 0, 0.02)), 0.012, 0.16, core)
cone(tipw, impact + Vector((0, 0, 0.05)), 0.04, 0.6, mist)
# kapljice i prskanje oko udarca
drop = glassy("Drop", (0.9, 0.97, 1.0), 3.0, 0.85)
back = (cam_loc - impact); back.z = 0; back.normalize()
for k in range(160):
    a = random.uniform(0, 6.28); r = random.uniform(0.1, 1.6) ** 1.3
    p = impact + Vector((math.cos(a) * r, math.sin(a) * r, 0)) + back * random.uniform(0, 1.2) + Vector((0, 0, random.uniform(0.02, 1.1) * (1.4 - r / 1.6)))
    bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=1, radius=random.uniform(0.012, 0.035), location=p)
    bpy.context.active_object.data.materials.append(drop)
for k in range(14):
    p = impact + Vector((random.uniform(-0.8, 0.8), random.uniform(-0.8, 0.8), random.uniform(0.1, 0.7))) + back * 0.4
    bpy.ops.mesh.primitive_uv_sphere_add(radius=random.uniform(0.35, 0.8), location=p)
    bpy.context.active_object.data.materials.append(glassy("Spray", (0.92, 0.97, 1.0), 0.6, 0.1))

lap('svjetlo i nebo --')
# ---------- svjetlo i nebo ----------
sun = bpy.data.objects.new("sun", bpy.data.lights.new("sun", "SUN")); sun.data.energy = 5.5; sun.data.color = (1.0, 0.93, 0.82); sun.data.angle = math.radians(2)
sun.rotation_euler = (math.radians(48), math.radians(12), math.radians(-150)); scn.collection.objects.link(sun)
w = bpy.data.worlds.new("w"); w.use_nodes = True; scn.world = w
wt = w.node_tree
tc = wt.nodes.new("ShaderNodeTexCoord"); sp = wt.nodes.new("ShaderNodeSeparateXYZ")
wt.links.new(tc.outputs["Generated"], sp.inputs[0])
ramp = wt.nodes.new("ShaderNodeValToRGB")
ramp.color_ramp.elements[0].position = 0.0; ramp.color_ramp.elements[0].color = (0.85, 0.93, 1.0, 1)
ramp.color_ramp.elements[1].position = 0.45; ramp.color_ramp.elements[1].color = (0.05, 0.3, 0.88, 1)
wt.links.new(sp.outputs["Z"], ramp.inputs["Fac"])
wt.links.new(ramp.outputs["Color"], wt.nodes["Background"].inputs[0])
wt.nodes["Background"].inputs[1].default_value = 1.0

scn.render.resolution_x, scn.render.resolution_y = rx, ry_
scn.render.resolution_percentage = pct
scn.view_settings.view_transform = "AgX"
try: scn.view_settings.look = "AgX - Punchy"
except Exception: pass
if engine == "CYCLES":
    scn.render.engine = "CYCLES"; scn.cycles.device = "CPU"; scn.cycles.samples = int(os.environ.get('SAMPLES', '40')); scn.cycles.use_denoising = True
    scn.cycles.max_bounces = 4
else:
    scn.render.engine = "BLENDER_EEVEE"
lap('built')
bpy.ops.wm.save_as_mainfile(filepath='/home/claude/thumb/scene_'+mode+'.blend')
scn.render.filepath = out_png
bpy.ops.render.render(write_still=True)
lap("rendered")

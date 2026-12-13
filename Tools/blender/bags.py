# Blender: vrece za smece (crna, zelena, bijela s crvenom vezicom). dno na z=0, visina ~0.6 m
import bpy, bmesh, math, sys, os, random
from mathutils import Vector, Matrix, noise

out_dir = sys.argv[sys.argv.index("--") + 1]
out_png = sys.argv[sys.argv.index("--") + 2]
os.makedirs(out_dir, exist_ok=True)

bpy.ops.wm.read_factory_settings(use_empty=True)
scn = bpy.context.scene


def mat(name, rgb, rough=0.3, metal=0.0):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    b = m.node_tree.nodes["Principled BSDF"]
    b.inputs["Base Color"].default_value = (*rgb, 1)
    b.inputs["Roughness"].default_value = rough
    b.inputs["Metallic"].default_value = metal
    m.diffuse_color = (*rgb, 1)
    return m


def obj(name, bm, m, parent=None, smooth=True):
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    ob = bpy.data.objects.new(name, me)
    scn.collection.objects.link(ob)
    ob.data.materials.append(m)
    ob.parent = parent
    for p in me.polygons:
        p.use_smooth = smooth
    return ob


BAGS = {}


def bag(name, color, tie_color, seed, x):
    random.seed(seed)
    off = Vector((seed * 3.1, seed * 1.7, seed * 2.3))
    BAG = mat(name + "Plastic", color, 0.22)
    TIE = mat(name + "Tie", tie_color, 0.35)

    # tijelo: kugla, ravno dno, suzava se prema vratu, kvrgava (smece unutra)
    bm = bmesh.new()
    bmesh.ops.create_icosphere(bm, subdivisions=4, radius=1.0)
    for v in bm.verts:
        p = v.co.copy()
        z = p.z
        # oblik: sira dolje, uza gore
        w = 0.26 * (1.0 - 0.35 * max(0.0, z)) * (1.0 + 0.1 * (1 - abs(z)))
        lump = 1.0 + 0.16 * noise.noise(p * 2.2 + off) + 0.06 * noise.noise(p * 6.0 + off)
        nz = (z + 1) / 2 * 0.5   # 0..0.5 m
        v.co = Vector((p.x * w * lump, p.y * w * lump, nz))
        if v.co.z < 0.03:   # ravno dno
            v.co.z = 0.03 - (0.03 - v.co.z) * 0.15
    # nabori plastike: tanke okomite brazde
    for v in bm.verts:
        a = math.atan2(v.co.y, v.co.x)
        k = 1.0 - 0.025 * (0.5 + 0.5 * math.sin(a * 9 + v.co.z * 14 + seed))
        v.co.x *= k; v.co.y *= k
    body = obj(name, bm, BAG)

    # vrat: suzeni dio iznad tijela
    bm = bmesh.new()
    prof = [(0.06, 0.47), (0.035, 0.52), (0.028, 0.56), (0.045, 0.6)]
    segs = 16
    rings = []
    for r, z in prof:
        ring = []
        for k in range(segs):
            a = 2 * math.pi * k / segs
            rr = r * (1 + 0.25 * math.sin(a * 5 + seed))
            ring.append(bm.verts.new((math.cos(a) * rr, math.sin(a) * rr, z)))
        rings.append(ring)
    for ra, rb in zip(rings, rings[1:]):
        for k in range(segs):
            bm.faces.new((ra[k], ra[(k + 1) % segs], rb[(k + 1) % segs], rb[k]))
    bm.faces.new(rings[-1])
    neck = obj(name + "Neck", bm, BAG)
    neck.parent = body

    # cvor i dvije usi vezice
    bm = bmesh.new()
    bmesh.ops.create_uvsphere(bm, u_segments=10, v_segments=8, radius=0.035)
    bmesh.ops.transform(bm, matrix=Matrix.Translation((0, 0, 0.545)), verts=bm.verts)
    for s in (-1, 1):
        ear = bmesh.new()
        bmesh.ops.create_uvsphere(ear, u_segments=8, v_segments=6, radius=1.0)
        bmesh.ops.transform(ear, matrix=Matrix.Translation((s * 0.06, 0, 0.6)) @ Matrix.Rotation(math.radians(s * 35), 4, "Y") @ Matrix.Diagonal((0.05, 0.018, 0.03, 1)), verts=ear.verts)
        tmp = bpy.data.meshes.new("tmp")
        ear.to_mesh(tmp)
        ear.free()
        bm.from_mesh(tmp)
        bpy.data.meshes.remove(tmp)
    knot = obj(name + "Tie", bm, TIE)
    knot.parent = body

    body.location = (x, 0, 0)
    body.rotation_euler = (0, 0, random.uniform(0, 6.28))
    BAGS[name] = body


bag("bag_black", (0.02, 0.02, 0.025), (0.03, 0.03, 0.035), 1, -0.7)
bag("bag_green", (0.05, 0.16, 0.07), (0.05, 0.16, 0.07), 2, 0.0)
bag("bag_white", (0.85, 0.86, 0.85), (0.75, 0.05, 0.05), 3, 0.7)

for name, ob in BAGS.items():
    loc, rot = ob.location.copy(), ob.rotation_euler.copy()
    ob.location = (0, 0, 0)
    ob.rotation_euler = (0, 0, 0)
    for o in bpy.context.selected_objects:
        o.select_set(False)
    ob.select_set(True)
    for c in ob.children_recursive:
        c.select_set(True)
    bpy.ops.export_scene.fbx(
        filepath=os.path.join(out_dir, name + ".fbx"), use_selection=True,
        apply_scale_options="FBX_SCALE_ALL", axis_forward="-Z", axis_up="Y",
        bake_space_transform=True, object_types={"MESH"}, add_leaf_bones=False,
        mesh_smooth_type="FACE",
    )
    ob.location, ob.rotation_euler = loc, rot

# pregled
g = bmesh.new()
bmesh.ops.create_grid(g, x_segments=1, y_segments=1, size=4)
obj("Ground", g, mat("Asphalt", (0.25, 0.25, 0.26), 0.9))
cam_d = bpy.data.cameras.new("cam")
cam_d.lens = 40
cam = bpy.data.objects.new("cam", cam_d)
scn.collection.objects.link(cam)
cam.location = (0.3, -2.6, 1.2)
tgt = bpy.data.objects.new("tgt", None)
scn.collection.objects.link(tgt)
tgt.location = (0, 0, 0.28)
c = cam.constraints.new("TRACK_TO")
c.target = tgt; c.track_axis = "TRACK_NEGATIVE_Z"; c.up_axis = "UP_Y"
scn.camera = cam
sun_d = bpy.data.lights.new("sun", "SUN")
sun_d.energy = 3.0
sun = bpy.data.objects.new("sun", sun_d)
sun.rotation_euler = (math.radians(40), math.radians(15), math.radians(-35))
scn.collection.objects.link(sun)
world = bpy.data.worlds.new("w")
world.use_nodes = True
world.node_tree.nodes["Background"].inputs[0].default_value = (0.6, 0.7, 0.85, 1)
world.node_tree.nodes["Background"].inputs[1].default_value = 0.8
scn.world = world
scn.view_settings.view_transform = "Standard"
scn.render.engine = "CYCLES"
scn.cycles.device = "CPU"
scn.cycles.samples = 40
scn.cycles.use_denoising = True
scn.render.resolution_x = 1100
scn.render.resolution_y = 560
scn.render.filepath = out_png
bpy.ops.render.render(write_still=True)
print("done")

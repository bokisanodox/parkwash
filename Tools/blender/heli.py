# Blender: teretni helikopter "TIKKIT". nos gleda prema -Y, gore +Z, metri.
# trup je glavni objekt (mesh, ne empty), rotori su zasebni meshovi "Rotor_Main" i "Rotor_Tail" s ishodistem u osovini
import bpy, bmesh, math, sys
from mathutils import Matrix, Vector

out_fbx = sys.argv[sys.argv.index("--") + 1]
out_png = sys.argv[sys.argv.index("--") + 2]
bpy.ops.wm.read_factory_settings(use_empty=True)
scn = bpy.context.scene


def mat(name, rgb, rough=0.45, metal=0.0):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    b = m.node_tree.nodes["Principled BSDF"]
    b.inputs["Base Color"].default_value = (*rgb, 1)
    b.inputs["Roughness"].default_value = rough
    b.inputs["Metallic"].default_value = metal
    m.diffuse_color = (*rgb, 1)
    return m


ORANGE = mat("Orange", (0.95, 0.45, 0.05), 0.35)
WHITE = mat("White", (0.92, 0.92, 0.9), 0.4)
DARK = mat("Dark", (0.08, 0.08, 0.09), 0.5)
GREY = mat("Grey", (0.35, 0.36, 0.38), 0.4, 0.5)
GLASS = mat("Glass", (0.05, 0.12, 0.18), 0.05, 0.3)
BLUE = mat("Blue", (0.03, 0.25, 0.68), 0.4)


def to_obj(name, bm, m, parent=None, smooth=True, loc=(0, 0, 0)):
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    ob = bpy.data.objects.new(name, me)
    scn.collection.objects.link(ob)
    ob.data.materials.append(m)
    ob.location = loc
    if parent is not None:
        ob.parent = parent
    for p in me.polygons:
        p.use_smooth = smooth
    return ob


def sphere(sx, sy, sz, loc, seg=32):
    bm = bmesh.new()
    bmesh.ops.create_uvsphere(bm, u_segments=seg, v_segments=seg // 2, radius=1.0)
    bmesh.ops.transform(bm, matrix=Matrix.Translation(loc) @ Matrix.Diagonal((sx, sy, sz, 1)), verts=bm.verts)
    return bm


def box(sx, sy, sz, loc, rot=None):
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    m = Matrix.Translation(loc)
    if rot is not None:
        m = m @ rot
    bmesh.ops.transform(bm, matrix=m @ Matrix.Diagonal((sx, sy, sz, 1)), verts=bm.verts)
    return bm


def cyl(r1, r2, length, loc, rot, seg=24):
    bm = bmesh.new()
    bmesh.ops.create_cone(bm, cap_ends=True, segments=seg, radius1=r1, radius2=r2, depth=length)
    bmesh.ops.transform(bm, matrix=Matrix.Translation(loc) @ rot, verts=bm.verts)
    return bm


def merge(*bms):
    out = bmesh.new()
    for b in bms:
        tmp = bpy.data.meshes.new("tmp")
        b.to_mesh(tmp)
        b.free()
        out.from_mesh(tmp)
        bpy.data.meshes.remove(tmp)
    return out


ROT_Y = Matrix.Rotation(math.radians(90), 4, "X")   # os cilindra (z) -> y
ROT_X = Matrix.Rotation(math.radians(90), 4, "Y")   # os cilindra (z) -> x

# trup (glavni objekt)
body = to_obj("Helicopter", sphere(1.7, 4.4, 1.6, (0, -0.4, 2.3)), ORANGE)
to_obj("Belly", sphere(1.6, 4.0, 0.9, (0, -0.2, 1.55)), WHITE, body)
to_obj("Cockpit", sphere(1.35, 1.6, 1.05, (0, -3.3, 2.55)), GLASS, body)
to_obj("Engine", box(1.3, 2.8, 0.8, (0, 0.4, 3.85)), GREY, body, smooth=False)
to_obj("Intake", box(1.0, 0.4, 0.5, (0, -1.0, 3.9)), DARK, body, smooth=False)
to_obj("Mast", cyl(0.18, 0.18, 0.7, (0, 0, 4.55), Matrix.Identity(4), 16), DARK, body)
to_obj("TailBoom", cyl(0.65, 0.28, 6.6, (0, 6.6, 2.75), ROT_Y), ORANGE, body)
to_obj("Fin", box(0.16, 1.3, 2.0, (0, 9.7, 3.7), Matrix.Rotation(math.radians(-15), 4, "X")), ORANGE, body, smooth=False)
to_obj("Stabilizer", box(2.8, 0.7, 0.1, (0, 9.0, 2.9)), ORANGE, body, smooth=False)
to_obj("Stripe", sphere(1.72, 4.0, 0.22, (0, -0.2, 2.15)), BLUE, body)
to_obj("CargoDoor", box(1.6, 2.6, 0.1, (0, 0.2, 0.75)), DARK, body, smooth=False)
# skije
for s in (-1, 1):
    to_obj("Skid%d" % s, cyl(0.1, 0.1, 5.2, (s * 1.45, -0.4, 0.12), ROT_Y, 12), DARK, body)
    for y in (-1.9, 1.2):
        to_obj("Strut%d%d" % (s, int(y)), box(0.12, 0.12, 1.3, (s * 1.2, y, 0.75), Matrix.Rotation(math.radians(s * 20), 4, "Y")), DARK, body, smooth=False)

# natpis TIKKIT na oba boka
for s in (-1, 1):
    cu = bpy.data.curves.new("Logo", "FONT")
    cu.body = "TIKKIT"
    cu.size = 0.85
    cu.extrude = 0.04
    cu.align_x = "CENTER"
    cu.align_y = "CENTER"
    ob = bpy.data.objects.new("Logo%d" % s, cu)
    scn.collection.objects.link(ob)
    ob.location = (s * 1.66, 0.4, 2.75)
    ob.rotation_euler = (math.radians(90), 0, math.radians(90 if s > 0 else -90))
    bpy.context.view_layer.objects.active = ob
    for o in bpy.context.selected_objects:
        o.select_set(False)
    ob.select_set(True)
    bpy.ops.object.convert(target="MESH")
    ob = bpy.context.view_layer.objects.active
    ob.data.materials.clear()
    ob.data.materials.append(WHITE)
    mw = ob.matrix_world.copy()
    ob.parent = body
    ob.matrix_world = mw

# glavni rotor: 4 lopatice, ishodiste u osovini
blades = [box(0.32, 5.8, 0.06, (0, 2.95, 0), Matrix.Rotation(math.radians(a), 4, "Z") ) for a in ()]
rot_parts = [cyl(0.32, 0.32, 0.3, (0, 0, 0), Matrix.Identity(4), 16)]
for a in (0, 90, 180, 270):
    r = Matrix.Rotation(math.radians(a), 4, "Z")
    rot_parts.append(box(0.34, 5.6, 0.06, (0, 0, 0.05), r @ Matrix.Translation((0, 2.9, 0))))
main = to_obj("Rotor_Main", merge(*rot_parts), DARK, body, smooth=False, loc=(0, 0, 4.95))

# repni rotor: 2 lopatice u ravnini Y-Z, vrti se oko X
tail_parts = [cyl(0.14, 0.14, 0.2, (0, 0, 0), ROT_X, 12)]
for a in (0, 180):
    r = Matrix.Rotation(math.radians(a), 4, "X")
    tail_parts.append(box(0.05, 0.2, 1.0, (0.08, 0, 0), r @ Matrix.Translation((0, 0, 0.5))))
tail = to_obj("Rotor_Tail", merge(*tail_parts), DARK, body, smooth=False, loc=(0.25, 9.8, 3.9))

front = bpy.data.objects.new("Front", None)
scn.collection.objects.link(front)
front.parent = body
front.location = (0, -12, 2)

bpy.ops.object.select_all(action="SELECT")
bpy.ops.export_scene.fbx(
    filepath=out_fbx, use_selection=False, use_mesh_modifiers=True,
    apply_scale_options="FBX_SCALE_ALL", axis_forward="-Z", axis_up="Y",
    bake_space_transform=True, object_types={"EMPTY", "MESH"}, add_leaf_bones=False,
    mesh_smooth_type="FACE",
)

# pregled
g = box(60, 60, 0.02, (0, 0, -0.01))
to_obj("Ground", g, mat("Asphalt", (0.3, 0.3, 0.31), 0.9), smooth=False)
cam_d = bpy.data.cameras.new("cam")
cam_d.lens = 35
cam = bpy.data.objects.new("cam", cam_d)
scn.collection.objects.link(cam)
cam.location = (-14, -13, 8)
tgt = bpy.data.objects.new("tgt", None)
scn.collection.objects.link(tgt)
tgt.location = (0, 2, 2.6)
c = cam.constraints.new("TRACK_TO"); c.target = tgt; c.track_axis = "TRACK_NEGATIVE_Z"; c.up_axis = "UP_Y"
scn.camera = cam
sun_d = bpy.data.lights.new("sun", "SUN"); sun_d.energy = 3.2
sun = bpy.data.objects.new("sun", sun_d); sun.rotation_euler = (math.radians(40), math.radians(10), math.radians(-40))
scn.collection.objects.link(sun)
world = bpy.data.worlds.new("w"); world.use_nodes = True
world.node_tree.nodes["Background"].inputs[0].default_value = (0.6, 0.72, 0.9, 1)
world.node_tree.nodes["Background"].inputs[1].default_value = 0.8
scn.world = world
scn.view_settings.view_transform = "Standard"
scn.render.engine = "CYCLES"; scn.cycles.device = "CPU"; scn.cycles.samples = 40; scn.cycles.use_denoising = True
scn.render.resolution_x = 1280; scn.render.resolution_y = 720
scn.render.filepath = out_png
bpy.ops.render.render(write_still=True)
print("done")

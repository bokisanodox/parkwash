# preuzeti helikopter -> nas format: bez armature, rotori "Rotor_Main"/"Rotor_Tail" s ishodistem u osovini,
# neon zeleni TIKKIT na oba boka, Front marker. nos gleda prema -Y
import bpy, bmesh, math, sys
from mathutils import Vector, Matrix

src, out_fbx, out_png = sys.argv[sys.argv.index("--") + 1:][:3]
bpy.ops.wm.read_factory_settings(use_empty=True)
scn = bpy.context.scene
bpy.ops.import_scene.fbx(filepath=src)

# makni armature, zadrzi svjetske polozaje
for o in list(bpy.data.objects):
    if o.type == "MESH" and o.parent is not None:
        mw = o.matrix_world.copy()
        o.parent = None
        o.matrix_world = mw
for o in list(bpy.data.objects):
    if o.type != "MESH":
        bpy.data.objects.remove(o, do_unlink=True)
for a in list(bpy.data.actions):
    bpy.data.actions.remove(a)

body = bpy.data.objects["Base"]
rotor = bpy.data.objects["Heli"]
tail = bpy.data.objects["Tail"]

def apply_all(o):
    o.data.transform(o.matrix_world)
    o.matrix_world = Matrix.Identity(4)

def bbox(o):
    vs = [o.matrix_world @ v.co for v in o.data.vertices]
    mn = Vector((min(v.x for v in vs), min(v.y for v in vs), min(v.z for v in vs)))
    mx = Vector((max(v.x for v in vs), max(v.y for v in vs), max(v.z for v in vs)))
    return mn, mx

for o in (body, rotor, tail):
    o.animation_data_clear()
    apply_all(o)

# rotor: ishodiste u sredini glavine (sredina kruga lopatica, na visini glavine)
mn, mx = bbox(rotor)
hub = Vector(((mn.x + mx.x) / 2, (mn.y + mx.y) / 2, (mn.z + mx.z) / 2))
rotor.data.transform(Matrix.Translation(-hub)); rotor.location = hub
mn, mx = bbox(tail)
th = (mn + mx) / 2
tail.data.transform(Matrix.Translation(-th)); tail.location = th
rotor.name = "Rotor_Main"; rotor.data.name = "Rotor_Main"
tail.name = "Rotor_Tail"; tail.data.name = "Rotor_Tail"
body.name = "Helicopter"; body.data.name = "Helicopter"
rotor.parent = body; tail.parent = body
print("rotor hub", tuple(round(v, 2) for v in hub), "tail hub", tuple(round(v, 2) for v in th))

# gdje je bok trupa (za natpis): najsiri x u sredini kabine
vs = [v.co for v in body.data.vertices]
bmn, bmx = bbox(body)
print("body bb", tuple(round(v, 2) for v in bmn), tuple(round(v, 2) for v in bmx))
zmid = bmn.z + (bmx.z - bmn.z) * 0.55
band = [v for v in vs if abs(v.z - zmid) < 0.35 and -1.5 < v.y < 1.5]
side = max(abs(v.x) for v in band) if band else bmx.x
print("side x", round(side, 2), "zmid", round(zmid, 2))

neon = bpy.data.materials.new("Neon")
neon.use_nodes = True
b = neon.node_tree.nodes["Principled BSDF"]
b.inputs["Base Color"].default_value = (0.22, 1.0, 0.2, 1)
b.inputs["Emission Color"].default_value = (0.22, 1.0, 0.2, 1)
b.inputs["Emission Strength"].default_value = 2.0
neon.diffuse_color = (0.22, 1.0, 0.2, 1)

front = bpy.data.objects.new("Front", None)
scn.collection.objects.link(front)
front.parent = body
front.location = (0, bmn.y - 6, (bmn.z + bmx.z) / 2)

for im in bpy.data.images:
    im.filepath = "/home/claude/heli2/blend 32.png"
    im.name = "blend 32.png"
    im.reload()
    im.pack()   # ugradi u fbx
    print("image", im.name, im.filepath, im.size[:])

bpy.ops.object.select_all(action="SELECT")
bpy.ops.export_scene.fbx(
    filepath=out_fbx, use_selection=False, use_mesh_modifiers=True,
    apply_scale_options="FBX_SCALE_ALL", axis_forward="-Z", axis_up="Y",
    bake_space_transform=True, object_types={"EMPTY", "MESH"}, add_leaf_bones=False,
    mesh_smooth_type="FACE", path_mode="COPY", embed_textures=True, bake_anim=False,
)

# pregled
bpy.ops.mesh.primitive_plane_add(size=80, location=(0, 0, 0))
gm = bpy.data.materials.new("G"); gm.use_nodes = True
gm.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = (0.3, 0.3, 0.31, 1)
bpy.context.active_object.data.materials.append(gm)
cam_d = bpy.data.cameras.new("cam"); cam_d.lens = 32
cam = bpy.data.objects.new("cam", cam_d); scn.collection.objects.link(cam)
cam.location = (13, -11, 6.5)
tgt = bpy.data.objects.new("tgt", None); scn.collection.objects.link(tgt); tgt.location = (0, 1.0, 1.8)
c = cam.constraints.new("TRACK_TO"); c.target = tgt; c.track_axis = "TRACK_NEGATIVE_Z"; c.up_axis = "UP_Y"
scn.camera = cam
sd = bpy.data.lights.new("sun", "SUN"); sd.energy = 3.0
sun = bpy.data.objects.new("sun", sd); sun.rotation_euler = (math.radians(40), math.radians(10), math.radians(40))
scn.collection.objects.link(sun)
w = bpy.data.worlds.new("w"); w.use_nodes = True
w.node_tree.nodes["Background"].inputs[0].default_value = (0.6, 0.72, 0.9, 1)
w.node_tree.nodes["Background"].inputs[1].default_value = 0.8
scn.world = w
scn.view_settings.view_transform = "Standard"
scn.render.engine = "CYCLES"; scn.cycles.device = "CPU"; scn.cycles.samples = 40; scn.cycles.use_denoising = True
scn.render.resolution_x = 1280; scn.render.resolution_y = 720
scn.render.filepath = out_png
bpy.ops.render.render(write_still=True)
print("done")

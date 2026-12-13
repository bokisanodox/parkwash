# Kenney firetruck + vodeni top na krovu (Cannon_Turret se vrti oko svoje osi) + lampe SirenRed/SirenBlue
# nos gleda prema -Y. markeri: Front (ispred), Tip (vrh mlaznice kad je top u pocetnom polozaju)
import bpy, bmesh, math, sys
from mathutils import Vector, Matrix
out_fbx, out_png = sys.argv[sys.argv.index("--") + 1:][:2]
bpy.ops.wm.read_factory_settings(use_empty=True)
scn = bpy.context.scene
bpy.ops.import_scene.fbx(filepath="/mnt/user-data/uploads/Peracina/Assets/Resources/Cars/firetruck.fbx")
for im in bpy.data.images:
    im.filepath = "/mnt/user-data/uploads/Peracina/Assets/Resources/Cars/Textures/colormap.png"; im.name = "colormap.png"; im.reload(); im.pack()

meshes = [o for o in bpy.data.objects if o.type == "MESH"]
for o in meshes:
    m = o.matrix_world.copy(); o.parent = None; o.matrix_world = m
bpy.ops.object.select_all(action="DESELECT")
for o in meshes: o.select_set(True)
bpy.context.view_layer.objects.active = meshes[0]
bpy.ops.object.join()
body = bpy.context.view_layer.objects.active
body.name = "FireTruck"
bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
for o in list(bpy.data.objects):
    if o.type == "EMPTY": bpy.data.objects.remove(o)

dg = bpy.context.evaluated_depsgraph_get()
def roof(y, x=0.0):
    hit, loc, *_ = scn.ray_cast(dg, Vector((x, y, 5)), Vector((0, 0, -1)))
    return loc.z if hit else None
for y in (-1.2, -0.9, -0.5, 0, 0.3, 0.6, 1.0, 1.4):
    print("roof y", y, round(roof(y) or -1, 3), "x.55", round(roof(y, 0.55) or -1, 3))

MATS = {}
def mat(name, rgb, rough=0.5, metal=0.0, emit=0.0):
    if name in MATS: return MATS[name]
    m = bpy.data.materials.new(name); m.use_nodes = True
    b = m.node_tree.nodes["Principled BSDF"]
    b.inputs["Base Color"].default_value = (*rgb, 1); b.inputs["Roughness"].default_value = rough; b.inputs["Metallic"].default_value = metal
    if emit: b.inputs["Emission Color"].default_value = (*rgb, 1); b.inputs["Emission Strength"].default_value = emit
    m.diffuse_color = (*rgb, 1); MATS[name] = m; return m

def cyl(r1, r2, h, segs=24):
    bm = bmesh.new()
    bmesh.ops.create_cone(bm, cap_ends=True, segments=segs, radius1=r1, radius2=r2, depth=h)
    return bm

def add(name, bm, m, parent=None, mtx=Matrix()):
    bmesh.ops.transform(bm, matrix=mtx, verts=bm.verts)
    me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free()
    ob = bpy.data.objects.new(name, me); scn.collection.objects.link(ob); ob.data.materials.append(m)
    for p in me.polygons: p.use_smooth = True
    if parent: ob.parent = parent
    return ob

def join(objs, name):
    bpy.ops.object.select_all(action="DESELECT")
    for o in objs: o.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]
    bpy.ops.object.join(); o = bpy.context.view_layer.objects.active; o.name = name; return o

red = mat("CannonRed", (0.75, 0.08, 0.05), 0.35)
steel = mat("Chrome", (0.8, 0.8, 0.82), 0.2, 1.0)
dark = mat("CannonDark", (0.08, 0.08, 0.09), 0.6)

cy = 0.25
rz = roof(cy) or 1.55
print("cannon roof z", rz)
# postolje (dio kamiona)
ped = add("ped", cyl(0.17, 0.15, 0.08), dark, mtx=Matrix.Translation((0, cy, rz + 0.04)))
# top: okretna glava + cijev nagnuta gore, prema naprijed (-Y)
P = Vector((0, cy, rz + 0.08))   # os okretanja
parts = []
# okretni tanjur + kucica + debela cijev s mlaznicom, nagnuta gore prema naprijed (-Y)
parts.append(add("t1", cyl(0.15, 0.14, 0.06), red, mtx=Matrix.Translation(P + Vector((0, 0, 0.03)))))
bm = bmesh.new(); bmesh.ops.create_cube(bm, size=1)
parts.append(add("t2", bm, red, mtx=Matrix.Translation(P + Vector((0, 0.02, 0.13))) @ Matrix.Diagonal((0.2, 0.24, 0.14, 1))))
for sx in (-1, 1):
    bm = bmesh.new(); bmesh.ops.create_cube(bm, size=1)
    parts.append(add("y%d" % sx, bm, dark, mtx=Matrix.Translation(P + Vector((sx * 0.11, 0.0, 0.17))) @ Matrix.Diagonal((0.03, 0.14, 0.14, 1))))
tilt = math.radians(22)
d = Vector((0, -math.cos(tilt), math.sin(tilt)))
elbow = P + Vector((0, 0.0, 0.17))
rot = Vector((0, 0, 1)).rotation_difference(d).to_matrix().to_4x4()
L = 0.38
parts.append(add("t4", cyl(0.065, 0.055, L), steel, mtx=Matrix.Translation(elbow + d * (L / 2)) @ rot))
parts.append(add("t6", cyl(0.075, 0.075, 0.05), red, mtx=Matrix.Translation(elbow + d * (L * 0.55)) @ rot))
parts.append(add("t5", cyl(0.05, 0.085, 0.1), dark, mtx=Matrix.Translation(elbow + d * (L + 0.05)) @ rot))
turret = join(parts, "Cannon_Turret")
# ishodiste u osi okretanja
off = P - Vector((0, 0, 0))
turret.data.transform(Matrix.Translation(-off)); turret.location = off
turret.parent = body
tip = bpy.data.objects.new("Tip", None); scn.collection.objects.link(tip)
tip.parent = turret; tip.location = (elbow + d * (L + 0.1)) - off

# lampe preko plavih svjetala (naprijed i straga), lijevo crvena, desno plava
red_l = mat("SirenRed", (1, 0.1, 0.08), 0.3, 0, 3)
blue_l = mat("SirenBlue", (0.15, 0.35, 1), 0.3, 0, 3)
lamps = []
for y in (-1.0, 1.35):
    z = (roof(y, 0.3) or rz) + 0.0
    for s, m in ((1, red_l), (-1, blue_l)):
        bm = bmesh.new(); bmesh.ops.create_cube(bm, size=1)
        lamps.append(add("lamp", bm, m, mtx=Matrix.Translation((s * 0.32, y, z + 0.05)) @ Matrix.Diagonal((0.26, 0.12, 0.1, 1))))
for o in [ped] + lamps:
    o.parent = None
lights = join([body, ped] + lamps, "FireTruck")
body = lights
turret.parent = body
front = bpy.data.objects.new("Front", None); scn.collection.objects.link(front); front.parent = body; front.location = (0, -4, 0.8)
print("tip world", tuple(round(v, 3) for v in tip.matrix_world.translation))

bpy.ops.object.select_all(action="SELECT")
bpy.ops.export_scene.fbx(filepath=out_fbx, use_selection=False, use_mesh_modifiers=True,
    apply_scale_options="FBX_SCALE_ALL", axis_forward="-Z", axis_up="Y", bake_space_transform=True,
    object_types={"EMPTY", "MESH"}, add_leaf_bones=False, mesh_smooth_type="FACE", path_mode="COPY",
    embed_textures=True, bake_anim=False)

# pregled, top okrenut malo u stranu
turret.rotation_euler.z = math.radians(-50)
cam = bpy.data.objects.new("cam", bpy.data.cameras.new("c")); scn.collection.objects.link(cam); scn.camera = cam
t = bpy.data.objects.new("t", None); scn.collection.objects.link(t); t.location = (0, 0, 1.1)
c = cam.constraints.new("TRACK_TO"); c.target = t; c.track_axis = "TRACK_NEGATIVE_Z"; c.up_axis = "UP_Y"
cam.location = (4.6, -4.4, 3.6)
s = bpy.data.objects.new("s", bpy.data.lights.new("s", "SUN")); s.data.energy = 3; s.rotation_euler = (0.7, 0.2, 0.8); scn.collection.objects.link(s)
w = bpy.data.worlds.new("w"); scn.world = w; w.color = (0.6, 0.68, 0.8)
scn.render.engine = "BLENDER_EEVEE"; scn.render.resolution_x = 900; scn.render.resolution_y = 560
scn.render.filepath = out_png; bpy.ops.render.render(write_still=True)

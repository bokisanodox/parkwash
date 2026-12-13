# Blender: akumulatorski perac (pistolj + baterija + koplje + mlaznica)
# nozzle gleda prema -Y, gore je +Z, mjere u metrima. empty "Tip" je na vrhu mlaznice
import bpy, bmesh, math, sys

out_fbx = sys.argv[sys.argv.index("--") + 1]
out_png = sys.argv[sys.argv.index("--") + 2]

bpy.ops.wm.read_factory_settings(use_empty=True)
scn = bpy.context.scene


def mat(name, rgb, rough=0.5, metal=0.0):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    b = m.node_tree.nodes["Principled BSDF"]
    b.inputs["Base Color"].default_value = (*rgb, 1)
    b.inputs["Roughness"].default_value = rough
    b.inputs["Metallic"].default_value = metal
    m.diffuse_color = (*rgb, 1)
    return m


RED = mat("Red", (0.62, 0.03, 0.03), 0.35)
BLACK = mat("Black", (0.025, 0.025, 0.028), 0.55)
RUBBER = mat("Rubber", (0.06, 0.06, 0.065), 0.85)
SILVER = mat("Silver", (0.36, 0.37, 0.39), 0.4, 0.5)
GREY = mat("DarkGrey", (0.16, 0.16, 0.17), 0.5)

root = bpy.data.objects.new("WasherGun", None)
scn.collection.objects.link(root)


def finish(ob, m, smooth=True, bevel=0.0, segs=3):
    scn.collection.objects.link(ob) if ob.name not in scn.collection.objects else None
    ob.data.materials.append(m)
    ob.parent = root
    if smooth:
        for p in ob.data.polygons:
            p.use_smooth = True
    if bevel > 0:
        md = ob.modifiers.new("bevel", "BEVEL")
        md.width = bevel
        md.segments = segs
        md.limit_method = "ANGLE"
    return ob


def box(name, size, loc, m, bevel=0.008, rot=(0, 0, 0)):
    me = bpy.data.meshes.new(name)
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    for v in bm.verts:
        v.co.x *= size[0]; v.co.y *= size[1]; v.co.z *= size[2]
    bm.to_mesh(me); bm.free()
    ob = bpy.data.objects.new(name, me)
    scn.collection.objects.link(ob)
    ob.location = loc
    ob.rotation_euler = [math.radians(a) for a in rot]
    return finish(ob, m, smooth=False, bevel=bevel)


def cyl(name, r1, r2, length, loc, m, verts=32, bevel=0.0, rot=(90, 0, 0)):
    # po defaultu os je Y (rot x 90)
    me = bpy.data.meshes.new(name)
    bm = bmesh.new()
    bmesh.ops.create_cone(bm, cap_ends=True, segments=verts, radius1=r1, radius2=r2, depth=length)
    bm.to_mesh(me); bm.free()
    ob = bpy.data.objects.new(name, me)
    scn.collection.objects.link(ob)
    ob.location = loc
    ob.rotation_euler = [math.radians(a) for a in rot]
    return finish(ob, m, smooth=True, bevel=bevel, segs=2)


# ---------- tijelo pistolja ----------
AX = 0.085   # visina osi koplja/tijela
# straznji motor (crni, okrugao) s crvenim prstenom
cyl("MotorCap", 0.058, 0.058, 0.075, (0, 0.105, AX), BLACK, bevel=0.01)
cyl("MotorRing", 0.061, 0.061, 0.014, (0, 0.06, AX), RED, bevel=0.003)
for k in range(8):   # rebra na motoru
    a = k * math.pi / 4
    box("Rib%d" % k, (0.008, 0.06, 0.012), (math.cos(a) * 0.058, 0.105, AX + math.sin(a) * 0.058), RUBBER, 0.003, (0, math.degrees(-a) + 90, 0))
# glavno crveno tijelo, suzava se prema naprijed
cyl("Body", 0.05, 0.04, 0.16, (0, -0.02, AX), RED, bevel=0.006)
box("BodyTop", (0.05, 0.15, 0.025), (0, -0.01, AX + 0.045), RED, 0.01)
box("SidePanelL", (0.004, 0.11, 0.045), (0.05, -0.01, AX), BLACK, 0.002)
box("SidePanelR", (0.004, 0.11, 0.045), (-0.05, -0.01, AX), BLACK, 0.002)
# prednji crni nosac koplja
cyl("FrontCone", 0.04, 0.025, 0.06, (0, -0.13, AX), BLACK, bevel=0.004)
cyl("FrontCollar", 0.027, 0.027, 0.03, (0, -0.172, AX), RED, bevel=0.003)

# ---------- drska, okidac, baterija ----------
box("Grip", (0.04, 0.05, 0.14), (0, 0.045, AX - 0.1), BLACK, 0.015, (-18, 0, 0))
box("GripRedL", (0.003, 0.035, 0.1), (0.021, 0.045, AX - 0.095), RED, 0.002, (-18, 0, 0))
box("GripRedR", (0.003, 0.035, 0.1), (-0.021, 0.045, AX - 0.095), RED, 0.002, (-18, 0, 0))
box("Trigger", (0.016, 0.018, 0.05), (0, 0.003, AX - 0.06), RUBBER, 0.006, (-25, 0, 0))
# baterija
BZ = AX - 0.205
box("BatteryMount", (0.065, 0.11, 0.025), (0, 0.075, BZ + 0.04), BLACK, 0.008)
box("Battery", (0.075, 0.13, 0.065), (0, 0.075, BZ), SILVER, 0.012)
box("BatteryStripe", (0.077, 0.132, 0.012), (0, 0.075, BZ + 0.012), RED, 0.004)
box("BatteryButton", (0.03, 0.015, 0.012), (0, 0.145, BZ + 0.02), RUBBER, 0.004)

# ---------- koplje ----------
LANCE0, LANCE1 = -0.185, -0.98
def rod(name, a, b):
    cyl(name, 0.011, 0.011, abs(a - b) + 0.01, (0, (a + b) / 2, AX), BLACK, verts=20)
rod("LanceA", LANCE0, -0.545)
# srednja spojnica: crno-crveno-crno
cyl("CouplerA", 0.016, 0.016, 0.02, (0, -0.545, AX), BLACK, bevel=0.003)
cyl("Coupler", 0.021, 0.021, 0.05, (0, -0.58, AX), RED, bevel=0.004)
cyl("CouplerB", 0.016, 0.016, 0.02, (0, -0.615, AX), BLACK, bevel=0.003)
rod("LanceB", -0.615, LANCE1 - 0.005)
cyl("TipCollar", 0.017, 0.017, 0.025, (0, LANCE1 - 0.005, AX), RED, bevel=0.003)

# ---------- mlaznica (rebrasta glava) ----------
NZ = LANCE1 - 0.06
cyl("NozzleBase", 0.02, 0.03, 0.03, (0, LANCE1 - 0.03, AX), BLACK, bevel=0.003)
cyl("NozzleHead", 0.032, 0.032, 0.06, (0, NZ, AX), RUBBER, bevel=0.005)
for k in range(12):
    a = k * math.pi / 6
    box("Grip%d" % k, (0.006, 0.05, 0.008), (math.cos(a) * 0.032, NZ, AX + math.sin(a) * 0.032), BLACK, 0.002, (0, math.degrees(-a) + 90, 0))
cyl("NozzleFace", 0.03, 0.026, 0.012, (0, NZ - 0.035, AX), BLACK, bevel=0.003)
cyl("NozzleHole", 0.006, 0.006, 0.004, (0, NZ - 0.042, AX), GREY)

tip = bpy.data.objects.new("Tip", None)
scn.collection.objects.link(tip)
tip.parent = root
tip.location = (0, NZ - 0.045, AX)

# ---------- export ----------
bpy.ops.object.select_all(action="SELECT")
bpy.ops.export_scene.fbx(
    filepath=out_fbx, use_selection=False, use_mesh_modifiers=True,
    apply_scale_options="FBX_SCALE_ALL", axis_forward="-Z", axis_up="Y",
    bake_space_transform=True, object_types={"EMPTY", "MESH"}, add_leaf_bones=False,
    mesh_smooth_type="FACE",
)

# ---------- render za pregled ----------
cam_d = bpy.data.cameras.new("cam")
cam_d.lens = 35
cam = bpy.data.objects.new("cam", cam_d)
scn.collection.objects.link(cam)
cam.location = (1.25, 0.05, 0.55)
tgt = bpy.data.objects.new("tgt", None)
scn.collection.objects.link(tgt)
tgt.location = (0, -0.44, 0.0)
c = cam.constraints.new("TRACK_TO")
c.target = tgt
c.track_axis = "TRACK_NEGATIVE_Z"
c.up_axis = "UP_Y"
scn.camera = cam

for loc, e in [((1.2, -0.6, 1.5), 260), ((-1.0, 0.8, 0.6), 90), ((0.2, -1.6, 0.4), 60)]:
    ld = bpy.data.lights.new("l", "AREA")
    ld.energy = e
    ld.size = 1.2
    lo = bpy.data.objects.new("l", ld)
    lo.location = loc
    scn.collection.objects.link(lo)
    cc = lo.constraints.new("TRACK_TO"); cc.target = tgt; cc.track_axis = "TRACK_NEGATIVE_Z"; cc.up_axis = "UP_Y"

world = bpy.data.worlds.new("w")
world.use_nodes = True
world.node_tree.nodes["Background"].inputs[0].default_value = (0.92, 0.92, 0.93, 1)
world.node_tree.nodes["Background"].inputs[1].default_value = 0.35
scn.view_settings.view_transform = "Standard"
scn.world = world

scn.render.engine = "CYCLES"
scn.cycles.device = "CPU"
scn.cycles.samples = 48
scn.cycles.use_denoising = True
scn.render.resolution_x = 1100
scn.render.resolution_y = 650
scn.render.filepath = out_png
bpy.ops.render.render(write_still=True)
print("done")

# Blender: scena za cover: prodavnica, napola prljav parking, vrece, roboti, smece
import bpy, math, sys, os, random
from mathutils import Vector

src = sys.argv[sys.argv.index("--") + 1]
out_png = sys.argv[sys.argv.index("--") + 2]
random.seed(11)
bpy.ops.wm.read_factory_settings(use_empty=True)
scn = bpy.context.scene


def imp(path, loc, rot_z=0.0, scale=1.0):
    before = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=path)
    new = [o for o in bpy.data.objects if o not in before]
    roots = [o for o in new if o.parent is None]
    holder = bpy.data.objects.new("holder", None)
    scn.collection.objects.link(holder)
    for r in roots:
        r.parent = holder
    holder.location = Vector(loc)
    holder.rotation_euler = (0, 0, rot_z)
    holder.scale = (scale, scale, scale)
    return [holder]


# tlo: asfalt, a preko pola blato (procedural maska)
bpy.ops.mesh.primitive_plane_add(size=200, location=(0, 0, 0))
g = bpy.context.active_object
m = bpy.data.materials.new("Ground")
m.use_nodes = True
nt = m.node_tree
bsdf = nt.nodes["Principled BSDF"]
tex = nt.nodes.new("ShaderNodeTexNoise")
tex.inputs["Scale"].default_value = 0.35
tex.inputs["Detail"].default_value = 8
coord = nt.nodes.new("ShaderNodeTexCoord")
sep = nt.nodes.new("ShaderNodeSeparateXYZ")
nt.links.new(coord.outputs["Object"], sep.inputs[0])
# maska: blato desno (x > ~2), cisto lijevo, nepravilan rub
math_add = nt.nodes.new("ShaderNodeMath"); math_add.operation = "MULTIPLY_ADD"
math_add.inputs[1].default_value = 14.0; math_add.inputs[2].default_value = -7.0
nt.links.new(tex.outputs["Fac"], math_add.inputs[0])
add2 = nt.nodes.new("ShaderNodeMath"); add2.operation = "ADD"
nt.links.new(sep.outputs["X"], add2.inputs[0]); nt.links.new(math_add.outputs[0], add2.inputs[1])
ramp = nt.nodes.new("ShaderNodeValToRGB")
ramp.color_ramp.elements[0].position = 0.45
ramp.color_ramp.elements[1].position = 0.55
nt.links.new(add2.outputs[0], ramp.inputs["Fac"])
mix = nt.nodes.new("ShaderNodeMix"); mix.data_type = "RGBA"
mix.inputs[6].default_value = (0.07, 0.07, 0.075, 1)   # mokri asfalt
mix.inputs[7].default_value = (0.16, 0.09, 0.035, 1)   # blato
nt.links.new(ramp.outputs["Color"], mix.inputs[0])
nt.links.new(mix.outputs[2], bsdf.inputs["Base Color"])
rr = nt.nodes.new("ShaderNodeMapRange")
rr.inputs[3].default_value = 0.08; rr.inputs[4].default_value = 0.6
nt.links.new(ramp.outputs["Color"], rr.inputs[0])
nt.links.new(rr.outputs[0], bsdf.inputs["Roughness"])
g.data.materials.append(m)

imp(os.path.join(src, "TikkitStore.fbx"), (0, 30, 0))
for i, (x, y) in enumerate([(3.5, 6.0), (6.2, 9.0), (2.2, 11.5), (8.5, 5.5)]):
    name = ["bag_black", "bag_green", "bag_white", "bag_black"][i]
    imp(os.path.join(src, "Bags", name + ".fbx"), (x, y, 0), rot_z=random.uniform(0, 6.28), scale=2.2)
for x, y, n in [(-3.0, 7.0, "robot_tikkit"), (-6.5, 12.0, "robot_white")]:
    imp(os.path.join(src, "Robots", n + ".fbx"), (x, y, 0), rot_z=random.uniform(0, 6.28), scale=3.0)
trash = ["can_red", "banana_peel", "bottle", "cup", "chips_orange", "apple_core", "can_green", "paper_ball"]
for k in range(16):
    n = random.choice(trash)
    imp(os.path.join(src, "Trash", n + ".fbx"), (random.uniform(1.5, 10), random.uniform(3, 14), 0), rot_z=random.uniform(0, 6.28), scale=2.5)

cam_d = bpy.data.cameras.new("cam")
cam_d.lens = 24
cam = bpy.data.objects.new("cam", cam_d)
scn.collection.objects.link(cam)
cam.location = (-1.0, -4.0, 2.2)
tgt = bpy.data.objects.new("tgt", None)
scn.collection.objects.link(tgt)
tgt.location = (1.5, 14, 3.0)
c = cam.constraints.new("TRACK_TO"); c.target = tgt; c.track_axis = "TRACK_NEGATIVE_Z"; c.up_axis = "UP_Y"
scn.camera = cam

sun_d = bpy.data.lights.new("sun", "SUN"); sun_d.energy = 3.5; sun_d.angle = math.radians(2)
sun = bpy.data.objects.new("sun", sun_d)
sun.rotation_euler = (math.radians(55), 0, math.radians(-140))
scn.collection.objects.link(sun)
world = bpy.data.worlds.new("w"); world.use_nodes = True
sky = world.node_tree.nodes.new("ShaderNodeTexSky")
world.node_tree.links.new(sky.outputs[0], world.node_tree.nodes["Background"].inputs[0])
world.node_tree.nodes["Background"].inputs[1].default_value = 0.35
scn.world = world
scn.view_settings.view_transform = "AgX"
scn.view_settings.look = "AgX - Medium High Contrast"

scn.render.engine = "CYCLES"
scn.cycles.device = "CPU"
scn.cycles.samples = 48
scn.cycles.use_denoising = True
scn.render.resolution_x = 1280
scn.render.resolution_y = 720
scn.render.filepath = out_png
bpy.ops.render.render(write_still=True)
print("done")

import sys, pickle, math, bpy, numpy as np
from mathutils import Vector, Matrix
sys.argv += ['--', 'mm_body', '/tmp/x.png']
src = open('/home/claude/pmodels/preview.py').read().split("x = 0; objs = []")[0]
exec(src.replace("* d['AO'][:, None]", "* d['AO'][:, None]; col = np.where(col <= .04045, col / 12.92, ((col + .055) / 1.055) ** 2.4)"))
def put(n, p, r=(0, 0, 0), sx=1):   # r: unity euler x,y,z
    o = obj(C[n], (0, 0, 0), PAL[0])
    rx, ry, rz = map(math.radians, r)
    U = Matrix.Rotation(ry, 4, 'Y') @ Matrix.Rotation(rx, 4, 'X') @ Matrix.Rotation(rz, 4, 'Z')
    M = Matrix.Translation(p) @ U @ Matrix.Diagonal((sx, 1, 1, 1))
    S = Matrix(((1,0,0,0),(0,0,1,0),(0,1,0,0),(0,0,0,1)))
    o.matrix_world = S @ M @ S
    return o
put('mm_body', (0, 0, 0))
for s in (-1, 1):
    put('mm_eye', (s*.44, 2.72, .98), (6, s*-6, 0)); put('mm_brow', (s*.44, 3.06, 1.14), (0, 0, 0 if s < 0 else 0), 1 if s < 0 else -1)
put('mm_arm', (1.6, 1.85, .1), (-20, 0, 28)); put('mm_arm', (-1.6, 1.85, .1), (-150, 0, -25), -1)
bpy.ops.mesh.primitive_plane_add(size=400); g = bpy.context.active_object; gm = bpy.data.materials.new('g'); gm.use_nodes = True; gm.node_tree.nodes['Principled BSDF'].inputs['Base Color'].default_value = (.32, .33, .36, 1); g.data.materials.append(gm)
cam = bpy.data.objects.new('cam', bpy.data.cameras.new('c')); sc.collection.objects.link(cam); sc.camera = cam; cam.data.lens = 45
cam.location = (3.6, 9.4, 3.2); cam.rotation_euler = (Vector((0, 0, 2.1)) - cam.location).to_track_quat('-Z', 'Y').to_euler()
sun = bpy.data.objects.new('s', bpy.data.lights.new('s', 'SUN')); sun.data.energy = 3.4; sun.rotation_euler = (math.radians(-45), math.radians(15), 0); sc.collection.objects.link(sun)
w = bpy.data.worlds.new('w'); sc.world = w; w.use_nodes = True; w.node_tree.nodes['Background'].inputs[0].default_value = (.55, .68, .85, 1)
sc.render.engine = 'CYCLES'; sc.cycles.samples = 16; sc.cycles.use_denoising = True; sc.render.resolution_x = sc.render.resolution_y = 760; sc.render.filepath = '/tmp/mon.png'; sc.view_settings.view_transform = 'Standard'
bpy.ops.render.render(write_still=True)

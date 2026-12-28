# brzi pregled modela u Blenderu (Cycles, malo uzoraka): boja tocke * AO, svjetlece dijelove kao emisija
import sys, pickle, math, bpy, numpy as np
from mathutils import Vector
args = sys.argv[sys.argv.index('--') + 1:]
names, out, view = args[0].split(','), args[1], (args[2] if len(args) > 2 else 'q')
C = pickle.load(open('/home/claude/pmodels/cache.pkl', 'rb'))
PAL = [(0.85, .12, .1), (.1, .35, .85), (.92, .92, .9), (.12, .12, .14), (.7, .72, .76), (.15, .6, .3), (.95, .55, .1), (.98, .82, .15)]
bpy.ops.wm.read_factory_settings(use_empty=True)
sc = bpy.context.scene
def obj(d, at, paint):
    V = d['V'].astype(float); T = d['T']
    me = bpy.data.meshes.new(d['name'])
    vb = [(v[0], v[2], v[1]) for v in V]                  # unity -> blender
    me.from_pydata(vb, [], [(t[0], t[2], t[1]) for t in T]); me.update()
    col = np.where(d['S'][:, None] == 1, np.array(paint), d['C']) * d['AO'][:, None]
    ca = me.color_attributes.new('c', 'FLOAT_COLOR', 'POINT')
    ca.data.foreach_set('color', np.c_[col, d['L'][:, 1]].astype(np.float32).ravel())
    me.polygons.foreach_set('use_smooth', [True] * len(me.polygons))
    nb = np.array([(n[0], n[2], n[1]) for n in d['N']], np.float32)
    me.normals_split_custom_set_from_vertices(nb)
    o = bpy.data.objects.new(d['name'], me); sc.collection.objects.link(o); o.location = at
    mat = bpy.data.materials.new('m'); mat.use_nodes = True; nt = mat.node_tree; b = nt.nodes['Principled BSDF']
    a = nt.nodes.new('ShaderNodeAttribute'); a.attribute_name = 'c'
    nt.links.new(a.outputs['Color'], b.inputs['Base Color']); nt.links.new(a.outputs['Color'], b.inputs['Emission Color'])
    nt.links.new(a.outputs['Alpha'], b.inputs['Emission Strength']); b.inputs['Roughness'].default_value = .35
    me.materials.append(mat)
    return o
x = 0; objs = []
for i, n in enumerate(names):
    d = C[n]; w = float(d['V'][:, 0].max() - d['V'][:, 0].min())
    objs.append(obj(d, (x + w / 2, 0, 0), PAL[i % len(PAL)])); x += w + 1.2
xs = x - 1.2
lo = np.min([C[n]['V'].min(0) for n in names], 0); hi = np.max([C[n]['V'].max(0) for n in names], 0)
bpy.ops.mesh.primitive_plane_add(size=400, location=(xs / 2, 0, 0)); g = bpy.context.active_object
gm = bpy.data.materials.new('g'); gm.use_nodes = True; gm.node_tree.nodes['Principled BSDF'].inputs['Base Color'].default_value = (.32, .33, .36, 1); g.data.materials.append(gm)
cam = bpy.data.objects.new('cam', bpy.data.cameras.new('c')); sc.collection.objects.link(cam); sc.camera = cam
cam.data.lens = 40
# kutija svih modela (blender koordinate), kamera s prednje strane (unity +z = blender +y) ili sprijeda trgovine (-y)
bl = Vector((0, float(lo[2]), float(lo[1]))); bh = Vector((xs, float(hi[2]), float(hi[1])))
c = (bl + bh) / 2; rad = (bh - bl).length / 2
yaw = {'q': 35, 'f': 180 + 30, 'side': 90, 'top': 35}.get(view, 35); pit = 28 if view != 'top' else 60
d = Vector((math.sin(math.radians(yaw)) * math.cos(math.radians(pit)), math.cos(math.radians(yaw)) * math.cos(math.radians(pit)), math.sin(math.radians(pit))))
fov = 2 * math.atan(18 / 40) * .5625 * 1.6
cam.location = c + d * rad / math.tan(fov / 2) * 1.05
cam.rotation_euler = (c - cam.location).to_track_quat('-Z', 'Y').to_euler()
sun = bpy.data.objects.new('s', bpy.data.lights.new('s', 'SUN')); sun.data.energy = 3.2; sun.rotation_euler = (math.radians(50), math.radians(10), math.radians(-35)); sc.collection.objects.link(sun)
w = bpy.data.worlds.new('w'); sc.world = w; w.use_nodes = True; w.node_tree.nodes['Background'].inputs[0].default_value = (.55, .68, .85, 1); w.node_tree.nodes['Background'].inputs[1].default_value = .8
sc.render.engine = 'CYCLES'; sc.cycles.samples = 16; sc.cycles.use_denoising = True; sc.cycles.device = 'CPU'
sc.render.resolution_x, sc.render.resolution_y = 1400, 760; sc.render.filepath = out
sc.view_settings.view_transform = 'Standard'
bpy.ops.render.render(write_still=True)

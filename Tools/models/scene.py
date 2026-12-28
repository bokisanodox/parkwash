# scena kao u igri: parking 80x60, prodavnica na z=34, lampe, auti po mjestima, kolica, perac u ruci. kamera iz prvog lica
import sys, pickle, math, random, bpy, numpy as np
from mathutils import Vector, Euler, Matrix
args = sys.argv[sys.argv.index('--') + 1:]
out, port = args[0], args[1] == 'p'
C = pickle.load(open('/home/claude/pmodels/cache.pkl', 'rb'))
bpy.ops.wm.read_factory_settings(use_empty=True)
sc = bpy.context.scene
def U(p): return Vector((p[0], p[2], p[1]))
mats = {}
def material(name):
    if name in mats: return mats[name]
    mat = bpy.data.materials.new(name); mat.use_nodes = True; nt = mat.node_tree; b = nt.nodes['Principled BSDF']
    a = nt.nodes.new('ShaderNodeAttribute'); a.attribute_name = 'c'
    nt.links.new(a.outputs['Color'], b.inputs['Base Color']); nt.links.new(a.outputs['Color'], b.inputs['Emission Color'])
    mth = nt.nodes.new('ShaderNodeMath'); mth.operation = 'MULTIPLY'; mth.inputs[1].default_value = 3.0
    nt.links.new(a.outputs['Alpha'], mth.inputs[0]); nt.links.new(mth.outputs[0], b.inputs['Emission Strength']); b.inputs['Roughness'].default_value = .4
    mats[name] = mat; return mat
meshes = {}
def mesh(n, paint=(1, 1, 1)):
    key = (n, paint)
    if key in meshes: return meshes[key]
    d = C[n]; V = d['V'].astype(float)
    me = bpy.data.meshes.new(n); me.from_pydata([(v[0], v[2], v[1]) for v in V], [], [(t[0], t[2], t[1]) for t in d['T']]); me.update()
    col = np.where(d['S'][:, None] == 1, np.array(paint), d['C']) * d['AO'][:, None]
    ca = me.color_attributes.new('c', 'FLOAT_COLOR', 'POINT'); ca.data.foreach_set('color', np.c_[col, d['L'][:, 1]].astype(np.float32).ravel())
    me.polygons.foreach_set('use_smooth', [True] * len(me.polygons))
    me.normals_split_custom_set_from_vertices(np.array([(n_[0], n_[2], n_[1]) for n_ in d['N']], np.float32))
    me.materials.append(material('m')); meshes[key] = me; return me
def put(n, pos, yaw=0, s=1, paint=(1, 1, 1)):
    o = bpy.data.objects.new(n, mesh(n, paint)); sc.collection.objects.link(o)
    o.location = U(pos); o.rotation_euler = (0, 0, -math.radians(yaw)); o.scale = (s, s, s); return o
def box(pos, size, col, emit=0):
    bpy.ops.mesh.primitive_cube_add(size=1, location=U(pos)); o = bpy.context.active_object; o.scale = (size[0], size[2], size[1])
    m = bpy.data.materials.new('b'); m.use_nodes = True; b = m.node_tree.nodes['Principled BSDF']; b.inputs['Base Color'].default_value = (*col, 1); b.inputs['Roughness'].default_value = .85
    if emit: b.inputs['Emission Color'].default_value = (*col, 1); b.inputs['Emission Strength'].default_value = emit
    o.data.materials.append(m); return o
# asfalt, trava, linije mjesta (kao PeracinaGround)
box((0, -.05, 0), (80, .1, 60), (.12, .12, .13)); box((0, -.07, 40), (400, .1, 400), (.12, .2, .07))
rowFrom = [6, 11, 23, 28, 40, 45]
for r in range(6):
    z0 = rowFrom[r] - 30
    for i in range(25): box((-40 + 4 + 3 * i, .005, z0 + 2.5), (.12, .01, 5), (.85, .85, .8))
# zid oko parkinga
box((-40, 1.5, 2), (.4, 3, 64), (.55, .55, .53)); box((40, 1.5, 2), (.4, 3, 64), (.55, .55, .53)); box((0, 1.5, -30.4), (80, 3, .4), (.55, .55, .53))
put('store', (0, 0, 34))
for z in (11, 28, 45):
    for x in (-30, -15, 0, 15, 30): put('lamp', (x, 0, z - 30))
rnd = random.Random(3)
PAL = [(.86, .16, .14), (.16, .42, .9), (.94, .94, .92), (.16, .17, .2), (.7, .73, .78), (.15, .62, .32), (.98, .56, .12), (.56, .24, .78), (.2, .72, .82)]
cars = ['car_sedan'] * 6 + ['car_hatch'] * 5 + ['car_suv'] * 5 + ['car_van'] * 3 + ['car_pickup'] * 3 + ['car_taxi']
for st in rnd.sample(range(144), 34):
    r, i = st // 24, st % 24
    x = -40 + 4 + 1.5 + 3 * i; z = rowFrom[r] + 2.5 - 30
    n = rnd.choice(cars); put(n, (x, 0, z), 0 if r % 2 else 180, paint=(1, .8, .1) if n == 'car_taxi' else rnd.choice(PAL))
for p in [(-6, 25.5), (5, 26), (-33, -5), (31, 12), (12, -18)]: put('cart', (p[0], 0, p[1]), rnd.uniform(0, 360))
for x in (-12, -8, 8, 12): put('cone', (x, 0, 26.5))
put('garbage_truck', (-14, 0, 3), 90); put('fire_truck', (16, 0, 3), -90); put('fire_turret', (16 - 0.9, 3.08, 3), -90)
hb = put('heli_body', (6, 14, 8), 200); put('heli_rotor', (6 + .2, 14 + 2.86, 8 + .55), 30)
# kamera iz prvog lica (1.7 m), gleda prema prodavnici
cam = bpy.data.objects.new('cam', bpy.data.cameras.new('c')); sc.collection.objects.link(cam); sc.camera = cam
eye = U((-3, 1.7, -22)); cam.location = eye
look = U((2, 4.0, 34)); cam.rotation_euler = (look - eye).to_track_quat('-Z', 'Y').to_euler()
cam.data.sensor_fit = 'VERTICAL'; cam.data.angle = math.radians(60 if not port else 74)
# perac u ruci (kao gunRest u igri)
g = put('washer_gun', (0, 0, 0)); g.parent = cam
g.matrix_parent_inverse = Matrix.Identity(4)
g.location = (.2, -.3, -.2)          # kamera: x desno, y gore, -z naprijed
g.rotation_euler = Euler((math.radians(-90), 0, 0)); g.rotation_mode = 'XYZ'
g.rotation_euler = (Euler((math.radians(-90), math.radians(3), 0)))
sun = bpy.data.objects.new('s', bpy.data.lights.new('s', 'SUN')); sun.data.energy = 3.4; sun.rotation_euler = (math.radians(50), math.radians(8), math.radians(145)); sc.collection.objects.link(sun)
w = bpy.data.worlds.new('w'); sc.world = w; w.use_nodes = True; w.node_tree.nodes['Background'].inputs[0].default_value = (.5, .66, .9, 1); w.node_tree.nodes['Background'].inputs[1].default_value = .9
sc.render.engine = 'CYCLES'; sc.cycles.samples = 12; sc.cycles.use_denoising = True
sc.render.resolution_x, sc.render.resolution_y = (540, 960) if port else (1280, 720)
sc.view_settings.view_transform = 'Standard'; sc.render.filepath = out
bpy.ops.render.render(write_still=True)

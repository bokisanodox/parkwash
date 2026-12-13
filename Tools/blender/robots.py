# Blender: 3 robota usisavaca (kao roomba). prednja strana gleda prema -Y, tlo je z=0, metri
# bocne cetkice su posebni objekti "Brush_L"/"Brush_R" s ishodistem u sredini, da ih Unity moze vrtjeti
# empty "Front" stoji ispred robota
import bpy, bmesh, math, sys, os
from mathutils import Vector, Matrix

out_dir = sys.argv[sys.argv.index("--") + 1]
out_png = sys.argv[sys.argv.index("--") + 2]
os.makedirs(out_dir, exist_ok=True)

bpy.ops.wm.read_factory_settings(use_empty=True)
scn = bpy.context.scene
MATS = {}


def mat(name, rgb, rough=0.5, metal=0.0):
    if name in MATS:
        return MATS[name]
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    b = m.node_tree.nodes["Principled BSDF"]
    b.inputs["Base Color"].default_value = (*rgb, 1)
    b.inputs["Roughness"].default_value = rough
    b.inputs["Metallic"].default_value = metal
    m.diffuse_color = (*rgb, 1)
    MATS[name] = m
    return m


def obj(name, bm, m, parent, smooth=True, loc=(0, 0, 0)):
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    ob = bpy.data.objects.new(name, me)
    scn.collection.objects.link(ob)
    ob.data.materials.append(m)
    ob.parent = parent
    ob.location = loc
    for p in me.polygons:
        p.use_smooth = smooth
    return ob


def lathe(profile, segs=48, a0=0.0, a1=2 * math.pi, closed=True):
    bm = bmesh.new()
    full = abs(a1 - a0 - 2 * math.pi) < 1e-6
    n = segs if full else segs + 1
    rings = []
    for r, z in profile:
        ring = []
        for k in range(n):
            a = a0 + (a1 - a0) * k / segs
            ring.append(bm.verts.new((math.cos(a) * r, math.sin(a) * r, z)))
        rings.append(ring)
    for ra, rb in zip(rings, rings[1:]):
        for k in range(segs):
            k2 = (k + 1) % n if full else k + 1
            bm.faces.new((ra[k], ra[k2], rb[k2], rb[k]))
    if closed and full:
        bm.faces.new(list(reversed(rings[0])))
        bm.faces.new(rings[-1])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return bm


def flatten_front(bm, ymin):
    """D-oblik: sve sto je ispred ymin (prema -Y) spljosti na ravnu prednju stranu"""
    for v in bm.verts:
        if v.co.y < ymin:
            v.co.y = ymin
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-5)


def half_disc(r, z0, z1, keep_positive, angle_deg, dshape=None):
    """polovica ploce prerezana dijagonalom"""
    bm = lathe([(0.0, z0), (r, z0), (r, z1), (0.0, z1)], 48, closed=False)
    if dshape is not None:
        flatten_front(bm, dshape)
    a = math.radians(angle_deg)
    nrm = Vector((math.cos(a), math.sin(a), 0))
    geom = bm.verts[:] + bm.edges[:] + bm.faces[:]
    res = bmesh.ops.bisect_plane(bm, geom=geom, plane_co=(0, 0, 0), plane_no=nrm,
                                 clear_outer=keep_positive is False, clear_inner=keep_positive is True)
    edges = [e for e in res["geom_cut"] if isinstance(e, bmesh.types.BMEdge)]
    if edges:
        bmesh.ops.holes_fill(bm, edges=edges)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return bm


def rbox(sx, sy, sz):
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    for v in bm.verts:
        v.co.x *= sx; v.co.y *= sy; v.co.z *= sz
    return bm


def brush(name, parent, loc, arm_m, hub_m, spin=0):
    """jedna mesh cetkica (glavina + 3 dlake), ishodiste u sredini. bez empty-ja, da je Unity ne okrene"""
    bm = lathe([(0.0, 0.0), (0.014, 0.0), (0.014, 0.01), (0.0, 0.012)], 16)
    hub_faces = len(bm.faces)
    for k in range(3):
        a = math.radians(spin + k * 120)
        segs = 6
        for sgi in range(segs):
            t0, t1 = sgi / segs, (sgi + 1) / segs
            p0 = Vector((math.cos(a + t0 * 0.5) * (0.012 + t0 * 0.07), math.sin(a + t0 * 0.5) * (0.012 + t0 * 0.07), 0.003))
            p1 = Vector((math.cos(a + t1 * 0.5) * (0.012 + t1 * 0.07), math.sin(a + t1 * 0.5) * (0.012 + t1 * 0.07), 0.003))
            d = p1 - p0
            seg = rbox(d.length * 1.15, 0.0035, 0.0035)
            bmesh.ops.transform(seg, matrix=Matrix.Translation((p0 + p1) / 2) @ Matrix.Rotation(math.atan2(d.y, d.x), 4, "Z"), verts=seg.verts)
            tmp = bpy.data.meshes.new("tmp")
            seg.to_mesh(tmp)
            seg.free()
            bm.from_mesh(tmp)
            bpy.data.meshes.remove(tmp)
    bm.faces.ensure_lookup_table()
    for fi, f in enumerate(bm.faces):
        f.material_index = 0 if fi < hub_faces else 1
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    ob = bpy.data.objects.new(name, me)
    scn.collection.objects.link(ob)
    me.materials.append(hub_m)
    me.materials.append(arm_m)
    ob.parent = parent
    ob.location = loc
    return ob


ROBOTS = {}


def robot(name, body_c, top_a, top_b, bumper_c, accent_c, brush_c, hub_c, lidar=False, dshape=False, x=0.0):
    root = bpy.data.objects.new(name, None)
    scn.collection.objects.link(root)
    ROBOTS[name] = root
    R, Hh = 0.17, 0.088
    DY = -0.115 if dshape else None   # ravna prednja strana

    BODY = mat(name + "Body", body_c, 0.35)
    TOPA = mat(name + "TopA", top_a, 0.3, 0.2)
    TOPB = mat(name + "TopB", top_b, 0.9)          # "tkanina"
    BUMP = mat(name + "Bumper", bumper_c, 0.4)
    ACC = mat(name + "Accent", accent_c, 0.3)
    DARK = mat("Rubber", (0.03, 0.03, 0.035), 0.8)

    body = lathe([(0.0, 0.01), (R - 0.01, 0.01), (R, 0.02), (R, Hh - 0.012), (R - 0.006, Hh - 0.004), (0.0, Hh - 0.004)])
    if dshape:
        flatten_front(body, DY)
    obj(name + "Shell", body, BODY, root)

    # gornja ploca prerezana dijagonalom: jedna polovica glatka, druga "tkanina"
    obj(name + "TopPlate", half_disc(R - 0.018, Hh - 0.005, Hh + 0.002, True, 35, DY + 0.01 if dshape else None), TOPA, root)
    obj(name + "TopFabric", half_disc(R - 0.018, Hh - 0.005, Hh, False, 35, DY + 0.01 if dshape else None), TOPB, root)

    # prednji branik: pola prstena oko prednje strane, s tamnim prozorom
    bump = lathe([(R + 0.002, 0.022), (R + 0.004, 0.03), (R + 0.004, 0.064), (R + 0.002, 0.07)], 40,
                 math.radians(200), math.radians(340), closed=False)
    if dshape:
        flatten_front(bump, DY - 0.004)
    bmesh.ops.solidify(bump, geom=bump.faces[:], thickness=0.004)
    obj(name + "Bumper", bump, BUMP, root)
    win = rbox(0.11 if not dshape else 0.16, 0.006, 0.018)
    obj(name + "Window", win, DARK, root, smooth=False, loc=(0, (DY - 0.006) if dshape else -(R + 0.004), 0.048))
    cam = rbox(0.03, 0.006, 0.014)
    obj(name + "Camera", cam, mat("Glass", (0.02, 0.03, 0.05), 0.05, 0.3), root, smooth=False,
        loc=(0.07 if not dshape else 0.09, (DY - 0.007) if dshape else -(R - 0.02), 0.048))

    # tipke i svjetlo
    for i, bx in enumerate((-0.012, 0.012)):
        b = rbox(0.018, 0.018, 0.004)
        obj(name + "Button%d" % i, b, BUMP, root, smooth=False, loc=(bx, -0.07, Hh + 0.004))
    led = rbox(0.05, 0.006, 0.003)
    obj(name + "Led", led, ACC, root, smooth=False, loc=(0, -0.045, Hh + 0.003))

    if lidar:
        tur = lathe([(0.0, Hh), (0.042, Hh), (0.042, Hh + 0.028), (0.038, Hh + 0.032), (0.0, Hh + 0.032)], 32)
        obj(name + "Lidar", tur, mat(name + "LidarC", (0.04, 0.04, 0.045), 0.5), root, loc=(0, 0.03, 0))
        ring = lathe([(0.0425, Hh + 0.008), (0.0425, Hh + 0.018)], 32, closed=False)
        obj(name + "LidarRing", ring, ACC, root, loc=(0, 0.03, 0))

    if dshape:   # zuta traka po bokovima
        stripe = lathe([(R + 0.001, 0.05), (R + 0.001, 0.058)], 48, math.radians(-60), math.radians(240), closed=False)
        flatten_front(stripe, DY)
        obj(name + "Stripe", stripe, ACC, root)

    # bocne cetkice naprijed lijevo i desno
    BR = mat(name + "Bristle", brush_c, 0.7)
    HUB = mat(name + "Hub", hub_c, 0.4)
    fy = (DY + 0.02) if dshape else -0.12
    brush("Brush_L", root, (-0.11, fy, 0.002), BR, HUB, 10)
    brush("Brush_R", root, (0.11, fy, 0.002), BR, HUB, 70)

    # kotaci (malo vire)
    for s in (-1, 1):
        w = lathe([(0.0, -0.006), (0.032, -0.006), (0.032, 0.006), (0.0, 0.006)], 20)
        bmesh.ops.transform(w, matrix=Matrix.Rotation(math.radians(90), 4, "Y"), verts=w.verts)
        obj(name + "Wheel%d" % s, w, DARK, root, loc=(s * (R - 0.02), 0.0, 0.03))

    front = bpy.data.objects.new("Front", None)
    scn.collection.objects.link(front)
    front.parent = root
    front.location = (0, -0.5, 0)

    root.location = (x, 0, 0)
    return root


robot("robot_white", (0.9, 0.9, 0.89), (0.72, 0.73, 0.75), (0.84, 0.84, 0.82), (0.06, 0.06, 0.07),
      (0.2, 0.75, 1.0), (0.05, 0.05, 0.05), (0.2, 0.7, 0.25), x=-0.42)
robot("robot_black", (0.04, 0.04, 0.045), (0.09, 0.09, 0.1), (0.15, 0.15, 0.16), (0.1, 0.1, 0.11),
      (0.25, 0.95, 0.35), (0.08, 0.08, 0.08), (0.35, 0.35, 0.37), lidar=True, x=0.0)
robot("robot_tikkit", (0.18, 0.19, 0.21), (0.03, 0.25, 0.68), (0.12, 0.14, 0.18), (0.08, 0.08, 0.09),
      (0.95, 0.68, 0.05), (0.95, 0.45, 0.05), (0.95, 0.68, 0.05), dshape=True, x=0.42)

# ---------- export ----------
for name, root in ROBOTS.items():
    loc = root.location.copy()
    root.location = (0, 0, 0)
    for o in bpy.context.selected_objects:
        o.select_set(False)
    root.select_set(True)
    for c in root.children_recursive:
        c.select_set(True)
    bpy.ops.export_scene.fbx(
        filepath=os.path.join(out_dir, name + ".fbx"), use_selection=True,
        apply_scale_options="FBX_SCALE_ALL", axis_forward="-Z", axis_up="Y",
        bake_space_transform=True, object_types={"EMPTY", "MESH"}, add_leaf_bones=False,
        mesh_smooth_type="FACE",
    )
    root.location = loc

# ---------- pregled ----------
g = rbox(4, 4, 0.01)
obj("Ground", g, mat("Asphalt", (0.25, 0.25, 0.26), 0.9), None, loc=(0, 0, -0.005))
cam_d = bpy.data.cameras.new("cam")
cam_d.lens = 42
cam = bpy.data.objects.new("cam", cam_d)
scn.collection.objects.link(cam)
cam.location = (0.1, -1.55, 0.85)
tgt = bpy.data.objects.new("tgt", None)
scn.collection.objects.link(tgt)
tgt.location = (0, 0, 0.03)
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
scn.render.resolution_x = 1280
scn.render.resolution_y = 640
scn.render.filepath = out_png
bpy.ops.render.render(write_still=True)
print("done", list(ROBOTS))

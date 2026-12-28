"""Small modelling kit on top of Blender. All coordinates are Unity ones (x right, y up, z forward).
A model is a list of parts; every part has a colour (literal or theme slot), gloss and glow.
finish() applies bevels, computes split normals, ambient occlusion per vertex, and returns plain arrays."""
import bpy, bmesh, math, random
import numpy as np
from mathutils import Vector, Matrix, Euler
from mathutils.bvhtree import BVHTree

SLOTS = dict(A=1, B=2, C=3, TILE=4, TILE2=5, SIDE=6, SIDE2=7, SNOW=8, METAL=9, DARK=10)
def rgb(r, g, b): return (r / 255, g / 255, b / 255)
RED, WHITE, GOLD = rgb(222, 36, 48), rgb(246, 249, 255), rgb(255, 196, 52)
STEEL, INK, WOOD, WOODL, WOODD = rgb(132, 146, 172), rgb(28, 32, 46), rgb(150, 96, 56), rgb(206, 154, 98), rgb(98, 60, 38)
SNOW = "SNOW"

def B(v): return Vector((v[0], v[2], v[1]))          # unity -> blender

def islands(bm):
    seen = set(); out = []
    for f in bm.faces:
        if f in seen: continue
        st = [f]; seen.add(f); g = []
        while st:
            q = st.pop(); g.append(q)
            for e in q.edges:
                for h in e.link_faces:
                    if h not in seen: seen.add(h); st.append(h)
        out.append(g)
    return out

class Model:
    def __init__(s, name): s.name = name; s.parts = []; s.xf = Matrix.Identity(4); s.stack = []
    # local frame, in unity terms: position + euler (Unity order z, x, y)
    def push(s, pos=(0, 0, 0), rot=(0, 0, 0), sc=1.0):
        s.stack.append(s.xf)
        rx, ry, rz = [math.radians(a) for a in rot]
        def m(ax, a):
            c, n = math.cos(a), math.sin(a)
            if ax == 'z': return Matrix(((c, -n, 0, 0), (n, c, 0, 0), (0, 0, 1, 0), (0, 0, 0, 1)))
            if ax == 'x': return Matrix(((1, 0, 0, 0), (0, c, -n, 0), (0, n, c, 0), (0, 0, 0, 1)))
            return Matrix(((c, 0, n, 0), (0, 1, 0, 0), (-n, 0, c, 0), (0, 0, 0, 1)))
        k = sc if isinstance(sc, tuple) else (sc, sc, sc)
        s.xf = s.xf @ Matrix.Translation(pos) @ m('y', ry) @ m('x', rx) @ m('z', rz) @ Matrix.Diagonal((k[0], k[1], k[2], 1))
        return s
    def pop(s): s.xf = s.stack.pop(); return s
    def __enter__(s): return s
    def __exit__(s, *a): s.pop()

    def add(s, bm, col, gloss=0.35, glow=0.0, bevel=0, seg=2, angle=38, paint=None):
        """bm is in unity coordinates (y up). paint(co, no) -> colour overrides per face."""
        if bevel:
            es = [e for e in bm.edges if len(e.link_faces) == 2 and e.calc_face_angle(0) > math.radians(angle)]
            bmesh.ops.bevel(bm, geom=es, offset=bevel, segments=seg, profile=0.5, affect='EDGES', clamp_overlap=True)
        bm.transform(s.xf); bm.normal_update()
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces); bm.normal_update()
        for isl in islands(bm):                    # every closed piece must face outwards
            if sum(f.calc_center_median().dot(f.normal) * f.calc_area() for f in isl) < 0: bmesh.ops.reverse_faces(bm, faces=isl)
        s.parts.append((bm, col, gloss, glow, angle, paint))
        return s

    # ---- shapes ----
    def box(s, c, size, col, b=0.05, seg=None, **k):
        seg = seg or (2 if b >= .08 else 1)
        bm = bmesh.new(); bmesh.ops.create_cube(bm, size=1)
        bm.transform(Matrix.Translation(c) @ Matrix.Diagonal((size[0], size[1], size[2], 1)))
        return s.add(bm, col, bevel=min(b, min(size) * 0.49) if b else 0, seg=seg, **k)
    def prism(s, pts, depth, col, b=0.04, axis='z', c=(0, 0, 0), seg=None, **k):
        seg = seg or (2 if b >= .05 else 1)
        """polygon in (u, v), extruded along axis, centred"""
        bm = bmesh.new()
        def P(u, v, w):
            return {'z': (u, v, w), 'x': (w, v, u), 'y': (u, w, v)}[axis]
        n = len(pts)
        f = [bm.verts.new(Vector(P(*p, -depth / 2)) + Vector(c)) for p in pts]
        g = [bm.verts.new(Vector(P(*p, depth / 2)) + Vector(c)) for p in pts]
        bm.faces.new(f); bm.faces.new(list(reversed(g)))
        for i in range(n): bm.faces.new((f[i], f[(i + 1) % n], g[(i + 1) % n], g[i]))
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
        return s.add(bm, col, bevel=b, seg=seg, **k)
    def lathe(s, prof, col, seg=28, a=(0, 0, 0), axis='y', paint=None, twist=0.0, wob=None, **k):
        """prof = [(radius, height)...] spun around axis"""
        bm = bmesh.new(); rows = []
        for j, (r, h) in enumerate(prof):
            if r < 1e-5: rows.append([bm.verts.new((0, h, 0))]); continue
            row = []
            for i in range(seg):
                t = i / seg * math.tau + twist * h
                rr = r * (wob(t, h) if wob else 1)
                row.append(bm.verts.new((math.cos(t) * rr, h, math.sin(t) * rr)))
            rows.append(row)
        for p, q in zip(rows, rows[1:]):
            for i in range(seg):
                i2 = (i + 1) % seg
                vs = [p[0]] if len(p) == 1 else [p[i], p[i2]]
                vs += [q[0]] if len(q) == 1 else [q[i2], q[i]]
                if len(vs) >= 3:
                    try: bm.faces.new(vs)
                    except ValueError: pass
        for row in (rows[0], rows[-1]):
            if len(row) > 1: bm.faces.new(row)
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
        m = {'y': Matrix.Identity(4), 'x': Matrix(((0, 1, 0, 0), (1, 0, 0, 0), (0, 0, 1, 0), (0, 0, 0, 1))),
             'z': Matrix(((1, 0, 0, 0), (0, 0, 1, 0), (0, 1, 0, 0), (0, 0, 0, 1)))}[axis]
        bm.transform(Matrix.Translation(a) @ m)
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
        return s.add(bm, col, paint=paint, **k)
    def cyl(s, a, b, ra, rb, col, seg=20, bev=0.03, **k):
        """capped rounded cylinder from a to b"""
        a, b = Vector(a), Vector(b); d = b - a; L = d.length
        bev = min(bev, L * .45, max(ra, rb) * .6)
        K = 1 if bev < .02 else 2
        pr = [(0, 0), (max(ra - bev, 0), 0)]
        for i in range(1, K + 1): t = i / K * math.pi / 2; pr.append((max(ra - bev + bev * math.sin(t), 0), bev - bev * math.cos(t)))
        for i in range(0, K + 1): t = i / K * math.pi / 2; pr.append((max(rb - bev + bev * math.cos(t), 0), L - bev + bev * math.sin(t)))
        pr.append((0, L))
        q = Vector((0, 1, 0)).rotation_difference(d.normalized()).to_matrix().to_4x4()
        old = s.xf; s.xf = s.xf @ Matrix.Translation(a) @ q
        s.lathe(pr, col, seg=seg, **k); s.xf = old
        return s
    def ball(s, c, r, col, seg=24, rings=16, lump=0, seed=0, paint=None, **k):
        r = r if isinstance(r, tuple) else (r, r, r)
        bm = bmesh.new(); bmesh.ops.create_uvsphere(bm, u_segments=seg, v_segments=rings, radius=1)
        bm.transform(Matrix(((1, 0, 0, 0), (0, 0, 1, 0), (0, 1, 0, 0), (0, 0, 0, 1))))
        if lump:
            from mathutils import noise
            for v in bm.verts: v.co *= 1 + lump * noise.noise(v.co * 1.7 + Vector((seed, seed * 2, 0))) + lump * .4 * noise.noise(v.co * 4 + Vector((seed, 0, 9)))
        bm.transform(Matrix.Translation(c) @ Matrix.Diagonal((*r, 1)))
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
        return s.add(bm, col, angle=80, paint=paint, **k)
    def rock(s, c, r, col, seed=0, cuts=11, b=0.05, deep=.62, **k):
        """convex faceted chunk: icosphere cut by random planes, then bevelled"""
        r = r if isinstance(r, tuple) else (r, r, r); rnd = random.Random(seed)
        bm = bmesh.new(); bmesh.ops.create_icosphere(bm, subdivisions=3, radius=1)
        for _ in range(cuts):
            n = Vector((rnd.uniform(-1, 1), rnd.uniform(-1, 1), rnd.uniform(-1, 1))).normalized(); d = rnd.uniform(deep, max(.86, deep + .08))
            res = bmesh.ops.bisect_plane(bm, geom=bm.verts[:] + bm.edges[:] + bm.faces[:], plane_co=n * d, plane_no=n, clear_outer=True)
            ed = [g for g in res['geom_cut'] if isinstance(g, bmesh.types.BMEdge)]
            bmesh.ops.contextual_create(bm, geom=ed)
        bmesh.ops.dissolve_limit(bm, angle_limit=math.radians(24), verts=bm.verts, edges=bm.edges)
        bm.transform(Matrix.Translation(c) @ Matrix.Diagonal((*r, 1)))
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
        return s.add(bm, col, bevel=b, seg=2, angle=14, **k)
    def tube(s, pts, r, col, seg=12, closed=False, paint=None, smooth=6, **k):
        """round tube through points (catmull-rom); r number or function of t"""
        P = [Vector(p) for p in pts]; n = len(P); out = []
        rng = n if closed else n - 1
        for i in range(rng):
            p0 = P[(i - 1) % n] if closed or i > 0 else P[0] * 2 - P[1]
            p1, p2 = P[i], P[(i + 1) % n]
            p3 = P[(i + 2) % n] if closed or i + 2 < n else P[-1] * 2 - P[-2]
            for j in range(smooth):
                t = j / smooth
                out.append(.5 * ((2 * p1) + (p2 - p0) * t + (2 * p0 - 5 * p1 + 4 * p2 - p3) * t * t + (3 * p1 - p0 - 3 * p2 + p3) * t ** 3))
        if not closed: out.append(P[-1])
        m = len(out); bm = bmesh.new(); rows = []; up = None
        for i, p in enumerate(out):
            a = out[(i - 1) % m] if closed or i else out[0]; c = out[(i + 1) % m] if closed or i < m - 1 else out[-1]
            d = (c - a).normalized()
            if up is None: up = d.orthogonal().normalized()
            up = (up - d * up.dot(d)).normalized(); sd = d.cross(up)
            t = i / (m if closed else m - 1); rr = r(t) if callable(r) else r
            rows.append([bm.verts.new(p + (up * math.cos(q / seg * math.tau) + sd * math.sin(q / seg * math.tau)) * max(rr, 1e-4)) for q in range(seg)])
        for i in range(m if closed else m - 1):
            u, v = rows[i], rows[(i + 1) % m]
            for q in range(seg): bm.faces.new((u[q], u[(q + 1) % seg], v[(q + 1) % seg], v[q]))
        if not closed: bm.faces.new(rows[0]); bm.faces.new(rows[-1])
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
        return s.add(bm, col, paint=paint, **k)
    def torus(s, c, R, r, col, axis='y', seg=28, sm=12, paint=None, **k):
        pts = []
        for i in range(seg):
            a = i / seg * math.tau; x, y = math.cos(a) * R, math.sin(a) * R
            pts.append({'y': (x, 0, y), 'x': (0, x, y), 'z': (x, y, 0)}[axis])
        pts = [Vector(p) + Vector(c) for p in pts]
        return s.tube(pts, r, col, seg=sm, closed=True, smooth=1, paint=paint, **k)
    def text(s, ch, c, h, depth, col, b=0.015, face=-1, **k):
        """bold letter in the xy plane, facing -z (face=-1) or +z"""
        cu = bpy.data.curves.new('t', 'FONT'); cu.body = ch; cu.size = 1; cu.extrude = .5; cu.offset = 0.03
        cu.align_x = 'CENTER'; cu.resolution_u = 6
        o = bpy.data.objects.new('t', cu); bpy.context.collection.objects.link(o)
        me = bpy.data.meshes.new_from_object(o.evaluated_get(bpy.context.evaluated_depsgraph_get()))
        bm = bmesh.new(); bm.from_mesh(me); bpy.data.objects.remove(o)
        bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-4)
        ys = [v.co.y for v in bm.verts]; xs = [v.co.x for v in bm.verts]; H = max(ys) - min(ys)
        mx, my = (max(xs) + min(xs)) / 2, (max(ys) + min(ys)) / 2; f = h / H
        sx = f if face < 0 else -f
        for v in bm.verts: v.co = Vector(((v.co.x - mx) * sx, (v.co.y - my) * f, v.co.z * depth)) + Vector(c)
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
        return s.add(bm, col, bevel=b, seg=2, angle=40, **k)
    def gear(s, c, r, teeth, w, col, axis='z', hole=.3, tooth=.16, b=.03, **k):
        pts = []
        for i in range(teeth):
            a = i / teeth * math.tau; q = math.tau / teeth
            for f, rr in ((-.30, 1 - tooth), (-.20, 1), (.20, 1), (.30, 1 - tooth)): pts.append((math.cos(a + f * q) * r * rr, math.sin(a + f * q) * r * rr))
        s.prism(pts, w, col, b=b, axis=axis, c=c, **k)
        return s

def snowcap(m, c, sx, sz, h, seed=0, col=SNOW):
    """soft snow lying on something"""
    m.ball(c, (sx, h, sz), col, seg=20, rings=10, lump=.16, seed=seed, gloss=0.05)

# ------------------------------------------------------------------ finishing
def finish(m, ao=True, ground=None, maxedge=None, rays=40, dist=None, strength=.75):
    V, N, C, S, G, L, T = [], [], [], [], [], [], []
    if maxedge is None:
        ps = [v.co for p in m.parts for v in p[0].verts]; q = np.array([tuple(v) for v in ps]); maxedge = max(.3, float(np.linalg.norm(q.max(0) - q.min(0))) * .15)
    allv, allf = [], []; ready = []
    for bm, col, gloss, glow, angle, paint in m.parts:
        if maxedge:
            for _ in range(5):
                es = [e for e in bm.edges if e.calc_length() > maxedge]
                if not es: break
                bmesh.ops.subdivide_edges(bm, edges=es, cuts=1, use_grid_fill=True)
        bmesh.ops.triangulate(bm, faces=bm.faces)
        me = bpy.data.meshes.new('p'); bm.to_mesh(me); bm.free()
        me.polygons.foreach_set('use_smooth', [True] * len(me.polygons))
        me.set_sharp_from_angle(angle=math.radians(angle)); me.update()
        off = len(allv); allv += [v.co.copy() for v in me.vertices]; allf += [[off + i for i in p.vertices] for p in me.polygons]
        ready.append((me, col, gloss, glow, paint))
    if not allv: raise ValueError(m.name)
    lo = np.min(np.array(allv), 0); hi = np.max(np.array(allv), 0); size = float(np.linalg.norm(hi - lo)); dist = dist or min(max(size * .3, .25), 2.2)
    if ground is not None:
        o = len(allv); g = 40; allv += [Vector((-g, ground, -g)), Vector((g, ground, -g)), Vector((g, ground, g)), Vector((-g, ground, g))]; allf += [[o, o + 1, o + 2], [o, o + 2, o + 3]]
    tree = BVHTree.FromPolygons(allv, allf)
    dirs = []
    for i in range(rays):                        # cosine weighted hemisphere, fibonacci
        r = math.sqrt((i + .5) / rays); a = i * 2.399963; dirs.append((r * math.cos(a), r * math.sin(a), math.sqrt(1 - r * r)))
    for me, col, gloss, glow, paint in ready:
        nor = me.corner_normals; seen = {}; vs = me.vertices
        for p in me.polygons:
            if paint: pc = paint(p.center, p.normal)
            else: pc = col
            tri = []
            for li, vi in zip(p.loop_indices, p.vertices):
                n = nor[li].vector; key = (vi, round(n.x, 2), round(n.y, 2), round(n.z, 2), pc)
                if key not in seen:
                    seen[key] = len(V); co = vs[vi].co; k = 1.0
                    if ao and glow < .5:
                        t = n.orthogonal().normalized(); b = n.cross(t); hit = 0.0; o = co + n * .006 * max(size, .5) ** .5
                        for d in dirs:
                            q = tree.ray_cast(o, t * d[0] + b * d[1] + n * d[2], dist)
                            if q[0] is not None: hit += 1 - (q[3] / dist) ** 1.0 * .8
                        k = 1 - strength * hit / rays
                    V.append(tuple(co)); N.append(tuple(n)); L.append((gloss, glow)); G.append(k)
                    if isinstance(pc, str): S.append(SLOTS[pc]); C.append((1, 1, 1))
                    else: S.append(0); C.append(pc)
                tri.append(seen[key])
            T.append(tri)
        bpy.data.meshes.remove(me)
    V = np.array(V, np.float32); N = np.array(N, np.float32); T = np.array(T, np.int32)
    # make every triangle wind the way its normal points (Unity: clockwise seen from the front)
    g = np.cross(V[T[:, 1]] - V[T[:, 0]], V[T[:, 2]] - V[T[:, 0]]); flip = np.einsum('ij,ij->i', g, N[T].sum(1)) < 0
    T[flip] = T[flip][:, [0, 2, 1]]
    return dict(name=m.name, V=V, N=N, C=np.array(C, np.float32), S=np.array(S, np.uint8), AO=np.array(G, np.float32), L=np.array(L, np.float32), T=T)

def pack(models, path):
    """little endian: count, then per model: name, nv, nt, scale(3) offset(3), int16 pos, sbyte normal, rgb, slot, ao, gloss, glow, indices"""
    import struct
    with open(path, 'wb') as f:
        f.write(struct.pack('<i', len(models)))
        for d in models:
            nm = d['name'].encode(); f.write(struct.pack('<B', len(nm)) + nm)
            V = d['V']; lo, hi = V.min(0), V.max(0); mid = (lo + hi) / 2; ext = np.maximum((hi - lo) / 2, 1e-4)
            f.write(struct.pack('<ii6f', len(V), len(d['T']), *ext, *mid))
            f.write(np.round((V - mid) / ext * 32767).astype('<i2').tobytes())
            f.write(np.clip(np.round(d['N'] * 127), -127, 127).astype('i1').tobytes())
            f.write(np.clip(np.round(d['C'] * 255), 0, 255).astype('u1').tobytes())
            f.write(d['S'].tobytes()); f.write(np.clip(np.round(d['AO'] * 255), 0, 255).astype('u1').tobytes())
            f.write(np.clip(np.round(d['L'] * 255), 0, 255).astype('u1').tobytes())
            f.write(d['T'].astype('<i4' if len(V) > 65535 else '<u2').tobytes())

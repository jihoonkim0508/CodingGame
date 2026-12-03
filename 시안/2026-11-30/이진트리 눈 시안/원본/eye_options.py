# 이진트리 눈 시안: ten eye designs, each put on the approved 3차 VFX tree (depth 3) and rendered three ways.
#   blender -b --factory-startup -P eye_options.py -- <frames dir> [--only 0,3,5] [--shots face,34,battle]
#   then    python compose.py <frames dir>
# The model comes from 시안/2026-11-30/이진트리 모델링 3차 VFX/원본/binary_tree_vfx.py's own functions (run here, not copied). The root is
# built by its build_root() with only the eye, shine and brow pieces held back; everything else is the approved model.
# Each option then adds its eyes as two objects: "Eyes" (with the same navy inverted-hull outline) and "EyeInner" (shines,
# irises, pupils that sit on an outlined part, so they get no outline ring). Eye parts are modelled in a local face frame
# (u across, h out of the bark, w up) and wrapped onto the trunk's smooth curve, so they sit on the bark instead of floating.
# No eye part writes the glow AOV: the root never glows.
# External meshes (assets/, see 출처.txt) are welded, smoothed, scaled into place and given our cel palette and outline.
# Frames: <frames dir>/<option>/정면 얼굴.png, 3-4 보기.png, 전투 실제 크기.png (battle camera, 540x300 crop of 1920x1080, 1x).
import bpy, bmesh, math, os, sys
import numpy as np
from mathutils import Vector, Matrix

SRC = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "이진트리 모델링 3차 VFX", "원본", "binary_tree_vfx.py")
_code = open(SRC, encoding="utf-8").read()
exec(compile(_code[:_code.index("GLOW = 1.5")], SRC, "exec"))  # geometry, cel/AOV materials, hull, halo, compositor, aim, robot
GLOW, DEPTH = 1.5, 3
_a = sys.argv[sys.argv.index("--") + 1:]
FRAMES = os.path.abspath(_a[0])
ONLY = _a[_a.index("--only") + 1].split(",") if "--only" in _a else None
SHOTS = _a[_a.index("--shots") + 1].split(",") if "--shots" in _a else ["face", "34", "battle"]
ASSETS = os.path.join(os.path.dirname(os.path.abspath(__file__)), "assets")

COL.update({"sclera": "#f7f0de", "amber": "#cf842c", "pebble": "#4f4e60", "acorn": "#c79a68"})   # eye-only colours, added after the approved ones
MAT_KEYS[:] = list(COL)                                                          # old indices unchanged


# ---------------------------------------------------------------- the approved root without its eyes
def brows():
    """The approved bark-leaf brows (same call as build_root)."""
    out = []
    for s in (1, -1):
        _, n = on_trunk(1.05, -90 + s * 17, -.012)
        b, _ = on_trunk(1.16, -90 + s * 19, .0)
        out.append(leaf(b - Vector((s * .06, 0, -.02)), Vector((s, 0, .3)), .13, .035, "barkdark", up=n, bend=0))
    return out


def current_eyes():
    """The approved eyes and shines (same calls as build_root)."""
    m = []
    for s in (1, -1):
        e, n = on_trunk(1.05, -90 + s * 17, -.012)
        m.append(sphere(e, (.052, .035, .082), "eye", 24, 12))
        m.append(sphere(e + n * .032 + Vector((-.018, 0, .03)), (.019, .012, .022), "shine", 12, 6))
    return m


def root_without_eyes():
    g = globals()
    _sphere, _leaf = g["sphere"], g["leaf"]
    g["sphere"] = lambda c, r, mat, *a: bpy.data.meshes.new("skip") if mat in ("eye", "shine") else _sphere(c, r, mat, *a)
    g["leaf"] = lambda b, d, l, w, mat, **k: bpy.data.meshes.new("skip") if mat == "barkdark" else _leaf(b, d, l, w, mat, **k)
    try:
        ob = build_root()
    finally:
        g["sphere"], g["leaf"] = _sphere, _leaf
    # self-check: the held-back pieces are exactly the approved eyes, shines and brows
    full = build_root()
    held = current_eyes() + brows()
    n_held = sum(len(me.vertices) for me in held)
    for me in held:
        bpy.data.meshes.remove(me)
    assert len(full.data.vertices) == len(ob.data.vertices) + n_held, "root filter removed something besides the eyes"
    me = full.data; bpy.data.objects.remove(full); bpy.data.meshes.remove(me)
    return ob


# ---------------------------------------------------------------- the local face frame and its wrap onto the trunk
Z0 = 1.05


def r_smooth(z):
    t = (z - TRUNK_BASE) / (TRUNK_SIDE - TRUNK_BASE)
    return .29 + .1 * math.exp(-t * 7) - .015 * math.sin(math.pi * t)


def wrap(me, z0, deg0):
    """Local (u across, h out, w up) -> on the trunk round the eye centre (z0, deg0). The curve is the trunk's smooth one, sunk
    by the bark grooves' mean depth at the two eye spots (the same for both, so the eyes match), so eye shapes stay clean."""
    th0 = math.radians(deg0)
    off = sum(trunk_radius(z0, math.radians(-90 + s * (deg0 + 90))) for s in (1, -1)) / 2 - r_smooth(z0)
    rr = r_smooth(z0) + off
    bm = bmesh.new(); bm.from_mesh(me)
    for v in bm.verts:
        u, h, w = v.co
        th = th0 + u / rr
        n = Vector((math.cos(th), math.sin(th) / .9, 0)).normalized()
        v.co = trunk_point(z0 + w, th, r_smooth(z0 + w) + off) + n * h
    bmesh.ops.reverse_faces(bm, faces=bm.faces[:])   # local (u, h, w) -> world (x, -y, z) is a mirror
    bm.to_mesh(me); bm.free()
    return me


def turn(me, c, deg, axis="Y"):
    """Rotate about c: axis Y (the bark normal) turns counter-clockwise as seen from the front; axis X tips the top back."""
    a = math.radians(-deg if axis == "Y" else deg)
    me.transform(Matrix.Translation(c) @ Matrix.Rotation(a, 4, axis) @ Matrix.Translation(-Vector(c)))
    return me


def E(c, r, mat, rot=0, seg=24, rings=12):
    me = sphere(Vector(c), r, mat, seg, rings)
    return turn(me, Vector(c), rot) if rot else me


def on(c, r, du, dw, sink):
    """A point on the front of the ellipsoid (c, r), du across and dw up from its centre, sink below its surface."""
    c, r = Vector(c), Vector(r)
    k = max(0.0, 1 - (du / r.x) ** 2 - (dw / r.z) ** 2)
    return Vector((c.x + du, c.y + r.y * math.sqrt(k) - sink, c.z + dw))


def clip(me, co, no, keep_below):
    """Cut the mesh with a plane and cap the hole (an eye under a lid line)."""
    bm = bmesh.new(); bm.from_mesh(me)
    mat = next(iter(bm.faces)).material_index
    r = bmesh.ops.bisect_plane(bm, geom=bm.verts[:] + bm.edges[:] + bm.faces[:], plane_co=Vector(co), plane_no=Vector(no),
                               clear_outer=keep_below, clear_inner=not keep_below)
    cut = [e for e in r["geom_cut"] if isinstance(e, bmesh.types.BMEdge)]
    new = bmesh.ops.holes_fill(bm, edges=cut, sides=0)["faces"]
    for f in bm.faces:
        f.material_index = mat
    for f in new:
        f.smooth = False
    bm.to_mesh(me); bm.free()
    return me


def ring(a, b, r, h, mat, seg=48, sides=12):
    """An elliptical torus in the u-w plane (half-axes a, b; tube radius r) at height h."""
    def fill(bm):
        rows = []
        for i in range(seg):
            p = 2 * math.pi * i / seg
            c = Vector((a * math.cos(p), h, b * math.sin(p)))
            d = Vector((b * math.cos(p), 0, a * math.sin(p))).normalized()   # outward normal of the ellipse
            rows.append([bm.verts.new(c + r * (math.cos(q) * d + math.sin(q) * Vector((0, 1, 0))))
                         for q in (2 * math.pi * k / sides for k in range(sides))])
        for i in range(seg):
            A, B = rows[i], rows[(i + 1) % seg]
            for k in range(sides):
                bm.faces.new((A[k], B[k], B[(k + 1) % sides], A[(k + 1) % sides]))
    return piece(fill, mat)


# ---------------------------------------------------------------- external meshes: weld, smooth, normalise
def load_glb(path):
    before = set(bpy.data.objects)
    bpy.ops.import_scene.gltf(filepath=path)
    new = [o for o in bpy.data.objects if o not in before]
    bm = bmesh.new()
    for o in new:
        if o.type == "MESH":
            me = o.data.copy(); me.transform(o.matrix_world); bm.from_mesh(me); bpy.data.meshes.remove(me)
    for o in new:
        bpy.data.objects.remove(o)
    size = max(max(v.co[i] for v in bm.verts) - min(v.co[i] for v in bm.verts) for i in range(3))
    bmesh.ops.remove_doubles(bm, verts=bm.verts[:], dist=size * 1e-4)
    bmesh.ops.transform(bm, matrix=Matrix.Scale(1 / size, 4), verts=bm.verts[:])
    return bm


def islands(bm):
    seen, out = set(), []
    for v in bm.verts:
        if v in seen:
            continue
        grp, st = [v], [v]; seen.add(v)
        while st:
            x = st.pop()
            for e in x.link_edges:
                y = e.other_vert(x)
                if y not in seen:
                    seen.add(y); st.append(y); grp.append(y)
        out.append(grp)
    return out


def keep_only(bm, verts):
    keep = set(verts)
    bmesh.ops.delete(bm, geom=[v for v in bm.verts if v not in keep], context="VERTS")


def subsurf(bm, levels):
    return modify(bm, "SUBSURF", levels=levels, render_levels=levels)


def modify(bm, kind, **props):
    """Run one Blender modifier over a bmesh; returns a new bmesh."""
    me = bpy.data.meshes.new("t"); bm.to_mesh(me)
    for p in me.polygons:
        p.use_smooth = True
    ob = bpy.data.objects.new("t", me); bpy.context.scene.collection.objects.link(ob)
    mod = ob.modifiers.new("m", kind)
    for k, v in props.items():
        setattr(mod, k, v)
    out = bpy.data.meshes.new_from_object(ob.evaluated_get(bpy.context.evaluated_depsgraph_get()))
    bpy.data.objects.remove(ob); bpy.data.meshes.remove(me)
    bm2 = bmesh.new(); bm2.from_mesh(out); bpy.data.meshes.remove(out)
    return bm2


def normalise(bm, uniform=False):
    """Centre on the bounding box and scale to half-extents 1 (per axis, or by the largest of x and z when uniform)."""
    lo = Vector([min(v.co[i] for v in bm.verts) for i in range(3)]); hi = Vector([max(v.co[i] for v in bm.verts) for i in range(3)])
    half = (hi - lo) / 2
    k = Vector((max(half.x, half.z),) * 3) if uniform else half
    bmesh.ops.transform(bm, matrix=Matrix.Diagonal((1 / k.x, 1 / k.y, 1 / k.z, 1)) @ Matrix.Translation(-(lo + hi) / 2), verts=bm.verts[:])
    me = bpy.data.meshes.new("tmpl"); bm.to_mesh(me); bm.free()
    return me


def orient(bm, R):
    bmesh.ops.transform(bm, matrix=R.to_4x4(), verts=bm.verts[:])


def pca(bm):
    P = np.array([v.co[:] for v in bm.verts]); c = P.mean(0)
    w, V = np.linalg.eigh(np.cov((P - c).T))
    return Vector(c), [Vector(V[:, i]) for i in (2, 1, 0)]   # longest, middle, shortest


def tmpl_acorn_cap():
    """Poly Pizza 'Acorn': keep the cap (material 1) and its stalk, cap axis up, stalk leaning to +u, rim centre at the origin."""
    bm = load_glb(os.path.join(ASSETS, "acorn_polygoogle", "acorn_polygoogle.glb"))
    nut = [v.co.copy() for f in bm.faces if f.material_index == 0 for v in f.verts]
    capv = {v for f in bm.faces if f.material_index == 1 for v in f.verts}
    axis = (sum((v.co for v in capv), Vector()) / len(capv) - sum(nut, Vector()) / len(nut)).normalized()
    bmesh.ops.delete(bm, geom=[f for f in bm.faces if f.material_index == 0], context="FACES")
    orient(bm, axis.rotation_difference(Vector((0, 0, 1))).to_matrix())
    tip = max(bm.verts, key=lambda v: v.co.z).co
    mid = sum((v.co for v in bm.verts), Vector()) / len(bm.verts)
    d = (tip - mid).to_2d()
    orient(bm, Matrix.Rotation(-math.atan2(d.y, d.x), 3, "Z"))
    bm2 = subsurf(bm, 1); bm.free()
    lo = min(v.co.z for v in bm2.verts)
    xs = [v.co.x for v in bm2.verts if v.co.z < lo + .15]; ys = [v.co.y for v in bm2.verts if v.co.z < lo + .15]
    c = Vector(((min(xs) + max(xs)) / 2, (min(ys) + max(ys)) / 2, lo))
    k = (max(xs) - min(xs)) / 2
    bmesh.ops.transform(bm2, matrix=Matrix.Scale(1 / k, 4) @ Matrix.Translation(-c), verts=bm2.verts[:])
    me = bpy.data.meshes.new("cap"); bm2.to_mesh(me); bm2.free()
    return me   # rim half-width 1, rim centre at the origin, opening down


def tmpl_seed():
    """Poly Pizza 'Squash seed': one seed, round end up, point down, smoothed, half-extents 1."""
    bm = load_glb(os.path.join(ASSETS, "squash_seed_apelab", "squash_seed_apelab.glb"))
    keep_only(bm, max(islands(bm), key=len))
    c, (L, W, N) = pca(bm)
    bmesh.ops.transform(bm, matrix=Matrix.Translation(-c), verts=bm.verts[:])
    orient(bm, Matrix((W, N, W.cross(N))))     # long axis -> w (up), thin axis -> h
    zs = [v.co.z for v in bm.verts]; z0, z1 = min(zs), max(zs)

    def width(a, b):
        x = [v.co.x for v in bm.verts if a <= v.co.z <= b]
        return (max(x) - min(x)) if len(x) > 1 else 0
    if width(z1 - .25 * (z1 - z0), z1) < width(z0, z0 + .25 * (z1 - z0)):  # the point is the narrow end: put it down
        orient(bm, Matrix.Rotation(math.pi, 3, "Y"))
    bm2 = subsurf(bm, 2); bm.free()
    return normalise(bm2)


def tmpl_pebble():
    """Poly Pizza 'Rock Path Round Small' (Quaternius): the most evenly rounded stone, flat face out (+h), long axis up."""
    bm = load_glb(os.path.join(ASSETS, "rock_path_round_small_quaternius", "rock_path_round_small_quaternius.glb"))

    def lumpiness(g):   # spread of the outline's radius once the stone is stretched to a circle
        P = np.array([(v.co.x, v.co.y) for v in g]); P -= P.mean(0)
        w, V = np.linalg.eigh(np.cov(P.T))
        Q = (P @ V) / np.sqrt(w)
        ang, rad = np.arctan2(Q[:, 1], Q[:, 0]), np.hypot(Q[:, 0], Q[:, 1])
        edge = [rad[(ang >= a) & (ang < a + .5)].max() for a in np.arange(-math.pi, math.pi, .5) if ((ang >= a) & (ang < a + .5)).any()]
        return np.std(edge) / np.mean(edge)
    keep_only(bm, min(islands(bm), key=lumpiness))
    orient(bm, Matrix.Rotation(math.radians(-90), 3, "X"))   # the stone's top (+z) -> +h
    P = np.array([(v.co.x, v.co.z) for v in bm.verts]); P -= P.mean(0)
    w, V = np.linalg.eigh(np.cov(P.T))
    a = math.atan2(V[1, 1], V[0, 1])                          # long axis angle in the u-w plane -> straight up
    orient(bm, Matrix.Rotation(-(math.pi / 2 - a), 3, "Y"))
    bm2 = subsurf(bm, 3); bm.free()
    for _ in range(40):   # wear the cut-stone corners down into a river pebble
        bmesh.ops.smooth_vert(bm2, verts=bm2.verts[:], factor=.5, use_axis_x=True, use_axis_y=True, use_axis_z=True)
    # pull its outline 75% of the way to an oval: still a lopsided stone, no straight cut edges
    P = np.array([(v.co.x, v.co.z) for v in bm2.verts]); c = (P.min(0) + P.max(0)) / 2; P -= c
    A, B = (P.max(0) - P.min(0)) / 2
    ang, rad = np.arctan2(P[:, 1], P[:, 0]), np.hypot(P[:, 0], P[:, 1])
    bins = np.linspace(-math.pi, math.pi, 37)
    edge = np.array([rad[(ang >= bins[i]) & (ang < bins[i + 1])].max() for i in range(36)])
    edge = (np.roll(edge, 1) + 2 * edge + np.roll(edge, -1)) / 4
    e = np.interp(ang, (bins[:-1] + bins[1:]) / 2, edge, period=2 * math.pi)
    oval = A * B / np.hypot(B * np.cos(ang), A * np.sin(ang))
    f = .25 + .75 * oval / e
    for v, k, (x, z) in zip(bm2.verts, f, P):
        v.co.x, v.co.z = c[0] + x * k, c[1] + z * k
    return normalise(bm2)


def place(tmpl, s, mat, scale, at, rot=0.0, tip=0.0):
    """A template copy: scaled, tipped back (top into the bark) by `tip`, turned by `rot` (CCW from the front), moved to `at`,
    all given for the right eye (s = 1) and mirrored whole for the left; our material, smooth."""
    bm = bmesh.new(); bm.from_mesh(tmpl)
    M = Matrix.Translation(at) @ Matrix.Rotation(math.radians(-rot), 4, "Y") @ Matrix.Rotation(math.radians(tip), 4, "X") @ Matrix.Diagonal((*scale, 1))
    if s < 0:
        M = Matrix.Diagonal((-1, 1, 1, 1)) @ M
    bmesh.ops.transform(bm, matrix=M, verts=bm.verts[:])
    if s < 0:
        bmesh.ops.reverse_faces(bm, faces=bm.faces[:])
    for f in bm.faces:
        f.material_index = MAT_KEYS.index(mat); f.smooth = True
    me = bpy.data.meshes.new("placed"); bm.to_mesh(me); bm.free()
    return me


# ---------------------------------------------------------------- the ten options: each returns (outlined, inner) in the local frame
def o1(s):   # 반짝 왕눈: bigger rounder glossy eyes, a big and a small shine
    c, r = Vector((0, -.012, -.004)), Vector((.064, .038, .088))
    return [E(c, r, "eye")], [E(on(c, r, -.024, .03, .004), (.025, .01, .028), "shine", rot=-25),
                              E(on(c, r, .026, -.04, .003), (.011, .008, .012), "shine", 12, 6)]


def o2(s):   # 옹이 구멍 눈: a raised bark rim round a dark knot hollow, a small bright pupil
    hol = Vector((0, -.016, 0)), Vector((.048, .022, .066))
    pc = on(*hol, 0, .012, .006)
    return [ring(.054, .072, .014, .0, "barkdark")], [E(*hol, "eye"), E(pc, (.019, .011, .021), "sclera", 16, 8)]


def o3(s):   # 졸린 반눈: a bark eyelid (bark itself, no outline) over the upper part, drooping a little outward; it hides the
             # eye's outline above the lid line but stands only a little proud of the eye, so the battle camera still sees it
    c, r = Vector((0, -.012, 0)), Vector((.062, .037, .088))
    a = math.radians(8)
    lid = clip(E(c, r + Vector((.014, .004, .014)), "bark", seg=32, rings=16), (0, 0, .01), (s * math.sin(a), 0, math.cos(a)), keep_below=False)
    return [E(c, r, "eye")], [lid, E(on(c, r, -.022, -.03, .002), (.015, .008, .015), "shine", 12, 6)]


def o4(s):   # 웃는 초승달 눈: carved happy arcs, thick in the middle, no brows
    pts = [Vector((.052 * math.cos(t), .0, -.022 + .05 * math.sin(t))) for t in (math.radians(14 + 152 * i / 23) for i in range(24))]
    rad = lambda u: .002 + .018 * math.sin(math.pi * u) ** .6
    return [tube(pts, rad, "eye", 14)], []


def o5(s):   # 도토리 모자 눈: a round eye wearing an acorn cap as its lid (external: Acorn)
    c, r = Vector((0, -.012, -.016)), Vector((.056, .036, .074))
    cap = place(CAP, s, "acorn", (.06, .06, .06), (0, .014, .026), rot=-10, tip=0)
    return [E(c, r, "eye"), cap], [E(on(c, r, -.02, -.024, .002), (.015, .009, .016), "shine", 12, 6)]


def o6(s):   # 조약돌 눈: a flat dark river pebble set into the bark (external: Rock Path Round Small)
    peb = place(PEBBLE, s, "pebble", (.056, .016, .074), (0, .002, 0), rot=-6)
    return [peb], [E((-.02, .015, .032), (.016, .006, .018), "shine", 12, 6)]


def o7(s):   # 씨앗 눈: glossy dark-brown seeds, round end up, points leaning in a little (external: Squash seed)
    seed = place(SEED, s, "heart", (.042, .02, .074), (0, -.004, 0), rot=-8)
    return [seed], [E((-.014 + s * .004, .012, .03), (.016, .006, .018), "shine", 12, 6)]


def o8(s):   # 호박 수액 눈: a domed amber iris (not glowing) with a dark pupil, on the dark eye
    c, r = Vector((0, -.012, 0)), Vector((.054, .035, .08))
    ic, ir = on(c, r, 0, -.008, .01), Vector((.044, .016, .064))
    pc, pr = on(ic, ir, 0, .006, .006), Vector((.025, .008, .034))
    return [E(c, r, "eye")], [E(ic, ir, "amber"), E(pc, pr, "eye"),
                              E(on(pc, pr, -.013, .016, .002), (.015, .006, .017), "shine", 12, 6),
                              E(on(ic, ir, .02, -.034, .002), (.007, .004, .008), "shine", 12, 6)]


def o9(s):   # 잎사귀 눈꺼풀 눈: eyes cut by a slanted line under a leaf lid made like the tree's own sprout and twig leaves
    c, r = Vector((0, -.012, -.008)), Vector((.056, .035, .08))
    a, w0, t = math.radians(20), .02, math.radians(28)
    eye = clip(E(c, r, "eye", seg=32, rings=16), (0, 0, w0), (-s * math.sin(a), 0, math.cos(a)), keep_below=True)
    lid = leaf(Vector((-s * .056, .012, w0 - .056 * math.tan(a) + .006)), Vector((s * math.cos(a), 0, math.sin(a))), .135, .03,
               "sprout", up=(0, math.cos(t), math.sin(t)), bend=.12)
    return [eye, lid], [E(on(c, r, -.02, -.034, .002), (.013, .008, .014), "shine", 12, 6)]


def o10(s):  # 속살 흰자 눈: pale sapwood whites, big dark pupils looking in a little
    c, r = Vector((0, -.012, 0)), Vector((.058, .036, .082))
    pc, pr = on(c, r, -s * .012, -.01, .006), Vector((.032, .01, .046))
    return [E(c, r, "sclera")], [E(pc, pr, "eye", 16, 8), E(on(pc, pr, -.011, .016, .002), (.011, .006, .012), "shine", 12, 6)]


# key, name, builder, degrees off the front, keep the approved brows
OPTIONS = [("0", "현재", None, 17, True),
           ("1", "반짝 왕눈", o1, 18.5, True),
           ("2", "옹이 구멍 눈", o2, 17, True),
           ("3", "졸린 반눈", o3, 18, True),
           ("4", "웃는 초승달 눈", o4, 17, False),
           ("5", "도토리 모자 눈", o5, 17, False),
           ("6", "조약돌 눈", o6, 17, True),
           ("7", "씨앗 눈", o7, 17, True),
           ("8", "호박 수액 눈", o8, 17, True),
           ("9", "잎사귀 눈꺼풀 눈", o9, 17, False),
           ("10", "속살 흰자 눈", o10, 17, True)]


def add_eyes(opt, root):
    key, name, fn, deg, keep_brows = opt
    if fn is None:
        outlined, inner = current_eyes() + brows(), []
    else:
        outlined, inner = [], []
        for s in (1, -1):
            o, i = fn(s)
            outlined += [wrap(me, Z0, -90 + s * deg) for me in o]
            inner += [wrap(me, Z0, -90 + s * deg) for me in i]
        if keep_brows:
            outlined += brows()
    objs = [part("Eyes", outlined, root)]
    objs.append(hull(objs[0]))
    if inner:
        objs.append(part("EyeInner", inner, root))
    return objs


def drop(objs):
    for ob in objs:
        me = ob.data; bpy.data.objects.remove(ob); bpy.data.meshes.remove(me)


# ---------------------------------------------------------------- scene (as binary_tree_vfx.py's depth-3 pass)
bpy.ops.wm.read_factory_settings(use_empty=True)
sc = bpy.context.scene
MATS = {k: cel(k, v, glow=k == "glow", aov=(("glow", 2.2),) if k == "glow" else ()) for k, v in COL.items()}
HALOS = [cel("halo1", COL["glow"], alpha=.22), cel("halo2", COL["glow"], alpha=.08)]
CAP, SEED, PEBBLE = tmpl_acorn_cap(), tmpl_seed(), tmpl_pebble()
tree = [root_without_eyes()] + build_legs()
for d in range(2, DEPTH + 1):
    for s in range(1 << (d - 1)):
        tree += [build_branch(d, s), build_node(d, s, d == DEPTH)]
root = bpy.data.objects.new("BinaryTreeVFX", None); sc.collection.objects.link(root)
for o in tree:
    o.parent = root
sc.render.engine = "BLENDER_EEVEE"
sc.view_settings.view_transform = "Standard"; sc.view_settings.look = "None"
sc.eevee.taa_render_samples = 32
sc.world = bpy.data.worlds.new("Grey"); sc.world.use_nodes = True
next(n for n in sc.world.node_tree.nodes if n.type == "BACKGROUND").inputs[0].default_value = (.71, .72, .76, 1)
cam = bpy.data.objects.new("Cam", bpy.data.cameras.new("Cam")); sc.collection.objects.link(cam); sc.camera = cam
for o in tree:
    hull(o)
for s in range(1 << (DEPTH - 1)):
    for h in halo(spot(DEPTH, s), radius(DEPTH)):
        h.parent = root
compositor(sc)

todo = [o for o in OPTIONS if ONLY is None or o[0] in ONLY]
mid = Vector((0, .05, 1.15))
for opt in todo:
    OUT = os.path.join(FRAMES, opt[0]); os.makedirs(OUT, exist_ok=True)
    eyes = add_eyes(opt, root)
    if "face" in SHOTS:   # the 정면 angle, framed on the face
        aim(cam, Vector((.017, 0, 1.055)), 5, 9.5, lens=470); shot("정면 얼굴", 1100, 1100)
    if "34" in SHOTS:
        aim(cam, mid, 16, 9.5, lens=70, yaw=32); shot("3-4 보기", 1400, 1400)
    drop(eyes)
    print("[eyes]", opt[0], opt[1])

if "battle" in SHOTS:   # the 로봇과 크기 비교 set-up: robots, the tree at its game size, the battle camera, 1x
    for x, (fbx, tex) in zip((-3.6, -2.3, 3.7), (("AttackRobot", "MeleeRobot"), ("ShotRobot", "RangedRobot"), ("TankRobot", "TankRobot"))):
        robot(rf"{MODELS}\FBX\{fbx}.fbx", rf"{MODELS}\Textures\{tex}_Albedo.tga", (x, 0, 0))
    shooter = [o for o in bpy.data.objects if o.name.startswith("RangedRobot") and o.type == "MESH"]
    robot_top = max((o.matrix_world @ Vector(c)).z for o in shooter for c in o.bound_box)
    root.scale = (.75 * robot_top / (TRUNK_SIDE + TRUNK_DOME),) * 3
    aim(cam, (0, .3, 1.1), 47.5, 32.9, fov=41.34)
    sc.render.use_border = True; sc.render.use_crop_to_border = True
    sc.render.border_min_x, sc.render.border_max_x = .5 - 270 / 1920, .5 + 270 / 1920
    sc.render.border_min_y, sc.render.border_max_y = .5 - 150 / 1080, .5 + 150 / 1080
    for opt in todo:
        OUT = os.path.join(FRAMES, opt[0])
        eyes = add_eyes(opt, root)
        shot("전투 실제 크기", 1920, 1080)
        drop(eyes)
        print("[eyes] battle", opt[0])
print("[eyes] wrote", FRAMES)

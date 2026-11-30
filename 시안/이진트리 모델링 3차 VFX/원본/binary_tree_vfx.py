# 이진트리 몬스터 3차 (VFX): the 2차 자연물 tree (same model) with glow effects on the yellow leaf nodes, drawn for a tree of
# depth 1, 2 and 3. The leaves of a depth-d tree are its depth-d nodes (depth 1: the root alone, which never glows).
#   blender -b --factory-startup -P binary_tree_vfx.py -- <out dir> [--depths 1,2,3]
# Into <out dir>/깊이 N: 정면, 3-4 보기, 전투 카메라 각도, 로봇과 크기 비교 (battle camera, a crop shown 3x).
# VFX (all render-side; the model is 2차's): the glowing foliage writes its light into a "glow" AOV that only the glow
# objects write, so a compositor Bloom spreads light round them and nothing else (the robots' white does not bloom);
# sparkle points write a "spark" AOV that a Streaks glare turns into four-point twinkles; floating pollen motes and two
# soft halo shells round each leaf. BinaryTreeVFX.blend (depth 3, compositor included) is saved next to this script.
import bpy, bmesh, math, os, random, sys
import numpy as np
from mathutils import Vector, Matrix

ARGS = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.abspath(ARGS[0] if ARGS and not ARGS[0].startswith("--") else HERE)
DEPTHS = [int(x) for x in ARGS[ARGS.index("--depths") + 1].split(",")] if "--depths" in ARGS else [1, 2, 3]
DEPTH = 3
MODELS = r"C:\Dev\CodingGame\Assets\!_Project\Resources\Models\CharacterAnimation"
os.makedirs(OUT, exist_ok=True)

COL = {  # sRGB hex
    "bark": "#a9724a",      # trunk, roots, branches
    "barkdark": "#6f4630",  # knots, brows
    "groove": "#7c4d33",    # bark groove floors
    "heart": "#4a2c1e",     # knot holes, mouth
    "leaf": "#62c25e",      # inner foliage
    "sprout": "#86d65f",    # the sprout on the head, twig leaves
    "glow": "#ffd23c",      # leaf nodes
    "eye": "#1c1824",
    "shine": "#ffffff",
    "line": "#2b2440",      # outline navy
}
MAT_KEYS = list(COL)
LIGHT = Vector((-.45, -.75, .65)).normalized()
TRUNK_BASE, TRUNK_SIDE, TRUNK_DOME = .02, 1.24, .2   # trunk: bottom, where the dome starts, dome height


def lin(h):
    return tuple((c / 12.92) if c <= .04045 else ((c + .055) / 1.055) ** 2.4 for c in (int(h[i:i + 2], 16) / 255 for i in (1, 3, 5)))


# ---------------------------------------------------------------- geometry helpers (one temp bmesh per primitive)
def piece(fill, mat, smooth=True):
    bm = bmesh.new()
    fill(bm)
    for f in bm.faces:
        f.material_index = MAT_KEYS.index(mat)
        f.smooth = smooth
    me = bpy.data.meshes.new("tmp")
    bm.to_mesh(me)
    bm.free()
    return me


def basis(x_dir, up):
    """Rotation whose local X is x_dir and local Z is as close to `up` as it can be."""
    d = Vector(x_dir).normalized()
    n = Vector(up) - d * Vector(up).dot(d)
    n = n.normalized() if n.length > 1e-6 else d.orthogonal().normalized()
    return Matrix((d, n.cross(d), n)).transposed()


def sphere(c, r, mat, seg=24, rings=12):
    r = r if isinstance(r, (tuple, list, Vector)) else (r, r, r)
    m = Matrix.Translation(c) @ Matrix.Diagonal((*r, 1))
    return piece(lambda bm: bmesh.ops.create_uvsphere(bm, u_segments=seg, v_segments=rings, radius=1, matrix=m), mat)


def bezier(p0, p1, p2, p3, n):
    p0, p1, p2, p3 = map(Vector, (p0, p1, p2, p3))
    return [((1 - t) ** 3) * p0 + 3 * ((1 - t) ** 2) * t * p1 + 3 * (1 - t) * t * t * p2 + t ** 3 * p3
            for t in (i / (n - 1) for i in range(n))]


def tube(pts, radius, mat, sides=14, wobble=0.0):
    """A round tube along pts; radius(t) for t in 0..1; wobble adds slow lumps so a branch is not a pipe; capped ends."""
    def fill(bm):
        tang = [(pts[min(i + 1, len(pts) - 1)] - pts[max(i - 1, 0)]).normalized() for i in range(len(pts))]
        side = tang[0].orthogonal().normalized()
        rings = []
        for i, (p, t) in enumerate(zip(pts, tang)):
            side = (side - t * side.dot(t)).normalized()
            up = t.cross(side)
            u = i / (len(pts) - 1)
            r = radius(u) * (1 + wobble * math.sin(u * 17.0 + 1.3) * math.sin(u * 7.0))
            rings.append([bm.verts.new(p + r * (1 + .06 * math.cos(5 * a + u * 3)) * (math.cos(a) * side + math.sin(a) * up))
                          for a in (2 * math.pi * k / sides for k in range(sides))])
        for a, b in zip(rings, rings[1:]):
            for k in range(sides):
                bm.faces.new((a[k], a[(k + 1) % sides], b[(k + 1) % sides], b[k]))
        bm.faces.new(rings[0][::-1]); bm.faces.new(rings[-1])
    return piece(fill, mat)


def leaf(base, direction, length, width, mat, up=(0, 0, 1), bend=.3):
    """A leaf: a flattened sphere stretched along `direction`, pointed at the tip, a little cupped and bent up."""
    def fill(bm):
        bmesh.ops.create_uvsphere(bm, u_segments=14, v_segments=8, radius=1)
        for v in bm.verts:
            x, y, z = v.co
            u = (x + 1) / 2
            v.co = Vector((u * length,
                           y * width * (1 - max(0.0, x) ** 1.6) * (.35 + .65 * min(1.0, u * 3)),
                           z * width * .18 + bend * length * u * u + .25 * width * y * y))
        bmesh.ops.transform(bm, matrix=Matrix.Translation(base) @ basis(direction, up).to_4x4(), verts=bm.verts)
    return piece(fill, mat)


def fib_dirs(n, seed):
    rot = Matrix.Rotation(seed, 3, "Z") @ Matrix.Rotation(seed * .7 + .3, 3, "X")
    out = []
    for i in range(n):
        z = 1 - 2 * (i + .5) / n
        a = i * math.pi * (3 - math.sqrt(5))
        out.append(rot @ Vector((math.cos(a) * math.sqrt(1 - z * z), math.sin(a) * math.sqrt(1 - z * z), z)))
    return out


def foliage(c, R, mat, seed, lobes=13, cap=44, subdiv=4):
    """A leafy clump: an icosphere pushed out into round lobes (a cloud of leaf bunches), a little flatter underneath."""
    dirs = fib_dirs(lobes, seed)
    ca = math.radians(cap)

    def fill(bm):
        bmesh.ops.create_icosphere(bm, subdivisions=subdiv, radius=1)
        for v in bm.verts:
            n = v.co.normalized()
            h = 0.0
            for l in dirs:
                th = math.acos(max(-1.0, min(1.0, n.dot(l))))
                if th < ca:
                    h = max(h, math.sqrt(1 - (th / ca) ** 2))
            r = R * (.7 + .32 * h)
            v.co = c + Vector((n.x * r, n.y * r, n.z * r * (.9 if n.z < 0 else 1.0)))
    return piece(fill, mat), dirs


def part(name, meshes, parent=None):
    bm = bmesh.new()
    for me in meshes:
        bm.from_mesh(me)
        bpy.data.meshes.remove(me)
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    for k in MAT_KEYS:
        me.materials.append(MATS[k])
    ob = bpy.data.objects.new(name, me)
    bpy.context.scene.collection.objects.link(ob)
    ob.parent = parent
    return ob


# ---------------------------------------------------------------- the trunk (root)
def trunk_radius(z, theta):
    """Trunk cross-section radius at height z and angle theta (front = -90°): a flared base, a slight waist, vertical bark
    grooves that wander a little, smoothed away on the face."""
    t = (z - TRUNK_BASE) / (TRUNK_SIDE - TRUNK_BASE)
    r = .29 + .1 * math.exp(-t * 7) - .015 * math.sin(math.pi * t)
    groove = .11 * groove_depth(z, theta)
    face = math.exp(-((math.degrees(theta) + 90) / 38) ** 2) * math.exp(-((z - 1.02) / .2) ** 2)
    return r * (1 - groove * (1 - .95 * face))


def groove_depth(z, theta):
    """0 on the bark ridges, 1 at the bottom of a groove: 9 narrow grooves that wander as they go up."""
    return (.5 + .5 * math.cos(9 * theta + 1.6 * math.sin(4.2 * z) + .8)) ** 4


def trunk_point(z, theta, r=None):
    r = trunk_radius(z, theta) if r is None else r
    bendx = .035 * math.sin(math.pi * (z - TRUNK_BASE) / (TRUNK_SIDE - TRUNK_BASE))
    return Vector((bendx + r * math.cos(theta), .9 * r * math.sin(theta), z))


def trunk():
    def fill(bm):
        sides, nz, nd = 64, 36, 8
        rings = []
        for i in range(nz + 1):
            z = TRUNK_BASE + (TRUNK_SIDE - TRUNK_BASE) * i / nz
            rings.append([bm.verts.new(trunk_point(z, 2 * math.pi * k / sides)) for k in range(sides)])
        for j in range(1, nd):  # the dome: the grooves fade out as it rounds over
            a = math.pi / 2 * j / nd
            z = TRUNK_SIDE + TRUNK_DOME * math.sin(a)
            ring = []
            for k in range(sides):
                th = 2 * math.pi * k / sides
                r = trunk_radius(TRUNK_SIDE, th) * math.cos(a)
                ring.append(bm.verts.new(trunk_point(TRUNK_SIDE, th, r) + Vector((0, 0, z - TRUNK_SIDE))))
            rings.append(ring)
        for a, b in zip(rings, rings[1:]):
            for k in range(sides):
                bm.faces.new((a[k], a[(k + 1) % sides], b[(k + 1) % sides], b[k]))
        top = bm.verts.new(trunk_point(TRUNK_SIDE, 0, 0) + Vector((0, 0, TRUNK_DOME)))
        for k in range(sides):
            bm.faces.new((rings[-1][k], rings[-1][(k + 1) % sides], top))
        bm.faces.new(rings[0][::-1])
        groove = MAT_KEYS.index("groove")
        for f in bm.faces:  # groove floors on the sides (not the face, not the dome) a shade darker
            c = f.calc_center_median()
            th = math.atan2(c.y / .9, c.x)
            face = math.exp(-((math.degrees(th) + 90) / 38) ** 2) * math.exp(-((c.z - 1.02) / .2) ** 2)
            if c.z < TRUNK_SIDE - .02 and groove_depth(c.z, th) > .55 and face < .3:
                f.material_index = groove
    return piece(fill, "bark")


def on_trunk(z, deg, out=0.0):
    th = math.radians(deg)
    p = trunk_point(z, th)
    n = Vector((math.cos(th), math.sin(th) / .9, 0)).normalized()
    return p + n * out, n


def build_root():
    """The trunk with its face (big round eyes with a shine, bark brows, a small mouth), two knots, a sprout on top."""
    m = [trunk()]
    for s in (1, -1):
        deg = -90 + s * 17
        e, n = on_trunk(1.05, deg, -.012)
        m.append(sphere(e, (.052, .035, .082), "eye", 24, 12))
        m.append(sphere(e + n * .032 + Vector((-.018, 0, .03)), (.019, .012, .022), "shine", 12, 6))
        b, _ = on_trunk(1.16, -90 + s * 19, .0)
        m.append(leaf(b - Vector((s * .06, 0, -.02)), Vector((s, 0, .3)), .13, .035, "barkdark", up=n, bend=0))
    mo, n = on_trunk(.93, -90, -.01)
    m.append(sphere(mo, (.04, .02, .022), "heart", 16, 8))
    for z, deg, size in ((.66, -20, .9), (.82, 160, .8), (.5, 70, .7)):   # knots
        k, n = on_trunk(z, deg, -.01)
        m.append(sphere(k, Vector((.06, .06, .085)) * size, "barkdark", 16, 10))
        m.append(sphere(k + n * .035 * size, Vector((.028, .028, .045)) * size, "heart", 12, 8))
    top = Vector((.02, 0, TRUNK_SIDE + TRUNK_DOME - .03))
    stem = bezier(top, top + Vector((0, 0, .08)), top + Vector((.03, 0, .14)), top + Vector((.05, .01, .2)), 10)
    m.append(tube(stem, lambda u: .028 - .01 * u, "sprout", 10))
    for s in (1, -1):
        m.append(leaf(stem[-1], Vector((s * 1, .1, .55)), .2, .075, "sprout", up=(0, -.3, 1), bend=.25))
    return part("Root", m)


def build_legs():
    """Five roots out of the trunk's base, running out along the ground to a point, each its own length (one object
    each, so they can step)."""
    legs = []
    for i, (deg, reach) in enumerate(((-120, .62), (-62, .58), (12, .55), (168, .52), (95, .5))):
        a = math.radians(deg)
        out = Vector((math.cos(a), math.sin(a) * .85, 0))
        p0 = Vector((0, 0, .45)) + out * .12
        p3 = Vector((0, 0, .03)) + out * reach
        pts = bezier(p0, p0 + out * .2 - Vector((0, 0, .1)), p3 - out * .22 + Vector((0, 0, .06)), p3, 22)
        m = [tube(pts, lambda u: .13 * (1 - u) ** .8 + .012, "bark", 16, wobble=.05)]
        legs.append(part(f"Leg_{i}", m))
    return legs


# ---------------------------------------------------------------- the binary tree over it
def name_of(d, s):
    return "".join("LR"[(s >> (d - 2 - k)) & 1] for k in range(d - 1))


def spot(d, s):
    """Node (depth d, slot s): slots spread evenly like a tree diagram; the leaves arch (inner ones higher) into a crown."""
    if d == 1:
        return Vector((0, 0, 0))
    n = 1 << (d - 1)
    x = ((s + .5) / n - .5) * 4.0
    arch = (.1 if s in (1, 2) else -.1) if d == 3 else 0.0
    return Vector((x, .04 * (d - 1), 1.55 + (d - 2) * .62 + arch))


def radius(d):
    """Nodes get smaller the deeper they sit: a quarter smaller per depth."""
    return .32 * .75 ** (d - 2)


def build_node(d, s, leafnode):
    c, R = spot(d, s), radius(d)
    mat = "glow" if leafnode else "leaf"
    ball, _ = foliage(c, R, mat, seed=1.7 * d + 2.3 * s, subdiv=4)
    return part(f"Node_{name_of(d, s)}", [ball])


def build_branch(d, s):
    """The branch into node (d, s): out of the trunk's shoulder (depth 2) or out of the parent's foliage, bending up into
    the child, thick at the parent and thinner toward the child; a small leaf on the depth-2 branches."""
    c = spot(d, s)
    side = -1 if (s & 1) == 0 else 1
    k = .75 ** (d - 2)
    if d == 2:
        p0 = Vector((side * .12, 0, 1.08))
        p1 = p0 + Vector((side * .45, 0, .02))
        p2 = c + Vector((-side * .25, 0, -.35))
    else:
        pc = spot(d - 1, s >> 1)
        p0 = pc
        p1 = pc + Vector((side * .18, 0, .25))
        p2 = c + Vector((-side * .12, 0, -.3))
    pts = bezier(p0, p1, p2, c, 26)
    m = [tube(pts, lambda u: (.1 - .045 * u) * k, "bark", 16, wobble=.06)]
    if d == 2:
        i = 11
        m.append(leaf(pts[i] + Vector((0, -.02, .05)), Vector((side * .45, -.15, 1)), .22, .09, "sprout", up=(0, -1, .25)))
    return part(f"Branch_{name_of(d, s)}", m)


def build_tree():
    objs = [build_root()] + build_legs()
    for d in range(2, DEPTH + 1):
        for s in range(1 << (d - 1)):
            objs.append(build_branch(d, s))
            objs.append(build_node(d, s, d == DEPTH))
    return objs


# ---------------------------------------------------------------- materials and shots
def cel(name, colour, glow=False, alpha=None, aov=()):
    m = bpy.data.materials.new(name)
    if m.node_tree is None:
        m.use_nodes = True
    N, L = m.node_tree.nodes, m.node_tree.links
    N.clear()
    out = N.new("ShaderNodeOutputMaterial")
    m.diffuse_color = (*lin(colour), 1)
    if alpha is not None:  # halo shell: flat colour, see-through
        em = N.new("ShaderNodeEmission"); em.inputs[0].default_value = (*lin(colour), 1)
        tr = N.new("ShaderNodeBsdfTransparent")
        mix = N.new("ShaderNodeMixShader"); mix.inputs[0].default_value = alpha
        L.new(tr.outputs[0], mix.inputs[1]); L.new(em.outputs[0], mix.inputs[2]); L.new(mix.outputs[0], out.inputs[0])
        try: m.surface_render_method = "BLENDED"
        except AttributeError: m.blend_method = "BLEND"
        m.use_backface_culling = True
        return m
    geo = N.new("ShaderNodeNewGeometry")
    dot = N.new("ShaderNodeVectorMath"); dot.operation = "DOT_PRODUCT"; dot.inputs[1].default_value = LIGHT
    L.new(geo.outputs["Normal"], dot.inputs[0])
    rng = N.new("ShaderNodeMapRange"); rng.inputs["From Min"].default_value = -1
    ramp = N.new("ShaderNodeValToRGB"); r = ramp.color_ramp
    r.elements[0].position, r.elements[0].color = .38, ((.92, .86, .66, 1) if glow else (.64, .64, .72, 1))
    r.elements[1].position, r.elements[1].color = .52, (1, 1, 1, 1)
    L.new(dot.outputs["Value"], rng.inputs["Value"]); L.new(rng.outputs["Result"], ramp.inputs[0])
    mul = N.new("ShaderNodeVectorMath"); mul.operation = "MULTIPLY"
    mul.inputs[0].default_value = lin(colour); L.new(ramp.outputs[0], mul.inputs[1])
    em = N.new("ShaderNodeEmission"); L.new(mul.outputs[0], em.inputs[0])
    em.inputs[1].default_value = 1.25 if glow else 1.0
    L.new(em.outputs[0], out.inputs[0])
    for pass_name, strength in aov:  # this material's light, for the compositor's glow passes
        a = N.new("ShaderNodeOutputAOV"); a.aov_name = pass_name
        a.inputs["Color"].default_value = (*(c * strength for c in lin(colour)), 1)
    m.use_backface_culling = name == "line"
    return m


def hull(ob, t=.012):
    """Inverted-hull outline: a copy pushed out along its normals, faces reversed, navy, back faces culled."""
    bm = bmesh.new(); bm.from_mesh(ob.data); bm.normal_update()
    for v in bm.verts:
        v.co += v.normal * t
    bmesh.ops.reverse_faces(bm, faces=bm.faces[:])
    for f in bm.faces:
        f.material_index = MAT_KEYS.index("line")
    me = bpy.data.meshes.new(ob.name + "Hull"); bm.to_mesh(me); bm.free()
    for k in MAT_KEYS:
        me.materials.append(MATS[k])
    h = bpy.data.objects.new(ob.name + "Hull", me); bpy.context.scene.collection.objects.link(h)
    h.parent = ob.parent
    return h


def halo(c, r):
    out = []
    for k, g in enumerate((1.3, 1.75)):
        bm = bmesh.new()
        bmesh.ops.create_uvsphere(bm, u_segments=32, v_segments=16, radius=r * g, matrix=Matrix.Translation(c))
        for f in bm.faces: f.smooth = True
        me = bpy.data.meshes.new("Halo"); bm.to_mesh(me); bm.free()
        me.materials.append(HALOS[k])
        ob = bpy.data.objects.new("Halo", me); bpy.context.scene.collection.objects.link(ob)
        out.append(ob)
    return out


def robot(path, tex, at):
    before = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=path)
    objs = [o for o in bpy.data.objects if o not in before]
    m = bpy.data.materials.new("Robot"); m.use_nodes = True
    N, L = m.node_tree.nodes, m.node_tree.links; N.clear()
    geo = N.new("ShaderNodeNewGeometry")
    dot = N.new("ShaderNodeVectorMath"); dot.operation = "DOT_PRODUCT"; dot.inputs[1].default_value = LIGHT
    L.new(geo.outputs["Normal"], dot.inputs[0])
    rng = N.new("ShaderNodeMapRange"); rng.inputs["From Min"].default_value = -1
    ramp = N.new("ShaderNodeValToRGB"); rr = ramp.color_ramp
    rr.elements[0].position, rr.elements[0].color = .38, (.66, .66, .72, 1)
    rr.elements[1].position, rr.elements[1].color = .52, (1, 1, 1, 1)
    L.new(dot.outputs["Value"], rng.inputs["Value"]); L.new(rng.outputs["Result"], ramp.inputs[0])
    tx = N.new("ShaderNodeTexImage"); tx.image = bpy.data.images.load(tex)
    mul = N.new("ShaderNodeVectorMath"); mul.operation = "MULTIPLY"
    L.new(tx.outputs[0], mul.inputs[0]); L.new(ramp.outputs[0], mul.inputs[1])
    em = N.new("ShaderNodeEmission"); L.new(mul.outputs[0], em.inputs[0])
    o = N.new("ShaderNodeOutputMaterial"); L.new(em.outputs[0], o.inputs[0])
    for ob in objs:
        ob.animation_data_clear()
        if ob.type == "MESH":
            ob.data.materials.clear(); ob.data.materials.append(m)
    top = [ob for ob in objs if ob.parent is None]
    for t in top:
        t.scale = (t.scale[0] * 1.15,) * 3
    bpy.context.view_layer.update()
    low = min((ob.matrix_world @ Vector(c)).z for ob in objs if ob.type == "MESH" for c in ob.bound_box)
    for t in top:
        t.location = Vector(at) + Vector((0, 0, t.location.z - low + .24))
    bm = bmesh.new()
    bmesh.ops.create_cone(bm, cap_ends=True, segments=32, radius1=.43, radius2=.43, depth=.24,
                          matrix=Matrix.Translation(Vector(at) + Vector((0, 0, .12))))
    me = bpy.data.meshes.new("Base"); bm.to_mesh(me); bm.free(); me.materials.append(cel("base", "#5d6068"))
    b = bpy.data.objects.new("Base", me); bpy.context.scene.collection.objects.link(b)


def aim(cam, target, pitch, distance, lens=None, fov=None, yaw=0.0):
    p, y = math.radians(pitch), math.radians(yaw)
    back = Vector((math.sin(y) * math.cos(p), -math.cos(y) * math.cos(p), math.sin(p)))
    cam.location = Vector(target) + back * distance
    cam.rotation_euler = (math.radians(90) - p, 0, y)
    if lens: cam.data.sensor_fit = "AUTO"; cam.data.lens = lens
    if fov: cam.data.sensor_fit = "VERTICAL"; cam.data.angle_y = math.radians(fov)


def shot(name, w, h):
    sc = bpy.context.scene
    sc.render.resolution_x, sc.render.resolution_y = w, h
    sc.render.filepath = os.path.join(OUT, name + ".png")
    bpy.ops.render.render(write_still=True)
    return sc.render.filepath


def tris(objs):
    return sum(len(p.vertices) - 2 for o in objs for p in o.data.polygons)


def vfx(c, R, seed):
    """Round one glowing leaf node: pollen motes drifting up and out of it, and a few sparkle points on its rim."""
    rng = random.Random(seed)
    objs = []

    def dot(at, r, mat, name):
        bm = bmesh.new()
        bmesh.ops.create_uvsphere(bm, u_segments=12, v_segments=6, radius=r, matrix=Matrix.Translation(at))
        for f in bm.faces: f.smooth = True
        me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free(); me.materials.append(mat)
        ob = bpy.data.objects.new(name, me); bpy.context.scene.collection.objects.link(ob)
        objs.append(ob)

    for _ in range(9):
        d = Vector((rng.uniform(-1, 1), rng.uniform(-.6, .4), rng.uniform(-.2, 1))).normalized()
        dot(c + d * R * rng.uniform(1.3, 2.2), rng.uniform(.014, .03), VFXMATS["mote"], "Mote")
    for _ in range(3):
        d = Vector((rng.uniform(-1, 1), rng.uniform(-.8, 0), rng.uniform(0, 1))).normalized()
        dot(c + d * R * rng.uniform(.95, 1.25), .02, VFXMATS["spark"], "Spark")
    return objs


def compositor(sc):
    """Image + Bloom(glow AOV) + Streaks(spark AOV)."""
    vl = sc.view_layers[0]
    for name in ("glow", "spark"):
        a = vl.aovs.add(); a.name = name; a.type = "COLOR"
    ng = bpy.data.node_groups.new("VFX", "CompositorNodeTree")
    ng.interface.new_socket("Image", in_out="OUTPUT", socket_type="NodeSocketColor")
    N, L = ng.nodes, ng.links
    rl = N.new("CompositorNodeRLayers")
    out = N.new("NodeGroupOutput")

    def glare(src, kind, **kw):
        g = N.new("CompositorNodeGlare")
        g.inputs["Type"].default_value = kind
        for k, v in kw.items():
            g.inputs[k].default_value = v
        L.new(rl.outputs[src], g.inputs["Image"])
        return g.outputs["Glare"]

    def add(a, b):
        m = N.new("ShaderNodeMix"); m.data_type = "RGBA"; m.blend_type = "ADD"; m.inputs[0].default_value = 1
        L.new(a, m.inputs[6]); L.new(b, m.inputs[7])
        return m.outputs[2]

    img = add(rl.outputs["Image"], glare("glow", "Bloom", Quality="High", Threshold=0.0, Strength=GLOW, Size=.62))
    img = add(img, glare("spark", "Streaks", Quality="High", Threshold=0.0, Strength=1.0, Streaks=4,
                         **{"Streaks Angle": math.radians(45), "Fade": .9}))
    L.new(img, out.inputs[0])
    sc.compositing_node_group = ng
    sc.render.use_compositing = True


GLOW = 1.5
for DEPTH in DEPTHS:
    OUT = os.path.join(os.path.abspath(ARGS[0] if ARGS and not ARGS[0].startswith("--") else HERE), f"깊이 {DEPTH}")
    os.makedirs(OUT, exist_ok=True)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    sc = bpy.context.scene
    MATS = {k: cel(k, v, glow=k == "glow", aov=(("glow", 2.2),) if k == "glow" else ()) for k, v in COL.items()}
    HALOS = [cel("halo1", COL["glow"], alpha=.22), cel("halo2", COL["glow"], alpha=.08)]
    VFXMATS = {"mote": cel("mote", "#fff3a8", aov=(("glow", 2.5),)),
               "spark": cel("spark", "#ffffff", aov=(("glow", 2.0), ("spark", 6.0)))}
    tree = build_tree()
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
    if DEPTH > 1:  # the root alone never glows
        for s in range(1 << (DEPTH - 1)):
            for h in halo(spot(DEPTH, s), radius(DEPTH)) + vfx(spot(DEPTH, s), radius(DEPTH), seed=7 * DEPTH + s):
                h.parent = root
    compositor(sc)
    if DEPTH == 3:
        bpy.ops.wm.save_as_mainfile(filepath=os.path.join(HERE, "BinaryTreeVFX.blend"))

    mid = Vector((0, .05, 1.15))
    aim(cam, mid, 5, 9.5, lens=70); shot("정면", 1400, 1400)
    aim(cam, mid, 16, 9.5, lens=70, yaw=32); shot("3-4 보기", 1400, 1400)
    aim(cam, mid + Vector((0, .1, 0)), 47.5, 9.5, lens=70); shot("전투 카메라 각도", 1400, 1400)

    # 로봇과 크기 비교: the three robots and the tree, at battle-camera size, a crop shown 3x
    for x, (fbx, tex) in zip((-3.6, -2.3, 3.7), (("AttackRobot", "MeleeRobot"), ("ShotRobot", "RangedRobot"), ("TankRobot", "TankRobot"))):
        robot(rf"{MODELS}\FBX\{fbx}.fbx", rf"{MODELS}\Textures\{tex}_Albedo.tga", (x, 0, 0))
    shooter = [o for o in bpy.data.objects if o.name.startswith("RangedRobot") and o.type == "MESH"]
    robot_top = max((o.matrix_world @ Vector(c)).z for o in shooter for c in o.bound_box)
    root.scale = (.75 * robot_top / (TRUNK_SIDE + TRUNK_DOME),) * 3  # ponytail: trunk at 3/4 of the ranged robot; the real size is set in Unity
    aim(cam, (0, .3, 1.1), 47.5, 32.9, fov=41.34)
    sc.render.use_border = True; sc.render.use_crop_to_border = True
    sc.render.border_min_x, sc.render.border_max_x = .5 - 270 / 1920, .5 + 270 / 1920
    sc.render.border_min_y, sc.render.border_max_y = .5 - 150 / 1080, .5 + 150 / 1080
    path = shot("로봇과 크기 비교", 1920, 1080)
    sc.render.use_border = False
    img = bpy.data.images.load(path)
    w, h = img.size
    px = np.array(img.pixels[:], dtype=np.float32).reshape(h, w, 4)
    big = bpy.data.images.new("big", w * 3, h * 3, alpha=True)
    big.pixels = np.repeat(np.repeat(px, 3, axis=0), 3, axis=1).ravel()
    big.filepath_raw = path; big.file_format = "PNG"; big.save()
    print("[tree] depth", DEPTH, "wrote", OUT)

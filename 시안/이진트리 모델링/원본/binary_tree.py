# 이진트리 몬스터: the root is a trunk standing at the bottom, every other node a ball, each node branching left and right
# like a binary tree up to depth 3 (root + 2 + 4 = 7 nodes); the deepest nodes (the leaves) glow yellow, the root does not.
# Style from the robots (bevelled shapes, grey joint rings, a ringed face screen with oval eyes) and the stack monster
# (pastel colour, thin navy outline, angry brows).
#   blender -b --factory-startup -P binary_tree.py -- <out dir> [--depth 3]
# Writes BinaryTree.blend, BinaryTree.fbx next to this script (one object per node and per branch: Root, Node_L, Branch_L, Node_LR, ...) and the
# draft shots into <out dir>: 정면, 3-4 보기, 옆, 전투 카메라 각도, 로봇과 크기 비교 (the battle camera: 47.5°, 41.3° fov, 32.9 away, a crop
# shown 3x). Matte cel look: two soft bands on N.L; the outline is an inverted hull added for the shots only.
import bpy, bmesh, math, os, sys
import numpy as np
from mathutils import Vector, Matrix

ARGS = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
OUT = os.path.abspath(ARGS[0] if ARGS and not ARGS[0].startswith("--") else os.path.dirname(os.path.abspath(__file__)))
DEPTH = int(ARGS[ARGS.index("--depth") + 1]) if "--depth" in ARGS else 3
MODELS = r"C:\Dev\CodingGame\Assets\!_Project\Resources\Models\CharacterAnimation"
os.makedirs(OUT, exist_ok=True)

COL = {  # sRGB hex
    "bark": "#dfa06a",    # trunk: pastel caramel
    "wood": "#a8673f",    # branches
    "cream": "#fff4e2",   # face screen, skirt, feet
    "ring": "#6c6c6c",    # robot grey: face ring, collars, joint rings
    "joint": "#3a3446",   # robot charcoal: legs, seam band, antenna
    "eye": "#1c1824",
    "leafball": "#9fe3a9",  # inner nodes: mint
    "glow": "#ffd640",    # leaves
    "shine": "#ffffff",
    "line": "#2b2440",    # stack monster outline navy
}
LIGHT = Vector((-.45, -.75, .65)).normalized()


def lin(h):
    return tuple((c / 12.92) if c <= .04045 else ((c + .055) / 1.055) ** 2.4 for c in (int(h[i:i + 2], 16) / 255 for i in (1, 3, 5)))


# ---------------------------------------------------------------- geometry (all in bmesh, one temp bm per primitive)
MAT_KEYS = list(COL)


def piece(fill, mat, smooth=True):
    """Run fill(bm) on a fresh bmesh, tag its faces with mat, return it as a mesh (appended to a part later)."""
    bm = bmesh.new()
    fill(bm)
    for f in bm.faces:
        f.material_index = MAT_KEYS.index(mat)
        f.smooth = smooth
    me = bpy.data.meshes.new("tmp")
    bm.to_mesh(me)
    bm.free()
    return me


def aligned(z_dir, at):
    """Matrix putting local +Z along z_dir, origin at `at`."""
    q = Vector((0, 0, 1)).rotation_difference(Vector(z_dir).normalized())
    return Matrix.Translation(at) @ q.to_matrix().to_4x4()


def sphere(c, r, mat, seg=32, rings=16):
    r = r if isinstance(r, (tuple, list, Vector)) else (r, r, r)
    m = Matrix.Translation(c) @ Matrix.Diagonal((*r, 1))
    return piece(lambda bm: bmesh.ops.create_uvsphere(bm, u_segments=seg, v_segments=rings, radius=1, matrix=m), mat)


def rbox(size, c, mat, bev, seg=5, taper=1.0, rot=Matrix()):
    """A rounded box (every edge bevelled), its top face scaled by taper."""
    def fill(bm):
        bmesh.ops.create_cube(bm, size=1)
        for v in bm.verts:
            v.co = Vector((v.co.x * size[0], v.co.y * size[1], v.co.z * size[2]))
        bmesh.ops.bevel(bm, geom=bm.verts[:] + bm.edges[:], offset=bev, segments=seg, profile=.5, affect="EDGES")
        top = size[2] / 2
        for v in bm.verts:
            k = 1 + (taper - 1) * (v.co.z + top) / (2 * top)
            v.co.x *= k; v.co.y *= k
        bmesh.ops.transform(bm, matrix=Matrix.Translation(c) @ rot.to_4x4(), verts=bm.verts)
    return piece(fill, mat)


def cyl(p0, p1, r0, r1, mat, seg=24):
    p0, p1 = Vector(p0), Vector(p1)
    m = aligned(p1 - p0, (p0 + p1) / 2)
    return piece(lambda bm: bmesh.ops.create_cone(bm, cap_ends=True, segments=seg, radius1=r0, radius2=r1,
                                                  depth=(p1 - p0).length, matrix=m), mat)


def torus(c, normal, R, r, mat, seg=40, sides=12, sx=1.0, sy=1.0):
    def fill(bm):
        m = aligned(normal, c)
        ring = []
        for i in range(seg):
            a = 2 * math.pi * i / seg
            ring.append([bm.verts.new(m @ Vector(((R + r * math.cos(b)) * math.cos(a) * sx,
                                                   (R + r * math.cos(b)) * math.sin(a) * sy, r * math.sin(b))))
                         for b in (2 * math.pi * j / sides for j in range(sides))])
        for i in range(seg):
            for j in range(sides):
                a, b = ring[i], ring[(i + 1) % seg]
                bm.faces.new((a[j], b[j], b[(j + 1) % sides], a[(j + 1) % sides]))
    return piece(fill, mat)


def bezier(p0, p1, p2, p3, n):
    return [((1 - t) ** 3) * p0 + 3 * ((1 - t) ** 2) * t * p1 + 3 * (1 - t) * t * t * p2 + t ** 3 * p3
            for t in (i / (n - 1) for i in range(n))]


def tube(pts, r0, r1, mat, sides=16):
    """A round tube along pts (parallel-transported rings), radius r0 -> r1, both ends capped."""
    def fill(bm):
        tang = [(pts[min(i + 1, len(pts) - 1)] - pts[max(i - 1, 0)]).normalized() for i in range(len(pts))]
        side = tang[0].orthogonal().normalized()
        rings = []
        for i, (p, t) in enumerate(zip(pts, tang)):
            side = (side - t * side.dot(t)).normalized()
            up = t.cross(side)
            r = r0 + (r1 - r0) * i / (len(pts) - 1)
            rings.append([bm.verts.new(p + r * (math.cos(a) * side + math.sin(a) * up))
                          for a in (2 * math.pi * k / sides for k in range(sides))])
        for a, b in zip(rings, rings[1:]):
            for k in range(sides):
                bm.faces.new((a[k], a[(k + 1) % sides], b[(k + 1) % sides], b[k]))
        bm.faces.new(rings[0][::-1]); bm.faces.new(rings[-1])
    return piece(fill, mat)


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


# ---------------------------------------------------------------- materials: matte cel, the leaves lit from inside
def cel(name, colour, glow=False, alpha=None):
    m = bpy.data.materials.new(name)
    nt = m.node_tree if m.node_tree else None
    if nt is None:
        m.use_nodes = True; nt = m.node_tree
    N, L = nt.nodes, nt.links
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
    shadow = (.9, .86, .7, 1) if glow else (.66, .66, .72, 1)
    r.elements[0].position, r.elements[0].color = .38, shadow
    r.elements[1].position, r.elements[1].color = .52, (1, 1, 1, 1)
    L.new(dot.outputs["Value"], rng.inputs["Value"]); L.new(rng.outputs["Result"], ramp.inputs[0])
    mul = N.new("ShaderNodeVectorMath"); mul.operation = "MULTIPLY"
    mul.inputs[0].default_value = lin(colour); L.new(ramp.outputs[0], mul.inputs[1])
    em = N.new("ShaderNodeEmission"); L.new(mul.outputs[0], em.inputs[0])
    em.inputs[1].default_value = 1.25 if glow else 1.0
    L.new(em.outputs[0], out.inputs[0])
    m.use_backface_culling = name == "line"
    return m


# ---------------------------------------------------------------- the model
def build_root():
    """The trunk: a tapered rounded column on two stubby legs, a cream skirt, a charcoal seam band, the robots' ringed
    face screen with oval eyes and angry brows, a grey collar on each shoulder for the branches, an antenna stub."""
    m = []
    for s in (1, -1):
        m.append(cyl((s * .15, 0, .34), (s * .26, -.01, .1), .085, .075, "joint"))
        m.append(rbox((.24, .34, .12), Vector((s * .27, -.05, .06)), "cream", .05, 3))
    m.append(rbox((.74, .6, .2), Vector((0, 0, .4)), "cream", .08, 4))                      # skirt
    for k in range(10):                                                                     # the skirt's notches
        a = 2 * math.pi * (k + .5) / 10
        d = Vector((math.cos(a) * .38, math.sin(a) * .31, .33))
        m.append(rbox((.1, .07, .08), d, "joint", .025, 2, rot=Matrix.Rotation(a + math.pi / 2, 3, "Z")))
    m.append(rbox((.66, .54, 1.0), Vector((0, 0, .9)), "bark", .17, 5, taper=.86))        # trunk
    m.append(rbox((.69, .57, .06), Vector((0, 0, .64)), "joint", .025, 3))                  # seam band
    fy = -.27  # the trunk's front at face height
    fc = Vector((0, fy, 1.04))
    m.append(torus(fc, (0, -1, 0), .175, .04, "ring", sx=1.0, sy=.92))
    m.append(cyl(fc + Vector((0, .02, 0)), fc + Vector((0, -.012, 0)), .18, .18, "cream", seg=40))
    for s in (1, -1):
        e = fc + Vector((s * .065, -.018, -.01))
        m.append(sphere(e, (.032, .014, .058), "eye", 24, 12))
        m.append(rbox((.1, .03, .03), fc + Vector((s * .075, -.02, .085)), "eye", .012, 3,
                      rot=Matrix.Rotation(math.radians(-22 * s), 3, "Y")))
        sh = Vector((s * .35, 0, 1.12))                                                     # shoulder collar
        m.append(cyl(sh - Vector((s * .04, 0, 0)), sh + Vector((s * .05, 0, 0)), .1, .09, "ring", seg=28))
        m.append(torus(sh + Vector((s * .05, 0, 0)), (s, 0, 0), .085, .02, "joint", seg=28, sides=8))
    m.append(cyl((.17, .04, 1.36), (.17, .04, 1.56), .028, .028, "joint", seg=12))           # antenna
    m.append(sphere((.17, .04, 1.58), .045, "ring", 16, 8))
    return part("Root", m)


def spot(d, s):
    """Where node (depth d, slot s) sits: the slots of a depth spread evenly like a tree diagram, a little further back
    as it goes up so the trunk's face stays clear."""
    if d == 1:
        return Vector((0, 0, 0))
    n = 1 << (d - 1)
    x = ((s + .5) / n - .5) * 4.0
    arch = .1 if d == 3 and s in (1, 2) else -.1 if d == 3 else 0.0
    return Vector((x, .04 * (d - 1), 1.5 + (d - 2) * .6 + arch))


def radius(d):
    """Nodes get smaller the deeper they sit: a quarter smaller per depth."""
    return .28 * .75 ** (d - 2)


def build_node(d, s, leaf):
    c = spot(d, s)
    r = radius(d)
    m = [sphere(c, r, "glow" if leaf else "leafball", 32, 16),
         sphere(c + Vector((-.42, -.6, .55)).normalized() * r * .93 + Vector((0, 0, 0)), (r * .2, r * .12, r * .14), "shine", 12, 6)]
    return part(f"Node_{name_of(d, s)}", m)


def name_of(d, s):
    return "".join("LR"[(s >> (d - 2 - k)) & 1] for k in range(d - 1))


def build_branch(d, s):
    """The branch into node (d, s) from its parent: a wooden tube from the trunk's shoulder collar (depth 2) or out of the
    parent ball, bending up into the child; a grey collar where it enters the child, a joint ring half way."""
    c, r = spot(d, s), radius(d)
    side = -1 if (s & 1) == 0 else 1
    if d == 2:
        p0 = Vector((side * .43, 0, 1.12))
        p1 = p0 + Vector((side * .3, 0, -.02))
        p2 = c + Vector((-side * .1, 0, -.42))
        r0, r1 = .07, .058
    else:
        pc, pr = spot(d - 1, s >> 1), radius(d - 1)
        out = (c - pc).normalized()
        p0 = pc + out * pr * .5
        p1 = pc + (out + Vector((0, 0, .5))).normalized() * pr * 1.9
        p2 = c - Vector((0, 0, .35)) - out * .05
        r0, r1 = .07 * .75 ** (d - 2), .058 * .75 ** (d - 2)
    p3 = c
    pts = bezier(p0, p1, p2, p3, 22)
    enter = next(i for i, p in enumerate(pts) if (p - c).length < r * 1.02)
    pts = pts[:enter + 3]
    m = [tube(pts, r0, r1, "wood", sides=14)]
    into = (pts[enter] - pts[enter - 1]).normalized()
    m.append(torus(c - into * r * .97, into, r1 * 1.25, .022, "ring", 20, 6))
    mid = len(pts) // 2
    m.append(torus(pts[mid], pts[mid + 1] - pts[mid - 1], r0 * 1.05, .018, "joint", 20, 6))
    return part(f"Branch_{name_of(d, s)}", m)


def build_tree():
    objs = [build_root()]
    for d in range(2, DEPTH + 1):
        for s in range(1 << (d - 1)):
            objs.append(build_branch(d, s))
            objs.append(build_node(d, s, d == DEPTH))
    return objs


# ---------------------------------------------------------------- shots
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
    h.parent = ob.parent; h.matrix_world = ob.matrix_world
    return h


def halo(c, r):
    out = []
    for k, (g, a) in enumerate(((1.35, .3), (1.7, .12))):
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
    img = bpy.data.images.load(tex)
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
    tx = N.new("ShaderNodeTexImage"); tx.image = img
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
    return objs + [b]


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


bpy.ops.wm.read_factory_settings(use_empty=True)
sc = bpy.context.scene
MATS = {k: cel(k, v, glow=k == "glow") for k, v in COL.items()}
HALOS = [cel("halo1", COL["glow"], alpha=.32), cel("halo2", COL["glow"], alpha=.13)]
tree = build_tree()
root = bpy.data.objects.new("BinaryTree", None); sc.collection.objects.link(root)
for o in tree:
    o.parent = root
print("[tree] triangles:", {o.name: tris([o]) for o in tree}, "total", tris(tree))
HERE = os.path.dirname(os.path.abspath(__file__))
bpy.ops.wm.save_as_mainfile(filepath=os.path.join(HERE, "BinaryTree.blend"))
bpy.ops.export_scene.fbx(filepath=os.path.join(HERE, "BinaryTree.fbx"), use_selection=False, object_types={"EMPTY", "MESH"},
                         apply_scale_options="FBX_SCALE_ALL", bake_anim=False)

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

mid = Vector((0, .05, 1.1))
aim(cam, mid, 5, 9.5, lens=70); shot("정면", 1400, 1400)
aim(cam, mid, 16, 9.5, lens=70, yaw=32); shot("3-4 보기", 1400, 1400)
aim(cam, mid, 8, 9.5, lens=70, yaw=90); shot("옆", 1400, 1400)
aim(cam, mid + Vector((0, .1, 0)), 47.5, 9.5, lens=70); shot("전투 카메라 각도", 1400, 1400)

# 로봇과 크기 비교: the three robots and the tree, at battle-camera size, a crop shown 3x
ca = MODELS
for x, (fbx, tex) in zip((-3.6, -2.3, 3.7), (("AttackRobot", "MeleeRobot"), ("ShotRobot", "RangedRobot"), ("TankRobot", "TankRobot"))):
    robot(rf"{ca}\FBX\{fbx}.fbx", rf"{ca}\Textures\{tex}_Albedo.tga", (x, 0, 0))
shooter = [o for o in bpy.data.objects if o.name.startswith("RangedRobot") and o.type == "MESH"]
robot_top = max((o.matrix_world @ Vector(c)).z for o in shooter for c in o.bound_box)
root.scale = (.75 * robot_top / 1.36,) * 3  # ponytail: trunk at 3/4 of the ranged robot; the real size is set in Unity
print("[tree] robot height", round(robot_top, 2), "tree scale", round(root.scale[0], 2))
aim(cam, (0, .3, 1.1), 47.5, 32.9, fov=41.34)
sc.render.use_border = True; sc.render.use_crop_to_border = True
sc.render.border_min_x, sc.render.border_max_x = .5 - 270 / 1920, .5 + 270 / 1920
sc.render.border_min_y, sc.render.border_max_y = .5 - 150 / 1080, .5 + 150 / 1080
path = shot("로봇과 크기 비교", 1920, 1080)
sc.render.use_border = False
img = bpy.data.images.load(path)
w, h = img.size
px = np.array(img.pixels[:], dtype=np.float32).reshape(h, w, 4)
big = np.repeat(np.repeat(px, 3, axis=0), 3, axis=1).ravel()
out = bpy.data.images.new("big", w * 3, h * 3, alpha=True); out.pixels = big
out.filepath_raw = path; out.file_format = "PNG"; out.save()
print("[tree] wrote", OUT)

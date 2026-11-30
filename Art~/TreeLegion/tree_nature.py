# The tree legion (군단 트리) in the approved 자연물 design (시안/이진트리 모델링 2차 자연물/원본/binary_tree_nature.py): its
# procedural trunk, face, roots and foliage, unchanged, exported for the game. Headless:
#   "C:\Program Files\Blender Foundation\Blender 5.3\blender.exe" -b --factory-startup -P Art~/TreeLegion/tree_nature.py
# Writes Assets/!_Project/Defense/Models/TreeLegion/:
#   TreeLegion.fbx      the root (대장): Trunk (the bark-grooved trunk with its face, knots and sprout, standing on its origin)
#                        and the five root legs Leg0..Leg4 under it, each with its origin at its hip so DefenseTreeView swings it
#   TreeLegionNode.fbx  a node: one foliage ball of the depth-2 size, centred on its origin (DefenseTreeView scales it per depth)
#   TreePalette.png     4x4 palette; every face's UVs sit on its colour's cell, so one material colours the whole model. The
#                        foliage cell is white: the view's _BaseColor tint colours it (open: glowing yellow, closed: leaf
#                        green); the bark and the face stay as painted. Bark is cell 0 (the view's branches use it).
# Branches are drawn in Unity (DefenseTreeView), parent to child.
import bpy, bmesh, math, os
from mathutils import Vector, Matrix

HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.normpath(os.path.join(HERE, "..", "..", "Assets", "!_Project", "Defense", "Models", "TreeLegion"))
os.makedirs(OUT, exist_ok=True)

COL = {  # sRGB hex, the 2차 colours; palette cell = index here
    "bark": "#a9724a",      # trunk, roots (and the branches in Unity)
    "barkdark": "#6f4630",  # knots, brows
    "groove": "#7c4d33",    # bark groove floors
    "heart": "#4a2c1e",     # knot holes, mouth
    "sprout": "#86d65f",    # the sprout on the head
    "eye": "#1c1824",
    "shine": "#ffffff",
    "foliage": "#ffffff",   # tinted in Unity (open #ffd23c, closed #62c25e)
}
MAT_KEYS = list(COL)
TRUNK_BASE, TRUNK_SIDE, TRUNK_DOME = .02, 1.24, .2   # trunk: bottom, where the dome starts, dome height


# ---------------------------------------------------------------- geometry helpers (as in the 2차 script)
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


def part(name, meshes):
    """One object from the pieces; each face's UVs on its colour's palette cell, one palette material."""
    bm = bmesh.new()
    for me in meshes:
        bm.from_mesh(me)
        bpy.data.meshes.remove(me)
    uv = bm.loops.layers.uv.verify()
    for f in bm.faces:
        i = f.material_index
        for loop in f.loops:
            loop[uv].uv = ((i % 4 + .5) / 4, (i // 4 + .5) / 4)
        f.material_index = 0
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    me.materials.append(MAT)
    ob = bpy.data.objects.new(name, me)
    bpy.context.scene.collection.objects.link(ob)
    return ob


# ---------------------------------------------------------------- the trunk (root), as in the 2차 script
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
    """The trunk with its face (big round eyes with a shine, bark brows, a small mouth), knots, a sprout on top."""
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
    return part("Trunk", m)


def build_legs(trunk_ob):
    """Five roots out of the trunk's base, running out along the ground to a point, each its own length; one object each
    under the trunk, its origin at its hip (where it leaves the trunk) so it swings there."""
    legs = []
    for i, (deg, reach) in enumerate(((-120, .62), (-62, .58), (12, .55), (168, .52), (95, .5))):
        a = math.radians(deg)
        out = Vector((math.cos(a), math.sin(a) * .85, 0))
        p0 = Vector((0, 0, .45)) + out * .12
        p3 = Vector((0, 0, .03)) + out * reach
        pts = [p - p0 for p in bezier(p0, p0 + out * .2 - Vector((0, 0, .1)), p3 - out * .22 + Vector((0, 0, .06)), p3, 22)]
        leg = part(f"Leg{i}", [tube(pts, lambda u: .13 * (1 - u) ** .8 + .012, "bark", 16, wobble=.05)])
        leg.parent = trunk_ob
        leg.location = p0
        legs.append(leg)
    return legs


def export(objs, filename):
    bpy.ops.object.select_all(action="DESELECT")
    for o in objs: o.select_set(True)
    bpy.ops.export_scene.fbx(filepath=os.path.join(OUT, filename), use_selection=True, object_types={"MESH", "EMPTY"},
                             apply_scale_options="FBX_SCALE_UNITS", axis_forward="-Z", axis_up="Y", bake_space_transform=True,
                             mesh_smooth_type="FACE", add_leaf_bones=False, path_mode="STRIP")


def tris(objs):
    return sum(len(p.vertices) - 2 for o in objs for p in o.data.polygons)


bpy.ops.wm.read_factory_settings(use_empty=True)

img = bpy.data.images.new("TreePalette", 4, 4, alpha=False)
pixels = []
for i in range(16):
    h = COL[MAT_KEYS[i]] if i < len(MAT_KEYS) else "#ffffff"
    pixels += [int(h[1:3], 16) / 255, int(h[3:5], 16) / 255, int(h[5:7], 16) / 255, 1.0]  # sRGB bytes as written
img.pixels = pixels
img.filepath_raw = os.path.join(OUT, "TreePalette.png")
img.file_format = "PNG"
img.save()

MAT = bpy.data.materials.new("TreeLegion")
if MAT.node_tree is None:
    MAT.use_nodes = True
bsdf = next(n for n in MAT.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
tex = MAT.node_tree.nodes.new("ShaderNodeTexImage"); tex.image = img; tex.interpolation = "Closest"
MAT.node_tree.links.new(tex.outputs[0], bsdf.inputs[0])

root = build_root()
legs = build_legs(root)
export([root] + legs, "TreeLegion.fbx")
print("[tree_nature] root triangles: trunk", tris([root]), "legs", tris(legs), "total", tris([root] + legs))

bpy.ops.object.select_all(action="SELECT"); bpy.ops.object.delete()
ball, _ = foliage(Vector((0, 0, 0)), .32, "foliage", seed=1.7 * 2)  # the 2차 depth-2 ball (radius .32), 1.3k triangles
node = part("Foliage", [ball])
export([node], "TreeLegionNode.fbx")
print("[tree_nature] node triangles:", tris([node]))
print("[tree_nature] wrote", OUT)

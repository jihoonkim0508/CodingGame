# The tree legion (군단 트리) monster: two low-poly models in the soft pastel desk-diorama style, built headless:
#   "C:\Program Files\Blender Foundation\Blender 5.3\blender.exe" -b --factory-startup -P Art~/TreeLegion/tree_legion.py
# Writes Assets/!_Project/Defense/Models/TreeLegion/:
#   TreeLegion.fbx      the root (대장): a stubby trunk with angry eyes, a leaf tuft on top and four root legs (Leg0..Leg3,
#                        pivots at the hips, swung by DefenseTreeView so it waddles)
#   TreeLegionNode.fbx  a child node: a leaf-and-fruit cluster with small eyes (its branch is drawn in Unity, parent to child)
#   TreePalette.png     4x4 colour palette; every face's UVs sit on one cell, so one material colours the whole model and the
#                        view's _BaseColor tint (white = as painted) still works.
# The cute remodel options (시안/군단 트리 귀여운 리모델) build instead with --style N (1 glossy eyes, 2 happy squint, 3 determined),
# same object names, pivots, scale and palette layout; --out DIR writes them elsewhere (the default is the Assets folder above):
#   blender -b --factory-startup -P Art~/TreeLegion/tree_legion.py -- --style 2 --out <dir>
import bpy, bmesh, math, os, sys
from mathutils import Vector

ARGS = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
def arg(flag, default): return ARGS[ARGS.index(flag) + 1] if flag in ARGS else default
STYLE = int(arg("--style", "0"))
HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.abspath(arg("--out", os.path.join(HERE, "..", "..", "Assets", "!_Project", "Defense", "Models", "TreeLegion")))
PREVIEW = next((a for a in ARGS if a.lower().endswith(".png")), None)
os.makedirs(OUT, exist_ok=True)

PALETTE = [  # cell index -> colour (linear-ish pastel, sRGB in the PNG)
    (0.66, 0.47, 0.34), (0.47, 0.33, 0.24), (0.56, 0.82, 0.46), (0.74, 0.93, 0.56),
    (1.00, 0.60, 0.74), (1.00, 0.27, 0.38), (1.00, 1.00, 1.00), (0.22, 0.16, 0.16),
    (0.40, 0.66, 0.36), (0.98, 0.84, 0.48), (0.80, 0.62, 0.46), (0.30, 0.52, 0.30),
    (1, 1, 1), (1, 1, 1), (1, 1, 1), (1, 1, 1)]
BARK, BARK_DARK, LEAF, LEAF_LIGHT, FRUIT, EYE, WHITE, BROW, LEAF_DARK, GLOW, BARK_LIGHT, LEAF_DEEP = range(12)
# The cute remodel keeps the bark and leaf cells and swaps the face ones: red pupils read as angry, so the eyes are ink.
BLUSH, MOUTH, INK, TONGUE, IRIS, ACCENT, PLATE = FRUIT, EYE, BROW, GLOW, 12, 13, 14
if STYLE:
    PALETTE = list(PALETTE)
    for cell, colour in {BARK: (0.64, 0.45, 0.31), BARK_DARK: (0.44, 0.30, 0.21), LEAF: (0.52, 0.80, 0.40), LEAF_LIGHT: (0.72, 0.91, 0.50),
                         BLUSH: (1.00, 0.62, 0.62), MOUTH: (0.40, 0.12, 0.15), INK: (0.13, 0.12, 0.18), TONGUE: (1.00, 0.45, 0.47),
                         LEAF_DARK: (0.36, 0.64, 0.33), LEAF_DEEP: (0.27, 0.50, 0.28), IRIS: (0.42, 0.28, 0.22),
                         ACCENT: (1.00, 0.58, 0.28), PLATE: (0.90, 0.74, 0.55)}.items():
        PALETTE[cell] = colour

bpy.ops.wm.read_factory_settings(use_empty=True)

img = bpy.data.images.new("TreePalette", 4, 4, alpha=False)
pixels = []
for i in range(16):
    r, g, b = PALETTE[i]
    pixels += [r, g, b, 1.0]
img.pixels = pixels
img.filepath_raw = os.path.join(OUT, "TreePalette.png")
img.file_format = "PNG"
img.save()

mat = bpy.data.materials.new("TreeLegion")
mat.use_nodes = True
bsdf = next(n for n in mat.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
tex = mat.node_tree.nodes.new("ShaderNodeTexImage"); tex.image = img; tex.interpolation = "Closest"
mat.node_tree.links.new(tex.outputs[0], bsdf.inputs[0])


def paint(obj, cell):
    """Every face's UVs onto one palette cell."""
    me = obj.data
    if not me.uv_layers: me.uv_layers.new()
    u, v = (cell % 4 + .5) / 4, (cell // 4 + .5) / 4
    for loop in me.uv_layers.active.data: loop.uv = (u, v)
    me.materials.clear(); me.materials.append(mat)


def shade(obj, smooth=False):
    for p in obj.data.polygons: p.use_smooth = smooth


def cylinder(name, r1, r2, depth, loc, cell, verts=8, rot=(0, 0, 0)):
    bpy.ops.mesh.primitive_cone_add(vertices=verts, radius1=r1, radius2=r2, depth=depth, location=loc, rotation=rot)
    o = bpy.context.active_object; o.name = name; paint(o, cell); shade(o); return o


def blob(name, radius, loc, cell, subdiv=1, scale=(1, 1, 1), smooth=False):
    bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=subdiv, radius=radius, location=loc)
    o = bpy.context.active_object; o.name = name; o.scale = scale; paint(o, cell); shade(o, smooth); return o


def join(objs, name):
    bpy.ops.object.select_all(action="DESELECT")
    for o in objs: o.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]
    bpy.ops.object.join(); o = bpy.context.active_object; o.name = name
    bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)
    return o


def pivot(obj, at):
    bpy.ops.object.select_all(action="DESELECT"); obj.select_set(True); bpy.context.view_layer.objects.active = obj
    bpy.context.scene.cursor.location = at; bpy.ops.object.origin_set(type="ORIGIN_CURSOR")


def eyes(y, z, spread, size, cell_white=WHITE, front=-1):
    """Two angry eyes on the -Y (front) side: white, red pupil, slanted dark brows."""
    parts = []
    for side in (-1, 1):
        x = side * spread
        parts.append(blob("EyeWhite", size, (x, y, z), cell_white, 2, (1, .55, 1), True))
        parts.append(blob("Pupil", size * .58, (x * 1.05, y + front * size * .42, z - size * .08), EYE, 2, (1, .5, 1), True))
        brow = cylinder("Brow", size * .28, size * .28, size * 1.6, (x, y + front * size * .3, z + size * 1.0), BROW, 6,
                        (0, math.radians(90 + side * 22), 0))
        parts.append(brow)
    return parts


def export(objs, filename):
    bpy.ops.object.select_all(action="DESELECT")
    for o in objs: o.select_set(True)
    bpy.ops.export_scene.fbx(filepath=os.path.join(OUT, filename), use_selection=True, object_types={"MESH", "EMPTY"},
                             apply_scale_options="FBX_SCALE_UNITS", axis_forward="-Z", axis_up="Y", bake_space_transform=True,
                             mesh_smooth_type="FACE", add_leaf_bones=False, path_mode="STRIP")


def build_current():
    # ---- Root (대장): trunk + crown tuft + face, legs separate ----------------------------------------------------
    trunk_parts = [
        cylinder("TrunkBody", .34, .26, .95, (0, 0, .62), BARK, 9),
        cylinder("TrunkRing", .355, .355, .08, (0, 0, .42), BARK_DARK, 9),
        cylinder("TrunkTop", .26, .2, .16, (0, 0, 1.15), BARK_LIGHT, 9),
        blob("Tuft", .3, (0, .04, 1.36), LEAF, 1, (1.1, 1, .8)),
        blob("TuftLeaf", .18, (.22, -.02, 1.46), LEAF_LIGHT, 1),
        blob("TuftLeaf2", .16, (-.2, .1, 1.44), LEAF_DARK, 1),
        blob("Knot", .07, (.2, -.24, .55), BARK_DARK, 1),
    ] + eyes(-.27, .82, .13, .1)
    trunk = join(trunk_parts, "Trunk")
    bpy.context.scene.cursor.location = (0, 0, 0); bpy.ops.object.origin_set(type="ORIGIN_CURSOR")  # the model stands on its origin
    legs = []
    for i in range(4):
        a = math.radians(45 + 90 * i)
        hip = (math.cos(a) * .2, math.sin(a) * .2, .22)
        # a root leg: a bent cone from the hip down and out to a little foot; the object's origin at the hip so it swings there
        leg = cylinder("Leg%d" % i, .1, .045, .32, (0, 0, -.13), BARK_DARK, 6)
        foot = blob("Foot", .07, (0, -.06, -.29), BARK, 1, (1, 1.4, .6))
        leg = join([leg, foot], "Leg%d" % i)
        bpy.context.scene.cursor.location = (0, 0, 0); bpy.ops.object.origin_set(type="ORIGIN_CURSOR")  # pivot at the hip
        leg.location = hip
        leg.rotation_euler = (math.radians(-18), 0, a + math.radians(90))  # foot out, leaning out a little
        bpy.ops.object.select_all(action="DESELECT"); leg.select_set(True); bpy.context.view_layer.objects.active = leg
        legs.append(leg)
    for leg in legs: leg.parent = trunk
    export([trunk] + legs, "TreeLegion.fbx")

    # ---- Child node: a leaf cluster with a fruit and small eyes ---------------------------------------------------
    bpy.ops.object.select_all(action="SELECT"); bpy.ops.object.delete()
    node_parts = [
        blob("Leaves", .3, (0, 0, .3), LEAF, 1, (1.1, 1, .95)),
        blob("Leaves2", .2, (.2, .08, .42), LEAF_LIGHT, 1),
        blob("Leaves3", .19, (-.21, .06, .38), LEAF_DARK, 1),
        blob("Leaves4", .17, (.02, .14, .52), LEAF_DEEP, 1),
        blob("Fruit", .085, (.17, -.2, .2), FRUIT, 2, (1, 1, 1), True),
        blob("Fruit2", .07, (-.2, -.17, .17), FRUIT, 2, (1, 1, 1), True),
        cylinder("Stem", .05, .035, .18, (0, 0, .03), BARK, 6),
    ] + eyes(-.27, .33, .1, .075)
    node = join(node_parts, "Crown")
    export([node], "TreeLegionNode.fbx")


# ---- The cute remodel (--style 1..3) ---------------------------------------------------------------------------------
# Smooth, rounder shapes at 1-2k triangles a model, and faces made of raised patches that hug the body (dome) and round
# strokes (stroke), placed by face coordinates: u to the right, v up, on the -Y (front) side.

def mesh_obj(name, bm, cell, smooth=True):
    me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free()
    o = bpy.data.objects.new(name, me); bpy.context.scene.collection.objects.link(o)
    paint(o, cell); shade(o, smooth); return o


def lathe(name, profile, cell, segs=20):
    """A body of revolution round Z from (radius, z) pairs, bottom to top, capped."""
    bm = bmesh.new()
    rings = [[bm.verts.new((r * math.cos(2 * math.pi * k / segs), r * math.sin(2 * math.pi * k / segs), z)) for k in range(segs)]
             for r, z in profile]
    for a, b in zip(rings, rings[1:]):
        for k in range(segs): bm.faces.new((a[k], a[(k + 1) % segs], b[(k + 1) % segs], b[k]))
    bm.faces.new(list(reversed(rings[0]))); bm.faces.new(rings[-1])
    bmesh.ops.recalc_face_normals(bm, faces=list(bm.faces))
    return mesh_obj(name, bm, cell)


def ellipsoid(name, center, radii, cell, segs=14, rings=9, taper=0.0, matrix=None):
    """A smooth ellipsoid; taper > 0 pulls it to a point towards +Y (a leaf), matrix turns it (about its centre)."""
    bm = bmesh.new()
    bmesh.ops.create_uvsphere(bm, u_segments=segs, v_segments=rings, radius=1)
    for v in bm.verts:
        x, y, z = v.co
        if taper: k = 1 - taper * max(0.0, y); x, z = x * k, z * k
        p = Vector((x * radii[0], y * radii[1], z * radii[2]))
        if matrix: p = matrix @ p
        v.co = p + Vector(center)
    return mesh_obj(name, bm, cell)


def frame(direction, up=(0, 0, 1)):
    """A rotation whose +Y points along direction, +Z as close to up as it can."""
    from mathutils import Matrix
    y = Vector(direction).normalized(); x = y.cross(Vector(up)); x = x.normalized() if x.length > 1e-6 else Vector((1, 0, 0))
    z = x.cross(y)
    return Matrix((x, y, z)).transposed()


def trunk_surface(profile):
    def radius(z):
        for (r0, z0), (r1, z1) in zip(profile, profile[1:]):
            if z0 <= z <= z1: return r0 + (r1 - r0) * (z - z0) / (z1 - z0)
        return profile[-1][0]
    def surf(u, v):
        r = radius(v); y = -math.sqrt(max(r * r - u * u, 1e-6)); slope = (radius(v + .01) - radius(v - .01)) / .02
        return Vector((u, y, v)), Vector((u / r, y / r, -slope)).normalized()
    return surf


def ellipsoid_surface(center, radii):
    a, b, c = radii
    def surf(u, v):
        y = -b * math.sqrt(max(1 - (u / a) ** 2 - (v / c) ** 2, 1e-4))
        return Vector(center) + Vector((u, y, v)), Vector((u / a / a, y / b / b, v / c / c)).normalized()
    return surf


def dome(name, surf, u0, v0, w, h, height, cell, segs=16, rings=3, outline=None, rot=0.0, base=0.0, flat=2.0):
    """A raised patch on the body: an oval (or outline(angle) -> unit (x, y)) w by h round (u0, v0), turned rot, its middle
    height above the surface (flat > 2 gives it a flatter top), its rim sunk to base."""
    bm = bmesh.new()
    def at(t, a):
        x, y = outline(a) if outline else (math.cos(a), math.sin(a))
        x, y = x * w * t, y * h * t
        x, y = x * math.cos(rot) - y * math.sin(rot), x * math.sin(rot) + y * math.cos(rot)
        p, n = surf(u0 + x, v0 + y)
        return p + n * (base + .004 + height * max(0.0, 1 - t ** flat) ** (1 / flat))
    centre = bm.verts.new(at(0, 0))
    ring = [[bm.verts.new(at(i / rings, 2 * math.pi * k / segs)) for k in range(segs)] for i in range(1, rings + 1)]
    for k in range(segs): bm.faces.new((centre, ring[0][k], ring[0][(k + 1) % segs]))
    for a, b in zip(ring, ring[1:]):
        for k in range(segs): bm.faces.new((a[k], b[k], b[(k + 1) % segs], a[(k + 1) % segs]))
    bm.normal_update(); bm.faces.ensure_lookup_table()
    if bm.faces[0].normal.dot(surf(u0, v0)[1]) < 0: bmesh.ops.reverse_faces(bm, faces=list(bm.faces))
    return mesh_obj(name, bm, cell)


def stroke(name, surf, points, radius, cell, base=0.0, sides=6):
    """A round tube along (u, v) points on the body, half sunk in it, with rounded ends."""
    bm = bmesh.new()
    spots = [surf(u, v) for u, v in points]
    centres = [p + n * (base + radius * .3) for p, n in spots]
    rings = []
    for i, (c, (p, n)) in enumerate(zip(centres, spots)):
        t = (centres[min(i + 1, len(centres) - 1)] - centres[max(i - 1, 0)]).normalized()
        b = t.cross(n).normalized(); nn = b.cross(t)
        rings.append([bm.verts.new(c + radius * (math.cos(2 * math.pi * k / sides) * nn + math.sin(2 * math.pi * k / sides) * b))
                      for k in range(sides)])
    for a, b in zip(rings, rings[1:]):
        for k in range(sides): bm.faces.new((a[k], a[(k + 1) % sides], b[(k + 1) % sides], b[k]))
    for ring, c, step in ((rings[0], centres[0], centres[0] - centres[1]), (rings[-1], centres[-1], centres[-1] - centres[-2])):
        tip = bm.verts.new(c + step.normalized() * radius * .8)
        for k in range(sides): bm.faces.new((ring[k], ring[(k + 1) % sides], tip))
    bmesh.ops.recalc_face_normals(bm, faces=list(bm.faces))
    return mesh_obj(name, bm, cell)


def arc(u0, v0, half, sag, n=9, lift=0.0):
    """Points of a curve from u0 - half to u0 + half whose middle sits sag below its ends (sag < 0: an upward bump)."""
    return [(u0 + half * x, v0 + lift - sag * (1 - x * x)) for x in (2 * i / (n - 1) - 1 for i in range(n))]


def face(style, surf, vc, s, base=0.0, blush=True):
    """The face of an option, centred at v = vc, s its size (1 on the trunk), raised base off the body; the parts in a list."""
    if base:
        body = surf
        def surf(u, v): p, n = body(u, v); return p + n * base, n
    parts, ex, ink = [], .112 * s, .03 * s
    def highlights(u, v, w, h, base):
        return [dome("Shine", surf, u - .32 * w, v + .36 * h, .3 * w, .3 * h, .006 * s, WHITE, 8, 2, base=base),
                dome("Shine2", surf, u + .34 * w, v - .4 * h, .14 * w, .14 * h, .004 * s, WHITE, 6, 1, base=base)]
    if style == 1:  # big glossy eyes, a lighter iris low in each, two shines, a small smile
        for side in (-1, 1):
            u, w, h = side * ex, .07 * s, .092 * s
            parts.append(dome("Eye", surf, u, vc, w, h, ink, INK, 16, 3, flat=4))
            parts.append(dome("Iris", surf, u, vc - .035 * s, .052 * s, .042 * s, .004 * s, IRIS, 12, 2, base=ink * .9, flat=4))
            parts += highlights(u, vc, w, h, ink)
        parts.append(stroke("Smile", surf, arc(0, vc - .1 * s, .042 * s, .022 * s, 7), .011 * s, INK))
    elif style == 2:  # happy closed eyes (two arches) and an open smile with a tongue
        for side in (-1, 1):
            pts = [(side * ex + .058 * s * math.cos(t), vc - .012 * s + .04 * s * math.sin(t))
                   for t in (math.pi * i / 8 for i in range(9))]
            parts.append(stroke("Eye", surf, pts, .017 * s, INK, sides=8))
        d = lambda a: (math.cos(a), math.sin(a) * (.25 if math.sin(a) > 0 else 1.0))  # flat top, round bottom
        parts.append(dome("Mouth", surf, 0, vc - .095 * s, .06 * s, .058 * s, .008 * s, MOUTH, 14, 3, outline=d, flat=4))
        parts.append(dome("Tongue", surf, 0, vc - .128 * s, .032 * s, .02 * s, .004 * s, TONGUE, 10, 2, base=.007 * s))
    else:  # round eyes under short firm brows, a sure little smile with one fang
        for side in (-1, 1):
            u, w, h = side * ex, .064 * s, .074 * s
            flat_top = lambda a: (math.cos(a), min(math.sin(a), .72))
            parts.append(dome("Eye", surf, u, vc, w, h, ink, INK, 16, 3, outline=flat_top, rot=side * math.radians(8), flat=4))
            parts += highlights(u, vc - .006 * s, w, h, ink)
            rect = lambda a: (math.copysign(abs(math.cos(a)) ** .5, math.cos(a)), math.copysign(abs(math.sin(a)) ** .5, math.sin(a)))
            parts.append(dome("Brow", surf, u + side * .006 * s, vc + .088 * s, .058 * s, .017 * s, .012 * s, INK, 12, 2,
                              outline=rect, rot=side * math.radians(12), flat=4))
        parts.append(stroke("Smile", surf, [(u + .008 * s, v) for u, v in arc(0, vc - .1 * s, .036 * s, .014 * s, 7)], .01 * s, INK))
        fang = lambda a: (math.cos(a) * (1 - .6 * max(0.0, -math.sin(a))), math.sin(a))
        parts.append(dome("Fang", surf, .022 * s, vc - .126 * s, .013 * s, .017 * s, .006 * s, WHITE, 8, 2, outline=fang))
    if blush:
        for side in (-1, 1):
            parts.append(dome("Blush", surf, side * .19 * s, vc - .07 * s, .045 * s, .026 * s, .005 * s, BLUSH, 10, 2))
    return parts


def build_cute(style):
    # ---- Root (대장): a round trunk with a root flare, a face plate, a leaf crown with a sprout, little twig arms --------
    profile = [(.25, .13), (.36, .2), (.385, .36), (.37, .6), (.35, .88), (.31, 1.06), (.24, 1.16), (.16, 1.2)]
    surf = trunk_surface(profile)
    trunk_parts = [
        lathe("TrunkBody", profile, BARK, 16),
        lathe("TrunkFlare", [(.3, .12), (.395, .2), (.4, .27), (.36, .32)], BARK_DARK, 16),
        ellipsoid("Crown", (0, .03, 1.27), (.4, .36, .25), LEAF, 12, 8),
        ellipsoid("Puff", (.25, -.04, 1.33), (.2, .19, .17), LEAF_LIGHT, 10, 6),
        ellipsoid("Puff2", (-.26, .02, 1.33), (.2, .19, .17), LEAF_DARK, 10, 6),
        ellipsoid("Puff3", (.02, .15, 1.42), (.22, .18, .17), LEAF, 10, 6),
        ellipsoid("SproutLeaf", (.07, -.02, 1.56), (.04, .1, .022), LEAF_LIGHT, 8, 4, .6, frame((.8, 0, .6), (0, -1, 0))),
        ellipsoid("SproutLeaf2", (-.07, -.02, 1.56), (.04, .1, .022), LEAF, 8, 4, .6, frame((-.8, 0, .6), (0, -1, 0))),
        ellipsoid("Bud", (0, -.02, 1.53), (.045, .045, .05), ACCENT, 8, 4),
        dome("Plate", surf, 0, .7, .25, .25, .012, PLATE, 16, 3, flat=6),
    ]
    for side in (-1, 1):  # a twig arm with a leaf at its end
        trunk_parts.append(ellipsoid("Arm", (side * .43, -.02, .66), (.035, .11, .035), BARK_DARK, 6, 4, 0, frame((side, 0, .55))))
        trunk_parts.append(ellipsoid("Hand", (side * .53, -.03, .73), (.06, .1, .025), LEAF_DARK, 8, 4, .5,
                                     frame((side * .6, 0, .8), (0, -1, 0))))
    trunk_parts += face(style, surf, .7, 1, base=.012)
    trunk = join(trunk_parts, "Trunk"); pivot(trunk, (0, 0, 0))  # the model stands on its origin
    legs = []
    for i in range(4):
        a = math.radians(45 + 90 * i)
        hip = (math.cos(a) * .2, math.sin(a) * .2, .22)
        # a root leg: a rounded tapering stump from the hip down to a round foot; the origin at the hip so it swings there
        leg = ellipsoid("Leg%d" % i, (0, 0, -.12), (.085, .085, .15), BARK_DARK, 8, 5)
        foot = ellipsoid("Foot", (0, -.045, -.26), (.08, .105, .055), BARK, 8, 4)
        leg = join([leg, foot], "Leg%d" % i); pivot(leg, (0, 0, 0))
        leg.location = hip
        leg.rotation_euler = (math.radians(-18), 0, a + math.radians(90))  # foot out, leaning out a little
        legs.append(leg)
    for leg in legs: leg.parent = trunk
    export([trunk] + legs, "TreeLegion.fbx")

    # ---- Child node: a light leaf ball for the face in a darker leaf hood, two leaf hands, a sprout; origin at the ball's
    # middle, as before -------------------------------------------------------------------------------------------------
    bpy.ops.object.select_all(action="SELECT"); bpy.ops.object.delete()
    centre, radii = (0, 0, .3), (.27, .24, .25)
    surf = ellipsoid_surface(centre, radii)
    node_parts = [
        ellipsoid("Leaves", centre, radii, LEAF_LIGHT, 16, 10),
        ellipsoid("Hood", (0, .1, .34), (.31, .2, .29), LEAF, 12, 8),
        ellipsoid("Stem", (0, 0, .04), (.045, .045, .09), BARK, 6, 4),
    ]
    for k, deg in enumerate((-64, -32, 0, 32, 64)):  # a fan of round leaves over the top, behind the face
        a = math.radians(deg); out = Vector((math.sin(a), .25, math.cos(a)))
        node_parts.append(ellipsoid("Leaf", Vector(centre) + Vector((math.sin(a) * .24, .07, math.cos(a) * .24)) + out * .04,
                                    (.1, .13, .035), (LEAF_DARK, LEAF, LEAF_DEEP)[k % 3], 10, 6, .25, frame(out, (0, -1, 0))))
    for side in (-1, 1):  # leaf hands
        node_parts.append(ellipsoid("Hand", (side * .28, -.02, .2), (.055, .085, .025), LEAF_DARK, 8, 4, .4,
                                    frame((side, 0, -.35), (0, -1, 0))))
    node_parts += face(style, surf, .025, .78)  # a little high: the battle camera looks down on it
    node = join(node_parts, "Crown"); pivot(node, centre)
    export([node], "TreeLegionNode.fbx")


if STYLE: build_cute(STYLE)
else: build_current()
print("[tree_legion] wrote", OUT, "style", STYLE)

# Optional look check: blender -b --factory-startup -P tree_legion.py -- <preview.png> renders both models side by side.
if PREVIEW:
    bpy.ops.object.select_all(action="SELECT"); bpy.ops.object.delete()
    bpy.ops.import_scene.fbx(filepath=os.path.join(OUT, "TreeLegion.fbx"))
    for o in bpy.context.selected_objects:
        if o.parent is None: o.location.x -= .5
    bpy.ops.import_scene.fbx(filepath=os.path.join(OUT, "TreeLegionNode.fbx"))
    for o in bpy.context.selected_objects:
        if o.parent is None: o.location.x += .6; o.location.z += .6
    scene = bpy.context.scene
    cam = bpy.data.objects.new("Cam", bpy.data.cameras.new("Cam")); scene.collection.objects.link(cam); scene.camera = cam
    cam.location = (0.6, -3.6, 1.9); cam.rotation_euler = (math.radians(72), 0, math.radians(8))
    sun = bpy.data.objects.new("Sun", bpy.data.lights.new("Sun", "SUN")); scene.collection.objects.link(sun)
    sun.rotation_euler = (math.radians(40), math.radians(20), math.radians(30)); sun.data.energy = 3
    scene.world = bpy.data.worlds.new("W"); scene.world.color = (.35, .4, .5)
    scene.render.resolution_x, scene.render.resolution_y = 800, 600
    scene.render.filepath = PREVIEW
    bpy.ops.render.render(write_still=True)

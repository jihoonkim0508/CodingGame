# Layout drafts for the 군단 트리 (tree legion): today's sideways fan next to a crown that leans back behind the root, built headless:
#   "C:\Program Files\Blender Foundation\Blender 5.3\blender.exe" -b --factory-startup -P "Art~/TreeLegion/tree_legion_layout_drafts.py" [-- cur|A|B [percent]]
# Places the current TreeLegion.fbx / TreeLegionNode.fbx as the full depth-3 tree (root + 2 + 4, the 4 leaves open with their halo)
# and writes 1920x1080 PNGs to 시안/2026-11-30/군단 트리 뒤로 빼기 배치/. Draft pictures only: nothing under Assets/ changes.
import bpy, math, os, sys
from mathutils import Matrix, Vector

HERE = os.path.dirname(os.path.abspath(__file__))
REPO = os.path.normpath(os.path.join(HERE, "..", ".."))
MODELS = os.path.join(REPO, "Assets", "!_Project", "Defense", "Models", "TreeLegion")
OUT = os.path.join(REPO, "시안", "군단 트리 뒤로 빼기 배치")
ARGS = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
ONLY = ARGS[0] if ARGS else ""
PERCENT = int(ARGS[1]) if len(ARGS) > 1 else 100

UP, RIGHT, AWAY = Vector((0, 0, 1)), Vector((1, 0, 0)), Vector((0, 1, 0))  # the battle camera looks along +Y, pitched down
WALK = Vector((1, -1, 0)).normalized()  # the road: toward the camera and to the right, 45° (3/4 front)
BACK, SIDE = -WALK, WALK.cross(UP)  # SIDE = the walker's right
TRUNK_TOP, SCALE = 1.15, {1: 1, 2: .75, 3: .6}
KEYS = [(1, 0), (2, 0), (2, 1), (3, 0), (3, 1), (3, 2), (3, 3)]  # (depth, slot)
LIGHT = Vector((-.45, -.55, .7)).normalized()  # from the upper left, camera side
PITCH, DIST, LENS = 47.5, 8.5, 50
TARGET = UP * 1.4 + BACK * .3  # every picture: same aim point, distance and lens
BATTLE = Vector((0, math.cos(math.radians(PITCH)), -math.sin(math.radians(PITCH))))
SIDEWAYS = -SIDE  # from the walker's right, so it walks to the right of the picture


def lin(c):  # Unity colours are sRGB
    return tuple(x / 12.92 if x <= .04045 else ((x + .055) / 1.055) ** 2.4 for x in c)


bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene
for engine in ("BLENDER_EEVEE", "BLENDER_EEVEE_NEXT"):
    try:
        scene.render.engine = engine; break
    except TypeError:
        pass
scene.render.resolution_x, scene.render.resolution_y, scene.render.resolution_percentage = 1920, 1080, PERCENT
scene.view_settings.view_transform = "Standard"
if hasattr(scene, "eevee"): scene.eevee.taa_render_samples = 32
world = bpy.data.worlds.new("Grey"); scene.world = world
try:
    world.use_nodes = True
except AttributeError:
    pass
bg = next(n for n in world.node_tree.nodes if n.type == "BACKGROUND")
bg.inputs[0].default_value = (*lin((.86, .87, .89)), 1)


def cel(name, color=(1, 1, 1), tint=(1, 1, 1), image=None, shaded=True):
    """Soft cel shading as an emission: base colour x a 3-step ramp of N.L x the view's tint, the same in every view."""
    m = bpy.data.materials.new(name); m.use_nodes = True
    nt = m.node_tree; nt.nodes.clear(); link = nt.links.new
    if image:
        base = nt.nodes.new("ShaderNodeTexImage"); base.image = image; base.interpolation = "Closest"
    else:
        base = nt.nodes.new("ShaderNodeRGB"); base.outputs[0].default_value = (*lin(color), 1)
    col = base.outputs[0]
    if shaded:
        geo = nt.nodes.new("ShaderNodeNewGeometry")
        dot = nt.nodes.new("ShaderNodeVectorMath"); dot.operation = "DOT_PRODUCT"; dot.inputs[1].default_value = LIGHT
        link(geo.outputs["Normal"], dot.inputs[0])
        half = nt.nodes.new("ShaderNodeMath"); half.operation = "MULTIPLY_ADD"
        half.inputs[1].default_value = half.inputs[2].default_value = .5
        link(dot.outputs["Value"], half.inputs[0])
        ramp = nt.nodes.new("ShaderNodeValToRGB"); link(half.outputs[0], ramp.inputs[0])
        els = ramp.color_ramp.elements
        els[0].position, els[0].color = .36, (.58, .58, .64, 1)  # shade, a little cool
        els[1].position, els[1].color = .44, (.86, .86, .86, 1)
        els.new(.7).color = (.86, .86, .86, 1)
        els.new(.78).color = (1, 1, 1, 1)
        mul = nt.nodes.new("ShaderNodeVectorMath"); mul.operation = "MULTIPLY"
        link(col, mul.inputs[0]); link(ramp.outputs[0], mul.inputs[1]); col = mul.outputs[0]
    tinted = nt.nodes.new("ShaderNodeVectorMath"); tinted.operation = "MULTIPLY"; tinted.inputs[1].default_value = lin(tint)
    link(col, tinted.inputs[0])
    emit = nt.nodes.new("ShaderNodeEmission"); link(tinted.outputs[0], emit.inputs["Color"])
    out = nt.nodes.new("ShaderNodeOutputMaterial"); link(emit.outputs[0], out.inputs["Surface"])
    return m


def halo_material():
    """DefenseTreeView's halo: (1, .95, .3) at half alpha."""
    m = bpy.data.materials.new("Halo"); m.use_nodes = True
    nt = m.node_tree; nt.nodes.clear(); link = nt.links.new
    emit = nt.nodes.new("ShaderNodeEmission"); emit.inputs["Color"].default_value = (*lin((1, .95, .3)), 1)
    clear = nt.nodes.new("ShaderNodeBsdfTransparent")
    mix = nt.nodes.new("ShaderNodeMixShader"); mix.inputs[0].default_value = .5
    link(clear.outputs[0], mix.inputs[1]); link(emit.outputs[0], mix.inputs[2])
    out = nt.nodes.new("ShaderNodeOutputMaterial"); link(mix.outputs[0], out.inputs["Surface"])
    if hasattr(m, "surface_render_method"): m.surface_render_method = "BLENDED"
    else: m.blend_method = "BLEND"
    m.use_backface_culling = True
    return m


def load(filename):
    """The FBX as one mesh object with its transforms applied (model space, Z up, face toward -Y)."""
    before = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=os.path.join(MODELS, filename))
    new = [o for o in bpy.data.objects if o not in before]
    meshes = [o for o in new if o.type == "MESH"]
    empties = [o for o in new if o.type != "MESH"]
    bpy.ops.object.select_all(action="DESELECT")
    for o in meshes: o.select_set(True)
    bpy.context.view_layer.objects.active = meshes[0]
    if len(meshes) > 1: bpy.ops.object.join()
    o = bpy.context.view_layer.objects.active
    bpy.ops.object.parent_clear(type="CLEAR_KEEP_TRANSFORM")
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    for e in empties: bpy.data.objects.remove(e)
    lo = [min(v.co[i] for v in o.data.vertices) for i in range(3)]
    hi = [max(v.co[i] for v in o.data.vertices) for i in range(3)]
    print("[layout] %s bounds %s .. %s" % (filename, [round(x, 2) for x in lo], [round(x, 2) for x in hi]))
    return o, lo, hi


def dress(o, mat):  # per object (the nodes share one mesh)
    if len(o.data.materials) != 1: o.data.materials.clear(); o.data.materials.append(mat)
    o.material_slots[0].link = "OBJECT"; o.material_slots[0].material = mat


def flat(name, points, color, z):
    me = bpy.data.meshes.new(name)
    me.from_pydata([(p.x, p.y, z) for p in points], [], [list(range(len(points)))])
    o = bpy.data.objects.new(name, me); scene.collection.objects.link(o)
    me.materials.append(cel(name, color, shaded=False))
    return o


palette = bpy.data.images.load(os.path.join(MODELS, "TreePalette.png"))
closed = cel("Closed bark", tint=(.58, .52, .5), image=palette)  # DefenseTreeView.Tint: a node with living children
lit = cel("Open", tint=(1.17, 1.17, 1.02), image=palette)  # an open node, mid-pulse
branch_mat = cel("Branch", (.55, .38, .26))
halo_mat = halo_material()

root, root_lo, _ = load("TreeLegion.fbx")
dress(root, closed)
crown, crown_lo, _ = load("TreeLegionNode.fbx")
crown.data.transform(Matrix.Translation((0, 0, -(crown_lo[2] + .36))))  # the node's origin is its crown centre (Leaves blob)
views = {(1, 0): root, (2, 0): crown}
for key in KEYS[2:]:
    views[key] = crown.copy(); scene.collection.objects.link(views[key])
for key in KEYS[1:]: dress(views[key], lit if key[0] == 3 else closed)

bpy.ops.mesh.primitive_cylinder_add(vertices=12, radius=.5, depth=2)  # Unity's cylinder primitive
stick = bpy.context.active_object; stick.data.materials.append(branch_mat)
for p in stick.data.polygons: p.use_smooth = len(p.vertices) == 4
sticks = [stick] + [stick.copy() for _ in range(5)]
for s in sticks[1:]: scene.collection.objects.link(s)
bpy.ops.mesh.primitive_uv_sphere_add(segments=32, ring_count=16, radius=.5)
halo = bpy.context.active_object; halo.data.materials.append(halo_mat)
for p in halo.data.polygons: p.use_smooth = True
halos = [halo] + [halo.copy() for _ in range(3)]
for h in halos[1:]: scene.collection.objects.link(h)

floor = root_lo[2] - .005
road = flat("Road", [WALK * a + SIDE * b for a, b in ((-8, -.7), (-8, .7), (8, .7), (8, -.7))], (.97, .92, .79), floor)
flat("Shadow", [Vector((math.cos(a) * .45, math.sin(a) * .45, 0)) for a in (i * math.pi / 12 for i in range(24))], (.87, .81, .67), floor + .002)
for ahead in (1.3, 1.85, 2.4):  # arrows on the road: the way it walks
    c = WALK * ahead
    flat("Arrow", [c + WALK * .2, c - WALK * .08 + SIDE * .22, c - WALK * .08 - SIDE * .22], (.89, .82, .65), floor + .002)

cam = bpy.data.objects.new("Cam", bpy.data.cameras.new("Cam")); scene.collection.objects.link(cam); scene.camera = cam
cam.data.lens = LENS


def current():
    """Today's DefenseTreeView.Spot: across the camera's right (2.6 wide), 1.45 / 2.05 up, .12 away per level."""
    pos, rot = {(1, 0): Vector()}, {}
    for d, s in KEYS[1:]:
        across = ((s + .5) / (1 << (d - 1)) - .5) * 2.6
        pos[(d, s)] = RIGHT * across + UP * (1.45 + (d - 2) * .6) + AWAY * (.12 * (d - 1))
        rot[(d, s)] = Matrix.Identity(3)  # leaf faces toward the player
    return pos, rot, Matrix.Identity(3)


def leaning(v, sway=0, gust=0):
    """The crown leaning back behind the root: level by level from the trunk top along an axis tilted theta from upright
    toward BACK (away from where it walks), spread a little across the camera's right like today (narrower), the inner leaves
    a bit higher so the top row arcs like a crown. The wind pushes it along the camera's right, more at each depth, and the
    trunk rocks a little at its feet."""
    tilt = Matrix.Rotation(math.radians(v["trunk"] * sway), 3, AWAY)
    pos, rot = {(1, 0): Vector()}, {}
    for d, s in KEYS[1:]:
        lean = tilt @ (UP * TRUNK_TOP)
        for i in range(d - 1):
            a = math.radians(v["theta"][i] + gust)
            lean = lean + (UP * math.cos(a) + BACK * math.sin(a)) * v["length"][i]
        across = ((s + .5) / (1 << (d - 1)) - .5) * v["width"]
        arc = (v["arc"] if s in (1, 2) else -v["droop"]) if d == 3 else 0
        pos[(d, s)] = lean + RIGHT * (across + sway * v["sway"][d - 2]) + UP * (arc - abs(sway) * v["dip"][d - 2])
        rot[(d, s)] = (Matrix.Rotation(math.radians(v["roll"][d - 2] * sway), 3, AWAY)
                       @ Matrix.Rotation(math.radians(v["blow"] * (d - 1) + gust * .6), 3, SIDE))  # the crown blown back
    return pos, rot, tilt


def place(layout):
    pos, rot, tilt = layout
    root.matrix_world = tilt.to_4x4() @ Matrix.Rotation(math.radians(45), 4, "Z")  # its face (-Y) along WALK
    top = tilt @ (UP * TRUNK_TOP)
    for key in KEYS[1:]:
        views[key].matrix_world = Matrix.Translation(pos[key]) @ rot[key].to_4x4() @ Matrix.Scale(SCALE[key[0]], 4)
    for n, (d, s) in enumerate(KEYS[1:]):  # DefenseTreeView.Branch: parent anchor -> child, .09 x the child's scale thick
        a = top if d == 2 else pos[(2, s // 2)]
        b = pos[(d, s)]; span = b - a; thick = .09 * SCALE[d]
        sticks[n].matrix_world = (Matrix.Translation((a + b) / 2) @ span.to_track_quat("Z", "Y").to_matrix().to_4x4()
                                  @ Matrix.Diagonal((thick, thick, span.length / 2, 1)))
    for n, key in enumerate(KEYS[3:]):  # the open leaves' halo, .95 of a unit sphere on the node
        halos[n].matrix_world = Matrix.Translation(pos[key]) @ Matrix.Scale(.95 * SCALE[3], 4)


def shoot(name, layout, look):
    key = "cur" if name.startswith("현재") else name[0]
    if ONLY and ONLY != key: return
    place(layout)
    cam.location = TARGET - look.normalized() * DIST
    cam.rotation_euler = look.to_track_quat("-Z", "Y").to_euler()
    scene.render.filepath = os.path.join(OUT, name + ".png")
    bpy.ops.render.render(write_still=True)
    print("[layout] wrote", scene.render.filepath)


VARIANTS = {
    # theta / length: the lean from upright and the distance, trunk top -> depth 2 and depth 2 -> depth 3; width: across the
    # camera (today 2.6); arc / droop: the inner leaves up, the outer ones down; sway / dip / roll: the wind, per depth
    "A 살짝 뒤로": dict(theta=(30, 30), length=(.62, .68), width=2.2, arc=.1, droop=0, blow=5, trunk=2.5,
                     sway=(.16, .38), dip=(.02, .06), roll=(6, 12)),
    "B 더 뒤로 날리기": dict(theta=(48, 68), length=(.68, .74), width=2.2, arc=.06, droop=.1, blow=9, trunk=3,
                        sway=(.2, .48), dip=(.03, .09), roll=(8, 15)),
}
os.makedirs(OUT, exist_ok=True)
shoot("현재 배치 - 정면", current(), BATTLE)
shoot("현재 배치 - 옆", current(), SIDEWAYS)
for name, v in VARIANTS.items():
    shoot(name + " - 정면", leaning(v), BATTLE)
    shoot(name + " - 옆", leaning(v), SIDEWAYS)
    shoot(name + " - 바람 1", leaning(v, sway=-1), BATTLE)  # swayed left
    shoot(name + " - 바람 2", leaning(v, gust=14), BATTLE)  # a gust: blown further back
    shoot(name + " - 바람 3", leaning(v, sway=1), BATTLE)  # swayed right

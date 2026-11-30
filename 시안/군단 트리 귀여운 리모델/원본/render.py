# The four draft shots of one cute-remodel option, from the FBX that Art~/TreeLegion/tree_legion.py --style N wrote:
#   blender -b --factory-startup -P render.py -- <fbx dir> <out dir> <ShotRobot.fbx>
# 대장 얼굴 정면, 마디 얼굴 정면, 깊이 3 꽉 채움 정면 (DefenseTreeView's layout, tints and halos at the battle camera's 47.5°
# pitch) and 로봇과 크기 비교 (the battle camera itself: 47.5°, 41.3° fov, 32.9 away, 1920x1080; a crop shown 3x, pixels kept).
# Matte cel look: two soft bands on N.L, no outline, on light grey.
import bpy, math, os, sys
import numpy as np
from mathutils import Vector

FBX, OUT, ROBOT = (os.path.abspath(a) for a in sys.argv[sys.argv.index("--") + 1:][:3])  # Blender writes relative paths from C:\nos.makedirs(OUT, exist_ok=True)
LIGHT = Vector((-.45, -.75, .65)).normalized()  # toward the light: front, left, above
BG = (.71, .72, .76)                               # linear; about 220,221,226 on screen

bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene
scene.render.engine = "BLENDER_EEVEE"
scene.view_settings.view_transform = "Standard"; scene.view_settings.look = "None"
scene.eevee.taa_render_samples = 32
scene.world = bpy.data.worlds.new("Grey"); scene.world.use_nodes = True
bg = next(n for n in scene.world.node_tree.nodes if n.type == "BACKGROUND"); bg.inputs[0].default_value = (*BG, 1)
cam = bpy.data.objects.new("Cam", bpy.data.cameras.new("Cam")); scene.collection.objects.link(cam); scene.camera = cam


def cel(name, image=None, colour=(1, 1, 1), tint=(1, 1, 1), closest=True):
    m = bpy.data.materials.new(name); m.use_nodes = True
    nt = m.node_tree; N, L = nt.nodes, nt.links; N.clear()
    geo = N.new("ShaderNodeNewGeometry")
    dot = N.new("ShaderNodeVectorMath"); dot.operation = "DOT_PRODUCT"; dot.inputs[1].default_value = LIGHT
    L.new(geo.outputs["Normal"], dot.inputs[0])
    ramp = N.new("ShaderNodeValToRGB"); r = ramp.color_ramp; r.interpolation = "LINEAR"
    r.elements[0].position, r.elements[0].color = .38, (.66, .66, .72, 1)  # shadow, a little cool
    r.elements[1].position, r.elements[1].color = .52, (1, 1, 1, 1)
    r.elements.new(.8).color = (1, 1, 1, 1)
    rng = N.new("ShaderNodeMapRange"); rng.inputs["From Min"].default_value = -1
    L.new(dot.outputs["Value"], rng.inputs["Value"]); L.new(rng.outputs["Result"], ramp.inputs[0])
    if image:
        tex = N.new("ShaderNodeTexImage"); tex.image = image; tex.interpolation = "Closest" if closest else "Linear"; albedo = tex.outputs[0]
    else:
        rgb = N.new("ShaderNodeRGB"); rgb.outputs[0].default_value = (*colour, 1); albedo = rgb.outputs[0]
    m1 = N.new("ShaderNodeVectorMath"); m1.operation = "MULTIPLY"; L.new(albedo, m1.inputs[0]); L.new(ramp.outputs[0], m1.inputs[1])
    m2 = N.new("ShaderNodeVectorMath"); m2.operation = "MULTIPLY"; L.new(m1.outputs[0], m2.inputs[0]); m2.inputs[1].default_value = tint
    em = N.new("ShaderNodeEmission"); L.new(m2.outputs[0], em.inputs[0])
    out = N.new("ShaderNodeOutputMaterial"); L.new(em.outputs[0], out.inputs[0])
    return m


def srgb_to_linear(c): return tuple(x / 12.92 if x <= .04045 else ((x + .055) / 1.055) ** 2.4 for x in c)


def halo_material():
    m = bpy.data.materials.new("Halo"); m.use_nodes = True
    nt = m.node_tree; N, L = nt.nodes, nt.links; N.clear()
    em = N.new("ShaderNodeEmission"); em.inputs[0].default_value = (*srgb_to_linear((1, .95, .3)), 1)
    tr = N.new("ShaderNodeBsdfTransparent")
    mix = N.new("ShaderNodeMixShader"); mix.inputs[0].default_value = .5
    L.new(tr.outputs[0], mix.inputs[1]); L.new(em.outputs[0], mix.inputs[2])
    out = N.new("ShaderNodeOutputMaterial"); L.new(mix.outputs[0], out.inputs[0])
    try: m.surface_render_method = "BLENDED"
    except AttributeError: m.blend_method = "BLEND"
    m.use_backface_culling = True
    return m


palette = bpy.data.images.load(os.path.join(FBX, "TreePalette.png"))
TREE = cel("Tree", palette)
DARK = cel("TreeDark", palette, tint=(.58, .52, .5))          # DefenseTreeView.Tint: a node with living children
BRIGHT = cel("TreeBright", palette, tint=(1.175, 1.175, 1.025))  # an open node, halfway through its pulse
BRANCH = cel("Branch", colour=srgb_to_linear((.55, .38, .26)))
HALO = halo_material()


def load(path):
    before = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=path)
    return [o for o in bpy.data.objects if o not in before]


def tree_root(at, tint):
    """The 대장: Trunk tinted (the view's body renderer), its legs as painted."""
    objs = load(os.path.join(FBX, "TreeLegion.fbx"))
    for o in objs:
        if o.type == "MESH": o.data.materials.clear(); o.data.materials.append(tint if o.name.startswith("Trunk") else TREE)
    top = next(o for o in objs if o.parent is None); top.location = at
    return objs


def tree_node(spot, scale, tint):
    """A node whose view stands at spot: the model 0.3 up inside it, all scaled by its depth (DefenseTreeView.ScaleOf)."""
    objs = load(os.path.join(FBX, "TreeLegionNode.fbx"))
    o = objs[0]; o.data.materials.clear(); o.data.materials.append(tint)
    o.location = Vector(spot) + Vector((0, 0, .3 * scale)); o.scale = (scale,) * 3
    return objs


def sphere(name, at, radii, material, segs=32):
    bpy.ops.mesh.primitive_uv_sphere_add(segments=segs, ring_count=segs // 2, radius=1, location=at)
    o = bpy.context.active_object; o.name = name; o.scale = radii; o.data.materials.append(material)
    for p in o.data.polygons: p.use_smooth = True
    return o


def stick(a, b, thick):
    a, b = Vector(a), Vector(b)
    bpy.ops.mesh.primitive_cylinder_add(vertices=12, radius=thick / 2, depth=(b - a).length, location=(a + b) / 2)
    o = bpy.context.active_object; o.rotation_mode = "QUATERNION"; o.rotation_quaternion = Vector((0, 0, 1)).rotation_difference(b - a)
    o.data.materials.append(BRANCH)
    return o


def full_tree(origin):
    """A full depth-3 tree as DefenseTreeView lays it out, the camera looking along +Y: depth d at height 1.45 + (d - 2) * 0.6,
    spread over 2.6 by slot, 0.12 * (d - 1) further away, scale 1 / 0.75 / 0.6; branches from the trunk top (1.15) or a node's
    spot; inner nodes dark, leaves bright in a halo."""
    o = Vector(origin)
    tree_root(o, DARK)
    spot = {(1, 0): o}
    for d in (2, 3):
        for s in range(1 << (d - 1)):
            spot[(d, s)] = o + Vector((((s + .5) / (1 << (d - 1)) - .5) * 2.6, .12 * (d - 1), 1.45 + (d - 2) * .6))
    for (d, s), at in spot.items():
        if d == 1: continue
        scale = 1.05 - .15 * d
        parent = spot[(d - 1, s >> 1)] + (Vector((0, 0, 1.15)) if d == 2 else Vector())
        stick(parent, at, .09 * scale)
        tree_node(at, scale, BRIGHT if d == 3 else DARK)
        if d == 3: sphere("Halo", at, (.475 * scale,) * 3, HALO)


def robot(at):
    """The ranged robot as Shooter.prefab shows it: ShotRobot at 1.15x standing on its 0.24 high base disc."""
    objs = load(ROBOT)
    for o in [o for o in objs if o.type == "MESH" and not o.name.startswith("RangedRobot")]:
        objs.remove(o); bpy.data.objects.remove(o)
    mesh = next(o for o in objs if o.type == "MESH")
    src = next(n for n in mesh.active_material.node_tree.nodes if n.type == "TEX_IMAGE").image
    mesh.data.materials.clear(); mesh.data.materials.append(cel("Robot", src, closest=False))
    rig = next(o for o in objs if o.parent is None)
    for o in objs: o.animation_data_clear()  # the imported clip keys the rig's place
    rig.scale = (1.15,) * 3; bpy.context.view_layer.update()
    low = min((mesh.matrix_world @ Vector(c)).z for c in mesh.bound_box)
    rig.location = Vector(at) + Vector((0, 0, .24 - low))
    bpy.ops.mesh.primitive_cylinder_add(vertices=32, radius=.43, depth=.24, location=Vector(at) + Vector((0, 0, .12)))
    bpy.context.active_object.data.materials.append(cel("Base", colour=srgb_to_linear((.36, .38, .42))))
    return objs


def clear():
    for o in list(bpy.data.objects):
        if o is not cam: bpy.data.objects.remove(o)


def aim(target, pitch, distance, lens=None, fov=None, yaw=0.0):
    """Camera looking at target from the front (-Y side), pitched down by pitch degrees."""
    p, y = math.radians(pitch), math.radians(yaw)
    back = Vector((math.sin(y) * math.cos(p), -math.cos(y) * math.cos(p), math.sin(p)))
    cam.location = Vector(target) + back * distance
    cam.rotation_euler = (math.radians(90) - p, 0, y)
    if lens: cam.data.lens_unit = "MILLIMETERS"; cam.data.lens = lens
    if fov: cam.data.sensor_fit = "VERTICAL"; cam.data.angle_y = math.radians(fov)


def shot(name, w, h):
    scene.render.resolution_x, scene.render.resolution_y = w, h
    scene.render.filepath = os.path.join(OUT, name + ".png")
    bpy.ops.render.render(write_still=True)
    return scene.render.filepath


# 대장 얼굴 정면
tree_root((0, 0, 0), TREE)
aim((0, 0, .74), 6, 6.5, lens=105); shot("대장 얼굴 정면", 1200, 1200)
clear()
# 마디 얼굴 정면 (a node at full size, as depth 1 would be; the face is what to judge)
tree_node((0, 0, 0), 1, TREE)
aim((0, 0, .32), 6, 4.2, lens=105); shot("마디 얼굴 정면", 1200, 1200)
clear()
# 깊이 3 꽉 채움 정면
full_tree((0, 0, 0))
aim((0, .25, 1.15), 47.5, 6.6, lens=50); shot("깊이 3 꽉 채움 정면", 1600, 1200)
clear()
# 로봇과 크기 비교: the shooter, a lone 대장 (depth 1: open, bright, in its halo) and a full depth-3 tree, at battle-camera size
robot((-1.6, 0, 0))
tree_root((0, 0, 0), BRIGHT)
sphere("Halo", (0, 0, .7), (.55, .55, .85), HALO)
full_tree((2.6, 0, 0))
aim((.9, .3, .9), 47.5, 32.9, fov=41.34)
scene.render.use_border = True; scene.render.use_crop_to_border = True
scene.render.border_min_x, scene.render.border_max_x = .5 - 240 / 1920, .5 + 240 / 1920
scene.render.border_min_y, scene.render.border_max_y = .5 - 135 / 1080, .5 + 135 / 1080
path = shot("로봇과 크기 비교", 1920, 1080)
scene.render.use_border = False
img = bpy.data.images.load(path)
w, h = img.size
px = np.array(img.pixels[:], dtype=np.float32).reshape(h, w, 4)
big = np.repeat(np.repeat(px, 3, axis=0), 3, axis=1)
out = bpy.data.images.new("big", w * 3, h * 3, alpha=True); out.pixels = big.ravel().tolist()
out.filepath_raw = path; out.file_format = "PNG"; out.save()
print("[render] wrote", OUT, "crop", w, h)

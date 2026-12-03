# 시안: five replacements for Stage 4's ServerSwitchTree (the front-left notch), in server_room.py's frame and style: cell units,
# x right, y up, z away from the camera (fronts face -z), origin at the switch tree's spot; server material names. Every option
# stays under ServerRack_Low (top .53) and about the old tree's footprint (x -1.2..1.2, z -1.15..0.3; the draft moves them into the notch). Option 5 is two
# ServerRack_Low (no model here). Run headless:
#   blender -b --factory-startup -P "Art~/ServerRoom/tree_spot_options.py" -- <output folder> [preview.png]
import math, sys, bpy
from mathutils import Vector

args = sys.argv[sys.argv.index("--") + 1:]
out = args[0]
preview = args[1] if len(args) > 1 else None
made = []


def clear():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def to_b(p):
    return (-p[0], -p[2], p[1])


def finish(o, material, bevel, segments=2):
    o.data.materials.append(bpy.data.materials.get(material) or bpy.data.materials.new(material))
    if bevel > 0:
        mod = o.modifiers.new("bevel", "BEVEL")
        mod.width = bevel; mod.segments = segments; mod.limit_method = "ANGLE"
    return o


def box(c, s, material, bevel=0.0, segments=2):
    bpy.ops.mesh.primitive_cube_add(size=1, location=to_b(c))
    o = bpy.context.active_object
    o.scale = (s[0], s[2], s[1])
    bpy.ops.object.transform_apply(scale=True)
    return finish(o, material, bevel, segments)


def bar(a, b, w, t, material, bevel=0.004):
    # A thin bar from a to b (draft frame), w wide across, t thick (towards the bar's "up" side).
    a, b = Vector(to_b(a)), Vector(to_b(b))
    d = b - a
    bpy.ops.mesh.primitive_cube_add(size=1, location=(a + b) / 2)
    o = bpy.context.active_object
    o.scale = (w, t, d.length)
    o.rotation_mode = "QUATERNION"; o.rotation_quaternion = d.to_track_quat("Z", "Y")
    bpy.ops.object.transform_apply()
    return finish(o, material, bevel, 1)


def disc(c, diameter, thick, axis, material, verts=32, bevel=0.0):
    # A cylinder along the draft's x, y or z.
    rot = {"x": (0, math.pi / 2, 0), "y": (0, 0, 0), "z": (math.pi / 2, 0, 0)}[axis]
    bpy.ops.mesh.primitive_cylinder_add(vertices=verts, radius=diameter / 2, depth=thick, location=to_b(c), rotation=rot)
    return finish(bpy.context.active_object, material, bevel, 2)


def export(name):
    objs = [o for o in bpy.context.scene.objects if o.type == "MESH"]
    for o in objs:
        bpy.context.view_layer.objects.active = o
        for m in list(o.modifiers):
            bpy.ops.object.modifier_apply(modifier=m.name)
    bpy.ops.object.select_all(action="DESELECT")
    for o in objs: o.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]
    bpy.ops.object.join()
    o = bpy.context.active_object
    o.name = name
    bpy.ops.object.transform_apply()  # the origin at the spot (a disc may have come first)
    bpy.ops.object.shade_auto_smooth(angle=math.radians(35))
    bpy.ops.export_scene.fbx(filepath=f"{out}/{name}.fbx", use_selection=True, apply_scale_options="FBX_SCALE_ALL",
                             axis_forward="-Z", axis_up="Y", bake_space_transform=True, mesh_smooth_type="FACE",
                             add_leaf_bones=False, bake_anim=False)
    tris = sum(len(p.vertices) - 2 for p in o.data.polygons)
    top = max((o.matrix_world @ v.co).z for v in o.data.vertices)
    made.append((name, tris))
    print(f"[tree_spot] {name}: {tris} tris, top {top:.3f}")


def cooler():
    # 1 냉각기 (항온항습기): a white cabinet, two round fan grilles on its face, a small amber status window on top.
    clear()
    z = -.45
    box((0, .02, z), (1.26, .04, .58), "ServerDark", .006)
    box((0, .24, z), (1.3, .4, .62), "ServerWhite", .03, 3)
    box((0, .452, z), (1.32, .024, .64), "ServerGrey", .01)
    front = z - .31
    for x in (-.32, .32):
        disc((x, .24, front - .004), .34, .012, "z", "ServerGrey", 40)
        disc((x, .24, front - .008), .29, .012, "z", "ServerDark", 40)
        for k in range(3):
            a = math.radians(90 + k * 60)
            d = (math.cos(a) * .135, math.sin(a) * .135)
            bar((x - d[0], .24 - d[1], front - .016), (x + d[0], .24 + d[1], front - .016), .022, .006, "ServerGrey", 0)
        disc((x, .24, front - .018), .07, .012, "z", "ServerGrey", 20)
    box((.36, .466, z - .12), (.26, .008, .14), "ServerDark")
    box((.36, .472, z - .12), (.2, .008, .09), "Amber")
    export("TreeSpot_Cooler")


def switch_stand():
    # 2 세운 스위치 트리: a low cabinet with the core switch on top; its cable drops down the face, splits in two, and each
    # half splits again on the floor into a row of four port boxes.
    clear()
    z = -.15
    box((0, .15, z), (.7, .3, .42), "ServerWhite", .025, 3)
    box((0, .31, z), (.72, .02, .44), "ServerGrey", .006)
    box((0, .37, z - .02), (.56, .1, .34), "ServerWhite", .02, 3)
    face = z - .02 - .17
    box((-.06, .37, face - .004), (.32, .036, .008), "ServerDark")
    box((.19, .37, face - .004), (.05, .036, .008), "Amber")
    cab = z - .21 - .012  # just in front of the cabinet's face
    w = .04
    bar((0, .33, face - .012), (0, .2, cab), w, .02, "CableBlue")
    for s in (-1, 1):
        bar((0, .2, cab), (s * .25, .07, cab), w, .02, "CableBlue")
        bar((s * .25, .07, cab), (s * .25, .02, cab - .08), w, .02, "CableBlue")
        for l in (-1, 1):
            bar((s * .25, .02, cab - .08), (s * .5 + l * .25, .02, -.84), w, .02, "CableBlue")
            x = s * .5 + l * .25
            box((x, .075, -.95), (.3, .15, .22), "ServerWhite", .018, 2)
            box((x - .03, .08, -1.064), (.18, .036, .008), "ServerDark")
            box((x + .1, .08, -1.064), (.035, .036, .008), "CableTray")
    export("TreeSpot_SwitchStand")


def cart():
    # 3 작업 카트: a wheeled cart, a laptop (amber line on its screen) and a cable reel on top, a toolbox on the lower shelf.
    clear()
    z = -.45
    for x in (-.6, .6):
        for dz in (-.3, .3):
            disc((x, .045, z + dz), .09, .04, "x", "ServerDark", 16)
            box((x, .17, z + dz), (.035, .2, .035), "ServerDark", .006)
    box((0, .1, z), (1.3, .03, .7), "ServerWhite", .01)
    box((0, .26, z), (1.3, .03, .7), "ServerWhite", .01)
    for dz in (-.3, .3):
        box((.66, .34, z + dz), (.03, .16, .03), "ServerDark", .005)
    box((.66, .42, z), (.03, .03, .63), "ServerDark", .005)
    # toolbox, at the lower shelf's front so it shows between the shelves
    box((-.22, .175, z - .17), (.5, .11, .3), "RackGrey", .015, 2)
    box((-.22, .2, z - .321), (.5, .012, .006), "ServerGrey")
    # laptop
    lx, hinge = -.24, z + .1
    box((lx, .285, z - .07), (.5, .02, .34), "ServerWhite", .006)
    box((lx, .296, z - .09), (.42, .004, .2), "ServerGrey")
    tilt = math.radians(15)
    d, n = Vector((0, math.cos(tilt), math.sin(tilt))), Vector((0, math.sin(tilt), -math.cos(tilt)))
    base = Vector((lx, .295, hinge))
    top = base + d * .22
    bar(tuple(base), tuple(top), .5, .016, "ServerWhite", .004)
    bar(tuple(base + d * .018 + n * .009), tuple(top - d * .016 + n * .009), .44, .004, "ScreenBlue", 0)
    mid = base + d * .12 + n * .013
    bar(tuple(mid - Vector((.13, 0, 0))), tuple(mid + Vector((.13, 0, 0))), .028, .004, "Amber", 0)
    # cable reel
    for x in (.2, .44):
        disc((x, .395, z), .24, .025, "x", "ServerGrey", 32)
    disc((.32, .395, z), .18, .22, "x", "CableBlue", 32)
    disc((.32, .395, z), .05, .27, "x", "ServerDark", 12)
    export("TreeSpot_Cart")


def ups():
    # 4 UPS 배터리 + 케이블 드럼: two low battery cabinets with amber charge gauges, a cable drum beside them.
    clear()
    z = -.45
    for x, lit in ((-.62, 3), (-.04, 4)):
        box((x, .2, z), (.52, .4, .52), "ServerWhite", .03, 3)
        box((x, .41, z), (.54, .024, .54), "ServerGrey", .01)
        box((x, .21, z - .262), (.22, .3, .01), "ServerDark", .003)
        for k in range(4):
            box((x, .1 + k * .075, z - .27), (.15, .045, .008), "Amber" if k < lit else "RackGrey")
    for x in (.47, .77):
        disc((x, .22, z), .42, .03, "x", "ServerGrey", 40, .004)
    disc((.62, .22, z), .3, .27, "x", "CableBlue", 40)
    disc((.62, .22, z), .08, .34, "x", "ServerDark", 16)
    bar((.47, .012, z - .12), (.22, .012, z - .12), .035, .024, "CableBlue")
    export("TreeSpot_UPS")


cooler(); switch_stand(); cart(); ups()

if preview:
    # A quick look at the four models and ServerRack_Low for height (Workbench, object colours by material name).
    clear()
    colours = {"ServerWhite": "F4F7F9", "ServerGrey": "BCC7D0", "ServerDark": "2E3843", "RackGrey": "4A5662", "Void": "151C24",
               "Amber": "F0A63A", "CableTray": "B5D5EA", "CableBlue": "3F78AD", "Seam": "C9D3DB", "DiskSilver": "A9B7C2", "ScreenBlue": "1E3347"}
    rack = args[2] if len(args) > 2 else None
    files = [f"{out}/{n}.fbx" for n, _ in made] + ([rack] if rack else [])
    for i, f in enumerate(files):
        bpy.ops.import_scene.fbx(filepath=f)
        for o in bpy.context.selected_objects:
            o.location = (-(i - 2) * 2.2, 0, 0)
    for m in bpy.data.materials:
        h = colours.get(m.name.split(".")[0], "FF00FF")
        m.diffuse_color = tuple(int(h[k:k + 2], 16) / 255 for k in (0, 2, 4)) + (1,)
    s = bpy.context.scene
    s.render.engine = "BLENDER_WORKBENCH"; s.display.shading.color_type = "MATERIAL"
    s.display.shading.show_cavity = True
    s.render.resolution_x, s.render.resolution_y = 1800, 700
    s.world = bpy.data.worlds.new("w"); s.world.color = (.6, .65, .7)
    bpy.ops.object.camera_add(location=(0, 9, 7.5), rotation=(math.radians(50), 0, math.radians(180)))
    s.camera = bpy.context.active_object
    s.camera.data.lens = 35
    s.render.filepath = preview
    bpy.ops.render.render(write_still=True)

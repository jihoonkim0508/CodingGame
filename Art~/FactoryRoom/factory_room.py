# Stage 3's factory models (자동화 생산 공장, the stage select's island 3), one FBX each, in cell units (1 = one map cell).
# Written in the prop's Unity local space: x right, y up, z away from the camera (the front faces -z); to_b() turns that into
# Blender's (x, y, z) -> (-x, -z, y), which the FBX export turns back (as Art~/ServerRoom/server_room.py). Soft, rounded
# shapes (wide bevels, smooth cylinders), white and steel with one warm accent (amber), the island's palette. Material names
# are the factory materials StageThreeMap makes in Resources/Models/Stage03_Factory/Materials.
# The floor and the conveyor road follow the workshop's grid (workshop_layout.json, StageThreeMap.Survey): the map keeps the
# cells and the road the 3-x lessons and balance are set on. Run headless:
#   blender -b --factory-startup -P "Art~/FactoryRoom/factory_room.py" -- <output folder>
import json, math, os, sys, bpy, bmesh
from mathutils import Matrix, Vector

args = sys.argv[sys.argv.index("--") + 1:]
out = args[0]
here = os.path.dirname(os.path.abspath(__file__))
made = []


def clear():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def to_b(p):
    return Vector((-p[0], -p[2], p[1]))


def act():
    return bpy.context.active_object


def finish(o, material, bevel=0.0, segments=3, angle=40):
    segments = min(segments, 3)  # the battle camera is far: three bevel steps already read round
    o.data.materials.append(bpy.data.materials.get(material) or bpy.data.materials.new(material))
    if bevel > 0:
        mod = o.modifiers.new("bevel", "BEVEL")
        mod.width = bevel; mod.segments = segments; mod.limit_method = "ANGLE"; mod.angle_limit = math.radians(angle)
        mod.harden_normals = False
    return o


def box(c, s, material, bevel=0.0, segments=3, yaw=0.0, roll=0.0, pitch=0.0, fine=False):
    # c centre, s size; yaw about up, roll about the depth axis (tilts in the picture plane), pitch about x (radians).
    if max(s) < .3 and not fine: segments = min(segments, 2)  # small parts: fewer bevel steps
    if min(s) < .03 and not fine: segments = 1
    bpy.ops.mesh.primitive_cube_add(size=1, location=to_b(c))
    o = act()
    o.scale = (s[0], s[2], s[1])
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
    o.rotation_mode = "XYZ"
    o.rotation_euler = (pitch, roll, -yaw)
    return finish(o, material, bevel, segments)


def cyl(c, d, h, material, verts=32, bevel=0.0, segments=2, axis="y", d2=None):
    # A cylinder (or a cone with d2) centred at c, along the draft axis x, y (up) or z (towards the back).
    verts = max(12, round(verts * .75 / 2) * 2)
    if d2 is None:
        bpy.ops.mesh.primitive_cylinder_add(vertices=verts, radius=d / 2, depth=h, location=to_b(c))
    else:
        bpy.ops.mesh.primitive_cone_add(vertices=verts, radius1=d / 2, radius2=d2 / 2, depth=h, location=to_b(c))
    o = act()
    o.rotation_euler = {"y": (0, 0, 0), "x": (0, math.pi / 2, 0), "z": (math.pi / 2, 0, 0)}[axis]
    return finish(o, material, bevel, segments)


def ball(c, d, material, seg=24, squash=1.0):
    bpy.ops.mesh.primitive_uv_sphere_add(segments=seg, ring_count=seg // 2, radius=d / 2, location=to_b(c))
    o = act(); o.scale = (1, 1, squash)
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
    return finish(o, material)


def ring(c, d, thick, material, axis="y", seg=40, sides=10, part=1.0):
    seg = max(12, round(seg * .75)); sides = min(sides, 6)
    bpy.ops.mesh.primitive_torus_add(major_radius=d / 2, minor_radius=thick / 2, major_segments=seg, minor_segments=sides,
                                     location=to_b(c))
    o = act()
    if part < 1:
        bm = bmesh.new(); bm.from_mesh(o.data)
        bmesh.ops.delete(bm, geom=[v for v in bm.verts if math.atan2(v.co.y, v.co.x) % (2 * math.pi) > part * 2 * math.pi + .01], context="VERTS")
        bm.to_mesh(o.data); bm.free()
    o.rotation_euler = {"y": (0, 0, 0), "x": (0, math.pi / 2, 0), "z": (math.pi / 2, 0, 0)}[axis]
    return finish(o, material)


def bar(a, b, w, d, material, bevel=0.0, segments=4):
    # A rounded bar from a to b (draft points) w across, d deep (along the draft z when the bar lies in the x-y plane).
    a, b = to_b(a), to_b(b)
    v = b - a
    bpy.ops.mesh.primitive_cube_add(size=1, location=(a + b) / 2)
    o = act(); o.scale = (w, d, v.length)
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
    o.rotation_mode = "QUATERNION"
    o.rotation_quaternion = Vector((0, 0, 1)).rotation_difference(v.normalized())
    return finish(o, material, bevel, segments)


def rod(a, b, d, material, verts=20, bevel=0.0):
    a, b = to_b(a), to_b(b)
    v = b - a
    bpy.ops.mesh.primitive_cylinder_add(vertices=verts, radius=d / 2, depth=v.length, location=(a + b) / 2)
    o = act(); o.rotation_mode = "QUATERNION"
    o.rotation_quaternion = Vector((0, 0, 1)).rotation_difference(v.normalized())
    return finish(o, material, bevel, 2)


def text(body, c, size, material, depth=.008):
    # Raised letters on a face looking at the camera (draft -z).
    bpy.ops.object.text_add(location=to_b(c))
    o = act(); o.data.body = body; o.data.size = size; o.data.extrude = depth
    o.data.align_x = "CENTER"; o.data.align_y = "CENTER"; o.data.resolution_u = 4
    o.rotation_euler = (math.pi / 2, 0, math.pi)
    bpy.ops.object.convert(target="MESH")
    return finish(act(), material)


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
    o = act(); o.name = name
    bpy.ops.object.shade_auto_smooth(angle=math.radians(40))
    bpy.ops.export_scene.fbx(filepath=f"{out}/{name}.fbx", use_selection=True, apply_scale_options="FBX_SCALE_ALL",
                             axis_forward="-Z", axis_up="Y", bake_space_transform=True, mesh_smooth_type="FACE",
                             add_leaf_bones=False, bake_anim=False)
    tris = sum(len(p.vertices) - 2 for p in o.data.polygons)
    made.append((name, tris))
    print(f"[factory_room] {name}: {tris} tris, {len(o.data.materials)} materials")


# ---------------------------------------------------------------- props

def robot_arm():
    # The island's amber arm: a round base, a turret, lower and upper arm in rounded covers, ink joints with steel caps, a
    # two-finger gripper reaching down; posed side-on so the camera reads its bend.
    clear()
    cyl((0, .04, 0), .86, .08, "FactorySteel", 32, .03)
    cyl((0, .17, 0), .6, .2, "FactoryAmber", 32, .06, 3)
    cyl((0, .29, 0), .66, .05, "FactoryInk", 32, .02)
    box((0, .45, 0), (.44, .28, .48), "FactoryAmber", .12, 4)
    for x in (-.24, .24):
        cyl((x, .1, -.31), .07, .02, "FactoryInk", 16, .008)  # bolts on the base
    shoulder, elbow, wrist = (0, .62, 0), (-.3, 1.28, 0), (.42, 1.18, 0)
    cyl(shoulder, .3, .5, "FactoryInk", 28, .05, 3, "z")
    for z in (-.255, .255): cyl((shoulder[0], shoulder[1], z), .18, .02, "FactorySteel", 32, .008, 2, "z")
    bar(shoulder, elbow, .22, .3, "FactoryAmber", .09, 4)
    cyl(elbow, .26, .38, "FactoryInk", 28, .05, 3, "z")
    for z in (-.195, .195): cyl((elbow[0], elbow[1], z), .15, .02, "FactorySteel", 32, .008, 2, "z")
    bar(elbow, wrist, .17, .22, "FactoryAmber", .07, 4)
    cyl(wrist, .19, .26, "FactoryInk", 32, .04, 3, "z")
    cyl((wrist[0], wrist[1] - .15, 0), .1, .18, "FactorySteel", 24, .02)
    box((wrist[0], wrist[1] - .27, 0), (.3, .07, .16), "FactoryInk", .03, 3)
    for x in (-.1, .1):
        box((wrist[0] + x, wrist[1] - .4, 0), (.05, .2, .09), "FactorySteel", .02, 3, roll=x * 1.2)
    export("FactoryRobotArm")


def press():
    # The FOR machine (the island's): a white cabinet on an ink kick plate, an amber header, two steel pistons, the FOR screen,
    # buttons on a side column, side vents and an output chute with two parts boxes coming out.
    clear()
    box((0, .05, 0), (1.44, .1, .74), "FactoryInk", .03, 2)
    box((0, .52, 0), (1.5, .86, .8), "FactoryWhite", .07, 4)
    box((0, 1.04, 0), (1.62, .2, .88), "FactoryAmber", .07, 4)
    for x in (-.4, .4):
        cyl((x, 1.16, 0), .34, .05, "FactoryInk", 28, .015)
        cyl((x, 1.36, 0), .2, .36, "FactorySteel", 28, .03)
        cyl((x, 1.56, 0), .3, .09, "FactoryAmber", 28, .03, 3)
        cyl((x, 1.62, 0), .12, .04, "FactoryInk", 24, .01)
    box((0, .66, -.405), (.86, .4, .03), "FactoryInk", .03, 3)
    box((0, .66, -.42), (.76, .3, .01), "FactoryScreen", .004, 1)
    text("FOR", (0, .655, -.428), .2, "FactoryAmber", .006)
    box((.6, .62, -.41), (.2, .5, .03), "FactorySteel", .03, 3)
    for i, m in enumerate(("FactoryAmber", "FactoryWhite", "FactoryInk")):
        cyl((.6, .78 - i * .13, -.43), .09, .03, m, 24, .01, 2, "z")
    for side in (-1, 1):
        for i in range(4):
            box((side * .755, .42 + i * .1, .05), (.012, .045, .5), "FactoryInk", .012, 2)
    box((0, .3, -.43), (.86, .24, .1), "FactoryInk", .03, 3)           # the chute's mouth
    box((0, .25, -.62), (.9, .05, .36), "FactorySteel", .02, 2)         # the tray
    for x in (-.44, .44): box((x, .29, -.62), (.03, .06, .36), "FactoryAmber", .012, 2)
    for x, yaw in ((-.18, .2), (.2, -.12)):
        box((x, .37, -.64), (.2, .18, .2), "FactoryCardboard", .02, 2, yaw)
        box((x, .461, -.64), (.204, .006, .05), "FactoryTape", 0, 1, yaw)
    export("FactoryPress")


def crates():
    # A stack of cardboard boxes, taped, one turned on top.
    clear()
    def crate(c, s, yaw=0.0):
        box(c, s, "FactoryCardboard", .03, 3, yaw)
        box((c[0], c[1] + s[1] / 2 + .002, c[2]), (s[0] * .2, .006, s[2] * 1.002), "FactoryTape", 0, 1, yaw)
    crate((0, .23, 0), (.52, .46, .48))
    crate((.02, .62, .02), (.42, .32, .4), .3)
    crate((.47, .17, -.06), (.36, .34, .34), -.2)
    export("FactoryCrates")


def pallet():
    # A wooden pallet with four taped boxes and one on top.
    clear()
    for z in (-.34, 0, .34): box((0, .05, z), (1.0, .1, .12), "FactoryWood", .02, 2)
    for i in range(5): box((-.4 + i * .2, .125, 0), (.16, .04, .84), "FactoryWood", .012, 2)
    for x in (-.24, .24):
        for z in (-.2, .2):
            box((x, .35, z), (.44, .4, .36), "FactoryCardboard", .03, 3)
            box((x, .552, z), (.09, .006, .362), "FactoryTape", 0, 1)
    box((-.05, .72, 0), (.4, .3, .36), "FactoryCardboard", .03, 3, .15)
    box((-.05, .872, 0), (.08, .006, .362), "FactoryTape", 0, 1, .15)
    export("FactoryPallet")


def barrels():
    # Three oil drums with rolled rims and ribs: amber, white, amber; a lid bung each.
    clear()
    for (x, z, m) in ((-.2, .02, "FactoryAmber"), (.2, -.08, "FactoryWhite"), (0, .3, "FactoryAmber")):
        cyl((x, .25, z), .36, .5, m, 28, .03, 2)
        for y in (.17, .34): ring((x, y, z), .365, .022, "FactorySteel" if m != "FactoryWhite" else "FactoryAmber", "y", 28, 6)
        ring((x, .495, z), .33, .03, "FactorySteel", "y", 28, 6)
        cyl((x + .08, .51, z - .04), .06, .025, "FactoryInk", 16, .006)
    export("FactoryBarrels")


def wrench(c, length, roll, material="FactorySteel"):
    # flat, in the picture plane at depth c[2]: a shaft and an open ring at each end
    a = (c[0] - math.sin(roll) * length / 2, c[1] + math.cos(roll) * length / 2, c[2])
    b = (c[0] + math.sin(roll) * length / 2, c[1] - math.cos(roll) * length / 2, c[2])
    bar(a, b, .04, .015, material, .006, 2)
    ring(a, .085, .028, material, "z", 24, 6, .8)
    ring(b, .065, .024, material, "z", 24, 6)


def tool_board():
    # A pegboard on two legs facing the camera, its tools hung on it: wrenches, a hammer, screwdrivers, pliers, a tape
    # measure; a shelf of three bins at the bottom.
    clear()
    for x in (-.66, .66):
        box((x, .55, .02), (.07, 1.1, .07), "FactoryInk", .025, 3)
        box((x, .02, .02), (.12, .04, .34), "FactoryInk", .015, 2)
    box((0, .7, 0), (1.3, .8, .05), "FactoryWhite", .02, 3)
    for i in range(5):
        for j in range(4):
            cyl((-.54 + i * .27, .44 + j * .17, -.027), .018, .006, "FactorySteel", 8, 0, 1, "z")
    z = -.04
    wrench((-.48, .82, z), .36, .15); wrench((-.36, .8, z), .3, .1); wrench((-.25, .82, z), .24, .05)
    # hammer
    rod((-.06, .58, z), (-.06, .96, z), .045, "FactoryAmber", 16, .01)
    box((-.06, .98, z), (.2, .07, .06), "FactorySteel", .02, 3)
    # screwdrivers
    for x, m in ((.12, "FactoryAmber"), (.2, "FactoryInk")):
        cyl((x, .92, z), .06, .14, m, 16, .02)
        rod((x, .85, z), (x, .62, z), .015, "FactorySteel", 10)
    # pliers
    for s in (-1, 1):
        bar((.38, .96, z), (.38 + s * .07, .66, z - .005 * s), .035, .02, "FactoryAmber", .012, 2)
    box((.38, 1.0, z), (.06, .08, .03), "FactorySteel", .012, 2)
    # tape measure
    cyl((.53, .9, z), .14, .05, "FactoryAmber", 32, .015, 2, "z")
    cyl((.53, .9, z - .03), .07, .01, "FactoryInk", 24, 0, 1, "z")
    # shelf and bins
    box((0, .36, -.08), (1.24, .03, .18), "FactoryInk", .01, 2)
    for i, m in enumerate(("FactoryAmber", "FactoryWhite", "FactoryAmber")):
        box((-.4 + i * .4, .44, -.09), (.3, .13, .15), m, .03, 3)
        box((-.4 + i * .4, .46, -.168), (.12, .04, .01), "FactoryInk", .004, 1)
    export("FactoryToolBoard")


def toolbox():
    # An amber toolbox with an ink lid seam, a steel handle and latches; a wrench and a screwdriver beside it.
    clear()
    box((0, .14, 0), (.56, .26, .28), "FactoryAmber", .05, 4)
    box((0, .2, 0), (.565, .02, .285), "FactoryInk", .008, 2)
    for x in (-.17, .17):
        rod((x, .27, 0), (x, .35, 0), .035, "FactoryInk", 12)
        box((x, .1, -.142), (.07, .06, .02), "FactorySteel", .008, 2)
    rod((-.19, .36, 0), (.19, .36, 0), .045, "FactoryInk", 16, .01)
    # lying on the floor in front: a wrench and a screwdriver
    bar((-.2, .012, -.26), (.12, .012, -.3), .04, .015, "FactorySteel", .006, 2)
    ring((-.24, .014, -.255), .085, .028, "FactorySteel", "y", 24, 6, .8)
    ring((.16, .014, -.305), .065, .024, "FactorySteel", "y", 24, 6)
    rod((.2, .03, -.2), (.32, .03, -.17), .05, "FactoryAmber", 16, .01)
    rod((.32, .03, -.17), (.46, .03, -.13), .015, "FactorySteel", 10)
    export("FactoryToolbox")


def console():
    # A white control desk: a slanted ink panel with round buttons, a big amber button, a lever and a small screen.
    clear()
    box((0, .03, 0), (.84, .06, .56), "FactoryInk", .02, 2)
    box((0, .36, .05), (.8, .62, .46), "FactoryWhite", .07, 4)
    box((0, .7, -.05), (.82, .08, .6), "FactoryWhite", .04, 3, pitch=math.radians(28))
    box((0, .735, -.07), (.7, .02, .48), "FactoryInk", .015, 2, pitch=math.radians(28))
    t = math.radians(28)
    def on_panel(x, u, h=0.0):  # u along the panel's slope from its centre, h above it
        return (x, .735 + math.sin(t) * u + math.cos(t) * h, -.07 + math.cos(t) * u - math.sin(t) * h)
    for i, m in enumerate(("FactoryWhite", "FactoryAmber", "FactoryWhite", "FactorySteel")):
        c = on_panel(-.26 + i * .1, -.1, .02)
        bpy.ops.mesh.primitive_cylinder_add(vertices=20, radius=.035, depth=.03, location=to_b(c))
        o = act(); o.rotation_euler = (t, 0, 0); finish(o, m, .008, 2)
    c = on_panel(.18, -.05, .03)
    bpy.ops.mesh.primitive_cylinder_add(vertices=32, radius=.075, depth=.04, location=to_b(c))
    o = act(); o.rotation_euler = (t, 0, 0); finish(o, "FactoryAmber", .015, 3)
    box(on_panel(-.12, .12, .012), (.36, .01, .16), "FactoryScreen", .004, 1, pitch=t)
    rod(on_panel(.27, .12, .0), on_panel(.27, .05, .2), .025, "FactorySteel", 12)
    ball(on_panel(.27, .05, .22), .07, "FactoryAmber", 20)
    export("FactoryConsole")


def cone():
    # A safety cone: amber with a white band, on a rounded square foot.
    clear()
    box((0, .02, 0), (.3, .04, .3), "FactoryInk", .04, 3)
    cyl((0, .2, 0), .22, .32, "FactoryAmber", 32, .0, 2, "y", .05)
    cyl((0, .22, 0), .17, .06, "FactoryWhite", 32, .0, 1, "y", .145)
    ball((0, .36, 0), .055, "FactoryAmber", 16)
    export("FactoryCone")


def gear(c, d, teeth, thick, material, axis="z"):
    cyl(c, d * .82, thick, material, 28, .012, 2, axis)
    cyl(c, d * .3, thick * 1.3, "FactoryInk", 24, .01, 2, axis)
    for k in range(teeth):
        a = k * 2 * math.pi / teeth
        if axis == "z":
            p = (c[0] + math.cos(a) * d * .43, c[1] + math.sin(a) * d * .43, c[2])
            box(p, (d * .12, d * .13, thick), material, .006, 1, roll=math.pi / 2 - a)
        else:
            p = (c[0] + math.cos(a) * d * .43, c[1], c[2] + math.sin(a) * d * .43)
            box(p, (d * .12, thick, d * .13), material, .006, 1, yaw=a)


def gear_shelf():
    # A low steel shelf of parts: gears standing on the top, bins below.
    clear()
    for x in (-.45, .45):
        for z in (-.15, .15): box((x, .4, z), (.05, .8, .05), "FactoryInk", .015, 2)
    for y in (.12, .42, .78):
        box((0, y, 0), (.98, .04, .38), "FactorySteel", .015, 2)
    gear((-.2, 1.0, 0), .4, 12, .06, "FactoryAmber")
    gear((.18, .94, .02), .28, 10, .05, "FactorySteel")
    gear((.36, .88, -.04), .16, 8, .04, "FactoryAmber")
    for i, m in enumerate(("FactoryAmber", "FactoryWhite")):
        box((-.22 + i * .44, .54, 0), (.38, .2, .3), m, .03, 3)
        for k in range(3): cyl((-.3 + i * .44 + k * .08, .66, -.02), .07, .03, "FactorySteel", 16, .008)
    for i in range(3): box((-.3 + i * .3, .22, 0), (.26, .16, .3), "FactoryCardboard", .025, 3)
    export("FactoryGearShelf")


# ---------------------------------------------------------------- the map itself, on the workshop's grid
# Map frame: x = cell x, z = cell z (away from the camera), y up, one cell to a unit; cell (0, 0)'s centre at the floor's top.

layout = json.load(open(os.path.join(here, "workshop_layout.json"), encoding="utf-8"))
FLOOR = {tuple(c) for c in layout["floor"]} | {tuple(c) for c in layout["road"]}
DEPTH = (layout["floorTop"] - layout["floorBottom"]) / layout["unit"]


def outline():
    # The floor cells' outer edge as one loop of corners (counter-clockwise seen from above), collinear points dropped.
    edges = {}
    for (x, z) in FLOOR:
        for a, b, n in (((x - .5, z - .5), (x + .5, z - .5), (x, z - 1)), ((x + .5, z - .5), (x + .5, z + .5), (x + 1, z)),
                        ((x + .5, z + .5), (x - .5, z + .5), (x, z + 1)), ((x - .5, z + .5), (x - .5, z - .5), (x - 1, z))):
            if n not in FLOOR: edges[a] = b
    start = min(edges); loop = [start]
    while True:
        nxt = edges.pop(loop[-1])
        if nxt == start: break
        loop.append(nxt)
    assert not edges, "the floor has holes or islands"
    pts = []
    for i, p in enumerate(loop):
        a, b = loop[i - 1], loop[(i + 1) % len(loop)]
        if (p[0] - a[0]) * (b[1] - p[1]) - (p[1] - a[1]) * (b[0] - p[0]) != 0: pts.append(p)
    return pts


def rounded(pts, r, seg):
    # Each corner replaced by a quarter arc of radius r (convex and concave alike).
    out_pts = []
    n = len(pts)
    for i, p in enumerate(pts):
        a, b = pts[i - 1], pts[(i + 1) % n]
        din = Vector((p[0] - a[0], p[1] - a[1])).normalized(); dout = Vector((b[0] - p[0], b[1] - p[1])).normalized()
        c = Vector(p) - din * r + dout * r
        for k in range(seg + 1):
            t = k / seg * math.pi / 2
            out_pts.append(c + r * (-math.cos(t) * dout + math.sin(t) * din))
    return out_pts


def slab(poly, top, bottom, material_top, material_side, bevel, name_obj="slab"):
    # A flat solid over the polygon (map x, z) from bottom to top, its top edge rounded.
    bm = bmesh.new()
    upper = [bm.verts.new(to_b((p.x, top, p.y))) for p in poly]
    lower = [bm.verts.new(to_b((p.x, bottom, p.y))) for p in poly]
    f = bm.faces.new(upper); f.material_index = 0
    for i in range(len(poly)):
        j = (i + 1) % len(poly)
        s = bm.faces.new((upper[j], upper[i], lower[i], lower[j])); s.material_index = 1
    bm.normal_update()
    if f.normal.z < 0: bmesh.ops.reverse_faces(bm, faces=list(bm.faces))
    top_edges = [e for e in f.edges]
    if bevel > 0:
        bmesh.ops.bevel(bm, geom=top_edges, offset=bevel, segments=3, profile=.5, affect="EDGES", clamp_overlap=True)
    mesh = bpy.data.meshes.new(name_obj); bm.to_mesh(mesh); bm.free()
    o = bpy.data.objects.new(name_obj, mesh); bpy.context.scene.collection.objects.link(o)
    for m in (material_top, material_side):
        o.data.materials.append(bpy.data.materials.get(m) or bpy.data.materials.new(m))
    return o


def floor():
    # The factory floor: one slab over the workshop's cells with rounded corners and a rounded top edge (not the painter's
    # stepped square tiles), its sides the desk's wood (stages 1 and 2 stood on the desk); a thin rounded plate on each
    # cell off the road, a shade lighter, so the floor reads as laid steel plates.
    clear()
    slab(rounded(outline(), .48, 6), 0, -DEPTH, "FactoryFloor", "FactoryFloorSide", .06)
    road = {tuple(c) for c in layout["road"]}
    plate = rounded([(-.45, -.45), (.45, -.45), (.45, .45), (-.45, .45)], .12, 3)
    for (x, z) in sorted(FLOOR - road):
        o = slab([Vector((x + p.x, z + p.y)) for p in plate], .012, -.004, "FactoryPlate", "FactoryPlate", 0, "plate")
    export("FactoryFloor")


def centreline(step=.1, r=.8):
    # The route from the gate's cell to the core's through the cell centres, each turn a quarter arc of radius r, sampled
    # every `step` on the arcs; returns (points, tangents, lengths along it).
    route = layout["routes"][0]
    cells = [tuple(route["start"])] + [tuple(c) for c in route["path"]]
    if cells[-1] != tuple(layout["base"]): cells.append(tuple(layout["base"]))
    corners = [Vector(cells[0])]
    for i in range(1, len(cells) - 1):
        a, p, b = Vector(cells[i - 1]), Vector(cells[i]), Vector(cells[i + 1])
        if abs((p - a).normalized().dot((b - p).normalized()) - 1) > 1e-6: corners.append(p)
    first, last = Vector(cells[0]), Vector(cells[-1])
    corners[0] = first - (Vector(cells[1]) - first).normalized() * .45          # into the gate
    corners.append(last + (last - Vector(cells[-2])).normalized() * .2)           # into the core
    pts = [corners[0]]
    for i in range(1, len(corners) - 1):
        a, p, b = corners[i - 1], corners[i], corners[i + 1]
        din, dout = (p - a).normalized(), (b - p).normalized()
        c = p - din * r + dout * r
        n = max(2, int(r * math.pi / 2 / step))
        for k in range(n + 1):
            t = k / n * math.pi / 2
            pts.append(c + r * (-math.cos(t) * dout + math.sin(t) * din))
    pts.append(corners[-1])
    tangents = []
    for i in range(len(pts)):
        a, b = pts[max(0, i - 1)], pts[min(len(pts) - 1, i + 1)]
        tangents.append((b - a).normalized())
    lengths = [0.0]
    for i in range(1, len(pts)): lengths.append(lengths[-1] + (pts[i] - pts[i - 1]).length)
    return pts, tangents, lengths


def sweep(pts, tangents, profile, material, closed=False, cap=True):
    # A profile [(u across, to the left of travel; v up)] swept along the centreline.
    bm = bmesh.new(); rings = []
    for p, t in zip(pts, tangents):
        left = Vector((-t.y, t.x))
        rings.append([bm.verts.new(to_b((p.x + left.x * u, v, p.y + left.y * u))) for (u, v) in profile])
    n = len(profile)
    for r0, r1 in zip(rings, rings[1:]):
        for k in range(n if closed else n - 1):
            q = (k + 1) % n
            bm.faces.new((r0[k], r0[q], r1[q], r1[k]))
    if cap:
        bm.faces.new(list(reversed(rings[0]))); bm.faces.new(rings[-1])
    bm.normal_update()
    # outward: the face over the profile's highest point looks up
    k = max(range(n - 1), key=lambda k: profile[k][1] + profile[k + 1][1])
    bm.faces.ensure_lookup_table(); probe = bm.faces[k]
    if probe.normal.z < 0: bmesh.ops.reverse_faces(bm, faces=list(bm.faces))
    mesh = bpy.data.meshes.new(material); bm.to_mesh(mesh); bm.free()
    o = bpy.data.objects.new(material, mesh); bpy.context.scene.collection.objects.link(o)
    o.data.materials.append(bpy.data.materials.get(material) or bpy.data.materials.new(material))
    return o


def at_length(pts, lengths, s):
    i = max(1, min(len(pts) - 1, next((k for k, l in enumerate(lengths) if l >= s), len(pts) - 1)))
    a, b = pts[i - 1], pts[i]
    f = (s - lengths[i - 1]) / max(1e-6, lengths[i] - lengths[i - 1])
    return a.lerp(b, f), (b - a).normalized()


def belt():
    # The road as a production line: a dark belt between two amber side rails with a rounded top, thin slats across the
    # belt, steel roller caps along the rails' outer sides and an end roller at each end. Low, so the enemies on it read.
    clear()
    pts, tangents, lengths = centreline()
    half, rail = .62, .14
    sweep(pts, tangents, [(-half, .0), (-half, .045), (half, .045), (half, .0)], "FactoryBelt")
    for side in (-1, 1):
        prof = [(side * (half - .005), 0), (side * (half - .005), .07)]
        for k in range(1, 6):
            t = k / 6 * math.pi
            prof.append((side * (half + rail / 2 - math.cos(t) * rail / 2), .07 + math.sin(t) * .035))
        prof += [(side * (half + rail), .07), (side * (half + rail), 0)]
        if side < 0: prof = list(reversed(prof))
        sweep(pts, tangents, prof, "FactoryLine")
    total = lengths[-1]
    s = .3
    while s < total - .2:
        p, t = at_length(pts, lengths, s)
        yaw = math.atan2(t.x, t.y)
        box((p.x, .052, p.y), (half * 2 - .04, .016, .055), "FactoryBeltSlat", .007, 2, yaw, fine=True)
        s += .24
    s = .25
    while s < total - .1:
        p, t = at_length(pts, lengths, s)
        left = Vector((-t.y, t.x))
        for side in (-1, 1):
            q = p + left * side * (half + rail + .006)
            bpy.ops.mesh.primitive_cylinder_add(vertices=12, radius=.03, depth=.016, location=to_b((q.x, .04, q.y)))
            o = act(); o.rotation_mode = "QUATERNION"
            o.rotation_quaternion = Vector((0, 0, 1)).rotation_difference(to_b((left.x, 0, left.y)))
            finish(o, "FactorySteel")
        s += .5
    for i, d in ((0, 1), (len(pts) - 1, -1)):
        p, t = pts[i], tangents[i]
        left = Vector((-t.y, t.x))
        rod((p.x - left.x * half, .03, p.y - left.y * half), (p.x + left.x * half, .03, p.y + left.y * half), .07, "FactorySteel", 20)
    export("FactoryBelt")


def gate():
    # The error gate as the line's intake: two rounded ink posts, an amber header with ink hazard stripes front and back,
    # a rolled-up steel shutter with its last slats showing, an amber warning lamp (no glow) and a side control box. Built
    # facing -z; StageThreeMap turns its +z down the road.
    clear()
    w, h = 1.9, 1.45
    for x in (-w / 2 - .14, w / 2 + .14):
        box((x, h / 2, 0), (.28, h, .5), "FactoryInk", .1, 4)
        box((x, .05, 0), (.4, .1, .62), "FactorySteel", .04, 3)
    box((0, h + .19, 0), (w + .66, .38, .56), "FactoryAmber", .08, 3)
    for face in (-1, 1):
        for i in range(7):
            x = -w / 2 + .1 + i * (w - .2) / 6
            box((x, h + .19, face * .281), (.09, .17, .012), "FactoryInk", .004, 1, roll=math.radians(-30 * face))
    cyl((0, h - .1, 0), .26, w + .02, "FactorySteel", 28, .03, 2, "x")
    for i in range(3):
        box((0, h - .27 - i * .075, .02), (w - .02, .06, .05), "FactorySteel", .02, 2)
    box((0, h - .48, .02), (w - .02, .05, .07), "FactoryInk", .02, 2)
    cyl((0, h + .41, 0), .22, .06, "FactoryInk", 28, .015)
    ball((0, h + .46, 0), .18, "FactoryAmber", 24, .8)
    box((w / 2 + .45, .55, -.05), (.26, .36, .2), "FactoryWhite", .05, 3)
    cyl((w / 2 + .45, .6, -.16), .08, .03, "FactoryAmber", 20, .008, 2, "z")
    cyl((w / 2 + .45, .48, -.16), .05, .03, "FactoryInk", 16, .006, 2, "z")
    export("FactoryGate")


if __name__ == "__main__":
    os.makedirs(out, exist_ok=True)
    robot_arm(); press(); crates(); pallet(); barrels(); tool_board(); toolbox(); console(); cone(); gear_shelf()
    floor(); belt(); gate()
    print("[factory_room] total", sum(t for _, t in made))

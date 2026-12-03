# Stage 4's server room models (서버실 시안, StageFourMapDrafts.ServerRoom), one FBX each, in cell units (1 = one map cell).
# Written in the draft's own frame, the prop's Unity local space: x right, y up, z away from the camera (the front faces -z);
# to_b() turns that into Blender's (x, y, z) -> (-x, -z, y), which the FBX export turns back. Material names are the server
# materials StageFourMap makes in Resources/Models/Stage04_Server/Materials. Run headless:
#   blender -b --factory-startup -P "Art~/ServerRoom/server_room.py" -- <output folder> [preview.png]
import math, sys, bpy
from mathutils import Matrix, Vector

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


def box(c, s, material, bevel=0.0, segments=2, yaw=0.0):
    # c centre, s size, in the draft frame; yaw turns it about the up axis (radians, draft frame).
    bpy.ops.mesh.primitive_cube_add(size=1, location=to_b(c), rotation=(0, 0, -yaw))
    o = bpy.context.active_object
    o.scale = (s[0], s[2], s[1])
    bpy.ops.object.transform_apply(scale=True)
    return finish(o, material, bevel, segments)


def cyl(c, diameter, height, material, verts=40, bevel=0.0):
    # Upright (along the draft's y).
    bpy.ops.mesh.primitive_cylinder_add(vertices=verts, radius=diameter / 2, depth=height, location=to_b(c))
    return finish(bpy.context.active_object, material, bevel, 2)


def link(a, b, y, width, height, material):
    # A low cable from a to b (draft x, z).
    dx, dz = b[0] - a[0], b[1] - a[1]
    length = math.hypot(dx, dz)
    box(((a[0] + b[0]) / 2, y, (a[1] + b[1]) / 2), (width, height, length), material, 0.006, 2, math.atan2(dx, dz))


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
    bpy.ops.object.shade_auto_smooth(angle=math.radians(35))
    bpy.ops.export_scene.fbx(filepath=f"{out}/{name}.fbx", use_selection=True, apply_scale_options="FBX_SCALE_ALL",
                             axis_forward="-Z", axis_up="Y", bake_space_transform=True, mesh_smooth_type="FACE",
                             add_leaf_bones=False, bake_anim=False)
    tris = sum(len(p.vertices) - 2 for p in o.data.polygons)
    made.append((name, tris))
    print(f"[server_room] {name}: {tris} tris, {len(o.data.materials)} materials")


def rack(h, name):
    # White body, a dark grille inset in a grey frame with thin light slats, three status lights top right, a grey cap.
    clear()
    box((0, h / 2, 0), (.78, h, .7), "ServerWhite", .03, 3)
    box((0, h + .015, 0), (.8, .03, .72), "ServerGrey", .012, 2)
    box((0, h * .47, -.352), (.64, h * .8, .012), "ServerGrey", .004)
    box((0, h * .47, -.358), (.6, h * .78, .012), "ServerDark", .003)
    y = h * .16
    while y < h * .76:
        box((0, y, -.366), (.5, .018, .01), "ServerGrey", .003)
        y += .1
    for i in range(3):
        box((.2 - i * .08, h * .8, -.366), (.065, .045, .01), "Amber" if i == 0 else "CableTray", .003)
    for x in (-.33, .33):  # feet
        for z in (-.29, .29):
            box((x, .012, z), (.07, .024, .07), "ServerDark", .006)
    export(name)


def packet_tray():
    # One cell of the packet queue: a low grey tray, two white packets with a label each.
    clear()
    box((0, .04, 0), (1.0, .08, .5), "ServerGrey", .015, 2)
    box((0, .081, 0), (.94, .004, .44), "ServerWhite", .0)  # the tray's inner floor
    for x, label in ((-.25, "Amber"), (.25, "CableBlue")):
        box((x, .2, 0), (.32, .24, .32), "ServerWhite", .025, 3)
        box((x, .2, 0), (.322, .03, .322), "ServerGrey", .006)  # the seam round the lid
        box((x, .25, -.162), (.2, .06, .01), label, .003)
    export("ServerPacketTray")


def firewall():
    # A low wall of grey bricks with thin dark joints between two dark posts, an amber bar on top.
    clear()
    box((0, .25, 0), (.96, .5, .2), "ServerGrey", .015, 2)
    for x in (-.46, .46):
        box((x, .28, 0), (.08, .56, .24), "ServerDark", .015, 2)
    box((0, .52, -.06), (.84, .04, .1), "Amber", .008)
    for row in range(3):
        y = .14 + row * .14
        box((0, y, -.103), (.84, .014, .01), "ServerDark", .0)
        x = -.21 if row % 2 == 0 else -.35
        while x < .4:
            box((x, y - .07, -.103), (.014, .14, .01), "ServerDark", .0)
            x += .28
    export("ServerFirewall")


def monitor():
    # The monitoring screen: a small white console, a grey post, a dark screen with four columns of cards.
    clear()
    box((0, .14, .1), (.8, .28, .4), "ServerWhite", .03, 3)
    box((0, .4, .18), (.06, .28, .06), "ServerGrey", .01)
    box((0, .72, .18), (.92, .52, .05), "ServerDark", .015, 2)
    box((0, .72, .152), (.84, .44, .008), "ScreenBlue", .0)
    for col in range(4):
        x = -.3 + col * .2
        box((x, .88, .145), (.16, .04, .006), "Amber" if col % 2 == 0 else "CableTray", .0)
        for row in range(3 - col % 2):
            box((x, .79 - row * .1, .145), (.15, .07, .006), "ServerGrey", .0)
    export("ServerMonitor")


def disks():
    # The disk stack: a grey base, six platters on a dark spindle, the top hub amber.
    clear()
    cyl((0, .03, 0), .82, .06, "ServerGrey", 48, .01)
    for i in range(6):
        cyl((0, .1 + i * .085, 0), .68, .06, "ServerWhite" if i % 2 == 0 else "DiskSilver", 48, .01)
    cyl((0, .36, 0), .06, .6, "ServerDark", 16)
    cyl((0, .555, 0), .2, .024, "Amber", 32, .004)
    export("ServerDiskStack")


def cooler():
    # The cooling unit (항온항습기) in the switch tree's old spot, centred in the notch (x .45, z -.8 from that cell, the 시안's
    # spot): a white cabinet on a dark kick plate, two recessed fans behind round grilles on its face, slatted side vents,
    # a grey top panel with an amber status window and small buttons. Top .47, under ServerRack_Low's .53.
    clear()
    cx, cz, w, d = .45, -.8, 1.3, .62
    front, y0, y1 = cz - d / 2, .05, .43
    box((cx, .025, cz), (w - .1, .05, d - .08), "ServerDark", .008, 2)  # kick plate
    for x in (cx - w / 2 + .09, cx + w / 2 - .09):
        for z in (cz - d / 2 + .09, cz + d / 2 - .09):
            cyl((x, .012, z), .07, .024, "ServerDark", 16)
    box((cx, (y0 + y1) / 2, cz), (w, y1 - y0, d), "ServerWhite", .03, 5)
    box((cx, y1 + .014, cz), (w + .02, .028, d + .02), "ServerGrey", .012, 4)
    # Seams: a band under the top panel and a split between the two fans; one on each side.
    box((cx, y1 - .05, front - .001), (w - .05, .008, .006), "ServerGrey")
    box((cx, (y0 + y1 - .05) / 2, front - .001), (.008, y1 - y0 - .09, .006), "ServerGrey")
    for s in (-1, 1):
        box((cx + s * (w / 2 + .001), (y0 + y1) / 2, cz + .17), (.006, y1 - y0 - .06, .008), "ServerGrey")
        # side vent: a dark recess with light slats
        box((cx + s * (w / 2 + .001), .22, cz - .06), (.006, .24, .32), "ServerDark", .002)
        for k in range(6):
            box((cx + s * (w / 2 + .005), .125 + k * .038, cz - .06), (.008, .012, .3), "ServerGrey")
    fy = .225
    for x in (cx - .32, cx + .32):
        fan(x, fy, front)
    # Top panel: an amber status window in a dark frame and three small buttons beside it.
    top = y1 + .028
    box((cx + .36, top + .004, cz - .12), (.26, .008, .14), "ServerDark", .002)
    box((cx + .36, top + .009, cz - .12), (.2, .006, .09), "Amber", .001)
    for k in range(3):
        cyl((cx + .12 - k * .06, top + .006, cz - .12), .034, .012, "ServerDark" if k else "ServerGrey", 20)
    export("ServerCooler")


def fan(x, y, front):
    # One fan on the face (draft -z): a grey rim round a dark recessed housing, five tilted blades on a hub, and a grille of
    # three thin rings and four spokes over it.
    r = .15
    c = Vector(to_b((x, y, front)))
    def ring(radius, minor, depth, material, seg=48, sides=4):
        bpy.ops.mesh.primitive_torus_add(major_radius=radius, minor_radius=minor, major_segments=seg, minor_segments=sides,
                                         location=c + Vector((0, depth, 0)), rotation=(math.pi / 2, 0, 0))
        finish(bpy.context.active_object, material, 0)
    def disc(radius, depth, thick, material, verts=48, bevel=0.0):
        bpy.ops.mesh.primitive_cylinder_add(vertices=verts, radius=radius, depth=thick, location=c + Vector((0, depth, 0)),
                                            rotation=(math.pi / 2, 0, 0))
        finish(bpy.context.active_object, material, bevel)
    disc(r, -.002, .012, "Void", 56)                # housing floor, set into the face
    ring(r + .006, .012, .006, "ServerGrey", 56, 6)    # rim
    disc(.035, .012, .016, "ServerGrey", 32, .004)  # hub
    for k in range(5):
        bpy.ops.mesh.primitive_cube_add(size=1)
        o = bpy.context.active_object
        o.scale = (.1, .006, .05)
        bpy.ops.object.transform_apply(scale=True)
        a = k * 2 * math.pi / 5
        o.matrix_world = (Matrix.Translation(c + Vector((0, .008, 0))) @ Matrix.Rotation(a, 4, "Y") @
                          Matrix.Translation((.085, 0, 0)) @ Matrix.Rotation(math.radians(30), 4, "X"))
        finish(o, "RackGrey", .003, 1)
    for k, radius in enumerate((.05, .09, .128)):
        ring(radius, .0035, .018, "ServerGrey")
    for k in range(4):
        bpy.ops.mesh.primitive_cylinder_add(vertices=8, radius=.0035, depth=2 * r, location=c + Vector((0, .018, 0)),
                                            rotation=(0, math.pi / 4 + k * math.pi / 4, 0))
        finish(bpy.context.active_object, "ServerGrey", 0)


def gate_door():
    # The gate: two dark rack pillars either side of the road with slats and an amber light, a lintel with an amber bar,
    # a dark corridor behind. Its front (+z here) faces along the road.
    clear()
    for x in (-.68, .68):
        box((x, .45, 0), (.3, .9, .45), "RackGrey", .02, 3)
        y = .2
        while y < .8:
            box((x, y, .228), (.2, .02, .01), "ServerDark", .003)
            y += .12
        box((x, .82, .228), (.06, .04, .01), "Amber", .003)
    box((0, .96, 0), (1.66, .13, .47), "RackGrey", .02, 3)
    box((0, .96, .238), (.6, .04, .01), "Amber", .003)
    box((0, .45, -.2), (1.06, .9, .04), "Void", .006)
    export("ServerGateDoor")


def floor_seam():
    # A raised-floor tile's seam: a thin line just inside each border (two tiles' lines read as one seam).
    clear()
    for s in (-1, 1):
        box((s * .47, .002, 0), (.012, .004, .96), "Seam")
        box((0, .002, s * .47), (.96, .004, .012), "Seam")
    export("ServerFloorSeam")


def cable():
    # One cable on the tray road, one cell long along z (stretched per run in Unity).
    clear()
    box((0, .006, 0), (.035, .012, 1.0), "CableBlue", .004, 1)
    export("ServerCable")


rack(.75, "ServerRack")
rack(.5, "ServerRack_Low")
packet_tray(); firewall(); monitor(); disks(); cooler(); gate_door(); floor_seam(); cable()

if preview:
    # A quick look at every model in a row (Workbench, object colours by material name).
    clear()
    colours = {"ServerWhite": "F4F7F9", "ServerGrey": "BCC7D0", "ServerDark": "2E3843", "RackGrey": "4A5662", "Void": "151C24",
               "Amber": "F0A63A", "CableTray": "B5D5EA", "CableBlue": "3F78AD", "Seam": "C9D3DB", "DiskSilver": "A9B7C2", "ScreenBlue": "1E3347"}
    for i, (name, _) in enumerate(made):
        bpy.ops.import_scene.fbx(filepath=f"{out}/{name}.fbx")
        for o in bpy.context.selected_objects:
            o.location = (-(i % 5) * 2.8, -(i // 5) * 2.6, 0)
    for m in bpy.data.materials:
        h = colours.get(m.name.split(".")[0], "FF00FF")
        m.diffuse_color = tuple(int(h[k:k + 2], 16) / 255 for k in (0, 2, 4)) + (1,)
    s = bpy.context.scene
    s.render.engine = "BLENDER_WORKBENCH"; s.display.shading.color_type = "MATERIAL"
    s.display.shading.show_cavity = True
    s.render.resolution_x, s.render.resolution_y = 1600, 900
    s.world = bpy.data.worlds.new("w"); s.world.color = (.09, .12, .16)
    bpy.ops.object.camera_add(location=(-5.6, 9.5, 7.5), rotation=(math.radians(55), 0, math.radians(180)))
    s.camera = bpy.context.active_object
    s.render.filepath = preview
    bpy.ops.render.render(write_still=True)

# Stage 4's stage-select island, 서버실 (the approved 시안 5): the server room's details as models, one FBX each, on the shared
# procedural island base (StageSelectionModels.Island). Coordinates are written in Unity's island space (x right, y up,
# z away from the camera; the floor top is y = 0 here, .265 on the island) and turned into Blender's by U(). Material names
# are the stage selection's own (Resources/Models/Stage01_Prop/StageSelection/Materials); "PacketLabel" is swapped per
# packet in Unity. Each model is split by material, so every renderer has one material (StageIslandView tints per renderer).
# Run headless:
#   blender -b --factory-startup -P "Art~/ServerIsland/server_island.py" -- <output folder>
import math, sys, bpy
from mathutils import Vector

out = sys.argv[sys.argv.index("--") + 1]


def U(x, y, z): return (-x, -z, y)  # Unity island point -> Blender (FBX export mirrors X back)


def S(x, y, z): return (x, z, y)  # Unity size -> Blender size


def clear():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def finish(obj, material, bevel):
    m = bpy.data.materials.get(material) or bpy.data.materials.new(material)
    obj.data.materials.append(m)
    if bevel > 0:
        mod = obj.modifiers.new("bevel", "BEVEL")
        mod.width = bevel; mod.segments = 2; mod.limit_method = "ANGLE"
    return obj


def box(c, s, material, bevel=None):
    # c, s in Unity units; bevel defaults to a soft edge that thin plates (lines, labels) skip.
    if bevel is None: bevel = min(0.03, min(s) * 0.15) if min(s) >= 0.03 else 0.0
    bpy.ops.mesh.primitive_cube_add(size=1, location=U(*c))
    o = bpy.context.active_object
    o.scale = S(*s)
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
    return finish(o, material, bevel)


def cyl(c, r, h, material, verts=32, bevel=0.006):
    bpy.ops.mesh.primitive_cylinder_add(vertices=verts, radius=r, depth=h, location=U(*c))
    return finish(bpy.context.active_object, material, bevel if h > 0.03 else 0.0)


def beam(a, b, w, material):
    # A square cable from Unity point a to b.
    pa, pb = Vector(U(*a)), Vector(U(*b))
    d = pb - pa
    bpy.ops.mesh.primitive_cube_add(size=1, location=(pa + pb) / 2)
    o = bpy.context.active_object
    o.scale = (w, w, d.length)
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
    o.rotation_mode = "QUATERNION"; o.rotation_quaternion = d.to_track_quat("Z", "Y")
    bpy.ops.object.transform_apply(location=False, rotation=True, scale=False)
    return finish(o, material, 0.006)


LETTERS = {"S": "111|100|111|001|111", "E": "111|100|110|100|111", "R": "110|101|110|101|101", "V": "101|101|101|101|010"}


def glyph(text, c, pixel, material):
    # Pixel letters on a plane facing the camera (-z), like the other islands' signs.
    width = (len(text) * 4 - 1) * pixel
    for i, ch in enumerate(text):
        for y, row in enumerate(LETTERS[ch].split("|")):
            for x, bit in enumerate(row):
                if bit == "1":
                    box((c[0] - width / 2 + (i * 4 + x + 0.5) * pixel, c[1] + (2 - y) * pixel, c[2]), (pixel * 0.82, pixel * 0.82, 0.012), material, 0)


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
    bpy.ops.object.shade_smooth_by_angle(angle=math.radians(35))
    tris = sum(len(p.vertices) - 2 for p in o.data.polygons)
    bpy.ops.object.mode_set(mode="EDIT"); bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.mesh.separate(type="MATERIAL"); bpy.ops.object.mode_set(mode="OBJECT")
    parts = [p for p in bpy.context.scene.objects if p.type == "MESH"]
    for p in parts: p.name = p.data.name = f"{name}_{p.data.materials[0].name}"
    bpy.ops.object.select_all(action="DESELECT")
    for p in parts: p.select_set(True)
    bpy.ops.export_scene.fbx(filepath=f"{out}/{name}.fbx", use_selection=True, apply_scale_options="FBX_SCALE_ALL",
                             axis_forward="-Z", axis_up="Y", bake_space_transform=True, mesh_smooth_type="FACE",
                             add_leaf_bones=False, bake_anim=False)
    print(f"[server_island] {name}: {tris} tris, {len(parts)} materials")


def floor_grid():
    # Raised-floor tile seams and the two cables along the front strip (whose top is y .0375 here).
    clear()
    for i in range(9): box((-2.4 + i * 0.6, 0.0015, 0), (0.014, 0.004, 4.4), "FloorSeam", 0)
    for j in range(8): box((0, 0.0015, -2.1 + j * 0.6), (5.1, 0.004, 0.014), "FloorSeam", 0)
    for z in (-0.2, 0.2): box((0, 0.041, -1.15 + z), (5.1, 0.008, 0.03), "CableBlue", 0)
    export("ServerFloorGrid")


def packet():
    # A data packet queued on the strip, origin at its bottom middle; the label faces the camera.
    clear()
    s = 0.24
    box((0, s * 0.4, 0), (s, s * 0.8, s), "ServerWhite", 0.02)
    box((0, s * 0.45, -s * 0.505), (s * 0.6, s * 0.18, 0.01), "PacketLabel", 0)
    export("ServerPacket")


def rack():
    # A rack, origin at its bottom middle: white body, a dark grille with thin slats, three status lights top right.
    clear()
    w, h, d = 0.6, 1.3, 0.62
    box((0, h / 2, 0), (w, h, d), "ServerWhite", 0.03)
    box((0, h + 0.015, 0), (w * 1.02, 0.03, d * 1.02), "ServerGrey", 0.008)
    f = (0, h * 0.47, -d / 2 - 0.008)
    box(f, (w * 0.78, h * 0.8, 0.02), "ServerDark", 0.004)
    y = -h * 0.34
    while y < h * 0.3:
        box((0, f[1] + y, f[2] - 0.012), (w * 0.66, 0.016, 0.008), "ServerGrey", 0); y += 0.09
    for i in range(3):
        box((w * 0.25 - i * 0.07, f[1] + h * 0.36, f[2] - 0.014), (0.045, 0.03, 0.008), "Amber" if i == 2 else "CableTray", 0)
    export("ServerRack")


def sign():
    # The SERVER sign over the racks, origin at its middle.
    clear()
    box((0, 0, 0), (1.75, 0.4, 0.06), "ServerDark", 0.015)
    glyph("SERVER", (0, 0.01, -0.035), 0.055, "Amber")
    export("ServerSign")


def monitor():
    # Monitoring screen on a console (back right): four columns of cards, like the team board.
    clear()
    box((1.35, 0.185, 1.8), (1.6, 0.36, 0.5), "ServerWhite", 0.03)
    box((1.35, 0.235, 1.545), (1.4, 0.035, 0.01), "ServerGrey", 0)
    for x in (0.85, 1.85): box((x, 0.585, 1.9), (0.07, 0.45, 0.07), "ServerGrey", 0.01)
    box((1.35, 1.085, 1.9), (1.6, 0.92, 0.08), "ServerDark", 0.02)
    box((1.35, 1.085, 1.855), (1.48, 0.8, 0.01), "ScreenBlue", 0)
    for col in range(4):
        x = 0.85 + col * 0.34
        box((x, 1.395, 1.845), (0.28, 0.06, 0.01), "Amber" if col % 2 == 0 else "CableTray", 0)
        for row in range(3 - col % 2): box((x, 1.235 - row * 0.16, 1.845), (0.26, 0.11, 0.01), "ServerGrey", 0)
    export("ServerMonitor")


def disks():
    # Disk stack (right middle): platters on a spindle, the top cap amber.
    clear()
    c = (1.95, 0, 0.3)
    cyl((c[0], 0.04, c[2]), 0.42, 0.08, "ServerGrey", 40)
    for i in range(5): cyl((c[0], 0.115 + i * 0.09, c[2]), 0.34, 0.07, "ServerWhite" if i % 2 == 0 else "DiskSilver", 40)
    cyl((c[0], 0.335, c[2]), 0.035, 0.7, "ServerDark", 16, 0.004)
    cyl((c[0], 0.475, c[2]), 0.1, 0.012, "Amber", 24)
    export("ServerDisks")


def firewall():
    # Firewall (left front): a dark frame round a brick panel, an amber bar on top.
    clear()
    fx, fz = -1.95, -0.25
    for x in (-0.5, 0.5): box((fx + x, 0.52, fz), (0.1, 1.04, 0.16), "ServerDark")
    box((fx, 1.07, fz), (1.1, 0.1, 0.16), "ServerDark")
    box((fx, 1.07, fz - 0.085), (0.6, 0.04, 0.01), "Amber", 0)
    box((fx, 0.5, fz), (0.9, 0.96, 0.06), "ServerGrey", 0.01)
    for row in range(6):
        y = 0.1 + row * 0.16
        box((fx, y, fz - 0.035), (0.9, 0.014, 0.008), "ServerDark", 0)
        x = -0.3 if row % 2 == 0 else -0.15
        while x < 0.45:
            box((fx + x, y + 0.08, fz - 0.035), (0.014, 0.16, 0.008), "ServerDark", 0); x += 0.3
    export("ServerFirewall")


def switch(at, w):
    box((at[0], 0.07, at[2]), (w, 0.14, w * 0.65), "ServerWhite", 0.015)
    box((at[0] - w * 0.1, 0.075, at[2] - w * 0.33), (w * 0.6, 0.03, 0.01), "ServerDark", 0)
    box((at[0] + w * 0.35, 0.075, at[2] - w * 0.33), (0.035, 0.03, 0.01), "Amber", 0)


def switch_tree():
    # Switch tree (middle): one cable from the root switch splits to two, then four, lying on the floor.
    clear()
    y = 0.02
    root = (0, y, 1.05); kids = [(-0.6, y, 0.35), (0.6, y, 0.35)]
    for k in kids:
        beam(root, k, 0.035, "CableBlue")
        for dx in (-0.3, 0.3):
            leaf = (k[0] + dx, y, -0.35)
            beam(k, leaf, 0.03, "CableBlue"); switch(leaf, 0.24)
        switch(k, 0.3)
    switch(root, 0.42)
    export("ServerSwitchTree")


floor_grid(); packet(); rack(); sign(); monitor(); disks(); firewall(); switch_tree()

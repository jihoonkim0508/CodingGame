# Stage 4's queue conveyor models (시안 1 큐 대기열 컨베이어), one FBX each, in cell units (1 = one map cell; belt along +X,
# width along Y, Z up). Material names are the map's own (Resources/Models/Stage01_Prop/Materials); "CrateBody" is swapped
# per crate in Unity (StageFourMap). Run headless:
#   blender -b --factory-startup -P "Art~/QueueConveyor/queue_conveyor.py" -- <output folder>
import math, sys, bpy

out = sys.argv[sys.argv.index("--") + 1]


def clear():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def mat(name):
    m = bpy.data.materials.get(name) or bpy.data.materials.new(name)
    return m


def finish(obj, material, bevel=0.0, segments=3):
    obj.data.materials.append(mat(material))
    if bevel > 0:
        mod = obj.modifiers.new("bevel", "BEVEL")
        mod.width = bevel; mod.segments = segments; mod.limit_method = "ANGLE"
    return obj


def box(center, size, material, bevel=0.0, segments=3, rot=(0, 0, 0)):
    bpy.ops.mesh.primitive_cube_add(size=1, location=center, rotation=rot)
    o = bpy.context.active_object
    o.scale = size
    bpy.ops.object.transform_apply(scale=True)
    return finish(o, material, bevel, segments)


def cyl(center, radius, depth, material, axis="Z", verts=32, bevel=0.0):
    rot = {"X": (0, math.pi / 2, 0), "Y": (math.pi / 2, 0, 0), "Z": (0, 0, 0)}[axis]
    bpy.ops.mesh.primitive_cylinder_add(vertices=verts, radius=radius, depth=depth, location=center, rotation=rot)
    return finish(bpy.context.active_object, material, bevel, 2)


def sphere(center, radius, material):
    bpy.ops.mesh.primitive_uv_sphere_add(segments=24, ring_count=12, radius=radius, location=center)
    return finish(bpy.context.active_object, material)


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
    print(f"[queue_conveyor] {name}: {tris} tris, {len(o.data.materials)} materials")




TOP = 0.30  # belt surface height
L = 0.76    # one map cell along the belt (a wider belt and bigger crates than a 1:1 cell; StageFourMap.ModelCell)
E = L / 2 - 0.18  # where a head's or tail's drum stands, from the cell's middle


def legs(x):
    for y in (-0.27, 0.27):
        box((x, y, 0.12), (0.06, 0.06, 0.22), "Ink", 0.012)
        cyl((x, y, 0.012), 0.05, 0.024, "Ink", verts=24, bevel=0.006)
    box((x, 0, 0.07), (0.035, 0.5, 0.03), "Ink", 0.008)


def rails(x0, x1):
    length, cx = x1 - x0, (x0 + x1) / 2
    for s in (-1, 1):
        box((cx, s * 0.32, 0.255), (length, 0.08, 0.15), "Ivory", 0.02)
        box((cx, s * 0.362, 0.245), (length, 0.006, 0.035), "Gold", 0.002)  # the accent stripe outside


def slats(x0, x1, count):
    pitch = (x1 - x0) / count
    for i in range(count):
        box((x0 + (i + 0.5) * pitch, 0, TOP - 0.01), (pitch - 0.022, 0.54, 0.025), "Ink", 0.008, 2)


def segment():
    clear()
    rails(-L / 2, L / 2)
    box((0, 0, 0.255), (L, 0.56, 0.05), "Blue", 0.01)  # the bed the slats run on
    slats(-L / 2, L / 2, 5)
    for x in (-L / 4, L / 4):  # roller axle bolts on the rails
        for s in (-1, 1):
            cyl((x, s * 0.366, 0.27), 0.03, 0.012, "Gold", "Y", 20, 0.003)
    cyl((0, 0, 0.19), 0.05, 0.56, "Cream", "Y", 24)  # a return roller under the belt
    legs(-L * 0.3); legs(L * 0.3)
    export("QueueConveyor_Segment")


def end(sign, name):
    # A run's end: a rounded drum housing at +X (sign 1, the head, with a motor beside it: vent, status lamp) or -X (the tail).
    clear()
    x0, x1 = (-L / 2, E) if sign > 0 else (-E, L / 2)
    rails(x0, x1)
    box(((x0 + x1) / 2, 0, 0.255), (x1 - x0, 0.56, 0.05), "Blue", 0.01)
    slats(x0, x1, 3)
    drum = sign * E
    cyl((drum, 0, 0.235), 0.075, 0.72, "Ivory", "Y", 40, 0.01)
    for s in (-1, 1):
        cyl((drum, s * 0.37, 0.235), 0.055, 0.02, "Gold", "Y", 32, 0.004)
        cyl((drum, s * 0.385, 0.235), 0.022, 0.02, "Ink", "Y", 16)
    if sign > 0:
        m = drum - 0.16
        box((m, 0.5, 0.17), (0.3, 0.2, 0.26), "Ivory", 0.03)
        box((m, 0.5, 0.31), (0.32, 0.22, 0.03), "Coral", 0.01)
        for i in range(5):
            box((m - 0.09 + i * 0.045, 0.603, 0.16), (0.025, 0.012, 0.12), "Ink", 0.004, 2)
        sphere((m + 0.11, 0.604, 0.25), 0.02, "CyanGlow")
        cyl((m, 0.38, 0.17), 0.04, 0.08, "Ink", "Y", 20)  # shaft into the frame
    legs(sign * -0.22); legs(sign * (E - 0.1))
    export(name)


def head(): end(1, "QueueConveyor_Head")


def tail(): end(-1, "QueueConveyor_Tail")


def crate():
    # A data crate: a coloured body in an ivory frame along its edges, a label plate front and back.
    clear()
    w, d, h = 0.4, 0.4, 0.34
    box((0, 0, h / 2), (w - 0.03, d - 0.03, h - 0.03), "CrateBody", 0.02, 2)
    t = 0.045
    for sx in (-1, 1):
        for sy in (-1, 1):
            box((sx * (w - t) / 2, sy * (d - t) / 2, h / 2), (t, t, h), "Ivory", 0.012, 2)
    for z in (t / 2, h - t / 2):
        for sy in (-1, 1):
            box((0, sy * (d - t) / 2, z), (w, t, t), "Ivory", 0.012, 2)
        for sx in (-1, 1):
            box((sx * (w - t) / 2, 0, z), (t, d, t), "Ivory", 0.012, 2)
    for sy in (-1, 1):
        box((0, sy * (d / 2 - 0.004), h * 0.52), (0.2, 0.012, 0.11), "Ivory", 0.004, 2)
        for i in range(3):
            box((-0.03 + i * 0.03 - 0.0, sy * (d / 2 + 0.002), h * 0.52), (0.012, 0.006, 0.07), "Ink", 0.0)
        box((0.065, sy * (d / 2 + 0.002), h * 0.52), (0.04, 0.006, 0.04), "Ink", 0.0)
    export("QueueCrate")


def arch():
    # The scanner arch over the belt's head: two posts, a beam with a scan strip under it and a little screen on top.
    clear()
    for s in (-1, 1):
        box((0, s * 0.39, 0.02), (0.2, 0.14, 0.04), "Ink", 0.01)
        box((0, s * 0.39, 0.36), (0.1, 0.1, 0.68), "Ivory", 0.02)
        cyl((0.06, s * 0.39, 0.34), 0.015, 0.6, "Ink", "Z", 16)  # conduit
    box((0, 0, 0.74), (0.16, 0.9, 0.12), "Ivory", 0.025)
    box((0, 0, 0.675), (0.05, 0.7, 0.012), "CyanGlow", 0.003)
    box((0, 0, 0.84), (0.06, 0.34, 0.16), "Ink", 0.015)
    box((0.032, 0, 0.84), (0.004, 0.3, 0.13), "Screen", 0.0)
    for i in range(3):  # >>> on the screen
        box((0.036, -0.08 + i * 0.08, 0.84), (0.004, 0.03, 0.06), "CyanGlow", 0.0, rot=(math.radians(45), 0, 0))
    box((0, 0, 0.8), (0.12, 0.08, 0.02), "Coral", 0.005)
    export("QueueScanArch")


segment(); head(); tail(); crate(); arch()

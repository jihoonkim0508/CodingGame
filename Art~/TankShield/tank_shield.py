# The tank robot's shield-block drafts (시안/탱커 방패 막기): the game's TankRobot.fbx with its T-pose arms and side shield
# swapped for new arms, two options, each with Idle and Block clips and a front-only shield effect (fx bone, own meshes).
#   A: a tower shield held up in front, both hands on it (IK hands on the shield bone).
#   B: two forearm guard plates that close into a wall in front of the body.
# Body and treads are the original mesh; new parts take their colour from the original atlas (one UV point per colour).
# Headless:
#   blender -b --factory-startup -P "Art~/TankShield/tank_shield.py" -- <TankRobot.fbx> <TankRobot_Albedo.tga> <A|B> <out folder> [preview]
# Writes <out>/TankShield<A|B>.fbx (+ <out>/TankShield<A|B>.blend; preview: PNG frames of both clips for checking).
import math, sys, os, bpy, bmesh
from mathutils import Vector, Matrix, Quaternion, Euler

argv = sys.argv[sys.argv.index("--") + 1:]
SRC, TEX, OPT, OUT = argv[:4]
PREVIEW = len(argv) > 4
os.makedirs(OUT, exist_ok=True)

bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=SRC)
src = bpy.data.objects["tanker"]
UVNAME = src.data.uv_layers.active.name
MATERIAL = src.data.materials[0]  # "01 - Default": Unity maps it to TankRobot.mat

# Atlas points (sampled from the original's faces): white plates, lilac accent, light grey, dark joints.
WHITE, LILAC, GREY, DARK = (0.7795, 0.8388), (0.4322, 0.4117), (0.7777, 0.4533), (0.6902, 0.2502)

# ---- the original body and treads, in world space, without the arms and the shield ----
keep = {"spine": "base", "Bone002": "body", "Bone004": "body", "Bone007": "body"}
dg = bpy.context.evaluated_depsgraph_get()
bm = bmesh.new(); bm.from_mesh(src.data); bm.transform(src.matrix_world)
gname = {g.index: g.name for g in src.vertex_groups}
dl = bm.verts.layers.deform.active
owner = {}
for v in bm.verts:
    g = gname[max(v[dl].items(), key=lambda kv: kv[1])[0]] if v[dl] else "spine"
    owner[v] = keep.get(g)
bmesh.ops.delete(bm, geom=[v for v in bm.verts if owner[v] is None], context="VERTS")
body_me = bpy.data.meshes.new("orig"); bm.to_mesh(body_me); bm.free()
body_obj = bpy.data.objects.new("orig", body_me); bpy.context.scene.collection.objects.link(body_obj)
for g in src.vertex_groups: body_obj.vertex_groups.new(name=g.name)  # same order: the mesh's deform indices still match
vg = {n: body_obj.vertex_groups.new(name=n) for n in ("base", "body")}
for v in body_me.vertices:
    g = gname[max(v.groups, key=lambda e: e.weight).group]
    vg[keep[g]].add([v.index], 1, "REPLACE")
for g in [g for g in body_obj.vertex_groups if g.name not in ("base", "body")]: body_obj.vertex_groups.remove(g)
for o in [o for o in bpy.data.objects if o is not body_obj]: bpy.data.objects.remove(o)

# ---- part builders: each part one object, one bone, one colour ----
parts = []


def part(bm, bone, color, name="part", smooth=False):
    me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free()
    uv = me.uv_layers.new(name=UVNAME)
    for l in uv.data: l.uv = color
    o = bpy.data.objects.new(name, me); bpy.context.scene.collection.objects.link(o)
    o.vertex_groups.new(name=bone).add(list(range(len(me.vertices))), 1, "REPLACE")
    for p in me.polygons: p.use_smooth = smooth
    parts.append(o)
    return o


def bevel(bm, width, segments=2):
    bmesh.ops.bevel(bm, geom=list(bm.edges) + list(bm.verts), offset=width, segments=segments, affect="EDGES", profile=.5)


def box(center, size, bone, color, bev=.03, rot=None):
    bm = bmesh.new(); bmesh.ops.create_cube(bm, size=1)
    bmesh.ops.scale(bm, vec=size, verts=bm.verts)
    if bev: bevel(bm, bev)
    m = (rot.to_matrix().to_4x4() if rot else Matrix())
    bmesh.ops.transform(bm, matrix=Matrix.Translation(center) @ m, verts=bm.verts)
    return part(bm, bone, color, "box")


def cyl(p0, p1, r, bone, color, segs=16, bev=.012, r1=None):
    p0, p1 = Vector(p0), Vector(p1); d = p1 - p0
    bm = bmesh.new()
    bmesh.ops.create_cone(bm, cap_ends=True, cap_tris=False, segments=segs, radius1=r, radius2=r if r1 is None else r1, depth=d.length)
    if bev: bevel(bm, bev, 1)
    rot = Vector((0, 0, 1)).rotation_difference(d.normalized()).to_matrix().to_4x4()
    bmesh.ops.transform(bm, matrix=Matrix.Translation((p0 + p1) / 2) @ rot, verts=bm.verts)
    return part(bm, bone, color, "cyl")


def ball(c, r, bone, color):
    bm = bmesh.new(); bmesh.ops.create_icosphere(bm, subdivisions=2, radius=r)
    bmesh.ops.translate(bm, vec=Vector(c), verts=bm.verts)
    return part(bm, bone, color, "ball")


def plate(outline, thick, center, bone, color, bend=0.0, bev=.02, tilt=None, inset=None, inset_color=None, face=Vector((0, -1, 0))):
    """A flat plate from a 2D outline (x across, y up), `thick` deep, facing -Y; bend wraps it round a vertical axis
    (radius `bend`) so its sides curve back. inset: a raised inner panel of another colour, `inset` in from the edge."""
    def make(pts, depth, front_off):
        bm = bmesh.new()
        f = bm.faces.new([bm.verts.new((x, 0, y)) for x, y in pts])
        ext = bmesh.ops.extrude_face_region(bm, geom=[f])
        bmesh.ops.translate(bm, vec=(0, depth, 0), verts=[e for e in ext["geom"] if isinstance(e, bmesh.types.BMVert)])
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
        if bev: bevel(bm, bev, 1)
        if bend:  # vertical cuts so it can curve, then wrap round an axis `bend` behind the front face
            w = max(x for x, _ in pts) - min(x for x, _ in pts)
            for k in range(1, 8):
                x = -w / 2 + w * k / 8
                bmesh.ops.bisect_plane(bm, geom=list(bm.verts) + list(bm.edges) + list(bm.faces), plane_co=(x, 0, 0), plane_no=(1, 0, 0))
            for v in bm.verts:
                a, r = v.co.x / bend, bend - v.co.y
                v.co.x, v.co.y = math.sin(a) * r, bend - math.cos(a) * r
        bmesh.ops.translate(bm, vec=(0, front_off, 0), verts=bm.verts)
        m = (tilt.to_matrix().to_4x4() if tilt else Matrix())
        rot = Vector((0, -1, 0)).rotation_difference(face).to_matrix().to_4x4()
        bmesh.ops.transform(bm, matrix=Matrix.Translation(center) @ rot @ m, verts=bm.verts)
        return bm
    out = [part(make(outline, thick, 0), bone, color, "plate")]
    if inset:
        cx = sum(p[0] for p in outline) / len(outline); cy = sum(p[1] for p in outline) / len(outline)
        small = [(cx + (x - cx) * (1 - inset[0]), cy + (y - cy) * (1 - inset[1])) for x, y in outline]
        out.append(part(make(small, thick * .6, -thick * .35), bone, inset_color, "panel"))
    return out


def octagon(w, h, c):
    """A tall plate outline with chamfered corners `c`, centred."""
    x, y = w / 2, h / 2
    return [(-x + c, -y), (x - c, -y), (x, -y + c), (x, y - c), (x - c, y), (-x + c, y), (-x, y - c), (-x, -y + c)]


def ring(center, r, width, depth, bone, color, segs=24, face=Vector((0, -1, 0))):
    bm = bmesh.new()
    outer = bmesh.ops.create_circle(bm, segments=segs, radius=r)["verts"]
    inner = bmesh.ops.create_circle(bm, segments=segs, radius=r - width)["verts"]
    for i in range(segs):
        bm.faces.new([outer[i], outer[(i + 1) % segs], inner[(i + 1) % segs], inner[i]])
    ext = bmesh.ops.extrude_face_region(bm, geom=list(bm.faces))
    bmesh.ops.translate(bm, vec=(0, 0, depth), verts=[e for e in ext["geom"] if isinstance(e, bmesh.types.BMVert)])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    rot = Vector((0, 0, -1)).rotation_difference(face).to_matrix().to_4x4()
    bmesh.ops.transform(bm, matrix=Matrix.Translation(center) @ rot, verts=bm.verts)
    return part(bm, bone, color, "ring")


# ---- the rig: bone name -> (head, tail, parent); head/tail in world space ----
SH_L, SH_R = Vector((.44, 0, .77)), Vector((-.44, 0, .77))
UP = Vector((0, 0, .25))
bones = {"root": ((0, 0, 0), (0, 0, .25), None), "base": ((0, 0, .1), (0, 0, .35), "root"),
         "body": ((0, 0, .5), (0, 0, .75), "base")}

if OPT == "A":
    # A tower shield in front (centre z .88, face 1.0 ahead), the left hand holds its back, the right hand braces it.
    EL_L, HA_L = Vector((.70, -.38, .66)), Vector((.36, -.78, .82))
    EL_R, HA_R = Vector((-.70, -.34, .62)), Vector((-.34, -.78, .70))
    SHC = Vector((.04, -1.0, .86))
    bones.update({"shield": (SHC, SHC + UP, "body"),
                  "armL_up": (SH_L, EL_L, "body"), "armL_lo": (EL_L, HA_L, "armL_up"),
                  "armR_up": (SH_R, EL_R, "body"), "armR_lo": (EL_R, HA_R, "armR_up"),
                  "ikL": (HA_L, HA_L + Vector((0, -.15, 0)), "shield"), "ikR": (HA_R, HA_R + Vector((0, -.15, 0)), "shield"),
                  "fx": (SHC + Vector((0, -.05, 0)), SHC + Vector((0, -.05, .25)), "shield")})
    for s, sh, el, ha in ((1, SH_L, EL_L, HA_L), (-1, SH_R, EL_R, HA_R)):
        side = "L" if s > 0 else "R"
        ball(sh, .13, "armL_up" if s > 0 else "armR_up", DARK)
        box(sh + Vector((s * .10, 0, .08)), (.26, .30, .14), "armL_up" if s > 0 else "armR_up", WHITE, .04)  # shoulder cap
        cyl(sh, el, .085, "arm%s_up" % side, GREY)
        box((sh + el) / 2, (.17, .17, .30), "arm%s_up" % side, WHITE, .035,
            rot=Vector((0, 0, 1)).rotation_difference(el - sh))
        ball(el, .11, "arm%s_up" % side, LILAC)
        # forearm: a chunky white gauntlet with a lilac band, the hand a dark block on the shield's back
        d = ha - el
        rot = Vector((0, 0, 1)).rotation_difference(d)
        box(el + d * .45, (.22, .22, d.length * .75), "arm%s_lo" % side, WHITE, .04, rot=rot)
        cyl(el + d * .62, el + d * .72, .125, "arm%s_lo" % side, LILAC, segs=12)
        box(ha + d.normalized() * -.02, (.2, .16, .18), "arm%s_lo" % side, DARK, .03, rot=rot)
    # the shield: a curved tower shield, lilac rim, white face, a dark boss with a lilac ring, a lilac band
    outline = octagon(1.28, 1.42, .26)
    plate(outline, .10, SHC, "shield", LILAC, bend=1.6, bev=.02, inset=(.12, .10), inset_color=WHITE)
    ring(SHC + Vector((0, -.07, .02)), .2, .07, .04, "shield", LILAC)
    cyl(SHC + Vector((0, -.02, .02)), SHC + Vector((0, -.12, .02)), .13, "shield", DARK, segs=6, bev=.015)
    box(SHC + Vector((0, .13, 0)), (.5, .06, .7), "shield", GREY, .02)  # the grip plate on the back
    FX_C, FX_W, FX_H = SHC + Vector((0, -.2, .06)), 1.75, 1.75
else:
    # B: two forearm guards; rest pose = the block (forearms up in front, the plates side by side as one wall).
    EL_L, HA_L = Vector((.62, -.42, .60)), Vector((.36, -.56, 1.22))
    EL_R, HA_R = Vector((-.62, -.42, .60)), Vector((-.36, -.56, 1.22))
    bones.update({"armL_up": (SH_L, EL_L, "body"), "armL_lo": (EL_L, HA_L, "armL_up"),
                  "armR_up": (SH_R, EL_R, "body"), "armR_lo": (EL_R, HA_R, "armR_up"),
                  "fx": (Vector((0, -.95, .95)), Vector((0, -.95, 1.2)), "body")})
    for s, sh, el, ha in ((1, SH_L, EL_L, HA_L), (-1, SH_R, EL_R, HA_R)):
        side = "L" if s > 0 else "R"
        up, lo = "arm%s_up" % side, "arm%s_lo" % side
        ball(sh, .14, up, DARK)
        # a big round pauldron, white with a lilac edge
        box(sh + Vector((s * .12, 0, .1)), (.34, .40, .2), up, WHITE, .07)
        box(sh + Vector((s * .12, 0, .01)), (.36, .42, .05), up, LILAC, .02)
        cyl(sh, el, .09, up, GREY)
        ball(el, .12, up, LILAC)
        d = ha - el; rot = Vector((0, 0, 1)).rotation_difference(d)
        box(el + d * .5, (.24, .24, d.length * .85), lo, WHITE, .045, rot=rot)
        box(ha + d.normalized() * .06, (.2, .18, .16), lo, DARK, .03, rot=rot)  # fist
        # the guard plate on the forearm's front: tall, slightly curved, lilac rim, white panel, angled in a little
        n = Vector((s * .2, -1, 0)).normalized()
        pc = el + d * .55 + Vector((-s * .17, -.17, 0))
        plate(octagon(.62, 1.05, .14), .08, pc, lo, LILAC, bend=1.1, bev=.018, inset=(.16, .1), inset_color=WHITE, face=n,
              tilt=Euler((math.atan2(-d.y, d.z), 0, 0)))
        cyl(pc + n * .05, pc + n * .1, .07, lo, DARK, segs=6, bev=.01)
    FX_C, FX_W, FX_H = Vector((0, -1.0, .98)), 1.8, 1.8

# ---- the front shield effect: a lens-shaped cap of a sphere (glass) and its polygonal lines, on the fx bone ----
def front_shield():
    R = 1.25; half = math.radians(46)
    bm = bmesh.new(); bmesh.ops.create_icosphere(bm, subdivisions=3, radius=R)
    bmesh.ops.rotate(bm, cent=(0, 0, 0), matrix=Matrix.Rotation(math.radians(90), 3, "X"), verts=bm.verts)  # a pole to the front
    bmesh.ops.bisect_plane(bm, geom=list(bm.verts) + list(bm.edges) + list(bm.faces), plane_co=(0, -R * math.cos(half), 0),
                           plane_no=(0, 1, 0), clear_outer=True)
    bmesh.ops.translate(bm, vec=FX_C - Vector((0, -R, 0)), verts=bm.verts)  # the apex at FX_C
    lines = bm.copy()
    glass_me = bpy.data.meshes.new("FX_Glass"); bm.to_mesh(glass_me); bm.free()
    # UVs: planar across the front (the shader's texture slot, unused by default)
    uvl = glass_me.uv_layers.new(name=UVNAME)
    for p in glass_me.polygons:
        p.use_smooth = True
        for li in p.loop_indices:
            co = glass_me.vertices[glass_me.loops[li].vertex_index].co
            uvl.data[li].uv = ((co.x - FX_C.x) / (2 * R) + .5, (co.z - FX_C.z) / (2 * R) + .5)
    glass = bpy.data.objects.new("FX_Glass", glass_me); bpy.context.scene.collection.objects.link(glass)
    lines_me = bpy.data.meshes.new("FX_Lines"); lines.to_mesh(lines_me); lines.free()
    lo = bpy.data.objects.new("FX_Lines", lines_me); bpy.context.scene.collection.objects.link(lo)
    w = lo.modifiers.new("wire", "WIREFRAME"); w.thickness = .014; w.use_even_offset = True; w.use_replace = True
    bpy.context.view_layer.objects.active = lo; lo.select_set(True)
    dg = bpy.context.evaluated_depsgraph_get()
    lines_eval = bpy.data.meshes.new_from_object(lo.evaluated_get(dg)); lo.modifiers.clear(); lo.data = lines_eval
    lo.data.name = "FX_Lines"
    for p in lo.data.polygons: p.use_smooth = True
    uv = lo.data.uv_layers.new(name=UVNAME)
    for l in uv.data: l.uv = (.5, .5)
    return glass, lo


glass, lines = front_shield()
gm = bpy.data.materials.new("FX_Glass"); lm = bpy.data.materials.new("FX_Lines")
for m, col, strength, alpha in ((gm, (.35, .8, 1, 1), .4, .18), (lm, (.45, .9, 1, 1), 6, 1)):
    m.use_nodes = True; nt = m.node_tree; b = next(n for n in nt.nodes if n.type == "BSDF_PRINCIPLED")
    b.inputs["Base Color"].default_value = col; b.inputs["Emission Color"].default_value = col
    b.inputs["Emission Strength"].default_value = strength; b.inputs["Alpha"].default_value = alpha
    b.inputs["Roughness"].default_value = .05
glass.data.materials.append(gm); lines.data.materials.append(lm)

# ---- join the robot parts into one skinned mesh ----
for o in bpy.data.objects: o.select_set(False)
for o in parts + [body_obj]: o.select_set(True)
bpy.context.view_layer.objects.active = body_obj
bpy.ops.object.join()
robot = body_obj; robot.name = robot.data.name = "TankShield" + OPT
robot.data.materials.clear(); robot.data.materials.append(MATERIAL)
for p in robot.data.polygons: p.material_index = 0
img = bpy.data.images.load(TEX)
MATERIAL.use_nodes = True; nt = MATERIAL.node_tree
b = next(n for n in nt.nodes if n.type == "BSDF_PRINCIPLED")
t = nt.nodes.new("ShaderNodeTexImage"); t.image = img; t.interpolation = "Closest"; nt.links.new(t.outputs[0], b.inputs["Base Color"])

# ---- armature ----
arm_data = bpy.data.armatures.new("Armature"); arm = bpy.data.objects.new("Armature", arm_data)
bpy.context.scene.collection.objects.link(arm)
bpy.context.view_layer.objects.active = arm; bpy.ops.object.mode_set(mode="EDIT")
for name, (h, t, p) in bones.items():
    eb = arm_data.edit_bones.new(name); eb.head = Vector(h); eb.tail = Vector(t)
for name, (h, t, p) in bones.items():
    if p: arm_data.edit_bones[name].parent = arm_data.edit_bones[p]
bpy.ops.object.mode_set(mode="OBJECT")
robot.parent = arm; mod = robot.modifiers.new("Armature", "ARMATURE"); mod.object = arm
for o in (glass, lines):
    mw = o.matrix_world.copy(); o.parent = arm; o.parent_type = "BONE"; o.parent_bone = "fx"
    bpy.context.view_layer.update(); o.matrix_world = mw
if OPT == "A":
    for side in "LR":
        c = arm.pose.bones["arm%s_lo" % side].constraints.new("IK")
        c.target = arm; c.subtarget = "ik" + side; c.chain_count = 2

# ---- animation: per-bone deltas in world axes about the bone's rest head (basis = Rb^-1 D Rb) ----
FPS = 30
bpy.context.scene.render.fps = FPS


def key(action_name, frames):
    """frames: {frame: {bone: (euler_xyz_world, offset_world[, scale])}}"""
    act = bpy.data.actions.new(action_name); act.use_fake_user = True
    arm.animation_data_create(); arm.animation_data.action = act
    for pb in arm.pose.bones: pb.rotation_mode = "QUATERNION"
    animated = sorted({b for f in frames.values() for b in f} | {"root"})
    for f, pose in sorted(frames.items()):
        for name in animated:
            pb = arm.pose.bones[name]; Rb = pb.bone.matrix_local
            e, off, *sc = pose.get(name, ((0, 0, 0), (0, 0, 0)))
            h = Rb.to_translation()
            D = Matrix.Translation(Vector(off)) @ Matrix.Translation(h) @ Euler(e).to_matrix().to_4x4() @ \
                Matrix.Diagonal(Vector((sc[0],) * 3 + (1,)) if sc else Vector((1, 1, 1, 1))) @ Matrix.Translation(-h)
            B = Rb.inverted() @ D @ Rb
            loc, rot, scl = B.decompose()
            pb.location, pb.rotation_quaternion, pb.scale = loc, rot, scl
            for path in ("location", "rotation_quaternion", "scale"): pb.keyframe_insert(path, frame=f, group=name)
    return act


def lerp(a, b, t): return tuple(x + (y - x) * t for x, y in zip(a, b))


def osc(n, period, fn):
    return {f: fn(2 * math.pi * f / period) for f in range(0, n + 1, 5)}


if OPT == "A":
    # Idle (2 s loop): a slow breath, the shield bobbing a beat behind, a small look round.
    idle = {}
    for f in range(0, 61, 5):
        a = 2 * math.pi * f / 60
        idle[f] = {"body": ((.02 * math.sin(a), 0, .035 * math.sin(a / 1)), (0, 0, .018 * math.sin(a))),
                   "shield": ((.03 * math.sin(a - .8), 0, 0), (0, 0, .022 * math.sin(a - .8)))}
    # Block (1.6 s loop): braced low, shield pushed forward; a hit at 10 shoves the shield and the robot back and
    # the treads skid; it shoves back at 20, settles and holds, trembling a little under the load.
    H = {"base": ((0, 0, 0), (0, 0, 0)), "body": ((.10, 0, 0), (0, 0, -.06)),
         "shield": ((-.04, 0, 0), (0, -.12, -.03)), "fx": ((0, 0, 0), (0, 0, 0), 1.0)}
    def hold(**kw):
        p = {k: v for k, v in H.items()}; p.update(kw); return p
    block = {0: hold(), 7: hold(shield=((-.06, 0, 0), (0, -.15, -.03))),
             10: hold(body=((-.05, 0, 0), (0, .05, -.09)), shield=((.16, 0, 0), (0, .04, -.05)), base=((0, 0, 0), (0, .05, 0)),
                      fx=((0, 0, 0), (0, .04, 0), 1.07)),
             13: hold(body=((-.07, 0, 0), (0, .07, -.10)), shield=((.18, 0, 0), (0, .06, -.06)), base=((0, 0, 0), (0, .07, 0)),
                      fx=((0, 0, 0), (0, .03, 0), 1.04)),
             21: hold(body=((.16, 0, 0), (0, -.03, -.05)), shield=((-.08, 0, 0), (0, -.18, -.02)), base=((0, 0, 0), (0, .04, 0))),
             29: hold(base=((0, 0, 0), (0, .01, 0))),
             33: hold(shield=((-.04, 0, .01), (.008, -.12, -.03))), 36: hold(shield=((-.045, 0, -.01), (-.008, -.125, -.03))),
             39: hold(shield=((-.04, 0, .01), (.006, -.12, -.03))), 42: hold(shield=((-.045, 0, -.01), (-.006, -.125, -.03))),
             48: hold()}
else:
    # B rest = closed wall. Open stance for Idle: the upper arms swung out, the forearms tipped forward, guards apart.
    def guard(open_, fwd, lift=0.0):
        return {"armL_up": ((0, 0, open_), (0, 0, lift)), "armR_up": ((0, 0, -open_), (0, 0, lift)),
                "armL_lo": ((fwd, 0, 0), (0, 0, 0)), "armR_lo": ((fwd, 0, 0), (0, 0, 0))}
    idle = {}
    for f in range(0, 61, 5):
        a = 2 * math.pi * f / 60
        p = guard(.8 + .03 * math.sin(a - .6), .04 * math.sin(a - .6), -.04 + .015 * math.sin(a - .6))
        p["body"] = ((.02 * math.sin(a), 0, .03 * math.sin(a / 1)), (0, 0, .018 * math.sin(a)))
        idle[f] = p
    def blk(close=0.0, fwd=0.0, body=((.10, 0, 0), (0, 0, -.06)), base=(0, 0, 0), fx=1.0, push=0.0):
        p = guard(close, fwd); p["body"] = body; p["base"] = ((0, 0, 0), base)
        for s in "LR": p["arm%s_up" % s] = (p["arm%s_up" % s][0], (0, -push, 0))
        p["fx"] = ((0, 0, 0), (0, 0, 0), fx); return p
    block = {0: blk(push=.06), 7: blk(push=.09),
             10: blk(close=-.03, fwd=-.16, body=((-.06, 0, 0), (0, .06, -.10)), base=(0, .05, 0), fx=1.07, push=-.04),
             13: blk(close=-.04, fwd=-.2, body=((-.08, 0, 0), (0, .08, -.11)), base=(0, .07, 0), fx=1.04, push=-.05),
             21: blk(fwd=.06, body=((.16, 0, 0), (0, -.03, -.05)), base=(0, .04, 0), push=.12),
             29: blk(base=(0, .01, 0), push=.06),
             33: blk(close=.015, push=.06), 36: blk(close=-.015, push=.065), 39: blk(close=.012, push=.06), 42: blk(close=-.012, push=.065),
             48: blk(push=.06)}

act_idle = key("Idle", idle)
act_block = key("Block", block)

# only the two clips: the exporter writes every action as its own take
arm.animation_data.action = None
for a in [a for a in bpy.data.actions if a not in (act_idle, act_block)]: bpy.data.actions.remove(a)

tris = sum(len(p.vertices) - 2 for p in robot.data.polygons)
ftris = sum(len(p.vertices) - 2 for o in (glass, lines) for p in o.data.polygons)
print(f"[TankShield] {OPT}: robot {tris} tris, effect {ftris} tris, bones {len(arm_data.bones)}")

bpy.ops.wm.save_as_mainfile(filepath=os.path.join(OUT, f"TankShield{OPT}.blend"))
for o in bpy.data.objects: o.select_set(o in (arm, robot, glass, lines))
bpy.ops.export_scene.fbx(filepath=os.path.join(OUT, f"TankShield{OPT}.fbx"), use_selection=True, add_leaf_bones=False,
                         bake_anim=True, bake_anim_use_all_actions=True, bake_anim_use_nla_strips=False,
                         bake_anim_force_startend_keying=True, bake_anim_simplify_factor=0, axis_forward="-Z", axis_up="Y",
                         apply_scale_options="FBX_SCALE_ALL", mesh_smooth_type="FACE", use_tspace=False)

if PREVIEW:
    sc = bpy.context.scene
    try: sc.render.engine = "BLENDER_EEVEE"
    except TypeError: sc.render.engine = "BLENDER_EEVEE_NEXT"
    sc.render.resolution_x = sc.render.resolution_y = 480; sc.render.film_transparent = False
    w = bpy.data.worlds.new("w"); sc.world = w; w.use_nodes = True
    w.node_tree.nodes["Background"].inputs[0].default_value = (.55, .6, .66, 1)
    bpy.ops.object.light_add(type="SUN", rotation=(.8, .2, .5)); bpy.context.object.data.energy = 3.5
    cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam")); sc.collection.objects.link(cam); sc.camera = cam
    cam.data.lens = 60
    if argv[4] == "nofx": glass.hide_render = lines.hide_render = True
    for view, ang in (("q", -62), ("side", -5)):
        a = math.radians(ang); cam.location = (7 * math.cos(a), 7 * math.sin(a), 3.4)
        cam.rotation_euler = (Vector((0, -.3, .95)) - cam.location).to_track_quat("-Z", "Y").to_euler()
        for act, frames in ((act_idle, (0, 15, 30, 45)), (act_block, (0, 10, 13, 21, 36))):
            arm.animation_data.action = act
            for f in frames:
                sc.frame_set(f); sc.render.filepath = os.path.join(OUT, f"prev_{view}_{act.name}_{f:02d}.png")
                bpy.ops.render.render(write_still=True)

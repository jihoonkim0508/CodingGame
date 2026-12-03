# 이진트리 몬스터 이동 애니메이션 2차 시안: the approved 3차 VFX tree (depth 3) gliding through mud at a constant speed.
#   blender -b --factory-startup -P mud_anim.py -- <frames dir> [frame,frame..]      then      python gif.py <frames dir> <out dir>
# The model is built by 시안/2026-11-30/이진트리 모델링 3차 VFX/원본/binary_tree_vfx.py's own functions (run here, not copied) and moves
# as one rigid piece at a constant speed, leaning forward a steady LEAN degrees and yawing YAW degrees left and right on the
# roots' beat (pivot: the trunk's centre on the floor); nothing bends or lags, so no branch leaves the model's shape.
# Only the five roots move, under the mud: each turns about its hip so its tip goes forward and back along the walk (never
# sideways), diagonal pairs out of step like a trot, period T.
# The mud: a low patch round the base whose outline follows the trunk and the moving roots, with a rounded lip that piles
# higher in front, a mound over each root tip that swells while the tip pushes forward, and bumps fixed in the world so the
# tree is seen ploughing through them. Behind it a wet trail fades, and a little stone dust lifts off its back edge.
import bpy, bmesh, math, os, random, sys
from mathutils import Vector, Matrix, noise

SRC = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "이진트리 모델링 3차 VFX", "원본", "binary_tree_vfx.py")
_code = open(SRC, encoding="utf-8").read()
exec(compile(_code[:_code.index("GLOW = 1.5")], SRC, "exec"))  # geometry, cel/AOV materials, hull, halo, compositor, aim
GLOW, DEPTH = 1.5, 3
FRAMES = os.path.abspath(sys.argv[sys.argv.index("--") + 1])
ONLY = [int(x) for x in sys.argv[sys.argv.index("--") + 2].split(",")] if len(sys.argv) > sys.argv.index("--") + 2 else None  # test frames

T, FPS, CYCLES, SPEED = 1.2, 20, 2, .8
RA = Matrix.Rotation(math.radians(-40), 4, "Z")          # the walk heads 40° off the camera, so the face and crown read
DIR = (RA @ Vector((0, -1, 0))).to_2d().to_3d()           # the model's front is -Y
START = -DIR * SPEED * T * CYCLES / 2                     # the clip's path is centred on the origin
FWD = Vector((0, -1, 0))
ROOTS = ((-120, .62), (-62, .58), (12, .55), (168, .52), (95, .5))   # build_legs(): angle (front = -90°), reach
PHASE = (0, math.pi, 0, math.pi, math.pi / 2)            # front-left + right, then front-right + left; the back root between
SWING = 15                                               # degrees each way
LEAN, YAW, SINK = 10, 9, .04                             # forward tilt, yaw each way, how far it sits down so the tilt keeps its base in the mud
POSE = Matrix.Translation((0, 0, -SINK)) @ Matrix.Rotation(math.radians(LEAN), 4, "X")   # +X turn tips the top toward -Y


def pos(t):
    return START + DIR * SPEED * t


def ground(t):
    """The frame on the floor that turns with the body's yaw (the mud is laid out in it); the body is ground(t) @ POSE."""
    return Matrix.Translation(pos(t)) @ RA @ Matrix.Rotation(math.radians(YAW * math.sin(2 * math.pi * t / T)), 4, "Z")


def root_geom(i):
    deg, reach = ROOTS[i]
    a = math.radians(deg)
    out = Vector((math.cos(a), math.sin(a) * .85, 0))
    return out, Vector((0, 0, .45)) + out * .12, Vector((0, 0, .03)) + out * reach


def swing(i, t):
    """Root i's turn about its hip: the axis is picked so the tip goes forward and back (never sideways)."""
    out, hip, tip = root_geom(i)
    k = (tip - hip).cross(FWD).normalized()               # +angle moves the tip toward FWD
    th = math.radians(SWING) * math.sin(2 * math.pi * t / T + PHASE[i])
    return Matrix.Translation(hip) @ Matrix.Rotation(th, 4, k) @ Matrix.Translation(-hip)


def pushing(i, t):
    """0..1, how hard root i's tip is moving forward now (it piles mud up in front of it)."""
    return max(0.0, math.cos(2 * math.pi * t / T + PHASE[i]))


# ---------------------------------------------------------------- mud
RINGS = (0, .25, .45, .6, .7, .76, .79, .82, .85, .88, .91, .935, .955, .97, .985, .995, 1.0)
SEG = 120
MUD_H, LIP, LIP_AT = .04, .08, .76   # wet floor height, the lighter rim's height, where the rim starts


def smin(a, b, k):
    h = max(k - abs(a - b), 0.0) / k
    return min(a, b) - h * h * k / 4


def footprint(t):
    """The mud's edge round the trunk and the posed roots, as capsules (start, end, radius at start, radius at end)."""
    caps = []
    for i in range(5):
        out, _, tip = root_geom(i)
        S = POSE @ swing(i, t)
        caps.append(((S @ (Vector((0, 0, .03)) + out * .2)).to_2d(), (S @ tip).to_2d(), .25, .15))
    return caps


def sdf(p, caps):
    d = math.hypot(p.x, p.y / .9) - .47
    for a, b, ra, rb in caps:
        ba, pa = b - a, p - a
        h = max(0.0, min(1.0, pa.dot(ba) / ba.dot(ba)))
        d = smin(d, (pa - ba * h).length - (ra + (rb - ra) * h), .12)
    return d


def edge(phi, caps):
    """Distance from the centre to the mud's edge along angle phi (the shape is star-shaped round the trunk)."""
    u = Vector((math.cos(phi), math.sin(phi)))
    lo, hi = .3, .3
    while sdf(u * hi, caps) < 0:
        lo, hi = hi, hi + .04
    for _ in range(8):
        mid = (lo + hi) / 2
        lo, hi = (mid, hi) if sdf(u * mid, caps) < 0 else (lo, mid)
    return (lo + hi) / 2


def build_mud(t):
    M = ground(t)
    caps = footprint(t)
    tips = [(c[1], .04 + .06 * pushing(i, t)) for i, c in enumerate(caps)]
    bm = bmesh.new()
    rows = []
    for s in RINGS:
        row = []
        for j in range(SEG if s > 0 else 1):
            phi = 2 * math.pi * j / SEG
            R = edge(phi, caps)
            p = Vector((math.cos(phi), math.sin(phi))) * R * s
            rim = 1.0 if s <= .8 else math.sqrt(max(0.0, 1 - ((s - .8) / .2) ** 2))   # a rounded edge down to the floor
            front = max(0.0, Vector((math.cos(phi), math.sin(phi))).dot(FWD.to_2d()))
            z = MUD_H + LIP * (1 + .8 * front) * math.exp(-((s - .85) / .08) ** 2)
            z += sum(a * math.exp(-(p - c).length_squared / (2 * .1 ** 2)) for c, a in tips)
            w = M @ p.to_3d()
            z += .014 * noise.noise(w * 5.5)                # bumps fixed in the world: the tree ploughs past them
            row.append(bm.verts.new(w + Vector((0, 0, z * rim + .004))))
        rows.append(row)
    for j in range(SEG):
        bm.faces.new((rows[0][0], rows[1][j], rows[1][(j + 1) % SEG]))
    for a, b in zip(rows[1:], rows[2:]):
        for j in range(SEG):
            bm.faces.new((a[j], b[j], b[(j + 1) % SEG], a[(j + 1) % SEG]))
    rows_of = {v: k for k, row in enumerate(rows) for v in row}
    ring = []
    for j, v in enumerate(rows[-1]):
        d = (v.co - M.translation).to_2d().normalized()
        ring.append(bm.verts.new(Vector((v.co.x + d.x * .028, v.co.y + d.y * .028, .003))))
    for j in range(SEG):
        bm.faces.new((rows[-1][j], ring[j], ring[(j + 1) % SEG], rows[-1][(j + 1) % SEG])).material_index = 2
    for f in bm.faces:
        f.smooth = True
        if f.material_index != 2:
            f.material_index = int(min(RINGS[rows_of[v]] for v in f.verts) >= LIP_AT - 1e-6)   # the rim a lighter brown
    bm.normal_update()
    me = bpy.data.meshes.new("Mud"); bm.to_mesh(me); bm.free(); me.materials.append(MUD); me.materials.append(MUD_LIP); me.materials.append(MATS["line"])
    ob = bpy.data.objects.new("Mud", me); sc.collection.objects.link(ob)
    return ob


def build_trail(t):
    """A wet trail on the floor from under the mud back along the path, fading with distance and soft at the sides."""
    head = pos(t)
    L, W, n = 1.7, .42, 16
    bm = bmesh.new()
    fade = {}
    side = Vector((-DIR.y, DIR.x, 0))
    rows = []
    for k in range(n + 1):
        f = k / n
        c = head - DIR * L * f
        row = []
        for x, edge_a in ((-1.25, 0), (-.7, 1), (.7, 1), (1.25, 0)):
            v = bm.verts.new(c + side * W * x + Vector((0, 0, .002)))
            fade[v] = edge_a * (1 - f) ** 1.3 * min(1.0, f / .1 + .4)
            row.append(v)
        rows.append(row)
    for a, b in zip(rows, rows[1:]):
        for j in range(3):
            bm.faces.new((a[j], a[j + 1], b[j + 1], b[j]))
    uv = bm.loops.layers.uv.new("UVMap")
    for fc in bm.faces:
        for lp in fc.loops:
            lp[uv].uv = (fade[lp.vert], 0)
    me = bpy.data.meshes.new("Trail"); bm.to_mesh(me); bm.free(); me.materials.append(TRAIL)
    ob = bpy.data.objects.new("Trail", me); sc.collection.objects.link(ob)
    return ob


def trail_material():
    m = bpy.data.materials.new("Trail")
    if m.node_tree is None:
        m.use_nodes = True
    N, L = m.node_tree.nodes, m.node_tree.links
    N.clear()
    out = N.new("ShaderNodeOutputMaterial")
    uvn = N.new("ShaderNodeUVMap")
    at = N.new("ShaderNodeSeparateXYZ"); L.new(uvn.outputs["UV"], at.inputs[0])
    k = N.new("ShaderNodeMath"); k.operation = "MULTIPLY"; k.inputs[1].default_value = .8
    L.new(at.outputs["X"], k.inputs[0])
    em = N.new("ShaderNodeEmission"); em.inputs[0].default_value = (*lin("#8a735f"), 1)
    tr = N.new("ShaderNodeBsdfTransparent")
    mix = N.new("ShaderNodeMixShader")
    L.new(k.outputs[0], mix.inputs[0]); L.new(tr.outputs[0], mix.inputs[1]); L.new(em.outputs[0], mix.inputs[2])
    L.new(mix.outputs[0], out.inputs[0])
    try: m.surface_render_method = "BLENDED"
    except AttributeError: m.blend_method = "BLEND"
    return m


# ---------------------------------------------------------------- stone dust (steady: the walk has no bursts)
DUST_LIFE, DUST_EVERY = .9, .1


def dust_material():
    """Soft stone dust: cel-lit grey-beige whose edges fade out; the object's colour alpha is its opacity."""
    m = bpy.data.materials.new("Dust")
    if m.node_tree is None:
        m.use_nodes = True
    N, L = m.node_tree.nodes, m.node_tree.links
    N.clear()
    out = N.new("ShaderNodeOutputMaterial")
    info = N.new("ShaderNodeObjectInfo")
    lw = N.new("ShaderNodeLayerWeight"); lw.inputs["Blend"].default_value = .5
    inv = N.new("ShaderNodeMath"); inv.operation = "SUBTRACT"; inv.inputs[0].default_value = 1
    L.new(lw.outputs["Facing"], inv.inputs[1])
    pw = N.new("ShaderNodeMath"); pw.operation = "POWER"; pw.inputs[1].default_value = .9
    L.new(inv.outputs[0], pw.inputs[0])
    op = N.new("ShaderNodeMath"); op.operation = "MULTIPLY"
    L.new(info.outputs["Alpha"], op.inputs[0]); L.new(pw.outputs[0], op.inputs[1])
    geo = N.new("ShaderNodeNewGeometry")
    dot = N.new("ShaderNodeVectorMath"); dot.operation = "DOT_PRODUCT"; dot.inputs[1].default_value = LIGHT
    L.new(geo.outputs["Normal"], dot.inputs[0])
    lit = N.new("ShaderNodeMapRange"); lit.inputs["From Min"].default_value = -1; lit.inputs["To Min"].default_value = .82
    lit.inputs["To Max"].default_value = 1.12
    L.new(dot.outputs["Value"], lit.inputs["Value"])
    shade = N.new("ShaderNodeVectorMath"); shade.operation = "SCALE"
    L.new(info.outputs["Color"], shade.inputs[0]); L.new(lit.outputs["Result"], shade.inputs["Scale"])
    em = N.new("ShaderNodeEmission"); L.new(shade.outputs[0], em.inputs[0])
    tr = N.new("ShaderNodeBsdfTransparent")
    mix = N.new("ShaderNodeMixShader")
    L.new(op.outputs[0], mix.inputs[0]); L.new(tr.outputs[0], mix.inputs[1]); L.new(em.outputs[0], mix.inputs[2])
    L.new(mix.outputs[0], out.inputs[0])
    try: m.surface_render_method = "BLENDED"
    except AttributeError: m.blend_method = "BLEND"
    return m


def dust_puffs(t):
    """(centre, radius, alpha) of every puff alive at t; born at the mud's back edge, rising and spreading."""
    out = []
    k0 = math.floor((t - DUST_LIFE) / DUST_EVERY)
    for k in range(k0, math.floor(t / DUST_EVERY) + 1):
        tb = k * DUST_EVERY
        a = t - tb
        if not 0 <= a <= DUST_LIFE:
            continue
        rng = random.Random(1000 + k)
        f = a / DUST_LIFE
        x = rng.uniform(-.45, .45)
        p0 = pos(tb) + RA @ Vector((x, rng.uniform(.5, .62), 0))
        spread = RA @ Vector((x * .6, .35, 0))
        p = p0 + spread * ease(f) + Vector((0, 0, .04 + .16 * f))
        out.append((p, .05 + .16 * ease(f), .5 * (1 - f) ** 1.3))
    return out


def ease(x):
    x = max(0.0, min(1.0, x))
    return x * x * (3 - 2 * x)


def ball(name, r, mat, subdiv=2):
    bm = bmesh.new()
    bmesh.ops.create_icosphere(bm, subdivisions=subdiv, radius=r)
    for f in bm.faces: f.smooth = subdiv > 1
    me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free(); me.materials.append(mat)
    ob = bpy.data.objects.new(name, me); bpy.context.scene.collection.objects.link(ob)
    return ob


# ---------------------------------------------------------------- scene
bpy.ops.wm.read_factory_settings(use_empty=True)
sc = bpy.context.scene
MATS = {k: cel(k, v, glow=k == "glow", aov=(("glow", 2.2),) if k == "glow" else ()) for k, v in COL.items()}
HALOS = [cel("halo1", COL["glow"], alpha=.22), cel("halo2", COL["glow"], alpha=.08)]
MUD, MUD_LIP, TRAIL, DUST = cel("mud", "#5c4333"), cel("mudlip", "#87674e"), trail_material(), dust_material()
sc.render.engine = "BLENDER_EEVEE"
sc.view_settings.view_transform = "Standard"; sc.view_settings.look = "None"
sc.eevee.taa_render_samples = 16
sc.world = bpy.data.worlds.new("Grey"); sc.world.use_nodes = True
next(n for n in sc.world.node_tree.nodes if n.type == "BACKGROUND").inputs[0].default_value = (.71, .72, .76, 1)
compositor(sc)

bm = bmesh.new(); bmesh.ops.create_grid(bm, x_segments=1, y_segments=1, size=12)
me = bpy.data.meshes.new("Ground"); bm.to_mesh(me); bm.free(); me.materials.append(cel("ground", "#e6e1d7"))
sc.collection.objects.link(bpy.data.objects.new("Ground", me))

# the approved model, unchanged: trunk, five roots, branches and nodes, halos on the glowing leaves, outlines
rig = bpy.data.objects.new("BinaryTree", None); sc.collection.objects.link(rig)
legs = build_legs()
for leg in legs:
    hull(leg).parent = leg
    leg.parent = rig
rigid = [build_root()]
for d in range(2, DEPTH + 1):
    for s in range(1 << (d - 1)):
        rigid += [build_branch(d, s), build_node(d, s, d == DEPTH)]
for o in rigid:
    o.parent = rig
    hull(o)
for s in range(1 << (DEPTH - 1)):
    for h in halo(spot(DEPTH, s), radius(DEPTH)):
        h.parent = rig

cams = {}
for name, pitch, yaw, dist, z in (("3-4 보기", 22, 0, 7.6, 1.4), ("전투 카메라", 47.5, 0, 8.6, 1.3)):
    cam = bpy.data.objects.new(name, bpy.data.cameras.new(name)); sc.collection.objects.link(cam)
    aim(cam, Vector((0, 0, z)), pitch, dist, lens=50, yaw=yaw)
    cams[name] = cam

dynamic = []
for f in ONLY or range(int(T * CYCLES * FPS)):
    t = f / FPS
    for ob in dynamic:
        me = ob.data; bpy.data.objects.remove(ob)
        if me and me.users == 0: bpy.data.meshes.remove(me)
    rig.matrix_world = ground(t) @ POSE
    for i, leg in enumerate(legs):
        leg.matrix_basis = swing(i, t)
    mud = build_mud(t)
    dynamic = [mud, build_trail(t)]
    for p, r, alpha in dust_puffs(t):
        ob = ball("Dust", 1.0, DUST)
        ob.location = p; ob.scale = (r * 1.25, r * 1.25, r * .8)
        ob.color = (*lin("#b3aa9b"), alpha)
        dynamic.append(ob)
    for name, cam in cams.items():
        sc.camera = cam
        sc.render.resolution_x, sc.render.resolution_y = 720, 540
        sc.render.filepath = os.path.join(FRAMES, name, f"{f:04d}.png")
        bpy.ops.render.render(write_still=True)
    print("[mud] frame", f)
print("[mud] wrote", FRAMES)

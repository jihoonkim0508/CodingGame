# 이진트리 몬스터 이동 애니메이션 시안: the 3차 VFX tree (depth 3) dragging itself along the floor, with stone dust.
#   blender -b --factory-startup -P drag_anim.py -- <frames dir>      then      python gif.py <frames dir> <out dir>
# Renders <frames dir>/<view>/0000.png.. for two views (3-4 보기, 전투 카메라) over two drag cycles at 20 fps; gif.py makes
# the GIFs. The model, materials, outline and bloom come from 시안/2026-11-30/이진트리 모델링 3차 VFX/원본/binary_tree_vfx.py (its
# definitions are run here, not copied).
#
# The motion (the same numbers go to the game's DefenseTreeView): period T = 1.2 s, u = frac(t / T).
#   lurch u < .3   the trunk tips forward to 14° on the front edge of its base, the front roots reach forward 18° (lifted a
#                  little), height x1.03; it barely moves (15% of the step).
#   drag  u >= .3  it slides forward the other 85% of the step while the lean eases back (a -3° overshoot near u = .8),
#                  squashing to x0.97; the front roots pull back to -8° and press down, the rear roots trail 10° and scrape.
#   always         roll ±3° alternating each step, yaw wobble ±2°; the crown follows the lean, each depth 0.05 s later.
# Stone dust: a burst at the start of each drag (7 puffs round the back of the base + 4 pebble chips with gravity) and
# scrape puffs every 0.08 s off the rear roots while it drags; grey-beige, soft-edged, lit from above, fading in about 1 s.
import bpy, bmesh, math, os, random, sys
from mathutils import Vector, Matrix

SRC = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "이진트리 모델링 3차 VFX", "원본", "binary_tree_vfx.py")
_code = open(SRC, encoding="utf-8").read()
exec(compile(_code[:_code.index("GLOW = 1.5")], SRC, "exec"))  # geometry, cel/AOV materials, hull, halo, compositor, aim
GLOW, DEPTH = 1.5, 3
FRAMES = os.path.abspath(sys.argv[sys.argv.index("--") + 1])

T, FPS, CYCLES, SPEED = 1.2, 20, 2, 1.15
DIR = Vector((-1, -.35, 0)).normalized()                 # walks left and a little toward the camera
START = Vector((1.3, .45, 0))
FACE = math.atan2(DIR.x, -DIR.y)                         # turns the model's front (-Y) to DIR
RA = Matrix.Rotation(FACE, 4, "Z")
ROOTS = ((-120, .62), (-62, .58), (12, .55), (168, .52), (95, .5))   # build_legs(): angle (front = -90°), reach
PIVOT = Vector((0, -.3, 0))                              # the front edge of the base: it tips over this


def ease(x):
    x = max(0.0, min(1.0, x))
    return x * x * (3 - 2 * x)


def phase(t):
    u = (t / T) % 1
    return u, math.floor(t / T)


def travel(t):
    u, k = phase(t)
    g = .15 * u / .3 if u < .3 else .15 + .85 * ease((u - .3) / .7)
    return SPEED * T * (k + g)


def body(t):
    """The trunk's pose in its own frame (front -Y): lean on the front edge, roll, yaw wobble, squash."""
    u, _ = phase(t)
    if u < .3:
        lean, sz = 14 * ease(u / .3), 1 + .03 * ease(u / .3)
    else:
        v = (u - .3) / .7
        lean = 14 * (1 - ease(v / .6)) if v < .6 else -3 * math.sin(math.pi * (v - .6) / .4)
        sz = 1.03 - .06 * ease(v / .2) if v < .2 else .97 + .03 * ease((v - .2) / .4)
    roll, yaw = 3 * math.sin(math.pi * t / T), 2 * math.sin(2 * math.pi * t / T + .7)
    return (Matrix.Rotation(math.radians(yaw), 4, "Z") @ Matrix.Translation(PIVOT) @ Matrix.Rotation(math.radians(lean), 4, "X")
            @ Matrix.Translation(-PIVOT) @ Matrix.Rotation(math.radians(roll), 4, "Y") @ Matrix.Diagonal((1, 1, sz, 1)))


def place(t):
    """World transform of the camera-facing frame the crown is laid out in (x across the screen, z up), at time t."""
    return Matrix.Translation(START + DIR * travel(t)) @ RA @ body(t) @ RA.inverted()


def root_swing(i, t):
    """A root leg's turn about its hip: front roots reach forward then pull back, rear roots trail as it drags."""
    u, _ = phase(t)
    deg, _ = ROOTS[i]
    a = math.radians(deg)
    front = math.sin(a) < -.3
    if front:
        sweep = 18 * ease(u / .3) if u < .3 else 18 - 26 * ease((u - .3) / .45)
        lift = 7 * ease(u / .3) if u < .3 else 7 * (1 - ease((u - .3) / .2))
        sweep *= -math.copysign(1, math.cos(a))
    else:
        sweep = 10 * math.sin(math.pi * ease((u - .3) / .7)) if u >= .3 else 0
        sweep *= math.copysign(1, math.cos(a))
        lift = 0
    out = Vector((math.cos(a), math.sin(a) * .85, 0)).normalized()
    hip = Vector((0, 0, .45)) + Vector((math.cos(a), math.sin(a) * .85, 0)) * .12
    rot = Matrix.Rotation(math.radians(sweep), 4, "Z") @ Matrix.Rotation(math.radians(-lift), 4, Vector((0, 0, 1)).cross(out))
    return Matrix.Translation(hip) @ rot @ Matrix.Translation(-hip)


# ---------------------------------------------------------------- stone dust
DUST_LIFE, PEBBLE_LIFE = 1.1, 1.0


def dust_events():
    """(birth time, kind, seed) of every puff and pebble over the clip."""
    ev = []
    for k in range(CYCLES + 1):
        tb = (k + .3) * T
        ev += [(tb + .02 * i, "puff", 100 * k + i) for i in range(7)] + [(tb, "pebble", 500 + 10 * k + i) for i in range(4)]
        ev += [((k + .32) * T + .08 * j, "scrape", 900 + 20 * k + j) for j in range(8)]
    return ev


def dust_state(tb, kind, seed, t):
    """Where a puff or pebble is at time t: (centre, radius, alpha, spin) or None when gone."""
    a = t - tb
    if a < 0:
        return None
    rng = random.Random(seed)
    base = START + DIR * travel(tb)
    if kind == "pebble":
        if a > PEBBLE_LIFE:
            return None
        ang = math.radians(rng.uniform(40, 140))                          # out of the back half of the base
        out = RA @ Vector((math.cos(ang), math.sin(ang), 0))
        p0 = base + out * .35 + Vector((0, 0, .05))
        vel = out * rng.uniform(.9, 1.5) + Vector((0, 0, rng.uniform(1.1, 1.7)))
        tf = min(a, 2 * vel.z / 5.0)                                     # lands, then stays put while it fades
        p = p0 + vel * tf + Vector((0, 0, -2.5 * tf * tf))
        p.z = max(p.z, .02)
        return p, rng.uniform(.04, .06), max(0.0, min(1.0, (PEBBLE_LIFE - a) / .3)), a * rng.uniform(8, 14)
    life = DUST_LIFE * (.75 if kind == "scrape" else 1)
    if a > life:
        return None
    f = a / life
    if kind == "scrape":   # off a rear root's tip, small
        deg, reach = ROOTS[rng.choice((2, 3, 4))]
        r = math.radians(deg)
        out = RA @ Vector((math.cos(r), math.sin(r) * .85, 0)).normalized()
        p0 = START + DIR * travel(tb) + out * reach * .9
        size, alpha = .07 + .22 * ease(f), .7
    else:
        ang = math.radians(rng.uniform(15, 165))
        out = RA @ Vector((math.cos(ang), math.sin(ang), 0))
        p0 = base + out * rng.uniform(.3, .45)
        size, alpha = .1 + .36 * ease(f), .85
    p = p0 + out * .28 * ease(f) - DIR * .12 * ease(f) + Vector((0, 0, .05 + .14 * f))
    return p, size, alpha * (1 - f) ** 1.2, 0.0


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
sc.render.engine = "BLENDER_EEVEE"
sc.view_settings.view_transform = "Standard"; sc.view_settings.look = "None"
sc.eevee.taa_render_samples = 16
sc.world = bpy.data.worlds.new("Grey"); sc.world.use_nodes = True
next(n for n in sc.world.node_tree.nodes if n.type == "BACKGROUND").inputs[0].default_value = (.71, .72, .76, 1)
compositor(sc)

ground_mat = cel("ground", "#e6e1d7")
bm = bmesh.new(); bmesh.ops.create_grid(bm, x_segments=1, y_segments=1, size=12)
me = bpy.data.meshes.new("Ground"); bm.to_mesh(me); bm.free(); me.materials.append(ground_mat)
sc.collection.objects.link(bpy.data.objects.new("Ground", me))
shadow_mat = cel("shadow", "#5a5048", alpha=.22)
bm = bmesh.new(); bmesh.ops.create_circle(bm, cap_ends=True, segments=40, radius=.55)
me = bpy.data.meshes.new("Shadow"); bm.to_mesh(me); bm.free(); me.materials.append(shadow_mat)
shadow = bpy.data.objects.new("Shadow", me); sc.collection.objects.link(shadow)

trunk = build_root()
legs = build_legs()
for i, leg in enumerate(legs):
    hull(leg).parent = leg
hull(trunk).parent = trunk
nodes = {}
for d in (2, 3):
    for s in range(1 << (d - 1)):
        ob = build_node(d, s, d == DEPTH)
        c = spot(d, s)
        ob.data.transform(Matrix.Translation(-c))
        hull(ob).parent = ob
        if d == DEPTH:
            for h in halo(Vector(), radius(d)):
                h.parent = ob
        nodes[(d, s)] = (ob, c)
DUST, PEBBLE = dust_material(), cel("pebble", "#8d867c")
cams = {}
mid = START + DIR * SPEED * T * CYCLES / 2
for name, pitch, yaw, dist, z in (("3-4 보기", 18, -28, 7.6, .95), ("전투 카메라", 47.5, 0, 9.4, 1.55)):
    cam = bpy.data.objects.new(name, bpy.data.cameras.new(name)); sc.collection.objects.link(cam)
    aim(cam, mid + Vector((0, 0, z)), pitch, dist, lens=50, yaw=yaw)
    cams[name] = cam

dynamic = []
for f in range(int(T * CYCLES * FPS)):
    t = f / FPS
    for ob in dynamic:
        me = ob.data; bpy.data.objects.remove(ob)
        if me and me.users == 0: bpy.data.meshes.remove(me)
    dynamic = []
    P = place(t)
    model = P @ RA
    trunk.matrix_world = model
    for i, leg in enumerate(legs):
        leg.matrix_world = model @ root_swing(i, t)
    shadow.matrix_world = Matrix.Translation(START + DIR * travel(t) + Vector((0, 0, .004))) @ Matrix.Diagonal((1.15, 1, 1, 1))
    lag = {1: 0.0, 2: .05, 3: .1}
    for (d, s), (ob, c) in nodes.items():
        ob.matrix_world = place(t - lag[d]) @ Matrix.Translation(c)
    for d in (2, 3):  # branches rebuilt in the posed frame, each point posed between its ends' delays
        for s in range(1 << (d - 1)):
            side = -1 if (s & 1) == 0 else 1
            c = spot(d, s)
            if d == 2:
                p0 = Vector((side * .27, 0, 1.08)); p1 = p0 + Vector((side * .4, 0, .04)); p2 = c + Vector((-side * .25, 0, -.35))
            else:
                p0 = spot(d - 1, s >> 1); p1 = p0 + Vector((side * .18, 0, .25)); p2 = c + Vector((-side * .12, 0, -.3))
            raw = bezier(p0, p1, p2, c, 26)
            pts = [place(t - lag[d - 1] - (lag[d] - lag[d - 1]) * i / 25) @ p for i, p in enumerate(raw)]
            k = .75 ** (d - 2)
            m = [tube(pts, lambda u: (.1 - .045 * u) * k, "bark", 16, wobble=.06)]
            if d == 2:
                R3 = P.to_3x3()
                m.append(leaf(pts[11] + R3 @ Vector((0, -.02, .05)), R3 @ Vector((side * .45, -.15, 1)), .22, .09, "sprout",
                              up=R3 @ Vector((0, -1, .25))))
            br = part(f"Branch_{d}{s}", m)
            dynamic += [br, hull(br)]
    for tb, kind, seed in dust_events():
        st = dust_state(tb, kind, seed, t)
        if not st:
            continue
        p, r, alpha, spin = st
        if kind == "pebble":
            ob = ball("Pebble", r, PEBBLE, subdiv=1)
            ob.matrix_world = Matrix.Translation(p) @ Matrix.Rotation(spin, 4, Vector((1, .4, .2)).normalized())
            ob.scale = (1, .8, .65)
            h = hull(ob, .006); h.parent = ob
            dynamic += [ob, h]
            if alpha < 1:
                ob.hide_render = alpha < .5
        else:
            ob = ball("Dust", 1.0, DUST)
            ob.location = p; ob.scale = (r * 1.25, r * 1.25, r * .8)
            ob.color = (*lin("#b3aa9b"), alpha)
            dynamic.append(ob)
    for name, cam in cams.items():
        sc.camera = cam
        sc.render.resolution_x, sc.render.resolution_y = 720, 540
        sc.render.filepath = os.path.join(FRAMES, name, f"{f:04d}.png")
        bpy.ops.render.render(write_still=True)
    print("[anim] frame", f)
print("[anim] wrote", FRAMES)

# 반사병 육각 거북봇, finished draft: the 16,398-triangle game mesh (hp_turtle.py) rigged as the game's monsters are
# (one skinned mesh, rigid parts on bones) with its clips, and the reflect shield as a second skinned mesh on its own bone.
#
#   blender -b --factory-startup -P rig_turtle.py -- blend   <out.blend>          rigged model + actions, export-ready
#   blender -b --factory-startup -P rig_turtle.py -- closeup <frame_dir>          one 5 s cycle, close-up, in place
#   blender -b --factory-startup -P rig_turtle.py -- battle  <frame_dir>          the same cycle at the battle camera,
#                                                                                  walking toward the real robot
#   blender -b --factory-startup -P rig_turtle.py -- still   <png>                curled with the shield, close-up
#
# Game rule (Reflector.asset): reflectOff 3 s walking, reflectOn 2 s reflecting; it stops while reflecting.
# Clips at 60 fps: Walk (loop), Curl 0.25 s, Curled (hold), Uncurl 0.3 s. The Shield bone scales 0 -> 1 in Curl and back
# in Uncurl; in Walk it stays at 0.
import bpy, bmesh, sys, os, math, json
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import hp_turtle as HT
T = HT.T
from mathutils import Vector, Matrix

FPS = 60
SPEED = 1.2 / (1.27 / 1.55)        # Reflector speed 1.2 world units/s, in design units (robot 1.55 design = 1.27 world)
CYCLE = 1 / 3                      # walk cycle (s): 9 cycles in the 3 s walk
DUTY = 0.5                         # diagonal pairs, each foot planted half the cycle
REACH = SPEED * DUTY * CYCLE / 2   # foot travel either side of rest so planted feet don't slide
LIFT = 0.04
WALK_T, CURL_T, UNCURL_T, PERIOD = 3.0, 0.25, 0.3, 5.0
DROP = 0.22                        # the shell's rim comes down to the ground
HEAD_IN, TAIL_IN = 0.45, 0.20
SHIELD_C = Vector((0, 0.06, 0.3))

LEGS = {}
for sx in (1, -1):
    for sy in (1, -1):
        k = ('F' if sy < 0 else 'B') + ('L' if sx > 0 else 'R')
        LEGS[k] = dict(sx=sx, sy=sy, hip=Vector((sx * HT.HIP[0], sy * HT.HIP[1], HT.HIP[2])),
                       foot=Vector((sx * 0.56, sy * 0.48, 0.07)),
                       tuck=Vector((-sx * 0.14, -sy * 0.12, 0.03)), phase=0.0 if k in ('FL', 'BR') else 0.5)

BONES = [('Root', (0, 0, 0), (0, 0, 0.1), None),
         ('Body', tuple(HT.C0), (0, 0.06, 0.62), 'Root'),
         ('Head', HT.NECK[0], HT.HEAD_AT, 'Body'),
         ('Tail', (0, 0.72, 0.23), (0, 0.98, 0.18), 'Body'),
         ('Shield', tuple(SHIELD_C), (0, 0.06, 0.6), 'Root')]
for k, L in LEGS.items():
    BONES += [(f'Leg_{k}', tuple(L['hip']), tuple(L['foot']), 'Body'),
              (f'Foot_{k}', tuple(L['foot']), tuple(L['foot'] - Vector((0, 0, 0.07))), f'Leg_{k}')]


def bone_of(name):
    base = name.replace('_hull', '').split('.')[0]
    if base.startswith(('leg', 'pad')):
        rest = base[3:]
        sx = 1 if rest.startswith('1') else -1
        sy = -1 if rest.endswith('-1') else 1
        k = ('F' if sy < 0 else 'B') + ('L' if sx > 0 else 'R')
        return ('Leg_' if base.startswith('leg') else 'Foot_') + k
    if base.startswith(('head', 'visor', 'eye', 'neck')): return 'Head'
    if base.startswith('tail'): return 'Tail'
    if base.startswith(('dome', 'sspike')): return 'Shield'
    return 'Body'


def join(objs, name):
    for o in objs:
        mw = o.matrix_world.copy(); o.parent = None; o.matrix_world = mw
        g = o.vertex_groups.new(name=bone_of(o.name)); g.add(range(len(o.data.vertices)), 1.0, 'REPLACE')
    with bpy.context.temp_override(active_object=objs[0], selected_editable_objects=objs):
        bpy.ops.object.join()
    o = objs[0]; o.name = o.data.name = name
    return o


def build(with_hull=True):
    """The rig: armature 'Reflector' with the skinned 'ReflectorTurtle' and 'ReflectShield' (and the render-only outline
    'Outline', skinned the same way, when with_hull)."""
    root = HT.turtle(reflect=True)
    parts = [o for o in root.children_recursive if o.type == 'MESH']
    hulls = [o for o in parts if o.name.endswith('_hull')]
    shield = [o for o in parts if o.name.startswith(('dome', 'sspike'))]
    model = [o for o in parts if o not in hulls and o not in shield]
    tris = sum(len(p.vertices) - 2 for o in model for p in o.data.polygons)
    stris = sum(len(p.vertices) - 2 for o in shield for p in o.data.polygons)
    height = max((o.matrix_world @ v.co).z for o in model for v in o.data.vertices)
    arm = bpy.data.armatures.new('Reflector')
    ob = bpy.data.objects.new('Reflector', arm); bpy.context.scene.collection.objects.link(ob)
    bpy.context.view_layer.objects.active = ob
    bpy.ops.object.mode_set(mode='EDIT')
    for n, h, t, p in BONES:
        eb = arm.edit_bones.new(n); eb.head, eb.tail = Vector(h), Vector(t)
        eb.parent = arm.edit_bones[p] if p else None
    bpy.ops.object.mode_set(mode='OBJECT')
    meshes = [join(model, 'ReflectorTurtle'), join(shield, 'ReflectShield')]
    if with_hull:
        meshes.append(join(hulls, 'Outline'))
        T.HULLS[:] = [m for m in meshes[-1].modifiers if m.type == 'DISPLACE'][:1]
    else:
        for h in hulls: bpy.data.objects.remove(h)
    for m in meshes:
        m.parent = ob
        m.modifiers.new('Armature', 'ARMATURE').object = ob
    bpy.data.objects.remove(root)
    for pb in ob.pose.bones: pb.rotation_mode = 'QUATERNION'
    return ob, dict(tris=tris, shield=stris, height=height)


# ------------------------------------------------------------------ motion

def smooth(x):
    x = min(max(x, 0.0), 1.0)
    return x * x * (3 - 2 * x)


def Tr(x=0.0, y=0.0, z=0.0): return Matrix.Translation((x, y, z))
def about(p, M): return Tr(*p) @ M @ Tr(*(-Vector(p)))


def deltas(t, a, c, s):
    """Armature-space motion of every bone at walk time t, walk amplitude a, curl c (0..1), shield scale s."""
    u0 = (t / CYCLE) % 1
    bob = -0.01 * (0.5 + 0.5 * math.cos(4 * math.pi * u0)) * a
    roll = 1.5 * math.sin(2 * math.pi * u0) * a
    body = Tr(z=bob - DROP * c) @ about(HT.C0, Matrix.Rotation(math.radians(roll), 4, 'Y'))
    D = {'Root': Matrix.Identity(4), 'Body': body,
         'Head': body @ Tr(y=HEAD_IN * c, z=-0.02 * c), 'Tail': body @ Tr(y=-TAIL_IN * c),
         'Shield': about(SHIELD_C, Matrix.Diagonal((max(s, 1e-3),) * 3 + (1,)))}
    for k, L in LEGS.items():
        u = (u0 + L['phase']) % 1
        if u < DUTY:                                   # planted: the foot goes back (+y) under the moving body
            dy, lift = -REACH + 2 * REACH * u / DUTY, 0.0
        else:                                          # swing: forward again, lifted
            w = (u - DUTY) / (1 - DUTY)
            dy, lift = REACH - 2 * REACH * smooth(w), LIFT * math.sin(math.pi * w)
        # the leg sweeps about its root (a yaw, as a turtle rows its legs) so the foot goes dy along the body
        off = L['foot'] - L['hip']; rh = off.xy.length; beta = math.atan2(off.y, off.x)
        v = max(-0.999, min(0.999, (off.y + dy * a) / rh))
        phi = min((math.asin(v) - beta, math.pi - math.asin(v) - beta), key=lambda x: abs((x + math.pi) % (2 * math.pi) - math.pi))
        phi = (phi + math.pi) % (2 * math.pi) - math.pi
        leg = body @ Tr(*(L['tuck'] * c)) @ Tr(z=lift * a) @ about(L['hip'], Matrix.Rotation(phi, 4, 'Z'))
        D[f'Leg_{k}'] = leg
        D[f'Foot_{k}'] = leg
    return D


def cycle_state(t):
    """The game's 5 s loop: walk 3 s, then stop, curl 0.25 s, hold, uncurl in the last 0.3 s."""
    t %= PERIOD
    if t < WALK_T:
        return t, smooth(t / 0.15), 0.0, 0.0
    c = smooth((t - WALK_T) / CURL_T) if t < PERIOD - UNCURL_T else 1 - smooth((t - (PERIOD - UNCURL_T)) / UNCURL_T)
    a = 1 - smooth((t - WALK_T) / 0.12)                 # the feet settle as it stops
    return WALK_T, a, c, c


def pose(ob, D):
    rest = {b.name: b.matrix_local for b in ob.data.bones}
    par = {n: p for n, _, _, p in BONES}
    for pb in ob.pose.bones:
        n, p = pb.name, par[pb.name]
        local = (D[p].inverted() if p else Matrix.Identity(4)) @ D[n]
        pb.matrix_basis = rest[n].inverted() @ local @ rest[n]


def make_actions(ob):
    clips = {'Walk': (CYCLE, lambda t: (t, 1.0, 0.0, 0.0)),
             'Curl': (CURL_T, lambda t: (0.0, 0.0, smooth(t / CURL_T), smooth(t / CURL_T))),
             'Curled': (2.0 - CURL_T - UNCURL_T, lambda t: (0.0, 0.0, 1.0, 1.0)),
             'Uncurl': (UNCURL_T, lambda t: (0.0, 0.0, 1 - smooth(t / UNCURL_T), 1 - smooth(t / UNCURL_T)))}
    ob.animation_data_create()
    out = {}
    for name, (length, fn) in clips.items():
        act = bpy.data.actions.new(name); act.use_fake_user = True
        ob.animation_data.action = act
        n = max(1, int(round(length * FPS)))
        for f in range(n + 1):
            pose(ob, deltas(*fn(f / FPS)))
            for pb in ob.pose.bones:
                for path in ('location', 'rotation_quaternion', 'scale'): pb.keyframe_insert(path, frame=f)
        out[name] = n / FPS
    ob.animation_data.action = bpy.data.actions['Walk']
    bpy.context.scene.render.fps = FPS
    return out


# ------------------------------------------------------------------ renders

def set_line(px, zoom):
    T.set_line(px / zoom)


def closeup_cam(res=900):
    s = bpy.context.scene
    T.ortho(25, 35, (0, -0.05, 0.55), 3.3, (res, res))
    s.eevee.taa_render_samples = 24
    return res / 3.3


def check(mesh):
    """Leg, foot and neck vertices against the shell: above the rim's underside (z 0.235 in the body's frame) a vertex
    must be inside the shell (ellipsoid value < 0.95) or under the ground. Returns the worst cases per clip."""
    groups = {g.index: g.name for g in mesh.vertex_groups}
    pts = []
    for v in mesh.data.vertices:
        b = groups[max(v.groups, key=lambda g: g.weight).group]
        if b.startswith(('Leg_', 'Foot_')) or (b == 'Head' and v.co.y > -0.72):
            pts.append((b, v.co.copy()))
    clips = {'Walk': [(t / FPS, 1.0, 0.0, 0.0) for t in range(int(CYCLE * FPS) + 1)],
             'Curl/Uncurl': [(0.0, 0.0, smooth(i / 15), smooth(i / 15)) for i in range(16)],
             'Stop': [(WALK_T, 1 - smooth(i / 8), 0.0, 0.0) for i in range(9)]}
    out = {}
    for name, states in clips.items():
        bad, worst = 0, 0.0
        for st in states:
            D = deltas(*st); Binv = D['Body'].inverted()
            for b, co in pts:
                w = D[b] @ co
                if w.z < 0: continue
                pb = Binv @ w
                if pb.z < 0.235: continue
                e = sum(((pb[i] - HT.C0[i]) / HT.R0[i]) ** 2 for i in range(3))
                if e >= 0.95: bad += 1; worst = max(worst, e); out.setdefault('who', set()).add(b)
        out[name] = (bad, round(worst, 3))
    return out


args = sys.argv[sys.argv.index('--') + 1:]
mode, out = args[0], args[1]

if mode == 'blend':
    T.reset()
    ob, info = build(with_hull=False)
    clips = make_actions(ob)
    pose(ob, deltas(0, 0, 0, 0))
    info.update(clips=clips, speed=round(SPEED, 4), cycle=round(CYCLE, 4), reach=round(REACH, 4),
                bones=[b.name for b in ob.data.bones])
    for o in list(bpy.data.objects):
        if o.type in ('EMPTY', 'CAMERA'): bpy.data.objects.remove(o)
    bpy.ops.wm.save_as_mainfile(filepath=out, compress=True)
    json.dump(info, open(os.path.splitext(out)[0] + '.json', 'w', encoding='utf-8'), indent=1, ensure_ascii=False)
    print('INFO', json.dumps(info, ensure_ascii=False))

elif mode == 'check':
    T.reset(); ob, info = build(with_hull=False)
    print('CHECK', check(bpy.data.objects['ReflectorTurtle']), info['tris'])

elif mode == 'sheet':
    # every 2nd walk frame and the curl, from the close-up angle and from the side (orthographic)
    T.reset(); ob, info = build()
    T.begin('g', 1.0)
    T.rbox('floor', (14, 14, 0.02), (0, 0, -0.01), T.flat((240, 235, 226)), r=0.005, seg=1, outline=False)
    os.makedirs(out, exist_ok=True)
    states = [('w%02d' % f, (f / FPS, 1.0, 0.0, 0.0)) for f in range(0, int(CYCLE * FPS), 2)] +              [('c%02d' % i, (0.0, 0.0, smooth(i / 15), smooth(i / 15))) for i in range(0, 16, 3)]
    for view, (el, az) in (('q', (25, 35)), ('s', (8, 90))):
        T.ortho(el, az, (0, -0.1, 0.35), 2.4, (700, 700)); bpy.context.scene.eevee.taa_render_samples = 16
        T.set_line(2.0 / (700 / 2.4))
        for tag, st in states:
            pose(ob, deltas(*st)); bpy.context.view_layer.update()
            T.render(os.path.join(out, f'{view}_{tag}.png'))

elif mode == 'closeup' or mode == 'still':
    T.reset()
    ob, info = build()
    T.begin('g', 1.0); T.blob('blob', 0.7, 0.7)
    # the ground, in the sheet's background colour: as the road does in the game, it hides what sinks below it
    T.rbox('floor', (14, 14, 0.02), (0, 0, -0.01), T.flat((240, 235, 226)), r=0.005, seg=1, outline=False)
    zoom = closeup_cam()
    set_line(2.0, zoom)
    if mode == 'still':
        pose(ob, deltas(0, 0, 1, 1)); bpy.context.view_layer.update()
        T.render(out)
    else:
        os.makedirs(out, exist_ok=True)
        n = int(PERIOD * 20)                              # 20 fps GIF
        for f in range(n):
            pose(ob, deltas(*cycle_state(f / 20))); bpy.context.view_layer.update()
            T.render(os.path.join(out, f'{f:03d}.png'))

elif mode == 'battle':
    K = 1.27 / 1.55; dist = 32.9 / K
    s = T.reset()
    T.set_sun((0.287, -0.497, 0.819))
    T.begin('desk', 1.0)
    T.rbox('edge', (23, 7, 0.6), (0, 0.6, -0.32), T.flat((196, 136, 80)), r=0.05, seg=1, outline=False)
    T.rbox('wood', (23, 7, 0.04), (0, 0.6, -0.02), T.flat((226, 166, 100)), r=0.01, seg=1, outline=False)
    T.rbox('road', (23, 2.8, 0.02), (0, 0.0, 0.01), T.flat((250, 236, 200)), r=0.005, seg=1, outline=False)
    T.real_robot('melee', at=(-3.4, 0.3, 0), yaw=-20, name='robot')
    robot_hulls = list(T.HULLS)
    ob, info = build()
    T.HULLS[:] = robot_hulls + T.HULLS
    T.begin('g', 1.0); blob = T.blob('blob', 0.7, 0.7)
    cam = s.camera; cam.data.type = 'PERSP'; cam.data.sensor_fit = 'VERTICAL'; cam.data.angle_y = math.radians(19)
    cam.data.clip_end = 500
    fwd = Vector((0, math.cos(math.radians(47.5)), -math.sin(math.radians(47.5))))
    cam.location = Vector((0.2, 0.2, 0.4)) - fwd * dist
    cam.rotation_mode = 'QUATERNION'; cam.rotation_quaternion = fwd.to_track_quat('-Z', 'Y')
    s.render.resolution_x, s.render.resolution_y = 1920, 1080
    s.eevee.taa_render_samples = 24
    T.set_line(1.8 * dist * 2 * math.tan(math.radians(9.5)) / 1080)
    # walking left along the road toward the robot (front -y turned to -x), stopping where the walk ends
    ob.rotation_euler = (0, 0, math.radians(-90))
    x0 = -1.0 + SPEED * WALK_T
    os.makedirs(out, exist_ok=True)
    n = int(PERIOD * 20)
    for f in range(n):
        t = f / 20
        ob.location = (x0 - SPEED * min(t % PERIOD, WALK_T), 0, 0)
        blob.parent = None; blob.location = ob.location
        pose(ob, deltas(*cycle_state(t))); bpy.context.view_layer.update()
        T.render(os.path.join(out, f'{f:03d}.png'))

# 반사병(Reflector) spiked remodel drafts: three original S.F. spike-armoured bodies, each with an optional reflect-phase
# shield (a translucent warm dome with radial spikes, nothing else). Reuses the round-3 toon kit (cel bands + navy hull).
#   blender -b --factory-startup -P reflector_drafts.py -- views  <out_dir>   close-ups + stats.json
#   blender -b --factory-startup -P reflector_drafts.py -- battle <out_dir>   all six beside the real robot, battle camera
# Design units: the real robot stands 1.55 tall; front faces -y.
import bpy, bmesh, sys, os, math, json
KIT = 'C:/Dev/CodingGame/시안/2026-11-25/2스테이지 몬스터 3차 초안/일반/원본'
sys.path.insert(0, KIT)
import toon as T
from models import slits
from mathutils import Vector
from bpy_extras.object_utils import world_to_camera_view

WHITE, LGREY, MGREY, CHAR = (246, 246, 246), (174, 174, 174), (108, 108, 108), (33, 33, 33)
AMBER = (255, 150, 30)          # the one warm accent (clear of the robots' blue / green / lilac)
EYE = (255, 236, 170)
TAN = (255, 196, 120)           # the shield's warm tan
SPIKE = (240, 160, 70)          # its spikes, a step deeper so they hold on the cream road


# ------------------------------------------------------------------ parts

def spike(name, base, d, L, r, mat, seg=8, outline=True, sink=0.03, cap=True):
    """A cone from base along d (sunk a little into the surface), apex at the tip."""
    d = Vector(d).normalized(); b = Vector(base) - d * sink
    bm = bmesh.new()
    ring = [bm.verts.new(Vector((math.cos(2 * math.pi * k / seg), math.sin(2 * math.pi * k / seg), 0)) * r * T.SC
                         - Vector((0, 0, L * T.SC / 2))) for k in range(seg)]
    tip = bm.verts.new((0, 0, L * T.SC / 2))
    for k in range(seg): bm.faces.new((ring[k], ring[(k + 1) % seg], tip))
    if cap: bm.faces.new(ring[::-1])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    return T._obj(name, bm, mat, b + d * L / 2, quat=Vector((0, 0, 1)).rotation_difference(d), kind='smooth', outline=outline)


def ell_pt(c, r, lat, lon):
    """Point and outward normal on an ellipsoid (lon 0 = front -y, lat 90 = top)."""
    la, lo = math.radians(lat), math.radians(lon)
    u = Vector((math.cos(la) * math.sin(lo), -math.cos(la) * math.cos(lo), math.sin(la)))
    p = Vector(c) + Vector((u.x * r[0], u.y * r[1], u.z * r[2]))
    n = Vector((u.x / r[0], u.y / r[1], u.z / r[2])).normalized()
    return p, n


def shield_mat(edge=0.8, core=0.16, name='shield', rgb=TAN):
    """Translucent warm tan: thin in the middle, denser at the rim (a soap-bubble read), flat colour, no bloom."""
    m = bpy.data.materials.new(name); m.use_nodes = True; m.surface_render_method = 'BLENDED'
    m.use_backface_culling = True
    nt = m.node_tree; N = nt.nodes; L = nt.links; N.clear()
    out = N.new('ShaderNodeOutputMaterial'); lw = N.new('ShaderNodeLayerWeight'); lw.inputs[0].default_value = 0.35
    mr = N.new('ShaderNodeMapRange'); mr.inputs['To Min'].default_value = core; mr.inputs['To Max'].default_value = edge
    L.new(lw.outputs['Facing'], mr.inputs['Value'])
    tr = N.new('ShaderNodeBsdfTransparent'); em = N.new('ShaderNodeEmission'); em.inputs[0].default_value = (*T.lin3(rgb), 1)
    mx = N.new('ShaderNodeMixShader')
    L.new(mr.outputs['Result'], mx.inputs[0]); L.new(tr.outputs[0], mx.inputs[1]); L.new(em.outputs[0], mx.inputs[2])
    L.new(mx.outputs[0], out.inputs[0])
    return m


def shield(c, R, rings, faceted=False):
    """The reflect-phase shield: a dome around the body cut at the ground, and rings of radial spikes.
    rings: (lat, count, length, radius, lon offset)."""
    dome_m, spike_m = shield_mat(), shield_mat(0.95, 0.7, 'shieldspike', SPIKE)
    c = Vector(c)
    if faceted:
        bm = bmesh.new(); bmesh.ops.create_icosphere(bm, subdivisions=2, radius=R * T.SC)
        bmesh.ops.bisect_plane(bm, geom=bm.verts[:] + bm.edges[:] + bm.faces[:], plane_co=(0, 0, -c.z * T.SC),
                               plane_no=(0, 0, 1), clear_inner=True)
        ob = T._obj('dome', bm, dome_m, c, kind='smooth', outline=False)
        for p in ob.data.polygons: p.use_smooth = False
    else:
        T.shell('dome', R, c, dome_m, lat=(math.degrees(math.asin(-c.z / R)), 90), thick=0, seg=(24, 12), outline=False,
                kind='smooth')
    for i, (lat, n, L, r, off) in enumerate(rings):
        for k in range(n):
            p, d = ell_pt(c, (R, R, R), lat, off + 360 * k / n)
            spike(f'sspike{i}_{k}', p, d, L, r, spike_m, seg=8, outline=False, sink=0.0, cap=False)


# ------------------------------------------------------------------ 1  가시 구체: a crouched armadillo-bot under a spiked dome

def opt1(sc=1.15, at=(0, 0, 0), yaw=0.0, reflect=False):
    T.begin('opt1', sc, at, yaw)
    W, G, M, C, A = T.toon(WHITE), T.toon(LGREY), T.toon(MGREY), T.toon(CHAR), T.toon(AMBER)
    c, r = (0, 0.04, 0.36), (0.62, 0.67, 0.59)
    T.shell('dome', 1.0, c, W, lat=(-12, 90), thick=0.04, scale=r, seg=(18, 9))
    T.shell('belly', 1.0, c, M, lat=(-90, -8), thick=0, scale=(0.56, 0.6, 0.33), seg=(10, 4))
    T.lathe('rim', [(0.6, 0.20), (0.635, 0.25), (0.635, 0.29), (0.6, 0.33)], A, seg=20, loc=(0, 0.04, 0), sy=1.08)
    # head peeking out under the dome's front, visor slit
    T.rbox('head', (0.46, 0.3, 0.27), (0, -0.62, 0.27), C, r=0.08)
    T.rbox('visor', (0.38, 0.06, 0.09), (0, -0.78, 0.29), A, r=0.025)
    slits('eye', (0, -0.81, 0.29), (0, 0, 0), 0.09, 0.0, w=0.09, h=0.028, slant=0.02, recess=False)
    for sx in (1, -1):
        for sy in (1, -1):
            T.tube(f'leg{sx}{sy}', (sx * 0.36, sy * 0.3, 0.24), (sx * 0.45, sy * 0.36, 0.06), 0.07, C)
            T.rbox(f'foot{sx}{sy}', (0.17, 0.2, 0.08), (sx * 0.46, sy * 0.36 - 0.02, 0.04), G, r=0.03)
    # charcoal metal spikes in rows, bigger toward the crown
    for lat, n, L, rr, off in ((12, 12, 0.19, 0.06, 0), (32, 11, 0.22, 0.062, 16), (52, 8, 0.25, 0.066, 0), (72, 4, 0.27, 0.07, 45)):
        for k in range(n):
            lon = off + 360 * k / n
            if lat in (12, 32) and abs(((lon + 180) % 360) - 180) < 40: continue   # keep the face clear
            p, d = ell_pt(c, r, lat, lon)
            spike(f'sp{lat}_{k}', p, d, L, rr, C, seg=10)
    p, d = ell_pt(c, r, 90, 0); spike('crown', p, d, 0.3, 0.08, C)
    if reflect: shield((0, 0.04, 0.36), 1.12, [(8, 12, 0.34, 0.07, 15), (48, 6, 0.3, 0.065, 45)])
    return T.ROOT


# ------------------------------------------------------------------ 2  가시 갑주병: an upright armoured biped, spiked shoulders and back

def opt2(sc=0.9, at=(0, 0, 0), yaw=0.0, reflect=False):
    T.begin('opt2', sc, at, yaw)
    W, G, M, C, A = T.toon(WHITE), T.toon(LGREY), T.toon(MGREY), T.toon(CHAR), T.toon(AMBER)
    for s in (1, -1):
        T.tube(f'thigh{s}', (s * 0.2, 0.02, 0.5), (s * 0.23, 0.0, 0.14), 0.09, C)
        T.rbox(f'shin{s}', (0.2, 0.24, 0.26), (s * 0.23, -0.01, 0.22), W, r=0.06)
        T.rbox(f'foot{s}', (0.22, 0.34, 0.1), (s * 0.23, -0.05, 0.05), G, r=0.04)
    tc, tr = (0, 0.02, 0.8), (0.46, 0.4, 0.42)
    T.shell('torso', 1.0, tc, W, lat=(-90, 90), thick=0, scale=tr, seg=(14, 7))
    T.shell('chest', 1.0, tc, M, lat=(-55, 25), lon=(-48, 48), thick=0.03, scale=(0.48, 0.42, 0.44), seg=(8, 5))
    T.rbox('core', (0.16, 0.04, 0.12), (0, -0.425, 0.8), A, r=0.03)
    # helmet head with an amber visor
    T.shell('helm', 1.0, (0, -0.04, 1.27), W, lat=(-90, 90), thick=0, scale=(0.24, 0.24, 0.22), seg=(12, 6))
    T.rbox('visor', (0.32, 0.08, 0.08), (0, -0.25, 1.26), A, r=0.025, rot=(-12, 0, 0))
    slits('eye', (0, -0.29, 1.265), (-12, 0, 0), 0.075, 0.0, w=0.075, h=0.024, slant=0.018, recess=False)
    spike('helmspike', (0, -0.02, 1.47), (0, 0.15, 1), 0.2, 0.06, G)
    for s in (1, -1):
        # pauldron with three big spikes
        pc = (s * 0.48, 0.02, 1.02)
        T.shell(f'paul{s}', 1.0, pc, W, lat=(-20, 90), thick=0.03, scale=(0.25, 0.25, 0.2), seg=(10, 5))
        for i, (lat, lon) in enumerate(((70, 0), (25, -45), (25, 45))):
            p, d = ell_pt(pc, (0.25, 0.25, 0.2), lat, s * 90 + lon)
            spike(f'pspike{s}{i}', p, d, 0.26 if i == 0 else 0.2, 0.065, G)
        T.tube(f'arm{s}', (s * 0.5, 0.02, 0.92), (s * 0.58, -0.06, 0.62), 0.065, C)
        T.rbox(f'bracer{s}', (0.2, 0.2, 0.26), (s * 0.6, -0.08, 0.52), W, r=0.05)
        for i, z in enumerate((0.6, 0.47)):
            spike(f'bspike{s}{i}', (s * 0.68, -0.08, z), (s, 0, 0.2), 0.16, 0.05, G)
        T.shell(f'fist{s}', 1.0, (s * 0.6, -0.1, 0.36), G, lat=(-90, 90), thick=0, scale=(0.09, 0.09, 0.09), seg=(8, 4))
    # back: three rows of light-grey ceramic spikes swept slightly up
    for lat, n, L in ((50, 3, 0.26), (15, 4, 0.3), (-20, 3, 0.24)):
        for k in range(n):
            lon = 180 + (k - (n - 1) / 2) * 34
            p, d = ell_pt(tc, tr, lat, lon)
            spike(f'back{lat}_{k}', p, d + Vector((0, 0, 0.25)), L, 0.065, G)
    if reflect: shield((0, 0.02, 0.66), 1.05, [(18, 10, 0.34, 0.07, 18), (55, 5, 0.3, 0.065, 0)], faceted=True)
    return T.ROOT


# ------------------------------------------------------------------ 3  육각 거북봇: a low tortoise-bot, a hex-plated shell, a spike per plate

def opt3(sc=1.0, at=(0, 0, 0), yaw=0.0, reflect=False):
    T.begin('opt3', sc, at, yaw)
    W, G, M, C, A = T.toon(WHITE), T.toon(LGREY), T.toon(MGREY), T.toon(CHAR), T.toon(AMBER)
    c, r = (0, 0.06, 0.32), (0.66, 0.76, 0.5)
    T.shell('shell', 1.0, c, W, lat=(-6, 90), thick=0.05, scale=r, seg=(14, 7))
    T.shell('belly', 1.0, c, M, lat=(-90, -4), thick=0, scale=(0.6, 0.7, 0.24), seg=(10, 4))
    T.lathe('rim', [(0.67, 0.25), (0.695, 0.29), (0.67, 0.33)], A, seg=20, loc=(0, 0.06, 0), sy=1.14)
    # wedge head with visor
    T.chunk('head', [(sx * 0.21, y, z) for sx in (1, -1) for y, z in ((-0.15, -0.17), (-0.15, 0.19), (0.15, -0.2),
                                                                        (0.15, 0.17))] + [(0, -0.17, 0.08)],
            (0, -0.86, 0.3), W, r=0.035)
    T.rbox('visor', (0.38, 0.07, 0.09), (0, -1.025, 0.33), A, r=0.025, rot=(-15, 0, 0))
    slits('eye', (0, -1.06, 0.335), (-15, 0, 0), 0.09, 0.0, w=0.09, h=0.028, slant=0.02, recess=False)
    T.tube('neck', (0, -0.6, 0.27), (0, -0.74, 0.28), 0.12, C)
    for sx in (1, -1):
        for sy in (1, -1):
            T.tube(f'leg{sx}{sy}', (sx * 0.48, sy * 0.42, 0.24), (sx * 0.56, sy * 0.48, 0.07), 0.1, C)
            T.tube(f'pad{sx}{sy}', (sx * 0.56, sy * 0.48, 0.0), (sx * 0.56, sy * 0.48, 0.08), 0.13, G, bevel=0.02)
    spike('tail', (0, 0.8, 0.22), (0, 1, -0.2), 0.22, 0.07, C)
    # hex plates, each carrying a hexagonal metal spike
    plates = [(90, 0, 0.22, 0.36)] + [(56, 60 * k + 30, 0.17, 0.27) for k in range(6)] + \
             [(24, 36 * k, 0.15, 0.22) for k in range(10)]
    for i, (lat, lon, pr, L) in enumerate(plates):
        if lat == 24 and abs(((lon + 180) % 360) - 180) < 20: continue
        p, d = ell_pt(c, r, lat, lon)
        q = Vector((0, 0, 1)).rotation_difference(d)
        bm = bmesh.new()
        bmesh.ops.create_cone(bm, cap_ends=True, segments=6, radius1=pr * T.SC, radius2=pr * 0.9 * T.SC, depth=0.05 * T.SC)
        T._obj(f'plate{i}', bm, G, p + d * 0.0, quat=q, kind='hard')
        spike(f'hspike{i}', p + d * 0.02, d, L, pr * 0.45, M, seg=6)
    if reflect: shield((0, 0.06, 0.3), 1.2, [(10, 16, 0.28, 0.065, 0), (52, 8, 0.26, 0.06, 22)])
    return T.ROOT


OPTS = {'1': opt1, '2': opt2, '3': opt3}


def base_tris(root):
    """Triangles of the modelled mesh before the render-only dressing (bevels), without hulls, blob or shield."""
    n = 0
    for o in root.children_recursive:
        if o.type == 'MESH' and not o.name.endswith('_hull') and 'blob' not in o.name and not o.name.startswith(('dome', 'sspike')):
            n += sum(len(p.vertices) - 2 for p in o.data.polygons)
    return n


def parts(root):
    return [o for o in root.children_recursive if o.type in ('MESH', 'FONT') and 'blob' not in o.name]


def bounds(root):
    pts = [o.matrix_world @ Vector(c) for o in parts(root) for c in o.bound_box]
    return (Vector([min(p[i] for p in pts) for i in range(3)]), Vector([max(p[i] for p in pts) for i in range(3)]))


def build(key, refl, **kw):
    if key == 'robot': return T.real_robot('melee', **kw)
    root = OPTS[key](reflect=refl, **kw)
    T.blob('blob', 0.7, 0.7)
    return root


args = sys.argv[sys.argv.index('--') + 1:]
mode, out = args[0], args[1]
os.makedirs(out, exist_ok=True)
BIG, CMP = 560, 200

if mode == 'views':
    stats = {}
    for key in ['robot', *OPTS]:
        for refl in ((False,) if key == 'robot' else (False, True)):
            tag = f'{key}_{"r" if refl else "n"}'
            T.reset(); root = build(key, refl); bpy.context.view_layer.update()
            lo, hi = bounds(root); c = (lo + hi) / 2; size = max(hi.x - lo.x, hi.y - lo.y, hi.z - lo.z) * 1.35
            stats[tag] = {'base_tris': base_tris(root), 'render_tris': T.tris(root), 'height': hi.z}
            for view, zoom in (('big', BIG), ('cmp', CMP)):
                T.set_line((2.4 if view == 'big' else 1.8) / zoom)
                T.ortho(25, 35, c, size, (int(size * zoom),) * 2)
                T.render(os.path.join(out, f'{tag}_{view}.png'))
            print('TRIS', tag, stats[tag])
    json.dump(stats, open(os.path.join(out, 'stats.json'), 'w'), indent=1)

elif mode == 'battle':
    K = 1.27 / 1.55                        # the in-game robot stands about 1.27 units tall: design to game units
    dist = 32.9 / K
    s = T.reset()
    T.set_sun((0.287, -0.497, 0.819))      # the battle light, as in the round-3 battle shot
    T.begin('desk', 1.0)
    T.rbox('edge', (23, 7, 0.6), (0, 0.6, -0.32), T.flat((196, 136, 80)), r=0.05, seg=1, outline=False)
    T.rbox('wood', (23, 7, 0.04), (0, 0.6, -0.02), T.flat((226, 166, 100)), r=0.01, seg=1, outline=False)
    T.rbox('road', (23, 2.8, 0.02), (0, 0.0, 0.01), T.flat((250, 236, 200)), r=0.005, seg=1, outline=False)
    spots = {'robot': build('robot', False, at=(-8.4, 0.3, 0), yaw=-20, name='robot')}
    x = -5.6
    for key in OPTS:
        for refl in (False, True):
            spots[f'{key}_{"r" if refl else "n"}'] = build(key, refl, at=(x, 0, 0), yaw=30)
            x += 2.6
    cam = s.camera; cam.data.type = 'PERSP'; cam.data.sensor_fit = 'VERTICAL'; cam.data.angle_y = math.radians(19)
    cam.data.clip_end = 500
    look = Vector((-1.2, 0.2, 0.4))
    fwd = Vector((0, math.cos(math.radians(47.5)), -math.sin(math.radians(47.5))))
    cam.location = look - fwd * dist
    cam.rotation_mode = 'QUATERNION'; cam.rotation_quaternion = fwd.to_track_quat('-Z', 'Y')
    s.render.resolution_x, s.render.resolution_y = 1920, 1080
    T.set_line(1.8 * dist * 2 * math.tan(math.radians(9.5)) / 1080)
    bpy.context.view_layer.update()
    marks = {}
    for k, root in spots.items():
        xs, ys = [], []
        for o in parts(root):
            if o.name.endswith('_hull'): continue
            for v in o.data.vertices:
                p = world_to_camera_view(s, cam, o.matrix_world @ v.co)
                xs.append(p.x * 1920); ys.append((1 - p.y) * 1080)
        marks[k] = {'top': min(ys), 'bottom': max(ys), 'left': min(xs), 'right': max(xs), 'px': max(ys) - min(ys)}
    json.dump(marks, open(os.path.join(out, 'battle.json'), 'w'), indent=1)
    T.render(os.path.join(out, 'battle.png'))

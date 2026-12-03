# 반사병 시안 3 (육각 거북봇) as the game mesh: every triangle here is modelled geometry (no modifiers, no render-only
# subdivision), so the count printed is the count that would be exported. The navy outline hull is a render stand-in
# for the CharacterSurface shader's outline and is not part of the mesh.
#   blender -b --factory-startup -P hp_turtle.py -- views  <render_dir> <blend_out>   close-up, wireframe, stats.json, .blend
#   blender -b --factory-startup -P hp_turtle.py -- battle <render_dir>               beside the real robot, battle camera
# Design units: the real robot stands 1.55 tall; front faces -y. Shape, colours and proportions follow the draft
# (Art~/ReflectorSpikes/reflector_drafts.py opt3).
import bpy, bmesh, sys, os, math, json
sys.path.insert(0, 'C:/Dev/CodingGame/시안/2026-11-25/2스테이지 몬스터 3차 초안/일반/원본')
import toon as T
from mathutils import Vector, Matrix, Euler
from bpy_extras.object_utils import world_to_camera_view

WHITE, LGREY, MGREY, CHAR = (246, 246, 246), (174, 174, 174), (108, 108, 108), (33, 33, 33)
AMBER, EYE = (255, 150, 30), (255, 236, 170)
TAN, SPIKE = (255, 196, 120), (240, 160, 70)
C0, R0 = Vector((0, 0.06, 0.32)), Vector((0.66, 0.76, 0.5))     # the shell ellipsoid
HEAD_AT = (0, -0.91, 0.26)                                        # head centre, just in front of the rim
NECK = ((0, -0.32, 0.10), (0, -0.84, 0.15))                       # under the belly -> into the head's back
HIP = (0.28, 0.24, 0.17)                                          # leg roots inside the belly, under the rim
PLATE_H = 0.03                                                    # plate top above the shell


def mk(name, bm, mat, sharp=None, outline=True, loc=(0, 0, 0)):
    """A finished part: no modifiers. sharp: edges above this angle (deg) shade hard."""
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    ob = T._obj(name, bm, mat, loc, kind='smooth', outline=outline)
    if sharp: ob.data.set_sharp_from_angle(angle=math.radians(sharp))
    return ob


def on_shell(P):
    """Radial projection of P onto the shell ellipsoid: (surface point, outward normal)."""
    u = P - C0
    s = 1 / math.sqrt(sum((u[i] / R0[i]) ** 2 for i in range(3)))
    q = u * s
    return C0 + q, Vector((q.x / R0.x ** 2, q.y / R0.y ** 2, q.z / R0.z ** 2)).normalized()


def ell_pt(lat, lon):
    la, lo = math.radians(lat), math.radians(lon)
    u = Vector((math.cos(la) * math.sin(lo), -math.cos(la) * math.cos(lo), math.sin(la)))
    return on_shell(C0 + Vector((u.x * R0.x, u.y * R0.y, u.z * R0.z)))


def hex_pt(R, s):
    """Point on a hexagon of corner radius R, perimeter parameter s in [0, 6)."""
    k = int(s) % 6; f = s - int(s)
    a, b = math.radians(60 * k), math.radians(60 * (k + 1))
    return Vector((math.cos(a), math.sin(a))) * R * (1 - f) + Vector((math.cos(b), math.sin(b))) * R * f


def in_hex(x, y, R):
    ap = R * math.cos(math.radians(30))
    return all(x * math.cos(math.radians(30 + 60 * k)) + y * math.sin(math.radians(30 + 60 * k)) <= ap for k in range(6))


def round_hex(R, delta=12, pull=0.94):
    """30-point hexagon with rounded corners: each corner becomes a 5-point arc."""
    ap = R * math.cos(math.radians(30)); pts = []
    edge = lambda th, side: ap / math.cos(th - math.radians(side))
    for k in range(6):
        a = 60 * k
        for da in (-delta, -delta / 2, 0, delta / 2, delta):
            th = math.radians(a + da)
            if da == 0: r = R * pull
            elif abs(da) == delta: r = edge(th, a + math.copysign(30, da))
            else: r = (edge(th, a + math.copysign(30, da)) * 0.4 + R * pull * 0.6)
            pts.append(Vector((math.cos(th), math.sin(th))) * r)
    return pts


def frame(d):
    q = Vector((0, 0, 1)).rotation_difference(d)
    return q @ Vector((1, 0, 0)), q @ Vector((0, 1, 0))


def loft(bm, rings, closed=True):
    for r0, r1 in zip(rings, rings[1:]):
        n = len(r0)
        for k in range(n if closed else n - 1):
            bm.faces.new((r0[k], r0[(k + 1) % n], r1[(k + 1) % n], r1[k]))


def fan(bm, ring, centre):
    c = bm.verts.new(centre)
    for k in range(len(ring)): bm.faces.new((ring[k], ring[(k + 1) % len(ring)], c))


# ------------------------------------------------------------------ parts

PLATES = [(90, 0, 0.22, 0.36)] + [(56, 60 * k + 30, 0.17, 0.27) for k in range(6)] + \
         [(24, 36 * k, 0.15, 0.22) for k in range(1, 10)]          # the front one (lon 0) is left out for the head


def plate_frames():
    out = []
    for lat, lon, pr, L in PLATES:
        p, d = ell_pt(lat, lon)
        out.append((p, d, *frame(d), pr, L))
    return out


def shell_surface(mat, plates, nu=96, nv=30):
    """The single-sided shell (lat -6..90; the rim band covers its edge, the belly its inside), with the patches under
    the plates cut away."""
    bm = bmesh.new(); grid = []
    for i in range(nv + 1):
        lat = -6 + 96 * i / nv
        if i == nv:
            grid.append([bm.verts.new(ell_pt(90, 0)[0])] * nu); continue
        grid.append([bm.verts.new(ell_pt(lat, 360 * j / nu)[0]) for j in range(nu)])
    for i in range(nv):
        for j in range(nu):
            a, b, c, d = grid[i][j], grid[i][(j + 1) % nu], grid[i + 1][(j + 1) % nu], grid[i + 1][j]
            vs = (a, b, c) if c is d else (a, b, c, d)
            centre = sum((v.co for v in vs), Vector()) / len(vs)
            hidden = False
            for p, n, t1, t2, pr, L in plates:
                v = centre - p
                if abs(v.dot(n)) < 0.08 and in_hex(v.dot(t1), v.dot(t2), pr * 0.86):
                    hidden = True; break
            if not hidden: bm.faces.new(vs)
    return mk('shell', bm, mat)


def plate(name, p, n, t1, t2, pr, mat, m=3):
    """A hex tile that follows the shell's curve: domed top, an engraved inner hex groove, a rounded chamfer, and a
    wall sunk into the shell."""
    prof = [(0.45, 0), (0.62, 0), (0.655, -0.007), (0.695, -0.007), (0.73, 0), (0.9, 0), (0.965, -0.005),
            (1.0, -0.015), (1.0, -0.045)]           # (fraction of the radius, height below the top)
    bm = bmesh.new(); rings = []
    for f, dh in prof:
        ring = []
        for j in range(6 * m):
            h = hex_pt(pr * f, j / m)
            s, sn = on_shell(p + t1 * h.x + t2 * h.y)
            ring.append(bm.verts.new(s + sn * (PLATE_H + dh)))
        rings.append(ring)
    loft(bm, rings)
    s, sn = on_shell(p)
    fan(bm, rings[0], s + sn * PLATE_H)
    return mk(name, bm, mat, sharp=40)


def hex_spike(name, base, d, L, r, mat, collar=True, sink=0.0):
    """A hexagonal spike with rounded edges (30 sides) on a chamfered hex collar."""
    t1, t2 = frame(d); prof = round_hex(r)
    bm = bmesh.new(); rings = []
    pt = lambda v, z, k=1.0: base + t1 * v.x * k + t2 * v.y * k + d * z
    if collar:
        for k, z in ((1.25, -0.03), (1.25, 0.012), (1.18, 0.024), (1.0, 0.026)):
            rings.append([bm.verts.new(pt(v, z, k)) for v in prof])
        z0 = 0.026
    else:
        rings.append([bm.verts.new(pt(v, -sink)) for v in prof]); z0 = -sink
    loft(bm, rings)
    tip = bm.verts.new(base + d * L)
    for k in range(len(prof)): bm.faces.new((rings[-1][k], rings[-1][(k + 1) % len(prof)], tip))
    return mk(name, bm, mat, sharp=30)


def lathe(name, prof, mat, seg, centre=(0, 0, 0), sy=1.0, cap_top=False, sharp=None):
    """Surface of revolution (radius, z) bottom first, open unless cap_top."""
    bm = bmesh.new(); rings = []
    for r, z in prof:
        rings.append([bm.verts.new(Vector(centre) + Vector((r * math.sin(2 * math.pi * k / seg),
                                                            -r * math.cos(2 * math.pi * k / seg) * sy, z)))
                      for k in range(seg)])
    loft(bm, rings)
    if cap_top: fan(bm, rings[-1], Vector(centre) + Vector((0, 0, prof[-1][1])))
    return mk(name, bm, mat, sharp=sharp)


def limb(name, p0, p1, prof, mat, seg):
    """A lathe along p0->p1: prof is (radius, t along the axis)."""
    p0, p1 = Vector(p0), Vector(p1); d = (p1 - p0).normalized(); t1, t2 = frame(d)
    bm = bmesh.new(); rings = []
    for r, t in prof:
        c = p0 + (p1 - p0) * t
        rings.append([bm.verts.new(c + (t1 * math.cos(2 * math.pi * k / seg) + t2 * math.sin(2 * math.pi * k / seg)) * r)
                      for k in range(seg)])
    loft(bm, rings)
    return mk(name, bm, mat)


def rounded_hull(name, pts, loc, mat, r, seg=3, rot=None, outline=True):
    bm = bmesh.new()
    for p in pts: bm.verts.new(Vector(p))
    bmesh.ops.convex_hull(bm, input=bm.verts[:])
    for v in [v for v in bm.verts if not v.link_faces]: bm.verts.remove(v)
    bmesh.ops.dissolve_limit(bm, angle_limit=0.02, verts=bm.verts[:], edges=bm.edges[:])
    bmesh.ops.bevel(bm, geom=bm.edges[:], offset=r, segments=seg, profile=0.5, affect='EDGES', clamp_overlap=True)
    bmesh.ops.triangulate(bm, faces=[f for f in bm.faces if len(f.verts) > 4])
    M = Matrix.Translation(Vector(loc)) @ (Euler([math.radians(a) for a in rot]).to_matrix().to_4x4() if rot else Matrix())
    bmesh.ops.transform(bm, matrix=M, verts=bm.verts[:])
    return mk(name, bm, mat, sharp=40, outline=outline)


def box_pts(sx, sy, sz):
    return [(x * sx / 2, y * sy / 2, z * sz / 2) for x in (1, -1) for y in (1, -1) for z in (1, -1)]


def eye_slits(origin, rot, x, w=0.09, h=0.028, slant=0.02, depth=0.012):
    """The draft's two slanted self-lit slits on the visor, as plain prisms."""
    R = Euler([math.radians(a) for a in rot]).to_matrix()
    for s in (-1, 1):
        q = [(s * (x + w / 2), slant / 2 + h / 2), (s * (x - w / 2), -slant / 2 + h / 2),
             (s * (x - w / 2), -slant / 2 - h / 2), (s * (x + w / 2) * 0.96, slant / 2 - h / 2)]
        bm = bmesh.new()
        f = bm.faces.new([bm.verts.new(Vector(origin) + R @ Vector((px, -depth / 2, pz))) for px, pz in q])
        ext = bmesh.ops.extrude_face_region(bm, geom=[f])
        for v in (g for g in ext['geom'] if isinstance(g, bmesh.types.BMVert)): v.co += R @ Vector((0, depth, 0))
        bmesh.ops.triangulate(bm, faces=bm.faces[:])
        # the back face sits inside the visor: drop it
        back = max(bm.faces, key=lambda f: (R.transposed() @ f.calc_center_median()).y)
        bm.faces.remove(back)
        mk(f'eye{s}', bm, T.flat(EYE), outline=False)


def turtle(at=(0, 0, 0), yaw=0.0, reflect=False):
    T.begin('turtle', 1.0, at, yaw)
    W, G, M, C, A = T.toon(WHITE), T.toon(LGREY), T.toon(MGREY), T.toon(CHAR), T.toon(AMBER)
    pf = plate_frames()
    shell_surface(W, pf)
    # belly: only its lower half shows, from low angles between the legs
    bm = bmesh.new(); nu, nv = 40, 6; grid = []
    for i in range(nv + 1):
        la = math.radians(-90 + 86 * i / nv)
        if i == 0: grid.append([bm.verts.new(C0 + Vector((0, 0, -0.24)))] * nu); continue
        grid.append([bm.verts.new(C0 + Vector((math.cos(la) * math.sin(2 * math.pi * j / nu) * 0.6,
                                               -math.cos(la) * math.cos(2 * math.pi * j / nu) * 0.7, math.sin(la) * 0.24)))
                     for j in range(nu)])
    for i in range(nv):
        for j in range(nu):
            a, b, c, d = grid[i][j], grid[i][(j + 1) % nu], grid[i + 1][(j + 1) % nu], grid[i + 1][j]
            bm.faces.new((a, c, d) if a is b else (a, b, c, d))
    mk('belly', bm, M)
    # amber rim band: a rounded bead around the shell's edge
    bead = [(0.668 + 0.027 * math.cos(math.radians(a)), 0.29 + 0.042 * math.sin(math.radians(a))) for a in range(-90, 91, 30)]
    lathe('rim', bead, A, 88, centre=(0, 0.06, 0), sy=1.14)
    # head: the draft's wedge, edges rounded
    head = [(sx * 0.21, y, z) for sx in (1, -1) for y, z in ((-0.15, -0.17), (-0.15, 0.19), (0.15, -0.2), (0.15, 0.17))] + \
           [(0, -0.17, 0.08)]
    rounded_hull('head', head, HEAD_AT, W, 0.045, seg=4)
    rounded_hull('visor', box_pts(0.38, 0.07, 0.09), tuple(Vector(HEAD_AT) + Vector((0, -0.165, 0.03))), A, 0.028, seg=4, rot=(-15, 0, 0))
    eye_slits(tuple(Vector(HEAD_AT) + Vector((0, -0.2, 0.035))), (-15, 0, 0), 0.09)
    # the neck comes out from under the front rim (kept below it) and runs up into the back of the head
    limb('neck', NECK[0], NECK[1], [(0.1, 0), (0.1, 0.6), (0.1, 0.85), (0.106, 1.0)], C, 28)
    for sx in (1, -1):
        for sy in (1, -1):
            top, foot = Vector((sx * HIP[0], sy * HIP[1], HIP[2])), Vector((sx * 0.56, sy * 0.48, 0.07))
            limb(f'leg{sx}{sy}', top, foot, [(0.1, 0), (0.1, 0.55), (0.097, 0.8), (0.104, 0.93), (0.112, 1.03)], C, 28)
            pad = [(0.13, 0.0), (0.13, 0.05), (0.127, 0.066), (0.118, 0.076), (0.104, 0.08)]
            lathe(f'pad{sx}{sy}', pad, G, 36, centre=(sx * 0.56, sy * 0.48, 0), cap_top=True)
    hex_spike('tail', Vector((0, 0.78, 0.225)), Vector((0, 1, -0.2)).normalized(), 0.22, 0.07, C, collar=False, sink=0.03)
    for i, (p, n, t1, t2, pr, L) in enumerate(pf):
        plate(f'plate{i}', p, n, t1, t2, pr, G)
        s, sn = on_shell(p)
        hex_spike(f'spike{i}', s + sn * PLATE_H, sn, L - 0.04, pr * 0.45, M)
    if reflect: shield(Vector((0, 0.06, 0.3)), 1.2, [(10, 16, 0.28, 0.065, 0), (52, 8, 0.26, 0.06, 22)])
    return T.ROOT


def shield_mat(edge, core, name, rgb):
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


def shield(c, R, rings):
    """The same reflect shield as the draft: a dome cut at the ground, rings of radial spikes (open at the base)."""
    dm, sm = shield_mat(0.8, 0.16, 'shield', TAN), shield_mat(0.95, 0.7, 'shieldspike', SPIKE)
    lat0 = math.degrees(math.asin(-c.z / R)); nu, nv = 64, 24
    bm = bmesh.new(); grid = []
    for i in range(nv + 1):
        la = math.radians(lat0 + (90 - lat0) * i / nv)
        if i == nv: grid.append([bm.verts.new(c + Vector((0, 0, R)))] * nu); continue
        grid.append([bm.verts.new(c + Vector((math.cos(la) * math.sin(2 * math.pi * j / nu), -math.cos(la) * math.cos(2 * math.pi * j / nu),
                                              math.sin(la))) * R) for j in range(nu)])
    for i in range(nv):
        for j in range(nu):
            a, b, cc, d = grid[i][j], grid[i][(j + 1) % nu], grid[i + 1][(j + 1) % nu], grid[i + 1][j]
            bm.faces.new((a, b, cc) if cc is d else (a, b, cc, d))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    T._obj('dome', bm, dm, (0, 0, 0), kind='smooth', outline=False)
    for i, (lat, n, L, r, off) in enumerate(rings):
        for k in range(n):
            la, lo = math.radians(lat), math.radians(off + 360 * k / n)
            d = Vector((math.cos(la) * math.sin(lo), -math.cos(la) * math.cos(lo), math.sin(la)))
            b = c + d * R; t1, t2 = frame(d); seg = 16
            bm = bmesh.new()
            ring = [bm.verts.new(b + (t1 * math.cos(2 * math.pi * q / seg) + t2 * math.sin(2 * math.pi * q / seg)) * r) for q in range(seg)]
            tip = bm.verts.new(b + d * L)
            for q in range(seg): bm.faces.new((ring[q], ring[(q + 1) % seg], tip))
            bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
            T._obj(f'sspike{i}_{k}', bm, sm, (0, 0, 0), kind='smooth', outline=False)


# ------------------------------------------------------------------ counting, renders

def meshes(root, shield_part):
    return [o for o in root.children_recursive if o.type == 'MESH' and not o.name.endswith('_hull') and 'blob' not in o.name
            and o.name.startswith(('dome', 'sspike')) == shield_part]


def tris(objs):
    dg = bpy.context.evaluated_depsgraph_get(); n = 0
    for o in objs:
        assert not o.modifiers, o.name          # nothing render-only: the counted mesh is the rendered mesh
        e = o.evaluated_get(dg); me = e.to_mesh(); n += sum(len(p.vertices) - 2 for p in me.polygons); e.to_mesh_clear()
    return n


def by_area(objs):
    areas = {}
    for o in objs:
        k = o.name.rstrip('0123456789-.').replace('_', '')
        k = {'legs': 'leg', 'eye': 'eye'}.get(k, k)
        areas[k] = areas.get(k, 0) + sum(len(p.vertices) - 2 for p in o.data.polygons)
    return areas


def wire_on():
    """Overlay every model material with its triangle edges (shader wireframe), for the wireframe sheet."""
    for m in bpy.data.materials:
        if not m.node_tree or m.name.startswith(('shield', 'blob')): continue
        N, L = m.node_tree.nodes, m.node_tree.links
        em = next((n for n in N if n.type == 'EMISSION'), None)
        if em is None or not em.inputs[0].is_linked: continue
        src = em.inputs[0].links[0].from_socket
        w = N.new('ShaderNodeWireframe'); w.use_pixel_size = True; w.inputs[0].default_value = 1.0
        mx = N.new('ShaderNodeMix'); mx.data_type = 'RGBA'
        line = (0.85, 0.85, 0.9) if 'toon(33' in m.name or 'toon(108' in m.name else (0.03, 0.06, 0.2)
        mx.inputs[7].default_value = (*line, 1)
        L.new(w.outputs[0], mx.inputs[0]); L.new(src, mx.inputs[6]); L.new(mx.outputs[2], em.inputs[0])


def bounds(objs):
    pts = [o.matrix_world @ Vector(c) for o in objs for c in o.bound_box]
    return Vector([min(p[i] for p in pts) for i in range(3)]), Vector([max(p[i] for p in pts) for i in range(3)])


if __name__ == '__main__':
    args = sys.argv[sys.argv.index('--') + 1:]
    mode, out = args[0], args[1]
    os.makedirs(out, exist_ok=True)
    BIG = 640

    if mode == 'views':
        stats = {}
        for refl in (False, True):
            T.reset(); root = turtle(reflect=refl); T.blob('blob', 0.7, 0.7); bpy.context.view_layer.update()
            objs = [o for o in root.children_recursive if o.type == 'MESH' and 'blob' not in o.name]
            lo, hi = bounds(objs); c = (lo + hi) / 2; size = max(hi.x - lo.x, hi.y - lo.y, hi.z - lo.z) * 1.12
            T.set_line(2.4 / BIG)
            T.ortho(25, 35, c, size, (int(size * BIG),) * 2)
            tag = 'r' if refl else 'n'
            T.render(os.path.join(out, f'{tag}_big.png'))
            if not refl:
                model = meshes(root, False)
                stats = {'model': tris(model), 'areas': by_area(model)}
                wire_on(); T.render(os.path.join(out, 'wire_big.png'))
                # the .blend: model parts joined into one mesh, outline hulls and the ground blob left out
                T.reset(); root = turtle(reflect=True)
                for o in list(root.children_recursive):
                    if o.name.endswith('_hull'): bpy.data.objects.remove(o)
                bpy.context.view_layer.update()
                stats['shield'] = tris(meshes(root, True))
                for part, name in ((False, 'ReflectorTurtle'), (True, 'ReflectShield')):
                    obs = meshes(root, part)
                    with bpy.context.temp_override(active_object=obs[0], selected_editable_objects=obs):
                        bpy.ops.object.join()
                    obs[0].name = obs[0].data.name = name
                bpy.ops.wm.save_as_mainfile(filepath=args[2], compress=True)
        json.dump(stats, open(os.path.join(out, 'stats.json'), 'w'), indent=1)
        print('STATS', json.dumps(stats))

    elif mode == 'battle':
        K = 1.27 / 1.55
        dist = 32.9 / K
        s = T.reset()
        T.set_sun((0.287, -0.497, 0.819))
        T.begin('desk', 1.0)
        T.rbox('edge', (23, 7, 0.6), (0, 0.6, -0.32), T.flat((196, 136, 80)), r=0.05, seg=1, outline=False)
        T.rbox('wood', (23, 7, 0.04), (0, 0.6, -0.02), T.flat((226, 166, 100)), r=0.01, seg=1, outline=False)
        T.rbox('road', (23, 2.8, 0.02), (0, 0.0, 0.01), T.flat((250, 236, 200)), r=0.005, seg=1, outline=False)
        spots = {'robot': T.real_robot('melee', at=(-3.2, 0.3, 0), yaw=-20, name='robot')}
        for refl, x in ((False, -0.6), (True, 2.2)):
            spots['r' if refl else 'n'] = turtle(at=(x, 0, 0), yaw=30, reflect=refl); T.blob('blob', 0.7, 0.7)
        cam = s.camera; cam.data.type = 'PERSP'; cam.data.sensor_fit = 'VERTICAL'; cam.data.angle_y = math.radians(19)
        cam.data.clip_end = 500
        fwd = Vector((0, math.cos(math.radians(47.5)), -math.sin(math.radians(47.5))))
        cam.location = Vector((-0.4, 0.2, 0.4)) - fwd * dist
        cam.rotation_mode = 'QUATERNION'; cam.rotation_quaternion = fwd.to_track_quat('-Z', 'Y')
        s.render.resolution_x, s.render.resolution_y = 1920, 1080
        T.set_line(1.8 * dist * 2 * math.tan(math.radians(9.5)) / 1080)
        bpy.context.view_layer.update()
        marks = {}
        for k, root in spots.items():
            xs, ys = [], []
            for o in root.children_recursive:
                if o.type != 'MESH' or o.name.endswith('_hull') or 'blob' in o.name: continue
                for v in o.data.vertices:
                    p = world_to_camera_view(s, cam, o.matrix_world @ v.co)
                    xs.append(p.x * 1920); ys.append((1 - p.y) * 1080)
            marks[k] = {'top': min(ys), 'bottom': max(ys), 'left': min(xs), 'right': max(xs)}
        json.dump(marks, open(os.path.join(out, 'battle.json'), 'w'), indent=1)
        T.render(os.path.join(out, 'battle.png'))

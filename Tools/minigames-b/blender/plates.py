# The minigame "plates" (minigames-b): the bag's open interior and its closing lid with the zipper, the backpack seen
# from the side at five fill levels (it sags and bulges with what is packed), the phone the alerts arrive on, and the
# portable radio's body and tuning knob. Each is rendered at exactly the pixel size its uGUI rect uses (2x), so the
# screen's own live parts (cells, LCD, dial, text) sit on a real object.
#   blender -b --factory-startup -P plates.py -- <out dir> [tex=<cloth scans dir>] [save=<dir>] [bag lid zipper backpack phone radio knob]
import sys, os, math, random
import bpy, bmesh, mathutils
sys.path.insert(0, os.path.dirname(__file__))
import mgb

argv = sys.argv[sys.argv.index('--') + 1:]
OUT = argv[0]
# tex=<dir>: the Poly Haven cloth scans (<id>_diff/_rough_1k.jpg); save=<dir>: keep each plate's .blend for asset QA
OPTS = dict(a.split('=', 1) for a in argv[1:] if '=' in a)
TEX = OPTS.get('tex')
SAVE = OPTS.get('save')
WHICH = set(a for a in argv[1:] if '=' not in a) or {'bag', 'lid', 'zipper', 'backpack', 'phone', 'radio', 'knob'}
os.makedirs(OUT, exist_ok=True)
V = mathutils.Vector
TAU = 2 * math.pi


def fabric(name, color, rough=0.8, scale=260, bump=0.35, ripstop=True):
    m = mgb.mat(name, color, rough)
    nt = m.node_tree
    p = mgb.principled(m)
    p.inputs['Sheen Weight'].default_value = 0.3
    w1 = nt.nodes.new('ShaderNodeTexWave'); w1.inputs['Scale'].default_value = scale
    w2 = nt.nodes.new('ShaderNodeTexWave'); w2.inputs['Scale'].default_value = scale; w2.bands_direction = 'Y'
    mx = nt.nodes.new('ShaderNodeMath'); mx.operation = 'MULTIPLY'
    nt.links.new(w1.outputs['Fac'], mx.inputs[0]); nt.links.new(w2.outputs['Fac'], mx.inputs[1])
    h = mx.outputs[0]
    if ripstop:
        g1 = nt.nodes.new('ShaderNodeTexWave'); g1.inputs['Scale'].default_value = scale / 14; g1.wave_profile = 'SAW'
        g1.inputs['Distortion'].default_value = 0
        g2 = nt.nodes.new('ShaderNodeTexWave'); g2.inputs['Scale'].default_value = scale / 14; g2.bands_direction = 'Y'; g2.wave_profile = 'SAW'
        r1 = nt.nodes.new('ShaderNodeMath'); r1.operation = 'GREATER_THAN'; r1.inputs[1].default_value = 0.93
        r2 = nt.nodes.new('ShaderNodeMath'); r2.operation = 'GREATER_THAN'; r2.inputs[1].default_value = 0.93
        nt.links.new(g1.outputs['Fac'], r1.inputs[0]); nt.links.new(g2.outputs['Fac'], r2.inputs[0])
        mxr = nt.nodes.new('ShaderNodeMath'); mxr.operation = 'MAXIMUM'
        nt.links.new(r1.outputs[0], mxr.inputs[0]); nt.links.new(r2.outputs[0], mxr.inputs[1])
        ad = nt.nodes.new('ShaderNodeMath'); ad.operation = 'MULTIPLY_ADD'; ad.inputs[1].default_value = 0.6
        nt.links.new(mxr.outputs[0], ad.inputs[0]); nt.links.new(h, ad.inputs[2])
        h = ad.outputs[0]
    nz = nt.nodes.new('ShaderNodeTexNoise'); nz.inputs['Scale'].default_value = 6; nz.inputs['Detail'].default_value = 4
    ad2 = nt.nodes.new('ShaderNodeMath'); ad2.operation = 'MULTIPLY_ADD'; ad2.inputs[1].default_value = 2.0
    nt.links.new(nz.outputs['Fac'], ad2.inputs[0]); nt.links.new(h, ad2.inputs[2])
    b = nt.nodes.new('ShaderNodeBump'); b.inputs['Strength'].default_value = bump; b.inputs['Distance'].default_value = 0.002
    nt.links.new(ad2.outputs[0], b.inputs['Height']); nt.links.new(b.outputs['Normal'], p.inputs['Normal'])
    return m


def top_camera(width, height, px_w, px_h, z=3.0):
    sc = bpy.context.scene
    cd = bpy.data.cameras.new('Cam'); cd.type = 'ORTHO'; cd.ortho_scale = max(width, height); cd.clip_end = 20
    cam = mgb.link(bpy.data.objects.new('Cam', cd)); cam.location = (0, 0, z); sc.camera = cam
    sc.render.resolution_x = px_w; sc.render.resolution_y = px_h; sc.render.resolution_percentage = 100
    return cam


def wrinkled_plane(name, w, h, amp, seg=120, seed=1):
    ob = mgb.plane(name, w, h, subdiv=seg)
    rnd = random.Random(seed)
    waves = [(rnd.uniform(4, 14), rnd.uniform(0, TAU), rnd.uniform(-1, 1), rnd.uniform(-1, 1)) for _ in range(9)]
    for v in ob.data.vertices:
        z = 0
        for f, ph, dx, dy in waves:
            z += math.sin((v.co.x * dx + v.co.y * dy) * f + ph) * amp / len(waves) ** 0.5
        v.co.z = z
    return mgb.shade_smooth(ob)


def zipper_row(name, length, y, z, tooth=0.0075, closed=True, color=(0.08, 0.08, 0.09), metal=False):
    """Coil zipper teeth along x at (y, z), both sides interlocked when closed; the tapes either side."""
    obs = []
    me = bpy.data.meshes.new(name); bm = bmesh.new()
    n = int(length / tooth)
    for i in range(n):
        x = -length / 2 + (i + 0.5) * tooth
        side = 1 if i % 2 else -1
        off = side * (0.0018 if closed else 0.006)
        bmesh.ops.create_cube(bm, size=1.0, matrix=mathutils.Matrix.LocRotScale(V((x, y + off, z + 0.0008)), None, V((tooth * 0.55, 0.0065, 0.0028))))  # lifted: its underside clear of the tape's
    bm.to_mesh(me); bm.free()
    ob = mgb.link(bpy.data.objects.new(name, me))
    mgb.bevel(ob, 0.0008, 2); mgb.shade_smooth(ob)
    mgb.assign(ob, mgb.mat(name + 'M', color, 0.35, metal=1.0 if metal else 0.0, coat=0.4))
    obs.append(ob)
    for sgn in (-1, 1):
        tape = mgb.box(name + 'tape%d' % sgn, (length, 0.012, 0.0015), loc=(0, y + sgn * 0.011, z - 0.0005))
        mgb.assign(tape, fabric(name + 'TapeM%d' % sgn, (0.1, 0.11, 0.13), 0.9, scale=900, bump=0.2, ripstop=False))
        obs.append(tape)
    return obs


def slider(name, loc, rot_z=0.0):
    body = mgb.box(name, (0.03, 0.016, 0.009), loc=loc, rot=(0, 0, rot_z), bev=0.0035, seg=4)
    mgb.assign(body, mgb.mat(name + 'M', (0.62, 0.63, 0.66), 0.3, metal=1.0))
    pull = mgb.box(name + 'pull', (0.05, 0.014, 0.004), loc=(loc[0] + 0.034 * math.cos(rot_z), loc[1] + 0.034 * math.sin(rot_z), loc[2] + 0.001), rot=(0, 0, rot_z), bev=0.004, seg=4)
    mgb.assign(pull, mgb.mat(name + 'PullM', (0.08, 0.09, 0.1), 0.6))
    cord = mgb.box(name + 'cord', (0.035, 0.008, 0.005), loc=(loc[0] + 0.07 * math.cos(rot_z), loc[1] + 0.07 * math.sin(rot_z), loc[2]), rot=(0, 0, rot_z), bev=0.0025, seg=3)
    mgb.assign(cord, mgb.mat(name + 'CordM', (0.9, 0.45, 0.1), 0.7))
    return [body, pull, cord]


def soft_light(center=(0, 0, 0), s=1.0, key=40.0):
    c = V(center)
    mgb.area_light('Top', c + V((-0.3, 0.25, 1.6)) * s, c, key * s * s, 1.6 * s, (1.0, 0.97, 0.92))
    mgb.area_light('Fill', c + V((0.8, -0.6, 1.0)) * s, c, key * 0.35 * s * s, 1.4 * s, (0.9, 0.95, 1.0))


# ------------------------------------------------------------------ photographed cloth, seams, webbing (review fix)
# The first plates were flat colour fields: a procedural weave at a sub-pixel scale averages out to nothing, and the
# light came from straight above. These helpers give the bag a real cloth (Poly Haven CC0 scans, tex=<dir>: the weave's
# luminance as colour variation and bump, at a scale where one weave period is a few pixels), sewn seams, webbing and
# piping, and the plates are lit from a low side so the folds and the padding read.

def cloth(name, scan, tint, rough=0.85, tile=1.3, bump=0.45, sheen=0.35, dark_below=None):
    """A cloth from a scanned weave (mgb.scan_cloth, the tex=<dir> scans); the old procedural weave without them."""
    m = mgb.scan_cloth(TEX, name, scan, tint, rough, tile, bump, sheen, dark_below)
    return m if m else fabric(name, tint, rough, bump=bump)


def _poly(pts, closed):
    segs = list(zip(pts[:-1], pts[1:]))
    if closed:
        segs.append((pts[-1], pts[0]))
    return segs


def stitches(name, pts, closed=False, pitch=0.011, dash=0.0065, w=0.0017, h=0.0011, color=(0.62, 0.64, 0.66), zf=None):
    """A line of running stitches (each a tiny thread dash) along a polyline of 3D points; zf(x, y), if given, lays
    each dash on that surface (half sunk into the cloth, as thread pulls in)."""
    me = bpy.data.meshes.new(name); bm = bmesh.new()
    for a, b in _poly([V(p) for p in pts], closed):
        L_ = (b - a).length
        if L_ < 1e-6:
            continue
        t = (b - a) / L_
        ang = math.atan2(t.y, t.x)
        n = max(1, int(L_ / pitch))
        for i in range(n):
            c = a + t * ((i + 0.5) * L_ / n)
            if zf:
                c.z = zf(c.x, c.y) + h * 0.2
            m4 = mathutils.Matrix.LocRotScale(c, mathutils.Euler((0, 0, ang)), V((dash, w, h)))
            bmesh.ops.create_cube(bm, size=1.0, matrix=m4)
    bm.to_mesh(me); bm.free()
    ob = mgb.link(bpy.data.objects.new(name, me))
    mgb.assign(ob, mgb.mat(name + 'M', color, 0.9))
    return ob


def ribbon(name, pts, width, thick, side=(1, 0, 0), bev=0.0):
    """A flat strap swept along a polyline (webbing, a padded strap): width along `side`, thickness across."""
    s = V(side).normalized()
    me = bpy.data.meshes.new(name); bm = bmesh.new()
    P = [V(p) for p in pts]
    rings = []
    for i, p in enumerate(P):
        t = (P[min(i + 1, len(P) - 1)] - P[max(i - 1, 0)]).normalized()
        n = t.cross(s).normalized()
        ss = n.cross(t).normalized()
        hw, ht = ss * (width / 2), n * (thick / 2)
        rings.append([bm.verts.new(p - hw - ht), bm.verts.new(p + hw - ht), bm.verts.new(p + hw + ht), bm.verts.new(p - hw + ht)])
    for a, b in zip(rings[:-1], rings[1:]):
        for k in range(4):
            j = (k + 1) % 4
            bm.faces.new((a[k], a[j], b[j], b[k]))
    bm.faces.new(list(reversed(rings[0])))
    bm.faces.new(rings[-1])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(me); bm.free()
    ob = mgb.link(bpy.data.objects.new(name, me))
    if bev > 0:
        mgb.bevel(ob, min(bev, thick * 0.45, width * 0.2), 2)
    return mgb.shade_smooth(ob)


def rounded_rect_pts(w, h, r, seg=12):
    pts = []
    for cx, cy, a0 in ((w / 2 - r, h / 2 - r, 0), (-w / 2 + r, h / 2 - r, 90), (-w / 2 + r, -h / 2 + r, 180), (w / 2 - r, -h / 2 + r, 270)):
        for i in range(seg + 1):
            a = math.radians(a0 + 90 * i / seg)
            pts.append((cx + r * math.cos(a), cy + r * math.sin(a)))
    return pts


def rounded_slab(name, w, h, t, r, loc=(0, 0, 0), edge=0.0, seg=12):
    """A slab whose outline is a true rounded rectangle (a box's bevel is capped by its thinnest side, so a thin phone
    came out square-cornered), its rim softened by `edge`."""
    me = bpy.data.meshes.new(name); bm = bmesh.new()
    pts = rounded_rect_pts(w, h, r, seg)
    bot = [bm.verts.new((x, y, -t / 2)) for x, y in pts]
    top = [bm.verts.new((x, y, t / 2)) for x, y in pts]
    n = len(pts)
    for i in range(n):
        j = (i + 1) % n
        bm.faces.new((bot[i], bot[j], top[j], top[i]))
    bm.faces.new(list(reversed(bot)))
    bm.faces.new(top)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    # the caps as a fan of triangles from the centre, not one n-gon (a smooth-shaded n-gon smears its normals)
    for cap in [f for f in bm.faces if len(f.verts) > 4]:
        bmesh.ops.poke(bm, faces=[cap])
    bm.to_mesh(me); bm.free()
    ob = mgb.link(bpy.data.objects.new(name, me))
    ob.location = loc
    if edge > 0:
        m = mgb.bevel(ob, min(edge, t * 0.45), 3, angle=50)
        m.harden_normals = True
    mgb.shade_smooth(ob)
    for f in ob.data.polygons:
        if abs(f.normal.z) > 0.999:
            f.use_smooth = False  # flat caps: only the rim is rounded
    return ob


def raking_light(center=(0, 0, 0), s=1.0, key=40.0, from_dir=(-1.0, 0.7)):
    """A low key from one side (folds, padding and weave throw small shadows), a soft top fill and a cool bounce."""
    c = V(center)
    d = V((from_dir[0], from_dir[1], 0)).normalized()
    mgb.area_light('Key', c + V((d.x * 1.3, d.y * 1.3, 0.75)) * s, c, key * s * s, 0.9 * s, (1.0, 0.95, 0.88))
    mgb.area_light('Top', c + V((0.1, -0.1, 1.8)) * s, c, key * 0.45 * s * s, 2.2 * s, (0.92, 0.95, 1.0))
    mgb.area_light('Bounce', c + V((-d.x * 1.2, -d.y * 1.2, 0.5)) * s, c, key * 0.18 * s * s, 1.6 * s, (0.85, 0.9, 1.0))


def onto(ob, origin, direction, lift=0.0):
    """Where a ray from origin along direction meets ob's evaluated surface (lifted off it by `lift`), or None."""
    from mathutils.bvhtree import BVHTree
    dg = bpy.context.evaluated_depsgraph_get()
    key = (ob.name, id(dg))
    tree = _BVH.get(key)
    if tree is None:
        tree = _BVH[key] = BVHTree.FromObject(ob, dg)
    d = V(direction).normalized()
    hit, nrm, _, _ = tree.ray_cast(V(origin), d)
    return None if hit is None else hit - d * lift


_BVH = {}


def save_blend(tag):
    if SAVE:
        os.makedirs(SAVE, exist_ok=True)
        bpy.ops.wm.save_as_mainfile(filepath=os.path.join(SAVE, tag + '.blend'))


# ------------------------------------------------------------------ the bag's open interior (1280 x 640)

LINING = (0.27, 0.3, 0.34)
NAVY = (0.13, 0.18, 0.29)


def folds(name, w, h, seg, seed, amp, creases):
    """The bag's floor: the lining lying in soft folds (low waves) with a few long creases where it was pressed."""
    ob = mgb.plane(name, w, h, subdiv=seg)
    rnd = random.Random(seed)
    waves = [(rnd.uniform(2.5, 8), rnd.uniform(0, TAU), rnd.uniform(-1, 1), rnd.uniform(-1, 1)) for _ in range(7)]
    cr = [(V((rnd.uniform(-w / 3, w / 3), rnd.uniform(-h / 3, h / 3), 0)), rnd.uniform(0, math.pi), rnd.uniform(0.15, 0.4)) for _ in range(creases)]
    for v in ob.data.vertices:
        z = 0
        for f, ph, dx, dy in waves:
            z += math.sin((v.co.x * dx + v.co.y * dy) * f + ph) * amp / len(waves) ** 0.5
        for c, ang, L_ in cr:
            t = V((math.cos(ang), math.sin(ang), 0))
            rel = V((v.co.x, v.co.y, 0)) - c
            along = rel.dot(t)
            across = rel.dot(V((-t.y, t.x, 0)))
            if abs(along) < L_:
                z += amp * 0.45 * math.exp(-(across / 0.022) ** 2) * (1 - (along / L_) ** 2) ** 2  # a soft pressed fold, not a cut
        # flattened toward the walls, where the lining is sewn down
        ex = min(1.0, (w / 2 - abs(v.co.x)) / 0.06); ey = min(1.0, (h / 2 - abs(v.co.y)) / 0.06)
        v.co.z = z * ex * ey
    return mgb.shade_smooth(ob)


def bag_interior():
    mgb.reset(192)
    _BVH.clear()
    W, H = 1.28, 0.64
    lining = cloth('Lining', 'stretch_poplin', LINING, 0.82, tile=1.1, bump=0.5)
    floor = folds('Floor', W - 0.06, H - 0.06, 200, 3, 0.012, 3)
    mgb.assign(floor, lining)
    # walls sloping up and out to the rim at the picture's edge, a little slack in the cloth
    me = bpy.data.meshes.new('Walls'); bm = bmesh.new()
    inner = [(-W / 2 + 0.03, -H / 2 + 0.03), (W / 2 - 0.03, -H / 2 + 0.03), (W / 2 - 0.03, H / 2 - 0.03), (-W / 2 + 0.03, H / 2 - 0.03)]
    outer = [(-W / 2 + 0.004, -H / 2 + 0.004), (W / 2 - 0.004, -H / 2 + 0.004), (W / 2 - 0.004, H / 2 - 0.004), (-W / 2 + 0.004, H / 2 - 0.004)]
    vi = [bm.verts.new((x, y, 0.0)) for x, y in inner]
    vo = [bm.verts.new((x, y, 0.14)) for x, y in outer]
    for i in range(4):
        j = (i + 1) % 4
        bm.faces.new((vi[i], vi[j], vo[j], vo[i]))
    bmesh.ops.subdivide_edges(bm, edges=bm.edges, cuts=24, use_grid_fill=True)
    rnd = random.Random(5)
    for v in bm.verts:
        if 0.01 < v.co.z < 0.13 and v.co.y < H / 2 - 0.05:  # the back wall stays taut: the organiser is sewn on it
            sag = math.sin(v.co.z / 0.14 * math.pi) * 0.006 * (0.6 + 0.4 * math.sin(v.co.x * 23 + v.co.y * 31))
            v.co.x -= math.copysign(sag, v.co.x) if abs(v.co.x) > W / 2 - 0.05 else 0
            v.co.y -= math.copysign(sag, v.co.y) if abs(v.co.y) > H / 2 - 0.05 else 0
            v.co.x += rnd.uniform(-0.0012, 0.0012); v.co.y += rnd.uniform(-0.0012, 0.0012)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(me); bm.free()
    walls = mgb.shade_smooth(mgb.link(bpy.data.objects.new('Walls', me)))
    mgb.assign(walls, lining)
    # the seam where the floor is sewn to the walls, and a second row on the walls' top binding
    ins = 0.036
    on_floor = lambda x, y: onto(floor, (x, y, 1.0), (0, 0, -1)).z
    stitches('SeamFloor', [(-W / 2 + ins, -H / 2 + ins, 0), (W / 2 - ins, -H / 2 + ins, 0), (W / 2 - ins, H / 2 - ins, 0), (-W / 2 + ins, H / 2 - ins, 0)], True, color=(0.5, 0.53, 0.56), zf=on_floor)
    # piping round the rim (navy binding), the open zipper's two coils on its long sides
    navy = cloth('Navy', 'bi_stretch', NAVY, 0.7, tile=1.0, bump=0.4)
    for k, (a, b) in enumerate(((outer[0], outer[1]), (outer[2], outer[3]))):
        c = mgb.cyl('PipeH%d' % k, 0.009, abs(b[0] - a[0]) + 0.02, 24, loc=(0, a[1], 0.145), rot=(0, math.pi / 2, 0))
        mgb.assign(c, navy)
    for k, (a, b) in enumerate(((outer[1], outer[2]), (outer[3], outer[0]))):
        c = mgb.cyl('PipeV%d' % k, 0.009, abs(b[1] - a[1]) + 0.02, 24, loc=(a[0], 0, 0.145), rot=(math.pi / 2, 0, 0))
        mgb.assign(c, navy)
    for sgn in (-1, 1):
        zipper_row('Coil%d' % (sgn + 1), W - 0.06, sgn * (H / 2 - 0.022), 0.152, closed=True)
    # a mesh organiser pocket on the back wall with an elastic binding, a pen sleeve, and a sewn-in care label (blank)
    wy = lambda z: H / 2 - 0.03 + 0.026 * z / 0.14  # the back wall's face at a height (it leans out to the rim)
    lean = (math.radians(-10.5), 0, 0)
    pocket = mgb.box('Pocket', (0.46, 0.006, 0.085), loc=(0.24, wy(0.05) - 0.0045, 0.05), rot=lean, bev=0.003)
    pm = mgb.mat('MeshPocketM', (0.2, 0.23, 0.26), 0.9)
    nt = pm.node_tree; pp = mgb.principled(pm)
    tc = nt.nodes.new('ShaderNodeTexCoord'); vor = nt.nodes.new('ShaderNodeTexVoronoi'); vor.inputs['Scale'].default_value = 260
    vor.inputs['Randomness'].default_value = 0.05
    nt.links.new(tc.outputs['Object'], vor.inputs['Vector'])
    th = nt.nodes.new('ShaderNodeMath'); th.operation = 'LESS_THAN'; th.inputs[1].default_value = 0.3
    nt.links.new(vor.outputs['Distance'], th.inputs[0])
    mx = nt.nodes.new('ShaderNodeMix'); mx.data_type = 'RGBA'
    mx.inputs['A'].default_value = (0.03, 0.036, 0.042, 1); mx.inputs['B'].default_value = (0.004, 0.005, 0.006, 1)
    nt.links.new(th.outputs[0], mx.inputs['Factor']); nt.links.new(mx.outputs['Result'], pp.inputs['Base Color'])
    mgb.assign(pocket, pm)
    band = mgb.box('Elastic', (0.47, 0.012, 0.012), loc=(0.24, wy(0.088) - 0.0125, 0.088), rot=lean, bev=0.004)
    mgb.assign(band, navy)
    sleeve = mgb.box('Sleeve', (0.05, 0.006, 0.07), loc=(-0.12, wy(0.045) - 0.0045, 0.045), rot=lean, bev=0.003)
    mgb.assign(sleeve, navy)
    tag = mgb.box('Tag', (0.032, 0.002, 0.055), loc=(-0.55, wy(0.05) - 0.0025, 0.05), rot=lean)
    mgb.assign(tag, mgb.mat('TagM', (0.82, 0.81, 0.77), 0.85))
    raking_light((0, 0, 0), 1.0, key=26, from_dir=(-1.0, 0.55))
    mgb.area_light('Even', (0, 0, 2.2), (0, 0, 0), 20, 3.0, (0.95, 0.97, 1.0))  # evens out the key's falloff across the floor
    top_camera(W, H, 1280, 640)
    bpy.context.scene.render.film_transparent = False
    world = bpy.context.scene.world
    [n for n in world.node_tree.nodes if n.type == 'BACKGROUND'][0].inputs['Color'].default_value = (0.02, 0.025, 0.03, 1)
    mgb.render(os.path.join(OUT, 'bag_interior.png'))
    save_blend('bag_interior')


def bag_lid():
    mgb.reset(192)
    W, H = 1.28, 0.64
    def surf(X, Y):
        """The padded panel's height: domed, flattening into the piped edge, pulled down along the quilting."""
        x, y = X / (W / 2), Y / (H / 2)
        if abs(x) >= 1 or abs(y) >= 1:
            return 0.0
        z = 0.05 * (1 - abs(x) ** 6) ** 0.5 * (1 - abs(y) ** 6) ** 0.5
        for cx in (-0.3, 0.3):
            z -= 0.012 * math.exp(-((X - cx) / 0.012) ** 2) * (abs(Y) < H / 2 - 0.07)
        ring = min(W / 2 - 0.07 - abs(X), H / 2 - 0.07 - abs(Y))
        z -= 0.01 * math.exp(-(ring / 0.01) ** 2)
        return max(0.0, z)

    me = bpy.data.meshes.new('Lid'); bm = bmesh.new()
    bmesh.ops.create_grid(bm, x_segments=256, y_segments=128, size=0.5)
    uvl = bm.loops.layers.uv.new('UVMap')
    for v in bm.verts:
        X, Y = v.co.x * 2 * W / 2, v.co.y * 2 * H / 2
        v.co = V((X, Y, surf(X, Y)))
    for f in bm.faces:
        for l in f.loops:
            l[uvl].uv = (l.vert.co.x / W + 0.5, l.vert.co.y / H + 0.5)
    bm.to_mesh(me); bm.free()
    lid = mgb.shade_smooth(mgb.link(bpy.data.objects.new('Lid', me)))
    shell = cloth('NavyLid', 'bi_stretch', NAVY, 0.68, tile=1.0, bump=0.5)
    mgb.assign(lid, shell)
    thread = (0.3, 0.36, 0.48)
    for k, x in enumerate((-0.3, 0.3)):
        stitches('Quilt%d' % k, [(x, -H / 2 + 0.07, 0), (x, H / 2 - 0.07, 0)], color=thread, zf=surf)
    r_ = 0.07
    stitches('Round', [(-W / 2 + r_, -H / 2 + r_, 0), (W / 2 - r_, -H / 2 + r_, 0), (W / 2 - r_, H / 2 - r_, 0), (-W / 2 + r_, H / 2 - r_, 0)], True, color=thread, zf=surf)
    # the piped edge all round
    piping = cloth('Piping', 'bi_stretch', (0.07, 0.09, 0.14), 0.6, tile=0.8, bump=0.3)
    for k, y in enumerate((-H / 2 + 0.008, H / 2 - 0.008)):
        mgb.assign(mgb.cyl('PipeH%d' % k, 0.008, W, 24, loc=(0, y, 0.006), rot=(0, math.pi / 2, 0)), piping)
    for k, x in enumerate((-W / 2 + 0.008, W / 2 - 0.008)):
        mgb.assign(mgb.cyl('PipeV%d' % k, 0.008, H, 24, loc=(x, 0, 0.006), rot=(math.pi / 2, 0, 0)), piping)
    # the zipper track along the top (the open coil the pull closes; zip_teeth is laid over it as it runs)
    zy = H / 2 - 0.036
    zipper_row('Track', W - 0.02, zy, surf(0, zy) + 0.002, closed=False)  # on the padding (flat along x up here)
    # a webbing grab handle arched over the panel, bar-tacked at both ends
    web = cloth('Web', 'bi_stretch', (0.06, 0.065, 0.075), 0.9, tile=0.35, bump=0.9, sheen=0.1)
    hpts = []
    for i in range(25):
        hx = -0.13 + 0.26 * i / 24
        hpts.append((hx, 0.13, surf(hx, 0.13) + 0.002 + 0.026 * math.sin(math.pi * i / 24) ** 0.7))
    handle = ribbon('Handle', hpts, 0.05, 0.004, side=(0, 1, 0), bev=0.0015)
    mgb.assign(handle, web)
    for k, x in enumerate((-0.12, 0.12)):
        on_web = lambda X, Y, x=x: surf(x, 0.13) + 0.004 + 0.026 * math.sin(math.pi * (x + 0.13) / 0.26) ** 0.7
        for dx in (-0.006, 0.004):
            stitches('BarTack%d_%d' % (k, int(dx * 1000)), [(x + dx, 0.112, 0), (x + dx, 0.148, 0)], pitch=0.004, dash=0.0028, color=(0.55, 0.57, 0.6), zf=on_web)
    # a rubber patch (blank, a raised border and ribs) and a reflective strip
    pz = surf(0, -0.085)
    patch = rounded_slab('Patch', 0.17, 0.075, 0.006, 0.014, loc=(0, -0.085, pz + 0.001), edge=0.002)
    mgb.assign(patch, mgb.mat('RubberPatch', (0.2, 0.22, 0.25), 0.55, noise_bump=0.15, noise_scale=600))
    for k in range(3):
        rib = mgb.box('Rib%d' % k, (0.11, 0.006, 0.003), loc=(0, -0.1 + k * 0.015, pz + 0.0045), bev=0.001)
        mgb.assign(rib, mgb.mat('RibM', (0.28, 0.3, 0.33), 0.5))
    refl = mgb.box('Reflect', (0.5, 0.016, 0.0025), loc=(0, -0.2, surf(0, -0.2) + 0.0005), bev=0.0008)
    mgb.assign(refl, mgb.mat('Reflective', (0.62, 0.64, 0.66), 0.3, metal=0.6, noise_bump=0.4, noise_scale=1600))
    raking_light((0, 0, 0), 1.0, key=40, from_dir=(-1.0, 0.6))
    top_camera(W, H, 1280, 640)
    mgb.render(os.path.join(OUT, 'bag_lid.png'))
    save_blend('bag_lid')


def zipper():
    """The closed teeth strip (1280 x 48, revealed behind the pull) and the slider with its pull (160 x 96)."""
    mgb.reset(128)
    obs = zipper_row('Zip', 1.28, 0, 0.002, closed=True)
    soft_light((0, 0, 0), 0.6, key=40)
    top_camera(1.28, 0.048, 1280, 48)
    mgb.render(os.path.join(OUT, 'zip_teeth.png'))
    mgb.reset(128)
    obs = slider('Slider', (0, 0, 0.005), 0.0)
    for o in obs:
        o.location.x -= 0.045
    soft_light((0, 0, 0), 0.4, key=24)
    mgb.shadow_catcher(1.0, 0.0)
    top_camera(0.16, 0.096, 160, 96)
    mgb.render(os.path.join(OUT, 'zip_pull.png'))




# ------------------------------------------------------------------ the backpack, three-quarter side, five fill levels (260 x 300)

def pack_surface(level):
    """The bag body's shape for a fill level: (mesh, w, d, h). 0 empty and slumped .. 3 full and round, 4 over the limit."""
    fill = min(level, 3) / 3.0
    over = level >= 4
    w, d, h = 0.3, 0.09 + 0.12 * fill + (0.03 if over else 0), 0.46
    me = bpy.data.meshes.new('Pack'); bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=2.0)
    bmesh.ops.subdivide_edges(bm, edges=bm.edges, cuts=16, use_grid_fill=True)
    k = 0.42  # corner roundness (of the half-size)
    rnd = random.Random(11 + level)
    for v in bm.verts:
        q = V(v.co)
        inner = V((max(-1 + k, min(1 - k, q.x)), max(-1 + k, min(1 - k, q.y)), max(-1 + k, min(1 - k, q.z))))
        dvec = q - inner
        if dvec.length > 1e-6:
            q = inner + dvec.normalized() * k
        x, y, z = q.x, q.y, q.z
        top = (z + 1) / 2
        ww = w / 2 * (1 - 0.14 * top ** 2)
        bulge = (0.32 * fill + (0.12 if over else 0)) * (1 - abs(z) ** 2) * (1 - abs(x) ** 2) * max(0.0, -y)
        dd = d / 2 * (1 - 0.3 * top ** 1.6) * (1 + bulge)
        hz = h / 2 * (1 + 0.1 * (1 - abs(x) ** 2) * max(0.0, z))  # an arched top
        if fill < 0.5 and z > 0:
            hz *= 1 - (0.5 - fill) * 0.3 * top
            if y < 0:
                dd *= 1 - (0.5 - fill) * 0.6 * top
        co = V((x * ww, y * dd, z * hz + h / 2))
        if over:
            co.z -= 0.015 * (1 - abs(x))
        # slack cloth: shallow wrinkles, deeper the emptier the bag
        wr = ((1 - fill) * 0.004 + 0.0012) * max(0.0, 1 - abs(z) ** 4)  # none at the crown and base, where they folded into themselves
        co += V((x, y, 0)).normalized() * wr * math.sin(z * 17 + x * 5 + rnd.uniform(0, 0.3)) if (abs(x) + abs(y)) > 1e-6 else V()
        v.co = co
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(me); bm.free()
    return me, w, d, h


def backpack(level):
    """A 25 L daypack, seen three-quarter from the left side so its padded shoulder straps curve off the back."""
    mgb.reset(160)
    _BVH.clear()  # a new scene: the last level's tree is stale
    fill = min(level, 3) / 3.0
    over = level >= 4
    me, w, d, h = pack_surface(level)
    pack = mgb.link(bpy.data.objects.new('Pack', me))
    mgb.subsurf(pack, 1); mgb.shade_smooth(pack)
    shell = cloth('PackNavy', 'bi_stretch', NAVY, 0.62, tile=0.32, bump=0.55, dark_below=(0.05, (0.08, 0.085, 0.095)))
    mgb.assign(pack, shell)
    web = cloth('Web', 'bi_stretch', (0.055, 0.06, 0.07), 0.9, tile=0.12, bump=0.9, sheen=0.1)
    strap_m = cloth('StrapM', 'bi_stretch', (0.08, 0.09, 0.11), 0.75, tile=0.25, bump=0.6)
    buckle_m = mgb.mat('Buckle', (0.05, 0.05, 0.055), 0.4)
    # the front pocket with its zip and an orange pull, a reflective tab
    pk = mgb.box('Pocket', (w * 0.78, 0.05 + 0.03 * fill, h * 0.38), loc=(0, -d / 2 - 0.008 - 0.01 * fill, h * 0.27), bev=0.03, seg=5)
    mgb.subsurf(pk, 1)
    mgb.assign(pk, cloth('PocketM', 'bi_stretch', (0.17, 0.23, 0.36), 0.65, tile=0.32, bump=0.55))
    zy = -d / 2 - 0.038 - 0.025 * fill
    zz = mgb.box('PocketZip', (w * 0.7, 0.007, 0.007), loc=(0, zy, h * 0.44))
    mgb.assign(zz, mgb.mat('ZipDark', (0.04, 0.04, 0.05), 0.4))
    pull = mgb.box('Pull', (0.007, 0.007, 0.04), loc=(-w * 0.25, zy - 0.002, h * 0.41), bev=0.002)
    mgb.assign(pull, mgb.mat('PullOrange', (0.92, 0.45, 0.1), 0.6))
    # the main zip round the top of the front panel (a dark coil following the arch), its two pulls at the top
    arc = []
    for i in range(33):
        t = -1 + 2 * i / 32
        ax = t * w / 2 * 0.86 * (1 - 0.14)
        az = h * (0.56 + 0.4 * (1 - t * t) ** 0.5) * (1 if fill >= 0.5 else 1 - (0.5 - fill) * 0.12)
        hit = onto(pack, (ax, -1.0, az), (0, 1, 0), lift=0.002)  # sewn on the front panel, following its bulge
        if hit is not None:
            arc.append(tuple(hit))
    coil = ribbon('MainZip', arc, 0.012, 0.004, side=(0, 1, 0))
    mgb.assign(coil, mgb.mat('Coil', (0.03, 0.03, 0.035), 0.35))
    # the haul loop: a webbing arch at the top of the back panel
    lp = []
    for i in range(17):
        a = math.pi * i / 16
        yy = d / 2 * 0.45 + 0.025 * math.cos(a)
        base = onto(pack, (0, yy, 2.0), (0, 0, -1))  # both feet sewn into the top seam
        lp.append((0, yy, (base.z if base is not None else h) - 0.002 + 0.04 * math.sin(a)))
    loop = ribbon('Haul', lp, 0.025, 0.004, side=(1, 0, 0), bev=0.0012)
    mgb.assign(loop, web)
    # padded shoulder straps: off the top of the back, curving out and down to the bottom corners, with an adjuster
    # webbing and buckle; over the limit they are pulled taut and thin
    for sgn in (-1, 1):
        x0 = sgn * 0.065
        pts = []
        reach = (0.075 if not over else 0.05)
        for i in range(21):
            t = i / 20
            zz_ = h * (0.98 - 0.82 * t)
            yy = d / 2 * (0.5 + 0.5 * t ** 0.5) + reach * math.sin(math.pi * min(1.0, t * 1.15)) ** 0.8
            xx = x0 + sgn * 0.02 * t
            pts.append((xx, yy, zz_))
        s_ = ribbon('Strap%d' % sgn, pts, 0.06 if not over else 0.052, 0.02, side=(1, 0, 0), bev=0.008)
        mgb.subsurf(s_, 1)
        mgb.assign(s_, strap_m)
        end = V(pts[-1])
        lw = ribbon('Lower%d' % sgn, [tuple(end + V((sgn * 0.01, -0.004, -0.01))), (sgn * (w / 2 - 0.03), d / 2 * 0.75, 0.035)], 0.025, 0.003, side=(1, 0, 0))
        mgb.assign(lw, web)
        bk = mgb.box('Buckle%d' % sgn, (0.032, 0.012, 0.022), loc=tuple(end + V((sgn * 0.006, -0.002, -0.022))), bev=0.003)
        mgb.assign(bk, buckle_m)
    # side compression straps with ladder-lock buckles, a side mesh pocket with a water bottle in it (left side, toward
    # the camera)
    sx = -w / 2
    for k, zf in enumerate((0.36, 0.66)):
        zc = h * zf
        width = w / 2 * (1 - 0.14 * zf ** 2) + 0.004
        depth = d / 2 * (1 - 0.3 * zf ** 1.6) * (1 + 0.2 * fill)
        cs = ribbon('Compress%d' % k, [(-width, -depth * 0.8, zc), (-width - 0.004, 0, zc), (-width, depth * 0.8, zc)], 0.02, 0.003, side=(0, 0, 1))
        mgb.assign(cs, web)
        lb = mgb.box('Ladder%d' % k, (0.008, 0.026, 0.026), loc=(-width - 0.006, -depth * 0.35, zc), bev=0.002)
        mgb.assign(lb, buckle_m)
    # the side mesh pocket: a stretch sleeve round the bottle in it, an elastic binding at its mouth
    bx = sx - 0.03
    sp = mgb.cyl('SidePocket', 0.033, h * 0.24, 40, loc=(bx, 0.0, h * 0.13), bev=0.006)
    sp.data.transform(mathutils.Matrix.Diagonal((1.0, 1.25, 1.0, 1.0)))  # pressed flat-ish against the bag's side (applied, not an object scale)
    mm = mgb.mat('MeshPocketM', (0.2, 0.23, 0.26), 0.9)
    nt = mm.node_tree; pp = mgb.principled(mm)
    tc = nt.nodes.new('ShaderNodeTexCoord'); vor = nt.nodes.new('ShaderNodeTexVoronoi'); vor.inputs['Scale'].default_value = 150
    nt.links.new(tc.outputs['Object'], vor.inputs['Vector'])
    th = nt.nodes.new('ShaderNodeMath'); th.operation = 'LESS_THAN'; th.inputs[1].default_value = 0.32
    nt.links.new(vor.outputs['Distance'], th.inputs[0])
    mx = nt.nodes.new('ShaderNodeMix'); mx.data_type = 'RGBA'
    mx.inputs['A'].default_value = (0.03, 0.035, 0.045, 1); mx.inputs['B'].default_value = (0.012, 0.014, 0.019, 1)
    nt.links.new(th.outputs[0], mx.inputs['Factor']); nt.links.new(mx.outputs['Result'], pp.inputs['Base Color'])
    mgb.assign(sp, mm)
    bind = mgb.cyl('PocketBind', 0.0345, 0.012, 40, loc=(bx, 0.0, h * 0.25), bev=0.004)
    bind.data.transform(mathutils.Matrix.Diagonal((1.0, 1.25, 1.0, 1.0)))
    mgb.assign(bind, web)
    bottle = mgb.cyl('Bottle', 0.026, 0.2, 40, loc=(bx, 0.0, h * 0.2), bev=0.008)  # in the pocket, its top out
    mgb.assign(bottle, mgb.mat('BottleM', (0.75, 0.86, 0.95), 0.08, transmission=0.9, ior=1.4))
    cap = mgb.cyl('BottleCap', 0.016, 0.022, 32, loc=(bx, 0.0, h * 0.2 + 0.111), bev=0.003)
    mgb.assign(cap, mgb.mat('CapBlue', (0.12, 0.36, 0.78), 0.35))
    # three-quarter from the front left, a soft shadow under it
    mgb.studio(scale=1.3, center=(0, 0, h / 2), key=24)
    mgb.assign(mgb.shadow_catcher(4, 0), mgb.mat('CatcherM', (0.5, 0.5, 0.5), 0.8))
    sc = bpy.context.scene
    cd = bpy.data.cameras.new('Cam'); cd.lens = 50
    cam = mgb.link(bpy.data.objects.new('Cam', cd)); sc.camera = cam
    # the same camera for every level (only the bag changes), close enough that the bag fills the picture
    cam.location = (-0.8, -0.5, 0.48)
    cam.rotation_euler = (V((0.0, 0.03, 0.235)) - cam.location).to_track_quat('-Z', 'Y').to_euler()
    sc.render.resolution_x = 260; sc.render.resolution_y = 300; sc.render.resolution_percentage = 200
    mgb.render(os.path.join(OUT, 'backpack_%d.png' % level))
    save_blend('backpack_%d' % level)


# ------------------------------------------------------------------ the phone (900 x 1540, the screen cut out)

def phone():
    mgb.reset(192)
    W, H, T = 0.44, 0.76, 0.04  # scaled: picture 900 x 1540 px over 0.46 x 0.78
    r = 0.058
    body = rounded_slab('Body', W, H, T, r, edge=0.009, seg=16)
    mgb.assign(body, mgb.mat('Frame', (0.24, 0.25, 0.27), 0.26, metal=1.0, noise_bump=0.04, noise_scale=2500))
    glass = rounded_slab('Glass', W - 0.008, H - 0.008, 0.002, r - 0.004, loc=(0, 0, T / 2 + 0.001), edge=0.0008, seg=16)
    mgb.assign(glass, mgb.mat('BezelGlass', (0.008, 0.009, 0.011), 0.08, coat=0.6))
    # the screen: a holdout (fully transparent) the screen's own UI shows through, its corners following the body's
    scr = rounded_slab('Screen', W - 0.028, H - 0.028, 0.001, r - 0.014, loc=(0, 0, T / 2 + 0.0025), seg=16)
    hold = bpy.data.materials.new('Hold')
    nt = hold.node_tree
    for n in list(nt.nodes):
        nt.nodes.remove(n)
    outn = nt.nodes.new('ShaderNodeOutputMaterial'); hn = nt.nodes.new('ShaderNodeHoldout')
    nt.links.new(hn.outputs[0], outn.inputs['Surface'])
    mgb.assign(scr, hold)
    cam_hole = mgb.cyl('Punch', 0.0085, 0.002, 32, loc=(0, H / 2 - 0.034, T / 2 + 0.004))
    mgb.assign(cam_hole, mgb.mat('Lens', (0.0, 0.0, 0.0), 0.1, coat=1.0))
    lensr = mgb.cyl('LensRing', 0.0045, 0.002, 32, loc=(0, H / 2 - 0.034, T / 2 + 0.0046))
    mgb.assign(lensr, mgb.mat('LensBlue', (0.05, 0.07, 0.14), 0.25, coat=0.3))
    # the earpiece slit along the top edge, side keys
    ear = rounded_slab('Ear', 0.06, 0.003, 0.001, 0.0014, loc=(0, H / 2 - 0.007, T / 2 + 0.0026))
    mgb.assign(ear, mgb.mat('EarM', (0.06, 0.065, 0.07), 0.5))
    for (y, l) in ((0.16, 0.09), (0.03, 0.06)):
        b = rounded_slab('Btn', 0.006, l, 0.012, 0.0029, loc=(W / 2 + 0.002, y, 0))
        mgb.assign(b, mgb.mat('BtnM', (0.26, 0.27, 0.29), 0.3, metal=1.0))
    b = rounded_slab('BtnL', 0.006, 0.05, 0.012, 0.0029, loc=(-W / 2 - 0.002, 0.2, 0))
    mgb.assign(b, mgb.mat('BtnM2', (0.26, 0.27, 0.29), 0.3, metal=1.0))
    # lights well off to the sides: a top-down camera sees in the glass whatever is straight above it, so a light over
    # the phone printed a grey glare wedge on the bezel. From the sides they only catch the rounded rim.
    mgb.area_light('Key', (-1.3, 1.0, 0.55), (0, 0, 0), 60, 0.8, (1.0, 0.97, 0.92))
    mgb.area_light('Rim', (1.3, -0.9, 0.45), (0, 0, 0), 40, 0.6, (0.9, 0.95, 1.0))
    # a very wide, dim sky overhead: the glass picks it up as an even faint sheen (black glass, not a hole)
    mgb.area_light('Sky', (0, 0, 3.0), (0, 0, 0), 60, 9.0, (0.9, 0.94, 1.0))
    world = bpy.context.scene.world
    bg = [n for n in world.node_tree.nodes if n.type == 'BACKGROUND'][0]
    bg.inputs['Color'].default_value = (0.05, 0.055, 0.06, 1); bg.inputs['Strength'].default_value = 0.4
    top_camera(W + 0.02, H + 0.02, 900, 1540)
    mgb.render(os.path.join(OUT, 'phone.png'))
    save_blend('phone')


# ------------------------------------------------------------------ the radio body (2160 x 808) and its knob (160 x 160)

def radio():
    mgb.reset(160)
    W, H = 1.08, 0.404
    body = mgb.box('Body', (W, H, 0.06), loc=(0, 0, -0.03), bev=0.02, seg=6)
    m = mgb.mat('Plastic', (0.17, 0.175, 0.18), 0.6, noise_bump=0.25, noise_scale=900)
    mgb.assign(body, m)
    # perforated speaker grille: a metal plate with a grid of dark holes (a texture-free pattern of real holes is heavy,
    # so the holes are a procedural dot pattern in the shader)
    gw, gh = 0.15, 0.368
    gx, gy = -W / 2 + 0.018 + gw / 2, 0
    grille = mgb.box('Grille', (gw, gh, 0.004), loc=(gx, gy, 0.0005), bev=0.006, seg=3)
    gm = mgb.mat('GrilleM', (0.5, 0.51, 0.53), 0.42, metal=1.0)
    nt = gm.node_tree; p = mgb.principled(gm)
    tc = nt.nodes.new('ShaderNodeTexCoord')
    vor = nt.nodes.new('ShaderNodeTexVoronoi'); vor.voronoi_dimensions = '2D'; vor.inputs['Scale'].default_value = 85
    vor.inputs['Randomness'].default_value = 0.0
    nt.links.new(tc.outputs['Object'], vor.inputs['Vector'])
    th = nt.nodes.new('ShaderNodeMath'); th.operation = 'LESS_THAN'; th.inputs[1].default_value = 0.22
    nt.links.new(vor.outputs['Distance'], th.inputs[0])
    mix = nt.nodes.new('ShaderNodeMix'); mix.data_type = 'RGBA'
    mix.inputs['A'].default_value = (0.09, 0.095, 0.1, 1); mix.inputs['B'].default_value = (0.003, 0.003, 0.004, 1)
    nt.links.new(th.outputs[0], mix.inputs['Factor']); nt.links.new(mix.outputs['Result'], p.inputs['Base Color'])
    bump = nt.nodes.new('ShaderNodeBump'); bump.inputs['Strength'].default_value = 0.8; bump.inputs['Distance'].default_value = 0.002
    inv = nt.nodes.new('ShaderNodeMath'); inv.operation = 'SUBTRACT'; inv.inputs[0].default_value = 1.0
    nt.links.new(th.outputs[0], inv.inputs[1]); nt.links.new(inv.outputs[0], bump.inputs['Height'])
    nt.links.new(bump.outputs['Normal'], p.inputs['Normal'])
    mgb.assign(grille, gm)
    # the recessed window (LCD, wave, dial) and the control strip below it
    fx = -W / 2 + 0.186 + 0.914 / 2
    win = mgb.box('Window', (0.93, 0.282, 0.01), loc=(fx, H / 2 - 0.018 - 0.266 / 2 + 0.004, -0.004), bev=0.006, seg=3)
    mgb.assign(win, mgb.mat('WindowM', (0.05, 0.05, 0.055), 0.65))
    strip = mgb.box('Strip', (0.93, 0.08, 0.006), loc=(fx, -H / 2 + 0.018 + 0.034, -0.002), bev=0.004, seg=3)
    mgb.assign(strip, mgb.mat('StripM', (0.12, 0.125, 0.13), 0.7, noise_bump=0.2, noise_scale=1200))
    obs = [body, grille, win, strip]
    for sx, sy in ((-W / 2 + 0.012, H / 2 - 0.012), (W / 2 - 0.012, H / 2 - 0.012), (-W / 2 + 0.012, -H / 2 + 0.012), (W / 2 - 0.012, -H / 2 + 0.012)):
        s = mgb.cyl('Screw', 0.0045, 0.002, 24, loc=(sx, sy, 0.001))
        mgb.assign(s, mgb.mat('ScrewM', (0.55, 0.55, 0.57), 0.3, metal=1.0))
    soft_light((0, 0, 0), 0.9, key=20)
    top_camera(W, H, 2160, 808)
    bpy.context.scene.render.film_transparent = True
    mgb.render(os.path.join(OUT, 'radio_body.png'))


def knob():
    mgb.reset(160)
    prof = [(0, 0.0), (0.03, 0.0), (0.031, 0.002), (0.031, 0.016), (0.029, 0.019), (0.026, 0.02), (0, 0.02)]
    k = mgb.lathe('Knob', prof, 96)
    m = mgb.mat('KnobM', (0.2, 0.205, 0.21), 0.5, metal=0.3)
    nt = m.node_tree; p = mgb.principled(m)
    # knurled rim: radial grooves from the angle round the axis
    tc = nt.nodes.new('ShaderNodeTexCoord'); sep = nt.nodes.new('ShaderNodeSeparateXYZ')
    nt.links.new(tc.outputs['Object'], sep.inputs[0])
    at = nt.nodes.new('ShaderNodeMath'); at.operation = 'ARCTAN2'
    nt.links.new(sep.outputs['Y'], at.inputs[0]); nt.links.new(sep.outputs['X'], at.inputs[1])
    mul = nt.nodes.new('ShaderNodeMath'); mul.operation = 'MULTIPLY'; mul.inputs[1].default_value = 40
    nt.links.new(at.outputs[0], mul.inputs[0])
    sn = nt.nodes.new('ShaderNodeMath'); sn.operation = 'SINE'
    nt.links.new(mul.outputs[0], sn.inputs[0])
    b = nt.nodes.new('ShaderNodeBump'); b.inputs['Strength'].default_value = 0.6; b.inputs['Distance'].default_value = 0.002
    nt.links.new(sn.outputs[0], b.inputs['Height']); nt.links.new(b.outputs['Normal'], p.inputs['Normal'])
    mgb.assign(k, m)
    cap = mgb.cyl('Cap', 0.022, 0.002, 64, loc=(0, 0, 0.0205))
    mgb.assign(cap, mgb.mat('CapM', (0.5, 0.51, 0.53), 0.5, metal=1.0, noise_bump=0.4, noise_scale=3000))
    mark = mgb.box('Mark', (0.003, 0.012, 0.0015), loc=(0, 0.014, 0.022))
    mgb.assign(mark, mgb.mat('MarkM', (0.95, 0.65, 0.2), 0.4, emission=((0.95, 0.65, 0.2), 0.6)))
    mgb.area_light('Key', (-0.06, 0.08, 0.15), (0, 0, 0), 0.35, 0.12, (1, 0.97, 0.92))
    mgb.area_light('Fill', (0.08, -0.06, 0.1), (0, 0, 0), 0.12, 0.15)
    mgb.shadow_catcher(0.3, 0.0)
    top_camera(0.08, 0.08, 160, 160)
    mgb.render(os.path.join(OUT, 'radio_knob.png'))


if 'bag' in WHICH: bag_interior()
if 'lid' in WHICH: bag_lid()
if 'zipper' in WHICH: zipper()
if 'backpack' in WHICH:
    for lv in range(5):
        backpack(lv)
if 'phone' in WHICH: phone()
if 'radio' in WHICH: radio()
if 'knob' in WHICH: knob()
print('PLATES', sorted(WHICH))

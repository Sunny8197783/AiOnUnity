# The bag items as photographs (minigames-b): every bag item modelled (or taken from a CC0 Poly Haven model) and
# rendered lying down, seen from above and a little in front, at its bag-grid aspect (256 px a cell; labels.py makes
# the printed labels first). Usage:
#   blender -b --factory-startup -P items.py -- <labels dir> <polyhaven dir> <out dir> [id ...] [--blend save.blend] [--tex <cloth scans>]
import sys, os, math, random
import bpy, bmesh, mathutils
sys.path.insert(0, os.path.dirname(__file__))
import mgb

argv = sys.argv[sys.argv.index('--') + 1:]
SAVE = None
if '--blend' in argv:
    i = argv.index('--blend'); SAVE = argv[i + 1]; argv = argv[:i] + argv[i + 2:]
TEX = None  # --tex <dir>: the Poly Haven cloth scans (the clothes are knit jersey and woven twill from them)
if '--tex' in argv:
    i = argv.index('--tex'); TEX = argv[i + 1]; argv = argv[:i] + argv[i + 2:]
LBL, PH, OUT = argv[0], argv[1], argv[2]
ONLY = set(argv[3:])
os.makedirs(OUT, exist_ok=True)
V = mathutils.Vector
TAU = 2 * math.pi


def L(name):
    return os.path.join(LBL, name + '.png')


def ph(asset, keep=None):
    path = os.path.join(PH, asset, asset + '_1k.blend')
    obs = [o for o in mgb.append_blend(path) if o.type == 'MESH']
    if keep:
        for o in list(obs):
            if not any(k in o.name for k in keep):
                bpy.data.objects.remove(o, do_unlink=True)
                obs.remove(o)
    return obs


def place(obs, loc=(0, 0, 0), rot=(0, 0, 0), scale=1.0):
    """Parents obs under an empty moved/turned/scaled as one, the lowest point on z = 0 afterwards."""
    e = bpy.data.objects.new('Grp', None); mgb.link(e)
    roots = []
    for o in obs:
        r = o
        while r.parent is not None:
            r = r.parent
        if r not in roots:
            roots.append(r)
    for r in roots:
        r.parent = e
    e.rotation_euler = rot; e.scale = (scale, scale, scale)
    bpy.context.view_layer.update()
    lo, hi = mgb.bounds(obs)
    e.location = V(loc) - V((0, 0, lo.z)) - V(((lo.x + hi.x) / 2, (lo.y + hi.y) / 2, 0)) * 1
    bpy.context.view_layer.update()
    return obs


# ------------------------------------------------------------------ shapes

def band(name, r, z0, z1, verts=64):
    """An open cylinder with UVs (u round, v up) for a wrap-around label."""
    me = bpy.data.meshes.new(name); bm = bmesh.new()
    uv = bm.loops.layers.uv.new('UVMap')
    ring0 = [bm.verts.new((r * math.cos(TAU * i / verts), r * math.sin(TAU * i / verts), z0)) for i in range(verts)]
    ring1 = [bm.verts.new((r * math.cos(TAU * i / verts), r * math.sin(TAU * i / verts), z1)) for i in range(verts)]
    for i in range(verts):
        j = (i + 1) % verts
        f = bm.faces.new((ring0[i], ring0[j], ring1[j], ring1[i]))
        u0, u1 = i / verts, (i + 1) / verts
        for l, (u, v) in zip(f.loops, ((u0, 0), (u1, 0), (u1, 1), (u0, 1))):
            l[uv].uv = (u, v)
    bm.to_mesh(me); bm.free()
    ob = mgb.link(bpy.data.objects.new(name, me))
    return mgb.shade_smooth(ob)


def pillow(name, L_, W_, H_, puff=1.0, crimp=0.12, seg=24, top_img=None, color=(1, 1, 1), rough=0.35, wrinkle=0.15):
    """A sealed snack pack: flat crimped ends, a puffed middle; the top printed from top_img."""
    me = bpy.data.meshes.new(name); bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    bmesh.ops.subdivide_edges(bm, edges=bm.edges, cuts=seg, use_grid_fill=True)
    rnd = random.Random(hash(name) & 0xffff)
    for v in bm.verts:
        nx, ny, nz = v.co.x * 2, v.co.y * 2, v.co.z * 2
        fx = max(0.0, 1 - abs(nx) ** 8) ; fy = max(0.0, 1 - abs(ny) ** 10)
        endflat = 1.0 if abs(nx) < 1 - crimp else max(0.04, (1 - abs(nx)) / crimp)
        k = (fx * fy) ** 0.5 * endflat
        v.co = V((nx * L_ / 2, ny * W_ / 2, nz * H_ / 2 * max(0.04, k) * puff))
        v.co.z += (rnd.random() - 0.5) * H_ * 0.04 * wrinkle * 10 * k
    uvl = bm.loops.layers.uv.new('UVMap')
    for f in bm.faces:
        for l in f.loops:
            l[uvl].uv = (l.vert.co.x / L_ + 0.5, l.vert.co.y / W_ + 0.5)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(me); bm.free()
    ob = mgb.link(bpy.data.objects.new(name, me))
    mgb.shade_smooth(ob)
    m = mgb.image_mat(name + 'M', top_img, rough=rough) if top_img else mgb.mat(name + 'M', color, rough)
    p = mgb.principled(m)
    p.inputs['Coat Weight'].default_value = 0.3
    nt = m.node_tree
    tex = nt.nodes.new('ShaderNodeTexNoise'); tex.inputs['Scale'].default_value = 30; tex.inputs['Detail'].default_value = 6
    bump = nt.nodes.new('ShaderNodeBump'); bump.inputs['Strength'].default_value = wrinkle; bump.inputs['Distance'].default_value = 0.004
    nt.links.new(tex.outputs['Fac'], bump.inputs['Height']); nt.links.new(bump.outputs['Normal'], p.inputs['Normal'])
    mgb.assign(ob, m)
    return ob


def card(name, w, h, t, img, rough=0.4, coat=0.4):
    ob = mgb.box(name, (w, h, t), bev=min(w, h) * 0.05, seg=4)
    # top UVs from x, y (the bevel modifier keeps them)
    me = ob.data
    uvl = me.uv_layers.new(name='UVMap')
    for poly in me.polygons:
        for li in poly.loop_indices:
            co = me.vertices[me.loops[li].vertex_index].co
            uvl.data[li].uv = (co.x / w + 0.5, co.y / h + 0.5)
    mgb.assign(ob, mgb.image_mat(name + 'M', img, rough=rough, coat=coat))
    return ob


def top_uv(ob, w, h, cx=0, cy=0):
    me = ob.data
    uvl = me.uv_layers.new(name='UVMap')
    for poly in me.polygons:
        for li in poly.loop_indices:
            co = me.vertices[me.loops[li].vertex_index].co
            uvl.data[li].uv = ((co.x - cx) / w + 0.5, (co.y - cy) / h + 0.5)


def fabric(name, color, rough=0.85, scale=220, bump=0.35):
    m = mgb.mat(name, color, rough)
    nt = m.node_tree; p = mgb.principled(m)
    p.inputs['Sheen Weight'].default_value = 0.6
    w1 = nt.nodes.new('ShaderNodeTexWave'); w1.inputs['Scale'].default_value = scale; w1.wave_profile = 'SIN'
    w2 = nt.nodes.new('ShaderNodeTexWave'); w2.inputs['Scale'].default_value = scale; w2.bands_direction = 'Y'
    mx = nt.nodes.new('ShaderNodeMath'); mx.operation = 'MULTIPLY'
    nz = nt.nodes.new('ShaderNodeTexNoise'); nz.inputs['Scale'].default_value = 12
    ad = nt.nodes.new('ShaderNodeMath'); ad.operation = 'ADD'
    nt.links.new(w1.outputs['Fac'], mx.inputs[0]); nt.links.new(w2.outputs['Fac'], mx.inputs[1])
    nt.links.new(mx.outputs[0], ad.inputs[0]); nt.links.new(nz.outputs['Fac'], ad.inputs[1])
    b = nt.nodes.new('ShaderNodeBump'); b.inputs['Strength'].default_value = bump; b.inputs['Distance'].default_value = 0.003
    nt.links.new(ad.outputs[0], b.inputs['Height']); nt.links.new(b.outputs['Normal'], p.inputs['Normal'])
    return m


def glass_water():
    m = mgb.mat('Water', (0.86, 0.94, 1.0), rough=0.04, transmission=1.0, ior=1.34)
    return m


def torus(name, R, r, loc=(0, 0, 0), rot=(0, 0, 0), seg=48, ring=12):
    me = bpy.data.meshes.new(name); bm = bmesh.new()
    rows = []
    for i in range(seg):
        a = TAU * i / seg
        rows.append([bm.verts.new(((R + r * math.cos(TAU * k / ring)) * math.cos(a), (R + r * math.cos(TAU * k / ring)) * math.sin(a), r * math.sin(TAU * k / ring))) for k in range(ring)])
    for i in range(seg):
        for k in range(ring):
            bm.faces.new((rows[i][k], rows[(i + 1) % seg][k], rows[(i + 1) % seg][(k + 1) % ring], rows[i][(k + 1) % ring]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(me); bm.free()
    ob = mgb.link(bpy.data.objects.new(name, me)); ob.location = loc; ob.rotation_euler = rot
    return mgb.shade_smooth(ob)


def soft(ob, levels=2):
    mgb.subsurf(ob, levels); return mgb.shade_smooth(ob)


# ------------------------------------------------------------------ items (each returns its objects)

def bottle(name, length, r, label, cap=(0.12, 0.36, 0.78)):
    s = length / 0.30
    prof = [(0, 0), (r * 0.82, 0.0), (r, 0.012 * s)]
    z = 0.012 * s
    for k in range(3):  # grip ribs below the label
        prof += [(r, z + 0.016 * s), (r * 0.95, z + 0.021 * s), (r, z + 0.026 * s)]
        z += 0.026 * s
    zb = 0.095 * s
    prof += [(r, zb), (r, 0.2 * s), (r * 0.92, 0.225 * s), (r * 0.6, 0.25 * s), (r * 0.3, 0.262 * s), (0.014 * s, 0.268 * s), (0.014 * s, 0.276 * s), (0, 0.276 * s)]
    body = mgb.lathe(name + '_body', prof, 64)
    mgb.assign(body, glass_water())
    lab = band(name + '_label', r * 1.03, zb - 0.001, 0.19 * s)
    mgb.assign(lab, mgb.image_mat(name + '_lblM', L(label), rough=0.35, coat=0.6))
    capo = mgb.cyl(name + '_cap', 0.0165 * s, 0.022 * s, 40, loc=(0, 0, 0.287 * s), bev=0.002)
    mgb.assign(capo, mgb.mat('Cap', cap, 0.35, noise_bump=0.2, noise_scale=400))
    obs = [body, lab, capo]
    place(obs, rot=(0, math.pi / 2, 0))
    return obs


def water_2l():
    obs = bottle('w2', 0.31, 0.054, 'lbl_water_2l')
    place(obs, rot=(0, 0, math.radians(-14)))
    return obs


def water_500():
    obs = bottle('w5', 0.205, 0.033, 'lbl_water_500')
    place(obs, rot=(0, 0, math.radians(-6)))
    return obs


def rice_instant():
    tray = mgb.box('rice', (0.13, 0.11, 0.035), bev=0.012, seg=5)
    mgb.assign(tray, mgb.mat('PP', (0.95, 0.95, 0.93), 0.35, sss=0.2))
    film = mgb.plane('film', 0.124, 0.104, (0, 0, 0.0176))
    mgb.assign(film, mgb.image_mat('ricelbl', L('lbl_rice'), rough=0.25, coat=0.7))
    return place([tray, film], rot=(0, 0, math.radians(8)))


def canned():
    r, h = 0.043, 0.036
    body = mgb.lathe('can', [(0, 0), (r * 0.95, 0), (r, 0.003), (r, h - 0.003), (r * 0.96, h), (r * 0.9, h - 0.002), (0, h - 0.002)], 72)
    mgb.assign(body, mgb.mat('Tin', (0.85, 0.86, 0.88), 0.22, metal=1.0))
    lab = band('canlbl', r * 1.006, 0.005, h - 0.005)
    mgb.assign(lab, mgb.image_mat('canlblM', L('lbl_tuna'), rough=0.3, coat=0.5))
    ring = mgb.box('tab', (0.024, 0.012, 0.0012), loc=(0.012, 0, h - 0.0005), bev=0.004)
    mgb.assign(ring, mgb.mat('Tab', (0.8, 0.8, 0.82), 0.25, metal=1.0))
    rim = torus('rimring', r * 0.95, 0.0016, loc=(0, 0, h - 0.0008))
    mgb.assign(rim, mgb.mat('Rim', (0.8, 0.8, 0.82), 0.3, metal=1.0))
    return place([body, lab, ring, rim], rot=(math.radians(-38), 0, math.radians(10)))


def ramen():
    ob = pillow('ramen', 0.2, 0.135, 0.045, top_img=L('lbl_ramen'), rough=0.3, wrinkle=0.08)
    return place([ob], rot=(0, 0, math.radians(-4)))


def bars(old=False):
    ob = pillow('bars' + ('o' if old else ''), 0.13, 0.1, 0.035, top_img=L('lbl_bars_old' if old else 'lbl_bars'),
                rough=0.7 if old else 0.45, wrinkle=0.4 if old else 0.12)
    obs = [ob]
    if old:
        dust = mgb.principled(ob.active_material)
        dust.inputs['Coat Weight'].default_value = 0.0
    return place(obs, rot=(0, 0, math.radians(10 if old else -6)))


def radio():
    w, d, h = 0.165, 0.08, 0.05
    body = mgb.box('radio', (w, d, h), bev=0.008, seg=4)
    mgb.assign(body, mgb.mat('RadioBody', (0.09, 0.095, 0.1), 0.55, noise_bump=0.15, noise_scale=600))
    face = mgb.plane('radioface', w * 0.92, d * 0.84, (0, 0, h / 2 + 0.0015))
    mgb.assign(face, mgb.image_mat('radioFaceM', L('lbl_radio'), rough=0.5))
    bump = mgb.box('bumper', (w * 1.02, d * 1.04, h * 0.4), loc=(0, 0, -h * 0.1), bev=0.01)
    mgb.assign(bump, mgb.mat('Rubber', (0.85, 0.38, 0.08), 0.75))
    ant = mgb.cyl('antenna', 0.0035, 0.17, 16, loc=(-0.0, d / 2 - 0.006, h / 2 + 0.005), rot=(0, math.pi / 2, 0))
    mgb.assign(ant, mgb.mat('Chrome', (0.9, 0.9, 0.92), 0.12, metal=1.0))
    tip = mgb.cyl('antip', 0.005, 0.008, 16, loc=(0.085, d / 2 - 0.006, h / 2 + 0.005), rot=(0, math.pi / 2, 0))
    mgb.assign(tip, mgb.mat('Black', (0.02, 0.02, 0.02), 0.4))
    knob = mgb.cyl('tune', 0.012, 0.01, 32, loc=(w / 2 + 0.004, -0.01, 0.0), rot=(0, math.pi / 2, 0), bev=0.001)
    mgb.assign(knob, mgb.mat('KnobM', (0.2, 0.2, 0.21), 0.45, noise_bump=0.6, noise_scale=900))
    crank = mgb.box('crank', (0.06, 0.012, 0.008), loc=(-0.04, -d / 2 - 0.004, -0.004), bev=0.003)
    mgb.assign(crank, mgb.mat('Rubber2', (0.85, 0.38, 0.08), 0.6))
    return place([body, face, bump, ant, tip, knob, crank], rot=(math.radians(-6), 0, math.radians(-3)))


def battery(name, loc, rot, old=False):
    r, h = 0.0072, 0.05
    shell = mgb.cyl(name, r, h * 0.94, 40, bev=0.0008)
    if old:
        m = mgb.mat(name + 'M', (0.32, 0.28, 0.22), 0.7, noise_bump=0.6, noise_scale=200)
    else:
        m = mgb.mat(name + 'M', (0.06, 0.06, 0.07), 0.25, coat=0.8)
    mgb.assign(shell, m)
    cap = mgb.cyl(name + 'c', r * 0.98, h * 0.3, 40, loc=(0, 0, h * 0.33), bev=0.0006)
    mgb.assign(cap, mgb.mat(name + 'cm', (0.85, 0.55, 0.2) if not old else (0.55, 0.45, 0.3), 0.3, metal=0.4))
    nub = mgb.cyl(name + 'n', 0.0025, 0.002, 20, loc=(0, 0, h * 0.48))
    mgb.assign(nub, mgb.mat('Nub', (0.85, 0.85, 0.86), 0.2, metal=1.0))
    obs = [shell, cap, nub]
    if old:
        crust = mgb.cyl(name + 'k', 0.0045, 0.003, 14, loc=(0, 0, h * 0.49))
        mgb.assign(crust, mgb.mat('Crust', (0.92, 0.92, 0.86), 0.95, noise_bump=1.0, noise_scale=1200))
        obs.append(crust)
    e = bpy.data.objects.new(name + 'G', None); mgb.link(e)
    for o in obs: o.parent = e
    e.location = loc; e.rotation_euler = rot
    return obs


def batteries_aa():
    cardb = mgb.box('blistercard', (0.075, 0.11, 0.002), loc=(0, 0, 0.001), bev=0.003)
    top_uv(cardb, 0.075, 0.11)
    mgb.assign(cardb, mgb.mat('Card', (0.95, 0.75, 0.15), 0.5))
    obs = [cardb]
    for i in range(4):
        obs += battery('aa%d' % i, (-0.024 + i * 0.016, -0.005, 0.0095), (math.pi / 2, 0, 0))
    blister = mgb.box('blister', (0.07, 0.065, 0.017), loc=(0, -0.005, 0.0095), bev=0.004)
    mgb.assign(blister, mgb.mat('PET', (0.95, 0.97, 1.0), 0.05, transmission=1.0, ior=1.4))
    obs.append(blister)
    return place(obs, rot=(0, 0, math.radians(6)))


def batteries_old():
    obs = []
    spots = [((-0.02, 0.01, 0.0072), (math.pi / 2, 0, 0.3)), ((0.004, 0.018, 0.0072), (math.pi / 2, 0, -0.2)),
             ((0.022, -0.012, 0.0072), (math.pi / 2, 0, 1.3)), ((-0.012, -0.024, 0.0072), (math.pi / 2, 0, 1.9))]
    for i, (lo, ro) in enumerate(spots):
        obs += battery('old%d' % i, lo, ro, old=True)
    return place(obs)


def flashlight():
    prof = [(0, 0), (0.0125, 0), (0.0135, 0.004), (0.0135, 0.09), (0.0145, 0.095), (0.019, 0.115), (0.0195, 0.135), (0.0185, 0.14), (0, 0.14)]
    body = mgb.lathe('torch', prof, 64)
    m = mgb.mat('Anod', (0.04, 0.045, 0.05), 0.32, metal=0.85)
    nt = m.node_tree; p = mgb.principled(m)
    ch = nt.nodes.new('ShaderNodeTexChecker'); ch.inputs['Scale'].default_value = 300
    b = nt.nodes.new('ShaderNodeBump'); b.inputs['Strength'].default_value = 0.5; b.inputs['Distance'].default_value = 0.0006
    nt.links.new(ch.outputs['Fac'], b.inputs['Height']); nt.links.new(b.outputs['Normal'], p.inputs['Normal'])
    mgb.assign(body, m)
    lens = mgb.cyl('lens', 0.0172, 0.002, 48, loc=(0, 0, 0.1425))
    mgb.assign(lens, mgb.mat('Lens', (0.95, 0.97, 1.0), 0.02, transmission=1.0, ior=1.5))
    refl = mgb.lathe('refl', [(0.004, 0.128), (0.0168, 0.1395), (0.0168, 0.1396), (0.004, 0.1281)], 48)
    mgb.assign(refl, mgb.mat('Refl', (0.95, 0.95, 0.95), 0.05, metal=1.0))
    led = mgb.box('led', (0.004, 0.004, 0.001), loc=(0, 0, 0.1305))
    mgb.assign(led, mgb.mat('Led', (1, 0.95, 0.7), 0.3))
    sw = mgb.cyl('switch', 0.008, 0.006, 32, loc=(0, 0, -0.002))
    mgb.assign(sw, mgb.mat('RubSw', (0.02, 0.02, 0.02), 0.8))
    strap = mgb.cyl('lanyard', 0.002, 0.04, 8, loc=(0.0, 0.0, -0.022), rot=(0.4, 0, 0))
    mgb.assign(strap, mgb.mat('Cord', (0.15, 0.15, 0.17), 0.9))
    return place([body, lens, refl, led, sw, strap], rot=(math.pi / 2, 0, math.radians(-50)))


def powerbank():
    pb = mgb.box('pb', (0.1, 0.065, 0.016), bev=0.006, seg=6)
    mgb.assign(pb, mgb.mat('PBm', (0.13, 0.14, 0.15), 0.42, noise_bump=0.08, noise_scale=800))
    obs = [pb]
    for i in range(4):
        d = mgb.cyl('dot%d' % i, 0.0016, 0.0008, 16, loc=(0.03 + i * 0.006, -0.022, 0.0081))
        mgb.assign(d, mgb.mat('LedOn' if i < 3 else 'LedOff', (0.2, 0.6, 1.0) if i < 3 else (0.1, 0.1, 0.12), 0.3,
                              emission=((0.2, 0.6, 1.0), 6.0) if i < 3 else None))
        obs.append(d)
    port = mgb.box('port', (0.002, 0.012, 0.005), loc=(0.0501, 0, 0))
    mgb.assign(port, mgb.mat('Port', (0.01, 0.01, 0.01), 0.5))
    cable = mgb.cyl('cable', 0.002, 0.07, 12, loc=(0.072, 0.01, -0.004), rot=(0, math.pi / 2, 0.4))
    mgb.assign(cable, mgb.mat('Cable', (0.85, 0.85, 0.86), 0.6))
    obs += [port, cable]
    return place(obs, rot=(0, 0, math.radians(-8)))


def first_aid():
    obs = ph('medical_box')
    # the model's lid reads upside down from the front: turn the mesh data itself half round
    for o in obs:
        o.data.transform(mathutils.Matrix.Rotation(math.pi, 4, 'Z'))
        o.location.x, o.location.y = -o.location.x, -o.location.y
    return place(obs, rot=(0, 0, math.radians(2)), scale=0.62)


def meds():
    obs = []
    lids = mgb.box('lids', (0.15, 0.024, 0.004), loc=(0, 0, 0.022), bev=0.002)
    top_uv(lids, 0.15, 0.024)
    mgb.assign(lids, mgb.image_mat('pillsM', L('lbl_pills'), rough=0.25, coat=0.5))
    base = mgb.box('pillbase', (0.15, 0.026, 0.02), loc=(0, 0, 0.01), bev=0.003)
    mgb.assign(base, mgb.mat('PillBase', (0.92, 0.94, 0.96), 0.15, transmission=0.7, ior=1.45))
    obs += [lids, base]
    rnd = random.Random(4)
    for i in range(7):
        for k in range(2):
            p = mgb.cyl('pill%d%d' % (i, k), 0.0035, 0.0025, 16, loc=(-0.064 + i * 0.0214 + rnd.uniform(-0.003, 0.003), rnd.uniform(-0.005, 0.005), 0.004 + k * 0.003))
            mgb.assign(p, mgb.mat('Pill%d' % ((i + k) % 3), [(0.98, 0.98, 0.96), (0.95, 0.85, 0.6), (0.9, 0.5, 0.5)][(i + k) % 3], 0.5))
            obs.append(p)
    env = mgb.box('medenv', (0.11, 0.075, 0.004), loc=(0.0, -0.05, 0.002), bev=0.002)
    mgb.assign(env, mgb.mat('Paper', (0.96, 0.95, 0.9), 0.8, noise_bump=0.2))
    obs.append(env)
    return place(obs, rot=(0, 0, math.radians(-4)))


def kf_mask(name, loc, rot):
    me = bpy.data.meshes.new(name); bm = bmesh.new()
    bmesh.ops.create_grid(bm, x_segments=24, y_segments=12, size=0.5)
    for v in bm.verts:
        x, y = v.co.x * 2, v.co.y * 2
        half = 0.05 * (1 - 0.45 * abs(x) ** 2.2)
        v.co = V((x * 0.085, y * half, 0.024 * (1 - abs(y)) ** 0.8 * (1 - abs(x) ** 2.4) + 0.002))
    bm.to_mesh(me); bm.free()
    ob = mgb.link(bpy.data.objects.new(name, me))
    sol = ob.modifiers.new('Sol', 'SOLIDIFY'); sol.thickness = 0.0015
    mgb.shade_smooth(ob)
    mgb.assign(ob, fabric(name + 'M', (0.96, 0.97, 0.98), 0.9, scale=500, bump=0.15))
    ob.location = loc; ob.rotation_euler = rot
    obs = [ob]
    for sgn in (-1, 1):
        loop = torus(name + 'loop%d' % sgn, 0.026, 0.0012, loc=(loc[0] + sgn * 0.098, loc[1], loc[2] + 0.0015))
        loop.scale = (0.55, 1.0, 1.0)
        mgb.assign(loop, mgb.mat('Elastic', (0.94, 0.94, 0.95), 0.8))
        obs.append(loop)
    return obs


def masks():
    obs = kf_mask('mask2', (0.012, 0.03, 0.0), (0, 0, 0)) + kf_mask('mask', (0, 0, 0.008), (0, 0, 0))
    return place(obs, rot=(0, 0, math.radians(-10)))


def wipes():
    ob = pillow('wipes', 0.2, 0.12, 0.05, puff=1.0, crimp=0.05, top_img=L('lbl_wipes'), rough=0.4, wrinkle=0.05)
    lid = mgb.box('wipelid', (0.07, 0.04, 0.006), loc=(0.035, 0, 0.026), bev=0.008, seg=5)
    mgb.assign(lid, mgb.mat('Lid', (0.25, 0.6, 0.9), 0.3))
    return place([ob, lid], rot=(0, 0, math.radians(4)))


def tissue():
    obs = []
    for i, y in enumerate((-0.054, 0.054)):
        roll = mgb.lathe('roll%d' % i, [(0.021, 0), (0.054, 0), (0.056, 0.004), (0.056, 0.096), (0.054, 0.1), (0.021, 0.1), (0.021, 0.0)], 72)
        mgb.assign(roll, fabric('Paper%d' % i, (0.97, 0.97, 0.96), 0.95, scale=160, bump=0.25))
        core = mgb.lathe('core%d' % i, [(0.02, 0.001), (0.021, 0.001), (0.021, 0.099), (0.02, 0.099)], 48)
        mgb.assign(core, mgb.mat('Core%d' % i, (0.62, 0.48, 0.32), 0.8))
        e = bpy.data.objects.new('rg%d' % i, None); mgb.link(e)
        roll.parent = e; core.parent = e
        e.rotation_euler = (0, 0, 0); e.location = (y * 1.06, 0.0, 0.0)
        obs += [roll, core]
    return place(obs, rot=(math.radians(-24), 0, math.radians(-3)))


def trash_bags():
    roll = mgb.cyl('trashroll', 0.032, 0.11, 64, rot=(0, math.pi / 2, 0), bev=0.004)
    m = mgb.mat('BagFilm', (0.02, 0.02, 0.025), 0.22, coat=0.6, noise_bump=0.4, noise_scale=40)
    mgb.assign(roll, m)
    bandv = band('trashband', 0.0335, -0.022, 0.022)
    bandv.rotation_euler = (0, math.pi / 2, 0)
    mgb.assign(bandv, mgb.image_mat('trashlbl', L('lbl_trash'), rough=0.6, mapping=((0, 0), (1, 1))))
    tail = mgb.plane('tail', 0.05, 0.06, (0.0, -0.04, 0.0), subdiv=10)
    for v in tail.data.vertices:
        v.co.z = 0.004 * math.sin(v.co.x * 120) - v.co.y * 0.4
    mgb.assign(tail, m)
    tail.location = (0.02, -0.03, 0.004)
    return place([roll, bandv, tail], rot=(0, 0, math.radians(-12)))


def foil(name, w, h, t, gold=False):
    ob = mgb.box(name, (w, h, t), bev=0.003)
    me = ob.data
    bm = bmesh.new(); bm.from_mesh(me)
    bmesh.ops.subdivide_edges(bm, edges=bm.edges, cuts=14, use_grid_fill=True)
    rnd = random.Random(11)
    for v in bm.verts:
        if v.co.z > 0:
            v.co.z += rnd.uniform(-0.0012, 0.0012)
    bm.to_mesh(me); bm.free()
    m = mgb.mat(name + 'M', (0.95, 0.83, 0.45) if gold else (0.9, 0.91, 0.93), 0.18, metal=1.0, noise_bump=0.8, noise_scale=60)
    mgb.assign(ob, m)
    return ob


def blanket():
    f = foil('foil', 0.12, 0.1, 0.014)
    sleeve = mgb.box('sleeve', (0.126, 0.106, 0.018), bev=0.004)
    mgb.assign(sleeve, mgb.mat('Sleeve', (0.96, 0.97, 1.0), 0.06, transmission=0.85, ior=1.4))
    gold = foil('gold', 0.12, 0.022, 0.0145, gold=True)
    gold.location = (0, -0.045, 0.0)
    return place([f, gold, sleeve], rot=(0, 0, math.radians(7)))


def raincoat():
    folded = pillow('poncho', 0.12, 0.1, 0.03, crimp=0.02, color=(0.98, 0.78, 0.08), rough=0.35, wrinkle=0.3)
    cord = mgb.cyl('pcord', 0.0018, 0.08, 10, loc=(0.0, -0.035, 0.016), rot=(0, math.pi / 2, 0.2))
    mgb.assign(cord, mgb.mat('PCord', (0.9, 0.9, 0.9), 0.7))
    seam = mgb.box('pseam', (0.12, 0.004, 0.002), loc=(0, 0.02, 0.016))
    mgb.assign(seam, mgb.mat('PSeam', (0.85, 0.66, 0.05), 0.5))
    return place([folded, cord, seam], rot=(0, 0, math.radians(-8)))


def folded(name, w, d, t, seed, droop=0.006, crease=()):
    """A folded garment: a soft slab whose top sags between its folded edges, with a few shallow creases across it.
    Keep droop well under t / 2, or the sides' rows crowd together and fold over."""
    me = bpy.data.meshes.new(name); bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    bmesh.ops.subdivide_edges(bm, edges=bm.edges, cuts=22, use_grid_fill=True)
    rnd = random.Random(seed)
    waves = [(rnd.uniform(9, 22), rnd.uniform(0, TAU), rnd.uniform(-1, 1), rnd.uniform(-1, 1)) for _ in range(5)]
    for v in bm.verts:
        x, y, z = v.co.x * w, v.co.y * d, v.co.z * t
        # the plan's corners round off (a fold is a curve, not a cut), the sides bulge a little
        cx_, cy_ = 2 * abs(v.co.x), 2 * abs(v.co.y)
        k = max(0.0, (cx_ - 0.8) / 0.2) * max(0.0, (cy_ - 0.8) / 0.2)
        x *= 1 - 0.06 * k; y *= 1 - 0.06 * k
        if v.co.z > 0:
            up = 2 * v.co.z  # 0 at mid-height .. 1 on top: the sides ease into the sag instead of folding over
            ex, ey = 1 - cx_ ** 3, 1 - cy_ ** 3
            dz = -droop * (1 - ex * ey)  # the top rounds off into the folded edges
            for f, ph, dx, dy in waves:
                dz += math.sin((x * dx + y * dy) * f + ph) * 0.0012
            for cx, cy, ang, L_ in crease:
                tx, ty = math.cos(ang), math.sin(ang)
                along = (x - cx) * tx + (y - cy) * ty
                across = -(x - cx) * ty + (y - cy) * tx
                if abs(along) < L_:
                    dz -= 0.0025 * math.exp(-(across / 0.004) ** 2) * (1 - (along / L_) ** 2)
            z += dz * up
        v.co = V((x, y, z + t / 2))
    bm.to_mesh(me); bm.free()
    ob = mgb.link(bpy.data.objects.new(name, me))
    mgb.subsurf(ob, 1)  # no bevel on top: on a dense grid it folds faces into each other; the subsurf rounds the edges
    return mgb.shade_smooth(ob)


def clothes():
    """A change of clothes: a folded heather-grey T-shirt (rib collar, sleeve folds) on folded navy trousers, a rolled
    pair of socks beside them. Knit jersey and woven twill from the Poly Haven cloth scans."""
    jersey = mgb.scan_cloth(TEX, 'Jersey', 'cotton_jersey', (0.6, 0.62, 0.65), 0.92, tile=0.6, bump=0.9, sheen=0.5)         or fabric('Jersey', (0.62, 0.64, 0.67), 0.95, scale=260, bump=0.3)
    twill = mgb.scan_cloth(TEX, 'Twill', 'bi_stretch', (0.13, 0.17, 0.27), 0.85, tile=0.45, bump=0.9, sheen=0.25)         or fabric('Twill', (0.13, 0.17, 0.27), 0.9, scale=300, bump=0.4)
    rib = mgb.scan_cloth(TEX, 'Rib', 'cotton_jersey', (0.46, 0.48, 0.51), 0.95, tile=0.15, bump=1.0, sheen=0.4)         or fabric('Rib', (0.46, 0.48, 0.51), 0.95, scale=600, bump=0.6)
    sock_m = mgb.scan_cloth(TEX, 'Sock', 'cotton_jersey', (0.2, 0.24, 0.36), 0.95, tile=0.1, bump=0.8, sheen=0.4)         or fabric('Sock', (0.2, 0.24, 0.36), 0.95, scale=180, bump=0.6)
    pants = folded('pants', 0.25, 0.18, 0.03, 4, droop=0.01, crease=((0.0, 0.02, 0.0, 0.1),))
    pants.location = (0.012, 0.012, 0.0)
    mgb.assign(pants, twill)
    waist = mgb.box('waist', (0.236, 0.02, 0.03), loc=(0.012, 0.012 + 0.09 - 0.014, 0.0165), bev=0.006, seg=3)  # inside the fold's outline
    mgb.assign(waist, twill)
    shirt = folded('shirt', 0.22, 0.16, 0.026, 7, droop=0.008,  # under t/2: the sides stay evenly spaced
                   crease=((-0.055, 0.0, math.radians(92), 0.06), (0.055, 0.0, math.radians(88), 0.06), (0.0, -0.035, 0.0, 0.08)))
    shirt.location = (-0.008, -0.004, 0.03)
    mgb.assign(shirt, jersey)
    # the rib collar: a flattened U at the top of the folded front, the back neck tape inside it
    collar = []
    for i in range(25):
        a = math.pi * i / 24
        collar.append((-0.008 + 0.04 * math.cos(a), -0.004 + 0.062 - 0.026 * math.sin(a), 0.03 + 0.0238))  # on the shirt's top, the rib standing proud
    cl = mgb.link(bpy.data.objects.new('collar', bpy.data.meshes.new('collar')))
    me = cl.data; bm = bmesh.new()
    rows = []
    for (x, y, z) in collar:
        cx, cy = -0.008, -0.004 + 0.06
        dx, dy = x - cx, y - cy
        n = math.hypot(dx, dy) or 1
        q = 0.0045
        rows.append([bm.verts.new((x - dx / n * q, y - dy / n * q, z)), bm.verts.new((x + dx / n * q, y + dy / n * q, z)),
                     bm.verts.new((x + dx / n * q, y + dy / n * q, z + 0.0035)), bm.verts.new((x - dx / n * q, y - dy / n * q, z + 0.0035))])
    for r0, r1 in zip(rows[:-1], rows[1:]):
        for k in range(4):
            j = (k + 1) % 4
            bm.faces.new((r0[k], r0[j], r1[j], r1[k]))
    bm.faces.new(list(reversed(rows[0]))); bm.faces.new(rows[-1])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(me); bm.free()
    mgb.bevel(cl, 0.0012, 2); mgb.shade_smooth(cl)
    mgb.assign(cl, rib)
    # the back of the neck inside the collar: the shirt's inside, in shade
    neck = mgb.box('neck', (0.07, 0.016, 0.002), loc=(-0.008, -0.004 + 0.058, 0.03 + 0.0252), bev=0.0008)
    mgb.assign(neck, mgb.mat('NeckIn', (0.3, 0.31, 0.33), 0.95))
    # rolled socks: two ribbed rolls tucked together
    obs = [pants, waist, shirt, cl, neck]
    # rolled socks: a pair balled up, the cuff of one turned back over the roll
    me = bpy.data.meshes.new('socks'); bm = bmesh.new()
    bmesh.ops.create_uvsphere(bm, u_segments=40, v_segments=24, radius=1.0)
    for v in bm.verts:
        v.co = V((v.co.x * 0.04, v.co.y * 0.03, v.co.z * 0.02 + 0.02))
    bm.to_mesh(me); bm.free()
    sk = mgb.shade_smooth(mgb.link(bpy.data.objects.new('socks', me)))
    sk.location = (0.15, -0.02, 0.0)
    mgb.assign(sk, sock_m)
    cuff = mgb.cyl('cuff', 0.0205, 0.024, 48, loc=(0.168, -0.02, 0.02), rot=(0, math.pi / 2, 0), bev=0.004)
    cuff.data.transform(mathutils.Matrix.Diagonal((1.0, 1.5, 1.0, 1.0)))  # round the flattened roll (applied)
    mgb.subsurf(cuff, 1)
    mgb.assign(cuff, rib)
    obs += [sk, cuff]
    return place(obs, rot=(0, 0, math.radians(-4)))


def hygiene_kit():
    pouch = pillow('pouch', 0.2, 0.1, 0.06, crimp=0.02, color=(0.1, 0.18, 0.32), rough=0.7, wrinkle=0.15)
    mgb.assign(pouch, fabric('Nylon', (0.1, 0.18, 0.32), 0.6, scale=600, bump=0.2))
    zip_ = mgb.box('zip', (0.19, 0.006, 0.004), loc=(0, 0.0, 0.03), bev=0.001)
    mgb.assign(zip_, mgb.mat('Zip', (0.03, 0.03, 0.035), 0.4))
    pull = mgb.box('pull', (0.012, 0.022, 0.003), loc=(0.07, -0.012, 0.032), bev=0.002)
    mgb.assign(pull, mgb.mat('Pull', (0.7, 0.7, 0.72), 0.25, metal=1.0))
    brush = mgb.box('brush', (0.17, 0.012, 0.008), loc=(0.0, 0.07, 0.006), bev=0.004, seg=4)
    mgb.assign(brush, mgb.mat('Brush', (0.25, 0.7, 0.75), 0.25, transmission=0.3))
    bristle = mgb.box('bristle', (0.025, 0.01, 0.01), loc=(0.07, 0.07, 0.013), bev=0.002)
    mgb.assign(bristle, mgb.mat('Bristle', (0.95, 0.95, 0.95), 0.8, noise_bump=1, noise_scale=1500))
    tube = pillow('tube', 0.11, 0.032, 0.022, crimp=0.12, color=(0.95, 0.95, 0.96), rough=0.3, wrinkle=0.05)
    tube.location = (0.0, -0.075, 0.0)
    tcap = mgb.cyl('tcap', 0.009, 0.016, 24, loc=(-0.063, -0.075, 0.009), rot=(0, math.pi / 2, 0))
    mgb.assign(tcap, mgb.mat('TCap', (0.85, 0.15, 0.2), 0.3))
    return place([pouch, zip_, pull, brush, bristle, tube, tcap], rot=(0, 0, math.radians(-5)))


def whistle():
    body = mgb.box('whistle', (0.055, 0.018, 0.014), bev=0.006, seg=5)
    mgb.assign(body, mgb.mat('Orange', (1.0, 0.42, 0.05), 0.35))
    ring = torus('wring', 0.009, 0.0014, loc=(-0.036, 0, 0))
    mgb.assign(ring, mgb.mat('Steel', (0.8, 0.8, 0.82), 0.25, metal=1.0))
    slot = mgb.box('slot', (0.012, 0.012, 0.003), loc=(0.02, 0, 0.007))
    mgb.assign(slot, mgb.mat('Dark', (0.05, 0.02, 0.0), 0.6))
    obs = [body, ring, slot]
    pts = [(-0.046 - 0.022 * math.sin(i * 0.45), 0.022 - 0.022 * math.cos(i * 0.45), 0.0015) for i in range(15)]
    for i in range(len(pts) - 1):
        a, b = V(pts[i]), V(pts[i + 1])
        c = mgb.cyl('lan%d' % i, 0.0022, (b - a).length * 1.05, 8, loc=(a + b) / 2)
        c.rotation_euler = (b - a).to_track_quat('Z', 'Y').to_euler()
        mgb.assign(c, mgb.mat('Lan', (0.1, 0.3, 0.75), 0.8))
        obs.append(c)
    return place(obs, rot=(0, 0, math.radians(25)))


def tape():
    obs = ph('medical_tape')
    for o in obs:
        mgb.assign(o, fabric('Duct', (0.62, 0.63, 0.66), 0.4, scale=90, bump=0.25))
        mgb.principled(o.active_material).inputs['Metallic'].default_value = 0.6
    return place(obs, rot=(0, 0, 0), scale=2.4)


def water_jug():
    obs = ph('plastic_bottle_gallon')
    for o in obs:
        p = mgb.principled(o.active_material)
    return place(obs, rot=(math.pi / 2, 0, math.radians(90)), scale=0.85)


def candles():
    obs = []
    for i, (x, y) in enumerate(((-0.012, -0.012), (0.012, -0.012), (0.0, 0.01))):
        c = mgb.cyl('candle%d' % i, 0.011, 0.12, 40, bev=0.002)
        mgb.assign(c, mgb.mat('Wax', (0.97, 0.95, 0.9), 0.45, sss=0.4))
        w = mgb.cyl('wick%d' % i, 0.0012, 0.012, 8, loc=(0, 0, 0.064))
        mgb.assign(w, mgb.mat('Wick', (0.08, 0.06, 0.05), 0.9))
        e = bpy.data.objects.new('cg%d' % i, None); mgb.link(e)
        c.parent = e; w.parent = e
        e.rotation_euler = (0, math.pi / 2, 0); e.location = (0, y * 1.6, 0.011 + (0.018 if i == 2 else 0))
        obs += [c, w]
    twine = torus('twine', 0.036, 0.0022)
    twine.rotation_euler = (0, math.pi / 2, 0); twine.scale = (0.85, 0.95, 1)
    twine.location = (0, 0, 0.022)
    mgb.assign(twine, mgb.mat('Twine', (0.6, 0.45, 0.28), 0.95, noise_bump=0.8, noise_scale=500))
    obs.append(twine)
    return place(obs, rot=(0, 0, math.radians(-20)))


def gas_stove():
    w, d, h = 0.34, 0.27, 0.09
    body = mgb.box('stove', (w, d, h), bev=0.01, seg=4)
    mgb.assign(body, mgb.mat('StoveBody', (0.72, 0.73, 0.75), 0.28, metal=0.9, noise_bump=0.05))
    top = mgb.box('stovetop', (w * 0.96, d * 0.94, 0.004), loc=(0, 0, h / 2), bev=0.006)
    mgb.assign(top, mgb.mat('Enamel', (0.03, 0.03, 0.035), 0.18, coat=0.8))
    burner = mgb.lathe('burner', [(0, 0), (0.05, 0), (0.05, 0.01), (0.03, 0.016), (0, 0.016)], 64, loc=(0.03, 0.01, h / 2))
    mgb.assign(burner, mgb.mat('Burner', (0.25, 0.24, 0.22), 0.5, metal=0.8, noise_bump=0.3))
    obs = [body, top, burner]
    for k in range(4):
        a = k * math.pi / 2 + math.pi / 4
        arm = mgb.box('grate%d' % k, (0.075, 0.01, 0.012), loc=(0.03 + 0.055 * math.cos(a), 0.01 + 0.055 * math.sin(a), h / 2 + 0.02), rot=(0, 0, a), bev=0.002)
        mgb.assign(arm, mgb.mat('Grate', (0.05, 0.05, 0.05), 0.6, metal=0.6))
        obs.append(arm)
    lid = mgb.box('cartlid', (0.1, d * 0.9, 0.004), loc=(-w / 2 + 0.06, 0, h / 2 + 0.002), bev=0.003)
    mgb.assign(lid, mgb.mat('LidSilver', (0.6, 0.61, 0.63), 0.45, metal=1.0, noise_bump=0.1))
    knob = mgb.cyl('sknob', 0.016, 0.02, 32, loc=(w / 2 - 0.05, -d / 2 - 0.01, 0.0), rot=(math.pi / 2, 0, 0), bev=0.003)
    mgb.assign(knob, mgb.mat('Knob', (0.05, 0.05, 0.05), 0.4))
    obs += [lid, knob]
    return place(obs, rot=(0, 0, math.radians(-3)))


def butane():
    obs = []
    for i in range(4):
        r, h = 0.033, 0.19
        can = mgb.lathe('bcan%d' % i, [(0, 0), (r, 0), (r, h * 0.93), (r * 0.6, h * 0.98), (0.009, h), (0, h)], 56)
        mgb.assign(can, mgb.mat('BTin', (0.85, 0.86, 0.88), 0.25, metal=1.0))
        lab = band('blbl%d' % i, r * 1.005, 0.01, h * 0.9)
        mgb.assign(lab, mgb.image_mat('blblM%d' % i, L('lbl_butane'), rough=0.3, coat=0.6, mapping=((i * 0.27, 0), (1, 1))))
        capo = mgb.cyl('bcap%d' % i, 0.012, 0.02, 24, loc=(0, 0, h + 0.006))
        mgb.assign(capo, mgb.mat('BCap', (0.9, 0.4, 0.1), 0.4))
        e = bpy.data.objects.new('bg%d' % i, None); mgb.link(e)
        for o in (can, lab, capo): o.parent = e
        e.rotation_euler = (0, math.pi / 2, 0); e.location = (-0.1 + (0.012 if i % 2 else 0), -0.1 + i * 0.067, r)
        obs += [can, lab, capo]
    wrap = mgb.box('shrink', (0.235, 0.27, 0.07), loc=(0.005, 0.0, 0.035), bev=0.02)
    mgb.assign(wrap, mgb.mat('Shrink', (0.96, 0.97, 1.0), 0.08, transmission=0.9, ior=1.4, noise_bump=0.3, noise_scale=20))
    obs.append(wrap)
    return place(obs, rot=(0, 0, math.radians(2)))


def cash():
    env = card('env', 0.16, 0.11, 0.003, L('lbl_envelope'), rough=0.85, coat=0.0)
    obs = [env]
    for i in range(3):
        n = mgb.box('note%d' % i, (0.13, 0.065, 0.0004), loc=(0.01 + i * 0.006, 0.05 + i * 0.004, -0.001 - i * 0.0005), rot=(0, 0, 0.06 * (i - 1)), bev=0.001)
        mgb.assign(n, mgb.mat('Note%d' % i, [(0.72, 0.82, 0.66), (0.86, 0.78, 0.55), (0.7, 0.8, 0.86)][i], 0.8, noise_bump=0.3))
        obs.append(n)
    return place(obs, rot=(0, 0, math.radians(-7)))


def contact_card():
    c = card('contact', 0.1, 0.0625, 0.0012, L('lbl_contact'), rough=0.2, coat=0.9)
    return place([c], rot=(0, 0, math.radians(5)))


def id_card():
    c = card('idcard', 0.0856, 0.054, 0.0009, L('lbl_id'), rough=0.25, coat=0.8)
    return place([c], rot=(0, 0, math.radians(-6)))


def doc_copies():
    paper = card('doc', 0.105, 0.14, 0.002, L('lbl_doc'), rough=0.85, coat=0.0)
    sleeve = mgb.box('lholder', (0.112, 0.148, 0.004), loc=(0, 0, 0.0), bev=0.002)
    mgb.assign(sleeve, mgb.mat('LHolder', (0.85, 0.93, 1.0), 0.08, transmission=0.85, ior=1.45))
    paper2 = mgb.box('doc2', (0.105, 0.14, 0.0015), loc=(0.006, 0.004, -0.0012), rot=(0, 0, 0.04))
    mgb.assign(paper2, mgb.mat('Paper2', (0.96, 0.96, 0.93), 0.85))
    return place([paper, sleeve, paper2], rot=(0, 0, math.radians(-6)))


def container(name, w, d, h, lid_col, food):
    base = mgb.box(name, (w, d, h), bev=0.01, seg=5)
    mgb.assign(base, mgb.mat(name + 'M', (0.95, 0.96, 0.97), 0.08, transmission=0.85, ior=1.45))
    inside = mgb.box(name + 'food', (w * 0.9, d * 0.88, h * 0.7), loc=(0, 0, -h * 0.1), bev=0.008, seg=4)
    mgb.assign(inside, food)
    lid = mgb.box(name + 'lid', (w * 1.03, d * 1.03, 0.008), loc=(0, 0, h / 2 + 0.003), bev=0.004, seg=4)
    mgb.assign(lid, mgb.mat(name + 'LidM', lid_col, 0.35, transmission=0.4, ior=1.45))
    obs = [base, inside, lid]
    for k, (x, y, rz) in enumerate(((w / 2 + 0.004, 0, 0), (-w / 2 - 0.004, 0, 0), (0, d / 2 + 0.004, math.pi / 2), (0, -d / 2 - 0.004, math.pi / 2))):
        t = mgb.box(name + 'tab%d' % k, (0.006, 0.03, 0.012), loc=(x, y, h / 2 - 0.004), rot=(0, 0, rz), bev=0.002)
        mgb.assign(t, mgb.mat(name + 'TabM', lid_col, 0.35))
        obs.append(t)
    return obs


def fridge_food():
    food = mgb.mat('Kimchi', (0.75, 0.18, 0.08), 0.35, noise_bump=1.2, noise_scale=40, sss=0.3)
    return place(container('banchan', 0.12, 0.09, 0.05, (0.2, 0.55, 0.35), food), rot=(math.radians(-6), 0, math.radians(6)))


def cooked_meat():
    food = mgb.mat('Meat', (0.36, 0.19, 0.1), 0.4, noise_bump=1.0, noise_scale=25, sss=0.2)
    return place(container('meatbox', 0.12, 0.09, 0.045, (0.85, 0.55, 0.2), food), rot=(math.radians(-6), 0, math.radians(-8)))


def towel():
    me = bpy.data.meshes.new('towelroll'); bm = bmesh.new()
    n = 160
    prev = None
    for k in range(n + 1):
        a = k / n * 3.2 * TAU
        r = 0.012 + 0.0055 * a / TAU * 2.2
        ring = [bm.verts.new((r * math.cos(a), x, r * math.sin(a))) for x in (-0.085, 0.085)]
        if prev:
            bm.faces.new((prev[0], prev[1], ring[1], ring[0]))
        prev = ring
    bm.to_mesh(me); bm.free()
    ob = mgb.link(bpy.data.objects.new('towel', me))
    sol = ob.modifiers.new('Sol', 'SOLIDIFY'); sol.thickness = 0.005
    mgb.shade_smooth(ob)
    mgb.assign(ob, fabric('Terry', (0.55, 0.72, 0.82), 0.98, scale=700, bump=0.9))
    return place([ob], rot=(math.radians(-38), 0, math.radians(90 - 14)))


def photo_album():
    cover = mgb.box('album', (0.2, 0.15, 0.03), bev=0.004, seg=3)
    mgb.assign(cover, fabric('Linen', (0.42, 0.28, 0.2), 0.9, scale=400, bump=0.3))
    pages = mgb.box('pages', (0.19, 0.145, 0.024), loc=(0.004, 0, 0))
    mgb.assign(pages, mgb.mat('Pages', (0.95, 0.93, 0.88), 0.8))
    photo = mgb.box('photo', (0.07, 0.05, 0.0008), loc=(0.07, 0.06, 0.0154), rot=(0, 0, 0.25))
    mgb.assign(photo, mgb.mat('Photo', (0.55, 0.62, 0.7), 0.15, coat=0.8))
    lbl = mgb.box('albumlbl', (0.07, 0.025, 0.0008), loc=(-0.03, -0.02, 0.0153))
    mgb.assign(lbl, mgb.mat('AlbumLbl', (0.9, 0.86, 0.75), 0.7))
    return place([cover, pages, photo, lbl], rot=(0, 0, math.radians(-5)))


def aid_chair_batt():
    b = mgb.box('cbatt', (0.2, 0.1, 0.06), bev=0.008, seg=4)
    mgb.assign(b, mgb.mat('CBatt', (0.07, 0.075, 0.08), 0.45, noise_bump=0.1, noise_scale=500))
    handle = mgb.box('chandle', (0.09, 0.016, 0.016), loc=(0, 0.0, 0.035), bev=0.006)
    mgb.assign(handle, mgb.mat('CHandle', (0.15, 0.15, 0.16), 0.6))
    plate = mgb.box('cplate', (0.06, 0.04, 0.001), loc=(-0.06, -0.02, 0.0302))
    mgb.assign(plate, mgb.mat('CPlate', (0.85, 0.82, 0.2), 0.5))
    obs = [b, handle, plate]
    for i in range(4):
        d = mgb.cyl('cled%d' % i, 0.003, 0.001, 16, loc=(0.05 + i * 0.01, -0.03, 0.0305))
        mgb.assign(d, mgb.mat('CLed%d' % i, (0.2, 0.9, 0.3), 0.3, emission=((0.2, 0.9, 0.3), 5.0) if i < 3 else None))
        obs.append(d)
    plug = mgb.box('cplug', (0.02, 0.03, 0.02), loc=(0.11, 0.02, 0.0), bev=0.003)
    mgb.assign(plug, mgb.mat('CPlug', (0.8, 0.2, 0.15), 0.5))
    obs.append(plug)
    return place(obs, rot=(0, 0, math.radians(-4)))


def aid_hearing_batt():
    c = card('hcard', 0.075, 0.075 * 320 / 512, 0.0015, L('lbl_hearing'), rough=0.4, coat=0.5)
    obs = [c]
    for i in range(6):
        x = -0.025 + (i % 3) * 0.025
        y = -0.004 - (i // 3) * 0.018 + 0.006
        cell = mgb.cyl('hcell%d' % i, 0.0039, 0.0054, 32, loc=(x, y, 0.0035), bev=0.0005)
        mgb.assign(cell, mgb.mat('HCell', (0.82, 0.82, 0.84), 0.2, metal=1.0))
        tab = mgb.cyl('htab%d' % i, 0.0045, 0.0005, 24, loc=(x, y, 0.0064))
        mgb.assign(tab, mgb.mat('HTab', (0.95, 0.55, 0.1), 0.5))
        obs += [cell, tab]
    return place(obs, rot=(0, 0, math.radians(6)))


def aid_memo():
    obs = ph('office_notepads', keep=['yellow_pad'])
    place(obs, scale=0.42)
    pen = mgb.cyl('pen', 0.0045, 0.14, 24, rot=(0, math.pi / 2, 0.5), loc=(0.02, 0.0, 0.012), bev=0.001)
    mgb.assign(pen, mgb.mat('Pen', (0.1, 0.25, 0.65), 0.3, coat=0.6))
    clip = mgb.box('penclip', (0.04, 0.003, 0.002), loc=(0.0, 0.0, 0.017), rot=(0, 0, 0.5))
    mgb.assign(clip, mgb.mat('ClipM', (0.8, 0.8, 0.82), 0.2, metal=1.0))
    lo, hi = mgb.bounds(obs)
    pen.location.z = hi.z + 0.0045; clip.location.z = hi.z + 0.009
    return place(obs + [pen, clip], rot=(0, 0, math.radians(-8)))


def aid_glasses():
    obs = ph('round_spectacles')
    case = mgb.box('gcase', (0.16, 0.065, 0.035), loc=(0, -0.0, 0), bev=0.016, seg=6)
    mgb.assign(case, fabric('CaseM', (0.15, 0.2, 0.3), 0.6, scale=800, bump=0.1))
    place(obs, rot=(0, 0, math.radians(0)))
    lo, hi = mgb.bounds(obs)
    for o in obs:
        pass
    grp = obs[0].parent
    grp.location += V((0.0, 0.06, 0.0))
    case.location = (0, -0.03, 0.0175)
    return place(obs + [case], rot=(0, 0, math.radians(-5)))


ITEMS = {
    'water_2l': (water_2l, (3, 2)), 'water_500': (water_500, (2, 1)), 'rice_instant': (rice_instant, (1, 1)),
    'canned': (canned, (1, 1)), 'ramen': (ramen, (2, 1)), 'bars': (lambda: bars(False), (1, 1)),
    'old_bars': (lambda: bars(True), (1, 1)), 'radio': (radio, (2, 1)), 'batteries_aa': (batteries_aa, (1, 1)),
    'batteries_old': (batteries_old, (1, 1)), 'flashlight': (flashlight, (1, 1)), 'powerbank': (powerbank, (1, 1)),
    'first_aid': (first_aid, (3, 1)), 'meds': (meds, (1, 1)), 'masks': (masks, (1, 1)), 'wipes': (wipes, (2, 1)),
    'tissue': (tissue, (2, 1)), 'trash_bags': (trash_bags, (1, 1)), 'blanket': (blanket, (1, 1)),
    'raincoat': (raincoat, (1, 1)), 'clothes': (clothes, (3, 2)), 'hygiene_kit': (hygiene_kit, (2, 1)),
    'whistle': (whistle, (1, 1)), 'tape': (tape, (1, 1)), 'water_jug': (water_jug, (2, 1)), 'candles': (candles, (1, 1)),
    'gas_stove': (gas_stove, (4, 3)), 'butane': (butane, (2, 2)), 'cash': (cash, (1, 1)),
    'contact_card': (contact_card, (1, 1)), 'doc_copies': (doc_copies, (1, 1)), 'id_card': (id_card, (1, 1)),
    'fridge_food': (fridge_food, (1, 1)), 'cooked_meat': (cooked_meat, (1, 1)), 'towel': (towel, (2, 1)),
    'photo_album': (photo_album, (2, 1)), 'aid_chair_batt': (aid_chair_batt, (2, 1)),
    'aid_hearing_batt': (aid_hearing_batt, (1, 1)), 'aid_memo': (aid_memo, (1, 1)), 'aid_glasses': (aid_glasses, (1, 1)),
}

GLASSY = {'batteries_aa', 'masks', 'blanket', 'raincoat', 'butane', 'doc_copies', 'fridge_food', 'cooked_meat', 'meds'}
KEY = {}
WATERY = {'water_2l', 'water_500'}
stats = {}
for iid, (fn, cells) in ITEMS.items():
    if ONLY and iid not in ONLY:
        continue
    mgb.reset(128)
    # see-through plastic shows the bag behind it only where an item has some (elsewhere a glassy edge can read as a rim)
    bpy.context.scene.cycles.film_transparent_glass = iid in GLASSY
    if iid in WATERY:
        # water seen through: the bag's lining, lit (a dark see-through bottle read as cola on the lining)
        bg = [n for n in bpy.context.scene.world.node_tree.nodes if n.type == 'BACKGROUND'][0]
        bg.inputs['Color'].default_value = (0.42, 0.5, 0.58, 1)
        bg.inputs['Strength'].default_value = 0.9
    obs = [o for o in fn() if o.type == 'MESH']
    lo, hi = mgb.bounds(obs)
    size = max(hi - lo)
    mgb.studio(scale=max(0.25, size * 2.2), center=(lo + hi) / 2, key=KEY.get(iid, 16))
    mgb.shadow_catcher(size=size * 12, z=lo.z)
    mgb.ortho_frame(obs, cells, tilt_deg=16, margin=1.12, res=256)
    mgb.render(os.path.join(OUT, iid + '.png'))
    dg = bpy.context.evaluated_depsgraph_get()
    tris = 0
    for o in obs:
        eo = o.evaluated_get(dg); me = eo.to_mesh(); me.calc_loop_triangles(); tris += len(me.loop_triangles); eo.to_mesh_clear()
    stats[iid] = (tris, [round(x, 3) for x in (hi - lo)])
    print('ITEM', iid, cells, stats[iid])
    if SAVE and len(ONLY) == 1:
        bpy.ops.wm.save_as_mainfile(filepath=SAVE)

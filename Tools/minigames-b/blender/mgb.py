# Shared helpers for the minigames-b offline renders (Blender 5.2, headless, Cycles).
# The minigame screens are uGUI, so their "3D" items are offline Cycles renders of real models: each item photo is
# drawn at its bag-grid aspect (128 px a cell) on a transparent background with a soft contact shadow, so a piece in
# the grid reads as the thing lying in the bag. Run: blender -b --factory-startup -P <script> -- <args>.
import bpy, bmesh, math, mathutils, os


def reset(samples=96):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    sc = bpy.context.scene
    sc.render.engine = 'CYCLES'
    prefs = bpy.context.preferences.addons['cycles'].preferences
    for t in ('OPTIX', 'CUDA'):
        try:
            prefs.compute_device_type = t
            prefs.refresh_devices()
            ok = False
            for d in prefs.devices:
                d.use = d.type == t
                ok = ok or d.use
            if ok:
                break
        except TypeError:
            pass
    sc.cycles.device = 'GPU'
    sc.cycles.samples = samples
    sc.cycles.use_denoising = True
    sc.render.film_transparent = True
    sc.view_settings.view_transform = 'AgX'
    try:
        sc.view_settings.look = 'AgX - Medium High Contrast'
    except TypeError:
        pass
    sc.render.image_settings.file_format = 'PNG'
    sc.render.image_settings.color_mode = 'RGBA'
    world = bpy.data.worlds.new('W')
    sc.world = world
    bg = [n for n in world.node_tree.nodes if n.type == 'BACKGROUND'][0]
    bg.inputs['Color'].default_value = (0.55, 0.58, 0.62, 1)
    bg.inputs['Strength'].default_value = 0.22
    return sc


def principled(m):
    return [n for n in m.node_tree.nodes if n.type == 'BSDF_PRINCIPLED'][0]


def mat(name, color, rough=0.5, metal=0.0, alpha=1.0, transmission=0.0, ior=1.45, coat=0.0, emission=None,
        noise_bump=0.0, noise_scale=80.0, sss=0.0):
    m = bpy.data.materials.new(name)
    nt = m.node_tree
    p = principled(m)
    # colours are given as picked (sRGB); the shader wants linear
    p.inputs['Base Color'].default_value = (*[c ** 2.2 for c in color[:3]], 1)
    p.inputs['Roughness'].default_value = rough
    p.inputs['Metallic'].default_value = metal
    p.inputs['Alpha'].default_value = alpha
    p.inputs['Transmission Weight'].default_value = transmission
    p.inputs['IOR'].default_value = ior
    p.inputs['Coat Weight'].default_value = coat
    if sss > 0:
        p.inputs['Subsurface Weight'].default_value = sss
    if emission:
        p.inputs['Emission Color'].default_value = (*[c ** 2.2 for c in emission[0][:3]], 1)
        p.inputs['Emission Strength'].default_value = emission[1]
    if noise_bump > 0:
        tex = nt.nodes.new('ShaderNodeTexNoise')
        tex.inputs['Scale'].default_value = noise_scale
        tex.inputs['Detail'].default_value = 8
        bump = nt.nodes.new('ShaderNodeBump')
        bump.inputs['Strength'].default_value = noise_bump
        bump.inputs['Distance'].default_value = 0.002
        nt.links.new(tex.outputs['Fac'], bump.inputs['Height'])
        nt.links.new(bump.outputs['Normal'], p.inputs['Normal'])
    return m


def image_mat(name, path, rough=0.5, metal=0.0, coat=0.0, alpha=False, mapping=None):
    """A principled material whose colour (and alpha) is an image; mapping: (offset, scale) of the UV."""
    m = bpy.data.materials.new(name)
    nt = m.node_tree
    p = principled(m)
    t = nt.nodes.new('ShaderNodeTexImage')
    t.image = bpy.data.images.load(path, check_existing=True)
    t.extension = 'EXTEND'
    if mapping:
        uv = nt.nodes.new('ShaderNodeTexCoord')
        mp = nt.nodes.new('ShaderNodeMapping')
        mp.inputs['Location'].default_value = (*mapping[0], 0)
        mp.inputs['Scale'].default_value = (*mapping[1], 1)
        nt.links.new(uv.outputs['UV'], mp.inputs['Vector'])
        nt.links.new(mp.outputs['Vector'], t.inputs['Vector'])
    nt.links.new(t.outputs['Color'], p.inputs['Base Color'])
    if alpha:
        nt.links.new(t.outputs['Alpha'], p.inputs['Alpha'])
    p.inputs['Roughness'].default_value = rough
    p.inputs['Metallic'].default_value = metal
    p.inputs['Coat Weight'].default_value = coat
    return m


def assign(ob, *mats):
    ob.data.materials.clear()
    for m in mats:
        ob.data.materials.append(m)
    return ob


def link(ob, coll=None):
    (coll or bpy.context.scene.collection).objects.link(ob)
    return ob


def shade_smooth(ob):
    for poly in ob.data.polygons:
        poly.use_smooth = True
    return ob


def bevel(ob, width, segments=3, angle=40):
    m = ob.modifiers.new('Bevel', 'BEVEL')
    m.width = width
    m.segments = segments
    m.limit_method = 'ANGLE'
    m.angle_limit = math.radians(angle)
    return m


def subsurf(ob, levels=2):
    m = ob.modifiers.new('Sub', 'SUBSURF')
    m.levels = levels
    m.render_levels = levels
    return m


def box(name, size, loc=(0, 0, 0), rot=(0, 0, 0), bev=0.0, seg=3):
    me = bpy.data.meshes.new(name)
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    for v in bm.verts:
        v.co = mathutils.Vector((v.co.x * size[0], v.co.y * size[1], v.co.z * size[2]))
    bm.to_mesh(me)
    bm.free()
    ob = link(bpy.data.objects.new(name, me))
    ob.location = loc
    ob.rotation_euler = rot
    if bev > 0:
        # never wider than the part is thin (a wider bevel folds faces into zero area)
        bevel(ob, min(bev, min(size) * 0.45), seg)
        shade_smooth(ob)
    return ob


def cyl(name, r, h, verts=48, loc=(0, 0, 0), rot=(0, 0, 0), r2=None, bev=0.0):
    me = bpy.data.meshes.new(name)
    bm = bmesh.new()
    bmesh.ops.create_cone(bm, cap_ends=True, segments=verts, radius1=r, radius2=r if r2 is None else r2, depth=h)
    bm.to_mesh(me)
    bm.free()
    ob = link(bpy.data.objects.new(name, me))
    ob.location = loc
    ob.rotation_euler = rot
    if bev > 0:
        bevel(ob, bev, 3)
    shade_smooth(ob)
    return ob


def lathe(name, profile, verts=64, loc=(0, 0, 0), rot=(0, 0, 0)):
    """profile: (radius, z) pairs bottom to top, revolved about z (closed with caps where the radius is not 0)."""
    me = bpy.data.meshes.new(name)
    bm = bmesh.new()
    rings = []
    for (r, z) in profile:
        if r < 1e-6:
            rings.append([bm.verts.new((0, 0, z))])
            continue
        rings.append([bm.verts.new((r * math.cos(2 * math.pi * i / verts), r * math.sin(2 * math.pi * i / verts), z)) for i in range(verts)])
    for k in range(len(rings) - 1):
        a, b = rings[k], rings[k + 1]
        for i in range(verts):
            j = (i + 1) % verts
            if len(a) == 1:
                bm.faces.new((a[0], b[i], b[j]))
            elif len(b) == 1:
                bm.faces.new((a[i], a[j], b[0]))
            else:
                bm.faces.new((a[i], a[j], b[j], b[i]))
    if len(rings[0]) > 1:
        bm.faces.new(list(reversed(rings[0])))
    if len(rings[-1]) > 1:
        bm.faces.new(rings[-1])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(me)
    bm.free()
    ob = link(bpy.data.objects.new(name, me))
    ob.location = loc
    ob.rotation_euler = rot
    return shade_smooth(ob)


def plane(name, w, h, loc=(0, 0, 0), rot=(0, 0, 0), subdiv=0):
    me = bpy.data.meshes.new(name)
    bm = bmesh.new()
    bmesh.ops.create_grid(bm, x_segments=max(1, subdiv), y_segments=max(1, subdiv), size=0.5)
    for v in bm.verts:
        v.co.x *= w
        v.co.y *= h
    uv = bm.loops.layers.uv.new('UVMap')
    for f in bm.faces:
        for l in f.loops:
            l[uv].uv = (l.vert.co.x / w + 0.5, l.vert.co.y / h + 0.5)
    bm.to_mesh(me)
    bm.free()
    ob = link(bpy.data.objects.new(name, me))
    ob.location = loc
    ob.rotation_euler = rot
    return ob


def area_light(name, loc, target, energy, size, color=(1, 1, 1)):
    ld = bpy.data.lights.new(name, 'AREA')
    ld.energy = energy
    ld.size = size
    ld.color = color
    ob = link(bpy.data.objects.new(name, ld))
    ob.location = loc
    d = mathutils.Vector(target) - mathutils.Vector(loc)
    ob.rotation_euler = d.to_track_quat('-Z', 'Y').to_euler()
    return ob


def studio(scale=1.0, center=(0, 0, 0), key=60.0):
    c = mathutils.Vector(center)
    s2 = scale * scale
    area_light('Key', c + mathutils.Vector((-0.6, -0.5, 1.1)) * scale, c, key * s2, 0.9 * scale, (1.0, 0.96, 0.9))
    area_light('Fill', c + mathutils.Vector((0.8, -0.3, 0.6)) * scale, c, key * 0.3 * s2, 1.2 * scale, (0.9, 0.95, 1.0))
    area_light('Rim', c + mathutils.Vector((0.2, 0.9, 0.7)) * scale, c, key * 0.5 * s2, 0.6 * scale)


def shadow_catcher(size=4.0, z=0.0):
    ob = plane('Catcher', size, size, (0, 0, z))
    ob.is_shadow_catcher = True
    return ob


def world_points(objs):
    dg = bpy.context.evaluated_depsgraph_get()
    pts = []
    for o in objs:
        if o.type != 'MESH' or o.is_shadow_catcher:
            continue
        eo = o.evaluated_get(dg)
        me = eo.to_mesh()
        mw = o.matrix_world
        pts += [mw @ v.co for v in me.vertices]
        eo.to_mesh_clear()
    return pts


def bounds(objs):
    pts = world_points(objs)
    lo = mathutils.Vector((min(p.x for p in pts), min(p.y for p in pts), min(p.z for p in pts)))
    hi = mathutils.Vector((max(p.x for p in pts), max(p.y for p in pts), max(p.z for p in pts)))
    return lo, hi


def ortho_frame(objs, cells=(1, 1), tilt_deg=18, margin=1.1, res=128, persp=False):
    """An ortho camera looking down, tilted tilt_deg toward +y, framing objs into a cells[0] x cells[1] picture."""
    sc = bpy.context.scene
    aspect = cells[0] / cells[1]
    cd = bpy.data.cameras.new('Cam')
    cd.type = 'ORTHO'
    cam = link(bpy.data.objects.new('Cam', cd))
    sc.camera = cam
    rot = mathutils.Euler((math.radians(tilt_deg), 0, 0), 'XYZ')
    cam.rotation_euler = rot
    pts = world_points(objs)
    R = rot.to_matrix()
    right, up, fwd = R @ mathutils.Vector((1, 0, 0)), R @ mathutils.Vector((0, 1, 0)), R @ mathutils.Vector((0, 0, -1))
    c = sum(pts, mathutils.Vector()) / len(pts)
    xs = [(p - c).dot(right) for p in pts]
    ys = [(p - c).dot(up) for p in pts]
    c2 = c + right * (max(xs) + min(xs)) / 2 + up * (max(ys) + min(ys)) / 2
    cam.location = c2 - fwd * 6
    cd.clip_end = 30
    W = (max(xs) - min(xs)) * margin
    H = (max(ys) - min(ys)) * margin
    if W / H < aspect:
        W = H * aspect
    cd.ortho_scale = W
    sc.render.resolution_x = int(round(res * cells[0]))
    sc.render.resolution_y = int(round(res * cells[1]))
    sc.render.resolution_percentage = 100
    return cam


def render(path):
    sc = bpy.context.scene
    sc.render.filepath = path
    bpy.ops.render.render(write_still=True)


def append_blend(path):
    with bpy.data.libraries.load(path, link=False) as (src, dst):
        dst.objects = list(src.objects)
    obs = []
    for o in dst.objects:
        if o is not None and o.type in ('MESH', 'EMPTY', 'CURVE'):
            link(o)
            obs.append(o)
    return obs


# ------------------------------------------------------------------ scanned cloth (Poly Haven CC0 weave scans)
# A cloth from a scanned weave: the tint varied by the scan's own light and dark threads, its roughness map, and the
# weave as a fine bump, box-projected in object space. tex is the folder of <scan>_diff/_rough_1k.jpg.

_TEX_MEAN = {}


def _tex(tex, name, kind, data):
    path = os.path.join(tex, '%s_%s_1k.jpg' % (name, kind))
    img = bpy.data.images.load(path, check_existing=True)
    if data:
        img.colorspace_settings.is_data = True
    return img


def _tex_data_copy(tex, name):
    key = name + '_height'
    img = bpy.data.images.get(key)
    if img is None:
        img = bpy.data.images.load(os.path.join(tex, '%s_diff_1k.jpg' % name), check_existing=False)
        img.name = key
        img.colorspace_settings.is_data = True
    return img


def _mean_lum(img):
    if img.name in _TEX_MEAN:
        return _TEX_MEAN[img.name]
    import numpy as np
    px = np.empty(len(img.pixels), np.float32)
    img.pixels.foreach_get(px)
    px = px.reshape(-1, 4)
    m = float((px[:, 0] * 0.2126 + px[:, 1] * 0.7152 + px[:, 2] * 0.0722).mean())
    _TEX_MEAN[img.name] = max(1e-3, m)
    return _TEX_MEAN[img.name]


def scan_cloth(tex, name, scan, tint, rough=0.85, tile=1.3, bump=0.45, sheen=0.35, dark_below=None):
    """A cloth from a scanned weave: the tint (sRGB) varied by the scan's own light and dark threads, its roughness map,
    and the weave as a fine bump. Box-projected in object space (walls and folds keep the weave square).
    dark_below: (z, sRGB) to sew a darker heavy-duty panel under that object height (a backpack's base)."""
    if not tex or not os.path.exists(os.path.join(tex, '%s_diff_1k.jpg' % scan)):
        return None  # the caller falls back to its procedural weave
    m = bpy.data.materials.new(name)
    nt = m.node_tree
    p = principled(m)
    p.inputs['Sheen Weight'].default_value = sheen
    p.inputs['Sheen Roughness'].default_value = 0.6
    tc = nt.nodes.new('ShaderNodeTexCoord')
    mp = nt.nodes.new('ShaderNodeMapping'); mp.inputs['Scale'].default_value = (1 / tile, 1 / tile, 1 / tile)
    nt.links.new(tc.outputs['Object'], mp.inputs['Vector'])
    dimg = _tex(tex, scan, 'diff', False)
    d = nt.nodes.new('ShaderNodeTexImage'); d.image = dimg; d.projection = 'BOX'; d.projection_blend = 0.25
    r = nt.nodes.new('ShaderNodeTexImage'); r.image = _tex(tex, scan, 'rough', True); r.projection = 'BOX'; r.projection_blend = 0.25
    for t in (d, r):
        nt.links.new(mp.outputs['Vector'], t.inputs['Vector'])
    bw = nt.nodes.new('ShaderNodeRGBToBW'); nt.links.new(d.outputs['Color'], bw.inputs['Color'])
    norm = nt.nodes.new('ShaderNodeMath'); norm.operation = 'DIVIDE'; norm.inputs[1].default_value = _mean_lum(dimg)
    nt.links.new(bw.outputs['Val'], norm.inputs[0])
    # keep the thread contrast but not the scan's lighting: pull the ratio toward 1
    soft = nt.nodes.new('ShaderNodeMapRange'); soft.inputs['From Min'].default_value = 0.0; soft.inputs['From Max'].default_value = 2.0
    soft.inputs['To Min'].default_value = 0.55; soft.inputs['To Max'].default_value = 1.45
    nt.links.new(norm.outputs[0], soft.inputs['Value'])
    col = nt.nodes.new('ShaderNodeMix'); col.data_type = 'RGBA'; col.blend_type = 'MULTIPLY'; col.inputs['Factor'].default_value = 1.0
    lin = tuple(c ** 2.2 for c in tint[:3])
    col.inputs['A'].default_value = (*lin, 1)
    comb = nt.nodes.new('ShaderNodeCombineColor')
    for k in ('Red', 'Green', 'Blue'):
        nt.links.new(soft.outputs['Result'], comb.inputs[k])
    nt.links.new(comb.outputs['Color'], col.inputs['B'])
    base = col.outputs['Result']
    if dark_below:
        sep = nt.nodes.new('ShaderNodeSeparateXYZ'); nt.links.new(tc.outputs['Object'], sep.inputs[0])
        lt = nt.nodes.new('ShaderNodeMath'); lt.operation = 'LESS_THAN'; lt.inputs[1].default_value = dark_below[0]
        nt.links.new(sep.outputs['Z'], lt.inputs[0])
        col2 = nt.nodes.new('ShaderNodeMix'); col2.data_type = 'RGBA'; col2.blend_type = 'MULTIPLY'; col2.inputs['Factor'].default_value = 1.0
        col2.inputs['A'].default_value = (*[c ** 2.2 for c in dark_below[1][:3]], 1)
        nt.links.new(comb.outputs['Color'], col2.inputs['B'])
        mx = nt.nodes.new('ShaderNodeMix'); mx.data_type = 'RGBA'
        nt.links.new(lt.outputs[0], mx.inputs['Factor']); nt.links.new(base, mx.inputs['A']); nt.links.new(col2.outputs['Result'], mx.inputs['B'])
        base = mx.outputs['Result']
    nt.links.new(base, p.inputs['Base Color'])
    rr = nt.nodes.new('ShaderNodeMapRange'); rr.inputs['To Min'].default_value = rough - 0.12; rr.inputs['To Max'].default_value = min(1.0, rough + 0.12)
    nt.links.new(r.outputs['Color'], rr.inputs['Value']); nt.links.new(rr.outputs['Result'], p.inputs['Roughness'])
    # the weave as height: the same scan read as data (a colour-managed copy would bend the bump by the view transform)
    hgt = nt.nodes.new('ShaderNodeTexImage'); hgt.image = _tex_data_copy(tex, scan); hgt.projection = 'BOX'; hgt.projection_blend = 0.25
    nt.links.new(mp.outputs['Vector'], hgt.inputs['Vector'])
    hbw = nt.nodes.new('ShaderNodeRGBToBW'); nt.links.new(hgt.outputs['Color'], hbw.inputs['Color'])
    b = nt.nodes.new('ShaderNodeBump'); b.inputs['Strength'].default_value = bump; b.inputs['Distance'].default_value = 0.0015
    nt.links.new(hbw.outputs['Val'], b.inputs['Height']); nt.links.new(b.outputs['Normal'], p.inputs['Normal'])
    return m

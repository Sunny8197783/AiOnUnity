"""Review sheet of crowd avatars x outfits: every avatar in a row, its own clothes (o0), its colourways (o1, o2...) and its
dark-hair variant (hd), front view, one orthographic camera and the same two suns for all, so colourways compare fairly.
Check it by eye before committing new outfit maps (broken skin masks, blotchy garments, seams, hair mismatches).
blender -b --factory-startup -P crowd_lineup.py -- <spec.json> <out.png>
spec: {"rows": [{"name": Avatar, "fbx": Model/<Avatar>.fbx, "tex": Textures dir, "prefix": "m003", "hair": DarkHair or 0}],
       "cols": ["o0", "o1", "o2", "hd"], "res": 1600}
The hair tint is applied as the linear factor**2.2 (what Unity makes of the sRGB colour on the _hd hair material)."""
import bpy, sys, json, os, math

argv = sys.argv[sys.argv.index('--') + 1:]
spec = json.load(open(argv[0], encoding='utf-8'))
out = argv[1]
bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene

texcache = {}


def img(path, colour=True):
    if not os.path.exists(path):
        return None
    if path not in texcache:
        im = bpy.data.images.load(path)
        im.colorspace_settings.name = 'sRGB' if colour else 'Non-Color'
        texcache[path] = im
    return texcache[path]


def make_mat(name, base, normal=None, alpha=False, tint=1.0):
    m = bpy.data.materials.new(name)
    nt = m.node_tree
    bsdf = next(n for n in nt.nodes if n.type == 'BSDF_PRINCIPLED')
    bsdf.inputs['Roughness'].default_value = 0.65
    if base:
        t = nt.nodes.new('ShaderNodeTexImage'); t.image = base
        col = t.outputs['Color']
        if tint < 0.999:
            mul = nt.nodes.new('ShaderNodeMix'); mul.data_type = 'RGBA'; mul.blend_type = 'MULTIPLY'
            mul.inputs[0].default_value = 1.0
            nt.links.new(col, mul.inputs[6])
            mul.inputs[7].default_value = (tint ** 2.2, tint ** 2.2, tint ** 2.2, 1)
            nt.links.new(mul.outputs[2], bsdf.inputs['Base Color'])
        else:
            nt.links.new(col, bsdf.inputs['Base Color'])
        if alpha:
            nt.links.new(t.outputs['Alpha'], bsdf.inputs['Alpha'])
            m.surface_render_method = 'DITHERED'
    if normal:
        tn = nt.nodes.new('ShaderNodeTexImage'); tn.image = normal
        nm = nt.nodes.new('ShaderNodeNormalMap')
        nt.links.new(tn.outputs['Color'], nm.inputs['Color'])
        nt.links.new(nm.outputs['Normal'], bsdf.inputs['Normal'])
    return m


cols = spec['cols']
W, H = 1.5, 2.1
rows = spec['rows']
for r, row in enumerate(rows):
    before = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=row['fbx'])
    new = [o for o in bpy.data.objects if o not in before]
    arm = next(o for o in new if o.type == 'ARMATURE')
    mesh = next(o for o in new if o.type == 'MESH')
    for o in new:
        if o.type == 'EMPTY': bpy.data.objects.remove(o)
    tex, px = row['tex'], row['prefix']
    slot_names = [m.name.split('.')[0] if m else None for m in mesh.data.materials]
    for c, col in enumerate(cols):
        if col == 'hd' and not row.get('hair'):
            continue
        if col != 'o0' and col != 'hd' and not os.path.exists(os.path.join(tex, f'{px}_body_{col}_color.jpg')):
            continue
        if c == 0:
            a2, m2 = arm, mesh
        else:
            a2 = arm.copy(); a2.data = arm.data; bpy.context.collection.objects.link(a2)
            m2 = mesh.copy(); m2.data = mesh.data.copy(); bpy.context.collection.objects.link(m2)
            m2.parent = a2
            for md in m2.modifiers:
                if md.type == 'ARMATURE': md.object = a2
        a2.location = (-c * W, 0, -r * H)  # seen from +Y, so -x is screen right: o0 stays leftmost
        # materials by slot name
        for i, sname in enumerate(slot_names):
            if sname is None: continue
            kind = sname[len(px) + 1:] if sname.startswith(px + '_') else sname
            hair = kind == 'opacity'
            glasses = kind == 'glasses'
            if kind == 'body':
                base = os.path.join(tex, f'{px}_body_color.jpg' if col in ('o0', 'hd') else f'{px}_body_{col}_color.jpg')
            elif kind == 'head':
                base = os.path.join(tex, f'{px}_head_hd_color.jpg' if col == 'hd' else f'{px}_head_color.jpg')
            elif hair:
                base = os.path.join(tex, f'{px}_opacity_color.png')
            elif glasses:
                base = os.path.join(tex, f'{px}_glasses_opacity_color.png')
            else:
                base = os.path.join(tex, f'{sname}_color.jpg')
            nrm = os.path.join(tex, f'{sname}_normal.jpg')
            m2.data.materials[i] = make_mat(f'{row["name"]}_{col}_{kind}', img(base), img(nrm, False) if not (hair or glasses) else None,
                                            alpha=hair or glasses, tint=row['hair'] if (hair and col == 'hd') else 1.0)

# label-free sheet: columns in spec order, rows in spec order
nrow = len(rows)
cam_d = bpy.data.cameras.new('cam'); cam_d.type = 'ORTHO'
cam = bpy.data.objects.new('cam', cam_d); bpy.context.collection.objects.link(cam)
cx = -(len(cols) - 1) * W / 2; cz = -(nrow - 1) * H / 2  # the imported rig's origin is at mid height
# the models face +Y in Blender (+Z in Unity): the camera stands in front of them
cam.location = (cx, 20, cz); cam.rotation_euler = (math.radians(90), 0, math.radians(180))
cam_d.ortho_scale = max(len(cols) * W, nrow * H) * 1.04
scene.camera = cam
key = bpy.data.lights.new('key', 'SUN'); key.energy = 3.0
k = bpy.data.objects.new('key', key); bpy.context.collection.objects.link(k)
k.rotation_euler = (math.radians(60), 0, math.radians(180 + 25))
fill = bpy.data.lights.new('fill', 'SUN'); fill.energy = 1.0
f = bpy.data.objects.new('fill', fill); bpy.context.collection.objects.link(f)
f.rotation_euler = (math.radians(75), 0, math.radians(180 - 40))
world = bpy.data.worlds.new('w'); scene.world = world
bg = next(n for n in world.node_tree.nodes if n.type == 'BACKGROUND')
bg.inputs['Color'].default_value = (0.42, 0.42, 0.44, 1); bg.inputs['Strength'].default_value = 0.9
try:
    scene.render.engine = 'BLENDER_EEVEE'
except TypeError:
    pass
scene.view_settings.view_transform = 'Standard'
aspect = (len(cols) * W) / (nrow * H)
R = spec.get('res', 1600)
scene.render.resolution_x = int(R * min(1, aspect)) if aspect < 1 else R
scene.render.resolution_y = int(scene.render.resolution_x / aspect)
scene.render.filepath = out
bpy.ops.render.render(write_still=True)
print('@@JSON', json.dumps({'out': out, 'objects': len(bpy.data.objects)}))

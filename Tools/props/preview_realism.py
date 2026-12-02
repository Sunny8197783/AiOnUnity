"""Renders a level .glb with the realism table applied (primitives hidden, models placed) for review: blender -b --factory-startup -P Tools/props/preview_realism.py -- <level.glb> <realism.json> <models_dir> <out_dir> <shots-json>. Shots are {name: {eye: [x,y,z], look: [x,y,z], lens}} in the original (three.js) frame."""
import bpy, sys, math, json, mathutils, os
argv = sys.argv[sys.argv.index('--')+1:]
glb, table, models, out, shots = argv[0], argv[1], argv[2], argv[3], json.loads(argv[4])
only = argv[5].split(',') if len(argv) > 5 else None
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=glb)
T = json.load(open(table))
# hide replaced meshes
def tris(o): return sum(len(p.vertices)-2 for p in o.data.polygons)
hid = 0
for o in list(bpy.context.scene.objects):
    if o.type != 'MESH' or not o.data.materials: continue
    mn = o.data.materials[0].name
    for h in T['hide']:
        if mn == h['material'] and tris(o) == h['triangles']:
            o.hide_render = True; hid += 1
print('hidden', hid)
coll = bpy.data.collections.new('props'); bpy.context.scene.collection.children.link(coll)
src = {}
for kind, rows in T['props'].items():
    path = os.path.join(models, kind + '.glb')
    if not os.path.exists(path): print('no model', kind); continue
    before = set(bpy.data.objects)
    bpy.ops.import_scene.gltf(filepath=path)
    new = [o for o in bpy.data.objects if o not in before and o.type == 'MESH']
    lod0 = [o for o in new if o.name.endswith('lod0')][0]
    for o in new:
        if o is not lod0: bpy.data.objects.remove(o, do_unlink=True)
    lod0.hide_render = True
    for r in rows:
        x, y, z, yaw, s = r[:5]  # a sixth element names the level node the prop hangs under
        if only and not any(abs(x - float(a.split(':')[0])) < 40 and abs(z - float(a.split(':')[1])) < 40 for a in only): continue
        inst = lod0.copy(); coll.objects.link(inst)
        inst.hide_render = False
        inst.location = (x, z, y)
        inst.rotation_mode = 'XYZ'; inst.rotation_euler = (0, 0, math.radians(180 - yaw))
        inst.scale = (s, s, s)
sc = bpy.context.scene
sc.render.engine = 'BLENDER_EEVEE'
sc.render.resolution_x, sc.render.resolution_y = 1280, 720
w = bpy.data.worlds.new('w'); sc.world = w
bg = [n for n in w.node_tree.nodes if n.type=='BACKGROUND'][0]
bg.inputs[0].default_value = (0.55,0.65,0.8,1); bg.inputs[1].default_value = 0.8
sun = bpy.data.lights.new('sun','SUN'); sun.energy = 3.5
so = bpy.data.objects.new('sun', sun); sc.collection.objects.link(so)
so.rotation_euler = (math.radians(45), 0, math.radians(30))
cam = bpy.data.cameras.new('c'); cam.clip_end = 2000
co = bpy.data.objects.new('c', cam); sc.collection.objects.link(co); sc.camera = co
def B(p): return mathutils.Vector((p[0], -p[2], p[1]))
for name, s in shots.items():
    eye, look = B(s['eye']), B(s['look'])
    co.location = eye
    co.rotation_euler = (look - eye).to_track_quat('-Z', 'Y').to_euler()
    cam.lens = s.get('lens', 24)
    sc.render.filepath = f"{out}/{name}.png"
    bpy.ops.render.render(write_still=True)
    print('wrote', name)

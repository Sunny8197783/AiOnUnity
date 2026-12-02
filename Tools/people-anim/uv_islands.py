"""Dumps the UV triangles of each material slot of a Rocketbox model, for outfits.py (which texels are cloth on the
map and which are only the fill around the UV islands).
blender -b --factory-startup -P uv_islands.py -- <model.fbx> <out dir>
writes <out dir>/<slot>_uv.npy: float32 (triangles, 3, 2) in UV space (0..1, v up)."""
import bpy, sys, os
import numpy as np

argv = sys.argv[sys.argv.index('--') + 1:]
src, out = os.path.abspath(argv[0]), os.path.abspath(argv[1])
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=src)
os.makedirs(out, exist_ok=True)
for ob in bpy.data.objects:
    if ob.type != 'MESH':
        continue
    me = ob.data
    me.calc_loop_triangles()
    uv = me.uv_layers.active.data
    tris = {}
    for t in me.loop_triangles:
        slot = me.materials[t.material_index].name.split('.')[0] if me.materials else 'mesh'
        tris.setdefault(slot, []).append([tuple(uv[li].uv) for li in t.loops])
    for slot, tt in tris.items():
        np.save(os.path.join(out, f'{slot}_uv.npy'), np.array(tt, np.float32))
        print('@@UV', slot, len(tt))

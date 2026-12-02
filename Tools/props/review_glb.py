"""
Review sheet for a prepared prop .glb (asset QA): every LOD node from four angles, lit with textures (EEVEE), plus a
wireframe row, on one PNG. Also prints per-node triangles and bounds.

  blender -b --factory-startup -P Tools/props/review_glb.py -- <file.glb> <out.png>
"""
import bpy, sys, os, math, json, mathutils

argv = sys.argv[sys.argv.index("--") + 1:]
src, out = argv[0], argv[1]
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=src)
sc = bpy.context.scene
obs = sorted([o for o in sc.objects if o.type == "MESH"], key=lambda o: o.name)
info = {}
for o in obs:
    vs = [o.matrix_world @ v.co for v in o.data.vertices]
    lo = [min(v[i] for v in vs) for i in range(3)]
    hi = [max(v[i] for v in vs) for i in range(3)]
    info[o.name] = {"tris": sum(len(p.vertices) - 2 for p in o.data.polygons), "lo": [round(x, 3) for x in lo],
                    "hi": [round(x, 3) for x in hi], "mats": [m.name for m in o.data.materials]}
print("@@JSON@@" + json.dumps(info))

R = 420
sc.render.resolution_x = sc.render.resolution_y = R
w = bpy.data.worlds.new("w")
sc.world = w
bg = [n for n in w.node_tree.nodes if n.type == "BACKGROUND"][0]
bg.inputs[0].default_value = (0.55, 0.57, 0.6, 1)
bg.inputs[1].default_value = 1.0
sun = bpy.data.lights.new("s", "SUN")
sun.energy = 3.0
so = bpy.data.objects.new("s", sun)
sc.collection.objects.link(so)
so.rotation_euler = (math.radians(50), math.radians(10), math.radians(35))
cam = bpy.data.cameras.new("c")
cam.lens = 60
co = bpy.data.objects.new("c", cam)
sc.collection.objects.link(co)
sc.camera = co
views = {"front": (0, -1, 0.2), "three_q": (1, -1, 0.6), "back": (0.3, 1, 0.3), "side": (1, 0, 0.15)}
tiles = []
tmp = os.path.splitext(out)[0] + "_tiles"
os.makedirs(tmp, exist_ok=True)
for o in obs:
    for x in obs:
        x.hide_render = x is not o
    vs = [o.matrix_world @ v.co for v in o.data.vertices]
    lo = mathutils.Vector([min(v[i] for v in vs) for i in range(3)])
    hi = mathutils.Vector([max(v[i] for v in vs) for i in range(3)])
    c, r = (lo + hi) / 2, (hi - lo).length / 2
    for mode in ("mat", "wire"):
        if mode == "mat":
            sc.render.engine = "BLENDER_EEVEE"
        else:
            sc.render.engine = "BLENDER_WORKBENCH"
            sh = sc.display.shading
            sh.light = "STUDIO"
            sh.color_type = "OBJECT"
            sh.show_object_outline = False
            o.color = (0.75, 0.75, 0.75, 1)
            wo = o.copy()
            sc.collection.objects.link(wo)
            wm = wo.modifiers.new("w", "WIREFRAME")
            wm.thickness = r * 0.004
            wm.use_replace = True
            wo.color = (0.02, 0.02, 0.02, 1)
        for vn, d in views.items():
            dv = mathutils.Vector(d).normalized()
            co.location = c + dv * r * 3.4
            co.rotation_euler = (c - co.location).to_track_quat("-Z", "Y").to_euler()
            p = os.path.join(tmp, f"{o.name}_{mode}_{vn}.png")
            sc.render.filepath = p
            if mode == "wire":
                sc.render.engine = "BLENDER_WORKBENCH"
                sc.display.shading.show_xray = False
                sc.view_settings.view_transform = "Standard"
            bpy.ops.render.render(write_still=True)
            tiles.append(p)
        if mode == "wire":
            bpy.data.objects.remove(wo, do_unlink=True)
# contact sheet: one row per (object, mode)
import numpy as np
rows = []
for i in range(0, len(tiles), len(views)):
    row = []
    for p in tiles[i:i + len(views)]:
        im = bpy.data.images.load(p)
        a = np.array(im.pixels[:], dtype=np.float32).reshape(R, R, 4)
        row.append(a)
        bpy.data.images.remove(im)
    rows.append(np.concatenate(row, axis=1))
sheet = np.concatenate(rows[::-1], axis=0)
img = bpy.data.images.new("sheet", sheet.shape[1], sheet.shape[0], alpha=True)
img.pixels[:] = sheet.ravel()
img.filepath_raw = out
img.file_format = "PNG"
img.save()
print("sheet", out)

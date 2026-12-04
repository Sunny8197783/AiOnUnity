# Renders the review sheet of one hands-on model (Eevee, a small three-light studio) into Tools/handson/previews:
#
#   blender -b <work>/Radio.blend --python-exit-code 1 -P Tools/handson/preview.py -- --name Radio [--tiles <dir>]
#       [--focus Dial ScaleWindow --focusviews front front34]    close-ups of the named nodes (with their children), posed
#
# Tiles: front, back, three-quarter front, three-quarter back, close-ups of the module's FOCUS nodes (and of each
# group in its FOCUS_MORE list, when it has one: further subjects, such as the gas meter with its label), then the same
# model POSED: every entry of the module's POSES table (written in Unity terms: the axes and signs the README promises
# to the bench code) is converted to Blender and applied, so a wrong axis or sign shows up as a door opening into the
# wall; then the close-ups again. Nothing is saved back.
import argparse
import importlib
import math
import os
import sys

import bpy
import numpy as np
from mathutils import Euler, Vector

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
MODELS = {"Radio": "ho_radio", "GasValve": "ho_gas", "Breaker": "ho_breaker", "Flashlight": "ho_flashlight"}
DIRS = {"front": (0, -1, 0.22), "back": (0, 1, 0.22), "front34": (0.8, -1, 0.55), "back34": (-0.8, 1, 0.55),
        "top": (0, -0.25, 1), "left34": (-0.9, -1, 0.5), "side": (1, -0.12, 0.2)}


def unity_pose(ob, kind, value):
    """One README pose, converted: Unity euler (x, y, z) -> Blender (x, z, -y); Unity offset (x, y, z) -> Blender (-x, -z, y)."""
    if kind == "euler":
        assert sum(1 for v in value if abs(v) > 1e-9) <= 1, "single-axis poses only"
        ob.rotation_mode = "XYZ"
        ob.rotation_euler = Euler((math.radians(value[0]), math.radians(value[2]), math.radians(-value[1])))
    elif kind == "move":
        ob.location = ob.location + Vector((-value[0], -value[2], value[1]))
    elif kind == "to":
        ob.location = bpy.data.objects[value].location.copy()
    elif kind == "at":
        bpy.context.view_layer.update()
        ob.matrix_world = bpy.data.objects[value].matrix_world.copy()
    elif kind == "scale":
        ob.scale = Vector((value[0], value[2], value[1]))
    else:
        raise ValueError(kind)


def bounds(obs):
    bpy.context.view_layer.update()
    pts = [o.matrix_world @ v.co for o in obs for v in o.data.vertices]
    lo = Vector((min(p.x for p in pts), min(p.y for p in pts), min(p.z for p in pts)))
    hi = Vector((max(p.x for p in pts), max(p.y for p in pts), max(p.z for p in pts)))
    return (lo + hi) / 2, (hi - lo).length / 2


def studio(centre, radius):
    sc = bpy.context.scene
    world = bpy.data.worlds.new("W")
    world.use_nodes = True
    bg = next(n for n in world.node_tree.nodes if n.type == "BACKGROUND")
    bg.inputs["Color"].default_value = (0.42, 0.44, 0.47, 1)
    bg.inputs["Strength"].default_value = 0.45
    sc.world = world
    for name, d, power, size in (("Key", (-0.7, -1.0, 1.1), 5.0, 1.6), ("Fill", (1.2, -0.5, 0.5), 1.6, 2.2), ("Rim", (0.4, 1.2, 0.9), 4.0, 1.4)):
        li = bpy.data.lights.new(name, "AREA")
        li.energy = power * (radius / 0.15) ** 2
        li.size = size * radius
        ob = bpy.data.objects.new(name, li)
        sc.collection.objects.link(ob)
        ob.location = centre + Vector(d).normalized() * radius * 3.2
        ob.rotation_euler = (centre - ob.location).to_track_quat("-Z", "Y").to_euler()
    me = bpy.data.meshes.new("Floor")
    s = radius * 30
    me.from_pydata([(-s, -s, -0.0006), (s, -s, -0.0006), (s, s, -0.0006), (-s, s, -0.0006)], [], [(0, 1, 2, 3)])
    fl = bpy.data.objects.new("Floor", me)
    m = bpy.data.materials.new("FloorMat")
    b = next(n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
    b.inputs["Base Color"].default_value = (0.16, 0.17, 0.19, 1)
    b.inputs["Roughness"].default_value = 0.7
    me.materials.append(m)
    sc.collection.objects.link(fl)
    cam = bpy.data.objects.new("Cam", bpy.data.cameras.new("Cam"))
    cam.data.lens = 70
    cam.data.clip_start = 0.01
    cam.data.clip_end = 100
    sc.collection.objects.link(cam)
    sc.camera = cam
    return cam


def shoot(cam, centre, radius, d, path, res):
    sc = bpy.context.scene
    fov = 2 * math.atan(min(1.0, res[1] / res[0]) * 36 / 2 / cam.data.lens)
    dist = radius / math.sin(fov / 2) * 0.86
    cam.location = centre + Vector(d).normalized() * dist
    cam.rotation_euler = (centre - cam.location).to_track_quat("-Z", "Y").to_euler()
    sc.render.filepath = path
    bpy.ops.render.render(write_still=True)


def main():
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    ap = argparse.ArgumentParser()
    ap.add_argument("--name", required=True)
    ap.add_argument("--tiles", default="")
    ap.add_argument("--res", type=int, nargs=2, default=[800, 600])
    ap.add_argument("--views", nargs="*", default=["front", "back", "front34", "back34"])
    ap.add_argument("--posed", nargs="*", default=["front34", "back34"])
    ap.add_argument("--wide", nargs="*", default=["front34"])
    ap.add_argument("--cols", type=int, default=4)
    ap.add_argument("--shrink", type=int, default=2, help="the sheet is saved at 1/shrink of the tile size (the tiles stay full size)")
    ap.add_argument("--focus", nargs="*", default=[])
    ap.add_argument("--focusviews", nargs="*", default=["front", "front34"])
    ap.add_argument("--norest", action="store_true", help="skip the close-ups of the rest pose")
    a = ap.parse_args(argv)
    mod = importlib.import_module(MODELS[a.name])
    a.focus = a.focus or list(getattr(mod, "FOCUS", []))
    tiles = a.tiles or os.path.join(os.path.dirname(bpy.data.filepath), "tiles")
    os.makedirs(tiles, exist_ok=True)
    sc = bpy.context.scene
    try:
        sc.render.engine = "BLENDER_EEVEE"
    except TypeError:
        sc.render.engine = "BLENDER_EEVEE_NEXT"
    sc.eevee.taa_render_samples = 48
    sc.render.resolution_x, sc.render.resolution_y = a.res
    sc.render.resolution_percentage = 100
    sc.render.image_settings.file_format = "PNG"
    sc.view_settings.view_transform = "Standard"
    meshes = [o for o in sc.objects if o.type == "MESH"]
    centre, radius = bounds(meshes)
    cam = studio(centre, radius)
    paths = []
    for v in a.views:
        p = os.path.join(tiles, "%s_%s.png" % (a.name, v))
        shoot(cam, centre, radius, DIRS[v], p, a.res)
        paths.append(p)
    def family(ob):
        return [ob] + [x for c in ob.children for x in family(c)]

    def closeups(tag, focus=None):
        obs = [o for n in (focus or a.focus) for o in family(bpy.data.objects[n]) if o.type == "MESH"]
        c3, r3 = bounds(obs)
        for v in a.focusviews:
            p = os.path.join(tiles, "%s_%s_%s.png" % (a.name, tag, v))
            shoot(cam, c3, r3 * 1.25, DIRS[v], p, a.res)
            paths.append(p)

    if a.focus and not a.norest:
        closeups("close_rest")
    if not a.norest:
        for i, group in enumerate(getattr(mod, "FOCUS_MORE", []), 2):
            closeups("close%d_rest" % i, group)
    for name, kind, value in mod.POSES:
        unity_pose(bpy.data.objects[name], kind, value)
    for v in a.posed:
        p = os.path.join(tiles, "%s_posed_%s.png" % (a.name, v))
        shoot(cam, centre, radius, DIRS[v], p, a.res)
        paths.append(p)
    if a.focus:
        closeups("close")
    c2, r2 = bounds(meshes)
    if r2 > radius * 1.15:
        for v in a.wide:
            p = os.path.join(tiles, "%s_posed_wide_%s.png" % (a.name, v))
            shoot(cam, c2, r2, DIRS[v], p, a.res)
            paths.append(p)
    w, h = a.res
    cols = min(a.cols, len(paths))
    rows = (len(paths) + cols - 1) // cols
    sheet = np.zeros((rows * h, cols * w, 4), dtype=np.float32)
    sheet[..., 3] = 1
    for i, p in enumerate(paths):
        img = bpy.data.images.load(p)
        px = np.array(img.pixels[:], dtype=np.float32).reshape(h, w, 4)
        r, c = divmod(i, cols)
        sheet[(rows - 1 - r) * h:(rows - r) * h, c * w:(c + 1) * w] = px
        bpy.data.images.remove(img)
    k = max(1, a.shrink)
    if k > 1 and w % k == 0 and h % k == 0:
        sheet = sheet.reshape(rows * h // k, k, cols * w // k, k, 4).mean(axis=(1, 3))
        w, h = w // k, h // k
    out = bpy.data.images.new("sheet", cols * w, rows * h)
    out.pixels = sheet.ravel()
    out.filepath_raw = os.path.join(HERE, "previews", a.name + ".png")
    out.file_format = "PNG"
    out.save()
    print("@@JSON@@", {"sheet": out.filepath_raw, "tiles": paths})


main()

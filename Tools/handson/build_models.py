# Builds the four hands-on bench devices in Blender 5.2 (headless) and exports them as .glb into
# Assets/_AiOn/Resources/HandsOn, where the benches load them (Resources.Load<GameObject>("HandsOn/<Name>")):
#
#   blender -b --factory-startup --python-exit-code 1 -P Tools/handson/build_models.py -- \
#       --out Assets/_AiOn/Resources/HandsOn --work <scratch dir> [--only Radio GasValve Breaker Flashlight]
#
# Radio.glb (portable emergency radio), GasValve.glb (kitchen wall: meter, pipe, middle valve, fuse cock, range),
# Breaker.glb (home distribution board), Flashlight.glb (two-cell torch). Everything is made here from numbers: no
# downloads, no brand, no logo. The lettering is the game's own Pretendard font: small legends are rasterised into
# small base-colour images embedded in the .glb (ho_print.py), large ones are raised geometry (ho_kit.text).
#
# The node names are the code interface: each ho_*.py module carries an API table (node, parent, what, motion) and a
# POSES table; this script refuses to export when a documented node is missing, hangs under another parent or has a
# rest rotation, or when a lamp is exported emissive, then writes nodes.json and the node tables of README.md from
# those tables (with the material of every node and the palette). Every animated node has identity rotation at rest
# and its origin on its mechanical axis. glTFast imports Blender (x, y, z) as Unity (-x, z, -y); a Blender rotation
# about X / Y / Z is a Unity rotation about X / Z / -Y.
#
# --work gets one .blend per model (for preview.py and qa.py) and tex/<image>.png, the print images for review;
# nothing in it is shipped.
import argparse
import importlib
import json
import os
import sys

import bpy

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import ho_kit as kit  # noqa: E402
import ho_print  # noqa: E402

MODELS = {"Radio": "ho_radio", "GasValve": "ho_gas", "Breaker": "ho_breaker", "Flashlight": "ho_flashlight"}


def tree(root):
    out = [root]
    for c in root.children:
        out += tree(c)
    return out


def export(objs, path):
    for o in bpy.context.scene.objects:
        o.select_set(False)
    for o in objs:
        o.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]
    r = bpy.ops.export_scene.gltf(filepath=path, export_format="GLB", use_selection=True, export_apply=True,
                                  export_yup=True, export_texcoords=True, export_normals=True, export_materials="EXPORT",
                                  export_image_format="AUTO", export_extras=False, export_cameras=False,
                                  export_lights=False, export_animations=False)
    assert r == {"FINISHED"}, r
    return os.path.getsize(path)


def palette(names):
    """What a bench needs to know about each material of a model: colour, roughness, metallic, alpha, or the image."""
    out = {}
    for n in names:
        if n in ho_print.INFO:
            i = ho_print.INFO[n]
            out[n] = {"texture_px": i["size_px"], "px_per_mm": i["px_per_mm"], "ground": i["ground"],
                      "srgb": kit.PALETTE[i["ground"]][0], "roughness": i["roughness"], "metallic": 0, "alpha": 1,
                      "prints": i["strings"]}
        else:
            hex_, rough, metal, emit, alpha = kit.PALETTE[n]
            assert not emit, "%s is emissive: nothing in the files may glow at rest" % n
            out[n] = {"srgb": hex_, "roughness": rough, "metallic": metal, "alpha": alpha}
    return out


def build(name, out, work):
    mod = importlib.import_module(MODELS[name])
    bpy.ops.wm.read_factory_settings(use_empty=True)
    kit.clean()
    kit.WORK[0] = work
    sc = bpy.context.scene
    sc.unit_settings.system = "METRIC"
    sc.unit_settings.scale_length = 1.0
    root = mod.build()
    kit.bake_all()
    bpy.context.view_layer.update()
    objs = tree(root)
    names = {o.name for o in objs}
    missing = [a[0] for a in mod.API if a[0] not in names]
    assert not missing, "API nodes missing from the scene: %s" % missing
    wrong = [(a[0], a[1]) for a in mod.API if a[1] and bpy.data.objects[a[0]].parent.name != a[1]]
    assert not wrong, "API parents differ: %s" % wrong
    turned = [o.name for o in objs if o.name in {p[0] for p in mod.POSES} and o.matrix_basis.to_3x3().to_euler().to_quaternion().angle > 1e-5]
    assert not turned, "animated nodes with a rest rotation: %s" % turned
    mats = {o.name: o.material_slots[0].material.name for o in objs if o.type == "MESH"}
    lamps = {n: {"off_material": m, "on_srgb": c} for n, (m, c) in kit.LAMPS.items() if n in names}
    bad = [n for n, v in lamps.items() if mats[n] != v["off_material"]]
    assert not bad, "lamps not exported with their off material: %s" % bad
    tris = {o.name: sum(len(p.vertices) - 2 for p in o.data.polygons) for o in objs if o.type == "MESH"}
    size = export(objs, os.path.join(out, name + ".glb"))
    blend = os.path.join(work, name + ".blend")
    bpy.ops.wm.save_as_mainfile(filepath=blend)
    rest = {}
    for o in objs:   # rest localPosition as Unity will show it
        t = o.matrix_basis.translation
        rest[o.name] = [round(-t.x, 4) + 0.0, round(t.z, 4) + 0.0, round(-t.y, 4) + 0.0]
    lo = [min(v[i] for o in objs if o.type == "MESH" for v in (o.matrix_world @ c.co for c in o.data.vertices)) for i in range(3)]
    hi = [max(v[i] for o in objs if o.type == "MESH" for v in (o.matrix_world @ c.co for c in o.data.vertices)) for i in range(3)]
    used = sorted(set(mats.values()))
    return {"glb_bytes": size, "tris_total": sum(tris.values()), "nodes": len(objs), "meshes": len(tris),
            "materials": used, "size_m": [round(hi[i] - lo[i], 4) for i in range(3)], "min": [round(v, 4) for v in lo],
            "tris": dict(sorted(tris.items(), key=lambda kv: -kv[1])[:12]), "blend": blend, "rest": rest,
            "mats": mats, "parents": {o.name: (o.parent.name if o.parent else "") for o in objs},
            "palette": palette(used), "lamps": lamps}


def readme(api):
    """Rewrite the generated block of README.md (between the two nodes: markers) from the API tables."""
    path = os.path.join(HERE, "README.md")
    if not os.path.exists(path):
        return
    with open(path, encoding="utf-8") as f:
        text = f.read()
    a, b = "<!-- nodes:begin -->", "<!-- nodes:end -->"
    if a not in text or b not in text:
        return
    out = []
    for name, m in api.items():
        sx, sy, sz = m["size_unity_m"]
        out.append("### %s (`HandsOn/%s`): %d tris, %.3f x %.3f x %.3f m (Unity x, y, z), %d KB" % (name, name, m["tris"], sx, sy, sz, m["glb_bytes"] // 1024))
        out.append("")
        out.append("| Node | Parent | Material | What it is, where its origin is | How the bench moves it (Unity local axes) | Rest localPosition (m) |")
        out.append("|---|---|---|---|---|---|")
        for n in m["nodes"]:
            out.append("| `%s` | %s | %s | %s | %s | %s |" % (n["name"], "`%s`" % n["parent"] if n["parent"] else "", n["material"] or "(empty)",
                                                      n["what"], n["motion"], ", ".join("%g" % v for v in n["rest_local_position"])))
        out.append("")
        out.append("Other nodes (dressing, never animated on their own), as `name` in `parent`: material. "
                   + "; ".join("`%s` in `%s`: %s" % (n["name"], n["parent"], n["material"]) for n in m["other_nodes"]) + ".")
        out.append("")
        if m["lamps"]:
            out.append("Lamps (exported off, nothing glows in the file): "
                       + "; ".join("`%s` is %s at rest, glows sRGB %s when on" % (k, v["off_material"], v["on_srgb"]) for k, v in m["lamps"].items()) + ".")
            out.append("")
        out.append("| Material | sRGB | Roughness | Metallic | Alpha | Image |")
        out.append("|---|---|---|---|---|---|")
        for k, v in m["palette"].items():
            img = ""
            if "texture_px" in v:
                img = "%d x %d px, %.1f px/mm, ground %s; prints: %s" % (v["texture_px"][0], v["texture_px"][1], v["px_per_mm"], v["ground"], ", ".join(v["prints"]) or "marks only")
            out.append("| %s | %s | %g | %g | %g | %s |" % (k, v["srgb"], v["roughness"], v["metallic"], v["alpha"], img))
        out.append("")
    text = text[:text.index(a) + len(a)] + "\n" + "\n".join(out) + text[text.index(b):]
    with open(path, "w", encoding="utf-8", newline="\n") as f:
        f.write(text)


def main():
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    ap = argparse.ArgumentParser()
    ap.add_argument("--out", required=True)
    ap.add_argument("--work", required=True)
    ap.add_argument("--only", nargs="*", default=None)
    a = ap.parse_args(argv)
    os.makedirs(a.out, exist_ok=True)
    os.makedirs(a.work, exist_ok=True)
    report = {}
    for name in (a.only or list(MODELS)):
        report[name] = build(name, os.path.abspath(a.out), os.path.abspath(a.work))
    path = os.path.join(HERE, "nodes.json")
    api = {}
    if os.path.exists(path):
        with open(path, encoding="utf-8") as f:
            api = json.load(f)
    for name, r in report.items():
        mod = importlib.import_module(MODELS[name])
        rest, mats, parents = r.pop("rest"), r.pop("mats"), r.pop("parents")
        named = {row[0] for row in mod.API}
        api[name] = {"file": name + ".glb", "glb_bytes": r["glb_bytes"], "tris": r["tris_total"],
                     "size_unity_m": [r["size_m"][0], r["size_m"][2], r["size_m"][1]],
                     "materials": r["materials"], "palette": r.pop("palette"), "lamps": r.pop("lamps"),
                     "nodes": [dict(zip(("name", "parent", "what", "motion"), row), material=mats.get(row[0], ""),
                                    rest_local_position=rest[row[0]]) for row in mod.API],
                     "other_nodes": [{"name": n, "parent": parents[n], "material": mats.get(n, "")} for n in sorted(rest) if n not in named],
                     "poses": [list(p) for p in mod.POSES], "loose": list(mod.LOOSE),
                     "print_layers": [list(x) for x in getattr(mod, "LAYERS", [])]}
    api = {k: api[k] for k in MODELS if k in api}
    with open(path, "w", encoding="utf-8", newline="\n") as f:
        json.dump(api, f, ensure_ascii=False, indent=1)
    readme(api)
    print("@@JSON@@", json.dumps(report, ensure_ascii=False))


main()

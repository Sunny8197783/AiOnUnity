# Re-imports one exported hands-on model in a fresh Blender and proves that the code interface survived the export:
#
#   blender -b --factory-startup --python-exit-code 1 -P Tools/handson/verify_glb.py -- \
#       --glb Assets/_AiOn/Resources/HandsOn/Radio.glb --name Radio [--tree]
#
# Checks (any failure exits non-zero): every node of the module's API table exists under the documented parent; the
# file has one root; no node carries a scale; every node the bench animates (the POSES table) and every marker has no
# rotation of its own in the file, except the markers listed with a turned frame; names are unique and ASCII; every
# mesh has exactly one material whose name starts with HO_, normals and UVs; no material is emissive (the lamps are
# exported off); every HO_Tex material has its embedded PNG; the file requires no extension; after the import no
# triangle is wound against its stored normals. --tree prints the node tree.
import argparse
import importlib
import json
import os
import struct
import sys

import bpy

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
MODELS = {"Radio": "ho_radio", "GasValve": "ho_gas", "Breaker": "ho_breaker", "Flashlight": "ho_flashlight"}
TURNED = {"AntennaMount", "SlotB"}   # mounts and markers that carry a frame on purpose (see ho_radio.py)


def gltf_json(path):
    with open(path, "rb") as f:
        magic, version, _ = struct.unpack("<4sII", f.read(12))
        assert magic == b"glTF" and version == 2, "not a glTF 2 binary"
        size, kind = struct.unpack("<I4s", f.read(8))
        assert kind == b"JSON"
        return json.loads(f.read(size).decode("utf-8"))


def main():
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    ap = argparse.ArgumentParser()
    ap.add_argument("--glb", required=True)
    ap.add_argument("--name", required=True)
    ap.add_argument("--tree", action="store_true")
    a = ap.parse_args(argv)
    mod = importlib.import_module(MODELS[a.name])
    g = gltf_json(a.glb)
    nodes = g["nodes"]
    parent = {}
    for i, n in enumerate(nodes):
        for c in n.get("children", []):
            parent[c] = i
    names = [n["name"] for n in nodes]
    bad = []
    if len(set(names)) != len(names):
        bad.append("duplicate node names: %s" % sorted({x for x in names if names.count(x) > 1}))
    bad += ["non-ASCII or spaced node name: %r" % x for x in names if not x.isascii() or " " in x]
    roots = g["scenes"][g.get("scene", 0)]["nodes"]
    if len(roots) != 1 or nodes[roots[0]]["name"] != a.name:
        bad.append("expected the single root %s, got %s" % (a.name, [nodes[r]["name"] for r in roots]))
    by_name = {n["name"]: i for i, n in enumerate(nodes)}
    for name, par, _, _ in mod.API:
        if name not in by_name:
            bad.append("missing node %s" % name)
            continue
        got = names[parent[by_name[name]]] if by_name[name] in parent else ""
        if got != par:
            bad.append("%s: parent %r, documented %r" % (name, got, par))
    moved = {p[0] for p in mod.POSES} | {n["name"] for n in nodes if "mesh" not in n}
    for n in nodes:
        if "scale" in n and any(abs(s - 1) > 1e-6 for s in n["scale"]):
            bad.append("%s: scale %s" % (n["name"], n["scale"]))
        r = n.get("rotation", [0, 0, 0, 1])
        if n["name"] in moved and n["name"] not in TURNED and abs(abs(r[3]) - 1) > 1e-6:
            bad.append("%s: rest rotation %s" % (n["name"], [round(x, 4) for x in r]))
    mats = g.get("materials", [])
    if g.get("extensionsRequired"):
        bad.append("extensionsRequired: %s" % g["extensionsRequired"])
    images = g.get("images", [])
    for m in mats:
        if any(abs(c) > 1e-6 for c in m.get("emissiveFactor", [0, 0, 0])) or "emissiveTexture" in m:
            bad.append("material %s is emissive: lamps are exported off" % m["name"])
        tex = m.get("pbrMetallicRoughness", {}).get("baseColorTexture")
        if m["name"].startswith("HO_Tex"):
            if tex is None:
                bad.append("material %s lost its image" % m["name"])
            else:
                im = images[g["textures"][tex["index"]]["source"]]
                if im.get("mimeType") != "image/png" or "bufferView" not in im:
                    bad.append("material %s: image is not an embedded PNG (%s)" % (m["name"], im))
        elif tex is not None:
            bad.append("material %s has an image but is not a print" % m["name"])
    tris = 0
    for m in g["meshes"]:
        if len(m["primitives"]) != 1:
            bad.append("mesh %s: %d primitives (one material per node expected)" % (m["name"], len(m["primitives"])))
        for p in m["primitives"]:
            mat = mats[p["material"]]["name"] if "material" in p else ""
            if not mat.startswith("HO_"):
                bad.append("mesh %s: material %r" % (m["name"], mat))
            for attr in ("NORMAL", "TEXCOORD_0"):
                if attr not in p["attributes"]:
                    bad.append("mesh %s: no %s" % (m["name"], attr))
            tris += g["accessors"][p["indices"]]["count"] // 3
    # the same file through Blender's importer: world size and the tree as an engine will see it
    bpy.ops.wm.read_factory_settings(use_empty=True)
    r = bpy.ops.import_scene.gltf(filepath=os.path.abspath(a.glb))
    assert r == {"FINISHED"}, r
    bpy.context.view_layer.update()
    obs = list(bpy.context.scene.objects)
    pts = [o.matrix_world @ v.co for o in obs if o.type == "MESH" for v in o.data.vertices]
    size = [round(max(p[i] for p in pts) - min(p[i] for p in pts), 4) for i in range(3)]
    low = round(min(p.z for p in pts), 4)
    for name, _, _, _ in mod.API:
        if name not in bpy.data.objects:
            bad.append("Blender import lost %s" % name)
    flipped = {}
    for o in obs:   # a triangle whose winding disagrees with its stored normals shades wrong with a single-sided material
        if o.type != "MESH":
            continue
        cn = o.data.corner_normals
        n = 0
        for p in o.data.polygons:
            avg = sum((cn[i].vector for i in p.loop_indices), p.normal * 0.0)
            if p.area > 1e-12 and avg.dot(p.normal) < 0:
                n += 1
        if n:
            flipped[o.name] = n
    if flipped:
        bad.append("triangles wound against their normals: %s" % flipped)

    if a.tree:
        def show(i, depth):
            n = nodes[i]
            t = n.get("translation", [0, 0, 0])
            kind = "mesh" if "mesh" in n else "empty"
            rot = "" if "rotation" not in n else "  rot %s" % [round(x, 3) for x in n["rotation"]]
            print("%s%s  [%s]  t (%.4f, %.4f, %.4f)%s" % ("  " * depth, n["name"], kind, t[0], t[1], t[2], rot))
            for c in n.get("children", []):
                show(c, depth + 1)
        print("-- %s: glTF node tree (glTF axes: x = -Unity x, y up, z = Unity z; translations in metres)" % a.name)
        show(roots[0], 0)
    out = {"name": a.name, "ok": not bad, "errors": bad, "nodes": len(nodes), "meshes": len(g["meshes"]), "tris": tris,
           "materials": sorted(m["name"] for m in mats), "textures": len(g.get("textures", [])),
           "double_sided": sum(1 for m in mats if m.get("doubleSided")), "blended": sorted(m["name"] for m in mats if m.get("alphaMode") == "BLEND"),
           "extensions": g.get("extensionsUsed", []), "size_blender_m": size, "lowest_z": low,
           "bytes": os.path.getsize(a.glb)}
    print("@@JSON@@", json.dumps(out, ensure_ascii=False))
    if bad:
        sys.exit(1)


main()

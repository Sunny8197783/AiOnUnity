"""
Last step for a prepared prop .glb before it goes into Assets/_AiOn/Art/Props/Realism/.

- Cut-out grilles: materials listed in MASKED switch from BLEND to MASK (alpha test). Hundreds of blended AC grilles
  would sort against each other and the glass, and blended surfaces cast no shadows in URP.
- glTF takes a MASK material's alpha from its base colour's alpha channel. Poly Haven's glTF for the AC points the
  grille material's base colour at the bare opacity map (a greyscale image with no alpha: nothing would be clipped and
  the black-and-white mask would show as the albedo). With a texture folder given, each material in ALPHA_FROM gets a
  new RGBA PNG instead: RGB from the material's real diffuse map, A from the opacity map already embedded there.
- Every material gets a "realism_" prefix so the level code (LevelSurfaces, LevelMaterials) can never mistake it for
  one of the level model's own materials ("m~m12"...).

Idempotent: a material whose base colour is already RGBA is left alone.

  python -I Tools/props/finalize_glb.py <in.glb> <out.glb> [<poly_haven_textures_dir>]
"""
import io, json, os, struct, sys

MASKED = {"exterior_aircon_unit_02": 0.5}
# material (without the realism_ prefix) -> the diffuse map (in the texture folder) that becomes the RGBA's colour
ALPHA_FROM = {"exterior_aircon_unit_02": "exterior_aircon_unit_02_diff_1k.jpg"}


def read_glb(path):
    b = open(path, "rb").read()
    magic, ver, _ = struct.unpack("<III", b[:12])
    assert magic == 0x46546C67 and ver == 2
    jl, jt = struct.unpack("<II", b[12:20])
    assert jt == 0x4E4F534A
    g = json.loads(b[20:20 + jl])
    o = 20 + jl
    bl, bt = struct.unpack("<II", b[o:o + 8])
    assert bt == 0x004E4942
    return g, b[o + 8:o + 8 + bl]


def write_glb(path, g, views):
    """Writes the glTF with its buffer rebuilt from the per-view bytes (each view 4-byte aligned, in order)."""
    out = bytearray()
    for i, data in enumerate(views):
        out += b"\0" * ((4 - len(out) % 4) % 4)
        g["bufferViews"][i]["byteOffset"] = len(out)
        g["bufferViews"][i]["byteLength"] = len(data)
        out += data
    out += b"\0" * ((4 - len(out) % 4) % 4)
    g["buffers"] = [{"byteLength": len(out)}]
    js = json.dumps(g, separators=(",", ":")).encode("utf-8")
    js += b" " * ((4 - len(js) % 4) % 4)
    total = 12 + 8 + len(js) + 8 + len(out)
    blob = (struct.pack("<III", 0x46546C67, 2, total) + struct.pack("<II", len(js), 0x4E4F534A) + js
            + struct.pack("<II", len(out), 0x004E4942) + bytes(out))
    open(path, "wb").write(blob)
    return len(blob)


def rgba_base(g, views, mat, diffuse_path):
    from PIL import Image
    ti = mat["pbrMetallicRoughness"]["baseColorTexture"]["index"]
    img = g["images"][g["textures"][ti]["source"]]
    cur = Image.open(io.BytesIO(views[img["bufferView"]]))
    if cur.mode in ("RGBA", "LA"):
        return False  # already done
    alpha = cur.convert("L")
    rgb = Image.open(diffuse_path).convert("RGB")
    if rgb.size != alpha.size:
        rgb = rgb.resize(alpha.size, Image.LANCZOS)
    out = rgb.copy()
    out.putalpha(alpha)
    buf = io.BytesIO()
    out.save(buf, "PNG", optimize=True)
    # a new image and buffer view: the old opacity image may be shared by another texture
    views.append(buf.getvalue())
    g["bufferViews"].append({"buffer": 0, "byteLength": 0, "byteOffset": 0})
    g["images"].append({"bufferView": len(g["bufferViews"]) - 1, "mimeType": "image/png",
                        "name": os.path.splitext(os.path.basename(diffuse_path))[0] + "_opacity_rgba"})
    g["textures"].append({"sampler": g["textures"][ti].get("sampler", 0), "source": len(g["images"]) - 1})
    mat["pbrMetallicRoughness"]["baseColorTexture"]["index"] = len(g["textures"]) - 1
    return True


def drop_unused(g, views):
    """Removes images (and their views and textures) nothing references any more, renumbering the rest."""
    used_tex = set()

    def scan(o):
        if isinstance(o, dict):
            for k, v in o.items():
                if k.endswith("Texture") and isinstance(v, dict) and "index" in v:
                    used_tex.add(v["index"])
                scan(v)
        elif isinstance(o, list):
            for v in o:
                scan(v)

    scan(g.get("materials", []))
    tex_map, new_tex = {}, []
    for i, t in enumerate(g.get("textures", [])):
        if i in used_tex:
            tex_map[i] = len(new_tex)
            new_tex.append(t)
    used_img = {t["source"] for t in new_tex}
    img_map, new_img = {}, []
    for i, im in enumerate(g.get("images", [])):
        if i in used_img:
            img_map[i] = len(new_img)
            new_img.append(im)
    used_views = set()
    for a in g.get("accessors", []):
        if "bufferView" in a:
            used_views.add(a["bufferView"])
    for im in new_img:
        used_views.add(im["bufferView"])
    view_map, new_views, new_data = {}, [], []
    for i, v in enumerate(g["bufferViews"]):
        if i in used_views:
            view_map[i] = len(new_views)
            new_views.append(v)
            new_data.append(views[i])
    for a in g.get("accessors", []):
        if "bufferView" in a:
            a["bufferView"] = view_map[a["bufferView"]]
    for im in new_img:
        im["bufferView"] = view_map[im["bufferView"]]
    for t in new_tex:
        t["source"] = img_map[t["source"]]

    def remap(o):
        if isinstance(o, dict):
            for k, v in o.items():
                if k.endswith("Texture") and isinstance(v, dict) and "index" in v:
                    v["index"] = tex_map[v["index"]]
                remap(v)
        elif isinstance(o, list):
            for v in o:
                remap(v)

    remap(g.get("materials", []))
    g["textures"], g["images"], g["bufferViews"] = new_tex, new_img, new_views
    return new_data


def main(src, dst, tex_dir=None):
    g, bin_ = read_glb(src)
    views = [bin_[v.get("byteOffset", 0):v.get("byteOffset", 0) + v["byteLength"]] for v in g["bufferViews"]]
    for m in g.get("materials", []):
        n = m.get("name", "")
        base = n[len("realism_"):] if n.startswith("realism_") else n
        if base in MASKED:
            m["alphaMode"] = "MASK"
            m["alphaCutoff"] = MASKED[base]
        if tex_dir and base in ALPHA_FROM:
            done = rgba_base(g, views, m, os.path.join(tex_dir, ALPHA_FROM[base]))
            print(n, "base colour -> RGBA" if done else "already RGBA")
        if not n.startswith("realism_"):
            m["name"] = "realism_" + n
    views = drop_unused(g, views)
    print(dst, write_glb(dst, g, views))


if __name__ == "__main__":
    main(sys.argv[1], sys.argv[2], sys.argv[3] if len(sys.argv) > 3 else None)

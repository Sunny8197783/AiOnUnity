# Builds Assets/_AiOn/Resources/Props/KoreanExtinguisherHeld.glb: the extinguisher as it is held in the 3D extinguisher
# scene (Story/HeldExtinguisher.cs), first person.
#
#   blender -b --factory-startup --python-exit-code 1 -P Tools/extinguisher/build_held.py -- <source.gltf> <out.glb> <work dir>
#
# From the CC0 Poly Haven korean_fire_extinguisher_01 (UM JOORIN), in the repo under ThirdParty/Props/RobotNativeEngine:
#   - the wall stand (받침대) is cut off: nobody carries the stand to a fire;
#   - the model's own hose (clipped to the body) is cut off: the game draws a live hose from the valve to the nozzle in the
#     left hand (a tube mesh that follows the view);
#   - the model's safety pin sits on the far side of the valve, out of sight from the holder's eyes: it is replaced by one
#     of our own on the near side (steel ring, pin, yellow tamper seal) that the game can pull and drop;
#   - the squeeze lever is split off with its origin on the hinge, so the game can press it.
# Added (ours, CC0 like the rest of the repo's own art): both gloved hands with jacket sleeves (right hand on the lever and
# the carry handle, left hand under the nozzle with the thumb on top), and the nozzle horn with its crimped ferrule.
# Empties mark what the game needs (glTFast keeps node names): HoseOut/HoseOutDir (the valve's hose fitting and the way it
# points), LeverTip, PinOut (the way the pin pulls out), HoseIn/HoseInDir (the nozzle's back end).
#
# Frames: "Model" is the extinguisher's own frame (Blender Z up, the gauge facing -Y); "NozzleKit" has its origin at the
# nozzle's outlet with the horn running back along +Y (Unity: the outlet at the origin, the horn along -Z, so +Z is where
# the powder goes). glTFast imports Blender (x, y, z) as Unity (-x, z, -y).
import json
import math
import os
import sys

import bmesh
import bpy
import numpy as np
from mathutils import Matrix, Vector

ARGS = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
SRC, OUT, WORK = ARGS[0], ARGS[1], ARGS[2]
os.makedirs(WORK, exist_ok=True)
with open(os.path.join(os.path.dirname(os.path.abspath(__file__)), "pose.json"), encoding="utf-8") as f:
    POSE = json.load(f)

M3 = Matrix(((-1, 0, 0), (0, 0, -1), (0, 1, 0)))  # Unity coordinates -> Blender coordinates (glTFast reads -x, z, -y)


def u_euler(x, y, z):
    """Unity's Quaternion.Euler as a matrix (Z, then X, then Y; Unity's matrices have the standard numbers)."""
    return Matrix.Rotation(math.radians(y), 3, "Y") @ Matrix.Rotation(math.radians(x), 3, "X") @ Matrix.Rotation(math.radians(z), 3, "Z")


MODEL_ROT_U = u_euler(*POSE["tilt"]) @ u_euler(0, POSE["yaw"], 0)


def forearm(wrist_b, frame):
    """The way from a wrist (Blender, in the Model or NozzleKit frame) to its elbow, in that frame: the elbow hangs below
    and in front of the shoulder (pose.json), so the sleeve leaves the view at the bottom corner as a real arm does."""
    right = frame == "model"
    sh = Vector(POSE["shoulderR" if right else "shoulderL"])
    drop = Vector(POSE["elbowDrop"])
    if not right:
        drop.x = -drop.x
    elbow_u = sh + drop
    if right:
        wrist_u = Vector(POSE["hold"]) + MODEL_ROT_U @ (M3.inverted() @ wrist_b) * POSE["scale"]
        d_u = MODEL_ROT_U.inverted() @ (elbow_u - wrist_u)
    else:
        wrist_u = Vector(POSE["nozzle"]) + M3.inverted() @ wrist_b
        d_u = elbow_u - wrist_u
    return (M3 @ d_u).normalized()


def log(*a):
    print("@@", *a, flush=True)


# ------------------------------------------------------------------------------------------------ scene

for o in list(bpy.data.objects):
    bpy.data.objects.remove(o)
for m in list(bpy.data.meshes):
    bpy.data.meshes.remove(m)

bpy.ops.import_scene.gltf(filepath=SRC)
src = [o for o in bpy.data.objects if o.type == "MESH"][0]
src.name = "SourceExtinguisher"


def scrub_brands():
    """The source label carries a maker's brand and name and the lever a moulded mark; the game shows no real brands, so
    our copy of the body texture has those patches filled with the colour around them (the 3.3kg, the 분말(ABC)소화기
    wording, the pictograms and the rest of the label stay)."""
    mat = next(m for m in src.data.materials if m.name.endswith("_body"))
    tex = next(n for n in mat.node_tree.nodes if n.type == "TEX_IMAGE" and n.image and "diff" in n.image.name)
    img = tex.image
    w, h = img.size
    px = np.array(img.pixels[:], dtype=np.float32).reshape(h, w, 4)[::-1].copy()  # rows top-down
    rng = np.random.default_rng(9)
    # (x0, y0, x1, y1) in the 1024 picture, top-down: the brand word on the navy band, the maker's name, the lever's mark
    for x0, y0, x1, y1 in ((284, 602, 313, 620), (286, 667, 334, 681), (956, 100, 982, 158)):
        sx, sy = w / 1024, h / 1024
        x0, x1, y0, y1 = int(x0 * sx), int(x1 * sx), int(y0 * sy), int(y1 * sy)
        ring = np.concatenate([px[y0 - 2:y0, x0:x1].reshape(-1, 4), px[y1:y1 + 2, x0:x1].reshape(-1, 4),
                               px[y0:y1, x0 - 2:x0].reshape(-1, 4), px[y0:y1, x1:x1 + 2].reshape(-1, 4)])
        base = np.median(ring, axis=0)
        patch = np.tile(base, (y1 - y0, x1 - x0, 1))
        patch[..., :3] *= 1 + (rng.random((y1 - y0, x1 - x0, 1)) - 0.5) * 0.06
        px[y0:y1, x0:x1] = patch
    clean = bpy.data.images.new(img.name + "_clean", w, h, alpha=False)
    clean.pixels.foreach_set(px[::-1].ravel())
    clean.filepath_raw = os.path.join(WORK, "korean_fire_extinguisher_01_body_diff_clean.jpg")
    clean.file_format = "JPEG"  # the GLB keeps it a JPEG, as the source was (a PNG doubled the file)
    clean.save()
    clean.pack()
    tex.image = clean
    log("brand patches filled on", img.name)


scrub_brands()
log("source tris", sum(len(p.vertices) - 2 for p in src.data.polygons))


def link(ob, parent=None):
    if ob.name not in bpy.context.scene.collection.objects:
        bpy.context.scene.collection.objects.link(ob)
    if parent is not None:
        ob.parent = parent
        ob.matrix_parent_inverse = Matrix.Identity(4)
    return ob


def empty(name, loc, parent):
    e = bpy.data.objects.new(name, None)
    e.empty_display_size = 0.01
    e.location = loc
    return link(e, parent)


# ------------------------------------------------------------------------------------------------ split the source

def split_parts(ob):
    """Loose parts of ob as (vertex index list, lo, hi) in object space."""
    me = ob.data
    bm = bmesh.new()
    bm.from_mesh(me)
    bm.verts.ensure_lookup_table()
    seen = set()
    parts = []
    for v in bm.verts:
        if v.index in seen:
            continue
        stack, comp = [v], []
        seen.add(v.index)
        while stack:
            x = stack.pop()
            comp.append(x.index)
            for e in x.link_edges:
                o = e.other_vert(x)
                if o.index not in seen:
                    seen.add(o.index)
                    stack.append(o)
        co = np.array([bm.verts[i].co[:] for i in comp])
        parts.append((comp, co.min(0), co.max(0)))
    bm.free()
    return parts


def classify(lo, hi):
    ext = hi - lo
    if hi[2] <= 0.128:
        return "stand"
    if lo[0] < -0.1 and hi[2] > 0.5 and ext[2] > 0.3:
        return "hose"
    if hi[0] <= -0.075 and hi[2] < 0.25:
        return "hosetip"
    if lo[2] > 0.6 and hi[2] < 0.625 and lo[0] > -0.02 and hi[0] < 0.02 and lo[1] > -0.066 and hi[1] < 0.022:
        return "pin"
    if hi[2] > 0.64:
        return "lever"
    return "body"


parts = split_parts(src)
groups = {}
for comp, lo, hi in parts:
    groups.setdefault(classify(lo, hi), []).extend(comp)
log("groups", {k: len(v) for k, v in groups.items()})


def extract(ob, verts, name):
    """A new object with only the faces whose vertices are all in verts (materials kept)."""
    keep = set(verts)
    bm = bmesh.new()
    bm.from_mesh(ob.data)
    drop = [v for v in bm.verts if v.index not in keep]
    bmesh.ops.delete(bm, geom=drop, context="VERTS")
    used = sorted({f.material_index for f in bm.faces})
    remap = {old: new for new, old in enumerate(used)}
    for f in bm.faces:
        f.material_index = remap[f.material_index]
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    for old in used:  # only the slots its faces use (an empty slot is an extra draw call in Unity)
        me.materials.append(ob.data.materials[old])
    return link(bpy.data.objects.new(name, me))


root = link(bpy.data.objects.new("KoreanExtinguisherHeld", None))
model = empty("Model", (0, 0, 0), root)
body = extract(src, groups["body"], "Body")
bm = bmesh.new()
bm.from_mesh(body.data)
bmesh.ops.dissolve_degenerate(bm, edges=bm.edges, dist=1e-7)  # one collapsed face in the source
bm.to_mesh(body.data)
bm.free()
body.parent = model
lever = extract(src, groups["lever"], "Lever")
bpy.data.objects.remove(src)

# the lever's origin on its hinge (the round boss at its low end), so the game can press it
lv = np.array([v.co[:] for v in lever.data.vertices])
lo, hi = lv.min(0), lv.max(0)
near_hinge = lv[lv[:, 0] < lo[0] + 0.02]
pivot = Vector((lo[0] + 0.011, float(near_hinge[:, 1].mean()), float(near_hinge[:, 2].mean())))
tip = Vector(lv[lv[:, 0].argmax()])
lever.data.transform(Matrix.Translation(-pivot))
lever.location = pivot
link(lever, model)
lever.location = pivot
empty("LeverTip", tip - pivot, lever)
log("lever pivot", tuple(round(c, 4) for c in pivot), "tip", tuple(round(c, 4) for c in tip))

# where the hose leaves the valve: the end of the brass fitting on the -X side, pointing -X
empty("HoseOut", (-0.071, -0.030, 0.5765), model)
empty("HoseOutDir", (-0.111, -0.030, 0.5765), model)


# ------------------------------------------------------------------------------------------------ materials and textures

def save_png(name, arr):
    """arr: HxWx4 float 0..1. Saved in WORK and loaded (packed) so the GLB embeds it."""
    h, w = arr.shape[:2]
    img = bpy.data.images.new(name, w, h, alpha=True)
    img.pixels.foreach_set(np.ascontiguousarray(arr[::-1]).astype(np.float32).ravel())
    path = os.path.join(WORK, name + ".png")
    img.filepath_raw = path
    img.file_format = "PNG"
    img.save()
    img.pack()
    return img


def normal_from_height(h, strength):
    gy, gx = np.gradient(h)
    nx, ny, nz = -gx * strength, gy * strength, np.ones_like(h)
    n = np.stack([nx, ny, nz], -1)
    n /= np.linalg.norm(n, axis=-1, keepdims=True)
    out = np.ones(h.shape + (4,))
    out[..., :3] = n * 0.5 + 0.5
    return out


def knit_maps(size=512, cols=16, rows=20, seed=3):
    """A knit glove: rows of V stitches (two slanted lobes per stitch), a little yarn fuzz."""
    rng = np.random.default_rng(seed)
    y, x = np.mgrid[0:size, 0:size] / size
    fx, fy = (x * cols) % 1.0, (y * rows) % 1.0
    h = np.zeros_like(x)
    for cx, ang in ((0.3, 0.55), (0.7, -0.55)):
        dx, dy = fx - cx, fy - 0.5
        u = dx * math.cos(ang) - dy * math.sin(ang)
        v = dx * math.sin(ang) + dy * math.cos(ang)
        h = np.maximum(h, np.exp(-(u * u) / 0.012 - (v * v) / 0.09))
    fuzz = rng.random((size, size))
    for _ in range(2):
        fuzz = (fuzz + np.roll(fuzz, 1, 0) + np.roll(fuzz, 1, 1) + np.roll(fuzz, -1, 0) + np.roll(fuzz, -1, 1)) / 5
    h = h * 0.85 + fuzz * 0.15
    col = np.ones((size, size, 4))
    shade = 0.75 + 0.25 * h + (fuzz - 0.5) * 0.25
    for i, c in enumerate((0.19, 0.19, 0.2)):
        col[..., i] = np.clip(c * shade, 0, 1)
    return col, normal_from_height(h, 9.0)


def twill_maps(size=512, lines=48, seed=5):
    """Jacket fabric: a fine diagonal twill with slow colour drift."""
    rng = np.random.default_rng(seed)
    y, x = np.mgrid[0:size, 0:size] / size
    h = 0.5 + 0.5 * np.sin((x + y) * lines * 2 * math.pi)
    h += 0.25 * np.sin(y * lines * 6 * math.pi)
    noise = rng.random((size, size))
    for _ in range(6):
        noise = (noise + np.roll(noise, 3, 0) + np.roll(noise, 3, 1) + np.roll(noise, -3, 0) + np.roll(noise, -3, 1)) / 5
    col = np.ones((size, size, 4))
    shade = 0.85 + 0.12 * h / 1.25 + (noise - 0.5) * 0.4
    for i, c in enumerate((0.075, 0.09, 0.125)):
        col[..., i] = np.clip(c * shade, 0, 1)
    return col, normal_from_height(h * 0.5, 4.0)


def principled(name, color, rough, metal=0.0, base_img=None, normal_img=None, normal_strength=1.0):
    m = bpy.data.materials.new(name)
    nt = m.node_tree
    bsdf = next(n for n in nt.nodes if n.type == "BSDF_PRINCIPLED")
    bsdf.inputs["Base Color"].default_value = (*color, 1)
    bsdf.inputs["Roughness"].default_value = rough
    bsdf.inputs["Metallic"].default_value = metal
    if base_img is not None:
        t = nt.nodes.new("ShaderNodeTexImage")
        t.image = base_img
        nt.links.new(t.outputs["Color"], bsdf.inputs["Base Color"])
    if normal_img is not None:
        normal_img.colorspace_settings.is_data = True
        t = nt.nodes.new("ShaderNodeTexImage")
        t.image = normal_img
        nm = nt.nodes.new("ShaderNodeNormalMap")
        nm.inputs["Strength"].default_value = normal_strength
        nt.links.new(t.outputs["Color"], nm.inputs["Color"])
        nt.links.new(nm.outputs["Normal"], bsdf.inputs["Normal"])
    return m


kc, kn = knit_maps()
tc, tn = twill_maps()
MAT_GLOVE = principled("HeldGlove", (0.19, 0.19, 0.2), 0.92, base_img=save_png("held_glove_col", kc), normal_img=save_png("held_glove_nrm", kn), normal_strength=0.9)
MAT_SLEEVE = principled("HeldSleeve", (0.075, 0.09, 0.125), 0.88, base_img=save_png("held_sleeve_col", tc), normal_img=save_png("held_sleeve_nrm", tn), normal_strength=0.6)
MAT_HORN = principled("HeldHorn", (0.025, 0.025, 0.028), 0.55)
MAT_FERRULE = principled("HeldFerrule", (0.62, 0.63, 0.64), 0.32, metal=1.0)
MAT_STEEL = principled("HeldPinSteel", (0.72, 0.72, 0.7), 0.28, metal=1.0)
MAT_SEAL = principled("HeldPinSeal", (0.95, 0.74, 0.08), 0.42)


# ------------------------------------------------------------------------------------------------ mesh helpers

def mesh_object(name, bm, mat, parent, smooth=True, uv_scale=60.0):
    me = bpy.data.meshes.new(name)
    bm.normal_update()
    bm.to_mesh(me)
    bm.free()
    me.materials.append(mat)
    ob = link(bpy.data.objects.new(name, me), parent)
    if smooth:
        me.shade_smooth()
    if uv_scale:
        box_uv(ob, uv_scale)  # plain colours today, but a UV set keeps tangents and any later texture sane
    return ob


def lathe(profile, seg=24, axis="y", cap_start=True, cap_end=True):
    """Revolve [(along, radius)] around an axis (y or x); caps close the ends."""
    bm = bmesh.new()
    rings = []
    for a, r in profile:
        ring = []
        for i in range(seg):
            t = 2 * math.pi * i / seg
            c, s = math.cos(t) * r, math.sin(t) * r
            co = (c, a, s) if axis == "y" else (a, c, s)
            ring.append(bm.verts.new(co))
        rings.append(ring)
    for r0, r1 in zip(rings, rings[1:]):
        for i in range(seg):
            j = (i + 1) % seg
            bm.faces.new((r0[i], r0[j], r1[j], r1[i]))
    if cap_start:
        bm.faces.new(list(reversed(rings[0])))
    if cap_end:
        bm.faces.new(rings[-1])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return bm


def torus(R, r, seg=32, sides=10, squash=1.0):
    """A ring in the XY plane."""
    bm = bmesh.new()
    rings = []
    for i in range(seg):
        a = 2 * math.pi * i / seg
        ca, sa = math.cos(a), math.sin(a)
        ring = []
        for j in range(sides):
            b = 2 * math.pi * j / sides
            rr = R + r * math.cos(b)
            ring.append(bm.verts.new((ca * rr, sa * rr, r * math.sin(b) * squash)))
        rings.append(ring)
    for i in range(seg):
        for j in range(sides):
            a, b = rings[i], rings[(i + 1) % seg]
            bm.faces.new((a[j], a[(j + 1) % sides], b[(j + 1) % sides], b[j]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return bm


def box_uv(ob, scale):
    """Box projection (the dominant normal axis per face), tiled by scale (UV units per metre)."""
    me = ob.data
    uv = me.uv_layers.new(name="UVMap")
    for p in me.polygons:
        n = p.normal
        ax = max(range(3), key=lambda i: abs(n[i]))
        for li in p.loop_indices:
            co = me.vertices[me.loops[li].vertex_index].co
            u, v = [co[i] for i in range(3) if i != ax]
            uv.data[li].uv = (u * scale, v * scale)


# ------------------------------------------------------------------------------------------------ hands (metaballs)

MB_K = 1.9  # element radius per metre of surface radius (measured: radius 0.01 at stiffness 2 gives a 0.0046 m ball)


class Hand:
    def __init__(self, name):
        self.mb = bpy.data.metaballs.new(name + "Meta")
        self.mb.resolution = 0.0016
        self.mb.render_resolution = 0.0016
        self.mb.threshold = 0.6
        self.ob = link(bpy.data.objects.new(name + "Meta", self.mb))

    def ball(self, p, r):
        e = self.mb.elements.new(type="BALL")
        e.co = p
        e.radius = r * MB_K
        e.stiffness = 2.0

    def ellipsoid(self, p, rx, ry, rz, rot=None):
        e = self.mb.elements.new(type="ELLIPSOID")
        e.co = p
        m = max(rx, ry, rz)
        e.radius = m * MB_K
        e.size_x, e.size_y, e.size_z = rx / m, ry / m, rz / m
        if rot is not None:
            e.rotation = rot
        e.stiffness = 2.0

    def bone(self, a, b, r0, r1=None):
        """A segment as one capsule (a row of balls swelled where their fields summed: fat, beaded fingers)."""
        r = (r0 + (r0 if r1 is None else r1)) / 2
        a, b = Vector(a), Vector(b)
        d = b - a
        if d.length < 1e-5:
            self.ball(a, r)
            return
        e = self.mb.elements.new(type="CAPSULE")
        e.co = (a + b) / 2
        e.size_x = d.length / 2
        e.radius = r * MB_K
        e.rotation = d.normalized().to_track_quat("X", "Z")
        e.stiffness = 2.0

    def chain(self, pts, radii):
        for i in range(len(pts) - 1):
            self.bone(pts[i], pts[i + 1], radii[i], radii[i + 1])

    def mesh(self, name, parent, ratio):
        bpy.context.view_layer.update()
        dg = bpy.context.evaluated_depsgraph_get()
        me = bpy.data.meshes.new_from_object(self.ob.evaluated_get(dg))
        bpy.data.objects.remove(self.ob)
        ob = link(bpy.data.objects.new(name, me))
        bm = bmesh.new()
        bm.from_mesh(me)
        bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-5)
        bm.to_mesh(me)
        bm.free()
        dec = ob.modifiers.new("Decimate", "DECIMATE")
        dec.ratio = ratio
        dg = bpy.context.evaluated_depsgraph_get()
        me2 = bpy.data.meshes.new_from_object(ob.evaluated_get(dg))
        ob.modifiers.clear()
        ob.data = me2
        bpy.data.meshes.remove(me)
        # the decimation can fold a few faces over: drop degenerate ones, then wind every face the same way
        bm = bmesh.new()
        bm.from_mesh(me2)
        bmesh.ops.dissolve_degenerate(bm, edges=bm.edges, dist=1e-6)
        bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=2e-5)
        bad = [e for e in bm.edges if len(e.link_faces) > 2]
        if bad:
            bmesh.ops.delete(bm, geom=list({f for e in bad for f in e.link_faces}), context="FACES")
            bmesh.ops.holes_fill(bm, edges=[e for e in bm.edges if e.is_boundary], sides=8)
        bmesh.ops.triangulate(bm, faces=[f for f in bm.faces if len(f.verts) > 4])
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
        bm.to_mesh(me2)
        bm.free()
        me2.shade_smooth()
        me2.materials.append(MAT_GLOVE)
        box_uv(ob, 20.0)  # one knit tile per 5 cm: stitches about 3 mm
        ob.parent = parent
        ob.matrix_parent_inverse = Matrix.Identity(4)
        return ob


def sleeve(name, wrist, direction, parent, r0=0.033, r1=0.046, length=0.34, seg=28, rows=18, seed=1):
    """A jacket sleeve from just behind the glove's cuff along the forearm, with soft folds; closed at both ends."""
    d = Vector(direction).normalized()
    side = d.cross(Vector((0, 0, 1)))
    if side.length < 1e-3:
        side = d.cross(Vector((0, 1, 0)))
    side.normalize()
    up = side.cross(d).normalized()
    rng = np.random.default_rng(seed)
    phase = rng.random(4) * 6.28
    bm = bmesh.new()
    rings = []
    for k in range(rows + 1):
        t = k / rows
        c = Vector(wrist) + d * (length * t)
        ring = []
        for i in range(seg):
            a = 2 * math.pi * i / seg
            r = r0 + (r1 - r0) * min(1.0, t * 1.6)
            # folds: a few soft rings bunched near the cuff, a long crease along the top
            r *= 1 + 0.06 * math.sin(t * 22 + phase[0] + 0.7 * math.sin(a * 2 + phase[1])) * (1 - t) ** 0.5
            r *= 1 + 0.035 * math.sin(a * 3 + phase[2] + t * 4)
            if k == 0:
                r *= 1.04  # the cuff's rolled edge
            ring.append(bm.verts.new(c + (side * math.cos(a) + up * math.sin(a)) * r))
        rings.append(ring)
    # wrapped UVs (round the arm, along it): a box projection cut the twill into patches
    uvl = bm.loops.layers.uv.new("UVMap")
    circ = 2 * math.pi * (r0 + r1) / 2 * 10.0
    for k, (r0_, r1_) in enumerate(zip(rings, rings[1:])):
        for i in range(seg):
            j = (i + 1) % seg
            f = bm.faces.new((r0_[i], r0_[j], r1_[j], r1_[i]))
            for loop, (ii, kk) in zip(f.loops, ((i, k), (i + 1, k), (i + 1, k + 1), (i, k + 1))):
                loop[uvl].uv = (ii / seg * circ, kk / rows * length * 10.0)
    for cap in (list(reversed(rings[0])), rings[-1]):
        f = bm.faces.new(cap)
        for n, loop in enumerate(f.loops):
            a = 2 * math.pi * n / len(f.loops)
            loop[uvl].uv = (0.5 + 0.5 * math.cos(a), 0.5 + 0.5 * math.sin(a))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return mesh_object(name, bm, MAT_SLEEVE, parent, uv_scale=None)


# Right hand (Model frame): across the lever and the carry handle, palm on the lever's top, the fingers down its far
# side and under the carry handle, the thumb along the lever's top towards the hinge; the forearm back towards the
# holder (-Y), a little to the right and down.
Y0, T = -0.030, 0.0125


def lever_top(x):
    return 0.621 + 0.30 * (x + 0.03)


def handle_bottom(x):
    return 0.585 - 0.20 * (x + 0.03)


hr = Hand("HandR")
fingers = [(0.026, 0.0095, 1.0), (0.049, 0.0098, 1.04), (0.071, 0.0092, 0.98), (0.091, 0.0082, 0.82)]
mcps = []
for x, r, ln in fingers:
    zt, zb = lever_top(x), handle_bottom(x)
    mcp = Vector((x, Y0 + T + 0.010, zt + 0.006))
    pip = Vector((x, Y0 + T + 0.012, zt - 0.034 * ln))
    dip = Vector((x, Y0 + T + 0.010, max(zb + 0.014, pip.z - 0.024 * ln)))
    tipp = Vector((x, Y0 + 0.004, zb - 0.002))
    hr.chain([mcp, pip, dip, tipp], [r * 1.08, r, r * 0.95, r * 0.85])
    hr.ball(pip + Vector((0, 0.003, 0)), r * 1.05)  # knuckle
    mcps.append(mcp)
palm_c = Vector((0.058, Y0 - 0.018, lever_top(0.058) + 0.018))
hr.ellipsoid(palm_c, 0.04, 0.04, 0.012)
for m in mcps:
    hr.bone(palm_c + (m - palm_c) * 0.35, m, 0.012, 0.0105)
wrist_r = Vector((0.068, Y0 - 0.075, lever_top(0.06) + 0.028))
hr.ellipsoid(wrist_r, 0.025, 0.02, 0.017)
hr.bone(palm_c, wrist_r, 0.016, 0.018)
fore_r = forearm(wrist_r, "model")
log("forearm R", tuple(round(c, 3) for c in fore_r))
hr.bone(wrist_r, wrist_r + fore_r * 0.05, 0.022, 0.026)  # the glove's cuff
thumb = [Vector((0.030, Y0 - 0.040, 0.668)), Vector((0.014, Y0 - 0.032, 0.660)), Vector((0.000, Y0 - 0.024, 0.651)), Vector((-0.010, Y0 - 0.019, 0.643))]
hr.chain(thumb, [0.013, 0.0105, 0.0098, 0.0088])
hand_r = hr.mesh("HandR", model, 0.35)
sleeve("SleeveR", wrist_r + fore_r * 0.035, fore_r, model, seed=11)

# The pin (ours, on the holder's side of the valve): a steel ring lying flat, its pin through the valve towards the far
# side, and a yellow plastic tamper seal looped from the ring to the carry handle. "PinOut" is the way it pulls.
PIN_AT = Vector((-0.002, -0.046, 0.6115))
pin = link(bpy.data.objects.new("Pin", None), model)
pin.location = PIN_AT
bm = torus(0.0135, 0.0016, seg=36, sides=8)
bmesh.ops.translate(bm, verts=bm.verts, vec=(0, -0.0135 - 0.004, 0))
ring = mesh_object("PinRing", bm, MAT_STEEL, pin)
bm = lathe([(0.0, 0.0019), (0.044, 0.0019), (0.047, 0.0012)], seg=10, axis="y", cap_start=True, cap_end=True)
bmesh.ops.translate(bm, verts=bm.verts, vec=(0, -0.004, 0))
shaft = mesh_object("PinShaft", bm, MAT_STEEL, pin)
empty("PinOut", PIN_AT + Vector((0, -0.05, 0)), model)
bm = torus(0.0058, 0.0009, seg=20, sides=6)
bmesh.ops.rotate(bm, verts=bm.verts, cent=(0, 0, 0), matrix=Matrix.Rotation(math.radians(90), 3, "Y"))
bmesh.ops.translate(bm, verts=bm.verts, vec=(0.007, -0.052, 0.6035))
seal = mesh_object("Seal", bm, MAT_SEAL, model)
bm = lathe([(-0.0012, 0.0), (-0.0012, 0.0047), (0.0012, 0.0047), (0.0012, 0.0)], seg=16, axis="x", cap_start=False, cap_end=False)
bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-6)
bmesh.ops.translate(bm, verts=bm.verts, vec=(0.007, -0.052, 0.5925))  # hangs from the loop's bottom, not through it
seal_tag = mesh_object("SealTag", bm, MAT_SEAL, seal)
seal_tag.parent = seal

# ------------------------------------------------------------------------------------------------ nozzle kit

kit = empty("NozzleKit", (0, 0, 0), root)
# the horn: a black plastic nozzle, a ribbed grip, the aluminium ferrule crimped on the hose
# the bore first (closed at its bottom, dark inside), then the rim at the outlet and the outside back to the ferrule
prof = [(0.022, 0.0062), (0.0, 0.0062), (0.0, 0.0094), (0.004, 0.0102), (0.03, 0.0118)]
for k in range(7):  # grip ribs
    y = 0.034 + k * 0.009
    prof += [(y, 0.0128), (y + 0.002, 0.0138), (y + 0.006, 0.0138), (y + 0.008, 0.0128)]
prof += [(0.098, 0.0128), (0.101, 0.0105)]
bm = lathe(prof, seg=28, axis="y", cap_start=True, cap_end=True)
horn = mesh_object("Horn", bm, MAT_HORN, kit)
bm = lathe([(0.099, 0.0112), (0.1, 0.0124), (0.107, 0.0126), (0.109, 0.0119), (0.112, 0.0126), (0.12, 0.0126), (0.122, 0.0118), (0.125, 0.0118), (0.126, 0.0108)], seg=24, axis="y", cap_start=True, cap_end=True)
ferrule = mesh_object("Ferrule", bm, MAT_FERRULE, kit)
empty("HoseIn", (0, 0.124, 0), kit)
empty("HoseInDir", (0, 0.164, 0), kit)

# Left hand (NozzleKit frame): under the nozzle, the fingers curled up its right side, the thumb over the top; the
# forearm back to the left and down (Blender +X is the view's left here).
hl = Hand("HandL")


def around(r, deg, y):
    a = math.radians(deg)
    return Vector((r * math.cos(a), y, r * math.sin(a)))


finger_y = [(0.040, 0.0095, 1.0), (0.059, 0.0098, 1.04), (0.077, 0.0092, 0.98), (0.093, 0.0082, 0.85)]
mcps = []
for y, r, ln in finger_y:
    pts = [around(0.034, -40, y), around(0.026, -110, y), around(0.0245, -170 + 10 * (1 - ln), y), around(0.0235, 145 - 25 * (1 - ln), y - 0.003)]
    hl.chain(pts, [r * 1.08, r, r * 0.95, r * 0.85])
    hl.ball(pts[1] + Vector((0, 0, -0.003)), r * 1.05)
    mcps.append(pts[0])
palm_l = Vector((0.066, 0.067, -0.020))
hl.ellipsoid(palm_l, 0.03, 0.042, 0.012)
for m in mcps:
    hl.bone(palm_l + (m - palm_l) * 0.35, m, 0.012, 0.0105)
wrist_l = Vector((0.104, 0.092, -0.020))
hl.ellipsoid(wrist_l, 0.02, 0.025, 0.017)
hl.bone(palm_l, wrist_l, 0.016, 0.018)
fore_l = forearm(wrist_l, "kit")
log("forearm L", tuple(round(c, 3) for c in fore_l))
hl.bone(wrist_l, wrist_l + fore_l * 0.05, 0.022, 0.026)
thumb = [Vector((0.050, 0.086, 0.002)), Vector((0.030, 0.068, 0.016)), Vector((0.014, 0.054, 0.0235)), Vector((-0.002, 0.044, 0.0245))]
hl.chain(thumb, [0.013, 0.0105, 0.0098, 0.0088])
hand_l = hl.mesh("HandL", kit, 0.35)
sleeve("SleeveL", wrist_l + fore_l * 0.035, fore_l, kit, seed=12)

# ------------------------------------------------------------------------------------------------ report and export

for ob in bpy.data.objects:
    if ob.type == "MESH":
        log("mesh", ob.name, "tris", sum(len(p.vertices) - 2 for p in ob.data.polygons), "dims", tuple(round(c, 3) for c in ob.dimensions))
log("total tris", sum(sum(len(p.vertices) - 2 for p in ob.data.polygons) for ob in bpy.data.objects if ob.type == "MESH"))

bpy.ops.wm.save_as_mainfile(filepath=os.path.join(WORK, "held.blend"))
for ob in bpy.data.objects:
    ob.select_set(True)
os.makedirs(os.path.dirname(OUT), exist_ok=True)
res = bpy.ops.export_scene.gltf(filepath=OUT, export_format="GLB", use_selection=False, export_apply=True, export_yup=True,
                                export_texcoords=True, export_normals=True, export_materials="EXPORT", export_image_format="AUTO",
                                export_animations=False, export_cameras=False, export_lights=False)
log("export", res, OUT, os.path.getsize(OUT))

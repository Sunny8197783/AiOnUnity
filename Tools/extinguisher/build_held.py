# Builds Assets/_AiOn/Resources/Props/KoreanExtinguisherHeld.glb: the extinguisher as it is held in the 3D extinguisher
# scene (Story/HeldExtinguisher.cs), first person.
#
#   blender -b --factory-startup --python-exit-code 1 -P Tools/extinguisher/build_held.py -- <source.gltf> <out.glb> <work dir> [<Male_Adult_10 dir>]
#
# (the last argument defaults to Assets/_AiOn/Art/People/Rocketbox/Male_Adult_10, found from this script's folder)
#
# From the CC0 Poly Haven korean_fire_extinguisher_01 (UM JOORIN), in the repo under ThirdParty/Props/RobotNativeEngine:
#   - the wall stand (받침대) is cut off: nobody carries the stand to a fire;
#   - the model's own hose (clipped to the body) is cut off: the game draws a live hose from the valve to the nozzle in the
#     left hand (a tube mesh that follows the view);
#   - the model's safety pin sits on the far side of the valve, out of sight from the holder's eyes: it is replaced by one
#     of our own on the near side (steel ring, pin, yellow tamper seal) that the game can pull and drop;
#   - the squeeze lever is split off with its origin on the hinge, so the game can press it.
# Added (ours, CC0 like the rest of the repo's own art): the nozzle horn with its crimped ferrule.
# The hands are 정민's own forearms and hands, from Microsoft Rocketbox Male_Adult_10 (MIT, in the repo under
# Art/People/Rocketbox): posed on the earlier knit gloves' placement (the right palm on the lever with the fingers
# wrapped round it, the left hand round the nozzle), cut at mid-forearm; see "hands (Rocketbox)" below.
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


# ------------------------------------------------------------------------------------------------ hand targets

# Right hand (Model frame): across the lever and the carry handle, palm on the lever's top, the fingers down its far
# side and under the carry handle, the thumb along the lever's top towards the hinge; the forearm back towards the
# holder (-Y), a little to the right and down. These are the points of the earlier knit gloves (wrist, the knuckle,
# middle and end joints and tip of each finger, the thumb); the Rocketbox hands below are posed on them (the right
# hand's palm and thumb; its fingers then wrap the lever: see wrap_fingers).
Y0, T = -0.030, 0.0125


def lever_top(x):
    return 0.621 + 0.30 * (x + 0.03)


def handle_bottom(x):
    return 0.585 - 0.20 * (x + 0.03)


def glove_finger_r(x, ln):
    zt, zb = lever_top(x), handle_bottom(x)
    mcp = Vector((x, Y0 + T + 0.010, zt + 0.006))
    pip = Vector((x, Y0 + T + 0.012, zt - 0.034 * ln))
    dip = Vector((x, Y0 + T + 0.010, max(zb + 0.014, pip.z - 0.024 * ln)))
    return [mcp, pip, dip, Vector((x, Y0 + 0.004, zb - 0.002))]


wrist_r = Vector((0.068, Y0 - 0.075, lever_top(0.06) + 0.028))
fore_r = forearm(wrist_r, "model")
log("forearm R", tuple(round(c, 3) for c in fore_r))
GLOVE_R = dict(wrist=wrist_r, fingers=[glove_finger_r(x, ln) for x, ln in ((0.026, 1.0), (0.049, 1.04), (0.071, 0.98), (0.091, 0.82))],
               thumb=[Vector((0.030, Y0 - 0.040, 0.668)), Vector((0.014, Y0 - 0.032, 0.660)), Vector((0.000, Y0 - 0.024, 0.651)), Vector((-0.010, Y0 - 0.019, 0.643))])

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
# forearm back to the left and down (Blender +X is the view's left here). The earlier gloves' points again.


def around(r, deg, y):
    a = math.radians(deg)
    return Vector((r * math.cos(a), y, r * math.sin(a)))


wrist_l = Vector((0.104, 0.092, -0.020))
fore_l = forearm(wrist_l, "kit")
log("forearm L", tuple(round(c, 3) for c in fore_l))
GLOVE_L = dict(wrist=wrist_l,
               fingers=[[around(0.034, -40, y), around(0.026, -110, y), around(0.0245, -170 + 10 * (1 - ln), y), around(0.0235, 145 - 25 * (1 - ln), y - 0.003)]
                        for y, ln in ((0.040, 1.0), (0.059, 1.04), (0.077, 0.98), (0.093, 0.85))],
               thumb=[Vector((0.050, 0.086, 0.002)), Vector((0.030, 0.068, 0.016)), Vector((0.014, 0.054, 0.0235)), Vector((-0.002, 0.044, 0.0245))])

# ------------------------------------------------------------------------------------------------ hands (Rocketbox)
#
# Both forearms and hands are 정민's own: Microsoft Rocketbox Male_Adult_10 (MIT; the red track jacket with the white
# stripe, his skin; Assets/_AiOn/Art/People/Rocketbox/Male_Adult_10, LICENSE.md one folder up). The FBX is posed here
# (the forearm aimed at the elbow, the wrist, the right hand's fingers wrapped round the lever, the left's closed until
# they touch the horn), the posed mesh is applied, smoothed, cut at mid-forearm and closed, then split at the cuff:
#   HandR / HandL: the bare hand and the jacket's ribbed cuff, its end made the mouth of a sleeve (a turned-in edge and
#   a dark lining) for the hands-on bench, which shows the hand alone;
#   SleeveR / SleeveL: the jacket sleeve from the cuff to mid-forearm, a child of its hand, so the whole forearm
#   follows HeldKit.SetSqueeze in one piece and the bench can still hide the sleeve by name.
# Materials HeldHandSkin / HeldHandSleeve: the forearm and hand corners of his body maps in a small atlas (colour sRGB,
# normal and metallic-roughness non-colour), embedded in the GLB.

RB_DIR = ARGS[3] if len(ARGS) > 3 else os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "Assets", "_AiOn", "Art", "People", "Rocketbox", "Male_Adult_10")
GAP = 0.0003  # skin stops this far off a surface (m)


def rb_import():
    before, mats0, imgs0 = set(bpy.data.objects), set(bpy.data.materials), set(bpy.data.images)
    bpy.ops.import_scene.fbx(filepath=os.path.join(RB_DIR, "Model", "Male_Adult_10.fbx"))
    new = [o for o in bpy.data.objects if o not in before]
    arm = next(o for o in new if o.type == "ARMATURE")
    body = next(o for o in new if o.type == "MESH")
    for o in new:
        if o.type not in ("ARMATURE", "MESH"):
            bpy.data.objects.remove(o)
    arm.animation_data_clear()
    body.shape_key_clear()
    slot = next(i for i, m in enumerate(body.data.materials) if m and m.name.endswith("_body"))
    for m in set(bpy.data.materials) - mats0:  # the FBX's own materials point at TGA files the repo does not have
        bpy.data.materials.remove(m)
    for i in set(bpy.data.images) - imgs0:
        bpy.data.images.remove(i)
    for pb in arm.pose.bones:
        pb.matrix_basis.identity()
    bpy.context.view_layer.update()
    return arm, body, slot


# The forearms and hands use two corners of his 2048 body map (u 0-0.25 and 0.75-1, v 0-0.33): those are copied
# texel for texel side by side into an atlas a quarter the size (colour 1024, normal 512, metallic-roughness 256), so
# the GPU holds what the hands show and not his whole body. The free band above them carries a ramp from shadowed
# jacket red to near black for the inside of the cuffs (see "opening" below).
ATLAS_ROWS = 676  # of 2048: v 0..0.33
RAMP_V = (0.80, 0.84)  # the ramp's rows (atlas v); it runs along u: RAMP_U[0] shadowed jacket .. RAMP_U[1] near black
RAMP_U = (0.08, 0.92)


def atlas_uv(u, v):
    """A UV of his body map -> the hands' atlas."""
    return (2.0 * u if u < 0.5 else 2.0 * u - 1.0), 2.0 * v


def rb_atlas(src, ramp):
    """src: HxWx4 (rows bottom-up, W a power of two); ramp(u array) -> RGBA rows. Returns the (W/2)^2 atlas."""
    w = src.shape[1]
    q, rows = w // 4, ATLAS_ROWS * w // 2048
    out = np.empty((w // 2, w // 2, 4), dtype=np.float32)
    out[:] = src[:rows, :q].reshape(-1, 4).mean(0)  # the free band: the arm's mean, so mip levels stay calm
    out[:rows, :q] = src[:rows, :q]
    out[:rows, q:2 * q] = src[:rows, 3 * q:]
    r0, r1 = int(RAMP_V[0] * w / 2) - 2, int(RAMP_V[1] * w / 2) + 2
    u = (np.arange(w // 2) + 0.5) / (w / 2)
    out[r0:r1] = ramp(u)[None]
    return out


def rb_materials():
    tex = os.path.join(RB_DIR, "Textures")

    def load(name):
        img = bpy.data.images.load(os.path.join(tex, name))
        px = np.array(img.pixels[:], dtype=np.float32).reshape(img.size[1], img.size[0], 4)
        bpy.data.images.remove(img)
        return px

    def smooth_ramp(u):
        t = np.clip((u - RAMP_U[0]) / (RAMP_U[1] - RAMP_U[0]), 0, 1)
        return t * t * (3 - 2 * t)

    def col_ramp(u):  # sRGB values: shadowed jacket red to near black
        t = smooth_ramp(u)[:, None]
        rgb = np.array([0.22, 0.05, 0.05]) * (1 - t) + np.array([0.035, 0.028, 0.028]) * t
        return np.concatenate([rgb, np.ones((len(u), 1))], 1)

    col_px = load("m024_body_color.jpg")
    cpx = col_px.copy()  # his whole body map: the cuts read skin or cloth from it (by his own UVs)
    a = rb_atlas(col_px, col_ramp)
    col = bpy.data.images.new("held_hand_color", a.shape[1], a.shape[0], alpha=False)
    col.pixels.foreach_set(a.ravel())
    col.filepath_raw = os.path.join(WORK, "held_hand_color.jpg")
    col.file_format = "JPEG"
    col.save(quality=92)
    col.pack()
    col.colorspace_settings.name = "sRGB"
    nrm = save_png("held_hand_normal", rb_atlas(load("m024_body_normal.jpg"), lambda u: np.tile([0.5, 0.5, 1.0, 1.0], (len(u), 1)))[::-1])  # OpenGL (+Y), as glTF wants
    nrm.colorspace_settings.is_data = True
    ms = load("m024_body_metallicsmooth.png")  # URP: R metallic, A smoothness
    mr = np.ones(ms.shape, dtype=np.float32)  # glTF: G roughness, B metallic
    mr[..., 1] = 1.0 - ms[..., 3]
    mr[..., 2] = ms[..., 0]
    mr_img = save_png("held_hand_mr", rb_atlas(mr, lambda u: np.tile([1.0, 0.95, 0.0, 1.0], (len(u), 1)))[::-1])
    mr_img.colorspace_settings.is_data = True
    mats = []
    for name in ("HeldHandSkin", "HeldHandSleeve"):
        m = bpy.data.materials.new(name)
        nt = m.node_tree
        bsdf = next(n for n in nt.nodes if n.type == "BSDF_PRINCIPLED")
        t = nt.nodes.new("ShaderNodeTexImage")
        t.image = col
        nt.links.new(t.outputs["Color"], bsdf.inputs["Base Color"])
        t = nt.nodes.new("ShaderNodeTexImage")
        t.image = mr_img
        sep = nt.nodes.new("ShaderNodeSeparateColor")
        nt.links.new(t.outputs["Color"], sep.inputs["Color"])
        nt.links.new(sep.outputs["Green"], bsdf.inputs["Roughness"])
        nt.links.new(sep.outputs["Blue"], bsdf.inputs["Metallic"])
        t = nt.nodes.new("ShaderNodeTexImage")
        t.image = nrm
        nm = nt.nodes.new("ShaderNodeNormalMap")
        nt.links.new(t.outputs["Color"], nm.inputs["Color"])
        nt.links.new(nm.outputs["Normal"], bsdf.inputs["Normal"])
        mats.append(m)
    return mats[0], mats[1], cpx


def bw(arm, name):
    return arm.matrix_world @ arm.pose.bones[name].matrix


def bw_rest(arm, name):
    return arm.matrix_world @ arm.data.bones[name].matrix_local


def set_bw(arm, name, mw):
    arm.pose.bones[name].matrix = arm.matrix_world.inverted() @ mw
    bpy.context.view_layer.update()


def turn(arm, name, axis, ang):
    m = bw(arm, name)
    p = m.translation.copy()
    set_bw(arm, name, Matrix.Translation(p) @ Matrix.Rotation(ang, 4, axis) @ Matrix.Translation(-p) @ m)


def hand_axes(w, i, m, p, right):
    """f: wrist to middle knuckle; a: across the knuckles towards the index; n: out of the palm."""
    f = (m - w).normalized()
    a = i - p
    a = (a - f * a.dot(f)).normalized()
    n = a.cross(f) if right else f.cross(a)
    return f, a, n


def basis(f, a, n, right):
    return Matrix((f, -a if right else a, n)).transposed()  # a proper rotation for either hand


class Weights:
    def __init__(self, body):
        names = [g.name for g in body.vertex_groups]
        nv = len(body.data.vertices)
        self.dom = [""] * nv
        self.side = {"R": np.zeros(nv), "L": np.zeros(nv)}
        for v in body.data.vertices:
            best, bwt = "", 0.0
            for g in v.groups:
                nm = names[g.group]
                if g.weight > bwt:
                    best, bwt = nm, g.weight
                for s in "RL":
                    if nm.startswith(f"Bip01 {s} ") and any(k in nm for k in ("Forearm", "Hand", "Finger")):
                        self.side[s][v.index] += g.weight
            self.dom[v.index] = best

    def idx(self, bones):
        bones = set(bones)
        return np.array([i for i, d in enumerate(self.dom) if d in bones], dtype=np.int64)


def posed(body):
    dg = bpy.context.evaluated_depsgraph_get()
    ev = body.evaluated_get(dg)
    me = ev.to_mesh()
    co = np.empty(len(me.vertices) * 3)
    me.vertices.foreach_get("co", co)
    ev.to_mesh_clear()
    mw = np.array(body.matrix_world)
    return co.reshape(-1, 3) @ mw[:3, :3].T + mw[:3, 3]


def tree_of(obs, turn=None):
    """One BVH over the objects' faces (world frame), optionally all turned by the 4x4 matrix turn."""
    from mathutils.bvhtree import BVHTree
    verts, polys = [], []
    for ob in obs:
        mw = (turn @ ob.matrix_world) if turn is not None else ob.matrix_world
        base = len(verts)
        verts += [mw @ v.co for v in ob.data.vertices]
        polys += [[base + i for i in p.vertices] for p in ob.data.polygons]
    return BVHTree.FromPolygons(verts, polys)


def min_clear(trees, pts):
    """The smallest signed distance of pts to the surfaces of any of the trees (negative inside), 1 when none is near."""
    best = 1.0
    for tree in trees:
        for p in pts:
            hit = tree.find_nearest(Vector(p), 0.03)
            if hit[0] is None:
                continue
            best = min(best, (Vector(p) - hit[0]).dot(hit[1]))
    return best


def fingers_of(s):
    return [[f"Bip01 {s} Finger{i}{k}" for k in ("", "1", "2")] for i in range(5)]


def seg_dir(arm, body, wts, chain, j):
    """chain[j]'s segment: to the next joint, or for the last bone to its farthest vertex (the finger's tip)."""
    h = bw(arm, chain[j]).translation
    if j + 1 < len(chain):
        return (bw(arm, chain[j + 1]).translation - h).normalized()
    co = posed(body)[wts.idx([chain[j]])]
    far = co[np.argmax(np.linalg.norm(co - np.array(h), axis=1))]
    return (Vector(far) - h).normalized()


def aim(arm, bone, d, want):
    want = want.normalized()
    ang = d.angle(want)
    if ang > 1e-4:
        turn(arm, bone, d.cross(want).normalized(), ang)


def grip(arm, body, wts, s, fore, glove, tree, turn_about=None, thumb_dir=None, seat=None, settle_fingers=True):
    """Poses side s on the glove's placement (build_held's earlier hands: wrist, knuckles, finger joints and thumb
    points), optionally all turned about (pivot, axis, degrees) first: the hand frame from the glove's wrist and
    knuckles, the middle knuckle on the glove's, the forearm aimed along -fore without a twist at the wrist, every finger
    and thumb segment along the glove's; then the palm lifted clear and each finger opened a little and closed again
    joint by joint until it touches (never through the lever, the handle or the horn)."""
    right = s == "R"
    hand = f"Bip01 {s} Hand"
    names = fingers_of(s)
    rot = Matrix.Identity(3)
    piv = Vector()
    if turn_about:
        piv, rot = Vector(turn_about[0]), Matrix.Rotation(math.radians(turn_about[2]), 3, turn_about[1])
    tr = lambda p: piv + rot @ (Vector(p) - piv)
    wg = tr(glove["wrist"])
    fingers = [[tr(p) for p in f] for f in glove["fingers"]]
    thumb = [tr(p) for p in glove["thumb"]]
    f_t, a_t, n_t = hand_axes(wg, fingers[0][0], fingers[1][0], fingers[3][0], right)

    wr, ir, mr, pr = (bw_rest(arm, b).translation for b in (hand, names[1][0], names[2][0], names[4][0]))
    f0, a0, n0 = hand_axes(wr, ir, mr, pr, right)
    dh = basis(f_t, a_t, n_t, right) @ basis(f0, a0, n0, right).transposed()
    fh = bw_rest(arm, f"Bip01 {s} Forearm").translation
    e0 = (wr - fh).normalized()
    p0 = (n0 - e0 * n0.dot(e0)).normalized()
    e1 = -Vector(fore).normalized()
    p1 = (n_t - e1 * n_t.dot(e1)).normalized()
    df = Matrix((e1, p1, e1.cross(p1))).transposed() @ Matrix((e0, p0, e0.cross(p0)))
    log(s, "wrist bend", round(math.degrees(f_t.angle(e1)), 1), "deg")

    def place(wrist):
        for bone, d in ((f"Bip01 {s} UpperArm", df), (f"Bip01 {s} Forearm", df), (hand, dh)):
            set_bw(arm, bone, Matrix.Translation(wrist) @ d.to_4x4() @ Matrix.Translation(-wr) @ bw_rest(arm, bone))

    wrist = fingers[1][0] - dh @ (mr - wr)
    place(wrist)
    for chain, pts in zip(names[1:], fingers):
        for j in range(3):
            aim(arm, chain[j], seg_dir(arm, body, wts, chain, j), pts[j + 1] - pts[j])
    tb = names[0]
    if thumb_dir is None:
        aim(arm, tb[0], seg_dir(arm, body, wts, tb, 0), thumb[0] - bw(arm, tb[0]).translation)
        aim(arm, tb[1], seg_dir(arm, body, wts, tb, 1), thumb[2] - thumb[0])
        aim(arm, tb[2], seg_dir(arm, body, wts, tb, 2), thumb[3] - thumb[2])
    else:  # the thumb laid along the bar instead (where the glove's thumb is out of this hand's reach)
        aim(arm, tb[1], seg_dir(arm, body, wts, tb, 1), Vector(thumb_dir))
        aim(arm, tb[2], seg_dir(arm, body, wts, tb, 2), Vector(thumb_dir))

    palm = wts.idx([hand])
    lift = 0
    while min_clear(tree, posed(body)[palm]) < GAP and lift < 30:
        wrist = wrist - n_t * 0.001
        place(wrist)
        lift += 1
    if seat is not None:
        # the palm set down on what it rests on (seat: a tree of that), the hand slid along itself to where it goes lowest
        def lowest(w0):
            lo, hi = -0.01, 0.03  # along n_t (towards the palm side), from w0
            for _ in range(12):
                mid = (lo + hi) / 2
                place(w0 + n_t * mid)
                if min_clear(tree, posed(body)[palm]) < GAP:
                    hi = mid
                else:
                    lo = mid
            place(w0 + n_t * lo)
            return lo, min_clear([seat], posed(body)[palm])
        best = None
        for sf in np.linspace(-0.012, 0.024, 7):
            w0 = wrist + f_t * float(sf)
            down, gap = lowest(w0)
            if best is None or gap < best[0]:
                best = (gap, w0 + n_t * down, float(sf))
        wrist = best[1]
        place(wrist)
        log(s, "palm seated: slid %.1f mm, gap to the seat %.1f mm" % (best[2] * 1000, best[0] * 1000))
    log(s, "wrist at", tuple(round(c, 4) for c in wrist), "palm lifted", lift, "mm")

    def close(chain, axis, limits, step):
        """Closes the joints about axis, round robin, each until it touches or reaches its limit."""
        idx = [wts.idx(chain[j:]) for j in range(3)]
        done, ang = [False] * 3, [0.0] * 3
        while min_clear(tree, posed(body)[idx[0]]) < GAP and ang[0] > -math.radians(40):  # still in: open the knuckle
            turn(arm, chain[0], axis, -math.radians(1))
            ang[0] -= math.radians(1)
        while not all(done):
            for j in range(3):
                if done[j]:
                    continue
                st = step
                while st >= math.radians(0.5):
                    if ang[j] + st > limits[j]:
                        st /= 2
                        continue
                    turn(arm, chain[j], axis, st)
                    if min_clear(tree, posed(body)[idx[j]]) < GAP:
                        turn(arm, chain[j], axis, -st)
                        st /= 2
                    else:
                        ang[j] += st
                        break
                else:
                    done[j] = True
        return ang

    def settle(chain, axis, opened=12.0, extra=20.0):
        for j in (2, 1, 0):
            turn(arm, chain[j], axis, -math.radians(opened))
        ang = close(chain, axis, [math.radians(opened + extra)] * 3, math.radians(2))
        return [round(math.degrees(a) - opened) for a in ang]

    for chain, pts in zip(names[1:], fingers if settle_fingers else []):
        k = (pts[1] - pts[0]).cross(pts[2] - pts[1])
        if k.length < 1e-6:
            k = (pts[1] - pts[0]).cross(n_t)
        log(s, chain[0][-7:], "vs glove", settle(chain, k.normalized()))
    tip = bw(arm, tb[2]).translation + seg_dir(arm, body, wts, tb, 2) * 0.025
    k = seg_dir(arm, body, wts, tb, 1).cross(tree[0].find_nearest(tip, 0.3)[0] - tip)
    log(s, "thumb vs glove", settle(tb, k.normalized(), 8.0, 25.0))
    return wrist, wg


def chain_fk(co0, bone_of, heads, k, ang):
    """Rigid forward kinematics of one finger: co0 (N,3) at zero flex, bone_of (N,) 0..2, heads (3,3) at zero flex,
    all three joints flexed about the same axis k by ang (3 radians)."""
    out = co0.copy()
    piv = [np.array(h) for h in heads]
    kk = np.array(k)
    for j in range(3):
        R = np.array(Matrix.Rotation(ang[j], 3, Vector(kk)))
        sel = bone_of >= j
        out[sel] = (out[sel] - piv[j]) @ R.T + piv[j]
        for q in range(j + 1, 3):
            piv[q] = (piv[q] - piv[j]) @ R.T + piv[j]
    return out


def signed_min(trees, pts):
    best = 1.0
    for tree in trees:
        for p in pts:
            hit = tree.find_nearest(Vector(p), 0.03)
            if hit[0] is None:
                continue
            d = (Vector(p) - hit[0]).dot(hit[1])
            if d < best:
                best = d
    return best


def wrap_fingers(arm, body, wts, s, trees, fan=(4.0, 0.0, -4.0, -7.0), gap=0.0):
    """The four fingers of side s wrapped round what the palm holds (trees[0]; the others are the same parts as the
    squeezed hand sees them). Each finger is first turned at its knuckle to lie alongside the middle one (fan: its
    spread from the middle finger, degrees, towards the thumb positive), then its knuckle, middle and end joints are
    flexed about one axis (0-110, 0-110, 0-85 degrees) to the pose that hugs the part closest (the mean over its three
    segments of each one's closest approach), searched on a grid and refined, with the end joint kept near its natural
    tie to the middle one (about 3/4) and no vertex of the finger more than -gap inside any of the trees: a finger
    slides round the lever instead of stopping where it first touches it.
    (The fingers wrap the lever, not the carry handle: from the palm on the lever's top to under the handle is about
    8.7 cm of metal plus the finger's own thickness, more than 정민's fingers (6.3 to 9.0 cm knuckle to tip) reach.)"""
    names = fingers_of(s)
    for chain in names[1:]:
        for b in chain:
            arm.pose.bones[b].matrix_basis.identity()
    bpy.context.view_layer.update()
    palm = posed(body)[wts.idx([f"Bip01 {s} Hand"])]
    c = Vector(palm.mean(0))
    mid_h = bw(arm, names[2][0]).translation
    mid_d = (bw(arm, names[2][1]).translation - mid_h).normalized()
    across = bw(arm, names[1][0]).translation - bw(arm, names[4][0]).translation  # little knuckle to index knuckle
    n = mid_d.cross(across).normalized()
    if (trees[0].find_nearest(c, 0.2)[0] - c).dot(n) < 0:
        n = -n  # n: the palm side (towards what it holds)
    dm = (mid_d - n * mid_d.dot(n)).normalized()
    to_thumb = 1.0 if dm.cross(across).dot(n) > 0 else -1.0
    for chain, fa in zip(names[1:], fan):
        h0 = bw(arm, chain[0]).translation
        d0 = (bw(arm, chain[1]).translation - h0).normalized()
        dp = (d0 - n * d0.dot(n)).normalized()
        th = dm.angle(dp) if dm.angle(dp) > 1e-5 else 0.0
        if dm.cross(dp).dot(n) < 0:
            th = -th
        turn(arm, chain[0], n, math.radians(fa) * to_thumb - th)
        heads = [bw(arm, b).translation.copy() for b in chain]
        d0 = (heads[1] - heads[0]).normalized()
        k = d0.cross(n).normalized()  # a positive turn about k closes the finger (towards n)
        assert (Matrix.Rotation(0.2, 3, k) @ d0).dot(n) > d0.dot(n)
        idx = wts.idx(chain)
        bone_of = np.array([chain.index(wts.dom[i]) for i in idx])
        co0 = posed(body)[idx]

        def score(g):
            pts = chain_fk(co0, bone_of, heads, k, [math.radians(v) for v in g])
            if signed_min(trees, pts) < gap:
                return None
            d = np.array([(Vector(p) - trees[0].find_nearest(Vector(p), 1.0)[0]).length for p in pts])
            return float(np.mean([d[bone_of == j].min() for j in range(3)])) + 0.0004 * abs(g[2] - 0.75 * g[1]) / 10.0

        best = None
        for g in ((m, p, d) for m in range(0, 111, 10) for p in range(0, 111, 10) for d in range(0, 86, 10)):
            sc = score(g)
            if sc is not None and (best is None or sc < best[0]):
                best = (sc, g)
        for step in (5, 2, 1):
            improved = True
            while improved:
                improved = False
                for j in range(3):
                    for sgn in (1, -1):
                        h = list(best[1])
                        h[j] += sgn * step
                        if not 0 <= h[j] <= (85 if j == 2 else 110):
                            continue
                        sc = score(tuple(h))
                        if sc is not None and sc < best[0] - 1e-7:
                            best, improved = (sc, tuple(h)), True
        g = best[1]
        for j in range(3):
            turn(arm, chain[j], k, math.radians(g[j]))
        # the skinned mesh blends at the joints: open all three a degree at a time while any of it is too far in
        opened = 0
        while min_clear(trees, posed(body)[idx]) < gap - 0.0002 and opened < 15:
            for j in (2, 1, 0):
                turn(arm, chain[j], k, -math.radians(1))
            opened += 1
        log(s, chain[0][-7:], "wrapped", g, "stand-off %.1f mm" % (best[0] * 1000), "opened", opened,
            "clear %.2f mm" % (min_clear(trees, posed(body)[idx]) * 1000))


def arm_meshes(arm, body, wts, slot, s, fore, cut_at, cuff_at, parent, mat_skin, mat_sleeve, cpx):
    """The posed side s as two objects: Hand<s> (hand and cuff, its end made a sleeve's opening) and Sleeve<s> (cuff to
    mid-forearm, closed at the cut), both in the parent's frame (which is the world frame while building)."""
    dg = bpy.context.evaluated_depsgraph_get()
    me = bpy.data.meshes.new_from_object(body.evaluated_get(dg), depsgraph=dg)
    me.transform(body.matrix_world)
    hand = f"Bip01 {s} Hand"
    wrist = bw(arm, hand).translation.copy()
    fore = Vector(fore).normalized()
    nv = len(me.vertices)
    # per-vertex flags (float attributes: they survive the cuts and the subdivision; new vertices get blends):
    # rb_hand: a finger's vertex (the cuts never touch the fingers, which can curl back past the cut planes);
    # rb_tube: the forearm, the wrist and the back of the hand (what the cuts may cross)
    flags = {"rb_keep": wts.side[s] >= 0.5, "rb_hand": np.zeros(nv, bool), "rb_tube": np.zeros(nv, bool)}
    flags["rb_hand"][wts.idx([b for c in fingers_of(s) for b in c])] = True
    flags["rb_tube"][wts.idx([hand, f"Bip01 {s} Forearm", f"Bip01 {s} UpperArm"])] = True
    for k, v in flags.items():
        me.attributes.new(k, "FLOAT", "POINT").data.foreach_set("value", v.astype(np.float32))
    for name in [u.name for u in me.uv_layers if u.name != "UVChannel_1"]:
        me.uv_layers.remove(me.uv_layers[name])

    bm = bmesh.new()
    bm.from_mesh(me)
    bpy.data.meshes.remove(me)
    lk = bm.verts.layers.float.get("rb_keep")
    bmesh.ops.delete(bm, geom=[f for f in bm.faces if f.material_index != slot or not all(v[lk] > 0.5 for v in f.verts)], context="FACES")

    def flood(bm, seeds, barrier):
        seen, stack = set(seeds), list(seeds)
        while stack:
            f = stack.pop()
            for e in f.edges:
                if e in barrier:
                    continue
                for g in e.link_faces:
                    if g not in seen:
                        seen.add(g)
                        stack.append(g)
        return seen

    def cut(bm, dist, clear):
        lh, lt = bm.verts.layers.float.get("rb_hand"), bm.verts.layers.float.get("rb_tube")
        geom = [f for f in bm.faces if any(v[lt] > 0.5 for v in f.verts) and not any(v[lh] > 0.01 for v in f.verts)]
        edges = list({e for f in geom for e in f.edges})
        verts = list({v for f in geom for v in f.verts})
        r = bmesh.ops.bisect_plane(bm, geom=geom + edges + verts, dist=1e-6, plane_co=wrist + fore * dist, plane_no=fore, clear_outer=clear)
        return {g for g in r["geom_cut"] if isinstance(g, bmesh.types.BMEdge)}

    def hand_seeds(bm):
        lh = bm.verts.layers.float.get("rb_hand")
        return [f for f in bm.faces if any(v[lh] > 0.5 for v in f.verts)]

    def colour_at(uv):
        h, w = cpx.shape[:2]
        return cpx[min(h - 1, max(0, int(uv.y * h))), min(w - 1, max(0, int(uv.x * w)))]

    def is_skin(uv):
        r, g, b, _ = colour_at(uv)
        return r - b > 0.12 and g > 0.25

    def cap(bm, edges_on_rim):
        """Closes the open rims (a fan round a centre), flat lit, in the darkest jacket colour on the rim (the inside of
        the sleeve); the faces are marked 99 for the jacket's material."""
        nl, uvl = bm.loops.layers.float_vector.get("rb_n"), bm.loops.layers.uv.get("UVChannel_1")
        rims = [e for e in edges_on_rim if e.is_boundary]
        if not rims:
            return
        for f in bmesh.ops.holes_fill(bm, edges=rims, sides=0)["faces"]:
            ring = [o[uvl].uv.copy() for l in f.loops for o in l.vert.link_loops if o.face is not f]
            cloth = [uv for uv in ring if not is_skin(uv)] or ring
            dark = min(cloth, key=lambda uv: float(sum(colour_at(uv)[:3])))
            # a 3-texel patch round that colour, laid out flat (a zero-area UV face leaves the tangents undefined)
            c = f.calc_center_median()
            n = f.normal.normalized()
            e1 = (f.verts[0].co - c)
            e1 = (e1 - n * e1.dot(n)).normalized()
            e2 = n.cross(e1)
            r = max((v.co - c).length for v in f.verts) or 1.0
            for g in bmesh.ops.poke(bm, faces=[f])["faces"]:
                g.normal_update()
                g.material_index = 99
                for l in g.loops:
                    l[nl] = g.normal.copy()
                    d = (l.vert.co - c) / r
                    l[uvl].uv = dark + Vector((d.dot(e1), d.dot(e2))) * 0.0007

    def opening(bm, inset=0.003, depth=0.007, shrink=0.72):
        """Closes each open rim as the mouth of a sleeve: the cloth's edge turned in by inset, a lining depth deep that
        narrows (shrink) towards the hand, and a cap at its bottom. The edge keeps the jacket's texture; the lining
        and the cap take the atlas's ramp from shadowed jacket red to near black, so from behind the end reads as a
        dark sleeve opening, not a lid. The new faces are flagged (rb_lin) so their UVs are already the atlas's."""
        uvl, nl = bm.loops.layers.uv.get("UVChannel_1"), bm.loops.layers.float_vector.get("rb_n")
        fl = bm.faces.layers.int.get("rb_lin") or bm.faces.layers.int.new("rb_lin")
        bm.verts.ensure_lookup_table()
        rims = {e for e in bm.edges if e.is_boundary}
        while rims:
            first = min(rims, key=lambda e: min(v.index for v in e.verts))
            loop, seen = [], {first}
            stack = [first]
            while stack:
                e = stack.pop()
                loop.append(e)
                for v in e.verts:
                    for o in v.link_edges:
                        if o in rims and o not in seen:
                            seen.add(o)
                            stack.append(o)
            rims -= seen
            ring = sorted({v for e in loop for v in e.verts}, key=lambda v: v.index)
            c = sum((v.co for v in ring), Vector()) / len(ring)
            c2 = c - fore * depth
            in1, in2 = {}, {}
            for v in ring:
                r = v.co - c
                r -= fore * r.dot(fore)
                p1 = c + r * (1 - inset / max(r.length, 1e-6))
                in1[v] = bm.verts.new(p1)
                in2[v] = bm.verts.new(c2 + (p1 - c) * shrink)
            hub = bm.verts.new(c2)
            new = []
            for e in sorted(loop, key=lambda e: min(v.index for v in e.verts)):
                lp = e.link_loops[0]
                a, b = lp.vert, lp.link_loop_next.vert  # the shell runs a -> b here: the new faces run b -> a
                uva, uvb = lp[uvl].uv.copy(), lp.link_loop_next[uvl].uv.copy()
                if (uvb - uva).length < 1e-5:
                    uvb = uva + Vector((0.001, 0))
                du = Vector((uva.y - uvb.y, uvb.x - uva.x)).normalized() * 0.002  # the edge's width, across its UVs
                f = bm.faces.new((b, a, in1[a], in1[b]))
                f.material_index = lp.face.material_index
                for l, uv in zip(f.loops, (uvb, uva, uva + du, uvb + du)):
                    l[uvl].uv = uv
                new.append(f)
                for quad in ((in1[b], in1[a], in2[a], in2[b]), (in2[b], in2[a], hub)):
                    f = bm.faces.new(quad)
                    f[fl] = 1
                    f.material_index = 99
                    # along the ramp (u) from the edge inwards; the rows (v) only give the face an area
                    us = (RAMP_U[0], RAMP_U[0], 0.75, 0.75) if len(quad) == 4 else (0.75, 0.75, RAMP_U[1])
                    vs = (RAMP_V[0] + 0.01, RAMP_V[1] - 0.01, RAMP_V[1] - 0.01, RAMP_V[0] + 0.01) if len(quad) == 4 else (RAMP_V[0] + 0.01, RAMP_V[1] - 0.01, 0.5 * (RAMP_V[0] + RAMP_V[1]))
                    for l, u, v in zip(f.loops, us, vs):
                        l[uvl].uv = (u, v)
                    new.append(f)
            for f in new:
                f.normal_update()
                for l in f.loops:
                    l[nl] = f.normal.copy()

    cut(bm, cut_at, True)
    attached = flood(bm, hand_seeds(bm), set())
    bmesh.ops.delete(bm, geom=[f for f in bm.faces if f not in attached], context="FACES")

    # one Catmull-Clark level: the Rocketbox arm is low poly (an 8-sided sleeve reads as a box this close to the eye)
    me = bpy.data.meshes.new("ArmTmp")
    bm.to_mesh(me)
    bm.free()
    tmp = link(bpy.data.objects.new("ArmTmp", me))
    sub = tmp.modifiers.new("Subdivide", "SUBSURF")
    sub.levels = sub.render_levels = 1
    dg = bpy.context.evaluated_depsgraph_get()
    me2 = bpy.data.meshes.new_from_object(tmp.evaluated_get(dg), depsgraph=dg)
    bpy.data.objects.remove(tmp)
    bpy.data.meshes.remove(me)
    me2.shade_smooth()
    # the smooth arm's own corner normals, carried through the split, so the seam between hand and sleeve never shows
    cn = np.empty(len(me2.loops) * 3, dtype=np.float32)
    me2.corner_normals.foreach_get("vector", cn)
    me2.attributes.new("rb_n", "FLOAT_VECTOR", "CORNER").data.foreach_set("vector", cn)
    bm = bmesh.new()
    bm.from_mesh(me2)
    bpy.data.meshes.remove(me2)
    # and the jacket once more (the sleeve's outline and the cuff's end are what the eye catches): its edges split
    # with smoothing; the faces at the border with the hand are split to match, so no T-junctions
    lh = bm.verts.layers.float.get("rb_hand")
    jacket = [e for e in bm.edges if all(v[lh] < 0.01 and (v.co - wrist).dot(fore) > -0.012 for v in e.verts)]
    bmesh.ops.subdivide_edges(bm, edges=jacket, cuts=1, smooth=1.0, use_grid_fill=True, quad_corner_type="INNER_VERT")
    cap(bm, [e for e in bm.edges if e.is_boundary])
    split = cut(bm, cuff_at, False)
    hand_faces = flood(bm, hand_seeds(bm), split)

    objs = []
    for name, mine in ((f"Hand{s}", True), (f"Sleeve{s}", False)):
        b2 = bm.copy()
        b2.faces.ensure_lookup_table()
        bm.faces.ensure_lookup_table()
        bmesh.ops.delete(b2, geom=[b2.faces[i] for i, f in enumerate(bm.faces) if (f in hand_faces) != mine], context="FACES")
        fl = b2.faces.layers.int.get("rb_lin") or b2.faces.layers.int.new("rb_lin")
        if mine:
            opening(b2)  # the bench shows the hand without its sleeve
        # skin or jacket by the colour under each face (both materials share the maps: the split only names them)
        uvl = b2.loops.layers.uv.get("UVChannel_1")
        for f in b2.faces:
            uv = sum((l[uvl].uv for l in f.loops), Vector((0, 0))) / len(f.loops)
            f.material_index = 0 if mine and f.material_index != 99 and not f[fl] and is_skin(uv) else 1  # (a sleeve is all jacket)
        for f in b2.faces:  # his UVs -> the hands' atlas (the cuff's lining has the atlas's already)
            if not f[fl]:
                for l in f.loops:
                    l[uvl].uv = atlas_uv(*l[uvl].uv)
        bmesh.ops.remove_doubles(b2, verts=b2.verts, dist=5e-5)  # the cuts left a sliver or two
        bmesh.ops.dissolve_degenerate(b2, edges=b2.edges, dist=5e-5)
        bmesh.ops.triangulate(b2, faces=[f for f in b2.faces if len(f.verts) > 4])  # and a few n-gons
        for f in b2.faces:  # a sliver whose UVs fell in a line has no tangent frame: open it a hair
            uvs = [l[uvl].uv.copy() for l in f.loops]
            if abs(sum(uvs[i].x * uvs[i - 1].y - uvs[i - 1].x * uvs[i].y for i in range(len(uvs)))) < 2e-9:
                e = uvs[1] - uvs[0] if (uvs[1] - uvs[0]).length > 1e-7 else Vector((1, 0))
                f.loops[1][uvl].uv = uvs[1] + Vector((-e.y, e.x)).normalized() * 2e-4
        me = bpy.data.meshes.new(name)
        b2.to_mesh(me)
        b2.free()
        cnv = np.empty(len(me.loops) * 3, dtype=np.float32)
        me.attributes["rb_n"].data.foreach_get("vector", cnv)
        cnv = cnv.reshape(-1, 3)
        cnv /= np.maximum(np.linalg.norm(cnv, axis=1, keepdims=True), 1e-8)
        for k in ("rb_n", "rb_keep", "rb_hand", "rb_tube", "rb_lin"):
            if k in me.attributes:
                me.attributes.remove(me.attributes[k])
        me.uv_layers["UVChannel_1"].name = "UVMap"
        used = sorted({p.material_index for p in me.polygons})  # only the slots its faces use
        remap = {old: new for new, old in enumerate(used)}
        me.polygons.foreach_set("material_index", [remap[p.material_index] for p in me.polygons])
        for old in used:
            me.materials.append(mat_skin if old == 0 else mat_sleeve)
        me.shade_smooth()
        me.normals_split_custom_set(cnv.tolist())
        me.update()
        objs.append(link(bpy.data.objects.new(name, me), parent if mine else objs[0]))
    bm.free()
    return objs


arm_rb, body_rb, slot_rb = rb_import()
MAT_SKIN, MAT_ARM, SKIN_PX = rb_materials()
W_RB = Weights(body_rb)
bpy.context.view_layer.update()  # (Model and NozzleKit are at the world origin while building: their frames are the world's)

# right: the glove's grip turned 30 degrees about the lever (the knuckles up a little, so the wrist bends about 48
# degrees instead of 78), then the four fingers wrapped round the lever.
# HeldKit.SetSqueeze turns the lever by up to LeverTravel (9 degrees) and the hand by half that about the hinge, so the
# fingers are also kept out of the extinguisher as the squeezed hand sees it (the body turned back by 4.5 degrees, the
# lever on by 4.5).
tip_off = bpy.data.objects["LeverTip"].matrix_world.translation - pivot
squeeze_axis = Vector((-tip_off.y, tip_off.x, 0.0)).normalized()  # HeldKit: cross(lever, down), in Blender's frame


def about_hinge(deg):
    return Matrix.Translation(pivot) @ Matrix.Rotation(math.radians(deg), 4, squeeze_axis) @ Matrix.Translation(-pivot)


assert (about_hinge(9) @ (pivot + tip_off)).z < (pivot + tip_off).z  # a positive turn presses the lever down
fixed_r = [body, ring, shaft, seal, seal_tag]
trees_r = [tree_of(fixed_r + [lever]), tree_of(fixed_r, about_hinge(-4.5)), tree_of([lever], about_hinge(4.5))]
wrist_rr, _ = grip(arm_rb, body_rb, W_RB, "R", fore_r, GLOVE_R, trees_r, turn_about=((0, Y0, 0.655), "X", 30), seat=tree_of([lever]), settle_fingers=False)
wrap_fingers(arm_rb, body_rb, W_RB, "R", trees_r)
# left: the glove's grip turned 35 degrees about the horn (the palm lower, the fingers up its right side; the wrist
# bends about 35 degrees instead of 65)
wrist_ll, _ = grip(arm_rb, body_rb, W_RB, "L", fore_l, GLOVE_L, [tree_of([horn, ferrule])], turn_about=((0, 0, 0), "Y", 35),
                   thumb_dir=(-0.3, -0.85, 0.45), seat=tree_of([horn]))
log("wrist R", tuple(round(c, 3) for c in wrist_rr), "glove", tuple(round(c, 3) for c in wrist_r))
log("wrist L", tuple(round(c, 3) for c in wrist_ll), "glove", tuple(round(c, 3) for c in wrist_l))
hand_r, sleeve_r = arm_meshes(arm_rb, body_rb, W_RB, slot_rb, "R", fore_r, 0.21, 0.022, model, MAT_SKIN, MAT_ARM, SKIN_PX)
hand_l, sleeve_l = arm_meshes(arm_rb, body_rb, W_RB, slot_rb, "L", fore_l, 0.21, 0.022, kit, MAT_SKIN, MAT_ARM, SKIN_PX)
rb_meshes = [body_rb.data]
bpy.data.objects.remove(body_rb)
arm_data = arm_rb.data
bpy.data.objects.remove(arm_rb)
bpy.data.armatures.remove(arm_data)
for m in rb_meshes:
    bpy.data.meshes.remove(m)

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
                                export_animations=False, export_cameras=False, export_lights=False,
                                export_copyright="Extinguisher: Poly Haven korean_fire_extinguisher_01 by UM JOORIN, CC0; "
                                                 "hands: Microsoft Rocketbox Male_Adult_10, MIT, Copyright (c) 2020 Microsoft")
log("export", res, OUT, os.path.getsize(OUT))

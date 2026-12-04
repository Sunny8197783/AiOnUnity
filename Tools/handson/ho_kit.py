# Shared helpers of the hands-on device models (Tools/handson/build_models.py): materials, mesh builders that work in
# the model's own frame, boolean pockets, text as geometry (large legends only; small print is a texture, see
# ho_print.py), and the bake that turns every object into a plain exportable mesh (modifiers applied, n-gons
# triangulated, hard edges split, weighted normals, box UVs or the UVs of a print).
#
# Every builder takes MODEL coordinates (Blender: +X the viewer's right when looking at the front, the front toward -Y,
# up +Z, metres). An object is created with obj(): its origin goes to "at" (the mechanical pivot), its own rotation stays
# identity unless "rot" is given, so the bench code can write localRotation / localPosition without a rest offset.
import math
import os

import bmesh
import bpy
from mathutils import Matrix, Vector

FONT_PATH = os.path.normpath(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..",
                                          "Assets", "_AiOn", "Resources", "Fonts", "Pretendard-SemiBold.ttf"))
MW = {}        # object name -> world matrix (model frame) of every node made here
CUTTERS = []   # boolean cutter objects (removed after the bake)
PRINTED = {}   # object name -> function(bm, world matrix) that writes the UVs of a printed object (ho_print.py)
PREBAKE = []   # functions run at the start of bake_all (ho_print.py renders its images there); never cleared
ON_CLEAN = []  # functions run by clean(); never cleared
WORK = [None]  # scratch folder of the running build (the print images are also saved there for review)
_FONT = [None]
_AREA = {}


# ----------------------------------------------------------------------------------------------- scene and materials

def clean():
    for ob in list(bpy.data.objects):
        bpy.data.objects.remove(ob, do_unlink=True)
    for coll in (bpy.data.meshes, bpy.data.materials, bpy.data.images, bpy.data.curves, bpy.data.fonts, bpy.data.cameras, bpy.data.lights):
        for d in list(coll):
            coll.remove(d)
    MW.clear()
    CUTTERS.clear()
    PRINTED.clear()
    _AREA.clear()
    _FONT[0] = None
    for f in ON_CLEAN:
        f()


def lin(c):
    """One sRGB channel (0..1) to linear."""
    return c / 12.92 if c <= 0.04045 else ((c + 0.055) / 1.055) ** 2.4


def srgb(hex_):
    h = hex_.lstrip("#")
    return tuple(lin(int(h[i:i + 2], 16) / 255.0) for i in (0, 2, 4))


# name: (sRGB hex, roughness, metallic, emission strength, alpha). Metallic is 0 or 1; metal base colours are bright
# (reflectance), dielectrics stay inside sRGB 30..240.
PALETTE = {
    "HO_PlasticRed":    ("#B4301F", 0.42, 0, 0, 1),   # the radio shell, valve levers
    "HO_PlasticDark":   ("#26282B", 0.48, 0, 0, 1),   # charcoal mouldings: knobs, bezels, levers
    "HO_PlasticGrey":   ("#6E7276", 0.50, 0, 0, 1),
    "HO_PlasticLight":  ("#D9D5C8", 0.46, 0, 0, 1),   # ivory: breaker bodies, the board box, scale plates
    "HO_PlasticWhite":  ("#E8E8E4", 0.40, 0, 0, 1),
    "HO_PlasticYellow": ("#E0A814", 0.40, 0, 0, 1),   # the flashlight body, the test button
    "HO_PlasticBlue":   ("#1F4E86", 0.38, 0, 0, 1),   # the jacket of the cells
    "HO_PaintYellow":   ("#D9A520", 0.55, 0, 0, 1),   # painted gas pipe
    "HO_Enamel":        ("#1C1D1F", 0.30, 0, 0, 1),   # black enamel of the range
    "HO_Rubber":        ("#1E1F21", 0.85, 0, 0, 1),
    "HO_Hose":          ("#8A8C8A", 0.62, 0, 0, 1),   # the flexible hose of the range
    "HO_Wall":          ("#DAD8D0", 0.75, 0, 0, 1),
    "HO_Tile":          ("#ECEAE4", 0.22, 0, 0, 1),
    "HO_Counter":       ("#8C8478", 0.55, 0, 0, 1),
    "HO_MetalBrushed":  ("#C4C6C8", 0.36, 1, 0, 1),   # aluminium / stainless
    "HO_Chrome":        ("#E6E7E8", 0.12, 1, 0, 1),   # reflector, antenna, contacts
    "HO_Brass":         ("#D8B66A", 0.32, 1, 0, 1),
    "HO_Iron":          ("#3A3B3D", 0.62, 0, 0, 1),   # burner caps (cast, matt: painted, so dielectric)
    "HO_Solar":         ("#1B2540", 0.14, 0, 0, 1),
    "HO_Glass":         ("#E6F0F2", 0.05, 0, 0, 0.08),   # 0.16 read as a grey film over the scale under a room light
    "HO_Smoke":         ("#3A4046", 0.08, 0, 0, 0.42),   # the smoked window of the board door
    "HO_Grout":         ("#A6A59E", 0.90, 0, 0, 1),
    "HO_PaintGrey":     ("#B4B8B6", 0.50, 0, 0, 1),   # the painted case of the gas meter
    "HO_PrintWhite":    ("#EDEDE8", 0.55, 0, 0, 1),
    "HO_PrintDark":     ("#222426", 0.55, 0, 0, 1),
    "HO_PrintRed":      ("#C02A1C", 0.50, 0, 0, 1),
    "HO_Label":         ("#C9CCCC", 0.50, 0, 0, 1),
    # The lamps are exported OFF (dark, no emission), like every other part of the rest pose.
    "HO_LedGreenOff":   ("#1E4A2C", 0.22, 0, 0, 1),   # PowerLed
    "HO_LedAmberOff":   ("#5C4318", 0.22, 0, 0, 1),   # ChargeLed
    "HO_BulbOff":       ("#C9C5B4", 0.15, 0, 0, 1),   # Bulb (a frosted lamp)
}

# node -> (material it is exported with, sRGB colour it glows in when the bench switches it on). The bench makes the
# lit material itself (MiniStudio.Glow(colour, intensity)); nothing emissive is in the files.
LAMPS = {
    "PowerLed":  ("HO_LedGreenOff", "#2FD05A"),
    "ChargeLed": ("HO_LedAmberOff", "#F0A020"),
    "Bulb":      ("HO_BulbOff", "#FFF2C8"),
}


def mat(name):
    m = bpy.data.materials.get(name)
    if m:
        return m
    hex_, rough, metal, emit, alpha = PALETTE[name]
    rgb = srgb(hex_)
    m = bpy.data.materials.new(name)
    if not m.node_tree:
        m.use_nodes = True
    bsdf = next(n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
    bsdf.inputs["Base Color"].default_value = (*rgb, 1.0)
    bsdf.inputs["Roughness"].default_value = rough
    bsdf.inputs["Metallic"].default_value = float(metal)
    m.diffuse_color = (*rgb, alpha)
    m.roughness = rough
    m.metallic = float(metal)
    if emit:
        bsdf.inputs["Emission Color"].default_value = (*rgb, 1.0)
        bsdf.inputs["Emission Strength"].default_value = emit  # 1.0: no KHR_materials_emissive_strength needed
    if alpha < 1:
        bsdf.inputs["Alpha"].default_value = alpha
        m.surface_render_method = "BLENDED"
    return m


# ----------------------------------------------------------------------------------------------- objects

def node(name, parent=None, at=(0, 0, 0), rot=None):
    """An empty at model position at (a marker or a group). rot (a 3x3 in the model frame) only for mounts."""
    e = bpy.data.objects.new(name, None)
    e.empty_display_size = 0.01
    bpy.context.scene.collection.objects.link(e)
    _place(e, parent, at, rot)
    return e


def _place(ob, parent, at, rot):
    pm = MW[parent.name] if parent else Matrix.Identity(4)
    r = (rot.to_4x4() if rot else pm.to_3x3().to_4x4())
    w = Matrix.Translation(Vector(at)) @ r
    MW[ob.name] = w
    if parent:
        ob.parent = parent
        ob.matrix_parent_inverse = Matrix.Identity(4)
    ob.matrix_basis = pm.inverted() @ w


def obj(name, bm, material, parent=None, at=None, bevel=0.0, segs=3, smooth=True, rot=None, edge=0.0):
    """A mesh object from bm (model coordinates). bevel: rounding of the base shape (before any pocket is cut);
    edge: a fine second bevel after the pockets, so cut rims catch a highlight too."""
    if at is None:
        at = MW[parent.name].translation if parent else (0, 0, 0)
    me = bpy.data.meshes.new(name)
    ob = bpy.data.objects.new(name, me)
    bpy.context.scene.collection.objects.link(ob)
    _place(ob, parent, at, rot)
    fix_normals(bm)
    bm.transform(MW[ob.name].inverted())
    bm.normal_update()
    bm.to_mesh(me)
    bm.free()
    me.materials.append(mat(material))
    ob["ho_smooth"] = bool(smooth)
    ob["ho_edge"] = float(edge)
    if bevel > 0:
        b = ob.modifiers.new("Bevel", "BEVEL")
        b.width = bevel
        b.segments = segs
        b.limit_method = "ANGLE"
        b.angle_limit = math.radians(40)
        b.harden_normals = False
    return ob


def fix_normals(bm):
    """Every closed island of bm faces outward (signed volume), whatever order its faces were made in."""
    bm.verts.index_update()
    parent = list(range(len(bm.verts)))

    def find(i):
        while parent[i] != i:
            parent[i] = parent[parent[i]]
            i = parent[i]
        return i
    for e in bm.edges:
        a, b = find(e.verts[0].index), find(e.verts[1].index)
        if a != b:
            parent[a] = b
    groups = {}
    for f in bm.faces:
        groups.setdefault(find(f.verts[0].index), []).append(f)
    for faces in groups.values():
        if any(len(e.link_faces) != 2 for f in faces for e in f.edges):
            continue
        bmesh.ops.recalc_face_normals(bm, faces=faces)
        o = faces[0].verts[0].co.copy()
        vol = 0.0
        for f in faces:
            vs = [v.co - o for v in f.verts]
            for i in range(1, len(vs) - 1):
                vol += vs[0].dot(vs[i].cross(vs[i + 1]))
        if vol < 0:
            bmesh.ops.reverse_faces(bm, faces=faces)


def cut(ob, bm, bevel=0.0, segs=3):
    """Cut the shape in bm (model coordinates, a closed solid) out of ob: a real pocket, applied at the bake."""
    me = bpy.data.meshes.new("cut")
    bm.normal_update()
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(me)
    bm.free()
    me.materials.append(ob.data.materials[0])  # the pocket walls take the material of what they are cut from
    c = bpy.data.objects.new("_cut_%d" % len(CUTTERS), me)
    bpy.context.scene.collection.objects.link(c)
    if bevel > 0:
        b = c.modifiers.new("Bevel", "BEVEL")
        b.width = bevel
        b.segments = segs
        b.limit_method = "ANGLE"
        b.angle_limit = math.radians(40)
    c.hide_render = True
    c.display_type = "WIRE"
    CUTTERS.append(c)
    m = ob.modifiers.new("Cut", "BOOLEAN")
    m.operation = "DIFFERENCE"
    m.solver = "EXACT"
    m.object = c
    return c


def box_uv(bm, scale=4.0):
    """Box projection (1 m = scale UV units): a tiling detail map lands evenly on every face."""
    uv = bm.loops.layers.uv.verify()
    for f in bm.faces:
        n = f.normal
        ax = max(range(3), key=lambda i: abs(n[i]))
        for loop in f.loops:
            co = loop.vert.co
            if ax == 0:
                loop[uv].uv = (co.y * scale, co.z * scale)
            elif ax == 1:
                loop[uv].uv = (co.x * scale, co.z * scale)
            else:
                loop[uv].uv = (co.x * scale, co.y * scale)


def _apply(ob):
    dg = bpy.context.evaluated_depsgraph_get()
    me = bpy.data.meshes.new_from_object(ob.evaluated_get(dg), preserve_all_data_layers=True, depsgraph=dg)
    old = ob.data
    ob.modifiers.clear()
    ob.data = me
    bpy.data.meshes.remove(old)
    me.name = ob.name
    while len(me.materials) > 1:  # one material per node: a studio dresses a part by its name
        me.materials.pop(index=len(me.materials) - 1)
    me.polygons.foreach_set("material_index", [0] * len(me.polygons))


def bake_all():
    """Every mesh object becomes its final mesh. Order: base bevel and pockets; the fine edge bevel; n-gons to
    triangles; edges sharper than 38 degrees split; weighted normals; box UVs."""
    bpy.context.view_layer.update()
    for f in PREBAKE:
        f()
    meshes = [o for o in bpy.data.objects if o.type == "MESH" and o not in CUTTERS]
    for ob in meshes:
        if ob.modifiers:
            _apply(ob)
    for c in list(CUTTERS):
        me = c.data
        bpy.data.objects.remove(c, do_unlink=True)
        bpy.data.meshes.remove(me)
    CUTTERS.clear()
    for ob in meshes:
        if ob.get("ho_edge", 0.0) > 0:
            bm = bmesh.new()
            bm.from_mesh(ob.data)
            bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-6)
            bm.to_mesh(ob.data)
            bm.free()
            b = ob.modifiers.new("Edge", "BEVEL")
            b.width = ob["ho_edge"]
            b.segments = 2
            b.limit_method = "ANGLE"
            b.angle_limit = math.radians(50)
            b.harden_normals = False
            _apply(ob)
    for ob in meshes:
        bm = bmesh.new()
        bm.from_mesh(ob.data)
        bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=2e-6)
        bmesh.ops.dissolve_degenerate(bm, edges=bm.edges, dist=1e-6)
        ng = [f for f in bm.faces if len(f.verts) > 4]
        if ng:
            bmesh.ops.triangulate(bm, faces=ng)
        bm.normal_update()
        smooth = bool(ob.get("ho_smooth", True))
        for f in bm.faces:
            f.smooth = smooth
        for e in bm.edges:
            if len(e.link_faces) == 2:
                e.smooth = e.calc_face_angle(0.0) < math.radians(38)
        if ob.name in PRINTED:
            PRINTED[ob.name](bm, MW[ob.name])
        else:
            box_uv(bm)
        bm.to_mesh(ob.data)
        bm.free()
        if smooth:
            w = ob.modifiers.new("Weighted", "WEIGHTED_NORMAL")
            w.keep_sharp = True
            w.weight = 50
            _apply(ob)
        for k in ("ho_smooth", "ho_edge"):
            if k in ob:
                del ob[k]


# ----------------------------------------------------------------------------------------------- shapes (model frame)

def _frame(w):
    """A rotation whose third column is the unit vector w."""
    w = Vector(w).normalized()
    u = w.orthogonal().normalized()
    v = w.cross(u)
    return Matrix((u, v, w)).transposed()


def box(bm, lo, hi):
    r = bmesh.ops.create_cube(bm, size=1.0)
    lo, hi = Vector(lo), Vector(hi)
    c, s = (lo + hi) / 2, hi - lo
    for v in r["verts"]:
        v.co = Vector((v.co.x * s.x, v.co.y * s.y, v.co.z * s.z)) + c
    return r["verts"]


def cyl(bm, r, p0, p1, segs=24, r2=None):
    """A capped cylinder (or cone: r at p0, r2 at p1) between two points."""
    p0, p1 = Vector(p0), Vector(p1)
    d = p1 - p0
    res = bmesh.ops.create_cone(bm, cap_ends=True, cap_tris=False, segments=segs, radius1=r, radius2=r if r2 is None else r2, depth=d.length)
    m = _frame(d)
    c = (p0 + p1) / 2
    for v in res["verts"]:
        v.co = m @ v.co + c
    return res["verts"]


def lathe(bm, profile, p0, axis, segs=32, closed=False):
    """A solid of revolution: profile [(radius, along)], measured from p0 along axis. Radius 0 makes a pole. With
    closed the last ring joins the first (a ring that never touches the axis)."""
    p0 = Vector(p0)
    m = _frame(axis)
    rings = []
    for r, t in profile:
        if r <= 1e-9:
            rings.append([bm.verts.new(p0 + m @ Vector((0, 0, t)))])
        else:
            rings.append([bm.verts.new(p0 + m @ Vector((r * math.cos(a), r * math.sin(a), t))) for a in (2 * math.pi * i / segs for i in range(segs))])
    pairs = list(zip(rings, rings[1:]))
    if closed:
        pairs.append((rings[-1], rings[0]))
    faces = []
    for a, b in pairs:
        for i in range(segs):
            j = (i + 1) % segs
            if len(a) == 1 and len(b) == 1:
                continue
            if len(a) == 1:
                faces.append(bm.faces.new((a[0], b[i], b[j])))
            elif len(b) == 1:
                faces.append(bm.faces.new((a[i], a[j], b[0])))
            else:
                faces.append(bm.faces.new((a[i], a[j], b[j], b[i])))
    if not closed:
        for ring, flip in ((rings[0], True), (rings[-1], False)):
            if len(ring) > 1:
                faces.append(bm.faces.new(list(reversed(ring)) if flip else ring))
    bmesh.ops.recalc_face_normals(bm, faces=faces)
    return faces


def gear(bm, r_out, r_in, teeth, p0, p1, duty=0.5):
    """A knurled wheel: flat-topped ridges between radius r_in and r_out, as a capped prism from p0 to p1."""
    p0, p1 = Vector(p0), Vector(p1)
    m = _frame(p1 - p0)
    pts = []
    for i in range(teeth):
        a0 = 2 * math.pi * i / teeth
        da = 2 * math.pi / teeth
        for f, r in ((0.0, r_out), (duty * 0.8, r_out), (duty, r_in), (0.92, r_in)):
            a = a0 + da * f
            pts.append((r * math.cos(a), r * math.sin(a)))
    lo = [bm.verts.new(p0 + m @ Vector((x, y, 0))) for x, y in pts]
    hi = [bm.verts.new(p1 + m @ Vector((x, y, 0))) for x, y in pts]
    n = len(pts)
    faces = [bm.faces.new((lo[i], lo[(i + 1) % n], hi[(i + 1) % n], hi[i])) for i in range(n)]
    faces.append(bm.faces.new(list(reversed(lo))))
    faces.append(bm.faces.new(hi))
    bmesh.ops.recalc_face_normals(bm, faces=faces)


def ring_gear(bm, r_out, r_in, bore, teeth, p0, p1, duty=0.5):
    """A knurled sleeve: gear() with a round hole of radius bore through it (a grip ring round a hollow tube)."""
    p0, p1 = Vector(p0), Vector(p1)
    m = _frame(p1 - p0)
    out, inn = [], []
    for i in range(teeth):
        a0 = 2 * math.pi * i / teeth
        da = 2 * math.pi / teeth
        for f, r in ((0.0, r_out), (duty * 0.8, r_out), (duty, r_in), (0.92, r_in)):
            a = a0 + da * f
            out.append((r * math.cos(a), r * math.sin(a)))
            inn.append((bore * math.cos(a), bore * math.sin(a)))
    n = len(out)
    lo = [bm.verts.new(p0 + m @ Vector((x, y, 0))) for x, y in out]
    hi = [bm.verts.new(p1 + m @ Vector((x, y, 0))) for x, y in out]
    li = [bm.verts.new(p0 + m @ Vector((x, y, 0))) for x, y in inn]
    hj = [bm.verts.new(p1 + m @ Vector((x, y, 0))) for x, y in inn]
    faces = []
    for i in range(n):
        j = (i + 1) % n
        faces.append(bm.faces.new((lo[i], lo[j], hi[j], hi[i])))
        faces.append(bm.faces.new((li[j], li[i], hj[i], hj[j])))
        faces.append(bm.faces.new((lo[j], lo[i], li[i], li[j])))
        faces.append(bm.faces.new((hi[i], hi[j], hj[j], hj[i])))
    bmesh.ops.recalc_face_normals(bm, faces=faces)


def turned(bm, verts, angle, axis, about):
    """Turn verts (as returned by box / cyl) by angle (radians) about the model axis "X" / "Y" / "Z" through about."""
    about = Vector(about)
    m = Matrix.Rotation(angle, 3, axis)
    for v in verts:
        v.co = about + m @ (v.co - about)


def rrect(x0, x1, y0, y1, r, per=5):
    """2D points of a rounded rectangle, counter-clockwise."""
    r = min(r, (x1 - x0) / 2 - 1e-6, (y1 - y0) / 2 - 1e-6)
    pts = []
    for cx, cy, a0 in ((x1 - r, y1 - r, 0), (x0 + r, y1 - r, 90), (x0 + r, y0 + r, 180), (x1 - r, y0 + r, 270)):
        for k in range(per + 1):
            a = math.radians(a0 + 90 * k / per)
            pts.append((cx + r * math.cos(a), cy + r * math.sin(a)))
    return pts


PLANES = {"XZ": lambda u, v, w: (u, w, v), "XY": lambda u, v, w: (u, v, w), "YZ": lambda u, v, w: (w, u, v)}


def prism(bm, pts, plane, a0, a1):
    """A closed prism: the 2D outline pts in plane ("XZ": (x, z), "XY": (x, y), "YZ": (y, z)) from a0 to a1 along
    the normal axis of the plane."""
    f = PLANES[plane]
    lo = [bm.verts.new(f(u, v, a0)) for u, v in pts]
    hi = [bm.verts.new(f(u, v, a1)) for u, v in pts]
    n = len(pts)
    faces = [bm.faces.new((lo[i], lo[(i + 1) % n], hi[(i + 1) % n], hi[i])) for i in range(n)]
    faces.append(bm.faces.new(list(reversed(lo))))
    faces.append(bm.faces.new(hi))
    bmesh.ops.recalc_face_normals(bm, faces=faces)
    return faces


def rplate(bm, plane, u0, u1, v0, v1, a0, a1, r, per=5):
    return prism(bm, rrect(u0, u1, v0, v1, r, per), plane, a0, a1)


def dome(bm, r, height, p0, axis, segs=20, rings=5):
    """A spherical cap of base radius r bulging height along axis from p0, closed underneath."""
    rs = (r * r + height * height) / (2 * height)
    a0 = math.asin(min(1.0, r / rs))
    prof = [(0, 0)]
    for k in range(rings, 0, -1):
        a = a0 * k / rings
        prof.append((rs * math.sin(a), rs * math.cos(a) - (rs - height)))
    prof.append((0, height))
    lathe(bm, prof, p0, axis, segs)


def catmull(points, per=8, closed=False):
    pts = [Vector(p) for p in points]
    n = len(pts)
    out = []
    last = n if closed else n - 1
    for i in range(last):
        if closed:
            p0, p1, p2, p3 = pts[(i - 1) % n], pts[i], pts[(i + 1) % n], pts[(i + 2) % n]
        else:
            p0, p1, p2, p3 = pts[max(0, i - 1)], pts[i], pts[i + 1], pts[min(n - 1, i + 2)]
        for k in range(per):
            t = k / per
            out.append(0.5 * (2 * p1 + (p2 - p0) * t + (2 * p0 - 5 * p1 + 4 * p2 - p3) * t * t + (3 * p1 - p0 - 3 * p2 + p3) * t * t * t))
    if not closed:
        out.append(pts[-1])
    return out


def tube(bm, path, radius, sides=12, squash=1.0, closed=False, radii=None):
    """A tube along path (parallel-transport frames), capped, or joined end to start when closed. radii: one
    radius per path point (a tapering part)."""
    path = [Vector(p) for p in path]
    n_path = len(path)
    rings = []
    t_prev = ((path[1] - path[-1]) if closed else (path[1] - path[0])).normalized()
    n = t_prev.orthogonal().normalized()
    for i, p in enumerate(path):
        if closed:
            t = (path[(i + 1) % n_path] - path[(i - 1) % n_path]).normalized()
        else:
            t = (path[min(i + 1, n_path - 1)] - path[max(i - 1, 0)]).normalized()
        axis = t_prev.cross(t)
        if axis.length > 1e-7:
            n = Matrix.Rotation(t_prev.angle(t), 3, axis.normalized()) @ n
        t_prev = t
        b = t.cross(n).normalized()
        rr = radii[i] if radii else radius
        rings.append([bm.verts.new(p + n * (rr * math.cos(a)) + b * (rr * squash * math.sin(a))) for a in (2 * math.pi * k / sides for k in range(sides))])
    pairs = list(zip(rings, rings[1:]))
    if closed:
        a, c = rings[-1], rings[0]
        off = min(range(sides), key=lambda j: (c[j].co - a[0].co).length)
        pairs.append((a, c[off:] + c[:off]))
    faces = []
    for a, c in pairs:
        for k in range(sides):
            faces.append(bm.faces.new((a[k], a[(k + 1) % sides], c[(k + 1) % sides], c[k])))
    if not closed:
        faces.append(bm.faces.new(list(reversed(rings[0]))))
        faces.append(bm.faces.new(rings[-1]))
    bmesh.ops.recalc_face_normals(bm, faces=faces)


def coil(p0, axis, r0, r1, length, turns, per=14):
    """The centre line of a coil spring from p0 along axis: radius r0 at the seat to r1 at the free end."""
    p0 = Vector(p0)
    m = _frame(axis)
    n = int(turns * per)
    out = []
    for i in range(n + 1):
        r = r0 + (r1 - r0) * i / n
        a = 2 * math.pi * i / per
        out.append(p0 + m @ Vector((r * math.cos(a), r * math.sin(a), length * i / n)))
    return out


# ----------------------------------------------------------------------------------------------- text as geometry

FACING = {  # the columns: where the right, the up and the face normal of the text go
    "-Y": ((1, 0, 0), (0, 0, 1), (0, -1, 0)),
    "+Y": ((-1, 0, 0), (0, 0, 1), (0, 1, 0)),
    "+Z": ((1, 0, 0), (0, 1, 0), (0, 0, 1)),
    "+X": ((0, 1, 0), (0, 0, 1), (1, 0, 0)),
    "-X": ((0, -1, 0), (0, 0, 1), (-1, 0, 0)),
}


def _text_mesh(s, height, res, align="CENTER", extrude=0.0):
    """The string as a mesh in the XY plane (Pretendard), filled, extruded both ways by extrude."""
    if _FONT[0] is None:
        _FONT[0] = bpy.data.fonts.load(FONT_PATH)
    cu = bpy.data.curves.new("txt", "FONT")
    cu.body = s
    cu.font = _FONT[0]
    cu.size = height
    cu.extrude = extrude
    cu.resolution_u = res
    cu.align_x = align
    cu.align_y = "CENTER"
    cu.fill_mode = "BOTH"
    ob = bpy.data.objects.new("txt", cu)
    bpy.context.scene.collection.objects.link(ob)
    dg = bpy.context.evaluated_depsgraph_get()
    me = bpy.data.meshes.new_from_object(ob.evaluated_get(dg))
    bpy.data.objects.remove(ob, do_unlink=True)
    bpy.data.curves.remove(cu)
    return me


def text_area(s, res):
    """Filled area of the string at em size 1 and curve resolution res. Blender's fill drops whole strokes of some
    Hangul glyphs at low resolution (the sweep of the giyeok in 가 at res 1): callers compare two resolutions."""
    key = (s, res)
    if key not in _AREA:
        me = _text_mesh(s, 1.0, res)
        _AREA[key] = sum(p.area for p in me.polygons)
        bpy.data.meshes.remove(me)
    return _AREA[key]


def text_tris(s, height, align="CENTER"):
    """The string as flat triangles [((x, y), (x, y), (x, y))] for a print (ho_print.py): fine curves (res 8),
    checked against a second, independent fill (res 6)."""
    a, b = text_area(s, 8), text_area(s, 6)
    assert abs(a - b) <= 0.02 * max(a, b), "the fill of %r differs between res 8 and 6 (%.4f / %.4f)" % (s, a, b)
    me = _text_mesh(s, height, 8, align)
    out = []
    for p in me.polygons:
        v = [me.vertices[i].co for i in p.vertices]
        for i in range(1, len(v) - 1):
            out.append(((v[0].x, v[0].y), (v[i].x, v[i].y), (v[i + 1].x, v[i + 1].y)))
    bpy.data.meshes.remove(me)
    return out


def text(bm, s, height, at, facing="-Y", proud=0.0004, sink=0.0003, align="CENTER", spin=0.0, res=3, union=False):
    """Raised lettering (Pretendard, the font of the game): height is the em size, at a point ON the surface, the
    letters stand proud of it and reach sink into it (their hidden back faces are dropped). For legends of about 6 mm
    and taller only: smaller print is a texture (ho_print.py), because thin raised strokes crawl in a camera without
    MSAA. The fill is checked against a fine one: a glyph that lost more than 5 % of its area is an error.
    union: weld a glyph drawn as overlapping strokes into one skin (Pretendard does not need it)."""
    a, ref = text_area(s, res), text_area(s, 8)
    assert abs(a - ref) <= 0.05 * ref, "the fill of %r at res %d lost area (%.4f of %.4f): raise res" % (s, res, a, ref)
    me = _text_mesh(s, height, res, align, (proud + sink) / 2)
    tb = bmesh.new()
    tb.from_mesh(me)
    bmesh.ops.remove_doubles(tb, verts=tb.verts, dist=1e-7)
    if union:
        # Hangul glyphs are drawn as overlapping strokes: a self-union leaves one skin (no doubled, fighting faces).
        # The union needs a second operand: a small block far below, dropped again afterwards.
        tb.to_mesh(me)
        tb.free()
        ob = bpy.data.objects.new("txt", me)
        bpy.context.scene.collection.objects.link(ob)
        far = bmesh.new()
        box(far, (-0.001, -0.001, -5.001), (0.001, 0.001, -4.999))
        fme = bpy.data.meshes.new("far")
        far.to_mesh(fme)
        far.free()
        fob = bpy.data.objects.new("far", fme)
        bpy.context.scene.collection.objects.link(fob)
        m = ob.modifiers.new("Union", "BOOLEAN")
        m.operation = "UNION"
        m.solver = "EXACT"
        m.use_self = True
        m.object = fob
        dg = bpy.context.evaluated_depsgraph_get()
        me2 = bpy.data.meshes.new_from_object(ob.evaluated_get(dg))
        tb = bmesh.new()
        tb.from_mesh(me2)
        bpy.data.meshes.remove(me2)
        bpy.data.objects.remove(ob, do_unlink=True)
        bpy.data.objects.remove(fob, do_unlink=True)
        bpy.data.meshes.remove(fme)
        bmesh.ops.delete(tb, geom=[v for v in tb.verts if v.co.z < -1.0], context="VERTS")
    bpy.data.meshes.remove(me)
    tb.normal_update()
    bmesh.ops.delete(tb, geom=[f for f in tb.faces if f.normal.z < -0.5], context="FACES")
    r, u, nrm = (Vector(c) for c in FACING[facing])
    m = Matrix((r, u, nrm)).transposed().to_4x4()
    m = Matrix.Translation(Vector(at) + nrm * ((proud - sink) / 2)) @ m @ Matrix.Rotation(spin, 4, "Z")
    tb.transform(m)
    tmp = bpy.data.meshes.new("tmp")
    tb.to_mesh(tmp)
    tb.free()
    bm.from_mesh(tmp)
    bpy.data.meshes.remove(tmp)


def plus(bm, at, facing, size, proud=0.0004, sink=0.0004, bar=0.22, minus=False):
    """A moulded + (or a bar, minus) of two boxes on a surface."""
    r, u, n = (Vector(c) for c in (FACING[facing] if isinstance(facing, str) else facing))
    at = Vector(at)
    h, w = size / 2, size * bar / 2
    for a, b in (((h, w),) if minus else ((h, w), (w, h))):
        vs = box(bm, (-1, -1, -1), (1, 1, 1))
        for v in vs:
            v.co = at + r * (v.co.x * a) + u * (v.co.y * b) + n * (proud if v.co.z > 0 else -sink)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)

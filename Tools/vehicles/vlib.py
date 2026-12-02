"""
Blender helpers for the vehicle builder (run inside Blender 5.2, see build_vehicles.py).

Bodies are lattice cages (box-modelling style: quads only, no n-gons) that get Catmull-Clark subdivision with edge
creases, wheel-arch booleans and inset window / lamp frames; everything else (wheels, interiors, bike tubes) is built
straight into meshes by MeshBuilder. Units are metres, the front faces -Y (Unity +Z after the FBX export), +Z is up.
"""
import math

import bmesh
import bpy
from mathutils import Matrix, Vector

NZ = 6  # side rows of a lattice body (rocker, sill, door, shoulder, window bottom, window top, roof edge)

# ------------------------------------------------------------------------------------------------ materials (preview)

PREVIEW = {
    # name: (base colour sRGB, metallic, roughness, extra)
    "M_Paint": ((0.80, 0.81, 0.82), 0.45, 0.18, {"coat": 1.0}),
    "M_Glass": ((0.05, 0.07, 0.08), 0.0, 0.02, {"alpha": 0.35}),
    "M_GlassTint": ((0.015, 0.018, 0.02), 0.0, 0.02, {"alpha": 0.85}),
    "M_Trim": ((0.035, 0.035, 0.037), 0.0, 0.62, {}),
    "M_TrimGloss": ((0.012, 0.012, 0.013), 0.0, 0.08, {}),
    "M_Chrome": ((0.85, 0.86, 0.88), 1.0, 0.07, {}),
    "M_Grille": ((0.03, 0.03, 0.032), 0.2, 0.35, {}),
    "M_HeadLamp": ((0.75, 0.77, 0.80), 0.8, 0.08, {}),
    "M_TailLamp": ((0.45, 0.02, 0.02), 0.0, 0.08, {}),
    "M_Underbody": ((0.025, 0.025, 0.025), 0.0, 0.9, {}),
    "M_Plate": ((0.95, 0.95, 0.95), 0.0, 0.35, {}),
    "M_Interior": ((0.06, 0.06, 0.065), 0.0, 0.8, {}),
    "M_Rubber": ((0.03, 0.03, 0.03), 0.0, 0.88, {}),
    "M_Rim": ((0.62, 0.63, 0.65), 0.9, 0.28, {}),
    "M_Brake": ((0.33, 0.33, 0.34), 0.9, 0.45, {}),
    "M_Caliper": ((0.20, 0.20, 0.21), 0.5, 0.5, {}),
    "M_Aluminium": ((0.70, 0.71, 0.72), 0.9, 0.35, {}),
    "M_Steel": ((0.55, 0.56, 0.58), 1.0, 0.25, {}),
    "M_BusBody": ((0.9, 0.9, 0.9), 0.15, 0.25, {"coat": 0.6}),
    "M_BusSign": ((0.02, 0.02, 0.02), 0.0, 0.4, {}),
    "M_BikeFrame": ((0.10, 0.22, 0.32), 0.3, 0.22, {"coat": 0.6}),
    "M_Saddle": ((0.03, 0.03, 0.03), 0.0, 0.55, {}),
    "M_Basket": ((0.55, 0.56, 0.58), 1.0, 0.3, {}),
    "M_ScooterBody": ((0.85, 0.86, 0.86), 0.2, 0.2, {"coat": 0.8}),
    "M_DeliveryBox": ((0.62, 0.08, 0.06), 0.0, 0.4, {}),
    "M_Reflector": ((0.9, 0.35, 0.02), 0.0, 0.2, {}),
    "M_DoorRecess": ((0.03, 0.03, 0.03), 0.0, 0.7, {}),
    "M_BusRoof": ((0.86, 0.87, 0.87), 0.0, 0.45, {}),
    "M_Floor": ((0.20, 0.21, 0.22), 0.0, 0.8, {}),
    "M_Seat": ((0.10, 0.22, 0.45), 0.0, 0.7, {}),
    "M_Pole": ((0.95, 0.75, 0.10), 0.3, 0.3, {}),
}


def srgb_to_lin(c):
    return c / 12.92 if c <= 0.04045 else ((c + 0.055) / 1.055) ** 2.4


def preview_material(name, tex=None, tex_mode="mul", emission=None):
    """A Principled material close to the Unity one (only for the review renders; Unity builds its own)."""
    m = bpy.data.materials.get(name)
    if m:
        return m
    m = bpy.data.materials.new(name)
    col, met, rough, extra = PREVIEW.get(name, ((0.5, 0.5, 0.5), 0.0, 0.5, {}))
    nt = m.node_tree
    bsdf = next(n for n in nt.nodes if n.type == "BSDF_PRINCIPLED")
    bsdf.inputs["Base Color"].default_value = (*[srgb_to_lin(c) for c in col], 1)
    bsdf.inputs["Metallic"].default_value = met
    bsdf.inputs["Roughness"].default_value = rough
    if "coat" in extra:
        bsdf.inputs["Coat Weight"].default_value = extra["coat"]
        bsdf.inputs["Coat Roughness"].default_value = 0.03
    if "alpha" in extra:
        bsdf.inputs["Alpha"].default_value = 1 - (1 - extra["alpha"]) * 0.9
        bsdf.inputs["Transmission Weight"].default_value = 1 - extra["alpha"]
    if tex:
        img = bpy.data.images.load(tex, check_existing=True)
        tn = nt.nodes.new("ShaderNodeTexImage")
        tn.image = img
        if tex_mode == "mul":
            mix = nt.nodes.new("ShaderNodeMix")
            mix.data_type = "RGBA"
            mix.blend_type = "MULTIPLY"
            mix.inputs[0].default_value = 1.0
            mix.inputs[6].default_value = bsdf.inputs["Base Color"].default_value
            nt.links.new(tn.outputs["Color"], mix.inputs[7])
            nt.links.new(mix.outputs[2], bsdf.inputs["Base Color"])
        else:
            nt.links.new(tn.outputs["Color"], bsdf.inputs["Base Color"])
        if emission is not None:
            nt.links.new(tn.outputs["Color"], bsdf.inputs["Emission Color"])
            bsdf.inputs["Emission Strength"].default_value = emission
    elif emission is not None:
        bsdf.inputs["Emission Color"].default_value = bsdf.inputs["Base Color"].default_value
        bsdf.inputs["Emission Strength"].default_value = emission
    return m


def set_slots(mesh, names):
    mesh.materials.clear()
    for n in names:
        mesh.materials.append(preview_material(n))


# ------------------------------------------------------------------------------------------------ mesh builder

class MeshBuilder:
    """Accumulates vertices and polygons with material names; to_mesh() makes a Blender mesh."""

    def __init__(self):
        self.v = []
        self.f = []
        self.fm = []
        self.mats = []
        self.uv = {}  # (face index) -> list of uv per corner

    def mat(self, name):
        if name not in self.mats:
            self.mats.append(name)
        return self.mats.index(name)

    def vert(self, p):
        self.v.append(Vector(p))
        return len(self.v) - 1

    def face(self, idx, mat, uv=None):
        self.f.append(list(idx))
        self.fm.append(self.mat(mat))
        if uv:
            self.uv[len(self.f) - 1] = uv
        return len(self.f) - 1

    def extend(self, other, matrix=None):
        base = len(self.v)
        for p in other.v:
            self.v.append(matrix @ p if matrix else p.copy())
        for i, (f, m) in enumerate(zip(other.f, other.fm)):
            fi = self.face([base + j for j in f], other.mats[m])
            if i in other.uv:
                self.uv[fi] = other.uv[i]
        if matrix and matrix.determinant() < 0:
            for fi in range(len(self.f) - len(other.f), len(self.f)):
                self.f[fi].reverse()
                if fi in self.uv:
                    self.uv[fi] = list(reversed(self.uv[fi]))

    # --- primitives

    def lathe(self, profile, segs, mat, center=(0, 0, 0), a0=0.0, a1=2 * math.pi, closed_loop=True, flip=False):
        """Revolves profile [(rho, x)] about the X axis through center. Returns the vertex rings."""
        c = Vector(center)
        full = closed_loop and abs(a1 - a0 - 2 * math.pi) < 1e-6
        n = segs if full else segs + 1
        rings = []
        for s in range(n):
            a = a0 + (a1 - a0) * s / segs
            ca, sa = math.cos(a), math.sin(a)
            rings.append([self.vert(c + Vector((x, rho * ca, rho * sa))) for rho, x in profile])
        for s in range(segs):
            r0, r1 = rings[s], rings[(s + 1) % n]
            for k in range(len(profile) - 1):
                q = [r0[k], r0[k + 1], r1[k + 1], r1[k]]
                self.face(q[::-1] if flip else q, mat)
        return rings

    def disc(self, center, r, x, segs, mat, facing=1, r_in=0.0):
        """A flat disc (or annulus) in the YZ plane at offset x, facing +X (facing=1) or -X."""
        c = Vector(center)
        if r_in > 0:
            outer = [self.vert(c + Vector((x, r * math.cos(2 * math.pi * s / segs), r * math.sin(2 * math.pi * s / segs)))) for s in range(segs)]
            inner = [self.vert(c + Vector((x, r_in * math.cos(2 * math.pi * s / segs), r_in * math.sin(2 * math.pi * s / segs)))) for s in range(segs)]
            for s in range(segs):
                q = [inner[s], inner[(s + 1) % segs], outer[(s + 1) % segs], outer[s]]
                self.face(q if facing < 0 else q[::-1], mat)
            return
        mid = self.vert(c + Vector((x, 0, 0)))
        ring = [self.vert(c + Vector((x, r * math.cos(2 * math.pi * s / segs), r * math.sin(2 * math.pi * s / segs)))) for s in range(segs)]
        for s in range(segs):
            t = [mid, ring[s], ring[(s + 1) % segs]]
            self.face(t if facing > 0 else t[::-1], mat)

    def cyl(self, p0, p1, r, segs, mat, caps=True, r1=None):
        """A cylinder (or cone when r1 is given) from p0 to p1."""
        p0, p1 = Vector(p0), Vector(p1)
        d = (p1 - p0)
        L = d.length
        if L < 1e-9:
            return
        z = d / L
        x = z.orthogonal().normalized()
        y = z.cross(x)
        r1 = r if r1 is None else r1
        a = [self.vert(p0 + (x * math.cos(2 * math.pi * s / segs) + y * math.sin(2 * math.pi * s / segs)) * r) for s in range(segs)]
        b = [self.vert(p1 + (x * math.cos(2 * math.pi * s / segs) + y * math.sin(2 * math.pi * s / segs)) * r1) for s in range(segs)]
        for s in range(segs):
            self.face([a[s], a[(s + 1) % segs], b[(s + 1) % segs], b[s]], mat)
        if caps:
            self.face(a[::-1], mat)
            self.face(b, mat)

    def box(self, center, size, mat, rot=None):
        c = Vector(center)
        hx, hy, hz = size[0] / 2, size[1] / 2, size[2] / 2
        R = rot or Matrix.Identity(3)
        pts = [c + R @ Vector((sx * hx, sy * hy, sz * hz)) for sz in (-1, 1) for sy in (-1, 1) for sx in (-1, 1)]
        i = [self.vert(p) for p in pts]
        for q in ([0, 2, 3, 1], [4, 5, 7, 6], [0, 1, 5, 4], [2, 6, 7, 3], [0, 4, 6, 2], [1, 3, 7, 5]):
            self.face([i[k] for k in q], mat)

    def tube(self, pts, r, segs, mat, closed=False, caps=True, radii=None):
        """Sweeps a circle along a polyline with parallel-transported frames."""
        pts = [Vector(p) for p in pts]
        n = len(pts)
        tans = []
        for i in range(n):
            if closed:
                t = pts[(i + 1) % n] - pts[i - 1]
            else:
                t = (pts[min(i + 1, n - 1)] - pts[max(i - 1, 0)])
            tans.append(t.normalized())
        normal = tans[0].orthogonal().normalized()
        rings = []
        for i in range(n):
            if i > 0:
                axis = tans[i - 1].cross(tans[i])
                if axis.length > 1e-8:
                    ang = tans[i - 1].angle(tans[i])
                    normal = (Matrix.Rotation(ang, 3, axis.normalized()) @ normal).normalized()
            b = tans[i].cross(normal)
            rr = radii[i] if radii else r
            rings.append([self.vert(pts[i] + (normal * math.cos(2 * math.pi * s / segs) + b * math.sin(2 * math.pi * s / segs)) * rr) for s in range(segs)])
        m = n if closed else n - 1
        for i in range(m):
            a, b2 = rings[i], rings[(i + 1) % n]
            for s in range(segs):
                self.face([a[s], a[(s + 1) % segs], b2[(s + 1) % segs], b2[s]], mat)
        if caps and not closed:
            self.face(rings[0][::-1], mat)
            self.face(rings[-1], mat)

    def torus(self, center, R, r, segs, rsegs, mat, axis="X"):
        """A torus around the X axis (wheel tyre / ring)."""
        prof = [(R + r * math.cos(2 * math.pi * k / rsegs), r * math.sin(2 * math.pi * k / rsegs)) for k in range(rsegs)]
        c = Vector(center)
        rings = []
        for s in range(segs):
            a = 2 * math.pi * s / segs
            rings.append([self.vert(c + Vector((x, rho * math.cos(a), rho * math.sin(a)))) for rho, x in prof])
        for s in range(segs):
            r0, r1 = rings[s], rings[(s + 1) % segs]
            for k in range(rsegs):
                self.face([r0[k], r1[k], r1[(k + 1) % rsegs], r0[(k + 1) % rsegs]], mat)

    def rounded_box(self, center, size, radius, mat, segs=2, rot=None):
        """A box with rounded edges (superellipse-ish lattice), for seats, boxes, cushions."""
        sub = MeshBuilder()
        bm = bmesh.new()
        bmesh.ops.create_cube(bm, size=1.0)
        bmesh.ops.scale(bm, vec=Vector(size), verts=bm.verts)
        bmesh.ops.bevel(bm, geom=list(bm.edges), offset=min(radius, min(size) * 0.49), segments=segs, affect="EDGES", profile=0.5)
        R = (rot or Matrix.Identity(3)).to_4x4()
        T = Matrix.Translation(Vector(center)) @ R
        for v in bm.verts:
            sub.v.append(T @ v.co)
        for f in bm.faces:
            sub.face([v.index for v in f.verts], mat)
        bm.free()
        self.extend(sub)

    def to_mesh(self, name, smooth_angle=40.0):
        me = bpy.data.meshes.new(name)
        me.from_pydata([tuple(p) for p in self.v], [], self.f)
        me.validate(clean_customdata=False)
        set_slots(me, self.mats)
        mi = [0] * len(me.polygons)
        for i, m in enumerate(self.fm[: len(me.polygons)]):
            mi[i] = m
        me.polygons.foreach_set("material_index", mi)
        if self.uv:
            uvl = me.uv_layers.new(name="UVMap")
            for fi, uvs in self.uv.items():
                if fi >= len(me.polygons):
                    continue
                p = me.polygons[fi]
                for k, li in enumerate(p.loop_indices):
                    uvl.data[li].uv = uvs[k % len(uvs)]
        smooth(me, smooth_angle)
        return me


def smooth(me, angle_deg):
    me.polygons.foreach_set("use_smooth", [True] * len(me.polygons))
    me.set_sharp_from_angle(angle=math.radians(angle_deg))
    me.update()


def new_object(name, mesh, parent=None, coll=None, loc=(0, 0, 0)):
    ob = bpy.data.objects.new(name, mesh)
    (coll or bpy.context.scene.collection).objects.link(ob)
    ob.location = loc
    if parent:
        ob.parent = parent
    return ob


def new_empty(name, parent=None, coll=None, loc=(0, 0, 0)):
    ob = bpy.data.objects.new(name, None)
    ob.empty_display_size = 0.2
    (coll or bpy.context.scene.collection).objects.link(ob)
    ob.location = loc
    if parent:
        ob.parent = parent
    return ob


# ------------------------------------------------------------------------------------------------ lattice body

def section(st):
    """Side profile rows (z, half width) k = 0..6 of one station."""
    f, zb, belt, top, crown, hw, hwt, cab = st
    lerp = lambda a, b, t: a + (b - a) * t
    k0 = (zb, hw - 0.045)
    k1 = (zb + 0.09, hw - 0.008)
    k2 = (zb + (belt - zb) * 0.55, hw)
    k3 = (belt, hw - 0.012)
    c4 = (belt + 0.035, hw - 0.055)
    c5 = (top - 0.06, hwt + 0.035)
    h4 = (belt + (top - belt) * 0.5, lerp(hw - 0.012, hwt, 0.55))
    h5 = (belt + (top - belt) * 0.86, lerp(hw - 0.012, hwt, 0.9))
    k4 = (lerp(h4[0], c4[0], cab), lerp(h4[1], c4[1], cab))
    k5 = (lerp(h5[0], c5[0], cab), lerp(h5[1], c5[1], cab))
    k6 = (top, hwt)
    return [k0, k1, k2, k3, k4, k5, k6]


def ring_order(nx):
    """The cage ring as (i, k) around the section: up the +X side, across the top, down -X, back across the bottom."""
    r = [(nx, k) for k in range(NZ + 1)]
    r += [(i, NZ) for i in range(nx - 1, -1, -1)]
    r += [(0, k) for k in range(NZ - 1, -1, -1)]
    r += [(i, 0) for i in range(1, nx)]
    return r


def lattice_body(spec, cap_rows=(0.7, 1.0, 1.0, 0.85, 0.55, 0.35, 0.15)):
    """
    Builds the cage of a body from spec['stations']. Returns (bmesh, tags) where tags[face] is
    ('side', j, k, sign) | ('top', j, i) | ('bot', j, i) | ('front', i, k) | ('rear', i, k).
    """
    L = spec["L"]
    nx = spec["nx"]
    sts = spec["stations"]
    N = len(sts) - 1
    bm = bmesh.new()
    V = {}

    sec = spec.get("section_fn", section)

    def pos(j, i, k, interior=False):
        st = sts[j]
        rows = sec(st)
        a = -1 + 2 * i / nx
        y = st[0] - L / 2
        if i in (0, nx) and not interior:
            z, w = rows[k]
            x = a * w
        elif k == NZ:
            x = a * st[6]
            z = st[3] + st[4] * (1 - a * a)
        elif k == 0:
            x = a * rows[0][1]
            z = rows[0][0]
        else:
            z, w = rows[k]
            x = a * w
        if j == 0:
            y -= spec["nose_bulge"] * (1 - a * a) * cap_rows[k]
            # a cab-over's / bus's windscreen leans back above the belt
            y += spec.get("nose_slant", 0.0) * max(0.0, z - st[2])
        elif j == N:
            y += spec["tail_bulge"] * (1 - a * a) * cap_rows[k]
            # a hatch's tailgate leans forward above the belt
            y -= spec.get("tail_slant", 0.0) * max(0.0, z - st[2])
        return Vector((x, y, z))

    ring = ring_order(nx)
    for j in range(N + 1):
        for (i, k) in ring:
            V[(j, i, k)] = bm.verts.new(pos(j, i, k))
        if j in (0, N):
            for i in range(1, nx):
                for k in range(1, NZ):
                    V[(j, i, k)] = bm.verts.new(pos(j, i, k, interior=True))
    tags = {}
    nr = len(ring)
    for j in range(N):
        for s in range(nr):
            p, q = ring[s], ring[(s + 1) % nr]
            f = bm.faces.new([V[(j, *p)], V[(j, *q)], V[(j + 1, *q)], V[(j + 1, *p)]])
            if p[0] == q[0] and p[0] in (0, nx):
                tags[f] = ("side", j, min(p[1], q[1]), 1 if p[0] == nx else -1)
            elif p[1] == q[1] == NZ:
                tags[f] = ("top", j, min(p[0], q[0]))
            else:
                tags[f] = ("bot", j, min(p[0], q[0]))
    for j, kind in ((0, "front"), (N, "rear")):
        for i in range(nx):
            for k in range(NZ):
                f = bm.faces.new([V[(j, i, k)], V[(j, i + 1, k)], V[(j, i + 1, k + 1)], V[(j, i, k + 1)]])
                tags[f] = (kind, i, k)
    bmesh.ops.recalc_face_normals(bm, faces=list(bm.faces))
    return bm, tags, V


def set_creases(me, pairs_value):
    """pairs_value: {(vi, vj): crease} by vertex index."""
    att = me.attributes.get("crease_edge") or me.attributes.new("crease_edge", "FLOAT", "EDGE")
    vals = [0.0] * len(me.edges)
    for e in me.edges:
        key = tuple(sorted(e.vertices))
        if key in pairs_value:
            vals[e.index] = pairs_value[key]
    att.data.foreach_set("value", vals)


def apply_modifiers(ob):
    """Replaces the object's mesh by its evaluated mesh (all modifiers applied), keeping materials."""
    dg = bpy.context.evaluated_depsgraph_get()
    ev = ob.evaluated_get(dg)
    me = bpy.data.meshes.new_from_object(ev, preserve_all_data_layers=True, depsgraph=dg)
    old = ob.data
    ob.modifiers.clear()
    ob.data = me
    if old.users == 0:
        bpy.data.meshes.remove(old)
    return me


def subdivide(ob, levels):
    if levels <= 0:
        return
    m = ob.modifiers.new("sub", "SUBSURF")
    m.levels = levels
    m.render_levels = levels
    m.use_creases = True
    m.quality = 3
    m.boundary_smooth = "PRESERVE_CORNERS"
    apply_modifiers(ob)


def boolean_cut(ob, cutter, solver="EXACT"):
    m = ob.modifiers.new("cut", "BOOLEAN")
    m.operation = "DIFFERENCE"
    m.object = cutter
    m.solver = solver
    apply_modifiers(ob)


def cylinder_x(name, cx, cy, cz, r, x0, x1, segs=40):
    mb = MeshBuilder()
    mb.cyl((x0, cy, cz), (x1, cy, cz), r, segs, "M_Underbody")
    me = mb.to_mesh(name)
    ob = new_object(name, me)
    return ob


def faces_with(me, names):
    idx = {i for i, m in enumerate(me.materials) if m and m.name in names}
    return idx


def inset(ob, names, thickness, depth, rim, push=0.0):
    """Insets every face region of the given materials; the new rim faces take material `rim`; the region moves
    `push` along its normals (negative = into the body)."""
    me = ob.data
    idx = faces_with(me, names)
    if not idx:
        return
    if rim not in [m.name for m in me.materials if m]:
        me.materials.append(preview_material(rim))
    rim_i = [m.name for m in me.materials].index(rim)
    bm = bmesh.new()
    bm.from_mesh(me)
    bm.faces.ensure_lookup_table()
    region = [f for f in bm.faces if f.material_index in idx]
    res = bmesh.ops.inset_region(bm, faces=region, use_even_offset=True, thickness=thickness, depth=depth,
                                 use_boundary=True)
    for f in res["faces"]:
        f.material_index = rim_i
    if push:
        verts = {v for f in region for v in f.verts}
        nrm = {}
        for f in region:
            for v in f.verts:
                nrm[v] = nrm.get(v, Vector()) + f.normal
        for v in verts:
            v.co += nrm[v].normalized() * push
    bm.to_mesh(me)
    bm.free()
    me.update()


def body_uvs(ob, spec, groups=None):
    """
    Projection UVs of a body for its panel texture (spec.uv_* regions); faces of the `groups` materials get their own
    planar mapping instead: {material: (mode, scale or None[, cell])} - mode 'front' | 'rear' | 'side' | 'wrap'; None
    normalises the region to 0..1 per side (lamps, plates), a number tiles every `scale` metres. 'wrap' runs u from the
    region's inner end round the body's corner and back along the side (lamps that wrap into the wings). `cell`
    (u0, v0, u1, v1) squeezes the normalised 0..1 into one cell of a per-model atlas (make_textures.CELLS).
    """
    import spec as S
    me = ob.data
    L, W, H = spec["L"], spec["W"], spec["H"]
    uvl = me.uv_layers.get("UVMap") or me.uv_layers.new(name="UVMap")
    names = [m.name if m else "" for m in me.materials]
    groups = groups or {}
    # bounds of each grouped material, per side of the centre line
    gb = {}
    sw = {}  # wrap: (material, side) -> (min, max) of |x| + (y - frontmost y)
    for p in me.polygons:
        n = names[p.material_index]
        if n in groups:
            for vi in p.vertices:
                co = me.vertices[vi].co
                key = (n, co.x >= 0)
                lo, hi = gb.get(key, (Vector((9, 9, 9)), Vector((-9, -9, -9))))
                gb[key] = (Vector((min(lo.x, co.x), min(lo.y, co.y), min(lo.z, co.z))), Vector((max(hi.x, co.x), max(hi.y, co.y), max(hi.z, co.z))))
    for p in me.polygons:
        n = names[p.material_index]
        if n in groups and groups[n][0] == "wrap":
            for vi in p.vertices:
                co = me.vertices[vi].co
                key = (n, co.x >= 0)
                sv = abs(co.x) + (co.y - gb[key][0].y)
                a, b = sw.get(key, (9.0, -9.0))
                sw[key] = (min(a, sv), max(b, sv))
    for p in me.polygons:
        n = names[p.material_index]
        nrm = p.normal
        side = p.center.x >= 0
        for li in p.loop_indices:
            co = me.vertices[me.loops[li].vertex_index].co
            f = co.y + L / 2
            if n in groups:
                mode, scale = groups[n][0], groups[n][1]
                cell = groups[n][2] if len(groups[n]) > 2 else None
                lo, hi = gb[(n, side)]
                if scale:
                    if mode == "side":
                        u, v = co.y / scale, co.z / scale
                    else:
                        u, v = co.x / scale, co.z / scale
                else:
                    sx = max(hi.x - lo.x, 1e-4)
                    sy = max(hi.y - lo.y, 1e-4)
                    sz = max(hi.z - lo.z, 1e-4)
                    if mode == "side":
                        u = (co.y - lo.y) / sy
                    else:
                        # lamps: u runs from the centre line outwards on both sides (mirrored texture)
                        u = (abs(co.x) - abs(lo.x if side else hi.x)) / sx if side else (abs(co.x) - abs(hi.x)) / sx
                        u = min(max(u, 0), 1)
                        if mode == "wrap":
                            a, b = sw[(n, side)]
                            u = min(max((abs(co.x) + (co.y - lo.y) - a) / max(b - a, 1e-4), 0), 1)
                    v = (co.z - lo.z) / sz
                if cell:
                    u0, v0, u1, v1 = cell
                    # stay a few texels inside the cell so mip filtering never bleeds the neighbouring cell in
                    u = u0 + 0.004 + (u1 - u0 - 0.008) * min(max(u, 0), 1)
                    v = v0 + 0.008 + (v1 - v0 - 0.016) * min(max(v, 0), 1)
                uvl.data[li].uv = (u, v)
                continue
            ax, ay, az = abs(nrm.x), abs(nrm.y), abs(nrm.z)
            if az > 0.62 or (az > ax and az > ay):
                uvl.data[li].uv = S.uv_top(f, co.x, L, W)
            elif ay > ax:
                uvl.data[li].uv = S.uv_front(co.x, co.z, W, H) if nrm.y < 0 else S.uv_rear(co.x, co.z, W, H)
            else:
                uvl.data[li].uv = S.uv_side(f, co.z, L, H)


def tri_count(ob):
    me = ob.data
    return sum(len(p.vertices) - 2 for p in me.polygons)


def join_into(target, obs):
    """Joins meshes into target (data API: merge via bmesh, keeping materials by name)."""
    bm = bmesh.new()
    bm.from_mesh(target.data)
    names = [m.name for m in target.data.materials]
    for ob in obs:
        me = ob.data.copy()
        me.transform(target.matrix_world.inverted() @ ob.matrix_world)
        remap = []
        for m in me.materials:
            if m.name not in names:
                target.data.materials.append(m)
                names.append(m.name)
            remap.append(names.index(m.name))
        mi = [remap[p.material_index] if remap else 0 for p in me.polygons]
        me.polygons.foreach_set("material_index", mi)
        bm.from_mesh(me)
        bpy.data.meshes.remove(me)
        bpy.data.objects.remove(ob)
    bm.to_mesh(target.data)
    bm.free()
    target.data.update()


# ------------------------------------------------------------------------------------------------ wheels

def tyre_profile(r, w, rim_r, lod):
    """(rho, x) from the outer bead over the tread to the inner bead."""
    hw = w / 2
    if lod >= 1:
        half = [(rim_r + 0.012, hw * 0.86), ((rim_r + r) / 2, hw * 1.02), (r - 0.02, hw * 0.96), (r, hw * 0.6)]
    else:
        half = [(rim_r + 0.012, hw * 0.86), (rim_r + 0.03, hw * 0.97), ((rim_r + r) / 2, hw * 1.03), (r - 0.028, hw * 0.99),
                (r - 0.011, hw * 0.91), (r - 0.002, hw * 0.78), (r, hw * 0.55), (r, hw * 0.40), (r - 0.009, hw * 0.37),
                (r - 0.009, hw * 0.25), (r, hw * 0.22), (r, hw * 0.06)]
    full = half + [(rho, -x) for rho, x in reversed(half)]
    # drop the duplicate centre point if any
    out = []
    for p in full:
        if not out or (abs(out[-1][0] - p[0]) > 1e-6 or abs(out[-1][1] - p[1]) > 1e-6):
            out.append(p)
    return out


def spoke(mb, theta, rh, rr, x_hub, x_rim, w0, w1, depth, mat, n=3):
    """One alloy spoke from the hub (radius rh) to the rim (rr), concave from x_hub to x_rim, extruded `depth` in x."""
    dirv = Vector((0, math.cos(theta), math.sin(theta)))
    tang = Vector((0, -math.sin(theta), math.cos(theta)))
    rings = []
    for s in range(n + 1):
        t = s / n
        rho = rh + (rr - rh) * t
        x = x_hub + (x_rim - x_hub) * (t ** 0.8)
        hwid = (w0 + (w1 - w0) * t) / 2
        c = dirv * rho
        corners = [
            c + tang * hwid + Vector((x, 0, 0)),
            c - tang * hwid + Vector((x, 0, 0)),
            c - tang * hwid * 1.15 + Vector((x - depth, 0, 0)),
            c + tang * hwid * 1.15 + Vector((x - depth, 0, 0)),
        ]
        rings.append([mb.vert(p) for p in corners])
    for s in range(n):
        a, b = rings[s], rings[s + 1]
        for k in range(4):
            mb.face([a[k], a[(k + 1) % 4], b[(k + 1) % 4], b[k]], mat)


def make_wheel(r, w, rim_r, lod, style="alloy5", spokes=5, dual=False):
    """A wheel facing +X (its outer face) about the origin, built in a MeshBuilder."""
    mb = MeshBuilder()
    hw = w / 2
    segs = {0: 36, 1: 18, 2: 10}[lod]
    if lod == 2:
        mb.cyl((-hw, 0, 0), (hw, 0, 0), r, segs, "M_Rubber", caps=False)
        mb.disc((0, 0, 0), rim_r, hw * 0.95, segs, "M_Rim" if style != "steel" else "M_Steel", facing=1)
        mb.disc((0, 0, 0), r, -hw, segs, "M_Rubber", facing=-1)
        if dual:
            mb.cyl((-hw * 3.1, 0, 0), (-hw * 1.1, 0, 0), r, segs, "M_Rubber", caps=False)
        return mb
    tyres = [0.0] + ([-(w + 0.025)] if dual else [])
    for off in tyres:
        prof = [(rho, x + off) for rho, x in tyre_profile(r, w, rim_r, lod)]
        mb.lathe(prof, segs, "M_Rubber")
    rimmat = "M_Steel" if style == "steel" else "M_Rim"
    x_lip = hw * 0.80
    x_face = hw * (0.60 if style != "steel" else 0.70)
    inner_x = tyres[-1] - hw * 0.80
    # barrel and lip
    prof = [(rim_r + 0.013, x_lip), (rim_r + 0.013, x_lip - 0.01), (rim_r - 0.004, x_lip - 0.016),
            (rim_r - 0.016, x_lip - 0.03), (rim_r - 0.016, inner_x), (rim_r + 0.008, inner_x - 0.006)]
    if lod >= 1:
        prof = [(rim_r + 0.012, x_lip), (rim_r - 0.014, x_lip - 0.03), (rim_r - 0.014, inner_x)]
    mb.lathe(prof, segs, rimmat)
    # dark back plate so nothing shows through the spokes
    mb.disc((0, 0, 0), rim_r - 0.012, inner_x + 0.02, segs, "M_Underbody", facing=1)
    rh = rim_r * 0.30
    if style == "steel":
        # pressed steel dish: a cone from the lip to the hub with ventilation holes drawn by the texture-less dark ring
        prof = [(rim_r - 0.016, x_lip - 0.03), (rim_r * 0.72, x_face - 0.01), (rim_r * 0.55, x_face - 0.02),
                (rh * 1.25, x_face + 0.005), (rh, x_face + 0.02), (0.035, x_face + 0.03)]
        if lod >= 1:
            prof = [prof[0], prof[1], prof[4], prof[5]]
        mb.lathe(prof, segs, "M_Steel")
        mb.disc((0, 0, 0), 0.035, x_face + 0.03, 12, "M_Steel", facing=1)
        if lod == 0:
            nuts = 10 if rim_r > 0.25 else 6
            for s in range(nuts):
                a = 2 * math.pi * s / nuts
                c = Vector((x_face + 0.02, math.cos(a) * rh * 0.82, math.sin(a) * rh * 0.82))
                mb.cyl(c, c + Vector((0.022, 0, 0)), 0.011, 6, "M_Steel")
            for s in range(8):  # vent holes: dark discs sunk into the dish
                a = 2 * math.pi * (s + 0.5) / 8
                c = Vector((x_face - 0.005, math.cos(a) * rim_r * 0.62, math.sin(a) * rim_r * 0.62))
                mb.cyl(c - Vector((0.004, 0, 0)), c + Vector((0.006, 0, 0)), rim_r * 0.09, 10, "M_Underbody")
        return mb
    # alloy: hub, spokes, lug nuts, centre cap, brake disc
    depth = 0.032
    x_hub = x_face - 0.035
    n = spokes
    if lod == 0:
        for s in range(n):
            base = 2 * math.pi * s / n
            if style == "alloy5":
                for d in (-0.13, 0.13):  # a double spoke
                    spoke(mb, base + d, rh * 0.95, rim_r - 0.012, x_hub, x_face, 0.040, 0.026, depth, rimmat)
            else:
                spoke(mb, base, rh * 0.95, rim_r - 0.012, x_hub, x_face, 0.05, 0.034, depth, rimmat)
        hub = [(rh, x_hub - depth), (rh, x_hub), (rh * 0.9, x_hub + 0.006), (0.05, x_hub + 0.008)]
        mb.lathe(hub, 20, rimmat)
        mb.disc((0, 0, 0), 0.05, x_hub + 0.008, 20, rimmat, facing=1)
        mb.lathe([(0.032, x_hub + 0.008), (0.032, x_hub + 0.014), (0.026, x_hub + 0.018)], 16, "M_Underbody")
        mb.disc((0, 0, 0), 0.026, x_hub + 0.018, 16, "M_Underbody", facing=1)
        for s in range(5):
            a = 2 * math.pi * (s + 0.5) / 5
            c = Vector((x_hub + 0.006, math.cos(a) * rh * 0.62, math.sin(a) * rh * 0.62))
            mb.cyl(c, c + Vector((0.012, 0, 0)), 0.0085, 6, rimmat)  # lug nuts in rim metal: one material fewer per wheel
        # brake disc (cross-drilled look comes from the metal; it spins with the wheel)
        xb = inner_x + 0.055
        mb.disc((0, 0, 0), rim_r * 0.80, xb, 28, "M_Brake", facing=1, r_in=rim_r * 0.38)
        mb.disc((0, 0, 0), rim_r * 0.80, xb - 0.022, 28, "M_Brake", facing=-1, r_in=rim_r * 0.38)
        mb.lathe([(rim_r * 0.80, xb), (rim_r * 0.80, xb - 0.022)], 28, "M_Brake")
    else:
        for s in range(n):
            spoke(mb, 2 * math.pi * s / n, rh, rim_r - 0.012, x_hub, x_face, 0.06, 0.045, depth, rimmat, n=1)
        mb.lathe([(rh, x_hub - depth), (rh, x_hub), (0.03, x_hub + 0.006)], 10, rimmat)
    return mb


def drop_arch_faces(ob, sp, margin=0.06):
    """Removes faces of an inner shell that lie in a wheel arch (seen through the arch they would cover the wheel)."""
    me = ob.data
    bm = bmesh.new()
    bm.from_mesh(me)
    L = sp["L"]
    r = sp["arch_r"] + margin
    kill = []
    for f in bm.faces:
        c = f.calc_center_median()
        for ax in sp["axles"]:
            if (c.y - (ax - L / 2)) ** 2 + (c.z - sp["tyre_r"]) ** 2 < r * r:
                kill.append(f)
                break
    bmesh.ops.delete(bm, geom=kill, context="FACES")
    bm.to_mesh(me)
    bm.free()
    me.update()


# ------------------------------------------------------------------------------------------------ draw-call budget

# LOD material merges: the town draws ~140 cars and every material slot is a draw call per renderer. LOD0 keeps the
# close-up look; LOD1 (15-45 m) is one renderer with the wheels merged in; LOD2 (beyond the shadow distance) fewer still.
LOD_MERGE = {
    0: {"M_Underbody": "M_Trim", "M_Caliper": "M_Trim", "M_Chrome": "M_Rim"},
    1: {"M_Underbody": "M_Trim", "M_Rubber": "M_Trim", "M_TrimGloss": "M_Trim", "M_Caliper": "M_Trim", "M_Brake": "M_Trim",
        "M_Interior": "M_Trim", "M_DoorRecess": "M_Trim", "M_Chrome": "M_Rim", "M_Steel": "M_Rim", "M_GlassTint": "M_Glass"},
}
LOD_MERGE[2] = dict(LOD_MERGE[1], **{"M_Grille": "M_Trim", "M_Rim": "M_Trim", "M_BusRoof": "M_BusBody"})
# the LOD0 wheels keep rubber / rim / brake disc / dark back plate (4 slots)
WHEEL_MERGE = {"M_Chrome": "M_Rim", "M_TrimGloss": "M_Underbody", "M_Caliper": "M_Brake"}


def merge_slots(ob, table):
    """Renames material slots by `table` and folds duplicate slots together (one submesh per material in Unity)."""
    me = ob.data
    old = [m.name if m else "M_Trim" for m in me.materials]
    if not old:
        return
    new_names = [table.get(n, n) for n in old]
    uniq = []
    for n in new_names:
        if n not in uniq:
            uniq.append(n)
    idx = [0] * len(me.polygons)
    me.polygons.foreach_get("material_index", idx)
    remap = [uniq.index(n) for n in new_names]
    me.materials.clear()
    for n in uniq:
        me.materials.append(preview_material(n))
    me.polygons.foreach_set("material_index", [remap[i] if i < len(remap) else 0 for i in idx])
    me.update()


def merge_wheels_into_lods(root, lods=(1, 2), body_merge=True):
    """Joins each wheel's LOD1/LOD2 mesh into Body_LOD1/2 (nobody sees a wheel turn 15 m away; one renderer per car)
    and folds their materials per LOD_MERGE; the LOD0 wheels stay separate under their pivots (they spin and steer)."""
    bpy.context.view_layer.update()
    for lod in lods:
        body = next((o for o in root.children_recursive if o.name == f"Body_LOD{lod}"), None)
        if not body:
            continue
        parts = [o for o in root.children_recursive if o.type == "MESH" and o.name.startswith("Wheel_") and o.name.endswith(f"_LOD{lod}")]
        if parts:
            join_into(body, parts)
        merge_slots(body, LOD_MERGE[lod])
    for o in root.children_recursive:
        if o.type != "MESH":
            continue
        if o.name.startswith("Wheel_") and o.name.endswith("_LOD0"):
            merge_slots(o, WHEEL_MERGE)
        elif o.name == "Body_LOD0" and body_merge:
            merge_slots(o, LOD_MERGE[0])
        elif o.name == "Interior_LOD0":
            merge_slots(o, {"M_TrimGloss": "M_Interior"})  # the steering wheel: one interior draw, not two

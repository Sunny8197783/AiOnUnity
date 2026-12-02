"""
The 1-ton cab-over truck, the city bus, the bicycles and the delivery scooter (imported by build_vehicles.py, which
calls register_all). Same conventions: metres, front at -Y, +X is the vehicle's left, ground at z = 0.
"""
import math

import bmesh
import bpy
from mathutils import Matrix, Vector

import spec as S
import vlib as V
from vlib import MeshBuilder

G = {}  # build_vehicles globals (reset, body helpers, wheels ...)


def T(x, y, z):
    return Matrix.Translation((x, y, z))


def Rx(a):
    return Matrix.Rotation(a, 4, "X")


def Ry(a):
    return Matrix.Rotation(a, 4, "Y")


def Rz(a):
    return Matrix.Rotation(a, 4, "Z")


def mesh_object(name, mb, parent=None, angle=40):
    ob = V.new_object(name, mb.to_mesh(name, smooth_angle=angle))
    if parent:
        ob.parent = parent
    return ob


# ------------------------------------------------------------------------------------------------ truck

def truck_material(sp, tag, N):
    nx = sp["nx"]
    kind = tag[0]
    ws = sp["windscreen"]
    if kind == "side":
        _, j, k, sgn = tag
        if k == 4 and ws < j < N - 1:
            return "M_GlassTint"
        if k == 4 and j == ws:
            return "M_TrimGloss"  # the A-pillar beside the raked windscreen
        if k == 0:
            return "M_Trim"
        return "M_Paint"
    if kind == "top":
        _, j, i = tag
        return "M_Glass" if j == ws else "M_Paint"
    if kind == "bot":
        return "M_Underbody"
    _, i, k = tag
    outer = i in (0, nx - 1)
    if kind == "front":
        # a tall black bumper (k 0-1) with the step in it, the lamps in the corners above it, a slim grille between
        if k <= 1:
            return "M_Trim"
        if k == 2:
            return "M_HeadLamp" if outer else "M_Grille"
        return "M_Paint"
    # the cab's back: painted (its small rear window is a separate frame, truck_extras)
    return "M_Paint"


def truck_cage(sp):
    bm, tags, Vt = V.lattice_body(sp)
    N = len(sp["stations"]) - 1
    mats = G["CAR_MATS"]
    for f, t in tags.items():
        f.material_index = mats.index(truck_material(sp, t, N))
    cr = bm.edges.layers.float.get("crease_edge") or bm.edges.layers.float.new("crease_edge")
    cls = G["CLASS"]
    for e in bm.edges:
        lf = e.link_faces
        if len(lf) == 2:
            a, b = cls[mats[lf[0].material_index]], cls[mats[lf[1].material_index]]
            if a != b:
                e[cr] = 0.9 if "glass" in (a, b) else 0.7
            else:
                ta, tb = tags.get(lf[0]), tags.get(lf[1])
                if ta and tb and ta[0] != tb[0]:
                    e[cr] = 0.45  # a cab is a box: crisper corners than a car
    me = bpy.data.meshes.new("cage")
    V.set_slots(me, mats)
    bm.to_mesh(me)
    bm.free()
    return V.new_object("cage", me)


def truck_body_lod(sp, cage, lod):
    ob = bpy.data.objects.new(f"Body_LOD{lod}", cage.data.copy())
    bpy.context.scene.collection.objects.link(ob)
    V.subdivide(ob, {0: 2, 1: 1, 2: 0}[lod])
    L = sp["L"]
    hw = max(st[5] for st in sp["stations"])
    y = sp["axles"][0] - L / 2
    for s in (1, -1):
        cut = V.cylinder_x("cut", 0, y, sp["tyre_r"], sp["arch_r"], s * (hw - 0.42), s * (hw + 0.3), segs={0: 40, 1: 24, 2: 12}[lod])
        V.boolean_cut(ob, cut)
        bpy.data.objects.remove(cut)
    if lod == 0:
        V.inset(ob, {"M_Glass", "M_GlassTint", "M_TrimGloss"}, 0.022, 0.0, "M_TrimGloss", push=-0.008)
        V.inset(ob, {"M_HeadLamp"}, 0.008, 0.0, "M_Trim", push=-0.006)
        V.inset(ob, {"M_Grille"}, 0.012, 0.0, "M_TrimGloss", push=-0.02)
    c = S.cell("Truck")
    V.body_uvs(ob, sp, groups={"M_HeadLamp": ("front", None, c), "M_Grille": ("front", None, c)})
    V.smooth(ob.data, 50 if lod == 0 else 60)
    return ob


def truck_bed(sp, lod):
    """Deck, drop sides, headboard, chassis rails, rear mudguards, bumper, tail lamps, rear plate and fuel tank."""
    mb = MeshBuilder()
    L = sp["L"]
    f0, f1 = sp["deck_f"], L - 0.04
    y0, y1 = f0 - L / 2, f1 - L / 2
    hw = 0.87
    dz = sp["deck_z"]
    gh = sp["gate_h"]
    ym = (y0 + y1) / 2
    ln = y1 - y0
    # chassis rails and cross members
    for s in (1, -1):
        mb.box((s * 0.43, (0.3 - L / 2 + y1) / 2, 0.55), (0.07, y1 - (0.3 - L / 2), 0.16), "M_Underbody")
    for k in range(5):
        mb.box((0, y0 + 0.2 + k * (ln - 0.4) / 4, 0.63), (0.92, 0.06, 0.05), "M_Underbody")
    # deck (steel floor on wooden-look bearers -> one slab here) and the drop sides
    mb.box((0, ym, dz - 0.04), (2 * hw, ln, 0.08), "M_Aluminium")
    mb.box((0, ym, dz - 0.10), (2 * hw - 0.02, ln - 0.02, 0.04), "M_Underbody")
    gate = "M_Aluminium"
    for s in (1, -1):
        mb.box((s * (hw - 0.015), ym + 0.02, dz + gh / 2), (0.03, ln - 0.04, gh), gate)  # behind the headboard (no shared face)
        if lod == 0:
            for r in range(1, 4):  # pressed ribs of the aluminium gate
                mb.box((s * (hw + 0.002), ym, dz + gh * r / 4), (0.012, ln - 0.06, 0.018), gate)
            for p in range(4):  # gate hinges / posts
                mb.box((s * (hw + 0.004), y0 + 0.05 + p * (ln - 0.1) / 3, dz + gh / 2), (0.02, 0.05, gh + 0.02), "M_Steel")
    mb.box((0, y1 - 0.015, dz + gh / 2), (2 * hw - 0.064, 0.03, gh), gate)  # between the side gates (no coplanar ends)
    if lod == 0:
        for r in range(1, 4):
            mb.box((0, y1 + 0.002, dz + gh * r / 4), (2 * hw - 0.06, 0.012, 0.018), gate)
    # headboard: a low panel like the gates, then the cab guard - a tube frame the cab's rear window shows through
    mb.box((0, y0 + 0.02, dz + gh / 2), (2 * hw - 0.004, 0.04, gh), gate)
    gtop = dz + 0.86
    for s in (1, -1):  # the posts stand a little proud of the top rail (no coplanar faces where they meet)
        mb.box((s * (hw - 0.03), y0 + 0.02, (dz + gh + gtop - 0.004) / 2), (0.05, 0.056, gtop - 0.004 - dz - gh), "M_Steel")
    mb.box((0, y0 + 0.02, gtop - 0.025), (2 * hw - 0.004, 0.05, 0.05), "M_Steel")
    if lod == 0:
        for k in range(1, 8):
            x = -hw + 0.03 + k * (2 * hw - 0.06) / 8
            mb.cyl((x, y0 + 0.02, dz + gh), (x, y0 + 0.02, gtop - 0.05), 0.012, 8, "M_Steel", caps=False)
    # rear mudguards over the duals
    ry = sp["axles"][1] - L / 2
    rr = sp["rear_tyre_r"] + 0.05
    for s in (1, -1):
        sub = MeshBuilder()
        sub.lathe([(rr, -0.18), (rr, 0.18)], 16 if lod == 0 else 8, "M_Underbody", a0=0.15, a1=math.pi - 0.15, closed_loop=False)
        sub2 = MeshBuilder()
        sub2.lathe([(rr + 0.004, 0.18), (rr + 0.004, -0.18)], 16 if lod == 0 else 8, "M_Underbody", a0=0.15, a1=math.pi - 0.15, closed_loop=False)
        sub.extend(sub2)
        mb.extend(sub, T(s * (sp["track"] - 0.08), ry, sp["rear_tyre_r"]))
    # rear bumper bar, tail lamps, plate
    mb.box((0, y1 + 0.03, 0.50), (1.6, 0.06, 0.10), "M_Underbody")
    for s in (1, -1):
        sub = MeshBuilder()
        sub.box((0, 0, 0), (0.22, 0.05, 0.09), "M_Trim")
        q = [sub.vert(p) for p in ((-0.1, 0.026, -0.04), (0.1, 0.026, -0.04), (0.1, 0.026, 0.04), (-0.1, 0.026, 0.04))]
        sub.face(q[::-1], "M_TailLamp", uv=[(0, 1), (1, 1), (1, 0), (0, 0)][::-1])
        mb.extend(sub, T(s * 0.70, y1 + 0.05, 0.62))
    sub = MeshBuilder()
    pw, ph = 0.52, 0.11
    sub.box((0, 0, 0), (pw + 0.02, 0.01, ph + 0.02), "M_Trim")
    q = [sub.vert((sx * pw / 2, 0.0075, sz * ph / 2)) for sx, sz in ((-1, -1), (1, -1), (1, 1), (-1, 1))]
    u0, v0, u1, v1 = 0.0, 0.0 + 10 / 512, 0.5, 0.0 + 118 / 512  # cell 6 (row 3, col 0)
    sub.face(q[::-1], "M_Plate", uv=[(u1, v0), (u0, v0), (u0, v1), (u1, v1)][::-1])
    mb.extend(sub, T(0, y1 + 0.065, 0.62))
    if lod == 0:
        mb.cyl((0.55, y0 + 0.9, 0.48), (0.55, y0 + 1.5, 0.48), 0.14, 14, "M_Steel")  # fuel tank (left)
        mb.box((-0.55, y0 + 1.0, 0.48), (0.30, 0.45, 0.24), "M_Underbody")  # battery box (right)
    return mb


def truck_extras(sp, body, lod):
    mb = MeshBuilder()
    L = sp["L"]
    bvh = G["bvh_of"](body)
    hit = G["hit"]
    # the arch boolean's cutter surfaces close the wheel wells (no separate liner: it z-fought with them)
    # front plate on the bumper
    loc, n = hit(bvh, (0, -L, 0.45), (0, 1, 0))
    if loc:
        sub = MeshBuilder()
        pw, ph = 0.52, 0.11
        sub.box((0, 0, 0), (pw + 0.02, 0.01, ph + 0.02), "M_Trim")
        q = [sub.vert((sx * pw / 2, -0.0075, sz * ph / 2)) for sx, sz in ((-1, -1), (1, -1), (1, 1), (-1, 1))]
        sub.face(q, "M_Plate", uv=[(0, 10 / 512), (0.5, 10 / 512), (0.5, 118 / 512), (0, 118 / 512)])
        mb.extend(sub, T(0, loc.y - 0.004, 0.45))
    if lod == 2:
        return mb
    # the cab's rear window: a rubber-framed pane in the painted back wall
    loc, n = hit(bvh, (0, L, 1.56), (0, -1, 0))
    if loc:
        mb.box((0, loc.y + 0.004, 1.56), (1.06, 0.012, 0.40), "M_Trim")
        mb.box((0, loc.y + 0.011, 1.56), (1.00, 0.004, 0.34), "M_GlassTint")
    # big truck mirrors on tube arms from the A-pillars
    for s in (1, -1):
        loc, n = hit(bvh, (s * 2, 0.46 - L / 2, 1.42), (-s, 0, 0))
        if not loc:
            continue
        arm = [loc + Vector((0, 0, 0)), loc + Vector((s * 0.12, -0.02, 0.02)), loc + Vector((s * 0.20, -0.02, 0.05))]
        mb.tube(arm, 0.012, 6, "M_Trim")
        mb.rounded_box((loc.x + s * 0.23, loc.y - 0.02, loc.z + 0.05), (0.06, 0.13, 0.24), 0.02, "M_Trim", segs=1)
        mb.box((loc.x + s * 0.23, loc.y + 0.046, loc.z + 0.05), (0.05, 0.004, 0.20), "M_TrimGloss")
    if lod == 1:
        return mb
    # wipers, door handles, step lamps
    for xw in (0.35, -0.25):  # resting at the foot of the raked windscreen
        loc, n = hit(bvh, (xw - 0.25, 0.16 - L / 2, 3), (0, 0, -1))
        if loc:
            mb.box((xw - 0.25, loc.y, loc.z + 0.012), (0.55, 0.018, 0.012), "M_TrimGloss")
    for s in (1, -1):
        loc, n = hit(bvh, (s * 2, 1.30 - L / 2, 0.93), (-s, 0, 0))
        if loc:
            mb.rounded_box((loc.x + s * 0.008, loc.y, loc.z), (0.022, 0.15, 0.028), 0.009, "M_Trim", segs=1)
    return mb


def build_truck():
    sp = S.TRUCK
    G["reset"]()
    G["textured_materials"]("Truck")
    root = V.new_empty("Truck")
    cage = truck_cage(sp)
    for lod in (0, 1, 2):
        b = truck_body_lod(sp, cage, lod)
        ex = truck_extras(sp, b, lod)
        bed = truck_bed(sp, lod)
        ex.extend(bed)
        eo = V.new_object("extras", ex.to_mesh("extras", smooth_angle=40))
        V.join_into(b, [eo])
        b.parent = root
    # a simple cab interior: dash, bench seat, steering wheel (LOD0)
    mb = MeshBuilder()
    L = sp["L"]
    mb.box((0, 1.60 - L / 2, 1.0), (1.62, 0.04, 1.3), "M_Interior")  # cab back wall
    mb.rounded_box((0, 0.42 - L / 2, 1.16), (1.6, 0.30, 0.16), 0.05, "M_Interior", segs=2)  # dash under the windscreen
    mb.rounded_box((0, 1.20 - L / 2, 0.98), (1.5, 0.45, 0.14), 0.05, "M_Interior", segs=2)
    mb.rounded_box((0, 1.45 - L / 2, 1.30), (1.5, 0.12, 0.55), 0.05, "M_Interior", segs=2)
    mb.box((0, 0.9 - L / 2, 0.80), (1.64, 1.4, 0.02), "M_Interior")
    sub = MeshBuilder()
    sub.torus((0, 0, 0), 0.19, 0.016, 24, 6, "M_TrimGloss")
    sub.box((0, 0, 0), (0.03, 0.34, 0.05), "M_TrimGloss")
    mb.extend(sub, T(0.40, 0.62 - L / 2, 1.30) @ Rz(math.radians(-90)) @ Ry(math.radians(-40)))
    mesh_object("Interior_LOD0", mb, parent=root)
    bpy.data.objects.remove(cage)
    G["wheels"](sp, root)
    V.merge_wheels_into_lods(root)
    return root


# ------------------------------------------------------------------------------------------------ bus

BUS_HW = 1.245


def bus_section(st):
    f, zb, belt, top, crown, hw, hwt, cab = st
    if cab < 0.5:  # the front/rear caps' outer stations: same rows, narrower
        pass
    return [(zb, hw - 0.03), (zb + 0.12, hw - 0.004), (zb + (belt - zb) * 0.55, hw), (belt, hw),
            (belt + 0.04, hw - 0.012), (2.62, hw - 0.035), (top, hwt)]


def bus_spec():
    b = S.BUS
    hw = BUS_HW
    pillars = [1.32, 3.00, 4.40, 6.30, 7.62, 9.40]
    fs = {0.0, 0.07, 0.22, 0.32, 1.88, 2.45, 3.02, 5.05, 7.74, 8.30, 8.86, 10.70, 10.88, 11.0}
    for p in pillars:
        fs.add(p)
        fs.add(round(p + 0.10, 3))
    fs = sorted(fs)
    sts = []
    for f in fs:
        zb = 0.30 if 0.2 < f < 10.8 else 0.36
        if f == 0.0:
            hwf, hwt = hw - 0.09, hw - 0.16
        elif f < 0.1:
            hwf, hwt = hw - 0.02, hw - 0.10
        elif f >= 10.99:
            hwf, hwt = hw - 0.07, hw - 0.15
        elif f > 10.8:
            hwf, hwt = hw - 0.015, hw - 0.09
        else:
            hwf, hwt = hw, hw - 0.08
        top = 2.94 if 0.1 < f < 10.9 else 2.90
        sts.append((f, zb, 1.08, top, 0.07, hwf, hwt, 1))
    sp = dict(name="Bus", L=b["L"], W=b["W"], H=b["H"], nx=4, stations=sts, nose_bulge=0.05, tail_bulge=0.03,
              nose_slant=0.07, section_fn=bus_section, axles=b["axles"], tyre_r=b["tyre_r"], tyre_w=b["tyre_w"],
              rim_r=b["rim_r"], track=b["track"], arch_r=b["arch_r"], rear_dual=True, wheel_style="steel",
              pillars=pillars, doors=b["doors"])
    return sp


def bus_material(sp, tag, N):
    sts = sp["stations"]
    kind = tag[0]
    nx = sp["nx"]
    if kind == "side":
        _, j, k, sgn = tag
        f0, f1 = sts[j][0], sts[j + 1][0]
        door = sgn < 0 and any(a - 1e-6 <= f0 and f1 <= b + 1e-6 for a, b in sp["doors"])
        if door and k <= 4:
            return "M_DoorRecess"
        if k == 4:
            if any(abs(f0 - p) < 1e-6 for p in sp["pillars"]) or f1 <= 0.33 or f0 >= 10.70:
                return "M_TrimGloss"
            return "M_GlassTint" if f0 > 2.2 else "M_Glass"
        if k == 0:
            return "M_BusBody"
        if j == N - 1 and k in (1, 2):
            return "M_TailLamp"
        return "M_BusBody"
    if kind == "top":
        return "M_BusBody"
    if kind == "bot":
        return "M_Underbody"
    _, i, k = tag
    outer = i in (0, nx - 1)
    if kind == "front":
        if k == 4:
            return "M_Glass"
        if k == 5:
            return "M_TrimGloss"
        if k == 1:
            return "M_HeadLamp" if outer else "M_Grille"
        if k == 0:
            return "M_Trim"
        return "M_BusBody"
    if k == 4:
        return "M_GlassTint" if not outer else "M_BusBody"
    if k == 5:
        return "M_TrimGloss"
    if outer and k in (1, 2):
        return "M_TailLamp"
    if k == 0:
        return "M_Trim"
    return "M_BusBody"


BUS_MATS = ["M_BusBody", "M_Glass", "M_GlassTint", "M_Trim", "M_TrimGloss", "M_Grille", "M_HeadLamp", "M_TailLamp", "M_Underbody", "M_DoorRecess"]
BUS_CLASS = {"M_BusBody": "paint", "M_Glass": "glass", "M_GlassTint": "glass", "M_Trim": "trim", "M_TrimGloss": "trim",
             "M_Grille": "grille", "M_HeadLamp": "head", "M_TailLamp": "tail", "M_Underbody": "under", "M_DoorRecess": "door"}


def bus_cage(sp):
    bm, tags, Vt = V.lattice_body(sp)
    N = len(sp["stations"]) - 1
    for f, t in tags.items():
        f.material_index = BUS_MATS.index(bus_material(sp, t, N))
    cr = bm.edges.layers.float.get("crease_edge") or bm.edges.layers.float.new("crease_edge")
    for e in bm.edges:
        lf = e.link_faces
        if len(lf) == 2:
            a, b = BUS_CLASS[BUS_MATS[lf[0].material_index]], BUS_CLASS[BUS_MATS[lf[1].material_index]]
            ta, tb = tags.get(lf[0]), tags.get(lf[1])
            c = 0.0
            if a != b:
                c = 0.95
            elif ta and tb and ta[0] != tb[0]:
                c = 0.6  # crisp box corners
            e[cr] = c
    me = bpy.data.meshes.new("cage")
    V.set_slots(me, BUS_MATS)
    bm.to_mesh(me)
    bm.free()
    return V.new_object("cage", me)


def bus_body_lod(sp, cage, lod):
    ob = bpy.data.objects.new(f"Body_LOD{lod}", cage.data.copy())
    bpy.context.scene.collection.objects.link(ob)
    V.subdivide(ob, {0: 1, 1: 1, 2: 0}[lod])  # a bus is a box: one level with crisp creases is enough
    L = sp["L"]
    for ai, ax in enumerate(sp["axles"]):
        y = ax - L / 2
        depth = 0.42 if ai == 0 else 0.75
        for s in (1, -1):
            cut = V.cylinder_x("cut", 0, y, sp["tyre_r"], sp["arch_r"], s * (BUS_HW - depth), s * (BUS_HW + 0.3), segs={0: 48, 1: 28, 2: 14}[lod])
            V.boolean_cut(ob, cut)
            bpy.data.objects.remove(cut)
    if lod <= 1:
        V.inset(ob, {"M_Glass", "M_GlassTint"}, 0.03 if lod == 0 else 0.03, 0.0, "M_TrimGloss", push=-0.012)
    if lod == 0:
        V.inset(ob, {"M_HeadLamp", "M_TailLamp"}, 0.01, 0.0, "M_Trim", push=-0.008)
    V.inset(ob, {"M_DoorRecess"}, 0.04, 0.0, "M_Trim", push=-0.10)
    c = S.cell("Bus")
    V.body_uvs(ob, sp, groups={"M_HeadLamp": ("front", None, c), "M_TailLamp": ("side", None), "M_Grille": ("front", None, c)})
    V.smooth(ob.data, 45)
    return ob


def bus_door_leaf(w, h, lod):
    """One leaf of a plug-sliding door: aluminium frame, glass upper, dark kick panel, about its centre."""
    mb = MeshBuilder()
    t = 0.035
    mb.box((0, 0, -h / 2 + 0.25), (t, w, 0.50), "M_Trim")
    mb.box((0, 0, h / 2 - 0.025), (t, w, 0.05), "M_Trim")
    mb.box((0, -w / 2 + 0.02, 0), (t, 0.04, h), "M_Trim")
    mb.box((0, w / 2 - 0.02, 0), (t, 0.04, h), "M_Trim")
    mb.box((0, 0, 0.25), (0.012, w - 0.08, h - 0.55), "M_GlassTint")
    if lod == 0:
        mb.box((-0.03, 0, 0.1), (0.02, 0.02, 0.9), "M_Steel")  # grab rail on the inside
        mb.box((0.02, -w / 2 + 0.01, 0), (0.01, 0.02, h - 0.1), "M_Rubber")  # seal
    return mb


def bus_extras(sp, body, lod):
    mb = MeshBuilder()
    L = sp["L"]
    hw = BUS_HW
    bvh = G["bvh_of"](body)
    hit = G["hit"]
    # the arch booleans close the wheel wells themselves (a liner on top z-fought)
    # LED destination signs: front (above the windscreen), right side by the front door, rear
    def sign(center, w, h, facing):
        sub = MeshBuilder()
        q = [sub.vert(p) for p in ((-w / 2, 0, -h / 2), (w / 2, 0, -h / 2), (w / 2, 0, h / 2), (-w / 2, 0, h / 2))]
        uv = [(0, 0), (1, 0), (1, 1), (0, 1)]
        sub.face(q, "M_BusSign", uv=uv)
        if facing == "front":
            M = T(*center)
        elif facing == "rear":
            M = T(*center) @ Rz(math.pi)
        else:  # right side, seen from -X: u runs toward the front (-Y)
            M = T(*center) @ Rz(-math.pi / 2)
        mb.extend(sub, M)
    loc, n = hit(bvh, (0, -L, 2.78), (0, 1, 0))
    if loc:
        sign((0, loc.y - 0.006, 2.78), 1.9, 0.30, "front")
    loc, n = hit(bvh, (0, L, 2.78), (0, -1, 0))
    if loc:
        sign((0, loc.y + 0.006, 2.78), 1.3, 0.22, "rear")
    loc, n = hit(bvh, (-2, 2.0 - L / 2, 2.40), (1, 0, 0))
    if loc:
        sign((loc.x + 0.012, 2.0 - L / 2, 2.40), 1.2, 0.20, "side")
    # front plate (yellow commercial plate: atlas cell 7, row 3 col 1)
    for front in (True, False):
        z = 0.52 if front else 0.62
        loc, n = hit(bvh, (0, -L if front else L, z), (0, 1 if front else -1, 0))
        if loc:
            sub = MeshBuilder()
            pw, ph = 0.52, 0.11
            sub.box((0, 0, 0), (pw + 0.02, 0.01, ph + 0.02), "M_Trim")
            d = -1 if front else 1
            q = [sub.vert((sx * pw / 2, d * 0.0075, sz * ph / 2)) for sx, sz in ((-1, -1), (1, -1), (1, 1), (-1, 1))]
            u0, u1, v0, v1 = 0.5, 1.0, 10 / 512, 118 / 512
            if front:
                sub.face(q, "M_Plate", uv=[(u0, v0), (u1, v0), (u1, v1), (u0, v1)])
            else:
                sub.face(q[::-1], "M_Plate", uv=[(u1, v0), (u0, v0), (u0, v1), (u1, v1)][::-1])
            mb.extend(sub, T(0, loc.y + d * 0.004, z))
    # roof pods: air-conditioner at the front, gas-tank cover at the rear
    if lod <= 1:
        mb.rounded_box((0, 2.4 - L / 2, 3.06), (1.70, 2.2, 0.26), 0.10, "M_BusRoof", segs=2 if lod == 0 else 1)
        mb.rounded_box((0, 8.2 - L / 2, 3.08), (2.0, 2.8, 0.30), 0.12, "M_BusRoof", segs=2 if lod == 0 else 1)
    else:
        mb.box((0, 2.4 - L / 2, 3.06), (1.70, 2.2, 0.26), "M_BusRoof")
        mb.box((0, 8.2 - L / 2, 3.08), (2.0, 2.8, 0.30), "M_BusRoof")
    if lod == 2:
        return mb
    # "rabbit-ear" mirrors hanging forward from the front roof corners
    for s in (1, -1):
        base = Vector((s * (hw - 0.08), -L / 2 + 0.10, 2.80))
        arm = [base, base + Vector((s * 0.10, -0.25, 0.05)), base + Vector((s * 0.22, -0.48, -0.10)), base + Vector((s * 0.26, -0.55, -0.45))]
        mb.tube(arm, 0.016, 8, "M_Trim")
        c = arm[-1] + Vector((0, 0, -0.17))
        mb.rounded_box(tuple(c), (0.10, 0.08, 0.36), 0.03, "M_Trim", segs=1)
        mb.box(tuple(c + Vector((0, 0.042, 0))), (0.08, 0.004, 0.32), "M_TrimGloss")
    if lod == 1:
        return mb
    # wipers, front bumper lamps, reflectors, rear engine grille
    for xw in (0.55, -0.45):
        loc, n = hit(bvh, (xw, -L, 1.18), (0, 1, 0))
        if loc:
            mb.box((xw - 0.20, loc.y - 0.015, 1.18), (0.85, 0.015, 0.022), "M_TrimGloss")
    loc, n = hit(bvh, (0, L, 1.0), (0, -1, 0))
    if loc:
        for k in range(6):
            mb.box((0, loc.y + 0.01, 0.85 + k * 0.06), (1.2, 0.01, 0.025), "M_Underbody")
    return mb


def bus_interior(sp, cage):
    """Inner shell, floor, rows of seats, standee poles, driver's seat and dash (LOD0)."""
    L = sp["L"]
    hw = BUS_HW
    bm = bmesh.new()
    bm.from_mesh(cage.data)
    names = [m.name for m in cage.data.materials]
    drop = [f for f in bm.faces if names[f.material_index] in ("M_Glass", "M_GlassTint", "M_Underbody", "M_DoorRecess", "M_HeadLamp", "M_TailLamp", "M_Grille") or f.calc_center_median().z < 0.5]
    bmesh.ops.delete(bm, geom=drop, context="FACES")
    bmesh.ops.reverse_faces(bm, faces=list(bm.faces))
    bm.normal_update()
    for v in bm.verts:
        v.co += v.normal * 0.05
    for f in bm.faces:
        f.material_index = 0
    me = bpy.data.meshes.new("Interior_LOD0")
    V.set_slots(me, ["M_Interior"])
    bm.to_mesh(me)
    bm.free()
    ob = V.new_object("Interior_LOD0", me)
    V.subdivide(ob, 1)
    V.drop_arch_faces(ob, sp, margin=0.08)
    mb = MeshBuilder()
    floor = S.BUS["floor_z"] + 0.02
    # the floor runs the full width between the wheels and narrows past the wheel housings (a full-width slab came out
    # through the arches and showed as a bar across every tyre)
    y_lo, y_hi = -L / 2 + 0.15, L / 2 - 0.15
    inner = sp["track"] - sp["tyre_w"] / 2 - 0.10
    cuts = sorted((ax - L / 2 - sp["arch_r"] - 0.05, ax - L / 2 + sp["arch_r"] + 0.05) for ax in sp["axles"])
    y = y_lo
    for a, b in cuts:
        mb.box((0, (y + a) / 2, floor), (2 * hw - 0.12, a - y, 0.03), "M_Floor")
        mb.box((0, (a + b) / 2, floor), (2 * inner, b - a, 0.03), "M_Floor")
        y = b
    mb.box((0, (y + y_hi) / 2, floor), (2 * hw - 0.12, y_hi - y, 0.03), "M_Floor")
    # seats: pairs along both sides, leaving the doors and the wheelchair bay clear
    rows = [3.3, 4.1, 6.8, 7.6, 8.4, 9.2, 10.0]
    for f in rows:
        y = f - L / 2
        for s in (1, -1):
            if s < 0 and 5.0 < f < 6.5:
                continue
            for x in (s * 0.78, s * 0.33):
                mb.rounded_box((x, y, floor + 0.44), (0.42, 0.42, 0.10), 0.04, "M_Seat", segs=1)
                mb.extend(_seat_back(), T(x, y + 0.20, floor + 0.47))
    # driver
    mb.rounded_box((0.75, 1.55 - L / 2, floor + 0.48), (0.50, 0.50, 0.12), 0.04, "M_Seat", segs=1)
    mb.extend(_seat_back(), T(0.75, 1.80 - L / 2, floor + 0.52))
    mb.rounded_box((0.40, 0.55 - L / 2, 1.0), (1.4, 0.45, 0.25), 0.06, "M_Interior", segs=1)
    sub = MeshBuilder()
    sub.torus((0, 0, 0), 0.24, 0.018, 24, 6, "M_TrimGloss")
    mb.extend(sub, T(0.75, 1.00 - L / 2, 1.20) @ Rz(math.radians(-90)) @ Ry(math.radians(-55)))
    # standee poles (yellow) and ceiling rails
    for f in (1.45, 2.9, 4.95, 6.45, 7.3):
        for s in (1, -1):
            mb.cyl((s * 0.55, f - L / 2, floor), (s * 0.55, f - L / 2, 2.62), 0.017, 8, "M_Pole", caps=False)
    for s in (1, -1):
        mb.cyl((s * 0.55, 1.0 - L / 2, 2.62), (s * 0.55, 10.2 - L / 2, 2.62), 0.016, 8, "M_Steel", caps=False)
    me2 = mb.to_mesh("seats")
    ob2 = V.new_object("seats", me2)
    V.join_into(ob, [ob2])
    V.smooth(ob.data, 50)
    return ob


def _seat_back():
    sub = MeshBuilder()
    sub.rounded_box((0, 0, 0.30), (0.42, 0.08, 0.60), 0.04, "M_Seat", segs=1)
    return sub.copy_rot(-0.20) if hasattr(sub, "copy_rot") else _rot(sub, -0.20)


def _rot(mb, a):
    out = MeshBuilder()
    out.extend(mb, Rx(a))
    return out


def build_bus():
    sp = bus_spec()
    G["reset"]()
    G["textured_materials"]("Bus")
    root = V.new_empty("Bus")
    cage = bus_cage(sp)
    for lod in (0, 1, 2):
        b = bus_body_lod(sp, cage, lod)
        ex = bus_extras(sp, b, lod)
        eo = V.new_object("extras", ex.to_mesh("extras", smooth_angle=40))
        V.join_into(b, [eo])
        b.parent = root
    inn = bus_interior(sp, cage)
    inn.parent = root
    bpy.data.objects.remove(cage)
    G["wheels"](sp, root)
    V.merge_wheels_into_lods(root)
    # door leaves: front door (2 leaves) and middle door (2 leaves) on the right (-X); pivots at each leaf's centre
    L = sp["L"]
    for name, (f0, f1) in zip(("F", "M"), sp["doors"]):
        w = (f1 - f0) / 2
        h = 2.62 - S.BUS["floor_z"]
        for k in range(2):
            fc = f0 + w * (k + 0.5)
            piv = V.new_empty(f"Door_{name}{k}", parent=root, loc=(-(BUS_HW - 0.06), fc - L / 2, S.BUS["floor_z"] + h / 2))
            mesh_object(f"Door_{name}{k}_Leaf", bus_door_leaf(w - 0.01, h, 0), parent=piv)
    return root


# ------------------------------------------------------------------------------------------------ bicycle

def bike_wheel(mb, y, r, lod, mat_rim="M_Aluminium"):
    c = Vector((0, y, r))
    segs = 32 if lod == 0 else 16
    mb.torus(c, r - 0.018, 0.018, segs, 8 if lod == 0 else 4, "M_Rubber")
    mb.torus(c, r - 0.04, 0.008, segs, 6 if lod == 0 else 3, mat_rim)
    mb.cyl(c + Vector((-0.05, 0, 0)), c + Vector((0.05, 0, 0)), 0.018, 10 if lod == 0 else 6, "M_Steel")
    if lod == 0:
        n = 32
        for k in range(n):
            a = 2 * math.pi * k / n
            side = 1 if k % 2 == 0 else -1
            hub = c + Vector((side * 0.035, 0.022 * math.cos(a + 0.5 * side), 0.022 * math.sin(a + 0.5 * side)))
            rim = c + Vector((0, (r - 0.045) * math.cos(a), (r - 0.045) * math.sin(a)))
            mb.cyl(hub, rim, 0.0016, 3, "M_Steel", caps=False)
    else:
        for k in range(6):
            a = 2 * math.pi * k / 6
            mb.cyl(c, c + Vector((0, (r - 0.045) * math.cos(a), (r - 0.045) * math.sin(a))), 0.004, 3, "M_Steel", caps=False)


def build_bicycle(basket):
    G["reset"]()
    G["textured_materials"]("Bicycle")
    name = "BicycleBasket" if basket else "Bicycle"
    root = V.new_empty(name)
    b = S.BIKE
    r = b["wheel_r"]
    yf, yr = -b["wheelbase"] / 2, b["wheelbase"] / 2
    for lod in (0, 1):
        mb = MeshBuilder()
        tr = 0.016 if lod == 0 else 0.018
        seg = 10 if lod == 0 else 5
        P = lambda y, z, x=0.0: Vector((x, y, z))
        bb = P(0.08, 0.30)
        head_top, head_bot = P(-0.33, 0.88), P(-0.30, 0.72)
        seat_top = P(0.20, 0.82)
        rear_ax = P(yr, r)
        front_ax = P(yf, r)
        frame = "M_BikeFrame"
        mb.tube([head_bot, head_top], tr * 1.4, seg, frame)  # head tube
        mb.tube([head_bot, bb], tr * 1.3, seg, frame)  # down tube
        mb.tube([bb, seat_top], tr * 1.2, seg, frame)  # seat tube
        if basket:  # step-through: a low curved top tube
            pts = [head_top.lerp(head_bot, 0.4), P(-0.18, 0.62), P(-0.04, 0.44), bb.lerp(seat_top, 0.25)]
            mb.tube(pts, tr * 1.1, seg, frame)
        else:
            mb.tube([head_top.lerp(head_bot, 0.15), seat_top.lerp(bb, 0.08)], tr * 1.1, seg, frame)
        for s in (1, -1):
            mb.tube([bb + Vector((s * 0.03, 0, 0)), rear_ax + Vector((s * 0.06, 0, 0))], tr * 0.75, seg, frame)  # chainstays
            mb.tube([seat_top.lerp(bb, 0.08) + Vector((s * 0.02, 0, 0)), rear_ax + Vector((s * 0.06, 0, 0))], tr * 0.7, seg, frame)  # seatstays
            # fork legs with rake
            mb.tube([head_bot + Vector((s * 0.03, 0, 0)), P(-0.39, 0.52, s * 0.05), P(yf + 0.02, r + 0.03, s * 0.05), front_ax + Vector((s * 0.05, 0, 0))], tr * 0.8, seg, "M_Steel" if basket else frame)
        # stem and handlebar
        stem_top = P(-0.35, 1.02)
        mb.tube([head_top, stem_top], 0.013, seg, "M_Steel")
        if basket:
            bar = [P(-0.16, 1.05, 0.30), P(-0.30, 1.03, 0.22), P(-0.36, 1.02, 0.0), P(-0.30, 1.03, -0.22), P(-0.16, 1.05, -0.30)]
        else:
            bar = [P(-0.33, 1.02, 0.30), P(-0.35, 1.02, 0.0), P(-0.33, 1.02, -0.30)]
        mb.tube([stem_top + Vector((0, 0.0, 0)), bar[len(bar) // 2]], 0.012, seg, "M_Steel")
        mb.tube(bar, 0.011, seg, "M_Steel", caps=True)
        for e in (bar[0], bar[-1]):
            d = (e - bar[1] if e is bar[0] else e - bar[-2]).normalized()
            mb.tube([e - d * 0.02, e + d * 0.10], 0.017, seg, "M_Saddle")
        # saddle and seat post
        post_top = seat_top + (seat_top - bb).normalized() * 0.14
        mb.tube([seat_top, post_top], 0.012, seg, "M_Steel")
        mb.rounded_box(tuple(post_top + Vector((0, 0.02, 0.028))), (0.17 if basket else 0.14, 0.27, 0.06), 0.03, "M_Saddle", segs=2 if lod == 0 else 1)
        # wheels, fenders
        bike_wheel(mb, yf, r, lod)
        bike_wheel(mb, yr, r, lod)
        for y0 in (yf, yr):
            sub = MeshBuilder()
            sub.lathe([(r + 0.03, -0.028), (r + 0.036, 0.0), (r + 0.03, 0.028)], 20 if lod == 0 else 8, "M_Steel" if basket else "M_Trim",
                      a0=0.25 if y0 == yr else 0.55, a1=math.pi - (0.55 if y0 == yr else 0.25), closed_loop=False)
            mb.extend(sub, T(0, y0, r))
        # drivetrain on the right (-X): chainring, cranks, pedals, chain, guard
        cx = -0.06
        mb.disc(bb + Vector((cx, 0, 0)) - Vector((0, 0, 0)), 0.10, 0.0, 24 if lod == 0 else 10, "M_Steel", facing=-1)
        mb.disc(bb + Vector((cx, 0, 0)), 0.10, 0.004, 24 if lod == 0 else 10, "M_Steel", facing=1)
        for s, a in ((-1, 0.6), (1, 0.6 + math.pi)):
            end = bb + Vector((s * 0.09, 0.17 * math.sin(a), -0.17 * math.cos(a)))
            mb.tube([bb + Vector((s * 0.07, 0, 0)), end], 0.011, 6, "M_Steel")
            mb.box(tuple(end + Vector((s * 0.05, 0, 0))), (0.10, 0.07, 0.025), "M_Trim")
        if lod == 0:
            cog = rear_ax + Vector((cx, 0, 0))
            ring = bb + Vector((cx, 0, 0))
            pts = []
            for k in range(13):  # over the chainring top, back along the top run, round the cog, forward along the bottom
                a = math.pi / 2 + math.pi * k / 12
                pts.append(ring + Vector((0, -0.10 * math.cos(a) * -1, 0.10 * math.sin(a))))
            for k in range(13):
                a = -math.pi / 2 + math.pi * k / 12
                pts.append(cog + Vector((0, 0.035 * math.cos(a), 0.035 * math.sin(a))))
            mb.tube(pts, 0.004, 4, "M_Underbody", closed=True)
            if basket:
                gp = [ring + Vector((-0.02, -0.12, 0.05)), ring + Vector((-0.02, 0.05, 0.12)), cog + Vector((-0.02, -0.05, 0.06))]
                mb.tube(gp, 0.03, 8, "M_Trim")
            # kickstand on the left
            mb.tube([P(0.30, 0.30, 0.05), P(0.42, 0.01, 0.16)], 0.01, 6, "M_Steel")
            # rear reflector and front lamp
            mb.box((0, yr + 0.36, r + 0.11), (0.05, 0.012, 0.025), "M_Reflector")  # on the rear mudguard's end
        if basket:
            # wire basket over the front wheel, on the handlebar
            c = P(-0.60, 0.98)
            bw, bd, bh = 0.38, 0.28, 0.24
            corners = lambda z: [c + Vector((x, y, z)) for x, y in ((-bw / 2, -bd / 2), (bw / 2, -bd / 2), (bw / 2, bd / 2), (-bw / 2, bd / 2))]
            for z in (0.0, bh * 0.5, bh):
                mb.tube(corners(z), 0.005 if z < bh else 0.007, 4, "M_Basket", closed=True)
            n = 12 if lod == 0 else 4
            for k in range(n + 1):
                t = k / n
                for (a, bb2) in ((0, 1), (3, 2)):
                    p = corners(0)[a].lerp(corners(0)[bb2], t)
                    mb.tube([p, p + Vector((0, 0, bh))], 0.0035, 3, "M_Basket", caps=False)
            for k in range(1, 8 if lod == 0 else 3):
                t = k / (8 if lod == 0 else 3)
                for (a, bb2) in ((0, 3), (1, 2)):
                    p = corners(0)[a].lerp(corners(0)[bb2], t)
                    mb.tube([p, p + Vector((0, 0, bh))], 0.0035, 3, "M_Basket", caps=False)
            mb.box(tuple(c + Vector((0, 0, 0.003))), (bw, bd, 0.006), "M_Basket")
            mb.tube([c + Vector((0, bd / 2, bh * 0.6)), stem_top + Vector((0, -0.02, -0.02))], 0.008, 6, "M_Steel")
            mb.tube([c + Vector((0, 0, 0)), front_ax], 0.006, 4, "M_Steel")
            mb.cyl(c + Vector((0, -bd / 2 - 0.01, -0.05)), c + Vector((0, -bd / 2 - 0.05, -0.05)), 0.025, 10, "M_HeadLamp")
        mesh_object(f"Body_LOD{lod}", mb, parent=root, angle=50)
    V.merge_wheels_into_lods(root, lods=(1,))
    return root


# ------------------------------------------------------------------------------------------------ delivery scooter

def build_scooter():
    G["reset"]()
    G["textured_materials"]("Scooter")
    root = V.new_empty("Scooter")
    sc = S.SCOOTER
    r = sc["wheel_r"]
    yf, yr = -sc["wheelbase"] / 2, sc["wheelbase"] / 2
    for lod in (0, 1):
        mb = MeshBuilder()
        seg = 2 if lod == 0 else 1
        body = "M_ScooterBody"
        # leg shield + front apron (leaning back), floorboard, rear cowl and seat
        sub = MeshBuilder()
        sub.rounded_box((0, 0, 0), (0.42, 0.16, 0.78), 0.06, body, segs=seg)
        mb.extend(sub, T(0, -0.42, 0.70) @ Rx(math.radians(-18)))
        mb.rounded_box((0, -0.02, 0.32), (0.34, 0.62, 0.08), 0.03, "M_Trim", segs=seg)
        mb.rounded_box((0, 0.42, 0.56), (0.38, 0.78, 0.36), 0.12, body, segs=seg)
        mb.rounded_box((0, 0.36, 0.78), (0.30, 0.64, 0.10), 0.05, "M_Saddle", segs=seg)
        # front fork, fender, handlebar cover with the headlamp, short screen, mirrors, grips
        for s in (1, -1):
            mb.tube([Vector((s * 0.06, -0.50, 0.95)), Vector((s * 0.06, yf + 0.02, r))], 0.022, 8, "M_Steel")
        sub = MeshBuilder()
        sub.lathe([(r + 0.03, -0.06), (r + 0.045, 0.0), (r + 0.03, 0.06)], 16 if lod == 0 else 8, body, a0=0.6, a1=math.pi - 0.2, closed_loop=False)
        mb.extend(sub, T(0, yf, r))
        mb.rounded_box((0, -0.53, 1.04), (0.46, 0.22, 0.16), 0.06, body, segs=seg)
        mb.box((0, -0.646, 1.04), (0.20, 0.01, 0.07), "M_HeadLamp")
        sub = MeshBuilder()
        sub.box((0, 0, 0), (0.36, 0.008, 0.26), "M_Glass")
        mb.extend(sub, T(0, -0.60, 1.22) @ Rx(math.radians(-22)))
        for s in (1, -1):
            mb.tube([Vector((s * 0.22, -0.52, 1.05)), Vector((s * 0.34, -0.50, 1.06))], 0.016, 8, "M_Saddle")
            mb.tube([Vector((s * 0.15, -0.50, 1.10)), Vector((s * 0.22, -0.48, 1.36))], 0.006, 6, "M_Steel")
            mb.rounded_box((s * 0.23, -0.48, 1.40), (0.10, 0.03, 0.07), 0.015, "M_Trim", segs=1)
        # rear: engine/swing arm (left), muffler (right), rear fender, tail lamp, plate holder
        mb.rounded_box((0.10, 0.48, 0.30), (0.14, 0.55, 0.20), 0.05, "M_Underbody", segs=seg)
        mb.cyl((-0.14, 0.40, 0.30), (-0.14, 0.92, 0.36), 0.05, 12, "M_Steel")
        mb.rounded_box((0, 0.86, 0.66), (0.22, 0.16, 0.10), 0.04, "M_Trim", segs=seg)
        mb.box((0, 0.945, 0.68), (0.16, 0.01, 0.05), "M_TailLamp")
        sub = MeshBuilder()
        pw, ph = 0.21, 0.11  # a small two-wheeler plate (cell 0 squeezed is fine at this size)
        sub.box((0, 0, 0), (pw + 0.02, 0.008, ph + 0.02), "M_Trim")
        q = [sub.vert((sx * pw / 2, 0.006, sz * ph / 2)) for sx, sz in ((-1, -1), (1, -1), (1, 1), (-1, 1))]
        sub.face(q[::-1], "M_Plate", uv=[(0.5, 0.75 + 10 / 512), (0.0, 0.75 + 10 / 512), (0.0, 0.75 + 118 / 512), (0.5, 0.75 + 118 / 512)][::-1])
        mb.extend(sub, T(0, 0.98, 0.52) @ Rx(math.radians(-12)))
        # rear carrier and the delivery box (plain, reflective tape, no logo)
        mb.box((0, 0.78, 0.86), (0.36, 0.42, 0.03), "M_Steel")
        mb.rounded_box((0, 0.80, 1.09), (0.46, 0.44, 0.42), 0.05, "M_DeliveryBox", segs=seg)
        for z in (0.98, 1.20):
            mb.box((0, 1.024, z), (0.42, 0.006, 0.025), "M_Reflector")
        for s in (1, -1):
            mb.box((s * 0.232, 0.80, 0.98), (0.006, 0.38, 0.025), "M_Reflector")
        # wheels (small alloys) - the scooter stands on its centre stand, upright
        for y0 in (yf, yr):
            wm = V.make_wheel(r, 0.11 if y0 == yf else 0.12, 0.18, lod, style="alloy", spokes=6)
            mb.extend(wm, T(0, y0, r) @ Rz(math.pi / 2) @ Rz(-math.pi / 2))
        mb.box((0, 0.30, 0.12), (0.30, 0.06, 0.18), "M_Steel")  # centre stand
        mesh_object(f"Body_LOD{lod}", mb, parent=root, angle=45)
    V.merge_wheels_into_lods(root, lods=(1,))
    return root


def register_all(register, g):
    G.update(g)
    register("Truck")(build_truck)
    register("Bus")(build_bus)
    register("Bicycle")(lambda: build_bicycle(False))
    register("BicycleBasket")(lambda: build_bicycle(True))
    register("Scooter")(build_scooter)

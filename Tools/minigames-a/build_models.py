# Builds the minigame props of workstream minigames-a in Blender 5.2 (headless) and exports them as .glb into
# Assets/_AiOn/Resources/Minigames/A, where the studios load them (Resources.Load<GameObject>("Minigames/A/<Name>")).
#
#   blender -b --factory-startup --python-exit-code 1 -P Tools/minigames-a/build_models.py -- --out <dir> [--blend <file>]
#
# Everything is made here from numbers (no downloads): a fictional automated external defibrillator (자동심장충격기, no
# brand) with a clamshell lid hinged near its carry handle, the power and shock buttons, a status light, a speaker
# grille and the pad lead's plug; one electrode pad; the inside hardware of a Korean apartment front door (the lever
# handle on its rose, the inner body of a digital door lock with its thumb-turn and open button, the door viewer).
# The studios find the parts by object name and give them their own URP materials, so the names below are an
# interface (CprStudio / LookStudio and AiOn.UI.Studio.Polish.PropKit); the glTF materials are only a fallback look.
#
# Axes: modelled with the front toward Blender -Y and up +Z; glTF (and glTFast) turn that into Unity +Z front, +Y up.
# Pivots: the AED and the pad at their bottom centre; the lid at its hinge line (it opens about its local X); each door
# part where it meets the door's surface (the back of the part at y = 0).
import argparse
import math
import os
import sys

import bmesh
import bpy
from mathutils import Matrix, Vector
from mathutils.bvhtree import BVHTree


# ----------------------------------------------------------------------------------------------- helpers

def clean():
    for ob in list(bpy.data.objects):
        bpy.data.objects.remove(ob, do_unlink=True)
    for coll in (bpy.data.meshes, bpy.data.materials, bpy.data.curves):
        for d in list(coll):
            coll.remove(d)


def material(name, rgb, rough=0.5, metal=0.0, emit=None):
    m = bpy.data.materials.get(name) or bpy.data.materials.new(name)
    bsdf = next(n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
    bsdf.inputs["Base Color"].default_value = (*rgb, 1.0)
    bsdf.inputs["Roughness"].default_value = rough
    bsdf.inputs["Metallic"].default_value = metal
    m.diffuse_color = (*rgb, 1.0)  # the viewport colour (review renders)
    m.roughness = rough
    m.metallic = metal
    if emit:
        bsdf.inputs["Emission Color"].default_value = (*emit, 1.0)
        bsdf.inputs["Emission Strength"].default_value = 2.0
    return m


def box_uv(bm, scale=4.0):
    """Box projection (1 m = scale UV units), so the studios' tiling noise maps land evenly on every face."""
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


def finish(name, bm, mat, parent=None, origin=(0, 0, 0), smooth=True, bevel=0.0, segments=3, weighted=True):
    """A mesh object from bm (built in the parent's space, then moved so the object origin is `origin`)."""
    bmesh.ops.translate(bm, verts=bm.verts, vec=-Vector(origin))
    bm.normal_update()
    box_uv(bm)
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    ob = bpy.data.objects.new(name, me)
    bpy.context.scene.collection.objects.link(ob)
    ob.location = origin
    if parent:
        ob.parent = parent
    me.materials.append(mat)
    if bevel > 0:
        b = ob.modifiers.new("Bevel", "BEVEL")
        b.width = bevel
        b.segments = segments
        b.limit_method = "ANGLE"
        b.angle_limit = math.radians(40)
        b.harden_normals = False
    if smooth:
        for p in me.polygons:
            p.use_smooth = True
        if weighted:
            w = ob.modifiers.new("Weighted", "WEIGHTED_NORMAL")
            w.keep_sharp = True
            w.weight = 50
    return ob


def bake(ob):
    """Apply the modifiers (the exported, QA-checked mesh is the evaluated one either way; this keeps the .blend honest)."""
    if not ob.modifiers:
        return ob
    dg = bpy.context.evaluated_depsgraph_get()
    me = bpy.data.meshes.new_from_object(ob.evaluated_get(dg), preserve_all_data_layers=True, depsgraph=dg)
    old = ob.data
    ob.modifiers.clear()
    ob.data = me
    me.name = old.name
    bpy.data.meshes.remove(old)
    return ob


def cube(bm, size, centre):
    r = bmesh.ops.create_cube(bm, size=1.0)
    vs = r["verts"]
    for v in vs:
        v.co = Vector((v.co.x * size[0], v.co.y * size[1], v.co.z * size[2])) + Vector(centre)
    return vs


def rbox(name, size, centre, mat, radius, parent=None, origin=(0, 0, 0), segments=4):
    bm = bmesh.new()
    cube(bm, size, centre)
    return finish(name, bm, mat, parent, origin, bevel=radius, segments=segments)


def cylinder(bm, r, depth, centre, axis="Z", segs=32, r2=None):
    res = bmesh.ops.create_cone(bm, cap_ends=True, cap_tris=False, segments=segs, radius1=r, radius2=r if r2 is None else r2, depth=depth)
    rot = {"Z": Matrix.Identity(3), "Y": Matrix.Rotation(math.radians(90), 3, "X"), "X": Matrix.Rotation(math.radians(90), 3, "Y")}[axis]
    for v in res["verts"]:
        v.co = rot @ v.co + Vector(centre)
    return res["verts"]


def rcyl(name, r, depth, centre, mat, axis="Z", parent=None, origin=(0, 0, 0), bevel=0.001, segs=32, r2=None):
    bm = bmesh.new()
    cylinder(bm, r, depth, centre, axis, segs, r2)
    return finish(name, bm, mat, parent, origin, bevel=bevel, segments=2)


def dome(bm, r, height, centre, segs=24, rings=6):
    """A shallow spherical cap (a lens, an LED, a button top) sitting on z = centre.z, bulging up by `height`."""
    rs = (r * r + height * height) / (2 * height)  # the sphere's radius
    a0 = math.asin(min(1.0, r / rs))
    top = bm.verts.new(Vector(centre) + Vector((0, 0, height)))
    prev = None
    rings_v = []
    for k in range(1, rings + 1):
        a = a0 * k / rings
        z = rs * math.cos(a) - (rs - height)
        ring = [bm.verts.new(Vector(centre) + Vector((rs * math.sin(a) * math.cos(t), rs * math.sin(a) * math.sin(t), z)))
                for t in (2 * math.pi * i / segs for i in range(segs))]
        rings_v.append(ring)
    for i in range(segs):
        bm.faces.new((top, rings_v[0][i], rings_v[0][(i + 1) % segs]))
    for k in range(rings - 1):
        a, b = rings_v[k], rings_v[k + 1]
        for i in range(segs):
            bm.faces.new((a[i], b[i], b[(i + 1) % segs], a[(i + 1) % segs]))
    bm.faces.new(list(reversed(rings_v[-1])))  # the flat underside
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)


def lathe(bm, profile, centre, segs=32):
    """A closed solid of revolution about +Z: profile (radius, z) from the bottom pole (r = 0) to the top pole (r = 0)."""
    c = Vector(centre)
    rings = []
    for r, z in profile:
        if r <= 0:
            rings.append([bm.verts.new(c + Vector((0, 0, z)))])
        else:
            rings.append([bm.verts.new(c + Vector((r * math.cos(t), r * math.sin(t), z))) for t in (2 * math.pi * i / segs for i in range(segs))])
    for a, b in zip(rings, rings[1:]):
        for i in range(segs):
            if len(a) == 1:
                bm.faces.new((a[0], b[(i + 1) % segs], b[i]))
            elif len(b) == 1:
                bm.faces.new((a[i], a[(i + 1) % segs], b[0]))
            else:
                bm.faces.new((a[i], a[(i + 1) % segs], b[(i + 1) % segs], b[i]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)


def button_profile(r, side, cap):
    """A round push button: a short straight side, a rounded shoulder, a shallow domed top."""
    prof = [(0, 0), (r, 0), (r, side * 0.8)]
    for k in range(1, 4):  # the shoulder
        a = math.pi / 2 * k / 4
        prof.append((r - 0.0012 + 0.0012 * math.cos(a), side * 0.8 + 0.0012 * math.sin(a)))
    top = side * 0.8 + 0.0012
    for k in range(1, 6):  # the dome
        f = k / 6
        rr = (r - 0.0012) * (1 - f)
        prof.append((rr, top + cap * (1 - (rr / (r - 0.0012)) ** 2)))
    prof.append((0, top + cap))
    return prof


def slab(bm, w, d, r, z0, z1, corner_segs=6):
    """A flat slab with rounded corners in plan (w x d, corner radius r) from z0 to z1: a closed prism."""
    pts = []
    for cx, cy, a0 in ((w / 2 - r, d / 2 - r, 0), (-w / 2 + r, d / 2 - r, 90), (-w / 2 + r, -d / 2 + r, 180), (w / 2 - r, -d / 2 + r, 270)):
        for k in range(corner_segs + 1):
            a = math.radians(a0 + 90 * k / corner_segs)
            pts.append((cx + r * math.cos(a), cy + r * math.sin(a)))
    lo = [bm.verts.new((x, y, z0)) for x, y in pts]
    hi = [bm.verts.new((x, y, z1)) for x, y in pts]
    n = len(pts)
    for i in range(n):
        bm.faces.new((lo[i], lo[(i + 1) % n], hi[(i + 1) % n], hi[i]))
    bm.faces.new(list(reversed(lo)))
    bm.faces.new(hi)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)


def catmull(points, per=8):
    pts = [Vector(p) for p in points]
    out = []
    for i in range(len(pts) - 1):
        p0, p1, p2, p3 = pts[max(0, i - 1)], pts[i], pts[i + 1], pts[min(len(pts) - 1, i + 2)]
        for k in range(per):
            t = k / per
            out.append(0.5 * (2 * p1 + (p2 - p0) * t + (2 * p0 - 5 * p1 + 4 * p2 - p3) * t * t + (3 * p1 - p0 - 3 * p2 + p3) * t * t * t))
    out.append(pts[-1])
    return out


def tube(bm, path, radius, sides=14, squash=1.0, caps=True, closed=False):
    """A tube along `path` (parallel-transport frames) with flat end caps (or joined end to start, `closed`); `squash`
    flattens it along the frame's second axis."""
    rings = []
    n_path = len(path)
    t_prev = ((path[1] - path[-1]) if closed else (path[1] - path[0])).normalized()
    n = t_prev.orthogonal().normalized()
    for i, p in enumerate(path):
        if closed:
            t = (path[(i + 1) % n_path] - path[(i - 1) % n_path]).normalized()
        else:
            t = (path[min(i + 1, n_path - 1)] - path[max(i - 1, 0)]).normalized()
        axis = t_prev.cross(t)
        if axis.length > 1e-6:
            n = Matrix.Rotation(t_prev.angle(t), 3, axis.normalized()) @ n
        t_prev = t
        b = t.cross(n).normalized()
        ring = [bm.verts.new(p + n * (radius * math.cos(a)) + b * (radius * squash * math.sin(a)))
                for a in (2 * math.pi * k / sides for k in range(sides))]
        rings.append(ring)
    pairs = list(zip(rings, rings[1:]))
    if closed:
        # the last ring back to the first: start at the first ring's vertex nearest the last ring's first (frame drift)
        a, c = rings[-1], rings[0]
        off = min(range(sides), key=lambda j: (c[j].co - a[0].co).length)
        pairs.append((a, c[off:] + c[:off]))
    for a, c in pairs:
        for k in range(sides):
            bm.faces.new((a[k], a[(k + 1) % sides], c[(k + 1) % sides], c[k]))
    if caps and not closed:
        bm.faces.new(list(reversed(rings[0])))
        bm.faces.new(rings[-1])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)


def rounded_rect(hx, hy, r, z, per=6):
    """A closed rounded rectangle (half-sizes hx, hy, corner radius r) at height z, counter-clockwise, no repeated end."""
    pts = []
    for cx, cy, a0 in ((hx - r, hy - r, 0), (-hx + r, hy - r, 90), (-hx + r, -hy + r, 180), (hx - r, -hy + r, 270)):
        for k in range(per + 1):
            a = math.radians(a0 + 90 * k / per)
            pts.append(Vector((cx + r * math.cos(a), cy + r * math.sin(a), z)))
    return pts


def empty(name, loc, parent=None):
    e = bpy.data.objects.new(name, None)
    e.empty_display_size = 0.02
    bpy.context.scene.collection.objects.link(e)
    e.location = loc
    if parent:
        e.parent = parent
    return e


# ----------------------------------------------------------------------------------------------- the AED

# outer size (m): 0.30 wide (x), 0.24 deep (y), 0.085 high; the front (-y) faces the rescuer
W, D = 0.30, 0.24
TOP = 0.078       # the body's top surface
HINGE_Y = 0.052   # the lid's hinge line, just in front of the handle


def build_aed():
    shell = material("M_AedShell", (0.06, 0.42, 0.24), 0.42)         # moulded green plastic
    rubber = material("M_AedRubber", (0.035, 0.04, 0.04), 0.8)        # the grip bumper, the handle's grip
    face = material("M_AedFace", (0.82, 0.83, 0.82), 0.5)            # the light control panel
    power = material("M_AedPower", (0.1, 0.62, 0.22), 0.35)
    shock = material("M_AedShock", (0.95, 0.38, 0.05), 0.35)
    led = material("M_AedLed", (0.2, 0.9, 0.35), 0.1, emit=(0.2, 0.9, 0.35))
    grille = material("M_AedGrille", (0.05, 0.055, 0.06), 0.6)
    pack = material("M_AedPack", (0.72, 0.74, 0.76), 0.35, 0.6)      # the sealed foil pad pack
    dark = material("M_AedDark", (0.02, 0.02, 0.025), 0.5)

    root = empty("Aed", (0, 0, 0))
    # the lower bumper band all round, a little proud of the shell, and the shell above it
    rbox("Bumper", (W + 0.006, D + 0.006, 0.032), (0, 0, 0.016), rubber, 0.012, root)
    rbox("Body", (W, D, TOP - 0.008), (0, 0, 0.008 + (TOP - 0.008) / 2), shell, 0.016, root)
    # the recessed control panel under the lid (front part of the top) and the carry handle behind the hinge
    rbox("Panel", (W - 0.036, HINGE_Y + D / 2 - 0.03, 0.004), (0, (HINGE_Y - D / 2) / 2 - 0.002, TOP + 0.0005), face, 0.0015, root)
    bm = bmesh.new()
    hy = D / 2 - 0.035
    path = catmull([(-0.105, hy, TOP - 0.01), (-0.095, hy, TOP + 0.03), (-0.06, hy, TOP + 0.042),
                    (0.06, hy, TOP + 0.042), (0.095, hy, TOP + 0.03), (0.105, hy, TOP - 0.01)], 8)
    tube(bm, path, 0.011, 16, squash=0.8)
    finish("Handle", bm, rubber, root, smooth=True, weighted=False)
    # the buttons on the panel: power (left, green, raised) in a dark collar, shock (right, orange, bigger) in its collar
    py = -0.062
    rcyl("PowerRing", 0.018, 0.004, (-0.085, py, TOP + 0.0045), dark, parent=root, bevel=0.0008)
    bm = bmesh.new()
    lathe(bm, button_profile(0.0135, 0.004, 0.0022), (-0.085, py, TOP + 0.0065))
    finish("PowerButton", bm, power, root, weighted=False)
    rcyl("ShockRing", 0.024, 0.004, (0.075, py, TOP + 0.0045), dark, parent=root, bevel=0.0008)
    bm = bmesh.new()
    lathe(bm, button_profile(0.019, 0.004, 0.003), (0.075, py, TOP + 0.0065))
    finish("ShockButton", bm, shock, root, weighted=False)
    # the status light (the voice prompts' light) and the speaker grille between the buttons
    bm = bmesh.new()
    lathe(bm, [(0, 0), (0.0055, 0), (0.0055, 0.0015)] + [(0.0055 * math.cos(a), 0.0015 + 0.0032 * math.sin(a)) for a in (math.pi / 2 * k / 5 for k in range(1, 5))] + [(0, 0.0047)], (-0.005, -0.084, TOP + 0.0015), 24)
    finish("StatusLed", bm, led, root, weighted=False)
    bm = bmesh.new()
    cube(bm, (0.07, 0.034, 0.0015), (-0.005, -0.045, TOP + 0.003))
    for i in range(6):
        cube(bm, (0.062, 0.0022, 0.0012), (-0.005, -0.059 + i * 0.0056, TOP + 0.0042))
    finish("Grille", bm, grille, root, smooth=False)
    # the sealed pad pack lying in its tray behind the buttons (taken out when the pads go on)
    rbox("PadPack", (0.15, 0.06, 0.008), (0.0, -0.002, TOP + 0.0065), pack, 0.0035, root)
    # the lead's socket on the left end and the plug in it (the leads start at the plug's outer end)
    rbox("Socket", (0.006, 0.04, 0.022), (-W / 2 - 0.002, -0.06, 0.046), dark, 0.002, root)
    rbox("Plug", (0.018, 0.032, 0.016), (-W / 2 - 0.012, -0.06, 0.046), rubber, 0.004, root)
    empty("LeadOut", (-W / 2 - 0.022, -0.06, 0.046), root)
    # the shell's parting line: a fine dark bead round the body just under the top's rounding (the two mouldings meet)
    bm = bmesh.new()
    tube(bm, rounded_rect(W / 2, D / 2, 0.016, 0.061, 6), 0.0009, 6, closed=True)
    finish("Seam", bm, dark, root, weighted=False)

    # the clamshell lid over the panel, hinged at HINGE_Y on the top: its origin on the hinge line, closed when unrotated
    # (a hollow moulding: open underneath, 2.5 mm walls, so the buttons fit inside it when it is shut)
    lid_d = HINGE_Y + D / 2 - 0.004
    bm = bmesh.new()
    cube(bm, (W - 0.004, lid_d, 0.022), (0, HINGE_Y - lid_d / 2, TOP + 0.012))
    bm.normal_update()
    bmesh.ops.delete(bm, geom=[f for f in bm.faces if f.normal.z < -0.9], context="FACES_ONLY")
    lid = finish("Lid", bm, shell, root, origin=(0, HINGE_Y, TOP + 0.002), bevel=0.009, segments=4)
    sol = lid.modifiers.new("Wall", "SOLIDIFY")
    sol.thickness = 0.0025
    sol.offset = -1.0
    sol.use_even_offset = True
    lid.modifiers.move(len(lid.modifiers) - 1, 1)  # after the bevel, before the weighted normals
    # the label recess on the lid's top (the studio prints the label over it)
    bm = bmesh.new()
    cube(bm, (W - 0.07, lid_d - 0.06, 0.0015), (0, HINGE_Y - lid_d / 2 - 0.004, TOP + 0.0235))
    finish("LidLabel", bm, face, lid, origin=(0, HINGE_Y, TOP + 0.002), bevel=0.0006, segments=2).location = (0, 0, 0)  # local to the lid
    empty("LabelAnchor", (0, HINGE_Y - lid_d / 2 - 0.004, TOP + 0.0245), lid)
    # the printed card inside the lid (what faces the rescuer once it is open; the studio prints on its lower face),
    # pressed 0.2 mm into the shell's ceiling (2.5 mm wall under the 22 mm-high lid's top)
    ceil = TOP + 0.023 - 0.0025
    cy = HINGE_Y - lid_d / 2 - 0.008
    bm = bmesh.new()
    cube(bm, (W - 0.05, lid_d - 0.042, 0.0014), (0, cy, ceil - 0.0005))
    finish("LidInner", bm, face, lid, origin=(0, HINGE_Y, TOP + 0.002), bevel=0.0005, segments=1).location = (0, 0, 0)
    inner = empty("InnerAnchor", (0, 0, 0), lid)
    inner.location = Vector((0, cy, ceil - 0.0012)) - Vector((0, HINGE_Y, TOP + 0.002))
    # LabelAnchor was built in set space: parented under the lid, keep its world place
    lab = bpy.data.objects["LabelAnchor"]
    lab.location = Vector((0, HINGE_Y - lid_d / 2 - 0.004, TOP + 0.0245)) - Vector((0, HINGE_Y, TOP + 0.002))
    return root


def build_pad():
    foam = material("M_PadFoam", (0.93, 0.93, 0.91), 0.7)
    gel = material("M_PadGel", (0.55, 0.6, 0.62), 0.15)
    tab = material("M_PadTab", (0.1, 0.1, 0.11), 0.5)
    root = empty("AedPad", (0, 0, 0))
    # foam 0.125 x 0.085, 2.5 mm, the gel on its underside (toward the skin) just inside the edge
    bm = bmesh.new()
    slab(bm, 0.125, 0.085, 0.014, 0.0006, 0.003)
    finish("Foam", bm, foam, root, bevel=0.0009, segments=2)
    bm = bmesh.new()
    slab(bm, 0.104, 0.064, 0.009, 0.0, 0.0008)
    finish("Gel", bm, gel, root, bevel=0.0003, segments=1)
    # the lead's tab at the short (+x) end and its strain relief
    rbox("Tab", (0.02, 0.016, 0.004), (0.0655, 0, 0.002), tab, 0.0012, root)
    bm = bmesh.new()
    cylinder(bm, 0.0032, 0.012, (0.081, 0, 0.002), axis="X", segs=12)
    finish("Strain", bm, tab, root, weighted=False)
    empty("LeadOut", (0.087, 0, 0.002), root)
    return root


# ----------------------------------------------------------------------------------------------- the door hardware

def build_door():
    steel = material("M_DoorSteel", (0.75, 0.75, 0.74), 0.28, 1.0)
    lock = material("M_LockBody", (0.08, 0.08, 0.09), 0.45, 0.2)
    lockface = material("M_LockFace", (0.16, 0.16, 0.17), 0.3, 0.6)
    glass = material("M_ViewerGlass", (0.02, 0.02, 0.025), 0.05)

    # the lever handle: a round rose on the door, a neck out toward the room, the lever toward +x (the free edge side
    # in Blender; Unity's import mirrors x into the door's own layout), its end curling back toward the door
    lever = empty("Lever", (0, 0, 0))
    rcyl("Rose", 0.029, 0.011, (0, -0.0055, 0), steel, axis="Y", parent=lever, bevel=0.002, segs=40)
    rcyl("Neck", 0.0095, 0.04, (0, -0.031, 0), steel, axis="Y", parent=lever, bevel=0.0015, segs=24)
    bm = bmesh.new()
    path = catmull([(-0.006, -0.05, 0), (0.03, -0.054, 0), (0.08, -0.054, -0.002), (0.115, -0.05, -0.004), (0.128, -0.036, -0.004)], 8)
    tube(bm, path, 0.0105, 18, squash=0.62)
    finish("LeverArm", bm, steel, lever, weighted=False)

    # the inside body of a digital door lock: a tall dark body on the door, a metal face, the thumb-turn and the
    # open button, the battery cover's seam below
    body = empty("LockBody", (0, 0, 0))
    rbox("Case", (0.074, 0.03, 0.21), (0, -0.015, 0), lock, 0.008, body)
    rbox("Face", (0.062, 0.002, 0.13), (0, -0.0305, 0.03), lockface, 0.0008, body, segments=2)
    rcyl("TurnBase", 0.018, 0.006, (0, -0.0345, 0.055), lock, axis="Y", parent=body, bevel=0.0012)
    rbox("TurnBar", (0.01, 0.014, 0.04), (0, -0.044, 0.055), steel, 0.004, body)
    rbox("OpenButton", (0.036, 0.004, 0.014), (0, -0.0325, 0.0), lock, 0.0018, body)
    rbox("Cover", (0.062, 0.002, 0.06), (0, -0.0305, -0.068), lock, 0.0008, body, segments=2)

    # the door viewer (외시경): a flange, the barrel and the dark lens
    viewer = empty("Viewer", (0, 0, 0))
    rcyl("Flange", 0.0165, 0.003, (0, -0.0015, 0), steel, axis="Y", parent=viewer, bevel=0.0008)
    rcyl("Barrel", 0.0115, 0.012, (0, -0.009, 0), steel, axis="Y", parent=viewer, bevel=0.0012)
    bm = bmesh.new()
    cylinder(bm, 0.0075, 0.001, (0, -0.0152, 0), axis="Y", segs=24)
    finish("Lens", bm, glass, viewer, weighted=False)
    return [lever, body, viewer]


# ----------------------------------------------------------------------------------------------- the backpack

def soft(name, size, centre, mat, parent, radius, wrinkle=0.0):
    """A soft padded block: a box with rounded edges (bevel), smoothed (subdivision) and creased a little by noise."""
    bm = bmesh.new()
    cube(bm, size, centre)
    ob = finish(name, bm, mat, parent, smooth=True, weighted=False, bevel=radius, segments=3)
    sub = ob.modifiers.new("Soft", "SUBSURF")
    sub.levels = 1
    sub.render_levels = 1
    if wrinkle > 0:
        tex = bpy.data.textures.new(name + "_wrinkle", "CLOUDS")
        tex.noise_scale = 0.05
        tex.noise_depth = 2
        d = ob.modifiers.new("Wrinkle", "DISPLACE")
        d.texture = tex
        d.strength = wrinkle
        d.mid_level = 0.5
        d.texture_coords = "GLOBAL"
    return ob


def flat_strap(bm, path, width, thick):
    """Webbing lying on the ground: a flat band along `path` (wide across, thin up), closed at both ends."""
    band(bm, path, width, thick, [(-1, -1), (1, -1), (1, 1), (-1, 1)])


def padded_strap(bm, path, width, thick):
    """A padded shoulder strap lying flat: a pillowed cross-section (flat-ish top and bottom, rounded edges)."""
    sec = []
    for k in range(14):
        a = 2 * math.pi * k / 14
        c, sn = math.cos(a), math.sin(a)
        # a superellipse (n = 4): square shoulders and rounded edges, the pad's roll
        sec.append((math.copysign(abs(c) ** 0.5, c), math.copysign(abs(sn) ** 0.5, sn)))
    band(bm, path, width, thick, sec)


def band(bm, path, width, thick, sec):
    """A band along `path` lying on the ground (cross-section `sec` in [-1, 1]^2: across, up), capped at both ends."""
    up = Vector((0, 0, 1))
    rings = []
    for i, p in enumerate(path):
        t = (path[min(i + 1, len(path) - 1)] - path[max(i - 1, 0)]).normalized()
        side = up.cross(t).normalized()
        rings.append([bm.verts.new(p + side * sx * width / 2 + up * sz * thick / 2) for sx, sz in sec])
    m = len(sec)
    for a, c in zip(rings, rings[1:]):
        for k in range(m):
            bm.faces.new((a[k], a[(k + 1) % m], c[(k + 1) % m], c[k]))
    bm.faces.new(list(reversed(rings[0])))
    bm.faces.new(rings[-1])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)


def buckle(name, at, toward, mat, parent):
    """A ladder-lock buckle (dark plastic) lying on the strap's end at `at`, its long side across the run `toward`."""
    bm = bmesh.new()
    cube(bm, (0.034, 0.014, 0.006), (0, 0, 0))
    a = math.atan2(toward[1], toward[0]) - math.pi / 2
    rot = Matrix.Rotation(a, 3, "Z")
    for v in bm.verts:
        v.co = rot @ v.co + Vector(at)
    return finish(name, bm, mat, parent, bevel=0.0012, segments=2, weighted=False)


def snap(body, pts, lift):
    """Each point moved onto `body`'s evaluated surface (smoothing and wrinkles included), then `lift` out along it."""
    bpy.context.view_layer.update()
    dg = bpy.context.evaluated_depsgraph_get()
    bvh = BVHTree.FromObject(body, dg)
    inv = body.matrix_world.inverted()
    out = []
    for p in pts:
        loc, nor, _i, _d = bvh.find_nearest(inv @ Vector(p))
        out.append(body.matrix_world @ (loc + nor * lift))
    return out


def piping(name, body, seam, radius, mat, parent):
    """The piped seam on a soft part: the guessed seam line `seam` (closed) snapped onto `body`'s evaluated surface, a
    round cord half sunk into it. The snapping (not the guess) keeps it on the fabric after the smoothing and wrinkles."""
    pts = snap(body, seam, radius * 0.35)
    # a light smoothing so the cord follows the seam without picking up the fabric's wrinkle noise
    n = len(pts)
    sm = [(pts[i - 1] + pts[i] * 2 + pts[(i + 1) % n]) / 4 for i in range(n)]
    bm = bmesh.new()
    tube(bm, sm, radius, 8, closed=True)
    return finish(name, bm, mat, parent, weighted=False)


def build_backpack():
    """A dark daypack lying on its back on the ground (the 미상 traces' bag): the padded body with piped seams, the front
    pocket on top with its zip and piping, the main zip round the top end, the grab loop, and the two padded shoulder
    straps fallen out to either side, each ending in a ladder-lock buckle and a webbing tail back to the bottom corner."""
    fabric = material("M_PackFabric", (0.06, 0.062, 0.07), 0.75)
    web = material("M_PackWebbing", (0.1, 0.1, 0.11), 0.8)
    zip_ = material("M_PackZip", (0.02, 0.02, 0.022), 0.4)
    pull = material("M_PackPull", (0.55, 0.56, 0.58), 0.3, 1.0)
    root = empty("Backpack", (0, 0, 0))
    # lying on its back: length along y (the top end toward +y), width x, thickness z (its top face at z 0.15)
    body = soft("PackBody", (0.3, 0.42, 0.145), (0, 0, 0.0775), fabric, root, 0.045, wrinkle=0.004)
    pocket = soft("Pocket", (0.22, 0.19, 0.05), (0, -0.075, 0.165), fabric, root, 0.02, wrinkle=0.003)
    # the piping where the front panel meets the gusset (on the top edge's rounding) and round the pocket's face
    r = 0.045
    piping("Piping", body, rounded_rect(0.15 - r * 0.29, 0.21 - r * 0.29, r * 0.9, 0.15 - r * 0.29, 5), 0.0032, web, root)
    piping("PocketPiping", pocket, rounded_rect(0.11 - 0.02 * 0.29, 0.095 - 0.02 * 0.29, 0.02, 0.19 - 0.02 * 0.29, 4), 0.0026, web, root)
    # the main zip: a U on the top face round the top end (sunk a hair into the fabric)
    bm = bmesh.new()
    path = catmull([(-0.118, 0.04, 0.1495), (-0.112, 0.15, 0.1495), (-0.07, 0.178, 0.1495), (0.07, 0.178, 0.1495), (0.112, 0.15, 0.1495), (0.118, 0.04, 0.1495)], 6)
    path = snap(body, path, 0.0006)  # on the fabric where the top end rounds off (the smoothing pulls it below the guess)
    tube(bm, path, 0.0035, 8, squash=0.6)
    finish("MainZip", bm, zip_, root, weighted=False)
    bm = bmesh.new()
    path = catmull([(-0.09, -0.02, 0.1885), (0.0, -0.016, 0.1895), (0.09, -0.02, 0.1885)], 6)
    tube(bm, path, 0.003, 8, squash=0.6)
    finish("PocketZip", bm, zip_, root, weighted=False)
    rbox("ZipPull", (0.012, 0.03, 0.003), (0.095, -0.035, 0.1905), pull, 0.0012, root)
    bm = bmesh.new()
    path = catmull([(-0.03, 0.19, 0.115), (-0.026, 0.245, 0.122), (0.026, 0.245, 0.122), (0.03, 0.19, 0.115)], 6)
    flat_strap(bm, path, 0.022, 0.004)
    finish("PackHandle", bm, web, root, weighted=False)
    # the straps: each comes out from under the back panel's top corner (the panel lies on the ground) and falls out to
    # its own side, unevenly (one long and flat, one shorter and curled), so they never read as one ring
    straps = (
        [(-0.08, 0.15, 0.007), (-0.13, 0.16, 0.007), (-0.2, 0.15, 0.007), (-0.26, 0.08, 0.007), (-0.27, -0.01, 0.007), (-0.235, -0.08, 0.007)],
        [(0.08, 0.16, 0.007), (0.13, 0.17, 0.007), (0.19, 0.2, 0.007), (0.25, 0.15, 0.007), (0.245, 0.07, 0.007), (0.215, 0.01, 0.007)],
    )
    corners = ((-0.11, -0.196, 0.008), (0.11, -0.196, 0.008))
    for i, (pts, corner) in enumerate(zip(straps, corners)):
        bm = bmesh.new()
        path = catmull(pts, 8)
        padded_strap(bm, path, 0.056, 0.012)
        finish("Strap%d" % (i + 1), bm, web, root, weighted=False)
        # the strap's end: the buckle, then the 25 mm webbing tail over the ground to the bottom corner
        end, before = Vector(pts[-1]), Vector(pts[-2])
        run = (end - before).normalized()
        b_at = end + run * 0.012
        buckle("Buckle%d" % (i + 1), (b_at.x, b_at.y, 0.003), (run.x, run.y), zip_, root)  # straddling the webbing
        mid = (b_at + Vector(corner)) / 2 + Vector((0.025 if i == 0 else -0.025, -0.01, 0))
        tail = catmull([(b_at.x, b_at.y, 0.0026), (mid.x, mid.y, 0.0013), corner], 8)
        bm = bmesh.new()
        flat_strap(bm, tail, 0.025, 0.0024)
        finish("Tail%d" % (i + 1), bm, web, root, smooth=False)
    return root


# ----------------------------------------------------------------------------------------------- export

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
                                  export_extras=False, export_cameras=False, export_lights=False)
    assert r == {"FINISHED"}, r
    return os.path.getsize(path)


def main():
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    ap = argparse.ArgumentParser()
    ap.add_argument("--out", required=True)
    ap.add_argument("--blend", default="")
    a = ap.parse_args(argv)
    clean()
    sc = bpy.context.scene
    sc.unit_settings.system = "METRIC"
    sc.unit_settings.scale_length = 1.0
    aed = build_aed()
    pad = build_pad()
    door = build_door()
    pack = build_backpack()
    bpy.context.view_layer.update()
    for ob in list(bpy.data.objects):
        if ob.type == "MESH":
            bake(ob)
            # the UVs again on the final mesh: modifier-made faces (the lid's solidified rim) carry collapsed UVs
            bm = bmesh.new()
            bm.from_mesh(ob.data)
            bm.normal_update()
            box_uv(bm)
            bm.to_mesh(ob.data)
            bm.free()
    # the three files sit apart in the .blend for the review renders; each exports from its own origin
    pad.location = (0.32, 0, 0)
    for i, d in enumerate(door):
        d.location = (-0.35, 0, 0.12 + i * 0.16)
    bpy.context.view_layer.update()
    os.makedirs(a.out, exist_ok=True)
    sizes = {}
    pack.location = (0.0, 0.5, 0)
    for name, root in (("Aed", aed), ("AedPad", pad), ("Backpack", pack)):
        loc = root.location.copy()
        root.location = (0, 0, 0)
        bpy.context.view_layer.update()
        sizes[name] = export(tree(root), os.path.join(a.out, name + ".glb"))
        root.location = loc
    locs = [d.location.copy() for d in door]
    for d in door:
        d.location = (0, 0, 0)
    objs = []
    for d in door:
        objs += tree(d)
    bpy.context.view_layer.update()
    sizes["DoorHardware"] = export(objs, os.path.join(a.out, "DoorHardware.glb"))
    for d, l in zip(door, locs):
        d.location = l
    bpy.context.view_layer.update()
    tris = {}
    for ob in bpy.data.objects:
        if ob.type == "MESH":
            tris[ob.name] = sum(len(p.vertices) - 2 for p in ob.data.polygons)
    if a.blend:
        bpy.ops.wm.save_as_mainfile(filepath=a.blend)
    print("@@JSON@@", {"sizes": sizes, "tris_total": sum(tris.values()), "tris": tris})


main()

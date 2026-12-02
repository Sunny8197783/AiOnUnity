"""
Builds the game's vehicles in Blender 5.2 and exports them for Unity (FBX, one file per vehicle, LOD0..LOD2 meshes and
wheel pivots named for VehicleBuilder.cs).

    blender -b --factory-startup --python-exit-code 1 -P Tools/vehicles/build_vehicles.py -- \
        --out Assets/_AiOn/Art/Vehicles --review <folder for review renders> [--only Sedan Bus ...] [--no-export]

Run Tools/vehicles/make_textures.py first (system Python with Pillow): the review renders use those textures.
Every vehicle is generated from spec.py; nothing is downloaded. No brand, badge or logo anywhere.
"""
import math
import os
import sys

import bpy
from mathutils import Matrix, Vector
from mathutils.bvhtree import BVHTree

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import spec as S  # noqa: E402
import vlib as V  # noqa: E402
from vlib import MeshBuilder  # noqa: E402

SKILLS = os.path.join(os.path.expanduser("~"), ".claude", "skills")

CAR_MATS = ["M_Paint", "M_Glass", "M_GlassTint", "M_Trim", "M_TrimGloss", "M_Grille", "M_HeadLamp", "M_TailLamp", "M_Underbody"]


def args():
    a = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    o = {"out": None, "review": None, "only": None, "export": True, "tex": None}
    i = 0
    while i < len(a):
        if a[i] == "--out":
            o["out"] = a[i + 1]; i += 2
        elif a[i] == "--review":
            o["review"] = a[i + 1]; i += 2
        elif a[i] == "--tex":
            o["tex"] = a[i + 1]; i += 2
        elif a[i] == "--no-export":
            o["export"] = False; i += 1
        elif a[i] == "--only":
            o["only"] = []
            i += 1
            while i < len(a) and not a[i].startswith("--"):
                o["only"].append(a[i]); i += 1
        else:
            i += 1
    return o


OPT = args()
TEX = os.path.abspath(OPT["tex"]) if OPT["tex"] else (os.path.abspath(os.path.join(OPT["out"], "Textures")) if OPT["out"] else None)


def tex(name):
    if not TEX:
        return None
    p = os.path.join(TEX, name)
    return p if os.path.exists(p) else None


def reset():
    for ob in list(bpy.data.objects):
        bpy.data.objects.remove(ob)
    for me in list(bpy.data.meshes):
        bpy.data.meshes.remove(me)


def textured_materials(model):
    """Preview materials that carry the textures (so the review renders look like the game)."""
    for n in list(bpy.data.materials):
        if n.users == 0:
            bpy.data.materials.remove(n)
    pan = tex(f"T_{model}_Panel.png")
    if pan and model != "Bus":
        m = bpy.data.materials.get("M_Paint")
        if m:
            bpy.data.materials.remove(m)
        V.preview_material("M_Paint", tex=pan, tex_mode="mul")
    for name, t, mode, em in (("M_HeadLamp", "T_HeadLamp.png", "set", None), ("M_TailLamp", "T_TailLamp.png", "set", 0.5),
                              ("M_Grille", "T_Grille.png", "set", None), ("M_Plate", "T_Plates.png", "set", None),
                              ("M_BusBody", "T_Bus_Livery.png", "set", None), ("M_BusSign", "T_Bus_Sign.png", "set", 2.0)):
        p = tex(t)
        if p and not bpy.data.materials.get(name):
            V.preview_material(name, tex=p, tex_mode=mode, emission=em)


# ------------------------------------------------------------------------------------------------ cars

def in_cols(which, outer):
    """A fascia row spec ("outer" | "inner" | "all") against a front-cap column."""
    return which == "all" or (which == "outer") == outer


def car_material(sp, tag, N):
    nx = sp["nx"]
    tails = sp["tail_rows"]
    rg = sp.get("rear_glass", "top")
    head, grille = sp["head"], sp["grille"]
    kind = tag[0]
    if kind == "side":
        _, j, k, sgn = tag
        if j < sp.get("head_wrap", 1) and k in sp.get("wrap_rows", ()):
            return "M_HeadLamp"  # the lamp wraps round the corner into the wing
        if j == N - 1 and k in tails:
            return "M_TailLamp"
        if k == 4 and (sp["cowl"] <= j < sp["b0"] or sp["b1"] <= j < sp["ctop"]):
            return "M_GlassTint"
        if sp["b0"] <= j < sp["b1"] and k == 4:
            # gloss-black B-pillar between the side windows; it is inset with the glass (body_lod) so it sits flush
            # with it - the roof rail above it (k 5) stays body colour
            return "M_TrimGloss"
        if k == 0 and sp.get("cladding"):
            return "M_Trim"
        return "M_Paint"
    if kind == "top":
        _, j, i = tag
        if sp["cowl"] <= j < sp["atop"]:
            return "M_Glass"
        if rg == "top" and sp["ctop"] <= j < sp["deck"]:
            return "M_GlassTint"
        return "M_Paint"
    if kind == "bot":
        return "M_Underbody"
    _, i, k = tag
    outer = i in (0, nx - 1)
    if kind == "front":
        if k in head and in_cols(head[k], outer):
            return "M_HeadLamp"
        if k in grille and in_cols(grille[k], outer):
            return "M_Grille"
        if k == 0:
            return "M_Trim"
        return "M_Paint"
    # rear
    if rg == "cap" and k == 4:
        return "M_GlassTint"
    if k == tails[0] and (outer or rg == "top"):
        return "M_TailLamp"
    if k == 0:
        return "M_Trim"
    return "M_Paint"


CLASS = {"M_Glass": "glass", "M_GlassTint": "glass", "M_HeadLamp": "head", "M_TailLamp": "tail", "M_Grille": "grille",
         "M_Trim": "trim", "M_TrimGloss": "trim", "M_Paint": "paint", "M_Underbody": "under"}


def build_cage(sp, name):
    bm, tags, Vt = V.lattice_body(sp)
    N = len(sp["stations"]) - 1
    mats = CAR_MATS
    for f, t in tags.items():
        f.material_index = mats.index(car_material(sp, t, N))
    cr = bm.edges.layers.float.get("crease_edge") or bm.edges.layers.float.new("crease_edge")
    nx = sp["nx"]
    for e in bm.edges:
        lf = e.link_faces
        if len(lf) != 2:
            continue
        a, b = CLASS[mats[lf[0].material_index]], CLASS[mats[lf[1].material_index]]
        c = 0.0
        if a != b:
            c = 0.9 if "glass" in (a, b) else 0.75 if "paint" not in (a, b) or "trim" not in (a, b) else 0.55
            if "under" in (a, b):
                c = 0.5
        ta, tb = tags.get(lf[0]), tags.get(lf[1])
        if ta and tb and ta[0] != tb[0] and {ta[0], tb[0]} & {"front", "rear"} and c < 0.3:
            c = 0.3  # crisp the cap edges a little (bumper corners)
        if ta and tb and ta[0] == tb[0] == "side" and {ta[2], tb[2]} == {2, 3} and c < 0.5:
            c = 0.5  # the shoulder line
        e[cr] = c
    me = bpy.data.meshes.new(name)
    V.set_slots(me, mats)  # slots first: clearing slots later would reset the face indices
    bm.to_mesh(me)
    bm.free()
    ob = V.new_object(name, me)
    return ob


def body_lod(sp, cage, lod):
    ob = bpy.data.objects.new(f"Body_LOD{lod}", cage.data.copy())
    bpy.context.scene.collection.objects.link(ob)
    V.subdivide(ob, {0: 2, 1: 1, 2: 0}[lod])
    # wheel arches
    L = sp["L"]
    hw = max(st[5] for st in sp["stations"])
    for ax in sp["axles"]:
        y = ax - L / 2
        for s in (1, -1):
            r = sp["arch_r"] if not (sp is S.TRUCK and ax == sp["axles"][1]) else sp["arch_r"]
            cut = V.cylinder_x("cut", 0, y, sp["tyre_r"], r, s * (hw - 0.42), s * (hw + 0.3), segs={0: 48, 1: 28, 2: 14}[lod])
            V.boolean_cut(ob, cut)
            bpy.data.objects.remove(cut)
    if lod == 0:
        # the B-pillar (TrimGloss on the cage) is inset with the side glass, so the window line reads as one flush band
        V.inset(ob, {"M_Glass", "M_GlassTint", "M_TrimGloss"}, 0.02, 0.0, "M_TrimGloss", push=-0.008)
        V.inset(ob, {"M_HeadLamp", "M_TailLamp"}, 0.008, 0.0, "M_Trim", push=-0.006)
        V.inset(ob, {"M_Grille"}, 0.014, 0.0, "M_TrimGloss", push=-0.028)
    c = S.cell(sp["name"])
    V.body_uvs(ob, sp, groups={"M_HeadLamp": ("wrap", None, c), "M_TailLamp": ("rear", None), "M_Grille": ("front", None, c)})
    V.smooth(ob.data, 50 if lod == 0 else 60)
    return ob


def bvh_of(ob):
    return BVHTree.FromObject(ob, bpy.context.evaluated_depsgraph_get())


def hit(bvh, origin, direction):
    loc, nrm, idx, dist = bvh.ray_cast(Vector(origin), Vector(direction).normalized(), 10.0)
    return loc, nrm


def car_extras(sp, body, lod):
    """Mirrors, handles, wipers, plates, calipers, arch liners, aerial (LOD0) - joined into the body mesh."""
    mb = MeshBuilder()
    L = sp["L"]
    bvh = bvh_of(body)
    sts = sp["stations"]
    cowl_f = sts[sp["cowl"]][0]
    # (no separate arch liners: the boolean's cutter surfaces already close each wheel well in Underbody black;
    # a liner on top of them z-fought and its ends hung below the sills)
    # plates
    for front in (True, False):
        z = sp.get("plate_z", (0.44, 0.60))[0 if front else 1]
        o = (0, (-L if front else L), z)
        loc, n = hit(bvh, o, (0, 1 if front else -1, 0))
        if loc:
            y = loc.y + (-0.004 if front else 0.004)
            pw, ph = 0.52, 0.11
            sub = MeshBuilder()
            sub.box((0, 0, 0), (pw + 0.02, 0.01, ph + 0.02), "M_Trim")
            # the plate face (UV into cell 0 of the plate atlas, see make_textures.PLATE_CELL)
            d = -1 if front else 1
            q = [sub.vert((sx * pw / 2, d * 0.0075, sz * ph / 2)) for sx, sz in ((-1, -1), (1, -1), (1, 1), (-1, 1))]
            u0, v0, u1, v1 = 0.0, 0.75 + 10 / 512, 0.5, 0.75 + 118 / 512
            uv = [(u0, v0), (u1, v0), (u1, v1), (u0, v1)]
            if front:
                sub.face(q, "M_Plate", uv=uv)
            else:
                # seen from behind the car (+Y), so mirror the winding and the u
                sub.face(q[::-1], "M_Plate", uv=[(u1, v0), (u0, v0), (u0, v1), (u1, v1)][::-1])
            mb.extend(sub, Matrix.Translation((0, y, z)))
    if lod == 2:
        return mb
    # mirrors
    mf = sp["mirror_f"] - L / 2
    belt = min(st[2] for st in sts if abs(st[0] - sp["mirror_f"]) < 0.5)
    for s in (1, -1):
        loc, n = hit(bvh, (s * 2, mf, belt + 0.06), (-s, 0, 0))
        if not loc:
            continue
        x0 = loc.x
        sub = MeshBuilder()
        sub.rounded_box((s * 0.13, 0.0, 0.0), (0.20, 0.085, 0.115), 0.035, "M_Paint", segs=2 if lod == 0 else 1)
        sub.box((s * 0.13, 0.044, 0.0), (0.17, 0.004, 0.09), "M_TrimGloss")  # the glass (facing back)
        sub.rounded_box((s * 0.035, 0.0, -0.035), (0.08, 0.06, 0.035), 0.012, "M_Trim", segs=1)
        mb.extend(sub, Matrix.Translation((x0, mf, belt + 0.09)) @ Matrix.Rotation(s * 0.08, 4, "Z"))
    if lod == 1:
        return mb
    # door handles
    for f in sp["handles"]:
        y = f - L / 2
        z = min(st[2] for st in sts if abs(st[0] - f) < 0.6) - 0.075
        for s in (1, -1):
            loc, n = hit(bvh, (s * 2, y, z), (-s, 0, 0))
            if loc:
                sub = MeshBuilder()
                sub.rounded_box((0, 0, 0), (0.022, 0.15, 0.026), 0.009, "M_Paint", segs=1)
                mb.extend(sub, Matrix.Translation((loc.x + s * 0.008, y, z)))
    # wipers on the cowl, resting on the glass
    cz = sts[sp["cowl"]][3] + 0.02
    for xw, lw in ((0.38, 0.62), (-0.18, 0.52)):
        loc, n = hit(bvh, (xw, cowl_f - L / 2 + 0.08, 3), (0, 0, -1))
        if loc:
            sub = MeshBuilder()
            sub.box((0, 0, 0), (lw, 0.018, 0.012), "M_TrimGloss")
            mb.extend(sub, Matrix.Translation((xw - lw / 2 + 0.05, loc.y, loc.z + 0.006)) @ Matrix.Rotation(-0.25 * (1 if xw > 0 else -1), 4, "Y") @ Matrix.Rotation(0.12, 4, "Z"))
    # calipers (do not spin: they belong to the body)
    for ax in sp["axles"]:
        y = ax - L / 2
        for s in (1, -1):
            x = s * (sp["track"] - sp["tyre_w"] / 2 * 0.80 + 0.044)
            a = math.radians(55)
            c = (x, y + sp["rim_r"] * 0.66 * math.sin(a), sp["tyre_r"] + sp["rim_r"] * 0.66 * math.cos(a))
            sub = MeshBuilder()
            sub.rounded_box((0, 0, 0), (0.05, 0.13, 0.075), 0.015, "M_Caliper", segs=1)
            mb.extend(sub, Matrix.Translation(c) @ Matrix.Rotation(-a, 4, "X"))
    # shark-fin aerial
    rear_roof = sts[sp["ctop"]][0] - L / 2 - 0.12
    loc, n = hit(bvh, (0, rear_roof, 3), (0, 0, -1))
    if loc:
        sub = MeshBuilder()
        sub.rounded_box((0, 0, 0.03), (0.06, 0.16, 0.06), 0.028, "M_Paint", segs=2)
        mb.extend(sub, Matrix.Translation(loc))
    if sp.get("roof_rails"):
        a_f, c_f = sts[sp["atop"]][0] + 0.12, sts[sp["ctop"]][0] - 0.05
        for s in (1, -1):
            pts = []
            for t in range(9):
                f = a_f + (c_f - a_f) * t / 8
                loc, n = hit(bvh, (s * (sts[9][6] - 0.08), f - L / 2, 3), (0, 0, -1))
                if loc:
                    pts.append(loc + Vector((0, 0, 0.045 if 0 < t < 8 else 0.02)))
            if len(pts) > 2:
                mb.tube(pts, 0.016, 8, "M_Trim")
    return mb


def interior(sp, cage):
    """A dark inner shell (doors, pillars, headliner), floor, dashboard, steering wheel and seats - LOD0 only."""
    import bmesh
    L = sp["L"]
    sts = sp["stations"]
    bm = bmesh.new()
    bm.from_mesh(cage.data)
    names = [m.name for m in cage.data.materials]
    cab0, cab1 = sts[sp["cowl"]][0] - L / 2, (sts[sp["deck"]][0] if sp.get("deck") else sts[-1][0]) - L / 2
    keep = []
    for f in bm.faces:
        c = f.calc_center_median()
        n = names[f.material_index]
        if n in ("M_Glass", "M_GlassTint", "M_Underbody", "M_HeadLamp", "M_TailLamp", "M_Grille"):
            continue
        if c.z < 0.45 or c.y < cab0 - 0.02 or c.y > cab1 - 0.04:
            continue
        keep.append(f)
    bmesh.ops.delete(bm, geom=[f for f in bm.faces if f not in set(keep)], context="FACES")
    bmesh.ops.reverse_faces(bm, faces=list(bm.faces))
    bm.normal_update()
    for v in bm.verts:
        v.co -= v.normal * -0.04  # normals now point in: move the shell 4 cm inwards
    for f in bm.faces:
        f.material_index = 0
    me = bpy.data.meshes.new("Interior_LOD0")
    V.set_slots(me, ["M_Interior"])
    bm.to_mesh(me)
    bm.free()
    ob = V.new_object("Interior_LOD0", me)
    V.subdivide(ob, 1)
    V.drop_arch_faces(ob, sp)
    mb = MeshBuilder()
    hw = max(st[5] for st in sts) - 0.06
    cowl = sts[sp["cowl"]]
    belt = cowl[2]
    floor_z = 0.36
    end_f = (sts[sp["deck"]][0] if sp.get("deck") else sts[-1][0] - 0.1) - L / 2
    mb.box((0, (cowl[0] - L / 2 + end_f) / 2, floor_z), (2 * hw, end_f - (cowl[0] - L / 2), 0.02), "M_Interior")
    # firewall + dashboard
    y_dash = cowl[0] - L / 2 + 0.22
    mb.box((0, cowl[0] - L / 2 + 0.05, (floor_z + belt) / 2), (2 * hw, 0.04, belt - floor_z), "M_Interior")
    mb.rounded_box((0, y_dash, belt - 0.06), (2 * hw - 0.04, 0.42, 0.22), 0.05, "M_Interior", segs=2)
    mb.rounded_box((0, y_dash + 0.32, floor_z + 0.18), (0.22, 0.75, 0.24), 0.04, "M_Interior", segs=1)  # console
    # steering wheel on the left (Korea): +X is the car's left
    sw = Vector((0.37, y_dash + 0.34, belt + 0.02))
    sub = MeshBuilder()
    sub.torus((0, 0, 0), 0.185, 0.016, 24, 6, "M_TrimGloss")
    sub.box((0, 0, 0), (0.03, 0.33, 0.05), "M_TrimGloss")
    sub.cyl((0, 0, 0), (-0.25, 0, 0), 0.03, 8, "M_TrimGloss")
    mb.extend(sub, Matrix.Translation(sw) @ Matrix.Rotation(math.radians(-90), 4, "Z") @ Matrix.Rotation(math.radians(-62), 4, "Y"))
    # seats
    b_f = sts[sp["b0"]][0] - L / 2
    # the rear bench sits ahead of the C-pillar: its back must stay under the rear glass (it showed through a sedan's deck)
    for row_y, xs, width, bh in ((b_f - 0.05, (0.37, -0.37), 0.52, 0.64), (b_f + 0.62, (0.0,), 1.32, 0.56)):
        for x in xs:
            mb.rounded_box((x, row_y, floor_z + 0.18), (width, 0.52, 0.14), 0.05, "M_Interior", segs=2)
            back = MeshBuilder()
            back.rounded_box((0, 0, bh / 2), (width, 0.13, bh), 0.05, "M_Interior", segs=2)
            if width < 1:
                back.rounded_box((0, 0.01, 0.72), (0.26, 0.10, 0.17), 0.04, "M_Interior", segs=2)
            mb.extend(back, Matrix.Translation((x, row_y + 0.28, floor_z + 0.14)) @ Matrix.Rotation(math.radians(-14), 4, "X"))
    me2 = mb.to_mesh("seats")
    ob2 = V.new_object("seats", me2)
    V.join_into(ob, [ob2])
    V.smooth(ob.data, 50)
    return ob


def wheels(sp, root, front_r=None):
    L = sp["L"]
    out = {}
    for ai, ax in enumerate(sp["axles"]):
        y = ax - L / 2
        rear = ai == 1
        r = sp.get("rear_tyre_r", sp["tyre_r"]) if rear else sp["tyre_r"]
        w = sp.get("rear_tyre_w", sp["tyre_w"]) if rear else sp["tyre_w"]
        dual = rear and sp.get("rear_dual", False)
        style = sp.get("wheel_style", "alloy5")
        for s, side in ((1, "L"), (-1, "R")):
            name = f"Wheel_{'R' if rear else 'F'}{side}"
            x = s * sp["track"]
            piv = V.new_empty(name, parent=root, loc=(x, y, r))
            for lod in (0, 1, 2):
                mb = V.make_wheel(r, w, sp["rim_r"] if not rear else sp.get("rear_rim_r", sp["rim_r"]), lod, style=style, dual=dual)
                me = mb.to_mesh(f"{name}_LOD{lod}", smooth_angle=45)
                if s < 0:
                    me.transform(Matrix.Rotation(math.pi, 4, "Z"))
                ob = V.new_object(f"{name}_LOD{lod}", me, parent=piv)
            out[name] = piv
    return out


def build_car(sp):
    reset()
    textured_materials(sp["name"])
    root = V.new_empty(sp["name"])
    cage = build_cage(sp, "cage")
    bodies = []
    for lod in (0, 1, 2):
        b = body_lod(sp, cage, lod)
        ex = car_extras(sp, b, lod)
        if ex.f:
            eo = V.new_object("extras", ex.to_mesh("extras", smooth_angle=45))
            V.join_into(b, [eo])
        b.parent = root
        bodies.append(b)
    inn = interior(sp, cage)
    inn.parent = root
    bpy.data.objects.remove(cage)
    wheels(sp, root)
    V.merge_wheels_into_lods(root)
    return root


# ------------------------------------------------------------------------------------------------ review + export

def review(root, outdir, views=None, res=900):
    """EEVEE renders in a city HDRI (looks like the game's car paint) from several angles."""
    sc = bpy.context.scene
    sc.render.engine = "BLENDER_EEVEE"
    sc.render.resolution_x = res
    sc.render.resolution_y = int(res * 0.62)
    sc.view_settings.view_transform = "AgX"
    w = bpy.data.worlds.get("rev") or bpy.data.worlds.new("rev")
    sc.world = w
    nt = w.node_tree
    nt.nodes.clear()
    env = nt.nodes.new("ShaderNodeTexEnvironment")
    hdri = os.path.join(os.path.dirname(bpy.app.binary_path), "5.2", "datafiles", "studiolights", "world", "city.exr")
    env.image = bpy.data.images.load(hdri, check_existing=True)
    bg = nt.nodes.new("ShaderNodeBackground")
    bg.inputs[1].default_value = 1.2
    out = nt.nodes.new("ShaderNodeOutputWorld")
    nt.links.new(env.outputs[0], bg.inputs[0])
    nt.links.new(bg.outputs[0], out.inputs[0])
    # ground
    if not bpy.data.objects.get("ground"):
        mb = MeshBuilder()
        q = [mb.vert(p) for p in ((-30, -30, 0), (30, -30, 0), (30, 30, 0), (-30, 30, 0))]
        mb.face(q, "M_Ground")
        g = V.new_object("ground", mb.to_mesh("ground"))
        gm = g.data.materials[0]
        b = next(n for n in gm.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
        b.inputs["Base Color"].default_value = (0.08, 0.08, 0.085, 1)
        b.inputs["Roughness"].default_value = 0.8
    if not bpy.data.objects.get("sun"):
        sun = bpy.data.objects.new("sun", bpy.data.lights.new("sun", "SUN"))
        sun.data.energy = 3.5
        sun.data.angle = 0.05
        sun.rotation_euler = (math.radians(40), 0, math.radians(35))
        sc.collection.objects.link(sun)
    cam = bpy.data.objects.get("cam") or bpy.data.objects.new("cam", bpy.data.cameras.new("cam"))
    if cam.name not in sc.collection.objects:
        sc.collection.objects.link(cam)
    sc.camera = cam
    # show LOD0 only for the main views
    obs = [o for o in root.children_recursive if o.type == "MESH"]
    bpy.context.view_layer.update()
    pts = [o.matrix_world @ Vector(c) for o in obs if o.name.endswith("LOD0") for c in o.bound_box]
    lo = Vector((min(p.x for p in pts), min(p.y for p in pts), min(p.z for p in pts)))
    hi = Vector((max(p.x for p in pts), max(p.y for p in pts), max(p.z for p in pts)))
    ctr = (lo + hi) / 2
    size = (hi - lo).length
    views = views or {"front34": (-0.9, -1.25, 0.42), "rear34": (0.95, 1.2, 0.5), "side": (1.6, 0.0, 0.18),
                      "front": (0.0, -1.8, 0.25), "top": (0.3, 0.4, 1.6), "low": (-1.1, -0.9, 0.08)}
    files = []
    for lodn in (0, 1, 2):
        for o in obs:
            o.hide_render = not o.name.endswith(f"LOD{lodn}")
        for vn, d in views.items():
            if lodn > 0 and vn not in ("front34", "rear34"):
                continue
            dist = size * (1.15 if lodn == 0 else 1.6)
            cam.location = ctr + Vector(d).normalized() * dist
            cam.rotation_euler = (ctr - cam.location).to_track_quat("-Z", "Y").to_euler()
            cam.data.lens = 50
            sc.render.filepath = os.path.join(outdir, f"{root.name}_LOD{lodn}_{vn}.png")
            bpy.ops.render.render(write_still=True)
            files.append(sc.render.filepath)
    for o in obs:
        o.hide_render = False
    return files


def qa(root):
    sys.path.insert(0, os.path.join(SKILLS, "blender-asset-qa", "scripts"))
    import qa_check
    res = {}
    for lodn in (0, 1, 2):
        names = [o.name for o in root.children_recursive if o.type == "MESH" and o.name.endswith(f"LOD{lodn}")]
        if not names:
            continue  # bikes and the scooter stop at LOD1 (an empty list would check every object together)
        try:
            r = qa_check.run(objects=names, profile="render", eps=0.0005, tol=0.004)
            res[lodn] = {"pass": r.get("pass"), "errors": r.get("errors", [])[:8], "warnings": r.get("warnings", [])[:8]}
        except Exception as e:  # the report goes to the log; it never blocks the export
            res[lodn] = {"error": str(e)}
    return res


def export(root, outdir):
    sys.path.insert(0, os.path.join(SKILLS, "blender-export-pipelines", "scripts"))
    import export_asset
    path = os.path.join(outdir, root.name + ".fbx")
    for o in bpy.data.objects:
        o.select_set(False)
    # Apply Transform (bake_space_transform) rotates child meshes of empties wrongly (the wheels left their pivots in a
    # round-trip check), so the axis conversion stays in the file and Unity bakes it (ModelImporter.bakeAxisConversion).
    r = export_asset.run(preset="unity", objects=[root.name], out=path, no_anim=True, set=["bake_space_transform=false"])
    return path, r


def stats(root):
    out = {}
    for o in root.children_recursive:
        if o.type == "MESH":
            out[o.name] = V.tri_count(o)
    tot = {l: sum(t for n, t in out.items() if n.endswith(f"LOD{l}")) for l in (0, 1, 2)}
    return tot


BUILDERS = {}


def register(name):
    def deco(fn):
        BUILDERS[name] = fn
        return fn
    return deco


@register("Sedan")
def _sedan():
    return build_car(S.SEDAN)


@register("Suv")
def _suv():
    return build_car(S.SUV)


@register("Hatch")
def _hatch():
    return build_car(S.HATCH)


def main():
    import json
    try:
        import build_more  # trucks, the bus, bicycles and the scooter (registers more builders)
        build_more.register_all(register, globals())
    except ImportError as e:
        print("@@JSON@@", json.dumps({"note": f"build_more not loaded: {e}"}))
    names = OPT["only"] or list(BUILDERS)
    for n in names:
        root = BUILDERS[n]()
        info = {"model": n, "tris": stats(root)}
        if OPT["review"]:
            os.makedirs(OPT["review"], exist_ok=True)
            info["review"] = review(root, OPT["review"])
            info["qa"] = qa(root)
        if OPT["export"] and OPT["out"]:
            p, r = export(root, OPT["out"])
            info["fbx"] = p
            info["fbx_bytes"] = os.path.getsize(p) if os.path.exists(p) else 0
        print("@@JSON@@", json.dumps(info))


if __name__ == "__main__":
    main()

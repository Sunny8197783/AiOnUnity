"""
Prepares Poly Haven (CC0) props for the levels' realism pass: picks the clean variant, assembles kits, decimates to
the game budget, puts the origin at the bottom centre with the front facing Blender -Y (Unity +Z after glTF), and
exports one .glb per prop with a node per LOD (<name>_lod0, <name>_lod1) that share materials and 1K JPEG textures.

Run headless (Blender 5.2):
  blender -b --factory-startup --python-exit-code 1 -P Tools/props/prep_polyhaven.py -- <raw_dir> <out_dir> [recipe ...]
<raw_dir> holds one folder per Poly Haven id with the 1k glTF from dl.polyhaven.org (see Tools/props/README.md).
"""
import bpy, bmesh, sys, os, math, json, mathutils

# name -> recipe. keep: object names imported from the glTF; budget: triangles per LOD (one entry = a single LOD).
RECIPES = {
    # Outdoor split-AC condenser: the clean unit without its drain hose (a hanging hose on 400 units reads as noise).
    # Four hundred of these line the villas, so it gets a far LOD without the screws, cable ties and pipe nuts.
    "ac_unit": dict(src="exterior_aircon_unit", keep=["exterior_aircon_unit"], budget=(2400, 1200), drop_low_islands=0.02,
                    lod1_drop_small=0.03),
    # Above-ground fire hydrant: body and caps; the chain (14k tris of links) goes, it cannot survive decimation.
    "hydrant": dict(src="fire_hydrant", keep=["fire_hydrant", "fire_hydrant_cap_01", "fire_hydrant_cap_02", "fire_hydrant_cap_03"],
                    budget=(3500,)),
    # Park bench without arms: the kit's timber seat and back between two cast end legs (see assemble_bench).
    "bench": dict(src="modular_street_seating", keep=["crossbar", "legs_single", "back_support_r", "back_support_l", "seat", "seat_back"],
                  budget=(4200,), assemble="bench"),
    # Lidded metal park bin: the clean can with its lid put back on (the source shows the lid leaning beside it).
    "bin": dict(src="metal_trash_can", keep=["metal_trash_can", "metal_trash_can_lid", "metal_trash_can_handle_left",
                "metal_trash_can_handle_right"], budget=(2800,), assemble="bin"),
}


def log(*a):
    print("[prep]", *a, flush=True)


def tris(ob):
    return sum(len(p.vertices) - 2 for p in ob.data.polygons)


def world_bounds(obs):
    vs = [ob.matrix_world @ v.co for ob in obs for v in ob.data.vertices]
    lo = mathutils.Vector([min(v[i] for v in vs) for i in range(3)])
    hi = mathutils.Vector([max(v[i] for v in vs) for i in range(3)])
    return lo, hi


def import_src(raw, src):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    d = os.path.join(raw, src)
    gl = [f for f in os.listdir(d) if f.endswith(".gltf")][0]
    bpy.ops.import_scene.gltf(filepath=os.path.join(d, gl))


def apply_all(ob):
    if ob.data.users > 1:
        ob.data = ob.data.copy()
    ob.data.transform(ob.matrix_world)
    ob.parent = None
    ob.matrix_world = mathutils.Matrix.Identity(4)


def shift(ob, dx=0.0, dy=0.0, dz=0.0):
    ob.data.transform(mathutils.Matrix.Translation((dx, dy, dz)))


def place_x(o, x):
    lo, hi = world_bounds([o])
    shift(o, dx=x - (lo.x + hi.x) / 2)


def squeeze_x(o, length):
    lo, hi = world_bounds([o])
    c = (lo.x + hi.x) / 2
    o.data.transform(mathutils.Matrix.Translation((-c, 0, 0)))
    o.data.transform(mathutils.Matrix.Diagonal((length / (hi.x - lo.x), 1, 1, 1)))


def assemble_bench(obs):
    # A 1.75 m bench: the seat and back slats shortened about their centre to 1.6 m, the kit's single cast leg under
    # each end (the second one mirrored), the back uprights at the back slats' ends, the crossbar between the legs.
    by = {o.name: o for o in obs}
    seat_len = 1.6
    squeeze_x(by["seat"], seat_len)
    squeeze_x(by["seat_back"], seat_len - 0.1)
    leg = by["legs_single"]
    leg2 = leg.copy()
    leg2.data = leg.data.copy()
    leg2.name = "legs_single_b"
    bpy.context.scene.collection.objects.link(leg2)
    obs.append(leg2)
    inset = seat_len / 2 - 0.16
    place_x(leg, -inset)
    leg2.data.transform(mathutils.Matrix.Diagonal((-1, 1, 1, 1)))
    leg2.data.flip_normals()
    place_x(leg2, inset)
    # the legs' top brackets are flush with the seat's top: drop them 8 mm so the slats do not z-fight with them
    shift(leg, dz=-0.008)
    shift(leg2, dz=-0.008)
    blo, bhi = world_bounds([by["seat_back"]])
    for n, side in (("back_support_r", -1), ("back_support_l", 1)):
        o = by[n]
        lo, hi = world_bounds([o])
        w = hi.x - lo.x
        place_x(o, (blo.x - w / 2 - 0.003) if side < 0 else (bhi.x + w / 2 + 0.003))
    cb = by["crossbar"]
    squeeze_x(cb, 2 * inset)
    place_x(cb, 0.0)


def pca_normal(ob):
    import numpy as np
    v = np.array([vv.co[:] for vv in ob.data.vertices])
    c = v.mean(0)
    w, e = np.linalg.eigh(np.cov((v - c).T))
    return mathutils.Vector(e[:, 0]), mathutils.Vector(c)


def assemble_bin(obs):
    by = {o.name: o for o in obs}
    can, lid = by["metal_trash_can"], by["metal_trash_can_lid"]
    clo, chi = world_bounds([can])
    # The lid leans beside the can: turn its disc normal (the least spread of its vertices) to +z.
    n, c = pca_normal(lid)
    rot = n.rotation_difference(mathutils.Vector((0, 0, 1))).to_matrix().to_4x4()
    lid.data.transform(mathutils.Matrix.Translation(c) @ rot @ mathutils.Matrix.Translation(-c))
    # The dish rim carries most of the vertices; the handle side has few. Rim down, handle up.
    zs = [v.co.z for v in lid.data.vertices]
    llo, lhi = world_bounds([lid])
    span = lhi.z - llo.z
    upper = sum(1 for z in zs if z > lhi.z - span * 0.25)
    lower = sum(1 for z in zs if z < llo.z + span * 0.25)
    if upper > lower:
        lid.data.transform(mathutils.Matrix.Translation(c) @ mathutils.Matrix.Rotation(math.pi, 4, "X")
                           @ mathutils.Matrix.Translation(-c))
    llo, lhi = world_bounds([lid])
    cx, cy = (clo.x + chi.x) / 2, (clo.y + chi.y) / 2
    shift(lid, dx=cx - (llo.x + lhi.x) / 2, dy=cy - (llo.y + lhi.y) / 2, dz=chi.z - 0.035 - llo.z)


def _islands(bm):
    bm.verts.ensure_lookup_table()
    seen, islands = set(), []
    for v in bm.verts:
        if v.index in seen:
            continue
        stack, isl = [v], []
        seen.add(v.index)
        while stack:
            x = stack.pop()
            isl.append(x)
            for e in x.link_edges:
                y = e.other_vert(x)
                if y.index not in seen:
                    seen.add(y.index)
                    stack.append(y)
        islands.append(isl)
    return islands


def _extent(isl):
    return max(max(v.co[k] for v in isl) - min(v.co[k] for v in isl) for k in range(3))


def drop_low_islands(ob, below):
    # Removes loose parts that hang below the body's floor (the AC's drain hose and its end cap).
    bm = bmesh.new()
    bm.from_mesh(ob.data)
    islands = _islands(bm)
    zmin = [min(v.co.z for v in i) for i in islands]
    zmax = [max(v.co.z for v in i) for i in islands]
    # the floor is the lowest part that is wide (the mounting bracket); the hose is long but narrow
    wide = [a for a, i in zip(zmin, islands)
            if max(max(v.co[k] for v in i) - min(v.co[k] for v in i) for k in range(2)) > 0.15]
    floor = min(wide)
    gone = [i for i, (a, b) in enumerate(zip(zmin, zmax)) if a < floor - below and b < floor + 0.35]
    bmesh.ops.delete(bm, geom=[v for i in gone for v in islands[i]], context="VERTS")
    bm.to_mesh(ob.data)
    bm.free()
    log(ob.name, "dropped low islands", len(gone), "of", len(islands))


def drop_small_islands(ob, size):
    # Screws, nuts and cable ties: invisible beyond a few metres, yet a large share of the far LOD's triangles.
    bm = bmesh.new()
    bm.from_mesh(ob.data)
    islands = _islands(bm)
    gone = [i for i in islands if _extent(i) < size]
    bmesh.ops.delete(bm, geom=[v for i in gone for v in i], context="VERTS")
    bm.to_mesh(ob.data)
    bm.free()
    log(ob.name, "dropped small islands", len(gone))


def decimate_to(ob, target):
    # Collapse in halving steps: one deep collapse flings vertices of thin parts (the AC's grille) far away.
    lo0, hi0 = world_bounds([ob])
    while tris(ob) > target * 1.02:
        t0 = tris(ob)
        m = ob.modifiers.new("dec", "DECIMATE")
        m.decimate_type = "COLLAPSE"
        m.ratio = max(target / t0, 0.5)
        m.use_collapse_triangulate = True
        with bpy.context.temp_override(object=ob, active_object=ob, selected_objects=[ob], selected_editable_objects=[ob]):
            r = bpy.ops.object.modifier_apply(modifier=m.name)
        assert r == {"FINISHED"}, r
        if tris(ob) > t0 * 0.97:
            break  # the collapse cannot go further without tearing the UV islands
    lo, hi = world_bounds([ob])
    grow = max((hi - lo)[i] - (hi0 - lo0)[i] for i in range(3))
    assert grow < 0.05, f"{ob.name}: decimation moved vertices out of the bounds by {grow:.3f} m"


def export(obs, path):
    for o in bpy.context.scene.objects:
        o.select_set(o in obs)
    bpy.context.view_layer.objects.active = obs[0]
    r = bpy.ops.export_scene.gltf(filepath=path, export_format="GLB", use_selection=True, export_image_format="JPEG",
                                  export_jpeg_quality=88, export_yup=True, export_apply=True,
                                  export_normals=True, export_tangents=False, export_materials="EXPORT",
                                  export_animations=False)
    assert r == {"FINISHED"}, r


def run(raw, out, name):
    rc = RECIPES[name]
    import_src(raw, rc["src"])
    obs = [o for o in bpy.context.scene.objects if o.type == "MESH" and o.name in rc["keep"]]
    for o in list(bpy.context.scene.objects):
        if o not in obs:
            bpy.data.objects.remove(o, do_unlink=True)
    for o in obs:
        apply_all(o)
    if rc.get("assemble") == "bench":
        assemble_bench(obs)
    if rc.get("assemble") == "bin":
        assemble_bin(obs)
    if len(obs) > 1:
        with bpy.context.temp_override(object=obs[0], active_object=obs[0], selected_objects=obs, selected_editable_objects=obs):
            bpy.ops.object.join()
    ob = obs[0]
    ob.name = name
    ob.data.name = name
    if rc.get("drop_low_islands"):
        drop_low_islands(ob, rc["drop_low_islands"])
    bm = bmesh.new()
    bm.from_mesh(ob.data)
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-5)
    bm.to_mesh(ob.data)
    bm.free()
    lo, hi = world_bounds([ob])
    ob.data.transform(mathutils.Matrix.Translation((-(lo.x + hi.x) / 2, -(lo.y + hi.y) / 2, -lo.z)))
    info = {"name": name, "source": rc["src"], "source_tris": tris(ob)}
    # One .glb per prop with a node per LOD sharing the materials and textures; the Unity builder
    # (AiOn/Props/Build Realism Pass) makes the LODGroup from the node names.
    lods = []
    for lod, target in enumerate(rc["budget"]):
        lo_ob = ob.copy()
        lo_ob.data = ob.data.copy()
        lo_ob.name = f"{name}_lod{lod}"
        lo_ob.data.name = lo_ob.name
        bpy.context.scene.collection.objects.link(lo_ob)
        if lod > 0 and rc.get("lod1_drop_small"):
            drop_small_islands(lo_ob, rc["lod1_drop_small"])
        decimate_to(lo_ob, target)
        for p in lo_ob.data.polygons:
            p.use_smooth = True
        lo, hi = world_bounds([lo_ob])
        info[f"lod{lod}"] = {"tris": tris(lo_ob), "size": [round(hi.x - lo.x, 3), round(hi.y - lo.y, 3), round(hi.z - lo.z, 3)]}
        lods.append(lo_ob)
    bpy.data.objects.remove(ob, do_unlink=True)
    path = os.path.join(out, f"{name}.glb")
    export(lods, path)
    info["bytes"] = os.path.getsize(path)
    print("@@JSON@@" + json.dumps(info), flush=True)


if __name__ == "__main__":
    argv = sys.argv[sys.argv.index("--") + 1:]
    raw, out = argv[0], argv[1]
    os.makedirs(out, exist_ok=True)
    for n in (argv[2:] or list(RECIPES)):
        run(raw, out, n)

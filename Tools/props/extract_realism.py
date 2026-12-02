"""
Finds where the level models' primitive street props stand and writes the realism pass's placement table
(Assets/_AiOn/Resources/Props/Realism/realism_<level>.json) for Levels/Realism/LevelRealism.cs.

What it reads: the baked level model (Art/Levels/<level>.glb, the original's three.js scene) and its layout
(Data/Source/<level>-level.json). Each primitive kind lives in its own glTF mesh (one material each), so the table
names those meshes ("hide": material name, triangle count and Unity-space bounds, checked at run time before a mesh
is hidden) and gives one transform per replacement, worked out from the primitive's own geometry:
  ac_unit  outdoor condensers (box + two feet): centre, floor, facing = the side the feet stick out on
  hydrant  above-ground hydrants: centre, floor, facing = the side the outlet bulges to
  bench    park benches (five slats + two end slabs): centre, floor, facing = from the backrest to the seat
  bin      park bins: centre, floor; the one the original stood inside a bench is left out
Rooftop clutter (rooftop.py) is appended under "props" as well.

Coordinates in the table are Unity's (x, y, -z of the original) and yaw is degrees about +y with the model's front
on +z. Deterministic: same inputs, same file.

  python -I Tools/props/extract_realism.py town
"""
import json, math, os, sys
import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.normpath(os.path.join(HERE, "..", ".."))
sys.path.insert(0, HERE)
import glbtri  # noqa: E402

ART = os.path.join(ROOT, "Assets", "_AiOn", "Art", "Levels")
SRC = os.path.join(ROOT, "Assets", "_AiOn", "Data", "Source")
OUT = os.path.join(ROOT, "Assets", "_AiOn", "Resources", "Props", "Realism")

# Model facts (Tools/props/prep_polyhaven.py output, front on +z, origin at the bottom centre).
MODEL = {
    "ac_unit": {"width": 0.80},
    "hydrant": {"height": 0.80},
    "bench": {"length": 1.766},
    "bin": {"diameter": 0.555, "height": 0.986},
}


def r3(v):
    return [round(float(x), 3) for x in v]


def unity(p):
    return np.array([p[0], p[1], -p[2]])


def yaw_of(dx, dz_three):
    """Yaw (deg) that turns the model's +z front to the original-frame direction (dx, dz)."""
    ux, uz = dx, -dz_three
    return round(math.degrees(math.atan2(ux, uz)) % 360.0, 2)


def components(V, I):
    key = np.round(V, 3)
    _, inv = np.unique(key, axis=0, return_inverse=True)
    inv = inv.ravel()
    parent = np.arange(inv.max() + 1)

    def find(x):
        r = x
        while parent[r] != r:
            r = parent[r]
        while parent[x] != r:
            parent[x], x = r, parent[x]
        return r

    for a, b, c in inv[I]:
        for u, v in ((a, b), (a, c)):
            ru, rv = find(u), find(v)
            if ru != rv:
                parent[ru] = rv
    groups = {}
    for ti, (a, _, _) in enumerate(inv[I]):
        groups.setdefault(find(a), []).append(ti)
    return [np.array(g) for g in groups.values()]


def hide_entry(kind, t, parent=None):
    P = t["V"][t["I"]].reshape(-1, 3)
    lo, hi = P.min(0), P.max(0)
    c = unity((lo + hi) / 2)
    size = hi - lo
    h = {"kind": kind, "material": t["mat"], "triangles": int(len(t["I"])), "center": r3(c), "size": r3(size)}
    if parent:
        h["parent"] = parent  # the runtime also looks among inactive renderers (the state may hide the node first)
    return h


def strike_villa_acs(T, layout):
    """The strike villa's two wall units: the villa shows until the strike ('strike': 'hit' hides it), so its units are
    swapped like the others but parented under the villa's node."""
    sv = [t for t in T if t["mat"] == "m~m17" and any(p.startswith("strikeVilla") for p in t["path"])]
    assert len(sv) == 1, f"strike villa trim meshes: {len(sv)}"
    t = sv[0]
    node = next(p for p in t["path"] if p.startswith("strikeVilla"))
    _, rows = wall_acs(T, layout, t=t, parent=node)
    return t, node, rows


def find_mesh(T, mat, top=None, tris=None):
    out = [t for t in T if t["mat"] == mat and (top is None or (len(t["path"]) > 1 and t["path"][1].startswith(top)))
           and (tris is None or len(t["I"]) == tris)]
    assert len(out) == 1, f"{mat} {top} {tris}: {len(out)} meshes"
    return out[0]


def building_solids(layout):
    return [s for s in layout["solids"] if s["y1"] - s["y0"] > 3.0 and (s["x1"] - s["x0"]) * (s["z1"] - s["z0"]) > 20]


def wall_side(solids, ctr, w, depth_axis, gap=0.25):
    """+1 / -1: a building wall stands within `gap` of the box on that side of its depth axis (and not the other);
    0 when neither or both sides have one."""
    def inside(x, y, z):
        return any(s["x0"] <= x <= s["x1"] and s["z0"] <= z <= s["z1"] and s["y0"] <= y <= s["y1"] for s in solids)
    probes = []
    for sgn in (-1, 1):
        q = ctr.copy()
        q[depth_axis] += sgn * (w[depth_axis] / 2 + gap)
        probes.append(inside(q[0], ctr[1], q[2]))
    if probes[0] and not probes[1]:
        return -1
    if probes[1] and not probes[0]:
        return 1
    return 0


def ac_units(T, layout=None):
    t = find_mesh(T, "m~m124", "props")
    solids = building_solids(layout) if layout else []
    flipped = 0
    V, I = t["V"], t["I"]
    comps = components(V, I)
    boxes = []
    for c in comps:
        P = V[I[c]].reshape(-1, 3)
        boxes.append((P.min(0), P.max(0)))
    bodies = [b for b in boxes if sorted(b[1] - b[0])[1] > 0.2]
    feet = [b for b in boxes if sorted(b[1] - b[0])[1] <= 0.2]
    out = []
    for lo, hi in bodies:
        w = hi - lo
        width_axis = 0 if w[0] >= w[2] else 2
        depth_axis = 2 - width_axis
        c = (lo + hi) / 2
        floor = lo[1]
        mine = [f for f in feet if np.all(f[0][[0, 2]] > lo[[0, 2]] - 0.15) and np.all(f[1][[0, 2]] < hi[[0, 2]] + 0.15)
                and f[0][1] < lo[1] + 0.1]
        sign = 0
        for flo, fhi in mine:
            floor = min(floor, flo[1])
            out_neg = lo[depth_axis] - flo[depth_axis]
            out_pos = fhi[depth_axis] - hi[depth_axis]
            sign += 1 if out_pos > out_neg + 0.01 else -1 if out_neg > out_pos + 0.01 else 0
        if sign == 0:
            sign = -1  # the feet always stick out in front in the original; keep its convention when they are flush
        # A unit against a building wall has its back (the coil grille) to the wall and its fan to the street, whatever
        # way the original's feet point (it drew some balcony units with the feet toward the wall).
        wall = wall_side(solids, (lo + hi) / 2, w, depth_axis) if solids else 0
        if wall != 0 and np.sign(sign) == wall:
            sign = -wall
            flipped += 1
        d = [0.0, 0.0]
        d[0 if depth_axis == 0 else 1] = float(np.sign(sign))
        scale = float(np.clip(w[width_axis] / MODEL["ac_unit"]["width"], 0.85, 1.2))
        p = unity([c[0], floor, c[2]])
        row = r3(p) + [yaw_of(d[0], d[1]), round(scale, 3)]
        # The original stacks some units twice in the same spot (two lots drew the same wall); one is enough.
        if not any(abs(row[0] - o[0]) < 0.05 and abs(row[1] - o[1]) < 0.05 and abs(row[2] - o[2]) < 0.05 for o in out):
            out.append(row)
    print("ground/ledge ACs", len(out), "turned away from a wall", flipped)
    return t, out


def wall_acs(T, layout, t=None, parent=None):
    """Wall-mounted condensers (bare boxes in the villas' trim mesh) and the six big rooftop units sharing that mesh.
    With `t` and `parent`: the same for another trim mesh whose level node a story state can hide (the strike villa's
    two units); each row then names that node so the runtime parents the model under it and it hides with the villa."""
    if t is None:
        t = find_mesh(T, "m~m17", "buildings", tris=3096)
    V, I = t["V"], t["I"]
    solids = [s for s in layout["solids"] if s["y1"] - s["y0"] > 3.0 and (s["x1"] - s["x0"]) * (s["z1"] - s["z0"]) > 20]

    def inside(x, y, z):
        return any(s["x0"] <= x <= s["x1"] and s["z0"] <= z <= s["z1"] and s["y0"] <= y <= s["y1"] for s in solids)

    out, unknown = [], 0
    for c in components(V, I):
        P = V[I[c]].reshape(-1, 3)
        lo, hi = P.min(0), P.max(0)
        w = hi - lo
        width_axis = 0 if w[0] >= w[2] else 2
        depth_axis = 2 - width_axis
        ctr = (lo + hi) / 2
        big = w[width_axis] > 1.2
        scale = w[width_axis] / MODEL["ac_unit"]["width"]
        # the wall is on the side where a building solid starts within 0.4 m; the unit faces away from it
        probes = []
        for sgn in (-1, 1):
            q = ctr.copy()
            q[depth_axis] += sgn * (w[depth_axis] / 2 + 0.25)
            probes.append(inside(q[0], ctr[1], q[2]))
        if probes[0] and not probes[1]:
            sign = 1
        elif probes[1] and not probes[0]:
            sign = -1
        else:
            unknown += 1
            sign = -1 if ctr[depth_axis] > 0 else 1  # face the town's centre
        d = [0.0, 0.0]
        d[0 if depth_axis == 0 else 1] = float(sign)
        # back flush with the wall: the model (0.374 deep incl. its pipes) is a little deeper than the box
        off = 0.0 if big else (0.374 * scale - w[depth_axis]) / 2
        ctr[depth_axis] += sign * off
        floor = lo[1] - (0.0 if big else 0.06)
        row = r3(unity([ctr[0], floor, ctr[2]])) + [yaw_of(d[0], d[1]), round(float(np.clip(scale, 0.85, 2.1)), 3)]
        out.append(row + [parent] if parent else row)
    print("wall ACs", parent or "", len(out), "facing guessed for", unknown)
    return t, out


def hydrants(T, layout):
    t = find_mesh(T, "m~m120", "props")
    P = t["V"][t["I"]].reshape(-1, 3)
    out = []
    for s in layout["solids"]:
        if not str(s.get("id", "")).startswith("hydrant"):
            continue
        m = (P[:, 0] > s["x0"]) & (P[:, 0] < s["x1"]) & (P[:, 2] > s["z0"]) & (P[:, 2] < s["z1"])
        Q = P[m]
        if len(Q) == 0:
            continue
        lo, hi = Q.min(0), Q.max(0)
        c = (lo + hi) / 2
        band = Q[(Q[:, 1] > lo[1] + 0.35 * (hi[1] - lo[1])) & (Q[:, 1] < lo[1] + 0.75 * (hi[1] - lo[1]))]
        d = band.mean(0) - c
        d = d[[0, 2]]
        if np.linalg.norm(d) < 1e-3:
            d = np.array([0.0, -np.sign(c[2]) or 1.0])  # face the main road (z = 0)
        # Outlets face the kerb; the original's bulge may point anywhere, so prefer the road side when ambiguous.
        road = np.array([0.0, -np.sign(c[2])])
        if abs(c[2]) < 12 and np.dot(d, road) < 0:
            d = road
        scale = float(np.clip((hi[1] - lo[1]) / MODEL["hydrant"]["height"], 0.9, 1.25))
        out.append(r3(unity([c[0], lo[1], c[2]])) + [yaw_of(d[0], d[1]), round(scale, 3)])
    return t, out


def benches(T):
    slats = find_mesh(T, "m~m90", "park")
    ends = find_mesh(T, "m~m20~m10~m5~m26~m5~m21", "park", tris=192)
    V, I = slats["V"], slats["I"]
    comps = components(V, I)
    pts = [V[I[c]].reshape(-1, 3) for c in comps]
    centres = [p.mean(0) for p in pts]
    # group slats into benches by proximity
    groups = []
    for i, c in enumerate(centres):
        for g in groups:
            if np.linalg.norm(centres[g[0]][[0, 2]] - c[[0, 2]]) < 1.2:
                g.append(i)
                break
        else:
            groups.append([i])
    EP = ends["V"][ends["I"]].reshape(-1, 3)
    out = []
    for g in groups:
        seat = np.concatenate([pts[i] for i in g if centres[i][1] < 0.6])
        back = np.concatenate([pts[i] for i in g if centres[i][1] >= 0.6])
        sc, bc = seat.mean(0), back.mean(0)
        d = (sc - bc)[[0, 2]]
        d /= np.linalg.norm(d)
        allp = np.concatenate([pts[i] for i in g])
        c = allp.mean(0)
        near = EP[np.linalg.norm(EP[:, [0, 2]] - c[[0, 2]], axis=1) < 1.5]
        floor = near[:, 1].min() if len(near) else 0.11
        # centre between the seat and the back like the model's origin (the bbox centre of seat + back)
        out.append(r3(unity([c[0], floor, c[2]])) + [yaw_of(d[0], d[1]), 1.0])
    return slats, ends, out


def bins(T, bench_rows):
    body = find_mesh(T, "m~m81", "park")
    lid = find_mesh(T, "m~m20~m10~m5~m26~m5~m21", "park", tris=224)
    V, I = body["V"], body["I"]
    out = []
    for c in components(V, I):
        P = V[I[c]].reshape(-1, 3)
        lo, hi = P.min(0), P.max(0)
        ctr = unity([(lo[0] + hi[0]) / 2, lo[1], (lo[2] + hi[2]) / 2])
        # The original stands one bin inside a bench (a slip in its park layout): a real bin there would cut through the
        # slats, and moving it would put it outside every collision box (walk-through). It goes; the bench stays.
        if any(np.linalg.norm((ctr - np.array(b[:3]))[[0, 2]]) < 0.9 for b in bench_rows):
            continue
        h = (hi[1] - lo[1]) + 0.06
        scale = round(float(np.clip(h / MODEL["bin"]["height"], 0.8, 1.1)), 3)
        yaw = (int(abs(ctr[0]) * 37 + abs(ctr[2]) * 91) % 360)  # handles turned a different way per bin, stable
        out.append(r3(ctr) + [float(yaw), scale])
    return body, lid, out


def main(level):
    glb = os.path.join(ART, f"{level}.glb")
    g, b = glbtri.load(glb)
    T = glbtri.tris(g, b)
    layout = json.load(open(os.path.join(SRC, f"{level}-level.json"), encoding="utf-8"))
    table = {"level": level, "version": 1, "hide": [], "props": {}}
    if level == "town":
        t, rows = ac_units(T, layout)
        table["hide"].append(hide_entry("ac_unit", t))
        table["props"]["ac_unit"] = rows
        t, rows = wall_acs(T, layout)
        table["hide"].append(hide_entry("ac_unit", t))
        table["props"]["ac_unit"] += rows
        t, node, rows = strike_villa_acs(T, layout)
        table["hide"].append(hide_entry("ac_unit", t, node))
        table["props"]["ac_unit"] += rows
        t, rows = hydrants(T, layout)
        table["hide"].append(hide_entry("hydrant", t))
        table["props"]["hydrant"] = rows
        s, e, rows = benches(T)
        table["hide"] += [hide_entry("bench", s), hide_entry("bench", e)]
        table["props"]["bench"] = rows
        bo, li, rows = bins(T, table["props"]["bench"])
        table["hide"] += [hide_entry("bin", bo), hide_entry("bin", li)]
        table["props"]["bin"] = rows
    try:
        import rooftop
        rooftop.add(level, T, layout, table)
    except ImportError:
        pass
    os.makedirs(OUT, exist_ok=True)
    path = os.path.join(OUT, f"realism_{level}.json")
    with open(path, "w", encoding="utf-8", newline="\n") as f:
        f.write("{\n")
        f.write(f'  "level": "{level}",\n  "version": 1,\n  "hide": [\n')
        f.write(",\n".join("    " + json.dumps(h) for h in table["hide"]))
        f.write("\n  ],\n  \"props\": {\n")
        kinds = list(table["props"])
        for k_i, k in enumerate(kinds):
            f.write(f'    "{k}": [\n')
            f.write(",\n".join("      " + json.dumps(r) for r in table["props"][k]))
            f.write("\n    ]" + ("," if k_i < len(kinds) - 1 else "") + "\n")
        f.write("  }\n}\n")
    print(path, {k: len(v) for k, v in table["props"].items()})


if __name__ == "__main__":
    for lv in sys.argv[1:] or ["town"]:
        main(lv)

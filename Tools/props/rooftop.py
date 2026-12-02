"""
Rooftop clutter for the realism pass (called by extract_realism.py): finds the town's flat roofs in the level model
and scatters what Korean roofs carry: a stainless water tank and a TV aerial on the villas, a 장독대 (onggi jars) and a
drying rack on some of them, vent pipes everywhere,
condensers on the villas and rows of big ones on the commercial blocks. Seen from the aerial shots (opening,
time-lapse, ending montage) the flat green and grey slabs read as cardboard without them.

Roofs: the up-facing faces of the building meshes above 3 m (the green waterproof coat wins over the grey slab under
it), at least 4 m on a side and solid (not a parapet's top rim). The model's own rooftop things (stair houses, FRP
tanks, parapets) are rasterised into a 0.4 m occupancy grid per roof so nothing new stands in them, and nothing goes
within 0.7 m of the roof's edge. Seeded from each roof's position: the same model gives the same roofs.
"""
import math
import numpy as np

from extract_realism import components, unity, r3, yaw_of

CELL = 0.4
EDGE = 0.7
# footprint (x, z) in metres at yaw 0 and the clearance kept around it
FOOT = {"water_tank": (1.3, 1.9), "antenna": (1.9, 1.9), "roof_vent": (0.4, 0.4), "ac_unit": (0.95, 1.0),
        "jar_cluster": (1.8, 1.4), "drying_rack": (1.9, 1.1)}
# the everyday side of a Korean villa roof: a 장독대 against the parapet, a drying rack in the sun
LIFE = ("jar_cluster", "drying_rack")


class Roof:
    def __init__(self, lo, hi, y, kind):
        self.lo, self.hi, self.y, self.kind = lo, hi, y, kind
        self.nx = max(1, int((hi[0] - lo[0]) / CELL))
        self.nz = max(1, int((hi[2] - lo[2]) / CELL))
        self.busy = np.zeros((self.nx, self.nz), bool)
        e = int(EDGE / CELL)
        self.busy[:e, :] = self.busy[-e:, :] = True
        self.busy[:, :e] = self.busy[:, -e:] = True

    def cell(self, x, z):
        return int((x - self.lo[0]) / CELL), int((z - self.lo[2]) / CELL)

    def mark(self, x0, x1, z0, z1):
        i0, k0 = self.cell(x0, z0)
        i1, k1 = self.cell(x1, z1)
        i0, k0 = max(i0, 0), max(k0, 0)
        i1, k1 = min(i1, self.nx - 1), min(k1, self.nz - 1)
        if i0 <= i1 and k0 <= k1:
            self.busy[i0:i1 + 1, k0:k1 + 1] = True

    def free(self, x0, x1, z0, z1):
        i0, k0 = self.cell(x0, z0)
        i1, k1 = self.cell(x1, z1)
        if i0 < 0 or k0 < 0 or i1 >= self.nx or k1 >= self.nz:
            return False
        return not self.busy[i0:i1 + 1, k0:k1 + 1].any()


def find_roofs(T):
    cands = []
    for t in T:
        path = t["path"]
        if len(path) < 2 or not path[1].startswith("buildings") or any("strikeVilla" in p for p in path):
            continue
        P = t["V"][t["I"]]
        n = np.cross(P[:, 1] - P[:, 0], P[:, 2] - P[:, 0])
        a = np.linalg.norm(n, axis=1) / 2
        ny = n[:, 1] / np.maximum(2 * a, 1e-9)
        up = np.where((ny > 0.98) & (P[:, :, 1].min(1) > 3))[0]
        if len(up) == 0:
            continue
        for c in components(t["V"], t["I"][up]):
            Q = P[up][c].reshape(-1, 3)
            lo, hi = Q.min(0), Q.max(0)
            s = hi - lo
            area = a[up][c].sum()
            if min(s[0], s[2]) < 4 or area < 0.7 * s[0] * s[2]:
                continue  # small, or a parapet's rim
            if abs((lo[0] + hi[0]) / 2) > 135 or abs((lo[2] + hi[2]) / 2) > 120:
                continue  # the backdrop city beyond the play area
            cands.append((lo, hi, float(lo[1]), t["mat"], area))
    # the green coat (inset 0.2 m, 2 cm higher) wins over the slab under it
    roofs = []
    for lo, hi, y, mat, area in sorted(cands, key=lambda r: -r[2]):
        if any(abs(r.y - y) < 0.15 and lo[0] >= r.lo[0] - 0.5 and hi[0] <= r.hi[0] + 0.5 and lo[2] >= r.lo[2] - 0.5
               and hi[2] <= r.hi[2] + 0.5 for r in roofs) or any(abs(r.y - y) < 0.15 and r.lo[0] >= lo[0] - 0.5 and
                                                                 r.hi[0] <= hi[0] + 0.5 and r.lo[2] >= lo[2] - 0.5 and r.hi[2] <= hi[2] + 0.5 for r in roofs):
            continue
        kind = "tower" if y > 30 else "block" if area > 550 else "villa"
        roofs.append(Roof(lo, hi, y, kind))
    return roofs


def rasterise(roofs, T):
    for t in T:
        P = t["V"][t["I"]]
        tlo, thi = P.min(1), P.max(1)
        for r in roofs:
            m = (thi[:, 1] > r.y + 0.03) & (tlo[:, 1] < r.y + 6) & (thi[:, 0] > r.lo[0]) & (tlo[:, 0] < r.hi[0]) & \
                (thi[:, 2] > r.lo[2]) & (tlo[:, 2] < r.hi[2])
            for lo, hi in zip(tlo[m], thi[m]):
                r.mark(lo[0] - 0.15, hi[0] + 0.15, lo[2] - 0.15, hi[2] + 0.15)


def try_place(r, rng, kind, scale=1.0, tries=60, near_edge=False):
    fx, fz = FOOT[kind]
    for _ in range(tries):
        quarter = int(rng.integers(4))
        w, d = (fx, fz) if quarter % 2 == 0 else (fz, fx)
        w, d = w * scale, d * scale
        x = rng.uniform(r.lo[0] + EDGE + w / 2, r.hi[0] - EDGE - w / 2) if r.hi[0] - r.lo[0] > 2 * EDGE + w else None
        z = rng.uniform(r.lo[2] + EDGE + d / 2, r.hi[2] - EDGE - d / 2) if r.hi[2] - r.lo[2] > 2 * EDGE + d else None
        if x is None or z is None:
            return None
        if near_edge:  # condensers back onto a parapet
            side = int(rng.integers(4))
            gap = EDGE + 0.15
            if side == 0: z = r.lo[2] + gap + d / 2
            if side == 1: z = r.hi[2] - gap - d / 2
            if side == 2: x = r.lo[0] + gap + w / 2
            if side == 3: x = r.hi[0] - gap - w / 2
            quarter = [2, 0, 1, 3][side]  # face away from that parapet, into the roof
        if r.free(x - w / 2, x + w / 2, z - d / 2, z + d / 2):
            r.mark(x - w / 2, x + w / 2, z - d / 2, z + d / 2)
            dx, dz = [(0, -1), (1, 0), (0, 1), (-1, 0)][quarter]  # front in the original frame
            return r3(unity([x, r.y, z])) + [yaw_of(dx, dz), round(scale, 3)]
    return None


def ac_row(r, rng, count, scale):
    """Commercial condensers in a row along a parapet, all facing into the roof."""
    w = 0.95 * scale
    d = 1.0 * scale
    for _ in range(40):
        side = int(rng.integers(4))
        along_x = side < 2
        length = count * (w + 0.25 * scale)
        span = (r.hi[0] - r.lo[0]) if along_x else (r.hi[2] - r.lo[2])
        if span < length + 2 * EDGE + 1:
            count -= 1
            if count < 2:
                return []
            continue
        start = rng.uniform((r.lo[0] if along_x else r.lo[2]) + EDGE + 0.5, (r.hi[0] if along_x else r.hi[2]) - EDGE - 0.5 - length)
        gap = EDGE + 0.15
        fixed = [r.lo[2] + gap + d / 2, r.hi[2] - gap - d / 2, r.lo[0] + gap + d / 2, r.hi[0] - gap - d / 2][side]
        rows, boxes = [], []
        for i in range(count):
            c = start + (i + 0.5) * (w + 0.25 * scale)
            x, z = (c, fixed) if along_x else (fixed, c)
            bw, bd = (w, d) if along_x else (d, w)
            boxes.append((x - bw / 2, x + bw / 2, z - bd / 2, z + bd / 2))
            dx, dz = [(0, 1), (0, -1), (1, 0), (-1, 0)][side]
            rows.append(r3(unity([x, r.y, z])) + [yaw_of(dx, dz), round(scale, 3)])
        if all(r.free(*b) for b in boxes):
            for b in boxes:
                r.mark(*b)
            return rows
    return []


def add(level, T, layout, table):
    if level != "town":
        return
    roofs = find_roofs(T)
    rasterise(roofs, T)
    props = table["props"]
    for k in ("water_tank", "antenna", "roof_vent") + LIFE:
        props.setdefault(k, [])
    props.setdefault("ac_unit", [])
    counts = {"villa": 0, "block": 0, "tower": 0}
    for r in sorted(roofs, key=lambda r: (round(r.lo[0], 1), round(r.lo[2], 1))):
        seed = int(abs(r.lo[0] * 73.0 + r.lo[2] * 131.0 + r.y * 17.0)) % (2 ** 31)
        rng = np.random.default_rng(seed)
        counts[r.kind] += 1
        got = []
        if r.kind == "villa":
            if rng.random() < 0.7:
                got.append(("water_tank", try_place(r, rng, "water_tank")))
            if rng.random() < 0.55:
                got.append(("antenna", try_place(r, rng, "antenna")))
            for _ in range(int(rng.integers(0, 3))):
                got.append(("ac_unit", try_place(r, rng, "ac_unit", near_edge=True)))
            for _ in range(int(rng.integers(2, 5))):
                got.append(("roof_vent", try_place(r, rng, "roof_vent")))
        elif r.kind == "block":
            for row in ac_row(r, rng, int(rng.integers(4, 8)), 1.6):
                got.append(("ac_unit", row))
            for _ in range(int(rng.integers(4, 8))):
                got.append(("roof_vent", try_place(r, rng, "roof_vent", scale=1.4)))
        else:  # apartment towers: their FRP tanks and lift houses are modelled; aerials and vents
            for _ in range(2):
                got.append(("antenna", try_place(r, rng, "antenna")))
            for _ in range(int(rng.integers(4, 7))):
                got.append(("roof_vent", try_place(r, rng, "roof_vent")))
        if r.kind == "villa":
            # A second stream, so adding these left every earlier placement exactly where it was.
            life = np.random.default_rng(seed + 7919)
            if life.random() < 0.45:
                got.append(("jar_cluster", try_place(r, life, "jar_cluster", near_edge=True)))
            if life.random() < 0.35:
                got.append(("drying_rack", try_place(r, life, "drying_rack")))
        for kind, row in got:
            if row:
                props[kind].append(row)
    print("roofs", counts, {k: len(props[k]) for k in ("water_tank", "antenna", "roof_vent") + LIFE})

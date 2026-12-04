# GasValve.glb: a slice of a kitchen wall (1.10 m wide, 0.92 m high, no brand anywhere) with the whole gas line a
# household meets: the meter with its own shut-off on the supply pipe, the yellow pipe along the wall, the middle valve
# (중간밸브: a ball valve with a red lever) on the drop, a fuse cock under it, the hose, and a two-burner range on the
# counter. The wall face is Blender y = 0, everything stands out toward -Y (the viewer); the counter top is z = 0.04.
# The three valve handles are modelled OPEN (in line with the pipe) and turn 90 degrees about their stems.
import math

import bmesh
from mathutils import Vector

from ho_kit import box, catmull, cut, cyl, dome, lathe, node, obj, prism, rplate, text, tube, turned
from ho_print import Print

WX, WH = 0.552, 0.92                 # half width and height of the wall
CT = 0.040                           # counter top
PY, PR = -0.055, 0.0108              # pipe plane (y) and pipe radius (15A steel pipe)
XI, XO, XD = -0.445, -0.315, -0.110  # supply pipe, meter outlet riser, drop to the range
ZT = 0.840                           # the horizontal run
ZMAIN, ZMID, ZFC = 0.780, 0.560, 0.432
MX0, MX1, MZ0, MZ1 = -0.475, -0.285, 0.420, 0.640   # meter case
RX0, RX1, RYF, RYB, RZ0, RZ1 = -0.040, 0.520, -0.460, -0.060, 0.052, 0.132   # range body
KZ = 0.090                           # range knobs
BURNERS = ((0.100, -0.250), (0.380, -0.250))
Z = Vector((0, 0, 1))

LOOSE = []
LAYERS = [("Range<->RangePrint", "the legends and ticks round the two knobs: stickers 0.2 mm above the enamel front")]
FOCUS = ["MidValve", "FuseCock"]
FOCUS_MORE = [["Meter"], ["RangeKnob", "RangeKnob2", "RangePrint"]]   # more close-ups: the meter with its label, the knobs
POSES = [
    ("MidValveHandle", "euler", (0, 0, -90)), ("MainValveHandle", "euler", (0, 0, 90)),
    ("FuseCockHandle", "euler", (0, 0, 90)), ("RangeKnob", "euler", (0, 0, -90)),
]
QUARTER = "turn: rotate about local Z: 0 = open (in line with the pipe, pointing up), -90 or +90 = closed (across the pipe; -90 swings it to the viewer's left, +90 to the right)"
API = [
    ("GasValve", "", "root at the foot of the wall, middle (the wall is Unity XY, the room is toward +Z)", "static"),
    ("Wall", "GasValve", "wall slab; parent of Grout, Tiles, Counter, Pipe, Meter, MainValve, MidValve, FuseCock, Hose, Range", "static"),
    ("Pipe", "Wall", "yellow gas pipe with its elbows; parent of PipeClips", "static"),
    ("Meter", "Wall", "gas meter case; parent of MeterBand, MeterUnions, MeterIndex, MeterLabel (printed: 가스 계량기, 도시가스, a flow arrow)", "static"),
    ("MainValve", "Wall", "body of the meter shut-off on the supply pipe above the meter (계량기 밸브), origin on the pipe axis", "static"),
    ("MainValveHandle", "MainValve", "its red lever, origin on the stem axis at the top of the stem", QUARTER),
    ("MidValve", "Wall", "body of the middle valve (중간밸브) on the drop to the range, origin on the pipe axis", "static"),
    ("MidValveHandle", "MidValve", "its red lever, origin on the stem axis", QUARTER),
    ("FuseCock", "Wall", "fuse cock body with the hose barb, under the middle valve", "static"),
    ("FuseCockHandle", "FuseCock", "its small wing handle, origin on the stem axis", QUARTER),
    ("Hose", "Wall", "flexible hose from the fuse cock to the range; parent of HoseClamps", "static"),
    ("Range", "Wall", "two-burner gas range on the counter; parent of RangeTop, RangePans, RangeBurners, RangeCaps, RangeGrates, RangeFeet, RangeInlet, RangeTrim, RangePrint, RangeKnob, RangeKnob2", "static"),
    ("RangeKnob", "Range", "left burner knob, origin on its axis at the front panel", "turn: rotate about local Z: 0 = off (white mark up), negative = anticlockwise seen from the front: -90 = full flame (강), -150 = low (약)"),
    ("RangeKnob2", "Range", "right burner knob", "same as RangeKnob"),
]


def elbow(bm, corner, d_in, d_out, bend=0.024, r=0.0132):
    """A bend at corner: the pipe arrives travelling along d_in and leaves along d_out. Returns its two ends."""
    corner, d_in, d_out = Vector(corner), Vector(d_in), Vector(d_out)
    a, b = corner - d_in * bend, corner + d_out * bend
    centre = a + d_out * bend
    pts = [centre - d_out * bend * math.cos(t) + d_in * bend * math.sin(t) for t in (math.pi / 2 * k / 8 for k in range(9))]
    tube(bm, pts, r, 20)
    cyl(bm, 0.0152, a - d_in * 0.011, a + d_in * 0.001, 20)
    cyl(bm, 0.0152, b - d_out * 0.001, b + d_out * 0.011, 20)
    return a, b


def ball_valve(name, handle, parent, c):
    """A 15A ball valve on a vertical pipe at c, stem toward the viewer; the lever is in line with the pipe (open)."""
    c = Vector(c)
    bm = bmesh.new()
    lathe(bm, [(0, -0.020), (0.0138, -0.020), (0.0165, -0.013), (0.0185, -0.006), (0.0185, 0.006), (0.0165, 0.013),
               (0.0138, 0.020), (0, 0.020)], c, Z, 28)
    cyl(bm, 0.0180, c - Z * 0.032, c - Z * 0.019, 6)
    cyl(bm, 0.0180, c + Z * 0.019, c + Z * 0.032, 6)
    cyl(bm, 0.0092, c + Vector((0, -0.014, 0)), c + Vector((0, -0.0275, 0)), 20)          # stem boss
    cyl(bm, 0.0072, c + Vector((0, -0.0265, 0)), c + Vector((0, -0.0318, 0)), 6)          # gland nut
    for sx in (-1, 1):                                                                    # the two stops of the lever
        box(bm, (c.x + sx * 0.0100 - 0.0016, c.y - 0.0300, c.z - 0.0016), (c.x + sx * 0.0100 + 0.0016, c.y - 0.0160, c.z + 0.0016))
    body = obj(name, bm, "HO_Brass", parent, at=c, bevel=0.0006, segs=2)
    hp = c + Vector((0, -0.0318, 0))
    y0 = c.y - 0.0326
    bm = bmesh.new()
    cyl(bm, 0.0098, hp + Vector((0, 0.0010, 0)), hp + Vector((0, -0.0060, 0)), 24)        # hub
    prism(bm, [(y0, c.z - 0.012), (y0, c.z + 0.018), (y0 - 0.008, c.z + 0.030), (y0 - 0.008, c.z + 0.095),
               (y0 - 0.0115, c.z + 0.095), (y0 - 0.0115, c.z + 0.0285), (y0 - 0.0035, c.z + 0.0165), (y0 - 0.0035, c.z - 0.012)],
          "YZ", c.x - 0.0075, c.x + 0.0075)                                               # the cranked steel bar
    box(bm, (c.x - 0.0094, y0 - 0.0140, c.z + 0.036), (c.x + 0.0094, y0 - 0.0058, c.z + 0.099))   # the dipped grip
    h = obj(handle, bm, "HO_PlasticRed", body, at=hp, bevel=0.0014, segs=3)
    bm = bmesh.new()
    cyl(bm, 0.0050, hp + Vector((0, -0.0052, 0)), hp + Vector((0, -0.0090, 0)), 6)
    cyl(bm, 0.0026, hp + Vector((0, -0.0080, 0)), hp + Vector((0, -0.0105, 0)), 12)
    obj(handle + "Nut", bm, "HO_Chrome", h, bevel=0.0003, segs=1)
    return body


def build():
    root = node("GasValve")
    # ---------------------------------------------------------------- wall, tiles, counter
    bm = bmesh.new()
    box(bm, (-WX, 0, 0), (WX, 0.030, WH))
    wall = obj("Wall", bm, "HO_Wall", root, at=(0, 0, 0), bevel=0.001, segs=1, smooth=False)
    bm = bmesh.new()
    box(bm, (-0.5495, -0.0015, CT - 0.0015), (0.5495, 0.0006, 0.4475))
    obj("Grout", bm, "HO_Grout", wall, smooth=False)
    bm = bmesh.new()
    for i in range(11):
        for j in range(4):
            cx, cz = -0.5 + 0.1 * i, 0.095 + 0.1 * j
            box(bm, (cx - 0.0485, -0.0045, cz - 0.0485), (cx + 0.0485, 0.0012, cz + 0.0485))
    obj("Tiles", bm, "HO_Tile", wall, bevel=0.0012, segs=1)
    bm = bmesh.new()
    box(bm, (-0.550, -0.500, 0), (0.550, 0.0, CT))
    obj("Counter", bm, "HO_Counter", wall, bevel=0.003, segs=2)

    # ---------------------------------------------------------------- pipe
    bm = bmesh.new()
    cyl(bm, PR, (XI, PY, WH), (XI, PY, MZ1 + 0.030), 20)                                  # supply, from above
    a, b = elbow(bm, (XO, PY, ZT), (0, 0, 1), (1, 0, 0))
    cyl(bm, PR, (XO, PY, MZ1 + 0.030), a, 20)                                             # riser out of the meter
    a2, b2 = elbow(bm, (XD, PY, ZT), (1, 0, 0), (0, 0, -1))
    cyl(bm, PR, b, a2, 20)                                                                # the run along the wall
    cyl(bm, PR, b2, (XD, PY, ZFC + 0.030), 20)                                            # the drop
    pipe = obj("Pipe", bm, "HO_PaintYellow", wall, at=(XD, PY, ZT))
    bm = bmesh.new()
    for p, d in (((XI, PY, 0.900), "Z"), ((XO, PY, 0.740), "Z"), ((-0.228, PY, ZT), "X"), ((XD, PY, 0.700), "Z"), ((XD, PY, 0.492), "Z")):
        p = Vector(p)
        ax = Vector((1, 0, 0)) if d == "X" else Z
        lathe(bm, [(0.0100, -0.0070), (0.0126, -0.0070), (0.0126, 0.0070), (0.0100, 0.0070)], p, ax, 20, closed=True)
        if d == "X":
            box(bm, (p.x - 0.0060, PY + 0.0060, p.z - 0.0050), (p.x + 0.0060, 0.0016, p.z + 0.0050))
            box(bm, (p.x - 0.0110, -0.0030, p.z - 0.0160), (p.x + 0.0110, 0.0008, p.z + 0.0160))
        else:
            box(bm, (p.x - 0.0050, PY + 0.0060, p.z - 0.0060), (p.x + 0.0050, 0.0016, p.z + 0.0060))
            box(bm, (p.x - 0.0160, -0.0030, p.z - 0.0110), (p.x + 0.0160, 0.0008, p.z + 0.0110))
    obj("PipeClips", bm, "HO_MetalBrushed", pipe)

    # ---------------------------------------------------------------- the valves
    ball_valve("MainValve", "MainValveHandle", wall, (XI, PY, ZMAIN))
    ball_valve("MidValve", "MidValveHandle", wall, (XD, PY, ZMID))
    fc = Vector((XD, PY, ZFC))
    bm = bmesh.new()
    cyl(bm, 0.0170, fc + Z * 0.020, fc + Z * 0.036, 6)                                    # union nut
    lathe(bm, [(0, -0.022), (0.0125, -0.022), (0.0146, -0.018), (0.0146, 0.018), (0.0125, 0.0225), (0, 0.0225)], fc, Z, 24)
    lathe(bm, [(0, -0.060), (0.0052, -0.060), (0.0068, -0.052), (0.0055, -0.052), (0.0068, -0.044), (0.0055, -0.044),
               (0.0068, -0.036), (0.0055, -0.036), (0.0064, -0.020), (0, -0.020)], fc, Z, 20)   # hose barb
    cyl(bm, 0.0105, fc + Vector((0, -0.010, 0)), fc + Vector((0, -0.0235, 0)), 20)        # stem boss
    cock = obj("FuseCock", bm, "HO_MetalBrushed", wall, at=fc, bevel=0.0005, segs=2)
    hp = fc + Vector((0, -0.0235, 0))
    bm = bmesh.new()
    lathe(bm, [(0, -0.0010), (0.0120, -0.0010), (0.0120, 0.0038), (0.0098, 0.0058), (0, 0.0058)], hp, (0, -1, 0), 24)
    rplate(bm, "XZ", hp.x - 0.0050, hp.x + 0.0050, hp.z - 0.0200, hp.z + 0.0200, hp.y - 0.0155, hp.y - 0.0030, 0.0046, 5)
    obj("FuseCockHandle", bm, "HO_PlasticRed", cock, at=hp, bevel=0.0012, segs=3)

    # ---------------------------------------------------------------- hose
    hx, hy, hz = RX0 - 0.012, -0.100, RZ0 + 0.033                                         # end of the hose, on the range inlet
    path = catmull([(XD, PY, ZFC - 0.030), (XD, PY, 0.330), (XD - 0.014, PY - 0.010, 0.235), (XD - 0.016, -0.085, 0.140),
                    (XD - 0.004, hy, hz + 0.014), (hx - 0.022, hy, hz), (hx, hy, hz)], 8)
    bm = bmesh.new()
    tube(bm, path, 0.0078, 14)
    hose = obj("Hose", bm, "HO_Hose", wall, at=(XD, PY, ZFC - 0.030))
    bm = bmesh.new()
    cz = ZFC - 0.044
    lathe(bm, [(0.0074, -0.0040), (0.0090, -0.0040), (0.0090, 0.0040), (0.0074, 0.0040)], (XD, PY, cz), Z, 20, closed=True)
    box(bm, (XD + 0.0080, PY - 0.0045, cz - 0.0030), (XD + 0.0130, PY + 0.0045, cz + 0.0030))
    cx = hx - 0.008
    lathe(bm, [(0.0074, -0.0040), (0.0090, -0.0040), (0.0090, 0.0040), (0.0074, 0.0040)], (cx, hy, hz), (1, 0, 0), 20, closed=True)
    box(bm, (cx - 0.0030, hy - 0.0045, hz + 0.0080), (cx + 0.0030, hy + 0.0045, hz + 0.0130))
    obj("HoseClamps", bm, "HO_MetalBrushed", hose, bevel=0.0004, segs=1)

    # ---------------------------------------------------------------- meter
    bm = bmesh.new()
    box(bm, (MX0, -0.125, MZ0), (MX1, -0.005, MZ1))
    meter = obj("Meter", bm, "HO_PaintGrey", wall, at=((MX0 + MX1) / 2, -0.065, (MZ0 + MZ1) / 2), bevel=0.014, segs=4)
    bm = bmesh.new()
    rplate(bm, "XY", MX0 - 0.0030, MX1 + 0.0030, -0.1280, -0.0020, 0.5310, 0.5370, 0.016, 5)
    for i in range(7):                                                                    # crimp bolts along the front
        dome(bm, 0.0026, 0.0014, (MX0 + 0.020 + i * 0.025, -0.1278, 0.5340), (0, -1, 0), 10, 2)
    obj("MeterBand", bm, "HO_MetalBrushed", meter, bevel=0.0008, segs=1)
    bm = bmesh.new()
    for x in (XI, XO):
        cyl(bm, 0.0135, (x, PY, MZ1 - 0.004), (x, PY, MZ1 + 0.036), 20)
        cyl(bm, 0.0195, (x, PY, MZ1 + 0.010), (x, PY, MZ1 + 0.028), 6)
    obj("MeterUnions", bm, "HO_Brass", meter, bevel=0.0006, segs=1)
    yb = -0.1310                                                                          # face of the index bezel
    bm = bmesh.new()
    rplate(bm, "XZ", -0.440, -0.320, 0.556, 0.614, yb, -0.1225, 0.004)
    index = obj("MeterIndex", bm, "HO_PlasticDark", meter, bevel=0.001, segs=2)
    c = bmesh.new()
    rplate(c, "XZ", -0.432, -0.348, 0.573, 0.599, -0.1335, -0.1262, 0.0015, 3)
    cut(index, c)
    yw = -0.1262                                                                          # floor of the window
    bm = bmesh.new()
    box(bm, (-0.3800, yw - 0.0006, 0.5745), (-0.3495, yw + 0.0006, 0.5975))
    red = obj("MeterRed", bm, "HO_PrintRed", index, smooth=False)
    bm = bmesh.new()
    for i, d in enumerate("00482"):
        text(bm, d, 0.0115, (-0.4245 + i * 0.0095, yw, 0.586))
    for i, d in enumerate("317"):
        text(bm, d, 0.0115, (-0.3745 + i * 0.0095, yw - 0.0006, 0.586))
    text(bm, "m³", 0.0075, (-0.3340, yb, 0.586))
    obj("MeterDigits", bm, "HO_PrintWhite", index, smooth=False)
    bm = bmesh.new()
    box(bm, (-0.4335, -0.1300, 0.5715), (-0.3465, -0.1290, 0.6005))
    obj("MeterGlass", bm, "HO_Glass", index, smooth=False)
    yl = -0.1255                                                                          # face of the label plate
    pr = Print("GasMeter", "-Y", "HO_Label", density=10)
    pr.text("가스 계량기", 0.0135, (-0.380, yl, 0.4920))
    pr.text("도시가스", 0.0085, (-0.3905, yl, 0.4650))
    pr.poly([(x, yl, z) for x, z in ((-0.3670, 0.4634), (-0.3590, 0.4634), (-0.3590, 0.4610), (-0.3535, 0.4650),
                                     (-0.3590, 0.4690), (-0.3590, 0.4666), (-0.3670, 0.4666))])   # flow arrow: in on the left
    bm = bmesh.new()
    rplate(bm, "XZ", -0.440, -0.320, 0.446, 0.514, yl, -0.1245, 0.003, 3)
    pr.wrap(obj("MeterLabel", bm, pr.name, meter, smooth=False))

    # ---------------------------------------------------------------- range
    bm = bmesh.new()
    box(bm, (RX0, RYF, RZ0), (RX1, RYB, RZ1))
    rng = obj("Range", bm, "HO_Enamel", wall, at=((RX0 + RX1) / 2, (RYF + RYB) / 2, CT), bevel=0.006, segs=3)
    bm = bmesh.new()
    for x in (RX0 + 0.045, RX1 - 0.045):
        for y in (RYF + 0.040, RYB - 0.040):
            cyl(bm, 0.0120, (x, y, CT - 0.0006), (x, y, RZ0 + 0.003), 16)
    obj("RangeFeet", bm, "HO_Rubber", rng)
    top = RZ1 + 0.0035
    bm = bmesh.new()
    rplate(bm, "XY", RX0 + 0.004, RX1 - 0.004, RYF + 0.004, RYB - 0.004, RZ1 - 0.002, top, 0.008)
    obj("RangeTop", bm, "HO_MetalBrushed", rng, bevel=0.001, segs=2)
    pans, burners, caps, grates = bmesh.new(), bmesh.new(), bmesh.new(), bmesh.new()
    for bx, by in BURNERS:
        p0 = Vector((bx, by, top))
        lathe(pans, [(0, -0.001), (0.084, -0.001), (0.084, 0.0016), (0.079, 0.0026), (0.040, 0.0012), (0, 0.0012)], p0, Z, 36)
        lathe(burners, [(0, 0.0006), (0.0360, 0.0006), (0.0360, 0.0100), (0.0340, 0.0125), (0.0340, 0.0170), (0.0300, 0.0190), (0, 0.0190)], p0, Z, 32)
        lathe(caps, [(0, 0.0182), (0.0280, 0.0182), (0.0280, 0.0232), (0.0250, 0.0256), (0, 0.0264)], p0, Z, 32)
        for k in range(4):
            a = math.radians(45 + 90 * k)
            fs = prism(grates, [(bx + 0.036, top + 0.026), (bx + 0.036, top + 0.034), (bx + 0.102, top + 0.034),
                                (bx + 0.102, top - 0.0006), (bx + 0.093, top - 0.0006), (bx + 0.093, top + 0.026)],
                       "XZ", by - 0.0034, by + 0.0034)                                    # one L-shaped finger
            turned(grates, {v for f in fs for v in f.verts}, a, "Z", (bx, by, 0))
        ring = [Vector((bx + 0.0700 * math.cos(t), by + 0.0700 * math.sin(t), top + 0.0298)) for t in (2 * math.pi * k / 40 for k in range(40))]
        tube(grates, ring, 0.0028, 8, closed=True)
    obj("RangePans", pans, "HO_Enamel", rng)
    obj("RangeBurners", burners, "HO_MetalBrushed", rng)
    obj("RangeCaps", caps, "HO_Iron", rng)
    obj("RangeGrates", grates, "HO_Iron", rng)
    bm = bmesh.new()
    cyl(bm, 0.0058, (RX0 + 0.003, -0.100, RZ0 + 0.033), (RX0 - 0.030, -0.100, RZ0 + 0.033), 16)
    cyl(bm, 0.0110, (RX0 + 0.001, -0.100, RZ0 + 0.033), (RX0 - 0.008, -0.100, RZ0 + 0.033), 6)
    obj("RangeInlet", bm, "HO_Brass", rng, bevel=0.0004, segs=1)
    trim = bmesh.new()
    pr = Print("GasRange", "-Y", "HO_Enamel", density=12, pad=0.0008, lift=0.0002)
    for i, (bx, _) in enumerate(BURNERS):
        kc = Vector((bx, RYF, KZ))
        lathe(trim, [(0.0195, -0.0010), (0.0232, -0.0010), (0.0232, 0.0014), (0.0195, 0.0024)], kc, (0, -1, 0), 32, closed=True)
        bm = bmesh.new()
        lathe(bm, [(0, -0.0005), (0.0188, -0.0005), (0.0188, 0.0060), (0.0168, 0.0150), (0.0150, 0.0172), (0, 0.0172)], kc, (0, -1, 0), 32)
        box(bm, (bx - 0.0046, RYF - 0.0270, KZ - 0.0178), (bx + 0.0046, RYF - 0.0150, KZ + 0.0178))
        knob = obj("RangeKnob" if i == 0 else "RangeKnob2", bm, "HO_PlasticDark", rng, at=kc, bevel=0.0012, segs=2)
        bm = bmesh.new()
        box(bm, (bx - 0.0009, RYF - 0.0275, KZ + 0.0060), (bx + 0.0009, RYF - 0.0262, KZ + 0.0162))
        obj("RangeKnobMark" if i == 0 else "RangeKnob2Mark", bm, "HO_PrintWhite", knob, smooth=False)
        for s, deg, rad in (("꺼짐", 0, 0.0300), ("강", 90, 0.0320), ("약", 150, 0.0320)):      # the legends, one sticker each
            t = math.radians(deg)
            pr.text(s, 0.0046, (bx - rad * math.sin(t), RYF, KZ + rad * math.cos(t)), "HO_PrintWhite")
            pr.patch()
        for deg in (0, 30, 60, 90, 120, 150):                                              # ticks round the knob
            t = math.radians(deg)
            c, sn = math.cos(t), math.sin(t)
            pr.poly([(bx + x * c - z * sn, RYF, KZ + x * sn + z * c) for x, z in ((-0.0004, 0.0240), (0.0004, 0.0240), (0.0004, 0.0262), (-0.0004, 0.0262))],
                    "HO_PrintWhite")
            pr.patch(pad=0.0005)
    obj("RangeTrim", trim, "HO_Chrome", rng)
    pr.build("RangePrint", rng)
    return root

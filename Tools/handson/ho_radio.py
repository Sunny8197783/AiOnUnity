# Radio.glb: a portable emergency radio (no brand), 170 x 100 x 50 mm, standing on its base. The front faces Blender -Y.
# Front: speaker grille (left), tuning scale window with a sliding needle, band switch, two lamps, the big tuning dial.
# Right side: the power / volume thumb wheel, earphone jack, charging port. Top: telescopic antenna folded along the
# back edge, a solar strip. Back: fold-out charging crank, hinged battery door over a real two-cell bay, a rating label.
# Left side: a wrist strap. Two AA cells rest beside it. All lettering is printed (ho_print.py): the scale and the
# rating label are images on their own plates, the legends on the shell are thin stickers in the shell colour.
import math

import bmesh
from mathutils import Matrix, Vector

from ho_cell import cell
from ho_kit import LAMPS, box, catmull, coil, cut, cyl, dome, gear, lathe, node, obj, plus, prism, rplate, rrect, tube
from ho_print import Print

W, D, H = 0.170, 0.050, 0.100
B = 0.0012                      # the feet lift the shell this far
X0, X1, YF, YB = -W / 2, W / 2, -D / 2, D / 2
TOP = B + H
SCALE_X0, SCALE_X1 = 0.012, 0.068   # needle travel: FM 88..108 MHz, AM 526.5..1606.5 kHz, both linear
ANT_TRAVEL = 0.095
HUB = Vector((-0.058, YB, B + 0.056))
HINGE = Vector((-0.070, 0.014, TOP + 0.0045))
SLOT_A = Vector((0.040, 0.016, B + 0.0375))
SLOT_B = Vector((0.040, 0.016, B + 0.0205))

LOOSE = ["BatteryA", "BatteryB"]
# Print layers that lie on their ground on purpose (qa.py accepts exactly these pairs as "z-fighting"): (pair, why).
LAYERS = [
    ("Body<->BodyPrint", "six legend stickers 0.15 mm above the front of the shell"),
    ("BatteryDoor<->BatteryDoorPrint", "the sticker 0.15 mm above the battery door"),
]
FOCUS = ["ScaleWindow", "Dial", "BandSlot", "PowerLed"]   # close-ups of the review sheet
# Poses in UNITY terms (what the bench code will write): used by preview.py to prove the documented axes and signs.
POSES = [
    ("Dial", "euler", (0, 0, 120)), ("Needle", "to", "NeedleMax"), ("PowerWheel", "euler", (0, 0, -100)),
    ("BandSwitch", "to", "BandAM"), ("Antenna", "euler", (0, 0, -90)),
    ("Ant1", "move", (0, ANT_TRAVEL, 0)), ("Ant2", "move", (0, ANT_TRAVEL, 0)), ("Ant3", "move", (0, ANT_TRAVEL, 0)),
    ("Ant4", "move", (0, ANT_TRAVEL, 0)), ("Crank", "euler", (0, 0, 55)), ("CrankHandle", "euler", (0, 90, 0)),
    ("BatteryDoor", "euler", (-100, 0, 0)), ("BatteryA", "at", "SlotA"),
]
LAMP = "lamp: on = set the renderer's material to studio.Glow(sRGB %s, about 2.5); off = put the imported material back. Never URP Unlit, never Shader.Find"
API = [
    ("Radio", "", "root, bottom centre of the radio (it stands on Unity XZ, front toward +Z)", "static"),
    ("Body", "Radio", "shell with real pockets (grille, scale, bay, wheel slot)", "static"),
    ("Grille", "Body", "speaker slats (GrilleBack behind them)", "static"),
    ("ScaleWindow", "Body", "bezel of the tuning scale; parent of ScalePlate (the printed scale: FM 88..108 MHz above, AM 600..1600 kHz below), ScaleGlass, Needle, NeedleMin, NeedleMax", "static"),
    ("Needle", "ScaleWindow", "red pointer, origin at its centre", "slide: localPosition = Lerp(NeedleMin.localPosition, NeedleMax.localPosition, t); t linear over FM 88..108 MHz and AM 526.5..1606.5 kHz; rest at NeedleMin"),
    ("NeedleMin", "ScaleWindow", "empty: needle at 88 MHz", "marker"),
    ("NeedleMax", "ScaleWindow", "empty: needle at 108 MHz (0.056 m from NeedleMin along local X)", "marker"),
    ("Dial", "Body", "tuning knob, origin on its axis at the front face", "rotate about local Z, free: positive = clockwise seen from the front (white DialMark shows the angle); rest mark up"),
    ("PowerWheel", "Body", "thumb wheel in the right side, origin on its axle", "rotate about local Z: 0 = off (white mark level, pointing out), negative = on / louder (mark climbs), use 0..-120"),
    ("BandSlot", "Body", "group of the band switch; parent of BandSwitch, BandFM, BandAM", "static"),
    ("BandSwitch", "BandSlot", "slider knob", "slide: localPosition = BandFM.localPosition or BandAM.localPosition (0.0076 m apart on local X); rest at FM"),
    ("BandFM", "BandSlot", "empty: knob position for FM (viewer's left)", "marker"),
    ("BandAM", "BandSlot", "empty: knob position for AM", "marker"),
    ("AntennaMount", "Body", "empty on the hinge pin, carries the tilted frame", "static (never write its rotation)"),
    ("Antenna", "AntennaMount", "hinge knuckle and outer sleeve; local +Y runs along the antenna toward the tip", "rotate about local Z: 0 = folded along the top, -90 = upright, down to -150 leaning outward"),
    ("Ant1", "Antenna", "telescoping section 1 (Ant2 is its child, Ant3 child of Ant2, Ant4 child of Ant3)", "each slides along its local +Y by 0..0.095 m from its rest localPosition"),
    ("Ant2", "Ant1", "section 2", "local +Y 0..0.095"),
    ("Ant3", "Ant2", "section 3", "local +Y 0..0.095"),
    ("Ant4", "Ant3", "section 4 with the tip cap", "local +Y 0..0.095"),
    ("AntennaTip", "Ant4", "empty at the very tip", "marker"),
    ("Crank", "Body", "charging crank arm on the back, origin on the hub axis", "rotate about local Z, free (seen from the back, positive turns it anticlockwise); rest = arm level"),
    ("CrankHandle", "Crank", "fold-flat grip, origin on its hinge at the end of the arm", "rotate about local Y: 0 = folded on the arm, +90 = standing out of the back, ready to turn"),
    ("BatteryDoor", "Body", "battery door on the back, origin on its bottom hinge edge", "rotate about local X: 0 = shut, -100 = fully open (top swings out and down)"),
    ("BatteryBay", "Body", "liner of the bay; parent of BayContacts, BayMarks, SlotA, SlotB", "static"),
    ("SlotA", "BatteryBay", "empty: seated pose of the upper cell (+ toward the viewer's right when looking at the back)", "marker: battery.SetPositionAndRotation(slot.position, slot.rotation)"),
    ("SlotB", "BatteryBay", "empty: seated pose of the lower cell (turned end for end: + the other way)", "marker"),
    ("BatteryA", "Radio", "AA cell lying beside the radio, origin at its middle, + nub toward its local +X", "free; seat it on a slot marker; the wrong way round is the slot rotation times Euler(0,180,0)"),
    ("BatteryB", "Radio", "second AA cell", "free"),
    ("PowerLed", "Body", "power lamp, exported OFF (dark green lens, no emission)", LAMP % "#2FD05A (green)"),
    ("ChargeLed", "Body", "charging lamp, exported OFF (dark amber lens, no emission)", LAMP % "#F0A020 (amber)"),
    ("Strap", "Body", "wrist strap", "static"),
]


def fx(mhz):
    return SCALE_X0 + (mhz - 88.0) / 20.0 * (SCALE_X1 - SCALE_X0)


def ax(khz):
    return SCALE_X0 + (khz - 526.5) / 1080.0 * (SCALE_X1 - SCALE_X0)


def build():
    root = node("Radio")
    # ---------------------------------------------------------------- the shell and its pockets
    bm = bmesh.new()
    box(bm, (X0, YF, B), (X1, YB, TOP))
    body = obj("Body", bm, "HO_PlasticRed", root, at=(0, 0, 0), bevel=0.007, segs=5, edge=0.0004)
    for args in (
        ("XZ", -0.075, -0.006, B + 0.012, B + 0.088, YF - 0.002, YF + 0.002, 0.004),      # grille
        ("XZ", 0.003, 0.077, B + 0.062, B + 0.090, YF - 0.002, YF + 0.003, 0.003),        # scale
        ("XZ", 0.009, 0.023, B + 0.0445, B + 0.0495, YF - 0.002, YF + 0.0025, 0.002),     # band slot
        ("XZ", 0.008, 0.072, B + 0.010, B + 0.048, YB - 0.0016, YB + 0.002, 0.002),       # door rebate
        ("XZ", 0.010, 0.070, B + 0.012, B + 0.046, 0.0075, YB + 0.002, 0.0012),           # battery bay
        ("XY", -0.055, 0.055, -0.020, 0.002, TOP - 0.0014, TOP + 0.002, 0.0015),          # solar strip
        ("YZ", -0.0045, 0.0045, B + 0.0145, B + 0.0175, 0.081, X1 + 0.002, 0.0014),       # charging port
    ):
        c = bmesh.new()
        rplate(c, *args)
        cut(body, c)
    for k in range(5):                                                                    # back vents
        c = bmesh.new()
        z = B + 0.0620 + k * 0.0052
        rplate(c, "XZ", 0.016, 0.064, z - 0.0011, z + 0.0011, YB - 0.0014, YB + 0.002, 0.0010, 3)
        cut(body, c)
    c = bmesh.new()
    box(c, (0.064, -0.0042, B + 0.0275), (X1 + 0.002, 0.0042, B + 0.0525))               # wheel slot
    cut(body, c)
    c = bmesh.new()
    cyl(c, 0.00175, (0.080, 0.012, B + 0.078), (X1 + 0.002, 0.012, B + 0.078), 16)       # earphone jack
    cut(body, c)

    # ---------------------------------------------------------------- static trim
    bm = bmesh.new()   # dark mouldings
    for x in (0.0115, 0.0215):                                                            # lamp bezels
        cyl(bm, 0.0030, (x, YF + 0.0014, B + 0.030), (x, YF - 0.0004, B + 0.030), 20)
    box(bm, (0.0085, YF + 0.0019, B + 0.044), (0.0235, YF + 0.0031, B + 0.050))           # band slot floor
    cyl(bm, 0.0023, (0.0795, 0.012, B + 0.078), (0.0835, 0.012, B + 0.078), 16)           # inside the jack
    box(bm, (0.0803, -0.005, B + 0.014), (0.0826, 0.005, B + 0.018))                      # inside the port
    tube(bm, catmull([(-0.0842, 0, B + 0.0885), (-0.0885, 0, B + 0.0883), (-0.0903, 0, B + 0.084), (-0.0885, 0, B + 0.0797),
                      (-0.0842, 0, B + 0.0795)], 5), 0.0011, 8)                           # strap lug
    tube(bm, [Vector((x, 0.006, z)) for x, z in rrect(X0 + 0.0002, X1 - 0.0002, B + 0.0002, TOP - 0.0002, 0.0068, 5)],
         0.0005, 6, closed=True)                                                          # parting line
    for y0, y1 in ((0.0094, 0.0105), (0.0175, 0.0186)):                                   # hinge cheeks, cradle horns
        box(bm, (-0.0745, y0, TOP - 0.001), (-0.0655, y1, TOP + 0.0078))
        box(bm, (0.028, y0, TOP - 0.001), (0.032, y1, TOP + 0.0042))
    box(bm, (0.0285, 0.0100, TOP - 0.0016), (0.0315, 0.0180, TOP + 0.0008))                  # cradle
    cyl(bm, 0.0080, (HUB.x, YB - 0.001, HUB.z), (HUB.x, YB + 0.0025, HUB.z), 28)          # crank boss
    obj("BodyDark", bm, "HO_PlasticDark", body)

    bm = bmesh.new()   # bright metal
    lathe(bm, [(0.0176, -0.001), (0.0194, -0.001), (0.0194, 0.0008), (0.0187, 0.0013), (0.0176, 0.0013)],
          (0.050, YF, B + 0.032), (0, -1, 0), 40, closed=True)                            # dial collar
    lathe(bm, [(0.0023, -0.0006), (0.0034, -0.0006), (0.0034, 0.0004), (0.0030, 0.0007), (0.0023, 0.0007)],
          (X1, 0.012, B + 0.078), (1, 0, 0), 20, closed=True)                             # jack ring
    cyl(bm, 0.0012, (0.0765, -0.0047, B + 0.040), (0.0765, 0.0047, B + 0.040), 10)        # wheel axle
    cyl(bm, 0.0011, (HINGE.x, 0.0090, HINGE.z), (HINGE.x, 0.0190, HINGE.z), 10)           # antenna hinge pin
    for x in (-0.075, 0.075):                                                             # back screws
        for z in (B + 0.0095, B + 0.091):
            dome(bm, 0.0022, 0.0015, (x, YB - 0.0006, z), (0, 1, 0), 14, 3)
    for k in range(6):                                                                    # solar cell lines
        x = -0.044 + k * 0.0176
        box(bm, (x - 0.00025, -0.0195, TOP - 0.0011), (x + 0.00025, 0.0015, TOP - 0.0001))
    box(bm, (-0.0545, -0.0093, TOP - 0.0011), (0.0545, -0.0088, TOP - 0.0001))
    obj("BodyMetal", bm, "HO_MetalBrushed", body)

    bm = bmesh.new()
    rplate(bm, "XY", -0.0555, 0.0555, -0.0205, 0.0025, TOP - 0.0020, TOP - 0.0006, 0.0016)
    obj("Solar", bm, "HO_Solar", body, smooth=False)

    pr = Print("RadioFront", "-Y", "HO_PlasticRed", density=24, pad=0.0004)   # white legends on the front, one sticker each
    for s, h, x, z in (("FM", 0.0030, 0.0122, 0.0538), ("AM", 0.0030, 0.0198, 0.0538), ("전원", 0.0034, 0.0113, 0.0236),
                       ("충전", 0.0034, 0.0217, 0.0236), ("주파수", 0.0034, 0.0500, 0.0555), ("음량", 0.0034, 0.0740, 0.0565)):
        pr.text(s, h, (x, YF, B + z), "HO_PrintWhite")
        pr.patch()
    pr.build("BodyPrint", body)
    bm = bmesh.new()   # the moulded wedge beside the wheel: louder toward the top
    prism(bm, [(0.0742, B + 0.0350), (0.0764, B + 0.0520), (0.0720, B + 0.0520)], "XZ", YF - 0.0004, YF + 0.0005)
    obj("VolumeMark", bm, "HO_PrintWhite", body, smooth=False)

    bm = bmesh.new()
    for sx in (-1, 1):
        for sy in (-1, 1):
            rplate(bm, "XY", min(sx * 0.050, sx * 0.072), max(sx * 0.050, sx * 0.072), min(sy * 0.008, sy * 0.019),
                   max(sy * 0.008, sy * 0.019), 0.0, B + 0.0008, 0.003)
    obj("Feet", bm, "HO_Rubber", body, bevel=0.0004, segs=1)

    # ---------------------------------------------------------------- speaker grille
    bm = bmesh.new()
    for k in range(12):
        z = B + 0.0180 + k * 0.0058
        rplate(bm, "XZ", -0.073, -0.008, z - 0.0016, z + 0.0016, YF + 0.0004, YF + 0.0025, 0.0015, 3)
    grille = obj("Grille", bm, "HO_MetalBrushed", body, at=(-0.0405, YF, B + 0.050), bevel=0.0003, segs=1)
    bm = bmesh.new()
    rplate(bm, "XZ", -0.0755, -0.0055, B + 0.0115, B + 0.0885, YF + 0.0014, YF + 0.0030, 0.004)
    obj("GrilleBack", bm, "HO_PlasticDark", grille, smooth=False)

    # ---------------------------------------------------------------- tuning scale
    bm = bmesh.new()
    rplate(bm, "XZ", 0.001, 0.079, B + 0.060, B + 0.092, YF - 0.0008, YF + 0.0006, 0.0035)
    win = obj("ScaleWindow", bm, "HO_PlasticDark", body, at=(0.040, YF, B + 0.076), bevel=0.0004, segs=2)
    c = bmesh.new()
    rplate(c, "XZ", 0.004, 0.076, B + 0.063, B + 0.089, YF - 0.002, YF + 0.002, 0.0025)
    cut(win, c)
    ys = YF + 0.0022   # the printed face of the plate
    pr = Print("RadioScale", "-Y", "HO_PlasticLight", density=20)
    for m in range(88, 109):                                                              # FM ticks (upper row)
        long_ = (m - 88) % 4 == 0
        x = fx(m)
        pr.rect((x - 0.00018, ys, B + 0.0768), (x + 0.00018, ys, B + (0.0806 if long_ else 0.0790)))
    for m in (88, 92, 96, 100, 104, 108):
        pr.text(str(m), 0.0030, (fx(m), ys, B + 0.0834))
    for k in range(600, 1601, 100):                                                       # AM ticks (lower row)
        long_ = (k // 100) % 2 == 0
        x = ax(k)
        pr.rect((x - 0.00018, ys, B + (0.0714 if long_ else 0.0730)), (x + 0.00018, ys, B + 0.0752))
    for k in (600, 800, 1000, 1200, 1400, 1600):                                          # the real numbers, in kHz
        pr.text(str(k), 0.0026, (ax(k), ys, B + 0.0688))
    pr.rect((SCALE_X0 - 0.0004, ys, B + 0.0758), (SCALE_X1 + 0.0004, ys, B + 0.0762))
    pr.text("FM", 0.0026, (0.0070, ys, B + 0.0790))
    pr.text("AM", 0.0026, (0.0070, ys, B + 0.0730))
    pr.text("MHz", 0.0020, (0.0733, ys, B + 0.0790))
    pr.text("kHz", 0.0020, (0.0733, ys, B + 0.0730))
    bm = bmesh.new()
    rplate(bm, "XZ", 0.0025, 0.0775, B + 0.0615, B + 0.0905, YF + 0.0022, YF + 0.0036, 0.003)
    pr.wrap(obj("ScalePlate", bm, pr.name, win, smooth=False))
    np_ = Vector((SCALE_X0, YF + 0.0011, B + 0.076))
    bm = bmesh.new()
    box(bm, (np_.x - 0.00045, YF + 0.0008, B + 0.0655), (np_.x + 0.00045, YF + 0.0014, B + 0.0865))
    obj("Needle", bm, "HO_PrintRed", win, at=np_, smooth=False)
    node("NeedleMin", win, np_)
    node("NeedleMax", win, (SCALE_X1, np_.y, np_.z))
    bm = bmesh.new()
    rplate(bm, "XZ", 0.0045, 0.0755, B + 0.0635, B + 0.0885, YF - 0.0002, YF + 0.0004, 0.0022)
    obj("ScaleGlass", bm, "HO_Glass", win, smooth=False)

    # ---------------------------------------------------------------- dial, wheel, band switch, lamps
    dc = Vector((0.050, YF, B + 0.032))
    bm = bmesh.new()
    gear(bm, 0.0170, 0.0162, 40, dc + Vector((0, 0.001, 0)), dc + Vector((0, -0.0066, 0)))
    lathe(bm, [(0, 0.0058), (0.0156, 0.0058), (0.0156, 0.0084), (0.0149, 0.0094), (0.0110, 0.0101), (0, 0.0101)], dc, (0, -1, 0), 40)
    dial = obj("Dial", bm, "HO_PlasticDark", body, at=dc)
    bm = bmesh.new()
    box(bm, (dc.x - 0.0008, YF - 0.0105, dc.z + 0.0060), (dc.x + 0.0008, YF - 0.0090, dc.z + 0.0140))
    obj("DialMark", bm, "HO_PrintWhite", dial, smooth=False)

    wc = Vector((0.0765, 0.0, B + 0.040))
    bm = bmesh.new()
    gear(bm, 0.0110, 0.0104, 44, wc + Vector((0, -0.003, 0)), wc + Vector((0, 0.003, 0)))
    wheel = obj("PowerWheel", bm, "HO_PlasticDark", body, at=wc)
    bm = bmesh.new()
    box(bm, (wc.x + 0.0098, -0.0022, wc.z - 0.0009), (wc.x + 0.0115, 0.0022, wc.z + 0.0009))
    obj("PowerWheelMark", bm, "HO_PrintWhite", wheel, smooth=False)

    slot = node("BandSlot", body, (0.016, YF, B + 0.047))
    fm, am = Vector((0.0122, YF, B + 0.047)), Vector((0.0198, YF, B + 0.047))
    bm = bmesh.new()
    box(bm, (fm.x - 0.0025, YF - 0.0016, B + 0.0453), (fm.x + 0.0025, YF + 0.0036, B + 0.0487))
    for dx in (-0.0010, 0.0010):
        box(bm, (fm.x + dx - 0.0003, YF - 0.0021, B + 0.0455), (fm.x + dx + 0.0003, YF - 0.0010, B + 0.0485))
    obj("BandSwitch", bm, "HO_PlasticLight", slot, at=fm, bevel=0.0003, segs=1)
    node("BandFM", slot, fm)
    node("BandAM", slot, am)

    for name, x in (("PowerLed", 0.0115), ("ChargeLed", 0.0215)):                         # exported off
        bm = bmesh.new()
        dome(bm, 0.0019, 0.0021, (x, YF + 0.0007, B + 0.030), (0, -1, 0), 16, 4)
        obj(name, bm, LAMPS[name][0], body, at=(x, YF, B + 0.030))

    # ---------------------------------------------------------------- antenna (folded along the top, toward +X)
    mount = node("AntennaMount", body, HINGE, rot=Matrix.Rotation(math.radians(90), 3, "Y"))
    y, z = HINGE.y, HINGE.z
    bm = bmesh.new()
    cyl(bm, 0.0036, (HINGE.x, 0.0111, z), (HINGE.x, 0.0169, z), 18)
    lathe(bm, [(0, 0), (0.0032, 0), (0.0032, 0.1070), (0.0037, 0.1070), (0.0037, 0.1095), (0, 0.1095)], (-0.0695, y, z), (1, 0, 0), 16)
    ant = obj("Antenna", bm, "HO_Chrome", mount, at=HINGE)
    parent = ant
    for i, (r, x1, rc) in enumerate(((0.0026, 0.0425, 0.0030), (0.00205, 0.0450, 0.0025), (0.0015, 0.0475, 0.0020), (0.0010, 0.0500, 0.0)), 1):
        bm = bmesh.new()
        xs = -0.0670 + i * 0.0007   # staggered inner ends: no two hidden caps in one plane
        ln = x1 - xs
        if rc:
            lathe(bm, [(0, 0), (r, 0), (r, ln - 0.0020), (rc, ln - 0.0020), (rc, ln), (0, ln)], (xs, y, z), (1, 0, 0), 12)
        else:
            lathe(bm, [(0, 0), (r, 0), (r, ln - 0.0020), (0.0024, ln - 0.0020), (0.0030, ln - 0.0012), (0.0030, ln + 0.0040),
                       (0.0022, ln + 0.0055), (0, ln + 0.0055)], (xs, y, z), (1, 0, 0), 14)
        parent = obj("Ant%d" % i, bm, "HO_Chrome", parent, at=(xs, y, z))
    node("AntennaTip", parent, (0.0555, y, z))

    # ---------------------------------------------------------------- crank (back)
    bm = bmesh.new()
    rplate(bm, "XZ", HUB.x - 0.0065, -0.0035, HUB.z - 0.0055, HUB.z + 0.0055, YB + 0.0030, YB + 0.0062, 0.0054, 6)
    cyl(bm, 0.0066, (HUB.x, YB + 0.0056, HUB.z), (HUB.x, YB + 0.0074, HUB.z), 24)
    crank = obj("Crank", bm, "HO_PlasticDark", body, at=HUB, bevel=0.0006, segs=2)
    bm = bmesh.new()
    cyl(bm, 0.0026, (HUB.x, YB + 0.0004, HUB.z), (HUB.x, YB + 0.0082, HUB.z), 14)
    obj("CrankPin", bm, "HO_MetalBrushed", crank)
    hh = Vector((-0.0075, YB + 0.0062, HUB.z))
    bm = bmesh.new()
    box(bm, (hh.x - 0.0026, YB + 0.0056, HUB.z - 0.0026), (hh.x + 0.0026, YB + 0.0100, HUB.z + 0.0026))
    lathe(bm, [(0, 0), (0.0029, 0), (0.0036, 0.0014), (0.0036, 0.0175), (0.0041, 0.0190), (0.0036, 0.0208), (0, 0.0212)],
          (hh.x - 0.0006, YB + 0.0100, HUB.z), (-1, 0, 0), 18)
    obj("CrankHandle", bm, "HO_PlasticLight", crank, at=hh, bevel=0.0004, segs=2)

    # ---------------------------------------------------------------- battery door and bay (back)
    hinge = Vector((0.040, YB - 0.0006, B + 0.0105))
    bm = bmesh.new()
    rplate(bm, "XZ", 0.0085, 0.0715, B + 0.0105, B + 0.0475, YB - 0.0012, YB - 0.0001, 0.0018)
    box(bm, (0.034, YB - 0.0008, B + 0.0435), (0.046, YB + 0.0007, B + 0.0472))
    for k in range(3):
        z = B + 0.0345 + k * 0.0022
        box(bm, (0.0345, YB - 0.0006, z - 0.0005), (0.0455, YB + 0.0005, z + 0.0005))
    door = obj("BatteryDoor", bm, "HO_PlasticRed", body, at=hinge, bevel=0.0003, segs=1)
    pr = Print("RadioDoor", "+Y", "HO_PlasticRed", density=24)
    pr.text("건전지 AA 2개", 0.0036, (0.040, YB - 0.0001, B + 0.0225), "HO_PrintWhite")
    pr.patch()
    pr.build("BatteryDoorPrint", door)

    bay = Vector((0.040, 0.0075, B + 0.029))
    bm = bmesh.new()
    box(bm, (0.0095, 0.0060, B + 0.0115), (0.0705, 0.0080, B + 0.0465))
    box(bm, (0.0160, 0.0068, B + 0.0285), (0.0640, 0.0125, B + 0.0295))
    bay_ob = obj("BatteryBay", bm, "HO_PlasticDark", body, at=bay, smooth=False)
    bm = bmesh.new()
    box(bm, (0.0692, 0.0100, B + 0.0155), (0.0710, 0.0220, B + 0.0425))                  # series link (far end)
    cyl(bm, 0.0030, (0.0696, SLOT_B.y, SLOT_B.z), (0.0658, SLOT_B.y, SLOT_B.z), 14)      # B +
    tube(bm, coil((0.0693, SLOT_A.y, SLOT_A.z), (-1, 0, 0), 0.0045, 0.0028, 0.0035, 3.5, 12), 0.00035, 6)   # A -
    box(bm, (0.0090, 0.0100, SLOT_A.z - 0.005), (0.0108, 0.0220, SLOT_A.z + 0.005))      # A + terminal
    cyl(bm, 0.0030, (0.0104, SLOT_A.y, SLOT_A.z), (0.0142, SLOT_A.y, SLOT_A.z), 14)
    box(bm, (0.0090, 0.0100, SLOT_B.z - 0.005), (0.0108, 0.0220, SLOT_B.z + 0.005))      # B - terminal
    tube(bm, coil((0.0107, SLOT_B.y, SLOT_B.z), (1, 0, 0), 0.0045, 0.0028, 0.0035, 3.5, 12), 0.00035, 6)
    obj("BayContacts", bm, "HO_Chrome", bay_ob)
    bm = bmesh.new()
    plus(bm, (0.021, 0.0080, SLOT_A.z), "+Y", 0.0060, proud=0.0005, sink=0.0009)
    plus(bm, (0.059, 0.0080, SLOT_A.z), "+Y", 0.0060, proud=0.0005, sink=0.0009, minus=True)
    plus(bm, (0.059, 0.0080, SLOT_B.z), "+Y", 0.0060, proud=0.0005, sink=0.0009)
    plus(bm, (0.021, 0.0080, SLOT_B.z), "+Y", 0.0060, proud=0.0005, sink=0.0009, minus=True)
    obj("BayMarks", bm, "HO_PlasticLight", bay_ob, smooth=False)
    node("SlotA", bay_ob, SLOT_A)
    node("SlotB", bay_ob, SLOT_B, rot=Matrix.Rotation(math.radians(180), 3, "Y"))

    # ---------------------------------------------------------------- rating label (back) and the strap
    yl = YB + 0.0004
    pr = Print("RadioBack", "+Y", "HO_Label", density=20)
    pr.text("비상용 라디오", 0.0048, (-0.042, yl, B + 0.0340))
    pr.text("FM 88-108 MHz", 0.0030, (-0.042, yl, B + 0.0272))
    pr.text("AM 526.5-1606.5 kHz", 0.0030, (-0.042, yl, B + 0.0224))
    pr.text("건전지 AA 2개 · 손잡이 충전", 0.0033, (-0.042, yl, B + 0.0164))
    bm = bmesh.new()
    rplate(bm, "XZ", -0.072, -0.012, B + 0.012, B + 0.040, YB - 0.0004, YB + 0.0004, 0.0015)
    pr.wrap(obj("BackLabel", bm, pr.name, body, smooth=False))

    bm = bmesh.new()
    loop = catmull([(-0.0873, 0.0, B + 0.084), (-0.089, 0.007, B + 0.075), (-0.093, 0.010, B + 0.050), (-0.100, 0.009, 0.020),
                    (-0.112, 0.006, 0.0022), (-0.125, 0.0, 0.0022), (-0.114, -0.007, 0.0022), (-0.101, -0.010, 0.018),
                    (-0.093, -0.010, B + 0.050), (-0.089, -0.007, B + 0.075)], 6, closed=True)
    for p in loop:
        p.z = max(p.z, 0.0014)   # the spline may not dip under the table
    tube(bm, loop, 0.0011, 8, closed=True)
    obj("Strap", bm, "HO_Rubber", body)

    # ---------------------------------------------------------------- the two cells, resting beside the radio
    cell("BatteryA", root, (0.128, -0.010, 0.0080))
    cell("BatteryB", root, (0.128, 0.008, 0.0080))
    return root

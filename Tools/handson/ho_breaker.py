# Breaker.glb: a home distribution board (세대 분전반, no brand), 300 x 232 x 88 mm, surface mounted: its back is the wall
# plane (Blender y = 0), the front faces Blender -Y. A door with a smoked window hinges on the left edge. Behind it a
# white dead-front panel with one row of breakers: the main breaker (dark, 50 mm), the earth-leakage breaker with its
# yellow test button (50 mm) and four branch breakers (25 mm each), a label strip under them and a rating plate.
# Every lever is modelled ON (up, 28 degrees above level) and flips about its own X axis through the drum.
import math

import bmesh
from mathutils import Vector

from ho_kit import box, cut, cyl, dome, lathe, node, obj, prism, rplate, text, turned
from ho_print import Print

W, H, D = 0.300, 0.232, 0.078
X0, X1 = -W / 2, W / 2
YF = -D                     # front rim of the box
ROW = 0.138                 # height of the breaker row
FACE = -0.060               # the breaker noses
PIVOT = -0.054              # lever axes
TILT = 28.0                 # lever rest angle above level; off is the same angle below
HINGE = Vector((X0 - 0.002, YF - 0.0055, H / 2))
# name, lever name, x0, x1, body material, lever material, print material, lever width, lever length, lever offset, label
ROWS = [
    ("MainBreaker", "MainLever", -0.1025, -0.0525, "HO_PlasticDark", "HO_PlasticLight", "HO_PrintWhite", 0.016, 0.0195, 0.0, "주차단기"),
    ("RcdBreaker", "RcdLever", -0.0515, -0.0015, "HO_PlasticLight", "HO_PlasticDark", "HO_PrintDark", 0.014, 0.0185, -0.006, "누전차단기"),
    ("BranchBreaker1", "Branch1", -0.0005, 0.0245, "HO_PlasticLight", "HO_PlasticDark", "HO_PrintDark", 0.011, 0.0180, 0.0, "전등"),
    ("BranchBreaker2", "Branch2", 0.0255, 0.0505, "HO_PlasticLight", "HO_PlasticDark", "HO_PrintDark", 0.011, 0.0180, 0.0, "전열"),
    ("BranchBreaker3", "Branch3", 0.0515, 0.0765, "HO_PlasticLight", "HO_PlasticDark", "HO_PrintDark", 0.011, 0.0180, 0.0, "주방"),
    ("BranchBreaker4", "Branch4", 0.0775, 0.1025, "HO_PlasticLight", "HO_PlasticDark", "HO_PrintDark", 0.011, 0.0180, 0.0, "에어컨"),
]

LOOSE = []
LAYERS = [("%s<->BreakerPrint" % r[0], "legend stickers 0.15 mm above the face of the breaker") for r in ROWS]
FOCUS = ["MainBreaker", "RcdBreaker", "BranchBreaker4", "Labels", "BreakerPrint"]
POSES = [
    ("Cover", "euler", (0, 115, 0)), ("MainLever", "euler", (56, 0, 0)), ("RcdLever", "euler", (28, 0, 0)),
    ("Branch2", "euler", (56, 0, 0)), ("Branch4", "euler", (56, 0, 0)), ("TestButton", "move", (0, 0, -0.0015)),
]
LEVER = "flip: rotate about local X: 0 = on (up), +28 = tripped (level, the middle), +56 = off (down)"
API = [
    ("Breaker", "", "root on the wall plane under the middle of the box (the box hangs on Unity XY, front toward +Z)", "static"),
    ("Box", "Breaker", "the enclosure; parent of Conduits, Hinges, DeadFront, the six breaker bodies, BreakerRivets and BreakerPrint (the legends on the breaker faces: 켜짐, 꺼짐, 50A, 30A, 시험)", "static"),
    ("DeadFront", "Box", "white inner panel with the window for the breaker row; parent of WindowFrame, DeadFrontScrews, Labels (printed strip: 주차단기, 누전차단기, 전등, 전열, 주방, 에어컨) and RatingPlate (printed)", "static"),
    ("Cover", "Breaker", "door, origin on the hinge pin (left edge, mid height); parent of CoverWindow, CoverPrint, CoverSign, CoverSignBolt, CoverLatch", "swing: rotate about local Y: 0 = shut, +115 = open toward the viewer (use 0..+120)"),
    ("MainBreaker", "Box", "body of the main breaker (주차단기); parent of MainLever", "static"),
    ("MainLever", "MainBreaker", "lever of the main breaker, origin on its axis", LEVER),
    ("RcdBreaker", "Box", "body of the earth-leakage breaker (누전차단기); parent of RcdLever, TestButton", "static"),
    ("RcdLever", "RcdBreaker", "lever of the earth-leakage breaker", LEVER),
    ("TestButton", "RcdBreaker", "yellow test button (시험), origin on the face", "press: localPosition.z -0.0015 m from rest, then back"),
    ("BranchBreaker1", "Box", "branch breaker body 1 (label 전등); 2 = 전열, 3 = 주방, 4 = 에어컨; each is the parent of its lever", "static"),
    ("Branch1", "BranchBreaker1", "lever of branch 1", LEVER),
    ("Branch2", "BranchBreaker2", "lever of branch 2", LEVER),
    ("Branch3", "BranchBreaker3", "lever of branch 3", LEVER),
    ("Branch4", "BranchBreaker4", "lever of branch 4", LEVER),
]


def breaker(parent, pr, name, lever, x0, x1, body_mat, lever_mat, print_mat, lw, ll, off):
    xc = (x0 + x1) / 2
    lx = xc + off
    bm = bmesh.new()
    prism(bm, [(-0.005, ROW - 0.045), (-0.046, ROW - 0.045), (-0.046, ROW - 0.024), (FACE, ROW - 0.021),
               (FACE, ROW + 0.021), (-0.046, ROW + 0.024), (-0.046, ROW + 0.045), (-0.005, ROW + 0.045)], "YZ", x0, x1)
    body = obj(name, bm, body_mat, parent, at=(xc, FACE, ROW), bevel=0.0012, segs=2, edge=0.0003)
    c = bmesh.new()
    box(c, (lx - lw / 2 - 0.0012, FACE - 0.002, ROW - 0.0125), (lx + lw / 2 + 0.0012, -0.0475, ROW + 0.0125))
    cut(body, c)
    piv = Vector((lx, PIVOT, ROW))
    bm = bmesh.new()
    cyl(bm, 0.0068, piv - Vector((lw / 2, 0, 0)), piv + Vector((lw / 2, 0, 0)), 20)
    vs = box(bm, (lx - lw / 2 + 0.0008, PIVOT - ll, ROW - 0.0034), (lx + lw / 2 - 0.0008, PIVOT - 0.003, ROW + 0.0034))
    turned(bm, vs, math.radians(-TILT), "X", piv)
    obj(lever, bm, lever_mat, body, at=piv, bevel=0.0008, segs=2)
    for s, z in (("켜짐", ROW + 0.0168), ("꺼짐", ROW - 0.0168)):
        pr.text(s, 0.0034, (lx, FACE, z), print_mat)
        pr.patch(ground=body_mat)
    return body, xc


def build():
    root = node("Breaker")
    # ---------------------------------------------------------------- enclosure
    bm = bmesh.new()
    box(bm, (X0, YF, 0), (X1, 0, H))
    bx = obj("Box", bm, "HO_PlasticLight", root, at=(0, 0, 0), bevel=0.005, segs=3, edge=0.0005)
    c = bmesh.new()
    box(c, (X0 + 0.010, YF - 0.002, 0.010), (X1 - 0.010, -0.006, H - 0.010))
    cut(bx, c)
    bm = bmesh.new()
    for x in (-0.075, 0.075):
        lathe(bm, [(0, 0), (0.0135, 0), (0.0135, 0.012), (0.0112, 0.013), (0.0112, 0.038), (0.0098, 0.038), (0.0098, 0.030), (0, 0.030)],
              (x, -0.036, H - 0.002), (0, 0, 1), 24)
    obj("Conduits", bm, "HO_PlasticGrey", bx)
    bm = bmesh.new()   # the box half of the two hinges
    for zc in (0.050, H - 0.050):
        for za, zb in ((zc - 0.026, zc - 0.0125), (zc + 0.0125, zc + 0.026)):
            cyl(bm, 0.0045, (HINGE.x, HINGE.y, za), (HINGE.x, HINGE.y, zb), 16)
            box(bm, (X0 - 0.0060, YF - 0.0055, za + 0.001), (X0 - 0.0006, YF + 0.010, zb - 0.001))
            box(bm, (X0 - 0.0050, YF + 0.001, za + 0.0016), (X0 + 0.002, YF + 0.009, zb - 0.0016))
    obj("Hinges", bm, "HO_PlasticGrey", bx)

    # ---------------------------------------------------------------- dead front, labels
    bm = bmesh.new()
    box(bm, (X0 + 0.0085, -0.053, 0.0085), (X1 - 0.0085, -0.050, H - 0.0085))
    dead = obj("DeadFront", bm, "HO_PlasticWhite", bx, at=(0, -0.053, H / 2), edge=0.0004, smooth=False)
    c = bmesh.new()
    box(c, (-0.1040, -0.056, ROW - 0.0235), (0.1040, -0.047, ROW + 0.0235))
    cut(dead, c)
    bm = bmesh.new()
    rplate(bm, "XZ", -0.1090, 0.1090, ROW - 0.0285, ROW + 0.0285, -0.0548, -0.0522, 0.003, 4)
    frame = obj("WindowFrame", bm, "HO_PlasticWhite", dead, bevel=0.0006, segs=2)
    c = bmesh.new()
    box(c, (-0.1034, -0.058, ROW - 0.0229), (0.1034, -0.049, ROW + 0.0229))
    cut(frame, c)
    bm = bmesh.new()
    for x in (X0 + 0.026, X1 - 0.026):
        for z in (0.024, H - 0.024):
            dome(bm, 0.0036, 0.0018, (x, -0.0528, z), (0, -1, 0), 14, 3)
    obj("DeadFrontScrews", bm, "HO_Chrome", dead)
    lab = Print("BreakerLabels", "-Y", "HO_Label", density=12)       # the strip under the row, filled in the loop below
    rate = Print("BreakerRating", "-Y", "HO_Label", density=12)
    rate.text("세대 분전반", 0.0085, (0, -0.0535, 0.0485))
    rate.text("단상 220V 60Hz", 0.0055, (0, -0.0535, 0.0355))
    bm = bmesh.new()
    rplate(bm, "XZ", -0.062, 0.062, 0.026, 0.060, -0.0535, -0.0525, 0.002, 3)
    rate.wrap(obj("RatingPlate", bm, rate.name, dead, smooth=False))

    # ---------------------------------------------------------------- the breakers
    rivets = bmesh.new()
    pr = Print("BreakerFaces", "-Y", "HO_PlasticLight", density=24)  # every legend on a breaker face is one sticker
    for name, lever, x0, x1, body_mat, lever_mat, print_mat, lw, ll, off, label in ROWS:
        body, xc = breaker(bx, pr, name, lever, x0, x1, body_mat, lever_mat, print_mat, lw, ll, off)
        if name == "MainBreaker":
            pr.text("50A", 0.0036, (xc + 0.0170, FACE, ROW), print_mat)
            pr.patch(ground=body_mat)
        if name == "RcdBreaker":
            pr.text("30A", 0.0036, (xc - 0.0190, FACE, ROW), print_mat)
            pr.patch(ground=body_mat)
            pr.text("시험", 0.0034, (xc + 0.0150, FACE, ROW - 0.0040), print_mat)
            pr.patch(ground=body_mat)
            bp = Vector((xc + 0.0150, FACE, ROW + 0.0050))
            bm = bmesh.new()
            rplate(bm, "XZ", bp.x - 0.0042, bp.x + 0.0042, bp.z - 0.0032, bp.z + 0.0032, FACE - 0.0024, FACE + 0.0016, 0.0012, 3)
            obj("TestButton", bm, "HO_PlasticYellow", body, at=bp, bevel=0.0004, segs=2)
        for x, z in ((x0 + 0.0034, ROW + 0.0172), (x1 - 0.0034, ROW - 0.0172)):
            dome(rivets, 0.0015, 0.0008, (x, FACE + 0.0003, z), (0, -1, 0), 10, 2)
        lab.text(label, 0.0058 if len(label) < 4 else 0.0050, (xc, -0.0535, 0.0930))
    bm = bmesh.new()
    rplate(bm, "XZ", -0.1040, 0.1040, 0.0820, 0.1040, -0.0535, -0.0525, 0.0012, 3)
    lab.wrap(obj("Labels", bm, lab.name, dead, smooth=False))
    pr.build("BreakerPrint", bx)
    obj("BreakerRivets", rivets, "HO_Chrome", bx)

    # ---------------------------------------------------------------- the door
    yo, yi = YF - 0.0095, YF - 0.0015      # outer and inner face of the door
    bm = bmesh.new()
    box(bm, (X0, yo, 0.002), (X1, yi, H - 0.002))
    for zc in (0.050, H - 0.050):
        cyl(bm, 0.0045, (HINGE.x, HINGE.y, zc - 0.012), (HINGE.x, HINGE.y, zc + 0.012), 16)
        box(bm, (HINGE.x, yo + 0.0012, zc - 0.011), (X0 + 0.004, yi - 0.0012, zc + 0.011))
    cover = obj("Cover", bm, "HO_PlasticLight", root, at=HINGE, bevel=0.0025, segs=3, edge=0.0005)
    c = bmesh.new()
    rplate(c, "XZ", -0.112, 0.112, 0.064, H - 0.042, yo - 0.002, yi + 0.002, 0.006)
    cut(cover, c)
    bm = bmesh.new()
    box(bm, (-0.1145, yo + 0.0022, 0.0615), (0.1145, yi - 0.0022, H - 0.0395))
    obj("CoverWindow", bm, "HO_Smoke", cover, smooth=False)
    bm = bmesh.new()
    text(bm, "세대 분전반", 0.0125, (0, yo, H - 0.0215))
    obj("CoverPrint", bm, "HO_PrintDark", cover, smooth=False)
    sx, sz = X0 + 0.026, 0.0200
    bm = bmesh.new()
    prism(bm, [(sx - 0.0155, sz), (sx + 0.0155, sz), (sx, sz + 0.0268)], "XZ", yo - 0.0006, yo + 0.0008)
    sign = obj("CoverSign", bm, "HO_PlasticYellow", cover, bevel=0.0003, segs=1, smooth=False)
    bm = bmesh.new()
    prism(bm, [(sx + 0.0012, sz + 0.0195), (sx - 0.0042, sz + 0.0098), (sx - 0.0006, sz + 0.0098), (sx - 0.0022, sz + 0.0030),
               (sx + 0.0042, sz + 0.0126), (sx + 0.0006, sz + 0.0126)], "XZ", yo - 0.0011, yo + 0.0002)
    obj("CoverSignBolt", bm, "HO_PrintDark", sign, smooth=False)
    bm = bmesh.new()
    rplate(bm, "XZ", X1 - 0.0230, X1 - 0.0070, H / 2 - 0.019, H / 2 + 0.019, yo - 0.0032, yo + 0.0010, 0.003)
    for k in range(5):
        z = H / 2 - 0.010 + k * 0.005
        box(bm, (X1 - 0.0205, yo - 0.0040, z - 0.0008), (X1 - 0.0095, yo - 0.0024, z + 0.0008))
    obj("CoverLatch", bm, "HO_PlasticGrey", cover, bevel=0.0005, segs=2)
    return root

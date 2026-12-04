# Flashlight.glb: a two-cell (AA) hand torch, no brand, 158 mm long, lying on the table along X with the head toward
# Blender -X (Unity +X). The body is a real tube: with the tail cap off the cells slide in from the tail, + first.
# Head: knurled ring, chrome reflector, bulb, lens. Top: a slide switch (forward = on). Tail: screw cap with the spring.
import math

import bmesh
from mathutils import Vector

from ho_cell import cell
from ho_kit import LAMPS, box, coil, cut, cyl, lathe, node, obj, ring_gear, rplate, tube
from ho_print import Print

AZ = 0.0190                       # height of the axis: the head ring rests on the table
O = Vector((0, 0, AZ))
AX = Vector((1, 0, 0))            # along the body, head -> tail
CONTACT_X = -0.0500               # tip of the bulb contact inside the tube
SLOT_A = Vector((CONTACT_X + 0.02525, 0, AZ))
SLOT_B = SLOT_A + Vector((0.0505, 0, 0))
SW_OFF, SW_ON = -0.0150, -0.0220  # centre of the slider
CAP_X = 0.0440                    # open rim of the tail cap

LOOSE = ["BatteryA", "BatteryB"]
LAYERS = [("Body<->BodyPrint", "two stickers that follow the tube 0.15 mm above it: the on / off legend and the cell diagram")]
FOCUS = ["Body"]
POSES = [
    ("TailCap", "euler", (720, 0, 0)), ("TailCap", "move", (-0.055, 0, 0)), ("Switch", "to", "SwitchOn"),
    ("BatteryA", "at", "SlotA"),
]
API = [
    ("Flashlight", "", "root on the table under the middle of the torch; the torch lies along Unity X, head toward +X", "static"),
    ("Body", "Flashlight", "hollow tube (yellow), origin on the body axis; parent of Grip, BodyPrint (printed: 켜짐 / 꺼짐 beside the switch, a cell diagram with + toward the head on the front side), SwitchBezel, Switch, SwitchOff, SwitchOn, Head, SlotA, SlotB", "static"),
    ("Head", "Body", "head shell with the knurled ring, origin on the axis; parent of Reflector, BulbBase, Bulb, Lens", "static"),
    ("Lens", "Head", "front glass", "static"),
    ("Bulb", "Head", "the lamp, exported OFF (pale frosted glass, no emission)", "lamp: on = set the renderer's material to studio.Glow(sRGB #FFF2C8 (warm white), about 3); off = put the imported material back. Never URP Unlit, never Shader.Find"),
    ("Switch", "Body", "slide switch on top, origin at its centre", "slide: localPosition = SwitchOff.localPosition (rest) or SwitchOn.localPosition (0.007 m toward the head, local +X)"),
    ("SwitchOff", "Body", "empty: slider position, off", "marker"),
    ("SwitchOn", "Body", "empty: slider position, on", "marker"),
    ("TailCap", "Flashlight", "screw cap, origin on the axis at its open rim; parent of Spring", "unscrew: rotate about local X (any number of turns), then slide along local -X: free of the thread after 0.016 m; TailCapOff marks a pose clear of the tube"),
    ("TailCapOff", "Flashlight", "empty: the cap held 0.055 m behind the tube, same rotation", "marker"),
    ("Spring", "TailCap", "contact spring and its seat inside the cap", "static"),
    ("SlotA", "Body", "empty: seated pose of the cell next to the head (+ toward the head)", "marker: battery.SetPositionAndRotation(slot.position, slot.rotation)"),
    ("SlotB", "Body", "empty: seated pose of the cell next to the tail (+ toward the head)", "marker; seat SlotA first: both cells enter from the tail end"),
    ("BatteryA", "Flashlight", "AA cell lying in front of the torch, origin at its middle, + nub toward its local +X", "free; the wrong way round is the slot rotation times Euler(0,180,0)"),
    ("BatteryB", "Flashlight", "second AA cell", "free"),
]


def build():
    root = node("Flashlight")
    # ---------------------------------------------------------------- body tube
    bm = bmesh.new()
    lathe(bm, [(0.0082, -0.0500), (0.0112, -0.0500), (0.0112, -0.0400), (0.0125, -0.0394), (0.0125, 0.0428),
               (0.0112, 0.0434), (0.0112, 0.0560), (0.0082, 0.0560)], O, AX, 40, closed=True)
    for x in (0.0462, 0.0492, 0.0522):                                                    # thread
        lathe(bm, [(0.0104, x - 0.0009), (0.0119, x), (0.0104, x + 0.0009)], O, AX, 40, closed=True)
    body = obj("Body", bm, "HO_PlasticYellow", root, at=O)

    bm = bmesh.new()
    ring_gear(bm, 0.0135, 0.0129, 0.0121, 30, (0.0045, 0, AZ), (0.0405, 0, AZ))
    obj("Grip", bm, "HO_Rubber", body)

    # Print: two stickers that follow the tube (sheet: u along the body, v the arc length round it, 0 at the front).
    # On top the on / off legend beside the switch; on the front side a cell outline with its + nub toward the head.
    rb = 0.0125
    pr = Print("TorchBody", ((1, 0, 0), (0, 0, 1), (0, -1, 0)), "HO_PlasticYellow", density=24, cyl=(O, rb))
    vt = rb * math.pi / 2                                                                 # the top of the tube
    pr.text("켜짐", 0.0034, (-0.0346, vt))
    pr.patch()
    pr.text("꺼짐", 0.0034, (-0.0020, vt))
    pr.patch()
    pr.plus((-0.0352, 0.0), 0.0044)
    pr.plus((-0.0085, 0.0), 0.0044, minus=True)
    out_ = [(-0.0124, -0.0034), (-0.0124, 0.0034), (-0.0304, 0.0034), (-0.0304, 0.0018), (-0.0317, 0.0018),
            (-0.0317, -0.0018), (-0.0304, -0.0018), (-0.0304, -0.0034)]                    # cell outline, + nub at the head
    in_ = [(-0.0135, -0.0023), (-0.0135, 0.0023), (-0.0293, 0.0023), (-0.0293, 0.0007), (-0.0306, 0.0007),
           (-0.0306, -0.0007), (-0.0293, -0.0007), (-0.0293, -0.0023)]
    pr.poly(out_, hole=in_)
    pr.patch()
    pr.build("BodyPrint", body)

    # ---------------------------------------------------------------- switch
    bm = bmesh.new()
    rplate(bm, "XY", -0.0290, -0.0080, -0.0058, 0.0058, AZ + 0.0105, AZ + 0.0140, 0.0030)
    bezel = obj("SwitchBezel", bm, "HO_PlasticDark", body, at=(-0.0185, 0, AZ + 0.0125), bevel=0.0005, segs=2)
    c = bmesh.new()
    rplate(c, "XY", -0.0265, -0.0105, -0.0029, 0.0029, AZ + 0.0128, AZ + 0.0150, 0.0010, 3)
    cut(bezel, c)
    off = Vector((SW_OFF, 0, AZ + 0.0140))
    bm = bmesh.new()
    box(bm, (SW_OFF - 0.0038, -0.0024, AZ + 0.0124), (SW_OFF + 0.0038, 0.0024, AZ + 0.0160))
    for dx in (-0.0022, 0.0, 0.0022):
        box(bm, (SW_OFF + dx - 0.0005, -0.0020, AZ + 0.0156), (SW_OFF + dx + 0.0005, 0.0020, AZ + 0.0168))
    obj("Switch", bm, "HO_PlasticRed", body, at=off, bevel=0.0003, segs=1)
    node("SwitchOff", body, off)
    node("SwitchOn", body, (SW_ON, 0, off.z))

    # ---------------------------------------------------------------- head
    bm = bmesh.new()
    lathe(bm, [(0.0116, -0.0402), (0.0140, -0.0402), (0.0140, -0.0520), (0.0178, -0.0700), (0.0178, -0.0925),
               (0.0150, -0.0925), (0.0150, -0.0908), (0.0160, -0.0908), (0.0160, -0.0700), (0.0116, -0.0530)],
          O, AX, 40, closed=True)
    ring_gear(bm, 0.0190, 0.0183, 0.0170, 24, (-0.0905, 0, AZ), (-0.0760, 0, AZ))
    head = obj("Head", bm, "HO_PlasticDark", body, at=(-0.0402, 0, AZ))

    r0, r1, xb, xr = 0.0042, 0.0143, -0.0610, -0.0885
    bowl = [(r, xb + (xr - xb) * (r * r - r0 * r0) / (r1 * r1 - r0 * r0)) for r in (0.0143, 0.0128, 0.0110, 0.0090, 0.0068, 0.0042)]
    bm = bmesh.new()
    lathe(bm, [(0, -0.0535), (0.0105, -0.0535), (0.0152, -0.0700), (0.0152, -0.0885)] + bowl + [(0, xb)], O, AX, 40)
    cyl(bm, 0.0078, (-0.0545, 0, AZ), (-0.0525, 0, AZ), 24)                              # contact plate
    cyl(bm, 0.0032, (-0.0540, 0, AZ), (CONTACT_X, 0, AZ), 16)                            # contact stud
    obj("Reflector", bm, "HO_Chrome", head)
    bm = bmesh.new()
    cyl(bm, 0.0042, (-0.0605, 0, AZ), (-0.0628, 0, AZ), 20)
    obj("BulbBase", bm, "HO_Brass", head)
    bm = bmesh.new()
    lathe(bm, [(0, -0.0600), (0.0030, -0.0600), (0.0034, -0.0635), (0.0034, -0.0668), (0.0028, -0.0690),
               (0.0015, -0.0702), (0, -0.0706)], O, AX, 20)
    obj("Bulb", bm, LAMPS["Bulb"][0], head, at=(-0.0650, 0, AZ))                         # exported off
    bm = bmesh.new()
    cyl(bm, 0.0156, (-0.0903, 0, AZ), (-0.0890, 0, AZ), 40)
    obj("Lens", bm, "HO_Glass", head, at=(-0.0896, 0, AZ))

    # ---------------------------------------------------------------- tail cap and spring
    rim = Vector((CAP_X, 0, AZ))
    bm = bmesh.new()
    lathe(bm, [(0, 0.0655), (0.0126, 0.0655), (0.0138, 0.0643), (0.0138, CAP_X), (0.0122, CAP_X), (0.0122, 0.0600),
               (0, 0.0600)], O, AX, 40)
    ring_gear(bm, 0.0150, 0.0144, 0.0132, 22, (0.0470, 0, AZ), (0.0625, 0, AZ))
    arc = [Vector((0.0650 + 0.0062 * math.sin(a), 0, AZ - 0.0046 * math.cos(a))) for a in (math.pi * k / 10 for k in range(11))]
    tube(bm, arc, 0.0011, 8)                                                              # lanyard lug
    cap = obj("TailCap", bm, "HO_PlasticDark", root, at=rim)
    node("TailCapOff", root, rim + Vector((0.055, 0, 0)))
    bm = bmesh.new()
    cyl(bm, 0.0090, (0.0606, 0, AZ), (0.0592, 0, AZ), 24)
    tube(bm, coil((0.0596, 0, AZ), (-1, 0, 0), 0.0062, 0.0034, 0.0082, 4.0, 12), 0.00045, 6)
    obj("Spring", bm, "HO_Chrome", cap, at=(0.0600, 0, AZ))

    node("SlotA", body, SLOT_A)
    node("SlotB", body, SLOT_B)
    cell("BatteryA", root, (-0.004, -0.040, 0.0080))
    cell("BatteryB", root, (0.008, -0.058, 0.0080))
    return root

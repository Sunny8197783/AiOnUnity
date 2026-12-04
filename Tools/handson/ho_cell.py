# One AA cell (14.5 x 50.5 mm, no brand), shared by the radio and the flashlight: the jacket, the two metal ends and the
# printed marks are four nodes (one material each). The cell lies along its own X axis with identity rotation: the
# + nub points to Blender -X, which is Unity +X after import. Its origin is the middle of the cell.
import math

import bmesh
from mathutils import Vector

from ho_kit import lathe, obj, plus

LENGTH = 0.0505
RADIUS = 0.00725


def cell(name, parent, at):
    c = Vector(at)
    ax = Vector((-1, 0, 0))  # toward the + end
    bm = bmesh.new()
    lathe(bm, [(0, -0.0243), (0.0063, -0.0243), (0.0070, -0.0240), (RADIUS, -0.0234), (RADIUS, 0.0214), (0.0070, 0.0220),
               (0.0062, 0.0223), (0, 0.0223)], c, ax, 24)
    body = obj(name, bm, "HO_PlasticBlue", parent, at=c)
    bm = bmesh.new()
    lathe(bm, [(0, 0.0218), (0.0052, 0.0218), (0.0052, 0.0233), (0.0049, 0.0236), (0.00275, 0.0236), (0.00275, 0.0249),
               (0.00245, 0.02525), (0, 0.02525)], c, ax, 24)
    obj(name + "Plus", bm, "HO_Chrome", body)
    bm = bmesh.new()
    lathe(bm, [(0, -0.02525), (0.0056, -0.02525), (0.0060, -0.0249), (0.0060, -0.0238), (0, -0.0238)], c, ax, 24)
    obj(name + "Minus", bm, "HO_Chrome", body)
    # the print: a light band at the + end, three + signs and three bars round the jacket (one always faces the eye)
    bm = bmesh.new()
    lathe(bm, [(0.0069, 0.0126), (0.00765, 0.0130), (0.00765, 0.0186), (0.0069, 0.0190)], c, ax, 24, closed=True)
    for k in range(3):
        a = math.radians(90 + 120 * k)
        n = Vector((0, math.cos(a), math.sin(a)))
        u = Vector((0, -math.sin(a), math.cos(a)))
        plus(bm, c + ax * 0.0045 + n * RADIUS, (ax * -1, u, n), 0.0052, proud=0.00045, sink=0.0006)
        plus(bm, c - ax * 0.0140 + n * RADIUS, (ax * -1, u, n), 0.0052, proud=0.00045, sink=0.0006, minus=True)
    obj(name + "Mark", bm, "HO_PrintWhite", body)
    return body

# First-person preview of KoreanExtinguisherHeld as the game holds it (QA for build_held.py): opens the work .blend,
# places "Model" and "NozzleKit" where Story/Extinguisher/HeldKit.cs puts them in the camera's space (Unity numbers,
# converted), draws the hose the way HoseMesh.cs does (a cubic Bezier between the fitting and the nozzle with a sag),
# and renders a corridor-ish frame with EEVEE.
#   blender -b --factory-startup -P Tools/extinguisher/preview_held.py -- <held.blend> <out.png> [json params]
import json
import math
import sys

import bmesh
import bpy
from mathutils import Matrix, Vector

ARGS = sys.argv[sys.argv.index("--") + 1:]
BLEND, OUT = ARGS[0], ARGS[1]
import os
with open(os.path.join(os.path.dirname(os.path.abspath(__file__)), "pose.json"), encoding="utf-8") as f:
    P = json.load(f)
P.update(pitch=14, sag=0.1, pin=0.0, squeeze=0.0)
if len(ARGS) > 2:
    P.update(json.loads(ARGS[2]))

bpy.ops.wm.open_mainfile(filepath=BLEND)
sc = bpy.context.scene

M3 = Matrix(((-1, 0, 0), (0, 0, -1), (0, 1, 0)))  # Unity coordinates -> Blender coordinates
M4 = M3.to_4x4()


def u_euler(x, y, z):
    """Unity Quaternion.Euler as a matrix (Z, then X, then Y)."""
    return Matrix.Rotation(math.radians(y), 4, "Y") @ Matrix.Rotation(math.radians(x), 4, "X") @ Matrix.Rotation(math.radians(z), 4, "Z")


def u_trs(pos, rot, s=1.0):
    return Matrix.Translation(Vector(pos)) @ rot @ Matrix.Scale(s, 4)


def to_blender(mu):
    return M4 @ mu @ M4.inverted()


cam_u = u_trs((0, 1.62, 0), u_euler(P["pitch"], 0, 0))
model_u = cam_u @ u_trs(P["hold"], u_euler(*P["tilt"]), P["scale"]) @ u_trs((0, 0, 0), u_euler(0, P["yaw"], 0))
nozzle_u = cam_u @ u_trs(P["nozzle"], Matrix.Identity(4))

bpy.data.objects["Model"].matrix_world = to_blender(model_u)
bpy.data.objects["NozzleKit"].matrix_world = to_blender(nozzle_u)
bpy.context.view_layer.update()

# press the lever / pull the pin, as the game does
lever = bpy.data.objects["Lever"]
lever.rotation_euler[1] += math.radians(9 * P["squeeze"])
pin = bpy.data.objects["Pin"]
pin.location.y -= 0.045 * P["pin"]
bpy.context.view_layer.update()

# the hose
W = lambda n: bpy.data.objects[n].matrix_world.translation.copy()
p0, d0 = W("HoseOut"), (W("HoseOutDir") - W("HoseOut")).normalized()
p3, d3 = W("HoseIn"), (W("HoseInDir") - W("HoseIn")).normalized()
span = (p3 - p0).length
down = Vector((0, 0, -1))
p1 = p0 + d0 * span * 0.45 + down * P["sag"]
p2 = p3 + d3 * span * 0.45 + down * P["sag"] * 0.6
bm = bmesh.new()
rings = []
N, S, R = 24, 12, 0.0105
prev_side = None
for i in range(N + 1):
    t = i / N
    c = (1 - t) ** 3 * p0 + 3 * (1 - t) ** 2 * t * p1 + 3 * (1 - t) * t * t * p2 + t ** 3 * p3
    tan = (3 * (1 - t) ** 2 * (p1 - p0) + 6 * (1 - t) * t * (p2 - p1) + 3 * t * t * (p3 - p2)).normalized()
    side = tan.cross(Vector((0, 0, 1)))
    if side.length < 1e-4:
        side = tan.cross(Vector((1, 0, 0)))
    side.normalize()
    up = side.cross(tan)
    rings.append([bm.verts.new(c + (side * math.cos(2 * math.pi * k / S) + up * math.sin(2 * math.pi * k / S)) * R) for k in range(S)])
for a, b in zip(rings, rings[1:]):
    for k in range(S):
        bm.faces.new((a[k], a[(k + 1) % S], b[(k + 1) % S], b[k]))
me = bpy.data.meshes.new("Hose")
bm.to_mesh(me)
me.shade_smooth()
hose = bpy.data.objects.new("Hose", me)
sc.collection.objects.link(hose)
hm = bpy.data.materials.new("Hose")
bsdf = next(n for n in hm.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
bsdf.inputs["Base Color"].default_value = (0.02, 0.02, 0.022, 1)
bsdf.inputs["Roughness"].default_value = 0.6
me.materials.append(hm)

# a corridor: floor, walls, a pile of boxes with a warm glow (the fire) ahead
def box(name, loc_u, size_u, color, emit=0.0):
    bpy.ops.mesh.primitive_cube_add(size=1)
    ob = bpy.context.active_object
    ob.name = name
    ob.matrix_world = to_blender(Matrix.Translation(Vector(loc_u)) @ Matrix.Diagonal((*size_u, 1)))
    m = bpy.data.materials.new(name)
    b = next(n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
    b.inputs["Base Color"].default_value = (*color, 1)
    b.inputs["Roughness"].default_value = 0.8
    if emit:
        b.inputs["Emission Color"].default_value = (1.0, 0.45, 0.12, 1)
        b.inputs["Emission Strength"].default_value = emit
    ob.data.materials.append(m)
    return ob


box("Floor", (0, -0.05, 3), (3, 0.1, 10), (0.32, 0.31, 0.3))
box("WallL", (-1.2, 1.3, 3), (0.1, 2.6, 10), (0.55, 0.54, 0.5))
box("WallR", (1.2, 1.3, 3), (0.1, 2.6, 10), (0.55, 0.54, 0.5))
box("Ceil", (0, 2.6, 3), (3, 0.1, 10), (0.6, 0.6, 0.6))
box("Boxes", (0.1, 0.25, 3.0), (0.6, 0.5, 0.5), (0.45, 0.32, 0.2))
box("Flame", (0.1, 0.75, 3.0), (0.35, 0.5, 0.2), (1, 0.5, 0.1), emit=25)

def light(name, loc_u, kind, energy, color, size=0.1):
    ld = bpy.data.lights.new(name, kind)
    ld.energy = energy
    ld.color = color
    ld.shadow_soft_size = size
    ob = bpy.data.objects.new(name, ld)
    ob.location = M3 @ Vector(loc_u)
    sc.collection.objects.link(ob)
    return ob


light("Fire", (0.1, 1.0, 2.8), "POINT", 120, (1, 0.55, 0.25), 0.3)
light("Ceiling", (0, 2.45, 0.8), "AREA", 60, (0.9, 0.95, 1.0), 1.0)
light("Fill", (0.0, 1.5, -0.6), "POINT", 6, (1, 0.95, 0.9), 0.2)

cam = bpy.data.objects.new("Cam", bpy.data.cameras.new("Cam"))
sc.collection.objects.link(cam)
fwd = M3 @ (cam_u.to_3x3() @ Vector((0, 0, 1)))
cam.matrix_world = Matrix.Translation(M3 @ cam_u.translation) @ fwd.to_track_quat("-Z", "Y").to_matrix().to_4x4()  # Blender cameras look down -Z
cam.data.sensor_fit = "VERTICAL"
cam.data.angle_y = math.radians(70)
cam.data.clip_start = 0.05
sc.camera = cam
try:
    sc.render.engine = "BLENDER_EEVEE"
except TypeError:
    sc.render.engine = "BLENDER_EEVEE_NEXT"
sc.render.resolution_x, sc.render.resolution_y = 1280, 720
sc.view_settings.view_transform = "AgX"
sc.world = sc.world or bpy.data.worlds.new("W")
sc.render.filepath = OUT
bpy.ops.render.render(write_still=True)
print("@@ rendered", OUT)

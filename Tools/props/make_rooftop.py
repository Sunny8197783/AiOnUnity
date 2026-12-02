"""
Builds the rooftop clutter for the town's realism pass in Blender (no third-party content): a Korean villa's stainless
water tank on its steel stand, a TV aerial on a guyed mast, a mushroom vent pipe, a 장독대 (glazed onggi jars of three
sizes on a low concrete plinth) and a folding clothes-drying rack with towels. Box-projected UVs at 1 UV unit
per metre over small tiling textures made here (brushed stainless, galvanised steel, grey paint), metal-rough packed
the glTF way (G roughness, B metal). Origin at the bottom centre, front on Blender -Y. Exports <name>.glb with one
node <name>_lod0.

  blender -b --factory-startup --python-exit-code 1 -P Tools/props/make_rooftop.py -- <out_dir> [name ...]
"""
import bpy, bmesh, sys, os, math, json, random
import numpy as np
from mathutils import Vector, Matrix


# ---------------------------------------------------------------- textures (tiling, 256 px, made with numpy)

def _noise(n, seed, scale):
    rng = np.random.default_rng(seed)
    g = rng.random((n // scale + 2, n // scale + 2))
    # bilinear upsample, wrapped so the tile repeats without a seam
    g[-2:, :] = g[:2, :]
    g[:, -2:] = g[:, :2]
    y, x = np.mgrid[0:n, 0:n] / scale
    x0, y0 = x.astype(int), y.astype(int)
    fx, fy = x - x0, y - y0
    a = g[y0, x0] * (1 - fx) + g[y0, x0 + 1] * fx
    b = g[y0 + 1, x0] * (1 - fx) + g[y0 + 1, x0 + 1] * fx
    return a * (1 - fy) + b * fy


def _image(name, rgb, data):
    n = rgb.shape[0]
    img = bpy.data.images.new(name, n, n, alpha=False)
    # colour space first: changing it later regenerates a generated image's buffer (black)
    img.colorspace_settings.name = "Non-Color" if data else "sRGB"
    px = np.ones((n, n, 4), np.float32)
    px[..., :3] = rgb
    img.pixels.foreach_set(px.ravel())
    img.update()
    img.pack()
    return img


def make_material(name, kind):
    n = 256
    if kind == "stainless":
        streak = _noise(n, 1, 1)[:, :1].repeat(n, 1) * 0.6 + _noise(n, 2, 4) * 0.4  # horizontal brushing
        base = 0.62 + 0.08 * (streak - 0.5)          # linear-ish albedo of steel (sRGB ~205)
        rough = 0.28 + 0.14 * streak + 0.1 * _noise(n, 3, 32)
        metal = np.ones_like(base)
        col = np.stack([base, base, base * 1.01], -1)
    elif kind == "galvanised":
        mott = _noise(n, 4, 16) * 0.6 + _noise(n, 5, 4) * 0.4
        base = 0.42 + 0.12 * (mott - 0.5)
        rough = 0.5 + 0.2 * mott
        metal = np.ones_like(base)
        col = np.stack([base, base * 1.0, base * 0.98], -1)
    elif kind == "aluminium":
        mott = _noise(n, 6, 8)
        base = 0.7 + 0.06 * (mott - 0.5)
        rough = 0.35 + 0.15 * mott
        metal = np.ones_like(base)
        col = np.stack([base, base, base], -1)
    elif kind == "onggi":
        # dark brown onggi glaze: glossy, mottled where it pooled in the kiln, a few lighter flecks
        mott = _noise(n, 11, 8) * 0.6 + _noise(n, 12, 2) * 0.4
        base = 0.032 + 0.018 * (mott - 0.5)
        rough = 0.22 + 0.16 * _noise(n, 13, 16)
        metal = np.zeros_like(base)
        col = np.stack([base * 1.55, base * 0.78, base * 0.42], -1)
    elif kind == "concrete":
        mott = _noise(n, 14, 16) * 0.5 + _noise(n, 15, 2) * 0.5
        base = 0.3 + 0.08 * (mott - 0.5)
        rough = 0.82 + 0.1 * mott
        metal = np.zeros_like(base)
        col = np.stack([base, base * 0.98, base * 0.95], -1)
    elif kind == "cloth":
        # towels: soft pastel bands 25 cm apart along the hanging direction (box UVs, so each towel gets its own colours)
        y = np.arange(n)[:, None].repeat(n, 1)
        band = (y // 64) % 4
        pal = np.array([[0.62, 0.42, 0.40], [0.40, 0.50, 0.62], [0.72, 0.68, 0.55], [0.48, 0.60, 0.48]])
        weave = 0.92 + 0.08 * _noise(n, 16, 1)
        col = pal[band] * weave[..., None]
        rough = 0.9 + 0.05 * _noise(n, 17, 4)
        metal = np.zeros_like(rough)
    else:  # weathered dark grey paint on steel (stands, flanges)
        mott = _noise(n, 7, 16) * 0.7 + _noise(n, 8, 2) * 0.3
        base = 0.09 + 0.03 * (mott - 0.5)
        rough = 0.55 + 0.2 * mott
        metal = np.zeros_like(base)
        col = np.stack([base, base * 1.02, base * 1.06], -1)
    col = np.clip(col, 0, 1) ** (1 / 2.2)  # stored sRGB
    orm = np.stack([np.ones_like(rough), np.clip(rough, 0.05, 1), metal], -1)
    m = bpy.data.materials.new("realism_" + name)
    nt = m.node_tree
    bsdf = [x for x in nt.nodes if x.type == "BSDF_PRINCIPLED"][0]
    tc = nt.nodes.new("ShaderNodeTexImage")
    tc.image = _image(name + "_col", col.astype(np.float32), False)
    to = nt.nodes.new("ShaderNodeTexImage")
    to.image = _image(name + "_orm", orm.astype(np.float32), True)
    sep = nt.nodes.new("ShaderNodeSeparateColor")
    nt.links.new(tc.outputs["Color"], bsdf.inputs["Base Color"])
    nt.links.new(to.outputs["Color"], sep.inputs["Color"])
    nt.links.new(sep.outputs["Green"], bsdf.inputs["Roughness"])
    nt.links.new(sep.outputs["Blue"], bsdf.inputs["Metallic"])
    return m


# ---------------------------------------------------------------- geometry helpers (bmesh, metres)

class Builder:
    def __init__(self):
        self.bm = bmesh.new()
        self.uv = self.bm.loops.layers.uv.new("UVMap")
        self.mats = []

    def mat(self, m):
        if m not in self.mats:
            self.mats.append(m)
        return self.mats.index(m)

    def _finish(self, geom, mi):
        faces = [g for g in geom if isinstance(g, bmesh.types.BMFace)]
        for f in faces:
            f.material_index = mi
            f.smooth = False
        return faces

    def cylinder(self, mi, r1, r2, h, at=(0, 0, 0), seg=16, axis="Z", caps=True, rot=0.0):
        """Frustum from r1 (bottom) to r2 (top), length h along axis, base centre at 'at'."""
        ret = bmesh.ops.create_cone(self.bm, cap_ends=caps, cap_tris=False, segments=seg, radius1=r1, radius2=r2, depth=h)
        vs = ret["verts"]
        M = Matrix.Translation((0, 0, h / 2))
        if axis == "X":
            M = Matrix.Rotation(math.pi / 2, 4, "Y") @ M
        elif axis == "Y":
            M = Matrix.Rotation(-math.pi / 2, 4, "X") @ M
        M = Matrix.Translation(at) @ Matrix.Rotation(rot, 4, "Z") @ M
        bmesh.ops.transform(self.bm, matrix=M, verts=vs)
        faces = list({f for v in vs for f in v.link_faces})
        for f in faces:
            f.material_index = mi
            f.smooth = len(f.verts) == 4  # smooth sides, flat caps
        return faces

    def box(self, mi, size, at=(0, 0, 0), rot=0.0):
        ret = bmesh.ops.create_cube(self.bm, size=1.0)
        vs = ret["verts"]
        M = Matrix.Translation(at) @ Matrix.Rotation(rot, 4, "Z") @ Matrix.Diagonal((*size, 1.0))
        bmesh.ops.transform(self.bm, matrix=M, verts=vs)
        for f in {f for v in vs for f in v.link_faces}:
            f.material_index = mi
            f.smooth = False

    def rod(self, mi, a, b, r, seg=6):
        a, b = Vector(a), Vector(b)
        d = b - a
        ret = bmesh.ops.create_cone(self.bm, cap_ends=True, cap_tris=False, segments=seg, radius1=r, radius2=r, depth=d.length)
        vs = ret["verts"]
        q = Vector((0, 0, 1)).rotation_difference(d.normalized())
        M = Matrix.Translation((a + b) / 2) @ q.to_matrix().to_4x4()
        bmesh.ops.transform(self.bm, matrix=M, verts=vs)
        for f in {f for v in vs for f in v.link_faces}:
            f.material_index = mi
            f.smooth = len(f.verts) == 4

    def lathe(self, mi, prof, at=(0, 0, 0), seg=20, bottom=True):
        """Surface of revolution about +z through `at` from a (radius, z) profile, bottom to top; the top is capped, the
        bottom too unless it stands on something (a hidden cap pressed on a slab only costs triangles)."""
        rings = []
        for r, z in prof:
            ring = []
            for k in range(seg):
                a = 2 * math.pi * k / seg
                ring.append(self.bm.verts.new((at[0] + r * math.cos(a), at[1] + r * math.sin(a), at[2] + z)))
            rings.append(ring)
        faces = []
        for i in range(len(rings) - 1):
            for k in range(seg):
                f = self.bm.faces.new((rings[i][k], rings[i][(k + 1) % seg], rings[i + 1][(k + 1) % seg], rings[i + 1][k]))
                f.smooth = True
                faces.append(f)
        top = self.bm.faces.new(rings[-1])
        top.smooth = False
        faces.append(top)
        if bottom:
            bot = self.bm.faces.new(list(reversed(rings[0])))
            bot.smooth = False
            faces.append(bot)
        for f in faces:
            f.material_index = mi
        return faces

    def object(self, name):
        bm = self.bm
        bm.normal_update()
        # box-projected UVs, 1 unit per metre (the textures tile)
        for f in bm.faces:
            n = f.normal
            ax = max(range(3), key=lambda i: abs(n[i]))
            u, v = [(1, 2), (0, 2), (0, 1)][ax]
            for l in f.loops:
                c = l.vert.co
                l[self.uv].uv = (c[u], c[v])
        me = bpy.data.meshes.new(name)
        bm.to_mesh(me)
        bm.free()
        for m in self.mats:
            me.materials.append(m)
        ob = bpy.data.objects.new(name, me)
        bpy.context.scene.collection.objects.link(ob)
        return ob


# ---------------------------------------------------------------- models

def water_tank(M):
    b = Builder()
    steel, paint = b.mat(M["stainless"]), b.mat(M["paint"])
    r, z0, h = 0.55, 0.3, 1.2
    # stand: two I-beam rails on four short legs
    for x in (-0.42, 0.42):
        b.box(paint, (0.1, 1.3, 0.1), (x, 0, 0.25))
        for y in (-0.55, 0.55):
            b.box(paint, (0.08, 0.08, 0.2), (x, y, 0.1))
    b.box(paint, (0.94, 0.08, 0.05), (0, 0, 0.265))  # top 5 mm under the rails: no coplanar faces
    # body with three pressed ribs
    b.cylinder(steel, r, r, h, (0, 0, z0), seg=28)
    for k in (0.28, 0.6, 0.92):
        b.cylinder(steel, r + 0.015, r + 0.015, 0.035, (0, 0, z0 + h * k), seg=28)
    # shallow cone roof and the manhole lid with its handle
    b.cylinder(steel, r, 0.24, 0.13, (0, 0, z0 + h), seg=28)
    b.cylinder(steel, 0.24, 0.24, 0.06, (0, 0, z0 + h + 0.13), seg=20)
    b.cylinder(steel, 0.25, 0.25, 0.015, (0, 0, z0 + h + 0.19), seg=20)
    b.rod(steel, (-0.08, 0, z0 + h + 0.205), (-0.08, 0, z0 + h + 0.26), 0.008)
    b.rod(steel, (0.08, 0, z0 + h + 0.205), (0.08, 0, z0 + h + 0.26), 0.008)
    b.rod(steel, (-0.08, 0, z0 + h + 0.26), (0.08, 0, z0 + h + 0.26), 0.008)
    # outlet: out of the front low on the body, a valve, and down to the roof slab
    b.cylinder(paint, 0.035, 0.035, 0.32, (0, -r + 0.02, z0 + 0.12), seg=10, axis="Y", rot=math.pi)
    b.cylinder(paint, 0.05, 0.05, 0.06, (0, -r - 0.12, z0 + 0.12), seg=10, axis="Y", rot=math.pi)
    b.rod(paint, (0, -r - 0.3, z0 + 0.12), (0, -r - 0.3, 0.0), 0.035, seg=10)
    b.cylinder(steel, 0.07, 0.07, 0.012, (0, -r - 0.12, z0 + 0.2), seg=10)  # valve wheel
    # overflow pipe hooked over the side
    b.rod(paint, (0.3, -0.42, z0 + h + 0.05), (0.3, -r - 0.08, z0 + h + 0.05), 0.02)
    b.rod(paint, (0.3, -r - 0.08, z0 + h + 0.05), (0.3, -r - 0.08, 0.35), 0.02)
    return b.object("water_tank_lod0")


def antenna(M):
    b = Builder()
    al, paint = b.mat(M["aluminium"]), b.mat(M["paint"])
    # weighted base plate and the mast
    b.box(paint, (0.36, 0.36, 0.04), (0, 0, 0.02))
    b.cylinder(al, 0.022, 0.018, 2.4, (0, 0, 0.04), seg=8)
    # three guy wires to anchor bolts
    for k in range(3):
        a = k * 2 * math.pi / 3 + 0.3
        b.rod(al, (0, 0, 1.55), (math.cos(a) * 0.95, math.sin(a) * 0.95, 0.01), 0.003, seg=4)
        b.cylinder(paint, 0.025, 0.025, 0.03, (math.cos(a) * 0.95, math.sin(a) * 0.95, 0), seg=6)
    # UHF yagi: a boom along y with the dipole box and nine directors / reflectors
    zb = 2.25
    b.rod(al, (0, -0.75, zb), (0, 0.55, zb), 0.012, seg=6)
    b.box(paint, (0.06, 0.08, 0.05), (0, 0.32, zb))
    for i in range(9):
        y = 0.5 - i * 0.14
        half = 0.28 - i * 0.017
        b.rod(al, (-half, y, zb), (half, y, zb), 0.004, seg=4)
    # reflector screen: a short vertical grid behind the dipole
    for dz in (-0.12, -0.04, 0.04, 0.12):
        b.rod(al, (-0.25, 0.55, zb + dz), (0.25, 0.55, zb + dz), 0.004, seg=4)
    # a second, smaller VHF dipole lower on the mast
    b.rod(al, (-0.45, 0, 1.85), (0.45, 0, 1.85), 0.006, seg=4)
    b.rod(al, (0, -0.2, 1.85), (0, 0.2, 1.85), 0.008, seg=4)
    return b.object("antenna_lod0")


def roof_vent(M):
    b = Builder()
    galv, paint = b.mat(M["galvanised"]), b.mat(M["paint"])
    b.cylinder(paint, 0.16, 0.16, 0.05, (0, 0, 0), seg=16)        # flange on the slab
    b.cylinder(galv, 0.065, 0.065, 0.62, (0, 0, 0.05), seg=14)     # pipe
    b.cylinder(galv, 0.085, 0.085, 0.04, (0, 0, 0.4), seg=14)      # collar
    b.cylinder(galv, 0.18, 0.02, 0.1, (0, 0, 0.74), seg=16)       # rain cap
    for k in range(3):                                              # cap stays
        a = k * 2 * math.pi / 3
        b.rod(galv, (math.cos(a) * 0.06, math.sin(a) * 0.06, 0.67), (math.cos(a) * 0.12, math.sin(a) * 0.12, 0.745), 0.005, seg=4)
    return b.object("roof_vent_lod0")


def onggi(b, mi, R, H, at):
    """One onggi jar (height H, belly radius R) with its shallow lid; the lid's rim sits 3 mm into the mouth."""
    prof = [(0.62 * R, 0.0), (0.8 * R, 0.08 * H), (0.97 * R, 0.35 * H), (R, 0.55 * H), (0.9 * R, 0.78 * H),
            (0.7 * R, 0.9 * H), (0.56 * R, 0.96 * H), (0.6 * R, 1.0 * H)]
    b.lathe(mi, prof, at, seg=20, bottom=False)
    lid = [(0.64 * R, 0.997 * H), (0.6 * R, 1.03 * H), (0.32 * R, 1.08 * H), (0.12 * R, 1.095 * H), (0.1 * R, 1.13 * H),
           (0.04 * R, 1.135 * H)]
    b.lathe(mi, lid, at, seg=16)


def jar_cluster(M):
    """장독대: a low concrete plinth with six glazed jars, big at the back (+y, against the parapet) and small in front."""
    b = Builder()
    glaze, slab = b.mat(M["onggi"]), b.mat(M["concrete"])
    b.box(slab, (1.5, 1.05, 0.12), (0, 0, 0.06))
    top = 0.12
    for x, y, R, H in ((-0.42, 0.22, 0.27, 0.66), (0.2, 0.24, 0.3, 0.72), (-0.05, -0.28, 0.2, 0.48),
                       (0.5, -0.22, 0.17, 0.4), (-0.52, -0.27, 0.15, 0.34), (0.58, 0.3, 0.13, 0.3)):
        onggi(b, glaze, R, H, (x, y, top))
    return b.object("jar_cluster_lod0")


def drying_rack(M):
    """Folding aluminium clothes rack (wings down) with three towels over its rails, front on -y."""
    b = Builder()
    al, cloth = b.mat(M["aluminium"]), b.mat(M["cloth"])
    L, h = 1.5, 1.0
    for x in (-L / 2, L / 2):  # the X-shaped end frames
        b.rod(al, (x, -0.3, 0.011), (x, 0.3, h), 0.011)  # the tube's end cap stands on the roof, not in it
        b.rod(al, (x, 0.3, 0.011), (x, -0.3, h), 0.011)
        b.rod(al, (x, -0.33, h + 0.02), (x, 0.33, h + 0.02), 0.012)
    for y in (-0.3, -0.18, -0.06, 0.06, 0.18, 0.3):  # rails
        b.rod(al, (-L / 2, y, h + 0.04), (L / 2, y, h + 0.04), 0.006)
    for y in (-0.33, 0.33):  # side bars
        b.rod(al, (-L / 2, y, h + 0.02), (L / 2, y, h + 0.02), 0.009)
    for x0, x1, y in ((-0.62, -0.08, -0.18), (0.02, 0.6, 0.06), (-0.4, 0.15, 0.3)):  # towels folded over a rail
        b.box(cloth, (x1 - x0, 0.024, 0.42), (0.5 * (x0 + x1), y, h + 0.04 - 0.2))
    return b.object("drying_rack_lod0")


MODELS = {"water_tank": water_tank, "antenna": antenna, "roof_vent": roof_vent, "jar_cluster": jar_cluster,
          "drying_rack": drying_rack}


def tris(ob):
    return sum(len(p.vertices) - 2 for p in ob.data.polygons)


if __name__ == "__main__":
    argv = sys.argv[sys.argv.index("--") + 1:]
    out = argv[0]
    os.makedirs(out, exist_ok=True)
    for name in (argv[1:] or list(MODELS)):
        bpy.ops.wm.read_factory_settings(use_empty=True)
        M = {k: make_material(k, k) for k in ("stainless", "galvanised", "aluminium", "paint", "onggi", "concrete", "cloth")}
        ob = MODELS[name](M)
        # weld coincident verts inside each part only (parts stay separate islands)
        for o in bpy.context.scene.objects:
            o.select_set(o == ob)
        bpy.context.view_layer.objects.active = ob
        path = os.path.join(out, f"{name}.glb")
        r = bpy.ops.export_scene.gltf(filepath=path, export_format="GLB", use_selection=True, export_image_format="AUTO",
                                      export_yup=True, export_apply=True, export_normals=True, export_materials="EXPORT",
                                      export_animations=False)
        assert r == {"FINISHED"}, r
        vs = [v.co for v in ob.data.vertices]
        size = [round(max(v[i] for v in vs) - min(v[i] for v in vs), 3) for i in range(3)]
        print("@@JSON@@" + json.dumps({"name": name, "tris": tris(ob), "size": size, "bytes": os.path.getsize(path)}), flush=True)

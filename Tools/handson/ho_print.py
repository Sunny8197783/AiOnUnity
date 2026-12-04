# Printed lettering of the hands-on device models as mip-mapped textures (used by the ho_*.py modules).
#
# Small legends (under about 6 mm) used to be raised geometry with strokes of 0.3 mm: under a bench camera that has
# no MSAA they crawl while the player orbits. Here the same Pretendard outlines are rasterised (numpy, 4 x 4
# supersampling, blended in linear light) into one small base-colour image per print, so the mip chain of the engine
# does the filtering. A print reaches the model in one of two ways:
#
#   wrap(plate)   the plate object itself carries the image: its front face shows the print, every other face maps to
#                 a texel of the ground colour. No second layer, nothing to z-fight. (scale plate, rating labels)
#   patch() ...   lettering that sits on a shell: each legend becomes a thin sticker in the colour of that shell, lift
#   build(name)   (0.15 mm by default) above the surface, all stickers of one print in one node. With cyl=(point on the
#                 axis, radius) the stickers follow a tube (the torch body).
#
# A print has one frame (right, up, normal): what the viewer sees is what the image holds. Everything is given in
# model coordinates (metres); the image is built and the UVs are written by ho_kit.bake_all().
import math
import os

import bmesh
import bpy
import numpy as np
from mathutils import Vector
from mathutils.geometry import tessellate_polygon

import ho_kit as kit

PRINTS = []
GUTTER = 4          # ground-coloured pixels round every tile of the atlas
SS = 4              # supersampling per axis
INFO = {}           # image name -> facts for nodes.json / the README (size, density, what it carries)


def _reset():
    PRINTS.clear()
    INFO.clear()


def _to_srgb(a):
    a = np.clip(a, 0.0, 1.0)
    return np.where(a <= 0.0031308, a * 12.92, 1.055 * np.power(a, 1 / 2.4) - 0.055)


def _cover(cov, tri):
    """Add the area coverage of one triangle (pixel coordinates) to cov."""
    (x0, y0), (x1, y1), (x2, y2) = tri
    area = (x1 - x0) * (y2 - y0) - (x2 - x0) * (y1 - y0)
    if abs(area) < 1e-9:
        return
    h, w = cov.shape
    ax, bx = max(int(math.floor(min(x0, x1, x2))), 0), min(int(math.ceil(max(x0, x1, x2))), w)
    ay, by = max(int(math.floor(min(y0, y1, y2))), 0), min(int(math.ceil(max(y0, y1, y2))), h)
    if bx <= ax or by <= ay:
        return
    xs = (np.arange(ax * SS, bx * SS, dtype=np.float64) + 0.5) / SS
    ys = (np.arange(ay * SS, by * SS, dtype=np.float64) + 0.5) / SS
    px, py = np.meshgrid(xs, ys)
    b0 = ((x1 - x0) * (py - y0) - (y1 - y0) * (px - x0)) / area
    b1 = ((x2 - x1) * (py - y1) - (y2 - y1) * (px - x1)) / area
    b2 = ((x0 - x2) * (py - y2) - (y0 - y2) * (px - x2)) / area
    inside = (b0 >= 0) & (b1 >= 0) & (b2 >= 0)
    cov[ay:by, ax:bx] += inside.reshape(by - ay, SS, bx - ax, SS).mean(axis=(1, 3))


def _material(name, like):
    """A Principled material with an image on Base Color; roughness and metallic follow the palette entry like."""
    hex_, rough, metal, _, _ = kit.PALETTE[like]
    m = bpy.data.materials.new(name)
    if not m.node_tree:
        m.use_nodes = True
    bsdf = next(n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
    bsdf.inputs["Roughness"].default_value = rough
    bsdf.inputs["Metallic"].default_value = float(metal)
    tex = m.node_tree.nodes.new("ShaderNodeTexImage")
    tex.name = "Print"
    tex.interpolation = "Linear"
    tex.extension = "EXTEND"
    m.node_tree.links.new(tex.outputs["Color"], bsdf.inputs["Base Color"])
    m.diffuse_color = (*kit.srgb(hex_), 1.0)
    m.roughness = rough
    m.metallic = float(metal)
    return m


class Print:
    def __init__(self, name, facing, ground, density=16.0, pad=0.0005, lift=0.00015, cyl=None, limit=2048):
        """name: the image and material are HO_Tex<name>. facing: a key of ho_kit.FACING or (right, up, normal).
        ground: palette name of the surface under the print (its colour fills the image, its roughness is used).
        density: pixels per millimetre asked for (lowered when the atlas would pass limit pixels)."""
        f = kit.FACING[facing] if isinstance(facing, str) else facing
        self.r, self.u, self.n = (Vector(c) for c in f)
        self.name = "HO_Tex" + name
        self.ground = ground
        self.density = density * 1000.0
        self.pad, self.lift, self.cyl, self.limit = pad, lift, cyl, limit
        self.open = {}        # ink palette name -> triangles (sheet metres) drawn since the last patch()
        self.box = None       # their bounding box
        self.depth = None     # depth (along the normal) of the last 3D point drawn at
        self.patches = []     # dict(rect, ground, depth, inks, pos)
        self.wraps = []       # (object name, patch) pairs
        self.strings = []     # every string printed (for the README)
        self.material = _material(self.name, ground)
        self.scale = self.size = None
        PRINTS.append(self)

    # ------------------------------------------------------------------ drawing (sheet coordinates)
    def at(self, p):
        """Sheet coordinates (u to the right of the viewer, v up) of a model point; a pair is (u, v) itself."""
        if len(p) == 2:
            return float(p[0]), float(p[1])
        p = Vector(p)
        if self.cyl:
            q = p - Vector(self.cyl[0])
            return q.dot(self.r), self.cyl[1] * math.atan2(q.dot(self.u), q.dot(self.n))
        self.depth = p.dot(self.n)
        return p.dot(self.r), p.dot(self.u)

    def _ink(self, ink, tris):
        self.open.setdefault(ink, []).extend(tris)
        us = [p[0] for t in tris for p in t]
        vs = [p[1] for t in tris for p in t]
        b = self.box
        self.box = (min(us), max(us), min(vs), max(vs)) if b is None else (min(b[0], *us), max(b[1], *us), min(b[2], *vs), max(b[3], *vs))

    def text(self, s, height, at, ink="HO_PrintDark", align="CENTER", spin=0.0):
        cx, cy = self.at(at)
        c, sn = math.cos(spin), math.sin(spin)
        self._ink(ink, [tuple((cx + x * c - y * sn, cy + x * sn + y * c) for x, y in t) for t in kit.text_tris(s, height, align)])
        self.strings.append(s)

    def poly(self, pts, ink="HO_PrintDark", hole=None):
        """A filled outline (any simple polygon; hole: a second outline cut out of it)."""
        loops = [[self.at(p) for p in pts]] + ([[self.at(p) for p in hole]] if hole else [])
        flat = [p for lp in loops for p in lp]
        tris = tessellate_polygon([[Vector((x, y, 0.0)) for x, y in lp] for lp in loops])
        self._ink(ink, [(flat[a], flat[b], flat[c]) for a, b, c in tris])

    def rect(self, lo, hi, ink="HO_PrintDark"):
        (u0, v0), (u1, v1) = self.at(lo), self.at(hi)
        self.poly([(u0, v0), (u1, v0), (u1, v1), (u0, v1)], ink)

    def plus(self, at, size, ink="HO_PrintDark", bar=0.22, minus=False):
        u, v = self.at(at)
        h, w = size / 2, size * bar / 2
        self.rect((u - h, v - w), (u + h, v + w), ink)
        if not minus:
            self.rect((u - w, v - h), (u + w, v + h), ink)

    # ------------------------------------------------------------------ carriers
    def patch(self, depth=None, ground=None, rect=None, pad=None):
        """Close what was drawn since the last patch into one sticker (its rectangle: the ink plus pad)."""
        pad = self.pad if pad is None else pad
        if rect is None:
            assert self.box is not None, "nothing drawn"
            rect = (self.box[0] - pad, self.box[1] + pad, self.box[2] - pad, self.box[3] + pad)
        d = self.depth if depth is None else depth
        assert self.cyl or d is not None, "patch(): no depth (draw at a 3D point first, or pass depth)"
        p = dict(rect=rect, ground=ground or self.ground, depth=d, inks=self.open, pos=None)
        self.patches.append(p)
        self.open, self.box = {}, None
        return p

    def _point(self, u, v, depth):
        if self.cyl:
            c, radius = Vector(self.cyl[0]), self.cyl[1]
            a = v / radius
            return c + self.r * u + (self.n * math.cos(a) + self.u * math.sin(a)) * (radius + self.lift)
        return self.r * u + self.u * v + self.n * (depth + self.lift)

    def build(self, name, parent, at=None):
        """All stickers made so far as one mesh node (front faces only: they lie lift above their ground)."""
        bm = bmesh.new()
        for p in self.patches:
            u0, u1, v0, v1 = p["rect"]
            k = max(2, int(math.ceil((v1 - v0) / self.cyl[1] / math.radians(4.0)))) if self.cyl else 1
            rows = [(bm.verts.new(self._point(u0, v0 + (v1 - v0) * i / k, p["depth"])),
                     bm.verts.new(self._point(u1, v0 + (v1 - v0) * i / k, p["depth"]))) for i in range(k + 1)]
            for (a, b), (c, d) in zip(rows, rows[1:]):
                bm.faces.new((a, b, d, c))
        ob = kit.obj(name, bm, self.name, parent, at=at, smooth=bool(self.cyl))
        kit.PRINTED[ob.name] = self._uv_patch
        return ob

    def wrap(self, ob):
        """ob (a flat plate without modifiers) carries the print on its front face; what is still open is its ink."""
        assert not ob.modifiers, "wrap(): %s has modifiers" % ob.name
        mw = kit.MW[ob.name]
        m3 = mw.to_3x3()
        front = [f for f in ob.data.polygons if (m3 @ f.normal).normalized().dot(self.n) > 0.99]
        assert front, "wrap(): %s has no face toward the print" % ob.name
        pts = [mw @ ob.data.vertices[i].co for f in front for i in f.vertices]
        depth = max(p.dot(self.n) for p in pts)
        pts = [p for p in pts if p.dot(self.n) > depth - 2e-5]
        us, vs = [p.dot(self.r) for p in pts], [p.dot(self.u) for p in pts]
        p = self.patch(depth=depth, rect=(min(us), max(us), min(vs), max(vs)))
        self.wraps.append((ob.name, p))
        kit.PRINTED[ob.name] = lambda bm, mw_, p=p: self._uv_wrap(bm, mw_, p)
        return ob

    # ------------------------------------------------------------------ the image
    def render(self):
        assert not self.open, "%s: lettering drawn after the last patch() / wrap()" % self.name
        assert self.patches, "%s: empty print" % self.name
        s = self.density
        while True:
            sizes = []
            for p in self.patches:
                u0, u1, v0, v1 = p["rect"]
                sizes.append((int(math.ceil((u1 - u0) * s)) + 2 * GUTTER, int(math.ceil((v1 - v0) * s)) + 2 * GUTTER))
            widest = max(w for w, _ in sizes)
            maxw = min(self.limit, max(widest, int(math.sqrt(sum(w * h for w, h in sizes)) * 1.35)))
            order = sorted(range(len(sizes)), key=lambda i: (-sizes[i][1], -sizes[i][0]))
            x = y = rowh = wid = 0
            pos = {}
            for i in order:
                w, h = sizes[i]
                if x and x + w > maxw:
                    x, y, rowh = 0, y + rowh, 0
                pos[i] = (x, y)
                x, rowh, wid = x + w, max(rowh, h), max(wid, x + w)
            hei = y + rowh
            if wid <= self.limit and hei <= self.limit:
                break
            s *= 0.9
        W, H = (wid + 3) // 4 * 4, (hei + 3) // 4 * 4
        img = np.empty((H, W, 3), dtype=np.float64)
        img[:] = kit.srgb(kit.PALETTE[self.ground][0])
        for i, p in enumerate(self.patches):
            w, h = sizes[i]
            x0, y0 = pos[i]
            u0, _, v0, _ = p["rect"]
            tile = np.empty((h, w, 3), dtype=np.float64)
            tile[:] = kit.srgb(kit.PALETTE[p["ground"]][0])
            for ink, tris in p["inks"].items():
                cov = np.zeros((h, w), dtype=np.float64)
                for t in tris:
                    _cover(cov, [((u - u0) * s + GUTTER, (v - v0) * s + GUTTER) for u, v in t])
                cov = np.clip(cov, 0.0, 1.0)[..., None]
                tile = tile * (1 - cov) + np.array(kit.srgb(kit.PALETTE[ink][0])) * cov
            img[y0:y0 + h, x0:x0 + w] = tile
            p["pos"] = (x0 + GUTTER, y0 + GUTTER)
        self.scale, self.size = s, (W, H)
        px = np.ones((H, W, 4), dtype=np.float32)
        px[..., :3] = np.round(_to_srgb(img) * 255.0) / 255.0
        im = bpy.data.images.new(self.name, W, H, alpha=False)
        im.colorspace_settings.name = "sRGB"
        im.pixels.foreach_set(px.ravel())
        if kit.WORK[0]:
            d = os.path.join(kit.WORK[0], "tex")
            os.makedirs(d, exist_ok=True)
            im.filepath_raw = os.path.join(d, self.name + ".png")
            im.file_format = "PNG"
            im.save()
        im.pack()
        self.material.node_tree.nodes["Print"].image = im
        INFO[self.name] = {"size_px": [W, H], "px_per_mm": round(s / 1000.0, 1), "ground": self.ground,
                           "roughness": kit.PALETTE[self.ground][1], "strings": list(self.strings),
                           "inks": sorted({k for p in self.patches for k in p["inks"]})}

    def _px(self, p, u, v):
        u0, _, v0, _ = p["rect"]
        return ((u - u0) * self.scale + p["pos"][0]) / self.size[0], ((v - v0) * self.scale + p["pos"][1]) / self.size[1]

    def _uv_patch(self, bm, mw):
        uv = bm.loops.layers.uv.verify()
        for f in bm.faces:
            cu, cv = self.at(mw @ f.calc_center_median())
            p = next(q for q in self.patches if q["rect"][0] - 1e-6 <= cu <= q["rect"][1] + 1e-6 and q["rect"][2] - 1e-6 <= cv <= q["rect"][3] + 1e-6)
            for loop in f.loops:
                u, v = self.at(mw @ loop.vert.co)
                loop[uv].uv = self._px(p, u, v)

    def _uv_wrap(self, bm, mw, p):
        uv = bm.loops.layers.uv.verify()
        m3 = mw.to_3x3()
        # The sides and the back land on a 2 x 2 pixel spot of plain ground in the gutter of the tile, box projected
        # so that no face has a zero UV area.
        gx, gy = (p["pos"][0] - GUTTER + 1.0) / self.size[0], (p["pos"][1] - GUTTER + 1.0) / self.size[1]
        sx, sy = 2.0 / self.size[0], 2.0 / self.size[1]
        every = [mw @ v.co for v in bm.verts]
        lo = [min(q[i] for q in every) for i in range(3)]
        ext = [max(max(q[i] for q in every) - lo[i], 1e-9) for i in range(3)]
        for f in bm.faces:
            pts = [mw @ v.co for v in f.verts]
            nrm = (m3 @ f.normal).normalized()
            front = nrm.dot(self.n) > 0.99 and all(abs(q.dot(self.n) - p["depth"]) < 2e-5 for q in pts)
            i, j = [k for k in range(3) if k != max(range(3), key=lambda k: abs(nrm[k]))]
            for loop, q in zip(f.loops, pts):
                if front:
                    loop[uv].uv = self._px(p, q.dot(self.r), q.dot(self.u))
                else:
                    loop[uv].uv = (gx + (q[i] - lo[i]) / ext[i] * sx, gy + (q[j] - lo[j]) / ext[j] * sy)


def render_all():
    for p in PRINTS:
        p.render()


kit.ON_CLEAN.append(_reset)
kit.PREBAKE.append(render_all)

"""
Draws the vehicle textures (system Python 3 + Pillow; run before build_vehicles.py):

    python -I Tools/vehicles/make_textures.py Assets/_AiOn/Art/Vehicles/Textures

- T_<Model>_Panel.png: the paint's base map - white with the panel seams, handle pockets and a little ambient
  occlusion, in the same projection the builder gives the body UVs (spec.uv_side / uv_top / uv_front / uv_rear);
- T_HeadLamp (+ _E): a 2 x 4 atlas, one modern LED lamp design per model (spec.cell), T_Grille likewise;
- T_TailLamp (+ _E): the tail lamps (their own UVs);
- T_Plates: 8 fictional Korean plates (white private, yellow commercial) in a 2 x 4 atlas, cell 512 x 128;
- T_Bus_Livery, T_Bus_Sign: the evacuation bus (fictional operator and route, no real company);
- T_Tread: a tyre tread normal-ish detail is not needed (the tread grooves are geometry).
Fonts: Pretendard (SIL OFL 1.1, already in the project).
"""
import math
import os
import sys

from PIL import Image, ImageDraw, ImageFilter, ImageFont

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import spec as S  # noqa: E402

ROOT = os.path.abspath(os.path.join(HERE, "..", ".."))
FONT = os.path.join(ROOT, "Assets", "_AiOn", "Resources", "Fonts", "Pretendard-Bold.ttf")
FONT_M = os.path.join(ROOT, "Assets", "_AiOn", "Resources", "Fonts", "Pretendard-SemiBold.ttf")

PLATES = ["34누 2817", "152보 3904", "68더 1172", "219러 5530", "07오 6618", "183구 2045", "82머 4791", "71아 2580"]
PLATE_YELLOW = {7}


def lerp(a, b, t):
    return a + (b - a) * t


def interp_station(sp, f, col):
    st = sp["stations"]
    if f <= st[0][0]:
        return st[0][col]
    for a, b in zip(st, st[1:]):
        if a[0] <= f <= b[0]:
            t = (f - a[0]) / max(b[0] - a[0], 1e-6)
            return lerp(a[col], b[col], t)
    return st[-1][col]


class Canvas:
    """A greyscale paint mask drawn at 2x and filtered down (soft, anti-aliased seams)."""

    def __init__(self, size):
        self.size = size
        self.s = 2
        self.img = Image.new("L", (size * 2, size * 2), 255)
        self.d = ImageDraw.Draw(self.img)

    def px(self, u, v):
        return (u * self.size * self.s, (1 - v) * self.size * self.s)

    def line(self, pts_uv, width_px=2.0, value=70):
        pts = [self.px(u, v) for u, v in pts_uv]
        self.d.line(pts, fill=value, width=max(1, int(width_px * self.s)), joint="curve")

    def ellipse(self, cu, cv, ru, rv, value):
        x, y = self.px(cu, cv)
        self.d.ellipse([x - ru * self.size * self.s, y - rv * self.size * self.s, x + ru * self.size * self.s, y + rv * self.size * self.s], fill=value)

    def save(self, path):
        im = self.img.filter(ImageFilter.GaussianBlur(0.9)).resize((self.size, self.size), Image.LANCZOS)
        im.convert("RGB").save(path, optimize=True)


def shade_band(cv, v0, v1, dark):
    """Multiplies a gradient into rows v0..v1 (dark at v0)."""
    W, H = cv.img.size
    y0, y1 = int((1 - v1) * H), int((1 - v0) * H)
    px = cv.img.load()
    for y in range(max(0, y0), min(H, y1)):
        t = (y - y0) / max(1, y1 - y0)
        k = 1 - dark * (t ** 2)
        for x in range(W):
            px[x, y] = int(px[x, y] * k)


def panel(sp, path, size=2048):
    L, W, H = sp["L"], sp["W"], sp["H"]
    cv = Canvas(size)
    side = lambda f, z: S.uv_side(f, z, L, H)
    top = lambda f, x: S.uv_top(f, x, L, W)
    rear = lambda x, z: S.uv_rear(x, z, W, H)
    # soft occlusion low on the sides and in the arches
    shade_band(cv, 0.0, S.uv_side(0, 0.45, L, H)[1], 0.22)
    for ax in sp["axles"]:
        for k in range(14):
            r = sp["arch_r"] + 0.01 + k * 0.006
            pts = [side(ax + r * math.cos(a), sp["tyre_r"] + r * math.sin(a)) for a in [i * math.pi / 40 for i in range(41)]]
            cv.line(pts, 4.0, 255 - int(70 * (1 - k / 14) ** 2))
    if sp is S.TRUCK:
        # cab-over: one door per side behind the front wheel, a step panel below
        belt = sp["stations"][3][2]
        for f in (0.56, 1.52):  # the door starts behind the A-pillar of the raked windscreen
            cv.line([side(f, belt + 0.02), side(f, 0.42)], 2.0, 60)
        cv.line([side(0.62, 0.42), side(1.52, 0.42)], 2.0, 60)
        cv.ellipse(*side(1.30, belt - 0.10), 0.04 / L * 0.5 * 2, 0.02 / H * 0.5, 120)
        cv.line([top(0.02, -0.6), top(0.02, 0.6)], 2.0, 90)
        cv.save(path)
        return
    zb = lambda f: interp_station(sp, f, 1)
    belt = lambda f: interp_station(sp, f, 2)
    doors = sp["doors"]
    rear_ax = sp["axles"][1]
    for k, (fb, fs) in enumerate(doors):
        if fs is not None:
            cv.line([side(fb, belt(fb) + 0.01), side((fb + fs) / 2, (belt(fb) + zb(fs)) / 2), side(fs, zb(fs) + 0.10)], 2.0, 60)
        else:
            # the rear door's rear edge curves round the rear wheel arch
            r = sp["arch_r"] + 0.04
            dz = math.sqrt(max(r * r - (fb - rear_ax) ** 2, 0.0))
            a0 = math.atan2(dz, fb - rear_ax)
            pts = [side(fb, belt(fb) + 0.01), side(fb, sp["tyre_r"] + dz)]
            for i in range(1, 21):
                a = a0 + (math.pi - a0) * i / 20
                pts.append(side(rear_ax + r * math.cos(a), sp["tyre_r"] + r * math.sin(a)))
            pts.append(side(rear_ax - r, zb(rear_ax - r) + 0.10))
            cv.line(pts, 2.0, 60)
            sill_end = rear_ax - r
    cv.line([side(doors[0][1], zb(doors[0][1]) + 0.10), side(sill_end, zb(sill_end) + 0.10)], 1.6, 110)
    # handle pockets
    for f in sp["handles"]:
        cu, cvv = side(f, belt(f) - 0.075)
        cv.ellipse(cu, cvv, 0.11 / L * 0.5 * 1.0 * 2, 0.022 / H * 0.5, 150)
    # bumper seams by the arches
    fa, ra = sp["axles"]
    cv.line([side(fa - sp["arch_r"] - 0.02, sp["tyre_r"] + 0.18), side(0.30, belt(0.30) - 0.04)], 1.6, 95)
    cv.line([side(ra + sp["arch_r"] + 0.02, sp["tyre_r"] + 0.18), side(sp["L"] - 0.32, belt(sp["L"] - 0.32) - 0.05)], 1.6, 95)
    # hood
    hf, hfront = sp["hood_f"], sp["hood_front"]
    hx = interp_station(sp, hf, 6) - 0.05
    cv.line([top(hf, -hx), top(hf, hx)], 2.0, 70)
    for s in (1, -1):
        cv.line([top(hfront, s * (interp_station(sp, hfront, 6) - 0.03)), top(hf, s * hx)], 2.0, 70)
    cv.line([top(hfront, -interp_station(sp, hfront, 6) + 0.03), top(hfront, interp_station(sp, hfront, 6) - 0.03)], 2.0, 70)
    if sp.get("trunk_f"):
        tf, tr = sp["trunk_f"], sp["trunk_rear"]
        tx = interp_station(sp, tf, 6) - 0.05
        cv.line([top(tf, -tx), top(tf, tx)], 2.0, 70)
        for s in (1, -1):
            cv.line([top(tf, s * tx), top(tr, s * (tx - 0.02))], 2.0, 70)
        cv.line([rear(-0.62, 0.80), rear(0.62, 0.80)], 2.0, 70)
        for s in (1, -1):
            cv.line([rear(s * 0.62, 0.80), rear(s * 0.66, 1.0)], 2.0, 70)
    else:
        # tailgate outline on the rear face
        z0 = interp_station(sp, L, 1) + 0.22
        for s in (1, -1):
            cv.line([rear(s * 0.64, z0), rear(s * 0.60, sp["H"] - 0.08)], 2.0, 70)
        cv.line([rear(-0.64, z0), rear(0.64, z0)], 2.0, 70)
    # front bumper / hood shut line on the nose
    zf = sp["stations"][0][2] + 0.02
    cv.line([S.uv_front(-0.7, zf, W, H), S.uv_front(0.7, zf, W, H)], 1.6, 110)
    cv.save(path)


def tail_lamp(path, epath):
    w, h = 512, 256
    im = Image.new("RGB", (w, h), (70, 6, 8))
    em = Image.new("L", (w, h), 0)
    d, de = ImageDraw.Draw(im), ImageDraw.Draw(em)
    for y in range(0, h, 16):  # lens ribs
        d.line([(0, y), (w, y)], fill=(95, 10, 12), width=6)
    # LED light line along the top (full width: the connected bar of the sedan)
    d.rounded_rectangle([8, 26, w - 8, 46], 8, fill=(255, 40, 40))
    de.rounded_rectangle([8, 26, w - 8, 46], 8, fill=255)
    # brake/tail block at the outer end
    d.rounded_rectangle([300, 70, w - 10, 200], 10, fill=(200, 18, 22))
    de.rounded_rectangle([300, 70, w - 10, 200], 10, fill=210)
    # reverse lamp (white) and indicator (amber) below
    d.rounded_rectangle([200, 150, 290, 210], 6, fill=(210, 205, 200))
    d.rounded_rectangle([300, 205, w - 10, 236], 6, fill=(190, 90, 20))
    im.save(path, optimize=True)
    em.filter(ImageFilter.GaussianBlur(2)).save(epath, optimize=True)


def _cell_canvas():
    """A lamp / grille cell drawn at 2x (1024 x 512) - x 0 is the inner end (u 0), y 0 the top (v 1)."""
    im = Image.new("RGB", (1024, 512), (0, 0, 0))
    em = Image.new("L", (1024, 512), 0)
    return im, em, ImageDraw.Draw(im), ImageDraw.Draw(em)


def _vgrad(d, x0, y0, x1, y1, c0, c1):
    for y in range(int(y0), int(y1)):
        t = (y - y0) / max(1, y1 - y0)
        d.line([(x0, y), (x1, y)], fill=tuple(int(a + (b - a) * t) for a, b in zip(c0, c1)))


def _housing(d, light=False):
    """Smoked inner housing of a modern lamp (dark, a soft sheen up top), or a clear chrome bowl (light)."""
    if light:
        _vgrad(d, 0, 0, 1024, 512, (176, 182, 190), (92, 96, 104))
    else:
        _vgrad(d, 0, 0, 1024, 512, (52, 55, 62), (20, 21, 25))


def _projector(d, de, box, glow=205, round_=False):
    x0, y0, x1, y1 = box
    r = min(x1 - x0, y1 - y0)
    shape = d.ellipse if round_ else (lambda b, fill: d.rounded_rectangle(b, r * 0.22, fill=fill))
    eshape = de.ellipse if round_ else (lambda b, fill: de.rounded_rectangle(b, r * 0.22, fill=fill))
    shape([x0, y0, x1, y1], fill=(12, 13, 16))  # the black bezel ring
    k = r * 0.16
    shape([x0 + k, y0 + k, x1 - k, y1 - k], fill=(64, 72, 88))  # lens
    k2 = r * 0.30
    shape([x0 + k2, y0 + k2, x1 - k2, y1 - k2], fill=(208, 218, 234))  # the LED behind it
    eshape([x0 + k, y0 + k, x1 - k, y1 - k], fill=glow)
    d.line([(x0 + k * 1.2, y0 + k * 1.3), (x1 - k * 1.6, y0 + k * 1.3)], fill=(235, 240, 248), width=max(2, int(r * 0.04)))  # glint


def _led_line(d, de, pts, w, fill=(244, 247, 252), glow=255):
    d.line(pts, fill=fill, width=w, joint="curve")
    de.line(pts, fill=glow, width=w, joint="curve")
    for p in (pts[0], pts[-1]):
        d.ellipse([p[0] - w / 2, p[1] - w / 2, p[0] + w / 2, p[1] + w / 2], fill=fill)
        de.ellipse([p[0] - w / 2, p[1] - w / 2, p[0] + w / 2, p[1] + w / 2], fill=glow)


def _amber(d, box):
    d.rounded_rectangle(box, 8, fill=(226, 138, 34))
    x0, y0, x1, y1 = box
    for x in range(int(x0) + 14, int(x1), 22):  # sequential-indicator LED segments
        d.line([(x, y0 + 3), (x, y1 - 3)], fill=(188, 104, 22), width=3)


def lamp_sedan():
    im, em, d, de = _cell_canvas()
    _housing(d)
    # signature DRL: a thin line along the top that hooks down at the inner end and runs on round the corner
    _led_line(d, de, [(84, 150), (84, 46), (120, 34), (1012, 34)], 18)
    for i in range(3):  # three compact LED projectors
        x = 170 + i * 138
        _projector(d, de, (x, 120, x + 112, 330))
    d.line([(150, 388), (1000, 388)], fill=(150, 156, 166), width=6)  # chrome accent
    _amber(d, (660, 420, 1004, 456))
    return im, em


def lamp_hatch():
    im, em, d, de = _cell_canvas()
    _housing(d)
    # boomerang DRL: top and bottom lines meeting at the outer end
    _led_line(d, de, [(300, 40), (900, 40), (1004, 250), (900, 470), (520, 470)], 16)
    _projector(d, de, (70, 120, 260, 330), round_=True)
    _projector(d, de, (300, 140, 470, 310), round_=True)
    _amber(d, (560, 210, 860, 250))
    return im, em


def lamp_suv():
    im, em, d, de = _cell_canvas()
    _vgrad(d, 0, 0, 1024, 512, (34, 36, 41), (16, 17, 20))  # gloss-black panel between the strip and the main lamps
    # full-width LED strip along the top (the k 3 band), segmented like a pixel light
    d.rectangle([0, 0, 1024, 84], fill=(236, 241, 250))
    de.rectangle([0, 0, 1024, 84], fill=255)
    for x in range(0, 1024, 26):
        d.line([(x, 0), (x, 84)], fill=(176, 184, 198), width=3)
    # the main lamps low in the bumper corner: four square LED projectors in a dark pod
    d.rounded_rectangle([470, 286, 1010, 492], 30, fill=(14, 15, 18))
    for i in range(4):
        x = 492 + i * 128
        _projector(d, de, (x, 314, x + 112, 426))
    _amber(d, (492, 444, 990, 474))
    return im, em


def lamp_truck():
    im, em, d, de = _cell_canvas()
    _housing(d, light=True)  # clear lens over a chrome reflector
    _led_line(d, de, [(40, 470), (40, 44), (360, 44)], 22)  # an L-shaped position light, inner side
    for cx, r in ((300, 150), (560, 110)):  # low-beam and high-beam bowls
        d.ellipse([cx - r, 256 - r, cx + r, 256 + r], fill=(206, 212, 220))
        d.ellipse([cx - r * 0.75, 256 - r * 0.75, cx + r * 0.75, 256 + r * 0.75], fill=(150, 156, 166))
        d.ellipse([cx - r * 0.25, 256 - r * 0.25, cx + r * 0.25, 256 + r * 0.25], fill=(244, 246, 250))
        de.ellipse([cx - r * 0.75, 256 - r * 0.75, cx + r * 0.75, 256 + r * 0.75], fill=190)
    _amber(d, (730, 60, 990, 452))
    d.rectangle([0, 492, 1024, 512], fill=(40, 42, 46))
    return im, em


def lamp_bus():
    im, em, d, de = _cell_canvas()
    _housing(d)
    _led_line(d, de, [(60, 40), (980, 40)], 20)
    _projector(d, de, (120, 120, 360, 380), round_=True)
    _projector(d, de, (420, 150, 620, 350), round_=True)
    _amber(d, (700, 150, 980, 350))
    return im, em


def head_lamp(path, epath):
    """The headlamp atlas: one 512 x 256 cell per model (spec.cell), u 0 at the lamp's inner end."""
    atlas = Image.new("RGB", (1024, 1024), (20, 21, 24))
    eatlas = Image.new("L", (1024, 1024), 0)
    for model, fn in (("Sedan", lamp_sedan), ("Hatch", lamp_hatch), ("Suv", lamp_suv), ("Truck", lamp_truck), ("Bus", lamp_bus)):
        im, em = fn()
        u0, v0, u1, v1 = S.cell(model)
        x, y = int(u0 * 1024), int((1 - v1) * 1024)
        atlas.paste(im.resize((512, 256), Image.LANCZOS), (x, y))
        eatlas.paste(em.filter(ImageFilter.GaussianBlur(3)).resize((512, 256), Image.LANCZOS), (x, y))
    atlas.save(path, optimize=True)
    eatlas.save(epath, optimize=True)


def _grille_sedan():
    im = Image.new("RGB", (1024, 512), (9, 9, 11))
    d = ImageDraw.Draw(im)
    # parametric grille: staggered diamond facets in dark chrome, lit from above
    w, h = 64, 40
    for row in range(-1, 28):
        for col in range(-1, 18):
            cx = col * w + (row % 2) * w / 2
            cy = row * h / 2 * 1.02 + 20
            top = [(cx, cy - h * 0.42), (cx + w * 0.40, cy), (cx - w * 0.40, cy)]
            bot = [(cx + w * 0.40, cy), (cx, cy + h * 0.42), (cx - w * 0.40, cy)]
            d.polygon(top, fill=(104, 108, 116))
            d.polygon(bot, fill=(44, 46, 51))
    d.rectangle([0, 0, 1024, 16], fill=(150, 154, 162))  # chrome frame along the top
    return im


def _grille_hatch():
    im = Image.new("RGB", (1024, 512), (8, 8, 9))
    d = ImageDraw.Draw(im)
    r = 30
    for row in range(-1, 12):
        for col in range(-1, 22):
            cx = col * r * 1.75 + (row % 2) * r * 0.875
            cy = row * r * 1.5
            pts = [(cx + r * 0.92 * math.cos(math.pi / 6 + k * math.pi / 3), cy + r * 0.92 * math.sin(math.pi / 6 + k * math.pi / 3)) for k in range(6)]
            d.polygon(pts, outline=(62, 64, 69), width=7)
    return im


def _grille_suv():
    im = Image.new("RGB", (1024, 512), (8, 8, 9))
    d = ImageDraw.Draw(im)
    for x in range(0, 1024, 40):  # mesh behind the bars
        d.line([(x, 0), (x, 512)], fill=(26, 27, 30), width=5)
    for y in range(0, 512, 40):
        d.line([(0, y), (1024, y)], fill=(26, 27, 30), width=5)
    for i in range(4):  # bold dark-chrome bars
        y = 40 + i * 118
        _vgrad(d, 0, y, 1024, y + 52, (156, 160, 168), (58, 60, 66))
    for x in (330, 690):
        d.rectangle([x, 0, x + 14, 512], fill=(70, 72, 78))
    return im


def _grille_truck():
    im = Image.new("RGB", (1024, 512), (10, 10, 11))
    d = ImageDraw.Draw(im)
    for i in range(5):  # black plastic slats with a sheen on the top edge
        y = 38 + i * 96
        _vgrad(d, 0, y, 1024, y + 56, (70, 72, 76), (24, 25, 27))
    return im


def _grille_bus():
    im = Image.new("RGB", (1024, 512), (12, 12, 13))
    d = ImageDraw.Draw(im)
    for i in range(10):
        y = 20 + i * 50
        _vgrad(d, 0, y, 1024, y + 26, (64, 66, 70), (22, 23, 25))
    return im


def grille(path):
    """The grille atlas (cells as the headlamps): u 0 at the car's centre line, mirrored on the other side."""
    atlas = Image.new("RGB", (1024, 1024), (8, 8, 9))
    for model, fn in (("Sedan", _grille_sedan), ("Hatch", _grille_hatch), ("Suv", _grille_suv), ("Truck", _grille_truck), ("Bus", _grille_bus)):
        u0, v0, u1, v1 = S.cell(model)
        atlas.paste(fn().filter(ImageFilter.GaussianBlur(1.0)).resize((512, 256), Image.LANCZOS), (int(u0 * 1024), int((1 - v1) * 1024)))
    atlas.save(path, optimize=True)


def plates(path):
    cw, ch = 512, 128
    im = Image.new("RGB", (cw * 2, ch * 4), (255, 255, 255))
    d = ImageDraw.Draw(im)
    font = ImageFont.truetype(FONT, 88)
    for i, text in enumerate(PLATES):
        col, row = i % 2, i // 2
        x0, y0 = col * cw, row * ch + 10
        bg = (246, 196, 0) if i in PLATE_YELLOW else (246, 247, 245)
        d.rectangle([col * cw, row * ch, col * cw + cw - 1, row * ch + ch - 1], fill=bg)
        d.rounded_rectangle([x0 + 3, y0 + 1, x0 + cw - 4, y0 + 106], 10, outline=(20, 20, 20), width=4)
        tw = d.textlength(text, font=font)
        # condense like a plate font: draw wide, squeeze horizontally to fit
        tmp = Image.new("RGBA", (int(tw) + 20, 120), (0, 0, 0, 0))
        ImageDraw.Draw(tmp).text((10, 6), text, font=font, fill=(18, 18, 20, 255))
        target_w = cw - 60
        tmp = tmp.resize((target_w, 104), Image.LANCZOS)
        im.paste(tmp, (x0 + 30, y0 + 2), tmp)
    im.save(path, optimize=True)


def bus_sign(path):
    """The amber LED destination sign: dots on black (fictional route)."""
    w, h = 1024, 192
    txt = Image.new("L", (w // 4, h // 4), 0)
    f = ImageFont.truetype(FONT, 30)
    dt = ImageDraw.Draw(txt)
    text = S.BUS["sign_text"]
    tw = dt.textlength(text, font=f)
    dt.text(((w // 4 - tw) / 2, 7), text, font=f, fill=255)
    im = Image.new("RGB", (w, h), (6, 6, 7))
    d = ImageDraw.Draw(im)
    tp = txt.load()
    for y in range(h // 4):
        for x in range(w // 4):
            on = tp[x, y] > 110
            c = (255, 170, 30) if on else (28, 22, 14)
            d.ellipse([x * 4 + 0.6, y * 4 + 0.6, x * 4 + 3.4, y * 4 + 3.4], fill=c)
    im.save(path, optimize=True)


def bus_livery(path, size=2048):
    """Side, top, front and rear regions of the bus body in the shared projection (spec.uv_*)."""
    b = S.BUS
    L, W, H = b["L"], b["W"], b["H"]
    im = Image.new("RGB", (size, size), (238, 240, 238))
    d = ImageDraw.Draw(im)
    green = (22, 128, 92)
    lime = (150, 200, 60)
    P = lambda uv: (uv[0] * size, (1 - uv[1]) * size)
    side = lambda f, z: P(S.uv_side(f, z, L, H))
    # lower body green with a rising sweep toward the rear, lime accent above it
    poly = [side(0, 0), side(L, 0), side(L, 1.10), side(L * 0.55, 1.02), side(0.0, 0.92)]
    d.polygon(poly, fill=green)
    acc = [side(0.0, 0.94), side(L * 0.55, 1.04), side(L, 1.12), side(L, 1.17), side(L * 0.55, 1.09), side(0.0, 0.99)]
    d.polygon(acc, fill=lime)
    # skirt
    d.polygon([side(0, 0), side(L, 0), side(L, 0.36), side(0, 0.36)], fill=(40, 44, 46))
    # operator name and fleet number (fictional)
    f1 = ImageFont.truetype(FONT, 70)
    f2 = ImageFont.truetype(FONT_M, 40)
    x, y = side(7.2, 0.78)
    d.text((x, y), b["operator"], font=f1, fill=(255, 255, 255))
    x, y = side(9.6, 0.70)
    d.text((x, y), "1024", font=f2, fill=(255, 255, 255))
    # door edge lines (the doors are separate objects; these frame the openings)
    for f0, f1_ in b["doors"]:
        for f in (f0, f1_):
            d.line([side(f, 0.36), side(f, 2.64)], fill=(30, 30, 30), width=4)
    # top (roof) light grey; front and rear: green lower, white upper
    def front(x, z):
        return P(S.uv_front(x, z, W, H))

    def rear(x, z):
        return P(S.uv_rear(x, z, W, H))

    for fn in (front, rear):
        d.polygon([fn(-W / 2, 0), fn(W / 2, 0), fn(W / 2, 0.95), fn(-W / 2, 0.95)], fill=green)
        d.polygon([fn(-W / 2, 0.95), fn(W / 2, 0.95), fn(W / 2, 1.0), fn(-W / 2, 1.0)], fill=lime)
        d.polygon([fn(-W / 2, 0), fn(W / 2, 0), fn(W / 2, 0.38), fn(-W / 2, 0.38)], fill=(40, 44, 46))
    x, y = rear(-0.42, 0.62)
    d.text((x, y), b["operator"], font=ImageFont.truetype(FONT, 46), fill=(255, 255, 255))
    im = im.filter(ImageFilter.GaussianBlur(0.7))
    im.save(path, optimize=True)


def main():
    out = sys.argv[1] if len(sys.argv) > 1 else os.path.join(ROOT, "Assets", "_AiOn", "Art", "Vehicles", "Textures")
    os.makedirs(out, exist_ok=True)
    for sp in (S.SEDAN, S.SUV, S.HATCH, S.TRUCK):
        panel(sp, os.path.join(out, f"T_{sp['name']}_Panel.png"))
    head_lamp(os.path.join(out, "T_HeadLamp.png"), os.path.join(out, "T_HeadLamp_E.png"))
    tail_lamp(os.path.join(out, "T_TailLamp.png"), os.path.join(out, "T_TailLamp_E.png"))
    grille(os.path.join(out, "T_Grille.png"))
    plates(os.path.join(out, "T_Plates.png"))
    bus_sign(os.path.join(out, "T_Bus_Sign.png"))
    bus_livery(os.path.join(out, "T_Bus_Livery.png"))
    for f in sorted(os.listdir(out)):
        if f.endswith(".png"):
            print(f, os.path.getsize(os.path.join(out, f)))


if __name__ == "__main__":
    main()

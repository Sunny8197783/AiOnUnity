"""Outfit colourways and a dark-hair head map for a crowd avatar (Art/People/Rocketbox/<Avatar>/Textures/).

usage: python -I outfits.py <Textures dir> <prefix> [--n 2] [--uv <prefix>_body_uv.npy] [--hair-dark F] [--sheet out.png]

Reads   <prefix>_body_color.jpg (the committed 1024 body map) and <prefix>_head_color.jpg (skin reference); --uv: the body
        slot's UV triangles from uv_islands.py, so only texels on the UV islands count as cloth and the fill around the
        islands is grown again from the new colours (otherwise the fill joins a garment and tints its seams).
Writes  <prefix>_body_o1_color.jpg ... _o<n>_color.jpg: the clothing recoloured, skin untouched;
        with --hair-dark F: <prefix>_head_hd_color.jpg, the hair painted on the scalp multiplied by F (sRGB), to match the
        hair cards tinted by the same factor in Unity (RocketboxCast.Entry.DarkHair, PeopleBuilder's _hd materials).

Why it works this way:
- Skin is found by colour, not by UV: the reference is the avatar's own face (cheeks and forehead of the head map, the same
  UV place on every Rocketbox head), and a body texel is skin when its chroma is close to that and its lightness is in a
  band around it. Bare arms, hands, neck and legs keep their exact texels; a soft edge avoids halos.
- Garments are found by k-means on a blurred Lab image (chroma blurred less than lightness), so a dark fold inside a grey
  sweater stays with the sweater instead of becoming its own blotch; a mode filter cleans the label map.
- Each garment cluster gets a colour from a palette of muted everyday colours of its own lightness class (a dark trouser
  stays dark, a white shirt stays light), so the colourways stay plausible; the fabric's folds and weave come from the
  texel's luminance relative to its cluster mean, multiplied onto the new colour in linear light.
- Clusters under 2 % of the clothing (buttons, small trims) keep their colour; choices are seeded by prefix and variant,
  so a re-run gives the same files.
- A colourway too close to the own clothes or an earlier one (mean ΔE under MIN_DISTINCT) is redone with other picks,
  then with the WIDE palettes; the first try is unchanged, so avatars that passed keep their files byte for byte.
"""
import sys, os, hashlib
import numpy as np
from PIL import Image, ImageFilter

# ------------------------------------------------------------------ colour helpers (sRGB D65 <-> Lab)

def srgb_to_lin(c):
    return np.where(c <= 0.04045, c / 12.92, ((c + 0.055) / 1.055) ** 2.4)


def lin_to_srgb(c):
    c = np.clip(c, 0, 1)
    return np.where(c <= 0.0031308, c * 12.92, 1.055 * np.power(c, 1 / 2.4) - 0.055)


M = np.array([[0.4124, 0.3576, 0.1805], [0.2126, 0.7152, 0.0722], [0.0193, 0.1192, 0.9505]], np.float32)
WHITE = np.array([0.95047, 1.0, 1.08883], np.float32)


def to_lab(rgb):
    """rgb float sRGB 0..1 (..., 3) -> Lab."""
    xyz = srgb_to_lin(rgb) @ M.T / WHITE
    f = np.where(xyz > 0.008856, np.cbrt(xyz), 7.787 * xyz + 16 / 116)
    L = 116 * f[..., 1] - 16
    a = 500 * (f[..., 0] - f[..., 1])
    b = 200 * (f[..., 1] - f[..., 2])
    return np.stack([L, a, b], -1)


def hexrgb(h):
    h = h.lstrip('#')
    return np.array([int(h[i:i + 2], 16) for i in (0, 2, 4)], np.float32) / 255


def blur(arr, s):
    """Separable Gaussian blur of a float image (H, W), edges clamped (PIL cannot blur float images)."""
    r = max(1, int(3 * s))
    k = np.exp(-0.5 * (np.arange(-r, r + 1) / s) ** 2).astype(np.float32)
    k /= k.sum()
    a = np.pad(arr.astype(np.float32), r, mode='edge')
    a = sum(k[i] * a[:, i:i + a.shape[1] - 2 * r] for i in range(2 * r + 1))
    a = sum(k[i] * a[i:i + a.shape[0] - 2 * r, :] for i in range(2 * r + 1))
    return a


def soft(mask, s):
    return blur(mask.astype(np.float32), s)


# ------------------------------------------------------------------ palettes (muted everyday clothing, sRGB)

PALETTE = {
    # dark garments also hold the shoes (same cluster), so only colours a shoe can plausibly be
    'dark': ['#1d1d20', '#1f2a3d', '#34363b', '#3b2d25', '#2a302b', '#2b2f36', '#352f2b'],
    'mid': ['#6f7174', '#8f7455', '#62644a', '#4c5f7d', '#857f66', '#56605f', '#5b4a3c', '#46607f', '#4b5547',
            '#6e5a5a', '#5d3a3e'],
    'light': ['#e4e4df', '#c3c4c5', '#d8ceb7', '#bcc8d4', '#cdbcb5', '#c7b496', '#c4c9c0', '#d9d2c4'],
}


# A garment that came out too close to its own colour (a black suit can only become another near-black within 'dark'; a
# white shirt only another near-white within 'light') may take a neighbouring class's colour on a retry: navy, slate,
# olive or brown for dark cloth (plausible for shoes too), dusty blue, sage, camel or taupe for light cloth.
WIDE = {
    'dark': PALETTE['dark'] + ['#46607f', '#4c5f7d', '#56605f', '#4b5547', '#5b4a3c', '#6f7174'],
    'mid': PALETTE['mid'],
    'light': PALETTE['light'] + ['#8fa3b8', '#a8b4a0', '#b09a7a', '#9a8f86'],
}

# The least mean colour difference (Lab ΔE over the clothing, texels weighted by how much they are cloth) a colourway must
# have from the avatar's own clothes and from the earlier colourways: below it the casting's "different outfit" reads as a
# twin from a few metres (a white shirt + black trousers turned into a white shirt + dark grey trousers).
MIN_DISTINCT = 10.0


def distinctness(a, b, cloth_w):
    """Weighted mean ΔE between two body maps (uint8 or float sRGB) over the clothing, after a light blur (folds and JPEG
    noise do not count)."""
    def lab(x):
        x = x.astype(np.float32) / (255 if x.dtype == np.uint8 else 1)
        return to_lab(np.stack([blur(x[..., c], 2) for c in range(3)], -1))
    d = np.linalg.norm(lab(a) - lab(b), axis=-1)
    return float((d * cloth_w).sum() / max(float(cloth_w.sum()), 1))


def lclass(L):
    return 'dark' if L < 30 else 'light' if L > 66 else 'mid'


def hval(*parts):
    h = hashlib.sha1('|'.join(str(p) for p in parts).encode()).digest()
    return int.from_bytes(h[:4], 'little')


# ------------------------------------------------------------------ UV islands

def islands(uv_file, W, H):
    """1 on the texels the body's UV triangles cover (grown 2 px for filtering), else 0. Without a UV dump: all 1."""
    if not uv_file:
        return np.ones((H, W), np.float32)
    from PIL import ImageDraw
    tris = np.load(uv_file)
    m = Image.new('L', (W, H), 0)
    d = ImageDraw.Draw(m)
    for t in tris:
        d.polygon([(float(u) * W, (1 - float(v)) * H) for u, v in t], fill=255)
    m = m.filter(ImageFilter.MaxFilter(5))
    return (np.asarray(m) > 127).astype(np.float32)


def _prep():
    """prep_textures.py beside this file (python -I does not put the script's folder on sys.path)."""
    import importlib.util
    spec = importlib.util.spec_from_file_location('prep_textures', os.path.join(os.path.dirname(os.path.abspath(__file__)), 'prep_textures.py'))
    mod = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(mod)
    return mod


def push_pull(rgb, mask):
    return _prep().push_pull(rgb, mask)


# ------------------------------------------------------------------ skin

FACE_SAMPLES = [(0.40, 0.33), (0.60, 0.33), (0.50, 0.19), (0.45, 0.40), (0.55, 0.40)]


def skin_reference(head_rgb):
    """Median Lab of the cheeks and forehead (Rocketbox head UV: the face sits in the upper middle)."""
    H, W = head_rgb.shape[:2]
    lab = to_lab(head_rgb)
    vals = []
    r = int(0.025 * W)
    for u, v in FACE_SAMPLES:
        x, y = int(u * W), int(v * H)
        vals.append(lab[y - r:y + r, x - r:x + r].reshape(-1, 3))
    vals = np.concatenate(vals)
    return np.median(vals, 0), vals


def skin_mask(lab, ref, ref_vals):
    """Soft 0..1 skin weight per texel: chroma near the face's (distance scaled by the face's own spread), lightness in a
    band from deep shadow to highlight."""
    sa, sb = max(np.std(ref_vals[:, 1]), 2.5), max(np.std(ref_vals[:, 2]), 2.5)
    da = (lab[..., 1] - ref[1]) / (sa * 2.6 + 3.0)
    db = (lab[..., 2] - ref[2]) / (sb * 2.6 + 3.0)
    d = np.sqrt(da * da + db * db)
    Lok = (lab[..., 0] > ref[0] - 38) & (lab[..., 0] < ref[0] + 22)
    hard = (d < 1.0) & Lok
    # clean: a skin texel needs skin around it (drops lone texels in brown or pink fabric), then grow back a little
    m = Image.fromarray((hard * 255).astype(np.uint8))
    m = m.filter(ImageFilter.MinFilter(5)).filter(ImageFilter.MaxFilter(7))
    m = m.filter(ImageFilter.MaxFilter(3))
    m = np.asarray(m) > 127
    return np.clip(soft(m, 1.6) * 1.15, 0, 1)


# ------------------------------------------------------------------ garments

def kmeans(X, k, seed, iters=25):
    rng = np.random.default_rng(seed)
    C = [X[rng.integers(len(X))]]
    for _ in range(1, k):  # k-means++
        d = np.min(((X[:, None, :] - np.array(C)[None]) ** 2).sum(-1), 1)
        C.append(X[rng.choice(len(X), p=d / d.sum())])
    C = np.array(C)
    for _ in range(iters):
        lab = np.argmin(((X[:, None, :] - C[None]) ** 2).sum(-1), 1)
        for j in range(k):
            if np.any(lab == j):
                C[j] = X[lab == j].mean(0)
    return C


def nblur(arr, s, isl):
    """Blur that only averages texels on the UV islands (the fill around them must not pull edge texels its way)."""
    return blur(arr * isl, s) / np.maximum(blur(isl, s), 1e-3)


def garment_labels(rgb, skin, k, seed, isl):
    """Garment label per texel. Clustered on blurred chroma with a little blurred lightness (enough to part black, grey
    and white cloth), then clusters of nearly the same chroma and lightness are merged: the lit and shaded halves of one
    garment, or a stone-washed jean's light patches, stay one garment and get one colour."""
    lab = to_lab(rgb)
    fl, fa, fb = nblur(lab[..., 0], 8, isl), nblur(lab[..., 1], 4, isl), nblur(lab[..., 2], 4, isl)
    feat = np.stack([fl * 0.45, fa, fb], -1)
    cloth = (skin < 0.5) & (isl > 0.5)
    X = feat[cloth][:: max(1, cloth.sum() // 40000)]
    C = kmeans(X.astype(np.float32), k, seed)
    lbl = np.argmin(((feat[..., None, :] - C[None, None]) ** 2).sum(-1), -1)
    # merge near clusters, closest pair first, with the merged mean recomputed each time (agglomerative, not a chain:
    # beige -> brown -> black must not collapse into one garment)
    groups = {}
    for j in range(k):
        m = (lbl == j) & cloth
        if m.any():
            groups[j] = (np.array([fl[m].mean(), fa[m].mean(), fb[m].mean()]), int(m.sum()))
    remap = list(range(k))

    def close(p, q):
        dab = np.hypot(p[1] - q[1], p[2] - q[2])
        cp, cq = np.hypot(p[1], p[2]), np.hypot(q[1], q[2])
        dl = abs(p[0] - q[0])
        near = dab < 9 and dl < (24 if cp + cq > 16 else 12)
        # one dye in a faded or worn garment (stone-washed denim): same hue, different strength and lightness
        dh = abs((np.degrees(np.arctan2(p[2], p[1]) - np.arctan2(q[2], q[1])) + 180) % 360 - 180)
        wash = cp > 3.5 and cq > 3.5 and dh < 35 and dab < (16 if min(cp, cq) > 7 else 10) and dl < (30 if min(cp, cq) > 7 else 22)
        return near or wash, dab + dl * 0.5

    while True:
        best = None
        keys = sorted(groups)
        for x in range(len(keys)):
            for y in range(x + 1, len(keys)):
                ok, d = close(groups[keys[x]][0], groups[keys[y]][0])
                if ok and (best is None or d < best[0]):
                    best = (d, keys[x], keys[y])
        if best is None:
            break
        _, i, j = best
        (mi, ni), (mj, nj) = groups[i], groups[j]
        groups[i] = ((mi * ni + mj * nj) / (ni + nj), ni + nj)
        del groups[j]
        remap = [i if r == j else r for r in remap]
    lbl = np.array(remap)[lbl]
    # renumber 0..n-1, then a mode filter cleans single texels on cluster borders
    uniq = np.unique(lbl)
    lbl = np.searchsorted(uniq, lbl).astype(np.uint8)
    lbl = np.asarray(Image.fromarray(lbl * 20).filter(ImageFilter.ModeFilter(9))) // 20
    return lbl.astype(np.int32), lab


def recolour(rgb, skin, lbl, lab, prefix, variant, prior, isl, palettes=PALETTE):
    """One colourway. prior: cluster -> colours earlier colourways gave it (not repeated). palettes: PALETTE, or WIDE on a
    retry. Returns (new uint8 RGB, list of (cluster, share, from, to))."""
    lin = srgb_to_lin(rgb)
    lum = lin @ np.array([0.2126, 0.7152, 0.0722], np.float32)
    cloth_w = (1 - skin) * isl
    total = float(cloth_w.sum())
    out = lin.copy()
    used, notes = set(), []
    order = sorted(range(lbl.max() + 1), key=lambda j: -float(cloth_w[lbl == j].sum()))
    for j in order:
        m = lbl == j
        share = float(cloth_w[m].sum()) / max(total, 1)
        if share < 0.02:
            continue
        w = m.astype(np.float32) * cloth_w
        Lm = float(np.average(lab[..., 0][m], weights=cloth_w[m] + 1e-6))
        mean_rgb = np.average(rgb[m], 0, weights=cloth_w[m] + 1e-6)
        cls = lclass(Lm)
        mean_lum = float(np.average(lum[m], weights=cloth_w[m] + 1e-6))
        own = to_lab(mean_rgb[None])[0]

        def adjusted(p):
            """The palette colour at a lightness between its own and the garment's (mostly its own: a beige sweater
            made brown must read brown, not a lighter beige), as linear RGB."""
            t = srgb_to_lin(hexrgb(p))
            tl = float(t @ np.array([0.2126, 0.7152, 0.0722], np.float32))
            return t * np.clip((mean_lum * 0.3 + tl * 0.7) / max(tl, 1e-4), 0.5, 2.0)

        # colour distance in Lab between two palette entries
        def far(p, others, d):
            return all(np.linalg.norm(to_lab(hexrgb(p)[None])[0] - to_lab(hexrgb(o)[None])[0]) > d for o in others)

        def unlike_own(p):
            return np.linalg.norm(to_lab(lin_to_srgb(adjusted(p))[None])[0] - own) > 16

        # strictest first: unlike the other garments of this colourway, unlike earlier colourways of this garment, unlike
        # its own colour; each later tier gives one of these up
        tiers = [lambda p: far(p, used, 15) and far(p, prior.get(j, ()), 18) and unlike_own(p),
                 lambda p: p not in used and far(p, prior.get(j, ()), 12) and unlike_own(p),
                 lambda p: p not in used and p not in prior.get(j, ()) and unlike_own(p),
                 lambda p: p not in used and p not in prior.get(j, ()),
                 lambda p: p not in used]
        pal = next((c for c in ([p for p in palettes[cls] if t(p)] for t in tiers) if c), palettes[cls])
        pick = pal[hval(prefix, variant, j, round(Lm)) % len(pal)]
        used.add(pick)
        prior.setdefault(j, set()).add(pick)
        tgt = adjusted(pick)
        ratio = np.clip(lum / max(mean_lum, 1e-4), 0.12, 2.6)[..., None]
        new = tgt[None, None] * ratio
        ws = soft(m, 1.2)[..., None] * cloth_w[..., None]
        out = out * (1 - ws) + new * ws
        notes.append((j, round(share, 3), '#%02x%02x%02x' % tuple(int(v * 255) for v in mean_rgb), pick))
    res = (lin_to_srgb(out) * 255 + 0.5).clip(0, 255).astype(np.uint8)
    if isl.min() < 0.5:
        res = push_pull(res, isl > 0.5)  # the fill around the islands from the new colours (mips, filtering)
    return res, notes


# ------------------------------------------------------------------ hair on the scalp

def dark_hair_head(head_rgb, cards_rgba, factor, ref, ref_vals):
    """The head map's painted hair (texels whose colour is near the cards', away from the face and the eye/teeth area)
    multiplied by factor in sRGB, the same factor the Unity material applies to the cards."""
    lab = to_lab(head_rgb)
    a = cards_rgba[..., 3] > 127
    card_lab = to_lab(cards_rgba[..., :3][a].astype(np.float32) / 255)
    mu, sd = card_lab.mean(0), np.maximum(card_lab.std(0), [6, 2.5, 3])
    d = np.sqrt((((lab - mu) / (sd * np.array([2.2, 2.2, 2.2]))) ** 2).sum(-1))
    hair = d < 1.0
    sk = skin_mask(lab, ref, ref_vals) > 0.5
    H, W = hair.shape
    yy, xx = np.mgrid[0:H, 0:W]
    eyes = (xx < 0.36 * W) & (yy > 0.58 * H)          # eyeballs, teeth, tongue (bottom left of the head map)
    hair &= ~sk & ~eyes
    m = Image.fromarray((hair * 255).astype(np.uint8)).filter(ImageFilter.MinFilter(3)).filter(ImageFilter.MaxFilter(5))
    w = soft(np.asarray(m) > 127, 1.5)[..., None]
    dark = head_rgb * factor
    return ((head_rgb * (1 - w) + dark * w) * 255 + 0.5).clip(0, 255).astype(np.uint8)


def card_luma(cards_rgba):
    a = cards_rgba[..., 3] > 127
    c = cards_rgba[..., :3][a].astype(np.float32)
    return float((c @ np.array([0.299, 0.587, 0.114], np.float32)).mean())


# ------------------------------------------------------------------ main

def main():
    args = sys.argv[1:]
    texdir, prefix = args[0], args[1]
    n = int(args[args.index('--n') + 1]) if '--n' in args else 2
    hair_dark = float(args[args.index('--hair-dark') + 1]) if '--hair-dark' in args else 0.0
    sheet = args[args.index('--sheet') + 1] if '--sheet' in args else None
    uv_file = args[args.index('--uv') + 1] if '--uv' in args else None
    body = np.asarray(Image.open(os.path.join(texdir, f'{prefix}_body_color.jpg')).convert('RGB')).astype(np.float32) / 255
    head = np.asarray(Image.open(os.path.join(texdir, f'{prefix}_head_color.jpg')).convert('RGB')).astype(np.float32) / 255
    cards_p = os.path.join(texdir, f'{prefix}_opacity_color.png')
    cards = np.asarray(Image.open(cards_p).convert('RGBA')) if os.path.exists(cards_p) else None
    ref, ref_vals = skin_reference(head)
    lab = to_lab(body)
    skin = skin_mask(lab, ref, ref_vals)
    isl = islands(uv_file, body.shape[1], body.shape[0])
    lbl, lab = garment_labels(body, skin, 6, hval(prefix) % 10000, isl)
    tiles = [body, np.repeat(skin[..., None], 3, -1)]
    prior = {}
    cloth_w = (1 - skin) * isl
    made = [body]
    for v in range(1, n + 1):
        # the first try is the plain colourway (seeded by prefix and variant, as before); one too close to the own clothes
        # or an earlier colourway is tried again with other picks, then with the wider palettes; the most distinct wins
        best = None
        for attempt in range(8):
            pr = {k: set(c) for k, c in prior.items()}
            key = v if attempt == 0 else f'{v}r{attempt}'
            res, notes = recolour(body, skin, lbl, lab, prefix, key, pr, isl, PALETTE if attempt < 3 else WIDE)
            d = min(distinctness(res, m, cloth_w) for m in made)
            if best is None or d > best[0]:
                best = (d, res, notes, pr, attempt)
            if d >= MIN_DISTINCT:
                break
        d, res, notes, prior, attempt = best
        made.append(res)
        dst = os.path.join(texdir, f'{prefix}_body_o{v}_color.jpg')
        Image.fromarray(res).save(dst, 'JPEG', quality=90, optimize=True)
        print(f'{prefix} o{v}: {os.path.getsize(dst) / 1e3:.0f} kB dE {d:.1f}{f" (try {attempt + 1})" if attempt else ""}{"" if d >= MIN_DISTINCT else " LOW"}',
              ' '.join(f'{s:.0%}:{a}->{b}' for _, s, a, b in notes), flush=True)
        tiles.append(res.astype(np.float32) / 255)
    if cards is not None:
        print(f'{prefix} hair card luma {card_luma(cards):.0f}')
    if hair_dark > 0 and cards is not None:
        hd = dark_hair_head(head, cards, hair_dark, ref, ref_vals)
        dst = os.path.join(texdir, f'{prefix}_head_hd_color.jpg')
        Image.fromarray(hd).save(dst, 'JPEG', quality=90, optimize=True)
        print(f'{prefix} head_hd x{hair_dark}: {os.path.getsize(dst) / 1e3:.0f} kB')
        tiles += [head, hd.astype(np.float32) / 255]
    if sheet:
        pal = np.array([[230, 25, 75], [60, 180, 75], [255, 225, 25], [0, 130, 200], [245, 130, 48], [145, 30, 180], [70, 240, 240]], np.float32) / 255
        tiles.append(np.where(skin[..., None] > 0.5, 1.0, pal[lbl % len(pal)]) * (0.25 + 0.75 * isl[..., None]))
        t = [Image.fromarray((x * 255).astype(np.uint8)).resize((384, 384)) for x in tiles]
        s = Image.new('RGB', (384 * len(t), 384))
        for i, im in enumerate(t):
            s.paste(im, (384 * i, 0))
        s.save(sheet)


if __name__ == '__main__':
    main()

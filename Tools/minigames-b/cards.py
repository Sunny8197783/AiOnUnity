# Lifts the faint "card" off an item photograph (python -I cards.py <dir of item PNGs>; also used by install.py).
# Cycles' shadow catcher darkens the whole frame a little (the soft ambient occlusion of a wide studio), so every item
# came with a faint dark rectangle at its grid cell's size: on the bag's lining that read as a sticker, not a thing
# lying in the bag. The floor of that darkening is read from the picture's border and taken out, and what shadow is
# left fades out before the edge, so only the contact shadow under the item stays. Opaque pixels are untouched.
import os, sys, glob
import numpy as np
from PIL import Image


def uncard(im):
    a = np.asarray(im.convert('RGBA'), dtype=np.float32)
    al = a[..., 3] / 255.0
    border = np.concatenate([al[0], al[-1], al[:, 0], al[:, -1]])
    floor = float(np.median(border))
    if floor < 0.004 and border.max() < 0.05:
        return im.convert('RGBA'), floor
    a2 = np.clip((al - floor) / max(1e-3, 1 - floor), 0, 1)
    h, w = al.shape
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    m = max(4.0, 0.08 * min(w, h))  # the fade band: 8% of the short side
    d = np.minimum(np.minimum(xx + 0.5, w - 0.5 - xx), np.minimum(yy + 0.5, h - 0.5 - yy))
    edge = np.clip(d / m, 0, 1)
    edge = edge * edge * (3 - 2 * edge)
    solid = np.clip((a2 - 0.6) / 0.35, 0, 1)  # the item itself (it may touch the frame): no fade
    solid = solid * solid * (3 - 2 * solid)
    a3 = a2 * (edge + (1 - edge) * solid)
    out = a.copy()
    out[..., 3] = a3 * 255.0
    return Image.fromarray(out.clip(0, 255).astype(np.uint8), 'RGBA'), floor


if __name__ == '__main__':
    for f in sorted(glob.glob(os.path.join(sys.argv[1], '*.png'))):
        im, floor = uncard(Image.open(f))
        im.save(f, optimize=True)
        print(os.path.basename(f), 'floor %.3f' % floor)

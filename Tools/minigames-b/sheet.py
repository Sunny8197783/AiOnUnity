# Contact sheet of the item renders over a bag-fabric colour, each at its grid size (for review).
# python -I sheet.py <renders dir> <out.png> [cell px]
import glob, os, sys
from PIL import Image, ImageDraw

src, out = sys.argv[1], sys.argv[2]
cell = int(sys.argv[3]) if len(sys.argv) > 3 else 96
files = sorted(glob.glob(os.path.join(src, '*.png')))
W = cell * 14
x = y = 0
rows = []
placed = []
rh = 0
for f in files:
    im = Image.open(f).convert('RGBA')
    w, h = round(im.width / 256 * cell), round(im.height / 256 * cell)
    if x + w > W:
        x = 0; y += rh + 22; rh = 0
    placed.append((f, x, y, w, h))
    x += w + 8; rh = max(rh, h)
sheet = Image.new('RGBA', (W, y + rh + 22), (34, 40, 52, 255))
d = ImageDraw.Draw(sheet)
for f, x, y, w, h in placed:
    im = Image.open(f).convert('RGBA').resize((w, h), Image.LANCZOS)
    d.rectangle((x, y, x + w - 1, y + h - 1), outline=(70, 80, 96, 255))
    sheet.alpha_composite(im, (x, y))
    d.text((x + 2, y + h + 4), os.path.basename(f)[:-4], fill=(200, 200, 200, 255))
sheet.save(out)
print(out, sheet.size)

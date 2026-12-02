# Printed labels for the item renders (host Python with Pillow: python -I labels.py <font.ttf> <out dir>).
# Every name on them is fictional (연무 is the game's fictional town); no real brand, logo or banknote design.
import os
import sys
from PIL import Image, ImageDraw, ImageFilter

FONT, OUT = sys.argv[1], sys.argv[2]
os.makedirs(OUT, exist_ok=True)


def font(size):
    from PIL import ImageFont
    return ImageFont.truetype(FONT, size)


def canvas(w, h, bg):
    im = Image.new('RGBA', (w, h), bg)
    return im, ImageDraw.Draw(im)


def centre(d, xy, text, size, fill, anchor='mm'):
    d.text(xy, text, font=font(size), fill=fill, anchor=anchor)


def noise_paper(im, amount=10, seed=1):
    import random
    r = random.Random(seed)
    px = im.load()
    w, h = im.size
    for _ in range(w * h // 6):
        x, y = r.randrange(w), r.randrange(h)
        c = px[x, y]
        k = r.randint(-amount, amount)
        px[x, y] = (max(0, min(255, c[0] + k)), max(0, min(255, c[1] + k)), max(0, min(255, c[2] + k)), c[3])
    return im


def save(im, name):
    im.save(os.path.join(OUT, name + '.png'))


# --- water bottle label (wraps round the bottle: 1024 x 256) ---
for name, vol in (('water_2l', '2L'), ('water_500', '500mL')):
    im, d = canvas(1024, 256, (246, 250, 252, 255))
    d.rectangle((0, 0, 1024, 36), fill=(20, 92, 170, 255))
    d.rectangle((0, 220, 1024, 256), fill=(20, 92, 170, 255))
    # a mountain line and the brand on two faces of the wrap
    for ox in (0, 512):
        d.polygon([(ox + 40, 200), (ox + 150, 90), (ox + 210, 140), (ox + 290, 70), (ox + 420, 200)], fill=(126, 182, 228, 255))
        d.polygon([(ox + 270, 92), (ox + 290, 70), (ox + 312, 92)], fill=(255, 255, 255, 255))
        centre(d, (ox + 256, 120), '연무샘', 74, (12, 60, 120, 255))
        centre(d, (ox + 256, 186), f'먹는샘물  {vol}', 34, (20, 92, 170, 255))
    save(im, 'lbl_' + name)

# --- tuna can band (1024 x 160) ---
im, d = canvas(1024, 160, (18, 44, 92, 255))
d.rectangle((0, 0, 1024, 18), fill=(212, 170, 72, 255))
d.rectangle((0, 142, 1024, 160), fill=(212, 170, 72, 255))
for ox in (0, 512):
    centre(d, (ox + 200, 82), '참치', 84, (255, 255, 255, 255))
    d.ellipse((ox + 330, 52, ox + 470, 112), fill=(120, 160, 200, 255))
    d.polygon([(ox + 460, 82), (ox + 500, 54), (ox + 500, 110)], fill=(120, 160, 200, 255))
    centre(d, (ox + 400, 132), '살코기 100g', 22, (212, 170, 72, 255))
save(im, 'lbl_tuna')

# --- instant rice lid (512 x 440) ---
im, d = canvas(512, 440, (250, 248, 240, 255))
d.rounded_rectangle((16, 16, 496, 424), 40, outline=(196, 40, 36, 255), width=10)
d.ellipse((120, 150, 392, 330), fill=(236, 232, 222, 255), outline=(170, 160, 140, 255), width=4)
for i in range(60):
    import random
    r = random.Random(i)
    x, y = r.randint(150, 360), r.randint(175, 305)
    d.ellipse((x, y, x + 16, y + 8), fill=(255, 255, 252, 255), outline=(220, 214, 200, 255))
centre(d, (256, 90), '즉석밥', 82, (196, 40, 36, 255))
centre(d, (256, 380), '210g · 전자레인지 2분', 28, (90, 80, 70, 255))
save(noise_paper(im, 6), 'lbl_rice')

# --- ramen pack top (768 x 512) ---
im, d = canvas(768, 512, (204, 30, 32, 255))
d.ellipse((380, 170, 740, 470), fill=(250, 240, 220, 255))
d.ellipse((400, 186, 720, 400), fill=(214, 120, 40, 255))
for i in range(9):
    d.arc((410 + i * 8, 200 + i * 4, 700 - i * 6, 390 - i * 5), 200, 340, fill=(250, 214, 120, 255), width=6)
centre(d, (210, 210), '라면', 150, (255, 222, 60, 255))
centre(d, (210, 330), '얼큰한 국물', 44, (255, 255, 255, 255))
centre(d, (210, 420), '120g', 34, (255, 222, 60, 255))
save(im, 'lbl_ramen')

# --- dry biscuit pack (512 x 400), and last year's faded one ---
for name, bg, ink, sub in (('lbl_bars', (196, 182, 132, 255), (62, 74, 40, 255), '비상식량 · 100g'),
                           ('lbl_bars_old', (178, 172, 150, 255), (110, 112, 96, 255), '비상식량 · 100g')):
    im, d = canvas(512, 400, bg)
    d.rectangle((0, 0, 512, 60), fill=ink)
    d.rectangle((0, 340, 512, 400), fill=ink)
    centre(d, (256, 180), '건빵', 140, ink)
    centre(d, (256, 290), sub, 34, ink)
    for i in range(6):
        x = 60 + i * 72
        d.rounded_rectangle((x, 72, x + 44, 104), 8, fill=(222, 196, 130, 255), outline=(150, 120, 70, 255), width=2)
    im = noise_paper(im, 14 if 'old' in name else 6, 3)
    if 'old' in name:
        im = im.filter(ImageFilter.GaussianBlur(0.8))
        d = ImageDraw.Draw(im)
        d.rounded_rectangle((300, 300, 500, 386), 10, fill=(255, 255, 255, 230))
        centre(d, (400, 330), '유통기한', 26, (80, 80, 80, 255))
        centre(d, (400, 364), '지난해 3월', 26, (190, 40, 40, 255))
    save(im, name)

# --- wet wipes top (768 x 448) ---
im, d = canvas(768, 448, (232, 244, 250, 255))
d.rectangle((0, 380, 768, 448), fill=(70, 150, 210, 255))
for i in range(5):
    d.ellipse((560 + i * 30, 40 + i * 50, 620 + i * 30, 100 + i * 50), fill=(180, 220, 244, 255))
centre(d, (190, 120), '물티슈', 86, (30, 100, 170, 255))
centre(d, (190, 210), '100매 · 무향', 36, (70, 120, 160, 255))
save(im, 'lbl_wipes')

# --- butane can band (1024 x 300) ---
im, d = canvas(1024, 300, (244, 244, 240, 255))
d.rectangle((0, 0, 1024, 70), fill=(232, 110, 28, 255))
d.rectangle((0, 230, 1024, 300), fill=(232, 110, 28, 255))
for ox in (0, 512):
    centre(d, (ox + 256, 140), '부탄가스', 86, (40, 40, 44, 255))
    centre(d, (ox + 256, 200), '220g · 휴대용 연소기용', 30, (120, 60, 20, 255))
save(im, 'lbl_butane')

# --- envelope (512 x 360): 비상금 written by hand ---
im, d = canvas(512, 360, (238, 232, 216, 255))
d.polygon([(0, 0), (256, 170), (512, 0)], fill=(226, 218, 198, 255), outline=(200, 190, 170, 255))
centre(d, (256, 250), '비상금', 74, (40, 50, 90, 255))
save(noise_paper(im, 6, 5), 'lbl_envelope')

# --- emergency contact card (512 x 320) ---
im, d = canvas(512, 320, (252, 252, 248, 255))
d.rectangle((0, 0, 512, 64), fill=(220, 60, 50, 255))
centre(d, (256, 34), '비상연락처', 40, (255, 255, 255, 255))
rows = ('가족', '이웃', '직장', '집결지')
for i, r in enumerate(rows):
    y = 100 + i * 52
    d.text((28, y), r, font=font(28), fill=(60, 60, 60, 255))
    d.line((130, y + 34, 488, y + 34), fill=(170, 170, 170, 255), width=2)
    d.line((140, y + 22, 140 + 60 + i * 37, y + 18), fill=(40, 60, 140, 255), width=3)
save(im, 'lbl_contact')

# --- ID card (512 x 320), plainly fictional: no real card's layout, emblem or number ---
im, d = canvas(512, 320, (226, 236, 244, 255))
d.rectangle((0, 0, 512, 56), fill=(70, 110, 160, 255))
centre(d, (256, 30), '신분증 (게임 속 가상)', 30, (255, 255, 255, 255))
d.rounded_rectangle((26, 80, 160, 250), 10, fill=(200, 210, 220, 255))
d.ellipse((60, 104, 126, 170), fill=(150, 160, 174, 255))
d.pieslice((40, 170, 146, 290), 180, 360, fill=(150, 160, 174, 255))
d.text((186, 92), '이름  정민', font=font(32), fill=(30, 40, 60, 255))
for i in range(3):
    d.rounded_rectangle((186, 150 + i * 34, 470 - i * 40, 166 + i * 34), 6, fill=(170, 186, 204, 255))
save(im, 'lbl_id')

# --- document copy (400 x 520) ---
im, d = canvas(400, 520, (250, 250, 246, 255))
centre(d, (200, 50), '주민등록표 사본', 30, (40, 40, 40, 255))
for i in range(12):
    y = 100 + i * 30
    d.rectangle((30, y, 370 - (i * 37) % 120, y + 10), fill=(186, 186, 186, 255))
d.ellipse((260, 400, 360, 500), outline=(200, 50, 50, 255), width=6)
centre(d, (310, 450), '사본', 34, (200, 50, 50, 255))
save(noise_paper(im, 5, 9), 'lbl_doc')

# --- pill organizer lids (1024 x 128): the days of the week ---
im, d = canvas(1024, 128, (0, 0, 0, 0))
cols = [(230, 80, 80), (240, 150, 60), (240, 210, 70), (90, 190, 100), (70, 150, 220), (110, 90, 200), (200, 90, 180)]
for i, day in enumerate('월화수목금토일'):
    x = i * 146
    d.rectangle((x, 0, x + 146, 128), fill=(*cols[i], 255))
    centre(d, (x + 73, 64), day, 64, (255, 255, 255, 255))
save(im, 'lbl_pills')

# --- trash bag roll band (512 x 128) ---
im, d = canvas(512, 128, (246, 246, 240, 255))
centre(d, (256, 50), '대용량 봉투', 46, (40, 40, 40, 255))
centre(d, (256, 98), '50L · 20매', 28, (90, 90, 90, 255))
save(im, 'lbl_trash')

# --- radio front (512 x 256): grille, LCD, the band ---
im, d = canvas(512, 256, (46, 48, 52, 255))
for y in range(24, 232, 14):
    for x in range(24, 236, 14):
        d.ellipse((x, y, x + 8, y + 8), fill=(16, 17, 19, 255))
d.rounded_rectangle((270, 30, 490, 110), 10, fill=(30, 26, 12, 255))
centre(d, (380, 70), '89.1', 54, (255, 196, 90, 255))
d.text((270, 130), 'FM · AM', font=font(28), fill=(200, 200, 200, 255))
d.rounded_rectangle((270, 176, 490, 226), 8, fill=(232, 120, 40, 255))
centre(d, (380, 200), '비상 라디오', 30, (30, 20, 10, 255))
save(im, 'lbl_radio')

# --- hearing aid battery card (512 x 320) ---
im, d = canvas(512, 320, (40, 120, 190, 255))
centre(d, (256, 40), '보청기 전지 · 6개', 32, (255, 255, 255, 255))
save(im, 'lbl_hearing')

# --- 3-day food sticker and generic white ---
im, d = canvas(64, 64, (255, 255, 255, 255))
save(im, 'white')
print('labels ok')

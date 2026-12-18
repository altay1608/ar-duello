"""Düello arayüz kaplaması: Kenney UI Pack Sci-Fi (CC0) şekillerinden koyu taktik paneller/butonlar,
Kenney Game Icons (CC0) ikonları ve basit çizilmiş altın ikonları üretir.
Kullanım: python3 make_skin.py <kenney_kök> <çıktı_klasörü>"""
import sys, os, json
import numpy as np, cv2
from PIL import Image

SRC, OUT = sys.argv[1], sys.argv[2]
os.makedirs(OUT, exist_ok=True)
S = 256  # çıktı boyu (Unity'de 200 piksel/birim -> 128 birim)
EX = os.path.join(SRC, 'ui-pack-scifi/PNG/Extra/Double')


def alpha(name, size=S):
    im = np.array(Image.open(os.path.join(EX, name)).convert('RGBA'))
    a = im[..., 3].astype(np.float32) / 255
    a = cv2.resize(a, (size - 4, size - 4), interpolation=cv2.INTER_CUBIC).clip(0, 1)
    return cv2.copyMakeBorder(a, 2, 2, 2, 2, cv2.BORDER_CONSTANT, value=0)


def chamfer_mask(kind):
    # Kenney'in köşesi kesik paneli: sol üst + sağ alt kesik (klasik bilim-kurgu), ya da dört köşe
    if kind == 'tlbr':
        return np.minimum(alpha('panel_glass_notch_tl.png'), alpha('panel_glass_notch_br.png'))
    if kind == 'all':
        return alpha('panel_glass_notches.png')
    if kind == 'br':
        return alpha('panel_glass_notch_br.png')
    return alpha('panel_glass.png')


def inside_dist(mask):
    m = cv2.copyMakeBorder((mask > 0.5).astype(np.uint8), 2, 2, 2, 2, cv2.BORDER_CONSTANT, value=0)
    return cv2.distanceTransform(m, cv2.DIST_L2, 5)[2:-2, 2:-2]


def grad(h, top, bot):
    t = np.linspace(0, 1, h, dtype=np.float32)[:, None, None]
    return np.array(top, np.float32)[None, None] * (1 - t) + np.array(bot, np.float32)[None, None] * t


def compose(mask, fill_top, fill_bot, fill_a, border, border_w, glow=0.0, inner=None, depth=None, corner=None):
    h, w = mask.shape
    d = inside_dist(mask)
    rgb = np.broadcast_to(grad(h, fill_top, fill_bot), (h, w, 3)).copy()
    a = np.full((h, w), fill_a, np.float32)
    if depth is not None:  # alt kenarda koyu şerit (buton derinliği)
        col, px = depth
        ys = np.arange(h)[:, None]
        band = ((ys > h - px - border_w * 2) & (d > border_w)).astype(np.float32)
        rgb = rgb * (1 - band[..., None]) + np.array(col, np.float32) * band[..., None]
    if glow > 0:  # kenardan içeri yumuşak ışıma
        g = np.exp(-np.maximum(d - border_w, 0) / 18.0) * glow
        rgb = rgb * (1 - g[..., None]) + np.array(border[:3], np.float32) * g[..., None]
        a = np.maximum(a, g)
    if inner is not None:  # içte ince çizgi
        col, off = inner
        line = np.clip(1.2 - np.abs(d - off), 0, 1) * col[3]
        rgb = rgb * (1 - line[..., None]) + np.array(col[:3], np.float32) * line[..., None]
    # kenar çizgisi (kenar yumuşatmalı)
    edge = np.clip(border_w + 0.5 - d, 0, 1)
    rgb = rgb * (1 - edge[..., None]) + np.array(border[:3], np.float32) * edge[..., None]
    a = a * (1 - edge) + border[3] * edge
    if corner is not None:  # kesik köşelerde kalın vurgu
        col, cm = corner
        e2 = np.clip(border_w * 2.6 + 0.5 - d, 0, 1) * cm
        rgb = rgb * (1 - e2[..., None]) + np.array(col[:3], np.float32) * e2[..., None]
        a = np.maximum(a, e2 * col[3])
    a = a * mask
    out = np.dstack([rgb.clip(0, 1), a.clip(0, 1)])
    return (out * 255 + 0.5).astype(np.uint8)


def corner_zone(mask, kind):
    # kesik köşelerin olduğu bölge: kare panelden farkın çevresi
    full = alpha('panel_glass.png')
    cut = np.clip(full - mask, 0, 1)
    z = cv2.dilate((cut > 0.3).astype(np.uint8), np.ones((31, 31), np.uint8)).astype(np.float32)
    return cv2.GaussianBlur(z, (9, 9), 0)


def save(arr, name):
    Image.fromarray(arr, 'RGBA').save(os.path.join(OUT, name + '.png'))


meta = {}  # ad -> 9 dilim kenarı (piksel)
CY = (0.33, 0.82, 1.0)

m = chamfer_mask('tlbr'); cz = corner_zone(m, 'tlbr')
save(compose(m, (0.075, 0.11, 0.19), (0.035, 0.055, 0.10), 0.94, CY + (0.95,), 3.0, glow=0.22,
             inner=((0.55, 0.8, 1.0, 0.22), 9), corner=(CY + (1.0,), cz)), 'panel'); meta['panel'] = 64
save(compose(m, (0.11, 0.15, 0.24), (0.06, 0.085, 0.14), 0.96, (0.48, 0.6, 0.76, 0.85), 2.5, glow=0.08,
             inner=((1, 1, 1, 0.10), 7), corner=((0.6, 0.8, 1.0, 0.9), cz)), 'btn_dark'); meta['btn_dark'] = 60
save(compose(m, (1.0, 0.87, 0.36), (0.95, 0.62, 0.10), 1.0, (1.0, 0.97, 0.78, 1.0), 3.0,
             inner=((1, 1, 0.9, 0.35), 8), depth=((0.72, 0.42, 0.05), 10)), 'btn_gold'); meta['btn_gold'] = 60
save(compose(m, (0.25, 0.56, 1.0), (0.10, 0.27, 0.68), 1.0, (0.62, 0.9, 1.0, 1.0), 3.0,
             inner=((0.8, 0.95, 1, 0.3), 8), depth=((0.06, 0.16, 0.45), 10)), 'btn_blue'); meta['btn_blue'] = 60
save(compose(m, (0.98, 0.36, 0.30), (0.68, 0.10, 0.08), 1.0, (1.0, 0.75, 0.7, 1.0), 3.0,
             inner=((1, 0.85, 0.8, 0.3), 8), depth=((0.42, 0.05, 0.04), 10)), 'btn_red'); meta['btn_red'] = 60
save(compose(m, (0.10, 0.14, 0.22), (0.06, 0.08, 0.13), 0.92, (0.36, 0.46, 0.62, 0.7), 2.0,
             inner=((1, 1, 1, 0.06), 7)), 'card'); meta['card'] = 56
save(compose(m, (0.10, 0.30, 0.46), (0.05, 0.15, 0.26), 0.97, CY + (1.0,), 4.0, glow=0.35,
             corner=(CY + (1.0,), cz)), 'card_sel'); meta['card_sel'] = 56
save(compose(m, (0.20, 0.17, 0.08), (0.10, 0.08, 0.04), 0.96, (1.0, 0.8, 0.3, 1.0), 4.0, glow=0.3,
             corner=((1.0, 0.85, 0.35, 1.0), cz)), 'card_gold'); meta['card_gold'] = 56

# onay kutusu (dört köşe kesik)
ma = chamfer_mask('all')
save(compose(ma, (0.10, 0.14, 0.22), (0.06, 0.08, 0.13), 0.95, (0.5, 0.65, 0.85, 0.9), 3.0), 'box'); meta['box'] = 60
save(compose(ma, (0.55, 0.92, 1.0), (0.2, 0.65, 0.95), 1.0, (0.85, 1.0, 1.0, 1.0), 3.0), 'box_on'); meta['box_on'] = 60

# çubuklar (64x32, yatay dilim)
def bar(top, bot, border, name):
    h, w = 32, 64
    mm = np.ones((h, w), np.float32); mm[[0, -1], :] = 0; mm[:, [0, -1]] = 0
    mm = cv2.GaussianBlur(mm, (3, 3), 0)
    arr = compose(mm, top, bot, 1.0, border, 1.5)
    save(arr, name)
bar((0.6, 0.95, 1.0), (0.15, 0.6, 0.95), (0.85, 1, 1, 1), 'bar_fill'); meta['bar_fill'] = 12
bar((0.12, 0.16, 0.24), (0.08, 0.1, 0.16), (0.3, 0.4, 0.55, 0.8), 'bar_bg'); meta['bar_bg'] = 12

# arka plan ızgarası (döşenir)
g = np.zeros((128, 128, 4), np.uint8)
g[:, :, :3] = (90, 180, 255)
g[0, :, 3] = 26; g[:, 0, 3] = 26; g[64, :, 3] = 10; g[:, 64, 3] = 10
for y in (0, 64):
    for x in (0, 64):
        g[y, max(0, x - 3):x + 4, 3] = 60; g[max(0, y - 3):y + 4, x, 3] = 60
save(g, 'grid'); meta['grid'] = 0

# ince ayırıcı çizgi
dv = np.zeros((8, 256, 4), np.uint8); dv[..., :3] = (90, 200, 255)
x = np.linspace(-1, 1, 256); dv[3:5, :, 3] = (np.clip(1 - np.abs(x) ** 2, 0, 1) * 200).astype(np.uint8)
save(dv, 'divider'); meta['divider'] = 0

# ikonlar: Kenney Game Icons (beyaz) 100px -> 128px ortalanmış
IC = os.path.join(SRC, 'game-icons/PNG/White/2x')
for n in ['gear', 'shoppingCart', 'locked', 'unlocked', 'checkmark', 'star', 'trophy', 'medal1', 'target',
          'multiplayer', 'singleplayer', 'return', 'information', 'audioOn', 'home', 'exclamation', 'plus', 'power']:
    im = Image.open(os.path.join(IC, n + '.png')).convert('RGBA')
    c = Image.new('RGBA', (128, 128), (0, 0, 0, 0)); c.alpha_composite(im, (14, 14))
    c.save(os.path.join(OUT, 'ic_' + n + '.png')); meta['ic_' + n] = 0

# altın sikke ikonu ve sikke yığını (kendi çizimimiz)
def coin(cx, cy, r, img):
    yy, xx = np.mgrid[0:img.shape[0], 0:img.shape[1]].astype(np.float32)
    d = np.sqrt((xx - cx) ** 2 + (yy - cy) ** 2)
    a = np.clip(r + 0.5 - d, 0, 1)
    t = ((yy - (cy - r)) / (2 * r)).clip(0, 1)
    body = np.dstack([1.0 - 0.05 * t, 0.86 - 0.3 * t, 0.32 - 0.25 * t])
    rim = np.clip(1.5 - np.abs(d - r * 0.78), 0, 1)
    body = body * (1 - rim[..., None] * 0.45)
    # parıltı
    hl = np.clip(1 - np.sqrt((xx - cx + r * 0.35) ** 2 + (yy - cy + r * 0.4) ** 2) / (r * 0.45), 0, 1) * 0.55
    body = body * (1 - hl[..., None]) + hl[..., None]
    edge = np.clip(1.6 - np.abs(d - r + 1), 0, 1)
    body = body * (1 - edge[..., None]) + np.array([0.6, 0.36, 0.04]) * edge[..., None]
    out = img[..., :3] * (1 - a[..., None]) + body * a[..., None]
    img[..., :3] = out; img[..., 3] = np.maximum(img[..., 3], a)
    # yıldız işareti
    pts = []
    for k in range(10):
        ang = -np.pi / 2 + k * np.pi / 5; rr = r * (0.42 if k % 2 == 0 else 0.18)
        pts.append([cx + rr * np.cos(ang), cy + rr * np.sin(ang)])
    st = np.zeros(img.shape[:2], np.uint8)
    cv2.fillPoly(st, [np.array(pts, np.int32) * 1], 255, lineType=cv2.LINE_AA)
    s = st.astype(np.float32) / 255 * a
    img[..., :3] = img[..., :3] * (1 - s[..., None]) + np.array([0.72, 0.45, 0.06]) * s[..., None]

def coins(name, spots):
    img = np.zeros((128, 128, 4), np.float32)
    for (x, y, r) in spots: coin(x, y, r, img)
    save((img.clip(0, 1) * 255 + 0.5).astype(np.uint8), name); meta[name] = 0

coins('ic_coin', [(64, 64, 52)])
coins('ic_coins2', [(48, 74, 38), (80, 54, 38)])
coins('ic_coins3', [(40, 82, 32), (88, 82, 32), (64, 46, 32)])
coins('ic_coins4', [(34, 88, 28), (64, 92, 28), (94, 88, 28), (50, 56, 28), (80, 52, 28)])
coins('ic_chest', [(30, 96, 24), (56, 100, 24), (82, 100, 24), (106, 94, 22), (44, 70, 24), (72, 68, 24), (98, 70, 22), (58, 40, 24), (84, 42, 22)])

with open(os.path.join(OUT, 'skin.json'), 'w') as f: json.dump(meta, f, indent=1)
print('ok', len(meta))

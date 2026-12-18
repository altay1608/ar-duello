# Düello: mermi deliği dokusu (2x2 atlas, 4 çeşit). Ortası koyu yanık delik, çevresinde kırık sıva,
# ince çatlaklar ve dışa doğru sönen is. Çıktı: Assets/Resources/Fx/fx_bullethole.png (RGBA, 512x512)
import numpy as np, cv2, sys
rng = np.random.default_rng(7)
N = 256

def noise(n, scale, seed):
    r = np.random.default_rng(seed)
    small = r.random((n // scale + 2, n // scale + 2)).astype(np.float32)
    return cv2.resize(small, (n, n), interpolation=cv2.INTER_CUBIC)

def hole(seed):
    r = np.random.default_rng(seed)
    yy, xx = np.mgrid[0:N, 0:N].astype(np.float32)
    cx, cy = N / 2 + r.uniform(-4, 4), N / 2 + r.uniform(-4, 4)
    dx, dy = xx - cx, yy - cy
    d = np.sqrt(dx * dx + dy * dy) / (N / 2)
    ang = np.arctan2(dy, dx)
    # düzensiz kenar: açıya bağlı gürültü
    wob = np.zeros_like(d)
    for k, a in [(5, 0.10), (9, 0.06), (17, 0.035), (31, 0.02)]:
        wob += a * np.sin(ang * k + r.uniform(0, 6.28))
    n1 = noise(N, 8, seed + 1); n2 = noise(N, 3, seed + 2)
    core_r = r.uniform(0.11, 0.15)
    chip_r = r.uniform(0.30, 0.40)
    soot_r = r.uniform(0.62, 0.8)
    dd = d * (1 + wob * 0.9) + (n1 - 0.5) * 0.06
    core = np.clip((core_r - dd) / 0.025, 0, 1)            # delik (siyah)
    rim = np.clip((core_r + 0.05 - dd) / 0.05, 0, 1) - core  # yanık kenar
    chip = np.clip((chip_r - dd) / 0.05, 0, 1)             # kopan sıva alanı
    soot = np.clip(1 - dd / soot_r, 0, 1) ** 1.6            # is
    # çatlaklar
    cr = np.zeros((N, N), np.float32)
    for i in range(r.integers(5, 9)):
        a = r.uniform(0, 6.28); L = r.uniform(0.35, 0.95) * N / 2; x, y = cx, cy
        pts = []
        steps = 18
        for s in range(steps):
            a += r.normal(0, 0.28)
            x += np.cos(a) * L / steps; y += np.sin(a) * L / steps
            pts.append((int(x), int(y)))
        prev = (int(cx), int(cy))
        for j, p in enumerate(pts):
            w = max(1, int(round(3 * (1 - j / steps))))
            cv2.line(cr, prev, p, 1.0, w, cv2.LINE_AA); prev = p
            if r.random() < 0.15:   # dal
                b = a + r.choice([-1, 1]) * r.uniform(0.5, 1.1); bx, by = p
                for k in range(6):
                    nb = (int(bx + np.cos(b) * L / steps), int(by + np.sin(b) * L / steps))
                    cv2.line(cr, (int(bx), int(by)), nb, 0.8, 1, cv2.LINE_AA); bx, by = nb
    cr = cv2.GaussianBlur(cr, (0, 0), 0.6)
    # renk: koyu kahve-siyah is, açık gri kırık sıva iç yüzü, siyah delik
    col = np.zeros((N, N, 3), np.float32)
    base_chip = 0.62 + (n2 - 0.5) * 0.25          # kırık sıvanın açık rengi (içerisi)
    shade = 0.5 + 0.5 * np.clip((dx * -0.6 + dy * -0.8) / (N / 2 * chip_r + 1e-3), -1, 1)  # içe çukur gölgesi
    chip_col = base_chip * (0.55 + 0.45 * shade)
    a = np.zeros((N, N), np.float32)
    # katmanlar alttan üste
    soot_a = soot * 0.55 * (0.7 + 0.6 * n1)
    col[:] = np.stack([0.09, 0.075, 0.06])[None, None, :]
    a = soot_a
    chip_m = chip * (1 - core)
    for c in range(3):
        col[..., c] = col[..., c] * (1 - chip_m) + chip_col * [0.98, 0.95, 0.9][c] * chip_m
    a = np.maximum(a, chip_m * 0.95)
    # kırık kenara koyu çizgi
    edge = np.clip(1 - np.abs(dd - chip_r) / 0.018, 0, 1) * 0.9
    col *= (1 - edge[..., None] * 0.7); a = np.maximum(a, edge * 0.8)
    # yanık halka ve delik
    burn = np.clip(rim * 1.0, 0, 1)
    col *= (1 - burn[..., None] * 0.85); a = np.maximum(a, burn)
    col *= (1 - core[..., None]); a = np.maximum(a, core)
    # çatlaklar (koyu)
    crm = cr * (1 - chip_m * 0.6) * np.clip(1.25 - d, 0, 1)
    col *= (1 - crm[..., None] * 0.8); a = np.maximum(a, crm * 0.85)
    # kenarı pürüzsüz kapat
    a *= np.clip((1.0 - d) / 0.08, 0, 1)
    out = np.dstack([np.clip(col, 0, 1), np.clip(a, 0, 1)])
    return (out * 255).astype(np.uint8)

atlas = np.zeros((N * 2, N * 2, 4), np.uint8)
for i in range(4):
    y, x = divmod(i, 2)
    atlas[y * N:(y + 1) * N, x * N:(x + 1) * N] = hole(100 + i * 17)
out = sys.argv[1]
cv2.imwrite(out, cv2.cvtColor(atlas, cv2.COLOR_RGBA2BGRA))
print("ok", out)

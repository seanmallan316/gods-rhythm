"""Raises the hill the sanctuary lies in, once: site.py <world folder>. A bowl of steps cut into it (the numbers of sanct.py), level ground in the middle and along the way in,
a wooded rim, a cliff on the side of the lake. Water, bounds, slopes, plants and the guiding light's map follow"""
import sys, struct, numpy as np, cv2, json
O = sys.argv[1]; X0, Z0, YAW = -1034., 694., .947; K = 0.009765774013885
FAN, R1, R2, R3, RIM, Y1, Y2, WALL = np.radians(113.), 13.4, 39.98, 53.74, 58.14, 11.2, 20.01, 1.45
raw = np.fromfile(O + '/height.bin', '<u2').reshape(3072, 3072).copy(); old = raw.copy(); H = raw * K - 120
i0, j0 = int((X0 - 150 + 3072) / 2), int((Z0 - 150 + 3072) / 2); n = 150; s = (slice(j0, j0 + n), slice(i0, i0 + n)); jj, ii = np.mgrid[s]; x, z = ii * 2. - 3072 - X0, jj * 2. - 3072 - Z0
u = x * np.cos(YAW) - z * np.sin(YAW); v = x * np.sin(YAW) + z * np.cos(YAW); r = np.hypot(u, v); a = np.abs(np.arctan2(u, -v))   # 0: the axis, behind the steps; pi: the way in
S = lambda e0, e1, t: (lambda q: q * q * (3 - 2 * q))(np.clip((t - e0) / (e1 - e0), 0, 1)); lev = float(np.median(H[s][r < 10])) if r.min() < 10 else 0.
t = np.linspace(0, 90, 1801); pr = np.where(t < R1, 0, np.where(t < R2 - 2.5, (t - R1) / .86 * .40 + .40, np.where(t < R2, Y1, np.where(t < R3, Y1 + WALL + (t - R2) / .86 * .46 + .46, Y2)))); lo = np.array([pr[max(0, i - 44):i + 45].min() for i in range(len(t))])
under = np.interp(r, t, lo) - 1.0; under = np.where(r > 56.5, under + (Y2 - .22 - under) * S(56.5, 60., r), under)       # hidden below the stones, level with the terrace outside
inn = np.where(FAN - a > np.pi / 2, r, r * np.sin(np.clip(FAN - a, -np.pi / 2, np.pi / 2)))                           # how far behind the end walls
k = S(1.5, 13. + np.maximum(0, r - 58) * .55, inn); floor = np.where(r < 12.6, -.60, -.06 - .54 * (1 - S(12.6, 15.4, r))); top = lev + np.maximum(floor, floor * (1 - k) + under * k)
nat = H[s]; cliff = S(np.radians(66), np.radians(44), a) * (u < 60); e0 = 64. + 2. * cliff; e1 = e0 + 54. - 33. * cliff; hill = 1 - S(e0, e1, r); hill = hill + .10 * np.sin(r * .31 + a * 5) * hill * (1 - hill) * 4
flat = 1 - S(44., 74., np.where(np.abs(u) < 14, np.minimum(r, 44 + np.maximum(0, v - 52) * .7), r)); q = flat * (1 - k) + hill * k; T = nat * (1 - q) + top * q; H[s] = T
print('level', round(lev, 2), 'rim', round(lev + Y2, 2), 'floor of the game', lev - .60); raw[s] = np.round((H[s] + 120) / K).astype('<u2'); raw.tofile(O + '/height.bin')
w = np.fromfile(O + '/water.bin', '<u2').reshape(1536, 1536).copy(); y_, x_ = np.nonzero(w); m = np.hypot(x_ * 4. - 3072 - X0, y_ * 4. - 3072 - Z0) < 135; g = 0
for y, a_ in zip(y_[m], x_[m]):
    P = H[y * 2 - 2:y * 2 + 5, a_ * 2 - 2:a_ * 2 + 5]
    if P.min() > w[y, a_] * K - 120 + .5: w[y, a_] = 0; g += 1
w.astype('<u2').tofile(O + '/water.bin'); print(g, 'cells of water are under the hill now, of', m.sum())
c = np.fromfile(O + '/way.bin', 'u1').reshape(384, 384); yy, xx = np.mgrid[:384, :384]; X, Z = xx * 16. - 3072 + 8 - X0, yy * 16. - 3072 + 8 - Z0; U = X * np.cos(YAW) - Z * np.sin(YAW); V = X * np.sin(YAW) + Z * np.cos(YAW); Q = np.hypot(U, V); A = np.abs(np.arctan2(U, -V)); c[(Q < 118) & (Q > 12) & (A < FAN) & (c > 0)] = 58; c[(np.abs(U) < 17) & (V > -12) & (V < 86)] = 2; c.tofile(O + '/way.bin')
b = np.fromfile(O + '/bounds.bin', '<f4').copy(); o = 0
for l in range(12):
    m = 128 >> l; c = 24 << l
    if m < 1 or o + m * m * 2 > len(b): break
    for y in range(j0 // c, (j0 + n) // c + 1):
        for a in range(i0 // c, (i0 + n) // c + 1):
            if a < m and y < m: k = o + (y * m + a) * 2; P = H[y * c:(y + 1) * c + 1, a * c:(a + 1) * c + 1]; b[k] = min(b[k], P.min()); b[k + 1] = max(b[k + 1], P.max())
    o += m * m * 2
b.astype('<f4').tofile(O + '/bounds.bin'); hf = (raw[j0 - 8:j0 + n + 8, i0 - 8:i0 + n + 8] * K - 120).astype('f4'); im = cv2.imread(O + '/slope.png'); g = cv2.GaussianBlur(hf, (0, 0), .7); gx = (np.roll(g, -1, 1) - np.roll(g, 1, 1)) / 4; gz = (np.roll(g, -1, 0) - np.roll(g, 1, 0)) / 4; L = np.sqrt(gx * gx + gz * gz + 1); f = im.shape[0] / 3072; print('slope picture', im.shape, f)
N = np.zeros((*hf.shape, 3), 'u1'); N[..., 2] = np.round((-gx / L * .5 + .5) * 255); N[..., 1] = np.round((-gz / L * .5 + .5) * 255); N[..., 0] = np.round(1 / L * 255); old_ = im[j0:j0 + n, i0:i0 + n] if f == 1 else None
if f == 1: print('check of the old blue', np.abs(im[j0 - 200:j0 - 190, i0 - 200:i0 - 190, 0].astype(int)).mean()); im[j0:j0 + n, i0:i0 + n] = N[8:-8, 8:-8]; cv2.imwrite(O + '/slope.png', im)
def at(A, x, z): u, v = (x + 3072) / 2, (z + 3072) / 2; i = np.clip(u.astype(int), 0, 3070); j = np.clip(v.astype(int), 0, 3070); u = u - i; v = v - j; return (A[j, i] * (1 - u) + A[j, i + 1] * u) * (1 - v) + (A[j + 1, i] * (1 - u) + A[j + 1, i + 1] * u) * v
d = bytearray(open(O + '/scatter.bin', 'rb').read()); k = struct.unpack('<I', d[:4])[0]; R = np.frombuffer(bytes(d), '<f4', offset=4 + k).reshape(-1, 8).copy(); near = np.hypot(R[:, 0] - X0, R[:, 2] - Z0) < 150; dy = at(raw * K - 120., R[near, 0], R[near, 2]) - at(old * K - 120., R[near, 0], R[near, 2]); R[near, 1] += dy; d[4 + k:] = R.astype('<f4').tobytes(); open(O + '/scatter.bin', 'wb').write(d); print(int((np.abs(dy) > .02).sum()), 'plants moved with it')

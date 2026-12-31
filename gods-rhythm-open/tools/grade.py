"""Cuts a level bed for the roads where the land is folded or slants under them, once: grade.py <world folder>. Only there: roads that lie well stay as they are; nothing near water, nothing at the ends of a road. Bounds, slopes and plants follow"""
import sys, struct, numpy as np, cv2, json
from scipy.ndimage import gaussian_filter1d as smooth, maximum_filter1d as widen, binary_dilation as grow
O = sys.argv[1]; K = 0.009765774013885; raw = np.fromfile(O + '/height.bin', '<u2').reshape(3072, 3072).copy(); old = raw.copy(); H = raw * K - 120; W = json.load(open(O + '/world.json')); wet = grow(np.fromfile(O + '/water.bin', '<u2').reshape(1536, 1536).repeat(2, 0).repeat(2, 1) > 0, iterations=4) | (H < 1.2)
def at(A, x, z): u, v = (np.asarray(x) + 3072) / 2, (np.asarray(z) + 3072) / 2; i = np.clip(u.astype(int), 0, 3070); j = np.clip(v.astype(int), 0, 3070); u = u - i; v = v - j; return (A[j, i] * (1 - u) + A[j, i + 1] * u) * (1 - v) + (A[j + 1, i] * (1 - u) + A[j + 1, i + 1] * u) * v
def line(L): # a mark on every metre, along the same curve the paving follows
    P = np.array(L, 'f8')[:, :2]; g = lambda i: P[np.clip(i, 0, len(P) - 1)]; o = []
    for i in range(len(P) - 1): n = max(1, int(round(np.linalg.norm(P[i + 1] - P[i])))); t = (np.arange(n) / n)[:, None]; a, b, p, q = g(i), g(i + 1), g(i - 1), g(i + 2); o.append(.5 * (2 * a + (-p + b) * t + (2 * p - 5 * a + 4 * b - q) * t ** 2 + (-p + 3 * a - 3 * b + q) * t ** 3))
    return np.concatenate(o)
X = np.linspace(-2.6, 2.6, 9)
def lie(P):
    d = np.gradient(P, axis=0); d /= np.linalg.norm(d, axis=1)[:, None] + 1e-9; y = np.stack([at(H, P[:, 0] - d[:, 1] * x, P[:, 1] + d[:, 0] * x) for x in X], 1); f = y - (y[:, :1] + (y[:, -1:] - y[:, :1]) * np.linspace(0, 1, 9)); return np.abs(y[:, -1] - y[:, 0]) / 5.2, np.abs(f).max(1), y.mean(1)
S = np.zeros_like(H); T = np.zeros_like(H); M = np.zeros_like(H); R_ = [(a, b, line(L)) for a, b, L in W['roads']]; before = {}
for a, b, P in R_:
    tilt, fold, y = lie(P); before[a, b] = (tilt, fold); need = np.clip(np.maximum((tilt - .12) / .16, (fold - .10) / .14), 0, 1); e = np.minimum(np.arange(len(P)), np.arange(len(P))[::-1]); w = np.clip(smooth(widen(need, 21), 7) * 1.15, 0, 1) * np.clip((e - 14) / 12, 0, 1); g = smooth(y, 6, mode='nearest')
    for i in np.nonzero(w > .02)[0]:
        u, v = (P[i] + 3072) / 2; k = 6; s = slice(int(v) - k, int(v) + k + 2), slice(int(u) - k, int(u) + k + 2); yy, xx = np.mgrid[s]; D = np.hypot(xx - u, yy - v) * 2; q = 1 - np.clip((D - 5.0) / 6.5, 0, 1); q = q * q * (3 - 2 * q); p = np.exp(-(D / 1.9) ** 2) + 1e-6 * q; S[s] += p * (q > 0); T[s] += p * g[i] * (q > 0); M[s] = np.maximum(M[s], q * w[i])
a = (M > .01) & ~wet; H[a] += np.clip(T[a] / S[a] - H[a], -9., 9.) * M[a]; raw[a] = np.round((H[a] + 120) / K).astype('<u2'); H = raw * K - 120; raw.tofile(O + '/height.bin'); print(int(a.sum()), 'cells, most', np.abs(H - (old * K - 120)).max().round(2), 'm')
for k, b, P in R_: t, f, _ = lie(P); t0, f0 = before[k, b]; print(f'{k:9}{b:9} slanting {100 * (t0 > .35).mean():3.0f}% -> {100 * (t > .35).mean():3.0f}%   folded {100 * (f0 > .35).mean():3.0f}% -> {100 * (f > .35).mean():3.0f}%   worst {t.max():.2f} {f.max():.2f}') if max(t0.max(), f0.max()) > .35 else 0
b = np.fromfile(O + '/bounds.bin', '<f4').copy(); o = 0; J, I = np.nonzero(raw != old)
for l in range(12):
    m = 128 >> l; c = 24 << l
    if m < 1 or o + m * m * 2 > len(b): break
    for y, x in set(zip((np.concatenate([J, J - 1]) // c).tolist(), (np.concatenate([I, I - 1]) // c).tolist())):
        if 0 <= x < m and 0 <= y < m: k = o + (y * m + x) * 2; P = H[y * c:(y + 1) * c + 1, x * c:(x + 1) * c + 1]; b[k] = min(b[k], P.min()); b[k + 1] = max(b[k + 1], P.max())
    o += m * m * 2
b.astype('<f4').tofile(O + '/bounds.bin'); im = cv2.imread(O + '/slope.png'); g = cv2.GaussianBlur(H.astype('f4'), (0, 0), .7); gx = (np.roll(g, -1, 1) - np.roll(g, 1, 1)) / 4; gz = (np.roll(g, -1, 0) - np.roll(g, 1, 0)) / 4; L = np.sqrt(gx * gx + gz * gz + 1); N = np.stack([1 / L * 255, (-gz / L * .5 + .5) * 255, (-gx / L * .5 + .5) * 255], 2).round().astype('u1'); c = grow(raw != old, iterations=3); far = ~grow(raw != old, iterations=6); print('slope picture elsewhere the same within', np.abs(im[far][::97].astype(int) - N[far][::97]).mean().round(3)); im[c] = N[c]; cv2.imwrite(O + '/slope.png', im)
d = bytearray(open(O + '/scatter.bin', 'rb').read()); k = struct.unpack('<I', d[:4])[0]; R = np.frombuffer(bytes(d), '<f4', offset=4 + k).reshape(-1, 8).copy(); dy = at(H, R[:, 0], R[:, 2]) - at(old * K - 120., R[:, 0], R[:, 2]); R[:, 1] += dy; d[4 + k:] = R.astype('<f4').tobytes(); open(O + '/scatter.bin', 'wb').write(d); print(int((np.abs(dy) > .02).sum()), 'plants moved with it')

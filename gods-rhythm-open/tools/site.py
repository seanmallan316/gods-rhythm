"""Levels the ground for the sanctuary, once: site.py <world folder>. A flat cross with soft edges in the deepest part of the Whispering Woods; trees near it come down or up with the land"""
import sys, struct, numpy as np, cv2, json
O = sys.argv[1]; X0, Z0, YAW = -1034., 694., .947; K = 0.009765774013885
raw = np.fromfile(O + '/height.bin', '<u2').reshape(3072, 3072).copy(); old = raw.copy(); H = raw * K - 120
i0, j0 = int((X0 - 90 + 3072) / 2), int((Z0 - 90 + 3072) / 2); n = 90; s = (slice(j0, j0 + n), slice(i0, i0 + n)); jj, ii = np.mgrid[s]; x, z = ii * 2. - 3072 - X0, jj * 2. - 3072 - Z0
u = x * np.cos(YAW) - z * np.sin(YAW); v = x * np.sin(YAW) + z * np.cos(YAW)   # along the arms, along the nave
box = lambda a, b, c, d: np.hypot(np.maximum(np.maximum(a - u, u - b), 0), np.maximum(np.maximum(c - v, v - d), 0)); D = np.minimum(box(-13, 13, -36, 40), box(-31, 31, -13, 13)); q = np.clip(1 - (D - 3) / 30, 0, 1); q = q * q * (3 - 2 * q)
lev = float(np.median(H[s][D < 1])); print('level', round(lev, 2), 'was', H[s][D < 1].min().round(1), H[s][D < 1].max().round(1)); H[s] = H[s] * (1 - q) + lev * q; raw[s] = np.round((H[s] + 120) / K).astype('<u2'); raw.tofile(O + '/height.bin')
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
d = bytearray(open(O + '/scatter.bin', 'rb').read()); k = struct.unpack('<I', d[:4])[0]; R = np.frombuffer(bytes(d), '<f4', offset=4 + k).reshape(-1, 8).copy(); near = np.hypot(R[:, 0] - X0, R[:, 2] - Z0) < 100; dy = at(raw * K - 120., R[near, 0], R[near, 2]) - at(old * K - 120., R[near, 0], R[near, 2]); R[near, 1] += dy; d[4 + k:] = R.astype('<f4').tobytes(); open(O + '/scatter.bin', 'wb').write(d); print(int((np.abs(dy) > .02).sum()), 'plants moved with it')

#!/usr/bin/env python3
"""What the years do to stone: weather.py <tex folder> -> weather.webp, one tile of 3 m, seamless.
R how high the surface still stands (cracks, flakes that have come away, pits, hollows washed out), G where it is cracked, B where the skin is gone and the raw stone shows"""
import sys, numpy as np, cv2
N, SS = 1024, 2; W = N * SS; r = np.random.default_rng(77); M = 3.0
def noise(f, seed, oct=5):
    g_ = np.random.default_rng(seed); o = np.zeros((N, N), 'f4'); a = 1.; s = 0.
    for _ in range(oct): g = np.pad(g_.standard_normal((f, f)).astype('f4'), 2, 'wrap'); z = cv2.resize(g, None, fx=N / f, fy=N / f, interpolation=cv2.INTER_CUBIC); m = (z.shape[0] - N) // 2; o += a * z[m:m + N, m:m + N]; s += a * a; a *= .5; f = min(f * 2, 512)
    return o / np.sqrt(s)
def down(a): return cv2.resize(a, (N, N), interpolation=cv2.INTER_AREA)
deep = np.zeros((W, W), 'f4')
def line(p, q, w, d): # drawn on every side the tile repeats to
    for ox in (-W, 0, W):
        for oy in (-W, 0, W):
            a, b = (int((p[0] + ox) * 16), int((p[1] + oy) * 16)), (int((q[0] + ox) * 16), int((q[1] + oy) * 16))
            if max(a[0], b[0]) < -999 or min(a[0], b[0]) > (W + 60) * 16 or max(a[1], b[1]) < -999 or min(a[1], b[1]) > (W + 60) * 16: continue
            cv2.line(tmp, a, b, float(d), max(1, int(round(w))), cv2.LINE_AA, 4)
def crack(p, ang, L, w, lev=0): # goes its way in short straight breaks, thins out, and splits
    p = np.array(p, 'f8'); n = max(4, int(L / 26)); drift = r.normal(0, .05)
    for i in range(n):
        u = i / n; ang += drift + r.normal(0, .34 if r.random() < .8 else .95); st = 26 * r.uniform(.5, 1.5); q = p + [np.cos(ang) * st, np.sin(ang) * st]; line(p, q, w * (1 - u) ** .6 + .6, 1.); p = q
        if lev < 3 and r.random() < (.16 if lev == 0 else .12): crack(p, ang + r.choice([-1, 1]) * r.uniform(.5, 1.25), L * (1 - u) * r.uniform(.25, .65), w * .62, lev + 1)
layers = []; PT = []
def free(): # as far as can be from where the others began
    c = r.uniform(0, W, (24, 2)); d = [min([np.hypot(*((np.abs(z - q) + W / 2) % W - W / 2)) for q in PT[-60:]] + [1e9]) for z in c]; PT.append(c[int(np.argmax(d))]); return PT[-1]
for cnt, L, w in ((8, 1000, 6.), (17, 460, 3.2), (60, 190, 1.9)):
    tmp = np.zeros((W, W), 'f4'); [crack(free(), r.uniform(0, 6.283), L * r.uniform(.5, 1.3), w * r.uniform(.6, 1.2)) for _ in range(cnt)]; layers.append(tmp.copy())
C = [down(z) for z in layers]; soft = lambda z, s: cv2.GaussianBlur(np.pad(z, 32, 'wrap'), (0, 0), s)[32:-32, 32:-32]
ck = np.clip(C[0] * 1.25 + C[1] + C[2] * .6, 0, 1); groove = np.clip(soft(C[0], 1.15) * 1.15 + soft(C[1], .8) * 1.0 + soft(C[2], .6) * .7 + soft(C[0], 5.) * .55, 0, 1)
# flakes: the skin has come away in flat pieces with sharp edges, mostly where a crack runs
from scipy.spatial import cKDTree
def cells(n, seed, warp):
    g = np.random.default_rng(seed); P = g.uniform(0, N, (n, 2)); Q = np.concatenate([P + [a, b] for a in (-N, 0, N) for b in (-N, 0, N)]); yy, xx = np.mgrid[:N, :N]; X = np.stack([xx + noise(9, seed + 1) * warp, yy + noise(9, seed + 2) * warp], -1).reshape(-1, 2); d, i = cKDTree(Q).query(X, k=2); return (i[:, 0] % n).reshape(N, N), (d[:, 1] - d[:, 0]).reshape(N, N).astype('f4'), n
near = soft(np.clip(C[0] + C[1], 0, 1), 14); near /= near.max(); flake = np.zeros((N, N), 'f4')
for n, sd, wp, bias, dep in ((90, 5, 26, .80, 1.), (320, 9, 15, .88, .62), (900, 13, 8, .93, .40)):
    i, e, n = cells(n, sd, wp); m = np.bincount(i.ravel(), near.ravel(), n) / np.maximum(np.bincount(i.ravel(), minlength=n), 1); g = np.random.default_rng(sd); on = g.random(n) + 1.15 * m / m.max() > bias + .28; lvl = g.uniform(.55, 1., n) * dep; tilt = g.normal(0, .35, (n, 2)); yy, xx = np.mgrid[:N, :N]; sl = np.sin(xx / N * 6.283 * 3 + i) * .12 * (tilt[i][..., 0]); flake = np.maximum(flake, on[i] * lvl[i] * np.clip(e / 5., 0, 1) * (1 + sl))
raw = np.clip(flake * 1.6, 0, 1); hollow = np.clip(noise(4, 31, 6) * .5 - .15, 0, 1); pit = np.zeros((N, N), 'f4'); g = np.random.default_rng(3); dens = noise(6, 41, 3)
for _ in range(5200):
    x, y = g.integers(0, N, 2)
    if dens[y, x] < g.normal(.35, .4): continue
    R = g.uniform(1.2, 5.5) if g.random() < .93 else g.uniform(6, 12); k = int(R + 2); yy, xx = np.mgrid[-k:k + 1, -k:k + 1]; z = np.clip(1 - (np.hypot(xx * g.uniform(.8, 1.25), yy) / R) ** 2, 0, 1); iy, ix = np.meshgrid((np.arange(-k, k + 1) + y) % N, (np.arange(-k, k + 1) + x) % N, indexing='ij'); pit[iy, ix] = np.maximum(pit[iy, ix], z)
grain = noise(64, 51, 4) * .035 + noise(12, 52, 4) * .045; h = .86 + grain * (1 + raw * 1.2) - flake * .30 - groove * .58 - pit * .20 - hollow * .22; h = np.clip(h, 0, 1)
im = np.dstack([raw, np.clip(ck * 1.1 + groove * .25, 0, 1), h]); cv2.imwrite(sys.argv[1] + '/weather.webp', (im * 255 + .5).astype('u1'), [cv2.IMWRITE_WEBP_QUALITY, 95]); print('cracked %.1f%% flaked %.1f%% height %.2f..%.2f' % (100 * (ck > .3).mean(), 100 * (raw > .3).mean(), h.min(), h.max()), 'mean h %.2f' % h.mean())
if len(sys.argv) > 2:
    gx = np.roll(h, -1, 1) - np.roll(h, 1, 1); gy = np.roll(h, -1, 0) - np.roll(h, 1, 0); lit = np.clip(.62 + (gx * .7 + gy * .7) * 3.2, 0, 1) * (.45 + .6 * h); cv2.imwrite(sys.argv[2], np.hstack([(lit * 255).astype('u1'), (h * 255).astype('u1')]))

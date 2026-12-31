#!/usr/bin/env python3
"""Old stone roads: paving.py <tex folder> -> road_n.webp (slope across, slope along, height), road_c.webp (shade, which stone, how deep in the stone).
Four pavings, each 4.8 m across (the whole road) and 9.6 m along, seamless along: 0 rounded cobbles in staggered rows, 1 broad flagstones, 2 river stones, 3 rough slabs"""
import sys, numpy as np, cv2
from scipy.spatial import cKDTree
W, H, MX, MY = 1024, 2048, 4.8, 9.6; PX = MX / W; yy, xx = np.mgrid[:H, :W].astype('f4'); X, Y = (xx + .5) * PX, (yy + .5) * PX
def noise(f, seed, oct=4): # seamless both ways; f: waves over the width
    r = np.random.default_rng(seed); o = np.zeros((H, W), 'f4'); a = 1.; s = 0.
    for k in range(oct): g = r.standard_normal((int(f * 2), int(f))).astype('f4'); g = np.pad(g, 2, 'wrap'); z = cv2.resize(g, None, fx=W / int(f), fy=H / int(f * 2), interpolation=cv2.INTER_CUBIC); m = (z.shape[0] - H) // 2, (z.shape[1] - W) // 2; o += a * z[m[0]:m[0] + H, m[1]:m[1] + W]; s += a * a; a *= .5; f *= 2
    return o / np.sqrt(s)
def rows(seed, rh, wid, rnd, gap, warp): # stones laid in courses across the road, every course begun somewhere else
    r = np.random.default_rng(seed); n = int(round(MY / rh)); e = np.cumsum(r.uniform(.78, 1.22, n)); e = np.concatenate([[0], e / e[-1] * MY]); x = X + noise(6, seed + 1, 3) * warp; y = Y + noise(5, seed + 2, 3) * warp + (X - MX / 2) ** 2 * .035; y = y % MY; k = np.clip(np.searchsorted(e, y.ravel(), 'right').reshape(y.shape) - 1, 0, n - 1)
    cx, cy, hx, hy, idn = [np.zeros((H, W), 'f4') for _ in range(5)]; c = 0
    for i in range(n):
        m = k == i; b = [-r.uniform(.05, wid)]
        while b[-1] < MX + .1: b.append(b[-1] + wid * r.uniform(.70, 1.38))
        b = np.array(b); q = np.clip(np.searchsorted(b, x[m], 'right') - 1, 0, len(b) - 2); lo, hi = b[q], b[q + 1]; cx[m] = (lo + hi) / 2; hx[m] = (hi - lo) / 2; cy[m] = (e[i] + e[i + 1]) / 2; hy[m] = (e[i + 1] - e[i]) / 2; idn[m] = q + c; c += len(b)
    u, v = x - cx, y - cy; rr = np.minimum(np.minimum(hx, hy) * .92, rnd); ax, ay = np.abs(u) - (hx - gap / 2 - rr), np.abs(v) - (hy - gap / 2 - rr); d = rr - (np.hypot(np.maximum(ax, 0), np.maximum(ay, 0)) + np.minimum(np.maximum(ax, ay), 0)); return d, idn.astype(int), c, u, v
def cells(seed, size, gap, relax, warp, both=False): # stones as they come, each fitted to its neighbours; both: seamless sideways too
    r = np.random.default_rng(seed); n = int(MX * MY / size ** 2); g = 0. if both else size; P = r.uniform(0, 1, (n, 2)) * [MX + 2 * g, MY] - [g, 0]; wrap = lambda P: np.concatenate([P + [x, y] for x in ((0, MX, -MX) if both else (0,)) for y in (0, MY, -MY)]); S = r.uniform(0, 1, (n * 40, 2)) * [MX + 2 * g, MY] - [g, 0]
    for _ in range(relax): i = cKDTree(wrap(P)).query(S)[1] % n; T = wrap(P)[cKDTree(wrap(P)).query(S)[1]]; dv = S - T; P = P + np.stack([np.bincount(i, dv[:, a], n) / np.maximum(np.bincount(i, minlength=n), 1) for a in (0, 1)], 1); P[:, 1] %= MY
    x, y = X + noise(7, seed + 1, 3) * warp, Y + noise(6, seed + 2, 3) * warp; Q = np.stack([x.ravel(), y.ravel()], 1); A = wrap(P); dd, ii = cKDTree(A).query(Q, k=5); a = A[ii[:, 0]]; d = np.full(len(Q), 9.)
    es = []
    for k in range(1, 5): b = A[ii[:, k]]; m = (a + b) / 2; v = b - a; es.append(((m - Q) * v).sum(1) / np.linalg.norm(v, axis=1))
    es = np.array(es); s = size * .10; d = -s * np.log(np.exp(-es / s).sum(0)); u = (Q - a); return (d - gap / 2).reshape(H, W).astype('f4'), (ii[:, 0] % n).reshape(H, W), n, u[:, 0].reshape(H, W), u[:, 1].reshape(H, W)
def stone(k, seed, shape, edge, flat, tilt, rough, sink):
    d, i, n, u, v = shape; r = np.random.default_rng(seed + 50); t = np.clip(d / edge, 0, 1); dome = np.sqrt(np.clip(1 - (1 - t) ** 2.2, 0, 1)); off = r.normal(0, sink, n)[i]; tx, ty = r.normal(0, tilt, n)[i], r.normal(0, tilt, n)[i]; worn = np.clip(d / (edge * 3), 0, 1)
    f1, f2, f3 = noise(14, seed + 3, 5), noise(60, seed + 4, 4), noise(230, seed + 5, 2); chip = np.clip(noise(26, seed + 6, 3) - 1.15, 0, 1) * (1 - worn); pit = np.clip(f3 - 1.5, 0, 1) * .5 + np.clip(f2 - 1.7, 0, 1) * .6
    crackd = np.abs(noise(5, seed + 7, 4)); has = (r.random(n) < .24)[i]; crack = np.clip(1 - crackd / .045, 0, 1) * has * (d > 0) * np.clip(d / .03, 0, 1)
    h = dome * (flat + (1 - flat) * worn) * .78 + .10 + off + (tx * u + ty * v) + (f1 * .020 + f2 * .014 + f3 * .006) * rough - chip * .30 - pit * .10 - crack * .20; ins = d > 0; soil = .10 + noise(18, seed + 8, 4) * .030 + noise(90, seed + 9, 3) * .02; h = np.where(ins, np.maximum(h, soil - .02), soil); h = np.clip(h, 0, 1)
    tone = r.uniform(.58, 1.0, n)[i] * (1 + .10 * f1 + .07 * f2 + .06 * f3); lich = np.clip(noise(20, seed + 10, 4) - .95, 0, .6) * 1.1; sh = tone * (.72 + .28 * dome) * (1 - .35 * crack) * (1 - .35 * np.clip(pit, 0, 1)) + lich * .22 + .10 * worn * np.clip(h - .75, 0, .3) * 3; sh = np.where(ins, sh, .50 + .10 * noise(40, seed + 11, 4)); idc = np.where(ins, .10 + .90 * r.random(n)[i], 0.)
    amp = .055; hb = cv2.GaussianBlur(np.pad(h, 8, 'wrap'), (0, 0), .8)[8:-8, 8:-8].astype('f4'); gx, gy = (np.roll(hb, -1, 1) - np.roll(hb, 1, 1)) / (2 * PX) * amp, (np.roll(hb, -1, 0) - np.roll(hb, 1, 0)) / (2 * PX) * amp
    enc = lambda g: np.clip(.5 + g * .33, 0, 1); q = lambda z: np.clip(z * 255 + .5, 0, 255).astype('u1'); print(k, n, 'stones; stone covers %.0f%%' % (ins.mean() * 100), 'height %.2f..%.2f' % (h.min(), h.max()))
    return np.dstack([q(h), q(enc(gy)), q(enc(gx))]), np.dstack([q(np.clip(d / (edge * 3), 0, 1)), q(idc), q(np.clip(sh, 0, 1))])
L = [stone('cobbles', 1, rows(1, .32, .46, .115, .036, .018), .075, .80, .20, 1., .055), stone('flagstones', 2, cells(2, .92, .045, 3, .035), .060, .92, .05, 1., .035), stone('river stones', 3, cells(3, .30, .030, 2, .02), .105, .50, .10, .6, .05), stone('slabs', 4, rows(4, .56, 1.25, .07, .045, .030), .050, .92, .07, 1.5, .045)]
D = sys.argv[1]
for j, n in enumerate(('road_n', 'road_c')): A = np.hstack([q[j] for q in L]); cv2.imwrite(D + '/' + n + '.webp', A, [cv2.IMWRITE_WEBP_QUALITY, 93])
if len(sys.argv) > 2: cv2.imwrite(sys.argv[2], cv2.resize(np.vstack([np.hstack([q[1][:1024] for q in L]), np.hstack([q[0][:1024] for q in L])]), (1900, 950), interpolation=cv2.INTER_AREA))

# the squares of the villages are paved with the same cobbles: layer 15 of the ground
if len(sys.argv) > 3:
    W = H = 512; MX = MY = 3.3333; PX = MX / W; yy, xx = np.mgrid[:H, :W].astype('f4'); X, Y = (xx + .5) * PX, (yy + .5) * PX
    def noise(f, seed, oct=4):
        r = np.random.default_rng(seed); o = np.zeros((H, W), 'f4'); a = 1.; s = 0.; f = max(2, int(f * .7))
        for k in range(oct): g = np.pad(r.standard_normal((f, f)).astype('f4'), 2, 'wrap'); z = cv2.resize(g, None, fx=W / f, fy=H / f, interpolation=cv2.INTER_CUBIC); m = (z.shape[0] - H) // 2; o += a * z[m:m + H, m:m + W]; s += a * a; a *= .5; f = min(f * 2, 256)
        return o / np.sqrt(s)
    d, i, n, u, v = cells(9, .37, .034, 3, .02, True); i = i.astype(int); N_, C_ = stone('squares', 5, (d, i, n, u, v), .075, .80, .16, .9, .045); L_ = 15; row, col = L_ // 5, L_ % 5
    sh = C_[..., 2] / 255.; k = C_[..., 1] / 255.; ins = (k > .05)[..., None]; hue = np.stack([.86 + .32 * ((k * 13.7) % 1), .97 + 0 * k, 1.14 - .32 * ((k * 13.7) % 1)], -1); c = np.array([.52, .60, .68]) * hue[..., ::1][..., [2, 1, 0]][..., ::-1] * (sh * (.66 + .5 * ((k * 7.31) % 1)))[..., None]; soil = np.array([.17, .27, .33]) * (.7 + .6 * sh)[..., None]; c = np.where(ins, c, soil)
    T = sys.argv[1]; A = cv2.imread(T + '/surf_c.webp'); A[row * 512:row * 512 + 512, col * 512:col * 512 + 512] = np.clip(c * 255, 0, 255).astype('u1'); cv2.imwrite(T + '/surf_c.webp', A, [cv2.IMWRITE_WEBP_QUALITY, 95])
    B = cv2.imread(T + '/surf_n.webp'); print('was', B[row * 512:row * 512 + 512, col * 512:col * 512 + 512].reshape(-1, 3).mean(0), B[row * 512:row * 512 + 512, col * 512:col * 512 + 512].reshape(-1, 3).std(0)); q = N_.copy().astype('f4'); q[..., 1] = 255 - q[..., 1]; q[..., 1:] = 127.5 + (q[..., 1:] - 127.5) * .8; B[row * 512:row * 512 + 512, col * 512:col * 512 + 512] = np.clip(q, 0, 255).astype('u1'); cv2.imwrite(T + '/surf_n.webp', B, [cv2.IMWRITE_WEBP_QUALITY, 95])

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
SHAPES = [rows(1, .32, .46, .115, .036, .018), cells(2, .92, .045, 3, .035), cells(3, .30, .030, 2, .02), rows(4, .56, 1.25, .07, .045, .030)]
L = [stone('cobbles', 1, SHAPES[0], .075, .80, .20, 1., .055), stone('flagstones', 2, SHAPES[1], .060, .92, .05, 1., .035), stone('river stones', 3, SHAPES[2], .105, .50, .10, .6, .05), stone('slabs', 4, SHAPES[3], .050, .92, .07, 1.5, .045)]
D = sys.argv[1]
for j, n in enumerate(('road_n', 'road_c')): A = np.hstack([q[j] for q in L]); cv2.imwrite(D + '/' + n + '.webp', A, [cv2.IMWRITE_WEBP_QUALITY, 93])
if len(sys.argv) > 2: cv2.imwrite(sys.argv[2], cv2.resize(np.vstack([np.hstack([q[1][:1024] for q in L]), np.hstack([q[0][:1024] for q in L])]), (1900, 950), interpolation=cv2.INTER_AREA))

# ---------------------------------------------------------------- the stones as bodies: close to the eye they are not painted but stand there. stones.bin: for each paving and fineness four pieces of 2.4 m road
import struct
def bodies(k, shape, N_, C_, m, tall, crisp, fine):
    d, idn, n, u, v = shape; W, H, MX, MY = 1024, 2048, 4.8, 9.6; st = 2; d, idn, hh, ic = d[::st, ::st], np.asarray(idn)[::st, ::st].astype(int), N_[::st, ::st, 0] / 255., C_[::st, ::st, 1] / 255.; ph, pw = d.shape; px = MX / pw; r = np.random.default_rng(90 + k); order = np.argsort(np.where(d > 0, idn, -1).ravel(), kind='stable'); im = np.where(d > 0, idn, -1); ids = im.ravel()[order]; cut = np.searchsorted(ids, np.arange(n + 1)); parts = [[[], [], [], [], [], [], 0] for _ in range(4)]
    for i in range(n):
        q = order[cut[i]:cut[i + 1]]
        if len(q) < 60: continue
        y, x = q // pw, q % pw; y = np.where(y - y[0] > ph / 2, y - ph, np.where(y - y[0] < -ph / 2, y + ph, y)); cx, cy = x.mean(), y.mean(); inside = lambda X, Y: (X >= 0) & (X < pw) & (im[np.mod(np.round(Y).astype(int), ph), np.clip(np.round(X).astype(int), 0, pw - 1)] == i)
        if cx * px < .22 or cx * px > MX - .22: continue
        a = (np.arange(m) + r.uniform(-.22, .22, m)) / m * 2 * np.pi; rr = np.zeros(m); s = np.arange(1, 260) * .5
        ex, ey = np.cos(a), np.sin(a); hit = np.stack([inside(cx + ex * t, cy + ey * t) for t in s]); rr = np.where(hit.all(0), s[-1], s[np.argmin(hit, 0)]) + .6
        chip = (r.random(m) < .16) * r.uniform(.3, 1., m); top = tall * r.uniform(.80, 1.10); tx, ty = r.normal(0, .035, 2); rings = [(1.03, 0., 0.), (1.0, .55, .35), (.90 if not crisp else .95, .93, .75), (.52, 1.0, .15)] if fine else [(1.03, 0., 0.), (.96, .84, .6)]; P, CO = [], []; b = len(parts[0][0])
        for f, z, e in rings:
            g = f * (1 - chip * (.10 if z > .5 else .02)); X, Y = cx + ex * rr * g, cy + ey * rr * g; ph_ = hh[np.mod(np.round(Y).astype(int), ph), np.clip(np.round(X).astype(int), 0, pw - 1)]; zz = z * top * (1 - chip * (.28 if .2 < z < .99 else 0)) + (0 if z == 0 else r.normal(0, .0035, m)) + ((ph_ - .85) * .03 if z > .9 else 0); zz = zz - (.05 if z == 0 else 0) + (tx * ex + ty * ey) * rr * f * px * (z > 0); P.append(np.stack([X * px - MX / 2, zz, Y * px], 1)); CO.append(np.full(m, e))
        P.append([[cx * px - MX / 2, top * 1.02, cy * px]]); CO.append([0.]); P = np.concatenate(P); CO = np.concatenate(CO); F = []; R = len(rings)
        for j in range(R - 1):
            for t in range(m): A, B, C_i, D_ = j * m + t, j * m + (t + 1) % m, (j + 1) * m + t, (j + 1) * m + (t + 1) % m; F += [[A, C_i, B], [B, C_i, D_]]
        F += [[(R - 1) * m + t, R * m, (R - 1) * m + (t + 1) % m] for t in range(m)]; F = np.array(F); fn = np.cross(P[F[:, 1]] - P[F[:, 0]], P[F[:, 2]] - P[F[:, 0]]); nn = np.zeros_like(P); [np.add.at(nn, F[:, c], fn) for c in range(3)]; nn /= np.linalg.norm(nn, axis=1, keepdims=True) + 1e-9
        if nn[-1, 1] < 0: F = F[:, ::-1]; nn = -nn
        ident = np.median(ic[np.mod(y, ph), x]); pc = np.array([cx * px - MX / 2, cy * px % MY]); seg = int(pc[1] // 2.4) % 4; off = pc[1] - cy * px - seg * 2.4; P[:, 2] += off; z = parts[seg]; b = z[6]
        z[0].append(P); z[1].append(nn); z[2].append(P[:, [0, 2]]); z[3].append(np.tile([pc[0], pc[1] - seg * 2.4], (len(P), 1))); z[4].append(np.stack([np.full(len(P), ident), CO, np.clip(P[:, 1] / tall, 0, 1), np.full(len(P), r.random())], 1)); z[5].append(F + b); z[6] += len(P)
    return parts
out = b''; count = []
for k, (shape, tall, m, crisp) in enumerate(((SHAPES[0], .105, 10, 0), (SHAPES[1], .095, 14, 1), (SHAPES[2], .100, 7, 0), (SHAPES[3], .125, 12, 1))):
    for fine in (1, 0):
        tot = 0
        for z in bodies(k, shape, L[k][0], L[k][1], m if fine else max(5, int(m * .62)), tall, crisp, fine):
            P, N, U, V, C, F = [np.concatenate(q) for q in z[:6]]; tot += len(F); out += struct.pack('<II', len(P), len(F) * 3) + P.astype('<f4').tobytes() + N.astype('<f4').tobytes() + U.astype('<f4').tobytes() + V.astype('<f4').tobytes() + C.astype('<f4').tobytes() + F.astype('<i4').tobytes()
        count.append(tot)
open(D + '/stones.bin', 'wb').write(out); print('stones as bodies, triangles on 9.6 m, fine and coarse of each paving:', count, len(out) // 1024, 'KB')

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

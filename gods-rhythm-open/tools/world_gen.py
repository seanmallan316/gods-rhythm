"""Makes the whole open world as data: heights, ground paint, colour wash, water, roads, trees and rocks.
   python world_gen.py [out folder] [preview folder]     1 unit = 1 metre, x east, z south, sea at 0"""
import sys, json, struct, heapq, zlib, os, numpy as np, cv2
from numba import njit, prange
OUT = sys.argv[1]; PRE = sys.argv[2] if len(sys.argv) > 2 else None; os.makedirs(OUT, exist_ok=True)
N, CELL = 3072, 2.0; HALF = N * CELL / 2; HMIN, HRANGE = -120.0, 640.0
rng = np.random.default_rng(77)
ax = (np.arange(N) * CELL - HALF).astype('f4'); X, Z = np.meshgrid(ax, ax)
# ------------------------------------------------------------------ noise
@njit(cache=True)
def h2(x, y, s):
    n = np.int64(x) * 374761393 + np.int64(y) * 668265263 + np.int64(s) * 1274126177; n = (n ^ (n >> 13)) * 1274126177; return ((n ^ (n >> 16)) & 0xffffff) / 16777216.0
@njit(parallel=True, cache=True)
def perlin(X, Y, seed):
    o = np.empty(X.shape, np.float32)
    for r in prange(X.shape[0]):
        for c in range(X.shape[1]):
            x, y = X[r, c], Y[r, c]; i, j = int(np.floor(x)), int(np.floor(y)); u, v = x - i, y - j; s = 0.0; f, g = u*u*u*(u*(u*6-15)+10), v*v*v*(v*(v*6-15)+10); q = np.zeros(4)
            for k in range(4):
                a, b = k & 1, k >> 1; t = h2(i + a, j + b, seed) * 6.2831853; q[k] = np.cos(t) * (u - a) + np.sin(t) * (v - b)
            o[r, c] = ((q[0] + (q[1] - q[0]) * f) * (1 - g) + (q[2] + (q[3] - q[2]) * f) * g) * 1.42
    return o
def fbm(sc, oct=5, seed=1, gain=.5, X=X, Z=Z, ridged=False):
    o = np.zeros(X.shape, 'f4'); a = 1.; t = 0.; f = 1 / sc
    for k in range(oct):
        n = perlin(X * f + 13.7 * k, Z * f - 9.1 * k, seed + k * 17)
        if ridged: n = 1 - np.abs(n) * 1.6
        o += a * n; t += a; a *= gain; f *= 2.03
    return o / t
ss = lambda a, b, x: (lambda t: t * t * (3 - 2 * t))(np.clip((x - a) / (b - a), 0, 1))
mix = lambda a, b, t: a + (b - a) * t
wx, wz = fbm(520, 4, 5) * 210 + fbm(110, 3, 6) * 34, fbm(520, 4, 7) * 210 + fbm(110, 3, 8) * 34
WX, WZ = X + wx, Z + wz
def blob(x, z, rx, rz, rot=0.): c, s = np.cos(rot), np.sin(rot); u, v = WX - x, WZ - z; a, b = (u * c + v * s) / rx, (-u * s + v * c) / rz; return (1 - np.sqrt(a * a + b * b)) * min(rx, rz)
def smax(a, b, k=120.): h = np.clip(.5 + .5 * (a - b) / k, 0, 1); return mix(b, a, h) + k * h * (1 - h)
# ------------------------------------------------------------------ places
P = dict(home=(-150, 1330), dock=(-60, 1500), stone=(-190, 820), songtree=(-40, 1010), warden=(-1330, 420), darach=(-900, 180), lake=(330, 330), falls=(60, 150), circle=(-190, -160), amber=(980, 640), mill=(860, 420), palms=(1080, 1480), canyon=(1560, -330), arch=(1420, -90), pass_=(70, -720), frostvil=(-330, -1290), icelake=(-620, -1500), peak=(130, -1820), ruins=(-820, 1010), lookout=(300, 1120), cave=(-1180, 980),
  shrine=(2280, 1180), fortress=(-2330, -560), choir=(-2150, 1560), organ=(2330, -1880), palmislet=(1750, 2050), farspire=(-1250, 2300), gull=(-1500, -2150), seavil=(1330, 1080))
land = blob(-250, 850, 1050, 640, .1); land = smax(land, blob(-950, 400, 760, 640)); land = smax(land, blob(850, 700, 860, 640, -.3)); land = smax(land, blob(100, -150, 800, 700)); land = smax(land, blob(1430, -260, 640, 560)); land = smax(land, blob(-80, -1450, 1050, 720, .1)); land = smax(land, blob(1050, 1330, 420, 330))
land = np.maximum(land, 0) + np.minimum(land, 0)
bay = blob(-40, 1660, 330, 260); land = smax(land, -1e3 * 0 - 1000 + 0 * land) - np.maximum(bay, 0) * 1.35   # harbour bay
isles = [('shrine', 2280, 1180, 300, 250), ('fortress', -2330, -560, 300, 270), ('organ', 2330, -1880, 360, 340), ('palmislet', 1750, 2050, 190, 150), ('farspire', -1250, 2300, 130, 120), ('gull', -1500, -2150, 170, 150), ('choir', -2150, 1560, 110, 90)]
im = {}
for n, x, z, a, b in isles: q = blob(x, z, a, b); im[n] = q; land = smax(land, q, 40)
edge = ss(2720, 2960, np.maximum(np.abs(X), np.abs(Z))); land -= edge * 900
R = lambda n, r0, r1: 1 - ss(r0, r1, np.hypot(WX - P[n][0], WZ - P[n][1]))
# ------------------------------------------------------------------ height
inl = np.clip(land, 0, None); coast = ss(0, 90, land); base = np.where(land > 0, 1.1 + 5.5 * ss(12, 110, land) + inl * .022, 0)
h = base + coast * (fbm(340, 5, 21) * 17 + fbm(90, 4, 22) * 5.) * ss(20, 200, land)
high = (1 - ss(380, 760, np.hypot((WX - 60) / 1.15, WZ + 130))) * ss(60, 260, land)                      # the highland table with stepped cliffs
tb = high * 150 + fbm(210, 4, 31) * 16 * high; st = 34.; tf = tb / st; tb = (np.floor(tf) + ss(.52, .96, tf - np.floor(tf))) * st * .75 + tb * .25; h = h + tb
wood = (1 - ss(420, 800, np.hypot(WX + 1050, WZ - 420))) * coast; h += wood * (18 + 24 * np.clip(fbm(260, 4, 41, ridged=True) - .45, 0, 1) * 2)
mt = ss(-560, -1150, WZ + fbm(400, 3, 43) * 90) * ss(30, 420, land); rd = fbm(620, 7, 51, .52, ridged=True); pk = np.exp(-(np.hypot(X - 130, Z + 1820) / 330) ** 2); h += mt * (np.clip(rd - .30, 0, 1) ** 1.35 * 470 + 40) * (1 - .72 * np.exp(-(np.hypot(X + 450, Z + 1390) / 340) ** 2)); h = mix(h, np.maximum(h, 150 + 265 * pk + rd * 60), pk * .95)
cn = (1 - ss(330, 600, np.hypot((WX - 1520) / 1.1, WZ + 300))) * coast; m = fbm(230, 4, 61) * .5 + .5 + fbm(60, 3, 62) * .10; q = m * 5.2; mesa = (np.floor(q) + ss(.60, .92, q - np.floor(q))) * 24; h = mix(h, 10 + mesa * 1.05 + fbm(40, 3, 63) * 2, cn * .96)
va = (1 - ss(300, 640, np.hypot(WX - 920, WZ - 620))) * coast; h += va * (np.clip(fbm(300, 4, 71), -.4, .6) * 34 + 8)
# hummocks, hollows, and ledges of rock that break the turf
open_ = coast * (1 - np.clip(mt * 1.4, 0, 1)) * (1 - cn * .8); hum = fbm(46, 3, 64) * 3.4 + fbm(19, 2, 65) * 1.1; h += hum * open_ * ss(30, 120, land)
lg = fbm(210, 5, 66, .55, ridged=True); lq = ss(.70, .745, lg + fbm(14, 2, 67) * .02); h += (lq * 3.6 + ss(.80, .83, lg) * 3.0) * open_ * ss(60, 160, land)
# islands
q = ss(0, 180, im['shrine']); h += q * 34 + ss(120, 230, im['shrine']) * 22; q = ss(0, 60, im['fortress']); h += q * 26 + fbm(70, 4, 81) * 7 * q; q = im['organ']; cone = np.clip(1 - np.hypot(X - 2330, Z + 1880) / 330, 0, 1); h += np.where(q > 0, 1, 0) * (cone ** 1.5 * 190 + np.clip(fbm(120, 5, 82, ridged=True) - .4, 0, 1) * 60 * ss(0, 120, q)); h += ss(0, 90, im['farspire']) * 58 + ss(0, 90, im['gull']) * 40 + ss(0, 60, im['choir']) * 7
# the sea bed
bed = -3 + np.minimum(land, 0) * .16; bed = np.maximum(bed, -58) + fbm(150, 5, 91) * 7 * ss(0, -160, land); ch = np.exp(-(np.hypot(X + 2150, Z - 1720) / 150) ** 2); bed = mix(bed, -44 + fbm(60, 3, 92) * 2, ch)
beach = ss(-26, 10, land); h = np.where(land > 0, h, 0); h = mix(bed, h, beach); h = h.astype('f4')
# lakes: bowls with a level of their own
LAKES = [('lake', 330, 330, 175, 135, None, 13), ('icelake', -620, -1500, 150, 120, None, 9), ('wood', -1090, 640, 74, 62, None, 6), ('amber', 700, 800, 88, 60, None, 6), ('high', -260, -330, 66, 52, None, 5)]
lk = []; LM = np.zeros((N, N), 'f4') - 999
def ring(x, z, a, b): return np.hypot((X - x + wx * .18) / a, (Z - z + wz * .18) / b)
for n, x, z, a, b, lv, dp in LAKES:
    d = ring(x, z, a, b); rim = h[(d > 1.0) & (d < 1.18)]; lv = float(np.percentile(rim, 22 if n != 'lake' else 14)); lv = max(lv, 3); sh = ss(1.55, 1.02, d); up = np.maximum(h, lv + .9); h = np.where(d > 1, mix(h, mix(up, lv + 1.0, .55), sh), h); h = np.where(d <= 1.02, lv - dp * (1 - np.clip(d, 0, 1) ** 2.4) + .9 * ss(.86, 1.02, d), h); lk.append([n, x, z, a, b, round(lv, 2)]); LM[(d < 1.03) & (h < lv)] = lv
# ------------------------------------------------------------------ hydraulic wear
@njit(cache=True)
def erode(h, mask, n, seed):
    np.random.seed(seed); S = h.shape[0]
    for _ in range(n):
        x, y = np.random.random() * (S - 3) + 1, np.random.random() * (S - 3) + 1; dx = dy = 0.; v = 1.; w = 1.; sed = 0.
        if h[int(y), int(x)] < 1: continue
        for k in range(46):
            i, j = int(x), int(y); u, t = x - i, y - j; a, b, c, d = h[j, i], h[j, i+1], h[j+1, i], h[j+1, i+1]; gx, gy = (b - a) * (1 - t) + (d - c) * t, (c - a) * (1 - u) + (d - b) * u; H = a*(1-u)*(1-t) + b*u*(1-t) + c*(1-u)*t + d*u*t
            dx, dy = dx * .3 - gx * .7, dy * .3 - gy * .7; l = np.hypot(dx, dy)
            if l < 1e-5: break
            dx /= l; dy /= l; x2, y2 = x + dx, y + dy
            if x2 < 1 or y2 < 1 or x2 > S - 3 or y2 > S - 3: break
            i2, j2 = int(x2), int(y2); u2, t2 = x2 - i2, y2 - j2; H2 = h[j2,i2]*(1-u2)*(1-t2) + h[j2,i2+1]*u2*(1-t2) + h[j2+1,i2]*(1-u2)*t2 + h[j2+1,i2+1]*u2*t2; dh = H2 - H; cap = max(-dh, .01) * v * w * 5
            if sed > cap or dh > 0:
                q = min(dh, sed) if dh > 0 else (sed - cap) * .3; sed -= q; h[j,i] += q*(1-u)*(1-t); h[j,i+1] += q*u*(1-t); h[j+1,i] += q*(1-u)*t; h[j+1,i+1] += q*u*t
            else:
                q = min((cap - sed) * .3, -dh) * mask[j, i]; sed += q
                for jj in range(-1, 3):
                    for ii in range(-1, 3):
                        hh = max(0., 1.9 - np.hypot(ii - u, jj - t)); h[(j + jj) % S, (i + ii) % S] -= q * hh * .098
            v = np.sqrt(max(0., v * v - dh * .8)); w *= .975; x, y = x2, y2
            if H2 < .5: break
h = np.ascontiguousarray(h); em = (mt * .9 + high * .5 + .35 * coast + cn * .5).clip(0, 1).astype('f4'); em[LM > -900] = 0; keep = h.copy(); erode(h, em, 1500000, 3); h = np.where(LM > -900, keep, h)
# ------------------------------------------------------------------ level ground for the places people built
PADS = [('home', 84, 5.0), ('stone', 26, None), ('songtree', 30, None), ('warden', 46, None), ('darach', 40, None), ('circle', 44, None), ('amber', 74, None), ('mill', 26, None), ('frostvil', 70, None), ('ruins', 60, None), ('lookout', 20, None), ('shrine', 54, None), ('fortress', 128, 20), ('organ', 122, 112), ('seavil', 66, 4.4), ('peak', 24, None), ('pass_', 26, None), ('canyon', 36, None), ('palms', 40, 3.2)]
def at(x, z): return float(h[int((z + HALF) / CELL), int((x + HALF) / CELL)])
for n, r, y in PADS:
    x, z = P[n]; d = np.hypot(X - x, Z - z) * (1 + fbm(80, 2, 99) * .22); y = y if y is not None else float(np.median(h[d < r * .6])); k = 1 - ss(r * .72, r * 1.55, d); h = mix(h, y + (h - y) * (0. if n == 'organ' else .015 if n == 'fortress' else .06 if n == 'peak' else .20), k)
# the organ stands in an amphitheatre of broken peaks
od = np.hypot(X - 2330, Z + 1880); an = np.clip((-(Z + 1880) / np.maximum(od, 1) + .35) * 1.4, 0, 1); h = (h + 78 * np.exp(-((od - 152) / 34) ** 2) * an * (.55 + .75 * np.clip(fbm(58, 4, 83, ridged=True), 0, 1.2))).astype('f4')
# ------------------------------------------------------------------ roads that find their own way
D = 8; sm = cv2.GaussianBlur(h, (0, 0), 4)[::D, ::D]; M = sm.shape[0]; lkd = (LM[::D, ::D] > -900)
@njit(cache=True)
def astar(H, bad, road, s, t, cell):
    M = H.shape[0]; g = np.full(M * M, 1e18); pr = np.full(M * M, -1, np.int64); q = [(0., s)]; g[s] = 0; tx, ty = t % M, t // M
    while q:
        f, a = heapq.heappop(q)
        if a == t: break
        x, y = a % M, a // M
        for dy in (-2, -1, 0, 1, 2):
            for dx in (-2, -1, 0, 1, 2):
                if (dx == 0 and dy == 0) or (abs(dx) == 2 and abs(dy) != 1) or (abs(dy) == 2 and abs(dx) != 1): continue
                i, j = x + dx, y + dy
                if i < 0 or j < 0 or i >= M or j >= M: continue
                b = j * M + i; L = np.hypot(dx, dy) * cell; sl = abs(H[j, i] - H[y, x]) / L
                if H[j, i] < 1.6 or bad[j, i]: continue
                c = g[a] + L * (1 + (sl * 9) ** 2 + (30 * (sl - .34) if sl > .34 else 0)) * (.45 if road[j, i] else 1.)
                if c < g[b]: g[b] = c; pr[b] = a; heapq.heappush(q, (c + np.hypot(i - tx, j - ty) * cell * .45, b))
    o = [t]
    while pr[o[-1]] >= 0: o.append(pr[o[-1]])
    return o[::-1]
road = np.zeros((M, M), 'u1'); LINKS = [('home', 'stone'), ('home', 'lookout'), ('home', 'ruins'), ('stone', 'lake'), ('lake', 'mill'), ('mill', 'amber'), ('amber', 'seavil'), ('seavil', 'palms'), ('lookout', 'seavil'), ('ruins', 'cave'), ('cave', 'warden'), ('warden', 'darach'), ('darach', 'circle'), ('lake', 'circle'), ('circle', 'pass_'), ('pass_', 'frostvil'), ('frostvil', 'icelake'), ('frostvil', 'peak'), ('mill', 'arch'), ('arch', 'canyon'), ('stone', 'darach'), ('home', 'dock'), ('fdock', 'fgate'), ('odock', 'ogate')]
idx = lambda p: int((p[1] + HALF) / (CELL * D)) * M + int((p[0] + HALF) / (CELL * D))
ENDS = dict(P); ENDS['lake'] = (330, 520); ENDS['icelake'] = (-440, -1440); ENDS['dock'] = (-70, 1440); ENDS['fdock'] = (-2166, -344); ENDS['fgate'] = (-2330, -480); ENDS['odock'] = (2174, -1600); ENDS['ogate'] = (2330, -1822); ROADS = []
for a, b in LINKS:
    p = astar(sm, lkd, road, idx(ENDS[a]), idx(ENDS[b]), CELL * D)
    if len(p) < 3: print('no road', a, b); continue
    q = np.array([[k % M, k // M] for k in p], 'f4') * CELL * D - HALF; road[(np.array(p) // M), np.array(p) % M] = 1
    n = max(4, len(q)); t = np.linspace(0, len(q) - 1, len(q) * 6); q = np.stack([np.interp(t, np.arange(len(q)), q[:, i]) for i in (0, 1)], 1); k = 13; w = np.hanning(k + 2)[1:-1]; w /= w.sum(); e = np.pad(q, ((k // 2, k // 2), (0, 0)), 'edge'); q = np.stack([np.convolve(e[:, i], w, 'valid') for i in (0, 1)], 1); ROADS.append((a, b, q))
def bil(A, x, z): c = np.stack([(x + HALF) / CELL, (z + HALF) / CELL], -1).astype('f4').reshape(-1, 1, 2); return cv2.remap(A, c[..., 0], c[..., 1], 1).ravel()
# carve them: a smooth ribbon in the hillside
RD = np.full((N, N), 1e9, 'f4'); RH = np.zeros((N, N), 'f4')
@njit(cache=True)
def ribbon(RD, RH, q, y, half, cell, reach):
    S = RD.shape[0]
    for k in range(len(q) - 1):
        ax, az, bx, bz = q[k, 0], q[k, 1], q[k+1, 0], q[k+1, 1]; L = (bx-ax)**2 + (bz-az)**2 + 1e-9
        for j in range(max(0, int((min(az, bz) - reach + half) / cell)), min(S, int((max(az, bz) + reach + half) / cell) + 2)):
            for i in range(max(0, int((min(ax, bx) - reach + half) / cell)), min(S, int((max(ax, bx) + reach + half) / cell) + 2)):
                x, z = i * cell - half, j * cell - half; t = min(1., max(0., ((x-ax)*(bx-ax) + (z-az)*(bz-az)) / L)); d = np.hypot(x - ax - (bx-ax)*t, z - az - (bz-az)*t)
                if d < RD[j, i]: RD[j, i] = d; RH[j, i] = y[k] + (y[k+1] - y[k]) * t
RL = []
for a, b, q in ROADS:
    y = bil(cv2.GaussianBlur(h, (0, 0), 3), q[:, 0], q[:, 1]); w = np.hanning(43)[1:-1]; w /= w.sum(); y = np.convolve(np.pad(y, 20, 'edge'), w, 'valid'); d = np.full((N, N), 1e9, 'f4'); e = np.zeros((N, N), 'f4'); ribbon(d, e, q, y, HALF, CELL, 15.); k = 1 - ss(2.4, 13, d); h = np.where(d < 14, mix(h, e, k), h).astype('f4'); RD = np.minimum(RD, d); RL.append(np.column_stack([q, y])[::3])
# ------------------------------------------------------------------ rivers: from lake to sea, bed cut below, water a little lower than the banks
def river(pts, w0, w1, y0, y1, seed):
    pts = np.array(pts, 'f8'); t = np.linspace(0, len(pts) - 1, len(pts) * 40); a = np.stack([np.interp(t, np.arange(len(pts)), pts[:, i]) for i in (0, 1)], 1); s = np.arange(len(a)); a[:, 0] += np.sin(s * .13 + seed) * 11 * np.sin(np.pi * s / len(s)); a[:, 1] += np.cos(s * .11 + seed * 2) * 11 * np.sin(np.pi * s / len(s)); w = np.hanning(27)[1:-1]; w /= w.sum(); a = np.stack([np.convolve(np.pad(a[:, i], 12, 'edge'), w, 'valid') for i in (0, 1)], 1); return a, np.linspace(w0, w1, len(a))
RV = []; FALLS = []; RMIN = np.full((N, N), 1e9, 'f4')
def steps(nm, a, y, w, src):
    """Where a river runs down steeply it falls: level water up to a lip, a sheer drop, a pool. Everything at one point a metre."""
    q = np.r_[0, np.cumsum(np.hypot(*np.diff(a, axis=0).T))]; s = np.arange(0, q[-1], 1.); a = np.stack([np.interp(s, q, a[:, i]) for i in (0, 1)], 1); y = np.interp(s, q, y); w = np.interp(s, q, w); n = len(s)
    L_ = next(l for l in lk if l[0] == src); rr = bil(ring(*L_[1:5]).astype('f4'), a[:, 0], a[:, 1]); out = int(np.argmax(rr > 1.12)); y[:out] = np.maximum(y[:out], L_[5] - .06)   # level with its lake until it is truly outside of it
    g = (y[np.maximum(np.arange(n) - 4, 0)] - y[np.minimum(np.arange(n) + 4, n - 1)]) / 8; on = g > .22; i = 0; Z = []
    while i < n:
        if on[i]:
            j = i
            while j < n - 1 and on[j + 1:j + 9].any(): j += 1
            Z.append((i, min(j + 1, n - 1))); i = j + 1
        else: i += 1
    lips = []; pool = np.full(n, 1e9)
    for i, j in Z:
        D = y[i] - y[j]
        if D < 1.5 or D > 45: continue
        k = max(1, int(round(D / 7.))); y0 = y[i]; e = [i + 1 + int(m * (j - i) / k) for m in range(k)]
        for m, l in enumerate(e):
            top = y0 - m * D / k; bot = y0 - (m + 1) * D / k; nx = e[m + 1] if m + 1 < k else j + 1
            if m == 0: y[i:l + 1] = top
            y[l + 1:nx + 1] = bot; lips.append(l); d = a[min(l + 3, n - 1)] - a[max(l - 3, 0)]; d /= np.hypot(*d); FALLS.append([nm, *np.round([*a[l], *d, w[l], top, bot], 3).tolist()]); pool[l + 1:] = np.minimum(pool[l + 1:], np.arange(n - l - 1))
    y = np.minimum.accumulate(y); end = np.argmax(y <= .05) if (y <= .05).any() else n; keep = (np.arange(n) < end + 26) * 1.
    return a, y, w, lips, np.clip(1 - pool / 10., 0, 1), keep
lkv = {l[0]: l[5] for l in lk}
for nm, pts, w0, w1, src in [('singing', [(200, 420), (90, 560), (40, 720), (90, 880), (110, 1060), (60, 1230), (40, 1400), (20, 1540)], 7, 15, 'lake'), ('amber', [(760, 830), (820, 960), (900, 1090), (1040, 1180), (1230, 1240), (1440, 1290), (1520, 1340), (1600, 1390)], 5, 9, 'amber'), ('wood', [(-1130, 690), (-1200, 800), (-1330, 860), (-1500, 900), (-1680, 960), (-1800, 1000)], 5, 9, 'wood'), ('high', [(-200, -300), (-90, -180), (20, -40), (60, 90), (130, 190), (220, 260)], 5, 8, 'high'), ('melt', [(-560, -1390), (-690, -1240), (-840, -1150), (-1010, -1080), (-1180, -1040), (-1350, -1000)], 5, 10, 'icelake')]:
    a, w = river(pts, w0, w1, 0, 0, len(RV)); y = bil(cv2.GaussianBlur(h, (0, 0), 3), a[:, 0], a[:, 1]) - 1.1; y[0] = lkv[src] - .1; y[:8] = np.minimum(y[:8], lkv[src] - .05); end = lkv['lake'] if nm == 'high' else 0.; y = np.minimum.accumulate(y); y = np.maximum(y, end); a, y, w, lips, pool, keepr = steps(nm, a, y, w, src); w2 = w * (1 + .22 * pool)
    d = np.full((N, N), 1e9, 'f4'); e = np.zeros((N, N), 'f4'); ww = np.zeros((N, N), 'f4'); ribbon(d, e, a, y, HALF, CELL, 34.); d2 = np.full((N, N), 1e9, 'f4'); ribbon(d2, ww, a, w2, HALF, CELL, 34.); pm = np.zeros((N, N), 'f4'); d2[:] = 1e9; ribbon(d2, pm, a, pool, HALF, CELL, 34.); km = np.zeros((N, N), 'f4'); d2[:] = 1e9; ribbon(d2, km, a, keepr, HALF, CELL, 34.); r = d / np.maximum(ww, .1); RMIN = np.minimum(RMIN, np.where(d < 34, r, 1e9)); bedy = e - (2.3 + 1.9 * pm) * (1 - np.clip(r, 0, 1) ** 2) - .15; bank = e + .55; H = np.where(r < 1.05, np.minimum(h, bedy + .7 * ss(.85, 1.05, r)), h); k = 1 - ss(1.05, 2.5, r); H = np.where((r >= 1.05) & (r < 2.5), mix(H, np.minimum(np.maximum(H, bank), bank + (r - 1.05) * ww * .8), k), H); kk = np.maximum(ss(.05, .7, e) * ss(-2, 8, land), km * (r < 1.05)); h = np.where(d < 34, mix(np.where(r < 1.05, np.minimum(h, bedy), h) if 1 else h, H, kk), h).astype('f4'); m = (r < 1.08) & (h < e) & (d < 34); LM = np.where(m & (e > .15), np.maximum(LM, e), LM); ix = sorted({*range(0, len(a), 5), len(a) - 1, *lips, *[l + 1 for l in lips]}); RV.append((nm, np.column_stack([a, y, w])[ix]))
# a lake stands inside a rim of its own, also where a river leaves it
for n_, cx, cz, la, lb, lv in lk:
    dl = (ring(cx, cz, la, lb) - 1) * min(la, lb); lev = lv + .7 - np.maximum(dl - 4, 0) * .5; h = np.where((dl > -6) & (dl < 26) & (RMIN > 1.12) & (h < lev) & (h > lv - 14) & ~((dl < 0) & (h < lv)), np.maximum(h, lev), h).astype('f4')
h = np.maximum(h, -110); lo = h.copy()
# ------------------------------------------------------------------ ground paint
gz, gx = np.gradient(cv2.GaussianBlur(h, (0, 0), .8), CELL); slope = np.hypot(gx, gz); n1, n2, n3 = fbm(130, 4, 101), fbm(34, 3, 102), fbm(420, 3, 103)
snowline = mix(1e3, mix(150, 20, ss(-640, -960, WZ)), ss(-420, -640, WZ)); snow = ss(-10, 22, h - snowline + n2 * 16) * ss(1.25, .75, slope); snow = np.maximum(snow, ss(-10, 22, h - snowline) * ss(1.9, 1.15, slope) * mt); snow *= 1 - (im['organ'] > 0) * 1.
sand = ss(4.6, 2.0, h + n2 * 1.8) * (h > -200); palms = np.maximum(R('palms', 260, 480), R('palmislet', 220, 320)); sand = np.maximum(sand, palms * ss(7.5, 3.5, h + n2 * 3)); desert = cn * ss(.15, .5, cn); sand = np.maximum(sand, desert * ss(.30, -.1, n1 + n2 * .4) * .9)
forest = np.clip(wood * 1.15 + .0, 0, 1); litter = np.clip(forest * (.62 + n2 * .9) + va * ss(.0, .5, n2) * .8, 0, 1) * ss(3, 7, h); dark = ss(0, 40, im['organ']) + .6 * ss(0, 40, im['fortress']); dirt = 1 - ss(1.3, 3.4, RD + n2 * 1.6); near = np.zeros_like(h)
for n in ('home', 'amber', 'seavil', 'frostvil'): near = np.maximum(near, np.maximum(1 - ss(9, 12.5, np.hypot(X - P[n][0], Z - P[n][1]) + n2 * 4), ss(.25, .6, dirt) * (1 - ss(38, 62, np.hypot(X - P[n][0], Z - P[n][1]) + n2 * 14))))
fy = ss(66, 56, np.maximum(np.abs(X + 2330), np.abs(Z + 560))); fy = np.maximum(fy, ss(7, 4, np.abs(X + 2330)) * ss(-486, -494, Z) * ss(-560, -550, Z)); cob = np.maximum(near * ss(-.15, .25, n2 + .25), fy * ss(-.42, -.18, n2 + .12 * n1)); lakebed = ss(.6, -.6, h - LM) * (LM > -900); wetland = cv2.GaussianBlur((LM > -900).astype('f4'), (0, 0), 3.5); sand = np.maximum(sand, np.clip(wetland * 1.8, 0, 1) * .8 * (1 - snow))
G1 = np.stack([np.maximum(dirt, .0), litter * (1 - dirt), snow, np.clip(sand, 0, 1) * (1 - snow)], -1); G2 = np.stack([np.clip(desert, 0, 1), np.clip(dark, 0, 1), np.clip(cob, 0, 1)], -1)
# grass colour wash, painted large
c = lambda s: np.array([int(s[i:i+2], 16) for i in (1, 3, 5)], 'f4') / 255
def lerp(a, b, t): return a + (b - a) * t[..., None]
T = lerp(np.broadcast_to(c('#5d9c40'), (N, N, 3)).copy(), c('#98b44a'), ss(-.25, .55, n1)); T = lerp(T, c('#34804a'), ss(.05, .5, n3 + n2 * .3) * .8); T = lerp(T, c('#2c6647'), forest * .85); T = lerp(T, c('#d99a35'), va * ss(-.5, .3, n1 + .2) * .9); T = lerp(T, c('#c8562f'), va * ss(.15, .5, n1 - n2 * .3) * .7); T = lerp(T, c('#8fa95a'), high * .55); T = lerp(T, c('#c9b45a'), desert * .85); T = lerp(T, c('#8fb48a'), ss(-450, -800, WZ) * .8); T = lerp(T, c('#54b06a'), palms * .8); T = lerp(T, c('#5b5378'), np.clip(dark, 0, 1) * .85)
T = lerp(T, c('#a7b85c'), R('stone', 120, 420) * .35); T = np.clip(T * (1 + n2[..., None] * .10), 0, 1)
def down(A, s=1536): return cv2.resize(A.astype('f4'), (s, s), interpolation=cv2.INTER_AREA)
cv2.imwrite(OUT + '/ground.png', (np.clip(down(G1), 0, 1) * 255).astype('u1')[..., [2, 1, 0, 3]]); cv2.imwrite(OUT + '/ground2.png', (np.clip(down(G2), 0, 1) * 255).astype('u1')[..., ::-1]); cv2.imwrite(OUT + '/wash.png', (np.clip(down(T, 1024), 0, 1) * 255).astype('u1')[..., ::-1])
import shutil; [shutil.copy(OUT + f'/{k}.png', OUT + f'/{k}.bin') for k in ('ground', 'ground2')]   # the game looks these up by hand, so it needs them unsqueezed
v = np.clip((h - HMIN) / HRANGE * 65535, 0, 65535).round().astype('<u2'); open(OUT + '/height.bin', 'wb').write(v.tobytes()); W = np.where(LM > -900, np.clip((LM - HMIN) / HRANGE * 65535, 1, 65535), 0).round().astype('<u2')[::2, ::2]; open(OUT + '/water.bin', 'wb').write(W.tobytes())
np.savez_compressed(OUT + '/../world_masks.npz' if 0 else '/tmp/wmasks.npz', h=h, slope=slope.astype('f4'), snow=snow.astype('f4'), sand=sand.astype('f4'), forest=forest.astype('f4'), va=va.astype('f4'), desert=desert.astype('f4'), palms=palms.astype('f4'), dark=dark.astype('f4'), RD=np.minimum(RD, 99).astype('f4'), LM=LM.astype('f4'), near=near.astype('f4'), n1=n1, n2=n2, n3=n3, land=land.astype('f4'), high=high.astype('f4'), mt=mt.astype('f4'))
js = dict(size=N, cell=CELL, hmin=HMIN, hrange=HRANGE, places={k: [x, round(at(x, z), 2) if 0 else round(float(bil(h, np.array([x]), np.array([z]))[0]), 2), z] for k, (x, z) in P.items()}, lakes=lk, roads=[[a, b, np.round(r, 1).tolist()] for (a, b, _), r in zip(ROADS, RL)], rivers=[[n, np.round(r, 2).tolist()] for n, r in RV], falls=FALLS); json.dump(js, open(OUT + '/world.json', 'w'), separators=(',', ':'))
print({k: v[1] for k, v in js['places'].items()}); print('lakes', lk); print('falls', len(FALLS), [(f[0], round(f[1]), round(f[2]), round(f[6] - f[7], 1)) for f in FALLS]); print('land share', (h > 0).mean().round(3), 'top', h.max())
if PRE:
    s = np.clip(.62 - gx * .55 + gz * .45, .25, 1.25)[..., None]; C = T.copy()
    for w, col in ((litter, '#7a6a34'), (np.clip(sand, 0, 1), '#e3c88c'), (dirt, '#a07a50'), (cob, '#9a93a0'), (desert * ss(.5, .9, slope), '#c0603a'), (ss(.75, 1.2, slope), '#8b8080'), (np.clip(dark, 0, 1), '#4a4260'), (snow, '#f2f6ff')): C = lerp(C, c(col), np.clip(w, 0, 1))
    C = C * s; sea = h < 0; C[sea] = (lerp(np.broadcast_to(c('#4fd0cf'), (N, N, 3)), c('#14406e'), ss(0, -34, h)))[sea]; C[LM > -900] = c('#4aa8d8')
    I = (np.clip(C, 0, 1) * 255).astype('u1')[..., ::-1]; I = cv2.resize(I, (1536, 1536), interpolation=cv2.INTER_AREA); cv2.imwrite(PRE + '/map_raw.png', I); I = I.copy()
    for k, (x, z) in P.items(): p = (int((x + HALF) / 4), int((z + HALF) / 4)); cv2.circle(I, p, 5, (0, 0, 255), -1); cv2.putText(I, k, (p[0] + 7, p[1] + 4), 0, .5, (0, 0, 0), 3); cv2.putText(I, k, (p[0] + 7, p[1] + 4), 0, .5, (255, 255, 255), 1)
    cv2.imwrite(PRE + '/map.png', I)

"""Plants the world: python scatter.py <out folder>. Writes scatter.bin: header json, then float32 rows x y z yaw size r g b, sorted by kind and 128 m chunk"""
import sys, json, struct, numpy as np
OUT = sys.argv[1]; D = np.load('/tmp/wmasks.npz'); J = json.load(open(OUT + '/world.json')); N, C = J['size'], J['cell']; H = N * C / 2; rng = np.random.default_rng(5)
G = {k: D[k] for k in D.files}; P = {k: (v[0], v[2]) for k, v in J['places'].items()}
def s(k, x, z): return G[k][np.clip(((z + H) / C).astype(int), 0, N - 1), np.clip(((x + H) / C).astype(int), 0, N - 1)]
def bl(k, x, z):
    u, v = (x + H) / C, (z + H) / C; i, j = np.clip(np.floor(u).astype(int), 0, N - 2), np.clip(np.floor(v).astype(int), 0, N - 2); u, v = u - i, v - j; g = G[k]; return (g[j, i] * (1 - u) + g[j, i + 1] * u) * (1 - v) + (g[j + 1, i] * (1 - u) + g[j + 1, i + 1] * u) * v
FOOT = dict(oak0=.55, oak1=.55, oak2=.55, pine0=.45, pine1=.45, snowpine0=.45, snowpine1=.45, palm=.35, bush=.6, rock0=.55, rock1=.8, cliff=2.2, dead=.4, log=.8, crystal=.4, shroom=.2)
def grid(st, j=.85): a = np.arange(-H + 40, H - 40, st); x, z = np.meshgrid(a, a); x = x + (np.arange(len(a)) % 2)[:, None] * st * .5; return (x + rng.uniform(-.5, .5, x.shape) * st * j).ravel(), (z + rng.uniform(-.5, .5, z.shape) * st * j).ravel()
hx = lambda t: np.array([int(t[i:i+2], 16) for i in (1, 3, 5)], 'f4') / 255
PADR = dict(home=74, stone=16, songtree=17, warden=26, darach=15, circle=30, amber=62, mill=20, frostvil=56, ruins=36, lookout=12, shrine=36, fortress=92, organ=66, seavil=52, peak=16, pass_=14, canyon=22, palms=14)
def clear(x, z, e=0): m = np.ones(len(x), bool); 
def free(x, z, road=4.2, extra=0):
    m = (s('RD', x, z) > road) & (s('LM', x, z) < -900) & (s('h', x, z) > 1.3)
    for k, r in PADR.items(): m &= np.hypot(x - P[k][0], z - P[k][1]) > r + extra
    return m
rows = {}
def put(kind, x, z, size, col, sink=0.):
    if not len(x): return
    y = bl('h', x, z) - sink - np.clip(s('slope', x, z), 0, 1.6) * FOOT.get(kind, 0) * size; rows.setdefault(kind, []).append(np.column_stack([x, y, z, rng.uniform(0, 6.283, len(x)), size, np.broadcast_to(col, (len(x), 3))]).astype('<f4'))
U = lambda n: rng.random(n)
pal = dict(green=['#5fa53a', '#79b843', '#4a9440', '#8cc152'], deep=['#2f7a45', '#3a8a4a', '#28684a', '#4a8f3c'], gold=['#e8b43a', '#f0c94e', '#d99a2e'], rust=['#d9632c', '#c8452c', '#e07f34'], rose=['#ec8fb0', '#f2a9c4', '#d977a6'], violet=['#9a78d8', '#b08ce6'], tropic=['#58c06a', '#7ccf5a'], frost=['#e8f1ff', '#dbe9fb'], pine=['#3c7a4c', '#2f6b4a', '#4a8a50'], dry=['#a9a24a', '#c0ac52'], dark=['#5a4a86', '#463c70'])
def tint(names, n): L = np.array([hx(c) for k in names for c in pal[k]]); return L[rng.integers(0, len(L), n)] * rng.uniform(.9, 1.1, (n, 1))
# ---- broadleaf and pine
x, z = grid(7.2); sl = s('slope', x, z); ok = free(x, z) & (sl < .75); x, z, sl = x[ok], z[ok], sl[ok]; g = {k: s(k, x, z) for k in ('h', 'snow', 'sand', 'forest', 'va', 'desert', 'palms', 'dark', 'n1', 'n2', 'n3', 'high', 'mt')}; n = len(x)
grove = np.clip((g['n1'] * .6 + g['n2'] * .55 + .02) * 2.4, 0, 1); p = np.maximum.reduce([g['forest'] * (.62 + g['n2'] * .6), g['va'] * (.12 + grove * .62), (.012 + grove * .42) * (1 - g['high'] * .75)]); p *= (1 - g['sand']) * (1 - g['desert']) * (1 - g['dark']) * (1 - np.clip(g['palms'] * 1.4, 0, 1)); north = np.clip((-z - 480) / 160, 0, 1); pinep = np.maximum(np.clip(g['forest'] * np.clip(g['n3'] * 2 + .1, 0, 1), 0, 1), north); broad = (U(n) < p) & (U(n) > pinep) & (g['snow'] < .2); 
X, Z = x[broad], z[broad]; k = broad.sum(); f, v, n3, stn = g['forest'][broad], g['va'][broad], g['n3'][broad], np.hypot(X - P['stone'][0], Z - P['stone'][1]) < 260
col = tint(['green'], k); a = tint(['deep'], k); col = np.where((f > U(k))[:, None], a, col); a = np.where((U(k) < .55)[:, None], tint(['gold'], k), tint(['rust'], k)); col = np.where((v * 1.3 > U(k))[:, None], a, col); hm = np.hypot(X - P['home'][0], Z - P['home'][1]) < 520; a = np.where((U(k) < .6)[:, None], tint(['rose'], k), tint(['violet', 'gold'], k)); col = np.where(((stn | hm) & (U(k) < .34))[:, None], a, col)
t = rng.integers(0, 3, k); size = rng.uniform(.82, 1.35, k) * (1 + f * .35)
for i in range(3): m = t == i; put(f'oak{i}', X[m], Z[m], size[m], col[m], .15)
pp = np.where(north > .5, .10 + np.clip(g['n1'] + .35, 0, 1) * .62, 0) * (sl < .62); pp = np.maximum(pp, g['forest'] * pinep * .75) * (1 - g['sand']); m = (U(n) < pp) & ~broad & (g['h'] < 330) & (g['dark'] < .2); X, Z = x[m], z[m]; k = m.sum(); fr = g['snow'][m] > .35; col = np.where(fr[:, None], tint(['frost'], k), tint(['pine'], k)); size = rng.uniform(.8, 1.5, k); t = rng.integers(0, 2, k)
for i in range(2): q = t == i; put(f'pine{i}', X[q & ~fr], Z[q & ~fr], size[q & ~fr], col[q & ~fr], .2); put(f'snowpine{i}', X[q & fr], Z[q & fr], size[q & fr], col[q & fr], .2)
m = (U(n) < .055 * g['dark'] + .02 * g['desert']); put('dead', x[m], z[m], rng.uniform(.8, 1.4, m.sum()), hx('#8a7a8c'), .1)
# ---- palms along warm shores
x, z = grid(10); ok = free(x, z, 3.4) & (s('slope', x, z) < .5); x, z = x[ok], z[ok]; pw = s('palms', x, z); hh = s('h', x, z); warm = np.clip((z - 700) / 300, 0, 1) * (hh < 6.5) * s('sand', x, z); m = U(len(x)) < np.maximum(pw * .34 * (hh < 26), warm * .16); put('palm', x[m], z[m], rng.uniform(.8, 1.3, m.sum()), tint(['tropic'], m.sum()), .2)
# ---- bushes and ferns
x, z = grid(4.6); ok = free(x, z, 2.6, -6) & (s('slope', x, z) < .8); x, z = x[ok], z[ok]; n = len(x); f, v, a, b = s('forest', x, z), s('va', x, z), s('n1', x, z), s('n2', x, z); p = (.02 + .30 * np.clip(b - .02, 0, 1) + .14 * f) * (1 - s('snow', x, z)) * (1 - s('sand', x, z)) * (1 - s('desert', x, z) * .8) * (1 - s('dark', x, z)); m = U(n) < p; X, Z = x[m], z[m]; k = m.sum(); col = np.where((v[m] > U(k))[:, None], tint(['gold', 'rust'], k), tint(['green', 'deep'], k)); fern = (f[m] > .4) & (U(k) < .5); put('bush', X[~fern], Z[~fern], rng.uniform(.7, 1.5, (~fern).sum()), col[~fern], .15); put('fern', X[fern], Z[fern], rng.uniform(.8, 1.5, fern.sum()), tint(['green'], fern.sum()), .05)
# ---- rocks: small, boulders, and great slabs on the cliffs
def rockcol(x, z): d, k, w = s('desert', x, z)[:, None], np.clip(s('dark', x, z), 0, 1)[:, None], s('snow', x, z)[:, None]; c = np.broadcast_to(hx('#a39c9c'), (len(x), 3)); c = c * (1 - d) + hx('#d08055') * d; c = c * (1 - k) + hx('#6b5a8c') * k; return c * (1 - w * .4) + hx('#c8d4ea') * w * .4
x, z = grid(9); h = s('h', x, z); sl = s('slope', x, z); ok = (s('RD', x, z) > 2.6) & (h > -6) & (s('LM', x, z) < -900); x, z, h, sl = x[ok], z[ok], h[ok], sl[ok]; m = U(len(x)) < .025 + .16 * np.clip(sl - .35, 0, 1) + .05 * (np.abs(h) < 2.5) + .05 * s('desert', x, z); put('rock0', x[m], z[m], rng.uniform(.5, 1.7, m.sum()) , rockcol(x[m], z[m]), .15)
x, z = grid(17); ok = free(x, z, 5, 6) | (s('h', x, z) < .5) & (s('h', x, z) > -9); x, z = x[ok], z[ok]; sl = s('slope', x, z); m = U(len(x)) < .022 + .16 * np.clip(sl - .3, 0, 1); put('rock1', x[m], z[m], rng.uniform(1., 2.7, m.sum()), rockcol(x[m], z[m]), .4)
x, z = grid(11); sl = s('slope', x, z); ok = (sl > .85) & (s('h', x, z) > 4) & (s('RD', x, z) > 9) & (s('LM', x, z) < -900); x, z = x[ok], z[ok]; up = s('h', x, z); lo = np.minimum.reduce([s('h', x + a, z + b) for a, b in ((7, 0), (-7, 0), (0, 7), (0, -7))]); hi = np.maximum.reduce([s('h', x + a, z + b) for a, b in ((7, 0), (-7, 0), (0, 7), (0, -7))]); m = (U(len(x)) < .26) & (hi - up > 4.5) & (s('desert', x, z) < .3); q = rng.uniform(.7, 1.3, m.sum()); put('cliff', x[m], z[m], q, rockcol(x[m], z[m]), 2.6 * q)
# ---- odd things
x, z = grid(23); ok = free(x, z) & (s('slope', x, z) < .5); x, z = x[ok], z[ok]; m = U(len(x)) < .12 * s('dark', x, z) + .03 * (s('snow', x, z) > .8) + .012 * s('forest', x, z); c = np.where((s('snow', x[m], z[m]) > .5)[:, None], hx('#8fe0ff'), np.where((s('dark', x[m], z[m]) > .3)[:, None], hx('#b06cff'), hx('#7cf0c0'))); put('crystal', x[m], z[m], rng.uniform(.6, 1.8, m.sum()), c, .2)
x, z = grid(13); ok = free(x, z) & (s('slope', x, z) < .5); x, z = x[ok], z[ok]; m = U(len(x)) < .16 * s('forest', x, z) + .03 * s('va', x, z); put('shroom', x[m], z[m], rng.uniform(.6, 1.6, m.sum()), np.array([hx('#e0483c'), hx('#f0a24a'), hx('#c98ae0')])[rng.integers(0, 3, m.sum())], .02)
x, z = grid(29); ok = free(x, z) & (s('slope', x, z) < .4); x, z = x[ok], z[ok]; m = U(len(x)) < .20 * s('forest', x, z) + .05 * s('va', x, z); put('log', x[m], z[m], rng.uniform(.8, 1.3, m.sum()), hx('#9a7250'), 0)
x, z = grid(9); h = s('h', x, z); ok = (h < -2.5) & (h > -30); x, z = x[ok], z[ok]; warm = np.clip((z + 900) / 500, .15, 1); m = U(len(x)) < .10 * warm; put('coral', x[m], z[m], rng.uniform(.8, 2.2, m.sum()), np.array([hx('#ff7fb2'), hx('#ffa24a'), hx('#9a7cff'), hx('#5ad8d0')])[rng.integers(0, 4, m.sum())], .1); m = U(len(x)) < .10; put('kelp', x[m], z[m], rng.uniform(1, 2.6, m.sum()), hx('#3fae7a'), .1)
# soft shade and old leaves at the foot of everything
import cv2
SH = np.zeros((N, N), 'f4'); LV = np.zeros((N, N), 'f4')
for k, rad, dp, lv in (('oak0', 3.6, .62, .8), ('oak1', 3.6, .62, .8), ('oak2', 3.8, .62, .8), ('pine0', 3.0, .60, .7), ('pine1', 3.2, .60, .7), ('snowpine0', 3.0, .5, 0), ('snowpine1', 3.2, .5, 0), ('palm', 2.0, .35, .2), ('bush', 1.7, .55, .3), ('rock0', 1.5, .5, 0), ('rock1', 2.4, .6, 0), ('cliff', 5.0, .55, 0), ('log', 2.2, .5, .5), ('dead', 1.6, .4, .3)):
    for a in np.concatenate(rows.get(k, [np.zeros((0, 8), 'f4')])):
        r = rad * a[4]; i, j = (a[0] + H) / C, (a[2] + H) / C; q = r / C * 1.5; i0, i1, j0, j1 = int(i - q), int(i + q) + 2, int(j - q), int(j + q) + 2
        if i0 < 0 or j0 < 0 or i1 >= N or j1 >= N: continue
        g = np.clip(1 - np.hypot(np.arange(i0, i1)[None] - i, np.arange(j0, j1)[:, None] - j) * C / (r * 1.45), 0, 1); g = g * g * (3 - 2 * g); SH[j0:j1, i0:i1] = 1 - (1 - SH[j0:j1, i0:i1]) * (1 - g * dp); LV[j0:j1, i0:i1] = np.maximum(LV[j0:j1, i0:i1], g * lv)
lo = cv2.GaussianBlur(G['h'], (0, 0), 5); hol = np.clip((lo - G['h']) * .22, 0, 1); rid = np.clip((G['h'] - lo) * .22, 0, 1); cv2.imwrite(OUT + '/shade.png', np.dstack([(rid * 255), (np.clip(LV, 0, 1) * 255), (np.clip(1 - (1 - SH) * (1 - hol * .6), 0, 1) * 255)]).astype('u1'))
B = 128; hd = {}; body = b''; o = 0
for k, L in rows.items():
    A = np.concatenate(L); c = ((A[:, 2] + H) // B).astype(int) * 48 + ((A[:, 0] + H) // B).astype(int); i = np.argsort(c, kind='stable'); A, c = A[i], c[i]; u, st, ct = np.unique(c, return_index=True, return_counts=True); hd[k] = dict(at=o, n=len(A), ch=[[int(a), int(b), int(d)] for a, b, d in zip(u, st, ct)]); body += A.tobytes(); o += len(A); print(k, len(A))
j = json.dumps(hd, separators=(',', ':')).encode(); j += b' ' * (-len(j) % 4); open(OUT + '/scatter.bin', 'wb').write(struct.pack('<I', len(j)) + j + body); print(o, 'things', len(body) // 1024, 'KB')

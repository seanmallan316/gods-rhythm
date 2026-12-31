"""Caer Maren, the kingdom on the floor of the sea. deep.py <things folder> -> things/deep.glb, things/deep.json
z runs towards the gate. An avenue of broken columns leads to the mouth of a flooded cavern; the cavern climbs into a grotto that holds air (POOL is
the height of its water); from there a passage goes into the round hall under its dome of glass. Towers with lit windows stand all about.  y = 0 is the sea floor"""
import sys, json; D = sys.argv[1]; _s = open(__file__.replace('deep.py', 'kit.py')).read().split('# ---------------------------------------------------------------- trees')[0]; exec(_s)
G = Glb(); METAL, WIN, CRY, LIT = 26, 27, 29, 22; q = np.random.default_rng(21); stat = {}
pearl, aqua, stone, deepc, gold = hx('#f6f0ff') * 1.08, hx('#a9dfe0'), hx('#c9d6e6'), hx('#5f8296'), hx('#f0c25a'); rose, violet, warm = hx('#ff9fb4'), hx('#9a7bff'), hx('#ffdf9c'); cyan = hx('#5ff0ff')
POOL, FL, R, CZ, N = 13.0, 14.0, 25.0, -8.0, 16      # water in the grotto, floor of the hall, its radius, its middle, how many bays
PATH = [(0, 4.2, 96), (-1.5, 4.2, 88), (-6.5, 4.4, 78), (-4.5, 4.8, 67), (3.5, 4.4, 58), (4.0, 3.6, 50), (.8, 4.4, 43.5), (0, 8.2, 40.4), (0, 13.4, 40)]
def out(n, m, tint=1.):
    r = M.prims(m)
    for x in r:
        if x['mat'] != 'leaf': c = np.asarray(x['c'], 'f8'); k = np.asarray(x['u2'])[:, 0] if x.get('u2') is not None else np.zeros(len(c)); p = paint(c, x['n'], x['p'] * [1, 0, 1] + [0, 5, 0]); x['c'] = p
    T = sum(len(np.asarray(x['i']).ravel()) // 3 for x in r); stat[n] = T; G.mesh(n, r); return T
def smooth(P, k=5):
    P = np.array(P, 'f8'); n = (len(P) - 1) * k + 1; t = np.linspace(0, len(P) - 1, n); i = np.minimum(t.astype(int), len(P) - 2); f = (t - i)[:, None]; g = lambda a: P[np.clip(a, 0, len(P) - 1)]
    return .5 * ((2 * g(i)) + (-g(i - 1) + g(i + 1)) * f + (2 * g(i - 1) - 5 * g(i) + 4 * g(i + 1) - g(i + 2)) * f ** 2 + (-g(i - 1) + 3 * g(i) - 3 * g(i + 1) + g(i + 2)) * f ** 3)
def grid(m, P, col, layer, flip=False): # a sheet of points [i][j]
    a, b = P.shape[:2]; I = []
    for i in range(a - 1):
        for j in range(b - 1): k = i * b + j; I += [k, k + 1, k + b, k + 1, k + b + 1, k + b]
    I = np.array(I).reshape(-1, 3); V = P.reshape(-1, 3); fn = np.cross(V[I[:, 1]] - V[I[:, 0]], V[I[:, 2]] - V[I[:, 0]]) * (-1 if flip else 1); nn = np.zeros_like(V); [np.add.at(nn, I[:, k], fn) for k in range(3)]
    key = np.round(V, 4); u, inv = np.unique(key, axis=0, return_inverse=True); inv = inv.ravel(); s = np.zeros((len(u), 3)); np.add.at(s, inv, nn); nn = s[inv]; nn /= np.linalg.norm(nn, axis=1, keepdims=True) + 1e-9
    c = np.broadcast_to(np.asarray(col, 'f8'), V.shape) if np.ndim(col) < 2 else col.reshape(-1, 3); s0 = m.s if hasattr(m, 's') else None
    m.P.append(V @ m.T[:3, :3].T + m.T[:3, 3]); m.N.append(nn @ m.T[:3, :3].T); m.C.append(np.column_stack([c, np.zeros(len(V))])); m.L.append(np.full(len(V), layer, 'f8')); m.I.append((I + m.n).ravel()); m.n += len(V)
def orient(m, want, frm=0): # every face of m from piece frm on looks the way want(place) says
    for i in range(frm, len(m.P)): d = np.broadcast_to(np.asarray(want(m.P[i]), 'f8'), m.P[i].shape); f = (m.N[i] * d).sum(1) < 0; m.N[i][f] *= -1
nz = lambda p, f, s: sin(p @ np.array([1.1, .7, 1.3]) * f + s) * .5 + sin(p @ np.array([-.8, 1.4, .6]) * f * 1.9 + s * 2.1) * .3 + sin(p @ np.array([1.7, -.9, 1.1]) * f * 3.7 + s * .7) * .2
def tunnel(rough=1., seg=20, k=6):
    C = smooth(PATH, k); T = np.gradient(C, axis=0); T /= np.linalg.norm(T, axis=1, keepdims=True); up = np.array([0, 0, 1.]) * 0 + [1., 0, 0]; o = []
    for i, (c, t) in enumerate(zip(C, T)):
        s = np.cross(t, [0, 0, 1.] if abs(t[1]) > .8 else [0, 1., 0]); s /= np.linalg.norm(s); u = np.cross(s, t)
        if i and s @ last < 0: s, u = -s, -u
        last = s; f = i / (len(C) - 1); r = 4.6 + 1.1 * sin(f * 9.) * (1 - f) + (1.6 * (1 - f * 9) if f < .11 else 0); a = np.arange(seg + 1) / seg * TAU; P = c + np.outer(cos(a), s) * r * 1.08 + np.outer(sin(a), u) * r; P[-1] = P[0]
        d = P - c; w = np.clip((1 - f) / .10, 0, 1); P = c + d * (1 + rough * .20 * nz(P, .55, 1.)[:, None] * w); P[-1] = P[0]; o.append(P)
    return np.array(o), C
# ---------------------------------------------------------------- the cavern and the grotto
def dome(cx, cz, y0, rx, ry, seg, rings, door=None, sd=3.): # a cave of air, seen from within
    o = []
    for i in range(rings + 1):
        e = i / rings * TAU / 4; a = np.arange(seg + 1) / seg * TAU; P = np.column_stack([cx + sin(a) * rx * cos(e), np.full(seg + 1, y0 + ry * sin(e)), cz + cos(a) * rx * cos(e)]); P[:, [0, 2]] += (P[:, [0, 2]] - [cx, cz]) * (.13 * nz(P, .5, sd))[:, None]; P[:, 1] += .7 * nz(P, .8, sd + 2) * sin(e); P[-1] = P[0]; o.append(P)
    return np.array(o)
m = M(); T_, C_ = tunnel(); base = hx('#9cc4cf'); col = np.clip(base * (1 + .22 * nz(T_.reshape(-1, 3), .9, 5.)[:, None]), 0, 1.3); tint = np.linspace(0, 1, len(T_)).repeat(T_.shape[1])[:, None]; col = col * (1 - tint * .25) + hx('#8fd0d8') * tint * .3; grid(m, T_, col, FACE); near = lambda P: C_[np.argmin(((P[:, None] - C_[None]) ** 2).sum(2), 1)] - P; orient(m, near)
Gd = dome(0, 40, POOL + .25, 13., 12.5, 28, 9); keep = np.ones(len(Gd) * Gd.shape[1], bool)
def holed(m, P, col, layer, hole): # as grid, without the cells for which hole(middle) is true
    a, b = P.shape[:2]
    for i in range(a - 1):
        for j in range(b - 1):
            c = (P[i, j] + P[i + 1, j + 1]) / 2
            if hole(c): continue
            m.tri(P[i, j], P[i, j + 1], P[i + 1, j], col, layer); m.tri(P[i, j + 1], P[i + 1, j + 1], P[i + 1, j], col, layer)
gate = lambda c: c[2] < 33 and abs(c[0]) < 3.3 and c[1] < POOL + 7.2
m2 = M(); holed(m2, Gd, base * .95, FACE, gate); orient(m2, lambda P: np.array([0, POOL + 3, 40]) - P)
rim = np.array([[ [sin(a) * r * (1 + (.05 * sin(a * 3 + 1) if r < 6 else 0)), y, 40 + cos(a) * r] for a in np.linspace(0, TAU, 33)] for r, y in ((4.75, POOL - 1.2), (4.95, POOL + .12), (5.5, POOL + .34), (8., POOL + .30), (13.8, POOL + .34))]); rim[:, -1] = rim[:, 0]; grid(m2, rim, hx('#d8c7a4'), SAND); orient(m2, lambda P: [0, 1, 0], len(m2.P) - 1)
for i in range(84): # crystals and little corals that light the way
    if i < 48: k = int(q.integers(3, len(C_) - 6)); a = q.uniform(0, TAU); j = int(a / TAU * (T_.shape[1] - 1)); p = T_[k, j]; n = C_[k] - p; n /= np.linalg.norm(n)
    else: a = q.uniform(.6, TAU - .6) + np.pi; e = q.uniform(.05, .8); p = np.array([sin(a) * 12.6 * cos(e), POOL + .3 + 11.8 * sin(e), 40 + cos(a) * 12.6 * cos(e)]); n = np.array([0, POOL + 3., 40]) - p; n /= np.linalg.norm(n)
    c = (cyan, violet, hx('#7dffcf'), rose)[i % 4]
    for z in range(3 + i % 3): d = n + q.normal(size=3) * .45; d /= np.linalg.norm(d); L = q.uniform(.5, 1.5); r = L * .16; m2.tube([[*(p - n * .3 + q.normal(size=3) * .22), r], [*(p + d * L * .65), r * .9], [*(p + d * L), .01]], c * q.uniform(.8, 1.15), CRY, 5, False)
out('dk_rock', m); out('dk_grot', m2)
# ---------------------------------------------------------------- the hall
def ang(i): return (i + .5) / N * TAU       # columns stand between the bays; bay 0 looks to the gate (+z)
def pol(r, a, y): return np.array([sin(a) * r, y, CZ + cos(a) * r])
def rib(m, P, r, col=pearl, lay=PLASTER, seg=6): m.tube(np.column_stack([P, np.full(len(P), r)]), col, lay, seg, False)
f = M()
rings = [(3.7, 6.2, hx('#dff3f4'), aqua * .8), (6.2, 6.7, gold, gold), (6.7, 12.0, pearl, hx('#8fc4d8')), (12., 12.5, gold, gold), (12.5, 18.5, hx('#e6eefb'), hx('#6fa2c4')), (18.5, 19., gold, gold), (19., R + .6, pearl, hx('#a8d4d8'))]
for ri, (a, b, c0, c1) in enumerate(rings): # an inlaid floor: waves that turn about the middle
    seg = 48
    for j in range(seg):
        t0, t1 = j / seg * TAU, (j + 1) / seg * TAU; tw = .16 * (ri % 2 * 2 - 1); c = c0 if j % 2 else c1
        P = [pol(a, t0, FL), pol(a, t1, FL), pol(b, t1 + tw * (b - a) / 6, FL), pol(b, t0 + tw * (b - a) / 6, FL)]
        if b > R: P[2], P[3] = pol(b, t1, FL), pol(b, t0, FL)
        f.quad(*P, c * q.uniform(.94, 1.05), METAL if c0 is gold else PLASTER)
f.lathe([[4.5, FL - .02], [4.5, FL + .42], [4.25, FL + .55], [3.85, FL + .55], [3.7, FL + .40], [3.7, FL + .06]], pearl, PLASTER, 40, 0, CZ); f.lathe([[4.56, FL + .20], [4.62, FL + .27], [4.56, FL + .34]], gold, METAL, 40, 0, CZ)
for y, r0, r1, dy in ((FL, 9.2, 8.2, .26), (FL + .26, 8.2, 7.2, .26), (FL + .52, 7.2, 0., .26)): # three steps to the throne
    P0 = [(sin(a) * r0, cos(a) * r0) for a in np.linspace(-TAU / 4, TAU / 4, 17)]; Zt = CZ - R + 1.4
    for (x0, z0), (x1, z1) in zip(P0[:-1], P0[1:]): f.quad([x0, y, Zt + z0], [x1, y, Zt + z1], [x1, y + dy, Zt + z1], [x0, y + dy, Zt + z0], pearl, PLASTER); f.tri([0, y + dy, Zt], [x0, y + dy, Zt + z0], [x1, y + dy, Zt + z1], hx('#e2ecf6'), PLASTER)
for i in range(4): f.quad([-1.5, FL + .03 + i * .26 * (i > 0), CZ - 5 - i * .1], [1.5, FL + .03 + i * .26 * (i > 0), CZ - 5 - i * .1], [1.5, FL + .03 + i * .26 * (i > 0), CZ - 5.1 - i * .1], [-1.5, FL + .03 + i * .26 * (i > 0), CZ - 5.1 - i * .1], hx('#2f63b8'), PLASTER) if False else 0
for z0, z1 in ((CZ + 23.5, CZ + 5.4), (CZ - 5.4, CZ - R + 10.8)): f.quad([-1.5, FL + .02, z0], [1.5, FL + .02, z0], [1.5, FL + .02, z1], [-1.5, FL + .02, z1], hx('#1f4a92'), 28); [f.quad([-.42, FL + .036, z0 - .9 - k * 1.5], [0, FL + .036, z0 - .45 - k * 1.5], [.42, FL + .036, z0 - .9 - k * 1.5], [0, FL + .036, z0 - 1.35 - k * 1.5], gold * .92, 28) for k in range(int((z0 - z1) / 1.5) - 1)]; [f.box(s * 1.5, FL + .005, (z0 + z1) / 2, .14, .03, abs(z0 - z1), gold, METAL) for s in (-1, 1)]
f.quad([-3.2, POOL + .3, 32.5], [3.2, POOL + .3, 32.5], [3.2, POOL + .3, 27.5], [-3.2, POOL + .3, 27.5], hx('#e6eefb'), PLASTER)
for i in range(4): f.box(0, POOL + .1, 27.6 - i * .5, 6.4, .37 + i * .17, .56, pearl * (1 - .03 * (i % 2)), PLASTER)
f.quad([-3.2, FL, 25.9], [3.2, FL, 25.9], [3.2, FL, 16.4], [-3.2, FL, 16.4], hx('#e6eefb'), PLASTER); orient(f, lambda P: [0, 1, .3]); out('dk_floor', f)
h = M(); g = M()
for i in range(N):
    a = ang(i); c, s = cos(a), sin(a); X, Z = s * R, CZ + c * R; r = .62
    h.lathe([[r * 2.1, FL - .1], [r * 2.1, FL + .3], [r * 1.8, FL + .45], [r * 1.5, FL + .8], [r * 1.15, FL + 1.0]], pearl, PLASTER, 10, X, Z, flat=True); h.lathe([[r * 1.1, FL + .95], [r * .92, FL + 5.], [r * .88, FL + 9.], [r * 1.05, FL + 10.6]], hx('#dfeef4'), PLASTER, 12, X, Z)
    for k in range(9): t = k / 8; b = t * TAU * 1.25 + a; h.tube([[X + sin(b) * r * 1.12, FL + 1 + t * 9.4, Z + cos(b) * r * 1.12, .11], [X + sin(b + .5) * r * 1.10, FL + 1 + (t + .11) * 9.4, Z + cos(b + .5) * r * 1.10, .11]], gold if k % 3 == 1 else pearl, METAL if k % 3 == 1 else PLASTER, 5, False)
    for k in range(9): b = a + np.pi + (k - 4) * .30; d = np.array([sin(b), 0, cos(b)]); p = np.array([X, FL + 10.4, Z]); w = .34; t = np.array([cos(b), 0, -sin(b)]); h.quad(p + d * .5 - t * .12, p + d * .5 + t * .12, p + d * 1.5 + [0, 1.5, 0] + t * w, p + d * 1.5 + [0, 1.5, 0] - t * w, pearl, PLASTER); h.quad(p + d * .5 + t * .12, p + d * .5 - t * .12, p + d * 1.5 + [0, 1.5, 0] - t * w, p + d * 1.5 + [0, 1.5, 0] + t * w, rose * .9, PLASTER)
    # the arch to the next column, and under it a tall pane between low wall and arch
    b0, b1 = a - TAU / N, a; Pm = []
    for t in np.linspace(0, 1, 13): u = 2 * t - 1; Pm.append(pol(R, b0 + (b1 - b0) * t, FL + 10.5 + 3.6 * (1 - abs(u) ** 1.7)))
    rib(h, np.array(Pm), .30); rib(h, np.array(Pm) * [1, 1, 1] + [0, .42, 0], .13, gold, METAL, 5); door = i == 0; apse = i == N // 2
    if not door:
        for t in range(6): t0, t1 = b0 + (b1 - b0) * t / 6, b0 + (b1 - b0) * (t + 1) / 6; h.quad(pol(R - .3, t1, FL), pol(R - .3, t0, FL), pol(R - .3, t0, FL + 1.25), pol(R - .3, t1, FL + 1.25), hx('#d6e6f0'), PLASTER); h.quad(pol(R + .3, t0, FL - .4), pol(R + .3, t1, FL - .4), pol(R + .3, t1, FL + 1.25), pol(R + .3, t0, FL + 1.25), aqua * .8, PLASTER); h.quad(pol(R - .42, t1, FL + 1.25), pol(R - .42, t0, FL + 1.25), pol(R + .42, t0, FL + 1.25), pol(R + .42, t1, FL + 1.25), pearl, PLASTER)
        h.tube(np.column_stack([np.array([pol(R - .42, b0 + (b1 - b0) * t, FL + 1.22) for t in np.linspace(0, 1, 5)]), np.full(5, .07)]), gold, METAL, 5, False)
        for x in (1 / 3, 2 / 3): b = b0 + (b1 - b0) * x; rib(h, np.array([pol(R, b, FL + 1.2), pol(R, b, FL + 10.5 + 3.6 * (1 - abs(2 * x - 1) ** 1.7))]), .09, gold, METAL, 5)
        for t in range(8): # the panes
            t0, t1 = t / 8, (t + 1) / 8; y0, y1 = [FL + 10.5 + 3.6 * (1 - abs(2 * z - 1) ** 1.7) for z in (t0, t1)]; b, e = b0 + (b1 - b0) * t0, b0 + (b1 - b0) * t1; g.quad(pol(R, e, FL + 1.2), pol(R, b, FL + 1.2), pol(R, b, y0), pol(R, e, y1), [1, 1, 1], 0)
    for t in range(6): # between arch and cornice: a frieze of scales
        t0, t1 = t / 6, (t + 1) / 6; y0, y1 = [FL + 10.5 + 3.6 * (1 - abs(2 * z - 1) ** 1.7) for z in (t0, t1)]; b, e = b0 + (b1 - b0) * t0, b0 + (b1 - b0) * t1; h.quad(pol(R - .1, e, y1), pol(R - .1, b, y0), pol(R - .1, b, FL + 15.2), pol(R - .1, e, FL + 15.2), hx('#7fb6d0') if t % 2 else hx('#a8dbe0'), PLASTER); h.quad(pol(R + .1, b, y0), pol(R + .1, e, y1), pol(R + .1, e, FL + 15.2), pol(R + .1, b, FL + 15.2), aqua, PLASTER)
circ = lambda r, y, n=48: np.array([pol(r, t, y) for t in np.linspace(0, TAU, n + 1)])
rib(h, circ(R, FL + 15.2), .42); rib(h, circ(R - .35, FL + 15.7), .16, gold, METAL); rib(h, circ(R + .35, FL + 15.7), .16, gold, METAL)
DH = 21.; prof = lambda t: (R * cos(t * TAU / 4) ** .92, FL + 15.4 + DH * sin(t * TAU / 4))     # the dome: radius and height, t 0..1
top = .87
for i in range(N):
    P = np.array([pol(prof(t)[0], ang(i), prof(t)[1]) for t in np.linspace(0, top, 15)]); h.tube(np.column_stack([P, np.linspace(.36, .22, 15)]), pearl, PLASTER, 6, False); rib(h, P * [1, 1, 1] - [0, .34, 0], .09, gold, METAL, 4)
for t in (.24, .46, .66): r, y = prof(t); rib(h, circ(r, y), .15)
r, y = prof(top); rib(h, circ(r, y, 32), .5); rib(h, circ(r - .4, y - .5, 32), .16, gold, METAL)
TT = np.linspace(0, top, 11)
for k in range(10):
    for j in range(N * 2): (r0, y0), (r1, y1) = prof(TT[k]), prof(TT[k + 1]); b, e = j / (N * 2) * TAU + ang(0), (j + 1) / (N * 2) * TAU + ang(0); g.quad(pol(r0, e, y0), pol(r0, b, y0), pol(r1, b, y1), pol(r1, e, y1), [1, 1, 1], 0)
# the crown over the dome, a shell of light
for k in range(16): b = k / 16 * TAU; d = np.array([sin(b), 0, cos(b)]); p = np.array([0, y, CZ]); h.tube([[*(p + d * r), .22], [*(p + d * (r + 1.5) + [0, 2.4, 0]), .20], [*(p + d * (r + .8) + [0, 5.2, 0]), .14], [*(p + d * (r + 1.6) + [0, 7.0, 0]), .03]], pearl if k % 2 else gold, PLASTER if k % 2 else METAL, 6, False)
h.lathe([[r - .6, y + .1], [r - .9, y + 1.2], [r - 2., y + 2.6], [.1, y + 3.2]], hx('#fff2c8'), LIT, 20, 0, CZ)
# the passage and the gate
for s in (-1, 1):
    h.quad(*([[s * 3.2, POOL, 29.5], [s * 3.2, POOL, 15.8], [s * 3.2, FL + 6., 15.8], [s * 3.2, FL + 6., 29.5]] if s > 0 else [[s * 3.2, POOL, 15.8], [s * 3.2, POOL, 29.5], [s * 3.2, FL + 6., 29.5], [s * 3.2, FL + 6., 15.8]]), hx('#cfe2ee'), PLASTER)
    for z in (28.8, 25., 21., 17.2): h.lathe([[.5, POOL], [.5, FL + .4], [.32, FL + .7], [.30, FL + 5.2], [.46, FL + 5.7]], pearl, PLASTER, 10, s * 2.95, z)
for z in (28.8, 25., 21., 17.2): t = np.linspace(-1, 1, 11); P = np.column_stack([t * 2.95, FL + 5.6 + 2.5 * (1 - np.abs(t) ** 1.8), np.full(11, z)]); rib(h, P, .26); rib(h, P + [0, .32, 0], .10, gold, METAL)
for k in range(8): t0, t1 = -1 + k / 4, -1 + (k + 1) / 4; f0, f1 = [FL + 5.7 + 2.5 * (1 - abs(t) ** 1.8) for t in (t0, t1)]; h.quad([t0 * 3.2, f0, 29.8], [t1 * 3.2, f1, 29.8], [t1 * 3.2, f1, 15.8], [t0 * 3.2, f0, 15.8], hx('#9cc8dc'), PLASTER); h.quad([t1 * 3.2, f1, 29.8], [t0 * 3.2, f0, 29.8], [t0 * 3.2, f0, 15.8], [t1 * 3.2, f1, 15.8], hx('#9cc8dc'), PLASTER)
t = np.linspace(-1, 1, 15); P = np.column_stack([t * 3.5, POOL + .2 + 7.6 * (1 - np.abs(t) ** 2.6), np.full(15, 29.9)]); rib(h, P, .55); rib(h, P + [0, 0, .5], .16, gold, METAL)
for k in range(9): b = (k - 4) * .3; h.quad([sin(b) * .7 - .16, POOL + 8.2 + cos(b) * .4, 30.5], [sin(b) * .7 + .16, POOL + 8.2 + cos(b) * .4, 30.5], [sin(b) * 2.5 + .34, POOL + 8.2 + cos(b) * 2.3, 30.8], [sin(b) * 2.5 - .34, POOL + 8.2 + cos(b) * 2.3, 30.8], rose if k % 2 else pearl, PLASTER)
# the throne: a shell as high as three men
Z0 = CZ - R + 2.0; Y0 = FL + .78
for k in range(13):
    b = (k - 6) * .19; n = 9; rows = []
    for e in (-.5, .5): bb = b + e * .19; rows.append([[sin(bb) * (.5 + 5.2 * u ** .9), Y0 + .5 + cos(bb) * 6.0 * u, Z0 - .9 + 1.5 * u ** 2.2 + .22 * (e * e * 4 - 1) * u - .0] for u in np.linspace(0, 1, n)])
    mid = [[sin(b) * (.5 + 5.3 * u ** .9), Y0 + .5 + cos(b) * 6.15 * u, Z0 - .9 + 1.5 * u ** 2.2 + .30 * u] for u in np.linspace(0, 1, n)]; cc = np.array([pearl * (1 - .28 * u) + rose * .30 * u for u in np.linspace(0, 1, n)])[None].repeat(3, 0); grid(h, np.array([rows[0], mid, rows[1]]), cc, PLASTER); h.tube(np.column_stack([np.array(mid)[2:], np.full(n - 2, .06)]), gold, METAL, 4, False)
h.box(0, Y0, Z0 + .25, 2.5, .62, 1.7, pearl, PLASTER); h.box(0, Y0 + .62, Z0 + .3, 2.2, .16, 1.5, hx('#2c5fb4'), 28); [h.tube([[s * 1.35, Y0 + .2, Z0 + 1.1, .16], [s * 1.35, Y0 + 1.15, Z0 + 1.1, .16], [s * 1.35, Y0 + 1.3, Z0 + .3, .15], [s * 1.35, Y0 + 1.3, Z0 - .6, .12]], gold, METAL, 8) for s in (-1, 1)]
# the lamp in the window (west), lit for fourteen winters
a = -TAU / 4; p = pol(R - 2.4, a, FL); h.lathe([[1.1, FL], [1.1, FL + .25], [.5, FL + .5], [.32, FL + 1.0], [.30, FL + 1.7], [.75, FL + 2.1], [.8, FL + 2.25]], pearl, PLASTER, 14, p[0], p[2]); h.lathe([[.62, FL + 2.25], [.70, FL + 2.6], [.60, FL + 3.3], [.25, FL + 3.75]], hx('#ffd27a') * 1.3, LIT, 14, p[0], p[2])
for k in range(6): b = k / 6 * TAU; h.tube([[p[0] + sin(b) * .74, FL + 2.2, p[2] + cos(b) * .74, .05], [p[0] + sin(b) * .84, FL + 2.8, p[2] + cos(b) * .84, .05], [p[0] + sin(b) * .5, FL + 3.7, p[2] + cos(b) * .5, .05], [p[0], FL + 4.1, p[2], .05]], gold, METAL, 5, False)
# the quiet place of prayer (east): a low kneeling stone, a simple cross of driftwood, light from above
p = pol(R - 4.2, TAU / 4, FL); h.lathe([[3.0, FL - .01], [3.0, FL + .16], [0.01, FL + .16]], hx('#e8f4ee'), PLASTER, 32, p[0], p[2]); h.box(p[0] + .9, FL + .16, p[2], .8, .34, 2.2, pearl, PLASTER, 0.); h.box(p[0] + 2.4, FL + .16, p[2], .26, 3.7, .30, hx('#b08a62'), WOOD); h.box(p[0] + 2.4, FL + 2.6, p[2], .24, .28, 2.1, hx('#b08a62'), WOOD)
# pearls of light on long chains
LAMPS = []
for k in range(8):
    b = (k + .5) / 8 * TAU; rr = 13.5; X, Z = sin(b) * rr, CZ + cos(b) * rr; yy = FL + 8.4 + .8 * (k % 2); yt = prof(.62)[1]; h.tube([[X * 1.02, yt, CZ + (Z - CZ) * 1.02, .035], [X, yy + .5, Z, .035]], gold, METAL, 4, False); h.lathe([[.02, yy - .5], [.36, yy - .32], [.5, yy], [.36, yy + .34], [.1, yy + .5]], hx('#e9fbff') * 1.1, LIT, 14, X, Z); h.lathe([[.54, yy - .05], [.60, yy], [.54, yy + .05]], gold, METAL, 16, X, Z); LAMPS.append([X, yy, Z])
# corals in great shells along the walls, blue banners
for i in range(N):
    if i in (0, N // 2, N // 4, 3 * N // 4): continue
    b = ang(i) - TAU / N / 2; p = pol(R - 2.0, b, FL); h.lathe([[.3, FL], [.45, FL + .15], [.95, FL + .7], [1.05, FL + .8], [.85, FL + .72], [.01, FL + .6]], pearl, PLASTER, 14, p[0], p[2]); c = (rose, hx('#ff8f5a'), violet, hx('#5fe0d0'))[i % 4]
    for z in range(6): d = q.normal(size=3) * [.5, 0, .5] + [0, 1., 0]; e = p + [0, .6, 0] + d * q.uniform(.9, 1.5); f_ = e + (d + q.normal(size=3) * .5) * .55; h.tube([[*(p + [0, .6, 0]), .13], [*e, .09], [*f_, .03]], c, PLASTER, 5, False); h.tube([[*e, .08], [*(e + (d + q.normal(size=3) * .7) * .5), .02]], c * 1.1, PLASTER, 5, False)
    b = ang(i); p = pol(R - .85, b, 0); t = np.array([cos(b), 0, -sin(b)]); w = .62; dn = np.array([-sin(b), 0, -cos(b)]) * .06; P = [p + t * w + [0, FL + 9.6, 0], p - t * w + [0, FL + 9.6, 0], p - t * w + [0, FL + 5.4, 0], p + [0, FL + 4.7, 0], p + t * w + [0, FL + 5.4, 0]]; cb = hx('#2558b0') if i % 2 else hx('#2f9fb0'); h.quad(P[1], P[0], P[4], P[2], cb, 28); h.tri(P[2], P[4], P[3], cb, 28); h.box(p[0], FL + 9.55, p[2], 1.5, .1, .1, gold, METAL, b)
out('dk_hall', h); out('dk_glass', g)
d = M()   # one leaf of the gate, its hinge at x = 0, 3.1 wide; the other is this one turned about
yt = lambda x: 6.9 * (1 - ((3.1 - x) / 3.5) ** 2.6) - .05
for k in range(8):
    x0, x1 = k * 3.1 / 8, (k + 1) * 3.1 / 8; c = pearl if k % 2 else hx('#a9dfe0'); zc = .10 * (k % 2); d.quad([x0, 0, zc], [x1, 0, zc], [x1, yt(x1), zc], [x0, yt(x0), zc], c, PLASTER); d.quad([x1, 0, -zc - .12], [x0, 0, -zc - .12], [x0, yt(x0), -zc - .12], [x1, yt(x1), -zc - .12], c, PLASTER)
for k in range(6): b = k / 5 * TAU / 4 * .92 + .06; L = min(3.0 / max(sin(b), .05), 6.4 / max(cos(b), .05), 6.0); d.tube([[3.05, .5, .12, .10], [3.05 - sin(b) * L * .5, .5 + cos(b) * L * .5, .20, .09], [3.05 - sin(b) * L, .5 + cos(b) * L, .12, .05]], gold, METAL, 5, False)
d.tube([[3.06, 0, .05, .12], [3.06, yt(3.06), .05, .12]], gold, METAL, 6, False); d.lathe([[.02, 2.5], [.34, 2.7], [.40, 3.1], [.34, 3.5], [.02, 3.7]], rose, PLASTER, 12, 2.7, .1); out('dk_leaf', d)
# ---------------------------------------------------------------- what is seen from outside
e = M(); e.lathe([[R + 6.5, -2], [R + 5.5, 2], [R + 3.2, 7], [R + 1.6, 11], [R + 1.2, FL - .4], [R + .3, FL - .2]], hx('#b9cfdd'), PLASTER, 40, 0, CZ)
for i in range(N):
    a = ang(i);
    for rr, y0, y1, w in ((R + 4.6, -2, 8.5, 2.0), (R + 1.9, 6, FL + 1.5, 1.4)): X, Z = sin(a) * rr, CZ + cos(a) * rr; e.box(X, y0, Z, w, y1 - y0, w * 1.2, stone, PLASTER, a, .72)
    b = a - TAU / N / 2
    if i:
        for yy, rr in ((3.2, R + 5.15), (9., R + 2.45)): X, Z = sin(b) * rr, CZ + cos(b) * rr; e.lathe([[.01, yy - 1.0], [.55, yy - .7], [.75, yy], [.55, yy + .9], [.01, yy + 1.3]], warm * 1.1, LIT, 8, X, Z)
def shell(e, x, z, y0, r, h, i): # a spire wound like the shell of a sea snail
    cc = (gold, hx('#8fe0ea'), rose, hx('#c3b2ff'))[i % 4]; T, W = 5.2, 20; n = int(T * W); P = []
    for k in range(n + 1): u = k / n; rr = r * (1 - u) ** .92; a = u * T * TAU + i; P.append([x + sin(a) * rr * .42, y0 + h * (u ** .86) + rr * .10, z + cos(a) * rr * .42, max(rr * .68, .05)])
    e.tube(P, pearl * .97 if i % 2 else hx('#e6f3f6'), PLASTER, 10, True); Q = np.array(P); a = np.arange(n + 1) / n * T * TAU + i; Q[:, 0] += sin(a) * Q[:, 3] * .92; Q[:, 2] += cos(a) * Q[:, 3] * .92; Q[:, 3] = np.maximum(Q[:, 3] * .15, .03); e.tube(Q, cc, METAL if i % 4 == 0 else PLASTER, 6, False); e.tube([[x, y0 + h * .97, z, .16], [x, y0 + h * 1.18, z, .02]], gold, METAL, 6, False); e.lathe([[.01, y0 + h * 1.0], [.42, y0 + h * 1.03], [.01, y0 + h * 1.08]], hx('#dffcff') * 1.2, LIT, 10, x, z)
TOW = [(-46, 26, 34, 4.4), (48, 20, 41, 4.8), (-58, -14, 50, 5.4), (60, -20, 37, 4.6), (-40, -52, 44, 5.0), (38, -56, 54, 5.8), (0, -74, 66, 7.2), (-80, 30, 24, 3.8), (82, 36, 27, 4.0), (-88, -46, 31, 4.2), (90, -58, 34, 4.4), (-22, -96, 30, 4.0), (30, -100, 26, 3.6)]
TOW = [(x, z, round(H * .60 + 3, 1), r * .92) for x, z, H, r in TOW]
for i, (x, z, H, r) in enumerate(TOW):
    c = (pearl * .96, hx('#bfe0e6'), hx('#d8d0f0'))[i % 3]; e.lathe([[r * 1.7, -2], [r * 1.35, 3], [r * 1.02, 8], [r * .92, H * .55], [r * .98, H * .8], [r * 1.28, H * .84], [r * 1.28, H * .88], [r * .95, H * .9], [r * .9, H]], c, PLASTER, 16, x, z); shell(e, x, z, H, r * 1.28, r * 3.2, i)
    for yy in np.arange(7, H - 3, 5.2):
        for k in range(5): b = k / 5 * TAU + yy * .37; rr = r * (1.03 if yy < 9 else .96); X, Z = x + sin(b) * rr, z + cos(b) * rr; e.lathe([[.01, yy - .8], [.36, yy - .6], [.42, yy + .3], [.01, yy + 1.0]], (warm if (k + i) % 3 else cyan * .9) * 1.1, LIT, 6, X, Z)
    for k in range(3): b = k * 2.1 + i; e.lathe([[1.1, H * .30 + k * 4], [1.5, H * .34 + k * 4], [1.5, H * .37 + k * 4], [.2, H * .47 + k * 4]], c, PLASTER, 10, x + sin(b) * r * 1.15, z + cos(b) * r * 1.15)
def bridge(a, b, w=1.5):
    a, b = np.array(a, 'f8'), np.array(b, 'f8'); n = 13; t = np.linspace(0, 1, n)[:, None]; P = a * (1 - t) + b * t; P[:, 1] += 2.4 * sin(t[:, 0] * np.pi); s = np.cross(b - a, [0, 1, 0]); s /= np.linalg.norm(s)
    for i in range(n - 1): e.quad(P[i] - s * w, P[i] + s * w, P[i + 1] + s * w, P[i + 1] - s * w, stone, PLASTER); e.quad(P[i] + s * w - [0, .5, 0], P[i] - s * w - [0, .5, 0], P[i + 1] - s * w - [0, .5, 0], P[i + 1] + s * w - [0, .5, 0], stone * .7, PLASTER)
    for k in (-1, 1): rib(e, P + s * w * k + [0, .1, 0], .24)
    for i in range(1, n - 1, 3): e.tube([[*(P[i] - [0, .4, 0]), .3], [*(P[i] * [1, 0, 1] - [0, 1, 0]), .9]], stone * .9, PLASTER, 7, False) if P[i][1] < 24 else 0
bridge((-27, 15, -2), (-43, 15.5, 24)); bridge((27, 15, -2), (45, 17, 18)); bridge((-26, 16, -20), (-54, 19, -14)); bridge((26, 16, -20), (56, 16, -20)); bridge((-16, 17, -31), (-37, 18, -49)); bridge((16, 17, -31), (35, 20, -53)); bridge((-37, 21, -54), (-5, 24, -72)); bridge((35, 23, -58), (5, 25, -72))
out('dk_city', e)
w = M(); cols = []   # the avenue, the mouth, the reef about the cavern
for i, z in enumerate(np.arange(104, 176, 9.)):
    for s in (-1, 1):
        x = s * (8.5 + 1.2 * sin(z)); H = q.uniform(4, 12) if (i * 3 + s) % 4 else 13.; w.lathe([[1.9, -1.5], [1.9, .5], [1.5, .8], [1.2, 1.4], [1.05, H * .5], [1.0, H]], hx('#aebfca'), PLASTER, 12, x, z)
        if H > 12: w.lathe([[1.0, H], [1.7, H + .8], [1.8, H + 1.3], [.1, H + 1.3]], pearl * .9, PLASTER, 12, x, z); w.lathe([[.02, H + 1.3], [.8, H + 1.6], [1.0, H + 2.3], [.7, H + 3.0], [.05, H + 3.3]], warm * 1.1, LIT, 12, x, z); cols.append([x, H + 2.3, z])
        cols.append([x, H, z]) if False else 0
    for k in range(3): x0 = -5 + k * 5; w.box(x0 + q.uniform(-.4, .4), -.22, z + q.uniform(-1, 1), 4.2, .34, 6.8, hx('#9fb3bf') * q.uniform(.85, 1.1), COBBLE, q.uniform(-.06, .06), 1., 0., q.uniform(-.02, .02), q.uniform(-.02, .02))
C5 = smooth(PATH, 4)
for i in range(64): # rocks heaped over the tunnel and the grotto, never into them
    if i < 40: k = int(q.integers(1, len(C5) - 5)); c = C5[k].copy(); t = C5[min(k + 1, len(C5) - 1)] - C5[k - 1]; t /= np.linalg.norm(t); b = q.uniform(-.35, np.pi + .35); s = np.cross(t, [0, 1, 0]); s /= np.linalg.norm(s); r = q.uniform(2.6, 4.6); p = c + (s * cos(b) + np.array([0, 1, 0]) * sin(b)) * (6.6 + r * .75)
    else: b = q.uniform(0, TAU); ee = q.uniform(-.75, 1.4); r = q.uniform(3.2, 5.6); p = np.array([sin(b) * cos(ee) * (15.6 + r * .75), POOL + 1 + sin(ee) * (14.4 + r * .75), 40 + cos(b) * cos(ee) * (15.6 + r * .75)])
    if p[2] > 97 or abs(p[0]) < 6 and p[2] < 31 + r and p[1] > POOL - 4 and p[1] < FL + 12 or np.hypot(p[0], p[2] - CZ) < R + 1.5 + r and p[1] > 4: continue
    w.rock((r, r * q.uniform(.7, 1.), r), hx('#86a9b6') * q.uniform(.8, 1.15), FACE, 100 + i, 2, .34, at=(p[0], p[1] - r * .75, p[2]))
for s in (-1, 1): # the pillars of the mouth
    P = np.array([[s * 9.0, -1.5, 98], [s * 8.6, 4, 97.5], [s * 7.4, 8.4, 97.5], [s * 4.0, 11.6, 97.5], [0, 12.8, 97.5]]); w.tube(np.column_stack([smooth(P, 3), np.linspace(1.9, 1.1, 13)]), hx('#8fa8b4'), FACE, 9, False)
    w.lathe([[2.6, -1.5], [2.6, 1.2], [2.2, 1.5], [2.2, 2.6], [2.5, 3.0], [.1, 3.0]], pearl * .9, PLASTER, 14, s * 13.2, 103)   # here the two stone Lumari leap
out('dk_way', w)
fi = M(); fi.tube([[0, 0, .62, .02], [0, 0, .45, .12], [0, 0, .15, .19], [0, 0, -.2, .13], [0, 0, -.45, .05]], hx('#cfe6ff'), PLASTER, 7, False, 0., 1.5); fi.tri([0, 0, -.42], [0, .26, -.75], [0, -.22, -.72], hx('#8fd4ff'), PLASTER); fi.tri([0, .20, .12], [0, .42, -.12], [0, .16, -.2], hx('#8fd4ff'), PLASTER); out('dk_fish', fi)
# ---------------------------------------------------------------- what stops him
k = M(); T2, _ = tunnel(seg=14, k=5); grid(k, T2, [1, 1, 1], 0); holed(k, dome(0, 40, POOL + .25, 13., 12.5, 20, 6), [1, 1, 1], 0, gate); grid(k, rim[1:], [1, 1, 1], 0)
def flat(*P): k.quad(*P, [1, 1, 1], 0)
k.lathe([[R + 1.5, FL], [.01, FL]], [1, 1, 1], 0, 32, 0, CZ); k.lathe([[4.5, FL - .1], [4.5, FL + .55], [.01, FL + .55]], [1, 1, 1], 0, 24, 0, CZ); flat([-3.2, POOL + .3, 33], [3.2, POOL + .3, 33], [3.2, POOL + .3, 27.7], [-3.2, POOL + .3, 27.7]); flat([-3.2, POOL + .3, 27.9], [3.2, POOL + .3, 27.9], [3.2, FL, 25.9], [-3.2, FL, 25.9]); flat([-3.2, FL, 26], [3.2, FL, 26], [3.2, FL, 15], [-3.2, FL, 15])
for s in (-1, 1): flat([s * 2.75, POOL - 1, 30.5], [s * 2.75, POOL - 1, 16.4], [s * 2.75, FL + 9, 16.4], [s * 2.75, FL + 9, 30.5])
flat([-3.4, FL + 7.9, 31], [3.4, FL + 7.9, 31], [3.4, FL + 7.9, 15], [-3.4, FL + 7.9, 15]); PW = 40
for j in range(PW):
    b, c = j / PW * TAU, (j + 1) / PW * TAU; mid = (b + c) / 2; dz = abs((mid + np.pi) % TAU - np.pi) * R
    if dz > 2.9: flat(pol(R - .5, c, FL - .5), pol(R - .5, b, FL - .5), pol(R - .5, b, FL + 15.4), pol(R - .5, c, FL + 15.4))
    else: flat(pol(R - .5, c, FL + 7.6), pol(R - .5, b, FL + 7.6), pol(R - .5, b, FL + 15.4), pol(R - .5, c, FL + 15.4))
    for ya, yb in ([(-2, FL + 15)] if dz > 2.9 else [(-2, FL - .4), (FL + 8., FL + 15)]): flat(pol(R + 1.6, b, ya), pol(R + 1.6, c, ya), pol(R + 1.6, c, yb), pol(R + 1.6, b, yb))
for kk in range(6):
    for j in range(24): (r0, y0), (r1, y1) = prof(kk / 6 * .97), prof((kk + 1) / 6 * .97); b, c = j / 24 * TAU, (j + 1) / 24 * TAU; flat(pol(r0, c, y0), pol(r0, b, y0), pol(r1, b, y1), pol(r1, c, y1))
for r0, r1, y0, y1 in ((9.8, 6.9, FL - .02, FL + .78), (6.95, .01, FL + .78, FL + .78)):
    P0 = [(sin(a), cos(a)) for a in np.linspace(-TAU / 4 - .2, TAU / 4 + .2, 13)]; Zt = CZ - R + 1.4
    for (x0, z0), (x1, z1) in zip(P0[:-1], P0[1:]): flat([x0 * r0, y0, Zt + z0 * r0], [x1 * r0, y0, Zt + z1 * r0], [x1 * r1, y1, Zt + z1 * r1], [x0 * r1, y1, Zt + z0 * r1])
k.box(0, FL + .7, Z0 + .1, 3., .8, 1.9, [1, 1, 1], 0); k.box(0, FL + .7, Z0 - .7, 8., 6.5, .8, [1, 1, 1], 0)
for i in range(N): X, Z = sin(ang(i)) * R, CZ + cos(ang(i)) * R; k.box(X, FL, Z, 1.5, 11, 1.5, [1, 1, 1], 0, ang(i))
p = pol(R - 2.4, -TAU / 4, FL); k.box(p[0], FL, p[2], 1.5, 3.6, 1.5, [1, 1, 1], 0); p = pol(R - 4.2, TAU / 4, FL); k.box(p[0] + .9, FL, p[2], .8, .5, 2.2, [1, 1, 1], 0); k.box(p[0] + 2.4, FL, p[2], .3, 4, .4, [1, 1, 1], 0)
for x, z, H, r in TOW: k.lathe([[r * 1.6, -2], [r * 1.0, 8], [r * 1.0, H], [.1, H + r * 2]], [1, 1, 1], 0, 8, x, z)
k.lathe([[R + 6., -2], [R + 3.2, 7], [R + 1.5, 12]], [1, 1, 1], 0, 24, 0, CZ); out('dk_stop', k)
json.dump(dict(pool=POOL, floor=FL, r=R, cz=CZ, path=[list(p) for p in PATH], lamps=LAMPS, cols=cols, tow=TOW, lamp=pol(R - 2.4, -TAU / 4, FL + 2.9).tolist(), pray=pol(R - 4.7, TAU / 4, FL + .16).tolist(), throne=[0, FL + .78, Z0], glass=[0, FL + .5, CZ], plinth=[[-13.2, 3.0, 103], [13.2, 3.0, 103]], top=prof(top)[1], stat=stat), open(D + '/deep.json', 'w'), default=float); G.save(D + '/deep.glb'); print(stat, sum(v for n, v in stat.items() if n != 'dk_stop'))

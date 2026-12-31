"""The sanctuary in the heart of the Whispering Woods. sanct.py <things folder> -> things/sanct.glb, things/sanct.json
A cross on the ground, 64 m long: a nave of stone trees, two arms, a choir with tall windows of coloured glass, and in the middle, under the open sky, the place of prayer.
The forest has taken it back: half the vaults are down, great roots hold the rest. Everything hangs on PLAN and BAYS, so its shape can be redrawn there.  x right, z towards the door, floor at y = 0"""
import sys, json; D = sys.argv[1]; _s = open(__file__.replace('sanct.py', 'kit.py')).read().split('# ---------------------------------------------------------------- trees')[0]; exec(_s)
G = Glb(); CRY, LIT = 29, 22; q = np.random.default_rng(12); stat = {}
pale, warm, shade, gold = hx('#fbf6ea') * 1.12, hx('#f3e8d0') * 1.10, hx('#c9c5ba'), hx('#e8b64c'); mossy = hx('#a9b48a'); root = hx('#8d7358')
H0, HA = 10.5, 17.6        # where the ribs leave the column, how high the arches of the nave rise
def out(n, m, tint=1.):
    r = M.prims(m)
    for x in r:
        if x['mat'] != 'leaf': x['c'] = paint(np.asarray(x['c'], 'f8'), x['n'], x['p'])
    T = sum(len(np.asarray(x['i']).ravel()) // 3 for x in r); stat[n] = T; G.mesh(n, r); return T
def arch(a, b, top, n=9, k=.60): # a pointed arch between two springing points
    a, b = np.array(a, 'f8'), np.array(b, 'f8'); c = (a + b) / 2; c[1] = top; P = []
    for i in range(n): t = i / (n - 1); u = t ** .92; P.append(a * (1 - u) + c * u + np.array([0, (top - a[1]) * (sin(u * TAU / 4) ** .82 - u) * k, 0]) + (b - a) / np.linalg.norm(b - a) * -.9 * sin(u * np.pi) * .55)
    R = []
    for i in range(n): t = i / (n - 1); u = t ** .92; R.append(b * (1 - u) + c * u + np.array([0, (top - b[1]) * (sin(u * TAU / 4) ** .82 - u) * k, 0]) + (a - b) / np.linalg.norm(b - a) * -.9 * sin(u * np.pi) * .55)
    return np.array(P), np.array(R)
def rib(m, P, r, lay=PLASTER, col=pale, seg=6): ON.extend(np.asarray(P)[1:]) if r > .15 else 0; m.tube(np.column_stack([P, np.full(len(P), r)]), col, lay, seg, False)
def leafring(m, x, y, z, r, n, s, col=warm, up=.6): # stone leaves that open where a column branches
    for i in range(n):
        a = i / n * TAU; d = np.array([sin(a), 0, cos(a)]); t = np.array([cos(a), 0, -sin(a)]); p = np.array([x, y, z]) + d * r; w = s * .42; tip = p + d * s * .55 + [0, s * up * 1.3, 0]; tp2 = tip + d * s * .28 - [0, s * .16, 0]; b0, b1 = p - t * w * .55, p + t * w * .55; m0, m1 = p + d * s * .22 + [0, s * .62, 0] - t * w, p + d * s * .22 + [0, s * .62, 0] + t * w
        m.quad(b0, b1, m1, m0, col, PLASTER); m.quad(m0, m1, tp2 + t * .04, tp2 - t * .04, col, PLASTER); m.quad(b1, b0, m0, m1, col * .8, PLASTER); m.quad(m1, m0, tp2 - t * .04, tp2 + t * .04, col * .8, PLASTER)
def column(m, x, z, h=H0, r=.62, big=False, seg=8):
    m.lathe([[r * 2.3, -1.6], [r * 2.3, .22], [r * 2.05, .34], [r * 1.9, .62], [r * 1.55, .78], [r * 1.35, .84]], pale, PLASTER, 8, x, z, flat=True); m.lathe([[r * 1.30, .82], [r * 1.02, 1.5], [r * .90, h * .5], [r * .92, h - .8], [r * 1.12, h]], pale, PLASTER, 12, x, z)
    n = 8 if not big else 12
    for i in range(n): # slender shafts run up it and lean out at the top like the limbs of a tree
        a = (i + .5) / n * TAU; d = np.array([sin(a), 0, cos(a)]); m.tube([[x + d[0] * r * 1.20, .7, z + d[2] * r * 1.20, .15], [x + d[0] * r * 1.05, h * .45, z + d[2] * r * 1.05, .125], [x + d[0] * r * 1.10, h - .5, z + d[2] * r * 1.10, .135], [x + d[0] * r * 1.55, h + .7, z + d[2] * r * 1.55, .13]], warm, PLASTER, 5, False)
    for y in (h * .46,): m.lathe([[r * 1.22, y - .14], [r * 1.42, y - .05], [r * 1.42, y + .05], [r * 1.22, y + .14]], gold * .9, 26, 12, x, z)
    leafring(m, x, h - .55, z, r * 1.12, n, 1.15 if not big else 1.6)
def ivy_on(m, x, z, r, y0, y1, n, s=.75):
    for i in range(n): t = q.random() ** 1.2; a = q.uniform(0, TAU); y = y0 + (y1 - y0) * t; m.card(np.array([x + sin(a) * (r + .12), y, z + cos(a) * (r + .12)]), s * q.uniform(.7, 1.3) * (1.1 - .4 * t), (0, 1, 3, 15)[i % 4], [sin(a), .45, cos(a)], hx('#6f9a4a') * q.uniform(.75, 1.25) * 1.15)
ON = []   # every point of a rib or an arch from which something green can hang
def strand(m, a, b, w, t, col, sway0=0., sway1=0.): t = np.asarray(t, 'f8') * w * .5; a, b = np.asarray(a, 'f8'), np.asarray(b, 'f8'); m.blade(b - t, b + t, a + t, a - t, 14, [t[2] * .6 + .1, .6, -t[0] * .6 + .1], col, (sway1, sway1, sway0, sway0))
def hang(m, p, L, w=.9): # a curtain of trailing leaves, one length grown over the next
    a = q.uniform(0, np.pi); t = np.array([cos(a), 0, sin(a)]); p = np.array(p, 'f8'); k = max(2, int(round(L / 1.25))); g = q.uniform(.70, 1.05); st = L / k
    for i in range(k): u = p - [0, st * i - .15, 0]; v = p - [0, st * (i + 1.75), 0]; f = 1 - .45 * i / k; c = np.array([.56, .74, .36]) * g * (1.05 - .25 * i / k); strand(m, u, v, w * f, t, c, .06 + .5 * i / k, .06 + .5 * (i + 1) / k); (i % 2 == 0) and strand(m, u - [0, .3, 0], v + [0, .2, 0], w * f * .8, [-t[2], 0, t[0]], c * .85, .06 + .5 * i / k, .06 + .5 * (i + 1) / k)
def drape(m, n, y0, L, w=(.7, 1.3), keep=lambda p: True): # hangs n of them where there is something to hang from
    P = [p for p in ON if p[1] > y0 and keep(p)]
    for i in q.permutation(len(P))[:n]: hang(m, P[i] - [0, .1, 0], q.uniform(*L), q.uniform(*w))
def climb(m, x, z, r, y1, n): # ivy that runs up a column
    for i in range(n):
        a = i / n * TAU + q.uniform(-.3, .3); top = y1 * q.uniform(.35, 1.); y = 0.; o = np.array([sin(a), 0, cos(a)]); g = q.uniform(.7, 1.05)
        while y < top: h = q.uniform(1.3, 1.9); a += q.uniform(-.16, .16); o = np.array([sin(a), 0, cos(a)]); t = np.array([cos(a), 0, -sin(a)]); c = np.array([x, 0, z]) + o * (r + .10); w = .95 * (1 - .5 * y / y1); m.blade(c - t * w * .5 + [0, y - .2, 0], c + t * w * .5 + [0, y - .2, 0], c + t * w * .45 + [0, y + h, 0], c - t * w * .45 + [0, y + h, 0], 14, o * .8 + [0, .5, 0], np.array([.50, .68, .34]) * g, (0, 0, .03, .03)); y += h * .8
def ferns(m, x, z, r, n, y=0., s=1.):
    for i in range(n): a = q.uniform(0, TAU); d = r + q.uniform(0, .9); X, Z = x + sin(a) * d, z + cos(a) * d; b = q.uniform(0, np.pi); t = np.array([cos(b), 0, sin(b)]) * .62 * s * q.uniform(.7, 1.3); h = np.array([0, 1.15 * s * q.uniform(.7, 1.2), 0]); p = np.array([X, y - .05, Z]); g = q.uniform(.8, 1.15); m.blade(p - t, p + t, p + t + h, p - t + h, 7 if i % 5 else 11, [0, 1, 0], np.array([1., 1.05, .9]) * g, (0, 0, .5, .5)); t2 = np.array([-t[2], 0, t[0]]); m.blade(p - t2, p + t2, p + t2 + h, p - t2 + h, 7 if i % 5 else 11, [0, 1, 0], np.array([1., 1.05, .9]) * g, (0, 0, .5, .5))
def rootway(m, pts, r0, r1, col=root, seg=7, moss=True): # a root as thick as a man, that finds its way
    pts = np.array(pts, 'f8'); n = (len(pts) - 1) * 4 + 1; t = np.linspace(0, len(pts) - 1, n); i = np.minimum(t.astype(int), len(pts) - 2); f = (t - i)[:, None]; g = lambda k: pts[np.clip(k, 0, len(pts) - 1)]; P = .5 * ((2 * g(i)) + (-g(i - 1) + g(i + 1)) * f + (2 * g(i - 1) - 5 * g(i) + 4 * g(i + 1) - g(i + 2)) * f ** 2 + (-g(i - 1) + 3 * g(i) - 3 * g(i + 1) + g(i + 2)) * f ** 3)
    R = (r0 + (r1 - r0) * np.linspace(0, 1, n) ** .8) * (1 + .13 * sin(np.arange(n) * 1.9 + pts[0, 0])); m.tube(np.column_stack([P, R]), col, BARK, seg, True)
def window(m, x, z, ry, w, h, y0, hues, seed): # a lancet of coloured glass in a stone frame
    k = np.random.default_rng(seed); T = np.eye(4); T[:3, :3] = np.array([[cos(ry), 0, sin(ry)], [0, 1, 0], [-sin(ry), 0, cos(ry)]]); T[:3, 3] = [x, y0, z]; m.T = T; hw = w / 2; ys = h - w * .95
    edge = lambda y: hw if y <= ys else hw * max(0., 1 - ((y - ys) / (h - ys)) ** 1.7); P = [[-hw, 0, 0]] + [[-edge(y), y, 0] for y in np.linspace(ys * .5, h, 9)] + [[edge(y), y, 0] for y in np.linspace(h, ys * .5, 9)[1:]] + [[hw, 0, 0]]; m.tube(np.column_stack([np.array(P), np.full(len(P), .20)]), pale, PLASTER, 5, False); m.box(0, -.30, .0, w + .6, .34, .62, pale, PLASTER)
    rows = int(h / .78); cols = 3 if w < 2.4 else 4
    for j in range(rows):
        ya, yb = h * j / rows, h * (j + 1) / rows; ea, eb = edge(ya), edge(yb)
        for i in range(cols):
            u0, u1 = i / cols * 2 - 1, (i + 1) / cols * 2 - 1; bro = k.random() < .13 and j > 1
            if bro or ea < .06: continue
            mid = abs((i + .5) / cols * 2 - 1); cx = hues[int(k.integers(len(hues)))] if (i + j) % 2 or mid > .8 else hues[(j // 2) % len(hues)]; c = cx * k.uniform(.75, 1.2); a, b, c1, d = [u0 * ea * .96, ya + .03, 0], [u1 * ea * .96, ya + .03, 0], [u1 * eb * .96, yb - .03, 0], [u0 * eb * .96, yb - .03, 0]; m.quad(a, b, c1, d, c, CRY); m.quad(b, a, d, c1, c, CRY)
        m.box(0, yb - .035, 0, eb * 2, .07, .10, shade * .7, PLASTER)
    for i in range(1, cols): X = (i / cols * 2 - 1) * hw; m.box(X, 0, 0, .10, ys + .4, .16, pale, PLASTER)
    m.T = np.eye(4)
BLUE = [hx('#2f63d8'), hx('#4aa3ff'), hx('#7b4fe0'), hx('#ffd05a'), hx('#e8f2ff')]; FIRE = [hx('#ff7a2e'), hx('#ffc44a'), hx('#e2385a'), hx('#4aa3ff'), hx('#fff0c8')]; GREEN = [hx('#3fae6a'), hx('#9ed65a'), hx('#ffd05a'), hx('#2f8fb8'), hx('#eafff0')]
# ---------------------------------------------------------------- the plan: where columns stand, which vaults still hold
NAVE = [30., 23.5, 17.]; CHOIR = [-17., -23.5]; ARM = [17., 23.5]; W2 = 7.6; PIER = 8.6
SPOTS = [(s * W2, z) for z in NAVE + CHOIR for s in (-1, 1)] + [(s * x, t * W2) for x in ARM for s in (-1, 1) for t in (-1, 1)]
m = M(); column(m, 0, 0); print('column', out('sn_stem', m)); m = M(); column(m, 0, 0, 7.0, .62); [m.rock((.7, .4, .6), pale, RUIN, 40 + i, 1, .3, at=(q.uniform(-.4, .4), 7.0, q.uniform(-.4, .4))) for i in range(2)]; print('broken column', out('sn_stumpy', m)); m = M(); column(m, 0, 0, 13.5, 1.15, True); print('pier', out('sn_pier', m))
BROKEN = {(W2, 30.), (-23.5, W2), (23.5, -W2)}
# ---------------------------------------------------------------- floors and steps
m = M()
def slab(x0, x1, z0, z1, y=0.):
    nx, nz = max(1, int(round((x1 - x0) / 1.9))), max(1, int(round((z1 - z0) / 1.9)))
    for i in range(nx):
        for j in range(nz):
            a, b = x0 + (x1 - x0) * i / nx, x0 + (x1 - x0) * (i + 1) / nx; c, d = z0 + (z1 - z0) * j / nz, z0 + (z1 - z0) * (j + 1) / nz; g = .025; e = y + q.uniform(-.045, .03); t = q.uniform(-.018, .018, 4); m.quad([a + g, e + t[0], d - g], [b - g, e + t[1], d - g], [b - g, e + t[2], c + g], [a + g, e + t[3], c + g], pale * q.uniform(.80, 1.05), (PLASTER, COBBLE, PLASTER, FACE)[int(q.integers(4))])
    m.quad([x0, y - .09, z1], [x1, y - .09, z1], [x1, y - .09, z0], [x0, y - .09, z0], hx('#6f7a4e'), GRASS)
slab(-10.2, 10.2, 10.2, 34.); slab(-10.2, 10.2, -28., -10.2); slab(-27.5, -10.2, -10.2, 10.2); slab(10.2, 27.5, -10.2, 10.2); slab(-10.2, 10.2, -10.2, 10.2)
def skirt(P, n=5): # steps all round, down to the forest floor
    P = np.array(P, 'f8'); c = P.mean(0)
    for k in range(n):
        for i in range(len(P)):
            a, b = P[i], P[(i + 1) % len(P)]; t = (b - a) / np.linalg.norm(b - a); o = np.array([-t[1], t[0]]); pv = P[i - 1]; tp = (a - pv) / np.linalg.norm(a - pv); op = np.array([-tp[1], tp[0]]); nx_ = P[(i + 2) % len(P)]; tn = (nx_ - b) / np.linalg.norm(nx_ - b); on = np.array([-tn[1], tn[0]])
            f = lambda r: ((a + (o + op) * r if abs(t @ tp) < .5 else a + o * r), (b + (o + on) * r if abs(t @ tn) < .5 else b + o * r)); (a0, b0), (a1, b1) = f(k * .46), f((k + 1) * .46); y = -.02 - k * .24; g = pale * (.98 - .05 * k) * q.uniform(.92, 1.04)
            m.quad([a0[0], y - .24, a0[1]], [b0[0], y - .24, b0[1]], [b0[0], y, b0[1]], [a0[0], y, a0[1]], g * .9, RUIN); m.quad([a1[0], y - .24, a1[1]], [b1[0], y - .24, b1[1]], [b0[0], y - .24, b0[1]], [a0[0], y - .24, a0[1]], g, RUIN)
    k = n * .46
    for i in range(len(P)): a, b = P[i], P[(i + 1) % len(P)]; t = (b - a) / np.linalg.norm(b - a); o = np.array([-t[1], t[0]]) * k; m.quad([a[0] + o[0], -3.6, a[1] + o[1]], [b[0] + o[0], -3.6, b[1] + o[1]], [b[0] + o[0], -n * .24, b[1] + o[1]], [a[0] + o[0], -n * .24, a[1] + o[1]], pale * .8, RUIN)
CROSS = [(10.2, 34.), (10.2, 10.2), (27.5, 10.2), (27.5, -10.2), (10.2, -10.2), (10.2, -28.), (6.4, -33.), (-6.4, -33.), (-10.2, -28.), (-10.2, -10.2), (-27.5, -10.2), (-27.5, 10.2), (-10.2, 10.2), (-10.2, 34.)]
A_ = np.array(CROSS); area = .5 * np.sum(A_[:, 0] * np.roll(A_[:, 1], -1) - np.roll(A_[:, 0], -1) * A_[:, 1]); CROSS = CROSS if area < 0 else CROSS[::-1]; skirt(CROSS); m.put([[-10.2, 0, -28], [10.2, 0, -28], [6.4, 0, -33], [-6.4, 0, -33]], [[0, 1, 0]] * 4, pale * .92, RUIN, [0, 2, 1, 0, 3, 2])
print('floor', out('sn_floor', m))
# ---------------------------------------------------------------- the place of prayer: three round steps, a ring of gold, a cross of light stones in the middle
m = M()
for k, (r, y) in enumerate(((6.6, .20), (5.7, .42), (4.8, .64))): m.lathe([[r + .08, y - .24], [r + .10, y - .04], [r, y]], pale * (1 - .03 * k), PLASTER, 40, flat=True); m.lathe([[r, y], [r - 1.1 if k < 2 else .02, y]], pale * (.92 + .04 * k), PLASTER, 40)
for r, w in ((4.35, .10), (3.1, .07), (1.55, .06)): m.lathe([[r - w, .645], [r - w, .672], [r + w, .672], [r + w, .645]], gold, 26, 48)
for i in range(24): # rays between the rings: blue stone and white
    a = i / 24 * TAU; w = .16; d = lambda r, b: [sin(a + b) * r, .655, cos(a + b) * r]; m.quad(d(3.25, -w * .5), d(3.25, w * .5), d(4.15, w * .18), d(4.15, -w * .18), [hx('#4a78c8'), hx('#f2ead6')][i % 2], -1)
for w, l, z in ((.42, 2.5, 0.), (1.5, .42, -.42)): m.box(0, .648, z, w, .03, l, hx('#fff4da'), -1, glow=.55)
print('dais', out('sn_dais', m))
# ---------------------------------------------------------------- vaults and arches, one mesh for every arm
def web(m, P, R, r2, col, holes=0., th=.16): # the thin shell between two ribs, stone below, green above
    for i in range(len(P) - 1):
        if q.random() < holes: continue
        a, b, c, d = P[i], R[i], R[i + 1], P[i + 1]; m.quad(a, b, c, d, col * q.uniform(.85, 1.), PLASTER); up = np.array([0, th, 0]); m.quad(np.array(b) + up, np.array(a) + up, np.array(d) + up, np.array(c) + up, mossy, PLASTER)
def bay(m, x0, x1, z0, z1, alongz, whole, holes=.1, top=HA): # four columns, the arches over them, the vault if it still stands
    c = [(x0, z0), (x1, z0), (x1, z1), (x0, z1)]; P3 = [np.array([x, H0 + .5, z]) for x, z in c]; ctr = np.array([(x0 + x1) / 2, top + .55, (z0 + z1) / 2]); S = []
    for i in range(4):
        a, b = P3[i], P3[(i + 1) % 4]; span = np.linalg.norm(a - b); across = (abs(a[0] - b[0]) > .1) == alongz; tp = top if across else H0 + .5 + (top - H0) * .82; A, B = arch(a, b, tp); S.append((A, B))
        if i == 0 or not across or whole > 1: rib(m, A, .26 if across else .20); rib(m, B, .26 if across else .20)
    if whole:
        for i in range(4): # ribs to the crown, and shells between them
            a = P3[i]; n = 9; u = np.linspace(0, 1, n) ** .92; D_ = a * (1 - u)[:, None] + ctr * u[:, None]; D_[:, 1] = a[1] + (ctr[1] - a[1]) * (sin(u * TAU / 4) ** .80); rib(m, D_, .17); web(m, D_, S[i][0], 0, pale, holes); web(m, S[(i - 1) % 4][1], D_, 0, pale, holes)
        m.lathe([[.62, ctr[1] - .5], [.5, ctr[1] - .75], [.2, ctr[1] - 1.0], [.02, ctr[1] - 1.05]], gold, 26, 10, ctr[0], ctr[2])
def tracery(m, a, b, y0, top): # a screen of stone in the side arch: two lights and a flower
    a, b = np.array(a, 'f8'), np.array(b, 'f8'); c = (a + b) / 2; t = (b - a) / np.linalg.norm(b - a); w = np.linalg.norm(b - a) / 2 - .9; f = lambda u, y: [c[0] + t[0] * u, y, c[2] + t[2] * u]
    for u in (-w, 0, w): m.tube([[*f(u, y0), .13], [*f(u, y0 + 5.6), .11]], warm, PLASTER, 5, False)
    for s in (-1, 1): L = arch(f(s * w * .02 + 0, y0 + 5.6), f(s * w, y0 + 5.6), y0 + 7.6, 6); rib(m, L[0], .10, PLASTER, warm, 5); rib(m, L[1], .10, PLASTER, warm, 5)
    k = np.arange(17) / 16 * TAU; m.tube([[*f(sin(z) * w * .42, y0 + 8.1 + cos(z) * w * .42), .10] for z in k], warm, PLASTER, 5, False)
    for i in range(6): z = i / 6 * TAU; m.tube([[*f(sin(z) * w * .06, y0 + 8.1 + cos(z) * w * .06), .06], [*f(sin(z) * w * .42, y0 + 8.1 + cos(z) * w * .42), .06]], warm, PLASTER, 4, False)
Z = NAVE + [PIER]; m = M()
for i in range(3): bay(m, -W2, W2, Z[i + 1], Z[i], True, [0, 2, 1][i], [.4, .30, .16][i])
for i in range(3):
    for s in (-1, 1): 
        if (i, s) != (0, 1): tracery(m, (s * W2, 0, Z[i + 1]), (s * W2, 0, Z[i]), .3, 0)
A, B = arch((-W2, H0 + .5, 30.), (W2, H0 + .5, 30.), HA + 1.2, 11); rib(m, A, .42); rib(m, B[:8], .42); leafring(m, *((A[-1]) + [0, .2, 0]), .2, 6, 1.1)
drape(m, 40, 11.8, (2.0, 6.5), keep=lambda p: p[2] > 8.8); [m.crown(q.uniform(-7, 7), HA + .9, q.uniform(9, 24), 2.3, 1.0, 9, k * 7, 2.1, tint=(.62, .86, .50)) for k in range(7)]; print('nave', out('sn_nave', m))
m = M(); Z = [-PIER] + CHOIR
for i in range(2): bay(m, -W2, W2, Z[i + 1], Z[i], True, 2 if i else 1, .12 + .12 * i)
for i in range(2):
    for s in (-1, 1): tracery(m, (s * W2, 0, Z[i + 1]), (s * W2, 0, Z[i]), .3, 0)
# the round end of the choir: five tall windows, over them a half dome of ribs
C0 = np.array([0, 0, -23.5]); ap = [np.array([sin(a) * 8.2, 0, -23.5 - cos(a) * 8.6]) for a in np.linspace(-1.28, 1.28, 6)]; key = np.array([0, HA + .9, -23.2])
for i, p in enumerate(ap): m.tube([[p[0], -1.4, p[2], .52], [p[0], .5, p[2], .40], [p[0], H0 + .5, p[2], .34]], pale, PLASTER, 8, False); leafring(m, p[0], H0 - .2, p[2], .34, 6, .9); u = np.linspace(0, 1, 9); R = p * (1 - u)[:, None] + key * u[:, None]; R[:, 1] = H0 + .5 + (key[1] - H0 - .5) * sin(u * TAU / 4) ** .8; rib(m, R, .19)
for i in range(5):
    p, r = ap[i], ap[i + 1]; c = (p + r) / 2; d = r - p; ry = np.arctan2(-d[2], d[0]); L = np.linalg.norm(d); window(m, c[0], c[2], ry, L - 1.05, 9.6 if i != 2 else 11.2, 1.5, [BLUE, GREEN, FIRE, GREEN, BLUE][i], 5 + i); m.box(c[0], -1.4, c[2], L - .4, 2.6, .62, pale * .95, PLASTER, ry=ry)
    u = np.linspace(0, 1, 9); f = lambda z: np.column_stack([z[0] * (1 - u) + key[0] * u, H0 + .5 + (key[1] - H0 - .5) * sin(u * TAU / 4) ** .8, z[2] * (1 - u) + key[2] * u]); web(m, f(p), f(r), 0, pale, .22)
# the table of stone, and the cross that is taller than three men
m.box(0, 0, -27.2, 9.0, .30, 5.2, pale, PLASTER); m.box(0, .30, -27.4, 7.2, .28, 3.8, pale * .97, PLASTER); m.box(0, .58, -27.0, 3.4, .92, 1.15, pale, PLASTER); m.box(0, 1.50, -27.0, 3.9, .16, 1.45, pale * 1.05, PLASTER); m.box(0, 1.665, -27.0, 1.5, .015, 1.47, hx('#f4ecd8'), 28)
m.box(0, .58, -29.0, 1.5, .7, 1.1, pale, PLASTER, taper=.8); m.box(0, 1.28, -29.0, .52, 5.6, .40, warm * 1.05, PLASTER); m.box(0, 4.75, -29.0, 3.0, .50, .40, warm * 1.05, PLASTER); m.box(0, 1.28, -28.785, .20, 5.5, .02, gold, 26); m.box(0, 4.90, -28.785, 2.8, .20, .02, gold, 26)
for x in (-3.0, 3.0): m.lathe([[.34, .58], [.20, .68], [.09, .9], [.075, 1.9], [.20, 2.0], [.22, 2.08]], gold, 26, 10, x, -27.6); [m.tube([[x + sin(a) * .1, 2.08, -27.6 + cos(a) * .1, .045], [x + sin(a) * .1, 2.42 + .08 * j, -27.6 + cos(a) * .1, .04]], hx('#fff6df'), -1, 6) or m.lathe([[.03, 2.42 + .08 * j], [.05, 2.50 + .08 * j], [.0, 2.68 + .08 * j]], hx('#ffc35a'), LIT, 6, x + sin(a) * .1, -27.6 + cos(a) * .1, glow=1.) for j, a in enumerate((0, 2.1, 4.2))]
drape(m, 24, 11.8, (1.5, 4.5), keep=lambda p: p[2] < -8.8); print('choir', out('sn_choir', m))
for s, nm in ((-1, 'sn_west'), (1, 'sn_east')):
    m = M(); X = [s * PIER] + [s * a for a in ARM]
    for i in range(2): a, b = sorted((X[i], X[i + 1])); bay(m, a, b, -W2, W2, False, (2 if i else 1) if s > 0 else (0 if i else 1), [.18, .34][i] if s > 0 else .30)
    for i in range(2):
        for t in (-1, 1): 
            if not (s < 0 and i == 1 and t > 0): tracery(m, (X[i], 0, t * W2), (X[i + 1], 0, t * W2), .3, 0)
    xe = s * 26.4; [window(m, xe, z, s * TAU / 4, 3.4, 9.4 if z else 11.4, 1.5, FIRE if s > 0 else BLUE, 30 + int(z) + s) for z in ((-5., 0., 5.) if s > 0 else (-5., 0.))]; [m.box(xe, -1.4, z, .62, 2.6, 4.7, pale * .95, PLASTER) for z in ((-5., 0., 5.) if s > 0 else (-5., 0.))]; [m.tube([[xe, -1.4, z, .5], [xe, 11.8, z, .36], [xe, 13.4, z, .10]], pale, PLASTER, 8, False) for z in ((-7.6, -2.5, 2.5, 7.6) if s > 0 else (-7.6, -2.5, 2.5))]
    drape(m, 24, 11.8, (2, 6), keep=lambda p: p[0] * s > 8.9); [m.crown(s * q.uniform(10, 23), HA + .7, q.uniform(-6, 6), 2.2, 1.0, 8, 90 + k * 5 + s, 2.0, tint=(.60, .84, .48)) for k in range(4)]; print(nm, out(nm, m))
# ---------------------------------------------------------------- over the crossing: a crown of ribs with an open eye
m = M(); eye, ye = 4.6, 25.5; k = np.arange(33) / 32 * TAU; m.tube([[sin(a) * eye, ye, cos(a) * eye, .38] for a in k], pale, PLASTER, 8, False); m.tube([[sin(a) * eye, ye + .42, cos(a) * eye, .16] for a in k], gold, 26, 6, False)
F4 = [(s * PIER, t * PIER) for s, t in ((1, 1), (1, -1), (-1, -1), (-1, 1))]
for i, (x, z) in enumerate(F4):
    a0 = np.arctan2(x, z)
    for o in (-.52, -.18, .18, .52): p = np.array([x, 14., z]); e = np.array([sin(a0 + o * 1.35) * eye, ye, cos(a0 + o * 1.35) * eye]); u = np.linspace(0, 1, 9); R = p * (1 - u)[:, None] + e * u[:, None]; R[:, 1] = 14. + (ye - 14.) * sin(u * TAU / 4) ** .85; rib(m, R, .22)
    A, B = arch((x, 14., z), (F4[(i + 1) % 4][0], 14., F4[(i + 1) % 4][1]), 22.4, 11); rib(m, A, .40); rib(m, B, .40)
    y = 23.2; b = (np.array(F4[i]) + np.array(F4[(i + 1) % 4])) / 2; e = b / np.linalg.norm(b); u = np.linspace(0, 1, 6); P = np.column_stack([b[0] * (1 - u) + e[0] * eye * u, 22.4 + (ye - 22.4) * sin(u * TAU / 4), b[1] * (1 - u) + e[1] * eye * u]); rib(m, P, .24)
[hang(m, (sin(a) * eye, ye - .2, cos(a) * eye), q.uniform(2.5, 9), q.uniform(.7, 1.3)) for a in np.arange(17) / 17 * TAU]; [m.crown(sin(a) * 7.4, ye - 1.4, cos(a) * 7.4, 1.9, .9, 8, 300 + int(a * 10), 1.9, tint=(.62, .86, .50)) for a in (.8, 2.3, 3.0, 4.0, 5.5)]; print('crown', out('sn_crown', m))
# ---------------------------------------------------------------- the forest that holds it: three old trees that grew through the walls, roots, ferns, fallen stones
m = M()
def giant(x, z, h, r, lean, k): # its trunk is as wide as a room
    T = [[x, -2.5, z, r * 2.1], [x, .2, z, r * 1.45], [x + lean[0] * .15, h * .22, z + lean[1] * .15, r], [x + lean[0] * .45, h * .5, z + lean[1] * .45, r * .82], [x + lean[0], h * .82, z + lean[1], r * .55]]; m.tube(T, root * 1.05, BARK, 12, False); g = np.random.default_rng(k)
    for i in range(9): a = i * 2.399 + k; L = g.uniform(3.2, 7.5); m.tube([[x + sin(a) * r * .6, 2.4 + g.random() * 1.6, z + cos(a) * r * .6, r * .5], [x + sin(a) * r * 1.6, .7, z + cos(a) * r * 1.6, r * .36], [x + sin(a + .2) * (r + L * .55), .05, z + cos(a + .2) * (r + L * .55), r * .24], [x + sin(a + .35) * (r + L), -.45, z + cos(a + .35) * (r + L), .10]], root, BARK, 7, False)
    top = np.array([x + lean[0], h * .82, z + lean[1]])
    for i in range(6): a = i * TAU / 6 + k; e = top + [sin(a) * 6.4, h * g.uniform(.05, .20), cos(a) * 6.4]; m.tube([[*(top - [0, h * .12, 0]), r * .42], [*((top + e) / 2 + [0, 1.0, 0]), r * .26], [*e, .14]], root, BARK, 6, False); m.crown(*e, 4.4, 2.7, 13, k * 10 + i, 4.2, tint=(.60, .82, .48)); hang(m, e - [0, 2.0, 0], g.uniform(3, 7), 1.3)
    m.crown(top[0], h * 1.06, top[2], 5.8, 3.4, 18, k * 99, 4.6, tint=(.66, .88, .50)); climb(m, x + lean[0] * .1, z + lean[1] * .1, r * 1.12, h * .42, 9)
giant(-24.5, 13.5, 29., 1.75, (2.5, -3.0), 3); giant(15.5, 26.5, 26., 1.45, (-2.0, -2.6), 5); giant(13.8, -24.0, 31., 1.6, (-1.8, 2.5), 8)
for pts, a, b in (([(-23, .4, 12), (-19, .8, 8.6), (-14, .35, 7.4), (-10.4, 1.4, 9.2), (-8.8, 4.5, 9.8), (-7.6, 8.5, 8.9), (-8.4, 12.6, 7.8)], .62, .20), ([(-23, .3, 12), (-20, .5, 5.5), (-15, .25, 2.5), (-9.2, .2, 3.4), (-6.9, .15, 1.2)], .50, .12), ([(14.6, .5, 25), (10.5, 1.2, 23.8), (8.8, 3.8, 23.2), (8.0, 8.0, 24.2), (7.0, 11.6, 23.0)], .52, .16), ([(14.6, .4, 25), (10, .5, 20), (5.2, .22, 17.5), (.6, .15, 19.2), (-3.6, .12, 17.2)], .46, .10), ([(13, .5, -22.6), (9.6, 1.4, -17.6), (7.8, 5.0, -16.4), (8.6, 9.6, -17.4), (6.2, 13.8, -15.0), (1.5, 16.8, -14.2)], .56, .14), ([(13, .4, -22.6), (8.6, .4, -20), (4.6, .2, -21.6), (.8, .15, -20.2)], .40, .10), ([(13, .4, -22.6), (12.5, .6, -13), (13.8, .4, -6.2), (11.2, .25, -1.8), (8.0, .2, -3.6)], .5, .12)): rootway(m, pts, a, b)
print('giants', out('sn_wood', m)); m = M()
for x, z in SPOTS: ferns(m, x, z, 1.35, 6); climb(m, x, z, .80, q.uniform(4.5, 6.8) if (x, z) in BROKEN else q.uniform(5., 11.), 7); ivy_on(m, x, z, .80, .3, 2.6, 7, .55)
for x, z in F4: ferns(m, x, z, 2.5, 11, 0, 1.15); climb(m, x, z, 1.48, 13.5, 13); ivy_on(m, x, z, 1.45, .3, 3.5, 12, .7)
for _ in range(60): # along the edges and in the cracks
    s = q.choice([-1, 1]); a = q.integers(3); x, z = ((s * q.uniform(8.8, 10.), q.uniform(11, 33)), (s * q.uniform(8.8, 10.), q.uniform(-27, -11)), (s * q.uniform(11, 26.5), q.choice([-1, 1]) * q.uniform(8.9, 10.)))[a]; ferns(m, x, z, 0, 1, 0, q.uniform(.6, 1.1))
for i in range(64): # what fell
    s = q.choice([-1, 1]); a = q.integers(3); x, z = ((q.uniform(-7, 7), q.uniform(22, 33)), (s * q.uniform(11, 25), s * q.uniform(-8, 9)), (s * q.uniform(8.5, 11), q.uniform(-26, 30)))[a]; w = q.uniform(.14, .42)
    if np.hypot(x, z) < 8.5 or abs(x) < 2.6 and z > 8: continue
    m.rock((w * 1.3, w * .8, w), pale * q.uniform(.8, 1.), RUIN, i, 1, .30, at=(x, -.05, z), sink=.3)
for x, z, a in ((4.6, 27.2, .5), (-17.5, 4.4, 1.9)): # drums of the broken columns
    for k in range(3): c, s = cos(a), sin(a); X, Z_ = x + s * k * 2.25, z + c * k * 2.25; m.tube([[X - s, .62, Z_ - c, .62], [X + s * .95, .60, Z_ + c * .95, .60]], pale, RUIN, 12, True)
print('growth', out('sn_growth', m))
# ---------------------------------------------------------------- what stops his feet: simple shapes
m = M(); w = np.ones(3); B_ = lambda x0, x1, y0, y1, z0, z1: m.box((x0 + x1) / 2, y0, (z0 + z1) / 2, x1 - x0, y1 - y0, z1 - z0, w)
B_(-10.2, 10.2, -3, 0, -33, 34); B_(-27.5, -10.2, -3, 0, -10.2, 10.2); B_(10.2, 27.5, -3, 0, -10.2, 10.2)
def ramp(P, d=2.3, h=1.2):
    for i in range(len(P)): a, b = np.array(P[i], 'f8'), np.array(P[(i + 1) % len(P)], 'f8'); t = (b - a) / np.linalg.norm(b - a); o = np.array([-t[1], t[0]]) * d; e = t * 0; m.quad([a[0] + o[0] - e[0], -h, a[1] + o[1]], [b[0] + o[0], -h, b[1] + o[1]], [b[0], 0, b[1]], [a[0], 0, a[1]], w); o2 = np.array([-((np.array(P[i - 1]) - a) / np.linalg.norm(np.array(P[i - 1]) - a))[1], ((np.array(P[i - 1]) - a) / np.linalg.norm(np.array(P[i - 1]) - a))[0]]) * -d; m.tri([a[0] + o2[0], -h, a[1] + o2[1]], [a[0] + o[0], -h, a[1] + o[1]], [a[0], 0, a[1]], w)
    for i in range(len(P)): a, b = np.array(P[i], 'f8'), np.array(P[(i + 1) % len(P)], 'f8'); t = (b - a) / np.linalg.norm(b - a); o = np.array([-t[1], t[0]]) * d; o3 = o * 2.6; m.quad([a[0] + o3[0], -h * 2.6, a[1] + o3[1]], [b[0] + o3[0], -h * 2.6, b[1] + o3[1]], [b[0] + o[0], -h, b[1] + o[1]], [a[0] + o[0], -h, a[1] + o[1]], w)
ramp(CROSS); m.lathe([[7.3, 0], [4.8, .64], [.01, .64]], w, -1, 24); P_ = lambda x, z, r, h: m.lathe([[r, -.5], [r, h]], w, -1, 8, x, z)
for x, z in SPOTS: P_(x, z, 1.15, 7. if (x, z) in BROKEN else 11.)
for x, z in F4: P_(x, z, 2.0, 14.)
for p in ap: P_(p[0], p[2], .5, 11)
for i in range(5): p, r = ap[i], ap[i + 1]; c = (p + r) / 2; d = r - p; m.box(c[0], -.5, c[2], np.linalg.norm(d), 11, .5, w, ry=np.arctan2(-d[2], d[0]))
B_(26.1, 26.7, -.5, 12, -7.8, 7.8); B_(-26.7, -26.1, -.5, 12, -7.8, 2.6); B_(-4.5, 4.5, 0, .30, -29.8, -24.6); B_(-3.6, 3.6, .3, .58, -29.3, -25.5); B_(-1.95, 1.95, .5, 1.66, -27.7, -26.3); B_(-.8, .8, .5, 7, -29.6, -28.4)
P_(-24.5, 13.5, 2.4, 14); P_(15.5, 26.5, 2.0, 12); P_(13.8, -24., 2.2, 14); print('stops', out('sn_stop', m))
json.dump(dict(cols=[[x, z, int((x, z) in BROKEN)] for x, z in SPOTS], piers=F4, eye=[eye, ye], altar=-27.2, stat=stat), open(D + '/sanct.json', 'w')); G.save(D + '/sanct.glb'); print('triangles once', sum(stat.values()), 'shown', sum(v for k, v in stat.items() if k not in ('sn_stop', 'sn_stem', 'sn_stumpy', 'sn_pier')) + stat['sn_stem'] * (len(SPOTS) - 3) + stat['sn_stumpy'] * 3 + stat['sn_pier'] * 4)

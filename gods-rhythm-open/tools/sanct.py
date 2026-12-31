"""The sanctuary in the heart of the Whispering Woods. sanct.py <things folder> -> things/sanct.glb, things/sanct.json
A vast bowl of stone steps, open towards the path, as the old theatres of Greece are built: two tiers with a walk between them, stairs like rays, a gate on either hand,
and in the middle, on the round floor, the place of prayer. On its rim stands a crown of stone trees, in the axis a choir of coloured glass. The forest has taken it back.
Everything hangs on the numbers of PLAN.  x right, z towards the path, floor at y = 0; tools/site.py shapes the hill it lies in with the same numbers"""
import sys, json; D = sys.argv[1]; _s = open(__file__.replace('sanct.py', 'kit.py')).read().split('# ---------------------------------------------------------------- trees')[0]; exec(_s)
G = Glb(); CRY, LIT = 29, 22; q = np.random.default_rng(12); stat = {}
pale, warm, shade, gold = hx('#fbf6ea') * 1.12, hx('#f3e8d0') * 1.10, hx('#c9c5ba'), hx('#e8b64c'); mossy = hx('#a9b48a'); root = hx('#8d7358')
H0, HA = 10.5, 17.6        # where the ribs leave the column, how high the arches of the nave rise
_blade = M.blade
def blade_(s, a, b, c, d, *k, **w): f = lambda p: s.T[:3, :3] @ np.asarray(p, 'f8') + s.T[:3, 3]; return _blade(s, f(a), f(b), f(c), f(d), *k, **w)   # leaves stand where the thing they grow on stands
M.blade = blade_
def vnoise(P, f, k): # soft noise in space, 0..1
    p = np.asarray(P, 'f8') * f + k * 7.31; i = np.floor(p).astype('i8'); t = p - i; t = t * t * (3 - 2 * t); h = lambda a, b, c: (np.sin(a * 127.1 + b * 311.7 + c * 74.7) * 43758.5453) % 1.; o = 0
    for a in (0, 1):
        for b in (0, 1):
            for c in (0, 1): o = o + h(i[:, 0] + a, i[:, 1] + b, i[:, 2] + c) * (t[:, 0] if a else 1 - t[:, 0]) * (t[:, 1] if b else 1 - t[:, 1]) * (t[:, 2] if c else 1 - t[:, 2])
    return o
def grown(P): p = np.asarray(P, 'f8').reshape(-1, 3); a = np.abs(np.arctan2(p[:, 0], -p[:, 2])); return np.clip((vnoise(p, .085, 1) * .55 + vnoise(p, .27, 2) * .30 + vnoise(p, 1.1, 3) * .15 + .10 * np.clip((a - 1.2) / .7, 0, 1) - .43) / .20, 0, 1)   # where the forest has taken the stone: broad patches that run over many blocks
def out(n, m, tint=1.):
    r = M.prims(m)
    if m.P and n not in ('sn_earth', 'sn_wood', 'sn_stop', 'sn_stem', 'sn_stumpy'): # moss and rain run over the joints, they do not stop at the edge of a block
        x = r[0]; L = np.concatenate(m.L); k = grown(x['p']) * np.isin(L, (PLASTER, FACE, RUIN)); c = np.array(x['c'], 'f8'); up = np.clip(x['n'][:, 1], 0, 1)[:, None]; k = k[:, None] * dict(sn_seats=.92, sn_floor=.72, sn_dais=.42, sn_choir=.40).get(n, .58); w = vnoise(np.asarray(x['p']) * [1, .18, 1], .9, 5)[:, None] * np.isin(L, (PLASTER, FACE, RUIN))[:, None]
        c[:, :3] *= (1 - k * .85) + k * .85 * (np.array([.36, .50, .24]) * up + np.array([.52, .60, .38]) * (1 - up)); c[:, :3] *= 1 - .22 * w * (1 - up); x['c'] = c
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
    for i in range(k): u = p - [0, st * i - .15, 0]; v = p - [0, st * (i + 1.75), 0]; f = 1 - .45 * i / k; c = np.array([.40, .54, .27]) * g * (1.05 - .25 * i / k); strand(m, u, v, w * f, t, c, .06 + .5 * i / k, .06 + .5 * (i + 1) / k); (i % 2 == 0) and strand(m, u - [0, .3, 0], v + [0, .2, 0], w * f * .8, [-t[2], 0, t[0]], c * .85, .06 + .5 * i / k, .06 + .5 * (i + 1) / k)
def drape(m, n, y0, L, w=(.7, 1.3), keep=lambda p: True): # hangs n of them where there is something to hang from
    P = [p for p in ON if p[1] > y0 and keep(p)]
    for i in q.permutation(len(P))[:n]: hang(m, P[i] - [0, .1, 0], q.uniform(*L), q.uniform(*w))
def climb(m, x, z, r, y1, n): # ivy that runs up a column
    for i in range(n):
        a = i / n * TAU + q.uniform(-.3, .3); top = y1 * q.uniform(.35, 1.); y = 0.; o = np.array([sin(a), 0, cos(a)]); g = q.uniform(.7, 1.05)
        while y < top: h = q.uniform(1.3, 1.9); a += q.uniform(-.16, .16); o = np.array([sin(a), 0, cos(a)]); t = np.array([cos(a), 0, -sin(a)]); c = np.array([x, 0, z]) + o * (r + .10); w = .95 * (1 - .5 * y / y1); m.blade(c - t * w * .5 + [0, y - .2, 0], c + t * w * .5 + [0, y - .2, 0], c + t * w * .45 + [0, y + h, 0], c - t * w * .45 + [0, y + h, 0], 14, o * .8 + [0, .5, 0], np.array([.38, .52, .27]) * g, (0, 0, .03, .03)); y += h * .8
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
# ---------------------------------------------------------------- PLAN
FAN = np.radians(113.)                       # how far the steps reach round, to either side of the axis (0 looks away from the path)
R1, D1, H1, N1 = 13.4, .86, .40, 28          # lower tier: where it begins, how deep and high a step is, how many
R2, WALL = R1 + D1 * N1 + 2.5, 1.45; Y1 = H1 * N1; D2, H2, N2 = .86, .46, 16; Y2 = Y1 + WALL + H2 * N2; R3 = R2 + D2 * N2; RIM = R3 + 4.4   # upper tier, and the terrace on the rim
def pt(r, a, y): return np.array([sin(a) * r, y, -cos(a) * r])      # a = 0: the axis
def prof(r): # how high the steps are at this distance
    if r < R1: return 0.
    if r < R2 - 2.5: return H1 * (int((r - R1) / D1) + 1)
    if r < R2: return Y1
    return Y1 + WALL + H2 * (int((r - R2) / D2) + 1) if r < R3 else Y2
STAIRS1 = np.linspace(-FAN + .035, FAN - .035, 13); STAIRS2 = np.linspace(-FAN + .02, FAN - .02, 23)
# ---------------------------------------------------------------- the round floor
m = M(); m.lathe([[R1 + .34, -.62], [R1 + .30, -.02], [12.95, -.02]], pale * .95, PLASTER, 72, flat=True); m.lathe([[12.95, -.02], [12.95, -.34], [11.55, -.34], [11.55, .0]], hx('#8fa6a0'), RUIN, 64); m.lathe([[11.55, .0], [10.75, .02]], pale * 1.02, PLASTER, 64, flat=True)
for ring, (a, b) in enumerate(((6.3, 7.8), (7.8, 9.3), (9.3, 10.75))): # flagstones laid in rings, no two alike
    n = [26, 32, 38][ring]
    for j in range(n):
        g = .03 / b; t0, t1 = (j + .5 * (ring % 2)) / n * TAU + g, (j + 1 + .5 * (ring % 2)) / n * TAU - g; e = q.uniform(-.035, .02); f = lambda r, t: [sin(t) * r, e + q.uniform(-.012, .012), cos(t) * r]; m.quad(f(b - .03, t0), f(b - .03, t1), f(a + .02, t1), f(a + .02, t0), pale * q.uniform(.80, 1.06), PLASTER)
m.lathe([[10.8, -.07], [.01, -.07]], hx('#6f7a4e'), GRASS, 40)
m.box(0, -.74, 15.2, 8.6, .60, 7.2, hx('#6f7a4e'), GRASS)
for z0 in np.arange(11., 47., 2.1): # the way in, between the gates, out to the forest
    for k in range(5): x = (k - 2) * 1.62 + q.uniform(-.12, .12); w = .5 * (1 if z0 < 40 else 1.); y = -.02 - max(0, z0 - 40) * .035; k_ = q.uniform(-.05, .05); m.box(x, y - .3 + q.uniform(-.03, .02), z0 + 1. + q.uniform(-.1, .1), 1.5, .3, 1.94, pale * q.uniform(.78, 1.02), PLASTER, k_) if q.random() > .05 + max(0, z0 - 34) * .02 else 0
print('floor', out('sn_floor', m))
# ---------------------------------------------------------------- the place of prayer: three round steps, a ring of gold, a cross of light stones in the middle
m = M()
for k, (r, y) in enumerate(((6.6, .20), (5.7, .42), (4.8, .64))): m.lathe([[r + .08, y - .24], [r + .10, y - .04], [r, y]], pale * (1 - .03 * k), PLASTER, 40, flat=True); m.lathe([[r, y], [r - 1.1 if k < 2 else .02, y]], pale * (.92 + .04 * k), PLASTER, 40)
for r, w in ((4.35, .10), (3.1, .07), (1.55, .06)): m.lathe([[r - w, .645], [r - w, .672], [r + w, .672], [r + w, .645]], gold, 26, 48)
for i in range(24): # rays between the rings: blue stone and white
    a = i / 24 * TAU; w = .16; d = lambda r, b: [sin(a + b) * r, .655, cos(a + b) * r]; m.quad(d(3.25, -w * .5), d(3.25, w * .5), d(4.15, w * .18), d(4.15, -w * .18), [hx('#4a78c8'), hx('#f2ead6')][i % 2], -1)
for w, l, z in ((.42, 2.5, 0.), (1.5, .42, -.42)): m.box(0, .648, z, w, .03, l, hx('#fff4da'), -1, glow=.55)
print('dais', out('sn_dais', m))
# ---------------------------------------------------------------- the steps: every block a stone of its own
m = M(); back = M()
def tier(r0, d, h, n, y0, stairs, sw, big):
    for i in range(n):
        r, y = r0 + d * i, y0 + h * (i + 1); a = -FAN; k = 0; near = lambda a: np.min(np.abs(stairs - a)) * r < sw / 2 + .02; L = r * FAN * 2; nb = max(8, int(L / q.uniform(1.75, 2.0))); e = np.linspace(-FAN, FAN, nb + 1); e[1:-1] += q.uniform(-.10, .10, nb - 1) * (e[1] - e[0]); mid = (e[:-1] + e[1:]) / 2; free = np.array([not any(abs(s - c) * r < 1.6 for s in stairs) for c in mid]); gone = (q.random(nb) < .035 + .05 * (np.abs(mid) > 1.2)) & free; sunk = (q.random(nb) < .09) & free & ~gone; low = lambda j: j < 0 or j >= nb or gone[j] or sunk[j]
        for j in range(nb):
            t0, t1 = e[j] + .006 / r, e[j + 1] - .006 / r; c = (t0 + t1) / 2; lost = gone[j]; col = pale * q.uniform(.86, 1.03) * np.array([1., q.uniform(.98, 1.01), q.uniform(.95, 1.02)]); lay = PLASTER
            if lost: back.quad(pt(r, t0, y - h - .02), pt(r, t1, y - h - .02), pt(r + d, t1, y - h * .7), pt(r + d, t0, y - h * .7), hx('#6b7a48'), GRASS); continue
            dy = q.uniform(-.006, .006) + (q.uniform(-.09, -.05) if sunk[j] else 0); tl = q.uniform(-.006, .006, 2); o = q.uniform(-.03, .03); Y = [y + dy + tl[0], y + dy + tl[1]]; lip = .11; rf = r + o; rb = r + d + .03
            A0, A1, B1, B0 = pt(rf + .03, t0, Y[0]), pt(rf + .03, t1, Y[1]), pt(rb, t1, Y[1] + .01), pt(rb, t0, Y[0] + .01); F0, F1 = pt(rf, t0, Y[0] - .035), pt(rf, t1, Y[1] - .035); G0, G1 = pt(rf + .015, t0, Y[0] - lip - .02), pt(rf + .015, t1, Y[1] - lip - .02); K0, K1 = pt(rf + .10, t0, y - h - .03), pt(rf + .10, t1, y - h - .03); dk = col * .94
            m.quad(A0, A1, B1, B0, col, lay); m.quad(F0, F1, A1, A0, col * 1.10, lay); m.quad(G0, G1, F1, F0, col * .98, lay); m.quad(K0, K1, G1, G0, dk, lay)
            for t, y_, ed in ((t0, Y[0], low(j - 1)), (t1, Y[1], low(j + 1))): (m.quad(*([pt(rf + .1, t, y - h - .03), pt(rb, t, y - h - .03), pt(rb, t, y_), pt(rf, t, y_)][::1 if t == t0 else -1]), dk, lay) if ed else 0)
        for s in stairs: # two half steps for every seat
            w = sw / 2 / r; s = np.clip(s, -FAN + w, FAN - w)
            for z in (0, 1): rr = r + d * .5 * z - .02 - (.40 if not z else 0) * 0; yy = y - h * (.5 if z == 0 else 0.) + .045; c = pale * q.uniform(.88, 1.08); rr = r - d * .5 + d * .5 * z; p = [pt(rr, s - w, yy), pt(rr, s + w, yy), pt(rr + d * .5 + .02, s + w, yy), pt(rr + d * .5 + .02, s - w, yy)]; m.quad(*p, c, PLASTER); m.quad(p[0] - [0, h * .5 + .03, 0], p[1] - [0, h * .5 + .03, 0], p[1], p[0], c * .92, PLASTER); m.quad(p[1] - [0, h * .5 + .03, 0], p[2] - [0, h * .5 + .03, 0], p[2], p[1], c * .88, PLASTER); m.quad(p[3] - [0, h * .5 + .03, 0], p[0] - [0, h * .5 + .03, 0], p[0], p[3], c * .88, PLASTER)
tier(R1, D1, H1, N1, 0., STAIRS1, .95, 0); tier(R2, D2, H2, N2, Y1 + WALL, STAIRS2, .95, 1)
def ringwall(r, y0, y1, n, a0, a1, col, cap=.0, inward=True, holes=()): # a wall of great blocks along a curve
    e = np.linspace(a0, a1, n + 1)
    for j in range(n):
        if any(abs((e[j] + e[j + 1]) / 2 - s) * r < .62 for s in holes): continue
        rows = max(1, int(round((y1 - y0) / .72)))
        for k in range(rows): u, v = y0 + (y1 - y0) * k / rows, y0 + (y1 - y0) * (k + 1) / rows; o = q.uniform(-.03, .03); g = .012 / r; P = [pt(r + o, e[j] + g, u), pt(r + o, e[j + 1] - g, u), pt(r + o, e[j + 1] - g, v - .015), pt(r + o, e[j] + g, v - .015)]; m.quad(*(P if inward else P[::-1]), col * q.uniform(.86, 1.04), PLASTER)
        if cap: s = -1 if inward else 1; m.quad(pt(r + s * .10, e[j], y1), pt(r + s * .10, e[j + 1], y1), pt(r + s * .10, e[j + 1], y1 + .16), pt(r + s * .10, e[j], y1 + .16), col * 1.08, PLASTER); m.quad(pt(r + s * .10, e[j], y1 + .16), pt(r + s * .10, e[j + 1], y1 + .16), pt(r - s * cap, e[j + 1], y1 + .16), pt(r - s * cap, e[j], y1 + .16), col, PLASTER)
def floorring(r0, r1, y, n, col): 
    e = np.linspace(-FAN, FAN, n + 1)
    for j in range(n): g = .015 / r0; P = [pt(r0, e[j] + g, y + q.uniform(-.02, .01)), pt(r0, e[j + 1] - g, y + q.uniform(-.02, .01)), pt(r1, e[j + 1] - g, y + q.uniform(-.02, .01)), pt(r1, e[j] + g, y + q.uniform(-.02, .01))]; m.quad(*P, col * q.uniform(.80, 1.04), PLASTER)
floorring(R2 - 2.5, R2 - 1.25, Y1 + .02, 90, pale); floorring(R2 - 1.25, R2 + .1, Y1 + .02, 84, pale); ringwall(R2 - .02, Y1, Y1 + WALL - .1, 96, -FAN, FAN, pale, .12, True, STAIRS2)
for s in STAIRS2: # small stairs through that wall
    for z in range(4): w = .5 / R2; r = R2 - .9 + z * .28; y = Y1 + WALL * (z + 1) / 4; p = [pt(r, s - w, y), pt(r, s + w, y), pt(r + .32, s + w, y), pt(r + .32, s - w, y)]; m.quad(*p, pale * 1.02, PLASTER); m.quad(p[0] - [0, WALL / 4 + .02, 0], p[1] - [0, WALL / 4 + .02, 0], p[1], p[0], pale * .92, PLASTER); [m.quad(p[a] - [0, y - Y1, 0], p[b] - [0, y - Y1, 0], p[b], p[a], pale * .88, PLASTER) for a, b in ((1, 2), (3, 0))]
floorring(R3, R3 + 2.2, Y2 + .02, 100, pale); floorring(R3 + 2.2, RIM + .6, Y2 + .02, 96, pale * .96); ringwall(RIM + .6, Y2 - 3.6, Y2 + .02, 64, -1.42, 1.42, pale * .9, 0, False); [ringwall(RIM + .6, -.8, Y2 + .02, 13, min(1.42 * g, FAN * g), max(1.42 * g, FAN * g), pale * .9, 0, False) for g in (-1, 1)]
# the great walls that hold the steps at either end, falling with them
for sd in (-1, 1):
    a = FAN * sd; T = lambda r: [cos(a) * 0, 0]; nrm = np.array([cos(a), 0, sin(a)]) * sd; r = R1 - .5
    while r < RIM + .4:
        w = q.uniform(1.5, 2.3); r1 = min(r + w, RIM + .6); top = max(prof(min(r1, RIM)), prof(max(r, R1 + .01))) + .55; y = -1.2 - max(0, r - 30) * .0
        while y < top - .05:
            h = min(.78, top - y); o = nrm * q.uniform(.40, .47); P = [pt(r + .012, a, y) + o, pt(r1 - .012, a, y) + o, pt(r1 - .012, a, y + h - .015) + o, pt(r + .012, a, y + h - .015) + o]; m.quad(*(P if sd > 0 else P[::-1]), pale * q.uniform(.76, 1.04), PLASTER); y += h
        P = [pt(r, a, top) + nrm * .52, pt(r1, a, top) + nrm * .52, pt(r1, a, top) - nrm * .35, pt(r, a, top) - nrm * .35]; m.quad(*(P if sd > 0 else P[::-1]), pale * 1.05, PLASTER); I = [pt(r, a, top - 1.1) - nrm * .35, pt(r1, a, top - 1.1) - nrm * .35, pt(r1, a, top) - nrm * .35, pt(r, a, top) - nrm * .35]; m.quad(*(I[::-1] if sd > 0 else I), pale * .9, RUIN); r = r1
print('steps', out('sn_seats', m)); print('earth', out('sn_earth', back))
# ---------------------------------------------------------------- the crown of stone trees on the rim
KS = .62; HC = 9.4; COLS = [a for a in np.linspace(-FAN + .03, FAN - .03, 31)]; BROKEN = {3, 4, 9, 17, 22, 27}; RC = R3 + 2.9; OPEN = .16   # in the axis the choir stands
m = M(); column(m, 0, 0, HC, KS); print('column', out('sn_stem', m)); m = M(); column(m, 0, 0, 5.4, KS); [m.rock((.7, .4, .6), pale, RUIN, 40 + i, 1, .3, at=(q.uniform(-.4, .4), 5.4, q.uniform(-.4, .4))) for i in range(2)]; print('broken column', out('sn_stumpy', m))
m = M(); spots = [(i, a) for i, a in enumerate(COLS) if abs(a) > OPEN]
for (i, a), (j, b) in zip(spots[:-1], spots[1:]):
    if j != i + 1 or b - a > .2: continue
    A, B = arch(pt(RC, a, Y2 + HC + .4), pt(RC, b, Y2 + HC + .4), Y2 + HC + 5.0, 9); wa, wb = i not in BROKEN, j not in BROKEN
    if wa: rib(m, A if wb else A[:6], .26); rib(m, (A if wb else A[:6]) + [0, .30, 0], .09, 26, gold, 5)
    if wb: rib(m, B if wa else B[:5], .26); rib(m, (B if wa else B[:5]) + [0, .30, 0], .09, 26, gold, 5)
    if wa and wb: k = (A[-1] + [0, .2, 0]); leafring(m, *k, .16, 6, .9); C = A[-1]; m.tube([[*(C + [0, .2, 0]), .16], [*(C + [0, 1.7, 0]), .12], [*(C + [0, 2.6, 0]), .02]], warm, PLASTER, 6, False)
    if wa and wb and (i % 3): # a flower of stone in the point of the arch
        c = (A[-1] + (A[0] + B[0]) / 2) / 2 + [0, .35, 0]; t = (B[0] - A[0]) / np.linalg.norm(B[0] - A[0]); f = lambda u, v: c + t * u + np.array([0, v, 0]); kk = np.arange(17) / 16 * TAU; m.tube([[*f(sin(z) * 1.05, cos(z) * 1.05), .09] for z in kk], warm, PLASTER, 5, False); [m.tube([[*f(sin(z) * .15, cos(z) * .15), .05], [*f(sin(z) * 1.05, cos(z) * 1.05), .05]], warm, PLASTER, 4, False) for z in np.arange(6) / 6 * TAU]
drape(m, 74, Y2 + HC - 1, (1.8, 6.5)); print('crown', out('sn_crown', m))
# ---------------------------------------------------------------- the choir in the axis: five tall windows, a half dome of ribs, the table of stone and the cross
def web(m, P, R, r2, col, holes=0., th=.16): # the thin shell between two ribs, stone below, green above
    for i in range(len(P) - 1):
        if q.random() < holes: continue
        a, b, c, d = P[i], R[i], R[i + 1], P[i + 1]; m.quad(a, b, c, d, col * q.uniform(.85, 1.), PLASTER); up = np.array([0, th, 0]); m.quad(np.array(b) + up, np.array(a) + up, np.array(d) + up, np.array(c) + up, mossy, PLASTER)
m = M(); CZ = -(R3 + 3.4); HA_ = Y2 + 15.5; HW_ = Y2 + 10.0; ap = [np.array([sin(a) * 6.9, 0, CZ - cos(a) * 6.6 + 1.0]) for a in np.linspace(-1.35, 1.35, 6)]; key = np.array([0, HA_ + 1.2, CZ + .4])
floor_ = [[p[0], Y2 + .03, p[2]] for p in ap]; m.put([[0, Y2 + .03, CZ + 2.6]] + floor_, [[0, 1, 0]] * 7, pale * .98, PLASTER, [[0, i + 1, i + 2] for i in range(5)])
for i, p in enumerate(ap): m.tube([[p[0], Y2 - 4., p[2], .56], [p[0], Y2 + .5, p[2], .42], [p[0], HW_, p[2], .34]], pale, PLASTER, 8, False); leafring(m, p[0], HW_ - .6, p[2], .34, 6, .9); u = np.linspace(0, 1, 9); R = p * (1 - u)[:, None] + key * u[:, None]; R[:, 1] = HW_ + (key[1] - HW_) * sin(u * TAU / 4) ** .8; rib(m, R, .20); rib(m, R + [0, .24, 0], .07, 26, gold, 4)
for i in range(5):
    p, r = ap[i], ap[i + 1]; c = (p + r) / 2; d = r - p; ry = np.arctan2(-d[2], d[0]); L = np.linalg.norm(d); window(m, c[0], c[2], ry, L - .95, 9.0 if i != 2 else 11.0, Y2 + 1.5, [BLUE, GREEN, FIRE, GREEN, BLUE][i], 5 + i); m.box(c[0], Y2 - 4., c[2], L - .3, 5.3, .62, pale * .95, PLASTER, ry=ry)
    u = np.linspace(0, 1, 9); f = lambda z: np.column_stack([z[0] * (1 - u) + key[0] * u, HW_ + (key[1] - HW_) * sin(u * TAU / 4) ** .8, z[2] * (1 - u) + key[2] * u]); web(m, f(p), f(r), 0, pale, .20)
A, B = arch(ap[0] * [1, 0, 1] + [0, HW_, 0], ap[5] * [1, 0, 1] + [0, HW_, 0], HA_ + 1.0, 11); rib(m, A, .40); rib(m, B, .40); rib(m, A + [0, .5, 0], .12, 26, gold, 5); rib(m, B + [0, .5, 0], .12, 26, gold, 5)
ZT = CZ - 1.6; m.box(0, Y2, ZT, 7.0, .26, 4.6, pale, PLASTER); m.box(0, Y2 + .26, ZT - .2, 5.4, .24, 3.2, pale * .97, PLASTER); m.box(0, Y2 + .5, ZT, 2.8, .92, 1.05, pale, PLASTER); m.box(0, Y2 + 1.42, ZT, 3.2, .15, 1.3, pale * 1.05, PLASTER); m.box(0, Y2 + 1.575, ZT, 1.3, .015, 1.32, hx('#f4ecd8'), 28)
m.box(0, Y2 + .5, ZT - 1.7, 1.4, .6, 1.0, pale, PLASTER, taper=.8); m.box(0, Y2 + 1.1, ZT - 1.7, .50, 6.4, .38, warm * 1.05, PLASTER); m.box(0, Y2 + 5.1, ZT - 1.7, 3.2, .48, .38, warm * 1.05, PLASTER); m.box(0, Y2 + 1.1, ZT - 1.495, .20, 6.3, .02, gold, 26); m.box(0, Y2 + 5.25, ZT - 1.495, 3.0, .19, .02, gold, 26)
for x in (-2.4, 2.4): m.lathe([[.34, Y2 + .5], [.20, Y2 + .6], [.09, Y2 + .82], [.075, Y2 + 1.8], [.20, Y2 + 1.9], [.22, Y2 + 1.98]], gold, 26, 10, x, ZT - .3); [m.tube([[x + sin(a) * .1, Y2 + 1.98, ZT - .3 + cos(a) * .1, .045], [x + sin(a) * .1, Y2 + 2.32 + .08 * j, ZT - .3 + cos(a) * .1, .04]], hx('#fff6df'), -1, 6) or m.lathe([[.03, Y2 + 2.32 + .08 * j], [.05, Y2 + 2.40 + .08 * j], [.0, Y2 + 2.58 + .08 * j]], hx('#ffc35a'), LIT, 6, x + sin(a) * .1, ZT - .3 + cos(a) * .1, glow=1.) for j, a in enumerate((0, 2.1, 4.2))]
drape(m, 16, HW_, (1.5, 4.0), keep=lambda p: p[2] < CZ + 3 and abs(p[0]) > 2.4); print('choir', out('sn_choir', m))
# ---------------------------------------------------------------- the two side gates, each with two doorways, and what is left of the house of the singers
m = M(); GX, GZ = 17.2, 9.6
def pillar(x, z, h, w=.95): m.box(x, -.5, z, w * 1.35, .85, w * 1.35, pale * .96, PLASTER); m.box(x, .35, z, w, h - .9, w, pale, PLASTER, 0., .93); m.box(x, h - .55, z, w * 1.2, .24, w * 1.2, warm, PLASTER); m.box(x, h - .31, z, w * 1.42, .31, w * 1.42, pale, PLASTER)
for sd in (-1, 1):
    for z in (GZ - 3.6, GZ, GZ + 3.6): pillar(sd * GX, z, 5.6)
    m.box(sd * GX, 5.6, GZ, 1.25, .75, 9.0 if sd < 0 else 9.0, pale * 1.02, PLASTER); m.box(sd * GX, 6.35, GZ, 1.45, .28, 9.3, hx('#8fb0c4'), PLASTER); m.box(sd * GX, 6.63, GZ, 1.75, .34, 9.7, pale, PLASTER); m.box(sd * GX, 6.97, GZ, 1.3, .55, 5.2, pale * .97, PLASTER, 0., .55); [m.box(sd * (GX + s * .74), 6.40, GZ - 4.3 + k * .72, .05, .18, .30, gold, 26) for k in range(13) for s in (-1, 1)]
# the great arch over the way in
AW, AH = 5.4, 9.5
for s in (-1, 1): m.lathe([[1.7, -.8], [1.7, .5], [1.45, .8], [1.2, 1.1]], pale, PLASTER, 10, s * AW, 27.5, flat=True); m.tube([[s * AW, .9, 27.5, 1.05], [s * AW, AH * .5, 27.5, .92], [s * AW, AH, 27.5, .98]], pale, PLASTER, 12, False); [m.tube([[s * AW + sin(b) * 1.12, .9, 27.5 + cos(b) * 1.12, .16], [s * AW + sin(b) * 1.0, AH * .6, 27.5 + cos(b) * 1.0, .14], [s * AW + sin(b) * 1.5, AH + 1.0, 27.5 + cos(b) * 1.5, .13]], warm, PLASTER, 5, False) for b in np.arange(8) / 8 * TAU]; leafring(m, s * AW, AH - .4, 27.5, 1.1, 11, 1.5)
for dz, r, c in ((0, .55, pale), (.75, .20, gold), (-.75, .20, gold)): A, B = arch((-AW, AH + .3, 27.5 + dz), (AW, AH + .3, 27.5 + dz), AH + 8.2, 13); rib(m, A, r, 26 if c is gold else PLASTER, c, 8); rib(m, B, r, 26 if c is gold else PLASTER, c, 8)
A, B = arch((-AW, AH + .3, 27.5), (AW, AH + .3, 27.5), AH + 9.6, 13); rib(m, A + [0, .2, 0], .22); rib(m, B + [0, .2, 0], .22); t = A[-1]; leafring(m, t[0], t[1], t[2], .3, 8, 1.6); m.tube([[*t, .3], [*(t + [0, 2.4, 0]), .2], [*(t + [0, 4.4, 0]), .03]], warm, PLASTER, 8, False)
kk = np.arange(33) / 32 * TAU; c = np.array([0, AH + 4.6, 27.5]); m.tube([[*(c + [sin(z) * 2.0, cos(z) * 2.0, 0]), .20] for z in kk], warm, PLASTER, 6, False); [m.tube([[*(c + [sin(z) * .5, cos(z) * .5, 0]), .10], [*(c + [sin(z) * 2.0, cos(z) * 2.0, 0]), .10]], warm, PLASTER, 5, False) for z in np.arange(8) / 8 * TAU]; [m.quad(*[c + [sin(z + o) * r, cos(z + o) * r, .0] for o, r in ((-.36, .55), (.36, .55), (.36, 1.92), (-.36, 1.92))][::sg], [*FIRE, *BLUE][i % 10], CRY) for i, z in enumerate((np.arange(8) + .5) / 8 * TAU) if i not in (2, 5) for sg in (1, -1)]
for s in (-1, 1): # broken walls to either side, a window in each
    for j in range(8):
        x = s * (AW + 2.0 + j * 1.15); top = [7.6, 7.2, 6.4, 6.8, 5.0, 3.4, 2.6, 1.3][j] + q.uniform(-.4, .4); y = -.6
        if j in (1, 2, 3) : y = -.6
        while y < top:
            h = q.uniform(.55, .8); solid = not (j in (1, 2, 3) and 1.2 < y + h / 2 < 5.6); (m.box(x + q.uniform(-.03, .03), y, 27.5 + q.uniform(-.04, .04), 1.13, h - .015, 1.05, pale * q.uniform(.78, 1.04), PLASTER) if solid else 0); y += h
    window(m, s * (AW + 4.3), 27.5, 0., 3.2, 4.6, 1.2, BLUE if s < 0 else FIRE, 60 + s)
drape(m, 44, AH - .5, (1.5, 6.0)); print('gates', out('sn_gate', m))
# ---------------------------------------------------------------- the forest that holds it
m = M()
def giant(x, z, h, r, lean, k): # its trunk is as wide as a house
    f = r / 1.7; T = [[x, -2.5, z, r * 1.9], [x, .3, z, r * 1.42], [x + lean[0] * .06, h * .10, z + lean[1] * .06, r * 1.10], [x + lean[0] * .15, h * .22, z + lean[1] * .15, r * .94], [x + lean[0] * .45, h * .5, z + lean[1] * .45, r * .78], [x + lean[0], h * .82, z + lean[1], r * .5]]; m.tube(T, root * [1.55, 1.68, 1.75], BARK, 16, False); g = np.random.default_rng(k)
    for i in range(7): a = i / 7 * TAU + g.uniform(-.2, .2); m.tube([[x + sin(a) * r * 1.5, -.8, z + cos(a) * r * 1.5, r * .52], [x + sin(a) * r * 1.02, h * .07, z + cos(a) * r * 1.02, r * .40], [x + lean[0] * .2 + sin(a + .2) * r * .72, h * .20, z + lean[1] * .2 + cos(a + .2) * r * .72, r * .26], [x + lean[0] * .4 + sin(a + .5) * r * .60, h * .40, z + lean[1] * .4 + cos(a + .5) * r * .60, r * .10]], root * [1.05, 1.13, 1.18] * g.uniform(1.25, 1.5), BARK, 7, False)   # it has grown together out of many stems
    top = np.array([x + lean[0], h * .82, z + lean[1]])
    for i in range(7): a = i * TAU / 7 + k; L = 6.6 * f * g.uniform(.85, 1.2); e = top + [sin(a) * L, h * g.uniform(.02, .20), cos(a) * L]; m.tube([[*(top - [0, h * g.uniform(.10, .24), 0]), r * .40], [*((top + e) / 2 + [0, 1.0, 0]), r * .25], [*e, .16]], root * [1.40, 1.50, 1.55], BARK, 6, False); m.crown(*e, 4.6 * f, 2.6 * f, 15, k * 10 + i, 4.3 * f, tint=(.60, .82, .48)); hang(m, e + [0, .3, 0], g.uniform(4, 8), 1.4)
    m.crown(top[0], h * 1.06, top[2], 6.2 * f, 3.6 * f, 22, k * 99, 4.8 * f, tint=(.66, .88, .50)); climb(m, x + lean[0] * .1, z + lean[1] * .1, r * 1.22, h * .36, 12)
TREES = [(-1.18, 36., 28., 2.6, (3.4, 2.4), 3), (.93, 27., 25., 2.2, (-2.6, 2.8), 5), (1.62, 47., 27., 2.5, (-2.8, 1.4), 8), (-.52, 50., 22., 2.0, (1.0, 2.4), 11)]
for a, r, h, w, ln, k in TREES: p = pt(r, a, prof(r)); m.T[:3, 3] = [0, p[1] - .3, 0]; giant(p[0], p[2], h, w, ln, k); m.T = np.eye(4)
def down(a0, r0, r1, bend, w0, w1, seed): # a root that comes down the steps like water
    g = np.random.default_rng(seed); P = []; n = 11
    for i in range(n): u = i / (n - 1); r = r0 + (r1 - r0) * u; a = a0 + bend * sin(u * 2.6) + g.uniform(-.8, .8) / max(r, 8); P.append(pt(r, a, prof(r) + .10 + .22 * (i % 2)))
    rootway(m, P, w0 * 1.75, w1 * 2., root * [1.40, 1.50, 1.55]); rootway(m, [p + [.5 * sin(j * 1.3), .10, .5 * cos(j * 1.7)] for j, p in enumerate(P[:7])], w0 * .8, w1, root * 1.2, 5)
for i, z in enumerate(((-1.10, 34, 14.5, .16, .62, .14), (-1.24, 34, 13.8, -.10, .55, .12), (-1.0, 36, 20., .22, .48, .10), (-1.30, 38, 50., -.12, .5, .12), (.98, 25.5, 12.6, -.18, .55, .12), (.88, 25.5, 13.4, .14, .46, .10), (1.04, 28., 41., .16, .5, .12), (1.56, 45, 24., -.10, .6, .12), (1.68, 45, 16., .05, .55, .12), (-.50, 48, 30., .12, .5, .1), (-.56, 48, 34., -.14, .44, .1))): down(*z, 70 + i)
print('giants', out('sn_wood', m)); m = M()
for i in range(520): # ferns, moss cushions and ivy on the steps, most of them near the ends and under the trees
    a = q.uniform(-FAN + .03, FAN - .03); r = np.sqrt(q.uniform(R1 ** 2, R3 ** 2)); near = min(np.hypot(*(pt(r, a, 0) - pt(t[1], t[0], 0))[[0, 2]]) for t in TREES)
    if q.random() > .24 + .75 * np.exp(-near / 7.) + .35 * (abs(a) > 1.45) or np.min(np.abs(STAIRS1 - a)) * r < .9 or abs(a) < .10: continue
    k = int((r - R1) / D1) if r < R2 - 2.5 else 0; rr = R1 + D1 * k + .62 if r < R2 - 2.5 else (R2 + D2 * int((r - R2) / D2) + .62 if r > R2 else r); p = pt(rr, a, prof(rr)); (ferns(m, p[0], p[2], 0, 1, p[1] + .02, q.uniform(.45, .95)) if i % 4 else [m.card(p + [q.uniform(-.5, .5), .10, q.uniform(-.3, .3)], q.uniform(.5, .9), 0, [0, 1, .3], hx('#7da34e') * q.uniform(.8, 1.3)) for _ in range(3)])
for i in range(9000): # tufts along the foot of the seats
    a = q.uniform(-FAN + .02, FAN - .02); r = np.sqrt(q.uniform(R1 ** 2, (R3 - .5) ** 2)); low = r < R2 - 2.5
    if not low and r < R2 + .4 or np.min(np.abs((STAIRS1 if low else STAIRS2) - a)) * r < .62: continue
    if abs(a - .455) * r < .75: continue
    k = int((r - (R1 if low else R2)) / D1); rr = (R1 if low else R2) + D1 * (k + 1) - q.uniform(.03, .12); p = pt(rr, a, prof(rr) - .03); g = float(grown(p)[0])
    if q.random() > g * .95 + .02: continue
    w = q.uniform(.35, .75); h = q.uniform(.22, .46) * (.7 + .5 * g); t = np.array([cos(a), 0, sin(a)]) * w; o = np.array([-sin(a), 0, cos(a)]) * h * .35; m.blade(p - t, p + t, p + t + o + [0, h, 0], p - t + o + [0, h, 0], 7 if i % 3 else 11, [0, 1, 0], np.array([.80, .98, .62]) * q.uniform(.7, 1.05), (0, 0, .3, .3))
for i in range(60): a = q.choice([-1, 1]) * FAN; r = q.uniform(R1, RIM); p = pt(r, a, prof(r) + .55) + np.array([cos(a), 0, sin(a)]) * np.sign(a) * .5; hang(m, p, min(p[1] + 1., q.uniform(1.5, 6.)), q.uniform(.8, 1.5))
for i in range(70): a = q.uniform(-FAN, FAN); hang(m, pt(R2 - .16, a, Y1 + WALL + .1), q.uniform(.7, 1.5), q.uniform(.7, 1.3)) if np.min(np.abs(STAIRS2 - a)) * R2 > 1.0 else 0
for i, a in spots:
    p = pt(RC, a, Y2)
    if i % 2: ferns(m, p[0], p[2], 1.0, 4, Y2, .9)
    m.T[1, 3] = Y2; climb(m, p[0], p[2], .62, q.uniform(3., 5.) if i in BROKEN else q.uniform(4., 9.), 5); m.T = np.eye(4)
for s in (-1, 1):
    climb(m, s * AW, 27.5, 1.15, 9., 11); ferns(m, s * AW, 27.5, 1.9, 8); [climb(m, s * GX, z, .72, 5.2, 5) for z in (GZ - 3.6, GZ, GZ + 3.6)]; ferns(m, s * GX, GZ, 1.4, 7); [ferns(m, s * (AW + 2 + j * 1.1), 26.6 + q.uniform(-.4, 1.9), 0, 1, 0, q.uniform(.6, 1.1)) for j in range(9)]
for i in range(70): # what fell
    a = q.uniform(-FAN, FAN); r = q.uniform(R1 + 1, R3); w = q.uniform(.12, .40); p = pt(r, a, prof(r))
    if np.min(np.abs(STAIRS1 - a)) * r < 1.0: continue
    m.rock((w * 1.3, w * .8, w), pale * q.uniform(.8, 1.), RUIN, i, 1, .30, at=(p[0], p[1] - .05, p[2]), sink=.3)
for x, z, a in ((-9.6, 20.5, .5), (8.2, 23.6, 1.9)): # drums of fallen columns
    for k in range(3): c, s = cos(a), sin(a); X, Z_ = x + s * k * 2.1, z + c * k * 2.1; m.tube([[X - s, .56, Z_ - c, .60], [X + s * .92, .55, Z_ + c * .92, .60]], pale, RUIN, 12, True)
print('growth', out('sn_growth', m))
# ---------------------------------------------------------------- what stops his feet: the steps as they are, smooth slopes on the stairs
m = M(); w = np.ones(3); P_ = lambda x, z, r, h, y=-.5: m.lathe([[r, y], [r, h]], w, -1, 8, x, z)
m.lathe([[R1 + .6, .0], [6.6, 0], [4.8, .64], [.01, .64]], w, -1, 32); m.quad([-13.5, 0, 48], [13.5, 0, 48], [13.5, 0, 8], [-13.5, 0, 8], w); m.quad([-13.5, -2.4, 60], [13.5, -2.4, 60], [13.5, 0, 48], [-13.5, 0, 48], w)
for s in (-1, 1): m.quad(*[[s * 13.5, 0, 8], [s * 13.5, 0, 48], [s * 20, -2.2, 48], [s * 20, -2.2, 8]][::s], w); m.quad(*[[s * 11, 0, 4], [s * 11, 0, 15.5], [s * 27, -.1, 15.5], [s * 27, -.1, 4]][::s], w)
def steps(r0, d, h, n, y0):
    e = np.linspace(-FAN, FAN, 45)
    for i in range(n):
        r, y = r0 + d * i, y0 + h * (i + 1)
        for j in range(44): a, b = e[j], e[j + 1]; m.quad(pt(r, a, y - h), pt(r, b, y - h), pt(r, b, y), pt(r, a, y), w); m.quad(pt(r, a, y), pt(r, b, y), pt(r + d, b, y), pt(r + d, a, y), w)
steps(R1, D1, H1, N1, 0.); steps(R2, D2, H2, N2, Y1 + WALL); e = np.linspace(-FAN, FAN, 45)
for j in range(44): a, b = e[j], e[j + 1]; m.quad(pt(R2 - 2.5, a, Y1), pt(R2 - 2.5, b, Y1), pt(R2, b, Y1), pt(R2, a, Y1), w); m.quad(pt(R2, a, Y1), pt(R2, b, Y1), pt(R2, b, Y1 + WALL), pt(R2, a, Y1 + WALL), w); m.quad(pt(R3, a, Y2), pt(R3, b, Y2), pt(RIM + 1.2, b, Y2), pt(RIM + 1.2, a, Y2), w); m.quad(pt(RIM + 1.2, a, Y2), pt(RIM + 1.2, b, Y2), pt(RIM + 4.5, b, Y2 - 2.4), pt(RIM + 4.5, a, Y2 - 2.4), w)
def slope(r0, r1, y0, y1, s, sw): t = sw / 2; s = np.clip(s, -FAN + t / r0, FAN - t / r0); m.quad(pt(r0, s - t / r0, y0), pt(r0, s + t / r0, y0), pt(r1, s + t / r1, y1), pt(r1, s - t / r1, y1), w)
for s in STAIRS1: slope(R1 - .80, R1 + D1 * (N1 - .5), 0., Y1 + .02, s, 1.0)
for s in STAIRS2: slope(R2 - 1.3, R2 + .1, Y1, Y1 + WALL + .06, s, 1.1); slope(R2 - .5, R3 - D2 * .5, Y1 + WALL, Y2 + .02, s, 1.0)
for sd in (-1, 1):
    a = FAN * sd; n_ = np.array([cos(a), 0, sin(a)]) * sd
    for r0, r1 in ((R1 - .4, 20.), (20., 28.), (28., R2), (R2, 48.), (48., RIM + .6)): t = prof(r1 - .1) + .8; P = [pt(r0, a, -2) + n_ * .45, pt(r1, a, -2) + n_ * .45, pt(r1, a, t) + n_ * .45, pt(r0, a, prof(r0 + .5) + .8) + n_ * .45]; m.quad(*P, w); m.quad(*[p - n_ * .75 for p in P[::-1]], w); m.quad(P[3], P[2], P[2] - n_ * .75, P[3] - n_ * .75, w)
    for z in (GZ - 3.6, GZ, GZ + 3.6): m.box(sd * GX, -.5, z, 1.2, 6.2, 1.2, w)
    m.box(sd * GX, 5.5, GZ, 1.5, 1.6, 9.2, w); P_(sd * AW, 27.5, 1.6, 10.); m.box(sd * (AW + 5.6), -.6, 27.5, 8.6, 6., 1.1, w)
for i, a in spots: p = pt(RC, a, 0); P_(p[0], p[2], .95, Y2 + (5.4 if i in BROKEN else HC), Y2 - .5)
for p in ap: P_(p[0], p[2], .5, HW_, Y2 - 1)
for i in range(5): p, r = ap[i], ap[i + 1]; c = (p + r) / 2; d = r - p; m.box(c[0], Y2 - .5, c[2], np.linalg.norm(d), 11, .5, w, ry=np.arctan2(-d[2], d[0]))
m.put([[0, Y2 + .03, CZ + 3.4]] + floor_, [[0, 1, 0]] * 7, w, -1, [[0, i + 1, i + 2] for i in range(5)]); m.box(0, Y2, ZT, 7.0, .26, 4.6, w); m.box(0, Y2 + .26, ZT - .2, 5.4, .24, 3.2, w); m.box(0, Y2 + .5, ZT, 3., 1.1, 1.2, w); m.box(0, Y2 + .5, ZT - 1.7, .8, 7, .7, w)
for a, r, h, k, ln, _ in TREES: p = pt(r, a, prof(r)); P_(p[0] + ln[0] * .1, p[2] + ln[1] * .1, k * 1.25, p[1] + 14., p[1] - 1.5)
print('stops', out('sn_stop', m))
json.dump(dict(cols=[[*pt(RC, a, Y2).tolist(), float(a), int(i in BROKEN)] for i, a in spots], fan=float(FAN), r1=R1, r2=R2, r3=R3, rim=RIM, y1=Y1, y2=Y2, choir=[0, Y2, CZ], stat=stat), open(D + '/sanct.json', 'w')); G.save(D + '/sanct.glb'); print('triangles once', sum(stat.values()), 'shown', sum(v for k, v in stat.items() if k not in ('sn_stop', 'sn_stem', 'sn_stumpy')) + stat['sn_stem'] * (len(spots) - 6) + stat['sn_stumpy'] * 6, 'Y1', Y1, 'Y2', Y2, 'R3', R3, 'RIM', RIM)

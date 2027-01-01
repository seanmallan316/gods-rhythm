"""Models everything that grows or was built. kit.py <out folder>. 1 unit = 1 m, y up, fronts face +z.
   'solid' parts: colour x painted surface number uv2.x (-1 plain); colour alpha = glow. 'leaf' parts: each card is a middle point, its corner is uv2"""
import sys, json, numpy as np; from glb import Glb
OUT = sys.argv[1]; TAU = np.pi * 2; rng = np.random.default_rng(3)
GRASS, SAND, SOIL, ROCK, BRICK, SNOW, ICE, THATCH, RUIN, DARK, PLASTER, WOOD, PLANK, LITTER, BARK, COBBLE, SLATE, FACE, WETSAND, REEF = range(20)
hx = lambda t: np.array([int(t[i:i+2], 16) for i in (1, 3, 5)], 'f8') / 255
sin, cos = np.sin, np.cos
class M:
    def __init__(s): s.P, s.N, s.C, s.L, s.I, s.n = [], [], [], [], [], 0; s.l = []; s.T = np.eye(4)
    def put(s, p, n, c, layer, i, glow=0.):
        p, n = np.asarray(p, 'f8').reshape(-1, 3), np.asarray(n, 'f8').reshape(-1, 3); R = s.T[:3, :3]; s.P.append(p @ R.T + s.T[:3, 3]); q = n @ np.linalg.inv(R); s.N.append(q / np.maximum(np.linalg.norm(q, axis=1, keepdims=True), 1e-9)); c = np.broadcast_to(np.asarray(c, 'f8'), (len(p), 3)); s.C.append(np.column_stack([c, np.full(len(p), glow)])); s.L.append(np.full(len(p), float(layer))); s.I.append(np.asarray(i).ravel() + s.n); s.n += len(p)
    def quad(s, a, b, c, d, col, layer=-1, glow=0.): a, b, c, d = map(np.asarray, (a, b, c, d)); n = np.cross(b - a, d - a); s.put([a, b, c, d], [n] * 4, col, layer, [0, 2, 1, 0, 3, 2], glow)   # a b c d run counter-clockwise seen from outside
    def tri(s, a, b, c, col, layer=-1, glow=0.): a, b, c = map(np.asarray, (a, b, c)); n = np.cross(b - a, c - a); s.put([a, b, c], [n] * 3, col, layer, [0, 2, 1], glow)
    def box(s, x, y, z, w, h, d, col, layer=-1, ry=0., taper=1., glow=0., rx=0., rz=0.):
        """x z middle, y foot"""
        a, b = w / 2, d / 2; t = taper; V = np.array([[-a, 0, b], [a, 0, b], [a, 0, -b], [-a, 0, -b], [-a*t, h, b*t], [a*t, h, b*t], [a*t, h, -b*t], [-a*t, h, -b*t]]); 
        if rx or rz: cx, sx, cz, sz = cos(rx), sin(rx), cos(rz), sin(rz); V = V @ np.array([[1, 0, 0], [0, cx, -sx], [0, sx, cx]]).T @ np.array([[cz, -sz, 0], [sz, cz, 0], [0, 0, 1]]).T
        c, q = cos(ry), sin(ry); V = V @ np.array([[c, 0, q], [0, 1, 0], [-q, 0, c]]).T + [x, y, z]
        for f in ((0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7), (4, 5, 6, 7), (3, 2, 1, 0)): s.quad(*V[list(f)], col, layer, glow)
    def tube(s, pts, col, layer=-1, seg=8, cap=True, glow=0., sq=1.):
        pts = np.asarray(pts, 'f8'); p, r = pts[:, :3], pts[:, 3]; k = len(p); t = np.gradient(p, axis=0); t /= np.maximum(np.linalg.norm(t, axis=1, keepdims=True), 1e-9); ref = np.array([0, 0, 1.]) if abs(t[0][1]) > .8 else np.array([0, 1., 0]); P, N, I = [], [], []
        for i in range(k): u = np.cross(ref, t[i]); u /= np.linalg.norm(u) + 1e-9; v = np.cross(t[i], u); a = np.arange(seg + 1) / seg * TAU; d = np.outer(cos(a), u) + np.outer(sin(a), v) * sq; P.append(p[i] + d * r[i]); N.append(d)
        for i in range(k - 1):
            for j in range(seg): a = i * (seg + 1) + j; I += [a, a + seg + 1, a + 1, a + 1, a + seg + 1, a + seg + 2]
        s.put(np.concatenate(P), np.concatenate(N), col, layer, np.array(I).reshape(-1, 3)[:, ::1], glow)
        if cap:
            for i, sg in ((0, -1), (k - 1, 1)): c = P[i][:-1]; idx = [[seg, (j + 1) % seg, j] if sg > 0 else [seg, j, (j + 1) % seg] for j in range(seg)]; s.put(np.vstack([c, p[i]]), [t[i] * sg] * (seg + 1), col, layer, idx, glow)
    def lathe(s, prof, col, layer=-1, seg=14, x=0, z=0, glow=0., flat=False):
        pr = np.asarray(prof, 'f8')
        if flat:
            for i in range(len(pr) - 1):
                for j in range(seg): a, b = j / seg * TAU, (j + 1) / seg * TAU; q = lambda k, w: [x + sin(w) * pr[k][0], pr[k][1], z + cos(w) * pr[k][0]]; s.quad(q(i, a), q(i, b), q(i + 1, b), q(i + 1, a), col, layer, glow)
            return
        d = np.gradient(pr, axis=0); P, N, I = [], [], []; a = np.arange(seg + 1) / seg * TAU
        for i in range(len(pr)): P.append(np.column_stack([x + sin(a) * pr[i][0], np.full(seg + 1, pr[i][1]), z + cos(a) * pr[i][0]])); nr, ny = d[i][1], -d[i][0]; N.append(np.column_stack([sin(a) * nr, np.full(seg + 1, ny), cos(a) * nr]))
        for i in range(len(pr) - 1):
            for j in range(seg): q = i * (seg + 1) + j; I += [q, q + seg + 1, q + 1, q + 1, q + seg + 1, q + seg + 2]
        s.put(np.concatenate(P), np.concatenate(N), col, layer, I, glow)
    def rock(s, r, col, layer=FACE, seed=0, sub=2, rough=.28, flat=True, at=(0, 0, 0), sink=.25):
        V, F = ico(sub); q = np.random.default_rng(seed); d = np.zeros(len(V))
        for k in range(5): a = q.normal(size=3); a /= np.linalg.norm(a); d += np.clip(V @ a - .35 - .2 * q.random(), 0, 1) * -.55 * q.random()     # planes cut off it
        for f, g in ((2.1, 1.), (4.7, .5), (9.5, .22 if sub > 2 else 0)): a, b = q.normal(size=3) * f, q.normal(size=3) * f; d += rough * .5 * g * sin(V @ a + q.random() * 6) * cos(V @ b)
        P = V * (1 + d)[:, None] * np.asarray(r) + np.asarray(at) + [0, np.asarray(r)[1] * (1 - sink), 0]
        if flat: T = P[F]; n = np.cross(T[:, 1] - T[:, 0], T[:, 2] - T[:, 0]); n /= np.linalg.norm(n, axis=1, keepdims=True); sm = vn(P, F)[F]; n = (np.repeat(n[:, None], 3, 1) * .65 + sm * .35); s.put(T.reshape(-1, 3), n.reshape(-1, 3), col, layer, np.arange(len(F) * 3).reshape(-1, 3)[:, ::-1])
        else: s.put(P, vn(P, F), col, layer, F[:, ::-1])
    # leaf cards
    def card(s, p, size, cell, n, col, ao=1., rot=0.): p = s.T[:3, :3] @ np.asarray(p, 'f8') + s.T[:3, 3]; s.l.append((p, size, cell, n, col, ao, 0, rot))
    def crown(s, x, y, z, rx, ry, n, seed, size, cells=(0, 1, 0, 3), lo=.55, hi=1.1, tint=(1, 1, 1)):
        q = np.random.default_rng(abs(int(seed)))
        for i in range(n): u = (i + .5) / n; th = i * 2.39996 + seed + q.uniform(-.3, .3); dy = 1 - 1.75 * u; r = np.sqrt(max(0, 1 - dy * dy)); d = np.array([r * cos(th), dy, r * sin(th)]); k = .6 + .35 * q.random(); v = np.clip((dy + .75) / 1.75, 0, 1); s.card(np.array([x, y, z]) + d * [rx * k, ry * k, rx * k], size * (.8 + .45 * q.random()), cells[q.integers(len(cells))], d * [1, 1.15, 1] + [0, .2, 0], np.array(tint) * (lo + (hi - lo) * v), .45 + .55 * v)
    def blade(s, a, b, c, d, cell, n, col, sway=(0, 0, 1, 1)):   # a fixed card a b (foot) c d (tip)
        s.l.append(((a, b, c, d), 0, cell, n, col, 1., 1, sway))
    def prims(s):
        o = []
        if s.P: I = np.concatenate(s.I).reshape(-1, 3); PP, NN = np.concatenate(s.P), np.concatenate(s.N); fn = np.cross(PP[I[:, 1]] - PP[I[:, 0]], PP[I[:, 2]] - PP[I[:, 0]]); fl = (fn * NN[I].sum(1)).sum(1) < 0; I[fl] = I[fl][:, ::-1]; L = np.concatenate(s.L); o.append(dict(p=np.concatenate(s.P), n=np.concatenate(s.N), i=I, c=paint(np.concatenate(s.C), NN, PP), u2=np.column_stack([np.where(np.concatenate(s.C)[:, 3] > .05, 22, np.where(L < 0, 21, L)), np.zeros(len(L))]), u=np.zeros((len(L), 2)), mat='paint'))
        if s.l:
            P, N, C, U, V, I = [], [], [], [], [], []
            for p, size, cell, n, col, ao, fixed, ex in s.l:
                cx, cy = cell % 4 / 4, cell // 4 / 4; e = .004; k = len(P); n = np.asarray(n, 'f8'); n = n / (np.linalg.norm(n) + 1e-9)
                for i, (a, b) in enumerate(((0, 1), (1, 1), (1, 0), (0, 0))):
                    U.append([(4 if fixed else 0) + cx + e + a * (.25 - 2 * e), cy + e + b * (.25 - 2 * e)]); N.append(n)
                    if fixed: P.append(p[i]); V.append([0, 0]); C.append([*col, ex[i]])        # alpha under .6: a fixed card, how far it sways
                    else: r = ex; q = np.array([a - .5, .5 - b]) * size; P.append(p); V.append([q[0] * cos(r) - q[1] * sin(r), q[0] * sin(r) + q[1] * cos(r)]); C.append([*np.asarray(col), ao])
                I += [k, k + 1, k + 2, k, k + 2, k + 3]
            o.append(dict(p=np.array(P), n=np.array(N), i=np.array(I), c=np.array(C) * [.784, .784, .784, 1], u=np.array(U), u2=np.array(V), mat='leaves'))
        return o
def ico(n):
    t = (1 + 5 ** .5) / 2; V = [np.array(v, 'f8') / np.hypot(1, t) for v in ((-1, t, 0), (1, t, 0), (-1, -t, 0), (1, -t, 0), (0, -1, t), (0, 1, t), (0, -1, -t), (0, 1, -t), (t, 0, -1), (t, 0, 1), (-t, 0, -1), (-t, 0, 1))]; F = [(0, 11, 5), (0, 5, 1), (0, 1, 7), (0, 7, 10), (0, 10, 11), (1, 5, 9), (5, 11, 4), (11, 10, 2), (10, 7, 6), (7, 1, 8), (3, 9, 4), (3, 4, 2), (3, 2, 6), (3, 6, 8), (3, 8, 9), (4, 9, 5), (2, 4, 11), (6, 2, 10), (8, 6, 7), (9, 8, 1)]
    for _ in range(n):
        mp, G = {}, []
        def md(a, b):
            k = (min(a, b), max(a, b))
            if k not in mp: v = V[a] + V[b]; mp[k] = len(V); V.append(v / np.linalg.norm(v))
            return mp[k]
        for a, b, c in F: x, y, z = md(a, b), md(b, c), md(c, a); G += [(a, x, z), (b, y, x), (c, z, y), (x, y, z)]
        F = G
    return np.array(V), np.array(F)
def vn(P, F): n = np.cross(P[F[:, 1]] - P[F[:, 0]], P[F[:, 2]] - P[F[:, 0]]); o = np.zeros_like(P); [np.add.at(o, F[:, k], n) for k in range(3)]; return o / np.maximum(np.linalg.norm(o, axis=1, keepdims=True), 1e-9)
def paint(C, N, P):   # tint, and how open each point lies: dark at the foot and under eaves
    o = C.copy(); o[:, :3] = o[:, :3] / 1.275; y = P[:, 1] - min(0, P[:, 1].min()); o[:, 3] = np.clip(.55 + .45 * np.clip(y / .7, 0, 1), 0, 1) * np.where(N[:, 1] < -.4, .55, 1); return o
KIT = {}
def add(name, m): KIT[name] = m
W1 = np.ones(3); bark = hx('#c9a58c'); barkp = hx('#a98474')
# ---------------------------------------------------------------- trees: _0 near, _1 middle, _2 far
for v in range(3):
    q = np.random.default_rng(10 + v); H = [5.2, 6.4, 4.6][v]; ln = [.7, -.5, 1.0][v]
    for lod in range(3):
        m = M(); sg = (9, 5, 4)[lod]; m.tube([[0, -.3, 0, .62], [ln * .04, H * .10, 0, .40], [ln * .25, H * .38, .05, .30], [ln * .65, H * .75, .1, .25], [ln, H * 1.12, 0, .13]], bark, BARK, sg, False)
        if lod == 0:
            for i in range(5): a = v * 1.7 + i * 1.26; m.tube([[cos(a) * .18, .36, sin(a) * .18, .2], [cos(a) * .66, .06, sin(a) * .66, .14], [cos(a) * 1.15, -.16, sin(a) * 1.15, .04]], bark, BARK, 5, False)
        n = 4 + v % 2; R = 1.55 + .15 * v
        for i in range(n):
            a = v * 2 + i / n * TAU + q.random(); d = 1.5 + .55 * q.random(); e = [ln + cos(a) * d, H * (1.0 + q.random() * .26), sin(a) * d]
            if lod < 2: m.tube([[ln * .6, H * .66, 0, .17], [(ln * .6 + e[0]) / 2, H * .9, e[2] / 2, .12], [*e, .06]], bark, BARK, 5 if lod == 0 else 3, False)
            m.crown(e[0], e[1] + .35, e[2], R, R * .76, (13, 5, 2)[lod], v * 50 + i * 3, (2.15, 3.1, 4.0)[lod])
        m.crown(ln, H * 1.34, 0, R * 1.2, R * .95, (18, 7, 3)[lod], v * 37 + 5, (2.35, 3.4, 4.6)[lod]); add(f'oak{v}_{lod}', m)
for v in range(2):
    for snow in (0, 1):
        q = np.random.default_rng(30 + v); H = [9.5, 12.5][v]; ln = [.3, -.4][v]
        for lod in range(3):
            m = M(); m.tube([[0, -.3, 0, .5], [0, H * .08, 0, .33], [ln * .5, H * .5, 0, .22], [ln, H * .97, 0, .04]], barkp, BARK, (8, 5, 3)[lod], False); T = (9, 6, 4)[lod]
            for i in range(T):
                t = i / (T - 1); R = 2.75 + (.62 - 2.75) * t ** .82; yb = H * (.17 + .74 * t); k = (7, 5, 3)[lod] - (i > T - 3); X = ln * (.2 + .7 * t)
                for j in range(k):
                    a = v + i * .83 + j / k * TAU + q.uniform(-.17, .17); c, d = cos(a), sin(a); dr = R * (.36 + .16 * q.random()) * (1 - t * .5); r = R * (.88 + .26 * q.random()); w = r * (.50, .66, .95)[lod]; tip = np.array([X + c * r, yb - dr, d * r]); rt = np.array([X + c * .08, yb + R * .14, d * .08]); s = np.array([-d * w, 0, c * w]); sh = (.60 + .52 * t) * q.uniform(.86, 1.12); base = np.array([.72, .95, .98]) if snow else W1
                    m.blade(tip - s, tip + s, rt + s * .5, rt - s * .5, 4 + (i + j) % 2, [c * .7, .85, d * .7], base * sh * (.62 if snow else 1.05), (1, 1, .2, .2))
                    if snow: m.card(np.array([X + c * R * .55, yb - dr * .45 + .2, d * R * .55]), R * (1.05 if lod < 2 else 1.5), (0, 1, 3)[(i + j) % 3], [c * .5, .95, d * .5], np.full(3, .80 + .42 * t))
            m.card(np.array([ln, H * .99, 0]), .9 if snow else .6, 0, [0, 1, 0], np.full(3, 1.1)); add(f'{"snow" if snow else ""}pine{v}_{lod}', m)
for lod in range(3):
    m = M(); H = 7.2; b = 2.0; pt = []
    for i in range(13 if lod == 0 else 6): t = i / (12 if lod == 0 else 5); pt.append([b * t * t, -.2 + H * t, 0, (.36 + (.17 - .36) * t) * (1.5 if i == 0 else 1) * (1.09 if i % 2 else .94)])
    m.tube(pt, hx('#c8a988'), BARK, (9, 6, 4)[lod], False); nf = (13, 9, 6)[lod]; q = np.random.default_rng(4)
    for i in range(nf):
        a = i * 2.39996; l = 2.9 + q.random(); up = (i % 3) * .5 + .15; nseg = (4, 2, 1)[lod]; w = (.95, 1.1, 1.5)[lod]; pr = None
        for j in range(nseg + 1):
            t = j / nseg; d = l * (t - .16 * t * t); y = H - .2 + up * sin(t * np.pi * .7) - 2.3 * t * t * (1.1 - up * .3); c = np.array([b + cos(a) * d, y, sin(a) * d]); s = np.array([-sin(a) * w, -.25 * (.4 + t), cos(a) * w]); cur = (c - s * [1, -1, 1], c + s)
            if pr is not None: g = q.uniform(.85, 1.12); m.l.append(((cur[0], cur[1], pr[1], pr[0]), 0, 6, [cos(a) * .35, .9, sin(a) * .35], np.array([g, g, g * .9]) * 1.1, 1., 2, (1 - t, 1 - pt0, t, pt0)))
            pr = cur; pt0 = t
    if lod < 2:
        for i in range(4): m.rock((.2, .22, .2), hx('#8a5a34'), BARK, i, 1, .05, False, (b + cos(i * 1.6) * .28, H - .55, sin(i * 1.6) * .28), 0)
    add(f'palm_{lod}', m)
_pr = M.prims
def prims(s):   # palm leaves use a strip of their picture for each joint
    st = [x for x in s.l if x[6] == 2]; s.l = [x for x in s.l if x[6] != 2]; o = _pr(s)
    if st:
        P, N, C, U, V, I = [], [], [], [], [], []
        for (a, b, c, d), _, cell, n, col, ao, _, (v0, v1, t1, t0) in st:
            cx, cy, k = cell % 4 / 4, cell // 4 / 4, len(P); n = np.array(n) / np.linalg.norm(n); P += [a, b, c, d]; N += [n] * 4; C += [[*(np.array(col) * .8), t1 * .5]] * 2 + [[*(np.array(col) * .8), t0 * .5]] * 2; U += [[cx + .005, cy + .003 + v0 * .244], [cx + .245, cy + .003 + v0 * .244], [cx + .245, cy + .003 + v1 * .244], [cx + .005, cy + .003 + v1 * .244]]; V += [[0, 0]] * 4; I += [k, k + 1, k + 2, k, k + 2, k + 3]
        q = dict(p=np.array(P, 'f8'), n=np.array(N), i=np.array(I), c=np.array(C), u=np.array(U), u2=np.array(V, 'f8'), mat='leaves')
        old = [x for x in o if x['mat'] == 'leaf']
        if old: x = old[0]; b = len(x['p']); [x.__setitem__(k, np.concatenate([x[k], q[k]])) for k in 'p n c u u2'.split()]; x['i'] = np.concatenate([x['i'], q['i'] + b])
        else: o.append(q)
    return o
M.prims = prims
m = M(); 
def branch(m, p, d, r, L, k, q):
    e = p + d * L; m.tube([[*p, r], [*(p + d * L * .5 + q.normal(size=3) * L * .06), r * .8], [*e, r * .55]], hx('#b5a5a8'), BARK, 6, False)
    if k > 0:
        for _ in range(2 + (k > 2)): v = d + q.normal(size=3) * .55; v[1] = abs(v[1]) * .8 + .15; branch(m, e, v / np.linalg.norm(v), r * .55, L * .68, k - 1, q)
branch(m, np.array([0, -.3, 0.]), np.array([.05, 1, .03]), .34, 2.6, 3, np.random.default_rng(8)); add('dead_0', m)
for lod in range(2):
    m = M(); m.crown(0, .55, 0, .95, .62, (13, 5)[lod], 3, (1.15, 1.7)[lod]); add(f'bush_{lod}', m)
m = M()
for i in range(4): a = i * np.pi / 4; c, d = cos(a) * .8, sin(a) * .8; m.blade([-c, 0, -d], [c, 0, d], [c, 1.25, d], [-c, 1.25, -d], 7, [0, 1, .2], W1 * 1.05, (0, 0, .7, .7))
add('fern_0', m)
# ---------------------------------------------------------------- stones
for i, (r, sd, sb) in enumerate((((.7, .5, .6), 3, 2), ((1.3, 1.05, 1.1), 9, 2))): m = M(); m.rock(r, W1, FACE, sd, 2, .36); m.rock(np.array(r) * [.45, .5, .5], W1 * .95, FACE, sd + 1, 1, .34, at=(r[0] * .95, -.05, r[2] * .55)); m.rock(np.array(r) * [.30, .32, .34], W1 * 1.04, FACE, sd + 2, 1, .34, at=(-r[0] * .85, -.05, r[2] * .7)); add(f'rock{i}_0', m); m = M(); m.rock(r, W1, FACE, sd, 1, .3); add(f'rock{i}_1', m)
m = M(); 
for k, (r, p) in enumerate((((2.6, 4.2, 2.0), (0, -1.6, 0)), ((1.9, 2.9, 1.7), (2.1, -1.4, .7)), ((1.6, 2.2, 1.5), (-2.0, -1.2, .8)))): m.rock(r, W1 * (1 - .06 * k), FACE, 20 + k, 2, .42, at=p)
add('cliff_0', m); m = M(); m.rock((3.2, 3.9, 2.2), W1, FACE, 20, 1, .4, at=(0, -1.6, .2)); add('cliff_1', m)
m = M(); q = np.random.default_rng(6)
for i in range(6): a = i * 1.3; t = q.uniform(.1, .5) * (i > 0); h = q.uniform(.8, 1.6) * (1.6 if i == 0 else 1); d = np.array([cos(a) * t, 1, sin(a) * t]); d /= np.linalg.norm(d); b = np.array([cos(a), 0, sin(a)]) * .28 * (i > 0); r = h * .13; m.tube([[*(b - d * .2), r * .8], [*(b + d * h * .65), r], [*(b + d * h), .01]], W1 * q.uniform(.8, 1.1), -1, 6, False, .55)
add('crystal_0', m)
for i, (h, r) in enumerate(((1., .55),)):
    m = M(); m.lathe([[.17, -.1], [.12, h * .4], [.10, h * .8]], hx('#fff0dc'), -1, 9); m.lathe([[.10, h * .74], [r * .95, h * .70], [r, h * .78], [r * .8, h * 1.0], [r * .4, h * 1.16], [.01, h * 1.2]], W1, -1, 14)
    for k in range(9): a = k * 2.4; q = r * (.25 + .5 * (k % 3) / 2); m.rock((.07, .035, .07), hx('#fff6e6'), -1, k, 1, .02, False, (cos(a) * q, h * (1.17 - (q / r) ** 2 * .30), sin(a) * q), .5)
    add('shroom_0', m)
m = M(); m.tube([[-1.7, .3, 0, .36], [-.6, .33, .06, .34], [.6, .30, -.03, .33], [1.8, .28, .02, .30]], W1, BARK, 10); m.tube([[.7, .5, 0, .10], [.9, .95, .12, .07]], W1, BARK, 6); m.crown(-.7, .62, 0, .5, .14, 5, 4, .6, lo=.8); add('log_0', m)
m = M(); 
for i in range(3): a = i * np.pi / 3; c, d = cos(a) * .7, sin(a) * .7; m.blade([-c, 0, -d], [c, 0, d], [c, 1.3, d], [-c, 1.3, -d], 12, [0, 1, .3], W1 * 1.25, (0, 0, .3, .3))
add('coral_0', m); m = M()
for i in range(3): a = i * np.pi / 3; c, d = cos(a) * .6, sin(a) * .6; m.blade([-c, 0, -d], [c, 0, d], [c, 1.6, d], [-c, 1.6, -d], 14, [0, 1, .3], W1 * 1.2, (0, 0, 1, 1))
add('kelp_0', m)
# ---------------------------------------------------------------- houses
def house(m, w=6.2, d=5.0, h=2.9, roof='thatch', wall='plaster', shut='#4a86a8', stilts=0., snow=False, seed=0, chimney=True):
    q = np.random.default_rng(seed); tim = hx('#8a5a40') if wall != 'log' else hx('#b07a52'); y0 = stilts + .35; col = {'plaster': hx('#fff2dc'), 'log': hx('#c79468'), 'plank': hx('#e9d2b8'), 'brick': hx('#b3adc6')}[wall]; lay = {'plaster': PLASTER, 'log': WOOD, 'plank': PLANK, 'brick': BRICK}[wall]; a, b = w / 2, d / 2; pt = 2.35 if roof != 'slate' else 1.95
    if stilts:
        for x in (-a + .3, 0, a - .3):
            for z in (-b + .3, b - .3): m.tube([[x, -1.6, z, .17], [x, y0, z, .15]], tim, WOOD, 7)
        m.box(0, y0 - .22, .5, w + .8, .22, d + 1.8, hx('#d8b48e'), PLANK)
        for i in range(5): m.box(1.4, i * y0 / 5 - .1, b + 1.6 + (4 - i) * .28, 1.4, .12, .32, hx('#d8b48e'), PLANK)
    else: m.box(0, -1.2, 0, w + .3, 1.2 + y0, d + .3, hx('#d9d2e0'), BRICK)
    m.box(0, y0, 0, w, h, d, col, lay); m.tri([-a, y0 + h, b], [a, y0 + h, b], [0, y0 + h + pt, b], col, lay); m.tri([a, y0 + h, -b], [-a, y0 + h, -b], [0, y0 + h + pt, -b], col, lay)
    if wall == 'log':
        for i in range(6):
            y = y0 + .24 + i * h / 6
            for z in (b, -b): m.tube([[-a - .3, y, z, .26], [a + .3, y, z, .26]], col * q.uniform(.86, 1.06), WOOD, 7)
            for x in (a, -a): m.tube([[x, y, -b - .3, .26], [x, y, b + .3, .26]], col * q.uniform(.86, 1.06), WOOD, 7)
    else:
        T = .2
        for x in (-a, a):
            for z in (-b, b): m.box(x, y0, z, T * 1.3, h, T * 1.3, tim, WOOD)
        for z in (-b, b):
            for y in (y0, y0 + h * .55, y0 + h - T): m.box(0, y, z, w, T, T * .9, tim, WOOD)
            for x in (-a * .42, a * .42): m.box(x, y0, z, T, h, T * .9, tim, WOOD)
            m.box(0, y0 + h, z, T, pt * .9, T * .9, tim, WOOD)
        for x in (-a, a):
            for y in (y0, y0 + h * .55, y0 + h - T): m.box(x, y, 0, T * .9, T, d, tim, WOOD)
            m.box(x, y0, 0, T * .9, h, T, tim, WOOD)
    # roof: thick, overhanging, a little sagged
    rl, rc = dict(thatch=(THATCH, hx('#ffe2a8')), slate=(SLATE, hx('#dfe6ff')), tile=(SLATE, hx('#ff9a78')), snow=(SNOW, hx('#ffffff')))[roof]; ov, ez, th = .75, .62, .42 if roof in ('thatch', 'snow') else .2; n = 6
    for s in (-1, 1):
        R = []
        for i in range(n + 1): t = i / n; x = s * (a + ov) * (1 - t); y = y0 + h - ov * pt / a + (pt + ov * pt / a) * t - .16 * sin(t * np.pi); R.append((x, y))
        for i in range(n):
            (x0, y_0), (x1, y_1) = R[i], R[i + 1]; z = b + ez; tint = rc * q.uniform(.90, 1.04)
            u = [[x0, y_0 + th, z], [x0, y_0 + th, -z], [x1, y_1 + th, -z], [x1, y_1 + th, z]]; m.quad(*(u if s > 0 else [u[1], u[0], u[3], u[2]]), tint, rl); u = [[x0, y_0, z], [x1, y_1, z], [x1, y_1, -z], [x0, y_0, -z]]; m.quad(*(u if s > 0 else [u[1], u[0], u[3], u[2]]), tint * .55, rl)
            for zz, f in ((z, 1), (-z, -1)): u = [[x0, y_0, zz], [x0, y_0 + th, zz], [x1, y_1 + th, zz], [x1, y_1, zz]]; m.quad(*(u if s * f > 0 else u[::-1]), tint * .85, rl)
        x, y = R[0]; z = b + ez; u = [[x, y, z], [x, y, -z], [x, y + th, -z], [x, y + th, z]]; m.quad(*(u if s > 0 else [u[1], u[0], u[3], u[2]]), rc * .8, rl)
    yr = y0 + h + pt + th; m.tube([[0, yr, -b - ez - .06, .2], [0, yr - .05, 0, .22], [0, yr, b + ez + .06, .2]], rc * .92 if roof in ('thatch', 'snow') else tim, rl if roof in ('thatch', 'snow') else WOOD, 7)
    if chimney: cx, cz = a * .55, -b * .35; m.box(cx, y0 + h, cz, .85, pt + 1.2, .85, hx('#d8ccd4'), BRICK); m.box(cx, y0 + h + pt + 1.2, cz, 1.05, .22, 1.05, hx('#b8aeb8'), BRICK); m.box(cx, y0 + h + pt + 1.42, cz, .5, .22, .5, hx('#c07a58'), -1)
    # door and windows; light shows through at night
    dx = -a * .0 if w < 5.5 else -.0; m.box(dx, y0 - .02, b + .04, 1.36, 2.22, .16, tim * .8, WOOD); m.box(dx, y0, b + .1, 1.08, 2.04, .1, hx('#b5563c') if seed % 2 else hx('#3f7f7a'), PLANK); m.rock((.06, .06, .06), hx('#ffcf5a'), -1, 0, 1, 0, False, (dx + .38, y0 + .98, b + .2), 0); m.box(dx, y0 - .34 if not stilts else y0 - .1, b + .55, 1.7, .3 if not stilts else .08, .8, hx('#cfc4cf'), BRICK if not stilts else PLANK)
    sc = hx(shut)
    def win(x, y, z, ry):
        c, s = cos(ry), sin(ry); old = m.T.copy(); m.T = m.T @ np.array([[c, 0, s, x], [0, 1, 0, y], [-s, 0, c, z], [0, 0, 0, 1]]); m.box(0, 0, .03, 1.0, 1.05, .14, tim * .85, WOOD); m.box(0, .09, .08, .82, .86, .08, hx('#ffd98a'), -1, glow=.9); m.box(0, .09, .12, .06, .86, .05, tim * .7, -1); m.box(0, .49, .12, .82, .06, .05, tim * .7, -1)
        for k in (-1, 1): m.box(k * .72, .04, .08, .42, .96, .07, sc, PLANK)
        m.box(0, -.26, .22, 1.1, .24, .32, tim, WOOD); m.crown(0, .08, .24, .46, .12, 4, seed + int(x * 7), .42, (3, 0), lo=1.0, hi=1.3, tint=[(.95, .45, .6), (.5, .85, .35), (1., .8, .35), (.7, .6, 1.)][int(abs(x * 7 + seed)) % 4]); m.T = old
    win(-a * .68, y0 + .95, b, 0); win(a * .68, y0 + .95, b, 0); win(a, y0 + .95, 0.9, np.pi / 2); win(-a, y0 + .95, -.6, -np.pi / 2); win(0, y0 + .95, -b, np.pi)
    if h + pt > 4.6: old = m.T.copy(); win(0, y0 + h + .35, b, 0); m.T = old
for i, k in enumerate((dict(shut='#4a86a8', seed=0), dict(w=7.4, d=5.6, h=3.1, shut='#b8503e', seed=1), dict(w=5.2, d=4.6, h=2.7, shut='#6a9a58', seed=2))):
    m = M(); house(m, **k); add(f'home{i}', m); m = M(); house(m, **{**k, 'roof': 'tile', 'shut': ['#3f7f7a', '#5a6ab0', '#c08a30'][i], 'seed': i + 3}); add(f'amberh{i}', m); m = M(); house(m, **{**k, 'roof': 'snow', 'wall': 'log', 'shut': ['#9a4a3a', '#3f6f9a', '#4f8a6a'][i], 'seed': i + 6}); add(f'frost{i}', m); m = M(); house(m, **{**k, 'roof': 'slate', 'wall': 'plank', 'stilts': 1.5, 'shut': ['#e0a040', '#e07a5a', '#ffffff'][i], 'seed': i + 9}); add(f'sea{i}', m)
# ---------------------------------------------------------------- the big landmarks
m = M(); m.lathe([[3.3, -1], [3.1, 1.2], [2.3, 8.4]], hx('#fff0dc'), PLASTER, 12); m.lathe([[3.45, -1], [3.45, 1.3], [3.1, 1.5]], hx('#d8d0dc'), BRICK, 12); m.lathe([[2.9, 8.2], [2.9, 8.5], [1.6, 10.6], [.05, 12.0]], hx('#ff9a78'), SLATE, 12); m.box(0, 0, 3.0, 1.5, 2.5, .3, hx('#8a5a40'), WOOD); m.box(0, .1, 3.12, 1.2, 2.2, .2, hx('#3f7f7a'), PLANK)
for y, a in ((3.8, .6), (6.3, -.7), (4.5, 2.6)): r = 3.05 - y * .1; m.box(sin(a) * r, y, cos(a) * r, .8, 1., .2, hx('#ffd98a'), -1, ry=a, glow=.9)
m.tube([[0, 9.2, 1.2, .22], [0, 9.2, 3.5, .2]], hx('#8a5a40'), WOOD, 8); add('mill', m)
m = M()
for i in range(4):
    a = i * np.pi / 2; old = m.T.copy(); c, s = cos(a), sin(a); m.T = np.array([[c, -s, 0, 0], [s, c, 0, 0], [0, 0, 1, 0], [0, 0, 0, 1.]]); m.box(0, .2, 0, .2, 6.6, .16, hx('#8a5a40'), WOOD)
    for k in range(9): m.box(.72, 1.2 + k * .6, .02, 1.3, .09, .07, hx('#a87a58'), WOOD)
    m.box(1.36, 1.1, .02, .1, 5.1, .08, hx('#a87a58'), WOOD); m.quad([.1, 1.2, .07], [1.35, 1.2, .1], [1.35, 6.1, .1], [.1, 6.1, .07], hx('#fff4dc'), PLASTER); m.quad([1.35, 1.2, .06], [.1, 1.2, .03], [.1, 6.1, .03], [1.35, 6.1, .06], hx('#e8dcc4'), PLASTER); m.T = old
m.tube([[0, 0, -.2, .42], [0, 0, .3, .36]], hx('#7a4a34'), WOOD, 10); add('millsail', m)
m = M(); 
for i in range(6): r0, r1 = 3.0 - i * .22, 2.8 - i * .22; m.lathe([[r0, i * 2.6 - (i == 0)], [r1, i * 2.6 + 2.6]], hx('#fff6ea') if i % 2 == 0 else hx('#d8543f'), PLASTER, 14)
m.lathe([[2.5, 15.6], [2.6, 15.7], [2.6, 16.0], [1.2, 16.05]], hx('#8a7a88'), BRICK, 14); m.lathe([[1.15, 16], [1.15, 18.2]], hx('#ffe9a0'), -1, 10, glow=1.); m.lathe([[1.7, 18.2], [1.5, 18.6], [.1, 20.2]], hx('#d8543f'), SLATE, 14); m.box(0, 0, 2.9, 1.5, 2.4, .3, hx('#3f6f9a'), PLANK)
for i in range(12): a = i / 12 * TAU; m.tube([[sin(a) * 2.45, 16, cos(a) * 2.45, .05], [sin(a) * 2.45, 17, cos(a) * 2.45, .05]], hx('#5a4a58'), -1, 5)
m.lathe([[2.42, 16.95], [2.5, 17.02], [2.42, 17.08]], hx('#5a4a58'), -1, 14); add('lighthouse', m)
def tower(m, h, r, col, lay, seg=10, crown=True):
    m.lathe([[r * 1.18, -3], [r * 1.08, 1.], [r, h]], col, lay, seg, flat=True)
    if crown:
        m.lathe([[r, h], [r * 1.22, h + .5], [r * 1.22, h + 1.1]], col * .95, lay, seg, flat=True); m.lathe([[r * 1.22, h + 1.1], [.02, h + 1.1]], col * .8, lay, seg)
        for i in range(seg): a = (i + .5) / seg * TAU; m.box(sin(a) * r * 1.12, h + 1.1, cos(a) * r * 1.12, r * .42, .9, .5, col, lay, ry=a)
# fortress pieces
fc = hx('#b3adc6'); fd = hx('#8f88a6'); fl = hx('#ffb45e')
def quoins(m, x, z, y0, y1, s=1.0):   # big corner stones
    y = y0; k = 0
    while y < y1: a, b = (1.5, .9) if k % 2 else (.9, 1.5); m.box(x, y, z, a * s, .82, b * s, fc * (1.05 if k % 2 else .95), BRICK); y += .86; k += 1
def slit(m, x, y, z, ry, h=1.7, lit=True): m.box(x, y - .14, z, 1.0, h + .28, .26, fd * 1.1, BRICK, ry=ry); m.box(x + sin(ry) * .10, y, z + cos(ry) * .10, .42, h, .12, fl, -1, ry=ry, glow=.85 if lit else .1)
m = M(); m.box(0, -4, 0, 10.02, 12, 2.2, fc, BRICK); m.box(0, -4, 0, 10.02, 5.2, 2.7, fd, BRICK, taper=.96); m.box(0, 7.5, 0, 10.02, .5, 3.1, fd * 1.1, BRICK); m.box(0, 8.0, .95, 10.02, .45, 1.0, fc, BRICK); m.box(0, 8.0, -.25, 10.02, .12, 1.5, fd, COBBLE)
for k in range(4): m.box(-3.75 + k * 2.5, 8.4, 1.25, 1.35, 1.15, .5, fc * (1 + .05 * (-1) ** k), BRICK); m.box(-3.75 + k * 2.5, 9.55, 1.25, 1.5, .14, .64, fd, SLATE)
for k in range(9): m.box(-4.4 + k * 1.1, 7.05, 1.32, .34, .5, .42, fd, BRICK)
for x in (-5, 5): m.box(x, -4, .9, 1.5, 10.2, 1.5, fd, BRICK, taper=.72)
slit(m, -2.4, 3.4, 1.12, 0); slit(m, 2.4, 3.4, 1.12, 0); m.crown(3.6, 1.2, 1.4, .9, .5, 5, 4, .8, lo=.5, hi=.8, tint=(.5, .7, .4)); add('fwall', m)
m = M(); m.lathe([[4.3, -4], [4.0, 1.4], [3.5, 1.8]], fd, BRICK, 12, flat=True); m.lathe([[3.5, 1.8], [3.3, 13.4]], fc, BRICK, 12, flat=True)
for y in (5.2, 9.6): m.lathe([[3.42, y], [3.62, y + .12], [3.62, y + .42], [3.40, y + .54]], fd * 1.1, BRICK, 12, flat=True)
m.lathe([[3.3, 13.4], [4.1, 14.2], [4.1, 15.3], [3.5, 15.3], [3.5, 14.5], [0, 14.5]], fc, BRICK, 12, flat=True); [m.box(sin(a) * 3.82, 15.3, cos(a) * 3.82, 1.05, .95, .5, fc, BRICK, ry=a) for a in np.arange(12) * TAU / 12]
m.lathe([[3.0, 14.5], [2.9, 17.2]], fd, BRICK, 12, flat=True); m.lathe([[4.0, 16.9], [3.8, 17.3], [2.2, 20.4], [.9, 23.6], [.05, 26.2]], hx('#a8a4d2'), SLATE, 12, flat=True); m.lathe([[.12, 26], [.2, 26.4], [.05, 27.6]], hx('#e0b050'), -1, 6)
for a, y in ((0, 6.6), (2.1, 3.6), (4.2, 11), (1., 11), (5.2, 6.8)): slit(m, sin(a) * 3.36, y, cos(a) * 3.36, a)
m.quad([.1, 26.9, 0], [2.0, 26.6, .3], [2.0, 25.9, .3], [.1, 26.0, 0], hx('#7a4ab0')); m.quad([2.0, 26.6, .28], [.1, 26.9, -.02], [.1, 26.0, -.02], [2.0, 25.9, .28], hx('#5a3490')); add('ftower', m)
m = M()
for x in (-4.1, 4.1): m.lathe([[2.3, -4], [2.15, 1.0], [1.95, 1.3], [1.9, 11.4], [2.3, 12.0], [2.3, 12.9], [0, 12.9]], fc, BRICK, 10, flat=True, x=x); [m.box(x + sin(a) * 2.1, 12.9, cos(a) * 2.1, .8, .9, .4, fc, BRICK, ry=a) for a in np.arange(8) * TAU / 8]; slit(m, x, 5, 1.95, 0); slit(m, x, 8.6, 1.95, 0)
for k in range(9): a0 = np.pi * (k + .5) / 9; m.box(cos(a0) * 2.35, 4.35 + sin(a0) * 1.7 - .4, 0, 1.0, .95, 3.3, fd * (1.1 if k % 2 else .92), BRICK, rz=a0 - np.pi / 2)
m.box(0, 6.2, 0, 5.0, 4.6, 3.0, fc, BRICK); m.box(0, 10.8, 0, 5.6, .5, 3.6, fd, BRICK); [m.box(-1.8 + k * 1.8, 11.3, 1.4, 1.0, 1.0, .5, fc, BRICK) for k in range(3)]; [m.box(-1.75 + k * .58, 4.5, .3, .15, 1.9, .15, hx('#5a5468'), -1) for k in range(7)]; [m.box(0, y, .3, 3.9, .14, .18, hx('#5a5468'), -1) for y in (4.9, 5.7)]
m.lathe([[1.1, 7.6], [1.1, 7.61]], fc, -1, 6); m.box(0, 7.3, 1.52, 2.0, 2.0, .16, fd, BRICK); [m.tube([[cos(a) * .7, 8.3 + sin(a) * .7, 1.62, .10], [cos(a + .55) * .7, 8.3 + sin(a + .55) * .7, 1.62, .10]], hx('#b88cff'), -1, 5, glow=.7) for a in np.arange(12) * TAU / 12]; m.tube([[-.55, 7.75, 1.64, .10], [.55, 8.85, 1.64, .10]], hx('#b88cff'), -1, 5, glow=.7); add('fgate', m)
# the keep: a hall one can walk into
KW, KD, KH = 15.0, 12.0, 21.0; m = M(); T = 1.7
m.box(0, -4, 0, KW * 2 + 1.6, 4.16, KD * 2 + 1.6, fd, BRICK, taper=.99); m.quad([-KW, .17, KD], [KW, .17, KD], [KW, .17, -KD], [-KW, .17, -KD], hx('#a79fb6'), COBBLE)
def wall(x, z, w, d, y0=0., y1=KH): m.box(x, y0, z, w, y1 - y0, d, fc, BRICK)
wall(-(KW + 2.9) / 2 , KD - T / 2, KW - 2.9, T); wall((KW + 2.9) / 2, KD - T / 2, KW - 2.9, T); wall(0, KD - T / 2, 5.8, T, 7.2); wall(0, -KD + T / 2, KW * 2, T); wall(-KW + T / 2, 0, T, KD * 2 - T * 2); wall(KW - T / 2, 0, T, KD * 2 - T * 2)
for k in range(9): a0 = np.pi * (k + .5) / 9; m.box(cos(a0) * 2.95, 5.0 + sin(a0) * 2.2 - .5, KD - T / 2, 1.2, 1.1, T + .5, fd * (1.12 if k % 2 else .92), BRICK, rz=a0 - np.pi / 2)
[m.box(x, 0, KD - T / 2, .9, 5.0, T + .5, fd * 1.05, BRICK) for x in (-2.95, 2.95)]
for x in (-KW, KW):
    for z in (-KD, KD): m.box(x, -4, z, 3.6, KH + 7, 3.6, fc, BRICK, taper=.94); quoins(m, x + np.sign(x) * 1.5, z + np.sign(z) * 1.5, .2, 18, .8); m.box(x, KH + 3, z, 4.0, .6, 4.0, fd, BRICK); m.lathe([[2.7, KH + 3.5], [1.4, KH + 7.5], [.05, KH + 11]], hx('#a8a4d2'), SLATE, 8, flat=True, x=x, z=z)
m.box(0, KH - .3, 0, KW * 2 + 1.0, .7, KD * 2 + 1.0, fd, BRICK); [m.box(-KW + 2.8 + k * 2.44, KH + .4, z, 1.35, 1.3, .7, fc, BRICK) for k in range(11) for z in (-KD, KD)]; [m.box(x, KH + .4, -KD + 3 + k * 2.55, .7, 1.3, 1.35, fc, BRICK) for k in range(8) for x in (-KW, KW)]
m.lathe([[4.6, KH + .4], [4.3, KH + 11], [5.2, KH + 11.8], [5.2, KH + 13]], fc, BRICK, 10, flat=True, z=-3); m.lathe([[5.4, KH + 13], [3.0, KH + 18], [.05, KH + 25]], hx('#a8a4d2'), SLATE, 10, flat=True, z=-3)
for x in (-9.5, -5.6, 5.6, 9.5): [slit(m, x, y, KD + .04, 0, 2.6) for y in (5.2, 11.5)]
for z in (-6, 0, 6): [slit(m, sx * (KW + .04), 9.5, z, sx * np.pi / 2, 3.0) for sx in (-1, 1)]
# inside
for sx in (-1, 1):
    for z in (-7.2, -2.4, 2.4, 7.2):
        x = sx * 7.4; m.box(x, .1, z, 2.0, .8, 2.0, fd, BRICK); m.lathe([[.85, .9], [.72, 1.3], [.68, 9.0], [.95, 9.7], [1.15, 10.2]], fc * 1.08, RUIN, 10, x=x, z=z); m.box(x, 10.2, z, 2.4, .6, 2.4, fd, BRICK)
        m.tube([[x + sx * -.7, 4.4, z, .06], [x + sx * -1.05, 4.7, z, .05]], hx('#4a4458'), -1, 5); m.lathe([[.10, 4.6], [.26, 4.95], [.22, 5.0], [.02, 5.0]], hx('#4a4458'), -1, 8, x=x - sx * 1.1, z=z); m.lathe([[.17, 5.0], [.13, 5.35], [.01, 5.75]], fl, -1, 7, x=x - sx * 1.1, z=z, glow=1.)
    m.box(sx * 10.6, 10.8, 0, 5.8, .45, KD * 2 - T * 2, hx('#8a6a52'), PLANK); m.box(sx * 7.8, 11.25, 0, .16, .95, KD * 2 - T * 2, hx('#6a4a38'), WOOD); [m.box(sx * 7.4, 10.8, z, .3, 6.2, .3, hx('#6a4a38'), WOOD) for z in (-7.2, -2.4, 2.4, 7.2)]
    for z in (-6, 0, 6): m.box(sx * (KW - T - .02), 9.6, z, .12, 3.0, .5, hx('#cfe0ff'), -1, glow=.8)
    for z in (-4.8, 0, 4.8):   # hanging cloths
        x = sx * 7.55; q = [[x - sx * .02, 9.6, z - .8], [x - sx * .02, 9.6, z + .8], [x - sx * .02, 5.4, z + .8], [x - sx * .02, 5.4, z - .8]]; m.quad(*(q if sx > 0 else q[::-1]), hx('#5a3a88')); q2 = [[v[0] + sx * .04, v[1], v[2]] for v in q]; m.quad(*(q2[::-1] if sx > 0 else q2), hx('#42286a')); m.box(x, 9.55, z, .14, .14, 1.9, hx('#d8a848'), -1); m.box(x - sx * .05, 7.0, z, .04, 1.0, .16, hx('#e0b860'), -1); m.box(x - sx * .05, 7.42, z, .04, .16, .8, hx('#e0b860'), -1)
[m.box(0, KH - 1.6, z, KW * 2 - 3, .7, .55, hx('#6a4a38'), WOOD) for z in (-8, -4, 0, 4, 8)]; m.box(0, KH - .9, 0, KW * 2 - 3, .2, KD * 2 - 3, hx('#7a5a46'), PLANK)
for z in (-3.6, 4.2): m.lathe([[1.7, 9.0], [1.85, 9.1], [1.7, 9.2]], hx('#5a5468'), -1, 18, z=z); [m.lathe([[.09, 9.2], [.08, 9.5], [.0, 9.75]], fl, -1, 6, x=cos(a) * 1.75, z=z + sin(a) * 1.75, glow=1.) for a in np.arange(8) * TAU / 8]; [m.tube([[cos(a) * 1.7, 9.1, z + sin(a) * 1.7, .03], [0, 13, z, .03], ] , hx('#5a5468'), -1, 4) for a in np.arange(3) * TAU / 3]; m.tube([[0, 13, z, .04], [0, KH - 1.6, z, .04]], hx('#5a5468'), -1, 4)
m.box(0, .17, 3.2, 3.6, .035, 14.6, hx('#6a3f9a'), -1); [m.box(x, .19, 3.2, .14, .035, 14.6, hx('#d8a848'), -1) for x in (-1.62, 1.62)]
for k in range(3): m.box(0, .1 + k * .24, -7.2 + k * -.3, 10.4 - k * 1.3, .26, 5.8 - k * 1.0, fd * (1.05 + .08 * k), RUIN)
# behind the jar, a wall of stopped pipes
for k in range(15): x = -5.6 + k * .8; hh = 6.4 + 5.0 * np.exp(-(x / 2.6) ** 2); m.lathe([[.33, .3], [.33, hh], [.40, hh + .1], [.40, hh + .3], [.26, hh + .34]], hx('#b8b2d0') * (.9 + .1 * (k % 2)), -1, 9, x, -KD + T + .5); m.box(x, 2.6, -KD + T + .84, .34, .75, .1, hx('#9a66ff'), -1, glow=.8)
m.box(0, .3, -KD + T + .5, 13.0, 1.5, 1.3, hx('#6a4a58'), WOOD)
[m.box(x, .17, z, 1.6, .85, .9, hx('#8a6248'), PLANK) for x, z in ((-12, 7.5), (12, -4))]; add('fkeep', m)
m = M(); house(m, w=8.6, d=5.8, h=3.0, roof='slate', wall='brick', shut='#6a4a9a', seed=5); add('fhouse', m)
# steps up to the wall walk
m = M()
for k in range(26): m.box(0, -.4, 5.9 - k * .46, 2.4, .4 + (k + 1) * .345, .47, fc * (1.0 if k % 2 else .93), BRICK)
[m.box(x, -.4 + 0, 5.9 - k * .46 * 4 - .7, .3, 1.2 + (k * 4 + 2) * .345, 1.9, fd, BRICK) for x in (-1.3, 1.3) for k in range(7)]; add('fstair', m)
# a song shut in glass
m = M(); m.lathe([[.0, .0], [.55, .02], [.62, .10], [.50, .22]], hx('#d8a848'), -1, 14); m.lathe([[.46, .2], [.62, .55], [.66, .95], [.52, 1.35], [.30, 1.55], [.28, 1.72]], hx('#8fe8ff'), -1, 14, glow=.55); m.lathe([[.34, 1.66], [.36, 1.76], [.30, 1.9], [.12, 2.0], [.0, 2.02]], hx('#d8a848'), -1, 14); [m.tube([[cos(t * 2.2 + p) * .68, .2 + t * .34, sin(t * 2.2 + p) * .68, .035] for t in np.linspace(0, 4.2, 22)], hx('#ffd86a'), -1, 5, glow=.5) for p in (0, TAU / 3, 2 * TAU / 3)]; add('jar', m)
# the Silent Organ: pipes like a mountain range, and a round floor before it where he conducts
oc = hx('#b9aecb'); od_ = hx('#8b80a2'); gd = hx('#dca63e'); vio = hx('#9a5cff'); m = M(); CZ = 14.0; q = np.random.default_rng(12)
m.lathe([[33, -16], [29.5, -1.0], [28.4, .2]], od_, BRICK, 32, flat=True, z=CZ); m.lathe([[28.4, .2], [28.6, .9], [27.6, 1.15]], oc, BRICK, 32, flat=True, z=CZ)
for r0, r1, c, l in ((27.6, 23.4, oc * .95, COBBLE), (23.4, 22.8, gd * .8, -1), (22.8, 15.2, oc * .82, COBBLE), (15.2, 14.7, gd * .8, -1), (14.7, 6.4, oc * .95, COBBLE), (6.4, 6.0, gd * .8, -1), (6.0, 0.0, hx('#7a62a8'), RUIN)): m.lathe([[r0, 1.15 + (.012 if l < 0 else 0)], [r1, 1.15 + (.012 if l < 0 else 0)]], c, l, 40, z=CZ)
for k in range(24): # the staff lines and notes of a song that stopped
    a = k * TAU / 24; m.box(sin(a) * 19, 1.15, CZ + cos(a) * 19, .16, .03, 7.4, gd * .75, -1, ry=a); 
    if k % 2: m.lathe([[.62, 1.17], [.0, 1.19]], vio, -1, 10, sin(a + .13) * (16.5 + 2.6 * (k % 3)), CZ + cos(a + .13) * (16.5 + 2.6 * (k % 3)), glow=.6)
for p in (0, np.pi): m.tube([[cos(t + p) * 3.4 * (1 if 1 else 0), 1.17, CZ + (t / TAU - .5) * 10.6, .16] for t in np.linspace(0, TAU, 30)], gd, -1, 5, glow=.25)
for k in range(5): m.box(0, 1.15 - (k + 1) * .27 - .8, CZ + 27.4 + k * .62, 13 + k * 1.2, .8, 1.3, oc * (.95 + .05 * (k % 2)), BRICK)
for sx in (-1, 1): m.box(sx * 8.2, -2, CZ + 28.4, 2.2, 4.9, 3.4, od_, BRICK, taper=.86); m.lathe([[.9, 2.9], [1.25, 3.5], [1.1, 3.6], [.1, 3.5]], hx('#4c4658'), -1, 9, sx * 8.2, CZ + 28.4); m.lathe([[.7, 3.5], [.55, 4.3], [.05, 5.6]], vio, -1, 7, sx * 8.2, CZ + 28.4, glow=1.)
for k in range(14): # columns round the rim, some fallen
    a = .55 + k * (TAU - 1.1) / 13
    if abs(((a + np.pi) % TAU) - np.pi) > 2.5: continue
    x, z = sin(a) * 25.4, CZ + cos(a) * 25.4; hh = [7.5, 3.2, 7.5, 5.0][k % 4]; m.box(x, 1.1, z, 2.3, .6, 2.3, od_, BRICK, ry=a); m.lathe([[.85, 1.7], [.74, 2.2], [.70, 1.1 + hh]], oc, RUIN, 10, x, z)
    if hh > 7: m.box(x, 1.1 + hh, z, 2.0, .5, 2.0, od_, BRICK, ry=a); m.lathe([[.5, 1.6 + hh], [.7, 2.0 + hh], [.1, 2.0 + hh]], hx('#4c4658'), -1, 8, x, z); m.lathe([[.42, 2.0 + hh], [.3, 2.5 + hh], [.02, 3.3 + hh]], vio, -1, 7, x, z, glow=1.)
    else: m.rock((.8, .5, .7), oc, RUIN, k, 1, .2, at=(x * .93, 1.0, z - .6))
# the case: three carved steps, a keyboard for a giant
for k, (w, d, y0, hh) in enumerate(((46, 17, -3, 5.4), (38, 14, 2.4, 1.6), (30, 11, 4.0, 1.4))): m.box(0, y0, -20 - k * .9, w, hh, d, (od_, oc, od_)[k], BRICK, taper=.985); m.box(0, y0 + hh - .22, -20 - k * .9, w + .5, .3, d + .5, gd * .7, -1)
m.box(0, 2.4, -11.4, 9.0, 3.4, 3.2, hx('#6b4658'), WOOD); m.box(0, 5.8, -11.9, 9.4, .4, 3.4, hx('#8a5c5e'), WOOD); m.box(0, 5.9, -13.6, 9.4, 3.6, .5, hx('#6b4658'), WOOD)
for k in range(3):
    y, z = 4.7 + k * .55, -9.6 - k * .75; m.box(0, y, z, 8.2, .22, .9, hx('#fff4e2'), -1); [m.box(-3.9 + n * .41, y + .2, z - .15, .2, .12, .55, hx('#2c2434'), -1) for n in range(20) if n % 7 not in (2, 6)]
m.box(0, 2.4, -7.4, 4.6, 1.0, 1.2, hx('#7a5058'), WOOD); [m.tube([[sx * 5.6, 2.4, -9.2, .3], [sx * 5.6, 7.4, -9.2, .22]], gd, -1, 8) for sx in (-1, 1)]; [m.lathe([[.42, 7.4], [.3, 7.9], [.02, 8.6]], vio, -1, 7, sx * 5.6, -9.2, glow=1.) for sx in (-1, 1)]
def pipe(x, z, r, y0, y1, c, mouth=True, f=0.):
    m.lathe([[r * .55, y0], [r, y0 + r * 2.2], [r, y1], [r * 1.22, y1 + .25], [r * 1.22, y1 + .7], [r * .82, y1 + .8], [r * .8, y1 - 1.2]], c, -1, 12, x, z)
    m.lathe([[r * 1.05, y0 + r * 5.6], [r * 1.16, y0 + r * 5.9], [r * 1.05, y0 + r * 6.2]], gd, -1, 12, x, z); m.lathe([[r * 1.04, y0 + (y1 - y0) * .72], [r * 1.12, y0 + (y1 - y0) * .72 + .2], [r * 1.04, y0 + (y1 - y0) * .72 + .4]], gd, -1, 12, x, z)
    if mouth: m.box(x + sin(f) * r * .92, y0 + r * 2.6, z + cos(f) * r * .92, r * 1.1, r * 2.2, r * .22, vio, -1, ry=f, glow=1.); m.tri([x + sin(f) * r * 1.06 - cos(f) * r * .6, y0 + r * 4.9, z + cos(f) * r * 1.06 + sin(f) * r * .6], [x + sin(f) * r * 1.06 + cos(f) * r * .6, y0 + r * 4.9, z + cos(f) * r * 1.06 - sin(f) * r * .6], [x + sin(f) * r * 1.04, y0 + r * 6.6, z + cos(f) * r * 1.04], hx('#5b4f78'))
sil = lambda q_: hx('#c3bcdc') * q_
for k in range(17): x = -13.6 + k * 1.7; pipe(x, -15.4 - abs(x) * .05, .74, 5.6, 17 + 15 * np.exp(-(x / 5.2) ** 2) + 5 * np.exp(-((abs(x) - 12) / 2.5) ** 2), sil(.92 + .12 * (k % 2)))
for k in range(12): x = -17.6 + k * 3.2; pipe(x, -18.6 - abs(x) * .04, 1.35, 4.6, 26 + 26 * np.exp(-(x / 7.5) ** 2), sil(.84 + .10 * (k % 2)))
for sx in (-1, 1):
    for k in range(7): a = .25 + k * .24; x, z = sx * (20 + sin(a) * 7), -17 + (1 - cos(a)) * 9; pipe(x, z, 1.15 - .06 * k, 1.0, 44 - k * 4.6 + q.uniform(-1.5, 1.5), sil(.80 + .12 * (k % 2)), f=-sx * a * .8)
    m.box(sx * 22, -3, -19, 9, 7.5, 9, od_, BRICK, taper=.9)
    for k in range(4): x = sx * (4.4 + k * 5.4); m.tube([[x, 5.5, -13.8, .32], [x + sx * .8, 12, -13.6, .24], [x + sx * 2.7, 15.4 - k * .6, -13.7, .2], [x + sx * 5.2, 12.4 - k * .8, -13.7, .10]], gd * .85, -1, 7)
# the crest: a great silent eye
m.lathe([[.1, 0], [.1, .1]], gd, -1, 4, 0, -30)
for r, t in ((4.6, .5), (3.5, .22)): m.tube([[cos(a) * r, 30 + sin(a) * r, -14.0, t] for a in np.linspace(0, TAU, 30)], gd, -1, 7)
for k in range(12): a = k * TAU / 12; m.tube([[cos(a) * 1.1, 30 + sin(a) * 1.1, -14.0, .14], [cos(a) * 3.5, 30 + sin(a) * 3.5, -14.0, .10]], gd, -1, 5)
m.rock((1.15, 1.15, .6), vio, -1, 1, 2, .02, False, (0, 30, -13.9), 1.); 
[m.tube([[cos(a) * 4.9, 30 + sin(a) * 4.9, -14, .3], [cos(a) * 7.4, 30 + sin(a) * 7.4, -14, .03]], gd, -1, 6) for a in np.arange(10) * TAU / 10]
KIT['organ'] = m; add('organ', m)
# ---------------------------------------------------------------- ruins, shrines and stones
rc = hx('#d6d8cc'); m = M(); m.box(0, -.5, 0, 1.9, .9, 1.9, rc, RUIN); m.lathe([[.62, .4], [.56, 2.4], [.60, 5.0]], rc, RUIN, 10); m.box(0, 5, 0, 1.6, .5, 1.6, rc, RUIN); add('pillar', m); m = M(); m.box(0, -.5, 0, 1.9, .9, 1.9, rc, RUIN); m.lathe([[.62, .4], [.56, 1.8], [.5, 2.3], [.1, 2.7]], rc, RUIN, 10); m.tube([[.9, .45, 1.2, .55], [1.6, .4, 3.0, .55]], rc, RUIN, 10); add('pillarb', m)
m = M(); m.box(-2.4, -.6, 0, 1.3, 5.2, 1.3, rc, RUIN); m.box(2.4, -.6, 0, 1.3, 5.2, 1.3, rc, RUIN)
for i in range(7): a0, a1 = np.pi - i / 7 * np.pi, np.pi - (i + 1) / 7 * np.pi; a = (a0 + a1) / 2; m.box(cos(a) * 2.4, 4.5 + sin(a) * 1.9 - .4, 0, 1.15, 1.0, 1.4, rc * (.9 + .1 * (i % 2)), RUIN, rz=a - np.pi / 2)
m.crown(-2.3, 4.9, .2, .8, .4, 5, 2, .9, lo=.6, hi=.9, tint=(.45, .8, .35)); add('arch', m)
m = M(); [m.box(-3.4 + i * 1.7, -.6, 0, 1.75, h, .9, rc * (.92 + .08 * (i % 2)), RUIN) for i, h in enumerate((3.4, 2.9, 1.7, 2.3, 1.2))]; m.rock((.7, .5, .6), rc, RUIN, 2, 1, .2, at=(1.6, -.2, 1.2)); add('ruinwall', m)
for i, (h, w) in enumerate(((3.8, 1.3), (3.1, 1.5), (4.6, 1.2))): m = M(); m.rock((w * .62, h * .56, w * .42), hx('#cfc8c4'), FACE, 40 + i, 2, .16, sink=.18); [m.box(-.2 + .13 * k, 1.2 + k * .42, w * .40, .3, .07, .06, hx('#7cf0e0'), -1, glow=.7, rz=.5 * (-1) ** k) for k in range(4)]; add(f'menhir{i}', m)
# a song shrine: where one may rest, save and travel from
m = M(); m.lathe([[3.4, -.8], [3.2, .35], [2.9, .4]], rc, RUIN, 8, flat=True); m.lathe([[2.9, .4], [.02, .42]], rc * .95, COBBLE, 8); m.lathe([[1.3, .4], [1.15, .9], [.9, 1.0]], rc, RUIN, 8, flat=True); m.lathe([[.9, 1.0], [.02, 1.02]], rc, RUIN, 8)
for k in range(2):
    pts = [[cos(t * 1.15 + k * np.pi) * .55, 1.0 + t * .52, sin(t * 1.15 + k * np.pi) * .55, .12] for t in np.linspace(0, 7.4, 34)]; m.tube(pts, hx('#e8b84a') if k else hx('#5fd0e8'), -1, 7, True, .35)
for i in range(12): t = .5 + i * .58; a = t * 1.15; y = 1.0 + t * .52; m.tube([[cos(a) * .5, y, sin(a) * .5, .05], [-cos(a) * .5, y, -sin(a) * .5, .05]], [hx('#ff6a5c'), hx('#ffd04a'), hx('#5aa8ff'), hx('#6ae080')][i % 4], -1, 5, False, .9)
for i in range(4): a = i * np.pi / 2 + np.pi / 4; m.box(sin(a) * 2.5, .3, cos(a) * 2.5, .5, 1.3, .5, rc, RUIN, ry=a, taper=.7); m.rock((.2, .26, .2), hx('#8ff0ff'), -1, 1, 1, .05, False, (sin(a) * 2.5, 1.62, cos(a) * 2.5), 0)
add('shrine', m)
m = M(); m.lathe([[1.7, -.8], [1.65, .25], [1.4, .3]], rc, RUIN, 6, flat=True); m.lathe([[1.4, .3], [.02, .32]], rc, RUIN, 6); m.lathe([[.55, .3], [.42, 1.0], [.6, 1.15]], rc * .95, RUIN, 6, flat=True); m.lathe([[.6, 1.15], [.02, 1.2]], rc, RUIN, 6); add('pedestal', m)
# ---------------------------------------------------------------- small things people made
wd, wd2 = hx('#b98a62'), hx('#8a5f44'); iron = hx('#5b5568')
m = M(); m.lathe([[.30, -.45], [.40, -.2], [.43, 0], [.40, .2], [.30, .45]], wd, PLANK, 12); [m.lathe([[r - .01, y - .05], [r + .03, y], [r - .01, y + .05]], iron, -1, 12) for r, y in ((.355, -.32), (.355, .32), (.42, .06))]; m.lathe([[.30, .45], [.02, .43]], wd * .8, PLANK, 12); m.lathe([[.02, -.45], [.30, -.45]], wd * .6, PLANK, 12); add('barrel', m)
m = M(); m.box(0, -.4, 0, .74, .74, .74, wd, PLANK); [m.box(x, -.42, z, .12, .8, .12, wd2, WOOD) for x in (-.35, .35) for z in (-.35, .35)]; [m.box(0, y, z, .8, .12, .08, wd2, WOOD) for y in (-.42, .27) for z in (-.38, .38)]; [m.box(x, y, 0, .08, .12, .8, wd2, WOOD) for y in (-.42, .27) for x in (-.38, .38)]; add('crate', m)
m = M(); cl = hx('#b9714c'); m.lathe([[.0, -.3], [.135, -.3], [.150, -.285], [.145, -.265], [.215, -.17], [.262, -.06], [.276, .03], [.262, .11], [.222, .185], [.180, .225], [.166, .250], [.172, .285], [.205, .315], [.214, .330], [.205, .340], [.186, .334], [.160, .300], [.150, .255], [.165, .215]], cl, -1, 22); m.lathe([[.166, .215], [.235, .12], [.250, .0], [.20, -.15], [.0, -.20]], cl * .10, -1, 16) # an old wine jar: a turned foot, a thin lip, dark inside
m.lathe([[.2665, -.045], [.2725, -.035], [.2745, -.025]], cl * .55, -1, 22); m.lathe([[.2775, .015], [.2795, .03], [.2760, .048]], hx('#d9c39a') * .8, -1, 22); m.lathe([[.2665, .098], [.2640, .110], [.2590, .122]], cl * .55, -1, 22)
for s_ in (-1, 1): m.tube([[s_ * .200, .300, 0, .019], [s_ * .262, .292, 0, .018], [s_ * .300, .245, 0, .018], [s_ * .302, .180, 0, .019], [s_ * .262, .115, 0, .022]], cl * .92, -1, 7)
add('pot', m)
m = M(); m.lathe([[.14, 0], [.27, .10], [.31, .26], [.27, .42], [.22, .47], [.27, .52], [.24, .54]], hx('#3f6fb4'), -1, 14); m.lathe([[.315, .20], [.325, .25], [.315, .30]], hx('#fff4dc'), -1, 14); m.lathe([[.24, .52], [.20, .60], [.12, .68], [.02, .72]], hx('#ffffff') * 1.15, -1, 14); [m.rock((.05, .045, .05), hx('#ffffff') * 1.15, -1, i, 1, .1, False, (cos(i * 1.7) * .15, .60 + (i % 3) * .03, sin(i * 1.7) * .15), 0) for i in range(6)]; add('saltpot', m)
m = M(); [m.rock((.17, .27, .17), hx('#f08a2c') * (1 if i % 2 else .88), -1, i, 1, .03, False, (cos(i / 8 * TAU) * .16, -.27, sin(i / 8 * TAU) * .16), 0) for i in range(8)]; m.tube([[0, .2, 0, .06], [.05, .36, .02, .04]], hx('#6a8a3c'), -1, 6); add('pumpkin', m)
m = M(); m.rock((.34, .30, .32), hx('#b8b0b0'), FACE, 7, 2, .2, sink=1.); add('stone', m); m = M(); m.rock((.12, .12, .12), hx('#e8453c'), -1, 1, 2, .02, False, sink=1.); m.tube([[0, .1, 0, .014], [.02, .19, 0, .01]], wd2, -1, 5); add('apple', m); m = M(); m.rock((.15, .16, .15), hx('#7a5236'), BARK, 1, 2, .03, False, sink=1.); add('coconut', m)
m = M(); m.box(0, 0, 0, 1.1, .5, .7, hx('#a8623c'), PLANK); [m.box(x, -.01, 0, .1, .54, .76, hx('#e8b84a'), -1) for x in (-.5, .5, 0)]; m.box(0, .3, .36, .2, .24, .08, hx('#ffd86a'), -1); add('chest', m); m = M(); 
for i in range(6): a0, a1 = i / 6 * np.pi, (i + 1) / 6 * np.pi; q0, q1 = [[-.55, sin(a) * .32, .35 - .35 + cos(a) * .35 + .35] for a in (a0, a1)]; q0[2] -= .35 * 0; m.quad([-.55, sin(a0) * .32, cos(a0) * .35 + .35], [.55, sin(a0) * .32, cos(a0) * .35 + .35], [.55, sin(a1) * .32, cos(a1) * .35 + .35], [-.55, sin(a1) * .32, cos(a1) * .35 + .35], hx('#a8623c'), PLANK); [m.box(x, sin((a0 + a1) / 2) * .33 - .06, cos((a0 + a1) / 2) * .36 + .35, .11, .1, .2, hx('#e8b84a'), -1, rx=0) for x in (-.5, .5, 0)]
for x, s in ((-.55, -1), (.55, 1)): [m.tri(*( [[x, 0, .35], [x, sin(a) * .32, cos(a) * .35 + .35], [x, sin(b) * .32, cos(b) * .35 + .35]] if s > 0 else [[x, 0, .35], [x, sin(b) * .32, cos(b) * .35 + .35], [x, sin(a) * .32, cos(a) * .35 + .35]]), hx('#8a4a2c'), PLANK) for a, b in zip(np.linspace(np.pi, 0, 7)[:-1], np.linspace(np.pi, 0, 7)[1:])]
add('chestlid', m)
m = M(); m.lathe([[.16, -.3], [.13, .2], [.08, .3], [.07, 3.0]], iron, -1, 8); m.tube([[0, 2.95, 0, .05], [.1, 3.25, 0, .05], [.45, 3.35, 0, .045], [.62, 3.15, 0, .04]], iron, -1, 6); m.lathe([[.05, 3.1], [.24, 2.98], [.2, 2.9]], iron, -1, 6, .62); m.lathe([[.17, 2.9], [.14, 2.42]], hx('#ffd27a'), -1, 6, .62, glow=1.); m.lathe([[.19, 2.42], [.05, 2.34]], iron, -1, 6, .62); add('lamp', m)
m = M(); [m.box(x, -.4, 0, .16, 1.5, .16, wd2, WOOD) for x in (-1.25, 1.25)]; [m.box(0, y, .02, 2.6, .13, .08, wd, WOOD, rz=.01) for y in (.35, .78)]; add('fence', m)
m = M(); m.lathe([[1.0, -.6], [1.0, .8], [.78, .82], [.78, 0]], hx('#d8d0dc'), BRICK, 12, flat=True); m.lathe([[.78, .3], [.02, .3]], hx('#3f8fd0'), -1, 12); [m.box(x, .3, 0, .16, 2.2, .16, wd2, WOOD) for x in (-.95, .95)]; m.tube([[-1.05, 2.1, 0, .08], [1.05, 2.1, 0, .08]], wd, WOOD, 7)
for s in (-1, 1): u = [[-1.4, 2.2, s * 1.0], [1.4, 2.2, s * 1.0], [1.4, 3.1, 0], [-1.4, 3.1, 0]]; m.quad(*(u if s > 0 else [u[1], u[0], u[3], u[2]]), hx('#ffe2a8'), THATCH); m.quad(*((u if s < 0 else [u[1], u[0], u[3], u[2]])), hx('#a88a58'), THATCH)
add('well', m)
for i, (c1, c2) in enumerate((('#e2503f', '#fff4e4'), ('#3f7fd0', '#fff4e4'), ('#f0a830', '#fff4e4'))):
    m = M(); m.box(0, 0, 0, 2.9, .85, 1.1, wd, PLANK); [m.box(x, 0, z, .12, 2.5, .12, wd2, WOOD) for x in (-1.45, 1.45) for z in (-.75, .75)]
    for k in range(8): x0, x1 = -1.65 + k * .4125, -1.65 + (k + 1) * .4125; c = hx(c1 if k % 2 == 0 else c2); m.quad([x0, 2.35, 1.15], [x1, 2.35, 1.15], [x1, 2.95, -.85], [x0, 2.95, -.85], c); m.quad([x1, 2.34, 1.15], [x0, 2.34, 1.15], [x0, 2.94, -.85], [x1, 2.94, -.85], c * .6); m.quad([x0, 2.05, 1.17], [x1, 2.05, 1.17], [x1, 2.35, 1.15], [x0, 2.35, 1.15], c)
    for k in range(14): c = [hx('#e8453c'), hx('#f0a030'), hx('#7ac04a'), hx('#f6d860')][(k + i) % 4]; m.rock((.13, .13, .13), c, -1, k, 1, .02, False, (-1.2 + (k % 7) * .4, .86, -.2 + .35 * (k // 7)), 0)
    add(f'stall{i}', m)
m = M(); m.box(0, -.3, 0, .16, 2.7, .16, wd2, WOOD); [m.box(.45 * s, y, .1, 1.2, .3, .07, wd, PLANK, ry=.12 * s) for s, y in ((1, 1.9), (-1, 1.5))]; add('sign', m)
m = M(); [m.box(0, .0, -1.7 + i * .43, 2.6, .12, .40, wd * (.9 + .12 * (i % 3) / 2), PLANK) for i in range(9)]; [m.tube([[x, -7, z, .16], [x, .55, z, .15]], wd2, WOOD, 7) for x in (-1.3, 1.3) for z in (-1.5,)]; [m.lathe([[.17, .3], [.18, .38], [.17, .46]], hx('#fff0d8'), -1, 7, x, -1.5) for x in (-1.3, 1.3)]; add('dock', m)
m = M(); n = 14
for i in range(n): t = (i + .5) / n; z = (t - .5) * 12; y = sin(t * np.pi) * .9; m.box(0, y, z, 3.0, .14, .80, wd * (.9 + .12 * (i % 3) / 2), PLANK, rx=-cos(t * np.pi) * .22)
for x in (-1.5, 1.5): m.tube([[x, sin(t * np.pi) * .9 + 1.0, (t - .5) * 12, .08] for t in np.linspace(0, 1, 9)], wd2, WOOD, 6); [m.box(x, sin(t * np.pi) * .9 - .3, (t - .5) * 12, .14, 1.4, .14, wd2, WOOD) for t in np.linspace(0, 1, 7)]; m.tube([[x * .85, sin(t * np.pi) * .9 - .15, (t - .5) * 12, .16] for t in np.linspace(0, 1, 9)], wd2, WOOD, 6)
add('bridge', m)
m = M(); [m.tube([[cos(a) * .55, .1, sin(a) * .55, .09], [-cos(a) * .1, .28, -sin(a) * .1, .07]], wd2, BARK, 6) for a in np.arange(5) * 1.257]; [m.rock((.2, .16, .2), hx('#a8a0a8'), FACE, i, 1, .2, at=(cos(i * .785) * .85, -.05, sin(i * .785) * .85)) for i in range(8)]; add('campfire', m)
m = M(); N = 7
for sx in (-1, 1): # canvas that sags between its poles, striped, turned back at the mouth
    for a in range(N):
        for b in range(6):
            P_ = lambda i, k: [sx * (1.95 * (1 - k / 6) + .05) * (1 - .10 * sin(np.pi * k / 6)), 2.45 * (k / 6) - .16 * sin(np.pi * k / 6) * 1.0 - .10 * sin(np.pi * i / N) * (k / 6), -1.9 + 3.8 * i / N]
            q = [P_(a, b), P_(a + 1, b), P_(a + 1, b + 1), P_(a, b + 1)]; c = (hx('#c98f52') if a % 2 else hx('#e4bd84')) * (.80 + .24 * b / 5); m.quad(*(q[::-1] if sx > 0 else q), c); q = [[v[0] - sx * .03, v[1] - .03, v[2]] for v in q]; m.quad(*(q if sx > 0 else q[::-1]), c * .5)
    m.tube([[sx * 1.98, .02, -1.95, .05], [sx * 1.98, .02, 1.95, .05]], wd2, WOOD, 5); [m.tube([[sx * 1.0, 1.25, z, .02], [sx * 2.9, -.05, z * 1.15, .02]], hx('#d8c8a0'), -1, 4) for z in (-1.7, 1.7)]
    q = [[sx * 1.9, .05, 1.9], [sx * 1.0, .05, 2.25], [sx * .42, 1.5, 2.1], [sx * .12, 2.3, 1.95]]; m.quad(*(q if sx > 0 else q[::-1]), hx('#b07840')); m.quad(*(q[::-1] if sx > 0 else q), hx('#7a5028'))
m.tri([1.9, 0, -1.88], [-1.9, 0, -1.88], [0, 2.35, -1.88], hx('#b88048')); [m.tube([[-.18, 2.75, z, .05], [2.0, -.1, z, .065]], wd2, WOOD, 6) or m.tube([[.18, 2.75, z, .05], [-2.0, -.1, z, .065]], wd2, WOOD, 6) for z in (-1.92, 1.92)]; m.tube([[0, 2.52, -2.1, .06], [0, 2.52, 2.1, .06]], wd2, WOOD, 6)
m.box(-.7, 0, -.3, .9, .16, 2.4, hx('#8a5a88'), -1); m.box(-.7, .14, -1.25, .7, .14, .4, hx('#e8dcc8'), -1); m.box(.8, 0, -1.2, .7, .5, .6, wd, PLANK); add('tent', m)
m = M(); [m.tube([[x, -.4, z, .22], [x * .8, 9.2, z * .8, .16]], wd2, WOOD, 8) for x in (-2, 2) for z in (-2, 2)]; m.box(0, 9.0, 0, 4.8, .2, 4.8, wd, PLANK); [m.tube([[a, 9.9, b, .07], [c, 9.9, d, .07]], wd2, WOOD, 5) for a, b, c, d in ((-2.3, -2.3, 2.3, -2.3), (2.3, -2.3, 2.3, 2.3), (-2.3, 2.3, -2.3, -2.3), (-2.3, 2.3, -.6, 2.3), (.6, 2.3, 2.3, 2.3))]; [m.box(x, 9.1, z, .14, 1.9 if 1 else 1, .14, wd2, WOOD) for x in (-2.3, 2.3) for z in (-2.3, 2.3)]; m.lathe([[3.6, 10.9], [.05, 13.2]], hx('#ffe2a8'), THATCH, 4, flat=True); m.lathe([[.05, 11.0], [3.6, 10.9]], hx('#9a7a48'), THATCH, 4, flat=True); m.box(0, -.3, 2.50, .76, 9.46, .06, wd2 * .8, PLANK); [m.box(0, .3 + i * .42, 2.60, .74, .08, .12, wd * (.85 + .3 * (i % 3) / 2), WOOD, rz=.02 * ((i * 7) % 3 - 1)) for i in range(21)]; [m.tube([[x, -.3, 2.60, .07], [x, 9.95, 2.58, .06]], wd2, WOOD, 6) for x in (-.40, .40)]; add('watchtower', m)
m = M(); m.lathe([[.9, 0], [.9, .12]], iron, -1, 12); m.lathe([[.9, 2.0], [.1, 2.7]], iron, -1, 12); [m.tube([[cos(a) * .85, .1, sin(a) * .85, .04], [cos(a) * .85, 2.0, sin(a) * .85, .04]], iron, -1, 5) for a in np.arange(10) * .628]; add('cage', m)
m = M(); m.tube([[0, -.3, 0, .09], [0, 4.6, 0, .06]], wd2, WOOD, 7); m.lathe([[.0, 4.95], [.12, 4.75], [.05, 4.6]], hx('#e0b050'), -1, 7); m.tube([[-.12, 4.25, 0, .045], [1.32, 4.25, 0, .045]], wd2, WOOD, 6); vb = [hx('#6d46a8'), hx('#4b2d7c')]
for k in (0, 1):
    z = .03 if k == 0 else -.03; f = lambda *q: m.quad(*(q if k == 0 else q[::-1]), q_c)
    for r_ in range(6):
        q_c = vb[k] * (.86 + .22 * (r_ % 2)); y1, y0 = 4.2 - r_ * .44, 4.2 - (r_ + 1) * .44; b0, b1 = .10 * sin(r_ * 1.1), .10 * sin((r_ + 1) * 1.1); f([.06, y0, z + b1], [1.24, y0, z + b1], [1.24, y1, z + b0], [.06, y1, z + b0])
    for x0, x1 in ((.06, .46), (.46, .84), (.84, 1.24)): q_c = vb[k] * .8; t_ = [[x0, 1.56, z + .03], [x1, 1.56, z + .03], [(x0 + x1) / 2, 1.16 - .14 * (x0 > .4) * (x1 < 1), z + .08]]; m.tri(*(t_ if k == 0 else t_[::-1]), q_c)
[m.tube([[.65 + cos(a) * .34, 3.05 + sin(a) * .34, .13, .045], [.65 + cos(a + .56) * .34, 3.05 + sin(a + .56) * .34, .13, .045]], hx('#e8c468'), -1, 5) for a in np.arange(12) * TAU / 12]; m.tube([[.36, 2.78, .13, .045], [.94, 3.32, .13, .045]], hx('#e8c468'), -1, 5); add('banner', m)
# Asa's room, open above so that one can look in
m = M(); m.box(0, -.3, 0, 6.6, .3, 6.2, hx('#e0b48a'), PLANK); wl = hx('#fff0d8'); tm = hx('#8a5a40')
for x, z, w, d in ((0, -3.0, 6.6, .2), (-3.2, 0, .2, 6.2), (3.2, 0, .2, 6.2)): m.box(x, 0, z, w, 3.0, d, wl, PLASTER); m.box(x, 0, z, w + .06, .18, d + .06, tm, WOOD); m.box(x, 2.9, z, w + .1, .2, d + .1, tm, WOOD)
for x in (-1.98, 1.98): m.box(x * 1.0, 0, 3.0, 2.64, 3.0, .2, wl, PLASTER); m.box(x, 2.9, 3.0, 2.3, .2, .3, tm, WOOD)
m.box(0, 2.3, 3.0, 2.3, .8, .2, wl, PLASTER); m.box(0, 0, 3.02, 1.2, 2.25, .12, hx('#b5563c'), PLANK); [m.box(x, 0, 3.0, .16, 2.35, .3, tm, WOOD) for x in (-.68, .68)]
[m.box(x, 0, z, .2, 3.0, .2, tm, WOOD) for x in (-3.15, 3.15) for z in (-2.95, 0, 2.95)]
m.box(-2.15, .0, -1.75, 1.5, .42, 2.3, hx('#b07a52'), PLANK); m.box(-2.15, .42, -1.75, 1.36, .16, 2.16, hx('#fff6e8'), -1); m.box(-2.15, .50, -1.30, 1.44, .12, 1.36, hx('#3f6fb0'), -1); [m.box(-2.15, .625, -1.84 + k * .27, 1.45, .012, .05, hx('#f0c860'), -1) for k in range(5)]; m.box(-2.15, .56, -2.55, 1.0, .16, .42, hx('#fffdf6'), -1); m.box(-2.15, 0, -2.9, 1.6, 1.2, .12, tm, WOOD)
m.box(1.9, .72, 1.4, 1.5, .10, 1.0, hx('#c79468'), PLANK); [m.box(1.9 + x, 0, 1.4 + z, .1, .72, .1, tm, WOOD) for x in (-.65, .65) for z in (-.4, .4)]; m.lathe([[.0, .82], [.16, .82], [.2, .92], [.19, .93], [.14, .86], [.0, .86]], hx('#7ab0d8'), -1, 14, 1.6, 1.3); m.rock((.12, .10, .12), hx('#e8a050'), -1, 1, 2, .05, False, (2.3, .80, 1.5), 0); m.rock((.08, .08, .08), hx('#e2473c'), -1, 1, 2, .02, False, (1.6, .86, 1.3), 0)
m.box(2.6, 0, -2.4, .9, 1.9, .6, hx('#b98a62'), PLANK); [m.box(2.6, .3 + k * .55, -2.08, .8, .06, .1, tm, WOOD) for k in range(3)]; [m.box(2.3 + k * .13, 1.92, -2.4, .1, .30 + .05 * (k % 2), .3, hx(['#c8503c', '#3f7fa0', '#e0b040', '#5a9a5a'][k % 4]), -1) for k in range(5)]
m.lathe([[1.5, .005], [1.45, .03], [.0, .035]], hx('#c8543c'), -1, 22, .3, .3); m.lathe([[1.15, .036], [1.1, .042], [0, .043]], hx('#f2d8a0'), -1, 22, .3, .3); m.lathe([[.8, .044], [.78, .05], [0, .051]], hx('#3f6fb0'), -1, 22, .3, .3)
for x, z, ry in ((3.1, -.9, -np.pi / 2), (-.4, -2.9, 0)): c, sn = cos(ry), sin(ry); old = m.T.copy(); m.T = np.array([[c, 0, sn, x], [0, 1, 0, 1.2], [-sn, 0, c, z], [0, 0, 0, 1.]]); m.box(0, 0, .02, 1.2, 1.2, .14, tm, WOOD); m.box(0, .1, .06, 1.0, 1.0, .1, hx('#cfeaff'), -1, glow=.9); m.box(0, .1, .1, .06, 1.0, .08, tm, WOOD); m.box(0, .57, .1, 1.0, .06, .08, tm, WOOD); m.T = old
m.box(0, 3.05, 0, 6.6, .15, 6.2, hx('#c79468'), PLANK); [m.box(x, 2.82, 0, .22, .24, 6.0, tm, WOOD) for x in (-2, 0, 2)]; [m.box(x, 0, z, .5, .5, .5, hx('#b07a52'), PLANK) for x, z in ((1.2, 2.3), (2.7, 2.2))]; m.lathe([[.0, 1.86], [.10, 1.86], [.16, 2.02], [.05, 2.14], [.03, 2.8]], hx('#ffd27a'), -1, 10, .2, .4, glow=.9)
add('room', m)
# great natural arch for the canyon, ice spires, a wreck for the shore
m = M(); 
for i in range(15): t = i / 14; a = np.pi * t; r = 3.4 + 1.6 * abs(t - .5) * 2; m.rock((r, r * 1.05, r * 1.1), hx('#e08a5c') * (.88 + .16 * (i % 2)), FACE, 60 + i, 2, .3, at=(cos(a) * 15, sin(a) * 15 - 3, 0), sink=1.)
add('rockarch', m); m = M(); [m.tube([[x, -1, z, r], [x + tx * .6, h * .6, z, r * .72], [x + tx, h, z, .02]], hx('#d8f2ff'), ICE, 6, False, .12) for x, z, r, h, tx in ((0, 0, 1.1, 8, .4), (1.7, .5, .8, 5.2, .9), (-1.6, .3, .7, 4.4, -.7), (.3, -1.5, .7, 5.6, 0))]; add('icespire', m)
m = M(); [m.tube([[sin(a) * 2.2 if 0 else -2.1, 2.4, z, .14], [-1.6, .5, z, .17], [0, -.2, z, .2], [1.6, .5, z, .17], [2.1, 2.4 - (i % 3) * .7, z, .13]], wd2, WOOD, 6) for i, z in enumerate(np.linspace(-5, 5, 9)) for a in (0,)]; m.tube([[0, -.3, -6.5, .25], [0, -.4, 0, .28], [0, 1.6, 6.8, .22]], wd2, WOOD, 7); [m.quad([-1.95 - .02, y, -4.6], [-1.95, y, 2.0 - k], [-2.05, y + .4, 2.0 - k], [-2.07, y + .4, -4.6], wd, PLANK) for k, y in enumerate((.9, 1.4, 1.9))]; m.tube([[.2, -.2, -1, .22], [1.8, 7.6, -1.6, .13]], wd2, WOOD, 7); add('wreck', m)
def lf(m, a, ln, w, bend, col, at=(0, 0, 0), up=.5):   # a broad curved leaf
    d, sd = np.array([cos(a), 0, sin(a)]), np.array([-sin(a), 0, cos(a)]); pr = None; at = np.array(at, 'f8')
    for k in range(5): t = k / 4; c = at + d * ln * t + [0, up * t - bend * t * t, 0]; ww = w * np.sin(np.pi * min(.98, t * .86 + .10)) * (1 if k < 4 else .05); cur = (c - sd * ww + [0, .03, 0], c, c + sd * ww + [0, .03, 0]); 
    pr = None
    for k in range(4):
        t = k / 3; c = at + d * ln * t + [0, up * t - bend * t * t, 0]; ww = w * np.sin(np.pi * min(.98, t * .86 + .10)) * (1 if k < 3 else .05); cur = (c - sd * ww + [0, .04, 0], c, c + sd * ww + [0, .04, 0])
        if pr is not None: s0 = .62 + .5 * t; m.quad(pr[0], pr[1], cur[1], cur[0], np.array(col) * s0); m.quad(pr[1], pr[2], cur[2], cur[1], np.array(col) * s0 * .82)
        pr = cur
m = M(); q = np.random.default_rng(2); [lf(m, i * 2.4, q.uniform(.24, .42), q.uniform(.06, .10), .10, hx('#6fb04a') * q.uniform(.8, 1.15), up=q.uniform(.08, .26)) for i in range(7)]; add('g_rosette', m)
m = M(); [lf(m, i * 1.9, q.uniform(.35, .6), q.uniform(.10, .15), .18, hx('#4c9a4e') * q.uniform(.8, 1.15), up=q.uniform(.35, .75)) for i in range(7)]; add('g_broad', m)
m = M(); [m.rock((q.uniform(.05, .15), q.uniform(.04, .10), q.uniform(.05, .13)), W1 * q.uniform(.72, 1.08), FACE, i, 0, .2, at=(q.uniform(-.55, .55), 0, q.uniform(-.55, .55)), sink=.45) for i in range(6)]; add('g_pebble', m)
m = M(); [m.rock((q.uniform(.16, .34), q.uniform(.12, .24), q.uniform(.15, .3)), W1 * q.uniform(.8, 1.05), FACE, i + 9, 1, .34, at=(cos(i * 2.2) * .3 * i, -.02, sin(i * 2.2) * .3 * i), sink=.4) for i in range(3)]; add('g_stone', m)
m = M(); [m.tube([[a, .03, b, .018], [a + cos(t) * .2, .05, b + sin(t) * .2, .015], [a + cos(t + .3) * .42, .03, b + sin(t + .3) * .42, .006]], hx('#8a6a50'), BARK, 4, False) for a, b, t in q.uniform(-.5, .5, (5, 3)) * [1, 1, 6]]; add('g_twig', m)
m = M()
for i in range(12): a, b, t = q.uniform(-.55, .55), q.uniform(-.55, .55), q.uniform(0, 6.3); c, d = cos(t) * .07, sin(t) * .07; col = [hx('#d8872e'), hx('#c4502c'), hx('#e0b040'), hx('#8a6a3a')][i % 4]; m.quad([a - c, .02, b - d], [a + d * .6, .035, b - c * .6], [a + c, .02, b + d], [a - d * .6, .04, b + c * .6], col)
add('g_leaves', m); m = M()
for i in range(3): a, b = q.uniform(-.5, .5, 2); m.rock((.07, .035, .06), [hx('#ffe6d6'), hx('#f6b8a0'), hx('#fff4e8')][i], -1, i, 2, .06, False, (a, 0, b), .4); [m.tri([a + sin(w) * .02, .045, b], [a + sin(w - .25) * .10, .02, b + cos(w - .25) * .10], [a + sin(w + .25) * .10, .02, b + cos(w + .25) * .10], hx('#f0c8b0')) for w in np.linspace(-1.2, 1.2, 5)]
for k in range(5): w = k / 5 * TAU; m.tri([.35 + sin(w - .5) * .035, .03, .3 + cos(w - .5) * .035], [.35 + sin(w + .5) * .035, .03, .3 + cos(w + .5) * .035], [.35 + sin(w) * .15, .015, .3 + cos(w) * .15], hx('#ff8a5a')); m.tri([.35, .05, .3], [.35 + sin(w - .5) * .035, .03, .3 + cos(w - .5) * .035], [.35 + sin(w + .5) * .035, .03, .3 + cos(w + .5) * .035], hx('#ffa070'))
add('g_shell', m); m = M(); [m.rock((q.uniform(.2, .5), q.uniform(.07, .16), q.uniform(.2, .45)), hx('#ffffff'), SNOW, i, 1, .16, False, (q.uniform(-.7, .7), 0, q.uniform(-.7, .7)), .5) for i in range(3)]; add('g_drift', m)
m = M(); [m.tube([[a, -.05, b, .014], [a + c * .3, .32, b + d * .3, .010], [a + c * .8, .62 + e * .2, b + d * .8, .004]], hx('#b89a62') * q.uniform(.8, 1.1), -1, 3, False) for a, b, c, d, e in q.uniform(-.22, .22, (9, 5))]; [m.rock((.022, .05, .022), hx('#d8b878'), -1, i, 1, 0, False, (x, .60, z), 0) for i, (x, z) in enumerate(q.uniform(-.25, .25, (4, 2)))]; add('g_stalk', m)
m = M(); [m.tube([[a, -.05, b, .03], [a + c * .5, .22, b + d * .5, .05], [a + c, .5 + e * .3, b + d, .004]], hx('#8a66d8') * q.uniform(.7, 1.2), -1, 5, False, .35) for a, b, c, d, e in q.uniform(-.3, .3, (7, 5))]; add('g_thorn', m)
m = M(); m.tube([[0, -.1, 0, .16], [0, .5, 0, .19], [0, .95, 0, .15], [0, 1.1, 0, .04]], hx('#5f9a58'), -1, 9); m.tube([[.15, .45, 0, .08], [.38, .5, 0, .09], [.42, .8, 0, .07], [.42, .88, 0, .02]], hx('#6aa862'), -1, 7); m.rock((.07, .06, .07), hx('#ff7a9a'), -1, 1, 1, 0, False, (0, 1.12, 0), 0); add('g_cactus', m)
G = {}; stat = {}
# ---------------------------------------------------------------- what the wilds hold
gold, stone_ = hx('#e8b84a'), hx('#c9c3cf'); NOTE = [hx('#ff5a50'), hx('#ffc83c'), hx('#4d9ef8'), hx('#5cdb73')]
m = M(); m.lathe([[.20, 0], [.34, .08], [.36, .28], [.30, .48], [.14, .58]], hx('#d9bf8e'), THATCH, 12); m.lathe([[.14, .58], [.09, .62], [.20, .74], [.02, .70]], hx('#c9ab78'), THATCH, 10); m.lathe([[.125, .57], [.14, .60], [.12, .63]], hx('#8a4a3a'), -1, 10); add('sack', m)
m = M(); [m.tube([[0, 0, 0, .025], [sin(a) * .10, .28 + .06 * (i % 2), cos(a) * .10, .018]], hx('#3f8a6a'), -1, 5) for i, a in enumerate(np.arange(3) * 2.1)]
for i, a in enumerate(np.arange(3) * 2.1):
    x, y, z = sin(a) * .10, .30 + .06 * (i % 2), cos(a) * .10; [m.tube([[x, y, z, .02], [x + sin(b) * .09, y + .07, z + cos(b) * .09, .045], [x + sin(b) * .13, y + .15, z + cos(b) * .13, .006]], hx('#7fc4ff'), -1, 5, glow=1.) for b in np.arange(5) * TAU / 5]; m.lathe([[.03, y], [.035, y + .05], [.005, y + .09]], hx('#fff2b0'), -1, 6, x, z, glow=1.)
[m.tube([[0, .02, 0, .03], [sin(a) * .22, .10, cos(a) * .22, .04], [sin(a) * .36, .04, cos(a) * .36, .006]], hx('#2f7a5a'), -1, 5) for a in np.arange(5) * TAU / 5]; add('moonbloom', m)
m = M(); m.box(0, .0, 0, .34, .46, .10, hx('#a8ecff'), -1, ry=.4, taper=.35, glow=1., rz=.25); m.box(.12, .0, .05, .20, .26, .08, hx('#e6fbff'), -1, ry=-.5, taper=.4, glow=1., rz=-.3); add('lensbit', m)
m = M(); [m.box(x, -.3, 0, .2, 2.9, .2, wd2, WOOD) for x in (-.85, .85)]; m.box(0, 2.5, 0, 2.3, .2, .26, wd2, WOOD); [m.box(x, 2.0, 0, .12, .6, .12, wd2, WOOD, rz=.7 * s) for x, s in ((-.62, 1), (.62, -1))]; [m.rock((.4, .28, .36), stone_, BRICK, i, 1, .2, True, (x, -.1, .1), .4) for i, x in enumerate((-.85, .85))]; add('bellframe', m)
m = M(); m.lathe([[.02, 0], [.10, -.02], [.22, -.10], [.27, -.36], [.33, -.62], [.44, -.78], [.40, -.80], [.02, -.72]], hx('#d8a24a'), 26, 18); m.lathe([[.285, -.40], [.30, -.44], [.29, -.48]], hx('#fff0c0'), 26, 18); m.lathe([[.06, -.70], [.10, -.80], [.02, -.90]], iron, 26, 8); add('greatbell', m)
m = M(); m.lathe([[.34, -.3], [.30, .3], [.22, .7], [.30, .86]], stone_, BRICK, 8, flat=True); m.lathe([[.22, .84], [.62, 1.12], [.68, 1.24], [.60, 1.24], [.40, 1.06], [.02, 1.02]], iron, 26, 14); m.lathe([[.55, 1.14], [.02, 1.15]], hx('#3a2a22'), -1, 12); add('firebowl', m)
def wheel(x, y, z, r, rx=0.):
    q = m.T.copy(); c, s_ = cos(rx), sin(rx); m.T = m.T @ np.array([[1, 0, 0, x], [0, c, -s_, y], [0, s_, c, z], [0, 0, 0, 1.]]); [m.tube([[0, cos(a) * r, sin(a) * r, .055], [0, cos(a + TAU / 14) * r, sin(a + TAU / 14) * r, .055]], wd2, WOOD, 5) for a in np.arange(14) * TAU / 14]; [m.tube([[0, 0, 0, .04], [0, cos(a) * r, sin(a) * r, .03]], wd, WOOD, 5) for a in np.arange(7) * TAU / 7]; m.tube([[-.12, 0, 0, .10], [.12, 0, 0, .10]], iron, -1, 8); m.T = q
m = M(); m.T = np.array([[cos(.16), -sin(.16), 0, 0], [sin(.16), cos(.16), 0, .52], [0, 0, 1, 0], [0, 0, 0, 1.]]); m.box(0, .0, 0, 1.5, .12, 2.7, wd, PLANK); [m.box(x, .1, 0, .10, .52, 2.7, wd * .9, PLANK) for x in (-.72, .72)]; m.box(0, .1, -1.3, 1.5, .52, .10, wd * .85, PLANK); [m.tube([[x, .05, 1.3, .06], [x * .7, -.32, 2.9, .05]], wd2, WOOD, 6) for x in (-.5, .5)]; wheel(-.92, .0, -.5, .56); m.T = np.eye(4); wheel(1.5, .12, .7, .56, .3); add('cart', m)
m = M(); [m.box(0, .62, 0, 1.6, .14, 2.9, wd, PLANK), m.box(-.76, .72, 0, .10, .6, 2.9, wd * .9, PLANK), m.box(.76, .72, 0, .10, .6, 2.9, wd * .9, PLANK), m.box(0, .72, -1.4, 1.6, .6, .1, wd * .85, PLANK)]; [wheel(x, .58, z, .56) for x in (-.95, .95) for z in (-.8, .8)]; [m.tube([[x, .7, 1.4, .06], [x * .7, .2, 3.1, .05]], wd2, WOOD, 6) for x in (-.5, .5)]
for i in range(8): a0, a1 = np.pi * i / 8, np.pi * (i + 1) / 8; p = lambda a, z: [cos(a) * .84, 1.3 + sin(a) * .95, z]; m.quad(p(a0, 1.2), p(a0, -1.4), p(a1, -1.4), p(a1, 1.2), [hx('#e9503f'), hx('#fff4e0')][i % 2], -1); m.quad(p(a1, 1.2), p(a1, -1.4), p(a0, -1.4), p(a0, 1.2), hx('#d8c8a8'), -1)
add('tradecart', m)
m = M(); [m.rock((.62 - i * .11, .26 - i * .02, .56 - i * .10), stone_ * (1 - .05 * (i % 2)), FACE, 40 + i, 1, .22, True, (sin(i * 2.) * .06, i * .36, cos(i * 2.) * .06), .1) for i in range(5)]; m.box(0, 1.9, 0, .06, 1.1, .06, wd2, WOOD); m.quad([.03, 2.95, 0], [.03, 2.55, 0], [.75, 2.62, .05], [.75, 2.86, .05], hx('#ffb52e'), -1); m.quad([.75, 2.86, .04], [.75, 2.62, .04], [.03, 2.55, -.01], [.03, 2.95, -.01], hx('#ffb52e'), -1); add('cairn', m)
m = M(); m.box(0, -.22, 0, .34, .30, .07, hx('#ffd86a'), -1, taper=.55, glow=1., rz=.2); m.box(.03, .06, 0, .22, .20, .06, hx('#fff0b8'), -1, taper=.2, glow=1., rz=.2); add('bellshard', m)
for k in range(4):
    m = M(); m.rock((.55, 1.45, .42), stone_, FACE, 60 + k, 2, .16, True, (0, -.2, 0), .12); c_ = NOTE[k]; [m.tube([[cos(a) * .24, 1.55 + sin(a) * .24, .46 - .05 * abs(sin(a)), .035], [cos(a + .4) * .24, 1.55 + sin(a + .4) * .24, .46 - .05 * abs(sin(a + .4)), .035]], c_, -1, 5, glow=1.) for a in np.arange(16) * .4]; [m.tube([[x0, 1.05 - y0, .50, .028], [x1, 1.05 - y1, .50, .028]], c_, -1, 5, glow=1.) for x0, y0, x1, y1 in ([(-.16, .1, .16, .1), (0, .1, 0, .45)], [(-.16, .45, 0, .05), (0, .05, .16, .45)], [(-.14, .05, .14, .25), (.14, .25, -.14, .45)], [(-.15, .05, .15, .45), (.15, .05, -.15, .45)])[k]]; add('chime%d' % k, m)
m = M(); m.lathe([[1.5, -.4], [1.45, .12], [1.2, .16], [.02, .18]], stone_, RUIN, 12, flat=False); [m.tube([[cos(a) * 1.0, .19, sin(a) * 1.0, .03], [cos(a + TAU / 28) * 1.0, .19, sin(a + TAU / 28) * 1.0, .03]], gold * 1.1, -1, 5, glow=1.) for a in np.arange(28) * TAU / 28]; add('singplate', m)
m = M(); m.lathe([[.02, 0], [.13, .05], [.19, .16], [.17, .28], [.06, .36], [.02, .37]], hx('#ffb52e'), -1, 12, glow=1.); m.tube([[0, .35, 0, .02], [.03, .45, .0, .015]], wd2, WOOD, 5); [m.quad([0, .38, 0], [.10 * s, .42, .06], [.24 * s, .40, 0], [.10 * s, .37, -.06], hx('#5cba4a'), -1) for s in (-1, 1)]; [m.quad([.10 * s, .37, -.061], [.24 * s, .40, -.001], [.10 * s, .42, .059], [0, .38, -.001], hx('#4aa03c'), -1) for s in (-1, 1)]; add('sunfruit', m)
m = M(); m.lathe([[.11, -.4], [.09, 2.9], [.15, 2.95], [.02, 3.15]], wd2, WOOD, 8); m.rock((.42, .24, .4), stone_, FACE, 77, 1, .2, True, (0, -.05, 0), .4); add('guidepost', m)
m = M(); m.quad([-.15, -.17, .035], [1.35, -.17, .035], [1.35, .17, .035], [-.15, .17, .035], wd * 1.15, PLANK); m.quad([1.35, -.17, -.035], [-.15, -.17, -.035], [-.15, .17, -.035], [1.35, .17, -.035], wd * 1.15, PLANK); m.tri([1.35, -.17, .035], [1.62, 0, .035], [1.35, .17, .035], wd * 1.15, PLANK); m.tri([1.62, 0, -.035], [1.35, -.17, -.035], [1.35, .17, -.035], wd * 1.15, PLANK); m.quad([-.15, .17, .035], [1.35, .17, .035], [1.35, .17, -.035], [-.15, .17, -.035], wd2, PLANK); m.quad([-.15, -.17, -.035], [1.35, -.17, -.035], [1.35, -.17, .035], [-.15, -.17, .035], wd2, PLANK); add('arrowboard', m)
for grp, names in dict(nature=[n for n in KIT if n.split('_')[0] in 'oak0 oak1 oak2 pine0 pine1 snowpine0 snowpine1 palm dead bush fern rock0 rock1 cliff crystal shroom log coral kelp g'.split()], built=[n for n in KIT if '_' not in n]).items():
    g = Glb()
    for n in names: p = KIT[n].prims(); g.mesh(n, p); a = np.concatenate([q['p'] for q in p]); stat[n] = [sum(len(q['i']) // 3 for q in p), *np.round(a.min(0), 1).tolist(), *np.round(a.max(0), 1).tolist()]
    g.save(f'{OUT}/{grp}.glb')
print(json.dumps(stat)); print(len(KIT))

"""Firs and snow firs -> game/things/firs.glb: tiers of drooping boughs, each folded along its middle like a roof and bent in two, needles from the leaf picture with the thin end
outwards, a dark heart so that no sky shows through, and on the snow firs soft caps of snow that lie on the boughs.   python3 tools/firs.py <folder>"""
import sys, os
OUT = sys.argv[1]; HERE = os.path.dirname(os.path.abspath(__file__)); src = open(HERE + '/kit.py').read(); src = src[:src.index('# ---------------------------------------------------------------- trees')]; exec(compile(src, 'kit.py', 'exec'))
HT = [7.8, 9.7, 7.9]; WD = [2.5, 3.1, 2.35]
def tree(v, snow, lod):
    q = np.random.default_rng(60 + v); m = M(); H, R0 = HT[v], WD[v]; ln = [.25, -.3, .15][v]; X = lambda y: ln * (y / H) ** 2
    m.tube([[0, -.3, 0, .44], [0, .5, 0, .30], [X(H * .5), H * .5, 0, .19], [X(H), H * .96, 0, .03]], barkp, BARK, (8, 5, 3)[lod], False)
    hz = np.array([.16, .27, .22]) if snow else np.array([.085, .16, .065]); core = [[.02, H * .93], [R0 * .15, H * .66], [R0 * .28, H * .38], [R0 * .36, H * .20], [.10, H * .19]]; m.lathe(core, hz * 1.3, -1, (8, 6, 4)[lod], X(H * .5), 0)
    P, N, C, U, I = [], [], [], [], []; T = (13, 8, 5)[lod]; cell = lambda a, b, c: (4 + (c % 4) / 4 + .006 + a * .238, 1 / 4 + .006 + (1 - b) * .240)
    def bough(y, a, L, w, dr, sh, seg):
        d = np.array([cos(a), 0, sin(a)]); e = np.array([-sin(a), 0, cos(a)]); c = 4 + q.integers(2); rt = np.array([X(y), y, 0]); k0 = len(P); ss = np.linspace(0, 1, seg + 1); f = lambda s: rt + d * L * (.06 + .94 * s) + np.array([0, L * (.20 * s - dr * s * s), 0]); base = (np.array([.80, 1.04, 1.02]) if snow else np.array([.92, 1.0, .88])) * sh
        for s in ss:
            for u in (-1, 0, 1): P.append(f(s) + e * u * w * (1 - .12 * s) + np.array([0, w * (.26 if u == 0 else -.10), 0])); N.append(d * .75 + e * u * .5 + np.array([0, .8, 0])); C.append([*(base * (.50 + .62 * s) * (1.06 if u == 0 else 1.0)), .10 + .42 * s * s]); U.append(cell(.5 + u * .5, s, c))
        for i in range(seg):
            for u in (0, 1): z = k0 + i * 3 + u; I.extend([z, z + 3, z + 1, z + 1, z + 3, z + 4])
        if snow and lod < 2: # a soft pillow, thickest in the middle
            S = (.24, .46, .68, .86) if lod == 0 else (.24, .56, .86); V = (-.40, .0, .40) if lod == 0 else (-.40, .0, .40); g = [f(s) + e * u * w * (1 - .55 * s ** 1.5) + np.array([0, w * (.26 - .36 * abs(u)) - .015 + L * .085 * (1 - (u / .42) ** 2) * sin(min(1, (s - .16) / .74) * np.pi) ** .6 * 1.1, 0]) for s in S for u in V]; nv = len(V); ix = [t for i in range(len(S) - 1) for j_ in range(nv - 1) for t in ((i * nv + j_, (i + 1) * nv + j_, i * nv + j_ + 1), (i * nv + j_ + 1, (i + 1) * nv + j_, (i + 1) * nv + j_ + 1))]; g = np.array(g); ng = vn(g, np.array(ix)); ng = ng * np.sign(ng[:, 1:2] + 1e-6); m.put(g, ng * .6 + np.array([0, .7, 0]), np.array([1.10, 1.17, 1.26]) * q.uniform(.94, 1.03), -1, ix)
    for i in range(T):
        t = i / (T - 1); y = H * (.13 + .80 * t ** .92); L = (R0 * (1 - t) ** .86 + .34) * q.uniform(.93, 1.07); k = max(4, int(round(((9, 7, 5)[lod]) * (1 - .40 * t)))); off = i * 2.4 + q.random()
        for j in range(k): a = off + j / k * TAU + q.uniform(-.16, .16); bough(y + q.uniform(-.12, .12), a, L * q.uniform(.84, 1.12), L * (.37, .50, .72)[lod] * q.uniform(.9, 1.1), .58 - .22 * t, (.74 + .34 * t) * q.uniform(.9, 1.1), (2, 1, 1)[lod])
    for a in ((0, PI2) if lod < 2 else (0,)): # the leader
        e = np.array([cos(a), 0, sin(a)]); k0 = len(P); b = np.array([X(H), H * .86, 0])
        for s in (0, 1):
            for u in (-1, 1): P.append(b + e * u * .20 + np.array([0, s * H * .13, 0])); N.append(np.array([e[2] * .4, .8, e[0] * .4])); C.append([*((np.array([.95, 1.1, 1.2]) if snow else np.ones(3)) * (.8 + .3 * s)), .3 + .2 * s]); U.append(cell(.5 + u * .5, s, 4))
        I.extend([k0, k0 + 2, k0 + 1, k0 + 1, k0 + 2, k0 + 3])
    N = np.array(N); N /= np.linalg.norm(N, axis=1, keepdims=True); o = m.prims(); o.append(dict(p=np.array(P), n=N, i=np.array(I), c=np.array(C) * [.784, .784, .784, 1], u=np.array(U), u2=np.zeros((len(P), 2)), mat='leaves')); return o
PI2 = np.pi / 2; g = Glb(); tot = {}
for sn in (0, 1):
    for v in range(3):
        for lod in range(3): p = tree(v, sn, lod); n = f'{"snow" if sn else ""}pine{v}_{lod}'; g.mesh(n, p); tot[n] = sum(len(np.ravel(q['i'])) // 3 for q in p)
g.save(OUT + '/firs.glb'); print(tot)

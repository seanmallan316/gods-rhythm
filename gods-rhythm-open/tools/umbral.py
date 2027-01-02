"""The two dragon brothers: the Umbralith -> game/things/umbral.glb, umbral.json, game/tex/umbral_*.webp.   python tools/umbral.py <folder with the sculptures> <game folder> [moralith]
With the word moralith at the end: his good brother, from morab.glb and mhead.glb. He was sculpted in the same pose; his joints are drawn on to those of the Umbralith (same_as), and from there on both go the same way.
He comes from the sculptor standing, his head turned aside, his tail laid round to one side. Here he is thinned (as tools/sculpt.py), pulled straight, bound to bones, his mouth is cut open along his own lips and
given a palate, a tongue and teeth. Colour of a corner: r = how much it belongs to the bare place at the root of his throat, g = skin of the wings, b = the ribs, a = how much the wind can fill the skin there."""
import sys, os, io, json, numpy as np
from scipy.interpolate import splprep, splev
from scipy.spatial import cKDTree
from scipy.sparse import coo_matrix
from scipy.sparse.csgraph import dijkstra
from PIL import Image
HERE = os.path.dirname(os.path.abspath(__file__)); SRC, GAME = sys.argv[1:3]; WHO = sys.argv[3] if len(sys.argv) > 3 else 'umbral'; SEA = WHO == 'moralith'; BODY, HEAD = ('morab', 'mhead') if SEA else ('brother2', 'uhead'); src = open(HERE + '/sculpt.py').read(); exec(src[:src.index('def old(')].replace("SRC, GAME = sys.argv[1:3]; ONLY = sys.argv[3:]", "ONLY = []").replace('os.path.abspath(__file__)', "HERE + '/x'"))
ss = lambda a, b, x: (lambda t: t * t * (3 - 2 * t))(np.clip((x - a) / (b - a), 0, 1)); FACES, SIZE = 44000, 2048; key = f'{SRC}/{WHO}_{FACES}_{SIZE}.npz'
if not os.path.exists(key): P, N, U, I, c, nm, mr = load(SRC + f'/{BODY}.glb'); l = thin(P, N, I, FACES); q, n, u, t, a, b = bake((P.astype(float), N.astype(float), U.astype(float), I.astype(int), c, nm, mr), l, SIZE); np.savez(key, q=q, n=n, u=u, t=t, a=np.asarray(a), b=np.asarray(b))
z = np.load(key); P, N, U, I = z['q'].astype(float), z['n'].astype(float), z['u'].astype(float), z['t'].astype(int)
# ---- same_as: where this sculpture stands a little differently from the Umbralith it is pushed softly into his place. Pairs of places (x, y, z there; x, y, z here), measured on both
def same_as(P, N):
    from scipy.interpolate import RBFInterpolator
    M = []
    for l in open(HERE + '/moralith_marks.txt'):
        if l.strip() and l[0] != '#': M.append([float(v) for v in l.split()])
    M = np.array(M); f = RBFInterpolator(M[:, 3:6], M[:, 0:3] - M[:, 3:6], kernel='thin_plate_spline', smoothing=1e-4); d = f(P); e = 1e-3; Jc = np.stack([(f(P + np.eye(3)[k] * e) - d) / e for k in range(3)], 2) + np.eye(3); return P + d, un(np.einsum('nij,nj->ni', np.linalg.inv(Jc).transpose(0, 2, 1), N))
if SEA: P, N = same_as(P, N)
def spin(P, N, a, c, w):
    a = np.radians(a) * w; co, s = np.cos(a), np.sin(a); x, z_ = P[:, 0] - c[0], P[:, 2] - c[1]; P[:, 0] = c[0] + x * co + z_ * s; P[:, 2] = c[1] - x * s + z_ * co; x, z_ = N[:, 0].copy(), N[:, 2].copy(); N[:, 0] = x * co + z_ * s; N[:, 2] = -x * s + z_ * co
# the neck is turned back, head and all
w = ss(.00, .24, P[:, 1]) * (np.abs(P[:, 0] + .03) < .22) * ss(.10, .14, P[:, 2] + .25 * ss(.05, .2, P[:, 1])); spin(P, N, 20., (-.06, .33), w); P[:, 0] += .055 * w
# the tail is pulled straight
C = np.array([(-.012, .05), (-.014, -.11), (.042, -.194), (.14, -.292), (.28, -.39), (.477, -.46), (.673, -.474), (.84, -.452), (.919, -.426)]); t_, _ = splprep(C.T, s=0); q = np.linspace(0, 1, 3000); Q = np.array(splev(q, t_)).T; D = np.array(splev(q, t_, der=1)).T; D /= np.linalg.norm(D, axis=1, keepdims=True); s = np.r_[0, np.cumsum(np.linalg.norm(np.diff(Q, axis=0), axis=1))]; k0 = np.argmin(np.abs(s - .16)); z0 = -.11
k = cKDTree(Q).query(P[:, [0, 2]])[1]; near = np.linalg.norm(P[:, [0, 2]] - Q[k], axis=1); tail = ((k > k0) & (near < .17) & (P[:, 1] < .03) & ((P[:, 2] < -.10) | (P[:, 0] > .25) & (P[:, 1] < -.28) & (P[:, 2] < -.10))); 
# leg or tail: whoever is nearer on foot, over the skin. The left heel almost touches the tail; going through the air it would be torn off with it
_, wd = np.unique(P.round(5), axis=0, return_inverse=True); wd = wd.ravel(); ew = np.concatenate([np.c_[I[:, a_], I[:, b_]] for a_, b_ in ((0, 1), (1, 2), (2, 0))]); el = np.linalg.norm(P[ew[:, 0]] - P[ew[:, 1]], axis=1); skin_ = coo_matrix((el, (wd[ew[:, 0]], wd[ew[:, 1]])), (wd.max() + 1,) * 2).tocsr(); skin_ = skin_.maximum(skin_.T)
foot_ = (P[:, 1] < P[:, 1].min() + .05) & (np.abs(P[:, 0]) < .2) & (P[:, 2] > -.20) & (P[:, 2] < .15); core = (s[k] > .45) & (near < .10) & (P[:, 1] < .03); gl, gt = [dijkstra(skin_, directed=False, indices=np.unique(wd[m_]), min_only=True)[wd] for m_ in (foot_, core)]
hl = (P[:, 1] < -.18) & (gl < gt * .9) & (gl < .30); print('of the legs', hl.sum(), 'torn before', (tail & hl).sum(), 'tail', (tail & ~hl).sum()); tail &= ~hl
d = P[:, [0, 2]] - Q[k]; T = -D[k]; L = np.c_[T[:, 1], -T[:, 0]]; X = np.c_[(d * L).sum(1), P[:, 1], z0 - (s[k] - s[k0]) + (d * T).sum(1)]; NX = np.c_[(N[:, [0, 2]] * L).sum(1), N[:, 1], (N[:, [0, 2]] * T).sum(1)]; w = (tail * ss(0, .10, s[k] - s[k0]))[:, None]; w = np.where(tail[:, None], np.maximum(w, 0), 0); P = P * (1 - w) + X * w; N = un(N * (1 - w) + NX * w)
J = dict(hip=(0, -.13, -.07), spine=(0, -.08, .05), chest=(0, -.05, .19), neck1=(0, .01, .29), neck2=(0, .11, .285), neck3=(0, .205, .266), head=(0, .283, .31), jaw=(0, .2605, .358), nose=(0, .2935, .589), maw=(0, .262, .475), throat=(0, .02, .43))
LONG = .085 if SEA else 0. # the keeper of the sea carries his head higher
if SEA: J.update(neck2=(0, .11 + LONG * .30, .285), neck3=(0, .205 + LONG * .68, .264)); J.update({k: (0, J[k][1] + LONG, J[k][2]) for k in ('head', 'jaw', 'nose', 'maw')})
legs = dict(FL=[(.115, -.07, .27), (.12, -.20, .29), (.115, -.37, .34), (.115, -.455, .44)], HL=[(.10, -.14, .02), (.115, -.26, .07), (.11, -.35, -.05), (.11, -.455, .04)])
wing = [(.14, .025, .17), (.32, .11, .10), (.435, .31, .05)]; tips = [(.92, .446, .09), (.945, .18, .08), (.91, -.057, .06), (.71, -.267, .03)]; tl = [(0, -.17, -.16), (0, -.22, -.34), (0, -.28, -.54), (0, -.33, -.74), (0, -.37, -.93), (0, -.40, -1.10), (0, -.44, -1.28)]
# the tail is set on its bones, its middle on their line; and the stiff rags the sculptor hung under it, which stood like planks when it swung, are drawn up into it
tv = tail & (P[:, 2] < -.14); xs_ = np.arange(-.16, P[tv, 2].min(), -.03); cs_ = []
for v in xs_:
    m_ = P[tv & (np.abs(P[:, 2] - v) < .035)]; a_, b_ = np.percentile(m_[:, 0], [3, 97]); cx, hw = (a_ + b_) / 2, (b_ - a_) / 2; e_ = m_[np.abs(m_[:, 0] - cx) > .80 * hw]; cs_.append((cx, np.percentile(e_[:, 1], 85), hw))
cs_ = np.array(cs_); sm_ = lambda v: np.convolve(np.pad(v, 2, mode='edge'), [.1, .2, .4, .2, .1], 'valid'); cs_ = np.stack([sm_(cs_[:, i]) for i in range(3)], 1); at_ = lambda z_, i: np.interp(-z_, -xs_, cs_[:, i]); cx, cy, hw = [at_(P[:, 2], i) for i in range(3)]; print('tail middle', cs_[::6].round(3).tolist())
u_ = (P[:, 0] - cx) / np.maximum(hw, 1e-4); deep = hw * np.sqrt(np.clip(1.25 - u_ * u_, .02, 1)); rag = (not SEA) & tv & (P[:, 1] < cy - deep * (2.3 - 1.18 * ss(.38, .47, -P[:, 2])) - .008); P[rag, 1] = (cy - deep * .72)[rag]; P[rag, 0] = (cx + np.clip(u_, -.8, .8) * hw)[rag]; print('rags', rag.sum(), 'of', tv.sum()); P[:, 0] -= tv * cx * ss(.14, .36, -P[:, 2])
zs_ = np.linspace(-.16, P[tv, 2].min() + .01, 7); tl = [(0, float(at_(v, 1)) * ss(.14, .30, -v) + (-.17) * (1 - ss(.14, .30, -v)), float(v)) for v in zs_]; print('tail bones', np.round(tl, 3).tolist())
# where the feet really stand
fl = P[:, 1].min(); low = P[(P[:, 1] < fl + .05) & (np.abs(P[:, 0]) < .25) & (P[:, 2] > -.2)]; off = {}
for l, zz in (('F', .25), ('H', -.2)):
    for sd, g in (('L', 1), ('R', -1)): f = low[((low[:, 2] > .2) == (l == 'F')) & (low[:, 0] * g > -.02 * g + 0)]; off[l + sd] = f.mean(0); print(l + sd, 'foot', f.mean(0).round(3), len(f), 'z', f[:, 2].min().round(2), f[:, 2].max().round(2))
B = {}; UP = {}
def bone(n, a, b, up=''): B[n] = (np.array(a, float), np.array(b, float)); UP[n] = up
bone('hip', J['hip'], J['spine']); bone('spine', J['spine'], J['chest'], 'hip'); bone('chest', J['chest'], J['neck1'], 'spine'); bone('neck1', J['neck1'], J['neck2'], 'chest'); bone('neck2', J['neck2'], J['neck3'], 'neck1'); bone('neck3', J['neck3'], J['head'], 'neck2'); bone('head', J['head'], J['nose'], 'neck3'); bone('jaw', J['jaw'], J['nose'], 'head')
for l in ('FL', 'FR', 'HL', 'HR'):
    q = np.array(legs[l[0] + 'L'], float); f = off[l]; x = f[0]; q[:, 0] = [(.115 if l[1] == 'L' else -.115) * .8 + x * .2, x * .6 + .4 * np.sign(x) * .115, x, x]
    for i, c in enumerate('abc'): bone(l + c, q[i], q[i + 1], ('chest' if l[0] == 'F' else 'hip') if i == 0 else l + 'abc'[i - 1])
    J[l + 'd'] = tuple(q[3])
for i in range(6): bone(f't{i + 1}', tl[i], tl[i + 1], 'hip' if i == 0 else f't{i}')
J['tEnd'] = tl[6]
for sd, g in (('L', 1), ('R', -1)):
    m = np.array([g, 1, 1]); bone(f'w{sd}a', wing[0] * m, wing[1] * m, 'chest'); bone(f'w{sd}b', wing[1] * m, wing[2] * m, f'w{sd}a')
    for i in range(4): bone(f'w{sd}{i + 1}', wing[2] * m, tips[i] * m, f'w{sd}b')
names = list(B)
# ---- the mouth is cut open
up = (ss(0, 1, 0) * 0 + .2695 - .155 * np.clip(P[:, 2] - .372, 0, 1) + .9 * np.maximum(np.abs(P[:, 0]) - .02, 0) ** 2 * 3.0); inn = (P[:, 2] > .366) & (np.abs(P[:, 0]) < .13) & (P[:, 1] > .17) & (P[:, 1] < .36)
mv = inn & (np.abs(P[:, 1] - up) < .0055) & (P[:, 2] > .376); P[mv, 1] = up[mv]; cent = P[I].mean(1); uc = .2695 - .155 * np.clip(cent[:, 2] - .372, 0, 1) + 2.7 * np.maximum(np.abs(cent[:, 0]) - .02, 0) ** 2; lowt = (cent[:, 2] > .374) & (np.abs(cent[:, 0]) < .13) & (cent[:, 1] < uc) & (cent[:, 1] > uc - .10 - .0 * cent[:, 2]) & (cent[:, 1] > .175 + .35 * np.maximum(0, .40 - cent[:, 2])) & (not SEA)
_, inv = np.unique(P.round(5), axis=0, return_inverse=True); inv = inv.ravel(); E = {}
for f, (tri, lo_) in enumerate(zip(I, lowt)):
    for a, b in ((0, 1), (1, 2), (2, 0)): E.setdefault(tuple(sorted((inv[tri[a]], inv[tri[b]]))), []).append((lo_, tri[a], tri[b]))
rim = [v[0][1:] for v in E.values() if len(v) == 2 and v[0][0] != v[1][0]] or [(0, 1)]; rp = P[np.unique(np.array(rim))]; rp = rp[np.abs(rp[:, 1] - (.2695 - .155 * np.clip(rp[:, 2] - .372, 0, 1) + 2.7 * np.maximum(np.abs(rp[:, 0]) - .02, 0) ** 2)) < .012]; print('lips', len(rp))
n0 = len(P); new = np.arange(n0); lv = np.unique(I[lowt]); new2 = new.copy(); new2[lv] = n0 + np.arange(len(lv)); I2 = np.where(lowt[:, None], new2[I], I); P2, N2, U2 = np.vstack([P, P[lv]]), np.vstack([N, N[lv]]), np.vstack([U, U[lv]]); islow = np.zeros(len(P2)); islow[n0:] = 1; uy = .2695 - .155 * np.clip(P2[:, 2] - .372, 0, 1) + 2.7 * np.maximum(np.abs(P2[:, 0]) - .02, 0) ** 2; P2[:, 1] -= islow * np.maximum(uy - P2[:, 1], 0) * .75 * ss(.376, .42, P2[:, 2]) * ss(.19, .215, P2[:, 1]); src_ = np.r_[new, lv]
# ---- what belongs to which bone: by the way through the body, not through the air
def bind(p, tri):
    h = .014; lo = p.min(0) - .05; dim = np.ceil((p.max(0) + .05 - lo) / h).astype(int); V = np.zeros(dim, bool); a, b, c = p[tri[:, 0]], p[tri[:, 1]], p[tri[:, 2]]
    for u in np.linspace(0, 1, 7):
        for w in np.linspace(0, 1 - u, 7): q = ((a + (b - a) * u + (c - a) * w - lo) / h).astype(int); V[q[:, 0], q[:, 1], q[:, 2]] = 1
    F = np.zeros(dim, int)
    for ax in range(3): F += np.logical_and(np.maximum.accumulate(V, ax), np.flip(np.maximum.accumulate(np.flip(V, ax), ax), ax))
    F = (F >= 3) | V; id_ = -np.ones(dim, int); C = np.argwhere(F); id_[F] = np.arange(len(C)); R, K, D = [], [], []
    for d in [(1, 0, 0), (0, 1, 0), (0, 0, 1), (1, 1, 0), (1, -1, 0), (1, 0, 1), (1, 0, -1), (0, 1, 1), (0, 1, -1)]: q = C + d; ok = ((q >= 0) & (q < dim)).all(1); i = np.arange(len(C))[ok]; k = id_[tuple(q[ok].T)]; g = k >= 0; R.append(i[g]); K.append(k[g]); D.append(np.full(g.sum(), np.linalg.norm(d) * h))
    n = len(C); A = coo_matrix((np.concatenate(D), (np.concatenate(R), np.concatenate(K))), (n, n)).tocsr(); ctr = lo + (C + .5) * h; tr = cKDTree(ctr); vi = tr.query(p)[1]; W = np.zeros((len(p), len(names)))
    for nme, (s_, e) in B.items():
        if nme == 'jaw': continue
        L = np.linalg.norm(e - s_); pts = s_ + (e - s_) * np.linspace(.04, .96, max(2, int(L / h * 1.5)))[:, None]; seeds = np.unique(tr.query(pts)[1]); g = dijkstra(A, directed=False, indices=seeds, min_only=True); g = np.where(np.isfinite(g), g, 9); eu = p - s_; t = np.clip(eu @ (e - s_) / (L * L), 0, 1); eu = np.linalg.norm(eu - t[:, None] * (e - s_), axis=1); d = .5 * g[vi] + .5 * np.maximum(eu, g[vi] * .5); W[:, names.index(nme)] = 1 / (d + .010) ** 4.0
    return W
_, ix, g = np.unique(P.round(5), axis=0, return_index=True, return_inverse=True); g = g.ravel(); W = bind(P[ix], g[I])[g]; ib = {n: i for i, n in enumerate(names)}
def only(mask, keep): # what lies there knows these bones alone
    for n in names:
        if not any(n.startswith(k) for k in keep): W[:, ib[n]] *= 1 - mask
only(ss(.20, .30, np.abs(P[:, 0])) * (P[:, 2] > -.16), ['w', 'chest']); only(ss(-.12, -.2, P[:, 2]) * (np.abs(P[:, 0]) < .2) * 1.0, ['t', 'hip', 'HL', 'HR']); only(ss(-.26, -.34, P[:, 2]), ['t']); W[:, [ib[n] for n in names if n[0] == 'w']] *= (ss(.07, .15, np.abs(P[:, 0])) * (P[:, 2] > -.18))[:, None]
hd = ss(.24, .30, P[:, 1]) * ss(.26, .32, P[:, 2] + .5 * np.maximum(0, P[:, 1] - .30)) * (np.abs(P[:, 0]) < .2); hd = np.maximum(hd, ss(.30, .335, P[:, 1]) * (np.abs(P[:, 0]) < .2) * (P[:, 2] > .06) ); W /= np.maximum(W.sum(1, keepdims=True), 1e-9); W = W * (1 - hd[:, None]); W[:, ib['head']] += hd; W /= W.sum(1, keepdims=True)
# smoothed along the skin
m = g.max() + 1; e = np.vstack([g[I][:, [0, 1]], g[I][:, [1, 2]], g[I][:, [2, 0]]]); A = coo_matrix((np.ones(len(e) * 2), (np.r_[e[:, 0], e[:, 1]], np.r_[e[:, 1], e[:, 0]])), (m, m)).tocsr(); A.data[:] = 1; deg = np.maximum(np.asarray(A.sum(1)).ravel(), 1); G_ = W[ix]
for _ in range(6): G_ = .5 * G_ + .5 * (A @ G_) / deg[:, None]
W = G_[g][src_]; jw = islow * ss(.374, .392, P2[:, 2]); W *= (1 - jw)[:, None]; W[:, ib['jaw']] += jw
thr = np.exp(-(((P2[:, 1] - .03) / .060) ** 2 + (P2[:, 0] / .045) ** 2 + ((P2[:, 2] - .42) / .055) ** 2)) * (1 - islow); mem = ss(.25, .32, np.abs(P2[:, 0])) * (P2[:, 2] > -.16); bd = np.full(len(P2), 9.)
for nme, (s_, e) in B.items(): # how far from the nearest bone of the wing: there the skin can fill with air
    if nme[0] == 'w': L_ = e - s_; t_ = np.clip((P2 - s_) @ L_ / (L_ @ L_), 0, 1); bd = np.minimum(bd, np.linalg.norm(P2 - s_ - t_[:, None] * L_, axis=1))
rib = ss(-.10, .02, P2[:, 2]) * ss(.36, .25, P2[:, 2]) * ss(-.31, -.20, P2[:, 1]) * ss(.11, .02, P2[:, 1]) * ss(.24, .17, np.abs(P2[:, 0])); col = np.c_[np.clip(thr * 1.25, 0, 1), mem, rib * (1 - mem), mem * ss(.012, .085, bd)]
# ---- the head: a sculpture of its own (uhead.glb), made with the jaws wide open, so that palate, tongue, gums, teeth and gullet are really there. The old head and neck are taken off; the new neck is bent to stand on the shoulders
HF, HS = 30000, 2048; hk = f'{SRC}/{HEAD}_{HF}_{HS}.npz'
if not os.path.exists(hk): hp, hn, hu, hi_, hc, hnm, hmr = load(SRC + f'/{HEAD}.glb'); l_ = thin(hp, hn, hi_, HF); q_, n_, u_, t_, a_, b_ = bake((hp.astype(float), hn.astype(float), hu.astype(float), hi_.astype(int), hc, hnm, hmr), l_, HS); np.savez(hk, q=q_, n=n_, u=u_, t=t_, a=np.asarray(a_), b=np.asarray(b_))
hz = np.load(hk); HP, HN, HU, HI = hz['q'].astype(float), hz['n'].astype(float), hz['u'].astype(float), hz['t'].astype(int); HK = .36 if SEA else .30; yH, zH = J['head'][1], J['head'][2]
def line(pts, n=400): pts = np.array(pts, float); tt, _ = splprep(pts.T, s=0, k=3); o = np.array(splev(np.linspace(0, 1, n), tt)).T; l = np.r_[0, np.cumsum(np.linalg.norm(np.diff(o, axis=0), axis=1))]; g = np.gradient(o, axis=0); return o, l, g / np.linalg.norm(g, axis=1, keepdims=True)
# (z, y): the middle of the neck in the sculpture, from the skull down; PZ: where the skull turns; then where it shall stand on him
if SEA: Ao, Al, At = line([(.02, .455), (-.07, .45), (-.15, .395), (-.22, .25), (-.262, .05), (-.258, -.15), (-.235, -.35), (-.205, -.50)]); PZ = -.07; keep = HP[HI][:, :, 1].min(1) > -.50; HI = HI[keep]; us_, HI = np.unique(HI, return_inverse=True); HI = HI.reshape(-1, 3); HP, HN, HU = HP[us_], HN[us_], HU[us_] # no stray points: the breast would take its bones from them
else: Ao, Al, At = line([(.06, .068), (0, .065), (-.10, .058), (-.29, -.01), (-.46, -.18), (-.60, -.33), (-.68, -.42)]); PZ = 0.
Bo, Bl, Bt = line([(.328, .2839 + LONG), (.31, .283 + LONG), (.283, .272 + LONG), (.264, .225 + LONG * .85), (.270, .155 + LONG * .5), (.284, .09 + LONG * .2), (.290, .03), (.284, -.03), (.262, -.075)]) # he goes deep into the breast: nobody may look in between
yz = HP[:, [2, 1]]; k_ = cKDTree(Ao).query(yz)[1]; t0 = np.clip(Al[k_] - Al[np.argmin(np.abs(Ao[:, 0] - PZ))], 0, None); L0 = Al[-1] - Al[np.argmin(np.abs(Ao[:, 0] - PZ))]; u0 = t0 / L0; ax = np.abs(HP[:, 0]); z_, y_ = HP[:, 2], HP[:, 1]
stiff = np.maximum(ss(.215, .26, ax) * (z_ > -.72), ss(-.012, .012, y_ - (.305 + .35 * np.maximum(0, -z_ - .15))) * (z_ > -.72)) if not SEA else np.maximum(ss(.225, .275, ax) * ss(.02, .12, y_), ss(.66, .70, y_ + .25 * np.maximum(0, z_))); u0 = u0 * (1 - stiff) # horns and the spikes of the cheek stay with the skull
_, hw_ = np.unique(HP.round(5), axis=0, return_inverse=True); hw_ = hw_.ravel(); nH = hw_.max() + 1; e_ = np.concatenate([np.c_[hw_[HI[:, a_]], hw_[HI[:, b_]]] for a_, b_ in ((0, 1), (1, 2), (2, 0))]); HA = coo_matrix((np.ones(len(e_) * 2), (np.r_[e_[:, 0], e_[:, 1]], np.r_[e_[:, 1], e_[:, 0]])), (nH, nH)).tocsr(); HA.data[:] = 1; Hd = np.maximum(np.asarray(HA.sum(1)).ravel(), 1)
def soft(v, n, k=.6): # smoothed over the skin
    c_ = np.maximum(np.bincount(hw_, minlength=nH), 1); v = np.stack([np.bincount(hw_, v[:, i], nH) for i in range(v.shape[1])], 1) / c_[:, None] if v.ndim > 1 else np.bincount(hw_, v, nH) / c_
    for _ in range(n): m_ = HA @ v; v = v * (1 - k) + k * (m_ / (Hd[:, None] if v.ndim > 1 else Hd))
    return v[hw_]
u0 = soft(u0, 24)
if SEA: beard = np.clip((z_ - .24) / .10, 0, 1) * (y_ < .36) * (y_ > -.16); u0 = np.where(beard > 0, np.minimum(u0, 0) * beard + u0 * (1 - beard), u0) # his beard hangs from the chin, however low it hangs
# the jaw: everything below the line from the hinge through the middle of the open mouth; at the corner of the mouth the skin stretches
Hz, Hy, MID, JA, GROW = (.06, .39, -3.5, -26, .07) if SEA else (.16, -.01, -9.5, -29, .17); dz, dy = z_ - Hz, y_ - Hy; rr = np.hypot(dz, dy); ph = np.degrees(np.arctan2(dy, dz)); hw2 = (7 - 4 * ss(.15, .40, rr)) if SEA else 10 - 6 * ss(.2, .45, rr); jw = ss(MID + hw2, MID - hw2, ph) * ss(-128, -78, ph) * ss(.03, .13, rr) * (ph < 20); jw = np.where(ph > 20, 0, jw); jw = soft(np.maximum(jw, beard) if SEA else jw, 5)
ja = np.radians(JA); al_ = dz * np.cos(ja) + dy * np.sin(ja); gro = jw * GROW * np.maximum(al_, 0); hx = HP.copy(); hx[:, 2] += gro * np.cos(ja); hx[:, 1] += gro * np.sin(ja) # the lower jaw is drawn a little longer, so that the teeth meet
if SEA: # so that he can shut his mouth, the two great teeth below are cut down to what fits under his nose
    pe_ = -dz * np.sin(ja) + dy * np.cos(ja); cut = np.maximum(pe_ - .020, 0) * .62 * ((jw > .5) & (ax < .2) & (al_ > .46)); hx[:, 2] += cut * np.sin(ja); hx[:, 1] -= cut * np.cos(ja)
# from the sculpture's neck to his
uA = np.clip(u0, 0, 1); iA0 = np.argmin(np.abs(Ao[:, 0] - PZ)); iB0 = np.argmin(np.abs(Bo[:, 0] - zH)); la = Al[iA0] + uA * L0; lb = Bl[iB0] + uA * (Bl[-1] - Bl[iB0]); ip = lambda l, v, x: np.stack([np.interp(x, l, v[:, i]) for i in range(2)], 1); a0, aT, b0_, bT = ip(Al, Ao, la), ip(Al, At, la), ip(Bl, Bo, lb), ip(Bl, Bt, lb); aT /= np.linalg.norm(aT, axis=1, keepdims=True); bT /= np.linalg.norm(bT, axis=1, keepdims=True)
rg = 1 - ss(0, .06, uA); aT = aT * (1 - rg)[:, None] + np.array([-1., 0]) * rg[:, None]; bT = bT * (1 - rg)[:, None] + np.array([-1., 0]) * rg[:, None]; aT /= np.linalg.norm(aT, axis=1, keepdims=True); bT /= np.linalg.norm(bT, axis=1, keepdims=True)
o_ = hx[:, [2, 1]] - a0; th, nh = (o_ * aT).sum(1), o_[:, 0] * -aT[:, 1] + o_[:, 1] * aT[:, 0]; fat = 1 + .75 * ss(.34, .80, uA); q2 = b0_ + (bT * th[:, None] + np.c_[-bT[:, 1], bT[:, 0]] * (nh * fat)[:, None]) * HK
HX = np.c_[HP[:, 0] * HK * fat, q2[:, 1], q2[:, 0]]; cr_ = aT[:, 0] * bT[:, 1] - aT[:, 1] * bT[:, 0]; dt_ = (aT * bT).sum(1); HM = np.c_[HN[:, 0], HN[:, 2] * cr_ + HN[:, 1] * dt_, HN[:, 2] * dt_ - HN[:, 1] * cr_]; HM = un(HM)
if SEA: # the sculptor left a pale patch at his nape: it gets the scales' own blue
    from PIL import ImageDraw, ImageFilter; ce = HP[HI].mean(1); na = (ce[:, 2] < np.interp(-ce[:, 1], -Ao[:, 1], Ao[:, 0]) - .10) & (ce[:, 1] < .30) & (np.abs(ce[:, 0]) < .20); mk_ = Image.new('L', (HS, HS)); dr_ = ImageDraw.Draw(mk_); [dr_.polygon([tuple(v) for v in HU[t] * HS], fill=255, outline=255) for t in HI[na]]; mk_ = np.asarray(mk_.filter(ImageFilter.MaxFilter(3)).filter(ImageFilter.GaussianBlur(2)), float)[..., None] / 255; pc = np.asarray(hz['a'], float); lu = pc.mean(2, keepdims=True); pale = np.clip((pc[..., :1] - pc[..., 2:] + 40) / 50, 0, 1) * mk_; hzA = pc * (1 - pale) + np.clip(lu * np.array([.16, .52, .66]), 0, 255) * pale; hzA = hzA.astype('u1'); print('nape', na.sum(), pale.mean().round(3))
else: hzA = hz['a']
# colour of a corner: r = flesh of the mouth, the more the deeper: there the fire shines through
hpic = pick(np.asarray(Image.fromarray(hz['a']), float), HU) / 255; flesh_ = ss(.16, .34, (hpic[:, 0] - hpic[:, 1]) / np.maximum(hpic[:, 0], .05)) * (ax < .22) * (z_ > (.0 if SEA else .08)) * (ph > -43) * (ph < 40) * (y_ < (.50 if SEA else .115)); 
if SEA: # behind the tongue the sculpture was left blue: there it is flesh as well. Inside is where the skin looks toward the middle of the open mouth
    mz = np.clip(z_, .02, .60); my = Hy + (mz - Hz) * np.tan(np.radians(MID)); ins = (HN * (np.c_[np.zeros(len(HP)), my, mz] - HP)).sum(1) > 0; ins &= (ax < .17) & (z_ > -.02) & (z_ < .50) & (np.abs(ph) < 60) & (hpic[:, 0] < hpic[:, 1] * 1.15); flesh_ = np.maximum(flesh_, ins * 1.0); print('blue inside', ins.sum())
    cy = (hpic[:, 2] > hpic[:, 0] * 2.2) & (hpic.mean(1) > .38); q = cy & (z_ > .12) & (z_ < .45) & (y_ > .45) & (ax < .20); print('eyes?', np.unique(np.c_[HP[q], HX[q]].round(2), axis=0)[:60])
deep_ = soft(flesh_ * ss(*((.58, .08) if SEA else (.80, .22)), z_), 2); HC = np.c_[deep_, np.zeros((len(HP), 2)), np.zeros(len(HP))]
# bones
HW = np.zeros((len(HP), len(names))); nd_ = np.array([np.linalg.norm(Bo - np.array([J[n][2], J[n][1]]), axis=1).argmin() for n in ('head', 'neck3', 'neck2', 'neck1')]); pos = Bl[nd_] # head, neck3, neck2, neck1 along the line
hh_ = 1 - ss(.02, .20, uA); mids = [(pos[1] + pos[2]) / 2, (pos[2] + pos[3]) / 2]; w2_ = ss(mids[0] - .03, mids[0] + .03, lb); w1_ = ss(mids[1] - .02, mids[1] + .03, lb); HW[:, ib['neck3']] = (1 - hh_) * (1 - w2_); HW[:, ib['neck2']] = (1 - hh_) * w2_ * (1 - w1_); w0_ = ss(pos[3] - .01, pos[3] + .05, lb); HW[:, ib['neck1']] = (1 - hh_) * w2_ * w1_ * (1 - w0_); HW[:, ib['chest']] = (1 - hh_) * w2_ * w1_ * w0_; HW[:, ib['head']] = hh_ * (1 - jw); HW[:, ib['jaw']] = hh_ * jw; HW = soft(HW, 3); HW /= HW.sum(1, keepdims=True)
# the old head goes
up_ = (W[:, [ib[n] for n in ('neck2', 'neck3', 'head', 'jaw')]].sum(1) > .35) & (P2[:, 1] > .078) | (W[:, [ib['head'], ib['jaw']]].sum(1) > .3); I2 = I2[~up_[I2].any(1)]; print('old head gone', up_.sum(), 'left', len(I2), 'new', len(HI), 'jaw', round(float(jw.sum())), 'flesh', round(float(flesh_.sum())), 'nose at', HX[:, 2].max().round(3))
# the edge of the breast where the old neck was is drawn on to the new one and tucked in under its scales; later it is given the very same bones, so that the two never part
_, wb = np.unique(P2.round(5), axis=0, return_inverse=True); wb = wb.ravel(); eb = np.sort(np.concatenate([np.c_[wb[I2[:, a_]], wb[I2[:, b_]]] for a_, b_ in ((0, 1), (1, 2), (2, 0))]), 1); ue, ct = np.unique(eb, axis=0, return_counts=True); first = np.zeros(wb.max() + 1, int); first[wb] = np.arange(len(wb)); edge_ = np.unique(ue[ct == 1]); ep = P2[first[edge_]]; ep = ep[(ep[:, 1] > .0) & (ep[:, 2] > .05) & (np.abs(ep[:, 0]) < .22)]
crest = SEA & (np.abs(P2[:, 0]) < .055) & (P2[:, 2] < .235) & (P2[:, 1] > .0); ep = ep[~(SEA & (np.abs(ep[:, 0]) < .055) & (ep[:, 2] < .235))]; dr = cKDTree(ep).query(P2)[0] + 9. * crest; kn = cKDTree(HX); dn, near_h = kn.query(P2, k=8); pull = (1 - ss(.004, .062, dr)) * (1 - ss(.10, .16, dn[:, 0])) * (P2[:, 1] > -.06); tg = (HX[near_h] - HM[near_h] * .007).mean(1); print('rim', len(ep), 'gap before', dn[dr < .002, 0].mean().round(3), dn[dr < .002, 0].max().round(3)); P2 = P2 + (tg - P2) * pull[:, None]; print('gap after', kn.query(P2[dr < .002])[0].max().round(3)); pull = 1 - ss(.02, .10, dr); pull *= (P2[:, 1] > -.08)
n0h = len(P2); f0h = len(I2); P2, N2, U2, I2, W, col = np.vstack([P2, HX]), np.vstack([N2, HM]), np.vstack([U2, HU]), np.vstack([I2, HI + n0h]), np.vstack([W, HW]), np.vstack([col, HC])
# ---- the living skeleton: where a handful of stiff bones told the skin what to do, now chains of small ones lie along a curve. The old bones stay as what the will moves; umbral.gd lays the chains along them, and the flesh follows the chains
def cat(a_, b_, c_, d_, t): return .5 * (2 * b_ + (c_ - a_) * t + (2 * a_ - 5 * b_ + 4 * c_ - d_) * t * t + (3 * b_ - a_ - 3 * c_ + d_) * t ** 3)
v3 = lambda n: np.array(J[n] if n in J else B[n][0], float); FINE = {}; FB = []; LINKS = []
def curve(pts, m=60, round_=1.0): # pts with one more at either end; gives points, and for each the joint it follows and how far on it is
    o = []
    for k_ in range(1, len(pts) - 2):
        for t in np.linspace(0, 1, m, endpoint=False): l_ = pts[k_] * (1 - t) + pts[k_ + 1] * t; o.append((l_ * (1 - round_) + cat(*pts[k_ - 1:k_ + 3], t) * round_, k_ - 1, t))
    o.append((pts[-2], len(pts) - 4, 1.0)); return o
def nodes(o, n): # n of them, the same way apart
    X_ = np.array([q[0] for q in o]); s_ = np.r_[0, np.cumsum(np.linalg.norm(np.diff(X_, axis=0), axis=1))]; r_ = []
    for v in np.linspace(0, s_[-1], n): i = min(np.searchsorted(s_, v), len(o) - 1); r_.append((o[i][0], o[i][1], o[i][2], v))
    return r_, X_, s_
# belly and breast belong to the ribs: only what lies close about the bones of a leg goes with the leg. What is given back is shared out along the trunk, and the seam smoothed over the skin
free_ = np.zeros(len(P2)); isH = np.arange(len(P2)) >= n0h
for l in ('FL', 'FR', 'HL', 'HR'):
    dl = np.full(len(P2), 9.)
    for k_ in 'abc': s_, e = [np.array(q_, float) for q_ in B[l + k_]]; L_ = e - s_; t_ = np.clip((P2 - s_) @ L_ / (L_ @ L_), 0, 1); dl = np.minimum(dl, np.linalg.norm(P2 - s_ - t_[:, None] * L_, axis=1))
    r0, r1 = (.050, .088) if l[0] == 'F' else (.066, .108); keep_ = np.where(isH, 1., 1 - ss(r0, r1, dl) * ss(B[l + 'b'][0][1] - .07, B[l + 'b'][0][1] + .01, P2[:, 1]))
    for k_ in 'abc': i_ = ib[l + k_]; free_ += W[:, i_] * (1 - keep_); W[:, i_] *= keep_
ds_ = np.stack([np.exp(-((P2[:, 2] - z_) / .075) ** 2) + 1e-5 for z_ in (-.07, .05, .19)], 1); ds_ /= ds_.sum(1, keepdims=True); W[:, [ib[b_] for b_ in ('hip', 'spine', 'chest')]] += free_[:, None] * ds_; print('given back to the ribs', round(float(free_.sum())))
_, wp_ = np.unique(P2.round(5), axis=0, return_inverse=True); wp_ = wp_.ravel(); n_ = wp_.max() + 1; e_ = np.concatenate([np.c_[wp_[I2[:, a_]], wp_[I2[:, b_]]] for a_, b_ in ((0, 1), (1, 2), (2, 0))]); A_ = coo_matrix((np.ones(len(e_) * 2), (np.r_[e_[:, 0], e_[:, 1]], np.r_[e_[:, 1], e_[:, 0]])), (n_, n_)).tocsr(); A_.data[:] = 1; dg_ = np.maximum(np.asarray(A_.sum(1)).ravel(), 1)[:, None]; cn_ = np.maximum(np.bincount(wp_, minlength=n_), 1)[:, None]; G0 = np.stack([np.bincount(wp_, W[:, q_], n_) for q_ in range(W.shape[1])], 1) / cn_; near_ = np.bincount(wp_, free_, n_)[:, None] / cn_[:]; near_ = np.minimum(1, near_ * 4)
for _ in range(10): near_ = np.maximum(near_, .9 * (A_ @ near_) / dg_)
G1 = G0.copy()
for _ in range(14): G1 = G1 * (1 - .6 * near_) + .6 * near_ * (A_ @ G1) / dg_
W = G1[wp_]; W /= W.sum(1, keepdims=True)
W[:n0h] = W[:n0h] * (1 - pull[:, None]) + W[n0h:][near_h].mean(1) * pull[:, None]; W /= W.sum(1, keepdims=True) # breast and neck move as one where they meet
if SEA: # the fins along his back are of his back: none of them goes with the neck
    cr = (ss(.075, .045, np.abs(P2[:, 0])) * ss(.265, .225, P2[:, 2]) * ~isH)[:, None]; nk_ = [ib[b_] for b_ in ('neck1', 'neck2', 'neck3', 'head', 'jaw')]; W[:, [ib['chest']]] += W[:, nk_].sum(1, keepdims=True) * cr; W[:, nk_] *= 1 - cr
W0_ = W.copy(); Wf = []
def chain(key, members, parts, span=.10):
    """members: the old bones whose share is dealt out; parts: [(name, nodes, X, s)] one behind the other"""
    share = sum(W0_[:, ib[m]] for m in members); XX = np.vstack([p_[2] for p_ in parts]); base = 0.; SS, NS, NN = [], [], []
    for nm, nd, X_, s_ in parts:
        SS.append(s_ + base); FINE[nm] = []
        for i, q in enumerate(nd): b_ = f'{nm}{i:02d}'; FB.append((b_, q[0])); FINE[nm].append([b_, None, int(q[1]), float(q[2])]); NS.append(q[3] + base); NN.append(len(FB) - 1)
        base += s_[-1] + 1e-4
    SS = np.concatenate(SS); NS = np.array(NS); tr = cKDTree(XX); sp = SS[tr.query(P2)[1]]; mid = {}
    for m in members: a_, b_ = B[m]; mid[m] = SS[tr.query((a_ + b_) / 2)[1]]
    se = sum(W0_[:, ib[m]] * mid[m] for m in members) / np.maximum(share, 1e-6); sp = np.clip(sp, se - span, se + span); j_ = np.clip(np.searchsorted(NS, sp) - 1, 0, len(NS) - 2); f_ = np.clip((sp - NS[j_]) / np.maximum(NS[j_ + 1] - NS[j_], 1e-6), 0, 1)
    M_ = np.zeros((len(P2), len(NS))); r_ = np.arange(len(P2)); M_[r_, j_] = 1 - f_; M_[r_, j_ + 1] += f_; Wf.append(M_ * share[:, None])
    for m in members: W[:, ib[m]] = 0
body_ = [v3(n) for n in ('tEnd', 't6', 't5', 't4', 't3', 't2', 't1', 'hip', 'spine', 'chest', 'neck1', 'neck2', 'neck3', 'head')]; up_ = body_[-1] + (body_[-1] - body_[-2]) * .6; out_ = body_[0] + (body_[0] - body_[1]) * .6
full = [out_] + body_ + [up_]; tail_ = curve(full[:9])[::-1]; trunk_ = curve(full[6:13]); neck_ = curve(full[10:])
tn, tX, ts = nodes(tail_, 29); un, uX, us = nodes(trunk_, 11); nn_, nX, ns = nodes(neck_, 13)
chain('body', ['t1', 't2', 't3', 't4', 't5', 't6', 'hip', 'spine', 'chest', 'neck1', 'neck2', 'neck3'], [('tl', [(q[0], q[1], q[2], ts[-1] - q[3]) for q in tn[:0:-1]], tX[::-1], ts[-1] - ts[::-1]), ('tr', un, uX, us), ('nk', nn_[1:], nX, ns)])
FINE['tl'] = FINE['tl'][::-1]
for sd, g_ in (('L', 1), ('R', -1)):
    m_ = np.array([g_, 1, 1]); S_, E_, H_ = [np.array(wing[i]) * m_ for i in range(3)]; f2 = np.array(tips[1]) * m_ - H_; f2 /= np.linalg.norm(f2)
    an_, aX, as_ = nodes(curve([S_ - (E_ - S_) * .5, S_, E_, H_, H_ + f2 * .12], round_=.6), 10); chain('a' + sd, [f'w{sd}a', f'w{sd}b'], [('a' + sd, an_, aX, as_)], .2)
    for i in range(4): t_ = np.array(tips[i]) * m_; X_ = np.array([H_ + (t_ - H_) * v for v in np.linspace(0, 1, 60)]); s_ = np.linspace(0, np.linalg.norm(t_ - H_), 60); chain(f'f{sd}{i + 1}', [f'w{sd}{i + 1}'], [(f'f{sd}{i + 1}', [(H_ + (t_ - H_) * v, 0, v, v * s_[-1]) for v in np.linspace(0, 1, 8)], X_, s_)], .2)
for l in ('FL', 'FR', 'HL', 'HR'): # the toes
    d_ = np.array(J[l + 'd'], float); m_ = ss(d_[2] - .015, d_[2] + .045, P2[:, 2]) * W[:, ib[l + 'c']]; W[:, ib[l + 'c']] -= m_; FB.append((l + 't', d_)); Wf.append(m_[:, None])
W = np.hstack([W] + Wf); W /= W.sum(1, keepdims=True); nc = len(names); names = names + [b_[0] for b_ in FB]; ib = {n: i for i, n in enumerate(names)}
for b_, q in FB: B[b_] = (q, q); UP[b_] = ''
print('fine bones', len(FB), {k: len(v) for k, v in FINE.items()})
# ---- saved
fl = P2[:, 1].min(); off_ = lambda v: [round(float(v[0]), 4), round(float(v[1] - fl), 4), round(float(v[2]), 4)]; O = {n: off_(B[n][0]) for n in names}; O.update({k: off_(v) for k, v in J.items() if k not in O}); [O.update({f'w{s_}{i + 1}e': off_(np.array(tips[i]) * [g_, 1, 1])}) for s_, g_ in (('L', 1), ('R', -1)) for i in range(4)]; O['tall'] = round(float(np.ptp(P2[:, 1])), 4); O['bite'] = [-.68, .16] if SEA else [-.585, .12]; O.update({'eye': [.056, .9055, .467]} if SEA else {}); O['fine'] = {k: [[q[0], q[2], round(q[3], 5)] for q in v] for k, v in FINE.items()}
def four(W): o = np.argsort(-W, 1)[:, :4]; w = np.take_along_axis(W, o, 1); return o, w / w.sum(1, keepdims=True)
o, w = four(W); P2[:, 1] -= fl; G = Glb(); [G.mat(k, baseColorFactor=[1, 1, 1, 1]) for k in ('skin', 'maw')]; ids = {n: i for i, n in enumerate(names)}
for n in names: r = O[UP[n]] if UP[n] else [0, 0, 0]; d = dict(name=n, translation=[round(O[n][k] - r[k], 5) for k in range(3)]); ch = [ids[y] for y in names if UP[y] == n]; d.update(dict(children=ch) if ch else {}); G.j['nodes'].append(d)
ibm = np.tile(np.eye(4), (len(names), 1, 1))
for n in names: ibm[ids[n], 3, :3] = -np.array(O[n])
air_ = np.c_[(1 - col[:, 1]) * -P2[:, 2] + col[:, 1] * (.5 - P2[:, 1]), np.abs(P2[:, 0])]  # how the air runs over him when he lies stretched out: along the body, across the wing from its front edge to the torn one; and how far out
el_ = np.linalg.norm(P2[I2[:, 0]] - P2[I2[:, 1]], axis=1)[col[I2[:, 0], 1] > .9]; print('wing mesh width', el_.mean().round(4), np.percentile(el_, 90).round(4))
part = lambda a, b, f, m: dict(p=P2[a:b], n=N2[a:b], c=col[a:b], i=(f - a).ravel(), u=U2[a:b], u2=air_[a:b], jt=o[a:b], w=w[a:b], mat=m)
me = G.mesh(WHO, [part(0, n0h, I2[:f0h], 'skin'), part(n0h, len(P2), I2[f0h:], 'maw')], node=False); G.j['skins'] = [dict(joints=list(range(len(names))), inverseBindMatrices=G.acc(ibm.reshape(-1, 16), 'MAT4'))]; G.j['nodes'].append(dict(name='body', mesh=me, skin=0)); G.j['scenes'][0]['nodes'] = [0] + list(range(nc, len(names))) + [len(names)]
G.save(GAME + f'/things/{WHO}.glb'); json.dump(O, open(GAME + f'/things/{WHO}.json', 'w')); Image.fromarray(z['a']).save(GAME + f'/tex/{WHO}_c.webp', quality=92); Image.fromarray(z['b'], 'RGBA').resize((1024, 1024), Image.BOX).save(GAME + f'/tex/{WHO}_n.webp', quality=92, exact=True); Image.fromarray(np.asarray(hzA)).save(GAME + f'/tex/{WHO}_hc.webp', quality=92); Image.fromarray(hz['b'], 'RGBA').save(GAME + f'/tex/{WHO}_hn.webp', quality=92, exact=True); print(len(I2), 'faces,', len(names), 'bones,', os.path.getsize(GAME + f'/things/{WHO}.glb') // 1024, 'KB')
if os.environ.get('LOOK'): np.savez(os.environ['LOOK'], P=P2, I=I2, U=U2, W=W, names=names, n0h=n0h)

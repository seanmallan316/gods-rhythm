"""What Asa wears, piece by piece -> a second skinned mesh "Dress" in game/people/asa.glb, game/tex/dress_c.webp, dress_n.webp, and where the cape and kilt are sewn on: people/asa_wear.json.
python tools/dress.py <folder with g*.npz from dress_bake.py and asa_full.glb (kept in tools)> <game folder>
asa_full.glb is he himself as he was modelled, in painted-on clothes. Everything the new clothes cover is left out of him, so that nothing can come through."""
import sys, json, struct, numpy as np
from PIL import Image
from scipy.spatial import cKDTree
SRC, GAME = sys.argv[1:3]; pi = np.pi; un = lambda v: v / np.maximum(np.linalg.norm(v, axis=-1, keepdims=True), 1e-12); ss = lambda a, b, x: (lambda t: t * t * (3 - 2 * t))(np.clip((np.asarray(x, float) - a) / (b - a), 0, 1))
d = open(SRC + '/asa_full.glb', 'rb').read(); n = struct.unpack('<I', d[12:16])[0]; J = json.loads(d[20:20 + n]); B = bytearray(d[28 + n:]); NC = dict(SCALAR=1, VEC2=2, VEC3=3, VEC4=4, MAT4=16); CT = {5126: '<f4', 5123: '<u2', 5125: '<u4', 5121: 'u1'}
def acc(i): a = J['accessors'][i]; v = J['bufferViews'][a['bufferView']]; k = NC[a['type']]; o = np.frombuffer(bytes(B), CT[a['componentType']], a['count'] * k, v.get('byteOffset', 0) + a.get('byteOffset', 0)).reshape(-1, k); return o / {5123: 65535., 5121: 255.}[a['componentType']] if a.get('normalized') else o
pr = J['meshes'][0]['primitives'][0]; A = pr['attributes']; BP, BN, BU, BJ, BW, BI = acc(A['POSITION']).astype(float), acc(A['NORMAL']).astype(float), acc(A['TEXCOORD_0']).astype(float), acc(A['JOINTS_0']).astype(int), acc(A['WEIGHTS_0']).astype(float), acc(pr['indices']).reshape(-1, 3).astype(int)
names = [J['nodes'][q]['name'] for q in J['skins'][0]['joints']]; ids = {k: i for i, k in enumerate(names)}; ib = acc(J['skins'][0]['inverseBindMatrices']).reshape(-1, 4, 4); at = {k: np.linalg.inv(ib[i].T)[:3, 3] for i, k in enumerate(names)}
BD = np.zeros((len(BP), len(names))); [np.add.at(BD, (np.arange(len(BP)), BJ[:, k]), BW[:, k]) for k in range(4)]; flesh = BP[:, 1] < 1.19; flesh &= BU[:, 0] < 1.5; FT = cKDTree(BP[flesh]); FD = BD[flesh]
def carry(p, k=24, ban=()): # which bones move a point: those of the body nearest to it
    dd, q = FT.query(p, k); w = (FD[q] / (dd[:, :, None] + .01) ** 2).sum(1)
    for b in ban: w[:, [i for i, x in enumerate(names) if b in x]] = 0
    return w / np.maximum(w.sum(1, keepdims=True), 1e-9)
def smooth(x, I, times, keep=None): # evened out over the cloth
    _, inv = np.unique(keep.round(5), axis=0, return_inverse=True) if keep is not None else (0, np.arange(len(x))); inv = inv.ravel(); m = inv.max() + 1; c = np.zeros(m); np.add.at(c, inv, 1); y = np.zeros((m, x.shape[1])); np.add.at(y, inv, x); y /= c[:, None]; E = np.unique(np.sort(np.vstack([inv[I[:, [0, 1]]], inv[I[:, [1, 2]]], inv[I[:, [2, 0]]]]), 1), axis=0)
    for _ in range(times): s, c = np.zeros_like(y), np.zeros(m); np.add.at(s, E[:, 0], y[E[:, 1]]); np.add.at(s, E[:, 1], y[E[:, 0]]); np.add.at(c, E.ravel(), 1); y = y * .5 + s / np.maximum(c, 1)[:, None] * .5
    return y[inv]
def normals(P, I, N0): # of the bent form, keeping the soft and hard edges the piece had
    f = np.cross(P[I[:, 1]] - P[I[:, 0]], P[I[:, 2]] - P[I[:, 0]]); _, inv = np.unique(P.round(5), axis=0, return_inverse=True); inv = inv.ravel(); n = np.zeros((inv.max() + 1, 3)); [np.add.at(n, inv[I[:, k]], f) for k in range(3)]; return un(n)[inv]
TILE = dict(gshirt=(0, 0, 1024), ghood=(1024, 0, 1024), gboot=(0, 1024, 1024), gcowl=(1024, 1024, 512), gbelt=(1536, 1024, 512), glegs=(1024, 1536, 512), gbracer=(1536, 1536, 512)); C, R = np.zeros((2048, 2048, 3), 'u1'), np.zeros((2048, 2048, 4), 'u1')
def piece(n):
    z = np.load(f'{SRC}/{n}.npz'); x, y, s = TILE[n]; C[y:y + s, x:x + s] = z['a']; R[y:y + s, x:x + s] = z['b']; return z['q'].astype(float), z['n'].astype(float), z['u'].astype(float) * s / 2048 + [x / 2048, y / 2048], z['t'].astype(int)
def cut(P, N, U, I, s): # only what has s < 0 stays; triangles across the line are parted
    nP, nN, nU, out, k = [P], [N], [U], list(I[(s[I] <= 0).all(1)]), len(P)
    for t in I[(s[I] > 0).any(1) & (s[I] < 0).any(1)]:
        poly = []
        for a, b in ((0, 1), (1, 2), (2, 0)):
            i, j = t[a], t[b]
            if s[i] <= 0: poly.append(i)
            if s[i] * s[j] < 0: q = s[i] / (s[i] - s[j]); nP.append((P[i] * (1 - q) + P[j] * q)[None]); nN.append((N[i] * (1 - q) + N[j] * q)[None]); nU.append((U[i] * (1 - q) + U[j] * q)[None]); poly.append(k); k += 1
        for z in range(1, len(poly) - 1): out.append([poly[0], poly[z], poly[z + 1]])
    P, N, U, I = np.vstack(nP), un(np.vstack(nN)), np.vstack(nU), np.array(out); us, v = np.unique(I, return_inverse=True); return P[us], N[us], U[us], v.reshape(-1, 3)
V = []; K = 0 # all pieces: points, normals, pictures, colour (r cloth 1 / leather 0, a what it is: 1 picture, .5 skin, .25 cord), weights, faces
def add(P, N, U, I, col, W): global K; V.append((P, un(N), U, np.broadcast_to(np.asarray(col, float), (len(P), 4)), W, I + K)); K += len(P); print('  ', len(I), 'faces', P.min(0).round(3), P.max(0).round(3))
def rot(a, ax): c, s = np.cos(a), np.sin(a); return {'x': np.array([[1, 0, 0], [0, c, -s], [0, s, c]]), 'y': np.array([[c, 0, s], [0, 1, 0], [-s, 0, c]]), 'z': np.array([[c, -s, 0], [s, c, 0], [0, 0, 1]])}[ax]
def tube(path, r, col, W, sides=5): # a cord along points
    Q = np.asarray(path, float); T = un(np.gradient(Q, axis=0)); S = un(np.cross(T, [.31, .2, .93])); M = np.cross(T, S); m = len(Q); a = np.arange(sides) * 2 * pi / sides; r = np.broadcast_to(r, m)[:, None]; P, N = [], []
    for x in a: nn = S * np.cos(x) + M * np.sin(x); P.append(Q + nn * r); N.append(nn)
    I = [[k * m + i, k * m + i + 1, (k + 1) % sides * m + i] for k in range(sides) for i in range(m - 1)] + [[k * m + i + 1, (k + 1) % sides * m + i + 1, (k + 1) % sides * m + i] for k in range(sides) for i in range(m - 1)]; P = np.vstack(P); add(P, np.vstack(N), np.c_[np.tile(np.linspace(0, 1, m), sides), np.zeros(m * sides)], np.array(I), [*col, .25], W(P) if callable(W) else np.broadcast_to(W, (len(P), len(names))))
only = lambda b: np.eye(len(names))[ids[b]]
# ------------------------------------------------------------ the shirt: coarse linen, sleeves rolled up
P, N, U, I = piece('gshirt'); k = .335; c0 = np.array([.42, .28]); Q = P.copy(); g = np.sign(P[:, 0]); x = np.abs(P[:, 0]); w = ss(.36, .60, x + .25 * np.maximum(0, .1 - P[:, 1])) * ss(-.25, -.02, P[:, 1]); a = np.radians(43) * w; dx, dy = x - c0[0], P[:, 1] - c0[1]
ax = np.array([np.cos(np.radians(22)), -np.sin(np.radians(22))]); sl = dx * ax[0] + dy * ax[1]; sd = -dx * ax[1] + dy * ax[0]; zz = P[:, 2]; zc = zz[w > .95].mean(); f = 1 + .08 * w; h = 1 + .44 * w * ss(.0, .3, sl); dx, dy = sl * f * ax[0] - sd * h * ax[1], sl * f * ax[1] + sd * h * ax[0]
Q[:, 0] = g * (c0[0] + dx * np.cos(a) + dy * np.sin(a)) * k; Q[:, 1] = 1.066 + (-dx * np.sin(a) + dy * np.cos(a)) * k; Q[:, 1] = np.where(Q[:, 1] > 1.13, 1.13 + (Q[:, 1] - 1.13) * .45, Q[:, 1]); Q[:, 2] = (zz - zc * w) * k * h * (1.0 + .0 * w) + .004 * (1 - w) - .030 * w + .014 * ss(.95, .8, Q[:, 1]) * (1 - w)
Q, N, U, I = cut(Q, N, U, I, .772 - Q[:, 1]); Q, N, U, I = cut(Q, N, U, I, Q[:, 1] - 1.118 - .5 * np.maximum(0, np.abs(Q[:, 0]) - .09)); # the collar would only show above the cowl
if 1:
    SH = (Q, normals(Q, I, N)); W = carry(Q, ban=('Head', 'head', 'Hand', 'ForeArm')); W = smooth(W, I, 5, Q); SHIRT = (Q, U, I, W)
# the skin in its open collar
m = (BP[:, 1] > .985) & (BP[:, 1] < 1.16) & (np.abs(BP[:, 0]) < .075) & (BP[:, 2] > .0); t = BI[m[BI].all(1)]; us, v = np.unique(t, return_inverse=True); q = BP[us] - BN[us] * .010; q[:, 2] -= .004; add(q, BN[us], BU[us] * 0, v.reshape(-1, 3), [.80, .53, .38, .5], BD[us])
# ------------------------------------------------------------ breeches and socks
P, N, U, I = piece('glegs'); Q = P.copy(); Q[:, 1] = np.interp(P[:, 1], [-.95, -.33, -.27, .95], [.16, .362, .385, .815]); g = np.where(P[:, 0] >= 0, 1, -1); ys = np.linspace(.16, .815, 24)
def legs_at(P, y, mx, e=.02): # middle and half width of a leg at a height
    o = []
    for h in y: q = P[(np.abs(P[:, 1] - h) < e) & (P[:, 0] > .004) & (P[:, 0] < mx)]; o.append([(q[:, 0].min() + q[:, 0].max()) / 2, (q[:, 2].min() + q[:, 2].max()) / 2, np.ptp(q[:, 0]) / 2, np.ptp(q[:, 2]) / 2])
    o = np.array(o); return np.array([np.convolve(np.pad(o[:, i], 2, 'edge'), np.ones(5) / 5, 'valid') for i in range(4)]).T
la, lb = legs_at(Q, ys, 1.), legs_at(BP, ys, .2); fa = lambda y, i: np.interp(y, ys, la[:, i]); fb = lambda y, i: np.interp(y, ys, lb[:, i]); up = ss(.60, .70, Q[:, 1]); y = Q[:, 1]; kx = np.clip(fb(y, 2) / fa(y, 2), .1, .5); kz = fb(y, 3) / fa(y, 3) * .98
bulge = 1 + .08 * ss(.56, .44, y) * ss(.38, .40, y) - .22 * ss(.385, .36, y); Xl = g * (fb(y, 0) + (np.abs(P[:, 0]) - fa(y, 0)) * kx * bulge); Xu = P[:, 0] * (.150 / .33); Q[:, 0] = Xl * (1 - up) + Xu * up; Q[:, 2] = fb(y, 1) + (P[:, 2] - fa(y, 1)) * kz * bulge
Q, N, U, I = cut(Q, N, U, I, .27 - Q[:, 1]); W = smooth(carry(Q, ban=('Arm', 'Hand')), I, 3, Q); add(Q, normals(Q, I, N), U, I, [1, 0, 0, 1], W)
# ------------------------------------------------------------ boots: one boot, and its mirror
P, N, U, I = piece('gboot'); sole = P[P[:, 1] < -.85]; c = sole.mean(0); _, v = np.linalg.eigh(np.cov((sole - c)[:, [0, 2]].T)); ax = v[:, 1]; shaft = P[P[:, 1] > .2].mean(0); ax = ax * (1 if (c - shaft)[[0, 2]] @ ax > 0 else -1); print('toe of the boot points', ax.round(2)); side = np.array([-ax[1], ax[0]]); q = (P - shaft)[:, [0, 2]]; F_ = np.c_[q @ side, P[:, 1], q @ ax]
for g, L in ((1, 'Left'), (-1, 'Right')):
    fo, lg = at[L + 'Foot'], at[L + 'Leg']; bf = BP[(BP[:, 1] < .045) & (BP[:, 0] * g > 0)]; bc = bf.mean(0); _, v = np.linalg.eigh(np.cov((bf - bc)[:, [0, 2]].T)); d2 = v[:, 1] * np.sign(v[1, 1]); s2 = np.array([-d2[1], d2[0]]) * -1; r = (bf - bc)[:, [0, 2]] @ d2; X, Y, Z = F_[:, 0], F_[:, 1], F_[:, 2]; X = X * (1 if True else 0)
    hei = np.interp(Y, [-.95, -.60, .95], [0, .070, .345]); ln = np.ptp(r) * 1.05; z0, z1 = Z[Y < -.85].min(), Z[Y < -.85].max(); along = r.min() - .004 + (Z - z0) / (z1 - z0) * ln; wd = np.ptp((bf - bc)[:, [0, 2]] @ s2) * 1.03; low = Y < -.8; across = (X - (X[low].min() + X[low].max()) / 2) / np.ptp(X[low]) * wd
    foot = np.c_[bc[0] + along * d2[0] + across * g * s2[0], hei, bc[2] + along * d2[1] + across * g * s2[1]]; sy = np.linspace(.05, .345, 12); lc = np.array([[fb(max(h, .16), 0) * g, fb(max(h, .16), 1)] for h in sy]); tp = np.clip(hei, .05, .345); cx, cz = np.interp(tp, sy, lc[:, 0]), np.interp(tp, sy, lc[:, 1]); hi_ = Y > 0; rx, rz = np.ptp(X[hi_ & (Y < .55)]) / 2, np.ptp(Z[hi_ & (Y < .55)]) / 2; ks = .068 / rx, .072 / rz; mx, mz = X[hi_ & (Y < .55)].mean(), Z[hi_ & (Y < .55)].mean()
    u1, u2 = (X - mx) * ks[0] * g, (Z - mz) * ks[1]; sh = np.c_[cx + u1 * s2[0] + u2 * d2[0], hei, cz + u1 * s2[1] + u2 * d2[1]]; w = ss(.085, .17, hei)[:, None]; Q = foot * (1 - w) + sh * w; I2 = I if np.linalg.det(np.array([[s2[0] * g, 0, d2[0]], [0, 1, 0], [s2[1] * g, 0, d2[1]]])) * np.sign(np.linalg.det(np.array([[side[0], 0, ax[0]], [0, 1, 0], [side[1], 0, ax[1]]]))) > 0 else I[:, ::-1]
    add(Q, normals(Q, I2, N), U, I2, [0, 0, 0, 1], smooth(carry(Q, ban=('Right' if g > 0 else 'Left', 'Hips', 'UpLeg')), I2, 4, Q))
# ------------------------------------------------------------ bracers
P, N, U, I = piece('gbracer')
for g, L in ((1, 'Left'), (-1, 'Right')):
    a, b = at[L + 'ForeArm'], at[L + 'Hand']; D = un(b - a); l = np.linalg.norm(b - a); q = BP[flesh & (BP[:, 0] * g > .15)]; s = (q - a) @ D; o = []
    for tt in (.35, .6, .9): m = np.abs(s - tt * l) < .012; r = q[m] - a - np.outer(s[m], D); r = r[np.linalg.norm(r, axis=1) < .075]; o.append(np.r_[(r.min(0) + r.max(0)) / 2, np.linalg.norm(r - (r.min(0) + r.max(0)) / 2, axis=1).mean()])
    o = np.array(o); tt = .33 + (.95 - P[:, 1]) / 1.9 * .71; out = un(np.array([g, 0, .25]) - D * (np.array([g, 0, .25]) @ D)); oth = np.cross(D, out) * g; ce = np.array([np.interp(tt, (.35, .6, .9), o[:, i]) for i in range(3)]).T; rr = np.interp(tt, (.35, .6, .9), o[:, 3]) * 1.16; ys = np.linspace(-.95, .95, 9); cm = np.array([(lambda q: [(q[:, 0].min() + q[:, 0].max()) / 2, (q[:, 2].min() + q[:, 2].max()) / 2, np.hypot(q[:, 0] - (q[:, 0].min() + q[:, 0].max()) / 2, q[:, 2] - (q[:, 2].min() + q[:, 2].max()) / 2).mean()])(P[np.abs(P[:, 1] - h) < .15]) for h in ys]); mx, mz, mr = [np.interp(P[:, 1], ys, cm[:, i]) for i in range(3)]
    X, Z = (P[:, 0] - mx) / mr * rr, (P[:, 2] - mz) / mr * rr; Q = a + D * (tt * l)[:, None] + ce + out * Z[:, None] + oth * X[:, None]; fl = np.linalg.det(np.array([oth, -D, out])) < 0; I2 = I[:, ::-1] if fl else I; add(Q, normals(Q, I2, N), U, I2, [0, 0, 0, 1], smooth(carry(Q, 24, ('Hand', 'UpLeg', 'Hips', 'Spine')), I2, 3, Q))
# ------------------------------------------------------------ the belt with its pouches
P, N, U, I = piece('gbelt'); r = np.hypot(P[:, 0], P[:, 2]); a = np.arctan2(P[:, 0], P[:, 2]); rin = .60; ex = r - rin; rx, rz = .161, .139; dn = np.maximum(0, .16 - P[:, 1]); rr = np.where(ex > 0, ex * .17, ex * .24) + .30 * dn * .26 + .004 * ss(0, .05, dn); yb = .803; Q = np.c_[np.sin(a) * (rx + rr), yb + (P[:, 1] - .30) * .235, np.cos(a) * (rz + rr) + .008]; add(Q, normals(Q, I, N), U, I, [0, 0, 0, 1], np.broadcast_to(only('Hips'), (len(Q), len(names))))
# ------------------------------------------------------------ the mantle of the cloak with its hood lying on his back; open in front, its edges braided
P, N, U, I = piece('ghood'); bc = np.array([.42, .35, .06]); br = np.linalg.norm(P - bc, axis=1) < .115; tb = br[I].all(1); BRO = (P, N, U, I[tb]); I = I[~br[I].any(1)]; ax2 = np.abs(P[:, 0]) * .238; Q = np.c_[-P[:, 0] * .238, 1.158 + (P[:, 1] - .52) * .262 * (1 - .42 * ss(.07, .19, ax2)), -P[:, 2] * .262 - .012]; Q[:, 2] -= .070 * ss(1.08, .93, Q[:, 1]) * ss(.03, -.06, Q[:, 2])
oo = flesh & (BP[:, 1] > .7); dd_, nq = cKDTree(BP[oo]).query(SH[0]); out_ = ((SH[1] * BN[oo][nq]).sum(1) > .25) & (((SH[0] - BP[oo][nq]) * BN[oo][nq]).sum(1) > -.004); TP = np.vstack([BP[oo] + BN[oo] * .016, SH[0][out_]]); TN = np.vstack([BN[oo], SH[1][out_]]); TS = cKDTree(TP) # he himself and the outside of his shirt
def clear(Q, I, gap, times=6): # it lies on him, a finger's breadth away
    for z in range(times):
        dd, q = TS.query(Q, 4); s = ((Q[:, None] - TP[q]) * TN[q]).sum(2); push = np.where(dd < .12, np.maximum(0, gap - s), 0).max(1); mv = un(TN[q].mean(1) + [0, .3, 0]) * push[:, None]; Q = Q + (smooth(mv, I, 3, Q) * 1.5 if z < times - 3 else mv * .9)
        if z == times - 4: Q = smooth(Q, I, 2, Q)
    return Q
Q = clear(Q, I, .015, 14); edge = lambda q: q[:, 2] - (.095 - .52 * np.maximum(0, np.abs(q[:, 0]) - .055)); Q, N, U, I = cut(Q, N, U, I, edge(Q)); Q, N, U, I = cut(Q, N, U, I, Q[:, 1] - 1.142); Q, N, U, I = cut(Q, N, U, I, np.minimum(Q[:, 2] + .045 - .25 * np.maximum(0, Q[:, 1] - .97), 1.055 - Q[:, 1])); us, v = np.unique(I, return_inverse=True); MW = carry(Q, 30, ('Head', 'head', 'ForeArm', 'Hand')); [MW.__setitem__((slice(None), ids[a_ + 'Shoulder']), MW[:, ids[a_ + 'Shoulder']] + .35 * MW[:, ids[a_ + 'Arm']]) or MW.__setitem__((slice(None), ids[a_ + 'Arm']), .65 * MW[:, ids[a_ + 'Arm']]) for a_ in ('Left', 'Right')]; MW = smooth(MW, I, 12, Q); add(Q, normals(Q, I, N), U, I, [1, 0, 0, 1], MW)
sq, su, si, sw_ = SHIRT; add(sq, SH[1], su, si, [1, 0, 0, 1], sw_)
# its braid: three strands, over and under, along the cut
_, inv = np.unique(Q.round(5), axis=0, return_inverse=True); inv = inv.ravel(); E = {}
for t in inv[I]:
    for x, y in ((0, 1), (1, 2), (2, 0)): e = tuple(sorted((t[x], t[y]))); E[e] = E.get(e, 0) + 1
pt = np.zeros((inv.max() + 1, 3)); pt[inv] = Q; oe = [e for e, n_ in E.items() if n_ == 1 and (np.abs(edge(pt[list(e)])) < 2e-4).all()]; MT = cKDTree(Q)
for g in (1, -1):
    q = pt[np.unique([i for e in oe for i in e if pt[i, 0] * g > 0])]; q = q[q[:, 1] < 1.145]; o = np.argsort(-q[:, 1]); q = q[o]; ys = np.linspace(q[:, 1].max(), q[:, 1].min(), 16); L = np.array([q[np.argsort(np.abs(q[:, 1] - h))[:5]] .mean(0) if len(q) > 5 else q.mean(0) for h in ys]); L = np.array([np.polyval(np.polyfit(np.linspace(0, 1, 16), L[:, i], 3), np.linspace(0, 1, 16)) for i in range(3)]).T; s = np.r_[0, np.cumsum(np.linalg.norm(np.diff(L, axis=0), axis=1))]; t = np.linspace(0, s[-1], 54); L = np.array([np.interp(t, s, L[:, i]) for i in range(3)]).T; T = un(np.gradient(L, axis=0)); nn = un(np.array([np.array([g * .5, .35, .8])] * 54)); S = un(np.cross(T, nn)); nn = np.cross(S, T); ph = t / .0125 * 1.05
    for j in range(3): f = ph + j * 2 * pi / 3; tube(L + S * (np.sin(f) * .0065)[:, None] + nn * (.004 + np.sin(2 * f) * .0028)[:, None], .0042, ([.80, .58, .24], [.80, .58, .24], [.34, .20, .11])[j], lambda q: carry(q, 30, ('Head', 'head', 'ForeArm', 'Hand')), 4)
# the brooch of the sun, and two leather cords with brass ends
P, N, U, I = BRO; us, v = np.unique(I, return_inverse=True); P, N, U, I = P[us], N[us], U[us], v.reshape(-1, 3); c = P.mean(0); _, v = np.linalg.eigh(np.cov((P - c).T)); z = v[:, 0]; z = z * (1 if z @ np.array([.6, .4, .3]) > 0 else -1); y = un(np.array([0, 1, 0]) - z * z[1]); x = np.cross(y, z); zt = un(np.array([-.42, .30, .86])); yt = un(np.array([0, 1, 0]) - zt * zt[1]); xt = np.cross(yt, zt); q = P - c; BC = np.array([-.092, 1.055, .118]); kb = .030 / np.percentile(np.linalg.norm(q, axis=1), 85)
Q = BC + (q @ x)[:, None] * xt * kb + (q @ y)[:, None] * yt * kb + (q @ z)[:, None] * zt * kb; bw = carry(BC[None] - [0, 0, .02], 40, ('Head', 'head', 'ForeArm', 'Hand'))[0]; add(Q, normals(Q, I, N), U, I, [0, 0, 0, 1], np.broadcast_to(bw, (len(Q), len(names))))
for j, (dx, l) in enumerate(((-.010, .085), (.008, .105), (.0, .070))): t = np.linspace(0, 1, 9); q = BC + np.c_[dx * (1 + t * .8) + .003 * np.sin(t * 6 + j), -.020 - t * l, -.004 + t * .006 * j * 0 - .002 * t]; tube(q, .0026, [.30, .17, .09], bw, 5); tube(q[-3:] - [0, .004, 0], np.array([.0035, .0055, .004]), [.80, .58, .24], bw, 6)
# ------------------------------------------------------------ the knitted cowl, slack round his neck
P, N, U, I = piece('gcowl'); y = P[:, 1]; Q = np.c_[P[:, 0] * .168, 1.122 + y * .100, P[:, 2] * .142 + .002 + .010 * ss(.0, .8, P[:, 2])]; Q[:, 1] += .030 * ss(.1, -.8, P[:, 2]) - .010 * ss(.2, .9, P[:, 2]); Q = Q * [1, 1, 1]; W = carry(Q, 40, ('Head', 'head', 'Arm', 'Hand')); W = smooth(W, I, 10, Q); add(Q, normals(Q, I, N), U, I, [1, 0, 0, 1], W)
# ------------------------------------------------------------ what of him is covered is left out
hide = np.zeros(len(BP), bool); ax_ = np.abs(BP[:, 0]); y = BP[:, 1]; hide |= (y < 1.085) & (ax_ < .135); hide |= (y < .88) & (ax_ < .205); hide |= (y < 1.145) & (ax_ < .16) & (BP[:, 2] < -.045); hide |= (y < 1.108) & (ax_ > .040) & (ax_ < .135); hide |= (y < 1.16) & (ax_ > .070) & (ax_ < .16) & (y > 1.0)
for g, L in ((1, 'Left'), (-1, 'Right')):
    S, E_, H = at[L + 'Arm'], at[L + 'ForeArm'], at[L + 'Hand']; m = BP[:, 0] * g > .10; D = E_ - S; t = (BP - S) @ D / (D @ D); D2 = H - E_; t2 = (BP - E_) @ D2 / (D2 @ D2); hide |= m & (t < .80) & (y > .85); hide |= m & (t2 > .41) & (t2 < .99) & (t > .8)
hide &= (y < 1.19) & (BU[:, 0] < 1.5); keep = ~hide[BI].all(1); print('he himself:', len(BI), '->', keep.sum())
# ------------------------------------------------------------ into the file
P, N, U, Cc, W = [np.vstack([v[i] for v in V]) for i in range(5)]; I = np.vstack([v[5] for v in V]); t4 = np.argsort(-W, 1)[:, :4]; w4 = np.take_along_axis(W, t4, 1); w4 /= w4.sum(1, keepdims=True); print('dress', len(P), 'points', len(I), 'faces'); np.savez(SRC + '/dress_view.npz', P=P, N=N, U=U, C=Cc, I=I, BP=BP, BN=BN, BU=BU, BI=BI[keep])
for n_, k, g_ in (('gcowl', .42, .92), ('ghood', .06, .80), ('gshirt', .22, .97)): x, y, z = TILE[n_]; q = C[y:y + z, x:x + z].astype(float); l = (q @ [.3, .55, .15])[..., None]; C[y:y + z, x:x + z] = np.clip((q * (1 - k) + l * k) * g_, 0, 255) # the light of these isles makes every blue bluer
Image.fromarray(C).save(GAME + '/tex/dress_c.webp', quality=90); Image.fromarray(np.dstack([R[..., 0], R[..., 1], R[..., 2], np.maximum(R[..., 3], 3)]), 'RGBA').save(GAME + '/tex/dress_n.webp', quality=92, exact=True)
def put(a, ct, typ, norm=False, mm=False):
    a = np.ascontiguousarray(a, CT[ct]); B.extend(b'\0' * (-len(B) % 4)); J['bufferViews'].append(dict(buffer=0, byteOffset=len(B), byteLength=a.nbytes)); B.extend(a.tobytes()); q = dict(bufferView=len(J['bufferViews']) - 1, componentType=ct, count=len(a), type=typ)
    if norm: q['normalized'] = True
    if mm: q['min'] = [float(v) for v in a.min(0)]; q['max'] = [float(v) for v in a.max(0)]
    J['accessors'].append(q); return len(J['accessors']) - 1
pr['indices'] = put(BI[keep].reshape(-1, 1), 5125, 'SCALAR'); J['materials'].append(dict(name='Dress', doubleSided=True, pbrMetallicRoughness=dict(metallicFactor=0)))
J['meshes'].append(dict(name='Dress', primitives=[dict(attributes=dict(POSITION=put(P, 5126, 'VEC3', mm=True), NORMAL=put(N, 5126, 'VEC3'), TEXCOORD_0=put(U, 5126, 'VEC2'), COLOR_0=put(np.round(Cc * 65535), 5123, 'VEC4', True), JOINTS_0=put(t4, 5121, 'VEC4'), WEIGHTS_0=put(w4, 5126, 'VEC4')), indices=put(I.reshape(-1, 1), 5125, 'SCALAR'), material=len(J['materials']) - 1)]))
body_ = next(i for i, x in enumerate(J['nodes']) if 'mesh' in x); J['nodes'].append(dict(name='Dress', mesh=len(J['meshes']) - 1, skin=J['nodes'][body_]['skin'])); new = len(J['nodes']) - 1; par = [x for x in J['nodes'] if body_ in x.get('children', [])]; (par[0]['children'] if par else J['scenes'][0]['nodes']).append(new)
B.extend(b'\0' * (-len(B) % 4)); J['buffers'] = [dict(byteLength=len(B))]; h = json.dumps(J, separators=(',', ':')).encode(); h += b' ' * (-len(h) % 4); open(GAME + '/people/asa.glb', 'wb').write(b'glTF' + struct.pack('<II', 2, 28 + len(h) + len(B)) + struct.pack('<I', len(h)) + b'JSON' + h + struct.pack('<I', len(B)) + b'BIN\0' + bytes(B))
# ------------------------------------------------------------ where the cloth is sewn on: the cape along his shoulders under the mantle and once more below it; the kilt under the belt
def pins(L, ban=(), w=None):
    L = np.asarray(L, float); w = carry(L, 30, ban) if w is None else w; o = []
    for p, x in zip(L, w): t = np.argsort(-x)[:4]; v = x[t] / x[t].sum(); o.append([[int(q) for q in t], [round(float(q), 4) for q in v], [round(float(q), 4) for q in p]])
    return o
CW, KW = 6, 11; cp, c1 = [], []
for i in range(CW): u = 1 - 2 * i / (CW - 1); a = (i / (CW - 1) - .5) * 2 * 1.62; cp.append([-np.sin(a) * .150, 1.078 - .012 * u * u, -np.cos(a) * .092 - .014]); c1.append([-np.sin(a) * .158, .965, -.120 + .068 * abs(u) ** 2.4])
kl = [[np.sin(i / KW * 2 * pi) * .158, yb - .010, np.cos(i / KW * 2 * pi) * .134 + .008] for i in range(KW)]; json.dump(dict(cape=pins(cp, ('ForeArm', 'Head')), cape1=pins(c1, ('Arm', 'Head', 'Hand')), kilt=pins(kl, w=np.tile(only('Hips'), (KW, 1)))), open(GAME + '/people/asa_wear.json', 'w'), separators=(',', ':'))

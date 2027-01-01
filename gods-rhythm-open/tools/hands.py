"""Asa's hands for the close view: hands.py <hand.glb, a right hand with straight fingers> <people folder> -> hands.glb (handR, handL with 16 bones each), hands.json (poses on the Helix)
   Frame of a hand: origin at the wrist, z along the fingers, y out of the back of the hand, x to his left. The same frame the Helix has when he holds it."""
import sys, json, struct, io, numpy as np
from PIL import Image
from scipy.optimize import least_squares
from scipy.sparse import coo_matrix, diags
from glb import Glb
SRC, OUT = sys.argv[1:3]; K = .1045
CT = {5126: '<f4', 5123: '<u2', 5125: '<u4', 5121: 'u1'}; NC = dict(SCALAR=1, VEC2=2, VEC3=3, VEC4=4)
d = open(SRC, 'rb').read(); n = struct.unpack('<I', d[12:16])[0]; j = json.loads(d[20:20 + n]); b = d[28 + n:]
def acc(i): a = j['accessors'][i]; v = j['bufferViews'][a['bufferView']]; k = NC[a['type']]; return np.frombuffer(b, CT[a['componentType']], a['count'] * k, v.get('byteOffset', 0) + a.get('byteOffset', 0)).reshape(-1, k)
p = j['meshes'][0]['primitives'][0]; A = p['attributes']; P0, N0, UV, I = acc(A['POSITION']).astype(float), acc(A['NORMAL']).astype(float), acc(A['TEXCOORD_0']).astype(float), acc(p['indices']).reshape(-1, 3).astype(int)
im = j['images'][j['textures'][j['materials'][0]['pbrMetallicRoughness']['baseColorTexture']['index']]['source']]; v = j['bufferViews'][im['bufferView']]; T = np.array(Image.open(io.BytesIO(b[v.get('byteOffset', 0):v.get('byteOffset', 0) + v['byteLength']])).convert('RGB'))
# ---- where the joints are (measured on the model), the middle of the finger there found in the mesh itself
XY = dict(index=[(.150, .08), (.195, .44), (.235, .655), (.272, .84)], middle=[(-.100, .115), (-.100, .50), (-.102, .745), (-.105, .95)], ring=[(-.290, .07), (-.365, .425), (-.415, .64), (-.452, .82)], pinky=[(-.435, -.02), (-.545, .245), (-.610, .405), (-.668, .54)], thumb=[(.17, -.42), (.36, -.18), (.54, -.02), (.69, .11)])
to = lambda q: np.c_[q[:, 0], -q[:, 2], q[:, 1]]; W0 = np.array([-.11, -.56, 0.])
def mid(xy, r=.075): q = np.hypot(P0[:, 0] - xy[0], P0[:, 1] - xy[1]) < r; z = P0[q, 2]; return np.array([xy[0], xy[1], (np.percentile(z, 3) + np.percentile(z, 97)) / 2])
J0 = {f: np.array([mid(q) for q in L]) for f, L in XY.items()}; W0[2] = mid(W0[:2], .12)[2]
for f in J0: J0[f][3, 2] = J0[f][2, 2] + (J0[f][2, 2] - J0[f][1, 2]) * .8 if abs(J0[f][3, 2] - J0[f][2, 2]) > .06 else J0[f][3, 2]
P = to(P0 - W0) * K; N = to(N0); J = {f: to(q - W0) * K for f, q in J0.items()}; F = ['thumb', 'index', 'middle', 'ring', 'pinky']; BN = ['hand'] + [f'{f}{i}' for f in F for i in range(3)]
# ---- the nails must not show through on the palm side: skin over it
col = T.astype(float); skin = np.median(col[(UV[(N[:, 1] < -.6) & (P[:, 2] > .03) & (P[:, 2] < .08)] % 1 * [T.shape[1], T.shape[0]]).astype(int)[:, 1], (UV[(N[:, 1] < -.6) & (P[:, 2] > .03) & (P[:, 2] < .08)] % 1 * [T.shape[1], T.shape[0]]).astype(int)[:, 0]], 0); mask = np.zeros(T.shape[:2])
tip = np.min([np.linalg.norm(P - J[f][3], axis=1) for f in F], 0)
for t in I:
    if tip[t].max() < .024 and (N[t][:, 1].mean() < .12 if not np.linalg.norm(P[t].mean(0) - J['thumb'][3]) < .024 else False):
        u = UV[t] * [T.shape[1], T.shape[0]]; lo, hi = np.floor(u.min(0)).astype(int) - 1, np.ceil(u.max(0)).astype(int) + 2; mask[max(lo[1], 0):hi[1], max(lo[0], 0):hi[0]] = 1
import cv2
soft = cv2.GaussianBlur(mask, (0, 0), 3)[..., None]; low = cv2.GaussianBlur(col, (0, 0), 24); col = col * (1 - soft) + (skin * [1.04, .97, .95] * .75 + low * .25) * soft; T = np.clip(col, 0, 255).astype('u1')
# ---- which bone holds which point
def along(P, L): # nearest place on a chain: how far along (0..3), how far off
    best = np.full(len(P), 1e9); s = np.zeros(len(P))
    for i in range(3): a, e = L[i], L[i + 1] - L[i]; t = ((P - a) @ e) / (e @ e); q = np.clip(t, 0 if i else -9, 1 if i < 2 else 9); r = np.linalg.norm(P - a - np.clip(q, 0, 1)[:, None] * e, axis=1); m = r < best; best[m] = r[m]; s[m] = i + q[m]
    return s, best
ss = lambda a, b, x: (lambda t: t * t * (3 - 2 * t))(np.clip((x - a) / (b - a), 0, 1)); W = np.zeros((len(P), 16)); S = [along(P, J[f]) for f in F]; near = np.argmin([r for _, r in S], 0)
for k, f in enumerate(F):
    s = S[k][0]; m = near == k; w1 = ss(-.42, .22, s) if f != 'thumb' else ss(-.35, .45, s); w2 = ss(.80, 1.20, s); w3 = ss(1.80, 2.20, s); fall = 1 - ss(.012, .024, S[k][1]) * (s < .6)
    a = w1 * fall; B = 1 + 3 * k; W[m, B] = (a * (1 - w2))[m]; W[m, B + 1] = (a * w2 * (1 - w3))[m]; W[m, B + 2] = (a * w3)[m]
W[:, 0] = 1 - W[:, 1:].sum(1); _, g = np.unique(P.round(6), axis=0, return_inverse=True); g = g.ravel(); G_ = g.max() + 1; e = np.vstack([I[:, [0, 1]], I[:, [1, 2]], I[:, [2, 0]]]); L = coo_matrix((np.ones(len(e) * 2), (np.r_[g[e[:, 0]], g[e[:, 1]]], np.r_[g[e[:, 1]], g[e[:, 0]]])), (G_, G_)).tocsr(); L.data[:] = 1; L = diags(1 / np.maximum(np.asarray(L.sum(1)).ravel(), 1)) @ L
w = np.zeros((G_, 16)); w[g] = W
for _ in range(14): w = w * .5 + (L @ w) * .5
W = w[g]; W /= W.sum(1, keepdims=True); o = np.argsort(-W, 1)[:, :4]; WW = np.take_along_axis(W, o, 1); WW /= WW.sum(1, keepdims=True)
# ---- bending: every joint turns about its own hinge
def rot(a, t): a = a / np.linalg.norm(a); c, s = np.cos(t), np.sin(t); X = np.array([[0, -a[2], a[1]], [a[2], 0, -a[0]], [-a[1], a[0], 0]]); return np.eye(3) + s * X + (1 - c) * X @ X
DOWN = np.array([0, -1., 0]); HX = {}
for f in F:
    d0 = J[f][3] - J[f][1]; d0 /= np.linalg.norm(d0)
    if f == 'thumb': q = np.linalg.norm(P - (J[f][3] * .6 + J[f][2] * .4), axis=1) < .011; nail = np.array([.35, .80, -.45]); nail -= d0 * (nail @ d0); HX[f] = np.cross(d0, -nail / np.linalg.norm(nail))
    else: HX[f] = np.cross(d0, DOWN)
    HX[f] /= np.linalg.norm(HX[f])
def chain(f, q): # q: aside, first, second, third bend. gives turns of the three bones (in the frame of the hand) and where the joints come to lie
    a = HX[f]; side = np.array([0, 1., 0]) if f != 'thumb' else np.cross(a, J[f][1] - J[f][0]); R0 = rot(side, q[0]) @ rot(a, q[1]); R1 = R0 @ rot(a, q[2]); R2 = R1 @ rot(a, q[3]); x = [J[f][0]]; x.append(x[0] + R0 @ (J[f][1] - J[f][0])); x.append(x[1] + R1 @ (J[f][2] - J[f][1])); x.append(x[2] + R2 @ (J[f][3] - J[f][2])); return [R0, R1, R2], np.array(x)
def pad(f, q): R, x = chain(f, q); e = (J[f][3] - J[f][2]); u = np.cross(HX[f], e); u /= np.linalg.norm(u); r = .0068 if f != 'thumb' else .0085; return x[2] + R[2] @ (e * .74 + u * r), R[2] @ u, x   # the soft side of the tip, and which way it looks
def eul(e): return rot(np.array([0, 1., 0]), e[1]) @ rot(np.array([1., 0, 0]), e[0]) @ rot(np.array([0, 0, 1.]), e[2])
TOP = .0330; GOAL = dict(index=((-.052, TOP + .004, .001), (0, -1, -.45)), middle=((-.078, TOP + .004, .001), (0, -1, -.45)), ring=((-.1045, .0200, .0010), (0, -1, -.45)), pinky=((-.1300, .0195, -.0100), (0, -1, -.3)), thumb=((-.0270, .0215, -.0330), (.75, -.65, .1)))   # as on a piano: the four crystals stand a little higher, the other fingers lie on the ivory
NAT = dict(index=(0, .40, .62), middle=(0, .45, .66), ring=(0, .50, .70), pinky=(0, .45, .62)); WE = dict(index=3., middle=3., ring=2.2, pinky=1.8, thumb=1.6)
def split(x): return x[:3] * .1, x[3:6], {f: x[6 + 3 * i:9 + 3 * i] for i, f in enumerate(('index', 'middle', 'ring', 'pinky'))}, x[18:22]
full = lambda q: np.array([q[0], q[1], q[2], q[2] * .62])
def cost(x):
    c, e, q, th = split(x); R = eul(e); r = []
    for f in F: t, n_ = pad(f, full(q[f]) if f != 'thumb' else th)[:2]; g_, m = GOAL[f]; m = np.array(m, float); m /= np.linalg.norm(m); r += list((R @ t + c - g_) * 300 * WE[f]); r += list((R @ n_ - m) * (3.2 if f != 'thumb' else 1.2))
    for f in q: r += list((q[f] - NAT[f]) * [2.2, .9, .7])
    r += list((th - [0, .25, .25, .30]) * .45); r += list((e - [-.12, .62, -.05]) * [5., 9., 5.]); return np.array(r)
x0 = np.r_[np.array([-.13, .060, -.10]) / .1, .1, .1, -.1, 0, .4, .62, 0, .45, .66, 0, .5, .7, 0, .45, .62, 0, .25, .25, .3]
lo = np.r_[-1.9, .30, -1.9, -.7, -.6, -.7, np.tile([-.22, -.10, .10], 4), -.9, -.5, -.1, -.1]; hi = np.r_[1, 1.0, -.6, .8, .9, .6, np.tile([.22, 1.3, 1.3], 4), .9, .9, 1.0, 1.1]
s = least_squares(cost, x0, bounds=(lo, hi)); c, e, q, th = split(s.x); R = eul(e); print('wrist', c.round(3), 'turned', np.degrees(e).round(0))
for f in F: z = full(q[f]) if f != 'thumb' else th; t, n_, _ = pad(f, z); print(f'{f:7s} misses its place by {1000 * np.linalg.norm(R @ t + c - GOAL[f][0]):.1f} mm; bends', np.degrees(z).round(0), 'pad looks', (R @ n_).round(2))
def solve(f, g_, z0, m=(0, -1, -.45)): # one finger alone, the hand stays
    m = np.array(m, float) / np.linalg.norm(m)
    def k(z): t, n_, _ = pad(f, full(z)); return np.r_[(R @ t + c - g_) * 500, (R @ n_ - m) * .3, (z - z0) * [.5, .15, .15]]
    return least_squares(k, z0, bounds=([-.4, -.5, .02], [.4, 1.6, 1.8])).x
def quat(M): w_ = np.sqrt(max(0, 1 + M[0, 0] + M[1, 1] + M[2, 2])) / 2; return [float(v) for v in ((M[2, 1] - M[1, 2]) / (4 * w_), (M[0, 2] - M[2, 0]) / (4 * w_), (M[1, 0] - M[0, 1]) / (4 * w_), w_)]
def local(f, z): R_, _ = chain(f, z); return [quat(R_[0]), quat(R_[0].T @ R_[1]), quat(R_[1].T @ R_[2])]   # the bones stand along the axes of the hand when at rest
pose = {}
for f in ('index', 'middle'):
    x = GOAL[f][0][0]; pose[f] = dict(rest=local(f, full(q[f])))
    for nm, dy, dz in (('press', -.0085, 0), ('lift', .0130, .003)): z = solve(f, np.array([x, TOP + .004 + dy, .001 + dz]), q[f]); t = pad(f, full(z))[0]; pose[f][nm] = local(f, full(z)); print(f, nm, 'off', round(1000 * float(np.linalg.norm(R @ t + c - [x, TOP + .004 + dy, .001 + dz])), 1), 'mm', np.degrees(full(z)).round(0))
for f in ('ring', 'pinky'): pose[f] = dict(rest=local(f, full(q[f])), loose=local(f, full(q[f] - [0, .16, .10])), tight=local(f, full(q[f] + [0, .03, .02])))
pose['thumb'] = dict(rest=local('thumb', th), loose=local('thumb', th - [0, .06, .04, .06]), tight=local('thumb', th + [0, .02, .02, .02]))
for f in F: # the hand as it hangs, and as it closes round something
    a = np.array([0, .32, .42, .26]) if f != 'thumb' else np.array([0, .18, .15, .2]); k = dict(index=.8, middle=1, ring=1.15, pinky=1.2, thumb=1)[f]; pose[f]['hang'] = local(f, a * k); pose[f]['grab'] = local(f, np.array([0, .95, 1.15, .7]) * k if f != 'thumb' else np.array([0, .55, .4, .5]))
    pose[f]['open'] = local(f, np.array([0, .08, .16, .1]) if f != 'thumb' else np.array([0, -.1, .05, .1]))
json.dump(dict(wrist=dict(p=[float(v) for v in c], q=quat(R)), pose=pose, top=TOP, keys=[-.078, -.052, .052, .078]), open(OUT + '/hands.json', 'w'))
if len(sys.argv) > 3: np.savez(sys.argv[3], P=P, N=N, I=I, UV=UV, T=T, W=W, R=R, c=c, J=np.array([J[f] for f in F]))
# ---- both hands into one file
G = Glb(); buf = io.BytesIO(); Image.fromarray(T).resize((1024, 1024), Image.LANCZOS).save(buf, 'JPEG', quality=93); tx = G.picture(buf.getvalue(), 'image/jpeg'); G.j.setdefault('skins', [])
for sd in ('R', 'L'):
    fx = np.array([1, 1, 1.]) if sd == 'R' else np.array([-1, 1, 1.]); joints = []; base = len(G.j['nodes']); pos = [np.zeros(3)] + [J[f][i] for f in F for i in range(3)]; par = [-1] + [0 if i == 0 else 1 + 3 * k + i - 1 for k in range(5) for i in range(3)]
    for i, nm in enumerate(BN): t = (pos[i] - (pos[par[i]] if par[i] >= 0 else 0)) * fx; G.j['nodes'].append(dict(name=nm, translation=[float(v) for v in t], children=[base + c_ for c_ in range(16) if par[c_] == i] or None)); joints.append(base + i)
    for q_ in G.j['nodes'][base:]:
        if q_.get('children') is None: q_.pop('children', None)
    ib = np.tile(np.eye(4, dtype='<f4'), (16, 1, 1)); ib[:, 3, :3] = -np.array(pos) * fx; bi = G.view(ib.astype('<f4').tobytes()); G.j['accessors'].append(dict(bufferView=bi, componentType=5126, count=16, type='MAT4')); G.j['skins'].append(dict(name='hand' + sd, joints=joints, inverseBindMatrices=len(G.j['accessors']) - 1, skeleton=base))
    m = G.mesh('hand' + sd, [dict(p=P * fx, n=N * fx, u=UV, i=I if sd == 'R' else I[:, ::-1], jt=o, w=WW, mat='skin' + sd)], node=False); G.j['materials'][-1]['pbrMetallicRoughness']['baseColorTexture'] = dict(index=tx)
    G.j['nodes'].append(dict(name='hand' + sd, mesh=m, skin=len(G.j['skins']) - 1)); r = len(G.j['nodes']) - 1; G.j['nodes'].append(dict(name='rig' + sd, children=[base, r])); G.j['scenes'][0]['nodes'].append(len(G.j['nodes']) - 1)
G.save(OUT + '/hands.glb'); import os; print(os.path.getsize(OUT + '/hands.glb') // 1024, 'KB')

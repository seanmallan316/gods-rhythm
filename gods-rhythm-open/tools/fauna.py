"""The wild animals of the isles: sculpts bound to the four-legged skeleton of beast.gd. fauna.py <folder with the raw glb> <things folder> [names]"""
import sys, os, io, json, struct, numpy as np
from PIL import Image
from scipy import ndimage as nd
from scipy.sparse import coo_matrix
from scipy.sparse.csgraph import dijkstra
from glb import Glb
SRC, OUT = sys.argv[1:3]; S = lambda x, y, z: (x, y, z)
UP = dict(spine='hip', chest='spine', neck='chest', head='neck', jaw='head', FLa='chest', FRa='chest', HLa='hip', HRa='hip', t1='hip', t2='t1', t3='t2', t4='t3', eL='head', eR='head')
for a in 'FL FR HL HR'.split(): UP[a + 'b'] = a + 'a'; UP[a + 'c'] = a + 'b'
BN = 'hip spine chest neck head jaw FLa FLb FLc FRa FRb FRc HLa HLb HLc HRa HRb HRc t1 t2 t3 t4 eL eR'.split()
B = dict(
 cloudwool=dict(hip=S(0, .05, -.12), spine=S(0, .05, .15), chest=S(0, .05, .40), neck=S(0, .10, .56), head=S(0, .16, .69), jaw=S(0, .06, .76), nose=S(0, .08, .94), FL=[S(.14, -.20, .46), S(.14, -.36, .48), S(.14, -.52, .455), S(.14, -.60, .52)], HL=[S(.14, -.20, -.17), S(.145, -.36, -.13), S(.14, -.50, -.20), S(.14, -.60, -.13)], tail=[S(0, -.05, -.40), S(0, -.08, -.55), S(0, -.10, -.68), S(0, -.05, -.80), S(0, .02, -.93)], ear=[S(.24, .30, .66), S(.42, .29, .66)]),
 lanternback=dict(hip=S(0, -.05, -.25), spine=S(0, .0, .0), chest=S(0, .0, .30), neck=S(0, -.07, .53), head=S(0, .03, .70), jaw=S(0, .02, .78), nose=S(0, .08, .94), FL=[S(.29, -.15, .47), S(.32, -.28, .45), S(.33, -.42, .47), S(.33, -.51, .57)], HL=[S(.28, -.18, -.24), S(.30, -.29, -.19), S(.30, -.43, -.27), S(.30, -.51, -.18)], tail=[S(0, -.22, -.42), S(0, -.32, -.55), S(0, -.39, -.68), S(0, -.38, -.80), S(0, -.25, -.94)]),
 rimebear=dict(hip=S(0, .08, -.34), spine=S(0, .10, -.05), chest=S(0, .10, .25), neck=S(0, .14, .48), head=S(0, .17, .66), jaw=S(0, .08, .74), nose=S(0, .12, .94), FL=[S(.21, .02, .30), S(.25, -.20, .31), S(.26, -.42, .42), S(.26, -.50, .56)], HL=[S(.19, -.02, -.38), S(.24, -.22, -.30), S(.25, -.42, -.47), S(.25, -.50, -.33)], tail=[S(0, .06, -.60), S(0, -.10, -.66), S(0, -.22, -.74), S(0, -.24, -.84), S(0, -.16, -.95)], ear=[S(.15, .26, .66), S(.19, .31, .66)]),
 stormhorn=dict(turn=(-15.5, (0, .50), 2, .40, .64), hip=S(0, -.02, -.38), spine=S(0, .02, -.08), chest=S(0, .06, .22), neck=S(0, .12, .46), head=S(0, .12, .66), jaw=S(0, -.02, .72), nose=S(0, .0, .94), FL=[S(.17, -.18, .30), S(.18, -.36, .33), S(.18, -.58, .28), S(.18, -.66, .38)], HL=[S(.17, -.16, -.42), S(.18, -.36, -.38), S(.18, -.56, -.49), S(.18, -.66, -.40)], tail=[S(0, .02, -.60), S(0, -.22, -.66), S(0, -.42, -.72), S(0, -.47, -.82), S(0, -.28, -.95)], ear=[S(.16, .14, .66), S(.30, .11, .62)]),
 thornback=dict(hip=S(0, .0, -.32), spine=S(0, .02, -.05), chest=S(0, .02, .25), neck=S(0, .02, .46), head=S(0, .0, .60), jaw=S(0, -.14, .66), nose=S(0, -.12, .94), FL=[S(.14, -.15, .25), S(.15, -.29, .28), S(.145, -.43, .22), S(.145, -.50, .30)], HL=[S(.14, -.12, -.36), S(.15, -.27, -.32), S(.145, -.42, -.42), S(.145, -.50, -.35)], tail=[S(0, .10, -.53), S(0, .02, -.62), S(0, -.10, -.72), S(0, -.15, -.82), S(0, -.18, -.94)], ear=[S(.17, .18, .54), S(.24, .28, .54)]),
 fernhorn=dict(body=1, hip=S(0, -.12, -.28), spine=S(0, -.12, -.05), chest=S(0, -.12, .22), neck=S(0, -.02, .42), head=S(0, .28, .48), jaw=S(0, .22, .54), nose=S(0, .23, .72), FL=[S(.09, -.25, .32), S(.09, -.56, .34), S(.09, -.87, .30), S(.09, -.95, .37)], HL=[S(.10, -.20, -.30), S(.11, -.40, -.20), S(.10, -.54, -.43), S(.10, -.95, -.40)], tail=[S(0, -.06, -.44), S(0, -.14, -.53), S(0, -.20, -.59), S(0, -.24, -.64), S(0, -.28, -.70)], ear=[S(.09, .38, .45), S(.26, .41, .43)]))
CT = {5126: '<f4', 5123: '<u2', 5125: '<u4', 5121: 'u1'}; NC = dict(SCALAR=1, VEC2=2, VEC3=3, VEC4=4)
def load(f):
    d = open(f, 'rb').read(); n = struct.unpack('<I', d[12:16])[0]; j = json.loads(d[20:20 + n]); b = d[28 + n:]
    def acc(i): a = j['accessors'][i]; v = j['bufferViews'][a['bufferView']]; k = NC[a['type']]; return np.frombuffer(b, CT[a['componentType']], a['count'] * k, v.get('byteOffset', 0) + a.get('byteOffset', 0)).reshape(-1, k)
    p = j['meshes'][0]['primitives'][0]; A = p['attributes']; im = j['images'][j['textures'][j['materials'][0]['pbrMetallicRoughness']['baseColorTexture']['index']]['source']]; v = j['bufferViews'][im['bufferView']]; return acc(A['POSITION']).astype(float), acc(A['NORMAL']).astype(float), acc(A['TEXCOORD_0']).astype(float), acc(p['indices']).reshape(-1, 3).astype(int), Image.open(io.BytesIO(b[v.get('byteOffset', 0):v.get('byteOffset', 0) + v['byteLength']])).convert('RGB')
def spin(P, N, a, c, w): # turns about the upright line through c by a (degrees) times w
    a = np.radians(a) * w; co, s = np.cos(a), np.sin(a); x, z = P[:, 0] - c[0], P[:, 2] - c[1]; P[:, 0] = c[0] + x * co + z * s; P[:, 2] = c[1] - x * s + z * co; x, z = N[:, 0].copy(), N[:, 2].copy(); N[:, 0] = x * co + z * s; N[:, 2] = -x * s + z * co
ss = lambda a, b, x: (lambda t: t * t * (3 - 2 * t))(np.clip((x - a) / (b - a), 0, 1))
def feet(P):
    lo = P[P[:, 1] < P[:, 1].min() + .05]; q = lo[:, [0, 2]]; c = q[np.argsort(q @ [.3, 1])[[0, len(q) // 3, 2 * len(q) // 3, -1]]].copy()
    for _ in range(40): k = np.argmin(((q[:, None] - c[None]) ** 2).sum(2), 1); c = np.array([q[k == i].mean(0) if (k == i).any() else c[i] for i in range(4)])
    return c
def bones(j):
    o = dict(hip=(j['hip'], j['spine']), spine=(j['spine'], j['chest']), chest=(j['chest'], j['neck']), neck=(j['neck'], j['head']), head=(j['head'], j['nose']))
    for l in ('FL', 'FR', 'HL', 'HR'):
        for i, s in enumerate('abc'): o[l + s] = (j[l][i], j[l][i + 1])
    for i in range(4): o[f't{i + 1}'] = (j['tail'][i], j['tail'][i + 1])
    if 'ear' in j: m = lambda p: (-p[0], p[1], p[2]); o['eL'] = tuple(j['ear']); o['eR'] = (m(j['ear'][0]), m(j['ear'][1]))
    return {k: (np.array(a, 'f8'), np.array(b, 'f8')) for k, (a, b) in o.items()}
def bind(p, tri, j): # by distance through the inside of the body, so a tail beside a leg does not stick to it
    h = .020; lo = p.min(0) - .06; dim = np.ceil((p.max(0) + .06 - lo) / h).astype(int); V = np.zeros(dim, bool); a, b, c = p[tri[:, 0]], p[tri[:, 1]], p[tri[:, 2]]
    for u in np.linspace(0, 1, 9):
        for w in np.linspace(0, 1 - u, 9): q = ((a + (b - a) * u + (c - a) * w - lo) / h).astype(int); V[q[:, 0], q[:, 1], q[:, 2]] = 1
    F = np.zeros(dim, int)
    for ax in range(3): F += np.logical_and(np.maximum.accumulate(V, ax), np.flip(np.maximum.accumulate(np.flip(V, ax), ax), ax))
    F = (F >= 3) | V; id = -np.ones(dim, int); C = np.argwhere(F); id[F] = np.arange(len(C)); R, K, D = [], [], []
    for d in [(1, 0, 0), (0, 1, 0), (0, 0, 1), (1, 1, 0), (1, -1, 0), (1, 0, 1), (1, 0, -1), (0, 1, 1), (0, 1, -1)]: q = C + d; ok = ((q >= 0) & (q < dim)).all(1); i = np.arange(len(C))[ok]; k = id[tuple(q[ok].T)]; g = k >= 0; R.append(i[g]); K.append(k[g]); D.append(np.full(g.sum(), np.linalg.norm(d) * h))
    n = len(C); A = coo_matrix((np.concatenate(D), (np.concatenate(R), np.concatenate(K))), (n, n)).tocsr(); ctr = lo + (C + .5) * h; vi = id[tuple(((p - lo) / h).astype(int).T)]; W = np.zeros((len(p), len(BN)))
    for name, (s, e) in bones(j).items():
        L = np.linalg.norm(e - s); m = max(2, int(L / h * 1.5)); pts = s + (e - s) * np.linspace(.04, .96, m)[:, None]; seeds = np.unique([np.argmin(((ctr - q) ** 2).sum(1)) for q in pts]); g = dijkstra(A, directed=False, indices=seeds, min_only=True); g = np.where(np.isfinite(g), g, 9); eu = p - s; t = np.clip(eu @ (e - s) / (L * L), 0, 1); eu = np.linalg.norm(eu - t[:, None] * (e - s), axis=1); d = .55 * g[vi] + .45 * np.maximum(eu, g[vi] * .6); W[:, BN.index(name)] = 1 / (d + .012) ** 4.2
    W /= W.sum(1, keepdims=True); J, N = np.array(j['jaw']), np.array(j['nose']); d = N - J; d /= np.linalg.norm(d); f = (p - J) @ d; up = np.array([0, d[2], -d[1]]); below = -((p - J) @ up); k = np.clip(f / .05, 0, 1) * np.clip((below - .004) / .014, 0, 1) * W[:, 4]; W[:, 5] += k; W[:, 4] -= k; return W
def firm(W, w, to): # what is hard goes with one bone
    k = np.zeros(len(BN)); 
    for n, v in to.items(): k[BN.index(n)] = v
    return W * (1 - w[:, None]) + k * w[:, None]
for name in sys.argv[3:] or B:
    j = B[name]; P, N, U, I, im = load(f'{SRC}/{name}.glb'); P = P.copy(); N = N.copy()
    if 'body' in j: # sculpted with its body aslant: the feet tell which way it stands, the neck is turned back
        f = feet(P); f = f[np.argsort(f[:, 1])]; h, v = f[:2].mean(0), f[2:].mean(0); a = np.degrees(np.arctan2(*(v - h))); m = (h + v) / 2; print(name, 'stood', round(a), 'degrees aside'); spin(P, N, -a, m, np.ones(len(P))); P[:, 0] -= m[0]; P[:, 2] -= m[1]; nk = (P[:, 1] > .06) & (P[:, 1] < .14); c = P[nk][:, [0, 2]].mean(0); spin(P, N, a, c, ss(-.02, .24, P[:, 1])); hd = P[(P[:, 1] > .2) & (P[:, 1] < .5)]; print('neck stands at', c.round(3))
    if 'turn' in j: a, c, ax, lo, hi = j['turn']; spin(P, N, a, c, ss(lo, hi, P[:, ax]))
    fl = P[:, 1].min(); f = feet(P); f = f[np.argsort(f[:, 1])]; H, V = f[:2], f[2:]; print(name, 'feet: behind', H.round(2).tolist(), 'before', V.round(2).tolist())
    for l, q in (('HL', H[H[:, 0].argmax()]), ('HR', H[H[:, 0].argmin()]), ('FL', V[V[:, 0].argmax()]), ('FR', V[V[:, 0].argmin()])): # the table gives the shape of a leg, the sculpt where it stands
        t = np.array(j[l[0] + 'L'], float); s = 1 if l[1] == 'L' else -1; t[:, 0] *= s; o = np.array([q[0] - t[3, 0], 0, q[1] - t[2:4, 2].mean()]); k = np.array([.55, .8, 1, 1])[:, None]; j[l + '_'] = [tuple(x) for x in t + o * k]
    for l in ('FL', 'FR', 'HL', 'HR'): j[l] = j[l + '_']
    _, ix, g = np.unique(P.round(5), axis=0, return_index=True, return_inverse=True); g = g.ravel(); W = bind(P[ix], g[I], j)[g]
    if name == 'lanternback': neck = (np.abs(P[:, 0]) < .15) & (P[:, 2] > .46) & (P[:, 1] < .16 - .2 * (P[:, 2] < .52)); W = firm(W, ((P[:, 1] > -.19 + .06 * (np.abs(P[:, 2] - .4) < .14)) & (P[:, 2] < .60) & (P[:, 2] > -.55) & ~neck & (np.abs(P[:, 0]) + (P[:, 1] + .2) * .4 > .10)).astype(float) * (W[:, [BN.index(k) for k in ('FLa', 'FRa', 'HLa', 'HRa', 'FLb', 'FRb', 'HLb', 'HRb')]].sum(1) < .75), dict(spine=1.))
    if name == 'fernhorn': W = firm(W, ss(.40, .46, P[:, 1]), dict(head=1.))
    if name == 'stormhorn': W = firm(W, ((np.abs(P[:, 0]) > .13) & (P[:, 1] > .16) & (P[:, 2] > .50) | (P[:, 1] > .43) & (P[:, 2] > .5)).astype(float), dict(head=1.))
    if name == 'cloudwool': W = firm(W, ss(.20, .24, np.abs(P[:, 0])) * ss(.50, .54, P[:, 2]) * ss(.12, .17, P[:, 1]) * .85, dict(head=1.))
    if name == 'thornback': W = firm(W, ((np.abs(P[:, 0]) > .07) & (P[:, 2] > .66) & (P[:, 1] < .03)).astype(float), dict(head=1.))
    P[:, 1] -= fl; nb = [b for b in BN if b in bones(j)] if 'ear' in j else [b for b in BN if b[0] != 'e']; nb = [b for b in BN if b in nb or b == 'jaw']; ids = {x: i for i, x in enumerate(nb)}; off = lambda v: [round(float(v[0]), 4), round(float(v[1] - fl), 4), round(float(v[2]), 4)]; J = {k: off(v[0]) for k, v in bones(j).items()}; J['jaw'] = off(j['jaw']); J['nose'] = off(j['nose']); J['tEnd'] = off(j['tail'][4])
    for l in ('FL', 'FR', 'HL', 'HR'): J[l + 'd'] = off(j[l][3])
    W = W[:, [BN.index(b) for b in nb]]; o = np.argsort(-W, 1)[:, :4]; w = np.take_along_axis(W, o, 1); w /= w.sum(1, keepdims=True); b = io.BytesIO(); im.resize((1024, 1024), Image.LANCZOS).save(b, 'JPEG', quality=91)
    G = Glb(); G.mat('beast', baseColorTexture=dict(index=G.picture(b.getvalue(), 'image/jpeg')))
    for x in nb: r = J[UP[x]] if x in UP else [0, 0, 0]; G.j['nodes'].append(dict(name=x, translation=[round(J[x][k] - r[k], 5) for k in range(3)], children=[ids[y] for y in nb if UP.get(y) == x]))
    for x in G.j['nodes']:
        if not x['children']: del x['children']
    ib = np.tile(np.eye(4), (len(nb), 1, 1))
    for x in nb: ib[ids[x], 3, :3] = -np.array(J[x])
    m = G.mesh(name, [dict(p=P, n=N, i=I.ravel(), u=U, jt=o, w=w, mat='beast')], node=False); G.j['skins'] = [dict(joints=list(range(len(nb))), inverseBindMatrices=G.acc(ib.reshape(-1, 16), 'MAT4'))]; G.j['nodes'].append(dict(name='body', mesh=m, skin=0)); G.j['scenes'][0]['nodes'] = [ids['hip'], len(nb)]; G.save(f'{OUT}/{name}.glb'); json.dump(J, open(f'{OUT}/{name}.json', 'w')); print(name, len(I), 'triangles', os.path.getsize(f'{OUT}/{name}.glb') // 1024, 'KB')

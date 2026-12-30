"""The four animals: sculpts from Meshy (made from the concept art) bound to a four-legged skeleton.
usage: python bake_beasts.py <folder with darach/neve/rimewing/purr .glb> <game/assets>
Binding is by distance through the inside of the body, so a tail beside a leg does not stick to it."""
import bpy, sys, os, json, struct, numpy as np, cv2
from scipy import ndimage as nd
from scipy.sparse import coo_matrix
from scipy.sparse.csgraph import dijkstra
SRC, OUT = sys.argv[1:3]; HERE = os.path.dirname(os.path.abspath(__file__))
src = open(HERE + '/bake_cast.py').read(); exec(src[src.index('def tex(im'):src.index('def pack(')])
DT = np.dtype([('p', '<i2', 3), ('k', 'u1'), ('z', 'u1'), ('n', 'i1', 3), ('y', 'i1'), ('b', 'u1', 4), ('w', 'u1', 4), ('u', '<u2', 2), ('c', 'u1', 4), ('d', 'u1', 4)])
BN = 'hip spine chest neck head jaw FLa FLb FLc FRa FRb FRc HLa HLb HLc HRa HRb HRc t1 t2 t3 t4 eL eR wLa wLb wLc wRa wRb wRc'.split()
S = lambda x, y, z: (x, y, z)
# joints in the sculpt's own units (x to its left, y up, z forward): where each bone begins, and the ends of the last ones
B = dict(
 darach=dict(size=58, hip=S(0, .10, -.12), spine=S(0, .08, .13), chest=S(0, .08, .40), neck=S(0, .20, .54), head=S(0, .40, .74), jaw=S(0, .27, .80), nose=S(0, .20, .93), FL=[S(.12, .0, .48), S(.13, -.20, .46), S(.13, -.43, .45), S(.14, -.57, .55)], FR=[S(-.12, .0, .48), S(-.13, -.20, .46), S(-.13, -.43, .45), S(-.14, -.57, .55)], HL=[S(.11, .0, -.17), S(.12, -.18, -.13), S(.12, -.35, -.27), S(.13, -.57, -.26)], HR=[S(-.11, .0, -.12), S(-.12, -.19, -.03), S(-.12, -.36, -.16), S(-.13, -.57, -.05)], tail=[S(0, .18, -.33), S(0, .0, -.47), S(0, -.20, -.57), S(0, -.37, -.73), S(0, -.42, -.92)], ear=[S(.07, .46, .79), S(.09, .55, .81)], eye=dict(y=.347, z=.832, r=.024, side=1), iris=(.42, 2, .30, 1.0, .42), lid=(.25, .20, .14)),
 neve=dict(size=60, hip=S(0, .0, -.05), spine=S(0, -.02, .16), chest=S(0, -.03, .40), neck=S(0, .03, .56), head=S(0, .11, .68), jaw=S(0, .08, .72), nose=S(0, .12, .93), FL=[S(.15, -.08, .46), S(.17, -.22, .42), S(.18, -.36, .47), S(.20, -.44, .56)], FR=[S(-.15, -.08, .46), S(-.17, -.22, .42), S(-.18, -.36, .47), S(-.20, -.44, .56)], HL=[S(.12, -.08, -.03), S(.16, -.24, -.04), S(.17, -.33, -.22), S(.19, -.44, -.06)], HR=[S(-.12, -.08, -.03), S(-.16, -.24, -.04), S(-.17, -.33, -.22), S(-.19, -.44, -.06)], tail=[S(0, .02, -.24), S(0, -.10, -.42), S(0, -.20, -.60), S(0, -.25, -.78), S(0, -.18, -.95)], ear=[S(.09, .16, .60), S(.16, .40, .47)], eye=dict(y=.170, z=.845, r=.030, side=1), iris=(.50, 1, .25, .95, 1.0), lid=(.45, .66, .78)),
 rimewing=dict(size=104, hip=S(0, .0, -.17), spine=S(0, .0, .04), chest=S(0, .0, .26), neck=S(0, .10, .40), head=S(0, .20, .49), jaw=S(0, .14, .54), nose=S(0, .15, .66), FL=[S(.11, -.05, .30), S(.12, -.19, .27), S(.12, -.34, .28), S(.13, -.44, .38)], FR=[S(-.11, -.05, .30), S(-.12, -.19, .27), S(-.12, -.34, .28), S(-.13, -.44, .38)], HL=[S(.10, -.06, -.19), S(.12, -.20, -.15), S(.12, -.31, -.29), S(.13, -.44, -.18)], HR=[S(-.10, -.06, -.19), S(-.12, -.20, -.15), S(-.12, -.31, -.29), S(-.13, -.44, -.18)], tail=[S(0, .02, -.33), S(.02, -.14, -.42), S(.12, -.32, -.50), S(.30, -.33, -.57), S(.46, -.22, -.60)], ear=[S(.07, .27, .50), S(.09, .31, .49)], wing=[S(.09, .15, .20), S(.30, .35, .20), S(.55, .42, .08), S(.93, .26, -.26)], eye=dict(y=.215, x=.047, r=.017, side=.5), iris=(.52, 0, .30, .68, .95), lid=(.42, .42, .44)),
 purr=dict(size=19, hip=S(0, .02, -.07), spine=S(0, .0, .14), chest=S(0, .0, .40), neck=S(0, .12, .54), head=S(0, .25, .64), jaw=S(0, .17, .74), nose=S(0, .20, .93), FL=[S(.11, -.12, .50), S(.12, -.27, .47), S(.12, -.46, .49), S(.13, -.57, .58)], FR=[S(-.11, -.12, .50), S(-.12, -.27, .47), S(-.12, -.46, .49), S(-.13, -.57, .58)], HL=[S(.10, -.10, -.06), S(.12, -.28, .02), S(.12, -.40, -.13), S(.13, -.57, -.04)], HR=[S(-.10, -.10, -.06), S(-.12, -.28, .02), S(-.12, -.40, -.13), S(-.13, -.57, -.04)], tail=[S(0, .05, -.19), S(0, .04, -.37), S(0, .04, -.55), S(0, .04, -.73), S(0, .04, -.94)], ear=[S(.17, .44, .70), S(.22, .58, .74)], eye=dict(y=.285, x=.103, r=.060, side=.16), iris=(.66, 0, .16, .50, .95), lid=(.24, .25, .44)))
def bones(j):
    """name -> (start, end, thickness): thick ones win over thin ones near the trunk"""
    o = dict(hip=(j['hip'], j['spine'], 1.), spine=(j['spine'], j['chest'], 1.), chest=(j['chest'], j['neck'], 1.), neck=(j['neck'], j['head'], 1.), head=(j['head'], j['nose'], 1.))
    for l in ('FL', 'FR', 'HL', 'HR'):
        for i, s in enumerate('abc'): o[l + s] = (j[l][i], j[l][i + 1], 1.)
    for i in range(4): o[f't{i + 1}'] = (j['tail'][i], j['tail'][i + 1], 1.)
    m = lambda p: (-p[0], p[1], p[2]); o['eL'] = (*j['ear'], 1.); o['eR'] = (m(j['ear'][0]), m(j['ear'][1]), 1.)
    if 'wing' in j:
        for i, s in enumerate('abc'): o['wL' + s] = (j['wing'][i], j['wing'][i + 1], 1.); o['wR' + s] = (m(j['wing'][i]), m(j['wing'][i + 1]), 1.)
    return {k: (np.array(a, 'f8'), np.array(b, 'f8'), c) for k, (a, b, c) in o.items()}
def bind(p, tri, j):
    h = .020; lo = p.min(0) - .06; dim = np.ceil((p.max(0) + .06 - lo) / h).astype(int); V = np.zeros(dim, bool); a, b, c = p[tri[:, 0]], p[tri[:, 1]], p[tri[:, 2]]
    for u in np.linspace(0, 1, 7):
        for w in np.linspace(0, 1 - u, 7): q = ((a + (b - a) * u + (c - a) * w - lo) / h).astype(int); V[q[:, 0], q[:, 1], q[:, 2]] = 1
    F = np.zeros(dim, bool)
    for ax in range(3): # inside if walls lie on both sides, seen along two of three axes
        G = np.logical_and(np.maximum.accumulate(V, ax), np.flip(np.maximum.accumulate(np.flip(V, ax), ax), ax)); F = G if ax == 0 else F.astype(int) + G
    F = (F.astype(int) >= 3) | V; id = -np.ones(dim, int); C = np.argwhere(F); id[F] = np.arange(len(C)); R, K, D = [], [], []
    for d in [(1, 0, 0), (0, 1, 0), (0, 0, 1), (1, 1, 0), (1, -1, 0), (1, 0, 1), (1, 0, -1), (0, 1, 1), (0, 1, -1)]:
        q = C + d; ok = ((q >= 0) & (q < dim)).all(1); i = np.arange(len(C))[ok]; k = id[tuple(q[ok].T)]; g = k >= 0; R.append(i[g]); K.append(k[g]); D.append(np.full(g.sum(), np.linalg.norm(d) * h))
    n = len(C); A = coo_matrix((np.concatenate(D), (np.concatenate(R), np.concatenate(K))), (n, n)).tocsr(); bs = bones(j); ctr = lo + (C + .5) * h; vi = id[tuple(((p - lo) / h).astype(int).T)]; W = np.zeros((len(p), len(BN)))
    for name, (s, e, th) in bs.items():
        L = np.linalg.norm(e - s); m = max(2, int(L / h * 1.5)); pts = s + (e - s) * np.linspace(.04, .96, m)[:, None]; seeds = np.unique([np.argmin(((ctr - q) ** 2).sum(1)) for q in pts]); g = dijkstra(A, directed=False, indices=seeds, min_only=True); g = np.where(np.isfinite(g), g, 9); eu = p - s; t = np.clip(eu @ (e - s) / (L * L), 0, 1); eu = np.linalg.norm(eu - t[:, None] * (e - s), axis=1); d = .55 * g[vi] + .45 * np.maximum(eu, g[vi] * .6); W[:, BN.index(name)] = 1 / (d + .012) ** 4.2
    W /= W.sum(1, keepdims=True)
    # the lower jaw: what lies under the line of the mouth
    J, N = np.array(j['jaw']), np.array(j['nose']); d = N - J; d /= np.linalg.norm(d); f = (p - J) @ d; up = np.array([0, d[2], -d[1]]); below = -((p - J) @ up); k = np.clip(f / .05, 0, 1) * np.clip((below - .004) / .014, 0, 1) * W[:, 4]; W[:, 5] += k; W[:, 4] -= k; return W
def eyeball(p, n, j, s):
    e = j['eye']; r = e['r']
    if 'z' in e: near = np.hypot(p[:, 1] - e['y'], p[:, 2] - e['z']) < r * .8; q = p[near & (p[:, 0] * s > 0)]; q = q[np.argsort(-q[:, 0] * s)[:12]].mean(0)
    else: near = np.hypot(p[:, 1] - e['y'], p[:, 0] - s * e['x']) < r * .8; q = p[near]; q = q[np.argsort(-q[:, 2])[:12]].mean(0)
    f = np.array([s * e['side'], .06, 1 - e['side'] * .72]); f /= np.linalg.norm(f); u = np.array([0, 1., 0]); u -= f * (u @ f); u /= np.linalg.norm(u); x = np.cross(u, f); c = q - f * r * .70; P, N, U, T = [], [], [], []; m = 16
    for a in range(7):
        for b in range(m):
            t = a / 6 * 1.35; w = b / m * 2 * np.pi; v = np.array([np.sin(t) * np.cos(w), np.sin(t) * np.sin(w), np.cos(t)]); P.append(c + (x * v[0] + u * v[1] + f * v[2]) * r); N.append(x * v[0] + u * v[1] + f * v[2]); U.append([.5 + v[0] * .5, .5 + v[1] * .5])
    for a in range(6):
        for b in range(m): i, k = a * m + b, a * m + (b + 1) % m; T += [(i, k, i + m), (k, k + m, i + m)]
    return np.array(P), np.array(N), np.array(U), np.array(T)
Z = 1024; ART = np.zeros((Z * 2, Z * 2, 3), 'u1'); HD, VB, IB = {}, b'', b''
for slot, (name, j) in enumerate(B.items()):
    bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.gltf(filepath=f'{SRC}/{name}.glb'); o = [o for o in bpy.data.objects if o.type == 'MESH'][0]; im = [i for i in bpy.data.images if i.size[0] > 0][0]; me = o.data; me.calc_loop_triangles(); M = np.array(o.matrix_world); L = len(me.loops); vi = np.zeros(L, 'i4'); me.loops.foreach_get('vertex_index', vi); co = np.zeros(len(me.vertices) * 3, 'f4'); me.vertices.foreach_get('co', co); no = np.zeros(len(me.vertices) * 3, 'f4'); me.vertices.foreach_get('normal', no); uv = np.zeros(L * 2, 'f4'); me.uv_layers[0].data.foreach_get('uv', uv); uv = uv.reshape(-1, 2); t = np.zeros(len(me.loop_triangles) * 3, 'i4'); me.loop_triangles.foreach_get('loops', t); t = t.reshape(-1, 3); ax = lambda q: np.stack([q[:, 0], q[:, 2], -q[:, 1]], 1)
    P0 = ax(co.reshape(-1, 3) @ M[:3, :3].T + M[:3, 3]).astype('f8'); N0 = ax(no.reshape(-1, 3) @ np.linalg.inv(M[:3, :3])); W0 = bind(P0, vi[t], j); fl = P0[:, 1].min(); cx, cy = slot % 2, slot // 2; ART[cy * Z:cy * Z + Z, cx * Z:cx * Z + Z] = tex(im, Z, uv[t])
    key = np.concatenate([vi[:, None], np.round(uv * 4096).astype('i4')], 1); _, ix, inv = np.unique(key, axis=0, return_index=True, return_inverse=True); p, n, W = P0[vi[ix]], N0[vi[ix]], W0[vi[ix]]; U = (np.stack([uv[ix][:, 0] % 1, 1 - uv[ix][:, 1] % 1], 1) + [cx, cy]) / 2; T = inv.ravel()[t].reshape(-1, 3); part = np.full(len(p), 20)
    for s in (1, -1): q, m, u, tt = eyeball(P0, N0, j, s); T = np.concatenate([T, tt + len(p)]); p = np.concatenate([p, q]); n = np.concatenate([n, m]); w = np.zeros((len(q), len(BN))); w[:, 4] = 1; W = np.concatenate([W, w]); U = np.concatenate([U, u]); part = np.concatenate([part, np.full(len(q), 26)])
    p = p - [0, fl, 0]; od = np.argsort(-W, 1)[:, :4]; ww = np.take_along_axis(W, od, 1); ww /= ww.sum(1, keepdims=True); q = np.round(ww * 255).astype(int); q[:, 0] += 255 - q.sum(1); a = np.zeros(len(p), DT); a['p'] = np.round(np.clip(p, -1.99, 1.99) * 16384); a['k'] = part; a['n'] = np.round(n / np.maximum(1e-6, np.linalg.norm(n, axis=1, keepdims=True)) * 127); a['b'] = od; a['w'] = q; a['u'] = np.round(np.clip(U, 0, 1) * 65535)
    off = lambda v: [round(float(v[0]), 4), round(float(v[1] - fl), 4), round(float(v[2]), 4)]; J = {k: off(v[0]) for k, v in bones(j).items()}; J['jaw'] = off(j['jaw']); J['nose'] = off(j['nose']); J['tEnd'] = off(j['tail'][4])
    for l in ('FL', 'FR', 'HL', 'HR'): J[l + 'd'] = off(j[l][3])
    i = T.ravel().astype('u4'); HD[name] = dict(v=len(a), i=len(i), vo=len(VB), io=len(IB), h=j['size'], rig=2, J=J, iris=j['iris'], lid=j['lid'], w=int('wing' in j)); VB += a.tobytes(); IB += i.astype('<u2').tobytes() + b'\0' * (2 * (len(i) % 2)); print(name, len(a), len(i) // 3, 'top', round(float(p[:, 1].max()), 3))
cv2.imwrite(f'{OUT}/beasts.webp', ART, [cv2.IMWRITE_WEBP_QUALITY, 88]); h = json.dumps(dict(m=HD, vb=len(VB))).encode(); h += b' ' * (-(len(h)) % 4); open(f'{OUT}/beasts.bin', 'wb').write(struct.pack('<I', len(h)) + h + VB + IB); print('bytes', 4 + len(h) + len(VB) + len(IB))

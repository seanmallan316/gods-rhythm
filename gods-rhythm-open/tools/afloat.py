"""Finds things that hang in the air: afloat.py <placed.json from the bot> <world folder>. A thing's parts that touch each other hold together; each such cluster must reach the ground"""
import json, sys, base64, numpy as np
from collections import defaultdict
from scipy.spatial import cKDTree
from scipy.sparse import coo_matrix; from scipy.sparse.csgraph import connected_components
D = json.load(open(sys.argv[1])); H = np.fromfile(sys.argv[2] + '/height.bin', '<u2').reshape(3072, 3072) * 0.009765774013885 - 120
def ground(x, z):
    u, v = (x + 3072) / 2, (z + 3072) / 2; i = np.clip(u.astype(int), 0, 3070); j = np.clip(v.astype(int), 0, 3070); u = u - i; v = v - j; return (H[j, i] * (1 - u) + H[j, i + 1] * u) * (1 - v) + (H[j + 1, i] * (1 - u) + H[j + 1, i + 1] * u) * v
def clusters(n):
    P = np.frombuffer(base64.b64decode(D['m'][n]), '<f4').reshape(-1, 3); U, w = np.unique(P.round(3), axis=0, return_inverse=True); w = w.ravel(); T = w.reshape(-1, 3); a, b = [T[:, 0], T[:, 1]], [T[:, 1], T[:, 2]]
    # points along the edges, so that long planks touch what they lean on
    e = np.vstack([T[:, [0, 1]], T[:, [1, 2]], T[:, [2, 0]]]); L = np.linalg.norm(U[e[:, 0]] - U[e[:, 1]], axis=1); X = [U]; O = [np.arange(len(U))]
    for f in np.arange(1, 8) / 8: k = L > .25; X.append(U[e[k, 0]] * (1 - f) + U[e[k, 1]] * f); O.append(e[k, 0])
    k = L[:len(T)] > .25; X.append(U[T].mean(1)); O.append(T[:, 0]); X = np.vstack(X); O = np.concatenate(O); pr = cKDTree(X).query_pairs(.16, output_type='ndarray') if len(X) < 60000 else np.zeros((0, 2), int)
    a.append(O[pr[:, 0]]); b.append(O[pr[:, 1]]); a = np.concatenate(a); b = np.concatenate(b); _, l = connected_components(coo_matrix((np.ones(len(a)), (a, b)), (len(U),) * 2), False); return [U[l == c] for c in np.unique(l)]
def groups(n): # parts whose boxes meet hold together
    q = clusters(n); lo = np.array([a.min(0) for a in q]) - .06; hi = np.array([a.max(0) for a in q]) + .06; k = len(q); m = np.ones((k, k), bool)
    for d in range(3): m &= (lo[:, None, d] <= hi[None, :, d]) & (hi[:, None, d] >= lo[None, :, d])
    _, l = connected_components(coo_matrix(m), False); return [np.vstack([q[i] for i in np.where(l == c)[0]]) for c in np.unique(l)]
C = {n: groups(n) for n in D['m']}; hang = defaultdict(list); edge = defaultdict(list)
for n, t in D['p']:
    B = np.array(t[:9]).reshape(3, 3); o = np.array(t[9:]); every = np.vstack(C[n]); w = every @ B + o; g = w[:, 1] - ground(w[:, 0], w[:, 2]); b = every[:, 1] < every[:, 1].min() + .25; e = float(np.percentile(g[b], 97))
    if e > .22: edge[n].append((round(e, 2), round(o[0]), round(o[2])))
    for i, q in enumerate(C[n]):
        w = q @ B + o; low = float((w[:, 1] - ground(w[:, 0], w[:, 2])).min())
        if low > .15 and np.ptp(q, 0).max() > .15: hang[n].append((round(low, 2), round(o[0]), round(o[2]), i, np.ptp(q, 0).round(1).tolist()))
print(len(D['p']), 'things,', len(C), 'kinds')
for name, bad in (('PARTS IN THE AIR', hang), ('BASE OVER THE GROUND', edge)):
    print(name)
    for n, L in sorted(bad.items(), key=lambda k: -max(x[0] for x in k[1])): L.sort(key=lambda x: -x[0]); print(f'  {n:13s} {len(L):4d} of {sum(p[0] == n for p in D["p"]):3d}  ', *L[:4])

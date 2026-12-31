"""Where the ground may open: rifts.py <world folder> <placed.json from the bot>. Ten places, far from everything built, on land one can walk"""
import sys, json, struct, numpy as np
O = sys.argv[1]; H = np.fromfile(O + '/height.bin', '<u2').reshape(3072, 3072) * 0.009765774013885 - 120; W = np.fromfile(O + '/way.bin', 'u1').reshape(384, 384); Q = json.load(open(O + '/wilds.json')); J = json.load(open(O + '/world.json')); P = json.load(open(sys.argv[2]))['p']
def h(x, z): u, v = (np.asarray(x) + 3072) / 2, (np.asarray(z) + 3072) / 2; i, j = u.astype(int), v.astype(int); u = u - i; v = v - j; return (H[j, i] * (1 - u) + H[j, i + 1] * u) * (1 - v) + (H[j + 1, i] * (1 - u) + H[j + 1, i + 1] * u) * v
near = np.array([[p[1][9], p[1][11]] for p in P] + [[q['x'], q['z']] for q in Q] + [r for q in Q for r in q.get('rings', []) + q.get('path', []) + q.get('items', [])]); wat = np.fromfile(O + '/water.bin', '<u2').reshape(1536, 1536)
rng = np.random.default_rng(4); C = []; g = np.linspace(-40, 40, 21); gx, gz = np.meshgrid(g, g); disc = np.hypot(gx, gz) < 42
for _ in range(60000):
    x, z = rng.uniform(-2700, 2700, 2)
    if W[int((z + 3072) / 16), int((x + 3072) / 16)] in (0, 1) or np.min(np.hypot(near[:, 0] - x, near[:, 1] - z)) < 58: continue
    k = h(x + gx, z + gz)[disc]
    if k.min() < 9 or np.ptp(k) > 11: continue
    wj, wi = ((z + gz + 3072) / 4).astype(int), ((x + gx + 3072) / 4).astype(int)
    if (wat[wj, wi] > 0).any() or (W[((z + gz + 3072) / 16).astype(int), ((x + gx + 3072) / 16).astype(int)] == 1).any(): continue
    e = 14.; d = np.array([h(x + e, z) - h(x - e, z), h(x, z + e) - h(x, z - e)]); C.append((float(np.ptp(k)), x, z, float(np.arctan2(d[0], d[1]))))
C.sort(); print(len(C), 'possible'); D = []; pts = np.array([[c[1], c[2]] for c in C])
start = np.argmin(np.hypot(pts[:, 0] + 190, pts[:, 1] - 900)); D.append(start)   # the first lies near the meadow
while len(D) < 10: d = np.min([np.hypot(pts[:, 0] - pts[k, 0], pts[:, 1] - pts[k, 1]) for k in D], axis=0); D.append(int(np.argmax(d - np.array([c[0] for c in C]) * 25)))
R = [dict(x=round(float(C[k][1]) / 2) * 2, z=round(float(C[k][2]) / 2) * 2, a=round(C[k][3], 3)) for k in D]; json.dump(R, open(O + '/rifts.json', 'w')); [print(r, round(C[k][0], 1)) for r, k in zip(R, D)]

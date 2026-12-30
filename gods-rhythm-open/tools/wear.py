"""python wear.py <game/people> : what Asa wears over his tunic. A wound scarf with a brooch, pouches and strap (fixed to his bones, people/asa_wear.json),
and the places where the plaid cape and the kilt are sewn to him (points in the pose he was modelled in, each with the bones that carry it)."""
import sys, json, struct, numpy as np
D = sys.argv[1]; b = open(D + '/asa.glb', 'rb').read(); n = struct.unpack('<I', b[12:16])[0]; J = json.loads(b[20:20 + n]); B = b[28 + n:]; sin, cos, pi = np.sin, np.cos, np.pi
def acc(i): a = J['accessors'][i]; v = J['bufferViews'][a['bufferView']]; t = {5126: '<f4', 5125: '<u4', 5123: '<u2', 5121: 'u1'}[a['componentType']]; k = {'SCALAR': 1, 'VEC3': 3, 'VEC4': 4, 'MAT4': 16}[a['type']]; o = np.frombuffer(B, t, a['count'] * k, v.get('byteOffset', 0) + a.get('byteOffset', 0)).reshape(-1, k); return o / ({'<u2': 65535., 'u1': 255.}[t] if a.get('normalized') else 1)
A = J['meshes'][0]['primitives'][0]['attributes']; P, JT, W = acc(A['POSITION']), acc(A['JOINTS_0']).astype(int), acc(A['WEIGHTS_0']); sk = J['skins'][0]; names = [J['nodes'][j]['name'] for j in sk['joints']]; ids = {k: i for i, k in enumerate(names)}
NOHAIR = P[:, 1] < 1.19
def carry(p, k=24, ban=()):   # which bones move a point: those of the skin nearest to it
    d = np.linalg.norm(P - p, axis=1) + (~NOHAIR) * 9; q = np.argsort(d)[:k]; w = np.zeros(len(names)); 
    for i in q: np.add.at(w, JT[i], W[i] / (d[i] + .01) ** 2)
    for x in ban: w[ids[x]] = 0
    t = np.argsort(-w)[:4]; v = w[t]; return t, v / v.sum()
V, N, C, T, F = [], [], [], [], []   # points, normals, colours, (bones, weights), faces
def grid(pts, col, bones=None, closed=(True, True), ban=()):
    m, k = pts.shape[:2]; o = len(V); u = np.roll(pts, -1, 0) - np.roll(pts, 1, 0); v = np.roll(pts, -1, 1) - np.roll(pts, 1, 1); nn = np.cross(u, v); nn /= np.maximum(np.linalg.norm(nn, axis=2, keepdims=True), 1e-9)
    for i in range(m):
        for j in range(k): V.append(pts[i, j]); N.append(nn[i, j]); C.append(col(i / m, j / k) if callable(col) else col); T.append(bones or carry(pts[i, j], ban=ban))
    for i in range(m if closed[0] else m - 1):
        for j in range(k if closed[1] else k - 1): a, c, d, e = o + i * k + j, o + (i + 1) % m * k + j, o + (i + 1) % m * k + (j + 1) % k, o + i * k + (j + 1) % k; F.extend([[a, c, d], [a, d, e]])
def box(c, s, yaw, col, bones, bulge=.25, seg=5):
    o = len(V); R = np.array([[cos(yaw), 0, sin(yaw)], [0, 1, 0], [-sin(yaw), 0, cos(yaw)]]); L = np.linspace(-1, 1, seg)
    for ax in range(3):
        for sg in (-1, 1):
            k = len(V)
            for a in L:
                for e in L: q = np.zeros(3); q[ax] = sg; q[(ax + 1) % 3] = a; q[(ax + 2) % 3] = e; r = q / np.linalg.norm(q) * 1.25; q = q * (1 - bulge) + r * bulge; V.append(np.asarray(c) + R @ (q * np.asarray(s) * .5)); N.append(R @ (r / np.linalg.norm(r))); C.append(col); T.append(bones)
            for i in range(seg - 1):
                for j in range(seg - 1): a, b2, d, e = k + i * seg + j, k + i * seg + j + 1, k + (i + 1) * seg + j + 1, k + (i + 1) * seg + j; F.extend([[a, e, d], [a, d, b2]] if sg > 0 else [[a, d, e], [a, b2, d]])
hip = (np.array([ids['Hips'], 0, 0, 0]), np.array([1., 0, 0, 0])); blue, deep, gold, hide, dark = [.10, .22, .52], [.05, .12, .34], [.86, .62, .22], [.42, .25, .14], [.24, .14, .09]
# the scarf: three rolls of cloth, one lying on the next, slack in front
rng = np.random.default_rng(4); M_, K_ = 44, 12
for q, (rx, rz, y, r, sag, ph) in enumerate([(.150, .108, 1.098, .036, .060, 0.), (.122, .096, 1.128, .034, .044, 1.7), (.094, .084, 1.156, .028, .022, 3.1)]):
    pts = np.zeros((M_, K_, 3))
    for i in range(M_):
        a = i / M_ * 2 * pi; fr = max(0, cos(a)); rr = r * (1 + .20 * sin(a * 3 + ph) + .10 * sin(a * 7 + ph * 2)); c = np.array([sin(a) * rx, y - sag * fr ** 1.6 + .010 * sin(a * 2 + ph) - .012 * abs(sin(a)), cos(a) * rz + .012 + .020 * fr]); out = np.array([sin(a), 0, cos(a)])
        for j in range(K_): b2 = j / K_ * 2 * pi; fold = 1 + .20 * cos(b2 * 3 + a * 2 + ph); pts[i, j] = c + (out * cos(b2) * .82 + np.array([0, 1, 0]) * sin(b2) * .74) * rr * fold
    def col(u, v, q=q): a = v * 2 * pi; t = .5 + .5 * sin(a); band = abs(((v * 3 + q * .3) % 1) - .5) > .44; return [(d * (1 - t) + l * t) * (1.0 if not band else 1.0) for d, l in zip(deep, blue)] if not band else [x * .8 for x in gold]
    grid(pts, col, ban=('Head', 'head_end', 'LeftArm', 'RightArm', 'LeftForeArm', 'RightForeArm'))
# two loose ends in front, a brooch on the left where the cape is pinned
def disc(c, nrm, r, col, bones, dome=.35, seg=14):
    nrm = np.asarray(nrm, 'f8'); nrm /= np.linalg.norm(nrm); u = np.cross([0, 1, 0], nrm); u /= np.linalg.norm(u); v = np.cross(nrm, u); o = len(V); V.append(np.asarray(c) + nrm * r * dome); N.append(nrm); C.append([min(1, x * 1.2) for x in col]); T.append(bones)
    for k, (q, h) in enumerate([(.55, .28), (1., 0), (1., -.35)]):
        for j in range(seg): a = j / seg * 2 * pi; d = u * cos(a) + v * sin(a); V.append(np.asarray(c) + d * r * q + nrm * r * h); nn = d * (.3 + .5 * k) + nrm; N.append(nn / np.linalg.norm(nn)); C.append(col); T.append(bones)
    for j in range(seg):
        F.append([o, o + 1 + j, o + 1 + (j + 1) % seg])
        for k in range(2): a, b2 = o + 1 + k * seg + j, o + 1 + k * seg + (j + 1) % seg; F.extend([[a, a + seg, b2 + seg], [a, b2 + seg, b2]])
br = np.array([.088, 1.062, .108]); disc(br, [.55, .25, .8], .030, gold, carry(br)); disc(br + np.array([.55, .25, .8]) * .012, [.55, .25, .8], .015, [.25, .75, .85], carry(br), .6, 10)
# belt with a buckle, pouches, a small scroll case behind
yb = .800; ring = np.zeros((36, 4, 3))
for i in range(36): a = i / 36 * 2 * pi; o = np.array([sin(a) * .158, 0, cos(a) * .124 + .008]); ring[i] = [o * s + np.array([0, yb + h, 0]) for s, h in ((1.03, .020), (1.07, .018), (1.07, -.018), (1.03, -.020))]
grid(ring, hide, hip); box([0, yb, .142], [.052, .050, .016], 0, gold, hip, .2)
for a, s in ((1.02, 1.), (-.95, .92), (-1.75, .85), (1.95, .8)):
    c = np.array([sin(a) * .176, yb - .046 * s, cos(a) * .142 + .008]); box(c, [.070 * s, .082 * s, .046 * s], a, hide, hip, .42); box(c + np.array([sin(a), 0, cos(a)]) * .006 + [0, .020 * s, 0], [.076 * s, .046 * s, .050 * s], a, dark, hip, .42); disc(c + np.array([sin(a), 0, cos(a)]) * .033 * s + [0, .004, 0], [sin(a), 0, cos(a)], .008, gold, hip, .5, 8)
# a strap from the right shoulder to the left hip
S = []; U = np.linspace(0, 1, 15)
for back in (0, 1):
    pts = np.zeros((15, 4, 3))
    for i, t in enumerate(U):
        x = -.125 + .255 * t; y = 1.085 - .270 * t; s = P[(abs(P[:, 0] - x) < .02) & (abs(P[:, 1] - y) < .02) & NOHAIR]; z = (s[:, 2].min() - .008) if back else (s[:, 2].max() + .008); d = np.array([.27, .255, 0]) / np.hypot(.27, .255) * .017; k = -.006 if back else .006; c = np.array([x, y, z]); pts[i] = [c - d, c - d + [0, 0, k], c + d + [0, 0, k], c + d]
    grid(pts, dark, closed=(False, True), ban=('LeftForeArm', 'RightForeArm', 'LeftHand', 'RightHand'))
# where the cloth is sewn on: the cape along the shoulders under the scarf, from brooch to brooch behind the neck; the kilt round the belt
def pins(L, ban=()): o = []; [o.append([[int(q) for q in t], [round(float(q), 4) for q in w], [round(float(q), 4) for q in p]]) for p in L for t, w in [carry(np.asarray(p), 30, ban)]]; return o
CW, KW = 7, 12; cape = []
for i in range(CW): a = (i / (CW - 1) - .5) * 2 * 1.98; cape.append([-sin(a) * .158, 1.108 - .030 * abs(sin(a)) ** 2 - .020 * max(0, -cos(a)), -cos(a) * .118 + .004])
kilt = [[sin(i / KW * 2 * pi) * .158, yb - .008, cos(i / KW * 2 * pi) * .128 + .008] for i in range(KW)]
f3 = lambda a, k=4: [round(float(x), k) for x in np.asarray(a).reshape(-1)]
json.dump(dict(v=f3(V), n=f3(N, 3), c=f3(C, 3), b=[int(x) for t in T for x in t[0]], w=f3([t[1] for t in T]), i=[int(x) for x in np.asarray(F).reshape(-1)], cape=pins(cape, ('LeftForeArm', 'RightForeArm', 'Head')), kilt=[[[int(ids['Hips']), 0, 0, 0], [1, 0, 0, 0], f3(p)] for p in kilt]), open(D + '/asa_wear.json', 'w'), separators=(',', ':')); print(len(V), 'points', len(F), 'faces')

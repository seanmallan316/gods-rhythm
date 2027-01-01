"""Old things with real relief -> game/things/relics.glb, game/tex/relic_*.webp: the treasure chest (its lid cut free, dark wood inside, a heap of coins), the wall medallions of the four notes, cave crystals,
the body of the Helix with its keys and the straps that hold it against Asa's waist.   python3 tools/relics.py <folder with chest, medal, crys, hx .glb and surf.npy> <game folder>
Colour: shade, alpha says what it is: 1 what the picture shows, .8 leather, .6 gold, .4 gem, .2 dark wood, 0 ivory."""
import sys, os, io, json, struct, numpy as np
from PIL import Image
from glb import Glb
SRC, GAME = sys.argv[1:3]; src = open(os.path.dirname(os.path.abspath(__file__)) + '/fauna.py').read(); CT = {5126: '<f4', 5123: '<u2', 5125: '<u4', 5121: 'u1'}; NC = dict(SCALAR=1, VEC2=2, VEC3=3, VEC4=4); TAU = 2 * np.pi; un = lambda v: v / np.maximum(np.linalg.norm(v, axis=-1, keepdims=True), 1e-12)
def load(f):
    d = open(f, 'rb').read(); n = struct.unpack('<I', d[12:16])[0]; j = json.loads(d[20:20 + n]); b = d[28 + n:]
    def acc(i): a = j['accessors'][i]; v = j['bufferViews'][a['bufferView']]; k = NC[a['type']]; return np.frombuffer(b, CT[a['componentType']], a['count'] * k, v.get('byteOffset', 0) + a.get('byteOffset', 0)).reshape(-1, k)
    def pic(t): im = j['images'][j['textures'][t['index']]['source']]; v = j['bufferViews'][im['bufferView']]; return Image.open(io.BytesIO(b[v.get('byteOffset', 0):v.get('byteOffset', 0) + v['byteLength']])).convert('RGB')
    p = j['meshes'][0]['primitives'][0]; A = p['attributes']; m = j['materials'][0]; q = m['pbrMetallicRoughness']; return acc(A['POSITION']).astype(float), acc(A['NORMAL']).astype(float), acc(A['TEXCOORD_0']).astype(float), acc(p['indices']).reshape(-1, 3).astype(int), pic(q['baseColorTexture']), pic(m['normalTexture']), pic(q['metallicRoughnessTexture'])
def pictures(n, c, nm, mr, size): # colour; and in one picture the relief (two parts), how rough, how much metal
    c.resize((size, size), Image.LANCZOS).save(f'{GAME}/tex/relic_{n}_c.webp', quality=90); a, b = np.asarray(nm.resize((size, size), Image.LANCZOS)), np.asarray(mr.resize((size, size), Image.LANCZOS)); Image.fromarray(np.dstack([a[..., 0], a[..., 1], b[..., 1], np.maximum(b[..., 2], 3)]), 'RGBA').save(f'{GAME}/tex/relic_{n}_n.webp', quality=92, exact=True)
class M:
    def __init__(s): s.p, s.n, s.c, s.u, s.i, s.k = [], [], [], [], [], 0
    def add(s, p, n, i, c, u=None): m = len(p); s.p.append(np.asarray(p, float)); s.n.append(un(np.asarray(n, float))); s.c.append(np.broadcast_to(np.asarray(c, float), (m, 4))); s.u.append(np.zeros((m, 2)) if u is None else u); s.i.append(np.asarray(i, int).reshape(-1, 3) + s.k); s.k += m; return s
    def flat(s, p, i, c): i = np.asarray(i, int).reshape(-1, 3); q = np.asarray(p, float)[i]; n = np.cross(q[:, 1] - q[:, 0], q[:, 2] - q[:, 0]); return s.add(q.reshape(-1, 3), np.repeat(n, 3, 0), np.arange(len(i) * 3), c)
    def coin(s, c, r, h, ax, col): # a struck coin: rim, field, a little dent of light
        d = un(np.array(ax, float)); x = un(np.cross(d, [.3, .2, .93])); y = np.cross(d, x); a = np.arange(9) * TAU / 9; R = np.cos(a)[:, None] * x + np.sin(a)[:, None] * y; P, N = [], []
        for rr, hh, nn in ((r, -h, R), (r, h, R), (r, h, R * 0 + d), (r * .80, h, R * 0 + d), (r * .78, h * .55, R * .5 + d), (0, h * .55, R * 0 + d)): P.append(np.array(c) + R * rr + d * hh); N.append(nn)
        I = [[q * 9 + k, q * 9 + (k + 1) % 9, q * 9 + 9 + (k + 1) % 9] for q in (0, 2, 3, 4) for k in range(9)] + [[q * 9 + k, q * 9 + 9 + (k + 1) % 9, q * 9 + 9 + k] for q in (0, 2, 3, 4) for k in range(9)]; return s.add(np.vstack(P), np.vstack(N), I, [*col, .6])
    def gem(s, c, r, col, ry=0.): a = np.arange(8) * TAU / 8 + ry; P = np.vstack([np.c_[np.cos(a) * r, a * 0, np.sin(a) * r], np.c_[np.cos(a + .39) * r * .62, a * 0 + r * .42, np.sin(a + .39) * r * .62], [[0, r * .42, 0], [0, -r * .7, 0]]]) + c; I = [[k, 8 + k, (k + 1) % 8] for k in range(8)] + [[(k + 1) % 8, 8 + k, 8 + (k + 1) % 8] for k in range(8)] + [[8 + k, 16, 8 + (k + 1) % 8] for k in range(8)] + [[17, k, (k + 1) % 8] for k in range(8)]; return s.flat(P, I, [*col, .4])
    def slab(s, lo, hi, c, bev=.0): # a box with its upper edges broken
        x0, y0, z0 = lo; x1, y1, z1 = hi; b = bev; P = np.array([[x0, y0, z0], [x1, y0, z0], [x1, y0, z1], [x0, y0, z1], [x0, y1 - b, z0], [x1, y1 - b, z0], [x1, y1 - b, z1], [x0, y1 - b, z1], [x0 + b, y1, z0 + b], [x1 - b, y1, z0 + b], [x1 - b, y1, z1 - b], [x0 + b, y1, z1 - b]]); F = [[0, 1, 5, 4], [1, 2, 6, 5], [2, 3, 7, 6], [3, 0, 4, 7], [4, 5, 9, 8], [5, 6, 10, 9], [6, 7, 11, 10], [7, 4, 8, 11], [8, 9, 10, 11]]; I = []
        for f in F: a = P[f]; n = np.cross(a[1] - a[0], a[2] - a[0]); m = a.mean(0) - P.mean(0); f = f if n @ m > 0 else f[::-1]; I += [[f[0], f[1], f[2]], [f[0], f[2], f[3]]]
        return s.flat(P, I, c)
    def belt(s, path, nor, w, h, c): # a strap: laid along points, its face along nor
        P = np.asarray(path, float); N = un(np.asarray(nor, float)); T = un(np.gradient(P, axis=0)); S = un(np.cross(T, N)); N = un(np.cross(S, T)); rows = [P - S * w - N * h * .2, P - S * w + N * h * .5, P - S * w * .82 + N * h, P + S * w * .82 + N * h, P + S * w + N * h * .5, P + S * w - N * h * .2]; nn = [-S, -S * .7 + N * .7, N - S * .2, N + S * .2, S * .7 + N * .7, S]; m = len(P); L = np.r_[0, np.cumsum(np.linalg.norm(np.diff(P, axis=0), axis=1))]; I = []
        for r in range(5):
            for k in range(m - 1): a = r * m + k; I += [[a, a + 1, a + m], [a + 1, a + m + 1, a + m]]
        return s.add(np.vstack(rows), np.vstack(nn), I, c, np.c_[np.tile(L, 6) * 10, np.repeat(np.linspace(0, 1, 6), m)])
    def prim(s, mat): return dict(p=np.vstack(s.p), n=np.vstack(s.n), c=np.vstack(s.c), u=np.vstack(s.u), i=np.vstack(s.i), mat=mat)
G = Glb(); ONE = [1, 1, 1, 1.]; q = np.random.default_rng(5)
# ---------------------------------------------------------------- the chest
P, N, U, I, c, nm, mr = load(SRC + '/chest.glb'); pictures('chest', c, nm, mr, 1024); K = .55; FL = P[:, 1].min(); CUT = .112
def cut(P, N, U, I, y): # every triangle that lies across the seam is parted there
    s = P[:, 1] - y; nP, nN, nU, up, lo, n = [P], [N], [U], list(I[(s[I] >= 0).all(1)]), list(I[(s[I] <= 0).all(1)]), len(P)
    for t in I[((s[I] > 0).any(1)) & ((s[I] < 0).any(1))]:
        for side, out in ((1, up), (-1, lo)):
            poly = []
            for a, b in ((0, 1), (1, 2), (2, 0)):
                i, j = t[a], t[b]
                if s[i] * side >= 0: poly.append(i)
                if s[i] * s[j] < 0: k = s[i] / (s[i] - s[j]); nP.append((P[i] * (1 - k) + P[j] * k)[None]); nN.append((N[i] * (1 - k) + N[j] * k)[None]); nU.append((U[i] * (1 - k) + U[j] * k)[None]); poly.append(n); n += 1
            for z in range(1, len(poly) - 1): out.append([poly[0], poly[z], poly[z + 1]])
    return np.vstack(nP), np.vstack(nN), np.vstack(nU), np.array(up), np.array(lo)
P, N, U, up, lo = cut(P, N, U, I, CUT); hinge = np.array([0, CUT, -.50]); at = lambda p: (p - [0, FL, 0]) * K
def piece(ix, o): us, v = np.unique(ix, return_inverse=True); m = M(); m.add((P[us] - o) * K, N[us], v.reshape(-1, 3), ONE, U[us]); return m
body, lid = piece(lo, np.array([0, FL, 0])), piece(up, hinge); W = [.30, .20, .13, .2]; x1, z0, z1 = .80, -.44, .46; yb, yt = FL + .10, CUT
for a, b, f in (((-x1, yb, z0), (x1, yt, z0), 0), ((-x1, yb, z1), (x1, yt, z1), 1)): body.flat([at(np.array(v)) for v in ((a[0], a[1], a[2]), (b[0], a[1], a[2]), (b[0], b[1], a[2]), (a[0], b[1], a[2]))], [[0, 1, 2], [0, 2, 3]] if f == 0 else [[0, 2, 1], [0, 3, 2]], W)
for x, f in ((-x1, 1), (x1, 0)): body.flat([at(np.array(v)) for v in ((x, yb, z0), (x, yb, z1), (x, yt, z1), (x, yt, z0))], [[0, 2, 1], [0, 3, 2]] if f else [[0, 1, 2], [0, 2, 3]], W)
body.flat([at(np.array(v)) for v in ((-x1, yb, z0), (x1, yb, z0), (x1, yb, z1), (-x1, yb, z1))], [[0, 2, 1], [0, 3, 2]], W); X, Z = .88, .50 # the rim of the planks
for a, b in (((-X, -Z), (X, z0)), ((-X, z1), (X, Z)), ((-X, z0), (-x1, z1)), ((x1, z0), (X, z1))): body.flat([at(np.array((v[0], yt - .002, v[1]))) for v in ((a[0], a[1]), (b[0], a[1]), (b[0], b[1]), (a[0], b[1]))], [[0, 2, 1], [0, 3, 2]], [.42, .30, .20, .2])
t = np.linspace(0, np.pi, 15); A = np.c_[-.46 * np.cos(t) + .01, CUT + .33 * np.sin(t) ** .8]; off = lambda x, k: (np.array([x, A[k, 1], A[k, 0]]) - hinge) * K # the vault from within
for k in range(14): lid.flat([off(-x1, k), off(x1, k), off(x1, k + 1), off(-x1, k + 1)], [[0, 1, 2], [0, 2, 3]], [.30 + .05 * (k % 2), .20 + .03 * (k % 2), .13, .2])
for x, f in ((-x1, 1), (x1, 0)): ce = (np.array([x, CUT, .01]) - hinge) * K; lid.flat([ce] + [off(x, k) for k in range(15)], [[0, k + 1, k + 2] if f else [0, k + 2, k + 1] for k in range(14)], W)
for a, b in (((-X, -Z), (X, -.45)), ((-X, .47), (X, Z)), ((-X, -.45), (-x1, .47)), ((x1, -.45), (X, .47))): lid.flat([(np.array((v[0], CUT + .002, v[1])) - hinge) * K for v in ((a[0], a[1]), (b[0], a[1]), (b[0], b[1]), (a[0], b[1]))], [[0, 1, 2], [0, 2, 3]], [.42, .30, .20, .2])
gold = M() # the heap: a mound of coins, a few stones, a cup that has fallen over
hi = lambda x, z: .02 + .135 * max(0, 1 - (x / .40) ** 2 * .8 - (z / .22) ** 2 * .8); base = at(np.array([0, yb, 0]))[1]
for k in range(165): x, z = q.uniform(-.41, .41), q.uniform(-.22, .23); gold.coin([x, base + .10 + hi(x, z) + q.uniform(-.008, .008), z], q.uniform(.017, .024), .0022, [q.normal(0, .35) + x * .6, 1, q.normal(0, .35) + z * .9], np.array([1, .72, .26]) * q.uniform(.7, 1.1))
for k in range(16): x, z = q.uniform(-.34, .34), q.uniform(-.17, .18); gold.gem([x, base + .115 + hi(x, z), z], q.uniform(.012, .022), [(1, .18, .16), (.20, .45, 1), (.16, .85, .40), (.95, .75, .2), (.75, .35, 1)][k % 5], q.random() * 6)
gold.flat([[-.43, base + .10, -.235], [.43, base + .10, -.235], [.43, base + .10, .245], [-.43, base + .10, .245]], [[0, 2, 1], [0, 3, 2]], [.50, .33, .10, .6])
G.mesh('chest', [body.prim('chest')]); G.mesh('chestlid', [lid.prim('chest')]); G.mesh('chestgold', [gold.prim('chest')]); print('chest hinge', at(hinge).round(3))
# ---------------------------------------------------------------- medallions, crystals
P, N, U, I, c, nm, mr = load(SRC + '/medal.glb'); pictures('medal', c, nm, mr, 1024); r = np.hypot(P[:, 0], P[:, 1]); m = M(); col = np.tile(ONE, (len(P), 1)); col[:, 3] = np.where((r < .335) & (P[:, 2] > .0), .5, 1.); m.p.append(P * [1, 1, 1] - [0, 0, P[:, 2].min()]); m.n.append(N); m.c.append(col); m.u.append(U); m.i.append(I); m.k = len(P); G.mesh('medal', [m.prim('medal')])
P, N, U, I, c, nm, mr = load(SRC + '/crys.glb'); pictures('crys', c, nm, mr, 1024); t = np.asarray(c.resize((512, 512))).astype(float)[(U[:, 1] % 1 * 511).astype(int), (U[:, 0] % 1 * 511).astype(int)]; col = np.tile(ONE, (len(P), 1)); col[:, 3] = np.where((t.mean(1) > 118) & (P[:, 1] > -.35), .5, 1.); m = M(); m.p.append(P - [0, P[:, 1].min() + .10, 0]); m.n.append(N); m.c.append(col); m.u.append(U); m.i.append(I); m.k = len(P); G.mesh('crys', [m.prim('crys')])
# ---------------------------------------------------------------- the Helix: its case, in the frame of helixplay.gd (x to his left, z away from him, the keys at y .016)
# a closed roll of old wood, roots wound about it, behind them a string of beads; on top four keys of coloured glass that go down when they are played. It is thinned as everything else is (tools/sculpt.py)
S, Y0, Z0 = .155, -.0099, -.0065; key = SRC + '/helixx_22000.npz'
if not os.path.exists(key):
    q_ = open(os.path.dirname(os.path.abspath(__file__)) + '/sculpt.py').read(); ns = dict(__name__='x', __file__=os.path.abspath(__file__)); exec(q_[:q_.index('def old(')].replace("SRC, GAME = sys.argv[1:3]; ONLY = sys.argv[3:]", "ONLY = []"), ns); P, N, U, I, c, nm, mr = ns['load'](SRC + '/helixx.glb'); l = ns['thin'](P, N, I, 22000); q, n, u, t, a, b = ns['bake']((P.astype(float), N.astype(float), U.astype(float), I.astype(int), c, nm, mr), l, 2048); np.savez(key, q=q, n=n, u=u, t=t, a=np.asarray(a), b=np.asarray(b))
z = np.load(key); P, N, U, I = z['q'].astype(float), z['n'].astype(float), z['u'].astype(float), z['t'].astype(int); Image.fromarray(z['a']).save(f'{GAME}/tex/relic_helix_c.webp', quality=92); Image.fromarray(z['b'], 'RGBA').save(f'{GAME}/tex/relic_helix_n.webp', quality=92, exact=True)
KX, KZ = [-.513, -.158, .163, .513], .045; ce = P[I].mean(1); own = np.full(len(I), -1)
for i, x in enumerate(KX): own[(np.abs(ce[:, 0] - x) < .149) & (ce[:, 1] > .196) & (ce[:, 2] > KZ - .148) & (ce[:, 2] < KZ + .148)] = i
m = M(); m.add(P * S + [0, Y0, Z0], N, I[own < 0], ONE, U)
for x in KX: m.slab((x * S - .0222, .08 * S + Y0, (KZ - .143) * S + Z0), (x * S + .0222, .205 * S + Y0, (KZ + .143) * S + Z0), [.10, .07, .05, .2], .0005)
G.mesh('hxcase', [m.prim('helix')]); tops = []
for i, x in enumerate(KX):
    f = I[own == i]; v, t_ = np.unique(f, return_inverse=True); p_ = P[v] - [x, 0, KZ]; top = np.percentile(p_[:, 1], 97); tops.append(round(float(top), 3)); col = np.tile(ONE, (len(v), 1)); ax, az = np.abs(p_[:, 0]), np.abs(p_[:, 2]); col[:, 3] = np.where((ax < .124) & (az < .128) & (ax + az < .212) & (p_[:, 1] > top - .03), .5, 1.); k = M(); k.add((p_ - [0, top, 0]) * S, N[v], t_, col, U[v]); G.mesh(f'hxk{i}', [k.prim('helix')]); print('key', i, len(t_) // 3, 'faces, top', round(float(top * S + Y0), 4), 'at x', round(x * S, 4))
json.dump(dict(x=[round(x * S, 4) for x in KX], y=round(float(np.mean(tops) * S + Y0), 4), z=round(KZ * S + Z0, 4)), open(GAME + '/things/hxkeys.json', 'w'))
# the straps: two from the rings over his shoulders, one round his waist. Each point is laid on his skin as he stands there
Q = np.load(SRC + '/surf.npy'); REST = np.array([0, 1.005, .315]) * 1.0; PL = np.array(json.load(open(SRC + '/hxplace.json')) if os.path.exists(SRC + '/hxplace.json') else [0, .905, .245]); ring = np.array([.638 * S, .345 * S + Y0, -.137 * S + Z0])
def front(x, y, r=.035): d = np.hypot(Q[:, 0] - x, Q[:, 1] - y); w = d < r; return Q[w, 2].max() if w.any() else .05
def rear(x, y, r=.04): d = np.hypot(Q[:, 0] - x, Q[:, 1] - y); w = d < r; return Q[w, 2].min() if w.any() else -.06
def smooth(P, n=70): P = np.array(P, float); P = np.vstack([2 * P[0] - P[1], P, 2 * P[-1] - P[-2]]); o = []; L = len(P) - 3; return np.array([.5 * (2 * P[i + 1] + (P[i + 2] - P[i]) * f + (2 * P[i] - 5 * P[i + 1] + 4 * P[i + 2] - P[i + 3]) * f * f + (3 * P[i + 1] - P[i] - 3 * P[i + 2] + P[i + 3]) * f ** 3) for v in np.linspace(0, L - 1e-6, n) for i, f in [(int(v), v - int(v))]])
cx = -.008; st = M(); LE = [.34, .19, .10, .8]
for sg in (-1, 1):
    a = PL + ring * [sg, 1, 1] + [0, -.006, -.004]; w = [a]
    for y, x, z_ in ((.978, .108, .206), (1.014, .120, .166), (1.048, .125, .128), (1.074, .121, .090)): w.append([cx + sg * x, y, z_])
    w.append([cx + sg * .112, 1.092, .045]); w.append([cx + sg * .104, 1.086, .0]); w.append([cx + sg * .085, 1.045, rear(cx + sg * .08, 1.05) - .014]); w.append([cx - sg * .0, .985, rear(cx, .985) - .016]); w.append([cx - sg * .10, .925, rear(cx - sg * .09, .925) - .012]); w = smooth(w, 84); T = un(np.gradient(w, axis=0)); C = np.array([cx, 0, .035]); nn = un(np.c_[w[:, 0] - cx, np.zeros(len(w)), w[:, 2] - .035]); nn[:, 1] += np.clip((w[:, 1] - 1.03) * 18, 0, 1.2); fr_ = np.clip((w[:, 2] - .05) / .05, 0, 1)[:, None]; nn = nn * (1 - fr_) + np.array([.45 * sg, .80, .62]) * fr_; st.belt(w, nn, .0155, .0045, LE)
    b = w[14]; st.add(*(lambda a_: (np.vstack([b + nn[14] * .006 + np.c_[np.cos(a_) * .020, np.sin(a_) * .022, a_ * 0] * rr + [0, 0, dz] for rr, dz in ((1, .002), (1, .006), (.66, .006), (.66, .002))]), np.vstack([np.c_[np.cos(a_), np.sin(a_), a_ * 0], np.c_[np.cos(a_), np.sin(a_), a_ * 0 + 1], np.c_[-np.cos(a_), -np.sin(a_), a_ * 0 + 1], np.c_[-np.cos(a_), -np.sin(a_), a_ * 0]]), [[r * 24 + k_, r * 24 + (k_ + 1) % 24, r * 24 + 24 + k_] for r in range(3) for k_ in range(24)] + [[r * 24 + (k_ + 1) % 24, r * 24 + 24 + (k_ + 1) % 24, r * 24 + 24 + k_] for r in range(3) for k_ in range(24)]))(np.arange(24) * TAU / 24), [1, .72, .30, .6])
t = np.linspace(-1, 1, 90) * np.pi * .985; y = .895; rx = lambda a: .178; path = []
for a in t: d = np.array([np.sin(a), np.cos(a)]); w = np.abs(Q[:, 1] - y) < .03; R = (Q[w][:, [0, 2]] - [cx, .03]) @ d; s_ = np.abs((Q[w][:, [0, 2]] - [cx, .03]) @ [d[1], -d[0]]) < .035; h_ = R[s_].max() if s_.any() else .15; path.append([cx + d[0] * (h_ + .010), y, .03 + d[1] * (h_ + .010)])
path = np.array(path); path = np.array([path[max(0, k - 3):k + 4].mean(0) for k in range(len(path))]); st.belt(path, path - [cx, y, .03], .024, .006, LE); G.mesh('hxstrap', [st.prim('helix')])
G.save(GAME + '/things/relics.glb'); print(os.path.getsize(GAME + '/things/relics.glb') // 1024, 'KB', [(x['name'], x['primitives'][0]['indices'] and G.j['accessors'][x['primitives'][0]['indices']]['count'] // 3) for x in G.j['meshes']])

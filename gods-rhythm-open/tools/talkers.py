"""The animals that speak: Neve, the axolotl under the lake, and the Rimewing, the griffin of the peak. talkers.py <folder with neve.glb, rime.glb> <things folder>
They come from the sculptor looking over their shoulder, mouth open. Here they are pulled straight along their own spine, made alike on both sides, bound to the skeleton of beast.gd, and get their mouths:
shapes that shut, round and gape. How Neve's opens was looked up in films of living axolotls: no hinge like a dog's, the whole soft rim goes from a wide smile to an oval to a round tube, the corners
drawn in, no teeth; the snout and the eyes tip back while the throat swells. A griffin has a beak: the upper half stands still and the lower one drops."""
import sys, os, io, json, numpy as np
from PIL import Image
from scipy.interpolate import splprep, splev
from scipy.spatial import cKDTree
HERE = os.path.dirname(os.path.abspath(__file__)); src = open(HERE + '/fauna.py').read(); SRC, OUT = sys.argv[1:3]
exec(src[:src.index('SRC, OUT')].replace('"""The wild', '_ = """The wild')); a, b = src.index('S = lambda'), src.index('B = dict('); exec(src[a:b]); exec(src[src.index('CT = {'):src.index('for name in sys.argv[3:]')])
ss = lambda a, b, x: (lambda t: t * t * (3 - 2 * t))(np.clip((x - a) / (b - a), 0, 1)); unit = lambda v: v / np.maximum(np.linalg.norm(v, axis=1, keepdims=True), 1e-9)
def unbend(P, N, C): # the spine, seen from above, nose to tail, is pulled straight
    t, _ = splprep(np.array(C, float).T, s=0); u = np.linspace(0, 1, 3000); Q = np.array(splev(u, t)).T; D = unit(np.array(splev(u, t, der=1)).T); s = np.r_[0, np.cumsum(np.linalg.norm(np.diff(Q, axis=0), axis=1))]; l = np.linspace(.4, .001, 400)
    Q = np.vstack([Q[0] - D[0] * l[:, None], Q, Q[-1] + D[-1] * l[::-1, None]]); s = np.r_[-l, s, s[-1] + l[::-1]]; D = np.vstack([np.tile(D[0], (400, 1)), D, np.tile(D[-1], (400, 1))]); k = cKDTree(Q).query(P[:, [0, 2]])[1]; d = P[:, [0, 2]] - Q[k]; T = -D[k]; L = np.c_[T[:, 1], -T[:, 0]]
    return np.c_[(d * L).sum(1), P[:, 1], -s[k] + (d * T).sum(1)], np.c_[(N[:, [0, 2]] * L).sum(1), N[:, 1], (N[:, [0, 2]] * T).sum(1)]
def rigid(P, N, c, f): f = np.array(f, float); f /= np.linalg.norm(f); L = np.array([f[1], -f[0]]); d = P[:, [0, 2]] - c; return np.c_[d @ L, P[:, 1], d @ f], np.c_[N[:, [0, 2]] @ L, N[:, 1], N[:, [0, 2]] @ f]
def half(P, N, U, I): # the right half, and the same again in a mirror
    P = P.copy(); P[np.abs(P[:, 0]) < 1e-4, 0] = 0; x = P[:, 0]; keep = I[(x[I] <= 0).all(1)]; cr = I[(x[I] > 0).any(1) & (x[I] < 0).any(1)]; nP, nN, nU, n, ad = [P], [N], [U], len(P), []
    for t in cr:
        poly = []
        for a, b in ((0, 1), (1, 2), (2, 0)):
            i, j = t[a], t[b]
            if x[i] <= 0: poly.append(i)
            if (x[i] < 0) != (x[j] < 0) and x[i] != 0 and x[j] != 0: k = x[i] / (x[i] - x[j]); nP.append((P[i] * (1 - k) + P[j] * k)[None] * [[0, 1, 1]]); nN.append((N[i] * (1 - k) + N[j] * k)[None]); nU.append((U[i] * (1 - k) + U[j] * k)[None]); poly.append(n); n += 1
        for q in range(1, len(poly) - 1): ad.append([poly[0], poly[q], poly[q + 1]])
    P, N, U = np.vstack(nP), np.vstack(nN), np.vstack(nU); I = np.vstack([keep, np.array(ad, int).reshape(-1, 3)]); N[P[:, 0] == 0, 0] = 0; N = unit(N); m = np.array([-1, 1, 1]); n = len(P); us, v = np.unique(np.vstack([I, I[:, ::-1] + n]), return_inverse=True); return np.vstack([P, P * m])[us], np.vstack([N, N * m])[us], np.vstack([U, U])[us], v.reshape(-1, 3)
def straight_neve(P0, N0):
    P, N = unbend(P0, N0, [(-.42, .56), (-.42, .40), (-.415, .24), (-.37, .08), (-.24, -.10), (-.06, -.28), (.14, -.42), (.36, -.515), (.62, -.525), (.95, -.455)]); P[:, 2] += .56; R, Q = rigid(P0, N0, np.array([-.42, 0]), (0, 1)); w = (ss(.19, .25, np.abs(P0[:, 0] + .42)) * ss(.12, .18, P0[:, 2]) * ss(-.13, -.08, P0[:, 1]) * (P0[:, 0] < .12))[:, None] # the gills go with the head
    P = P * (1 - w) + R * w; N = unit(N * (1 - w) + Q * w); P[:, 0] += .007; z = P[:, 2]; top = []
    for c in np.arange(-1.45, 0, .08): q = P[(np.abs(z - c) < .05) & (np.abs(P[:, 0]) < .14)]; top.append((c, np.median(q[np.argsort(-q[:, 1])[:12], 0])))
    x = np.array(top + [(.10, .012), (.22, 0), (.6, 0)]); P[:, 0] -= np.interp(z, x[:, 0], np.convolve(np.r_[x[0, 1], x[:, 1], x[-1, 1]], [.25, .5, .25], 'valid')); return P, N # the fin in the middle
def straight_rime(P0, N0):
    c, f = np.array([-.14, .16]), (-.42, .91); P, N = unbend(P0, N0, [(-.19, .27), (-.14, .16), (-.04, .045), (.10, -.045), (.24, -.10), (.40, -.118), (.58, -.085), (.76, -.015), (.91, .09)]); P[:, 2] += np.hypot(-.05, .11); R, Q = rigid(P0, N0, c, f); lat = np.abs(R[:, 0]); y = P0[:, 1]
    back = ss(-.37, -.43, R[:, 2]) * ss(.06, 0, y); lo = .13 + .10 * ss(-.14, -.24, R[:, 2]) * ss(.20, .05, y); w = (np.maximum(ss(0, 1, (lat - lo) / .08) * ss(-.20, -.12, y - .12 * ss(.30, .22, lat)), ss(0, .10, R[:, 2])) * (1 - back))[:, None]; P = P * (1 - w) + R * w; N = N * (1 - w) + Q * w
    k = ss(.30, .20, np.hypot(P[:, 0] + .015, P[:, 2] - .045)); spin(P, N, -43, (-.015, .045), ss(.06, .24, P[:, 1]) * k); P[:, 0] += .033 * ss(.10, .26, P[:, 1]) * ss(.30, .20, np.hypot(P[:, 0] + .03, P[:, 2] - .045)); return P, unit(N)
turnx = lambda P, a, y, z: np.c_[P[:, 0], y + (P[:, 1] - y) * np.cos(a) + (P[:, 2] - z) * np.sin(a), z + (P[:, 2] - z) * np.cos(a) - (P[:, 1] - y) * np.sin(a)] # a > 0: what lies before the hinge goes up
def straight_purr(P0, N0): # the kitten stands askew and looks at us with her head on one side
    f = np.array([-.52, .854]); B, Q = rigid(P0, N0, np.array([-.227, .425]), f); a = np.radians(10.8); c, s = np.cos(a), np.sin(a); P, N = P0.copy(), N0.copy(); x, y = P[:, 0] + .205, P[:, 1] - .19; P[:, 0], P[:, 1] = x * c - y * s, .19 + x * s + y * c; x, y = N[:, 0].copy(), N[:, 1].copy(); N[:, 0], N[:, 1] = x * c - y * s, x * s + y * c
    P[:, 2] -= .455; w = (ss(.06, .30, P0[:, 2]) * ss(-.10, .10, P0[:, 1]))[:, None]; return B * (1 - w) + P * w, unit(Q * (1 - w) + N * w)
def mouth_purr(P, N, pink): # a cat's jaw is short and drops from far back; the lips go round with it
    x, y, z = P.T; ax = np.abs(x); hy, hz = .125, .16; line = .118 - .25 * ss(0, .09, ax) * .10; inn = pink * (z > .24) * (ax < .08) * (y < .135); below = np.where(inn > .5, np.where(np.abs(N[:, 1]) > .35, N[:, 1] > 0, y < .100), y < line).astype(float)
    w = below * ss(.20, .33, z) * ss(-.13, .01, y) * ss(.125, .060, ax); g = lambda a: P + (turnx(P, np.radians(a), hy, hz) - P) * w[:, None]; shut = g(float(os.environ.get('SHUT', 17.))); return dict(shut=shut, gape=g(-9.))
def mouth_neve(P, N, pink):
    x, y, z = P.T; ax = np.abs(x); el = lambda k, c: np.maximum(0, 1 - (ax / c) ** 2) ** k; yu, yl = .010 + .078 * el(.62, .168), .002 - .082 * el(.55, .168); g = yu - yl; head = ss(.26, .36, z) * ss(-.24, -.17, y) * ss(.30, .26, ax); inn = pink * (z < .535)
    mid = .004 + .020 * inn * ss(.47, .40, z); lowk = np.where(inn > .5, np.where((np.abs(N[:, 1]) > .25) & (z < .455) & (np.abs(y - .02) < .045), N[:, 1] > 0, y < mid), y < mid).astype(float); soft = ss(.010, -.010, y - mid); low = np.where((z > .44) & (ax < .15), lowk, soft)
    dp = ss(.335, .525, z); fu = np.where(inn > .5, dp, (1 - .80 * ss(0, .085, y - yu)) * ss(.36, .50, z)); fl = np.where(inn > .5, dp, (1 - .42 * ss(0, .11, yl - y)) * ss(.30, .47, z)) # how much of it each place takes part
    cor = np.exp(-(((ax - .155) / .045) ** 2 + ((y - .004) / .050) ** 2)) * ss(.34, .46, z); sg = np.sign(x)
    shut = P.copy(); shut[:, 1] += head * np.where(low > .5, fl, -fu) * g * .5 * 1.03; shut[:, 2] += head * (low * fl * .012 - (1 - low) * fu * .004); shut[:, 0] += sg * cor * .030; shut[:, 1] += cor * .020; shut[:, 2] -= cor * .020 # the smile an axolotl always has
    rnd = P.copy(); k = ss(.34, .48, z) * head * ss(.22, .12, ax); rnd[:, 0] *= 1 - .30 * k * np.exp(-((y - .004) / .12) ** 2); rnd[:, 1] += head * np.where(low > .5, fl, -fu) * g * .17; rnd[:, 2] += k * .020 * np.exp(-((y - .004) / .11) ** 2)
    u = (1 - low) * ss(.16, .34, z) * ss(-.03, .05, y + .06 * inn); d = low * ss(.22, .40, z) * ss(-.25, -.15, y) * ss(.30, .25, ax); up, dn = turnx(P, np.radians(16), .02, .18), turnx(P, np.radians(-9), 0, .24); gape = P + (up - P) * u[:, None] + (dn - P) * d[:, None]; gape[:, 0] *= 1 - .22 * k * np.exp(-((y - .004) / .16) ** 2); gape[:, 2] += cor * .030
    th = np.exp(-(((z - .37) / .09) ** 2 + ((y + .14) / .07) ** 2 + (x / .16) ** 2)) * (1 - inn); gape[:, 1] -= th * .035; gape[:, 0] += x * th * .22; return dict(shut=shut, round=rnd, gape=gape)
def mouth_rime(P, N, pink):
    x, y, z = P.T; ax = np.abs(x); hz, hy = .112, .257; inn = pink; line = hy - (z - hz) * .22; below = np.where(z < .150, ss(.007, -.007, y - line), np.where((inn > .5) & (np.abs(N[:, 1]) > .3), N[:, 1] > 0, y < line).astype(float)); inn = inn * ss(.125, .150, z); yb = hy - .012 - (z - hz) * .62; w = below * ss(.098, .138, z) * (1 - ss(.004, .050, yb - y)) * ss(.070, .042, ax) * (1 - .22 * inn)
    f = lambda a: P + (turnx(P, np.radians(a), hy, hz) - P) * w[:, None]; shut = f(41.); shut[:, 0] *= 1 - .10 * w; return dict(shut=shut, gape=f(-13.))
BEAST = dict(
 neve=dict(file='neve', fix=straight_neve, mouth=mouth_neve, hip=S(0, -.07, -.26), spine=S(0, -.06, -.04), chest=S(0, -.06, .14), neck=S(0, -.01, .24), head=S(0, .01, .31), jaw=S(0, 0, .33), nose=S(0, .10, .565), FL=[S(.19, -.09, .22), S(.26, -.20, .24), S(.27, -.33, .25), S(.28, -.395, .36)], HL=[S(.18, -.09, -.17), S(.27, -.17, -.14), S(.30, -.32, -.18), S(.32, -.395, -.08)], tail=[S(0, -.03, -.45), S(0, -.05, -.70), S(0, -.06, -.95), S(0, -.05, -1.18), S(0, -.01, -1.45)], ear=[S(.21, .08, .30), S(.42, .20, .22)]),
 purr=dict(file='kit', fix=straight_purr, mouth=mouth_purr, hip=S(0, -.10, -.76), spine=S(0, -.08, -.45), chest=S(0, -.12, -.08), neck=S(0, .0, .03), head=S(0, .16, .10), jaw=S(0, .08, .24), nose=S(0, .17, .42), FL=[S(.17, -.35, -.02), S(.20, -.52, -.01), S(.215, -.70, -.02), S(.217, -.80, .08)], HL=[S(.17, -.30, -.78), S(.20, -.50, -.72), S(.215, -.68, -.86), S(.217, -.80, -.78)], tail=[S(0, .0, -1.0), S(0, .15, -1.16), S(0, .35, -1.28), S(0, .58, -1.40), S(0, .82, -1.50)], ear=[S(.19, .36, .12), S(.28, .66, .10)]),
 rimewing=dict(file='rime', fix=straight_rime, mouth=mouth_rime, hip=S(0, -.02, -.40), spine=S(0, .02, -.22), chest=S(0, .02, -.03), neck=S(0, .12, .05), head=S(0, .25, .06), jaw=S(0, .26, .11), nose=S(0, .30, .235), FL=[S(.14, -.07, .03), S(.15, -.21, .02), S(.15, -.38, .03), S(.15, -.455, .11)], HL=[S(.09, -.07, -.40), S(.11, -.21, -.34), S(.11, -.34, -.44), S(.11, -.455, -.36)], tail=[S(0, -.06, -.52), S(0, -.17, -.67), S(0, -.24, -.83), S(0, -.25, -1.0), S(0, -.18, -1.2)], ear=[S(.075, .36, .03), S(.115, .44, -.03)], wing=[S(.13, .10, -.12), S(.40, .25, -.19), S(.68, .35, -.24), S(.97, .43, -.26)]))
bones0 = bones
def bones(j):
    o = bones0(j)
    if 'wing' in j:
        for s, q in (('wL', 1), ('wR', -1)):
            for i, c in enumerate('abc'): a, b = [np.array(v, float) * [q, 1, 1] for v in j['wing'][i:i + 2]]; o[s + c] = (a, b)
    return o
for s in ('wL', 'wR'): UP[s + 'a'] = 'chest'; UP[s + 'b'] = s + 'a'; UP[s + 'c'] = s + 'b'; BN += [s + 'a', s + 'b', s + 'c']
def fair(P, I, g): # the lie of the surface, corners that stand in one place taken together
    f = np.cross(P[I[:, 1]] - P[I[:, 0]], P[I[:, 2]] - P[I[:, 0]]); n = np.zeros((g.max() + 1, 3)); [np.add.at(n, g[I[:, k]], f) for k in range(3)]; return unit(n)[g]
for name in sys.argv[3:] or BEAST:
    j = BEAST[name]; P, N, U, I, im = load(f"{SRC}/{j['file']}.glb"); P, N = j['fix'](P.copy(), N.copy()); P, N, U, I = half(P, N, U, I); t = np.asarray(im.resize((512, 512))).astype(float)[(U[:, 1] % 1 * 511).astype(int), (U[:, 0] % 1 * 511).astype(int)]; front = P[:, 2] > dict(neve=.32, purr=.24).get(name, .10)
    pink = ((t[:, 0] > t[:, 1] * 1.16) & front & (np.abs(P[:, 0]) < .16)).astype(float)
    for l in ('FL', 'HL'): j[l[0] + 'R'] = [(-x, y, z) for x, y, z in j[l]]
    _, ix, g = np.unique(P.round(5), axis=0, return_index=True, return_inverse=True); g = g.ravel(); I = I[(g[I[:, 0]] != g[I[:, 1]]) & (g[I[:, 1]] != g[I[:, 2]]) & (g[I[:, 0]] != g[I[:, 2]])]; wl = np.zeros(len(P))
    for _ in range(3): pink = np.maximum(pink, 0); q = np.zeros(g.max() + 1); c = np.zeros(g.max() + 1); [np.add.at(q, g[I[:, k]], pink[I].mean(1)) for k in range(3)]; [np.add.at(c, g[I[:, k]], 1.) for k in range(3)]; pink = (q / np.maximum(c, 1))[g]
    pink = (pink > .5).astype(float); W = bind(P[ix], g[I], j)[g]; W[:, 4] += W[:, 5]; W[:, 5] = 0 # no bone for the jaw: the mouth has shapes of its own
    hd = ss(.30, .36, P[:, 2]) if name == 'neve' else ss(.02, .10, P[:, 1]) * ss(-.14, .02, P[:, 2]) if name == 'purr' else ss(.17, .24, P[:, 1]) * (np.abs(P[:, 0]) < .2) * ss(-.12, -.06, P[:, 2]); W = firm(W, hd * (1 - W[:, [BN.index('eL'), BN.index('eR')]].sum(1)), dict(head=1.)); M = j['mouth'](P, N, pink); n0 = fair(P, I, g); shapes = []
    for k, Q in M.items(): m = np.zeros((g.max() + 1, 3)); c = np.bincount(g); np.add.at(m, g, Q - P); D = (m / c[:, None])[g]; e = unit(N + fair(P + D, I, g) - n0) - N; shapes.append((k, D, e)); print('  ', k, 'moves', int((np.linalg.norm(D, axis=1) > 1e-4).sum()), 'most', np.linalg.norm(D, axis=1).max().round(3))
    fl = P[:, 1].min(); P[:, 1] -= fl; nb = [b for b in BN if b in bones(j) or b == 'jaw']; ids = {x: i for i, x in enumerate(nb)}; off = lambda v: [round(float(v[0]), 4), round(float(v[1] - fl), 4), round(float(v[2]), 4)]; J = {k: off(v[0]) for k, v in bones(j).items()}; J['jaw'] = off(j['jaw']); J['nose'] = off(j['nose']); J['tEnd'] = off(j['tail'][4])
    for l in ('FL', 'FR', 'HL', 'HR'): J[l + 'd'] = off(j[l][3])
    W = W[:, [BN.index(b) for b in nb]]; o = np.argsort(-W, 1)[:, :4]; w = np.take_along_axis(W, o, 1); w /= w.sum(1, keepdims=True); b = io.BytesIO(); im.save(b, 'JPEG', quality=90); G = Glb(); G.mat('beast', baseColorTexture=dict(index=G.picture(b.getvalue(), 'image/jpeg')))
    for x in nb: r = J[UP[x]] if x in UP else [0, 0, 0]; G.j['nodes'].append(dict(name=x, translation=[round(J[x][k] - r[k], 5) for k in range(3)], children=[ids[y] for y in nb if UP.get(y) == x]))
    for x in G.j['nodes']:
        if not x['children']: del x['children']
    ib = np.tile(np.eye(4), (len(nb), 1, 1))
    for x in nb: ib[ids[x], 3, :3] = -np.array(J[x])
    m = G.mesh(name, [dict(p=P, n=N, i=I.ravel(), u=U, jt=o, w=w, mat='beast', shapes=shapes)], node=False); G.j['skins'] = [dict(joints=list(range(len(nb))), inverseBindMatrices=G.acc(ib.reshape(-1, 16), 'MAT4'))]; G.j['nodes'].append(dict(name='body', mesh=m, skin=0)); G.j['scenes'][0]['nodes'] = [ids['hip'], len(nb)]; G.save(f'{OUT}/{name}.glb'); json.dump(J, open(f'{OUT}/{name}.json', 'w')); print(name, len(I), 'triangles', os.path.getsize(f'{OUT}/{name}.glb') // 1024, 'KB')
    if os.environ.get('LOOK'): np.savez(f"{SRC}/{name}_look.npz", P=P, U=U, I=I, **{'s_' + k: d for k, d, _ in shapes}); im.save(f'{SRC}/{name}_look.png')

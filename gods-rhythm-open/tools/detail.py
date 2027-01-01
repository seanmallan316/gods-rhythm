"""What the eye finds when it comes close. detail.py <things folder> -> things/detail.glb
  rocks carved with ridges, cracks and craters (displacement); fittings on every bare wall (greebles, name_g); crates, pots and stones broken into Voronoi chunks (name_s0 ..)"""
import sys, json, struct, numpy as np
sys.argv, D = [sys.argv[0], '/tmp'], sys.argv[1]
exec(open(__file__.replace('detail.py', 'kit.py')).read().split('KIT = {}')[0])   # the modelling tools of kit.py
CT = {5126: '<f4', 5123: '<u2', 5125: '<u4', 5121: 'u1'}; NC = dict(SCALAR=1, VEC2=2, VEC3=3, VEC4=4)
def load(f):
    d = open(f, 'rb').read(); n = struct.unpack('<I', d[12:16])[0]; j = json.loads(d[20:20 + n]); b = d[28 + n:]; O = {}
    def acc(i): a = j['accessors'][i]; v = j['bufferViews'][a['bufferView']]; k = NC[a['type']]; q = np.frombuffer(b, CT[a['componentType']], a['count'] * k, v.get('byteOffset', 0) + a.get('byteOffset', 0)).reshape(-1, k).astype('f8'); return q / 65535 if a.get('normalized') else q
    for x in j['nodes']:
        if 'mesh' not in x: continue
        for p in j['meshes'][x['mesh']]['primitives']:
            if j['materials'][p['material']]['name'] == 'paint': A = p['attributes']; O[x['name']] = dict(p=acc(A['POSITION']), n=acc(A['NORMAL']), c=acc(A['COLOR_0']), u2=acc(A['TEXCOORD_1']), i=acc(p['indices']).astype(int).reshape(-1, 3))
    return O
K = {}; [K.update(load(f'{D}/{f}.glb')) for f in ('nature', 'built', 'old', 'stone')]; G = Glb(); METAL = 26
def out(name, m): P = M.prims(m); [q.update(c=paint(np.asarray(q['c']), q['n'], q['p'])) for q in P if q['mat'] == 'paint']; G.mesh(name, P); return sum(len(q['i']) for q in P)
# ---------------------------------------------------------------- 1. displacement
def noise(P, f, seed): # smooth noise in space
    q = np.random.default_rng(seed); o = np.zeros(len(P))
    for k in range(7): a, b = q.normal(size=3) * f, q.normal(size=3) * f; o += sin(P @ a + q.random() * 6.3) * cos(P @ b + q.random() * 6.3)
    return o / 2.6
def cells(P, n, seed, size): # distance to the nearest two of many points: cracks lie where they are equal
    q = np.random.default_rng(seed); lo, hi = P.min(0), P.max(0); S = q.uniform(lo - .1, hi + .1, (n, 3)); d = np.sort(np.linalg.norm(P[:, None] - S[None], axis=2), axis=1); return d[:, 0] / size, (d[:, 1] - d[:, 0]) / size
def carve(name, sub, amp, seed, new=None, crat=5, strat=.0):
    k = K[name]; P, w = np.unique(k['p'].round(3), axis=0, return_inverse=True); w = w.ravel(); F = w[k['i']]; col = np.zeros((len(P), 4)); np.add.at(col, w, k['c']); col /= np.bincount(w)[:, None]; kd = float(np.median(k['u2'][:, 0]))
    for _ in range(sub):
        E = np.sort(np.vstack([F[:, [0, 1]], F[:, [1, 2]], F[:, [2, 0]]]), 1); U, r = np.unique(E, axis=0, return_inverse=True); r = r.ravel() + len(P); n = len(F); a, b, c = r[:n], r[n:2 * n], r[2 * n:]; N0 = vn(P, F); mid = (P[U[:, 0]] + P[U[:, 1]]) / 2; P = np.vstack([P, mid]); col = np.vstack([col, (col[U[:, 0]] + col[U[:, 1]]) / 2]); F = np.vstack([np.c_[F[:, 0], a, c], np.c_[F[:, 1], b, a], np.c_[F[:, 2], c, b], np.c_[a, b, c]])
    N = vn(P, F); c0 = (P.max(0) + P.min(0)) / 2; s = np.linalg.norm(np.ptp(P, axis=0)) / 1.8; N *= np.sign(((P - c0) * N).sum(1).mean() or 1); Q = P / s * 2.2; q = np.random.default_rng(seed)
    ridge = 1 - np.abs(noise(Q, 1.5, seed)) * 1.6; h = .55 * ridge + .30 * (1 - np.abs(noise(Q, 3.4, seed + 1)) * 1.5) + .16 * noise(Q, 7.5, seed + 2); d1, d2 = cells(P, 11, seed + 3, s); crack = np.clip(1 - d2 / .09, 0, 1) ** 1.5; h -= crack * .85
    for _i in range(crat): ce = P[q.integers(len(P))]; R = s * q.uniform(.16, .34); e = np.linalg.norm(P - ce, axis=1) / R; h += np.where(e < 1, -.75 * (1 - e ** 2) , 0) + .34 * np.exp(-((e - 1.06) / .16) ** 2)   # a bowl with a lip
    if strat: h += strat * np.abs(sin(P[:, 1] / s * 17 + noise(Q, .8, seed + 5) * 2.0)) ** .6
    h -= np.median(h); P2 = P + N * (h * amp * s)[:, None]; T = P2[F]; fn_ = np.cross(T[:, 1] - T[:, 0], T[:, 2] - T[:, 0]); fn_ /= np.maximum(np.linalg.norm(fn_, axis=1, keepdims=True), 1e-9); sm = vn(P2, F); sg = np.sign(((P2 - c0) * sm).sum(1).mean()); 
    nn = (np.repeat(fn_[:, None], 3, 1) * .45 + sm[F] * .55) * sg; op = np.clip(.82 + h * .55, .22, 1.0); col[:, 3] = np.clip(col[:, 3] * op * 1.1, 0, 1); col[:, :3] = np.clip(col[:, :3] * (.84 + .26 * np.clip(h + .5, 0, 1.2))[:, None], 0, 1); I = np.arange(len(F) * 3).reshape(-1, 3); g = nn.reshape(-1, 3); g /= np.linalg.norm(g, axis=1, keepdims=True); I = I if sg > 0 else I[:, ::-1]
    G.mesh(new or name, [dict(p=T.reshape(-1, 3), n=g, c=col[F].reshape(-1, 4), u=np.zeros((len(F) * 3, 2)), u2=np.tile([kd, 0.], (len(F) * 3, 1)), i=I, mat='paint')]); print(f'{new or name}: {len(k["i"])} -> {len(F)} triangles', end='; ')
for a in ('rock0', 'rock1'): carve(a + '_0', 1, .075, 7 + ord(a[4]), a + '_9', 6)
carve('cliff_0', 1, .050, 5, 'cliff_9', 7, .35); carve('stone', 1, .06, 9, crat=4)
for i in range(3): carve(f'menhir{i}', 0, .030, 20 + i, crat=5)
carve('rockarch', 0, .030, 31, crat=9, strat=.3); print()
# ---------------------------------------------------------------- 2. greebles
iron, brass, rust = hx('#5a606c'), hx('#d9a648'), hx('#8a5a40'); wood, dark, pale = hx('#a9743f'), hx('#5b3d24'), hx('#c9b08a'); brick, stone_ = hx('#b06a4a'), hx('#b9b2ac')
def bolt(m, x, y, z, r=.028, c=iron): m.lathe([[r * 1.25, 0], [r * 1.15, .3 * r], [r * .8, .9 * r], [0, 1.1 * r]], c, METAL, 6)
def at(m, x, y, z, rx=0.): # move the pen: local place, turned so that up points out of the wall when rx is a quarter
    T = m.T.copy(); R = np.eye(4); R[:3, :3] = [[1, 0, 0], [0, cos(rx), -sin(rx)], [0, sin(rx), cos(rx)]]; R[:3, 3] = [x, y, z]; m.T = T @ R; return T
def bolts(m, pts, r=.028, c=iron):
    for x, y in pts: T = at(m, x, y, .0, TAU / 4); bolt(m, 0, 0, 0, r, c); m.T = T
def ring(m, x, y, z, R, r, c, lay=METAL, seg=12, sq=1.): a = np.linspace(0, TAU, seg + 1); m.tube([[x + cos(t) * R, y + sin(t) * R * sq, z, r] for t in a], c, lay, 5, False)
def lantern(m, w, h, q): m.tube([[0, h * .8, 0, .022], [0, h * .86, .20, .02], [0, h * .80, .34, .018]], iron, METAL, 5); ring(m, 0, h * .70, .12, .09, .012, iron); m.box(0, h * .28, .34, .17, .30, .17, hx('#ffc766') * 1.05, 22, glow=1.); [m.box(x, h * .26, .34 + z, .022, .34, .022, iron, METAL) for x in (-.09, .09) for z in (-.09, .09)]; m.box(0, h * .26 + .34, .34, .25, .05, .25, iron, METAL, taper=.4); m.box(0, h * .24, .34, .22, .03, .22, iron, METAL); m.box(0, h * .74, .012, .10, .22, .024, iron, METAL)
def pipe(m, w, h, q): # a drain with straps and a spout
    m.tube([[0, h, .09, .055], [0, h - .15, .10, .05], [0, .28, .10, .05], [0, .16, .13, .052], [0, .10, .26, .058]], hx('#7f8f92'), METAL, 7, False); [(m.box(0, y, .055, .17, .06, .11, iron, METAL), bolts(m, [(-.07, y + .03), (.07, y + .03)], .02)) for y in np.arange(.5, h - .1, .95)]; m.lathe([[.06, 0], [.10, .10], [.12, .20]], hx('#7f8f92'), METAL, 7, 0, .09) if False else None
def vent(m, w, h, q): W, H = min(w, .62), min(h, .46); m.box(0, 0, .02, W, .05, .06, iron, METAL); m.box(0, H, .02, W, .05, .06, iron, METAL); [m.box(x, 0, .02, .05, H + .05, .06, iron, METAL) for x in (-W / 2, W / 2)]; m.box(0, .02, .004, W, H, .01, np.full(3, .06)); [m.box(0, .08 + i * .075, .03, W - .06, .045, .012, iron * .8, METAL, rx=.6) for i in range(int((H - .06) / .075))]; bolts(m, [(x, y) for x in (-W / 2, W / 2) for y in (.025, H + .025)])
def anchor(m, w, h, q): # the iron cross that holds the beams
    [m.tube([[-.24 * a, h * .5 - .26, .02, .022], [-.05 * a, h * .5, .035, .026], [.24 * a, h * .5 + .26, .02, .022]], iron, METAL, 5) for a in (1, -1)]; T = at(m, 0, h * .5, .02, TAU / 4); bolt(m, 0, 0, 0, .06); m.T = T
def shoe(m, w, h, q): a = np.linspace(-2.3, 2.3, 9) + TAU / 4 * 3; m.tube([[cos(t) * .13, h * .5 + sin(t) * .16, .02, .026] for t in a], iron, METAL, 5); bolts(m, [(cos(t) * .13, h * .5 + sin(t) * .16) for t in a[1::2]], .013, brass)
def shelf(m, w, h, q): W = min(w, 1.0); m.box(0, h * .3, .15, W, .045, .28, wood, WOOD); [m.box(x, h * .3 - .16, .09, .05, .17, .16, dark, WOOD) for x in (-W * .36, W * .36)]; [m.lathe([[.0, 0], [.055 + .02 * (i % 2), .0], [.085, .08], [.06, .17], [.075, .20]], [hx('#c96a4a'), hx('#5a86a8'), hx('#d9b25a'), hx('#7a9a5a')][int(q.integers(4))], -1, 8, -W * .34 + i * W * .22, .15) if False else m.box(-W * .34 + i * W * .22, h * .3 + .045, .15, .12, .14 + .05 * (i % 2), .12, [hx('#c96a4a'), hx('#5a86a8'), hx('#d9b25a'), hx('#7a9a5a')][int(q.integers(4))], -1, taper=.78) for i in range(4)]
def bricks(m, w, h, q): # where the plaster has fallen off
    for r in range(int(min(h, .8) / .115)):
        for i in range(-3, 4):
            x = i * .235 + (.117 if r % 2 else 0); e = (x / .55) ** 2 + ((r * .115 - .35) / .40) ** 2
            if e < 1 - q.random() * .35: m.box(x, .04 + r * .115, .006, .215, .095, .03 + .016 * q.random(), brick * q.uniform(.75, 1.12), -1)
def herbs(m, w, h, q): m.tube([[-.32, h * .82, .05, .018], [.32, h * .82, .05, .018]], dark, WOOD, 5); [(m.tube([[x, h * .82, .05, .012], [x + .01, h * .82 - .14, .06, .02], [x, h * .82 - .36, .07, .075], [x, h * .82 - .46, .07, .01]], c, -1, 6, False)) for x, c in ((-.22, hx('#6f8f3e')), (-.03, hx('#a98ac9')), (.18, hx('#c98a3e')))]
def rope(m, w, h, q): m.box(0, h * .74, .05, .05, .05, .12, dark, WOOD); [ring(m, .02 * k, h * .74 - .22 + .01 * k, .05 + .022 * k, .20 - .02 * k, .024, pale * (.9 + .05 * k), -1, 12, 1.15) for k in range(4)]
def tools(m, w, h, q): m.tube([[-.18, .1, .04, .018], [.16, h * .84, .05, .016]], wood, WOOD, 5); m.box(.17, h * .82, .05, .26, .07, .03, iron, METAL, rz=.24); m.tube([[.20, .1, .05, .018], [-.14, h * .80, .06, .016]], wood, WOOD, 5); [m.box(-.15 + i * .055 - .06, h * .80, .06, .018, .20, .018, iron, METAL, rz=-.25) for i in range(4)]
def logs(m, w, h, q): # split wood against the wall
    W = min(w, 1.5)
    for r in range(int(min(h, 1.0) / .17)):
        for i in range(int(W / .19)): x = -W / 2 + .1 + i * .19 + (.09 if r % 2 else 0); m.tube([[x, .09 + r * .165, .02, .086], [x, .09 + r * .165, .44 + .05 * q.random(), .086]], hx('#e0b98a') * q.uniform(.75, 1.1), BARK if q.random() < .3 else WOOD, 6)
def hatch(m, w, h, q): m.box(0, h * .2, .02, .56, .58, .05, wood * .9, PLANK); [m.box(0, h * .2 + y, .05, .60, .06, .03, iron, METAL) for y in (.10, .42)]; ring(m, .17, h * .2 + .29, .07, .045, .011, iron); bolts(m, [(x, h * .2 + y) for x in (-.24, .24) for y in (.13, .45)], .02)
LIT = []; FLAMES = {}
def torch(m, w, h, q): m.tube([[0, h * .3, .03, .03], [0, h * .42, .18, .034], [0, h * .62, .26, .05]], iron, METAL, 6); m.lathe([[.05, h * .60], [.12, h * .70], [.13, h * .74]], iron, METAL, 8, 0, .27); m.lathe([[.0, h * .70], [.11, h * .735], [.07, h * .77], [0, h * .78]], hx('#3a1d10'), WOOD, 7, 0, .27); LIT.append((m.T @ np.array([0, h * .74, .27, 1.]))[:3].round(3).tolist()); m.box(0, h * .22, .014, .16, .26, .03, iron, METAL); bolts(m, [(-.05, h * .26), (.05, h * .26), (-.05, h * .42), (.05, h * .42)], .018)
def shield(m, w, h, q): c = [hx('#7a3bd0'), hx('#2f5fb0'), hx('#9c2f3f')][int(q.integers(3))]; T = at(m, 0, h * .5, .03, TAU / 4); m.lathe([[.44, 0], [.42, .05], [.30, .09], [.13, .12]], c * .8, -1, 14); m.lathe([[.46, -.01], [.47, .035], [.42, .06]], brass, METAL, 14); m.lathe([[.13, .10], [.12, .15], [.05, .20], [0, .21]], brass, METAL, 10); m.T = T; bolts(m, [(cos(a) * .36, h * .5 + sin(a) * .36) for a in np.arange(8) * TAU / 8], .03, brass)
def blocks(m, w, h, q): # stones that stand proud of the wall
    for i in range(7): x, y = q.uniform(-w * .42, w * .42), q.uniform(.05, h * .86); a, b = q.uniform(.32, .62), q.uniform(.20, .34); m.box(x, y, .0, a, b, .10 + .10 * q.random(), stone_ * q.uniform(.7, 1.05), BRICK, taper=.93)
def plate(m, w, h, q): W, H = min(w, 1.0) * .9, min(h, 1.3) * .9; m.box(0, .04, .015, W, H, .05, iron * .92, METAL); m.box(0, .04 + H * .46, .035, W * 1.04, .09, .05, iron * .7, METAL); bolts(m, [(x * W * .43, .04 + y * H) for x in (-1, 0, 1) for y in (.06, .30, .70, .94)], .04)
def chains(m, w, h, q):
    for x in (-w * .3, w * .3):
        T = at(m, x, h * .94, .03, TAU / 4); bolt(m, 0, 0, 0, .06); m.T = T; n = int(h * .8 / .15)
        for i in range(n): m.tube([[x + (.045 if i % 2 else 0) * cos(t), h * .92 - i * .15 - .07 + .085 * sin(t), .07 + (0 if i % 2 else .045) * cos(t), .014] for t in np.linspace(0, TAU, 7)], iron, METAL, 4, False)
def spout(m, w, h, q): m.box(0, h * .5, .22, .26, .24, .5, stone_ * .9, BRICK, taper=.8); m.box(0, h * .5 + .16, .40, .30, .16, .22, stone_, BRICK); m.tube([[0, h * .5 + .10, .42, .055], [0, h * .5 + .06, .62, .05]], iron, METAL, 7)
def organp(m, w, h, q): # stray pipes of the great organ grown into the wall
    n = max(2, int(min(w, 1.5) / .26))
    for i in range(n): x = (i - (n - 1) / 2) * .26; H = h * (.96 - .13 * abs(i - (n - 1) / 2)); m.tube([[x, 0, .12, .03], [x, .22, .12, .095], [x, H, .12, .095], [x, H + .02, .12, .11]], [brass, hx('#c9ced8')][i % 2], METAL, 8); m.box(x, .30, .205, .10, .10, .03, np.full(3, .05))
    m.box(0, h * .5, .10, n * .27, .08, .24, dark, WOOD); bolts(m, [((i - (n - 1) / 2) * .26 + .13, h * .5 + .04) for i in range(n - 1)], .03, brass)
def valve(m, w, h, q): m.tube([[-w * .46, h * .35, .10, .06], [w * .46, h * .35, .10, .06]], hx('#8f7a5a'), METAL, 8, False); [m.box(x, h * .35 - .09, .08, .09, .18, .16, iron, METAL) for x in (-w * .3, w * .3)]; ring(m, 0, h * .35, .30, .15, .02, rust); m.tube([[0, h * .35, .12, .03], [0, h * .35, .31, .03]], iron, METAL, 6); [m.tube([[0, h * .35, .30, .012], [cos(a) * .15, h * .35 + sin(a) * .15, .30, .012]], rust, METAL, 4, False) for a in (.5, 2.6, 4.7)]; T = at(m, w * .16, h * .35 + .24, .10, TAU / 4); m.lathe([[.11, 0], [.115, .04], [.09, .06], [0, .06]], brass, METAL, 12); m.T = T
def lash(m, w, h, q): [m.tube([[-w * .4, h * .3 + k * .05, .06, .022], [w * .4, h * .3 + k * .05 + .02, .06, .022]], pale * .85, -1, 5) for k in range(4)]
def ivy(m, w, h, q):
    for i in range(26): t = q.random(); m.card(np.array([q.uniform(-w * .42, w * .42) * (1 - t * .5), h * t, .07 + .05 * q.random()]), q.uniform(.26, .46), (0, 1, 3)[i % 3], [0, .25, 1], hx('#6f9a4a') * q.uniform(.7, 1.2) * 1.2)
# what fits where: piece, width, height, lowest and highest foot, how many at most
HOME = [(logs, 1.5, 1.05, -.1, .15, 1), (pipe, .34, 2.1, .0, .8, 2), (lantern, .40, .95, 1.1, 1.9, 1), (shelf, 1.05, .8, .9, 1.6, 1), (tools, .8, 1.2, .5, 1.2, 1), (herbs, .75, .7, 1.2, 2.2, 1), (hatch, .7, .8, .3, 2.6, 1), (rope, .55, .75, .8, 1.8, 1), (vent, .72, .55, 2.0, 6.0, 1), (bricks, 1.25, .85, .2, 2.4, 3), (anchor, .6, .6, 1.2, 5.0, 3), (shoe, .36, .4, 1.6, 2.6, 1), (ivy, 1.0, 1.5, .0, 1.0, 2)]
FORT = [(plate, 1.1, 1.4, .2, 20, 3), (torch, .55, 1.1, 1.8, 3.2, 3), (shield, 1.1, 1.1, 2.4, 6, 2), (organp, 1.6, 2.6, .0, 9, 2), (chains, 1.2, 2.2, 2.5, 14, 2), (valve, 1.7, 1.0, .6, 9, 2), (spout, .6, .8, 5.0, 24, 3), (vent, .8, .6, 1.0, 12, 2), (blocks, 1.8, 1.5, .0, 30, 9), (ivy, 1.4, 2.0, .0, 3, 3)]
ORGAN = [(valve, 1.7, 1.0, .4, 9, 6), (plate, 1.1, 1.4, .2, 12, 6), (vent, .8, .6, .4, 8, 4), (torch, .55, 1.1, 1.4, 4, 4), (blocks, 1.8, 1.5, .0, 20, 8)]
STONE = [(torch, .55, 1.1, 1.4, 2.6, 2), (blocks, 1.8, 1.5, .0, 30, 8), (ivy, 1.2, 1.8, .0, 1.5, 5)]
PLANKS = [(lash, .5, .5, .5, 12, 8), (anchor, .6, .6, .5, 12, 3), (shoe, .36, .4, 1.2, 3, 1), (rope, .55, .75, .6, 4, 2), (lantern, .4, .95, .8, 3, 1), (vent, .72, .55, 1, 9, 1)]
import re, os; WD = {k: [float(a), float(b)] for k, a, b in re.findall(r'"(\w+)": \[([\d.]+), ([\d.]+)', [l for l in open(os.path.dirname(os.path.abspath(__file__)) + '/../game/scripts/places.gd') if 'const WD' in l][0])}   # where the doors are
R = .07
def wall(name, plan, kinds, seed, most=99):
    LIT.clear(); k = K[name]; q = np.random.default_rng(seed); m = M(); tr = k['p'][k['i']]; nn = np.cross(tr[:, 1] - tr[:, 0], tr[:, 2] - tr[:, 0]); nn /= np.maximum(np.linalg.norm(nn, axis=1, keepdims=True), 1e-9); on_ = k['n'][k['i']].mean(1); nn *= np.sign((nn * on_).sum(1) + 1e-9)[:, None]; kd = np.round(k['u2'][k['i'][:, 0], 0]).astype(int); made = []; count = {}; cap = int(np.ceil(most / (2 if name in ("fwall", "fgate") else 3)))
    for side in range(4):
        here = len(made); ry = side * TAU / 4; X = np.array([cos(ry), 0, -sin(ry)]); Z = np.array([sin(ry), 0, cos(ry)]); a = tr @ X; b = tr[:, :, 1]; d = tr @ Z; f = nn @ Z; a0, b0 = a.min() - .1, max(b.min(), -.15); w_, h_ = int((a.max() - a0) / R) + 3, int((b.max() - b0) / R) + 3; dep = np.full((h_, w_), -1e9); who = np.zeros((h_, w_), int) - 1
        for t in range(len(tr)):
            if f[t] < .02 and abs(f[t]) < .02: continue
            u, v = (a[t] - a0) / R, (b[t] - b0) / R; x0, x1, y0, y1 = max(int(u.min()), 0), min(int(u.max()) + 1, w_ - 1), max(int(v.min()), 0), min(int(v.max()) + 1, h_ - 1)
            if x1 < x0 or y1 < y0: continue
            yy, xx = np.mgrid[y0:y1 + 1, x0:x1 + 1]; den = (v[1] - v[2]) * (u[0] - u[2]) + (u[2] - u[1]) * (v[0] - v[2])
            if abs(den) < 1e-9: continue
            l0 = ((v[1] - v[2]) * (xx - u[2]) + (u[2] - u[1]) * (yy - v[2])) / den; l1 = ((v[2] - v[0]) * (xx - u[2]) + (u[0] - u[2]) * (yy - v[2])) / den; l2 = 1 - l0 - l1; ins = (l0 >= -.02) & (l1 >= -.02) & (l2 >= -.02); z = l0 * d[t][0] + l1 * d[t][1] + l2 * d[t][2]; s = (slice(y0, y1 + 1), slice(x0, x1 + 1)); g = ins & (z > dep[s]); dep[s] = np.where(g, z, dep[s]); who[s] = np.where(g, t, who[s])
        good = (who >= 0) & np.isin(kd[who], kinds) & (f[who] > .97)
        if name in WD and side == 0: dx = -WD[name][0] * .16 / 18; yy, xx = np.mgrid[:h_, :w_]; good &= ~((np.abs(a0 + xx * R - dx) < .98) & (b0 + yy * R < 2.75))
        for piece, w, h, lo, hi, n in plan:
            W, H_ = int(np.ceil(w / R)), int(np.ceil(h / R)); C = np.argwhere(good); C = C[(C[:, 0] * R + b0 >= lo) & (C[:, 0] * R + b0 <= hi)]; q.shuffle(C); got = 0; per = max(1, int(np.ceil(n / 2)))
            for y, x in C[:500]:
                if y + H_ >= h_ or x + W >= w_: continue
                s = (slice(y, y + H_), slice(x, x + W)); z = dep[s]
                if not good[s].all() or np.ptp(z) > .05 or count.get(piece, 0) >= n or len(made) >= most or len(made) - here >= cap: continue
                m.T = np.eye(4); m.T[:3, 0], m.T[:3, 1], m.T[:3, 2] = X, [0, 1, 0], Z; m.T[:3, 3] = X * (a0 + (x + W / 2) * R) + np.array([0, b0 + y * R, 0]) + Z * (z.max() + .004); piece(m, w, h, q); good[slice(max(0, y - 2), y + H_ + 2), slice(max(0, x - 2), x + W + 2)] = False; count[piece] = count.get(piece, 0) + 1; made.append(piece.__name__); got += 1
                if got >= per: break
    if LIT: FLAMES[name] = list(LIT)
    if made: print(f'{name}: {len(made)} fittings, {out(name + "_g", m)} triangles ({" ".join(sorted(set(made)))})')
    else: print(name, 'nothing fits', dict(zip(*np.unique(kd, return_counts=True))))
WALLS = (PLASTER, BRICK, FACE, RUIN, WOOD, PLANK, -1, 21)
for i, n in enumerate(sorted(K)):
    s = n.rstrip('0123456789')
    if s in ('home', 'amberh', 'sea', 'frost'): wall(n, HOME, (PLASTER, WOOD, PLANK, FACE), 40 + i, 11)
    elif n in ('fkeep', 'ftower', 'fgate', 'fwall', 'fhouse', 'fstair'): wall(n, FORT, (BRICK, RUIN, FACE), 40 + i, dict(fkeep=34, ftower=12, fgate=20, fwall=12).get(n, 8))
    elif n == 'organ': wall(n, ORGAN, (BRICK, RUIN, FACE), 40 + i, 26)
    elif n in ('mill', 'lighthouse', 'shrine', 'well', 'door_stone', 'arch', 'ruinwall', 'pillar', 'stonewall'): wall(n, STONE, (BRICK, RUIN, FACE, PLASTER, 21, -1), 40 + i, 9)
    elif n in ('watchtower', 'dock', 'bridge', 'cart', 'tradecart'): wall(n, PLANKS, (WOOD, PLANK, BARK, 21), 40 + i, 9)
# ---------------------------------------------------------------- 3. Voronoi fracture
def clip(polys, n, o): # keeps what lies behind the plane n.x = o, and gives back the cut edge
    keep, edge = [], []
    for p, c in polys:
        s = p @ n - o; r = []
        for i in range(len(p)):
            j = (i + 1) % len(p)
            if s[i] <= 0: r.append(p[i])
            if s[i] * s[j] < 0: x = p[i] + (p[j] - p[i]) * s[i] / (s[i] - s[j]); r.append(x); edge.append(x)
        if len(r) > 2: keep.append((np.array(r), c))
    return keep, edge
def shatter(name, n, seed, inside, layer):
    k = K[name]; q = np.random.default_rng(seed); P = k['p']; lo, hi = P.min(0), P.max(0); S = []
    while len(S) < n:
        s = q.uniform(lo * .85, hi * .85)
        if all(np.linalg.norm(s - t) > np.linalg.norm(hi - lo) * .16 for t in S): S.append(s)
    base = [(P[t], np.r_[k['c'][t].mean(0), k['u2'][t[0], 0]]) for t in k['i']]; made = 0; tot = 0
    for i, a in enumerate(S):
        pol = base; caps = []
        for j, b in enumerate(S):
            if i == j: continue
            nn = b - a; o = nn @ (a + b) / 2; pol, e = clip(pol, nn, o); caps = [(clip([(c, col)], nn, o)[0] or [(np.zeros((0, 3)), col)])[0] for c, col in caps if len(c) > 2]
            if len(e) > 2: # the raw face inside: hull of the cut
                e = np.array(e); L = np.linalg.norm(nn); w = nn / L; u = np.cross(w, [.3, 1, .2]); u /= np.linalg.norm(u); v = np.cross(w, u); c2 = e.mean(0); t = np.arctan2((e - c2) @ v, (e - c2) @ u); r = np.linalg.norm(e - c2, axis=1); o2 = []
                for s in range(10): g = np.abs((t - (s / 10 * TAU - np.pi) + np.pi) % TAU - np.pi) < TAU / 20; o2.append(e[g][r[g].argmax()] if g.any() else None)
                o2 = [x for x in o2 if x is not None]
                if len(o2) > 2: caps.append((np.array(o2), np.r_[inside, .8, layer]))
        if len(pol) < 3: continue
        P3, N3, C3, U3 = [], [], [], []; cen = np.vstack([p for p, _ in pol]).mean(0)
        for p, c in pol + caps:
            if len(p) < 3: continue
            w = np.cross(p[1] - p[0], p[2] - p[0]); w = w if np.linalg.norm(w) > 1e-9 else np.cross(p[1] - p[0], p[-1] - p[0]); w /= np.linalg.norm(w) + 1e-9; w = w if (p.mean(0) - cen) @ w >= 0 else -w
            for t in range(1, len(p) - 1): f3 = np.array([p[0], p[t], p[t + 1]]); f3 = f3 if np.cross(f3[1] - f3[0], f3[2] - f3[0]) @ w >= 0 else f3[[0, 2, 1]]; P3.append(f3 - cen); N3.append(np.tile(w, (3, 1))); C3.append(np.tile(c[:4], (3, 1))); U3.append(np.tile([c[4], 0], (3, 1)))
        P3 = np.vstack(P3); G.mesh(f'{name}_s{made}', [dict(p=P3, n=np.vstack(N3), c=np.vstack(C3), u=np.zeros((len(P3), 2)), u2=np.vstack(U3), i=np.arange(len(P3)), mat='paint')], translation=[float(x) for x in cen]); made += 1; tot += len(P3) // 3
    print(f'{name}: {made} chunks, {tot} triangles', end='; ')
for n, k, ins, lay in (('crate', 11, hx('#d9b07a') / 1.275, WOOD), ('barrel', 12, hx('#cfa066') / 1.275, WOOD), ('pot', 11, hx('#c9704a') / 1.275, -1), ('saltpot', 11, hx('#dfe8f0') / 1.275, -1), ('pumpkin', 9, hx('#ffb23c') / 1.275, -1), ('stone', 9, hx('#cfc8c2') / 1.275, FACE), ('coconut', 4, hx('#fff6e8') / 1.275, -1), ('crystal_0', 9, hx('#d8c8ff') / 1.275, ICE), ('rock0_0', 12, hx('#c9c0b8') / 1.275, FACE)): shatter(n, k, len(n) * 7 + k, ins, lay)
json.dump(FLAMES, open(D + '/torches.json', 'w')); print(FLAMES.keys()); G.save(D + '/detail.glb'); import os; print(os.path.getsize(D + '/detail.glb') // 1024, 'KB')

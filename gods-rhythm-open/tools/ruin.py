"""What storms leave and what earthquakes open. ruin.py <things folder> -> things/ruin.glb, things/rift.json
  for each house: name_r its ruin, name_f its bare timber frame, name_s0.. the pieces it flies apart into; wood to carry, a scroll, the mouth of a cave, and three caves (in_rift0..2)"""
import sys; D = sys.argv[1]; _d = open(__file__.replace('ruin.py', 'detail.py')).read(); a, b = _d.split('# ---------------------------------------------------------------- 1. displacement'); c = b.split('# ---------------------------------------------------------------- 2. greebles')
exec(a.replace("__file__.replace('detail.py', 'kit.py')", repr(__file__.replace('ruin.py', 'kit.py')))); exec(c[0].split("for a in ('rock0'")[0]); _g = c[1].split('# what fits where')[0]; exec('iron' + _g.split('\niron', 1)[1]); _f = _d.split('# ---------------------------------------------------------------- 3. Voronoi fracture')[1].split("for n, k, ins, lay in")[0]; exec(_f)
HOUSES = [f'{p}{i}' for p, n in (('home', 5), ('amberh', 3), ('sea', 3), ('frost', 3)) for i in range(n)]; TIMBER = (11, 12); CRYS = 29; LIT = 22
_mesh = G.mesh
def weld(name, prims, **k): # the same corner is written once
    for x in prims:
        A = np.hstack([np.round(np.asarray(x['p'], 'f8'), 4), np.round(np.asarray(x['n'], 'f8'), 2), np.round(np.asarray(x['c'], 'f8'), 3), np.round(np.asarray(x['u'], 'f8'), 4), np.round(np.asarray(x['u2'], 'f8'), 4)]); U_, ix = np.unique(A, axis=0, return_inverse=True); x.update(p=U_[:, :3], n=U_[:, 3:6], c=U_[:, 6:10], u=U_[:, 10:12], u2=U_[:, 12:14], i=ix.ravel()[np.asarray(x['i']).ravel()])
    return _mesh(name, prims, **k)
G.mesh = weld
def solid(k, keep=None): I = k['i'] if keep is None else k['i'][keep]; return [(k['p'][t], np.r_[k['c'][t].mean(0), k['u2'][t[0], 0]]) for t in I]
def tris(pol, cen=0.):
    P, N, C, U = [], [], [], []
    for p, c in pol:
        w = np.cross(p[1] - p[0], p[2] - p[0]); w = w / (np.linalg.norm(w) + 1e-9)
        for t in range(1, len(p) - 1): P.append(np.array([p[0], p[t], p[t + 1]]) - cen); N.append(np.tile(w, (3, 1))); C.append(np.tile(c[:4], (3, 1))); U.append(np.tile([c[4], 0], (3, 1)))
    P = np.vstack(P); return dict(p=P, n=np.vstack(N), c=np.vstack(C), u=np.zeros((len(P), 2)), u2=np.vstack(U), i=np.arange(len(P)), mat='paint')
wood_, dark_ = hx('#b98a55'), hx('#6b4a2e')
def rubble(m, q, w, d, n):
    for i in range(n):
        x, z = q.uniform(-w, w), q.uniform(-d, d); L = q.uniform(.7, 2.4)
        if i % 3 == 0: m.tube([[x - L / 2, .10 + .25 * q.random(), z, .08], [x + L / 2, .12 + .7 * q.random(), z + q.uniform(-.8, .8), .07]], dark_ * q.uniform(.8, 1.2), WOOD, 5)
        elif i % 3 == 1: m.box(x, .03 + .10 * q.random(), z, L, .05, .22, wood_ * q.uniform(.7, 1.1), PLANK, ry=q.uniform(0, 3), rx=q.uniform(-.12, .12), rz=q.uniform(-.15, .15))
        else: m.rock((q.uniform(.14, .34),) * 3, hx('#c9c2ba') * q.uniform(.8, 1.1), FACE, int(q.integers(999)), 1, .3, at=(x, 0, z))
tot = 0
for hi_, n in enumerate(HOUSES):
    k = K[n]; q = np.random.default_rng(90 + hi_); kd = np.round(k['u2'][k['i'][:, 0], 0]).astype(int); P = k['p']; lo, hi = P.min(0), P.max(0); base = solid(k); out_ = []
    # the ruin: walls broken off at every height, no roof
    G_ = 7; X, Z = np.linspace(lo[0] - .01, hi[0] + .01, G_ + 1), np.linspace(lo[2] - .01, hi[2] + .01, G_ + 1)
    for i in range(G_):
        s = clip(clip(base, np.array([1., 0, 0]), X[i + 1])[0], np.array([-1., 0, 0]), -X[i])[0]
        for j in range(G_):
            c0 = clip(clip(s, np.array([0, 0, 1.]), Z[j + 1])[0], np.array([0, 0, -1.]), -Z[j])[0]
            if not c0: continue
            nn = np.array([q.uniform(-.35, .35), 1., q.uniform(-.35, .35)]); m0 = np.array([(X[i] + X[i + 1]) / 2, 0, (Z[j] + Z[j + 1]) / 2]); h = q.choice([.25, .6, 1.1, 1.7, 2.3], p=[.22, .28, .25, .17, .08]); out_ += clip(c0, nn, h + nn @ m0)[0]
    m = M(); rubble(m, q, (hi[0] - lo[0]) * .42, (hi[2] - lo[2]) * .42, 26); r = M.prims(m); [x.update(c=paint(np.asarray(x['c']), x['n'], x['p'])) for x in r]; t = tris([(p, c) for p, c in out_ if len(p) > 2]); t['c'][:, :3] *= .82; G.mesh(n + '_r', [t] + r); a1 = len(t['p']) // 3
    # the frame: only its timbers, and what it stands on
    keep = np.isin(kd, TIMBER) | (P[k['i']][:, :, 1].max(1) < .55); T3 = P[k['i']]; ar = np.linalg.norm(np.cross(T3[:, 1] - T3[:, 0], T3[:, 2] - T3[:, 0]), axis=1) / 2; ny = np.abs(np.cross(T3[:, 1] - T3[:, 0], T3[:, 2] - T3[:, 0])[:, 1]) / np.maximum(ar * 2, 1e-9); keep &= ~((ar > .28) & (T3[:, :, 1].mean(1) > 2.5) & (ny > .25)); f = tris(solid(k, keep)); f['c'][:, :3] = np.where(np.isin(f['u2'][:, :1], TIMBER), hx('#d8a868')[None] / 1.275 * (.80 + .35 * f['c'][:, :1]), f['c'][:, :3]); m = M(); W2, D2, H2 = hi[0] + .55, hi[2] + .55, 3.0
    for x in (-W2, W2): # a scaffold round it
        for z in (-D2, 0, D2): m.tube([[x, -.6, z, .06], [x, H2 + .7, z, .055]], wood_, WOOD, 5)
        m.box(x, H2 * .55, 0, .62, .05, D2 * 2, wood_ * .95, PLANK)
    [m.tube([[-W2, y, z, .05], [W2, y, z, .05]], wood_ * .9, WOOD, 5) for z in (-D2, D2) for y in (H2 * .55, H2)]; m.box(W2 + .8, 0, .6, 1.5, .12, .9, wood_, PLANK); [m.box(W2 + .8, .12 + i * .07, .6, 1.4, .06, .8 - i * .12, wood_ * (1 - .04 * i), PLANK) for i in range(4)]; r = M.prims(m); [x.update(c=paint(np.asarray(x['c']), x['n'], x['p'])) for x in r]; G.mesh(n + '_f', [f] + r); tot += a1 + len(f['p']) // 3
print(len(HOUSES), 'ruins and frames', tot, 'triangles')
for p in ('home0', 'amberh0', 'sea0', 'frost0'):
    k = K[p]; big = dict(k); area = np.linalg.norm(np.cross(k['p'][k['i'][:, 1]] - k['p'][k['i'][:, 0]], k['p'][k['i'][:, 2]] - k['p'][k['i'][:, 0]]), axis=1); big['i'] = k['i'][(area > np.percentile(area, 55)) & (k['p'][k['i']][:, :, 1].mean(1) > .0)]; used_ = np.unique(big['i']); re_ = np.zeros(len(k['p']), int); re_[used_] = np.arange(len(used_)); big.update(p=np.maximum(k['p'][used_], [-9, -.1, -9]), n=k['n'][used_], c=k['c'][used_], u2=k['u2'][used_], i=re_[big['i']]); K[p + 'x'] = big; shatter(p + 'x', 13, 5, wood_ / 1.275, WOOD)
print()
# ---------------------------------------------------------------- things to carry and to find
m = M(); q = np.random.default_rng(2)
for i, (y, z) in enumerate(((.13, -.15), (.13, .15), (.36, 0))): m.tube([[-.62, y, z, .125], [0, y + .01, z, .135], [.62, y, z, .12]], hx('#b98a62'), BARK, 8, False); [m.lathe([[.125, 0], [0, .005]], hx('#ecca98'), WOOD, 8) if False else m.tube([[s * .60, y, z, .118], [s * .64, y, z, .10]], hx('#f0cf9c'), WOOD, 8) for s in (-1, 1)]
[m.tube([[x + .02, .02, -.30, .018], [x, .40, -.20, .018], [x, .52, 0, .018], [x, .40, .20, .018], [x + .02, .02, .30, .018]], hx('#c9a56a'), -1, 5) for x in (-.3, .3)]; out('woodlog', m)
m = M(); par = hx('#f2dfb0'); m.box(0, .02, 0, .62, .012, .40, par, -1); [m.tube([[x, .035, -.24, .040], [x, .035, .24, .040]], par * .92, -1, 8) for x in (-.33, .33)]; [m.tube([[x, .035, z, .022], [x, .035, z * 1.14, .030]], brass, METAL, 6) for x in (-.33, .33) for z in (-.25, .25)]
for i in range(5): m.box(-.02 + .02 * (i % 2), .034, -.13 + i * .065, .40 - .06 * (i % 3), .004, .018, hx('#7a4a2a'), -1)
[m.box(-.17 + i * .115, .036, .145, .05, .004, .05, hx(c), LIT, glow=1.) for i, c in enumerate(('#e8453c', '#ffc23c', '#3f8cff', '#4fd06a'))]; out('scroll', m)
# the mouth of a cave: leaning slabs, a cracked lintel, light in the cracks, and dark behind
m = M(); rk = hx('#b7b0b4'); m.box(-1.45, -1., 0, .9, 4.1, 1.5, rk, FACE, rz=-.10, taper=.8); m.box(1.45, -1., 0, .95, 4.2, 1.5, rk * .95, FACE, rz=.09, taper=.8); m.box(0, 2.75, 0, 3.6, .85, 1.7, rk * 1.05, FACE, rz=.05); [m.rock((s_, s_ * 1.1, s_), rk * q.uniform(.85, 1.1), FACE, i, 2, .3, at=(x, y, z)) for i, (x, y, z, s_) in enumerate(((-2.3, -.5, .3, 1.1), (2.4, -.5, .1, 1.25), (-1.5, 2.9, -.3, .9), (1.3, 3.1, -.4, 1.0), (.1, 3.3, -.5, 1.1), (-2.6, 1.0, -.6, 1.2), (2.7, 1.2, -.7, 1.3)))]
m.box(0, -1., -.35, 2.5, 3.9, .1, np.full(3, .012))
out('riftdoor', m)
m = M() # columns the ground pushed up
for i in range(9): a_ = i * 2.4; r_ = .5 + .32 * i ** .5 * 1.2; x, z = cos(a_) * r_ * 1.4, sin(a_) * r_ * 1.4; h_ = 3.8 - .32 * i + q.uniform(-.4, .4); m.lathe([[.62, -2.], [.60, h_ - .1], [.52, h_], [0, h_]], hx('#8e8894') * q.uniform(.85, 1.15), FACE, 6, x, z, flat=True)
for i, c in enumerate(('#7ff0e0', '#c59bff')): m.tube([[.9 - i * 1.7, .2, 1.1, .16], [1.1 - i * 2.0, 1.5 - .4 * i, 1.35, .10], [1.2 - i * 2.2, 2.0 - .5 * i, 1.45, .01]], hx(c), CRYS, 6, False)
out('basalt', m)
m = M(); q = np.random.default_rng(8)
for i in range(8): aa = i * .9; h_ = q.uniform(.7, 2.3); m.tube([[cos(aa) * .3, -.3, sin(aa) * .3, .17], [cos(aa) * (.3 + h_ * .22), h_ * .72, sin(aa) * (.3 + h_ * .22), .14], [cos(aa) * (.3 + h_ * .34), h_, sin(aa) * (.3 + h_ * .34), .01]], hx(('#7ff0e0', '#5aa8ff', '#b9a0ff')[i % 3]) * q.uniform(.75, 1.05), CRYS, 6, False)
out('riftcrystal', m)
# ---------------------------------------------------------------- three caves
SX, SY, SZ = 15., 6.2, 7.6; J = {}
def stack(m, q, x, z, w, h, d, col): # a step of old blocks: no two alike, none quite straight, its top one worn slab with a broken edge
    top = .17; y = 0.; n = max(1, round((h - top) / .42)); hh = (h - top) / n
    for r in range(n):
        for side in (0, 1):
            k = 3 if side == 0 and r % 2 == 0 else 2; c = np.cumsum(np.r_[0, q.dirichlet(np.ones(k) * 9)]) * (w if side == 0 else d)
            for i in range(k):
                l = c[i + 1] - c[i]; j = q.uniform(-.035, .035); cc = col * q.uniform(.82, 1.16)
                if side == 0: m.box(x - w / 2 + c[i] + l / 2, y, z + d / 2 - .22 + j, l - .018, hh - .014, .44, cc, FACE, taper=q.uniform(.94, .985), ry=q.uniform(-.03, .03))
                else: [m.box(x + g * (w / 2 - .20) + j, y, z - d / 2 + c[i] + l / 2 - .2, .40, hh - .014, l - .018, cc * q.uniform(.93, 1.07), FACE, taper=q.uniform(.94, .985), ry=q.uniform(-.03, .03)) for g in (-1, 1)]
        y += hh
    m.box(x, 0, z - .06, w - .16, h - .05, d - .12, col * .45, FACE); c = np.cumsum(np.r_[0, q.dirichlet(np.ones(2) * 14)]) * w
    for i in range(2): l = c[i + 1] - c[i]; m.box(x - w / 2 + c[i] + l / 2, h - top, z + q.uniform(-.01, .03), l - .012, top, d + .06, col * q.uniform(1.0, 1.2), FACE, taper=q.uniform(.965, .985), ry=q.uniform(-.012, .012))
    [m.rock((q.uniform(.06, .15),) * 3, col * q.uniform(.8, 1.1), FACE, int(q.integers(999)), 1, .3, at=(x + q.uniform(-w, w) * .5, 0, z + d / 2 + q.uniform(.02, .25))) for _ in range(4)]
def shell(m, seed, col):
    def sheet(o, u, v, nu, nv, n, amp, lay, tint, edge=.0):
        s, t = np.meshgrid(np.linspace(0, 1, nu + 1), np.linspace(0, 1, nv + 1)); P = o + s.ravel()[:, None] * u + t.ravel()[:, None] * v; e = np.clip(np.minimum(np.minimum(s, 1 - s), np.minimum(t, 1 - t)).ravel() / .12, 0, 1); h = noise(P, .55, seed) * .55 + noise(P, 1.3, seed + 1) * .3 + (1 - np.abs(noise(P, 2.6, seed + 2))) * .22; d = amp * (h - edge) * (.35 + .65 * e); d = np.maximum(d, -.05); P = P + d[:, None] * n
        I = [[a_, a_ + 1, a_ + nu + 2, a_, a_ + nu + 2, a_ + nu + 1] for y in range(nv) for a_ in range(y * (nu + 1), y * (nu + 1) + nu)]; F = np.array(I).reshape(-1, 3); T = P[F]; w = np.cross(T[:, 1] - T[:, 0], T[:, 2] - T[:, 0]); sg = np.sign((w @ n))[:, None]; w = w * sg / np.maximum(np.linalg.norm(w, axis=1, keepdims=True), 1e-9); N = np.zeros_like(P); [np.add.at(N, F[:, i_], w) for i_ in range(3)]; N /= np.maximum(np.linalg.norm(N, axis=1, keepdims=True), 1e-9); nn_ = np.repeat(w[:, None], 3, 1) * .4 + N[F] * .6; m.put(T.reshape(-1, 3), nn_.reshape(-1, 3), tint, lay, np.arange(len(F) * 3))
    x, y, z = SX / 2, SY, SZ / 2; e = lambda *a_: np.array(a_, 'f8')
    sheet(e(-x, 0, -z), e(SX, 0, 0), e(0, 0, SZ), 30, 16, e(0, 1, 0), .05, FACE, col * .8); sheet(e(-x, y, -z), e(SX, 0, 0), e(0, 0, SZ), 30, 16, e(0, -1, 0), 1.3, FACE, col * .7)
    sheet(e(-x, 0, -z), e(SX, 0, 0), e(0, y, 0), 34, 14, e(0, 0, 1), .75, FACE, col); sheet(e(-x, 0, z), e(SX, 0, 0), e(0, y, 0), 34, 14, e(0, 0, -1), .55, FACE, col); sheet(e(x, 0, -z), e(0, 0, SZ), e(0, y, 0), 18, 14, e(-1, 0, 0), .7, FACE, col); sheet(e(-x, 0, -z), e(0, 0, SZ), e(0, y, 0), 18, 14, e(1, 0, 0), .40, FACE, col)
for v, (seed, col, c1, c2, nm) in enumerate(((11, hx('#9c98b0'), '#7ff0e0', '#5aa8ff', 'A Hall of the First Singers'), (23, hx('#a89890'), '#ffb45a', '#ff7a5a', 'A Hearth under the Hills'), (37, hx('#90a0a0'), '#c59bff', '#ff9bd8', 'A Garden of Crystal'))):
    m = M(); q = np.random.default_rng(seed); shell(m, seed, col); a1, a2 = hx(c1), hx(c2)
    CR = []   # the crystals themselves are models of their own (relics.glb), put there by the game
    for (x, z, s_) in ((-4.6, -2.9, 1.2), (-1.4, -3.1, .9), (1.6, 3.0, .8), (6.7, 2.4, 1.4), (6.6, -2.8, 1.1), (-6.4, 2.8, .8), (3.9, 3.1, .7)):
        CR.append([x, 0, z, float(q.random() * TAU), s_ * .92, *np.asarray((a1, a2)[len(CR) % 2]).round(3).tolist()]); [m.rock((.16 * q.uniform(.6, 1.5),) * 3, col * q.uniform(.85, 1.1), FACE, int(q.integers(999)), 1, .3, at=(x + q.uniform(-.9, .9) * s_, 0, z + q.uniform(-.5, .5) * s_)) for _ in range(6)]
    for i in range(9): x, z = q.uniform(-6, 6.5), q.uniform(-2.8, 2.8); L = q.uniform(.5, 1.5); m.tube([[x, SY - .3, z, .22], [x, SY - .7 - L * .5, z, .10], [x, SY - .9 - L, z, .01]], col * .85, FACE, 7, False)
    # still water in a bowl of stone, with a rim to step over
    [m.rock((.34, .20, .30), col * q.uniform(.9, 1.15), FACE, seed * 3 + i, 1, .25, at=(-3.2 + cos(i * TAU / 13) * 1.55, 0, -.9 + sin(i * TAU / 13) * 1.05), sink=.45) for i in range(13)]; P_ = [[-3.2 + cos(t) * 1.45, .07, -.9 + sin(t) * .95] for t in np.linspace(0, TAU, 25)]; [m.tri([-3.2, .07, -.9], P_[i], P_[i + 1], a1 * .10 + .01, CRYS) for i in range(24)]
    # the table of the scroll, steps to a ledge, the painted notes, a throne for the one who sleeps here
    m.lathe([[.55, 0], [.50, .12], [.26, .20], [.22, .78], [.42, .92], [.46, 1.0], [0, 1.0]], col * 1.15, FACE, 8, 2.1, -.7, flat=True); [m.lathe([[.47, .985], [.50, 1.0], [.47, 1.015]], brass, METAL, 16, 2.1, -.7)]
    for i, (x, h, w) in enumerate(((3.2, .62, 1.0), (4.15, 1.24, 1.0), (5.1, 1.86, 1.1))): stack(m, q, x, -2.75, w, h, 1.5, col)
    stack(m, q, 6.35, -2.6, 1.6, 2.45, 1.9, col); m.box(5.6, 0, .55, 1.9, .28, 2.0, col * 1.1, FACE); m.box(5.7, .28, .55, 1.4, .22, 1.5, col * 1.15, FACE); m.box(5.86, .5, .62, .74, .66, .86, col * 1.2, FACE, taper=.94)
    # the way out: an arch with daylight in it
    m.box(-7.05, 0, -.62, .7, 2.6, .45, col * 1.1, FACE, taper=.9); m.box(-7.05, 0, 1.42, .7, 2.6, .45, col * 1.1, FACE, taper=.9); m.box(-7.05, 2.5, .4, .8, .5, 2.7, col * 1.15, FACE); m.box(-7.32, 0, .4, .06, 2.5, 1.7, hx('#fff0cf'), LIT, glow=1.)
    P2 = M.prims(m); [x_.update(c=paint(np.asarray(x_['c']), x_['n'], x_['p'])) for x_ in P2]; G.mesh(f'in_rift{v}', P2); print(f'in_rift{v}', sum(len(x_['i']) for x_ in P2) // (1 if P2[0]['i'].ndim > 1 else 3), 'triangles', end='; ')
    L = lambda x, y, z, c, e, r: [x, y, z, *(np.asarray(c) * e).round(3).tolist(), r]
    J[f'rift{v}'] = dict(n=nm, size=[SX, SY, SZ], door=[-SX / 2, 0, .4], out=[-1, 0], lights=[L(-6.2, 1.6, .4, [1, .9, .7], 1.2, 5), L(-3.2, 1.4, -.9, a1, 1.6, 6), L(2.1, 2.2, -.4, [1, .85, .55], 1.5, 6), L(6.2, 2.2, 1.6, a2, 1.5, 7), L(5.4, 3.8, -2.0, a1, 1.2, 6), L(-.2, 3.4, -1.6, [.8, .8, 1], .9, 8)], crystals=CR, medals=[[-.9 + i * 1.0, 3.0, -3.0, .40, i] for i in range(4)], chests=[[6.35, 2.45, -2.5, dict(gems=20)]], pots=[[-5.4, 0, 2.4], [-4.7, 0, 2.7], [.2, 0, 2.6]], crates=[], flames=[], ladders=[], scroll=[2.1, 1.02, -.7], singer=[5.6, .5, .55])
print(); json.dump(J, open(D + '/rift.json', 'w')); G.save(D + '/ruin.glb'); import os; print(os.path.getsize(D + '/ruin.glb') // 1024, 'KB')

"""The Helix, the instrument Asa plays: helix.py <things folder> -> helix.glb. x to his left, y up, z away from him; metres.
   uv2.x says what it is: 0 gold, 1 wood, 2 crystal, 3 enamel, 4 leather, 5 glowing bead, 6 dark steel. uv2.y runs 0..1 along the strand. Colours in the vertices."""
import sys, numpy as np
from glb import Glb
TAU = 2 * np.pi; un = lambda v: v / np.maximum(np.linalg.norm(v, axis=-1, keepdims=True), 1e-12); V = lambda *a: np.array(a, float)
class M:
    def __init__(s): s.p, s.n, s.i, s.c, s.k, s.u = [], [], [], [], [], []; s.o = 0
    def add(s, p, i, kind, col=(1, 1, 1), flat=False, u=None, along=0.):
        p = np.asarray(p, float); i = np.asarray(i, int).reshape(-1, 3); u = np.zeros((len(p), 2)) if u is None else np.asarray(u, float)
        if flat: q = i.ravel(); p = p[q]; u = u[q]; i = np.arange(len(q)).reshape(-1, 3)
        f = np.cross(p[i[:, 1]] - p[i[:, 0]], p[i[:, 2]] - p[i[:, 0]]); n = np.zeros_like(p)
        if flat: n = np.repeat(un(f), 3, 0)
        else:
            _, g = np.unique(p.round(7), axis=0, return_inverse=True); g = g.ravel(); m = np.zeros((g.max() + 1, 3))
            for a in range(3): np.add.at(m, g[i[:, a]], f)
            n = un(m[g])
        s.p.append(p); s.n.append(n); s.i.append(i + s.o); s.c.append(np.tile([*col, 1.], (len(p), 1))); s.k.append(np.c_[np.full(len(p), float(kind)), np.full(len(p), float(along))]); s.u.append(u); s.o += len(p); return s
    def prim(s, sx=1): p, n, i = np.vstack(s.p), np.vstack(s.n), np.vstack(s.i); return dict(p=p * [sx, 1, 1], n=n * [sx, 1, 1], i=i if sx > 0 else i[:, ::-1], c=np.vstack(s.c), u=np.vstack(s.u), u2=np.vstack(s.k), mat='helix')
    def rings(s, R, kind, col=(1, 1, 1), cap=True, along=0.): # R: rows of closed rings, wound so that the outside is outside
        R = np.asarray(R, float); a, b = R.shape[:2]; R = np.concatenate([R, R[:, :1]], 1); L = np.r_[0, np.cumsum(np.linalg.norm(np.diff(R.mean(1), axis=0), axis=1))]; ang = np.r_[0, np.cumsum(np.linalg.norm(np.diff(R[a // 2], axis=0), axis=1))]
        u = np.stack(np.broadcast_arrays(L[:, None], ang[None]), -1).reshape(-1, 2); q = np.arange(a * (b + 1)).reshape(a, b + 1); i = np.concatenate([np.stack([q[:-1, :-1], q[1:, :-1], q[1:, 1:]], -1).reshape(-1, 3), np.stack([q[:-1, :-1], q[1:, 1:], q[:-1, 1:]], -1).reshape(-1, 3)]); s.add(R.reshape(-1, 3), i, kind, col, u=u, along=along)
        if cap:
            for r, fl in ((R[0], 1), (R[-1], 0)): p = np.vstack([r[:-1], r[:-1].mean(0)]); t = [[len(p) - 1, k, (k + 1) % b] if not fl else [len(p) - 1, (k + 1) % b, k] for k in range(b)]; s.add(p, t, kind, col, along=along)
        return s
    def tube(s, path, r, kind=0, col=(1, 1, 1), seg=12, cap=True, along=0., flat=1.):
        P = np.asarray(path, float); r = np.broadcast_to(np.asarray(r, float), (len(P),)); T = un(np.gradient(P, axis=0)); x = un(np.cross(T[0], V(.31, .2, .93) if abs(T[0] @ un(V(.31, .2, .93))) < .9 else V(1, 0, 0))); R = []
        for p, t, q in zip(P, T, r): x = un(x - t * (x @ t)); y = np.cross(t, x); a = np.arange(seg) * TAU / seg; R.append(p + q * (np.cos(a)[:, None] * x + flat * np.sin(a)[:, None] * y))
        return s.rings(R, kind, col, cap, along)
    def turn(s, prof, kind=0, col=(1, 1, 1), at=(0, 0, 0), axis='y', seg=40, flute=0, deep=0.): # prof: (radius, height) bottom to top
        a = -np.arange(seg) * TAU / seg; R = []
        for r, h in prof: q = r * (1 - deep * (.5 - .5 * np.cos(a * flute))) if flute else np.full(seg, r); p = np.c_[q * np.cos(a), np.full(seg, h), q * np.sin(a)]; R.append(p)
        R = np.array(R); R = R[..., [1, 0, 2]] * [1, -1, 1] if axis == 'x' else R[..., [0, 2, 1]] * [1, -1, 1] if axis == 'z' else R; R = R + V(*at)
        return s.rings(R, kind, col, True)
    def ball(s, c, r, kind=0, col=(1, 1, 1), seg=14, along=0., sq=(1, 1, 1)): t = np.linspace(0, np.pi, seg // 2 + 1); t[0] = .04; t[-1] = np.pi - .04; a = -np.arange(seg) * TAU / seg; return s.rings([V(*c) + r * np.array(sq) * np.c_[np.sin(q) * np.cos(a), np.full(seg, -np.cos(q)), np.sin(q) * np.sin(a)] for q in t], kind, col, True, along)
    def ring(s, c, R, r, axis='y', kind=0, col=(1, 1, 1), n=48, seg=10, twist=0): # a band; twist makes a rope of it
        t = np.arange(n + 1) * TAU / n; ex = dict(y=(V(1, 0, 0), V(0, 0, 1), V(0, 1, 0)), x=(V(0, 1, 0), V(0, 0, 1), V(1, 0, 0)), z=(V(1, 0, 0), V(0, 1, 0), V(0, 0, 1)))[axis]; R = np.broadcast_to(np.asarray(R, float), (2,)); rows = []
        for q in t: d = np.cos(q) * ex[0] * R[0] + np.sin(q) * ex[1] * R[1]; e = un(np.cos(q) * ex[0] + np.sin(q) * ex[1]); a = -np.arange(seg) * TAU / seg * (1 if axis != 'y' else -1); k = r * (1 + (.28 * np.cos(2 * (a + q * twist)) if twist else 0)); rows.append(V(*c) + d + (k * np.cos(a))[:, None] * e + (k * np.sin(a))[:, None] * ex[2])
        rows = np.array(rows); f = np.cross(rows[1, 0] - rows[0, 0], rows[0, 1] - rows[0, 0]); out = rows[0, 0] - rows[0].mean(0); return s.rings(rows if f @ out < 0 else rows[:, ::-1], kind, col, False)
    def slab(s, c, h, r, kind=0, col=(1, 1, 1), n=7, m=4): # a box with round edges: half sizes h, edge r
        h = np.array(h, float); r = min(r, *h) * .999; a = np.concatenate([np.linspace(k, k + 1, n) * TAU / 4 for k in range(4)]); cx = np.repeat([1, -1, -1, 1], n) * (h[0] - r); cz = np.repeat([1, 1, -1, -1], n) * (h[2] - r); b = np.r_[np.linspace(-1, 0, m) * TAU / 4, np.linspace(0, 1, m) * TAU / 4]; y0 = np.repeat([-1, 1], m) * (h[1] - r); R = [V(*c) + np.c_[cx + r * np.cos(q) * np.cos(a), np.full(len(a), y + r * np.sin(q)), cz + r * np.cos(q) * np.sin(a)][::-1] for q, y in zip(b, y0)]; return s.rings(R, kind, col)
    def gem(s, c, r, axis=(0, 0, 1), kind=2, col=(1, 1, 1), n=8, deep=.7): # a cut stone, table outwards
        d = un(V(*axis)); x = un(np.cross(d, V(.2, .9, .1))); y = np.cross(d, x); rg = lambda q, h, o: [V(*c) + d * h * r + r * q * (np.cos(a) * x + np.sin(a) * y) for a in (np.arange(n) + o) * TAU / n]; P = np.array(rg(.55, .42, 0) + rg(.86, .24, .5) + rg(1, 0, 0) + [V(*c) - d * r * deep, V(*c) + d * r * .42]); I = []
        for k in range(n): k1 = (k + 1) % n; A, B, C = 0, n, 2 * n; I += [[3 * n + 1, k, k1], [k, B + k, k1], [B + k, B + k1, k1], [B + k, C + k, C + k1], [B + k, C + k1, B + k1], [C + k, 3 * n, C + k1]]
        return s.add(P, I, kind, col, flat=True)
def curve(P, n): # a smooth line through points
    P = np.array(P, float); Q = np.vstack([2 * P[0] - P[1], P, 2 * P[-1] - P[-2]]); o = []
    for t in np.linspace(0, len(P) - 1 - 1e-9, n): k = int(t); f = t - k; a, b, c, d = Q[k:k + 4]; o.append(.5 * (2 * b + (c - a) * f + (2 * a - 5 * b + 4 * c - d) * f * f + (3 * b - a - 3 * c + d) * f ** 3))
    return np.array(o)
RED, YEL, BLU, GRN = (1, .26, .25), (1, .80, .24), (.26, .56, 1), (.32, .88, .42); PAIR = [(RED, YEL), (GRN, BLU), (YEL, RED), (BLU, GRN)]; GOLD = (1, 1, 1); G = Glb(); LO, HI = -.044, .086
# ---- the heart: two gold strands turning round each other, every rung a pair
S = M(); H = HI - LO; TURNS = 2.25; RS = .0150; ys = np.linspace(LO + .003, HI - .003, 132)
for sd in (0, .40): a = (ys - LO) / H * TURNS * TAU + sd * TAU; S.tube(np.c_[RS * np.cos(a), ys, RS * np.sin(a)], .00165 + .0002 * np.sin((ys - LO) * 900), 0, GOLD, 10, along=.5)
for k in range(17):
    y = LO + .006 + k * (H - .012) / 16; a = (y - LO) / H * TURNS * TAU; p, q = RS * V(np.cos(a), 0, np.sin(a)), RS * V(np.cos(a + .40 * TAU), 0, np.sin(a + .40 * TAU)); m = (p + q) / 2; o = V(0, y, 0); c1, c2 = PAIR[k % 4]; al = k / 16
    S.tube([o + p, o + p * .93 + m * .07, o + p * .10 + m * .90], [.0012, .0016, .0016], 5, c1, 10, along=al); S.tube([o + q, o + q * .93 + m * .07, o + q * .10 + m * .90], [.0012, .0016, .0016], 5, c2, 10, along=al)
    S.ball(o + p, .0031, 5, c1, 14, al); S.ball(o + q, .0031, 5, c2, 14, al); S.ball(o + m, .0017, 0, GOLD, 8)
S.tube([V(0, LO, 0), V(0, HI, 0)], .0007, 6, (.6, .6, .65), 8)
# ---- what holds it: a lyre of gold round the heart, caps like the ones on his life in the corner of the picture
C = M()
def cap(y, up): # a turned cap
    f = 1 if up else -1; pr = [(.0070, -.001), (.0205, -.001), (.0218, .0004), (.0218, .0020), (.0196, .0032), (.0170, .0040), (.0176, .0056), (.0160, .0072), (.0115, .0088), (.0074, .0112), (.0056, .0138), (.0060, .0150), (.0078, .0162), (.0078, .0176), (.0056, .0190), (.0030, .0200)]; pr = [(r, y + f * h) for r, h in pr]; C.turn(pr if up else pr[::-1], 0, GOLD, seg=56); C.ring((0, y + f * .0036, 0), .0186, .0011, 'y', twist=22, n=132, seg=8)
    for k in range(12): a = (k + .5) * TAU / 12; C.ball((.0205 * np.cos(a), y + f * .0042, .0205 * np.sin(a)), .00125, 0, GOLD, 8)
    for k in range(6): a = k * TAU / 6 + TAU / 4; C.gem((.0160 * np.cos(a), y + f * .0070, .0160 * np.sin(a)), .0021, (np.cos(a), .55 * f, np.sin(a)), 2, [RED, YEL, BLU, GRN, (.8, .5, 1), (.9, .95, 1)][k], 6)
cap(HI, True); cap(LO, False); C.gem((0, HI + .0235, 0), .0072, (0, 1, 0), 2, (.72, .93, 1), 8, 1.1); C.ring((0, HI + .0225, 0), .0066, .0010, 'y', n=36, seg=8)
for k in range(4): a = (k + .5) * TAU / 4; C.tube(curve([(.0052 * np.cos(a), HI + .0165, .0052 * np.sin(a)), (.0082 * np.cos(a), HI + .0205, .0082 * np.sin(a)), (.0058 * np.cos(a), HI + .0262, .0058 * np.sin(a))], 9), np.linspace(.0011, .0005, 9), 0, GOLD, 7)
C.gem((0, LO - .0250, 0), .0066, (0, -1, 0), 2, (.72, .93, 1), 8, 1.0); C.ring((0, LO - .0232, 0), .0061, .0010, 'y', n=36, seg=8)
for sx in (-1, 1): # the two arms of the lyre, scrolls at their ends
    C.tube(curve([(sx * .0190, LO + .002, 0), (sx * .0275, LO + .016, 0), (sx * .0315, -.006, 0), (sx * .0330, .012, 0), (sx * .0300, .036, 0), (sx * .0232, .058, 0), (sx * .0236, .074, 0), (sx * .0186, HI, 0)], 46), .0027 + .0010 * np.sin(np.linspace(0, np.pi, 46)), 0, GOLD, 14, flat=.8)
    t = np.linspace(0, 1, 40); a = t * TAU * 1.55; r = .0072 * (1 - t * .80); cx, cy = sx * .0305, .0660; C.tube(np.c_[cx - sx * r * np.cos(a), cy + r * np.sin(a) - .004, 0 * a], .0019 - .0011 * t, 0, GOLD, 9); C.ball((cx - sx * .0011, cy - .004, 0), .0019, 2, BLU if sx > 0 else RED, 10)
    r = .0058 * (1 - t * .8); cx, cy = sx * .0318, LO + .0085; C.tube(np.c_[cx - sx * r * np.cos(a), cy - r * np.sin(a), 0 * a], .0016 - .0009 * t, 0, GOLD, 8)
for a in (TAU * .25, TAU * .75): C.tube(curve([(0, LO, .019 * np.sin(a)), (0, LO + .03, .0238 * np.sin(a)), (0, .021, .0250 * np.sin(a)), (0, HI - .03, .0238 * np.sin(a)), (0, HI, .019 * np.sin(a))], 30), .0011, 0, GOLD, 8) if a > 3 else None
for y in (-.0095, .0105): C.ring((0, y, 0), .0262, .0013, 'y', n=72, seg=8); C.ring((0, y + .0022, 0), .0258, .0007, 'y', n=72, seg=6)
for k in range(16): a = k * TAU / 16; C.ball((.0262 * np.cos(a), .0005, .0262 * np.sin(a)), .0012, 0, GOLD, 8); C.tube([(.0262 * np.cos(a), -.0095, .0262 * np.sin(a)), (.0262 * np.cos(a), .0105, .0262 * np.sin(a))], .0006, 0, GOLD, 6)
# ---- a wing: hinge, the house of two keys, the rest for the thumb, the grip. made for his right hand (x < 0), the other is its mirror
W = M(); W.turn([(.0022, -.013), (.0052, -.0128), (.0058, -.0118), (.0058, .0118), (.0052, .0128), (.0022, .013)], 0, GOLD, (-.0355, .0005, 0), seg=28); [W.ring((-.0355, y, 0), .0059, .0007, 'y', n=28, seg=6) for y in (-.0065, .0005, .0075)]; [W.ball((-.0355, y, 0), .0034, 0, GOLD, 12) for y in (-.0135, .0145)]
W.slab((-.0650, .0025, .0005), (.0276, .0125, .0165), .0030, 0, GOLD); W.slab((-.0650, .0148, .0005), (.0262, .0012, .0154), .0011, 0, GOLD, 6, 3); W.slab((-.0650, -.0104, .0005), (.0284, .0014, .0176), .0013, 0, GOLD, 6, 3)
for x in (-.0520, -.0780): # the frame of the key, and the plate its letter sits on
    for z, h in ((-.0135, (.0122, .0012, .0011)), (.0145, (.0122, .0012, .0011))): W.slab((x, .0166, z), h, .0010, 0, GOLD, 4, 3)
    for dx in (-.0119, .0119): W.slab((x + dx, .0166, .0005), (.0009, .0012, .0150), .0008, 0, GOLD, 4, 3)
for x in (-.0650, -.0393, -.0907): [W.ball((x, y, .0170), .0009, 0, GOLD, 8) for y in (-.006, .0025, .011)]
xs = np.linspace(-.091, -.1505, 40); s_ = (xs + .091) / -.0595; ry = np.interp(s_, [0, .08, .2, .5, .8, 1], [.0120, .0102, .0098, .0106, .0100, .0088]); rz = np.interp(s_, [0, .08, .2, .5, .8, 1], [.0150, .0132, .0130, .0142, .0134, .0112]); cy = .0017 - .001 * s_
def oval(x, a, b, y, n=44): t = np.arange(n) * TAU / n; return np.c_[np.full(n, x), y + a * np.sin(t), b * np.cos(t)][::-1]
W.rings([oval(*q) for q in zip(xs, ry, rz, cy)], 1, (.42, .20, .10))
for x in (-.0935, -.0965, -.1150, -.1180, -.1405, -.1435): k = np.interp(-x, -xs, np.arange(40)); a, b, y = [np.interp(k, np.arange(40), q) for q in (ry, rz, cy)]; W.ring((x, y, 0), (a + .0002, b + .0002), .0010, 'x', n=64, seg=8, twist=18 if x in (-.0965, -.1150, -.1435) else 0)
for k in range(9): a = k * TAU / 9 + .3; W.gem((-.1165, .0010 + .0103 * np.sin(a), .0139 * np.cos(a)), .0014, (0, np.sin(a), np.cos(a)), 2, (.95, .97, 1), 6)
W.turn([(r_, -h_) for r_, h_ in ((.0040, .1585), (.0088, .1575), (.0104, .1555), (.0104, .1535), (.0092, .1520), (.0122, .1505), (.0126, .1490), (.0112, .1475))], 0, GOLD, (0, .0007, 0), 'x', 36); W.gem((-.1590, .0007, 0), .0068, (-1, 0, 0), 2, (1, .35, .75), 8, .5); W.ring((-.1583, .0007, 0), .0070, .0010, 'x', n=32, seg=8, twist=9)
for z in (-1, 1): t = np.linspace(0, 1, 26); a = t * TAU * 1.3; r = .0064 * (1 - .78 * t); W.tube(np.c_[-.0925 - r * np.sin(a) - .001, -.0165 + r * np.cos(a) + .0055, np.full(26, z * .0105)], .0014 - .0007 * t, 0, GOLD, 8)
W.tube(curve([(-.0600, -.0085, -.0120), (-.0640, -.0098, -.0250), (-.0665, -.0070, -.0360), (-.0670, .0000, -.0440)], 20), np.r_[np.linspace(.0026, .0034, 14), np.linspace(.0034, .0020, 6)], 0, GOLD, 12); W.ball((-.0670, .0012, -.0450), .0036, 0, GOLD, 14)
# ---- the plate its letter sits on, enamel in a gold frame; its middle is the origin
PL = M(); e, f = .0113, .0117; PL.slab((0, 0, 0), (e + .0003, f + .0003, .0012), .0011, 3, (.55, .58, .75)); q = [(-e, -f), (e, -f), (e, f), (-e, f)]
for k in range(4): a_, b_ = q[k], q[(k + 1) % 4]; PL.tube([(*a_, .0010), (*b_, .0010)], .0009, 0, GOLD, 8); PL.ball((*a_, .0012), .0016, 0, GOLD, 10)
# ---- one key of cut crystal, its foot at y 0, the finger on it at .0210
K = M(); w, d = .0104, .0128; lv = [(w * .96, d * .96, -.0060), (w, d, .0), (w, d, .0150), (w * .84, d * .86, .0196), (w * .60, d * .66, .0210)]; o = []
for a, b, y in lv: c = .22 * a; o.append([(a - c, y, b), (a, y, b - c), (a, y, -b + c), (a - c, y, -b), (-a + c, y, -b), (-a, y, -b + c), (-a, y, b - c), (-a + c, y, b)])
o = np.array(o); q = np.arange(o.shape[0] * 8).reshape(-1, 8); I = []
for r in range(len(lv) - 1):
    for k in range(8): k1 = (k + 1) % 8; I += [[q[r, k], q[r, k1], q[r + 1, k1]], [q[r, k], q[r + 1, k1], q[r + 1, k]]]
K.add(np.vstack([o.reshape(-1, 3), [(0, .0210, 0)]]), I + [[40, q[-1, k], q[-1, (k + 1) % 8]] for k in range(8)], 2, (1, 1, 1), True); K.slab((0, .0005, 0), (w * 1.05, .0011, d * 1.04), .0009, 0, GOLD, 4, 3)
# ---- the band on his right wrist: y along the arm to the hand, the medal looks to z. everything he owns lives in it
B = M(); R0 = .0385; B.rings([[(r * np.cos(a), y, r * np.sin(a)) for a in -np.arange(64) * TAU / 64] for r, y in ((R0 - .002, -.027), (R0 + .0004, -.0265), (R0 + .0012, -.022), (R0 + .0014, 0), (R0 + .0012, .022), (R0 + .0004, .0265), (R0 - .002, .027))], 4, (.16, .10, .09), False)
for y, tw in ((-.0262, 26), (-.0222, 0), (-.0098, 0), (.0098, 0), (.0222, 0), (.0262, 26)): B.ring((0, y, 0), R0 + .0016, .0016 if tw else .0010, 'y', n=150 if tw else 72, seg=8, twist=tw)
for k in range(22): # runes of gold in the leather between the rims
    a = k * TAU / 22; d, e = V(np.cos(a), 0, np.sin(a)), V(-np.sin(a), 0, np.cos(a))
    for sg in (-1, 1): c = d * (R0 + .0016) + V(0, sg * .0160, 0); q = [c - e * .0030, c + V(0, .0030, 0) + e * .0004, c + e * .0030, c - V(0, .0030, 0) - e * .0004, c - e * .0030]; B.tube(q, .00050, 0, GOLD, 5); B.ball(c, .0009, 5, [RED, YEL, BLU, GRN][k % 4], 6, .1 * (k % 10))
B.turn([(.0250, .0375), (.0250, .0405), (.0238, .0432), (.0212, .0440), (.0206, .0432), (.0170, .0432), (.0164, .0446), (.0140, .0452), (.0128, .0440), (.0128, .0415)], 0, GOLD, axis='z', seg=60); B.ring((0, 0, .0420), .0246, .0012, 'z', n=120, seg=8, twist=20); B.turn([(.0129, .0405), (.0129, .0412)], 6, (.05, .06, .12), axis='z', seg=32)
ITEM = [(.35, .95, 1), (.45, 1, .40), (1, .86, .35), (.30, .60, 1), (.80, .50, 1)]
for k in range(5): a = TAU * (.25 - k / 5); c = V(.0188 * np.cos(a), .0188 * np.sin(a), .0436); B.gem(c, .0027, (0, 0, 1), 2, ITEM[k], 6); B.k[-1][:, 1] = (k + 1) / 10; B.ring(c, .0027, .0006, 'z', n=20, seg=6)
for k in range(5): a = TAU * (.25 - (k + .5) / 5); B.ball((.0188 * np.cos(a), .0188 * np.sin(a), .0437), .0011, 0, GOLD, 8)
for sx in (-1, 1): t = np.linspace(0, 1, 24); B.tube(curve([(sx * .0235, .0, .0405), (sx * .0300, .0062, .0330), (sx * .0372, .0040, .0180), (sx * .0400, .0, .0060)], 20), np.linspace(.0022, .0010, 20), 0, GOLD, 9); B.tube(curve([(sx * .0235, .0, .0405), (sx * .0300, -.0062, .0330), (sx * .0372, -.0040, .0180), (sx * .0400, .0, .0060)], 20), np.linspace(.0022, .0010, 20), 0, GOLD, 9)
def gear(teeth, r, h, gems): # a ring that turns when something comes out
    g = M(); n = teeth * 8; a = -np.arange(n) * TAU / n; q = np.clip(np.cos(a * teeth) * 2.2, -1, 1); rr = r + .0008 * q; g.rings([np.c_[k * np.cos(a), np.full(n, y), k * np.sin(a)] for k, y in ((rr * 0 + r - .0022, -h), (rr - .0004, -h), (rr, -h * .7), (rr, h * .7), (rr - .0004, h), (rr * 0 + r - .0022, h))], 0, GOLD, False)
    for k in range(gems): b = k * TAU / gems; g.gem((np.cos(b) * (r + .0010), 0, np.sin(b) * (r + .0010)), .0016, (np.cos(b), 0, np.sin(b)), 2, [RED, YEL, BLU, GRN][k % 4], 6)
    return g
R1, R2 = gear(26, R0 + .0030, .0036, 0), gear(20, R0 + .0032, .0036, 20); HG = M(); HG.gem((0, 0, .0420), .0118, (0, 0, 1), 2, (.72, .95, 1), 12, .25)
PT = M(); n = 9; o = [] # a leaf of the iris: hinge at the origin, closed it lies to -y over the stone
for i in range(n): t = i / (n - 1); w_ = .0066 * np.sin(np.pi * (.22 + .78 * t) ** 1.0) ** .8 + .0002; y = -.0118 * t; z = .0010 + .0024 * np.sin(np.pi * t * .8); o.append([(-w_, y, z), (-w_ * .5, y, z + .0009), (0, y, z + .0014), (w_ * .5, y, z + .0009), (w_, y, z), (w_ * .5, y, z - .0002), (0, y, z + .0002), (-w_ * .5, y, z - .0002)])
PT.rings(o, 0, GOLD); PT.tube([(-.0050, 0, .0006), (.0050, 0, .0006)], .0009, 0, GOLD, 8); PT.ball((0, -.0060, .0044), .0010, 2, (.75, .95, 1), 8)
for n, m, sx in (('strand', S, 1), ('core', C, 1), ('wingR', W, 1), ('wingL', W, -1), ('key', K, 1), ('plate', PL, 1), ('band', B, 1), ('gear1', R1, 1), ('gear2', R2, 1), ('heart', HG, 1), ('petal', PT, 1)):
    p = m.prim(sx); f = np.cross(p['p'][p['i'][:, 1]] - p['p'][p['i'][:, 0]], p['p'][p['i'][:, 2]] - p['p'][p['i'][:, 0]]); bad = ((f * p['n'][p['i'][:, 0]]).sum(1) < 0).mean(); print(n, len(p['i']), 'triangles', p['p'].min(0).round(4), p['p'].max(0).round(4), f'turned {bad:.3f}'); G.mesh(n, [p])
G.save(sys.argv[1] + '/helix.glb')

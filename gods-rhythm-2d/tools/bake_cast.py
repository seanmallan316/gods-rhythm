#!/usr/bin/env python3
"""Packs the sculpted cast (rigged .glb files) for the browser.
usage: bake_cast.py <folder with NAME_rig.glb / NAME.glb> <Asa.fbx for the staff> <game/assets>   (needs bpy numpy opencv)
Everybody is scaled to 1.37 units tall and re-weighted to the game's own 20 bones (see game/js/rig.js).
cast.bin: u32 length, JSON, vertices (32 bytes: pos i16x3, part u8, pad, normal i8x3, pad, bones u8x4, weights u8x4, uv u16x2, cloth u8x4, soft nodes u8x4: nearest, second, blend, looseness), u16 indices."""
import bpy, sys, json, struct, cv2, numpy as np
SRC, STAFF, OUT = sys.argv[-3:]; TOP = 1.37
MAP = dict(Hips=0, Spine02=1, Spine01=2, Spine=2, neck=3, Head=4, head_end=4, headfront=4, LeftShoulder=2, RightShoulder=2, LeftArm=5, LeftForeArm=6, LeftHand=7, RightArm=8, RightForeArm=9, RightHand=10, LeftUpLeg=11, LeftLeg=12, LeftFoot=13, LeftToeBase=13, RightUpLeg=14, RightLeg=15, RightFoot=16, RightToeBase=16)
JN = dict(hips='Hips', spine='Spine02', chest='Spine01', neck='neck', head='Head', shL='LeftArm', elL='LeftForeArm', wrL='LeftHand', shR='RightArm', elR='RightForeArm', wrR='RightHand', thL='LeftUpLeg', knL='LeftLeg', anL='LeftFoot', thR='RightUpLeg', knR='RightLeg', anR='RightFoot')
# name: triangles, bigger head, height in game pixels
WHO = dict(asa=(99999, 1.10, 40), pip=(99999, 1.0, 30), marigold=(99999, 1.08, 42), teodor=(99999, 1.1, 44), captain=(99999, 1.12, 48), tamsin=(99999, 1.12, 47), wick=(99999, 1.12, 48), oyo=(99999, 1, 39), elder=(99999, 1, 98), spirit=(99999, 1.05, 60), maestro=(99999, 1.05, 80), warden=(16000, 1, 95), sentry=(12000, 1, 61), husk=(13000, 1, 49), wisp=(12000, 1, 38))
sm = lambda a, b, x: (lambda t: t * t * (3 - 2 * t))(np.clip((x - a) / (b - a), 0, 1))
DT = np.dtype([('p', '<i2', 3), ('k', 'u1'), ('z', 'u1'), ('n', 'i1', 3), ('y', 'i1'), ('b', 'u1', 4), ('w', 'u1', 4), ('u', '<u2', 2), ('c', 'u1', 4), ('d', 'u1', 4)]); T512 = np.zeros((2048, 2048, 3), 'u1'); HD, VB, IB = {}, b'', b''; slot = 0
def tex(im, size, uvt):
    # paint the unused gaps between texture islands with their nearest colour, so nothing speckles
    px = np.array(im.pixels[:], 'f4').reshape(im.size[1], im.size[0], 4)[::-1, :, :3]; H, W = px.shape[:2]; m = np.zeros((H, W), 'u1'); pts = np.round(np.stack([uvt[..., 0] % 1.0001 * W, (1 - uvt[..., 1] % 1.0001) * H], -1) * 16).astype('i4')
    for a in pts: cv2.fillConvexPoly(m, a, 1, shift=4)
    m = cv2.erode(m, np.ones((3, 3), 'u1')); _, lb = cv2.distanceTransformWithLabels(1 - m, cv2.DIST_L2, 5, labelType=cv2.DIST_LABEL_PIXEL); ys, xs = np.where(m > 0); at = np.zeros((lb.max() + 1, 2), 'i4'); at[lb[ys, xs]] = np.stack([ys, xs], 1); k = at[lb]; px = px[k[..., 0], k[..., 1]]
    l = px @ [.3, .55, .15]; px = np.clip(l[..., None] + (px - l[..., None]) * 1.12, 0, 1) ** .82; q = cv2.resize(px, (size, size), interpolation=cv2.INTER_AREA); b = cv2.GaussianBlur(q, (0, 0), 1.2)
    return (np.clip(q + (q - b) * .45, 0, 1) * 255).round().astype('u1')[..., ::-1]
def pack(p, k, n, W, uv, cl, nd=0):
    o = np.argsort(-W, 1)[:, :4]; ww = np.take_along_axis(W, o, 1); ww = ww / np.maximum(1e-9, ww.sum(1, keepdims=True)); q = np.round(ww * 255).astype(int); q[:, 0] += 255 - q.sum(1); a = np.zeros(len(p), DT); a['p'] = np.round(np.clip(p, -1.99, 1.99) * 16384); a['k'] = k; a['n'] = np.round(n / np.maximum(1e-6, np.linalg.norm(n, axis=1, keepdims=True)) * 127); a['b'] = o; a['w'] = q; a['u'] = np.round(np.clip(uv, 0, 1) * 65535); a['c'] = cl; a['d'] = nd; return a
# how freely each one's hair and clothes move, and a face map in head-height units taken from their portraits:
# centre x, y, half-width of the portrait frame; right eye, left eye (pixels of 460), eye radii, iris radius; mouth x, y, half-width; iris and lid colours; eye style
SOFT = dict(asa=(.8, 0), pip=(1, .8), marigold=(1, 1), teodor=(.5, 1), captain=(.55, 1), tamsin=(.5, .9), wick=(1, .9), oyo=(.15, .8), elder=(1, 1), spirit=(1, 1.2), maestro=(.9, 1.2), warden=(0, .5), sentry=(.5, 1.3), husk=(.7, 1))
FACE = dict(asa=(.0059, 1.2110, .105, (143, 173), (315, 173), (34, 16), 14.5, (234, 321, 50), (.36, .50, .58), (.80, .60, .48), 0), pip=(.003, 1.1578, .105, (139, 161), (311, 161), (37, 25), 17, (228, 318, 74), (.33, .52, .30), (.97, .70, .54), 0), marigold=(-.003, 1.1755, .105, (158, 85), (328, 68), (31, 17), 14, (247, 218, 72), (.42, .25, .13), (.93, .66, .52), 0), teodor=(-.0089, 1.2376, .105, (157, 138), (287, 134), (22, 9), 8, (230, 265, 52), (.42, .50, .54), (.76, .58, .48), 0), captain=(-.0059, 1.2287, .105, (142, 117), (243, 108), (21, 8), 7.5, (205, 223, 48), (.30, .42, .52), (.84, .60, .45), 0), tamsin=(0, 1.2258, .105, (215, 51), (356, 44), (27, 9), 8, (300, 160, 70), (.24, .14, .08), (.60, .40, .30), 0), wick=(-.003, 1.2317, .105, (172, 148), (306, 148), (36, 32), 18, (230, 303, 48), (.22, .34, .48), (.97, .71, .54), 0),
  oyo=(-.0118, 1.0425, .2, (115, 130), (377, 130), (44, 44), 29, (248, 243, 120), (.52, .28, .09), (.60, .70, .84), 0), elder=(.0089, 1.2015, .105, (180, 75), (305, 75), (22, 12), 11, (225, 190, 60), (.45, 1., 1.), (.22, .48, .72), 1), spirit=(-.003, 1.214, .105, (186, 215), (298, 212), (24, 11), 10, (240, 307, 30), (.45, .68, .92), (.90, .76, .65), 0), maestro=(-.0118, 1.2895, .105, (190, 241), (285, 241), (22, 9), 8.5, (240, 343, 40), (.58, .40, .82), (.66, .59, .61), 0), husk=(.0132, .9978, .2, (84, 167), (285, 167), (42, 42), 13, (183, 280, 40), (1., .72, .30), (.60, .56, .54), 2), wisp=(0, 1.09, .34, (168, 188), (292, 188), (25, 25), 9, (230, 262, 1), (1., .72, .30), (.66, .64, .66), 2))
def face(n):
    c = FACE.get(n)
    if not c: return None
    k = c[2] * 2 / 460; X = lambda x: c[0] + (x - 230) * k; Y = lambda y: c[1] - (y - 230) * k; return dict(R=[X(c[3][0]), Y(c[3][1])], L=[X(c[4][0]), Y(c[4][1])], r=[c[5][0] * k, c[5][1] * k], i=c[6] * k, m=[X(c[7][0]), Y(c[7][1]), c[7][2] * k], c=c[8], s=c[9], k=c[10])
def seg(p, a, b): d = b - a; u = np.clip(((p - a) @ d) / max(1e-9, d @ d), 0, 1); return np.linalg.norm(p - a - u[:, None] * d, axis=1)
def loosen(name, p, n, W, t, J, big):
    """0..1: how much of each point is free to swing. Things that stand off the limb inside them (hair, skirts, scarves, sleeves) are loose."""
    fh, fc = SOFT[name]; y, z, x = p[:, 1], p[:, 2], p[:, 0]; hd = W[:, [4, 17]].sum(1); L = np.zeros(len(p)); c = J['head'] + [0, .10 * big, .0]
    if fh: d = np.linalg.norm((p - c) * [1, .85, 1], axis=1); g = hd > .5; md = np.median(d[g]); front = (z - c[2] > .035) & (np.abs(x - c[0]) < .085 * big) & (y < c[1] + .055 * big); hair = sm(.80, 1.45, d / md) * ~front; 
    if fh and name == 'spirit': hair = hair * ~((d > .15) & (y > J['head'][1] + .02) & (z < 0))
    if fh: L = np.maximum(L, hair * hd * fh)
    low = sm(J['hips'][1] + .03, J['hips'][1] - .26, y); legs = np.minimum(np.minimum(seg(p, J['thL'], J['knL']), seg(p, J['thR'], J['knR'])), np.minimum(seg(p, J['knL'], J['anL']), seg(p, J['knR'], J['anR']))); lw = W[:, [0, 11, 12, 14, 15]].sum(1) * (W[:, [13, 16]].sum(1) < .3); g = (W[:, [11, 12, 14, 15]].sum(1) > .6); ml = np.percentile(legs[g], 40) if g.any() else .08; L = np.maximum(L, sm(1.12, 2.0, legs / ml) * low * lw * fc)
    if name not in ('warden',):
        tor = seg(p, J['hips'], J['neck']); tw = W[:, [0, 1, 2, 3]].sum(1); g = tw > .7; mt = np.median(tor[g]); up = 1. if name != 'maestro' else (y < J['shL'][1] - .03) * 1.; L = np.maximum(L, sm(1.35, 2.3, tor / mt) * tw * .55 * fc * up)
        for a, b, w in (('shL', 'elL', 5), ('elL', 'wrL', 6), ('shR', 'elR', 8), ('elR', 'wrR', 9)): d = seg(p, J[a], J[b]); g = W[:, w] > .6; L = np.maximum(L, sm(1.35, 2.4, d / (np.median(d[g]) if g.any() else .05)) * W[:, w] * .7 * fc)
    key = np.round(p * 4000).astype('i8'); _, gi = np.unique(key, axis=0, return_inverse=True); gi = gi.ravel(); ng = gi.max() + 1; e = np.concatenate([gi[t[:, [0, 1]]], gi[t[:, [1, 2]]], gi[t[:, [2, 0]]]]); A = np.zeros(ng); np.maximum.at(A, gi, L); dg = np.maximum(1, np.bincount(e[:, 0], minlength=ng) + np.bincount(e[:, 1], minlength=ng))
    for _ in range(8): A = .5 * A + .5 * (np.bincount(e[:, 0], A[e[:, 1]], ng) + np.bincount(e[:, 1], A[e[:, 0]], ng)) / dg
    return np.clip(A[gi] * 1.1 - .04, 0, 1)
def nodes(p, W, L, K=28):
    """spread K swinging points over the loose parts; every loose vertex follows its two nearest"""
    ix = np.where(L > .06)[0]
    if len(ix) < K * 2: return np.zeros((len(p), 4), 'u1'), []
    q = p[ix]; w = L[ix]; ch = [int(np.argmax(w))]; d = np.linalg.norm(q - q[ch[0]], axis=1)
    for _ in range(K - 1): j = int(np.argmax(d * (.35 + w))); ch.append(j); d = np.minimum(d, np.linalg.norm(q - q[j], axis=1))
    C_ = q[ch].copy()
    for _ in range(6): a = np.argmin(np.linalg.norm(q[:, None] - C_[None], axis=2), 1); C_ = np.stack([np.average(q[a == k], 0, w[a == k] + .01) if (a == k).any() else C_[k] for k in range(K)])
    D = np.linalg.norm(p[:, None] - C_[None], axis=2); o = np.argsort(D, 1)[:, :2]; d0, d1 = np.take_along_axis(D, o, 1).T; out = np.zeros((len(p), 4), 'u1'); out[:, 0] = o[:, 0]; out[:, 1] = o[:, 1]; out[:, 2] = np.round(np.clip(d0 ** 2 / np.maximum(1e-9, d0 ** 2 + d1 ** 2), 0, .5) * 255); out[:, 3] = np.round(L * 255); N = []
    for k in range(K): g = a == k; wm = np.average(W[ix][g], 0, w[g] + .01) if g.any() else W[ix][0]; b = np.argsort(-wm)[:4]; N.append([[round(float(v), 4) for v in C_[k]], [int(v) for v in b], [round(float(v), 3) for v in wm[b] / wm[b].sum()], round(float(w[g].mean()) if g.any() else 0, 3)])
    return out, N
def cast(o, d, P, T):
    """distance along d from o to the furthest triangle it passes through"""
    a, b, c = P[T[:, 0]], P[T[:, 1]], P[T[:, 2]]; e1, e2 = b - a, c - a; h = np.cross(d, e2); det = (e1 * h).sum(1); ok = np.abs(det) > 1e-12; f = np.where(ok, 1 / np.where(ok, det, 1), 0); q0 = o - a; u = f * (q0 * h).sum(1); q = np.cross(q0, e1); v = f * (q @ d); t = f * (e2 * q).sum(1); g = ok & (u >= -1e-6) & (v >= -1e-6) & (u + v <= 1 + 1e-6) & (t > 0); return t[g].max() if g.any() else None
def wardrobe(p, n, W, t, J):
    """Asa's clothes as separate pieces. Returns extra skinned meshes and the rest shapes of the two that are real cloth."""
    tor = W[:, [0, 1, 2, 3, 11, 14]].sum(1) > .55; TT = t[tor[t].all(1)]; near = lambda q: W[np.argmin(np.linalg.norm(p - q, axis=1) + 9 * ~tor)]; ex = []; hx, hz = J['hips'][0], J['hips'][2]
    def tube(C_, A, B_, ra, rb, part, wf, seg=10, close=True, uvs=(1, 1), fold=0):
        m = len(C_); P_, N_, U = [], [], []
        for i in range(m):
            for k in range(seg + 1): f = k / seg * 2 * np.pi; o = A[i] * np.cos(f) * ra + B_[i] * np.sin(f) * rb; o = o * (1 + fold * np.sin(i / m * 2 * np.pi * 7 + np.sin(f) * 2.2) * .5 + fold * .5 * np.sin(i / m * 2 * np.pi * 13 + f * 2)); P_.append(C_[i] + o); N_.append(A[i] * np.cos(f) / ra + B_[i] * np.sin(f) / rb); U.append((i / (m - 1) * uvs[0], k / seg * uvs[1]))
        T_ = [q for i in range(m - 1) for k in range(seg) for q in ((i * (seg + 1) + k, (i + 1) * (seg + 1) + k, i * (seg + 1) + k + 1), (i * (seg + 1) + k + 1, (i + 1) * (seg + 1) + k, (i + 1) * (seg + 1) + k + 1))]; P_ = np.array(P_); T_ = np.array(T_); N_ = np.zeros_like(P_); fn = np.cross(P_[T_[:, 1]] - P_[T_[:, 0]], P_[T_[:, 2]] - P_[T_[:, 0]]); [np.add.at(N_, T_[:, z], fn) for z in range(3)]
        for i in range(m): a = i * (seg + 1); q = N_[a] + N_[a + seg]; N_[a] = N_[a + seg] = q
        if close: q = N_[:seg + 1] + N_[-(seg + 1):]; N_[:seg + 1] = q; N_[-(seg + 1):] = q
        out = (N_ * (P_ - np.repeat(C_, seg + 1, 0))).sum(1).mean(); N_ *= np.sign(out); T_ = T_ if out > 0 else T_[:, ::-1]; ex.append((P_, np.full(len(P_), part), N_, np.stack([wf(q) for q in P_]), np.array(U), T_))
    # chest strap: a loop on a slanted plane, laid on whatever it touches
    for u in (np.array([.60, -.80, 0]), np.array([-.60, -.80, 0])):
        c = np.array([J['chest'][0] - u[0] * .02, J['chest'][1] + .005, J['chest'][2]]); C_, A, B_ = [], [], []; wd = np.array([u[1], -u[0], 0])
        for f in np.linspace(0, 2 * np.pi, 45): d = u * np.cos(f) + np.array([0, 0, 1.]) * np.sin(f); L = cast(c, d, p, TT); C_.append(c + d * ((L or .12) + .006)); A.append(wd)
        C_ = np.array(C_); C_[-1] = C_[0]; C_ = np.stack([np.convolve(np.r_[C_[-4:-1, z], C_[:, z], C_[1:4, z]], [.12, .2, .36, .2, .12], 'same')[3:-3] for z in range(3)], 1); D_ = C_ - c; D_ /= np.linalg.norm(D_, axis=1, keepdims=True); tube(C_, np.array(A), D_, .0165, .0050, 21, near, 8, True, (26, 1))
    # scarf: a soft folded ring that rests on the shoulders
    top = lambda x, z: (lambda L: 1.6 - L if L else J['neck'][1])(cast(np.array([x, 1.6, z]), np.array([0, -1., 0]), p, t[(W[:, [0, 1, 2]].sum(1) > .5)[t].all(1)])); nk = J['neck']
    top2 = lambda x, z: (lambda q: max(q) if q else nk[1])([1.12 - L for L in [first(np.array([x, 1.12, z]), p, TT)] if L])
    def first(o, P, T): a, b, c = P[T[:, 0]], P[T[:, 1]], P[T[:, 2]]; d = np.array([0, -1., 0]); e1, e2 = b - a, c - a; h = np.cross(d, e2); det = (e1 * h).sum(1); ok = np.abs(det) > 1e-12; f = np.where(ok, 1 / np.where(ok, det, 1), 0); q0 = o - a; u = f * (q0 * h).sum(1); q = np.cross(q0, e1); v = f * (q @ d); t_ = f * (e2 * q).sum(1); g = ok & (u >= 0) & (v >= 0) & (u + v <= 1) & (t_ > 0); return t_[g].min() if g.any() else None
    for lay, (rx, rz, dy, ra, rb, drop) in enumerate([(.092, .074, .012, .034, .026, .055), (.112, .088, -.002, .036, .024, .090)]):
        C_, A, B_ = [], [], []
        for f in np.linspace(0, 2 * np.pi, 61):
            x, z = nk[0] + np.sin(f) * rx, nk[2] + .004 + np.cos(f) * rz; y = top2(x, z) + dy; fr = max(0, np.cos(f)) ** 2; y -= fr * drop * (.6 + .4 * np.cos(f)); z += fr * (.018 + .018 * lay); C_.append([x, y, z]); o = np.array([np.sin(f), .55 - fr * .35, np.cos(f)]); o /= np.linalg.norm(o); A.append(np.cross(o, [np.cos(f), 0, -np.sin(f)])); B_.append(o)
        C_ = np.array(C_); C_[:, 1] = np.convolve(np.r_[C_[-7:-1, 1], C_[:, 1], C_[1:7, 1]], np.ones(7) / 7, 'same')[6:-6]; wc = np.zeros(20); wc[2] = .82; wc[3] = .18; tube(C_, np.array(A), np.array(B_), ra, rb, 22, lambda q: wc, 12, True, (3.2, .6), .22)
    b = np.array([-.062, J['shR'][1] - .062, .0]); L = cast(np.array([b[0], b[1], J['chest'][2]]), np.array([0, 0, 1.]), p, TT) or .1; b[2] = J['chest'][2] + L + .050; wc = np.zeros(20); wc[2] = 1
    for r0, r1, k, part in ((.026, .008, 0, 23), (.015, .012, .004, 23), (.007, .014, .006, 24)):
        ring = [(0, r1)] + [(r0 * np.sin(a), r1 * np.cos(a)) for a in np.linspace(.2, 1.57, 5)] + [(r0, -.01)]; P_ = []; U = []
        for q, (rr, zz) in enumerate(ring):
            for m in range(19): f = m / 18 * 2 * np.pi; P_.append(b + [np.cos(f) * rr, np.sin(f) * rr, zz + k]); U.append((m / 18, q / 6))
        P_ = np.array(P_); T_ = np.array([q for a in range(len(ring) - 1) for m in range(18) for q in ((a * 19 + m, (a + 1) * 19 + m, a * 19 + m + 1), (a * 19 + m + 1, (a + 1) * 19 + m, (a + 1) * 19 + m + 1))]); N_ = P_ - (b + [0, 0, -r0 * .6]); ex.append((P_, np.full(len(P_), part), N_, np.tile(wc, (len(P_), 1)), np.array(U), T_))
    # belt ring and what hangs from it
    yb = .775; M_ = 28; A_ = np.arange(M_) / M_ * 2 * np.pi; R0 = np.array([max([cast(np.array([hx, y, hz]), np.array([np.sin(a), 0, np.cos(a)]), p, TT) or .1 for y in (yb, yb + .012, yb - .012)]) for a in A_]); R1 = np.array([max([cast(np.array([hx, y, hz]), np.array([np.sin(a), 0, np.cos(a)]), p, TT) or .1 for y in (.60, .64, .68, .72)]) for a in A_]); sm3 = lambda v: (np.roll(v, 1) + 2 * v + np.roll(v, -1)) / 4; R0, R1 = sm3(R0), np.maximum(sm3(R1), sm3(R0)); rows = 8; skirt = []
    for j in range(rows): u = j / (rows - 1); rr = (R0 + .006) * (1 - min(1, u * 2.2)) + (R1 + .012 + .034 * u) * min(1, u * 2.2); skirt.append([[round(float(v), 4) for v in (hx + np.sin(a) * q, yb - .010 - u * .285, hz + np.cos(a) * q)] for a, q in zip(A_, rr)])
    C_ = np.array([[hx + np.sin(a) * (q + .008), yb, hz + np.cos(a) * (q + .008)] for a, q in zip(np.r_[A_, 2 * np.pi], np.r_[R0, R0[0]])]); tube(C_, np.tile([0, 1., 0], (M_ + 1, 1)), np.array([[np.sin(a), 0, np.cos(a)] for a in np.r_[A_, 2 * np.pi]]), .021, .0065, 21, near, 8, True, (22, 1))
    wp = np.zeros(20); wp[17] = 1
    def pouch(a, w, h, d):  # a rounded leather bag with a flap and a stud
        q = np.interp(a % (2 * np.pi), A_, R0) + .012 + d / 2; c = np.array([hx + np.sin(a) * q, yb - .012 - h / 2, hz + np.cos(a) * q]); o = np.array([np.sin(a), 0, np.cos(a)]); r_ = np.array([np.cos(a), 0, -np.sin(a)]); up = np.array([0, 1., 0])
        def blob(c, sx, sy, sz, part, pw=3.2):
            P_, N_, U, m, k = [], [], [], 20, 12
            for i in range(k + 1):
                for j in range(m + 1): th = i / k * np.pi; ph = j / m * 2 * np.pi; v = np.array([np.sin(th) * np.cos(ph), np.cos(th), np.sin(th) * np.sin(ph)]); g = (np.abs(v) ** pw).sum() ** (-1 / pw); v = v * g; P_.append(c + r_ * v[0] * sx + up * v[1] * sy + o * v[2] * sz); w_ = np.sign(v) * np.abs(v) ** (pw - 1); N_.append(r_ * w_[0] / sx + up * w_[1] / sy + o * w_[2] / sz); U.append((v[0] * .5 + .5, v[1] * .5 + .5))
            T_ = np.array([q for i in range(k) for j in range(m) for q in ((i * (m + 1) + j, i * (m + 1) + j + 1, (i + 1) * (m + 1) + j), (i * (m + 1) + j + 1, (i + 1) * (m + 1) + j + 1, (i + 1) * (m + 1) + j))]); ex.append((np.array(P_), np.full(len(P_), part), np.array(N_), np.tile(wp, (len(P_), 1)), np.array(U), T_))
        blob(c, w / 2, h / 2, d / 2, 21); blob(c + up * h * .20 + o * .003, w / 2 + .003, h * .32, d / 2 + .002, 25, 3.6); blob(c + o * (d / 2 + .003) - up * h * .06, .006, .006, .004, 23, 2)
    pouch(1.05, .058, .066, .034); pouch(-1.25, .066, .074, .038); pouch(2.6, .072, .060, .036)
    # cloak: pinned over the shoulders, wide and long at the back
    NXc, NYc = 15, 17; F_ = np.linspace(np.radians(62), np.radians(298), NXc); cape = []; pin = []
    for f in F_: x, z = nk[0] + np.sin(f) * .126, nk[2] + np.cos(f) * .070 - .004; pin.append([x, top2(x, z) + .014, z])
    pin = np.array(pin); pin[:, 1] = np.convolve(np.r_[pin[0, 1], pin[0, 1], pin[:, 1], pin[-1, 1], pin[-1, 1]], np.ones(5) / 5, 'same')[2:-2]
    for j in range(NYc):
        u = j / (NYc - 1); row = []
        for q, f in zip(pin, F_): fl = 1 + 1.15 * u ** .8; bx, bz = nk[0] + (q[0] - nk[0]) * (1 + .75 * u ** .7), -.095 - .085 * u - .04 * np.cos((f - np.pi) * 1.1) * (1 - u); m = min(1, u * 5) ; row.append([round(float(v), 4) for v in (q[0] + (bx - q[0]) * m, q[1] - u * .80, q[2] + (bz + (q[2] + .07) * .35 - q[2]) * m)])
        cape.append(row)
    return ex, cape, skirt
def hands(p, W, J):
    H = []
    for s, w, e in (('L', 7, 'el'), ('R', 10, 'el')): d = J['wr' + s] - J[e + s]; g = W[:, w] > .6; c = p[g].mean(0) if g.any() else J['wr' + s] + d; d = c - J['wr' + s]; d /= np.linalg.norm(d); L = np.percentile((p[g] - J['wr' + s]) @ d, 98) if g.any() else .1; q = np.array([-1. if s == 'L' else 1., 0, 0]); q = q - d * (q @ d); q /= np.linalg.norm(q); H.append(dict(w=[float(v) for v in J['wr' + s]], d=[float(v) for v in d], n=[float(v) for v in q], l=float(L)))
    return H
def mesh(o, tris):
    if tris < len(o.data.polygons): m = o.modifiers.new('d', 'DECIMATE'); m.ratio = tris / len(o.data.polygons)
    for q in list(o.modifiers):
        if q.type == 'ARMATURE': o.modifiers.remove(q)
    me = o.evaluated_get(bpy.context.evaluated_depsgraph_get()).to_mesh(); me.calc_loop_triangles(); M = np.array(o.matrix_world); L = len(me.loops); vi = np.zeros(L, 'i4'); me.loops.foreach_get('vertex_index', vi); co = np.zeros(len(me.vertices) * 3, 'f4'); me.vertices.foreach_get('co', co); no = np.zeros(len(me.vertices) * 3, 'f4'); me.vertices.foreach_get('normal', no); uv = np.zeros(L * 2, 'f4'); me.uv_layers[0].data.foreach_get('uv', uv); t = np.zeros(len(me.loop_triangles) * 3, 'i4'); me.loop_triangles.foreach_get('loops', t); W = np.zeros((len(me.vertices), 20)); nm = [g.name for g in o.vertex_groups]
    for v in me.vertices:
        for g in v.groups:
            if nm[g.group] in MAP: W[v.index, MAP[nm[g.group]]] += g.weight
    p = co.reshape(-1, 3) @ M[:3, :3].T + M[:3, 3]; n = no.reshape(-1, 3) @ np.linalg.inv(M[:3, :3]); ax = lambda q: np.stack([q[:, 0], q[:, 2], -q[:, 1]], 1); key = np.concatenate([vi[:, None], np.round(uv.reshape(-1, 2) * 4096).astype('i4')], 1); _, ix, inv = np.unique(key, axis=0, return_index=True, return_inverse=True); return ax(p)[vi[ix]], ax(n)[vi[ix]], W[vi[ix]], uv.reshape(-1, 2)[ix], inv.ravel()[t].reshape(-1, 3)
for name, (tris, big, px) in WHO.items():
    rig = name != 'wisp'; bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.gltf(filepath=f'{SRC}/{"asa2" if name == "asa" else name}{"_rig" if rig else ""}.glb'); o = [o for o in bpy.data.objects if o.type == 'MESH' and len(o.data.polygons) > 500][0]; im = [i for i in bpy.data.images if i.size[0] > 0][0]; J = {}
    if rig: arm = [q for q in bpy.data.objects if q.type == 'ARMATURE'][0]; J = {k: np.array(arm.matrix_world @ arm.data.bones[b].head_local) for k, b in JN.items()}; J = {k: np.array([v[0], v[2], -v[1]]) for k, v in J.items()}
    o.data.calc_loop_triangles(); U0 = np.zeros(len(o.data.loops) * 2, 'f4'); o.data.uv_layers[0].data.foreach_get('uv', U0); L0 = np.zeros(len(o.data.loop_triangles) * 3, 'i4'); o.data.loop_triangles.foreach_get('loops', L0); uvt = U0.reshape(-1, 2)[L0.reshape(-1, 3)]; p, n, W, uv, t = mesh(o, tris); lo, hi = p.min(0), p.max(0); s = TOP / (hi[1] - lo[1]); mid = np.array([J['hips'][0] if rig else (lo[0] + hi[0]) / 2, lo[1], J['hips'][2] if rig else (lo[2] + hi[2]) / 2]); p = (p - mid) * s; J = {k: (v - mid) * s for k, v in J.items()}; cl = np.zeros((len(p), 4), 'u1'); ex = {}
    if not rig: W[:, 19] = 1
    elif big != 1: h = W[:, 4] + W[:, 17]; c = J['head']; p = p + (p - c) * (big - 1) * h[:, None]
    size = 1024 if name == 'asa' else 512; T = tex(im, size, uvt); part = np.full(len(p), 20)
    if name == 'asa': cv2.imwrite(f'{OUT}/asa.webp', T, [cv2.IMWRITE_WEBP_QUALITY, 90]); UV = np.stack([uv[:, 0] % 1, 1 - uv[:, 1] % 1], 1)
    else: cx, cy = slot % 4, slot // 4; T512[cy * 512:cy * 512 + 512, cx * 512:cx * 512 + 512] = T; UV = (np.stack([uv[:, 0] % 1, 1 - uv[:, 1] % 1], 1) * .994 + .003 + [cx, cy]) / 4; slot += 1
    nd = 0
    if rig:
        LO = loosen(name, p, n, W, t, J, big)
        nd, ex['soft'] = nodes(p, W, LO); ex['hands'] = hands(p, W, J); print('  loose', round(float((LO > .1).mean()), 2), 'hand', [round(h['l'], 3) for h in ex['hands']])
    if name in FACE: ex['face'] = face(name)
    V = [pack(p, part, n, W, UV, cl, nd)]; I = [t.ravel()]
    if name == 'asa':
        parts, ex['cape'], ex['skirt'] = wardrobe(p, n, W, t, J)
        for P_, K_, N_, W_, U_, T_ in parts: I.append(T_.ravel() + sum(len(v) for v in V)); V.append(pack(P_, K_, N_, W_, U_ / 32, np.zeros((len(P_), 4), 'u1')))
    if name == 'asa':  # his staff comes from the original game's model
        bpy.ops.import_scene.fbx(filepath=STAFF); bpy.context.view_layer.update()
        for nm, tr in (('StaffModel', 2600), ('StaffTip', 200)):
            q = bpy.data.objects[nm]; m = q.modifiers.new('d', 'DECIMATE'); m.ratio = min(1, tr / sum(len(f.vertices) - 2 for f in q.data.polygons)); me = q.evaluated_get(bpy.context.evaluated_depsgraph_get()).to_mesh(); me.calc_loop_triangles(); M = np.array(q.matrix_world); N = len(me.vertices); c = np.zeros(N * 3, 'f4'); me.vertices.foreach_get('co', c); c = c.reshape(-1, 3) @ M[:3, :3].T + M[:3, 3]; d = np.zeros(N * 3, 'f4'); me.vertices.foreach_get('normal', d); d = d.reshape(-1, 3) @ np.linalg.inv(M[:3, :3]); c = np.stack([c[:, 0], c[:, 2], -c[:, 1]], 1); d = np.stack([d[:, 0], d[:, 2], -d[:, 1]], 1); c = np.stack([c[:, 0] + .195, c[:, 2] - .45, -(c[:, 1] - .72)], 1) * .86; d = np.stack([d[:, 0], d[:, 2], -d[:, 1]], 1); k = np.full(N, 7 if nm == 'StaffTip' else 6); tt = np.array([a.vertices for a in me.loop_triangles])
            for i_, mt in enumerate(me.materials):
                g = np.unique(tt[[a.material_index == i_ for a in me.loop_triangles]].ravel()); 
                if nm == 'StaffModel' and len(g): k[g] = 7 if 'Glow' in mt.name else 8 if 'Leaf' in mt.name else 14 if 'Strand' in mt.name else 6
            w = np.zeros((N, 20)); w[:, 18] = 1; I.append(tt.ravel() + sum(len(v) for v in V)); V.append(pack(c, k, d, w, np.zeros((N, 2)), np.zeros((N, 4), 'u1')))
    if name == 'warden':  # his hammer: a carved stone head on a bound shaft
        def bx(c, s_, k): 
            P_, N_, T_ = [], [], []
            for a in range(3):
                for sg in (-1, 1):
                    i_ = len(P_); u_, v_ = (a + 1) % 3, (a + 2) % 3
                    for e, f_ in ((-1, -1), (1, -1), (1, 1), (-1, 1)): q = np.zeros(3); q[a] = sg; q[u_] = e * (1 - .0); q[v_] = f_; P_.append(q * np.array(s_) / 2 + c); m = np.zeros(3); m[a] = sg; N_.append(m)
                    T_ += [(i_, i_ + 1, i_ + 2), (i_, i_ + 2, i_ + 3)]
            w = np.zeros((len(P_), 20)); w[:, 18] = 1; I.append(np.array(T_).ravel() + sum(len(v) for v in V)); V.append(pack(np.array(P_), np.full(len(P_), k), np.array(N_), w, np.zeros((len(P_), 2)), np.zeros((len(P_), 4), 'u1')))
        bx([0, .10, 0], [.045, .92, .045], 6); bx([0, .60, 0], [.20, .22, .34], 17); bx([0, .60, .185], [.24, .26, .05], 17); bx([0, .60, -.185], [.24, .26, .05], 17); bx([0, .60, 0], [.208, .05, .30], 18); bx([0, .60, 0], [.05, .228, .30], 18); bx([0, -.36, 0], [.07, .07, .07], 17)
    v = np.concatenate(V); i = np.concatenate(I).astype('u4'); HD[name] = dict(v=len(v), i=len(i), vo=len(VB), io=len(IB), h=px, rig=int(rig), J={k: [round(float(a), 4) for a in q] for k, q in J.items()}, **ex); VB += v.tobytes(); IB += i.astype('<u2').tobytes() + b'\0' * (2 * (len(i) % 2)); print(name, len(v), 'verts', len(i) // 3, 'tris', p.min(0).round(2), p.max(0).round(2))
cv2.imwrite(f'{OUT}/cast.webp', T512, [cv2.IMWRITE_WEBP_QUALITY, 88]); h = json.dumps(dict(m=HD, vb=len(VB))).encode(); h += b' ' * (-(len(h)) % 4); open(f'{OUT}/cast.bin', 'wb').write(struct.pack('<I', len(h)) + h + VB + IB); print(4 + len(h) + len(VB) + len(IB), 'bytes')

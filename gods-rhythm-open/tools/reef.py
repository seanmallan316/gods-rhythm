"""What grows and lives in the sea -> game/things/reef.glb: kelp, sea grass, corals, sponges, stones, three builds of fish, a jellyfish.   python3 tools/reef.py <folder>
Colour: shade of the part, alpha: how freely it moves. UV.x: what it is (0 frond, 1 coral, 2 sponge, 3 stone), UV.y: how far along the part. Kelp is one metre high and is drawn out; the lie of its leaves is in UV2 (metres)."""
import sys, numpy as np
from math import sin, cos, pi, tau
OUT = sys.argv[1]; q = np.random.default_rng(7)
class B:
    def __init__(s): s.p, s.n, s.c, s.u, s.w, s.i, s.k = [], [], [], [], [], [], 0
    def add(s, p, n, c, u, i, w=None):
        p = np.asarray(p, 'f8'); n = np.asarray(n, 'f8'); n = n / np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-9); m = len(p)
        s.p.append(p); s.n.append(n); s.c.append(np.broadcast_to(c, (m, 4))); s.u.append(np.broadcast_to(u, (m, 2))); s.w.append(np.zeros((m, 2)) if w is None else w); s.i.append(np.asarray(i).reshape(-1, 3) + s.k); s.k += m
    def tube(s, P, R, sh, kind, seg=5, a=0., cap=True):
        P = np.asarray(P, 'f8'); t = np.gradient(P, axis=0); t /= np.linalg.norm(t, axis=1, keepdims=True) + 1e-9; p, n, c, u, I = [], [], [], [], []; r0 = np.array([0, 0, 1.]) if abs(t[0][1]) > .7 else np.array([0, 1., 0])
        for k in range(len(P)):
            x = np.cross(r0, t[k]); x /= np.linalg.norm(x) + 1e-9; y = np.cross(t[k], x); f = k / (len(P) - 1)
            for j in range(seg + 1): d = x * cos(j / seg * tau) + y * sin(j / seg * tau); p.append(P[k] + d * R[k]); n.append(d); c.append([sh[0] * (.55 + .45 * f) + .0 * f, sh[1] * (.55 + .45 * f), sh[2] * (.55 + .45 * f), a if np.isscalar(a) else a[k]]); u.append([kind, f])
        for k in range(len(P) - 1):
            for j in range(seg): o = k * (seg + 1) + j; I += [o, o + 1, o + seg + 1, o + 1, o + seg + 2, o + seg + 1]
        if cap: p.append(P[-1] + t[-1] * R[-1] * .6); n.append(t[-1]); c.append([*(np.array(sh) * 1.15), c[-1][3]]); u.append([kind, 1.]); m = len(p) - 1; o = (len(P) - 1) * (seg + 1); I += sum([[o + j, o + j + 1, m] for j in range(seg)], [])
        s.add(p, n, np.array(c), np.array(u), I)
    def mesh(s):
        v = np.concatenate(s.p); return dict(p=v, n=np.concatenate(s.n), c=np.concatenate(s.c), u=np.concatenate(s.u), w=np.concatenate(s.w), i=np.concatenate(s.i))
def kelp(v):
    b = B(); q = np.random.default_rng(20 + v)
    for st in range(3):
        ox, oz = (q.random(2) - .5) * .55; H = [1., .86, .7][st]; ph = q.random() * 6; n = 11; Y = np.linspace(0, H, n); X = ox + .10 * np.sin(Y * 7 + ph); Z = oz + .10 * np.cos(Y * 6 + ph); b.tube(np.c_[X, Y, Z], np.linspace(.030, .008, n), (.62, .58, .30), 0, 4, list(Y), False)
        L = 15 - st * 2
        for k in range(L):
            y = H * (.06 + .94 * k / (L - 1)); a = k * 2.4 + ph; x = np.interp(y, Y, X); z = np.interp(y, Y, Z); ln = (.95 - .35 * k / L) * (.8 + .4 * q.random()); wd = .075 * (.8 + .5 * q.random()); d = np.array([cos(a), 0, sin(a)]); e = np.array([-sin(a), 0, cos(a)]); P, N, C, U, W, I = [], [], [], [], [], []; S = 5
            for i in range(S + 1):
                f = i / S; w = wd * np.sin(pi * min(1, .12 + f * .88)) ** .7 * (1 if i < S else .15); rise = .30 * f * ln - .42 * f * f * ln; wob = .035 * sin(f * 11 + k)
                for g in (-1, 0, 1): P.append(np.array([x, y, z]) + d * ln * f * .92 + e * (g * w + wob)); W.append([rise + (.018 if g == 0 else -.012 * sin(f * 16 + g * 2)), 0]); N.append(np.array([0, 1., 0]) + d * (.8 * f - .3) + e * g * .4); sh = (.55 + .6 * f) * (1.0 if g else .8); C.append([sh * .95, sh, sh * .62, y + .10 * f]); U.append([0, f])
            for i in range(S):
                for g in (0, 1): o = i * 3 + g; I += [o, o + 1, o + 3, o + 1, o + 4, o + 3]
            b.add(P, N, np.array(C), np.array(U), I, np.array(W)); # the little float that holds the leaf up
            c0 = np.array([x, y, z]) + d * .05; b.add([c0 + np.array(t) * .024 for t in ((1, 0, 0), (0, 0, 1), (-1, 0, 0), (0, 0, -1))] + [c0, c0], [(1, 0, 0), (0, 0, 1), (-1, 0, 0), (0, 0, -1), (0, 1, 0), (0, -1, 0)], np.array([.95, .9, .45, y]), np.array([0, .6]), [0, 4, 1, 1, 4, 2, 2, 4, 3, 3, 4, 0, 1, 5, 0, 2, 5, 1, 3, 5, 2, 0, 5, 3], np.array([[0, 0]] * 4 + [[.03, 0], [-.03, 0]]))
    return b.mesh()
def grass(v):
    b = B(); q = np.random.default_rng(40 + v)
    for k in range(13):
        a = q.random() * tau; r = q.random() ** .5 * .32; o = np.array([cos(a) * r, 0, sin(a) * r]); h = .35 + .55 * q.random(); t = q.random() * tau; e = np.array([cos(t), 0, sin(t)]); d = np.array([-sin(t), 0, cos(t)]); ln = (q.random() - .5) * .5; P, N, C, U, I = [], [], [], [], []
        for i in range(5):
            f = i / 4
            for g in (-1, 1): P.append(o + np.array([0, h * f, 0]) + d * ln * f * f + e * g * .016 * (1 - f ** 3 * .9)); N.append(d * .7 + e * g * .5 + np.array([0, .6, 0])); s = .38 + .8 * f; C.append([s * .85, s, s * .7, f * .5]); U.append([0, f])
        for i in range(4): z = i * 2; I += [z, z + 1, z + 2, z + 1, z + 3, z + 2]
        b.add(P, N, np.array(C), np.array(U), I)
    return b.mesh()
def staghorn(v):
    b = B(); q = np.random.default_rng(50 + v)
    def grow(p, d, L, r, n):
        m = p + d * L * .5 + q.normal(0, .03, 3); e = p + d * L + np.array([0, L * .10, 0]); b.tube([p, m, e], [r, r * .86, r * .70], np.array([.62, .62, .62]) + .13 * (3 - n), 1, 5, 0., n == 0)
        if n == 0: return
        for k in range(2 + (q.random() < .55)): a = q.random() * tau; w = np.array([cos(a), .35, sin(a)]) * .72 + d; grow(e, w / np.linalg.norm(w), L * (.68 + .2 * q.random()), r * .70, n - 1)
    for k in range(5): a = k / 5 * tau + q.random(); d = np.array([cos(a) * .6, 1, sin(a) * .6]); grow(np.array([cos(a) * .10, -.05, sin(a) * .10]), d / np.linalg.norm(d), .26, .052, 2)
    return b.mesh()
def fan(v):
    b = B(); q = np.random.default_rng(60 + v)
    def grow(p, a, L, r, n):
        e = p + np.array([sin(a) * L, cos(a) * L, (q.random() - .5) * .03]); hh = lambda y: min(.5, max(0, y) * .32); b.tube([p, e], [r, r * .72], np.array([.60, .60, .60]) + .07 * (5 - n), 1, 3, [hh(p[1]), hh(e[1])], False)
        if n == 0: return
        for s in ((-1, 1) if n > 1 or q.random() < .7 else (q.choice([-1, 1]),)): grow(e, a * .86 + s * (.20 + .24 * q.random()), L * (.80 + .15 * q.random()), r * .74, n - 1)
    grow(np.array([0, -.05, 0.]), 0., .22, .034, 1); 
    for a in (-.75, -.3, .2, .7): grow(np.array([0, .12, 0]), a, .24, .024, 4)
    return b.mesh()
def dome(v): # brain coral, and with v>1 a low cushion
    b = B(); q = np.random.default_rng(70 + v); S, T = 18, 8; P, N, C, U, I = [], [], [], [], []; ht = [.42, .55, .24][v]
    for i in range(T + 1):
        t = i / T * pi * .56
        for j in range(S + 1): a = j / S * tau; r = .5 * (1 + .09 * sin(a * 3 + v) + .05 * sin(a * 5 + 2 * v + t * 3)); P.append([sin(t) * cos(a) * r, cos(t) * ht - .04, sin(t) * sin(a) * r]); N.append([sin(t) * cos(a), cos(t) + .1, sin(t) * sin(a)]); s = .35 + .65 * (1 - i / T) ** .6; C.append([s, s, s, 0]); U.append([1, 1 - i / T])
    for i in range(T):
        for j in range(S): o = i * (S + 1) + j; I += [o, o + 1, o + S + 1, o + 1, o + S + 2, o + S + 1]
    b.add(P, N, np.array(C), np.array(U), I); return b.mesh()
def plate(v): # table coral: shelves above each other
    b = B(); q = np.random.default_rng(80 + v)
    for k in range(3):
        y = .16 + k * .17; R = [.56, .44, .28][k]; cx, cz = (q.random(2) - .5) * .24; S = 16; P, N, C, U, I = [], [], [], [], []; b.tube([[cx * .4, -.05, cz * .4], [cx, y, cz]], [.07, .10], (.5, .5, .5), 1, 6)
        for side in (1, -1):
            o0 = len(P)
            for i in range(5):
                f = i / 4
                for j in range(S + 1): a = j / S * tau; r = R * f * (1 + .10 * sin(a * 4 + k) + .06 * sin(a * 9 + k * 2)); P.append([cx + cos(a) * r, y + .07 * f * f + (.018 if side > 0 else -.02 * (1 - f)) + .02 * f * sin(a * 7), cz + sin(a) * r]); N.append([-cos(a) * .2 * f, side, -sin(a) * .2 * f]); s = (.58 + .5 * f ** 3) if side > 0 else .30; C.append([s, s, s, 0]); U.append([1, f])
            for i in range(4):
                for j in range(S): o = o0 + i * (S + 1) + j; I += [o, o + 1, o + S + 1, o + 1, o + S + 2, o + S + 1] if side < 0 else [o, o + S + 1, o + 1, o + 1, o + S + 1, o + S + 2]
        b.add(P, N, np.array(C), np.array(U), I)
    return b.mesh()
def sponge(v):
    b = B(); q = np.random.default_rng(90 + v)
    for k in range(6):
        a = k / 6 * tau + q.random() * .5; r = .05 + .17 * q.random(); h = .28 + .55 * q.random(); w = .05 + .045 * q.random(); x, z = cos(a) * r, sin(a) * r; lx, lz = cos(a) * .12, sin(a) * .12; Y = np.linspace(-.05, h, 6); f = np.linspace(0, 1, 6); P = np.c_[x + lx * f ** 2, Y, z + lz * f ** 2]; b.tube(P, w * (.72 + .34 * f + .10 * np.sin(f * 9)), (.95, .95, .95), 2, 9, 0., False); T = P[-1]; b.tube([T, T - np.array([0, .03, 0]), T - np.array([0, .16, 0])], [w * .98, w * .66, w * .5], (.22, .16, .22), 2, 9, 0., True)
    return b.mesh()
def stone(v):
    b = B(); q = np.random.default_rng(100 + v); S, T = 16, 11; t, a = np.meshgrid(np.linspace(0, pi, T + 1), np.linspace(0, tau, S + 1), indexing='ij'); d = np.c_[(np.sin(t) * np.cos(a)).ravel(), np.cos(t).ravel(), (np.sin(t) * np.sin(a)).ravel()]; r = np.ones(len(d))
    for k in range(9): g = q.normal(size=3); g /= np.linalg.norm(g); r = np.minimum(r, (.62 + .36 * q.random()) / np.maximum(d @ g, .05))
    for k in range(7): g = np.round(q.normal(size=3) * 7); r += .030 * np.sin(d @ g + k)
    p = d * r[:, None] * .5 * [1.1, .78, .9]; p[:, 1] += .12; G = p.reshape(T + 1, S + 1, 3); du = np.roll(G[:, :-1], -1, 1) - np.roll(G[:, :-1], 1, 1); dv = np.gradient(G, axis=0)[:, :-1]; n = np.cross(du, dv); n = np.concatenate([n, n[:, :1]], 1).reshape(-1, 3); n *= np.sign((n * d).sum(1, keepdims=True) + 1e-9); n[np.linalg.norm(n, axis=1) < 1e-9] = [0, 1, 0]; I = []
    for i in range(T):
        for j in range(S): o = i * (S + 1) + j; I += [o, o + 1, o + S + 1, o + 1, o + S + 2, o + S + 1]
    s = np.clip(.55 + .9 * p[:, 1], .28, 1.1); b.add(p, n, np.c_[s, s, s, s * 0], np.c_[s * 0 + 3, np.clip(p[:, 1] * 2, 0, 1)], I); return b.mesh()
def fish(v): # nose at +z, one unit long. 0 slim, 1 deep, 2 long
    b = B(); H = [.17, .31, .13][v]; W = [.075, .070, .075][v]; Z = np.array([.50, .46, .38, .26, .10, -.06, -.20, -.32, -.38]); F = np.array([.02, .30, .62, .90, 1., .88, .58, .28, .20]); S = 10; P, N, C, U, I = [], [], [], [], []
    for i, z in enumerate(Z):
        for j in range(S + 1): a = j / S * tau; y = cos(a); x = sin(a); P.append([x * W * F[i] ** .9, y * H * F[i] * (1. if y > 0 else .92), z]); N.append([x / W * .07, y / H * .12, .25 * (z - .0)]); C.append([.5 + .5 * y, 0, 0, max(0, .5 - z)]); U.append([0, z + .5])
    for i in range(len(Z) - 1):
        for j in range(S): o = i * (S + 1) + j; I += [o, o + S + 1, o + 1, o + 1, o + S + 1, o + S + 2]
    b.add(P, N, np.array(C), np.array(U), I)
    def fin(pts, tri, kind=1): p = np.array(pts, 'f8'); b.add(p, np.tile([1., .15, 0], (len(p), 1)), np.c_[.5 + p[:, 1] * 2, p[:, 0] * 0 + 1, p[:, 0] * 0, np.maximum(0, .5 - p[:, 2])], np.c_[p[:, 0] * 0 + kind, p[:, 2] + .5], tri)
    t = H * [1.0, .85, 1.1][v]; fin([[0, .03, -.37], [0, -.03, -.37], [0, t, -.56], [0, .25 * t, -.49], [0, 0, -.455], [0, -.25 * t, -.49], [0, -t, -.56]], [0, 2, 3, 0, 3, 4, 0, 4, 1, 1, 4, 5, 1, 5, 6])
    h = H; fin([[0, h * .86, .22], [0, h * 1.42, .06], [0, h * 1.30, -.08], [0, h * .98, -.24], [0, h * .44, -.25], [0, h * .80, -.06], [0, h * .95, .08]], [0, 1, 6, 1, 2, 6, 2, 5, 6, 2, 3, 5, 3, 4, 5]); fin([[0, -h * .80, .02], [0, -h * 1.34, -.12], [0, -h * .95, -.24], [0, -h * .42, -.24]], [0, 1, 3, 1, 2, 3])
    for s in (-1, 1): fin([[s * W * .85, -.02, .20], [s * (W + .09), -.07, .06], [s * (W + .07), .00, .03], [s * W * .9, .02, .16]], [0, 1, 2, 0, 2, 3])
    return b.mesh()
def jelly():
    b = B(); S = 20; P, N, C, U, I = [], [], [], [], []; pr = [(0, .36), (.14, .345), (.27, .29), (.37, .19), (.42, .07), (.40, -.02), (.34, .01), (.26, .12), (.12, .20), (0, .22)]
    for i, (r, y) in enumerate(pr):
        for j in range(S + 1): a = j / S * tau; rr = r * (1 + (.04 * cos(a * 8) if 3 < i < 6 else 0)); P.append([cos(a) * rr, y, sin(a) * rr]); N.append([cos(a) * (r + .05), (y + .05) * (1 if i < 5 else -1), sin(a) * (r + .05)]); C.append([1 - i / 9, 1 if i >= 5 else 0, 0, min(1, r / .42)]); U.append([0, j / S])
    for i in range(len(pr) - 1):
        for j in range(S): o = i * (S + 1) + j; I += [o, o + 1, o + S + 1, o + 1, o + S + 2, o + S + 1]
    b.add(P, N, np.array(C), np.array(U), I)
    for k in range(16):
        inner = k % 4 == 0; a = k / 16 * tau; r = .09 if inner else .38; ln = 1.1 if inner else 1.7 + .5 * sin(k * 5.); w = .050 if inner else .010; P, N, C, U, I = [], [], [], [], []; e = np.array([-sin(a), 0, cos(a)])
        for i in range(11):
            f = i / 10
            for g in (-1, 1): P.append(np.array([cos(a) * r, .12 - ln * f if inner else .0 - ln * f, sin(a) * r]) + e * g * w * (1 - .8 * f) * (1 + (.35 * sin(i * 2.6) if inner else 0))); N.append([cos(a), 0, sin(a)]); C.append([1 - f, 0, 1, f]); U.append([1, a / tau])
        for i in range(10): z = i * 2; I += [z, z + 1, z + 2, z + 1, z + 3, z + 2]
        b.add(P, N, np.array(C), np.array(U), I)
    return b.mesh()
import json, struct
def save(ms, out):
    bl = b''; vw, ac, me, nd = [], [], [], []
    def a(x, t, ct, ty, mm=False):
        nonlocal bl; x = np.ascontiguousarray(x.astype(t)); bl += b'\0' * (-len(bl) % 4); vw.append(dict(buffer=0, byteOffset=len(bl), byteLength=x.nbytes)); bl += x.tobytes(); d = dict(bufferView=len(vw) - 1, componentType=ct, count=len(x), type=ty)
        if mm: d.update(min=x.min(0).tolist(), max=x.max(0).tolist())
        ac.append(d); return len(ac) - 1
    for n, m in ms.items(): me.append(dict(name=n, primitives=[dict(attributes=dict(POSITION=a(m['p'], 'f4', 5126, 'VEC3', True), NORMAL=a(m['n'], 'f4', 5126, 'VEC3'), COLOR_0=a(np.clip(m['c'], 0, 1.0), 'f4', 5126, 'VEC4'), TEXCOORD_0=a(m['u'], 'f4', 5126, 'VEC2'), TEXCOORD_1=a(m['w'], 'f4', 5126, 'VEC2')), indices=a(m['i'].ravel(), 'u4', 5125, 'SCALAR'), material=0)])); nd.append(dict(name=n, mesh=len(me) - 1)); print(n, len(m['i']))
    bl += b'\0' * (-len(bl) % 4); j = json.dumps(dict(asset=dict(version='2.0'), scene=0, scenes=[dict(nodes=list(range(len(nd))))], nodes=nd, meshes=me, materials=[dict(name='reef')], accessors=ac, bufferViews=vw, buffers=[dict(byteLength=len(bl))])).encode(); j += b' ' * (-len(j) % 4)
    open(out, 'wb').write(struct.pack('<4sII', b'glTF', 2, 28 + len(j) + len(bl)) + struct.pack('<I4s', len(j), b'JSON') + j + struct.pack('<I4s', len(bl), b'BIN\0') + bl)
ms = {}
for v in range(2): ms['kelp%d' % v] = kelp(v)
ms['grass0'] = grass(0)
for v in range(2): ms['stag%d' % v] = staghorn(v)
for v in range(2): ms['fan%d' % v] = fan(v)
for v in range(3): ms['dome%d' % v] = dome(v)
ms['plate0'] = plate(0); ms['sponge0'] = sponge(0)
for v in range(3): ms['stone%d' % v] = stone(v)
for v in range(3): ms['fish%d' % v] = fish(v)
ms['jelly'] = jelly(); save(ms, OUT + '/reef.glb')

#!/usr/bin/env python3
"""Old walls: masonry.py <game folder>. Bakes four kinds of masonry into the surfaces of the world (3 field stone, 4 great blocks, 8 the courses of the First Singers, 9 the same blocks in dark stone),
and because every stone's outline is known, writes them once more as bodies that stand out of the walls: things/relief.glb, one mesh NAME_rel for every model that has such walls. scripts/places.gd shows them near by"""
import sys, json, struct, numpy as np, cv2
from glb import Glb
G_ = sys.argv[1]; exec(open(__file__.replace('masonry.py', 'paving.py')).read().split('SHAPES = [')[0].split('import sys, numpy')[1].split('\n', 1)[1])
SC = {3: .1875, 4: .15, 8: .214, 9: .138}; TALL = {3: .085, 4: .075, 8: .070, 9: .080}
def world(k):
    global W, H, MX, MY, PX, X, Y, noise; W = H = 512; MX = MY = 1 / SC[k]; PX = MX / W; yy, xx = np.mgrid[:H, :W].astype('f4'); X, Y = (xx + .5) * PX, (yy + .5) * PX
    def noise(f, seed, oct=4):
        r = np.random.default_rng(seed); o = np.zeros((H, W), 'f4'); a = 1.; s = 0.; f = max(2, int(f * MX / 4.8))
        for _ in range(oct): g = np.pad(r.standard_normal((f, f)).astype('f4'), 2, 'wrap'); z = cv2.resize(g, None, fx=W / f, fy=H / f, interpolation=cv2.INTER_CUBIC); m = (z.shape[0] - H) // 2; o += a * z[m:m + H, m:m + W]; s += a * a; a *= .5; f = min(f * 2, 256)
        return o / np.sqrt(s)
def courses(seed, rh, wid, rnd, gap, warp, var=.25): # blocks in level courses, seamless both ways; now and then two courses are one great block
    r = np.random.default_rng(seed); n = max(3, int(round(MY / rh))); e = np.cumsum(r.uniform(1 - var, 1 + var, n)); e = np.concatenate([[0], e / e[-1] * MY]); x = (X + noise(5, seed + 1, 3) * warp) % MX; y = (Y + noise(4, seed + 2, 3) * warp) % MY; k = np.clip(np.searchsorted(e, y.ravel(), 'right').reshape(y.shape) - 1, 0, n - 1); cx, cy, hx, hy, idn = [np.zeros((H, W), 'f4') for _ in range(5)]; c = 0
    for i in range(n):
        m = k == i; q = max(2, int(round(MX / wid * r.uniform(.85, 1.2)))); w = np.cumsum(r.uniform(.55, 1.5, q)); w = np.concatenate([[0], w / w[-1] * MX]); ph = r.uniform(0, MX); xs = (x[m] - ph) % MX; j = np.clip(np.searchsorted(w, xs, 'right') - 1, 0, q - 1); cx[m] = (w[j] + w[j + 1]) / 2 - xs; hx[m] = (w[j + 1] - w[j]) / 2; cy[m] = (e[i] + e[i + 1]) / 2; hy[m] = (e[i + 1] - e[i]) / 2; idn[m] = j + c; c += q
    u, v = -cx, y - cy; rr = np.minimum(np.minimum(hx, hy) * .8, rnd); ax, ay = np.abs(u) - (hx - gap / 2 - rr), np.abs(v) - (hy - gap / 2 - rr); d = rr - (np.hypot(np.maximum(ax, 0), np.maximum(ay, 0)) + np.minimum(np.maximum(ax, ay), 0)); return d, idn.astype(int), c, u, v
def outline(k, shape, m=8): # the stones of one tile as rings of points
    d, idn, n, u, v = shape; im = np.where(d > 0, idn, -1); order = np.argsort(im.ravel(), kind='stable'); ids = im.ravel()[order]; cut = np.searchsorted(ids, np.arange(n + 1)); r = np.random.default_rng(60 + k); o = []
    for i in range(n):
        q = order[cut[i]:cut[i + 1]]
        if len(q) * PX * PX < .018: continue
        y, x = q // W, q % W; x = np.where(x - x[0] > W / 2, x - W, np.where(x - x[0] < -W / 2, x + W, x)); y = np.where(y - y[0] > H / 2, y - H, np.where(y - y[0] < -H / 2, y + H, y)); cx, cy = x.mean(), y.mean(); hx_, hy_ = np.ptp(x) / 2 + .5, np.ptp(y) / 2 + .5
        t = (np.arange(m) + .5 + r.uniform(-.12, .12, m)) / m * TAU if k == 3 else np.radians(np.array([32., 58., 122., 148., 212., 238., 302., 328.]) + r.uniform(-3, 3, 8)); s = np.linspace(0, 1.6, 220); ex, ey = np.cos(t) * hx_ * 1.0, np.sin(t) * hy_; X_, Y_ = cx + np.outer(s, ex), cy + np.outer(s, ey); hit = im[np.mod(np.round(Y_).astype(int), H), np.mod(np.round(X_).astype(int), W)] == i; f = np.where(hit.all(0), 1.6, s[np.argmin(hit, 0)]); o.append(dict(c=np.array([cx, cy]) * PX, p=np.stack([f * ex, f * ey], 1) * PX, t=r.uniform(.55, 1.15), tone=r.uniform(.80, 1.12), chip=(r.random(m) < .18) * r.uniform(.4, 1., m), tilt=r.normal(0, .05, 2)))
    return o
TAU = 2 * np.pi; T = G_ + '/tex/'; C, N_, R_ = cv2.imread(T + 'surf_c.webp'), cv2.imread(T + 'surf_n.webp'), cv2.imread(T + 'surf_r.webp'); STONES = {}
LOOK = {3: ((.80, .69, .55), (.33, .285, .25)), 4: ((.66, .62, .72), (.265, .245, .33)), 8: ((.60, .66, .52), (.21, .245, .17)), 9: ((.43, .36, .56), (.150, .120, .235))}    # stone, and what lies deep in the joints; in the colours the walls always had
for k, make in ((3, lambda: cells(31, .52, .050, 2, .045, True)), (4, lambda: courses(41, .62, 1.05, .10, .052, .030)), (8, lambda: courses(81, .40, .66, .09, .055, .034)), (9, lambda: courses(91, .66, 1.10, .11, .058, .034))):
    world(k); q = make(); shape = (q[0], np.asarray(q[1]).astype(int), q[2], q[3], q[4]); NN, CC = stone({3: 'field stone', 4: 'blocks', 8: 'courses', 9: 'dark blocks'}[k], k + 20, shape, .060, .86, .07, 1.7, .05); STONES[k] = outline(k, shape); s = np.s_[k // 5 * 512:k // 5 * 512 + 512, k % 5 * 512:k % 5 * 512 + 512]
    h = NN[..., 0] / 255.; sh = CC[..., 2] / 255.; idc = CC[..., 1] / 255.; ins = np.clip((idc - .04) / .05, 0, 1)[..., None]; hue = np.stack([.94 + .12 * ((idc * 13.7) % 1), .98 + 0 * idc, 1.05 - .12 * ((idc * 13.7) % 1)], -1); a, b = [np.array(z) for z in LOOK[k]]; big = noise(3, k + 5, 3)[..., None]; c = a * hue * (sh * (.72 + .55 * ((idc * 7.31) % 1)))[..., None] * (1 + .07 * big); jt = b * (.65 + .7 * sh)[..., None]; c = np.where(ins > .5, c, jt); c = c * (.62 + .46 * np.clip(h, 0, 1))[..., None]
    C[s] = np.clip(c[..., ::-1] * 255, 0, 255).astype('u1'); g = NN.astype('f4'); N_[s] = np.dstack([g[..., 0], 127.5 + (g[..., 1] - 127.5) * 1.25, 127.5 - (g[..., 2] - 127.5) * 1.25]).clip(0, 255).astype('u1'); ao = np.clip(.40 + .72 * h, 0, 1); rr = np.dstack([np.clip(.5 + .25 * noise(30, k + 9, 3), 0, 1) * 255, ao * 255, np.clip(.82 + .1 * noise(40, k + 11, 3), 0, 1) * 255]).astype('u1'); z = R_.shape[1] // 5; R_[k // 5 * z:k // 5 * z + z, k % 5 * z:k % 5 * z + z] = cv2.resize(rr, (z, z), interpolation=cv2.INTER_AREA)
for a, n in ((C, 'surf_c'), (N_, 'surf_n'), (R_, 'surf_r')): cv2.imwrite(T + n + '.webp', a, [cv2.IMWRITE_WEBP_QUALITY, 94])
if len(sys.argv) > 2: cv2.imwrite(sys.argv[2], np.vstack([np.hstack([A[k // 5 * 512:k // 5 * 512 + 512, k % 5 * 512:k % 5 * 512 + 512] for k in (3, 4, 8, 9)]) for A in (C, N_)]))
# ---------------------------------------------------------------- the same stones, standing out of the walls of every model
def load(f):
    d = open(f, 'rb').read(); n = struct.unpack('<I', d[12:16])[0]; J = json.loads(d[20:20 + n]); B = d[28 + n:]
    def acc(i): a = J['accessors'][i]; v = J['bufferViews'][a['bufferView']]; c = {'SCALAR': 1, 'VEC2': 2, 'VEC3': 3, 'VEC4': 4}[a['type']]; t = {5126: '<f4', 5121: 'u1', 5123: '<u2', 5125: '<u4'}[a['componentType']]; z = np.frombuffer(B, t, a['count'] * c, v.get('byteOffset', 0) + a.get('byteOffset', 0)).reshape(-1, c); return z.astype('f8') / (65535 if a.get('normalized') and t == '<u2' else 255 if a.get('normalized') else 1)
    for nd in J['nodes']:
        if 'mesh' not in nd: continue
        P, C_, L_, F = [], [], [], []; b = 0
        for p in J['meshes'][nd['mesh']]['primitives']:
            at = p['attributes']; mt = J['materials'][p['material']]['name'] if 'material' in p else ''
            if 'TEXCOORD_1' not in at or 'lea' in mt: continue
            v = acc(at['POSITION']); P.append(v); C_.append(acc(at['COLOR_0'])[:, :3] if 'COLOR_0' in at else np.ones_like(v)); L_.append(acc(at['TEXCOORD_1'])[:, 0]); F.append(acc(p['indices']).reshape(-1, 3).astype(int) + b); b += len(v)
        if P: yield nd['name'], np.concatenate(P), np.concatenate(C_), np.round(np.concatenate(L_)).astype(int), np.concatenate(F)
AX = {0: (2, 1), 1: (0, 2), 2: (0, 1)}; OUT = Glb(); total = {}
def relief(name, P, Cv, Lv, F):
    T_ = P[F]; nn = np.cross(T_[:, 1] - T_[:, 0], T_[:, 2] - T_[:, 0]); ar = np.linalg.norm(nn, axis=1); ok = ar > 1e-6; nn = -nn / np.maximum(ar, 1e-9)[:, None]; o = [[], [], [], [], []]; base = 0
    lay = Lv[F[:, 0]]
    if (nn * (T_.mean(1) - P.mean(0))).sum(1)[ok].mean() < 0: nn = -nn
    for k in STONES:
        for ax in (0, 1, 2):
            for sg in (-1, 1):
                if ax == 1: continue     # floors and tops lie as they are
                sel = np.nonzero((lay == k) & ok & (np.abs(nn).argmax(1) == ax) & (np.sign(nn[:, ax]) == sg) & (np.abs(nn[:, ax]) > .72))[0]
                if not len(sel): continue
                a, b = AX[ax]; tri = T_[sel]; U = np.stack([tri[..., a], -tri[..., b]], -1); lo, hi = U.reshape(-1, 2).min(0), U.reshape(-1, 2).max(0); M_ = 1 / SC[k]; e1, e2 = U[:, 1] - U[:, 0], U[:, 2] - U[:, 0]; det = e1[:, 0] * e2[:, 1] - e1[:, 1] * e2[:, 0]; det = np.where(np.abs(det) < 1e-12, 1e-12, det)
                def depth(q): # where these points lie on the wall: nan beside it
                    w = q[:, None] - U[None, :, 0]; s = (w[..., 0] * e2[:, 1] - w[..., 1] * e2[:, 0]) / det; t = (w[..., 1] * e1[:, 0] - w[..., 0] * e1[:, 1]) / det; m = (s > -.002) & (t > -.002) & (s + t < 1.002); z = tri[None, :, 0, ax] + s * (tri[:, 1, ax] - tri[:, 0, ax]) + t * (tri[:, 2, ax] - tri[:, 0, ax]); return np.where(m, z, np.nan)
                for s in STONES[k]:
                    for iu in range(int(np.floor((lo[0] - s['c'][0]) / M_)), int(np.ceil((hi[0] - s['c'][0]) / M_)) + 1):
                        for iv in range(int(np.floor((lo[1] - s['c'][1]) / M_)), int(np.ceil((hi[1] - s['c'][1]) / M_)) + 1):
                            c = s['c'] + [iu * M_, iv * M_]
                            if (c < lo).any() or (c > hi).any() or -c[1] > max(P[:, 1].min(), -1.) + 15. or -c[1] < -1.2: continue     # nobody comes close to what is higher
                            z0 = depth(c[None])[0]; done = []
                            for z in np.unique(np.round(z0[~np.isnan(z0)], 2)):
                                for f in (1., .82, .62):
                                    q = c + s['p'] * f; zz = depth(q); zz = np.where(np.abs(zz - z) < .30, zz, np.nan)
                                    if np.isnan(zz).all(1).any(): continue
                                    zz = np.take_along_axis(zz, np.nanargmin(np.abs(zz - z), 1)[:, None], 1)[:, 0]; break
                                else: continue
                                p0 = np.zeros(3); p0[a], p0[b], p0[ax] = c[0], -c[1], z; d = np.zeros(3); d[ax] = sg     # is there room before it?
                                w = p0 + d * .03; t0 = T_[ok]; h_ = np.cross(d, t0[:, 2] - t0[:, 0]); dd = (h_ * (t0[:, 1] - t0[:, 0])).sum(1); g = np.abs(dd) > 1e-9; dd = np.where(g, dd, 1); sv = w - t0[:, 0]; uu = (sv * h_).sum(1) / dd; qq = np.cross(sv, t0[:, 1] - t0[:, 0]); vv = (qq @ d) / dd; tt = ((t0[:, 2] - t0[:, 0]) * qq).sum(1) / dd
                                if (g & (uu > 0) & (vv > 0) & (uu + vv < 1) & (tt > 0) & (tt < 1.0)).any(): continue
                                n = len(q); tall = TALL[k] * s['t'] * (.75 if f < 1 else 1); R3 = []; AO = []
                                for fr, y, ao in ((1.02, -.02, .20), (.985, .62, .80), (.86, .97, 1.)): qq_ = c + (q - c) * fr * (1 - s['chip'][:, None] * (.10 if y > .5 else 0)); v = np.zeros((n, 3)); v[:, a], v[:, b] = qq_[:, 0], -qq_[:, 1]; v[:, ax] = zz + sg * (y * tall * (1 - s['chip'] * (.45 if y > .5 else 0)) + ((q - c) @ s['tilt']) * .30 * (y > .5)); R3.append(v); AO.append(np.full(n, ao))
                                ct = p0.copy(); ct[ax] = zz.mean() + sg * tall * 1.04; V = np.concatenate(R3 + [ct[None]]); ao = np.concatenate(AO + [[1.]]); I = []
                                for j in range(2):
                                    for t in range(n): A_, B_, D_, E_ = j * n + t, j * n + (t + 1) % n, (j + 1) * n + t, (j + 1) * n + (t + 1) % n; I += [[A_, D_, B_], [B_, D_, E_]]
                                I += [[2 * n + t, 3 * n, 2 * n + (t + 1) % n] for t in range(n)]; I = np.array(I); fn = np.cross(V[I[:, 1]] - V[I[:, 0]], V[I[:, 2]] - V[I[:, 0]]); vn = np.zeros_like(V); [np.add.at(vn, I[:, j], fn) for j in range(3)]; vn /= np.linalg.norm(vn, axis=1, keepdims=True) + 1e-9
                                if vn[-1, ax] * sg < 0: vn = -vn; I = I[:, ::-1]
                                near = sel[np.nanargmin(np.where(np.isnan(z0), 9, np.abs(z0 - z)))]; o[0].append(V); o[1].append(vn); o[2].append(np.column_stack([np.tile(np.clip(Cv[F[near]].mean(0) * s['tone'], 0, 1), (len(V), 1)), ao])); o[3].append(np.tile([k + (base * 7 // 3 % 26) / 60., 0.], (len(V), 1))); o[4].append(I + base); base += len(V)
    if base:
        O = [np.concatenate(z) for z in o]
        total[name] = len(O[4]); vs = np.repeat(np.arange(len(o[0])), [len(v) for v in o[0]]); mid = np.array([v[-1] for v in o[0]]); cell = np.zeros((len(mid), 3), int) if len(O[4]) < 22000 else np.floor(mid / [14., 12., 14.]).astype(int); u, w = np.unique(cell, axis=0, return_inverse=True); w = w.ravel()
        for j in range(len(u)): # what is large comes in pieces, so that only what is near need be drawn
            mv = w[vs] == j; re = np.cumsum(mv) - 1; fi = mv[O[4][:, 0]]; c = (O[0][mv].min(0) + O[0][mv].max(0)) / 2; OUT.mesh(f'{name}_rel{j}', [dict(p=O[0][mv] - c, n=O[1][mv], c=O[2][mv], u2=O[3][mv], i=re[O[4][fi]], mat='solid')], translation=[float(z) for z in c])
for f in ('built', 'old', 'detail', 'ruin', 'rooms'):
    for name, P, Cv, Lv, F in load(G_ + '/things/%s.glb' % f):
        if '_s' in name[-4:] or name.endswith(('_g', '_1', '_2', '_f', '_r')) or not np.isin(Lv, list(STONES)).any(): continue
        relief(name, P, Cv, Lv, F)
OUT.save(G_ + '/things/relief.glb'); print(sum(total.values()), 'triangles', dict(sorted(total.items(), key=lambda z: -z[1])[:24]))

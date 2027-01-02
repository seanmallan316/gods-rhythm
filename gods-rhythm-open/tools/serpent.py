"""The Moralith, a sea dragon without wings: three sculptures (head with open mouth, front half, rear half) are laid out straight like a ruler and joined to one long snake with four legs.
-> things/serpent.glb, things/serpent.json, tex/serpent_{h,f,r}{c,n}.webp.   python tools/serpent.py <folder with shead, sfront, srear> <game folder>
Rest pose: +z ahead, +y up, +x his left, s = way from the base of the skull toward the tail (z = -s). One unit becomes `size` metres in the game (scripts/serpent.gd bends him)."""
import sys, os, json, numpy as np
from scipy.interpolate import splprep, splev
from scipy.spatial import cKDTree
from scipy.sparse import coo_matrix
from PIL import Image
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE); from glb import Glb
SRC, GAME = sys.argv[1:3]
src = open(HERE + '/sculpt.py').read(); exec(src[:src.index('def old(')].replace("SRC, GAME = sys.argv[1:3]; ONLY = sys.argv[3:]", "ONLY = []").replace('os.path.abspath(__file__)', "HERE + '/x'"))
ss = lambda a, b, x: (lambda t: t * t * (3 - 2 * t))(np.clip((np.asarray(x, float) - a) / (b - a), 0, 1)); un = lambda v: v / np.maximum(np.linalg.norm(v, axis=-1, keepdims=True), 1e-12)
def piece(name, faces, size=2048):
    k = f'{SRC}/{name}_{faces}_{size}.npz'
    if not os.path.exists(k): p, n, u, i, c, nm, mr = load(SRC + f'/{name}.glb'); l = thin(p, n, i, faces); q, n_, u_, t, a, b = bake((p.astype(float), n.astype(float), u.astype(float), i.astype(int), c, nm, mr), l, size); np.savez(k, q=q, n=n_, u=u_, t=t, a=np.asarray(a), b=np.asarray(b))
    z = np.load(k); a = np.asarray(z['a'])[..., :3]; U = z['u'].astype(float); h = a.shape[0]; col = a[np.clip((U[:, 1] * h).astype(int), 0, h - 1), np.clip((U[:, 0] * h).astype(int), 0, h - 1)] / 255.
    return dict(P=z['q'].astype(float), N=z['n'].astype(float), U=U, I=z['t'].astype(int), a=a, b=np.asarray(z['b']), c=col)
def line(pts, n=600): pts = np.array(pts, float); tt, _ = splprep(pts.T, s=0, k=3); o = np.array(splev(np.linspace(0, 1, n), tt)).T; l = np.r_[0, np.cumsum(np.linalg.norm(np.diff(o, axis=0), axis=1))]; g = np.gradient(o, axis=0); return o, l, un(g)
class Skin: # smoothing over the surface
    def __init__(s, P, I): _, w = np.unique(P.round(5), axis=0, return_inverse=True); s.w = w.ravel(); n = s.w.max() + 1; e = np.concatenate([np.c_[s.w[I[:, a]], s.w[I[:, b]]] for a, b in ((0, 1), (1, 2), (2, 0))]); s.A = coo_matrix((np.ones(len(e) * 2), (np.r_[e[:, 0], e[:, 1]], np.r_[e[:, 1], e[:, 0]])), (n, n)).tocsr(); s.A.data[:] = 1; s.d = np.maximum(np.asarray(s.A.sum(1)).ravel(), 1); s.n = n; s.c = np.maximum(np.bincount(s.w, minlength=n), 1)
    def __call__(s, v, n, k=.6):
        v = np.asarray(v, float); one = v.ndim == 1; v = v[:, None] if one else v; v = np.stack([np.bincount(s.w, v[:, i], s.n) for i in range(v.shape[1])], 1) / s.c[:, None]
        for _ in range(n): v = v * (1 - k) + k * (s.A @ v) / s.d[:, None]
        v = v[s.w]; return v[:, 0] if one else v
def unroll(P, N, L, stiff=None, head=False, sig=.07): # from the curve in the sculpture (z, y) to a straight line: x stays, h is the height over the line, s the way along it
    o, l, t = L; yz = P[:, [2, 1]]; D = ((yz[:, None] - o[None, ::4]) ** 2).sum(2); w = np.exp(-(D - D.min(1, keepdims=True)) / sig ** 2); a = (w * l[None, ::4]).sum(1) / w.sum(1)
    if stiff is not None: a = a * (1 - stiff)
    ip = lambda v, x: np.stack([np.interp(x, l, v[:, i]) for i in range(2)], 1); c, tt = ip(o, a), un(ip(t, a))
    if head: k = (1 - ss(0, .16, a))[:, None]; tt = un(tt * (1 - k) + np.array([-1., 0]) * k)
    nn = np.c_[tt[:, 1], -tt[:, 0]]; d = yz - c; Q = np.c_[P[:, 0], (d * nn).sum(1), a + (d * tt).sum(1)]; nz = N[:, [2, 1]]; M = np.c_[N[:, 0], (nz * nn).sum(1), (nz * tt).sum(1)]; return Q, un(M), a
def rigid(P, N, at, t): t = un(np.array(t, float)); n = np.array([t[1], -t[0]]); d = P[:, [2, 1]] - np.array(at[:2]); nz = N[:, [2, 1]]; return np.c_[P[:, 0], d @ n, at[2] + d @ t], np.c_[N[:, 0], nz @ n, nz @ t]
def warm(c): return ss(.02, .12, c[:, 0] - c[:, 2])
def fin(c): return ss(1.35, 1.8, c[:, 1] / (c[:, 0] + .02)) * ss(.28, .42, c[:, 1])
HK = .345 # how large the head is beside the front half
# ================================================================ the head
H = piece('shead', 28000); P, N, I = H['P'], H['N'], H['I']; z_, y_, x_ = P[:, 2], P[:, 1], P[:, 0]; ax = np.abs(x_)
cap = (P[I][:, :, 1].max(1) < -.825); I = I[~cap]; sk = Skin(P, I)
HL = line([(.20, .285), (.05, .25), (-.10, .13), (-.21, -.05), (-.27, -.25), (-.28, -.50), (-.215, -.72), (-.17, -.86)])
stiff = np.maximum(ss(-.02, .10, z_), ss(.0, .08, y_ - (.42 + (.1 - z_) * 1.15)) * (z_ > -.25)); strand = warm(H['c']) * ss(.45, .30, H['c'][:, 2] / (H['c'][:, 0] + .01)); stiff = np.maximum(stiff * (y_ > -.30), (z_ > .12) * ((y_ > -.22) | (strand > .35) & (y_ > -.60)) * 1.0); stiff = sk(stiff, 10); stiff = np.where((z_ > .12) & (y_ > -.66), 1., np.where((z_ > .05) & (y_ < -.70), 0., stiff))
Q, M, a_ = unroll(P, N, HL, stiff, True, .10)
# the lower jaw: everything under the line through the middle of the open mouth
HZ, HY, MID = .36, .145, -12.; dz, dy = z_ - HZ, y_ - HY; rr = np.hypot(dz, dy); ph = np.degrees(np.arctan2(dy, dz)); hw = 9 - 5 * ss(.12, .40, rr); jw = ss(MID + hw, MID - hw, ph) * ss(-150, -100, ph) * ss(.02, .12, rr) * (ph < 12); jw = np.where(ph > 12, 0, jw); chin = ss(.42, .52, z_) * (y_ < -.10); jw = np.maximum(jw, chin); jw = sk(jw, 5)
side_ = (z_ > .12) * (z_ < .34) * ss(-.06, -.14, y_) * (strand > .35); jw = jw * (1 - sk(side_, 2))
c = H['c']; flesh = ss(.12, .28, (c[:, 0] - c[:, 1]) / np.maximum(c[:, 0], .05)) * ss(.42, .55, c[:, 2] / np.maximum(c[:, 0], .05)) * (ax < .24) * (z_ > .15) * (z_ < .92) * (ph > -45) * (ph < 30); flesh = sk(flesh, 2); deep = flesh * (.25 + .75 * ss(.72, .34, z_))
cy = (c[:, 2] > c[:, 0] * 1.8) & (c[:, 1] > .55) & (z_ > .5) & (z_ < .7) & (y_ > .22) & (y_ < .4); el = P[cy & (x_ > 0)].mean(0) if (cy & (x_ > 0)).any() else np.array([.2, .30, .60]); er = P[cy & (x_ < 0)].mean(0); print('eyes', el.round(3), er.round(3), cy.sum()); eye = np.array([(el[0] - er[0]) / 2, (el[1] + er[1]) / 2, (el[2] + er[2]) / 2])
Q *= HK; s0 = HL[1][np.argmin(np.abs(HL[0][:, 0] - .05))] * HK; Q[:, 2] -= s0; headEnd = Q[:, 2].max(); print('head: nose at', Q[:, 2].min().round(3), 'skirt ends at', headEnd.round(3)); to = lambda z, y, x=0.: np.array([x * HK, (y - np.interp(.20, HL[0][::-1, 0], HL[0][::-1, 1])) * HK, -(z - .20) * HK - s0])
H.update(Q=Q, M=M, I=I, jw=jw, deep=deep, side=side_, chin=chin * (y_ < -.27) * (strand > .3))
# ================================================================ the front half
F = piece('sfront', 26000); P, N, I = F['P'], F['N'], F['I']; z_, y_, x_ = P[:, 2], P[:, 1], P[:, 0]; ax = np.abs(x_)
FL = line([(.72, .44), (.655, .43), (.585, .405), (.53, .35), (.50, .26), (.495, .14), (.488, .02), (.462, -.085), (.40, -.165), (.30, -.205), (.15, -.215), (0, -.20), (-.15, -.19), (-.3, -.185), (-.5, -.20), (-.65, -.235), (-.78, -.30)]); f0 = FL[1][np.argmin(np.abs(FL[0][:, 0] - .655))]
sk = Skin(P, I); leg = ss(-.215, -.31, y_) * ss(.065, .095, ax) * ss(.235, .255, z_) * ss(.475, .455, z_); leg = sk(leg, 4)
Q, M, a_ = unroll(P, N, FL); k = np.argmin(np.linalg.norm(FL[0] - np.array([.365, -.185]), axis=1)); SH = (FL[0][k][0], FL[0][k][1], FL[1][k]); Ql, Ml = rigid(P, N, SH, FL[2][k]); Q = Q * (1 - leg[:, None]) + Ql * leg[:, None]; M = un(M * (1 - leg[:, None]) + Ml * leg[:, None]); Q[:, 2] -= f0
def fore(z, y, x): q, _ = rigid(np.array([[x, y, z]], float), np.zeros((1, 3)), SH, FL[2][k]); q[:, 2] -= f0; return q[0]
F.update(Q=Q, M=M, I=I, leg=leg)
# ================================================================ the rear half
R = piece('srear', 18000); P, N, I = R['P'], R['N'], R['I']; z_, y_, x_ = P[:, 2], P[:, 1], P[:, 0]; ax = np.abs(x_)
RL = line([(.96, .115), (.80, .118), (.62, .095), (.42, .070), (.2, .058), (0, .062), (-.2, .068), (-.4, .078), (-.6, .082), (-.8, .070), (-.96, .03)]); sk = Skin(P, I)
I = I[~((N[I][:, :, 2].mean(1) > .8) & (P[I][:, :, 2].min(1) > .915))]
leg = np.maximum(ss(-.035, -.075, y_), ss(.100, .112, ax) * ss(.06, .0, y_)) * ss(.28, .31, z_) * ss(.72, .69, z_) * ss(.045, .062, ax); leg = sk(leg, 4)
Q, M, a_ = unroll(P, N, RL); k2 = np.argmin(np.abs(RL[0][:, 0] - .55)); HI_ = (RL[0][k2][0], RL[0][k2][1], RL[1][k2]); Ql, Ml = rigid(P, N, HI_, RL[2][k2]); Q = Q * (1 - leg[:, None]) + Ql * leg[:, None]; M = un(M * (1 - leg[:, None]) + Ml * leg[:, None]); R.update(Q=Q, M=M, I=I, leg=leg)
def hind(z, y, x): return rigid(np.array([[x, y, z]], float), np.zeros((1, 3)), HI_, RL[2][k2])[0][0]
# ================================================================ one even snake: every piece is given the girth the whole animal shall have there
def girth(s, Q, leg, c, n=60): # half width and the two half heights of the trunk along s, without spines, fins and legs
    b = np.linspace(s.min(), s.max(), n); w, u, d = np.full(n, np.nan), np.full(n, np.nan), np.full(n, np.nan); r = (b[1] - b[0]) * 1.3; ok = (leg < .05) & (fin(c) < .2)
    for i, v in enumerate(b):
        m = ok & (np.abs(s - v) < r)
        if m.sum() > 12: w[i] = np.percentile(np.abs(Q[m, 0]), 97); mm = m & (np.abs(Q[:, 0]) > .35 * w[i]); u[i] = np.percentile(Q[mm, 1], 98) if mm.sum() > 6 else np.nan; d[i] = -np.percentile(Q[m, 1], 1.5)
    f = lambda v: np.interp(b, b[~np.isnan(v)], np.convolve(np.pad(v[~np.isnan(v)], 3, 'edge'), np.ones(7) / 7, 'valid')); return b, f(w), f(u), f(d)
fb, fw, fu, fd = girth(F['Q'][:, 2], F['Q'], F['leg'], F['c']); rb, rw, ru, rd = girth(R['Q'][:, 2], R['Q'], R['leg'], R['c'])
print('front girth', [(round(a, 2), round(b, 3), round(c_, 3), round(d, 3)) for a, b, c_, d in list(zip(fb, fw, fu, fd))[::6]]); print('rear girth', [(round(a, 2), round(b, 3), round(c_, 3), round(d, 3)) for a, b, c_, d in list(zip(rb, rw, ru, rd))[::6]])
sz = lambda z: float(np.interp(-z, -FL[0][::-1, 0][::-1] if False else -FL[0][:, 0], FL[1])) - f0 # way along the trunk at a z of the sculpture (only behind the shoulders)
CUT, A0, B0 = sz(-.615), sz(-.045), sz(-.615); MIDS = 3; LEN = B0 - A0; OV = .045; NECK = headEnd - .075; rearAt = CUT + MIDS * LEN; R0 = R['Q'][:, 2].min() + .03
total = rearAt + (R['Q'][:, 2].max() - R0); print('cut', round(CUT, 3), 'a middle piece', round(LEN, 3), 'rear from', round(rearAt, 3), 'whole length', round(total - H['Q'][:, 2].min(), 3))
hipS = rearAt + HI_[2] - R0; shS = SH[2] - f0
WT = lambda s: np.interp(s, [0, NECK, shS - .22, shS, shS + .25, CUT, rearAt - .1, hipS, hipS + .25], [.10, .112, .128, .150, .140, .128, .122, .118, .098]); UT = lambda s: np.interp(s, [0, NECK, shS - .2, shS, shS + .25, CUT, rearAt - .1, hipS, hipS + .25], [.085, .095, .11, .135, .128, .122, .116, .108, .085]); DT = lambda s: np.interp(s, [0, NECK, shS - .2, shS, shS + .25, CUT, rearAt - .1, hipS, hipS + .25], [.10, .108, .125, .150, .145, .132, .124, .108, .088])
def swell(Q, leg, s, b, w, u, d, own, rear=False):
    o = Q.copy(); own = np.clip(own, b[0], b[-1]); kx = np.clip(WT(s) / np.interp(own, b, w), .75, 1.5); hu = np.interp(own, b, u); hd = np.interp(own, b, d); ku, kd = np.clip(UT(s) / hu, .75, 1.5), np.clip(DT(s) / hd, .75, 1.5)
    if rear: f = ss(hipS + .25, hipS + .05, s); kx, ku, kd = 1 + (kx - 1) * f, 1 + (ku - 1) * f, 1 + (kd - 1) * f
    up = Q[:, 1] > 0; top = np.minimum(Q[:, 1], hu); o[:, 0] = Q[:, 0] * kx; o[:, 1] = np.where(up, top * ku + np.maximum(Q[:, 1] - hu, 0), Q[:, 1] * kd); l = leg[:, None]; dx = np.sign(Q[:, 0]) * (WT(s) - np.interp(own, b, w)); rig = Q + np.c_[dx, -(DT(s) - hd) * .6, 0 * dx]; return o * (1 - l) + rig * l
lean = lambda Q, hu: 1.35 * np.maximum(Q[:, 1] - hu * .95, 0) # the spines lean back: a cut follows them, so that none is cut in half
def part(D, lo, hi, shift, b, w, u, d, rear=False, tuck=True): # one length of a sculpture, moved along the snake; its front edge goes in under the scales before it
    Q = D['Q'].copy(); own = Q[:, 2].copy(); hu = np.interp(np.clip(own, b[0], b[-1]), b, u); root = own - lean(Q, hu); I = D['I']; r = root[I]; keep = (r.max(1) > lo - OV) & (r.min(1) < hi); I = I[keep]; s = own + shift; Q = swell(Q, D['leg'], s, b, w, u, d, own, rear); Q[:, 2] = s
    if tuck: k_ = 1 - .10 * (1 - ss(lo - OV, lo + .05, own)) * (1 - D['leg']); Q[:, 0] *= k_; Q[:, 1] *= k_
    us, I = np.unique(I, return_inverse=True); I = I.reshape(-1, 3); return dict(Q=Q[us], M=D['M'][us], U=D['U'][us], I=I, leg=D['leg'][us], c=D['c'][us], own=own[us], hu=UT(s[us]))
parts_f = [part(F, NECK, CUT, 0., fb, fw, fu, fd)] + [part(F, A0, B0, (i + 1) * LEN - 0., fb, fw, fu, fd) for i in range(MIDS)]; part_r = part(R, R0, 9., rearAt - R0, rb, rw, ru, rd, True)
def join(L): o = {}; n = 0; II = []; [II.append(q['I'] + sum(len(p['Q']) for p in L[:i])) for i, q in enumerate(L)]; o = {k: np.concatenate([q[k] for q in L]) for k in L[0] if k != 'I'}; o['I'] = np.vstack(II); return o
A = join(parts_f); B_ = part_r
# ================================================================ bones
SP = .085; NB = int(np.ceil((total - .02) / SP)) + 1; sb = np.linspace(0, total - .02, NB); SP = sb[1] - sb[0]; O = {}; names, pos, par = [], [], []
def bone(n, p, parent=None): names.append(n); pos.append(np.array(p, float)); par.append(parent); O[n] = p = [float(v) for v in p]
W3 = lambda q: np.array([q[0], q[1], -q[2]]) # (x, h, s) -> the game's x, y, z
for i, v in enumerate(sb): bone('sp%02d' % i, (0, 0, -v))
bone('head', W3(to(.05, .25))); bone('jaw', W3(to(HZ, HY)), 'head')
for n, x in (('sL', .25), ('sR', -.25)): bone(n + 'a', W3(to(.23, -.10, x)), 'head'); bone(n + 'b', W3(to(.23, -.25, x)), n + 'a')
bone('sCa', W3(to(.66, -.28)), 'jaw'); bone('sCb', W3(to(.62, -.41)), 'sCa')
def near(s): return 'sp%02d' % int(np.clip(round(s / SP), 0, NB - 1))
LEGS = {}
def legs(nm, f, pts, off, girdle):
    for S_, g in (('L', 1), ('R', -1)):
        l = nm + S_; q = [f(z, y, x * g) + np.array([0, 0, off]) for z, y, x in pts]; d = np.sign(g) * (WT(q[0][2]) - .0); LEGS[l] = q
        for k_, v in zip('abct', q): bone(l + k_, W3(v), girdle if k_ == 'a' else l + 'abc'['abct'.index(k_) - 1])
        O[l + 'd'] = [float(v) for v in W3(q[3])]
legs('F', fore, [(.345, -.225, .150), (.375, -.375, .175), (.395, -.515, .175), (.378, -.60, .180)], 0., near(shS)); legs('H', hind, [(.56, .02, .105), (.60, -.065, .112), (.435, -.165, .110), (.37, -.25, .105)], rearAt - R0, near(hipS))
ib = {n: i for i, n in enumerate(names)}; pos = np.array(pos)
def spine(s): # a smooth hand-over from bone to bone
    W = np.zeros((len(s), len(names))); u = np.clip(s / SP, 0, NB - 1.0001); i = np.round(u).astype(int); f = u - i; w = np.c_[.5 * (.5 - f) ** 2, .75 - f ** 2, .5 * (.5 + f) ** 2]
    for k_ in (-1, 0, 1): np.add.at(W, (np.arange(len(s)), np.clip(i + k_, 0, NB - 1)), w[:, k_ + 1])
    return W
def limb(W, Q, leg, l): # along a leg, from joint to joint
    q = np.array(LEGS[l]); sd = 1 if l[1] == 'L' else -1; m = leg * ((Q[:, 0] * sd) > 0) * (np.abs(Q[:, 2] - q[0][2]) < .35); g = np.where(m > .002)[0]
    if not len(g): return
    seg = []; 
    for k_ in range(3): a, b = q[k_], q[k_ + 1]; t = np.clip(((Q[g] - a) @ (b - a)) / ((b - a) @ (b - a)), 0, 1); seg.append((np.linalg.norm(Q[g] - a - t[:, None] * (b - a), axis=1), t))
    D = np.stack([v[0] for v in seg], 1); w = np.exp(-(D - D.min(1, keepdims=True)) / .018); w /= w.sum(1, keepdims=True); L = np.zeros((len(g), 4)); L[:, :3] = w; toe = ss(.35, .95, seg[2][1]) * w[:, 2]; L[:, 3] = toe; L[:, 2] -= toe; W[g] *= (1 - m[g])[:, None]
    for k_, n in enumerate('abct'): W[g, ib[l + n]] += L[:, k_] * m[g]
def weigh(D, sides):
    sk_ = Skin(D['Q'], D['I']); hp = np.maximum(D['Q'][:, 1] - D['hu'] * .9, 0); W = spine(D['Q'][:, 2] - 1.0 * hp * (1 - D['leg'])) # a spine stands on the bone at its foot
    for l in sides: limb(W, D['Q'], D['leg'], l)
    return W / W.sum(1, keepdims=True)
WA, WB = weigh(A, ('FL', 'FR')), weigh(B_, ('HL', 'HR'))
WH = spine(np.maximum(H['Q'][:, 2], 0)); hh = 1 - ss(-.005, .060, H['Q'][:, 2] * (1 - stiff) + .0); hh = np.maximum(hh, stiff); WH *= (1 - hh)[:, None]; WH[:, ib['head']] += hh * (1 - H['jw']); WH[:, ib['jaw']] += hh * H['jw']
for n, m, y0, y1 in (('sL', H['side'] * (H['P'][:, 0] > .1), -.12, -.30), ('sR', H['side'] * (H['P'][:, 0] < -.1), -.12, -.30), ('sC', H['chin'], -.29, -.46)):
    t = ss(y0 + .03, y0 - .07, H['P'][:, 1]) * (m > 0); e = ss(y0 - .07, y1 - .06, H['P'][:, 1]); WH *= (1 - t)[:, None]; WH[:, ib[n + 'a']] += t * (1 - e); WH[:, ib[n + 'b']] += t * e
WH /= WH.sum(1, keepdims=True)
# ================================================================ what the shader wants to know: r flesh of the mouth, g skin of a fin, b ribs, a how far a fin may sway; UV2 = way along him, height over the back
def tell(D, W): hp = np.maximum(D['Q'][:, 1] - D['hu'] * .92, 0); sk_ = Skin(D['Q'], D['I']); g = sk_(fin(D['c']), 1); s = D['Q'][:, 2]; rib = ss(shS - .30, shS - .1, s) * ss(shS + .9, shS + .4, s) * (1 - D['leg']) * (hp < .01); tailfin = ss(total - .46, total - .40, s) * ss(.03, .07, np.abs(D['Q'][:, 1])); return np.c_[0 * g, g, rib, np.clip(np.maximum(hp / .16, tailfin * .5), 0, 1)], np.c_[s, hp]
CA, TA = tell(A, WA); CB, TB = tell(B_, WB); hp = np.maximum(H['Q'][:, 1] - .115, 0) * ss(-.02, .06, H['Q'][:, 2]) * (1 - stiff); CH = np.c_[H['deep'], Skin(H['P'], H['I'])(fin(H['c']), 1), 0 * hp, np.clip(hp / .16, 0, 1)]; TH = np.c_[H['Q'][:, 2], hp]
# ================================================================ one colour: the three pictures are brought together, skin with skin and belly with belly
def means(D): c = D['c']; w = warm(c); L = c.mean(1); sk_ = (w < .1) & (fin(c) < .05) & (L > .06) & (L < .5); be = (w > .5) & (L > .35) & (c[:, 2] > c[:, 0] * .6); return np.median(c[sk_], 0), np.median(c[be], 0)
mh, mf, mr_ = means(H), means(F), means(R); print('skin', mh[0].round(3), mf[0].round(3), mr_[0].round(3), 'belly', mh[1].round(3), mf[1].round(3), mr_[1].round(3)); WANT = (np.array([.085, .265, .330]), np.array([.80, .735, .62]))
def dye(a, m, k=.85): # what is ivory, what is fin and what is gold is judged from a soft picture, so that no scale is torn in two colours; the skin takes one blue and keeps its lights and shadows
    from scipy.ndimage import gaussian_filter as gf
    c = a.astype(float) / 255; b = np.stack([gf(c[..., i], 5) for i in range(3)], -1); L = b.mean(-1); ivory = ss(.03, .12, b[..., 0] - b[..., 2]) * ss(.36, .50, L); gold = ss(.16, .28, c[..., 0] - c[..., 2]) * ss(.20, .34, c[..., 0]); f = ss(1.30, 1.65, b[..., 1] / (b[..., 0] + .02)) * ss(.26, .38, b[..., 1]); w = np.maximum(ivory, gold * .9)[..., None]; f = f[..., None]
    l = c.mean(-1, keepdims=True); blue = WANT[0] * (l / m[0].mean()) ** 1.08; own = c * (WANT[0] / m[0]) ** k; skin = own * (1 - k) + blue * k; rim = (ss(.01, .07, c[..., 0] - c[..., 2]) * ss(.24, .40, c.mean(-1)))[..., None] * .55; skin = skin * (1 - rim) + np.clip(l * np.array([1.30, 1.02, .52]), 0, 1) * rim; # the worn edges of the scales are gold, as on his head
    shell = c * (WANT[1] / m[1]) ** (k * .8); o = skin * (1 - w) + shell * w; return np.clip((o * (1 - f) + c * f) * 255, 0, 255).astype('u1')
# ================================================================ out
def prim(D, W, C, T, mat, Q=None): Q = D['Q'] if Q is None else Q; w4 = np.argsort(-W, 1)[:, :4]; ww = np.take_along_axis(W, w4, 1); ww /= ww.sum(1, keepdims=True); M = D['M']; return dict(p=np.c_[Q[:, 0], Q[:, 1], -Q[:, 2]], n=np.c_[M[:, 0], M[:, 1], -M[:, 2]], u=D['U'], u2=T, c=C, i=D['I'][:, [0, 1, 2]], mat=mat, jt=w4, w=ww)
def flip(p): # the way round of every face must fit its normal
    a, b, c = (p['p'][p['i'][:, k]] for k in range(3)); f = np.cross(b - a, c - a); s = (f * p['n'][p['i']].sum(1)).sum(1); i = p['i'].copy(); i[s < 0] = i[s < 0][:, [0, 2, 1]]; p['i'] = i; return p
pr = [flip(prim(A, WA, CA, TA, 'front')), flip(prim(B_, WB, CB, TB, 'rear')), flip(prim(H, WH, CH, TH, 'head'))]
def txl(p): e = lambda k, a, b: p[k][p['i'][:, a]] - p[k][p['i'][:, b]]; a, b = e('u', 1, 0), e('u', 2, 0); return float(np.sqrt(np.abs(a[:, 0] * b[:, 1] - a[:, 1] * b[:, 0]).sum() / np.linalg.norm(np.cross(e('p', 1, 0), e('p', 2, 0)), axis=1).sum()))
O.update(bones=NB, step=float(SP), long=float(total), shoulder=float(shS), hip=float(hipS), nose=[float(v) for v in W3(to(.94, .24))], maw=[float(v) for v in W3(to(.72, .05))], eye=[float(v) for v in W3(to(eye[2], eye[1], eye[0]))], bite=[-.49, .17], texel=[txl(p) for p in pr], girth=[[float(s), float(WT(s)), float(UT(s)), float(DT(s))] for s in np.linspace(0, total, 40)], girdle=[near(shS), near(hipS)])
G = Glb(); [G.mat(k, baseColorFactor=[1, 1, 1, 1]) for k in ('front', 'rear', 'head')]
for i, n in enumerate(names): r = pos[names.index(par[i])] if par[i] else np.zeros(3); d = dict(name=n, translation=[round(float(v), 6) for v in pos[i] - r]); ch = [k for k, y in enumerate(par) if y == n]; d.update(dict(children=ch) if ch else {}); G.j['nodes'].append(d)
ibm = np.tile(np.eye(4), (len(names), 1, 1)); ibm[:, 3, :3] = -pos; me = G.mesh('serpent', pr, node=False); G.j['skins'] = [dict(joints=list(range(len(names))), inverseBindMatrices=G.acc(ibm.reshape(-1, 16), 'MAT4'))]; G.j['nodes'].append(dict(name='body', mesh=me, skin=0)); G.j['scenes'][0]['nodes'] = [i for i in range(len(names)) if not par[i]] + [len(names)]
if __name__ == '__main__':
    G.save(GAME + '/things/serpent.glb'); json.dump(O, open(GAME + '/things/serpent.json', 'w'))
    for D, m, n, px in ((H, mh, 'h', 2048), (F, mf, 'f', 1024), (R, mr_, 'r', 1024)):
        Image.fromarray(dye(D['a'], m, .55 if n == 'h' else .85)).save(GAME + f'/tex/serpent_{n}c.webp', quality=92); b = Image.fromarray(D['b'], 'RGBA') if D['b'].shape[2] == 4 else Image.fromarray(D['b']); b = b.resize((px, px), Image.LANCZOS) if px != b.size[0] else b; b.save(GAME + f'/tex/serpent_{n}n.webp', quality=92, exact=True)
    print(sum(len(p['i']) for p in pr), 'faces', [len(p['i']) for p in pr], len(names), 'bones')

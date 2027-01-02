"""The open hand of the Moralith in which Asa stands (watch.gd): laid down flat, the arm bent into the sea -> things/keeper_hand.glb, tex/keeper_hand_c/n.webp.   python tools/keeper_hand.py <folder with mhand.glb> <game folder>
Local to it: y = 0 is the palm, +z where the fingers point, one unit = one metre."""
import sys, os, numpy as np
from PIL import Image
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__))); from glb import Glb
HERE = os.path.dirname(os.path.abspath(__file__)); src = open(HERE + '/sculpt.py').read(); exec(src[:src.index('def old(')].replace("SRC, GAME = sys.argv[1:3]; ONLY = sys.argv[3:]", "ONLY = []").replace('os.path.abspath(__file__)', "HERE + '/x'"))
SRC, GAME = sys.argv[1:3]; SIZE = 5.4; F, T = 16000, 2048; k = f'{SRC}/mhand_{F}_{T}.npz'
if not os.path.exists(k):
    p, n, u, i, c, nm, mr = load(SRC + '/mhand.glb'); l = thin(p, n, i, F); q, n2, u2, t, a, b = bake((p.astype(float), n.astype(float), u.astype(float), i.astype(int), c, nm, mr), l, T); np.savez(k, q=q, n=n2, u=u2, t=t, a=np.asarray(a), b=np.asarray(b))
z = np.load(k); P, N, U, I = z['q'].astype(float), z['n'].astype(float), z['u'].astype(float), z['t'].astype(int); a = np.asarray(z['a']); h = a.shape[0]
col = a[np.clip((U[:, 1] * h).astype(int), 0, h - 1), np.clip((U[:, 0] * h).astype(int), 0, h - 1)][:, :3] / 255.; pale = (col[:, 0] > col[:, 2] * 1.1) & (col.mean(1) > .55) & (N[:, 2] > .5)
ss = lambda a_, b_, x: (lambda t_: t_ * t_ * (3 - 2 * t_))(np.clip((x - a_) / (b_ - a_), 0, 1))
mid = np.median(P[pale & (P[:, 1] > -.25)], 0); near = np.linalg.norm(P - mid, axis=1) < .28; near &= pale; M = P[near] - P[near].mean(0); nr = np.linalg.svd(M, full_matrices=False)[2][2]; nr *= np.sign(nr[2]); end = P[P[:, 1] < P[:, 1].min() + .12].mean(0); ar = end - mid; ar -= nr * (ar @ nr); ar /= np.linalg.norm(ar); ac = np.cross(nr, -ar)
print('palm', mid.round(3), 'up', nr.round(3), 'arm', ar.round(3), 'long', round(float((end - mid) @ ar), 3), 'across', np.ptp(P @ ac).round(3))
Q = np.c_[(P - mid) @ ac, (P - mid) @ nr, -(P - mid) @ ar]; R = np.c_[N @ ac, N @ nr, -N @ ar] # x across, y up, z to the fingers
Q[:, 1] -= np.median(Q[near, 1])
# the palm is laid level: what bends it over its whole width is taken out, its plates and folds stay
fl = lambda x, z_: np.c_[np.ones(len(x)), x, z_, x * x, x * z_, z_ * z_, x ** 3, x * x * z_, x * z_ * z_, z_ ** 3]; r = np.hypot(Q[:, 0], Q[:, 2]); tp = (r < .50) & (R[:, 1] > .35)
for _ in range(3): cf = np.linalg.lstsq(fl(Q[tp, 0], Q[tp, 2]), Q[tp, 1], rcond=None)[0]; x_, z2 = Q[:, 0] * np.minimum(1, .50 / np.maximum(r, 1e-6)), Q[:, 2] * np.minimum(1, .50 / np.maximum(r, 1e-6)); Q[:, 1] -= fl(x_, z2) @ cf * (1 - .55 * ss(.5, 1.1, r))
# behind the wrist the arm goes down into the sea
W0, LEN, ANG = -.42, .42, np.radians(46); s = np.clip(W0 - Q[:, 2], 0, None); th = np.minimum(s / LEN, 1) * ANG; rad = LEN / ANG; down = np.where(s < LEN, rad * (1 - np.cos(th)), rad * (1 - np.cos(ANG)) + (s - LEN) * np.sin(ANG)); back = np.where(s < LEN, rad * np.sin(th), rad * np.sin(ANG) + (s - LEN) * np.cos(ANG))
y = Q[:, 1].copy(); on = s > 0; Q[on, 2] = W0 - back[on] - y[on] * np.sin(th[on]) ; Q[on, 1] = -down[on] + y[on] * np.cos(th[on]); ny, nz = R[:, 1].copy(), R[:, 2].copy(); R[on, 1] = ny[on] * np.cos(th[on]) + nz[on] * np.sin(th[on]); R[on, 2] = nz[on] * np.cos(th[on]) - ny[on] * np.sin(th[on])
Q *= SIZE; print('box', Q.min(0).round(2), Q.max(0).round(2)); r = np.hypot(Q[:, 0], Q[:, 2]); top = (r < 2.2) & (R[:, 1] > .5); print('palm height', np.percentile(Q[top, 1], [2, 20, 50, 80, 98]).round(2))
b = z['b'].astype('u1'); Image.fromarray(z['a'].astype('u1')).save(GAME + '/tex/keeper_hand_c.webp', quality=90); Image.fromarray(np.dstack([b[..., 0], b[..., 1], b[..., 2], np.maximum(b[..., 3], 3)]) if b.shape[2] > 3 else b).save(GAME + '/tex/keeper_hand_n.webp', quality=92, exact=True)
g = Glb(); g.mesh('keeper_hand', [dict(p=Q, n=R, u=U, c=np.zeros((len(Q), 4)), i=I, mat='hand')]); g.save(GAME + '/things/keeper_hand.glb'); print(len(Q), len(I))

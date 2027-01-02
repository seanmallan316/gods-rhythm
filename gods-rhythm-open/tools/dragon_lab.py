#!/usr/bin/env python3
"""The dragon lab: measures how the dragon moves, from what UmbralView wrote down.
  pops    sudden jerks: when, which part, how much worse than usual
  stiff   parts that hardly bend against the part before them
  chain   does a movement run through neck, tail and wing with a delay (a whip), or all at once (a board)
  feet    how far a planted foot slides
usage: dragon_lab.py dir what..."""
import sys, numpy as np
CH = {'neck': ['chest','neck1','neck2','neck3','head'], 'tail': ['tl00','tl05','tl10','tl15','tl20','tl27'], 'wing': ['wLa','wLb','fL200','fL204','fL207'], 'trunk': ['hip','spine','chest']}
def ang(a, b): # how the line from a to b turns: degrees, over time
    d = b - a; d = d / np.linalg.norm(d, axis=1, keepdims=True); return d
def run(D, w):
    N = [l.split()[0] for l in open(f'{D}/{w}.txt')]; A = np.fromfile(f'{D}/{w}.bin', np.float32).astype(float).reshape(-1, len(N) * 3 + 9); P = A[:, :len(N) * 3].reshape(len(A), -1, 3); M = A[:, len(N) * 3:]; ix = {n: i for i, n in enumerate(N)}; dt = 1 / 60; P = P[10:]; M = M[10:]
    print(f'== {w}  {len(P)*dt:.1f} s')
    c, s = np.cos(-M[:, 4]), np.sin(-M[:, 4]); R = P - P[:, [ix['hip']]]; Q = np.stack([c[:, None] * R[..., 0] + s[:, None] * R[..., 2], R[..., 1], -s[:, None] * R[..., 0] + c[:, None] * R[..., 2]], -1)
    ac = np.linalg.norm(np.diff(Q, 2, axis=0), axis=2) / dt**2; jk = np.linalg.norm(np.diff(Q, 3, axis=0), axis=2) / dt**3
    hip = P[:, ix['hip']]; hj = np.linalg.norm(np.diff(hip, 3, axis=0), axis=1) / dt**3; jk[:, ix['hip']] = hj
    J = jk * dt**3 * 100; med = np.percentile(J, 90, axis=0); bad = np.where(J > np.maximum(3.0, med * 4), J, 0); seen = []; cnt = (bad.max(1) > 0).sum(); print(f'  jolts in {cnt} of {len(J)} frames')
    for t in np.argsort(-bad.max(1)):
        if bad[t].max() == 0 or len(seen) > 5: break
        if all(abs(t - q) > 10 for q in seen): seen.append(t); o = np.argsort(-bad[t])[:5]; print(f'  {t*dt+.19:5.2f}s ' + ', '.join(f'{N[i]} {bad[t,i]:.0f}cm' for i in o))
    if '-q' in sys.argv: CH_ = {}
    else: CH_ = CH
    for n, L in CH_.items():
        L = [x for x in L if x in ix]; D_ = [ang(Q[:, ix[a]], Q[:, ix[b]]) for a, b in zip(L, L[1:])]; out = []
        for i, d in enumerate(D_):
            m = d.mean(0); m /= np.linalg.norm(m); sw = np.degrees(np.arccos(np.clip(d @ m, -1, 1))); e = np.degrees(np.arccos(np.clip((d * D_[i - 1]).sum(1), -1, 1))) if i else None; bend = np.ptp(e) if i else 0; lag = ''
            if i:
                a0 = D_[i - 1] - D_[i - 1].mean(0); b0 = d - m; k = 40; best = max(range(0, k), key=lambda q: (a0[:len(a0) - q] * b0[q:]).sum() / (len(a0) - q)); lag = f' lag {best*dt:.2f}s'
            out.append(f'{L[i]}>{L[i+1]} swings {np.percentile(sw,97)*2:.0f} bends {bend:.0f}{lag}')
        print(f'  {n}: ' + ' | '.join(out))
    fl = []
    for j, l in enumerate(['HL', 'FL', 'HR', 'FR']):
        g = M[:, j] > .5; t = P[:, ix[l + 't']]; worst = 0; tot = 0; i = 0
        while i < len(g):
            if g[i]:
                k = i
                while k < len(g) and g[k]: k += 1
                if k - i > 6: q = t[i + 2:k - 1]; d = np.linalg.norm((q - q[0])[:, [0, 2]], axis=1).max(); worst = max(worst, d)
                i = k
            else: i += 1
        if g.any(): fl.append(f'{l} {worst:.2f} m')
    print('  planted feet slide at most: ' + ', '.join(fl))
for w in [x for x in sys.argv[2:] if x != '-q']: run(sys.argv[1], w)

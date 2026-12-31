"""Raises the roads and the squares of the villages a hand's breadth above the land: lift.py <world folder> -> lift.bin (which corner of the land, how much). Feet and wheels go on the raised land, the ground is drawn as it was: between the two stand the stones (scripts/road.gd).
Keep the rules of open() here and there the same"""
import sys, numpy as np, cv2, json
exec(open(__file__.replace('lift.py', 'grade.py')).read().split("X = np.linspace")[0]); g2 = cv2.imdecode(np.fromfile(O + '/ground2.bin', 'u1'), 1)[..., ::-1]; n = g2.shape[0]; wl = np.fromfile(O + '/water.bin', '<u2').reshape(1536, 1536).repeat(2, 0).repeat(2, 1) * K - 120.; lake = (wl > -119) & (wl > H - .3)
cob = cv2.resize(g2[..., 2].astype('f4') / 255., (3072, 3072), interpolation=cv2.INTER_LINEAR); A = np.zeros((3072, 3072), 'f4')
for a, b, L in W['roads']:
    P = line(L); u, v = ((P[:, 0] + 3072) / 2).astype(int), ((P[:, 1] + 3072) / 2).astype(int); ok = (cob[v, u] < .42) & (H[v, u] > .55) & ~lake[v, u] & (np.hypot(P[:, 0] + 2330, P[:, 1] + 582) > 16) & (np.hypot(P[:, 0] - 2330, P[:, 1] + 1866) > 29); e = np.zeros(len(P)); r = 0.
    for s in (1, -1): # it begins and ends as a ramp
        r = 0.
        for i in range(len(P))[::s]: r = min(r + .22, 1.) if ok[i] else 0.; e[i] = r if s == 1 else min(e[i], r)
    for i in np.nonzero(e > 0)[0]:
        x, y = (P[i] + 3072) / 2; k = 3; q = slice(int(y) - k, int(y) + k + 2), slice(int(x) - k, int(x) + k + 2); yy, xx = np.mgrid[q]; D = np.hypot(xx - x, yy - y) * 2; A[q] = np.maximum(A[q], np.clip((4.4 - D) / 1.6, 0, 1) * .12 * e[i])
A = np.maximum(A, .09 * np.clip((cob - .30) / .15, 0, 1)); A[lake | (H < .4)] = 0; q = np.round(A / K).astype('u4'); i = np.nonzero(q.ravel())[0]; np.stack([i.astype('<u4'), q.ravel()[i]], 1).astype('<u4').tofile(O + '/lift.bin'); print(len(i), 'corners raised, highest %.2f m' % (q.max() * K))

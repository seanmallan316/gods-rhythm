"""Paints the sea chart of the open world from its own ground: map_art.py <map_raw.png> <world folder> <out.webp>"""
import sys, json, cv2, numpy as np
I = cv2.imread(sys.argv[1]).astype('f4') / 255; J = json.load(open(sys.argv[2] + '/world.json')); N = J['size']; h = np.fromfile(sys.argv[2] + '/height.bin', '<u2').reshape(N, N).astype('f4') / 65535 * J['hrange'] + J['hmin']; h = cv2.resize(h, (1536, 1536), interpolation=cv2.INTER_AREA); land = (h > 0).astype('f4'); rng = np.random.default_rng(1)
p = cv2.bilateralFilter((I * 255).astype('u1'), 9, 40, 9); p = cv2.pyrMeanShiftFiltering(p, 7, 16).astype('f4') / 255
paper = np.array([.68, .82, .92]) * (1 + .05 * cv2.GaussianBlur(rng.normal(size=(1536, 1536)).astype('f4'), (0, 0), 6)[..., None] * 8) * (1 + .03 * rng.normal(size=(1536, 1536, 1)))
g = p.mean(2, keepdims=True); L = p * .74 + g * .12 + np.array([.10, .16, .18]); d = cv2.distanceTransform((1 - land).astype('u1'), cv2.DIST_L2, 5)
sea = paper * np.array([.98, 1.0, 1.0])[None, None]; w = np.exp(-d / 30)[..., None]; sea = sea * (1 - w * .5) + np.array([.80, .78, .52]) * w * .5
for k in (9, 21, 37): sea = sea * (1 - .35 * np.exp(-((d - k) / 1.1) ** 2)[..., None])
o = np.where(land[..., None] > .5, L, sea); e = cv2.GaussianBlur(np.abs(cv2.Laplacian(cv2.GaussianBlur(land, (0, 0), 1.2), cv2.CV_32F)), (0, 0), .9); o = o * (1 - np.clip(e * 14, 0, .85)[..., None]) + np.array([.10, .20, .32]) * np.clip(e * 14, 0, .85)[..., None]
s = lambda v: (int((v + 3072) / 4))
o = np.ascontiguousarray((np.clip(o, 0, 1) * 255).astype('u1'))
for a, b, q in J['roads']: P = np.array([[s(x), s(z)] for x, z, _ in q]); [cv2.line(o, tuple(P[i]), tuple(P[i + 1]), (60, 92, 140), 2, cv2.LINE_AA) for i in range(0, len(P) - 1) if i % 3 < 2]
v = np.hypot(*np.meshgrid(np.linspace(-1, 1, 1536), np.linspace(-1, 1, 1536))); o = (o * (1 - np.clip(v - .75, 0, 1)[..., None] * .55)).astype('u1'); cv2.imwrite(sys.argv[3], o, [cv2.IMWRITE_WEBP_QUALITY, 90]); cv2.imwrite('/tmp/map_small.png', cv2.resize(o, (900, 900), interpolation=3))

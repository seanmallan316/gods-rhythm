"""Slopes picture and height bounds for the streamed ground: post.py <world folder>"""
import sys, json, numpy as np, cv2
O = sys.argv[1]; J = json.load(open(O + '/world.json')); N, C = J['size'], J['cell']; h = np.fromfile(O + '/height.bin', '<u2').reshape(N, N).astype('f4') / 65535 * J['hrange'] + J['hmin']
g = cv2.GaussianBlur(h, (0, 0), .7); gx = (np.roll(g, -1, 1) - np.roll(g, 1, 1)) / (2 * C); gz = (np.roll(g, -1, 0) - np.roll(g, 1, 0)) / (2 * C); l = np.sqrt(gx * gx + gz * gz + 1); im = np.zeros((N, N, 3), 'u1'); im[..., 2] = np.round((-gx / l * .5 + .5) * 255); im[..., 1] = np.round((-gz / l * .5 + .5) * 255); im[..., 0] = np.round(1 / l * 255); cv2.imwrite(O + '/slope.png', im)
L = 24; n = N // L; p = np.pad(h, ((0, 1), (0, 1)), 'edge'); lo = np.zeros((n, n), 'f4'); hi = lo.copy()
for a in range(n):
    for b in range(n): q = p[a * L:a * L + L + 1, b * L:b * L + L + 1]; lo[a, b] = q.min(); hi[a, b] = q.max()
o = []
while True:
    o.append(np.stack([lo, hi], -1).astype('<f4').tobytes())
    if len(lo) <= 4: break
    f = lambda A, r: r(r(A.reshape(len(A) // 2, 2, len(A) // 2, 2), 3), 1); lo, hi = f(lo, np.min), f(hi, np.max)
open(O + '/bounds.bin', 'wb').write(b''.join(o)); print(len(o), 'levels')

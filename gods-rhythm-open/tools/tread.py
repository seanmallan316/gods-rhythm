"""Trodden earth round every place between the villages, so that no grass hides it: tread.py <world folder>. Run after wilds.py; running it again changes nothing"""
import cv2, json, shutil, sys, numpy as np
W = sys.argv[1]; g = cv2.imread(W + '/ground.png', -1); R = {'chime': 8.5, 'echo': 5.5, 'wagon': 5.0, 'rest': 6.5, 'race': 4.0, 'farm': 5.0, 'hare': 0, 'shard': 0}; rng = np.random.default_rng(5); n = cv2.GaussianBlur(rng.random(g.shape[:2]).astype('f4'), (0, 0), 1.2); n = (n - n.mean()) / n.std()
def spot(x, z, r):
    u, v = (x + 3072) / 4 - .5, (z + 3072) / 4 - .5; a, b = int(u), int(v); s = slice(b - 5, b + 7), slice(a - 5, a + 7); yy, xx = np.mgrid[s]; d = np.hypot(xx - u, yy - v) * 4 - n[s] * .7; k = np.clip((r + 2.2 - d) / 3.4, 0, 1) * 255; g[s][..., 2] = np.maximum(g[s][..., 2], k.astype('u1'))
for q in json.load(open(W + '/wilds.json')):
    r = R.get(q['t'], 5.5)
    if r: spot(q['x'], q['z'], r)
    if q['t'] in ('q_bells', 'q_map', 'q_fires'): [spot(i[0], i[1], 3.0) for i in q['items']]
cv2.imwrite(W + '/ground.png', g); shutil.copy(W + '/ground.png', W + '/ground.bin')

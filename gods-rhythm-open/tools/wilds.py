"""Fills the land between the villages: wilds.py <world folder> <poi.json from the game>. Writes wilds.json (what stands where) and way.bin (how hard each 16 m of land is to walk, for the guiding light)"""
import json, sys, numpy as np, cv2
O, POI = sys.argv[1:3]; J = json.load(open(O + '/world.json')); N, C = J['size'], J['cell']; H = np.fromfile(O + '/height.bin', '<u2').reshape(N, N).astype('f4') * 0.009765774013885 - 120; W = np.fromfile(O + '/water.bin', '<u2').reshape(1536, 1536); poi = json.load(open(POI)); rng = np.random.default_rng(12)
G = 8; h = H[::4, ::4]; M = h.shape[0]; wet = cv2.dilate((W[::2, ::2] > 0).astype('u1'), np.ones((3, 3), 'u1')) > 0
def disk(r): k = int(np.ceil(r / G)); y, x = np.mgrid[-k:k + 1, -k:k + 1]; return (np.hypot(x, y) * G <= r + 1).astype('u1')
def span(r): return cv2.dilate(h, disk(r)) - cv2.erode(h, disk(r))
gx = cv2.Sobel(h, cv2.CV_32F, 1, 0) / 64; gz = cv2.Sobel(h, cv2.CV_32F, 0, 1) / 64; slope = np.hypot(gx, gz); sea = cv2.dilate((h < 1.6).astype('u1'), np.ones((3, 3), 'u1')) > 0
rd = np.ones((M, M), 'u1'); R = {}
for a, b, r in J['roads']: r = np.array(r)[:, :2]; R[a + '-' + b] = r; cv2.polylines(rd, [((r + 3072) / G).round().astype('i4')], False, 0, 1)
road = cv2.distanceTransform(rd, cv2.DIST_L2, 5) * G
PT = [(q[1], q[2], k) for k in poi for q in poi[k]]; towns = [(J['places'][k][0], J['places'][k][2]) for k in ('home', 'amber', 'seavil', 'frostvil', 'fortress', 'organ')]
X, Z = np.meshgrid(np.arange(M) * G - 3072, np.arange(M) * G - 3072); D = np.full((M, M), 1e9)
def mark(x, z): global D; D = np.minimum(D, np.hypot(X - x, Z - z))
for x, z, k in PT: mark(x, z)
T = np.min([np.hypot(X - x, Z - z) for x, z in towns], 0); ok = ~sea & ~wet & (T > 85) & (h < 400); flat8 = ok & (span(8) < 2.2); flat16 = ok & (span(16) < 3.4)
# all that can be walked to from home (or, on an island, from its shrine)
walk = (~sea & (slope < 1.0)).astype('u1'); _, lab = cv2.connectedComponents(walk, connectivity=8); good = {lab[int((q[2] + 3072) / G), int((q[1] + 3072) / G)] for q in poi['shrines']} - {0}; reach = np.isin(lab, list(good)); flat8 &= reach; flat16 &= reach
S = []; ids = {}
def y(x, z): u, v = (x + 3072) / C, (z + 3072) / C; i, j = int(u), int(v); u -= i; v -= j; return float((H[j, i] * (1 - u) + H[j, i + 1] * u) * (1 - v) + (H[j + 1, i] * (1 - u) + H[j + 1, i + 1] * u) * v)
def snap(x, z, mask, far=90., gap=0.): # the best ground near a wished place
    s = np.hypot(X - x, Z - z) + np.where(mask, 0, 1e6) + np.where(D < gap, 300, 0) + slope * 40; j, i = np.unravel_index(np.argmin(s), s.shape); assert s[j, i] < 1e6; return float(X[j, i]), float(Z[j, i])
def add(t, x, z, **o): ids[t] = ids.get(t, 0) + 1; q = dict(k=f'{t}{ids[t]}', t=t, x=round(x, 1), z=round(z, 1), **o); S.append(q); mark(x, z); return q
def along(n, f, off=11.): r = R[n]; q = np.r_[0, np.cumsum(np.hypot(*np.diff(r, axis=0).T))]; s = f * q[-1]; p = np.array([np.interp(s, q, r[:, i]) for i in (0, 1)]); d = np.array([np.interp(min(s + 6, q[-1]), q, r[:, i]) for i in (0, 1)]) - p; d /= np.hypot(*d) + 1e-6; return p + np.array([-d[1], d[0]]) * off, float(np.arctan2(*(p - (p + np.array([-d[1], d[0]]) * off))))
def around(x, z, n, lo, hi, mask=None, apart=26., like=None): # places to look for things
    m = reach & ~sea & ~wet & (slope < .7) if mask is None else mask; d = np.hypot(X - x, Z - z); c = np.argwhere(m & (d > lo) & (d < hi)); rng.shuffle(c); o = []
    if like is not None: c = sorted(c.tolist(), key=lambda q: -like[q[0], q[1]])
    for j, i in c:
        p = (float(X[j, i]) + rng.uniform(-2, 2), float(Z[j, i]) + rng.uniform(-2, 2))
        if all(np.hypot(p[0] - q[0], p[1] - q[1]) > apart for q in o): o.append(p)
        if len(o) == n: break
    return [[round(a, 1), round(b, 1)] for a, b in o]
def trail(x, z, n, step, turn=.5): # a way over the land that a hare or a runner could take
    best = None
    for t in range(60):
        a = rng.uniform(0, 2 * np.pi); p = [(x, z)]; bad = 0
        for i in range(n):
            c = []
            for da in np.linspace(-turn, turn, 9):
                q = (p[-1][0] + np.sin(a + da) * step, p[-1][1] + np.cos(a + da) * step); j, k = int((q[1] + 3072) / G), int((q[0] + 3072) / G)
                if 2 < j < M - 2 and 2 < k < M - 2 and reach[j, k] and not sea[j, k] and not wet[j, k]: c.append((abs(y(*q) - y(*p[-1])) / step + slope[j, k] * .6 + abs(da) * .12 + rng.uniform(0, .10), da, q))
            if not c: bad = 1; break
            m = min(c); a += m[1]; p.append(m[2]); bad += max(0, m[0] - .5)
        if len(p) == n + 1 and (best is None or bad < best[0]): best = (bad, p)
        if best and best[0] < .02: break
    return [[round(a, 1), round(b, 1)] for a, b in best[1][1:]] if best else None
def person(t, n, f, **o): (x, z), ry = along(n, f); x, z = snap(x, z, flat8); return add(t, x, z, **o)
# ---- people with a trouble of their own
q = person('q_sacks', 'lake-mill', .42); q['items'] = around(q['x'], q['z'], 3, 34, 85)
q = person('q_cats', 'home-stone', .42); q['items'] = around(q['x'], q['z'], 3, 34, 80)
q = person('q_blooms', 'cave-warden', .40); q['items'] = around(q['x'], q['z'], 5, 26, 95, apart=20)
q = person('q_light', 'lookout-seavil', .74); q['items'] = around(1392, 1010, 3, 40, 340, (h > 1.7) & (h < 4.5) & (slope < .5) & ~wet, 90)
q = person('q_bells', 'lake-circle', .90); q['items'] = around(60, -190, 4, 120, 360, flat8, 190)
q = person('q_ambush', 'mill-arch', .38)
q = person('q_map', 'home-ruins', .42); q['items'] = around(q['x'], q['z'], 4, 150, 900, reach & (span(24) < 9) & (h > cv2.dilate(h, disk(48)) - 1.2) & (h > 14), 230, h)
q = person('q_fires', 'pass_-frostvil', .20); q['items'] = [[round(v, 1) for v in snap(*along('pass_-frostvil', f, 6.)[0], reach & (slope < .6))] for f in (.36, .52, .68)]
q = person('q_sword', 'stone-darach', .52); q['items'] = [[-806.0, 992.0]]
q = person('q_fruit', 'seavil-palms', .52); q['items'] = around(q['x'], q['z'], 4, 30, 110)
for n, f in (('home-lookout', .38), ('home-stone', .70), ('lake-mill', .78), ('lookout-seavil', .40), ('lake-circle', .42), ('mill-arch', .74), ('pass_-frostvil', .47), ('frostvil-peak', .40)): (x, z), _ = along(n, f, 13.); add('echo', *snap(x, z, flat8))
# ---- then: wherever it is emptiest. first along the roads
near = flat16 & (road > 9) & (road < 30); kinds = ['wagon', 'farm', 'chime', 'rest', 'race', 'wagon', 'rest', 'hare']; i = 0; lim = dict(wagon=10, farm=8, chime=9, rest=9, race=9, hare=9)
def big(t): return flat16 & (span(24) < 4.2) if t == 'farm' else flat16 if t in ('chime', 'wagon') else flat8
def fill(mask, least, most):
    global i
    while most > 0:
        t = kinds[i % len(kinds)]; i += 1
        if all(ids.get(k, 0) >= lim[k] for k in lim): return
        if ids.get(t, 0) >= lim[t]: continue
        m = mask & big(t); s = np.where(m, D, -1); j, k = np.unravel_index(np.argmax(s), s.shape)
        if s[j, k] < least: 
            if t != 'farm' or not (mask.any()): return
            lim['farm'] = ids.get('farm', 0); continue
        x, z = float(X[j, k]), float(Z[j, k]); o = {}
        if t == 'race': r = trail(x, z, 9, 24.); o = dict(rings=r)
        if t == 'hare': r = trail(x, z, 9, 19., .9); o = dict(path=r)
        if t in ('race', 'hare') and not r: D[j, k] = 0; continue
        add(t, x, z, **o); most -= 1
fill(near, 95, 34); lim = {k: v + 3 for k, v in lim.items()}; lim['rest'] -= 3; lim['wagon'] -= 1; fill(flat8, 150, 40)
# small shining things in what is left
while ids.get('shard', 0) < 60:
    s = np.where(ok & reach & (slope < .6), D, -1); j, k = np.unravel_index(np.argmax(s), s.shape)
    if s[j, k] < 95: break
    add('shard', float(X[j, k]), float(Z[j, k]))
for q in S: q['y'] = round(y(q['x'], q['z']), 2)
json.dump(S, open(O + '/wilds.json', 'w'), separators=(',', ':')); print(ids, len(S)); land = h > 1.6
print('further than 120/200 m from anything:', [round(float((D[land] > k).mean()), 2) for k in (120, 200)], 'on land one can walk:', [round(float((D[reach] > k).mean()), 2) for k in (120, 200)])
for n, r in R.items(): v = ((r + 3072) / G).astype(int).clip(0, M - 1); e = np.minimum(D, T)[v[:, 1], v[:, 0]]; print(n, f'{100 * (e > 90).mean():.0f}% empty')
# ---- the ground as the guiding light sees it: 1 a road, up to 60 a cliff, 0 not to be crossed
g = cv2.resize(slope, (384, 384), interpolation=cv2.INTER_AREA); r = cv2.resize(road, (384, 384), interpolation=cv2.INTER_AREA); hh = cv2.erode(h, np.ones((2, 2), 'u1'))[::2, ::2]; w = cv2.resize(wet.astype('f4'), (384, 384), interpolation=cv2.INTER_AREA); c = np.where(r < 11, 1, 2.2 + np.clip(g, 0, 3) ** 1.5 * 22); c = np.where((w > .5) & (r > 9), c + 14, c); c = np.where(hh < -1.2, 0, c); c.clip(0, 60).round().astype('u1').tofile(O + '/way.bin')
im = cv2.resize(cv2.imread(O + '/wash.png'), (1536, 1536)); im[cv2.resize(h, (1536, 1536)) < 0] = (150, 110, 60); P = lambda x, z: (int((x + 3072) / 4), int((z + 3072) / 4))
for n, r in R.items(): cv2.polylines(im, [((r + 3072) / 4).astype('i4')], False, (120, 220, 255), 2)
for x, z, k in PT: cv2.circle(im, P(x, z), 5, (90, 90, 90), -1)
col = dict(echo=(255, 200, 60), wagon=(40, 40, 230), farm=(255, 255, 255), chime=(255, 60, 220), rest=(0, 160, 255), race=(0, 255, 120), hare=(180, 230, 255), shard=(255, 255, 0))
for q in S:
    c = col.get(q['t'], (0, 215, 255)); cv2.circle(im, P(q['x'], q['z']), 4 if q['t'] == 'shard' else 9, c, -1); cv2.circle(im, P(q['x'], q['z']), 4 if q['t'] == 'shard' else 9, (0, 0, 0), 1)
    for a, b in q.get('items', []) + q.get('rings', []) + q.get('path', []): cv2.circle(im, P(a, b), 2, c, -1)
    if q['t'] != 'shard': cv2.putText(im, q['t'].replace('q_', '!'), (P(q['x'], q['z'])[0] + 10, P(q['x'], q['z'])[1] + 4), 0, .42, (0, 0, 0), 2); cv2.putText(im, q['t'].replace('q_', '!'), (P(q['x'], q['z'])[0] + 10, P(q['x'], q['z'])[1] + 4), 0, .42, (255, 255, 255), 1)
cv2.imwrite(POI.replace('poi.json', 'wilds.png'), im)

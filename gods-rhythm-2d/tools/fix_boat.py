# the boat's backing shells were thinned so far that they cut through the planks and the sail: tuck them in
import struct, json, sys, numpy as np
f = sys.argv[1]; d = bytearray(open(f, 'rb').read()); n = struct.unpack('<I', d[:4])[0]; J = json.loads(d[4:4+n]); q = J['m']['boat']
if q.get('fixed'): sys.exit('already done')
v = np.frombuffer(d, dtype=[('p', '<i2', 4), ('n', 'i1', 4), ('c', 'u1', 4)], count=q['v'], offset=4+n+q['vo']).copy(); T = np.frombuffer(d, '<u4', q['i'], 4+n+J['vb']+q['io']).reshape(-1, 3)
key = {}; w = np.array([key.setdefault(tuple(p), len(key)) for p in v['p'][:, :3].tolist()]); par = list(range(len(key)))
def root(a):
    while par[a] != a: par[a] = par[par[a]]; a = par[a]
    return a
for t in T:
    a, b, c = (root(w[k]) for k in t); par[b] = a; c = root(c); par[c] = root(a)
R = np.array([root(w[t[0]]) for t in T]); P = v['p'][:, :3] * q['s']
strokes = []
for r in set(R.tolist()):
    m = R == r; I = np.unique(T[m]); lo, hi = P[I].min(0), P[I].max(0); med = np.median(v['c'][I][:, :3], 0)
    if m.sum() < 60 and hi[0] - lo[0] > 90 and hi[2] - lo[2] > 34:   # outer and inner shell of the hull
        P[I, 2] *= .80 if med[0] > 200 else .84; P[I, 0] = P[I, 0] * .95; P[I, 1] = 12 + (P[I, 1] - 12) * .86 + 1.5
        if med[0] > 200: v['c'][I, :3] = [74, 22, 18]
        print('shell', m.sum(), med)
    elif 40 < m.sum() < 60 and hi[1] > 110 and hi[0] - lo[0] > 50: s = 1 if lo[2] > 2.2 else -1; P[I, 2] += .0 if s > 0 else -1.1; print('sail', s, lo, hi)
    elif m.sum() > 15 and lo[1] > 70 and hi[1] < 100 and hi[0] - lo[0] > 40 and med.max() < 60: strokes.append((round(hi[1]), lo[2], I))
strokes.sort(key=lambda t: t[:2]); print('lines', len(strokes))
for i, t in enumerate(strokes): P[t[2], 2] += .7 if i & 1 else -1.7   # one set before the cloth, one behind
v['p'][:, :3] = np.round(P / q['s']); q['fixed'] = 1; h = json.dumps(J).encode(); h += b' ' * (-len(h) % 4); b = v.tobytes(); o = 4 + n + q['vo']
body = bytes(d[4+n:o]) + b + bytes(d[o+len(b):]); open(f, 'wb').write(struct.pack('<I', len(h)) + h + body); print('ok', len(body))

"""Levels the land under tents, towers, fires and the like, so that nothing stands over a gap: level.py <placed.json from the bot> <world folder> [- <height.bin before the first run>]. Never changes the land by more than 2.2 m"""
import json, sys, base64, numpy as np
D = json.load(open(sys.argv[1])); f = sys.argv[2] + '/height.bin'; raw = np.fromfile(f, '<u2').reshape(3072, 3072); K = 0.009765774013885; H = raw * K - 120; W0 = np.fromfile(sys.argv[2] + '/water.bin', '<u2').reshape(1536, 1536).repeat(2, 0).repeat(2, 1) > 0
def ground(x, z): u, v = (x + 3072) / 2, (z + 3072) / 2; i = u.astype(int); j = v.astype(int); u = u - i; v = v - j; return (H[j, i] * (1 - u) + H[j, i + 1] * u) * (1 - v) + (H[j + 1, i] * (1 - u) + H[j + 1, i + 1] * u) * v
KIND = 'tent watchtower door_stone campfire stall0 stall2 shrine crates pumpkins ringstone oak5_0 well bench home0 home1 home2 sea0 sea1 sea2 frost0 frost1 frost2 amberh0 amberh1 amberh2'.split(); B = {n: np.frombuffer(base64.b64decode(D['m'][n]), '<f4').reshape(-1, 3) for n in D['m'] if n in KIND}; B = {n: p[p[:, 1] < p[:, 1].min() + .25] for n, p in B.items()}
S = np.zeros_like(H); T = np.zeros_like(H); M = np.zeros_like(H); n_ = 0
for n, t in D['p']:
    if n not in B: continue
    m = np.array(t[:9]).reshape(3, 3); o = np.array(t[9:]); w = B[n] @ m + o; e = np.percentile(w[:, 1] - ground(w[:, 0], w[:, 2]), 97) - max(0, o[1] - ground(o[:1], o[2:3])[0])
    if e < .18 or o[1] < 1.2: continue
    r = np.hypot(w[:, 0] - o[0], w[:, 2] - o[2]).max() + 1.6; far = r + 4 + 2.2 * e; n_ += 1; u, v = (o[0] + 3072) / 2, (o[2] + 3072) / 2; k = int(far / 2) + 2; s = slice(int(v) - k, int(v) + k + 1), slice(int(u) - k, int(u) + k + 1); yy, xx = np.mgrid[s]; d = np.hypot(xx - u, yy - v) * 2; q = np.clip((far - d) / (far - r), 0, 1); q = q * q * (3 - 2 * q)
    y = ground(o[:1], o[2:3])[0]; p = q ** 3; S[s] += p; T[s] += p * y; M[s] = np.maximum(M[s], q)
a = M > 0; a &= ~W0; H[a] = H[a] * (1 - M[a]) + T[a] / np.maximum(S[a], 1e-9) * M[a]; base = np.fromfile(sys.argv[4], '<u2').reshape(3072, 3072) * K - 120 if len(sys.argv) > 4 else raw * K - 120; H = np.clip(H, base - 2.2, base + 2.2); new = np.round((H + 120) / K).clip(0, 65535).astype('<u2'); new[~a] = raw[~a]; new.tofile(f); print(n_, 'places levelled,', int(a.sum()), 'cells, most', round(float(np.abs((new.astype(int) - raw.astype(int)) * K).max()), 2), 'm')
# what grows there comes along
H = new * K - 120
import struct
s = sys.argv[2] + '/scatter.bin'; d = bytearray(open(s, 'rb').read()); k = struct.unpack('<I', d[:4])[0]; R = np.frombuffer(d, '<f4', offset=4 + k).reshape(-1, 8); x = R[:, 0].copy(); z = R[:, 2].copy(); after = ground(x, z); H = raw * K - 120; dy = after - ground(x, z); R = np.array(R); R[:, 1] += dy.astype('f4'); d[4 + k:] = R.tobytes(); open(s, 'wb').write(d); print((np.abs(dy) > .02).sum(), 'plants moved')

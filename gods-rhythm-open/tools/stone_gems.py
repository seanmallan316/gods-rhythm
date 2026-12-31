"""The four gems of the Singing Stone in the colours of the four notes, dark at the rim and lit from above: stone_gems.py things/stone.glb"""
import json, struct, sys, numpy as np
f = sys.argv[1]; d = bytearray(open(f, 'rb').read()); n = struct.unpack('<I', d[12:16])[0]; j = json.loads(d[20:20+n]); o = 28 + n; p = j['meshes'][0]['primitives'][0]['attributes']
def view(i, t, k): a = j['accessors'][i]; v = j['bufferViews'][a['bufferView']]; return np.frombuffer(d, t, a['count'] * k, o + v.get('byteOffset', 0) + a.get('byteOffset', 0)).reshape(-1, k)
P = view(p['POSITION'], '<f4', 3); C = view(p['COLOR_0'], '<u2', 4); r = np.where((C[:, 0] > C[:, 1] * 2.) & (C[:, 0] > 29000))[0]; y = P[r, 1]; k = np.digitize(y, [1.92, 2.56, 3.21])
for g, c in enumerate([(.20, .80, .35), (.18, .45, .98), (1., .72, .14), (.96, .22, .20)]): # G C T A from below
    q = r[k == g]; Q = P[q]; m = (Q.min(0) + Q.max(0)) / 2; h = (Q.max(0) - Q.min(0)) / 2; e = np.hypot((Q[:, 0] - m[0]) / h[0], (Q[:, 1] - m[1]) / h[1]).clip(0, 1); l = 1.15 - .85 * e ** 2 + .35 * (Q[:, 1] - m[1]) / h[1]; w = np.clip(.55 - np.hypot((Q[:, 0] - m[0]) / h[0] - .25, (Q[:, 1] - m[1]) / h[1] - .4), 0, 1)
    C[q, :3] = (np.clip(np.array(c) * l[:, None] + w[:, None], .03, 1) * 65000).astype('u2')
open(f, 'wb').write(d)

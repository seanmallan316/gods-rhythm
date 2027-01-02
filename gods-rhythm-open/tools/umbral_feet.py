"""The Umbralith's hind paws go (everything below the iron ring); scripts/talons.gd gives him the feet of an eagle in their place.
usage: python umbral_feet.py umbral_before.glb umbral.glb"""
import json, struct, sys, numpy as np
f = bytearray(open(sys.argv[1], 'rb').read()); n = struct.unpack('<I', f[12:16])[0]; j = json.loads(f[20:20+n]); base = 28 + n
T = {5121: np.uint8, 5123: np.uint16, 5126: np.float32, 5125: np.uint32}; K = {'SCALAR': 1, 'VEC2': 2, 'VEC3': 3, 'VEC4': 4}
def acc(i):
    a = j['accessors'][i]; v = j['bufferViews'][a['bufferView']]; o = base + v.get('byteOffset', 0) + a.get('byteOffset', 0); k = K[a['type']]; c = T[a['componentType']]; s = v.get('byteStride', 0) or np.dtype(c).itemsize * k
    return np.stack([np.frombuffer(f, c, k, o + s * q) for q in range(a['count'])]), o
names = [j['nodes'][q]['name'] for q in j['skins'][0]['joints']]; p = j['meshes'][0]['primitives'][0]
P, _ = acc(p['attributes']['POSITION']); J, _ = acc(p['attributes']['JOINTS_0']); W, _ = acc(p['attributes']['WEIGHTS_0']); W = W.astype(float); W /= W.sum(1, keepdims=True); I, o = acc(p['indices']); I = I.ravel().reshape(-1, 3).copy(); gone = 0
foot = np.zeros(len(P), bool)
for l in ['HLc', 'HRc', 'HLt', 'HRt']: foot |= (W * (J == names.index(l))).sum(1) > .3
cut = foot & (P[:, 1] < .078); t = cut[I].all(1); gone = t.sum(); I[t] = 0
b = I.ravel().tobytes(); f[o:o+len(b)] = b; open(sys.argv[2], 'wb').write(f); print('triangles taken away', gone)

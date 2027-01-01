"""How Asa's hands lie on the Helix: the first finger of each hand on an inner key, the ring finger on an outer one, the long finger waits between them, the thumbs hold it from below.
   grip.py <people folder>: reads hands.glb (tools/hands.py made it), writes hands.json anew"""
import sys, os, json, numpy as np
OUT = sys.argv[1]; HERE = os.path.dirname(os.path.abspath(__file__)); src = open(HERE + '/hands.py').read(); from scipy.optimize import least_squares
import struct
K = .1045; CT = {5126: '<f4', 5123: '<u2', 5125: '<u4', 5121: 'u1'}; NC = dict(SCALAR=1, VEC2=2, VEC3=3, VEC4=4); d = open(OUT + '/hands.glb', 'rb').read(); n = struct.unpack('<I', d[12:16])[0]; j = json.loads(d[20:20 + n]); b = d[28 + n:]
def acc(i): a = j['accessors'][i]; v = j['bufferViews'][a['bufferView']]; k = NC[a['type']]; return np.frombuffer(b, CT[a['componentType']], a['count'] * k, v.get('byteOffset', 0) + a.get('byteOffset', 0)).reshape(-1, k)
A = next(m for m in j['meshes'] if m['name'] == 'handR')['primitives'][0]['attributes']; Q = acc(A['POSITION']).astype(float) / K; P0 = np.c_[Q[:, 0] - .11, Q[:, 2] - .56, -Q[:, 1]]; N0 = acc(A['NORMAL']).astype(float)
a = src[src.index('XY = dict('):src.index('# ---- the nails must')].replace("W0[2] = mid(W0[:2], .12)[2]", "W0[2] = 0."); N0 = np.c_[N0[:, 0], N0[:, 2], -N0[:, 1]]; exec(a)
TOP = .0330; IN, OUT_ = .0245, .0795 # the keys of the new Helix
b_ = src[src.index('# ---- bending'):src.index('json.dump(dict(wrist')]; i = b_.index('TOP = .0330; GOAL'); e = b_.index('\n', i)
b_ = b_[:i] + "TOP = .0330; GOAL = dict(index=((-IN, TOP + .004, .004), (0, -1, -.35)), middle=((-.0535, TOP + .0085, .012), (0, -1, -.35)), ring=((-OUT_, TOP + .004, .000), (0, -1, -.35)), pinky=((-.1050, .0270, -.0140), (0, -1, -.3)), thumb=((-.0260, .0060, -.0400), (.45, -.15, .85)))" + b_[e:]
b_ = b_.replace("WE = dict(index=3., middle=3., ring=2.2, pinky=1.8, thumb=1.6)", "WE = dict(index=3., middle=1.6, ring=3., pinky=1.2, thumb=1.3)").replace("for f in ('index', 'middle'):\n", "for f in ('index', 'ring'):\n").replace("for f in ('ring', 'pinky'): pose[f] = dict(rest", "for f in ('middle', 'pinky'): pose[f] = dict(rest").replace("('press', -.0085, 0), ('lift', .0130, .003)", "('press', -.0060, 0), ('lift', .0130, .003)").replace("TOP + .004 + dy, .001 + dz", "TOP + .004 + dy, GOAL[f][0][2] + dz")
exec(b_); json.dump(dict(wrist=dict(p=[float(v) for v in c], q=quat(R)), pose=pose, top=TOP, keys=[-OUT_, -IN, IN, OUT_]), open(OUT + '/hands.json', 'w'))

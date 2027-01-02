"""The Tidelance, which the Moralith gives Asa -> game/things/tidelance.glb, game/tex/tidelance_c.webp, tidelance_n.webp.   python tools/tidelance.py <folder with tide3d.glb> <game folder>   (node with meshoptimizer on NODE_PATH: thin.js)
Thinned for a phone, its grip laid at the middle of his hand. Colour, alpha: 1 the living heart of water, .5 what light comes through (the fins), 0 the rest."""
import sys, os, io, json, struct, subprocess, tempfile, numpy as np
from PIL import Image
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__))); from glb import Glb
SRC, GAME = sys.argv[1:3]; FACES = 11000; SIZE = .80; GRIP = -.085; CT = {5126: '<f4', 5123: '<u2', 5125: '<u4'}; NC = dict(SCALAR=1, VEC2=2, VEC3=3)
d = open(SRC + '/tide3d.glb', 'rb').read(); n = struct.unpack('<I', d[12:16])[0]; j = json.loads(d[20:20 + n]); b = d[28 + n:]
def acc(i): a = j['accessors'][i]; v = j['bufferViews'][a['bufferView']]; k = NC[a['type']]; return np.frombuffer(b, CT[a['componentType']], a['count'] * k, v.get('byteOffset', 0) + a.get('byteOffset', 0)).reshape(-1, k)
def pic(t): im = j['images'][j['textures'][t['index']]['source']]; v = j['bufferViews'][im['bufferView']]; return Image.open(io.BytesIO(b[v.get('byteOffset', 0):v.get('byteOffset', 0) + v['byteLength']])).convert('RGB')
p = j['meshes'][0]['primitives'][0]; A = p['attributes']; m = j['materials'][0]; P = acc(A['POSITION']).astype('f8'); N = acc(A['NORMAL']).astype('f8'); U = acc(A['TEXCOORD_0']).astype('f8'); I = acc(p['indices']).reshape(-1, 3).astype('i8')
with tempfile.TemporaryDirectory() as t:
    P.astype('<f4').tofile(t + '/p.bin'); np.c_[U, N].astype('<f4').tofile(t + '/a.bin'); I.astype('<u4').tofile(t + '/i.bin'); json.dump(dict(faces=FACES, mode='near'), open(t + '/job.json', 'w')); subprocess.run(['node', os.path.join(os.path.dirname(os.path.abspath(__file__)), 'thin.js'), t], check=True); I = np.fromfile(t + '/o.bin', '<u4').reshape(-1, 3).astype('i8')
k = np.unique(I); r = np.zeros(len(P), 'i8'); r[k] = np.arange(len(k)); P, N, U, I = P[k], N[k], U[k], r[I]
c = pic(m['pbrMetallicRoughness']['baseColorTexture']); col = np.asarray(c).astype('f4') / 255; h, w = col.shape[:2]; s = col[np.clip((U[:, 1] % 1 * h).astype(int), 0, h - 1), np.clip((U[:, 0] % 1 * w).astype(int), 0, w - 1)]
teal = np.clip((np.minimum(s[:, 1], s[:, 2]) - s[:, 0] - .12) / .15, 0, 1); heart = (np.linalg.norm(P - [0, .532, 0], axis=1) < .085) & (np.hypot(P[:, 0], P[:, 1] - .532) < .068) & (teal > .5) & (np.abs(P[:, 2]) > .02)
fin = (P[:, 1] > .16) & (P[:, 1] < .36) & (np.abs(P[:, 0]) > .045) & (teal > .5); a = np.where(heart, 1., np.where(fin, .5, 0.)); print('heart', heart.sum(), 'fins', fin.sum(), 'faces', len(I), 'points', len(P))
P = (P - [0, GRIP, 0]) * SIZE; g = Glb(); g.mesh('tide', [dict(p=P, n=N, u=U, c=np.c_[np.ones((len(P), 3)), a], i=I, mat='tide')]); g.save(GAME + '/things/tidelance.glb'); print(P.min(0), P.max(0))
c.resize((1024, 1024), Image.LANCZOS).save(GAME + '/tex/tidelance_c.webp', quality=92); nm = np.asarray(pic(m['normalTexture']).resize((1024, 1024), Image.LANCZOS)); mr = np.asarray(pic(m['pbrMetallicRoughness']['metallicRoughnessTexture']).resize((1024, 1024), Image.LANCZOS))
Image.fromarray(np.dstack([nm[..., 0], nm[..., 1], mr[..., 1], np.maximum(mr[..., 2], 3)]), 'RGBA').save(GAME + '/tex/tidelance_n.webp', quality=92, exact=True)

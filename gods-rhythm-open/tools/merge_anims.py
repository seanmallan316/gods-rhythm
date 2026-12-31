"""One file per character: model, skeleton and every clip. merge_anims.py <rigs folder> <clips folder> <out folder> [name,name...]
   Clips keep turning of every joint, and only the hips keep their place; steps forward are taken out and written to clips.json"""
import sys, json, struct, os, glob, io, numpy as np
from PIL import Image
RIG, CL, OUT = sys.argv[1:4]; os.makedirs(OUT, exist_ok=True); CT = {5126: ('<f4', 4), 5123: ('<u2', 2), 5125: ('<u4', 4), 5121: ('u1', 1)}; NC = dict(SCALAR=1, VEC2=2, VEC3=3, VEC4=4, MAT4=16)
def load(f): d = open(f, 'rb').read(); n = struct.unpack('<I', d[12:16])[0]; j = json.loads(d[20:20+n]); return j, d[28+n:]
def acc(j, b, i): a = j['accessors'][i]; v = j['bufferViews'][a['bufferView']]; t, s = CT[a['componentType']]; k = NC[a['type']]; o = v.get('byteOffset', 0) + a.get('byteOffset', 0); return np.frombuffer(b, t, a['count'] * k, o).reshape(-1, k).copy()
def mend_husk(j, b):
    """The rig took the end of the husk's driftwood club for its right foot. Give the leg its own foot back, and the club to the hand."""
    b = bytearray(b); pr = j['meshes'][0]['primitives'][0]; sk = j['skins'][0]; nm = [j['nodes'][x]['name'] for x in sk['joints']]; ix = {n: i for i, n in enumerate(nm)}; P = acc(j, b, pr['attributes']['POSITION']); J = acc(j, b, pr['attributes']['JOINTS_0']); W = acc(j, b, pr['attributes']['WEIGHTS_0']); ib = acc(j, b, sk['inverseBindMatrices']).reshape(-1, 4, 4); G = np.array([np.linalg.inv(m.T) for m in ib])
    club = (P[:, 0] < -.1) & (P[:, 1] < .80) & ((P[:, 2] > .17) | ((P[:, 2] > .02) & (P[:, 1] > .34) & (P[:, 0] < -.40)))
    at = dict(RightLeg=[-.25, .55, -.17], RightFoot=[-.29, .20, -.25], RightToeBase=[-.32, .06, -.07]); tip = np.array([-.34, .03, .06]); pos = {k: np.array(v, 'f8') for k, v in at.items()}; pos['RightUpLeg'] = G[ix['RightUpLeg']][:3, 3]; ch = ['RightUpLeg', 'RightLeg', 'RightFoot', 'RightToeBase']; end = [pos['RightLeg'], pos['RightFoot'], pos['RightToeBase'], tip]
    leg = np.isin(J, [ix[c] for c in ch]); mv = (leg * W).sum(1) > .3; mv &= ~club
    d = []
    for c, e in zip(ch, end): a = pos[c]; v = e - a; t = np.clip(((P - a) @ v) / (v @ v), 0, 1); d.append(np.linalg.norm(P - a - t[:, None] * v, axis=1))
    w = 1 / (np.array(d).T + .015) ** 5; w /= w.sum(1, keepdims=True); hip = (P[:, 1] > .80); hj = J.copy(); hw = W.copy(); hj[mv] = [ix[c] for c in ch]; hw[mv] = w[mv]; keep = mv & hip; hj[keep] = J[keep]; hw[keep] = W[keep]; hj[club] = [ix['RightHand'], 0, 0, 0]; hw[club] = [1, 0, 0, 0]
    for c, e in zip(ch[1:], end[1:]): # turn each bone to its true direction, keep its roll
        g = G[ix[c]].copy(); sc = np.linalg.norm(g[:3, 1]); y = g[:3, 1] / sc; v = (e - pos[c]) / np.linalg.norm(e - pos[c]); x = np.cross(y, v); co = y @ v; K = np.array([[0, -x[2], x[1]], [x[2], 0, -x[0]], [-x[1], x[0], 0]]); g[:3, :3] = (np.eye(3) + K + K @ K / max(1 + co, 1e-3)) @ g[:3, :3]; g[:3, 3] = pos[c]; G[ix[c]] = g
    for a, c in zip(ch, ch[1:]): t = np.linalg.inv(G[ix[a]]) @ np.append(pos[c], 1); j['nodes'][sk['joints'][ix[c]]]['translation'] = [float(v) for v in t[:3]]; print('husk', c, t[:3].round(1))
    def put(i, a): c = j['accessors'][i]; v = j['bufferViews'][c['bufferView']]; o = v.get('byteOffset', 0) + c.get('byteOffset', 0); r = a.astype(CT[c['componentType']][0]).tobytes(); b[o:o + len(r)] = r
    put(pr['attributes']['JOINTS_0'], hj); put(pr['attributes']['WEIGHTS_0'], hw); put(sk['inverseBindMatrices'], np.array([np.linalg.inv(g).T for g in G]).reshape(-1, 16)); return bytes(b)
LOOP = set('idle idleb breathe walk run sprint runfast swim swimidle climb climbdown climbl climbr ladder push carry talk listen sleep crouch sit hangidle combatidle walk2 wave cheer show freed fall charge'.split())
info = {}
CAST = dict(asa='asa2_rig', marigold='marigold_rig', teodor='teodor_rig', pip='pip_rig', captain='captain_rig', tamsin='tamsin_rig', wick='wick_rig', oyo='oyo_rig', elder='elder_rig', spirit='spirit_rig', husk='husk_rig', warden='warden_rig', sentry='sentry_rig', maestro='maestro_rig')
if len(sys.argv) > 4: CAST = {w: w + '_rig' for w in sys.argv[4].split(',')}; info = json.load(open(OUT + '/clips.json')) # only these, beside the others
for who, rig in CAST.items():
    j, b = load(f'{RIG}/{rig}.glb'); b = mend_husk(j, b) if who == 'husk' else b; body = bytearray(b); names = {n.get('name'): i for i, n in enumerate(j['nodes'])}; j['animations'] = []; info[who] = {}
    # a smaller picture
    im = j['images'][0]; v = j['bufferViews'][im['bufferView']]; pic = Image.open(io.BytesIO(b[v.get('byteOffset', 0):v.get('byteOffset', 0) + v['byteLength']])).convert('RGB'); sz = 2048 if who == 'asa' else 1024; pic = pic.resize((sz, sz), Image.LANCZOS) if pic.width > sz else pic; q = io.BytesIO(); pic.save(q, 'JPEG', quality=90); q = q.getvalue()
    keep = [i for i in range(len(j['bufferViews'])) if any(a.get('bufferView') == i for a in [j['accessors'][x] for m in j['meshes'] for p in m['primitives'] for x in list(p['attributes'].values()) + [p['indices']]] + [j['accessors'][s['inverseBindMatrices']] for s in j['skins']])]
    nb = bytearray(); mp = {}; views = []
    for i in keep: v = dict(j['bufferViews'][i]); o = v.get('byteOffset', 0); mp[i] = len(views); nb += b'\0' * (-len(nb) % 4); v['byteOffset'] = len(nb); nb += b[o:o + v['byteLength']]; views.append(v)
    ua = sorted({x for m in j['meshes'] for p in m['primitives'] for x in list(p['attributes'].values()) + [p['indices']]} | {s['inverseBindMatrices'] for s in j['skins']}); am = {a: i for i, a in enumerate(ua)}; A = [dict(j['accessors'][a]) for a in ua]
    for a in A: a['bufferView'] = mp[a['bufferView']]
    for m in j['meshes']:
        for p in m['primitives']: p['attributes'] = {k: am[x] for k, x in p['attributes'].items()}; p['indices'] = am[p['indices']]
    for s in j['skins']: s['inverseBindMatrices'] = am[s['inverseBindMatrices']]
    nb += b'\0' * (-len(nb) % 4); views.append(dict(buffer=0, byteOffset=len(nb), byteLength=len(q))); nb += q; j['images'] = [dict(bufferView=len(views) - 1, mimeType='image/jpeg', name=who)]
    for mt in j['materials']: mt.pop('normalTexture', None); mt.pop('emissiveTexture', None); mt.pop('emissiveFactor', None); mt['pbrMetallicRoughness'].pop('metallicRoughnessTexture', None); mt['pbrMetallicRoughness'].update(metallicFactor=0, roughnessFactor=.8)
    j['textures'] = [dict(source=0, sampler=0)]; j['samplers'] = [dict(magFilter=9729, minFilter=9987)]
    for mt in j['materials']: mt['pbrMetallicRoughness']['baseColorTexture'] = dict(index=0)
    def add(a, typ, mm=False):
        global nb_dummy
        a = np.asarray(a, '<f4'); nb.extend(b'\0' * (-len(nb) % 4)); views.append(dict(buffer=0, byteOffset=len(nb), byteLength=a.nbytes)); nb.extend(a.tobytes()); d = dict(bufferView=len(views) - 1, componentType=5126, count=len(a), type=typ)
        if mm: d['min'] = [float(a.min())]; d['max'] = [float(a.max())]
        A.append(d); return len(A) - 1
    files = [(os.path.basename(f)[len(who) + 1:-4], f) for f in sorted(glob.glob(f'{CL}/{who}_*.glb'))]; w = 'asa' if who == 'asa' else who; files += [('walk', f'{RIG}/{w}_walk.glb'), ('run', f'{RIG}/{w}_run.glb')]
    hipn = [n for n in names if n and n.lower() == 'hips'][0]; hs = None
    for cn, f in files:
        c, cb = load(f); an = c['animations'][0]; S = []; H = []; tin = {}; dur = 0
        for ch in an['channels']:
            sm = an['samplers'][ch['sampler']]; nm = c['nodes'][ch['target']['node']]['name']; pth = ch['target']['path']
            if nm not in names or pth == 'scale' or (pth == 'translation' and nm != hipn): continue
            t, y = acc(c, cb, sm['input']).ravel(), acc(c, cb, sm['output']); dur = max(dur, float(t[-1]))
            if pth == 'translation':
                k = np.linspace(0, 1, len(y)); d = y[-1] - y[0]; info[who][cn] = dict(move=[round(float(v), 4) for v in d], hip=[round(float(v), 4) for v in y[0]])
                if cn in LOOP: y[:, [0, 2]] -= np.outer(k, d[[0, 2]]); y[:, 1] -= k * d[1] * (cn[:5] == 'climb' or cn == 'ladder')
                else: y[:, [0, 2]] = y[0, [0, 2]] + (y[:, [0, 2]] - y[0, [0, 2]]) * 0
            key = (len(t), round(float(t[-1]), 3)); 
            if key not in tin: tin[key] = add(t[:, None], 'SCALAR', True)
            S.append(dict(input=tin[key], output=add(y, 'VEC3' if pth == 'translation' else 'VEC4'), interpolation='LINEAR')); H.append(dict(sampler=len(S) - 1, target=dict(node=names[nm], path=pth)))
        info[who].setdefault(cn, {})['len'] = round(dur, 3); info[who][cn]['loop'] = int(cn in LOOP); j['animations'].append(dict(name=cn, channels=H, samplers=S))
    j['accessors'] = A; j['bufferViews'] = views; nb += b'\0' * (-len(nb) % 4); j['buffers'] = [dict(byteLength=len(nb))]; h = json.dumps(j, separators=(',', ':')).encode(); h += b' ' * (-len(h) % 4); open(f'{OUT}/{who}.glb', 'wb').write(b'glTF' + struct.pack('<II', 2, 28 + len(h) + len(nb)) + struct.pack('<I', len(h)) + b'JSON' + h + struct.pack('<I', len(nb)) + b'BIN\0' + nb); print(who, len(files), 'clips', len(nb) // 1024, 'KB', [n.get('scale') for n in j['nodes'] if n.get('name') == 'Armature'])
json.dump(info, open(f'{OUT}/clips.json', 'w'), separators=(',', ':'))

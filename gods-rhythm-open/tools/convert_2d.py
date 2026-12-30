"""Brings the animals, weapons, boat, Song Tree and Singing Stone over from the 2D game's own files: convert_2d.py <2d assets> <out>"""
import sys, json, struct, io, numpy as np; from glb import Glb; from PIL import Image
A, O = sys.argv[1:3]
def rd(f): d = open(f'{A}/{f}', 'rb').read(); n = struct.unpack('<I', d[:4])[0]; return json.loads(d[4:4+n]), d[4+n:]
def jpg(im, q=90): b = io.BytesIO(); im.convert('RGB').save(b, 'JPEG', quality=q); return b.getvalue()
UP = dict(spine='hip', chest='spine', neck='chest', head='neck', jaw='head', FLa='chest', FRa='chest', HLa='hip', HRa='hip', t1='hip', t2='t1', t3='t2', t4='t3', eL='head', eR='head', wLa='chest', wLb='wLa', wLc='wLb', wRa='chest', wRb='wRa', wRc='wRb')
for a in 'FL FR HL HR'.split(): UP[a + 'b'] = a + 'a'; UP[a + 'c'] = a + 'b'
BN = 'hip spine chest neck head jaw FLa FLb FLc FRa FRb FRc HLa HLb HLc HRa HRb HRc t1 t2 t3 t4 eL eR wLa wLb wLc wRa wRb wRc'.split()
DT = np.dtype([('p', '<i2', 3), ('k', 'u1'), ('z', 'u1'), ('n', 'i1', 3), ('y', 'i1'), ('b', 'u1', 4), ('w', 'u1', 4), ('u', '<u2', 2), ('c', 'u1', 4), ('d', 'u1', 4)])
j, b = rd('beasts.bin'); ART = Image.open(f'{A}/beasts.webp')
for bi, (n, q) in enumerate(j['m'].items()):
    v = np.frombuffer(b, DT, q['v'], q['vo']); t = np.frombuffer(b, '<u2', q['i'], j['vb'] + q['io']).reshape(-1, 3).astype(int); print(n, DT.itemsize, 'p', v['p'].min(0), v['p'].max(0), 'k', np.unique(v['k'])[:9], 'z', np.unique(v['z'])[:5], 'uv', v['u'].min(0) / 65535, v['u'].max(0) / 65535)
    J = q['J']; top = max(x[1] for x in J.values()); p = v['p'] / 16384.; u = v['u'] / 65535.; lo = np.array([bi % 2, bi // 2]) / 2; W, H = ART.size; im = ART.crop((int(lo[0] * W), int(lo[1] * H), int((lo[0] + .5) * W), int((lo[1] + .5) * H)))
    G = Glb(); tx = G.picture(jpg(im), 'image/jpeg'); G.mat('beast', baseColorTexture=dict(index=tx)); nb = [x for x in BN if x in J]; ids = {x: i for i, x in enumerate(nb)}; mp = np.array([ids.get(x, 0) for x in BN] + [0] * 226)
    for x in nb: r = J[UP[x]] if x in UP else [0, 0, 0]; G.j['nodes'].append(dict(name=x, translation=[round(J[x][k] - r[k], 5) for k in range(3)], children=[ids[y] for y in nb if UP.get(y) == x]))
    for x in G.j['nodes']: 
        if not x['children']: del x['children']
    ib = np.tile(np.eye(4), (len(nb), 1, 1)); 
    for x in nb: ib[ids[x], 3, :3] = -np.array(J[x])
    w = v['w'] / 255.; w = w / np.maximum(w.sum(1, keepdims=True), 1e-6); m = G.mesh(n, [dict(p=p, n=v['n'] / 127., i=t.ravel(), u=u, jt=mp[v['b']], w=w, mat='beast')], node=False); G.j['skins'] = [dict(joints=list(range(len(nb))), inverseBindMatrices=G.acc(ib.reshape(-1, 16), 'MAT4'))]; G.j['nodes'].append(dict(name='body', mesh=m, skin=0)); G.j['scenes'][0]['nodes'] = [ids['hip'], len(nb)]; G.save(f'{O}/{n}.glb'); json.dump(J, open(f'{O}/{n}.json', 'w'))
j, b = rd('arms.bin'); D2 = np.dtype([('p', '<i2', 3), ('n', 'i1', 3), ('x', 'i1'), ('u', '<u2', 2), ('c', 'u1', 4)]); G = Glb(); tx = G.picture(jpg(Image.open(f'{A}/arms_c.webp').resize((1536, 1024), 3)), 'image/jpeg'); G.mat('arms', baseColorTexture=dict(index=tx))
for n, q in j['m'].items(): v = np.frombuffer(b, D2, q['v'], q['vo']); t = np.frombuffer(b, '<u2', q['i'], j['vb'] + q['io']); p = v['p'] / 16384.; print(n, p.min(0).round(2), p.max(0).round(2)); G.mesh(n, [dict(p=p, n=v['n'] / 127., i=t.astype(int), u=v['u'] / 65535., mat='arms')])
G.save(f'{O}/arms.glb'); j, b = rd('props3d.bin'); D3 = np.dtype([('p', '<i2', 4), ('n', 'i1', 4), ('c', 'u1', 4)])
for n, q in j['m'].items(): v = np.frombuffer(b, D3, q['v'], q['vo']); t = np.frombuffer(b, '<u4', q['i'], j['vb'] + q['io']).astype(int); G = Glb(); p = v['p'][:, :3] * q['s']; k = dict(boat=1 / 20., songtree=1 / 13., stone=1 / 18.)[n]; c = np.column_stack([v['c'][:, :3] / 255., v['p'][:, 3] > 0]); print(n, (p.min(0) * k).round(2), (p.max(0) * k).round(2)); G.mesh(n, [dict(p=p * k, n=v['n'][:, :3] / 127., i=t, c=c, u2=np.tile([-1., 0.], (len(p), 1)), mat='solid')]); G.save(f'{O}/{n}.glb')

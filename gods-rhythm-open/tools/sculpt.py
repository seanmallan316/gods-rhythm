"""Sculpted things for the whole world -> game/things/sculpt.glb, game/tex/sc_*.webp. Each comes as a fine model of some 30 000 faces with pictures of its colour, relief, roughness and metal;
here it is thinned for a phone without losing its seams, set on the old thing's place and turned the same way.   python tools/sculpt.py <folder with the .glb> <game folder>   (needs node with meshoptimizer 1.x on NODE_PATH: tools/thin.js)"""
import sys, os, io, json, struct, hashlib, subprocess, tempfile, numpy as np
from PIL import Image
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__))); from glb import Glb
VER = 2; LOOSE = ('barrel', 'crate', 'pot', 'pumpkin'); SRC, GAME = sys.argv[1:3]; ONLY = sys.argv[3:]; CT = {5126: '<f4', 5123: '<u2', 5125: '<u4', 5121: 'u1'}; NC = dict(SCALAR=1, VEC2=2, VEC3=3, VEC4=4)
# what it becomes: source, name in the kit, faces, turn about y in degrees, how it is fitted: ('h', height, foot) | ('c', size of the longest side, centred) | ('w', width x, foot), picture size
T = json.load(open(os.path.join(os.path.dirname(os.path.abspath(__file__)), 'sculpt.json')))
def load(f):
    d = open(f, 'rb').read(); n = struct.unpack('<I', d[12:16])[0]; j = json.loads(d[20:20 + n]); b = d[28 + n:]
    def acc(i): a = j['accessors'][i]; v = j['bufferViews'][a['bufferView']]; k = NC[a['type']]; return np.frombuffer(b, CT[a['componentType']], a['count'] * k, v.get('byteOffset', 0) + a.get('byteOffset', 0)).reshape(-1, k)
    def pic(t): im = j['images'][j['textures'][t['index']]['source']]; v = j['bufferViews'][im['bufferView']]; return Image.open(io.BytesIO(b[v.get('byteOffset', 0):v.get('byteOffset', 0) + v['byteLength']])).convert('RGB')
    p = j['meshes'][0]['primitives'][0]; A = p['attributes']; m = j['materials'][0]; q = m['pbrMetallicRoughness']; return acc(A['POSITION']).astype('f4'), acc(A['NORMAL']).astype('f4'), acc(A['TEXCOORD_0']).astype('f4'), acc(p['indices']).reshape(-1).astype('u4'), pic(q['baseColorTexture']), pic(m['normalTexture']), pic(q['metallicRoughnessTexture'])
def run(P, A, I, n, mode): # tools/thin.js
    with tempfile.TemporaryDirectory() as d:
        P.astype('<f4').tofile(d + '/p.bin'); A.astype('<f4').tofile(d + '/a.bin'); I.astype('<u4').tofile(d + '/i.bin'); json.dump(dict(faces=n, mode=mode), open(d + '/job.json', 'w')); subprocess.run(['node', os.path.join(os.path.dirname(os.path.abspath(__file__)), 'thin.js'), d], check=True, stdout=subprocess.DEVNULL); return np.fromfile(d + '/o.bin', '<u4').astype(int)
def un(v): return v / np.maximum(np.linalg.norm(v, axis=-1, keepdims=True), 1e-12)
def thin(P, N, I, n): # the form alone counts: fewer faces, the fine ones are painted back on by bake()
    k = np.unique(np.round(P / np.ptp(P, 0).max() * 2e5).astype(int), axis=0, return_index=True, return_inverse=True); inv = k[2].reshape(-1); M = np.zeros((len(k[1]), 3)); np.add.at(M, inv, N); P, N = P[k[1]], un(M); t = inv[I].reshape(-1, 3); t = t[(t[:, 0] != t[:, 1]) & (t[:, 1] != t[:, 2]) & (t[:, 0] != t[:, 2])]
    I = run(P, np.c_[P[:, :2] * 0, N], t.reshape(-1), n, 'form'); u, v = np.unique(I, return_inverse=True); return P[u], N[u], v.reshape(-1, 3)
def frames(P, U, I): # for every face the two directions in which its picture runs: to the right and down
    p1, p2 = P[I[:, 1]] - P[I[:, 0]], P[I[:, 2]] - P[I[:, 0]]; a, b = U[I[:, 1]] - U[I[:, 0]], U[I[:, 2]] - U[I[:, 0]]; d = a[:, 0] * b[:, 1] - a[:, 1] * b[:, 0]; d = np.where(np.abs(d) < 1e-14, 1e-14, d)[:, None]; n = un(np.cross(p1, p2)); du, dv = (p1 * b[:, 1:] - p2 * a[:, 1:]) / d, (p2 * a[:, :1] - p1 * b[:, :1]) / d; B = un(np.cross(n, du)) ; B *= np.sign((B * dv).sum(1, keepdims=True)); T = un(np.cross(dv, n)); T *= np.sign((T * du).sum(1, keepdims=True)); return T, B # directions of growing u and of growing v, across one another's lines
def pick(im, uv): # a picture read softly at any place
    h, w = im.shape[:2]; x, y = np.clip(uv[:, 0] % 1. * w - .5, 0, w - 1.001), np.clip(uv[:, 1] % 1. * h - .5, 0, h - 1.001); i, j = x.astype(int), y.astype(int); f, g = (x - i)[:, None], (y - j)[:, None]; i1, j1 = np.minimum(i + 1, w - 1), np.minimum(j + 1, h - 1); return (im[j, i] * (1 - f) + im[j, i1] * f) * (1 - g) + (im[j1, i] * (1 - f) + im[j1, i1] * f) * g
def bake(hi, lo, size): # hi: P N U I colour relief rough; lo: P N I  ->  P N U I and the two pictures
    import xatlas; from scipy.spatial import cKDTree; from scipy.ndimage import distance_transform_edt
    P, N, U, I, c, nm, mr = hi; I = I.reshape(-1, 3); q, n, t = lo; at = xatlas.Atlas(); at.add_mesh(q.astype('f4'), t.astype('u4'), n.astype('f4')); co, po = xatlas.ChartOptions(), xatlas.PackOptions(); co.max_iterations = 3; co.max_cost = 9.; co.normal_deviation_weight = 1.; co.roundness_weight = .01; co.straightness_weight = 2.; co.normal_seam_weight = .6; po.padding = max(3, size // 300); po.resolution = size; po.bilinear = True; po.bruteForce = False; at.generate(co, po); m, t, u = at[0]; q, n, t = q[m], n[m], t.astype(int); u = u.astype(float)
    T, B = frames(q, u, t); X = np.zeros((size, size, 3), 'f4'); F = np.full((size, size), -1, int); W = np.zeros((size, size, 3), 'f4'); uv = u * size
    for k, f in enumerate(t): # every face is laid down in the new picture
        a, b, d = uv[f]; x0, y0 = np.maximum(np.floor(np.minimum(np.minimum(a, b), d) - 1).astype(int), 0); x1, y1 = np.minimum(np.ceil(np.maximum(np.maximum(a, b), d) + 1).astype(int), size); yy, xx = np.mgrid[y0:y1, x0:x1] + .5; D = (b[1] - d[1]) * (a[0] - d[0]) + (d[0] - b[0]) * (a[1] - d[1])
        if abs(D) < 1e-9: continue
        w0 = ((b[1] - d[1]) * (xx - d[0]) + (d[0] - b[0]) * (yy - d[1])) / D; w1 = ((d[1] - a[1]) * (xx - d[0]) + (a[0] - d[0]) * (yy - d[1])) / D; w2 = 1 - w0 - w1; e = .9 / np.sqrt(abs(D)); ok = (w0 > -e) & (w1 > -e) & (w2 > -e); inn = np.minimum(np.minimum(w0, w1), w2); old = F[y0:y1, x0:x1]; ok &= (old < 0) | (inn > 0); ys, xs = np.nonzero(ok); F[ys + y0, xs + x0] = k; W[ys + y0, xs + x0] = np.c_[w0[ok], w1[ok], w2[ok]]
    ys, xs = np.nonzero(F >= 0); f, w = F[ys, xs], W[ys, xs]; x = (q[t[f]] * w[:, :, None]).sum(1); nn = un((n[t[f]] * w[:, :, None]).sum(1)); fn = un(np.cross(q[t[f, 1]] - q[t[f, 0]], q[t[f, 2]] - q[t[f, 0]]))
    A, E1, E2 = P[I[:, 0]], P[I[:, 1]] - P[I[:, 0]], P[I[:, 2]] - P[I[:, 0]]; hn = un(np.cross(E1, E2)); S_ = [A + E1 * a + E2 * b for a, b in ((1 / 3, 1 / 3), (.12, .12), (.76, .12), (.12, .76))]; tree = cKDTree(np.vstack(S_)); nt = len(I); HT, HB = frames(P, U, I); im, ib, ir = [np.asarray(z, float) for z in (c, nm, mr)]; C_ = np.zeros((len(x), 3)); R_ = np.zeros((len(x), 2)); O = np.zeros((len(x), 3)); sz = np.ptp(P, 0).max()
    for s in range(0, len(x), 120000):
        e = slice(s, s + 120000); _, z = tree.query(x[e], k=9); z = z % nt; p = x[e][:, None] - A[z]; a, b = E1[z], E2[z]; d00, d01, d11, d20, d21 = [(g * h).sum(-1) for g, h in ((a, a), (a, b), (b, b), (p, a), (p, b))]; D = np.maximum(d00 * d11 - d01 ** 2, 1e-18); v = (d11 * d20 - d01 * d21) / D; o = (d00 * d21 - d01 * d20) / D; v, o = np.clip(v, 0, 1), np.clip(o, 0, 1); g = np.maximum(v + o, 1); v, o = v / g, o / g; L = np.linalg.norm(p - a * v[..., None] - b * o[..., None], axis=-1) + sz * .02 * np.maximum(0, .25 - (hn[z] * fn[e][:, None]).sum(-1)); h = L.argmin(1); r = np.arange(len(h)); z, v, o = z[r, h], v[r, h], o[r, h]
        huv = U[I[z, 0]] * (1 - v - o)[:, None] + U[I[z, 1]] * v[:, None] + U[I[z, 2]] * o[:, None]; C_[e] = pick(im, huv); R_[e] = pick(ir, huv)[:, 1:3]; nb = pick(ib, huv) / 127.5 - 1; hh = un(N[I[z, 0]] * (1 - v - o)[:, None] + N[I[z, 1]] * v[:, None] + N[I[z, 2]] * o[:, None]); O[e] = un(hh * np.maximum(nb[:, 2:], .2) + HT[z] * nb[:, :1] - HB[z] * nb[:, 1:2])
    tx, bx = un(T[f] - nn * (T[f] * nn).sum(1, keepdims=True)), un(B[f] - nn * (B[f] * nn).sum(1, keepdims=True)); g = np.c_[(O * tx).sum(1), -(O * bx).sum(1)]; l = np.linalg.norm(g, axis=1, keepdims=True); g *= np.minimum(1, .92 / np.maximum(l, 1e-9))
    col = np.zeros((size, size, 3)); rel = np.zeros((size, size, 4)); col[ys, xs] = C_; rel[ys, xs] = np.c_[g * 127.5 + 127.5, R_]; k = distance_transform_edt(F < 0, return_distances=False, return_indices=True); col, rel = col[k[0], k[1]], rel[k[0], k[1]]; rel[..., 3] = np.maximum(rel[..., 3], 3)
    return q, n, u, t, Image.fromarray(np.clip(col, 0, 255).astype('u1')), Image.fromarray(np.clip(rel, 0, 255).astype('u1'), 'RGBA')
def old(name, W, D, y0): # the footings of the house that stood there: everything below its floor, drawn in or out to the new walls
    d = open(GAME + '/things/old.glb', 'rb').read(); n = struct.unpack('<I', d[12:16])[0]; j = json.loads(d[20:20 + n]); b = d[28 + n:]; o = []
    def acc(i): a = j['accessors'][i]; v = j['bufferViews'][a['bufferView']]; k = NC[a['type']]; x = np.frombuffer(b, CT[a['componentType']], a['count'] * k, v.get('byteOffset', 0) + a.get('byteOffset', 0)).reshape(-1, k); return x / 65535. if a.get('normalized') else x.astype(float)
    for p in j['meshes'][next(q['mesh'] for q in j['nodes'] if q.get('name') == name)]['primitives']:
        A = p['attributes']; P, N, C_, U, U2, I = [acc(A[k]) for k in ('POSITION', 'NORMAL', 'COLOR_0', 'TEXCOORD_0', 'TEXCOORD_1')] + [acc(p['indices']).reshape(-1, 3).astype(int)]; I = I[(P[I][:, :, 1] < .25).all(1) & (P[I][:, :, 1].min(1) < -.5)]
        if len(I): u, v = np.unique(I, return_inverse=True); P = P[u].copy(); P[:, 0] *= W / np.ptp(P[:, 0]); P[:, 2] *= D / np.ptp(P[:, 2]); P[:, 1] = np.minimum(P[:, 1], y0); o.append(dict(p=P, n=N[u], c=C_[u], u=U[u], u2=U2[u], i=v.reshape(-1, 3), mat='foot'))
    return o
def main():
    G = Glb(); info = {}
    for src, e in T.items():
        if ONLY and src not in ONLY: continue
        if not os.path.exists(f'{SRC}/{src}.glb'): print('missing', src); continue
        P, N, U, I, c, nm, mr = load(f'{SRC}/{src}.glb'); a = np.radians(e.get('turn', 0)); R = np.array([[np.cos(a), 0, np.sin(a)], [0, 1, 0], [-np.sin(a), 0, np.cos(a)]], 'f4'); P, N = P @ R.T, N @ R.T; lo, hi = P.min(0), P.max(0); z = hi - lo; m = e['fit']; st = np.array(e.get('stretch', [1, 1, 1]), 'f4')
        k = e['size'] / {'h': z[1], 'c': z.max(), 'w': z[0], 'd': z[2]}[m]; P = P - np.array([(lo[0] + hi[0]) / 2, (lo[1] + hi[1]) / 2 if m == 'c' else lo[1], (lo[2] + hi[2]) / 2], 'f4'); P = P * k * st + np.array(e.get('at', [0, 0, 0]), 'f4'); N = N / st; N /= np.maximum(np.linalg.norm(N, axis=1, keepdims=True), 1e-9)
        parts = e.get('parts') or [[e['as'], e.get('faces'), 1.]]; s = e.get('pic', 1024); key = f"{SRC}/{src}.{hashlib.md5(json.dumps([e.get(k) for k in ('turn', 'stretch')] + [parts[0][1], s, VER]).encode()).hexdigest()[:10]}.npz"
        if not os.path.exists(key): # the slow part, kept
            q0 = P.min(0); K = np.ptp(P, 0).max(); H = (P - q0) / K; J_ = I.reshape(-1, 3); fn = np.cross(H[J_[:, 1]] - H[J_[:, 0]], H[J_[:, 2]] - H[J_[:, 0]]); J_ = J_[~((fn[:, 1] < -.9 * np.linalg.norm(fn, axis=1)) & (H[J_][:, :, 1].max(1) < (.035 if e['fit'] != 'c' and src not in LOOSE else -1)))]; l = thin(H, N, J_.reshape(-1), parts[0][1]); q, n, u, t, a, b = bake((H.astype(float), N.astype(float), U.astype(float), I.astype(int), c, nm, mr), l, s); np.savez(key, q=q, n=n, u=u, t=t, a=np.asarray(a), b=np.asarray(b))
        z = np.load(key); q0 = P.min(0); K = np.ptp(P, 0).max(); q, n, u, t = z['q'] * K + q0, z['n'], z['u'], z['t']; Image.fromarray(z['a']).save(f'{GAME}/tex/sc_{src}_c.webp', quality=92); Image.fromarray(z['b'], 'RGBA').resize((e.get('pic_n', s // 2),) * 2, Image.BOX).save(f'{GAME}/tex/sc_{src}_n.webp', quality=92, exact=True)
        done = {parts[0][1]: (q, n, u, t)}
        for nm_, faces, sc in parts:
            if faces not in done: i = run(q, np.c_[u, n], t.reshape(-1), faces, 'far'); k, v = np.unique(i, return_inverse=True); done[faces] = q[k], n[k], u[k], v.reshape(-1, 3)
            p, n_, u_, i = done[faces]; prims = [dict(p=p * sc, n=n_, u=u_, i=i, mat=src)]; d = dict(tex=src, **{q_: e[q_] for q_ in ('kin', 'slim', 'glow', 'tint', 'hue') if q_ in e})
            if 'foot' in e: w = p[(p[:, 1] > e['at'][1] + .25) & (p[:, 1] < e['at'][1] + .6)]; prims += old(e['foot'], np.ptp(w[:, 0]) * sc, np.ptp(w[:, 2]) * sc, .02); d['door'] = [round(float(x) * sc, 3) for x in e.get('door', [-.92, 1.85])]
            G.mesh(nm_, prims); info[nm_] = d; z_ = np.ptp(p * sc, 0); print(f"{src:9} {nm_:9} {len(I) // 3:6} -> {len(i):5}  {z_[0]:.2f} x {z_[1]:.2f} x {z_[2]:.2f}", *[len(x['i']) for x in prims[1:]], flush=True)
    if ONLY: return
    G.save(GAME + '/things/sculpt.glb'); json.dump(info, open(GAME + '/things/sculpt.json', 'w'))
main()

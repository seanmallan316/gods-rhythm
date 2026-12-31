#!/usr/bin/env python3
"""Done once: Marigold came from the generator with a second, smaller nose and mouth on her left cheek. The skin there is laid smooth
over the ring around it (shape and paint).   tools/cheek.py"""
import sys, io, json, struct, numpy as np
from faces import load, face, P
from PIL import Image
BROW = [(.72, 3.5), (.54, 3.18), (.11, 2.89), (-.03, 2.58), (.06, 2.19), (-.12, 2.05)]; CHIN = [(-.16, -1.25), (-.26, -1.54), (-.16, -1.77), (-.04, -1.98)]
n = 'marigold'; V, U, I, T, H, ibm, w, j = load(n); T = np.asarray(Image.open(P + n + '_' + n + '.jpg').convert('RGB'))  # the finer picture the game uses
inv = face(n)[3]; q = V @ inv[:3, :3].T + inv[:3, 3]
key, W = np.unique(np.round(V, 6), axis=0, return_inverse=True); W = W.ravel(); m = len(key); Q = key @ inv[:3, :3].T + inv[:3, 3]; E = np.unique(np.sort(np.concatenate([W[I][:, [0, 1]], W[I][:, [1, 2]], W[I][:, [2, 0]]]), 1), axis=0); E = E[E[:, 0] != E[:, 1]]
th, tw = T.shape[:2]; cv = T[np.clip((U[:, 1] * th).astype(int), 0, th - 1), np.clip((U[:, 0] * tw).astype(int), 0, tw - 1)] / 255.; C = np.stack([np.bincount(W, cv[:, k], m) for k in range(3)], 1) / np.bincount(W, minlength=m)[:, None]
x, y, z = Q.T; pin = (x > 1.62) & (y > -1.1) & (y < 1.95) & (z > -2.05) & (z < -.25) & (x < 4)
def along(L, r): # near a line on the face: slivers of hair that lie half sunk in the skin
    d = np.full(m, 9.)
    for a, b in zip(L[:-1], L[1:]): a = np.array(a); b = np.array(b); t = np.clip((Q[:, :2] - a) @ (b - a) / ((b - a) @ (b - a)), 0, 1); d = np.minimum(d, np.linalg.norm(Q[:, :2] - a - t[:, None] * (b - a), axis=1))
    return (d < r) & (z > -2.0) & (C[:, 1] > .25)
pin |= (x > 1.15) & (y > -1.95) & (y <= -.75) & (z > -3.4) & (x < 3.2); pin |= (thin := along(BROW, .33) | along(CHIN, .30))
ids = np.where(pin)[0]; at = {v: i for i, v in enumerate(ids)}; nb = [[] for _ in range(m)]
for a, b in E: nb[a].append(b); nb[b].append(a)
def solve(F, two):  # as smooth as it can be with its ring held fast
    k = len(ids); L = np.zeros((m, m), 'f4') if False else None; rows = ids if not two else np.unique(np.concatenate([ids] + [nb[v] for v in ids])).astype(int); A = np.zeros((len(rows), k)); B = np.zeros((len(rows), 3))
    for r, v in enumerate(rows):
        for u, g in [(v, 1.)] + [(u, -1. / len(nb[v])) for u in nb[v]]:
            if u in at: A[r, at[u]] += g
            else: B[r] -= g * F[u]
    return np.linalg.lstsq(A, B, rcond=None)[0]
N = key.copy(); N[ids] = .55 * solve(key, True) + .45 * solve(key, False); g_ = thin[ids]; N[ids[g_]] = solve(key, False)[g_]; hair = (C[:, 0] - C[:, 2] > .42) & (C[:, 2] < .22) | (C.sum(1) < 1.05); ring = sorted({u for v in ids for u in nb[v]} - set(ids)); skin = np.median(C[[u for u in ring if not hair[u]]], 0); CC = C.copy(); CC[hair] = skin * np.array([.97, .95, .93]); D = C.copy(); D[ids] = np.clip(solve(CC, False), 0, 1)
print(len(ids), 'points of', m, 'moved at most', np.abs((N - key)[ids]).max(), 'skin', skin)
T2 = T.astype(float).copy(); done = np.zeros((th, tw), bool); rng = np.random.default_rng(1)
for t in I:
    v = W[t]
    if not pin[v].all():
        if not pin[v].any(): continue
    k = D[v].copy(); k2 = np.where(pin[v][:, None], D[v], CC[v]); uv = U[t] * [tw, th]; x0, y0 = np.floor(uv.min(0)).astype(int) - 2; x1, y1 = np.ceil(uv.max(0)).astype(int) + 2; yy, xx = np.mgrid[max(y0, 0):min(y1, th), max(x0, 0):min(x1, tw)]; a, b, c = uv; det = (b[1] - c[1]) * (a[0] - c[0]) + (c[0] - b[0]) * (a[1] - c[1])
    if abs(det) < 1e-9: continue
    l0 = ((b[1] - c[1]) * (xx + .5 - c[0]) + (c[0] - b[0]) * (yy + .5 - c[1])) / det; l1 = ((c[1] - a[1]) * (xx + .5 - c[0]) + (a[0] - c[0]) * (yy + .5 - c[1])) / det; l2 = 1 - l0 - l1; e = 1.6 / max(np.sqrt(abs(det)), 1); g = (l0 > -e) & (l1 > -e) & (l2 > -e); inside = (l0 >= 0) & (l1 >= 0) & (l2 >= 0); put = g & (inside | ~done[yy, xx]); col = l0[..., None] * k2[0] + l1[..., None] * k2[1] + l2[..., None] * k2[2]; p = l0 * pin[v[0]] + l1 * pin[v[1]] + l2 * pin[v[2]]; mixk = np.clip(p * 1.8, 0, 1)[..., None]
    T2[yy[put], xx[put]] = (T2[yy[put], xx[put]] * (1 - mixk[put]) + col[put] * 255 * mixk[put]) if not pin[v].all() else col[put] * 255 * rng.normal(1, .012, (put.sum(), 1)); done[yy[put], xx[put]] = True
b = bytearray(open(P + n + '.glb', 'rb').read()); k = struct.unpack('<I', b[12:16])[0]; J = json.loads(b[20:20 + k]); Bn = bytearray(b[28 + k:]); A = J['meshes'][0]['primitives'][0]['attributes']
def spot(i): a = J['accessors'][i]; v = J['bufferViews'][a['bufferView']]; return v.get('byteOffset', 0) + a.get('byteOffset', 0), v.get('byteStride', 12)
fn = np.cross(N[W[I[:, 1]]] - N[W[I[:, 0]]], N[W[I[:, 2]]] - N[W[I[:, 0]]]); nn = np.zeros((m, 3)); [np.add.at(nn, W[I[:, k_]], fn) for k_ in range(3)]; nn /= np.linalg.norm(nn, axis=1)[:, None] + 1e-12; wide = pin.copy(); wide[ring] = True
for vi in np.where(wide[W])[0]:
    o, s = spot(A['POSITION']); struct.pack_into('<3f', Bn, o + s * vi, *N[W[vi]]); o, s = spot(A['NORMAL']); struct.pack_into('<3f', Bn, o + s * vi, *nn[W[vi]])
im = J['images'][0]; v = J['bufferViews'][im['bufferView']]; f = io.BytesIO(); kw = dict(quality=96) if 'jp' in im['mimeType'] else dict(quality=97) if 'webp' in im['mimeType'] else {}; Image.fromarray(np.clip(T2, 0, 255).astype('u1')).save(f, im['mimeType'].split('/')[1].upper(), **kw); raw = f.getvalue(); open(P + n + '_' + n + '.jpg', 'wb').write(raw)
Bn += b'\0' * (-len(Bn) % 4); v['byteOffset'] = len(Bn); v['byteLength'] = len(raw); Bn += raw; Bn += b'\0' * (-len(Bn) % 4); J['buffers'][0]['byteLength'] = len(Bn); h = json.dumps(J, separators=(',', ':')).encode(); h += b' ' * (-len(h) % 4)
open(sys.argv[1] if len(sys.argv) > 1 else P + n + '.glb', 'wb').write(b'glTF' + struct.pack('<II', 2, 28 + len(h) + len(Bn)) + struct.pack('<I', len(h)) + b'JSON' + h + struct.pack('<I', len(Bn)) + b'BIN\0' + Bn)

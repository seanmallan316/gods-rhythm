"""python old_glb.py <numbers from old_kit.mjs> <game/things/old.glb> : the first game's models as one file for the open world.
M: solid paint. colour = tint, alpha = how open it lies, uv2.x = what it is made of (0-19 a painted surface, 21 plain, 22 lit, 26 metal, 27 window, 28 cloth, 29 crystal).
L: leaves. uv = place on the leaf sheet (+2 grass and flowers, +4 a fixed frond, +6 a crown that takes its colour from the palette), uv2 = corner of a card that turns to the eye, in metres."""
import sys, json, struct, numpy as np
from glb import Glb
b = open(sys.argv[1], 'rb').read(); n = struct.unpack('<I', b[:4])[0]; H = json.loads(b[4:4 + n]); B = b[4 + n:]; g = Glb(); rooms = Glb()
def make(part, p, nn, c, uv, kd, ix, U):
    nv = len(p)
    if part == 'paint':
        # faces must look the way their normals do
        a, d, e = p[ix[:, 0]], p[ix[:, 1]], p[ix[:, 2]]; fn = np.cross(d - a, e - a); keep = np.linalg.norm(fn, axis=1) > 1e-7; ix = ix[keep]; fn = fn[keep]; flip = (fn * nn[ix].mean(1)).sum(1) < 0; ix = ix.copy(); ix[flip] = ix[flip][:, [0, 2, 1]]; w = kd == 27
        if w.any(): uv[w] = uv[w] - np.floor(uv[w] / 4 + 1e-4) * 4
        uv[~w & (kd != 28)] = 0; return dict(p=p, n=nn, i=ix, mat='paint', c=c, u=uv, u2=np.stack([kd, np.zeros(nv)], -1))
    card = (kd == 23) | (kd == 24) | (kd == 26); id_ = np.floor(uv[:, 0] * .5); cx = uv[:, 0] - id_ * 2; sz = np.floor(uv[:, 1] * .5) * .25; cy = uv[:, 1] - np.floor(uv[:, 1] * .5) * 2; cell = np.stack([id_ % 4, np.floor(id_ * .25)], -1)
    v = np.where(card[:, None], (cell + np.stack([.012 + .976 * cx, .012 + .976 * (1 - cy)], -1)) * .25, uv); off = np.zeros((nv, 2)); t = (kd == 24) | (kd == 26); off[t] = np.stack([(cx - .5) * sz, (cy - .5) * sz], -1)[t] * U; r = kd == 23; off[r] = np.stack([(cx - .5) * sz, cy * sz * .92], -1)[r] * U
    c = c.copy(); c[r, 3] = cy[r]; v = v.copy(); v[:, 0] += np.where(r, 2, np.where(kd == 25, 4, np.where(kd == 26, 6, 0))); return dict(p=p, n=nn, i=ix, mat='leaves', c=c, u=v, u2=off)
for name, q in H.items():
    P = []
    for k in 'ML':
        if k not in q: continue
        at, nv, ai, ni, U = q[k]; f = np.frombuffer(B, '<f4', nv * 8, at).reshape(-1, 8); u8 = np.frombuffer(B, 'u1', nv * 32, at).reshape(-1, 32); s8 = np.frombuffer(B, 'i1', nv * 32, at).reshape(-1, 32); ix = np.frombuffer(B, '<u4', ni, ai).reshape(-1, 3)
        p = f[:, :3] * U; nn = s8[:, 12:15] / 127.; nn = nn / np.maximum(np.linalg.norm(nn, axis=1, keepdims=True), 1e-3); c = u8[:, 28:32] / 255.; uv = f[:, 4:6].copy(); kd = np.round(f[:, 6])
        if name.startswith('in_'): kd[(kd == 8) & (np.abs(nn[:, 1]) < .5)] = 3; kd[kd == 8] = 17; kd[kd == 19] = 3   # inside, smooth old rock and dressed stone: the mossy blocks are for ruins under the sky
        sprout = np.isin(kd, (23, 24, 25, 26)) & (k == 'L') | np.isin(kd, (23, 24, 25)); lf = sprout[ix[:, 0]]
        for part in ('paint', 'leaves'):
            jx = ix[lf] if part == 'leaves' else ix[~lf]
            if len(jx): use, inv = np.unique(jx, return_inverse=True); P.append(make(part, p[use], nn[use], c[use], uv[use], kd[use], inv.reshape(-1, 3), U))
    if P: (rooms if name.startswith('in_') else g).mesh(name, P)
    else: print('empty', name)
g.save(sys.argv[2]); rooms.save(sys.argv[2].replace('old.glb', 'rooms.glb'))

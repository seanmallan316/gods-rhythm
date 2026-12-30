#!/usr/bin/env python3
"""Carves the cast out of their own concept art: the front and side drawings give a
rounded solid body, and the drawings are painted back on to it. Creatures that already
have a 3D model in the original game are just made smaller.
usage: bake_people3d.py <concept-art/characters> <unreal-handoff/models> out.bin [name ...]   (needs bpy numpy scipy opencv scikit-image)"""
import bpy, sys, json, struct, cv2, numpy as np
from scipy import ndimage as nd
from skimage.measure import marching_cubes
ART, FBX, OUT = sys.argv[1:4]; ONLY = sys.argv[4:]
# name: front, back, side (r/l = which way the side drawing looks), height in game pixels, triangles, glowing colours
P = dict(pip=('pip_front', 'pip_back', 'pip_side_a', 'r', 30, 5000, 0), marigold=('marigold_front', 'marigold_back', 'marigold_side_a', 'r', 42, 6000, 0), teodor=('teodor_front', 'teodor_back', 'teodor_side_a', 'r', 44, 7000, 0), captain=('captain_front', 'captain_back', 'captain_side_a', 'r', 47, 6000, 0), tamsin=('drummer_front', 'drummer_back', 'drummer_side_a', 'r', 46, 6000, 0), wick=('lookout_front', 'lookout_back', 'lookout_side_a', 'r', 47, 6000, 0), oyo=('accordionist_front', 'accordionist_back', 'accordionist_side_a', 'r', 39, 7000, 0),
  elder=('sea_elder_front', 'sea_elder_back', 'sea_elder_side_a', 'l', 98, 9000, 1), spirit=('song_spirit_front', 'song_spirit_back', 'song_spirit_side_a', 'r', 60, 7000, 0), maestro=('maestro_front', 'maestro_back', 'maestro_side_a', 'r', 80, 9000, 0), sentry=('hush_sentry_front', 'hush_sentry_back', 'hush_sentry_side_a', 'l', 61, 7000, 1), husk=('silent_husk_front_back:0', 'silent_husk_front_back:1', 'silent_husk_side_a', 'r', 49, 9000, 1), warden=('grey_warden_front_back:0', 'grey_warden_front_back:1', 'grey_warden_side_a', 'r', 95, 10000, 1), wisp=('mute_wisp_front', None, None, 'r', 40, 5000, 1))
C = dict(darach=('creatures/Darach', 9000, 68), rimewing=('creatures/Rimewing', 9000, 40), neve=('creatures/Neve', 7000, 30), purr=('creatures/Starlight_Purr', 5000, 21))
def art(n):
    if not n: return None
    n, _, h = n.partition(':'); i = cv2.imread(f'{ART}/{n}.png').astype('f4'); W = i.shape[1]
    if h: i = i[:, :W // 2] if h == '0' else i[:, W // 2:]
    b = np.concatenate([i[:8].reshape(-1, 3), i[:, :6].reshape(-1, 3), i[:, -6:].reshape(-1, 3)]); bg = np.median(b, 0); d = np.abs(i - bg).max(2); sat = i.max(2) - i.min(2); m = (d > 26) & ~((sat < 16) & (i.mean(2) > (168 if bg.mean() > 235 else 999)) & (d < 80))
    if bg.mean() < 235: m = cv2.morphologyEx((d > 30).astype('u1'), cv2.MORPH_OPEN, np.ones((3, 3), 'u1')) > 0
    m = nd.binary_fill_holes(cv2.morphologyEx(m.astype('u1'), cv2.MORPH_CLOSE, np.ones((5, 5), 'u1'))) if bg.mean() > 235 else cv2.morphologyEx(m.astype('u1'), cv2.MORPH_CLOSE, np.ones((7, 7), 'u1')) > 0
    # holes that show background (between arm and body) stay open
    hol = d < 14; hol = cv2.morphologyEx(hol.astype('u1'), cv2.MORPH_OPEN, np.ones((9, 9), 'u1')) > 0; m &= ~hol
    lb, n_ = nd.label(m); sz = nd.sum(m, lb, range(1, n_ + 1)); m = np.isin(lb, [k + 1 for k in range(n_) if sz[k] > max(sz) * .02]); ys, xs = np.where(m); y0, y1, x0, x1 = ys.min(), ys.max() + 1, xs.min(), xs.max() + 1; i = i[y0:y1, x0:x1]; m = m[y0:y1, x0:x1]
    er = nd.binary_erosion(m, iterations=4) | 0; ix = nd.distance_transform_edt(er == 0, return_distances=False, return_indices=True); return i[ix[0], ix[1]][..., ::-1] / 255, m
def carve(front, side, face, N=120):
    F, mf = front; h, w = mf.shape; nx = max(8, round(N * w / h)); pad = 3; a = cv2.resize(mf.astype('f4'), (nx, N), interpolation=cv2.INTER_AREA) > .5; a = np.pad(a, pad); dt = nd.distance_transform_edt(a); RF = dt.copy()
    for y, x in zip(*np.where((dt > .5) & (dt == nd.maximum_filter(dt, 3)))):
        r = dt[y, x]; q = int(r) + 1; Y, X = np.ogrid[-q:q + 1, -q:q + 1]; k = (Y * Y + X * X <= r * r); s = RF[max(0, y - q):y + q + 1, max(0, x - q):x + q + 1]; k = k[max(0, q - y):, max(0, q - x):][:s.shape[0], :s.shape[1]]; s[k] = np.maximum(s[k], r)
    if side: S, ms = side; ms = ms if face == 'r' else ms[:, ::-1]; nz = max(8, round(N * ms.shape[1] / ms.shape[0])); b = np.pad(cv2.resize(ms.astype('f4'), (nz, N), interpolation=cv2.INTER_AREA) > .5, pad)
    else: nz = 46; b = np.zeros((N + 2 * pad, nz + 2 * pad), bool); b[pad:-pad, pad:-pad] = 1
    D = nz + 2 * pad; zc = np.zeros(N + 2 * pad); hr = np.zeros(N + 2 * pad); z0 = np.zeros(N + 2 * pad); z1 = z0.copy()
    for y in range(N + 2 * pad):
        lb, n = nd.label(b[y]);
        if not n: continue
        sz = nd.sum(b[y], lb, range(1, n + 1)); k = np.where(lb == 1 + int(np.argmax(sz)))[0]; z0[y], z1[y] = k[0], k[-1]
    z0, z1 = nd.gaussian_filter1d(z0, 1), nd.gaussian_filter1d(z1, 1); zc = (z0 + z1) / 2; hr = (z1 - z0) / 2 + .5; zs = nd.gaussian_filter1d(zc, 5)
    f = np.full((N + 2 * pad, nx + 2 * pad, D), -1., 'f4'); Z = np.arange(D)[None, None]; A = np.clip(dt / np.maximum(RF, 1), 0, 1)[..., None]; H = np.minimum(hr[:, None], 1.25 * RF + 1)[..., None]; big = np.clip((RF / np.maximum(hr[:, None], 1) - .45) / .35, 0, 1)[..., None]; cen = zs[:, None, None] * (1 - big) + zc[:, None, None] * big; bb = np.abs(Z - cen) / np.maximum(H, 1)
    f = 1 - np.power(np.power(1 - A, 2.3) + np.power(bb, 2.3), 1 / 2.3); f[~a] = np.minimum(f[~a], -.15); f = nd.gaussian_filter(f, .8); v, t, n, _ = marching_cubes(f, .0); return v, t, n, (N, nx, nz, pad)
def tint(q, img, u, v): h, w = img.shape[:2]; return img[np.clip((v * h).astype(int), 0, h - 1), np.clip((u * w).astype(int), 0, w - 1)]
HD, VB, IB, PAN = {}, b'', b'', []; PW, PH = 160, 200
def panel(img): q = cv2.resize(np.clip(img, 0, 1).astype('f4'), (PW, PH), interpolation=cv2.INTER_AREA); b = cv2.GaussianBlur(q, (0, 0), 1.6); return np.clip(q + (q - b) * .7, 0, 1)
def emit(name, p, n, c, g, t, tall, ext=None):
    global VB, IB
    lo, hi = p.min(0), p.max(0); k = tall / (hi[1] - lo[1]); p = (p - [(lo[0] + hi[0]) / 2, lo[1], (lo[2] + hi[2]) / 2]) * k; s = 32000 / np.abs(p).max(); v = np.zeros(len(p), dtype=[('p', '<i2', 4), ('n', 'i1', 4), ('c', 'u1', 4)]); v['p'][:, :3] = np.round(p * s); v['p'][:, 3] = np.round(g * 100); v['n'][:, :3] = np.round(n / np.maximum(1e-6, np.linalg.norm(n, axis=1, keepdims=True)) * 127); v['c'][:, :3] = np.clip(c * 255, 0, 255); v['c'][:, 3] = 255
    ex = dict(tx=len(PAN) - 1, fu=[float(1 / (k * ext[0])), float((lo[0] + hi[0]) / 2 / ext[0])], su=[float(1 / (k * ext[2])), float((lo[2] + hi[2]) / 2 / ext[2])], fv=[float(1 / (k * ext[1])), float(lo[1] / ext[1])]) if ext else {}; HD[name] = dict(**ex, v=len(p), i=int(t.size), vo=len(VB), io=len(IB), s=float(1 / s), h=tall, d=[round(float(x), 1) for x in (p.max(0) - p.min(0))]); VB += v.tobytes(); IB += t.ravel().astype('<u4').tobytes(); print(name, len(p), 'verts', t.size // 3, 'tris', HD[name]['d'])
def thin(p, t, tris):
    bpy.ops.wm.read_factory_settings(use_empty=True); me = bpy.data.meshes.new('m'); me.from_pydata(p.tolist(), [], t.tolist()); o = bpy.data.objects.new('m', me); bpy.context.collection.objects.link(o); s = o.modifiers.new('s', 'SMOOTH'); s.iterations = 3; s.factor = .5; m = o.modifiers.new('d', 'DECIMATE'); m.ratio = min(1, tris / len(t)); e = o.evaluated_get(bpy.context.evaluated_depsgraph_get()).to_mesh(); e.calc_loop_triangles(); return np.array([v.co for v in e.vertices]), np.array([v.normal for v in e.vertices]), np.array([q.vertices for q in e.loop_triangles])
for name, (fr, bk, sd, face, tall, tris, glow) in P.items():
    if ONLY and name not in ONLY: continue
    F, B, S = art(fr), art(bk), art(sd); v, t, _, (N, nx, nz, pad) = carve(F, S, face); q = np.stack([v[:, 1] - pad, N - (v[:, 0] - pad), v[:, 2] - pad], 1).astype('f8'); p, n, t = thin(q, t[:, ::-1], tris)
    if (np.sign((n * (p - p.mean(0))).sum(1)).mean()) < 0: n = -n
    side = S[0] if S else F[0]; side = side if face == 'r' else side[:, ::-1]; PAN.append(np.hstack([panel(F[0]), panel((B[0] if B else F[0] * .8)[:, ::-1] if B else F[0] * .8), panel(side)])); emit(name, p, n, np.ones((len(p), 3)), np.full(len(p), float(glow)), t, tall, (nx, N, nz))
for name, (f, budget, tall) in C.items():
    if ONLY and name not in ONLY: continue
    bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.fbx(filepath=f'{FBX}/{f}.fbx'); bpy.context.view_layer.update(); obs = [o for o in bpy.data.objects if o.type == 'MESH']; total = sum(len(q.vertices) - 2 for o in obs for q in o.data.polygons); L = [[], [], [], [], []]; base = 0
    for o in obs:
        k = sum(len(q.vertices) - 2 for q in o.data.polygons); r = min(1, max(budget / total, 30 / max(k, 1)));
        if r < 1: o.modifiers.new('d', 'DECIMATE').ratio = r
        me = o.evaluated_get(bpy.context.evaluated_depsgraph_get()).to_mesh(); me.calc_loop_triangles(); nl = len(me.loops); co = np.zeros(len(me.vertices) * 3, 'f4'); me.vertices.foreach_get('co', co); vi = np.zeros(nl, 'i4'); me.loops.foreach_get('vertex_index', vi); nn = np.zeros(len(me.vertices) * 3, 'f4'); me.vertices.foreach_get('normal', nn); M = np.array(o.matrix_world); R = M[:3, :3]; nv = len(me.vertices); c = np.ones((nv, 3)) * .6; g = np.zeros(nv)
        if me.color_attributes: a = me.color_attributes[0]; d = np.zeros(len(a.data) * 4, 'f4'); a.data.foreach_get('color_srgb', d); d = d.reshape(-1, 4)[:, :3]; c = c * 0; (np.add.at(c, vi, d), np.divide(c, np.maximum(1, np.bincount(vi, minlength=nv))[:, None], out=c)) if a.domain == 'CORNER' else c.__iadd__(d)
        lt = np.zeros(len(me.loop_triangles) * 3, 'i4'); me.loop_triangles.foreach_get('vertices', lt); mi = np.zeros(len(me.loop_triangles), 'i4'); me.loop_triangles.foreach_get('material_index', mi); lt = lt.reshape(-1, 3)
        for k, mt in enumerate(me.materials):
            q = lt[mi == k].ravel()
            if mt and any(s in mt.name for s in ('Glow', 'Sap')): g[q] = 1; b = [x for x in mt.node_tree.nodes if x.type == 'BSDF_PRINCIPLED']; col = np.array(b[0].inputs['Base Color'].default_value[:3]) if b else np.ones(3); c[q] = col if col.min() < .99 else c[q]
        L[0].append(co.reshape(-1, 3) @ R.T + M[:3, 3]); L[1].append(nn.reshape(-1, 3) @ np.linalg.inv(R)); L[2].append(c); L[3].append(g); L[4].append(lt + base); base += nv
    p, n, c, g, t = map(np.concatenate, L); p = np.stack([p[:, 0], p[:, 2], -p[:, 1]], 1); n = np.stack([n[:, 0], n[:, 2], -n[:, 1]], 1)
    if name == 'neve': a = np.pi  # checked by eye below
    emit(name, p, n, c, g, t, tall)
if PAN: cv2.imwrite(OUT.replace('.bin', '.webp'), (np.vstack(PAN)[..., ::-1] * 255).round().astype('u1'), [cv2.IMWRITE_WEBP_QUALITY, 92])
h = json.dumps(dict(m=HD, vb=len(VB), np=len(PAN))).encode(); h += b' ' * (-len(h) % 4); open(OUT, 'wb').write(struct.pack('<I', len(h)) + h + VB + IB); print(4 + len(h) + len(VB) + len(IB), 'bytes')

#!/usr/bin/env python3
"""Shrinks the original game's 3D props into one small file for the turning view.
usage: python bake_props3d.py <unreal-handoff/models folder> game/assets/props3d.bin   (needs bpy, numpy)
Output: u32 header length, JSON header {name:{v,i,vo,io,s}}, then vertices (pos i16x4 with w = glow, normal i8x4, colour u8x4) and u16/u32 indices."""
import bpy, sys, json, struct, numpy as np
SRC, OUT = sys.argv[-2:]
JOBS = dict(songtree=('props/Song_Tree', 16000, 165), boat=('props/Boat', 11000, 128), stone=('props/Singing_Stone', 5000, 78))  # name: file, triangles, height in game pixels
H, VB, IB = {}, b'', b''
for name, (f, budget, tall) in JOBS.items():
    bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.fbx(filepath=f'{SRC}/{f}.fbx'); bpy.context.view_layer.update(); obs = [o for o in bpy.data.objects if o.type == 'MESH' and o.name != 'Hull']; total = sum(len(p.vertices) - 2 for o in obs for p in o.data.polygons)
    P, N, C, G, T = [], [], [], [], []; base = 0
    for o in obs:
        n = sum(len(p.vertices) - 2 for p in o.data.polygons); r = min(1, max(budget / total, 24 / max(n, 1)))
        if r < 1: m = o.modifiers.new('d', 'DECIMATE'); m.ratio = r
        me = o.evaluated_get(bpy.context.evaluated_depsgraph_get()).to_mesh(); me.calc_loop_triangles(); L = len(me.loops)
        if not L: continue
        co = np.zeros(len(me.vertices) * 3, 'f4'); me.vertices.foreach_get('co', co); vi = np.zeros(L, 'i4'); me.loops.foreach_get('vertex_index', vi); nn = np.zeros(L * 3, 'f4'); me.loops.foreach_get('normal', nn); M = np.array(o.matrix_world); R = M[:3, :3]
        p = (co.reshape(-1, 3) @ R.T + M[:3, 3])[vi]; q = nn.reshape(-1, 3) @ np.linalg.inv(R); q /= np.maximum(1e-9, np.linalg.norm(q, axis=1, keepdims=True)); c = np.tile(np.array([.46, .30, .19, 1], 'f4'), (L, 1))
        if me.color_attributes: a = me.color_attributes[0]; d = np.zeros(len(a.data) * 4, 'f4'); a.data.foreach_get('color_srgb', d); d = d.reshape(-1, 4); c = d if a.domain == 'CORNER' else d[vi]
        g = np.zeros(L); lt = np.zeros(len(me.loop_triangles) * 3, 'i4'); me.loop_triangles.foreach_get('loops', lt); mi = np.zeros(len(me.loop_triangles), 'i4'); me.loop_triangles.foreach_get('material_index', mi); lt = lt.reshape(-1, 3)
        for k, mt in enumerate(me.materials):
            if mt and any(w in mt.name for w in ('Glow', 'Gem')): g[lt[mi == k].ravel()] = 1
            if mt and mt.name.endswith('HaloRed'): c[lt[mi == k].ravel()] = [.98, .36, .33, 1]
        P.append(p); N.append(q); C.append(c); G.append(g); T.append(lt + base); base += L
    P, N, C, G, T = map(np.concatenate, (P, N, C, G, T)); print(name, 'colour range', C[:, :3].min(0).round(2), C[:, :3].mean(0).round(2), C[:, :3].max(0).round(2))
    P = np.stack([P[:, 0], P[:, 2], -P[:, 1]], 1); N = np.stack([N[:, 0], N[:, 2], -N[:, 1]], 1)
    if name == 'boat':  # long side along x
        xz = P[:, [0, 2]] - P[:, [0, 2]].mean(0); w, v = np.linalg.eigh(np.cov(xz.T)); a = v[:, 1]; print('axis', a.round(3)); R = np.array([[a[0], a[1]], [-a[1], a[0]]]); P[:, [0, 2]] = (P[:, [0, 2]]) @ R.T; N[:, [0, 2]] = N[:, [0, 2]] @ R.T
    lo, hi = P.min(0), P.max(0); k = tall / (hi[1] - lo[1]); P = (P - [(lo[0] + hi[0]) / 2, lo[1], (lo[2] + hi[2]) / 2]) * k; s = 32000 / np.abs(P).max(); key = np.concatenate([np.round(P * s), np.round(N * 12), np.round(C[:, :3] * 30), G[:, None]], 1).astype('i4'); _, ix, inv = np.unique(key, axis=0, return_index=True, return_inverse=True); inv = inv.ravel(); T = inv[T]
    v = np.zeros(len(ix), dtype=[('p', '<i2', 4), ('n', 'i1', 4), ('c', 'u1', 4)]); v['p'][:, :3] = np.round(P[ix] * s); v['p'][:, 3] = G[ix]; v['n'][:, :3] = np.round(N[ix] * 127); v['c'][:, :3] = np.clip(C[ix, :3] * 255, 0, 255); v['c'][:, 3] = 255
    H[name] = dict(v=len(ix), i=T.size, vo=len(VB), io=len(IB), s=float(1 / s)); VB += v.tobytes(); IB += T.ravel().astype('<u4').tobytes(); print(name, len(ix), 'verts', T.size // 3, 'tris', (P.max(0) - P.min(0)).round())
h = json.dumps(dict(m=H, vb=len(VB))).encode(); h += b' ' * (-len(h) % 4); open(OUT, 'wb').write(struct.pack('<I', len(h)) + h + VB + IB); print(4 + len(h) + len(VB) + len(IB), 'bytes')

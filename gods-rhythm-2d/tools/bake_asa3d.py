#!/usr/bin/env python3
"""Turns the original game's Asa.fbx into a small skinned mesh for the pixel game.
usage: python bake_asa3d.py Asa.fbx game/assets/asa.bin      (needs `pip install bpy numpy`)
Model space: y up, +z facing, +x the hero's left. 28 bytes a vertex:
pos i16x3/16384, part u8, pad u8, normal i8x3, pad, bones u8x4, weights u8x4, uv u16x2, pad u32"""
import bpy, sys, struct, numpy as np
SRC, OUT = sys.argv[-2:]
HIPS, SPINE, CHEST, NECK, HEAD, UAL, FAL, HAL, UAR, FAR, HAR, THL, SHL, FTL, THR, SHR, FTR, HAIR, STAFF = range(19)
PART = dict(Head=(0, 1700), Strands=(1, 5200), Hair=(1, 900), Torso=(2, 1500), Cowl=(3, 900), ArmL=(4, 620), ArmR=(4, 620), LegL=(5, 1000), LegR=(5, 1000), StaffModel=(6, 2600), StaffTip=(7, 200), EyeWhiteL=(9, 0), EyeWhiteR=(9, 0), EyeL=(10, 0), EyeR=(10, 0), BrowL=(11, 0), BrowR=(11, 0), MouthSmile=(15, 0))
sm = lambda a, b, x: (lambda t: t * t * (3 - 2 * t))(np.clip((x - a) / (b - a), 0, 1))
bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.fbx(filepath=SRC); bpy.context.view_layer.update()
V, I, base = [], [], 0
def add(p, n, part, w, tri, uv=None):
    """p, n: Nx3 model space; w: list of (bone, weights)"""
    global base
    N = len(p); W = np.zeros((N, 19)); part = np.broadcast_to(part, N)
    for b, x in w: W[:, b] += x
    o = np.argsort(-W, 1)[:, :4]; ww = np.take_along_axis(W, o, 1); ww /= ww.sum(1, keepdims=True); q = np.round(ww * 255).astype(int); q[:, 0] += 255 - q.sum(1)
    uv = np.zeros((N, 2)) if uv is None else uv
    a = np.zeros(N, dtype=[('p', '<i2', 3), ('k', 'u1'), ('z', 'u1'), ('n', 'i1', 3), ('y', 'i1'), ('b', 'u1', 4), ('w', 'u1', 4), ('u', '<u2', 2), ('x', '<u4')])
    a['p'] = np.round(p * 16384); a['k'] = part; a['n'] = np.round(n / np.maximum(1e-6, np.linalg.norm(n, axis=1, keepdims=True)) * 127); a['b'] = o; a['w'] = q; a['u'] = np.round(np.clip(uv, 0, 1) * 65535)
    V.append(a); I.append(np.asarray(tri, 'u4').ravel() + base); base += N
def weights(name, p):
    x, y, z = p.T; one = np.ones(len(p)); s = np.sign(x)
    if name in ('Head', 'EyeWhiteL', 'EyeWhiteR', 'EyeL', 'EyeR', 'BrowL', 'BrowR', 'MouthSmile'): h = sm(1.05, 1.10, y); return [(HEAD, h), (NECK, 1 - h)]
    if name in ('Hair', 'Strands'): r = np.sqrt(x**2 + (z + .01)**2 + ((y - 1.2) * .9)**2); h = sm(.10, .19, r) * .85 * (name == 'Strands') + 0; return [(HEAD, 1 - h), (HAIR, h)]
    if name == 'Torso':
        c = sm(.76, .88, y); h = 1 - sm(.64, .74, y); t = (1 - sm(.44, .60, y)) * .72; l = sm(-.07, .07, x); return [(CHEST, c), (SPINE, np.maximum(0, 1 - c - h)), (HIPS, h * (1 - t)), (THL, h * t * l), (THR, h * t * (1 - l))]
    if name == 'Cowl': a = sm(.08, .18, np.abs(x)) * .45; n = sm(1.03, 1.08, y) * .5; return [(CHEST, (1 - a) * (1 - n)), (NECK, n * (1 - a)), (UAL, a * (x > 0)), (UAR, a * (x <= 0))]
    if name[:3] == 'Arm':
        L = name[-1] == 'L'; u, f, h = (UAL, FAL, HAL) if L else (UAR, FAR, HAR); c = sm(.90, .985, y) * .6; k = 1 - sm(.71, .775, y); q = 1 - sm(.595, .625, y); return [(CHEST, c), (u, (1 - c) * (1 - k)), (f, (1 - c) * k * (1 - q)), (h, (1 - c) * k * q)]
    if name[:3] == 'Leg':
        L = name[-1] == 'L'; t, s_, f = (THL, SHL, FTL) if L else (THR, SHR, FTR); h = sm(.49, .56, y) * .8; k = 1 - sm(.262, .338, y); q = 1 - sm(.055, .095, y); return [(HIPS, h), (t, (1 - h) * (1 - k)), (s_, (1 - h) * k * (1 - q)), (f, (1 - h) * k * q)]
    return [(STAFF, one)]
for name, (part, tris) in PART.items():
    o = bpy.data.objects[name]; me = o.data
    if tris and len(me.polygons) * 2 > tris:
        n = sum(len(p.vertices) - 2 for p in me.polygons); m = o.modifiers.new('d', 'DECIMATE'); m.ratio = min(1, tris / n)
    e = o.evaluated_get(bpy.context.evaluated_depsgraph_get()); me = e.to_mesh(); me.calc_loop_triangles(); N = len(me.vertices)
    p = np.zeros(N * 3, 'f4'); me.vertices.foreach_get('co', p); n = np.zeros(N * 3, 'f4'); me.vertices.foreach_get('normal', n); M = np.array(o.matrix_world); R = M[:3, :3]
    p = p.reshape(-1, 3) @ R.T + M[:3, 3]; n = n.reshape(-1, 3) @ np.linalg.inv(R); flip = np.linalg.det(R) < 0
    t = np.zeros(len(me.loop_triangles) * 3, 'i4'); me.loop_triangles.foreach_get('vertices', t); t = t.reshape(-1, 3)
    p = np.stack([p[:, 0], p[:, 2], -p[:, 1]], 1); n = np.stack([n[:, 0], n[:, 2], -n[:, 1]], 1); part = np.full(N, part)
    if name == 'StaffModel':  # stand it upright: along +y, grip at the origin
        mi = np.zeros(len(me.loop_triangles), 'i4'); me.loop_triangles.foreach_get('material_index', mi); names = [m.name for m in me.materials]
        for k, q in enumerate(names): part[t[mi == k].ravel()] = 7 if 'Glow' in q else 8 if 'Leaf' in q else 14 if 'Strand' in q else 6
    if name[:5] == 'Staff': f = lambda q, o_: np.stack([q[:, 0] + .195 * o_, q[:, 2] - .45 * o_, -(q[:, 1] - .72 * o_)], 1) * (.82 if o_ else 1); p, n = f(p, 1), f(n, 0); print(name, p.min(0), p.max(0))
    if name[:3] == 'Eye' and 'White' in name or name in ('EyeL', 'EyeR'): c = np.array([.031 * np.sign(p[:, 0].mean()), 1.207, .07]); iris = name in ('EyeL', 'EyeR'); p = c + (p - c) * ([2.3, 1.7, 1] if iris else [1.1, 1.3, 1]); p[:, 2] += .006 + .006 * iris
    if name[:4] == 'Brow': p[:, 1] += .012; p[:, 2] += .008
    if name[:3] == 'Arm': c = 1 + .22 * (1 - sm(.56, .62, p[:, 1])); x0 = np.sign(p[0, 0]) * .165; p[:, 0] = x0 + (p[:, 0] - x0) * c; p[:, 2] = p[:, 2] * c
    w = weights(name, p)
    if part[0] in (0, 1, 9, 10, 11, 15): c = np.array([0, 1.07, 0]); p = c + (p - c) * 1.17  # a slightly bigger head reads better at this size
    add(p, n, part, w, t[:, ::-1] if flip else t); print(f'{name:12s} {N:5d} verts {len(t):5d} tris')
def ring(y0, y1, rx, rz, part, w, k=28, cz=-.004):
    a = np.linspace(0, 2 * np.pi, k + 1); prof = [(y0, .985), (y0 + .004, 1.03), (y1 - .004, 1.03), (y1, .985)]; p = np.array([[np.cos(t) * rx * s, y, np.sin(t) * rz * s + cz] for y, s in prof for t in a]); n = np.array([[np.cos(t) / rx, 0, np.sin(t) / rz] for _ in prof for t in a])
    tri = [q for r in range(3) for i in range(k) for q in ((r * (k + 1) + i, r * (k + 1) + i + 1, (r + 1) * (k + 1) + i), (r * (k + 1) + i + 1, (r + 1) * (k + 1) + i + 1, (r + 1) * (k + 1) + i))]; add(p, n, part, w(p), tri)
def box(c, s, yaw, part, w):
    p, n, t = [], [], []
    for ax in range(3):
        for sg in (-1, 1):
            i = len(p); u, v = (ax + 1) % 3, (ax + 2) % 3
            for a, b in ((-1, -1), (1, -1), (1, 1), (-1, 1)): q = np.zeros(3); q[ax] = sg; q[u] = a; q[v] = b; p.append(q * np.array(s) / 2); m = np.zeros(3); m[ax] = sg; n.append(m + q * .35)
            t += [(i, i + 1, i + 2), (i, i + 2, i + 3)]
    R = np.array([[np.cos(yaw), 0, np.sin(yaw)], [0, 1, 0], [-np.sin(yaw), 0, np.cos(yaw)]]); p = np.array(p) @ R.T + c; add(p, np.array(n) @ R.T, part, w(p), t)
hip = lambda p: [(HIPS, np.ones(len(p)))]
ring(.672, .722, .134, .108, 13, lambda p: [(HIPS, np.full(len(p), .6)), (SPINE, np.full(len(p), .4))])
box([.135, .628, .035], [.045, .085, .075], 0, 13, hip); box([-.135, .632, .03], [.04, .075, .07], 0, 13, hip); box([.075, .60, -.115], [.12, .11, .05], .25, 13, hip); box([0, .697, .112], [.045, .05, .016], 0, 16, hip)
v = np.concatenate(V); i = np.concatenate(I); print('total', len(v), 'verts', len(i) // 3, 'tris', v.dtype.itemsize)
open(OUT, 'wb').write(struct.pack('<II', len(v), len(i)) + v.tobytes() + i.astype('<u2').tobytes()); assert len(v) < 65536

"""Makes the two sea creatures ready: the Lumari's tail is laid flat as a dolphin's is, pictures are brought to 1024. seafolk.py <folder with raw glb> <game/people>"""
import json, struct, sys, numpy as np, cv2
for k in ('lumari', 'hushfin', 'hare'):
    b = open(f'{sys.argv[1]}/{k}.glb', 'rb').read(); n = struct.unpack('<I', b[12:16])[0]; j = json.loads(b[20:20 + n]); B = bytearray(b[28 + n:]); p = j['meshes'][0]['primitives'][0]
    def arr(i): a = j['accessors'][i]; v = j['bufferViews'][a['bufferView']]; c = {'VEC2': 2, 'VEC3': 3}[a['type']]; assert not v.get('byteStride') or v['byteStride'] == c * 4; return np.frombuffer(B, '<f4', a['count'] * c, v.get('byteOffset', 0) + a.get('byteOffset', 0)).reshape(-1, c), v.get('byteOffset', 0) + a.get('byteOffset', 0), a
    P, po, pa = arr(p['attributes']['POSITION']); N, no, _ = arr(p['attributes']['NORMAL']); P = P.copy(); N = N.copy()
    if k == 'lumari':
        t = np.clip((-.49 - P[:, 2]) / .11, 0, 1); a = t * t * (3 - 2 * t) * np.pi / 2; c, s = np.cos(a), np.sin(a); y0 = .012 * (t > 0)
        for A, o in ((P, 1), (N, 0)): x, y = A[:, 0].copy(), A[:, 1] - y0 * o; A[:, 0] = x * c - y * s; A[:, 1] = x * s + y * c + y0 * o
        P[:, 0] *= 1 + .12 * t
    if k == 'hare': # it was modelled looking over its shoulder: turned so that its body points forward
        a = np.radians(66); c, q = np.cos(a), np.sin(a)
        for A in (P, N): x, z = A[:, 0].copy(), A[:, 2].copy(); A[:, 0] = x * c - z * q; A[:, 2] = x * q + z * c
        P[:, 0] -= (P[:, 0].min() + P[:, 0].max()) / 2; P[:, 1] -= P[:, 1].min(); P[:, 2] -= (P[:, 2].min() + P[:, 2].max()) / 2
    B[po:po + P.nbytes] = P.astype('<f4').tobytes(); B[no:no + N.nbytes] = N.astype('<f4').tobytes(); pa['min'] = P.min(0).tolist(); pa['max'] = P.max(0).tolist()
    iv = j['images'][0]['bufferView']; v = j['bufferViews'][iv]; im = cv2.imdecode(np.frombuffer(bytes(B[v.get('byteOffset', 0):v.get('byteOffset', 0) + v['byteLength']]), 'u1'), 1); e = cv2.imencode('.jpg', cv2.resize(im, (1024, 1024), interpolation=cv2.INTER_AREA), [1, 92])[1].tobytes()
    out = b''
    for i, w in enumerate(j['bufferViews']): d = e if i == iv else bytes(B[w.get('byteOffset', 0):w.get('byteOffset', 0) + w['byteLength']]); w['byteOffset'] = len(out); w['byteLength'] = len(d); out += d + b'\0' * (-len(d) % 4)
    j['images'][0]['mimeType'] = 'image/jpeg'; j['buffers'][0]['byteLength'] = len(out); h = json.dumps(j).encode(); h += b' ' * (-len(h) % 4)
    open(f'{sys.argv[2]}/{k}.glb', 'wb').write(struct.pack('<4sII', b'glTF', 2, 28 + len(h) + len(out)) + struct.pack('<I4s', len(h), b'JSON') + h + struct.pack('<I4s', len(out), b'BIN\0') + out); print(k, 28 + len(h) + len(out))

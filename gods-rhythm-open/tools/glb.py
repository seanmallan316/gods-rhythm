"""A small GLB writer: meshes with colours and two uv sets, optional skin and picture."""
import json, struct, numpy as np
class Glb:
    def __init__(s): s.b = bytearray(); s.j = dict(asset=dict(version='2.0'), scene=0, scenes=[dict(nodes=[])], nodes=[], meshes=[], accessors=[], bufferViews=[], materials=[]); s.mt = {}
    def view(s, raw): s.b += b'\0' * (-len(s.b) % 4); s.j['bufferViews'].append(dict(buffer=0, byteOffset=len(s.b), byteLength=len(raw))); s.b += raw; return len(s.j['bufferViews']) - 1
    def acc(s, a, typ, ct=5126, mm=False, norm=False):
        a = np.ascontiguousarray(a, {5126: '<f4', 5125: '<u4', 5121: 'u1', 5123: '<u2'}[ct]); d = dict(bufferView=s.view(a.tobytes()), componentType=ct, count=len(a), type=typ)
        if mm: d['min'] = [float(v) for v in a.min(0)]; d['max'] = [float(v) for v in a.max(0)]
        if norm: d['normalized'] = True
        s.j['accessors'].append(d); return len(s.j['accessors']) - 1
    def mat(s, name, **k):
        if name not in s.mt: s.mt[name] = len(s.j['materials']); s.j['materials'].append(dict(name=name, pbrMetallicRoughness=dict(metallicFactor=0, roughnessFactor=.8, **k)))
        return s.mt[name]
    def picture(s, raw, mime): s.j.setdefault('images', []).append(dict(bufferView=s.view(raw), mimeType=mime)); s.j.setdefault('samplers', [dict(magFilter=9729, minFilter=9987)]); s.j.setdefault('textures', []).append(dict(source=len(s.j['images']) - 1, sampler=0)); return len(s.j['textures']) - 1
    def mesh(s, name, prims, node=True, **nk):
        """prims: list of dict(p, n, i, mat, c=None (rgba 0..1), u=None, u2=None, jt=None, w=None)"""
        P = []
        for q in prims:
            at = dict(POSITION=s.acc(q['p'], 'VEC3', mm=True), NORMAL=s.acc(q['n'], 'VEC3'))
            if q.get('c') is not None: at['COLOR_0'] = s.acc(np.round(np.clip(q['c'], 0, 1) * 65535), 'VEC4', 5123, norm=True)
            if q.get('u') is not None: at['TEXCOORD_0'] = s.acc(q['u'], 'VEC2')
            if q.get('u2') is not None: at['TEXCOORD_1'] = s.acc(q['u2'], 'VEC2')
            if q.get('jt') is not None: at['JOINTS_0'] = s.acc(q['jt'], 'VEC4', 5121); at['WEIGHTS_0'] = s.acc(q['w'], 'VEC4')
            tg = [dict(POSITION=s.acc(d, 'VEC3', mm=True), NORMAL=s.acc(e, 'VEC3')) for _, d, e in q.get('shapes', [])]
            P.append(dict(attributes=at, indices=s.acc(np.asarray(q['i']).reshape(-1, 1), 'SCALAR', 5125), material=s.mat(q['mat']), **(dict(targets=tg) if tg else {})))
        nm = [x[0] for x in prims[0].get('shapes', [])]; s.j['meshes'].append(dict(name=name, primitives=P, **(dict(extras=dict(targetNames=nm), weights=[0.] * len(nm)) if nm else {}))); m = len(s.j['meshes']) - 1
        if node: s.j['nodes'].append(dict(name=name, mesh=m, **nk)); s.j['scenes'][0]['nodes'].append(len(s.j['nodes']) - 1)
        return m
    def save(s, f): s.b += b'\0' * (-len(s.b) % 4); s.j['buffers'] = [dict(byteLength=len(s.b))]; h = json.dumps(s.j, separators=(',', ':')).encode(); h += b' ' * (-len(h) % 4); open(f, 'wb').write(b'glTF' + struct.pack('<II', 2, 28 + len(h) + len(s.b)) + struct.pack('<I', len(h)) + b'JSON' + h + struct.pack('<I', len(s.b)) + b'BIN\0' + s.b)

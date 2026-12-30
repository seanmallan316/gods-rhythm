"""The five weapons: sculpts with colour, relief, roughness and metal maps, fitted to Asa's hand.
usage: python bake_arms.py <folder with blade/axe/spear/hammer/staff .glb and .png> <game/assets>
Each is stood upright with the grip at the origin; the shaft is slimmed where the fingers close."""
import sys, json, struct, numpy as np, cv2
SRC, OUT = sys.argv[1:3]
# length in body units, where the hand holds (0 bottom .. 1 top), how thick the shaft may be there, the part of the length that is shaft
SPEC = dict(staff=(1.264, .431, .0165, (.0, .70)), axe=(.84, .245, .0205, (.0, .78)), blade=(.95, .185, .0185, (.06, .28)), spear=(1.50, .287, .0170, (.0, .62)), hammer=(.84, .215, .0215, (.10, .68)))
Z = 1024; C = np.zeros((Z * 2, Z * 3, 3), 'u1'); N = np.zeros((Z * 2, Z * 3, 3), 'u1'); M = np.zeros((Z * 2, Z * 3, 3), 'u1'); H, VB, IB = {}, b'', b''; ICON = np.zeros((192, 192 * 5, 4), 'u1')
def glb(f):
    b = open(f, 'rb').read(); n = struct.unpack('<I', b[12:16])[0]; j = json.loads(b[20:20 + n]); return j, b[28 + n:]
def acc(j, B, i):
    a = j['accessors'][i]; v = j['bufferViews'][a['bufferView']]; t = {5126: 'f4', 5125: 'u4', 5123: 'u2', 5121: 'u1'}[a['componentType']]; k = dict(SCALAR=1, VEC2=2, VEC3=3, VEC4=4)[a['type']]; o = v.get('byteOffset', 0) + a.get('byteOffset', 0); s = v.get('byteStride', 0); w = np.dtype(t).itemsize * k
    if s and s != w: return np.stack([np.frombuffer(B, t, k, o + s * q) for q in range(a['count'])])
    return np.frombuffer(B, t, a['count'] * k, o).reshape(-1, k)
def img(j, B, t):
    v = j['bufferViews'][j['images'][j['textures'][t['index']]['source']]['bufferView']]; o = v.get('byteOffset', 0); return cv2.resize(cv2.imdecode(np.frombuffer(B, 'u1', v['byteLength'], o), 1), (Z, Z), interpolation=cv2.INTER_AREA)
ss = lambda a, b, x: (lambda t: t * t * (3 - 2 * t))(np.clip((x - a) / (b - a), 0, 1))
for slot, (n, (L, g, thick, (s0, s1))) in enumerate(SPEC.items()):
    j, B = glb(f'{SRC}/{n}.glb'); P, NM, UV, T = [], [], [], []; base = 0
    for me in j['meshes']:
        for q in me['primitives']: a = q['attributes']; p = acc(j, B, a['POSITION']); P.append(p); NM.append(acc(j, B, a['NORMAL'])); UV.append(acc(j, B, a['TEXCOORD_0'])); T.append(acc(j, B, q['indices']).ravel().astype('i8') + base); base += len(p)
    p, nm, uv, t = np.concatenate(P).astype('f8'), np.concatenate(NM).astype('f8'), np.concatenate(UV), np.concatenate(T); lo, hi = p.min(0), p.max(0); k = L / (hi[1] - lo[1]); p = (p - [0, lo[1], 0]) * k; u = p[:, 1] / L
    # the middle line of the shaft and how thick it is, slice by slice
    ys = np.linspace(0, 1, 60); mid = np.zeros((60, 2)); rad = np.zeros(60)
    for i, y in enumerate(ys):
        q = p[abs(u - y) < .02][:, [0, 2]]; q = q if len(q) > 5 else p[np.argsort(abs(u - y))[:30]][:, [0, 2]]; mid[i] = (np.percentile(q, 4, 0) + np.percentile(q, 96, 0)) / 2; rad[i] = np.hypot(*(q - mid[i]).T).mean()
    gi = int(g * 59); r0 = np.median(rad[max(0, gi - 3):gi + 4]); c0 = np.median(mid[max(0, gi - 3):gi + 4], 0); f = min(1.25, thick / r0); w = ss(s0 - .03, s0 + .04, u) * (1 - ss(s1 - .06, s1 + .02, u)) if s0 > 0 else 1 - ss(s1 - .06, s1 + .02, u)
    cx = np.interp(u, ys, mid[:, 0]); cz = np.interp(u, ys, mid[:, 1]); sc = 1 + (f - 1) * w; p[:, 0] = cx + (p[:, 0] - cx) * sc - c0[0]; p[:, 2] = cz + (p[:, 2] - cz) * sc - c0[1]; p[:, 1] -= g * L; nm[:, 0] /= sc; nm[:, 2] /= sc; nm /= np.maximum(1e-6, np.linalg.norm(nm, axis=1, keepdims=True))
    mat = j['materials'][0]; pb = mat['pbrMetallicRoughness']; c = img(j, B, pb['baseColorTexture']); mr = img(j, B, pb['metallicRoughnessTexture']); nn = img(j, B, mat['normalTexture']).astype('f4'); em = img(j, B, mat['emissiveTexture']) if 'emissiveTexture' in mat else None
    f3 = c[..., ::-1].astype('f4') / 255; R, G, Bl = f3[..., 0], f3[..., 1], f3[..., 2]; mx, mn = f3.max(-1), f3.min(-1); sat = (mx - mn) / np.maximum(mx, .01)
    glow = dict(blade=ss(.50, .72, R) * ss(.45, .68, sat) * (R > G * 1.2), axe=np.zeros_like(R), spear=ss(.72, .92, Bl) * ss(.40, .65, sat) * (Bl > R * 1.6), hammer=ss(.60, .88, Bl) * ss(.08, .26, sat) * .6, staff=ss(.50, .78, Bl) * ss(.35, .6, sat) * (Bl > R * 1.35))[n]
    if em is not None: glow = np.maximum(glow, em.max(-1) / 255.)
    # hollows and raised edges, read from the relief: hollows darken, edges shine
    nx, ny = nn[..., 2] / 127.5 - 1, nn[..., 1] / 127.5 - 1; dv = cv2.Sobel(nx, cv2.CV_32F, 1, 0) - cv2.Sobel(ny, cv2.CV_32F, 0, 1); cav = np.clip(.5 + .5 * (cv2.GaussianBlur(dv, (0, 0), 1.2) * .55 + cv2.GaussianBlur(dv, (0, 0), 4) * 1.6), 0, 1)
    x, y = slot % 3 * Z, slot // 3 * Z; C[y:y + Z, x:x + Z] = c; N[y:y + Z, x:x + Z] = np.stack([mr[..., 1], nn[..., 1], nn[..., 2]], -1); M[y:y + Z, x:x + Z] = np.stack([cav * 255, cv2.GaussianBlur(glow.astype('f4'), (0, 0), .8) * 255, mr[..., 0]], -1).astype('u1')
    U = (uv % 1.00001 + [slot % 3, slot // 3]) / [3, 2]; a = np.zeros(len(p), [('p', '<i2', 3), ('n', 'i1', 3), ('x', 'i1'), ('u', '<u2', 2), ('c', 'u1', 4)]); a['p'] = np.round(p * 16384); a['n'] = np.round(nm * 127); a['u'] = np.round(U * 65535); H[n] = dict(v=len(a), i=len(t), vo=len(VB), io=len(IB)); VB += a.tobytes(); IB += t.astype('<u2').tobytes() + b'\0' * (2 * (len(t) % 2))
    print(n, len(a), len(t) // 3, 'depth', (p.max(0) - p.min(0)).round(3), 'grip radius', round(r0, 4), '->', thick, 'y', p[:, 1].min().round(3), p[:, 1].max().round(3), 'glow', round(float((glow > .5).mean()), 4), 'metal', round(float(mr[..., 0].mean() / 255), 2))
    # its picture for the buttons
    q = cv2.imread(f'{SRC}/{n}.png'); m = np.full(q.shape[:2], cv2.GC_PR_BGD, 'u1'); lab = cv2.cvtColor(q, cv2.COLOR_BGR2LAB).astype('f4'); bg = np.median(np.concatenate([lab[:, :60].reshape(-1, 3), lab[:, -60:].reshape(-1, 3)]), 0); d = np.linalg.norm(lab - bg, axis=2); m[d > 26] = cv2.GC_PR_FGD; m[d > 60] = cv2.GC_FGD; m[:, :20] = m[:, -20:] = 0; cv2.grabCut(q, m, None, np.zeros((1, 65)), np.zeros((1, 65)), 3, cv2.GC_INIT_WITH_MASK); al = np.where((m == 1) | (m == 3), 255, 0).astype('u1'); yy, xx = np.where(al > 0); q = np.dstack([q, al])[yy.min():yy.max() + 1, xx.min():xx.max() + 1]; h, w_ = q.shape[:2]; S = int(np.hypot(h, w_)) + 4; can = np.zeros((S, S, 4), 'u1'); oy, ox = (S - h) // 2, (S - w_) // 2; can[oy:oy + h, ox:ox + w_] = q; can[..., :3] = can[..., :3] * (can[..., 3:] > 0); can = cv2.warpAffine(can, cv2.getRotationMatrix2D((S / 2, S / 2), -45, 1.12 if n in ('hammer', 'axe') else 1.28), (S, S), flags=cv2.INTER_AREA); ICON[:, slot * 192:slot * 192 + 192] = cv2.resize(can, (192, 192), interpolation=cv2.INTER_AREA)
for f, i, q in (('c', C, 90), ('n', N, 90)): cv2.imwrite(f'{OUT}/arms_{f}.webp', i, [cv2.IMWRITE_WEBP_QUALITY, q])
cv2.imwrite(f'{OUT}/arms_m.webp', cv2.resize(M, None, fx=.5, fy=.5, interpolation=cv2.INTER_AREA), [cv2.IMWRITE_WEBP_QUALITY, 88]); cv2.imwrite(f'{OUT}/arms_i.webp', ICON, [cv2.IMWRITE_WEBP_QUALITY, 92]); h = json.dumps(dict(m=H, vb=len(VB))).encode(); h += b' ' * (-(len(h)) % 4); open(f'{OUT}/arms.bin', 'wb').write(struct.pack('<I', len(h)) + h + VB + IB)

"""Paints the chart of the isles from the world itself, one point to a metre: chart.py <world folder> <chart.json from the bot> <out folder>
   Nine sheets of 2048 (chart_0_0 ... chart_2_2) for looking closely, and chart.webp, the whole at a glance. What stands on the land (houses, trees, bridges) is drawn by the game on top, sharp at any size: things.bin"""
import sys, json, struct, io, cv2, numpy as np
W, CH, OUT = sys.argv[1:4]; J = json.load(open(W + '/world.json')); D = json.load(open(CH)); N = J['size']; S = 6144; rng = np.random.default_rng(3)
big = lambda a, i=cv2.INTER_CUBIC: cv2.resize(a, (S, S), interpolation=i); ss = lambda a, b, x: (lambda t: t * t * (3 - 2 * t))(np.clip((x - a) / (b - a), 0, 1))
h2 = np.fromfile(W + '/height.bin', '<u2').reshape(N, N).astype('f4') / 65535 * J['hrange'] + J['hmin']; w2 = np.fromfile(W + '/water.bin', '<u2').reshape(1536, 1536).astype('f4'); png = lambda f: cv2.imread(W + '/' + f, -1).astype('f4') / 255
g = big(png('ground.png')); G2 = png('ground2.png'); wash = big(cv2.GaussianBlur(png('wash.png')[..., :3], (0, 0), 1.2)); GR = dict(b=g[..., 0], g=g[..., 1], r=g[..., 2], a=g[..., 3]); cob = big(G2[..., 0]); red = big(G2[..., 2])
h = big(h2); gx = cv2.Sobel(cv2.GaussianBlur(h, (0, 0), 1.6), cv2.CV_32F, 1, 0, scale=1 / 8); gy = cv2.Sobel(cv2.GaussianBlur(h, (0, 0), 1.6), cv2.CV_32F, 0, 1, scale=1 / 8); sl = np.hypot(gx, gy); shade = np.clip(1 - (gx * .62 + gy * .78) * .95 / np.sqrt(1 + sl * sl), .35, 1.75)
wide = cv2.GaussianBlur(h, (0, 0), 26); relief = np.clip((h - wide) / 34, -.5, .5); noise = lambda s, k: big(cv2.GaussianBlur(rng.normal(size=(S // k, S // k)).astype('f4'), (0, 0), s)) * s * 3.3
n1, n2, n3 = noise(5, 4), noise(3, 8), noise(1.4, 1); C = lambda *c: np.array(c[::-1], 'f4')
mix = lambda a, b, t: a * (1 - t[..., None]) + b * t[..., None]
land = np.zeros((S, S, 3), 'f4') + C(.60, .74, .36); land = mix(land, C(.47, .66, .30), ss(-.2, .5, n1)); land = land * .72 + wash * .30; land = mix(land, C(.30, .47, .25), ss(.25, .8, GR['g']) * .75); land = mix(land, C(.86, .62, .36), ss(.3, .7, red) * .8); land = mix(land, C(.95, .86, .62), ss(.3, .7, GR['a'])); land = mix(land, C(.92, .96, 1.0), ss(.2, .6, GR['b']))
rock = ss(.75, 1.25, sl); land = mix(land, C(.60, .56, .54), rock * .85); land *= (1 + n3[..., None] * .05 + n2[..., None] * .035)
pth = ss(.26, .52, GR['r']) * (1 - ss(.2, .5, GR['b']) * .4); ed = np.clip(cv2.GaussianBlur((pth > .5).astype('f4'), (0, 0), 1.6) * 2, 0, 1) - (pth > .5); land = mix(land, C(.42, .30, .18), np.clip(ed, 0, 1) * .55); land = mix(land, C(.88, .74, .50), pth); stones = (np.sin(np.arange(S)[None] * 1.9 + n2 * 9) * np.sin(np.arange(S)[:, None] * 1.9 + n1 * 9) > .25); land = mix(land, C(.66, .64, .66) * 1.0, ss(.12, .42, cob)); land = np.where((stones & (cob > .3))[..., None], land * .86, land)
land *= (shade[..., None] * .62 + .40) * (1 + relief[..., None] * .5)
lv = lambda step, w: np.clip(1 - np.abs((h / step + .5) % 1 - .5) * step / np.maximum(sl, .02) / w, 0, 1)
ct = lv(10, .75) * .26 * (1 - rock * .6); cm = lv(50, 1.2) * .42; line = np.maximum(ct, cm) * (h > 3); land = mix(land, C(.34, .22, .12), line)
wl = cv2.resize(np.where(w2 > 0, w2 * 0.009765774013885 - 120, -999), (S, S), interpolation=cv2.INTER_NEAREST); lake = (wl > h) & (wl > -900); sea = h < 0; wet = sea | lake; dep = np.where(sea, -h, np.where(lake, wl - h, 0)); wetb = cv2.GaussianBlur(wet.astype('f4'), (0, 0), 1.3); wet = wetb > .5
dist = cv2.distanceTransform(wet.astype('u1'), cv2.DIST_L2, 5); q = ss(0, 26, dep); seac = mix(np.zeros((S, S, 3), 'f4') + C(.56, .84, .84), C(.22, .52, .72), q); seac = mix(seac, C(.12, .34, .58), ss(20, 70, dep)); seac *= 1 + n1[..., None] * .05
for k, a in ((5, .55), (12, .32), (22, .18)): seac = mix(seac, C(.92, .98, .98), np.exp(-((dist - k - n2 * 2.2) / .9) ** 2) * a * sea)
wv = (np.sin((np.arange(S)[:, None] * .20 + n1 * 5 + np.sin(np.arange(S)[None] * .11) * 1.2)) > .965) & (np.sin(np.arange(S)[None] * .045 + n2 * 6) > .55) & (dist > 34); seac = np.where(wv[..., None], seac * .86, seac)
o = np.where(wet[..., None], seac, land); shore = np.exp(-(cv2.distanceTransform((~wet).astype('u1'), cv2.DIST_L2, 5) / 1.5) ** 2) * ~wet; o = mix(o, C(.20, .22, .30), np.clip(shore * .85, 0, .85))
# ---- what grows and stands on it, each with its shadow to the lower right
o = np.ascontiguousarray(np.clip(o * 255, 0, 255).astype('u1')); T = np.fromfile(CH.replace('chart.json', 'trees.bin'), '<f4').reshape(-1, 5); PX = lambda v: int((v + 3072) * 16)
PAL = [(112, 158, 84), (134, 172, 78), (62, 110, 84), (120, 156, 122), (214, 158, 62), (206, 96, 58), (222, 146, 172), (152, 128, 206), (214, 226, 238), (196, 74, 88)]; dk = lambda c, k: tuple(int(max(0, min(255, v * k))) for v in c[::-1]); sh = o.copy()
R = {0: 3.3, 1: 2.5, 2: 2.5, 3: 2.3, 4: 1.2, 5: 1.1, 6: .9, 7: 5.0, 8: 1.3, 9: .8, 10: 1.0}
for x, z, g_, f, q in T:
    r = R[int(f)] * g_; X, Z = PX(x + r * .45), PX(z + r * .5)
    if r > .7 and f != 7: cv2.circle(sh, (X, Z), int(r * 16), (52, 62, 44), -1, cv2.LINE_AA, 4)
o = cv2.addWeighted(o, .55, sh, .45, 0)
for x, z, g_, f, q in T[np.argsort(T[:, 1])]:
    f = int(f); r = R[f] * g_; X, Z = PX(x), PX(z)
    if h[min(S - 1, max(0, Z // 16)), min(S - 1, max(0, X // 16))] < .3 and f not in (6,): continue
    if f in (0, 5): c = PAL[int(q)]; cv2.circle(o, (X, Z), int(r * 16), dk(c, .62), -1, cv2.LINE_AA, 4); cv2.circle(o, (PX(x - r * .12), PX(z - r * .14)), int(r * 13), dk(c, .92), -1, cv2.LINE_AA, 4); cv2.circle(o, (PX(x - r * .32), PX(z - r * .36)), int(r * 7), dk(c, 1.2), -1, cv2.LINE_AA, 4)
    elif f in (1, 2, 3): c = {1: (58, 104, 78), 2: (206, 222, 232), 3: (112, 160, 74)}[f]; k = 8 if f < 3 else 7; P = np.array([[PX(x + np.cos(a * np.pi / k) * r * (1 if a % 2 == 0 else .55)), PX(z + np.sin(a * np.pi / k) * r * (1 if a % 2 == 0 else .55))] for a in range(2 * k)], 'i4'); cv2.fillPoly(o, [P], dk(c, .8), cv2.LINE_AA, 4); cv2.circle(o, (PX(x - r * .2), PX(z - r * .2)), int(r * 6), dk(c, 1.22), -1, cv2.LINE_AA, 4)
    elif f in (6, 7): cv2.circle(o, (X, Z), int(r * 16), dk((132, 126, 130), .8), -1, cv2.LINE_AA, 4); cv2.circle(o, (PX(x - r * .25), PX(z - r * .25)), int(r * 9), dk((170, 164, 164), 1.05), -1, cv2.LINE_AA, 4)
    elif f == 8: cv2.circle(o, (X, Z), int(r * 16), (236, 206, 140), -1, cv2.LINE_AA, 4)
    elif f in (4, 10): cv2.line(o, (PX(x - r), PX(z - r * .4)), (PX(x + r), PX(z + r * .4)), (64, 84, 112), 1, cv2.LINE_AA, 4)
ROOF = dict(home=(188, 96, 62), amberh=(206, 134, 58), sea=(86, 132, 158), frost=(150, 166, 196), fhouse=(112, 88, 126)); things = []
def quad(x, z, a, w, d): c, s_ = np.cos(a), np.sin(a); return [(x + c * u * w / 2 - s_ * v * d / 2, z + s_ * u * w / 2 + c * v * d / 2) for u, v in ((-1, -1), (1, -1), (1, 1), (-1, 1))]
poly = lambda P, c: cv2.fillPoly(o, [np.array([[PX(a), PX(b)] for a, b in P], 'i4')], dk(c, 1), cv2.LINE_AA, 4); K = dict(dock=1, bridge=2, fence=3, stonewall=3, tent=4, stall0=5, stall2=5, well=6, shrine=7, mill=8, lighthouse=9, watchtower=9, campfire=10, ruinwall=11, pillar=12, pillarb=12, menhir0=12, menhir1=12, menhir2=12, the_songtree=13, the_stone=14, fwall=15, fkeep=15, ftower=15, fgate=15, organ=16, wreck=17, arch=11, rockarch=11, icespire=18)
for n, L in D['placed'].items():
    base = n.rstrip('0123456789')
    for x, z, a, w, d, t in L:
        w, d = abs(w), abs(d)
        if base in ROOF and n != 'seawall': things.append([0, x, z, a, w, d, list(ROOF).index(base)])
        elif n in K: things.append([K[n], x, z, a, w, d, 0])
order = {3: 0, 1: 1, 2: 1, 15: 2}
for k, x, z, a, w, d, q in sorted(things, key=lambda t: order.get(t[0], 3)):
    if k == 0: poly(quad(x + 1.6, z + 1.8, a, w, d), (58, 62, 48)); c = list(ROOF.values())[q]; P = quad(x, z, a, w, d); poly(P, tuple(v * .72 for v in c)); m1 = ((P[0][0] + P[3][0]) / 2, (P[0][1] + P[3][1]) / 2); m2 = ((P[1][0] + P[2][0]) / 2, (P[1][1] + P[2][1]) / 2); poly([P[0], P[1], m2, m1], tuple(min(255, v * 1.16) for v in c))
    elif k in (1, 2): poly(quad(x, z, a, w, d), (150, 108, 66))
    elif k == 3: poly(quad(x, z, a, max(w, d), .5), (112, 82, 54))
    elif k == 15: poly(quad(x + 2.5, z + 3, a, w, d), (56, 54, 60)); poly(quad(x, z, a, w, d), (122, 112, 134))
    elif k in (5, 4): poly(quad(x, z, a, w, d), (206, 88, 74) if k == 5 else (214, 196, 150))
    else: cv2.circle(o, (PX(x), PX(z)), int(min(max(w, d) / 2, 14) * 16), dk({7: (232, 206, 120), 13: (232, 150, 190), 14: (120, 190, 220), 16: (140, 128, 158), 18: (190, 226, 240)}.get(k, (150, 144, 142)), 1), -1, cv2.LINE_AA, 4)
B = np.array(things, '<f4'); T2 = T[np.isin(T[:, 3], (0, 1, 2, 3, 5, 6, 7, 8))].copy(); hd = json.dumps(dict(n=len(B), t=len(T2))).encode(); open(W + '/things.bin', 'wb').write(struct.pack('<I', len(hd)) + hd + b' ' * (-len(hd) % 4) + B.tobytes() + T2.astype('<f4').tobytes()); print(len(B), 'things', len(T2), 'trees and rocks')
o = o.astype('f4') / 255
yy, xx = np.mgrid[-1:1:S * 1j, -1:1:S * 1j].astype('f4'); v = ss(.86, 1.12, np.hypot(xx, yy)) ; o = mix(o, C(.78, .70, .54), v * .35); o = np.clip(o * 255, 0, 255).astype('u1')
def fall(p): x, z = p; return (int((x + 3072) * 16), int((z + 3072) * 16))
for a in range(3):
    for b in range(3): cv2.imwrite(f'{OUT}/chart_{b}_{a}.webp', o[a * 2048:a * 2048 + 2048, b * 2048:b * 2048 + 2048], [cv2.IMWRITE_WEBP_QUALITY, 90])
cv2.imwrite(OUT + '/chart.webp', cv2.resize(o, (2048, 2048), interpolation=cv2.INTER_AREA), [cv2.IMWRITE_WEBP_QUALITY, 90]); cv2.imwrite('/tmp/chart_s.jpg', cv2.resize(o, (1400, 1400), interpolation=3)); x, y = 3072 - 150 - 300, 3072 + 1330 - 300; cv2.imwrite('/tmp/chart_h.jpg', o[y:y + 600, x:x + 700]); import os; print('sheets', [os.path.getsize(f'{OUT}/chart_{b}_{a}.webp') // 1024 for a in range(3) for b in range(3)], 'KB; whole', os.path.getsize(OUT + '/chart.webp') // 1024)

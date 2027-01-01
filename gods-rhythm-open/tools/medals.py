"""Portrait medals for the people of the wilds, from their paintings (tools/cast/*.jpg), added to ui/medals.png and .json"""
import cv2, json, numpy as np, os
D = os.path.dirname(os.path.abspath(__file__)); U = D + '/../game/ui/'
A = cv2.imread(U + 'medals.png', -1); J = json.load(open(U + 'medals.json'))
# name: file, middle of the face x, y and size of the head on the 896x1200 painting, colour behind
N = {'Edda the Miller': ('edda', 438, 165, 150, (205, 160, 90)), 'Bessa': ('bessa', 452, 205, 285, (120, 190, 235)), 'Ilse the Healer': ('ilse', 446, 175, 150, (150, 170, 60)), 'Old Harl': ('harl', 448, 190, 165, (170, 120, 60)), 'Brenna Bellringer': ('brenna', 455, 150, 150, (80, 150, 220)), 'Corin the Trader': ('corin', 446, 178, 165, (150, 90, 170)), 'Wren the Mapmaker': ('wren', 448, 175, 150, (110, 190, 130)), 'Sigga of the Pass': ('sigga', 452, 175, 165, (220, 190, 150)), 'Ser Darro': ('darro', 448, 165, 155, (80, 80, 170)), 'Hilde the Carpenter': ('hilde', 453, 172, 150, (90, 190, 235)), 'Tove': ('tove', 474, 158, 155, (235, 180, 200)), 'Gorm': ('gorm', 448, 205, 165, (110, 190, 140)), 'Quill the Lorekeeper': ('quill', 458, 205, 205, (150, 90, 70)), 'The First Singer': ('singer', 512, 420, 560, (150, 150, 90)), 'The Lumari': ('lumari', 448, 575, 640, (190, 130, 110)), 'Nan Perrin': ('nan', 455, 255, 215, (90, 170, 235)),
     # added later, on slots of their own: only these three were drawn in that run
     'Queen Morwenna': ('morwenna', 448, 160, 150, (205, 150, 70)), 'Brannoc': ('brannoc', 420, 150, 150, (150, 160, 60)), 'Wenna': ('wenna', 448, 265, 270, (190, 170, 80))}
# those the silence had bound: medals.py freed draws only them, below all others
F = {'Rowan': ('rowan', 450, 145, 150, (90, 170, 120)), 'Elsie': ('elsie', 454, 168, 160, (200, 170, 90)), 'Davin': ('davin', 458, 172, 160, (110, 180, 240)), 'Sir Alaric': ('alaric', 454, 150, 155, (200, 170, 140)), 'The Guardian': ('keeper', 428, 232, 210, (110, 190, 120)), 'Edran': ('edran', 462, 164, 155, (150, 190, 235))}
import sys
if 'freed' in sys.argv: N = F
if 'live' in sys.argv: # medals.py live <folder of --clipview=heads>: every picture is taken from the very head that walks about in the game, so picture and person are always the same
    L_ = sys.argv[sys.argv.index('live') + 1]; g_ = lambda k: A[J[k][1]:J[k][1] + 256, J[k][0]:J[k][0] + 256].astype('f4'); rx = g_('ringx'); R_ = np.zeros((256, 256, 4), 'f4'); q_ = cv2.resize(rx, None, fx=.875, fy=.875, interpolation=cv2.INTER_AREA); R_[34:34 + q_.shape[0], 16:16 + q_.shape[1]] = q_[:222]; yy, xx = np.mgrid[:256, :256].astype('f4'); r_ = np.hypot(xx - 128, yy - 145); disc_ = np.clip(83 - r_, 0, 1); n_ = 0
    for k in [k for k in J if os.path.exists(f"{L_}/f_{k.replace(' ', '_')}.png")]:
        f = cv2.imread(f"{L_}/f_{k.replace(' ', '_')}.png", -1); h = cv2.resize(cv2.imread(f"{L_}/r_{k.replace(' ', '_')}.png", -1), (256, 256), interpolation=cv2.INTER_AREA).astype('f4'); x, y, _, _ = J[k]; A[y:y + 256, x:x + 256] = f; n_ += 1
        b = np.array([150, 110, 95], 'f4') * (1.1 - r_ / 160)[..., None]; o = np.zeros((256, 256, 4), 'f4'); o[:, :, :3] = b; o[:, :, 3] = disc_ * 255; a_ = R_[:, :, 3:] / 255; o[:, :, :3] = o[:, :, :3] * (1 - a_) + R_[:, :, :3] * a_; o[:, :, 3] = np.maximum(o[:, :, 3], R_[:, :, 3]); m = (h[:, :, 3] / 255 * np.where(yy < 112, 1, np.clip(83 - r_, 0, 1)) * np.clip((yy - 4) / 6, 0, 1))[..., None]; o[:, :, :3] = o[:, :, :3] * (1 - m) + (h[:, :, :3] * .06 + np.array([62, 38, 32], 'f4')) * m; o[:, :, 3] = np.maximum(o[:, :, 3], m[..., 0] * 255)
        if 'dim ' + k in J: x, y, _, _ = J['dim ' + k]; A[y:y + 256, x:x + 256] = np.clip(o, 0, 255).astype('u1')
    cv2.imwrite(U + 'medals.png', A); print(n_, 'pictures from life'); sys.exit()
def piece(k): x, y, w, h = J[k]; return A[y:y + h, x:x + w].astype('f4')
def ring(k): r = cv2.resize(piece(k), None, fx=.875, fy=.875, interpolation=cv2.INTER_AREA); o = np.zeros((256, 256, 4), 'f4'); y, x = 146 - r.shape[0] // 2, 128 - r.shape[1] // 2; h = min(256 - y, r.shape[0]); o[y:y + h, x:x + r.shape[1]] = r[:h]; return o
def over(b, f, a): return np.dstack([b[:, :, :3] * (1 - a[..., None]) + f * a[..., None], np.maximum(b[:, :, 3], a * 255)])
HG = 3072 if N is F else 2560
if A.shape[0] < HG: A = np.vstack([A, np.zeros((HG - A.shape[0], A.shape[1], 4), 'u1')])
yy, xx = np.mgrid[:256, :256].astype('f4'); r = np.hypot(xx - 128, yy - 146); disc = np.clip(82 - r, 0, 1); slot = [(x, y) for y in (1280, 1536, 1792, 2048, 2304) for x in range(0, 2048, 256)][1:]; i = 0
if N is F: slot = [(x, y) for y in (2560, 2816) for x in range(0, 2048, 256)]
for n, (f, cx, cy, s, col) in N.items():
    im = cv2.imread(f'{D}/cast/{f}.jpg'); m = np.full(im.shape[:2], cv2.GC_PR_BGD, 'u1'); bg = cv2.GaussianBlur(im, (0, 0), 2).astype('f4'); far = np.abs(bg - np.median(np.vstack([bg[:, :20].reshape(-1, 3), bg[:, -20:].reshape(-1, 3)]), 0)).max(2); m[far > 26] = cv2.GC_PR_FGD; m[far > 70] = cv2.GC_FGD; m[:, :60] = m[:, -60:] = 0; m[:12] = 0
    if f == 'nan': cv2.ellipse(m, (452, 246), (112, 118), 0, 0, 360, int(cv2.GC_FGD), -1)
    cut = 1150 if f in ('lumari', 'singer') else 700; top = im[:cut]; mt = m[:cut].copy(); cv2.grabCut(top, mt, None, np.zeros((1, 65)), np.zeros((1, 65)), 4, cv2.GC_INIT_WITH_MASK); a = ((mt == 1) | (mt == 3)).astype('u1'); k, l, st, _ = cv2.connectedComponentsWithStats(a); a = (l == 1 + st[1:, 4].argmax()).astype('f4'); a = cv2.GaussianBlur(cv2.erode(a, np.ones((3, 3))), (0, 0), 1.0)
    z = 96. / s; M = np.float32([[z, 0, 128 - cx * z], [0, z, 118 - cy * z]]); P = cv2.warpAffine(top, M, (256, 256), flags=cv2.INTER_AREA).astype('f4'); a = cv2.warpAffine(a, M, (256, 256), flags=cv2.INTER_AREA)
    a = a * np.where(yy < 112, 1, disc) * np.clip((yy - 14) / 6, 0, 1); ang = np.arctan2(yy - 160, xx - 128); ray = .5 + .5 * np.sign(np.sin(ang * 14)); c = np.array(col, 'f4'); B = c * (1.25 - r / 130)[..., None] * (1 + .10 * ray)[..., None]
    for d in (0, 1):
        o = np.zeros((256, 256, 4), 'f4'); b = B if not d else np.array([150, 110, 95], 'f4') * (1.1 - r / 160)[..., None]; p = P * 1.06 if not d else P * .06 + np.array([62, 38, 32], 'f4'); o = over(o, np.clip(b, 0, 255), disc); R = ring('ringx' if d else 'ring'); inside = a * (r < 84); o = over(o, p, inside); o = over(o, R[:, :, :3], R[:, :, 3] / 255); o = over(o, p, a * (yy < 128))
        x, y = slot[i]; i += 1; A[y:y + 256, x:x + 256] = np.clip(o, 0, 255).astype('u1'); J[('dim ' if d else '') + n] = [x, y, 256, 256]
cv2.imwrite(U + 'medals.png', A); json.dump(J, open(U + 'medals.json', 'w')); q = A[1280:].astype('f4'); al = q[:, :, 3:] / 255; cv2.imwrite('/tmp/medals_new.jpg', q[:, :, :3] * al + 90 * (1 - al))

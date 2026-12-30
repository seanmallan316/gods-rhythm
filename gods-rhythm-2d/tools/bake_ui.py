#!/usr/bin/env python3
"""Interface art, cut from the Helix, Song Key and boat concept sheets.
  python3 tools/bake_ui.py <path to docs/concept-art> <output folder>"""
import sys, json, math, cv2, numpy as np
import bake_sprites as B
from procedural import Img, ramp, hx, noise, WOOD, STONE
SRC, OUT = sys.argv[1], sys.argv[2]; P = SRC+'/props/'; ui = {}
def black(name, box, thr=.13, keepglow=False, solid=True):
    x0, y0, x1, y1 = box; im = cv2.imread(P+name)[y0:y1, x0:x1].astype(np.float32)/255; v = cv2.GaussianBlur(im.max(-1), (0, 0), 1.5); m = (v > thr).astype(np.uint8)
    m = cv2.morphologyEx(m, cv2.MORPH_CLOSE, np.ones((9, 9), np.uint8)); m = cv2.morphologyEx(m, cv2.MORPH_OPEN, np.ones((9, 9), np.uint8)); cs, _ = cv2.findContours(m, cv2.RETR_EXTERNAL, cv2.CHAIN_APPROX_NONE); a = np.zeros_like(m)
    cs = sorted(cs, key=cv2.contourArea)[-1:]; cv2.drawContours(a, cs, -1, 1, -1)
    if not solid: a = a & m
    return np.dstack([im*255, a*255]).astype(np.uint8)
def fit(im, h, sat=1.2, gain=1.1, k=22, outline=True, w=None):
    n, lab, st, _ = cv2.connectedComponentsWithStats((im[..., 3] > 0).astype(np.uint8)); im = im.copy(); im[(lab > 0) & (st[lab, 4] < st[1:, 4].max()*.2), 3] = 0
    ys, xs = np.where(im[..., 3] > 0); im = im[ys.min():ys.max()+1, xs.min():xs.max()+1]; H, W = im.shape[:2]; s = (h/H) if h else w/W; c = B.Canvas(max(2, round(W*s))+2, max(2, round(H*s))+2); c.draw(im, (0, 0), (1, 1), s); return B.finish([c.small()], k, None, outline, sat=sat, gain=gain)[0]
def put(n, im): ui[n] = im
def ring(d, w, pal, gems=True):
    I = Img(d, d); c = d/2-.5; r = np.hypot(I.xx-c, I.yy-c); a = np.arctan2(I.yy-c, I.xx-c); m = (r < d/2-1) & (r > d/2-1-w); t = (r-(d/2-1-w))/w
    v = .55-np.sin(a+.7)*.0+(-(np.cos(a)*.45+np.sin(a)*.7))*.42*np.sign(t-.5)*1; kn = np.sin(a*round(d*.55))*np.cos(t*3.14*1.0)*.28; v = v*.8+.12+kn*(abs(t-.5) < .34); v[(t < .14) | (t > .86)] += .16; I.put(m, pal[np.clip((v*6).astype(int), 0, 5)])
    if gems:
        for i, col in enumerate(('#fa5c54', '#fccc40', '#4d9efa', '#5cdb73')): q = -math.pi*.75+i*math.pi/2; x, y = c+math.cos(q)*(d/2-1-w/2), c+math.sin(q)*(d/2-1-w/2); I.put(I.disc(x, y, 2.4), hx('#3a2210')); I.put(I.disc(x, y, 1.6), hx(col)); I.put(I.rect(round(x-.7), round(y-.9), 1, 1), hx('#ffffff'))
    return I.outline(.2).p
GOLD = ramp('#4a2a10', '#7d4a18', '#b27a26', '#dca640', '#f4cf6e', '#fff1b8'); IRON = ramp('#1f1f2b', '#34343f', '#50505e', '#73737f', '#9c9ca6', '#c9c9cf')
def bead(d, pal):
    I = Img(d, d); c = d/2-.5; r = np.hypot(I.xx-c, I.yy-c)/(d/2); v = .95-r*.55+((c-I.xx)*.5+(c-I.yy)*.8)/d*.7; I.put(r < 1, pal[np.clip((v*5).astype(int), 0, 5)]); I.put(I.rect(round(c-d*.22), round(c-d*.26), max(1, d//5), 1), hx('#ffffff')); return I.outline(.3).p
PALS = dict(a=ramp('#5a1018', '#94202a', '#d0383a', '#fa5c54', '#ff9c88', '#ffe0d6'), t=ramp('#6a3c08', '#a8680e', '#dc9a1c', '#fccc40', '#ffe384', '#fff8d4'), c=ramp('#122a66', '#1f4ea4', '#2f74d8', '#4d9efa', '#90c8ff', '#e0f2ff'), g=ramp('#0f4420', '#1c7034', '#34a850', '#5cdb73', '#a0f0a8', '#e4ffe2'), x=ramp('#22222c', '#33333f', '#464654', '#5c5c6a', '#777785', '#9a9aa6'), o=GOLD)
def plank(w, h, seed):
    I = Img(w, h); r = np.random.default_rng(seed); e = lambda y: 2+(noise(h, 1, 3, seed)[y, 0]*3); m = np.zeros((h, w), bool)
    for y in range(1, h-1): m[y, int(1+r.random()*2+(2 if y in (1, h-2) else 0)):w-int(1+r.random()*2+(2 if y in (1, h-2) else 0))] = True
    g = noise(h, w, 24, seed)*.0+cv2.resize(r.random((h, w//14+2)).astype(np.float32), (w, h), interpolation=cv2.INTER_CUBIC); v = .52+(g-.5)*.5+(I.yy < 3)*.22-(I.yy > h-4)*.22+(noise(h, w, 9, seed+1)-.5)*.2; I.put(m, WOOD[np.clip((v*6).astype(int), 0, 5)])
    for x in (6, w-7): I.put(I.disc(x, h/2-.5, 2), hx('#2c2118')); I.put(I.rect(x-1, h//2-1, 1, 1), hx('#c9b28a'))
    return I.outline(.22).p
def cloth(w, h):
    n = noise(h, w, 30, 5)*.5+noise(h, w, 12, 6)*.3+noise(h, w, 4, 7)*.2; r = np.random.default_rng(2).random((h, w)); pal = ramp('#cda873', '#dcbc88', '#e8cc9c', '#f1dcb2', '#f7e7c6', '#fbf0d8'); v = .62+(n-.5)*1.0+(r-.5)*.10; o = np.zeros((h, w, 4), np.uint8); o[..., :3] = pal[np.clip((v*6).astype(int), 0, 5)]; o[..., 3] = 255; return o
def icon(k):
    I = Img(20, 20); w = lambda s: hx(s)
    if k == 'bolt': I.put(I.poly([(12, 0), (4, 11), (9, 11), (6, 19), (16, 7), (11, 7), (15, 0)]), w('#8fd0ff')); I.put(I.poly([(12, 2), (6, 10), (11, 10), (8, 16), (14, 8), (9, 8), (13, 2)]), w('#eaf8ff'))
    if k == 'spark':
        for a in range(8): q = a*math.pi/4; L = 8.5 if a % 2 == 0 else 5; I.put(I.line([(9.5, 9.5), (9.5+math.cos(q)*L, 9.5+math.sin(q)*L)], 1), w('#ffe184'))
        I.put(I.disc(9.5, 9.5, 4), w('#fccc40')); I.put(I.disc(9, 9, 2.4), w('#fffbe0'))
    if k == 'roll':
        for i in range(26): q = i/26*5.2-1; r = 7.5; I.put(I.disc(9.5+math.cos(q)*r, 9.5+math.sin(q)*r, .8+i*.05), w(['#4d9efa', '#90c8ff', '#e0f2ff'][i//9]))
        I.put(I.poly([(12, 13), (19, 13), (14, 19)]), w('#e0f2ff')); I.put(I.disc(9.5, 9.5, 2.6), w('#5b9fd8'))
    if k == 'talk': I.put(I.disc(9.5, 8, 9, 7), w('#f7e7c6')); I.put(I.poly([(4, 12), (3, 19), (11, 14)]), w('#f7e7c6')); [I.put(I.disc(x, 8, 1.4), w('#5a3a28')) for x in (5, 9.5, 14)]
    if k == 'jump': I.put(I.poly([(9.5, 1), (18, 10), (12.5, 10), (12.5, 14), (6.5, 14), (6.5, 10), (1, 10)]), w('#5cdb73')); I.put(I.poly([(9.5, 3), (14, 8), (5, 8)]), w('#c8ffd0')); I.put(I.rect(5, 16, 10, 2), w('#5cdb73'))
    if k == 'pause': I.put(I.rect(4, 3, 4, 14), w('#fff1b8')); I.put(I.rect(12, 3, 4, 14), w('#fff1b8'))
    if k == 'up': I.put(I.poly([(9.5, 3), (17, 15), (2, 15)]), w('#fff1b8'))
    return I.outline(.18).p
def staffico():
    im = B.load('props/asa_staff.png'); im = np.rot90(im).copy(); im = cv2.warpAffine(im, cv2.getRotationMatrix2D((im.shape[1]/2, im.shape[0]/2), -40, 1), (im.shape[1], im.shape[0])); M = np.float32([[1, 0, 700], [0, 1, 0]]); base = B.load('props/asa_staff.png'); s = 2300; c = np.zeros((s, s, 4), np.uint8); h, w = base.shape[:2]; c[(s-h)//2:(s-h)//2+h, (s-w)//2:(s-w)//2+w] = base; c = cv2.warpAffine(c, cv2.getRotationMatrix2D((s/2, s/2), 48, 1), (s, s)); return fit(c, 24, k=14)
def portrait(n, src, x, y, r, bg0, bg1, d, bgm='white', thr=228):
    q = B.load('characters/'+src, bg=bgm, thr=thr); h, w = q.shape[:2]; q = cv2.copyMakeBorder(q, r, r, r, r, cv2.BORDER_CONSTANT, value=(0, 0, 0, 0))[y:y+2*r, x:x+2*r]; c = B.Canvas(d, d); c.draw(q, (0, 0), (0, 0), d/(2*r)); f = c.small(); g = np.linspace(0, 1, d)[:, None, None]; bg = hx(bg0)[None, None]*(1-g)+hx(bg1)[None, None]*g; bg = np.repeat(bg, d, 1)/255; dith = (np.indices((d, d)).sum(0) % 2)[..., None]*.02
    f = B.grade(B.sharpen(f), 1.2, 1.05, 1.1); a = f[..., 3:]; ol = cv2.dilate(a[..., 0], np.ones((3, 3)))[..., None]-a; o = f[..., :3]*a+(1-a)*(bg+dith)*(1-ol*.75); yy, xx = np.mgrid[0:d, 0:d]; m = np.hypot(xx-d/2+.5, yy-d/2+.5) < d/2; return np.dstack([np.clip(o, 0, 1)*255, m*255]).astype(np.uint8)
FACES = [('Asa', 'asa_front.png', 510, 175, 190, '#7fc4e8', '#2b5f96', 'gray', 228), ('Marigold', 'marigold_front.png', 512, 175, 185, '#ffd9a0', '#c96a4a', 'white', 228), ('Old Teodor', 'teodor_front.png', 500, 190, 200, '#b8d4dc', '#4a6f86', 'gray', 228), ('Pip', 'pip_front.png', 512, 190, 200, '#bfe8a8', '#4f9a5c', 'white', 228), ('Captain Isolde Brine', 'captain_front.png', 512, 150, 165, '#a9dcea', '#24607c', 'white', 228), ('Bosun Tamsin', 'drummer_front.png', 512, 150, 175, '#ffe0a8', '#b8763a', 'white', 228), ('Wick', 'lookout_front.png', 512, 175, 180, '#cfe6ff', '#5a82b8', 'white', 228), ('Oyo', 'accordionist_front.png', 560, 260, 290, '#ffe58a', '#d98a3a', 'white', 228), ('The Sea Elder', 'sea_elder_front.png', 512, 200, 240, '#0f4a5c', '#06222f', 'white', 228), ('The Song Spirit', 'song_spirit_front.png', 512, 175, 185, '#fff3c8', '#9ac8e8', 'white', 240), ('The Maestro', 'maestro_front.png', 512, 130, 150, '#4a2f6a', '#150f24', 'white', 238), ('The Grey Warden', 'grey_warden_front.png', 0, 0, 0, '#6a4a3a', '#231a1c', 'white', 228), ('The Moralith', 'moralith_sheet.png', 700, 140, 125, '#1d7a86', '#0a2d3c', 'white', 236), ('The Rimewing', 'rimewing_snow_leopard_griffin.png', 325, 225, 95, '#8fc0ee', '#3a5a9a', 'white', 236), ('Neve', 'neve_arctic_axolotl.jpg', 1210, 330, 260, '#24508a', '#0f2450', 'white', 236), ('Starlight Purr', 'starlight_purr_pet.png', 380, 330, 230, '#4a3f9a', '#1a1644', 'white', 236), ('Darach', 'darach_forest_clydesdale.jpg', 1210, 260, 250, '#c8e09a', '#47713a', 'white', 236)]
def main():
    KB = 'helix_unfold_keyboard_b.png'
    for n, b in (('capL', (92, 30, 285, 222)), ('capR', (1396, 26, 1596, 226))): put(n, fit(black(KB, b, .2), 27))
    for i, b in enumerate(((186, 268, 530, 530), (540, 268, 806, 530), (884, 268, 1164, 530), (1166, 268, 1490, 530))): put(f'key{i}', fit(black(KB, b, .42), 40, sat=1.25, gain=1.05, k=26))
    put('relic', fit(black('helix_relic_a.png', (270, 0, 760, 1536), .24, solid=False), 104, k=34)); put('relics', fit(black('helix_relic_a.png', (270, 0, 760, 1536), .24, solid=False), 34, k=20))
    im = cv2.imread(P+'song_keys_c.png').astype(np.float32)/255; W = im.shape[1]
    for i, (a, b) in enumerate(((300, 665), (705, 1068), (1095, 1465), (1490, 1862))): q = black('song_keys_c.png', (a, 20, b, 690), .36); H, w = q.shape[:2]; cx = int(w*.5); q[int(H*.36):int(H*.66), :int(cx-w*.17), 3] = 0; q[int(H*.36):int(H*.60), int(cx+w*.17):, 3] = 0; put(f'skey{i}', fit(q, 48, k=24))
    put('clef', fit(black('helix_unfold_keyboard_a.png', (985, 0, 1075, 172), .5, solid=False), 26, k=8)); put('gem', fit(black('helix_parts_sheet.png', tuple(int(v) for v in ((1735-912)/900*1672, (1672-1270)/600*1115, (1782-912)/900*1672, (1748-1270)/600*1115)), .35), 14, k=10) if False else cv2.imread(P+'helix_parts_sheet.png', 1) is not None and icon('spark'))
    for n, d, w in (('ring', 58, 7), ('ringm', 46, 6), ('rings', 34, 5)): put(n, ring(d, w, GOLD)); put(n+'x', ring(d, w, IRON, False))
    put('ringbig', ring(82, 9, GOLD))
    for k, pal in PALS.items(): put('bead_'+k, bead(7, pal)); put('beads_'+k, bead(5, pal)); put('beadb_'+k, bead(11, pal))
    bp = B.load('props/boat_parts.png'); I = Img(64, 11); y = I.yy; v = .95-abs(y-3.5)/8*1.1+(noise(11, 64, 10, 3)-.5)*.35; I.put((y > 0) & (y < 10), WOOD[np.clip((v*6).astype(int), 0, 5)])
    for x in (0, 60): I.put(I.rect(x, 0, 4, 11), GOLD[np.clip(((.95-abs(y-3.5)/8)*6).astype(int), 0, 5)])
    put('spar', I.outline(.2).p); put('knot', fit(bp[536:610, 188:450].copy(), 17, k=14)); put('flag', fit(bp[8:116, 762:1088].copy(), 24, k=12)); put('dragon', fit(bp[488:790, 12:156].copy(), 52, k=22)); put('coil', fit(bp[738:842, 1122:1290].copy(), 22, k=12)); put('chest', fit(bp[704:812, 826:1008].copy(), 26, k=16))
    for i, (w, h) in enumerate(((150, 25), (118, 21), (84, 19), (46, 17), (20, 15))): put(f'plank{i}', plank(w, h, i+3))
    put('cloth', cloth(160, 160)); [put('i_'+k, icon(k)) for k in ('bolt', 'spark', 'roll', 'talk', 'jump', 'pause', 'up')]; put('i_staff', staffico())
    R = Img(3, 12); pal = ramp('#6e4a24', '#9c7038', '#c89c58', '#e8c684'); [R.put((R.xx == x) & (R.yy == y), pal[(x+y) % 4]) for x in range(3) for y in range(12)]; put('rope', R.p)
    C = Img(17, 19); C.put(C.poly([(1, 1), (13, 9), (8, 10), (11, 16), (8, 17), (5, 11), (1, 15)]), hx('#8fd8ff')); C.put(C.poly([(2, 3), (9, 8), (4, 9)]), hx('#eefaff')); put('cursor', C.outline(.15).p)
    for n, src, x, y, r, a, b, bg, thr in FACES:
        if n == 'The Grey Warden': h, w = cv2.imread(SRC+'/characters/'+src).shape[:2]; x, y, r = int(w*.5), int(h*.17), int(h*.2)
        put('f_'+n, portrait(n, src, x, y, r, a, b, 44, bg, thr)); put('F_'+n, portrait(n, src, x, y, r, a, b, 64, bg, thr))
    items = sorted(ui.items(), key=lambda t: -t[1].shape[0]); W = 1024; x = y = rh = 0; js = {}
    for n, im in items:
        h, w = im.shape[:2]
        if x+w+1 > W: x = 0; y += rh+1; rh = 0
        js[n] = [x, y, w, h]; x += w+1; rh = max(rh, h)
    at = np.zeros((y+rh+1, W, 4), np.uint8)
    for n, im in items: X, Y, w, h = js[n]; at[Y:Y+h, X:X+w] = np.where(im[..., 3:] > 0, im, 0); at[Y:Y+h, X:X+w, 3] = (im[..., 3] > 0)*255
    cv2.imwrite(OUT+'/ui.png', at, [cv2.IMWRITE_PNG_COMPRESSION, 9]); json.dump(js, open(OUT+'/ui.json', 'w'), separators=(',', ':'), ensure_ascii=False); print(at.shape, len(js)); cur = ui['cursor']; cv2.imwrite(OUT+'/cursor.png', cv2.resize(cur, None, fx=2, fy=2, interpolation=0)); cv2.imwrite(OUT+'/relic.png', cv2.resize(ui['relic'], None, fx=1, fy=1, interpolation=0))
main()

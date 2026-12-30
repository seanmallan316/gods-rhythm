#!/usr/bin/env python3
"""Turns the God's Rhythm concept sheets into animated pixel-art sprites.

  python3 tools/bake_sprites.py <path to docs/concept-art> <output folder>

Each figure is cut out of its sheet, posed at 8x size as jointed parts, shrunk
to game size, reduced to a small palette and given a dark outline. Glowing
pixels (eyes, helix, crystal, cracks) are stored with alpha 180 so the game
can leave them unlit.
"""
import sys, json, math
import cv2, numpy as np
from procedural import make_all

SRC, OUT = sys.argv[1], sys.argv[2]
SS = 8
EMIT = 180
rng = np.random.default_rng(7)

# ---------------------------------------------------------------- cut-outs
def load(name, crop=None, flip=False, bg='white', thr=228, sat=16, pocket=1500, solo=False, foot=0):
    im = cv2.imread(f'{SRC}/{name}')
    if crop: x0, y0, x1, y1 = crop; im = im[y0:y1, x0:x1]
    hsv = cv2.cvtColor(im, cv2.COLOR_BGR2HSV).astype(int)
    if bg == 'white': m = (hsv[..., 2] > thr) & (hsv[..., 1] < sat)
    else: m = (hsv[..., 1] < 26) & (hsv[..., 2] > 100) & (hsv[..., 2] < 215)
    n, lab, st, _ = cv2.connectedComponentsWithStats(m.astype(np.uint8), connectivity=4)
    edge = np.unique(np.concatenate([lab[0], lab[-1], lab[:, 0], lab[:, -1]]))
    keep = np.zeros(n, bool); keep[edge] = True
    keep |= st[:, 4] > pocket; keep[0] = False
    a = np.where(keep[lab] & m, 0, 255).astype(np.uint8)
    a = cv2.morphologyEx(a, cv2.MORPH_OPEN, np.ones((3, 3), np.uint8))
    a = cv2.erode(a, np.ones((3, 3), np.uint8))
    n, lab, st, _ = cv2.connectedComponentsWithStats((a > 0).astype(np.uint8))
    small = np.where(st[:, 4] < 400)[0]; a[np.isin(lab, small)] = 0
    if foot:
        ys = np.where(a.any(1))[0]; yb = ys.max()-(ys.max()-ys.min())*foot
        sh = (hsv[..., 1] < 40) & (hsv[..., 2] > 165) & (np.arange(len(a))[:, None] > yb); a[sh] = 0
        a = cv2.morphologyEx(a, cv2.MORPH_OPEN, np.ones((5, 5), np.uint8))
    if solo:
        n, lab, st, _ = cv2.connectedComponentsWithStats((a > 0).astype(np.uint8)); a[lab != 1+st[1:, 4].argmax()] = 0
    out = np.dstack([im, a])
    return out[:, ::-1].copy() if flip else out

def part(im, poly, erase=False):
    m = np.zeros(im.shape[:2], np.uint8)
    cv2.fillPoly(m, [np.array(poly, np.int32)], 255)
    p = im.copy(); p[..., 3] = np.minimum(p[..., 3], m)
    if erase: im[..., 3] = np.where(m > 0, 0, im[..., 3])
    return p

# ---------------------------------------------------------------- posing
class Canvas:
    def __init__(s, w, h): s.w, s.h = w, h; s.b = np.zeros((h*SS, w*SS, 4), np.float32)
    def draw(s, im, piv, at, scale, f=0, sx=1, sy=1, shade=1.0):
        """f>0 swings the free end of a hanging limb toward +x (degrees)."""
        r = math.radians(f); c, n = math.cos(r), math.sin(r); k = scale*SS
        A = np.array([[c*k*sx, n*k*sy], [-n*k*sx, c*k*sy]])
        t = np.array(at)*SS - A @ np.array(piv, float)
        pm = im.astype(np.float32)/255; pm[..., :3] *= pm[..., 3:]*shade
        if k < .5:  # avoid aliasing when shrinking a lot
            g = max(1, int(.5/k)); pm = cv2.blur(pm, (g, g))
        w = cv2.warpAffine(pm, np.hstack([A, t[:, None]]), (s.w*SS, s.h*SS), flags=cv2.INTER_LINEAR)
        s.b = w + s.b*(1-w[..., 3:])
    def small(s):
        q = cv2.resize(s.b, (s.w, s.h), interpolation=cv2.INTER_AREA)
        a = q[..., 3]; rgb = q[..., :3]/np.maximum(a, 1e-4)[..., None]
        return np.dstack([rgb, (a > .46).astype(np.float32)])
    def end(s, piv, tip, at, scale, f):
        r = math.radians(f); d = (np.array(tip, float)-piv)*scale
        return (at[0]+math.cos(r)*d[0]+math.sin(r)*d[1], at[1]-math.sin(r)*d[0]+math.cos(r)*d[1])

def sharpen(q, amt=.55):
    a = q[..., 3:]; bl = cv2.GaussianBlur(q[..., :3]*a, (0, 0), 1.0)/np.maximum(cv2.GaussianBlur(a, (0, 0), 1.0)[..., None], .05)
    o = q.copy(); o[..., :3] = np.clip(q[..., :3]+(q[..., :3]-bl)*amt, 0, 1); return o

def grade(q, sat=1.25, gain=1.12, con=1.12):
    c = q[..., :3]; l = c.mean(-1, keepdims=True)
    c = l+(c-l)*sat; c = (c-.42)*con+.42*gain
    o = q.copy(); o[..., :3] = np.clip(c, 0, 1); return o

def finish(frames, k=18, glow=None, outline=True, sat=1.25, gain=1.12, con=1.12):
    """Shared palette, outline and glow flags for a set of frames."""
    fs = [grade(sharpen(f), sat, gain, con) for f in frames]
    px = np.concatenate([f[f[..., 3] > 0][:, :3] for f in fs]).astype(np.float32)
    samp = px if len(px) < 20000 else px[rng.choice(len(px), 20000, False)]
    cv2.setRNGSeed(3)
    _, _, cen = cv2.kmeans(samp, min(k, len(samp)), None, (3, 25, .002), 3, cv2.KMEANS_PP_CENTERS)
    out = []
    for f in fs:
        h, w = f.shape[:2]; d = ((f[..., None, :3]-cen)**2).sum(-1); c = cen[d.argmin(-1)]
        a = f[..., 3] > 0; r = np.zeros((h+2, w+2, 4), np.float32); A = np.zeros((h+2, w+2), bool)
        r[1:-1, 1:-1, :3] = c*a[..., None]; A[1:-1, 1:-1] = a; r[..., 3] = A*255.
        if glow is not None:
            hsv = cv2.cvtColor(r[..., :3].astype(np.float32), cv2.COLOR_BGR2HSV)
            for (h0, h1, s0, v0) in glow:
                g = A & (hsv[..., 0] >= h0) & (hsv[..., 0] <= h1) & (hsv[..., 1] > s0) & (hsv[..., 2] > v0)
                r[g, 3] = EMIT
        if outline:
            acc = np.zeros((h+2, w+2, 3), np.float32); n = np.zeros((h+2, w+2), np.float32)
            for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)):
                m = np.float32([[1, 0, dx], [0, 1, dy]])
                acc += cv2.warpAffine(r[..., :3]*A[..., None], m, (w+2, h+2), flags=0); n += cv2.warpAffine(A.astype(np.float32), m, (w+2, h+2), flags=0)
            o = (n > 0) & ~A; col = acc[o]/n[o][:, None]*.20+np.array([.05, .045, .065])
            r[o, :3] = col; r[o, 3] = 255
        r[..., :3] = np.clip(r[..., :3], 0, 1)*255
        out.append(r.astype(np.uint8))
    return out

# ---------------------------------------------------------------- atlas
sprites = {}
def add(name, frames, ox, oy, anchors=None, fps=8):
    """ox,oy: origin (feet centre) in the frame before outlining."""
    fr = []
    for i, f in enumerate(frames):
        ys, xs = np.where(f[..., 3] > 0)
        if len(xs) == 0: x0 = y0 = 0; x1 = y1 = 1
        else: x0, x1, y0, y1 = xs.min(), xs.max()+1, ys.min(), ys.max()+1
        e = dict(im=f[y0:y1, x0:x1], ox=int(round(ox))+1-int(x0), oy=int(round(oy))+1-int(y0))
        if anchors: e['a'] = [round(v, 2) for v in (anchors[i][0]-ox, anchors[i][1]-oy)]
        fr.append(e)
    sprites[name] = dict(frames=fr, fps=fps)

def pack():
    allf = [(n, i, f) for n, s in sprites.items() for i, f in enumerate(s['frames'])]
    allf.sort(key=lambda t: -t[2]['im'].shape[0])
    W = 2048; x = y = rowh = 0; pos = {}
    for n, i, f in allf:
        h, w = f['im'].shape[:2]
        if x+w+1 > W: x = 0; y += rowh+1; rowh = 0
        pos[n, i] = (x, y); x += w+1; rowh = max(rowh, h)
    H = y+rowh+1; at = np.zeros((H, W, 4), np.uint8); js = {}
    for n, s in sprites.items():
        L = []
        for i, f in enumerate(s['frames']):
            X, Y = pos[n, i]; h, w = f['im'].shape[:2]; at[Y:Y+h, X:X+w] = f['im']
            L.append([X, Y, w, h, f['ox'], f['oy']]+f.get('a', []))
        js[n] = dict(fps=s['fps'], f=L)
    cv2.imwrite(f'{OUT}/atlas.png', at, [cv2.IMWRITE_PNG_COMPRESSION, 9])
    json.dump(dict(w=W, h=H, s=js), open(f'{OUT}/atlas.json', 'w'), separators=(',', ':'))
    print('atlas', W, H, len(allf), 'frames')

CYAN = (150, 205, .42, .75)
# ================================================================ Asa
def asa():
    R = load('characters/asa_side_right.png', bg='gray'); L = load('characters/asa_side_left.png', bg='gray', flip=True)
    head = part(R, [(330, 0), (600, 0), (610, 200), (560, 245), (525, 275), (470, 262), (420, 255), (330, 200)])
    hm = np.zeros(head.shape[:2], np.uint8); cv2.ellipse(hm, (468, 150), (134, 142), 0, 0, 360, 255, -1); head[..., 3] = np.minimum(head[..., 3], hm)
    cv2.ellipse(head, (549, 128), (13, 21), 0, 0, 360, (28, 16, 14, 255), -1)      # readable eye at 10 px
    cv2.circle(head, (512, 172), 17, (238, 226, 120, 255), -1)                       # his cheek scales
    arm = part(R, [(400, 340), (470, 345), (512, 490), (492, 610), (500, 690), (515, 790), (540, 850), (530, 905), (465, 900), (440, 800), (408, 640), (368, 540), (378, 440)])
    torso = part(R, [(345, 245), (420, 240), (560, 280), (590, 380), (600, 560), (632, 640), (632, 1000), (330, 1010), (350, 830), (305, 820), (320, 670), (385, 640), (370, 500), (318, 420), (320, 300)])
    fill = np.zeros(R.shape[:2], np.uint8)
    cv2.fillPoly(fill, [np.array([(400, 380), (470, 380), (515, 490), (500, 610), (505, 690), (535, 790), (545, 905), (465, 905), (438, 800), (405, 640), (365, 540)])], 255)
    ys, xs = np.where(fill > 0); sx = np.clip(555+(xs % 30), 0, 1023); torso[ys, xs, :3] = R[ys, sx, :3]; torso[ys, xs, 3] = 255
    thigh = part(R, [(345, 940), (575, 940), (560, 1090), (515, 1185), (340, 1190), (345, 1080)])
    shin = part(R, [(338, 1160), (512, 1160), (505, 1255), (462, 1265), (462, 1360), (505, 1420), (585, 1465), (585, 1530), (345, 1530), (352, 1370), (358, 1260)])
    cape = part(L, [(434, 260), (320, 270), (320, 420), (240, 1150), (230, 1300), (410, 1300), (434, 700), (420, 560), (430, 400)])
    staffim = part(R, [(605, 230), (750, 230), (750, 400), (705, 470), (700, 515), (712, 600), (700, 1520), (630, 1520), (640, 600), (652, 470), (605, 400)])
    # hide the gripping fingers on the staff
    staffim[515:600, 640:712] = staffim[610:695, 640:712]
    s = .0238; HS = s*1.62
    W, H = 92, 80; gx, gy = 44, 70
    def cape_wave(ph, amp, lift):
        h, w = cape.shape[:2]; yy, xx = np.mgrid[0:h, 0:w].astype(np.float32); t = np.clip((yy-300)/1000, 0, 1)
        dx = amp*np.sin(ph+t*4.5)*t+lift*t*t*180
        q = cape.astype(np.float32); q[..., :3] *= q[..., 3:]/255
        q = cv2.remap(q, xx+dx, yy, cv2.INTER_LINEAR); q[..., :3] /= np.maximum(q[..., 3:]/255, .01)
        return np.clip(q, 0, 255).astype(np.uint8)
    def pose(lean=0, nt=(0, 0), ft=(0, 0), far=0, capef=-4, cph=0, camp=14, lift=0, headf=0, y=None, dy=0, rot=0, knee=None):
        c = Canvas(W, H); hip = [gx, 0]; leg = 0
        for th, kn in (nt, ft):
            k = c.end((450, 950), (430, 1170), (0, 0), s, th); f = c.end((430, 1170), (430, 1522), k, s, th+kn); toe = c.end((430, 1170), (575, 1510), k, s, th+kn)
            leg = max(leg, f[1], toe[1])
        hip[1] = (gy-leg if y is None else y)+dy
        sh = c.end((450, 950), (430, 385), hip, s, lean); nk = c.end((450, 950), (480, 268), hip, s, lean)
        c.draw(cape_wave(cph, camp, lift), (424, 300), (sh[0]-1.0, sh[1]-1.5), s*.94, capef, sx=.95, shade=1.45)
        c.draw(arm, (440, 385), (sh[0]+1.5, sh[1]+.5), s, far, shade=.62)
        for (th, kn), sd, off in ((ft, .66, 1.2), (nt, 1, 0)):
            at = (hip[0]+off, hip[1]); k = c.end((450, 950), (430, 1170), at, s, th)
            c.draw(shin, (430, 1172), k, s*1.04, th+kn, shade=sd); c.draw(thigh, (450, 950), at, s*1.04, th, shade=sd)
        c.draw(torso, (450, 950), hip, s*1.02, lean, shade=1.08)
        c.draw(head, (480, 265), (nk[0], nk[1]+1.2), HS, lean*.4+headf)
        return c.small(), sh
    def rotated(q, sh, ang, cy):
        big = cv2.resize(q, None, fx=6, fy=6, interpolation=cv2.INTER_NEAREST); p = np.dstack([big[..., :3]*big[..., 3:], big[..., 3]])
        M = cv2.getRotationMatrix2D((gx*6, cy*6), -ang, 1); p = cv2.warpAffine(p, M, (W*6, H*6)); p = cv2.resize(p, (W, H), interpolation=cv2.INTER_AREA)
        return np.dstack([p[..., :3]/np.maximum(p[..., 3:], .01), (p[..., 3] > .5).astype(np.float32)]), sh
    A = {}
    A['idle'] = [pose(nt=(3, -4), ft=(-5, -3), far=6, cph=i*1.57, camp=16, dy=[0, 0, .5, .5][i]) for i in range(4)]
    run = []
    for i in range(8):
        p = i/8*2*math.pi
        def lg(p): return (40*math.cos(p)+4, -(10+78*max(0, -math.sin(p-.25))**1.0))
        run.append(pose(lean=-13, nt=lg(p), ft=lg(p+math.pi), far=46*math.cos(p), capef=-30, cph=p*1, camp=26, lift=-.35, headf=8, dy=-1.5*abs(math.sin(p))))
    A['run'] = run
    A['jump'] = [pose(lean=-6, nt=(38, -70), ft=(-14, -24), far=60, capef=-10, camp=20, y=gy-15, headf=8)]
    A['fall'] = [pose(lean=-2, nt=(20, -40), ft=(-22, -26), far=95, capef=-42, camp=30, lift=-.5, cph=i*2, y=gy-15, headf=-5) for i in range(2)]
    A['glide'] = [pose(lean=-10, nt=(-10, -30), ft=(-26, -30), far=110, capef=-78, camp=40, lift=-.3, cph=i*2, y=gy-15, headf=4) for i in range(2)]
    A['crouch'] = [pose(lean=-24, nt=(62, -100), ft=(20, -84), far=20, capef=-12, headf=20)]
    A['hurt'] = [pose(lean=20, nt=(35, -20), ft=(-10, -30), far=80, capef=10, headf=-14)]
    A['sit'] = [pose(lean=2, nt=(80, -80), ft=(72, -78), far=30, capef=-12, y=gy-7, cph=i*1.5, camp=20) for i in range(2)]
    base = pose(lean=-62, nt=(98, -128), ft=(80, -120), far=60, capef=-40, headf=-6, y=gy-9)
    A['roll'] = [rotated(*base, i*60, gy-14) for i in range(6)]
    sw = []
    for i in range(6):
        p = i/6*2*math.pi
        q, sh = pose(lean=-4, nt=(24*math.cos(p), -18-14*math.sin(p)), ft=(-24*math.cos(p), -18+14*math.sin(p)), far=170, capef=-6, camp=30, cph=p, headf=-30, y=gy-22)
        r, _ = rotated(q, sh, 62, gy-26); a = math.radians(62); dx, dy = sh[0]-gx, sh[1]-(gy-26)
        sw.append((r, (gx+dx*math.cos(a)-dy*math.sin(a), gy-26+dx*math.sin(a)+dy*math.cos(a))))
    A['swim'] = sw
    A['climb'] = [pose(nt=((46, -80), (8, -30))[i % 2], ft=((8, -30), (46, -80))[i % 2], far=(165, 130)[i % 2], capef=-6, y=gy-16, cph=i) for i in range(2)]
    allf = [q for v in A.values() for q, _ in v]
    fin = finish(allf, k=26, glow=[(35, 58, .45, .86)], sat=1.32, gain=1.22, con=1.2); i = 0
    for n, v in A.items():
        add('asa_'+n, fin[i:i+len(v)], gx, gy, [sh for _, sh in v], fps=dict(run=14, idle=3, swim=8, roll=16).get(n, 6)); i += len(v)
    N = 48; ar, st = [], []
    for i in range(N):
        f = i*360/N; c = Canvas(40, 40); c.draw(arm, (440, 385), (20, 20), s*1.02, f); ar.append(c.small())
        c = Canvas(72, 72); c.draw(staffim, (676, 640), (36, 36), s*1.02, f); st.append(c.small())
    add('asa_arm', finish(ar, 14, sat=1.3, gain=1.22, con=1.15), 20, 20)
    add('asa_staff', finish(st, 14, glow=[CYAN], sat=1.35, gain=1.25, con=1.2), 36, 36)

# ================================================================ standing cast
def lowwarp_breath(q, split):
    out = []
    for d in (0, 0, 1, 1):
        r = q.copy()
        if d: r[1:split+1] = q[0:split]; r[0] = 0
        out.append(r)
    return out
def lowwarp_flow(q, y0, amp, n=6, pw=1.3, wl=.22, breath=0):
    h = q.shape[0]; out = []
    for i in range(n):
        ph = i/n*2*math.pi; r = np.zeros_like(q)
        for y in range(h):
            t = max(0, (y-y0)/(h-y0)); d = int(round(amp*t**pw*math.sin(ph-y*wl))); r[y] = np.roll(q[y], d, 0)
        out.append(r)
    return out
def fig(name, src, height, neck=None, hs=1.45, flip=False, kind='breath', k=20, glow=None, crop=None, bg='white', amp=2, thr=228, sat=16, y0=.45, pad=10, split=.55, gsat=1.25, gain=1.12, fps=3, hold=None, solo=False, foot=0, prep=None):
    im = load(src, crop=crop, flip=flip, bg=bg, thr=thr, sat=sat, solo=solo, foot=foot)
    if prep: prep(im)
    ys, xs = np.where(im[..., 3] > 0); y0s, y1s, x0s, x1s = ys.min(), ys.max(), xs.min(), xs.max()
    feet = xs[ys > y1s-(y1s-y0s)*.06]; fx = (feet.min()+feet.max())/2
    s = height/(y1s-y0s); W = int((x1s-x0s)*s*1.3)+2*pad+12; H = int(height*1.25)+pad+4
    ox = W/2-((x0s+x1s)/2-fx)*s; oy = H-4
    c = Canvas(W, H)
    if neck:
        nx, ny = neck; hd = im.copy(); hd[ny:, :, 3] = 0
        if hold: hx0, hx1 = hold; hd[:, :hx0, 3] = 0; hd[:, hx1:, 3] = 0; rest = im.copy(); rest[:ny, hx0:hx1, 3] = 0
        else: rest = im.copy(); rest[:ny, :, 3] = 0
        c.draw(rest, (fx, y1s), (ox, oy), s); c.draw(hd, (nx, ny), (ox+(nx-fx)*s, oy-(y1s-ny)*s+1), s*hs)
    else: c.draw(im, (fx, y1s), (ox, oy), s)
    q = c.small()
    if kind == 'breath': fr = lowwarp_breath(q, int(oy-height*(1-split)))
    elif kind == 'flow': fr = lowwarp_flow(q, oy-height*(1-y0), amp)
    else: fr = [q]
    add(name, finish(fr, k, glow, sat=gsat, gain=gain), ox, oy, fps=fps)

WARM = (15, 60, .45, .80)
def cast():
    C = 'characters/'
    fig('pip', C+'pip_side_a.png', 27, neck=(530, 350), hs=1.35)
    fig('marigold', C+'marigold_side_b.png', 37, neck=(480, 300), hs=1.4)
    fig('teodor', C+'teodor_side_a.png', 39, neck=(480, 290), hs=1.4, bg='gray', hold=(300, 640))
    fig('captain', C+'captain_side_a.png', 43, neck=(440, 260), hs=1.45)
    fig('tamsin', C+'drummer_side_a.png', 43, neck=(500, 260), hs=1.35)
    fig('wick', C+'lookout_side_a.png', 43, neck=(500, 260), hs=1.45)
    fig('oyo', C+'accordionist_side_a.png', 36)
    fig('elder', C+'sea_elder_side_b.png', 96, flip=True, k=26, glow=[(175, 215, .5, .78)], kind='flow', amp=2, y0=.5, fps=4)
    fig('spirit', C+'song_spirit_side_a.png', 58, k=22, kind='flow', amp=3, thr=240, sat=8, fps=5, gain=1.05, foot=.05)
    fig('sentry', C+'hush_sentry_side_b.png', 60, k=18, glow=[WARM, (0, 360, -.1, .93)], kind='flow', amp=4, y0=.3, fps=7)
    fig('maestro', C+'maestro_side_b.png', 78, flip=True, foot=.16, solo=True, k=22, glow=[(255, 300, .35, .8)], kind='flow', amp=3, y0=.45, fps=6, gain=.72, gsat=1.6)
    fig('neve', C+'neve_arctic_axolotl.jpg', 42, crop=(1740, 1180, 2528, 1622), k=22, glow=[(168, 190, .55, .8)], kind='none', solo=True, foot=.06)
    fig('rimewing', C+'rimewing_snow_leopard_griffin.png', 66, crop=(1105, 725, 1536, 978), k=22, kind='breath', split=.6, solo=True, foot=.03)
    fig('purr', C+'starlight_purr_pet.png', 19, crop=(560, 490, 880, 880), k=16, glow=[(30, 55, .3, .85)], kind='breath', split=.6)
    fig('moralith', C+'moralith_sheet.png', 170, crop=(1180, 15, 1354, 326), k=28, glow=[(165, 195, .6, .8)], kind='flow', amp=3, y0=0, fps=4, thr=236)
    fig('moralith_coil', C+'moralith_sheet.png', 96, crop=(0, 262, 345, 560), flip=True, k=24, kind='flow', amp=2, y0=0, fps=4, thr=236)

def husk():
    for nm, src, ht in (('husk', 'silent_husk_side_a.png', 45),):
        im = load('characters/'+src, thr=222)
        body = im.copy(); FL = [(585, 500), (690, 470), (780, 640), (700, 860), (880, 960), (870, 1005), (590, 1005), (600, 780), (660, 660), (585, 600)]
        BL = [(400, 720), (520, 700), (500, 800), (460, 860), (580, 960), (570, 995), (320, 995), (350, 880)]
        AR = [(720, 190), (840, 190), (820, 300), (740, 440), (880, 560), (960, 640), (1400, 660), (1410, 900), (760, 900), (755, 680), (800, 640), (650, 470), (690, 330)]
        ar, fl, bl = part(body, AR, True), part(body, FL, True), part(body, BL, True)
        s = ht/960; W, H = 104, 80; ox, oy = 44, 74; fr = []
        def P(a, b, arm, dy=0, lean=0):
            c = Canvas(W, H); g = lambda x, y: (ox+(x-600)*s, oy-(1000-y)*s+dy)
            c.draw(bl, (470, 710), g(470, 710), s, b, shade=.7); c.draw(body, (600, 520), g(600, 520), s, lean)
            c.draw(fl, (640, 520), g(640, 520), s, a); c.draw(ar, (775, 225), g(775, 225), s, arm); return c.small()
        for i in range(6): p = i/6*2*math.pi; fr.append(P(20*math.cos(p), -20*math.cos(p), 5*math.sin(p), dy=-abs(math.sin(p))))
        fr.append(P(14, -10, 118, lean=7)); fr.append(P(-6, 12, -8, dy=1, lean=-9)); fr.append(P(0, 0, 0))
        add(nm, finish(fr, 20, [WARM, (0, 40, .3, .9)], sat=1.15, gain=1.25), ox, oy, fps=8)

def warden():
    im = load('characters/grey_warden_side_a.png'); body = im.copy()
    AR = part(body, [(805, 440), (900, 420), (1050, 420), (1050, 860), (1140, 880), (1140, 1150), (780, 1150), (780, 880), (905, 860), (905, 600), (805, 600)], True)
    s = 92/1150; W, H = 190, 170; ox, oy = 86, 160; fr = []
    def P(arm, lean=0, dy=0, sq=1):
        c = Canvas(W, H); g = lambda x, y: (ox+(x-620)*s, oy-(1160-y)*s*sq+dy)
        c.draw(AR, (800, 510), g(790, 510), s, arm); c.draw(body, (620, 1160), g(620, 1160), s, lean, sy=sq); return c.small()
    for i in range(4): p = i/4*2*math.pi; fr.append(P(3*math.sin(p), 2*math.sin(p), 0))
    fr += [P(120, 8), P(150, 10), P(38, -12), P(0, -4, 0, .8)]
    add('warden', finish(fr, 24, [(12, 50, .6, .8)], gain=1.2), ox, oy, fps=4)

def wisp():
    im = load('characters/mute_wisp_flying_b.png', thr=236); body = im.copy()
    W1 = part(body, [(540, 0), (780, 0), (900, 190), (1020, 330), (1095, 430), (1060, 520), (940, 500), (760, 470), (640, 420), (540, 200)], True)
    W2 = part(body, [(1322, 330), (1400, 140), (1500, 140), (1500, 480), (1330, 500)], True)
    s = .036; W, H = 90, 70; ox, oy = 50, 40; fr = []
    h, w = body.shape[:2]; yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    for i in range(6):
        p = i/6*2*math.pi; t = np.clip((850-xx)/800, 0, 1); q = body.astype(np.float32); q[..., :3] *= q[..., 3:]/255
        q = cv2.remap(q, xx, yy+50*t*np.sin(p+xx*.008), 1); q[..., :3] /= np.maximum(q[..., 3:]/255, .01); q = np.clip(q, 0, 255).astype(np.uint8)
        f = math.cos(p); c = Canvas(W, H); at = lambda x, y: (ox+(x-1000)*s, oy+(y-450)*s+f*1.2)
        c.draw(W2, (1325, 420), at(1325, 420), s, 0, sy=f*.9+.15, shade=.8); c.draw(q, (1000, 450), at(1000, 450), s*1.0)
        c.draw(W1, (1030, 440), at(1030, 440), s, 0, sy=f*.95+.1); fr.append(c.small())
    add('wisp', finish(fr, 24, [WARM], gain=1.2), ox, oy, fps=11)

def darach():
    im = load('characters/darach_forest_clydesdale.jpg', crop=(1780, 1165, 2528, 1615), solo=True, foot=.07); dy = -15
    body = im.copy(); mv = lambda P: [(x, y+dy) for x, y in P]
    RN = part(body, mv([(262, 285), (345, 300), (330, 330), (285, 385), (300, 460), (205, 460), (215, 380), (262, 330)]), True)
    RF = part(body, mv([(325, 300), (400, 290), (362, 350), (420, 430), (418, 455), (318, 455), (314, 340)]), True)
    FN = part(body, mv([(540, 280), (605, 280), (600, 380), (625, 440), (622, 460), (530, 460), (535, 400), (550, 340)]), True)
    FF = part(body, mv([(604, 290), (625, 285), (612, 350), (645, 430), (642, 455), (612, 455), (600, 400)]), True)
    s = 60/420; W, H = 150, 90; ox, oy = 72, 82; fr = []
    def P(a, d, rot=0):
        c = Canvas(W, H); g = lambda x, y: (ox+(x-420)*s, oy-(453-y)*s+d)
        for p, pv, f, sh in ((RF, (375, 295), a[1], .65), (FF, (608, 295), a[3], .65), (RN, (315, 292), a[0], 1), (FN, (575, 285), a[2], 1)):
            pv = (pv[0], pv[1]+dy); c.draw(p, pv, g(*pv), s*1.03, f, shade=sh)
        c.draw(body, (420, 250), g(420, 250), s, rot); q = c.small()
        n, lab, st, _ = cv2.connectedComponentsWithStats((q[..., 3] > 0).astype(np.uint8), connectivity=8); q[lab != 1+st[1:, 4].argmax(), 3] = 0; return q
    fr.append(P((0, 0, 0, 0), 0))
    for i in range(6):
        p = i/6*2*math.pi; fr.append(P((34*math.cos(p), 34*math.cos(p-.7), 36*math.cos(p+2.4), 36*math.cos(p+1.7)), -2.5*abs(math.sin(p)), 4*math.sin(p)))
    add('darach', finish(fr, 24, [(95, 150, .6, .72)], gain=1.2), ox, oy, fps=11)

def beams(im):
    h = im[..., :3].astype(int); m = (h.min(-1) > 205); m[150:] = False; im[m, 3] = 0

def rimefly():
    im = load('characters/rimewing_snow_leopard_griffin.png', crop=(1105, 725, 1536, 978), solo=True, foot=.03); body = im.copy()
    wing = part(im, [(55, 95), (130, 20), (170, 2), (270, 2), (300, 40), (275, 105), (190, 128), (60, 125)])
    m = np.zeros(im.shape[:2], np.uint8); cv2.fillPoly(m, [np.array([(140, 128), (200, 62), (262, 40), (300, 40), (280, 110), (190, 132)], np.int32)], 1)
    ys, xs = np.where(m > 0); body[ys, xs, :3] = im[np.minimum(ys+62, 175), np.clip(xs+18, 130, 300), :3]; body[ys, xs, 3] = 255
    out = np.zeros(im.shape[:2], np.uint8); cv2.fillPoly(out, [np.array([(0, 0), (300, 0), (262, 38), (200, 60), (138, 128), (55, 124), (55, 90)], np.int32)], 1); body[out > 0, 3] = 0
    s = 66/250; W, H = 170, 130; ox, oy = 82, 96; fr = []
    for i in range(6):
        p = i/6*2*math.pi; f = math.cos(p); c = Canvas(W, H); at = lambda x, y: (ox+(x-215)*s, oy+(y-125)*s)
        c.draw(wing, (285, 45), at(290, 52), s*1.15, 8, sy=-f*1.25-.1, shade=.62); c.draw(body, (215, 125), at(215, 125), s, -4); c.draw(wing, (285, 45), at(272, 55), s*1.35, 14*f, sy=-f*1.35-.12); fr.append(c.small())
    add('rimefly', finish(fr, 22, gain=1.12), ox, oy+18, fps=10)

def props():
    P = 'props/'
    fig('songtree', P+'song_tree.png', 150, k=34, kind='none', glow=[(35, 60, .5, .97)], gsat=1.35)
    fig('stone', P+'singing_stone.png', 74, k=24, kind='none', glow=[(0, 12, .8, .6), (100, 130, .75, .6), (205, 215, .75, .75)])
    fig('jar', P+'song_jar.png', 24, k=20, kind='none', crop=(740, 0, 1536, 500), glow=[(0, 360, .7, .7)])
    fig('boat', P+'boat_side_b.png', 128, k=28, kind='none', flip=True, crop=None)
    fig('organ', 'locations/silent_organ_front.png', 380, k=36, kind='none', glow=[(30, 60, .5, .75), (0, 15, .7, .6), (170, 215, .5, .75)], thr=244, sat=8)
    fig('fortress', 'locations/hush_fortress_views.png', 210, k=28, kind='none', crop=(0, 0, 768, 500), thr=236, prep=beams, glow=[(25, 55, .6, .85)])

def faces():
    C = 'characters/'
    for n, src, x, y, r in (('Marigold', 'marigold_front.png', 512, 175, 185), ('Old Teodor', 'teodor_front.png', 500, 190, 200), ('Pip', 'pip_front.png', 512, 190, 200),
            ('Captain Isolde Brine', 'captain_front.png', 512, 150, 165), ('Bosun Tamsin', 'drummer_front.png', 512, 150, 175), ('Wick', 'lookout_front.png', 512, 175, 180), ('Oyo', 'accordionist_front.png', 560, 260, 290),
            ('The Sea Elder', 'sea_elder_front.png', 512, 200, 240), ('The Song Spirit', 'song_spirit_front.png', 512, 175, 185), ('The Maestro', 'maestro_front.png', 512, 130, 150),
            ('The Moralith', 'moralith_sheet.png', 700, 140, 125), ('The Rimewing', 'rimewing_snow_leopard_griffin.png', 325, 205, 100), ('Neve', 'neve_arctic_axolotl.jpg', 1210, 330, 260), ('Starlight Purr', 'starlight_purr_pet.png', 380, 320, 240)):
        im = cv2.imread(f'{SRC}/{C}{src}'); h, w = im.shape[:2]; im = cv2.copyMakeBorder(im, r, r, r, r, cv2.BORDER_REPLICATE)[y:y+2*r, x:x+2*r]
        q = cv2.resize(im, (60, 60), interpolation=cv2.INTER_AREA).astype(np.float32)/255; q = np.dstack([q, np.ones((60, 60), np.float32)])
        add('face_'+n, finish([q], 32, outline=False, sat=1.2, gain=1.05), 0, 0)

def job(n):
    globals()[n](); return dict(sprites)
def procedural(): make_all(add, rng)

JOBS = ['asa', 'cast', 'husk', 'warden', 'wisp', 'darach', 'props', 'procedural', 'faces', 'rimefly']
if __name__ == '__main__':
    import os, pickle, tempfile
    from multiprocessing import Pool
    # optional third argument: only re-bake these jobs, reuse the rest
    cache = os.path.join(tempfile.gettempdir(), 'gr2d_bake.pkl')
    old = pickle.load(open(cache, 'rb')) if os.path.exists(cache) and len(sys.argv) > 3 else {}
    todo = [j for j in JOBS if j not in old or j in sys.argv[3].split(',')]
    with Pool() as p: old.update(zip(todo, p.map(job, todo, 1)))
    pickle.dump(old, open(cache, 'wb'))
    for j in JOBS: sprites.update(old[j])
    pack()

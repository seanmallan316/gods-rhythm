"""Scenery drawn from maths: coral, trees, cottages, clouds, props, sea life."""
import numpy as np, cv2, math
R = np.random.default_rng(11)
hx = lambda s: np.array([int(s[i:i+2], 16) for i in (5, 3, 1)], float)  # '#rrggbb' -> BGR
ramp = lambda *c: np.array([hx(x) for x in c])
def noise(h, w, cell, seed=0):
    r = np.random.default_rng(seed); g = r.random((h//cell+3, w//cell+3)).astype(np.float32)
    return cv2.resize(g, ((w//cell+3)*cell, (h//cell+3)*cell), interpolation=cv2.INTER_CUBIC)[:h, :w]
class Img:
    def __init__(s, w, h): s.w, s.h = w, h; s.p = np.zeros((h, w, 4), np.uint8); s.yy, s.xx = np.mgrid[0:h, 0:w]
    def put(s, m, col, a=255): s.p[m, :3] = np.clip(col[m] if getattr(col, 'ndim', 1) == 3 else col, 0, 255); s.p[m, 3] = a
    def shade(s, m, rmp, tex=.35, seed=1, li=(-.6, -.8), dep=6, cell=3, bias=0.):
        d = cv2.distanceTransform(m.astype(np.uint8), cv2.DIST_L2, 3); d = np.minimum(d, dep)/dep; d = cv2.GaussianBlur(d, (0, 0), 1.2)
        gy, gx = np.gradient(d); l = .5-(gx*-li[0]*-1+gy*-li[1]*-1)*0+(-(gx*-li[0])-(gy*-li[1]))*-0
        l = .52+(gx*-li[0]+gy*-li[1])*2.2+(noise(s.h, s.w, cell, seed)-.5)*tex*1.4+(np.random.default_rng(seed).random(m.shape)-.5)*tex*.5+bias
        i = np.clip((l*len(rmp)).astype(int), 0, len(rmp)-1); s.put(m, rmp[i])
    def disc(s, x, y, r, ry=None, jag=0, seed=0):
        ry = ry or r; a = np.arctan2(s.yy-y, s.xx-x); k = 1+jag*np.sin(a*7+seed)*.5+jag*np.sin(a*11+seed*2)*.5
        return ((s.xx-x)/r)**2+((s.yy-y)/ry)**2 < k*k
    def poly(s, pts): m = np.zeros((s.h, s.w), np.uint8); cv2.fillPoly(m, [np.round(np.array(pts)).astype(np.int32)], 1); return m > 0
    def line(s, pts, t=1): m = np.zeros((s.h, s.w), np.uint8); cv2.polylines(m, [np.round(np.array(pts)).astype(np.int32)], False, 1, t); return m > 0
    def rect(s, x, y, w, h): m = np.zeros((s.h, s.w), bool); m[int(y):int(y+h), int(x):int(x+w)] = True; return m
    def outline(s, k=.24):
        s.p = np.pad(s.p, ((1, 1), (1, 1), (0, 0))); s.w += 2; s.h += 2
        A = s.p[..., 3] > 0; o = np.zeros_like(A); acc = np.zeros((s.h, s.w, 3)); n = np.zeros((s.h, s.w))
        for dy, dx in ((0, 1), (0, -1), (1, 0), (-1, 0)):
            q = np.roll(s.p, (dy, dx), (0, 1)).astype(float); a = np.roll(A, (dy, dx), (0, 1)); acc += q[..., :3]*a[..., None]; n += a
        o = (n > 0) & ~A; s.p[o, :3] = acc[o]/n[o][:, None]*k+np.array([16, 11, 12]); s.p[o, 3] = 255; return s

WOOD = ramp('#3a2217', '#573522', '#77492c', '#95623a', '#b5824f', '#cfa368')
LEAF = ramp('#16321f', '#1f4a2a', '#2f6b30', '#4a8f35', '#76b43f', '#a9d45c')
LEAF2 = ramp('#12303a', '#174a4c', '#1f6a5a', '#358961', '#5cad74', '#97d08c')
AUT = ramp('#4a1a16', '#7a2c1c', '#ab4a22', '#d6762c', '#f0a63e', '#f9d071')
PINE = ramp('#0d2427', '#123536', '#1a4a44', '#256352', '#3b8064', '#69a681')
SNOW = ramp('#6d86ad', '#8fa8c9', '#b3c8e0', '#d2e1f0', '#ebf3fb', '#ffffff')
MAG = ramp('#5a1558', '#861f7c', '#b2329d', '#d653ba', '#ee86d2', '#fbc0e6')
ORG = ramp('#6b2a26', '#96432f', '#c0653f', '#de8a55', '#f0ae76', '#fbd6a8')
STONE = ramp('#2a2a35', '#3d3e4b', '#565865', '#737581', '#93959c', '#b9b9b8')
THATCH = ramp('#4d3418', '#725022', '#9a7130', '#be9343', '#d9b460', '#efd58c')
PLAST = ramp('#7d6a55', '#a08a6d', '#c2ab87', '#dcc7a0', '#eddcba', '#f8eed4')
RED = ramp('#4a1016', '#74181d', '#a32626', '#cc4031', '#e56a4b', '#f29b78')
BLU = ramp('#132a4a', '#1d4270', '#2b6399', '#4589c0', '#74b2df', '#b2dcf3')

def coral_fan(w, h, rmp, seed):
    r = np.random.default_rng(seed); I = Img(w, h); cx, cy = w/2, h-2; n = int(w*.55)
    for layer in range(2):
        for i in range(n):
            a = -math.pi*(.04+.92*(i+r.random()*.6)/n); L = (h-4)*(.72+.28*r.random())*(1 if layer == 0 else .72); wx = (w/2-2)/(h-4)
            p = [(cx, cy)]; b = a
            for k in range(1, 7): t = k/6; b = a+math.sin(k*1.7+i)*.07; p.append((cx+math.cos(b)*L*t*wx, cy+math.sin(b)*L*t))
            c = rmp[min(5, 1+layer+int(r.integers(0, 3)))]
            I.put(I.line(p, 1), c); x, y = p[-1]; I.put(I.disc(x, y, 1.3), rmp[min(5, 3+layer+int(r.integers(0, 2)))])
    return I.outline(.3)
def coral_lump(w, h, rmp, seed):
    r = np.random.default_rng(seed); I = Img(w, h)
    for i in range(int(w/3)):
        x = 4+r.random()*(w-8); hh = (h-6)*(.45+.55*r.random())*(1-abs(x-w/2)/w*1.1); y = h-1-hh
        m = I.rect(x-2, y, 5, hh+1) | I.disc(x, y, 3.4, 3); I.shade(m, rmp, .5, seed+i, dep=3)
    return I.outline(.28)
def kelp(ph, h, seed):
    I = Img(26, h); r = np.random.default_rng(seed)
    for s in range(3):
        H = h*(1-.22*s)-3; bx = 8+s*5; pts = [(bx+math.sin(ph+t*5+s)*3.2*t, h-1-H*t) for t in np.linspace(0, 1, 12)]
        I.put(I.line(pts, 2), LEAF[2+s % 2])
        for k, (x, y) in enumerate(pts[1:]):
            d = 1 if (k+s) % 2 else -1; I.put(I.poly([(x, y+2), (x+d*5, y-2), (x, y-1)]), LEAF[3+(k % 3)])
    return I.outline(.3)
def tree(w, h, rmp, seed, trunk=.42):
    r = np.random.default_rng(seed); I = Img(w, h); cx = w/2
    pts = [(cx-4, h-1), (cx-3+r.random()*2, h*(1-trunk)), (cx+3, h*(1-trunk)), (cx+5, h-1)]; I.shade(I.poly(pts) | I.poly([(cx-8, h-1), (cx, h-9), (cx+9, h-1)]), WOOD, .5, seed)
    for d in (-1, 1): I.put(I.line([(cx, h*.68), (cx+d*w*.24, h*.46)], 2), WOOD[2])
    cl = []
    for i in range(int(w*h/170)):
        a = r.random()*6.283; q = r.random()**.5; cl.append((cx+math.cos(a)*q*w*.36, h*.34+math.sin(a)*q*h*.24))
    cl.sort(key=lambda c: -c[1])
    for i, (x, y) in enumerate(cl):
        rr = w*.11+r.random()*w*.055; l = .5-(y-h*.34)/(h*.6)-(x-cx)/w*.35; k = noise(h, w, 2, seed+i)
        m = I.disc(x, y, rr, rr*.85, .13, i); v = l+((x-I.xx)*.5+(y-I.yy))/rr*.24+(k-.5)*.5
        I.put(m, rmp[np.clip((v*6).astype(int), 0, 5)])
    return I.outline(.26)
def pine(w, h, rmp, seed, snow=False):
    r = np.random.default_rng(seed); I = Img(w, h); cx = w/2; I.shade(I.rect(cx-2, h-16, 5, 16), WOOD, .4, seed)
    n = int(h/11)
    for i in range(n, 0, -1):
        t = i/n; y = 4+(h-18)*t; ww = w*.48*t**.85+3; top = y-(h/n)*1.5
        p = [(cx, top)]; k = 7
        for j in range(k+1): u = j/k; p.append((cx+ww-2*ww*u, y+(3 if j % 2 else -1)+abs(u-.5)*6))
        m = I.poly(p); I.shade(m, rmp, .5, seed+i, dep=7)
        if snow: m2 = m & (I.yy < top+(y-top)*(.55+.3*noise(h, w, 3, seed+i))); I.shade(m2, SNOW, .2, seed+i, dep=4, bias=.15)
    return I.outline(.26)
def palm(w, h, seed):
    r = np.random.default_rng(seed); I = Img(w, h); bx = w*.42; tx, ty = w*.56, h*.27
    P = [(bx+(tx-bx)*t**1.7, h-1-(h-1-ty)*t) for t in np.linspace(0, 1, 16)]
    for i, (x, y) in enumerate(P[:-1]):
        q = I.poly([(x-3.4+i*.09, y), (x+3.2-i*.09, y), (P[i+1][0]+2.6-i*.09, P[i+1][1]), (P[i+1][0]-2.8+i*.09, P[i+1][1])]); I.put(q, WOOD[3+i % 2]); I.put(q & (I.xx > x+1), WOOD[2]); I.put(q & (I.yy == int(y)), WOOD[1])
    for i, a in enumerate((-2.9, -2.45, -.3, -.75, -1.9, -1.2, -3.35, .25)):
        L = w*.5; pts = [(tx+math.cos(a)*L*t, ty+math.sin(a)*L*.62*t+L*.62*t*t) for t in np.linspace(0, 1, 9)]
        up = [(x, y-3.2*math.sin(math.pi*min(1, k/8+.1))) for k, (x, y) in enumerate(pts)]; dn = [(x, y+(4.5 if k % 2 else 1.5)*math.sin(math.pi*min(1, k/8+.12))) for k, (x, y) in enumerate(pts)]
        I.put(I.poly(up+dn[::-1]), LEAF[2+i % 2]); I.put(I.poly(up+pts[::-1]), LEAF[4 if i > 1 else 3]); I.put(I.line(pts, 1), LEAF[5 if i % 2 else 2])
    for dx in (-3, 2): I.shade(I.disc(tx+dx, ty+4, 3), WOOD, .2, 3, dep=3)
    return I.outline(.26)
def bush(w, h, rmp, seed, flower=None):
    r = np.random.default_rng(seed); I = Img(w, h)
    for i in range(int(w/2.2)):
        x = 6+r.random()*(w-12); y = h-3-r.random()*(h-11)*(1-abs(x-w/2)/w*1.3); rr = 4.5+r.random()*3
        v = .75-(y/h)*.6+((x-I.xx)*.5+(y-I.yy))/rr*.26+(noise(h, w, 2, seed+i)-.5)*.4; I.put(I.disc(x, y, rr, rr*.9, .15, i), rmp[np.clip((v*6).astype(int), 0, 5)])
    if flower is not None:
        for i in range(w//5): x, y = int(5+r.random()*(w-10)), int(4+r.random()*(h-9)); I.p[y:y+2, x:x+2, :3] = np.where(I.p[y:y+2, x:x+2, 3:] > 0, flower, 0)
    return I.outline(.28)
def grass(w, h, rmp, seed, ph):
    r = np.random.default_rng(seed); I = Img(w, h)
    for i in range(int(w*.9)):
        x = 3+r.random()*(w-6); L = h*(.4+.55*r.random()); b = math.sin(ph+x*.25)*2.6+(r.random()-.5)*4
        I.put(I.line([(x, h-1), (x+b*.35, h-1-L*.55), (x+b, h-1-L)], 1), rmp[int(r.integers(1, 6))])
    return I
def cottage(w, h, seed, door=.3, roof=THATCH, wall=PLAST):
    I = Img(w, h); r = np.random.default_rng(seed); wy = int(h*.56); x0, x1 = 12, w-12
    ST = noise(h, w, 4, seed); I.put(I.rect(x0, wy, x1-x0, h-wy), wall[np.clip((ST*3+2).astype(int), 0, 5)])
    I.put(I.rect(x0, h-8, x1-x0, 8), STONE[np.clip((noise(h, w, 3, seed+1)*4+1).astype(int), 0, 5)])
    I.put(I.rect(x0, wy, x1-x0, 6), wall[1])
    for x in np.linspace(x0, x1-4, 5): I.shade(I.rect(x, wy, 4, h-wy), WOOD, .5, seed+int(x), dep=2)
    I.shade(I.rect(x0, wy+16, x1-x0, 3), WOOD, .4, seed+5, dep=2)
    dx = int(x0+(x1-x0)*door); I.shade(I.rect(dx, h-30, 17, 30), WOOD, .5, seed+7, bias=-.12); I.put(I.rect(dx+2, h-28, 1, 28), WOOD[0]); I.put(I.rect(dx+8, h-28, 1, 28), WOOD[1]); I.put(I.rect(dx+13, h-15, 2, 2), hx('#e8c860'))
    wx = int(x0+(x1-x0)*(door+.38 if door < .5 else door-.38)); I.put(I.rect(wx-2, h-30, 18, 15), WOOD[1]); I.put(I.rect(wx, h-28, 14, 11), hx('#ffcf6a'), 180); I.put(I.rect(wx+6, h-28, 2, 11), WOOD[1]); I.put(I.rect(wx, h-23, 14, 1), WOOD[1])
    ry = 3; eave = wy+7
    def rx(y): t = (y-ry)/(eave-ry); return w*.5-10-(w*.5-13)*t**.9, w*.5+10+(w*.5-13)*t**.9
    m = np.zeros((h, w), bool)
    for y in range(ry, eave):
        a, b = rx(y); m[y, max(1, int(a)):min(w-1, int(b))] = True
    m |= (np.roll(m, 1, 0) & (np.random.default_rng(seed).random(m.shape) > .4))
    st = noise(h, w, 2, seed+3)*.5+np.repeat(np.random.default_rng(seed).random((1, w)), h, 0)*.5; row = ((I.yy-ry) % 11)/11
    v = .72-(I.yy-ry)/(eave-ry)*.22+(st-.5)*.8-(row > .82)*.32-(I.xx/w-.5)*.25; I.put(m, roof[np.clip((v*6).astype(int), 0, 5)])
    I.shade(I.rect(w*.5-13, ry-1, 26, 5), roof, .5, seed, dep=2, bias=-.15)
    I.shade(I.rect(w*.72, 0, 9, 22) & (I.yy < ry+22), STONE, .5, seed+4, dep=3)
    return I.outline(.25)
def tower(w, h):
    I = Img(w, h); py = 74
    for x in (8, w-14): I.shade(I.poly([(x, h-1), (x+6, h-1), (x+(8 if x < w/2 else -2), py), (x+(2 if x < w/2 else 4)-(0 if x < w/2 else 6), py)]), WOOD, .5, x, dep=3)
    for k in range(3):
        y = py+(h-py)*k/3+6; y2 = y+(h-py)/3-6; I.put(I.line([(13, y), (w-13, y2)], 3), WOOD[2]); I.put(I.line([(w-13, y), (13, y2)], 3), WOOD[3]); I.shade(I.rect(10, y2, w-20, 4), WOOD, .4, k, dep=2)
    I.shade(I.rect(1, py, w-2, 7), WOOD, .5, 4, dep=3)
    for x in range(3, w-3, 12): I.shade(I.rect(x, py-18, 3, 18), WOOD, .3, x, dep=2)
    I.shade(I.rect(2, py-19, w-4, 3), WOOD, .3, 9, dep=2)
    for x in (5, w-9): I.shade(I.rect(x, 26, 4, py-26), WOOD, .4, x, dep=2)
    m = I.poly([(w/2, 2), (w-1, 32), (0, 32)]); st = noise(h, w, 2, 5); v = .7-(I.yy)/60+(st-.5)*.7-(((I.yy) % 9) > 7)*.3; I.put(m, THATCH[np.clip((v*6).astype(int), 0, 5)])
    return I.outline(.25)
def cloud(w, h, seed, rmp):
    r = np.random.default_rng(seed); I = Img(w, h); m = np.zeros((h, w), bool); C = []
    n = int(w/9)
    for i in range(n):
        x = w*(.12+.76*r.random()); env = 1-abs(x/w-.5)*1.7; rr = h*(.13+.16*r.random())*(.7+.6*max(env, .1)); y = h*.80-rr*.4-r.random()*h*.5*max(env, 0); C.append((x, y, rr))
    C.sort(key=lambda c: c[1]); js = np.sin(I.xx*.9+seed)*.5+np.sin(I.yy*1.3+seed)*.5
    N = noise(h, w, 7, seed)*.75+noise(h, w, 3, seed+9)*.25
    val = np.zeros((h, w))
    for x, y, rr in C:
        d = np.hypot(I.xx-x, (I.yy-y)*1.12)+(N-.5)*rr*.9; k = d < rr
        l = .64+((x-I.xx)*.35+(y-I.yy)*.9)/rr*.4+(N-.5)*.55; val[k] = l[k]; m |= k
    m &= I.yy < h*.88-(N*8)
    val -= np.clip((I.yy-h*.55)/(h*.4), 0, 1)*.45
    I.put(m, rmp[np.clip((val*len(rmp)).astype(int), 0, len(rmp)-1)]); return I
def crate():
    I = Img(20, 20); I.shade(I.rect(1, 1, 18, 18), WOOD, .5, 2, dep=2)
    for m in (I.rect(1, 1, 18, 3), I.rect(1, 16, 18, 3), I.rect(1, 1, 3, 18), I.rect(16, 1, 3, 18), I.line([(3, 16), (16, 3)], 2)): I.shade(m, WOOD, .3, 5, dep=2, bias=.12)
    return I.outline()
def pot(c=ORG):
    I = Img(16, 18); I.shade(I.disc(8, 11, 6.5, 6), c, .3, 2, dep=5); I.shade(I.rect(5, 2, 7, 4), c, .2, 1, dep=2); I.put(I.rect(4, 2, 9, 1), c[5]); I.put(I.rect(3, 10, 11, 1), hx('#f4f1e4')); return I.outline()
def fish(rmp, f):
    I = Img(18, 11); I.shade(I.disc(10, 5, 5.5, 3.2), rmp, .2, 1, dep=3); t = [-2, 0, 2, 0][f]; I.put(I.poly([(5, 5), (1, 2+t*.5), (1, 8+t*.5)]), rmp[3]); I.p[4, 13] = [20, 15, 15, 255]; I.put(I.rect(8, 3, 1, 5), rmp[5]); return I.outline()
def jelly(f):
    I = Img(26, 38); s = [0, 1, 2, 1][f]; c = ramp('#4b4f78', '#6f74a6', '#969bcb', '#bfc4e8', '#e1e4fa', '#ffffff')
    for k in range(5):
        x = 6+k*3.4; I.put(I.line([(x+math.sin(f*1.57+k+t*4)*1.8*t, 14+t*20) for t in np.linspace(0, 1, 8)], 1), c[2+k % 2])
    m = I.disc(13, 12, 10-s*.7, 8+s*.6) & (I.yy < 15); I.shade(m, c, .2, 2, dep=6); I.put(I.disc(13, 9, 3, 2.4), hx('#bfa6ff'), 180); return I.outline(.35)
def gull(f):
    I = Img(22, 14); y = [-5, -1, 4, -1][f]; w = hx('#f3f5fa'); g = hx('#aab6c8'); I.put(I.disc(11, 7, 4, 1.8), w)
    for d in (-1, 1): I.put(I.line([(11, 6), (11+d*5, 6+y*.7), (11+d*9, 6+y*.5+1)], 2), g if d < 0 else w); 
    I.p[6, 15] = [40, 150, 240, 255]; return I.outline(.35)
def heart(fill):
    I = Img(13, 12); m = I.disc(4, 4, 3.1) | I.disc(8.4, 4, 3.1) | I.poly([(1, 5), (11, 5), (6, 10)]); I.put(m, hx('#3a2430'))
    if fill:
        mm = m & (I.xx < 1+fill*2.75+.01) if fill < 4 else m; I.shade(mm, RED, .1, 1, dep=4, bias=.1)
        if fill > 0: I.p[3, 3] = [255, 255, 255, 255]
    return I.outline(.2)
def note(c):
    I = Img(9, 12); I.put(I.disc(3, 9, 2.3, 1.8), c, 180); I.put(I.rect(5, 1, 1, 8), c, 180); I.put(I.line([(5, 1), (8, 4)], 1), c, 180); return I
def column(h, broken, seed):
    I = Img(26, h); t = 8 if broken else 0; m = I.rect(5, 6+t, 16, h-12-t); 
    if broken: m &= I.yy > 8+t+5*np.sin(I.xx*.8+seed)
    I.shade(m, STONE, .4, seed, dep=5); 
    for x in (9, 13, 17): I.put(m & (I.xx == x), STONE[1])
    I.shade(I.rect(2, h-7, 22, 7), STONE, .4, seed+1, dep=3)
    if not broken: I.shade(I.rect(2, 1, 22, 6), STONE, .4, seed+2, dep=3)
    a = I.p[..., 3] > 0; mo = a & (noise(h, 26, 5, seed+3) > .66); I.put(mo, LEAF2[np.clip((noise(h, 26, 2, seed)*4+1).astype(int), 0, 5)]); return I.outline(.28)
def bell():
    I = Img(34, 40); b = ramp('#2c3a2e', '#466049', '#6f8c5e', '#a89a50', '#d6bb62', '#f4e39c'); I.shade(I.poly([(12, 8), (21, 8), (24, 22), (30, 31), (3, 31), (9, 22)]), b, .4, 3, dep=8); I.shade(I.rect(3, 29, 28, 4), b, .3, 4, dep=2); I.put(I.disc(17, 35, 2.6), b[2]); I.shade(I.rect(14, 2, 6, 6), b, .2, 5, dep=2); return I.outline()
def dummy():
    I = Img(28, 42); I.shade(I.rect(12, 14, 4, 28), WOOD, .4, 1, dep=2); I.shade(I.rect(2, 17, 24, 4), WOOD, .4, 2, dep=2); I.shade(I.disc(14, 23, 7, 9), THATCH, .6, 3, dep=5); I.shade(I.disc(14, 9, 6, 6), THATCH, .5, 4, dep=5); I.put(I.rect(7, 22, 14, 2), WOOD[1]); I.put(I.rect(11, 8, 2, 2), WOOD[0]); I.put(I.rect(16, 8, 2, 2), WOOD[0]); return I.outline()
def sign():
    I = Img(28, 26); I.shade(I.rect(12, 8, 4, 18), WOOD, .4, 1, dep=2); I.shade(I.poly([(1, 3), (22, 3), (27, 8), (22, 13), (1, 13)]), WOOD, .5, 2, dep=3, bias=.12); I.put(I.rect(5, 6, 13, 1), WOOD[0]); I.put(I.rect(5, 9, 10, 1), WOOD[0]); return I.outline()
def lamp():
    I = Img(20, 52); I.shade(I.rect(4, 5, 3, 47), WOOD, .4, 1, dep=2); I.put(I.rect(4, 5, 12, 2), WOOD[3]); I.put(I.rect(11, 9, 7, 9), hx('#ffd67a'), 180); I.put(I.rect(10, 8, 9, 2), WOOD[0]); I.put(I.rect(10, 17, 9, 2), WOOD[0]); I.put(I.rect(14, 10, 1, 7), WOOD[1]); return I.outline()
def fence():
    I = Img(40, 18)
    for x in (3, 18, 33): I.shade(I.rect(x, 1, 4, 17), WOOD, .4, x, dep=2)
    for y in (5, 11): I.shade(I.rect(0, y, 40, 3), WOOD, .4, y, dep=2, bias=.06)
    return I.outline()
def cage(f):
    I = Img(46, 54); c = ramp('#3b3a52', '#5b5a78', '#807fa1', '#aaa9c6', '#cfcee3', '#f0effa')
    for k in range(7): x = 5+k*6; I.put(I.line([(23+(x-23)*.55, 5), (x, 18), (x, 52)], 2), c[1+(k+f) % 3], 180 if (k+f) % 3 == 2 else 255)
    I.shade(I.rect(2, 49, 42, 5), STONE, .4, 1, dep=2); I.shade(I.rect(10, 2, 26, 4), STONE, .4, 2, dep=2); return I.outline()
def net():
    I = Img(30, 16)
    for k in range(-2, 7): I.put(I.line([(k*5, 15), (k*5+13, 3)], 1), THATCH[4]); I.put(I.line([(k*5+12, 15), (k*5, 3)], 1), THATCH[3])
    m = I.disc(15, 14, 14, 10); I.p[~m] = 0
    for i, x in enumerate((4, 12, 20, 26)): I.put(I.disc(x, 6+abs(x-15)*.35, 2.2), [RED[3], hx('#f5efe2')][i % 2])
    return I.outline()
def chest(o):
    I = Img(26, 22); I.shade(I.rect(2, 10, 22, 11), WOOD, .4, 1, dep=3)
    g = hx('#e2b84e')
    if o: I.shade(I.rect(2, 1, 22, 5), WOOD, .4, 2, dep=2, bias=-.15); I.put(I.rect(4, 7, 18, 3), hx('#fff0a0'), 180)
    else: I.shade(I.disc(13, 10, 11, 7) & (I.yy < 10), WOOD, .4, 2, dep=4)
    for x in (4, 20): I.put(I.rect(x, 5 if not o else 10, 2, 16 if not o else 11) & (I.p[..., 3] > 0), g)
    I.put(I.rect(11, 9, 4, 4), g); return I.outline()
def banner():
    I = Img(20, 54); I.shade(I.poly([(1, 2), (18, 2), (18, 44), (10, 52), (1, 44)]), ramp('#15141f', '#1f1e2e', '#2b2a3e', '#38374f', '#474662', '#5a5978'), .3, 1, dep=5); w = hx('#cfd2de'); I.put(I.poly([(3, 20), (10, 24), (17, 17), (13, 26), (14, 32), (9, 28)]), w); return I.outline()
def ice(w, h, seed):
    r = np.random.default_rng(seed); I = Img(w, h); c = ramp('#3c78b8', '#5a9fd6', '#86c5ec', '#b0def8', '#d8f1fd', '#ffffff')
    for i in range(5): x = 4+i*(w-8)/4; hh = h*(.4+.55*r.random())*(1.1-abs(i-2)*.22); I.shade(I.poly([(x-5, h-1), (x-2+r.random()*4, h-hh), (x+6, h-1)]), c, .25, seed+i, dep=4)
    return I.outline(.35)
def pickup(kind):
    I = Img(12, 12); c = hx('#ffe28a'); 
    I.put(I.poly([(6, 0), (10, 5), (6, 11), (2, 5)]), c, 180); I.put(I.poly([(6, 0), (6, 11), (2, 5)]), hx('#fff8dc'), 180); return I
def pebble(w, h, seed): I = Img(w, h); I.shade(I.disc(w/2, h*.7, w/2-1.5, h*.62) & (I.yy < h-1), STONE, .5, seed, dep=5); return I.outline()
def driftshell(): I = Img(9, 7); I.shade(I.disc(4, 4, 3.4, 2.6), ORG, .2, 1, dep=3, bias=.2); return I.outline(.4)

def make_all(add, rng):
    S = lambda n, I, fps=5: add(n, [i.p for i in (I if isinstance(I, list) else [I])], (I[0] if isinstance(I, list) else I).w/2-1, (I[0] if isinstance(I, list) else I).h-3, fps=fps)
    for i, (w, h) in enumerate(((52, 32), (40, 26), (64, 38))): S(f'coralfan{i}', coral_fan(w, h, [MAG, ramp('#3b1f6b', '#5a329a', '#7f4fc6', '#a477e2', '#c9a6f3', '#e9d6ff'), MAG][i], i+3))
    for i, (w, h) in enumerate(((36, 20), (26, 16), (30, 24))): S(f'corallump{i}', coral_lump(w, h, [ORG, ramp('#7a5a1c', '#a8812a', '#d1aa3e', '#e9cc62', '#f6e491', '#fdf6cd'), ORG][i], i+20))
    for i, h in enumerate((44, 64, 90)): S(f'kelp{i}', [kelp(k*1.57, h, i) for k in range(4)], 3)
    for i, (w, h, r) in enumerate(((78, 92, LEAF), (64, 76, LEAF), (92, 112, LEAF2), (74, 88, AUT), (58, 70, LEAF))): S(f'tree{i}', tree(w, h, r, i+31))
    for i, (w, h) in enumerate(((46, 96), (56, 124), (38, 72))): S(f'pine{i}', pine(w, h, PINE, i+5)); S(f'snowpine{i}', pine(w, h, PINE, i+15, True))
    for i, (w, h) in enumerate(((84, 98), (72, 80))): S(f'palm{i}', palm(w, h, i))
    for i, (w, h, r, fl) in enumerate(((36, 22, LEAF, None), (30, 20, LEAF, hx('#f7d9ec')), (40, 24, LEAF2, None), (30, 18, LEAF, hx('#ffd95a')))): S(f'bush{i}', bush(w, h, r, i+60, fl))
    for i, (w, h, r) in enumerate(((22, 12, LEAF), (16, 9, LEAF), (28, 20, LEAF), (22, 14, ramp('#7a6a2c', '#9b8a3a', '#bfae52', '#d8ca72', '#ebe19c', '#f7f2c8')))): S(f'grass{i}', [grass(w, h, r, i+5, k*1.05) for k in range(6)], 5)
    S('house0', cottage(112, 84, 3, .2)); S('house1', cottage(96, 76, 8, .55)); S('house2', cottage(124, 92, 14, .3)); S('tower', tower(74, 236))
    S('snowhouse', cottage(104, 80, 21, .25, roof=SNOW, wall=WOOD))
    DAY = ramp('#8e9cc3', '#a4b1d3', '#bcc6e0', '#d6dcec', '#eaedf5', '#fbfbfe')
    for i, (w, h) in enumerate(((190, 84), (150, 62), (110, 48), (230, 100), (84, 36))): S(f'cloud{i}', cloud(w, h, i+2, DAY))
    S('crate', crate()); S('pot', pot()); S('saltpot', pot(BLU)); S('dummy', dummy()); S('sign', sign()); S('lamp', lamp()); S('fence', fence()); S('net', net()); S('banner', banner()); S('bell', bell())
    S('cage', [cage(k) for k in range(3)], 6); S('chest', [chest(0), chest(1)]); S('column0', column(70, 0, 1)); S('column1', column(46, 1, 2)); S('column2', column(110, 0, 3))
    for i, r in enumerate((ORG, BLU, ramp('#7a5a1c', '#a8812a', '#d1aa3e', '#e9cc62', '#f6e491', '#fdf6cd'))): S(f'fish{i}', [fish(r, k) for k in range(4)], 7)
    S('jelly', [jelly(k) for k in range(4)], 4); S('gull', [gull(k) for k in range(4)], 7)
    S('heart', [heart(k) for k in range(5)]); S('shard', pickup(0)); S('shell', driftshell())
    S('note', [note(hx(c)) for c in ('#fa5c54', '#fccc40', '#4d9efa', '#5cdb73')])
    for i, (w, h) in enumerate(((30, 30), (22, 20), (42, 44))): S(f'ice{i}', ice(w, h, i))
    for i, (w, h) in enumerate(((22, 14), (14, 9), (36, 22))): S(f'rock{i}', pebble(w, h, i))

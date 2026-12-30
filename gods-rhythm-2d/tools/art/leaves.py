# One sheet of painted foliage, 4 x 4 cells of 512. Crowns (0-3) are painted in grey with cool
# shade and warm light and take their colour from the mesh, so a tree can be green, gold, rose or violet.
import sys,cv2,numpy as np
C=512; K=2; Z=C*K; rng=np.random.default_rng(7); hx=lambda s:np.array([int(s[i:i+2],16) for i in (1,3,5)],'f4')
def ramp(v,st): p=np.linspace(0,1,len(st)); S=np.array([hx(s) for s in st]); return np.array([np.interp(v,p,S[:,i]) for i in range(3)])
class Cell:
    def __init__(s): s.c=np.zeros((Z,Z,3),'f4'); s.a=np.zeros((Z,Z),'f4')
    def poly(s,P,col): cv2.fillPoly(s.c,[np.round(np.array(P)*K*16).astype(int)],[float(v) for v in col],cv2.LINE_8,4); m=np.zeros((Z,Z),'u1'); cv2.fillPoly(m,[np.round(np.array(P)*K*16).astype(int)],1,cv2.LINE_8,4); s.a=np.maximum(s.a,m)
    def leaf(s,x,y,an,ln,wd,v,st,belly=.45,bend=0,mid=1):
        # two halves: the one towards the light is a tone brighter
        t=np.linspace(0,1,9); w=wd*np.sin(np.pi*t**(np.log(.5)/np.log(belly)))**.8; q=an+bend*t; dx=np.cumsum(np.r_[0,np.cos(q[1:])])*ln/8; dy=np.cumsum(np.r_[0,np.sin(q[1:])])*ln/8; nx,ny=-np.sin(q),np.cos(q); X,Y=x+dx,y+dy; A=np.c_[X+nx*w,Y+ny*w]; B=np.c_[X-nx*w,Y-ny*w]; M=np.c_[X,Y]; up=(ny.mean()+nx.mean())<0
        d=.085*mid; s.poly(np.r_[M,A[::-1]],ramp(np.clip(v+(d if up else -d),0,1),st)); s.poly(np.r_[M,B[::-1]],ramp(np.clip(v+(-d if up else d),0,1),st))
    def done(s):
        a=s.a.copy(); c=s.c*a[...,None]; c=cv2.resize(c,(C,C),interpolation=cv2.INTER_AREA); a=cv2.resize(a,(C,C),interpolation=cv2.INTER_AREA); c=c/np.maximum(a,1e-3)[...,None]; m=(a>.5).astype('f4'); q=c*m[...,None]; w=m.copy() # spread colour under the clear parts
        for i in range(24): q2=cv2.blur(q,(5,5)); w2=cv2.blur(w,(5,5)); f=(w<=0)&(w2>0); q[f]=q2[f]/w2[f][:,None]; w[f]=1
        q[w<=0]=c[m>0].mean(0); return np.dstack([q,a*255])
GR=['#34405e','#4d5a70','#7b8583','#b0b39c','#dcd9b4','#fff6cf']
def clump(n,ln,wd,seed,jag=.0,belly=.42,R=205):
    r=np.random.default_rng(seed); s=Cell(); L=[]
    for i in range(n):
        u=(i+.5)/n; a=i*2.39996+r.normal(0,.3); d=R*np.sqrt(u)*(.82+.2*r.random()); dep=1-(d/R)**2; L.append((dep+r.normal(0,.28),a,d,dep))
    L.sort()
    for k,(z,a,d,dep) in enumerate(L):
        x=256+np.cos(a)*d*.80; y=256+np.sin(a)*d*.80; lit=(-(np.cos(a)*.45+np.sin(a)*.9)*d/R)*.36; v=.42+lit+.26*(k/len(L)-.5)+r.normal(0,.06); an=a+r.normal(0,.7); l=ln*(.75+.5*r.random()); s.leaf(x-np.cos(an)*l*.35,y-np.sin(an)*l*.35,an,l,wd*(.8+.4*r.random()),v,GR,belly,r.normal(0,.6))
    return s.done()
G=['#123a34','#1c5a3c','#2f7a3e','#57a045','#93c553','#d5ea7e']
def grass(n,seed,seeds=0,st=G,wd=9.5,hmin=.45):
    r=np.random.default_rng(seed); s=Cell(); B=[]
    for i in range(n): B.append((r.random(),r.normal(0,1)))
    for k,(z,g) in enumerate(sorted(B)):
        x=256+g*78+r.normal(0,8); x=np.clip(x,60,452); h=(hmin+(1-hmin)*z)*C*.80*np.exp(-((x-256)/210)**2); h*=.8+.25*r.random(); ln=(x-256)/256*.75+r.normal(0,.22); w=wd*(.8+.5*r.random()); N=7; base=.18+.45*(k/n)
        P=[(x+ln*h*.62*(t**1.8),C-h*t*(1-.10*abs(ln)*t)) for t in np.linspace(0,1,N)]
        for j in range(N-1):
            t0,t1=j/(N-1),(j+1)/(N-1); w0,w1=w*(1-t0**2.2)+.6,w*(1-t1**2.2)+.4; (a,b),(c,d)=P[j],P[j+1]; v=np.clip(base*.55+.62*((t0+t1)/2)**.9+.05*(r.random()-.5),0,1); s.poly([(a-w0,b),(a,b),(c,d),(c-w1,d)],ramp(min(1,v+.09),st)); s.poly([(a,b),(a+w0,b),(c+w1,d),(c,d)],ramp(v,st))
        if seeds and z>.55 and r.random()<.7:
            (a,b)=P[-1]
            for q in range(7): s.leaf(a+(q%2-.5)*7,b+q*7-14,-np.pi/2+(q%2-.5)*.9,15,4.6,.62+.05*(7-q),['#6a4a2a','#a2743a','#d6a956','#f7e2a0'],.4)
    return s
def flowers(seed):
    s=grass(26,seed,hmin=.3,wd=8); r=np.random.default_rng(seed+1); W=['#7d86b4','#b9bfe0','#e9eaf6','#ffffff']
    for i in range(13):
        x=256+r.normal(0,92); x=np.clip(x,70,442); y=C-(.38+.50*r.random())*C*np.exp(-((x-256)/260)**2); 
        for t in range(6): a,b=t/6,(t+1)/6; X=lambda q:x+(256-x)*.45*(1-q)**2; Y=lambda q:C-(C-y)*q; s.poly([(X(a)-3,Y(a)),(X(a)+3,Y(a)),(X(b)+2.6,Y(b)),(X(b)-2.6,Y(b))],ramp(.25+.4*a,G))
        R=20+9*r.random(); tl=.62+.3*r.random(); n=5+(i%2); o=r.random()*6
        for p in range(n): a=o+p/n*2*np.pi; s.leaf(x,y,a,R,R*.40,.72-.30*np.sin(a)*.9+r.normal(0,.05),W,.62) if tl else 0
        s.poly([(x+np.cos(q)*R*.24,y+np.sin(q)*R*.24*tl) for q in np.linspace(0,6.28,12)],hx('#f2b63c')); s.poly([(x-R*.05+np.cos(q)*R*.13,y-R*.07+np.sin(q)*R*.12*tl) for q in np.linspace(0,6.28,9)],hx('#ffe48a'))
    return s
PN=['#0f2f3c','#164a48','#22684f','#3b8a58','#74b368','#bfe08c']
def pine(seed):
    # a bough: thick tufts of needles hanging from a spine, tip at the top
    r=np.random.default_rng(seed); s=Cell(); s.poly([(249,508),(263,508),(258,40),(254,40)],hx('#4b3346'))
    for layer in range(3):
        for y in np.linspace(492,30,32):
            t=1-(y-20)/500; w=(.10+.90*(1-t)**.75)*212
            for sd in(-1,1):
                n=10
                for j in range(n):
                    u=(j+.4+r.random()*.5)/n; x=256+sd*w*u*(1-.10*layer); yy=y+u*w*.40+layer*-5+r.normal(0,3); an=np.pi/2-sd*(1.02-.35*u)+r.normal(0,.16); v=.30+.17*layer+.24*u+.10*t-.10+r.normal(0,.06); s.leaf(x-sd*6,yy-8,an,25+8*r.random(),3.9,v,PN,.35)
    for a in(-.5,-.2,.1,.4): s.leaf(256,64,-np.pi/2+a,50,7,.75,PN,.35)
    return s.done()
PM=['#14443c','#1f6a48','#38904c','#6fb751','#b1d862','#eaf29a']
def palm(seed):
    r=np.random.default_rng(seed); s=Cell()
    for i in range(24):
        t=i/23; y=490-t*440
        for sd in(-1,1): l=(70+150*np.sin(np.pi*(.16+.78*t))**.9)*(.93+.14*r.random()); an=-np.pi/2+sd*(1.30-.75*t)+r.normal(0,.05); s.leaf(256,y,an,l,12.5,.34+.36*t+(.14 if i%2 else -.05)+(-.06 if sd>0 else .05),PM,.38,sd*.55)
    s.poly([(250,506),(262,506),(258,40),(254,40)],hx('#cfe08a')); return s.done()
FN=['#123c38','#1b5c44','#2d7f4b','#59a552','#9acb60','#dcee95']
def fern(seed):
    r=np.random.default_rng(seed); s=Cell(); fr=[(a,l) for a,l in zip([-1.15,1.15,-.85,.85,-.55,.55,-.25,.25,0.02],[205,205,260,260,300,300,325,325,340])]
    for k,(a,l) in enumerate(fr):
        n=17; px,py=256.,506.; q=a*.55
        for i in range(n):
            t=i/n; st=l/n; q2=q+a*.75*t; px+=np.sin(q2)*st; py-=np.cos(q2)*st; w=(62*np.sin(np.pi*(.12+.84*t))+6)
            for sd in(-1,1): s.leaf(px,py,q2-np.pi/2+sd*(1.12-.35*t),w,7.6,.20+.055*k+.34*t+(-.05 if sd*a>0 else .06)+r.normal(0,.03),FN,.4,-sd*.35)
    return s.done()
def coral(cols,seed):
    r=np.random.default_rng(seed); s=Cell()
    def br(x,y,a,l,w,d):
        n=4; P=[(x,y)]
        for i in range(n): a+=r.normal(0,.10); x+=np.cos(a)*l/n; y+=np.sin(a)*l/n; P.append((x,y))
        v=.22+.15*d+r.normal(0,.03)
        for i in range(n):
            (ax,ay),(bx,by)=P[i],P[i+1]; w0,w1=w*(1-.10*i),w*(1-.10*(i+1)); nx,ny=-np.sin(a),np.cos(a); s.poly([(ax-nx*w0,ay-ny*w0),(bx-nx*w1,by-ny*w1),(bx,by),(ax,ay)],ramp(min(1,v+.14),cols)); s.poly([(ax,ay),(bx,by),(bx+nx*w1,by+ny*w1),(ax+nx*w0,ay+ny*w0)],ramp(v,cols)); s.poly([(ax+np.cos(q)*w0,ay+np.sin(q)*w0) for q in np.linspace(0,6.28,10)],ramp(v+.05,cols))
        if d<5: [br(x,y,a+o+r.normal(0,.12),l*(.76+.1*r.random()),w*.70,d+1) for o in ((-.42,.40) if d<4 else (-.5,0,.5))]
        else: s.poly([(x+np.cos(q)*w*1.7,y+np.sin(q)*w*1.7) for q in np.linspace(0,6.28,12)],ramp(.95,cols))
    for a in(-2.05,-1.72,-1.40,-1.08): br(256+(a+1.57)*46,506,a,112,17,0)
    return s.done()
KP=['#10394a','#17605a','#2a8a62','#62b566','#b4dc78']
def kelp(seed):
    r=np.random.default_rng(seed); s=Cell()
    for x0 in(150,340,210,300,255):
        h=430*(.75+.25*r.random()); 
        for i in range(15):
            t=i/15; x=x0+18*np.sin(t*7+x0); y=508-h*t; s.leaf(x,y,-np.pi/2+(.75 if i%2 else -.75),82*(1-.45*t),12.5,.25+.5*t+(.1 if i%2 else 0),KP,.4,-.5 if i%2 else .5)
    return s.done()
CELL=[clump(150,66,16,1),clump(170,58,14,2),clump(105,86,23,3,belly=.5),clump(120,62,15,4,R=190),pine(5),pine(6),palm(7),fern(8),grass(46,9).done(),grass(38,10,1).done(),grass(40,11,1,st=['#4a4a3a','#7d6a3e','#b08f4c','#d9b962','#f3dc8e','#fff3c4'],wd=8).done(),flowers(12).done(),coral(['#6a2a66','#b03f86','#ea6aa2','#ff9fbe','#ffe0e4'],13),coral(['#8a3a3c','#cf5f3c','#f59148','#ffc26a','#fff0b8'],14),kelp(15),clump(46,74,19,16,R=150)]
O=np.vstack([np.hstack(CELL[i:i+4]) for i in range(0,16,4)]).clip(0,255).astype('u1')
from PIL import Image
Image.fromarray(O,'RGBA').save(sys.argv[1]+'/leaves.webp',quality=88,exact=True,method=5)
if len(sys.argv)>2: k=O[...,3:]/255.; b=O[...,:3]*k+np.array([96,110,130])*(1-k); cv2.imwrite(sys.argv[2],cv2.resize(b.astype('u1'),(1100,1100),interpolation=3)[...,::-1])

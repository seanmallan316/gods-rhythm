# one sheet of foliage cards, 4 x 4 cells of 512 px, put together from single real leaves
import cv2,numpy as np
rng=np.random.default_rng(4); C=512
def rd(p): a=cv2.imread('/tmp/phx/lf/'+p); return a[...,::-1].astype('f4')/255
def cut(p,thr=.05,mn=600,box=None):
    a=rd(p); a=a if box is None else a[box[1]:box[3],box[0]:box[2]]; m=(a.max(2)>thr).astype('u1'); m=cv2.morphologyEx(m,cv2.MORPH_OPEN,np.ones((3,3),'u1')); n,lb,st,_=cv2.connectedComponentsWithStats(m); o=[]
    for i in range(1,n):
        x,y,w,h,s=st[i]
        if s>mn: k=(lb[y:y+h,x:x+w]==i).astype('f4'); o.append(np.dstack([a[y:y+h,x:x+w],cv2.erode(k,np.ones((3,3)))]))
    return o
def paint(c,s,x,y,ang,sc,tint=1,flip=0,anchor=(.5,1)):
    h,w=s.shape[:2]; M=cv2.getRotationMatrix2D((w*anchor[0],h*anchor[1]),ang,sc); M[:,2]+=[x-w*anchor[0],y-h*anchor[1]]; pm=s.copy(); pm[...,:3]*=pm[...,3:]; r=cv2.warpAffine(pm,M,(C,C),flags=cv2.INTER_AREA if sc<1 else cv2.INTER_LINEAR); a=r[...,3:]; c[...,:3]=c[...,:3]*(1-a)+r[...,:3]*np.asarray(tint); c[...,3:]=c[...,3:]*(1-a)+a
def grade(s,col,k=.75): q=s.copy(); l=q[...,:3]@np.array([.3,.55,.15],'f4'); m=l[q[...,3]>.5].mean(); t=np.array(col,'f4')*(l/m)[...,None]; q[...,:3]=q[...,:3]*(1-k)+np.clip(t,0,1)*k; return q
blank=lambda:np.zeros((C,C,4),'f4')
isl=cut('island_tree_01__island_tree_01_leaves_diff_1k.jpg'); isl=[grade(s,(.38,.60,.20)) for s in isl]; sea=[grade(s,(.42,.62,.24)) for s in cut('searsia_lucida__searsia_lucida_diff_1k.jpg',box=(0,0,600,440),mn=2000)]
def cluster(L,n,R,seed,sc=(.16,.26),gap=0):
    r=np.random.default_rng(seed); c=blank(); P=[]
    for i in range(n): a=r.random()*6.28; d=R*np.sqrt(r.random()); P.append((d,a))
    P.sort(key=lambda p:-r.random()-p[0]/R*.2)
    for j,(d,a) in enumerate(P):
        x=256+np.cos(a)*d*.86; y=262+np.sin(a)*d*.76; k=j/len(P); t=.42+.75*k; up=(262-y)/R*.16; s=L[r.integers(len(L))]; v=1+r.normal(0,.10); paint(c,s,x,y,-np.degrees(a)-90+r.normal(0,60),(r.uniform(*sc))*300/s.shape[0]*1.1,(t+up)*np.array([v,1,.9+.1*r.random()]))
    return c
cells=[cluster(isl,330,215,1,(.17,.26)),cluster(isl,300,205,2,(.19,.29)),cluster(sea,330,212,3,(.16,.24)),cluster(isl,170,215,5,(.2,.3))]
# pine bough: needles drawn fresh
def bough(seed):
    r=np.random.default_rng(seed); K=2; c=np.zeros((C*K,C*K,4),'f4')
    def twig(x,y,a,L,d):
        n=int(L/3.2); 
        for i in range(n):
            t=i/n; px,py=x+np.cos(a)*L*t,y+np.sin(a)*L*t
            for s in (-1,1):
                b=a+s*r.uniform(.55,1.0); l=r.uniform(26,44)*(1-t*.45)*(1 if d else 1.1); g=r.uniform(.55,1.2)*(.75+.45*t); col=(float(.16*g+.03),float(.40*g+.04),float(.20*g+.05),1.); cv2.line(c,(int(px),int(py)),(int(px+np.cos(b)*l),int(py+np.sin(b)*l)),col,3,cv2.LINE_AA)
        cv2.line(c,(int(x),int(y)),(int(x+np.cos(a)*L),int(y+np.sin(a)*L)),(.26,.18,.12,1.),5,cv2.LINE_AA)
    base=np.array([512,1010]); 
    for i in range(9):
        t=i/9; y=1010-t*820; w=(1-t)*430+60
        for s in (-1,1): twig(512,y,-np.pi/2+s*r.uniform(.85,1.15),w,1)
    twig(512,1010,-np.pi/2,960,0); return cv2.resize(c,(C,C),interpolation=cv2.INTER_AREA)
cells+=[bough(1),bough(2)]
# palm frond lying along the cell: root at the bottom
def frond():
    K=2; c=np.zeros((C*K,C*K,4),'f4'); r=np.random.default_rng(9)
    for i in range(74):
        t=i/74; y=1015-t*960; L=430*np.sin(min(1,t*1.12+.10)*np.pi)**.7+20
        for s in (-1,1):
            a=-np.pi/2+s*(1.12-t*.75+r.normal(0,.05)); g=r.uniform(.8,1.15); n=12; P=[]
            for q in range(n+1): u=q/n; P.append((512+np.cos(a+s*u*.35)*L*u,y+np.sin(a+s*u*.35)*L*u))
            P=np.array(P); nrm=np.array([-np.sin(a),np.cos(a)]); w=(13*np.sin(np.linspace(.12,1,n+1)*np.pi)**.8)[:,None]; poly=np.vstack([P+nrm*w,(P-nrm*w)[::-1]]).astype('i4'); cv2.fillPoly(c,[poly],(float(.32*g),float(.60*g),float(.18*g),1.),cv2.LINE_AA); cv2.polylines(c,[P.astype('i4')],False,(float(.50*g),float(.76*g),float(.30*g),1.),2,cv2.LINE_AA)
    cv2.line(c,(512,1020),(512,60),(.58,.66,.30,1.),9,cv2.LINE_AA); return cv2.resize(c,(C,C),interpolation=cv2.INTER_AREA)
cells.append(frond())
fern=[s for s in cut('jacaranda_tree__jacaranda_tree_leaves_diff_1k.jpg',mn=20000)]
def ferns():
    c=blank(); r=np.random.default_rng(3); s=grade(max(fern,key=lambda q:q.shape[1]),(.28,.52,.20)); s=np.rot90(s,1) ; 
    for i,a in enumerate(np.linspace(-72,72,9)[[0,8,1,7,2,6,3,5,4]]): paint(c,s,256,505,a+r.normal(0,4),(430-abs(a)*1.1)/s.shape[0],.65+.055*i)
    return c
cells.append(ferns())
def blades(seed,n,h,cols,wd=7,lean=.5,seeds=0):
    r=np.random.default_rng(seed); K=2; c=np.zeros((C*K,C*K,4),'f4')
    for i in range(n):
        k=i/n; x=512+r.normal(0,150)*(1.1-.4*k); H=h*K*r.uniform(.55,1)*(.8+.2*(1-abs(x-512)/500)); b=(x-512)/500*lean+r.normal(0,.22); m=10; u=np.linspace(0,1,m+1); X=x+b*H*u**1.9*.75; Y=1022-H*u*(1-.10*abs(b)*u); w=wd*(1-u**1.6)+.7; g=(.45+.62*k)*r.uniform(.88,1.12); col=np.array(cols[r.integers(len(cols))])*g
        for q in range(m): sh=.55+.62*u[q]; p=np.array([[X[q]-w[q],Y[q]],[X[q]+w[q],Y[q]],[X[q+1]+w[q+1],Y[q+1]],[X[q+1]-w[q+1],Y[q+1]]]).astype('i4'); cv2.fillConvexPoly(c,p,(*[float(v) for v in np.clip(col*sh,0,1)],1.),cv2.LINE_AA)
        cv2.polylines(c,[np.stack([X,Y],1).astype('i4')],False,(*[float(v) for v in np.clip(col*1.25,0,1)],1.),1,cv2.LINE_AA)
        if seeds and k>.6 and r.random()<.35:
            for z in range(9): cv2.ellipse(c,(int(X[-1]-b*z*5),int(Y[-1]+z*9)),(5,9),float(np.degrees(b)+(z%2*50-25)),0,360,(.86,.74,.46,1.),-1,cv2.LINE_AA)
    return cv2.resize(c,(C,C),interpolation=cv2.INTER_AREA)
G=[(.36,.62,.20),(.44,.70,.22),(.30,.55,.20),(.52,.70,.26)]; D=[(.80,.70,.42),(.72,.64,.38),(.62,.62,.36)]
cells+=[blades(1,150,400,G),blades(2,95,470,G,6,.7,1),blades(3,110,430,D,5,.6,1)]
def flowers():
    c=blades(8,70,270,G,5); r=np.random.default_rng(2); K=1
    for i in range(15):
        x=256+r.normal(0,95); y=r.uniform(90,330); cv2.line(c,(int(256+(x-256)*.6),510),(int(x),int(y)),(.30,.52,.20,1.),3,cv2.LINE_AA); R=r.uniform(17,27); p=int(r.integers(6,9)); a0=r.random()*6
        for j in range(p): a=a0+j/p*6.283; v=.80+.2*np.sin(a-1); cv2.ellipse(c,(int(x+np.cos(a)*R*.62),int(y+np.sin(a)*R*.45)),(int(R*.52),int(R*.27)),float(np.degrees(np.arctan2(np.sin(a)*.72,np.cos(a)))),0,360,(v,v,v,1.),-1,cv2.LINE_AA)
        cv2.circle(c,(int(x),int(y)),int(R*.28),(.98,.74,.22,1.),-1,cv2.LINE_AA)
    return c
cells.append(flowers())
def coral(seed,col):
    r=np.random.default_rng(seed); K=2; c=np.zeros((C*K,C*K,4),'f4')
    def br(x,y,a,L,w,d):
        x2,y2=x+np.cos(a)*L,y+np.sin(a)*L; g=.55+.11*d; cv2.line(c,(int(x),int(y)),(int(x2),int(y2)),(*[float(min(1,v*g)) for v in col],1.),max(2,int(w)),cv2.LINE_AA)
        if d>=6: cv2.circle(c,(int(x2),int(y2)),int(w*.9+3),(*[float(min(1,v*1.25)) for v in col],1.),-1,cv2.LINE_AA); return
        for s in ((-1,1) if r.random()<.86 else (-1,0,1)): br(x2,y2,a+s*r.uniform(.2,.5),L*r.uniform(.72,.92),w*.74,d+1)
    for q in np.linspace(-.8,.8,5): br(512,1015,-np.pi/2+q,190,34,0)
    return cv2.resize(c,(C,C),interpolation=cv2.INTER_AREA)
cells+=[coral(3,(.98,.42,.70)),coral(5,(.98,.62,.32))]
def kelp():
    K=2; c=np.zeros((C*K,C*K,4),'f4'); r=np.random.default_rng(6)
    for i in range(9):
        x=200+i*78; ph=r.random()*6; H=r.uniform(700,1000); 
        for q in range(26):
            u=q/26; px=x+np.sin(u*7+ph)*36*u; py=1020-H*u; s=1 if q%2 else -1; g=.6+.5*u; cv2.ellipse(c,(int(px+s*30),int(py)),(38,13),float(-s*32),0,360,(.30*g,.56*g,.30*g,1.),-1,cv2.LINE_AA); cv2.circle(c,(int(px),int(py)),6,(.42*g,.52*g,.22*g,1.),-1,cv2.LINE_AA)
    return cv2.resize(c,(C,C),interpolation=cv2.INTER_AREA)
cells.append(kelp()); assert len(cells)==15,len(cells); cells.append(cluster(sea,34,150,7,(.16,.22)))
def finish(c):
    a=np.clip(c[...,3],0,1); q=c[...,:3]/np.maximum(a,.02)[...,None]; m=(a>.35).astype('u1'); _,lb=cv2.distanceTransformWithLabels(1-m,cv2.DIST_L2,5,labelType=cv2.DIST_LABEL_PIXEL); ys,xs=np.where(m); at=np.zeros((lb.max()+1,2),'i4'); at[lb[ys,xs]]=np.stack([ys,xs],1); k=at[lb]; q=np.where(m[...,None]>0,q,q[k[...,0],k[...,1]]); a[:3]=a[-1:]=0; a[:,:3]=a[:,-3:]=0; return np.dstack([np.clip(q,0,1),a])
F=[finish(c) for c in cells]; A=np.vstack([np.hstack(F[i:i+4]) for i in range(0,16,4)]); cv2.imwrite('/home/user/gods-rhythm/gods-rhythm-2d/game/assets/leaves.webp',(A[...,[2,1,0,3]]*255).astype('u1'),[cv2.IMWRITE_WEBP_QUALITY,86]); p=A[...,:3]*A[...,3:]+np.array([.45,.52,.62])*(1-A[...,3:]); cv2.imwrite('/tmp/phx/leaves.jpg',(cv2.resize(p,(1400,1400),interpolation=cv2.INTER_AREA)[...,::-1]*255).astype('u1'))

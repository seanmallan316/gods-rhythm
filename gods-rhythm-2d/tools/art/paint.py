# The painter's hand. Turns surface detail into flat gouache dabs with chosen tones: cool in the
# shade, warm in the light, every stone and board its own hue. Heights come from surf_n (blue).
# usage: paint.py <game/assets> [preview.png]   (reads the scanned originals kept in tools/art/scan)
import sys,cv2,numpy as np
rng=np.random.default_rng(11); N=512; A=sys.argv[1]+'/'; import os
SC=os.path.dirname(os.path.abspath(__file__))+'/scan/'
hx=lambda s:np.array([int(s[i:i+2],16) for i in (1,3,5)],'f4')
C=cv2.imread(SC+'surf_c.webp')[...,::-1].astype('f4'); H0=cv2.imread(SC+'surf_n.webp')[...,::-1][...,2].astype('f4')/255
cell=lambda a,i:a[(i//5)*N:(i//5+1)*N,(i%5)*N:(i%5+1)*N].copy()
wrap=lambda a,f,p=32:f(np.pad(a,((p,p),(p,p))+((0,0),)*(a.ndim-2),mode='wrap'))[p:-p,p:-p]
gb=lambda a,s:wrap(a.astype('f4'),lambda q:cv2.GaussianBlur(q,(0,0),s),min(200,int(s*3)+4))
med=lambda a,k:wrap(np.clip(a,0,255).astype('u1'),lambda q:cv2.medianBlur(q,k),24).astype('f4')
def fbm(b,seed=None):
    r=np.random.default_rng(seed) if seed is not None else rng; f=np.fft.fftfreq(N)[:,None]; g=np.fft.fftfreq(N)[None]; k=np.hypot(f,g); k[0,0]=1; s=np.exp(2j*np.pi*r.random((N,N)))/k**b; s[0,0]=0; a=np.fft.ifft2(s).real; a=a-a.min(); return (a/a.max()).astype('f4')
def kuwahara(a,r=4):
    # flat dabs with edges: take the calmest of eight neighbouring petals
    L=a@np.array([.3,.55,.15],'f4'); out=None; best=None; y,x=np.mgrid[-r:r+1,-r:r+1]
    for i in range(8):
        an=i*np.pi/4; d=x*np.cos(an)+y*np.sin(an); e=-x*np.sin(an)+y*np.cos(an); k=((d>=-.5)&(np.abs(e)<=np.abs(d)*.7+.8)&(np.hypot(x,y)<=r+.3)).astype('f4'); k/=k.sum(); f=lambda q:wrap(q,lambda z:cv2.filter2D(z,-1,k),r+3); m=f(a); l=f(L); v=f(L*L)-l*l
        if best is None: best=v.copy(); out=m.copy()
        else: w=v<best; best[w]=v[w]; out[w]=m[w]
    return out
def ramp(v,stops):
    p=np.linspace(0,1,len(stops)); S=np.array([hx(s) for s in stops]); return np.stack([np.interp(v,p,S[:,i]) for i in range(3)],-1).astype('f4')
def norm(v,lo=2,hi=98): a,b=np.percentile(v,[lo,hi]); return np.clip((v-a)/(b-a),0,1)
def light(h,s=1.3): # painted relief, light from the upper left
    g=gb(h,s); return norm((np.roll(g,-2,0)-np.roll(g,2,0))+(np.roll(g,-2,1)-np.roll(g,2,1)),1,99)*2-1
def drift(a,k=1,seed=0):
    w=(fbm(1.9,seed)-.5)*.16*k; v=1+.24*k*(fbm(1.6,seed+50)-.5)+.12*k*(fbm(.6,seed+90)-.5); a=a*v[...,None]; a[...,0]*=1+w; a[...,2]*=1-w; return a
def scan(i,stops,lk=.30,keep=.16,det=.75,r=5,seed=0,dk=1):
    # the scan's masonry, repainted: value from its light and its height, colour from the ramp
    a=cell(C,i); h=cell(H0,i); L=a@np.array([.3,.55,.15],'f4'); lo=gb(L,46); v=norm(L-lo*.8)*det+norm(gb(h,1))*(1-det); v=v*(1-lk)+lk*(.5+.5*light(h)); v=norm(gb(v,.8),1,99); v=v*.86+.07; q=np.round(v*6)/6; v=v*.45+q*.55; p=ramp(v,stops); mc=a-L[...,None]; p=p+mc*keep*3; p=kuwahara(p,r); p=med(p,5); return drift(p,dk,i*7+seed)
def strokes(base,cols,n,ln,wd,ang,spread,seed,al=(.55,.95),curve=0,field=None):
    # brush marks laid one over the other; everything wraps round
    r=np.random.default_rng(seed); a=base.copy(); K=np.array([hx(c) for c in cols]); fl=fbm(1.7,seed+3) if field is None else field; fl=norm(fl); P=N
    for i in range(n):
        x,y=r.random(2)*N; f=fl[int(y)%N,int(x)%N]; k=np.clip(f*len(K)+r.normal(0,.75),0,len(K)-1e-3); c=K[int(k)]*(.93+.14*r.random()); t=ang+r.normal(0,spread); l=ln*(.6+.8*r.random()); w=max(1,int(round(wd*(.6+.8*r.random())))); b=(r.random()-.5)*curve
        pts=[]; px,py=x,y
        for s in range(5): pts.append((px,py)); px+=np.cos(t+b*s)*l/4; py+=np.sin(t+b*s)*l/4
        pts=np.array(pts); x0,y0=np.floor(pts.min(0)-w-2).astype(int); x1,y1=np.ceil(pts.max(0)+w+3).astype(int); m=np.zeros((y1-y0,x1-x0),'u1')
        for s in range(4): cv2.line(m,tuple(np.round((pts[s]-[x0,y0])*8).astype(int)),tuple(np.round((pts[s+1]-[x0,y0])*8).astype(int)),255,max(1,int(w*(1-.16*s))),cv2.LINE_AA,3)
        m=(m/255.*(al[0]+(al[1]-al[0])*r.random()))[...,None].astype('f4'); ix=np.arange(x0,x1)%N; iy=np.arange(y0,y1)%N; g=np.ix_(iy,ix); a[g]=a[g]*(1-m)+c*m
    return a
def stones(cols,joint,n,seed,gap=.10,moss=None,asp=1.):
    # rounded stones, each with its own hue, lit from the upper left
    r=np.random.default_rng(seed); g=N/n; J=np.array([[i,j] for j in range(n) for i in range(n)],'f4'); P=(J+.5+(r.random((n*n,2))-.5)*.62)*g; P[:,0]+=((J[:,1]%2)*.5*g); P%=N; y,x=np.mgrid[0:N,0:N].astype('f4'); wx=(fbm(1.5,seed)-.5)*g*.5; wy=(fbm(1.5,seed+1)-.5)*g*.5; d1=np.full((N,N),1e9,'f4'); d2=d1.copy(); id=np.zeros((N,N),'i4'); vx=d1*0; vy=d1*0
    for i,(a,b) in enumerate(P):
        dx=(x+wx-a+N/2)%N-N/2; dy=((y+wy-b+N/2)%N-N/2)*asp; d=np.hypot(dx,dy); w=d<d1; d2=np.where(w,d1,np.minimum(d2,d)); id[w]=i; vx[w]=dx[w]; vy[w]=dy[w]; d1=np.where(w,d,d1)
    e=(d2-d1)/g; k=np.clip((e-gap)/.10,0,1); k=k*k*(3-2*k); dome=np.clip((e-gap)/.55,0,1); K=np.array([hx(c) for c in cols]); c=K[r.integers(0,len(K),n*n)]*(.86+.26*r.random((n*n,1))); base=c[id]; lit=-(vx+vy)/(g*.7); t=np.clip(.55+.42*lit+.10*(fbm(.9,seed+4)-.5)*2,0,1); t=np.round(t*4)/4*.6+t*.4; f=.62+.62*t; edge=np.clip(1-np.abs(e-gap-.13)/.09,0,1)*(lit>.05); a=base*f[...,None]; a=a*(1-.35*edge[...,None])+np.minimum(255,base*1.45+20)*.35*edge[...,None]; a[...,2]+= (1-t)*14; J0=hx(joint)*(.8+.5*fbm(.8,seed+9))[...,None]
    if moss: ms=np.clip((fbm(1.8,seed+20)-.46)*7,0,1)[...,None]; J0=J0*(1-ms)+hx(moss)*(.75+.6*fbm(.6,seed+22))[...,None]*ms
    a=a*k[...,None]+J0*(1-k[...,None]); return med(kuwahara(a,3),3),np.clip(k*(.45+.55*np.sqrt(dome)),0,1),k
if __name__=='__main__':
    T=[None]*20; HN={}
    G=['#2f6a3c','#3f8443','#55994a','#74b04e','#97c659','#b9d768']; b=np.ones((N,N,3),'f4')*hx('#5a9a49'); b=strokes(b,G[:4],2600,34,13,-1.5,.9,1,curve=.5); b=strokes(b,G,3600,24,5,-1.55,.55,2,curve=.5); T[0]=drift(strokes(b,G[2:],900,15,2.4,-1.5,.5,3,al=(.4,.8),curve=.4),.9,1)
    S=['#c79a62','#d8b077','#e6c48b','#f2d7a4','#fae6bf']; b=np.ones((N,N,3),'f4')*hx('#e6c68e'); b=strokes(b,S,1500,52,15,.12,.25,5,curve=.3); T[1]=drift(strokes(b,S[1:],700,40,3,.1,.22,6,al=(.25,.6),curve=.3),.7,2)
    D=['#5a3b34','#74503d','#8c6446','#a67a52','#c09566','#d6b080']; b=np.ones((N,N,3),'f4')*hx('#8c6446'); b=strokes(b,D[:5],2400,30,14,.4,1.4,7,curve=.6); b=strokes(b,D,1500,13,6,.4,1.5,8,curve=.6); T[2]=drift(b,.8,3)
    T[3]=scan(3,['#3b3f63','#5b5f85','#83809a','#aea1a0','#d8c6ab','#f3e6c8'],keep=.1)
    T[4]=scan(4,['#30335a','#484c78','#646893','#8687ab','#aeaac2','#d6cfd8'],keep=.05)
    T[5]=scan(5,['#a9c3ea','#c2d6f3','#dbe8f9','#eef4fc','#fdfdfb'],lk=.45,keep=0,dk=.35)
    T[6]=scan(6,['#2f7dbd','#4f9fd6','#7cc3ea','#aee0f5','#ddf6fb'],keep=0,dk=.6)
    TH=['#8a5a35','#a87440','#c68f4c','#dcab5d','#ecc678','#f7dc9c']; b=np.ones((N,N,3),'f4')*hx('#c68f4c'); b=strokes(b,TH[:4],2600,80,7,np.pi/2,.07,9,curve=.05); b=strokes(b,TH,3000,60,3.6,np.pi/2,.10,10,curve=.06); T[7]=drift(b,.8,4)
    T[8]=scan(8,['#2b4050','#3f5d62','#5b7c70','#84a07f','#b4c396','#dfe0b4'],keep=.06)
    T[9]=scan(9,['#221f42','#342f5c','#4b4377','#675c93','#8b7fb0','#b3a6c8'],keep=.04)
    P=['#d9bfa2','#e8d0b0','#f3e0c2','#fbeed6','#fff7e6']; b=np.ones((N,N,3),'f4')*hx('#f3e0c2'); b=strokes(b,P,1300,46,20,.7,1.2,12,al=(.25,.6),curve=.5); T[10]=drift(b,.45,5)
    W=['#5a3428','#74452f','#905a38','#ad7244','#c88d58','#dfab76']; b=np.ones((N,N,3),'f4')*hx('#905a38'); b=strokes(b,W[:5],1500,130,11,0,.05,13,curve=.05); T[11]=drift(strokes(b,W,1300,95,3.2,0,.05,14,al=(.35,.8),curve=.06),.8,6)
    # planks: eight boards, each its own tone
    r=np.random.default_rng(5); b=np.zeros((N,N,3),'f4'); PL=[hx(c) for c in ['#8a5a3c','#a26c45','#b88152','#936044','#c4925f','#7e523c','#ad7a50','#9b6a4a']]
    for i in range(8): b[:,i*64:(i+1)*64]=PL[i]*(.94+.12*r.random())
    F=strokes(np.ones((N,N,3),'f4')*150,['#5e5e5e','#808080','#989898','#b0b0b0','#cccccc'],2600,120,5,np.pi/2,.035,15,curve=.04)/150; b=b*(F*.75+.25); x=np.arange(N)%64; e=np.exp(-((np.minimum(x,63-x))/2.2)**2)[None,:,None]; b=b*(1-.62*e); l=np.exp(-((x-5)/2.)**2)[None,:,None]; b=b+l*26
    for i in range(8):
        yj=int(r.random()*N); b[(np.arange(yj,yj+4))%N,i*64:(i+1)*64]*=.45
        for dy in(-9,12): cv2.circle(b,(i*64+14,(yj+dy)%N),3,(70,58,66),-1,cv2.LINE_AA); cv2.circle(b,(i*64+50,(yj+dy)%N),3,(70,58,66),-1,cv2.LINE_AA)
    T[12]=drift(b,.6,7)
    LT=['#4d5a34','#6f6c37','#94803f','#b5924a','#cf9a4c','#c9713c','#dcb868']; b=np.ones((N,N,3),'f4')*hx('#6f6c37'); b=strokes(b,LT[:4],2200,22,13,.3,2,17,curve=.8); T[13]=drift(strokes(b,LT,2300,13,7,.3,2.2,18,al=(.7,1),curve=.5),.8,8)
    T[14]=scan(14,['#33284a','#4d3a50','#6d5152','#927055','#b8946c','#dcbf93'],keep=.06,det=.7)
    c,h,k=stones(['#a79c94','#b9a995','#8f8c9e','#c7b69c','#9d8f98','#aea7ae'],'#5f5a4c',9,21,gap=.12,moss='#5d8a45'); T[15]=c; HN[15]=(h,k)
    T[16]=scan(16,['#25335f','#35497f','#4a65a0','#6785bb','#8fabd3','#c3d5e8'],keep=.05)
    T[17]=scan(17,['#40406a','#63608a','#8d839c','#b9a6a0','#dec9a9','#f7e9c8'],keep=.10)
    W2=['#8f7a63','#a68d6e','#bba17c','#cfb78e','#dfcba4']; b=np.ones((N,N,3),'f4')*hx('#bba17c'); b=strokes(b,W2,1300,60,16,.1,.2,23,curve=.25); T[18]=drift(b,.7,9)
    T[19]=scan(19,['#3d4d78','#6a6f96','#a98f9c','#d6b39a','#efd9b0','#fdf0cf'],keep=.16)
    for i,a in enumerate(T): # the big light and dark fields come from the world, not from the tile
        L=gb(a,38); T[i]=a*(1-.78*(1-L.mean((0,1))/np.maximum(L,8)))
    O=np.vstack([np.hstack(T[i:i+5]) for i in range(0,20,5)]); O=np.clip(O,0,255).astype('u1'); cv2.imwrite(A+'surf_c.webp',O[...,::-1],[cv2.IMWRITE_WEBP_QUALITY,86])
    # paint carries its own relief, so the bumps are softened; cobbles get theirs from the new stones
    Nm=cv2.imread(SC+'surf_n.webp')[...,::-1].astype('f4'); Rm=cv2.imread(SC+'surf_r.webp')[...,::-1].astype('f4')
    for i in range(20):
        g=(slice((i//5)*N,(i//5+1)*N),slice((i%5)*N,(i%5+1)*N)); q=Nm[g]
        if i in HN: h,k=HN[i]; gx=(np.roll(h,1,1)-np.roll(h,-1,1))*3.2; gy=(np.roll(h,-1,0)-np.roll(h,1,0))*3.2; q[...,0]=np.clip(.5+gb(gx,1)*.5,0,1)*255; q[...,1]=np.clip(.5+gb(gy,1)*.5,0,1)*255; q[...,2]=h*255; z=(slice((i//5)*256,(i//5+1)*256),slice((i%5)*256,(i%5+1)*256)); k2=cv2.resize(k.astype('f4'),(256,256),interpolation=3); Rm[z+(1,)]=(.45+.55*k2)*255; Rm[z+(0,)]=(.95-.2*k2)*255
        else: s=.45 if i in(0,1,2,5,7,10,13,18) else .62; q[...,:2]=127.5+(np.stack([gb(q[...,j],1.2) for j in(0,1)],-1)-127.5)*s
        Nm[g]=q
    cv2.imwrite(A+'surf_n.webp',np.clip(Nm,0,255).astype('u1')[...,::-1],[cv2.IMWRITE_WEBP_QUALITY,84]); cv2.imwrite(A+'surf_r.webp',np.clip(Rm,0,255).astype('u1')[...,::-1],[cv2.IMWRITE_WEBP_QUALITY,80])
    if len(sys.argv)>2: cv2.imwrite(sys.argv[2],cv2.resize(O,(1250,1000),interpolation=3)[...,::-1])

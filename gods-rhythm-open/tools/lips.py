#!/usr/bin/env python3
"""Gives every speaking head a real mouth. The heads were modelled as one closed skin with lips painted on. This cuts the skin exactly along the painted
line between the lips, gives both lips an inner edge, and builds what lies behind: upper and lower teeth, gums, tongue, the dark of the mouth. Mouths
painted open are closed first. Everything is written back into the same single mesh; what is not skin carries its kind in UV.x (2.5 + kind).
It also takes a sharp picture of the face from the first, large painting (face_<name>.webp), which the close-up uses instead of the small one.
How the parts move is in shaders/mouth.gdshaderinc; the marks (marks.json) were read from the paintings and checked by eye.
   lips.py <folder of first models> <folder of large paintings> <out> [names]"""
import sys,os,json,struct,io,numpy as np,cv2
from PIL import Image
from concurrent.futures import ProcessPoolExecutor
SRC,BIG,OUT=sys.argv[1:4]; HERE=os.path.dirname(os.path.abspath(__file__)); MK=json.load(open(HERE+'/marks.json'))
KIND=dict(lipu=0,lipl=1,cavu=2,cavl=3,tu=4,tl=5,tongue=6,gumu=7,guml=8)
CT={5126:'<f4',5125:'<u4',5123:'<u2',5121:'u1'}; NC=dict(SCALAR=1,VEC2=2,VEC3=3,VEC4=4,MAT4=16)
def glb(p): b=open(p,'rb').read(); k=struct.unpack('<I',b[12:16])[0]; return json.loads(b[20:20+k]),b[28+k:]
def acc(j,B,i):
    a=j['accessors'][i]; v=j['bufferViews'][a['bufferView']]; t=CT[a['componentType']]; c=NC[a['type']]; o=v.get('byteOffset',0)+a.get('byteOffset',0); st=v.get('byteStride',0); sz=np.dtype(t).itemsize*c
    if st and st!=sz: return np.stack([np.frombuffer(B,t,c,o+st*q) for q in range(a['count'])])
    return np.frombuffer(B,t,a['count']*c,o).reshape(-1,c).copy()
def picture(j,B,base):
    im=j['images'][0]
    if 'uri' in im: return np.asarray(Image.open(os.path.join(base,im['uri'])).convert('RGB'))
    v=j['bufferViews'][im['bufferView']]; return np.asarray(Image.open(io.BytesIO(B[v.get('byteOffset',0):v.get('byteOffset',0)+v['byteLength']])).convert('RGB'))
def big(n):
    for d in ('meshy/','cast2/rigs/','cast3/rigs/','cast4/rigs/'):
        for m in ((n+'2',n) if n=='asa' else (n,)):
            p=f'{BIG}/{d}{m}_rig.glb'
            if os.path.exists(p): return picture(*glb(p),'.')
class Mesh: # everything a corner of the skin knows
    def __init__(s,P,N,U,J,W,I): s.P,s.N,s.U,s.J,s.W,s.I=[np.asarray(a,'f8') for a in (P,N,U)]+[J.astype(int),W.astype('f8'),I.astype(int)]
    def add(s,P,N,U,J,W): k=len(s.P); s.P=np.vstack([s.P,P]); s.N=np.vstack([s.N,N]); s.U=np.vstack([s.U,U]); s.J=np.vstack([s.J,J]); s.W=np.vstack([s.W,W]); return np.arange(k,len(s.P))
def mixw(J,W,a,b,t): # weights of a point between two others
    o=np.zeros((len(a),4),int); w=np.zeros((len(a),4))
    for i,(x,y,k) in enumerate(zip(a,b,t)):
        d={}
        for q,z in ((x,1-k),(y,k)):
            for jj,ww in zip(J[q],W[q]): d[jj]=d.get(jj,0)+ww*z
        for c,(jj,ww) in enumerate(sorted(d.items(),key=lambda e:-e[1])[:4]): o[i,c]=jj; w[i,c]=ww
    return o,w/np.maximum(w.sum(1,keepdims=True),1e-9)
sm=lambda a,b,x:(lambda t:t*t*(3-2*t))(np.clip((x-a)/(b-a),0,1))
def split(M,sel,want,at=None,round_=.5):
    """splits every wanted edge of the chosen triangles; want(P,a,b)->bool, at(P,a,b)->where on it. Neighbours follow, so nothing tears"""
    key=np.round(M.P*1e5).astype(np.int64); _,wid=np.unique(key,axis=0,return_inverse=True); wid=wid.ravel(); I=M.I
    E=np.concatenate([I[sel][:,[0,1]],I[sel][:,[1,2]],I[sel][:,[2,0]]]); k=want(M.P,E[:,0],E[:,1]); E=E[k]
    if not len(E): return False
    hot={tuple(sorted((wid[a],wid[b]))) for a,b in E}; new={}; pos={}; al=[]; bl=[]; tl=[]
    def mid(a,b):
        if (a,b) in new: return new[(a,b)]
        t=.5 if at is None else float(at(M.P,a,b)); new[(a,b)]=len(M.P)+len(al); new[(b,a)]=new[(a,b)]; al.append(a); bl.append(b); tl.append(t); return new[(a,b)]
    out=[]; hw={w for e in hot for w in e}; cand=np.isin(wid[I],list(hw)).sum(1)>=2; out.append(I[~cand])
    for a,b,c in I[cand]:
        h=[tuple(sorted((wid[x],wid[y]))) in hot for x,y in ((a,b),(b,c),(c,a))]; s=sum(h)
        if s==0: out.append([[a,b,c]]); continue
        while not (h[0] and (s!=2 or h[1])): a,b,c=b,c,a; h=h[1:]+h[:1]
        if s==1: m=mid(a,b); out.append([[a,m,c],[m,b,c]])
        elif s==2: m,q=mid(a,b),mid(b,c); out.append([[m,b,q]]); out.append([[a,m,q],[a,q,c]] if np.linalg.norm(M.P[a]-.5*(M.P[b]+M.P[c]))<np.linalg.norm(M.P[c]-.5*(M.P[a]+M.P[b])) else [[a,m,c],[m,q,c]])
        else: m,q,r=mid(a,b),mid(b,c),mid(c,a); out.append([[a,m,r],[m,b,q],[r,q,c],[m,q,r]])
    a,b,t=np.array(al),np.array(bl),np.array(tl)[:,None]; P=M.P[a]*(1-t)+M.P[b]*t; N=M.N[a]*(1-t)+M.N[b]*t; N/=np.maximum(np.linalg.norm(N,axis=1,keepdims=True),1e-9)
    if round_: # a soft bow instead of a flat facet
        pa=P-((P-M.P[a])*M.N[a]).sum(1,keepdims=True)*M.N[a]; pb=P-((P-M.P[b])*M.N[b]).sum(1,keepdims=True)*M.N[b]; Q=P*(1-round_)+round_*(pa*(1-t)+pb*t); d=Q-P; l=np.linalg.norm(d,axis=1,keepdims=True); P=P+d*np.minimum(1,.04/np.maximum(l,1e-9))
    for i,(x,y) in enumerate(zip(al,bl)): P[i]=pos.setdefault(tuple(sorted((wid[x],wid[y]))),P[i])
    J,W=mixw(M.J,M.W,al,bl,tl); M.add(P,N,M.U[a]*(1-t)+M.U[b]*t,J,W); M.I=np.vstack([np.asarray(o,int).reshape(-1,3) for o in out]); return True
def ray(P,I,x,y): # the foremost skin over a point of the picture plane
    a,b,c=P[I[:,0]],P[I[:,1]],P[I[:,2]]; D=(b[:,1]-c[:,1])*(a[:,0]-c[:,0])+(c[:,0]-b[:,0])*(a[:,1]-c[:,1]); D=np.where(np.abs(D)<1e-12,1e-12,D); u=((b[:,1]-c[:,1])*(x-c[:,0])+(c[:,0]-b[:,0])*(y-c[:,1]))/D; v=((c[:,1]-a[:,1])*(x-c[:,0])+(a[:,0]-c[:,0])*(y-c[:,1]))/D; w=1-u-v; k=(u>=-1e-4)&(v>=-1e-4)&(w>=-1e-4); z=u*a[:,2]+v*b[:,2]+w*c[:,2]; return z[k].max() if k.any() else None

def one(n):
    sys.argv=['x']; sys.path.insert(0,HERE); sys.path.insert(0,'/home/user/gods-rhythm/gods-rhythm-open/tools'); import faces as FA
    j,B=glb(f'{SRC}/{n}.glb'); pr=j['meshes'][0]['primitives'][0]; at=pr['attributes']; V,Nn,U,J,W,I=[acc(j,B,at[k]) for k in ('POSITION','NORMAL','TEXCOORD_0','JOINTS_0','WEIGHTS_0')]+[acc(j,B,pr['indices']).reshape(-1,3)]; V=V.astype('f8')
    sk=j['skins'][0]; names=[j['nodes'][q].get('name') for q in sk['joints']]; h=names.index('Head'); ibm=acc(j,B,sk['inverseBindMatrices']).reshape(-1,4,4).transpose(0,2,1)[h].astype('f8'); wh=(W*(J==h)).sum(1)
    hv=V[wh>.5]; lo,hi=hv.min(0),hv.max(0); c=(lo+hi)/2; hh=hi[1]-lo[1]; half=min(max(hi[0]-lo[0],hh),1.4*hh)/2*1.05; m=FA.A[n]; k=half*2/640; C=c+np.array([(m[0]-320)*k,(320-m[1])*k,0]); hf=m[2]*k*2.0
    if n=='elder': # his moustache and the top of his beard hung on the neck: they belong to the face
        g=sm(C[1]-.26,C[1]-.08,V[:,1])*sm(.34,.20,np.abs(V[:,0]-C[0]))*sm(-.05,.05,V[:,2]); W=W.astype('f8')*(1-g[:,None]); z_=W.argmin(1); q_=np.arange(len(W)); ih=np.where((J==h).any(1),(J==h).argmax(1),z_); e_=(J[q_,ih]==h); W[q_,ih]=np.where(e_,W[q_,ih]+g,np.where(g>0,g,W[q_,ih])); J[q_,ih]=np.where(g>0,h,J[q_,ih]); W/=np.maximum(W.sum(1,keepdims=True),1e-9); wh=(W*(J==h)).sum(1)
    hd=(wh[I]>.05).all(1)&(V[I][:,:,2]>c[2]-half*.6).any(1); Ih=I[hd]; px=lambda q:np.array([C[0]+(q[0]-320)/320*hf,C[1]-(q[1]-320)/320*hf])
    def on(x,y): z=ray(V,Ih,x,y); return None if z is None else np.array([x,y,z])
    eye=[on(c[0]+(m[q]-320)*k,c[1]+(320-m[q+1])*k) for q in (3,5)]; mk=MK[n]; up=np.array(mk['P'],float); lw=np.array(mk.get('L',mk['P']),float); cx=mk['c']
    fit=lambda Q:np.polyfit(Q[:,0],Q[:,1],4 if len(Q)>6 else 3); fu,fl=fit(up),fit(lw); xs=np.linspace(cx[0],cx[1],33)
    def lift(f): return np.array([q for q in (on(*px((x,np.polyval(f,x)))) for x in xs)  if q is not None])
    Eu,El=lift(fu),lift(fl); X=eye[1]-eye[0]; cl=Eu[-1]-Eu[0]; X=X/np.linalg.norm(X)*.6+cl/np.linalg.norm(cl)*.4; X[2]*=.35; X/=np.linalg.norm(X); u=.5*((Eu[-1]-Eu[0])@X); o=.5*(Eu[0]+Eu[-1]); mid=.25*(Eu[16]+El[16])*2; o=o+((mid-o)@np.array([0,1,0]))*np.array([0,1,0])+np.array([0,0,1])*(mid[2]-o[2]); Y=(eye[0]+eye[1])/2-o; Y[2]*=0 if n=='oyo' else .35; Y-=X*(Y@X); Y/=np.linalg.norm(Y); Z=np.cross(X,Y)
    F=np.eye(4); F[:3,0]=X*u; F[:3,1]=Y*u; F[:3,2]=Z*u; F[:3,3]=o; Fi=np.linalg.inv(F); R=np.stack([X,Y,Z],1); tf=lambda Q:Q@Fi[:3,:3].T+Fi[:3,3]
    P=tf(V); N=Nn@R; e=tf(np.array(eye)); gu,gl=tf(Eu),tf(El); pu,pl=np.polyfit(gu[:,0],gu[:,1],4),np.polyfit(gl[:,0],gl[:,1],4); isopen='L' in mk; x0,x1=gu[0,0],gu[-1,0]
    M=Mesh(P,N,U,J,W,I); cu=lambda x:np.polyval(pu,np.clip(x,x0,x1)); clw=lambda x:np.polyval(pl,np.clip(x,x0,x1)) if isopen else cu(x); zf=np.polyfit(gu[:,0],gu[:,2],4); zl=lambda x:np.polyval(zf,np.clip(x,-1,1))
    def region(rx=2.1,ty=1.5,by=-2.4):
        Q=M.P[M.I]; g=Q.mean(1); return (np.abs(g[:,0])<rx)&(g[:,1]<ty)&(g[:,1]>by)&(Q[:,:,2].max(1)>zl(g[:,0])-.55-.5*np.maximum(np.abs(g[:,0])-1,0))&(np.cross(Q[:,1]-Q[:,0],Q[:,2]-Q[:,0])[:,2]>-.02)
    def size(x,y): d=np.minimum(np.abs(y-cu(x)),np.abs(y-clw(x))); d=np.where((y<cu(x))&(y>clw(x)),0,d); ax=np.abs(x); return np.where((ax<1.2)&(d<.28),.085,np.where((ax<1.5)&(d<.7),.15,.30))
    for _ in range(7):
        if not split(M,np.nonzero(region())[0],lambda P,a,b:np.linalg.norm(P[a]-P[b],axis=1)>1.35*size(*(.5*(P[a]+P[b]))[:,:2].T)): break
    def slide(ids,P2): # move corners within the skin; the paint stays where it was
        T={}; 
        for t in M.I[np.isin(M.I,ids).any(1)]:
            for q in t: T.setdefault(q,[]).append(t)
        for q,p2 in zip(ids,P2):
            best=None
            for t in T.get(q,[]):
                a,b,c_=M.P[t]; A2=np.array([b[:2]-a[:2],c_[:2]-a[:2]]).T
                if abs(np.linalg.det(A2))<1e-7: continue
                s=np.linalg.solve(A2,p2-a[:2]); g=[1-s.sum(),*s]; bad=-min(g)
                if best is None or bad<best[0]: best=(bad,t,g)
            if best is None or best[0]>.6: continue
            _,t,g=best; g=np.array(g); moved.append((q,np.r_[p2,g@M.P[t][:,2]],g@M.U[t]))
    for f in ((cu,clw) if isopen else (cu,)):
        moved=[]; vr=np.unique(M.I[region(1.3,.9,-1.2)]); s=M.P[vr,1]-f(M.P[vr,0]); ax=M.P[vr,0]; near_=(np.abs(s)<.022)&(ax>x0+.01)&(ax<x1-.01); ids=vr[near_]; slide(ids,np.c_[M.P[ids,0],f(M.P[ids,0])])
        for cxx in (x0,x1): d=np.hypot(M.P[vr,0]-cxx,M.P[vr,1]-f(cxx)); q=vr[d<d.min()+1e-6]; slide(q,np.tile([cxx,f(cxx)],(len(q),1)))
        for q,p2,uv in moved: M.P[q]=p2; M.U[q]=uv
        sd=lambda P,i,f=f:np.where(np.abs(P[i,1]-f(P[i,0]))<2e-4,0,P[i,1]-f(P[i,0]))
        def where(P,a,b,f=f):
            a_,b_=(a,b); t0,t1=0.,1.; sa=P[a_,1]-f(P[a_,0])
            for _ in range(30): t=.5*(t0+t1); q=P[a_]*(1-t)+P[b_]*t; (t0,t1)=(t,t1) if (q[1]-f(q[0]))*sa>0 else (t0,t)
            return .5*(t0+t1)
        def cross(P,a,b):
            r=sd(P,a)*sd(P,b)<0; o_=r.copy()
            for i in np.nonzero(r)[0]: t=where(P,a[i],b[i]); x=P[a[i],0]*(1-t)+P[b[i],0]*t; o_[i]=x0-1e-3<x<x1+1e-3
            return o_
        split(M,np.nonzero(region(1.4,1.0,-1.4))[0],cross,where,0)
    # take the skin apart
    EPS=.012; reg=region(1.3,1.0,-1.4); G=M.P[M.I].mean(1); onc=lambda f:(np.abs(M.P[:,1]-f(M.P[:,0]))<3e-4)&(M.P[:,0]>x0-2e-3)&(M.P[:,0]<x1+2e-3); inr=np.zeros(len(M.P),bool); inr[np.unique(M.I[reg])]=True
    ou,ol=onc(cu)&inr,onc(clw)&inr; tip=np.zeros(len(M.P),bool)
    for cxx in (x0,x1): q=np.nonzero(ou)[0]; d=np.abs(M.P[q,0]-cxx); tip[q[d<d.min()+1e-5]]=True
    if isopen:
        gone=reg&(G[:,1]<cu(G[:,0]))&(G[:,1]>clw(G[:,0]))&(G[:,0]>x0)&(G[:,0]<x1); dz_=G[:,2]-zl(G[:,0])
        back=~gone&(G[:,0]>x0+.02)&(G[:,0]<x1-.02)&(G[:,1]<cu(G[:,0])+.3)&(G[:,1]>clw(G[:,0])-.45)&(dz_>-1.9)&(dz_<-.05); Q_=M.P[M.I]; nz_=np.cross(Q_[:,1]-Q_[:,0],Q_[:,2]-Q_[:,0]); nz_=nz_[:,2]/np.maximum(np.linalg.norm(nz_,axis=1),1e-12); inx=(G[:,0]>x0)&(G[:,0]<x1)&(dz_>-1.9)&(dz_<.25); gone|=inx&(G[:,1]<cu(G[:,0])-.004)&(G[:,1]>clw(G[:,0])+.004); gone|=inx&(nz_<.02)&(G[:,1]<cu(G[:,0])+.16)&(G[:,1]>clw(G[:,0])-.30); fr=M.P[M.I[~gone&(np.abs(G[:,0])<1.5)&(np.abs(G[:,1])<1.6)]]; lft=np.array([[q[:,k_].min(),q[:,k_].max()] for q in fr for k_ in (0,1)]).reshape(-1,2,2)
        for t in np.nonzero(back&~gone)[0]: # an older hollow behind the lips, hidden by them: away with it
            x,y=G[t,:2]; c_=(lft[:,0,0]<=x)&(lft[:,0,1]>=x)&(lft[:,1,0]<=y)&(lft[:,1,1]>=y); zz_=ray(fr[c_].reshape(-1,3),np.arange(3*c_.sum()).reshape(-1,3),x,y) if c_.any() else None
            if zz_ is not None and zz_>G[t,2]+.06: gone[t]=True
        M.I=M.I[~gone]; upv,lov=np.nonzero(ou)[0],np.nonzero(ol)[0]
        # shut it: the upper lip comes down a third, the jaw turns up the rest
        xx=M.P[:,0]; gap=np.maximum(cu(xx)-clw(xx),0)*sm(1.0,.97,np.abs(xx)); q=np.unique(M.I); low=np.zeros(len(M.P),bool); tc=G[~gone]; low[np.unique(M.I[reg[~gone]&(tc[:,1]<.5*(cu(tc[:,0])+clw(tc[:,0])))])]=True; low|=M.P[:,1]<clw(xx)-.4; gm=float(np.max(cu(np.linspace(x0,x1,50))-clw(np.linspace(x0,x1,50))))
        ax=np.abs(xx); yl=M.P[:,1]-clw(xx); chin=-.72*e[:,1].mean(); near_=np.exp(-np.maximum(-yl,0)*1.1); full=gm*np.exp(-np.maximum(ax-.3,0)**2*1.2)*sm(chin*2.2,chin*1.1,M.P[:,1])*sm(-2.2,-.8,M.P[:,2]); dy=np.where(low,.66*(gap*near_+full*(1-near_)),-.34*gap*np.exp(-np.maximum(M.P[:,1]-cu(xx),0)*2.2)); inr2=(ax<2.6)&(M.P[:,2]>-2.4); M.P[:,1]+=np.where(inr2,dy,0)
        pc=.66*pu+.34*pl if True else pu; cur=lambda x:np.polyval(pc,np.clip(x,x0,x1))
        for ids in (upv,lov): M.P[ids,1]=cur(M.P[ids,0])
        # where the corners were drawn open the skin now lies in folds: smooth it out
        kk=np.round(M.P*1e4).astype(np.int64); _,wi=np.unique(kk,axis=0,return_inverse=True); wi=wi.ravel(); nw_=wi.max()+1; cnt=np.bincount(wi,minlength=nw_).astype(float); pos=np.stack([np.bincount(wi,M.P[:,c_],nw_) for c_ in range(3)],1)/cnt[:,None]; ed=wi[np.concatenate([M.I[:,[0,1]],M.I[:,[1,2]],M.I[:,[2,0]]])]; ed,ec=np.unique(np.sort(ed,1),axis=0,return_counts=True); fx_=np.zeros(nw_,bool); ed1=ed[(ec!=2)&(ed[:,0]!=ed[:,1])]; fx_[ed1.ravel()]=True; ed=ed[ed[:,0]!=ed[:,1]]; ln=np.zeros(nw_,bool); ln[wi[upv]]=True; ln[wi[lov]]=True
        SR=.55 if n=='pip' else .33; k0=np.exp(-((np.minimum(np.abs(pos[:,0]-x0),np.abs(pos[:,0]-x1))/SR)**2+((pos[:,1]-cur(pos[:,0]))/SR)**2))*sm(-1.2,-.7,pos[:,2]-zl(pos[:,0])); k0=np.maximum(k0,.25*sm(1.2,.9,np.abs(pos[:,0]))*np.exp(-((pos[:,1]-cur(pos[:,0]))/.22)**2)*sm(-.8,-.4,pos[:,2]-zl(pos[:,0]))); deg=np.bincount(ed.ravel(),minlength=nw_).astype(float)
        for _ in range(60 if n=='pip' else 14):
            su=np.stack([np.bincount(ed[:,0],pos[ed[:,1],c_],nw_)+np.bincount(ed[:,1],pos[ed[:,0],c_],nw_) for c_ in range(3)],1)/np.maximum(deg,1)[:,None]; dl=(su-pos)*(k0*.6*(deg>2))[:,None]; dl[fx_&~ln]=0; dl[ln,:2]=0; pos+=dl
        mv_=(pos-np.stack([np.bincount(wi,M.P[:,c_],nw_) for c_ in range(3)],1)/cnt[:,None])[wi]; M.P+=mv_
        q=M.P[M.I]; g_=q.mean(1); nn_=np.cross(q[:,1]-q[:,0],q[:,2]-q[:,0]); ar_=np.linalg.norm(nn_,axis=1); onl=np.zeros(len(M.P),bool); onl[upv]=True; onl[lov]=True; crumb=(np.abs(g_[:,0])<1.06)&(np.abs(g_[:,1]-cur(g_[:,0]))<.10)&(g_[:,2]>zl(g_[:,0])-.9)&((nn_[:,2]<.05*np.maximum(ar_,1e-12))|onl[M.I].all(1)|(ar_<2e-6)); M.I=M.I[~crumb] # crumbs of the old mouth
        # the skin lies differently now, so it meets the light differently
        vu=np.unique(M.I); kk=np.round(M.P*400).astype(np.int64); _,wi=np.unique(kk,axis=0,return_inverse=True); wi=wi.ravel(); q=M.P[M.I]; fn=np.cross(q[:,1]-q[:,0],q[:,2]-q[:,0]); ac=np.zeros((wi.max()+1,3))
        for k_ in range(3): np.add.at(ac,wi[M.I[:,k_]],fn)
        nn_=ac[wi]; nn_/=np.maximum(np.linalg.norm(nn_,axis=1,keepdims=True),1e-9); nr=sm(1.9,1.2,np.abs(M.P[:,0]))*sm(.9,.45,np.abs(M.P[:,1]-cur(M.P[:,0])))*sm(-1.4,-.7,M.P[:,2]-zl(M.P[:,0])); ok_=(nn_*M.N).sum(1)>-.2; nr=(nr*ok_)[:,None]; M.N[:]=M.N*(1-nr)+nn_*nr; M.N/=np.maximum(np.linalg.norm(M.N,axis=1,keepdims=True),1e-9)
    else:
        cur=cu; pc=pu; lowt=reg&(G[:,1]<cu(G[:,0])); dup=np.nonzero(ou&~tip)[0]; nw=M.add(M.P[dup],M.N[dup],M.U[dup],M.J[dup],M.W[dup]); mp=np.arange(len(M.P)); mp[dup]=nw; M.I[lowt]=mp[M.I[lowt]]; upv,lov=np.r_[dup,np.nonzero(tip)[0]],np.r_[nw,np.nonzero(tip)[0]]
    tset=set(np.nonzero(tip)[0]); up_=[q for q in upv if q not in tset]; lo_=[q for q in lov if q not in tset]; M.P[up_,1]+=EPS; M.P[lo_,1]-=EPS
    def rim(ids): # one corner for every place, from left to right
        ids=np.asarray(ids); o_=ids[np.argsort(M.P[ids,0])]; keep=[o_[0]]
        for q in o_[1:]:
            if M.P[q,0]-M.P[keep[-1],0]>.004: keep.append(q)
        return np.array(keep)
    ru,rl=rim(upv),rim(lov); head=np.zeros(4,int); head[0]=h; hw=np.array([1.,0,0,0]); nskin=len(M.I)
    def put(P,N,kind,v,J=None,W=None,a=0.): P=np.asarray(P,float); N=np.asarray(N,float); N=N/np.maximum(np.linalg.norm(N,axis=1,keepdims=True),1e-9); return M.add(P,N,np.c_[np.full(len(P),2.5+KIND[kind])+.4*np.broadcast_to(np.asarray(a,float),(len(P),)),v],np.tile(head,(len(P),1)) if J is None else J,np.tile(hw,(len(P),1)) if W is None else W)
    tris=[]
    def grid(a,b,flip): # a strip between two rows of corners
        for i in range(min(len(a),len(b))-1): t=[[a[i],a[i+1],b[i]],[a[i+1],b[i+1],b[i]]]; tris.extend([q[::-1] for q in t] if flip else t)
    rows={}
    for kd,r,s in (('lipu',ru,1),('lipl',rl,-1)):
        E=M.P[r]; t=np.sqrt(np.clip(1-(E[:,0]/max(-x0,x1))**2,.0,1)); last=None; R_=[]
        for q,(dy,dz,ny,nz) in enumerate((((0,0,-.45,.9),(-.010,-.030,-.85,.5),(.002,-.080,-1.,.05),(.050,-.170,-.8,-.5),(.15,-.30,-.3,-.9)) if kd=='lipu' else ((0,0,-.45,.9),(-.020,-.026,-.85,.5),(-.020,-.080,-1.,.05),(.045,-.170,-.8,-.5),(.15,-.30,-.3,-.9)))): # a lip is round
            p=E+np.c_[0*t,s*dy*(.25+.75*t),dz*(.35+.65*t)]; row=put(p,np.c_[0*t,np.full(len(t),s*ny),np.full(len(t),nz)],kd,np.full(len(t),q/4.),M.J[r],M.W[r]); R_.append(row)
            if last is not None: grid(last,row,s>0)
            last=row
        rows[kd]=R_[-1]
    # the dark behind
    xs=np.linspace(x0,x1,15); z0=zl(xs); cy=cur(xs); tt=np.sqrt(np.clip(1-(xs/max(-x0,x1))**2,0,1)); prev=None; bag=[]
    for kd,dy,z,s,v in (('cavu',.17,-.20,.97,.0),('cavu',.40,-.70,1.0,.5),('cavu',.22,-1.5,.80,1.),('cavl',-.22,-1.5,.80,1.),('cavl',-.50,-.70,1.0,.5),('cavl',-.17,-.20,.97,.0)):
        row=put(np.c_[xs*s,cy*.6+cy.mean()*.4+dy*(.35+.65*tt),z0+(z0.mean()-z0)*.35*(z<-.5)+z*(.60+.40*tt)-.05*(z<-.5)],np.c_[-xs*.5,np.full(15,-np.sign(dy)*.6),np.full(15,.8)],kd,np.full(15,v)); bag.append(row)
        if prev is not None: grid(prev,row,True)
        prev=row
    for q in (0,14): # its cheeks
        for a in range(1,5): tris.append([bag[0][q],bag[a][q],bag[a+1][q]])
    sidec=len(tris)
    zt=float(zl(0.))-.15; c0=float(cur(0.)); rng=np.random.default_rng(sum(ord(ch)*(i_+7) for i_,ch in enumerate(n))); OLD=dict(elder=.7,teodor=1.,harl=1.,nan=.9,captain=.8,gorm=.9,tamsin=.8,wick=.6,morwenna=.5,quill=.7,keeper=.7,maestro=.5,edran=.4,darro=.5,brannoc=.3,hilde=.4,marigold=.35,edda=.5).get(n,.15)
    if m[8]>=.4 and n not in ('oyo',): # teeth: eight above, eight below, each a little shield with its own bow
        for kd,wd,top,bot,R0,zz in (('tu',(.315,.255,.255,.235),.24,-.10,.80,0.),('tl',(.205,.220,.245,.235),-.015,-.34,.72,-.075)):
            for sd in (-1,1):
                a0=0.
                for ti,wt in enumerate(wd):
                    a1=a0+wt; am=.5*(a0+a1); g=[]; h_=(top-bot)*(1-.06*(ti==1)+.03*(ti==2)+rng.normal(0,.008+.022*OLD)); tw_,tz_,tl_=rng.normal(0,.03+.10*OLD),rng.normal(0,.004+.014*OLD),rng.normal(0,.01+.03*OLD); gp_=1.02-.030*OLD*rng.random()-(.05 if n=='pip' and ti==0 and kd=='tu' else 0); uu=np.linspace(-1,1,5); vv=np.linspace(0,1,5)
                    for v in vv:
                        for w_ in uu:
                            tip_=v if kd=='tu' else 1-v; wn=1-.03*(1-tip_) -.03*max(0,tip_-.8)*5; s_=sd*(am+w_*.5*wt*gp_*wn)+tl_*(1-tip_)*.0; ph=s_/R0; bow=.022*(1-w_**4)+.020*(1-(2*v-1)**2)-.02*(w_*w_)*(tip_>.95); y=c0+(top-h_*v if kd=='tu' else bot+(top-bot)*(1-v)); y+=(.030*w_*w_ if kd=='tu' else -.018*w_*w_)*(tip_>.95); y+=.5*(float(cur(np.clip(s_,-1,1)))-c0)
                            rr=R0+bow+tz_+tw_*w_*.10; g.append([rr*np.sin(ph),y,zt+zz+rr*np.cos(ph)*.92-R0*.92,np.sin(ph)+.55*w_*sd*np.cos(ph),(.35 if kd=='tu' else -.2)*(1-2*v),np.cos(ph)-.55*w_*sd*np.sin(ph),v if kd=='tu' else 1-v])
                    g=np.array(g); g[:,2]=np.minimum(g[:,2],zl(g[:,0]*1.08)-.15+zz); ids=put(g[:,:3],g[:,3:6],kd,g[:,6],a=np.tile(uu,5)).reshape(5,5)
                    for q in range(4): grid(ids[q],ids[q+1],sd>0)
                    a0=a1
            ar=np.linspace(-1.02,1.02,13); gy=(top-.02,top+.16) if kd=='tu' else (bot+.05,bot-.14); pv=None
            for v,y in enumerate(gy):
                ph=ar/R0; gz=np.minimum(zt+zz+(R0+.012-.05*v)*np.cos(ph)*.92-R0*.92,zl((R0+.012-.05*v)*np.sin(ph)*1.08)-.14+zz-.03*v); row=put(np.c_[(R0+.012-.05*v)*np.sin(ph),np.full(13,c0+y),gz],np.c_[np.sin(ph),np.zeros(13),np.cos(ph)],'gumu' if kd=='tu' else 'guml',np.full(13,float(v)))
                if pv is not None: grid(pv,row,kd=='tu')
                pv=row
    th,ph=np.linspace(0,1,8),np.linspace(-1,1,9); g=[]
    for a in th: # the tongue: root behind, tip just behind the lower teeth, a furrow along it
        for b in ph: wd=.46*np.sqrt(max(0,1-(max(0,a-.45)/.56)**2)); g.append([b*wd*1.16,c0-.145+.115*(1-b*b)*(1-.45*a)-.030*np.exp(-b*b*26)-.07*max(0,a-.75)/.25*.6,zt-1.05+.92*a-.06*b*b,b*.7-.25*np.sign(b)*np.exp(-b*b*26)*abs(b)*4,.9,.25+.6*a**2,a])
    g=np.array(g); ids=put(g[:,:3],g[:,3:6],'tongue',g[:,6],a=np.tile(ph,8)).reshape(8,9)
    for q in range(7): grid(ids[q],ids[q+1],False)
    tris=np.array(tris); Q=M.P[tris]; nn=np.cross(Q[:,1]-Q[:,0],Q[:,2]-Q[:,0]); flip=(nn*M.N[tris].mean(1)).sum(1)<0; tris[flip]=tris[flip][:,::-1]
    # the sharp picture of the face, seen straight from the front
    T=big(n); T=picture(j,B,SRC) if T is None else T; de=e[1,0]-e[0,0]; SZ=640; sd=de*2.5; cen=np.array([.5*(e[0,0]+e[1,0])*.6,.5*(e[:,1].mean()*1.08+0)-.12*de]); Pm=M.P; Im=M.I; wt=(M.W*(M.J==h)).sum(1); use=(wt[Im]>.03).all(1)&(np.abs(Pm[Im].mean(1)[:,:2]-cen)<sd*.62).all(1); Im=Im[use]
    X_=(Pm[:,0]-cen[0])/sd*SZ+SZ/2; Y_=SZ/2-(Pm[:,1]-cen[1])/sd*SZ; zb=np.full((SZ,SZ),-1e9); mp=np.zeros((SZ,SZ,2),'f4'); fz=np.zeros((SZ,SZ),'f4')
    for t in Im:
        a,b,c_=t; D=(Y_[b]-Y_[c_])*(X_[a]-X_[c_])+(X_[c_]-X_[b])*(Y_[a]-Y_[c_])
        if D>=-1e-9: continue
        ax0,ax1=int(max(0,min(X_[a],X_[b],X_[c_])-1)),int(min(SZ-1,max(X_[a],X_[b],X_[c_])+1))+1; ay0,ay1=int(max(0,min(Y_[a],Y_[b],Y_[c_])-1)),int(min(SZ-1,max(Y_[a],Y_[b],Y_[c_])+1))+1
        if ax1<=ax0 or ay1<=ay0: continue
        yy,xx=np.mgrid[ay0:ay1,ax0:ax1]+.5; l0=((Y_[b]-Y_[c_])*(xx-X_[c_])+(X_[c_]-X_[b])*(yy-Y_[c_]))/D; l1=((Y_[c_]-Y_[a])*(xx-X_[c_])+(X_[a]-X_[c_])*(yy-Y_[c_]))/D; l2=1-l0-l1; z=l0*Pm[a,2]+l1*Pm[b,2]+l2*Pm[c_,2]; s=(slice(ay0,ay1),slice(ax0,ax1)); k_=(l0>=-.02)&(l1>=-.02)&(l2>=-.02)&(z>zb[s])
        if k_.any():
            zb[s][k_]=z[k_]; mp[s][k_]=l0[k_][:,None]*M.U[a]+l1[k_][:,None]*M.U[b]+l2[k_][:,None]*M.U[c_]; q=np.cross(Pm[b]-Pm[a],Pm[c_]-Pm[a]); nl=l0*M.N[a,2]+l1*M.N[b,2]+l2*M.N[c_,2]; fz[s][k_]=np.minimum(nl,q[2]/max(np.linalg.norm(q),1e-9)+.15)[k_]
    TH,TW=T.shape[:2]; im=cv2.remap(T,(mp[...,0]%1*TW-.5).astype('f4'),(mp[...,1]%1*TH-.5).astype('f4'),cv2.INTER_LINEAR).astype('f4'); al=sm(.30,.62,cv2.GaussianBlur(fz,(0,0),3)); gx=(np.arange(SZ)+.5)/SZ*2-1; win=sm(1.,.80,np.abs(gx)); al=al*win[:,None]*win[None]*(zb>-1e8)
    dz=np.abs(cv2.Laplacian(cv2.GaussianBlur(np.maximum(zb,-9).astype('f4'),(0,0),1.5),cv2.CV_32F)); al*=(1-sm(.05,.16,cv2.GaussianBlur(dz,(0,0),2)))
    if n=='tamsin': gy_,gx_=np.mgrid[0:SZ,0:SZ]; al*=sm(1.9,1.15,np.hypot((gx_+.5-SZ/2)/SZ*sd+cen[0],cen[1]-(gy_+.5-SZ/2)/SZ*sd)) # his head is turned far in the picture: only the mouth
    # the painted shadow between the lips goes: each lip keeps its own colour up to its edge
    fx=(np.arange(SZ)+.5-SZ/2)/SZ*sd+cen[0]; fy=cen[1]-(np.arange(SZ)+.5-SZ/2)/SZ*sd; cyx=cur(fx); tp=sm(1.03,.90,np.abs(fx)); im0=cv2.GaussianBlur(im,(0,0),1.2); ppu=SZ/sd; lipcol=[]
    for xi in range(SZ):
        if tp[xi]<=0: continue
        for s in (1,-1):
            band=(.085 if not isopen else .11)*tp[xi]+.004; yy=(fy-cyx[xi])*s; ins=(yy>=-.02)&(yy<band); ys=int(round(SZ/2-(cyx[xi]+s*band-cen[1])*ppu)); ys=min(max(ys,0),SZ-1); im[ins,xi]=im0[ys,xi]
            if abs(fx[xi])<.5: lipcol.append(im0[ys,xi])
    im=np.clip(im,0,255); lc=np.median(np.array(lipcol),0)/255.; im=np.where(al[...,None]>.003,im,cv2.GaussianBlur(im,(0,0),6)); Image.fromarray(np.dstack([im,al*255]).astype('u1'),'RGBA').save(f'{OUT}/face_{n}.webp',quality=97,method=6)
    # the face belongs to the head alone: where the first rig gave it partly to the neck it slid about
    ch_=-.72*e[:,1].mean(); ch_=abs(ch_); g=sm(2.9,1.9,np.abs(M.P[:,0]))*sm(-ch_*2.0,-ch_*1.25,M.P[:,1])*sm(-2.6,-1.5,M.P[:,2]); g[M.U[:,0]>1.5]=1
    for i in np.nonzero(g>0)[0]:
        d={}
        for q,w in zip(M.J[i],M.W[i]): d[q]=d.get(q,0)+w*(1-g[i])
        d[h]=d.get(h,0)+g[i]; it=sorted(d.items(),key=lambda x:-x[1])[:4]; t=sum(w for _,w in it); M.J[i]=0; M.W[i]=0
        for q,(a,w) in enumerate(it): M.J[i,q]=a; M.W[i,q]=w/t
    # write it back
    Pw=M.P@F[:3,:3].T+F[:3,3]; Nw=M.N@R.T; I2=np.vstack([M.I,tris]); used=np.unique(I2); re_=np.full(len(Pw),-1); re_[used]=np.arange(len(used)); I2=re_[I2]; save(j,B,pr,f'{OUT}/{n}.glb',Pw[used],Nw[used],M.U[used],M.J[used],M.W[used],I2)
    br=ray(V,Ih,c[0]+((m[3]*2+m[5])//3-320)*k,c[1]+(320-m[7])*k); by=tf(np.array([[c[0]+((m[3]*2+m[5])//3-320)*k,c[1]+(320-m[7])*k,br if br else o[2]]]))[0,1]; rx,ry=FA.EYE.get(n,(.21,.12)); G_=ibm@F
    d=dict(f=[round(float(v),6) for v in (*G_[:3,0],*G_[:3,1],*G_[:3,2],*G_[:3,3])],eyes=[round(float(v),4) for v in (e[0,0],e[0,1],e[1,0],e[1,1],rx*de,ry*de)],brow=round(float(by),3),chin=round(float(.72*e[:,1].mean()),3),k=m[8],crv=[round(float(v),5) for v in pc[::-1]],ends=[round(float(x0),4),round(float(x1),4)],map=[round(float(v),4) for v in (*cen,sd)],lip=[round(float(v),3) for v in lc],teeth=[round(float(v),3) for v in np.clip(np.array(dict(elder=(.70,.76,.72),maestro=(.72,.70,.67),spirit=(.88,.86,.81)).get(n,tuple(np.array((.865,.825,.745))*(1-OLD)+np.array((.700,.600,.440))*OLD)))+rng.normal(0,.018,3)*[1,1,1.4],.3,.9)],z0=round(float(zl(0.)),3))
    lx,ly=int(SZ/2+(e[0,0]-cen[0])*ppu),int(SZ/2-(e[0,1]-.27*de-cen[1])*ppu); lx2=int(SZ/2+(e[1,0]-cen[0])*ppu); d['lid']=[round(float(v)*.97,3) for v in np.median(np.concatenate([im0[ly-5:ly+6,q-10:q+10].reshape(-1,3) for q in (lx,lx2)]),0)/255.]
    print(n,'skin',len(I),'->',nskin,'+ mouth',len(tris),'rims',len(ru),len(rl),'half mouth %.3f'%u,'open' if isopen else '',flush=True); return n,d
def save(j,B,pr,path,P,N,U,J,W,I):
    j=json.loads(json.dumps(j)); pr=j['meshes'][0]['primitives'][0]; at=pr['attributes']; A=j['accessors']; old={at[k] for k in at}|{pr['indices']}; nb=bytearray(); VW=[]
    def view(r): 
        nb.extend(b'\0'*(-len(nb)%4)); VW.append(dict(buffer=0,byteOffset=len(nb),byteLength=len(r))); nb.extend(r); return len(VW)-1
    mp={}
    def keep(i):
        if i not in mp: v=j['bufferViews'][i]; mp[i]=view(B[v.get('byteOffset',0):v.get('byteOffset',0)+v['byteLength']]); 
        return mp[i]
    for i,a in enumerate(A):
        if i not in old: a['bufferView']=keep(a['bufferView'])
    for im in j.get('images',[]):
        if 'bufferView' in im: im['bufferView']=keep(im['bufferView'])
    JT=5121 if J.max()<256 else 5123
    for k,a,t,ct in (('POSITION',P,'VEC3',5126),('NORMAL',N,'VEC3',5126),('TEXCOORD_0',U,'VEC2',5126),('JOINTS_0',J,'VEC4',JT),('WEIGHTS_0',W,'VEC4',5126)):
        q=np.ascontiguousarray(a,CT[ct]); d=dict(bufferView=view(q.tobytes()),componentType=ct,count=len(q),type=t)
        if k=='POSITION': d['min']=[float(v) for v in q.min(0)]; d['max']=[float(v) for v in q.max(0)]
        A[at[k]]=d
    for k in list(at):
        if k not in ('POSITION','NORMAL','TEXCOORD_0','JOINTS_0','WEIGHTS_0'): A[at[k]]=dict(A[at['TEXCOORD_0']]); del at[k]
    q=np.ascontiguousarray(I.ravel(),'<u4'); A[pr['indices']]=dict(bufferView=view(q.tobytes()),componentType=5125,count=len(q),type='SCALAR'); j['bufferViews']=VW; nb.extend(b'\0'*(-len(nb)%4)); j['buffers']=[dict(byteLength=len(nb))]; s=json.dumps(j,separators=(',',':')).encode(); s+=b' '*(-len(s)%4)
    open(path,'wb').write(struct.pack('<III',0x46546C67,2,28+len(s)+len(nb))+struct.pack('<II',len(s),0x4E4F534A)+s+struct.pack('<II',len(nb),0x4E4942)+nb)
if __name__=='__main__':
    ns=sys.argv[4].split(',') if len(sys.argv)>4 else sorted(MK); os.makedirs(OUT,exist_ok=True)
    with ProcessPoolExecutor(4) as ex: R=dict(ex.map(one,ns))
    p=OUT+'/mouths_geo.json'; D=json.load(open(p)) if os.path.exists(p) else {}; D.update(R); json.dump(D,open(p,'w'))

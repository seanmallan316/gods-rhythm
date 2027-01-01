#!/usr/bin/env python3
"""Where mouth, eyes and brows are on every face -> game/people/faces.json, used by shaders/person.gdshader (face.gdshaderinc).
The marks were read by eye from a picture of each head, 640 pixels wide, taken from the front (tools/faces.py --look out.png shows them).
f: frame of the face in the space of the Head bone, x along the lips, y up, z out, one unit = half the mouth; eyes, brow, chin in those units"""
import json,struct,io,sys,numpy as np,os
from PIL import Image
P=os.path.dirname(os.path.dirname(os.path.abspath(__file__)))+'/game/people/'
def load(n):
    b=open(P+n+'.glb','rb').read(); k=struct.unpack('<I',b[12:16])[0]; j=json.loads(b[20:20+k]); B=b[28+k:]
    def acc(i):
        a=j['accessors'][i]; v=j['bufferViews'][a['bufferView']]; t={5126:'<f4',5125:'<u4',5123:'<u2',5121:'u1'}[a['componentType']]; c={'SCALAR':1,'VEC2':2,'VEC3':3,'VEC4':4,'MAT4':16}[a['type']]; o=v.get('byteOffset',0)+a.get('byteOffset',0); st=v.get('byteStride',0); sz=np.dtype(t).itemsize*c
        if st and st!=sz: r=np.stack([np.frombuffer(B,t,c,o+st*q) for q in range(a['count'])])
        else: r=np.frombuffer(B,t,a['count']*c,o).reshape(-1,c)
        return r.astype(float) if t=='<f4' else r.astype(int)
    p=j['meshes'][0]['primitives'][0]; A=p['attributes']; V=acc(A['POSITION']); U=acc(A['TEXCOORD_0']); I=acc(p['indices']).reshape(-1,3)
    im=j['images'][0]
    if 'uri' in im: T=Image.open(P+im['uri'])
    else: v=j['bufferViews'][im['bufferView']]; T=Image.open(io.BytesIO(B[v.get('byteOffset',0):v.get('byteOffset',0)+v['byteLength']]))
    T=np.asarray(T.convert('RGB')); H=None; ibm=None
    if j.get('skins'):
        sk=j['skins'][0]; names=[j['nodes'][q].get('name') for q in sk['joints']]; M=acc(sk['inverseBindMatrices']).reshape(-1,4,4).transpose(0,2,1); h=names.index('Head') if 'Head' in names else -1; ibm=M[h]; H=np.linalg.inv(ibm)[:3,3]; J_=acc(A['JOINTS_0']); W=acc(A['WEIGHTS_0']); w=(W*(J_==h)).sum(1)
    else: w=np.ones(len(V))
    return V,U,I,T,H,ibm,w,j
def shot(V,U,I,T,c,half,N=640,yaw=0.,pitch=0.):
    cy,sy=np.cos(yaw),np.sin(yaw); R=np.array([[cy,0,-sy],[0,1,0],[sy,0,cy]]); cp,sp=np.cos(pitch),np.sin(pitch); R=np.array([[1,0,0],[0,cp,-sp],[0,sp,cp]])@R; Q=(V-c)@R.T; X=(Q[:,0]/half*.5+.5)*N; Y=(.5-Q[:,1]/half*.5)*N; Z=Q[:,2]; zb=np.full((N,N),-1e9); im=np.full((N,N,3),70,'u1'); pos=np.zeros((N,N,3)); th,tw=T.shape[:2]
    n=np.cross(Q[I[:,1]]-Q[I[:,0]],Q[I[:,2]]-Q[I[:,0]]); 
    for t in range(len(I)):
        a,b,d=I[t]; x0,x1=int(max(0,min(X[a],X[b],X[d]))),int(min(N-1,max(X[a],X[b],X[d])))+1; y0,y1=int(max(0,min(Y[a],Y[b],Y[d]))),int(min(N-1,max(Y[a],Y[b],Y[d])))+1
        if x1<=x0 or y1<=y0 or n[t,2]<=0: continue
        yy,xx=np.mgrid[y0:y1,x0:x1]; xx=xx+.5; yy=yy+.5; D=(Y[b]-Y[d])*(X[a]-X[d])+(X[d]-X[b])*(Y[a]-Y[d])
        if abs(D)<1e-9: continue
        l0=((Y[b]-Y[d])*(xx-X[d])+(X[d]-X[b])*(yy-Y[d]))/D; l1=((Y[d]-Y[a])*(xx-X[d])+(X[a]-X[d])*(yy-Y[d]))/D; l2=1-l0-l1; z=l0*Z[a]+l1*Z[b]+l2*Z[d]; s=(slice(y0,y1),slice(x0,x1)); m=(l0>=-.001)&(l1>=-.001)&(l2>=-.001)&(z>zb[s])
        if not m.any(): continue
        zb[s][m]=z[m]; uv=l0[m][:,None]*U[a]+l1[m][:,None]*U[b]+l2[m][:,None]*U[d]; q=T[np.clip((uv[:,1]*th).astype(int),0,th-1),np.clip((uv[:,0]*tw).astype(int),0,tw-1)]; nn=n[t]/np.linalg.norm(n[t]); im[s][m]=np.clip(q*(.55+.5*max(0,nn[2]*.8+nn[1]*.3)),0,255); pos[s][m]=l0[m][:,None]*V[a]+l1[m][:,None]*V[b]+l2[m][:,None]*V[d]
    return im,pos,zb

# mouth x, y, half width; eyes; brow y; how much the mouth moves; eye half width and height as part of the distance between the eyes
A={'morwenna':[318,484,58,248,362,388,362,320,1],'brannoc':[310,470,62,235,325,402,326,285,1],'wenna':[328,455,40,262,372,398,372,312,1],'merrin':[310,487,65,228,358,395,357,300,1],'callum':[322,492,62,242,340,402,340,290,1],
'rowan':[322,476,80,238,324,400,324,265,.9],'elsie':[322,489,92,225,345,410,345,272,1],'davin':[355,521,74,282,370,432,370,293,.9],'alaric':[325,507,62,232,345,395,345,300,1],'keeper':[320,531,36,270,442,360,442,416,1],'edran':[325,497,85,240,335,400,335,278,1],
'asa':[315,508,58,230,360,397,360,315,1],'bessa':[330,490,45,258,373,402,373,312,1],'brenna':[298,500,70,205,338,388,338,292,1],'captain':[305,423,48,243,325,350,318,297,1],'corin':[330,547,45,265,420,390,420,380,1],
'darro':[320,520,70,235,330,410,330,290,1],'edda':[323,472,80,248,335,398,335,280,1],'elder':[285,420,60,215,310,355,310,250,1],'gorm':[320,495,75,215,285,425,285,240,1],'harl':[312,532,80,228,362,400,360,305,1],
'hilde':[320,472,88,230,338,402,338,280,1],'ilse':[325,490,65,240,342,415,342,285,1],'maestro':[320,515,55,240,360,400,360,330,.4],'marigold':[363,440,75,280,320,438,302,255,1],'nan':[320,442,75,245,335,388,335,265,1],
'oyo':[330,410,150,210,308,458,308,240,.7],'pip':[325,519,72,253,362,400,362,305,1],'quill':[320,542,65,260,435,380,435,378,1],'sigga':[318,470,75,222,302,410,302,255,1],'spirit':[315,463,28,265,388,363,385,370,1],
'tamsin':[456,382,56,375,265,485,265,225,1],'teodor':[325,422,55,262,295,385,295,255,1],'tove':[317,415,62,240,275,395,275,225,1],'wick':[325,510,60,245,338,387,338,255,1],'wren':[308,555,58,232,417,385,417,370,1]}
EYE={'wenna':(.27,.22)}
def near(pos,x,y):
    for r in range(0,40,2):
        q=pos[max(0,y-r):y+r+1,max(0,x-r):x+r+1].reshape(-1,3); q=q[np.abs(q).sum(1)>0]
        if len(q): return q.mean(0)
def face(n):
    V,U,I,T,H,ibm,w,j=load(n); hv=V[w>.5]; lo,hi=hv.min(0),hv.max(0); c=(lo+hi)/2; hh=hi[1]-lo[1]; half=min(max(hi[0]-lo[0],hh),1.4*hh)/2*1.05; sel=((np.abs(V-c)<half*1.8).all(1))[I].all(1); im,pos,z=shot(V,U,I[sel],T,c,half)
    m=A[n]; M=near(pos,m[0],m[1]); a=near(pos,m[3],m[4]); b=near(pos,m[5],m[6]); X=b-a; de=np.linalg.norm(X); X/=de; Y=(a+b)/2-M; Y[2]*=0 if n=='oyo' else .35; Y-=X*(Y@X); Y/=np.linalg.norm(Y); Z=np.cross(X,Y); u=m[2]/640*2*half
    F=np.eye(4); F[:3,0]=X*u; F[:3,1]=Y*u; F[:3,2]=Z*u; F[:3,3]=M; inv=np.linalg.inv(F); e=[(inv@np.r_[p,1])[:3] for p in (a,b)]; rx,ry=EYE.get(n,(.21,.12)); D=de/u; br=near(pos,(m[3]*2+m[5])//3,m[7]); by=(inv@np.r_[br,1])[1] if br is not None else e[0][1]+.3*D
    q=m[4]+int(.25*(m[5]-m[3])); k=im[q-7:q+7,m[3]-12:m[3]+12].reshape(-1,3); L=np.median(k,0)/255.
    G=ibm@F; return {'f':[round(float(v),5) for v in (*G[:3,0],*G[:3,1],*G[:3,2],*G[:3,3])],'eyes':[round(float(v),3) for v in (e[0][0],e[0][1],e[1][0],e[1][1],rx*D,ry*D)],'brow':round(float(by),3),'chin':round(float(-.72*(e[0][1]+e[1][1])/2),3),'lid':[round(float(v),3) for v in L],'k':m[8],'curve':{'oyo':.30,'pip':.49,'nan':.12,'tamsin':.10,'rowan':.16,'elsie':.26,'davin':.18,'edran':.18}.get(n,0),'rest':{'pip':.47,'rowan':.24,'davin':.26}.get(n,0),'tooth':{'tamsin':2,'maestro':0,'oyo':0}.get(n,1)},im,pos,inv
if __name__=='__main__':
    from concurrent.futures import ProcessPoolExecutor
    ns=sorted(A)
    with ProcessPoolExecutor(4) as ex: R=dict(zip(ns,ex.map(face,ns)))
    json.dump({n:R[n][0] for n in ns},open(P+'faces.json','w'),separators=(',',':'))
    if '--look' in sys.argv:
        o=Image.new('RGB',(6*400,6*400))
        for i,n in enumerate(ns):
            d,im,pos,inv=R[n]; q=pos@inv[:3,:3].T+inv[:3,3]; ok=np.abs(pos).sum(2)>0; x,y,z=q[...,0],q[...,1],q[...,2]; ok&=np.abs(z)<3; E=d['eyes']; im=im.copy(); im[ok&(np.abs(y-d['curve']*x*x)<.03)&(np.abs(x)<1)]=(0,255,255)
            for k in (0,2): r=((x-E[k])/E[4])**2+((y-E[k+1])/E[5])**2; im[ok&(np.abs(r-1)<.12)]=(255,0,255)
            im[ok&(np.abs(y-d['brow'])<.03)&(np.abs(x)<2)]=(255,255,0); im[ok&(np.abs(y-d['chin'])<.03)&(np.abs(x)<1)]=(0,255,0); im[:40,:40]=np.array(d['lid'])*255; o.paste(Image.fromarray(im).resize((400,400)),(i%6*400,i//6*400))
        o.save(sys.argv[-1])

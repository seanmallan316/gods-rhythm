# reads a skeleton clip from a .glb without Blender: world joint positions and rotations per frame
import json,struct,numpy as np
def q2m(q): x,y,z,w=q/np.linalg.norm(q); return np.array([[1-2*(y*y+z*z),2*(x*y-z*w),2*(x*z+y*w)],[2*(x*y+z*w),1-2*(x*x+z*z),2*(y*z-x*w)],[2*(x*z-y*w),2*(y*z+x*w),1-2*(x*x+y*y)]])
def slerp(a,b,t):
    d=np.dot(a,b); b=-b if d<0 else b; d=abs(d)
    if d>.9995: q=a+(b-a)*t; return q/np.linalg.norm(q)
    o=np.arccos(d); return (np.sin((1-t)*o)*a+np.sin(t*o)*b)/np.sin(o)
def load(fn,fps=30):
    b=open(fn,'rb').read(); n=struct.unpack('<I',b[12:16])[0]; J=json.loads(b[20:20+n]); B=b[28+n:]
    def acc(i):
        a=J['accessors'][i]; v=J['bufferViews'][a['bufferView']]; c={'SCALAR':1,'VEC3':3,'VEC4':4,'MAT4':16}[a['type']]; o=v.get('byteOffset',0)+a.get('byteOffset',0); return np.frombuffer(B,'<f4',a['count']*c,o).reshape(a['count'],c)
    N=J['nodes']; par={c:i for i,k in enumerate(N) for c in k.get('children',[])}; an=J['animations'][0]; ch={}
    for c in an['channels']: s=an['samplers'][c['sampler']]; ch[(c['target']['node'],c['target']['path'])]=(acc(s['input'])[:,0],acc(s['output']))
    T=max(t[-1] for t,_ in ch.values()); nf=int(round(T*fps))+1
    def loc(i,t,rest=0):
        k=N[i]; tr=np.array(k.get('translation',[0,0,0]),float); q=np.array(k.get('rotation',[0,0,0,1]),float); s=np.array(k.get('scale',[1,1,1]),float)
        if not rest:
            for p in('translation','rotation','scale'):
                if (i,p) in ch:
                    ti,v=ch[(i,p)]; j=min(max(np.searchsorted(ti,t)-1,0),len(ti)-2); f=np.clip((t-ti[j])/(ti[j+1]-ti[j]),0,1); x=slerp(v[j].astype(float),v[j+1].astype(float),f) if p=='rotation' else v[j]*(1-f)+v[j+1]*f
                    if p=='translation': tr=x
                    elif p=='rotation': q=x
                    else: s=x
        M=np.eye(4); M[:3,:3]=q2m(q)*s; M[:3,3]=tr; return M
    def world(t,rest=0):
        W={}
        def w(i):
            if i in W: return W[i]
            m=loc(i,t,rest); W[i]=w(par[i])@m if i in par else m; return W[i]
        return {N[i].get('name',str(i)):w(i) for i in range(len(N))}
    return [world(f/fps) for f in range(nf)],world(0,1),T
if __name__=='__main__':
    for n in('walking','running'):
        F,R,T=load(n+'_armature.glb'); print(n,len(F),T); print([k for k in R]); 
        for k in R: print(k,np.round(R[k][:3,3],3),np.round(F[0][k][:3,3],3)) if n=='running' else 0

import json,numpy as np,sys
sys.path.insert(0,'.'); from gl import load
J={k:np.array(v) for k,v in json.load(open('J.json')).items()}; nrm=lambda v:v/np.linalg.norm(v); D=np.pi/180
def E(y,x,z):
    a,b,c,d,e,f=np.cos(y*D),np.sin(y*D),np.cos(x*D),np.sin(x*D),np.cos(z*D),np.sin(z*D); return np.array([[a*e+b*d*f,-a*f+b*d*e,b*c],[c*f,c*e,-d],[-b*e+a*d*f,b*f+a*d*e,a*c]])
def eul(R): x=np.arcsin(np.clip(-R[1,2],-1,1)); return np.array([np.arctan2(R[0,2],R[2,2]),x,np.arctan2(R[1,0],R[1,1])])/D
def rot(M): R=M[:3,:3]; return R/np.linalg.norm(R,axis=0)
L=np.linalg.norm; l0=L(J['knL']-J['thL']); l1=L(J['anL']-J['knL']); kl=(l0+l1)/.461; a0=L(J['elL']-J['shL']); a1=L(J['wrL']-J['elL'])+.05; ka=(a0+a1)/.352; print('kl',kl,'ka',ka)
CH=['hy','hz','hx','ht','hr','sx','st','sr','nx','nt','nr','rx','ry','rz','re','lx','ly','lz','le','Lz','Ly','Lp','Rz','Ry','Rp','fs']; out={}
for n in('walking','running'):
    F,R0,T=load(n+'_armature.glb',60); F=F[:-1]; N=len(F); P=lambda f,k:f[k][:3,3]; dl=lambda f,k:rot(f[k])@rot(R0[k]).T
    sl=(L(P(R0,'LeftLeg')-P(R0,'LeftUpLeg'))+L(P(R0,'LeftFoot')-P(R0,'LeftLeg')))/(l0+l1); hz0=np.mean([P(f,'Hips')[2] for f in F]); hx0=np.mean([P(f,'Hips')[0] for f in F]); rows=[]
    fl=min(P(f,s+'Foot')[1] for f in F for s in('Left','Right'))
    for f in F:
        q={}; H=eul(dl(f,'Hips')); C=dl(f,'Spine'); c=eul(C); h=eul(dl(f,'Head')); q['ht'],q['hx'],q['hr']=H; q['st'],q['sx'],q['sr']=c-H; q['nt']=h[0]-c[0]; q['nx']=h[1]; q['nr']=h[2]
        q['hy']=((P(f,'Hips')[1]-P(R0,'Hips')[1])/sl)/kl; q['hz']=(P(f,'Hips')[2]-hz0)/sl; q['fs']=0
        for s,S in(('L','Left'),('R','Right')):
            an=P(f,S+'Foot'); p=eul(dl(f,S+'Foot'))[1]; q[s+'p']=p; q[s+'z']=((an[2]-hz0)/sl)/kl; q[s+'y']=((an[1]-P(R0,S+'Foot')[1])/sl-max(0,np.sin(p*D))*.075)/kl
            sh=P(f,S+'Arm'); el=P(f,S+'ForeArm'); wr=P(f,S+'Hand'); sa=(L(P(R0,S+'ForeArm')-P(R0,S+'Arm'))+L(P(R0,S+'Hand')-P(R0,S+'ForeArm')))/(a0+a1-.05); d0=nrm(el-sh)*a0; d1=nrm(wr-el)*a1; v=C.T@(d0+d1)/ka; sg=1 if s=='L' else -1; m=s.lower(); q[m+'x'],q[m+'y'],q[m+'z']=v[0]*sg,v[1],v[2]
            # which way the elbow points
            tn=nrm(d0+d1); w=nrm(d0-tn*np.dot(d0,tn)); best=min(np.linspace(-.6,1.6,45),key=lambda e:-np.dot(w,nrm((lambda p:p-tn*np.dot(p,tn))(C@np.array([sg*(.25+e),-.35+e*.3,-1]))))); q[m+'e']=best; q['el'+s]=np.degrees(np.arccos(np.clip(np.dot(nrm(-d0),nrm(d1)),-1,1)))
        rows.append(q)
    A={k:np.array([r[k] for r in rows]) for k in rows[0]}
    # left foot meets the ground: lowest plane reached while still ahead
    z,y=A['Lz'],A['Ly']; vz=np.roll(z,-1)-np.roll(z,1); st=[i for i in range(N) if vz[i]<0 and P(F[i],'LeftFoot')[1]<fl+.035*sl]; i0=[i for i in st if (i-1)%N not in st]; i0=i0[int(np.argmax([z[i] for i in i0]))]; duty=len(st)/N; sp=-np.median(vz[st])/2*N; print(n,'frames',N,'T',T,'contact',i0,'duty',round(duty,2),'stride(units)',round(sp*kl,3),'speed',round(sp*kl/T,2))
    A={k:np.roll(v,-i0) for k,v in A.items()}
    for k in('hx','ht','st','sx','sr','nx','nt','hy','rx','ry','rz','lx','ly','lz','re','elL','elR','Lz','Ly','Lp'): print('  ',k,np.round(A[k].min(),3),np.round(A[k].max(),3),end='')
    print(); t=np.arange(N)/N; co={}
    # both sides are averaged with half a stride between them, so that the run is even
    M=dict(hy=1,hz=1,hx=1,ht=-1,hr=-1,sx=1,st=-1,sr=-1,nx=1,nt=-1,nr=-1); h2=lambda v:np.interp((t+.5)%1,np.append(t,1),np.append(v,v[0]))
    for k,s in M.items(): A[k]=(A[k]+s*h2(A[k]))/2
    for a,b in(('Lz','Rz'),('Ly','Ry'),('Lp','Rp'),('lx','rx'),('ly','ry'),('lz','rz'),('le','re')): A[a]=(A[a]+h2(A[b]))/2
    for k in list(M)+['Lz','Ly','Lp','lx','ly','lz','le']:
        c=np.fft.rfft(A[k])/N; K=6 if k in('Ly','Lp') else 4; v=[c[0].real]; [v.extend([2*c[j].real,-2*c[j].imag]) for j in range(1,K+1)]; co[k]=[round(float(x),4) for x in v]
    out[n]=dict(st=round(float(sp*kl),3),duty=round(float(duty),3),T=round(float(T),3),c=co)
json.dump(out,open('gait.json','w')); print(len(json.dumps(out)))

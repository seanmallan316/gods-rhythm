#!/usr/bin/env python3
"""How real lips move. Measured on one speaker of the GRID audiovisual sentence corpus (Cooke, Barker, Cunningham, Shao 2006; CC BY 4.0), 151 sentences:
a face tracker (MediaPipe) gives opening and width of the lips in every picture, tools/phones.py and tools/lengths.py say which sound is heard when, and a fit finds
what each sound does to the lips and how far it reaches into its neighbours. The numbers went into tools/mouth.py (OPEN, WIDE, ROUND, KO, KW). Nothing of the recordings is in the game.
On sentences the fit had not seen: opening 0.78, width 0.58 agreement with the real lips. What it taught: the corners of the mouth are slow, lips seldom shut between words, a breath opens them
just before the first word.
   reallips.py track 0|1|2   (needs grid/Data/data/s1/*.mpg and fl/face_landmarker.task)      reallips.py fit   (needs trk0-2.npz and gp2.json)"""
import sys
if sys.argv[1]=='track':
    sys.argv=sys.argv[1:]
    import mediapipe as mp,cv2,numpy as np,json,glob,os,sys
    from mediapipe.tasks.python import vision,BaseOptions
    ks=sorted(os.path.basename(p)[:-4] for p in glob.glob('grid/Data/data/s1/*.mpg'))[int(sys.argv[1])::3]; R={}
    for k in ks:
        L=vision.FaceLandmarker.create_from_options(vision.FaceLandmarkerOptions(base_options=BaseOptions(model_asset_path='fl/face_landmarker.task'),running_mode=vision.RunningMode.VIDEO,output_face_blendshapes=True))
        c=cv2.VideoCapture(f'grid/Data/data/s1/{k}.mpg'); o=[]; i=0
        while True:
            ok,f=c.read()
            if not ok: break
            f=cv2.resize(f,None,fx=3,fy=3,interpolation=cv2.INTER_CUBIC); r=L.detect_for_video(mp.Image(image_format=mp.ImageFormat.SRGB,data=np.ascontiguousarray(f[:,:,::-1])),i*40); i+=1
            o.append([[p.x*360,p.y*288,p.z*360] for p in r.face_landmarks[0]] if r.face_landmarks else np.full((478,3),np.nan).tolist())
        R[k]=np.array(o,'f4')
    np.savez_compressed(f'trk{sys.argv[1]}.npz',**R); print(len(R))
else:
    import numpy as np,json,itertools
    from scipy.signal import savgol_filter
    T={}; 
    for i in range(3): T.update(np.load(f'trk{i}.npz'))
    PH=json.load(open('gp2.json')); AR=384/360
    def ft(P):
        Q=P[:,:,:2]*[AR,1]; u=Q[:,291]-Q[:,61]; w=np.linalg.norm(u,axis=1); u/=w[:,None]; n=np.stack([-u[:,1],u[:,0]],1); face=np.linalg.norm(Q[:,263]-Q[:,33],axis=1)
        d=lambda a,b:((Q[:,b]-Q[:,a])*n).sum(1); inn=(d(13,14)*2+d(82,87)+d(312,317))/4; up=d(0,2); lo=d(17,152); return inn/face,w/face,-d(2,0)/face,d(2,17)/face,d(168,152)/face
    F={k:ft(P) for k,P in T.items() if np.isfinite(P).all()}; w0=np.median([np.median(f[1][:10]) for f in F.values()]); print('clips',len(F),'mouth/eyes %.3f'%w0)
    # model: every sound pulls with a bell-shaped weight (as in mouth.py); find its shape, lead and targets
    MG={'e':'ɛ','ɚ':'ɜː','ʔ':'t','ɾ':'t','b':'p','m':'p','v':'f','z':'s','d':'t','n':'t','ŋ':'k','ɡ':'k','ð':'θ','ʌ':'ʌ','tʃ':'ʃ','dʒ':'ʃ','eɪ':('ɛ','ɪ'),'aɪ':('ɑ','ɪ'),'aʊ':('ɑ','ʊ'),'oʊ':('o','ʊ'),'ɔɪ':('ɔ','ɪ')}
    VOW=set('iɪɛæɑɔʌəʊuo')|{'ɜː','uː'}
    def seq(k):
        o=[]
        for p,s,e,_ in PH[k]['p']:
            m=MG.get(p,p)
            if isinstance(m,tuple): c=s+(e-s)*.5; o+=[(m[0],s,c),(m[1],c,e)]
            else: o.append((m,s,e))
        return o
    SEQ={k:seq(k) for i,k in enumerate(sorted(F)) if k in PH and i%2==0}; names=sorted({x[0] for v in SEQ.values() for x in v}); ix={n:i for i,n in enumerate(names)}
    def design(rv,rc,lead,D0,stc):
        A=[];Yo=[];Yw=[]
        for k,S in SEQ.items():
            n=len(F[k][0]); t=(np.arange(n)+.5)/25; X=np.zeros((n,len(names)+1)); D=np.full(n,D0); X[:,-1]=D0
            for x,s,e in S:
                v=x in VOW; r=rv if v else rc; d=e-s; a,b=s+min(.3*d,.035)-lead,e-min(.3*d,.035)-lead; b=max(a,b); q=np.where(t<a,np.exp(-((a-t)/r)**2*.9),np.where(t>b,np.exp(-((t-b)/r)**2*.9),1.))*(1. if v else stc); X[:,ix[x]]+=q; D+=q
            A.append(X/D[:,None]); Yo.append(F[k][0]/w0); Yw.append(F[k][1]/w0)
        return np.vstack(A),np.concatenate(Yo),np.concatenate(Yw)
    def solve(A,y,l=3.): 
        R=np.eye(A.shape[1])*l; m=y.mean(); c=np.linalg.solve(A.T@A+R,A.T@(y-m))+m; return c,np.corrcoef(A@c,y)[0,1]
    import numpy as np,json,itertools
    ALL={k:seq(k) for k in sorted(F) if k in PH}; KS=list(ALL); TR=KS[0::2]; TE=KS[1::2]
    def win(k): P=PH[k]['p']; return max(0,int(P[0][1]*25)-4),min(75,int(P[-1][2]*25)+5)
    def des(ks,rv,rc,lead,D0,stc):
        A=[];o=[];w=[];ix2=[]
        for c,k in enumerate(ks):
            S=ALL[k]; n=75; t=(np.arange(n)+.5)/25; X=np.zeros((n,len(names)+1)); D=np.full(n,D0); X[:,-1]=D0
            for x,s,e in S:
                v=x in VOW; r=rv if v else rc; d=e-s; m=min(.3*d,.035); a,b=s+m-lead,e-m-lead; b=max(a,b); q=np.where(t<a,np.exp(-((a-t)/r)**2*.9),np.where(t>b,np.exp(-((t-b)/r)**2*.9),1.))*(1. if v else stc); X[:,ix[x]]+=q; D+=q
            a,b=win(k); A.append((X/D[:,None])[a:b]); o.append(F[k][0][a:b]/w0); w.append(F[k][1][a:b]/w0)
        return A,o,w
    def run(y,grid):
        best=(-1,)
        for g in itertools.product(*grid):
            D=des(TR,*g); A=np.vstack(D[0]); Y=np.concatenate(D[y]); c,_=solve(A,Y,2.); r=np.mean([np.corrcoef(a@c,z)[0,1] for a,z in zip(D[0],D[y])]); 
            if r>best[0]: best=(r,g,c)
        D=des(TE,*best[1]); P=[a@best[2] for a in D[0]]; return best,np.mean([np.corrcoef(p,z)[0,1] for p,z in zip(P,D[y])]),np.percentile(np.concatenate(P),[10,50,90]),np.percentile(np.concatenate(D[y]),[10,50,90])
    bo=run(1,((.06,.08,.10,.14),(.04,.05,.06,.08),(-.02,0,.02,.04),(.06,.2),(.7,1.2,2.))); print('opening learned %.2f, on unseen sentences %.2f'%(bo[0][0],bo[1]),bo[0][1],bo[2].round(3),bo[3].round(3))
    bw=run(2,((.10,.14,.18,.24),(.08,.12,.16,.22),(-.02,.02,.06,.1),(.06,.2),(.7,1.2,2.))); print('width   learned %.2f, on unseen sentences %.2f'%(bw[0][0],bw[1]),bw[0][1],bw[2].round(3),bw[3].round(3))
    for n in names+['rest']: i=ix.get(n,-1); print(n,'%.3f %.3f'%(bo[0][2][i],bw[0][2][i]),end=' | ')

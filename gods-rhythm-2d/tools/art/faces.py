# Busts cut from the original character paintings. usage: faces.py <concept-art/characters> <game/assets> [name index...]
import sys,cv2,numpy as np,re,os,json
from pymatting import estimate_alpha_cf,estimate_foreground_ml
SRC,OUT=sys.argv[1]+'/',sys.argv[2]; N=384
# name, file, centre of the face x,y and its scale, background, what to keep out (x0,y0,x1,y1 in the crop, 0..1)
F=[('Asa','asa_front.png',510,175,190,[(0,0,.12,.5)]),('Marigold','marigold_front.png',512,175,185,[]),('Old Teodor','teodor_front.png',500,190,200,[]),('Pip','pip_front.png',512,190,200,[]),('Captain Isolde Brine','captain_front.png',512,150,165,[]),('Bosun Tamsin','drummer_front.png',512,150,175,[]),('Wick','lookout_front.png',512,175,180,[]),('Oyo','accordionist_front.png',560,260,290,[]),('The Sea Elder','sea_elder_front.png',512,200,240,[]),('The Song Spirit','song_spirit_front.png',512,175,185,[]),('The Maestro','maestro_front.png',512,130,150,[]),('The Grey Warden','grey_warden_front.png',0,0,0,[]),('The Moralith','moralith_sheet.png',700,140,125,[(.86,0,1,1)]),('The Rimewing','rimewing_snow_leopard_griffin.png',325,225,95,[(0,0,1,.09)]),('Neve','neve_arctic_axolotl.jpg',1210,330,260,[(.86,0,1,.6)]),('Starlight Purr','starlight_purr_pet.png',380,330,230,[(0,0,1,.13),(.9,0,1,1)]),('Darach','darach_forest_clydesdale.jpg',1210,260,250,[(.82,.2,1,.75)])]
def one(i):
    n,f,x,y,r,cut=F[i]; a=cv2.imread(SRC+f); h,w=a.shape[:2]
    if n=='The Grey Warden': x,y,r=int(w*.5),int(h*.17),int(h*.2)
    R=int(r*1.32); y=int(y+r*.10); top=max(0,R-y); a=cv2.copyMakeBorder(a,R,R,R,R,cv2.BORDER_REPLICATE); c=a[y:y+2*R,x:x+2*R]; c=cv2.resize(c,(512,512),interpolation=cv2.INTER_AREA if 2*R>512 else cv2.INTER_CUBIC).astype('f8')/255
    b=np.concatenate([c[8:120,4:30].reshape(-1,3),c[8:120,-30:-4].reshape(-1,3)]); bg=np.median(b,0); d=np.abs(c-bg).max(2); d=cv2.GaussianBlur(d,(0,0),.8); t=.055 if bg.min()>.85 else .075
    m=(d<t).astype('u1'); k=np.zeros((514,514),'u1'); fl=m.copy()*255
    for sx,sy in [(2,2),(509,2),(2,200),(509,200),(256,2),(2,120),(509,120),(120,2),(390,2),(2,330),(509,330)]:
        if m[sy,sx]: cv2.floodFill(fl,k,(sx,sy),128)
    out=(fl==128)
    for q in cut: out[int(q[1]*512):int(q[3]*512),int(q[0]*512):int(q[2]*512)]=True
    if i in (1,3,5,11,12,15,16): # gaps between hair and shoulder, arm and side
        nb,lb,st,_=cv2.connectedComponentsWithStats((d<.022).astype('u1'))
        for j in range(1,nb):
            if st[j,4]>(170 if i not in (3,15) else 420): out|=lb==j
    out=cv2.morphologyEx(out.astype('u1'),cv2.MORPH_OPEN,np.ones((3,3),'u1'))
    fg=1-cv2.morphologyEx(1-out,cv2.MORPH_CLOSE,np.ones((3,3),'u1')); solid=1-fg; nb,lb,st,_=cv2.connectedComponentsWithStats(solid); 
    if nb>1: big=1+np.argmax(st[1:,4]); solid=(lb==big).astype('u1')
    sure=cv2.erode(solid,cv2.getStructuringElement(cv2.MORPH_ELLIPSE,(17,17))); no=cv2.erode(1-solid,cv2.getStructuringElement(cv2.MORPH_ELLIPSE,(9,9))); no[-1]=no[-1]; tri=np.full((512,512),.5); tri[sure>0]=1; tri[no>0]=0; tri[-6:][solid[-6:]>0]=1
    al=estimate_alpha_cf(c,tri); al=np.clip((al-.06)/.88,0,1); fo=estimate_foreground_ml(c,al)
    yy=np.linspace(0,1,512)[:,None]; al=al*np.clip((1-yy)/.03,0,1)
    q=np.dstack([fo,al]); pm=q.copy(); pm[...,:3]*=q[...,3:]; pm=cv2.resize(pm,(N,N),interpolation=cv2.INTER_AREA); A=pm[...,3:]; C=pm[...,:3]/np.maximum(A,1e-3); np.save(f'/tmp/face_{i}.npy',np.dstack([C,A]).astype('f4')); print(n,'ok',bg.round(2))
if len(sys.argv)>3: [one(int(i)) for i in sys.argv[3:]]
else:
    from PIL import Image
    W=5; H=4; O=np.zeros((H*N,W*N,4),'f4'); J={}
    for i in range(len(F)): O[i//W*N:(i//W+1)*N,i%W*N:(i%W+1)*N]=np.load(f'/tmp/face_{i}.npy'); J[F[i][0]]=i
    u=(np.clip(O,0,1)*255).round().astype('u1'); Image.fromarray(u[...,[2,1,0,3]],'RGBA').save(OUT+'/faces.webp',quality=90,method=5); print(J,os.path.getsize(OUT+'/faces.webp'))
    if os.environ.get('PV'): g=np.zeros((H*N,W*N,3),'f4'); g[:]=(.45,.30,.20); g=g*(1-O[...,3:])+O[...,:3]*O[...,3:]; cv2.imwrite(os.environ['PV'],cv2.resize((g*255).clip(0,255).astype('u1'),(1500,1200),interpolation=3))

# Four painted skies under one another. Each strip covers 120 degrees round and 50 up and repeats without a seam.
import sys,cv2,numpy as np,os
D=os.path.dirname(os.path.abspath(__file__))+'/sky/'; W,H=1536,576; R=[]
for k in ('day','dusk','night','storm'):
    a=cv2.imread(D+k+'.webp').astype('f4'); s=a.shape[1]/1100
    if k=='night': # comic five-pointed stars become soft lights
        m=np.zeros(a.shape[:2],'u1'); P=[(284,294,20),(785,190,22),(970,38,24)]
        for x,y,r in P: cv2.circle(m,(int(x*s),int(y*s)),int(r*s),255,-1)
        a=cv2.inpaint(a.clip(0,255).astype('u1'),m,9,cv2.INPAINT_TELEA).astype('f4'); y,x=np.mgrid[0:a.shape[0],0:a.shape[1]]
        for X,Y,r in P: d=np.hypot(x-X*s,y-Y*s)/s; a+=(np.exp(-(d/2.3)**2)*230+np.exp(-(d/8)**2)*46)[...,None]
    o=int(a.shape[1]*.10); t=np.linspace(0,1,o)[None,:,None]; t=t*t*(3-2*t); b=a[:,:-o].copy(); b[:,:o]=a[:,-o:]*(1-t)+a[:,:o]*t; b=cv2.resize(b.clip(0,255),(W,H),interpolation=cv2.INTER_AREA)
    f=np.clip((40-np.arange(H))/40,0,1)[:,None,None]; b=b*(1-f)+b[:30].mean((0,1))*f   # the top melts into one tone
    R.append(b)
cv2.imwrite(sys.argv[1]+'/sky.webp',np.vstack(R).clip(0,255).astype('u1'),[cv2.IMWRITE_WEBP_QUALITY,88])

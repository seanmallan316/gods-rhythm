import json,subprocess,cv2,numpy as np,concurrent.futures as cf
S=dict(day='kloofendal_48d_partly_cloudy_puresky',dusk='industrial_sunset_puresky',night='qwantani_night_puresky',storm='kloppenheim_07_puresky',alt='mud_road_puresky',alt2='belfast_sunset_puresky',alt3='wasteland_clouds_puresky',alt4='kloofendal_misty_morning_puresky')
def f(k):
    d=json.loads(subprocess.run(['curl','-sS','-m','30','-A','game-build','https://api.polyhaven.com/files/'+S[k]],capture_output=True,text=True).stdout); subprocess.run(['curl','-sS','-m','80','-o',f'sky/{k}.hdr',d['hdri']['2k']['hdr']['url']])
with cf.ThreadPoolExecutor(8) as ex: list(ex.map(f,S))
R=[]
for k in S:
    a=cv2.imread(f'sky/{k}.hdr',-1); up=a[:a.shape[0]//2+30]; l=up.max(2); y,x=np.unravel_index(np.argmax(cv2.GaussianBlur(np.minimum(l,1e3),(0,0),3)),l.shape); m=np.median(l); t=up/(m*2.0); t=t/(1+t)*1.35; t=np.clip(t,0,1)**(1/2.2); print(k,a.shape,'sun',round(x/a.shape[1]*360),round(90-y/a.shape[0]*180),'med',m)
    t=(cv2.resize(t,(960,250))*255).astype('u1').copy(); cv2.putText(t,k,(5,16),0,.5,(0,0,255),1); R.append(t)
cv2.imwrite('sky.jpg',np.vstack([np.hstack(R[i:i+2]) for i in range(0,8,2)]))

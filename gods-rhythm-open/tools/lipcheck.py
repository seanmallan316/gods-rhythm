"""lipcheck.py who line : are lips and voice together in the finished film? sound: the line is found in the film's sound track to the sample; picture: the mouth is measured in every frame"""
import sys,os,json,subprocess,numpy as np,cv2
S=os.environ['S']; V='/home/user/gods-rhythm/gods-rhythm-open/game/audio/voice/'; PH=json.load(open('/home/user/gods-rhythm/gods-rhythm-open/tools/phones.json'))
who,ids=sys.argv[1],sys.argv[2].split(','); film=f'{S}/talkf/{who}.avi'
def snd(f): return np.frombuffer(subprocess.run(['ffmpeg','-v','error','-i',f,'-ac','1','-ar','48000','-f','f32le','-'],capture_output=True).stdout,'f4')
F=snd(film); R=[l.split() for l in open(f'{S}/x_talk_{who}/talk.txt')]
c=cv2.VideoCapture(film); I=[]
while True:
    ok,f=c.read()
    if not ok: break
    I.append(f)
I=np.stack(I); print('film',len(I),'frames',I.shape[1:], 'sound %.3f s'%(len(F)/48000))
H,W=I.shape[1:3]; z=I[:,int(H*.46):int(H*.66),int(W*.38):int(W*.63)].max(3); dark=(z<75).mean((1,2)).astype(float); dark=(dark-np.percentile(dark,2))/(np.percentile(dark,98)-np.percentile(dark,2)); xx,yy=W//2,H//2
for id in ids:
    m=snd(V+id+'.mp3'); n=2**int(np.ceil(np.log2(len(F)+len(m)))); x=np.fft.irfft(np.fft.rfft(F,n)*np.conj(np.fft.rfft(m,n)),n); off=x[:len(F)].argmax()/48000; r=[q for q in R if q[1]==id]; fr=np.array([int(q[0]) for q in r]); vt=np.array([float(q[2]) for q in r]); jaw=np.array([float(q[3])*(1-float(q[4])) for q in r])
    best=max(range(-4,9),key=lambda d:np.corrcoef(dark[np.clip(fr+d,0,len(dark)-1)],jaw)[0,1]); cc=np.corrcoef(dark[np.clip(fr+best,0,len(dark)-1)],jaw)[0,1]
    pic=(fr+best+.5)/60; e=(pic-off)-vt; print(id,'sound begins %.4f s'%off,'| picture shift',best,'agreement %.2f'%cc,'| lips minus voice: mean %+.1f ms, worst %+.1f ms'%(e[20:].mean()*1000,e[20:][np.abs(e[20:]).argmax()]*1000))
    T=(np.arange(len(dark))+.5)/60-off; P=[(s,e_) for p,s,e_,w in PH[id]['p'] if p in 'pbm']; print('  m b p:',[round(float(dark[(T>s-.005)&(T<e_+.005)].min()),2) if ((T>s-.005)&(T<e_+.005)).any() else None for s,e_ in P],' open vowels:',[round(float(dark[(T>s)&(T<e_)].max()),2) for p,s,e_,w in PH[id]['p'] if p[0] in 'ɑæɔaʌ' and ((T>s)&(T<e_)).any()])
cv2.imwrite(f'{S}/v2.jpg',np.hstack([I[len(I)//2],cv2.rectangle(I[len(I)//3].copy(),(xx-50,yy-38),(xx+50,yy+38),(0,255,0),1)]))

"""Every recorded line, sound by sound: when each phoneme begins and ends. The words are known (lines.json); a network that hears phonemes (wav2vec2, Apache 2.0) says how likely each is at every moment; the best way through both is the answer.
   align.py <voice folder> <lines.json> <out.json> [id,id..]"""
import sys,json,os,re,subprocess,numpy as np,torch
from concurrent.futures import ThreadPoolExecutor
import espeakng_loader
from phonemizer.backend.espeak.wrapper import EspeakWrapper
EspeakWrapper.set_library(espeakng_loader.get_library_path()); EspeakWrapper.set_data_path(espeakng_loader.get_data_path())
from phonemizer.backend import EspeakBackend
from phonemizer.separator import Separator
from transformers import Wav2Vec2ForCTC
V,L,O=sys.argv[1:4]; lines=json.load(open(L)); ids=sys.argv[4].split(',') if len(sys.argv)>4 else sorted(x[:-4] for x in os.listdir(V) if x.endswith('.mp3')); D=os.path.dirname(os.path.abspath(__file__))
voc=json.load(open(D+'/w2v/vocab.json')); torch.set_num_threads(4); net=Wav2Vec2ForCTC.from_pretrained(D+'/w2v').eval(); inv={i:k for k,i in voc.items()}; BL=voc['<pad>']; SPEC=[voc[k] for k in voc if k.startswith('<')]
be=EspeakBackend('en-gb',preserve_punctuation=False,with_stress=False); bu=EspeakBackend('en-us',preserve_punctuation=False,with_stress=False); sep=Separator(phone=' ',word=' | ',syllable='')
ALT={'əʊ':'oʊ','ɒ':'ɑː','ɜː':'ɜː','ɐ':'ɐ','eə':'ɛɹ','ɪə':'ɪɹ','ʊə':'ʊɹ','ɑ':'ɑː','ɔ':'ɔː','iə':'iə','aɪə':'aɪə','aʊə':'aʊɚ','r':'ɹ','g':'ɡ','ɫ':'l','ʌ':'ʌ','a':'æ','e':'ɛ','o':'oʊ','i':'i','u':'uː'}
def toks(t,b):
    o=[]; s=b.phonemize([t],separator=sep,strip=True)[0]
    for w in s.split('|'):
        P=[]
        for p in w.split():
            p=p.replace('ˈ','').replace('ˌ','').replace('̩',''); q=p if p in voc else ALT.get(p)
            if q in voc: P.append(voc[q]); continue
            i=0
            while i<len(p): # longest pieces the network knows
                for n in (3,2,1):
                    r=p[i:i+n]; r=r if r in voc else ALT.get(r,'')
                    if r in voc: P.append(voc[r]); i+=n; break
                else: i+=1
        if P: o.append(P)
    return o
def wav(k): a=np.frombuffer(subprocess.run(['ffmpeg','-v','error','-i',f'{V}/{k}.mp3','-ac','1','-ar','16000','-f','f32le','-'],capture_output=True).stdout,'f4'); return a
def hear(a):
    x=np.pad(a,(1600,1600)); x=(x-x.mean())/(x.std()+1e-7); o=[]
    with torch.no_grad(): z=net(torch.tensor(x)[None]).logits[0]
    return torch.log_softmax(z,-1).numpy()
def fit(E,W):
    """states: between words (and at both ends) silence or any other sound (a laugh, a breath); inside a word blank may stand between phonemes"""
    T=len(E); S=[('gap',-1,-1)]
    for w,P in enumerate(W):
        for i,p in enumerate(P): S.append(('ph',p,w)); S.append(('bl',p,w) if i<len(P)-1 else ('gap',-1,w))
    n=len(S); keep=np.ones(E.shape[1],bool); keep[SPEC]=False; noise=E[:,keep].max(1)-3.2; sil=E[:,BL]; em=np.empty((T,n))
    for j,(k,p,w) in enumerate(S): em[:,j]=E[:,p] if k=='ph' else sil if k=='bl' else np.maximum(sil,noise)
    D=np.full((T,n),-1e9); B=np.zeros((T,n),'i2'); D[0,0]=em[0,0]; D[0,1]=em[0,1]
    for t in range(1,T):
        c=np.full((3,n),-1e9); c[0]=D[t-1]; c[1,1:]=D[t-1,:-1]
        sk=np.full(n,-1e9); sk[2:]=D[t-1,:-2]
        for j in range(3,n,2): # phoneme straight after phoneme, unless they are the same
            if S[j-2][1]==S[j][1]: sk[j]=-1e9
        sk[0::2]=-1e9; c[2]=sk; b=c.argmax(0); D[t]=c[b,np.arange(n)]+em[t]; B[t]=b
    j=n-1 if D[-1,n-1]>D[-1,n-2] else n-2; score=D[-1,j]/T; path=[j]
    for t in range(T-1,0,-1): j-=B[t,j]; path.append(j)
    return S,np.array(path[::-1]),score
def one(k,a,E):
    x=lines[k][1]; x=re.sub(r'\bAsa\b','Acer',x) if 0 else x; best=None
    for b in (be,bu):
        W=toks(x.replace('—',', ').replace('…','... ').replace('Asa','Eyssa'),b)
        if not W: continue
        r=fit(E,W)
        if best is None or r[2]>best[2]: best=(*r,W)
    S,P,sc,W=best; hop=.02; off=-.1+.0125; keep=np.ones(E.shape[1],bool); keep[SPEC]=False; R=E[:,keep]; col=np.cumsum(keep)-1
    seg=[]
    for j,(kd,p,w) in enumerate(S):
        if kd=='ph': t=np.nonzero(P==j)[0]; seg.append([p,w,t[0],t[-1]] if len(t) else None)
    seg=[s for s in seg if s]; o=[]
    for i,s in enumerate(seg): # where one sound hands over to the next: the network's own doubt between the two, blanks left out
        s.append(None); s.append(None)
    lvl=level(a)
    for s,n in zip(seg,seg[1:]):
        g=n[2]-s[3]; lo,hi=s[3],n[2]
        if g>4 and s[1]!=n[1]: # silence between two words, or only a vowel held long?
            i0,i1=[int(max(0,(q*hop+off)/.005)) for q in (lo+1,hi)]; w=lvl[i0:i1]; pk=min(lvl[max(0,i0-16):i0+4].max(),lvl[i1-4:i1+20].max()) if i1+4<len(lvl) else 1
            if len(w)>8 and np.convolve(w,np.ones(8)/8,'valid').min()<pk*.085: continue
        if g<=1: c=float(hi)
        else: d=np.cumsum(R[lo:hi+1,col[s[0]]]-R[lo:hi+1,col[n[0]]]); c=lo+int(d.argmax())+1.
        c=min(max(c,lo+.5),hi+.5); s[5]=c; n[4]=c
    for s in seg:
        b=s[4] if s[4] is not None else s[2]-start(lvl,s[2]*hop+off,-1)/hop; e=s[5] if s[5] is not None else s[3]+1+start(lvl,(s[3]+1)*hop+off,1)/hop; o.append([inv[s[0]],round(max(0,b*hop+off),3),round(min(len(a)/16000,e*hop+off),3),int(s[1])])
    for x,y in zip(o,o[1:]):
        if y[1]<x[2]: m=round((x[2]+y[1])/2,3); x[2]=m; y[1]=m
    return {'p':o,'s':round(float(sc),3)}
def level(a): n=80; m=len(a)//n; return np.sqrt((a[:m*n].reshape(m,n)**2).mean(1)+1e-12) # 5 ms
def start(l,t,d): # from the first certain moment outwards to where the sound really begins or ends
    i=int(np.clip(t/.005,0,len(l)-1)); pk=l[max(0,i-20):i+20].max(); k=0
    while k<(24 if d>0 else 20) and 0<i+d*(k+1)<len(l)-1 and l[i+d*(k+1)]>pk*.10: k+=1
    return k*.005
if __name__=='__main__':
    with ThreadPoolExecutor(4) as ex: A=dict(zip(ids,ex.map(wav,ids)))
    R=json.load(open(O)) if os.path.exists(O) else {}
    for i,k in enumerate(ids):
        if k in R and len(sys.argv)<5: continue
        if not lines[k][1].strip(): continue
        R[k]=one(k,A[k],hear(A[k])); 
        if i%20==0: print(i,k,R[k]['s'],flush=True); json.dump(R,open(O,'w'),ensure_ascii=False)
    json.dump(R,open(O,'w'),ensure_ascii=False); print('done',len(R))

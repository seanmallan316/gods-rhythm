"""How long each sound is really held. align.py (phones.py) finds every sound but marks a vowel only where it is surest; here a second network (Charsiu,
github.com/lingjzhu/charsiu, MIT), which names the sound of every hundredth of a second, sets the borders. Order and words stay as they are.
   lengths.py <voice folder> <phones in.json> <out.json> <network folder> [id,id..]"""
import sys,json,subprocess,numpy as np,torch
from concurrent.futures import ThreadPoolExecutor
from transformers import Wav2Vec2ForCTC
V,I,O,N=sys.argv[1:5]; PH=json.load(open(I)); ids=sys.argv[5].split(',') if len(sys.argv)>5 else sorted(PH); torch.set_num_threads(4)
net=Wav2Vec2ForCTC.from_pretrained(N+'/en_w2v2_fc_10ms').eval(); voc=json.load(open(N+'/tokenizer_en_cmu/vocab.json'))
# what the first network heard -> what the second calls it; some are two sounds for the mouth
M={'iː':['i:IY IH'],'i':['i:IY IH'],'ɪ':['ɪ:IH IY AH EH'],'ᵻ':['ɪ:IH AH'],'y':['i:IY'],'yː':['i:IY'],'e':['e:EH EY'],'eː':['e:EY'],'eɪ':['eɪ:EY'],'ɛ':['ɛ:EH AE'],'ɛː':['ɛ:EH'],'ɛɹ':['ɛ:EH EY','ɹ:R ER'],'æ':['æ:AE EH AH'],'a':['æ:AE AA'],'aː':['ɑ:AA'],'ɑ':['ɑ:AA AO AH'],'ɑː':['ɑ:AA AO AH'],'ɑːɹ':['ɑ:AA','ɹ:R ER'],'ɒ':['ɔ:AA AO'],'ɔ':['ɔ:AO AA OW'],'ɔː':['ɔ:AO AA OW'],'ɔːɹ':['ɔ:AO OW','ɹ:R ER'],'oːɹ':['ɔ:AO OW','ɹ:R ER'],'ʌ':['ʌ:AH AA'],'ɐ':['ʌ:AH AA AE'],'ə':['ə:AH IH EH AE UH ER'],'ɚ':['ɚ:ER R'],'ɜː':['ɜː:ER R'],'ɜ':['ɜː:ER'],'ʊ':['ʊ:UH UW AH'],'ʊɹ':['ʊ:UH AO UW','ɹ:R ER'],'u':['uː:UW UH'],'uː':['uː:UW UH'],'o':['oʊ:OW AO'],'oː':['oʊ:OW AO'],'oʊ':['oʊ:OW AO'],'əʊ':['oʊ:OW AO AH'],'aɪ':['aɪ:AY'],'aʊ':['aʊ:AW'],'ɔɪ':['ɔɪ:OY'],'aɪə':['aɪ:AY','ə:AH ER'],'aɪɚ':['aɪ:AY','ɚ:ER R'],'aʊɚ':['aʊ:AW','ɚ:ER R'],'iə':['i:IY IH','ə:AH ER'],'ɪɹ':['ɪ:IH IY','ɹ:R ER'],'əl':['ə:AH UH','l:L'],'ju':['j:Y','uː:UW'],
 'p':['p:P'],'b':['b:B P'],'m':['m:M'],'f':['f:F'],'v':['v:V F'],'θ':['θ:TH'],'ð':['ð:DH TH D'],'t':['t:T D'],'d':['d:D T'],'n':['n:N'],'n̩':['ə:AH','n:N'],'l̩':['ə:AH','l:L'],'ɾ':['ɾ:T D'],'ʔ':['ʔ:T K [SIL]'],'l':['l:L'],'ɫ':['l:L'],'s':['s:S Z'],'z':['z:Z S'],'ʃ':['ʃ:SH'],'ʒ':['ʒ:ZH SH'],'tʃ':['tʃ:CH'],'dʒ':['dʒ:JH CH'],'ɹ':['ɹ:R ER'],'r':['ɹ:R ER'],'w':['w:W'],'j':['j:Y'],'k':['k:K'],'ɡ':['ɡ:G K'],'ŋ':['ŋ:NG N'],'x':['k:K'],'h':['h:HH']}
VOW=set('iɪeɛæɑɔʌəɜɚʊuoa'); HOP=.01; OFF=.0075 # a picture of the sound is centred .0125 s after its beginning; its border lies half a step before
def wav(k): return np.frombuffer(subprocess.run(['ffmpeg','-v','error','-i',f'{V}/{k}.mp3','-ac','1','-ar','16000','-f','f32le','-'],capture_output=True).stdout,'f4')
def one(k,a):
    x=np.pad(a,(1600,1600)); x=(x-x.mean())/(x.std()+1e-7)
    with torch.no_grad(): L=torch.log_softmax(net(torch.tensor(x)[None]).logits[0],-1).numpy()
    L=L[10:]; L=L[:int(len(a)/160)+1]; T=len(L); S=[]; P=PH[k]['p'] # states: [name, columns, earliest, latest, least length, word, silence?]
    un=set(); 
    for i,(p,s,e,w) in enumerate(P):
        if i==0 or P[i-1][3]!=w: S.append(['',[0],-1e9,1e9,0,w,True])
        q=M.get(p); 
        if q is None: un.add(p); q=['ə:AH']
        n=len(q)
        for j,z in enumerate(q):
            nm,c=z.rsplit(':',1); long_=nm[0] in VOW; S.append([nm,[voc[y] for y in c.split()],s+(e-s)*j/n-.14,s+(e-s)*j/n+(.14 if j==0 else .22),3 if long_ else 2,w,False])
    S.append(['',[0],-1e9,1e9,0,-1,True]); n=len(S); em=np.empty((T,n)); tt=np.arange(T)*HOP+OFF
    for j,z in enumerate(S): b=L[:,z[1]]; em[:,j]=np.maximum(b[:,0],(b[:,1:].max(1)-.7) if b.shape[1]>1 else -99); em[:,j]=np.maximum(em[:,j],-7.)
    cs=np.vstack([np.zeros(n),np.cumsum(em,0)]); INF=-1e9 # segments: best way to have finished state j at time t
    D=np.full((n,T+1),INF); B=np.zeros((n,T+1),int); prev=np.full(T+1,INF); prev[0]=0
    for j,z in enumerate(S):
        st=prev.copy(); t0=np.arange(T+1)*HOP+OFF; 
        if not z[6]: st[(t0<z[2])|(t0>z[3])]=INF
        m=z[4]; best=INF; bi=0; run=st-cs[:,j]
        for t in range(T+1):
            u=t-m
            if u>=0 and run[u]>best: best=run[u]; bi=u
            if best>INF/2: D[j,t]=best+cs[t,j]; B[j,t]=bi
        prev=D[j]
    if prev[T]<INF/2: return None,un,0
    o=[]; t=T
    for j in range(n-1,-1,-1):
        b=B[j,t]; 
        if not S[j][6]: o.append([S[j][0],round(max(0,b*HOP+OFF-(0 if b else OFF)),3),round(min(len(a)/16000,t*HOP+OFF),3),S[j][5]])
        t=b
    return o[::-1],un,prev[T]/T
if __name__=='__main__':
    with ThreadPoolExecutor(4) as ex: A=dict(zip(ids,ex.map(wav,ids)))
    R={}; un=set(); bad=[]
    for i,k in enumerate(ids):
        o,u,sc=one(k,A[k]); un|=u
        if o is None: bad.append(k); o=PH[k]['p']
        R[k]={'p':o,'s':round(float(sc),3)}
        if i%40==0: print(i,k,R[k]['s'],flush=True)
    json.dump(R,open(O,'w'),ensure_ascii=False); print('done',len(R),'not known',un,'kept as they were',bad)

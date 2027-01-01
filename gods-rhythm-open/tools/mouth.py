#!/usr/bin/env python3
"""What the mouth does in every spoken line: game/people/mouths.bin and mouths.json.
tools/phones.json says when every sound begins and ends (tools/phones.py hears which sounds there are, tools/lengths.py sets their borders; within about
a hundredth of a second of the raw wave). Here each sound becomes a shape of jaw, lips and tongue, and the shapes flow into each other as they do in
speech: a strong sound pulls its neighbours along, lips round before the oo is heard, and m b p, f v always close in time.
Eight bytes, sixty times a second: jaw, wide, round, pressed, lip under teeth, upper lip up, lower lip down, tongue.   tools/mouth.py"""
import os,json,subprocess,numpy as np
from concurrent.futures import ThreadPoolExecutor
R=os.path.dirname(os.path.dirname(os.path.abspath(__file__))); V=R+'/game/audio/voice/'; FPS=60; PH=json.load(open(R+'/tools/phones.json')); MOOD=json.load(open(R+'/tools/voice_moods.json'))
#            jaw  wide round press tuck lift drop tongue | strength
S={'i':     (.15, .90, .00, 0, 0, .35, .50, .35, 1.0), 'ɪ':(.27,.50,.00,0,0,.22,.38,.25,.8), 'e':(.36,.66,.00,0,0,.28,.42,.25,1.), 'ɛ':(.47,.46,.00,0,0,.26,.38,.10,1.), 'æ':(.70,.46,.00,0,0,.32,.38,.0,1.15),
 'ɑ':(.88,.06,.00,0,0,.18,.22,.0,1.2), 'ɔ':(.60,.00,.50,0,0,.12,.22,.0,1.1), 'ʌ':(.52,.10,.00,0,0,.15,.25,.0,.9), 'ə':(.30,.14,.05,0,0,.12,.22,.10,.5), 'ɜ':(.30,.00,.38,0,0,.22,.30,.20,.9), 'ʊ':(.24,.00,.66,0,0,.12,.20,.0,1.0), 'u':(.20,.00,1.0,0,0,.10,.16,.0,1.2), 'o':(.46,.00,.72,0,0,.10,.18,.0,1.1),
 'p':(.06,.05,.00,1,0,0,0,.0,1.4), 'f':(.13,.15,.00,0,1,.48,0,.0,1.4), 'θ':(.20,.20,.00,0,0,.22,.34,1.0,1.1), 't':(.17,.22,.00,0,0,.18,.34,.75,.75), 'l':(.30,.18,.00,0,0,.15,.30,.80,.8), 's':(.07,.42,.00,0,0,.34,.58,.15,1.1), 'ʃ':(.09,.00,.58,0,0,.52,.62,.10,1.2),
 'ɹ':(.20,.00,.55,0,0,.24,.28,.20,.9), 'w':(.10,.00,1.0,0,0,.06,.10,.0,1.3), 'j':(.14,.66,.00,0,0,.28,.42,.35,.9), 'k':(.28,.16,.00,0,0,.15,.28,.0,.45), 'h':(.34,.12,.00,0,0,.12,.22,.0,.2)}
MAP={'iː':'i','i':'i','iə':'iə','ɪ':'ɪ','ᵻ':'ɪ','y':'i','yː':'i','e':'e','eː':'e','eɪ':'eɪ','ɛ':'ɛ','ɛː':'ɛ','ɛɹ':'ɛɹ','æ':'æ','a':'æ','aː':'ɑ','ɑ':'ɑ','ɑː':'ɑ','ɑːɹ':'ɑɹ','ɒ':'ɔ','ɔ':'ɔ','ɔː':'ɔ','ɔːɹ':'ɔɹ','oːɹ':'ɔɹ','ʌ':'ʌ','ɐ':'ʌ','ə':'ə','ɚ':'ɜ','ɜː':'ɜ','ɜ':'ɜ','ʊ':'ʊ','ʊɹ':'ʊɹ','u':'u','uː':'u','o':'o','oː':'o','oʊ':'oʊ','əʊ':'oʊ','aɪ':'ɑɪ','aɪə':'ɑɪə','aɪɚ':'ɑɪɜ','aʊ':'ɑʊ','aʊɚ':'ɑʊɜ','ɔɪ':'ɔɪ','ɪɹ':'ɪɹ','əl':'əl',
 'p':'p','b':'p','m':'p','f':'f','v':'f','θ':'θ','ð':'θ','t':'t','d':'t','n':'t','ɾ':'t','ʔ':'k','l':'l','ɫ':'l','s':'s','z':'s','ʃ':'ʃ','ʒ':'ʃ','tʃ':'ʃ','dʒ':'ʃ','ɹ':'ɹ','r':'ɹ','w':'w','j':'j','k':'k','ɡ':'k','ŋ':'k','x':'k','h':'h','n̩':'t','l̩':'l','ju':'ju'}
VOW=set('iɪeɛæɑɔʌəɜʊuo')
def one(k):
    a=np.frombuffer(subprocess.run(['ffmpeg','-v','error','-i',V+k+'.mp3','-ac','1','-ar','16000','-f','f32le','-'],capture_output=True).stdout,'f4'); T=len(a)/16000; n=int(T*FPS)+2; t=np.arange(n)/FPS; h=160; m=len(a)//h; rm=np.sqrt((a[:m*h].reshape(m,h)**2).mean(1)+1e-12); dB=20*np.log10(rm/np.percentile(rm,95)); lv=np.interp(t,(np.arange(m)+.5)*h/16000,np.clip((dB+32)/32,0,1.25))
    ev=[]; miss=set(); P=PH.get(k,{}).get('p',[])
    for p,s,e,w in P:
        q=MAP.get(p)
        if q is None: miss.add(p); q='ə'
        c=list(q); g=.46 if len(c)==2 and c[1]!='ə' else 1./len(c); cuts=[s+(e-s)*(0 if i==0 else g if len(c)==2 else i/len(c)) for i in range(len(c))]+[e]
        for i,x in enumerate(c): ev.append([x,cuts[i],cuts[i+1],w])
    Y=np.zeros((n,8)); D=np.full(n,.06) # the mouth at rest pulls a little, always
    for i,(x,s,e,w) in enumerate(ev):
        v=np.array(S[x][:8],float); st=S[x][8]; d=e-s; vow=x in VOW; lead=.050 if x in 'uwoʊ' else .034; rise=.056 if vow else .042; mid0,mid1=s+min(.30*d,.035)-lead*.5,e-min(.30*d,.035)-.010
        if mid1<mid0: mid0=mid1=.5*(mid0+mid1)
        loud=float(np.clip(np.interp(.5*(s+e),t,lv),.25,1.25)); 
        if vow: v[0]*=(.66+.46*loud)*(.84+.16*min(1.,d/.09))
        if x=='h' and i+1<len(ev): v=np.array(S[ev[i+1][0]][:8],float)*.85; st=.5
        q=np.where(t<mid0,np.exp(-((mid0-t)/rise)**2*.9),np.where(t>mid1,np.exp(-((t-mid1)/(rise*1.05))**2*.9),1.))*st
        if x in 'pf': v[3:5]=0
        Y+=q[:,None]*v; D+=q
    Y/=D[:,None]
    for i,(x,s,e,w) in enumerate(ev): # lips that must meet do meet: shut from the first moment of the sound to its last
        if x not in 'pfθ': continue
        ch={'p':3,'f':4,'θ':7}[x]; r0,r1=(.058,.050) if x=='p' else (.060,.060); a0,a1=s-.004,max(s+.024,e-.012); q=np.clip(np.minimum((t-(a0-r0))/r0,((a1+r1)-t)/r1),0,1); q=q*q*(3-2*q); Y[:,ch]=np.maximum(Y[:,ch]*(1-q),q) if ch!=7 else np.maximum(Y[:,7],q)
    sil=np.ones(n,bool)
    for x,s,e,w in ev: sil[(t>s-.05)&(t<e+.05)]=False
    j=0
    while j<n: # a laugh, a gasp, a sob between the words
        if not sil[j]: j+=1; continue
        b=j
        while b<n and sil[b]: b+=1
        q=np.clip((lv[j:b]-.42)/.45,0,1); 
        if q.max()>.15 and b-j>5: w=np.minimum(np.minimum(np.arange(b-j),np.arange(b-j)[::-1])/5.,1.); Y[j:b,0]=np.maximum(Y[j:b,0],q*.50*w); Y[j:b,1]=np.maximum(Y[j:b,1],q*.40*w); Y[j:b,5]=np.maximum(Y[j:b,5],q*.25*w); Y[j:b,6]=np.maximum(Y[j:b,6],q*.25*w)
        j=b
    Y[-1]=0; return k,np.clip(np.round(Y*255),0,255).astype('u1'),miss,T
if __name__=='__main__':
    ks=sorted(x[:-4] for x in os.listdir(V) if x.endswith('.mp3')); J={}; B=bytearray(); ms=set(); tot=0
    with ThreadPoolExecutor(4) as ex:
        for k,y,m,T in ex.map(one,ks): J[k]={'o':len(B),'n':len(y),'e':MOOD.get(k,[[0,'tender']])}; B+=y.tobytes(); ms|=m; tot+=T
    open(R+'/game/people/mouths.bin','wb').write(bytes(B)); json.dump(J,open(R+'/game/people/mouths.json','w'),separators=(',',':'),ensure_ascii=False); print(len(J),'lines, %.0f s, %d KB'%(tot,len(B)/1024),'not known:',ms)

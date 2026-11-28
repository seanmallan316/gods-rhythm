def addcalc(v,t,s,mx,mn):
    if v==t: return v
    st=s*(t-v)
    if abs(st)>=mn:
        st=max(-mx,min(mx,st)); return v+st
    if st>0:
        v+=mn; return min(v,t)
    v-=mn; return max(v,t)
cuts={ # name: (mul,add,scale,max,min)  decel args order cLib_addCalc(&v,0,f20,f18,f1C)
 'cutA':(0.2,10,0.7,2.6,0.5),'cutF':(0.2,8,0.7,0.95,0.5),'cutR':(0.2,1,0.7,0.95,0.5),'cutL':(0.2,1,0.7,0.95,0.5),
 'cutEA':(0.2,15,0.7,4.0,0.5),'cutEB':(0.2,7,0.7,1.5,0.5)}
for n,(m,a,s,mx,mn) in cuts.items():
    for sp in (0,17):
        v=m*sp+a; d=0; f=0
        while v>0 and f<100:
            v=addcalc(v,0,s,mx,mn); d+=v; f+=1
        print(n,sp,round(m*sp+a,2),'dist~',round(d,1),'frames',f)

import math
def addCalc(v,t,scale,mx,mn):
    if v!=t:
        s=scale*(t-v)
        if s>=mn or s<=-mn:
            s=max(-mx,min(mx,s)); v+=s
        else:
            if s>0:
                v+=mn; v=min(v,t)
            else:
                v-=mn; v=max(v,t)
    return v
# accel normal
v=0;n=0
while v<17: v=min(17,v+3.5); n+=1
print("accel frames",n)
# decel normal (stick released): setNormalSpeedF target 0 -> branch dVar10(0) < v: maxstep=min(diff,2.5) >=1.8
v=17;n=0;d=0
while v>0:
    diff=v; ms=min(diff,2.5); ms=max(ms,1.8)
    v=addCalc(v,0,0.6,ms,1.8); n+=1; d+=v
print("decel frames",n,"dist",d)
# strafe
v=12;n=0
while v>0:
    ms=max(min(v,7.5),4.0); v=addCalc(v,0,0.5,ms,4.0); n+=1
print("strafe stop",n)
# slip
v=17*1.1;n=0;d=0
while v>0.001:
    v=addCalc(v,0,0.6,1.25,0.1875); n+=1; d+=v
print("slip frames",n,"dist",d)
def arc(vh,vy,g,name,vhfun=None):
    y=0;x=0;t=0;ymax=0
    while True:
        vy+=g; 
        if vhfun: vh=vhfun(vh)
        y+=vy;x+=vh;t+=1;ymax=max(ymax,y)
        if y<=0: break
    print(name,"airframes",t,"height",round(ymax,1),"dist",round(x,1))
a=11000/65536*2*math.pi
for sp in (17,9):
    L=sp*1.6
    arc(L*math.cos(a),L*math.sin(a),-2.5,"autojump flat sp%d"%sp,lambda vh:min(17,vh+0.4))
    print(" launch h",L*math.cos(a),"v",L*math.sin(a))
# autojump drop 300 below: time
L=27.2;vh=L*math.cos(a);vy=L*math.sin(a);y=0;x=0;t=0
while y>-300:
    vy+=-2.5; vh=min(17,vh+0.4); y+=vy;x+=vh;t+=1
print("autojump to -300: frames",t,"dist",round(x))
b=6200/65536*2*math.pi
arc(30*math.cos(b),30*math.sin(b),-2.4,"sidehop")
arc(22.5,19,-3.0,"backflip")
# turn: run turn 90 deg with stick 1, scale5 max3000 min100
def turn(target,scale,mx,mn):
    a=0;n=0
    while a!=target and n<200:
        diff=target-a; s=int(diff/scale)
        if abs(s)>mn:
            s=max(-mx,min(mx,s)); a+=s
        else:
            a+=mn if diff>=0 else -mn
            if (diff>=0 and target-a<=0) or (diff<0 and target-a>=0): a=target
        n+=1
    return n
print("run dir turn 90:",turn(16384,5,3000,100),"180-ish 0x7700:",turn(0x7700,5,3000,100))
print("waitturn 180:",turn(32767,30,15583,8000))
print("strafe dir 90:",turn(16384,6,3000,2000))
print("swim turn 90:",turn(16384,17,5000,1200))
# roll
print("roll speed max",0.5+17*1.5,"frames",19/1.1,"cancel",17/1.1,"dist", (0.5+17*1.5)*19/1.1)
# swim accel
v=0;n=0
while v<18: v=min(18,v+3);n+=1
print("swim accel frames",n)
v=18;n=0
while v>0:
    ms=max(min(v,2.0),0.5); v=addCalc(v,0,0.02,ms,0.5); n+=1
print("swim stop frames",n)
def turn_to(target,scale,mx,mn,tol):
    a=0;n=0
    while abs(target-a)>tol:
        diff=target-a; s=int(diff/scale)
        if abs(s)>mn: s=max(-mx,min(mx,s)); a+=s
        else: a+=mn
        n+=1
    return n
print("run 90 within 5deg:",turn_to(16384,5,3000,100,910),"shape:",turn_to(16384,5,6000,200,910))
print("run 160 within 5deg:",turn_to(29127,5,3000,100,910))

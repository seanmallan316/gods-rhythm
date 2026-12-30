# 20 surface layers: colour+height (rgba) and normal.xy+roughness+occlusion (rgba), 512 px
import cv2,numpy as np
T='/tmp/phx/tex/'
hx=lambda s:np.array([int(s[i:i+2],16) for i in (1,3,5)],'f4')/255
# layer: source, target average colour, how strongly to pull toward it, contrast
L=[('forrest_ground_01','#5c8a35',.80,1.05),('coast_sand_01','#d2b07c',.85,1.0),('stony_dirt_path','#7d5a3c',.65,.85),('rock_wall_10','#7d746c',.75,1.0),('medieval_blocks_05','#62606f',.85,1.0),('snow_02','#dfe9f5',.9,.55),('marble_rock_02','#8fc6ea',.95,.9),('thatch_roof_angled','#b08a4e',.9,1.0),('mossy_stone_wall','#66756a',.6,1.0),('medieval_blocks_05','#3c3848',.92,.9),('white_plaster_rough_01','#e8d8b8',.96,.5),('wood_table_worn','#8a5a38',.7,1.15),('brown_planks_03','#9a6c46',.88,1.0),('forest_leaves_02','#8f7434',.5,.95),('bark_brown_02','#7a6048',.65,1.0),('mossy_cobblestone','#7f7a6c',.6,1.0),('roof_slates_02','#5a5a70',.8,1.0),('rock_face_03','#8b7a6a',.75,1.0),('damp_beach_sand_02','#a88a5e',.9,.7),('coral_ground_02','#b79a78',.6,.9)]
A=[];B=[]
def sq(p,g=1):
    a=cv2.imread(T+p); a=cv2.resize(a,(512,512),interpolation=cv2.INTER_AREA).astype('f4')/255; return a
for s,c,k,ct in L:
    d=sq(s+'_c.jpg')[...,::-1]; n=sq(s+'_n.jpg')[...,::-1]; a=sq(s+'_a.jpg')[...,::-1]; h=sq(s+'_h.jpg')[...,0]; h=(h-h.min())/(np.ptp(h)+1e-6)
    if 0: # keep the plaster grain, lose the damaged patches
        n=.35*(n-.5)+.5; a=a*.4+.6
    low=np.stack([cv2.GaussianBlur(np.tile(d[...,i],(3,3)),(0,0),70)[512:1024,512:1024] for i in range(3)],-1); d=np.clip(d/np.maximum(low,.02)*low.mean((0,1))*.6+d*.4,0,1)  # even out big blotches so it can repeat
    l=d@[.3,.55,.15]; t=hx(c)**1; m=d.mean((0,1)); col=(d-m)*ct; tl=(l-l.mean())*ct; tinted=t*(1+tl[...,None]/max(l.mean(),.1)*.85); d=np.clip(tinted*k+(m+col)*(1-k),0,1)
    # a painter's hand: flatten tiny noise, keep edges
    p=cv2.bilateralFilter((d*255).astype('u1'),7,26,5).astype('f4')/255; d=p*.6+d*.4
    A.append(np.dstack([d,h])); B.append(np.dstack([n[...,0],n[...,1],a[...,1],a[...,0]]))
cv2.imwrite('/tmp/phx/surf_c.png',(np.vstack(A)[...,[2,1,0,3]]*255).astype('u1')); 
def save(X,f,q):
    g=[np.hstack(X[i:i+5]) for i in range(0,20,5)]; G=np.vstack(g); return G
C=save(A,0,0); N=save(B,0,0); O='/home/user/gods-rhythm/gods-rhythm-2d/game/assets/'
w=lambda f,x,q:cv2.imwrite(O+f,(x*255).round().astype('u1')[...,::-1],[cv2.IMWRITE_WEBP_QUALITY,q])
w('surf_c.webp',C[...,:3],82); w('surf_n.webp',np.dstack([N[...,0],N[...,1],C[...,3]]),84); w('surf_r.webp',cv2.resize(np.dstack([N[...,2],N[...,3],C[...,3]]),None,fx=.5,fy=.5,interpolation=cv2.INTER_AREA),80)
cv2.imwrite('/tmp/phx/packed.jpg',cv2.resize((C[...,2::-1]*255).astype('u1'),None,fx=.6,fy=.6,interpolation=cv2.INTER_AREA))

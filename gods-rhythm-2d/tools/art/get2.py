import json,subprocess,concurrent.futures as cf,cv2,numpy as np
def J(u): return json.loads(subprocess.run(['curl','-sS','-m','30','-A','game-build',u],capture_output=True,text=True).stdout)
N="island_tree_01 island_tree_02 fir_tree_01 pine_tree_01 fern_02 shrub_01 shrub_02 shrub_03 grass_medium_01 grass_medium_02 grass_bermuda_01 tree_small_02 jacaranda_tree searsia_lucida flower_gazania celandine_01 dandelion_01 nettle_plant pachira_aquatica_01 weed_plant_02 moss_01".split(); out=[]
def f(n):
    d=J('https://api.polyhaven.com/files/'+n); r=[]
    g=d['gltf']['1k']['gltf']; 
    for k,v in g['include'].items():
        if k.endswith(('jpg','png')) and any(s in k for s in ('diff','alpha','opacity')): p='lf/'+n+'__'+k.split('/')[-1]; subprocess.run(['curl','-sS','-m','60','-o',p,v['url']]); r.append(p)
    return n,r
with cf.ThreadPoolExecutor(8) as ex: R=list(ex.map(f,N))
C=[]
for n,r in R:
    for p in r:
        a=cv2.imread(p,-1)
        if a is None: continue
        if a.ndim==2: a=cv2.cvtColor(a,8)
        if a.dtype!=np.uint8: a=(a/256).astype('u1')
        if a.shape[2]==4: k=a[...,3:]/255.; a=(a[...,:3]*k+np.array([200,120,200])*(1-k)).astype('u1')
        a=cv2.resize(a,(240,240)); cv2.putText(a,p[3:35],(2,12),0,.36,(0,0,255),1); cv2.putText(a,p[35:],(2,26),0,.36,(0,0,255),1); C.append(a)
while len(C)%8: C.append(C[0]*0)
cv2.imwrite('lf.jpg',np.vstack([np.hstack(C[i:i+8]) for i in range(0,len(C),8)])); print(len(C))

import json,base64,subprocess,sys,time,cv2
from concurrent.futures import ThreadPoolExecutor as T
C='/tmp/claude-0/-home-user-gods-rhythm/3962c819-c054-5b0f-84ea-b0ae0251e579/scratchpad/old/docs/concept-art/characters/'
H=['-H','Authorization: Bearer msy_dummy_api_key_for_proxy','-H','content-type: application/json']; B='https://api.meshy.ai/openapi/v1/image-to-image'
F=dict(darach='darach_forest_clydesdale.jpg',neve='neve_arctic_axolotl.jpg',rimewing='rimewing_snow_leopard_griffin.png',purr='starlight_purr_pet.png')
D=dict(darach='the forest spirit draft horse of bark, moss and leaves with glowing green veins, small twig antlers and leafy mane',neve='the ice axolotl creature with feathery gill fronds, icy back fins and glowing cyan veins',rimewing='the snow leopard griffin with an eagle-beaked snow leopard head, thick spotted fur and blue-grey feathered wings',purr='the starry night kitten with golden stars in dark blue fur, cream chest and paws, golden star on its chest and star-tipped tail')
P=dict(darach='tail hanging straight back, clear of the legs',neve='long tail held straight out behind, level',rimewing='both wings spread straight out sideways, flat and level, fully open, tail straight back',purr='standing on all four paws, tail straight back and level')
def uri(p):
    i=cv2.imread(p); k=min(1,1536/max(i.shape[:2])); i=cv2.resize(i,None,fx=k,fy=k,interpolation=3); return 'data:image/jpeg;base64,'+base64.b64encode(cv2.imencode('.jpg',i,[1,93])[1]).decode()
def go(n,v):
    out=f'{n}_{v}.png'; view={'side':'exact side view facing left, orthographic','front':'exact front view facing the camera, orthographic','q':'three-quarter front view, slightly from above'}[v]
    pr=f"Character model reference for 3D sculpting: {D[n]} from the reference sheet, same colours and details. {view}. Neutral standing pose like a museum mount: all four legs straight down, apart and clearly separated, feet flat on the ground, head raised looking straight ahead, mouth closed, eyes open, {P[n]}. The whole animal in frame, plain white background, even soft light, no text, no labels, no base, no rock, no sparkles."
    b=dict(ai_model='nano-banana-pro',prompt=pr,reference_image_urls=[uri(C+F[n])]+([uri(f'{n}_side.png')] if v!='side' else [])); json.dump(b,open(out+'.json','w'))
    r=json.loads(subprocess.run(['curl','-sS','-m','60','-X','POST',*H,'-d','@'+out+'.json',B],capture_output=True,text=True).stdout)
    if 'result' not in r: print(n,v,r); return
    t=time.time()
    while time.time()-t<100:
        d=json.loads(subprocess.run(['curl','-sS','-m','20',*H,B+'/'+r['result']],capture_output=True,text=True).stdout)
        if d['status']=='SUCCEEDED': subprocess.run(['curl','-sS','-m','60','-o',out,d['image_urls'][0]]); print(n,v,'ok'); return
        if d['status']=='FAILED': print(n,v,d.get('task_error')); return
        time.sleep(4)
    print(n,v,'slow',r)
with T(4) as x: list(x.map(lambda a:go(*a),[(n,sys.argv[1]) for n in (sys.argv[2:] or F)]))

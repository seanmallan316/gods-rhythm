import json,base64,subprocess,sys,time,cv2,os
from concurrent.futures import ThreadPoolExecutor as T
H=['-H','Authorization: Bearer msy_dummy_api_key_for_proxy','-H','content-type: application/json']; A='https://api.meshy.ai/openapi/v1/'
D=dict(
 blade="The Ember Blade, a hero's one-handed longsword: broad double-edged blade of dark pattern-welded damascus steel with swirling folded grain, bright honed edges with tiny nicks, a deep fuller filled with glowing orange ember runes; thick cast bronze-gold crossguard shaped like two spread wings with engraved feathers; grip wrapped in worn dark brown leather with twisted copper wire; round bronze pommel set with a faceted fire opal",
 axe="The Woodcutter's axe, a sturdy one-handed bearded axe: heavy hand-forged iron head with visible hammer marks, dark forge scale, bright sharpened edge, etched Celtic knotwork on the cheek, small iron wedge and rivets; gently curved ash wood haft with rich grain, carved spiral grooves and scratches; dark leather wrapping with stitches around the grip; iron cap at the end",
 spear="The Tide Spear, a long war spear: leaf-shaped blade of polished sea-green bronze with verdigris in the recesses and engraved waves, two small curved side fins like a fish, a glowing turquoise gem set at the base of the blade in a carved spiral shell; long pale driftwood shaft with weathered grain, bound at three places with tarred rope and bronze rings, a short cord with two pearls and a small shell; pointed bronze butt cap",
 hammer="The Frost Maul, a mighty one-handed war hammer: massive square head carved of dark blue-grey granite with chipped edges, thick engraved silver bands with Norse knotwork, both striking faces capped with cracked glacial ice glowing pale blue from within, frost crystals creeping over the stone; thick dark oak haft with deep grain, iron studs, grey fur and leather wrapping at the grip, silver ring pommel",
 staff="Teodor's staff, a living wooden wizard staff: tall slender shaft of two thick roots twisted together, rich brown bark with moss in the cracks and polished worn spots, the roots open at the top into an elegant open teardrop cage of curling branches holding a floating faceted glowing cyan crystal, a few small fresh green leaves, a thin glowing cyan thread winding round the shaft; leather wrapping in the middle for the hand")
def uri(p): i=cv2.imread(p); return 'data:image/jpeg;base64,'+base64.b64encode(cv2.imencode('.jpg',i,[1,94])[1]).decode()
def post(ep,b,tag): json.dump(b,open(tag+'.json','w')); return json.loads(subprocess.run(['curl','-sS','-m','90','-X','POST',*H,'-d','@'+tag+'.json',A+ep],capture_output=True,text=True).stdout)
def get(ep,i): return json.loads(subprocess.run(['curl','-sS','-m','20',*H,A+ep+'/'+i],capture_output=True,text=True).stdout)
def img(n):
    out=n+'.png'; pr=D[n]+". Game asset concept for 3D sculpting, realistic hand-crafted AAA fantasy weapon, extremely detailed materials with real depth, wear and engraving. The whole weapon standing perfectly vertical, head or tip at the top, exact front view, orthographic, centred, fully in frame with margin, plain light grey background, soft even studio light, no hand, no text, no shadow, no other objects."
    r=post('text-to-image',dict(ai_model='nano-banana-pro',prompt=pr,aspect_ratio='9:16'),n+'_i'); t=time.time()
    while 'result' in r and time.time()-t<100:
        d=get('text-to-image',r['result'])
        if d['status']=='SUCCEEDED': subprocess.run(['curl','-sS','-m','60','-o',out,d['image_urls'][0]]); print(n,'ok'); return
        if d['status']=='FAILED': print(n,d.get('task_error')); return
        time.sleep(4)
    print(n,r)
if __name__=='__main__':
    with T(5) as x: list(x.map(img,sys.argv[1:] or D))

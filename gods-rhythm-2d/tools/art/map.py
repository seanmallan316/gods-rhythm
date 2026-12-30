import json,subprocess,sys,time
exec(open('mk.py').read().split('F=dict')[0])
B='https://api.meshy.ai/openapi/v1/text-to-image'
def go(out,pr,ar='16:9'):
    b=dict(ai_model='nano-banana-pro',prompt=pr,aspect_ratio=ar); json.dump(b,open(out+'.json','w')); r=json.loads(subprocess.run(['curl','-sS','-m','60','-X','POST',*H,'-d','@'+out+'.json',B],capture_output=True,text=True).stdout); print(r); t=time.time()
    while 'result' in r and time.time()-t<100:
        d=json.loads(subprocess.run(['curl','-sS','-m','20',*H,B+'/'+r['result']],capture_output=True,text=True).stdout)
        if d['status']=='SUCCEEDED': subprocess.run(['curl','-sS','-m','60','-o',out,d['image_urls'][0]]); print('ok'); return
        if d['status']=='FAILED': print(d.get('task_error')); return
        time.sleep(4)
if __name__=='__main__': go('chart.png',"Hand-painted antique fantasy sea chart on warm aged parchment, rich watercolour and ink, very detailed, storybook quality, bird's eye view. A winding chain of islands across a wide sea: on the left one large island with a dark pine forest on its left, a flower meadow with one tall standing stone in the middle, a small thatched village beside a giant tree with rainbow-coloured leaves on its right, and a wooden dock with a small red and blue striped sailing ship; then open turquoise sea with a sea serpent's coils and sunken stone pillars; then a small green shrine island with one tall rock pillar; then a swirling dark storm wall with lightning over the sea; then a snowy mountain island with pines and a frozen lake; then a small grim grey stone fortress island with purple banners; then at far right a black rock island with a colossal pipe organ of tall pipes. A thin dotted golden route line links them. Ornate compass rose in the lower left, painted waves, tiny whales, decorative knotwork border. Absolutely no text, no letters, no words, no labels.")

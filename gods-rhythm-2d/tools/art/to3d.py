import json,subprocess,sys,os; sys.argv=[sys.argv[0]]+sys.argv[1:]
exec(open('mk.py').read().split('def go')[0])
J=json.load(open('jobs.json')) if os.path.exists('jobs.json') else {}
for n in sys.argv[1:] or F:
    if n in J: continue
    b=dict(image_urls=[uri(f'{n}_side.png'),uri(f'{n}_front.png')],ai_model='latest',should_texture=True,enable_pbr=False,should_remesh=True,topology='triangle',target_polycount=24000); json.dump(b,open('b.json','w'))
    r=json.loads(subprocess.run(['curl','-sS','-m','90',*H,'https://api.meshy.ai/openapi/v1/multi-image-to-3d','-d','@b.json'],capture_output=True,text=True).stdout); print(n,r)
    if 'result' in r: J[n]=r['result']; json.dump(J,open('jobs.json','w'))

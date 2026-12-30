from mk import *
J=json.load(open('jobs.json')) if os.path.exists('jobs.json') else {}
for n in sys.argv[1:] or D:
    if n not in J: r=post('image-to-3d',dict(image_url=uri(n+'.png'),ai_model='latest',should_texture=True,enable_pbr=True,should_remesh=True,topology='triangle',target_polycount=7000),n+'_3'); print(n,r); J[n]=r.get('result'); json.dump(J,open('jobs.json','w'))
t=time.time(); left=[n for n in J if not os.path.exists(n+'.glb')]
while left and time.time()-t<95:
    time.sleep(6)
    for n in list(left):
        d=get('image-to-3d',J[n])
        if d['status']=='SUCCEEDED': subprocess.run(['curl','-sS','-o',n+'.glb',d['model_urls']['glb']]); left.remove(n); print(n,'done',[list(q) for q in d.get('texture_urls',[])])
        elif d['status']=='FAILED': print(n,d.get('task_error')); left.remove(n)
print('left',left)

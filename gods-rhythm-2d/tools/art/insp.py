# orthographic pictures of each sculpt with a ruler, to place the joints
import bpy,sys,numpy as np,cv2
for n in sys.argv[1:]:
    bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.gltf(filepath=f'/tmp/phx/an/{n}.glb'); o=[o for o in bpy.data.objects if o.type=='MESH'][0]; me=o.data; me.calc_loop_triangles(); N=len(me.vertices); c=np.zeros(N*3,'f4'); me.vertices.foreach_get('co',c); M=np.array(o.matrix_world); c=c.reshape(-1,3)@M[:3,:3].T+M[:3,3]; p=np.stack([c[:,0],c[:,2],-c[:,1]],1); lo,hi=p.min(0),p.max(0); print(n,N,len(me.loop_triangles),lo.round(3),hi.round(3))
    im=[i for i in bpy.data.images if i.size[0]>0][0]; W,H=im.size; T=np.array(im.pixels[:],'f4').reshape(H,W,4)[:,:,:3]; uv=np.zeros(len(me.loops)*2,'f4'); me.uv_layers[0].data.foreach_get('uv',uv); uv=uv.reshape(-1,2); t=np.array([list(a.loops) for a in me.loop_triangles]); v=np.array([list(a.vertices) for a in me.loop_triangles]); col=T[(uv[t].mean(1)[:,1]%1*(H-1)).astype(int),(uv[t].mean(1)[:,0]%1*(W-1)).astype(int)]**.8
    np.savez(f'/tmp/phx/an/{n}.npz',p=p,v=v,col=col); out=[]
    for ax,sg,dep in ((2,1,0),(0,1,2),(2,-1,0)): # left side, front, right side
        S=620; k=S*.92/max(hi-lo); im2=np.full((S,S,3),255,'u1'); q=p[v]; d=q[:,:,dep].mean(1)*(1 if ax==0 else sg); 
        for i in np.argsort(d):
            a=q[i]; xy=np.stack([(a[:,ax]*(1 if ax==0 else -sg))*k+S/2,S*.96-(a[:,1]-lo[1])*k],1); 
            if ax==2: xy[:,0]=(-sg)*(a[:,2]-(lo[2]+hi[2])/2)*k+S/2
            cv2.fillConvexPoly(im2,(xy*8).round().astype('i4'),[int(c*255) for c in col[i][::-1].clip(0,1)],shift=3)
        c0=(lo[2]+hi[2])/2 if ax==2 else 0
        for g in np.arange(-1.2,1.21,.1):
            X=int(((-sg if ax==2 else 1)*(g-c0))*k+S/2); Y=int(S*.96-(g-lo[1])*k); m=abs(g*10%5)<.01 or abs(g*10%5-5)<.01
            if 0<X<S: cv2.line(im2,(X,0),(X,S),(200,200,255) if not m else (0,0,255),1); cv2.putText(im2,f'{g:.1f}',(X+1,10),0,.33,(0,0,200),1)
            if 0<Y<S: cv2.line(im2,(0,Y),(S,Y),(255,210,200) if not m else (255,0,0),1); cv2.putText(im2,f'{g:.1f}',(1,Y-1),0,.33,(200,0,0),1)
        out.append(im2)
    cv2.imwrite(f'/tmp/phx/an/{n}_o.png',np.hstack(out))

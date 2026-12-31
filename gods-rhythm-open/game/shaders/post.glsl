#[vertex]
#version 450
layout(location=0) out vec2 v; void main(){ v=vec2((gl_VertexIndex<<1)&2, gl_VertexIndex&2); gl_Position=vec4(v*2.0-1.0,0.0,1.0); }
#[fragment]
#version 450
// The end of the picture: lens, contact shade, glow, light in the air, tone, colour, frame.
layout(location=0) in vec2 v; layout(location=0) out vec4 o;
layout(set=0,binding=0) uniform sampler2D t; layout(set=0,binding=1) uniform sampler2D z; layout(set=0,binding=2) uniform sampler2D b; layout(set=0,binding=3) uniform sampler2D nzT; layout(set=0,binding=4) uniform sampler2D ry;
layout(set=0,binding=5,std140) uniform U { vec4 a; vec4 m; vec4 k; vec4 sun; vec4 rc; vec4 rw; vec4 s0; vec4 s1; vec4 s2; vec4 fx; vec4 mode; };
// a: size xy, near, focus.  m: dusk, storm, night, indoors.  k: under, time, exposure, saturation.  sun: uv, strength, aspect.  fx: flash, vignette, blur near, blur far.  mode: pass, mip x, mip y, drained
#define asp sun.w
float h1(vec2 p){ p=fract(p*vec2(.1031,.1030)); p+=dot(p,p.yx+33.33); return fract((p.x+p.y)*p.x*7.); } float ign(vec2 p){ return fract(52.9829*fract(dot(floor(p),vec2(.06711056,.00583715)))); }
float lin(vec2 u){ return a.z/max(textureLod(z,u,0.).r,1e-6); }
vec3 aces(vec3 x){ return clamp((x*(2.51*x+.03))/(x*(2.43*x+.59)+.14),0.,1.); }
// light under water: strands that fan out from the glare, thick and thin, never still
vec3 fan(vec2 uv, float near0){ vec3 s=vec3(0.); near0*=mix(.30,1.,smoothstep(.10,.92,uv.y)); float time=k.y; for(int i=0;i<3;i++){ vec4 S=i==0?s0:i==1?s1:s2; if(S.z<=.01) continue; float I=float(i); vec2 e=(uv-S.xy)*vec2(asp,1.); float r=length(e); float A=atan(e.x,-e.y); A+=.0042*sin(r*9.-time*1.3+A*7.)+.0020*sin(r*21.+time*1.9+I*2.); float dn=smoothstep(1.75,1.05,abs(A));
 float B=texture(nzT,vec2(A*.36+I*.37+time*.0062,time*.021+I*.2)).r, M=texture(nzT,vec2(A*1.05-time*.0105+I*.61,.31+time*.043)).g, f=texture(nzT,vec2(A*2.7+time*.017,.73-time*.061)).r, g=texture(nzT,vec2(A*6.1-time*.021,.17+time*.09)).g;
 float h=texture(nzT,vec2(A*11.3+time*.013,.51-time*.11)).r; float st=.16*smoothstep(.30,.66,B)+.42*smoothstep(.44,.82,M)*smoothstep(.34,.60,B+.12)+.95*pow(smoothstep(.42,.90,f),1.5)*smoothstep(.32,.62,M+.06)+.85*pow(smoothstep(.46,.92,g),1.6)*smoothstep(.34,.62,B+.10)+.45*pow(smoothstep(.50,.95,h),1.6)*smoothstep(.40,.62,M);
 float r0=(.02+.26*smoothstep(.45,.72,texture(nzT,vec2(A*1.7+I*.5,time*.05)).b))*step(.5,1.-I*.1), hd=smoothstep(r0,r0+.05,r); float ln=mix(2.3,6.4,texture(nzT,vec2(A*.8+3.,time*.03+I)).r); float br=.84+.16*sin(time*2.3+A*17.)+.75*(texture(nzT,vec2(A*1.6+I,r*.42-time*.13)).r-.5);
 vec3 c=mix(rc.rgb,rw.rgb,smoothstep(.05,.72,r)); s+=c*st*hd*exp(-r*ln)*dn*br*S.z*(i==0?1.:.75); s+=rc.rgb*(exp(-r*r*60.)*.62*(i==0?1.:.3)+exp(-r*4.2)*.17*(i==0?1.:.2))*S.z*(.9+.1*sin(time*3.1+I)); } return s*near0; }
void main(){
 int ps=int(mode.x+.5);
 if(ps==0){ o=vec4(max(texture(t,v).rgb,vec3(0.)),1.); return; }
 if(ps==1){ vec2 p=mode.yz; vec3 c=min(texture(t,v+p*vec2(.5,.5)).rgb,vec3(14.))+min(texture(t,v+p*vec2(-.5,.5)).rgb,vec3(14.))+min(texture(t,v+p*vec2(.5,-.5)).rgb,vec3(14.))+min(texture(t,v+p*vec2(-.5,-.5)).rgb,vec3(14.)); c*=.25; float l=max(c.r,max(c.g,c.b)); o=vec4(c*smoothstep(1.3,3.4,l)*.42,1.); return; }
 if(ps==2){ vec2 p=mode.yz; o=(texture(t,v+p)+texture(t,v-p)+texture(t,v+vec2(p.x,-p.y))+texture(t,v+vec2(-p.x,p.y)))*.25; return; }
 if(ps==3){ // the open sky round the sun, smeared outward: beams between leaves and roofs
  vec2 d=(sun.xy-v); float L=length(d*vec2(asp,1.)); vec2 st=d*min(1.,.80/max(L,.01))/20.; float ac=0.; float j=ign(gl_FragCoord.xy); for(int i=0;i<20;i++){ vec2 u=v+st*(float(i)+j); float q=all(greaterThan(u,vec2(0.)))&&all(lessThan(u,vec2(1.)))?step(textureLod(z,u,0.).r,.00002):.55; ac+=q*(1.-float(i)/26.); } ac/=13.; float gl=exp(-L*1.05); o=vec4(rc.rgb*ac*ac*gl*sun.z,1.); return; }
 float under=k.x, time=k.y; vec2 uv=v; if(under>.5) uv+=vec2(sin(v.y*26.+time*1.7),cos(v.x*22.+time*1.4))*.0016; vec2 rs=a.xy, px=1./rs; float d=lin(uv), fd=a.w, K=d/fd; float dusk=m.x, storm=m.y, night=m.z, indoor=m.w;
 float ncoc=smoothstep(.62,.26,K)*fx.z, fcoc=(smoothstep(3.0,12.,K)*.30+smoothstep(12.,80.,K)*.14)*fx.w; float b1=max(ncoc,fcoc)*(1.-indoor*.7); vec3 c=textureLod(t,uv,0.).rgb;
 if(b1>.05){ float r=b1*.0062; vec2 ar=vec2(1./asp,1.)*r; vec3 s=c*.6; float w=.6, a0=ign(gl_FragCoord.xy)*6.283; for(int i=0;i<10;i++){ float A=a0+float(i)*2.39996, q=sqrt((float(i)+.6)/10.); vec2 u=uv+vec2(cos(A),sin(A))*q*ar*1.4; float kk=lin(u)/fd; float ok=fcoc>ncoc?smoothstep(1.6,2.6,kk)+.03:1.; s+=min(textureLod(t,u,0.).rgb,vec3(6.))*ok; w+=ok; } c=s/w; }
 else { vec3 e=textureLod(t,uv+vec2(px.x,0),0.).rgb+textureLod(t,uv-vec2(px.x,0),0.).rgb+textureLod(t,uv+vec2(0,px.y),0.).rgb+textureLod(t,uv-vec2(0,px.y),0.).rgb; c=max(vec3(0),c+clamp((c-e*.25)*.55,-.12,.12)); }
 if(d<160.){ float a0=0., rj=ign(gl_FragCoord.xy); for(int i=0;i<10;i++){ float A=(float(i)+rj)*2.39996, q=(1.5+float(i)*1.7)*rs.y/620.*fd/d*1.2; float e=lin(uv+vec2(cos(A),sin(A))*px*q), f=d-e; a0+=smoothstep(.03,.25,f)*smoothstep(2.4,.4,f); } float ao=1.-a0/10.*.62; c*=mix(pow(vec3(ao),vec3(1.15,1.,.68)),vec3(1.),clamp(dot(c,vec3(.3))*.35,0.,.6)); }
 if(sun.z>.01) c+=texture(ry,uv).rgb;
 if(under>.5) c+=fan(uv,rw.w*mix(.24,1.,smoothstep(1.03,1.40,K))*1.25);
 vec3 g=textureLod(b,uv,0.).rgb*.26+textureLod(b,uv,1.).rgb*.30+textureLod(b,uv,2.).rgb*.30+textureLod(b,uv,3.).rgb*.28+textureLod(b,uv,4.).rgb*.26; c+=g*.52; c*=k.z; c+=fx.x*vec3(.3,.34,.5); c=aces(c); c=pow(c,vec3(1./2.2)); float l=dot(c,vec3(.3,.55,.15)); c=mix(c,c*c*(3.-2.*c),.32); c=mix(vec3(l),c,1.17*k.w); c=mix(c*vec3(.94,.99,1.08),c*vec3(1.025,1.005,.975),smoothstep(.10,.60,l)); { float bl=smoothstep(.02,.16,c.b-c.r); c=mix(c,c*vec3(.93,1.,1.045),bl); } { vec3 hu=mix(mix(vec3(.10,.15,.30),vec3(.20,.09,.27),dusk),vec3(.045,.075,.25),night); hu=mix(hu,mix(vec3(.08,.14,.22),vec3(.04,.07,.16),night),storm); hu=mix(hu,vec3(.10,.07,.14),indoor); float dk=smoothstep(.34,.0,l); c=mix(c,hu+c*.62,dk*.72); } vec2 q=v-.5; c*=1.-fx.y*smoothstep(.30,.98,length(q*vec2(min(1.,asp*.9+.2),1.05))*1.22); c+=(h1(gl_FragCoord.xy+fract(time)*61.)-.5)*.014;
 o=vec4(pow(max(c,vec3(0.)),vec3(2.2)),1.);
}

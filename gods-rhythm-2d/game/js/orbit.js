// The turning view. The flat layers become solid: every pixel is pushed out
// into depth (thicker toward the middle of a shape), the ground becomes an
// island that slopes into an endless sea, and each screen pixel sends a ray
// through it. Runs only while the view is turned.
const VQ = `#version 300 es
out vec2 v; void main(){ v=vec2((gl_VertexID<<1)&2, gl_VertexID&2); gl_Position=vec4(v*2.-1.,0,1); }`;
const THICK = `#version 300 es
precision highp float; uniform sampler2D spr, back; in vec2 v; out vec4 o;
void main(){ vec2 s=1./vec2(textureSize(spr,0)); float a=0.,b=0.,c=0.; for(int i=0;i<20;i++){ float f=float(i)+.5, r=sqrt(f/20.), q=f*2.39996; vec2 d=vec2(cos(q),sin(q))*r; a+=step(.05,texture(spr,v+d*s*4.).a); b+=step(.05,texture(spr,v+d*s*15.).a); c+=step(.05,texture(back,v+d*s*17.).a); } o=vec4(a,b,c,20.)/20.; }`;
const OCC = `#version 300 es
precision highp float; uniform sampler2D spr, back, terr; out vec4 o;
void main(){ ivec2 b=ivec2(gl_FragCoord.xy)*8, m=textureSize(spr,0)-1; float a=0.,c=0.,t=0.; for(int j=-1;j<=8;j++) for(int i=-1;i<=8;i++){ ivec2 p=clamp(b+ivec2(i,j),ivec2(0),m); a=max(a,texelFetch(spr,p,0).a); c=max(c,texelFetch(back,p,0).a); t=max(t,texelFetch(terr,p,0).a); } o=vec4(a,c,t,1); }`;
const MARCH = `#version 300 es
precision highp float; precision highp sampler2D;
uniform sampler2D back, terr, spr, fx, bloom, light, water, thick, occ;
uniform vec2 res, view, cam, lres, lorg; uniform vec3 eye, fwd, rgt, dwn, foc, hero; uniform float dist, lcell, time, storm, night, flash, sat, fade, sunK, near; uniform vec3 top, mid, low, wTop, wDeep, wCrest, sky, fadeC; uniform vec4 wave; uniform float cut;
in vec2 v; out vec4 o; const float SEA=600.;
float h1(vec2 p){ p=fract(p*vec2(.1031,.1030)); p+=dot(p,p.yx+33.33); return fract((p.x+p.y)*p.x*7.); }
float vn(vec2 p){ vec2 i=floor(p),f=fract(p); f=f*f*(3.-2.*f); return mix(mix(h1(i),h1(i+vec2(1,0)),f.x),mix(h1(i+vec2(0,1)),h1(i+vec2(1,1)),f.x),f.y); }
float lum(vec3 c){ return dot(c,vec3(.3,.55,.15)); }
vec3 LL(vec2 w){ return texture(light,((w-lorg)/lcell)/lres).rgb; }
vec3 heaven(vec3 d){ float e=-d.y; vec3 c=mix(low,mid,smoothstep(-.03,.2,e)); c=mix(c,top,smoothstep(.22,.85,e)); vec3 S=normalize(vec3(.42,-.52,-.74)); float s=max(0.,dot(d,S)); vec3 sc=mix(vec3(1.,.95,.82),vec3(.72,.8,1.),night);
 c+=sunK*sc*(pow(s,900.)*2.+pow(s,60.)*.3+pow(s,9.)*.16); if(e>.02){ vec2 q=floor(d.xz/(e+.14)*46.)/46.; q+=vec2(time*.012,0.); float n=vn(q*2.3)*.55+vn(q*5.1+3.)*.3+vn(q*11.+7.)*.15; float k=smoothstep(.54-.18*storm,.70,n)*smoothstep(.02,.2,e); vec3 cc=mix(vec3(.98),vec3(.34,.33,.42),storm)*mix(1.,.34,night)*(.8+.35*smoothstep(.55,.85,n)); c=mix(c,cc,k*.82); }
 if(night>0.&&e>0.){ vec2 q=floor(d.xz/(e+.3)*210.); float r=h1(q); if(r>.996) c+=night*(1.-storm)*(.5+.5*sin(time*2.+r*9e3)); } return c+flash*vec3(.3,.32,.42); }
vec2 colW(float x){ ivec2 p=ivec2(clamp(int(x-cam.x),0,int(view.x)-1),0); vec4 w=texelFetch(water,p,0); return w.x>1e5?vec2(1e6,0.):w.xy; }
float drop(vec3 p){ float d=max(0.,abs(p.z)-46.-16.*vn(vec2(p.x*.017,sign(p.z)*3.))); return d*.16+d*d*.0068; }
vec2 tuv(vec3 p){ return vec2(p.x+(vn(vec2(p.z*.05,4.))-.5)*14.*smoothstep(6.,40.,abs(p.z)), p.y-drop(p)-(vn(p.xz*.035)-.5)*7.*smoothstep(10.,46.,abs(p.z)))-cam; }
// 0 nothing, 1 ground, 2 scenery, 3 people and things
int at(vec3 p, out vec4 c){ vec2 q=p.xy-cam; c=vec4(0); if(q.x<1.||q.y<1.||q.x>view.x-2.||q.y>view.y-2.){ if(q.x<1.||q.x>view.x-2.) return 0; }
 vec3 r=p-eye; float al=dot(r,fwd), a0=dot(hero-eye,fwd); bool cone=al<a0-11.&&distance(p,eye+(hero-eye)*(al/a0))<25.+14.*(1.-al/a0)&&p.y<hero.y+15.; bool in2=q.y>=1.&&q.y<=view.y-2.; vec4 oc=in2?texelFetch(occ,ivec2(q)/8,0):vec4(0);
 if(oc.r>.02&&abs(p.z)<16.){ vec4 s=texelFetch(spr,ivec2(q),0); if(s.a>.55){ vec4 t=texture(thick,q/view); if(abs(p.z)<1.4+4.2*t.r*t.r+10.*max(0.,t.g-.3)){ c=s; return 3; } } }
 float bz=p.z+27.; if(oc.g>.02&&abs(bz)<24.&&!cone){ vec4 s=texelFetch(back,ivec2(q),0); if(s.a>.55){ float t=texture(thick,q/view).b; if(abs(bz)<1.6+21.*t*t){ c=s; return 2; } } }
 if(abs(p.z)<236.){ vec2 g=tuv(p); if(g.y>view.y-3.) g.y=view.y-3.-mod(g.y,24.); if(g.y>1.){ vec4 s=texelFetch(terr,ivec2(g),0); if(s.a>.5){ if(cone) return 0; if(cut>.02&&dot(p.xz-hero.xz,fwd.xz)<mix(-240.,-7.,cut)*length(fwd.xz)) return 0; c=s; return 1; } } } return 0; }
bool sol(vec3 p){ vec4 c; return at(p,c)>0; }
void main(){ vec2 px=vec2(v.x-.5,.5-v.y)*res; vec3 d=normalize(fwd*dist+rgt*px.x+dwn*px.y), back0=heaven(d); float tf=dist/max(.2,dot(d,fwd));
 vec3 col=back0; float T=1e6, t=max(4.,tf-near), tw=-1.; int hit=0; vec4 tx; vec3 P=eye; float W0=0.; bool wet=false, start=true;
 float inv=1./max(1e-4,abs(d.z)), te=4000.; if(abs(eye.z+d.z*t)>236.) t=max(t,((d.z<0.?236.:-236.)-eye.z)/d.z*step(1e-4,abs(d.z))); if(abs(d.z)>1e-4) te=max(((d.z<0.?-236.:236.)-eye.z)/d.z,0.);
 if(abs(d.x)>1e-4){ float x0=(cam.x+1.-eye.x)/d.x, x1=(cam.x+view.x-2.-eye.x)/d.x; t=max(t,min(x0,x1)); te=min(te,max(x0,x1)); }
 vec3 wsurf=vec3(0);
 for(int i=0;i<300;i++){ if(t>te) break; P=eye+d*t; vec2 w=colW(P.x); bool sea=w.x<1e5&&w.y>1000.; float ws=w.x<1e5&&(sea||abs(P.z)<46.)?w.x:(abs(P.z)>58.+170.*step(.4,cut)?SEA:1e6); ws+=sea?sin(P.z*.05+P.x*.02+time*1.4)*(1.+storm*4.)*smoothstep(6.,60.,abs(P.z)):0.; bool u=P.y>ws&&(P.y<w.y||!sea);
  if(u&&!wet){ wet=true; tw=t; if(!start) W0=1.; } else if(!u&&wet&&hit==0){ wet=false; tw=-1.; W0=0.; } start=false;
  hit=at(P,tx); if(hit>0){ T=t; break; }
  vec2 q=P.xy-cam; float st=1.; if(q.y>8.&&q.y<view.y-8.){ vec4 oc=texelFetch(occ,ivec2(q)/8,0); bool nr=abs(P.z)<18.&&oc.r>.02||abs(P.z+27.)<26.&&oc.g>.02; ivec2 g=ivec2(clamp(tuv(P),vec2(0),view-1.))/8; bool gr=texelFetch(occ,g,0).b>.02; st=nr?1.:gr?1.5:min(7.,2.+abs(q.y)*.0+5.); if(!nr&&abs(P.z)<30.) st=min(st,3.5); } else st=q.y<8.?6.:2.5; t+=st*(1.+max(0.,t-tf)*.0018); }
 vec2 uv=(P.xy-cam)/view; vec3 L=vec3(1);
 if(hit>0){ L=mix(LL(P.xy),LL(vec2(P.x,P.y-drop(P))),hit==1?1.:0.); float e=1.6; vec3 s=sign(d); bool fx0=!sol(P-vec3(s.x*e,0,0)), fy=!sol(P-vec3(0,s.y*e,0)), fz=!sol(P-vec3(0,0,s.z*e)); float sh=fy?(s.y>0.?1.14:.55):fz?(s.z<0.?1.:.86):fx0?(s.x<0.?.94:.8):.9;
  vec3 c=tx.rgb; if(hit>1&&!fz&&lum(c)<.16){ vec2 q=P.xy-cam+(fy?vec2(0.,s.y*2.4):vec2(s.x*2.4,0.)); vec4 z=hit==2?texelFetch(back,ivec2(q),0):texelFetch(spr,ivec2(q),0); if(z.a>.55) c=z.rgb*.92; } if(hit==1){ vec2 g=tuv(P); float az=smoothstep(8.,30.,abs(P.z)); if(az>0.&&fy&&s.y>0.){ vec2 k=floor(P.xz*.5); vec2 j=vec2(h1(k)*9.-4.5,h1(k+31.)*4.+.5); vec4 z=texelFetch(terr,ivec2(clamp(g+j,vec2(1),view-2.)),0); if(z.a>.5) c=mix(c,z.rgb,az); } float sh2=smoothstep(568.,588.,P.y+4.*vn(P.xz*.1))*az*step(6.,drop(P))*(fy&&s.y>0.?1.:0.); if(P.y<SEA+260.) c=mix(c,vec3(.80,.66,.42)*(.84+.2*h1(floor(P.xz*.5))),sh2*(1.-step(.62,lum(c)))); vec3 l2=L+sky*tx.a*.0; float up=fy&&s.y>0.?1.:0.; l2=max(l2,sky*(.62+.42*up)*step(P.y,SEA+300.)*(abs(P.z)>20.?1.:.0)); c*=max(l2,vec3(.05)); c*=1.-.45*up*smoothstep(13.,3.,length(vec2(P.x-hero.x,P.z*1.7)))*step(abs(P.y-hero.y-17.),26.); c*=.92+.16*h1(floor(P.xz*.5)); }
  else if(tx.a>.95) c*=max(L,vec3(.12))*.98+.05; else c*=1.15; col=c*(hit!=1&&tx.a<.95?1.:sh); }
 else { float ts=(SEA-eye.y)/d.y; if(d.y>1e-4&&ts>0.&&ts>=min(te,ts+1.)-900.){ P=eye+d*ts; if(ts>max(4.,tf-near)){ if(tw<0.){ tw=ts; W0=1.; } T=1e5; col=wDeep*sky*.8; } } }
 if(tw>0.){ vec3 s=eye+d*tw; vec3 Lw=min(LL(vec2(clamp(s.x,cam.x,cam.x+view.x),s.y+4.)),sky*1.7); float inr=smoothstep(0.,60.,s.x-cam.x)*smoothstep(0.,60.,cam.x+view.x-s.x)*smoothstep(230.,60.,abs(s.z))*step(colW(s.x).x,1e5); Lw=max(Lw,sky*.8*W0); Lw=mix(sky,Lw,inr); col=mix(col,wDeep*sky*.8,smoothstep(.62,.95,abs(eye.x+d.x*T-(cam.x+view.x*.5))/(view.x*.5))*(hit>0?1.:0.)); float a=max(0.,min(T,te+400.)-max(tw,tf-60.)); vec3 wc=mix(wTop,wDeep,1.-exp(-a*.006))*mix(vec3(lum(sky)),Lw,.7); col=mix(col,wc,1.-exp(-a*(W0>0.?.0085:.0042)));
  if(W0>0.){ vec2 q=floor(s.xz*.5)*2.; float far=length(s-foc); float r1=vn(q*vec2(.035,.06)+time*vec2(.35,.5)), r2=vn(q*vec2(.08,.05)-time*vec2(.4,.25)); vec3 N=normalize(vec3((r1-.5)*.34,-1.,(r2-.5)*.34)); vec3 R=reflect(d,N); R.y=-abs(R.y); float F=.06+.8*pow(1.-max(0.,-dot(d,N)),4.); col=mix(col,heaven(R)*mix(1.,.8,storm),F*exp(-far*.00012)); float cr=smoothstep(.76,.86,r1*.6+r2*.45+storm*.05)*.7; col+=cr*vec3(.75,.88,.95)*lum(sky)*.55*exp(-far*.0011); float g=pow(max(0.,dot(R,normalize(vec3(.42,-.52,-.74)))),140.); col+=g*sunK*vec3(1.,.95,.8)*.9; vec4 e; if(sol(s+vec3(5.,3.,0.))||sol(s+vec3(-5.,3.,0.))||sol(s+vec3(0.,3.,6.))||sol(s+vec3(0.,3.,-6.))) col=mix(col,vec3(.9,.97,1.)*max(lum(sky),.3),.55*(.6+.4*sin(time*3.+s.x*.2+s.z*.2))); } }
 float D=min(T,tw>0.?tw:1e6); vec3 Q=eye+d*min(D,6000.); float fg=smoothstep(.70,.985,abs(Q.x-(cam.x+view.x*.5))/(view.x*.5))*(hit>0?1.:0.); vec3 hz=heaven(normalize(vec3(d.x,-.03,d.z))); if(hit>0) col=mix(col,tw>0.?col:hz,fg*.96); if(D<9e5) col=mix(col,hz,(1.-exp(-max(0.,D-dist*1.5)*.00055))*.95);
 if(D<9e5||hit>0){ float x=clamp(Q.x-cam.x,0.,view.x-1.); vec4 W2=texelFetch(water,ivec2(int(x),1),0); float des=W2.x; if(wave.w>0.){ float dw=distance(Q.xy,wave.xy); dw=length(vec2(dw,Q.z)); des=mix(W2.x,W2.z,smoothstep(-5.,5.,dw-wave.z)); vec3 hue=.55+.45*cos(6.283*(dw*.006-time*.5+vec3(0.,.33,.67))); col+=(exp(-abs(dw-wave.z)/5.)+exp(-max(0.,wave.z-dw)/46.)*step(dw,wave.z)*.3)*hue*wave.w; } col=mix(col,vec3(lum(col))*vec3(.93,.96,1.03),des*.8); }
 float tz=-eye.z/(abs(d.z)<.06?.06*(d.z<0.?-1.:1.):d.z); if(tz>0.&&tz<D+14.){ vec2 q=(eye.xy+d.xy*tz-cam)/view; if(all(greaterThan(q,vec2(0)))&&all(lessThan(q,vec2(1)))) col+=(texture(fx,q).rgb+texture(bloom,q).rgb*1.2)*smoothstep(.05,.3,abs(d.z)); }
 if(storm>.15){ vec2 q=px*vec2(1.,.16)+vec2(px.y*.32,0.); for(int k=0;k<3;k++){ float f=float(k); vec2 r=q*(1.+f*.45)+vec2(f*31.,-time*(58.+f*20.)); vec2 c=floor(r*vec2(.33,.16)); if(h1(c+f*7.)>.965) col+=vec3(.5,.52,.62)*(storm-.1)*(.34-.07*f); } }
 col=mix(vec3(lum(col)),col,sat); vec2 q=v-.5; col*=1.-(.5+storm*.3)*dot(q,q)*.7; col+=flash*vec3(.5,.55,.65); col=mix(col,fadeC,fade); o=vec4(col/(1.+max(0.,lum(col)-.86)*.35),D<dot(hero-eye,fwd)-16.&&tw<0.?0.:tw>0.&&hero.y+8.>SEA&&D<dot(hero-eye,fwd)?.45:1.); }`;
const COPY = `#version 300 es
precision highp float; uniform sampler2D t; in vec2 v; out vec4 o; void main(){ o=texture(t,v); }`;
const PRESET = [['Side view', 0, 0, 1], ['Diorama', .62, .42, 1.12], ['Behind Asa', 1.36, .2, .74], ['From above', .3, 1.02, 1.2], ['The far side', Math.PI, .24, 1]];
const gl_ = r => { r.gl.bindVertexArray(r.empty); };
export class Orbit {
  constructor(g) { this.g = g; this.yaw = this.pitch = 0; this.zoom = 1; this.ty = this.tp = 0; this.tz = 1; this.on = false; this.k = 0; this.sign = 1; this.i = 0; this.q = 1.5; this.slow = 0; }
  get active() { return this.k > .001; }
  turn(dx, dy) { this.ty += dx; this.tp = Math.max(-.32, Math.min(1.25, this.tp + dy)); this.free = 1; if (this.i === 0) this.i = -1; }
  cycle() { this.i = ((this.i < 0 ? 0 : this.i) + 1) % PRESET.length; const p = PRESET[this.i], f = this.g.pl.face, tau = Math.PI * 2, y = p[0] === 'Behind Asa' ? -f * p[1] : p[1]; this.ty = y + Math.round((this.ty - y) / tau) * tau; this.tp = p[2]; this.tz = p[3]; this.g.ui.toast('View: ' + p[0], 1.6); }
  reset() { const tau = Math.PI * 2; this.ty = Math.round(this.ty / tau) * tau; this.tp = 0; this.tz = 1; this.i = 0; this.g.ui.toast('View: Side view', 1.2); }
  update(dt) {
    const g = this.g, cine = g.cut || g.mode !== 'play', tau = Math.PI * 2, base = Math.round(this.yaw / tau) * tau, ty = cine ? base : this.ty, tp = cine ? 0 : this.tp, tz = cine ? 1 : this.tz, e = 1 - Math.exp(-dt * 7); this.yaw += (ty - this.yaw) * e; this.pitch += (tp - this.pitch) * e; this.zoom += (tz - this.zoom) * e; const off = Math.abs(this.yaw - Math.round(this.yaw / tau) * tau) + Math.abs(this.pitch) + Math.abs(this.zoom - 1) * .5, want = off > .012 ? 1 : 0; this.k += (want - this.k) * (1 - Math.exp(-dt * 6)); if (!want && this.k < .02) this.k = 0; this.slice(dt); const c = Math.cos(this.yaw); if (c > .16) this.sign = 1; else if (c < -.16) this.sign = -1;
    const r = g.r, big = this.active; if (big !== !!r.big) { r.big = big; const cx = g.cam.x + r.VW / 2, cy = g.cam.y + r.VH / 2; r.span(big); g.cam.x = cx - r.VW / 2; g.cam.y = cy - r.VH / 2; }
  }
  // in caves and keeps the near half of the ground is sliced away
  slice(dt) { const g = this.g, p = g.pl, w = g.world, t = w.roofed(p.x, p.y - 44) || (p.y > w.groundAt(p.x) + 14) ? 1 : 0; this.cut = (this.cut || 0) + (t - (this.cut || 0)) * (1 - Math.exp(-dt * 6)); }
  basis() { const cy = Math.cos(this.yaw), sy = Math.sin(this.yaw), cp = Math.cos(this.pitch), sp = Math.sin(this.pitch), fwd = [-sy * cp, sp, -cy * cp], rgt = [cy, 0, -sy], dwn = [rgt[1] * fwd[2] - rgt[2] * fwd[1], rgt[2] * fwd[0] - rgt[0] * fwd[2], rgt[0] * fwd[1] - rgt[1] * fwd[0]], g = this.g, r = g.r, p = g.pl, k = this.k * this.k * (3 - 2 * this.k), foc = [g.cam.x + r.VW / 2 + (p.x - g.cam.x - r.VW / 2) * k, g.cam.y + r.VH / 2 + (p.y - 34 - g.cam.y - r.VH / 2) * k, 0], D = 560 * this.zoom; return { fwd, rgt, dwn, foc, D, eye: foc.map((v, i) => v - fwd[i] * D) }; }
  project(x, y) { const b = this.basis(), g = this.g, d = [x - b.eye[0], y - b.eye[1], -b.eye[2]], dot = a => a[0] * d[0] + a[1] * d[1] + a[2] * d[2], z = Math.max(20, dot(b.fwd)), s = 560 / z, w = g.r.W0, h = g.r.H0; return [(w / 2 + dot(b.rgt) * s) * g.r.scale / g.dpr, (h / 2 + dot(b.dwn) * s) * g.r.scale / g.dpr]; }
  init(r) { this.r = r; const P = s => r.prog(VQ, s); this.pt = P(THICK); this.po = P(OCC); this.pm = P(MARCH); this.pc = P(COPY); }
  target(n, w, h, lin) { const gl = this.r.gl; let t = this[n]; if (t && t.w === w && t.h === h) return t; if (t) { gl.deleteTexture(t.t); gl.deleteFramebuffer(t.f); } t = { w, h, t: this.r.tex(w, h), f: gl.createFramebuffer() }; if (lin) for (const q of [gl.TEXTURE_MIN_FILTER, gl.TEXTURE_MAG_FILTER]) gl.texParameteri(gl.TEXTURE_2D, q, gl.LINEAR); gl.bindFramebuffer(gl.FRAMEBUFFER, t.f); gl.framebufferTexture2D(gl.FRAMEBUFFER, gl.COLOR_ATTACHMENT0, gl.TEXTURE_2D, t.t, 0); return this[n] = t; }
  pass(P, f, w, h, tex, u) { const gl = this.r.gl; gl.bindFramebuffer(gl.FRAMEBUFFER, f); gl.viewport(0, 0, w, h); gl.useProgram(P.p); tex.forEach(([n, t], i) => { gl.activeTexture(gl.TEXTURE0 + i); gl.bindTexture(gl.TEXTURE_2D, t); gl.uniform1i(P.u[n], i); }); if (u) this.r.set(P, u); gl.drawArrays(gl.TRIANGLES, 0, 3); gl.activeTexture(gl.TEXTURE0); }
  draw(r, light, o, bloom) {
    if (!this.pm) this.init(r); const L = r.L, b = this.basis(), g = this.g, dt = g.rdt || .016; if (!g.manual) { this.slow = dt > .03 ? this.slow + dt : Math.max(0, this.slow - dt * .5); if (this.slow > 1.2 && this.q > .6) { this.q = Math.max(.6, this.q - .3); this.slow = 0; } } const w = Math.round(r.W0 * this.q), h = Math.round(r.H0 * this.q), th = this.target('T', r.VW >> 1, r.VH >> 1, 1), oc = this.target('O', Math.ceil(r.VW / 8), Math.ceil(r.VH / 8)), out = this.target('M', w, h); this.pass(this.pt, th.f, th.w, th.h, [['spr', L.spr.t], ['back', L.back.t]]); this.pass(this.po, oc.f, oc.w, oc.h, [['spr', L.spr.t], ['back', L.back.t], ['terr', L.terr.t]]);
    const wx = g.wx, c = i => wx.col(i), p = g.pl; this.pass(this.pm, out.f, w, h, [['back', L.back.t], ['terr', L.terr.t], ['spr', L.spr.t], ['fx', L.fx.t], ['bloom', bloom], ['light', r.lightTex], ['water', r.waterTex], ['thick', th.t], ['occ', oc.t]], { ...o, res: [r.W0, r.H0], view: [r.VW, r.VH], lres: [light.w, light.h], lorg: [light.x0 * light.cell, light.y0 * light.cell], lcell: light.cell, eye: b.eye, fwd: b.fwd, rgt: b.rgt, dwn: b.dwn, foc: b.foc, hero: [p.x, p.y - 17, 0], cut: this.cut || 0, dist: 560, near: 330 * this.zoom, top: c(0), mid: c(1), low: c(2), sunK: Math.max(0, 1 - wx.storm * 1.4) * (wx.night > .5 ? .6 : 1), flash: wx.flash * .5 });
    if (g.mode !== 'title' && !p.blinkOff()) { const lt = i => { const a = light.out, X = Math.max(0, Math.min(light.w - 1, Math.floor(p.x / light.cell - light.x0))), Y = Math.max(0, Math.min(light.h - 1, Math.floor((p.y - 20) / light.cell - light.y0))); return Math.min(1.5, Math.max(.12, a[(Y * light.w + X) * 4 + i]) * .98 + .05); }; p.anim.drawOrbit(p, r, out, b, this.q, [lt(0), lt(1), lt(2)], p.fxm()); gl_(r); }
    this.pass(this.pc, null, r.cv.width, r.cv.height, [['t', out.t]]);
  }
}

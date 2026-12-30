// Asa as a real 3D figure, drawn into the pixel world: skinned mesh and cloth
// at four times the pixel size, then boiled down to clean outlined pixels.
import { U, BONES } from './rig.js';
import { TARTAN } from './shaders3d.js';
import { LIFE_V, LIFE_F } from './life.js';
export const SKIN = `uniform vec4 bn[${BONES * 3}]; ${LIFE_V}
void body(vec3 p, vec3 n, vec4 b, vec4 w, vec4 c, vec4 sf, out vec3 s, out vec3 m){ vec3 p0=p/16384.; vec4 q=vec4(rest(p0,n,b,w),1.); s=vec3(0); m=vec3(0); for(int i=0;i<4;i++){ if(w[i]<=0.) continue; int o=int(b[i])*3; vec4 a=bn[o],e=bn[o+1],d=bn[o+2]; s+=w[i]*vec3(dot(a,q),dot(e,q),dot(d,q)); m+=w[i]*vec3(dot(a.xyz,n),dot(e.xyz,n),dot(d.xyz,n)); }
 loose(s,m,p0,sf);
 }`;
const VS = `#version 300 es
in vec3 p; in float k; in vec3 n; in vec4 b; in vec4 w; in vec2 uv; in vec4 cc; in vec4 sf; ${SKIN} uniform vec3 R, D, F; uniform vec2 org; uniform float box, px; out vec3 rp; out vec3 nv; out vec2 v; flat out int kind; out float dep; out float cw;
void main(){ vec3 s, m, q=p/16384.; body(p,n,b,w,cc,sf,s,m); cw=cc.z;
 s*=vec3(1.,-1.,1.)*${U.toFixed(2)}; m*=vec3(1.,-1.,1.); nv=vec3(dot(R,m),dot(D,m),-dot(F,m)); rp=q.xyz; v=uv; kind=int(k+.5); dep=dot(F,s); gl_Position=vec4((org+vec2(dot(R,s),dot(D,s))*px)/box*2.-1., dep/90., 1.); }`;
export const PAINT = `uniform sampler2D skn; ${LIFE_F}
float bd(float x,float a,float b){ return step(a,x)*step(x,b); }
vec3 paint(vec3 rp, vec2 v, int kind, float glow, float blink, out float un){ vec3 c=vec3(1,0,1); un=0.; float y=rp.y; vec3 skin=vec3(.93,.66,.48), lea=vec3(.47,.27,.15), blue=vec3(.36,.56,.76), gold=vec3(.93,.80,.50);
 float an=atan(rp.x,rp.z);
 if(kind==0){ c=skin; float ck=smoothstep(.03,.0,distance(vec2(abs(rp.x),y),vec2(.052,1.195)))*step(0.,rp.z); c=mix(c,vec3(.60,.80,.80),ck*.28); c=mix(c,vec3(.86,.45,.38),smoothstep(.018,.0,distance(vec2(rp.x,y),vec2(0.,1.158)))*.35*step(0.,rp.z)); if(y<1.085) c*=.8; if(rp.z<-.02&&y>1.12) c=vec3(.40,.19,.09); }
 else if(kind==1){ float q=sin(rp.x*140.+y*60.)*sin(rp.z*120.-y*90.); c=mix(vec3(.36,.18,.09),vec3(.64,.35,.17),smoothstep(1.16,1.36,y)*.75+q*.22); }
 else if(kind==2){ c=blue*(1.+.08*sin(an*17.+y*9.)*step(y,.68)); if(y<.512){ c=mix(vec3(.96,.88,.66),vec3(.72,.56,.28),step(.0,sin(an*26.)*sin((y-.484)*190.))); if(y<.462||y>.505) c=vec3(.55,.40,.22); }
  float s1=abs((y-.86)-rp.x*1.25), s2=abs((y-.86)+rp.x*1.25); if(y>.70&&(s1<.026||(rp.z>0.&&s2<.024))) { c=lea*1.15; if(min(s1,s2)<.006) c*=1.3; } if(rp.z>0.&&length(vec2(rp.x,y-.86))<.03) c=gold; if(y>.99) c=gold*.9; }
 else if(kind==3){ c=vec3(.16,.27,.50); float a=sin(an*15.+y*30.); c*=1.+.22*a; if(rp.z>.05&&length(vec2(rp.x-.055,(y-1.0)*1.))<.032){ c=gold; if(length(vec2(rp.x-.055,y-1.0))<.013) c*=.6; } }
 else if(kind==4){ if(y>.815) c=blue*1.03; else if(y>.785) c=mix(vec3(.96,.88,.66),vec3(.72,.56,.28),step(0.,sin(atan(rp.z,abs(rp.x)-.16)*7.))); else if(y>.735) c=vec3(.93,.86,.72); else if(y>.605){ c=lea*(1.+.25*step(.0,sin(y*230.))); if(y>.722||y<.618) c=lea*.72; } else c=skin; }
 else if(kind==5){ if(y>.255) c=vec3(.94,.88,.74)*(1.+.07*sin(y*70.+rp.x*40.)); else if(y>.225) c=lea*1.5; else { c=lea*1.12; if(bd(y,.135,.155)>0.||bd(y,.075,.092)>0.) c=lea*1.65; if(y<.02) c=lea*.5; } }
 else if(kind==6){ c=mix(vec3(.40,.24,.13),vec3(.66,.42,.22),.5+.5*sin(y*60.+rp.x*90.)); if(abs(y)<.07) c=lea*.9; }
 else if(kind==7){ c=vec3(.45,.95,1.)*(.95+.3*glow); un=1.; } else if(kind==8) c=vec3(.55,.80,.30); else if(kind==14){ c=mix(vec3(.45,.70,.80),vec3(.55,.98,1.),glow); un=step(.4,glow); }
 else if(kind==9){ c=vec3(.95,.90,.86); if(blink>.5) c=skin*.8; } else if(kind==10){ c=vec3(.07,.13,.24); if(blink>.5) c=skin*.7; } else if(kind==11) c=vec3(.34,.15,.07); else if(kind==15) c=vec3(.66,.30,.26); else if(kind==13) c=lea*(1.+.3*step(.0,sin(y*150.))); else if(kind==16) c=gold;
 else if(kind==20){ c=texture(skn,v).rgb; c=face(c,rp,un); float hi=max(c.r,max(c.g,c.b)), lo=min(c.r,min(c.g,c.b)); if(c.b>.62&&c.g>.62&&c.r<c.b-.16) { un=max(un,smoothstep(.12,.3,hi-lo)*.55); } }
 else if(kind==26){ // an eye: ball, iris, pupil, lids
  vec2 e=v*2.-1.; float s=rp.x>0.?-1.:1.; vec2 g=mix(fg.xy*vec2(.30,.24),vec2(s*(.20+.22*fg.x*-s),fg.y*.20),fg.w); float r=length(e-g)/fi.x, k2=1.-smoothstep(.86,1.02,r); c=vec3(.93,.92,.90)*mix(.55,1.,smoothstep(1.,.55,length(e))); vec3 ir=fc*(.62+.65*smoothstep(.35,.85,r)+.16*sin(atan(e.y-g.y,e.x-g.x)*13.)*smoothstep(.35,.7,r))*mix(1.,.34,smoothstep(.78,1.,r)); if(fi.y>1.5){ c=mix(fc*.35,fc*1.25,smoothstep(1.3,.2,r)); un=.85; } else { c=mix(c,ir,k2); if(fi.y>.5){ un=.55*k2; c=mix(c,fc*.5,(1.-k2)*.75); } float pp=fi.y>.5?length((e-g)*vec2(1.7,1.))/fi.x:r; c=mix(c,vec3(.02,.02,.03),1.-smoothstep(.42,.50,pp)); if(length(e-g-vec2(-.16,.20))<.13) c=vec3(1.25); if(length(e-g-vec2(.14,-.16))<.06) c=vec3(.8); }
  float yT=mix(.92,-.62,fi.w)-e.x*e.x*.30, yB=mix(-.80,-.62,fi.w)+e.x*e.x*.26; float up=smoothstep(yT-.03,yT+.03,e.y), dn=1.-smoothstep(yB-.03,yB+.03,e.y), q=max(up,dn); c=mix(c,fs*(.82+.22*e.y),q); un*=1.-q; c*=1.-.62*(1.-smoothstep(.0,.13,min(abs(e.y-yT),abs(e.y-yB)))); }
 else if(kind==17){ c=mix(vec3(.30,.26,.25),vec3(.46,.40,.38),step(.5,fract(rp.x*9.+rp.y*7.))*.5+step(.5,fract(rp.z*8.-rp.y*5.))*.4); } else if(kind==18){ c=vec3(1.,.55,.16); un=1.; }
 else if(kind==21||kind==25){ float g=.5+.5*sin(rp.y*310.+sin(rp.x*190.)*2.); vec2 e=v*32.; c=mix(vec3(.34,.19,.10),vec3(.50,.30,.17),.45+.3*sin(rp.x*70.+rp.z*50.)+.12*g); if(kind==21){ float a=fract(e.y); float ed=min(abs(a-.12),abs(a-.42)); if(ed<.03) c*=fract(e.x*4.)<.6?1.75:.7; } else c*=1.18; }
 else if(kind==22){ vec2 e=v*32.; float un2; vec2 f=fract(e*vec2(3.,2.)); c=mix(vec3(.085,.20,.40),vec3(.10,.34,.42),(smoothstep(.02,.06,f.x)*smoothstep(.42,.38,f.x)+smoothstep(.02,.06,f.y)*smoothstep(.42,.38,f.y))*.5); c=mix(c,vec3(.86,.72,.36),(smoothstep(.05,.02,abs(f.x-.7))+smoothstep(.05,.02,abs(f.y-.7)))*.5); c=mix(c,vec3(.55,.16,.20),(smoothstep(.05,.02,abs(f.x-.56))+smoothstep(.05,.02,abs(f.y-.56)))*.4); c*=.90+.12*sin((e.x*3.+e.y*2.)*120.); }
 else if(kind==23) c=vec3(.95,.74,.34)*(.8+.35*sin(v.x*32.*37.7)); else if(kind==24){ c=vec3(.20,.72,.80); un=.35; }
 return c; }`;
const FS = `#version 300 es
precision highp float; in vec3 rp; in vec3 nv; in vec2 v; flat in int kind; in float dep; in float cw; uniform float bare; uniform vec3 lit; uniform float time, glow, blink, wet; layout(location=0) out vec4 o; layout(location=1) out vec4 e;
${PAINT}
void main(){ vec3 N=normalize(nv); if(N.z<0.) N=-N; float un, gr=float(kind); vec3 c=paint(rp,v,kind,glow,blink,un);
 float l=dot(N,normalize(lit)), h=.5-.5*N.y; float s=.44+.40*max(0.,l*.72+.28)+.32*h; s+=pow(1.-N.z,3.)*.28*step(0.,l); s=floor(s*7.+.5)/7.; c*=mix(vec3(.80,.86,1.12),vec3(1.05,1.02,.95),smoothstep(.45,1.05,s))*(s*1.12); c=mix(c,c*vec3(.72,.86,.95),wet*.5);
 if(un>.5) c=max(c,vec3(.35,.8,.95)); o=vec4(c,1); e=vec4(.5+dep/110.,un,gr/20.,1); }`;
const VQ = `#version 300 es
void main(){ vec2 v=vec2((gl_VertexID<<1)&2, gl_VertexID&2); gl_Position=vec4(v*2.-1.,0,1); }`;
// a pixel is solid if half its samples are; a thin dark line goes round the outside and between limbs
const RS = `#version 300 es
precision highp float; uniform sampler2D t, q; uniform int ss; out vec4 o;
vec4 cell(ivec2 g, out float dep, out float un, out float kd){ vec3 c=vec3(0); float n=0.; dep=0.; un=0.; kd=0.; float dm=9.; ivec2 m=textureSize(t,0); if(g.x<0||g.y<0||(g.x+1)*ss>m.x||(g.y+1)*ss>m.y) return vec4(0); for(int j=0;j<ss;j++) for(int i=0;i<ss;i++){ ivec2 p=g*ss+ivec2(i,j); vec4 a=texelFetch(q,p,0); if(a.a>.5){ vec3 k=texelFetch(t,p,0).rgb; float kk=a.b*20.; float w=a.g>.5?2.5:abs(kk-10.)<.4?5.:abs(kk-11.)<.4?2.:1.; c+=k*w; n+=w; un+=a.g; dep+=a.r*w; if(a.r<dm){ dm=a.r; kd=a.b; } } } if(n>0.){ c/=n; dep/=n; } return vec4(c,n/float(ss*ss)); }
void main(){ ivec2 g=ivec2(gl_FragCoord.xy); float d,u,k; vec4 c=cell(g,d,u,k); float th=.42; float d1,u1,k1; vec4 nb=vec4(0); float e=0., cut=0.; ivec2 O[4]=ivec2[4](ivec2(1,0),ivec2(-1,0),ivec2(0,1),ivec2(0,-1)); for(int i=0;i<4;i++){ vec4 a=cell(g+O[i],d1,u1,k1); if(a.a>=th){ nb+=vec4(a.rgb,1); if(u1>float(ss*ss)*.35) e+=1.; if(c.a>=th&&d1<d-.022&&abs(k1-k)>.01) cut=1.; else if(c.a>=th&&d1<d-.045) cut=1.; } }
 if(c.a<th){ if(nb.a<.5||e>.5) discard; vec3 l=nb.rgb/nb.a; o=vec4(l*vec3(.20,.17,.24)+vec3(.02,.015,.03),1); return; }
 vec3 x=c.rgb; float L=dot(x,vec3(.3,.55,.15)); x=mix(vec3(L),x,1.1); x=(x-.42)*1.12+.42; if(cut>.5) x*=.52; x=floor(clamp(x,0.,1.)*22.+.5)/22.; o=vec4(x,u>float(ss*ss)*.3?.7:1.); }`;
const GVS = `#version 300 es
layout(location=0) in vec3 p; layout(location=1) in vec3 n; layout(location=2) in vec2 uv; uniform vec3 R, D, F; uniform vec2 org; uniform float box, px, scl; out vec3 nv; out vec2 v; out float dep; void main(){ vec3 s=p*vec3(1.,-1.,1.)*scl, m=n*vec3(1.,-1.,1.); nv=vec3(dot(R,m),dot(D,m),-dot(F,m)); v=uv; dep=dot(F,s); gl_Position=vec4((org+vec2(dot(R,s),dot(D,s))*px)/box*2.-1., dep/90., 1.); }`;
const GFS = `#version 300 es
precision highp float; in vec3 nv; in vec2 v; in float dep; uniform vec3 lit; uniform int gk; layout(location=0) out vec4 o; layout(location=1) out vec4 e; ${TARTAN}
void main(){ vec3 N=normalize(nv); float back=N.z<0.?1.:0.; if(back>.5) N=-N; vec3 c=weave(v,gk,back,N); float l=dot(N,normalize(lit)), h=.5-.5*N.y, s=.44+.40*max(0.,l*.72+.28)+.32*h; s=floor(s*7.+.5)/7.; c*=mix(vec3(.80,.86,1.12),vec3(1.05,1.02,.95),smoothstep(.45,1.05,s))*(s*1.2); o=vec4(c,1); e=vec4(.5+dep/110.,0.,gk==0?.6:.65,1); }`;
export class Hero3D {
  constructor(r, bin, skin) {
    this.r = r; const gl = this.gl = r.gl, n = new Uint32Array(bin, 0, 1)[0], H = this.H = JSON.parse(new TextDecoder().decode(new Uint8Array(bin, 4, n))), at = 4 + n; this.bin = bin; this.pm = r.prog(VS, FS, ['p', 'k', 'n', 'b', 'w', 'uv', 'cc', 'sf']); this.pr = r.prog(VQ, RS); this.gm = r.prog(GVS, GFS); this.empty = gl.createVertexArray(); this.T = {}; this.md = {}; this.take(bin, H, at);
    this.body = this.md.asa; this.n = this.body.n; this.skin = this.pic(skin);
  }
  // one packed file of figures: head, then points, then triangles
  take(bin, H, at) { const gl = this.gl; if (!H) { const n = new Uint32Array(bin, 0, 1)[0]; H = JSON.parse(new TextDecoder().decode(new Uint8Array(bin, 4, n))); at = 4 + n; }
    for (const k in H.m) { const q = H.m[k], a = gl.createVertexArray(), b = gl.createBuffer(), e = gl.createBuffer(); gl.bindVertexArray(a); gl.bindBuffer(gl.ARRAY_BUFFER, b); gl.bufferData(gl.ARRAY_BUFFER, new Uint8Array(bin, at + q.vo, q.v * 32), gl.STATIC_DRAW); gl.bindBuffer(gl.ELEMENT_ARRAY_BUFFER, e); gl.bufferData(gl.ELEMENT_ARRAY_BUFFER, new Uint8Array(bin, at + H.vb + q.io, q.i * 2), gl.STATIC_DRAW); [[0, 3, gl.SHORT, 0, 0], [1, 1, gl.UNSIGNED_BYTE, 0, 6], [2, 3, gl.BYTE, 1, 8], [3, 4, gl.UNSIGNED_BYTE, 0, 12], [4, 4, gl.UNSIGNED_BYTE, 1, 16], [5, 2, gl.UNSIGNED_SHORT, 1, 20], [6, 4, gl.UNSIGNED_BYTE, 1, 24], [7, 4, gl.UNSIGNED_BYTE, 1, 28]].forEach(([i, s, t, z, o]) => { gl.enableVertexAttribArray(i); gl.vertexAttribPointer(i, s, t, !!z, 32, o); }); gl.bindVertexArray(null); this.md[k] = { ...q, a, n: q.i }; }
  }
  pic(img, lod = 3) { const gl = this.gl, t = gl.createTexture(); gl.bindTexture(gl.TEXTURE_2D, t); gl.texImage2D(gl.TEXTURE_2D, 0, gl.RGBA8, gl.RGBA, gl.UNSIGNED_BYTE, img); gl.generateMipmap(gl.TEXTURE_2D); gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_MIN_FILTER, gl.LINEAR_MIPMAP_LINEAR); gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_MAG_FILTER, gl.LINEAR); gl.texParameterf(gl.TEXTURE_2D, gl.TEXTURE_MAX_LOD, lod); return t; }
  // hand the moving cloth to the graphics card, then draw it with whatever program the caller wants
  sew(cloths, bare, f, s0 = 0) { const gl = this.gl; this.gb ||= []; cloths.forEach((c, i) => { if (bare && !i && !s0) return; i += s0; let b = this.gb[i]; if (b && b.src !== c) { gl.deleteVertexArray(b.a); gl.deleteBuffer(b.b); gl.deleteBuffer(b.e); b = null; } if (!b) { b = this.gb[i] = { a: gl.createVertexArray(), b: gl.createBuffer(), e: gl.createBuffer(), n: c.idx.length, src: c }; gl.bindVertexArray(b.a); gl.bindBuffer(gl.ARRAY_BUFFER, b.b); gl.bufferData(gl.ARRAY_BUFFER, c.v.byteLength, gl.DYNAMIC_DRAW); gl.bindBuffer(gl.ELEMENT_ARRAY_BUFFER, b.e); gl.bufferData(gl.ELEMENT_ARRAY_BUFFER, new Uint16Array(c.idx), gl.STATIC_DRAW); [[0, 3, 0], [1, 3, 12], [2, 2, 24]].forEach(([k, s, o]) => { gl.enableVertexAttribArray(k); gl.vertexAttribPointer(k, s, gl.FLOAT, false, 32, o); }); } gl.bindVertexArray(b.a); gl.bindBuffer(gl.ARRAY_BUFFER, b.b); gl.bufferSubData(gl.ARRAY_BUFFER, 0, c.v); f(i, b.n); }); }
  target(B, ss) {
    const k = B + '_' + ss; if (this.T[k]) return this.T[k]; const ks = Object.keys(this.T); const gl = this.gl; if (ks.length > 5) { const t = this.T[ks[1]]; for (const x of [t.c, t.e, t.o]) gl.deleteTexture(x); gl.deleteFramebuffer(t.f); gl.deleteFramebuffer(t.g); gl.deleteRenderbuffer(t.d); delete this.T[ks[1]]; }
    const S = B * ss, t = { B, ss, S, c: this.r.tex(S, S), e: this.r.tex(S, S), o: this.r.tex(B, B), f: gl.createFramebuffer(), g: gl.createFramebuffer(), d: gl.createRenderbuffer() }; gl.bindFramebuffer(gl.FRAMEBUFFER, t.f); gl.framebufferTexture2D(gl.FRAMEBUFFER, gl.COLOR_ATTACHMENT0, gl.TEXTURE_2D, t.c, 0); gl.framebufferTexture2D(gl.FRAMEBUFFER, gl.COLOR_ATTACHMENT1, gl.TEXTURE_2D, t.e, 0); gl.bindRenderbuffer(gl.RENDERBUFFER, t.d); gl.renderbufferStorage(gl.RENDERBUFFER, gl.DEPTH_COMPONENT16, S, S); gl.framebufferRenderbuffer(gl.FRAMEBUFFER, gl.DEPTH_ATTACHMENT, gl.RENDERBUFFER, t.d); gl.drawBuffers([gl.COLOR_ATTACHMENT0, gl.COLOR_ATTACHMENT1]); gl.bindFramebuffer(gl.FRAMEBUFFER, t.g); gl.framebufferTexture2D(gl.FRAMEBUFFER, gl.COLOR_ATTACHMENT0, gl.TEXTURE_2D, t.o, 0); return this.T[k] = t;
  }
  // o: B box size, ss samples, org feet position in the box, px pixels per game pixel, R D F view axes
  render(sk, cloths, o) {
    const r = this.r, gl = this.gl; r.flush(); const t = this.target(o.B, o.ss), P = this.pm; gl.bindFramebuffer(gl.FRAMEBUFFER, t.f); gl.viewport(0, 0, t.S, t.S); gl.disable(gl.BLEND); gl.enable(gl.DEPTH_TEST); gl.depthFunc(gl.LEQUAL); gl.depthMask(true); gl.clearColor(0, 0, 0, 0); gl.clearDepth(1); gl.clear(gl.COLOR_BUFFER_BIT | gl.DEPTH_BUFFER_BIT);
    gl.useProgram(P.p); gl.uniform4fv(P.u['bn[0]'], sk.m); r.set(P, { R: o.R, D: o.D, F: o.F, org: o.org, box: o.B, px: o.px, lit: o.lit, time: o.time, glow: o.glow || 0, blink: o.blink || 0, wet: o.wet || 0, bare: o.bare || 0 }); o.life.uniforms(gl, P, o.soft, o.windy || .3); gl.activeTexture(gl.TEXTURE0); gl.bindTexture(gl.TEXTURE_2D, this.skin); gl.uniform1i(P.u.skn, 0);
    gl.bindVertexArray(this.body.a); gl.drawElements(gl.TRIANGLES, this.n, gl.UNSIGNED_SHORT, 0); this.sew(cloths, o.bare, (g, n) => { g = g === 2 ? 3 : g; const Q = this.gm; gl.useProgram(Q.p); if (g === 3 && Q.u.amC) { gl.activeTexture(gl.TEXTURE8); gl.bindTexture(gl.TEXTURE_2D, this.amC); gl.uniform1i(Q.u.amC, 8); gl.activeTexture(gl.TEXTURE0); } r.set(Q, { R: o.R, D: o.D, F: o.F, org: o.org, box: o.B, px: o.px, lit: o.lit, scl: U }); gl.uniform1i(Q.u.gk, g); gl.drawElements(gl.TRIANGLES, n, gl.UNSIGNED_SHORT, 0); });
    gl.disable(gl.DEPTH_TEST); gl.bindFramebuffer(gl.FRAMEBUFFER, t.g); gl.viewport(0, 0, t.B, t.B); gl.clear(gl.COLOR_BUFFER_BIT); const Q = this.pr; gl.useProgram(Q.p); gl.activeTexture(gl.TEXTURE1); gl.bindTexture(gl.TEXTURE_2D, t.e); gl.activeTexture(gl.TEXTURE0); gl.bindTexture(gl.TEXTURE_2D, t.c); gl.uniform1i(Q.u.t, 0); gl.uniform1i(Q.u.q, 1); gl.uniform1i(Q.u.ss, o.ss); gl.bindVertexArray(this.empty); gl.drawArrays(gl.TRIANGLES, 0, 3); gl.bindVertexArray(null); r.curTex = null; if (r.cur) { gl.bindFramebuffer(gl.FRAMEBUFFER, r.cur.f); gl.viewport(0, 0, r.cur.w, r.cur.h); } return t;
  }
}

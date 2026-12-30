import { isCast } from './cast3d.js';
import { isThing } from './things3d.js';
// Layered pixel renderer. Everything is drawn into small off-screen layers at
// "chunky pixel" size; one final full-resolution pass combines them with
// smooth light, water, glow and colour grading.
export const EMPTY_Y = 1e6;
const VS = `#version 300 es
in vec2 p; in vec2 uv; in vec4 c; in vec4 m; uniform vec2 res; uniform vec2 ts; out vec2 v; out vec4 vc; out vec4 vm;
void main(){ gl_Position=vec4(p.x/res.x*2.-1., p.y/res.y*2.-1., 0, 1); v=uv/ts; vc=c; vm=m; }`;
// m.x desaturation, m.y flash to white, m.z force unlit, m.w dissolve
const FS = `#version 300 es
precision highp float; in vec2 v; in vec4 vc; in vec4 vm; uniform sampler2D t; out vec4 o;
void main(){ vec4 q=texture(t,v); if(q.a<.1) discard; 
 if(vm.w>0.){ vec2 g=floor(gl_FragCoord.xy); if(fract(sin(dot(g,vec2(12.9,78.2)))*43758.5)<vm.w) discard; }
 float l=dot(q.rgb,vec3(.3,.55,.15)); q.rgb=mix(q.rgb,vec3(l)*vec3(.92,.94,1.),vm.x)*vc.rgb; q.rgb=mix(q.rgb,vec3(1.),vm.y);
 o=vec4(q.rgb, vm.z>.5?.7:(q.a>.95?vc.a:.7)); }`;
const FSADD = `#version 300 es
precision highp float; in vec2 v; in vec4 vc; in vec4 vm; uniform sampler2D t; out vec4 o;
void main(){ vec4 q=texture(t,v); if(q.a<.1) discard; o=vec4(q.rgb*vc.rgb*vc.a, vm.x*vc.a); }`;
const VQ = `#version 300 es
out vec2 v; void main(){ v=vec2((gl_VertexID<<1)&2, gl_VertexID&2); gl_Position=vec4(v*2.-1.,0,1); }`;
const NOISE = `
float h1(vec2 p){ p=fract(p*vec2(.1031,.1030)); p+=dot(p,p.yx+33.33); return fract((p.x+p.y)*p.x*7.); }
float vn(vec2 p){ vec2 i=floor(p),f=fract(p); f=f*f*(3.-2.*f); return mix(mix(h1(i),h1(i+vec2(1,0)),f.x),mix(h1(i+vec2(0,1)),h1(i+vec2(1,1)),f.x),f.y); }
float fb(vec2 p){ return vn(p)*.55+vn(p*2.1+7.)*.3+vn(p*4.3+3.)*.15; }`;
const SKY = `#version 300 es
precision highp float; uniform vec2 res, cam; uniform vec3 top, mid, low, sunC, hill; uniform vec4 sun; uniform float stars, mist, seaY, time, flash, hills, aurora; out vec4 o; ${NOISE}
void main(){ vec2 px=floor(gl_FragCoord.xy); float k=clamp(px.y/max(seaY-cam.y,res.y*.62),0.,1.2);
 vec3 c=mix(top,mid,smoothstep(0.,.5,k)); c=mix(c,low,smoothstep(.42,.95,k));
 float d=distance(px,sun.xy); c+=sunC*sun.w*(exp(-d/22.)*.42+exp(-d/95.)*.2); if(d<sun.z) c=mix(c,sunC*vec3(1.02,1.,.94)+.05,clamp(sun.w*1.3,0.,1.));
 if(stars>0.){ vec2 q=px+floor(cam*vec2(.04,.03)); float s=h1(q); if(s>.9974) c+=stars*(.35+.65*sin(time*2.+s*9e3)*.5+.3)*(1.-k)*vec3(.9,.95,1.2);
  if(aurora>0.){ float a=fb(vec2(px.x*.012+cam.x*.0008+time*.03,time*.05)); float b=smoothstep(.0,.12,k-.08-a*.22)*smoothstep(.55,.1,k-a*.2); b*=.6+.4*vn(vec2(px.x*.25+cam.x*.02,time*.3)); c+=aurora*b*mix(vec3(.1,.75,.5),vec3(.45,.3,.9),smoothstep(.1,.45,k)); } }
 if(hills>0.) for(int i=0;i<3;i++){ float f=float(i), par=.05+f*.07; float x=px.x+floor(cam.x*par); float y0=seaY-cam.y*(.55+f*.13)-seaY*(.45-f*.13)*.62-16.+f*9.;
   float hgt=(fb(vec2(x*.008+f*37.,f*5.))-.32)*(150.-f*34.)*hills+vn(vec2(x*.09,f))*3.; if(px.y>y0+20.-hgt) c=mix(c,mix(hill,low,.66-f*.16),.75); }
 c+=mist*vec3(.62,.62,.72)*exp(-abs(px.y-(seaY-cam.y))/34.)*.42; c+=flash*vec3(.5,.52,.66);
 o=vec4(c,1); }`;
const FINAL = `#version 300 es
precision highp float; precision highp sampler2D;
uniform sampler2D bg, back, terr, spr, fx, light, water, bloom;
uniform vec2 screen, res, off, cam, lres, lorg; uniform float scale, lcell, time, storm, sat, vig, flash, night, fade; uniform vec3 wTop, wDeep, wCrest, sky, tone; uniform vec3 fadeC; uniform vec4 wave; uniform vec3 sunP; uniform float pulse;
out vec4 o; ${NOISE}
vec4 L4(vec2 w){ vec2 p=(w-lorg)/lcell-.5, i=floor(p), f=p-i; // smooth (B-spline) lookup
 vec2 w0=(1.-f)*(1.-f)*(1.-f)/6., w1=(4.-6.*f*f+3.*f*f*f)/6., w3=f*f*f/6., w2=1.-w0-w1-w3, a=w0+w1, b=w2+w3;
 vec2 u=(i-1.+w1/a+.5)/lres, v=(i+1.+w3/b+.5)/lres;
 return a.y*(a.x*texture(light,vec2(u.x,u.y))+b.x*texture(light,vec2(v.x,u.y)))+b.y*(a.x*texture(light,vec2(u.x,v.y))+b.x*texture(light,vec2(v.x,v.y))); }
float lum(vec3 c){ return dot(c,vec3(.3,.55,.15)); }
void main(){
 vec2 g=vec2(gl_FragCoord.x, screen.y-gl_FragCoord.y)/scale+off; ivec2 ip=ivec2(floor(g)); vec2 wp=cam+vec2(ip)+.5, ws=cam+g;
 vec4 lt=L4(mix(wp,ws,.7)); vec3 L=lt.rgb;
 vec4 W=texelFetch(water,ivec2(ip.x,0),0), W2=texelFetch(water,ivec2(ip.x,1),0); float d=wp.y-W.x; bool wet=d>0.&&wp.y<W.y;
 vec3 c=texelFetch(bg,ip,0).rgb; vec4 b=texelFetch(back,ip,0);
 if(wet){ int dx=int(round(sin(wp.y*.19+time*2.4)*1.4*min(1.,d/14.))); b=texelFetch(back,ivec2(clamp(ip.x+dx,0,int(res.x)-1),ip.y),0); }
 vec3 bc=b.a>.95?b.rgb*L:b.rgb*max(L,vec3(.85))*1.12; if(b.a>.01) c=mix(c,bc,b.a>.6?1.:b.a);
 vec3 wcol=vec3(0);
 if(wet){ float crest=max(0.,-W.w); vec3 wl=min(L,sky*1.15);
  wcol=mix(wTop,wDeep,smoothstep(0.,150.,d+storm*18.)); float s=vn(vec2(wp.x*.02+time*.1,wp.y*.07)); wcol*=.94+.12*s;
  float glow=smoothstep(2.,22.,crest)*exp(-d/38.); wcol+=wCrest*glow*(.35+.65*storm);
  float ray=max(0.,vn(vec2((wp.x+wp.y*.42)*.045,time*.22))-.42)*exp(-d/170.)*(1.-storm)*(1.-night); wcol+=ray*vec3(.32,.42,.4)*sky;
  vec3 base=wcol*mix(vec3(lum(sky)),wl,.75); base+=min(max(vec3(0),L-sky*1.02),vec3(1.6))*vec3(.13,.36,.44)*.62;  // light carried through the water
  base+=vec3(.016,.075,.10)*smoothstep(30.,240.,d)*(.8+.4*vn(wp*.013+vec2(time*.06,0.)));
  float rd=d*1.05; ivec2 rp=ivec2(ip.x+int(sin(d*.8+time*3.)*1.3),int(W.x-cam.y-rd-2.)); if(rp.y>0&&d<46.){ float a=0.; vec3 rc=vec3(0); for(int k=-1;k<=1;k++){ vec4 q=texelFetch(spr,ivec2(clamp(rp.x+k,0,int(res.x)-1),rp.y),0); float e=step(.5,q.a); a+=e; rc+=q.rgb*e; } a/=3.; base=mix(base,base*.55+rc/3.*L*.16,a*.7*(1.-d/46.)); }
  float op=b.a>.01?mix(.5,.93,smoothstep(0.,230.,d)):.9; c=mix(c,base,op);
  if(d<1.6) c=mix(c,c*1.18+vec3(.05,.07,.08)*sky,.8); if(d<2.2&&W.z>.5) c=mix(c,vec3(.86,.93,.98)*max(L,vec3(.4)),min(1.,W.z*.5)); wcol=base; }
 vec4 t=texelFetch(terr,ip,0); 
 if(t.a>.01){ vec3 tl=L+sky*lt.a; float fl=max(0.,lum(L)-lum(sky)*1.05); vec3 tc=t.rgb*tl; tc=mix(tc,vec3(lum(t.rgb))*tl*1.3,clamp(fl*.5,0.,.6)); 
  if(d>0.&&wp.y<W.y&&W2.y>0.){ vec3 dry=tc; float e=0.; for(int k=2;k<=6;k+=2) e+=step(texelFetch(terr,ivec2(ip.x+k/2,max(0,ip.y-k)),0).a,.01); e/=3.; vec2 cp=wp*vec2(.11,.16); float ca=1.-abs(vn(cp+vec2(time*.5,time*.23))-vn(cp*1.4-vec2(time*.4,0.)))*5.; ca=max(0.,ca)*exp(-d/110.)*(1.-storm*.85); 
    tc*=mix(vec3(1.),vec3(.62,.86,1.02),smoothstep(0.,120.,d)*.8+.1); tc+=ca*.20*sky*vec3(.8,1.,1.)*(e+.12); tc=mix(tc,(wcol+wTop*.25*lum(sky))*.95+vec3(.03,.05,.07)*lum(sky),e*.52*exp(-d/200.)); tc=mix(dry,tc,W2.y); }
  c=mix(c,tc,t.a>.5?1.:t.a); }
 vec4 s=texelFetch(spr,ip,0);
 if(s.a>.01){ vec3 sc; if(s.a>.95) sc=s.rgb*(max(L,vec3(.12))*.98+.05); else if(s.a>.6) sc=s.rgb*1.15; else sc=s.rgb*L; if(wet) sc=mix(sc,wcol,s.a>.6&&s.a<.95?.12:mix(.3,.5,smoothstep(0.,160.,d))); c=mix(c,sc,s.a>.6?1.:s.a*1.4); }
 vec2 buv=g/res; vec4 f=texelFetch(fx,ip,0); c+=f.rgb; vec3 bl=texture(bloom,buv).rgb; c+=bl*1.35;
 float open=clamp(lum(L)/max(lum(sky),.05),0.,1.);
 { vec2 sd=g-sunP.xy; float an=atan(sd.y,sd.x), ln=length(sd); float ry=vn(vec2(an*8.+time*.06,2.))*.65+vn(vec2(an*21.-time*.09,5.))*.5; ry=max(0.,ry-.52)*smoothstep(12.,60.,ln)*exp(-ln/340.); c+=ry*sunP.z*open*(d>0.?.35:1.)*mix(vec3(1.,.88,.62),vec3(.55,.68,1.),night)*.62; }
 float des=W2.x; if(wave.w>0.){ float dw=distance(wp,wave.xy); des=mix(W2.x,W2.z,smoothstep(-5.,5.,dw-wave.z)); float rg=exp(-abs(dw-wave.z)/5.)+exp(-max(0.,wave.z-dw)/46.)*step(dw,wave.z)*.32; vec3 hue=.55+.45*cos(6.283*(dw*.006-time*.5+vec3(0.,.33,.67))); c+=rg*hue*wave.w; } float l=lum(c); c=mix(c,vec3(l)*vec3(.93,.96,1.03),des*.86*(1.-clamp(lum(bl)*2.,0.,.8))); c=mix(vec3(lum(c)),c,sat); c*=tone;
 vec2 q=gl_FragCoord.xy/screen-.5; c*=1.-vig*dot(q,q)*.7; c+=flash*vec3(.8,.86,1.); c=mix(c,fadeC,fade); c=c/(1.+max(0.,lum(c)-.86)*.35);
 o=vec4(pow(max(c,0.),vec3(1.)),1); }`;
const BLUR = `#version 300 es
precision highp float; in vec2 v; uniform sampler2D t; uniform vec2 dir; uniform float first; out vec4 o;
void main(){ vec3 c=vec3(0); float w=0.; for(int i=-6;i<=6;i++){ float k=exp(-float(i*i)/14.); vec4 q=texture(t,v+dir*float(i)); c+=(first>.5?q.rgb*min(q.a,1.):q.rgb)*k; w+=k; } o=vec4(c/w,1); }`;

export class Renderer {
  constructor(canvas) {
    this.cv = canvas; const gl = this.gl = canvas.getContext('webgl2', { antialias: false, alpha: false, preserveDrawingBuffer: !!window.__keep, powerPreference: 'high-performance' });
    if (!gl) throw new Error('WebGL2 is not available in this browser.');
    this.pS = this.prog(VS, FS, ['p', 'uv', 'c', 'm']); this.pA = this.prog(VS, FSADD, ['p', 'uv', 'c', 'm']); this.pSky = this.prog(VQ, SKY); this.pF = this.prog(VQ, FINAL); this.pB = this.prog(VQ, BLUR);
    this.MAX = 6000; this.data = new Float32Array(this.MAX * 6 * 12); this.n = 0; this.vb = gl.createBuffer(); this.va = gl.createVertexArray(); this.empty = gl.createVertexArray();
    gl.bindVertexArray(this.va); gl.bindBuffer(gl.ARRAY_BUFFER, this.vb); gl.bufferData(gl.ARRAY_BUFFER, this.data.byteLength, gl.DYNAMIC_DRAW);
    [[0, 2, 0], [1, 2, 8], [2, 4, 16], [3, 4, 32]].forEach(([i, s, o]) => { gl.enableVertexAttribArray(i); gl.vertexAttribPointer(i, s, gl.FLOAT, false, 48, o); });
    this.white = this.tex(1, 1, new Uint8Array([255, 255, 255, 255])); this.L = {}; this.lightTex = gl.createTexture(); this.waterTex = gl.createTexture();
    this.M0 = [0, 0, 0, 0]; this.W1 = [1, 1, 1, 1];
  }
  prog(v, f, attrs) {
    const gl = this.gl, p = gl.createProgram(); for (const [t, s] of [[gl.VERTEX_SHADER, v], [gl.FRAGMENT_SHADER, f]]) { const h = gl.createShader(t); gl.shaderSource(h, s); gl.compileShader(h); if (!gl.getShaderParameter(h, gl.COMPILE_STATUS)) throw new Error(gl.getShaderInfoLog(h)); gl.attachShader(p, h); }
    (attrs || []).forEach((a, i) => gl.bindAttribLocation(p, i, a)); gl.linkProgram(p); if (!gl.getProgramParameter(p, gl.LINK_STATUS)) throw new Error(gl.getProgramInfoLog(p));
    const u = {}; for (let i = 0; i < gl.getProgramParameter(p, gl.ACTIVE_UNIFORMS); i++) { const n = gl.getActiveUniform(p, i).name; u[n] = gl.getUniformLocation(p, n); } return { p, u };
  }
  tex(w, h, data) {
    const gl = this.gl, t = gl.createTexture(); gl.bindTexture(gl.TEXTURE_2D, t); gl.pixelStorei(gl.UNPACK_PREMULTIPLY_ALPHA_WEBGL, false);
    if (data && data.width) gl.texImage2D(gl.TEXTURE_2D, 0, gl.RGBA8, gl.RGBA, gl.UNSIGNED_BYTE, data); else gl.texImage2D(gl.TEXTURE_2D, 0, gl.RGBA8, w, h, 0, gl.RGBA, gl.UNSIGNED_BYTE, data || null);
    for (const [a, b] of [[gl.TEXTURE_MIN_FILTER, gl.NEAREST], [gl.TEXTURE_MAG_FILTER, gl.NEAREST], [gl.TEXTURE_WRAP_S, gl.CLAMP_TO_EDGE], [gl.TEXTURE_WRAP_T, gl.CLAMP_TO_EDGE]]) gl.texParameteri(gl.TEXTURE_2D, a, b);
    t.w = (data && data.width) || w; t.h = (data && data.height) || h; return t;
  }
  resize(sw, sh, scale) {
    const gl = this.gl; this.cv.width = sw; this.cv.height = sh; this.scale = scale; this.W0 = Math.ceil(sw / scale) + 2; this.H0 = Math.ceil(sh / scale) + 2; this.span(); }
  // the turned view needs to see further along the island than the screen is wide
  span() {
    const gl = this.gl; this.VW = this.W0; this.VH = this.H0; if (this.big) { this.VW = 1700; this.VH = 900; }
    const vw = this.W0, vh = this.H0;
    for (const n in this.L) { gl.deleteTexture(this.L[n].t); gl.deleteFramebuffer(this.L[n].f); }
    const mk = (w, h, lin) => { const t = this.tex(w, h), f = gl.createFramebuffer(); gl.bindFramebuffer(gl.FRAMEBUFFER, f); gl.framebufferTexture2D(gl.FRAMEBUFFER, gl.COLOR_ATTACHMENT0, gl.TEXTURE_2D, t, 0); if (lin) { gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_MIN_FILTER, gl.LINEAR); gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_MAG_FILTER, gl.LINEAR); } return { t, f, w, h }; };
    this.L = {}; for (const n of ['bg', 'back', 'terr', 'spr', 'fx']) this.L[n] = mk(vw, vh); const bw = vw >> 1, bh = vh >> 1; this.L.b1 = mk(bw, bh, 1); this.L.b2 = mk(bw, bh, 1);
  }
  begin(name, clear = true, add = false) { if (this.cap) { this.cur = name; return; }
    this.flush(); const gl = this.gl, l = this.L[name]; gl.bindFramebuffer(gl.FRAMEBUFFER, l.f); gl.viewport(0, 0, l.w, l.h); if (clear) { gl.clearColor(0, 0, 0, 0); gl.clear(gl.COLOR_BUFFER_BIT); }
    this.add = add; if (add) { gl.enable(gl.BLEND); gl.blendFunc(gl.ONE, gl.ONE); } else if (name === 'bg') { gl.enable(gl.BLEND); gl.blendFunc(gl.SRC_ALPHA, gl.ONE_MINUS_SRC_ALPHA); } else gl.disable(gl.BLEND); this.cur = l; this.curTex = null;
  }
  quad(tex, x0, y0, x1, y1, x2, y2, x3, y3, u0, v0, u1, v1, c, m) {
    if (this.cap) { const q = this.cap, X = q.cx, Y = q.cy; if (q.list.length < 6000) q.list.push({ a: (q.anchor ?? (x0 + x2) / 2) + X, z: q.zz ?? q.z, p: [x0 + X, y0 + Y, x1 + X, y1 + Y, x2 + X, y2 + Y, x3 + X, y3 + Y], t: tex !== this.white, uv: [u0, v0, u1, v1], c: c && [...c], m: m && [...m] }); return; }
    if (tex !== this.curTex || this.n >= this.MAX) { this.flush(); this.curTex = tex; } const d = this.data; let o = this.n * 72; c = c || this.W1; m = m || this.M0;
    const V = [x0, y0, u0, v0, x1, y1, u1, v0, x2, y2, u1, v1, x0, y0, u0, v0, x2, y2, u1, v1, x3, y3, u0, v1];
    for (let i = 0; i < 24; i += 4) { d[o++] = V[i]; d[o++] = V[i + 1]; d[o++] = V[i + 2]; d[o++] = V[i + 3]; d[o++] = c[0]; d[o++] = c[1]; d[o++] = c[2]; d[o++] = c[3]; d[o++] = m[0]; d[o++] = m[1]; d[o++] = m[2]; d[o++] = m[3]; } this.n++;
  }
  // a light or flame for the 3D view: k 1 glow, 2 flame, 3 shaft
  card(k, x, y, w, h, c, m, z) { const q = this.cap; if (q) q.list.push({ k, a: x + w / 2 + q.cx, z: z ?? q.zz ?? q.z, p: [x + q.cx, y + q.cy, x + w + q.cx, y + q.cy, x + w + q.cx, y + h + q.cy, x + q.cx, y + h + q.cy], c, m }); }
  rect(x, y, w, h, c, m) { this.quad(this.white, x, y, x + w, y, x + w, y + h, x, y + h, 0, 0, 1, 1, c, m); }
  flush() {
    if (this.cap || !this.n) return; const gl = this.gl, P = this.add ? this.pA : this.pS; gl.useProgram(P.p); gl.uniform2f(P.u.res, this.cur.w, this.cur.h); gl.uniform2f(P.u.ts, this.curTex.w, this.curTex.h); gl.activeTexture(gl.TEXTURE0); gl.bindTexture(gl.TEXTURE_2D, this.curTex); gl.uniform1i(P.u.t, 0);
    gl.bindVertexArray(this.va); gl.bindBuffer(gl.ARRAY_BUFFER, this.vb); gl.bufferSubData(gl.ARRAY_BUFFER, 0, this.data.subarray(0, this.n * 72)); gl.drawArrays(gl.TRIANGLES, 0, this.n * 6); this.n = 0;
  }
  set(P, o) { const gl = this.gl; for (const k in o) { const l = P.u[k]; if (!l) continue; const v = o[k]; if (v == null) continue; if (typeof v === 'number') gl.uniform1f(l, v); else gl['uniform' + v.length + 'fv'](l, v); } }
  sky(o) { this.begin('bg'); const gl = this.gl; gl.useProgram(this.pSky.p); this.set(this.pSky, { res: [this.VW, this.VH], ...o }); gl.bindVertexArray(this.empty); gl.drawArrays(gl.TRIANGLES, 0, 3); }
  floatTex(t, w, h, data, lin) {
    const gl = this.gl; gl.bindTexture(gl.TEXTURE_2D, t); if (t.w !== w || t.h !== h) { gl.texImage2D(gl.TEXTURE_2D, 0, lin ? gl.RGBA16F : gl.RGBA32F, w, h, 0, gl.RGBA, gl.FLOAT, null); t.w = w; t.h = h; const f = lin ? gl.LINEAR : gl.NEAREST; for (const [a, b] of [[gl.TEXTURE_MIN_FILTER, f], [gl.TEXTURE_MAG_FILTER, f], [gl.TEXTURE_WRAP_S, gl.CLAMP_TO_EDGE], [gl.TEXTURE_WRAP_T, gl.CLAMP_TO_EDGE]]) gl.texParameteri(gl.TEXTURE_2D, a, b); }
    gl.texSubImage2D(gl.TEXTURE_2D, 0, 0, 0, w, h, gl.RGBA, gl.FLOAT, data);
  }
  final(light, water, o) {
    this.flush(); const gl = this.gl; gl.disable(gl.BLEND); gl.bindVertexArray(this.empty); gl.activeTexture(gl.TEXTURE0);
    const B = this.pB; gl.useProgram(B.p); gl.uniform1i(B.u.t, 0);
    let src = this.L.fx; for (let i = 0; i < 2; i++) { const d = i ? this.L.b2 : this.L.b1; gl.bindFramebuffer(gl.FRAMEBUFFER, d.f); gl.viewport(0, 0, d.w, d.h); gl.bindTexture(gl.TEXTURE_2D, src.t); this.set(B, { dir: i ? [0, 1.5 / d.h] : [1.5 / d.w, 0], first: i ? 0 : 1 }); gl.drawArrays(gl.TRIANGLES, 0, 3); src = d; }
    this.floatTex(this.lightTex, light.w, light.h, light.out, true); this.floatTex(this.waterTex, this.VW, 2, water, false);
    gl.bindFramebuffer(gl.FRAMEBUFFER, null); gl.viewport(0, 0, this.cv.width, this.cv.height); const F = this.pF; gl.useProgram(F.p);
    [['bg', this.L.bg.t], ['back', this.L.back.t], ['terr', this.L.terr.t], ['spr', this.L.spr.t], ['fx', this.L.fx.t], ['bloom', src.t], ['light', this.lightTex], ['water', this.waterTex]].forEach(([n, t], i) => { gl.activeTexture(gl.TEXTURE0 + i); gl.bindTexture(gl.TEXTURE_2D, t); gl.uniform1i(F.u[n], i); });
    this.set(F, { screen: [this.cv.width, this.cv.height], res: [this.VW, this.VH], scale: this.scale, lres: [light.w, light.h], lorg: [light.x0 * light.cell, light.y0 * light.cell], lcell: light.cell, ...o }); gl.drawArrays(gl.TRIANGLES, 0, 3); gl.activeTexture(gl.TEXTURE0);
  }
}
export class Atlas {
  constructor(r, img, js) { this.r = r; this.t = r.tex(0, 0, img); this.s = js.s; this.img = img; }
  frame(n, i) { const s = this.s[n]; return s.f[((i | 0) % s.f.length + s.f.length) % s.f.length]; }
  // draws at screen pixel x,y (feet). o: flip, c tint, m effects, rot, sc
  draw(n, i, x, y, flip, c, m, sc = 1, rot = 0) { const q = this.r.cap; if (q) { if (n === 'boat' || n === 'stone') return; if (isCast(n)) { q.cast.push({ n, f: flip, x: x + q.cx, y: y + q.cy, z: q.z, c, m, sc, rot, ent: q.ent }); return; } if (q.things && isThing(n)) { q.things.push({ n, i, f: flip, x: x + q.cx, y: y + q.cy, z: q.z, c, m, sc, rot }); return; } q.anchor = x; this.put(n, i, x, y, flip, c, m, sc, rot); q.anchor = null; } else this.put(n, i, x, y, flip, c, m, sc, rot); }
  put(n, i, x, y, flip, c, m, sc, rot) {
    const f = this.frame(n, i), [X, Y, w, h, ox, oy] = f, r = this.r; x = Math.round(x); y = Math.round(y); const u0 = flip ? X + w : X, u1 = flip ? X : X + w;
    if (!rot && sc === 1) { const x0 = flip ? x - (w - ox) + 1 : x - ox, y0 = y - oy; if (x0 > r.VW || y0 > r.VH || x0 + w < 0 || y0 + h < 0) return; r.quad(this.t, x0, y0, x0 + w, y0, x0 + w, y0 + h, x0, y0 + h, u0, Y, u1, Y + h, c, m); return; }
    const cs = Math.cos(rot) * sc, sn = Math.sin(rot) * sc, a = flip ? -(w - ox) : -ox, b = a + w, d = -oy, e = d + h; const P = (p, q) => [x + p * cs - q * sn, y + p * sn + q * cs]; const [p0, p1, p2, p3] = [P(a, d), P(b, d), P(b, e), P(a, e)]; r.quad(this.t, ...p0, ...p1, ...p2, ...p3, u0, Y, u1, Y + h, c, m);
  }
}

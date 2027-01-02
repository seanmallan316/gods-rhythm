shader_type spatial; render_mode ambient_light_disabled, cull_disabled;
// the Umbralith: black scales, fire in the cracks between them, one bare place at the root of his throat. COLOR: r = that place, g = skin of the wings
#include "lit.gdshaderinc"
#include "sun.gdshaderinc"
uniform sampler2D tex : source_color, filter_linear_mipmap_anisotropic; uniform sampler2D nrm : filter_linear_mipmap_anisotropic; uniform sampler2D grain : filter_linear_mipmap, repeat_enable; uniform float head = 0.0; /* 1: this is the head, a sculpture of its own; COLOR.r there = flesh of the mouth, the deeper the more */ uniform float glow_ = 0.0; uniform float ember = .6; uniform float throat = 0.0; uniform float healed = 0.0; uniform float flash = 0.0; uniform float veil = 0.0;
const float TEXEL = 0.334; uniform vec4 load_ = vec4(0.0); uniform vec3 wnL = vec3(0.0, 1.0, 0.0); uniform vec3 wnR = vec3(0.0, 1.0, 0.0); uniform vec4 body_ = vec4(0.0); // load_: how hard the air presses under the left and the right wing, how fast it streams, the clock. body_: breath, the stroke's muscle, a shock running through him, fire
uniform vec4 gale_ = vec4(0.0); // what the airstream does to him: how hard it tears at the wings, at the body, the clock of the wind (it runs faster the faster he flies), the clock of the slow swell
// waves run over the skin of the wings from the front edge to the torn one and grow on the way; along the body a wave goes through the scales. u: UV2, a: how free the skin is here, g: 1 wing, 0 body
float rip_w(vec2 u, float a, float lf) { float F = gale_.z + lf * 1.7, e = smoothstep(.25, .95, u.x); float x = u.x * 42.0 + sin(u.y * 19.0 + gale_.w * 1.3) * 1.1, y = u.x * 79.0 - u.y * 33.0; return a * gale_.x * (.35 + .9 * e) * (sin(x + u.y * 12.0 - F) * .0125 + sin(y - F * 1.63) * .0060); }
float rip_b(vec2 u) { float x = u.x * 62.0 - gale_.z * .9; return gale_.y * (sin(x + u.y * 26.0) * .0022 + sin(x * 1.7 - u.y * 41.0 + 1.3) * .0012); }
varying vec3 ex; varying vec4 mc;
#define free_ ex.x
#define lf_ ex.y
#define sg_ ex.z
#define mk mc.xy
#define cr mc.zw
varying vec3 wp; varying vec3 op; 
void vertex() {
	vec3 v = VERTEX; float a = COLOR.a, lf = step(0.0, v.x), T = load_.w; vec3 wn = mix(wnR, wnL, lf); float ld = mix(load_.y, load_.x, lf);
	float fl = sin(dot(v, vec3(23.0, 9.0, 31.0)) - gale_.w * 2.6) * .6 + sin(dot(v, vec3(-41.0, 17.0, 55.0)) - gale_.w * 4.3) * .4; // the skin of the wing fills like a sail; where it is slack it flutters
	v += wn * a * (ld * .052 + fl * (.0045 + .006 * load_.z * (1.0 - .6 * abs(ld)))) + wn * rip_w(UV2, a, lf) * (1.0 - .35 * abs(ld)) + NORMAL * (1.0 - COLOR.g) * rip_b(UV2); free_ = a; lf_ = lf; sg_ = dot(NORMAL, wn) < 0.0 ? -1.0 : 1.0; float rb = COLOR.b; v += NORMAL * rb * ((body_.x - .5) * .016 + body_.y * .012 * smoothstep(.05, -.05, NORMAL.y)); // ribs rise and sink, the breast muscle swells with each stroke
	float ring = sin(length(v - vec3(0.0, .30, .10)) * 34.0 - T * 21.0) * body_.z; v += NORMAL * (1.0 - COLOR.g) * (ring * .0035 + body_.w * .0022 * sin(v.z * 60.0 + v.y * 40.0 - T * 46.0)); // a heavy step runs through the flesh; fire makes the throat tremble
	VERTEX = v; op = v; mk = COLOR.rg; cr = vec2(a * ld, rb); wp = (MODEL_MATRIX * vec4(v, 1.0)).xyz;
}
void fragment() {
	if (veil > .001 && ign(FRAGCOORD.xy) < veil) discard;
	float D = distance(wp, cam_at); vec3 V = normalize(cam_at - wp), c = texture(tex, UV).rgb, n = normalize(NORMAL); vec4 q = texture(nrm, UV); vec2 b = (q.rg * 2.0 - 1.0) * 1.35 * smoothstep(120.0, 30.0, D); float ro = q.b, L = lum(c);
	// the picture lies evenly on him when he stands at rest. Where it is crowded the scales are pushed over one another, where it is drawn out they part and the glow between them shows
	vec3 w1 = dFdx(op), w2 = dFdy(op); vec2 v1 = dFdx(UV), v2 = dFdy(UV); float st = clamp(sqrt(abs(v1.x * v2.y - v1.y * v2.x) / max(length(cross(w1, w2)), 1e-12)) / TEXEL, .55, 1.8); st = mix(st, 1.0, head); float nr = smoothstep(90.0, 30.0, D) * (1.0 - mc.y); b *= mix(1.0, pow(st, 1.3), nr); c *= mix(1.0, mix(1.16, .74, smoothstep(.75, 1.5, st)), nr);
	{ vec3 a1 = dFdx(VERTEX), a2 = dFdy(VERTEX); float h = (rip_w(UV2, max(free_, mc.y * .35), lf_) * sg_ + rip_b(UV2) * (1.0 - mc.y)) * 18.7, hx = dFdx(h), hy = dFdy(h); vec3 r1 = cross(a2, n), r2 = cross(n, a1); float dt = dot(a1, r1); if (abs(dt) > 1e-9) n = normalize(n - clamp((r1 * hx + r2 * hy) / dt, vec3(-1.4), vec3(1.4)) * smoothstep(160.0, 60.0, D)); }
	b *= 1.0 + .75 * (1.0 - mc.y) * gale_.y * sin(UV2.x * 62.0 - gale_.z * .9 + UV2.y * 26.0); // the scales stand up and lie down as the wave goes by
	if (!FRONT_FACING) n = -n;
	float wing = mc.y * (1.0 - smoothstep(.10, .22, abs(L - .02) * 0.0)), red = smoothstep(.0, .07, c.r - max(c.g, c.b) * 1.5), flesh = head * smoothstep(.02, .16, c.r - c.g * 1.25) * smoothstep(2.6, 1.5, c.g / (c.b + .004)), fire = mix(red * smoothstep(.16, .42, c.r), smoothstep(2.0, 3.2, c.r / (c.g + .003)) * smoothstep(1.5, 2.4, c.g / (c.b + .003)) * smoothstep(.10, .30, c.r), head), sk = mc.y * red * (1.0 - fire);
	vec3 p1 = dFdx(VERTEX), p2 = dFdy(VERTEX); vec2 u1 = dFdx(UV), u2 = dFdy(UV); vec3 x1 = cross(p2, n), x2 = cross(n, p1), T = x1 * u1.x + x2 * u2.x, B = x1 * u1.y + x2 * u2.y; float sg = sign(dot(cross(p1, p2), n)); T *= sg; B *= sg; float im = inversesqrt(max(max(dot(T, T), dot(B, B)), 1e-20)); n = normalize(n * sqrt(max(.05, 1.0 - min(dot(b, b), .9))) + T * im * b.x - B * im * b.y);
	c = mix(c, vec3(L) * vec3(1.10, 1.0, .90), .85 * smoothstep(-.002, .012, c.b - c.r * .92)); /* ash and iron, never blue */ c *= 1.25; c = mix(c, c * vec3(.80, .42, .42), flesh); ro = mix(ro, .30, flesh); vec3 gold = mix(vec3(.16, .12, .07), vec3(.95, .70, .34), smoothstep(.01, .22, L)) * (.25 + 1.6 * L) + vec3(.05, .035, .015); c = mix(c, gold, healed * (1.0 - sk) * (1.0 - flesh)); c = mix(c, vec3(.55, .30, .12) * (.4 + 2.0 * L), healed * sk);
	vec3 N = normalize((INV_VIEW_MATRIX * vec4(n, 0.0)).xyz), R = reflect(-V, N); float nv = max(0.0, dot(N, V)), fr = pow(1.0 - nv, 5.0), ao = mix(.50, 1.0, smoothstep(-.9, .5, N.y)) * mix(.66, 1.05, smoothstep(.01, .16, L)), wt = wet * smoothstep(-.2, .7, N.y); c *= mix(1.0, .62, wt); ro = mix(ro, .22, wt * .8);
	matter(.45, 0.0, max(.46, ro * .9), .9); l_thin = .55 * sk; l_tc = mix(vec3(1.0, .16, .08), vec3(1.0, .7, .3), healed); NORMAL = normalize((VIEW_MATRIX * vec4(N, 0.0)).xyz); if (!FRONT_FACING) NORMAL = NORMAL;
	// dull old scales: they take the light of the sky, not its colour
	vec3 env = skyenv(R, 2.0 + ro * 4.0); env = mix(vec3(lum(env)) * vec3(1.06, 1.0, .92), env, .15); float gl = lum(amb_u); vec3 al = around(N, ao, .3); al = mix(vec3(lum(al)) * vec3(1.05, 1.0, .93), al, .25); vec3 k = c * al + c * fill_c * (.45 + .4 * nv) + env * .020 * (1.0 - ro) * ao + env * fr * .10 * (1.0 - ro * .6) + (min(sun_c, vec3(1.6)) * .22 + gl * .30) * smoothstep(.55, 1.0, 1.0 - nv) * (.035 + c) * smoothstep(-.2, .7, N.y);
	float pu = .62 + .38 * sin(TIME * 2.1 - op.y * 9.0 + op.z * 7.0) + .25 * (texture(grain, op.zy * 2.0 + TIME * .03).r - .5); vec3 hot = mix(vec3(2.6, .42, .07), vec3(2.3, 1.45, .45), healed); k += hot * fire * ember * pu * mix(1.0, mix(1.9, .6, smoothstep(.7, 1.35, st)), nr);
	float deep = mc.x * head; k += mix(vec3(2.9, .74, .10), vec3(2.6, 1.7, .6), healed) * deep * glow_ * (.55 + .45 * smoothstep(.3, .7, texture(grain, op.zy * 5.0 + vec2(0.0, TIME * .35)).r)) * (.12 + 1.5 * deep * deep);
	float th = smoothstep(.02, .75, mc.x) * (1.0 - head), ve = smoothstep(.42, .60, texture(grain, op.xy * 7.0 + vec2(0.0, TIME * .12)).r); k += (vec3(2.5, .95, .16) * th * th * (.16 + .5 * smoothstep(.02, .30, L) + 1.1 * ve * ve) + vec3(1.9, .45, .06) * smoothstep(.0, .5, mc.x) * (1.0 - head) * .18) * throat * (.85 + .15 * sin(TIME * 23.0)); k += vec3(1.0, .42, .18) * flash * flash * (.012 + .26 * pow(1.0 - nv, 4.0) + .7 * fire);
	ALBEDO = drained(c, wp); EMISSION = k; ROUGHNESS = 1.0; FOG = air(wp);
}

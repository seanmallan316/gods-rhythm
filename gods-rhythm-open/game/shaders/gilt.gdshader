shader_type spatial; render_mode ambient_light_disabled, cull_back;
// gold, wood, cut crystal, enamel: the Helix and the band on his wrist, made to be looked at from very near
#include "lit.gdshaderinc"
#include "sun.gdshaderinc"
uniform vec3 tint : source_color = vec3(1.0); uniform float lit = 0.0; uniform float run = -1.0; uniform vec3 hue : source_color = vec3(.6, .9, 1.0); uniform float heat = 0.0; uniform float pick = -1.0; uniform float size = 1.0;
varying vec3 wp; varying vec3 op; varying vec3 on; varying flat float kind; varying float al;
void vertex() { wp = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz; op = VERTEX * size; on = NORMAL; kind = UV2.x; al = UV2.y; }
float h3(vec3 p) { p = fract(p * vec3(.1031, .1030, .0973)); p += dot(p, p.yxz + 33.33); return fract((p.x + p.y) * p.z); }
float n3(vec3 p) { vec3 i = floor(p), f = fract(p); f = f * f * (3.0 - 2.0 * f); return mix(mix(mix(h3(i), h3(i + vec3(1, 0, 0)), f.x), mix(h3(i + vec3(0, 1, 0)), h3(i + vec3(1, 1, 0)), f.x), f.y), mix(mix(h3(i + vec3(0, 0, 1)), h3(i + vec3(1, 0, 1)), f.x), mix(h3(i + vec3(0, 1, 1)), h3(i + vec3(1, 1, 1)), f.x), f.y), f.z); }
void fragment() {
	float D0 = distance(wp, cam_at), near0 = smoothstep(2.4, .7, D0); vec3 c = COLOR.rgb; int k = int(kind + .5); vec3 k0; matter(.35, 0.0, .30, 2.6);
	c = c * c * mix(vec3(1.0), c, .35); vec3 Vw = normalize(cam_at - wp);
	if (k == 0) { // gold: beaten, a little worn, dark where nobody wipes it
		float b = n3(op * 520.0) * .55 + n3(op * 1400.0) * .45, g = n3(op * 90.0); NORMAL = relief(VERTEX, NORMAL, b * .00016 * near0, 1.0); c *= mix(vec3(.92, .42, .07), vec3(1.0, .60, .16), g) * mix(.62, 1.0, smoothstep(.25, .6, b)); l_ro = .26 + .10 * g; }
	else if (k == 1) { float r = n3(vec3(op.x * 60.0, op.yz * 700.0)) * .6 + n3(vec3(op.x * 160.0, op.yz * 2100.0)) * .4; NORMAL = relief(VERTEX, NORMAL, r * .00025 * near0, 1.0); c *= mix(.62, 1.28, r); l_ro = .40; l_sp = .9; }
	else if (k == 4) { float r = n3(op * 800.0) * .5 + n3(op * 330.0) * .5; NORMAL = relief(VERTEX, NORMAL, r * .0006 * near0, 1.0); c *= mix(.6, 1.35, r); l_ro = .55; l_sp = 1.2; }
	else if (k == 3) { c = mix(c, tint * vec3(.05), .9) + tint * .018; c *= .7 + .6 * n3(op * 260.0); l_ro = .16; l_sp = 3.0; }
	else if (k == 6) { l_ro = .3; l_sp = 3.0; }
	vec3 N = normalize((INV_VIEW_MATRIX * vec4(NORMAL, 0.0)).xyz); float nv = max(0.0, dot(NORMAL, VIEW)), fr = pow(1.0 - nv, 4.0); vec3 R = reflect(-Vw, N); float ao = mix(.66, 1.0, smoothstep(-.8, .4, N.y));
	k0 = c * around(N, ao, .3) + c * fill_c * (nv * .6 + .3);
	if (k == 0) { vec3 sk1 = skyenv(R, 2.6); float up = smoothstep(-.35, .75, R.y + .25 * n3(op * 60.0)); k0 = c * around(N, ao, .3) * .16 + c * sk1 * mix(.10, .62, up * up) + (c * .5 + .5) * fr * sk1 * .30 + c * fill_c * .22 * pow(max(0.0, dot(R, normalize(vec3(sun_d.x, .9, sun_d.z) + Vw * .8))), 8.0); k0 *= ao; }
	else if (k == 2 || k == 5) {
		vec3 t = c * tint; float f = k == 2 ? .10 + .55 * h3(floor(on * 7.0) + 3.0) : .55; vec3 T = refract(-Vw, N, .72); float deep = n3(op * 260.0 + T * 3.0); float L = lit; if (k == 5 && run > -.5) L = max(L, exp(-pow((al - run) * 9.0, 2.0)) * 1.6); if (pick >= 0.0 && al > .05) L = max(L, (1.0 - step(.02, abs(al - pick))) * 1.3);
		float tw = pow(max(0.0, n3(op * 900.0 + Vw * 14.0) - .62) * 2.6, 2.0) * near0;
		k0 = t * (skyenv(T, 3.0) * (.22 + .45 * f) + skyenv(R, 1.5) * (.10 + fr * .9)) + t * t * (.05 + .16 * deep + f * .14) + vec3(tw) * .8 * (t * .6 + .5) + fr * .35 * (t + .3);
		k0 += (t * t * 1.5 + t * .5 + vec3(.25) * nv * nv) * L * (1.1 + .5 * deep); c = t * .35; l_thin = .8; l_tc = t; l_ro = .12; l_sp = 4.0; }
	else k0 += skyenv(R, 3.0) * (k == 3 ? .07 + fr * .6 : .03 + fr * .3) * ao;
	k0 += hue * heat * (.25 + fr * 1.2); ALBEDO = c * (k == 0 ? .30 : k == 2 || k == 5 ? .5 : .8); EMISSION = k0; ROUGHNESS = 1.0; FOG = air(wp);
}

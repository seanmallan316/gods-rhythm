// Everything built or made of stone. colour = tint, alpha = how open it lies to the sky, uv2.x = what it is made of
#include "lit.gdshaderinc"
#include "sun.gdshaderinc"
uniform sampler2DArray surf : source_color, filter_linear_mipmap, repeat_enable; uniform sampler2DArray surf_n : filter_linear_mipmap, repeat_enable; uniform sampler2DArray surf_r : filter_linear_mipmap, repeat_enable; uniform float moss = 1.0; uniform bool sculpt = false; uniform vec4 tint : source_color = vec4(1.0);
varying vec3 op; varying vec3 on; varying flat int kd; varying vec3 wp; varying vec3 vc; varying vec2 ao_lit;
#define ao0 ao_lit.x
#define lit0 ao_lit.y
const float SC[20] = { .214, .15, .257, .1875, .15, .12, .15, .29, .214, .138, .164, .31, .29, .209, .333, .257, .214, .128, .15, .164 };
uniform float belly = 0.0; // the boat's sail: how full of wind
void vertex() {
	if (belly > .001 && VERTEX.y > 2.3) {
		vec2 q = vec2((VERTEX.x + 2.05) / 2.55, (VERTEX.y - 2.42) / 3.05); float a = clamp(q.x * (1.0 - q.x) * 4.0, 0.0, 1.0), b = clamp(q.y * (1.06 - q.y) * 3.7, 0.0, 1.0), th = 1.0 - smoothstep(.24, .40, abs(VERTEX.z - .1));
		VERTEX.z += th * (sqrt(a) * b * belly * .95 + a * b * sin(TIME * 9.0 + q.x * 7.0 - q.y * 5.0) * .025 * (1.0 + belly)); if (VERTEX.y > 5.3 && VERTEX.x < .3 && VERTEX.x > -1.05 && abs(VERTEX.z) < .05) VERTEX.z += sin(TIME * 17.0 + VERTEX.x * 6.0) * .15 * (.3 - VERTEX.x) * belly;
	}
	vec3 sc = vec3(length(MODEL_MATRIX[0].xyz), length(MODEL_MATRIX[1].xyz), length(MODEL_MATRIX[2].xyz)); op = VERTEX * sc; on = NORMAL; kd = int(UV2.x + .5); vec3 o = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz; vc = COLOR.rgb * 1.275; ao0 = COLOR.a; lit0 = 0.0; if (sculpt) { vc = COLOR.rgb * 1.08; ao0 = .72 + .28 * smoothstep(-.6, .6, NORMAL.y); lit0 = COLOR.a; kd = UV2.x < -.5 ? 21 : int(UV2.x + .5); }
	if (kd == 28) { vec2 W = gust(o.xz, TIME).xz; float a = COLOR.a, os = sin(TIME * 3.1 + o.x * 3.8 + o.y * 1.8) * .6 + sin(TIME * 5.3 + o.x * 6.7) * .4; o.xz += (W * .30 + vec2(0.0, 1.0) * os * (.06 + .12 * length(W))) * a; o.y += length(W) * a * .09 * (1.6 + os); o += shoved(o) * (.3 + a) * .8; VERTEX = (inverse(MODEL_MATRIX) * vec4(o, 1.0)).xyz; ao0 = 1.0; }
	wp = o;
}
void fragment() {
#ifdef SLIM
	if (!IN_SHADOW_PASS) { vec3 ab = hero + vec3(0.0, 1.0, 0.0) - cam_at; float t = clamp(dot(wp - cam_at, ab) / dot(ab, ab), 0.0, 1.0), g0 = (1.0 - smoothstep(.35, .9, distance(wp, cam_at + ab * t))) * step(t, .86); g0 = max(g0, 1.0 - smoothstep(1.6, 3.6, distance(wp, cam_at))) * (1.0 - step(.5, mood.z)); if (ign(FRAGCOORD.xy) < g0 * 1.02) discard; }
#endif
	vec3 n = normalize(on), n0; mat3 MN = MODEL_NORMAL_MATRIX; vec3 c; float ice = 0.0, metal = 0.0, em = 0.0, soft = 0.0, thin = 0.0, ro = .86, sp = 1.0, ao = ao0, cloth = 0.0; vec3 wn0 = normalize((INV_VIEW_MATRIX * vec4(normalize(MN * n), 0.0)).xyz);
	if (kd < 20) {
		float l = float(kd); vec3 q = op * SC[kd], w = pow(abs(n), vec3(7.0)); w /= w.x + w.y + w.z; vec3 r = vec3(0.0), b = vec3(0.0); c = vec3(0.0); vec2 dx = vec2(0.0);
		if (w.x > .02) { vec3 u = vec3(q.z, -q.y, l); c += texture(surf, u).rgb * w.x; r += texture(surf_r, u).xyz * w.x; vec2 m = texture(surf_n, u).xy * 2.0 - 1.0; b += vec3(0.0, m.y, m.x) * w.x; }
		if (w.y > .02) { vec3 u = vec3(q.xz, l); c += texture(surf, u).rgb * w.y; r += texture(surf_r, u).xyz * w.y; vec2 m = texture(surf_n, u).xy * 2.0 - 1.0; b += vec3(m.x, 0.0, -m.y) * w.y; }
		if (w.z > .02) { vec3 u = vec3(q.x, -q.y, l); c += texture(surf, u).rgb * w.z; r += texture(surf_r, u).xyz * w.z; vec2 m = texture(surf_n, u).xy * 2.0 - 1.0; b += vec3(m.x, m.y, 0.0) * w.z; }
		float D0 = distance(wp, cam_at), cl0 = smoothstep(13.0, 4.0, D0); if (cl0 > .02) { bool X = w.x > w.y && w.x > w.z, Y = !X && w.y > w.z; vec2 q2 = (X ? vec2(q.z, -q.y) : Y ? q.xz : vec2(q.x, -q.y)) * 3.7 + .37; vec3 m2 = texture(surf_n, vec3(q2, l)).rgb; vec2 e2 = (m2.xy * 2.0 - 1.0) * cl0 * .75; b += X ? vec3(0.0, e2.y, e2.x) : Y ? vec3(e2.x, 0.0, -e2.y) : vec3(e2, 0.0); c *= mix(1.0, .72 + .56 * m2.b, cl0 * .8); }
		vec4 z = texture(noise_t, wp.xz * .034 + wp.y * .029); n = normalize(n + b * 1.35); c *= lin(min(vc, vec3(1.8))) * mix(.72, 1.22, z.r) * tint.rgb; ro = mix(.9, r.x, .7); ao = r.y * mix(.42, 1.0, ao0);
		if (mood.z < .5) {
			float up = wn0.y + (z.r - .5) * .9 + (r.z - .5) * .3; if (kd != 10 && kd != 6 && kd != 5) { float ms = smoothstep(.62, .95, up) * (kd == 4 || kd == 8 ? .16 : kd == 12 || kd == 11 || kd == 7 ? .25 : .62) * moss; c = mix(c, vec3(.075, .15, .035) * (.6 + r.z), ms); }
			float low = smoothstep(.60, .0, wp.y - h_lin(wp.xz)); ao *= 1.0 - low * .42; float wt = wet * clamp(wn0.y * .6 + .55, 0.0, 1.0); c *= 1.0 - .40 * wt; ro = mix(ro, .28, wt * .75); }
		if (kd == 6) { ro = .14; thin = 1.0; sp = 2.2; ice = 1.0; }
	}
	else if (kd == 26) { c = lin(vc); if (dot(MN * n, VIEW) < 0.0) n = -n; vec4 z = texture(noise_t, wp.xy * 1.26 + wp.z * .9); ro = .26 + .14 * z.r; sp = 6.0; metal = 1.0; ao = mix(.45, 1.0, ao0); c *= .8 + .35 * z.g; }
	else if (kd == 27) { // a window: sky on the glass by day, a warm room behind it at night
		vec2 v = UV, g = vec2(v.x * 2.0, v.y * 3.0), f = abs(fract(g) - .5); float bar = max(smoothstep(.40, .44, f.x), smoothstep(.41, .46, f.y)); float o2 = max(night, max(mood.y * .8, mood.x * .85)); float gl = .5 + .5 * sin((v.x + v.y * .7) * 5.0 + vc.r * 6.0); vec3 day = mix(lin(vec3(.20, .34, .48)), lin(vec3(.66, .84, .94)), gl * (1.0 - v.y) * .9); float r = length((v - vec2(.5, .62)) * vec2(1.0, .85)); vec3 wm = mix(vec3(2.1, 1.05, .30), vec3(1.05, .30, .05), smoothstep(.05, .62, r)) * (.92 + .08 * sin(TIME * 3.0 + vc.g * 40.0)); float cu = smoothstep(.30, .24, abs(v.x - .5) - .10 * v.y + .02 * sin(v.y * 22.0)); wm *= mix(.55, 1.0, cu);
		c = mix(day, wm * .40, max(o2, .22 * cu)); em = max(o2, .10 * cu) * .85; c = mix(c, lin(vec3(.40, .25, .19)), bar); em *= 1.0 - bar; ro = .35; sp = 1.5; }
	else if (kd == 29) { vec3 V = VIEW; vec3 vn = normalize(MN * n); if (dot(vn, V) < 0.0) { n = -n; vn = -vn; } vec3 g = lin(min(vc, vec3(1.2))); float fr = pow(1.0 - max(0.0, dot(vn, V)), 2.0), a = texture(noise_t, (wp.xy - V.xy * .61) * .47 + wp.z * .36).r, b2 = texture(noise_t, (wp.xy - V.xy * 1.4) * .74 + .4).g, fa = .5 + .5 * dot(wn0, normalize(vec3(-.5, .7, .5))); c = g * (.16 + .75 * fa * fa + .9 * smoothstep(.48, .72, a * .6 + b2 * .4)) + vec3(.8, .95, 1.0) * (fr * .35 + .5 * smoothstep(.80, .95, fa)); em = .34; ro = .12; sp = 3.0; }
	else if (kd == 28) { c = lin(vc) * (.93 + .07 * sin(UV.x * 60.0) * sin(UV.y * 60.0)); soft = .55; thin = .5; ro = .95; sp = .2; cloth = 1.0; }
	else { c = lin(min(vc, vec3(1.0))) * max(1.0, max(vc.r, max(vc.g, vc.b))); if (kd == 22) { em = 1.0; if (mood.z > .5) { float g2 = smoothstep(.30, .70, texture(noise_t, op.xz * .9 + op.y * 1.1).r), fr = max(0.0, dot(normalize(MN * n), VIEW)); c *= (.45 + .75 * g2) * mix(1.5, .62, fr) * mix(.75, 1.25, wn0.y * .5 + .5); } c *= mix(.16, mix(1.15, 1.05, mood.z), max(night, max(mood.y * .8, max(mood.z * .7, mood.x * .85)))); } else { ro = .6; soft = .2; ao = mix(.4, 1.0, ao0); vec4 z = texture(noise_t, op.xy * .55 + op.z * .47), z2 = texture(noise_t, op.xz * 1.7 + op.y * 1.3); c *= .70 + .42 * smoothstep(.30, .70, z.r) + .22 * smoothstep(.45, .60, z2.g); } }
	em = max(em, lit0 * mix(.12, .8, night));
	vec3 vn = normalize(MN * n); if (cloth > .5 && dot(vn, VIEW) < 0.0) vn = -vn; vec3 wn = normalize((INV_VIEW_MATRIX * vec4(vn, 0.0)).xyz);
	c = drained(c, wp); matter(soft, thin, ro, sp); if (ice > .5) l_tc = vec3(.30, .85, 1.15);
	vec3 env = vec3(0.0); if (metal > .5) { vec3 ax = abs(on.y) > .7 ? vec3(1.0, 0.0, 0.0) : vec3(0.0, 1.0, 0.0); vec3 T = normalize(MN * ax); T = normalize(T - vn * dot(T, vn)); l_an = T; vec3 Vw = normalize(wp - cam_at), Rw = reflect(Vw, normalize(wn + (texture(noise_t, vec2(op.y * 2.6, (op.x + op.z) * .12)).rgb - .5) * .22)); env = (c * .95 + .008) * skyenv(Rw, 3.0) * mix(.35, .8, ao); }
	else if (ice > .5) { vec3 Vw = normalize(wp - cam_at); float fr = pow(1.0 - max(0.0, dot(-Vw, wn)), 3.0); env = skyenv(reflect(Vw, wn), 1.5) * (.05 + .60 * fr) + vec3(.08, .34, .46) * lum(amb_u) * 1.6 * (.35 + .65 * texture(noise_t, (wp.xy - Vw.xy * .7) * .21 + wp.z * .17).r) * (1.0 - fr); }
	else if (ro < .5 && kd < 20 && mood.z < .5) { vec3 Vw = normalize(wp - cam_at); float fr = .03 + .5 * pow(1.0 - max(0.0, dot(-Vw, wn)), 4.0); env = skyenv(reflect(Vw, wn), 4.0) * fr * (1.0 - ro) * ao; } else if (kd == 27) { vec3 Vw = normalize(wp - cam_at); env = skyenv(reflect(Vw, wn), 0.0) * (.10 + .55 * pow(1.0 - max(0.0, dot(-Vw, wn)), 3.0)) * (1.0 - em) * step(mood.z, .5); }
	NORMAL = vn; ALBEDO = c; ROUGHNESS = 1.0; float cl = clouds(wp); AO = 1.0; EMISSION = c * around(wn, ao, soft) + c * em * 3.0 + c * fill_c * .22 * ao; EMISSION += env; FOG = air(wp); FOG.a *= 1.0 - em * .5; ALBEDO *= mix(1.0, cl, 1.0 - mood.z) * mix(.62, 1.0, ao);
}

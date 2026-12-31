shader_type spatial; render_mode ambient_light_disabled, cull_disabled;
// what he fights with. It grows out of the band on his wrist and goes back into it; every one does that in its own way
#include "lit.gdshaderinc"
#include "sun.gdshaderinc"
uniform sampler2D tex : source_color, filter_linear_mipmap_anisotropic; uniform vec3 dye = vec3(1.0); uniform float outed = 1.0; uniform float lo = -1.0; uniform float hi = 1.0; uniform int way = 0; uniform vec3 hue : source_color = vec3(.5, .9, 1.0); uniform float pulse = 0.0; uniform float neck = .6;
varying vec3 wp; varying float s0; varying float e0; varying float cut; varying float seam;
mat2 turn(float a) { float c = cos(a), s = sin(a); return mat2(vec2(c, s), vec2(-s, c)); }
float back(float x) { x = clamp(x, 0.0, 1.0) - 1.0; return 1.0 + 2.2 * x * x * x + 1.2 * x * x; }
void vertex() {
	vec3 p = VERTEX, n = NORMAL; float up = p.y >= 0.0 ? 1.0 : -1.0, L = up > 0.0 ? hi : -lo, s = clamp(abs(p.y) / L, 0.0, 1.0), d = outed; s0 = s; e0 = 1.0; cut = 2.0; seam = 0.0;
	if (d < .999) {
		if (way == 0) { // the staff: nine lengths that slide out of one another while they turn, two strands of light winding round them
			float i = floor(s * 9.0) / 9.0, e = clamp((d - i * .62) / .30, 0.0, 1.0), reach = smoothstep(0.0, .92, d); e0 = e; seam = fract(s * 9.0); p.y = up * L * (min(s, i * reach + (s - i) * mix(.25, 1.0, e))); mat2 q = turn((1.0 - e) * 7.0 * (mod(floor(s * 9.0), 2.0) * 2.0 - 1.0)); p.xz = q * p.xz * back(e) + (1.0 - e) * .022 * vec2(cos(s * 20.0 + d * 16.0), sin(s * 20.0 + d * 16.0)) * step(.01, e); n.xz = q * n.xz; }
		else if (way == 1) { // the axe: the haft cranks out notch by notch, then the blades open like a fan
			float r = d / .55, st = 6.0, reach = clamp((floor(r * st) + smoothstep(.45, .95, fract(r * st))) / st, 0.0, 1.0), h = back((d - .52) / .40); e0 = min(reach, h); if (s > neck && up > 0.0) { float a = (1.0 - h) * 1.45, x = p.x; float ax = abs(x) * mix(.35, 1.0, clamp(h, 0.0, 1.0)); p.x = sign(x) * ax * cos(a); p.y -= ax * sin(a) * 1.15; p.z *= mix(.5, 1.0, clamp(h, 0.0, 1.0)); n.xy = turn(-sign(x) * a) * n.xy; } p.y *= mix(.02, 1.0, reach); p.xz *= smoothstep(0.0, .15, d); seam = fract(s * 6.0); }
		else if (way == 2) { // the sword: hilt first, then the blade is poured out of light
			float g = back(d / .30); cut = s > .24 && up > 0.0 ? mix(.22, 1.04, smoothstep(.18, .95, d)) : 2.0; e0 = 1.0 - smoothstep(cut - .30, cut, s) * step(cut, 1.9); if (cut > 1.9) { p *= vec3(g, mix(.3, 1.0, clamp(g, 0.0, 1.0)), g); e0 = clamp(g, 0.0, 1.0); } else { float w = smoothstep(0.0, .16, cut - s); p.x *= mix(.12, 1.0, w); p.z *= mix(1.8, 1.0, w); } seam = .5; }
		else if (way == 3) { // the spear: one shot of water both ways, at the end the prongs spring open
			float reach = 1.0 - pow(1.0 - clamp(d / .55, 0.0, 1.0), 3.0), h = back((d - .60) / .32); e0 = clamp(min(reach, h), 0.0, 1.0); p.y *= mix(.01, 1.0, reach); if (s > neck) { p.x *= mix(.10, 1.0, h); p.z *= mix(.3, 1.0, h); } float w = (1.0 - reach) * .05; p.xz = p.xz * mix(.4, 1.0, reach) + w * vec2(sin(s * 26.0 - d * 30.0), cos(s * 22.0 - d * 26.0)); seam = fract(s * 5.0 - d * 6.0); }
		else { // the maul: three thick lengths of haft, then the head comes together block on block, one side after the other
			float i = floor(s * 3.0) / 3.0, reach = clamp(d / .42, 0.0, 1.0), r3 = clamp(floor(reach * 3.0 + .001) / 3.0 + smoothstep(.5, 1.0, fract(reach * 3.0)) / 3.0, 0.0, 1.0), hl = back((d - .42) / .22), hr = back((d - .66) / .24); e0 = r3; p.y *= mix(.02, 1.0, r3); p.xz *= mix(.3, 1.0, smoothstep(0.0, .12, d)); if (s > neck && up > 0.0) { float h = p.x < 0.0 ? hl : hr, q = floor(abs(p.x) * 16.0) / 3.0; float hq = back(clamp(h * 1.8 - q * .8, 0.0, 1.0)); e0 = clamp(hq, 0.0, 1.0); p.x *= mix(.05, 1.0, clamp(h, 0.0, 1.05)); float yc = L * mix(neck, 1.0, .5); p.y = yc + (p.y - yc) * mix(.15, 1.0, hq); p.z *= mix(.15, 1.0, hq); p.yz += (1.0 - clamp(hq, 0.0, 1.0)) * .03 * vec2(sin(d * 40.0), cos(d * 34.0)); } seam = fract(s * 3.0); }
	}
	VERTEX = p; NORMAL = n; wp = (MODEL_MATRIX * vec4(p, 1.0)).xyz;
}
void fragment() {
	if (s0 > cut) discard; if (!FRONT_FACING) NORMAL = -NORMAL;
	vec3 c = texture(tex, UV).rgb; float D0 = distance(wp, cam_at), mx = max(c.r, max(c.g, c.b)), sat = (mx - min(c.r, min(c.g, c.b))) / max(mx, .02), mt = smoothstep(.50, .22, sat) * smoothstep(.035, .12, mx); if (D0 < 16.0) NORMAL = relief(VERTEX, NORMAL, sqrt(lum(c)), .020 * smoothstep(16.0, 6.0, D0) * mix(.16, 1.0, smoothstep(.9, 2.6, D0))); c *= dye; c *= 1.0 - wet * .15;
	vec3 N = normalize((INV_VIEW_MATRIX * vec4(NORMAL, 0.0)).xyz); float nv = max(0.0, dot(NORMAL, VIEW)), ao = mix(.62, 1.0, smoothstep(-.6, .5, N.y)); vec3 kl = normalize(VIEW + vec3(-.35, .55, 0.0)), sv = normalize((VIEW_MATRIX * vec4(sun_d.x, .55, sun_d.z, 0.0)).xyz - vec3(0.0, 0.0, 1.1)); float f = smoothstep(.45, 1.0, 1.0 - nv), e = f * f * smoothstep(-.35, .5, dot(NORMAL, sv));
	vec3 k = c * around(N, ao, .42) + c * fill_c * max(0.0, dot(NORMAL, kl) * .6 + .4) + (min(sun_c, vec3(1.6)) * .30 + amb_u * .9) * e * (.34 + c * 1.6);
	matter(.42, 0.0, mix(.80, .34, mt), mix(.22, 5.0, mt));
	if (mt > .02) { vec3 T = normalize((VIEW_MATRIX * vec4(0.0, 1.0, 0.0, 0.0)).xyz + vec3(.3, 0.0, 0.0)); T = normalize(T - NORMAL * dot(T, NORMAL)); l_an = T; vec3 Rw = normalize((INV_VIEW_MATRIX * vec4(reflect(-VIEW, NORMAL), 0.0)).xyz); k += (c * 1.2 + .06) * skyenv(Rw, 3.5) * mt * (.55 + .8 * pow(1.0 - nv, 3.0)); }
	float g = (1.0 - e0) * step(outed, .999); float ln = smoothstep(.16, .0, min(seam, 1.0 - seam)) * step(outed, .999) * (1.0 - outed); k = mix(k, hue * (1.6 + 1.2 * nv), min(.92, g * 1.15)) + hue * (ln * 1.4 + pulse * (.18 + 1.5 * pow(1.0 - nv, 2.0))); if (cut < 1.9) k += hue * 3.0 * smoothstep(.10, 0.0, cut - s0);
	ALBEDO = c * mix(1.0, clouds(wp), 1.0 - mood.z) * (1.0 - g); EMISSION = k; ROUGHNESS = 1.0; FOG = air(wp);
}

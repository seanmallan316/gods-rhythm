shader_type spatial; render_mode unshaded, cull_disabled, shadows_disabled, depth_draw_never, blend_premul_alpha, fog_disabled;
// what a mighty blow does to air and dust. kind 0: a wall of dust and wind that runs outward over the ground, 1: the crescent a blade leaves, 2: a cone of torn air round a thrust, 3: a cut, seen only for a moment, 4: air drawn in while he gathers his strength, 5: a whirlwind
#include "lit.gdshaderinc"
uniform int kind = 0; uniform float age = 0.0; uniform vec4 size = vec4(4.0, 1.5, 1.0, 1.0); uniform vec3 hue = vec3(.5, .8, 1.0); uniform vec3 earth = vec3(.6, .5, .36); uniform float seed = 0.0; uniform float flat_ = 0.0; uniform vec3 mid = vec3(0.0); uniform float run = 0.0;
varying vec2 q; varying float al; varying float aux;
vec4 h4(float n) { return fract(sin(vec4(n, n + 17.3, n + 41.7, n + 83.1) * vec4(12.9898, 78.233, 37.719, 93.989)) * 43758.5453); }
float nz(vec2 p) { return textureLod(noise_t, p, 0.0).r; }
void vertex() {
	q = UV; float t = age; al = 1.0; aux = 0.0; vec3 o = vec3(0.0), w;
	if (kind == 0) {
		float e = 1.0 - pow(1.0 - t, 3.2), an = q.x * 6.28318, n = nz(vec2(q.x * 3.0 + seed, t * .25)), m = nz(vec2(q.x * 9.0 + seed, t * .5 + .3)), R = size.x * (.10 + .90 * e), h = size.y * smoothstep(0.0, .22, t) * (.45 + .95 * n) * (1.0 - .35 * t);
		float r = R - (1.0 - q.y) * size.x * .03 + q.y * q.y * h * .75 * (1.0 - t * .6) + (m - .5) * size.x * .10; o = vec3(cos(an) * r, q.y * h, sin(an) * r); w = (MODEL_MATRIX * vec4(o, 1.0)).xyz; if (flat_ < .5) w.y += h_lin(w.xz) - h_lin(MODEL_MATRIX[3].xz); w.y += .03; aux = m; }
	else if (kind == 1) { float a = mix(-size.z, size.z, q.x), th = size.y * pow(sin(3.14159 * clamp(q.x, 0.0, 1.0)), .8), r = size.x * (.90 + .22 * t) - (1.0 - q.y) * th; o = vec3(sin(a) * r, cos(a) * r, 0.0); w = (MODEL_MATRIX * vec4(o, 1.0)).xyz; }
	else if (kind == 2) { float an = q.x * 6.28318 + q.y * 1.3 - t * 6.0, f = 1.0 - pow(1.0 - min(t * 2.6, 1.0), 2.5), len = size.z * mix(.25, .92, f) * (1.0 - .25 * t), r = size.x * (pow(q.y, .55) * .55 + q.y * q.y * .75) * (1.0 + 1.1 * t) * (1.0 + (nz(vec2(q.x * 2.0 + seed, q.y - t)) - .5) * .5); o = vec3(cos(an) * r, sin(an) * r, size.z * f - q.y * len); w = (MODEL_MATRIX * vec4(o, 1.0)).xyz; }
	else if (kind == 3) { vec3 c = MODEL_MATRIX[3].xyz, d = normalize(MODEL_MATRIX[0].xyz), s = normalize(cross(d, c - INV_VIEW_MATRIX[3].xyz)); float x = q.x * 2.0 - 1.0, g = smoothstep(0.0, .16, t), th = size.y * max(0.0, 1.0 - x * x) * (.35 + .65 * g) * pow(1.0 - t, 1.4); w = c + d * (x + (1.0 - g) * -.7) * size.x * mix(.35, 1.0, g) + s * (q.y * 2.0 - 1.0) * th; }
	else if (kind == 4) { vec4 h = h4(float(INSTANCE_ID) + 3.0); float ph = fract(run * (.75 + .5 * h.w) + h.z) * 1.15, s = clamp(ph - q.x * .13, 0.0, 1.0), e = 1.0 - s * s, r = mix(.10, 1.5 + 1.5 * h.w, e), an = h.x * 6.28318 + s * s * 4.6; vec3 c = mid; float y = mix(c.y, c.y - .95 + 2.3 * h.y * h.y, e);
		vec3 p = vec3(c.x + cos(an) * r, y, c.z + sin(an) * r), p2 = vec3(c.x + cos(an + .1) * r * 1.02, y, c.z + sin(an + .1) * r * 1.02), sd = normalize(cross(p2 - p, p - INV_VIEW_MATRIX[3].xyz)); w = p + sd * (q.y * 2.0 - 1.0) * (.006 + .014 * h.w) * (1.0 - .5 * s); al = size.w * sin(3.14159 * min(ph, 1.0)) * (1.0 - q.x) * (.4 + .6 * h.y); }
	else { float an = q.x * 6.28318, g = smoothstep(0.0, .25, t), n = nz(vec2(q.x * 2.0 - run * .7 + seed, q.y * .5)), r = size.x * (.42 + .58 * pow(q.y, .8)) * (.5 + .5 * g) * (.86 + .30 * n) * (1.0 + .5 * smoothstep(.75, 1.0, t)); o = vec3(cos(an) * r + sin(q.y * 4.0 + run * 7.0) * .14 * q.y, q.y * size.y * g, sin(an) * r + cos(q.y * 3.4 + run * 6.0) * .14 * q.y); w = (MODEL_MATRIX * vec4(o, 1.0)).xyz; }
	POSITION = PROJECTION_MATRIX * VIEW_MATRIX * vec4(w, 1.0); VERTEX = (VIEW_MATRIX * vec4(w, 1.0)).xyz;
}
void fragment() {
	float t = age, k = 0.0; vec3 c = vec3(0.0), lt = amb_u * 1.5 + min(sun_c, vec3(2.4)) * .42, H = lin(hue), G = lin(earth);
	if (kind == 0) {
		float n = texture(noise_t, vec2(q.x * 5.0 + seed, q.y * .55 - t * .55)).r * .62 + texture(noise_t, vec2(q.x * 14.0 - seed, q.y * 1.3 - t * .9)).g * .38, f = pow(1.0 - t, 1.3);
		k = smoothstep(.22 + .34 * q.y + .22 * t, .62 + .30 * q.y, n + .16) * smoothstep(1.0, .55, q.y) * smoothstep(0.0, .20, q.y) * f * size.w; { vec3 rd = (VIEW_MATRIX * vec4(cos(q.x * 6.28318), 0.0, sin(q.x * 6.28318), 0.0)).xyz; k *= smoothstep(.02, .42, abs(dot(rd, normalize(VERTEX)))); } /* where one looks along the wall it must not stand there like a post */ float li = smoothstep(.30, .75, n + (1.0 - q.y) * .1); c = G * lt * (.62 + .75 * li) * k; k *= .80; }
	else if (kind == 1) {
		float hd = smoothstep(0.0, .22, t) * 1.12, tl = smoothstep(.16, .95, t) * 1.1, n = texture(noise_t, vec2(q.x * 1.3 + seed, q.y * 2.6)).r, s = smoothstep(hd, hd - .05, q.x) * smoothstep(tl - .12, tl + .22, q.x + (n - .5) * .35), e = pow(q.y, 2.6), ed = smoothstep(1.0, .955, q.y);
		n = texture(noise_t, vec2(q.x * .9 + seed, q.y * 4.5)).r; float a = s * ed * (pow(q.y, 7.0) * .9 + .42 * smoothstep(.48, .72, n) * q.y * q.y) * (1.0 - t * t); c = mix(H * 1.5, vec3(2.5, 2.4, 2.2), pow(q.y, 9.0)) * a * size.w; k = a * .40; }
	else if (kind == 2) {
		float n = texture(noise_t, vec2(q.x * 5.0 + q.y * .5 + seed, q.y * .30 + t * 1.9)).r * .5 + texture(noise_t, vec2(q.x * 13.0 - q.y * .9, q.y * .5 + t * 2.8)).g * .5, a = smoothstep(.54, .74, n + .05 * (1.0 - q.y)) * smoothstep(1.0, .45, q.y) * pow(1.0 - t, 1.5); float tip = pow(1.0 - q.y, 5.0) * pow(1.0 - t, 2.0);
		c = (mix(lt * .95, H * 1.3, .30) * a + mix(H, vec3(1.6), .6) * tip * .5) * size.w; k = a * .22 * size.w; }
	else if (kind == 3) { float y = abs(q.y * 2.0 - 1.0), cr = smoothstep(.55, .0, y), f = 1.0 - smoothstep(.55, 1.0, t); c = (mix(H * 1.8, vec3(3.0, 2.9, 2.7), cr) * smoothstep(1.0, .35, y)) * f * size.w; k = smoothstep(1.0, .5, y) * f * .75; }
	else if (kind == 4) { float y = 1.0 - abs(q.y * 2.0 - 1.0); c = mix(lt, H * 1.5, .5) * y * al; k = y * al * .25; }
	else { float sl = q.y * 1.15 - q.x * .35, n = texture(noise_t, vec2(q.x * 1.0 - run * 1.35 + seed, sl * 3.2 - run * .2)).r * .55 + texture(noise_t, vec2(q.x * 2.0 - run * 2.6, sl * 9.0)).g * .45, f = smoothstep(0.0, .15, t) * (1.0 - smoothstep(.72, 1.0, t)); k = smoothstep(.49, .72, n + .07 * (1.0 - q.y)) * smoothstep(1.0, .45, q.y) * smoothstep(0.0, .10, q.y) * f * size.w; c = mix(G * lt * (.7 + .6 * n), lt * .95, smoothstep(.0, .65, q.y) * .7) * k; k *= .50; }
	if (k < .003 && lum(c) < .003) discard; ALBEDO = c; ALPHA = clamp(k, 0.0, 1.0);
}

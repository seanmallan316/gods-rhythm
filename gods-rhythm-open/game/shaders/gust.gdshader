shader_type spatial; render_mode unshaded, cull_disabled, shadows_disabled, depth_draw_never, blend_mix, fog_disabled;
// the air he flies through. kind 0: long threads of wind, 1: wisps of cloud that rush by, 2: the vapour that peels off his hands
#include "lit.gdshaderinc"
uniform int kind = 0; uniform float power = 0.0; uniform vec3 flow = vec3(0.0, 0.0, 1.0); uniform float drift = 0.0; uniform vec4 hist[56];
varying float a0; varying vec2 q; varying vec4 h; varying vec3 wp;
vec4 hash4(float n) { return fract(sin(vec4(n, n + 17.3, n + 41.7, n + 83.1) * vec4(12.9898, 78.233, 37.719, 93.989)) * 43758.5453); }
void vertex() {
	q = UV; vec3 f = flow, r = normalize(cross(vec3(0.0, 1.0, 0.0), f)), u = cross(f, r), o; h = hash4(float(INSTANCE_ID) + 5.0); a0 = power;
	if (kind == 2) { int k = INSTANCE_ID * 28 + min(int(UV.x * 27.0 + .5), 27), k2 = INSTANCE_ID * 28 + min(int(UV.x * 27.0 + .5) + 1, 27); vec4 P = hist[k], P2 = hist[k2]; vec3 d = P.xyz - P2.xyz, t = normalize(cross(length(d) > .001 ? normalize(d) : f, P.xyz - INV_VIEW_MATRIX[3].xyz)); float w = mix(.008, .038, UV.x); o = P.xyz + t * (UV.y - .5) * 2.0 * w; a0 *= P.w * pow(1.0 - UV.x, 1.6) * smoothstep(0.0, .10, UV.x) * smoothstep(1.5, 4.0, distance(P.xyz, INV_VIEW_MATRIX[3].xyz)); }
	else {
		vec3 B = kind == 0 ? vec3(26.0, 18.0, 44.0) : vec3(60.0, 34.0, 120.0); vec3 p = h.xyz * B; float sp = kind == 0 ? 5.0 + 7.0 * h.w : 2.0; vec3 e = vec3(dot(cam_at, r), dot(cam_at, u), dot(cam_at, f)); p.z -= drift * sp; p = mod(p - e, B) - B * .5; // a box of air that goes with the eye, its threads standing in the world
		if (kind == 0) { float L = mix(2.2, 8.5, h.y), s = UV.x; p.z += (s - .5) * L; p.x += sin(s * 5.0 + h.x * 30.0 + drift * 2.0) * .22 + sin(s * 11.0 + h.z * 20.0) * .05; p.y += cos(s * 4.0 + h.z * 30.0 + drift * 1.6) * .18; o = cam_at + r * p.x + u * p.y + f * p.z; float D = distance(o, cam_at); vec3 sd = normalize(cross(f, o - cam_at)); o += sd * (UV.y - .5) * (.010 + .022 * h.w) * (1.0 + D * .07); a0 *= smoothstep(1.4, 4.0, length(p.xy)) * smoothstep(2.5, 6.0, D) * smoothstep(21.0, 13.0, abs(p.z)) * (.35 + .65 * h.w) * step(h.x * .9, power); }
		else { o = cam_at + r * p.x + u * p.y + f * p.z; float D = distance(o, cam_at), s = mix(4.0, 11.0, h.w); a0 *= smoothstep(4.0, 16.0, D) * smoothstep(56.0, 36.0, abs(p.z)) * smoothstep(10.0, 34.0, o.y - h_lin(o.xz)); o += INV_VIEW_MATRIX[0].xyz * (UV.x - .5) * s * 1.7 + INV_VIEW_MATRIX[1].xyz * (UV.y - .5) * s; } }
	wp = o; VERTEX = (inverse(MODEL_MATRIX) * vec4(o, 1.0)).xyz;
}
void fragment() {
	if (a0 < .004) discard; float y = 1.0 - abs(q.y * 2.0 - 1.0), a; vec3 c = amb_u * 1.7 + min(sun_c, vec3(2.6)) * .46;
	if (kind == 0) a = y * smoothstep(0.0, .3, q.x) * smoothstep(1.0, .55, q.x) * .42; else if (kind == 2) { float n = texture(noise_t, vec2(q.x * 1.6 - TIME * .5, q.y * .2 + h.x)).r; a = smoothstep(0.0, .8, y) * (.25 + .75 * n) * .34; }
	else { vec2 d = q * 2.0 - 1.0; float n = texture(noise_t, q * .34 + h.xy * 5.0).r * .6 + texture(noise_t, q * .9 + h.zw * 3.0 + TIME * .02).g * .4; a = smoothstep(1.0, .1, length(d)) * smoothstep(.34, .72, n) * .30; }
	ALBEDO = c; ALPHA = clamp(a * a0, 0.0, 1.0);
}

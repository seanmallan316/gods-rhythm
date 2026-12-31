shader_type spatial; render_mode unshaded, cull_disabled, shadows_disabled, depth_draw_never, blend_mix, fog_disabled;
// the water a spout lets go of when it comes ashore: 0 ropes and gouts that fly and fall again, 1 clouds of spray that roll outwards
#include "lit.gdshaderinc"
uniform int mode = 0; uniform float age = 0.0; varying float fade; varying flat vec4 h;
vec4 hash4(float n) { return fract(sin(vec4(n, n + 17.3, n + 41.7, n + 83.1) * vec4(12.9898, 78.233, 37.719, 93.989)) * 43758.5453); }
void vertex() {
	h = hash4(float(INSTANCE_ID) + 5.0); vec3 c = MODEL_MATRIX[3].xyz, o; vec2 q = UV - .5; float a = h.x * 6.28318, t = age - h.w * .55; fade = step(0.0, t);
	if (mode == 0) { // thrown low and far, or high and slow; each drawn out along its own flight
		float f = h.y; vec3 v = vec3(cos(a), 0.0, sin(a)) * mix(30.0, 6.0, f) * (.65 + .6 * h.z) + vec3(0.0, mix(9.0, 31.0, f) * (.75 + .4 * h.z), 0.0); vec3 p0 = vec3(cos(a), 0.0, sin(a)) * 3.0 + vec3(0.0, h.z * 16.0 * h.y, 0.0); vec3 p = p0 + v * t + vec3(0.0, -8.0 * t * t, 0.0), w = v + vec3(0.0, -16.0 * t, 0.0); o = c + p; float sp = length(w); w /= max(sp, .1); vec3 s = normalize(cross(w, o - cam_at)); float L = (.6 + sp * .07) * (.5 + h.x), W = (.16 + .42 * h.w * h.w) * mix(1.0, .22, smoothstep(.45, 1.7, t)); L *= mix(1.0, .62, smoothstep(.6, 1.9, t)); o += w * q.y * L * 2.0 + s * q.x * W * 2.0; float g = h_lin(o.xz); fade *= mix(1.0, .62, smoothstep(.5, 1.8, t)) * smoothstep(-.8, .3, o.y - max(g, 0.0)) * smoothstep(4.2, 3.0, t) * smoothstep(5.0, 22.0, distance(o, cam_at));
	} else { float r = 3.0 + 26.0 * (1.0 - exp(-t * 1.25)) * (.35 + .8 * h.y), s = mix(4.0, 15.0, 1.0 - exp(-t * 1.6)) * (.6 + .7 * h.z); vec2 g = c.xz + vec2(cos(a), sin(a)) * r; o = vec3(g.x, max(h_lin(g), 0.0) + s * .30 + (6.0 * h.z * t - 1.5 * t * t) * step(t, 2.0) + max(0.0, 2.0 - t) * 0.0, g.y); float ro = h.w * 6.28 + t * (h.x - .5); q = vec2(q.x * cos(ro) - q.y * sin(ro), q.x * sin(ro) + q.y * cos(ro)); o += (INV_VIEW_MATRIX[0].xyz * q.x + INV_VIEW_MATRIX[1].xyz * q.y) * s; fade *= smoothstep(0.0, .14, t) * pow(clamp(1.0 - t / 3.8, 0.0, 1.0), 1.4); }
	VERTEX = (inverse(MODEL_MATRIX) * vec4(fade > 0.0 ? o : vec3(0.0, -900.0, 0.0), 1.0)).xyz;
}
void fragment() {
	vec2 q = UV * 2.0 - 1.0; vec3 L = amb_u * 1.5 + sun_c * .30 + .05, c; float a;
	if (mode == 0) { float n = texture(noise_t, vec2(UV.x * .22 + h.x * 7.0, UV.y * .30 - age * .35 + h.y * 3.0)).r * .6 + texture(noise_t, vec2(UV.x * .5 + h.z * 5.0, UV.y * .85 - age * .6)).g * .4, tail = 1.0 - UV.y; float e = 1.0 - abs(q.x) * mix(1.0, 2.6, abs(q.y)) - pow(abs(q.y), 3.0); a = smoothstep(.30, .62, e * .62 + (n - .5) * 1.5 + .10) * .92 * smoothstep(1.0, .72, abs(q.y)); c = mix(vec3(.34, .62, .74), vec3(.94, .99, 1.0), smoothstep(.36, .60, n + e * .25)); }
	else { float n = texture(noise_t, UV * .5 + h.xy * 6.0 + age * .04).r * .6 + texture(noise_t, UV * 1.3 + h.zw * 5.0 - age * .06).g * .4; a = smoothstep(1.0, .15, length(q)) * smoothstep(.34, .66, n) * .80; c = mix(vec3(.58, .72, .80), vec3(.92, .97, 1.0), n); }
	ALBEDO = lin(c) * L * 1.25; ALPHA = clamp(a * fade, 0.0, 1.0);
}

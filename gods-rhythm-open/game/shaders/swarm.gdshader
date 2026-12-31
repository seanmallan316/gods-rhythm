shader_type spatial; render_mode unshaded, cull_disabled, shadows_disabled, depth_draw_never, blend_mix, fog_disabled;
// thousands of small things that fly by themselves on the graphics card: 0 rain, 1 drops that burst on the ground, 2 dust in the light, 3 petals and leaves on the wind
#include "lit.gdshaderinc"
uniform int mode = 0; uniform float amount = 1.0; uniform vec3 tint : source_color = vec3(1.0); uniform vec3 tint2 : source_color = vec3(1.0);
varying flat vec4 h; varying float a0; varying vec3 col; varying float ph;
vec4 hash4(float n) { return fract(sin(vec4(n, n + 17.3, n + 41.7, n + 83.1) * vec4(12.9898, 78.233, 37.719, 93.989)) * 43758.5453); }
void vertex() {
	h = hash4(float(INSTANCE_ID) + 1.0); vec3 R = INV_VIEW_MATRIX[0].xyz, U = INV_VIEW_MATRIX[1].xyz, o; a0 = step(h.w, amount); vec2 q = UV - .5; float T = TIME; col = tint; ph = 0.0;
	if (mode == 0) { // rain
		vec3 B = vec3(26.0, 17.0, 26.0), v = vec3(wind.x * 3.4, -21.0 - 5.0 * h.w, wind.z * 3.4); vec3 p = vec3(h.xyz) * B + v * T; o = cam_at + mod(p - cam_at, B) - B * .5 + vec3(0.0, 2.0, 0.0); float g = max(h_lin(o.xz), 0.0); float D = distance(o, cam_at); a0 *= step(g, o.y) * smoothstep(1.0, 4.5, D) * smoothstep(17.0, 11.0, D); vec3 d = normalize(v), s = normalize(cross(d, o - cam_at)); o += s * q.x * (.010 + .0022 * D) + d * q.y * (.75 + .5 * h.y); col = tint * (.75 + .5 * h.z); }
	else if (mode == 1) { // splashes, each in its own place and moment
		float L = .34 + .22 * h.z, n = floor(T / L + h.w * 9.0); ph = fract(T / L + h.w * 9.0); vec4 k = hash4(float(INSTANCE_ID) * 1.37 + n * 3.1); vec2 w = hero.xz + (k.xy - .5) * 24.0; float g = max(h_lin(w), .02); o = vec3(w.x, g + .02, w.y); float D = distance(o, cam_at); a0 *= smoothstep(22.0, 8.0, D); float s = (.10 + .16 * k.z); if (h.x < .5) o += vec3(q.x, 0.0, q.y) * s * 2.6 * (.3 + ph); else o += R * q.x * s * 1.5 + vec3(0.0, (.5 - q.y) * s * 1.5 * (.5 + ph * .7), 0.0); }
	else if (mode == 2) { // dust, pollen; at night it glows by itself
		vec3 B = vec3(15.0, 7.0, 15.0); vec3 p = h.xyz * B + vec3(wind.x, .05, wind.z) * T * (.12 + .2 * h.w) + vec3(sin(T * .4 + h.x * 40.0), sin(T * .31 + h.y * 50.0) * .7, cos(T * .37 + h.z * 45.0)) * .5; o = cam_at + mod(p - cam_at, B) - B * .5; float g = h_lin(o.xz), D = distance(o, cam_at); a0 *= step(g + .1, o.y) * smoothstep(.8, 2.5, D) * smoothstep(7.4, 5.0, D); float br = smoothstep(.40, .70, texture(noise_t, o.xz * .055 + sun_d.xz / max(sun_d.y, .2) * o.y * -.055).r); a0 *= mix(.15, 1.0, br) * (.45 + .55 * sin(T * (1.1 + h.w * 2.0) + h.y * 60.0)); float s = (.008 + .012 * h.w) * (1.0 + night * 1.2); o += (R * q.x + U * q.y) * s * 2.0; col = mix(vec3(1.0, .90, .66) * 1.6, vec3(.70, 1.0, .35) * 2.2, night); }
	else { // petals
		vec3 B = vec3(34.0, 13.0, 34.0); float f = .45 + .5 * h.w; vec3 p = h.xyz * B + vec3(wind.x * 1.7, -f, wind.z * 1.7) * T; o = cam_at + mod(p - cam_at, B) - B * .5 + vec3(0.0, 1.5, 0.0) + vec3(sin(T * 1.3 + h.x * 30.0), sin(T * 2.1 + h.y * 30.0) * .3, cos(T * 1.1 + h.z * 30.0)) * .55; float g = h_lin(o.xz), D = distance(o, cam_at); a0 *= smoothstep(g, g + .25, o.y) * smoothstep(1.2, 3.0, D) * smoothstep(17.0, 13.0, D); float r = T * (1.5 + 2.5 * h.w) + h.x * 20.0, t2 = T * (2.2 + h.y) + h.z * 9.0; vec3 X = normalize(vec3(cos(r), sin(t2) * .8, sin(r))), Y = normalize(cross(X, vec3(sin(r * .7), .9, cos(t2)))); o += (X * q.x + Y * q.y * .62) * (.055 + .05 * h.z); col = mix(tint, tint2, step(.5, h.y)) * (.65 + .7 * abs(Y.y)); }
	VERTEX = (inverse(MODEL_MATRIX) * vec4(o, 1.0)).xyz;
}
void fragment() {
	if (a0 < .004) discard; vec2 q = UV * 2.0 - 1.0; float a; vec3 c = col, L = amb_u * 1.3 + sun_c * .34;
	if (mode == 0) { a = (1.0 - q.x * q.x) * smoothstep(1.0, .2, abs(q.y)) * .42; c *= L * 1.25 + .05; }
	else if (mode == 1) { float r = length(q); if (h.x < .5) a = smoothstep(.16, .0, abs(r - .30 - ph * .6)) * (1.0 - ph) * .8; else { float y = 1.0 - UV.y; a = 0.0; for (int i = 0; i < 4; i++) { float s = (float(i) - 1.5) * .5 + (h.y - .5) * .3, t = ph * (1.1 + .25 * sin(float(i) * 7.0 + h.z * 20.0)); vec2 d = vec2(q.x - s * t * 1.1, (y - (2.6 * t - 2.7 * t * t) * (.75 + .25 * cos(s))) * 1.3); a = max(a, smoothstep(.12, .05, length(d))); } a *= (1.0 - ph) * .95; } c *= L * 1.7 + .08; }
	else if (mode == 2) { float r = length(q); a = exp(-r * r * 4.0) * .8; c *= mix(min(sun_c, vec3(1.6)) * .7, vec3(.8), night); }
	else { float r = length(q * vec2(1.0, 1.0 + .5 * q.x)); a = step(r, .92); c = lin(c) * L * (.8 + .3 * (1.0 - abs(q.y))); }
	ALBEDO = c; ALPHA = clamp(a * a0, 0.0, 1.0);
}

shader_type spatial; render_mode unshaded, cull_disabled, shadows_disabled, depth_draw_never, blend_mix, fog_disabled;
// a way opens: a ball of another place hangs in the air. Light is followed step by step as it bends round it; what goes in comes out in the other land, what passes by shows the world behind, bent out of shape; a wheel of light turns round it
#include "lit.gdshaderinc"
#include "way.gdshaderinc"
uniform sampler2D scr : hint_screen_texture, filter_linear, repeat_disable;
uniform float open : hint_range(0.0, 1.0) = 1.0; uniform float fly = 0.0; uniform float land = 0.0; uniform float wheel = 1.0; uniform float pull = 1.0; uniform float clear_ = 0.0; uniform vec3 hue : source_color = vec3(1.0, .78, .42); uniform vec3 hue2 : source_color = vec3(.35, .70, 1.0);
const float REACH = 3.6;
varying vec3 wp; varying vec3 C; varying float R;
void vertex() { C = MODEL_MATRIX[3].xyz; R = length(MODEL_MATRIX[0].xyz) * max(open, .001); wp = C + (INV_VIEW_MATRIX[0].xyz * VERTEX.x + INV_VIEW_MATRIX[1].xyz * VERTEX.y) * 2.0 * REACH * R * 1.08; POSITION = PROJECTION_MATRIX * VIEW_MATRIX * vec4(wp, 1.0); }
void fragment() {
	vec3 eye_ = INV_VIEW_MATRIX[3].xyz, ro = (eye_ - C) / R, rd = normalize(wp - eye_); float tca = -dot(ro, rd), b = length(ro + rd * tca); if (b > REACH) discard;
	vec3 p = ro + rd * max(0.0, tca - 4.6), d = rd, m = normalize(vec3(.30 * sin(TIME * .21) + .12, 1.0, .42)); float h2 = dot(cross(p, d), cross(p, d)), s0 = dot(p, m), lit = 0.0, al = 0.0, hole = 0.0; vec3 L = vec3(0.0), c = vec3(0.0); float jit = .75 + .5 * ign(FRAGCOORD.xy);
	for (int i = 0; i < 26; i++) {
		float r = length(p); if (r < 1.0) { hole = 1.0; break; } float st = clamp((r - .92) * .34, .05, .62) * (i == 0 ? jit : 1.0); d = normalize(d - p * (1.15 * pull * h2 / (r * r * r * r * r)) * st); vec3 q = p + d * st; float s1 = dot(q, m);
		if (s0 * s1 < 0.0) { // through the wheel
			vec3 x = mix(p, q, s0 / (s0 - s1)); float rr = length(x); if (rr > 1.25 && rr < 3.3) {
				vec3 X = normalize(cross(m, vec3(0.0, 0.0, 1.0))), Z = cross(X, m); float an = atan(dot(x, Z), dot(x, X)) * .1591549, sp = an + log(rr) * .62 - TIME * .16; float n = textureLod(noise_t, vec2(sp * 2.0, rr * .36 - TIME * .05), 0.0).r, f = textureLod(noise_t, vec2(sp * 5.0 + n * .3, rr * 1.15), 0.0).g, g = textureLod(noise_t, vec2(sp * 9.0, rr * 2.6), 0.0).b;
				float e = smoothstep(1.25, 1.50, rr) * smoothstep(3.3, 1.9, rr), dn = pow(smoothstep(.44, .80, n * .42 + f * .34 + g * .32), 1.5), dop = 1.0 + .70 * dot(normalize(cross(m, x)), -rd); vec3 cc = mix(vec3(1.5, 1.32, 1.02), mix(hue, hue2, smoothstep(1.8, 3.0, rr)) * 1.35, smoothstep(1.35, 2.1, rr)); float arm = fract(sp * 4.0); cc = mix(cc, WN[int(mod(floor(sp * 4.0), 4.0))] * 1.7, smoothstep(.055, .0, abs(arm - .5)) * .75 * smoothstep(1.4, 1.9, rr));
				float k = e * (dn * 1.05 + .02 + .5 * smoothstep(.05, .0, abs(arm - .5)) * smoothstep(1.4, 1.9, rr)) * wheel; L += cc * k * dop * 1.25 * (1.0 - al); al += (1.0 - al) * clamp(k * .55, 0.0, .9); } }
		p = q; s0 = s1; if (r > 5.0 && dot(p, d) > 0.0) break;
	}
	float a = smoothstep(REACH, REACH * .72, b);
	if (hole > .5) {
		vec3 n = normalize(p), rad = n - d * dot(n, d); float q = clamp(length(rad), 0.0, 1.0); rad /= max(q, .001); float w = q * 1.55 + 2.4 * pow(q, 9.0); w *= 1.0 + .05 * sin(TIME * 1.3 + q * 9.0); vec3 o = d * cos(w) + rad * sin(w); float tt = (1.0 - q) * .16 * sin(TIME * .7); o.xz = mat2(vec2(cos(tt), sin(tt)), vec2(-sin(tt), cos(tt))) * o.xz; // the far land, whole, gathered into one drop
		c = world(o, land) * (1.12 - .25 * q * q); float rim = pow(q, 14.0); c = mix(c, c * c * 1.15, .45); c = mix(c, mix(hue, vec3(1.0, .95, .84), .5) * 1.9, rim * .9); c += hue * exp(-(1.0 - q) * 16.0) * .25; a = 1.0;
	} else {
		vec4 h = PROJECTION_MATRIX * VIEW_MATRIX * vec4(C + (p + d * 14.0) * R, 1.0); vec2 u = h.w > .05 ? h.xy / h.w * .5 + .5 : SCREEN_UV; vec2 f = abs(u - .5) * 2.0; u = mix(SCREEN_UV, u, smoothstep(1.25, .96, max(f.x, f.y))); u = clamp(u, vec2(.002), vec2(.998)); vec2 cs = (u - SCREEN_UV) * .012; c = vec3(textureLod(scr, u + cs, 0.0).r, textureLod(scr, u, 0.0).g, textureLod(scr, u - cs, 0.0).b); // what lies behind, and its colours come apart a little
		float rg = length(p + d * -dot(p, d)); c += mix(hue, vec3(1.0, .95, .84), .5) * (exp(-abs(b - 1.62) * 16.0) * .45 + exp(-max(0.0, b - 1.4) * 3.0) * .06) * mix(1.0, .4, clear_);
	}
	c = c * (1.0 - al) + L; a = max(a, al); ALBEDO = min(c, vec3(6.0)); ALPHA = a * smoothstep(0.0, .05, open);
}

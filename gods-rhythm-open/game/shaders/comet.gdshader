shader_type spatial; render_mode unshaded, cull_disabled, shadows_disabled, depth_draw_never, blend_add, fog_disabled;
// a star that burns up in the air. The card always turns its flat side to the eye and lies along its way. UV.y 0: the head, 1: the end of the tail
#include "lit.gdshaderinc"
uniform float power = 1.0; uniform float wide = 9.0; uniform float long_ = 120.0; varying float ln;
void vertex() { vec3 o = MODEL_MATRIX[3].xyz, d = normalize(MODEL_MATRIX[2].xyz), e = normalize(cam_at - o + d * .001), x = normalize(cross(d, e)); vec3 w = o + x * VERTEX.x * wide * 2.0 - d * (.5 - VERTEX.y) * long_ + d * wide * 1.1; ln = length(cross(d, e)); VERTEX = (inverse(MODEL_MATRIX) * vec4(w, 1.0)).xyz; }
void fragment() {
	float y = UV.y, x = UV.x * 2.0 - 1.0, L = long_ / wide; vec2 hd = vec2(x, (y * L - 1.1) * 1.0); float r = length(hd);
	float n = texture(noise_t, vec2(x * .22 + .3, y * L * .055 - TIME * 1.9)).r, m = texture(noise_t, vec2(x * .5 - .2, y * L * .13 - TIME * 3.1)).g, q = n * .62 + m * .38;
	float w = mix(.34, .85, smoothstep(.0, .7, y)) * (1.0 - .55 * y), body = smoothstep(w, w * .15, abs(x) + (q - .5) * .75 * smoothstep(.02, .3, y)) * smoothstep(1.0, .15, y) * smoothstep(.0, .30, y * L - .85);
	float heat = body * (1.15 - y) * (.55 + 1.1 * q); vec3 c = mix(vec3(.75, .06, .02), vec3(1.0, .42, .06), smoothstep(.12, .50, heat)); c = mix(c, vec3(1.0, .86, .50), smoothstep(.45, .85, heat)); c = mix(c, vec3(.85, .95, 1.0), smoothstep(.85, 1.25, heat));
	vec3 k = c * heat * 3.4 + vec3(.80, .93, 1.0) * (exp(-r * r * 9.0) * 9.0 + exp(-r * 2.3) * 1.3 * smoothstep(1.0, .3, abs(x))); ALBEDO = k * power * smoothstep(0.0, .75, y * L) * smoothstep(1.0, .75, abs(x)); ALPHA = 1.0;
}

shader_type spatial; render_mode unshaded, cull_disabled, shadows_disabled, depth_draw_never, blend_add, fog_disabled;
// a shaft of light out of the opened sky: bright where it comes from, soft at its edge, with slow bands of dust in it
#include "lit.gdshaderinc"
uniform float on = 0.0; uniform float heart = 0.0; uniform float open = 0.0; uniform vec3 hue : source_color = vec3(1.0, .86, .56); varying vec3 vn; varying vec4 vp;
void vertex() { vn = NORMAL; vp = vec4((MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz, 1.0 - UV.y); }
void fragment() {
	float y = vp.w; vec3 v = normalize((cam_at - vp.xyz) * vec3(1, 0, 1)); float f = abs(dot(normalize(vn * vec3(1, 0, 1)), v)); f = pow(f, mix(2.4, 1.3, heart));
	float a = texture(noise_t, vec2(UV.x * 2.0 + TIME * .011, .13 + y * .06)).r, b = texture(noise_t, vec2(UV.x * 5.0 - TIME * .017, .57 + y * .09)).g, d = texture(noise_t, vec2(UV.x * 1.5, y * .5 + TIME * .035)).r;
	float s = .30 + .75 * smoothstep(.32, .72, a) + .40 * smoothstep(.45, .75, b); ALBEDO = mix(hue, vec3(1.0, .98, .92), heart * .65 + .25 * y) * s * (.72 + .5 * d) * f * smoothstep(0.0, .10, y) * mix(.55, 1.0, y) * on * mix(.20, .30, heart) * (1.0 - night * .52) * mix(1.0, smoothstep(1.0, .55, y), open); ALPHA = 1.0;
}

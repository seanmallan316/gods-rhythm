shader_type spatial; render_mode unshaded, cull_disabled, shadows_disabled, depth_draw_never, blend_mix;
// the earth torn open in a line. UV.x: along it, UV.y: across. front: how far the tear has run
#include "lit.gdshaderinc"
uniform float front = 0.0; uniform float age = 0.0; uniform float seed = 0.0; uniform float wide = 1.0; uniform float long_ = 12.0; varying vec3 wp;
void vertex() { wp = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz; }
void fragment() {
	float x = UV.x * long_, y = (UV.y - .5) * 2.0 * wide, n = texture(noise_t, vec2(x * .060 + seed, .3)).r - .5, m = texture(noise_t, vec2(x * .30 + seed, .7)).g - .5, c0 = n * .9 + m * .28, d = abs(y - c0), run = smoothstep(front + .01, front - .07, UV.x), w = (.20 + .13 * m) * (1.0 - .62 * UV.x) * run * smoothstep(0.0, .04, UV.x);
	w = max(w, .0005); float a = smoothstep(w, w * .55, d) * run, f = texture(noise_t, wp.xz * .42 + seed).r, g = texture(noise_t, wp.xz * 1.1).g, br = smoothstep(.030, .008, abs(f - .5 + (g - .5) * .12)) * smoothstep(1.15 * (1.0 - .5 * UV.x), .15, d) * run; // the small cracks beside it
	float lp = smoothstep(w * 1.9 + .02, w * .9, d) * (1.0 - a) * run; vec3 wall = mix(vec3(.24, .17, .11), vec3(.012, .009, .007), smoothstep(w, w * .35, d)); vec3 lt = amb_u * 1.1 + sun_c * .28; vec3 c = mix(vec3(.020, .015, .011) * lt, mix(vec3(.52, .42, .30), vec3(.30, .22, .15), g) * lt, lp); c = mix(c, wall * lt, a);
	ALBEDO = c; ALPHA = clamp(max(max(a, br * .8), lp * .75), 0.0, 1.0) * (1.0 - smoothstep(6.0, 8.5, age)) * smoothstep(1.0, .9, abs(UV.y * 2.0 - 1.0));
}

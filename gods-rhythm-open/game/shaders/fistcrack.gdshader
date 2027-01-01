shader_type spatial; render_mode unshaded, cull_disabled, shadows_disabled, depth_draw_never, blend_mix;
// the ground where he came down: cracks with a lit lip, closing again in time
#include "lit.gdshaderinc"
uniform sampler2D tex : filter_linear_mipmap; uniform float age = 0.0; varying vec3 wp;
void vertex() { wp = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz; }
void fragment() {
	float e = length(UV * 2.0 - 1.0), grow = smoothstep(0.0, .09, age), gone = 1.0 - smoothstep(5.0, 8.5, age); vec2 d = (UV - .5); vec3 t = texture(tex, UV).rgb; float c = t.r * smoothstep(grow * 1.15, grow * 1.15 - .25, e), lip = texture(tex, UV + normalize(sun_d.xz + .001) * .006).r * (1.0 - t.r) * smoothstep(grow * 1.15, grow * 1.15 - .25, e);
	vec3 dark = vec3(.018, .014, .010) * (amb_u + sun_c * .05), li = vec3(.55, .46, .36) * (amb_u * .8 + sun_c * .35); float a = max(c * .92, lip * .38) + t.g * .28 * grow * (1.0 - e); ALBEDO = mix(dark, li, lip * (1.0 - c)); ALPHA = clamp(a, 0.0, 1.0) * gone * smoothstep(1.0, .85, e);
}

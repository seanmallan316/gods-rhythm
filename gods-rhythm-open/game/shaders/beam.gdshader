shader_type spatial; render_mode unshaded, cull_disabled, shadows_disabled, depth_draw_never, blend_add, fog_disabled;
// what falls through coloured glass: bands of colour, dust turning in it
#include "lit.gdshaderinc"
varying vec3 wp;
void vertex() { wp = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz; }
void fragment() {
	float k = smoothstep(0.0, .22, UV.x) * smoothstep(1.0, .78, UV.x) * mix(1.0, .22, UV.y) * smoothstep(1.0, .86, UV.y); float n = texture(noise_t, vec2(UV.x * .5 + COLOR.r, UV.y * .22 - TIME * .012)).r, d = texture(noise_t, wp.xy * .55 + wp.z * .3 + TIME * vec2(.006, -.004)).b;
	k *= .55 + .9 * n; float h = fract(UV.x * 2.3 + COLOR.r * .9 + COLOR.g); vec3 c = mix(mix(vec3(1.0, .45, .28), vec3(1.0, .82, .45), smoothstep(.1, .4, h)), vec3(.35, .60, 1.0), smoothstep(.5, .8, h)); c = mix(c, vec3(1.0, .92, .78), .10 + .2 * UV.y); c *= 1.0 + 3.0 * smoothstep(.80, .92, d) * (1.0 - UV.y);
	ALBEDO = c * c * k * .055 * smoothstep(.3, 1.6, distance(wp, cam_at)); ALPHA = 1.0;
}

shader_type spatial; render_mode unshaded, cull_disabled, depth_draw_never, shadows_disabled;
// the glass of Caer Maren: nearly nothing, but light from far above runs over it in nets, and at its edges the sea leans in
#include "common.gdshaderinc"
global uniform sampler2D noise_t : filter_linear_mipmap, repeat_enable; varying vec3 wp; varying vec3 wn;
void vertex() { wp = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz; wn = normalize(MODEL_NORMAL_MATRIX * NORMAL); }
void fragment() {
	vec3 v = normalize(wp - cam_at); float fr = pow(1.0 - abs(dot(normalize((INV_VIEW_MATRIX * vec4(NORMAL, 0.0)).xyz), v)), 2.6);
	vec2 q = vec2(atan(wp.x - 71.0, wp.z - 2588.0) * 4.2, wp.y * .16); float a = texture(noise_t, q + TIME * vec2(.012, .008)).r, b = texture(noise_t, q * 1.31 - TIME * vec2(.009, .013) + .3).r, c2 = texture(noise_t, q * .23).g; float net = (1.0 - smoothstep(.0, .035, abs(a - b))) * smoothstep(.35, .65, c2);
	ALBEDO = vec3(.42, .86, 1.0) * (.30 + net * 1.3) + vec3(.8, .95, 1.0) * fr * .5; ALPHA = clamp(.035 + net * .15 + fr * .30, 0.0, .5);
}

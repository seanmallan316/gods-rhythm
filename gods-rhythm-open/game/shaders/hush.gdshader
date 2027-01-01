shader_type spatial; render_mode unshaded, cull_back, shadows_disabled, depth_draw_never, blend_premul_alpha, fog_disabled;
// the Maestro's shield: silence that one can see. It cracks when his own notes come back to him
#include "lit.gdshaderinc"
uniform float crack = 0.0; uniform float flash = 0.0; uniform float there = 1.0; varying vec3 op;
void vertex() { op = VERTEX; }
void fragment() {
	float f = pow(1.0 - clamp(dot(NORMAL, VIEW), 0.0, 1.0), 2.6); vec2 u = vec2(atan(op.x, op.z) * .8, op.y * .45); float n = texture(noise_t, u * .7 + vec2(TIME * .02, -TIME * .05)).r, c = abs(texture(noise_t, u * 1.3).r - .5), ln = smoothstep(.045 * crack, 0.0, c) * step(.01, crack);
	vec3 k = vec3(.42, .18, .85) * (f * 1.1 + .05 * n) + vec3(1.0, .72, .35) * ln * 1.6 + vec3(.8, .6, 1.0) * flash * (.25 + f); float a = clamp(f * .55 + .06 + ln * .8 + flash * .3, 0.0, .9); ALBEDO = k * there; ALPHA = a * there;
}

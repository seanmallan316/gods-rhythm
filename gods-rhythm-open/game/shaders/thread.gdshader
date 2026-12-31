shader_type spatial; render_mode unshaded, cull_disabled, shadows_disabled, depth_draw_never, blend_add, fog_disabled;
// the golden thread that leads him on: two strands turning about each other, with light running ahead
#include "lit.gdshaderinc"
uniform float power = 1.0;
void vertex() { VERTEX.y += sin(UV.y * .7 - TIME * 1.7) * .07; }
void fragment() { float u = UV.x, v = UV.y; float a = sin(v * 1.05 - TIME * 2.2) * .42, n = texture(noise_t, vec2(v * .05 - TIME * .12, u * .10)).r;
	float s = exp(-pow((u - a) * 9.0, 2.0)) + exp(-pow((u + a) * 9.0, 2.0)); float halo = exp(-u * u * 5.5) * .20; float run = pow(.5 + .5 * sin(v * .55 - TIME * 4.2), 6.0);
	float edge = smoothstep(1.0, .55, abs(u)); vec3 c = mix(vec3(1.0, .52, .12), vec3(1.0, .86, .50), clamp(s * .5 + run, 0.0, 1.0)); ALBEDO = c * (s * (.42 + .9 * run) + halo * (.7 + run)) * (.55 + .7 * n) * edge * COLOR.a * power * mix(1.15, .62, night); ALPHA = 1.0; }

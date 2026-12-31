shader_type spatial; render_mode unshaded, cull_disabled, shadows_disabled, depth_draw_never, blend_mix, fog_disabled;
// the golden thread that leads him on: two strands turning about each other, with light running ahead
#include "lit.gdshaderinc"
uniform float power = 1.0;
void vertex() { VERTEX.y += sin(UV.y * .7 - TIME * 1.7) * .07; }
void fragment() { float u = UV.x, v = UV.y; float a = sin(v * 1.05 - TIME * 2.2) * .46, n = texture(noise_t, vec2(v * .05 - TIME * .12, u * .10)).r;
	float d = min(abs(u - a), abs(u + a)); float s = smoothstep(.20, .10, d), rim = smoothstep(.34, .16, d), run = pow(.5 + .5 * sin(v * .55 - TIME * 4.2), 6.0), halo = exp(-u * u * 4.5) * (.18 + .34 * run);
	vec3 c = mix(vec3(.42, .12, .01), mix(vec3(1.0, .50, .04), vec3(1.0, .80, .30), clamp(run + n * .3, 0.0, 1.0)) * (1.0 + .55 * run), s); c = mix(vec3(1.0, .70, .22) * 1.2, c, max(rim, s));
	ALBEDO = c * mix(1.0, .62, night); ALPHA = clamp(max(max(s, rim * .75), halo) * smoothstep(1.0, .7, abs(u)) * COLOR.a * power, 0.0, 1.0); }

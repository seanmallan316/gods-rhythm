shader_type spatial; render_mode unshaded, cull_disabled, shadows_disabled, depth_draw_never, blend_premul_alpha, fog_disabled;
// the golden thread that leads him on: two hair-fine strands of light turning about each other, more a glimmer in the air than a line
#include "lit.gdshaderinc"
uniform float power = 1.0; uniform float s0 = 0.0; uniform float end = 100.0; varying vec3 wp; varying float a0;
void vertex() {
	vec3 w = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz, t = normalize(NORMAL), v = normalize(cam_at - w); float s = UV.y; w.y += sin(s * .16 - TIME * .55) * .10 + sin(s * .41 + TIME * .37) * .05; vec3 side = normalize(cross(t, v)); w += side * UV.x * .50; wp = w; float d = s - s0;
	a0 = smoothstep(.8, 5.0, d) * smoothstep(44.0, 15.0, d) * smoothstep(0.0, 3.0, end - s) * power; VERTEX = (inverse(MODEL_MATRIX) * vec4(w, 1.0)).xyz;
}
void fragment() {
	if (a0 < .004) discard; float u = UV.x, s = UV.y, ph = s * .92 - TIME * .75, br = .5 + .5 * sin(s * .085 - TIME * .42), n = texture(noise_t, vec2(s * .021 - TIME * .020, .37)).r; float A = .52 * (.80 + .20 * sin(s * .13 + TIME * .3));
	float y1 = sin(ph) * A, y2 = -y1, z1 = cos(ph), z2 = -z1, px = max(fwidth(u), .004); vec2 d = abs(vec2(u - y1, u - y2)) * inversesqrt(1.0 + pow(cos(ph) * A * .92 * .5, 2.0)); vec2 core = smoothstep(vec2(.030 + px), vec2(.006), d), glow = exp(-d * d * 95.0), dep = .55 + .45 * vec2(z1, z2);   // the strand in front is brighter than the one behind
	float run = pow(.5 + .5 * sin(s * .16 - TIME * 1.05), 9.0), k = dot(core * dep, vec2(1.0)) * .55 + dot(glow * dep, vec2(1.0)) * .16; float rung = smoothstep(.10, .0, abs(fract(ph / 3.14159 * 2.0) - .5)) * step(abs(u), abs(y1)) * .07; k += rung; k *= (.42 + .30 * br + 1.1 * run * n * 1.6) * mix(.50, 1.0, smoothstep(.28, .58, n + br * .25));
	k += exp(-u * u * 7.0) * (.012 + .05 * run); vec3 c = mix(vec3(1.0, .66, .22), vec3(1.0, .93, .74), clamp(run + core.x * .4 + core.y * .4, 0.0, 1.0)); float L = mix(2.7, .85, night); ALBEDO = c * k * a0 * L; ALPHA = clamp(k * mix(.80, .42, night) * a0, 0.0, .60);
}

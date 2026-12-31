shader_type spatial; render_mode ambient_light_disabled, cull_disabled;
// torn earth round the place where it fell: burnt, and still glowing in the cracks. UV.x: from the middle to the rim
#include "lit.gdshaderinc"
#include "sun.gdshaderinc"
uniform float heat = 1.0; varying vec3 wp;
void vertex() { wp = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz; }
void fragment() {
	float n = texture(noise_t, wp.xz * .16).r, m = texture(noise_t, wp.xz * .55).g, f = texture(noise_t, wp.xz * 1.6).r; vec3 c = mix(vec3(.030, .022, .020), vec3(.085, .050, .030), smoothstep(.45, 1.0, UV.x + (n - .5) * .5)) * (.6 + .8 * f); NORMAL = relief(VERTEX, NORMAL, m * .10 + f * .05, 1.0);
	vec3 N = normalize((INV_VIEW_MATRIX * vec4(NORMAL, 0.0)).xyz); float cr = smoothstep(.055, .0, abs(n - .5)) + smoothstep(.045, .0, abs(m - .52)) * .7; float g = cr * smoothstep(1.02, .1, UV.x) * heat; matter(.4, 0.0, .85, .25);
	if (UV.x + (m - .5) * .5 > 1.08) discard; ALBEDO = c; EMISSION = c * around(N, .8, .3) + mix(vec3(1.0, .20, .03), vec3(.65, .90, 1.0), smoothstep(.45, .0, UV.x)) * g * (2.2 + .6 * sin(TIME * 3.0 + wp.x)) + vec3(.35, .65, 1.0) * exp(-UV.x * 5.0) * heat * .9; ROUGHNESS = 1.0; FOG = air(wp);
}

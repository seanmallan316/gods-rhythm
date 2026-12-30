shader_type spatial; render_mode ambient_light_disabled, cull_back;
#include "lit.gdshaderinc"
#include "sun.gdshaderinc"
uniform sampler2D tex : source_color, filter_linear_mipmap_anisotropic; uniform float flash = 0.0; uniform float grey = 0.0; uniform vec3 glow : source_color = vec3(0.0); uniform float ghost = 0.0; uniform float wild = 0.0; uniform vec3 dye = vec3(1.0); uniform float foot = 1.0; varying vec3 wp; varying float up0;
void vertex() { wp = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz; up0 = wp.y - MODEL_MATRIX[3].y; }
void fragment() {
	vec3 c = texture(tex, UV).rgb * dye; float l = lum(c); c = mix(c, vec3(l) * vec3(.84, .90, 1.04), grey); c *= 1.0 - wet * .15; if (ghost > .01 && ign(FRAGCOORD.xy) < ghost) discard;
	vec3 N = normalize((INV_VIEW_MATRIX * vec4(NORMAL, 0.0)).xyz); float ao = mix(.62, 1.0, smoothstep(-.6, .5, N.y)) * mix(1.0, mix(.7, 1.0, smoothstep(0.0, .7, up0)), foot); vec3 kl = normalize(VIEW + vec3(-.35, .55, 0.0)); float nv = max(0.0, dot(NORMAL, VIEW)), f = smoothstep(.45, 1.0, 1.0 - nv); vec3 sv = normalize((VIEW_MATRIX * vec4(sun_d.x, .55, sun_d.z, 0.0)).xyz - vec3(0.0, 0.0, 1.1)); float b = smoothstep(-.35, .5, dot(NORMAL, sv)), e = f * f * b;
	vec3 k = c * around(N, ao, .42) + c * fill_c * max(0.0, dot(NORMAL, kl) * .6 + .4) + (min(sun_c, vec3(1.6)) * .30 + amb_u * .9) * e * (.34 + c * 1.6); float q = smoothstep(.30, .95, 1.0 - nv) * (.35 + .65 * b); k = mix(k, vec3(1.25, .10, .17) * 1.1, min(1.0, q * q * wild)); k += vec3(1.0, .35, .25) * flash * .9 + glow * (q * 1.6 + .10);
	matter(.42, 0.0, .80, .22); ALBEDO = c * mix(1.0, clouds(wp), 1.0 - mood.z); EMISSION = k; ROUGHNESS = 1.0; FOG = air(wp);
}

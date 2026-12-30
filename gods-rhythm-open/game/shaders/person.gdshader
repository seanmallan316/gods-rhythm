shader_type spatial; render_mode diffuse_lambert_wrap, specular_disabled, cull_back;
#include "common.gdshaderinc"
uniform sampler2D tex : source_color, filter_linear_mipmap; uniform float flash = 0.0; uniform float grey = 0.0; uniform vec3 glow : source_color = vec3(0.0); uniform float ghost = 0.0; uniform float wild = 0.0; uniform vec3 dye = vec3(1.0); varying vec3 wp;
void vertex() { wp = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz; }
void fragment() {
	vec3 c = texture(tex, UV).rgb; c *= dye; float l = dot(c, vec3(.3, .55, .15)); c = mix(c, vec3(l) * vec3(.84, .9, 1.04), grey); c *= 1.0 - wet * .15; float rim = pow(1.0 - clamp(dot(NORMAL, VIEW), 0.0, 1.0), 3.0); vec3 up = (INV_VIEW_MATRIX * vec4(NORMAL, 0.0)).xyz;
	if (ghost > .01 && hash12(floor(FRAGCOORD.xy)) < ghost) discard;
	ALBEDO = min(c * 1.12, vec3(1.0)); ROUGHNESS = .75; EMISSION = c * rim * mix(vec3(.55, .60, .75), vec3(.18, .24, .5), night) * (.4 + .6 * clamp(up.y + .4, 0.0, 1.0)) + vec3(1.0, .35, .25) * flash * .8 + glow * (rim * 1.4 + .12) + wild * vec3(1.0, .12, .10) * rim * .8;
}

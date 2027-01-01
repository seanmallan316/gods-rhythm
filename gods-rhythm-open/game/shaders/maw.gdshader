shader_type spatial; render_mode ambient_light_disabled, cull_disabled;
// palate, tongue and teeth of the Umbralith; what he breathes lights it from behind
#include "lit.gdshaderinc"
#include "sun.gdshaderinc"
uniform float fire = 0.0; uniform float healed = 0.0; uniform float veil = 0.0; varying vec3 op; varying vec3 vc; varying vec3 wp;
void vertex() { op = VERTEX; vc = COLOR.rgb; wp = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz; }
void fragment() {
	if (veil > .001 && ign(FRAGCOORD.xy) < veil) discard;
	vec3 c = vc * vc; if (!FRONT_FACING) NORMAL = -NORMAL; vec3 N = normalize((INV_VIEW_MATRIX * vec4(NORMAL, 0.0)).xyz); matter(.3, 0.0, .35, 1.2); float bone = step(.35, vc.g), back = smoothstep(.46, .32, op.z);
	EMISSION = c * around(N, .7, .3) + c * fill_c * .5 + mix(vec3(3.2, .9, .12), vec3(3.0, 2.0, .8), healed) * fire * mix(.25 + 1.4 * back, .18, bone); ALBEDO = c; ROUGHNESS = 1.0; FOG = air(wp);
}

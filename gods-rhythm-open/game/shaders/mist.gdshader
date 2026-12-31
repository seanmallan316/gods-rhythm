shader_type spatial; render_mode unshaded, cull_disabled, shadows_disabled, depth_draw_never, fog_disabled;
// the cloud that stands at the foot of a waterfall
#include "lit.gdshaderinc"
varying vec3 wp; varying float id;
void vertex() { wp = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz; id = COLOR.r; }
void fragment() {
	float n = texture(noise_t, vec2(UV.x * .55 + id * .37 + TIME * .010, UV.y * .42 - TIME * .055)).r * .6 + texture(noise_t, vec2(UV.x * 1.3 - TIME * .016 + id, UV.y * .9 - TIME * .09)).g * .4; float x = 1.0 - pow(abs(UV.x * 2.0 - 1.0), 2.4), y = smoothstep(1.0, .05, UV.y) * smoothstep(-.02, .10, UV.y);
	float a = smoothstep(.30, .68, n * .8 + y * .22) * x * y * .62 * smoothstep(1.2, 5.0, distance(wp, cam_at)); vec3 c = amb_u * 1.3 + sun_c * .36 * clouds(wp); vec4 A = air(wp); ALBEDO = mix(c * vec3(.90, .97, 1.0) * .8, A.rgb, A.a); ALPHA = clamp(a, 0.0, 1.0);
}

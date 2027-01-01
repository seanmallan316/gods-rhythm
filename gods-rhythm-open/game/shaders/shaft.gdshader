shader_type spatial; render_mode unshaded, cull_disabled, shadows_disabled, depth_draw_never, blend_add, fog_disabled;
// light made visible: beams that come down along the sun or the moon, between leaves, over roofs, out of the clouds
#include "lit.gdshaderinc"
uniform float far_ = 0.0; uniform float power = 1.0; varying flat vec4 id; varying float dist; varying float yy; varying vec3 wp;
void vertex() {
	vec3 o = MODEL_MATRIX[3].xyz; id = INSTANCE_CUSTOM; float L = far_ > .5 ? 620.0 : 21.0; vec3 b = vec3(o.x, h_lin(o.xz) - (far_ > .5 ? 14.0 : .4), o.z); vec3 s = normalize(sun_d + vec3(0.0, .10, 0.0)); vec3 m = cam_at - (b + s * L * .3), side = normalize(cross(s, m)); float w = mix(far_ > .5 ? 46.0 : 1.15, far_ > .5 ? 14.0 : .55, UV.y) * (.7 + id.y * .9); wp = b + s * L * UV.y + side * (UV.x - .5) * 2.0 * w + side * (id.z - .5) * (far_ > .5 ? 0.0 : 1.6); yy = UV.y; dist = distance(b.xz, cam_at.xz); VERTEX = (inverse(MODEL_MATRIX) * vec4(wp, 1.0)).xyz;
}
void fragment() {
	float x = UV.x * 2.0 - 1.0, k = 1.0 - x * x; k *= k; float a = texture(noise_t, vec2(UV.x * .16 + id.x, yy * .08 + TIME * .010)).r, b = texture(noise_t, vec2(UV.x * .42 - TIME * .013 + id.x * 3.0, yy * .12)).g; k *= smoothstep(.30, .70, a * .6 + b * .4) * 1.7; k *= smoothstep(0.0, .12, yy) * (1.0 - smoothstep(.50, 1.0, yy)); k *= far_ > .5 ? smoothstep(140.0, 420.0, dist) * smoothstep(1500.0, 800.0, dist) : smoothstep(6.0, 14.0, distance(wp, cam_at)) * smoothstep(66.0, 40.0, dist);
	float breathe = .55 + .45 * sin(TIME * (.16 + id.z * .2) + id.x * 40.0); vec3 c = mix(mix(vec3(1.0, .80, .50), vec3(1.0, .50, .24), mood.x), vec3(.34, .50, 1.0), night) * mix(.50, .30, night) * (far_ > .5 ? .42 : .55); k *= breathe * power * (1.0 - mood.y) * (1.0 - mood.z) * (1.0 - mood.w); if (k < .004) discard; ALBEDO = c * k; ALPHA = 1.0;
}

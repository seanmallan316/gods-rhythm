shader_type spatial; render_mode unshaded, cull_back, shadows_disabled, depth_draw_always, blend_mix, fog_disabled;
// living water that holds a shape: the great serpent and the lances of the Tidelance (scripts/tide.gd)
#include "lit.gdshaderinc"
uniform sampler2D nrm : filter_linear_mipmap; uniform float melt = 0.0; uniform float head = 0.0; uniform float bolt = 0.0;
varying vec3 wp; varying vec3 wn; varying float s_;
void vertex() {
	float t = TIME; vec3 v = VERTEX; if (bolt > .5) { float z = v.z; v.xy *= .55 + .45 * sin(z * 7.0 - t * 26.0) * .35 + .25; v.xy *= smoothstep(.52, .0, z) * .9 + .1; s_ = z; } else s_ = 0.0;
	wp = (MODEL_MATRIX * vec4(v, 1.0)).xyz; wn = normalize(mat3(MODEL_MATRIX) * NORMAL); float q = bolt > .5 ? 0.0 : 1.0; wp += wn * q * (.10 * sin(dot(wp, vec3(2.1, 3.3, 1.7)) * 1.6 - t * 11.0) + melt * melt * 1.6); wp.y -= q * melt * melt * 5.0;
	VERTEX = (VIEW_MATRIX * vec4(wp, 1.0)).xyz; POSITION = PROJECTION_MATRIX * vec4(VERTEX, 1.0);
}
void fragment() {
	float t = TIME, D = distance(wp, cam_at); vec3 V = (cam_at - wp) / D; vec4 n0 = texture(noise_t, wp.xz * .11 + vec2(wp.y * .09, -t * .22)), n1 = texture(noise_t, wp.xy * .17 + vec2(t * .18, wp.z * .13 - t * .31)), n2 = texture(noise_t, wp.zy * .46 + vec2(-t * .5, t * .2));
	vec3 N = normalize(wn + (vec3(n0.r, n1.g, n2.b) - .5) * 1.5 + (bolt > .5 ? vec3(0.0) : vec3(texture(nrm, UV).rg * 2.0 - 1.0, 0.0) * .55)); float nv = clamp(dot(N, V), 0.0, 1.0), fr = pow(1.0 - nv, 3.0); vec3 R = reflect(-V, N);
	vec3 deep = vec3(.010, .17, .26), lightw = vec3(.06, .62, .70); float flow = n0.g * .5 + n1.r * .5; vec3 L = amb_u * 1.2 + sun_c * .45 + .10; vec3 c = mix(deep, lightw, smoothstep(.36, .64, flow) * .8 + .2 * nv) * L * 1.25; c += skyenv(R, 1.4) * (.12 + .85 * fr); c += sun_c * pow(max(0.0, dot(normalize(V + sun_d), N)), 60.0) * 1.6;
	float foam = smoothstep(.56, .70, n2.g * .55 + n1.b * .45 + fr * .22 + melt * .5) + smoothstep(.55, .95, fr) * .35; c = mix(c, (amb_u * 1.3 + sun_c * .6) * vec3(.90, .98, 1.0), clamp(foam, 0.0, 1.0) * .85); c += vec3(.05, .55, .60) * (.20 + .35 * night) * (1.0 - fr);
	float a = clamp(.66 + .34 * fr + foam * .3, 0.0, 1.0); if (bolt > .5) a *= smoothstep(-.52, -.10, s_); if (melt > .001 && n2.r * .6 + n0.b * .4 < melt * .95 + .02) discard; ALBEDO = mix(c, air(wp).rgb, air(wp).a * .6); ALPHA = a;
}

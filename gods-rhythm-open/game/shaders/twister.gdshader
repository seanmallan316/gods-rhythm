shader_type spatial; render_mode unshaded, cull_disabled, shadows_disabled, depth_draw_never, blend_mix, fog_disabled;
// the whirlwind: sheets of dust and cloud that turn about each other, brown at the foot, storm grey above
#include "lit.gdshaderinc"
uniform float layer = 0.0; uniform float power = 1.0; varying float yy; varying vec3 wp; varying float face_;
vec2 spine(float y, float t) { return vec2(sin(y * 3.7 - t * 1.25) * 9.0 + sin(y * 8.0 + t * 2.1) * 2.2, cos(y * 3.1 - t * 1.05) * 8.0) * y; }
void vertex() { float y = UV.y, a = UV.x * 6.28318, H = 125.0; yy = y; float r = (2.6 + 15.0 * y + 46.0 * pow(y, 2.3)) * (.72 + .30 * layer) * (1.0 + .10 * sin(a * 3.0 + TIME * 5.0 + y * 9.0)); vec2 s = spine(y, TIME); vec3 o = MODEL_MATRIX[3].xyz + vec3(cos(a) * r + s.x, y * H - .5, sin(a) * r + s.y); wp = o; vec3 n = normalize(vec3(cos(a), -.25, sin(a))); face_ = abs(dot(n, normalize(cam_at - o))); VERTEX = (inverse(MODEL_MATRIX) * vec4(o, 1.0)).xyz; }
void fragment() {
	float sp = 1.9 - .5 * layer, T = TIME; float hy = pow(yy, .55), u = UV.x - T * .42 * sp; // bands that climb round it like the thread of a screw
	float n = texture(noise_t, vec2(u, hy * 3.2 - UV.x * 1.0 - T * .16)).r, m = texture(noise_t, vec2(u * 2.0 + .3, hy * 7.0 - UV.x * 2.0 - T * .34)).g, f = texture(noise_t, vec2(u * 3.0, hy * 15.0 - UV.x * 4.0 - T * .6)).r;
	float k = .62 + .38 * smoothstep(.38, .56, n * .5 + m * .34 + f * .16); k *= mix(.42, 1.0, smoothstep(.0, .55, face_)) * smoothstep(0.0, .015, yy) * smoothstep(1.0, .70, yy); vec3 dust = vec3(.34, .23, .14), cl = vec3(.20, .22, .29); vec3 c = mix(dust, cl, smoothstep(.02, .30, yy + (m - .5) * .12)); c *= mix(.16, 1.75, smoothstep(.36, .62, n * .42 + m * .33 + f * .25)); c *= mix(amb_u, vec3(lum(amb_u)), .5) * 1.15 + min(sun_c, vec3(1.2)) * .05; c += vec3(.5, .6, 1.0) * air_k.w * .8 * m; vec4 A = air(wp); ALBEDO = mix(c, A.rgb, A.a * .10); ALPHA = clamp(k * (1.05 - .16 * layer) * power, 0.0, .98);
}

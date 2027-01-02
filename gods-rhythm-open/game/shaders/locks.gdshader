shader_type spatial; render_mode ambient_light_disabled, cull_disabled;
// loose curls that the wind tears out of his hair. They grow from his head and whip to where the air streams; when it is still they lie down and are not seen
#include "lit.gdshaderinc"
#include "sun.gdshaderinc"
#include "gale.gdshaderinc"
varying vec3 wp; varying vec3 col; varying vec2 uv_; varying vec3 dir_;
vec4 h4(float n) { return fract(sin(vec4(n, n + 17.3, n + 41.7, n + 83.1) * vec4(12.9898, 78.233, 37.719, 93.989)) * 43758.5453); }
void vertex() {
	vec4 h = h4(float(INSTANCE_ID) + 2.0); vec3 R = MODEL_MATRIX[3].xyz, n = normalize(MODEL_MATRIX[1].xyz), W = gale_.xyz; float g = gale_.w, T = gale_o.w, L = mix(.055, .135, h.x) * smoothstep(.03, .45, g), ds = L / 9.0; vec3 s1 = normalize(cross(n, W) + vec3(.01, .0, .02)), s2 = normalize(cross(W, s1)), p = R - n * .012, d = n; int k = int(UV.x * 9.0 + .5);
	float away = dot(n, W); vec3 W1 = normalize(W + n * max(0.0, -away) * .9); // on the side the wind comes from it is combed flat over the head, not through it
	for (int i = 0; i < k; i++) { float f = float(i) / 9.0, a = T * (21.0 + 12.0 * h.y) - f * 6.5 + h.z * 6.28, b = T * (33.0 + 15.0 * h.w) - f * 9.0 + h.x * 6.28; d = normalize(mix(n, W1, smoothstep(-.05, .42, f + .25 * g)) + (s1 * (sin(a) * .62 + sin(b) * .34) + s2 * (cos(a * .83 + 1.7) * .52 + sin(b * 1.1) * .30)) * (.25 + 1.15 * f) * (.55 + .6 * g)); p += d * ds; }
	vec3 sd = normalize(cross(d, p - CAMERA_POSITION_WORLD)); float w = mix(.0045, .0090, h.w) * (1.0 - .88 * UV.x * UV.x) * smoothstep(.0, .12, g); p += sd * (UV.y - .5) * 2.0 * w; wp = p; uv_ = UV; dir_ = d; col = COLOR.rgb; vec3 N = normalize(n * .7 + normalize(p - CAMERA_POSITION_WORLD) * -.6 + sd * (UV.y - .5) * 1.2);
	POSITION = PROJECTION_MATRIX * VIEW_MATRIX * vec4(p, 1.0); VERTEX = (VIEW_MATRIX * vec4(p, 1.0)).xyz; NORMAL = normalize((VIEW_MATRIX * vec4(N, 0.0)).xyz);
}
void fragment() {
	float s = .5 + .5 * sin(uv_.y * 19.0 + uv_.x * 3.0); vec3 c = lin(col) * mix(.55, 1.35, s) * mix(.75, 1.45, uv_.x), N = normalize((INV_VIEW_MATRIX * vec4(NORMAL, 0.0)).xyz); float th = dot(normalize(dir_), normalize(sun_d + normalize(cam_at - wp))), sp = pow(max(0.0, 1.0 - th * th), 18.0);
	matter(.55, .30, .55, .30); l_tc = vec3(1.0, .55, .25); ALBEDO = c * mix(1.0, clouds(wp), 1.0 - mood.z); EMISSION = c * around(N, .85, .4) + c * fill_c * .5 + min(sun_c, vec3(1.6)) * c * sp * .9; ROUGHNESS = 1.0; FOG = air(wp);
}

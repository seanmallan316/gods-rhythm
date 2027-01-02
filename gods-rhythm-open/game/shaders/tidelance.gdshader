shader_type spatial; render_mode ambient_light_disabled, cull_back;
// the Tidelance. It is poured out of the band on his wrist as water and stands; its heart lives. COLOR.a: 1 heart, .5 fin
#include "lit.gdshaderinc"
#include "sun.gdshaderinc"
uniform sampler2D tex : source_color, filter_linear_mipmap_anisotropic; uniform sampler2D nrm : filter_linear_mipmap; uniform float outed = 1.0; uniform float lo = -1.0; uniform float hi = 1.0; uniform vec3 hue : source_color = vec3(.3, .85, 1.0); uniform float pulse = 0.0; uniform float full = 1.0;
varying vec3 wp; varying float s0; varying float K;
void vertex() {
	vec3 p = VERTEX; float L = p.y >= 0.0 ? hi : -lo; s0 = clamp(abs(p.y) / L, 0.0, 1.0); K = COLOR.a; float g = outed * 1.25, w = (1.0 - smoothstep(g - .55, g - .2, s0)) ; if (outed < .999) { float soft = 1.0 - w; p.xz *= mix(.9, .45, soft); p.xz += soft * .035 * vec2(sin(s0 * 30.0 - TIME * 22.0), cos(s0 * 26.0 - TIME * 19.0)); }
	VERTEX = p; wp = (MODEL_MATRIX * vec4(p, 1.0)).xyz;
}
void fragment() {
	float g = outed * 1.25; if (outed < .999 && s0 > g) discard; float young = outed < .999 ? smoothstep(g - .55, g - .08, s0) : 0.0, D = distance(wp, cam_at); vec3 V = normalize(cam_at - wp), n = normalize(NORMAL), c = texture(tex, UV).rgb; vec4 q = texture(nrm, UV); vec2 b = (q.rg * 2.0 - 1.0) * smoothstep(40.0, 8.0, D); float ro = q.b, me = smoothstep(.2, .75, q.a);
	vec3 p1 = dFdx(VERTEX), p2 = dFdy(VERTEX); vec2 u1 = dFdx(UV), u2 = dFdy(UV); vec3 x1 = cross(p2, n), x2 = cross(n, p1), T = x1 * u1.x + x2 * u2.x, B = x1 * u1.y + x2 * u2.y; float im = inversesqrt(max(max(dot(T, T), dot(B, B)), 1e-20)); n = normalize(n * sqrt(max(.05, 1.0 - min(dot(b, b), .9))) + T * im * b.x - B * im * b.y);
	vec3 N = normalize((INV_VIEW_MATRIX * vec4(n, 0.0)).xyz), R = reflect(-V, N); float nv = max(0.0, dot(N, V)), fr = pow(1.0 - nv, 5.0), ao = mix(.62, 1.0, smoothstep(-.9, .5, N.y)); ro = mix(ro, .25, .35); // always wet
	float heart = smoothstep(.75, .95, K), fin = step(.3, K) * step(K, .7); matter(.35, fin * .8, max(.12, ro), mix(1.4, 3.4, me)); l_tc = vec3(.25, .95, .9); NORMAL = normalize((VIEW_MATRIX * vec4(N, 0.0)).xyz);
	vec3 env = skyenv(R, 1.0 + ro * 4.0), k = c * around(N, ao, .35) * (1.0 - .8 * me) + c * fill_c * (.4 + .4 * nv) * (1.0 - .6 * me) + env * mix(vec3(.05), c * 1.25, me) * mix(1.0, .55, ro) * ao + env * fr * .4; float live = .55 + .45 * sin(TIME * 2.3 + texture(noise_t, wp.xy * .9 + TIME * .12).r * 9.0);
	k += heart * (hue * hue * (.5 + 1.5 * live) * (.35 + .9 * full) + env * fr) + fin * hue * .18 * (.4 + full) * (.6 + .4 * live); k += hue * pulse * (.15 + 1.3 * pow(1.0 - nv, 2.0)); k = mix(k, hue * (.35 + 1.5 * fr) + env * .5 + vec3(.05), young); ALBEDO = c * mix(.9, .32, me) * (1.0 - young) * clouds(wp); EMISSION = k; ROUGHNESS = 1.0; FOG = air(wp);
}

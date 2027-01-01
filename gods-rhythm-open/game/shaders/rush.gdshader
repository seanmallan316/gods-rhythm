shader_type spatial; render_mode unshaded, cull_disabled, shadows_disabled, depth_draw_opaque, fog_disabled;
// a torrent down a mountainside. UV: metres across and along. COLOR: across, how near a stone, just over a ledge, how steep
#include "lit.gdshaderinc"
varying vec3 wp; varying vec4 kc; varying float hump;
float waves(vec2 u, float t) { float a = textureLod(noise_t, vec2(u.x * .060, u.y * .026 - t * .165), 0.0).r, b = textureLod(noise_t, vec2(u.x * .15 + .3, u.y * .060 - t * .36), 0.0).g; return a * .62 + b * .38; }
void vertex() { vec3 w = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz; kc = COLOR; float h = waves(UV, TIME), e = 1.0 - pow(abs(kc.r * 2.0 - 1.0), 4.0); hump = h; w += NORMAL * ((h - .5) * 1.5 * e + kc.g * .30 + kc.b * .16 * sin(TIME * 7.0 + UV.x * 2.3 + UV.y)); wp = w; VERTEX = (inverse(MODEL_MATRIX) * vec4(w, 1.0)).xyz; }
void fragment() {
	float t = TIME, D = distance(wp, cam_at); vec2 u = UV; u.x += (texture(noise_t, vec2(u.x * .05, u.y * .020 - t * .09)).r - .5) * 1.6;
	float n1 = texture(noise_t, vec2(u.x * .115, u.y * .030 - t * .215)).r, n2 = texture(noise_t, vec2(u.x * .31 + .3, u.y * .075 - t * .50)).g, n3 = texture(noise_t, vec2(u.x * .80, u.y * .170 - t * 1.02)).b, n4 = texture(noise_t, vec2(u.x * 1.9 + .6, u.y * .42 - t * 2.3)).r; float ro = n1 * .36 + n2 * .30 + n3 * .22 + n4 * .12, e = abs(kc.r * 2.0 - 1.0);
	float want = -.03 + kc.b * .30 + kc.g * .34 + smoothstep(.72, 1.0, e) * .20 + (kc.a - .5) * .06 + (hump - .5) * .55; float w = smoothstep(.60 - want, .74 - want, ro), lace = smoothstep(.46 - want * .6, .60 - want * .6, ro) * .55;
	vec3 N = normalize(cross(dFdx(wp), dFdy(wp))); if (N.y < 0.0) N = -N; N = normalize(N + vec3(n3 - .5, 0.0, n2 - .5) * .9 + vec3(n4 - .5, 0.0, n3 - .5) * .5); vec3 V = normalize(wp - cam_at); float nl = max(0.0, dot(N, sun_d)), sh = clouds(wp);
	vec3 amb = mix(amb_d, amb_u, N.y * .5 + .5), deep = vec3(.012, .115, .135), mid = vec3(.085, .36, .38); vec3 body = mix(deep, mid, smoothstep(.34, .60, ro)) * (amb * 1.3 + sun_c * .30 * sh * (.3 + .7 * nl)); vec3 R = reflect(V, N); R.y = abs(R.y) + .02; float F = .03 + .60 * pow(1.0 - max(0.0, dot(-V, N)), 4.0); body = mix(body, skyenv(R, 2.5), F) + sun_c * pow(max(0.0, dot(normalize(R), sun_d)), 50.0) * .5 * sh;
	vec3 foam = vec3(.80, .90, .93) * (amb * 1.05 + sun_c * sh * (.12 + .40 * nl)) * mix(.48, 1.10, smoothstep(.30, .72, n3 * .5 + n4 * .5)); vec3 c = mix(body, foam, max(w * .96, lace * .5)); c += mid * sun_c * .10 * smoothstep(.5, .7, hump) * (1.0 - w);
	float torn = smoothstep(1.02, .84, e + (n1 - .5) * .42 + (n3 - .5) * .22), a = torn * mix(.93, 1.0, w); a *= smoothstep(0.0, 2.5, UV.y); c = drained(c, wp); vec4 A = air(wp); ALBEDO = mix(c, A.rgb, A.a); ALPHA = clamp(a, 0.0, 1.0);
}

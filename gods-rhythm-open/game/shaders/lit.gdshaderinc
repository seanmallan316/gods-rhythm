// The light of the painted world. Shade is coloured, the sun is warm, the air between is part of the picture.
#include "common.gdshaderinc"
global uniform vec3 sun_c; global uniform vec3 sun_d; global uniform vec3 amb_u; global uniform vec3 amb_d; global uniform vec3 haze_c; global uniform vec3 fill_c; global uniform vec4 mood; global uniform vec4 air_k;   // mood: dusk, storm, indoors, under water.  air_k: near haze, far haze, low mist, flash
global uniform sampler2D noise_t : filter_linear_mipmap, repeat_enable;
global uniform sampler2D pano_t : filter_linear_mipmap, repeat_enable; global uniform vec4 pmix; global uniform vec4 pdx;
// what the paint tells the lamp. Packed into three: a phone hands over no more than about 28 values, 15 of them the engine's own (tools/phone checks it)
varying vec4 l_1; varying vec4 l_2; varying vec2 l_3;
#define l_tc l_1.xyz
#define l_soft l_1.w
#define l_an l_2.xyz
#define l_thin l_2.w
#define l_ro l_3.x
#define l_sp l_3.y
float lum(vec3 c) { return dot(c, vec3(.3, .55, .15)); }
vec3 lin(vec3 c) { return c * (c * (c * .305306011 + .682171111) + .012522878); }
float ign(vec2 p) { return fract(52.9829 * fract(dot(floor(p), vec2(.06711056, .00583715)))); }
float clouds(vec3 P) { return mix(1.0, .46, smoothstep(.48, .66, texture(noise_t, P.xz * .0050 + TIME * vec2(.0045, .002)).r) * (1.0 - mood.y) * (1.0 - mood.z)); }
// the painted sky itself as a lamp and a mirror: the light that comes from one direction of it. lod: how blurred the mirror is
vec3 skyenv(vec3 R, float lod) {
	if (mood.z > .5) return mix(amb_d, amb_u, R.y * .5 + .5) * 1.6 + vec3(.9, .62, .34) * .35 * smoothstep(.55, .95, dot(R, normalize(vec3(-.3, .6, -.74))));
	float e = degrees(asin(clamp(R.y, .004, 1.0))), az = atan(R.x, -R.z) * .159155; vec2 uv = vec2(az * 3.0 + pdx.x, clamp(.80 - e / 34.0, .03, .97)); vec3 c = vec3(0.0); vec4 m = pmix; for (int i = 0; i < 4; i++) if (m[i] > .05) { vec3 q = textureLod(pano_t, vec2(uv.x, (float(i) + uv.y) * .25), lod).rgb; c += lin(i == 3 && night > .5 ? q * .5 : q) * m[i]; }
	c = mix(c, vec3(.05, .30, .62) * m.x + vec3(.16, .12, .36) * m.y + vec3(.010, .020, .10) * m.z + vec3(.16, .21, .25) * m.w, smoothstep(17.0, 40.0, e) * .92); c = min(c, vec3(.93)); vec3 a = 2.51 - 2.43 * c, b = .03 - .59 * c; c = (-b + sqrt(b * b + .56 * a * c)) / (2.0 * a) / pdx.y;
	return mix(mix(amb_d * 1.3, haze_c, smoothstep(-.35, .0, R.y)), c, smoothstep(-.03, .06, R.y));
}
// what falls on it from everywhere but the sun
vec3 around(vec3 N, float ao, float soft) { return mix(amb_d, amb_u, N.y * .5 + .5) * pow(vec3(ao), vec3(1.12, 1.0, .70)) * (1.0 + .55 * soft) * (1.0 + (1.0 - mood.z) * .22 * dot(N, vec3(sun_d.x, 0.0, sun_d.z))) + haze_c * (1.0 - mood.z) * (1.0 - mood.w) * .10 * pow(1.0 - abs(N.y), 2.0) * (.6 + .4 * dot(N, normalize(vec3(sun_d.x, .001, sun_d.z)))) * ao + air_k.w * vec3(1.2, 1.4, 2.2) * (.4 + .6 * max(0.0, N.y)); }
// the air: rows of depth. A quick pale veil over the middle distance, a slow one over the far, mist that lies low
vec4 air(vec3 P) {
	float D = distance(P, cam_at); vec3 v = (P - cam_at) / max(D, .01);
	if (mood.w > .5) { float dk = clamp(1.0 + mix(P.y, cam_at.y + v.y * 26.0, smoothstep(8.0, 55.0, D)) / 18.0, 0.0, 1.0); /* far off only the direction counts, so that the deep has no edges */ vec3 w = mix(vec3(.004, .046, .088), vec3(.045, .38, .44), clamp(smoothstep(-.45, .45, v.y) * .62 + .38 * dk * dk, 0.0, 1.0)) * (lum(amb_u) * 1.6 + .12) * mix(.50, 1.10, dk); float fg = 1.0 - exp(-max(0.0, D - air_k.y) * air_k.x); return vec4(w, max(fg, smoothstep(10.0, 30.0, P.y - cam_at.y) * smoothstep(-5.0, -1.0, P.y))); } // from deep down the surface is no ceiling, only a paler blue
	if (mood.z > .5) return vec4(0.0);
	float f = air_k.x * (1.0 - exp(-max(0.0, D - 26.0) * .0085)) + (1.0 - air_k.x) * (1.0 - exp(-max(0.0, D - 60.0) * air_k.y)); float low = exp(-max(0.0, P.y - 1.0) * .05) * (1.0 - exp(-max(0.0, D - 16.0) * .012)) * air_k.z;
	vec3 hc = haze_c + sun_c * pow(max(0.0, dot(v, sun_d)), 6.0) * .10 * (1.0 - mood.y); return vec4(hc, clamp(f + low * .22, 0.0, .97));
}
#define matter(A, B, C, D) l_soft = A; l_thin = B; l_ro = C; l_sp = D; l_tc = vec3(.82, 1.0, .30); l_an = vec3(0.0)
// small relief read out of the paint itself: weave, seams, scars. h: how high, k: how deep
vec3 relief(vec3 P, vec3 N, float h, float k) { vec3 dx = dFdx(P), dy = dFdy(P), a = cross(dy, N), b = cross(N, dx); float dt = dot(dx, a); vec3 g = sign(dt) * (dFdx(h) * a + dFdy(h) * b); return normalize(abs(dt) * N - k * g); }

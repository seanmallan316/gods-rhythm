// The light of the painted world. Shade is coloured, the sun is warm, the air between is part of the picture.
#include "common.gdshaderinc"
global uniform vec3 sun_c; global uniform vec3 sun_d; global uniform vec3 amb_u; global uniform vec3 amb_d; global uniform vec3 haze_c; global uniform vec3 fill_c; global uniform vec4 mood; global uniform vec4 air_k;   // mood: dusk, storm, indoors, under water.  air_k: near haze, far haze, low mist, flash
global uniform sampler2D noise_t : filter_linear_mipmap, repeat_enable;
varying float l_soft; varying float l_thin; varying float l_ro; varying float l_sp;
float lum(vec3 c) { return dot(c, vec3(.3, .55, .15)); }
vec3 lin(vec3 c) { return c * (c * (c * .305306011 + .682171111) + .012522878); }
float ign(vec2 p) { return fract(52.9829 * fract(dot(floor(p), vec2(.06711056, .00583715)))); }
float clouds(vec3 P) { return mix(1.0, .46, smoothstep(.48, .66, texture(noise_t, P.xz * .0050 + TIME * vec2(.0045, .002)).r) * (1.0 - mood.y) * (1.0 - mood.z)); }
// what falls on it from everywhere but the sun
vec3 around(vec3 N, float ao, float soft) { return mix(amb_d, amb_u, N.y * .5 + .5) * pow(vec3(ao), vec3(1.12, 1.0, .70)) * (1.0 + .55 * soft) + air_k.w * vec3(1.2, 1.4, 2.2) * (.4 + .6 * max(0.0, N.y)); }
// the air: rows of depth. A quick pale veil over the middle distance, a slow one over the far, mist that lies low
vec4 air(vec3 P) {
	float D = distance(P, cam_at); vec3 v = (P - cam_at) / max(D, .01);
	if (mood.w > .5) { float dk = clamp(1.0 + mix(P.y, cam_at.y + v.y * 26.0, smoothstep(8.0, 55.0, D)) / 18.0, 0.0, 1.0); /* far off only the direction counts, so that the deep has no edges */ vec3 w = mix(vec3(.003, .036, .115), vec3(.03, .36, .50), clamp(smoothstep(-.45, .45, v.y) * .62 + .38 * dk * dk, 0.0, 1.0)) * (lum(amb_u) * 1.6 + .12) * mix(.50, 1.10, dk); return vec4(w, 1.0 - exp(-max(0.0, D - 7.0) * .034)); }
	if (mood.z > .5) return vec4(0.0);
	float f = air_k.x * (1.0 - exp(-max(0.0, D - 26.0) * .0085)) + (1.0 - air_k.x) * (1.0 - exp(-max(0.0, D - 60.0) * air_k.y)); float low = exp(-max(0.0, P.y - 1.0) * .05) * (1.0 - exp(-max(0.0, D - 16.0) * .012)) * air_k.z;
	vec3 hc = haze_c + sun_c * pow(max(0.0, dot(v, sun_d)), 6.0) * .10 * (1.0 - mood.y); return vec4(hc, clamp(f + low * .22, 0.0, .97));
}
#define matter(A, B, C, D) l_soft = A; l_thin = B; l_ro = C; l_sp = D

shader_type spatial; render_mode ambient_light_disabled, cull_disabled;
// shoals that circle the towers. INSTANCE_CUSTOM: how far round, how high, how wide the ring, how fast
#include "lit.gdshaderinc"
varying vec3 wp; varying vec3 hue;
void vertex() {
	vec4 k = INSTANCE_CUSTOM; float g = floor(k.x * 6.0), a = k.x * TAU + TIME * (.05 + .035 * fract(g * .37)) * (mod(g, 2.0) < .5 ? 1.0 : -1.0) + g * 1.7, sgn = mod(g, 2.0) < .5 ? 1.0 : -1.0; float R = 40.0 + g * 8.0 + (k.z - .5) * 7.0; vec3 c = vec3(sin(a) * R, 12.0 + g * 5.0 + (k.y - .5) * 6.0 + sin(a * 3.0 + g) * 3.5, cos(a) * R - 14.0); vec3 f = vec3(cos(a) * sgn, cos(a * 3.0 + g) * .22, -sin(a) * sgn);
	f = normalize(f); vec3 r = normalize(cross(vec3(0.0, 1.0, 0.0), f)), u = cross(f, r); vec3 v = VERTEX * (.8 + k.w * .9); v.x += sin(TIME * 9.0 + k.y * 40.0 - v.z * 5.0) * .10 * (.5 - v.z); VERTEX = c + r * v.x + u * v.y + f * v.z; NORMAL = r * NORMAL.x + u * NORMAL.y + f * NORMAL.z; wp = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz; hue = mix(vec3(.35, .65, 1.0), mod(g, 3.0) < .5 ? vec3(1.0, .55, .30) : vec3(.45, 1.0, .90), step(.5, fract(g * .5 + .1)));
}
void fragment() { vec3 N = normalize((INV_VIEW_MATRIX * vec4(NORMAL, 0.0)).xyz); matter(.4, .3, .35, 1.4); ALBEDO = hue * .8; EMISSION = hue * around(N, 1.0, .3) * 1.6 + hue * .10; ROUGHNESS = 1.0; FOG = air(wp); }

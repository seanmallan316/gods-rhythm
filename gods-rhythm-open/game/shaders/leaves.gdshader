shader_type spatial; render_mode ambient_light_disabled, cull_disabled, specular_disabled;
// Crowns, bushes, fronds and pot plants. A crown is made of round clumps that turn to the eye and take their light from the ball they belong to
#include "lit.gdshaderinc"
#include "sun.gdshaderinc"
uniform sampler2D leaf : source_color, filter_linear_mipmap, repeat_disable; uniform float under_sea = 0.0;
varying vec3 wp; varying vec3 vc; varying flat int kd; varying vec3 wn; varying vec3 v_k;
#define ao0 v_k.x
#define hh v_k.y
#define hide v_k.z
const vec3 LO[10] = { vec3(.17, .44, .38), vec3(.20, .50, .32), vec3(.13, .36, .42), vec3(.22, .44, .46), vec3(.62, .34, .24), vec3(.54, .20, .28), vec3(.62, .32, .60), vec3(.36, .28, .68), vec3(.46, .60, .84), vec3(.50, .18, .38) };
const vec3 HI[10] = { vec3(.56, .80, .36), vec3(.74, .88, .36), vec3(.36, .68, .48), vec3(.62, .82, .64), vec3(1.12, .82, .34), vec3(1.12, .56, .34), vec3(1.2, .78, .90), vec3(.84, .70, 1.16), vec3(1.02, 1.08, 1.16), vec3(1.0, .38, .44) };
float hs(vec2 q) { return fract(sin(dot(q, vec2(12.9898, 78.233))) * 43758.5453); }
void vertex() {
	int k = int(floor(UV.x + .001)) / 2; kd = k; float s = length(MODEL_MATRIX[1].xyz); vec3 o = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz; float id = hs(floor(o.xz * 7.0) + floor(o.y * 7.0) * .31); vec2 W = gust(o.xz, TIME).xz; if (under_sea > .5) W = vec2(sin(TIME * .7 + o.x * .3), cos(TIME * .6 + o.z * .3)) * .7; float Wl = length(W), fr = 1.25 + id * 1.1, os = sin(TIME * fr + id * 37.0) * .62 + sin(TIME * fr * 2.27 + id * 91.0) * .26 + sin(TIME * fr * .41 + id * 13.0) * .34; vec3 R = INV_VIEW_MATRIX[0].xyz, U = INV_VIEW_MATRIX[1].xyz, B = INV_VIEW_MATRIX[2].xyz; hh = 1.0; vec3 ctr = o; vc = COLOR.rgb * 1.275; ao0 = COLOR.a;
	// what hangs between the eye and him draws aside
	float gone = 0.0; if (!IN_SHADOW_PASS) { vec3 a = cam_at, b = hero + vec3(0.0, 1.0, 0.0), ab = b - a; float t = clamp(dot(o - a, ab) / dot(ab, ab), 0.0, 1.0); float w = distance(o, a + ab * t); gone = (1.0 - smoothstep(1.0, 1.9, w)) * step(t, .90); gone = max(gone, 1.0 - smoothstep(2.6, 5.8, distance(o, a))); gone = smoothstep(id * .4, id * .4 + .6, gone); }
	if (k == 0 || k == 3) { float a0 = hs(VERTEX.xz * 9.0 + VERTEX.y) * 6.283 + (sin(TIME * (1.9 + id * 1.7) + id * 50.0) * .045 + sin(TIME * (4.3 + id * 2.0) + id * 70.0) * .018) * min(1.6, Wl * 1.6), a = cos(a0), b = sin(a0); vec2 e = UV2 * s * (1.0 - gone); e = vec2(a * e.x - b * e.y, b * e.x + a * e.y); o += R * e.x + U * e.y; float tr = sin(TIME * .83 + ctr.x * .072 + ctr.z * .092) * .30 + sin(TIME * 1.37 + ctr.x * .113 - ctr.z * .085) * .16; o.xz += W * (.13 * (.70 + tr) + .058 * os); o.y += Wl * (.03 * os - .02); o += stirred(ctr) + bowed(MODEL_MATRIX[3].xyz, ctr) + trembling(MODEL_MATRIX[3].xyz, ctr); if (IN_SHADOW_PASS) o -= B * length(UV2) * s * .7; }
	else if (k == 1) { hh = COLOR.a; vec3 r = normalize(vec3(R.x, 0.0, R.z)); o += r * UV2.x * s * (1.0 - gone); o.y += UV2.y * s * (1.0 - gone); float t = hh * hh; o.xz += W * (.62 + .46 * os) * UV2.y * s * .4 * t; o += shoved(ctr) * t; vec3 pr = pressed(ctr); o.xz += pr.xy * pr.z * .5 * t * min(s, 1.6); o.y -= pr.z * .28 * t * min(s, 1.6); ao0 = 1.0; }
	else { float a = COLOR.a; o.xz += W * a * (.19 + .16 * os); o.y += Wl * a * (.08 * os - .07); o += shoved(ctr) * (.25 + a) * 1.2; vec3 pr = pressed(ctr); o.xz += pr.xy * pr.z * .45 * a; o.y -= pr.z * .22 * a; ao0 = 1.0; }
	hide = k == 2 ? gone : 0.0;
	if (k == 3) { int p = int(INSTANCE_CUSTOM.x * 16.0 + .1); vc = mix(LO[p], HI[p], COLOR.r * 1.275) * mix(.90, 1.10, INSTANCE_CUSTOM.y); }
	wn = normalize(mat3(MODEL_MATRIX) * NORMAL); wp = o; VERTEX = (inverse(MODEL_MATRIX) * vec4(o, 1.0)).xyz; UV.x -= float(k * 2);
}
void fragment() {
	vec4 q = texture(leaf, UV); if (q.a < .42 || ign(FRAGCOORD.xy) < hide * 1.02) discard; vec3 c, s = q.rgb; float ao = 1.0;
	if (kd == 0 || kd == 3) { c = lin(min(pow(s, vec3(.4545)) * vc * 1.06, vec3(1.25))); ao = mix(.50, 1.0, ao0); }
	else if (kd == 1) { if (UV.y > .5 && UV.y < .75 && UV.x > .75) { vec3 z = pow(s, vec3(.4545)); float sa = max(z.r, max(z.g, z.b)) - min(z.r, min(z.g, z.b)); c = lin(mix(z * vc, z, smoothstep(.16, .30, sa))); } else c = s * vc * vc; c *= mix(.52, .92, smoothstep(.0, .62, hh)); ao = mix(.45, 1.0, hh); }
	else c = s * vc * vc;
	vec3 N = normalize(wn); c = drained(c, wp); c *= 1.0 - wet * .22; float cl = clouds(wp); matter(.75, kd == 2 ? .85 : 1.0, .7, 0.0); l_tc = mix(vec3(.80, 1.0, .22), vec3(1.0, .74, .42), smoothstep(-.05, .25, c.r - c.g)); NORMAL = normalize((VIEW_MATRIX * vec4(N, 0.0)).xyz); ALBEDO = c * mix(1.0, cl, 1.0 - mood.z); EMISSION = c * around(N, ao, .75) + c * fill_c * .2 * ao + c * amb_u * vec3(.52, .66, .34) * (1.0 - .8 * smoothstep(-.6, .7, N.y)) * (.55 + .45 * ao); /* light sent up by the grass, and through the leaves */ ROUGHNESS = 1.0; FOG = air(wp);
}

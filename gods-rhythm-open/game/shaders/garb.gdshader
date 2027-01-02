shader_type spatial; render_mode ambient_light_disabled, cull_disabled;
// what Asa wears (tools/dress.py). COLOR.r: cloth 1, leather and metal 0; COLOR.a: 1 what the picture shows, .5 his skin in the open collar, .25 cords and braid in the colour of the corner
#include "lit.gdshaderinc"
#include "sun.gdshaderinc"
#include "gale.gdshaderinc"
uniform sampler2D tex : source_color, filter_linear_mipmap_anisotropic; uniform sampler2D nrm : filter_linear_mipmap_anisotropic; uniform float flash = 0.0; uniform float grey = 0.0; uniform vec3 glow : source_color = vec3(0.0); uniform float ghost = 0.0;
varying vec3 wp; varying vec3 op;
void vertex() { op = VERTEX; if (gale_.w > .01 && COLOR.r > .5) { mat3 M = mat3(MODEL_MATRIX); VERTEX += inverse(M) * gale_cloth((MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz, normalize(M * NORMAL), 1.0); } wp = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz; }
void fragment() {
	if (ghost > .01 && ign(FRAGCOORD.xy) < ghost) discard;
	float D = distance(wp, cam_at), K = COLOR.a, cl = 0.0, ro = .8, me = 0.0, thin = 0.0; vec3 V = normalize(cam_at - wp), c, n = normalize(NORMAL); if (!FRONT_FACING) n = -n;
	if (K > .9) {
		c = texture(tex, UV).rgb; vec4 q = texture(nrm, UV); cl = COLOR.r; vec2 b = (q.rg * 2.0 - 1.0) * mix(1.25, 1.5, cl) * smoothstep(40.0, 9.0, D); ro = q.b; me = smoothstep(.20, .75, q.a) * (1.0 - cl); float sf = cl * 0.0;
		vec3 p1 = dFdx(VERTEX), p2 = dFdy(VERTEX); vec2 u1 = dFdx(UV), u2 = dFdy(UV); vec3 x1 = cross(p2, n), x2 = cross(n, p1), T = x1 * u1.x + x2 * u2.x, B = x1 * u1.y + x2 * u2.y; float sg = sign(dot(cross(p1, p2), n)); T *= sg; B *= sg; float im = inversesqrt(max(max(dot(T, T), dot(B, B)), 1e-20)); n = normalize(n * sqrt(max(.05, 1.0 - min(dot(b, b), .9))) + T * im * b.x - B * im * b.y);
	} else if (K > .4) { c = lin(COLOR.rgb); ro = .58; thin = .34; if (!FRONT_FACING) discard; }
	else { c = lin(COLOR.rgb); float s = .5 + .5 * sin(UV.x * 620.0 + dot(op, vec3(900.0, 300.0, 700.0))); c *= mix(.62, 1.15, s); me = 0.0; ro = .55; }
	if (gale_.w > .01 && cl > .5) n = normalize((VIEW_MATRIX * vec4(gale_normal(wp, normalize((INV_VIEW_MATRIX * vec4(n, 0.0)).xyz), cl), 0.0)).xyz);
	float l = lum(c); c = mix(c, vec3(l) * vec3(.84, .90, 1.04), grey); vec3 N = normalize((INV_VIEW_MATRIX * vec4(n, 0.0)).xyz), R = reflect(-V, N); float nv = max(0.0, dot(N, V)), fr = pow(1.0 - nv, 5.0), ao = mix(.58, 1.0, smoothstep(-.8, .5, N.y)) * (FRONT_FACING ? 1.0 : .45), wt = wet * smoothstep(-.6, .5, N.y); c *= 1.0 - .30 * wt; ro = mix(ro, .30, wt * (1.0 - cl) * .8);
	matter(.40, thin, mix(max(.26, ro), .92, cl), mix(mix(.55, 3.4, me), .25, cl)); if (thin > 0.0) l_tc = vec3(1.0, .30, .16); NORMAL = normalize((VIEW_MATRIX * vec4(N, 0.0)).xyz);
	float e = smoothstep(.45, 1.0, 1.0 - nv); vec3 env = skyenv(R, 1.0 + ro * 4.0), k = c * around(N, ao, .38) * (1.0 - .7 * me) + c * fill_c * (.35 + .40 * nv) * (1.0 - .5 * me) + (min(sun_c, vec3(1.6)) * .22 + amb_u * .7) * e * e * (.16 + c * 1.5) * smoothstep(-.35, .5, N.y + .25) * mix(.7, 1.0, cl);
	k += env * mix(vec3(.04), c * 1.35, me) * mix(1.0, .5, ro) * ao * (1.0 - cl * .9) + env * fr * .30 * (1.0 - ro) * (1.0 - cl); k += vec3(1.0, .35, .25) * flash * .9 + glow * (e * 1.6 + .10);
	ALBEDO = drained(c * mix(1.0, .35, me), wp) * mix(1.0, clouds(wp), 1.0 - mood.z); EMISSION = k; ROUGHNESS = 1.0; FOG = air(wp);
}

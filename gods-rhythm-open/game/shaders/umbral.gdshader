shader_type spatial; render_mode ambient_light_disabled, cull_disabled;
// the Umbralith: black scales, fire in the cracks between them, one bare place at the root of his throat. COLOR: r = that place, g = skin of the wings
#include "lit.gdshaderinc"
#include "sun.gdshaderinc"
uniform sampler2D tex : source_color, filter_linear_mipmap_anisotropic; uniform sampler2D nrm : filter_linear_mipmap_anisotropic; uniform sampler2D grain : filter_linear_mipmap, repeat_enable; uniform float ember = .6; uniform float throat = 0.0; uniform float healed = 0.0; uniform float flash = 0.0; uniform float veil = 0.0;
varying vec3 wp; varying vec3 op; varying vec2 mk;
void vertex() { op = VERTEX; mk = COLOR.rg; wp = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz; }
void fragment() {
	if (veil > .001 && ign(FRAGCOORD.xy) < veil) discard;
	float D = distance(wp, cam_at); vec3 V = normalize(cam_at - wp), c = texture(tex, UV).rgb, n = normalize(NORMAL); vec4 q = texture(nrm, UV); vec2 b = (q.rg * 2.0 - 1.0) * 1.35 * smoothstep(120.0, 30.0, D); float ro = q.b, L = lum(c);
	if (!FRONT_FACING) n = -n;
	float wing = mk.y * (1.0 - smoothstep(.10, .22, abs(L - .02) * 0.0)), red = smoothstep(.0, .07, c.r - max(c.g, c.b) * 1.5), fire = red * smoothstep(.16, .42, c.r), sk = mk.y * red * (1.0 - fire);
	vec3 p1 = dFdx(VERTEX), p2 = dFdy(VERTEX); vec2 u1 = dFdx(UV), u2 = dFdy(UV); vec3 x1 = cross(p2, n), x2 = cross(n, p1), T = x1 * u1.x + x2 * u2.x, B = x1 * u1.y + x2 * u2.y; float sg = sign(dot(cross(p1, p2), n)); T *= sg; B *= sg; float im = inversesqrt(max(max(dot(T, T), dot(B, B)), 1e-20)); n = normalize(n * sqrt(max(.05, 1.0 - min(dot(b, b), .9))) + T * im * b.x - B * im * b.y);
	c *= 1.25; vec3 gold = mix(vec3(.16, .12, .07), vec3(.95, .70, .34), smoothstep(.01, .22, L)) * (.25 + 1.6 * L) + vec3(.05, .035, .015); c = mix(c, gold, healed * (1.0 - sk)); c = mix(c, vec3(.55, .30, .12) * (.4 + 2.0 * L), healed * sk);
	vec3 N = normalize((INV_VIEW_MATRIX * vec4(n, 0.0)).xyz), R = reflect(-V, N); float nv = max(0.0, dot(N, V)), fr = pow(1.0 - nv, 5.0), ao = mix(.50, 1.0, smoothstep(-.9, .5, N.y)) * mix(.66, 1.05, smoothstep(.01, .16, L)), wt = wet * smoothstep(-.2, .7, N.y); c *= mix(1.0, .62, wt); ro = mix(ro, .22, wt * .8);
	matter(.45, 0.0, max(.24, ro * .8), .9); l_thin = .55 * sk; l_tc = mix(vec3(1.0, .16, .08), vec3(1.0, .7, .3), healed); NORMAL = normalize((VIEW_MATRIX * vec4(N, 0.0)).xyz); if (!FRONT_FACING) NORMAL = NORMAL;
	vec3 env = skyenv(R, 1.0 + ro * 4.0), k = c * around(N, ao, .3) + c * fill_c * (.45 + .4 * nv) + env * vec3(.045) * (1.0 - ro) * ao + env * fr * .5 * (1.0 - ro * .6) + (min(sun_c, vec3(1.6)) * .2 + amb_u * .7) * smoothstep(.55, 1.0, 1.0 - nv) * (.10 + c) * smoothstep(-.2, .7, N.y);
	float pu = .62 + .38 * sin(TIME * 2.1 - op.y * 9.0 + op.z * 7.0) + .25 * (texture(grain, op.zy * 2.0 + TIME * .03).r - .5); vec3 hot = mix(vec3(2.6, .42, .07), vec3(2.3, 1.45, .45), healed); k += hot * fire * ember * pu;
	float th = smoothstep(.02, .75, mk.x), ve = smoothstep(.42, .60, texture(grain, op.xy * 7.0 + vec2(0.0, TIME * .12)).r); k += (vec3(2.5, .95, .16) * th * th * (.16 + .5 * smoothstep(.02, .30, L) + 1.1 * ve * ve) + vec3(1.9, .45, .06) * smoothstep(.0, .5, mk.x) * .18) * throat * (.85 + .15 * sin(TIME * 23.0)); k += vec3(1.0, .5, .3) * flash * (.3 + fr);
	ALBEDO = drained(c, wp); EMISSION = k; ROUGHNESS = 1.0; FOG = air(wp);
}

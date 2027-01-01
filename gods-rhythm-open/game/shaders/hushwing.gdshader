shader_type spatial; render_mode ambient_light_disabled, cull_disabled;
// a great bird whose wings bend in two places, the tips late. healed: from slate to white
#include "lit.gdshaderinc"
#include "sun.gdshaderinc"
uniform sampler2D tex : source_color, filter_linear_mipmap_anisotropic; uniform sampler2D nrm : filter_linear_mipmap; uniform float beat = 0.0; uniform float amp = 1.0; uniform float sweep = 0.0; uniform float flash = 0.0; uniform float healed = 0.0; uniform float rage = .25; uniform float ghost = 0.0; varying vec3 wp;
void vertex() { // x across the wings, z ahead
	vec3 v = VERTEX, n = NORMAL; float s = sign(v.x), x = abs(v.x), b1 = .17, b2 = .72, a1 = sin(beat) * .50 * amp + .10 - sweep * .25, a2 = sin(beat - 1.0) * .55 * amp - .06 - .10 * amp; vec2 p = vec2(x, v.y); float a = 0.0;
	if (x > b1) { float l = min(x, b2) - b1; a = a1 * smoothstep(0.0, .14, l); p = vec2(b1, v.y * .0) + vec2(cos(a), sin(a)) * l + vec2(-sin(a), cos(a)) * v.y; if (x > b2) { float m = x - b2, c = a + a2 * smoothstep(0.0, .22, m); p += vec2(cos(c), sin(c)) * m - vec2(-sin(a), cos(a)) * v.y + vec2(-sin(c), cos(c)) * v.y; a = c; } }
	v.x = p.x * s; v.y = p.y; n.xy = vec2(n.x * cos(a) - n.y * s * sin(a), n.y * cos(a) + n.x * s * sin(a)); v.z -= sweep * max(0.0, x - b1) * .75; v.x *= 1.0 - sweep * .28 * smoothstep(b1, 1.0, x); v.y += smoothstep(-.25, -.9, v.z) * sin(beat - 1.6) * .05 * amp; VERTEX = v; NORMAL = n; wp = (MODEL_MATRIX * vec4(v, 1.0)).xyz;
}
void fragment() {
	if (ghost > .01 && ign(FRAGCOORD.xy) < ghost) discard;
	vec3 V = normalize(cam_at - wp), c = texture(tex, UV).rgb, n = normalize(NORMAL); vec4 q = texture(nrm, UV); if (!FRONT_FACING) n = -n; vec2 b = (q.rg * 2.0 - 1.0) * 1.3; float ro = q.b, l = lum(c), vio = smoothstep(.02, .12, c.b - c.g * 1.15) * smoothstep(.10, .35, c.b);
	vec3 p1 = dFdx(VERTEX), p2 = dFdy(VERTEX); vec2 u1 = dFdx(UV), u2 = dFdy(UV); vec3 x1 = cross(p2, n), x2 = cross(n, p1), T = x1 * u1.x + x2 * u2.x, B = x1 * u1.y + x2 * u2.y; float sg = sign(dot(cross(p1, p2), n)); T *= sg; B *= sg; float im = inversesqrt(max(max(dot(T, T), dot(B, B)), 1e-20)); n = normalize(n * sqrt(max(.05, 1.0 - min(dot(b, b), .9))) + T * im * b.x - B * im * b.y);
	c = mix(c * 1.35, mix(vec3(.50, .56, .66), vec3(1.0, .97, .90), smoothstep(.004, .07, l)), healed); vec3 N = normalize((INV_VIEW_MATRIX * vec4(n, 0.0)).xyz), R = reflect(-V, N); float nv = max(0.0, dot(N, V)), fr = pow(1.0 - nv, 5.0), ao = mix(.60, 1.0, smoothstep(-.8, .5, N.y));
	matter(.45, .25, max(.30, ro * .8), .8); l_tc = mix(vec3(.5, .4, .9), vec3(1.0, .9, .7), healed); NORMAL = normalize((VIEW_MATRIX * vec4(N, 0.0)).xyz); vec3 env = skyenv(R, 1.0 + ro * 4.0), k = c * around(N, ao, .35) + c * fill_c * (.4 + .4 * nv) + env * vec3(.05) * (1.0 - ro) * ao + env * fr * .4 + (min(sun_c, vec3(1.6)) * .2 + amb_u * .7) * smoothstep(.5, 1.0, 1.0 - nv) * (.14 + c) * smoothstep(-.3, .6, N.y);
	k += vec3(.75, .30, 1.6) * vio * rage * 3.0 * (1.0 - healed) + vec3(1.0, .5, .3) * flash * .8; ALBEDO = drained(c, wp) * clouds(wp); EMISSION = k; ROUGHNESS = 1.0; FOG = air(wp);
}

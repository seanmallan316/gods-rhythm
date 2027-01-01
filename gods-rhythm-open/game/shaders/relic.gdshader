shader_type spatial; render_mode ambient_light_disabled, cull_disabled;
// old things with real relief (tools/relics.py). COLOR.a: 1 what the picture shows, .8 leather, .6 gold, .5 the clear stone, .4 cut gem, .2 dark wood, 0 ivory
#include "lit.gdshaderinc"
#include "sun.gdshaderinc"
uniform sampler2D tex : source_color, filter_linear_mipmap_anisotropic, repeat_enable; uniform sampler2D nrm : filter_linear_mipmap, repeat_enable; uniform vec3 hue : source_color = vec3(1.0); uniform float lit = 0.0; uniform float deep = 1.0; uniform float grow = 1.0; uniform float heat = 0.0; uniform float still = 0.0; uniform float own = 0.0;
varying vec3 wp; varying vec3 op;
float h3(vec3 p) { p = fract(p * vec3(.1031, .1030, .0973)); p += dot(p, p.yxz + 33.33); return fract((p.x + p.y) * p.z); }
float n3(vec3 p) { vec3 i = floor(p), f = fract(p); f = f * f * (3.0 - 2.0 * f); return mix(mix(mix(h3(i), h3(i + vec3(1, 0, 0)), f.x), mix(h3(i + vec3(0, 1, 0)), h3(i + vec3(1, 1, 0)), f.x), f.y), mix(mix(h3(i + vec3(0, 0, 1)), h3(i + vec3(1, 0, 1)), f.x), mix(h3(i + vec3(0, 1, 1)), h3(i + vec3(1, 1, 1)), f.x), f.y), f.z); }
void vertex() { wp = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz; op = VERTEX; }
void fragment() {
	float K = COLOR.a, D = distance(wp, cam_at); vec3 V = normalize(cam_at - wp), c, n = normalize(NORMAL); float ro = .7, me = 0.0, glow = 0.0; bool stone = K > .45 && K < .55, pic = K > .9 || stone; if (own < .5 && hue.r + hue.g + hue.b < 2.9 && K > .5) pic = true;
	if (pic && !stone && !FRONT_FACING) discard;
	if (pic) {
		c = texture(tex, UV).rgb; if (own < .5 && hue.r + hue.g + hue.b < 2.9 && !stone && (K < .9 || lum(c) > .36) && (length(op.xy) < .37 || op.y > .30 && length(op) > .98 || K < .9 || abs(op.z) > .34)) stone = true; vec4 q = texture(nrm, UV); vec2 b = (q.rg * 2.0 - 1.0) * deep * smoothstep(40.0, 8.0, D); ro = q.b; me = smoothstep(.15, .75, q.a);
		vec3 p1 = dFdx(VERTEX), p2 = dFdy(VERTEX); vec2 u1 = dFdx(UV), u2 = dFdy(UV); vec3 x1 = cross(p2, n), x2 = cross(n, p1), T = x1 * u1.x + x2 * u2.x, B = x1 * u1.y + x2 * u2.y; float im = inversesqrt(max(max(dot(T, T), dot(B, B)), 1e-20)); n = normalize(n * sqrt(max(.05, 1.0 - min(dot(b, b), .9))) + T * im * b.x - B * im * b.y);
	} else {
		c = COLOR.rgb; c *= c; if (K > .7) { if (UV.x * .1 > grow * 2.4) discard; float r = n3(op * 420.0) * .5 + n3(op * 150.0) * .5, s = min(UV.y, 1.0 - UV.y); c *= mix(.55, 1.5, r); c = mix(c, vec3(.55, .42, .24), smoothstep(.05, .0, abs(s - .30)) * step(.45, fract(UV.x * 11.0)) * .7); n = relief(VERTEX, n, r * .0008, 1.0); ro = .62; }
		else if (K > .5) { float r = n3(op * 260.0); c *= mix(.72, 1.2, r); ro = .28 + .2 * r; me = .86; } else if (K > .3) { ro = .10; glow = .35; }
		else if (K > .1) { float r = n3(vec3(op.x * 9.0, op.yz * 120.0)) * .6 + n3(vec3(op.x * 30.0, op.yz * 380.0)) * .4; float g = n3(op * vec3(5.0, 9.0, 9.0) + 3.0); c = mix(c, vec3(dot(c, vec3(.33))) * vec3(.92, 1.0, .98), .55) * mix(.24, .80, r) * mix(.55, 1.15, g); n = relief(VERTEX, n, r * .0016, 1.0); ro = .84; }
		else { float r = n3(vec3(op.x * 240.0, op.y * 90.0, op.z * 40.0)); c *= mix(.86, 1.04, r); c *= mix(vec3(.80, .66, .46), vec3(1.0), smoothstep(-.02, .006, op.z + .045)); ro = .24; }
	}
	vec3 N = normalize((INV_VIEW_MATRIX * vec4(n, 0.0)).xyz); if (dot(N, V) < -.2) N = -N; vec3 R = reflect(-V, N); float nv = max(0.0, dot(N, V)), fr = pow(1.0 - nv, 5.0), ao = mix(.62, 1.0, smoothstep(-.9, .5, N.y));
	matter(.35, 0.0, max(.12, ro), mix(.5, 3.0, me)); NORMAL = normalize((VIEW_MATRIX * vec4(N, 0.0)).xyz); vec3 env = skyenv(R, 1.0 + ro * 4.5), k0 = c * around(N, ao, .3) * (1.0 - .82 * me) + c * fill_c * (.35 + .4 * nv) * (1.0 - .6 * me);
	k0 += env * mix(vec3(.04), c * 1.25, me) * mix(1.0, .55, ro) * ao * (.35 + .65 * smoothstep(-.5, .6, R.y)) + env * fr * .35 * (1.0 - ro);
	if (stone) { float in_ = n3(op * 9.0 + refract(-V, N, .7) * 2.0); vec3 h = mix(vec3(1.0), hue, .96), h2 = h * h; float vein = smoothstep(.30, .85, dot(c, vec3(.33))); c = mix(h2 * .06, h * .55, vein); k0 = c * around(N, ao, .6) * .55 + env * (.05 + fr * .7) * mix(h, vec3(1.0), fr) + h2 * h * (.06 + .55 * in_ * in_) * (.25 + lit * 1.5) + h2 * lit * pow(nv, 4.0) * .35; l_thin = .8; l_tc = h; l_ro = .10; l_sp = 4.0; }
	else if (glow > 0.0) { k0 += c * (env * .8 + .25) + vec3(.6) * pow(max(0.0, n3(op * 900.0 + V * 9.0) - .6) * 2.5, 2.0) * .4; l_ro = .10; l_sp = 4.0; }
	k0 += hue * heat * (.25 + fr * 1.4); ALBEDO = drained(c * mix(.85, .32, me), wp); EMISSION = k0; ROUGHNESS = 1.0; FOG = air(wp);
}

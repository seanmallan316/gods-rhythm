shader_type spatial; render_mode ambient_light_disabled, cull_back;
// things that were sculpted whole (tools/sculpt.py): what the picture shows, with its relief, roughness and metal; close by the grain of the stuff itself comes in on top
#include "lit.gdshaderinc"
#include "sun.gdshaderinc"
uniform sampler2D tex : source_color, filter_linear_mipmap_anisotropic; uniform sampler2D nrm : filter_linear_mipmap_anisotropic; uniform float slim = 0.0; uniform float lamp = 0.0; uniform float fine = 1.0; uniform float tint = 0.0; uniform float hue = 0.0; uniform sampler2D grain : filter_linear_mipmap, repeat_enable;
varying vec3 wp; varying vec3 op; varying vec3 on; varying vec4 tn; varying vec3 lp;
uniform vec4 pane = vec4(0.0); // where the glass of his front windows is: x y from, x y to
void vertex() { lp = VERTEX; tn = tint > .5 ? vec4(COLOR.rgb, 1.0) : vec4(INSTANCE_CUSTOM.g, fract(INSTANCE_CUSTOM.g * 7.31), 0.0, hue * step(.5, INSTANCE_CUSTOM.a)); wp = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz; op = VERTEX * length(MODEL_MATRIX[0].xyz); on = NORMAL; }
void fragment() {
	float D = distance(wp, cam_at); vec3 V = normalize(cam_at - wp);
	if (slim > .5 && !IN_SHADOW_PASS) { vec3 a = cam_at, b = hero + vec3(0.0, 1.1, 0.0), u = b - a; float k = dot(wp - a, u) / dot(u, u); if (k > 0.0 && k < .93) { float d = length(wp - a - u * k); if (smoothstep(.15, .75, d) * .9 + .1 < ign(FRAGCOORD.xy)) discard; } }
	vec3 c = texture(tex, UV).rgb, n = normalize(NORMAL); vec4 q = texture(nrm, UV); vec2 b = (q.rg * 2.0 - 1.0) * 1.25 * smoothstep(70.0, 14.0, D); float ro = q.b, me = smoothstep(.25, .8, q.a), L = lum(c);
	float mx_ = max(c.r, max(c.g, c.b)), gl_ = pane.z > pane.x && lp.z > 1.3 ? step(pane.x, lp.x) * step(lp.x, pane.z) * step(pane.y, lp.y) * step(lp.y, pane.w) * (1.0 - smoothstep(.035, .055, L)) * (1.0 - step(.35, (mx_ - min(c.r, min(c.g, c.b))) / max(mx_, .001))) : 0.0; // dark glass: behind it a lamp burns in the evening
	if (tint > .5) { float gr = smoothstep(.0, .045, c.g - max(c.r, c.b * 1.35)); c = mix(vec3(L) * 2.6 * tn.rgb * tn.rgb, c, .30 + .45 * gr * step(tn.b, tn.g)); } else if (tn.w > .5) { c *= mix(.84, 1.14, tn.y); c = mix(vec3(L), c, mix(.86, 1.12, tn.x)) * mix(vec3(1.05, 1.0, .93), vec3(.95, 1.0, 1.06), tn.x); }
	vec3 p1 = dFdx(VERTEX), p2 = dFdy(VERTEX); vec2 u1 = dFdx(UV), u2 = dFdy(UV); vec3 x1 = cross(p2, n), x2 = cross(n, p1), T = x1 * u1.x + x2 * u2.x, B = x1 * u1.y + x2 * u2.y; float sg = sign(dot(cross(p1, p2), n)); T *= sg; B *= sg; float im = inversesqrt(max(max(dot(T, T), dot(B, B)), 1e-20)); n = normalize(n * sqrt(max(.05, 1.0 - min(dot(b, b), .9))) + T * im * b.x - B * im * b.y);
	c = mix(c, c * .62 / max(L, .01), smoothstep(.55, .9, L)); L = min(L, .7); // nothing that is only lit by the day is whiter than snow in it
	float nk = smoothstep(9.0, 2.0, D) * fine; if (nk > .01) { // grain: wood is drawn out along itself, stone is pitted, moss is tufted
		vec3 w = abs(on); w = w * w * w; w /= w.x + w.y + w.z; float mo = smoothstep(.0, .05, c.g - max(c.r, c.b * 1.3)), wd = smoothstep(.02, .10, c.r - c.b) * (1.0 - mo) * (1.0 - me); vec2 s = mix(vec2(1.0), vec2(1.0, .22), wd);
		vec3 g = texture(grain, op.zy * s * 1.9).rgb * w.x + texture(grain, op.xz * s.yx * 1.9).rgb * w.y + texture(grain, op.xy * s * 1.9).rgb * w.z; vec3 g2 = texture(grain, op.zy * s * 7.3).rgb * w.x + texture(grain, op.xz * s.yx * 7.3).rgb * w.y + texture(grain, op.xy * s * 7.3).rgb * w.z; float h = g.r * .55 + g2.g * .45;
		c *= mix(1.0, .66 + .68 * h, nk * .8); n = relief(VERTEX, n, h * mix(.006, .010, mo), nk); ro = clamp(ro + (h - .5) * .25 * nk, .15, 1.0); }
	// snow lies on what stands in the cold land, where the ground about it is white too (as tools/world_gen.py)
	vec3 N0 = normalize((INV_VIEW_MATRIX * vec4(n, 0.0)).xyz); float line = mix(1000.0, mix(150.0, 20.0, smoothstep(-640.0, -960.0, wp.z)), smoothstep(-420.0, -640.0, wp.z)), sn = smoothstep(-10.0, 22.0, wp.y - line) * smoothstep(.30, .72, N0.y + (texture(grain, wp.xz * .35).r - .5) * .7) * (1.0 - step(.5, mood.z)) * (1.0 - step(1800.0, wp.x) * step(wp.z, -1400.0)); c = mix(c, vec3(.56, .64, .78), sn * .95); ro = mix(ro, .75, sn); me *= 1.0 - sn; L = mix(L, .8, sn);
	float am = lamp * smoothstep(.16, .40, c.r - c.b) * smoothstep(.18, .42, c.r) * smoothstep(.35, .55, c.g / max(c.r, .01)) * (1.0 - me) * step(.55 * op.y, op.y) ; // amber glass
	vec3 N = normalize((INV_VIEW_MATRIX * vec4(n, 0.0)).xyz); vec3 R = reflect(-V, N); float nv = max(0.0, dot(N, V)), fr = pow(1.0 - nv, 5.0), ao = mix(.60, 1.0, smoothstep(-.9, .5, N.y)) * mix(.72, 1.05, smoothstep(.02, .22, L));
	float wt = wet * smoothstep(-.2, .7, N.y); c *= mix(1.0, .62, wt); ro = mix(ro, .22, wt * .8);
	matter(.35, 0.0, max(.14, ro), mix(.55, 3.0, me)); NORMAL = normalize((VIEW_MATRIX * vec4(N, 0.0)).xyz); vec3 env = skyenv(R, 1.0 + ro * 4.5), k0 = c * around(N, ao, .3) * (1.0 - .75 * me) + c * fill_c * (.35 + .4 * nv) * (1.0 - .6 * me);
	k0 += env * mix(vec3(.035), c * 1.2, me) * mix(1.0, .45, ro) * ao * (.35 + .65 * smoothstep(-.5, .6, R.y)) + env * fr * .30 * (1.0 - ro);
	k0 += vec3(1.0, .56, .16) * am * mix(.12, 2.6, night) * (.9 + .1 * sin(TIME * 7.0 + wp.x * 3.0) * sin(TIME * 4.3 + wp.z));
	k0 += vec3(1.0, .54, .18) * gl_ * 1.5 * night * (.92 + .08 * sin(TIME * 3.1 + wp.x));
	ALBEDO = drained(c * mix(.95, .34, me), wp); EMISSION = k0; ROUGHNESS = 1.0; FOG = air(wp);
}

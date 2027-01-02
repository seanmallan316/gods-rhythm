shader_type spatial; render_mode ambient_light_disabled, cull_disabled;
// the Moralith, a dragon of the sea: wet blue scales with gold rims, ivory belly, fins that light comes through, pale spots that glow like things of the deep. COLOR: r flesh of the mouth (the deeper the more), g skin of a fin, b ribs, a how far a fin may sway. UV2: way along him, height over the back (units of the model)
#include "lit.gdshaderinc"
#include "sun.gdshaderinc"
uniform sampler2D tex : source_color, filter_linear_mipmap_anisotropic; uniform sampler2D nrm : filter_linear_mipmap_anisotropic; uniform sampler2D grain : filter_linear_mipmap, repeat_enable;
uniform float head = 0.0; uniform float texel = 0.5; uniform float glow_ = 0.0; uniform float ember = .8; uniform float flash = 0.0; uniform float eyes = 1.0; uniform float lid = 0.0; uniform vec3 eye_l = vec3(99.0); uniform vec3 eye_r = vec3(99.0); uniform float eye_w = .014;
uniform vec4 body_ = vec4(0.0); // breath, how fast the water streams past him, its clock, how wet he is
uniform vec4 side_[18]; // at 18 places along him: which way is sideways there, and how far the fins lean over (they drag behind the sweep of the body)
uniform float long_ = 5.0; uniform float sea_y = -9999.0;
varying vec4 mk; varying vec3 wp; varying vec3 op;
void vertex() {
	vec3 v = VERTEX; float a = COLOR.a, u = clamp(UV2.x / long_, 0.0, 1.0) * 17.0, k = floor(min(u, 16.0)); vec4 s = mix(side_[int(k)], side_[int(k) + 1], u - k);
	float w = sin(UV2.x * 15.0 - body_.z * 3.1 + UV2.y * 14.0) * .6 + sin(UV2.x * 27.0 - body_.z * 4.7 - UV2.y * 9.0) * .4; v += s.xyz * (s.w * a * a * .11 + w * a * COLOR.g * (.006 + .016 * body_.y)); // the sail leans, its skin ripples from front to back
	v += NORMAL * COLOR.b * (body_.x * .0055);
	VERTEX = v; op = v; mk = COLOR; wp = (MODEL_MATRIX * vec4(v, 1.0)).xyz;
}
void fragment() {
	if (head < .5 && !FRONT_FACING && mk.g < .3) discard;
	float D = distance(wp, cam_at); vec3 V = normalize(cam_at - wp), c = texture(tex, UV).rgb, n = normalize(NORMAL); vec4 q = texture(nrm, UV); vec2 b = (q.rg * 2.0 - 1.0) * mix(.62, 1.15, head) * smoothstep(150.0, 30.0, D); float ro = q.b, L = lum(c);
	// where the body bends the scales are pushed over one another, on the outside they part
	vec3 w1 = dFdx(op), w2 = dFdy(op); vec2 v1 = dFdx(UV), v2 = dFdy(UV); float st = clamp(sqrt(abs(v1.x * v2.y - v1.y * v2.x) / max(length(cross(w1, w2)), 1e-12)) / texel, .55, 1.8), nr = smoothstep(90.0, 30.0, D) * (1.0 - mk.g) * (1.0 - head); b *= mix(1.0, pow(st, 1.3), nr); c *= mix(1.0, mix(1.14, .78, smoothstep(.75, 1.5, st)), nr);
	if (!FRONT_FACING) n = -n;
	float tq = smoothstep(1.12, 1.9, c.g / (c.r + .02)) * smoothstep(.02, .10, c.g - c.r), fin = max(mk.g, tq * smoothstep(.10, .24, L)), spot = tq * smoothstep(.36, .62, L) * fin, sk = fin * tq, flesh = head * smoothstep(.02, .25, mk.r), gold = smoothstep(.05, .16, c.r - c.b) * smoothstep(.75, .45, c.b / (c.r + .01)) * (1.0 - flesh);
	vec3 p1 = dFdx(VERTEX), p2 = dFdy(VERTEX); vec2 u1 = dFdx(UV), u2 = dFdy(UV); vec3 x1 = cross(p2, n), x2 = cross(n, p1), T = x1 * u1.x + x2 * u2.x, B = x1 * u1.y + x2 * u2.y; float sg = sign(dot(cross(p1, p2), n)); T *= sg; B *= sg; float im = inversesqrt(max(max(dot(T, T), dot(B, B)), 1e-20)); n = normalize(n * sqrt(max(.05, 1.0 - min(dot(b, b), .9))) + T * im * b.x - B * im * b.y);
	c *= 1.18; c = mix(c, (L + .03) * vec3(1.55, .46, .42), flesh * smoothstep(1.15, .95, c.r / (c.g + .003))); ro = mix(ro, .26, flesh);
	vec3 N = normalize((INV_VIEW_MATRIX * vec4(n, 0.0)).xyz), R = reflect(-V, N); float nv = max(0.0, dot(N, V)), fr = pow(1.0 - nv, 5.0), ao = mix(.52, 1.0, smoothstep(-.9, .5, N.y)) * mix(.70, 1.05, smoothstep(.01, .16, L));
	float line = smoothstep(1.6, .0, wp.y - sea_y - .35 * sin(wp.x * .9 + TIME) * sin(wp.z * .8 - TIME * .7)) * (1.0 - head), wt = max(wet * smoothstep(-.2, .7, N.y), max(body_.w, line) * .62); // what has just been in the water is dark and shines
	ro = mix(ro * .74, ro, mk.g * .5); c *= mix(1.0, .68, wt); ro = mix(ro, .34, wt * .8); ro = mix(ro, .34, gold * .7);
	matter(.45, 0.0, max(.44, ro * .9), .55); l_thin = .62 * sk; l_tc = vec3(.16, 1.0, .86); NORMAL = normalize((VIEW_MATRIX * vec4(N, 0.0)).xyz);
	vec3 env = skyenv(R, 2.0 + ro * 4.0); env = mix(vec3(lum(env)), env, .8); float gl = lum(amb_u); vec3 al = around(N, ao, .3); vec3 k = c * al + c * fill_c * (.45 + .4 * nv) + env * mix(vec3(.065), c * .9, gold) * (1.0 - ro) * ao + env * fr * .32 * (1.0 - ro * .6) + (min(sun_c, vec3(1.6)) * .22 + gl * .30) * smoothstep(.55, 1.0, 1.0 - nv) * (.03 + c) * smoothstep(-.2, .7, N.y);
	float sw = .5 + .5 * sin(TIME * 1.0 - UV2.x * 3.2 + UV2.y * 9.0); k += vec3(.10, .95, .80) * (spot * (.20 + .80 * sw * sw) + sk * .05) * ember * (.35 + .65 * max(night, mood.y)); // the lights run along him from the head to the tail
	float deep = mk.r * head; k += vec3(.25, 1.5, 1.7) * deep * glow_ * (.55 + .45 * smoothstep(.3, .7, texture(grain, op.zy * 5.0 + vec2(0.0, TIME * .35)).r)) * (.12 + 1.5 * deep * deep); k += vec3(.3, .9, 1.0) * flash * flash * (.012 + .26 * pow(1.0 - nv, 4.0));
	if (head > .5) { vec3 e = op - (dot(op - eye_l, op - eye_l) < dot(op - eye_r, op - eye_r) ? eye_l : eye_r); float d = length(e) / eye_w, in_ = smoothstep(1.15, .85, d), low = smoothstep(-.15, .15, dot(e, normalize(side_[0].xyz + vec3(0.0, 99.0, 0.0))) / eye_w + 1.25 - 2.5 * lid), cy = smoothstep(1.2, 2.0, c.b / (c.r + .02)) * smoothstep(.10, .30, L);
		k += vec3(.30, 1.8, 2.0) * in_ * cy * eyes * (1.0 - low); k = mix(k, k * .25 + vec3(.012, .05, .07) * (.4 + gl), in_ * low * step(.01, lid)); }
	ALBEDO = drained(c, wp); EMISSION = k; ROUGHNESS = 1.0; FOG = air(wp);
}

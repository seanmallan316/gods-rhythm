shader_type spatial; render_mode unshaded, cull_disabled, depth_draw_never, blend_premul_alpha, shadows_disabled, fog_disabled;
// one ball of burning stuff. CUSTOM: age, number, size, has touched the ground
uniform sampler2D grain : filter_linear_mipmap, repeat_enable; varying vec4 cu; varying vec2 dir; varying float low_;
void vertex() {
	cu = INSTANCE_CUSTOM; vec3 c = MODEL_MATRIX[3].xyz, v = MODEL_MATRIX[0].xyz; float st = length(v), sz = length(MODEL_MATRIX[1].xyz); vec3 vc = (VIEW_MATRIX * vec4(c, 1.0)).xyz; vec2 d = (VIEW_MATRIX * vec4(v, 0.0)).xy; float l = length(d); d = l > .05 ? d / l : vec2(1.0, 0.0); float stretch = 1.0 + (st - 1.0) * l / max(st, .01) * 1.6; dir = d;
	float a = cu.y * 6.28 + cu.x * (cu.y - .5) * 3.0; vec2 p = VERTEX.xy; p = mat2(vec2(cos(a), sin(a)), vec2(-sin(a), cos(a))) * p * mix(1.0, .0, 0.0); vec2 q = d * dot(p, vec2(1.0, 0.0)) * stretch + vec2(-d.y, d.x) * p.y; UV = VERTEX.xy; low_ = q.y + .35; POSITION = PROJECTION_MATRIX * vec4(vc + vec3(q * sz, 0.0), 1.0);
}
void fragment() {
	vec2 u = UV; float r = length(u), a = cu.x; if (r > 1.0) discard; vec2 s = vec2(cu.y * 7.3, cu.y * 3.1);
	float n = texture(grain, u * .22 + s + vec2(TIME * .10, a * .30)).r * .62 + texture(grain, u * .55 - s + vec2(a * .5, -TIME * .22)).r * .38; n = clamp((n - .5) * 2.1 + .5, 0.0, 1.0);
	float body = (1.0 - r * r) * 1.25 + (n - .5) * mix(.55, 1.9, smoothstep(0.0, .6, a)) - smoothstep(.45, 1.0, a) * 1.05; float al = smoothstep(.10, .55, body) * mix(1.0, smoothstep(.0, .62, low_ + (n - .5) * .75), step(.5, cu.w)); if (al < .004) discard;
	float heat = clamp(body * mix(1.25, .62, smoothstep(.04, .55, a)) * (1.0 - smoothstep(.30, .88, a) * .95) + .10 * (1.0 - a), 0.0, 1.2); // hottest in the middle and while it is young
	vec3 c = mix(vec3(.030, .022, .020), vec3(.42, .040, .006), smoothstep(.02, .26, heat)); c = mix(c, vec3(1.25, .25, .025), smoothstep(.20, .50, heat)); c = mix(c, vec3(1.75, .66, .10), smoothstep(.46, .80, heat)); c = mix(c, vec3(2.3, 1.55, .62), smoothstep(.82, 1.12, heat) * (1.0 - smoothstep(.10, .34, a)));
	float op_ = mix(.62, .55, smoothstep(.35, .85, a)); float fade = smoothstep(0.0, .012, a) * (1.0 - smoothstep(.78, 1.0, a)); ALBEDO = c * al * fade * .74; ALPHA = al * fade * op_;
}

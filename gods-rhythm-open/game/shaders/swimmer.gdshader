shader_type spatial; render_mode ambient_light_disabled, cull_disabled;
// whatever swims: the body bends as a wave from head to tail. The Lumari carry the night sky in their skin, the Hushfins only cracks
#include "lit.gdshaderinc"
#include "sun.gdshaderinc"
uniform sampler2D tex : source_color, filter_linear_mipmap_anisotropic; uniform float beat = 0.0; uniform float amp = .08; uniform vec2 turn = vec2(0.0); uniform float side = 0.0; uniform float star = 1.0; uniform float glow = 1.0; uniform float flash = 0.0; uniform float freed = 0.0; uniform float half_len = .95; uniform float calm = 0.0; uniform float ghost = 0.0; varying vec3 wp; varying vec3 op; varying float along; varying vec3 on;
void vertex() {
	float z = VERTEX.z / half_len, b = .5 - z * .5; along = b; float w = amp * (.10 + b * b * 1.25), s = sin(beat - b * 3.4) * w, d = cos(beat - b * 3.4) * w * 3.4 * .5 / half_len; vec3 v = VERTEX, n = NORMAL; op = VERTEX; on = NORMAL;
	if (side > .5) { v.x += s; n = normalize(n + vec3(0.0, 0.0, n.x * d)); } else { v.y += s; n = normalize(n + vec3(0.0, 0.0, n.y * d)); }
	v.x += turn.x * (b - .35) * abs(b - .35) * half_len * 1.3; v.y += turn.y * (b - .35) * abs(b - .35) * half_len * 1.3; VERTEX = v; NORMAL = n; wp = (MODEL_MATRIX * vec4(v, 1.0)).xyz;
}
void fragment() {
	vec3 c = texture(tex, UV).rgb; float l = lum(c); vec3 n = FRONT_FACING ? NORMAL : -NORMAL; vec3 N = normalize((INV_VIEW_MATRIX * vec4(n, 0.0)).xyz); float nv = max(0.0, dot(n, VIEW)), rim = pow(1.0 - nv, 2.6), ao = mix(.60, 1.0, smoothstep(-.6, .5, N.y)); vec3 em = vec3(0.0);
	if (star > .5) {
		float mark = smoothstep(.16, .42, min(c.g, c.b) - c.r * .92) * smoothstep(.18, .42, max(c.g, c.b)); float run = .55 + .45 * sin(TIME * 2.2 - along * 9.0); em += vec3(.12, .95, 1.0) * mark * run * 1.7 * glow;
		vec3 q = op * 26.0, i = floor(q), f = fract(q) - .5; float h = fract(sin(dot(i, vec3(12.99, 78.23, 37.72))) * 43758.5); vec3 o = vec3(fract(h * 17.1), fract(h * 31.7), fract(h * 53.3)) * .6 - .3; float st = smoothstep(.17, .02, length(f - o)) * step(.80, h) * (.45 + .55 * sin(TIME * (1.4 + h * 4.0) + h * 40.0)); em += mix(vec3(.65, .82, 1.0), vec3(1.0, .82, .60), step(.94, h)) * st * smoothstep(.30, .08, l) * 1.5 * glow;
		// the double helix of the song along each flank, with its rungs, running as they swim
		float z = op.z, cy = .115 - .15 * max(0.0, .15 - z), wd = mix(.018, .044, smoothstep(-.45, .1, z)), fl = smoothstep(.45, .75, abs(on.x)) * smoothstep(-.47, -.36, z) * smoothstep(.40, .28, z), ph = z * 22.0 - TIME * .9, y1 = cy + sin(ph) * wd, y2 = cy - sin(ph) * wd, w0 = .0052; float hx = smoothstep(w0 * 2.0, w0 * .5, abs(op.y - y1)) + smoothstep(w0 * 2.0, w0 * .5, abs(op.y - y2)), rg = smoothstep(.16, .05, abs(fract(z * 22.0 / 1.5708 - TIME * .9 / 1.5708) - .5)) * step(abs(op.y - cy), abs(sin(ph)) * wd) * .7; em += (vec3(.10, .92, 1.0) * hx + mix(vec3(1.0, .75, .25), vec3(.35, 1.0, .55), step(.5, fract(z * 7.0))) * rg) * fl * (.75 + .6 * run) * 1.5 * glow;
		// veils of violet light instead of flesh, edged in gold
		float pink = smoothstep(.10, .38, c.r - c.g), edge = smoothstep(.10, .30, c.r - max(c.g, c.b)); vec3 veil = mix(vec3(.08, .28, .85), vec3(.50, .16, .95), smoothstep(.2, .7, l)) * (.30 + .55 * l); c = mix(c, veil * .55, pink * .85); em += veil * pink * (.42 + .22 * run) * glow; em += vec3(1.0, .70, .28) * edge * .55 * glow; mark *= 1.0 - pink;
		float pearl = smoothstep(.40, .65, l) * (1.0 - mark); c = mix(c, c * (.75 + .5 * cos(6.283 * (nv * 1.1 + vec3(.0, .33, .67)))), pearl * .55); em += vec3(.20, .55, .95) * rim * .55 * glow;
	} else if (calm > .5) { /* whole again: warm spots of light along its back */
		float sp = smoothstep(.50, .80, l) * step(0.0, op.y + .1); em += vec3(1.0, .80, .42) * sp * (.5 + .4 * sin(TIME * 2.0 - along * 7.0)) * glow + vec3(.30, .85, .90) * rim * .35; c *= 1.12;
	} else {
		vec2 nq = vec2(op.z * 1.3 + op.x * .8, op.y * 1.5); float nz = texture(noise_t, nq + TIME * .012).r * .6 + texture(noise_t, nq * 2.7).g * .4; float crack = smoothstep(.030, .006, abs(nz - .5)) * smoothstep(.75, .3, along) * step(l, .30); crack = max(crack, smoothstep(.07, .02, length(vec2(op.y - .10, op.z - .66))) * step(l, .12)); em += vec3(.80, .20, 1.0) * crack * (1.1 + .5 * sin(TIME * 5.0)) * (1.0 - freed) * 2.0; c = mix(c, c * vec3(.55, 1.0, 1.25) * 1.35, freed); em += vec3(.55, .16, .85) * rim * mix(.25, 1.0, mood.w) * (1.0 - freed) + c * mood.w * .5 + vec3(.2, .9, 1.0) * rim * freed;
	}
	matter(.35, .10, .30, 1.6); ALBEDO = c * clouds(wp); EMISSION = c * around(N, ao, .35) * 1.15 + c * fill_c * .5 + (sun_c * .16 + amb_u * .7) * rim * (.15 + c) * smoothstep(-.4, .5, N.y) + em * mix(.55, 1.15, max(night, mood.w)) + vec3(1.0, .5, .4) * flash; ROUGHNESS = 1.0; FOG = air(wp); FOG.a *= 1.0 - .45 * star; if (ghost > .01 && ign(FRAGCOORD.xy) < ghost) discard; if (freed > .55 && ign(FRAGCOORD.xy) < (freed - .55) * 2.3) discard;
}

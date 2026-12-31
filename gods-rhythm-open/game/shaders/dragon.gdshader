shader_type spatial; render_mode ambient_light_disabled, cull_disabled;
// something very old and very large: wet scales, a light behind the eyes, slow as the tide
#include "lit.gdshaderinc"
#include "sun.gdshaderinc"
uniform sampler2D tex : source_color, filter_linear_mipmap_anisotropic; uniform float bend = 1.0; uniform float jaw = 0.0; uniform vec4 nod = vec4(0.0); /* how the head turns: down, aside, tilted; and how far the neck reaches forward */ uniform float lidd = 0.0; uniform float brow = 0.0; uniform float eyes = 0.0; uniform float base = -.95; varying vec4 wq; varying vec3 rp;
vec2 rot2(vec2 v, float a) { float c = cos(a), s = sin(a); return vec2(v.x * c - v.y * s, v.x * s + v.y * c); }
void vertex() {
	rp = VERTEX; vec3 v = VERTEX, n = NORMAL; float y = v.y - base; float t = TIME;
	if (bend > .5) {
		// it was modelled with its jaws wide apart: the lower one swings up to shut them (jaw 0) and down again when it speaks (1 as modelled, more when it roars)
		float line = .558 - (v.z - .20) * .18, w = smoothstep(.13, .27, v.z) * smoothstep(.030, -.022, v.y - line) * smoothstep(.16, .26, v.y); float a = -(1.0 - jaw) * .36 * w; vec2 h = vec2(.17, .565); // hinge z, y
		vec2 q = rot2(vec2(v.z, v.y) - h, -a); v.zy = q + h; n.zy = rot2(n.zy, -a);
		float up_ = smoothstep(.20, .44, v.z) * smoothstep(.545, .575, v.y) * smoothstep(-.02, .02, rp.y - line); v.y += up_ * max(jaw, 0.0) * .016; /* the muzzle lifts a little */ v.y += brow * .012 * exp(-pow((rp.y - .69) / .035, 2.0) - pow((rp.z - .30) / .10, 2.0));
		// head and upper neck
		float hw = smoothstep(.12, .56, rp.y); vec3 c = vec3(0.0, .46, -.02); vec3 p = v - c; p.zy = rot2(p.zy, -nod.x * hw); n.zy = rot2(n.zy, -nod.x * hw); p.zx = rot2(p.zx, nod.y * hw); n.zx = rot2(n.zx, nod.y * hw); p.xy = rot2(p.xy, nod.z * hw); n.xy = rot2(n.xy, nod.z * hw); v = p + c; v.z += nod.w * smoothstep(-.4, .5, rp.y) * .16; v.y -= abs(nod.w) * smoothstep(-.2, .5, rp.y) * .03;
	}
	vec2 s = vec2(sin(t * .42) * .055 + sin(t * .91 + y * 1.6) * .018, sin(t * .33 + 1.0) * .035 + cos(t * .73 + y * 1.3) * .014) * bend * y * y * .5; v.xz += s; v.y += sin(t * .55) * .012 * y * bend; VERTEX = v; NORMAL = n; wq = vec4((MODEL_MATRIX * vec4(v, 1.0)).xyz, y);
}
void fragment() {
	vec3 wp = wq.xyz; float up_ = wq.w; vec3 c = texture(tex, UV).rgb; float l = lum(c), sat = max(c.r, max(c.g, c.b)) - min(c.r, min(c.g, c.b)); vec3 N = normalize((INV_VIEW_MATRIX * vec4(NORMAL, 0.0)).xyz); float nv = max(0.0, dot(NORMAL, VIEW)), rim = pow(1.0 - nv, 3.0); float ao = mix(.45, 1.0, smoothstep(-.6, .5, N.y)); float wetk = smoothstep(9.0, 0.0, wp.y) * .4 + .3; c *= mix(1.0, .62, wetk); float run = texture(noise_t, vec2(wp.x * .08 + wp.z * .08, wp.y * .03 + TIME * .22)).r; float w2 = smoothstep(.60, .78, run) * smoothstep(-.1, .5, abs(N.y) < .7 ? .5 : 0.0);
	float eye = smoothstep(.45, .85, c.g + c.b - c.r * 1.2) * smoothstep(.16, .4, sat) * smoothstep(1.1, 1.3, up_); float at_ = step(.24, rp.z) * step(rp.z, .40) * step(.60, rp.y) * step(rp.y, .70); eye *= bend > .5 ? at_ * (1.0 - lidd) : 1.0; c = mix(c, vec3(.05, .10, .11), at_ * lidd * smoothstep(.45, .85, c.g + c.b - c.r * 1.2)); float mw = bend > .5 ? smoothstep(.20, .30, rp.z) * smoothstep(.10, .25, c.r - c.g * 1.25) : 0.0; c *= 1.0 - .55 * mw * (1.0 - clamp(jaw, 0.0, 1.0)); matter(.25, 0.0, .34, 2.4); ALBEDO = c * 1.25 * clouds(wp); EMISSION = c * around(N, ao, .25) * mix(1.2, 1.75, bend > .5 ? smoothstep(1.0, 1.35, up_) : 0.0) + c * fill_c * .6 + (sun_c * .30 + haze_c * .7 + amb_u) * rim * (.12 + c * .8) * smoothstep(-.4, .5, N.y) + haze_c * w2 * .10 + vec3(.25, 1.0, .95) * eye * eyes * (2.4 + sin(TIME * 2.0) * .6); EMISSION += vec3(.10, .75, .70) * mw * max(jaw - .1, 0.0) * eyes * .9; /* light far down the throat */ ROUGHNESS = 1.0; FOG = air(wp); FOG.a *= .55;
}

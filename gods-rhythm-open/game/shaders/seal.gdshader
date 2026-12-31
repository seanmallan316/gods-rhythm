shader_type spatial; render_mode unshaded, cull_disabled, shadows_disabled, depth_draw_never, blend_add, fog_disabled;
// a seal of light on the ground when a song is played: rings of signs that turn against each other, a helix woven between them, and a wave that runs out from the middle
#include "lit.gdshaderinc"
uniform float age = 0.0; uniform float span = 3.0; uniform float size = 3.4; uniform float level = -999.0; uniform vec3 hue : source_color = vec3(1.0, .72, .28); uniform vec3 hue2 : source_color = vec3(.35, .65, 1.0);
varying vec2 q;
void vertex() { vec3 w = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz; q = VERTEX.xz * 2.0; w.y = (level > -900.0 ? level : h_lin(w.xz)) + .07; VERTEX = (inverse(MODEL_MATRIX) * vec4(w, 1.0)).xyz; }
float line(float d, float w, float px) { return smoothstep(w + px, w * .4, abs(d)) + .22 * exp(-d * d / (w * w * 26.0)); }
float seg(vec2 p, vec2 a, vec2 b) { vec2 e = b - a; return length(p - a - e * clamp(dot(p - a, e) / dot(e, e), 0.0, 1.0)); }
float sgn(vec2 p, float n) { float k = mod(n * 5.0 + floor(n * .37), 6.0), d = seg(p, vec2(0.0, -.34), vec2(0.0, .34)); // signs made of a stem and one or two strokes
	if (k < 1.0) d = min(d, abs(length(p - vec2(0.0, .16)) - .15)); else if (k < 2.0) d = min(d, seg(vec2(abs(p.x), p.y), vec2(0.0, .02), vec2(.20, .28))); else if (k < 3.0) d = min(d, seg(p, vec2(-.2, -.06), vec2(.2, .16))); else if (k < 4.0) d = min(d, seg(vec2(abs(p.x), p.y), vec2(0.0, -.30), vec2(.21, -.04))); else if (k < 5.0) d = min(d, abs(length(p) - .19)); else d = min(d, min(seg(p, vec2(0.0, .34), vec2(.2, .14)), seg(p, vec2(0.0, 0.0), vec2(.2, -.2)))); return d; }
void fragment() {
	float r = length(q), a = atan(q.y, q.x), T = 6.28318, on = smoothstep(0.0, .5, age), end = smoothstep(span, span - .9, age), px = clamp(fwidth(r) * .8, .002, .03); if (r > 1.0) discard;
	float turn = age * .55 + 1.6 * exp(-age * 2.4), k = 0.0, h = 0.0, m = 0.0; float lit = smoothstep(0.0, .12, on * 1.15 - abs(mod(a + turn, T) - 3.14159) / 3.14159 * .9);
	k += line(r - .95, .006, px) + line(r - .915, .003, px) + line(r - .70, .005, px); // rails, and between them the signs
	{ float n = 26.0, b = mod(a + turn * .8, T) / T * n, id = floor(b); vec2 p = vec2((fract(b) - .5) * .86, (r - .808) * 5.4); k += smoothstep(.055 + px * 5.0, .018, sgn(p, id)) * .95; }
	{ float b = abs(mod((a - turn) / T * 104.0, 1.0) - .5) * 2.0; k += smoothstep(.25, .05, b) * smoothstep(.885, .895, r) * smoothstep(.915, .905, r) * .8; }
	{ float w = .040, s1 = r - .615 - w * sin(a * 12.0 + turn * 3.0), s2 = r - .615 + w * sin(a * 12.0 + turn * 3.0); h += line(s1, .006, px) + line(s2, .006, px); float rg = mod(a * 12.0 + turn * 3.0, 3.14159) / 3.14159, c = abs(fract(rg * 4.0) - .5); m += smoothstep(.24, .06, c) * step(abs(r - .615), abs(w * sin(a * 12.0 + turn * 3.0))) * .55; } // the helix
	{ float n = 7.0, b = mod(a - turn * 1.3, T / n) - T / n * .5; vec2 p = vec2(cos(b), abs(sin(b))) * r; k += line(seg(p, vec2(.50, 0.0), vec2(cos(T / n * .5), sin(T / n * .5)) * .235), .005, px) + line(seg(p, vec2(.50, 0.0), vec2(cos(T / n), sin(T / n)) * .50), .0022, px) * .6; k += smoothstep(.030 + px, .012, abs(length(p - vec2(.50, 0.0)) - .034)); }
	k += line(r - .20, .005, px) + line(r - .165, .002, px);
	float wv = age * 1.05, wave = exp(-pow((r - wv) * 11.0, 2.0)) * smoothstep(1.0, .75, r) + .5 * exp(-pow((r - wv + .5) * 9.0, 2.0)) * step(.5, wv); vec4 NT[4] = { vec4(1.0, .30, .28, 0.0), vec4(1.0, .78, .24, 0.0), vec4(.30, .60, 1.0, 0.0), vec4(.36, .88, .46, 0.0) }; int id4 = int(mod(floor((a + turn * .25) * 7.64), 4.0));
	vec3 c = hue * k * (.75 + 1.7 * wave) + hue2 * h * (.9 + 1.5 * wave) + NT[id4].rgb * m * 1.2 + mix(hue, vec3(1.0), .4) * wave * .20 + hue * exp(-r * 3.2) * .16; ALBEDO = c * lit * end * mix(1.5, 1.0, night); ALPHA = 1.0;
}

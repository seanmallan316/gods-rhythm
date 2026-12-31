shader_type spatial; render_mode unshaded, cull_disabled, shadows_disabled, depth_draw_never, blend_premul_alpha, fog_disabled;
// a gate from shrine to shrine. The turning rim follows the "Vortex Portal" of GameDev-AI (MIT, (c) 2026 csdjk, see CREDITS.txt), rewritten for this world; behind it lies a deep of stars that moves as one walks past
#include "lit.gdshaderinc"
uniform float open = 1.0; uniform vec3 ice : source_color = vec3(.45, .92, 1.0); uniform vec3 violet : source_color = vec3(.55, .28, 1.0); varying vec3 eye; varying vec3 lp;
void vertex() { lp = VERTEX; eye = (inverse(MODEL_MATRIX) * vec4(cam_at, 1.0)).xyz; }
float nz(vec2 p) { return texture(noise_t, p * .043).r; }
vec3 deep(vec2 p, float z) { vec2 g = p * 9.0, i = floor(g), f = fract(g) - .5; float h = hash12(i + z * 17.0); vec2 o = vec2(hash12(i + 3.0 + z), hash12(i + 9.0 + z)) - .5; float d = length(f - o * .7); return mix(vec3(.7, .85, 1.0), vec3(1.0, .8, .6), h) * smoothstep(.10, .0, d) * step(.62, h) * (.6 + .4 * sin(TIME * 3.0 + h * 40.0)); }
void fragment() {
	vec2 p = lp.xy / 1.18 / max(open, .02); float r = max(length(p), .001), a = atan(p.y, p.x), t = TIME; if (r > 1.32 || open < .02) discard;
	float u = a - .9 * t + 1.9 * log(r); vec2 q = vec2(cos(u), sin(u)) * r; float n = nz(q * 3.1 + t * .3) * .6 + nz(q * 7.0) * .4, band = r + .14 * (n - .5) + .018 * sin(5.0 * u + t); float side = .5 + .5 * sin(a + .75 + .53 * sin(3.0 * u + .3 * t)); vec3 hue = mix(violet, ice, smoothstep(.04, .98, side));
	float fall = exp(-3.6 * abs(band - 1.0)), flux = pow(clamp(.3 * n + .7 * nz(vec2(5.0 * n + 4.0 * q.x, band * 18.0 - t * .8)), 0.0, 1.0) * 1.35, 3.0), px = clamp(fwidth(r), .001, .05), th = 0.0;
	for (int i = 0; i < 6; i++) { float k = float(i), d = r - 1.0 + (.026 + .015 * k) * sin((k + 2.0) * a + k * 5.73 - t * (.9 + .15 * k) + .9 * n) + .05 * (n - .5) * k, w = .004 + px * .6, fo = .5 + .5 * sin(a * 3.0 + k * 1.79 - t * 1.3); th += (.15 + fo * fo) * (.0045 / w) / (1.0 + d * d / (w * w)) + .16 * exp(-abs(d) * 36.0) * fo; }
	vec3 L = hue * (.10 + flux * 2.6) * fall * fall + hue * th * (.55 + 1.5 * flux) + (hue + .18) * (.026 / (.008 + abs(band - 1.0))) * fall * (.18 + flux * 2.4);
	vec3 V = normalize(lp - eye); float zz = max(abs(V.z), .15); vec3 D = vec3(0.0); float ins = smoothstep(1.0, .86, band); for (int i = 1; i < 4; i++) { float z = float(i) * .8; vec2 s = lp.xy + V.xy / zz * z; float ro = t * .10 / float(i); s = mat2(vec2(cos(ro), sin(ro)), vec2(-sin(ro), cos(ro))) * s; D += deep(s * (1.0 + z * .4), float(i)) * 1.3; D += mix(violet, ice, nz(s * 2.0 + float(i))) * pow(nz(s * 3.2 + t * .05), 2.4) * .26; } D += ice * exp(-r * r * 5.0) * (.25 + .2 * sin(t * 2.0));
	vec3 c = L * smoothstep(1.32, 1.05, r) + D * ins; ALBEDO = c * mix(1.25, 1.0, night); ALPHA = ins * .93;
}

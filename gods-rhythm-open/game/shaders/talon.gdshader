shader_type spatial; render_mode ambient_light_disabled, cull_back;
// toes and claws of the Umbralith: plates of horn with fire in the cracks between them; the claws black, polished by use, worn pale at the tip
#include "lit.gdshaderinc"
#include "sun.gdshaderinc"
uniform float claw = 0.0; varying vec3 wp; varying vec3 op; varying float id;
// small round scales, each with its own height and tone
vec3 beads(vec2 p) { vec2 i = floor(p), f = fract(p); float a = 9.0, b = 9.0, t = 0.0; for (int y = -1; y <= 1; y++) for (int x = -1; x <= 1; x++) { vec2 g = vec2(float(x), float(y)), r = fract(sin(vec2(dot(i + g, vec2(127.1, 311.7)), dot(i + g, vec2(269.5, 183.3)))) * 43758.5); float d = length(g + .25 + r * .5 - f); if (d < a) { b = a; a = d; t = r.x; } else b = min(b, d); } return vec3(a, b - a, t); }
void vertex() { op = VERTEX; id = float(INSTANCE_ID); wp = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz; }
void fragment() {
	vec3 V = normalize(cam_at - wp), n = normalize((INV_VIEW_MATRIX * vec4(NORMAL, 0.0)).xyz); vec2 q = vec2(UV.x * 1.3 + id * .37, op.z * .9 + id * .61); float a = texture(noise_t, q * vec2(1.0, .7)).r, b = texture(noise_t, q * 3.1).r, h = claw > .5 ? texture(noise_t, vec2(UV.x * 5.0 + id, op.z * .25)).r * .25 : a * .5 + b * .5;
	float D = distance(wp, cam_at), on_top = smoothstep(.10, .45, sin(UV.x * TAU)), pl = 1.0, tone = b; if (claw < .5) { vec3 v = beads(vec2(UV.x * 11.0 + id * 3.0, op.z * 9.0 + id * 1.7)); float e = smoothstep(.0, .16, v.y), sc = fract(UV.y * 5.0), pe = smoothstep(.0, .10, sc) * (.72 + .28 * sc); pl = mix(e, pe, on_top); h = mix((1.0 - v.x) * .8 + a * .3, sc * .8 + a * .5 + b * .2, on_top); tone = mix(v.z, b, on_top); }
	n = relief(wp, n, (h + pl * .7) * .045, smoothstep(70.0, 14.0, D));
	vec3 c = claw > .5 ? mix(vec3(.022, .018, .020), vec3(.24, .20, .16), smoothstep(.66, 1.0, UV.y) * .6 + .12 * b) : mix(vec3(.026, .018, .017), vec3(.105, .070, .056), clamp(tone * .6 + a * .5 + on_top * .12, 0.0, 1.0)) * mix(.16, 1.0, pl);
	float nv = max(0.0, dot(n, V)), fr = pow(1.0 - nv, 5.0), ro = claw > .5 ? .22 + .2 * b : mix(.60, .38, pl * on_top), ao = mix(.55, 1.0, smoothstep(-.9, .5, n.y)); matter(claw > .5 ? .5 : .15, 0.0, ro, 1.0); NORMAL = normalize((VIEW_MATRIX * vec4(n, 0.0)).xyz);
	vec3 env = skyenv(reflect(-V, n), 1.0 + ro * 4.0), k = c * around(n, ao, .3) + c * fill_c * (.4 + .4 * nv) + env * (claw > .5 ? .09 + .55 * fr : .025 + .20 * fr) * ao; float em = (1.0 - claw) * (1.0 - pl) * smoothstep(.50, .72, a) * (.6 + .4 * sin(TIME * 3.0 + id)); k += em * smoothstep(.55, .8, b) * vec3(1.1, .28, .04);
	ALBEDO = c * clouds(wp); EMISSION = k; ROUGHNESS = 1.0; FOG = air(wp);
}

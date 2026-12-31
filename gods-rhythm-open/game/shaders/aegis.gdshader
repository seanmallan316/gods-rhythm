shader_type spatial; render_mode unshaded, cull_disabled, shadows_disabled, depth_draw_never, blend_add, fog_disabled;
// the shield that stands for a moment when a blow is turned aside: plates of light, and the shock that runs over them from where he was struck
#include "lit.gdshaderinc"
uniform float age = 0.0; uniform vec3 from_ = vec3(0.0, 0.0, 1.0); uniform vec3 hue : source_color = vec3(.35, .85, 1.0); varying vec3 o; varying vec3 vn;
void vertex() { o = normalize(VERTEX); vn = normalize((MODELVIEW_MATRIX * vec4(NORMAL, 0.0)).xyz); }
float hex(vec2 p, out vec2 id) { p *= 1.0; vec2 s = vec2(1.0, 1.7320508), a = mod(p, s) - s * .5, b = mod(p - s * .5, s) - s * .5, g = dot(a, a) < dot(b, b) ? a : b; id = p - g; g = abs(g); return .5 - max(dot(g, s * .5), g.x); }
void fragment() { float an = acos(clamp(dot(o, normalize(from_)), -1.0, 1.0)), w = age * 6.2, wave = exp(-pow((an - w) * 3.2, 2.0)), hit = exp(-an * an * 2.6) * exp(-age * 5.0); vec2 uv = vec2(atan(o.x, o.z) * 2.2, o.y * 4.0), id; float e = hex(uv, id), rim = pow(1.0 - abs(dot(vn, VIEW)), 2.6), ed = smoothstep(.07, .012, e), pl = hash12(id); float arc = smoothstep(.035, .0, abs(texture(noise_t, uv * .11 + age * .9).r - .5)) * (wave + hit * .8); float vis = smoothstep(.62, .12, age);
	ALBEDO = (hue * (ed * (.16 + 1.9 * wave + 1.6 * hit) + rim * .9 + pl * .22 * wave) + mix(hue, vec3(1.0), .7) * (arc * 2.6 + hit * .7)) * vis; ALPHA = 1.0; }

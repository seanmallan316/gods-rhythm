shader_type spatial; render_mode unshaded, cull_disabled, shadows_disabled, depth_draw_never, blend_add, fog_disabled;
// the light that stands up out of a seal
#include "lit.gdshaderinc"
uniform float age = 0.0; uniform float span = 3.0; uniform vec3 hue : source_color = vec3(1.0, .72, .28); varying vec3 vn; varying vec3 vp;
void vertex() { vn = NORMAL; vp = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz; }
void fragment() { float y = 1.0 - UV.y, n = texture(noise_t, vec2(UV.x * 3.0, y * .35 - TIME * .16)).r, s = texture(noise_t, vec2(UV.x * 7.0, y * .12 - TIME * .30)).g, on = smoothstep(.10, .55, age) * smoothstep(span, span - 1.1, age), f = pow(abs(dot(normalize(vn), normalize(cam_at * vec3(1, 0, 1) - vp * vec3(1, 0, 1)))), 1.6); ALBEDO = mix(hue, vec3(1.0), .25) * (.05 + .55 * pow(n, 2.0) + .35 * smoothstep(.55, .7, s)) * pow(1.0 - y, 1.7) * smoothstep(0.0, .03, y) * f * on * .8; ALPHA = 1.0; }

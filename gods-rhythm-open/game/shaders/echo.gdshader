shader_type spatial; render_mode unshaded, cull_back, shadows_disabled, depth_draw_never, blend_premul_alpha, fog_disabled;
// himself, a moment ago: only the edge of him, in light
#include "lit.gdshaderinc"
uniform float life = 1.0; uniform vec3 hue : source_color = vec3(1.0, .78, .42); varying vec3 wp;
void vertex() { wp = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz; }
void fragment() { float e = pow(1.0 - max(0.0, dot(normalize(NORMAL), normalize(VIEW))), 2.2), ln = .75 + .25 * sin(wp.y * 60.0 + TIME * 9.0); ALBEDO = hue * (e * 1.5 + .06) * ln * life; ALPHA = .10 * life * e; }

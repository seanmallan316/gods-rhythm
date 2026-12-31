shader_type spatial; render_mode unshaded, cull_disabled, shadows_disabled, depth_draw_never, blend_add, fog_disabled;
// the lighthouse sweeping the sea
#include "lit.gdshaderinc"
void vertex() { vec3 o = MODEL_MATRIX[3].xyz, d = normalize((MODEL_MATRIX * vec4(0.0, 0.0, 1.0, 0.0)).xyz); float l = (UV.y) * 210.0; vec3 c = o + d * l, s = normalize(cross(d, cam_at - c)); vec3 p = c + s * (UV.x - .5) * (1.6 + l * .13); VERTEX = (inverse(MODEL_MATRIX) * vec4(p, 1.0)).xyz; }
void fragment() { float x = 1.0 - pow(abs(UV.x * 2.0 - 1.0), 1.5); ALBEDO = vec3(1.0, .86, .52) * x * x * pow(1.0 - UV.y, 1.4) * mix(.10, .75, night) * (1.0 - mood.z) * (1.0 - mood.w); ALPHA = 1.0; }

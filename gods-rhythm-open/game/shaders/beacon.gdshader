shader_type spatial; render_mode unshaded, cull_disabled, shadows_disabled, depth_draw_never, blend_add, fog_disabled;
// the pillar of light over what is sought: wide when far away, so that it is seen, and gone when he stands before it
#include "lit.gdshaderinc"
uniform float small = 0.0; uniform vec3 hue : source_color = vec3(1.0, .86, .53); varying float D;
void vertex() { vec3 o = MODEL_MATRIX[3].xyz; vec3 v = o - cam_at; D = length(v.xz); vec2 s = normalize(vec2(-v.z, v.x)); float w = clamp(D * .016, .55, 7.0), h = clamp(D * .55, 9.0, 150.0); if (small > .5) { w *= .45; h = clamp(D * .22, 3.0, 26.0); } vec3 p = o + vec3(s.x, 0.0, s.y) * VERTEX.x * 2.0 * w + vec3(0.0, (VERTEX.y + .5) * h, 0.0); VERTEX = (inverse(MODEL_MATRIX) * vec4(p, 1.0)).xyz; }
void fragment() { float x = abs(UV.x * 2.0 - 1.0), y = 1.0 - UV.y; float n = texture(noise_t, vec2(UV.x * .3, y * .5 - TIME * .06)).r; float k = (exp(-x * x * 9.0) * .55 + exp(-x * x * 90.0) * .55) * (1.0 - x) * pow(1.0 - y, 1.6) * smoothstep(0.0, .015, y); k *= .65 + .6 * n; k *= smoothstep(3.0, 9.0, D) * smoothstep(1500.0, 500.0, D); ALBEDO = hue * k * mix(.62, .34, night); ALPHA = 1.0; }

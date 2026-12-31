shader_type spatial; render_mode unshaded, cull_disabled, shadows_disabled, depth_draw_never, blend_premul_alpha, fog_disabled;
#include "lit.gdshaderinc"
uniform vec3 hue : source_color = vec3(.6, .3, 1.0);
void vertex() { MODELVIEW_MATRIX = VIEW_MATRIX * mat4(INV_VIEW_MATRIX[0], INV_VIEW_MATRIX[1], INV_VIEW_MATRIX[2], MODEL_MATRIX[3]); }
void fragment() { vec2 d = UV * 2.0 - 1.0; float r = length(d), an = atan(d.y, d.x), n = texture(noise_t, vec2(an * .32 + TIME * .25, r * .5 - TIME * .35)).r, b = smoothstep(.56, .48, r), rm = smoothstep(.30, .54, r) * b, hl = pow(max(0.0, 1.0 - r * 1.05), 2.4); vec3 c = mix(hue * .35, hue * 1.9, smoothstep(.35, .7, n + rm * .5)) + vec3(1.4) * smoothstep(.20, .05, length(d - vec2(-.18, -.20))); ALBEDO = c * b + hue * hl * 1.3 * (1.0 - b); ALPHA = b * .95; }

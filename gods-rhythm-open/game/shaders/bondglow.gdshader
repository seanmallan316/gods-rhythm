shader_type spatial; render_mode unshaded, cull_disabled, shadows_disabled, depth_draw_never, blend_add, fog_disabled;
// the glow in the air about the Helix over a shrine (scripts/bond.gd): a card that turns to the eye, but stands upright
#include "lit.gdshaderinc"
uniform vec3 hue : source_color = vec3(.5, .8, 1.0); uniform float awake = 0.0; uniform float blaze = 0.0;
void vertex() { vec3 c = MODEL_MATRIX[3].xyz, d = cam_at - c; d.y = 0.0; d = normalize(d + vec3(.0001, 0.0, 0.0)); vec3 r = vec3(d.z, 0.0, -d.x); vec3 w = c + r * VERTEX.x + vec3(0.0, VERTEX.y, 0.0); VERTEX = (inverse(MODEL_MATRIX) * vec4(w, 1.0)).xyz; }
void fragment() { vec2 q = UV * 2.0 - 1.0; float y = 1.0 - UV.y, t = TIME; float n = texture(noise_t, vec2(UV.x * .22 + t * .006, UV.y * .30 + t * .035)).r; float w = exp(-q.x * q.x * mix(9.0, 4.0, smoothstep(.0, 1.0, y))) * smoothstep(1.0, .55, abs(q.x)), h = smoothstep(.02, .18, y) * smoothstep(1.0, .35, y); float s = w * h * (.62 + .76 * n) * (.86 + .14 * sin(t * 1.3)); ALBEDO = mix(hue, vec3(1.0, .95, .85), .10) * s * (awake * mix(.020, .024, night) + blaze * .30); ALPHA = 1.0; }

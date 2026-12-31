shader_type canvas_item; render_mode unshaded;
// one footfall: strongest under the foot, pushing outwards and along the way he goes
varying vec4 k;
void vertex() { k = COLOR; }
void fragment() { vec2 d = UV * 2.0 - 1.0; float l = length(d); vec2 o = d / max(l, .001) * smoothstep(.0, .25, l) + (k.rg * 2.0 - 1.0) * 1.7; o /= max(1.0, length(o)); COLOR = vec4(o * .5 + .502, k.b, k.a * smoothstep(1.0, .42, l)); }

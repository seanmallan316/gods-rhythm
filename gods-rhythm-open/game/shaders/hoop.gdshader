shader_type spatial; render_mode unshaded, cull_disabled, shadows_disabled, depth_draw_never, blend_add, fog_disabled;
uniform vec3 hue : source_color = vec3(1.0, .75, .25); uniform float power = 1.0; varying vec3 op;
void vertex() { op = VERTEX; }
void fragment() { float a = atan(op.z, op.x), f = pow(1.0 - abs(dot(NORMAL, VIEW)), 1.5); float r = .6 + .4 * sin(a * 6.0 - TIME * 5.0); ALBEDO = hue * (.35 + f) * r * power * 1.3; ALPHA = 1.0; }

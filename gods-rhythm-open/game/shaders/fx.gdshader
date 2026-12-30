shader_type spatial; render_mode unshaded, cull_disabled, shadows_disabled, depth_draw_never, fog_disabled;
#include "common.gdshaderinc"
varying vec4 cu; varying vec4 co;
void vertex() { cu = INSTANCE_CUSTOM; co = COLOR; float k = floor(cu.x + .5); vec3 o = MODEL_MATRIX[3].xyz; float s = length(MODEL_MATRIX[0].xyz); if (k == 2.0) MODELVIEW_MATRIX = VIEW_MATRIX * MODEL_MATRIX; else { float r = cu.z; vec3 a = INV_VIEW_MATRIX[0].xyz, b = INV_VIEW_MATRIX[1].xyz; MODELVIEW_MATRIX = VIEW_MATRIX * mat4(vec4((a * cos(r) + b * sin(r)) * s, 0.0), vec4((-a * sin(r) + b * cos(r)) * s, 0.0), vec4(INV_VIEW_MATRIX[2].xyz * s, 0.0), vec4(o, 1.0)); } }
void fragment() {
	int k = int(cu.x + .5); vec2 p = UV * 2.0 - 1.0; float l = length(p), a = 0.0, age = cu.y; vec3 c = co.rgb; float dk = mix(1.0, .35, night);
	if (k == 0) { float n = noise2(p * 2.2 + cu.w * 40.0) * .55 + noise2(p * 5.0 + cu.w * 9.0) * .3; a = smoothstep(1.0, .35, l + n * .65) * (1.0 - age); c *= (.78 + .4 * smoothstep(.6, -.8, p.y + n)) * dk; }
	else if (k == 1) { a = smoothstep(1.0, .7, length(p * vec2(1.5, 1.0))) * (1.0 - age * age); c *= (1.0 + smoothstep(.3, .0, length(p - vec2(-.2, -.4)))) * dk; }
	else if (k == 2) { float r = mix(.35, .95, age); a = smoothstep(.16, .0, abs(l - r)) * (1.0 - age) * .8; }
	else if (k == 3) { float s = max(smoothstep(.16, .0, abs(p.x)) * smoothstep(1.0, .0, abs(p.y)), smoothstep(.16, .0, abs(p.y)) * smoothstep(1.0, .0, abs(p.x))); a = clamp(s + smoothstep(.45, .0, l), 0.0, 1.0) * (1.0 - age * age); c *= 1.8; }
	else if (k == 4) { vec2 q = p * vec2(1.0, .55); a = step(length(vec2(abs(q.x) + .42, q.y)), .70); c *= (p.x > 0.0 ? 1.0 : .78) * dk; a *= step(age, .92); }
	else if (k == 5) { a = step(max(abs(p.x) * 1.2, abs(p.y)), .72); c *= (.7 + .5 * step(p.x, -p.y)) * dk; a *= step(age, .9); }
	else if (k == 6) { float r = l; a = (smoothstep(1.0, .72, r) - smoothstep(.86, .60, r) * .75) * (1.0 - age); a = max(a, smoothstep(.22, .0, length(p - vec2(-.35, -.35))) * (1.0 - age)); }
	else { a = smoothstep(1.0, .0, l); a *= a * (1.0 - age); c *= 1.7; }
	if (a < .01) discard; ALBEDO = c; ALPHA = a * co.a;
}

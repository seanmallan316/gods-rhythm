shader_type spatial; render_mode diffuse_lambert_wrap, specular_disabled, cull_disabled, depth_draw_opaque;
#include "common.gdshaderinc"
uniform sampler2D leaf : source_color, filter_linear_mipmap, repeat_disable; uniform float cut = .42; uniform float still = 0.0; uniform vec4 tint : source_color = vec4(1.0); uniform float sub = 0.0;
varying vec3 wp; varying vec3 col;
void vertex() {
	float big = length(MODEL_MATRIX[1].xyz); vec3 o = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz; bool card = COLOR.a > .6; float t = TIME, id = hash12(MODEL_MATRIX[3].xz + VERTEX.xz * 3.7);
	vec3 g = gust(o.xz, t); float hgt = max(0.0, VERTEX.y) * big; if (sub > .5) g = vec3(sin(t * .7 + o.x * .3 + id * 6.0), 0.0, cos(t * .6 + o.z * .3 + id * 5.0)) * .8;
	float fl = sin(t * (2.2 + id * 1.5) + id * 40.0); if (card) { o += g * (hgt * .035 + .02) + vec3(fl, sin(t * 2.9 + id * 9.0) * .6, 0.0) * .035 * (.4 + length(g)); o += shoved(o); vec2 q = UV2 * big; float r = fl * .05 * (.4 + length(g)); q = vec2(q.x * cos(r) - q.y * sin(r), q.x * sin(r) + q.y * cos(r)); o += INV_VIEW_MATRIX[0].xyz * q.x + INV_VIEW_MATRIX[1].xyz * q.y; }
	else { float sw = COLOR.a * 2.0; o += (g * (.35 + sub * .4) + vec3(fl, 0.0, fl * .5) * .06) * sw * big * .55; if (hgt < 1.6 * big) { vec2 d = o.xz - hero.xz; float l = length(d); o.xz += d / max(l, .1) * smoothstep(1.1, .2, l) * sw * .5 * step(abs(o.y - hero.y), 2.2); } o += shoved(o) * sw; }
	wp = o; col = COLOR.rgb * (card ? 1.75 : 1.02); NORMAL = normalize(mat3(MODEL_MATRIX) * NORMAL); NORMAL = normalize((VIEW_MATRIX * vec4(NORMAL, 0.0)).xyz); VERTEX = (inverse(MODEL_MATRIX) * vec4(o, 1.0)).xyz; NORMAL = normalize((inverse(MODEL_MATRIX) * INV_VIEW_MATRIX * vec4(NORMAL, 0.0)).xyz);
}
void fragment() { vec4 q = texture(leaf, UV); if (q.a < cut) discard; vec3 c = q.rgb * col * tint.rgb; if (UV.y < .25 || UV.y > .75 && UV.x > .75) c *= 1.38; if (!FRONT_FACING) NORMAL = -NORMAL; ALBEDO = drained(min(c, vec3(1.0)), wp); ROUGHNESS = 1.0; BACKLIGHT = ALBEDO * .3; }

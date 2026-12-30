shader_type spatial; render_mode diffuse_lambert_wrap, specular_disabled, cull_disabled;
#include "common.gdshaderinc"
varying vec3 wp;
void vertex() { wp = VERTEX; }
void fragment() {
	vec3 fn = normalize(cross(dFdx(VERTEX), dFdy(VERTEX))); if (dot(fn, VIEW) < 0.0) fn = -fn; fn = normalize(fn + VIEW * .25); NORMAL = fn;
	vec2 u = UV * vec2(2.0, 2.8); vec2 f = fract(u); float th = step(.5, fract((UV.x * 90.0 + UV.y * 126.0) * .5)); vec3 navy = vec3(.018, .055, .20), blue = vec3(.045, .20, .52), green = vec3(.02, .14, .12), gold = vec3(.75, .48, .10), white = vec3(.62, .76, .88);
	vec3 a = mix(navy, blue, step(.18, f.x) * step(f.x, .52)), b = mix(navy, blue, step(.18, f.y) * step(f.y, .52)); a = mix(a, green, step(.70, f.x) * step(f.x, .92)); b = mix(b, green, step(.70, f.y) * step(f.y, .92)); vec3 c = mix(a, b, mix(.35, .65, th));
	c = mix(c, white, max(step(abs(f.x - .35), .018), step(abs(f.y - .35), .018)) * .75); c = mix(c, gold, max(step(abs(f.x - .81), .014), step(abs(f.y - .81), .014)) * .85); float e = min(min(UV.x, 1.0 - UV.x) * 1.0, 1.0 - UV.y); c = mix(c, gold * (.8 + .3 * th), step(e, .035)); if (!FRONT_FACING) { c *= .72; }
	ALBEDO = c * 1.15; ROUGHNESS = 1.0; EMISSION = c * pow(1.0 - clamp(dot(NORMAL, VIEW), 0.0, 1.0), 3.0) * .5; BACKLIGHT = c * .4;
}

shader_type spatial; render_mode unshaded, cull_disabled, shadows_disabled, depth_draw_never, fog_disabled;
// a tongue of fire: turned to the eye, eaten away from its edges, always climbing. custom: which one, how strong, how wide
#include "lit.gdshaderinc"
uniform float heat = 1.0; uniform float tall = 1.0; varying vec4 k; varying float dep;
void vertex() {
	vec3 o = (MODEL_MATRIX * vec4(0.0, 0.0, 0.0, 1.0)).xyz, r = normalize(vec3(INV_VIEW_MATRIX[0].x, 0.0, INV_VIEW_MATRIX[0].z)); float s = length(MODEL_MATRIX[1].xyz); k = INSTANCE_CUSTOM; float g = clamp(heat * 1.35 - k.x * .35, 0.0, 1.0); vec2 w = gust(o.xz, TIME).xz;
	float y = UV.y; y = 1.0 - y; vec3 p = o + r * (UV.x - .5) * s * k.z * (.55 + .45 * g) + vec3(0.0, y * s * tall * g * (.86 + .22 * sin(TIME * 5.0 + k.x * 40.0)), 0.0); p.xz += w * y * y * s * .42; k.y = g; VERTEX = (inverse(MODEL_MATRIX) * vec4(p, 1.0)).xyz; dep = distance(p, cam_at);
}
void fragment() {
	float x = UV.x * 2.0 - 1.0, y = 1.0 - UV.y, t = TIME * (.62 + k.x * .25); float a = texture(noise_t, vec2(UV.x * .34 + k.x * 3.1, y * .30 - t * .72)).r, b = texture(noise_t, vec2(UV.x * .80 + k.x * 7.7, y * .62 - t * 1.25)).g; x += (a - .5) * .75 * y;
	float body = 1.0 - abs(x) / max(.04, (1.0 - pow(y, 1.35)) * (.92 - .25 * y)); float v = body * .95 + (a - .5) * 1.5 * (.25 + y) + (b - .5) * .9 * (.2 + y) - y * .22; float al = smoothstep(.02, .20, v) * smoothstep(0.0, .06, y) * k.y; if (al < .02) discard;
	float h = clamp(v * 1.15 + (1.0 - y) * .30 - .12, 0.0, 1.0); vec3 c = mix(vec3(.30, .015, .004), vec3(.86, .13, .008), smoothstep(.04, .34, h)); c = mix(c, vec3(1.0, .33, .018), smoothstep(.34, .70, h)); c = mix(c, vec3(1.0, .68, .16), smoothstep(.76, 1.0, h) * smoothstep(.55, .0, y)); ALBEDO = c * (.72 + .30 * h); ALPHA = al * .94 * smoothstep(.6, 2.0, dep);
}

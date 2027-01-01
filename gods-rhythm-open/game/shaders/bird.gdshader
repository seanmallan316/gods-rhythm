shader_type spatial; render_mode ambient_light_disabled, cull_disabled;
// a songbird: the farther out on the wing, the wider the stroke; the tail streams behind
#include "lit.gdshaderinc"
#include "sun.gdshaderinc"
uniform sampler2D tex : source_color, filter_linear_mipmap_anisotropic; uniform float beat = 0.0; uniform float amp = .75; uniform float ghost = 0.0; uniform vec3 glow : source_color = vec3(0.0); uniform float shut = 0.0; varying vec3 wp;
void vertex() {
	vec3 v = VERTEX; float x = abs(v.x), s = sign(v.x), k = smoothstep(.16, .30, x) * smoothstep(-.35, -.15, v.y), a = k * (sin(beat) * amp - .30) * (1.0 - shut) + k * shut * -1.35; vec2 o = vec2(.20, -.02); vec2 q = vec2(x, v.y) - o; float c = cos(a), n = sin(a); q = vec2(q.x * c - q.y * n, q.x * n + q.y * c); if (k > 0.0) v.xy = vec2((q.x + o.x) * s, q.y + o.y);
	float t = smoothstep(-.35, -.95, v.y); v.z -= t * (.35 + .10 * sin(beat * .5 - t * 2.0)); v.x += t * .07 * sin(beat * .35 + t * 3.0); VERTEX = v; wp = (MODEL_MATRIX * vec4(v, 1.0)).xyz;
}
void fragment() {
	vec3 c = texture(tex, UV).rgb; vec3 n = FRONT_FACING ? NORMAL : -NORMAL; vec3 N = normalize((INV_VIEW_MATRIX * vec4(n, 0.0)).xyz); float nv = max(0.0, dot(n, VIEW)), rim = pow(1.0 - nv, 2.4), gold = smoothstep(.18, .42, c.r - c.b) * smoothstep(.45, .7, c.g); if (ghost > .01 && ign(FRAGCOORD.xy) < ghost) discard;
	matter(.45, .30, .55, .5); ALBEDO = c * clouds(wp); EMISSION = c * around(N, .9, .5) * 1.1 + c * fill_c * .5 + (sun_c * .2 + amb_u * .8) * rim * (.2 + c) + vec3(1.0, .74, .30) * gold * (.35 + .5 * night) + glow * (.25 + rim * 1.6); ROUGHNESS = 1.0; FOG = air(wp);
}

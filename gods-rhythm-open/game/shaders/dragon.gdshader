shader_type spatial; render_mode ambient_light_disabled, cull_disabled;
// something very old and very large: wet scales, a light behind the eyes, slow as the tide
#include "lit.gdshaderinc"
#include "sun.gdshaderinc"
uniform sampler2D tex : source_color, filter_linear_mipmap_anisotropic; uniform float bend = 1.0; uniform float talk = 0.0; uniform float eyes = 0.0; uniform float base = -.95; varying vec3 wp; varying float up_;
void vertex() { float y = VERTEX.y - base; up_ = y; float t = TIME; vec2 s = vec2(sin(t * .42) * .055 + sin(t * .91 + y * 1.6) * .018, sin(t * .33 + 1.0) * .035 + cos(t * .73 + y * 1.3) * .014) * bend * y * y * .5; VERTEX.xz += s; VERTEX.z += talk * .05 * smoothstep(1.1, 1.8, y) * sin(t * 6.0); VERTEX.y += sin(t * .55) * .012 * y * bend; wp = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz; }
void fragment() {
	vec3 c = texture(tex, UV).rgb; float l = lum(c), sat = max(c.r, max(c.g, c.b)) - min(c.r, min(c.g, c.b)); vec3 N = normalize((INV_VIEW_MATRIX * vec4(NORMAL, 0.0)).xyz); float nv = max(0.0, dot(NORMAL, VIEW)), rim = pow(1.0 - nv, 3.0); float ao = mix(.45, 1.0, smoothstep(-.6, .5, N.y)); float wetk = smoothstep(9.0, 0.0, wp.y) * .4 + .3; c *= mix(1.0, .62, wetk); float run = texture(noise_t, vec2(wp.x * .08 + wp.z * .08, wp.y * .03 + TIME * .22)).r; float w2 = smoothstep(.60, .78, run) * smoothstep(-.1, .5, abs(N.y) < .7 ? .5 : 0.0);
	float eye = smoothstep(.45, .85, c.g + c.b - c.r * 1.2) * smoothstep(.16, .4, sat) * smoothstep(1.1, 1.3, up_); matter(.25, 0.0, .34, 2.4); ALBEDO = c * 1.25 * clouds(wp); EMISSION = c * around(N, ao, .25) * 1.2 + c * fill_c * .6 + (sun_c * .30 + haze_c * .7 + amb_u) * rim * (.12 + c * .8) * smoothstep(-.4, .5, N.y) + haze_c * w2 * .10 + vec3(.25, 1.0, .95) * eye * eyes * (2.4 + sin(TIME * 2.0) * .6); ROUGHNESS = 1.0; FOG = air(wp); FOG.a *= .55;
}

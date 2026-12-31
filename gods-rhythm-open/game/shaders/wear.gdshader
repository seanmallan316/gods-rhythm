shader_type spatial; render_mode ambient_light_disabled, cull_disabled;
#include "lit.gdshaderinc"
#include "sun.gdshaderinc"
varying vec3 wp; varying vec3 op;
void vertex() { wp = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz; op = VERTEX; }
void fragment() { vec3 c = lin(COLOR.rgb); float gold = smoothstep(.45, .7, COLOR.r) * step(COLOR.b, .5); float w = texture(noise_t, UV + vec2(wp.x + wp.z, wp.y) * 9.0).r; vec3 n = NORMAL; if (!FRONT_FACING) n = -n; vec3 N = normalize((INV_VIEW_MATRIX * vec4(n, 0.0)).xyz); c *= mix(.80, 1.20, w); float ao = mix(.50, 1.0, smoothstep(-.5, .6, N.y)); float r = smoothstep(.45, 1.0, 1.0 - max(0.0, dot(n, VIEW))); matter(.35, 0.0, mix(.85, .35, gold), mix(.4, 4.0, gold)); if (gold > .3) { vec3 T = normalize(vec3(0.0, 1.0, .1)); l_an = normalize(T - n * dot(T, n)); } NORMAL = n; ALBEDO = c * mix(1.0, clouds(wp), 1.0 - mood.z); EMISSION = c * around(N, ao, .35) + c * fill_c * .6 + (min(sun_c, vec3(1.6)) * .20 + amb_u * .6) * r * r * (.2 + c) * smoothstep(-.3, .5, N.y); ROUGHNESS = 1.0; FOG = air(wp); }

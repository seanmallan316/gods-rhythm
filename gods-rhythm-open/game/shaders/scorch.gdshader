shader_type spatial; render_mode ambient_light_disabled, specular_disabled, shadows_disabled, depth_draw_never;
// burnt ground: black, with embers that go out one by one
#include "lit.gdshaderinc"
#include "sun.gdshaderinc"
uniform float heat = 1.0; uniform float grown = 1.0; varying vec3 wp;
void vertex() { wp = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz; }
void fragment() { float r = UV.x, n = texture(noise_t, wp.xz * .16).r, m = texture(noise_t, wp.xz * .9).g; float al = smoothstep(.12, .42, grown * 1.12 - r + (n - .5) * .55); vec3 c = mix(vec3(.018, .014, .012), vec3(.085, .070, .062), m); float g = smoothstep(.60, .74, m + .12 * sin(TIME * 1.7 + n * 30.0)) * heat; matter(.6, 0.0, .9, 0.0); NORMAL = normalize((VIEW_MATRIX * vec4(0.0, 1.0, 0.0, 0.0)).xyz); ALBEDO = c; EMISSION = c * around(vec3(0.0, 1.0, 0.0), .8, .3) + vec3(1.0, .28, .04) * g * 1.6; ROUGHNESS = 1.0; ALPHA = al * .93; FOG = air(wp); }

shader_type spatial; render_mode unshaded, cull_disabled, shadows_disabled, fog_disabled;
// inside: a tube round the eye, and the light of the other land at the end of it. UV.y: 0 behind, 1 at the end
#include "lit.gdshaderinc"
#include "way.gdshaderinc"
uniform float fly = 0.0; uniform float end = 0.0; uniform vec3 hue : source_color = vec3(1.0, .78, .42); uniform vec3 hue2 : source_color = vec3(.35, .70, 1.0); varying vec3 lp;
void vertex() { lp = VERTEX; }
void fragment() { float z = lp.z; vec3 c = throat(atan(lp.y, lp.x), z, fly, hue, hue2) * 1.25; float f = smoothstep(mix(95.0, 2.0, end * end), mix(190.0, 60.0, end), z); ALBEDO = mix(c, hue * 1.7 + vec3(.75, .72, .64), f); }

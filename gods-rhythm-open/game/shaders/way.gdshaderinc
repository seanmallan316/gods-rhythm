// between two shrines. worlds.webp holds what one sees from each of them, all round (tools/worlds.py): four across, five down
uniform sampler2D worlds : filter_linear, repeat_disable;
const vec3 WN[4] = { vec3(1.0, .30, .26), vec3(1.0, .74, .22), vec3(.28, .58, 1.0), vec3(.34, .86, .46) };
float wh(vec2 p) { return fract(sin(dot(p, vec2(127.1, 311.7))) * 43758.5453); }
vec2 wh2(vec2 p) { return fract(sin(vec2(dot(p, vec2(127.1, 311.7)), dot(p, vec2(269.5, 183.3)))) * 43758.5453); }
// the picture as light again: taken back through the film. u: round, v: from the zenith down
vec3 world_uv(vec2 q, float k) { q.x = clamp(fract(q.x), .0015, .9985); q.y = clamp(q.y, .006, .994); vec3 c = min(lin(textureLod(worlds, (vec2(mod(k, 4.0), floor(k * .25 + .001)) + q) * vec2(.25, .2), 0.0).rgb), vec3(.93)); vec3 a = 2.51 - 2.43 * c, b = .03 - .59 * c; return (-b + sqrt(b * b + .56 * a * c)) / (2.0 * a); }
vec3 world(vec3 d, float k) { return world_uv(vec2(atan(d.z, d.x) * .1591549, acos(clamp(d.y, -1.0, 1.0)) * .3183099), k) / pdx.y * mix(vec3(1.0), vec3(.10, .15, .30), night); }
// how the way winds. s: metres along it
vec2 bend(float s) { return vec2(sin(s * .021) * 9.0 + sin(s * .047 + 1.0) * 2.4, cos(s * .017) * 8.0 + sin(s * .039) * 2.6); }
vec2 bend_d(float s) { return vec2(cos(s * .021) * .189 + cos(s * .047 + 1.0) * .1128, sin(s * .017) * -.136 + cos(s * .039) * .1014); }

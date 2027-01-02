global uniform vec3 hero; global uniform vec3 cam_at; global uniform float night; global uniform float wet; global uniform vec3 wind; global uniform vec4 stir0; global uniform vec4 stir1; global uniform vec4 blast_c; global uniform sampler2D blast_t : filter_linear, repeat_disable; global uniform vec4 grey0; global uniform vec4 rift; global uniform vec4 pit0;
global uniform sampler2D height_map : filter_nearest, repeat_disable;
global uniform sampler2D slope_map : filter_linear_mipmap, repeat_disable;
global uniform sampler2D ground_map : filter_linear_mipmap, repeat_disable;
global uniform sampler2D ground2_map : filter_linear_mipmap, repeat_disable;
global uniform sampler2D wash_map : source_color, filter_linear_mipmap, repeat_disable;
global uniform sampler2D shade_map : filter_linear_mipmap, repeat_disable;
const float W_HALF = 3072.0; const float W_CELL = 2.0;
float h_at(ivec2 p) { vec2 q = texelFetch(height_map, clamp(p, ivec2(0), ivec2(3071)), 0).rg; return (q.r * 255.0 + q.g * 65280.0) / 65535.0 * 640.0 - 120.0; }
float h_lin(vec2 w) { vec2 p = (w + W_HALF) / W_CELL; ivec2 i = ivec2(floor(p)); vec2 f = p - vec2(i); return mix(mix(h_at(i), h_at(i + ivec2(1, 0)), f.x), mix(h_at(i + ivec2(0, 1)), h_at(i + ivec2(1, 1)), f.x), f.y); }
bool roofed(vec2 w) { vec2 q = w - vec2(-1034.0, 694.0); if (dot(q, q) < 3500.0) { float r = length(q); q = vec2(q.x * .58392 - q.y * .81181, q.x * .81181 + q.y * .58392); if (q.y < .3907 * r || r < 14.6 || abs(q.x) < 4.3 && q.y < 50.0) return true; } return abs(w.x + 2330.0) < 15.6 && abs(w.y + 582.0) < 12.6 || distance(w, vec2(2330.0, -1866.0)) < 29.5; }
vec2 w_uv(vec2 w) { return (w + W_HALF + 1.0) / (W_HALF * 2.0); }
// how much of the ground here was torn open: rift is where, how wide, and ten plus the way it runs
float cleft(vec2 w) { float pt = pit0.z > .5 ? smoothstep(pit0.z * 1.22, pit0.z * .92, distance(w, pit0.xy)) : 0.0; /* a star fell here */ if (rift.w < 5.0) return pt; vec2 d = w - rift.xy; if (dot(d, d) > 2500.0) return pt; float a = rift.w - 10.0, u = d.x * sin(a) + d.y * cos(a), v = d.x * cos(a) - d.y * sin(a); return max(pt, smoothstep(10.5, 6.5, abs(v) + max(0.0, -20.0 - u) * .28) * smoothstep(-37.0, -29.0, u) * smoothstep(24.0, 18.0, u)); }
float hash12(vec2 p) { vec3 q = fract(vec3(p.xyx) * .1031); q += dot(q, q.yzx + 33.33); return fract((q.x + q.y) * q.z); }
float noise2(vec2 p) { vec2 i = floor(p), f = fract(p); f = f * f * (3.0 - 2.0 * f); return mix(mix(hash12(i), hash12(i + vec2(1, 0)), f.x), mix(hash12(i + vec2(0, 1)), hash12(i + vec2(1, 1)), f.x), f.y); }
// lands that lost their song are drained of colour until it comes back
vec3 drained(vec3 c, vec3 w) { float gd = distance(w.xz, grey0.xz), k = grey0.w > 0.0 ? 1.0 - smoothstep(grey0.w * .82, grey0.w, gd) : grey0.w < 0.0 ? smoothstep(-grey0.w * .70, -grey0.w, gd) : 0.0; return mix(c, vec3(dot(c, vec3(.3, .55, .15))) * vec3(.86, .92, 1.06), k * .88); }
// wind.y: how far the air has travelled so far, so that a rising storm never makes the gusts jump
vec3 gust(vec2 p, float t) { vec2 run = vec2(1.0, .42) * wind.y; float a = noise2(p * .021 - run * .34), b = noise2(p * .09 - run * .95); return vec3(wind.x, 0.0, wind.z) * (a * a * 1.5 + b * .35 + .12); }
// a wall of wind from a stroke of great wings or a heavy foot runs outward over the land, bends everything over as it passes and leaves it shaking (scripts/blast.gd draws it on a small picture of the land; blast_c: its middle, half its width, is there any wind)
vec3 blasted(vec3 p) { if (blast_c.w < .5) return vec3(0.0); vec2 u = (p.xz - blast_c.xy) / (2.0 * blast_c.z) + .5, e = abs(u - .5); if (max(e.x, e.y) > .495) return vec3(0.0); vec2 v = (textureLod(blast_t, u, 0.0).rg - .50196) * 6.0; float l = length(v); return vec3(v.x, -l * .16, v.y) + vec3(sin(TIME * 21.0 + p.y * 3.1 + p.x * 2.3), sin(TIME * 26.0 + p.z * 2.7), cos(TIME * 23.0 + p.x * 3.3 + p.y * 2.0)) * l * .11; }
vec3 stirred(vec3 p) { vec3 o = vec3(0.0); for (int i = 0; i < 2; i++) { vec4 s = i == 0 ? stir0 : stir1; float d = distance(p, s.xyz); float r = max(s.w * 2.4, .01); if (s.w > .01 && d < r) o += normalize(p - s.xyz + vec3(0.0, .01, 0.0)) * (1.0 - d / r) * s.w * .55; } return o; }
vec3 shoved(vec3 p) { return blasted(p) + stirred(p); }
// a tree bends from the root: trunk and crown by one and the same curve, so that they stay together; only the leaves tremble on their own. base: where it stands, p: the place on it
vec3 bowed(vec3 base, vec3 p) { if (blast_c.w < .5) return vec3(0.0); vec2 u = (base.xz - blast_c.xy) / (2.0 * blast_c.z) + .5, e = abs(u - .5); if (max(e.x, e.y) > .495) return vec3(0.0); vec2 v = (textureLod(blast_t, u, 0.0).rg - .50196) * 9.0; float l = length(v), h = max(p.y - base.y, 0.0), s = min(h * (h + 6.0) / 110.0, 1.3); return vec3(v.x, -l * .22 * s, v.y) * s; }
vec3 trembling(vec3 base, vec3 p) { if (blast_c.w < .5) return vec3(0.0); vec2 u = (base.xz - blast_c.xy) / (2.0 * blast_c.z) + .5, e = abs(u - .5); if (max(e.x, e.y) > .495) return vec3(0.0); float l = length(textureLod(blast_t, u, 0.0).rg - .50196) * 5.0; return vec3(sin(TIME * 21.0 + p.y * 3.1 + p.x * 2.3), sin(TIME * 26.0 + p.z * 2.7), cos(TIME * 23.0 + p.x * 3.3 + p.y * 2.0)) * l * .15; }
// what has walked here a moment ago (scripts/press.gd): which way the stalks were pushed, and how far down
global uniform sampler2D press_t : filter_linear, repeat_enable;
vec3 pressed(vec3 o) { vec2 d = abs(o.xz - hero.xz); float e = max(d.x, d.y); if (e > 21.0 || abs(o.y - hero.y) > 7.0) return vec3(0.0); vec4 q = textureLod(press_t, o.xz / 48.0, 0.0); float b = max(0.0, q.b - .05) / .95; vec2 v = (q.rg - .502) * 2.0; b = 1.0 - (1.0 - b) * (1.0 - b) * (1.0 - b * .5); return vec3(v / (length(v) + .12), b * smoothstep(21.0, 18.0, e)); }

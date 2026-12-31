shader_type spatial; render_mode ambient_light_disabled, specular_disabled, cull_disabled, shadows_disabled;
// everything small that covers the ground: each kind asks the land where it may grow
#include "lit.gdshaderinc"
#include "sun.gdshaderinc"
uniform int kind = 0; uniform float reach = 46.0; uniform vec4 likes = vec4(1.0, 0.0, 0.0, 0.0); uniform vec4 likes2 = vec4(0.0); uniform vec2 band = vec2(1.6, 900.0); uniform float thick = 1.0; uniform float patchy = .5; uniform float sway = 1.0; uniform sampler2D leaf : source_color, filter_linear_mipmap, repeat_disable; uniform sampler2DArray surf : source_color, filter_linear_mipmap, repeat_enable; uniform float cell = 8.0; uniform float seed = 0.0; uniform float steep_ok = 0.0;
varying vec3 col; varying vec3 wp; varying float lay; varying vec3 lp; varying float up_;
const vec3 FL[5] = { vec3(1.0, .42, .52), vec3(1.0, .82, .26), vec3(.62, .55, 1.0), vec3(1.0), vec3(1.0, .60, .28) };
const vec3 RF[4] = { vec3(1.1, .9, 1.1), vec3(1.15, 1.0, .8), vec3(.7, .85, 1.3), vec3(.8, 1.2, 1.1) };
// likes: grass, fallen leaves, snow, sand.  likes2: path, cobble, canyon, dark land
void vertex() {
	vec3 o = MODEL_MATRIX[3].xyz; vec2 w = o.xz; vec2 uv = w_uv(w); vec4 G = textureLod(ground_map, uv, 0.0); vec3 H = textureLod(ground2_map, uv, 0.0).rgb; vec3 sl = textureLod(slope_map, uv, 0.0).rgb, sd = textureLod(shade_map, uv, 0.0).rgb; float h = h_lin(w), d = distance(vec3(w.x, h, w.y), cam_at), r = hash12(w * 1.7 + seed), r2 = hash12(w * 3.1 + seed + 5.0);
	float lit = max(G.g, sd.g * .8), snow = smoothstep(.25, .6, G.b), sand = smoothstep(.3, .6, G.a), path = max(smoothstep(.3, .6, G.r), cleft(w)), cob = smoothstep(.25, .5, H.b); float gr = (1.0 - lit * .8) * (1.0 - snow) * (1.0 - sand) * (1.0 - path) * (1.0 - cob);
	float k = gr * likes.x + lit * (1.0 - snow) * (1.0 - path) * likes.y + snow * likes.z + sand * (1.0 - snow) * (1.0 - H.r) * likes.w + path * (1.0 - cob) * likes2.x + cob * likes2.y * step(.3, r2) + H.r * likes2.z + clamp(H.g, 0.0, 1.0) * likes2.w; if (likes2.w <= 0.0) k *= 1.0 - .8 * clamp(H.g, 0.0, 1.0); if (band.y < 1.0) k = 1.0;
	float field = noise2(w * .035 + seed) * .55 + noise2(w * .15 + seed * 2.0) * .45; k *= smoothstep(patchy - .22, patchy + .16, field + (r2 - .5) * .22); k *= max(smoothstep(.70, .84, sl.b), steep_ok); k *= smoothstep(band.x, band.x + .9, h) * (band.y > 1.0 ? smoothstep(band.y, band.y * .8, h) : smoothstep(band.y, band.y - .8, h)); float keep = step(r, k * thick) * smoothstep(reach, reach * .74, d + r2 * reach * .12);
	keep *= roofed(w) ? 0.0 : 1.0; float s = keep * (.60 + .55 * field + .25 * r2); vec3 v = mat3(MODEL_MATRIX) * VERTEX; float ht = max(VERTEX.y, 0.0); up_ = clamp(ht / (kind == 0 ? .75 : kind == 1 ? .9 : .6), 0.0, 1.2); if (kind == 0 || kind == 1 || kind == 2) v.y *= s * (kind == 0 ? .72 + field * .75 : 1.0); else v *= s; if (kind != 0) v.xz *= mix(.4, 1.0, step(.05, s)) * (kind == 1 || kind == 2 ? s : 1.0);
	vec3 g = band.y < 1.0 ? vec3(sin(TIME * .8 + w.x * .3), 0.0, cos(TIME * .7 + w.y * .3)) * .9 : gust(w, TIME); vec2 dh = w + v.xz - hero.xz; float l = length(dh); float push = smoothstep(1.05, .1, l) * step(abs(h - hero.y), 1.4) * step(.01, sway); v += g * up_ * up_ * .40 * s * sway; v.xz += dh / max(l, .05) * push * up_ * .5; v.y *= 1.0 - push * .55 * up_;
	vec3 n0 = normalize(vec3(sl.r * 2.0 - 1.0, max(sl.b, .1), sl.g * 2.0 - 1.0)); if (kind >= 3) v.y -= (v.x * n0.x + v.z * n0.z) / max(n0.y, .3); wp = vec3(w.x, h - (kind == 0 ? .05 : .02), w.y) + v; if (keep < .02) wp = vec3(w.x, h - 4.0, w.y);
	vec3 ws = textureLod(wash_map, uv, 0.0).rgb; float t1 = noise2(w * .32 + 4.0), t2 = noise2(w * .07 + 9.0); lay = UV2.x; lp = VERTEX;
	if (kind == 0) { vec3 cool = vec3(.62, .92, .78), warm = vec3(1.34, 1.12, .56); col = ws * mix(cool, warm, t1 * .55 + t2 * .45 + (r - .5) * .35) * mix(.26, 1.42, smoothstep(-.05, 1.0, up_)) * (.86 + r2 * .3) * (1.0 + length(g) * up_ * .22); }
	else if (kind == 1) { col = mix(vec3(1.0), ws * 2.6, .72) * mix(.55, 1.15, up_) * (.85 + r2 * .3); if (snow > .2) col = mix(col, vec3(1.0, .86, .58), .85); if (H.g > .3) col = vec3(.62, .44, .95) * mix(.6, 1.2, up_); if (H.r > .3 || lit > .5 && r2 > .6) col = mix(col, vec3(1.05, .82, .42), .7); }
	else if (kind == 2) col = FL[int(noise2(w * .05 + 9.0) * 4.0 + r * .99)];
	else if (kind == 7) { col = r2 < .6 ? RF[int(noise2(w * .09) * 3.0 + r * .99)] * mix(.6, 1.3, up_) : vec3(.8, 1.2, .9) * mix(.5, 1.2, up_); }
	else { col = COLOR.rgb; if (kind == 4) { col *= mix(vec3(.80, .78, .74), vec3(.95, .56, .38), H.r); col = mix(col, vec3(.55, .46, .72) * COLOR.rgb, clamp(H.g, 0.0, 1.0)); } if (kind == 3) col *= mix(vec3(1.0), ws * 2.4, .5) * (.8 + r2 * .4); if (kind == 5) col *= .75 + .5 * r2; }
	col *= 1.0 - sd.r * vec3(.50, .44, .32) * (kind == 2 ? .5 : 1.0); VERTEX = (inverse(MODEL_MATRIX) * vec4(wp, 1.0)).xyz; if (kind <= 2) NORMAL = normalize((inverse(MODEL_MATRIX) * vec4(normalize(n0 + g * .3 * up_ + vec3(r - .5, 0.0, r2 - .5) * .5), 0.0)).xyz);
	if (kind == 1) { float c = r2 < .45 ? 0.0 : r2 < .8 ? 1.0 : 2.0; if (H.r > .3 || snow > .2) c = 2.0; UV = vec2((UV.x + c) * .25, (UV.y + 2.0) * .25); } else if (kind == 7) UV = vec2((UV.x + (r2 < .3 ? 0.0 : r2 < .6 ? 1.0 : 2.0)) * .25, (UV.y + 3.0) * .25); else if (kind == 6) UV = vec2((UV.x + 3.0) * .25, (UV.y + 1.0) * .25);
}
void fragment() {
	vec3 c = col; if (kind == 1 || kind == 2 || kind == 6 || kind == 7) { vec4 q = texture(leaf, UV); if (q.a < .45) discard; float s = max(q.r, max(q.g, q.b)) - min(q.r, min(q.g, q.b)); c = kind == 2 ? mix(q.rgb * col * 1.1, q.rgb * .9, smoothstep(.14, .3, s)) : q.rgb * col * 1.12; }
	else if (kind == 4 && lay > -.5) { vec3 a = abs(normalize(cross(dFdx(lp), dFdy(lp)))); vec2 q = a.y > .6 ? lp.xz : a.x > a.z ? lp.zy : lp.xy; c *= texture(surf, vec3(q * 1.3, lay)).rgb * 1.15; }
	if (!FRONT_FACING) NORMAL = -NORMAL; c = drained(clamp(c, 0.0, 1.0), wp); vec3 N = normalize((INV_VIEW_MATRIX * vec4(NORMAL, 0.0)).xyz); matter(kind <= 3 ? .6 : .2, kind <= 3 ? .4 : 0.0, .8, 0.0); ALBEDO = c * clouds(wp); EMISSION = c * around(N, .85, .3); ROUGHNESS = 1.0; FOG = air(wp);
}

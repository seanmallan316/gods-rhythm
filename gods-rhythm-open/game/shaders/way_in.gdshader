shader_type spatial; render_mode unshaded, cull_disabled, shadows_disabled, fog_disabled;
// inside: space drawn out into a throat that winds. Lands and hours run together along its walls, splinters of places hang before them, and waves of bent light go through it all
#include "lit.gdshaderinc"
#include "way.gdshaderinc"
uniform float fly = 0.0; uniform float end = 0.0; uniform float rush = 1.0; uniform float land = 0.0; uniform float from_ = 0.0; uniform vec3 hue : source_color = vec3(1.0, .78, .42); uniform vec3 hue2 : source_color = vec3(.35, .70, 1.0); varying vec3 lp; varying float seen;
void vertex() {
	lp = VERTEX; float z = VERTEX.z; vec2 o = (bend(fly + z) - bend(fly) - bend_d(fly) * z) * smoothstep(0.0, 26.0, z); float wv = 1.0 + .13 * sin((z + fly) * .11) * smoothstep(6.0, 30.0, z) + .10 * sin((z + fly) * .043 + 1.0) * smoothstep(6.0, 30.0, z); VERTEX.xy = VERTEX.xy * wv + o; seen = z;
}
void fragment() {
	float z = lp.z, Z = z + fly, T = TIME, a = atan(lp.y, lp.x) * .1591549; float wk = fract(Z * .0165 - T * .22), rp = smoothstep(.10, .0, abs(wk - .5)), tw = Z * .0042 + .09 * sin(Z * .019); float t = a + tw + rp * (wk - .5) * .28;
	float nr = smoothstep(150.0, 40.0, z); float n = textureLod(noise_t, vec2(t * 2.0, Z * .0075), 0.0).r, m = textureLod(noise_t, vec2(t * 3.0 + n * .55, Z * .017 + n * .4), 0.0).g, f = textureLod(noise_t, vec2(t * 7.0 + m * .5, Z * .030 + n * .6), 0.0).b, f2 = textureLod(noise_t, vec2(t * 13.0 - m * .4, Z * .052), 0.0).r;
	vec3 c = mix(vec3(.004, .007, .030), mix(hue2 * .16, vec3(.10, .035, .20), m), smoothstep(.34, .70, n)); float fl = smoothstep(.50, .80, f * .6 + n * .4), fm = pow(max(0.0, 1.0 - abs(m - .5) * 3.0), 7.0);
	// the two lands, drawn out like wet paint
	float k = smoothstep(.15, .75, end + (n - .5) * .5), zz = abs(fract(Z * .0031) * 2.0 - 1.0); vec2 su = vec2(t * 1.0, mix(.20, .80, zz)); vec3 sm = mix(world_uv(su, from_), world_uv(su + vec2(.3, 0.0), land), k); float hour = .5 + .5 * sin(Z * .027 + n * 2.0); sm *= mix(vec3(.10, .16, .40), vec3(1.15, .98, .80), hour); c = mix(c, sm * sm * 1.1, smoothstep(.42, .66, f * .5 + m * .5) * .72);
	vec3 h3 = mix(hue2, hue, smoothstep(.35, .65, n)); c += h3 * h3 * fl * .55 + h3 * fm * .60 + mix(h3, vec3(1.0, .95, .88), .6) * pow(fm, 4.0) * .9;
	// stars: points when time stands still, threads of light when he falls
	for (int i = 0; i < 2; i++) { float K = i == 0 ? 54.0 : 108.0, Ls = mix(.42, 7.5, rush) * (i == 0 ? 1.0 : .6), wd = mix(.16, .24, rush), ln = mix(.34, .5, rush); vec2 q = vec2((a + tw * .7) * K, Z / Ls), id = floor(q); id.x = mod(id.x, K); vec2 rr = wh2(id + float(i) * 17.0); vec2 p = fract(q) - vec2(.3 + .4 * rr.y, .5); float s = smoothstep(wd * .5, .0, abs(p.x)) * smoothstep(ln, .0, abs(p.y)) * step(.86, rr.x); c += mix(vec3(.72, .86, 1.0), vec3(1.0, .82, .52), step(.94, rr.x)) * s * s * s * (1.0 + 2.4 * rr.y) * 1.3; }
	// splinters of other places and other hours
	vec2 g = vec2((a + tw * 1.35) * 9.0, Z * .125), gi = floor(g), gf = fract(g), bi = vec2(0.0), bo = vec2(0.0); float d1 = 9.0, d2 = 9.0; for (int y = -1; y <= 1; y++) for (int x = -1; x <= 1; x++) { vec2 o = vec2(float(x), float(y)), id = gi + o; id.x = mod(id.x, 9.0); vec2 w = o + .15 + .7 * wh2(id) - gf; float dd = dot(w, w); if (dd < d1) { d2 = d1; d1 = dd; bi = id; bo = w; } else if (dd < d2) d2 = dd; }
	float ed = sqrt(d2) - sqrt(d1), on = step(.58, wh(bi + 3.7)) * nr * smoothstep(-2.0, 5.0, z); if (on > .0) { vec2 rr = wh2(bi + 9.1); vec2 tl = (wh2(bi + 5.5) - .5) * .05; vec3 v = world_uv(vec2(rr.x + bo.x * -.20 + tl.x, .47 + bo.y * .27 + tl.y * sin(T * .8 + rr.y * 9.0) * 2.0), floor(rr.y * 19.99)); float hr = wh(bi + 1.3); v *= hr < .40 ? vec3(1.25) : hr < .7 ? vec3(1.7, .86, .48) : vec3(.20, .34, .85); float in_ = smoothstep(.035, .06, ed), vg = .55 + .45 * smoothstep(.06, .45, ed); c *= 1.0 - .5 * on * smoothstep(.0, .035, ed); c = mix(c, v * vg * .95, in_ * .94 * on); c += mix(hue2, hue, rr.x) * smoothstep(.055, .040, ed) * smoothstep(.018, .034, ed) * .85 * on; c += vec3(1.0) * pow(max(0.0, sin(rr.x * 40.0 + Z * .5 + bo.y * 3.0)), 30.0) * .12 * in_ * on; }
	c *= 1.0 + rp * .8; c += mix(hue, hue2, wk) * rp * .05; c *= mix(.35, 1.0, smoothstep(-8.0, 6.0, z)); float fog = smoothstep(mix(70.0, 20.0, end), mix(200.0, 130.0, end), z); ALBEDO = mix(c * 1.05, mix(hue, vec3(1.0, .96, .88), .35) * mix(.55, 1.4, end), fog * fog) * (.9 / pdx.y);
}

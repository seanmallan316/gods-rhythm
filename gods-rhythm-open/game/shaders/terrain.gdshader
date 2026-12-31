shader_type spatial; render_mode ambient_light_disabled, specular_disabled, cull_back;
#include "lit.gdshaderinc"
#include "sun.gdshaderinc"
uniform sampler2DArray surf : source_color, filter_linear_mipmap_anisotropic, repeat_enable; uniform sampler2DArray surf_n : filter_linear_mipmap_anisotropic, repeat_enable; uniform float fine = 1.0;
varying vec3 wp;
// small rises that only the near ground shows
float micro(vec2 w, float d) {
	float k = smoothstep(46.0, 22.0, d) * fine; if (k < .01 || roofed(w)) return 0.0; vec2 uv = w_uv(w); vec4 G = textureLod(ground_map, uv, 0.0); float cob = textureLod(ground2_map, uv, 0.0).b;
	float m = (noise2(w * .9) - .5) * .17 + (noise2(w * 2.3 + 5.0) - .5) * .085; m *= 1.0 - .55 * smoothstep(.3, .7, G.r); m += smoothstep(.3, .6, cob) * (textureLod(surf_n, vec3(w * .27, 15.0), 1.0).b - .5) * .10; m += smoothstep(.5, .9, G.b) * (noise2(w * .35) - .4) * .22; return (m - .02) * k;
}
void vertex() {
	vec3 o = MODEL_MATRIX[3].xyz; float s = length(MODEL_MATRIX[0].xyz); vec2 g = VERTEX.xz * 24.0; float r = 36.0 * s / 12.0; vec2 w = o.xz + VERTEX.xz * s; float d = distance(vec3(w.x, h_at(ivec2(round((w + W_HALF) / W_CELL))), w.y), cam_at);
	float k = s > 1500.0 ? 0.0 : smoothstep(r * .72, r * .98, d); vec2 f = fract(g * .5 + .001); vec2 m = step(.4, f); vec2 w2 = o.xz + (g - m) / 24.0 * s; float h = mix(h_lin(w) + micro(w, d), h_lin(w2) + micro(w2, d), k); w = mix(w, w2, k);
	wp = vec3(w.x, h, w.y); VERTEX = (inverse(MODEL_MATRIX) * vec4(wp, 1.0)).xyz; vec3 sl0 = textureLod(slope_map, w_uv(w), 0.0).rgb; NORMAL = normalize(vec3(sl0.r * 2.0 - 1.0, max(sl0.b, .1), sl0.g * 2.0 - 1.0));
}
struct Lay { vec3 c; vec3 n; };   // colour, and slope x, slope z, height
Lay lay(float l, vec2 w, float sc, float nr) {
	vec2 p = w * sc; vec3 a = texture(surf, vec3(p, l)).rgb, na = texture(surf_n, vec3(p, l)).rgb; vec2 q = mat2(vec2(.80, .60), vec2(-.60, .80)) * w * sc * .41 + 7.3; float mx = smoothstep(.35, .65, noise2(w * .12 + l)); vec3 b = texture(surf, vec3(q, l)).rgb, nb = texture(surf_n, vec3(q, l)).rgb; float t = mx * .65 * nr + (1.0 - nr) * .55; if (l == 15.0 || l == 4.0) t *= .0; Lay o; o.c = mix(a, b, t); o.n = mix(na, nb, t); return o;
}
void fragment() {
	vec2 uv = w_uv(wp.xz); vec3 sl = texture(slope_map, uv).rgb; vec3 n = normalize(vec3(sl.r * 2.0 - 1.0, max(sl.b, .05), sl.g * 2.0 - 1.0)); vec4 G = texture(ground_map, uv); vec3 H = texture(ground2_map, uv).rgb; vec3 wash = texture(wash_map, uv).rgb; vec3 sd = texture(shade_map, uv).rgb; float D = distance(wp, cam_at), nr = smoothstep(70.0, 14.0, D), far = smoothstep(50.0, 300.0, D); vec3 V = normalize(cam_at - wp);
	float v1 = noise2(wp.xz * .045), v2 = noise2(wp.xz * .23), v3 = noise2(wp.xz * 1.1), v4 = noise2(wp.xz * 3.7);
	float steep = smoothstep(.83, .70, n.y + (v2 - .5) * .12 + (v3 - .5) * .05); float path = smoothstep(.34, .66, G.r + (v2 - .5) * .42 + (v3 - .5) * .2), lit = smoothstep(.25, .75, max(G.g, sd.g * .8) + (v2 - .5) * .6 + (v3 - .5) * .2), snow = smoothstep(.32, .68, G.b + (v2 - .5) * .30 + (v3 - .5) * .12), sand = smoothstep(.36, .62, G.a + (v2 - .5) * .24 + (v3 - .5) * .1), cob = smoothstep(.30, .62, H.b + (v1 - .5) * .3 + (v3 - .5) * .22); float bare = smoothstep(.70, .80, noise2(wp.xz * .085 + 20.0) * .6 + v3 * .4) * (1.0 - lit) * .8;
	float base = 0.0, over = -1.0, w = 0.0; if (lit > .5) { base = 13.0; over = 0.0; w = 1.0 - lit; } else if (lit > .03) { over = 13.0; w = lit; } if (bare > .05 && base == 0.0) { over = 2.0; w = max(w, bare); }
	if (sand > .02) { if (sand > .97) { base = 1.0; over = 18.0; w = smoothstep(.55, .8, v2) * .8; } else { over = 1.0; w = sand; } } if (path > .02) { if (path > .97) { base = 2.0; over = 18.0; w = smoothstep(.5, .85, v2) * .5; } else { over = 2.0; w = path; } } if (cob > .02) { if (cob > .97) { base = 15.0; over = -1.0; } else { over = 15.0; w = cob; } } if (snow > .02) { if (snow > .98) { base = 5.0; over = -1.0; } else { over = 5.0; w = snow; } }
	// look a little past the raised parts, as an eye does
	vec2 px = V.xz / max(V.y, .28); float sc = .30; float h0 = texture(surf_n, vec3(wp.xz * sc, base)).b; vec2 P = wp.xz - px * (.5 - h0) * mix(.11, .05, cob) * nr; Lay A = lay(base, P, sc, nr); vec3 c = A.c; vec3 nm = A.n;
	vec3 gt = wash * mix(vec3(.58, .74, .80), vec3(1.22, 1.10, .74), v2 * .65 + v3 * .35) * mix(.80, 1.18, v1); if (base == 0.0) c = (dot(c, vec3(.3, .6, .1)) * 2.9 + .16) * gt; else if (base == 13.0) c *= mix(vec3(1.35, 1.25, 1.1), wash * 3.0, .40);
	vec3 ds = vec3(1.10, .64, .42); if (base == 1.0) c *= mix(vec3(1.0), ds, H.r);
	if (over >= 0.0 && w > .01) { Lay B = lay(over, P, sc * 1.07, nr); vec3 q = B.c; if (over == 0.0) q = (dot(q, vec3(.3, .6, .1)) * 2.9 + .16) * gt; else if (over == 13.0) q *= mix(vec3(1.35, 1.25, 1.1), wash * 3.0, .40); else if (over == 1.0) q *= mix(vec3(1.0), ds, H.r); else if (over == 2.0 && base == 0.0) q *= vec3(1.0, .96, .86); float k = smoothstep(-.10, .10, (w - .5) * 1.25 + (B.n.b - nm.b) * .55); float edge = 1.0 - abs(k * 2.0 - 1.0); c = mix(c, q, k) * (1.0 - edge * .16); nm = mix(nm, B.n, k); }
	// hollows hold the dark, tops catch the light
	float hgt = nm.b; float cb = cob * (1.0 - snow); c *= mix(1.0, mix(mix(.50, .72, cb), mix(1.30, 1.14, cb), smoothstep(.12, .85, hgt)), .85 * nr + .15); vec3 bump = vec3(nm.r - .5, 0.0, .5 - nm.g) * mix(2.6, 1.5, cb); bump += vec3(v3 - noise2(wp.xz * 1.1 + vec2(.35, 0.0)), 0.0, v3 - noise2(wp.xz * 1.1 + vec2(0.0, .35))) * .9 * (1.0 - cob * .7);
	// wind writes in snow and sand: ripples, drifts, a glitter of crystals
	{ float sn = snow * (1.0 - steep), sa = max(sand * (1.0 - snow), 0.0) * (1.0 - path) * (1.0 - steep); if (sn + sa > .02) { float wv = noise2(wp.xz * .14) * 5.0 + noise2(wp.xz * .6) * 1.3; vec2 dr = normalize(vec2(.8, .6)); float ph = dot(wp.xz, dr) * mix(7.5, 2.6, sn) + wv * mix(1.0, 1.6, sn); float rp = sin(ph) * .5 + .5; rp = pow(rp, 1.6); float am = smoothstep(.25, .7, noise2(wp.xz * .09 + 31.0)) * nr; float f = (sn + sa) * am; c *= mix(1.0, mix(.80, 1.12, rp), f); bump += vec3(dr.x, 0.0, dr.y) * -cos(ph) * .55 * f; if (sn > .3) { c = mix(c, c * vec3(.72, .83, 1.06), smoothstep(.55, .25, noise2(wp.xz * .22 + 3.0) * .6 + v3 * .4) * .65 * sn); float gt2 = step(.9965, hash12(floor(wp.xz * 26.0) + floor(cam_at.xz * 2.0))); c += gt2 * .8 * nr * sn * (1.0 - night); } } }
	if (steep > .01) {
		vec3 a = abs(n); a.y *= .35; bool xz = a.x > a.z; vec2 q0 = (xz ? wp.zy : wp.xy); vec2 q = q0 * .13 + v1 * .12, q2 = q0 * .47; float L = H.g > .4 ? 9.0 : 17.0; vec3 r1 = texture(surf, vec3(q, L)).rgb, r2 = texture(surf, vec3(q2, L)).rgb; vec3 rn = texture(surf_n, vec3(q, L)).rgb, rm = texture(surf_n, vec3(q2, L)).rgb; vec3 r = r1 * mix(vec3(1.0), r2 * 2.1, .6 * nr + .2); float ch = rn.b * .55 + rm.b * .45; r *= mix(.42, 1.42, smoothstep(.2, .8, ch));
		float ly = wp.y + v1 * 5.0 + v2 * 1.6; float strat = sin(ly * .62) * .5 + .5, crack = smoothstep(.10, .0, abs(fract(ly * .23 + v2 * .2) - .5) - .02) * .5; r *= 1.0 - crack * .55; r *= mix(vec3(1.0), mix(vec3(.92, .44, .28), vec3(1.36, .86, .56), strat), H.r) * mix(.84, 1.12, strat * (1.0 - H.r) + H.r * .5); vec3 mossc = wash * (.7 + .7 * v4); r = mix(r, mossc, smoothstep(.52, .72, v2 * .6 + v3 * .4 + n.y * .30) * .75 * (1.0 - H.r) * (1.0 - snow)); r = mix(r, vec3(.86, .92, 1.04), snow * smoothstep(.35, .7, n.y + (ch - .5) * .5) * .9);
		float k = smoothstep(.0, .45, steep + (ch - .5) * .7); c = mix(c, r, k); vec2 rb = (rn.rg - .5) * 2.0 + (rm.rg - .5) * 1.6 * nr; bump = mix(bump, xz ? vec3(0.0, -rb.y, rb.x) : vec3(rb.x, -rb.y, 0.0), k);
	}
	if (wp.y < 1.4) { float ws = smoothstep(1.4, .1, wp.y + (v2 - .5) * .5); c *= mix(vec3(1.0), vec3(.62, .60, .66), ws); if (wp.y < 0.0) { Lay R = lay(19.0, wp.xz, .16, nr); c = mix(c, R.c * vec3(.95, 1.05, 1.0) * mix(.55, 1.3, R.n.b), smoothstep(-.8, -4.0, wp.y + (v2 - .5) * 3.0) * .75); } float ca = pow(1.0 - abs(noise2(wp.xz * .9 + TIME * .45) - noise2(wp.xz * .9 - TIME * .4 + 7.0)), 9.0); c += c * ca * 1.2 * smoothstep(-.3, -2.0, wp.y) * smoothstep(-28.0, -4.0, wp.y) * (1.0 - night); }
	if (base == 0.0 && w < .5) { float m = noise2(wp.xz * .55) * .45 + noise2(wp.xz * 1.9) * .55; c = mix(c, wash * mix(vec3(.40, .50, .50), vec3(1.22, 1.14, .82), m), far * .6 * (1.0 - steep)); }
	{ float big = noise2(wp.xz * .011 + 3.0), mid = noise2(wp.xz * .06 + 8.0); c *= mix(vec3(.72, .82, .98), vec3(1.12, 1.05, .88), big * .55 + mid * .45); } c *= 1.0 - sd.r * vec3(.60, .52, .36); c *= 1.0 + sd.b * .22; c *= 1.0 - wet * .28;
	c = drained(clamp(c, 0.0, 1.0), wp); vec3 nn = normalize(n + bump * mix(1.0, .25, far)); float ao = mix(1.0, mix(.45, 1.0, smoothstep(.1, .7, hgt)), .6 * nr + .2) * (1.0 - sd.r * .35); matter(.10, 0.0, .9, 0.0); NORMAL = normalize((VIEW_MATRIX * vec4(nn, 0.0)).xyz); ALBEDO = c * clouds(wp); ROUGHNESS = 1.0;
	float gl = pow(max(dot(reflect(-V, nn), sun_d), 0.0), 18.0); EMISSION = c * around(nn, ao, .1) + c * sun_c * gl * (snow * .30 + wet * .5 + step(base, 1.5) * step(.5, base) * .12) * nr; FOG = air(wp);
}

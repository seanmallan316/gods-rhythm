shader_type spatial; render_mode ambient_light_disabled, specular_disabled, cull_back;
// Roads that are old: stones laid in rows along every bend (tools/paving.py), sunk, worn, two tracks where wagon wheels have run, earth and grass between them, and at the edges they get lost in the meadow.
#include "lit.gdshaderinc"
#include "sun.gdshaderinc"
uniform sampler2DArray road_n : filter_linear_mipmap_anisotropic, repeat_enable; uniform sampler2DArray road_c : filter_linear_mipmap_anisotropic, repeat_enable; uniform sampler2DArray surf : source_color, filter_linear_mipmap, repeat_enable; uniform float fine = 1.0; uniform float reach = 150.0; uniform float stand = 30.0; uniform vec2 focus = vec2(0.0);
varying vec3 wp; varying vec4 rv; varying vec4 tn; varying flat vec4 st; varying vec2 gw_; // rv: across, along, which way it runs.  tn: colour of the stone, how much grows.  st: paving, what fills the gaps, how high, moss
const float AMP = .080; const float HW = 2.30;
float ruts(vec2 r) { float a = (abs(r.x) - .84) / .21; return exp(-a * a) * smoothstep(.22, .55, noise2(vec2(r.y * .06, sign(r.x) * 3.0 + 9.0))); }
void vertex() {
	vec2 w = MODEL_MATRIX[3].xz + VERTEX.xz; rv = vec4(UV, UV2); tn = vec4(lin(COLOR.rgb) * 1.12, COLOR.a); st = CUSTOM0; float d = distance(vec3(w.x, cam_at.y, w.y), cam_at), nr = smoothstep(40.0, 16.0, d) * fine; float g = smoothstep(stand, stand * .70, distance(w, focus)); gw_ = vec2(g, VERTEX.y); float y = h_lin(w); if (nr > .01) y += (textureLod(road_n, vec3(UV.x / 4.8 + .5, UV.y / 9.6, st.x), 3.5).b - .35) * .05 * nr; y -= ruts(UV) * .030 * nr - mix(.10, .026, g);
	wp = vec3(w.x, y, w.y); VERTEX = wp - MODEL_MATRIX[3].xyz; vec3 s = textureLod(slope_map, w_uv(w), 0.0).rgb; NORMAL = normalize(vec3(s.r * 2.0 - 1.0, max(s.b, .1), s.g * 2.0 - 1.0));
	vec4 q = PROJECTION_MATRIX * (VIEW_MATRIX * vec4(wp, 1.0)); q.z *= 1.002 + smoothstep(8.0, 40.0, d) * .008 + smoothstep(20.0, 120.0, d) * .02; POSITION = q; // it lies on the ground, never in it
}
void fragment() {
	float D = distance(wp, cam_at); if (ign(FRAGCOORD.xy) < smoothstep(reach - 45.0, reach, D)) discard; float nr = smoothstep(60.0, 12.0, D), cl = smoothstep(26.0, 9.0, D) * fine * (1.0 - gw_.x); vec3 V = normalize(cam_at - wp); vec3 n = normalize((INV_VIEW_MATRIX * vec4(NORMAL, 0.0)).xyz); vec2 d = normalize(rv.zw); vec3 B = normalize(vec3(d.x, -(n.x * d.x + n.z * d.y) / max(n.y, .3), d.y)), A = normalize(cross(n, B));
	vec2 r = rv.xy, K = vec2(1.0 / 4.8, 1.0 / 9.6), dx = dFdx(r) * K, dy = dFdy(r) * K; float L = st.x; vec3 vt = vec3(dot(V, A), dot(V, B), max(dot(V, n), .22)); vec3 q = textureGrad(road_n, vec3(r * K + vec2(.5, 0.0), L), dx, dy).rgb;
	if (cl > .02) { vec2 sp = vt.xy / vt.z * AMP; float h = 1.0, hs = 1.0 / 7.0; vec2 p = r; float ph = 1.0, pq = q.b; for (int i = 0; i < 7; i++) { if (q.b >= h) break; ph = h; pq = q.b; h -= hs; p = r - sp * (1.0 - h) * cl; q = textureGrad(road_n, vec3(p * K + vec2(.5, 0.0), L), dx, dy).rgb; } float a = q.b - h, b = ph - pq; float t = clamp(a / max(a + b, .0001), 0.0, 1.0); h = mix(h, ph, t); r -= sp * (1.0 - h) * cl; q = textureGrad(road_n, vec3(r * K + vec2(.5, 0.0), L), dx, dy).rgb; }
	vec3 m = textureGrad(road_c, vec3(r * K + vec2(.5, 0.0), L), dx, dy).rgb; vec2 W = wp.xz; float n1 = noise2(W * .33), n2 = noise2(W * 1.3 + 4.0), n3 = noise2(W * 5.1), id = m.g, ins = smoothstep(.03, .09, id), rt = ruts(r);
	// at the edges stone after stone is missing; here and there one in the middle
	float ax = abs(r.x) + (n2 - .5) * .35, e = smoothstep(HW - 1.05, HW + .10, ax), lost = max(step(id, e * 1.04), step(abs(id - .437), .012 + .02 * tn.a)); if ((lost > .5 || ins < .5) && ax + (n3 - .5) * .5 > HW - .62) discard; if (ax > HW + .12 || ax > gw_.y) discard;
	float has = ins * (1.0 - lost) * (1.0 - gw_.x), h = mix(.12, q.b, has) - rt * .20; vec2 sl = (q.rg - .5) * 3.0303 * mix(.35, 1.0, has) * mix(1.0, .55, rt);
	float f1 = fract(id * 7.31), f2 = fract(id * 13.7); vec3 c = tn.rgb * m.r * mix(.60, 1.30, f1 * f1 * .5 + f1 * .5) * mix(vec3(1.18, .99, .82), vec3(.86, .97, 1.14), f2); c = mix(c, vec3(lum(c)), .10); vec3 gr = textureGrad(surf, vec3(W * .55, L == 2.0 ? 2.0 : 17.0), dFdx(W) * .55, dFdy(W) * .55).rgb; c *= mix(1.0, .55 + lum(gr) * 1.9, .55); c *= mix(1.0, .80, rt); c = mix(c, c * 1.16, smoothstep(.72, .98, h) * .8);
	// what lies between them
	float lev = .30 + st.z + (n1 - .5) * .34 + (n2 - .5) * .22 + rt * .16 + (1.0 - has) * .4, k = smoothstep(lev + .09, lev - .09, h); vec3 f = textureGrad(surf, vec3(W * .42, st.y), dFdx(W) * .42, dFdy(W) * .42).rgb; if (st.y == 2.0) f *= vec3(.98, .84, .70); if (st.y == 13.0) f *= vec3(1.35, 1.2, 1.0);
	vec3 wash = texture(wash_map, w_uv(W)).rgb; float gw = smoothstep(.50, .78, n1 * .55 + n2 * .35 + tn.a * .42 + e * .30 + (1.0 - has) * .12 - rt * .45 - (st.y == 5.0 ? 1.0 : 0.0)); vec3 g = (dot(textureGrad(surf, vec3(W * .5, 0.0), dFdx(W) * .5, dFdy(W) * .5).rgb, vec3(.3, .6, .1)) * 2.7 + .16) * wash * vec3(1.02, 1.06, .86); f = mix(f, g, gw * .9); c = mix(c, f, k);
	// moss on the stones where the sun seldom comes, snow on their backs in the north
	float ms = st.w * smoothstep(.42, .70, n1 * .6 + n3 * .25 + (1.0 - m.b) * .30) * (1.0 - rt) * (1.0 - k); c = mix(c, g * .85, ms); if (st.y == 5.0) { float sn = smoothstep(.50, .66, n1 * .7 + n2 * .3 + e * .2) * .9; c = mix(c, vec3(.86, .92, 1.04), sn * (1.0 - k)); sl *= 1.0 - sn * .7; }
	sl *= 1.0 - k * .8; float ao = mix(mix(.24, 1.0, smoothstep(.05, .78, h)), .85, k * .30); c *= mix(1.0, mix(.46, 1.14, smoothstep(.12, .92, h)), .8 * nr + .2);
	// the earth between the stones that stand here lies deep and dark
	if (gw_.x > .02) { float o = textureGrad(road_n, vec3(r * K + vec2(.5, 0.0), L), dx * 1.0 + vec2(.0125, 0.0), dy + vec2(0.0, .0062)).b; c *= mix(1.0, mix(1.0, .36, smoothstep(.22, .62, o)), gw_.x); }
	// one stone throws its shadow on the next
	float sh = 1.0; if ((cl > .05 || gw_.x > .05) && sun_d.y > .05) { vec2 l = vec2(dot(sun_d, A), dot(sun_d, B)) / max(dot(sun_d, n), .16) * AMP; float o = 0.0; for (int i = 1; i <= 3; i++) { float u = float(i) * .22; o = max(o, textureGrad(road_n, vec3((r + l * u) * K + vec2(.5, 0.0), L), dx, dy).b - (mix(q.b, .10, gw_.x) + u)); } sh = 1.0 - smoothstep(.0, .16, o) * .55 * max(cl * (1.0 - k * .5), gw_.x); }
	c *= mix(1.42, 1.0, max(gw_.x, k * .75)); float big = noise2(W * .011 + 3.0), mid = noise2(W * .06 + 8.0); c *= mix(vec3(.76, .84, .97), vec3(1.10, 1.04, .90), big * .55 + mid * .45); vec3 sd = texture(shade_map, w_uv(W)).rgb; c *= 1.0 - sd.r * vec3(.60, .52, .36); c *= 1.0 - wet * .30; c = drained(clamp(c, 0.0, 1.0), wp);
	vec3 nn = normalize(n - (A * sl.x + B * sl.y) * mix(.6, 1.75, nr)); matter(.10, 0.0, .86, 0.0); NORMAL = normalize((VIEW_MATRIX * vec4(nn, 0.0)).xyz); ALBEDO = c * clouds(wp) * sh; ROUGHNESS = 1.0; float gl = pow(max(dot(reflect(-V, nn), sun_d), 0.0), 14.0); EMISSION = c * around(nn, ao, .1) + c * sun_c * gl * (.10 + rt * .10 + wet * .6) * nr * sh;
	float pw = wet * smoothstep(60.0, 20.0, D) * max(smoothstep(.55, .9, nn.y) * .55, k * rt * 1.4); if (pw > .02) { vec3 rn = normalize(mix(nn, vec3(0.0, 1.0, 0.0), .6)); EMISSION += skyenv(reflect(-V, rn), 3.0) * (.04 + .75 * pow(1.0 - max(0.0, dot(V, rn)), 4.0)) * min(pw, 1.0); }
	FOG = air(wp);
}

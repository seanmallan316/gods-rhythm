shader_type canvas_item;
// What the hand of this game holds is not glass: old leather, stitched and tooled, and parchment torn at the edges. Everything else is drawn as usual.
// A piece is a polygon whose UV.x begins at 10000 (hud.gd skin()): kind * 10000 + 2000 + x in pixels; the colour carries its size, a seed and how much of it is there.
uniform sampler2D hide : source_color, filter_linear_mipmap, repeat_enable; uniform sampler2D vellum : source_color, filter_linear_mipmap, repeat_enable; uniform sampler2D ink : filter_linear_mipmap; uniform sampler2D nz : filter_linear_mipmap, repeat_enable; uniform float breath = 1.0;
varying vec4 vc;
void vertex() { vc = COLOR; }
float box(vec2 p, vec2 b, float r) { vec2 q = abs(p) - b + r; return length(max(q, 0.0)) + min(max(q.x, q.y), 0.0) - r; }
float ht(sampler2D t, vec2 u) { return dot(textureLod(t, u, 0.0).rgb, vec3(.33)); }
vec3 glow(vec2 p, float s) { float f = .5 + .5 * sin(TIME * .8 + s * 40.0); float fl = texture(nz, vec2(TIME * .11 + s, .3)).r; return vec3(1.0, .80, .52) * (.045 + .05 * f + .09 * (fl - .5)) * breath; } // as if a small flame stood near it
// stitches along the rim, d pixels from it
float stitch(vec2 p, vec2 sz, float in_, out float hole) { vec2 q = min(p, sz - p); float along = q.x < q.y ? p.y : p.x, away = min(q.x, q.y) - in_; float m = abs(fract(along / 15.0) - .5) * 15.0; hole = smoothstep(2.2, .8, length(vec2(m - 7.0, away))); return smoothstep(1.7, .7, abs(away + (fract(along / 15.0) - .5) * 1.2)) * smoothstep(5.6, 4.6, m) * step(in_ + 3.0, max(q.x, q.y)); }
vec4 leather(vec2 p, vec2 sz, float s, float lit, bool strap) {
	vec2 wob = (texture(nz, p * .006 + s).rg - .5) * 5.0 + (texture(nz, p * .031 + s * 3.0).gb - .5) * 2.4; float r = strap ? 7.0 : 12.0, d = box(p - sz * .5 + wob, sz * .5, r); vec2 u = p / 430.0 + vec2(s * 7.3, s * 3.1); vec3 c = texture(hide, u).rgb; float e = 1.4 / 430.0, hx = ht(hide, u + vec2(e, 0.0)) - ht(hide, u - vec2(e, 0.0)), hy = ht(hide, u + vec2(0.0, e)) - ht(hide, u - vec2(0.0, e));
	vec3 n = normalize(vec3(-hx * 5.0, -hy * 5.0, 1.0)); float be = smoothstep(-9.0, 0.0, d); vec2 dir = normalize(vec2(box(p - sz * .5 + vec2(1.0, 0.0), sz * .5, r) - box(p - sz * .5 - vec2(1.0, 0.0), sz * .5, r), box(p - sz * .5 + vec2(0.0, 1.0), sz * .5, r) - box(p - sz * .5 - vec2(0.0, 1.0), sz * .5, r)) + 1e-4); n = normalize(n + vec3(dir * be * 1.1, 0.0));
	// two lines pressed into it along the rim
	float in2 = strap ? 6.5 : 20.0, g1 = d + in2; float pr = exp(-g1 * g1 * .35); n = normalize(n + vec3(dir * (g1 > 0.0 ? -1.0 : 1.0) * pr * .8, 0.0)); if (!strap) { float g2 = d + 25.0; float p2 = exp(-g2 * g2 * .5); n = normalize(n + vec3(dir * (g2 > 0.0 ? -1.0 : 1.0) * p2 * .55, 0.0)); pr = max(pr, p2 * .7); }
	float sw = sin(TIME * .35 + s * 20.0) * .35; vec3 L = normalize(vec3(-.45 + sw, -.75, .62)); float df = clamp(dot(n, L), 0.0, 1.0), sp = pow(clamp(dot(n, normalize(L + vec3(0.0, 0.0, 1.0))), 0.0, 1.0), 26.0);
	vec3 o = c * (.34 + 1.05 * df) * mix(1.0, .55, pr) + vec3(1.0, .78, .55) * sp * .16; float worn = smoothstep(-7.0, -1.0, d) * smoothstep(.40, .62, texture(nz, p * .018 + s).g); o = mix(o, vec3(.60, .42, .27) * (.5 + .7 * df), worn * .65); o *= mix(1.0, .72, smoothstep(.3, .0, min(min(p.x, sz.x - p.x), min(p.y, sz.y - p.y)) / 60.0) * (strap ? .0 : .6));
	float hole, st = stitch(p + wob * .3, sz, strap ? 4.0 : 10.5, hole); if (!strap || sz.y > 30.0) { o *= 1.0 - hole * .7; o = mix(o, vec3(.78, .62, .40) * (.45 + .75 * df), st * .92); } o += c * glow(p, s) * 6.0; if (lit > 0.0) { o = mix(o, o * vec3(1.55, 1.22, .86) + vec3(.16, .075, .01), lit); o += vec3(1.0, .60, .18) * smoothstep(-5.0, -.5, d) * (.55 + .25 * sin(TIME * 4.0)) * lit; }
	float a = smoothstep(.9, -.9, d), sh = smoothstep(15.0, -6.0, box(p - sz * .5 - vec2(4.0, 8.0), sz * .5, r)) * .55; return vec4(mix(vec3(.02, .01, .0), o, a), max(a, sh));
}
float h1(float n) { return fract(sin(n * 127.1 + 3.7) * 43758.5453); }
vec2 h2(vec2 c) { return fract(sin(vec2(dot(c, vec2(127.1, 311.7)), dot(c, vec2(269.5, 183.3)))) * 43758.5453); }
// ink that fell on the sheet: blots at its corners and along its rims, an old pale one under the writing, and a spray of little spots
float spilt(vec2 p, vec2 sz, float s) {
	float o = 0.0; for (int k = 0; k < 5; k++) {
		float q = s * 91.0 + float(k) * 7.3, a = h1(q), b = h1(q + 1.7), c = h1(q + 3.1), big = min(sz.y * 2.1, 330.0) * mix(.62, 1.15, h1(q + 4.4)); vec2 at; float w = 1.0;
		if (k < 3) at = vec2((mod(float(k) + floor(s * 9.0), 2.0) < .5 ? mix(18.0, 70.0, a) : sz.x - mix(18.0, 70.0, a)), (k == 1 ? mix(.04, .20, b) : mix(.80, .97, b)) * sz.y); else if (k == 3) { at = vec2(mix(.2, .8, a), b > .5 ? 1.0 : .0) * sz; big *= .7; } else { at = vec2(mix(.25, .75, a), mix(.3, .7, b)) * sz; w = .13; big *= 1.25; }
		float an = c * 6.283, cs = cos(an), sn = sin(an); vec2 v = mat2(vec2(cs, sn), vec2(-sn, cs)) * (p - at) / big + .5; if (v.x > .01 && v.x < .99 && v.y > .01 && v.y < .99) { float t = floor(h1(q + 5.9) * 5.99); o = max(o, w * textureLod(ink, (vec2(mod(t, 3.0), floor(t / 3.0)) + v) / vec2(3.0, 2.0), clamp(log2(320.0 / big), 0.0, 3.0)).a); }
	}
	for (int k = 0; k < 2; k++) { float g = k == 0 ? 23.0 : 61.0; vec2 c = floor(p / g), r = h2(c + s * 57.0 + float(k) * 9.0), r2 = h2(c * 1.7 + 11.0 + s * 31.0); float rad = (k == 0 ? 1.9 : 4.6) * (.35 + r2.x); vec2 v = p - (c + .2 + .6 * r) * g; v += (texture(nz, p * .05).rg - .5) * 2.2; float rim = min(min(p.x, sz.x - p.x) / (sz.x * .5), min(p.y, sz.y - p.y) / (sz.y * .5)); if (r2.y < mix(.30, .05, rim)) o = max(o, smoothstep(rad + .7, rad - .7, length(v)) * .88); }
	return o;
}
vec4 paper(vec2 p, vec2 sz, float s, bool rolled) {
	float t = TIME * .55 * breath; vec2 q = p; if (rolled) q.y += 0.0; float n1 = texture(nz, q * .0045 + s * 1.7).r - .5, n2 = texture(nz, q * .019 + s * 5.1 + vec2(t * .004, 0.0)).g - .5, n3 = texture(nz, q * .075 + s).b - .5; float tear = n1 * 15.0 + n2 * 11.0 + n3 * 5.0 + sin(t + p.x * .013 + s * 9.0) * 1.1;
	// here and there a piece is missing
	float bite = smoothstep(.66, .74, texture(nz, q * .0035 + s * 11.0).g) * 13.0; vec2 h = sz * .5; float d = box(p - h, h - (rolled ? vec2(0.0, 2.0) : vec2(3.0)), 3.0) + tear + bite + 3.0; if (rolled) d = max(abs(p.y - h.y) - h.y + 5.0 + tear * .75 + bite * .6, abs(p.x - h.x) - h.x + 9.0);
	vec2 u = p / 620.0 + vec2(s * 3.7, s * 9.1); vec3 c = texture(vellum, u).rgb; float e = 1.3 / 620.0, hx = ht(vellum, u + vec2(e, 0.0)) - ht(vellum, u - vec2(e, 0.0)), hy = ht(vellum, u + vec2(0.0, e)) - ht(vellum, u - vec2(0.0, e));
	// old folds, and the sheet does not lie flat: it lifts and sinks as if something under it breathed
	float f1 = (fract(p.x / max(sz.x * .333, 190.0) + .5) - .5) * max(sz.x * .333, 190.0) + n2 * 3.0, f2 = p.y - h.y + n1 * 8.0; vec2 bend = vec2(f1 * exp(-f1 * f1 * .035), f2 * exp(-f2 * f2 * .035) * step(110.0, sz.y)) * .12; vec2 wv = vec2(cos(p.x * .011 + t * 1.3 + s * 6.0), cos(p.y * .016 - t + s * 3.0)) * .10;
	vec3 n = normalize(vec3(-hx * 3.2, -hy * 3.2, 1.0) + vec3(bend + wv, 0.0)); vec3 L = normalize(vec3(-.45, -.70, .75)); float df = clamp(dot(n, L), 0.0, 1.0); float ik = spilt(p, sz, s); ik = mix(ik, smoothstep(.10, .62, ik), step(.16, ik)); vec3 o = pow(c, vec3(1.08)) * (.44 + .82 * df) * vec3(1.02, .985, .93);
	o = mix(o, vec3(.030, .012, .007) * (.7 + .6 * df) + vec3(.05, .045, .05) * pow(df, 14.0), ik * .94); // it lies a little shining on the skin
	float burn = smoothstep(-46.0, -3.0, d + n2 * 16.0), rim = smoothstep(-4.2, -1.6, d + n3 * 2.5); o *= mix(vec3(1.0), vec3(.50, .31, .17), burn * burn * .85); o = mix(o, vec3(.93, .84, .66) * (.55 + .5 * df), rim * .55); o *= 1.0 - .35 * smoothstep(-1.2, .2, d); o += c * glow(p, s) * 1.6;
	float a = smoothstep(.8, -.8, d), sd; vec2 lift = vec2(5.0, 8.0 + 2.0 * sin(t * 1.3 + s * 7.0)); sd = box(p - h - lift, h - vec2(4.0), 6.0) + tear * .6; float sh = smoothstep(17.0, -8.0, sd) * .50; vec4 R = vec4(mix(vec3(.03, .015, .0), o, a), max(a, sh));
	if (rolled) for (int k = 0; k < 2; k++) { // it is rolled up at both ends, round a turned stick
		float X = k == 0 ? p.x - 9.0 : sz.x - 9.0 - p.x, ro = 11.5, w = X / ro, yy = abs(p.y - h.y) - h.y; if (abs(w) < 1.0 && yy < 1.0 + n3 * 4.0) { float z = sqrt(1.0 - w * w); vec3 rc = texture(vellum, vec2(asin(w) * .03 + s, p.y / 520.0)).rgb; float sl = w * (k == 0 ? 1.0 : -1.0), lt = clamp(-sl * .55 + z * .62, 0.0, 1.0); float turns = smoothstep(.05, .0, abs(fract(w * 2.6 + n2) - .5) - .42); R = vec4(rc * vec3(.98, .90, .76) * (.24 + 1.0 * lt) * mix(1.0, .72, smoothstep(-16.0, 0.0, yy)) * (1.0 - turns * .18), 1.0); }
		else if (abs(w) < .62 && yy >= 0.0 && yy < 13.0) { float z = sqrt(1.0 - w * w / .39), kn = smoothstep(13.0, 11.0, yy); R = mix(R, vec4(mix(vec3(.11, .055, .03), vec3(.52, .30, .15), clamp(z * .7 - w * .5 * (k == 0 ? 1.0 : -1.0), 0.0, 1.0)) * (yy > 4.0 && yy < 6.0 ? .5 : 1.0), 1.0), kn); }
		else if (X > 0.0 && w < 2.6 && a > .5) R.rgb *= mix(.50, 1.0, smoothstep(1.0, 2.6, w)); }
	return R;
}
vec4 token(vec2 p, vec2 sz, float s, float lit) { // a round of leather under the thumb, rimmed with worn bronze
	float R = sz.x * .5; vec2 v = p - R; float r = length(v) + (texture(nz, normalize(v + .001) * .4 + s).r - .5) * 3.0, an = atan(v.y, v.x); vec2 u = v / 300.0 + s; vec3 c = texture(hide, u).rgb; float e = 1.3 / 300.0; vec2 dn = vec2(ht(hide, u + vec2(e, 0.0)) - ht(hide, u - vec2(e, 0.0)), ht(hide, u + vec2(0.0, e)) - ht(hide, u - vec2(0.0, e))); vec2 o_ = v / max(length(v), .01);
	float w = R * .115, k = (r - (R - w)) / w; vec3 L = normalize(vec3(-.45 + .2 * sin(TIME * .4 + s * 9.0), -.72, .62)), n = normalize(vec3(-dn * 5.0 - o_ * smoothstep(R * .25, R * .85, r) * .35, 1.0)); float df = clamp(dot(n, L), 0.0, 1.0); vec3 o = c * (.30 + 1.1 * df); float q = fract(an * floor(R * .42) / 6.2832), st = smoothstep(1.6, .6, abs(r - R * .76)) * smoothstep(.40, .32, abs(q - .5)); o = mix(o, vec3(.74, .58, .37) * (.45 + .7 * df), st * .85 * step(24.0, R)); o += c * glow(p, s) * 5.0;
	if (k > -1.0) { vec3 m = normalize(vec3(o_ * k * 1.1, 1.0 - .5 * k * k)); float a2 = clamp(dot(m, L), 0.0, 1.0), pat = texture(nz, vec2(an * .9, r * .03) + s).g; vec3 b = mix(vec3(.16, .085, .035), vec3(.86, .60, .28), a2 * a2) * mix(.62, 1.12, pat); b = mix(b, vec3(.20, .36, .29) * (.5 + .6 * a2), smoothstep(.60, .74, texture(nz, p * .021 + s * 2.0).r) * .7); b += vec3(1.0, .86, .6) * pow(a2, 22.0) * .55; o = mix(o * mix(1.0, .45, smoothstep(-1.0, -1.0 - 5.0 / w, k)), b, smoothstep(-1.0, -.86, k)); } else o *= mix(.45, 1.0, smoothstep(0.0, 7.0, R - w * 2.0 - r));
	if (lit > 0.0) o = o * mix(vec3(1.0), vec3(1.5, 1.2, .85), lit) + vec3(.35, .17, .03) * lit * smoothstep(R, R * .2, r);
	float a = smoothstep(R + .8, R - .8, r), sh = smoothstep(R + 11.0, R - 6.0, length(v - vec2(2.5, 5.0))) * .5; return vec4(mix(vec3(.02, .01, .0), o, a), max(a, sh));
}
void fragment() {
	if (UV.x > 9000.0) {
		float K = floor((UV.x + .01) / 10000.0); vec2 p = vec2(UV.x - K * 10000.0 - 2000.0, UV.y - 2000.0), sz = vc.rg * 4096.0; float s = vc.b; vec4 o = vec4(0.0);
		if (K < 1.5) o = leather(p, sz, s, 0.0, false); else if (K < 2.5) o = paper(p, sz, s, false); else if (K < 3.5) o = leather(p, sz, s, 0.0, true); else if (K < 4.5) o = leather(p, sz, s, 1.0, true); else if (K < 5.5) o = token(p, sz, s, 0.0); else if (K < 6.5) o = token(p, sz, s, 1.0); else o = paper(p, sz, s, true);
		COLOR = vec4(o.rgb, o.a * vc.a);
	}
}

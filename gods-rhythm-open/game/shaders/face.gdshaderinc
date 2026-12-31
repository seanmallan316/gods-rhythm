// A living face on a head that was modelled with its mouth shut. Everything happens in the space of the face: x along the lips,
// y up, z out, one unit = half the mouth (people/faces.json). The jaw, the lips, the corners of the mouth, cheeks and brows move the
// points of the head; pixel by pixel the skin is then drawn where it belongs, and between the lips there are teeth, tongue and dark.
uniform mat4 face_m; uniform mat4 face_i; // face -> head and back
uniform vec4 mouth = vec4(0.0); // how far open, round -1 .. wide 1, sad -1 .. smile 1, on
uniform vec4 look_ = vec4(0.0); // brows up, worried 1 .. angry -1, lower lids up, blink
uniform vec4 eyes_ = vec4(-1.0, 2.0, 1.0, 2.0); uniform vec4 fdat = vec4(.4, .2, 3.0, -1.5); /* eye half width, half height; height of the brows, of the chin */ uniform vec3 lid : source_color = vec3(.7, .5, .4); uniform float curve = 0.0; uniform float tooth = 1.0; uniform float rest = 0.0; /* a mouth that was modelled open: how far */
vec3 pull(vec3 p, float side) {
	float x = p.x, ax = abs(x), y = p.y - curve * x * x, o = mouth.x, arch = pow(max(0.0, 1.0 - x * x), .62), zf = smoothstep(-3.4, -.9, p.z), ch = -fdat.w, dn = 0.0;
	if (side < 0.0) { float j = smoothstep(0.0, ch * .8, -y); dn = -o * mix(arch, exp(-x * x * .26), j) * smoothstep(-ch * 2.3, -ch * 1.05, y) * .88; }
	else dn = o * .17 * arch * exp(-y * 2.6);
	float near_ = exp(-y * y * 1.1), out_ = exp(-max(ax - 1.0, 0.0) * 1.6), cor = smoothstep(.15, 1.0, ax) * exp(-max(ax - 1.0, 0.0) * 1.3) * exp(-y * y * .9);
	vec3 d = vec3(x * near_ * out_ * (.09 * mouth.z + (mouth.y > 0.0 ? .10 : .34) * mouth.y), dn + mouth.z * .24 * cor, 0.0);
	d.z = max(-mouth.y, 0.0) * .16 * near_ * exp(-x * x) - (side < 0.0 ? o * .12 * smoothstep(0.0, ch, -y) : 0.0);
	float s = eyes_.z - eyes_.x, bx = ax - s * .5, by = (p.y - fdat.z) / (s * .17), b = exp(-by * by); // brows and cheeks
	d.y += s * b * (look_.x * .060 * exp(-bx * bx / (s * s * .10)) + look_.y * .062 * (exp(-x * x / (s * s * .045)) - .45 * exp(-bx * bx / (s * s * .05))));
	vec2 ck = vec2(ax - s * .52, p.y - (eyes_.y * .42)) / (s * .22); float cb = exp(-dot(ck, ck)) * max(mouth.z, 0.0); d.y += cb * .10; d.z += cb * .09;
	return p + d * zf * mouth.w;
}
vec3 faced(sampler2D t, vec2 uv, vec4 f, out float in_) {
	in_ = 0.0; vec2 ux = dFdx(uv), uy = dFdy(uv); vec3 c; vec2 p1 = f.zw; float lipe = 0.0;
	if (mouth.w > .01 && abs(p1.x) < 1.7 && p1.y > fdat.w * 1.3 && p1.y < 1.2) {
		vec2 q = p1; float up = 0.0, lo = 0.0; for (int i = 0; i < 3; i++) { vec3 a = pull(vec3(q.x, curve * q.x * q.x + rest * max(0.0, 1.0 - q.x * q.x), 0.0), 1.0), b = pull(vec3(q.x, curve * q.x * q.x, 0.0), -1.0); up = a.y; lo = b.y; q.x += p1.x - pull(vec3(q.x, p1.y, 0.0), 1.0).x; }
		float gap = up - lo, wide = step(abs(q.x), .995);
		if (gap > .015 && p1.y < up && p1.y > lo && wide > .5) {
			in_ = 1.0; float dn = p1.y - lo, dd = up - p1.y, ed = smoothstep(0.0, .10, min(dn, dd)); c = vec3(.17, .030, .028) * mix(1.0, .35, smoothstep(.1, .5, min(dn, dd)));
			float ty = .30 * min(gap, .55) + .02, tx = q.x - .05 * mouth.y; vec2 tg = vec2(tx / .62, (dn - ty * .35) / max(ty, .03)); c = mix(c, vec3(.60, .20, .19) * (.55 + .45 * smoothstep(0.0, ty, dn)) * (1.0 - .25 * exp(-tx * tx * 90.0)), smoothstep(1.0, .72, dot(tg, tg)) * smoothstep(.10, .25, gap));
			float th = min(.21, gap * .52), n = abs(fract(q.x * 4.2 + .5) - .5); if (tooth > .5) { float ut = smoothstep(th, th - .035, dd + .035 * smoothstep(.40, .5, n) + q.x * q.x * .07) * smoothstep(.86, .70, abs(q.x)) * smoothstep(.05, .13, gap) * step(tooth, 1.5); c = mix(c, vec3(.86, .80, .70) * (.72 + .28 * smoothstep(0.0, .06, dd)) * (1.0 - .22 * smoothstep(.42, .5, n)), ut);
				float lt = smoothstep(.13, .10, dn + .02 * smoothstep(.36, .5, n)) * smoothstep(.62, .5, abs(q.x)) * smoothstep(.20, .34, gap) * (.55 + .45 * max(mouth.y, 0.0)); c = mix(c, vec3(.70, .64, .56) * .8, lt); }
			return c * mix(.45, 1.0, ed);
		}
		float side = p1.y > .5 * (up + lo) ? 1.0 : -1.0; vec2 p0 = f.xy; q.y = p1.y; for (int i = 0; i < 4; i++) { vec2 e = p1 - pull(vec3(q, 0.0), side).xy; q += e; }
		if (side > 0.0) q.y = max(q.y, curve * q.x * q.x + rest * max(0.0, 1.0 - q.x * q.x)); else q.y = min(q.y, curve * q.x * q.x);
		vec2 dl = q - p0; vec2 px = dFdx(p0), py = dFdy(p0); float det = px.x * py.y - px.y * py.x; float ok = smoothstep(1.7, 1.25, abs(p1.x)) * smoothstep(1.2, .8, p1.y) * smoothstep(fdat.w * 1.3, fdat.w * .9, p1.y) * smoothstep(.75, .55, length(dl));
		if (abs(det) > 1e-12 && ok > .0) { vec2 k = vec2(dl.x * py.y - dl.y * py.x, dl.y * px.x - dl.x * px.y) / det * ok; vec2 mv = ux * k.x + uy * k.y; mv *= min(1.0, .09 / max(length(mv), 1e-6)); uv += mv; }
		lipe = smoothstep(.10, .0, side > 0.0 ? p1.y - up : lo - p1.y) * wide * smoothstep(.02, .10, gap);
	}
	c = textureGrad(t, uv, ux, uy).rgb * (1.0 - .30 * lipe);
	if (look_.w > .01 || look_.z > .01) for (int i = 0; i < 2; i++) {
		vec2 e = i == 0 ? eyes_.xy : eyes_.zw, q = (p1 - e) / fdat.xy; if (abs(q.x) > 1.12 || abs(q.y) > 1.3) continue;
		float yb = sqrt(max(0.0, 1.2544 - q.x * q.x)), tl = mix(yb, -yb * .55, look_.w), bl = mix(-yb, -yb * .30, look_.z * .55), aa = .10; float a = max(smoothstep(tl - aa, tl + aa, q.y) * step(.02, look_.w), smoothstep(bl + aa, bl - aa, q.y) * step(.02, look_.z)) * smoothstep(yb * 1.12, yb * .98, abs(q.y)); vec3 s = lid * (.88 + .16 * smoothstep(.0, 1.0, (q.y - tl) / max(yb - tl, .1)));
		s *= 1.0 - .62 * smoothstep(.22, .04, abs(q.y - tl - .04)) * step(.02, look_.w); c = mix(c, s, a);
	}
	return c;
}

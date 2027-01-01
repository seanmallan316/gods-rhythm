// How a face speaks. The mouth is real: lips cut along their own line, teeth, gums, tongue and the dark behind them (tools/lips.py).
// Everything happens in the space of the face: x along the lips, y up, z out, one unit = half the mouth.
uniform mat4 face_m; uniform mat4 face_i; uniform float alive = 0.0;
uniform vec4 va = vec4(0.0); // jaw down 0..1, lips wide 0..1, lips round 0..1, lips pressed shut (m b p) 0..1
uniform vec4 vb = vec4(0.0); // lower lip under the upper teeth (f v), upper lip lifted, lower lip lowered, tongue up and forward (l t n d, th)
uniform vec4 look_ = vec4(0.0); // brows up, worried 1 .. angry -1, lower lids up, blink
uniform float smile = 0.0; // sad -1 .. glad 1
uniform vec4 crv = vec4(0.0); uniform float crv4 = 0.0; uniform vec2 ends = vec2(-1.0, 1.0); // the line between the lips
uniform vec4 eyes_ = vec4(-1.0, 2.0, 1.0, 2.0); uniform vec4 fdat = vec4(.4, .2, 3.0, 1.6); /* eye half width, half height; height of the brows, depth of the chin */ uniform vec3 lid : source_color = vec3(.7, .5, .4); uniform vec3 lipc : source_color = vec3(.6, .3, .25); uniform vec3 teethc : source_color = vec3(.84, .79, .70);
uniform sampler2D facet : source_color, filter_linear_mipmap_anisotropic, repeat_disable; uniform vec4 fmap = vec4(0.0); // the sharp picture of the face: middle, width, how much of it
float lipline(float x) { x = clamp(x, ends.x, ends.y); return crv.x + x * (crv.y + x * (crv.z + x * (crv.w + x * crv4))); }
// kind: -1 skin, else what tools/lips.py built: 0 upper lip edge, 1 lower lip edge, 2 3 the dark above and below, 4 5 teeth, 6 tongue, 7 8 gums; v: how deep in
vec3 speak(vec3 p, float kind, float v) {
	float C = lipline(p.x), y = p.y - C, ax = abs(p.x), ch = fdat.w, sk = step(kind, -.5), zf = smoothstep(-4.2, -1.6, p.z);
	bool lo = kind < -.5 ? y < 0.0 : kind == 1.0 || kind == 3.0 || kind == 5.0 || kind == 6.0 || kind == 8.0; if (kind == 0.0 || kind == 1.0) y = lo ? -.003 : .003;
	float side = exp(-max(ax - 1.0, 0.0) * 1.7), rim = mix(1.0, .40, smoothstep(.40, 1.0, ax)) * side, arch = sqrt(max(0.0, 1.0 - min(ax, 1.0) * min(ax, 1.0))), near_ = exp(-y * y * (y > 0.0 ? 6.5 : 2.6)) * exp(-max(ax - 1.0, 0.0) * 1.5);
	float shut = clamp(va.w + vb.x, 0.0, 1.0), jaw = va.x * .30 * clamp(ch / 1.9, .45, 1.15), w, hid = 1.0 - smoothstep(.02, .16, va.x + vb.y + vb.z + vb.x), oo = smoothstep(.62, 1.0, va.z);
	if (kind > 3.5) w = lo ? 1.0 : 0.0; else if (kind > 1.5) { float cn = smoothstep(.40, 1.0, ax); w = lo ? mix(1.0, .40, cn) : .40 * cn; } else if (lo) w = mix(rim, exp(-pow(max(ax - 1.0, 0.0) / 1.25, 2.0)), smoothstep(0.0, -ch * .75, y)) * smoothstep(-ch * 2.3, -ch * 1.25, p.y); else w = .40 * smoothstep(.40, 1.0, ax) * side * exp(-max(y, 0.0) * 1.7);
	vec3 h = p - vec3(0.0, .55, -3.2); float a = jaw * w * zf, c = cos(a), s = sin(a); vec3 d = vec3(0.0, h.y * c - h.z * s, h.z * c + h.y * s) - vec3(0.0, h.y, h.z); // the jaw turns below the ears
	if (kind < 1.5) { // the lips, and the skin round them
		float e = exp(-abs(y) * 2.3), e1 = exp(-abs(y) * 7.0), up = lo ? -1.0 : 1.0, r = va.z * (1.0 - .5 * va.w) * clamp((eyes_.z - eyes_.x) / 1.7, .4, 1.0), x = p.x; // a very wide mouth cannot be drawn in as far
		d.y -= up * .0125 * smoothstep(1.02, .90, ax) * exp(-abs(y) * 26.0); // the two edges were parted by a hair
		if (!lo) { float hi = smoothstep(.66, .24, y); near_ *= hi; e *= hi; }
		if (lo) { float back = -d.y * shut * e; d.y += back * mix(.96, .90, vb.x); d.z *= 1.0 - shut * e; } else d.y *= 1.0 - shut * .8;
		d.y += (lo ? -vb.z * .21 * (1.0 - shut) : vb.y * .17 * (1.0 - va.w)) * arch * exp(-abs(y) * 2.8);
		d.x += x * near_ * (.15 * va.y + .07 * max(smile, 0.0) - .30 * r); d.z += near_ * (r * .30 * (1.0 - .55 * min(ax, 1.3)) - .05 * va.y * ax) * (kind < -.5 ? 1.0 : 1.0 - .4 * v);
		d.y -= (C - crv.x) * near_ * (r * .85 + .30 * va.x * (1.0 - .6 * max(smile, 0.0))); d.y += up * r * .075 * arch * e1 * (1.0 - va.w);
		d.y -= up * va.w * .055 * e1 * arch; d.z -= va.w * .085 * e1 * arch;
		if (lo) { d.y += vb.x * .045 * arch * e1; d.z -= vb.x * .20 * arch * exp(-abs(y) * 4.5); } else { d.y += vb.x * .120 * arch * e; d.z += vb.x * .03 * e1; }
		float cor = smoothstep(.25, 1.0, ax) * exp(-max(ax - 1.0, 0.0) * 1.3) * exp(-y * y * .9); d.y += smile * cor * (smile > 0.0 ? .17 : .20); d.x += sign(x) * max(smile, 0.0) * cor * .05;
	} else if (kind < 3.5) { d.x += p.x * (.15 * va.y - .30 * va.z) * (1.0 - .5 * v); d.z += va.z * .16 * (1.0 - v); d.y += (lo ? -vb.z * .15 : vb.y * .13) * arch * (1.0 - va.w) * (1.0 - v); }
	else if (kind == 5.0 || kind == 8.0) { d.z -= vb.x * .10 + va.w * .02 + va.z * (.20 + .30 * ax); d.x -= p.x * va.z * .10; d.y += vb.x * .02 - .05 * va.x - .13 * oo; d.z -= hid * .22; }
	else if (kind == 6.0) { float t = vb.w * smoothstep(.25, 1.0, v), th = smoothstep(.84, 1.0, vb.w); d.y += t * (.31 - .13 * th) + vb.w * .03; d.z += t * .44 * th - .14 * va.z - .40 * oo - hid * .2; d.y -= .16 * oo; d.y += s * t * 1.6; }
	else if (kind == 4.0 || kind == 7.0) { d.y += vb.y * .01 + .14 * oo; d.z -= va.z * (.20 + .30 * ax) + hid * .22; d.x -= p.x * va.z * .10; }
	if (sk > .5) { // brows and cheeks
		float s0 = eyes_.z - eyes_.x, bx = abs(p.x - .5 * (eyes_.x + eyes_.z)) - s0 * .5, by = (p.y - fdat.z) / (s0 * .17), b = exp(-by * by); d.y += s0 * b * (look_.x * .060 * exp(-bx * bx / (s0 * s0 * .10)) + look_.y * .062 * (exp(-p.x * p.x / (s0 * s0 * .045)) - .45 * exp(-bx * bx / (s0 * s0 * .05))));
		vec2 ck = vec2(ax - s0 * .52, p.y - (eyes_.y * .42)) / (s0 * .22); float cb = exp(-dot(ck, ck)) * clamp(smile + .25 * va.y, 0.0, 1.0); d.y += cb * .10; d.z += cb * .09; d *= zf;
	}
	return p + d * alive;
}
// the skin of the face: f.xy where this point rests, f.zw where it is now
vec3 faced(vec3 c, vec4 f) {
	vec2 p = f.xy; if (fmap.w > .01) { vec2 u = (p - fmap.xy) / fmap.z; vec4 q = texture(facet, vec2(u.x + .5, .5 - u.y)); if (abs(u.x) < .499 && abs(u.y) < .499) c = mix(c, q.rgb, q.a * fmap.w); }
	float y = p.y - lipline(p.x), ax = clamp((p.x - .5 * (ends.x + ends.y)) / (.5 * (ends.y - ends.x)), -1.2, 1.2), on = smoothstep(1.06, .92, abs(ax)), op = clamp(va.x * 2.2 * (1.0 - va.w) * (1.0 - vb.x), 0.0, 1.0); c *= 1.0 - on * mix(.52, .16, op) * exp(-y * y * 1400.0) - on * .14 * exp(-y * y * 130.0); // where lip meets lip, a shadow
	if (look_.w > .01 || look_.z > .01) for (int i = 0; i < 2; i++) { // lids
		vec2 e = i == 0 ? eyes_.xy : eyes_.zw, q = (f.zw - e) / fdat.xy; if (abs(q.x) > 1.12 || abs(q.y) > 1.3) continue;
		float yb = sqrt(max(0.0, 1.2544 - q.x * q.x)), tl = mix(yb, -yb * .55, look_.w), bl = mix(-yb, -yb * .30, look_.z * .55), aa = .10; float a = max(smoothstep(tl - aa, tl + aa, q.y) * step(.02, look_.w), smoothstep(bl + aa, bl - aa, q.y) * step(.02, look_.z)) * smoothstep(yb * 1.12, yb * .98, abs(q.y)); vec3 s = lid; if (fmap.w > .01) { vec2 u = (vec2(e.x + q.x * fdat.x * .92, e.y + fdat.y * (1.42 + .22 * q.y)) - fmap.xy) / fmap.z; s = mix(s, textureLod(facet, vec2(u.x + .5, .5 - u.y), 1.5).rgb, fmap.w); } /* a lid is the skin above the eye, drawn down */ s *= (.90 + .14 * smoothstep(.0, 1.0, (q.y - tl) / max(yb - tl, .1)));
		s *= 1.0 - .55 * smoothstep(.26, .02, abs(q.y - tl - .04)) * step(.02, look_.w); c = mix(c, s, a);
	}
	return c;
}
// what is not skin. w: across it, -1..1; v: how deep in, or from the root of a tooth to its edge; x: how far from the middle of the mouth. gloss: how wet
vec3 within(float kind, float w, float v, float x, out float gloss) {
	float op = clamp(va.x * 2.6 + vb.y * .5 + vb.z * .6, 0.0, 1.0) * (1.0 - .70 * smoothstep(.5, 1.0, va.z)), lit = mix(.42, 1.0, op), side = smoothstep(1.02, .25, abs(x)); gloss = .12;
	if (kind < 1.5) { gloss = .34; vec3 L = lipc; if (fmap.w > .01) { vec2 u = (vec2(x, lipline(x) + (kind < .5 ? .055 : -.055)) - fmap.xy) / fmap.z; L = mix(L, textureLod(facet, vec2(u.x + .5, .5 - u.y), 1.0).rgb, fmap.w); } /* the lip goes on round its edge in its own colour */ return mix(L, lipc * vec3(.80, .50, .47) + vec3(.020, .0, .0), smoothstep(.10, .75, v)) * mix(1.0, mix(.55, .80, op), smoothstep(.35, 1.0, v)); } // wet flesh takes over from the lip little by little
	if (kind < 3.5) { gloss = .05; return mix(vec3(.300, .082, .074), vec3(.100, .022, .024), smoothstep(.05, .95, v)) * mix(.55, 1.0, lit) * mix(.60, 1.0, side); }
	if (kind < 5.5) { // teeth are ivory, darker at the gum, glassy at the edge, and lie in the shade of lip and cheek
		gloss = .30; vec3 c = teethc * mix(vec3(.80, .66, .56), vec3(1.0), smoothstep(0.0, .50, v)) * mix(1.0, .93, smoothstep(.80, 1.0, v)); c *= 1.0 - .26 * smoothstep(.50, 1.0, abs(w)); // where one meets the next
		return c * c * vec3(.96, .93, .86) * mix(.46, .84, side) * mix(.58, 1.0, smoothstep(.0, .62, v)) * mix(.55, .92, lit) * (kind < 4.5 ? 1.0 : .84); }
	if (kind < 6.5) { gloss = .30; return mix(vec3(.300, .090, .088), vec3(.640, .255, .245), smoothstep(.15, .95, v)) * (1.0 - .26 * exp(-w * w * 40.0)) * mix(.62, 1.0, lit) * mix(1.0, .78, abs(w)); }
	gloss = .22; return vec3(.500, .185, .180) * mix(1.0, .62, v) * mix(.5, 1.0, lit) * mix(.55, 1.0, side);
}

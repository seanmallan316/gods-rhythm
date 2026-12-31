shader_type canvas_item;
// the painted portrait beside the words speaks too: mouth and lids, in the picture's own pixels (marks in scripts/portrait.gd)
uniform vec2 org; uniform vec2 whole = vec2(2048.0, 2560.0); uniform vec4 m = vec4(128.0, 128.0, 10.0, 0.0); /* mouth, half width, tilt */ uniform vec4 eyes = vec4(0.0); uniform float open = 0.0; uniform float wide = 0.0; uniform float blink = 0.0; uniform int kind = 0; // 0 shut lips, 1 a mouth painted open, 2 jaws
vec4 at(sampler2D t, vec2 p) { return texture(t, (org + clamp(p, vec2(1.0), vec2(255.0))) / whole); }
void fragment() {
	vec2 p = UV * whole - org, d = p - m.xy; float c = cos(m.w), s = sin(m.w); vec2 q = vec2(d.x * c + d.y * s, -d.x * s + d.y * c) / m.z; vec4 o = vec4(0.0); bool done = false;
	if (kind == 0) {
		q.x /= 1.0 + (wide > 0.0 ? .10 : .28) * wide * exp(-q.y * q.y); float arch = pow(max(0.0, 1.0 - q.x * q.x), .6), up = -open * .16 * arch, lo = open * .92 * arch, gap = lo - up;
		if (gap > .03 && q.y > up && q.y < lo) { float a = q.y - up, b = lo - q.y, e = smoothstep(0.0, .12, min(a, b)); vec3 k = vec3(.24, .06, .055) * mix(1.0, .5, smoothstep(.1, .5, min(a, b))); float ty = .34 * min(gap, .6); vec2 g = vec2(q.x / .62, (b - ty * .3) / max(ty, .03)); k = mix(k, vec3(.72, .32, .30), smoothstep(1.0, .7, dot(g, g)) * smoothstep(.12, .3, gap)); k = mix(k, vec3(.95, .91, .83), (1.0 - smoothstep(.10, .17, q.y + open * .16 + q.x * q.x * .16)) * smoothstep(.9, .7, abs(q.x)) * smoothstep(.08, .18, gap)); o = vec4(k * mix(.5, 1.0, e), 1.0); done = true; }
		else if (q.y >= lo) { float dn = open * .92 * mix(arch, exp(-q.x * q.x * .28), smoothstep(0.0, .9, q.y - lo)) * smoothstep(3.4, 1.5, q.y); q.y = max(q.y - dn, 0.0); }
		else if (q.y > -1.2) q.y = min(q.y + open * .16 * arch * smoothstep(-1.2, 0.0, q.y), 0.0);
	} else { float k = (open - .35) * (kind == 1 ? .30 : .42), w = exp(-q.x * q.x * .35); if (q.y > 0.0) q.y -= k * w * smoothstep(0.0, .9, q.y) * smoothstep(3.2, 1.4, q.y); }
	if (!done) { q *= m.z; o = at(TEXTURE, m.xy + vec2(q.x * c - q.y * s, q.x * s + q.y * c)); }
	if (blink > .02 && eyes.z > eyes.x) {
		float D = eyes.z - eyes.x; vec2 e = p.x < .5 * (eyes.x + eyes.z) ? eyes.xy : eyes.zw; vec2 r = (p - e) / (D * vec2(.25, .19)); float yb = sqrt(max(0.0, 1.0 - r.x * r.x)), tl = mix(-yb, yb * .55, blink);
		if (abs(r.x) < 1.0 && r.y > -yb && r.y < tl) { vec3 sk = at(TEXTURE, e + vec2(r.x * D * .10, D * .34)).rgb * (.84 + .10 * r.y); o.rgb = mix(o.rgb, sk * (1.0 - .6 * (1.0 - smoothstep(0.0, .24, tl - r.y))), smoothstep(-yb, -yb + .2, r.y)); }
	}
	COLOR = o;
}

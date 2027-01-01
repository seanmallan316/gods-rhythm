// the inside of the way between two shrines: a long throat of night sky. a: round the wall, z: how deep in, fly: how far one has come, hue: the light of the land at its end
const vec3 WN[4] = { vec3(1.0, .26, .24), vec3(1.0, .74, .20), vec3(.24, .56, 1.0), vec3(.30, .86, .42) };
float wh(vec2 p) { return fract(sin(dot(p, vec2(127.1, 311.7))) * 43758.5453); }
vec3 throat(float a, float z, float fly, vec3 hue, vec3 hue2) {
	float t = a * .159155, Z = z + fly, tw = Z * .035; // the wall turns as it goes
	float n = textureLod(noise_t, vec2(t * 2.0 + tw * .7, Z * .021), 1.0).r, m = textureLod(noise_t, vec2(t * 4.0 + tw * 1.3, Z * .055 + n * .25), 1.0).g, f = textureLod(noise_t, vec2(t * 8.0 + tw * 2.0, Z * .030), 0.5).b;
	vec3 c = mix(vec3(.006, .012, .060), vec3(.055, .060, .26), smoothstep(.30, .72, n)); c = mix(c, hue * .42, smoothstep(.48, .80, m) * .85); c += mix(hue2, hue, n) * pow(smoothstep(.45, .92, n * .5 + f * .6), 3.0) * 1.5;
	for (int i = 0; i < 2; i++) { float k = i == 0 ? 46.0 : 90.0, L = i == 0 ? 3.4 : 1.7; vec2 q = vec2((t + tw * .5) * k, Z / L), id = floor(q); id.x = mod(id.x, k); float r = wh(id + float(i) * 17.0); vec2 p = fract(q) - vec2(.5); float s = smoothstep(.42, .0, abs(p.x)) * smoothstep(.5, .05, abs(p.y)) * step(.80, r); c += mix(vec3(.75, .88, 1.0), vec3(1.0, .84, .55), step(.93, r)) * s * s * (1.1 + r); } // stars, drawn out by the speed
	float w = t + Z * .030, st = 0.0; for (int i = 0; i < 2; i++) { float d = abs(fract(w + float(i) * .5) - .5); float ln = smoothstep(.030, .004, d) + .30 * exp(-d * d * 620.0); c += (i == 0 ? hue2 : hue) * ln * 1.9; } // the two strands of the song
	float g = fract(w * 2.0), rz = Z * .55, id = floor(rz), y = abs(fract(rz) - .5); float rung = smoothstep(.13, .03, y) * smoothstep(.02, .10, g) * smoothstep(.55, .50, g); c += WN[int(mod(id, 4.0))] * rung * .85; // and its four notes between them
	return c;
}

// Grass and flowers that stand where they stand: every blade, stem and petal is a shape of its own, seen from the side, from above, from anywhere
#include "lit.gdshaderinc"
#include "sun.gdshaderinc"
uniform float reach = 46.0; uniform float inner = 0.0; uniform float calm = 1.0; uniform float flat_ = 0.0; uniform float low = 0.0;
varying vec4 v_a; varying vec4 v_b; varying vec4 v_c; varying vec4 v_d;   // packed: see lit.gdshaderinc
void vertex() {
	vec3 o = MODEL_MATRIX[3].xyz; float d = distance(o, cam_at), r2 = INSTANCE_CUSTOM.y; float fade = smoothstep(reach, reach * .78, d + r2 * reach * .16) * smoothstep(inner * .80, inner, d + .01 + step(inner, .1)); if (rift.w > 5.0 && cleft(o.xz) > .3) fade = 0.0;
	vec3 p = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz - o, n = normalize(mat3(MODEL_MATRIX) * NORMAL); float hh = clamp(VERTEX.y, 0.0, 1.0), rnd = UV2.y; float kind = UV2.x + 8.0 * max(0.0, floor(INSTANCE_CUSTOM.z - .5)); v_b = vec4(COLOR.rgb, INSTANCE_CUSTOM.x);
	float big = length(MODEL_MATRIX[1].xyz), t = hh * hh, id = fract(r2 * 7.13 + (UV2.x < .5 ? rnd * 3.7 : 0.0)), fr = 1.5 + id * 1.6;
	// the wind comes over the land in waves, long across its way and short along it. Each wave lays the blades down, turns their pale side up and lets them spring back
	vec2 wd = vec2(.922, .387), wo = o.xz + p.xz; float S = length(wind.xz), run = wind.y; vec2 q0 = vec2(dot(wo, wd), dot(wo, vec2(-wd.y, wd.x)));
	float w1 = noise2(vec2(q0.x * .085 - run * .82, q0.y * .026 + run * .03)), w2 = noise2(vec2(q0.x * .33 - run * 2.5, q0.y * .15)), wave = smoothstep(.40, .68, w1) * (.72 + .56 * w2);
	float os = sin(TIME * fr * 1.7 + id * 37.0) * .60 + sin(TIME * fr * 3.9 + id * 91.0) * .30, bl = min(1.5, S * (.10 + 1.55 * wave + .22 * w2) * (1.0 + .22 * os) + .05 * os); vec2 bn = wd * bl + vec2(-wd.y, wd.x) * (.10 + .16 * wave) * S * sin(TIME * fr * 2.3 + id * 23.0);
	// whoever comes through pushes them aside and down; behind him they rise again, trembling
	vec3 pr = pressed(o); float dn = pr.z * (1.0 + .28 * sin(TIME * 13.0 + id * 9.0) * (1.0 - pr.z)); bn = bn * (1.0 - .8 * pr.z) + pr.xy * dn * 1.35; float bb = min(1.45, length(bn)) * mix(calm, 1.0, pr.z), bk = length(bn) > .001 ? bb / length(bn) : 0.0;
	p.xz += bn * bk * big * .60 * t; p.y *= 1.0 - min(.88, .22 * bb * bb * hh + .66 * dn); p += shoved(o) * t * 1.4; v_d = vec4(UV, wave * S * hh * (1.0 - pr.z) - .42 * pr.z, kind);
	p *= fade; if (fade < .02) p = vec3(0.0, -3.0, 0.0); v_a = vec4(o + p, hh); v_c = vec4(n, rnd); VERTEX = (inverse(MODEL_MATRIX) * vec4(o + p, 1.0)).xyz; NORMAL = normalize((inverse(MODEL_MATRIX) * vec4(n, 0.0)).xyz);
}
void fragment() {
	vec3 wp = v_a.xyz, tint = v_b.rgb, gn = v_c.xyz; float hh = v_a.w, dry = v_b.a, rnd = v_c.w, edge = v_d.x, al = v_d.y, sheen = v_d.z; int so = int(v_d.w + .5), part = so % 8, kn = so / 8; vec4 gv = texture(noise_t, wp.xz * .058); vec3 c; float hh2 = mix(hh, .22 + .58 * al, low); if (low > .5 && part == 3) hh2 = .62; float ao = mix(.34, 1.0, smoothstep(.0, .55, hh2)) * (1.0 - .45 * low), thin = .75, sp = 0.0; vec3 N = normalize(gn); if (dot(N, normalize(cam_at - wp)) < 0.0) N = -N; float mid = abs(edge - .5) * 2.0;
	if (part == 0) { // a blade: dark at the foot, light runs up its folded middle
		vec3 a = mix(vec3(.020, .070, .012), vec3(.24, .14, .045), dry), b = mix(vec3(.110, .245, .046), vec3(.62, .43, .13), dry), e = mix(vec3(.385, .545, .165), vec3(1.0, .80, .36), dry); c = mix(mix(a, b, smoothstep(.0, .48, hh2)), e, smoothstep(.40, 1.0, hh2)); c *= mix(.74, 1.24, rnd) * tint; c *= 1.0 + .30 * smoothstep(.30, .0, mid) - .16 * smoothstep(.6, 1.0, mid); c *= mix(vec3(.86, .96, .90), vec3(1.10, 1.01, .74), smoothstep(.25, .75, gv.r)); }
	else if (part == 4) { c = (kn == 0 ? vec3(1.1, .22, .12) : kn == 1 ? vec3(1.15, .74, .08) : kn == 2 ? vec3(.26, .40, 1.1) : kn == 3 ? vec3(1.0) : vec3(.44, .20, .95)) * mix(.7, 1.05, edge); ao = 1.0; }   // far off a head is a fleck of colour
	else if (part == 1) { c = tint * tint * mix(.62, 1.10, smoothstep(.0, .75, edge)) * mix(.88, 1.12, rnd); c *= 1.0 - .18 * smoothstep(.45, .55, fract(edge * 5.0)) * step(edge, .7); if (al > .01) { c = mix(c * mix(1.25, .70, al), vec3(.14, .26, .10), smoothstep(.74, 1.0, al) * .85); c *= mix(.50, 1.15, edge); } ao = 1.0; thin = .9; }   // petal: edge runs from the heart outwards
	else if (part == 2) { c = mix(vec3(.95, .56, .06), vec3(.12, .05, .03), step(.55, dry)) * mix(.65, 1.15, fract(sin(dot(floor(wp.xz * 260.0), vec2(12.9, 78.2))) * 437.5)); ao = 1.0; thin = .2; }
	else { c = mix(vec3(.030, .100, .020), vec3(.16, .36, .055), smoothstep(.0, .7, hh2)) * mix(.8, 1.2, rnd); c *= 1.0 + .35 * smoothstep(.22, .0, mid); }
	c *= 1.0 + (sheen > 0.0 ? sheen * vec3(1.25, 1.15, 1.30) : vec3(sheen)) * (part == 1 ? .4 : 1.0);
	c = drained(c, wp); c *= 1.0 - wet * .2; float cl = clouds(wp); vec3 Ns = normalize(mix(N, vec3(0.0, 1.0, 0.0), flat_ + .42)); matter(.70, thin, .55, sp); l_tc = part == 1 ? vec3(1.0, .92, .80) : vec3(.86, 1.0, .26);
	NORMAL = normalize((VIEW_MATRIX * vec4(Ns, 0.0)).xyz); ALBEDO = c * cl * .92; vec3 V = normalize(cam_at - wp), H = normalize(V + sun_d); float sh = pow(max(0.0, dot(N, H)), 22.0) * smoothstep(.2, .8, hh) * (part == 0 ? .07 : .04); EMISSION = c * around(Ns, ao, .75) * (part == 0 || part == 3 ? vec3(1.08, 1.0, .54) : vec3(1.0)) + sun_c * sh * cl * (1.0 - night * .7) * (1.0 + wet * 2.0); ROUGHNESS = 1.0; FOG = air(wp);
}

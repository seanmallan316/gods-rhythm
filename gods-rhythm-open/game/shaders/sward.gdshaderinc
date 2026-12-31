// Grass and flowers that stand where they stand: every blade, stem and petal is a shape of its own, seen from the side, from above, from anywhere
#include "lit.gdshaderinc"
#include "sun.gdshaderinc"
uniform float reach = 46.0; uniform float inner = 0.0; uniform float calm = 1.0; uniform float flat_ = 0.0; uniform float low = 0.0;
varying vec3 wp; varying vec3 tint; varying float hh; varying flat int part; varying vec3 gn; varying float rnd; varying float dry; varying float edge; varying float al; varying float dry2;
void vertex() {
	vec3 o = MODEL_MATRIX[3].xyz; float d = distance(o, cam_at), r2 = INSTANCE_CUSTOM.y; float fade = smoothstep(reach, reach * .78, d + r2 * reach * .16) * smoothstep(inner * .80, inner, d + .01 + step(inner, .1)); if (rift.w > 5.0 && cleft(o.xz) > .3) fade = 0.0;
	vec3 p = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz - o, n = normalize(mat3(MODEL_MATRIX) * NORMAL); hh = clamp(VERTEX.y, 0.0, 1.0); part = int(UV2.x + .5); rnd = UV2.y; tint = COLOR.rgb; dry = INSTANCE_CUSTOM.x; edge = UV.x; al = UV.y; dry2 = INSTANCE_CUSTOM.z - 1.0;
	float big = length(MODEL_MATRIX[1].xyz), t = hh * hh, id = fract(r2 * 7.13 + rnd * 3.7), fr = 1.3 + id * 1.3; vec3 g = gust(o.xz, TIME); float os = sin(TIME * fr + id * 37.0) * .60 + sin(TIME * fr * 2.27 + id * 91.0) * .26 + sin(TIME * fr * .41 + r2 * 13.0) * .34; vec2 bn = g.xz * (.60 + .50 * os) + vec2(-g.z, g.x) * .26 * sin(TIME * fr * 1.31 + id * 23.0); float bl = min(1.1, length(bn));
	p.xz += bn * big * .42 * t * calm; p.y -= bl * bl * big * .17 * t * calm; p += shoved(o) * t * 1.2; vec2 dh = o.xz + p.xz * .5 - hero.xz; float l = length(dh); if (l < 1.3 && abs(o.y - hero.y) < 1.6) { float k = 1.0 - smoothstep(.25, 1.3, l); p.xz += dh / max(l, .1) * k * .55 * hh; p.y *= 1.0 - .45 * k; }
	p *= fade; if (fade < .02) p = vec3(0.0, -3.0, 0.0); wp = o + p; gn = n; VERTEX = (inverse(MODEL_MATRIX) * vec4(wp, 1.0)).xyz; NORMAL = normalize((inverse(MODEL_MATRIX) * vec4(n, 0.0)).xyz);
}
void fragment() {
	vec4 gv = texture(noise_t, wp.xz * .058); vec3 c; float hh2 = mix(hh, .22 + .58 * al, low); if (low > .5 && part == 3) hh2 = .62; float ao = mix(.34, 1.0, smoothstep(.0, .55, hh2)) * (1.0 - .45 * low), thin = .75, sp = 0.0; vec3 N = normalize(gn); if (dot(N, normalize(cam_at - wp)) < 0.0) N = -N; float mid = abs(edge - .5) * 2.0;
	if (part == 0) { // a blade: dark at the foot, light runs up its folded middle
		vec3 a = mix(vec3(.020, .070, .012), vec3(.24, .14, .045), dry), b = mix(vec3(.105, .300, .030), vec3(.62, .43, .13), dry), e = mix(vec3(.40, .66, .10), vec3(1.0, .80, .36), dry); c = mix(mix(a, b, smoothstep(.0, .48, hh2)), e, smoothstep(.40, 1.0, hh2)); c *= mix(.74, 1.24, rnd) * tint; c *= 1.0 + .30 * smoothstep(.30, .0, mid) - .16 * smoothstep(.6, 1.0, mid); c *= mix(vec3(.62, .92, .96), vec3(1.14, 1.02, .62), smoothstep(.25, .75, gv.r)); }
	else if (part == 4) { int kn = int(dry2 + .5); c = (kn == 0 ? vec3(1.1, .22, .12) : kn == 1 ? vec3(1.15, .74, .08) : kn == 2 ? vec3(.26, .40, 1.1) : kn == 3 ? vec3(1.0) : vec3(.44, .20, .95)) * mix(.7, 1.05, edge); ao = 1.0; }   // far off a head is a fleck of colour
	else if (part == 1) { c = tint * tint * mix(.62, 1.10, smoothstep(.0, .75, edge)) * mix(.88, 1.12, rnd); c *= 1.0 - .18 * smoothstep(.45, .55, fract(edge * 5.0)) * step(edge, .7); if (al > .01) { c = mix(c * mix(1.25, .70, al), vec3(.14, .26, .10), smoothstep(.74, 1.0, al) * .85); c *= mix(.50, 1.15, edge); } ao = 1.0; thin = .9; }   // petal: edge runs from the heart outwards
	else if (part == 2) { c = mix(vec3(.95, .56, .06), vec3(.12, .05, .03), step(.55, dry)) * mix(.65, 1.15, fract(sin(dot(floor(wp.xz * 260.0), vec2(12.9, 78.2))) * 437.5)); ao = 1.0; thin = .2; }
	else { c = mix(vec3(.030, .100, .020), vec3(.16, .36, .055), smoothstep(.0, .7, hh2)) * mix(.8, 1.2, rnd); c *= 1.0 + .35 * smoothstep(.22, .0, mid); }
	c = drained(c, wp); c *= 1.0 - wet * .2; float cl = clouds(wp); vec3 Ns = normalize(mix(N, vec3(0.0, 1.0, 0.0), flat_ + .42)); matter(.70, thin, .55, sp); l_tc = part == 1 ? vec3(1.0, .92, .80) : vec3(.86, 1.0, .26);
	NORMAL = normalize((VIEW_MATRIX * vec4(Ns, 0.0)).xyz); ALBEDO = c * cl * .92; vec3 V = normalize(cam_at - wp), H = normalize(V + sun_d); float sh = pow(max(0.0, dot(N, H)), 22.0) * smoothstep(.2, .8, hh) * (part == 0 ? .16 : .06); EMISSION = c * around(Ns, ao, .75) + sun_c * sh * cl * (1.0 - night * .7) * (1.0 + wet * 2.0); ROUGHNESS = 1.0; FOG = air(wp);
}

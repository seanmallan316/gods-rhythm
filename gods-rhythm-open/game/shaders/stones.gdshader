shader_type spatial; render_mode ambient_light_disabled, specular_disabled, cull_back, skip_vertex_transform;
// The stones of a road as they stand in the earth, each a body of its own (tools/paving.py bodies()). One piece is 2.4 m of road, bent along its curve here.
// The matrix of an instance is no matrix but twelve numbers: from, direction, to, direction, how far along, what fills the gaps, moss, width
#include "lit.gdshaderinc"
#include "sun.gdshaderinc"
uniform sampler2DArray road_n : filter_linear_mipmap_anisotropic, repeat_enable; uniform sampler2DArray road_c : filter_linear_mipmap_anisotropic, repeat_enable; uniform sampler2DArray surf : source_color, filter_linear_mipmap, repeat_enable; uniform float stand = 30.0; uniform vec2 focus = vec2(0.0); uniform vec2 span = vec2(0.0, 99.0);
varying vec3 wp; varying vec3 wn_; varying vec4 rv; varying vec4 tn; varying vec4 st; varying flat vec2 kf; // rv: across, along, edge, how high.  st: stone, moss, chance, how far it stands out.  kf: paving, filling
const float HW = 2.30; const float SEG = 2.4;
float ruts(vec2 r) { return 0.0; } // no wagon has run here: two brown lines far off, where the stones do not stand yet, looked like a track that vanishes
void vertex() {
	vec2 p0 = MODEL_MATRIX[0].xy, d0 = vec2(MODEL_MATRIX[0].z, MODEL_MATRIX[1].x), p1 = MODEL_MATRIX[1].yz, d1 = MODEL_MATRIX[2].xy; float s0 = MODEL_MATRIX[2].z, fill = MODEL_MATRIX[3].x, moss = MODEL_MATRIX[3].y, w0 = MODEL_MATRIX[3].z, w1 = INSTANCE_CUSTOM.y, sq = INSTANCE_CUSTOM.w; float id = CUSTOM0.x;
	float L = distance(p0, p1); vec2 mid = UV2; float tm = mid.y / SEG, t = VERTEX.z / SEG; vec2 dm = normalize(mix(d0, d1, tm)), cm = mix(p0, p1, tm) + vec2(-dm.y, dm.x) * mid.x;
	float ax = abs(mid.x) + (noise2(cm * 1.3 + 4.0) - .5) * .35, e = smoothstep(HW - 1.05, HW + .10, ax), gone = step(id, e * 1.04); gone = max(gone, step(min(mix(w0, w1, tm), HW) - .12, abs(mid.x)));
	if (sq > .5) gone = max(step(textureLod(ground2_map, w_uv(cm), 0.0).b, .40 + .10 * CUSTOM0.w), 0.0);
	float D = distance(vec3(cm.x, cam_at.y, cm.y), cam_at), F = distance(cm, focus), g = smoothstep(stand, stand * .70, F); if (F < span.x || F >= span.y) gone = 1.0;
	float t2 = t * t, t3 = t2 * t; vec2 c = (2.0 * t3 - 3.0 * t2 + 1.0) * p0 + (t3 - 2.0 * t2 + t) * L * d0 + (3.0 * t2 - 2.0 * t3) * p1 + (t3 - t2) * L * d1, d = normalize((6.0 * t2 - 6.0 * t) * (p0 - p1) + (3.0 * t2 - 4.0 * t + 1.0) * L * d0 + (3.0 * t2 - 2.0 * t) * L * d1), side = vec2(-d.y, d.x), w = c + side * VERTEX.x;
	float rt = sq > .5 ? 0.0 : ruts(vec2(mid.x, mid.y + s0)); float z = VERTEX.y * (sq > .5 ? .64 : .84) - rt * .046 - (CUSTOM0.w > .93 ? .025 : 0.0); wp = vec3(w.x, h_lin(w) + .022 + z * g - .06 * (1.0 - g), w.y); vec3 sl = textureLod(slope_map, w_uv(w), 0.0).rgb;
	wn_ = normalize(vec3(side.x, 0.0, side.y) * NORMAL.x + vec3(0.0, 1.0, 0.0) * NORMAL.y + vec3(d.x, 0.0, d.y) * NORMAL.z + vec3(sl.r * 2.0 - 1.0, 0.0, sl.g * 2.0 - 1.0) * max(NORMAL.y, 0.0)); rv = vec4(VERTEX.x, VERTEX.z + s0, CUSTOM0.y, CUSTOM0.z); tn = vec4(lin(COLOR.rgb) * 1.12, rt); st = vec4(id, moss, CUSTOM0.w, g); kf = vec2(INSTANCE_CUSTOM.z, fill);
	VERTEX = (VIEW_MATRIX * vec4(wp, 1.0)).xyz; NORMAL = (VIEW_MATRIX * vec4(wn_, 0.0)).xyz; vec4 q = PROJECTION_MATRIX * vec4(VERTEX, 1.0); q.z *= 1.002 + smoothstep(8.0, 40.0, D) * .008; POSITION = gone > .5 ? vec4(0.0, 0.0, -9.0, 1.0) : q;
}
void fragment() {
	float D = distance(wp, cam_at), nr = smoothstep(26.0, 6.0, D); vec3 n = normalize(wn_), V = normalize(cam_at - wp); vec3 uv = vec3(rv.xy * vec2(1.0 / 4.8, 1.0 / 9.6) + vec2(.5, 0.0), kf.x); vec3 m = texture(road_c, uv).rgb, q = texture(road_n, uv).rgb; vec2 W = wp.xz; float n1 = noise2(W * .33), n2 = noise2(W * 1.3 + 4.0), n3 = noise2(W * 5.1), id = st.x, up = clamp(n.y, 0.0, 1.0), sidew = 1.0 - smoothstep(.45, .80, up);
	float f1 = fract(id * 7.31), f2 = fract(id * 13.7); vec3 c = tn.rgb * mix(.80, m.r, up) * mix(.60, 1.30, f1 * f1 * .5 + f1 * .5) * mix(vec3(1.18, .99, .82), vec3(.86, .97, 1.14), f2); c = mix(c, vec3(lum(c)), .10);
	vec2 sv = abs(n.x) > abs(n.z) ? wp.zy : wp.xy; vec3 gr = mix(texture(surf, vec3(W * .55, 17.0)).rgb, texture(surf, vec3(sv * vec2(.8, 1.6), 17.0)).rgb, sidew); c *= mix(1.0, .50 + lum(gr) * 2.0, .70);
	// age: feet have polished the top, frost has bitten the rim, rain has washed the sides, earth clings to the foot
	float rim = smoothstep(.45, .95, rv.z) * smoothstep(.30, .62, noise2(W * 9.0 + id * 40.0)); c *= 1.0 + rim * .42 * nr; float pit = smoothstep(.60, .74, noise2(W * 23.0 + id * 9.0)) * nr; c *= 1.0 - pit * .34; float stain = smoothstep(.46, .70, noise2(W * 2.7 + id * 5.0)); c *= mix(vec3(1.0), vec3(.74, .70, .62), stain * .55); float crack = (1.0 - smoothstep(.0, .035, abs(noise2(W * 3.1 + id * 71.0) - .5))) * step(.55, f2) * nr; c *= 1.0 - crack * .55 * up;
	float lich = smoothstep(.66, .72, noise2(W * 6.3 + id * 23.0)) * step(.35, f1) * up; c = mix(c, mix(vec3(.50, .52, .40), vec3(.62, .50, .22), step(.8, f2)) * (.22 + 1.5 * lum(tn.rgb)), lich * .45 * step(.05, st.y + .06));
	vec3 soil = texture(surf, vec3(W * .42, kf.y)).rgb * (kf.y == 2.0 ? vec3(.98, .84, .70) : vec3(1.0)); float low = smoothstep(.62, .0, rv.w + (n3 - .5) * .35); c = mix(c, soil * .62, low * .85); c = mix(c, soil * .95, tn.w * .52 * up * smoothstep(.25, .6, n3 + .1));
	vec3 wash = texture(wash_map, w_uv(W)).rgb, g = (dot(texture(surf, vec3(W * .5, 0.0)).rgb, vec3(.3, .6, .1)) * 2.7 + .16) * wash * vec3(1.02, 1.06, .86); float ms = st.y * smoothstep(.40, .68, n1 * .55 + n3 * .30 + sidew * .16 + low * .14) * (1.0 - tn.w); c = mix(c, g * .80, ms); if (kf.y == 5.0) { float sn = smoothstep(.46, .62, n1 * .7 + n2 * .3) * smoothstep(.55, .85, up); c = mix(c, vec3(.86, .92, 1.04), sn * .95); }
	float ao = mix(.26, 1.0, smoothstep(.02, .80, rv.w)); float big = noise2(W * .011 + 3.0), mid = noise2(W * .06 + 8.0); c *= mix(vec3(.76, .84, .97), vec3(1.10, 1.04, .90), big * .55 + mid * .45); vec3 sd = texture(shade_map, w_uv(W)).rgb; c *= 1.0 - sd.r * vec3(.60, .52, .36); c *= 1.0 - wet * .34; c = drained(clamp(c, 0.0, 1.0), wp);
	vec2 b = (q.rg - .5) * 1.6 * nr * up; vec3 nn = normalize(n - vec3(b.x, 0.0, b.y) * .55 + (vec3(noise2(W * 17.0), .5, noise2(W * 17.0 + 7.0)) - .5) * .55 * nr); matter(.10, 0.0, .86, 0.0); NORMAL = normalize((VIEW_MATRIX * vec4(nn, 0.0)).xyz); ALBEDO = c * clouds(wp) * mix(.55, 1.0, ao); ROUGHNESS = 1.0; float gl = pow(max(dot(reflect(-V, nn), sun_d), 0.0), 16.0); EMISSION = c * around(nn, ao, .1) + c * sun_c * gl * (.12 + wet * .7) * nr * up;
	float pw = wet * smoothstep(.5, .9, nn.y) * .5 * nr; if (pw > .02) { vec3 rn = normalize(mix(nn, vec3(0.0, 1.0, 0.0), .5)); EMISSION += skyenv(reflect(-V, rn), 3.0) * (.04 + .75 * pow(1.0 - max(0.0, dot(V, rn)), 4.0)) * pw; }
	FOG = air(wp);
}

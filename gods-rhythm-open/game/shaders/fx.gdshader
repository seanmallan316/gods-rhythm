shader_type spatial; render_mode unshaded, cull_disabled, shadows_disabled, depth_draw_never, blend_premul_alpha, fog_disabled;
// painted effects: each lies on a little ink, so that it reads on bright ground without a white-out
#include "lit.gdshaderinc"
varying flat vec4 cu; varying vec4 co; varying vec3 wp;
float hh(float n) { return fract(sin(n * 12.9898) * 43758.5453); }
void vertex() {
	cu = INSTANCE_CUSTOM; co = COLOR; float k = floor(cu.x + .5); vec3 o = MODEL_MATRIX[3].xyz; float s = length(MODEL_MATRIX[0].xyz); vec3 w;
	if (k == 2.0 || k == 9.0) w = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	else if (k == 3.0) { vec3 d = normalize(MODEL_MATRIX[1].xyz), t = normalize(cross(d, o - INV_VIEW_MATRIX[3].xyz)); w = o + d * VERTEX.y * length(MODEL_MATRIX[1].xyz) + t * VERTEX.x * s; }   // a streak along its flight
	else { float r = k == 4.0 || k == 5.0 || k == 8.0 ? 0.0 : cu.z; vec3 a = INV_VIEW_MATRIX[0].xyz, b = INV_VIEW_MATRIX[1].xyz; w = o + ((a * cos(r) + b * sin(r)) * VERTEX.x + (-a * sin(r) + b * cos(r)) * VERTEX.y) * s + (k == 0.0 ? INV_VIEW_MATRIX[2].xyz * s * .3 : vec3(0.0)); }
	wp = w; POSITION = PROJECTION_MATRIX * VIEW_MATRIX * vec4(w, 1.0);
}
void fragment() {
	int K = int(cu.x + .5); vec2 u = vec2(UV.x, UV.y), d = u * 2.0 - 1.0; float r = length(d), ag = cu.y, an = atan(d.y, d.x), rn = cu.w; vec3 C = lin(clamp(co.rgb, 0.0, 1.0)), c = vec3(0.0); float k = 0.0; vec3 lt = amb_u * 1.5 + sun_c * .42;
	if (K == 0) { float n = texture(noise_t, u * .33 + rn * 7.0).r * .6 + texture(noise_t, u * .9 + rn * 3.0).g * .4; k = smoothstep(1.02, .55, r + (n - .5) * 1.1 + ag * ag * .75) * (1.0 - ag * ag); float li = clamp(.55 - d.x * .25 - d.y * .5 + (n - .5) * .8, 0.0, 1.0); c = C * (amb_u * 1.5 + sun_c * .42 * smoothstep(.35, .65, li)) * k; }
	else if (K == 1) { k = smoothstep(1.0, .55, r) * (1.0 - ag * ag * ag); c = (amb_u * 1.7 + sun_c * .55) * C * (.55 + .75 * smoothstep(.1, -.7, d.y + d.x * .4)) * k; k *= .85; }
	else if (K == 2) { float n = texture(noise_t, vec2(an * .4775 + rn * 3.0, ag * .35 + rn)).r, w = .075 * (1.0 - ag) + .016, e = abs(r - .84 + (n - .5) * .12 * ag); float a = smoothstep(w, w * .3, e) * smoothstep(ag * 1.15 - .42, ag * 1.15 - .22, n), q = smoothstep(w * 2.6, 0.0, e) * .28 * (1.0 - ag); c = mix(C * 1.5, vec3(1.6, 1.5, 1.2), smoothstep(w * .5, 0.0, e) * .5) * a; k = max(a * .7, q); }
	else if (K == 9) { float n = texture(noise_t, vec2(an * .32, r * .5)).r, w = .05 + .05 * (1.0 - ag); k = smoothstep(w, w * .3, abs(r - .86)) * (1.0 - ag) * smoothstep(.30, .62, n + .2) * .8; c = (amb_u * 1.5 + sun_c * .55) * C * k; }   // a ring on water
	else if (K == 3) { float y = 1.0 - u.y; k = (1.0 - abs(d.x)) * smoothstep(0.0, .75, y) * smoothstep(1.0, .92, y) * (1.0 - ag * ag); c = mix(C * 1.9, vec3(2.4, 2.1, 1.5), smoothstep(.5, 1.0, y) * .6) * k * 1.4; k *= .35; }
	else if (K == 4) { float a = cu.z + ag * 7.0, cs = cos(a), sn = sin(a); vec2 e = mat2(vec2(cs, -sn), vec2(sn, cs)) * d; e.y /= .30 + .45 * abs(sin(ag * 17.0 + rn * 20.0)); float w = .62 * (1.0 - e.x * e.x * 1.2); k = smoothstep(w, w - .12, abs(e.y)) * step(abs(e.x), .91) * step(ag, .96); c = C * (amb_u * 1.6 + sun_c * .5) * (e.y > 0.0 ? 1.15 : .72) * (1.0 - .35 * smoothstep(.07, .0, abs(e.y))) * k; }
	else if (K == 5) { float a = cu.z + ag * 11.0, cs = cos(a), sn = sin(a); vec2 e = mat2(vec2(cs, -sn), vec2(sn, cs)) * d; k = smoothstep(.62, .54, max(abs(e.x) * .8 + abs(e.y) * .35, abs(e.y) * 1.5)) * step(ag, .94); c = C * (amb_u * 1.5 + sun_c * .5 * (.4 + .8 * step(e.y, .05))) * k; }
	else if (K == 6) { float rm = pow(clamp(r, 0.0, 1.0), 5.0) * smoothstep(1.0, .90, r) * (.55 + .45 * smoothstep(.3, -.8, d.y)), hl = smoothstep(.16, .05, length((d - vec2(-.30, -.42)) * vec2(1.0, 1.5))) + .35 * smoothstep(.5, .9, r) * smoothstep(1.0, .9, r) * smoothstep(.2, .9, d.y); float f = 1.0 - ag * ag * ag; c = lt * C * (rm * 1.1 + hl * 1.6 + .10 * step(r, .95)) * f; k = (rm * .25 + hl * .4) * f; }
	else if (K == 8) { float a0 = rn * 6.2832, st = .3696, s = floor((an + 3.1416) / st), f = fract((an + 3.1416) / st) - .5, L = (.22 + .78 * pow(hh(s + rn * 91.0), 1.6)) * (.52 + .62 * pow(abs(cos(an - a0)), 3.0)), w = max(0.0, 1.0 - r / L) * (.10 + .26 * hh(s * 1.7 + rn * 37.0)); float in0 = ag * ag * .75, a = smoothstep(w, w * .45, abs(f)) * step(.001, w) * smoothstep(in0, in0 + .09, r + .05), cor = smoothstep(max(.012, .20 * (1.0 - ag * 1.4)), .0, r) * step(ag, .7); float ik = smoothstep(w * 1.9 + .02, w * .8, abs(f)) * smoothstep(1.0, .5, r) * .5 * (1.0 - ag); a = max(a, cor); float fa = 1.0 - smoothstep(.6, 1.0, ag); c = mix(C * 2.2, vec3(2.6, 2.4, 1.9), max(cor, smoothstep(L * .42, 0.0, r) * .6)) * a * fa; k = max(a, ik) * fa; }
	else if (K == 10) { float cr = max(0.0, 1.0 - r); k = pow(cr, 3.0) * .9 + cr * (.012 / (abs(d.x) * abs(d.y) * 1.6 + .012)); c = mix(C * 1.8, vec3(2.2), cr * cr) * min(k, 1.6) * (1.0 - ag * ag); k = 0.0; }
	else if (K == 11) { float n = texture(noise_t, vec2(an * .32 + TIME * .25, r * .5 - TIME * .35)).r; float b = smoothstep(.56, .48, r), rm = smoothstep(.30, .54, r) * b, hl = pow(max(0.0, 1.0 - r * 1.05), 2.4); c = (mix(C * .35, C * 1.7, smoothstep(.35, .7, n + rm * .5)) + vec3(1.4) * smoothstep(.20, .05, length(d - vec2(-.18, -.20)))) * b + C * hl * 1.1 * (1.0 - b); k = b * .95; }
	else { float q = max(0.0, 1.0 - r); c = C * (q * q * .75 + pow(q, 6.0) * 1.4) * (1.0 - ag) * 1.6; k = 0.0; }
	if (k < .003 && lum(c) < .003) discard; ALBEDO = c * co.a; ALPHA = k * co.a;
}

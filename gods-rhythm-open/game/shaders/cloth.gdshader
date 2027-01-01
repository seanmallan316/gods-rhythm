shader_type spatial; render_mode ambient_light_disabled, cull_disabled;
// a smooth sheet through a coarse net of points
#include "lit.gdshaderinc"
#include "sun.gdshaderinc"
uniform vec3 pts[72]; uniform int nx = 7; uniform int ny = 9; uniform bool ring = false; uniform int kind = 0; uniform float taut = 0.0; uniform sampler2D plaid : source_color, filter_linear_mipmap_anisotropic, repeat_enable; uniform sampler2D braid : source_color, filter_linear_mipmap_anisotropic, repeat_enable; uniform float flash = 0.0; varying vec3 wp;
vec4 cr(float u) { float u2 = u * u, u3 = u2 * u; return vec4(-.5 * u3 + u2 - .5 * u, 1.5 * u3 - 2.5 * u2 + 1.0, -1.5 * u3 + 2.0 * u2 + .5 * u, .5 * u3 - .5 * u2); }
vec4 cd(float u) { float u2 = u * u; return vec4(-1.5 * u2 + 2.0 * u - .5, 4.5 * u2 - 5.0 * u, -4.5 * u2 + 4.0 * u + .5, 1.5 * u2 - u); }
int ix(int i) { return ring ? (i + nx) % nx : clamp(i, 0, nx - 1); }
void vertex() {
	float s = UV.x * float(ring ? nx : nx - 1), t = UV.y * float(ny - 1); int i = min(int(floor(s)), ring ? nx - 1 : nx - 2), j = min(int(floor(t)), ny - 2); float fu = s - float(i), fv = t - float(j); vec4 a = cr(fu), da = cd(fu), b = cr(fv), db = cd(fv); vec3 P = vec3(0.0), U = vec3(0.0), V = vec3(0.0);
	for (int r = 0; r < 4; r++) { vec3 q = vec3(0.0), dq = vec3(0.0); int jj = clamp(j + r - 1, 0, ny - 1) * nx; for (int c = 0; c < 4; c++) { vec3 k = pts[jj + ix(i + c - 1)]; q += k * a[c]; dq += k * da[c]; } P += q * b[r]; U += dq * b[r]; V += q * db[r]; }
	vec3 n = normalize(cross(V, U)); if (kind == 0) { float lo = 1.0 - taut * .9, w = (sin(UV.x * 31.0) * .010 * UV.y + sin(UV.x * 57.0 + 1.0) * .004 * UV.y) * lo; P += n * w; n = normalize(n - normalize(U) * (cos(UV.x * 31.0) * .30 + cos(UV.x * 57.0 + 1.0) * .18) * UV.y * .8 * lo); } else { float w = sin(UV.x * 6.2832 * 15.0) * .010 * UV.y; P += n * w; n = normalize(n - normalize(U) * cos(UV.x * 6.2832 * 15.0) * .42 * UV.y); }
	wp = P; VERTEX = P; NORMAL = n;
}
void fragment() {
	// woven wool (tools/plaid.py); the cloak is edged with a plaited cord, both end in loose threads
	vec2 q = UV, m = kind == 0 ? vec2(3.2, 3.6) : vec2(5.0, 1.35); float D = distance(wp, cam_at), fr = kind == 0 ? .966 : .945, tk = kind == 0 ? 230.0 : 330.0, tid = floor(q.x * tk), tx = abs(fract(q.x * tk) - .5); vec4 t = texture(plaid, q * m + vec2(.02, 0.0)); vec3 c = t.rgb; float h = t.a, gold = 0.0;
	if (q.y > fr) { float r1 = fract(sin(tid * 12.9898) * 43758.5453), e = (q.y - fr) / (1.0 - fr); if (D < 12.0) { if (tx > .36 - .14 * e || e > .45 + .55 * r1) discard; } else if (e > .62) discard; c *= .80 + .3 * r1; h = 1.0 - tx * 2.0; }
	float wide = .046, ed = kind == 0 ? min(min(q.x, 1.0 - q.x) * 1.15, (fr - .004 - q.y)) : 9.0; bool side_ = kind == 0 && min(q.x, 1.0 - q.x) * 1.15 < fr - .004 - q.y;
	if (ed < wide && ed > 0.0 && q.y < fr) { vec4 b = texture(braid, vec2((side_ ? q.y * 5.2 : q.x * 4.6), ed / wide)); gold = smoothstep(.02, .06, b.a); c = mix(c * .5, b.rgb, gold); h = mix(h, b.a * 3.0, gold); } else if (ed < wide * 1.35) c *= mix(.55, 1.0, (ed - wide) / (wide * .35));
	vec3 n = normalize(NORMAL); if (dot(n, VIEW) < 0.0) n = -n; bool inside_ = !FRONT_FACING; if (D < 12.0) n = relief(VERTEX, n, h, mix(.0011, .0019, gold) * smoothstep(12.0, 4.0, D)); vec3 N = normalize((INV_VIEW_MATRIX * vec4(n, 0.0)).xyz); float ao = mix(.60, 1.0, smoothstep(0.0, .22, q.y)) * (inside_ ? .66 : 1.0); float nv = max(0.0, dot(n, VIEW)), r = smoothstep(.45, 1.0, 1.0 - nv);
	c = drained(c, wp); c *= 1.0 - wet * .28; matter(.45, .30, mix(.92, .55, gold), mix(.25, .9, gold)); l_tc = vec3(.60, .80, 1.0); NORMAL = n; ALBEDO = c * mix(1.0, clouds(wp), 1.0 - mood.z); EMISSION = c * around(N, ao, .45) + c * fill_c * .5 + (min(sun_c, vec3(1.6)) * .18 + amb_u * .6) * r * r * (.10 + c * 1.4) * smoothstep(-.3, .5, N.y) + vec3(1.0, .35, .25) * flash * .6; ROUGHNESS = 1.0; FOG = air(wp);
}

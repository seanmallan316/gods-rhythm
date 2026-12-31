shader_type spatial; render_mode ambient_light_disabled, cull_disabled;
// a smooth sheet through a coarse net of points
#include "lit.gdshaderinc"
#include "sun.gdshaderinc"
uniform vec3 pts[72]; uniform int nx = 7; uniform int ny = 9; uniform bool ring = false; uniform int kind = 0; uniform float taut = 0.0; varying vec3 wp;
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
	vec2 q = UV; vec3 c; float th = .92 + .08 * sin(q.x * 420.0) * sin(q.y * 460.0); vec3 navy = vec3(.05, .11, .34), blue = vec3(.09, .27, .62), green = vec3(.05, .24, .30), gold = vec3(.92, .66, .22), pale = vec3(.52, .70, .92);
	vec2 f = fract(q * (kind == 0 ? vec2(3.0, 4.2) : vec2(9.0, 2.2))); float diag = step(.5, fract((q.x * (kind == 0 ? 95.0 : 285.0) + q.y * (kind == 0 ? 133.0 : 70.0)))); vec3 a = mix(navy, blue, step(.16, f.x) * step(f.x, .56)), b = mix(navy, blue, step(.16, f.y) * step(f.y, .56)); a = mix(a, green, step(.70, f.x) * step(f.x, .90)); b = mix(b, green, step(.70, f.y) * step(f.y, .90)); c = mix(a, b, mix(.30, .70, diag)); c = mix(c, pale, max(step(abs(f.x - .36), .016), step(abs(f.y - .36), .016)) * .55); c = mix(c, gold, max(step(abs(f.x - .80), .012), step(abs(f.y - .80), .012)) * .7);
	float e = kind == 0 ? min(min(q.x, 1.0 - q.x) * .9, 1.0 - q.y) : 1.0 - q.y, hem = kind == 0 ? .030 : .13; if (e < hem) { c = gold * (.80 + .2 * sin(e / hem * 9.4)); if (kind == 1 && e > .03 && e < .10) c = mix(c, navy, step(.5, fract(q.x * 26.0)) * step(abs(e - .065), .022)); } else if (e < hem * 1.5) c *= .55;
	c = lin(clamp(c * th, 0.0, 1.0)); vec3 n = normalize(NORMAL); if (dot(n, VIEW) < 0.0) n = -n; bool inside_ = !FRONT_FACING; vec3 N = normalize((INV_VIEW_MATRIX * vec4(n, 0.0)).xyz); float ao = mix(.60, 1.0, smoothstep(0.0, .22, q.y)) * (inside_ ? .72 : 1.0); float nv = max(0.0, dot(n, VIEW)), r = smoothstep(.45, 1.0, 1.0 - nv);
	c = drained(c, wp); c *= 1.0 - wet * .2; if (distance(wp, cam_at) < 14.0) n = relief(VERTEX, n, th * 2.0 + dot(c, vec3(.4)), .010); matter(.45, .42, .92, .3); l_tc = vec3(.55, .80, 1.0); NORMAL = n; ALBEDO = c * mix(1.0, clouds(wp), 1.0 - mood.z); EMISSION = c * around(N, ao, .45) + c * fill_c * .5 + (min(sun_c, vec3(1.6)) * .20 + amb_u * .6) * r * r * (.15 + c) * smoothstep(-.3, .5, N.y); ROUGHNESS = 1.0; FOG = air(wp);
}

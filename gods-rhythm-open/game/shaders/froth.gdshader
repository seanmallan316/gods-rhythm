shader_type spatial; render_mode unshaded, cull_disabled, shadows_disabled, depth_draw_never, fog_disabled;
// the line of foam where a long body lies in the sea, and the wake that it leaves. It rides on the same three waves as the water itself (water.gdshaderinc)
#include "lit.gdshaderinc"
uniform vec4 st[84]; // along the body, then behind it: x, z, half the width at the water (less than nothing: open wake), how hard it foams
uniform float clk = 0.0;
varying vec3 wp; varying float k_; varying float hard;
float wave(vec2 p, vec2 d, float l, float a, float s) { return a * sin(6.2832 / l * dot(d, p) - s * clk); }
void vertex() {
	int i = int(VERTEX.x + .5); vec4 a = st[i], b = st[min(i + 1, 83)], c = st[max(i - 1, 0)]; vec2 t = b.xy - c.xy; t = length(t) > .01 ? normalize(t) : vec2(0.0, 1.0); float u = VERTEX.y, sd = VERTEX.z; bool open_ = a.z < 0.0;
	float o = open_ ? -a.z * u : a.z * .82 + u * (.8 + 2.3 * a.w); vec2 p = a.xy + vec2(t.y, -t.x) * sd * o;
	float deep = max(-h_lin(p), 0.0), m = smoothstep(.5, 14.0, deep) * smoothstep(900.0, 120.0, distance(p, cam_at.xz)) * (1.0 + mood.y * 1.6); float y = (wave(p, vec2(.8, .6), 34.0, .60, 1.25) + wave(p, vec2(-.4, .92), 21.0, .33, 1.6) + wave(p, vec2(.98, -.2), 12.0, .14, 2.1)) * m;
	wp = vec3(p.x, y + .07, p.y); k_ = open_ ? .15 + .85 * u : u; hard = a.w; vec3 q = (VIEW_MATRIX * vec4(wp, 1.0)).xyz; q *= 1.0 - min(.45 / max(length(q), 1.0), .2); VERTEX = q; POSITION = PROJECTION_MATRIX * vec4(q, 1.0); // a little nearer to the eye than it is, so that the net of the sea never cuts it
}
void fragment() {
	float D = distance(wp, cam_at), t = TIME; vec2 p = wp.xz; vec4 n0 = texture(noise_t, p * .031 + t * .004), n1 = texture(noise_t, p * .083 + n0.rg * .22 - t * .007), n2 = texture(noise_t, p * .24 + n1.gr * .20 + t * .010);
	float net = 1.0 - abs(n1.r - .5) * 5.0, fine = 1.0 - abs(n2.g - .5) * 4.2, body = n1.g * .45 + n2.r * .40 + n0.b * .30; float web = clamp(max(net, fine * .85) * .75 + (n2.b - .5) * .6, 0.0, 1.0);
	float e = k_ + (n1.b - .5) * .55; float thick = smoothstep(.34, .0, e) * smoothstep(.40, .60, body + hard * .22), lace = smoothstep(1.0, .25, e) * smoothstep(.42, .80, web + hard * .15 - k_ * .30);
	float a = clamp(max(thick * .95, lace * .80), 0.0, 1.0) * smoothstep(.02, .30, hard) * (.45 + .55 * min(hard, 1.0)) * smoothstep(1.0, .86, k_); if (a < .01) discard;
	vec3 c = (amb_u * 1.25 + sun_c * .50 * clouds(wp)) * (.66 + .5 * n2.b + .14 * thick) * vec3(.90, .96, .97); vec4 A = air(wp); ALBEDO = mix(c, A.rgb, A.a * .75); ALPHA = a * .88;
}

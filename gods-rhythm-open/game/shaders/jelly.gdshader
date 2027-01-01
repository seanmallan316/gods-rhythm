shader_type spatial; render_mode unshaded, cull_disabled, depth_draw_never, shadows_disabled, blend_premul_alpha, fog_disabled;
// bells that drift where the sea is deep: a box of them goes with the swimmer, each keeps its own place in the water
#include "lit.gdshaderinc"
uniform float amount = 0.0;
varying vec3 wp; varying vec3 nn; varying vec4 co; varying vec2 uv_; varying float id;
void vertex() {
	vec4 k = INSTANCE_CUSTOM; id = k.w; float t = TIME * (.22 + .08 * k.w) + k.x * 9.0, ph = fract(t), sq = sin(min(ph * 2.4, 1.0) * PI) ; vec3 B = vec3(64.0, 34.0, 64.0), c = k.xyz * B + vec3(sin(t * .2) * 2.0, TIME * .10 + sq * .05, cos(t * .17) * 2.0); c = mod(c - cam_at + B * .5, B) - B * .5 + cam_at; float s = (.55 + 1.5 * k.w * k.w) * step(c.y, -2.5) * step(k.x, amount) * smoothstep(31.0, 26.0, length((c - cam_at).xz)) * step(h_lin(c.xz) + 2.0, c.y - 3.0);
	vec3 v = VERTEX; float rim = COLOR.a; if (COLOR.b < .5) { v.xz *= 1.0 - .26 * sq * rim; v.y += .10 * sq * (1.0 - rim) ; } else { v.xz *= 1.0 - .22 * sq * (1.0 - rim); v.xz += vec2(sin(TIME * 1.1 + v.y * 3.0 + k.x * 20.0), cos(TIME * .9 + v.y * 2.6 + k.z * 20.0)) * .16 * rim; v.y *= 1.0 - .10 * sq; }
	wp = c + v * s; nn = NORMAL; co = COLOR; uv_ = UV; VERTEX = (inverse(MODEL_MATRIX) * vec4(wp, 1.0)).xyz;
}
void fragment() {
	vec3 V = normalize(cam_at - wp); float e = pow(1.0 - abs(dot(normalize(nn), V)), 2.0); vec3 h = mix(vec3(.30, .75, 1.0), vec3(.95, .45, .80), smoothstep(.4, .7, id)), L = h * (lum(amb_u) * 1.6 + .10); float a; vec3 c;
	if (co.b < .5) { float rb = pow(abs(cos(uv_.y * PI * 8.0)), 24.0); a = .10 + .55 * e + .18 * rb * co.a; c = L * (.5 + 1.5 * e + .8 * rb) ; c += h * smoothstep(.06, .0, abs(co.r - .42)) * .25; } else { a = .34 * co.r + .05; c = L * (.8 + .5 * co.r); }
	vec4 A = air(wp); float k = 1.0 - A.a; ALBEDO = mix(c, A.rgb, A.a) * a * k; ALPHA = a * k * .7;
}

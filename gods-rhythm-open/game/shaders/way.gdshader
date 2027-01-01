shader_type spatial; render_mode unshaded, cull_disabled, shadows_disabled, depth_draw_never, blend_premul_alpha, fog_disabled;
// a way opens in the air. The card is flat; what one sees in it is deep: the eye's ray is followed into the throat behind it
#include "lit.gdshaderinc"
#include "way.gdshaderinc"
uniform float open : hint_range(0.0, 1.0) = 1.0; uniform float fly = 0.0; uniform vec3 hue : source_color = vec3(1.0, .78, .42); uniform vec3 hue2 : source_color = vec3(.35, .70, 1.0); uniform float glow = 1.0;
varying vec3 lp; varying vec3 le;
void vertex() { lp = VERTEX; le = (inverse(MODEL_MATRIX) * vec4(INV_VIEW_MATRIX[3].xyz, 1.0)).xyz; }
void fragment() {
	vec2 q = lp.xy * 2.0 * 1.55; float r = length(q), a = atan(q.y, q.x), o = max(open, .001); // the mouth has radius 1 in q, the light round it reaches farther
	float n = textureLod(noise_t, vec2(a * .159155 * 2.0 + TIME * .09, r * .18 - TIME * .11), 0.5).r, n2 = textureLod(noise_t, vec2(a * .159155 * 5.0 - TIME * .16, r * .4 + TIME * .05), 0.5).g; float R = o * (1.0 + (n - .5) * .16 + (n2 - .5) * .07);
	vec3 d = normalize(lp - le); float s = d.z < 0.0 ? -1.0 : 1.0; d.z *= s; vec2 p = q; float A = dot(d.xy, d.xy) + 1e-5, B = dot(p, d.xy), C = dot(p, p) - 1.30; float t = (-B + sqrt(max(0.0, B * B - A * C))) / A, z = min(t * d.z, 60.0); vec2 h = p + d.xy * t;
	vec3 c = throat(atan(h.y, h.x) + (1.0 - o) * 5.0, z * 2.6, fly, hue, hue2); float far = 1.0 - exp(-z * .085); c = mix(c, hue * 1.5 + vec3(.55, .52, .45), far * far); c *= 1.15 - .45 * smoothstep(.5, 1.0, r / o);
	float in_ = smoothstep(R + .012, R - .03, r), e = (r - R); float rim = exp(-e * e * 900.0) * 2.6 + exp(-abs(e) * 11.0) * .55, ray = pow(max(0.0, n2 * .7 + n * .5 - .42), 2.0) * 7.0 * exp(-max(0.0, e) * 5.0) * step(0.0, e); vec3 rc = mix(hue, vec3(1.0, .96, .86), .45);
	float ends = smoothstep(1.54, 1.10, r) * smoothstep(0.0, .06, open); vec3 L = (rc * rim + mix(hue2, hue, n) * ray * .8) * ends * glow; ALBEDO = c * in_ + L; ALPHA = in_; if (in_ < .003 && lum(L) < .004) discard;
}

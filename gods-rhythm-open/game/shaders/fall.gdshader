shader_type spatial; render_mode unshaded, cull_disabled, shadows_disabled, depth_draw_never, fog_disabled;
// falling water: ropes and veils of it, white where it breaks; the churned pool at its foot; water that clings to a steep slope
#include "lit.gdshaderinc"
uniform float cling = 0.0; uniform float pool = 0.0; varying vec3 wp; varying vec3 kc;
void vertex() { wp = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz; kc = COLOR.rgb; }
void fragment() {
	float D = distance(wp, cam_at), t = TIME, a, w; vec3 lit = amb_u * 1.15 + sun_c * .42 * clouds(wp) * (.45 + .55 * sun_d.y); vec3 deep = vec3(.10, .46, .56), mid = vec3(.42, .78, .86), white = vec3(.92, .98, 1.0), c;
	if (pool > .5) {
		float r = length(UV), an = atan(UV.y, UV.x) * .159155; float n = texture(noise_t, vec2(an * 4.0, r * .10 - t * .16)).r * .55 + texture(noise_t, UV * .16 + t * vec2(.05, -.04)).g * .45, n2 = texture(noise_t, UV * .42 - t * vec2(.07, .05)).a; w = smoothstep(.34 + kc.g * .34, .52 + kc.g * .30, n * .75 + n2 * .35); a = w * (1.0 - smoothstep(.55, 1.0, kc.g)) * .92; c = mix(mid, white, smoothstep(.45, .7, n2 + n * .3));
	} else {
		vec2 u = UV; float sp = mix(1.0, .55, cling); u.x += (texture(noise_t, vec2(u.x * .05, u.y * .03 - t * .10)).r - .5) * .9;
		float n1 = texture(noise_t, vec2(u.x * .19, u.y * .030 - t * .235 * sp)).r, n2 = texture(noise_t, vec2(u.x * .47 + .3, u.y * .055 - t * .41 * sp)).g, n3 = texture(noise_t, vec2(u.x * 1.10, u.y * .085 - t * .62 * sp)).b; float ro = n1 * .45 + n2 * .35 + n3 * .30;
		float lip = 1.0 - smoothstep(.0, .10, kc.g), foot = smoothstep(.62, 1.0, kc.g); if (cling > .5) { lip = 0.0; foot = .35; }
		w = clamp(smoothstep(.46, .66, ro + foot * .20 + lip * .05), 0.0, 1.0); c = mix(mix(deep, mid, smoothstep(.36, .52, ro)), white, w); c *= .80 + .34 * smoothstep(.35, .7, n2);
		float e = abs(kc.r * 2.0 - 1.0), torn = smoothstep(1.0, .80, e + (n1 - .5) * .34 + (n2 - .5) * .18); a = torn * mix(mix(.80, .94, w), .60, smoothstep(.40, .30, ro) * (1.0 - foot)); a *= smoothstep(-.02, .05, UV.y / 3.0) ;
	}
	c = drained(c * lit * .82, wp); vec4 A = air(wp); ALBEDO = mix(c, A.rgb, A.a); ALPHA = clamp(a, 0.0, 1.0);
}

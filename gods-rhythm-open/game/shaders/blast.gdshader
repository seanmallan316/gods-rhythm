shader_type canvas_item; render_mode unshaded, blend_disabled;
// the wind of great wings, seen from above: each picture point says which way the plants there are bent, and how far. B: where, and how long ago; S: how hard; R: how far it reaches
uniform vec4 B[4]; uniform vec4 S = vec4(0.0); uniform vec4 R = vec4(1.0); uniform vec3 mid = vec3(0.0);
void fragment() {
	vec2 p = mid.xy + (UV - .5) * 2.0 * mid.z, o = vec2(0.0);
	for (int i = 0; i < 4; i++) { float s = S[i]; if (s < .01) continue; vec2 v = p - B[i].xz; float d = length(v), x = B[i].w * 34.0 - d, a = s * max(0.0, 1.0 - d / R[i]) * smoothstep(-5.0, 1.5, x), y = max(x, 0.0); o += v / max(d, .1) * a * (exp(-y * .085) + .62 * sin(x * .52 + d * .3) * exp(-y * .030)); }
	COLOR = vec4(clamp(o * .1667, vec2(-.5), vec2(.5)) + .50196, 0.0, 1.0);
}

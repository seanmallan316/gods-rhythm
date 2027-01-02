shader_type spatial; render_mode unshaded, cull_back, shadows_disabled, depth_draw_always, blend_mix, fog_disabled;
// the Helix of light over a shrine (scripts/bond.gd). COLOR.a: 0 thread, .25 bead, .5 rung, 1 spark
#include "lit.gdshaderinc"
uniform float awake = 0.0; uniform float blaze = 0.0;
varying vec3 wp; varying vec3 wn; varying vec2 k_; // k_: height 0 .. 1, kind
void vertex() {
	float t = TIME, f = UV.y; vec3 c0 = MODEL_MATRIX[3].xyz; float a = t * mix(.10, .42, awake); k_ = vec2(f, COLOR.a);
	if (COLOR.a > .9) { // a spark: climbs round the Helix, smaller and smaller
		float g = fract(f + t * (.035 + .05 * UV.x)), b = VERTEX.x + t * (.5 + .5 * UV.x); vec3 p = c0 + vec3(cos(b) * VERTEX.z * (1.0 - .35 * g), g * 8.2 - .2, sin(b) * VERTEX.z * (1.0 - .35 * g)); float s = (.050 + .035 * UV.x) * smoothstep(0.0, .1, g) * smoothstep(1.0, .55, g) * (.6 + .4 * sin(t * 5.0 + UV.x * 40.0)) * awake * (1.0 + blaze);
		vec3 q = (VIEW_MATRIX * vec4(p, 1.0)).xyz + vec3(NORMAL.xy * s, 0.0); k_.x = g; VERTEX = q; wp = p; wn = vec3(0.0); POSITION = PROJECTION_MATRIX * vec4(q, 1.0); }
	else {
		float rise = awake > .001 && awake < .999 ? smoothstep(f - .06, f + .02, awake * 1.1) : 1.0; // as it wakes it grows up out of the bowl
		vec3 v = VERTEX; float br = 1.0 + .035 * sin(t * 1.1 - f * 5.0) + .10 * blaze * sin(t * 9.0 - f * 14.0); v.xz *= br; v += NORMAL * .022 * (1.0 + blaze) * smoothstep(.80, 1.0, sin(t * 1.6 - f * 9.0) * .5 + .5) * awake; v.xz = mat2(vec2(cos(a), sin(a)), vec2(-sin(a), cos(a))) * v.xz; vec3 nn = NORMAL; nn.xz = mat2(vec2(cos(a), sin(a)), vec2(-sin(a), cos(a))) * nn.xz; v.y += .05 * sin(t * .8); if (rise < .01) v = vec3(0.0, f * 7.0, 0.0);
		wp = c0 + v; wn = nn; VERTEX = v; POSITION = PROJECTION_MATRIX * (MODELVIEW_MATRIX * vec4(v, 1.0)); }
}
void fragment() {
	float D = distance(wp, cam_at), t = TIME, f = k_.x, kind = k_.y; vec3 V = (cam_at - wp) / D; vec3 col = COLOR.rgb; col *= col; float al, day = 1.0 - night;
	if (kind > .9) { ALBEDO = (col + .35) * (1.6 + blaze); ALPHA = .85; }
	else {
		float ed = 1.0 - abs(dot(normalize(wn), V)), rim = ed * ed; float pulse = smoothstep(.72, 1.0, sin(t * 1.6 - f * 9.0) * .5 + .5), line = .5 + .5 * sin(wp.y * 62.0 - t * 3.2), flick = .94 + .06 * sin(t * 23.0 + f * 7.0) * sin(t * 7.3);
		float ends = smoothstep(-.005, .05, f) * smoothstep(1.02, .80, f); float w = kind > .4 ? 1.15 : kind > .1 ? 1.0 : .8;
		vec3 live = col * (.80 + .95 * rim) * w + vec3(1.0, .97, .88) * (pow(1.0 - ed, 6.0) * .20 + pulse * .22) + col * blaze * 2.0; live *= flick * (.90 + .16 * line) * mix(.95, .80, night); al = (.90 + .10 * rim) * ends * (.88 + .12 * line);
		float g = texture(noise_t, vec2(f * 2.3, wp.x * .2) + t * .012).r; vec3 ghost = mix(vec3(.55, .70, .82), col, .25) * (amb_u * 1.1 + .32) * (.7 + 1.2 * rim); float ga = (.24 + .50 * rim) * ends * smoothstep(.26, .50, g); // asleep: what one sees when one knows it is there
		ALBEDO = mix(ghost, live, awake); ALPHA = clamp(mix(ga, al, awake), 0.0, 1.0) * smoothstep(300.0, 220.0, D); }
}

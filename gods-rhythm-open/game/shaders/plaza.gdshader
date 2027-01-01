shader_type spatial; render_mode ambient_light_disabled, cull_back;
// the court before the Silent Organ: great worn flags, rings and rays of tarnished bronze let into them, ash in the joints
#include "lit.gdshaderinc"
#include "sun.gdshaderinc"
uniform sampler2DArray tile : filter_linear_mipmap_anisotropic, repeat_enable; uniform sampler2DArray tilen : filter_linear_mipmap_anisotropic, repeat_enable; uniform sampler2D grain : filter_linear_mipmap, repeat_enable; varying vec3 wp; varying vec3 op;
void vertex() { op = VERTEX; wp = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz; }
void fragment() {
	vec2 u = op.xz * .135; vec4 c0 = texture(tile, vec3(u, 1.0)), n0 = texture(tilen, vec3(u, 1.0)); vec2 m = vec2(1.0); float st = smoothstep(.06, .30, max(c0.g, c0.b)), g1 = texture(grain, op.xz * .11).r, g2 = texture(grain, op.xz * .73).g, g3 = texture(grain, op.xz * 2.9).r, r = length(op.xz), an = atan(op.x, op.z);
	float D = distance(wp, cam_at), w = .26, ring = 0.0; for (int i = 0; i < 3; i++) { float R = i == 0 ? 8.5 : i == 1 ? 21.0 : 41.0; ring = max(ring, 1.0 - smoothstep(w, w + .05, abs(r - R))); } float k = 12.0 / 6.2831853, d = abs(fract(an * k + .5) - .5) / k * r; ring = max(ring, (1.0 - smoothstep(w * .6, w * .6 + .05, d)) * step(8.5, r) * step(r, 41.0)); ring *= smoothstep(.30, .42, g1 * .6 + g2 * .4);
	float crack = smoothstep(.022, .0, abs(texture(grain, op.xz * .052 + .3).r - .5)) * smoothstep(.45, .6, g1);
	vec3 s = mix(vec3(.060, .062, .072), vec3(.115, .110, .112), fract(c0.g * 3.7 + c0.b * 1.9)) * (.62 + .75 * g2) * (.8 + .4 * g3); s = mix(s, vec3(.030, .030, .026), (1.0 - st) * .9); s = mix(s, vec3(.045, .050, .024), smoothstep(.56, .70, g1) * .55); vec3 b = mix(vec3(.16, .105, .045), vec3(.05, .085, .070), smoothstep(.45, .62, g2)); vec3 c = mix(s, b, ring); c *= 1.0 - .75 * crack * (1.0 - ring);
	vec2 nn = (n0.rg * 2.0 - 1.0) * m; vec3 N = normalize(vec3(nn.x, 1.15, -nn.y) * vec3(1.0, 1.0, 1.0)); N = normalize(N + vec3(texture(grain, op.xz * .73 + .01).g - g2, 0.0, texture(grain, op.xz * .73 + vec2(0.0, .01)).g - g2) * 2.0 * smoothstep(40.0, 8.0, D)); N = mix(vec3(0.0, 1.0, 0.0), N, smoothstep(160.0, 30.0, D)); vec3 V = normalize(cam_at - wp), R = reflect(-V, N); float fr = pow(1.0 - max(0.0, dot(N, V)), 5.0), ao = mix(.55, 1.0, st) * (1.0 - .5 * crack), ro = mix(.72, .36, ring) - .35 * wet * st; c *= 1.0 - .35 * wet;
	matter(.30, 0.0, clamp(ro, .15, 1.0), mix(.5, 2.4, ring)); NORMAL = normalize((VIEW_MATRIX * vec4(N, 0.0)).xyz); vec3 env = skyenv(R, 1.0 + ro * 4.5); EMISSION = c * around(N, ao, .3) + c * fill_c * .5 + env * (mix(vec3(.03), c * 1.6, ring) + fr * .22) * (1.0 - ro * .7) * ao; ALBEDO = drained(c * mix(1.0, .5, ring), wp); ROUGHNESS = 1.0; FOG = air(wp);
}

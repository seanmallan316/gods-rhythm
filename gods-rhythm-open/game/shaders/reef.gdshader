shader_type spatial; render_mode ambient_light_disabled, cull_disabled, diffuse_lambert_wrap, specular_disabled;
// what grows in the sea (tools/reef.py). COLOR.a: how freely a part moves, UV.x: frond, coral, sponge, stone. INSTANCE_CUSTOM: rgb its hue, a its own beat
#include "lit.gdshaderinc"
uniform float near_r = 46.0;
varying vec3 wp; varying vec3 hue; varying vec4 lo;
void vertex() {
	vec3 o = MODEL_MATRIX[3].xyz; float id = INSTANCE_CUSTOM.a * 6.28, H = length(MODEL_MATRIX[1].xyz), a = COLOR.a; vec3 w = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz; lo = vec4(VERTEX, UV.y); w.y += UV2.x;
	float t = TIME, sw = a * a * min(H, 9.0) * .16 + a * .05; w.x += (sin(t * .62 + id + w.y * .34) + .45 * sin(t * 1.33 + id * 2.0 + w.y * .9)) * sw; w.z += (cos(t * .51 + id * 1.7 + w.y * .30) + .4 * sin(t * 1.6 + w.y * .8 + id)) * sw * .8; w.y -= sw * sw * .05;
	vec3 d = w - hero; float l = length(d * vec3(1.0, .6, 1.0)); w.xz += d.xz / max(length(d.xz), .15) * smoothstep(1.7, .2, l) * min(1.0, a * H * .5) * .9; // it gives way to a swimmer
	wp = w; hue = INSTANCE_CUSTOM.rgb; float far_ = smoothstep(near_r, near_r * .80, distance(o, cam_at)); wp = mix(o, wp, far_); NORMAL = normalize((inverse(MODEL_MATRIX) * vec4(normalize(mat3(MODEL_MATRIX) * (NORMAL / vec3(1.0, H * H, 1.0))), 0.0)).xyz); VERTEX = (inverse(MODEL_MATRIX) * vec4(wp, 1.0)).xyz;
}
void fragment() {
	vec3 N = normalize((INV_VIEW_MATRIX * vec4(NORMAL, 0.0)).xyz); float K = UV.x, f = UV.y; vec3 n1 = texture(noise_t, wp.xz * .31 + wp.y * .17).rgb, n2 = texture(noise_t, lo.xz * 1.7 + lo.y * 1.3 + hue.xy).rgb; vec3 c = hue * COLOR.rgb; float ao = clamp(lum(COLOR.rgb) * 1.25, 0.0, 1.0), thin = 0.0;
	if (K < .5) { thin = .8; c *= .78 + .5 * n2.g; c = mix(c, c * vec3(1.35, 1.15, .6), smoothstep(.55, 1.0, f) * .5); } // fronds: light goes through them
	else if (K < 1.5) { float g = abs(n2.r - .5) + abs(texture(noise_t, lo.xz * 4.1 + lo.y * 3.0).g - .5) * .6; c *= mix(.52, 1.12, smoothstep(.02, .16, g)); c = mix(c, vec3(.95, .92, .84) * lum(COLOR.rgb), smoothstep(.72, 1.0, f) * .42); } // polyps, and pale growing tips
	else if (K < 2.5) c *= .70 + .6 * smoothstep(.35, .65, n2.b);
	else { c = mix(vec3(.17, .16, .15), vec3(.30, .28, .25), n2.r) * COLOR.rgb * 1.3; vec3 al = mix(vec3(.10, .17, .07), vec3(.22, .10, .13), smoothstep(.45, .6, n1.b)); c = mix(c, al * (.6 + .9 * n2.g), smoothstep(.15, .65, N.y * .6 + n1.r * .7 - .1)); c = mix(c, hue * .55, smoothstep(.60, .66, n2.b) * .6); }
	float ca = pow(max(0.0, 1.0 - abs(texture(noise_t, wp.xz * .080 + TIME * vec2(.020, .016)).r - texture(noise_t, wp.xz * .101 - TIME * vec2(.018, .023) + .4).g) * 5.0), 4.0) * smoothstep(-34.0, -3.0, wp.y) * smoothstep(-.2, .7, N.y + thin * .5);
	matter(.5, thin, .6, .4); ALBEDO = drained(c * .9, wp); EMISSION = ALBEDO * (around(N, mix(.45, 1.0, ao), .5) * 1.5 + sun_c * (ca * 1.5 + thin * .16)); BACKLIGHT = ALBEDO * thin * .6; ROUGHNESS = 1.0; FOG = air(wp);
}

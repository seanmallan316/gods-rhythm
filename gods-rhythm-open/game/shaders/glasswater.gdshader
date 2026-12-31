shader_type spatial; render_mode unshaded, cull_disabled, depth_draw_never;
// still water in a lit cave: seen from above a dark mirror full of moving light, seen from below a bright round window
#include "common.gdshaderinc"
uniform float mirror = 0.0; global uniform sampler2D noise_t : filter_linear_mipmap, repeat_enable; varying vec3 wp;
void vertex() { wp = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz; if (mirror < .5) VERTEX.y += sin(TIME * 1.3 + wp.x * 1.1) * .025 + sin(TIME * 1.7 + wp.z * 1.4) * .02; }
void fragment() {
	vec3 v = normalize(wp - cam_at); float up = step(cam_at.y, wp.y), fr = pow(1.0 - abs(v.y), 3.0); vec2 q = wp.xz * .21; float a = texture(noise_t, q + TIME * vec2(.021, .013)).r, b = texture(noise_t, q * 1.41 - TIME * vec2(.015, .023) + .3).r; float net = (1.0 - smoothstep(0.0, .06, abs(a - b)));
	vec3 c = mix(vec3(.02, .22, .30), vec3(.30, .72, .80), fr) + vec3(.55, .95, 1.0) * net * .55; if (mirror > .5) c = mix(vec3(.03, .20, .42), vec3(.55, .80, 1.0), fr) + vec3(.75, .95, 1.0) * net * .8; c = mix(c, vec3(.45, .90, 1.0) * (.55 + net), up);
	ALBEDO = c; ALPHA = mix(mix(.62, .92, fr), .72, up); if (mirror > .5) ALPHA = .94;
}

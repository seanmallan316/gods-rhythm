shader_type spatial; render_mode unshaded, cull_disabled, shadows_disabled;
// still water in a bowl of stone, under the ground: dark and clear, rings of slow ripples from the drops that fall, the light of the crystals lying on it
#include "lit.gdshaderinc"
uniform vec3 hue : source_color = vec3(.4, .9, .85); varying vec3 wp;
void vertex() { wp = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz; }
void fragment() {
	vec2 p = wp.xz; float t = TIME; vec2 s = vec2(0.0); for (int i = 0; i < 3; i++) { float k = float(i), T = t * .23 + k * .37, n = floor(T), f = fract(T); vec2 c = vec2(fract(sin(n * 12.9 + k * 7.1) * 437.5), fract(sin(n * 78.2 + k * 3.3) * 437.5)) * 2.0 - 1.0; vec2 d = UV * 2.0 - 1.0 - c * .55; float r = length(d), w = (r - f * 1.7) * 26.0; s += d / max(r, .02) * cos(w) * exp(-w * w * .06) * (1.0 - f) * .55; }
	s += (texture(noise_t, p * .21 + t * .012).rg - .5) * .5 + (texture(noise_t, p * .53 - t * .017).gr - .5) * .25; vec3 N = normalize(vec3(s.x * .22, 1.0, s.y * .22)), V = normalize(cam_at - wp); float F = .04 + .96 * pow(1.0 - max(0.0, dot(N, V)), 5.0); vec3 R = reflect(-V, N);
	float e = length(UV * 2.0 - 1.0), web = pow(max(0.0, 1.0 - abs(texture(noise_t, p * .33 + t * .014).r - texture(noise_t, p * .41 - t * .019).g) * 7.0), 3.0); vec3 deep = mix(vec3(.004, .018, .022), vec3(.020, .070, .072), smoothstep(.45, 1.0, e)) + hue * hue * web * .050 * (1.0 - e * .5); float cr = pow(max(0.0, texture(noise_t, R.xz * .22 + .3).r - .44) * 3.2, 2.0);
	vec3 c = mix(deep, mix(vec3(.030, .032, .050), hue * .55, cr * .8), F * .9 + .03) + hue * cr * .10; c += vec3(.8, .95, 1.0) * smoothstep(.06, .0, abs(e - .955 - s.x * .02)) * .05; ALBEDO = c; ALPHA = mix(.93, 1.0, F) * smoothstep(1.0, .93, e);
}

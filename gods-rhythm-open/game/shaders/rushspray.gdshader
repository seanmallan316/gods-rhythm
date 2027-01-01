shader_type spatial; render_mode unshaded, cull_disabled, shadows_disabled, depth_draw_never, blend_mix, fog_disabled;
// drops and mist thrown up by the torrent. INSTANCE_CUSTOM: way it runs (x, z), its own beat, how hard (+ .5: a cloud of mist)
#include "lit.gdshaderinc"
varying float ag; varying float mist; varying float id; varying vec3 wp; varying vec2 q;
float hh(float n) { return fract(sin(n * 12.9898) * 43758.5453); }
void vertex() {
	vec4 k = INSTANCE_CUSTOM; vec3 o = MODEL_MATRIX[3].xyz, f = vec3(k.x * 2.0 - 1.0, 0.0, k.y * 2.0 - 1.0); mist = step(.5, k.w); float hard = (k.w - .5 * mist) * 4.0, L = mix(.55, 1.5, mist) * (.8 + .5 * hh(k.z * 9.0)), c = TIME / L + k.z * 7.0, n = floor(c); ag = fract(c); id = k.z + n * .173; float a = hh(id) * 6.283, t = ag * L; q = UV * 2.0 - 1.0;
	vec3 v = f * (2.2 + 2.5 * hh(id + .3)) + vec3(cos(a), 0.0, sin(a)) * 1.5 * hard + vec3(0.0, (2.4 + 3.4 * hh(id + .7)) * (.6 + .4 * hard), 0.0); vec3 p = o + (mist > .5 ? v * t * .42 + vec3(0.0, .5 * t, 0.0) : v * t + vec3(0.0, -4.9 * t * t, 0.0)); vec3 r = INV_VIEW_MATRIX[0].xyz, u = INV_VIEW_MATRIX[1].xyz;
	if (mist > .5) { float s = mix(.6, 3.2, ag) * (.7 + .5 * hard); p += (r * (UV.x - .5) + u * (UV.y - .5)) * s; } else { vec3 d = normalize(v + vec3(0.0, -9.8 * t, 0.0)), sd = normalize(cross(d, p - INV_VIEW_MATRIX[3].xyz)); float s = .025 + .05 * hh(id + .1); p += sd * (UV.x - .5) * s + d * (UV.y - .5) * s * 3.2; }
	wp = p; VERTEX = (inverse(MODEL_MATRIX) * vec4(p, 1.0)).xyz;
}
void fragment() { vec3 L = amb_u * 1.45 + sun_c * .48; float r = length(q), a; if (mist > .5) { float n = texture(noise_t, UV * .36 + id * 3.0 + ag * .08).r * .6 + texture(noise_t, UV * .9 + id).g * .4; a = smoothstep(1.0, .15, r) * smoothstep(.36, .72, n) * smoothstep(0.0, .15, ag) * pow(1.0 - ag, 1.3) * .34; } else a = smoothstep(1.0, .4, r) * (1.0 - ag * ag) * .85; vec4 A = air(wp); ALBEDO = mix(vec3(.90, .97, 1.0) * L, A.rgb, A.a); ALPHA = a; }

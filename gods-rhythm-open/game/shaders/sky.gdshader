shader_type sky; render_mode use_quarter_res_pass;
uniform sampler2D pano : source_color, filter_linear, repeat_enable; uniform vec4 mixr = vec4(1.0, 0.0, 0.0, 0.0); uniform vec3 top_day : source_color = vec3(.10, .36, .72); uniform vec3 sun_dir = vec3(0.0, 1.0, 0.0); uniform vec3 moon_dir = vec3(0.0, 1.0, 0.0); uniform float drift = 0.0; uniform vec3 low : source_color = vec3(.8, .9, .95); uniform float dim = 1.0;
vec3 row(float r, vec2 uv) { float v = clamp(uv.y, .006, .994); return texture(pano, vec2(uv.x, (r + v) * .25)).rgb; }
void sky() {
	vec3 d = EYEDIR; float el = asin(clamp(d.y, -1.0, 1.0)), az = atan(d.x, -d.z) / TAU; float v = 1.0 - clamp(el / 1.08, 0.0, 1.0); v = clamp(v, 0.0, 1.0); vec2 uv = vec2(az * 2.0 + drift, v); float polar = smoothstep(.62, .98, el / 1.5708 * 1.35); vec3 c = vec3(0.0);
	vec3 tp = vec3(.05, .28, .62) * mixr.x + vec3(.10, .10, .28) * mixr.y + vec3(.006, .012, .09) * mixr.z + vec3(.14, .19, .20) * mixr.w; if (mixr.x > .003) c += row(0.0, uv) * mixr.x; if (mixr.y > .003) c += row(1.0, uv) * mixr.y; if (mixr.z > .003) c += row(2.0, uv) * mixr.z; if (mixr.w > .003) c += row(3.0, uv) * mixr.w; c = mix(c, tp * 1.2, polar);
	c = mix(c, low, smoothstep(.10, -.02, d.y) * .85); float s = dot(d, sun_dir); c += vec3(1.0, .86, .58) * (smoothstep(.9992, .9997, s) * 3.0 + pow(max(s, 0.0), 260.0) * .55 + pow(max(s, 0.0), 14.0) * .16) * (1.0 - mixr.w) * smoothstep(-.12, .05, sun_dir.y); float m = dot(d, moon_dir); vec3 md = cross(d, moon_dir); float cres = smoothstep(.9988, .9991, m); c = mix(c, vec3(.94, .96, 1.0) * (.9 + .1 * sin(md.x * 400.0) * sin(md.y * 300.0)), cres * mixr.z); c += vec3(.35, .45, .8) * pow(max(m, 0.0), 90.0) * .4 * mixr.z;
	COLOR = c * dim;
}

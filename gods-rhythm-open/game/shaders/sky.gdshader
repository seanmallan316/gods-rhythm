shader_type sky; render_mode use_half_res_pass;
// painted skies: day, dusk, night, storm; undone from the tone curve so that they come out as painted
global uniform vec3 sun_c; global uniform vec3 sun_d; global uniform vec3 amb_u; global uniform vec3 haze_c; global uniform vec4 mood; global uniform vec4 air_k; global uniform float night; global uniform sampler2D noise_t : filter_linear_mipmap, repeat_enable;
uniform sampler2D pano : filter_linear, repeat_enable; uniform vec4 mixr = vec4(1.0, 0.0, 0.0, 0.0); uniform float drift = 0.0; uniform float xpo = .8; uniform float sunk = 1.0;
float lum(vec3 c) { return dot(c, vec3(.3, .55, .15)); } vec3 lin(vec3 c) { return c * (c * (c * .305306011 + .682171111) + .012522878); }
vec3 unt(vec3 y) { y = min(y, vec3(.965)); vec3 a = 2.51 - 2.43 * y, b = .03 - .59 * y; return (-b + sqrt(b * b + .56 * a * y)) / (2.0 * a) / xpo; }
vec3 row(float r, vec2 uv) { return lin(texture(pano, vec2(uv.x, (r + uv.y) * .25)).rgb); }
void sky() {
	vec3 d = EYEDIR, q = normalize(vec3(d.x, max(d.y, .004), d.z)); float e = degrees(asin(clamp(q.y, -1.0, 1.0))), s = dot(d, sun_d); float v = clamp(.80 - e / 34.0, .006, .994); float top = smoothstep(17.0, 40.0, e); vec2 uv = vec2(atan(d.x, -d.z) * .159155 * 3.0 + drift + TIME * .0002, v); vec3 c = vec3(0.0); vec3 tp = vec3(.05, .30, .62) * mixr.x + vec3(.16, .12, .36) * mixr.y + vec3(.010, .020, .10) * mixr.z + vec3(.16, .21, .25) * mixr.w;
	if (mixr.x > .003) c += row(0.0, uv) * mixr.x; if (mixr.y > .003) c += row(1.0, uv) * mixr.y; if (mixr.z > .003) { vec3 n = row(2.0, uv); n *= mix(vec3(.62, .66, .80), vec3(1.0), smoothstep(.0, .35, lum(n))); n += step(.55, lum(n)) * sin(TIME * 2.3 + q.x * 90.0 + q.y * 70.0) * .10; c += n * mixr.z; } if (mixr.w > .003) c += row(3.0, uv) * mix(vec3(.80, .86, .92), vec3(.20, .26, .42), night) * mixr.w;
	c = mix(c, tp, top * .92); c = unt(c);
	c += (1.0 - mood.y) * night * vec3(.75, .86, 1.1) * (smoothstep(.99925, .9994, s) * 3.0 + pow(max(s, 0.0), 260.0) * .35 + pow(max(s, 0.0), 24.0) * .06); c += sunk * mix(vec3(1.0, .90, .66), vec3(1.0, .50, .20), mood.x) * (smoothstep(.9994, .9997, s) * 18.0 + pow(max(s, 0.0), 350.0) * 1.2 + pow(max(s, 0.0), 20.0) * .28);
	c = mix(haze_c, c, smoothstep(-.012, .045, d.y) * .82 + .18 * step(0.0, d.y)); COLOR = c + air_k.w * vec3(.35, .4, .6);
}

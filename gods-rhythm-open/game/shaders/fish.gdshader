shader_type spatial; render_mode ambient_light_disabled, cull_disabled, specular_disabled;
// fish that keep together and part round whoever swims through them. INSTANCE_CUSTOM: which shoal (of 8), three chances
#include "lit.gdshaderinc"
uniform vec4 sch[8]; uniform vec4 way[8]; // place and how far they spread; where they head and what they are
varying vec3 wp; varying vec3 mix_; varying vec2 uv_; varying flat float kind;
vec3 at_(int s, vec4 k, float t) { vec3 f = normalize(way[s].xyz + vec3(0.0, 0.0, .0001)), r = normalize(cross(vec3(0.0, 1.0, 0.0), f)), u = cross(f, r); vec3 q = (k.yzw - .5) * 2.0; q *= .55 + .45 * length(q); float R = sch[s].w; return sch[s].xyz + r * (q.x * R * .62 + sin(t * (.5 + k.z * .5) + k.y * 30.0) * R * .16) + u * (q.y * R * .42 + sin(t * (.4 + k.w * .5) + k.z * 30.0) * R * .12) + f * (q.z * R * 1.05 + sin(t * (.3 + k.y * .4) + k.w * 30.0) * R * .24); }
void vertex() {
	vec4 k = INSTANCE_CUSTOM; int s = int(k.x * 8.0); kind = way[s].w; vec3 p = at_(s, k, TIME), p0 = at_(s, k, TIME - .12), f = normalize(way[s].xyz * 1.4 + (p - p0) * 3.0 / max(.5, 1.0));
	vec3 h = hero + vec3(0.0, .9, 0.0), d = p - h; float l = length(d), g = smoothstep(4.2, .6, l); p += d / max(l, .1) * g * 2.6; f = normalize(f + d / max(l, .1) * g * 1.6); vec3 r = normalize(cross(vec3(0.0, 1.0, 0.0), f)), u = cross(f, r);
	float L = mix(.20, .36, k.z) * (kind > 1.5 && kind < 2.5 ? 1.5 : kind > 3.5 ? .62 : 1.0), b = COLOR.a; vec3 v = VERTEX; v.x += sin(TIME * (9.0 + 9.0 * g) + k.y * 40.0 - b * 5.0) * .13 * b * b * 1.6; v *= L; wp = p + r * v.x + u * v.y + f * v.z; VERTEX = (inverse(MODEL_MATRIX) * vec4(wp, 1.0)).xyz; NORMAL = r * NORMAL.x + u * NORMAL.y + f * NORMAL.z; uv_ = vec2(UV.y, COLOR.r); mix_ = vec3(k.w, COLOR.g, UV.x);
}
void fragment() {
	vec3 N = normalize((INV_VIEW_MATRIX * vec4(NORMAL, 0.0)).xyz), V = normalize(cam_at - wp); float z = uv_.x, y = uv_.y; vec3 a, b2, c; float str = 0.0;
	if (kind < .5) { a = vec3(.04, .12, .20); b2 = vec3(.62, .74, .78); c = mix(b2, a, smoothstep(.55, .74, y)); c = mix(c, vec3(.12, .42, .55), smoothstep(.05, .0, abs(y - .56)) * .8); } // silver
	else if (kind < 1.5) { a = vec3(.95, .30, .05); c = mix(vec3(1.0, .52, .22), a, smoothstep(.3, .8, y)); str = smoothstep(.045, .03, abs(z - .68)) + smoothstep(.05, .035, abs(z - .36)); c = mix(c, vec3(.9, .9, .86), str); } // ember and white
	else if (kind < 2.5) { c = mix(vec3(.55, .60, .52), vec3(.10, .17, .13), smoothstep(.45, .75, y + .06 * sin(z * 46.0))); } // the long grey-green ones
	else if (kind < 3.5) { c = mix(vec3(.95, .74, .08), vec3(.98, .86, .30), y); str = smoothstep(.04, .025, abs(z - .80)) + smoothstep(.16, .14, z) * .8; c = mix(c, vec3(.05, .05, .07), str); } // gold with a mask
	else { c = mix(vec3(.10, .32, .95), vec3(.42, .12, .70), smoothstep(.35, .7, z)); c = mix(c, vec3(1.0, .72, .12), smoothstep(.20, .10, z)); } // little blue ones
	c *= .8 + .35 * mix_.x; if (mix_.y > .5) c = mix(c, vec3(.55, .60, .60), .25) * 1.05; else { vec2 e = vec2((z - .87) * 1.0, (y - .60) * .30); float er = length(e); c = mix(c, vec3(.85, .82, .62), smoothstep(.030, .024, er)); c = mix(c, vec3(.01), smoothstep(.019, .014, er)); c *= 1.0 - .22 * smoothstep(.012, .0, abs(z - .76 + (y - .5) * (y - .5) * .25)); }
	float gl = pow(max(0.0, dot(normalize(reflect(-V, N)), normalize(vec3(.1, 1.0, .1)))), 6.0) * (kind < .5 ? 1.5 : .5); matter(.3, .2, .4, 1.0); ALBEDO = c * .85; EMISSION = c * (around(N, mix(.55, 1.0, y), .4) * 1.5) + (amb_u * 1.2 + sun_c * .25) * gl; ROUGHNESS = 1.0; FOG = air(wp);
}

shader_type canvas_item;
// the round picture beside the words, when the one who speaks has a real head: the head itself, alive, before painted rays in the golden ring (scripts/portrait.gd)
global uniform vec3 sun_c; global uniform vec3 amb_u; global uniform vec3 amb_d;
uniform sampler2D medals : filter_linear_mipmap; uniform vec2 org; uniform vec2 whole = vec2(2048.0, 3072.0); uniform float over = 1.0; uniform vec3 back : source_color = vec3(.3, .4, .5);
const vec2 C = vec2(128.0, 145.0);
void fragment() {
	vec2 p = UV * 256.0, d = p - C; float r = length(d), an = atan(d.x, -d.y); vec4 o = vec4(0.0);
	float ray = smoothstep(-.25, .25, sin(an * 9.0)) * smoothstep(8.0, 50.0, r); vec3 b = back * (mix(1.42, .86, smoothstep(10.0, 84.0, r)) + .20 * ray); o = vec4(b, smoothstep(85.0, 83.0, r));
	vec4 g = texture(medals, (org + clamp((p - C) / .875 + vec2(128.0, 127.0), vec2(1.0), vec2(255.0))) / whole); o = mix(o, vec4(pow(g.rgb, vec3(1.35)), 1.0), g.a); o.a = max(o.a, g.a);
	vec4 k = texture(TEXTURE, UV); vec3 day = amb_u * .75 + amb_d * .25 + sun_c * .22; float L = dot(day, vec3(.3, .55, .15)), lift = clamp(.66 / max(L, .02), .8, 8.0); day = mix(vec3(1.0), clamp(day / max(L, .02), vec3(.25), vec3(4.0)), .80); vec3 c = k.rgb / max(k.a, .004); c = pow(c, vec3(2.2)) * lift / day; /* by night as by day: the blue of the hour is taken out */ c = pow(c / (1.0 + max(vec3(0.0), c - .75) * .8), vec3(1.0 / 2.2));
	float lim = mix(mix(82.0, 210.0, over), 82.0, smoothstep(98.0, 136.0, p.y)), a = k.a * smoothstep(lim + 1.0, lim - 1.0, r) * smoothstep(0.0, 6.0, min(min(p.x, 256.0 - p.x), p.y)); c *= mix(1.0, .62, smoothstep(66.0, 84.0, r) * smoothstep(120.0, 190.0, p.y)); // the ring throws a shadow on him
	o = vec4(mix(o.rgb, c, a), max(o.a, a)); COLOR = o;
}

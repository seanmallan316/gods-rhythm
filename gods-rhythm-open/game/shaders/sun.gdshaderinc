void light() {
	float nl = dot(NORMAL, LIGHT); vec3 c = LIGHT_IS_DIRECTIONAL ? sun_c : LIGHT_COLOR * .32; float w = max(0.0, nl * .6 + .4), d = mix(max(0.0, nl), w * w * 1.15, LIGHT_IS_DIRECTIONAL ? l_soft : max(l_soft, .35));
	DIFFUSE_LIGHT += c * d * ATTENUATION; if (l_thin > 0.0 && LIGHT_IS_DIRECTIONAL) DIFFUSE_LIGHT += c * ATTENUATION * l_thin * (pow(max(0.0, dot(VIEW, -LIGHT)), 3.0) * .9 + .35 * max(0.0, -nl)) * vec3(.75, 1.0, .35);
	if (l_sp > 0.0) { vec3 H = normalize(VIEW + LIGHT); float a2 = l_ro * l_ro; a2 *= a2; float nh = max(0.0, dot(NORMAL, H)), q = nh * nh * (a2 - 1.0) + 1.0, D = a2 / (3.1416 * q * q + 1e-4), fr = pow(1.0 - max(0.0, dot(NORMAL, VIEW)), 5.0); SPECULAR_LIGHT += c * ATTENUATION * max(0.0, nl) * min(D, 14.0) * (.04 + .5 * fr * (1.0 - l_ro)) * .8 * l_sp; }
}

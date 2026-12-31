void light() {
	float nl = dot(NORMAL, LIGHT); vec3 c = LIGHT_IS_DIRECTIONAL ? sun_c : LIGHT_COLOR * .32; float w = max(0.0, nl * .6 + .4), d = mix(max(0.0, nl), w * w * 1.15, LIGHT_IS_DIRECTIONAL ? l_soft : max(l_soft, .35));
	DIFFUSE_LIGHT += c * d * ATTENUATION;
	// light that goes in on one side and comes out on the other: leaves, ice, ears and fingers, cloth
	if (l_thin > 0.0) { vec3 T = normalize(LIGHT + NORMAL * .32); float tr = pow(max(0.0, dot(VIEW, -T)), 3.0) * 1.5 + .38 * max(0.0, -nl) + .30 * exp(-pow((nl + .08) * 3.6, 2.0)); DIFFUSE_LIGHT += c * mix(ATTENUATION, 1.0, .22) * l_thin * tr * l_tc; }
	if (l_sp > 0.0) {
		vec3 H = normalize(VIEW + LIGHT); float nh = max(0.0, dot(NORMAL, H)), fr = pow(1.0 - max(0.0, dot(NORMAL, VIEW)), 5.0), D;
		float an = length(l_an); if (an > .05) { float th = dot(l_an / an, H), s = sqrt(max(0.0, 1.0 - th * th)); float t2 = dot(normalize(l_an + NORMAL * .22), H), s2 = sqrt(max(0.0, 1.0 - t2 * t2)); D = (pow(s, 1.6 / (l_ro * l_ro)) * 2.6 + pow(s2, 7.0 / (l_ro * l_ro)) * 5.0) * smoothstep(.0, .65, nh); } // brushed metal: the glint is drawn out across the strokes
		else { float a2 = l_ro * l_ro; a2 *= a2; float q = nh * nh * (a2 - 1.0) + 1.0; D = a2 / (3.1416 * q * q + 1e-4); }
		SPECULAR_LIGHT += c * ATTENUATION * max(0.0, nl) * min(D, 14.0) * (.04 + .5 * fr * (1.0 - l_ro)) * .8 * l_sp; }
}

class_name Spikes
## The ice boots: an iron frame under the sole with long teeth, two of them pointing forward, held by leather straps. Made once, at the height of his feet as he was modelled.
static var ms: Array = []
static func pair() -> Array:
	if ms: return ms
	var st := SurfaceTool.new(); st.begin(Mesh.PRIMITIVE_TRIANGLES); var iron := Color(.34, .37, .42); var edge := Color(.72, .78, .85); var hide := Color(.24, .13, .07); var gold := Color(.78, .56, .22)
	var tri := func(a: Vector3, b: Vector3, c: Vector3, ca: Color, cb: Color, cc: Color) -> void: var n := (c - a).cross(b - a).normalized(); for q in [[a, ca], [b, cb], [c, cc]]: st.set_normal(n); st.set_color(q[1]); st.add_vertex(q[0])
	var tooth := func(p: Vector3, d: Vector3, r: float) -> void: var x := d.cross(Vector3(.3, .2, 1)).normalized(); var y := d.cross(x).normalized(); for i in 4: var a := i * PI * .5; var e := a + PI * .5; tri.call(p + (x * cos(a) + y * sin(a)) * r, p + d, p + (x * cos(e) + y * sin(e)) * r, iron, edge, iron)
	var bar := func(a: Vector3, b: Vector3, w: float, h: float, c: Color) -> void:
		var z := (b - a).normalized(); var x := z.cross(Vector3.UP).normalized() if absf(z.y) < .9 else Vector3.RIGHT; var y := x.cross(z).normalized(); var P := []; for q in [a, b]: for s in [[-1, -1], [1, -1], [1, 1], [-1, 1]]: P.append(q + x * s[0] * w + y * s[1] * h)
		for i in 4: var j := (i + 1) % 4; tri.call(P[i], P[j], P[4 + i], c, c, c); tri.call(P[j], P[4 + j], P[4 + i], c, c, c)
		for o in [0, 4]: tri.call(P[o], P[o + 1], P[o + 2], c, c, c); tri.call(P[o], P[o + 2], P[o + 3], c, c, c)
	# outline of the sole, seen from above: z from heel to toe
	var L := [Vector3(-.036, 0, -.075), Vector3(-.040, 0, -.02), Vector3(-.036, 0, .05), Vector3(-.050, 0, .115), Vector3(-.036, 0, .172), Vector3(.0, 0, .190), Vector3(.036, 0, .172), Vector3(.050, 0, .115), Vector3(.036, 0, .05), Vector3(.040, 0, -.02), Vector3(.036, 0, -.075), Vector3(.0, 0, -.092)]
	for i in L.size(): bar.call(L[i], L[(i + 1) % L.size()], .006, .004, iron)
	for p in [1, 2, 3, 4, 6, 7, 8, 9, 11]: tooth.call(L[p], Vector3(L[p].x * .12, -.034, 0), .0085)
	tooth.call(Vector3(-.020, .0, .186), Vector3(-.004, -.016, .042), .008); tooth.call(Vector3(.020, .0, .186), Vector3(.004, -.016, .042), .008)
	bar.call(L[3], L[7], .006, .003, iron); bar.call(L[1], L[9], .006, .003, iron)
	for z in [[.115, .050, .062], [-.005, .046, .104]]: # straps over the instep and round the ankle
		var N := 9; for i in N: var a := PI * i / N; var b := PI * (i + 1) / N; bar.call(Vector3(cos(a) * z[1] * 1.12, sin(a) * z[2] + .004, z[0] - sin(a) * .012), Vector3(cos(b) * z[1] * 1.12, sin(b) * z[2] + .004, z[0] - sin(b) * .012), .0035, .010, hide)
		bar.call(Vector3(z[1] * 1.02, z[2] * .45, z[0] - .012), Vector3(z[1] * 1.02, z[2] * .45, z[0] + .012), .006, .010, gold)
	var m := StandardMaterial3D.new(); m.vertex_color_use_as_albedo = true; m.vertex_color_is_srgb = true; m.metallic = .55; m.metallic_specular = .6; m.roughness = .38; m.cull_mode = BaseMaterial3D.CULL_DISABLED; ms = [st.commit(), m]; return ms
## where it sits under this foot, in the space of the foot's own bone, as he stood when he was modelled
static func fit(sk: Skeleton3D, bone: String, k: int) -> Transform3D:
	var i := sk.find_bone(bone); var R := sk.get_bone_global_rest(i); var toe := sk.find_bone(["LeftToeBase", "RightToeBase"][k]); var s := 1.0 / sk.global_basis.get_scale().y; var fw := Vector3(0, 0, 1); if toe >= 0: var d := sk.get_bone_global_rest(toe).origin - R.origin; d.y = 0; if d.length() > .001: fw = d.normalized()
	var at := Vector3(R.origin.x, 0.0, R.origin.z) + fw * (-.01 * s); at.y = .006 * s; var B := Basis(Vector3.UP.cross(fw).normalized(), Vector3.UP, fw).scaled(Vector3.ONE * s * 1.08); return R.affine_inverse() * Transform3D(B, at)

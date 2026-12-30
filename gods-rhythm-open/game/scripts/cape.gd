class_name Cape extends MeshInstance3D
## Asa's plaid: a small sheet of points that hang, blow and follow. Spread between the hands it carries him.
const W := 5; const H := 7; const L := .14; var p := PackedVector3Array(); var q := PackedVector3Array(); var body: Body; var am := ArrayMesh.new(); var ix := PackedInt32Array(); var uv := PackedVector2Array(); var spread := 0.0; var calm := 0.0; var last := Vector3.ZERO; var bl := -1; var br := -1; var bs := -1; var hl := -1; var hip := 0; var ft := 0; var hr := -1
func _init(b: Body) -> void:
	body = b; top_level = true; mesh = am; var m := ShaderMaterial.new(); m.shader = load("res://shaders/plaid.gdshader"); material_override = m; extra_cull_margin = 3.0; bl = b.sk.find_bone("LeftArm"); br = b.sk.find_bone("RightArm"); bs = b.sk.find_bone("Spine02"); hl = b.sk.find_bone("LeftHand"); hip = b.sk.find_bone("Hips"); ft = b.sk.find_bone("LeftFoot"); hr = b.sk.find_bone("RightHand")
	for j in H: for i in W: uv.append(Vector2(i / (W - 1.0), j / (H - 1.0))); p.append(Vector3.ZERO); q.append(Vector3.ZERO)
	for j in H - 1: for i in W - 1: var a := j * W + i; ix.append_array([a, a + 1, a + W, a + 1, a + W + 1, a + W])
	var A := []; A.resize(Mesh.ARRAY_MAX); A[Mesh.ARRAY_VERTEX] = p; A[Mesh.ARRAY_TEX_UV] = uv; A[Mesh.ARRAY_INDEX] = ix; am.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES, A, [], {}, Mesh.ARRAY_FLAG_USE_DYNAMIC_UPDATE); custom_aabb = AABB(Vector3(-9999, -999, -9999), Vector3(19999, 1999, 19999))
func bp(i: int) -> Vector3: return body.sk.global_transform * body.sk.get_bone_global_pose(i).origin
func _physics_process(dt: float) -> void:
	var s := Basis(body.global_basis.x.normalized(), body.global_basis.y.normalized(), body.global_basis.z.normalized()); var g := body.global_position; var L0 := bp(bl); var R0 := bp(br); var C := (L0 + R0) * .5; var bk := -s.z; var spine := bp(bs); if (C - spine).length() > .01: var upv := (C - spine).normalized(); bk = (R0 - L0).normalized().cross(upv).normalized()
	var fresh := g.distance_to(last) > 4.0; last = g; var a := L0 + (C - L0) * .12 + bk * .10 + Vector3(0, .05, 0); var b := R0 + (C - R0) * .12 + bk * .10 + Vector3(0, .05, 0); var hA := bp(hl); var hB := bp(hr); var wv := Vector3(1, 0, .4) * (.9 + 1.4 * sin(Time.get_ticks_msec() * .0011) * sin(Time.get_ticks_msec() * .00037)); if spread > .5: a = hA; b = hB
	var h := dt
	for i in W:
		var t := i / (W - 1.0); var o := a.lerp(b, t) + bk * sin(t * PI) * .05 + (Vector3(0, .30 * sin(t * PI), 0) if spread > .5 else Vector3.ZERO); if fresh: for j in H: p[j * W + i] = o - Vector3(0, j * L, 0) + bk * j * .02; q[j * W + i] = p[j * W + i]
		p[i] = o; q[i] = o
	var up := Vector3(0, 7.0 if spread > .5 else -9.5, 0); var waist := bp(hip); var feet := bp(ft)
	for st in 1:
		for j in range(1, H):
			for i in W:
				var k := j * W + i; var v := (p[k] - q[k]) * .965; q[k] = p[k]; var gust := wv * (.6 + .5 * sin(Time.get_ticks_msec() * .006 + i * .9 + j * .7)); p[k] += v + (up + gust * (1.0 - calm) - (v / h) * .5) * h * h
		for n in 2:
			for j in H:
				for i in W:
					var k := j * W + i
					if i < W - 1: var k2 := k + 1; var wd := (lerpf(.40, .74, j / (H - 1.0)) if spread < .5 else a.distance_to(b) / 1.0) / (W - 1.0); var d := p[k2] - p[k]; var l := d.length() + 1e-5; var c := d * ((l - wd) / l * .5); if j > 0: p[k] += c; p[k2] -= c
					if j < H - 1:
						var k3 := k + W; var d := p[k3] - p[k]; var l := d.length() + 1e-5; var c := d * ((l - L) / l)
						if j == 0: p[k3] -= c
						else: p[k] += c * .5; p[k3] -= c * .5
		# kept off his back and legs
		for j in range(1, H):
			for i in W:
				var k := j * W + i; var o := spine.lerp(waist, clampf(j / 3.0, 0, 1))
				if j > 3: o = waist.lerp(feet, (j - 3) / 4.0)
				var d = p[k] - o
				if absf(bk.y) < .5: d.y = 0
				var f = d.dot(bk); var r := .15 if j < 4 else .13; if spread < .5 and f < r: p[k] += bk * (r - f)
	RenderingServer.mesh_surface_update_vertex_region(am.get_rid(), 0, 0, p.to_byte_array()); global_transform = Transform3D.IDENTITY

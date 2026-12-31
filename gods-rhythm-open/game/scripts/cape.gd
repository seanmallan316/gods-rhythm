class_name Cape extends Node3D
## What Asa wears: a scarf, belt and pouches fixed to his bones, and two real pieces of cloth sewn to him, the plaid cape and the kilt.
## The cloth is a coarse net of points moved here; the graphics card lays a fine smooth sheet through them.
class Net:
	var W: int; var H: int; var ring: bool; var p := PackedVector3Array(); var q := PackedVector3Array(); var old := PackedVector3Array(); var pins: Array; var A := PackedInt32Array(); var B := PackedInt32Array(); var L := PackedFloat32Array(); var K := PackedFloat32Array(); var mi := MeshInstance3D.new(); var mat := ShaderMaterial.new(); var len_ := PackedFloat32Array(); var out := PackedVector3Array(); var top := PackedVector3Array(); var rest := PackedVector3Array(); var kind := 0; var half := 0.0; var Lk := PackedFloat32Array(); var kkk := 0.0
var body: Body; var spread := 0.0; var calm := 0.0; var nets: Array[Net] = []; var last := Vector3.ZERO; var fresh := true; var sk: Skeleton3D; var bind := []; var bone_of := PackedInt32Array(); var kk := 1.0; var b := {}; var wear: MeshInstance3D; var clock := 0.0; var vel := Vector3.ZERO; var X := []; var beat := 0
func _init(bd: Body) -> void:
	body = bd; sk = bd.sk; top_level = true; physics_interpolation_mode = Node.PHYSICS_INTERPOLATION_MODE_OFF
	var J: Dictionary = JSON.parse_string(FileAccess.get_file_as_string("res://people/asa_wear.json"))
	var src: MeshInstance3D
	for m in bd.model.find_children("*", "MeshInstance3D", true, false):
		if m.skin: src = m
	var sn: Skin = src.skin
	for j in sn.get_bind_count():
		bind.append(sn.get_bind_pose(j)); var i := sn.get_bind_bone(j); bone_of.append(i if i >= 0 else sk.find_bone(sn.get_bind_name(j)))
	for n in ["Hips", "Spine02", "Spine", "neck", "LeftArm", "LeftForeArm", "LeftHand", "RightArm", "RightForeArm", "RightHand", "LeftUpLeg", "LeftLeg", "LeftFoot", "RightUpLeg", "RightLeg", "RightFoot"]: b[n] = sk.find_bone(n)
	wear = MeshInstance3D.new(); wear.mesh = stitched(J); wear.skin = sn; wear.extra_cull_margin = 2.0; var wm := ShaderMaterial.new(); wm.shader = load("res://shaders/wear.gdshader"); wear.material_override = wm; src.get_parent().add_child(wear); wear.transform = src.transform; wear.skeleton = wear.get_path_to(sk) if wear.is_inside_tree() else src.skeleton
	nets.append(net(J.cape, 8, .114, false, 0)); nets.append(net(J.kilt, 4, .092, true, 1))
func stitched(J: Dictionary) -> ArrayMesh:
	var A := []; A.resize(Mesh.ARRAY_MAX); var v := PackedVector3Array(); var n := PackedVector3Array(); var c := PackedColorArray()
	for i in range(0, J.v.size(), 3): v.append(Vector3(J.v[i], J.v[i + 1], J.v[i + 2])); n.append(Vector3(J.n[i], J.n[i + 1], J.n[i + 2])); c.append(Color(J.c[i], J.c[i + 1], J.c[i + 2]))
	A[Mesh.ARRAY_VERTEX] = v; A[Mesh.ARRAY_NORMAL] = n; A[Mesh.ARRAY_COLOR] = c; A[Mesh.ARRAY_BONES] = PackedInt32Array(J.b); A[Mesh.ARRAY_WEIGHTS] = PackedFloat32Array(J.w); A[Mesh.ARRAY_INDEX] = PackedInt32Array(J.i); var m := ArrayMesh.new(); m.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES, A); return m
func net(pins: Array, H: int, gap: float, ring: bool, kind: int) -> Net:
	var n := Net.new(); n.W = pins.size(); n.H = H; n.ring = ring; n.pins = pins; n.kind = kind
	# the shares of the bones must make up exactly one: what is missing is multiplied by how far he stands from the middle of the map
	for w in pins:
		var sum := 0.0
		for k in 4: if w[1][k] <= .01: w[1][k] = 0.0
		for k in 4: sum += w[1][k]
		for k in 4: w[1][k] = w[1][k] / sum
	for j in H:
		for i in n.W:
			var a := Vector3(pins[i][2][0], pins[i][2][1], pins[i][2][2]); var d := Vector3(a.x, 0, a.z).normalized(); var f := j * gap
			n.rest.append(a + Vector3(0, -f, 0) + d * f * (.30 if ring else .26) + (Vector3(0, 0, -.018 * minf(j, 2)) if not ring else Vector3.ZERO))
	n.p = n.rest.duplicate(); n.q = n.p.duplicate(); n.old = n.p.duplicate(); n.out = n.p.duplicate(); n.top.resize(n.W); n.len_.resize(n.W * H)
	var tie := func(i: int, j: int, k: float): n.A.append(i); n.B.append(j); n.L.append(n.rest[i].distance_to(n.rest[j])); n.K.append(k)
	for j in H:
		for i in n.W:
			var a := j * n.W + i
			if j: n.len_[a] = n.len_[a - n.W] + n.rest[a].distance_to(n.rest[a - n.W]); tie.call(a - n.W, a, 1.0)
			if j and (i < n.W - 1 or ring): tie.call(a, j * n.W + (i + 1) % n.W, .9)
			if j > 1: tie.call(a - n.W * 2, a, .12)
			if j and (i < n.W - 1 or ring): tie.call(a - n.W, j * n.W + (i + 1) % n.W, .35)
	n.mat.shader = load("res://shaders/cloth.gdshader"); n.mat.set_shader_parameter("nx", n.W); n.mat.set_shader_parameter("ny", H); n.mat.set_shader_parameter("ring", ring); n.mat.set_shader_parameter("kind", kind)
	var v := PackedVector3Array(); var u := PackedVector2Array(); var ix := PackedInt32Array(); var FX := 36; var FY := 28 if not ring else 12
	for j in FY + 1: for i in FX + 1: v.append(Vector3(i, j, 0)); u.append(Vector2(i / float(FX), j / float(FY)))
	for j in FY: for i in FX: var a := j * (FX + 1) + i; ix.append_array([a, a + 1, a + FX + 1, a + 1, a + FX + 2, a + FX + 1])
	var A := []; A.resize(Mesh.ARRAY_MAX); A[Mesh.ARRAY_VERTEX] = v; A[Mesh.ARRAY_TEX_UV] = u; A[Mesh.ARRAY_INDEX] = ix; var m := ArrayMesh.new(); m.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES, A); n.mi.mesh = m; n.mi.material_override = n.mat; n.mi.custom_aabb = AABB(Vector3(-9999, -999, -9999), Vector3(19999, 1999, 19999)); n.mi.physics_interpolation_mode = Node.PHYSICS_INTERPOLATION_MODE_OFF; add_child(n.mi); return n
## the bones as they stand, each times the pose it was sewn in
func pose(at: Transform3D) -> void: X.resize(bind.size()); for j in bind.size(): X[j] = at * sk.get_bone_global_pose(bone_of[j]) * bind[j]
func sewn(w: Array) -> Vector3:
	var o := Vector3.ZERO; var v := Vector3(w[2][0], w[2][1], w[2][2]); for k in 4: if w[1][k] > .001: o += (X[int(w[0][k])] * v) * w[1][k]
	return o
func bp(n: String) -> Vector3: return sk.global_transform * sk.get_bone_global_pose(b[n]).origin
func _physics_process(dt0: float) -> void:
	if not visible or not body.is_visible_in_tree(): fresh = true; return
	# each cloth moves every other step, and is drawn in between
	beat += 1; var dt := dt0 * 2.0; pose(sk.global_transform); clock += dt0; var g := body.global_position; kk = absf(sk.global_basis.determinant()) ** (1.0 / 3.0) * absf((bind[0] as Transform3D).basis.determinant()) ** (1.0 / 3.0); if g.distance_to(last) > 3.0: fresh = true
	vel = (g - last) / dt0 if not fresh else Vector3.ZERO; last = g
	var hips := bp("Hips"); var chest := bp("Spine"); var back := -(body.global_basis.z.normalized()); var side := (bp("LeftArm") - bp("RightArm")).normalized(); var upv := (chest - hips).normalized(); back = side.cross(upv).normalized() * -1.0; if back.dot(-body.global_basis.z) < 0.0: back = -back
	var legs := []; for s in ["Left", "Right"]: legs.append([bp(s + "UpLeg"), bp(s + "Leg"), .115 * kk]); legs.append([bp(s + "Leg"), bp(s + "Foot"), .088 * kk])
	var arms := []; for s in ["Left", "Right"]: arms.append([bp(s + "Arm"), bp(s + "ForeArm"), .062 * kk]); arms.append([bp(s + "ForeArm"), bp(s + "Hand"), .054 * kk])
	var wd = Vector3(1, 0, .42).normalized() * (1.1 + 1.3 * maxf(0, sin(clock * .7) * sin(clock * .23 + 1.0)) + Game.sky.storm * 5.0) * (1.0 if not Game.inside else .06); var gl := spread > .5; var hl := bp("LeftHand"); var hr := bp("RightHand"); var floor_ := World.h(g.x, g.z) + .03 if not Game.inside else g.y + .02
	for n in nets:
		if not fresh and (beat + n.kind) % 2: n.half = 1.0; continue
		n.half = 0.0; var W := n.W; var N := W * n.H; var p := n.p; var q := n.q; n.old = p.duplicate(); var cape := n.kind == 0
		if fresh:
			for i in N: var w: Array = n.pins[i % W]; p[i] = X[int(w[0][0])] * n.rest[i]
			q = p.duplicate(); n.old = p.duplicate()
		for i in W: var t := sewn(n.pins[i]); p[i] = t; q[i] = t; n.top[i] = t
		var grav := Vector3(0, -9.6 if calm < .5 else -.7, 0) * dt * dt; var damp := .945 if calm < .5 else .82
		for i in range(W, N):
			var c := i % W; var r := i / W; var pv := p[i]; var v := (pv - q[i]) * damp; var gust := .55 + .45 * sin(clock * 2.6 + r * .8 + c * .5) + .30 * sin(clock * 6.3 - r * .7 + c * .9); var air = wd * gust - vel; var f = air * (.62 if cape else .30) * (.4 + r / float(n.H)); if gl and cape: f += Vector3(0, 26.0 * (1.0 - absf(c / (W - 1.0) - .5) * .8), 0) + air * .4
			q[i] = pv; p[i] = pv + v + grav + f * dt * dt * (1.0 if calm < .5 else .25)
		# standing or walking upright it wants to fall in even folds behind him; the faster he goes, the freer it is
		if cape and not gl and calm < .5 and upv.y > .8:
			var hold := .16 * (1.0 - smoothstep(1.5, 6.0, Vector2(vel.x, vel.z).length()))
			if hold > .002:
				for i in range(W, N):
					var c := i % W; var u := 1.0 - 2.0 * c / (W - 1.0); var fr := (i / W) / (n.H - 1.0); var aim := g + side * u * (.165 + .10 * fr) * kk + back * (.150 + .075 * fr - .05 * absf(u)) * kk; aim.y = n.top[c].y - n.len_[i] * kk * .97
					p[i] += (aim - p[i]) * hold * smoothstep(0.0, .35, fr)
		var A := n.A; var B := n.B; var KK := n.K; var nA := A.size(); if n.Lk.size() != nA or absf(n.kkk - kk) > .002: n.Lk = n.L.duplicate(); n.kkk = kk; for k in nA: n.Lk[k] *= kk
		var LL := n.Lk
		for it in (2 if cape else 1):
			for k in nA:
				var i := A[k]; var j := B[k]; var d := p[j] - p[i]; var l := d.length() + 1e-6; var e := (l - LL[k]) / l * KK[k]
				if i < W: p[j] -= d * e
				else: d *= e * .5; p[i] += d; p[j] -= d
			if gl and cape:
				for z in [[0, hl if p[0].distance_to(hl) < p[W - 1].distance_to(hl) else hr], [W - 1, hr if p[0].distance_to(hl) < p[W - 1].distance_to(hl) else hl]]: for r in [4, 5]: var i: int = r * W + z[0]; p[i] = p[i].lerp(z[1], .75)
		# it lies on him, never in him
		for i in range(W, N):
			var v := p[i]; var hit := false
			for z in (legs if not cape or i >= W * 3 else arms):
				var a: Vector3 = z[0]; var ab: Vector3 = z[1] - a; var t := clampf((v - a).dot(ab) / ab.length_squared(), 0, 1); var d := v - (a + ab * t); var l := d.length(); if l < z[2]: v += d * ((z[2] - l) / maxf(l, 1e-4)); hit = true
			if cape:
				var t := (v - hips).dot(upv) / maxf((chest - hips).length(), .01); if t > -.35 and t < 1.25: var o := hips.lerp(chest, clampf(t, 0, 1)); var e := .135 * kk - (v - o).dot(back); var sd := absf((v - o).dot(side)); if e > 0.0 and sd < .24 * kk: v += back * e * (1.0 - smoothstep(.13, .24, sd / kk)); hit = true
			else:
				var ax := v - hips; ax.y = 0; var l := ax.length(); var r2 := .150 * kk; if l < r2: v += ax / maxf(l, 1e-4) * (r2 - l); hit = true
			if v.y < floor_: v.y = floor_; hit = true
			if hit: q[i] = q[i].lerp(v, .35)
			var t0 := n.top[i % W]; var dd := v - t0; var ln := dd.length(); var mx := n.len_[i] * kk * 1.03; if ln > mx: v = t0 + dd * (mx / ln)
			p[i] = v
		n.p = p; n.q = q
	fresh = false
func _process(_dt: float) -> void:
	if not body.is_visible_in_tree():
		for n in nets: n.mi.visible = false
	else:
		# drawn between two steps, just as he is; the seam always where his shoulders are now
		var f := Engine.get_physics_interpolation_fraction(); pose(sk.get_global_transform_interpolated())
		for n in nets:
			n.mi.visible = true; var W := n.W; var o := n.out; var df := PackedVector3Array(); df.resize(W); for i in W: var s := sewn(n.pins[i]); df[i] = s - n.old[i].lerp(n.p[i], (f + n.half) * .5); o[i] = s
			for i in range(W, W * n.H): o[i] = n.old[i].lerp(n.p[i], (f + n.half) * .5) + df[i % W] * maxf(0.0, 1.0 - (i / W) * .16)
			n.out = o; n.mat.set_shader_parameter("pts", o)

class_name Cape extends Node3D
## What Asa wears: a scarf, belt and pouches fixed to his bones, and two real pieces of cloth sewn to him, the plaid cape and the kilt.
## The cloth is a coarse net of points moved here; the graphics card lays a fine smooth sheet through them.
class Net:
	var W: int; var H: int; var ring: bool; var p := PackedVector3Array(); var q := PackedVector3Array(); var old := PackedVector3Array(); var pins: Array; var A := PackedInt32Array(); var B := PackedInt32Array(); var L := PackedFloat32Array(); var K := PackedFloat32Array(); var mi := MeshInstance3D.new(); var mat := ShaderMaterial.new(); var len_ := PackedFloat32Array(); var out := PackedVector3Array(); var top := PackedVector3Array(); var rest := PackedVector3Array(); var kind := 0; var half := 0.0; var Lk := PackedFloat32Array(); var kkk := 0.0
var body: Body; var spread := 0.0; var storm_v := Vector3.ZERO; var calm := 0.0; var nets: Array[Net] = []; var last := Vector3.ZERO; var fresh := true; var sk: Skeleton3D; var bind := []; var bone_of := PackedInt32Array(); var kk := 1.0; var b := {}; var low: Array = []; var clock := 0.0; var vel := Vector3.ZERO; var X := []; var beat := 0; var tips := []; var poser: Poser; var W0 := PackedVector3Array()
func _init(bd: Body) -> void:
	body = bd; sk = bd.sk; top_level = true; physics_interpolation_mode = Node.PHYSICS_INTERPOLATION_MODE_OFF
	var J: Dictionary = JSON.parse_string(FileAccess.get_file_as_string("res://people/asa_wear.json"))
	var src: MeshInstance3D
	for m in bd.model.find_children("*", "MeshInstance3D", true, false):
		if m.skin and str(m.name) != "Dress": src = m
	var sn: Skin = src.skin
	for j in sn.get_bind_count():
		bind.append(sn.get_bind_pose(j)); var i := sn.get_bind_bone(j); bone_of.append(i if i >= 0 else sk.find_bone(sn.get_bind_name(j)))
	for n in ["Hips", "Spine02", "Spine", "neck", "LeftArm", "LeftForeArm", "LeftHand", "RightArm", "RightForeArm", "RightHand", "LeftUpLeg", "LeftLeg", "LeftFoot", "RightUpLeg", "RightLeg", "RightFoot"]: b[n] = sk.find_bone(n)
	nets.append(net(J.cape, 8, .114, false, 0)); nets.append(net(J.kilt, 4, .092, true, 1)); low = even(J.cape1)
## the shares of the bones must make up exactly one: what is missing is multiplied by how far he stands from the middle of the map
func even(pins: Array) -> Array:
	for w in pins:
		var sum := 0.0
		for k in 4:
			if w[1][k] <= .01: w[1][k] = 0.0
			sum += w[1][k]
		for k in 4: w[1][k] = w[1][k] / sum
	return pins
func net(pins: Array, H: int, gap: float, ring: bool, kind: int) -> Net:
	var n := Net.new(); n.W = pins.size(); n.H = H; n.ring = ring; n.pins = pins; n.kind = kind
	even(pins)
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
	n.mat.shader = load("res://shaders/cloth.gdshader"); n.mat.set_shader_parameter("plaid", load("res://tex/plaid.webp")); n.mat.set_shader_parameter("braid", load("res://tex/braid.webp")); n.mat.set_shader_parameter("nx", n.W); n.mat.set_shader_parameter("ny", H); n.mat.set_shader_parameter("ring", ring); n.mat.set_shader_parameter("kind", kind)
	var v := PackedVector3Array(); var u := PackedVector2Array(); var ix := PackedInt32Array(); var FX := 36; var FY := 28 if not ring else 12
	for j in FY + 1: for i in FX + 1: v.append(Vector3(i, j, 0)); u.append(Vector2(i / float(FX), j / float(FY)))
	for j in FY: for i in FX: var a := j * (FX + 1) + i; ix.append_array([a, a + 1, a + FX + 1, a + 1, a + FX + 2, a + FX + 1])
	var A := []; A.resize(Mesh.ARRAY_MAX); A[Mesh.ARRAY_VERTEX] = v; A[Mesh.ARRAY_TEX_UV] = u; A[Mesh.ARRAY_INDEX] = ix; var m := ArrayMesh.new(); m.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES, A); n.mi.mesh = m; n.mi.material_override = n.mat; n.mi.custom_aabb = AABB(Vector3(-9999, -999, -9999), Vector3(19999, 1999, 19999)); n.mi.physics_interpolation_mode = Node.PHYSICS_INTERPOLATION_MODE_OFF; add_child(n.mi); return n
## the bones as they stand, each times the pose it was sewn in
func bone(i: int) -> Transform3D: return poser.kept[i] if poser and poser.moved and poser.kept.has(i) else sk.get_bone_global_pose(i)
func pose(at: Transform3D) -> void:
	X.resize(bind.size()); for j in bind.size(): X[j] = at * bone(bone_of[j]) * bind[j]
## the flying skin: from the neck along the arms to the wrists, from there in a bow to the ankles, blown up by the air beneath it
func skin(at: Transform3D, n: Net) -> PackedVector3Array:
	var o := PackedVector3Array(); var W := n.W; var H := n.H; o.resize(W * H); var P := func(s: String) -> Vector3: return at * bone(b[s]).origin
	var hips: Vector3 = P.call("Hips"); var chest: Vector3 = P.call("Spine"); var neck: Vector3 = P.call("neck"); var kl: Vector3 = (P.call("LeftLeg") + P.call("RightLeg")) * .5; var al: Vector3 = P.call("LeftFoot"); var ar: Vector3 = P.call("RightFoot"); var side: Vector3 = (P.call("LeftArm") - P.call("RightArm")).normalized(); var axis := (neck - hips).normalized(); var back := side.cross(axis).normalized(); if back.dot(-(at.basis.z)) < 0.0: back = -back
	if n.kind == 1: # the kilt lies along his thighs
		var dn := (kl - hips).normalized()
		for i in W * H: var t0 := sewn(n.pins[i % W]); var ra := t0 - hips; ra = (ra - dn * ra.dot(dn)).normalized(); o[i] = t0 + (dn + ra * .16).normalized() * n.len_[i] * kk * .96 + ra * (sin(clock * 27.0 + i * 1.7) * .012 + sin(clock * 41.0 + (i % W) * 2.9) * .008) * (i / W)
		return o
	var hv := kk; var mid := [Vector3.ZERO, neck.lerp(chest, .55), chest.lerp(hips, .12), chest.lerp(hips, .62), hips - axis * .04 * hv, hips.lerp(kl, .50), hips.lerp(kl, .98), kl.lerp((al + ar) * .5, .80)]; var E := [[], []]; tips.clear(); var fo: float = poser.fold if poser else 0.0
	for z in 2:
		var S: String = ["Left", "Right"][z]; var A: Vector3 = P.call(S + "Arm"); var F: Vector3 = P.call(S + "ForeArm"); var D: Vector3 = P.call(S + "Hand"); D += (D - F).normalized() * .05 * hv; var K: Vector3 = al if z == 0 else ar; var inw := (D - K).cross(back).normalized(); if inw.dot(hips - (D + K) * .5) < 0.0: inw = -inw
		E[z] = [Vector3.ZERO, A.lerp(F, .72), D]; for q in [.24, .48, .72, .90, 1.0]: E[z].append(D.lerp(K, q) + inw * (sin(q * PI) * .050 - .085 * q) * hv + back * .055 * q * hv)
		tips.append(D)
	for i in W:
		o[i] = sewn(n.pins[i]); var u := 1.0 - 2.0 * i / (W - 1.0); var au := absf(u)
		for r in range(1, H):
			var v := r / (H - 1.0); var e: Vector3 = E[0 if u > 0.0 else 1][r]; var c: Vector3 = mid[r] + back * (.115 - .03 * v) * hv; var full := (1.0 - au * au) * sin(minf(1.0, v * 1.15 + .1) * PI) * .11 + (1.0 - absf(au - .6) * 2.0) * sin(v * PI) * .05; var rip := (sin(v * 10.0 - clock * 23.0 + u * 3.5) * .012 * au + sin(v * 17.0 - clock * 37.0 - u * 5.0) * .008 * v) * (1.0 + clampf((vel.length() - 9.0) / 16.0, 0.0, 1.6)) + sin(v * 25.0 - clock * 61.0 + u * 8.0) * .006 * smoothstep(.55, 1.0, maxf(v, au)) * clampf((vel.length() - 9.0) / 12.0, 0.0, 1.5)
			o[r * W + i] = c.lerp(e, pow(au, .92)) + back * (full * (1.0 - .45 * (poser.dv if poser else 0.0)) * (1.0 - .8 * fo) + rip * (1.0 + 1.6 * fo * v) + sin(u * 10.0) * .016 * fo * sin(v * PI)) * hv + back * (.018 + .095 * smoothstep(.42, .72, v) * (1.0 - .45 * smoothstep(.88, 1.0, v)) * (1.0 - pow(au, 5.0))) * hv
	return o
func sewn(w: Array) -> Vector3:
	var o := Vector3.ZERO; var v := Vector3(w[2][0], w[2][1], w[2][2]); for k in 4: if w[1][k] > .001: o += (X[int(w[0][k])] * v) * w[1][k]
	return o
## what the wind does to cloth behind one who falls: it pulls, but not like a rope; the sheet fills, empties, and waves run along it to the edge
func flap(air: Vector3, u: float, v: float, side: Vector3, back: Vector3, cape: bool) -> Vector3:
	var s := air.length(); var d := air / maxf(s, .01); var k := clampf(s / 26.0, 0.0, 1.0); var c := u * 2.0 - 1.0; var n := side.cross(d).normalized()
	if not cape: return d * s * .10 + back * sin(clock * 19.0 + u * 9.0) * 22.0 * k * v
	var w := sin(v * 8.5 - clock * 15.0 + c * 1.6) + .55 * sin(v * 15.0 - clock * 24.0 - c * 2.7); var z := sin(v * 5.0 - clock * 8.3 + 1.0)
	return d * (7.0 + 15.0 * k) + n * w * 95.0 * k * (.25 + v) + side * (c * (78.0 + 26.0 * z) * (1.0 - .55 * v) + z * 30.0 * v) * k
func bp(n: String) -> Vector3: return sk.global_transform * bone(b[n]).origin
func _physics_process(dt0: float) -> void:
	if not visible or not body.is_visible_in_tree(): fresh = true; return
	# each cloth moves every other step, and is drawn in between
	beat += 1; var dt := dt0 * 2.0; pose(sk.global_transform); clock += dt0; var g := body.global_position; kk = absf(sk.global_basis.determinant()) ** (1.0 / 3.0) * absf((bind[0] as Transform3D).basis.determinant()) ** (1.0 / 3.0); if g.distance_to(last) > 3.0: fresh = true
	vel = (g - last) / dt0 if not fresh else Vector3.ZERO; last = g
	var hips := bp("Hips"); var chest := bp("Spine"); var back := -(body.global_basis.z.normalized()); var side := (bp("LeftArm") - bp("RightArm")).normalized(); var upv := (chest - hips).normalized(); back = side.cross(upv).normalized() * -1.0; if back.dot(-body.global_basis.z) < 0.0: back = -back
	var legs := []; for s in ["Left", "Right"]: legs.append([bp(s + "UpLeg"), bp(s + "Leg"), .115 * kk]); legs.append([bp(s + "Leg"), bp(s + "Foot"), .088 * kk])
	var arms := []; for s in ["Left", "Right"]: arms.append([bp(s + "Arm"), bp(s + "ForeArm"), .062 * kk]); arms.append([bp(s + "ForeArm"), bp(s + "Hand"), .054 * kk])
	var drop := smoothstep(0.0, 1.0, maxf(poser.fall, poser.trail)) if poser else 0.0; var wd = Vector3(1, 0, .42).normalized() * (1.1 + 1.3 * maxf(0, sin(clock * .7) * sin(clock * .23 + 1.0)) + Game.sky.storm * 5.0) * (1.0 if not Game.inside else .06) + storm_v; storm_v = storm_v.lerp(Vector3.ZERO, minf(1.0, dt * 2.5)); var gl := spread > .5; var hl := bp("LeftHand"); var hr := bp("RightHand"); var floor_ := World.h(g.x, g.z) + .03 if not Game.inside else g.y + .02
	for n in nets:
		if not fresh and (beat + n.kind) % 2: n.half = 1.0; continue
		n.half = 0.0; var W := n.W; var N := W * n.H; var p := n.p; var q := n.q; n.old = p.duplicate(); var cape := n.kind == 0
		if fresh:
			for i in N: var w: Array = n.pins[i % W]; p[i] = X[int(w[0][0])] * n.rest[i]
			q = p.duplicate(); n.old = p.duplicate()
		for i in W: var t := sewn(n.pins[i]); p[i] = t; q[i] = t; n.top[i] = t
		var grav := Vector3(0, -9.6 if calm < .5 else -.7, 0) * dt * dt; var damp := .945 if calm < .5 else .82
		for i in range(W, N):
			var c := i % W; var r := i / W; var pv := p[i]; var v := (pv - q[i] - vel * dt * drop) * damp + vel * dt * drop; var gust := .55 + .45 * sin(clock * 2.6 + r * .8 + c * .5) + .30 * sin(clock * 6.3 - r * .7 + c * .9); var air = wd * gust - vel; var f = air * (.62 if cape else .30) * (.4 + r / float(n.H)); if drop > .01: f = f.lerp(flap(air, c / (W - 1.0), r / (n.H - 1.0), side, back, cape), drop)
			if gl and cape: f += Vector3(0, 26.0 * (1.0 - absf(c / (W - 1.0) - .5) * .8), 0) + air * .4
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
				var t := (v - hips).dot(upv) / maxf((chest - hips).length(), .01); if t > -.35 and t < 1.25: var o := hips.lerp(chest, clampf(t, 0, 1)); var e := (.135 + .022 * smoothstep(.45, .0, t)) * kk - (v - o).dot(back); var sd := absf((v - o).dot(side)); if e > 0.0 and sd < .24 * kk: v += back * e * (1.0 - smoothstep(.13, .24, sd / kk)); hit = true
			else:
				var ax := v - hips; ax.y = 0; var l := ax.length(); var r2 := .150 * kk; if l < r2: v += ax / maxf(l, 1e-4) * (r2 - l); hit = true
			if v.y < floor_: v.y = floor_; hit = true
			if hit: q[i] = q[i].lerp(v, .35)
			var t0 := n.top[i % W]; var dd := v - t0; var ln := dd.length(); var mx := n.len_[i] * kk * 1.03; if ln > mx: v = t0 + dd * (mx / ln)
			p[i] = v
		var wk := smoothstep(0.0, 1.0, poser.wing) if poser else 0.0
		if not cape: wk = maxf(wk, drop * .88)
		if wk > .001: # while he flies the cloth is a wing, not a rag; it only remembers where it is, for when he folds it
			var T := skin(sk.global_transform, n); for i in range(W, N): p[i] = p[i].lerp(T[i], wk); q[i] = p[i] - vel * dt * .92
		if cape and wk < .999: # under the mantle it lies still on his back
			for i in W: var s := sewn(low[i]); p[W + i] = p[W + i].lerp(s, .9 * (1.0 - wk)); q[W + i] = q[W + i].lerp(s, .9 * (1.0 - wk))
			for i in W: var s := sewn(low[i]); var k := 2 * W + i; var o_ := (p[k] - s).dot(back) - .006 * kk; if o_ > 0.0: p[k] -= back * o_ * .85 * (1.0 - wk); q[k] -= back * o_ * .85 * (1.0 - wk) # the hood's point lies over it
		n.p = p; n.q = q
	fresh = false
func _process(_dt: float) -> void:
	if not body.is_visible_in_tree():
		for n in nets: n.mi.visible = false
	else:
		# drawn between two steps, just as he is; the seam always where his shoulders are now
		var f := Engine.get_physics_interpolation_fraction(); pose(sk.get_global_transform_interpolated())
		for n in nets:
			n.mi.visible = true; n.mat.set_shader_parameter("flash", body.flash); var W := n.W; var o := n.out; var df := PackedVector3Array(); df.resize(W); for i in W: var s := sewn(n.pins[i]); df[i] = s - n.old[i].lerp(n.p[i], (f + n.half) * .5); o[i] = s
			for i in range(W, W * n.H): o[i] = n.old[i].lerp(n.p[i], (f + n.half) * .5) + df[i % W] * maxf(0.0, 1.0 - (i / W) * .16)
			var wk := smoothstep(0.0, 1.0, poser.wing) if poser else 0.0
			if n.kind == 1 and poser: wk = maxf(wk, smoothstep(0.0, 1.0, maxf(poser.fall, poser.trail)) * .88)
			if wk > .001: var T := skin(sk.get_global_transform_interpolated(), n); for i in range(W, W * n.H): o[i] = o[i].lerp(T[i], wk)
			n.out = o; n.mat.set_shader_parameter("pts", o); if n.kind == 0: n.mat.set_shader_parameter("taut", wk)

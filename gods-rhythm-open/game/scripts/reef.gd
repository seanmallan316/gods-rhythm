class_name Reef extends Node3D
## The sea that lives: what grows on its bed round the diver, shoals that part before him, bells that drift where it is deep.
const R := 46.0; const CELL := 11.0
const HUES := {"kelp": ["8f9a3a", "a8923c", "6f8f42"], "grass": ["5fae5a", "7fb04a", "4f9a72"], "stag": ["f08a5a", "e8c070", "b48ae0", "f2a0b8"], "fan": ["b03a78", "e06a3a", "8a4ad0", "e8b040"], "dome": ["7fae6a", "c8a060", "9a78b8"], "plate": ["6aa0a8", "c09068", "8fae78"], "sponge": ["e0a030", "b050a0", "e0603a"], "stone": ["a06a80", "7a8a60", "b0785a"]}
const KINDS := ["kelp0", "kelp1", "grass0", "stag0", "stag1", "fan0", "fan1", "dome0", "dome1", "dome2", "plate0", "sponge0", "stone0", "stone1", "stone2"]
const SHOALS := [[46, 2.7, 0], [22, 2.0, 1], [7, 2.6, 2], [16, 2.0, 3], [34, 1.7, 4], [40, 2.5, 0], [18, 1.8, 1], [20, 1.9, 4]] # how many, how wide, what
var mesh := {}; var mat: ShaderMaterial; var fmat: ShaderMaterial; var jmat: ShaderMaterial; var mm := {}; var inst := {}; var fishes: Array[MultiMeshInstance3D] = []; var bells: MultiMeshInstance3D; var made := false; var at := Vector2i(99999, 99999); var todo: Array = []; var fill := {}; var sc: Array = []; var rn := RandomNumberGenerator.new()
func make() -> void:
	made = true; var s: Node = (load("res://things/reef.glb") as PackedScene).instantiate(); for n in s.find_children("*", "MeshInstance3D", true, false): mesh[str(n.name)] = n.mesh
	s.free(); mat = Kit.sm("reef"); fmat = Kit.sm("fish"); jmat = Kit.sm("jelly"); mat.set_shader_parameter("near_r", R)
	for k in KINDS: var m := MultiMeshInstance3D.new(); m.material_override = mat; m.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF; m.custom_aabb = AABB(Vector3(-9999, -999, -9999), Vector3(19999, 1999, 19999)); m.physics_interpolation_mode = Node.PHYSICS_INTERPOLATION_MODE_OFF; add_child(m); inst[k] = m
	var ix := [[], [], []]; for i in SHOALS.size(): for j in int(ceilf(SHOALS[i][0] * lerpf(.5, 1.0, Game.quality))): ix[[0, 1, 2, 1, 0][SHOALS[i][2]]].append(Color((i + .5) / 8.0, rn.randf(), rn.randf(), rn.randf()))
	for b in 3: fishes.append(crowd(mesh["fish%d" % b], ix[b], fmat))
	var jl := []; for i in int(26 * lerpf(.5, 1.0, Game.quality)): jl.append(Color(rn.randf(), rn.randf(), rn.randf(), rn.randf()))
	bells = crowd(mesh["jelly"], jl, jmat)
	for i in SHOALS.size(): sc.append({"p": Vector3(0, -999, 0), "v": Vector3(1, 0, 0), "to": Vector3.ZERO, "t": 0.0, "k": 0.0})
func crowd(me: Mesh, cu: Array, m: Material) -> MultiMeshInstance3D:
	var q := MultiMesh.new(); q.transform_format = MultiMesh.TRANSFORM_3D; q.use_custom_data = true; q.mesh = me; q.instance_count = cu.size(); for i in cu.size(): q.set_instance_transform(i, Transform3D()); q.set_instance_custom_data(i, cu[i])
	var o := MultiMeshInstance3D.new(); o.multimesh = q; o.material_override = m; o.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF; o.custom_aabb = AABB(Vector3(-9999, -999, -9999), Vector3(19999, 1999, 19999)); o.physics_interpolation_mode = Node.PHYSICS_INTERPOLATION_MODE_OFF; add_child(o); return o
func step(dt: float, c: Vector3, h: Vector3, under: bool, wet: bool) -> void:
	var on = (under or wet) and World.h(h.x, h.z) < -1.5 and not Game.main.sunk
	if not on: visible = false; return
	if not made: make()
	visible = true; grow(c, h); swim(dt, h); bells.visible = World.h(h.x, h.z) < -17.0; jmat.set_shader_parameter("amount", clampf((-World.h(h.x, h.z) - 15.0) / 25.0, 0.0, 1.0))
## the bed, cell by cell, a few each frame; the same stone always lies in the same place
func grow(c: Vector3, h: Vector3) -> void:
	var n := Vector2i(floori(h.x / CELL), floori(h.z / CELL)); var fresh := at.x > 90000 or maxi(absi(n.x - at.x), absi(n.y - at.y)) > 3
	if n != at and todo.is_empty() or fresh:
		at = n; fill = {}; todo = []; var m := ceili(R / CELL); for i in range(-m, m + 1): for j in range(-m, m + 1): if Vector2(i, j).length() * CELL < R + CELL * .7: todo.append(n + Vector2i(i, j))
	if todo.is_empty(): return
	var k := todo.size() if fresh else 9
	while k > 0 and not todo.is_empty(): cell(todo.pop_back()); k -= 1
	if todo.is_empty(): show_()
func lay(k: String, p: Vector3, yaw: float, s: Vector3, tilt := Vector3.UP) -> void:
	var b := Basis(Vector3.UP, yaw); if tilt != Vector3.UP: b = Basis(Quaternion(Vector3.UP, tilt)) * b
	var H: Array = HUES[k.rstrip("0123456789")]; var c := Color.html(H[rn.randi() % H.size()]).srgb_to_linear() * rn.randf_range(.8, 1.15); if not fill.has(k): fill[k] = []
	fill[k].append([Transform3D(b.scaled_local(s), p), Color(c.r, c.g, c.b, rn.randf())])
func patch(x: float, z: float, f: float, o: float) -> float: return sin(x * f + o) * cos(z * f * 1.13 + o * 2.0) * .6 + sin((x + z) * f * 1.9 + o * 3.0) * .4
func cell(q: Vector2i) -> void:
	rn.seed = hash(q); var x0 := q.x * CELL; var z0 := q.y * CELL; var d := World.h(x0 + CELL * .5, z0 + CELL * .5); if d > -1.2: return
	var few := lerpf(.55, 1.0, Game.quality); var warm := clampf((z0 + 900.0) / 500.0, .1, 1.0); var kf := patch(x0, z0, .045, 1.0); var gf := patch(x0, z0, .060, 4.0); var cf := patch(x0, z0, .052, 7.0)
	var spots := int((22 if kf > -.05 and d < -4.0 and d > -27.0 else 0) * few); for i in spots: var p := pick(x0, z0); var dp := -p.y; if dp > 3.6: lay("kelp%d" % (i % 2), p, rn.randf() * TAU, Vector3(1.0, minf(dp - .7, 15.0) * rn.randf_range(.62, 1.0), 1.0) * Vector3(1.2, 1, 1.2))
	if gf > -.10 and d > -14.0: for i in int(38 * few): var p := pick(x0, z0); if p.y < -1.1: lay("grass0", p, rn.randf() * TAU, Vector3.ONE * rn.randf_range(.9, 1.9), tip(p))
	if cf > -.35 or d < -22.0:
		for g in (2 if d > -32.0 else 1):
			var o := pick(x0, z0); if o.y > -2.2: continue
			var s := rn.randf_range(1.4, 4.2); lay("stone%d" % (rn.randi() % 3), o + Vector3(0, -.10, 0) * s, rn.randf() * TAU, Vector3(s, s * rn.randf_range(.7, 1.3), s))
			for i in int((17 if rn.randf() < warm else 6) * few):
				var a := rn.randf() * TAU; var r := s * rn.randf_range(.25, 1.15); var p := World.on(o.x + cos(a) * r, o.z + sin(a) * r, 0); var top := o.y + s * .36 - r * r / s * .5; var up := Vector3(cos(a), 1.3, sin(a)).normalized() if top > p.y else tip(p); p.y = maxf(p.y, top) - .05
				var w := rn.randf(); var k: String = ["stag0", "stag1", "dome0", "dome1", "dome2", "plate0", "fan0", "fan1", "sponge0", "sponge0"][mini(int(w * 10.0), 9)]; if p.y < -24.0 and not k.begins_with("fan"): k = "sponge0"
				lay(k, p, rn.randf() * TAU, Vector3.ONE * rn.randf_range(.55, 1.25) * (1.5 if k.begins_with("fan") or k == "plate0" else 1.0), up)
	for i in 1 + int(rn.randf() * 2.0): var p := pick(x0, z0); var s := rn.randf_range(.3, 1.1); lay("stone%d" % (i % 3), p, rn.randf() * TAU, Vector3(s, s * .8, s), tip(p))
func tip(p: Vector3) -> Vector3: return World.normal(p.x, p.z, 1.5).lerp(Vector3.UP, .4).normalized()
func pick(x0: float, z0: float) -> Vector3: return World.on(x0 + rn.randf() * CELL, z0 + rn.randf() * CELL, 0)
func show_() -> void:
	for k in KINDS:
		var L: Array = fill.get(k, []); var m: MultiMeshInstance3D = inst[k]; m.visible = not L.is_empty(); if L.is_empty(): continue
		var q := MultiMesh.new(); q.transform_format = MultiMesh.TRANSFORM_3D; q.use_custom_data = true; q.mesh = mesh[k]; q.instance_count = L.size(); for i in L.size(): q.set_instance_transform(i, L[i][0]); q.set_instance_custom_data(i, L[i][1])
		m.multimesh = q
## each shoal has somewhere to be, near him, and turns in wide bends
func swim(dt: float, h: Vector3) -> void:
	var P := PackedVector4Array(); var W := PackedVector4Array()
	for i in sc.size():
		var s: Dictionary = sc[i]; var rw: float = SHOALS[i][1]
		if s.p.distance_to(h) > 52.0: var a: float = -Game.cam.yaw - PI * .5 + rn.randf_range(-1.1, 1.1) if s.p.y < -900 else rn.randf() * TAU; var r: float = rn.randf_range(9, 26) if s.p.y < -900 else rn.randf_range(30, 40); s.p = room(h + Vector3(cos(a) * r, rn.randf_range(-4, 3), sin(a) * r), rw); s.to = s.p; s.k = 0.0; s.v = Vector3(rn.randf_range(-1, 1), 0, rn.randf_range(-1, 1)).normalized()
		s.t -= dt; if s.t < 0.0 or s.p.distance_to(s.to) < 3.0: s.t = rn.randf_range(5, 11); var a := rn.randf() * TAU; var r := rn.randf_range(5, 24); s.to = room(h + Vector3(cos(a) * r, rn.randf_range(-5, 3), sin(a) * r), rw)
		var off: Vector3 = s.p - (h + Vector3(0, .9, 0)); var shy := clampf(1.0 - off.length() / (rw + 3.5), 0.0, 1.0); var go: Vector3 = ((s.to - s.p).normalized() + off.normalized() * shy * 2.5).normalized(); s.v = s.v.slerp(go, 1.0 - exp(-dt * (.55 + shy * 3.0))) if s.v.normalized().dot(go) > -.98 else (s.v + Vector3(.05, 0, .03)).normalized(); s.v.y = clampf(s.v.y, -.45, .45); s.v = s.v.normalized(); s.k = minf(1.0, s.k + dt * .7)
		s.p += s.v * dt * ([1.7, 1.0, 1.5, .9, 1.2][SHOALS[i][2]] + shy * 5.0); var gd := World.h(s.p.x, s.p.z) + rw * 1.1 + 1.0
		if gd > 0.0: var dd := Swimmer.deeper(s.p); s.p += dd * dt * (2.0 + gd * 3.0); s.v = (s.v + dd * dt * 4.0).normalized() # away from the sand
		var y := level(s.p, rw); s.p.y = lerpf(s.p.y, y, 1.0 - exp(-dt * 2.5)); P.append(Vector4(s.p.x, s.p.y, s.p.z, rw)); W.append(Vector4(s.v.x, s.v.y, s.v.z, SHOALS[i][2]))
	fmat.set_shader_parameter("sch", P); fmat.set_shader_parameter("way", W)
func level(p: Vector3, r: float) -> float: var b := World.h(p.x, p.z) + r * .55 + .4; var t := -r * .55 - .5; return clampf(p.y, minf(b, t), t)
func room(p: Vector3, r: float) -> Vector3: # a place near that one with water enough for all of them
	for k in 12:
		if World.h(p.x, p.z) < -(r * 1.1 + 1.4): break
		var d := Swimmer.deeper(p); if d == Vector3.ZERO: break
		p += d * 3.0
	return Vector3(p.x, level(p, r), p.z)

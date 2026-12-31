extends Node3D
# test only: --clipview=who:clip+clip...  a row of ten moments of each clip, seen from its right front
func model() -> void: # --modelview=res://path : one model from four sides, with its size
	Kit.start(); var e := WorldEnvironment.new(); e.environment = Environment.new(); e.environment.background_mode = Environment.BG_COLOR; e.environment.background_color = Color(.35, .42, .5); e.environment.ambient_light_source = Environment.AMBIENT_SOURCE_COLOR; e.environment.ambient_light_color = Color.WHITE; e.environment.ambient_light_energy = .7; add_child(e); var s := DirectionalLight3D.new(); s.rotation = Vector3(-.8, .6, 0); add_child(s)
	var f := str(Shot.o.modelview); var m: Node3D = Kit.node(f) if Kit.M.has(f) else (load(f) as PackedScene).instantiate(); add_child(m); var b := AABB(); var first := true
	for q in m.find_children("*", "MeshInstance3D", true, false) + ([m] if m is MeshInstance3D else []):
		var a: AABB = q.global_transform * q.get_aabb(); b = a if first else b.merge(a); first = false; print(q.name, " ", a, " surf ", q.mesh.get_surface_count(), " vis ", q.visible, " mat ", q.mesh.surface_get_material(0))
	print("BOX ", b); var c := Camera3D.new(); c.projection = Camera3D.PROJECTION_ORTHOGONAL; c.size = b.size.length() * .8; c.far = 9999; add_child(c); var i := 0
	for v in [Vector3(0, .15, 1), Vector3(1, .15, 0), Vector3(0, 1, .01), Vector3(.7, .5, .7)]:
		c.look_at_from_position(b.get_center() + v.normalized() * b.size.length() * 2, b.get_center()); for k in 3: await get_tree().process_frame
		await Shot.snap(str(Shot.o.dir) + "/m%d.png" % i); i += 1
	get_tree().quit()
## test only: --clipview=cast : the people of the wilds in a row, whole and close
func cast() -> void:
	var W = load("res://scripts/wilds.gd"); var L: Array = W.Q.keys(); var i := 0
	for k in L: var D: Dictionary = W.Q[k]; var b := Body.make(D.m, D.h); add_child(b); b.position = Vector3(i * 1.5, 0, 0); b.play("idle"); i += 1
	var c := Camera3D.new(); c.projection = Camera3D.PROJECTION_ORTHOGONAL; add_child(c); c.size = 15.5; c.keep_aspect = Camera3D.KEEP_WIDTH; c.position = Vector3(6.75, 1.0, 20); for z in 12: await get_tree().process_frame
	await Shot.snap(str(Shot.o.dir) + "/cast.png"); get_tree().quit()
## test only: --clipview=faces:asa+pip : each face shut, half open, wide open and smiling, round, spread, sad with heavy lids, angry
func faces(C: PackedStringArray) -> void:
	var P := [[0.0, 0.0, "", 0.0], [.45, .1, "tender", 0.0], [1.0, 0.0, "joy", 0.0], [.55, -1.0, "wonder", 0.0], [.3, 1.0, "tease", 1.0], [.5, -.3, "cry", 0.0], [.8, .5, "anger", 0.0]]; var c := Camera3D.new(); c.projection = Camera3D.PROJECTION_ORTHOGONAL; add_child(c); c.size = .40 * C.size(); c.position = Vector3(.40 * (P.size() - 1) * .5, 20.2 - .2 * C.size(), 9)
	var B := []; for j in C.size(): for i in P.size(): var b := Body.make(C[j], 1.7); add_child(b); b.fixed = P[i]; b.play("idle", 0); b.ap.seek(.2, true); b.ap.pause(); B.append([b, i, j])
	for k in 3: await get_tree().process_frame
	for r in B:
		var b: Body = r[0]; var f: Array = b.fd.f; var g: Transform3D = b.sk.global_transform * b.sk.get_bone_global_pose(b.head) * b.F0; var z := g.basis.z.normalized(); var ec: Vector3 = g * Vector3((b.fd.eyes[0] + b.fd.eyes[2]) * .5, (b.fd.eyes[1] + b.fd.eyes[3]) * .22, 0); b.rotation.y = -atan2(z.x, z.z) + .25; var s = .092 / (g.basis.x.length() * (b.fd.eyes[2] - b.fd.eyes[0])); b.scale = Vector3.ONE * s; g = b.sk.global_transform * b.sk.get_bone_global_pose(b.head) * b.F0; ec = g * Vector3((b.fd.eyes[0] + b.fd.eyes[2]) * .5, (b.fd.eyes[1] + b.fd.eyes[3]) * .22, 0); b.position += Vector3(.40 * r[1], 20.0 - .40 * r[2], r[2] * 1.5) - ec
	for k in 5: await get_tree().process_frame
	await Shot.snap(str(Shot.o.dir) + "/faces.png"); get_tree().quit()
func portraits() -> void:
	var t: Texture2D = load("res://ui/medals.png"); var ma: Dictionary = JSON.parse_string(FileAccess.get_file_as_string("res://ui/medals.json")); var i := 0; var cl := CanvasLayer.new(); add_child(cl)
	for n in Portrait.MARKS:
		for k in 2: var p := Portrait.new(t); cl.add_child(p); p.show_(n, ma[n], Vector2(66 + (i % 15) * 132, 70 + (i / 15) * 270 + k * 135), .8, 0, false); p.set_process(false); p.mt.set_shader_parameter("open", [.45, 1.0][k]); p.mt.set_shader_parameter("wide", [.6, -.2][k]); p.mt.set_shader_parameter("blink", [1.0, 0.0][k])
		i += 1
	for k in 5: await get_tree().process_frame
	await Shot.snap(str(Shot.o.dir) + "/faces.png"); get_tree().quit()
func yaw_(q: PackedStringArray) -> float: return float(q[1]) if q.size() > 1 else .6
func dragon(yw: float) -> void:
	var P := [[0.0, Vector4.ZERO, 0.0, 0.0], [.35, Vector4.ZERO, 0.0, 0.0], [.7, Vector4(.2, .2, .05, .4), 1.0, 1.0], [1.0, Vector4(-.1, -.4, .1, .8), -1.0, 0.0], [1.25, Vector4(.5, .5, -.1, 1.0), 0.0, 0.0]]; var c := Camera3D.new(); c.projection = Camera3D.PROJECTION_ORTHOGONAL; add_child(c); c.size = 1.12; c.position = Vector3(2.2, 20.5, 9)
	for i in P.size():
		var b: Node3D = (load("res://people/moralith.glb") as PackedScene).instantiate(); add_child(b); b.position = Vector3(i * 1.1, 20, 0); b.rotation.y = yw
		for m in Moralith.skin(b, 1.0): m.set_shader_parameter("jaw", P[i][0]); m.set_shader_parameter("nod", P[i][1]); m.set_shader_parameter("brow", P[i][2]); m.set_shader_parameter("lidd", P[i][3]); m.set_shader_parameter("eyes", .8)
	for k in 5: await get_tree().process_frame
	await Shot.snap(str(Shot.o.dir) + "/faces.png"); get_tree().quit()
func _ready() -> void:
	if Shot.has("modelview"): model(); return
	Kit.start(); var q := str(Shot.o.clipview).split(":"); var C := q[1].split("+") if q.size() > 1 else PackedStringArray(); var n := 12; var e := WorldEnvironment.new(); e.environment = Environment.new(); e.environment.background_mode = Environment.BG_COLOR; e.environment.background_color = Color(.35, .42, .5); e.environment.ambient_light_source = Environment.AMBIENT_SOURCE_COLOR; e.environment.ambient_light_color = Color.WHITE; e.environment.ambient_light_energy = .7; add_child(e); var s := DirectionalLight3D.new(); s.rotation = Vector3(-.8, .6, 0); add_child(s)
	if q[0] == "cast": cast(); return
	if q[0] == "faces": faces(C); return
	if q[0] == "portraits": portraits(); return
	if q[0] == "dragon": dragon(yaw_(q)); return
	var c := Camera3D.new(); c.projection = Camera3D.PROJECTION_ORTHOGONAL; c.size = 2.3 * C.size(); add_child(c); c.position = Vector3(n * .95 - .95, C.size() * 1.15, 20); var W := q[2] if q.size() > 2 else ""; var yw := float(q[3]) if q.size() > 3 else 1.1
	for j in C.size():
		for i in n:
			var b := Body.make(q[0], 1.7); add_child(b); b.position = Vector3(i * 1.9, (C.size() - 1 - j) * 2.3 + .1, 0); b.rotation.y = yw; b.play(C[j], 0); b.ap.seek(b.length() * i / (n - 1.0) * .999, true); b.ap.pause(); if W: b.hold(W)
	for i in 4: await get_tree().process_frame
	await Shot.snap(str(Shot.o.dir) + "/clip.png"); get_tree().quit()

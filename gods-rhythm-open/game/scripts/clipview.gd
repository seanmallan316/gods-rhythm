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
func _ready() -> void:
	if Shot.has("modelview"): model(); return
	Kit.start(); var q := str(Shot.o.clipview).split(":"); var C := q[1].split("+") if q.size() > 1 else PackedStringArray(); var n := 12; var e := WorldEnvironment.new(); e.environment = Environment.new(); e.environment.background_mode = Environment.BG_COLOR; e.environment.background_color = Color(.35, .42, .5); e.environment.ambient_light_source = Environment.AMBIENT_SOURCE_COLOR; e.environment.ambient_light_color = Color.WHITE; e.environment.ambient_light_energy = .7; add_child(e); var s := DirectionalLight3D.new(); s.rotation = Vector3(-.8, .6, 0); add_child(s)
	if q[0] == "cast": cast(); return
	var c := Camera3D.new(); c.projection = Camera3D.PROJECTION_ORTHOGONAL; c.size = 2.3 * C.size(); add_child(c); c.position = Vector3(n * .95 - .95, C.size() * 1.15, 20); var W := q[2] if q.size() > 2 else ""; var yw := float(q[3]) if q.size() > 3 else 1.1
	for j in C.size():
		for i in n:
			var b := Body.make(q[0], 1.7); add_child(b); b.position = Vector3(i * 1.9, (C.size() - 1 - j) * 2.3 + .1, 0); b.rotation.y = yw; b.play(C[j], 0); b.ap.seek(b.length() * i / (n - 1.0) * .999, true); b.ap.pause(); if W: b.hold(W)
	for i in 4: await get_tree().process_frame
	await Shot.snap(str(Shot.o.dir) + "/clip.png"); get_tree().quit()

extends Node3D
# test only: --clipview=who:clip+clip...  a row of ten moments of each clip, seen from its right front
func _ready() -> void:
	Kit.start(); var q := str(Shot.o.clipview).split(":"); var C := q[1].split("+"); var n := 12; var e := WorldEnvironment.new(); e.environment = Environment.new(); e.environment.background_mode = Environment.BG_COLOR; e.environment.background_color = Color(.35, .42, .5); e.environment.ambient_light_source = Environment.AMBIENT_SOURCE_COLOR; e.environment.ambient_light_color = Color.WHITE; e.environment.ambient_light_energy = .7; add_child(e); var s := DirectionalLight3D.new(); s.rotation = Vector3(-.8, .6, 0); add_child(s)
	var c := Camera3D.new(); c.projection = Camera3D.PROJECTION_ORTHOGONAL; c.size = 2.3 * C.size(); add_child(c); c.position = Vector3(n * .95 - .95, C.size() * 1.15, 20); var W := q[2] if q.size() > 2 else ""; var yw := float(q[3]) if q.size() > 3 else 1.1
	for j in C.size():
		for i in n:
			var b := Body.make(q[0], 1.7); add_child(b); b.position = Vector3(i * 1.9, (C.size() - 1 - j) * 2.3 + .1, 0); b.rotation.y = yw; b.play(C[j], 0); b.ap.seek(b.length() * i / (n - 1.0) * .999, true); b.ap.pause(); if W: b.hold(W)
	for i in 4: await get_tree().process_frame
	await Shot.snap(str(Shot.o.dir) + "/clip.png"); get_tree().quit()

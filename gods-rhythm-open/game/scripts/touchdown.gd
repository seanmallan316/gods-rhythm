class_name Touchdown
## What a landing out of the sky does to the ground: cracks run out from his fist, the grass is blown flat, stones jump.
static func strike(p: Vector3, hard: float, wide := 0.0) -> void:
	var fx = Game.fx; fx.dust(p, 10 + int(16.0 * hard)); Game.stir(p + Vector3(0, .3, 0), 2.5 + 3.5 * hard); Game.shake(.22 + .30 * hard); Game.rumble(.5 + .5 * hard, .22)
	var k := World.under(p.x, p.z); var earth: Color = [Color(.34, .25, .16), Color(.72, .60, .45), Color(.50, .42, .30), Color(.95, .97, 1), Color(.93, .84, .64), Color(.60, .58, .56), Color(.90, .96, 1.0)][clampi(k, 0, 6)]
	for i in int(14 + 22 * hard): var a := randf() * TAU; var o := Vector3(cos(a), 0, sin(a)); fx.put(4, p + o * randf_range(.15, .5) + Vector3(0, .08, 0), o * randf_range(1.5, 5.5) * (.6 + hard) + Vector3(0, randf_range(2.0, 6.0) * (.5 + hard * .6), 0), randf_range(.03, .10), .02, randf_range(.6, 1.2), earth, 14.0, randf_range(-9, 9))
	for i in 20: var a := i * TAU / 20.0; var o := Vector3(cos(a), 0, sin(a)); fx.put(0, p + o * .5 + Vector3(0, .12, 0), o * (5.0 + 5.0 * hard) + Vector3(0, .4, 0), .35, 1.5, .55, Color(earth, .34), 0.0, randf_range(-1, 1), 3.2)
	crack(p, 1.3 + 1.5 * hard if wide <= 0.0 else wide)
static func crack(p: Vector3, R: float) -> void:
	if Game.inside or p.y - World.h(p.x, p.z) > .35 or World.under(p.x, p.z) == 6: return
	var N := 12; var v := PackedVector3Array(); var u := PackedVector2Array(); var ix := PackedInt32Array()
	for j in N + 1: for i in N + 1: var x := (i / float(N) - .5) * 2.0 * R; var z := (j / float(N) - .5) * 2.0 * R; v.append(Vector3(x, World.h(p.x + x, p.z + z) - p.y + .035, z)); u.append(Vector2(i / float(N), j / float(N)))
	for j in N: for i in N: var a := j * (N + 1) + i; ix.append_array([a, a + 1, a + N + 1, a + 1, a + N + 2, a + N + 1])
	var A := []; A.resize(Mesh.ARRAY_MAX); A[Mesh.ARRAY_VERTEX] = v; A[Mesh.ARRAY_TEX_UV] = u; A[Mesh.ARRAY_INDEX] = ix; var m := ArrayMesh.new(); m.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES, A)
	var o := MeshInstance3D.new(); o.mesh = m; var mt := Kit.sm("fistcrack"); mt.set_shader_parameter("tex", load("res://tex/fistcrack.png")); mt.render_priority = 1; o.material_override = mt; o.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF; Game.main.add_child(o); o.global_position = p; o.rotation.y = 0.0
	var t := o.create_tween(); t.tween_method(func(s: float) -> void: mt.set_shader_parameter("age", s), 0.0, 8.6, 8.6); t.tween_callback(o.queue_free)

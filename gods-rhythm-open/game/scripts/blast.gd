class_name Blast extends SubViewport
## A small picture, a hundred metres round the eye, of the wind that the dragon makes: every stroke of his wings and every step of his feet sends a ring of it over the land. Grass, flowers, bushes and trees read it (blasted() in common.gdshaderinc);
## drawn once, it costs them one glance each, however many of them there are.
const HALF := 110.0; var q := [[Vector3.ZERO, 99.0, 0.0, 1.0], [Vector3.ZERO, 99.0, 0.0, 1.0], [Vector3.ZERO, 99.0, 0.0, 1.0], [Vector3.ZERO, 99.0, 0.0, 1.0]]; var m := ShaderMaterial.new(); var on := false
func _ready() -> void:
	size = Vector2i(128, 128); disable_3d = true; gui_disable_input = true; render_target_update_mode = SubViewport.UPDATE_DISABLED; var c := ColorRect.new(); c.size = Vector2(128, 128); m.shader = load("res://shaders/blast.gdshader"); c.material = m; add_child(c); RenderingServer.global_shader_parameter_set("blast_t", get_texture())
func left(b: Array) -> float: return b[2] * maxf(0.0, 1.0 - b[1] / 3.2)
func add(p: Vector3, hard: float, far: float) -> void:
	var o := 0
	for i in 4: if left(q[i]) < left(q[o]): o = i
	if hard > left(q[o]): q[o] = [p, 0.0, hard, far]
func _process(dt: float) -> void:
	var S := Vector4.ZERO; var R := Vector4.ONE; var B := PackedVector4Array(); var any := false
	for i in 4:
		var b: Array = q[i]; b[1] += dt; if b[1] > 4.2: b[2] = 0.0
		S[i] = b[2] * smoothstep(4.2, 2.6, b[1]); R[i] = b[3]; any = any or S[i] > .01; B.append(Vector4(b[0].x, b[0].y, b[0].z, b[1]))
	if not any:
		if on: on = false; render_target_update_mode = SubViewport.UPDATE_DISABLED; RenderingServer.global_shader_parameter_set("blast_c", Vector4(0, 0, 1, 0))
		return
	if not on: on = true; render_target_update_mode = SubViewport.UPDATE_ALWAYS
	var c: Vector3 = Game.cam.global_position if Game.cam else Vector3.ZERO; c = (c / 4.0).floor() * 4.0; m.set_shader_parameter("B", B); m.set_shader_parameter("S", S); m.set_shader_parameter("R", R); m.set_shader_parameter("mid", Vector3(c.x, c.z, HALF)); RenderingServer.global_shader_parameter_set("blast_c", Vector4(c.x, c.z, HALF, 1.0))

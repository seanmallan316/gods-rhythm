class_name Grace extends Node3D
## What comes from above: sunlight that breaks through and falls on him when he gives thanks. It is never his own doing.
var tm := 0.0; var span := 4.0; var mats: Array = []; var R := 2.0; var lamp := OmniLight3D.new(); var power := 1.0
static func beam(p: Vector3, r := 1.9, s := 4.6, hue := Color(1, .86, .56), tall := 30.0) -> Grace:
	var n := Grace.new(); n.span = s; n.R = r; Game.main.add_child(n); n.global_position = p
	for k in 2: # a soft outer light and a clear heart
		var c := CylinderMesh.new(); c.top_radius = r * [1.5, .62][k]; c.bottom_radius = r * [1.0, .42][k]; c.height = tall; c.cap_top = false; c.cap_bottom = false; c.radial_segments = 48; var i := MeshInstance3D.new(); i.mesh = c; i.position.y = tall * .5 - .3; var m := Kit.sm("heavenlight"); m.set_shader_parameter("hue", hue); m.set_shader_parameter("heart", float(k)); i.material_override = m; i.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF; i.extra_cull_margin = 8.0; n.mats.append(m); n.add_child(i)
	n.lamp.light_color = hue; n.lamp.omni_range = r * 4.5; n.lamp.shadow_enabled = false; n.lamp.position.y = 3.2; n.add_child(n.lamp); return n
func _process(dt: float) -> void:
	tm += dt; var on := smoothstep(0.0, 1.1, tm) * smoothstep(span, span - 1.5, tm) * power; for m in mats: m.set_shader_parameter("on", on)
	lamp.light_energy = 2.6 * on
	if randf() < dt * 22 * on: var a := randf() * TAU; var r := sqrt(randf()) * R; Game.fx.put(7, global_position + Vector3(cos(a) * r, randf_range(2.0, 7.0), sin(a) * r), Vector3(randf_range(-.1, .1), randf_range(-.55, -.25), randf_range(-.1, .1)), .09, .02, randf_range(2.0, 4.0), [Color(1, .92, .70), Color(1, 1, .94)][randi() % 2], .02, 0, .3)
	if tm > span: queue_free()

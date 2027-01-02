class_name WingWake extends Node3D
## The air a wing as big as a sail throws off: with each stroke two bands of vapour are torn from the wing tips, curl inward and melt.
var u: Umbral; var H := PackedVector4Array(); var V := []; var beat := 0.0; var m := MultiMeshInstance3D.new(); var was := [Vector3.INF, Vector3.INF]; var on := 0.0; const N := 28
func _init(d: Umbral) -> void: u = d
func _ready() -> void:
	top_level = true; H.resize(56); V.resize(56); for i in 56: V[i] = Vector3.ZERO
	var q := MultiMesh.new(); q.transform_format = MultiMesh.TRANSFORM_3D; q.mesh = Gusts.strip(27); q.instance_count = 2; for i in 2: q.set_instance_transform(i, Transform3D.IDENTITY)
	m.multimesh = q; m.material_override = Kit.sm("gust"); m.material_override.set_shader_parameter("kind", 2); m.material_override.set_shader_parameter("fat", 22.0); m.material_override.set_shader_parameter("power", 1.0); m.material_override.render_priority = 5; m.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF; m.custom_aabb = AABB(Vector3(-9999, -999, -9999), Vector3(19999, 2999, 19999)); m.physics_interpolation_mode = Node.PHYSICS_INTERPOLATION_MODE_OFF; add_child(m)
func step(dt: float) -> void:
	var w := u.fly * u.amp * clampf(u.effort * 1.3, 0.0, 1.0) * (1.0 - u.limp); on = lerpf(on, w, 1.0 - exp(-dt * 3.0)); m.visible = on > .03; if not m.visible: was = [Vector3.INF, Vector3.INF]; return
	beat -= dt; var push_ := beat <= 0.0; if push_: beat = .045
	var f := Vector3(sin(u.face), 0, cos(u.face)); var dr := maxf(0.0, Umbral.drive(u.cyc - .10))
	for k in 2:
		var s := "wL" if k == 0 else "wR"; var p := u.at(s + "1", u.j(s + "1e") - u.j(s + "1")); var tv: Vector3 = (p - was[k]) / maxf(dt, .001) if was[k] != Vector3.INF else Vector3.ZERO; was[k] = p; var o := k * N
		for i in range(1, N): var a := H[o + i]; if a.w <= 0.0: continue
		for i in range(1, N): # it curls about the way he flies, and slows
			var a := H[o + i]; var v: Vector3 = V[o + i]; v = v.rotated(f, (1.0 if k == 0 else -1.0) * dt * 2.1) * (1.0 - dt * .55); V[o + i] = v; H[o + i] = Vector4(a.x + v.x * dt, a.y + v.y * dt, a.z + v.z * dt, a.w * (1.0 - dt * .55))
		if push_:
			for i in range(N - 1, 1, -1): H[o + i] = H[o + i - 1]; V[o + i] = V[o + i - 1]
			H[o + 1] = Vector4(p.x, p.y, p.z, on * (.18 + .82 * dr)); V[o + 1] = tv.limit_length(26.0) * .16 + Vector3(0, -1.2, 0)
		H[o] = Vector4(p.x, p.y, p.z, on * (.18 + .82 * dr))
	m.material_override.set_shader_parameter("hist", H)

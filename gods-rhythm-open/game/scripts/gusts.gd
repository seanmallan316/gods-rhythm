class_name Gusts extends Node3D
## Wind one can see while he flies: threads of air, torn cloud, and vapour that streams from his hands.
var m: Array[MultiMeshInstance3D] = []; var pow_ := 0.0; var drift := 0.0; var H := PackedVector4Array(); var beat := 0.0; var fl := Vector3(0, 0, 1)
static func strip(nx: int) -> ArrayMesh:
	var v := PackedVector3Array(); var u := PackedVector2Array(); var ix := PackedInt32Array(); for i in nx + 1: for j in 2: v.append(Vector3(i, j, 0)); u.append(Vector2(i / float(nx), j))
	for i in nx: var o := i * 2; ix.append_array([o, o + 1, o + 2, o + 1, o + 3, o + 2])
	var A := []; A.resize(Mesh.ARRAY_MAX); A[Mesh.ARRAY_VERTEX] = v; A[Mesh.ARRAY_TEX_UV] = u; A[Mesh.ARRAY_INDEX] = ix; var o := ArrayMesh.new(); o.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES, A); return o
func _ready() -> void:
	H.resize(56)
	for k in 4:
		var q := MultiMesh.new(); q.transform_format = MultiMesh.TRANSFORM_3D; q.mesh = strip([10, 1, 27, 14][k]); q.instance_count = int([110.0, 26.0, 2.0, 84.0][k] * (lerpf(.55, 1.0, Game.quality) if k < 2 else 1.0)); for i in q.instance_count: q.set_instance_transform(i, Transform3D.IDENTITY)
		var o := MultiMeshInstance3D.new(); o.multimesh = q; o.material_override = Kit.sm("gust"); o.material_override.set_shader_parameter("kind", k); o.material_override.render_priority = 6; o.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF; o.custom_aabb = AABB(Vector3(-9999, -999, -9999), Vector3(19999, 2999, 19999)); o.physics_interpolation_mode = Node.PHYSICS_INTERPOLATION_MODE_OFF; o.visible = false; add_child(o); m.append(o)
## what the air does to one who falls through it: it is torn off at his feet, his hands, his knees and his shoulders
var tear := 0.0; var way := Vector3(0, -1, 0); var run_ := 0.0; const AT := ["LeftFoot", "RightFoot", "LeftHand", "RightHand", "LeftLeg", "RightLeg", "LeftArm", "RightArm", "Spine01"]
func wake(dt: float, h: Player) -> void:
	var v := h.velocity; var sp := v.length(); var to := 0.0 if Game.inside or h.st == "swim" else smoothstep(7.0, 24.0, sp) * maxf(h.skyf, .55 if h.st == "glide" else 0.0); tear = lerpf(tear, to, 1.0 - exp(-dt * (6.0 if to > tear else 4.0))); m[3].visible = tear > .01; if tear <= .01: return
	if sp > 2.0: var d := v / sp; way = (way.lerp(d, 1.0 - exp(-dt * 7.0)) + d * .001).normalized()
	run_ += dt * (.7 + sp / 30.0); var A := PackedVector4Array(); var sk := h.body.sk; var X := sk.get_global_transform_interpolated(); var s: ShaderMaterial = m[3].material_override
	for n in AT: var q: Vector3 = X * h.cape.bone(sk.find_bone(n)).origin; A.append(Vector4(q.x, q.y, q.z, tear))
	s.set_shader_parameter("at", A); s.set_shader_parameter("power", tear); s.set_shader_parameter("flow", way); s.set_shader_parameter("drift", run_)
func step(dt: float, _p: Vector3) -> void:
	var h: Player = Game.hero; wake(dt, h); var on := h.st == "glide" and not Game.inside; var v := h.air_v if on else 0.0
	pow_ = lerpf(pow_, smoothstep(8.0, 30.0, v) if on else 0.0, 1.0 - exp(-dt * (2.5 if on else 5.0))); var see := pow_ > .01; for k in 3: m[k].visible = see
	if not see: for i in 56: H[i].w = 0.0
	if not see: return
	if on and h.velocity.length() > 3.0: fl = fl.slerp(h.velocity.normalized(), 1.0 - exp(-dt * 3.0)).normalized() if fl.dot(h.velocity.normalized()) > -.9 else h.velocity.normalized()
	drift += dt; beat -= dt; var T: Array = h.cape.tips
	if T.size() == 2:
		for k in 2:
			if beat <= 0.0: for i in range(27, 1, -1): H[k * 28 + i] = H[k * 28 + i - 1]
			var w := smoothstep(.25, .8, pow_) if on else 0.0; H[k * 28] = Vector4(T[k].x, T[k].y, T[k].z, w); if beat <= 0.0: H[k * 28 + 1] = H[k * 28]
		if beat <= 0.0: beat = .022
	for k in 3: var s: ShaderMaterial = m[k].material_override; s.set_shader_parameter("power", pow_); s.set_shader_parameter("flow", fl); s.set_shader_parameter("drift", drift)
	m[2].material_override.set_shader_parameter("hist", H)
	if on and v > 24.0: Game.shake(.03 * smoothstep(24.0, 44.0, v))

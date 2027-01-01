class_name Drift extends MultiMeshInstance3D
## Leaves and bits of bark that ride on a river near the eye: they show at once which way it runs, and how fast.
const N := 26; var P := []; var sea: Node3D; var t := 0.0
func _init(s: Node3D) -> void:
	sea = s; physics_interpolation_mode = Node.PHYSICS_INTERPOLATION_MODE_OFF; var m := ArrayMesh.new(); var A := []; A.resize(Mesh.ARRAY_MAX); var v := PackedVector3Array(); var nn := PackedVector3Array(); var ix := PackedInt32Array()
	for k in 7: var x := k / 6.0 * 2.0 - 1.0; var w := .42 * sqrt(maxf(0.0, 1.0 - x * x)) * (1.0 - .25 * x); var y := .10 * x * x; v.append_array([Vector3(x, y + .10, -w), Vector3(x, y, 0), Vector3(x, y + .10, w)]); nn.append_array([Vector3(0, .9, .4), Vector3.UP, Vector3(0, .9, -.4)])
	for k in 6: for i in 2: var a := k * 3 + i; ix.append_array([a, a + 3, a + 1, a + 1, a + 3, a + 4])
	A[Mesh.ARRAY_VERTEX] = v; A[Mesh.ARRAY_NORMAL] = nn; A[Mesh.ARRAY_INDEX] = ix; m.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES, A); var s3 := StandardMaterial3D.new(); s3.vertex_color_use_as_albedo = true; s3.cull_mode = BaseMaterial3D.CULL_DISABLED; s3.roughness = .7; s3.emission_enabled = false; m.surface_set_material(0, s3)
	multimesh = MultiMesh.new(); multimesh.transform_format = MultiMesh.TRANSFORM_3D; multimesh.use_colors = true; multimesh.mesh = m; multimesh.instance_count = N; cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF; top_level = true; custom_aabb = AABB(Vector3(-4000, -50, -4000), Vector3(8000, 800, 8000)); visible = false
	for i in N: P.append({"on": false, "p": Vector3.ZERO, "a": randf() * TAU, "s": randf_range(.045, .095), "t": randf() * 9.0}); multimesh.set_instance_color(i, [Color(.62, .34, .10), Color(.74, .50, .12), Color(.36, .42, .14), Color(.34, .20, .11), Color(.66, .20, .10)][i % 5]); multimesh.set_instance_transform(i, Transform3D(Basis.from_scale(Vector3.ONE * .0001), Vector3.ZERO))
func go(dt: float) -> void:
	t += dt; var at := Game.cam.global_position; var any := false; if sea.rush.z < .25: visible = false; return
	for i in N:
		var l: Dictionary = P[i]
		if not l.on or l.p.distance_to(at) > 34.0 or l.t <= 0.0: # a new one, somewhere on the water he can see
			l.on = false; if Engine.get_process_frames() % N != i: continue
			var q: Vector3 = at - Game.cam.global_basis.z * randf_range(4, 22) + Vector3(randf_range(-11, 11), 0, randf_range(-11, 11)); var y := World.water(q.x, q.z); if y < .5 or y - World.h(q.x, q.z) < .25 or absf(y - at.y) > 14.0: continue
			l.p = Vector3(q.x, y, q.z); l.t = randf_range(7, 16); l.g = 0.0; if sea.current(l.p).length() < .3: continue
			l.on = true
		var v: Vector3 = sea.current(l.p); l.p += v * dt; l.t -= dt; l.g = minf(1.0, l.g + dt * 2.0); l.a += dt * (.5 * sin(t * .7 + i) + .3); var w := World.water(l.p.x, l.p.z)
		if v.length() < .2 or w < .5 or w - World.h(l.p.x, l.p.z) < .06: l.t = minf(l.t, .3)
		else: l.p.y = w
		any = true; var s: float = l.s * l.g * smoothstep(0.0, .3, l.t); multimesh.set_instance_transform(i, Transform3D(Basis.from_euler(Vector3(.10 * sin(t * 2.1 + i), l.a, .12 * sin(t * 1.7 + i * 2))).scaled(Vector3.ONE * maxf(s, .0001)), l.p + Vector3(0, .015 + .015 * sin(t * 2.3 + i), 0)))
	visible = any

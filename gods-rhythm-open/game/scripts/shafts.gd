extends Node3D
## Beams of light that stand in the land: thick in the woods, thin over the meadow, great ones far off under the clouds.
var near := MultiMeshInstance3D.new(); var far := MultiMeshInstance3D.new(); var at := Vector2i(999, 999); var at2 := Vector2i(999, 999); var nm: ShaderMaterial
func crowd(m: MultiMeshInstance3D, n: int, f: float) -> void:
	var q := QuadMesh.new(); q.size = Vector2.ONE; var mm := MultiMesh.new(); mm.transform_format = MultiMesh.TRANSFORM_3D; mm.use_custom_data = true; mm.mesh = plane(); mm.instance_count = n; m.multimesh = mm; var t := Kit.sm("shaft"); t.set_shader_parameter("far_", f); t.render_priority = 4; m.material_override = t; m.custom_aabb = AABB(Vector3(-9999, -999, -9999), Vector3(19999, 2999, 19999)); m.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF; m.physics_interpolation_mode = Node.PHYSICS_INTERPOLATION_MODE_OFF; add_child(m)
func plane() -> ArrayMesh:
	var v := PackedVector3Array(); var u := PackedVector2Array(); var ix := PackedInt32Array()
	for j in 7: for i in 2: v.append(Vector3(i, j, 0)); u.append(Vector2(i, j / 6.0))
	for j in 6: var a := j * 2; ix.append_array([a, a + 1, a + 2, a + 1, a + 3, a + 2])
	var A := []; A.resize(Mesh.ARRAY_MAX); A[Mesh.ARRAY_VERTEX] = v; A[Mesh.ARRAY_TEX_UV] = u; A[Mesh.ARRAY_INDEX] = ix; var m := ArrayMesh.new(); m.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES, A); return m
func _ready() -> void: crowd(near, 90 if Game.quality > .4 else 48, 0.0); crowd(far, 14, 1.0)
func h(i: int, j: int, k: int) -> float: return (absi(hash(Vector3i(i, j, k))) % 10007) / 10007.0
func follow(p: Vector3) -> void:
	var c := Vector2i(floori(p.x / 9.0), floori(p.z / 9.0)); if c == at: return
	at = c; var L := []; var trees: Array = Game.main.flora.trees(p, 62.0)
	# a beam falls beside a tree; more where trees stand close
	for t in trees:
		if t[1] == "bush": continue
		var i: int = t[2]; for k in 2: if h(i, k, 1) < .75: L.append([Vector2(t[0].x - p.x, t[0].z - p.z).length_squared(), Vector3(t[0].x + (h(i, k, 2) - .5) * 9.0, 0, t[0].z + (h(i, k, 3) - .5) * 9.0), i * 3 + k])
	for j in range(-6, 7): for i in range(-6, 7): if h(c.x + i, c.y + j, 7) < .10: var q := Vector3((c.x + i + h(c.x + i, c.y + j, 8)) * 9.0, 0, (c.y + j + h(c.x + i, c.y + j, 9)) * 9.0); L.append([Vector2(q.x - p.x, q.z - p.z).length_squared() + 300.0, q, i * 57 + j])
	L.sort_custom(func(a, b): return a[0] < b[0]); var mm := near.multimesh; mm.visible_instance_count = mini(L.size(), mm.instance_count)
	for i in mm.visible_instance_count: mm.set_instance_transform(i, Transform3D(Basis.IDENTITY, L[i][1])); mm.set_instance_custom_data(i, Color(h(L[i][2], 1, 4), h(L[i][2], 2, 5), h(L[i][2], 3, 6), 0))
	var d := Vector2i(floori(p.x / 260.0), floori(p.z / 260.0)); if d == at2: return
	at2 = d; for i in far.multimesh.instance_count: var a := i * 2.39996 + h(d.x, d.y, i); var r := 380.0 + 800.0 * h(d.x, i, d.y); far.multimesh.set_instance_transform(i, Transform3D(Basis.IDENTITY, Vector3((d.x + .5) * 260.0 + cos(a) * r, 0, (d.y + .5) * 260.0 + sin(a) * r))); far.multimesh.set_instance_custom_data(i, Color(h(i, d.x, 1), h(i, d.y, 2), h(i, 3, d.x), 0))

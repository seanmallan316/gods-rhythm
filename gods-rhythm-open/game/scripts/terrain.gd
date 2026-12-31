extends Node3D
## The ground, drawn as a tree of squares that split where the eye is near, and solid only round those who walk on it.
const ROOT := 1536.0; const NEAR := 36.0; const TOP := 7
var mesh: ArrayMesh; var mat: ShaderMaterial; var pool: Array[MeshInstance3D] = []; var used := 0; var cam := Vector3.ZERO; var off: PackedInt32Array = []; var solid := {}; var shape_q: Array[Vector2i] = []; var last := Vector3(1e9, 0, 0); var quality := 1.0
func _ready() -> void:
	var G := 24; var v := PackedVector3Array(); var ix := PackedInt32Array()
	for j in G + 1: for i in G + 1: v.append(Vector3(i / float(G), 0, j / float(G)))
	for j in G: for i in G: var a := j * (G + 1) + i; var q := (i + j) & 1; ix.append_array([a, a + 1, a + G + 1, a + 1, a + G + 2, a + G + 1] if q == 0 else [a, a + 1, a + G + 2, a, a + G + 2, a + G + 1])
	var A := []; A.resize(Mesh.ARRAY_MAX); A[Mesh.ARRAY_VERTEX] = v; A[Mesh.ARRAY_INDEX] = ix; mesh = ArrayMesh.new(); mesh.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES, A)
	mat = ShaderMaterial.new(); mat.shader = load("res://shaders/terrain.gdshader"); mat.set_shader_parameter("surf", load("res://tex/surf_c.webp")); mat.set_shader_parameter("fine", 1.0 if Game.quality > .4 else .0); mat.set_shader_parameter("surf_n", load("res://tex/surf_n.webp"))
	var o := 0; for l in World.LEVELS: off.append(o); o += (128 >> l) * (128 >> l) * 2
func bnd(l: int, i: int, j: int) -> Vector2: var n := 128 >> l; var o := off[l] + (j * n + i) * 2; return Vector2(World.bounds[o], World.bounds[o + 1])
func show_at(c: Vector3) -> void:
	if c.distance_squared_to(last) < 1.0: return
	last = c; cam = c; used = 0
	for j in 4: for i in 4: node(TOP, i, j)
	for k in range(used, pool.size()): pool[k].visible = false
func node(l: int, i: int, j: int) -> void:
	var s := 12.0 * (1 << l); var x := i * s - 3072.0; var z := j * s - 3072.0; var b := bnd(maxi(l - 2, 0), i if l >= 2 else i >> (2 - l), j if l >= 2 else j >> (2 - l)); var r := NEAR * (1 << l) * (.5 if l == 0 else 1.0) if false else NEAR * (1 << l)
	if b.y < -62.0 and l < TOP and cam.y > -20: put(l, x, z, s, b); return
	if l > 0:
		var d := Vector3(cam.x - clampf(cam.x, x, x + s), cam.y - clampf(cam.y, b.x, b.y), cam.z - clampf(cam.z, z, z + s)).length()
		if d < r * .5: 
			for q in 4: node(l - 1, i * 2 + (q & 1), j * 2 + (q >> 1))
			return
	put(l, x, z, s, b)
func put(l: int, x: float, z: float, s: float, b: Vector2) -> void:
	if used >= pool.size(): var m := MeshInstance3D.new(); m.mesh = mesh; m.material_override = mat; m.physics_interpolation_mode = Node.PHYSICS_INTERPOLATION_MODE_OFF; add_child(m); pool.append(m)
	var m := pool[used]; used += 1; m.visible = true; m.transform = Transform3D(Basis.from_scale(Vector3(s, 1, s)), Vector3(x, 0, z)); m.custom_aabb = AABB(Vector3(0, b.x - 2, 0), Vector3(1, b.y - b.x + 4, 1)); m.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_ON if l < 5 else GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
## solid ground in 64 m tiles
func tile(k: Vector2i) -> void:
	if solid.has(k): return
	var b := StaticBody3D.new(); b.collision_layer = 1; b.collision_mask = 0; var c := CollisionShape3D.new(); var sh := HeightMapShape3D.new(); sh.map_width = 65; sh.map_depth = 65; var d := PackedFloat32Array(); d.resize(65 * 65); var i0 := int((k.x * 64.0 + 3072.0) / 2.0); var j0 := int((k.y * 64.0 + 3072.0) / 2.0); var q := 0
	var row := PackedFloat32Array(); row.resize(34 * 34)
	for j in 34: for i in 34: row[j * 34 + i] = World.raw(i0 + i, j0 + j)
	for j in 65:
		var jj := j >> 1; var v := (j & 1) * .5
		for i in 65: var ii := i >> 1; var u := (i & 1) * .5; var o := jj * 34 + ii; d[q] = lerpf(lerpf(row[o], row[o + 1], u), lerpf(row[o + 34], row[o + 35], u), v); q += 1
	sh.map_data = d; c.shape = sh; b.add_child(c); b.position = Vector3(k.x * 64.0 + 32.0, 0, k.y * 64.0 + 32.0); b.set_meta("ground", 1); add_child(b); solid[k] = b
func firm(p: Vector3, now := false) -> void:
	var k := Vector2i(floori(p.x / 64.0), floori(p.z / 64.0)); var made := 0
	for r in 2:
		for j in range(-r, r + 1):
			for i in range(-r, r + 1):
				var q := k + Vector2i(i, j)
				if not solid.has(q): tile(q); made += 1; if made > 1 and not now and r > 0: return
	for q: Vector2i in solid.keys(): if maxi(absi(q.x - k.x), absi(q.y - k.y)) > 3: solid[q].queue_free(); solid.erase(q)

## ground that has moved must be made solid anew
func forget(c: Vector2, r: float) -> void:
	last = Vector3(1e9, 0, 0)
	for q: Vector2i in solid.keys(): if absf(q.x * 64.0 + 32.0 - c.x) < r + 34.0 and absf(q.y * 64.0 + 32.0 - c.y) < r + 34.0: solid[q].queue_free(); solid.erase(q)

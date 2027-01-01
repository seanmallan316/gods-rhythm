extends Node3D
## The carpet of the world: many kinds of small growth and litter that exist only round the eye.
## kind (see the shader), mesh, how many to a cell, cell size, cells each way, likes, likes2, how patchy, how thick, sway, height band
const L := [
	["m", "reef", 13, 16.0, 3, 0.0, 1.0],
	[3, "g_rosette", 88, 16.0, 3, [.9, .8, 0, 0], [.12, .22, .10, 0], .42, .8, .25, [2.0, 900]],
	[4, "g_pebble", 72, 16.0, 4, [.20, .30, .12, .22], [1.0, .45, .8, .7], .40, .8, 0.0, [-3.0, 900]],
	[4, "g_stone", 19, 16.0, 5, [.35, .35, .35, .25], [.25, .10, .9, .8], .46, .7, 0.0, [-6.0, 900]],
	[4, "g_stone", 16, 16.0, 4, [1, 1, 1, 1], [1, 1, 1, 1], .42, .8, 0.0, [-60.0, -1.2]],
	[5, "g_twig", 32, 16.0, 3, [.12, 1.0, 0, .12], [.30, .06, .10, .2], .40, .7, 0.0, [1.4, 900]],
	[5, "g_leaves", 88, 12.0, 3, [.10, 1.0, 0, 0], [.22, .22, 0, 0], .36, .9, 0.0, [2.0, 900]],
	[5, "g_shell", 38, 16.0, 3, [0, 0, 0, 1.0], [0, 0, 0, 0], .42, .7, 0.0, [.15, 5.0]],
	[4, "g_drift", 44, 16.0, 4, [0, 0, 1.0, 0], [0, 0, 0, 0], .45, .8, 0.0, [3.0, 900]],
	[5, "g_thorn", 40, 16.0, 4, [0, 0, 0, 0], [0, 0, 0, 1.0], .42, .8, .1, [2.0, 900]],
	[5, "g_cactus", 5, 20.0, 5, [0, 0, 0, 0], [0, 0, 1.0, 0], .5, .8, 0.0, [6.0, 900]]]
var sets := []; var quality := 1.0; var sward := Sward.new()
func arr(v: PackedVector3Array, n: PackedVector3Array, uv: PackedVector2Array, ix: PackedInt32Array) -> ArrayMesh:
	var A := []; A.resize(Mesh.ARRAY_MAX); A[Mesh.ARRAY_VERTEX] = v; A[Mesh.ARRAY_NORMAL] = n; if uv.size(): A[Mesh.ARRAY_TEX_UV] = uv
	A[Mesh.ARRAY_INDEX] = ix; var m := ArrayMesh.new(); m.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES, A); return m
func blade_mesh(n: int) -> ArrayMesh:
	var v := PackedVector3Array(); var nn := PackedVector3Array(); var ix := PackedInt32Array(); var r := RandomNumberGenerator.new(); r.seed = 4
	for i in n:
		var a := r.randf() * TAU; var o := Vector3(r.randf_range(-.36, .36), 0, r.randf_range(-.36, .36)); var h := r.randf_range(.24, .80); var w := r.randf_range(.014, .027); var s := Vector3(cos(a), 0, sin(a)) * w; var l := Vector3(cos(a + 1.3), 0, sin(a + 1.3)) * h * r.randf_range(.2, .65); var b := v.size()
		v.append_array([o - s, o + s, o + l * .35 + Vector3(0, h * .6, 0) - s * .8, o + l * .35 + Vector3(0, h * .6, 0) + s * .8, o + l + Vector3(0, h, 0)]); for k in 5: nn.append(Vector3.UP)
		ix.append_array([b, b + 1, b + 2, b + 1, b + 3, b + 2, b + 2, b + 3, b + 4])
	return arr(v, nn, PackedVector2Array(), ix)
func cards(n: int, w: float, h: float, u: Rect2) -> ArrayMesh:
	var v := PackedVector3Array(); var nn := PackedVector3Array(); var uv := PackedVector2Array(); var ix := PackedInt32Array()
	for i in n: var a := i * PI / n; var d := Vector3(cos(a), 0, sin(a)) * w * .5; var b := v.size(); v.append_array([-d, d, d + Vector3(0, h, 0), -d + Vector3(0, h, 0)]); uv.append_array([Vector2(u.position.x, u.end.y), u.end, Vector2(u.end.x, u.position.y), u.position]); ix.append_array([b, b + 1, b + 2, b, b + 2, b + 3]); for k in 4: nn.append(Vector3.UP)
	return arr(v, nn, uv, ix)
func setup(q: float) -> void:
	for s in sets: for c in s.cells: c.queue_free()
	sets.clear(); quality = q; if not sward.is_inside_tree(): add_child(sward)
	sward.setup(q); if q <= 0.0: return
	var id := 0
	for e in L:
		id += 1; if q < .4 and (e[0] is String and e[5] == 84.0 or not e[0] is String and e[0] in [5, 6]): continue
		if e[0] is String:
			sets.append(field(e, id, q))
			continue
		var me: Mesh
		match e[1]:
			"blades": me = blade_mesh(9 if q > .8 else 6)
			"tuft": me = cards(2, 1.15, .95, Rect2(.02, .02, .96, .97))
			"flower": me = cards(2, .95, .9, Rect2(.755, .53, .24, .215))
			"reef": me = cards(2, .95, .9, Rect2(.02, .02, .96, .97))
			"fern": me = cards(3, 1.5, 1.2, Rect2(.02, .02, .96, .97))
			_: me = Kit.mesh(e[1])
		var C: float = e[3]; var R: int = e[4] if q > .8 else maxi(2, int(e[4]) - 1); var n := int(e[2] * lerpf(.45, 1.0, q)); var mm := MultiMesh.new(); mm.transform_format = MultiMesh.TRANSFORM_3D; mm.mesh = me; mm.instance_count = n; var r := RandomNumberGenerator.new(); r.seed = id * 7; var k := int(ceil(sqrt(n)))
		for i in n: var g := r.randf_range(.75, 1.35) * (.58 if e[1] == "g_rosette" else 1.0); mm.set_instance_transform(i, Transform3D(Basis(Vector3.UP, r.randf() * TAU).scaled(Vector3(g, g * r.randf_range(.85, 1.15), g)), Vector3((i % k + r.randf()) / k * C, 0, (i / k + r.randf()) / k * C)))
		mm.custom_aabb = AABB(Vector3(-2, -150, -2), Vector3(C + 4, 700, C + 4)); var mt := Kit.sm("carpet");
		var P := {"kind": e[0], "reach": R * C - 1.0, "likes": Vector4(e[5][0], e[5][1], e[5][2], e[5][3]), "likes2": Vector4(e[6][0], e[6][1], e[6][2], e[6][3]), "patchy": e[7], "thick": e[8], "sway": e[9], "band": Vector2(e[10][0], e[10][1]), "seed": id * 3.7, "leaf": load("res://tex/leaves.webp"), "surf": load("res://tex/surf_c.webp"), "steep_ok": .7 if e[1] in ["g_stone", "g_pebble", "reef"] else 0.0}
		for p in P: mt.set_shader_parameter(p, P[p])
		var cells := []; for i in (R * 2 + 1) * (R * 2 + 1): var m := MultiMeshInstance3D.new(); m.multimesh = mm; m.material_override = mt; m.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF; m.physics_interpolation_mode = Node.PHYSICS_INTERPOLATION_MODE_OFF; add_child(m); cells.append(m)
		sets.append({"cells": cells, "C": C, "R": R, "at": Vector2i(9999, 0), "L": e, "band": e[10]})
## grass and flowers: a grid of single cards, k to a side
func field(e: Array, id: int, q: float) -> Dictionary:
	var C: float = e[3]
	var R: int = e[4]
	var k := int(round(e[2] * lerpf(.74, 1.0, q)))
	var n := k * k
	var mm := MultiMesh.new(); mm.transform_format = MultiMesh.TRANSFORM_3D; mm.mesh = cards(3, 1.0, 1.0, Rect2(0, 0, 1, 1)); mm.instance_count = n
	var r := RandomNumberGenerator.new(); r.seed = id * 7
	for i in n: mm.set_instance_transform(i, Transform3D(Basis.IDENTITY, Vector3((i % k + r.randf()) / k * C, 0, (i / k + r.randf()) / k * C)))
	mm.custom_aabb = AABB(Vector3(-2, -150, -2), Vector3(C + 4, 700, C + 4))
	var mt := Kit.sm("meadow"); mt.set_shader_parameter("leaf", load("res://tex/leaves.webp")); mt.set_shader_parameter("reach", R * C - 1.0); mt.set_shader_parameter("inner", e[5]); mt.set_shader_parameter("size", e[6] * lerpf(1.18, 1.0, q)); mt.set_shader_parameter("seed", id * 3.7); mt.set_shader_parameter("kind", {"fern": 1, "reef": 2}.get(e[1], 0))
	var cells := []
	for i in (R * 2 + 1) * (R * 2 + 1): var m := MultiMeshInstance3D.new(); m.multimesh = mm; m.material_override = mt; m.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF; m.physics_interpolation_mode = Node.PHYSICS_INTERPOLATION_MODE_OFF; add_child(m); cells.append(m)
	return {"cells": cells, "C": C, "R": R, "at": Vector2i(9999, 0), "L": e, "band": [-42.0, -1.0] if e[1] == "reef" else [1.6, 900.0]}
## does this land want this kind at all? spares the empty ones
func wants(e: Array, x: float, z: float) -> bool:
	var g := World.ground.get_pixel(clampi(int((x + 3072.0) * .25), 0, 1535), clampi(int((z + 3072.0) * .25), 0, 1535)) if World.ground.get_width() == 1536 else Color(0, .5, .5, .5); if e[1] == "g_drift": return g.b > .15
	if e[1] == "reef": return true
	if e[1] in ["meadow", "wide"]: return g.b < .8
	if e[1] == "g_shell": return g.a > .2
	if e[1] in ["g_thorn", "g_cactus"]: var q: Color = World.ground2.get_pixel(clampi(int((x + 3072.0) * .25), 0, 1535), clampi(int((z + 3072.0) * .25), 0, 1535)); return (q.g if e[1] == "g_thorn" else q.r) > .15
	if e[1] in ["fern", "g_leaves", "g_twig", "g_broad"]: return g.g > .1 or g.b < .5
	return true
func follow(p: Vector3, all := false) -> void:
	sward.follow(p, all)
	for s in sets:
		var C: float = s.C; var R: int = s.R; var c := Vector2i(floori(p.x / C), floori(p.z / C)); if c == s.at: continue
		s.at = c; var i := 0
		for y in range(-R, R + 1):
			for x in range(-R, R + 1):
				var m: MultiMeshInstance3D = s.cells[i]; i += 1; if Vector2(x, y).length() > R + .5: m.visible = false; continue
				var o := Vector3((c.x + x) * C, 0, (c.y + y) * C); var g := World.h(o.x + C * .5, o.z + C * .5); m.position = o; m.visible = g > float(s.band[0]) - 5.0 and g < float(s.band[1]) + 5.0 and wants(s.L, o.x + C * .5, o.z + C * .5); m.custom_aabb = AABB(Vector3(-2, g - 16, -2), Vector3(C + 4, 34, C + 4))

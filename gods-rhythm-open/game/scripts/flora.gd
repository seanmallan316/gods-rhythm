extends Node3D
## Forests, rocks and reefs: rows of numbers turned into crowds that thin out with distance.
const B := 128.0; const RANGES := {"oak0": [70, 200, 1500], "oak1": [70, 200, 1500], "oak2": [70, 200, 1500], "pine0": [70, 210, 1500], "pine1": [70, 210, 1500], "snowpine0": [60, 190, 1500], "snowpine1": [60, 190, 1500], "palm": [70, 220, 1200], "dead": [260], "bush": [45, 170], "fern": [70], "rock0": [50, 210], "rock1": [90, 700], "cliff": [150, 1300], "crystal": [260], "shroom": [90], "log": [130], "coral": [80], "kelp": [80]}
const TRUNK := {"oak0": [.42, 7.5], "oak1": [.42, 9.0], "oak2": [.42, 6.8], "pine0": [.36, 9.0], "pine1": [.36, 12.0], "snowpine0": [.36, 9.0], "snowpine1": [.36, 12.0], "palm": [.3, 7.0], "dead": [.35, 5.0]}
var data: PackedFloat32Array; var head: Dictionary; var kits := {}; var cells := {}; var want: Array = []; var live := {}; var bodies := {}; var at := Vector2i(999, 999); var solid_m: ShaderMaterial; var leaf_m: ShaderMaterial; var rock_m: ShaderMaterial; var sub_m: ShaderMaterial; var far := 1.0; var gone := {}
func _ready() -> void:
	var f := FileAccess.open("res://world/scatter.bin", FileAccess.READ); var n := f.get_32(); head = JSON.parse_string(f.get_buffer(n).get_string_from_utf8()); data = f.get_buffer(f.get_length() - 4 - n).to_float32_array(); leaf_m = Kit.leaf; solid_m = Kit.solid_i; rock_m = Kit.rock; sub_m = Kit.leaf_sub
	for k in head: 
		for c in head[k].ch: 
			var q: int = int(c[0]); if not cells.has(q): cells[q] = []
			cells[q].append([k, int(c[1]) + int(head[k].at), int(c[2])])
func follow(p: Vector3, all := false) -> void:
	var c := Vector2i(floori((p.x + 3072.0) / B), floori((p.z + 3072.0) / B))
	if c != at:
		at = c; want.clear(); var R := int(1500.0 * far / B) + 1
		for j in range(-R, R + 1): for i in range(-R, R + 1): var x := c.x + i; var y := c.y + j; if x >= 0 and y >= 0 and x < 48 and y < 48 and i * i + j * j <= R * R and cells.has(y * 48 + x) and not live.has(y * 48 + x): want.append([i * i + j * j, y * 48 + x])
		want.sort_custom(func(a, b): return a[0] < b[0])
		for k: int in live.keys(): var d := Vector2(k % 48 - c.x, k / 48 - c.y); if d.length() > R + 2: live[k].queue_free(); live.erase(k)
		for k: int in bodies.keys(): var d := Vector2(k % 48 - c.x, k / 48 - c.y); if maxf(absf(d.x), absf(d.y)) > 1.5: PhysicsServer3D.free_rid(bodies[k][0]); bodies.erase(k)
	for t in (want.size() if all else 2): if want: grow(want.pop_front()[1])
	for j in range(-1, 2):
		for i in range(-1, 2):
			var k := (c.y + j) * 48 + c.x + i; var m := Vector2((c.x + i + .5) * B - 3072.0 - p.x, (c.y + j + .5) * B - 3072.0 - p.z)
			if cells.has(k) and not bodies.has(k) and maxf(absf(m.x), absf(m.y)) < B * .5 + 34.0: firm(k)
func grow(k: int) -> void:
	if live.has(k): return
	var root := Node3D.new(); root.position = Vector3((k % 48 + .5) * B - 3072.0, 0, (k / 48 + .5) * B - 3072.0); live[k] = root
	for e in cells[k]:
		var kind: String = e[0]; var n: int = e[2]; var R: Array = RANGES[kind]; var buf := PackedFloat32Array(); buf.resize(n * 16); var lo := 1e9; var hi := -1e9; var o := 0; var s: int = e[1] * 8
		for i in n:
			var y := data[s + 1]; var a := data[s + 3]; var g := data[s + 4]; var cs := cos(a) * g; var sn := sin(a) * g; if gone.has(e[1] + i): g = 0.001; cs = .001; sn = 0.0
			buf[o] = cs; buf[o + 2] = sn; buf[o + 3] = data[s] - root.position.x; buf[o + 5] = g; buf[o + 7] = y; buf[o + 8] = -sn; buf[o + 10] = cs; buf[o + 11] = data[s + 2] - root.position.z; buf[o + 12] = data[s + 5]; buf[o + 13] = data[s + 6]; buf[o + 14] = data[s + 7]; buf[o + 15] = 1.0; lo = minf(lo, y); hi = maxf(hi, y); o += 16; s += 8
		for l in R.size():
			var mm := MultiMesh.new(); mm.transform_format = MultiMesh.TRANSFORM_3D; mm.use_colors = true; mm.mesh = Kit.mesh("%s_%d" % [kind, l]); mm.instance_count = n; mm.buffer = buf; mm.custom_aabb = AABB(Vector3(-B * .5 - 6, lo - 5, -B * .5 - 6), Vector3(B + 12, hi - lo + 26, B + 12)); var m := MultiMeshInstance3D.new(); m.multimesh = mm; m.set_meta("e", e[1])
			var big := B * .5; m.visibility_range_begin = 0.0 if l == 0 else float(R[l - 1]) * far + big * .4; m.visibility_range_end = float(R[l]) * far + big * .4; m.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_ON if l == 0 or (l == 1 and R.size() == 3) else GeometryInstance3D.SHADOW_CASTING_SETTING_OFF; if kind in ["fern", "coral", "kelp"]: m.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
			root.add_child(m)
	add_child(root)
func firm(k: int) -> void:
	var b := PhysicsServer3D.body_create(); PhysicsServer3D.body_set_mode(b, PhysicsServer3D.BODY_MODE_STATIC); PhysicsServer3D.body_set_space(b, get_world_3d().space); PhysicsServer3D.body_set_collision_layer(b, 2); PhysicsServer3D.body_set_collision_mask(b, 0); var ks := []; var list := []; PhysicsServer3D.body_attach_object_instance_id(b, get_instance_id())
	for e in cells[k]:
		var kind: String = e[0]; if not (TRUNK.has(kind) or kind in ["rock0", "rock1", "cliff", "crystal", "log"]): continue
		for i in e[2]:
			var s: int = (e[1] + i) * 8; var g := data[s + 4]; var p := Vector3(data[s], data[s + 1], data[s + 2]); if p.y < -12.0 or gone.has(e[1] + i): continue
			var sh: Shape3D; var t := Transform3D(Basis(Vector3.UP, data[s + 3]), p)
			if TRUNK.has(kind): sh = CylinderShape3D.new(); sh.radius = TRUNK[kind][0] * g; sh.height = TRUNK[kind][1] * g; t.origin.y += sh.height * .5 - .3
			elif kind == "log": sh = CapsuleShape3D.new(); sh.radius = .36 * g; sh.height = 3.4 * g; t = t * Transform3D(Basis(Vector3.FORWARD, PI / 2), Vector3(0, .3 * g, 0))
			else:
				if g < .8 and kind == "rock0": continue
				sh = Kit.hull(kind); t = t.scaled_local(Vector3(g, g, g))
			ks.append(sh); PhysicsServer3D.body_add_shape(b, sh.get_rid(), t); list.append(e[1] + i)
	bodies[k] = [b, ks, list]
## the trees near a spot: position, kind, row
func trees(p: Vector3, r: float) -> Array:
	var o := []; var c := Vector2i(floori((p.x + 3072.0) / B), floori((p.z + 3072.0) / B))
	for j in range(-1, 2):
		for i in range(-1, 2):
			for e in cells.get((c.y + j) * 48 + c.x + i, []): if TRUNK.has(e[0]) or e[0] == "bush": for q in e[2]: var s: int = (e[1] + q) * 8; var v := Vector3(data[s], data[s + 1], data[s + 2]); if Vector2(v.x - p.x, v.z - p.z).length() < r and absf(v.y - p.y) < 14.0 and not gone.has(e[1] + q): o.append([v, e[0], e[1] + q, data[s + 4], Color(data[s + 5], data[s + 6], data[s + 7])])
	return o

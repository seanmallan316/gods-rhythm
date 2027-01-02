extends Node3D
## Forests, rocks and reefs: rows of numbers turned into crowds that thin out with distance.
const B := 128.0; const RANGES := {"oak0": [62, 170, 1500], "oak1": [62, 170, 1500], "oak2": [62, 170, 1500], "oak3": [62, 170, 1500], "oak4": [62, 170, 1500], "oak5": [62, 170, 1500], "pine0": [150, 1500], "pine1": [150, 1500], "pine2": [150, 1500], "snowpine0": [120, 1500], "snowpine1": [120, 1500], "snowpine2": [120, 1500], "palm0": [1200], "palm1": [1200], "dead": [260], "bush0": [42, 110, 300], "bush1": [42, 110, 300], "bush2": [42, 110, 300], "fern": [60], "rock0": [48, 210], "rock1": [60, 320], "rock2": [260], "rock3": [500], "cliff": [120, 1300], "crystal": [260], "shroom": [90], "log": [130], "coral": [80], "kelp": [80]}
const LODN := {"rock0": [9, 0], "rock1": [9, 0], "cliff": [9, 0], "pine0": [0, 2], "pine1": [0, 2], "pine2": [0, 2], "snowpine0": [0, 2], "snowpine1": [0, 2], "snowpine2": [0, 2]}
const MANY := {"oak": 6, "pine": 3, "snowpine": 3, "palm": 2, "bush": 3}
## which leaves a land wears: fresh, oak, deep, sage, gold, rust, rose, violet, snow, berry are 1 0 2 3 4 5 6 7 8 9
const WEAR := {"Hearthhaven": [6, 0, 1, 4, 0, 7, 6], "The Singing Meadow": [0, 1, 4, 0, 6, 1, 5], "The Whispering Woods": [2, 0, 3, 2, 4, 0], "Amber Vale": [4, 5, 4, 1, 5, 9], "Palm Reach": [1, 0, 3], "The High Table": [3, 0, 7, 1], "Frostcrown": [3, 8, 2], "Frostvil": [8, 3], "The Cold Pass": [3, 8], "Saltwick": [1, 0, 3], "Mirror Lake": [0, 3, 1, 6], "The Old Ruins": [0, 3, 4], "Shrine Isle": [7, 1, 3, 6, 1], "The Hush Fortress": [7, 2], "The Silent Organ": [7, 2], "The Echo Canyons": [5, 4, 3]}
## how thick a trunk is, how high one can stand in its crown, and where it leans to (measured on the models themselves)
const TRUNK := {"oak0": [.36, 5.35], "oak1": [.4, 5.15], "oak2": [.32, 4.15], "oak3": [.42, 6.25], "oak4": [.38, 5.15], "oak5": [.5, 8.85], "pine0": [.32, 6.7], "pine1": [.36, 8.6], "pine2": [.28, 6.9], "snowpine0": [.32, 6.7], "snowpine1": [.36, 8.6], "snowpine2": [.28, 6.9], "palm0": [.27, 4.12, Vector3(0, -.3, 0), Vector3(-.2, 2.0, -.32), Vector3(-.70, 4.0, -1.30)], "palm1": [.30, 5.62, Vector3(0, -.3, 0), Vector3(.22, 3.0, .50), Vector3(.80, 5.5, 1.55)], "dead": [.35, 4.7]}
func trunk(kind: String, g: float) -> Array:
	var T: Array = TRUNK[kind]; var P: Array = T.slice(2) if T.size() > 2 else [Vector3(0, -.3, 0), Vector3(0, T[1], 0)]; var o := []
	for i in P.size() - 1:
		var a: Vector3 = P[i] * g; var b: Vector3 = P[i + 1] * g; var c := CylinderShape3D.new(); c.radius = T[0] * g; c.height = a.distance_to(b); var y := (b - a).normalized(); var x := y.cross(Vector3.BACK).normalized(); o.append([c, Transform3D(Basis(x, y, x.cross(y)), (a + b) * .5)])
	if not kind.begins_with("dead"): # the nest in the crown where he can stand
		var e: Vector3 = P[-1] * g; var n := CylinderShape3D.new(); n.radius = maxf(.55, T[0] * g + .15); n.height = .3; o.append([n, Transform3D(Basis.IDENTITY, Vector3(e.x, T[1] * g - .15, e.z))])
	return o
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
	var land := World.region(World.on(root.position.x, root.position.z))
	var wear: Array = WEAR.get(land, [0, 1, 4])
	var farb := {}
	for e in cells[k]:
		var kinds := {}
		for i in e[2]:
			var v := vk(e[0], e[1] + i)
			if not kinds.has(v): kinds[v] = []
			kinds[v].append(e[1] + i)
		for kind: String in kinds:
			var L: Array = kinds[kind]
			var n := L.size()
			var R: Array = RANGES[kind]
			var tree: bool = kind.begins_with("oak") or kind.begins_with("bush") or kind.begins_with("palm") or "pine" in kind
			var buf := PackedFloat32Array(); buf.resize(n * 16)
			var lo := 1e9
			var hi := -1e9
			var o := 0
			for q: int in L:
				var s := q * 8
				var y := data[s + 1]
				var a := data[s + 3]
				var g := data[s + 4]
				if kind in ["kelp", "coral"]: g = minf(g, (-y - .5) / (1.6 if kind == "kelp" else 1.3)); if g < .35: g = .001 # never out of the water
				var cs := cos(a) * g
				var sn := sin(a) * g
				if gone.has(q): g = .001; cs = .001; sn = 0.0
				buf[o] = cs; buf[o + 2] = sn; buf[o + 3] = data[s] - root.position.x; buf[o + 5] = g; buf[o + 7] = y; buf[o + 8] = -sn; buf[o + 10] = cs; buf[o + 11] = data[s + 2] - root.position.z
				if tree:
					var h := hash(Vector2i(int(data[s] / 24.0), int(data[s + 2] / 24.0)))
					if q % 3 == 0: h = hash(q)
					var p: int = wear[absi(h) % wear.size()]
					if kind.begins_with("bush") and q % 5 == 0: p = 9
					buf[o + 12] = (p + .5) / 16.0; buf[o + 13] = fposmod(q * .618, 1.0); buf[o + 15] = 1.0
				else: buf[o + 12] = minf(data[s + 5] * 1.45, 1.2); buf[o + 13] = minf(data[s + 6] * 1.45, 1.2); buf[o + 14] = minf(data[s + 7] * 1.45, 1.2); buf[o + 15] = 1.0
				lo = minf(lo, y); hi = maxf(hi, y); o += 16
			var fam := kind.rstrip("0123456789")
			var wide: bool = tree and R.size() > 1 and R[-1] >= 1500
			if wide: # far away one shape stands for all of its family
				if not farb.has(fam): farb[fam] = [PackedFloat32Array(), 1e9, -1e9, float(R[-2]), kind, 0]
				var fb: Array = farb[fam]
				var fbuf: PackedFloat32Array = fb[0]
				fbuf.append_array(buf); fb[0] = fbuf; fb[1] = minf(fb[1], lo); fb[2] = maxf(fb[2], hi); fb[5] += n
			for l in (R.size() - 1 if wide else R.size()):
				var mm := MultiMesh.new(); mm.transform_format = MultiMesh.TRANSFORM_3D
				if tree: mm.use_custom_data = true
				else: mm.use_colors = true
				var ln: int = LODN.get(kind, [0, 1, 2])[l]
				mm.mesh = Kit.M.get("%s_%d" % [kind, ln], Kit.M.get(kind)); mm.instance_count = n; mm.buffer = buf; mm.custom_aabb = AABB(Vector3(-B * .5 - 6, lo - 5, -B * .5 - 6), Vector3(B + 12, hi - lo + 26, B + 12))
				var m := MultiMeshInstance3D.new(); m.multimesh = mm; m.set_meta("e", e[1])
				var big := B * .5
				m.visibility_range_begin = 0.0 if l == 0 else float(R[l - 1]) * far + big * .4; m.visibility_range_end = float(R[l]) * far + big * .4
				m.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_ON if l == 0 or (l == 1 and R.size() == 3) else GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
				if kind in ["fern", "coral", "kelp"]: m.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
				root.add_child(m)
	for fam: String in farb:
		var fb: Array = farb[fam]
		var mm := MultiMesh.new(); mm.transform_format = MultiMesh.TRANSFORM_3D; mm.use_custom_data = true; mm.mesh = Kit.M["%s_2" % fb[4]]; mm.instance_count = fb[5]; mm.buffer = fb[0]; mm.custom_aabb = AABB(Vector3(-B * .5 - 6, fb[1] - 5, -B * .5 - 6), Vector3(B + 12, fb[2] - fb[1] + 26, B + 12))
		var m := MultiMeshInstance3D.new(); m.multimesh = mm; m.visibility_range_begin = fb[3] * far + B * .2; m.visibility_range_end = 1500.0 * far + B * .2; m.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF; root.add_child(m)
	add_child(root)
## nothing wild grows where something was built
func make_room(spots: Array) -> void:
	for q: Vector3 in spots: # x, z, how wide
		var c := Vector2i(floori((q.x + 3072.0) / B), floori((q.y + 3072.0) / B))
		for j in range(-1, 2):
			for i in range(-1, 2):
				for e in cells.get((c.y + j) * 48 + c.x + i, []):
					for n in e[2]: var s: int = (e[1] + n) * 8; if Vector2(data[s] - q.x, data[s + 2] - q.y).length() < q.z + data[s + 4] * (2.6 if e[0] == "cliff" else .5): gone[e[1] + n] = 1
## which of its shapes a plant has
func vk(k: String, i: int) -> String:
	var f := k.rstrip("0123456789")
	return "%s%d" % [f, absi(hash(i)) % (int(MANY[f]) if Game.quality > .6 else mini(int(MANY[f]), 3 if f == "oak" else 2))] if MANY.has(f) else k
func firm(k: int) -> void:
	var b := PhysicsServer3D.body_create(); PhysicsServer3D.body_set_mode(b, PhysicsServer3D.BODY_MODE_STATIC); PhysicsServer3D.body_set_space(b, get_world_3d().space); PhysicsServer3D.body_set_collision_layer(b, 2); PhysicsServer3D.body_set_collision_mask(b, 0); var ks := []; var list := []; PhysicsServer3D.body_attach_object_instance_id(b, get_instance_id())
	for e in cells[k]:
		if not (TRUNK.has(vk(e[0], 0)) or e[0] in ["rock0", "rock1", "cliff", "crystal", "log", "shroom"]): continue
		for i in e[2]:
			var kind := vk(e[0], e[1] + i)
			var s: int = (e[1] + i) * 8; var g := data[s + 4]; var p := Vector3(data[s], data[s + 1], data[s + 2]); if p.y < -12.0 or gone.has(e[1] + i): continue
			var sh: Shape3D; var t := Transform3D(Basis(Vector3.UP, data[s + 3]), p)
			if TRUNK.has(kind):
				for q in trunk(kind, g): ks.append(q[0]); PhysicsServer3D.body_add_shape(b, q[0].get_rid(), t * q[1]); list.append(e[1] + i)
				continue
			if kind == "shroom": sh = CapsuleShape3D.new(); sh.radius = .22 * g; sh.height = 1.0 * g; t.origin.y += .5 * g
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
			for e in cells.get((c.y + j) * 48 + c.x + i, []): if TRUNK.has(vk(e[0], 0)) or e[0] == "bush": for q in e[2]: var s: int = (e[1] + q) * 8; var v := Vector3(data[s], data[s + 1], data[s + 2]); if Vector2(v.x - p.x, v.z - p.z).length() < r and absf(v.y - p.y) < 14.0 and not gone.has(e[1] + q): o.append([v, e[0], e[1] + q, data[s + 4], tone(e[0], e[1] + q)])
	return o
## the colour of its leaves, by the same rule that dyes it in grow()
func tone(kind: String, q: int) -> Color:
	var s := q * 8; if not (kind.begins_with("oak") or kind.begins_with("bush")): return Color(data[s + 5], data[s + 6], data[s + 7])
	var B0 := Vector2((floorf((data[s] + 3072.0) / B) + .5) * B - 3072.0, (floorf((data[s + 2] + 3072.0) / B) + .5) * B - 3072.0); var W: Array = WEAR.get(World.region(World.on(B0.x, B0.y)), [0, 1, 4]); var h := hash(q) if q % 3 == 0 else hash(Vector2i(int(data[s] / 24.0), int(data[s + 2] / 24.0)))
	return Game.main.places.LEAF[9 if kind.begins_with("bush") and q % 5 == 0 else W[absi(h) % W.size()]]

## one tree less
func fell(i: int) -> void: gone[i] = 2; anew(Vector2(data[i * 8], data[i * 8 + 2]))
var stale := {}
func anew(c: Vector2) -> void: stale[int(floori((c.y + 3072.0) / B) * 48 + floori((c.x + 3072.0) / B))] = 1
func _process(_dt: float) -> void: # one patch of forest at a time, so that nothing stutters
	for k in stale:
		stale.erase(k); if live.has(k): live[k].queue_free(); live.erase(k); grow(k)
		if bodies.has(k): PhysicsServer3D.free_rid(bodies[k][0]); bodies.erase(k)
		return
var stood := {}
## the land under the plants has moved: they move along, and what stood in the cleft is gone
func reland(c: Vector2, r: float, back := false) -> void:
	var o := Vector2i(floori((c.x + 3072.0) / B), floori((c.y + 3072.0) / B))
	for j in range(-1, 2):
		for i in range(-1, 2):
				var k := (o.y + j) * 48 + o.x + i; var hit := false
				for e in cells.get(k, []):
					for n in e[2]:
							var s: int = (e[1] + n) * 8; if absf(data[s] - c.x) > r or absf(data[s + 2] - c.y) > r: continue
							var id: int = e[1] + n; if not stood.has(id): stood[id] = data[s + 1]
							hit = true; var y := World.h(data[s], data[s + 2]); if back: data[s + 1] = stood[id]; if gone.get(id, 0) == 3: gone.erase(id)
							if back: continue
							if y < stood[id] - .9 and not gone.has(id): gone[id] = 3
							data[s + 1] = stood[id] + (y - stood[id])
				if hit: stale[k] = 1

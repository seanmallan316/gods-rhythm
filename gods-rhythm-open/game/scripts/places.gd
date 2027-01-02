extends Node3D
## Every village, ruin, camp, shrine and treasure: what stands where.
var solids := {}; var chests := []; var shrines := []; var camps := []; var near := {}; var drops := []; var sails := []; var lamps := []; var fires := []; var r := RandomNumberGenerator.new(); var batch := {}; var mills: Node3D
const SH := {"Hearthhaven": [-196, 1300], "The Singing Stone": [-168, 846], "Mirror Lake": [300, 540], "Amber Vale": [930, 700], "Saltwick": [1290, 1030], "Palm Reach": [1050, 1440], "The Whispering Woods": [-1040, 330], "The Old Ruins": [-790, 1050], "The High Table": [-150, -120], "The Echo Canyons": [1490, -360], "The Cold Pass": [100, -690], "Frostvil": [-280, -1240], "The Crown": [150, -1790], "Shrine Isle": [2240, 1230], "The Hush Fortress": [-2290, -400], "The Drowned Choir": [-2140, 1540], "The Silent Organ": [2280, -1700], "Palm Islet": [1720, 2030], "The Far Spire": [-1240, 2290], "Gull Rock": [-1480, -2130]}
func _ready() -> void: r.seed = 11; build(); flush()
## most things are drawn in crowds; big ones are solid
const FOOT := {"cistatue": 1.8, "citower": 24.0, "mill": 2.7, "shrine": 3.5, "cideadtree": 1.6, "cideadfar": 1.6}
func lowest(x: float, z: float, r_: float) -> float:
	var lo := INF; for i in 12: lo = minf(lo, World.h(x + sin(i * TAU / 12) * r_, z + cos(i * TAU / 12) * r_))
	return lo
func put(n: String, x: float, z: float, ry := 0.0, s := 1.0, solid := true, dy := 0.0, y := INF, pal := -1) -> Vector3:
	if n == "tent": var q := gentle(x, z, 2.2, 8.0); x = q.x; z = q.y; var e := spread(x, z, 2.2); dy = minf(dy, lowest(x, z, 2.8) - World.h(x, z)); if e > 2.4: return World.on(x, z)   # nobody pitches a tent on a cliff
	if n in ["pumpkins", "campfire", "crates", "bush0_0", "bush2_0", "potplant", "ringstone"] and y == INF: dy -= spread(x, z, .9) * .42
	if y == INF and FOOT.has(n): dy = minf(dy, lowest(x, z, FOOT[n] * s) - .05 - World.h(x, z) - Kit.mesh(n).get_aabb().position.y * s) # what is broad stands on the lowest ground under it
	if n == "icespire": dy -= spread(x, z, 2.7) * .5 + .3
	var p := World.on(x, z, dy) if y == INF else Vector3(x, y, z); var t := Transform3D(Basis(Vector3.UP, ry).scaled(Vector3.ONE * s), p); return lay(n, t, solid, pal)
func lay(n: String, t: Transform3D, solid := true, pal := -1) -> Vector3:
	var p := t.origin; var x := p.x; var z := p.z; var ry := t.basis.get_euler().y; var ck_ := 56.0 if Kit.SC.has(n) else 160.0; var k := Vector2i(floori(x / ck_), floori(z / ck_)); var key := [n, k]; if not batch.has(key): batch[key] = []
	if Shot.has("play"): placed.append([n, t])
	if Kit.M.has(n + "_g"):
		var kg := [n + "_g", Vector2i(floori(x / 56.0), floori(z / 56.0))]; if not batch.has(kg): batch[kg] = []
		batch[kg].append(t)
		for v in flames().get(n, []): torches.append(t * Vector3(v[0], v[1], v[2])); lamps.append(torches[-1] + t.basis.z.normalized() * .0 + Vector3(0, .25, 0))
	batch[key].append(t); if pal >= 0: pals[p] = pal
	if Kit.R.has(n): var ck := Vector2i(floori(x / 48.0), floori(z / 48.0)); if not walls.has(ck): walls[ck] = []
	if Kit.R.has(n): walls[Vector2i(floori(x / 48.0), floori(z / 48.0))].append([n, t])
	if WD.has(n): last_t = t
	if solid:
		var q := Vector2i(floori(x / 64.0), floori(z / 64.0)); if not solids.has(q): solids[q] = []
		solids[q].append([n, t])
	if n == "lamp": lamps.append(p + t.basis * (Vector3(1.1, 1.75, 0) if Kit.SC.has("lamp") else Vector3(.52, 2.08, 0)))
	return p
var walls := {}; var clad := {}
## walls near by get their stones; one a frame, so that nothing stutters
func stones(p: Vector3) -> void:
	var k := Vector2i(floori(p.x / 48.0), floori(p.z / 48.0)); var made := false
	for j in range(-2, 3):
		for i in range(-2, 3):
			for e in walls.get(k + Vector2i(i, j), []):
				var id: String = "%s|%d|%d|%d" % [e[0], roundi(e[1].origin.x * 10), roundi(e[1].origin.y * 10), roundi(e[1].origin.z * 10)]; var far: float = Vector2(e[1].origin.x - p.x, e[1].origin.z - p.z).length() - Kit.mesh(e[0]).get_aabb().size.length() * .6
				if far < 48.0 and not clad.has(id) and not made: made = true; var n := Node3D.new(); add_child(n); n.transform = e[1]; Kit.clad(n, e[0]); clad[id] = n; n.set_meta("w", e)
	for id in clad.keys(): var n: Node3D = clad[id]; if Vector2(n.position.x - p.x, n.position.z - p.z).length() > 110.0 + Kit.mesh(n.get_meta("w")[0]).get_aabb().size.length() * .6: n.queue_free(); clad.erase(id)
	for id in clad: clad[id].visible = not away.has(id)
var away := {}; var torches: Array[Vector3] = []; static var fl_ := {}
static func flames() -> Dictionary:
	if fl_.is_empty(): fl_ = JSON.parse_string(FileAccess.get_file_as_string("res://things/torches.json"))
	return fl_
## every torch on a wall burns: three tongues of fire, one behind the other
func kindle() -> void:
	var C := {}; for p in torches: var k := Vector2i(floori(p.x / 64.0), floori(p.z / 64.0)); if not C.has(k): C[k] = []
	for p in torches: C[Vector2i(floori(p.x / 64.0), floori(p.z / 64.0))].append(p)
	var q := QuadMesh.new(); q.size = Vector2.ONE; var mt := Kit.sm("flame")
	for k in C:
		var c: Vector3 = C[k][0]; var mm := MultiMesh.new(); mm.transform_format = MultiMesh.TRANSFORM_3D; mm.use_custom_data = true; mm.mesh = q; mm.instance_count = C[k].size() * 3
		for i in mm.instance_count: var s: float = [.62, .46, .34][i % 3]; mm.set_instance_transform(i, Transform3D(Basis.from_scale(Vector3.ONE * s), C[k][i / 3] - c + Vector3([0.0, .03, -.03][i % 3], -.03, [.0, .02, -.02][i % 3]))); mm.set_instance_custom_data(i, Color(fposmod(i * .381 + k.x * .17, 1.0), 1.0, [.62, .56, .60][i % 3], 1))
		var m := MultiMeshInstance3D.new(); m.multimesh = mm; m.position = c; m.material_override = mt; m.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF; m.visibility_range_end = 110.0; m.custom_aabb = AABB(Vector3(-70, -40, -70), Vector3(140, 90, 140)); m.physics_interpolation_mode = Node.PHYSICS_INTERPOLATION_MODE_OFF; add_child(m)
	torches.clear()
var pals := {}; var placed := []
const SLIM := ["stall0", "stall2", "lamp", "flags", "flagpole", "wash", "nets", "sign", "banner", "totem", "fence"]
func flush() -> void:
	for key in batch:
		var L: Array = batch[key]; var mm := MultiMesh.new(); mm.transform_format = MultiMesh.TRANSFORM_3D; mm.use_custom_data = true; mm.mesh = Kit.mesh(key[0]); mm.instance_count = L.size(); var fit := str(key[0]).ends_with("_g"); var ce := 56.0 if fit or Kit.SC.has(key[0]) else 160.0; var c := Vector3((key[1].x + .5) * ce, L[0].origin.y, (key[1].y + .5) * ce); for i in L.size(): mm.set_instance_transform(i, Transform3D(L[i].basis, L[i].origin - c)); spots["%s|%d|%d" % [key[0], roundi(L[i].origin.x * 10), roundi(L[i].origin.z * 10)]] = [mm, i, Transform3D(L[i].basis, L[i].origin - c), L[i], key[0]]; if str(key[0]).begins_with("oak"): trees_.append("%s|%d|%d" % [key[0], roundi(L[i].origin.x * 10), roundi(L[i].origin.z * 10)])
		for i in L.size(): mm.set_instance_custom_data(i, Color((float(pals.get(L[i].origin, 0)) + .5) / 16.0, fposmod(i * .618, 1.0), 0, 1))
		var m := MultiMeshInstance3D.new(); m.multimesh = mm; m.position = c; var big: float = Kit.mesh(key[0]).get_aabb().size.length(); m.visibility_range_end = clampf(big * 95.0, 130.0, 6000.0); m.physics_interpolation_mode = Node.PHYSICS_INTERPOLATION_MODE_OFF; if fit: m.visibility_range_end = (105.0 if big < 25.0 else 190.0) * lerpf(.45, 1.0, Game.quality); m.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
		if big < 1.6: m.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
		if Kit.SC.has(key[0]): pass
		elif key[0] in SLIM or Game.quality > .4 and str(key[0]).trim_suffix("_g").rstrip("0123456789") in ["home", "amberh", "sea", "frost"]: m.material_override = Kit.slim
		add_child(m)
	batch.clear(); kindle()
func firm(p: Vector3) -> void:
	var k := Vector2i(floori(p.x / 64.0), floori(p.z / 64.0))
	for j in range(-1, 2):
		for i in range(-1, 2):
			var q := k + Vector2i(i, j); if near.has(q) or not solids.has(q): continue
			var b := StaticBody3D.new(); b.collision_layer = 8; b.collision_mask = 0
			for t in trunks: if floori(t[0].x / 64.0) == q.x and floori(t[0].z / 64.0) == q.y: var c := CollisionShape3D.new(); var y := CylinderShape3D.new(); y.radius = t[1]; y.height = 6.0; c.shape = y; c.position = t[0] + Vector3(0, 2.6, 0); b.add_child(c)
			for e in solids[q]: var c := CollisionShape3D.new(); c.shape = Kit.tri(e[0]); c.transform = e[1]; b.add_child(c)
			add_child(b); near[q] = b
	for q: Vector2i in near.keys(): if maxi(absi(q.x - k.x), absi(q.y - k.y)) > 3: near[q].queue_free(); near.erase(q)
func things(c: Vector2, rad: float, n: int, L: Array) -> void: for i in n: var a := r.randf() * TAU; var d := sqrt(r.randf()) * rad; drops.append([L[r.randi() % L.size()], Vector2(c.x + cos(a) * d, c.y + sin(a) * d)])
func ring(n: String, c: Vector2, rad: float, k: int, off := 0.0, face_in := true, s := 1.0, jit := 0.0) -> void:
	for i in k:
		var a := off + i * TAU / k; if n in ["pillar", "pillarb", "arch", "ruinwall"] and paved(c.x + sin(a) * rad, c.y + cos(a) * rad): continue
		put(n, c.x + sin(a) * rad, c.y + cos(a) * rad, a + (PI if face_in else 0.0) + r.randf_range(-jit, jit), s * r.randf_range(1 - jit * .3, 1 + jit * .3))
## is it a lane or the square?
## the flattest spot near by for something with a wide foot
func flat(x: float, z: float, foot: float, far: float) -> Vector2:
	var b := Vector2(x, z); var bs := 1e9
	for r0 in int(far / 2.0) + 1:
		for k in (1 if r0 == 0 else 12):
			var q := Vector2(x + sin(k * TAU / 12) * r0 * 2.0, z + cos(k * TAU / 12) * r0 * 2.0); var lo := 1e9; var hi := -1e9
			for i in 8: var h := World.h(q.x + sin(i * TAU / 8) * foot, q.y + cos(i * TAU / 8) * foot); lo = minf(lo, h); hi = maxf(hi, h)
			var s := hi - lo + r0 * .05 + (9.0 if lo < 1.0 or World.lake(q.x, q.y) else 0.0) + (3.0 if paved(q.x, q.y) else 0.0); if s < bs: bs = s; b = q
		if bs < .5: break
	return b
## a place to stand beside something
func landing(p: Vector3) -> Vector3:
	var b := p + Vector3(0, 0, 4.0); var bs := 1e9
	for k in 12: var q := World.on(p.x + sin(k * TAU / 12) * 3.6, p.z + cos(k * TAU / 12) * 3.6, .3); var s := absf(q.y - p.y) + (1.0 - World.normal(q.x, q.z).y) * 4.0; if s < bs: bs = s; b = q
	return b
func room_for() -> Array:
	var o := []; for s in shrines: o.append(Vector3(s[1].x, s[1].z, 5.0))
	for c in chests: o.append(Vector3(c[1].x, c[1].z, 1.6))
	for d in doors: o.append(Vector3(d.p.x, d.p.z, 4.5))
	for t in cleared: o.append(t)
	return o
var cleared: Array[Vector3] = []
func paved(x: float, z: float) -> bool:
	var i := clampi(int((x + 3072.0) * .25), 0, 1535)
	var j := clampi(int((z + 3072.0) * .25), 0, 1535)
	return World.ground2.get_pixel(i, j).b > .22 or World.ground.get_pixel(i, j).r > .34
func clear(x: float, z: float, rad: float) -> bool:
	for q in plots: if Vector2(q.x - x, q.y - z).length() < q.z + rad: return false
	return true
func open_lane(x: float, z: float, rad: float) -> bool:
	for i in 8: if paved(x + sin(i * TAU / 8) * rad, z + cos(i * TAU / 8) * rad): return false
	return not paved(x, z)
var plots: Array[Vector3] = []
## doors one can go through: the first is Asa's own
var doors: Array[Dictionary] = []
const WD := {"home0": [104, 66], "home1": [88, 62], "home2": [122, 70], "home3": [92, 62], "home4": [84, 60], "amberh0": [100, 66], "amberh1": [92, 62], "amberh2": [110, 66], "sea0": [86, 60], "sea1": [98, 62], "sea2": [80, 58], "frost0": [96, 66], "frost1": [84, 62], "frost2": [112, 68]}
func door_of(pre: String, k: int, p: Vector2, b: Basis, ry: float, g: float) -> void:
	var q: Array = WD["%s%d" % [pre, k]]
	var o := b * Vector3(-q[0] * .16, 0, q[1] * .5 + 12.0) / 18.0 * g; var sc: Dictionary = Kit.SC.get("%s%d" % [pre, k], {}); if sc.has("door"): o = b * Vector3(sc.door[0], 0, sc.door[1] + .65) * g
	var n := doors.size()
	var id: String = ["asa", "kitchen", "workshop"][n] if n < 3 else {"home": ["kitchen", "workshop", "hut"], "amberh": ["hut", "kitchen", "workshop"], "sea": ["workshop", "hut", "kitchen"], "frost": ["lodge", "hut", "lodge"]}[pre][n % 3]
	var nm: String = ["Your own house", "Marigold's Kitchen", "Teodor's Workshop"][n] if n < 3 else ["A quiet house", "A warm house", "A weaver's house", "A fisher's house", "An old house"][n % 5]
	homes.append({"i": homes.size(), "n": "%s%d" % [pre, k], "pre": pre, "t": last_t, "p": last_t.origin, "door": n, "face": ry})
	doors.append({"id": id, "key": "h%d" % n if n else "home", "p": World.on(p.x + o.x, p.y + o.z), "face": ry, "n": nm, "label": "Go home" if n == 0 else "Enter"})
## a doorway in a mound of its own
func cavern(id: String, model: String, x: float, z: float, ry: float, nm: String) -> void:
	put(model, x, z, ry, 1.25, true, -.05); var f := Vector3(sin(ry), 0, cos(ry)); doors.append({"id": id, "key": id, "p": World.on(x, z) + f * .1, "face": ry, "n": nm, "label": "Enter"})
func pole_flags(a: Vector2, b: Vector2, h := 3.7) -> void:
	for q in [a, b]: put("flagpole", q.x, q.y, 0, 1.0, false)
	line_flags(World.on(a.x, a.y, h), World.on(b.x, b.y, h))
func line_flags(a: Vector3, b: Vector3) -> void:
	var d := b - a
	var L := d.length()
	var n := maxi(1, int(round(L / 7.0)))
	for i in n:
		var p := a.lerp(b, (i + .5) / n)
		var x := d / n / 5.556
		lay("flags", Transform3D(Basis(x, Vector3.UP * minf(1.25, x.length()), x.cross(Vector3.UP).normalized() * -1.0), p), false)
func tree(x: float, z: float, pal: int, big := 1.0) -> void:
	put("oak%d_0" % (r.randi() % 6), x, z, r.randf() * TAU, big, false, -.05, INF, pal); trunks.append([World.on(x, z), .4 * big])
var trunks := []
## the trees of the villages near a point, in the same words as the trees of the wild: where, what, its name, how big, the colour of its leaves
func orchard(p: Vector3, rad: float) -> Array:
	var o := []
	for k in trees_:
		var e = spots.get(k); if e == null or Vector2(e[3].origin.x - p.x, e[3].origin.z - p.z).length() > rad or absf(e[3].origin.y - p.y) > 4.0 or Game.main.lumber.known.has(k): continue
		var pal := int(e[0].get_instance_custom_data(e[1]).r * 16.0); o.append([e[3].origin, str(e[4]).trim_suffix("_0"), k, e[3].basis.y.length(), LEAF[clampi(pal, 0, LEAF.size() - 1)]])
	return o
const LEAF := [Color(0.38, 0.64, 0.37), Color(0.50, 0.71, 0.34), Color(0.26, 0.54, 0.45), Color(0.44, 0.65, 0.56), Color(0.90, 0.60, 0.30), Color(0.86, 0.40, 0.31), Color(0.94, 0.57, 0.77), Color(0.62, 0.51, 0.94), Color(0.77, 0.86, 1.02), Color(0.78, 0.29, 0.41)] # as shaders/leaves.gdshader paints them
var trees_ := []
func untrunk(p: Vector3) -> void:
	for i in range(trunks.size() - 1, -1, -1): if trunks[i][0].distance_to(p) < .6: trunks.remove_at(i)
	var q := cell64(p); if near.has(q): near[q].queue_free(); near.erase(q)
## crooked rows of houses round a small square, everything within reach of a hand
func village(c: Vector2, pre: String, kinds: int, rings: Array, stalls: int, leaves: Array) -> void:
	plots.append(Vector3(c.x, c.y, 11.0))
	for q in rings:
		var made := 0
		var a0: float = r.randf() * TAU
		for i in 72:
			if made >= q[1]: break
			var a := a0 + i * TAU / 72.0
			var rad: float = q[0] + r.randf_range(-1.6, 1.6)
			var x := c.x + sin(a) * rad
			var z := c.y + cos(a) * rad
			if not clear(x, z, 4.3) or not open_lane(x, z, 3.7) or World.h(x, z) < 1.2: continue
			made += 1; plots.append(Vector3(x, z, 4.3))
			var ry := a + PI + r.randf_range(-.22, .22)
			var b := Basis(Vector3.UP, ry)
			var nk := r.randi() % kinds
			var g := r.randf_range(1.0, 1.14)
			put("%s%d" % [pre, nk], x, z, ry, g, true, .02); door_of(pre, nk, Vector2(x, z), b, ry, g)
			garden(Vector2(x, z), b, ry, pre, leaves)
	for i in stalls:
		var a := i * TAU / stalls + .7
		put("stall%d" % ((i % 2) * 2), c.x + sin(a) * 8.6, c.y + cos(a) * 8.6, a + PI + r.randf_range(-.2, .2), 1.12)
		put("lamp", c.x + sin(a + .42) * 9.6, c.y + cos(a + .42) * 9.6, a + 1.2, 1.12)
	put("well", c.x + 1.0, c.y - .6, .3, 1.05)
	var n := 6
	for i in n:
		var a := i * TAU / n + .2
		var b := (i + 1) * TAU / n + .2
		pole_flags(c + Vector2(sin(a), cos(a)) * 11.4, c + Vector2(sin(b), cos(b)) * 11.4)
	for i in 9:
		var a := i * TAU / 9 + .5
		var q := c + Vector2(sin(a), cos(a)) * r.randf_range(12.0, 14.5)
		if clear(q.x, q.y, 1.0) and open_lane(q.x, q.y, 1.0): (tree(q.x, q.y, leaves[r.randi() % leaves.size()], r.randf_range(.72, .9)) if i % 3 == 0 else put(["potplant", "bench", "pumpkins", "crates"][r.randi() % 4], q.x, q.y, a + PI, 1.1)); plots.append(Vector3(q.x, q.y, 1.2))
## what people keep round a house: b turns from the house's own directions (x along the front, z out of the door)
func garden(p: Vector2, b: Basis, ry: float, pre: String, leaves: Array) -> void:
	var at := func(u: float, v: float) -> Vector2: var o := b * Vector3(u, 0, v); return p + Vector2(o.x, o.z)
	var l: Vector2 = at.call(-3.4, 3.2)
	if not paved(l.x, l.y): put("lamp", l.x, l.y, ry + (PI if r.randf() < .5 else 0.0), 1.1)
	for s in [-1, 1]:
		var q: Vector2 = at.call(s * r.randf_range(4.4, 5.0), r.randf_range(-2.6, .4))
		if open_lane(q.x, q.y, .8) and clear(q.x, q.y, .2) and pre != "sea": tree(q.x, q.y, leaves[r.randi() % leaves.size()], r.randf_range(.62, .95)); plots.append(Vector3(q.x, q.y, .8))
		for k in 2:
			var w: Vector2 = at.call(s * (2.0 + k * .9), 2.35 + r.randf() * .3)
			if r.randf() < .75: put(["potplant", "pumpkins", "bush2_0", "potplant", "bush0_0"][r.randi() % 5], w.x, w.y, r.randf() * TAU, r.randf_range(.62, .95), false, 0, INF, leaves[r.randi() % leaves.size()])
	var d: Vector2 = at.call(2.7, 2.6); drops.append([["barrel", "crate"][r.randi() % 2], d]); d = at.call(-2.9, 2.9); drops.append([["pot", "pumpkin"][r.randi() % 2], d])
	for k in range(-2, 3):
		var w: Vector2 = at.call(k * 2.45, -3.4)
		if open_lane(w.x, w.y, 1.2) and r.randf() < .8: put("fence" if pre != "frost" else "stonewall", w.x, w.y, ry + r.randf_range(-.06, .06), 1.0 if pre != "frost" else .55, true)
	if r.randf() < .34: var w: Vector2 = at.call(4.6, -.4); if clear(w.x, w.y, .4) and open_lane(w.x, w.y, 1.6): put("wash", w.x, w.y, ry + 1.4, 1.1, false); plots.append(Vector3(w.x, w.y, 1.4))
	if pre == "sea" and r.randf() < .5: var w: Vector2 = at.call(-4.8, .4); if clear(w.x, w.y, 1) and open_lane(w.x, w.y, 1.4): put(["nets", "rowboat", "rowboat1"][r.randi() % 3], w.x, w.y, ry + 1.2, 1.0); plots.append(Vector3(w.x, w.y, 1.8))
func chest(k: String, x: float, z: float, gift: String, n := 1, dy := 0.0) -> void: # on the flattest spot near by, and on the ice, not under it
	var b := Vector2(x, z); var bs := 9.0
	if dy == 0.0: for j in range(-3, 4): for i in range(-3, 4): var q := Vector2(x + i * 2.0, z + j * 2.0); var s := (1.0 - World.normal(q.x, q.y, 1.0).y) * 6.0 + q.distance_to(Vector2(x, z)) * .06 + (4.0 if World.h(q.x, q.y) < World.water(q.x, q.y) + .3 and k != "t9" else 0.0); if s < bs: bs = s; b = q
	var p := World.on(b.x, b.y, dy); if k == "t9": p = Vector3(x, 40.12, z)
	chests.append([k, p, gift, n, r.randf() * TAU])
func camp(k: String, x: float, z: float, who: Array, gift := "gems", tents := true) -> void:
	camps.append([k, World.on(x, z), who, gift, false]); if tents: put("campfire", x, z); fires.append(World.on(x, z)); cleared.append(Vector3(x, z, 5.0)); for t in [[5.0, 2.0, -1.8], [-4.4, 3.2, 2.0]]: var u := flat(x + t[0], z + t[1], 2.0, 6.0); (put("tent", u.x, u.y, atan2(x - u.x, z - u.y), 1.0, true, -.12) if u.distance_to(Vector2(x, z)) > 3.4 else null); cleared.append(Vector3(u.x, u.y, 3.0))
	if tents: put("banner", x + 3, z - 4); put("banner", x - 4, z - 3); things(Vector2(x, z), 7, 4, ["crate", "barrel", "pot"])
func P(k: String) -> Vector2: var v: Vector3 = World.places[k]; return Vector2(v.x, v.z)
func build() -> void:
	village(P("home"), "home", 5, [[17.5, 9], [30, 13], [43, 9]], 4, [6, 0, 1, 4, 6, 7]); village(P("amber"), "amberh", 3, [[17, 8], [29, 11]], 3, [4, 5, 4, 9]); village(P("seavil"), "sea", 3, [[17, 8], [28, 10]], 3, [1, 3, 0]); village(P("frostvil"), "frost", 3, [[17, 8], [28, 9]], 2, [8, 3]); things(P("home"), 40, 16, ["pumpkin", "pot", "crate", "barrel", "stone"]); things(P("amber"), 34, 14, ["pumpkin", "pumpkin", "crate"]); things(P("seavil"), 34, 12, ["barrel", "crate", "coconut"]); things(P("frostvil"), 34, 10, ["barrel", "crate", "stone"])
	put("the_songtree", -40, 1010, .4, 1.5, true, -1.12); put("songcrown", -40, 1010, .4, 1.35, false, 1.1); put("the_stone", -190, 820, 2.6, 1.3, true, -1.0); ring("menhir0", P("stone"), 17, 7, .2, true, 1.0, .2); ring("menhir2", P("circle"), 22, 9, 0, true, 1.35, .15); ring("menhir1", P("circle"), 11, 5, .3, true, 1.1, .2)
	# docks that run out until the water is deep enough
	for q in [[-70, 1440, 0.0], [1420, 1140, 1.0], [2060, 1190, -1.55], [-2160, -330, .2], [1080, 1640, 0.0], [2170, -1590, -.5]]: dock(Vector2(q[0], q[1]), q[2])
	var mp := put("mill", 860, 420, -.6, 1.7); mills = Node3D.new(); mills.add_child(Kit.node("millsail")); mills.position = mp + Vector3(0, 7.97, 0) + Basis(Vector3.UP, -.6) * Vector3(.01, 0, 4.35); mills.rotation.y = -.6; mills.scale = Vector3.ONE * .95; add_child(mills); put("lighthouse", 1392, 1010, .9, 1.4)
	for q in [["lookout", 300, 1120], ["w1", -520, 700], ["w2", 620, 240], ["w3", -1420, 640], ["w4", -20, -420], ["w5", 1250, 260], ["w6", -640, -1180], ["w7", 700, 1240]]: put("watchtower", q[1], q[2], 0.0 if q[0] == "lookout" else r.randf() * TAU, 1.0); chest("top_" + q[0], q[1] + (1.55 if q[0] == "lookout" else .6), q[2] - (1.55 if q[0] == "lookout" else 0.0), "gems", 8, 9.25)
	for c in ["ruins", "shrine", "warden", "darach"]: var o := P(c); ring("pillar", o, 15, 8, .1, true, 1.0, .1); ring("pillarb", o, 21, 6, .5, true, 1.0, .5); ring("arch", o, 19, 3, .9, true, 1.15); ring("ruinwall", o, 26, 7, .3, true, 1.1, .4)
	for c in ["ruins", "shrine", "warden", "darach"]: # bowls of fire between the pillars: by night they show the way
		for a_ in [.49, 2.06, 3.63, 5.99]:
			var q_: Vector2 = P(c) + Vector2(sin(a_), cos(a_)) * 17.2; if not paved(q_.x, q_.y): put("firebowl", q_.x, q_.y, a_, 1.0, true); torches.append(World.on(q_.x, q_.y, 1.12)); lamps.append(World.on(q_.x, q_.y, 1.5)); fires.append(World.on(q_.x, q_.y, 1.0))
	put("rockarch", 1420, -90, .5, 1.7, true, -2); put("rockarch", 1610, -420, 2.0, 1.4, true, -2); put("rockarch", 1300, -330, 1.2, 1.2, true, -2); put("wreck", 1235, 1560, .8, 1.5); put("wreck", -1560, 1180, 2.2, 1.5); put("wreck", -2090, 1500, .3, 1.5); put("wreck", 1880, 2100, 1.1, 1.5); for i in 9: var a := i * .7; put("icespire", -620 + sin(a) * (165 + i * 6), -1500 + cos(a) * (140 + i * 5), a, r.randf_range(.8, 1.7))
	fortress(); citadel()
	ring("pillar", P("peak"), 11, 8, 0, true, 1.0); for k in SH: var q: Array = SH[k]; var u := flat(q[0], q[1], 3.2, 26.0); var sp := put("shrine", u.x, u.y, 0, 1.0, true, .1); shrines.append([k, sp + Vector3(0, .4, 0)])
	cavern("barrow", "door_stone", -790, 1086, PI, "The Barrow of Kings"); cavern("hollow", "door_root", -40, 1022, 0, "The Song Tree's Heart"); cavern("shrine", "door_stone", 2262, 1236, 2.4, "The Shrine of Tides"); cavern("vault", "door_stone", -2118, 1540, -1.0, "The Drowned Vault"); cavern("armoury", "door_iron", -2352, -602, .6, "The Hush Armoury")
	var h := P("home"); var ring_ := Vector2(h.x - 62, h.y - 58); ring("ringstone", ring_, 9.4, 15, .1, true, 1.1, .3); put("totem", ring_.x, ring_.y - 6.6, 0, 1.15); for q in [[-3.4, -1.6], [3.4, -1.6], [-2.0, 3.0], [2.6, 3.2]]: put("dummy", ring_.x + q[0], ring_.y + q[1], atan2(-q[0], -q[1]), 1.05)
	cleared.append(Vector3(ring_.x, ring_.y, 11.0)); put("bench", ring_.x + 7.6, ring_.y + 2.0, -1.8, 1.1); put("lamp", ring_.x - 7.4, ring_.y - 4.2, .4, 1.1); pole_flags(ring_ + Vector2(-8.8, -5), ring_ + Vector2(0, -10)); pole_flags(ring_ + Vector2(0, -10), ring_ + Vector2(8.8, -5))
	for l in World.info.lakes: if l[0] == "icelake": ice(l)
	bridges(); treasure(); foes()
	wild_places()
func deep_dock() -> void: # the same boards on longer legs, for where the bed falls away
	if Kit.M.has("dockdeep"): return
	var m: Mesh = Kit.mesh("dock"); var o := ArrayMesh.new()
	for i in m.get_surface_count():
		var A := m.surface_get_arrays(i); var v: PackedVector3Array = A[Mesh.ARRAY_VERTEX]
		for j in v.size():
			if v[j].y < -6.0: v[j].y -= 5.0
		A[Mesh.ARRAY_VERTEX] = v; o.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES, A); o.surface_set_material(i, m.surface_get_material(i))
	Kit.M["dockdeep"] = o
func dock(at: Vector2, _yaw: float) -> void:
	deep_dock()
	var best := [1e9, at, 0.0]
	for k in 24:
		var a := k * TAU / 24; var d := Vector2(sin(a), cos(a)); var land := -1
		for i in range(-30, 40):
			var q := at + d * i * 2.0; var h := World.h(q.x, q.y); if World.lake(q.x, q.y): h = 9.0
			if h > 1.25: land = i
			elif land >= -30 and h < -4.4 and land != -1: var s := float(i - land) + absf(land) * .35; if s < best[0]: best = [s, at + d * land * 2.0, a]
			if h < -4.4 and land != -1: break
	if best[0] > 60: return
	var yaw: float = best[2]; var p: Vector2 = best[1]; var d := Vector2(sin(yaw), cos(yaw))
	while World.h(p.x, p.y) > 1.3: p += d * .5
	var n := 0; for i in 18: var q := p + d * (i * 3.86 - 2.4); put("dockdeep" if World.h(q.x, q.y) < -5.0 else "dock", q.x, q.y, yaw, 1.0, true, 0, 1.25); n = i; if World.h(q.x, q.y) < -4.2 and i > 4: break
	var e := p + d * (n * 3.86 + 2.5); docks.append([Vector3(e.x, 0, e.y), yaw, Vector3(p.x, World.h(p.x, p.y), p.y)]); var l := p - d * 2.6 + Vector2(d.y, -d.x) * 2.2; put("lamp", l.x, l.y, yaw); things(p - d * 4.0, 2.6, 3, ["barrel", "crate"]); cleared.append(Vector3(p.x, p.y, 5.0)); cleared.append(Vector3(p.x - d.x * 5.0, p.y - d.y * 5.0, 6.0)); if docks.size() == 1: cleared.append(Vector3(-262, 1290, 5.0))
var docks := []
func fortress() -> void:
	var c := P("fortress"); var y := World.h(c.x, c.y); var S := 5
	for s in 4:
		var a := s * PI / 2; var b := Basis(Vector3.UP, a)
		for i in S * 2 + 1:
			var q := b * Vector3((i - S) * 10.0 * 1.2, 0, 62); if s == 0 and i == S: put("fgate", c.x + q.x, c.y + q.z, a, 1.2, true, 0, y); continue
			put("fwall", c.x + q.x, c.y + q.z, a, 1.2, true, 0, y)
		var k := b * Vector3(63, 0, 63); put("ftower", c.x + k.x, c.y + k.z, a, 1.4, true, 0, y)
	put("fkeep", c.x, c.y - 22, 0, 1.0, true, 0, y - .02); ring("banner", c, 30, 10, 0, true, 1.3)
	for q in [[-44, 22, 1.57], [-44, 2, 1.57], [-44, -20, 1.57], [44, 24, -1.57], [44, 4, -1.57], [44, -18, -1.57], [-24, 46, 3.14], [24, 46, 3.14]]: put("fhouse", c.x + q[0], c.y + q[1], q[2], 1.0, true, 0, y)
	for q in [[-54, 40, 0], [54, 40, 0]]: put("fstair", c.x + q[0], c.y + q[1], q[2], 1.0, true, 0, y)
	for q in [[-12, 12], [12, 12], [-20, 28], [20, 28], [0, 50], [-32, -34], [32, -34]]: put("lamp", c.x + q[0], c.y + q[1], q[0] * .1, 1.5)
	put("well", c.x - 9, c.y + 26, .4, 1.3); put("stall0", c.x + 16, c.y + 34, -2.2, 1.2); put("stall2", c.x - 18, c.y + 36, 2.4, 1.2); things(c, 45, 26, ["crate", "barrel", "crate", "pot"])
## the last island: a fallen kingdom. A wall with a gate, the court, the Silent Organ, and behind it the highest tower, on which the Umbralith sits
var towertop := 81.4; var court := Vector3.ZERO
func citadel() -> void:
	var was := r.state; r.seed = 77; var o := P("organ"); var y := World.h(o.x, o.y); court = Vector3(o.x, y, o.y + 22.0); put("citower", o.x, o.y - 58, 0, 1.0, true, -1.0, INF); put("ciorgan", o.x, o.y - 19, 0, 1.0, true, 0, y - .1)
	for q in [[-64, -26, .50, .7], [66, -30, .56, -.6], [-44, -78, .42, .3], [50, -84, .46, 2.6]]: put("citower", o.x + q[0], o.y + q[1], q[3], q[2], true, -2.5)
	var c := o + Vector2(0, 20); var R := 78.0; var n := 20; put("cigate", c.x, c.y + R, 0, 1.0, true, -.8)
	for i in n: # round the court, but for the gate in the south and the organ in the north
		var a := (i + .5) * TAU / n; if absf(angle_difference(a, 0.0)) < .28 or absf(angle_difference(a, PI)) < .80: continue
		var s := 1.0 + .10 * sin(i * 2.3); var x := c.x + sin(a) * R; var z := c.y + cos(a) * R; put("ciwall", x, z, a + (.04 * sin(i * 5.1)), s, true, -1.6 - spread(x, z, 9.0) * .45)
	for i in range(0, n):
		var a := i * TAU / n; if absf(angle_difference(a, 0.0)) < .35 or absf(angle_difference(a, PI)) < .7 or i % 2: continue
		put("pillarb", c.x + sin(a) * (R - 9), c.y + cos(a) * (R - 9), a, 1.5)
	var g := c + Vector2(0, R + 8); var e := Vector2(2283, -1712); var d := (e - g).normalized(); var sd := Vector2(d.y, -d.x)
	for i in 6: for k in [-1.0, 1.0]: var q = g + d * (i * 15.0 + 6.0) + sd * k * 7.5; var sc_ := r.randf_range(.72, .9); if World.normal(q.x, q.y, 2.0).y >= .7: put("cistatue", q.x, q.y, atan2(-sd.x * k, -sd.y * k), sc_, true, -.35)
	for i in 8:
		var a := (i + .5) * TAU / 8.0; if absf(angle_difference(a, PI)) < .6: continue
		put("cistatue", c.x + sin(a) * 50.0, c.y + cos(a) * 50.0, a + PI, .62, true, -.2)
	for i in 34: # dead trees inside and out
		var a := r.randf() * TAU; var l := r.randf_range(56, 68) if i < 7 else r.randf_range(96, 215); var x := c.x + sin(a) * l; var z := c.y + cos(a) * l; if absf(angle_difference(a, 0.0)) < .5 or absf(angle_difference(a, PI)) < .7 and l < 150 or World.h(x, z) < 3.0 or World.normal(x, z, 3.0).y < .80 or Vector2(x, z).distance_to(e) < 16.0: continue
		put("cideadtree" if l < 150 else "cideadfar", x, z, r.randf() * TAU, r.randf_range(.65, 1.25), true, -.5)
	var fl := MeshInstance3D.new(); var am := ArrayMesh.new(); var A := []; A.resize(Mesh.ARRAY_MAX); var v := PackedVector3Array(); var nn := PackedVector3Array(); var ix := PackedInt32Array(); const SG := 96; var top := 0.0 # a low round stage of stone, a step high, a little higher than the highest ground under it
	for i in 60: var a := i * 2.4; var l := 45.0 * sqrt(i / 60.0); top = maxf(top, World.h(court.x + sin(a) * l, court.z + cos(a) * l) - y)
	court.y = y + minf(top, 1.6) + .22
	for i in 10:
		var a := (i + .5) * TAU / 10.0; if absf(angle_difference(a, PI)) < .5: continue
		var q := Vector2(court.x + sin(a) * 43.0, court.z + cos(a) * 43.0); fires.append(Vector3(q.x, court.y, q.y)); put("campfire", q.x, q.y, a, 1.0, true, 0.0, court.y)
	var RR := [0.0, 6.0, 12.0, 18.0, 24.0, 30.0, 36.0, 42.0, 45.0, 45.12, 45.2]
	for j in RR.size(): for i in SG + 1: var a := i * TAU / SG; var l: float = RR[j]; v.append(Vector3(sin(a) * l, 0.0 if j < 9 else -.06 if j == 9 else -4.0, cos(a) * l)); nn.append(Vector3.UP if j < 9 else Vector3(sin(a), .2, cos(a)).normalized())
	for j in RR.size() - 1: for i in SG: var p := j * (SG + 1) + i; var q := p + SG + 1; ix.append_array([p, p + 1, q, p + 1, q + 1, q])
	A[Mesh.ARRAY_VERTEX] = v; A[Mesh.ARRAY_NORMAL] = nn; A[Mesh.ARRAY_INDEX] = ix; am.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES, A); var sb := StaticBody3D.new(); sb.collision_layer = 8; sb.collision_mask = 0; var cs := CollisionShape3D.new(); cs.shape = am.create_trimesh_shape(); (cs.shape as ConcavePolygonShape3D).backface_collision = true; sb.add_child(cs); fl.add_child(sb); fl.mesh = am; var mt := Kit.sm("plaza"); mt.set_shader_parameter("tile", load("res://tex/road_c.webp")); mt.set_shader_parameter("tilen", load("res://tex/road_n.webp")); mt.set_shader_parameter("grain", load("res://tex/noise.png")); fl.material_override = mt; fl.position = court; fl.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF; fl.visibility_range_end = 900.0; fl.physics_interpolation_mode = Node.PHYSICS_INTERPOLATION_MODE_OFF; add_child(fl); cleared.append(Vector3(court.x, court.z, 47.0)); plots.append(Vector3(court.x, court.z, 47.0)); r.state = was; for i in 24: r.randf_range(1, 1) # everything else in the world stays where it was
func ice(l: Array) -> void:
	var b := StaticBody3D.new(); b.collision_layer = 8; b.collision_mask = 0; var c := CollisionShape3D.new(); var v := PackedVector3Array(); for i in 28: var a := i * TAU / 28; for y in [0.0, -1.0]: v.append(Vector3(cos(a) * l[3] * 1.3, y, sin(a) * l[4] * 1.3))
	var s := ConvexPolygonShape3D.new(); s.points = v; c.shape = s; b.add_child(c); b.position = Vector3(l[1], l[5] - .02, l[2]); b.set_meta("ice", 1); add_child(b)
func bridges() -> void:
	var done: Array[Vector2] = []
	for rd in World.info.roads:
		var L: Array = rd[2]
		var i := 2
		while i < L.size() - 2:
			if World.lake(L[i][0], L[i][1]):
				var a := i
				while i < L.size() - 2 and World.lake(L[i][0], L[i][1]): i += 1
				var p := Vector2(L[maxi(a - 1, 0)][0], L[maxi(a - 1, 0)][1]); var q := Vector2(L[i][0], L[i][1]); var m := (p + q) * .5; var near_ := false
				for o in done: if o.distance_to(m) < 18.0: near_ = true
				if near_ or p.distance_to(q) > 58.0: i += 1; continue
				# each end walks out until it stands on dry ground
				var u := (q - p).normalized(); for k in 14: if World.lake(p.x, p.y) or World.h(p.x, p.y) < World.water(p.x, p.y) + .4: p -= u
				for k in 14: if World.lake(q.x, q.y) or World.h(q.x, q.y) < World.water(q.x, q.y) + .4: q += u
				p -= u * 1.2; q += u * 1.2
				for e_ in 2: # and back in again where the land would rise over its deck
					for k in 20:
						var a_ := World.h(p.x, p.y); var b_ := World.h(q.x, q.y); var l_ := p.distance_to(q); var t_ := p if e_ == 0 else q; var s_ := u if e_ == 0 else -u; var n_ := t_ + s_ * 3.0; var w_ := t_ + s_
						if World.h(n_.x, n_.y) < lerpf(a_ if e_ == 0 else b_, b_ if e_ == 0 else a_, 3.0 / l_) + .2 or World.lake(w_.x, w_.y) or World.h(w_.x, w_.y) < World.water(w_.x, w_.y) + .4: break
						if e_ == 0: p += u
						else: q -= u
				m = (p + q) * .5; done.append(m)
				var A := World.on(p.x, p.y, -.05); var Z := World.on(q.x, q.y, -.05); var d := Z - A; var ln := d.length() + .8; var z := d.normalized(); var x := Vector3.UP.cross(z).normalized(); var y := z.cross(x)
				lay("bridge", Transform3D(Basis(x * 1.4, y * clampf(ln / 14.0, .8, 1.5), z * maxf(ln / 12.0, .7)), (A + Z) * .5)); spans.append([A, Z]); cleared.append(Vector3(p.x, p.y, 3.0)); cleared.append(Vector3(q.x, q.y, 3.0))
			i += 1
func treasure() -> void:
	for q in [["t1", -188, 832, "gems", 12], ["t2", -34, 1022, "shard", 4], ["t3", -1088, 668, "axe", 1], ["t4", -812, 1006, "vessel", 1], ["t5", 330, 200, "gems", 25], ["t6", -188, -158, "vessel", 1], ["t7", 1522, -300, "spear", 1], ["t8", 1625, -455, "gems", 20], ["t9", -606, -1452, "vessel", 1], ["t10", 128, -1818, "blade", 1], ["t11", 2286, 1176, "vessel", 1], ["t12", -2330, -600, "hammer", 1], ["t13", 1752, 2054, "gems", 40], ["t14", -1252, 2302, "vessel", 1], ["t15", -1502, -2152, "gems", 40], ["t16", -2148, 1562, "tide", 1], ["t17", 980, 600, "gems", 10], ["t18", 1010, 1500, "gems", 12], ["t19", -905, 172, "gems", 15], ["t20", 90, 1700, "gems", 25], ["t21", 640, 1500, "gems", 25], ["t22", -900, 1500, "vessel", 1], ["t23", 1390, 1003, "gems", 12], ["t24", 74, -716, "gems", 12], ["t25", 420, -80, "gems", 12], ["t26", -1500, 300, "gems", 14], ["t27", 1700, -120, "gems", 18], ["t28", 455, -1480, "gems", 18], ["t29", -300, -1700, "gems", 18], ["t30", 2180, 1260, "gems", 14], ["w1", 1239, 1555, "gems", 30], ["w2", -1556, 1184, "gems", 30], ["w3", -2086, 1496, "gems", 30], ["w4", 1884, 2096, "gems", 30], ["bram", 58, 172, "gems", 60]]: chest(q[0], q[1], q[2], q[3], q[4])
func foes() -> void:
	for q in [["c1", -420, 900, "husk husk"], ["c2", 120, 660, "husk husk wisp"], ["c3", -700, 560, "husk husk husk"], ["c4", -1200, 720, "husk wisp husk"], ["c5", -1150, 240, "husk husk sentry"], ["c6", 540, 640, "husk husk wisp"], ["c7", 1150, 420, "husk husk sentry"], ["c8", 1240, 780, "husk husk wisp"], ["c9", 760, 1420, "husk husk"], ["c10", -330, -60, "sentry husk husk"], ["c11", 180, -330, "sentry sentry"], ["c12", 1400, -480, "sentry husk husk wisp"], ["c13", 1660, -230, "sentry sentry husk"], ["c14", -120, -1020, "husk husk sentry"], ["c15", -762, -1286, "sentry wisp husk"], ["c16", 350, -1350, "sentry sentry wisp"], ["c17", 2330, 1100, "sentry husk husk"], ["c18", 1790, 2010, "husk husk husk"], ["c19", -1518, -2166, "sentry sentry wisp"], ["c20", 520, -250, "husk wisp wisp"], ["c21", -600, 1230, "husk husk"]]: camp(q[0], q[1], q[2], Array(str(q[3]).split(" ")))
	var f := P("fortress"); for q in [[-30, 30], [30, 30], [-34, -10], [34, -10], [0, 40], [-14, 8], [16, 6]]: camp("f%d_%d" % [q[0], q[1]], f.x + q[0], f.y + q[1], ["sentry"], "", false)
	camp("warden", -1330, 420, ["warden"], "", false); camp("maestro", 2330, -1866, ["maestro"], "", false)
	for q in [[1520, -260, 60, 90], [1440, -400, 40, 80], [2330, -1960, 60, 120], [90, 130, 26, 150]]: Game.updrafts.append([World.on(q[0], q[1]), float(q[2]), float(q[3])])
func _process(dt: float) -> void:
	if mills: mills.get_child(0).rotation.z += dt * .5
func step(p: Vector3) -> void: firm(p)

## the things that stand between the villages (world/wilds.json); most of them wake when he comes near (wilds.gd)
var wild: Array = []
func wild_places() -> void:
	wild = JSON.parse_string(FileAccess.get_file_as_string("res://world/wilds.json"))
	for q in wild:
		var c := Vector2(q.x, q.z); var R: float = {"farm": 13.0, "chime": 7.5, "echo": 5.0, "wagon": 6.5, "rest": 6.0, "shard": 1.2, "race": 4.0, "hare": 2.5}.get(q.t, 6.5); cleared.append(Vector3(q.x, q.z, R)); for i in q.get("items", []): cleared.append(Vector3(i[0], i[1], 2.2))
		var from := c
		for i in q.get("rings", []): # a free way from ring to ring
			var to := Vector2(i[0], i[1]); cleared.append(Vector3(i[0], i[1], 2.8)); for k in range(1, int(from.distance_to(to) / 3.5)): var m := from.move_toward(to, k * 3.5); cleared.append(Vector3(m.x, m.y, 2.1))
			from = to
		if q.t == "rest": put("campfire", q.x, q.z); fires.append(World.on(q.x, q.z)); put("bench", q.x - 2.4, q.z + .6, 1.3, 1.1); put("bench", q.x + .4, q.z - 2.5, 0, 1.1); put("lamp", q.x - 2.6, q.z - 2.2, .6, 1.1); put("log_0" if Kit.M.has("log_0") else "stool", q.x + 2.2, q.z - 1.2, .8, 1.0, false)
		elif q.t == "farm": farm(q)
func farm(q: Dictionary) -> void:
	var p := Vector2(q.x, q.z); var g := World.region(World.on(p.x, p.y)); var pre := "frost" if p.y < -880 else "amberh" if g == "Amber Vale" else "sea" if g in ["Palm Reach", "Saltwick"] else "home"; var ry := r.randf() * TAU; var nk := r.randi() % 3; var b := Basis(Vector3.UP, ry)
	put("%s%d" % [pre, nk], p.x, p.y, ry, 1.06, true, .02); door_of(pre, nk, p, b, ry, 1.06); garden(p, b, ry, pre, [4, 5, 0] if pre == "amberh" else [8, 3] if pre == "frost" else [1, 6, 0]); var at := func(u: float, v: float) -> Vector2: var o := b * Vector3(u, 0, v); return p + Vector2(o.x, o.z)
	for k in 4: # a little field with a fence, and what grows there
		var w: Vector2 = at.call(7.4 + (k % 2) * 4.6, -1.0 + (k / 2) * 4.0); if World.h(w.x, w.y) > 1.5: put(["pumpkins", "pumpkins", "crates", "pumpkins"][k], w.x, w.y, r.randf() * TAU, 1.2, false)
	for k in 5: var w: Vector2 = at.call(6.0 + k * 2.4, 5.6); put("fence", w.x, w.y, ry, 1.0); w = at.call(6.0 + k * 2.4, -3.8); put("fence", w.x, w.y, ry, 1.0)
	var w: Vector2 = at.call(-6.0, 3.6); put("well", w.x, w.y, ry, .9); things(at.call(8.5, 1.0), 4.5, 5, ["pumpkin", "pumpkin", "crate", "apple"])

var spans := []
## where the foot would stand at q: on a bridge if there is one
func floor_y(q: Vector2, y: float) -> float:
	for s in spans:
		var a := Vector2(s[0].x, s[0].z); var d := Vector2(s[1].x, s[1].z) - a; if absf(q.x - a.x - d.x * .5) > 34 or absf(q.y - a.y - d.y * .5) > 34: continue
		var f := (q - a).dot(d) / d.length_squared(); if f > -.02 and f < 1.02 and (a + d * f).distance_to(q) < 3.0: return maxf(y, lerpf(s[0].y, s[1].y, f) + .35 + .5 * sin(clampf(f, 0, 1) * PI))
	return y

## how much the land rises and falls within r
func spread(x: float, z: float, r: float) -> float:
	var lo := World.h(x, z); var hi := lo; for i in 8: var v := World.h(x + sin(i * PI / 4) * r, z + cos(i * PI / 4) * r); lo = minf(lo, v); hi = maxf(hi, v)
	return hi - lo
## the most level spot close by
func gentle(x: float, z: float, r: float, far: float) -> Vector2:
	var b := Vector2(x, z); var bs := spread(x, z, r); if bs < .5: return b
	for i in 40:
		var a := i * 2.39996; var d := far * sqrt((i + 1) / 40.0); var q := Vector2(x + sin(a) * d, z + cos(a) * d); if World.h(q.x, q.y) < 1.5 or World.lake(q.x, q.y): continue
		var s := spread(q.x, q.y, r) + d * .06; if s < bs: bs = s; b = q
	return b

## where each thing stands in its crowd, so that a storm can take it and people can put it back
var spots := {}; var homes: Array = []; var last_t := Transform3D.IDENTITY; const LOOSE := ["fence", "stall0", "stall2", "flags", "flagpole", "crates", "pumpkins", "wash", "sign", "bench", "potplant", "banner", "nets"]
func show_spot(k: String, on: bool) -> void:
	if not spots.has(k): return
	var e: Array = spots[k]; e[0].set_instance_transform(e[1], e[2] if on else Transform3D(Basis.from_scale(Vector3.ONE * .0001), e[2].origin - Vector3(0, 400, 0)))
	if on or solids.has(cell64(e[3].origin)): resolid(e[3], e[4], e[4] if on else "", e[4] if not on else "")
func cell64(p: Vector3) -> Vector2i: return Vector2i(floori(p.x / 64.0), floori(p.z / 64.0))
func loose(c: Vector3, r: float) -> Array:
	var o := []; for k in spots: var e: Array = spots[k]; if e[4] in LOOSE and Vector2(e[3].origin.x - c.x, e[3].origin.z - c.z).length() < r: o.append(k)
	return o
var solid0 := {}
## changes what is solid at a place
func resolid(t: Transform3D, base: String, now_: String, _was := "") -> void:
	var q := cell64(t.origin); if not solids.has(q): return
	var id := "%s|%.1f|%.1f" % [base, t.origin.x, t.origin.z]; var L: Array = solids[q]
	for i in range(L.size() - 1, -1, -1): if L[i][1].origin.distance_to(t.origin) < .05 and (L[i][0] == base or L[i][0] == base + "_r" or L[i][0] == base + "_f"): solid0[id] = 1; L.remove_at(i)
	if now_ != "" and solid0.has(id): L.append([now_, t])
	if near.has(q): near[q].queue_free(); near.erase(q)
## a home as it is now: whole, "_r" or "_f"
func swap(h: Dictionary, s: String) -> void:
	var t: Transform3D = h.t; var k := "%d|%d" % [roundi(t.origin.x * 10), roundi(t.origin.z * 10)]
	for n in [h.n, h.n + "_g"]: if spots.has(n + "|" + k): var e: Array = spots[n + "|" + k]; e[0].set_instance_transform(e[1], e[2] if s == "" else Transform3D(Basis.from_scale(Vector3.ONE * .0001), e[2].origin - Vector3(0, 400, 0)))
	var cid := "%s|%d|%d|%d" % [h.n, roundi(t.origin.x * 10), roundi(t.origin.y * 10), roundi(t.origin.z * 10)]
	if s == "": away.erase(cid)
	else: away[cid] = 1
	resolid(t, h.n, h.n + s); if s == "" and not solid0.has("%s|%.1f|%.1f" % [h.n, t.origin.x, t.origin.z]): pass
	doors[h.door]["shut"] = s != ""

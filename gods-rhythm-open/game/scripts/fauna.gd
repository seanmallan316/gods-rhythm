extends Node3D
## Where the animals live. The land is laid out in squares; in many of them a herd has its place, always the same one, and is there when he comes near.
const S := 125.0; const LIVES := {"The Singing Meadow": ["cloudwool", "fernhorn", "cloudwool", "lanternback"], "Hearthhaven": ["cloudwool"], "Amber Vale": ["fernhorn", "cloudwool", "stormhorn", "thornback"], "The Whispering Woods": ["fernhorn", "thornback", "thornback", "lanternback", "fernhorn"], "Palm Reach": ["lanternback"], "Palm Islet": ["lanternback"], "The High Table": ["stormhorn", "cloudwool", "stormhorn"], "The Echo Canyons": ["stormhorn", "thornback"], "Frostcrown": ["rimebear", "stormhorn", "rimebear", "fernhorn"], "The Cold Pass": ["stormhorn"], "Shrine Isle": ["fernhorn", "lanternback"], "Gull Rock": ["cloudwool"], "The Far Spire": ["fernhorn"], "The Old Ruins": ["fernhorn", "lanternback"], "Mirror Lake": ["lanternback", "fernhorn"], "Saltwick": ["cloudwool"]}
var spots := {}; var live := {}; var tick := 0.0; var most := 14
func _ready() -> void: most = 14 if not OS.has_feature("mobile") else 10
static func dice(a: int, b: int, c: int) -> float: var n := (a * 73856093) ^ (b * 19349663) ^ (c * 83492791); n = (n ^ (n >> 13)) * 1274126177; return float((n ^ (n >> 16)) & 0xffff) / 65536.0
## the herd of a square: [kind, place, how many], or nothing
func spot(c: Vector2i) -> Array:
	if spots.has(c): return spots[c]
	spots[c] = []; if dice(c.x, c.y, 1) > .66: return []
	for tr in 5:
		var x := (c.x + .15 + .7 * dice(c.x, c.y, 10 + tr)) * S; var z := (c.y + .15 + .7 * dice(c.x, c.y, 20 + tr)) * S; var y := World.h(x, z)
		if absf(x) > 2950 or absf(z) > 2950 or y < 2.6 or World.lake(x, z) or World.normal(x, z, 5.0).y < .90 or World.under(x, z) == 1: continue
		var p := Vector3(x, y, z); var bad := false; for k in ["home", "seavil", "frostvil", "organ", "fortress", "stone", "songtree"]: if World.places.has(k) and Vector2(World.places[k].x - x, World.places[k].z - z).length() < (105.0 if k in ["home", "seavil", "frostvil", "fortress", "organ"] else 30.0): bad = true
		for q in Game.main.places.camps: if q[1].distance_to(p) < 38.0: bad = true
		if bad or not Game.main.places.clear(x, z, 5.0): continue
		var L: Array = LIVES.get(World.region(p), []); if L.is_empty(): continue
		var kn: String = L[int(dice(c.x, c.y, 3) * L.size())]; if kn == "rimebear" and World.under(x, z) != 3: kn = "fernhorn"
		var r: Array = Wild.K[kn]; spots[c] = [kn, p, r[1] + int(dice(c.x, c.y, 4) * (r[2] - r[1] + 1))]; break
	return spots[c]
func _physics_process(dt: float) -> void:
	tick -= dt; if tick > 0 or Game.mode == "title": return
	tick = .4; var p: Vector3 = Game.hero.global_position; var c0 := Vector2i(floori(p.x / S), floori(p.z / S)); var n := Game.wild.size()
	for c in live.keys():
		var L: Array = live[c].filter(func(w): return is_instance_valid(w)); var gone := true; for w in L: if w.global_position.distance_to(p) < 165.0 or w.on: gone = false
		if gone: for w in L: w.queue_free()
		if gone: live.erase(c)
	if Game.inside: return
	for i in range(-1, 2):
		for j in range(-1, 2):
			var c := c0 + Vector2i(i, j); if live.has(c): continue
			var q := spot(c); if q.is_empty() or q[1].distance_to(p) > 118.0 or q[1].distance_to(p) < 26.0 and not Shot.has("play") or n >= most: continue
			var H := []; for m in q[2]: if n < most: H.append(add_one(q[0], q[1], m, q[2])); n += 1
			for w in H: w.herd = H
			live[c] = H; return
func add_one(kn: String, p: Vector3, i: int, of: int) -> Wild:
	var a := i * TAU / maxf(of, 1) + p.x; var r := 0.0 if of == 1 else 2.2 + of * .75; var o := World.on(p.x + cos(a) * r, p.z + sin(a) * r); if o.y < 1.0 or World.lake(o.x, o.z): o = p
	var w = Wild.born(kn, o); add_child(w); return w
func offer(N: Callable) -> void: for w in Game.wild: if is_instance_valid(w) and w.may_stroke(): N.call(w.global_position, w.rad + 1.45, "Stroke", w.stroke, w.high + .5)
## a song reaches every animal that hears it
func sung(p: Vector3) -> void: for w in Game.wild: if is_instance_valid(w) and w.global_position.distance_to(p) < 45.0: w.soothe()
## for tests: one alone, before him
func one(kn: String, off := Vector3(0, 0, 8)) -> void:
	for w in Game.wild.duplicate(): w.free()
	live.clear(); most = 0; var p: Vector3 = Game.hero.global_position + off; var w := Wild.born(kn, World.on(p.x, p.z)); add_child(w); w.herd = [w]; w.face = .6; w.wait = 99.0; w.graze_to = 0.0; w.friend = 0.0
func census() -> Dictionary:
	var o := {}; var n := {}; for i in range(-24, 24): for j in range(-24, 24): var q := spot(Vector2i(i, j)); if q: o[q[0]] = o.get(q[0], 0) + 1; n[q[0]] = n.get(q[0], 0) + q[2]
	return {"herds": o, "animals": n}
func nearest(kn: String) -> Vector3:
	var b := Vector3.ZERO; var bd := 1e9; for i in range(-24, 24): for j in range(-24, 24): var q := spot(Vector2i(i, j)); if q and q[0] == kn and q[1].distance_to(Game.hero.global_position) < bd: bd = q[1].distance_to(Game.hero.global_position); b = q[1]
	return b

extends Node3D
## Every village, ruin, camp, shrine and treasure: what stands where.
var solids := {}; var chests := []; var shrines := []; var camps := []; var near := {}; var drops := []; var sails := []; var lamps := []; var fires := []; var r := RandomNumberGenerator.new(); var batch := {}; var mills: Node3D
const SH := {"Hearthhaven": [-196, 1300], "The Singing Stone": [-168, 846], "Mirror Lake": [300, 540], "Amber Vale": [930, 700], "Saltwick": [1290, 1030], "Palm Reach": [1050, 1440], "The Whispering Woods": [-1040, 330], "The Old Ruins": [-790, 1050], "The High Table": [-150, -120], "The Echo Canyons": [1490, -360], "The Cold Pass": [100, -690], "Frostvil": [-280, -1240], "The Crown": [150, -1790], "Shrine Isle": [2240, 1230], "The Hush Fortress": [-2290, -400], "The Drowned Choir": [-2140, 1540], "The Silent Organ": [2280, -1700], "Palm Islet": [1720, 2030], "The Far Spire": [-1240, 2290], "Gull Rock": [-1480, -2130]}
func _ready() -> void: r.seed = 11; build(); flush()
## most things are drawn in crowds; big ones are solid
func put(n: String, x: float, z: float, ry := 0.0, s := 1.0, solid := true, dy := 0.0, y := INF) -> Vector3:
	var p := World.on(x, z, dy) if y == INF else Vector3(x, y, z); var t := Transform3D(Basis(Vector3.UP, ry).scaled(Vector3.ONE * s), p); var k := Vector2i(floori(x / 160.0), floori(z / 160.0)); var key := [n, k]; if not batch.has(key): batch[key] = []
	batch[key].append(t)
	if solid:
		var q := Vector2i(floori(x / 64.0), floori(z / 64.0)); if not solids.has(q): solids[q] = []
		solids[q].append([n, t])
	if n == "lamp": lamps.append(p + Vector3(0, 2.7, 0) + Basis(Vector3.UP, ry) * Vector3(.6, 0, 0))
	return p
func flush() -> void:
	for key in batch:
		var L: Array = batch[key]; var mm := MultiMesh.new(); mm.transform_format = MultiMesh.TRANSFORM_3D; mm.mesh = Kit.mesh(key[0]); mm.instance_count = L.size(); var c := Vector3((key[1].x + .5) * 160, L[0].origin.y, (key[1].y + .5) * 160); for i in L.size(): mm.set_instance_transform(i, Transform3D(L[i].basis, L[i].origin - c))
		var m := MultiMeshInstance3D.new(); m.multimesh = mm; m.position = c; var big: float = Kit.mesh(key[0]).get_aabb().size.length(); m.visibility_range_end = clampf(big * 95.0, 130.0, 6000.0); m.physics_interpolation_mode = Node.PHYSICS_INTERPOLATION_MODE_OFF; if big < 1.6: m.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
		add_child(m)
	batch.clear()
func firm(p: Vector3) -> void:
	var k := Vector2i(floori(p.x / 64.0), floori(p.z / 64.0))
	for j in range(-1, 2):
		for i in range(-1, 2):
			var q := k + Vector2i(i, j); if near.has(q) or not solids.has(q): continue
			var b := StaticBody3D.new(); b.collision_layer = 8; b.collision_mask = 0; for e in solids[q]: var c := CollisionShape3D.new(); c.shape = Kit.tri(e[0]); c.transform = e[1]; b.add_child(c)
			add_child(b); near[q] = b
	for q: Vector2i in near.keys(): if maxi(absi(q.x - k.x), absi(q.y - k.y)) > 3: near[q].queue_free(); near.erase(q)
func things(c: Vector2, rad: float, n: int, L: Array) -> void: for i in n: var a := r.randf() * TAU; var d := sqrt(r.randf()) * rad; drops.append([L[r.randi() % L.size()], Vector2(c.x + cos(a) * d, c.y + sin(a) * d)])
func ring(n: String, c: Vector2, rad: float, k: int, off := 0.0, face_in := true, s := 1.0, jit := 0.0) -> void: for i in k: var a := off + i * TAU / k; put(n, c.x + sin(a) * rad, c.y + cos(a) * rad, a + (PI if face_in else 0.0) + r.randf_range(-jit, jit), s * r.randf_range(1 - jit * .3, 1 + jit * .3))
func village(c: Vector2, pre: String, rings: Array, stalls: int) -> void:
	for q in rings:
		for i in q[1]:
			var a: float = q[2] + i * TAU / q[1] + r.randf_range(-.08, .08)
			var x: float = c.x + sin(a) * q[0]
			var z: float = c.y + cos(a) * q[0]
			if World.under(x, z) == 1 and q[0] > 30: continue
			if World.h(x, z) < .8: continue
			put("%s%d" % [pre, r.randi() % 3], x, z, a + PI + r.randf_range(-.15, .15), 1.15)
			var o: float = a + 7.5 / q[0]
			put("lamp", c.x + sin(o) * (q[0] - 6), c.y + cos(o) * (q[0] - 6), a)
			drops.append(["barrel", Vector2(x + cos(a) * 5.2, z - sin(a) * 5.2)])
			drops.append([["pot", "crate", "pumpkin"][i % 3], Vector2(x - cos(a) * 5.0, z + sin(a) * 5.0)])
			for k in 3:
				if r.randf() < .5: put("fence", c.x + sin(a + .16) * (q[0] + 3 + k * 2.6), c.y + cos(a + .16) * (q[0] + 3 + k * 2.6), a + PI / 2)
	for i in stalls:
		var a := i * TAU / stalls + .5
		put("stall%d" % (i % 3), c.x + sin(a) * 10.5, c.y + cos(a) * 10.5, a + PI)
	put("well", c.x, c.y, .3, 1.2)
func chest(k: String, x: float, z: float, gift: String, n := 1, dy := 0.0) -> void: chests.append([k, World.on(x, z, dy), gift, n, r.randf() * TAU])
func camp(k: String, x: float, z: float, who: Array, gift := "gems", tents := true) -> void:
	camps.append([k, World.on(x, z), who, gift, false]); if tents: put("campfire", x, z); fires.append(World.on(x, z)); put("tent", x + 5, z + 2, -1.8); put("tent", x - 4.4, z + 3.2, 2.0); put("banner", x + 3, z - 4); put("banner", x - 4, z - 3); things(Vector2(x, z), 7, 4, ["crate", "barrel", "pot"])
func P(k: String) -> Vector2: var v: Vector3 = World.places[k]; return Vector2(v.x, v.z)
func build() -> void:
	village(P("home"), "home", [[27, 7, .2], [50, 9, .55]], 4); village(P("amber"), "amberh", [[24, 6, .4], [44, 8, .1]], 3); village(P("seavil"), "sea", [[23, 6, .5], [42, 8, .2]], 3); village(P("frostvil"), "frost", [[23, 6, .3], [40, 7, .7]], 0); things(P("home"), 40, 16, ["pumpkin", "pot", "crate", "barrel", "stone"]); things(P("amber"), 34, 14, ["pumpkin", "pumpkin", "crate"]); things(P("seavil"), 34, 12, ["barrel", "crate", "coconut"]); things(P("frostvil"), 34, 10, ["barrel", "crate", "stone"])
	put("the_songtree", -40, 1010, .4, 1.5); put("the_stone", -190, 820, 2.6, 1.3); ring("menhir0", P("stone"), 17, 7, .2, true, 1.0, .2); ring("menhir2", P("circle"), 22, 9, 0, true, 1.35, .15); ring("menhir1", P("circle"), 11, 5, .3, true, 1.1, .2)
	# docks that run out until the water is deep enough
	for q in [[-70, 1440, 0.0], [1390, 1130, 1.0], [2060, 1190, -1.55], [-2160, -330, .2], [1080, 1640, 0.0], [2170, -1590, -.5], [-420, -870, -2.0]]: dock(Vector2(q[0], q[1]), q[2])
	put("mill", 860, 420, -.6, 1.3); mills = Node3D.new(); mills.add_child(Kit.node("millsail")); mills.position = World.on(860, 420, 12.0) + Basis(Vector3.UP, -.6) * Vector3(0, 0, 4.7); mills.rotation.y = -.6; mills.scale = Vector3.ONE * 1.3; add_child(mills); put("lighthouse", 1392, 1010, .9, 1.4)
	for q in [["lookout", 300, 1120], ["w1", -520, 700], ["w2", 620, 240], ["w3", -1420, 640], ["w4", -20, -420], ["w5", 1250, 260], ["w6", -640, -1180], ["w7", 700, 1240]]: put("watchtower", q[1], q[2], r.randf() * TAU, 1.0); chest("top_" + q[0], q[1] + .6, q[2], "gems", 8, 9.25)
	for c in ["ruins", "shrine", "warden", "darach"]: var o := P(c); ring("pillar", o, 15, 8, .1, true, 1.0, .1); ring("pillarb", o, 21, 6, .5, true, 1.0, .5); ring("arch", o, 19, 3, .9, true, 1.15); ring("ruinwall", o, 26, 7, .3, true, 1.1, .4)
	put("rockarch", 1420, -90, .5, 1.7, true, -2); put("rockarch", 1610, -420, 2.0, 1.4, true, -2); put("rockarch", 1300, -330, 1.2, 1.2, true, -2); put("wreck", 1235, 1560, .8, 1.5); put("wreck", -1560, 1180, 2.2, 1.5); put("wreck", -2090, 1500, .3, 1.5); put("wreck", 1880, 2100, 1.1, 1.5); for i in 9: var a := i * .7; put("icespire", -620 + sin(a) * (165 + i * 6), -1500 + cos(a) * (140 + i * 5), a, r.randf_range(.8, 1.7))
	fortress(); put("organ", 2330, -1880, 2.7, 1.55, true, 5); ring("banner", P("organ"), 56, 12, 0, true, 1.4)
	ring("pillar", P("peak"), 11, 8, 0, true, 1.0); for k in SH: var q: Array = SH[k]; put("shrine", q[0], q[1], 0, 1.0, true, .1); shrines.append([k, World.on(q[0], q[1], .5)])
	bridges(); treasure(); foes()
func dock(at: Vector2, yaw: float) -> void:
	var d := Vector2(sin(yaw), cos(yaw)); var p := at
	for i in 60:
		if World.h(p.x, p.y) < 1.3: break
		p += d * 2
	var n := 0; for i in 16: var q := p + d * (i * 3.86 - 3); put("dock", q.x, q.y, yaw, 1.0, true, 0, 1.25); n = i; if World.h(q.x, q.y) < -4.2 and i > 5: break
	var e := p + d * (n * 3.86 + 2.5); docks.append([Vector3(e.x, 0, e.y), yaw]); put("lamp", p.x + d.y * 1.7, p.y - d.x * 1.7, yaw); things(p, 3, 3, ["barrel", "crate"])
var docks := []
func fortress() -> void:
	var c := P("fortress"); var y := World.h(c.x, c.y); var S := 5
	for s in 4:
		var a := s * PI / 2; var b := Basis(Vector3.UP, a)
		for i in S * 2 + 1:
			var q := b * Vector3((i - S) * 10.0 * 1.2, 0, 62); if s == 0 and i == S: put("fgate", c.x + q.x, c.y + q.z, a, 1.2, true, 0, y); continue
			put("fwall", c.x + q.x, c.y + q.z, a, 1.2, true, 0, y)
		var k := b * Vector3(63, 0, 63); put("ftower", c.x + k.x, c.y + k.z, a, 1.4, true, 0, y)
	put("fkeep", c.x, c.y - 22, 0, 1.35, true, 0, y); ring("banner", c, 30, 10, 0, true, 1.3); things(c, 45, 22, ["crate", "barrel", "crate", "pot"])
func bridges() -> void:
	for rd in World.info.roads:
		var L: Array = rd[2]
		var i := 2
		while i < L.size() - 2:
			if World.lake(L[i][0], L[i][1]):
				var a := i
				while i < L.size() - 2 and World.lake(L[i][0], L[i][1]): i += 1
				var p := Vector2(L[maxi(a - 1, 0)][0], L[maxi(a - 1, 0)][1]); var q := Vector2(L[i][0], L[i][1]); var m := (p + q) * .5; var ln := p.distance_to(q) + 5; var h := maxf(World.h(p.x, p.y), World.h(q.x, q.y))
				var t := Transform3D(Basis(Vector3.UP, atan2(q.x - p.x, q.y - p.y)).scaled_local(Vector3(1.4, 1.2, maxf(ln / 12.0, .9))), Vector3(m.x, h - .15, m.y))
				var key := ["bridge", Vector2i(floori(m.x / 160), floori(m.y / 160))]
				if not batch.has(key): batch[key] = []
				batch[key].append(t)
				var g := Vector2i(floori(m.x / 64), floori(m.y / 64))
				if not solids.has(g): solids[g] = []
				solids[g].append(["bridge", t])
			i += 1
func treasure() -> void:
	for q in [["t1", -188, 832, "gems", 12], ["t2", -34, 1022, "shard", 4], ["t3", -1088, 668, "axe", 1], ["t4", -812, 1006, "vessel", 1], ["t5", 330, 200, "gems", 25], ["t6", -188, -158, "vessel", 1], ["t7", 1522, -300, "spear", 1], ["t8", 1625, -455, "gems", 20], ["t9", -606, -1452, "vessel", 1], ["t10", 138, -1812, "blade", 1], ["t11", 2286, 1176, "vessel", 1], ["t12", -2330, -600, "hammer", 1], ["t13", 1752, 2054, "gems", 40], ["t14", -1252, 2302, "vessel", 1], ["t15", -1502, -2152, "gems", 40], ["t16", -2148, 1562, "tide", 1], ["t17", 980, 600, "gems", 10], ["t18", 1010, 1500, "gems", 12], ["t19", -905, 172, "gems", 15], ["t20", 90, 1700, "gems", 25], ["t21", 640, 1500, "gems", 25], ["t22", -900, 1500, "vessel", 1], ["t23", 1390, 1003, "gems", 12], ["t24", 60, -700, "gems", 12], ["t25", 420, -80, "gems", 12], ["t26", -1500, 300, "gems", 14], ["t27", 1700, -120, "gems", 18], ["t28", 480, -1500, "gems", 18], ["t29", -300, -1700, "gems", 18], ["t30", 2180, 1260, "gems", 14]]: chest(q[0], q[1], q[2], q[3], q[4])
func foes() -> void:
	for q in [["c1", -420, 900, "husk husk"], ["c2", 120, 660, "husk husk wisp"], ["c3", -700, 560, "husk husk husk"], ["c4", -1200, 720, "husk wisp husk"], ["c5", -1150, 240, "husk husk sentry"], ["c6", 540, 640, "husk husk wisp"], ["c7", 1150, 420, "husk husk sentry"], ["c8", 1240, 780, "husk husk wisp"], ["c9", 760, 1420, "husk husk"], ["c10", -330, -60, "sentry husk husk"], ["c11", 180, -330, "sentry sentry"], ["c12", 1400, -480, "sentry husk husk wisp"], ["c13", 1660, -230, "sentry sentry husk"], ["c14", -120, -1020, "husk husk sentry"], ["c15", -760, -1300, "sentry wisp husk"], ["c16", 350, -1350, "sentry sentry wisp"], ["c17", 2330, 1100, "sentry husk husk"], ["c18", 1790, 2010, "husk husk husk"], ["c19", -1470, -2110, "sentry sentry wisp"], ["c20", 520, -250, "husk wisp wisp"], ["c21", -600, 1230, "husk husk"]]: camp(q[0], q[1], q[2], Array(str(q[3]).split(" ")))
	var f := P("fortress"); for q in [[-30, 30], [30, 30], [-34, -10], [34, -10], [0, 40], [-14, 8], [16, 6]]: camp("f%d_%d" % [q[0], q[1]], f.x + q[0], f.y + q[1], ["sentry"], "", false)
	camp("warden", -1330, 420, ["warden"], "", false); camp("maestro", 2300, -1838, ["maestro"], "", false)
	for q in [[1520, -260, 60, 90], [1440, -400, 40, 80], [2330, -1960, 60, 120], [90, 130, 26, 150]]: Game.updrafts.append([World.on(q[0], q[1]), float(q[2]), float(q[3])])
func _process(dt: float) -> void:
	if mills: mills.get_child(0).rotation.z += dt * .5
func step(p: Vector3) -> void: firm(p)

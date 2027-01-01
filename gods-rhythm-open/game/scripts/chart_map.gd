class_name ChartMap extends RefCounted
## The map: the painted chart below, sharp houses and trees when one looks closely, and on it signs with names. Tap a sign and it says what it is.
const LO := .42; const HI := 26.0; const GROUPS := [["goal", "Your task"], ["shrine", "Shrines (travel)"], ["town", "Villages"], ["people", "People"], ["find", "Things to do"], ["camp", "Silent camps"], ["chest", "Treasure"], ["land", "Landmarks"], ["dock", "Docks, bridges"]]
const COL := {"goal": Color(.93, .36, .16), "shrine": Color(.93, .70, .22), "town": Color(.72, .32, .20), "people": Color(.24, .50, .72), "find": Color(.86, .46, .14), "camp": Color(.42, .32, .52), "chest": Color(.62, .40, .14), "land": Color(.20, .48, .42), "dock": Color(.42, .30, .20)}
const LANDS := [["The Singing Meadow", -330, 960], ["The Whispering Woods", -1060, 560], ["The High Table", 60, -230], ["Amber Vale", 780, 560], ["Palm Reach", 1080, 1500], ["The Echo Canyons", 1540, -250], ["Frostcrown", -250, -1560], ["Shrine Isle", 2280, 1060], ["The Drowned Choir", -2150, 1660], ["Palm Islet", 1750, 2150], ["The Far Spire", -1250, 2400], ["Gull Rock", -1500, -2050]]
const WHAT := {"rest": ["Resting place", "A bench and a fire. Sit down and your life and wind are full again."], "farm": ["Homestead", "People live out here. They sell useful things."], "echo": ["A memory", "Something happened here long ago. Stand still and listen."], "chime": ["Singing stones", "Strike the stones in the order in which they sing."], "race": ["Wind run", "Run through the rings before the wind gets there."], "hare": ["Glimmerhare", "Follow it. It knows where something is hidden."], "wagon": ["Wrecked cart", "Silent ones guard what was left behind."]}
const ROOF := [Color(.74, .38, .24), Color(.81, .53, .23), Color(.34, .52, .62), Color(.59, .65, .77), Color(.44, .35, .49)]; const LEAF := [Color(.44, .62, .33), Color(.53, .67, .31), Color(.24, .43, .33), Color(.47, .61, .48), Color(.84, .62, .24), Color(.81, .38, .23), Color(.87, .57, .67), Color(.60, .50, .81), Color(.84, .89, .93), Color(.77, .29, .35)]
var h: Control; var things := PackedFloat32Array(); var trees := PackedFloat32Array(); var grid := {}; var sheets := {}; var items := []; var pick := {}; var off := {}; var legend := true; var shown := []; var t := 0.0; var used: Array[Rect2] = []
func _init(hud: Control) -> void: h = hud
func open() -> void:
	if things.is_empty():
		var b := FileAccess.get_file_as_bytes("res://world/things.bin"); var n := b.decode_u32(0); var J: Dictionary = JSON.parse_string(b.slice(4, 4 + n).get_string_from_utf8()); var o := 4 + n + posmod(-n, 4); things = b.slice(o, o + int(J.n) * 28).to_float32_array(); trees = b.slice(o + int(J.n) * 28).to_float32_array()
		for i in int(J.t):
			var k := Vector2i(floori(trees[i * 5] / 64.0), floori(trees[i * 5 + 1] / 64.0)); if not grid.has(k): grid[k] = PackedInt32Array()
			grid[k].append(i)
	h.mapo = Vector2.ZERO; h.mapz = 3.2; pick = {}; legend = h.size.x > 900; collect()
func close() -> void: sheets.clear()
func scale() -> float: return h.mapz * h.size.y / 1536.0 * .4   # points of the screen to a metre
func zoom(k: float, at: Vector2) -> void: var z := clampf(h.mapz * k, LO, HI); var r: float = z / h.mapz; h.mapz = z; h.mapo = (at - h.size * .5) * (1.0 - r) + h.mapo * r
func add(g: String, p: Vector3, n: String, d: String, z := 0.0, gl := "", pr := 5, ex := {}) -> void: var e := {"g": g, "p": p, "n": n, "d": d, "z": z, "gl": gl, "pr": pr}; e.merge(ex); items.append(e)
func at_(k: String) -> Vector3: var v = World.places[k]; return Vector3(v.x, v.y, v.z)
func collect() -> void:
	items.clear(); var P = Game.main.places; var g: Vector3 = Game.story.goal_at(); if g != Vector3.INF: add("goal", g, "Your task", Keys.say(Game.story.now[0]), 0.0, "goal", 0)
	for s in P.shrines: var on := Game.flag("shr_" + s[0]); add("shrine", s[1], s[0] + " shrine", "Awake. Asa knows its song: play it from anywhere, and a way opens." if on else "Still asleep. Walk there and wake it, then you can travel to it.", 0.0, "shrine", 1, {"s": s, "on": on})
	for q in [["Hearthhaven", "home", "Your home village. Marigold, Old Teodor and Pip live here."], ["Amber", "amber", "A farming village among golden trees."], ["Saltwick", "seavil", "The harbour village. The Captain and her crew know the sea."], ["Frostvil", "frostvil", "The village in the snow."]]: add("town", at_(q[1]), q[0] if q[0] != "Amber" else "Amber village", q[2].replace("her crew", "the crew"), 0.0, "home", 1)
	for k in Game.folk: var f = Game.folk[k]; if is_instance_valid(f) and not f.hid and f.global_position.y > -50 and f.global_position.y < 900: add("people", f.global_position, f.nm, "Go to them and talk.", 4.0, "face", 3, {"nm": f.nm})
	var W2 = Game.main.wilds
	for q in W2.S:
		if q.t == "shard": continue
		var seen := Game.flag("wm_" + q.k); var ok: bool = W2.done(q)
		if q.t.begins_with("q_"):
			if seen: var D: Dictionary = W2.Q[q.t]; add("find", q.p, D.n, "You helped. All is well here." if ok else D.do + "." if W2.active(q) else "Needs help. Talk to them.", 1.6, "ask", 2, {"ok": ok})
		elif seen: add("find", q.p, WHAT[q.t][0], WHAT[q.t][1] if not ok or q.t in ["rest", "farm"] else "Done. Its verse is yours.", 1.6 if not ok else 3.0, q.t, 4, {"ok": ok and q.t not in ["rest", "farm"]})
		elif q.t in ["rest", "farm"]: add("find", q.p, "Smoke in the distance", "Somebody has lit a fire here. Go and see.", 2.6, "ask", 6)
	var X = Game.main.wrath; for k in X.open_: add("land", X.rifts[k].p, "Opened ground", "The quake tore the land apart. Climb down: there is something at the bottom." if not Game.flag("rs_%d" % k) else "You have been down there.", 0.8, "rift", 2, {"ok": Game.flag("rs_%d" % k)})
	for k in X.ruins(): add("town", X.houses[int(k)].p, "Ruined home", "The storm broke it. Bring wood and help to build it up again.", 0.8, "home", 1)
	if W2.star and W2.star.get("n"): add("goal", W2.star.p, "Fallen star", "Be quick, before its light fades.", 0.0, "star", 0)
	for c in P.camps: if c[2].size() > 1: var ok := Game.flag("camp_" + c[0]); add("camp", c[1], "Freed camp" if ok else "Silent camp", "These people remember their song again." if ok else "Silent ones stand here. Strike them in time and they wake up.", 1.3, "camp", 5, {"ok": ok})
	if Game.flag("see"): for c in P.chests: if not Game.flag("ch_" + c[0]): add("chest", c[1], "Treasure", "Something is hidden here.", 1.4, "chest", 4)
	add("land", Sanctuary.ground(), "The Sanctuary", "A house of prayer, deep in the woods. Kneel in its middle and pray: you are made whole, and shown the way.", 0.0, "shrine", 1, {"ok": Game.flag("sanct")})
	for q in [["The Singing Stone", "stone", "It sings half a song and waits for the other half.", 1.0], ["The Song Tree", "songtree", "The great tree whose leaves have every colour.", 1.0], ["The Stone Circle", "circle", "Old standing stones on the High Table.", 1.0], ["The Old Ruins", "ruins", "Nobody knows who lived here.", .9], ["Mirror Lake", "lake", "So still that the sky lies in it.", .8], ["The Great Falls", "falls", "The river drops from the High Table.", 1.2], ["The Mill", "mill", "Its sails turn all day.", 1.3], ["The Lookout", "lookout", "Climb up and you see half the island.", 1.2], ["The Cave", "cave", "Dark, and larger than it looks.", 1.3], ["The Cold Pass", "pass_", "The way north, into the snow.", .8], ["The Frozen Lake", "icelake", "Something glows under the ice.", .8], ["The Crown", "peak", "The highest mountain of the isles.", .7], ["The Hush Fortress", "fortress", "The songs are locked up in here.", 0.0], ["The Silent Organ", "organ", "The Maestro waits here.", 0.0], ["The Rock Arch", "arch", "The wind cut a gate into the cliff.", 1.4]]: if World.places.has(q[1]): add("land", at_(q[1]), q[0], q[2], q[3], "land", 3)
	for d in P.docks: add("dock", d[0], "Dock", "Boats land here.", 1.8, "dock", 6)
	for s in P.spans: add("dock", (s[0] + s[1]) * .5, "Bridge", "The way across.", 2.4, "dock", 7)
	if Game.boat: add("dock", Game.boat.global_position, "The Merry Refrain", "Your boat.", 0.6, "boat", 2)
	if Game.horse and Game.flag("darach"): add("people", Game.horse.global_position, "Darach", "Your horse. Call, and he comes.", 0.6, "face", 2, {"nm": "Darach"})
func pt(w: Vector3) -> Vector2: return h.map_pt(w)
func tex(k: String) -> Texture2D: # the close sheets are fetched while he looks, never all at once
	if sheets.has(k): return sheets[k]
	var f := "res://tex/chart/%s.webp" % k; var s := ResourceLoader.load_threaded_get_status(f); if s == ResourceLoader.THREAD_LOAD_LOADED: sheets[k] = ResourceLoader.load_threaded_get(f); return sheets[k]
	if s == ResourceLoader.THREAD_LOAD_INVALID_RESOURCE: ResourceLoader.load_threaded_request(f)
	return null
func quad(p: Vector2, a: float, w: float, d: float, s: float) -> PackedVector2Array: var x := Vector2(cos(a), sin(a)) * w * s * .5; var y := Vector2(-sin(a), cos(a)) * d * s * .5; return PackedVector2Array([p - x - y, p + x - y, p + x + y, p - x + y])
func close_up(s: float) -> void: # from near by everything is drawn afresh, sharp at any size
	var a: Vector3 = h.map_at(Vector2.ZERO); var b: Vector3 = h.map_at(h.size); var m := 14.0
	if s > 1.45:
		for j in range(floori((a.z - m) / 64.0), floori((b.z + m) / 64.0) + 1):
			for i in range(floori((a.x - m) / 64.0), floori((b.x + m) / 64.0) + 1):
				for q in grid.get(Vector2i(i, j), []):
						var o: int = q * 5; var x := trees[o]; var z := trees[o + 1]; if x < a.x - m or x > b.x + m or z < a.z - m or z > b.z + m: continue
						var f := int(trees[o + 3]); var r: float = [3.3, 2.5, 2.5, 2.3, 1.2, 1.1, .9, 5.0, 1.3][f] * trees[o + 2] * s; if r < 1.5: continue
						var p := pt(Vector3(x, 0, z)); var c: Color = LEAF[int(trees[o + 4])] if f in [0, 5] else [Color.WHITE, Color(.23, .41, .31), Color(.80, .87, .91), Color(.44, .63, .29), Color(.4, .33, .25), Color.WHITE, Color(.55, .52, .54), Color(.55, .52, .54), Color(.55, .80, .92)][f]
						h.disc(p + Vector2(.42, .46) * r, r * 1.12, Color(.08, .11, .06, .38))
						if f in [1, 2, 3]:
							var L := PackedVector2Array(); for k in 14: L.append(p + Vector2.from_angle(k * PI / 7.0 + q) * r * (1.12 if k % 2 == 0 else .66))
							h.draw_colored_polygon(L, c.darkened(.18))
							var L2 := PackedVector2Array(); for k in 14: L2.append(p + Vector2(-.10, -.12) * r + Vector2.from_angle(k * PI / 7.0 + q + .22) * r * (.72 if k % 2 == 0 else .40))
							h.draw_colored_polygon(L2, c.lightened(.16))
						else: h.disc(p, r * 1.1, c.darkened(.38)); h.disc(p + Vector2(-.10, -.12) * r, r * .92, c); h.disc(p + Vector2(-.30, -.34) * r, r * .50, c.lightened(.24)); if r > 9 and f in [0, 5]: for k in 5: h.disc(p + Vector2.from_angle(k * 1.257 + q) * r * .58, r * .30, Color(c.lightened(.12 if k > 2 else 0.0), .85))
	for i in range(0, things.size(), 7):
		var x := things[i + 1]; var z := things[i + 2]; if x < a.x - 40 or x > b.x + 40 or z < a.z - 40 or z > b.z + 40: continue
		var k := int(things[i]); var p := pt(Vector3(x, 0, z)); var an := things[i + 3]; var w := things[i + 4]; var d := things[i + 5]
		if k == 0:
			var c: Color = ROOF[int(things[i + 6])]; h.draw_colored_polygon(quad(p + Vector2(1.6, 1.8) * s, an, w, d, s), Color(.08, .07, .05, .45)); var Q := quad(p, an, w, d, s); h.draw_colored_polygon(Q, c.darkened(.26)); var m1 := (Q[0] + Q[3]) * .5; var m2 := (Q[1] + Q[2]) * .5; h.draw_colored_polygon(PackedVector2Array([Q[0], Q[1], m2, m1]), c.lightened(.10))
			for n in 4: var u := (n + 1) / 5.0; h.draw_line(Q[0].lerp(m1, u), Q[1].lerp(m2, u), Color(c.darkened(.22), .7), 1.2, true); h.draw_line(Q[3].lerp(m1, u), Q[2].lerp(m2, u), Color(c.darkened(.45), .7), 1.2, true)
			h.draw_line(m1, m2, c.lightened(.35), 2.0, true); var R := Q.duplicate(); R.append(Q[0]); h.draw_polyline(R, Color(.17, .08, .04), 1.8, true); h.draw_rect(Rect2(m1.lerp(m2, .72) - Vector2(1, 1) * s * .6, Vector2(1.2, 1.2) * s), Color(.42, .38, .38))
		elif k in [1, 2]:
			var Q := quad(p, an, w, d, s); h.draw_colored_polygon(Q, Color(.60, .43, .26)); var lng := w > d; var n := int(maxf(w, d) / 1.2)
			for e in n: var u := e / float(n); h.draw_line(Q[0].lerp(Q[1] if lng else Q[3], u), Q[3].lerp(Q[2], u) if lng else Q[1].lerp(Q[2], u), Color(.34, .21, .11, .8), 1.2)
			var R := Q.duplicate(); R.append(Q[0]); h.draw_polyline(R, Color(.22, .12, .05), 1.8, true)
		elif k == 3: var Q := quad(p, an, maxf(w, d), .3, s); h.draw_line((Q[0] + Q[3]) * .5, (Q[1] + Q[2]) * .5, Color(.36, .23, .13), maxf(1.6, .35 * s), true)
		elif k == 5:
			var Q := quad(p, an, w, d, s); for e in 6: var u := e / 6.0; var v := (e + 1) / 6.0; h.draw_colored_polygon(PackedVector2Array([Q[0].lerp(Q[1], u), Q[0].lerp(Q[1], v), Q[3].lerp(Q[2], v), Q[3].lerp(Q[2], u)]), Color(.84, .24, .20) if e % 2 else Color(.97, .94, .88))
		elif k == 6: h.disc(p, 1.3 * s, Color(.35, .33, .36)); h.disc(p, .85 * s, Color(.20, .45, .62))
		elif k == 10: h.disc(p, .9 * s, Color(.25, .16, .10)); h.disc(p, .55 * s, Color(1, .62, .2))
func fold_label(n: String, p: Vector2, sz: int, c: Color, f: Font, must := false) -> bool: # writes a name where nothing is written yet
	var w: float = h.wid(n, sz, f)
	for q in [Vector2(-w * .5, 34), Vector2(24, 9), Vector2(-w - 24, 9), Vector2(-w * .5, -24)]:
		var r := Rect2(p + q - Vector2(3, sz * .82), Vector2(w + 6, sz * 1.08)); var ok := true; for u in used: if u.intersects(r): ok = false; break
		if ok or must: used.append(r); h.txt(n, p + q, sz, c, f, 0, 9); return true
	return false
func sign_(e: Dictionary, p: Vector2, r: float) -> void:
	var c: Color = COL[e.g]; if e.get("ok", false): c = c.lerp(Color(.45, .58, .42), .75)
	if e.g == "shrine" and not e.on: c = Color(.42, .42, .48)
	var on: bool = pick == e; if on: h.disc(p, r * 1.9 + 3 * sin(t * 5), Color(1, .9, .5, .45))
	h.disc(p + Vector2(1.5, 2.5), r * 1.22, Color(0, 0, 0, .35)); h.disc(p, r * 1.22, Color(.13, .06, .04)); h.disc(p, r * 1.08, Color(1, .94, .80)); h.disc(p, r * .92, c); var g: String = e.gl; var w := Color(1, .98, .92); var s := r / 11.0
	match g:
		"goal": for z in [[9.0, w], [5.0, c]]: h.wedge(PackedVector2Array([p + Vector2(0, -z[0]) * s, p + Vector2(z[0] * .8, 0) * s, p + Vector2(0, z[0]) * s, p + Vector2(-z[0] * .8, 0) * s]), z[1])
		"star": for a in 2: var u := Vector2(0, 9 * s).rotated(a * PI / 2); var v := u.orthogonal() * .28; h.wedge(PackedVector2Array([p + u, p + v, p - u, p - v]), w)
		"shrine": h.strokes([-5, 7, 5, 7], p, w, s); h.strokes([-3, 6, -3, -2], p, w, s); h.strokes([3, 6, 3, -2], p, w, s); h.strokes([-6, -2, 0, -8, 6, -2, -6, -2], p, w, s)
		"camp": h.strokes([-7, 6, 0, -7, 7, 6, -7, 6], p, w, s); h.strokes([0, -1, 0, 6], p, w, s)
		"chest": h.strokes([-7, 6, -7, -2, -4, -6, 4, -6, 7, -2, 7, 6, -7, 6], p, w, s); h.strokes([-7, -1, 7, -1], p, w, s); h.disc(p + Vector2(0, 1) * s, 2.2 * s, w)
		"land": h.strokes([-8, 6, -2, -6, 1, 0, 4, -4, 8, 6, -8, 6], p, w, s)
		"dock": h.strokes([-7, 0, 7, 0], p, w, s); h.strokes([-5, 0, -5, 6], p, w, s); h.strokes([0, 0, 0, 6], p, w, s); h.strokes([5, 0, 5, 6], p, w, s)
		"boat": h.strokes([-7, 3, 7, 3, 4, 7, -4, 7, -7, 3], p, w, s); h.strokes([0, 3, 0, -8, 6, 1, 0, 1], p, w, s)
		"face":
			if h.ma.has(e.nm): h.img(e.nm, p, r / 46.0)
			else: h.disc(p + Vector2(0, -3) * s, 3.4 * s, w); h.disc(p + Vector2(0, 5) * s, 5.4 * s, w)
		_: h.glyph(g, p, w, s)
	if e.get("ok", false): var q := p + Vector2(r * .8, r * .7); h.disc(q, r * .62, Color(.10, .22, .08)); h.draw_polyline(PackedVector2Array([q + Vector2(-4, 0) * s, q + Vector2(-1, 3) * s, q + Vector2(4, -3) * s]), Color(.7, 1, .6), 2.6 * s, true)
func draw() -> void:
	t = h.t; var S := h.size; var s := scale(); used.clear(); shown.clear(); h.draw_rect(Rect2(Vector2.ZERO, S), Color(.37, .47, .57)); var a := pt(Vector3(-3072, 0, -3072)); var b := pt(Vector3(3072, 0, 3072)); h.draw_texture_rect(h.chart, Rect2(a, b - a), false); var view := Rect2(Vector2.ZERO, S)
	if h.mapz > 1.7: for j in 3: for i in 3: var r := Rect2(a + (b - a) / 3.0 * Vector2(i, j), (b - a) / 3.0); if r.intersects(view): var T := tex("chart_%d_%d" % [i, j]); if T: h.draw_texture_rect(T, r, false)
	if s > 1.05: close_up(s)
	# the way to his task
	var GP: PackedVector2Array = Game.main.guide.P
	if GP.size() > 1 and not off.has("goal") and Game.main.guide.goal.distance_to(Game.story.goal_at()) < 8:
		var L := PackedVector2Array(); for i in range(Game.main.guide.at_, GP.size(), 2): L.append(pt(Vector3(GP[i].x, 0, GP[i].y)))
		if L.size() > 1: var run := 0.0; for i in L.size() - 1: var d := L[i].distance_to(L[i + 1]); run += d; if fmod(run - t * 26.0 + 9000.0, 26.0) < 15.0: h.draw_line(L[i], L[i + 1], Color(.22, .08, .03, .9), 7.0, true); h.draw_line(L[i], L[i + 1], Color(1, .80, .34), 4.0, true)
	# names of the lands, large and pale from far off, gone from near by
	var la := (1.0 - smoothstep(3.5, 7.0, h.mapz)); if la > .02: for n in LANDS: var q := pt(Vector3(n[1], 0, n[2])); var sz := int(clampf(22 + 7 * h.mapz, 22, 44)); used.append(Rect2(q - Vector2(h.wid(n[0], sz, h.fu) * .5, sz), Vector2(h.wid(n[0], sz, h.fu), sz * 1.2))); h.txt(n[0], q, sz, Color(1, .97, .86, la), h.fu, 1, 9)
	var V := items.filter(func(e): return not off.has(e.g) and h.mapz >= e.z and view.grow(-6).has_point(pt(e.p)) and pt(e.p).y > 74.0); V.sort_custom(func(x, y): return x.pr > y.pr); var R := clampf(11.0 + h.mapz * .9, 12.0, 19.0)
	for e in V: var p := pt(e.p); sign_(e, p, R * (1.15 if e.pr < 2 else 1.0)); shown.append([p, e]); used.append(Rect2(p - Vector2(R, R), Vector2(R, R) * 2))
	used.append(Rect2(pt(Game.hero.global_position) - Vector2(44, 40), Vector2(88, 100))); V.reverse(); var most := 26; for e in V: if e.pr <= 1 or h.mapz > e.z * 1.25 + .5: if most > 0 and e.g != "goal" and (e.g != "shrine" or h.mapz > 2.0): if fold_label(e.n, pt(e.p), 24 if e.pr > 2 else 28, Color(1, .98, .90), h.fb): most -= 1
	if s > 1.6: for d in Game.main.places.doors: var p := pt(d.p); if view.has_point(p) and s > 2.4 or d.id == "asa" and view.has_point(p): fold_label({"asa": "Asa's home", "kitchen": "Kitchen", "workshop": "Workshop", "hut": "Cottage"}.get(d.id, "House"), p + Vector2(0, -8), 22, Color(1, .92, .74), h.fb)
	me(); frame(S, s)
func me() -> void:
	var p := pt(Game.hero.global_position); var f := Vector2(sin(Game.hero.face), cos(Game.hero.face)); var k := fmod(t * .7, 1.0); h.arc(p, 26 + k * 34, 0, TAU, 44, Color(.35, .85, 1, 1.0 - k), 4, true); h.draw_colored_polygon(PackedVector2Array([p + f * 50, p + f * 27 + f.orthogonal() * 14, p + f * 27 - f.orthogonal() * 14]), Color(.06, .10, .20)); h.draw_colored_polygon(PackedVector2Array([p + f * 46, p + f * 29 + f.orthogonal() * 10, p + f * 29 - f.orthogonal() * 10]), Color(.45, .90, 1)); h.disc(p, 28, Color(.06, .10, .20)); h.disc(p, 25.5, Color(.45, .90, 1)); h.img("Asa", p, .27); h.txt("You", p + Vector2(0, 52), 26, Color(.72, .95, 1), h.fb, 1, 9)
func frame(S: Vector2, s: float) -> void:
	h.draw_rect(Rect2(0, 0, S.x, 64), Color(.06, .045, .10, .92)); h.draw_rect(Rect2(0, 63, S.x, 2.5), h.GOLD); h.txt("Map of the Isles", Vector2(S.x * .5, 45), 36, h.GOLD, h.fc, 1, 6); h.button("close", "Close", Rect2(S.x - 158, 8, 146, 48), 26); h.button("m_key", "Hide key" if legend else "Show key", Rect2(12, 8, 176, 48), 24)
	var x := S.x - 74.0
	for q in [["m_in", "+", S.y - 250], ["m_out", "-", S.y - 184], ["m_me", "", S.y - 118]]:
		var r := Rect2(x, q[2], 58, 58); h.hot(q[0], r); h.board(r)
		if q[1]: h.txt(q[1], r.get_center() + Vector2(0, 15), 46, Color(1, .95, .8), h.fc, 1, 0)
		else: h.arc(r.get_center(), 13, 0, TAU, 26, Color(.55, .92, 1), 4, true); h.disc(r.get_center(), 6, Color(.55, .92, 1))
	var m := 1000.0; for q in [5.0, 10.0, 20.0, 50.0, 100.0, 200.0, 500.0, 1000.0]: if q * s > 80.0: m = q; break
	var o := Vector2(S.x - 100 - m * s, S.y - 24); h.draw_line(o, o + Vector2(m * s, 0), Color(0, 0, 0, .8), 9); h.draw_line(o, o + Vector2(m * s, 0), Color(1, .97, .86), 5); h.txt("%d m" % m, o + Vector2(m * s * .5, -12), 24, Color(1, .98, .9), h.fb, 1, 8); var n := Vector2(S.x - 45, 112); h.disc(n, 29, Color(.06, .045, .10, .9)); h.wedge(PackedVector2Array([n + Vector2(0, -22), n + Vector2(8, 4), n + Vector2(-8, 4)]), Color(.95, .35, .25)); h.txt("N", n + Vector2(0, 23), 21, Color(1, .97, .88), h.fc, 1, 0)
	if legend:
		var y := 78.0; h.board(Rect2(12, y, 268, GROUPS.size() * 42 + 14))
		for q in GROUPS:
			var r := Rect2(16, y + 7, 260, 42); h.hot("mg_" + q[0], r); var on := not off.has(q[0]); var p := Vector2(44, y + 28); sign_({"g": q[0], "gl": {"goal": "goal", "shrine": "shrine", "town": "home", "people": "face", "find": "ask", "camp": "camp", "chest": "chest", "land": "land", "dock": "dock"}[q[0]], "on": true, "nm": ""}, p, 13.5); h.txt(q[1], Vector2(70, y + 37), 25, Color(1, .97, .88) if on else Color(.62, .60, .62), h.fb, 0, 0); if not on: h.draw_rect(r, Color(.065, .05, .105, .60)); h.draw_line(Vector2(66, y + 29), Vector2(70 + h.wid(q[1], 25, h.fb), y + 29), Color(.8, .7, .6), 2)
			y += 42
	if pick: # what it is
		var w := minf(S.x - 200, 780.0); var L: Array = h.fold(pick.d, 28, w - 60); var go: bool = pick.g == "shrine" and pick.on; var hh := 78.0 + L.size() * 34; var r := Rect2((S.x - w) * .5 - 20, S.y - hh - 16, w, hh); h.board(r); var c: Color = COL[pick.g]; h.draw_rect(Rect2(r.position, Vector2(8, hh)), c); h.txt(pick.n, r.position + Vector2(30, 42), 34, Color(1, .86, .50), h.fc, 0, 0); var d := Vector2(pick.p.x - Game.hero.global_position.x, pick.p.z - Game.hero.global_position.z).length(); h.txt("%d m away" % d if d < 1000 else "%.1f km away" % (d / 1000.0), Vector2(r.end.x - (24 if not go else 232), r.position.y + 40), 25, Color(.75, .92, 1), h.fb, 2, 0); for i in L.size(): h.txt(L[i], r.position + Vector2(30, 78 + i * 34), 28, Color(1, .97, .90), h.fb, 0, 0)
		if go: h.button("m_go", "Travel", Rect2(r.end.x - 208, r.position.y + 10, 192, 54), 30)
	else: h.txt("Tap a sign to see what it is. Pinch to zoom, drag to look around." if Keys.mode == "touch" else "Click a sign to see what it is. Wheel to zoom, drag to look around." if Keys.mode == "key" else "Stick: look around.  Right stick: zoom.  %s: choose what is in the middle." % Keys.name_of("jump"), Vector2(S.x * .5, S.y - 20), 26, Color(1, .98, .9), h.fb, 1, 9)
	if Keys.mode == "pad": var c := S * .5; h.arc(c, 15, 0, TAU, 30, Color(0, 0, 0, .7), 6, true); h.arc(c, 15, 0, TAU, 30, Color(1, .95, .7), 3, true); h.disc(c, 3, Color(1, .95, .7))
func tap(p: Vector2, r := 34.0) -> void:
	var b := {}; var bd := r; for q in shown: var d: float = q[0].distance_to(p) + q[1].pr * 1.5; if d < bd: bd = d; b = q[1]
	if b and b == pick and b.g == "shrine" and b.on and Keys.mode == "pad": go(); return
	pick = b; if b: Snd.play("ui_select_1", -6)
func go() -> void: if pick and pick.g == "shrine": h.travel(pick.s)
func press(k: String) -> void:
	if k == "m_in": zoom(1.5, h.size * .5)
	elif k == "m_out": zoom(1.0 / 1.5, h.size * .5)
	elif k == "m_me": h.mapo = Vector2.ZERO; h.mapz = maxf(h.mapz, 4.0)
	elif k == "m_key": legend = not legend
	elif k == "m_go": go()
	elif k.begins_with("mg_"):
		var g := k.substr(3)
		if off.has(g): off.erase(g)
		else: off[g] = 1

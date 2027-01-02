extends Node3D
## What lies between the villages: people with a trouble of their own, memories, singing stones, runs, hares, wrecked carts, falling stars. Every one of them gives back a verse of the Great Song.
var S := []; var by := {}; var live := {}; var tick := 0.0; var t := 0.0; var folks := {}; var star := {}; var star_t := 900.0; var road_t := 160.0; var run := {}; var busy := false; var light: Node3D; var here := ""; var here_t := 0.0
const NAME := {"echo": "A Memory", "wagon": "A Wrecked Cart", "chime": "Singing Stones", "race": "A Wind Run", "hare": "A Glimmerhare", "rest": "A Resting Place", "farm": "A Homestead", "shard": "A Bell Shard"}
const Q := {
	"q_sacks": {"n": "Edda the Miller", "m": "edda", "h": 1.64, "l": ["edda_the_miller_6a25e5ce", "edda_the_miller_8422dce4", "edda_the_miller_b3d5aae0", "edda_the_miller_e8db8618"], "item": "sack", "take": "Pick up the grain", "do": "Find Edda's sacks of grain near the road", "back": "Bring the grain to Edda", "gems": 20},
	"q_cats": {"n": "Bessa", "m": "bessa", "h": 1.15, "l": ["bessa_ed69a421", "bessa_09a1c4da", "bessa_2c55524e", "bessa_6114e474"], "item": "cat", "take": "Call gently", "do": "Find Bessa's lost kittens in the tall grass", "back": "Go back to Bessa", "gems": 15},
	"q_blooms": {"n": "Ilse the Healer", "m": "ilse", "h": 1.74, "l": ["ilse_the_healer_92334acc", "ilse_the_healer_a4c4d45a", "ilse_the_healer_69530000", "ilse_the_healer_c210527c"], "item": "moonbloom", "take": "Pick the moonbloom", "do": "Pick moonblooms for Ilse: blue lights under the trees", "back": "Bring the moonblooms to Ilse", "gift": "vessel"},
	"q_light": {"n": "Old Harl", "m": "harl", "h": 1.70, "l": ["old_harl_bafde48c", "old_harl_92d8676e", "old_harl_503b7aec", "old_harl_ce33125f"], "item": "lensbit", "take": "Take the lens glass", "do": "Find the lighthouse glass along Saltwick's shore", "back": "Bring the glass to Old Harl", "gems": 40},
	"q_bells": {"n": "Brenna Bellringer", "m": "brenna", "h": 1.72, "l": ["brenna_bellringer_6dbeda6b", "brenna_bellringer_ff248c12", "brenna_bellringer_a9ffd6ab", "brenna_bellringer_0ef78029"], "item": "bell", "take": "Ring the bell", "do": "Ring Edran's bells on the High Table", "back": "Tell Brenna the bells are awake", "gift": "shard"},
	"q_ambush": {"n": "Corin the Trader", "m": "corin", "h": 1.76, "l": ["corin_the_trader_cf3cb455", "corin_the_trader_a565e09e", "corin_the_trader_cc8cbc5f", "corin_the_trader_950cccbb"], "item": "", "take": "", "do": "Drive the husks away from Corin's cart", "back": "Talk to Corin", "gems": 10},
	"q_map": {"n": "Wren the Mapmaker", "m": "wren", "h": 1.62, "l": ["wren_the_mapmaker_04965998", "wren_the_mapmaker_c82342d9", "wren_the_mapmaker_524f838b", "wren_the_mapmaker_27b96ae4"], "item": "cairn", "take": "Look out over the land", "do": "Stand at Wren's stone piles, high up", "back": "Tell Wren what you saw", "gems": 15},
	"q_fires": {"n": "Sigga of the Pass", "m": "sigga", "h": 1.70, "l": ["sigga_of_the_pass_4d78e058", "sigga_of_the_pass_2442ee91", "sigga_of_the_pass_d46bf2f8", "sigga_of_the_pass_1e04adca"], "item": "fire", "take": "Light the fire", "do": "Light the fire bowls along the Cold Pass", "back": "Go back to Sigga", "gift": "shard"},
	"q_sword": {"n": "Ser Darro", "m": "darro", "h": 1.86, "l": ["ser_darro_b486bbd5", "ser_darro_fb950a15", "ser_darro_d3f216a3", "ser_darro_f8cd4956"], "item": "sword", "take": "Take the knight's sword", "do": "Find Ser Darro's sword in the Old Ruins", "back": "Bring the sword to Ser Darro", "gift": "hone"},
	"q_fruit": {"n": "Nan Perrin", "m": "nan", "h": 1.45, "l": ["nan_perrin_bc2080d4", "nan_perrin_a5b3b8e6", "nan_perrin_abaaa232", "nan_perrin_45345383"], "item": "sunfruit", "take": "Pick the sunfruit", "do": "Gather sunfruit for Nan Perrin's stew", "back": "Bring the sunfruit to Nan Perrin", "gift": "vessel"}}
const ECHO := ["the_song_spirit_c6e8e7d8", "the_song_spirit_d8660938", "the_song_spirit_6f11f7bd", "the_song_spirit_e7a01f57", "the_song_spirit_9b3dc1e7", "the_song_spirit_71c5d2ad", "the_song_spirit_112448fc", "the_song_spirit_b2d659bf", "the_song_spirit_6fcea42a"]
const MILE := {6: "shard", 12: "vessel", 20: "hone", 28: "vessel", 36: "shard", 46: "vessel", 56: "hone", 66: "vessel"}
const TOWN := {"Hearthhaven": "home", "Amber Vale": "amber", "Saltwick": "seavil", "Frostvil": "frostvil", "Palm Reach": "palms", "Whispering Woods": "warden", "Mirror Lake": "lake", "High Table": "circle", "Echo Canyons": "canyon", "Old Ruins": "ruins", "Singing Stone": "stone", "The Crown": "peak"}
func F(k: String) -> bool: return Game.flag(k)
func done(q: Dictionary) -> bool: return F("w_" + q.k)
func total() -> int: return S.filter(func(q): return q.t not in ["farm", "rest", "shard"]).size()
func count(p: String) -> Array: var L := S.filter(func(q): return q.t.begins_with(p)); return [L.filter(done).size(), L.size()]
func _ready() -> void: S = Game.main.places.wild; for q in S: by[q.k] = q; q["p"] = World.on(q.x, q.z)
# ---------------------------------------------------------------- waking and sleeping
func _physics_process(dt: float) -> void:
	if Game.mode != "play": return
	t += dt; tick -= dt; here_t -= dt; var h: Player = Game.hero; var p = h.global_position
	if tick < 0:
		tick = .3
		for q in S:
			var d := Vector2(q.p.x - p.x, q.p.z - p.z).length()
			if d < 125 and not live.has(q.k): wake(q)
			elif d > 165 and live.has(q.k): sleep_(q)
			if q.t.begins_with("q_"): items(q, p)
		if not Game.inside: discover(p)
	if Game.inside: return
	for k in live: var L: Dictionary = live[k]; if L.has("step"): L.step.call(dt)
	if run: running(dt)
	sky_falls(dt, p); road_life(dt, p); beacon(dt)
func box() -> Node3D: var n := Node3D.new(); add_child(n); return n
func stand(n: Node3D, m: String, p: Vector3, ry := 0.0, s := 1.0, solid := true) -> MeshInstance3D:
	var o := Kit.node(m, p, ry, s); n.add_child(o); if solid: var b := StaticBody3D.new(); b.collision_layer = 8; b.collision_mask = 0; var c := CollisionShape3D.new(); c.shape = Kit.tri(m); b.add_child(c); o.add_child(b)
	return o
func at(q: Dictionary, x: float, z: float, up := 0.0) -> Vector3: return World.on(q.p.x + x, q.p.z + z, up)
func sleep_(q: Dictionary) -> void:
	var L: Dictionary = live[q.k]; live.erase(q.k); L.n.queue_free()
	for f in L.get("foes", []): if is_instance_valid(f): Game.foes.erase(f); f.queue_free()
func wake(q: Dictionary) -> void:
	if q.t == "shard" and done(q): live[q.k] = {"n": box()}; return
	var L := {"n": box()}; live[q.k] = L
	match q.t:
		"echo": echo(q, L)
		"wagon": wagon(q, L)
		"chime": chime(q, L)
		"race": race(q, L)
		"hare": hare(q, L)
		"rest": signs(q, L)
		"shard": shard(q, L)
		_: if Q.has(q.t): person(q, L)
## the first time he comes upon something it is put on his map
func discover(p: Vector3) -> void:
	for q in S:
		if q.t == "shard" or F("wm_" + q.k): continue
		if Vector2(q.p.x - p.x, q.p.z - p.z).length() < 38.0:
			Game.put("wm_" + q.k); Snd.play("ui_bead", -4); if here_t < 0 and not Game.story.busy: here_t = 6.0; Game.hud.toast("New on your map: %s" % (Q[q.t].n if Q.has(q.t) else NAME[q.t]), 2.6)
# ---------------------------------------------------------------- what a finished thing gives
func verse(q: Dictionary, gems := 10, from := Vector3.INF) -> void:
	if done(q): return
	Game.put("w_" + q.k); var n := Game.num("verses") + 1; Game.put("verses", n); var c = q.p + Vector3(0, 1.2, 0) if from == Vector3.INF else from; Game.fx.bloom(c, 7); Snd.play("sfx_restore_%d" % (1 + n % 2), -1); jewels(c, gems)
	var nx := 0; for k in MILE: if k > n: nx = k; break
	Game.hud.found("A Verse of the Great Song", "%d of %d found. %s" % [n, total(), "%d more until the isles give you a gift." % (nx - n) if nx and not MILE.has(n) else ""], "song")
	if MILE.has(n): give(MILE[n])
	if n in [8, 30]: await get_tree().create_timer(3.0, false).timeout; if not Game.story.busy: Snd.say("the_song_spirit_a273cb95" if n == 8 else "the_song_spirit_47b90193"); Game.hud.speak("The Messenger", Game.story.lines["the_song_spirit_a273cb95" if n == 8 else "the_song_spirit_47b90193"][1]); await get_tree().create_timer(6.5, false).timeout; if not Game.story.busy: Game.hud.speak("", "")
	Game.keep()
func jewels(p: Vector3, n: int) -> void: for i in mini(n, 40): get_tree().create_timer(.2 + i * .05, false).timeout.connect(func(): Game.main.life.pick("gem", p))
func give(k: String) -> void:
	if k == "hone": Game.put("hone", Game.num("hone") + 1); Snd.play("sfx_treasure", 0); Game.hud.found("Sharpened by song", "Every blow you strike is stronger.", "staff")
	else: Game.main.life.reward(k)
# ---------------------------------------------------------------- people and their troubles
func person(q: Dictionary, L: Dictionary) -> void:
	var D: Dictionary = Q[q.t]; var f: Folk
	if folks.has(q.t): f = folks[q.t]
	else: f = Folk.make(q.t, D.n, D.m, D.h, q.p, atan2(-q.p.x, -q.p.z)); f.walks = 1.2 if q.t not in ["q_ambush", "q_light"] else 0.0; add_child(f); folks[q.t] = f
	L["lit"] = false
	match q.t:
		"q_sacks": stand(L.n, "cart", at(q, 3.4, -1.6), .7); stand(L.n, "crate", at(q, -2.6, -2.0, .42), .3, 1.0)
		"q_blooms": stand(L.n, "tent", at(q, -3.4, -2.6), .9); stand(L.n, "campfire", at(q, 2.4, -1.2), 0, 1, false)
		"q_bells": stand(L.n, "tent", at(q, 3.6, -2.4), -.8); stand(L.n, "bench", at(q, -2.4, -1.0), .4)
		"q_map": stand(L.n, "tent", at(q, 3.4, -2.6), -.6); stand(L.n, "crate", at(q, -1.8, -.8, .42), .5); stand(L.n, "sign", at(q, -3.4, 1.4), .8)
		"q_fires": stand(L.n, "tent", at(q, -3.4, -2.4), .8); stand(L.n, "campfire", at(q, 2.0, .6), 0, 1, false)
		"q_fruit": stand(L.n, "stall0", at(q, 0, -2.8), 0); stand(L.n, "campfire", at(q, 2.6, .4), 0, 1, false)
		"q_sword": stand(L.n, "tent", at(q, 3.4, -2.4), -.7); stand(L.n, "banner", at(q, -2.4, -1.6), .2)
		"q_light": stand(L.n, "rowboat1", at(q, 3.4, -1.0), .8); stand(L.n, "barrel", at(q, -2.0, -1.0, .45), 0); stand(L.n, "stool", q.p, 0, 1.0, false)
		"q_cats": stand(L.n, "bench", at(q, 2.2, -.8), -.5); cats_home(q, L)
		"q_ambush": trader(q, L)
	if q.t in ["q_blooms", "q_fires", "q_fruit"]: var v: Vector3 = at(q, 2.4, -1.2) if q.t == "q_blooms" else at(q, 2.0, .6) if q.t == "q_fires" else at(q, 2.6, .4); if v not in Game.main.places.fires: Game.main.places.fires.append(v)
func got(q: Dictionary) -> int:
	var n := 0
	for i in q.get("items", []).size(): n += int(F("%s_i%d" % [q.k, i]))
	return n
func active(q: Dictionary) -> bool: return F("qs_" + q.t) and not done(q)
func news(id: String) -> bool: var q: Dictionary = by[id + "1"]; return not F("qs_" + id) and id != "q_ambush" or active(q) and (got(q) == q.get("items", []).size() and id != "q_ambush" or id == "q_ambush" and F("camp_w_ambush"))
func talk(id: String) -> void:
	var q: Dictionary = by[id + "1"]; var D: Dictionary = Q[id]
	if id == "q_ambush":
		if not F("camp_w_ambush"): return
		if not done(q): await Game.story.say([D.l[1]]); Game.put("qs_" + id); untrack(id); verse(q, D.gems)
		else: await Game.story.say([D.l[2]])
		return
	if done(q): await Game.story.say([D.l[3]]); return
	if not F("qs_" + id): await Game.story.say([D.l[0]]); Game.put("qs_" + id); Game.put("track", id); Snd.play("ui_quest", -2); Game.hud.goal(); Game.hud.toast("Added to your journal. The golden light shows the way.", 4); tick = 0; Game.keep()
	elif got(q) < q.items.size(): await Game.story.say([D.l[1]]); Game.put("track", id); Game.hud.goal()
	else:
		await Game.story.say([D.l[2]]); untrack(id); verse(q, D.get("gems", 8), folks[id].global_position + Vector3(0, 1.2, 0)); if D.has("gift"): give(D.gift)
		if id == "q_map": for z in S: if z.t != "shard": Game.put("wm_" + z.k)
		if id == "q_cats" and live.has(q.k): cats_home(q, live[q.k])
func untrack(id: String) -> void: if Game.flags.get("track", "") == id: Game.flags.erase("track"); Game.hud.goal()
## the things he is asked to find, there only while he is looking for them
var lying := {}
func items(q: Dictionary, p: Vector3) -> void:
	if not Q.has(q.t) or not q.has("items"): return
	for i in q.items.size():
		var k := "%s_i%d" % [q.k, i]; var v := World.on(q.items[i][0], q.items[i][1]); var near_ := Vector2(v.x - p.x, v.z - p.z).length() < 130; var stay: bool = Q[q.t].item in ["bell", "cairn", "fire"]; var want: bool = near_ and (active(q) and not F(k) or stay)
		if want and not lying.has(k): lying[k] = lay(q, i, v, k)
		elif lying.has(k) and (not want): lying[k].queue_free(); lying.erase(k)
func lay(q: Dictionary, i: int, v: Vector3, k: String) -> Node3D:
	var n := box(); n.position = v; var it: String = Q[q.t].item
	match it:
		"cat": var c = Beast.make("purr", .42); n.add_child(c); c.position = v; c.set_meta("cat", 1); n.set_meta("cat", c); c.face = i * 2.1; c.pose(.02); c.global_position = v
		"bell": stand(n, "bellframe", Vector3.ZERO, i * 1.3); var b := Kit.node("greatbell", Vector3(0, 2.52, 0), i * 1.3); n.add_child(b); n.set_meta("bell", b)
		"cairn": stand(n, "cairn", Vector3.ZERO, i * 1.1)
		"fire": stand(n, "firebowl", Vector3.ZERO); if F(k): var f := v + Vector3(0, 1.0, 0); if f not in Game.main.places.fires: Game.main.places.fires.append(f)
		"sword":
			var m := MeshInstance3D.new(); var s: Node = (load("res://things/arms.glb") as PackedScene).instantiate()
			for z in s.find_children("*", "MeshInstance3D", true, false): if str(z.name) == "blade": m.mesh = z.mesh
			s.free(); m.rotation = Vector3(PI, .4, .16); m.position = Vector3(0, 1.15, 0); m.scale = Vector3.ONE * 1.35; var pm := ShaderMaterial.new(); pm.shader = load("res://shaders/person.gdshader"); pm.set_shader_parameter("tex", (m.mesh.surface_get_material(0) as BaseMaterial3D).albedo_texture); pm.set_shader_parameter("foot", 0.0); pm.set_shader_parameter("glow", Color(.5, .7, 1)); m.material_override = pm; n.add_child(m)
		_: n.add_child(Kit.node(it, Vector3.ZERO, i * 1.7, {"moonbloom": 1.5, "lensbit": 1.4, "sunfruit": 1.35}.get(it, 1.15)))
	var c := pillar(Color(1, .86, .53)); c.position.y = .3; n.add_child(c); n.set_meta("beam", c); return n
func pillar(c: Color) -> MeshInstance3D:
	var m := MeshInstance3D.new(); var qm := QuadMesh.new(); qm.size = Vector2.ONE; m.mesh = qm; m.material_override = Kit.sm("beacon"); m.material_override.set_shader_parameter("small", 1.0); m.material_override.set_shader_parameter("hue", c); m.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF; m.custom_aabb = AABB(Vector3(-20, -5, -20), Vector3(40, 90, 40)); return m
func take(q: Dictionary, i: int) -> void:
	var k := "%s_i%d" % [q.k, i]; var it: String = Q[q.t].item; if F(k) or busy: return
	var n: Node3D = lying.get(k); var v := World.on(q.items[i][0], q.items[i][1]); Game.put(k); if n and n.has_meta("beam"): n.get_meta("beam").visible = false
	match it:
		"cat": Snd.at("sfx_purr", v, 4); Game.fx.sparks(v + Vector3(0, .4, 0), 8, Color(1, .8, .5)); lying.erase(k); cat_runs(n, folks[q.t].global_position if folks.has(q.t) else q.p)
		"bell": Snd.at("sfx_bell", v, 8, [1.0, 1.189, 1.335, 1.498][i % 4] * .8); Game.fx.ring(v + Vector3(0, 2.2, 0), 5.0); Game.stir(v, 2.4); Game.shake(.15); swing(n.get_meta("bell"))
		"fire": Snd.at("sfx_fire", v, 4); Game.main.places.fires.append(v + Vector3(0, 1.0, 0)); Game.fx.sparks(v + Vector3(0, 1.3, 0), 20, Color(1, .6, .2), 1.4)
		"cairn": look_out(v)
		_: Snd.play("sfx_treasure", -4); Game.fx.sparks(v + Vector3(0, .5, 0), 12, Color(1, .9, .5)); if n: n.queue_free(); lying.erase(k)
	var g := got(q); var N: int = q.items.size(); if it != "cairn": Game.hud.toast("%d of %d" % [g, N] if g < N else Q[q.t].back + ".", 3.5)
	Game.put("track", q.t); if g == N: Game.hud.goal()
	Game.keep()
func swing(b: Node3D) -> void:
	if b:
		var w := create_tween(); var a := .55; for i in 9: w.tween_property(b, "rotation:x", a * (1 if i % 2 else -1), .34).set_trans(Tween.TRANS_SINE); a *= .72
func cat_runs(n: Node3D, to: Vector3) -> void:
	var c: Beast = n.get_meta("cat"); var tm := 0.0
	while tm < 7.0 and is_instance_valid(n): await get_tree().physics_frame; tm += 1.0 / 60; var d = to - c.global_position; d.y = 0; c.face = lerp_angle(c.face, atan2(d.x, d.z), .12); c.v = 5.0; var q = c.global_position + Vector3(sin(c.face), 0, cos(c.face)) * 5.0 / 60; c.global_position = World.on(q.x, q.z); c.pose(1.0 / 60); if d.length() < 2.5: break
	if is_instance_valid(n): n.queue_free()
func cats_home(q: Dictionary, L: Dictionary) -> void:
	if not done(q) or L.has("cats"): return
	var C := []; for i in 3: var c = Beast.make("purr", .42); L.n.add_child(c); c.global_position = at(q, sin(i * 2.1) * 1.8, cos(i * 2.1) * 1.8); c.face = i * 2.0; C.append(c)
	L["cats"] = C; L["step"] = stroll.bind(C, q)
func stroll(dt: float, C: Array, q: Dictionary) -> void:
	for i in C.size():
		var c: Beast = C[i]; var a := t * .25 + i * 2.1; var g: Vector3 = folks[q.t].global_position + Vector3(sin(a) * 2.1, 0, cos(a) * 2.1); var d = g - c.global_position; d.y = 0; c.v = lerpf(c.v, clampf(d.length() - .3, 0, 1.4), .1)
		if d.length() > .2: c.face = lerp_angle(c.face, atan2(d.x, d.z), dt * 4)
		var z = c.global_position + Vector3(sin(c.face), 0, cos(c.face)) * c.v * dt; c.global_position = World.on(z.x, z.z); c.pose(dt)
func look_out(v: Vector3) -> void:
	busy = true; var h: Player = Game.hero; h.lock = true; Snd.play("amb_wind_1", -4); var a0: float = Game.cam.yaw; var tm := 0.0
	while tm < 5.2: await get_tree().process_frame; tm += get_process_delta_time(); var a := a0 + tm * .62; var c := v + Vector3(sin(a) * 6.0, 4.4, cos(a) * 6.0); c.y = maxf(c.y, World.h(c.x, c.z) + 2.0); Game.cam.shot = [c, v + Vector3(-sin(a) * 60, 2.0, -cos(a) * 60), 3.0, 50.0]
	Game.cam.shot = []; h.lock = false; busy = false; var n := 0
	for q in S: if q.t != "shard" and not F("wm_" + q.k) and q.p.distance_to(v) < 620.0: Game.put("wm_" + q.k); n += 1
	Game.hud.toast("%d new places drawn on your map." % n if n else "You know every place you can see from here.", 4)
# ---------------------------------------------------------------- the trader
func trader(q: Dictionary, L: Dictionary) -> void:
	stand(L.n, "tradecart", at(q, 0, -3.0), 1.35); stand(L.n, "lamp", at(q, 4.0, -1.8), 0)
	for i in 3: var v := goods_at(q, i); stand(L.n, "crate", v + Vector3(0, .34, 0), i * .5, .8); L.n.add_child(Kit.node(["sunfruit", "lensbit", "sack"][i], v + Vector3(0, .68, 0), i, [1.3, 1.5, .7][i]))
	if not F("camp_w_ambush"): foes(q, L, ["husk", "husk", "husk"] if Game.stage > 4 or Game.flag("staff") else ["husk"], "w_ambush", 4.4); L["cry"] = false; L["step"] = cry.bind(q, L)
func cry(_dt: float, q: Dictionary, L: Dictionary) -> void:
	if L.cry or Game.hero.global_position.distance_to(q.p) > 42.0 or Game.story.busy or F("camp_w_ambush"): return
	L.cry = true; Game.put("qs_q_ambush"); Game.put("track", "q_ambush"); Snd.say(Q.q_ambush.l[0]); Game.hud.speak("Corin the Trader", Game.story.lines[Q.q_ambush.l[0]][1]); await get_tree().create_timer(5.0, false).timeout
	if not Game.story.busy: Game.hud.speak("", "")
func goods_at(q: Dictionary, i: int) -> Vector3: return at(q, [-2.7, 2.7, 2.7][i], [-.6, -.6, 1.9][i])
const GOODS := {"cake": ["Honey cake: life full", 12], "wind": ["Mountain honey: climb and glide longer", 45], "chart": ["Trader's chart: marks 4 secrets", 25]}
func buy(k: String) -> void:
	var c: int = GOODS[k][1]; if Game.gems < c: Game.hud.toast("You need %d jewels. You have %d." % [c, Game.gems]); Snd.play("sfx_bonk", -8); return
	if k == "chart":
		var L := S.filter(func(q): return q.t != "shard" and not F("wm_" + q.k)); if L.is_empty(): Game.hud.toast("Your map has no secrets left."); return
		L.sort_custom(func(a, b): return a.p.distance_to(Game.hero.global_position) < b.p.distance_to(Game.hero.global_position)); for q in L.slice(0, 4): Game.put("wm_" + q.k)
		Game.hud.toast("Four new places on your map.")
	elif k == "cake": Game.hero.hp = Game.hero.hpmax; Game.hud.pulse("life"); Game.hud.toast("Life full!")
	else: if Game.num("bottles") >= 3: Game.hud.toast("Sold out, friend. That was the last of my honey."); return
	if k == "wind": Game.put("bottles", Game.num("bottles") + 1); Game.main.life.reward("shard")
	Game.gems -= c; Snd.play("sfx_jewel_1", 0); Snd.say(Q.q_ambush.l[3]); Game.keep()
# ---------------------------------------------------------------- foes of the wilds
func foes(q: Dictionary, L: Dictionary, who: Array, camp: String, r: float) -> void:
	var A := []; for i in who.size(): var a := i * TAU / who.size() + .6; var p := World.on(q.p.x + sin(a) * r, q.p.z + cos(a) * r); var f := Foe.make(who[i], p, camp); add_child(f); A.append(f)
	L["foes"] = A
func freed(f: Foe) -> void:
	for o in Game.foes: if is_instance_valid(o) and o != f and o is Foe and o.camp == f.camp and o.alive(): return
	if f.camp == "w_road": Game.hud.toast("The road is quiet again."); jewels(f.global_position + Vector3(0, 1, 0), 4); return
	Game.put("camp_" + f.camp)
	if f.camp == "w_ambush": Game.hud.toast("The cart is safe. Talk to Corin.", 4); Game.hud.goal()
	else: var q: Dictionary = by.get(f.camp.substr(2), {}); if q: open_cart(q)
	Game.keep()
func wagon(q: Dictionary, L: Dictionary) -> void:
	stand(L.n, "cart", q.p, fposmod(q.x, TAU)); for i in 3: var a = i * 2.1 + q.z; stand(L.n, ["crate", "barrel", "crate"][i], at(q, sin(a) * 2.7, cos(a) * 2.7, .42), a, 1.0)
	var c := Kit.chest(at(q, 1.9, 2.3), .7); L.n.add_child(c); var l: Node3D = c.get_child(0); var cb := StaticBody3D.new(); cb.collision_layer = 8; cb.collision_mask = 0; var cs := CollisionShape3D.new(); var bx := BoxShape3D.new(); bx.size = Vector3(1.0, .8, .7); cs.shape = bx; cs.position.y = .4; cb.add_child(cs); c.add_child(cb); L["lid"] = l; L["chest"] = c
	if done(q): l.rotation.x = -1.9; return
	if F("camp_w_" + q.k): return
	var far = q.p.distance_to(World.places.home); var R := ["husk", "husk"] if far < 900 else ["husk", "husk", "wisp"] if far < 1600 else ["sentry", "husk", "husk"]; foes(q, L, R, "w_" + q.k, 5.2)
func open_cart(q: Dictionary) -> void: Game.hud.toast("They were guarding something. Open the chest.", 3.5)
func open_chest(q: Dictionary) -> void:
	var L: Dictionary = live[q.k]; Kit.unlock(L.chest); Snd.play("sfx_chest_1", 0); verse(q, 14, L.chest.global_position + Vector3(0, .8, 0))
# ---------------------------------------------------------------- memories
func ghost(m: String, h: float, p: Vector3, face: float, n: Node3D) -> Body:
	var b := Body.make(m, h); n.add_child(b); b.global_position = p; b.rotation.y = face; b.veil = .42; b.glow = Color(.25, .75, 1.0); for z in b.mats: z.set_shader_parameter("dye", Vector3(.45, .85, 1.5)); z.set_shader_parameter("grey", .6)
	b.grey = .6; b.play("idle"); return b
func echo(q: Dictionary, L: Dictionary) -> void:
	stand(L.n, "singplate", q.p); stand(L.n, "pillarb", at(q, -2.6, -2.2), .4, .8); stand(L.n, "pillarb", at(q, 2.8, -1.6), 1.9, .6)
	if done(q): return
	var g := ghost("maestro", 1.86, q.p + Vector3(0, .18, 0), fposmod(q.x, TAU), L.n); g.veil = .55; L["ghost"] = g; var c := pillar(Color(.35, .75, 1)); c.position = q.p + Vector3(0, .3, 0); L.n.add_child(c); L["beam"] = c
	L["step"] = func(dt: float): if randf() < dt * 9: Game.fx.motes(q.p + Vector3(0, .7, 0), 1, Color(.45, .85, 1), 1.3)
func listen(q: Dictionary) -> void:
	if busy or done(q): return
	busy = true; var i: int = mini(count("echo")[0], 7); var h: Player = Game.hero; h.lock = true; var L: Dictionary = live[q.k]; var out = (h.global_position - q.p); out.y = 0; out = out.normalized() if out.length() > .3 else Vector3(0, 0, 1); var si = out.cross(Vector3.UP); Snd.play("sfx_echo", 0, .8); if L.has("ghost"): L.ghost.queue_free(); L.erase("ghost"); L.beam.visible = false
	var a = q.p - out * 1.6 - si * .7; var b = q.p - out * 1.5 + si * .8; var man := ghost("maestro", 1.86, World.on(a.x, a.z, .18), atan2(out.x, out.z) + .5, L.n); var kid: Body = null; if i in [1, 2, 3, 7]: kid = ghost("bessa", 1.12, World.on(b.x, b.z, .18), atan2(out.x, out.z) - .5, L.n); kid.play("cheer" if i == 1 else "talk")
	var s = q.p + out * 3.0 + si * 2.4 + Vector3(0, 1.9, 0); s.y = maxf(s.y, World.h(s.x, s.z) + 1.0); Game.story.keep_shot = [s, q.p - out * 1.2 + Vector3(0, 1.15, 0), 2.4, 40.0]; Game.cam.shot = Game.story.keep_shot; Game.sky.flash = .25; Game.fx.motes(q.p + Vector3(0, 1, 0), 24, Color(.45, .85, 1), 1.8)
	if i == 5 and man.has("cast"): man.play("cast")
	elif i == 6 and man.has("sad"): man.play("sad")
	await Game.story.say([ECHO[i]]); Game.story.keep_shot = []; Game.cam.shot = []; h.lock = false; busy = false
	var tw := create_tween().set_parallel(); tw.tween_property(man, "veil", 1.0, 1.2); if kid: tw.tween_property(kid, "veil", 1.0, 1.2)
	L.erase("step"); verse(q, 8); fade_out(man, kid)
	if count("echo")[0] >= 8 and not F("song_lio"): await get_tree().create_timer(3.5, false).timeout; await Game.story.say([ECHO[8]]); Game.story.song("lio"); Game.keep()
func fade_out(a: Node3D, b: Node3D) -> void:
	await get_tree().create_timer(1.4, false).timeout
	if is_instance_valid(a): a.queue_free()
	if is_instance_valid(b): b.queue_free()
# ---------------------------------------------------------------- singing stones
func chime(q: Dictionary, L: Dictionary) -> void:
	L["st"] = []; L["seq"] = []; L["i"] = 0; L["play"] = -1.0; stand(L.n, "singplate", q.p); var ry := fposmod(q.x * .7, TAU)
	for k in 4: var a := ry + (k - 1.5) * .62; var v := at(q, sin(a) * 5.0, cos(a) * 5.0); L.st.append([stand(L.n, "chime%d" % k, v, a + PI), v])
	var n: int = 3 + mini(count("chime")[0] / 3, 3); var r := RandomNumberGenerator.new(); r.seed = int(q.x * 7 + q.z); for i in n: L.seq.append(r.randi() % 4)
	L["step"] = sing.bind(L)
func sing(dt: float, L: Dictionary) -> void:
	if L.play < 0: return
	var i0 := int(L.play / .7); L.play += dt; var i1 := int(L.play / .7)
	if i1 > i0 and i1 - 1 < L.seq.size(): ring_stone(L, L.seq[i1 - 1])
	if i1 > L.seq.size(): L.play = -1.0; L["ready"] = true; L.i = 0; Game.hud.toast("Now touch the stones in the same order.", 4)
func ring_stone(L: Dictionary, k: int) -> void:
	var s: Array = L.st[k]; Snd.note(k); Game.fx.sparks(s[1] + Vector3(0, 1.9, 0), 14, Game.hud.NC[k], 1.2); Game.fx.ring(s[1] + Vector3(0, .1, 0), 2.6); Game.stir(s[1], 1.4); var m: Node3D = s[0]; var w := create_tween(); w.tween_property(m, "scale", Vector3.ONE * 1.12, .10); w.tween_property(m, "scale", Vector3.ONE, .35).set_trans(Tween.TRANS_ELASTIC)
func hear(q: Dictionary) -> void: var L: Dictionary = live[q.k]; L.play = 0.0; L["ready"] = false; L.i = 0
func touch_stone(q: Dictionary, k: int) -> void:
	var L: Dictionary = live[q.k]; if L.play >= 0: return
	ring_stone(L, k); if done(q): return
	if not L.get("ready", false): Game.hud.toast("Listen at the plate first. The stones will show you their song."); return
	if k == L.seq[L.i]:
		L.i += 1; if L.i >= L.seq.size(): L.ready = false; await get_tree().create_timer(.6, false).timeout; for z in 4: ring_stone(L, z)
		if L.i >= L.seq.size(): verse(q, 12)
	else: Snd.play("sfx_bonk", -6); Game.hud.toast("Not quite. Listen again."); L.ready = false; await get_tree().create_timer(1.1, false).timeout; hear(q)
# ---------------------------------------------------------------- runs against the wind
var hoop: TorusMesh
func race(q: Dictionary, L: Dictionary) -> void: stand(L.n, "guidepost", at(q, 1.6, 0)); stand(L.n, "flagpole", at(q, -1.6, 0)); L.n.add_child(ringlet(q.p + Vector3(0, 1.7, 0), 0.0, Color(.35, 1, .7) if done(q) else Color(1, .75, .25)))
func ringlet(p: Vector3, ry: float, c: Color) -> MeshInstance3D:
	if hoop == null: hoop = TorusMesh.new(); hoop.inner_radius = 1.52; hoop.outer_radius = 1.72; hoop.rings = 28; hoop.ring_segments = 6
	var m := MeshInstance3D.new(); m.mesh = hoop; m.material_override = Kit.sm("hoop"); m.material_override.set_shader_parameter("hue", c); m.position = p; m.basis = Basis(Vector3.UP, ry) * Basis(Vector3.RIGHT, PI / 2); m.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF; return m
func start(q: Dictionary) -> void:
	if run or not q.get("rings"): return
	var n := box(); var R := []; var last: Vector3 = q.p; var len_ := 0.0
	for z in q.rings: var v := World.on(z[0], z[1], 1.5); len_ += Vector2(v.x - last.x, v.z - last.z).length(); var m := ringlet(v, atan2(v.x - last.x, v.z - last.z), Color(1, .75, .25)); n.add_child(m); R.append([v, m]); last = v
	run = {"q": q, "n": n, "R": R, "i": 0, "t": len_ / 7.2 * 1.12 + 6.0, "w": 0.0}; Snd.play("ui_quest", 0); Game.hud.toast("Through the rings, before the wind dies down!", 3)
func running(dt: float) -> void:
	run.w += dt; run.t -= dt; var h: Player = Game.hero; var p = h.global_position + Vector3(0, .9, 0); var R: Array = run.R; var v: Vector3 = R[run.i][0]; for j in R.size(): var m: MeshInstance3D = R[j][1]; m.visible = j >= run.i and j < run.i + 4; m.scale = Vector3.ONE * (1.0 + .06 * sin(t * 6.0) if j == run.i else .8); m.material_override.set_shader_parameter("power", 1.6 if j == run.i else .5)
	Game.hud.clock = run.t
	if Vector2(v.x - p.x, v.z - p.z).length() < 2.6 and absf(v.y - p.y) < 6.0:
		Game.fx.sparks(v, 14, Color(1, .85, .4), 1.6); Snd.play("sfx_note_1", -1, pow(1.0595, [0, 2, 4, 5, 7, 9, 11, 12, 14][mini(run.i, 8)])); h.wind = minf(h.windmax, h.wind + .3); run.i += 1
		if run.i >= R.size():
			var q: Dictionary = run.q; var left := int(maxf(0, run.t)); end_run(); Game.fx.bloom(v, 5)
			if done(q): Game.hud.toast("You outran the wind again!"); jewels(v, 3)
			else: verse(q, 12 + left, v)
	elif run.t <= 0 or h.gone: end_run(); Snd.play("sfx_bonk", -4); Game.hud.toast("The wind was faster. Try again from the start.", 3)
func end_run() -> void: run.n.queue_free(); run = {}; Game.hud.clock = -1.0
# ---------------------------------------------------------------- the hares
func hare(q: Dictionary, L: Dictionary) -> void:
	if done(q) or not q.get("path"): return
	var n := Node3D.new(); L.n.add_child(n); var m: Node3D = (load("res://people/hare.glb") as PackedScene).instantiate(); n.add_child(m); var mi: MeshInstance3D = m.find_children("*", "MeshInstance3D", true, false)[0]; var bb := mi.mesh.get_aabb(); m.scale = Vector3.ONE * .95 / bb.size.y; var mt := ShaderMaterial.new(); mt.shader = load("res://shaders/person.gdshader"); mt.set_shader_parameter("tex", (mi.mesh.surface_get_material(0) as BaseMaterial3D).albedo_texture); mt.set_shader_parameter("glow", Color(1, .72, .28)); mi.material_override = mt; mi.extra_cull_margin = 1.0
	var P := [q.p]; for z in q.path: P.append(World.on(z[0], z[1]))
	n.global_position = q.p; L["hare"] = n; L["i"] = 0; L["hop"] = 0.0; L["face"] = 0.0; L["seen"] = false
	L["step"] = hop.bind(q, L, n, m, P, .95 / bb.size.y)
func hop(dt: float, q: Dictionary, L: Dictionary, n: Node3D, m: Node3D, P: Array, k: float) -> void:
	var h: Vector3 = Game.hero.global_position; var d := h.distance_to(n.global_position)
	if d < 60 and randf() < dt * 7: Game.fx.motes(n.global_position + Vector3(0, .6, 0), 1, Color(1, .8, .35), .5)
	if d < 24 and not L.seen: L.seen = true; Snd.at("sfx_note_2", n.global_position, 2, 1.5); Game.hint("hare", "A Glimmerhare! Follow it. It knows where something is hidden.", 5)
	var to: Vector3 = P[L.i]; var g := to - n.global_position; g.y = 0
	if g.length() > .4: # leaping on
		L.hop = fposmod(L.hop + dt * 2.6, 1.0); L.face = lerp_angle(L.face, atan2(g.x, g.z), dt * 9); var z := n.global_position + g.normalized() * minf(12.5 * dt, g.length()); var y := sin(L.hop * PI); n.global_position = World.on(z.x, z.z, y * .95); m.rotation.x = -cos(L.hop * PI) * .42; m.scale = Vector3(1, 1 + .16 * (y - .4), 1) * k
		if L.hop < dt * 2.6: Game.fx.dust(n.global_position, 2)
	else:
		m.rotation.x = lerpf(m.rotation.x, 0, .2); m.scale = Vector3(1, 1 + .03 * sin(t * 5.0), 1) * k; L.face = lerp_angle(L.face, atan2(h.x - n.global_position.x, h.z - n.global_position.z), dt * 4); n.global_position.y = World.h(n.global_position.x, n.global_position.z) + maxf(0, sin(t * 7.0) - .8) * .8
		if L.i < P.size() - 1 and d < 9.5: L.i += 1; Snd.at("sfx_step_grass_1", n.global_position, 0, 1.4)
		elif L.i == P.size() - 1 and d < 6.0 and not done(q): L.erase("step"); dig(q, n)
	n.rotation.y = L.face
func dig(q: Dictionary, n: Node3D) -> void:
	var p := n.global_position; for i in 5: Game.fx.dust(p + Vector3(randf_range(-.4, .4), 0, randf_range(-.4, .4)), 5); Snd.at("sfx_grass_cut_1", p, 0, .8); await get_tree().create_timer(.18, false).timeout
	verse(q, 22, p + Vector3(0, .6, 0)); if not is_instance_valid(n): return
	Game.fx.motes(p + Vector3(0, .6, 0), 26, Color(1, .8, .35), 1.0); create_tween().tween_property(n, "scale", Vector3.ONE * .01, .5)
# ---------------------------------------------------------------- shards of the great bells
func shard(q: Dictionary, L: Dictionary) -> void:
	var m := Kit.node("bellshard", q.p + Vector3(0, 1.0, 0), 0, 1.3); L.n.add_child(m); L["step"] = float_shard.bind(q, L, m)
func float_shard(dt: float, q: Dictionary, L: Dictionary, m: Node3D) -> void:
	m.rotation.y += dt * 1.6; m.position.y = q.p.y + 1.0 + sin(t * 2.0 + q.x) * .12
	if randf() < dt * 3: Game.fx.motes(m.position, 1, Color(1, .85, .4), .4)
	if Game.hero.global_position.distance_to(m.position) > 1.9: return
	L.erase("step"); m.visible = false; Game.put("w_" + q.k); var n: int = count("shard")[0]; Snd.play("sfx_pickup_shard_1", 0); Game.fx.sparks(m.position, 16, Color(1, .85, .4), 1.2); jewels(m.position, 3); Game.hud.toast("Bell shards: %d of %d" % [n, count("shard")[1]], 2.4); Game.hint("shard", "A piece of one of Edran's bells. Every ten of them make a gift.", 5)
	if n % 10 == 0: give(["vessel", "shard", "hone"][(n / 10 - 1) % 3])
	Game.keep()
# ---------------------------------------------------------------- resting places with signs that say where the roads go
func signs(q: Dictionary, L: Dictionary) -> void:
	var c := at(q, 2.6, 1.8); stand(L.n, "guidepost", c); var T := []; for n in TOWN: var v: Vector3 = World.places[TOWN[n]]; T.append([Vector2(v.x - c.x, v.z - c.z).length(), n, v])
	T.sort_custom(func(a, b): return a[0] < b[0]); var used := []; var y := 2.62
	for z in T:
		var a := atan2(z[2].x - c.x, z[2].z - c.z); if z[0] < 60 or used.any(func(u): return absf(angle_difference(u, a)) < .7): continue
		used.append(a); var b := Kit.node("arrowboard", c + Vector3(0, y, 0), a - PI / 2, 1.35); L.n.add_child(b); y -= .52
		for s in [1, -1]: var l := Label3D.new(); l.text = "%s  %d m" % [z[1], roundi(z[0] / 10.0) * 10]; l.font = load("res://ui/fonts/Quill.ttf"); l.font_size = 64; l.pixel_size = minf(.0030, .98 / l.font.get_string_size(l.text, HORIZONTAL_ALIGNMENT_LEFT, -1, 64).x); l.modulate = Color(.16, .07, .03); l.outline_size = 0; l.position = Vector3(.62, 0, .042 * s); l.rotation.y = 0.0 if s > 0 else PI; l.double_sided = false; l.shaded = false; b.add_child(l)
		if used.size() == 4: break
func rest(q: Dictionary) -> void: var h: Player = Game.hero; h.hp = h.hpmax; h.wind = h.windmax; Snd.play("ui_mend", 0); Game.hud.pulse("life"); Game.fx.bloom(h.global_position, 2.5); Game.hud.toast("Rested. Life and wind are full."); Game.keep()
# ---------------------------------------------------------------- stars that fall, and trouble on the road
func quiet(p: Vector3) -> bool: return not Game.story.busy and not Game.hero.lock and not run and not Game.hero.boat and World.h(p.x, p.z) > 2.0 and not Game.foes.any(func(f): return is_instance_valid(f) and f.alive() and f.global_position.distance_to(p) < 70)
func sky_falls(dt: float, p: Vector3) -> void:
	star_t -= dt
	if star.is_empty():
		if star_t > 0 or Game.sky.night < .85 or Game.sky.storm > .3 or not quiet(p) or Game.near != null or not Game.hud.card.is_empty() or live.keys().any(func(k): return by.has(k) and by[k].t.begins_with("q_") and by[k].p.distance_to(p) < 45.0): return
		star_t = randf_range(1500, 3200); fall_star(p)
		return
	star.t += dt; var v: Vector3 = star.p; if not star.s.down: return
	if star.n == null: star.t = 0.0; star.p = World.on(v.x, v.z); v = star.p
	if star.n == null: var n := box(); star.n = n; var m := Kit.node("bellshard", v + Vector3(0, .9, 0), 0, 1.7); n.add_child(m); var c := MeshInstance3D.new(); var qm := QuadMesh.new(); qm.size = Vector2.ONE; c.mesh = qm; c.material_override = Kit.sm("beacon"); c.custom_aabb = AABB(Vector3(-30, -10, -30), Vector3(60, 200, 60)); c.position = v; n.add_child(c); pass
	if randf() < dt * 12: Game.fx.motes(v + Vector3(0, .8, 0), 1, Color(.75, .9, 1), 1.2)
	if Game.hero.global_position.distance_to(v) < 2.6:
		Game.put("stars", Game.num("stars") + 1); Snd.play("sfx_treasure", 0); Game.fx.bloom(v, 5); jewels(v + Vector3(0, 1, 0), 15); Game.hero.hp = minf(Game.hero.hpmax, Game.hero.hp + 4); Game.hero.wind = Game.hero.windmax; Game.hud.toast("Starlight! %d caught so far." % Game.num("stars")); star.n.queue_free(); star.s.queue_free(); star = {}; if Game.num("stars") % 5 == 0: give("shard")
	elif star.t > 110.0: star.n.queue_free(); star.s.queue_free(); star = {}
## trees in the way would hide it
func in_wood(a: Vector3, b: Vector3) -> bool:
	for i in range(1, 8): if not Game.main.flora.trees(a.lerp(b, i / 7.0), 5.0 if i < 7 else 9.0).is_empty(): return true
	return false
## a place he can see from where he stands, and down it comes
func fall_star(p: Vector3) -> bool:
	for i in 24:
		var a: float = Game.cam.yaw + PI + randf_range(-.9, .9) * (1.0 + i * .08); var r := randf_range(38, 60); var v := World.on(p.x + sin(a) * r, p.z + cos(a) * r)
		if v.y < 2 or World.lake(v.x, v.z) or World.normal(v.x, v.z, 3.0).y < .93 or World.normal(v.x, v.z, 7.0).y < .93 or absf(v.y - p.y) > 20 or not Starfall.can_see(p + Vector3(0, 2.2, 0), v + Vector3(0, 2.5, 0)) or not Game.main.places.clear(v.x, v.z, 12.0) or Game.main.places.paved(v.x, v.z) or not Game.main.places.open_lane(v.x, v.z, 9.5) or Game.main.pits.dug.values().any(func(q): return q.c.distance_to(Vector2(v.x, v.z)) < 26.0) or in_wood(p, v): continue
		var s := Starfall.make(v); add_child(s); star = {"p": v, "t": 0.0, "n": null, "s": s}; return true
	star_t = 8.0; return false
func road_life(dt: float, p: Vector3) -> void:
	if Game.stage < 4 or not Game.flag("staff"): return
	road_t -= dt; if road_t > 0 or not quiet(p) or Game.hero.mount: return
	for q in S: if q.p.distance_to(p) < 60: road_t = 15; return
	for k in ["home", "amber", "seavil", "frostvil"]: if World.places[k].distance_to(p) < 130: road_t = 30; return
	road_t = randf_range(200, 340); var a: float = Game.cam.yaw + PI + randf_range(-.5, .5); for i in 2: var v := World.on(p.x + sin(a + i * .25) * 26, p.z + cos(a + i * .25) * 26); if v.y > 1.5: var f := Foe.make("husk", v, "w_road"); add_child(f); f.home = World.on(p.x, p.z); Game.fx.puff(v + Vector3(0, 1, 0))
	Snd.play("husk_alert", -4); Game.hud.toast("Husks on the road!", 2.5)
# ---------------------------------------------------------------- the lighthouse, once it burns again
var lampg: StandardMaterial3D; var lampo := OmniLight3D.new()
func beacon(_dt: float) -> void:
	var on := F("w_q_light1"); if not on: return
	if light == null:
		light = Node3D.new(); add_child(light); light.position = World.on(1392, 1010, 0) + Vector3(0, 26.2, 0); for i in 2: var m := MeshInstance3D.new(); var q := QuadMesh.new(); q.size = Vector2(1, 1); m.mesh = q; m.material_override = Kit.sm("lightbeam"); m.rotation.y = i * PI; m.custom_aabb = AABB(Vector3(-300, -60, -300), Vector3(600, 120, 600)); m.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF; light.add_child(m)
		lampg = StandardMaterial3D.new(); lampg.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED; var cy := CylinderMesh.new(); cy.top_radius = 1.25; cy.bottom_radius = 1.25; cy.height = 1.5; cy.radial_segments = 16; cy.rings = 0; var g_ := MeshInstance3D.new(); g_.mesh = cy; g_.material_override = lampg; g_.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF; light.add_child(g_); lampo.light_color = Color(1, .80, .45); lampo.omni_range = 22.0; lampo.shadow_enabled = false; light.add_child(lampo) # the burning lamp itself
	light.rotation.y = t * .55; var gc = Color(1, .82, .45) * (.9 + 1.5 * Game.sky.night); gc.a = 1.0; lampg.albedo_color = gc; lampo.light_energy = 5.0 * Game.sky.night
# ---------------------------------------------------------------- what his hand may do here (life.gd asks)
func offers(p: Vector3, N: Callable) -> void:
	for k in live:
		var q: Dictionary = by[k]; if absf(q.p.x - p.x) > 14 or absf(q.p.z - p.z) > 14: continue
		match q.t:
			"echo": if not done(q): N.call(q.p, 2.8, "Listen", listen.bind(q), 1.8)
			"chime":
				N.call(q.p, 1.9, "Listen to the stones", hear.bind(q), 1.6); for i in 4: N.call(live[k].st[i][1], 2.0, "Touch", touch_stone.bind(q, i), 2.5)
			"race": if not run: N.call(q.p, 2.4, "Run against the wind", start.bind(q), 2.6)
			"wagon": if not done(q) and F("camp_w_" + q.k): N.call(live[k].chest.global_position, 2.3, "Open", open_chest.bind(q), 1.2)
			"rest": N.call(q.p, 3.0, "Rest", rest.bind(q), 1.6)
			"q_ambush": if done(q): var i := 0; for g in GOODS: N.call(goods_at(q, i), 1.7, "%s (%d jewels)" % GOODS[g], buy.bind(g), 1.7); i += 1
	for q in S: if q.has("items") and Q.has(q.t) and active(q): for i in q.items.size(): if not F("%s_i%d" % [q.k, i]): var v: Array = q.items[i]; if absf(v[0] - p.x) < 5 and absf(v[1] - p.z) < 5: N.call(World.on(v[0], v[1]), 2.5, Q[q.t].take, take.bind(q, i), 2.9 if Q[q.t].item == "bell" else 1.7)
## a blow with the staff wakes stones and bells too
func struck(p: Vector3, r: float) -> void:
	for k in live: var q: Dictionary = by[k]; if q.t == "chime" and q.p.distance_to(p) < 9: for i in 4: if live[k].st[i][1].distance_to(p - Vector3(0, .6, 0)) < r + 1.0: touch_stone(q, i); return
	for q in S: if q.t == "q_bells" and active(q): for i in q.items.size(): if Vector2(q.items[i][0] - p.x, q.items[i][1] - p.z).length() < r + 1.2 and not F("%s_i%d" % [q.k, i]): take(q, i); return
# ---------------------------------------------------------------- for the signs, the compass, the journal and the map
func tracked() -> Array:
	var id: String = str(Game.flags.get("track", "")); if id.begins_with("s_"): return Game.main.wrath.tracked(id)
	if id == "" or not Q.has(id): return []
	var q: Dictionary = by[id + "1"]; if done(q): return []
	if id == "q_ambush": return [Q[id].back if F("camp_w_ambush") else Q[id].do, q.p, 2.6]
	var n := got(q); var N: int = q.items.size(); if n >= N: return [Q[id].back, folks[id].global_position if folks.has(id) else q.p, Q[id].h + .7]
	var b := Vector3.INF; var bd := 9e9; for i in N: if not F("%s_i%d" % [q.k, i]): var v := World.on(q.items[i][0], q.items[i][1]); var d := v.distance_to(Game.hero.global_position); if d < bd: bd = d; b = v
	return ["%s (%d of %d)" % [Q[id].do, n, N], b, 3.4 if Q[id].item in ["bell", "cairn"] else 1.9]
## things worth a mark on the compass: [where, what]
func marks() -> Array:
	var o := []; var p = Game.hero.global_position; var id: String = str(Game.flags.get("track", ""))
	if Q.has(id): var q: Dictionary = by[id + "1"]; if active(q): for i in q.get("items", []).size(): if not F("%s_i%d" % [q.k, i]): o.append([World.on(q.items[i][0], q.items[i][1]), "item"])
	if Game.stage == 1 and Game.flag("saltask") and not Game.flag("saltdone"): for i in 3: if not Game.flag("salt%d" % i): o.append([Game.story.salts[i], "item"])
	for q in S:
		if q.t in ["farm", "rest"] or done(q): continue
		var d := Vector2(q.p.x - p.x, q.p.z - p.z).length(); if d > (150.0 if q.t != "shard" else 45.0) or d < 6: continue
		if Q.has(q.t):
			if not F("qs_" + q.t): o.append([q.p, "ask"])
		elif q.t == "shard": o.append([q.p, "shard"])
		else: o.append([q.p, "find"])
	if star and star.get("n"): o.append([star.p, "star"])
	if is_instance_valid(Game.main.wrath.fire) and not Game.main.wrath.fire.out: o.append([Game.main.wrath.fire.c, "star"])
	if not Game.flag("sanct") and Sanctuary.ground().distance_to(p) < 420.0: o.append([Sanctuary.ground(), "find"])
	return o + Game.main.wrath.marks()
func journal() -> Array: # [id, title, what to do, tracked]
	var o := []; var id: String = str(Game.flags.get("track", "")); o.append(["", "The Great Song", Game.story.task()[0], id == ""])
	for q in S: if Q.has(q.t) and active(q): var n := got(q); o.append([q.t, Q[q.t].n, Q[q.t].back if q.has("items") and n >= q.items.size() or q.t == "q_ambush" and F("camp_w_ambush") else Q[q.t].do + (" (%d of %d)" % [n, q.items.size()] if q.has("items") else ""), id == q.t])
	return o + Game.main.wrath.journal(id)

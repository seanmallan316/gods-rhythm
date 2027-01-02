extends Node
## The quest, told with the first game's own recordings, across the whole of the isles.
const GOALS := [["", ""], ["Help the village: Marigold, Old Teodor and Pip", "home"], ["Meet Old Teodor in the training ring", "ring"], ["Pip is calling from the lookout tower", "lookout"], ["Find the Singing Stone in the meadow", "stone"], ["Free the Grey Warden in the Whispering Woods", "warden"], ["Follow the singing to the harbour", "dock"], ["Ask the Sea Elder on Shrine Isle, to the east, before you face the Fortress", "shrine"], ["Speak with the Sea Elder", "elder"], ["Cross the Cold Pass to Frostcrown. Something glows in the frozen lake", "icelake"], ["Climb the Crown and find the Rimewing", "peak"], ["The songs are locked in the Hush Fortress, far to the west", "fortress"], ["Open the Song Jar in the fortress", "jar"], ["The Silent Kingdom, in the north-east. Face the Maestro", "organ"], ["The isles sing again. Explore freely", ""]]
const SONGS := {"breath": ["Song of Breath", "GACCAG", "Let everything that has breath praise the LORD. He sends a wind that lifts you up, or fills your sail"], "roots": ["Song of Roots", "ACTTCA", "A song of thanks for the harvest. God makes the seeds grow"], "still": ["Song of Still Waters", "CCGGTA", "“Peace! Be still!” God quiets the sea and the storm"], "morning": ["Song of Morning", "TAGGAT", "A morning song of praise, for a new day"], "mending": ["Song of Mending", "GGAATC", "A prayer for healing. God gives you new strength"], "seeing": ["Song of Seeing", "ATCGCA", "“Call to me, and I will answer you.” Hidden things are shown on your map"], "lio": ["Lio's Song", "TGCCGA", "A daughter's voice, for one who has forgotten it"], "winds": ["Song of Quiet Skies", "TTGGAC", "A prayer in the whirlwind. God lays it to rest"], "timber": ["Song of Timber", "ATGATG", "A prayer for daily bread and daily wood. God provides"], "deep": ["Song of Deep Stone", "GGCATC", "As at Jericho: you sing, and God opens the stone"]}
var L := {}; var lines := {}; var busy := false; var skip := false; var spots := {}; var hits := 0; var t := 0.0; var moral: Node3D
func v(p: String, s: String) -> Array: return Array(s.split(" ")).map(func(k): return p + k)
const M := "marigold_"; const T := "old_teodor_"; const P := "pip_"; const C := "captain_isolde_brine_"; const E := "the_sea_elder_"; const S := "the_song_spirit_"; const X := "the_maestro_"; const D := "the_moralith_"; const RW := "the_rimewing_"; const N := "neve_"; const Z := "narrator_"
func _ready() -> void: lines = JSON.parse_string(FileAccess.get_file_as_string("res://audio/lines.json")); people()
func F(k: String) -> bool: return Game.flag(k)
func put(i: String, n: String, m: String, h: float, p: Vector3, yaw := 0.0, o := {}) -> Folk:
	var f := Folk.make(i, n, m, h, p, yaw); for k in o: f.set(k, o[k])
	add_child(f); return f
func people() -> void:
	var h: Vector3 = World.places.home; spots["ring"] = World.on(h.x - 62, h.z - 58); var dk: Array = Game.main.places.docks[0]; var dd := Vector3(sin(dk[1]), 0, cos(dk[1])); var ds := Vector3(dd.z, 0, -dd.x); var d0: Vector3 = dk[2]; var u0 := d0 - dd * 5.0; spots["dock"] = World.on(u0.x, u0.z); spots["deck"] = dk[0] - dd * 3.0
	var a0 := d0 - dd * 2.6 - ds * 2.4; var a1 := d0 - dd * 7.0 + ds * 2.2; var a2: Vector3 = dk[0] - dd * 5.2 + ds * 1.15; salts = [World.on(a0.x, a0.z), World.on(a1.x, a1.z), Vector3(a2.x, 1.33, a2.z)]
	spots["elder"] = World.on(2210, 1300); spots["jar"] = World.places.fortress + Vector3(0, 0, -29); for k in World.places: if not spots.has(k): spots[k] = World.places[k]
	spots["icelake"] = Vector3(-560, 40.1, -1440)
	put("marigold", "Marigold", "marigold", 1.62, World.on(h.x + 7, h.z + 11), 0, {"idle": "idle", "walks": 1.0}); put("teodor", "Old Teodor", "teodor", 1.68, World.on(h.x - 11, h.z - 8), 1, {"walks": 1.5}); put("pip", "Pip", "pip", 1.18, World.on(300, 1120.4, 9.24), 0, {"float_": 0.0})
	put("spirit", "The Messenger", "spirit", 2.3, World.on(-190, 829, 0.0), 0, {"float_": .5, "hid": true}); var d: Vector3 = spots.dock; put("captain", "Captain Isolde Brine", "captain", 1.82, World.on(d.x + 3, d.z - 5), 0, {"hid": true}); put("tamsin", "Bosun Tamsin", "tamsin", 1.78, World.on(d.x - 3.4, d.z - 6), .4, {"hid": true}); put("wick", "Wick", "wick", 1.6, World.on(d.x + 5.6, d.z - 8.6), -.4, {"hid": true}); put("oyo", "Oyo", "oyo", 1.25, World.on(d.x - 6, d.z - 9), .6, {"hid": true})
	put("elder", "The Sea Elder", "elder", 3.6, spots.elder, 2, {}); put("neve", "Neve", "neve", 1.5, Vector3(-560, 40.1, -1440), 1, {"float_": .02}); put("wwoman", "Hesta of Amber Vale", "marigold", 1.6, World.on(980 + 6, 640 + 9), 0, {"walks": 5.0}); put("wman", "Old Bram", "teodor", 1.7, World.on(980 - 8, 640 + 3), 1, {"walks": 5.0}); put("salt1", "Saltwick Sailor", "tamsin", 1.75, World.on(1330 + 5, 1080 + 8), 0, {"walks": 4.0}); put("frost1", "Frostvil Watchman", "wick", 1.62, World.on(-330 + 6, -1290 + 8), 0, {"walks": 4.0})
	place()
func place() -> void: # where each one stands at this point of the tale
	var s: int = Game.stage; var f := Game.folk; var h: Vector3 = World.places.home; if s == 2: move("teodor", spots.ring)
	if s in [4, 5]: f.pip.hid = true
	elif s >= 6: move("pip", World.on(h.x + 3, h.z - 12)); f.pip.walks = 6.0; f.pip.hid = false
	f.spirit.hid = not F("stone"); for k in ["captain", "tamsin", "wick", "oyo"]: f[k].hid = s < 6
	if s == 1 and not F("saltdone"): for i in 3: if not F("salt%d" % i): item("salt%d" % i, salts[i] + Vector3(0, .82, 0), "Take the sea-salt", "saltpot", got_salt.bind(i), 1.15, true)
	if s == 1 and not F("net"): item("net", World.on(-262, 1290), "Take down the net", "nets", got_net, .85)
	if s >= 11 and not F("jar"): var c: Vector3 = World.places.fortress; item("jar", Vector3(c.x, c.y + .12, c.z - 29.5), "Open the Song Jar", "jar", jar, 1.0)
	if s >= 2 and s < 4 or F("staff"): if not F("dummies"): dummies()
## he left in the very moment something ended: take it up again
func resume() -> void:
	if s_on: return
	if F("jar") and Game.stage in [11, 12]: s_on = true; await say([X + "86e82730"]); go(13)
	elif F("stone") and not F("song_breath"): s_on = true; stone_sung()
	elif F("camp_warden") and Game.stage == 5: s_on = true; warden(null)
	elif (F("camp_maestro") or F("fin_on")) and not F("done"): s_on = true; ending(null)
	if Game.newtale: Game.newtale = false; get_tree().create_timer(4.0, false).timeout.connect(func(): Game.hud.found("The Silence Has Returned", "The last chapter of the tale has been written anew. Two brothers, a kingdom under the sea, and the Maestro are waiting for you once more.", "song"); Game.hud.goal())
	s_on = false
var s_on := false
func move(k: String, p: Vector3) -> void: var f: Folk = Game.folk[k]; f.global_position = p; f.home = p; f.goal = p
var salts := []
func item(k: String, p: Vector3, label: String, mesh: String, f: Callable, s := 1.0, crate := false) -> void:
	if Game.main.life.quest.has(k): return
	var m := Kit.node(mesh, p, 0, s); add_child(m); Game.main.life.quest[k] = {"p": p - Vector3(0, .8 if crate else 0.0, 0), "r": 2.4, "label": label, "f": f, "node": m, "up": 1.9}
	if crate: # it stands on a crate of its own, so that no grass can hide it
		var b := StaticBody3D.new(); b.collision_layer = 8; b.collision_mask = 0; b.position = p - Vector3(0, .41, 0); b.rotation.y = p.x; b.add_child(Kit.node("crate")); var c := CollisionShape3D.new(); var x := BoxShape3D.new(); x.size = Vector3(.8, .8, .8); c.shape = x; b.add_child(c); add_child(b)
func take(k: String) -> void:
	var q = Game.main.life.quest.get(k); if q: q.node.queue_free(); Game.main.life.quest.erase(k)
	Game.put(k); Snd.play("sfx_treasure", -4); Game.fx.sparks(Game.hero.global_position + Vector3(0, 1.3, 0), 10, Color(1, .9, .5))
func got_salt(i: int) -> void:
	take("salt%d" % i); var n := 0; for j in 3: n += int(F("salt%d" % j))
	Game.hud.toast("Sea-salt: %d of 3" % n if n < 3 else "Three pots! Marigold is waiting in the village.")
func got_net() -> void: take("net"); Game.hud.toast("Teodor's net! He'll be glad.")
func dummies() -> void: pass   # they stand in the ring from the beginning (places.gd)
## the tale only ever moves on; what he has already done on his own is not asked of him again
func go(n: int) -> void:
	if n <= Game.stage: return
	for q in [[4, "stone", 5], [5, "warden", 6], [8, "elder", 9], [9, "neve", 10], [10, "rimewing", 11]]: if n == q[0] and F(q[1]): n = q[2]
	Game.stage = n; Snd.play("ui_quest", -2); Game.hud.goal(); place(); Game.keep()
## what is asked of him at this very moment, in plain words, exactly where it is, and how high above it the sign hangs
var now := ["", Vector3.INF, 2.0]; var nowt := 0.0
func goal_at() -> Vector3: return now[1]
func who(k: String) -> Array: var f: Folk = Game.folk[k]; return [f.global_position, f.tall + .7]
func pip_up() -> Array: # as long as he is below, the sign stands at the foot of the ladder
	return who("pip") if Game.hero.global_position.y > Game.folk.pip.global_position.y - 2.0 else [World.on(300, 1122.9), 2.4]
func task() -> Array:
	var s: int = Game.stage; var L = Game.main.life; var x := ""; var w := [Vector3.INF, 2.0]
	match s:
		1:
			var n := int(F("salt0")) + int(F("salt1")) + int(F("salt2"))
			if not F("saltask"): x = "Talk to Marigold in the village"; w = who("marigold")
			elif n < 3:
				x = "Gather the blue pots of sea-salt by the dock (%d of 3)" % n; var bd := 9e9
				for i in 3: if not F("salt%d" % i): var d: float = salts[i].distance_to(Game.hero.global_position); if d < bd: bd = d; w = [salts[i], 2.6]
			elif not F("saltdone"): x = "Bring the salt to Marigold"; w = who("marigold")
			elif not F("netask"): x = "Talk to Old Teodor in the village"; w = who("teodor")
			elif not F("net"): x = "Find Teodor's fishing net, west of the village"; w = [World.on(-262, 1290), 3.2]
			elif not F("netdone"): x = "Bring the net to Old Teodor"; w = who("teodor")
			else: x = "Climb the ladder of the lookout tower and talk to Pip"; w = pip_up()
		2:
			w = who("teodor"); x = "Meet Old Teodor in the training ring"
			if F("train0") and not F("train1"): x = "In the ring: strike four times in a row ({attack})"; w = [spots.ring, 3.4]
			elif F("train1"): x = "In the ring: hold {attack}, wait for the glow, let go"; w = [spots.ring, 3.4]
		3: x = "Pip is calling: climb the ladder of the lookout tower"; w = pip_up()
		4:
			x = "Go to the Singing Stone in the meadow"; w = [World.places.stone, 7.0]
			if Game.hero.global_position.distance_to(World.places.stone) < 14.0: x = Keys.say("Answer the Stone: hold {helix} and press the notes it shows you")
		5: x = "Free the Grey Warden in the Whispering Woods"; w = [World.places.warden, 5.0]
		6: x = "Talk to Captain Brine at the harbour"; w = who("captain")
		7:
			if Game.hero.boat: x = "Sail east to Shrine Isle and find the Sea Elder"; w = who("elder")
			elif Game.hero.global_position.distance_to(Game.folk.elder.global_position) < 420.0: x = "Talk to the Sea Elder on Shrine Isle"; w = who("elder")
			else: x = "Board the Refrain at the end of the dock"; w = [Game.boat.global_position, 6.5]
		8: x = "Talk to the Sea Elder on Shrine Isle"; w = who("elder")
		9: x = "Go north to Frostcrown. Talk to Neve on the frozen lake"; w = who("neve")
		10: x = "Climb the Crown and talk to the Rimewing"; w = [Game.griffin.global_position, 4.2]
		11: x = "Fly west to the Hush Fortress"; w = [World.places.fortress, 9.0]
		12: x = "Open the Song Jar in the great hall of the Fortress"; w = [L.quest.jar.p if L.quest.has("jar") else spots.jar, 3.2]
		13:
			if not F("k_done"): x = "The sea is calling. Board the Refrain and sail out" if not Game.hero.boat else "Sail on. The Lumari want to show you something"; w = [Game.boat.global_position, 6.5] if not Game.hero.boat else [Vector3.INF, 2.0]
			elif not F("passed"): x = "Show the Moralith what you have learned. He guards the sea before the Silent Kingdom, in the north-east"; w = [gate_at(), 14.0]
			elif not F("brother"): x = "The Umbralith sits on the highest tower of the Silent Kingdom. Face him" if not Game.main.brother.on else Keys.say(("When he draws his breath his throat glows: " + ("drown it! {attack}" if F("arm_tide") else "{spark}!")) if Game.main.brother.st != "down" else "He is down! Strike at his throat!"); w = [World.places.organ + Vector3(0, 0, 30), 40.0] if not Game.main.brother.on else [Vector3.INF, 2.0]
			else: x = "Face the Maestro at the Silent Organ"; w = [World.places.organ, 9.0]
		14: x = "The isles sing again. Free the silent camps (%d of 21)" % Game.num("freed")
	var kq: Array = Game.main.king.goal(); if kq: return kq
	return [x, w[0], w[1]]
var beam_: MeshInstance3D
## a pillar of soft gold over the goal, to be seen from afar
func sign_post() -> void:
	if beam_ == null: beam_ = MeshInstance3D.new(); var q := QuadMesh.new(); q.size = Vector2(1, 1); beam_.mesh = q; var m := Kit.sm("beacon"); m.render_priority = 5; beam_.material_override = m; beam_.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF; beam_.custom_aabb = AABB(Vector3(-30, -10, -30), Vector3(60, 200, 60)); beam_.physics_interpolation_mode = Node.PHYSICS_INTERPOLATION_MODE_OFF; add_child(beam_)
	var g: Vector3 = now[1]; beam_.visible = g != Vector3.INF and not Game.inside and not busy and Game.cam.shot == [] and not Game.hero.gone and not Game.main.under and not Game.main.sunk
	if beam_.visible: beam_.global_position = g + Vector3(0, now[2] * .35, 0)
# ---------------------------------------------------------------- speaking
func say(q: Array, who = null) -> void:
	busy = true; Game.hero.lock = true; var f0 = null; takes = take0; Game.main.near_faces(true)
	for l in q:
		var n: String; var x: String; var id := ""
		if l is Array: n = l[0]; x = l[1]
		else: id = l; n = lines[l][0] if lines.has(l) else ""; x = lines[l][1] if lines.has(l) else ""
		for k in Game.folk: Game.folk[k].speaking = Game.folk[k].nm == n; if Game.folk[k].nm == n: f0 = Game.folk[k]
		if f0: frame_on(f0)
		var d := Snd.say(id) if id else 0.0; if d <= 0.0: Snd.mumble(n, x.length())
		Game.hud.speak(n, Keys.say(x)); var tm := 0.0; if "G A C, C A G" in x and F("song_breath"): Game.hud.follow = "breath"
		skip = false; var max_ := maxf(d + .5, 1.6 + x.length() * .045)
		while tm < max_:
			await get_tree().process_frame; tm += get_process_delta_time()
			if tm > .2 and (Keys.hit("use") or Keys.hit("jump") or Keys.hit("attack") or skip):
				Keys.eat("use"); Keys.eat("jump"); Keys.eat("attack"); skip = false; if Game.hud.typed(): break
				Game.hud.type_all()
		Snd.hush()
	for k in Game.folk: Game.folk[k].speaking = false
	if lamp: lamp.visible = false
	Game.main.near_faces(false)
	Game.hud.speak("", ""); Game.cam.shot = keep_shot; Game.hero.lock = false; busy = false
## as in a film: chest and hands for one line, the face for the next, from that side of Asa's shoulder where nothing is in the way
var take0 := 0; var takes := 0; var side_ := 1.0; var lamp: OmniLight3D
func face_of(f: Folk) -> Vector3: var T := maxf(f.tall, .7); return f.body.bone("Head") + Vector3(0, T * .045, 0) if f.body else f.beast.sk.global_transform * f.beast.sk.get_bone_global_pose(f.beast.B.head).origin if f.beast.B.has("head") else f.head()
var framed: Folk; var aim := Vector3.ZERO; var mine := []
## whoever stands up or leans stays in the picture: the camera goes softly with the face
func follow(dt: float) -> void:
	if not busy or mine.is_empty() or not is_same(Game.cam.shot, mine) or not is_instance_valid(framed): return
	var d = (face_of(framed) + aim - mine[1]) * (1.0 - exp(-dt * 4.0)); mine[1] += d; mine[0] += d * .8; lamp.global_position += d
func frame_on(f: Folk) -> void:
	var h: Vector3 = Game.hero.global_position; var d := f.global_position - h; d.y = 0; if d.length() > 14: return
	if d.length() < .05: d = Vector3(0, 0, 1)
	Game.hero.face = atan2(d.x, d.z); d = d.normalized(); var T := maxf(f.tall, .7); var face := face_of(f)
	var bow := 0.0; if f.body and f.body.fd: bow = clampf((f.body.sk.global_transform * f.body.sk.get_bone_global_pose(f.body.head) * f.body.F0).basis.z.normalized().y * .8, -.34, .15) # who bows his head is seen from lower down
	var close := takes % 2 == 1; takes += 1; var r := minf(T, 2.2) * (.80 if close else 1.22) if f.body else T * (1.7 if close else 2.4); var best := []
	for z in [side_, -side_]:
		for a in [.40, .70, .24]:
			var v := (-d).rotated(Vector3.UP, a * z); var c := face + v * r + Vector3(0, T * (.02 if close else .06), 0); c.y += bow * r; c.y = maxf(c.y, World.h(c.x, c.z) + .45) if not Game.inside else c.y
			if best.is_empty() and _clear(face, c) and Vector2(c.x - h.x, c.z - h.z).length() > .5: best = [c, z]
	if best.is_empty(): var s := d.cross(Vector3.UP); var m := h.lerp(f.global_position, .55); best = [m + s * (1.9 + f.tall * .9) - d * (1.1 + f.tall * .4) + Vector3(0, f.tall * .55 + .75, 0), 1.0]; best[0].y = maxf(best[0].y, World.h(best[0].x, best[0].z) + .5)
	var T2 := minf(T, 2.2); side_ = best[1]; var to := face - Vector3(0, T2 * (.022 if close else .090), 0) + d.cross(Vector3.UP) * T2 * .05 * side_; var fv := 37.0 if close else 40.0; var c0: Vector3 = best[0]; mine = [c0.lerp(to, .07), to, .55, fv - 1.5]; Game.cam.shot = mine; framed = f; aim = to - face
	if not lamp: lamp = OmniLight3D.new(); lamp.shadow_enabled = false; lamp.light_color = Color(1, .93, .82); lamp.omni_attenuation = .8; add_child(lamp)
	lamp.visible = true; lamp.omni_range = T2 * 1.5; lamp.light_energy = 1.8; lamp.global_position = face + (c0 - face).normalized().rotated(Vector3.UP, .55 * side_) * T2 * .75 + Vector3(0, T2 * .22, 0) # a soft light on the one who speaks
	Game.cam.position = c0; Game.cam.look_at(to); Game.cam.fov = fv; Game.cam.reset_physics_interpolation() # a clean cut, and then ever so slowly nearer
func _clear(a: Vector3, b: Vector3) -> bool: var q := PhysicsRayQueryParameters3D.create(a, b + (b - a).normalized() * .3, 1 | 2 | 8 | 16); q.exclude = [Game.hero.get_rid()]; return Game.hero.get_world_3d().direct_space_state.intersect_ray(q).is_empty()
func learn(k: String, n: String, how: String) -> void: Game.put(k); Snd.play("sfx_learned_1", 0); Game.hud.found(n, how, "move"); Game.keep()
func song(k: String) -> void: Game.put("song_" + k); Snd.play("sfx_learned_2", 0); Game.hud.follow = k; Game.hud.found(SONGS[k][0], "%s. Hold {helix} and play:" % SONGS[k][2], "song", SONGS[k][1]); Game.keep()
func news(id: String) -> bool:
	if id.begins_with("q_"): return Game.main.wilds.news(id)
	if id.begins_with("s_"): return Game.main.wrath.news(id)
	var s: int = Game.stage
	match id:
		"marigold": return s == 1 and not F("saltdone") and (not F("saltask") or F("salt0") and F("salt1") and F("salt2")) or s == 5 and not F("mend")
		"morwenna": return not F("k_queen") or F("k_pray") and not F("k_done")
		"wenna": return not F("k_wenna")
		"teodor": return F("k_done") and not F("k_home") or s == 1 and not F("netdone") and (not F("netask") or F("net")) or s == 2
		"pip": return s == 1 and not F("pipdone") or s == 3
		"captain": return s == 6
		"tamsin": return s >= 6 and not F("dash")
		"wick": return s >= 6 and not F("glide")
		"elder": return s >= 7 and not F("elder")
		"neve": return not F("neve") and s >= 5
	return false
var vis := {}; var keep_shot := []
func nth(k: String) -> int: vis[k] = vis.get(k, -1) + 1; return vis[k]
func talk(id: String) -> void:
	if busy: return
	if id.begins_with("q_"): Game.main.wilds.talk(id); return
	if id.begins_with("s_"): Game.main.wrath.talk(id); return
	if id in ["morwenna", "brannoc", "wenna"]: Game.main.king.talk(id); return
	if id == "teodor" and F("k_done") and not F("k_home"): await say([T + "sea1", T + "sea2", T + "sea3"]); Game.put("k_home"); Game.hero.hpmax += 2; Game.hero.hp = Game.hero.hpmax; Game.hud.pulse("life"); Snd.play("sfx_restore_1", -2); Game.hud.found("Son of Two Shores", "Found by a fisherman, kept by God. Your life grows.", "life"); Game.keep(); return
	var s: int = Game.stage; var f = Game.folk.get(id); if f: f.said += 1
	match id:
		"marigold":
			if s == 1:
				if not F("saltask"): await say(v(M, "7714a18e 7797e920 45461266")); Game.put("saltask"); Game.hud.goal()
				elif not F("saltdone"):
					var c := int(F("salt0")) + int(F("salt1")) + int(F("salt2"))
					if c < 3: await say([M + "a8bc493a"] if c == 1 else [M + "d37fdeb9"] if c == 2 else ["marigold_b24a19be"])
					else: await say(v(M, "a17b6a2e 70b7f545 bcebe9d4 ff2d91de") + ["marigold_1ed0de30"]); Game.put("saltdone"); Game.hero.hp = Game.hero.hpmax; Game.hud.pulse("life"); Game.hud.toast("A warm honey roll. Life full!"); learn("leap", "Rolling Leap", "{jump} during a roll."); morning()
				else: await say([M + "2f16c803"])
			elif s == 2: await say([M + "172d09c8"])
			elif s == 3: await say([M + "642ec5e0"])
			elif s < 6:
				await say([M + "f9024909"]); if not F("mend"): Game.put("mend"); song("mending")
			elif s < 8: await say(v(M, "3635cfe1 89c3c258"))
			elif s >= 14: await say([["marigold_9af2904b", "marigold_06419418", "marigold_30bbbec4"][nth(id) % 3]])
			else: await say(v(M, ["13b0bc00", "06768729", "e794d259"][nth(id) % 3]))
		"teodor":
			if s == 1:
				if not F("netask"): await say([T + "f1155278", "old_teodor_f9286730", "old_teodor_c4357242"]); Game.put("netask"); Game.hud.goal()
				elif not F("netdone"):
					if not F("net"): await say(["old_teodor_e4a2b481"])
					else: await say(v(T, "842ef2b3 94ba3756")); Game.put("netdone"); morning()
				else: await say([T + "04a72ba2"])
			elif s == 2:
				if not F("train0"): await say(v(T, "46f3e393 0af00049 332391d4 e26ecdea 197b3d93")); Game.put("staff"); Game.put("train0"); Snd.play("sfx_learned_2", 0); Game.hud.found("Teodor's Staff", "{attack} strikes. Keep the beat for four blows. Hold it, wait for the glint and let go: the Whirlwind.", "staff"); hits = 0; Game.hud.toast("Show Teodor: strike four times in a row.")
				else: await say([T + "8a336431"])
			elif s == 3: await say([T + "277fa5ae"])
			elif s < 6: await say([T + "99caa9ff"])
			elif s < 8: await say(v(T, "6aedb2d9 36c0531e"))
			elif s >= 14: await say([["old_teodor_a52423d6", "old_teodor_ea753f4d"][nth(id) % 2]])
			else: await say([T + "8f2d79c3"])
		"pip":
			if s == 1:
				if not F("pipdone"): await say(v(P, "92d50c8e 3fc9e6e2 78cbdd89 c20d2271 2723ba5d 1dd8efcc") + ["pip_00d62e61"]); Game.put("pipdone"); learn("echo", "Second Leap", "{jump} again in the air."); morning()
				else: await say([P + "0674c623"])
			elif s == 2: await say([P + "5c509810"])
			elif s == 3: await taken()
			elif s < 8: await say(v(P, "528357a0 c83647b4"))
			elif s >= 14: await say([["pip_937eec0e", "pip_4b4ee6c3"][nth(id) % 2]])
			else: await say(v(P, "b1a0daf4" if nth(id) % 2 else "637b082e"))
		"spirit": await say([S + "da29d250"])
		"captain":
			if s == 6: await say(v(C, "dcc0c116 c35482f4 767a237a 0bda025e ccb83ccc 8279b6bd")); go(7); Game.hud.toast("The Refrain is yours. Go to the end of the dock and climb aboard.", 7)
			else: await say([C + "843ea410"])
		"tamsin":
			if not F("dash"): await say(v("bosun_tamsin_", "8e637de8 b524f5bc f2f4eec0") + ["bosun_tamsin_3f660aeb"]); learn("dash", "Tempo Roll", "Longer safety while you roll."); 
			else: await say(["bosun_tamsin_66ed2e2d"])
		"wick":
			if not F("glide"): await say(v("wick_", "438590dc 56bce9a3 06686b55 4a0409c6") + ["wick_6ffbebb5"]); learn("glide", "Squirrel Flight", "Hold {jump} while falling: the cape opens from your wrists to your ankles. Stick back climbs, forward dives.")
			else: await say(["wick_438590dc"])
		"oyo": await say(v("oyo_", "e0fc2db9 aa76ada8"))
		"elder":
			if not F("elder"):
				await say(v(E, "e85f1ff1 7c64e602 acca90c6 67ec965c 12f14679")); Game.put("elder"); learn("tide", "Diver's Breath", "Swim faster and hold your breath longer."); song("still"); if Game.stage in [7, 8]: go(9)
			else: await say([E + "ef0fb9a8"])
		"neve":
			if not F("neve"):
				await say(v(N, "33f7d8ef 713f6e73 413b3e98 ae09cf54 c12cd5c4")); Game.put("neve"); song("morning"); await boots(); if Game.stage == 9: go(10)
			elif not F("boots"): await say([N + "f1cd0b31"]); await boots()
			else: await say([N + ["f1cd0b31", "fc090834", "e277a6cf", "647ecb53"][nth(id) % 4]])
		"rimewing": await say(v(RW, "b1be03ba fb454110 96d8e4de a7b8973c 59c137b9 275c60d4")); Game.put("rimewing"); Snd.play("sfx_griffin", 0); Game.hero.hpmax += 2; Game.hero.hp = Game.hero.hpmax; Game.hud.found("The Rimewing", "He will carry you anywhere. {use} beside him to fly.", "The Rimewing"); if Game.stage in [9, 10]: go(11)
		"darach": Game.put("darach"); Snd.play("sfx_horse", 0); Game.fx.bloom(Game.horse.global_position, 4); Game.hud.found("Darach", "A horse of the old forest, sent to carry you. Call him anywhere with {call}.", "Darach"); Game.keep()
		"wwoman": await say([["hesta_336a6f7c", "hesta_02891185", "hesta_0dfb2a18"][nth(id) % 3]])
		"wman": await say([["bram_32170a79", "bram_8a27789b"][nth(id) % 2]])
		"salt1": await say([["sailor_cf199455", "sailor_94ad1094"][nth(id) % 2]])
		"frost1": await say([["watchman_47c5dcc2", "watchman_893a2bbc"][nth(id) % 2]])
func morning() -> void:
	if Game.stage == 1 and F("saltdone") and F("netdone") and F("pipdone"): go(2)
	else: Game.hud.goal(); Game.keep()
func taken() -> void:
	busy = true; Snatch.warm(); Game.sky.storm_to = .6; await say(v(P, "4cc1fa4f faa69783")); busy = true; Game.hero.lock = true; Game.sky.storm_to = 1.0; Game.sky.forced = true; var sn := Snatch.new(); add_child(sn); await sn.play(); Game.hero.lock = true
	# the grown-ups have come running; he climbs down to them
	Game.hud.fade(1); await get_tree().create_timer(.7, false).timeout; var was := {}; var ho: Player = Game.hero
	for q in [["marigold", -1.5], ["teodor", 1.3]]: var f: Folk = Game.folk[q[0]]; was[f] = [f.home, f.hid]; f.hid = false; move(q[0], World.on(300.0 + q[1], 1133.4))
	ho.velocity = Vector3.ZERO; ho.global_position = World.on(300.0, 1131.0, .1); ho.go("ground"); ho.face = 0.0; ho.lastface = 0.0; ho.reset_physics_interpolation(); Game.cam.reset_physics_interpolation(); await get_tree().create_timer(.25, false).timeout; Game.hud.fade(0)
	await say([M + "629bd27e", T + "f2619f18", T + "90cdcedb"]);
	for f in was: f.home = was[f][0]; f.goal = was[f][0]; f.hid = was[f][1]
	Game.put("helix"); Game.sky.forced = false; Game.sky.storm_to = .2; go(4); Game.hud.toast("The Helix hums. Hold {helix} and play its four notes. The Singing Stone stands north, in the meadow.", 8)
func aboard() -> void: pass
func blow(n: int) -> void: # strokes in the ring
	if Game.stage != 2 or not F("train0") or busy or Game.hero.global_position.distance_to(spots.ring) > 15.0: return
	if n == 5 and not F("train1"): Game.hud.toast("A fine whirl! But first show four blows, one after the other.", 4); return
	if n >= 4 and not F("train1"): Game.put("train1"); Snd.say(T + "cf3a366d"); Game.hud.toast("Now hold {attack}, wait for the glow, and let go: a full whirl!", 7)
	if n == 5 and F("train1"): Game.put("train2"); await get_tree().create_timer(1.0, false).timeout; await say(v(T, "f2ddc694 d12ebf12 464d9cd5 781427df e35f66fb") + ["old_teodor_f0316622"]); go(3)
func freed(f: Foe) -> void:
	if f.kind == "warden": Game.put("camp_warden"); warden(f); return
	if f.kind == "maestro": Game.put("camp_maestro"); ending(f); return
	if f.camp == "": return
	if f.camp.begins_with("w_"): Game.main.wilds.freed(f); return
	for o in Game.foes: if is_instance_valid(o) and o != f and o.camp == f.camp and o.alive(): return
	Game.put("camp_" + f.camp); if not f.camp.begins_with("f"): Game.put("freed", Game.num("freed") + 1)
	var fp := f.global_position; for i in 5: Game.main.life.pick("gem", fp + Vector3(0, 1.2, 0))
	Game.keep(); await film_over()
	if f.camp.begins_with("f"): Game.hud.toast("The guards remember their song.")
	else: Snd.play("sfx_restore_1", 2); Game.fx.bloom(fp, 14); Game.hud.found("The land sings again", "Colour returns. %d of 21 silent camps freed." % Game.num("freed"), "song")
	Game.keep()
func film_over() -> void: while is_instance_valid(Film.now) or Game.mode != "play": await get_tree().process_frame
func warden(_f: Foe) -> void:
	await get_tree().create_timer(2.6, false).timeout; await film_over(); Game.folk.pip.hid = false; var p = Game.hero.global_position + Vector3(sin(Game.hero.face), 0, cos(Game.hero.face)) * 2.4; move("pip", World.on(p.x, p.z)); Game.fx.bloom(World.on(p.x, p.z), 2); await say(v(P, "3b73ffe2 b92f22a3 ff1df073 3257651c 7ef8363e")); Game.hero.hpmax += 2; Game.hero.hp = Game.hero.hpmax; Game.put("warden"); Game.hud.fade(1); await get_tree().create_timer(.7, false).timeout; go(6); Game.hud.fade(0)
func jar() -> void: take("jar"); Snd.play("sfx_chest_1", 0); Snd.play("sfx_restore_1", 0); Game.fx.bloom(Game.hero.global_position, 16); Game.shake(.5); await get_tree().create_timer(1.4, false).timeout; await say([X + "86e82730"]); go(13); Game.hud.toast("The stolen songs fly home. But something in the deep is still calling you. Sail out to sea.", 8)
func boss_near() -> void:
	if F("bossmet") or not F("brother") or Game.main.finale.on or not Film.can(): return
	Game.put("bossmet"); var mz = null; for z in Game.foes: if is_instance_valid(z) and z.kind == "maestro" and z.alive(): mz = z
	if mz: busy = true; Film.tyrant(mz); while is_instance_valid(Film.now): await get_tree().process_frame
	Film.freeze(40.0); await say([Z + "4a18f884"] + v(X, "88229439 7774a034 c2eb10f7")); Film.freeze(.02); Game.hud.toast(Keys.say("No blow goes through his silence. Strike the golden notes back at him with {attack}!"), 8)
## his end, and what comes after it, is told in finale.gd
func ending(_f) -> void: Game.main.finale.resume()
## from one picture to the next without a way between them
func cut_to(q: Array) -> void: Game.cam.position = q[0]; Game.cam.look_at(q[1]); Game.cam.fov = q[3]; Game.cam.reset_physics_interpolation()
var met_m := false
## he needs deep water all the way round the boat
func sea_room() -> bool:
	var b: Node3D = Game.boat; var f := Vector3(sin(b.face), 0, cos(b.face)); var p := b.global_position + f * 36.0 + Vector3(f.z, 0, -f.x) * 7.0; var F_ := (b.global_position - p) * Vector3(1, 0, 1); F_ = F_.normalized(); var L := Vector3(F_.z, 0, -F_.x)
	for v: Vector3 in Moralith.ROUND + [Vector3(40, 0, -25), Vector3(60, 0, -55), Vector3(0, 0, 36)]: var q := p + L * v.x + F_ * v.z; if World.h(q.x, q.z) > -7.5: return false
	return true
func serpent() -> void:
	met_m = true; busy = true; Game.hud.film_to = 1.0; var b: Node3D = Game.boat; var h: Player = Game.hero; h.lock = true; b.v = minf(b.v, 2.0); Game.sky.forced = true; Game.sky.storm_to = .75
	var f := Vector3(sin(b.face), 0, cos(b.face)); var r := Vector3(f.z, 0, -f.x); var p := b.global_position + f * 36.0 + r * 7.0; p.y = 0
	moral = Moralith.new(); moral.position = p; moral.rotation.y = atan2(b.global_position.x - p.x, b.global_position.z - p.z); add_child(moral); Snd.play("sfx_moralith", 0, .7)
	# first only the sea: it darkens. Then something long cuts through it, from side to side, and goes once round the boat
	var M: Moralith = moral; var B := b.global_position; B.y = 0.0; var to_ := M.F; var l_ := M.L; var tm := 0.0; var n := 0; M.come(Moralith.ROUND, 17.0)
	while not M.there() and tm < 24.0:
		await get_tree().process_frame; var dt := get_process_delta_time(); tm += dt; b.v = 0.0; var hd := M.u.front(); var a: Array; var want := 0 if tm < 5.6 else 1 if tm < 11.4 else 2
		if want == 0: a = [B + to_ * 11.0 + l_ * 5.0 + Vector3(0, 3.4, 0), p + l_ * 2.0 + to_ * 10.0 + Vector3(0, 2.0, 0), 3.0, 46.0] # over Asa's shoulder: a row of spines comes out of the swell
		elif want == 1: a = [B - to_ * 6.0 + l_ * 46.0 + Vector3(0, 40.0 - tm * .8, 0), B + to_ * 2.0 + Vector3(0, 0, 0), 2.0, 50.0] # from above: how long he is, and how he winds
		else: a = [B + to_ * 4.5 - l_ * 2.6 + Vector3(0, 3.0, 0), hd.lerp(B - l_ * 22.0, .35) + Vector3(0, 1.4, 0), 2.6, 50.0] # on the deck: he slides past as near as a street
		Game.cam.shot = a; if want != n: n = want; cut_to(a); if want == 1: Snd.play("sfx_rogue_wave", -6, .9)
		Game.shake(.06 + .16 * smoothstep(40.0, 16.0, hd.distance_to(B))); b.bv += sin(tm * 2.6) * .10 * smoothstep(44.0, 18.0, hd.distance_to(B))
	M.rise(); Snd.play("sfx_moralith", 4); Game.sky.flash = 1.0; Snd.play("sfx_thunder_near_1", -2); Game.shake(.9); Game.rumble(1.0, .8); Film.title("The Moralith", "Keeper of the deep since the first tide"); tm = 0.0; cut_to([b.global_position + to_ * 12.0 - l_ * 9.0 + Vector3(0, 3.4, 0), p + Vector3(0, 4.0, 0), 3.2, 46.0])
	while tm < 7.0: await get_tree().process_frame; tm += get_process_delta_time(); var k := clampf(tm / 7.0, 0, 1); moral.eyes = smoothstep(1.0, 2.6, tm); b.bv += sin(tm * 3.0) * .22 * (1.0 - k); Game.cam.shot = [b.global_position + to_ * (12.0 + 2.5 * k) - l_ * (9.0 + 1.5 * k) + Vector3(0, 3.4 - 1.0 * k, 0), p + Vector3(0, 4.0 + 7.5 * k, 0), 3.0, 46.0 + 3.0 * k]; if k < .5: Game.shake(.35)
	busy = false; var near := [p + to_ * 21.0 + l_ * 7.0 + Vector3(0, 13.0, 0), p + Vector3(0, 15.0, 0), 1.3, 40.0]; var near2 := [p + to_ * 19.0 - l_ * 10.0 + Vector3(0, 12.6, 0), p + Vector3(0, 15.2, 0), 1.3, 40.0]; var high := [p + to_ * 30.0 + l_ * 13.0 + Vector3(0, 24.0, 0), p - to_ * 2.0 - l_ * 4.0 + Vector3(0, 9.0, 0), 1.0, 50.0]; var wide := [p + to_ * 24.0 + l_ * 40.0 + Vector3(0, 17.0, 0), p + to_ * 8.0 - l_ * 10.0 + Vector3(0, 6.0, 0), .5, 48.0]
	var says := v(D, "0e2314d2 98890e24 7eb8d202 a90d8cba 66a8fd5b")
	for i in says.size():
		keep_shot = [near, high, wide, near2, near][i]; Game.cam.shot = keep_shot; cut_to(keep_shot); await say([says[i]]); h.lock = true
	keep_shot = []; Game.put("moralith"); song("roots"); tm = 0.0; Snd.play("sfx_moralith", 0, .85); M.go_down(1.0); cut_to([b.global_position + to_ * 9.0 - l_ * 8.0 + Vector3(0, 4.6, 0), p + l_ * 4.0 + Vector3(0, 9.0, 0), 1.6, 48.0])
	while tm < 9.5 and not M.gone(): await get_tree().process_frame; tm += get_process_delta_time(); moral.eyes = clampf(1.0 - tm / 3.0, 0.0, 1.0); Game.cam.shot = [b.global_position + to_ * 9.0 - l_ * 8.0 + Vector3(0, 4.6, 0), p + l_ * (4.0 + tm * 1.5) + Vector3(0, maxf(2.0, 10.0 - tm * 1.6), 0), 1.6, 48.0]; b.bv += sin(tm * 3.4) * .10
	moral.queue_free(); moral = null; Game.hud.film_to = 0.0; Game.hud.unreel(); Game.cam.shot = []; h.lock = false; Game.sky.storm_to = 0.0; Game.sky.forced = false; if Game.stage == 7: go(8)
## where the Moralith waits: on the way from Asa to the last island, out in the sea
func gate_at() -> Vector3: var o: Vector3 = World.places.organ; var p: Vector3 = Game.hero.global_position; var d := Vector3(p.x - o.x, 0, p.z - o.z); return Vector3(o.x, 0, o.z) + (d.normalized() if d.length() > 1.0 else Vector3.BACK) * 590.0
func played(k: String) -> void: # a whole song from the Helix
	if Game.main.watch.want: Game.main.watch.sang(k); return
	var h: Player = Game.hero; if not F("song_" + k): return
	Snd.play("sfx_restore_1", -2); Game.fx.bloom(h.global_position, 5); Grace.beam(h.global_position); Game.stir(h.global_position, 2); Game.main.fauna.sung(h.global_position)
	match k:
		"breath" when h.boat: h.boat.breathe(); h.lock = false
		"breath": h.velocity.y = 19; h.go("air"); h.lock = false; Game.hud.toast("God sends a wind!"); h.body.play("jump", .05, 1.0, .42); Snd.play("amb_wind_1", 0)
		"mending": h.hp = minf(h.hpmax, h.hp + 6); Game.hud.pulse("life")
		"still" when is_instance_valid(Game.main.wrath.fire) and not Game.main.wrath.fire.out: Game.main.wrath.fire.rain()
		"still": Game.sky.storm_to = 0; Game.sky.wt = 400; Game.hud.toast("Peace. The waters lie still.")
		"morning": create_tween().tween_property(Game.sky, "hour", 32.5 if Game.sky.hour > 8.5 else 8.5, 4.0); Game.hud.toast("This is the day the LORD has made. The sun rises.")
		"roots": Game.hud.toast("The seeds spring up. Thank God for the harvest."); for i in 3: Game.main.life.pick("gem", h.global_position + Vector3(0, .5, 0))
		"lio": lio()
		"winds", "timber", "deep": Game.main.wrath.sung(k)
		"seeing": Game.put("see"); Game.hud.toast("What was hidden is shown to you. Look at your map.")
func stone_sung() -> void:
	Game.hero.lock = true; Game.put("stone"); Game.folk.spirit.hid = false; Snd.play("sfx_restore_1", 0); Game.fx.bloom(World.places.stone, 20); await get_tree().create_timer(1.0, false).timeout; await say(v(S, "c93b76d0 6adebbd4 da29d250")); song("breath"); learn("spark", "The Shepherd's Sling", "Five smooth stones were enough for David. {spark} slings one at the nearest foe."); go(5 if Game.stage >= 4 else Game.stage)
func wake() -> void:
	if Game.hero.gone: Game.wake_up()
	Game.hud.fade(0.0)
func fallen() -> void: await get_tree().create_timer(2.4, false).timeout; Game.hud.fade(1.0); await get_tree().create_timer(.8, false).timeout; wake()
## Neve watched him slither about over her head
func boots() -> void: await say([N + "boots"]); Game.put("boots"); Snd.play("sfx_treasure", 0); Game.hud.found("Ice Boots", "Iron spikes under the soles. They bite into ice, and you will not slip any more.", "boots"); Game.keep()
func intro() -> void:
	Game.hero.lock = true; Game.hero.bed = true; Game.stage = 1; place(); var o: Vector3 = Game.main.room.global_position; var S1 := [o + Vector3(.35, 1.75, .95), o + Vector3(-2.1, .62, -1.2), 60.0, 46.0]; Game.cam.position = S1[0]; Game.cam.look_at(S1[1]); Game.cam.shot = S1; keep_shot = S1; await say(v(Z, "7adaed3b 947beb20 2a5b01b9 fa55b252 0a7da3a2")); Game.hero.lock = true; Game.hero.bed = false; Game.main.rooms.up(); Game.hero.body.play("wake", .3, 1.0, .0); await get_tree().create_timer(3.3, false).timeout; keep_shot = []; Game.cam.shot = []; var hp = Game.hero.global_position; Game.hero.body.play("jump", .15, 1.3, .42); var tw := create_tween(); tw.tween_method(func(k: float): Game.hero.global_position = hp.lerp(Vector3(hp.x + .7, 1500.05, hp.z + 1.35), k) + Vector3(0, .35 * sin(k * PI), 0); Game.hero.velocity = Vector3.ZERO, 0.0, 1.0, .5); Game.hero.face = .6; await tw.finished; Game.cam.yaw = 2.2; Game.cam.pitch = .24; Game.hero.lock = false; Game.hud.goal(); Game.hud.toast("Move with the stick, in any direction. Drag to look around. Go outside." if Keys.mode == "touch" else "Move freely in every direction. Look around with the mouse or right stick.", 7); Game.keep()
func _process(dt: float) -> void:
	follow(dt)
	if Game.mode != "play": return
	nowt -= dt
	if nowt <= 0.0:
		nowt = .2; var q: Array = Game.main.wilds.tracked(); if q.is_empty(): q = task()
		if q[0] != now[0] and now[0] != "": Game.hud.goal()
		now = q
	sign_post()
	t -= dt; if t > 0 or busy: return
	t = .4; var h: Player = Game.hero; var p = h.global_position; if h.boat and Game.stage == 7 and not F("moralith") and not met_m and Game.boat.global_position.x > 700 and World.h(p.x, p.z) < -12 and sea_room(): serpent()
	if Game.stage == 7 and p.distance_to(spots.elder) < 260: go(8)
	if Game.stage >= 5 and not F("sanct") and not F("sanct_hint") and World.region(p) == "The Whispering Woods" and Film.can(): Game.put("sanct_hint"); Game.hud.toast("Deep in these woods an old sanctuary is waiting. Whoever prays there is made whole. It is on your map.", 8)
	if Game.stage == 11 and World.region(p) == "The Hush Fortress": go(12)
	if Game.stage >= 13 and not F("done") and p.distance_to(Vector3(2330, p.y, -1866)) < 34: boss_near()

## Lio's song, played before the Maestro: the fight ends, because there is nothing left to fight for
func lio_waits() -> bool: return F("bossmet") and Game.stage == 13 and Game.hero.global_position.distance_to(World.places.organ) < 160.0
func lio() -> void:
	var f = null; for z in Game.foes: if is_instance_valid(z) and z is Maestro and z.alive() and z.global_position.distance_to(Game.hero.global_position) < 60: f = z
	if f == null or F("done"): Game.hud.toast("A small voice answers, from far under the sea."); return
	if f.called: Game.hud.toast("He has stopped his ears. That song has reached him once; now find another way to his heart."); return
	f.called = true; f.velocity = Vector3.ZERO; f.say("idle", .5); Game.hero.lock = true; var h: Vector3 = Game.hero.global_position; var d: Vector3 = f.global_position - h; d.y = 0; var s := d.normalized().cross(Vector3.UP); Film.freeze(12.0); keep_shot = [f.global_position - d.normalized() * 5.0 + s * 2.6 + Vector3(0, 3.2, 0), f.global_position + Vector3(0, 3.0, 0), 2.0, 36.0]; Game.cam.shot = keep_shot
	await say(["the_maestro_b618cf8e"]); keep_shot = []; Game.cam.shot = []; Film.freeze(.02); f.hold = 0.0; f.shaken()

## small firsts
func told(k: String) -> void: if not F("told_" + k): Game.put("told_" + k); Game.hud.toast({"splash": "What a splash! Press {roll} in the air to roll up from any height."}.get(k, ""), 4.0)

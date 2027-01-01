class_name Finale extends Node3D
## The end of the tale. The Maestro plays the last silence; the world loses its colour and its sound, and Asa is alone in it. He plays anyway. Note by note everyone he has helped on his way answers, until the silence breaks;
## a daughter finds her father; the song goes over the isles; and in Hearthhaven they all sit down at one table.
const TUNE := "GACCAG" # the very first song he learned: let everything that has breath praise the LORD
const FRIENDS := [["marigold", "marigold", 1.62, "Marigold", "marigold_f1", Color(1, .78, .45)], ["teodor", "teodor", 1.68, "Old Teodor", "old_teodor_f1", Color(1, .66, .36)], ["captain", "captain", 1.82, "Captain Isolde Brine", "captain_isolde_brine_f1", Color(.55, .82, 1)], ["neve", "neve", 1.5, "Neve", "neve_f1", Color(.70, .95, 1)], ["pip", "pip", 1.18, "Pip", "pip_f1", Color(1, .92, .5)], ["morwenna", "morwenna", 1.7, "Queen Morwenna", "morwenna_f2", Color(.50, .95, .85)]]
var on := false; var drain := 0.0; var drain_to := 0.0; var tune := []; var at := 0; var wait := false; var cut := false; var music := ""; var m: Maestro; var ghosts := []; var lio: Body; var c := Vector3.ZERO; var guests := []; var lightr := 0.0; var lightr_to := 0.0; var feastp := Vector3.ZERO; var dragon: Umbral; var played := 0.0; var lamps := []
func h() -> Player: return Game.hero
func F(k: String) -> bool: return Game.flag(k)
func s(t: float) -> void: await get_tree().create_timer(t, false).timeout
func shot(a: Vector3, b: Vector3, k: float, fov: float, hard := true) -> void:
	if a.y < 900.0: a.y = maxf(a.y, World.h(a.x, a.z) + .4)
	var q := [a, b, k, fov]; Game.story.keep_shot = q; Game.cam.shot = q; if hard: Game.cam.position = a + (a - b) * .06; Game.cam.look_at(b); Game.cam.fov = fov + 2.0; Game.cam.reset_physics_interpolation()
func lock() -> void: var p := h(); p.lock = true; p.velocity = Vector3(0, p.velocity.y, 0); p.inv = 2.0
func say(q: Array) -> void: await Game.story.say(q); lock()
func _process(dt: float) -> void:
	if not on: return
	drain = move_toward(drain, drain_to, dt * maxf(60.0, absf(drain - drain_to) * .9)); lightr = lerpf(lightr, lightr_to, 1.0 - exp(-dt * 1.6)); RenderingServer.global_shader_parameter_set("grey0", Vector4(c.x, c.y, c.z, drain) if lightr < .5 else Vector4(c.x, c.y, c.z, -lightr)) # below nought: everything beyond it is grey
	for g in ghosts: if is_instance_valid(g.n): g.t += dt; g.n.global_position.y = g.y + sin(g.t * 1.1) * .05; if randf() < dt * 7.0: Game.fx.motes(g.n.global_position + Vector3(0, .9, 0), 1, g.c, .5)
	if dragon: dragon.pose(dt)
# ---------------------------------------------------------------- the last silence
func begin(boss: Maestro) -> void:
	on = true; m = boss; var p := h(); Game.hud.speak("", ""); Snd.hush(); Game.slow(.25, .5); Game.shake(.6); Game.fx.hit(m.global_position + Vector3(0, 1.6, 0), Color(1, .8, .5), 3.0); await s(1.2); while is_instance_valid(Film.now) or Game.story.busy: await get_tree().process_frame
	if p.mount or p.boat or p.carry: Game.dismount()
	if p.gone: on = false; m.ended = false; m.hp = m.mx * .2; return # both fell in the same moment: he has to come back
	Game.put("fin_on"); lock(); p.hp = p.hpmax; Game.hud.film_to = 1.0; c = Vector3(2330, 0, -1842); c.y = Game.main.life.ground(c.x, c.z); var k := Vector3(2330, 0, -1858); k.y = Game.main.life.ground(k.x, k.z); Game.hud.fade(1); await s(.7)
	m.global_position = k + Vector3(0, .1, 0); m.face = 0.0; m.body.rotation = Vector3.ZERO; m.reset_physics_interpolation(); m.say("idle", .2); p.global_position = c + Vector3(0, .05, 0); p.face = PI; p.lastface = PI; p.body.rotation.y = PI; p.go("ground"); p.reset_physics_interpolation(); p.fightt = 0.0; p.show_arm(); Snd.music("", 1.0, 1.0); music = "-"; await s(.3); Game.hud.fade(0)
	shot(k + Vector3(2.2, 2.4, 6.0), k + Vector3(0, 2.3, 0), .5, 38.0); await say(["the_maestro_f5"])
	# he lifts his hands
	m.say("cast2", .2, .6, 0.0); shot(k + Vector3(-3.5, 1.0, 9.0), k + Vector3(0, 4.5, 0), .5, 52.0); await s(1.3); Snd.play("sfx_organ", 6, .5); Snd.play("sfx_organ", 4, .4); Game.shake(1.0); Game.rumble(1.0, 1.4); var r := 1.0
	while r < 60.0: await get_tree().process_frame; var dt := get_process_delta_time(); r += dt * 34.0; lock(); for i in 5: var a := randf() * TAU; Game.fx.put(0, k + Vector3(cos(a) * r, 1.0, sin(a) * r), Vector3(cos(a) * 16, 1, sin(a) * 16), 1.0, 4.0, .8, Color(.10, .07, .16, .8), 0, 0, .5)
	c = k; drain = 5.0; drain_to = 6000.0; Game.sky.forced = true; Game.sky.storm_to = 1.0; quiet(true); Snd.play("amb_silence", -4); await s(1.0); c = p.global_position; drain_to = 6500.0
	# nothing is left, not even his own breath
	p.poser.kneel_to = 1.0; p.body.play("idle", .4); shot(c + Vector3(3.2, 1.0, 3.6), c + Vector3(0, .7, 0), .25, 36.0); await s(1.6); await say(["narrator_f1"]); create_tween().tween_property(Game.sky, "hour", 23.5 if Game.sky.hour < 23.0 else 24.5, 2.0); shot(c + Vector3(0, 15.0, 13.0), c, .2, 40.0); await s(3.2)
	shot(c + Vector3(-1.5, .9, -2.3), c + Vector3(0, .75, 0), .25, 34.0); await say(["narrator_f2"]); play()
func quiet(v: bool) -> void: Snd.world = 0.0 if v else 1.0
func play() -> void:
	var p := h(); p.poser.kneel_to = 0.0; Game.cam.yaw = 0.0; Game.cam.pitch = .15; tune = Array(TUNE.split("")).map(func(x): return Game.hud.NL.find(x)); at = 0; wait = true; cut = false; Game.story.keep_shot = []; Game.cam.shot = []; Game.hud.film_to = 0.0; Game.hud.toast("The world is silent. Play, Asa. Play the very first song you learned.", 7)
## one note more has been played (hud.gd)
func note(i: int) -> void:
	if not wait: return
	if i != tune[at]: Snd.play("sfx_bonk", -10); Game.hud.wrong = 1.0; return
	wait = false; var f: Array = FRIENDS[at]; at += 1; var p := h(); if at == 1: music = "allsing"
	lightr_to = [3.5, 6.0, 9.5, 14.0, 20.0, 30.0][at - 1]; if lightr < .6: lightr = .6
	Game.fx.sparks(p.global_position + Vector3(0, 1.2, 0), 16, f[5], 1.2); await s(.55); cut = true; var q := ghost(f, at - 1); var g: Vector3 = q.n.global_position; var d := (g - c); d.y = 0; d = d.normalized(); var side := d.cross(Vector3.UP) * (1.0 if at % 2 else -1.0); var T: float = f[2]
	shot(g - d * (1.5 + T * .95) + side * (.9 + T * .25) + Vector3(0, T * .80, 0), g + Vector3(0, T * .66, 0), .35, 40.0); await s(.5); voice(q, f); await Game.story.say([f[4]]); 
	if q.n is Beast: q.n.says = false
	q.talk = false; lock(); if q.n is Body: q.n.play("cheer" if q.n.has("cheer") and at in [3, 5] else "idle", .5, .7)
	if at < tune.size(): cut = false; Game.story.keep_shot = []; wait = true; return
	tune = []; await s(.4); cut = false; broken()
func voice(q: Dictionary, f: Array) -> void: 
	q.talk = true; if q.n is Body: q.n.nm = f[3]; q.n.play("talk" if f[0] not in ["captain", "pip"] or not q.n.has("cheer") else "cheer", .3, 1.0)
	if q.n is Beast: q.n.says = true
func ghost(f: Array, i: int) -> Dictionary:
	var a := PI + (i - 2.5) * .62; var r := 3.6; var g := c + Vector3(sin(a) * -r, 0, -cos(a) * -r * -1.0); g = c + Vector3(sin((i - 2.5) * .62) * r, 0, cos((i - 2.5) * .62) * r); g.y = Game.main.life.ground(g.x, g.z); var n: Node3D
	if f[1] == "neve": var b := Beast.make("neve", 1.5); b.face = atan2(c.x - g.x, c.z - g.z); n = b; b.mat.set_shader_parameter("ghost", .35); b.mat.set_shader_parameter("glow", f[5] * .5); pump(b)
	else: var b := Body.make(f[1], f[2]); b.nm = f[3]; b.glow = f[5] * .40; b.veil = 1.0; n = b; b.rotation.y = atan2(c.x - g.x, c.z - g.z); b.play("idle", 0.0); create_tween().tween_property(b, "veil", .12, 1.0)
	add_child(n); n.global_position = g; var l := OmniLight3D.new(); l.light_color = f[5]; l.light_energy = 2.0; l.omni_range = 5.0; l.position = Vector3(0, 1.4, 0); n.add_child(l); Game.fx.bloom(g, 2.6); Snd.play("sfx_heaven" if i == 5 else "sfx_jewel_%d" % (1 + i % 3), -2); var q := {"n": n, "t": randf() * 6.0, "y": g.y, "c": f[5], "talk": false}; ghosts.append(q); return q
func pump(b: Beast) -> void: while is_instance_valid(b) and b.is_inside_tree() or is_instance_valid(b) and b.t < 60.0 and not b.is_inside_tree(): await get_tree().process_frame; if is_instance_valid(b): b.pose(get_process_delta_time())
# ---------------------------------------------------------------- it breaks
func broken() -> void:
	var p := h(); lock(); Game.hud.film_to = 1.0; var k := m.global_position; lightr_to = 46.0; shot(k + Vector3(-2.0, 1.9, 4.4), k + Vector3(0, 2.3, 0), .4, 36.0); m.body.nm = "The Maestro"; m.say("hit", .3, .4, .1); await say(["the_maestro_f6"]); m.say("idle", .5)
	# between all the voices a small one, and it is hers
	lio = Body.make("wenna", 1.12); lio.nm = "Lio"; lio.glow = Color(1, .84, .5) * .55; lio.veil = .9; add_child(lio); var l0 := c + Vector3(1.5, 0, .5); l0.y = Game.main.life.ground(l0.x, l0.z); lio.global_position = l0; lio.rotation.y = PI; for mt in lio.mats: mt.set_shader_parameter("dye", Vector3(1.55, 1.25, .85)); mt.set_shader_parameter("grey", .5)
	var lp := OmniLight3D.new(); lp.light_color = Color(1, .85, .55); lp.light_energy = 2.6; lp.omni_range = 6.0; lp.position.y = .9; lio.add_child(lp); create_tween().tween_property(lio, "veil", .15, 1.5); Game.fx.bloom(l0, 3.0); shot(l0 + Vector3(1.4, .9, 3.4), l0 + Vector3(-.3, .8, -2.0), .3, 42.0); lio.play("walk" if lio.has("walk") else "idle", .3, .8); var l1 := k + Vector3(.55, 0, 1.55); l1.y = Game.main.life.ground(l1.x, l1.z); var tw := create_tween(); tw.tween_property(lio, "global_position", l1, 6.0); await s(2.4)
	shot(k + Vector3(1.9, 2.3, 3.4), k + Vector3(0, 2.3, 0), .35, 34.0); await say(["the_maestro_f7"]); if tw.is_running(): await tw.finished
	lio.play("idle", .5); shot(k + Vector3(-1.7, 1.25, 3.6), l1 + Vector3(-.2, 1.05, 0), .3, 36.0); lio.play("talk" if lio.has("talk") else "idle", .4, .8); await say(["lio_f1"]); lio.play("idle", .5)
	shot(k + Vector3(2.3, 1.5, 3.2), k + Vector3(.1, 1.9, .3), .3, 36.0); m.say("freed", .8, .35, .1); await say(["the_maestro_f8"])
	# and the silence goes out like a wave, only the other way
	Snd.play("sfx_wallbreak", 2); Snd.play("sfx_heaven", 3); Game.shake(.7); Game.fx.bloom(k, 30.0); quiet(false); lightr_to = 5000.0; Game.sky.storm_to = 0.0; create_tween().tween_property(Game.sky, "hour", 30.9, 7.0).set_trans(Tween.TRANS_SINE); m.free = true; m.hp = 0.0; m.st = "free"; m.ended = false; m.collision_layer = 0; m.velocity = Vector3.ZERO; for mt in m.body.mats: mt.set_shader_parameter("wild", 0.0)
	create_tween().tween_property(lio, "veil", 1.0, 2.5).set_delay(1.5); Game.put("camp_maestro"); Turn.of(m); lock(); p.lock = false; m.turn.begin(true); await get_tree().process_frame; while is_instance_valid(Film.now): await get_tree().process_frame
	lock(); Game.hud.film_to = 1.0; lio.queue_free(); var ed: Body = m.turn.nb; var ep := m.global_position; if ed: ed.nm = "Edran"; ed.play("talk", .4, .7)
	shot(ep + Vector3(1.3, 1.55, 2.5), ep + Vector3(0, 1.45, 0), .3, 36.0); await say(["the_maestro_f9"]); if ed: ed.play("idle", .5)
	for g in ghosts: if g.n is Body: create_tween().tween_property(g.n, "veil", 1.0, 1.6)
	await over_the_isles(); home()
## the song goes home over the sea, and wherever it comes the colour returns
func over_the_isles() -> void:
	Film.title("“He will rejoice over you with singing.”", "Zephaniah 3:17"); drain = 0.0; drain_to = 0.0; lightr = 0.0; lightr_to = 0.0; Game.sky.hour = 7.1; var S := [[Vector3(2330, 205, -1700), Vector3(2330, 128, -1900), Vector3(0, 16, 46)], [Vector3(150, 300, -1500), Vector3(150, 240, -1800), Vector3(40, 24, 30)], [Vector3(-250, 75, 1560), Vector3(-150, 10, 1330), Vector3(50, 6, -40)]]
	shot(S[0][0], S[0][1], 99.0, 50.0); speak_on(1.2, "narrator_f3")
	for i in S.size():
		var t := 0.0; if i > 0: Game.hud.fade(1); await s(.55); Game.main.settle_eye(S[i][0]); shot(S[i][0], S[i][1], 99.0, 50.0); await s(.25); Game.hud.fade(0)
		while t < 4.0: await get_tree().process_frame; var dt := get_process_delta_time(); t += dt; lock(); var e: Vector3 = S[i][0] + S[i][2] * smoothstep(0.0, 4.4, t); Game.cam.shot = [e, S[i][1], 99.0, 50.0]; Game.story.keep_shot = Game.cam.shot
	Game.hud.unreel()
func speak_on(t: float, k: String) -> void: await s(t); var d := Snd.say(k); Game.hud.speak("Narrator", Game.story.lines[k][1]); await s(d + .6); Game.hud.speak("", "")
# ---------------------------------------------------------------- one table
func clear() -> void:
	for g in ghosts: if is_instance_valid(g.n): g.n.queue_free()
	ghosts.clear(); on = false; drain = 0.0; lightr = 0.0; quiet(false)
func home() -> void:
	var p := h(); on = true; Game.hud.fade(1); await s(.8); clear(); on = true; music = "allsing" if Snd.song == "allsing" else "hearth"; if m and is_instance_valid(m): Game.foes.erase(m); m.queue_free()
	var o: Vector3 = World.places.home; var f := Vector2(o.x + 1.0, o.z + 1.5); feastp = World.on(f.x, f.y); Game.put("done"); Game.put("fin2"); Game.flags.erase("fin_on"); Game.stage = 14; Game.sky.hour = 19.1; Game.sky.storm = 0.0; Game.sky.storm_to = 0.0; Game.sky.forced = false; var seat := feastp + Vector3(0, .05, 2.6); Game.put_hero(Vector3(seat.x, World.h(seat.x, seat.z) + .1, seat.z)); lock(); p.face = PI; p.lastface = PI; feast(); await s(1.0); Game.hud.fade(0); Game.hud.film_to = 1.0
	shot(feastp + Vector3(9.0, 4.2, 9.5), feastp + Vector3(0, 1.0, 0), .25, 46.0); await say(["narrator_f4"])
	await who(["pip_f2"], "pip"); await who(["marigold_f2"], "marigold"); await look_dragon(); await who(["wenna_f2"], "wenna"); await pair(); await who(["captain_isolde_brine_f2"], "captain"); await who(["the_maestro_f10"], "edran"); await play_on(); await who(["old_teodor_f3"], "teodor"); await who(["marigold_f3"], "marigold"); Game.sky.hour = 20.4; await who(["pip_f3"], "pip")
	# up to the stars
	var t := 0.0; var e0 := feastp + Vector3(3.0, 2.6, 7.5); speak_on(.6, "narrator_f5"); shot(e0, feastp + Vector3(0, 1.0, 0), 99.0, 46.0); create_tween().tween_property(Game.sky, "hour", 22.5, 9.0)
	while t < 11.0: await get_tree().process_frame; t += get_process_delta_time(); lock(); var w := smoothstep(0.0, 11.0, t); Game.cam.shot = [e0 + Vector3(0, 26.0 * w, 10.0 * w), feastp + Vector3(0, 1.0 + 60.0 * w * w * w, -30.0 * w), 99.0, lerpf(46.0, 58.0, w)]
	Game.hud.fade(1); await s(1.0); Game.story.keep_shot = []; Game.cam.shot = []; Game.hud.film_to = 0.0; Game.hud.unreel(); p.lock = false; on = false; Game.cam.yaw = 0.0; Game.hud.fade(0); music = "allsing"; Game.hud.goal(); Game.story.place(); Game.keep(); Game.hud.credits(); await s(60.0); music = ""
func who(k: Array, id: String) -> void: Game.story.take0 = 1; var g = Game.folk.get(id); if g: stand_before(g); await say(k); Game.story.take0 = 0
## story.gd frames whoever speaks as seen from Asa; so for each of them he sits where he can see them
func stand_before(g: Folk) -> void: var p := h(); var d := g.global_position - feastp; d.y = 0; p.face = atan2(g.global_position.x - p.global_position.x, g.global_position.z - p.global_position.z); p.lastface = p.face
func guest(id: String, nm: String, model: String, hh: float, a: float, r: float) -> Folk:
	var q := feastp + Vector3(sin(a) * r, 0, cos(a) * r); q = World.on(q.x, q.z); var g: Folk = Game.folk.get(id); if g == null: g = Folk.make(id, nm, model, hh, q, 0.0); Game.story.add_child(g); guests.append(g)
	g.hid = false; g.float_ = 0.0; g.walks = 0.0; g.global_position = q; g.home = q; g.goal = q; g.face = atan2(feastp.x - q.x, feastp.z - q.z); g.reset_physics_interpolation(); return g
func feast() -> void:
	var R := [["marigold", "Marigold", "marigold", 1.62], ["teodor", "Old Teodor", "teodor", 1.68], ["morwenna", "Queen Morwenna", "morwenna", 1.7], ["wenna", "Wenna", "wenna", 1.12], ["brannoc", "Brannoc", "brannoc", 1.95], ["edran", "Edran", "edran", 1.86], ["keeper", "The Guardian", "keeper", 2.55], ["tamsin", "Bosun Tamsin", "tamsin", 1.78], ["captain", "Captain Isolde Brine", "captain", 1.82], ["oyo", "Oyo", "oyo", 1.25], ["wick", "Wick", "wick", 1.6], ["pip", "Pip", "pip", 1.18]]
	for i in R.size(): guest(R[i][0], R[i][1], R[i][2], R[i][3], (i + 1.0) * TAU / (R.size() + 1.0), 3.9 + .35 * float(i % 2))
	var fire := Kit.node("campfire", feastp, 0, 1.15); add_child(fire); guests.append(fire); Game.main.places.fires.append(feastp); var l := OmniLight3D.new(); l.light_color = Color(1, .66, .32); l.light_energy = 5.0; l.omni_range = 13.0; l.position = feastp + Vector3(0, 1.5, 0); add_child(l); guests.append(l)
	for i in 5: var a := i * TAU / 5.0 + .5; var q := feastp + Vector3(sin(a) * 2.5, 0, cos(a) * 2.5); q = World.on(q.x, q.z); var b := Kit.node("bench" if i % 2 == 0 else "crate", q + Vector3(0, .42 if i % 2 else 0.0, 0), a + PI * .5, .9); add_child(b); guests.append(b)
	for i in 6: var a := i * TAU / 6.0; var q := feastp + Vector3(sin(a) * 6.6, 0, cos(a) * 6.6); q = World.on(q.x, q.z); var b := Kit.node("lamp", q, -a, .9); add_child(b); guests.append(b); var l2 := OmniLight3D.new(); l2.light_color = Color(1, .74, .40); l2.light_energy = 1.6; l2.omni_range = 7.0; l2.position = q + Vector3(0, 2.1, 0); add_child(l2); guests.append(l2)
	# the two great ones lie in the meadow behind
	dragon = Umbral.new(); add_child(dragon); var dq := World.on(feastp.x - 22.0, feastp.z - 24.0); dragon.global_position = dq; dragon.face = atan2(feastp.x - dq.x, feastp.z - dq.z); dragon.healed = 1.0; dragon.fold = 1.0; dragon.drop = .9; dragon.drop_to = .9; dragon.bow = .55; dragon.bow_to = .55; guests.append(dragon); if Game.griffin: var gq := World.on(feastp.x + 10.0, feastp.z - 10.0); Game.griffin.global_position = gq; Game.griffin.home = gq; Game.griffin.goal = gq; Game.griffin.face = atan2(feastp.x - gq.x, feastp.z - gq.z)
func look_dragon() -> void: var q := dragon.head_at(); var d := feastp - q; d.y = 0; d = d.normalized(); shot(q + d * 11.5 + d.cross(Vector3.UP) * 4.5 + Vector3(0, 1.0, 0), q, .3, 38.0); dragon.look_to = Vector2(.2, .1); Snd.play("sfx_moralith", -8, 1.3); dragon.jaw_to = .25; await s(1.5); dragon.jaw_to = 0.0; await s(1.0); lock()
## a fisherman and a queen
func pair() -> void:
	var a: Folk = Game.folk.teodor; var b: Folk = Game.folk.morwenna; var mid := (a.global_position + b.global_position) * .5; var d := b.global_position - a.global_position; d.y = 0; d = d.normalized(); var s2 := d.cross(Vector3.UP); if s2.dot(feastp - mid) < 0.0: s2 = -s2
	a.face = atan2(d.x, d.z); b.face = a.face + PI; two(a, b, mid + s2 * 3.3 + Vector3(0, 1.55, 0), mid + Vector3(0, 1.25, 0)); await s(1.0); await say_shot(["old_teodor_f2"], a, b, a.global_position + d * 1.5 + s2 * 1.1 + Vector3(0, 1.55, 0), a.global_position + Vector3(0, 1.42, 0)); await say_shot(["morwenna_f3"], a, b, b.global_position - d * 1.5 + s2 * 1.1 + Vector3(0, 1.58, 0), b.global_position + Vector3(0, 1.45, 0))
func two(a: Folk, b: Folk, e: Vector3, l: Vector3) -> void: shot(e, l, .3, 42.0)
func say_shot(k: Array, a: Folk, b: Folk, e: Vector3, l: Vector3) -> void:
	for id in k:
		var n: String = Game.story.lines[id][0]; for f in [a, b]: f.speaking = f.nm == n
		shot(e, l, .3, 36.0); var d := Snd.say(id); Game.hud.speak(n, Game.story.lines[id][1]); var t := 0.0; while t < d + .5: await get_tree().process_frame; var dt := get_process_delta_time(); t += dt; lock(); var w := b.global_position - a.global_position; a.face = atan2(w.x, w.z); b.face = a.face + PI; if t > .4 and (Keys.hit("use") or Keys.hit("jump") or Keys.hit("attack") or Game.story.skip): Keys.eat("use"); Keys.eat("jump"); Keys.eat("attack"); Game.story.skip = false; break
		Snd.hush(); a.speaking = false; b.speaking = false; Game.hud.speak("", "")
## he plays, and everybody sings along
func play_on() -> void:
	Snd.play("sfx_organ", -10, 1.5); shot(feastp + Vector3(-6.5, 2.6, 7.5), feastp + Vector3(0, 1.1, 0), .25, 46.0); for g in guests: if g is Folk and g.body: g.idle = "cheer" if g.body.has("cheer") and g.id not in ["edran", "morwenna", "teodor"] else g.idle
	Game.fx.bloom(feastp, 7.0); await s(4.5); for g in guests: if g is Folk: g.idle = "idle"
	for id in ["marigold", "pip", "captain"]: Game.folk[id].idle = "idle"
	lock()
## the game was left in the middle of all this: from the song on
func resume() -> void: home()

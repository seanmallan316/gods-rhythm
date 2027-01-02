class_name Watch extends Node3D
## The Moralith keeps the sea before the Silent Kingdom. Whoever still has things to do is turned back, whatever carries him. When everything is done he wants to hear it: Asa stands on a coil of his body, plays him what he was given on the way,
## and shows him the pearl of Caer Maren. Then the way is open.
const O := Vector3(2330, 0, -1880); const R := 600.0
var moral: Moralith; var busy := false; var cool := 0.0; var want := ""; var coil: Node3D; var at := Vector3.ZERO; var carrier := ""; var tries := 0; var nag := 0.0; var pearl: Node3D; var pearls := false; var heard := 0
func F(k: String) -> bool: return Game.flag(k)
func open() -> bool: return F("passed") or F("done") or Game.stage < 1 or Shot.has("nowatch")
func ready_() -> bool: return Game.stage >= 13 and F("k_done")
## from here he may not go on. Used by everything that could carry him there by another way
func closed(p: Vector3) -> bool: return not open() and Vector2(p.x - O.x, p.z - O.z).length() < R
## what is still undone, in a few words
func undone() -> String:
	if Game.stage < 13: return "Still to do: " + Keys.say(str(Game.story.task()[0]))
	return "Still to do: the Lumari are calling. Sail out with the Refrain and follow them down to the kingdom under the sea"
func way() -> Vector3: var p: Vector3 = Game.hero.global_position; var d := Vector3(p.x - O.x, 0, p.z - O.z); return d.normalized() if d.length() > 1.0 else Vector3.BACK
func _physics_process(dt: float) -> void:
	var h: Player = Game.hero; if not h or Game.mode != "play" or Game.inside or h.gone: return
	cool -= dt; if want: listen(dt, h)
	if busy and is_instance_valid(moral) and coil == null and h.mount and h.mount.wing: h.mount.v = 0.0; h.mount.vy = 0.0 # she hangs in the air before him, also while he speaks
	if open() or busy: return
	var p := h.global_position; var d := Vector2(p.x - O.x, p.z - O.z).length(); if d > R + 90.0: return
	if d < R - 130.0: home(); return
	if d < R: # the sea and the wind bring him back out
		var w := way(); var k := 9.0 + (R - d) * .6
		if h.boat: h.boat.global_position += w * k * dt; h.boat.v = move_toward(h.boat.v, 0.0, dt * 14.0)
		elif h.mount: h.mount.global_position += w * k * dt; h.mount.v = move_toward(h.mount.v, 4.0, dt * 20.0); h.mount.face = lerp_angle(h.mount.face, atan2(w.x, w.z), dt * 2.0)
		else: h.global_position += w * k * dt
		if randf() < dt * 20.0: Game.fx.put(0, p + Vector3(randf_range(-6, 6), randf_range(-1, 4), randf_range(-6, 6)), w * 16.0, .8, 3.0, .9, Color(.8, .86, .95, .22))
	if cool < 0.0 and d < R + 46.0 and not Game.story.busy and not is_instance_valid(Film.now) and not h.lock and not Game.hud.menu:
			if ready_(): trial()
			else: refuse()
func home() -> void: cool = 4.0; var b: Vector3 = Game.main.places.landing(Game.main.places.shrines[0][1]); Game.put_hero(World.on(b.x, b.z, .4)); Game.hud.toast("The sea would not let you stay there. The Moralith guards the way to the Silent Kingdom.", 6)
func shot(a: Vector3, b: Vector3, k: float, fov: float, cut := false) -> void: var q := [a, b, k, fov]; Game.story.keep_shot = q; Game.cam.shot = q; if cut: Game.cam.position = a; Game.cam.look_at(b); Game.cam.fov = fov; Game.cam.reset_physics_interpolation()
## he comes up out of the sea before Asa
func emerge(far: float, ring := false) -> Vector3:
	busy = true; var h: Player = Game.hero; h.lock = true; if h.boat: h.boat.v = 0.0
	if h.mount: h.mount.v = 0.0
	Game.hud.film_to = 1.0; var w := way(); var s := w.cross(Vector3.UP); at = h.global_position - w * far; at.y = 0.0; moral = Moralith.new(); moral.position = at; moral.rotation.y = atan2(w.x, w.z); add_child(moral); moral.lie(Moralith.RING if ring else Moralith.BAR, ring); moral.rise(); Game.story.moral = moral; Game.sky.forced = true; Game.sky.storm_to = .55; Snd.play("sfx_moralith", 3, .8); Game.shake(.4); Game.rumble(.8, .8)
	var hp := Vector3(h.global_position.x, maxf(h.global_position.y, 1.0), h.global_position.z); shot(hp + w * 11.0 + s * 8.5 + Vector3(0, 3.6, 0), at + Vector3(0, 5, 0), 2.5, 46.0, true); var tm := 0.0
	while tm < 7.6: await get_tree().process_frame; tm += get_process_delta_time(); var k := clampf(tm / 7.6, 0, 1); moral.eyes = smoothstep(.5, 1.0, k); Game.shake(.25 * (1.0 - k)); hold(); shot(hp + w * (11.0 + k * 2.0) + s * (8.5 + .8 * k) + Vector3(0, 3.6 - .8 * k, 0), at + Vector3(0, 5.0 + 8.0 * k, 0), 2.5, 46.0)
	return w
func hold() -> void: var h: Player = Game.hero; h.lock = true; h.inv = maxf(h.inv, 1.0); if h.mount and h.mount.wing: h.mount.v = 0.0; h.mount.vy = 0.0
func sink_(side := 1.0) -> void:
	var tm := 0.0; var w := way(); var s := w.cross(Vector3.UP); Snd.play("sfx_moralith", -2, .9); moral.go_down(side); shot(at + w * 42.0 + s * 9.0 * side + Vector3(0, 9.0, 0), at - w * 6.0 - s * 6.0 * side + Vector3(0, 5.0, 0), 1.6, 50.0, true)
	while tm < 9.0 and not moral.gone(): await get_tree().process_frame; tm += get_process_delta_time(); moral.eyes = clampf(1.0 - tm / 3.0, 0.0, 1.0); hold()
	moral.queue_free(); moral = null; Game.story.moral = null
func release() -> void: Game.story.keep_shot = []; Game.cam.shot = []; Game.hud.film_to = 0.0; Game.hud.unreel(); Game.hero.lock = false; Game.sky.forced = false; Game.sky.storm_to = 0.0; busy = false
func turned() -> void: var h: Player = Game.hero; var w := way(); var y := atan2(w.x, w.z); (h.boat if h.boat else h.mount if h.mount else h).face = y; if h.boat: h.boat.v = 9.0
func refuse() -> void:
	var first := not F("w_met"); var w: Vector3 = await emerge(46.0); var s := w.cross(Vector3.UP); Game.put("w_met"); shot(at + w * 22.0 + s * 7.0 + Vector3(0, 11.5, 0), at + Vector3(0, 14.4, 0), 1.2, 38.0, true); await Game.story.say(["the_moralith_g1", "the_moralith_g2"] if first else ["the_moralith_g2"]); hold()
	turned(); await sink_(); cool = 20.0; release(); Game.cam.yaw = atan2(w.x, w.z) + PI; Game.hud.toast(undone() + ".", 9); Game.hud.goal()
# ---------------------------------------------------------------- the proof
const SONGS := [["breath", "the_moralith_g5", "the song the Singing Stone gave you"], ["still", "the_moralith_g6", "the song the Sea Elder gave you"], ["morning", "the_moralith_g7", "the song Neve gave you under the ice"]]
func trial() -> void:
	var h: Player = Game.hero; carrier = "boat" if h.boat else "mount" if h.mount and h.mount.wing else ""; var w: Vector3 = await emerge(44.0, true); var s := w.cross(Vector3.UP); shot(at + w * 21.0 - s * 7.0 + Vector3(0, 12.0, 0), at + Vector3(0, 14.4, 0), 1.2, 38.0, true); await Game.story.say(["the_moralith_g3", "the_moralith_g4"]); hold()
	Game.hud.fade(1); await get_tree().create_timer(.8, false).timeout; platform(w); var c := coil.global_position; var b = h.boat; var m = h.mount; h.boat = null; h.mount = null
	if b: b.left(); b.v = 0.0; b.global_position = Vector3(c.x, 0, c.z) + s * 15.0 + w * 4.0; b.face = atan2(-w.x, -w.z)
	if m: m.freed(); m.rider = false; m.fly_to = 0.0; m.global_position = c + s * 3.2 + Vector3(0, .05, 0); m.face = atan2(-w.x, -w.z); m.home = m.global_position; m.goal = m.home; m.wait = 999.0; m.set_physics_process(false); m.pitch = 0.0; m.bank = 0.0; m.v = 0.0
	h.velocity = Vector3.ZERO; h.global_position = c + Vector3(0, .1, 0) - s * .6; h.face = atan2(-w.x, -w.z); h.lastface = h.face; h.go("ground"); h.safe = h.global_position; h.reset_physics_interpolation(); Game.cam.yaw = h.face + PI; Game.cam.pitch = -.30; await get_tree().create_timer(.4, false).timeout; Game.hud.fade(0); shot(c + w * 13.5 + s * 5.5 + Vector3(0, 4.6, 0), at + Vector3(0, 8.4, 0), 1.5, 58.0, true); shot(c + w * 11.5 + s * 3.5 + Vector3(0, 3.6, 0), at + Vector3(0, 9.0, 0), .45, 60.0); Snd.play("sfx_moralith", -8, 1.1); await get_tree().create_timer(3.6, false).timeout; heard = 0; ask()
func platform(w: Vector3) -> void: # a coil of his own body, turned on its side so that the broad flank is a floor
	coil = Node3D.new(); add_child(coil); coil.global_position = moral.back_at(moral.coil_s); coil.rotation.y = atan2(w.x, w.z)
	var b := StaticBody3D.new(); b.collision_layer = 8; b.collision_mask = 0; coil.add_child(b); var cs := CollisionShape3D.new(); var y := BoxShape3D.new(); y.size = Vector3(11.0, 2.0, 3.6); cs.shape = y; cs.position.y = -1.0; b.add_child(cs)
	var e := StaticBody3D.new(); e.collision_layer = 16; e.collision_mask = 0; coil.add_child(e) # and he may not fall off
	for q in [[Vector3(0, 2.5, 1.75), Vector3(9.0, 5.0, .4)], [Vector3(0, 2.5, -1.75), Vector3(9.0, 5.0, .4)], [Vector3(3.9, 2.5, 0), Vector3(.4, 5.0, 4.0)], [Vector3(-3.9, 2.5, 0), Vector3(.4, 5.0, 4.0)]]: var wl := CollisionShape3D.new(); var bx := BoxShape3D.new(); bx.size = q[1]; wl.shape = bx; wl.position = q[0]; e.add_child(wl)
func ask() -> void:
	var h: Player = Game.hero; var c := coil.global_position; var w := way(); var s := w.cross(Vector3.UP); shot(at + w * 20.0 + s * 6.0 * (1.0 if heard % 2 else -1.0) + Vector3(0, 12.0, 0), at + Vector3(0, 14.2, 0), 1.2, 38.0, true); await Game.story.say([SONGS[heard][1]]); Game.story.keep_shot = []; Game.cam.shot = []; Game.hud.film_to = 0.0; Game.hud.unreel(); h.lock = false; Game.cam.yaw = h.face + PI; Game.cam.pitch = -.30
	want = SONGS[heard][0]; tries = 0; nag = 16.0; Game.hud.follow = ""; Game.hud.all_songs = false; tell()
func tell() -> void: Game.hud.toast(Keys.say("Hold {helix} and play %s." % SONGS[heard][2]), 9)
func listen(dt: float, h: Player) -> void:
	nag -= dt; if nag < 0.0 and not Game.hud.hx and not Game.story.busy: nag = 16.0; tries += 1; Game.hud.toast(Keys.say("Hold {helix} and play %s." % SONGS[heard][2]), 9) if tries < 2 else Game.hud.toast(Keys.say("It is the " + str(Game.story.SONGS[want][0]) + ". Hold {helix} and choose it from your songs."), 8)
	if coil and (h.global_position.distance_to(coil.global_position) > 5.6 or h.global_position.y < coil.global_position.y - 1.6) and not h.lock: h.velocity = Vector3.ZERO; h.global_position = coil.global_position + Vector3(0, .3, 0); h.go("air"); h.reset_physics_interpolation(); Game.fx.splash(h.global_position, 1.0)
## the whole of a song has been played before him (story.gd played())
func sang(k: String) -> void:
	var h: Player = Game.hero; if k != want: want = ""; await Game.story.say(["the_moralith_g8"]); want = SONGS[heard][0]; nag = 12.0; tries += 1; Game.hud.follow = ""; return
	want = ""; h.lock = true; Snd.play("sfx_restore_1", 0); Grace.beam(h.global_position); var w := way(); var s := w.cross(Vector3.UP); Game.hud.film_to = 1.0; var c := coil.global_position
	shot(c + w * 11.0 - s * 4.5 + Vector3(0, 4.0, 0), at + Vector3(0, 8.8, 0), 1.0, 59.0, true)
	match k:
		"breath": Snd.play("amb_wind_1", 2); for i in 70: var a := randf() * TAU; var r := randf_range(2, 9); Game.fx.put(4, c + Vector3(cos(a) * r, randf_range(0, 3), sin(a) * r), Vector3(-sin(a) * 9, randf_range(3, 8), cos(a) * 9), .12, .1, 2.4, [Color(1, .9, .6), Color(.8, .95, 1), Color(.7, .9, .5)][i % 3], -.4, randf_range(-5, 5), .1)
		"still": moral.calm = 1.0; Game.sky.storm_to = 0.0; Game.sky.storm = minf(Game.sky.storm, .25); Game.fx.ring(Vector3(c.x, .1, c.z), 9.0)
		"morning": create_tween().tween_property(Game.sky, "hour", 32.0 if Game.sky.hour > 8.0 else 8.0, 3.2)
	Game.fx.bloom(c, 9.0); await get_tree().create_timer(3.2, false).timeout; heard += 1
	if heard < SONGS.size(): ask(); return
	show_it()
func show_it() -> void:
	var h: Player = Game.hero; var c := coil.global_position; var w := way(); var s := w.cross(Vector3.UP); shot(at + w * 20.0 + s * 6.0 + Vector3(0, 12.0, 0), at + Vector3(0, 14.2, 0), 1.2, 38.0, true); await Game.story.say(["the_moralith_h1"]); Game.story.keep_shot = []; Game.cam.shot = []; h.lock = false; Game.hud.film_to = 0.0; Game.hud.unreel(); Game.cam.yaw = h.face + PI
	Game.main.life.quest["pearl_"] = {"p": c, "r": 8.0, "label": "Show the lamp-pearl", "f": shown, "up": 2.2}
func shown() -> void:
	if pearls: return
	pearls = true; Game.main.life.quest.erase("pearl_"); var h: Player = Game.hero; h.lock = true; h.velocity = Vector3.ZERO; var w := way(); var s := w.cross(Vector3.UP); h.face = atan2(-w.x, -w.z); h.lastface = h.face; Game.hud.film_to = 1.0; h.body.play("cheer" if h.body.has("cheer") else "cast", .3, .5)
	pearl = Node3D.new(); var m := MeshInstance3D.new(); var sp := SphereMesh.new(); sp.radius = .11; sp.height = .22; m.mesh = sp; var mt := StandardMaterial3D.new(); mt.albedo_color = Color(.95, .97, 1.0); mt.emission_enabled = true; mt.emission = Color(.62, .86, 1.0); mt.emission_energy_multiplier = 1.6; mt.roughness = .15; m.material_override = mt; pearl.add_child(m); var l := OmniLight3D.new(); l.light_color = Color(.65, .88, 1.0); l.light_energy = 3.0; l.omni_range = 9.0; pearl.add_child(l); add_child(pearl); var p0 := h.global_position + Vector3(0, 1.3, 0) - w * .45; pearl.global_position = p0; pearl.create_tween().tween_property(pearl, "global_position", p0 + Vector3(0, 1.0, 0), 2.2).set_trans(Tween.TRANS_SINE); Snd.play("sfx_heaven", -2, 1.2)
	shot(p0 - w * 2.6 + s * 1.5 + Vector3(0, .2, 0), p0 + Vector3(0, .35, 0), .6, 42.0, true); await get_tree().create_timer(2.6, false).timeout; shot(at + w * 18.0 - s * 5.0 + Vector3(0, 12.0, 0), at + Vector3(0, 14.0, 0), 1.0, 36.0, true); await Game.story.say(["the_moralith_h2"]); hold()
	# he looks back at the tower, and so do we
	var tp: Vector3 = Game.main.brother.perch; var t0 := tp + w * 92.0 + Vector3(0, 10, 0); shot(at + w * 21.0 - s * 7.0 + Vector3(0, 12.0, 0), at + Vector3(0, 14.4, 0), 1.0, 38.0, true); Game.sky.storm_to = .6; var q := ["the_moralith_h3"]; say_far(t0, tp, 3.6); await Game.story.say(q); hold()
	shot(tp + w * 46.0 + s * 12.0 + Vector3(0, 5.0, 0), tp + Vector3(0, 9.0, 0), .5, 34.0, true); await Game.story.say(["the_moralith_h4"]); hold(); shot(at + w * 20.0 + s * 6.0 + Vector3(0, 12.0, 0), at + Vector3(0, 14.2, 0), 1.0, 36.0, true); await Game.story.say(["the_moralith_h5", "the_moralith_h8"]); hold(); await gift(w, s)
	shot(at + w * 19.0 - s * 6.5 + Vector3(0, 12.0, 0), at + Vector3(0, 14.2, 0), 1.0, 36.0, true); await Game.story.say(["the_moralith_h9", "the_moralith_h6"]); hold()
	Game.put("passed"); Snd.play("sfx_learned_1", 0); Game.hud.fade(1); await get_tree().create_timer(.8, false).timeout; pearl.queue_free(); var c := coil.global_position; coil.queue_free(); coil = null; var g = Game.griffin
	if carrier == "boat": h.boat = Game.boat; Game.boat.face = atan2(-w.x, -w.z); Game.boat.v = 5.0; Game.boat.global_position = Vector3(c.x, 0, c.z) - s * 16.0; h.global_position = Game.boat.seat(); h.go("ground")
	else: g.set_physics_process(true); g.global_position = c + Vector3(0, 9, 0) - s * 12.0; g.face = atan2(-w.x, -w.z); g.fly_to = 1.0; g.fly = 1.0; g.ground = false; g.wait = 5.0; h.mount = g; g.rider = true; g.v = 12.0; h.global_position = g.seat()
	h.reset_physics_interpolation(); await get_tree().create_timer(.3, false).timeout; Game.hud.fade(0); shot(h.global_position + w * 15.0 - s * 3.0 + Vector3(0, 3.0, 0), at + Vector3(0, 9.0, 0), 2.0, 50.0, true); await sink_(); release(); Game.cam.yaw = atan2(w.x, w.z); Game.hud.found("The Way Is Open", "The Moralith lets you pass. On the highest tower of the Silent Kingdom his brother is waiting. He is fire, and you carry the sea: {attack} hurls the water, and held down it raises the great serpent.", "The Moralith"); Game.hud.goal(); Game.keep()
## the Tidelance comes up out of the deep before Asa, and he takes it
func gift(w: Vector3, s: Vector3) -> void:
	var h: Player = Game.hero; var c := h.global_position; var n := Node3D.new(); add_child(n); var m := MeshInstance3D.new(); var gs: Node = (load("res://things/tidelance.glb") as PackedScene).instantiate(); m.mesh = (gs.find_children("*", "MeshInstance3D", true, false)[0] as MeshInstance3D).mesh; gs.free(); var q := Kit.sm("tidelance"); q.set_shader_parameter("tex", load("res://tex/tidelance_c.webp")); q.set_shader_parameter("nrm", load("res://tex/tidelance_n.webp")); q.set_shader_parameter("hue", Game.HUE.tide); q.set_shader_parameter("outed", 1.0); q.set_shader_parameter("full", 1.0); q.set_shader_parameter("pulse", .35); m.material_override = q; m.scale = Vector3.ONE * 1.35; n.add_child(m)
	var l := OmniLight3D.new(); l.light_color = Color(.45, .95, 1.0); l.light_energy = 3.4; l.omni_range = 11.0; l.position.y = .6; n.add_child(l); var a := c - w * 5.4; a.y = -2.6; var b := c - w * 1.25 + Vector3(0, 2.05, 0); var tm := 0.0; var out := false; n.global_position = a; hold(); h.body.play("idle", .3)
	shot(c - w * .6 + s * 3.0 + Vector3(0, 1.7, 0), Vector3(a.x, .6, a.z), 1.0, 44.0, true); Snd.play("sfx_heaven", -3, 1.1)
	while tm < 6.6:
		await get_tree().process_frame; var dt := get_process_delta_time(); tm += dt; hold(); var up := smoothstep(.5, 2.9, tm); var on_ := smoothstep(3.2, 6.0, tm); var p := Vector3(a.x, lerpf(a.y, b.y + .9, up), a.z).lerp(b, on_); n.global_position = p; n.rotation = Vector3(0, tm * 2.3 * (1.0 - on_ * .6), 0); var tip := p + Vector3(0, .9, 0)
		if not out and tip.y > .0: out = true; Game.fx.splash(Vector3(p.x, .05, p.z), 2.0); Game.fx.ring(Vector3(p.x, .1, p.z), 4.5); Snd.play("sfx_splash", 2, .8); Snd.play("arm_tide_out", 2, .8); Game.rumble(.5, .3)
		if out: for i in 3: if randf() < dt * 50.0 * (1.1 - .8 * on_): Game.fx.put(1, p + Vector3(randf_range(-.25, .25), randf_range(-.8, 1.0), randf_range(-.25, .25)), Vector3(0, -.6, 0) + Game.fx.rv(.5), randf_range(.04, .09), .02, randf_range(.4, .8), Color(.82, .97, 1, .95), 9)
		if tm < 3.3: shot(c - w * (.6 - .25 * tm) + s * 3.0 + Vector3(0, 1.7, 0), Vector3(p.x, maxf(p.y, .6) + .25, p.z), 3.0, 44.0)
		else: shot(c - w * (2.9 - .2 * (tm - 3.3)) - s * (4.6 - .2 * (tm - 3.3)) + Vector3(0, 1.25, 0), Vector3(c.x, lerpf(c.y + 1.0, p.y, .45), c.z).lerp(Vector3(p.x, lerpf(c.y + 1.0, p.y, .45), p.z), .5), 3.0, 46.0, true)
	n.queue_free(); Game.put("arm_tide"); Game.put("h_tide_band"); h.arm = "tide"; h.fightt = 6.0; h.body.play("cheer" if h.body.has("cheer") else "cast", .2, .7); Snd.play("sfx_treasure", 0); Game.fx.sparks(c - w * .4 + Vector3(0, 1.5, 0), 26, Color(.6, .95, 1.0)); Game.fx.ring(c + Vector3(0, .1, 0), 3.0); Game.rumble(.8, .4)
	shot(c - w * 2.5 - s * .9 + Vector3(0, .8, 0), c + Vector3(0, 1.12, 0), .5, 42.0, true); tm = 0.0
	while tm < 2.8: await get_tree().process_frame; tm += get_process_delta_time(); h.fightt = 3.0; hold()
	Game.hud.found(Game.ARMNAME.tide, "Living water, the gift of the Moralith. {attack} hurls it. Hold {attack}, let go, and the whole sea rises with you.", "tide")
## while he speaks of his brother the eye goes out over the sea to the tower
func say_far(a: Vector3, b: Vector3, s: float) -> void: await get_tree().create_timer(s, false).timeout; if Game.story.busy and not open(): shot(a, b, .35, 30.0, true)

class_name Snatch extends Node3D
## The day Pip is taken. The music breaks off. A roar out of an empty sky. They look up and see nothing. Then out of the cloud comes the Umbralith and sits down on the roof of the lookout tower. Everyone down the ladder; Pip runs for home,
## and the dragon lets the others run: him he wants. He throws himself off the tower, glides in behind him, closes one foot round him and is gone to the north. What is left are three people on their knees.
## c: the clock of the film. tau: seconds from the moment the claws close. On the hunt it is his foot that is led along the way, not his body: so it comes exactly to where Pip is.
const T0 := 25.0; const LINE := "pip_22c8e870"; const DOWN := 9.55
var F := Vector3(-.94, 0, .342).normalized(); var N := Vector3(-.342, 0, -.94).normalized() # the way home; to the right of it lies the north
var u: Umbral; var wake: WingWake; var h: Player; var pip: Folk; var mari: Folk; var teo: Folk; var A := {}; var c := 0.0; var tau := -T0; var top := Vector3.ZERO; var deck := 0.0; var P0 := Vector3.ZERO; var from := Vector3.ZERO; var off := Vector3.ZERO; var fist := Vector3.ZERO; var chips := []; var was := {}; var fl := 0.0; var grip := 0.0; var sway := Vector3.ZERO; var lastf := Vector3.ZERO
static func warm() -> void: # the dragon is read in beforehand, while nobody waits for him
	for p in ["res://things/umbral.glb", "res://tex/umbral_c.webp", "res://tex/umbral_n.webp", "res://tex/umbral_hc.webp", "res://tex/umbral_hn.webp"]: ResourceLoader.load_threaded_request(p)
func gr(p: Vector3) -> Vector3: return Vector3(p.x, maxf(World.h(p.x, p.z), 0.0) + .03, p.z)
func floor_(p: Vector3) -> float: # he stands on the roof; beside it his claws find the eaves
	var d := Vector2(p.x - top.x, p.z - top.z).length(); return top.y - minf(d * .42, 2.0) if d < 6.5 and p.y > deck else maxf(World.h(p.x, p.z), 0.0)
func way(s: float) -> Vector3: # where his foot is, once he has let go of the roof
	if s < 0.0: var k := clampf(1.0 + s / 1.9, 0.0, 1.0); var a := from; var b := P0; var m0 := F * 9.0 + Vector3(0, 2.0, 0); var m1 := F * 27.0 + Vector3(0, -5.0, 0); var k2 := k * k; var k3 := k2 * k; return a * (2 * k3 - 3 * k2 + 1) + m0 * (k3 - 2 * k2 + k) + b * (3 * k2 - 2 * k3) + m1 * (k3 - k2)
	return P0 + F * (14.2 * s) + N * (6.5 * (s - 1.6 * (1.0 - exp(-s / 1.6)))) + Vector3(0, -2.6 * s * exp(-s * 2.2) + 2.9 * pow(s, 1.42), 0)
## who runs where: [when he is on the ground, from where, how fast]
func run(f, t0: float, a: Vector3, v: float, side: float, stop_ := 99.0) -> float:
	var t := clampf(c - t0, 0.0, stop_); var go := smoothstep(0.0, .5, t) * (1.0 - smoothstep(stop_ - .8, stop_, c - t0)); var d := (t - .25 * minf(1.0, t / .5)) * v; var p := gr(a + F * maxf(d, 0.0) + N * side * smoothstep(0.0, 8.0, d)); f.global_position = p; return v * go
func act(f, clip: String, sp := 1.0, fade := .2) -> void: f.body.play(clip if f.body.has(clip) else "idle", fade, sp)
func turn(f, yaw: float, dt: float, k := 8.0) -> void: f.face = lerp_angle(f.face, yaw, 1.0 - exp(-dt * k)); f.body.rotation = Vector3(0, f.face, 0)
func play() -> void:
	h = Game.hero; pip = Game.folk.pip; mari = Game.folk.marigold; teo = Game.folk.teodor; var H = Game.hud; var S = Game.story; var T := World.on(300, 1120); deck = pip.global_position.y; var bb := Kit.mesh("watchtower").get_aabb(); top = Vector3(299.2, deck - DOWN + bb.end.y + .1, 1119.9); H.film_to = 1.0
	Snd.music("", .08); Game.main.finale.music = "-" # from one beat to the next: nothing
	for f in [pip, mari, teo]: was[f] = [f.home, f.hid, f.global_position, f.face]; f.set_physics_process(false); f.hid = false; f.visible = true; f.mark.visible = false; f.speaking = false; A[f] = Actor.of(f)
	h.lock = true; h.velocity = Vector3.ZERO; h.set_physics_process(false); h.show_arm(); h.band.hold("")
	pip.global_position = Vector3(299.3, deck, 1119.3); h.global_position = Vector3(300.4, deck + .03, 1120.1); mari.global_position = gr(mari_); teo.global_position = gr(teo_); pip.face = PI * .9; h.face = PI * 1.1; mari.face = PI * .9; teo.face = PI; for f in [pip, h, mari, teo]: turn(f, f.face, 9.0); act(f, "idle")
	h.reset_physics_interpolation(); P0 = gr(Vector3(298.6, 0, 1125.4) + F * 34.0) + Vector3(0, .66 * pip.tall, 0); u = Umbral.new(); add_child(u); u.top_level = true; u.physics_interpolation_mode = Node.PHYSICS_INTERPOLATION_MODE_OFF; u.floor_at = floor_; u.on_stroke = beat; wake = WingWake.new(u); add_child(wake); u.face = atan2(F.x, F.z); u.fly = 1.0; u.fly_to = 1.0; u.fold = 0.0; u.fold_to = 0.0; u.hang = 0.0; u.global_position = come(0.0); u.settle(); u.visible = false; u.spoke = true
	S.skip = false; var did := {}; var once := func(k: String, when: float) -> bool:
		if c < when or did.has(k): return false
		did[k] = 1; return true
	var shot_ := -1; var stuck := 0.0; var asked := -9.0; var look := Vector3.ZERO
	while tau < 7.4:
		await get_tree().process_frame; var dt := minf(get_process_delta_time(), .05); c += dt; stuck += dt; tau = c - T0
		if stuck > .5 and (S.skip or Keys.hit("use") or Keys.hit("jump") or Keys.hit("attack")): # one touch too many from the talk before must not cost him the scene: only the second one ends it
			S.skip = false; for k in ["use", "jump", "attack"]: Keys.eat(k)
			if stuck - asked < 1.6: break
			asked = stuck; H.toast("Once more to skip", 1.6)
		people(dt); dragon(dt); rubble(dt); Game.hero.inv = 1.0
		var n := 0 if c < 3.1 else 1 if c < 5.2 else 2 if c < 7.0 else 3 if c < 8.3 else 4 if c < 12.2 else 5 if c < 14.6 else 6 if c < 17.4 else 7 if c < 20.3 else 8 if c < 21.9 else 9 if tau < -.55 else 10 if tau < 1.5 else 11 if tau < 4.3 else 12; var q := []; var hd := u.head_at(); var b := u.at("chest"); var two := pip.global_position.lerp(h.global_position, .5)
		match n:
			0: q = [two + Vector3(.35, 1.0, -2.35 + .06 * c), two + Vector3(0, 1.0 + .15 * smoothstep(1.3, 2.2, c), 0), 4.0, 47.0] # the two of them, from the sea side
			1: var a := c - 3.1; q = [top + Vector3(0, 1.5, 0), top + Vector3(-9.0 + 8.0 * a, 7.0 + 1.2 * sin(a * 2.0), 10.0), 4.0, 62.0] # what they see: clouds, nothing but clouds
			2: q = [mari.global_position.lerp(teo.global_position, .5) + Vector3(.3, 1.9, -3.5), mari.global_position.lerp(teo.global_position, .5) + Vector3(0, 1.25, 0), 4.0, 46.0] # and the two below
			3: q = [pip.global_position + Vector3(-.25, .98, -1.35 + .12 * (c - 7.0)), pip.body.bone("Head") + Vector3(0, .05, 0), 99.0, 36.0] # not a sound
			4: var a := smoothstep(8.3, 11.6, c); q = [gr(T + F * 21.0 + N * 13.0) + Vector3(0, 2.0, 0), (T + Vector3(0, 11.0, 0)).lerp(b, lerpf(.9, .55, a)), 7.0, 58.0 - 6.0 * a] # out of the cloud, on to the roof
			5: q = [gr(T + F * 11.5 - N * 5.0) + Vector3(0, 6.0, 0), hd.lerp(b, .25), 7.0, 50.0] # he looks down and roars
			6: q = [Vector3(T.x + 4.6, lerpf(deck - 1.6, deck - 7.4, smoothstep(14.8, 17.2, c)), T.z + 7.4), Vector3(T.x, lerpf(deck + .6, deck - 5.2, smoothstep(14.8, 17.2, c)), T.z + 3.0), 5.0, 47.0] # the ladder
			7: q = [pip.global_position + F * 3.9 - N * 1.1 + Vector3(0, .8, 0), pip.global_position - F * 6.0 + Vector3(0, 4.3, 0), 99.0, 68.0] # they run; he watches
			8: q = [hd + (F * 5.6 + N * 2.6 + Vector3(0, -1.0, 0)) * (1.0 - .09 * (c - 20.3)), hd + Vector3(0, -.1, 0), 9.0, 33.0] # he has chosen
			9: q = [pip.global_position + F * 3.6 + N * .9 + Vector3(0, .95, 0), pip.global_position - F * 5.0 + Vector3(0, 2.6, 0), 99.0, 62.0] # over the running boy it grows dark
			10: var a := smoothstep(-.55, 1.5, tau); q = [gr(P0 - N * 6.2 + F * (.5 + 5.0 * a)) + Vector3(0, 1.2, 0), P0.lerp(fist, .85) + Vector3(0, .5 + .8 * a, 0), 99.0, 54.0] # from the side: the foot closes, and he is off the ground
			11: var a := smoothstep(1.5, 4.3, tau); q = [fist + Basis(Vector3.UP, u.face) * Vector3(-2.5 + .5 * a, .05 - .4 * a, 1.8 + .9 * a), fist + Vector3(0, -.20 + .5 * a, 0), 99.0, 48.0 + 8.0 * a]
			12: var a := smoothstep(4.3, 7.4, tau); q = [h.global_position - (F + N * .8).normalized() * (3.6 + .5 * a) + Vector3(.5, 1.5, 0), h.global_position + (b - h.global_position).limit_length(12.0) * .5 + Vector3(0, .6, 0), 7.0, 54.0]
		if n in [7, 9, 10, 11]: Game.sky.was = [] # the eye runs with them: nothing blurs that stands still in the picture
		if n in [2, 4, 5, 7, 9, 10, 12]: q[0].y = maxf(q[0].y, World.h(q[0].x, q[0].z) + .45)
		Game.cam.shot = q; if n != shot_ or q[2] > 90.0: shot_ = n; S.cut_to(q)
		if once.call("roar", 1.3): Snd.play("sfx_dragon_roar", 7, .72); Snd.play("sfx_thunder_far_1" if ResourceLoader.exists("res://audio/sfx/sfx_thunder_far_1.mp3") else "sfx_thunder_near_1", -3, .7); Game.shake(.55); Game.rumble(1.0, 1.1)
		if once.call("breath", 7.1): Snd.play("sfx_cloak", -12, .6)
		if once.call("music", 8.3): u.visible = true; Game.main.finale.music = "umbral"; Snd.music("umbral", .05, .05); Snd.play("scene_boss", 3); Game.sky.flash = 1.0; Snd.play("sfx_thunder_near_1", 2); Game.sky.storm_to = 1.0
		if once.call("dive", 9.4): Snd.play("sfx_dragon_wing", 3, .8)
		if once.call("sit", 11.55): land()
		if once.call("roar2", 12.5): Snd.play("sfx_dragon_roar", 8, .95); Game.shake(.9); Game.rumble(1.0, 1.0); Game.blast(gr(T), 2.6, 60.0)
		if once.call("fear", 15.0): Snd.play("sfx_tree_land_1", -4, 1.4); burst(top + Vector3(1.0, -2.0, 2.0), 8)
		if once.call("growl", 20.4): Snd.play("sfx_dragon_breath", 4, .7)
		if once.call("leap", T0 - 1.95): Snd.play("sfx_dragon_wing", 6, .75); burst(top + Vector3(0, -1.0, 0), 22); Snd.at("sfx_tree_land_1", top, 5, 1.1); Game.shake(.6)
		if once.call("slow", T0 - .22): Game.slow(.45, .38)
		if once.call("grab", T0): take()
		if once.call("cry", T0 + .5): Snd.say(LINE); H.speak("Pip", S.lines[LINE][1])
		if once.call("flash", T0 + 2.9): Game.sky.flash = 1.0; Snd.play("sfx_thunder_near_1", 0)
		if once.call("hush", T0 + 4.5): H.speak("", "")
		if once.call("last", T0 + 5.4): Snd.at("sfx_dragon_roar", hd, 7, .86); Game.sky.flash = .8
	await kneel()
## the dragon comes in from the sea, high, and throws himself against the wind over the roof
func come(a: float) -> Vector3: var k := clampf((a - 8.3) / 3.3, 0.0, 1.0); var e := 1.0 - pow(1.0 - k, 1.7); return top - F * 92.0 * (1.0 - e) + N * 16.0 * sin(k * PI) + Vector3(0, 46.0 * pow(1.0 - k, 1.6) + 3.0 * sin(k * PI), 0)
func dragon(dt: float) -> void:
	if c < 8.2: u.global_position = come(0.0); return
	u.ember_to = 1.2; u.jaw_to = .12; u.look_to = Vector2.ZERO; u.flare_to = 0.0; u.gear_to = 0.0; u.push = 0.0; u.crouch_to = 0.0; u.rear_to = 0.0; u.throw_to = 0.0; u.tuck_to = 0.0
	if c < 11.6:
		var near := smoothstep(10.3, 11.3, c); u.fly_to = 1.0; u.fold_to = 0.0; u.tuck_to = .7 if c < 9.6 else 0.0; u.flare_to = near; u.gear_to = near; u.push = near; u.jaw_to = .5 if c > 10.4 else .1; u.global_position = come(c); var d := come(c + .1) - come(c - .1); if d.length() > .2: u.face = lerp_angle(u.face, atan2(d.x, d.z), 1.0 - exp(-dt * 5.0))
	elif tau < -1.9:
		var aim := (pip.global_position - top); var l := clampf(angle_difference(u.face, atan2(aim.x, aim.z)), -1.2, 1.2); u.face = lerp_angle(u.face, atan2(F.x, F.z), 1.0 - exp(-dt * 2.0)); u.fly_to = 0.0; u.hang = move_toward(u.hang, 1.0, dt * 2.0); u.global_position = u.global_position.lerp(top, 1.0 - exp(-dt * 7.0)); u.crouch_to = .35 if c < 12.2 else 0.0
		u.fold_to = .25 if c < 14.4 else .8; u.look_to = Vector2(l * .9, .42); if c > 12.45 and c < 14.1: u.jaw_to = 1.0; u.look_to = Vector2(l * .6, .25 + .05 * sin(c * 30.0)); u.rear_to = .35
		if c > 20.3: u.look_to = Vector2(l, .46 + .06 * smoothstep(20.3, 21.6, c)); u.jaw_to = .25; u.ember_to = 1.8
		if tau > -2.6: u.crouch_to = .9; u.fold_to = .1
		from = Talons.palm(u, "HL"); off = from - u.global_position
	else:
		u.hang = move_toward(u.hang, 0.0, dt * 4.0); u.fly_to = 1.0; u.fold_to = 0.0; var nr := smoothstep(-1.1, -.35, tau) * (1.0 - smoothstep(.5, 1.3, tau)); u.gear_to = smoothstep(-1.4, -.5, tau) if tau < .2 else .80 if tau < 4.3 else .35; u.flare_to = .65 * smoothstep(-.9, -.2, tau) * (1.0 - smoothstep(.0, .3, tau)); u.push = 1.0 if tau > -.1 else .1; u.jaw_to = .9 if tau > 5.3 and tau < 6.6 else .3 if tau < 0.0 else .12; u.look_to = Vector2(.25 * nr, .55 * nr)
		var d := way(tau + .12) - way(tau - .12); u.face = lerp_angle(u.face, atan2(d.x, d.z), 1.0 - exp(-dt * 4.0)); u.global_position = way(tau) - off
	grip = clampf((tau + .10) / .14, 0.0, 1.0); u.grip = {"HL": smoothstep(0.0, 1.0, grip)}; u.pose(dt); var mid := Talons.palm(u, "HL")
	if tau > -1.9: off = off.lerp(mid - u.global_position, 1.0 - exp(-dt * (26.0 if absf(tau) < 1.2 else 7.0))); off.y = clampf(off.y, -7.0, 6.0)
	fist = mid; wake.step(dt); u.spoke = true
## everybody else
func people(dt: float) -> void:
	var fr := atan2(F.x, F.z)
	# the roar: they start, and look up
	h.poser.scare_to = 1.0 if c > 1.45 and c < 14.9 else 0.0
	for f in [pip, mari, teo]: A[f].scare_to = 1.0 if c > 1.38 + .12 * A[f].own / 9.0 and c < 14.6 else 0.0
	h.body.gaze_to = Vector2(.3 * sin(c * 1.1), -.55) if c > 1.4 and c < 14.6 else Vector2.ZERO
	if c < 14.6:
		turn(pip, PI + .5 * sin(c * .9) if c < 8.3 else lerp_angle(PI, 0.2, .4), dt, 4.0); turn(h, PI - .4 * sin(c * .8), dt, 4.0); turn(mari, PI, dt, 3.0); turn(teo, PI, dt, 3.0); act(h, "idle" if c < 1.4 else "crouch" if c > 11.6 else "combatidle", 1.0, .25); return
	# down the ladder, Pip first: hand under hand, the last two metres he jumps
	var lz := func(y: float) -> float: return 1123.32 - .056 * (y - (deck - DOWN)) # the ladder leans
	var ground := gr(Vector3(300, 0, 1123.6)).y
	for e in [[pip, 14.7, 4.6, 15.95], [h, 15.15, 4.9, 16.75]]:
		var f = e[0]; var k: float = c - e[1]; var y = deck + .35 - maxf(0.0, k - .25) * e[2]; var on_ = y > ground + .1; 
		if on_ and k > -1.0:
			f.global_position = Vector3(300.0, minf(y, deck + .1), lz.call(y) + .34 - .25 * (1.0 - smoothstep(0.0, .3, k))); turn(f, PI, dt, 14.0)
			if f == pip: A[pip].rung_to = 1.0; A[pip].rungp = y * 9.0
			else: act(h, "climbdown", 2.2, .12)
		else:
			if f == pip: A[pip].rung_to = 0.0
			if not did_.has(f): did_[f] = c; Snd.at("sfx_step_wood_1", f.global_position, 0); Game.fx.dust(f.global_position, 4)
	if did_.has(pip) and tau < .02: var v := run(pip, did_[pip], Vector3(299.6, 0, 1124.1), runner(), .0); act(pip, "run", 1.35 * clampf(v / 4.2, .6, 1.6), .15); turn(pip, fr + .05 * sin(c * 7.0), dt, 7.0); A[pip].scare_to = 0.0
	if did_.has(h):
		var v := run(h, did_[h], Vector3(300.2, 0, 1124.3), 4.6, -.9, T0 + .9 - did_[h]); act(h, "sprint" if v > 2.2 else "combatidle", clampf(v / 5.2, .7, 1.3) if v > 2.2 else 1.0, .2); turn(h, fr if tau < .8 else atan2(fist.x - h.global_position.x, fist.z - h.global_position.z), dt, 5.0)
	for e in [[mari, 18.6, mari_, 3.6, 3.4], [teo, 18.2, teo_, 2.9, 5.0]]:
		if c > e[1]: var v := run(e[0], e[1], e[2], e[3], e[4], T0 + .6 - e[1]); act(e[0], "run" if v > 1.2 else "idle", clampf(v / 3.0, .6, 1.2), .25); turn(e[0], fr if tau < .6 else atan2(fist.x - e[0].global_position.x, fist.z - e[0].global_position.z), dt, 4.0)
	# in the claw
	if tau >= .02 or grip > .6:
		A[pip].held_to = 1.0; var vf := (fist - lastf) / maxf(dt, .001); sway = sway.lerp((vf * -.018).limit_length(.5), 1.0 - exp(-dt * 3.0)); var up_ := (Basis(Vector3.UP, u.face) * Vector3(-.80, .30 + .06 * sin(tau * 2.3), .44) + sway * .5).normalized(); var fw := Vector3(0, -1, 0); fw = (fw - up_ * fw.dot(up_)).normalized(); var bs := Basis(up_.cross(fw), up_, fw); pip.body.rotation = Vector3.ZERO; pip.global_basis = bs if tau > .25 else pip.global_basis.orthonormalized().slerp(bs, 1.0 - exp(-dt * 16.0)); pip.global_position = pip.global_position.lerp(fist - pip.global_basis * Vector3(0, .60 * pip.tall, -.02), 1.0 if tau > .20 else 1.0 - exp(-dt * 30.0)); pip.speaking = Snd.talking("Pip"); act(pip, "idle", 1.0, .1)
	lastf = fist
var did_ := {}; var mari_ := Vector3(297.9, 0, 1126.6); var teo_ := Vector3(300.3, 0, 1127.6)
func runner() -> float: return 34.0 / maxf(1.0, T0 - did_[pip] - .25) # so that he is exactly there when the foot is
func land() -> void:
	Snd.play("sfx_slam", 7, .7); Snd.play("sfx_tree_land_1", 5, .9); Game.shake(1.3); Game.rumble(1.0, .8); u.shock = 1.4; burst(top, 30); Game.fx.chips(top, 40, Color(.42, .31, .22)); Game.fx.dust(top, 16); Game.blast(gr(top), 3.2, 80.0)
func burst(p: Vector3, n: int) -> void: # shingles and boards
	var bx := BoxMesh.new(); bx.size = Vector3(.22, .05, .8); var m := StandardMaterial3D.new(); m.albedo_color = Color(.17, .12, .09); m.roughness = .9; bx.material = m
	for i in n: var q := MeshInstance3D.new(); q.mesh = bx; q.top_level = true; add_child(q); var a := randf() * TAU; var o := Vector3(cos(a), 0, sin(a)); q.global_position = p + o * randf_range(.5, 3.2) + Vector3(0, randf_range(-1.6, .2), 0); q.scale = Vector3.ONE * randf_range(.5, 1.5); q.rotate(Vector3(randf(), randf(), .1).normalized(), randf() * TAU); chips.append([q, o * randf_range(2.0, 7.0) + Vector3(0, randf_range(.5, 5.0), 0), Vector3(randf() - .5, randf() - .5, .1).normalized(), randf_range(3.0, 12.0)])
func rubble(dt: float) -> void:
	for p in chips: p[1].y -= 14.0 * dt; p[0].global_position += p[1] * dt; p[0].rotate(p[2], dt * p[3]); var g := World.h(p[0].global_position.x, p[0].global_position.z) + .06; if p[0].global_position.y < g: p[0].global_position.y = g; p[1] = Vector3(p[1].x * .4, absf(p[1].y) * .25, p[1].z * .4); p[3] *= .5
func take() -> void:
	Snd.play("sfx_dragon_wing", 6, .8); Snd.at("sfx_slam", P0, 2, 1.2); Game.shake(1.1); Game.rumble(1.0, .7); var g := gr(P0); Game.fx.dust(g, 6); Game.fx.chips(g, 24, Color(.34, .25, .16)); Game.blast(g, 3.4, 80.0)
	for i in 14: var a := randf() * TAU; var o := Vector3(cos(a), 0, sin(a)); Game.fx.put(0, g + o * randf() + Vector3(0, .3, 0), o * randf_range(4.0, 12.0) + F * 5.0 + Vector3(0, 1.6, 0), .8, 3.6, 1.5, Color(.56, .48, .38, .26), 0, 0, 1.2)
func beat(e: float) -> void:
	if not u.visible: return
	Snd.at("sfx_dragon_wing", u.global_position, -1.0 + 6.0 * e, randf_range(.85, 1.05)); var g := maxf(World.h(u.global_position.x, u.global_position.z), 0.0); var k := clampf(1.0 - (u.global_position.y - g) / 46.0, 0.0, 1.0); if k > .05: Game.blast(Vector3(u.global_position.x, g, u.global_position.z), 2.4 * k, 70.0)
## nobody says a word at first. They are where he was taken from them, on their knees
func kneel() -> void:
	Game.slow(1.0, 0.0); Game.hud.speak("", ""); Snd.hush(); Game.main.finale.music = "-"; Snd.music("", 2.5, 2.5); Game.hud.film_to = 1.0; u.visible = false; wake.visible = false; pip.global_basis = Basis(); A[pip].held_to = 0.0; A[pip].held = 0.0; A[pip].rung_to = 0.0; A[pip].scare_to = 0.0; pip.hid = true; pip.visible = false; pip.speaking = false; pip.home = was[pip][0]; pip.global_position = pip.home; pip.body.rotation = Vector3(0, pip.face, 0)
	var o := P0 - F * 6.0; var nw := atan2((F + N).x, (F + N).z)
	for e in [[h, Vector3.ZERO, 0.0], [mari, -F * 2.5 - N * 2.3, .35], [teo, -F * 2.3 + N * 2.5, -.3]]: var f = e[0]; f.global_position = gr(o + e[1]); f.face = nw + e[2]; f.body.rotation = Vector3(0, f.face, 0); act(f, "idle", .6, .1)
	h.poser.scare = 0.0; h.poser.scare_to = 0.0; A[mari].slump = -1.0; A[teo].slump = 1.0; h.poser.slump = 1.0; for f in [mari, teo]: A[f].scare_to = 0.0; A[f].scare = 0.0; A[f].kn = .25; A[f].kn_to = 1.0
	h.poser.kneel = .25; h.poser.kneel_to = 1.0; h.lastface = h.face; h.go("ground"); h.reset_physics_interpolation(); h.set_physics_process(true); var fw := (F + N).normalized(); var sd := fw.cross(Vector3.UP); var tm := 0.0
	while tm < 4.2: # from before them, low; behind them the broken tower
		await get_tree().process_frame; var dt := minf(get_process_delta_time(), .05); tm += dt; rubble(dt); var q := [gr(o + fw * (3.5 - .18 * tm) + sd * .5) + Vector3(0, .95, 0), gr(o - fw * .7) + Vector3(0, .80, 0), 6.0, 47.0]; Game.cam.shot = q; if tm <= dt: Game.story.cut_to(q)
		h.lock = true; if tm > .6 and Game.story.skip: break
	for f in [mari, teo]: f.home = f.global_position; f.goal = f.global_position; f.set_physics_process(true)
	Game.story.skip = false; Game.hud.film_to = 0.0; Game.hud.unreel()
## they get up again
func rise() -> void:
	for f in [mari, teo]: A[f].kn_to = 0.0
	h.poser.kneel_to = 0.0; Game.main.finale.music = ""; teo.idle = "talk"; mari.said = maxi(mari.said, 1); await get_tree().create_timer(1.5, false).timeout
	Game.hud.fade(1); await get_tree().create_timer(.7, false).timeout; h.poser.slump = 0.0; teo.idle = "idle" # the old people go home, he goes on
	for f in [mari, teo]: A[f].slump = 0.0; A[f].kn = 0.0; f.home = was[f][0]; f.goal = f.home; f.global_position = f.home; f.hid = was[f][1]; f.face = was[f][3]; f.reset_physics_interpolation()
	h.poser.kneel = 0.0; Game.hud.fade(0); pip.set_physics_process(true); queue_free()

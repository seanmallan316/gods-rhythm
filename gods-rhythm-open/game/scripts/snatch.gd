class_name Snatch extends Node3D
## The day Pip is taken. The sea falls silent; out of the storm over it breaks the Umbralith, falls on the lookout tower as an eagle falls on a fish, tears Pip off the boards with one foot and beats away with him toward the dark woods.
## Time is counted from the moment the claws close (tau = 0). It is his foot that is led along the way, not his body: so it goes exactly to where Pip stands.
const D := Vector3(-.853, 0, -.522); const N := Vector3(.522, 0, -.853); const FROM := -6.8; const TO := 9.2; const LINE := "pip_22c8e870" # which way he flies; the side of the tower he passes on
var u: Umbral; var wake: WingWake; var pip: Folk; var h: Player; var P0 := Vector3.ZERO; var S0 := Vector3.ZERO; var tau := FROM; var off := Vector3.ZERO; var planks := []; var fist := Vector3.ZERO; var beats := 0
static func warm() -> void: # the dragon is read in beforehand, while nobody waits for him
	for p in ["res://things/umbral.glb", "res://tex/umbral_c.webp", "res://tex/umbral_n.webp", "res://tex/umbral_hc.webp", "res://tex/umbral_hn.webp"]: ResourceLoader.load_threaded_request(p)
func way(s: float) -> Vector3: # where his foot is
	if s < 0.0: var a := -s; return P0 - D * (26.0 * a + .25 * a * a) + Vector3(0, 1.75 * pow(a, 1.9), 0) + N * (3.4 * sin(a * .55) * smoothstep(1.2, 4.0, a))
	return P0 + D * (23.0 * s - 1.6 * (1.0 - exp(-s * 2.0))) + Vector3(0, 2.0 * pow(s, 1.32) + 1.1 * smoothstep(0.0, .8, s), 0) + N * (5.0 * (1.0 - cos(s * .42)))
func play() -> void:
	h = Game.hero; pip = Game.folk.pip; var T := World.on(300, 1120); var H = Game.hud; var S = Game.story; var h0 := pip.home; H.film_to = 1.0; Snd.music("", 1.2)
	P0 = Vector3(300.9, pip.global_position.y, 1117.9); S0 = Vector3(299.5, P0.y, 1118.6); h.lock = true; h.velocity = Vector3.ZERO; var hp := Vector3(300.0, pip.global_position.y + .03, 1119.9); h.global_position = hp; h.reset_physics_interpolation(); h.go("ground")
	u = Umbral.new(); add_child(u); u.top_level = true; u.physics_interpolation_mode = Node.PHYSICS_INTERPOLATION_MODE_OFF; u.floor_at = floor_; u.on_stroke = beat; wake = WingWake.new(u); add_child(wake)
	u.fold = 0.0; u.fold_to = 0.0; u.fly = 1.0; u.fly_to = 1.0; u.hang = 0.0; u.face = atan2(D.x, D.z); u.global_position = way(FROM); u.settle(); off = Vector3(2.9 * .522, 0, -2.9 * .853); for i in 40: step(1.0 / 60.0, true)
	pip.set_physics_process(false); pip.hid = false; pip.visible = true; pip.mark.visible = false; pip.global_position = S0; pip.face = atan2(-D.x, -D.z); pip.body.rotation = Vector3(0, pip.face, 0); pip.body.play("idle", .2); h.face = atan2(-D.x, -D.z); h.lastface = h.face
	S.skip = false; Snd.play("sfx_thunder_near_1", -6); Game.sky.flash = .8; Snd.at("sfx_dragon_roar", u.global_position, -4, .9); var did := {}; var once := func(k: String, when: float) -> bool:
		if tau < when or did.has(k): return false
		did[k] = 1; return true
	tau = FROM; var shot_ := -1; var eye := Vector3.ZERO; var stuck := 0.0; var asked := -9.0
	while tau < TO:
		await get_tree().process_frame; var dt := minf(get_process_delta_time(), .05); tau += dt; stuck += dt; step(dt); hold(dt)
		if stuck > .5 and (S.skip or Keys.hit("use") or Keys.hit("jump") or Keys.hit("attack")): # one touch too many from the talk before must not cost him the scene: only the second one ends it
			S.skip = false; for k in ["use", "jump", "attack"]: Keys.eat(k)
			if stuck - asked < 1.6: break
			asked = stuck; H.toast("Once more to skip", 1.6)
		var q: Array; var n := 0 if tau < -4.5 else 1 if tau < -2.3 else 5 if tau > -.50 and tau < .34 else 2 if tau < 1.05 else 3 if tau < 4.7 else 4; var b := u.at("hip")
		match n:
			0: q = [hp + D * 2.7 + N * .7 + Vector3(0, 1.55, 0), b.lerp(P0 - D * 90.0 + Vector3(0, -2, 0), .74), 6.0, 60.0] # over their shoulders: something comes in off the sea
			1: q = [P0 + D * 3.0 - N * 2.0 + Vector3(0, 1.5, 0), u.head_at().lerp(b, .5), 9.0, 27.0] # straight into his face
			2: var a := smoothstep(-2.3, 1.0, tau); q = [T + N * (25.0 - 2.0 * a) + D * (9.0 + 3.0 * a) + Vector3(0, 5.6, 0), P0.lerp(b, .22 + .58 * smoothstep(.15, 1.05, tau)) + Vector3(0, 1.0, 0), 9.0, 50.0] # from outside: the tower, and he tears past it
			3: var a := smoothstep(1.05, 4.7, tau); Game.sky.was = []; q = [fist - N * (1.4 + .5 * a) + D * (2.5 + .6 * a) + Vector3(0, .55 - .5 * a, 0), fist + Vector3(0, .95 + .5 * a, 0) - D * .3 * a, 99.0, 46.0 + 8.0 * a] # in his claws
			5: q = [S0 - N * 3.5 + D * .2 + Vector3(0, 1.5, 0), S0.lerp(fist, .55 * smoothstep(-.1, .34, tau)) + Vector3(0, 1.1, 0), 99.0, 56.0] # from the boards: the claws close about him
			4: var a := smoothstep(4.7, TO, tau); q = [h.global_position - D * (3.0 + .6 * a) + N * 1.0 + Vector3(0, 1.75, 0), b.lerp(h.global_position + D * 60.0 + Vector3(0, 1.0, 0), .48), 7.0, 50.0 - 5.0 * a] # and Asa stands at the rail
		if n == 2: q[0].y = maxf(q[0].y, World.h(q[0].x, q[0].z) + 1.2)
		Game.cam.shot = q; if n != shot_ or n == 3: shot_ = n; S.cut_to(q)
		if once.call("turn", -2.3): Snd.at("sfx_dragon_roar", u.head_at(), 6, 1.05)
		if once.call("slow", -.30): Game.slow(.30, .42)
		if once.call("grab", 0.0): grab()
		if once.call("cry", .55): Snd.say(LINE); H.speak("Pip", S.lines[LINE][1])
		if once.call("flash", 2.6): Game.sky.flash = 1.0; Snd.play("sfx_thunder_near_1", 0)
		if once.call("rail", 4.7): h.face = atan2(D.x, D.z); h.lastface = h.face; h.global_position = Vector3(298.2, hp.y, 1118.9); h.reset_physics_interpolation()
		if once.call("hush", 5.0): H.speak("", "")
		if once.call("last", 6.0): Snd.at("sfx_dragon_roar", u.head_at(), 7, .86); Game.sky.flash = .9; Snd.play("sfx_thunder_near_1", -5)
	Game.slow(1.0, 0.0); H.speak("", ""); Snd.hush(); Game.cam.shot = []; H.film_to = 0.0; H.unreel(); h.locks.extra = Vector3.ZERO
	pip.global_basis = Basis(); pip.hid = true; pip.home = h0; pip.global_position = h0; pip.body.rotation = Vector3(0, pip.face, 0); pip.speaking = false; pip.set_physics_process(true); queue_free()
func floor_(p: Vector3) -> float: return maxf(World.h(p.x, p.z), 0.0)
## the dragon for one moment
func step(dt: float, still := false) -> void:
	var w := way(tau); var near := smoothstep(-1.8, -.5, tau) * smoothstep(1.4, .5, tau); u.gear_to = smoothstep(-2.0, -.9, tau) if tau < .25 else .28; u.flare_to = .55 * smoothstep(-1.0, -.35, tau) if tau < .12 else 0.0; u.tuck_to = .85 if tau > -4.6 and tau < -1.7 else 0.0; u.push = 1.0 if tau > .15 and tau < 3.4 or tau > 4.4 else .2; u.jaw_to = .9 if tau > -2.5 and tau < -.6 or tau > 5.9 and tau < 7.2 else .12; u.look_to = Vector2(.35 * near, .45 * near); u.ember_to = 1.2; u.spoke = false
	var dr := way(tau + .12) - way(tau - .12); u.face = lerp_angle(u.face, atan2(dr.x, dr.z), 1.0 if still else 1.0 - exp(-dt * 4.0)); u.global_position = w - off; u.pose(dt); var mid := u.at("HLt", Vector3(0, -.020, .030)) # the hollow of his foot
	off = off.lerp(mid - u.global_position, 1.0 - exp(-dt * (30.0 if near > .1 else 5.0))); off.y = clampf(off.y, -2.0, 6.0); fist = mid; wake.step(dt)
	for p in planks: # boards fly
		p[1].y -= 14.0 * dt; p[0].global_position += p[1] * dt; p[0].rotate(p[2], dt * p[3]); var g := World.h(p[0].global_position.x, p[0].global_position.z) + .1; if p[0].global_position.y < g: p[0].global_position.y = g; p[1] = Vector3(p[1].x * .4, absf(p[1].y) * .25, p[1].z * .4); p[3] *= .5
	if tau > -1.2: var far := clampf(1.3 - u.global_position.distance_to(h.global_position) / 55.0, 0.0, 1.0); h.locks.extra = (D + Vector3(0, .25, 0)) * far * 1.6; h.gale = D * far
## Pip in his grip: belly down, arms and legs going
func hold(dt: float) -> void:
	if tau < 0.0: if tau > -1.4: pip.body.play("cheer", .15, 1.5); pip.face = lerp_angle(pip.face, atan2(-D.x, -D.z), 1.0 - exp(-dt * 9.0))
	if tau < 0.0: return
	var b := Basis(Vector3.UP, u.face + .35 + .22 * sin(tau * 5.2)) * Basis(Vector3.RIGHT, .95 * smoothstep(0.0, .35, tau) + .16 * sin(tau * 7.1)) * Basis(Vector3.BACK, .20 * sin(tau * 4.1 + 1.0)); pip.body.rotation = Vector3.ZERO; pip.global_basis = b; pip.global_position = S0.lerp(fist + Vector3(0, .98, 0) - N * .24 - b * Vector3(0, .70, .0), smoothstep(-.02, .16, tau)); pip.speaking = Snd.talking("Pip"); pip.visible = true
	pip.body.play("run" if fmod(tau, 2.2) < 1.3 else "cheer", .25, 1.9)
func grab() -> void:
	Snd.at("sfx_tree_land_1", P0, 5, 1.25); Snd.at("sfx_door_wood", P0, 4, .7); Snd.play("sfx_dragon_wing", 4, .8); Game.shake(1.1); Game.rumble(1.0, .7); Game.fx.chips(P0 + Vector3(0, .6, 0), 30, Color(.50, .36, .24)); Game.fx.chips(P0 + N * 1.4 + Vector3(0, 3.0, 0), 26, Color(.42, .31, .22)); Game.fx.dust(P0 + Vector3(0, .2, 0), 14); Game.blast(Vector3(P0.x, World.h(P0.x, P0.z), P0.z), 3.0, 80.0)
	var bx := BoxMesh.new(); bx.size = Vector3(.16, .05, 1.0); var m := StandardMaterial3D.new(); m.albedo_color = Color(.15, .10, .07); m.roughness = .9; bx.material = m
	for i in 18: var q := MeshInstance3D.new(); q.mesh = bx; q.top_level = true; add_child(q); q.global_position = P0 + N * randf_range(.6, 1.6) + D * randf_range(-1.6, 1.6) + Vector3(0, randf_range(.5, 3.4), 0); q.scale = Vector3(1, 1, randf_range(.5, 1.5)); q.rotate(Vector3(randf(), randf(), randf()).normalized(), randf() * TAU); planks.append([q, D * randf_range(3.0, 12.0) + N * randf_range(-1.0, 5.0) + Vector3(0, randf_range(1.0, 7.0), 0), Vector3(randf() - .5, randf() - .5, randf() - .5).normalized(), randf_range(3.0, 12.0)])
func beat(e: float) -> void:
	beats += 1; Snd.at("sfx_dragon_wing", u.global_position, -2.0 + 6.0 * e, randf_range(.9, 1.1)); var g := maxf(World.h(u.global_position.x, u.global_position.z), 0.0); var k := clampf(1.0 - (u.global_position.y - g) / 46.0, 0.0, 1.0); if k > .05: Game.blast(Vector3(u.global_position.x, g, u.global_position.z), 2.4 * k, 70.0)

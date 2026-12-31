class_name Player extends CharacterBody3D
## Asa. He may go anywhere he can see.
const WALK := 2.3; const RUN := 6.4; const SPRINT := 10.2; const GRAV := 21.0
var body: Body; var band: Band; var poser: Poser; var helix: HelixPlay; var cape: Cape; var st := "ground"; var face := 0.0; var t := 0.0; var hp := 12.0; var hpmax := 12.0; var blow := Vector3.ZERO; var wind := 1.0; var windmax := 1.0; var tired := false; var inv := 0.0; var coy := 0.0; var buf := 0.0; var jumps := 0; var wall := Vector3.ZERO; var fallv := 0.0; var sw := 0; var swt := 0.0; var swbuf := 0.0; var hits := []; var charge := 0.0; var arm := "staff"; var target: Node3D; var carry: Node3D; var liftt := 0.0; var throwt := -1.0; var gone := false; var stepd := 0.0; var safe := Vector3.ZERO; var spd := 0.0; var lean := 0.0; var mount: Node3D; var boat: Node3D; var lock := false; var airt := 0.0; var idle := 0.0; var cam: Node3D; var glidev := 0.0; var fightt := 0.0; var drown := 1.0; var harm := 0.0; var ground_kind := 0; var bufroll := 0.0; var tilt := Vector3.UP; var slow := 1.0; var sparkcd := 0.0; var warp := false; var climbv := Vector2.ZERO; var dive := 0.0; var mantle := -1.0; var m0 := Vector3.ZERO; var m1 := Vector3.ZERO; var bed := false
func _ready() -> void:
	collision_layer = 4; collision_mask = 1 | 2 | 8 | 16; var c := CollisionShape3D.new(); var s := CapsuleShape3D.new(); s.radius = .30; s.height = 1.6; c.shape = s; c.position.y = .82; add_child(c); body = Body.make("asa", 1.7); add_child(body); body.nm = "Asa"; cape = Cape.new(body); add_child(cape); band = Band.new(body); poser = Poser.new(body); body.poser = poser; body.sk.add_child(poser); poser.band = band; cape.poser = poser; floor_max_angle = deg_to_rad(50); floor_snap_length = .45; floor_constant_speed = false; wall_min_slide_angle = deg_to_rad(12); platform_floor_layers = 8; safe = global_position
func can(k: String) -> bool: return Game.flag(k)
func armed() -> bool: return Game.flag("staff") and not carry
func show_arm() -> void: # nothing hangs on him: it grows out of the band when there is need of it
	var w := arm if Game.flag("staff") else ""; var need := fightt > 0.0 or st == "attack"
	if not need and st == "ground" and not lock: var f = Game.cam.foe; need = f != null and is_instance_valid(f) and f.on and f.global_position.distance_to(global_position) < 9.0
	if carry or mount or boat or bed or lock and fightt <= 0.0 or gone or st in ["climb", "swim", "glide"] or helix and helix.on > 0.0: need = false
	band.hold(w if need else "", st == "attack"); poser.up_to = 1.0 if band.cur and band.d < (.75 if band.going > 0 else 1.0) and st == "ground" and spd < 3.0 and not lock else 0.0
func wish() -> Vector3: var v := Keys.move() if not lock else Vector2.ZERO; var b := Basis(Vector3.UP, cam.yaw); return b * Vector3(v.x, 0, v.y)
func _physics_process(dt: float) -> void:
	if warp or gone and st != "dead": return
	t += dt; inv = maxf(0, inv - dt); fightt = maxf(0, fightt - dt); sparkcd = maxf(0, sparkcd - dt); buf = maxf(0, buf - dt); bufroll = maxf(0, bufroll - dt); swbuf = maxf(0, swbuf - dt); coy = maxf(0, coy - dt)
	if not lock:
		if Keys.hit("jump"): buf = .14; Keys.eat("jump")
		if Keys.hit("roll"): bufroll = .16; Keys.eat("roll")
	var w := wish(); var sea: float = Game.sea_at(global_position); var dep := sea - global_position.y
	if st != "ground" and charge > 0: charge = 0; body.glow = Color.BLACK
	if mount and not gone: ride(dt, w); return finish(dt)
	if boat: sail(dt); return finish(dt)
	if bed: body.play("sleep", .1); return finish(dt)
	if mantle >= 0.0: heave(dt); return finish(dt)
	if st in ["ground", "air", "glide", "roll", "attack", "hurt"] and dep > (.20 if leapw and leapq > .5 else 1.15) and velocity.y < 4.0: enter_water(dep)
	match st:
		"ground": ground(dt, w)
		"air": air(dt, w)
		"roll": roll(dt, w)
		"climb": climb(dt)
		"swim": swim(dt, w, sea)
		"glide": glide(dt, w)
		"attack": attack(dt, w)
		"hurt": hurt(dt)
		"dead": velocity.x *= .9; velocity.z *= .9; velocity.y -= GRAV * dt; move_and_slide()
	finish(dt)
func go(n: String) -> void: st = n; airt = 0.0
func turn(to: float, k: float, dt: float) -> void: face = lerp_angle(face, to, 1.0 - exp(-k * dt))
func ground(dt: float, w: Vector3) -> void:
	var m := w.length(); var sprint := (Keys.held("sprint") or Keys.push) and m > .5 and not tired and not carry; if sprint: wind -= dt * .0055; if wind <= 0: tired = true
	if not sprint: wind += dt * (.45 if not tired else .28); if wind >= windmax: tired = false
	var top := SPRINT if sprint else lerpf(0, RUN, smoothstep(.12, .95, m)); if m > .1 and m < .55 and not sprint: top = WALK * clampf(m / .5, .5, 1.3)
	if carry: top = minf(top, 4.0 - carry.heavy * 1.4)
	if dep_now() > .35: top *= lerpf(1.0, .5, clampf((dep_now() - .35) / .8, 0, 1))
	var n := get_floor_normal(); if is_on_floor() and m > .1: var up := w.normalized().dot(Vector3(n.x, 0, n.z)); top *= clampf(1.0 + up * .75, .55, 1.18)
	if throwt >= 0 or liftt > 0: top = 0
	var v := Vector3(velocity.x, 0, velocity.z); var goal := w.normalized() * top if m > .1 else Vector3.ZERO; v = v.move_toward(goal, dt * (34.0 if m > .1 else 40.0) * (.35 if ground_kind == 6 else 1.0)); if m > .1: turn(atan2(w.x, w.z), 13.0, dt)
	velocity.x = v.x; velocity.z = v.z; velocity.y = -2.0 if is_on_floor() else velocity.y - GRAV * dt; move_and_slide(); step_up(w); push_things(); spd = Vector2(get_real_velocity().x, get_real_velocity().z).length()
	if is_on_floor():
		coy = .12; jumps = 0; if dep_now() < .3 and is_on_floor() and get_floor_normal().y > .8: safe = global_position
	elif coy <= 0.0: go("air"); return
	if carry:
		if (Keys.hit("attack") and not lock and liftt <= 0 and throwt < 0): throwt = .38; Keys.eat("attack"); body.play("throw", .08, 2.4, 5.0)
	elif armed() and not lock: want_strike(dt)
	if st != "ground": return
	if buf > 0.0: leap(7.9 + spd * .08); return
	if bufroll > 0.0 and not carry: start_roll(w); return
	stuck = stuck + dt if m > .5 and spd < .5 and throwt < 0 and liftt <= 0 else 0.0
	if m > .5 and not carry and (is_on_wall() or stuck > .12): try_wall(w)
	if mantle >= 0.0: return
	if stuck > .7:
		stuck = 0; var dd := w.normalized()
		if ray(global_position + Vector3(0, 1.0, 0), global_position + Vector3(0, 1.0, 0) + dd * 1.1).is_empty(): velocity = dd * 3.0; velocity.y = 6.2; go("air"); return
	if throwt >= 0: return
	if liftt > 0: return
	# legs keep time with the ground
	idle = 0.0 if spd > .3 or fightt > 0 or lock else idle + dt
	if carry: body.play("carry" if spd > .3 else "carry", .2, clampf(spd / 1.25, .0, 2.6)) 
	elif spd < .25: body.play("combatidle" if fightt > 0 and armed() else "idle" if fmod(idle, 19.0) > 14.9 else "breathe", .22)
	elif spd < 3.3: body.play("walk", .16, spd / 1.42)
	elif spd < 7.6: body.play("run", .16, spd / 5.1)
	else: body.play("sprint", .16, spd / 8.0)
func dep_now() -> float: return Game.sea_at(global_position) - global_position.y
func leap(v: float) -> void:
	velocity.y = v; buf = 0; coy = 0; go("air"); body.play("jump", .06, 1.15, .42); Snd.play("sfx_jump", -8); if randf() < .4: Snd.play("vo_jump_%d" % (1 + randi() % 2), -6)
	Game.fx.dust(global_position, 5)
func air(dt: float, w: Vector3) -> void:
	airt += dt; var v := Vector3(velocity.x, 0, velocity.z); var top := maxf(v.length(), RUN * .9); v = v.move_toward(w * top, dt * 15.0); velocity.x = v.x; velocity.z = v.z; velocity.y -= GRAV * dt * (1.0 if velocity.y > 0 and Keys.held("jump") else 1.45); velocity.y = maxf(velocity.y, -46.0); fallv = velocity.y; if w.length() > .1: turn(atan2(w.x, w.z), 6.0, dt)
	move_and_slide(); if is_on_floor(): land(); return
	over_water(dt, w)
	if buf > 0.0:
		if can("echo") and jumps < 1 and airt > .12: jumps = 1; buf = 0; velocity.y = 7.6; airt = 0; body.play("jump", .05, 1.2, .42); body.model.rotation.x = 0; spin_t = .46; Snd.play("sfx_jump", -6, 1.18); Snd.play("sfx_swing_1", -14, 1.3); Game.fx.puff(global_position + Vector3(0, .3, 0)); return
	if can("glide") and Keys.held("jump") and velocity.y < -2.0 and airt > (.28 if leapw == "" else .60) and not carry: open_wings(); return
	if w.length() > .4 and airt > .08 and is_on_wall() and not carry: try_wall(w)
	if armed() and Keys.hit("attack") and not lock: Keys.eat("attack"); sw = 6; swt = 0.0; hits.clear(); go("attack"); velocity.y = maxf(velocity.y, 3.0) if velocity.y > -6.0 else velocity.y; body.play("jumpatk", .06, 1.7, .9); Snd.play("vo_attack_2", -5); return
	if velocity.y < -15.0 and airt > .9: body.play("fall", .35)
	elif body.cur == "jump" and body.at() > .95: body.play("jump", .1, .02)
	elif body.cur != "jump" and body.cur != "fall": body.play("jump", .2, .05, .86)
var spin_t := 0.0; var swings := 0; var airfall := 0.0; var perf := 0.0; var pop := Vector3.ZERO
func land() -> void:
	jumps = 0; var f := -fallv; go("ground"); ground_kind = World.under(global_position.x, global_position.z); Snd.play("sfx_land_%d" % (1 + randi() % 2), -14 + minf(f, 16) * .5); Game.fx.dust(global_position, 4 + int(f * .5))
	if f > 26.0: hit(minf(8, (f - 22) * .4), global_position, true); body.play("dead", .1, 1.4, 1.0); liftt = 1.0
	elif f > 12.0 and Keys.move().length() > .4: start_roll(wish())
	elif f > 7.0 and Vector2(velocity.x, velocity.z).length() < 2.0: body.play("jump", .05, 1.4, 1.18); liftt = .16
	Game.shake(minf(f * .012, .3)); fallv = 0
func start_roll(w: Vector3) -> void:
	bufroll = 0; if wind < .05: return
	if w.length() > .2: face = atan2(w.x, w.z)
	go("roll"); swt = 0; inv = maxf(inv, .34 if not can("dash") else .52); wind -= .02; body.play("roll", .06, 2.35, .30); Snd.play("sfx_roll", -6); if randf() < .3: Snd.play("vo_roll_%d" % (1 + randi() % 2), -8)
	Game.fx.dust(global_position, 7)
func roll(dt: float, w: Vector3) -> void:
	swt += dt; var f := Vector3(sin(face), 0, cos(face)); var sp := lerpf(10.5, 5.5, smoothstep(.0, .55, swt)); velocity.x = f.x * sp; velocity.z = f.z * sp; velocity.y -= GRAV * dt; move_and_slide(); push_things(true); Game.stir(global_position + Vector3(0, .5, 0), 1.0)
	if is_on_wall() and swt > .05 and swt < .4: Game.bump(self, get_wall_normal())
	if buf > 0 and is_on_floor():
		leap(8.8 if can("leap") else 7.9); if can("leap"): velocity += f * 3.5
		return
	if swt > .55: go("ground" if is_on_floor() else "air")
# ---------------------------------------------------------------- walls: hands on anything steep
func ray(a: Vector3, b: Vector3, m := 11) -> Dictionary: var q := PhysicsRayQueryParameters3D.create(a, b, m, [get_rid()]); return get_world_3d().direct_space_state.intersect_ray(q)
func try_wall(w: Vector3) -> void:
	if Game.main.king.held(global_position) or Game.main.sanct.holy(global_position): return # nobody climbs the walls of a palace, or the windows of a sanctuary
	if tired or wind < .08: return
	var d := w.normalized(); var r := {}
	for y in [1.0, .65, .35]:
		r = ray(global_position + Vector3(0, y, 0), global_position + Vector3(0, y, 0) + d * (.8 if y > .9 else 1.15)); if r and r.normal.y < .72: break
	if Game.inside: # walls are not for climbing in here: only ladders, and ledges he can reach with his hands
		var led := ray(global_position + d * .8 + Vector3(0, 2.7, 0), global_position + d * .8 + Vector3(0, .45, 0)); clingt += get_physics_process_delta_time()
		if led and led.normal.y > .7 and led.position.y - global_position.y < 2.35 and (st == "air" or clingt > .22) and ray(global_position + Vector3(0, .3, 0) - d * .3, Vector3(global_position.x, led.position.y + 1.2, global_position.z) - d * .3).is_empty() and ray(led.position + Vector3(0, .1, 0), led.position + Vector3(0, 1.5, 0)).is_empty(): clingt = 0; start_heave(led.position); return
		if not Game.main.rooms.ladder(global_position): return
	if r.is_empty() or r.normal.y > .72 or r.normal.y < -.5 or d.dot(-Vector3(r.normal.x, 0, r.normal.z).normalized()) < .55: return
	if st == "ground": # a low step is heaved over
		var top := ray(global_position + d * .75 + Vector3(0, 2.4, 0), global_position + d * .75 + Vector3(0, .5, 0)); if top and top.normal.y > .7 and top.position.y - global_position.y < 1.7: start_heave(top.position); return
		if Keys.move().length() < .8: return
		clingt += get_physics_process_delta_time(); if clingt < .16: return
	clingt = 0; wall = r.normal; go("climb"); velocity = Vector3.ZERO; var was := global_position; global_position = r.position + wall * .34 - Vector3(0, 1.0, 0); pop = was - global_position; body.play("climb", .15, 0.0); Snd.play("sfx_climb", -8)
var clingt := 0.0; var stuck := 0.0
func climb(dt: float) -> void:
	if Game.inside and not Game.main.rooms.ladder(global_position): go("air"); return
	if dep_now() > 1.3 and climbv.y > -.1: enter_water(dep_now()); return
	var v := Keys.move() if not lock else Vector2.ZERO; var right := Vector3.UP.cross(wall).normalized(); var up := wall.cross(right).normalized(); climbv = climbv.lerp(v, 1 - exp(-dt * 10)); wind -= dt * (.015 * v.length() + .002) * (1.7 if Game.wet() else 1.0); var sp := 2.1; face = atan2(-wall.x, -wall.z)
	if wind <= 0 or bufroll > 0: bufroll = 0; tired = wind <= 0; go("air"); velocity = wall * 2.5; airt = .3; return
	if buf > 0:
		buf = 0; if v.y > .3 or v.length() < .3: velocity = wall * 6.0 + Vector3(0, 6.5, 0); face = atan2(wall.x, wall.z); go("air"); body.play("jump", .05, 1.2, .42); return
		wind -= .035; global_position += Vector3.ZERO; hopt = .28; hopd = (right * v.x - up * v.y).normalized(); Snd.play("vo_climb_%d" % (1 + randi() % 2), -8)
	var mv := (right * climbv.x - up * climbv.y) * sp; if hopt > 0: hopt -= dt; mv = hopd * 6.5
	velocity = mv; global_position += mv * dt; var c := global_position + Vector3(0, 1.0, 0); var r := ray(c + wall * .3, c - wall * .95)
	if r.is_empty(): r = ray(c - wall * .55 + right * climbv.x * .3, c - wall * .55 - right * signf(climbv.x) * .8) if absf(climbv.x) > .3 else {}
	if r and r.normal.y < .72: wall = wall.lerp(r.normal, 1 - exp(-dt * 12)).normalized(); var goal: Vector3 = r.position + wall * .34 - Vector3(0, 1.0, 0); global_position = global_position.lerp(goal, 1 - exp(-dt * 16))
	else:
		var f := -Vector3(wall.x, 0, wall.z).normalized(); var top := ray(global_position + f * .75 + Vector3(0, 2.6, 0), global_position + f * .75 + Vector3(0, .2, 0)); if top and top.normal.y > .6 and climbv.y < .2: start_heave(top.position); return
		go("air"); velocity = Vector3(0, 1, 0); return
	if climbv.y > .3: var fl := ray(global_position + Vector3(0, .4, 0), global_position - Vector3(0, .15, 0)); if fl and fl.normal.y > .7: go("ground"); return
	if climbv.y < -.2: # over the lip
		var f := -Vector3(wall.x, 0, wall.z).normalized(); var h := ray(global_position + Vector3(0, 1.75, 0) + wall * .3, global_position + Vector3(0, 1.75, 0) + f * .8); if h.is_empty(): var top := ray(global_position + f * .7 + Vector3(0, 2.5, 0), global_position + f * .7 + Vector3(0, .6, 0)); if top and top.normal.y > .6: start_heave(top.position); return
	var a := climbv.length()
	if a < .1: body.ap.speed_scale = 0.0
	elif absf(climbv.x) > absf(climbv.y) * 1.3: body.play("climbr" if climbv.x > 0 else "climbl", .15, a * 2.6)
	elif climbv.y < 0: body.play("climb", .15, a * 2.5)
	else: body.play("climbdown", .15, a * 2.6)
	stepd += a * dt; if stepd > .42: stepd = 0; Snd.play("sfx_climb", -16, randf_range(.85, 1.15))
var hopt := 0.0; var hopd := Vector3.ZERO
func start_heave(to: Vector3) -> void: mantle = 0.0; m0 = global_position; m1 = to + Vector3(0, .02, 0); velocity = Vector3.ZERO; var d := m1 - m0; face = atan2(d.x, d.z); body.play("vault", .1, 1.5, .1); Snd.play("vo_climb_%d" % (1 + randi() % 2), -8)
func heave(dt: float) -> void:
	mantle += dt / clampf((m1.y - m0.y) * .26 + .16, .22, .62); var k := clampf(mantle, 0, 1); var y := smoothstep(0, .72, k); var x := smoothstep(.45, 1.0, k); global_position = Vector3(lerpf(m0.x, m1.x, x), lerpf(m0.y, m1.y, y) + sin(k * PI) * .06, lerpf(m0.z, m1.z, x)); if mantle >= 1.0: mantle = -1.0; go("ground"); coy = .1; velocity = Vector3.ZERO
# ---------------------------------------------------------------- water
func enter_water(dep: float) -> void:
	if carry: Game.drop(self)
	var v := maxf(-velocity.y, 0.0); var top := Vector3(global_position.x, global_position.y + dep, global_position.z); var ball := leapw == "ball" and leapq > .5; var blade := leapw == "dive" and leapq > .5
	# how hard: the height he fell from, and how broad he makes himself
	var e := clampf(sqrt(v * v / (2.0 * GRAV) / 3.0) * (1.25 if ball else .62 if blade else .80), 0.0, 2.2); go("swim")
	if v > 3.5:
		Game.fx.plunge(top, e, 1.0 if ball else .28 if blade else .6, Vector3(velocity.x, 0, velocity.z)); Game.sea.drop(top, e * (.55 if blade else 1.0)); plunge = 2.6; plungek = Vector2(9.0, 4.4) if ball else Vector2(4.2, 2.1) if blade else Vector2(8.0, 3.8); entry = fmod(tumble, TAU); Game.stir(top, 3.0)
		if ball: Snd.play("sfx_cannonball", -9 + minf(e, 1.6) * 6.0, randf_range(.95, 1.08)); Game.shake(.12 + e * .14); Game.rumble(.4 + e * .25, .22)
		elif blade: Snd.play("sfx_dive", -6 + e * 4.0, randf_range(.95, 1.05)); Game.shake(.06); Game.rumble(.2, .1)
		else: Snd.play("sfx_splash", -10 + minf(v, 14) * .6)
		if v > 7.0: Snd.play("sfx_plunge", -8)
		velocity.y = -minf(v, 24.0) * (.62 if ball else .90 if blade else .6); dive = 1.0
		if e > 1.2 and ball: Game.story.told("splash")
	else: Game.fx.splash(top, clampf(v * .12, .4, 2.0)); Snd.play("sfx_splash", -14 + v * .6); velocity.y *= .35; dive = 0.0; leapw = ""
var plunge := 0.0; var plungek := Vector2(8, 3); var entry := 0.0; var leapw := ""; var leapq := 0.0; var leap0 := 1.0; var leapt := 0.0; var tumble := 0.0; var lookw := 0.0; var flips := 0.0; var trailb := 0.0
## is there deep water where he will come down? then he goes in like somebody who enjoys it: from low down rolled up as a ball, from high up like a blade
func over_water(dt: float, w: Vector3) -> void:
	lookw -= dt; leapt = maxf(0.0, leapt - dt)
	if carry or lock or gone or Game.inside: leapw = ""; return
	if bufroll > 0.0 and leapw == "dive": bufroll = 0.0; leapw = "ball"; Snd.play("sfx_swing_1", -14, 1.3)
	if lookw <= 0.0:
		lookw = .07; var q := fall_to(w); var was := leapw
		if q.is_empty():
			if leapw: leapw = ""
		else:
			leapt = q[0]; var need := 1.5 if leapw == "ball" else 2.1
			if q[2] < need - .3: leapw = ""
			elif leapw == "" and q[1] > 1.0 and airt > .05 and velocity.y < 5.0: leapw = "dive" if q[1] > 4.6 and q[2] > 2.3 and bufroll <= 0.0 else "ball"; leap0 = maxf(leapt, .30); leapq = 0.0; tumble = 0.0; flips = 1.0 if leapw == "ball" and leap0 > .72 else 1.0 if q[1] > 15.0 else 0.0; bufroll = 0.0
			if was == "" and leapw: Snd.play("sfx_swing_1", -13, 1.15); if randf() < .6: Snd.play("vo_jump_%d" % (1 + randi() % 2), -5)
	if leapw: leapq = clampf(1.0 - leapt / leap0, 0.0, 1.0)
## where the bow of his flight ends: [seconds, how high above the water, how deep it is], or nothing if it is land or a dock
func fall_to(w: Vector3) -> Array:
	var p := global_position; var v := velocity; var h0 := p.y; var tm := 0.0; var sp := get_world_3d().direct_space_state
	for i in 60:
		var d := .09; tm += d; v.y = maxf(v.y - GRAV * d * 1.4, -46.0); var n := p + v * d; h0 = maxf(h0, n.y); var s: float = Game.sea_at(n); var g := World.h(n.x, n.z)
		if n.y < g and g > s - .2: return []
		if i % 2 == 0 or n.y < s + 2.0: var q := PhysicsRayQueryParameters3D.create(p + Vector3(0, .3, 0), n + Vector3(0, .1, 0), 2 | 8); q.exclude = [get_rid()]; if sp.intersect_ray(q): return []
		if n.y <= s: return [tm, h0 - s, s - g] if s - g > .3 else []
		p = n
	return []
var lastsea := 0.0; var deep := false; var vert := 0.0
func swim(dt: float, w: Vector3, sea: float) -> void:
	var dep := sea - global_position.y; var rise := (sea - lastsea) / dt if absf(sea - lastsea) < .2 else 0.0; lastsea = sea; if dep < 1.5 and not Keys.held("roll"): deep = false
	if dep < -.5: go("air"); velocity += Vector3(sin(face), 0, cos(face)) * 2.0; return   # over the edge of a fall
	if Keys.held("roll") or dep > 4.5: deep = true
	var under := deep and dep > 1.75; var fast := (Keys.held("sprint") or Keys.push) and wind > 0 and not tired; var sp := (4.7 if Game.flag("tide") else 3.6) * (1.3 if Game.flag("tideborn") else 1.0) * (1.65 if fast else 1.0); var tw: float = Game.main.king.tow(global_position) if under else 1.0; sp *= lerpf(1.0, tw, .6); vert = move_toward(vert, 1.0 if under and (Keys.held("roll") or Keys.held("jump")) else 0.0, dt * .9)
	if fast and w.length() > .3: wind -= dt * .0055
	elif not under: wind = minf(windmax, wind + dt * .12); if wind > .5: tired = false
	if wind <= 0: tired = true
	if plunge > 0.0: sink(dt, w, sea, dep); return
	var vy := 0.0
	if Keys.held("roll") and not lock: vy = -2.6 * (1.0 + .7 * vert) * tw; dive = 1.0
	elif Keys.held("jump") and not lock: vy = 2.9 * (1.0 + .6 * vert * float(under)) * lerpf(1.0, tw, .5); dive = maxf(0, dive - dt)
	elif under: vy = 1.4 if w.length() < .1 else 0.0
	if under and w.length() > .2: vy += .5 - sin(maxf(cam.pitch - .42, minf(cam.pitch, 0.0))) * sp * .9
	var h := w * sp; var g := World.h(global_position.x, global_position.z)
	if not under and vy >= -0.1: vy = (sea - .86 - global_position.y) * 5.0 + rise
	if absf(global_position.x) > 3000.0 or absf(global_position.z) > 3000.0: h = Vector3(-global_position.x, 0, -global_position.z).normalized() * 3.0; Game.hint("edge", "The current turns you back. Beyond lies only silence.")
	velocity = velocity.lerp(Vector3(h.x, vy, h.z), 1 - exp(-dt * 3.2)); if not under and vy > -4: velocity.y = lerpf(velocity.y, vy, 1 - exp(-dt * 14))
	move_and_slide(); if w.length() > .1: turn(atan2(w.x, w.z), 5.0, dt)
	drown += dt * .6 if not under or Game.flag("tideborn") else -dt / (120.0 if not Game.flag("tide") else 240.0); drown = clampf(drown, 0, 1); if drown <= 0 and inv <= 0: hit(2, global_position, true)
	if is_on_floor() and (sea - g < 1.05 and not under or dep < .95): go("ground"); return
	if not under and buf > 0: # out onto a bank, a boat, a dock
		buf = 0; var f := Vector3(sin(face), 0, cos(face)); for d in [.6, 1.0, 1.4]: var top := ray(global_position + f * d + Vector3(0, 3.4, 0), global_position + f * d + Vector3(0, .85, 0), 11); if top and top.normal.y > .6: start_heave(top.position); return
		velocity.y = 6.0; go("air"); Game.fx.splash(Vector3(global_position.x, sea, global_position.z), .5); return
	if not under and is_on_wall() and w.length() > .5: try_wall(w); if st == "climb": return
	var a := velocity.length()
	if w.length() > .15 or absf(vy) > 1.5 and under: body.play("swim", .3, clampf(a / 1.6, .8, 2.4))
	else: body.play("swimidle", .4)
	stepd += a * dt; if stepd > 2.6: stepd = 0; if not under: Snd.play("sfx_splash", -24, 1.5); Game.fx.ring(Vector3(global_position.x, sea + .03, global_position.z), .8)
## the water takes his fall from him and gives him back, with the same spring that carries the boat
func sink(dt: float, w: Vector3, sea: float, dep: float) -> void:
	plunge -= dt; var g := World.h(global_position.x, global_position.z); velocity.y += ((sea - .86 - global_position.y) * plungek.x - velocity.y * plungek.y) * dt
	if global_position.y - g < 1.1 and velocity.y < 0.0: velocity.y = lerpf(velocity.y, .8, 1 - exp(-dt * 14))
	var h := Vector3(velocity.x, 0, velocity.z).lerp(w * 3.4 + Vector3(sin(face), 0, cos(face)) * (2.6 if leapw == "dive" else .3), 1 - exp(-dt * 1.5)); velocity.x = h.x; velocity.z = h.z; move_and_slide(); if w.length() > .1: turn(atan2(w.x, w.z), 2.6, dt)
	trailb -= dt; if trailb < 0 and dep > 1.0: trailb = .05; Game.fx.bubbles(global_position + Vector3(0, .8, 0), 1 + int(velocity.length() * .25))
	leapq = move_toward(leapq, 0.0, dt * (1.5 if leapw == "dive" else 2.2)); body.play("swim", .5, 1.3) if leapq < .45 else body.play("fall", .3)
	if velocity.y > -.2 and (dep < 1.25 or dep < 2.0 and w.length() > .3) or plunge <= 0.0: plunge = 0.0; leapw = ""; deep = false; Game.fx.ring(Vector3(global_position.x, sea + .03, global_position.z), 1.1); Snd.play("sfx_splash", -20, 1.35)
## the poses of the jump, and how far he has turned over
func airborne(dt: float) -> void:
	var on := leapw != "" and st in ["air", "swim"]; if not on: leapq = 0.0 if st != "swim" else leapq
	var ball := on and leapw == "ball"; var blade := on and leapw == "dive"; var q := leapq; var wet := st == "swim"
	var tk := smoothstep(.02, .30, q) if ball else (smoothstep(.0, .12, q) * (1.0 - smoothstep(.34, .48, q)) if blade and flips > 0.0 and not wet else 0.0); var ar := smoothstep(.55, .86, q) if blade and not wet else smoothstep(.0, .5, q) if blade else 0.0; var sw_ := smoothstep(.0, .25, q) * (1.0 - ar) * (1.0 - tk) if blade and not wet else 0.0
	poser.tuck = move_toward(poser.tuck, tk, dt * 7.0); poser.arrow = move_toward(poser.arrow, ar, dt * 7.0); poser.swan = move_toward(poser.swan, sw_, dt * 7.0)
	if wet: tumble = entry * smoothstep(0.0, 1.0, q) if on else move_toward(tumble, 0.0, dt * 6.0)
	elif ball: tumble = smoothstep(.0, .92, q) * TAU * flips - .30 * smoothstep(.3, .9, q); entry = -.30
	elif blade: var down := PI - atan2(Vector2(velocity.x, velocity.z).length(), maxf(-velocity.y, 2.0)); tumble = smoothstep(.0, .46, q) * TAU * flips + smoothstep(.10 if flips < 1.0 else .44, .90, q) * down
	else: tumble = move_toward(fmod(tumble, TAU), 0.0 if fmod(tumble, TAU) < PI else TAU, dt * 9.0); tumble = 0.0 if absf(tumble - TAU) < .01 else tumble
# ---------------------------------------------------------------- the cloak as a wing
## the cape between his wrists and his ankles: he flies like a flying squirrel. Speed is what carries him: down gives it, up takes it.
## A dive winds him up for the climb that follows, so that down and up, in rhythm, take him higher and higher.
var air_v := 0.0; var path := 0.0; var bank := 0.0; var surge := .5; var stalled := false; var warm := 0.0; var skim := 0.0; var eddy := 0.0; var fold := 0.0; var folded := false
func open_wings() -> void:
	go("glide"); buf = 0.0; var hv := Vector2(velocity.x, velocity.z).length(); air_v = clampf(Vector2(hv, velocity.y * .8).length(), 9.0, 26.0); path = clampf(atan2(velocity.y, maxf(hv, 3.0)), -.95, .35); surge = .5; stalled = false; warm = 0.0; bank = 0.0; fold = 0.0; folded = false
	Snd.play("sfx_wing_open", 1); Game.rumble(.25, .12); Game.fx.puff(global_position + Vector3(0, .9, 0)); Game.hint("squirrel", "You can let go of {jump}: the cape stays open. Pull the stick back to climb, push it forward and he tucks his arms in and drops fast. Dive, then climb, again and again, and you rise higher. {roll} folds the cape.", 11)
func fold_wings() -> void: go("air"); buf = 0.0; bufroll = 0.0; airt = 0.0; Snd.play("sfx_cloak", -5)
func glide(dt: float, w: Vector3) -> void:
	airt += dt; var s := Keys.move() if not lock else Vector2.ZERO; var up := s.y * (-1.0 if Game.hud.setv.get("fly", 0.0) > .5 else 1.0); if absf(up) < .22: up = 0.0
	var lift: float = Game.updraft(global_position); warm = lerpf(warm, lift, 1 - exp(-dt * 2.4)); var to := lerpf(-.10, .80, up) if up > 0.0 else lerpf(-.10, -.92, -up)
	if air_v < 6.8: stalled = true
	elif air_v > 9.5: stalled = false
	if stalled: to = minf(to, -.28)
	# stick well forward: arms in to his sides, the cape shuts and he drops like a falcon; it opens again before the ground, but not over deep water
	var low := false; var deep: bool = Game.sea.height(global_position.x, global_position.z) - World.h(global_position.x, global_position.z) > 4.0
	if folded or up < -.45: var fall := velocity.normalized() * (4.0 + air_v * .42); low = not deep and (global_position.y - World.h(global_position.x + fall.x, global_position.z + fall.z) < 5.0 + maxf(0.0, -velocity.y) * .34 or not ray(global_position + Vector3(0, .8, 0), global_position + fall, 1).is_empty())
	var shut := airt > .25 and not low and (up < -.25 if folded else up < -.45)
	if shut != folded:
		folded = shut; Snd.play("sfx_cloak" if shut else "sfx_wing_open", -1 if shut else 2, 1.15 if shut else 1.0); Game.rumble(.2 if shut else .4, .10)
		if not shut and air_v > 20.0: Game.shake(.12); Game.fx.puff(global_position + Vector3(0, .9, 0))
	fold = move_toward(fold, 1.0 if folded else 0.0, dt * (5.0 if folded else 4.2))
	if folded: to = -1.30
	elif low: to = maxf(to, -.22)
	if wind <= 0.0: to = minf(to, -.16); tired = true
	if global_position.y > 740.0: to = minf(to, -.06)
	path = move_toward(path, to, dt * (1.9 + 1.3 * fold + (1.8 if low else 0.0)) * clampf(air_v / 13.0, .55, 1.5)); var on := up > .2 and path > .05 and surge > 0.0 and wind > 0.0 and not stalled
	if path < -.35: surge = minf(1.0, surge + dt * .55)
	if on: surge = maxf(0.0, surge - dt * .36)
	air_v = clampf(air_v + (-(14.0 + 10.0 * fold) * sin(path) - lerpf(.0097, .0045, fold) * air_v * air_v + (12.0 if on else 0.0)) * dt, 5.0, 48.0); wind -= dt * (.006 + (.016 if on else 0.0)) * (1.0 if lift <= 0.0 else .2)
	bank = lerpf(bank, s.x, 1 - exp(-dt * 4.2)); face = wrapf(face - bank * dt * 1.75 * clampf(14.0 / air_v, .62, 1.25), -PI, PI); var f := Vector3(sin(face), 0, cos(face)); velocity = f * cos(path) * air_v + Vector3(0, sin(path) * air_v + warm * (1.0 - fold), 0); move_and_slide(); spd = air_v; fallv = -3.0
	global_position.x = clampf(global_position.x, -3000, 3000); global_position.z = clampf(global_position.z, -3000, 3000); body.play("armsopen", .2, .0, 1.35); if body.cur == "armsopen": body.ap.speed_scale = 0
	var p := global_position; var sea := Game.sea.height(p.x, p.z) as float; skim -= dt; eddy -= dt
	if p.y - sea < 1.5 and p.y > sea - .3 and air_v > 9.0 and skim < 0.0: skim = .07; Game.fx.splash(Vector3(p.x, sea, p.z) + f * .4, .55); Game.fx.ring(Vector3(p.x, sea + .03, p.z), 1.6); Snd.at("sfx_splash", p, -20, 1.5)
	if air_v > 15.0 and eddy < 0.0: eddy = .035; for q in cape.tips: Game.fx.put(0, q, velocity * .06, .05, .20, .55, Color(1, 1, 1, .30 * smoothstep(15.0, 26.0, air_v)), 0, 0, 1.0)
	Game.thermal_signs(p, dt)
	if fold > .6 and deep and p.y - sea < 1.0: leapw = "dive"; leapq = 1.0 # straight in, hands first
	if is_on_floor():
		var v := air_v; fallv = -3.0 - maxf(0.0, -sin(path) * v - 13.0) * .9; land(); velocity = f * minf(v, 11.0); if v > 12.5 and st == "ground": start_roll(f)
		return
	if is_on_wall():
		var n := get_wall_normal(); if n.dot(f) > -.5: air_v *= 1.0 - dt * .8; return
		if air_v > 13.0: Game.shake(.35); Game.rumble(.5, .15); Snd.play("sfx_bonk", -4); Game.fx.dust(global_position + f * .5, 5)
		try_wall(f); if st == "glide": velocity = n * 3.0 + Vector3(0, 1.0, 0); fold_wings()
		return
	if airt > .35 and (bufroll > 0.0 or buf > 0.0): fold_wings()
# ---------------------------------------------------------------- the staff
const COMBO := {1: ["atk1", .22, 1.45, .20, .34, .50, 1.0], 2: ["atk2", .46, 1.7, .16, .34, .54, 1.0], 3: ["atk3", .42, 1.75, .27, .44, .60, 1.2], 4: ["atk4", .34, 1.75, .40, .66, .92, 2.4], 5: ["spin", .34, 1.7, .22, .52, .70, 2.2], 6: ["jumpatk", .9, 1.7, .12, .5, .7, 1.8]}  # clip, from, speed, strike on, strike off, over, harm
const ARMS := {"staff": [2.0, 1.0, 1.0], "blade": [1.9, .85, 1.1], "axe": [1.9, 1.15, 1.6], "spear": [2.7, 1.0, 1.15], "hammer": [2.1, 1.35, 2.1]}
func want_strike(dt: float) -> void:
	if Keys.held("attack") and not Keys.mode == "none": charge += dt
	else:
		if charge > .65: strike(5)
		charge = 0
	if charge > .65: fightt = 2.0; body.glow = Color(.25, .8, 1.0) * (.6 + .4 * sin(t * 18))
	else: body.glow = Color.BLACK
	if Keys.hit("attack") and st == "ground": Keys.eat("attack"); strike(1)
func strike(n: int) -> void:
	Game.story.blow(n); swings += 1; sw = n; swt = 0; hits.clear(); swbuf = 0; go("attack"); fightt = 5.0; charge = 0; body.glow = Color.BLACK; var q: Array = COMBO[n]; body.play(q[0], .07, q[2] / ARMS[arm][1], q[1]); var w := wish(); target = Game.nearest_foe(global_position, 6.5, atan2(w.x, w.z) if w.length() > .2 else face)
	if target: var d := target.global_position - global_position; face = atan2(d.x, d.z)
	elif w.length() > .2: face = atan2(w.x, w.z)
	Snd.play("sfx_swing_%d" % (1 + (n - 1) % 3), -4, randf_range(.92, 1.08)); if randf() < .5 or n >= 4: Snd.play("vo_attack_%d" % (1 + randi() % 4), -6)
func attack(dt: float, w: Vector3) -> void:
	var q: Array = COMBO[sw]; var A: Array = ARMS[arm]; swt += dt / A[1]; var f := Vector3(sin(face), 0, cos(face)); var push := (4.6 if sw != 4 else 6.5) * (1.0 - smoothstep(.05, q[4], swt)) if sw != 5 else 1.0; if target and is_instance_valid(target) and global_position.distance_to(target.global_position) < 1.5: push = 0
	velocity.x = f.x * push; velocity.z = f.z * push; velocity.y -= GRAV * dt * (1.6 if sw == 6 else 1.0); move_and_slide(); if swt > q[3] and swt < q[4]: Game.strike(self, global_position + Vector3(0, .95, 0) + (f * A[0] * .52 if sw != 5 else Vector3.ZERO), A[0] * (.72 if sw != 5 else 1.15), q[6] * A[2] * (2.0 if boost > 0 else 1.0), hits, sw >= 4 or boost > 0)
	if Keys.hit("attack") and not lock: swbuf = .35; Keys.eat("attack")
	if sw == 6:
		airfall = minf(airfall, velocity.y)
		if is_on_floor() and swt > .1: slam_down(); return
		if swt > 2.0: go("air")
		return
	if bufroll > 0 and swt > q[3]: start_roll(w); return
	if swbuf > 0 and swt > q[4] and sw < 4: strike(sw + 1); return
	if swt > q[5]: go("ground" if is_on_floor() else "air"); if swbuf > 0 and sw == 4: strike(1)
func slam_down() -> void:
	Game.shake(.35); Game.fx.slam(global_position + Vector3(sin(face), 0, cos(face)) * .6, 3.2); Snd.play("sfx_slam", -4); hits.clear(); Game.strike(self, global_position + Vector3(0, .6, 0) + Vector3(sin(face), 0, cos(face)) * .8, 2.6, 1.8 * ARMS[arm][2], hits, true); go("ground"); fightt = 4; var f := -airfall; airfall = 0
	if f > 26.0: hit(minf(8, (f - 22) * .4), global_position, true)
## slipping through a blow at the last moment: the world holds its breath
func perfect(from: Vector3) -> void:
	if perf > 0: return
	perf = 1.2; wind = minf(windmax, wind + .3); inv = maxf(inv, .5); Game.stop(.22 if can("dash") else .12); Snd.play("sfx_parry", 1); Snd.play("sfx_bonk", -8, 1.5); Game.fx.hit(global_position + Vector3(0, 1, 0), Color(.55, .9, 1), 1.1, (global_position - from).normalized()); Game.rumble(.3, .1)
	for i_ in 16: Game.fx.put(3, global_position + Vector3(0, 1.15, 0) + (from - global_position).normalized() * .6, ((from - global_position).normalized() + Game.fx.rv(.9)) * randf_range(2.0, 6.0), .10, .02, randf_range(.2, .45), Color(1, .86, .52), 9, 0, .4)
	if can("dash"): boost = 3.0; Game.hud.toast("In time! Your next blow lands twice as hard.", 1.6)
var boost := 0.0
func hit(n: float, from: Vector3, soft := false) -> bool:
	if st == "roll" and swt < .34 and not soft and not gone and not lock: perfect(from); return false
	if inv > 0 or gone or lock: return false
	hp = maxf(0, hp - n); inv = 1.0; body.flash = 1.0; Snd.play("vo_hurt_%d" % (1 + randi() % 2), -3); Game.shake(.35); Game.rumble(.6, .2); if carry: Game.drop(self)
	if hp <= 0:
		if mount or boat: Game.dismount()
		gone = true; go("dead"); body.play("dead", .15, 1.2); Game.fallen(); return true
	if soft: return true
	var d := global_position - from; d.y = 0; velocity = d.normalized() * 6.5 + Vector3(0, 4.0, 0); face = atan2(-d.x, -d.z); if st != "swim" and not mount and not boat: go("hurt"); swt = 0; body.play("hit", .06, 1.9, .25)
	return true
func hurt(dt: float) -> void: swt += dt; velocity.y -= GRAV * dt; velocity.x *= 1 - dt * 3; velocity.z *= 1 - dt * 3; move_and_slide(); if swt > .42 and is_on_floor(): go("ground"); fightt = 5
# ---------------------------------------------------------------- carried by others
func ride(dt: float, w: Vector3) -> void:
	velocity = Vector3.ZERO; mount.drive(dt, w); global_position = mount.seat(); face = mount.face; body.play("sit", .2); if (bufroll > 0 or Keys.hit("use")) and not lock and mount.may_leave(): Keys.eat("use"); bufroll = 0; var m := mount; mount = null; m.freed(); go("air"); velocity = Vector3(cos(face), 0, -sin(face)) * 2.4 + Vector3(0, 5, 0)
func sail(dt: float) -> void:
	st = "ground"; drown = 1.0
	boat.steer(dt, Keys.move() if not lock else Vector2.ZERO); global_position = boat.seat(); face = boat.face; velocity = Vector3.ZERO; body.play("combatidle" if false else "idle", .3); if (buf > 0 or Keys.hit("use")) and not lock: Keys.eat("use"); buf = 0; var b := boat; boat = null; b.left(); go("air"); velocity = Vector3(0, 6.5, 0) + Vector3(sin(cam.yaw + PI), 0, cos(cam.yaw + PI)) * 4.0
func push_things(hard := false) -> void:
	for i in get_slide_collision_count(): var c := get_slide_collision(i); var o := c.get_collider(); if o is RigidBody3D: var d := -c.get_normal(); d.y = .1 if not hard else .45; o.apply_central_impulse(d * (o.mass * (1.6 if hard else .28) * clampf(spd, 1.0, 7.0) * (1.0 if hard else .35))); if hard and o.has_method("knock"): o.knock(6.0)
## a kerb, a stair, a doorstep: up he goes without a thought
func step_up(w: Vector3) -> void:
	if not is_on_wall() or w.length() < .2 or not is_on_floor(): return
	var d := w.normalized() * .28; var t0 := global_transform; var up := Vector3(0, .48, 0)
	if test_move(t0, up): return
	if test_move(t0.translated(up), d): return
	var c := KinematicCollision3D.new(); if not test_move(t0.translated(up + d), -up, c): return
	var y := up.y + c.get_travel().y; if y < .04 or c.get_normal().y < .7: return
	global_position += Vector3(0, y + .01, 0) + d * .35
func finish(dt: float) -> void:
	if blow != Vector3.ZERO and st in ["ground", "air", "glide", "roll", "attack"]: move_and_collide(blow * dt)
	perf = maxf(0, perf - dt); boost = maxf(0, boost - dt)
	if st == "attack" and body.held and band.d > .8: var B := body.blade(); var q: Array = COMBO[sw]; Game.fx.swing(B[0], B[1], swt > q[3] - .16 and swt < q[4] + .04, Game.HUE.get(arm, Color.WHITE))
	else: Game.fx.swing(Vector3.ZERO, Vector3.ZERO, false, Color.WHITE)
	if not Game.inside and not bed and global_position.y < World.h(global_position.x, global_position.z) - 1.3: global_position.y = World.h(global_position.x, global_position.z) + .25; velocity = Vector3.ZERO; go("air"); reset_physics_interpolation()   # never lost under the land
	wind = clampf(wind, 0, windmax); if liftt > 0 and not carry: liftt -= dt
	if st != "swim" and drown < 1: drown = minf(1, drown + dt)
	if spin_t > 0: spin_t -= dt
	cape.spread = 0.0; cape.calm = 1.0 if st == "swim" else 0.0
	body.rotation = Vector3(0, face, 0); var tx := 0.0; var tz := 0.0; var by := 0.0
	if st == "ground": var acc := angle_difference(lastface, face) / maxf(dt, .001); lean = lerpf(lean, clampf(-acc * .035 * spd / 7.0, -.34, .34), 1 - exp(-dt * 7)); tz = lean; tx = smoothstep(6, 11, spd) * .06
	elif st == "climb": tx = -asin(clampf(-wall.y, -.8, .8)) * -1.0; lean = 0
	elif st == "swim": var under := dep_now() > 1.75; var a := velocity.length(); tx = clampf(-velocity.y * .22, -1.1, 1.1) if under and a > .6 else 0.0; by = .55 if body.cur == "swim" else -.12; lean = 0
	else: lean *= 1 - dt * 6
	airborne(dt)
	if spin_t > 0: tx += (1.0 - spin_t / .46) * TAU
	if tumble != 0.0: tx = tumble + tx * (1.0 - leapq); by = 0.0
	
	var goal := Quaternion.from_euler(Vector3(tx, 0, tz)); body.model.position = body.model.position.lerp(Vector3(0, by, 0), 1 - exp(-dt * 8))
	if spin_t > 0 or tumble != 0.0: body.model.quaternion = goal; body.model.position = Vector3(0, .8, 0) - goal * Vector3(0, .8, 0)
	elif st != "glide": body.model.quaternion = body.model.quaternion.slerp(goal, 1 - exp(-dt * 11))
	var flying := st == "glide"; poser.wing_to = 1.0 if flying else 0.0; poser.dive = clampf(-path * 1.1, 0.0, 1.0) if flying else 0.0; poser.fold = fold if flying else 0.0; poser.tilt = bank if flying else 0.0
	if flying or poser.wing > .02: # he lies on the air: nose where he flies, leaning into the turn
		var wg := smoothstep(0.0, 1.0, poser.wing); var lie := Quaternion(Vector3(0, 0, 1), bank * .95) * Quaternion(Vector3.RIGHT, 1.32 - path * (.86 + .06 * fold)); body.model.quaternion = body.model.quaternion.slerp(Quaternion.IDENTITY.slerp(lie, wg), 1 - exp(-dt * 14)); body.model.position = Vector3(0, .85, 0) - body.model.quaternion * Vector3(0, .85, 0)
	pop = pop.lerp(Vector3.ZERO, 1 - exp(-dt * 12)); if st == "climb": body.model.position = body.global_basis.orthonormalized().inverse() * pop
	lastface = face; show_arm(); if throwt >= 0: throwt -= dt; if throwt < .16 and carry: Game.hurl(self)
	if liftt > 0 and carry: liftt -= dt
	if st == "ground" and spd > .6 and is_on_floor(): stepd += spd * dt; var L := .78 if spd < 3.3 else 1.45 if spd < 7.6 else 1.95; if stepd > L: stepd = 0; foot()
	var gy := World.h(global_position.x, global_position.z); if global_position.y < gy - 2.5 and not Game.inside and st not in ["climb", "swim"] and mantle < 0.0 and ray(global_position + Vector3(0, .5, 0), Vector3(global_position.x, gy + 1.0, global_position.z), 1).is_empty(): global_position.y = gy + .5; velocity = Vector3.ZERO
func foot() -> void:
	ground_kind = World.under(global_position.x, global_position.z); if ground_kind < 5 and Game.main.road.on(global_position): ground_kind = 5
	var d := dep_now(); if d > .1: Snd.play("sfx_splash", -22 + d * 6, randf_range(1.2, 1.6)); Game.fx.splash(Vector3(global_position.x, global_position.y + d, global_position.z), .25); return
	var wood: bool = global_position.y - World.h(global_position.x, global_position.z) > .4; var n := "wood_%d" % (1 + randi() % 2) if wood else "stone_%d" % (1 + randi() % 3) if ground_kind == 5 else "grass_%d" % (1 + randi() % 4); Snd.play("sfx_step_" + n, -15 + spd * .5, randf_range(.9, 1.12) * (.8 if ground_kind == 3 else 1.0)); if spd > 7 or ground_kind in [3, 4] and spd > 4: Game.fx.dust(global_position, 2)
var lastface := 0.0

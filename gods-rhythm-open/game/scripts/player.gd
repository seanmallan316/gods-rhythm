class_name Player extends CharacterBody3D
## Asa. He may go anywhere he can see.
const WALK := 2.3; const RUN := 6.4; const SPRINT := 10.2; const GRAV := 21.0
var body: Body; var band: Band; var poser: Poser; var helix: HelixPlay; var cape: Cape; var st := "ground"; var face := 0.0; var t := 0.0; var hp := 12.0; var hpmax := 12.0; var blow := Vector3.ZERO; var gale := Vector3.ZERO; var heel := Vector3.ZERO; var skid := 0.0; var flail := 0.0; var fell := 0.0; var fellv := Vector3.ZERO; var spikes: Array = []; var icy := false; var icet := 0.0; var wind := 1.0; var windmax := 1.0; var tired := false; var inv := 0.0; var coy := 0.0; var buf := 0.0; var jumps := 0; var wall := Vector3.ZERO; var fallv := 0.0; var sw := 0; var swt := 0.0; var swbuf := 0.0; var hits := []; var charge := 0.0; var arm := "staff"; var target: Node3D; var carry: Node3D; var liftt := 0.0; var throwt := -1.0; var gone := false; var stepd := 0.0; var safe := Vector3.ZERO; var spd := 0.0; var lean := 0.0; var mount: Node3D; var boat: Node3D; var lock := false; var airt := 0.0; var idle := 0.0; var cam: Node3D; var glidev := 0.0; var fightt := 0.0; var drown := 1.0; var harm := 0.0; var ground_kind := 0; var bufroll := 0.0; var tilt := Vector3.UP; var slow := 1.0; var sparkcd := 0.0; var warp := false; var climbv := Vector2.ZERO; var dive := 0.0; var mantle := -1.0; var m0 := Vector3.ZERO; var m1 := Vector3.ZERO; var bed := false
func _ready() -> void:
	collision_layer = 4; collision_mask = 1 | 2 | 8 | 16; var c := CollisionShape3D.new(); var s := CapsuleShape3D.new(); s.radius = .30; s.height = 1.6; c.shape = s; c.position.y = .82; add_child(c); body = Body.make("asa", 1.7); add_child(body); body.nm = "Asa"; cape = Cape.new(body); add_child(cape); band = Band.new(body); poser = Poser.new(body); body.poser = poser; body.sk.add_child(poser); poser.band = band; cape.poser = poser; tide = Tide.new(self); add_child(tide); great = Special.new(self); add_child(great); poser.great = great; locks = Locks.new(self); add_child(locks); floor_max_angle = deg_to_rad(50); floor_snap_length = .45; floor_constant_speed = false; wall_min_slide_angle = deg_to_rad(12); platform_floor_layers = 8; safe = global_position
func can(k: String) -> bool: return Game.flag(k)
func armed() -> bool: return Game.flag("staff") and not carry
func show_arm() -> void: # nothing hangs on him: it grows out of the band when there is need of it
	var w := arm if Game.flag("staff") else ""; var need := fightt > 0.0 or st == "attack"
	if not need and st == "ground" and not lock: var f = Game.cam.foe; need = f != null and is_instance_valid(f) and f.on and f.global_position.distance_to(global_position) < 9.0
	if carry or (mount or boat) and not (arm == "tide" and fightt > 0.0) or bed or lock and fightt <= 0.0 or gone or st in ["climb", "swim", "glide"] or helix and helix.on > 0.0: need = false
	band.hold(w if need else "", st == "attack"); poser.up_to = 1.0 if band.cur and band.d < (.75 if band.going > 0 else 1.0) and st == "ground" and spd < 3.0 and not lock else 0.0
func wish() -> Vector3: var v := Keys.move() if not lock else Vector2.ZERO; var b := Basis(Vector3.UP, cam.yaw); return b * Vector3(v.x, 0, v.y)
func _physics_process(dt: float) -> void:
	if warp or gone and st != "dead": return
	t += dt; inv = maxf(0, inv - dt); fightt = maxf(0, fightt - dt); sparkcd = maxf(0, sparkcd - dt); buf = maxf(0, buf - dt); bufroll = maxf(0, bufroll - dt); swbuf = maxf(0, swbuf - dt); coy = maxf(0, coy - dt)
	if not lock:
		if Keys.hit("jump"): buf = .14; Keys.eat("jump")
		if Keys.hit("roll"): bufroll = .16; Keys.eat("roll")
	var w := wish(); var sea: float = Game.sea_at(global_position); var dep := sea - global_position.y
	if charge > 0 and (st not in ["ground", "attack", "air"] or lock): charge = 0; great.stop()
	if mount and not gone: ride(dt, w); return finish(dt)
	if boat: sail(dt); return finish(dt)
	if bed: body.play("sleep", .1); return finish(dt)
	if mantle >= 0.0: heave(dt); return finish(dt)
	if st in ["ground", "air", "glide", "roll", "attack", "hurt"] and dep > (.20 if leapw and leapq > .5 else 1.15) and velocity.y < 4.0: enter_water(dep)
	drawn_in(dt)
	match st:
		"ground": ground(dt, w)
		"air": air(dt, w)
		"roll": roll(dt, w)
		"climb": climb(dt)
		"swim": swim(dt, w, sea)
		"glide": glide(dt, w)
		"attack": attack(dt, w)
		"hurt": hurt(dt)
		"chute": shoot_down(dt, w)
		"dead": velocity.x *= .9; velocity.z *= .9; velocity.y -= GRAV * dt; move_and_slide()
	finish(dt)
func go(n: String) -> void: st = n; airt = 0.0
func turn(to: float, k: float, dt: float) -> void: face = lerp_angle(face, to, 1.0 - exp(-k * dt))
## on bare ice his feet will not hold: he gathers speed slowly, cannot stop, drifts on where he was going whatever way he looks, and goes down if he turns too sharply. With iron under his boots it is ground like any other
func glide_on_ice(dt: float, v: Vector3, goal: Vector3, m: float, n: Vector3) -> Vector3:
	var s := v.length(); v += Vector3(n.x, 0, n.z) * 15.0 * dt # down the slope it goes by itself
	if fell > 0.0: return v.move_toward(Vector3.ZERO, dt * 2.6)
	v = v.move_toward(goal, dt * (6.2 if m > .1 else 1.5)); var off := (v - goal).length() if m > .1 else s * .7; skid = lerpf(skid, clampf(off / 6.0, 0.0, 1.0) * clampf(s / 3.0, 0.0, 1.0), 1.0 - exp(-dt * 8.0)); flail = lerpf(flail, skid, 1.0 - exp(-dt * 5.0))
	if s > 5.0 and m > .5 and v.normalized().dot(goal.normalized()) < -.15 and not carry and randf() < dt * 5.5: slip(v)
	elif s > 9.2 and randf() < dt * .55 and not carry: slip(v)
	if skid > .25 and randf() < dt * 26.0: Game.fx.put(0, global_position + Vector3(randf_range(-.2, .2), .06, randf_range(-.2, .2)), v * .25 + Vector3(0, .5, 0), .07, .30, .4, Color(.94, .98, 1, .5), 1.0)
	return v
## the river: it pulls at him wherever he stands or swims in it, and where it goes down the mountain it takes him along
var chute: Chute; var chs := 0.0; var chx := 0.0; var chv := 0.0; var chxv := 0.0; var chw := 0.0; var chroll := 0.0; var chb := 0.0; var chy := 0.0; var chyv := 0.0; var chutet := 0.0; var stream := Vector3.ZERO; var lookt := 0.0
func drawn_in(dt: float) -> void:
	chutet = maxf(0.0, chutet - dt); lookt -= dt; if Game.inside or lock or mount: stream = Vector3.ZERO; return
	if lookt < 0.0:
		lookt = .10; stream = Game.sea.current(global_position) if st in ["ground", "swim"] and dep_now() > .25 else Vector3.ZERO
		if st in ["ground", "air", "swim", "roll", "hurt", "attack"] and chutet <= 0.0: var q := Chute.under(global_position); if q: carried(q); return
	if stream != Vector3.ZERO and st in ["ground", "swim"]: var k := clampf(dep_now() / 1.1, .15, 1.0); move_and_collide(stream * k * dt); if k > .4: Game.hint("current", "The current has hold of you. Swim across it, not against it.", 5)
func carried(q: Array) -> void:
	if carry: Game.drop(self)
	chute = q[0]; chs = q[1]; chx = q[2]; var d := chute.way(chs); chv = maxf(5.0, velocity.dot(d)); chxv = velocity.dot(chute.S[chute.spot(chs)[0]]) * .5; chw = 0.0; chroll = 0.0; chb = 0.0; chy = maxf(0.0, global_position.y - chute.on(chs, chx).y); chyv = minf(0.0, velocity.y * .3); go("chute"); physics_interpolation_mode = Node.PHYSICS_INTERPOLATION_MODE_INHERIT; Snd.play("sfx_plunge", -2, 1.2); Snd.play("vo_hurt_%d" % (1 + randi() % 2), -6, 1.1); Game.rumble(.6, .3); Game.fx.splash(global_position, 1.4)
	Game.hint("chute", "The torrent has you! Steer left and right round the boulders. Hold {roll} to curl up before you hit the pool.", 6)
## down he goes, on his back, feet first. The water is stronger than he is: all he can do is steer, leap, and curl up
func shoot_down(dt: float, w: Vector3) -> void:
	if not is_instance_valid(chute): go("air"); return
	airt += dt; var d := chute.way(chs); var side := chute.S[chute.spot(chs)[0]]; var tuck := Keys.held("roll"); var steer := w.dot(side); var W := chute.wide(chs)
	var top := 11.0 + 6.0 * clampf(-d.y, 0.0, 1.0) + (4.0 if tuck else 0.0); chv = move_toward(chv, top, dt * (15.0 if chv < top else 12.0)); chs += chv * dt
	chxv = move_toward(chxv, steer * (9.5 if not tuck else 5.0), dt * (26.0 if absf(steer) > .1 else 9.0)) - signf(chx) * maxf(0.0, absf(chx) - .62) * 60.0 * dt; chx += chxv * dt / W; if absf(chx) > .93: chx = signf(chx) * .93; chxv *= -.45; if chw <= 0.0: chw = .25; Snd.play("sfx_rock_bump", -8, 1.2); Game.shake(.12)
	chw = maxf(0.0, chw - dt); var was := chute.swell(chs - chv * dt); var hump := (chute.swell(chs) - was) / maxf(dt, .001)
	if chy <= .02 and hump < -3.4 and chv > 8.0: chyv = 3.2; Game.fx.splash(global_position, 1.1); Snd.play("sfx_splash", -6, randf_range(.7, .9)) # over a ledge: he leaves the water
	if buf > 0.0 and chy <= .05: buf = 0.0; chyv = 6.2; Snd.play("vo_jump_1", -6); Game.fx.splash(global_position, 1.3)
	var air_ := chy > .05; chyv -= 15.0 * dt; chy = maxf(0.0, chy + chyv * dt); if chy <= 0.0: if air_ and chyv < -3.0: Game.fx.splash(global_position, 1.5); Snd.play("sfx_splash", -3, randf_range(.6, .8)); Game.shake(.14); Game.rumble(.35, .1)
	if chy <= 0.0: chyv = 0.0
	for r in chute.rocks: # a boulder in his way
		if not r[5] or absf(chs - r[3]) > r[1] + .5 or chy > r[1] * .95: continue
		var dx: float = (chx - r[4]) * W
		if absf(dx) < r[1] * .82 + .35 and chb <= 0.0:
			chb = .7; chxv = signf(dx if absf(dx) > .05 else 1.0) * 9.0; chv *= .55; chyv = 3.4; chroll = signf(dx) * TAU; Snd.play("sfx_rock_bump", 3, randf_range(.9, 1.1)); Game.shake(.45); Game.rumble(.9, .25); Game.fx.splash(global_position, 2.0); Game.slow(.45, .18); bruise(1.0 if tuck else 2.0); if gone: return
	chb = maxf(0.0, chb - dt); chroll = move_toward(chroll, 0.0, dt * 9.0); var p := chute.on(chs, chx) + Vector3(0, chy + .16, 0); velocity = (p - global_position) / maxf(dt, .001); global_position = p; spd = chv; face = lerp_angle(face, atan2(d.x, d.z), 1.0 - exp(-dt * 7.0)); body.play("fall", .2, .7)
	if chy < .1 and randf() < dt * 55.0: var s := 1.0 if randf() < .5 else -1.0; Game.fx.put(1, p + side * s * .3 + d * .5 + Vector3(0, .2, 0), d * chv * .6 + side * s * randf_range(2, 6) + Vector3(0, randf_range(2, 5), 0), randf_range(.05, .13), .03, .7, Color(.92, .98, 1, .9), 11); Game.fx.put(0, p + side * s * .5, d * chv * .5 + side * s * 3.0 + Vector3(0, 1.6, 0), .35, 1.5, .6, Color(.92, .98, 1, .35), 3)
	if chs >= chute.long - 1.2: # the end of it
		var f := Vector3(d.x, 0, d.z).normalized(); Snd.play("sfx_chute_end", 4); Snd.play("vo_jump_2", -4); go("air"); velocity = f * chv * .62 + Vector3(0, 3.5 if not tuck else 1.5, 0); chutet = 2.5; Game.shake(.6); Game.rumble(1.0, .5); Game.fx.splash(global_position, 3.0); Game.hud.toast("You rode the High Torrent!" if hp > 0 else "", 3); crash = .55 if not tuck else .0
var crash := 0.0; var off_ := 0.0
func bruise(n: float) -> void:
	if inv > 0.0 or gone: return
	hp = maxf(0.0, hp - n); inv = .8; body.flash = 1.0; Snd.play("vo_hurt_%d" % (1 + randi() % 2), -3)
	if hp <= 0.0: gone = true; go("dead"); body.play("dead", .15, 1.2); Game.fallen()
## both feet from under him
func slip(v: Vector3) -> void:
	fell = 1.55; fellv = v; flail = 0.0; Snd.play("sfx_ice_slip", -1, randf_range(.95, 1.06)); Snd.play("vo_hurt_%d" % (1 + randi() % 2), -9, 1.05); body.play("dead", .10, 2.1); Game.rumble(.4, .15); Game.hint("ice", "Bare ice! It will not hold you. Go slowly, and do not turn sharply. Somebody under the frozen lake may know a way.", 7)
func on_ice(dt: float) -> void:
	icet -= dt; if icet < 0.0: icet = .08; icy = st == "ground" and not mount and not Game.inside and not Game.flag("boots") and World.ice(global_position.x, global_position.z) and not Game.main.road.on(global_position)
	if not icy or st != "ground": skid = lerpf(skid, 0.0, 1.0 - exp(-dt * 9.0)); flail = lerpf(flail, 0.0, 1.0 - exp(-dt * 7.0))
	if fell > 0.0:
		fell -= dt; if st != "ground": fell = 0.0; return
		buf = 0.0; bufroll = 0.0; if fell < .62 and body.cur == "dead": body.play("land", .22, .9)
		if fell <= 0.0: body.play("idle", .25)
## iron teeth under his boots: bolted to straps, he wears them wherever there is snow
func shoe() -> void:
	var want: bool = Game.flag("boots") and (Game.sky.cold > .04 or ground_kind in [3, 6])
	if want and spikes.is_empty():
		var ms := Spikes.pair(); for k in 2: var at := BoneAttachment3D.new(); at.bone_name = ["LeftFoot", "RightFoot"][k]; body.sk.add_child(at); var mi := MeshInstance3D.new(); mi.mesh = ms[0]; mi.material_override = ms[1]; at.add_child(mi); mi.transform = Spikes.fit(body.sk, at.bone_name, k); spikes.append(mi)
	for q in spikes: q.visible = want
func ground(dt: float, w: Vector3) -> void:
	if fell > 0.0: w = Vector3.ZERO
	var m := w.length(); var sprint := (Keys.held("sprint") or Keys.push) and m > .5 and not tired and not carry; if sprint: wind -= dt * .0055; if wind <= 0: tired = true
	if not sprint: wind += dt * (.45 if not tired else .28); if wind >= windmax: tired = false
	var top := SPRINT if sprint else lerpf(0, RUN, smoothstep(.12, .95, m)); if m > .1 and m < .55 and not sprint: top = WALK * clampf(m / .5, .5, 1.3)
	if carry: top = minf(top, 4.0 - carry.heavy * 1.4)
	if dep_now() > .35: top *= lerpf(1.0, .5, clampf((dep_now() - .35) / .8, 0, 1))
	var n := get_floor_normal(); if is_on_floor() and m > .1: var up := w.normalized().dot(Vector3(n.x, 0, n.z)); top *= clampf(1.0 + up * .75, .55, 1.18)
	if throwt >= 0 or liftt > 0: top = 0
	if great.k > .12: top = minf(top, 2.1)
	var v := Vector3(velocity.x, 0, velocity.z); var goal := w.normalized() * top if m > .1 else Vector3.ZERO; v = glide_on_ice(dt, v, goal, m, n) if icy else v.move_toward(goal, dt * (34.0 if m > .1 else 40.0)); if m > .1 and fell <= 0.0: turn(atan2(w.x, w.z), 13.0, dt)
	velocity.x = v.x; velocity.z = v.z; velocity.y = -2.0 if is_on_floor() else velocity.y - GRAV * dt; move_and_slide(); step_up(w); push_things(); spd = Vector2(get_real_velocity().x, get_real_velocity().z).length()
	if is_on_floor():
		coy = .12; jumps = 0; if dep_now() < .3 and is_on_floor() and get_floor_normal().y > .8: safe = global_position
	elif coy <= 0.0: go("air"); return
	if carry:
		if (Keys.hit("attack") and not lock and liftt <= 0 and throwt < 0): throwt = .38; Keys.eat("attack"); body.play("throw", .08, 2.4, 5.0)
	elif armed() and not lock and fell <= 0.0: want_strike(dt)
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
	airt += dt; var v := Vector3(velocity.x, 0, velocity.z); var top := maxf(v.length(), RUN * .9); off_ = maxf(0.0, off_ - dt); v = v.move_toward(w * top, dt * (15.0 if off_ <= 0.0 else 0.0)); velocity.x = v.x; velocity.z = v.z; velocity.y -= GRAV * dt * (1.0 if velocity.y > 0 and Keys.held("jump") else 1.45); velocity.y = maxf(velocity.y, -46.0); fallv = velocity.y; if w.length() > .1: turn(atan2(w.x, w.z), 6.0, dt)
	move_and_slide(); if is_on_floor(): land(); return
	over_water(dt, w)
	if hang_t > 0.0: hang_t -= dt; velocity.y = maxf(velocity.y, -2.5)
	if flew and buf > 0.0 and airt > .12 and can("glide") and not carry: open_wings(); return
	if buf > 0.0:
		if can("echo") and jumps < 1 and airt > .12: jumps = 1; buf = 0; velocity.y = 7.6; airt = 0; body.play("jump", .05, 1.2, .42); body.model.rotation.x = 0; spin_t = .46; Snd.play("sfx_jump", -6, 1.18); Snd.play("sfx_swing_1", -14, 1.3); Game.fx.puff(global_position + Vector3(0, .3, 0)); return
	if can("glide") and Keys.held("jump") and velocity.y < -2.0 and airt > (.28 if leapw == "" else .60) and not carry: open_wings(); return
	if w.length() > .4 and airt > .08 and is_on_wall() and not carry: try_wall(w)
	if great.k > 0.0 or armed() and not carry and Keys.held("attack") and aloft(): # he hangs on the wind and gathers himself
		if gathers(dt): return
		if great.k > .15: velocity.y = lerpf(velocity.y, -3.2, 1 - exp(-dt * 5.0)); velocity.x *= exp(-dt * 1.5); velocity.z *= exp(-dt * 1.5); var q := sky_foe(26.0); if q: face = lerp_angle(face, atan2(q.global_position.x - global_position.x, q.global_position.z - global_position.z), 1 - exp(-dt * 8))
	if armed() and Keys.hit("attack") and not lock and aloft(): Keys.eat("attack"); sky_strike(1); return
	if armed() and Keys.hit("attack") and not lock: Keys.eat("attack"); sw = 6; swt = 0.0; hits.clear(); go("attack"); velocity.y = maxf(velocity.y, 3.0) if velocity.y > -6.0 else velocity.y; body.play("jumpatk", .06, 1.7, .9); Snd.play("vo_attack_2", -5); return
	if velocity.y < -15.0 and airt > .9: body.play("fall", .35)
	elif body.cur == "jump" and body.at() > .95: body.play("jump", .1, .02)
	elif body.cur != "jump" and body.cur != "fall": body.play("jump", .2, .05, .86)
var spin_t := 0.0; var swings := 0; var airfall := 0.0; var perf := 0.0; var pop := Vector3.ZERO
## out of the sky: coming in flat he rolls and is up again, still running; coming down steep he lands on one knee with his fist in the earth
var flew := false
func touch_down(f: Vector3, v: float, sink: float) -> void:
	flew = false; var along := sqrt(maxf(0.0, v * v - sink * sink)); var high := airt > .8; go("ground"); jumps = 0; fallv = 0.0; ground_kind = World.under(global_position.x, global_position.z)
	if not high and v < 9.0: velocity = f * minf(along, 6.0); Snd.play("sfx_land_%d" % (1 + randi() % 2), -10); Game.fx.dust(global_position, 5); return
	if lock: velocity = Vector3.ZERO; return
	if along > 9.0 and sink < along * .52 and fold < .35 and sink < 11.0: # flat: over the shoulder and on
		velocity = f * clampf(along, 9.0, 15.0); wind = maxf(wind, .08); start_roll(f); Snd.play("sfx_land_%d" % (1 + randi() % 2), -6); Snd.play("sfx_cloak", -8, 1.1); Game.fx.dust(global_position, 14); Game.stir(global_position, 2.0); Game.shake(.10 + .01 * along); Game.rumble(.35, .1); return
	var hard := clampf((sink - 4.0) / 18.0, 0.0, 1.0); velocity = f * minf(along, 7.0) * .35; face = atan2(f.x, f.z); lastface = face; body.play("idle", .04); poser.fist = .0001; liftt = .80; inv = maxf(inv, .7)
	Snd.play("sfx_hero_land", 2.0 + 3.0 * hard, randf_range(.96, 1.03) - .08 * hard); Snd.play("vo_attack_2" if hard > .45 else "vo_climb_1", -7); Touchdown.strike(global_position + f * .42, hard); Game.slow(.30, .07 + .05 * hard)
	if sink > 30.0: hit(minf(4.0, (sink - 28.0) * .3), global_position, true)
func land() -> void:
	if flew and not lock and airt > .35 and -fallv < 30.0 and -fallv > 5.0: var hv := Vector3(velocity.x, 0, velocity.z); touch_down(hv.normalized() if hv.length() > .5 else Vector3(sin(face), 0, cos(face)), sqrt(hv.length_squared() + fallv * fallv), -fallv); return
	flew = false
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
	if crash > 0.0: crash = 0.0; bruise(1.0); velocity.y = minf(velocity.y, -9.0); Game.hint("churn", "The falling water holds you under. Swim out from under it!", 4)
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
	flew = true; brl = 0.0; hang_t = 0.0; go("glide"); buf = 0.0; var hv := Vector2(velocity.x, velocity.z).length(); air_v = clampf(Vector2(hv, velocity.y * .8).length(), 9.0, 26.0); path = clampf(atan2(velocity.y, maxf(hv, 3.0)), -.95, .35); surge = .5; stalled = false; warm = 0.0; bank = 0.0; fold = 0.0; folded = false
	Snd.play("sfx_wing_open", 1); Game.rumble(.25, .12); Game.fx.puff(global_position + Vector3(0, .9, 0)); Game.hint("squirrel", "You can let go of {jump}: the cape stays open. Pull the stick back to climb, push it forward and he tucks his arms in and drops fast. Dive, then climb, again and again, and you rise higher. {roll} rolls him once round himself, and nothing can hit him. {jump} lets go of the cape.", 11)
func fold_wings() -> void: brl = 0.0; go("air"); buf = 0.0; bufroll = 0.0; airt = 0.0; Snd.play("sfx_cloak", -5)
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
	bank = lerpf(bank, s.x, 1 - exp(-dt * 4.2)); face = wrapf(face - bank * dt * 1.75 * clampf(14.0 / air_v, .62, 1.25), -PI, PI); var f := Vector3(sin(face), 0, cos(face)); velocity = f * cos(path) * air_v + Vector3(0, sin(path) * air_v + warm * (1.0 - fold), 0) + Vector3(-f.z, 0, f.x) * brs * sin(brl * PI) * 11.0; move_and_slide(); spd = air_v; fallv = -3.0
	global_position.x = clampf(global_position.x, -3000, 3000); global_position.z = clampf(global_position.z, -3000, 3000); body.play("armsopen", .2, .0, 1.35); if body.cur == "armsopen": body.ap.speed_scale = 0
	var p := global_position; var sea := Game.sea.height(p.x, p.z) as float; skim -= dt; eddy -= dt
	if p.y - sea < 1.5 and p.y > sea - .3 and air_v > 9.0 and skim < 0.0: skim = .07; Game.fx.splash(Vector3(p.x, sea, p.z) + f * .4, .55); Game.fx.ring(Vector3(p.x, sea + .03, p.z), 1.6); Snd.at("sfx_splash", p, -20, 1.5)
	if air_v > 15.0 and eddy < 0.0: eddy = .035; for q in cape.tips: Game.fx.put(0, q, velocity * .06, .05, .20, .55, Color(1, 1, 1, .30 * smoothstep(15.0, 26.0, air_v)), 0, 0, 1.0)
	Game.thermal_signs(p, dt)
	if fold > .6 and deep and p.y - sea < 1.0: leapw = "dive"; leapq = 1.0 # straight in, hands first
	if is_on_floor():
		touch_down(f, air_v, -sin(path) * air_v)
		return
	if is_on_wall():
		var n := get_wall_normal(); if n.dot(f) > -.5: air_v *= 1.0 - dt * .8; return
		if air_v > 13.0: Game.shake(.35); Game.rumble(.5, .15); Snd.play("sfx_bonk", -4); Game.fx.dust(global_position + f * .5, 5)
		try_wall(f); if st == "glide": velocity = n * 3.0 + Vector3(0, 1.0, 0); fold_wings()
		return
	if brl > 0.0: brl += dt / (.74 if fold < .5 else .55)
	if brl >= 1.0: brl = 0.0
	if bufroll > 0.0 and brl <= 0.0 and airt > .15: bufroll = 0.0; barrel(s.x)
	if brl > 0.0 and eddy < .02: for q in cape.tips: Game.fx.put(0, q, velocity * .05, .07, .30, .75, Color(1, 1, 1, .34), 0, 0, 1.0)
	if lock or airt < .2: return
	if Keys.hit("attack") and armed(): Keys.eat("attack"); fold_wings(); sky_strike(1); return
	if airt > .35 and buf > 0.0: fold_wings(); Game.hint("letgo", "You let go of the cape. Now your hands are free: {attack} strikes, {spark} slings, {weapon} changes what you hold. {jump} opens the cape again.", 7)
# ---------------------------------------------------------------- falling free
## What a body does that has nothing to stand on: it lies down on the wind. At first the wind comes from ahead, so he lies slanting, breast to where he is going; the faster he falls, the flatter he lies (the hill of the parachutists).
## Stick forward: arms back, head low, he shoots ahead; back: he sits up into the wind and slows; sideways: one shoulder drops and he turns. Hit, he tumbles until he has found his arch again. Near the ground his feet come down.
var skyf := 0.0; var skyp := 0.0; var skyr := 0.0; var skyt := 0.0; var toss := 0.0; var tossa := 0.0; var wasf := false
func falling(dt: float) -> float:
	var free_ := (st == "air" and (flew or airt > .7 and velocity.y < -11.0) or st == "attack" and sw > 6 and sw != 20 or st == "hurt") and great.w < .05 and leapw == "" and not lock and aloft(); var fight := st == "attack" and sw > 6; var p := global_position; var h := p.y - maxf(World.h(p.x, p.z), Game.sea_at(p)); var v := velocity; var hv := Vector2(v.x, v.z).length(); var sp := v.length()
	if free_ and not wasf: skyt = 0.0; skyp = clampf(1.32 - path * .5, .7, 1.7) if poser.wing > .3 else skyp
	wasf = free_; skyt += dt; skyf = move_toward(skyf, 1.0 if free_ else 0.0, dt * (5.0 if free_ else 4.0)); if skyf <= 0.0: poser.fall_to = 0.0; poser.trail_to = 0.0; toss = 0.0; return 0.0
	var m := Keys.move(); var fwd := clampf(-m.y, -1, 1) if st == "air" else 0.0; var rd := smoothstep(6.0 + sp * .16, 3.0 + sp * .08, h) if st == "air" else 0.0; poser.ready_ = lerpf(poser.ready_, rd, 1 - exp(-dt * 9)); poser.track = lerpf(poser.track, maxf(0.0, fwd) * (1.0 - rd), 1 - exp(-dt * 4)); poser.gale_ = clampf(sp / 30.0, 0.0, 1.0)
	if st == "hurt": toss = 1.0
	toss = move_toward(toss, 0.0, dt * .9); tossa = fposmod(tossa + dt * 9.0 * toss, TAU) if toss > .05 else lerp_angle(tossa, 0.0, 1 - exp(-dt * 8)); poser.flop = lerpf(poser.flop, toss, 1 - exp(-dt * 10))
	var wind_ := atan2(-v.y, maxf(hv, .5)); var want := clampf(wind_, 1.02, 1.62) + .30 * maxf(0.0, fwd) - .45 * maxf(0.0, -fwd); want = lerpf(want, .10, rd); if fight: want = .95 if lunge > 0.0 and swt < COMBO[sw][3] else .42
	skyp = lerpf(skyp, want + .05 * sin(t * 3.1) + .025 * sin(t * 7.7), 1 - exp(-dt * (5.0 if fight else 3.2))); var turn_v := angle_difference(lastface, face) / maxf(dt, .001); skyr = lerpf(skyr, clampf(-turn_v * .16, -.6, .6) + .06 * sin(t * 2.3), 1 - exp(-dt * 5)); poser.bankf = clampf(-turn_v * .3, -1, 1)
	poser.fall_to = 0.0 if fight else 1.0; poser.trail_to = 1.0 if fight else 0.0
	return smoothstep(0.0, 1.0, skyf)
# ---------------------------------------------------------------- once round himself, and what would have struck him goes past
var brl := 0.0; var brs := 1.0; var brn := 1.0; var flyq := Quaternion.IDENTITY; var hang_t := 0.0; var sway_v := Vector3.ZERO
func barrel(x: float) -> void:
	if wind < .05: return
	brs = signf(x) if absf(x) > .2 else -brs; brl = .001; brn = 1.0 if fold < .6 else 2.0; inv = maxf(inv, .60); wind -= .03; air_v = minf(air_v + 2.5, 48.0); Snd.play("sfx_cloak", 1, 1.2); Snd.play("sfx_swing_2", -5, .72); Game.rumble(.35, .18); if randf() < .5: Snd.play("vo_roll_%d" % (1 + randi() % 2), -8)
# ---------------------------------------------------------------- the fight in the air: the cape let go, both hands free. Every blow carries him to his foe and holds him up a little
func aloft() -> bool: var p := global_position; return p.y - maxf(World.h(p.x, p.z), Game.sea_at(p)) > 4.5 and ray(p, p + Vector3(0, -4.0, 0)).is_empty()
func sky_foe(r: float) -> Node3D:
	var b: Node3D = null; var bd := 1e9; var p := global_position + Vector3(0, .9, 0)
	for f in Game.foes:
		if not is_instance_valid(f) or not f.alive(): continue
		var c := heart_of(f); var l := c.distance_to(p); if l > r + f.rad or f is Brother and not f.mark() and f.st != "down": continue
		var a := absf(angle_difference(face, atan2(c.x - p.x, c.z - p.z))); var q := l + a * 2.0; if q < bd: bd = q; b = f
	return b
func heart_of(f: Node3D) -> Vector3: return f.aim() if f is Brother else f.global_position + Vector3(0, f.high * .5, 0)
func sky_strike(n: int) -> void:
	if wind < .04 and n > 1: go("air"); return
	wind -= .035; swings += 1; sw = 6 + n; swt = 0.0; hits.clear(); swbuf = 0.0; held_t = 0.0; lunge = 0.0; go("attack"); flew = true; fightt = 5.0; charge = 0.0; body.glow = Color.BLACK; var q: Array = COMBO[sw]; body.play(q[0], .06, q[2] / (1.0 + (ARMS[arm][1] - 1.0) * .6), q[1]); target = sky_foe(17.0) if arm != "tide" else tide.pick(); if leapw != "": leapw = ""; leapq = 0.0
	Snd.play("sfx_swing_%d" % n, -3, randf_range(.95, 1.12)); if randf() < .6: Snd.play("vo_attack_%d" % (1 + randi() % 4), -6)
var held_t := 0.0; var lunge := 0.0
func sky_attack(dt: float, w: Vector3) -> void:
	var q: Array = COMBO[sw]; var A: Array = ARMS[arm]; swt += dt / (1.0 + (A[1] - 1.0) * .6); var p := global_position + Vector3(0, .95, 0); var f := Vector3(sin(face), 0, cos(face)); var on = target != null and is_instance_valid(target) and target.alive(); var d := (heart_of(target) - p) if on else Vector3.ZERO
	if on: face = lerp_angle(face, atan2(d.x, d.z), 1 - exp(-dt * 18)); f = d.normalized()
	var apart = on and d.length() > (A[0] * .6 if arm != "tide" else 90.0) + target.rad * .5; if apart and lunge < .62 and swt >= q[3] - .03: swt = q[3] - .03; lunge += dt # the blow waits until he is there
	if apart and swt < q[3] + .10: velocity = velocity.lerp(f * clampf(d.length() * 8.0, 9.0, 34.0), 1 - exp(-dt * 15)) # he flies at him
	else: var v := (target.velocity if on and "velocity" in target else w * 7.0 + Vector3(sin(face), 0, cos(face)) * 3.0) as Vector3; v.y = clampf(v.y, -2.0, 3.0) if on else -7.0; velocity = velocity.lerp(v, 1 - exp(-dt * 5.0))
	move_and_slide(); if is_on_floor(): fallv = -6.0; airt = .2; land(); return
	if arm == "tide" and swt < q[4]: velocity = velocity.lerp(Vector3(-f.x, .6, -f.z) * 2.6, 1 - exp(-dt * 10.0)) # the throw holds him up
	if swt > q[3] and swt < q[4] and arm != "tide":
		var was := hits.size(); Game.strike(self, p + f * A[0] * (.5 if sw != 9 else .1), A[0] * (.85 if sw != 9 else 1.25), q[6] * A[2] * (2.0 if boost > 0 else 1.0), hits, sw == 9 or boost > 0)
		if on and hits.has(target) and hits.size() > was: velocity = -f * 2.0 + Vector3(0, 4.2, 0); wind = minf(windmax, wind + .05)
	if Keys.hit("attack") and not lock: swbuf = .35; Keys.eat("attack")
	if swt > q[4] and Keys.held("attack"): if gathers(dt): return
	if swt < q[3]: return
	if buf > 0.0 and can("glide") and not lock: open_wings(); return
	if swbuf > 0.0 and swt > q[4]: sky_strike(sw - 5 if sw < 9 else 1); return
	if swt > q[5]: go("air"); hang_t = .16; airt = .14
# ---------------------------------------------------------------- the staff
const COMBO := {1: ["atk1", .22, 1.45, .20, .34, .50, 1.0], 2: ["atk2", .46, 1.7, .16, .34, .54, 1.0], 3: ["atk3", .42, 1.75, .27, .44, .60, 1.2], 4: ["atk4", .34, 1.75, .40, .66, .92, 2.4], 5: ["spin", .34, 1.7, .22, .52, .70, 2.2], 6: ["jumpatk", .9, 1.7, .12, .5, .7, 1.8], 7: ["atk1", .22, 1.75, .13, .32, .42, 1.2], 8: ["atk2", .46, 1.95, .13, .32, .44, 1.2], 9: ["spin", .34, 1.9, .16, .48, .62, 2.0]}  # clip, from, speed, strike on, strike off, over, harm
const ARMS := {"staff": [2.0, 1.0, 1.0], "blade": [1.9, .85, 1.1], "axe": [1.9, 1.15, 1.6], "spear": [2.7, 1.0, 1.15], "hammer": [2.1, 1.35, 2.1], "tide": [2.5, .95, 1.3]}
var tide: Tide
func want_strike(dt: float) -> void:
	if gathers(dt): return
	if Keys.hit("attack") and st == "ground": Keys.eat("attack"); strike(1)
## strike held down: he gathers himself; let go, and the great blow falls
var great: Special; var locks: Locks
func gathers(dt: float) -> bool:
	var on := Keys.held("attack") and Keys.mode != "none" and not lock; charge = charge + dt if on else 0.0
	if great.gather(dt, on): Game.story.blow(5); go("attack"); sw = 20; swt = 0.0; hits.clear(); swbuf = 0.0; great.begin(aloft()); if great.air: flew = true
	return sw == 20 and st == "attack"
func strike(n: int) -> void:
	Game.story.blow(n); swings += 1; sw = n; swt = 0; hits.clear(); swbuf = 0; go("attack"); fightt = 5.0; charge = 0; body.glow = Color.BLACK; var q: Array = COMBO[n]; body.play(q[0], .07, q[2] / ARMS[arm][1], q[1]); var w := wish(); target = Game.nearest_foe(global_position, 6.5, atan2(w.x, w.z) if w.length() > .2 else face)
	if arm == "tide" and target == null: target = tide.pick()
	if target: var d := target.global_position - global_position; face = atan2(d.x, d.z)
	elif w.length() > .2: face = atan2(w.x, w.z)
	Snd.play("sfx_swing_%d" % (1 + (n - 1) % 3), -4, randf_range(.92, 1.08)); if randf() < .5 or n >= 4: Snd.play("vo_attack_%d" % (1 + randi() % 4), -6)
func attack(dt: float, w: Vector3) -> void:
	if sw == 20: # the great blow of his weapon
		if not great.step(dt): sw = 1; go("ground" if is_on_floor() else "air"); flew = flew or aloft(); hang_t = .12 if aloft() else 0.0; airt = .2
		return
	if sw > 6: sky_attack(dt, w); return
	var q: Array = COMBO[sw]; var A: Array = ARMS[arm]; swt += dt / A[1]; var f := Vector3(sin(face), 0, cos(face)); var push := (4.6 if sw != 4 else 6.5) * (1.0 - smoothstep(.05, q[4], swt)) if sw != 5 else 1.0; if target and is_instance_valid(target) and global_position.distance_to(target.global_position) < 1.5: push = 0
	if arm == "tide": push *= .35 # he throws from where he stands
	velocity.x = f.x * push; velocity.z = f.z * push; velocity.y -= GRAV * dt * (1.6 if sw == 6 else 1.0); move_and_slide(); if swt > q[3] and swt < q[4] and (arm != "tide" or sw == 6 or target and is_instance_valid(target) and global_position.distance_to(target.global_position) < 3.0): Game.strike(self, global_position + Vector3(0, .95, 0) + (f * A[0] * .52 if sw != 5 else Vector3.ZERO), A[0] * (.72 if sw != 5 else 1.15), q[6] * A[2] * (2.0 if boost > 0 else 1.0), hits, sw >= 4 or boost > 0)
	if Keys.hit("attack") and not lock: swbuf = .35; Keys.eat("attack")
	if sw < 5 and Keys.held("attack") and swt > q[4]: if gathers(dt): return
	if sw == 6:
		airfall = minf(airfall, velocity.y)
		if is_on_floor() and swt > .1: slam_down(); return
		if swt > 2.0: go("air")
		return
	if bufroll > 0 and swt > q[3]: start_roll(w); return
	if swbuf > 0 and swt > q[4] and sw < (4 if arm != "tide" else 3): strike(sw + 1); return
	if swt > q[5]: go("ground" if is_on_floor() else "air"); if swbuf > 0 and sw == (4 if arm != "tide" else 3): strike(1)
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
	if (st == "roll" and swt < .34 or st == "glide" and brl > 0.0 and brl < .8) and not soft and not gone and not lock: perfect(from); return false
	if inv > 0 or gone or lock: return false
	hp = maxf(0, hp - n); inv = 1.0; body.flash = 1.0; Snd.play("vo_hurt_%d" % (1 + randi() % 2), -3); Game.shake(.35); Game.rumble(.6, .2); if carry: Game.drop(self)
	if hp <= 0:
		if mount or boat: Game.dismount()
		gone = true; go("dead"); body.play("dead", .15, 1.2); Game.fallen(); return true
	if soft: return true
	var d := global_position - from; d.y = 0; velocity = d.normalized() * 6.5 + Vector3(0, 4.0, 0); face = atan2(-d.x, -d.z); if st != "swim" and not mount and not boat: go("hurt"); swt = 0; body.play("hit", .06, 1.9, .25)
	return true
func hurt(dt: float) -> void:
	swt += dt; velocity.y -= GRAV * dt; velocity.x *= 1 - dt * 3; velocity.z *= 1 - dt * 3; move_and_slide()
	if swt > .42 and is_on_floor(): go("ground"); fightt = 5
	elif swt > .55 and aloft(): go("air"); flew = true; airt = .1 # struck out of the sky he can catch himself again
# ---------------------------------------------------------------- carried by others
func ride(dt: float, w: Vector3) -> void:
	velocity = Vector3.ZERO; mount.drive(dt, w); water_from_here(); global_position = mount.seat(); face = mount.face; body.play("sit", .2); if (bufroll > 0 or Keys.hit("use")) and not lock and mount.may_leave(): Keys.eat("use"); bufroll = 0; var m := mount; mount = null; m.freed(); go("air"); velocity = Vector3(cos(face), 0, -sin(face)) * 2.4 + Vector3(0, 5, 0)
## the Tidelance may be used from the saddle and from the boat
func water_from_here() -> void:
	if arm != "tide" or not tide.has() or lock: saddle = 0.0; return
	if Keys.hit("attack"): Keys.eat("attack"); fightt = 4.0; tide.cast()
	if Keys.held("attack") and Keys.mode != "none": # held long enough and let go: the great serpent, also from up here
		var was := saddle; saddle += get_physics_process_delta_time(); if was < Special.READY and saddle >= Special.READY and tide.great >= 1.0: Snd.play("spc_ready", 1); Game.rumble(.35, .09)
	else:
		if saddle >= Special.READY and tide.great >= 1.0: fightt = 4.0; Snd.play("spc_tide_go", 2); tide.surge(Vector3(sin(face), 0, cos(face)))
		saddle = 0.0
var saddle := 0.0
func sail(dt: float) -> void:
	st = "ground"; drown = 1.0; water_from_here()
	boat.steer(dt, Keys.move() if not lock else Vector2.ZERO); global_position = boat.seat(); face = boat.face; velocity = Vector3.ZERO; body.play("combatidle" if false else "idle", .3); if (buf > 0 or Keys.hit("use")) and not lock: Keys.eat("use"); buf = 0; var b := boat; boat = null; b.left(); go("air"); var od := Vector3(sin(cam.yaw + PI), 0, cos(cam.yaw + PI)); var bs := Vector3(cos(b.face), 0, -sin(b.face)); od = (od + bs * (1.3 if od.dot(bs) >= 0.0 else -1.3)).normalized(); velocity = Vector3(0, 6.5, 0) + od * 5.2; off_ = .8 # over the side, not back onto the planks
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
	if great.t >= 0.0 and (st != "attack" or sw != 20): great.finish() # struck down in the middle of it
	Hushwing.watch(dt)
	if blow != Vector3.ZERO and st in ["ground", "air", "glide", "roll", "attack"]: move_and_collide(blow * dt)
	perf = maxf(0, perf - dt); boost = maxf(0, boost - dt)
	if sw == 20 and st == "attack" and body.held: var B := body.blade(); Game.fx.swing(B[0], B[1], great.t > .02 and great.t < {"staff": 1.02, "axe": .56, "blade": .28, "spear": .2, "hammer": .78, "tide": .6}[arm], Special.HUE[arm])
	elif st == "attack" and body.held and band.d > .8: var B := body.blade(); var q: Array = COMBO[sw]; Game.fx.swing(B[0], B[1], swt > q[3] - .16 and swt < q[4] + .04, Game.HUE.get(arm, Color.WHITE))
	else: Game.fx.swing(Vector3.ZERO, Vector3.ZERO, false, Color.WHITE)
	if not Game.inside and not bed and global_position.y < World.h(global_position.x, global_position.z) - 1.3: global_position.y = World.h(global_position.x, global_position.z) + .25; velocity = Vector3.ZERO; go("air"); reset_physics_interpolation()   # never lost under the land
	wind = clampf(wind, 0, windmax); if liftt > 0 and not carry: liftt -= dt
	if st != "swim" and drown < 1: drown = minf(1, drown + dt)
	if spin_t > 0: spin_t -= dt
	cape.spread = 0.0; cape.calm = 1.0 if st == "swim" else 0.0
	body.rotation = Vector3(0, face + great.whirl, 0); var tx := 0.0; var tz := 0.0; var by := 0.0
	if st == "ground": var acc := angle_difference(lastface, face) / maxf(dt, .001); lean = lerpf(lean, clampf(-acc * .035 * spd / 7.0, -.34, .34), 1 - exp(-dt * 7)); tz = lean; tx = smoothstep(6, 11, spd) * .06
	elif st == "chute": tx = -1.02 - asin(clampf(-chute.way(chs).y, 0.0, .95)) * .62 if is_instance_valid(chute) else 0.0; tz = clampf(-chxv * .035, -.4, .4) + chroll; lean = 0.0; by = .22
	elif st == "climb": tx = -asin(clampf(-wall.y, -.8, .8)) * -1.0; lean = 0
	elif st == "swim": var under := dep_now() > 1.75; var a := velocity.length(); tx = clampf(-velocity.y * .22, -1.1, 1.1) if under and a > .6 else 0.0; by = .55 if body.cur == "swim" else -.12; lean = 0
	else: lean *= 1 - dt * 6
	airborne(dt)
	if spin_t > 0: tx += (1.0 - spin_t / .46) * TAU
	var wf := falling(dt); if wf > .001: tx = lerp_angle(tx, skyp + tossa, wf); tz = lerpf(tz, skyr, wf); by = lerpf(by, 0.0, wf)
	if tumble != 0.0: tx = tumble + tx * (1.0 - leapq); by = 0.0
	
	heel = heel.lerp(gale if st in ["ground", "hurt"] else Vector3.ZERO, 1.0 - exp(-dt * 5.0)); if heel.length() > .01: var hl := body.global_basis.inverse() * heel; tx -= hl.z * .42; tz += hl.x * .42 # he leans against what drags at him
	on_ice(dt); if flail > .02: tz += sin(t * 9.3) * .20 * flail + sin(t * 15.1) * .07 * flail; tx += sin(t * 7.1 + 1.0) * .15 * flail
	poser.flail = flail if st == "ground" and fell <= 0.0 else .8 if st == "chute" and not Keys.held("roll") else 0.0; poser.tuck = lerpf(poser.tuck, .9 if st == "chute" and Keys.held("roll") else 0.0, 1.0 - exp(-dt * 9.0)) if st == "chute" else poser.tuck; gale = Vector3.ZERO; var goal := Quaternion.from_euler(Vector3(tx, 0, tz)); body.model.position = body.model.position.lerp(Vector3(0, by, 0), 1 - exp(-dt * 8))
	if wf > .001 and spin_t <= 0 and tumble == 0.0: goal = Quaternion(Vector3.UP, 0.0) * Quaternion(Vector3.RIGHT, tx) * Quaternion(Vector3.UP, -tz) # he turns about the middle of his body, not about his feet
	if spin_t > 0 or tumble != 0.0 or wf > .001 and st != "glide" and poser.wing < .06: body.model.quaternion = goal; body.model.position = Vector3(0, .8, 0) - goal * Vector3(0, .8, 0)
	elif st != "glide": body.model.quaternion = body.model.quaternion.slerp(goal, 1 - exp(-dt * 11))
	var flying := st == "glide"; poser.wing_to = 1.0 if flying else 0.0; poser.dive = clampf(-path * 1.1, 0.0, 1.0) if flying else 0.0; poser.fold = fold if flying else 0.0; poser.tilt = bank if flying else 0.0
	if flying or poser.wing > .02: # he lies on the air: nose where he flies, leaning into the turn
		var wg := smoothstep(0.0, 1.0, poser.wing); var lie := Quaternion(Vector3(0, 0, 1), bank * .95) * Quaternion(Vector3.RIGHT, 1.32 - path * (.86 + .06 * fold)); if poser.wing < .06: flyq = body.model.quaternion
		flyq = flyq.slerp(Quaternion.IDENTITY.slerp(lie, wg), 1 - exp(-dt * 14)); body.model.quaternion = Quaternion(Vector3(0, 0, 1), brs * brn * TAU * smoothstep(.0, 1.0, brl)) * flyq if brl > 0.0 and flying else flyq; body.model.position = Vector3(0, .85, 0) - body.model.quaternion * Vector3(0, .85, 0)
	pop = pop.lerp(Vector3.ZERO, 1 - exp(-dt * 12)); if st == "climb": body.model.position = body.global_basis.orthonormalized().inverse() * pop
	lastface = face; show_arm(); shoe(); if throwt >= 0: throwt -= dt; if throwt < .16 and carry: Game.hurl(self)
	if liftt > 0 and carry: liftt -= dt
	if st == "ground" and spd > .6 and is_on_floor(): stepd += spd * dt; var L := .78 if spd < 3.3 else 1.45 if spd < 7.6 else 1.95; if stepd > L: stepd = 0; foot()
	var gy := World.h(global_position.x, global_position.z); if global_position.y < gy - 2.5 and not Game.inside and st not in ["climb", "swim"] and mantle < 0.0 and ray(global_position + Vector3(0, .5, 0), Vector3(global_position.x, gy + 1.0, global_position.z), 1).is_empty(): global_position.y = gy + .5; velocity = Vector3.ZERO
func foot() -> void:
	ground_kind = World.under(global_position.x, global_position.z); if ground_kind < 5 and Game.main.road.on(global_position): ground_kind = 5
	var d := dep_now(); if d > .1: Snd.play("sfx_splash", -22 + d * 6, randf_range(1.2, 1.6)); Game.fx.splash(Vector3(global_position.x, global_position.y + d, global_position.z), .25); return
	var wood: bool = global_position.y - World.h(global_position.x, global_position.z) > .4; var n := "wood_%d" % (1 + randi() % 2) if wood else "stone_%d" % (1 + randi() % 3) if ground_kind == 5 else "grass_%d" % (1 + randi() % 4); if Game.flag("boots") and not wood and ground_kind in [3, 6]: Snd.play("sfx_step_spike", -13 + spd * .6, randf_range(.9, 1.15)); Game.fx.put(5, global_position, Vector3(randf_range(-1, 1), 1.6, randf_range(-1, 1)), .03, .02, .4, Color(.86, .95, 1), 9)
	if icy: return
	Snd.play("sfx_step_" + n, -15 + spd * .5, randf_range(.9, 1.12) * (.8 if ground_kind == 3 else 1.0)); if spd > 7 or ground_kind in [3, 4] and spd > 4: Game.fx.dust(global_position, 2)
var lastface := 0.0

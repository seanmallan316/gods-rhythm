class_name Brother extends Node3D
## The Umbralith, evil brother of the Moralith. He sits on the highest tower of the Silent Kingdom and falls on whoever comes flying. No blade bites his hide; but at the root of his throat one scale is missing,
## and when he draws his breath the place glows. A stone from the sling in that moment, and he chokes, and falls out of the sky; then he can be reached. To Game he looks like a foe (kind, alive, hurt ...).
const O := Vector3(2330, 0, -1880); const HP := 100.0; const PART := [26.0, 26.0, 25.0, 30.0]; const SEE := 1500.0
var kind := "umbral"; var body = null; var hp := HP; var mx := HP; var st := "perch"; var t := 0.0; var face := 0.0; var high := 5.0; var rad := 2.5; var camp := "umbral"; var boss := true; var boss_name := "The Umbralith"; var on := false; var stun := 0.0; var hold := 0.0; var free := false
var u: Umbral; var perch := Vector3.ZERO; var vel := Vector3.ZERO; var pos := Vector3.ZERO; var round_ := 0; var step := 0; var need := 1; var left := 0.0; var line := Vector3.ZERO; var struck := false; var aimv := Vector3.FORWARD; var burn := 0.0; var jolts := 0; var side := 1.0; var ground := 112.0; var wingt := 0.0; var glance := 0; var hitn := 0; var wait := 2.0; var busy := false; var said := {}; var out := 0.0; var dropt := 0.0; var bodyc: AnimatableBody3D; var fires := []
func F(k: String) -> bool: return Game.flag(k)
func _ready() -> void:
	var g := World.h(2330, -1938); perch = Vector3(2330, g + Game.main.places.towertop, -1937); ground = World.h(2330, -1850); pos = perch; face = 0.0
func alive() -> bool: return not free and on and hp > 0.0
func near_enough() -> bool: return Game.hero.global_position.distance_to(pos) < SEE
func here(on_: bool) -> void:
	if on_ and u == null: u = Umbral.new(); add_child(u); u.top_level = true; u.physics_interpolation_mode = Node.PHYSICS_INTERPOLATION_MODE_OFF; u.fold = 1.0; u.face = 0.0; u.hang = 1.0
	elif not on_ and u: u.queue_free(); u = null
## where a stone from the sling should go, and where a blade can reach him
func aim() -> Vector3: return u.throat_at() if u else pos
func heart(p: Vector3) -> Vector3:
	var b := u.throat_at(); for q in [u.head_at(), u.at("neck2"), u.at("neck3")]: if q.distance_to(p) < b.distance_to(p): b = q
	return b
func mark() -> bool: return alive() and u != null and st in ["circle", "swoop", "draw", "fire", "stand", "gdraw", "gfire", "swipe", "sweep"] and aim().distance_to(Game.hero.global_position) < 75.0
func speak(k: String, x := 0.0) -> void:
	if said.has(k): return
	said[k] = 1; await get_tree().create_timer(x, false).timeout; if Game.story.busy or not is_inside_tree(): return
	var d := Snd.say("the_umbralith_" + k); Game.hud.speak("The Umbralith", Game.story.lines["the_umbralith_" + k][1]); await get_tree().create_timer(d + .5, false).timeout; if not Game.story.busy and is_inside_tree(): Game.hud.speak("", "")
## a stone has struck. At the glowing throat it chokes him; anywhere else it rattles off
func stone(p: Vector3) -> bool:
	if not alive(): return false
	if st in ["draw", "gdraw"] and p.distance_to(u.throat_at()) < 4.0:
		hitn += 1; u.flash = 1.0; Snd.at("sfx_hit_1", p, 6, .7); Game.fx.hit(p, Color(1, .7, .3), 2.2); Game.fx.sparks(p, 30, Color(1, .7, .25), 2.0); Game.shake(.3); Game.stop(.06)
		if hitn >= need: choke()
		else: Game.hud.toast("Again! Once more into the glow!", 1.5); Game.hero.sparkcd = minf(Game.hero.sparkcd, .2); t = maxf(0.0, t - .8)
		return true
	glance += 1; Snd.at("sfx_shield_1", p, 0, .7); Game.fx.sparks(p, 8, Color(.8, .8, .9)); if glance in [2, 8]: Game.hud.toast("The stone rattles off his scales. Wait until he draws his breath and his throat begins to glow!", 5)
	return true
func hurt(n: float, _from: Vector3, heavy: bool) -> bool:
	if not alive(): return false
	if st in ["draw", "gdraw"] and aim().distance_to(Game.hero.global_position + Vector3(0, 1, 0)) < 5.0: u.flash = 1.0; Game.fx.hit(aim(), Color(1, .7, .3), 2.6); Snd.at("husk_hurt", u.head_at(), 5, .42); Game.stop(.1); choke(); return true # he who dares to fly up to him and strikes into the glow
	if st != "down": Snd.at("sfx_shield_1", Game.hero.global_position + Vector3(0, 2, 0), 1, .6); Game.fx.sparks(Game.hero.global_position + Vector3(0, 1.8, 0), 10, Color(.8, .8, .9)); glance += 1; if glance in [3, 9]: Game.hud.toast("No blade bites this hide. His throat! Use the sling when it glows.", 5)
	if st != "down": return false
	var k := minf(minf(n * 1.8, 11.0), left); left -= k; hp -= k; u.flash = 1.0; Snd.at("husk_hurt", u.head_at(), 4, .42); Game.shake(.25 if not heavy else .4); Game.fx.sparks(heart(Game.hero.global_position + Vector3(0, 1.2, 0)), 16, Color(1, .6, .2), 1.4)
	if hp <= .5: beaten()
	elif left <= .01: up_again()
	return true
func solid(on_: bool) -> void:
	if bodyc == null: bodyc = AnimatableBody3D.new(); bodyc.collision_layer = 16; bodyc.collision_mask = 0; bodyc.sync_to_physics = false; bodyc.top_level = true; var c := CollisionShape3D.new(); var b := BoxShape3D.new(); b.size = Vector3(4.6, 6.0, 9.6); c.shape = b; c.position = Vector3(0, 3.0, -1.2); c.name = "c"; bodyc.add_child(c); add_child(bodyc)
	(bodyc.get_node("c") as CollisionShape3D).disabled = not on_; if on_: bodyc.global_transform = Transform3D(Basis(Vector3.UP, face), pos)
func become(s: String) -> void: st = s; t = 0.0; struck = false
func wing(v := 0.0) -> void: Snd.at("sfx_dragon_wing", pos, v, randf_range(.9, 1.1))
func target() -> Vector3: return Game.hero.global_position
func airborne() -> bool: var h: Player = Game.hero; return h.mount != null and h.mount.wing and h.mount.flying() or h.st == "glide"
func floor_(p: Vector3) -> float: return maxf(Game.main.life.ground(p.x, p.z) if p.distance_to(target()) < 150.0 else World.h(p.x, p.z), 0.0)
func _physics_process(dt: float) -> void:
	if Game.mode != "play" or Game.main.finale == null: return
	var h: Player = Game.hero; var done := F("brother"); here(not done and near_enough() and not Game.inside or done and free and u != null and busy)
	if u == null: on = false; return
	t += dt; u.ember_to = .6; u.spoke = true; u.jaw_to = 0.0; u.throat_to = 0.0; u.rate = .8; u.curl = lerpf(u.curl, 0.0, dt * 3); u.whip = lerpf(u.whip, 0.0, dt * 3); u.hang = move_toward(u.hang, 1.0 if st == "perch" else 0.0, dt)
	if st == "perch": perched(dt, h)
	elif not busy: call(st, dt, h)
	flames(dt, h)
	if busy and st not in ["perch", "leave", "beaten"]: pass
	if u == null: return
	u.face = face; u.global_position = pos; u.pose(dt); var gp := pos; if st == "down": gp = u.throat_at(); gp.y = floor_(gp)
	global_position = gp; solid(st in ["down", "stand", "swipe", "sweep", "gdraw", "gfire"])
## he sits there and looks; whoever comes near is greeted
var rising := -1.0
func perched(dt: float, h: Player) -> void:
	if busy: # he wakes: the wings open, he rears up, and lets himself be lifted off
		u.look_to = Vector2(0, .2); if rising >= 0.0: rising += dt; var k := maxf(0.0, rising - .35); pos = perch + Vector3(sin(face), 0, cos(face)) * k * k * 3.0 + Vector3(0, k * k * 2.6, 0); u.rate = 1.3
		return
	pos = perch; var d := h.global_position - pos; var l := Vector2(d.x, d.z).length(); u.fold_to = 1.0; u.fly_to = 0.0; u.drop_to = .45; u.bow_to = 0.0; u.look_to = Vector2(clampf(angle_difference(face, atan2(d.x, d.z)), -1.25, 1.25), clampf(-atan2(d.y, maxf(l, 1.0)) * .8 - .1, -.3, .75)) if l < 700.0 else Vector2(sin(t * .21) * .6, .25); face = lerp_angle(face, clampf(atan2(d.x, d.z), -.5, .5) if absf(atan2(d.x, d.z)) < 1.6 else 0.0, dt * .3)
	if fmod(t, 9.0) < 1.6: u.jaw_to = .25; if randf() < dt * 30: Game.fx.put(0, u.muzzle(), u.ahead() * 2.0 + Vector3(0, .8, 0), .5, 3.0, 2.5, Color(.25, .22, .24, .5), -.3, 0, .8)
	if F("passed") and Game.stage >= 13 and not busy and Film.can(false) and (airborne() and l < 430.0 or Vector2(h.global_position.x - O.x, h.global_position.z - O.z - 30.0).length() < 74.0 or l < 330.0 and airborne()): wake(h)
func wake(h: Player) -> void:
	busy = true; rising = -1.0; Game.put("met_umbral"); var air := airborne(); var fr := (h.global_position - perch); fr.y = 0; fr = fr.normalized(); var s := fr.cross(Vector3.UP); face = atan2(fr.x, fr.z); u.face = face; Snd.play("scene_boss", 2); h.face = atan2(-fr.x, -fr.z)
	var top := perch + Vector3(0, 11.0, 0); Game.sky.storm_to = .30; Game.sky.forced = true
	Film.roll(8.6, func(a: float) -> Array:
		if a < 2.6: var w := smoothstep(0.0, 2.6, a); return [perch + fr * (74.0 - 12.0 * w) + s * 26.0 + Vector3(0, -26.0 + 18.0 * w, 0), top, 40.0]
		if a < 5.8: var w := smoothstep(2.6, 5.8, a); return [perch + fr * (31.0 - 5.0 * w) - s * (10.0 - 6.0 * w) + Vector3(0, 9.0 + 3.0 * w, 0), perch + fr * 5.0 + s * 4.6 + Vector3(0, 13.4, 0), 36.0]
		var w := smoothstep(5.8, 8.6, a); return [perch + fr * 56.0 + s * 14.0 + Vector3(0, 4.0, 0), pos + Vector3(0, 9.0 + 3.0 * w, 0), 56.0],
		[[.4, func(): Snd.say("the_umbralith_1" if air else "the_umbralith_2"); Game.hud.speak("The Umbralith", Game.story.lines["the_umbralith_1" if air else "the_umbralith_2"][1]); said["1"] = 1; said["2"] = 1], [2.7, func(): Film.title("The Umbralith", "Brother of the Moralith. Once he sang")], [5.6, func(): Game.hud.speak("", ""); Snd.hush(); u.fold_to = 0.0; u.drop_to = 0.0; u.jaw_to = 1.0; u.rear_to = .7; Snd.play("sfx_dragon_roar", 4); Film.kick(1.4); Game.rumble(1.0, 1.0)], [6.9, func(): u.rear_to = 0.0; u.fly_to = 1.0; u.fold_to = 0.0; u.hang = 0.0; rising = 0.0; wing(6)]],
		func(): Game.hud.speak("", ""); start())
func start() -> void:
	busy = false; on = true; hp = HP * Game.worn(kind); round_ = 0; step = 0; jolts = 0; u.rear_to = 0.0; u.fly_to = 1.0; u.fold_to = 0.0; if not Game.foes.has(self): Game.foes.append(self)
	var h: Player = Game.hero; var far := pos - h.global_position; if airborne() and far.length() > 105.0: far.y = 0; pos = h.global_position + far.normalized() * 92.0 + Vector3(0, 17, 0); face = atan2(-far.x, -far.z) # while the film ran he has come near
	vel = Vector3(sin(face), .2, cos(face)) * 14.0; wait = 3.0; become("circle"); Game.hint("umbral1", "He circles, he dives, and then he draws breath. When his throat glows, use the sling: {spark}!", 8)
## steers through the air like something very heavy
func go_to(w: Vector3, sp: float, dt: float, agile := 1.0) -> void:
	var d := w - pos; var want := d.limit_length(1.0) * sp if d.length() > 1.0 else d * sp; vel = vel.lerp(want, 1.0 - exp(-dt * 1.35 * agile)); pos += vel * dt; var g := floor_(pos) + 4.6; if pos.y < g: pos.y = lerpf(pos.y, g, 1.0 - exp(-dt * 6.0)); vel.y = maxf(vel.y, 0.0)
	var hv := Vector2(vel.x, vel.z).length(); var yaw := atan2(vel.x, vel.z) if hv > 3.0 else face; var dy := angle_difference(face, yaw); face += clampf(dy, -dt * 1.9 * agile, dt * 1.9 * agile); u.bank = lerpf(u.bank, clampf(-dy * .9, -.8, .8), 1.0 - exp(-dt * 2.5)); u.tilt = lerpf(u.tilt, clampf(-vel.y * .03, -.6, .7), 1.0 - exp(-dt * 2.5)); beat_(dt, clampf(.55 + vel.y * .05, .15, 1.2))
func beat_(dt: float, r: float) -> void: u.rate = lerpf(u.rate, r, dt * 4); wingt -= dt * lerpf(.35, 1.0, r); if wingt < 0.0: wingt = 1.15; wing(-2 if pos.distance_to(target()) < 50 else -8); var g := floor_(pos); if pos.y - g < 16.0: for i in 10: var a := randf() * TAU; Game.fx.put(0, Vector3(pos.x + cos(a) * 4, g + .4, pos.z + sin(a) * 4), Vector3(cos(a) * 9, .6, sin(a) * 9), .6, 2.4, .8, Color(.55, .52, .55, .35), 0, 0, 1.4)
func circle(dt: float, h: Player) -> void:
	u.fly_to = 1.0; u.fold_to = 0.0; var c := target(); var a := atan2(pos.x - c.x, pos.z - c.z) + side * .75; var up := 8.0 if airborne() else 20.0; go_to(c + Vector3(sin(a) * 42.0, up + sin(t) * 2.0, cos(a) * 42.0), 21.0 + round_ * 1.5, dt, 1.2); var d := c - pos; u.look_to = Vector2(clampf(angle_difference(face, atan2(d.x, d.z)), -1.2, 1.2), .25)
	if h.gone: reset(); return
	if Vector2(c.x - O.x, c.z - O.z).length() > 720.0:
		out += dt; if out > 6.0: reset(); Game.hud.toast("The Umbralith goes back to his tower. He can wait.", 5); return
	else: out = 0.0
	if t > wait and not Game.story.busy: step += 1; side = -side if randf() < .5 else side; become("draw0" if step % (3 if round_ > 0 else 2) == 0 else "swoop0")
## he takes aim; then straight through where Asa is
func swoop0(dt: float, _h: Player) -> void:
	var c := target(); var d := pos - c; d.y = 0; go_to(c + d.normalized() * 44.0 + Vector3(0, 15.0 if not airborne() else 9.0, 0), 26.0, dt, 1.6); face = lerp_angle(face, atan2(-d.x, -d.z), dt * 2.4); u.jaw_to = .9 if t > .9 else 0.0; u.look_to = Vector2(0, .3); if t > .9 and not struck: struck = true; Snd.at("sfx_dragon_roar", pos, 5, 1.25); u.ember_to = 1.5; if round_ == 0 and step < 3: Game.hud.toast("He dives! Roll away in the last moment ({roll})" if not airborne() else "He dives! Turn away, or drop under him!", 3)
	if t > 1.7: become("swoop"); line = (c + h_lead() + Vector3(0, .9, 0) - pos).normalized(); vel = line * 30.0
func h_lead() -> Vector3: var h: Player = Game.hero; var v: Vector3 = h.mount.vel if h.mount and "vel" in h.mount and not h.mount.wing else Vector3(sin(h.mount.face), 0, cos(h.mount.face)) * h.mount.v if h.mount else h.velocity; return v * .55
func swoop(dt: float, h: Player) -> void:
	u.curl = lerpf(u.curl, 1.0, dt * 8); u.jaw_to = .5; u.ember_to = 1.3; var sp := 33.0 + round_ * 3.0; if t < .35: line = line.slerp((target() + Vector3(0, .9, 0) - pos).normalized(), dt * 1.6).normalized()
	vel = line * sp; var g := floor_(pos) + 5.0; pos += vel * dt; if pos.y < g: pos.y = g; line.y = maxf(line.y, 0.0); line = line.normalized()
	face = lerp_angle(face, atan2(line.x, line.z), dt * 9); u.tilt = lerpf(u.tilt, clampf(-line.y * .9, -.5, .8), dt * 5); u.bank = lerpf(u.bank, 0.0, dt * 4); u.rate = .1; u.beat = lerp_angle(u.beat, .5, dt * 4)
	var c := target() + Vector3(0, .9, 0); var claw := pos + Vector3(sin(face), 0, cos(face)) * 3.0 - Vector3(0, 2.6, 0); if not struck and claw.distance_to(c) < 5.4: struck = true; hit_him(h, 2.0 + .5 * minf(round_, 2)); Snd.at("sfx_dragon_wing", pos, 5)
	if t > 1.9 or (pos - c).dot(line) > 26.0: wait = [2.6, 2.0, 1.5, 1.2][mini(round_, 3)]; if round_ > 0 and step % 3 == 1 and randf() < .5: wait = .4
	if t > 1.9 or (pos - c).dot(line) > 26.0: become("circle"); vel = line * 20.0 + Vector3(0, 9, 0)
func hit_him(h: Player, n: float) -> void:
	var m = h.mount; var was := h.hp; if not h.hit(n, pos): return
	if m and h.mount and m.wing:
		jolts += 1; if jolts >= 2 and h.hp > 0.0: jolts = 0; var mm = h.mount; h.mount = null; mm.freed(); mm.fly_to = 1.0; mm.called = false; h.go("air"); h.velocity = Vector3(vel.x * .3, 7.0, vel.z * .3); h.airt = .3; Game.hud.toast("You are thrown off! Hold {jump} to open the cape!", 4); get_tree().create_timer(3.0, false).timeout.connect(func(): if is_instance_valid(mm) and not mm.rider: mm.global_position = World.on(2300, -1700); mm.home = mm.global_position; mm.goal = mm.home; mm.fly_to = 0.0)
	elif was > h.hp and h.st == "hurt": h.velocity = Vector3(vel.x, 0, vel.z).normalized() * 11.0 + Vector3(0, 6.0, 0)
## he hangs in the air before Asa and draws his breath: this is the moment
func draw0(dt: float, _h: Player) -> void:
	var c := target(); var d := pos - c; d.y = 0; var w := c + d.normalized() * 29.0 + Vector3(0, 6.0 if not airborne() else -2.0, 0); go_to(w, 22.0, dt, 2.0); face = lerp_angle(face, atan2(-d.x, -d.z), dt * 3.5); u.look_to = Vector2(0, .25); if t > .7 and pos.distance_to(w) < 7.0 or t > 3.2: become("draw"); hitn = 0; need = [1, 1, 2, 2][mini(round_, 3)]; Snd.at("sfx_dragon_breath", pos, 6); if round_ == 0: Game.hud.toast("He draws his breath. His throat! Now: {spark}" if not airborne() else "He hangs still and draws his breath! {spark}, or fly at him and strike into the glow: {attack}", 3)
func hover(dt: float, k := 29.0) -> void:
	var c := target(); var d := pos - c; d.y = 0; go_to(c + d.normalized() * k + Vector3(0, 6.0 if not airborne() else -2.0, 0), 13.0 if not airborne() else 3.0, dt, 1.6 if not airborne() else 2.4); face = lerp_angle(face, atan2(-d.x, -d.z), dt * 3.5); u.tilt = lerpf(u.tilt, -.34, dt * 4); u.bank = lerpf(u.bank, 0.0, dt * 4); beat_(dt, 1.05)
func draw(dt: float, _h: Player) -> void:
	hover(dt); u.throat_to = .5 + minf(t, 1.0); u.jaw_to = .55; u.look_to = Vector2(0, -.25); u.ember_to = 1.0 + t * .4; suck(dt); if t > [3.0, 2.6, 2.4, 2.1][mini(round_, 3)]: become("fire"); aimv = (target() - u.muzzle()).normalized(); Snd.at("sfx_dragon_fire", pos, 8)
func suck(dt: float) -> void: var m := u.muzzle(); if randf() < dt * 60: var o = m + u.ahead() * randf_range(3, 7) + Game.fx.rv(2.5); Game.fx.put(7, o, (m - o) * 2.2, .16, .04, .42, Color(1, .6, .25), 0, 0, 0)
func breathe(dt: float, h: Player, turn: float) -> void:
	u.jaw_to = 1.0; u.throat_to = .25; u.ember_to = 1.8; var m := u.muzzle(); var c := target() + Vector3(0, .7, 0); var w := (c - m).normalized(); var a := aimv.angle_to(w); if a > .001: aimv = aimv.slerp(w, minf(1.0, turn * dt / a)).normalized()
	var L := minf(40.0, 12.0 + t * 46.0); var q := PhysicsRayQueryParameters3D.create(m, m + aimv * L, 1 | 2 | 8); var r := get_world_3d().direct_space_state.intersect_ray(q); var far := m.distance_to(r.position) if r else L; var gy := floor_(m + aimv * far)
	for i in int(dt * 170.0) + 1: var v = (aimv + Game.fx.rv(.075)).normalized() * randf_range(26, 36); var life := clampf(far / 31.0, .12, 1.3) * randf_range(.8, 1.1); var k := randf(); Game.fx.put(0, m + aimv * randf() * 1.5, v, randf_range(.3, .6), randf_range(2.0, 3.6), life, Color(1.0, .30 + .5 * k, .08 + .22 * k * k, .75) * (1.5 if k > .5 else 1.1), -1.5, randf_range(-3, 3), .25)
	if r: burn -= dt; if burn < 0.0: burn = .11; fires.append([r.position + Vector3(0, .1, 0), 2.6 + round_ * .4]); Game.fx.put(0, r.position, Vector3(0, 3, 0), 1.0, 4.0, .9, Color(1, .5, .15, .6), -1, 0, .5)
	var to := c - m; var along := to.dot(aimv); if along > 0.0 and along < far + 1.5 and (to - aimv * along).length() < .9 + along * .045: if h.hit(1.2, m, true): Game.shake(.25)
	if randf() < dt * 8: Game.shake(.12)
	return
func fire(dt: float, h: Player) -> void:
	hover(dt, 31.0); u.look_to = Vector2(0, .3); breathe(dt, h, .29 + .035 * round_); if t > 2.4 + .3 * round_: wait = 1.8; become("circle")
## what he has set alight burns on for a little
func flames(dt: float, h: Player) -> void:
	for f in fires.duplicate():
		f[1] -= dt; if f[1] < 0.0: fires.erase(f); continue
		if randf() < dt * 9.0: Game.fx.put(0, f[0] + Game.fx.rv(.5), Vector3(0, 2.4, 0), .5, 1.3, .7, Color(1, .45, .12, .7) * 1.3, -1.5, 0, .5)
		if f[0].distance_to(h.global_position) < 1.1 and h.inv <= 0.0 and not h.lock: h.hit(1.0, f[0], true)
func choke() -> void:
	become("fall"); Snd.at("sfx_dragon_fall", pos, 8); u.throat_to = 0.0; Game.slow(.3, .25); round_ += 1; left = PART[mini(round_ - 1, 3)]; var c := target(); var flat := Vector2(c.x - O.x, c.z - O.z - 30.0); if flat.length() > 46.0: c = Vector3(O.x, 0, O.z + 30.0) + Vector3(flat.x, 0, flat.y).normalized() * 40.0
	var d := pos - c; d.y = 0; line = c + d.normalized() * minf(d.length(), 19.0); line.y = floor_(line); vel = (line - pos) * .7
	for i in 30: Game.fx.put(0, u.throat_at(), Game.fx.rv(6.0), .5, 2.5, 1.0, Color(1, .5, .2, .6), 2, 0, 1)
	if round_ == 1: Game.hud.toast("He falls! Run to him, and strike at his throat!", 4); speak("3", 1.6)
func fall(dt: float, h: Player) -> void:
	u.look_to = Vector2(sin(t * 9) * .4, -.3); u.jaw_to = .7; u.rate = .4; var k := clampf(t / 1.25, 0.0, 1.0); if t < 1.25: pos = pos.lerp(line + Vector3(0, (1.0 - k) * 3.0, 0), 1.0 - exp(-dt * (1.5 + 5.0 * k))); pos.y = minf(pos.y, lerpf(pos.y, line.y, k * k)); u.bank = sin(t * 5) * .5; u.tilt = .3; return
	pos = line; u.bank = 0.0; u.tilt = 0.0; if not struck: struck = true; Game.fx.slam(pos, 8.0); Game.shake(1.2); Game.rumble(1.0, .6); Snd.at("sfx_slam", pos, 8, .7); u.fly_to = 0.0; u.fold_to = .55; u.drop_to = 1.0; u.bow_to = 1.0; for i in 26: var a := randf() * TAU; Game.fx.put(0, pos + Vector3(cos(a) * 3, .5, sin(a) * 3), Vector3(cos(a) * 10, 2, sin(a) * 10), 1.0, 4.5, 1.6, Color(.5, .47, .48, .5), 0, 0, 1.2)
	if t > 1.7: become("down"); dropt = 0.0; var d := h.global_position - pos; face = lerp_angle(face, atan2(d.x, d.z), 1.0)
func down(dt: float, h: Player) -> void:
	u.fly_to = 0.0; u.fold_to = .55; u.drop_to = 1.0; u.bow_to = 1.0; u.throat_to = .9; u.jaw_to = .22 + .1 * sin(t * 6); u.look_to = Vector2(sin(t * 1.7) * .12, 0); u.tilt = 0.0; u.bank = 0.0; pos.y = lerpf(pos.y, floor_(pos), dt * 6); if h.global_position.distance_to(pos) > 34.0 and fmod(t, .5) < dt: Game.fx.put(8, u.throat_at() + Vector3(0, 2, 0), Vector3.ZERO, 7.0, 15.0, .6, Color(1.0, .66, .25, .8)) # from the air he is seen lying there
	if h.global_position.distance_to(u.throat_at()) < 15.0: dropt += dt
	if dropt > [7.0, 6.2, 5.6, 5.2][mini(round_ - 1, 3)] or t > 16.0: up_again()
func up_again() -> void:
	become("rise"); Snd.at("sfx_dragon_roar", pos, 7); u.throat_to = 0.0; for i in 2: Game.main.drop(Game.hero.global_position + Vector3(1.0 - i * 2.0, 2, 0), "heart")
	if round_ == 2: speak("4", 1.4)
func rise(dt: float, h: Player) -> void:
	u.bow_to = 0.0; u.drop_to = 0.0; u.rear_to = 1.0 if t < 1.5 else 0.0; u.fold_to = 0.0; u.jaw_to = 1.0 if t < 1.4 else 0.0; u.look_to = Vector2.ZERO
	if t > .7 and not struck: struck = true; Game.shake(.8); wing(6); var d := h.global_position - pos; d.y = 0; if d.length() < 21.0 and not h.lock and not h.gone: h.velocity = d.normalized() * 15.0 + Vector3(0, 6.5, 0); h.go("air"); h.off_ = .8
	if t <= 1.9: return
	if round_ >= 2 and not airborne(): become("stand"); step = 0; return
	u.fly_to = 1.0; vel = Vector3(0, 14, 0) - Vector3(sin(face), 0, cos(face)) * 6.0; wait = 2.4; become("circle")
# ---------------------------------------------------------------- on the ground
func walk(dt: float, yaw: float, sp: float) -> void: face += clampf(angle_difference(face, yaw), -dt * 1.5, dt * 1.5); u.v = lerpf(u.v, sp, dt * 4); pos += Vector3(sin(face), 0, cos(face)) * u.v * dt; pos.y = lerpf(pos.y, floor_(pos), dt * 8); u.tilt = 0.0; u.bank = 0.0; u.fly_to = 0.0; u.fold_to = .35
func stand(dt: float, h: Player) -> void:
	var d := h.global_position - pos; var l := Vector2(d.x, d.z).length(); var yaw := atan2(d.x, d.z); walk(dt, yaw, 6.5 if l > 17.0 else 0.0); u.look_to = Vector2(clampf(angle_difference(face, yaw), -1.1, 1.1), .25); if h.gone: reset(); return
	if airborne() or l > 46.0 or step > 8: u.v = 0.0; u.fly_to = 1.0; vel = Vector3(0, 14, 0); wait = 2.0; become("circle"); return
	if t > 1.0 and (l < 21.0 or t > 3.0): 
		u.v = 0.0; step += 1
		if step % 3 == 0: become("gdraw"); hitn = 0; need = 1 if round_ < 3 else 2; Snd.at("sfx_dragon_breath", pos, 6)
		elif l < 12.0 and absf(angle_difference(face, yaw)) > .7 or step % 3 == 2: become("sweep")
		else: become("swipe")
## the head darts down at him
func swipe(dt: float, h: Player) -> void:
	var d := h.global_position - pos; var yaw := atan2(d.x, d.z); u.v = 0.0
	if t < .85:
		face += clampf(angle_difference(face, yaw), -dt * 1.6, dt * 1.6); u.rear_to = .35; u.look_to = Vector2(0, -.5); u.jaw_to = .9; u.ember_to = 1.6; if t < .1 and not struck: Snd.at("sfx_dragon_roar", pos, 0, 1.5)
	elif t < 1.35:
		u.rear_to = 0.0; u.bow = lerpf(u.bow, .95, dt * 16); u.bow_to = .95; u.drop_to = .7; u.drop = lerpf(u.drop, .7, dt * 12); u.jaw_to = 1.0 if t < 1.1 else 0.0; pos += Vector3(sin(face), 0, cos(face)) * dt * 13.0; if not struck and t > .97 and u.head_at().distance_to(h.global_position + Vector3(0, 1, 0)) < 4.6: struck = true; if h.hit(3, pos): Game.shake(.5)
	else: u.bow_to = 0.0; u.drop_to = 0.0; if t > 2.2: become("stand")
## the tail goes round along the ground: jump
func sweep(dt: float, h: Player) -> void:
	u.v = 0.0
	if t < .8:
		u.whip = lerpf(u.whip, -1.0 * side, dt * 7); u.look_to = Vector2(-side, 0); u.ember_to = 1.4; if not struck and t > .1 and step < 4: struck = true; Game.hint("umbral_tail", "His tail! Jump!", 2.5)
	elif t < 1.75:
		u.whip = lerpf(u.whip, .9 * side, dt * 6); face += side * dt * TAU / .95 * 1.0; if int(t * 30) % 6 == 0: Snd.at("sfx_swing_3", pos, 2, .5)
		var d := h.global_position - pos; var l := Vector2(d.x, d.z).length(); var ta := u.at("t5"); if l < 20.0 and l > 3.0 and absf(angle_difference(atan2(d.x, d.z), atan2(ta.x - pos.x, ta.z - pos.z))) < .30 and h.global_position.y - floor_(h.global_position) < .9: h.hit(2.5, pos)
		for i in 2: Game.fx.put(0, Vector3(ta.x, floor_(ta) + .3, ta.z), Vector3(0, 1.5, 0), .6, 2.4, .7, Color(.5, .47, .48, .5), 0, 0, 1)
	elif t > 2.3: become("stand")
func gdraw(dt: float, h: Player) -> void:
	var d := h.global_position - pos; walk(dt, atan2(d.x, d.z), 0.0); u.rear_to = .25; u.throat_to = .5 + minf(t, 1.0); u.jaw_to = .55; u.look_to = Vector2(0, -.3); suck(dt); if t > [2.6, 2.5, 2.4, 2.4][mini(round_, 3)]: u.rear_to = 0.0; become("gfire"); aimv = (target() - u.muzzle()).normalized(); Snd.at("sfx_dragon_fire", pos, 8)
func gfire(dt: float, h: Player) -> void: var d := h.global_position - pos; walk(dt, atan2(d.x, d.z), 0.0); u.rear_to = 0.0; u.look_to = Vector2(0, .35); breathe(dt, h, .46); if t > 2.3: become("stand")
func reset() -> void:
	become("perch"); on = false; Game.foes.erase(self); pos = perch; vel = Vector3.ZERO; hp = HP; u.v = 0.0; u.tilt = 0.0; u.bank = 0.0; u.bow_to = 0.0; u.rear_to = 0.0; u.fly_to = 0.0; fires.clear(); Game.sky.forced = false; Game.sky.storm_to = .55; out = 0.0; t = -6.0
# ---------------------------------------------------------------- the end of his quarrel
func beaten() -> void:
	if free: return
	hp = 0.0; free = true; on = false; busy = true; fires.clear(); become("beaten"); Game.foes.erase(self); Game.put("brother"); var h: Player = Game.hero; Game.slow(.2, .4); Game.hud.speak("", ""); await get_tree().create_timer(.8, false).timeout
	while is_instance_valid(Film.now) or Game.story.busy: await get_tree().process_frame
	if h.gone: return
	h.lock = true; h.velocity = Vector3.ZERO; var fr := h.global_position - pos; fr.y = 0; fr = fr.normalized(); face = atan2(fr.x, fr.z); var s := fr.cross(Vector3.UP); u.bow_to = .95; u.drop_to = 1.0; u.fold_to = .8; u.throat_to = .0; var hp_ := pos + fr * 24.0; h.global_position = Vector3(hp_.x, floor_(hp_) + .05, hp_.z); h.face = face + PI; h.lastface = h.face; h.reset_physics_interpolation(); Game.hud.film_to = 1.0; Snd.music("", 2.0)
	var hd := func() -> Vector3: return u.head_at()
	shot(pos + fr * 31.0 + s * 10.0 + Vector3(0, 4.0, 0), pos + fr * 8.0 + Vector3(0, 4.0, 0), .6, 42.0, true); await get_tree().create_timer(1.6, false).timeout
	var q: Vector3 = hd.call(); shot(q + fr * 11.5 + s * 4.5 + Vector3(0, .9, 0), q + Vector3(0, .2, 0), .5, 34.0, true); await Game.story.say(["the_umbralith_6"]); h.lock = true
	# far away under the water his brother answers
	Snd.play("sfx_moralith", 2, .9); q = hd.call(); shot(q + fr * 10.0 - s * 7.0 + Vector3(0, 2.4, 0), q, .5, 36.0, true); await Game.story.say(["the_moralith_h7"]); h.lock = true
	var tw := create_tween(); tw.tween_property(u, "healed", 1.0, 4.0); Snd.play("sfx_restore_1", 3); Game.fx.bloom(pos, 22.0); Game.sky.forced = false; Game.sky.storm_to = .3; for i in 60: Game.fx.motes(pos + Vector3(randf_range(-6, 6), randf_range(0, 6), randf_range(-6, 6)), 1, Color(1, .8, .4), 1.0)
	shot(pos + fr * 36.0 - s * 15.0 + Vector3(0, 5.0, 0), pos + Vector3(0, 6.5, 0), .5, 44.0, true); u.bow_to = 0.0; u.drop_to = 0.0; await get_tree().create_timer(2.6, false).timeout; q = hd.call(); shot(q + fr * 13.0 + s * 3.0, q, .5, 34.0, true); await Game.story.say(["the_umbralith_7"]); h.lock = true
	# he opens his wings and goes down to the sea
	u.fold_to = 0.0; u.rear_to = .6; await get_tree().create_timer(1.0, false).timeout; u.rear_to = 0.0; u.fly_to = 1.0; wing(8); var tm := 0.0; var away := Vector3(-.75, 0, .66); shot(h.global_position - away * -3.0 + Vector3(2.5, 1.6, 3.0), pos + Vector3(0, 8, 0), 1.6, 52.0, false)
	while tm < 6.0: await get_tree().process_frame; var dt := get_process_delta_time(); tm += dt; vel = vel.lerp(away * 24.0 + Vector3(0, 11.0 - tm * 1.4, 0), 1.0 - exp(-dt * 1.2)); pos += vel * dt; face = lerp_angle(face, atan2(away.x, away.z), dt * 1.6); u.rate = 1.0; Game.cam.shot = [h.global_position + Vector3(2.5, 1.7, 3.4), pos + Vector3(0, 3, 0), 2.2, 46.0]; if fmod(tm, 1.15) < dt: wing(2)
	Game.hud.film_to = 0.0; Game.hud.unreel(); Game.story.keep_shot = []; Game.cam.shot = []; h.lock = false; busy = false; here(false); h.hp = h.hpmax; Game.hud.pulse("life"); Snd.play("sfx_restore_1", 0); Game.hud.found("Two Brothers", "The Umbralith has heard the song again, and gone down to the deep where his brother waits. The tower stands empty.", "life"); Game.hud.goal(); Game.keep()
func shot(a: Vector3, b: Vector3, k: float, fov: float, cut: bool) -> void:
	a.y = maxf(a.y, World.h(a.x, a.z) + .8); var q := [a, b, k, fov]; Game.story.keep_shot = q; Game.cam.shot = q; if cut: Game.cam.position = a + (a - b) * .10; Game.cam.look_at(b); Game.cam.fov = fov + 3.0; Game.cam.reset_physics_interpolation()

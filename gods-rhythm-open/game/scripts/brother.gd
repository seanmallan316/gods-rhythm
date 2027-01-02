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
	if on_ and u == null: u = Umbral.new(); add_child(u); u.top_level = true; u.physics_interpolation_mode = Node.PHYSICS_INTERPOLATION_MODE_OFF; u.fold = 1.0; u.face = 0.0; u.hang = 1.0; u.floor_at = step_floor; u.on_step = stomp; u.on_stroke = gust; breath = Breath.new(); breath.floor_at = step_floor; add_child(breath); wake_ = WingWake.new(u); add_child(wake_)
	elif not on_ and u: u.queue_free(); u = null; breath.queue_free(); breath = null; wake_.queue_free(); wake_ = null
## where a stone from the sling should go, and where a blade can reach him
func aim() -> Vector3: return u.throat_at() if u else pos
func heart(p: Vector3) -> Vector3:
	var b := u.throat_at(); for q in [u.head_at(), u.at("neck2"), u.at("neck3")]: if q.distance_to(p) < b.distance_to(p): b = q
	return b
func mark() -> bool: return alive() and u != null and st in ["circle", "swoop0", "swoop", "draw0", "draw", "fire", "stand", "gdraw", "gfire", "swipe", "sweep", "leave", "gag"] and aim().distance_to(Game.hero.global_position) < 75.0
func speak(k: String, x := 0.0) -> void:
	if said.has(k): return
	said[k] = 1; await get_tree().create_timer(x, false).timeout; if Game.story.busy or not is_inside_tree(): return
	var d := Snd.say("the_umbralith_" + k); Game.hud.speak("The Umbralith", Game.story.lines["the_umbralith_" + k][1]); await get_tree().create_timer(d + .5, false).timeout; if not Game.story.busy and is_inside_tree(): Game.hud.speak("", "")
## a stone has struck. At the glowing throat it chokes him; anywhere else it rattles off
func stone(p: Vector3) -> bool:
	if not alive(): return false
	if st in ["draw", "gdraw"] and p.distance_to(u.throat_at()) < 4.0:
		hitn += 1; gulp += 1.0 / need; u.flash = 1.0; Snd.at("sfx_hit_1", p, 6, .7); Game.fx.hit(p, Color(1, .7, .3), 2.2); Game.fx.sparks(p, 30, Color(1, .7, .25), 2.0); Game.shake(.3); Game.stop(.06)
		if gulp > .98: choke()
		else: Game.hud.toast("Again! Once more into the glow!", 1.5); Game.hero.sparkcd = minf(Game.hero.sparkcd, .2); t = maxf(0.0, t - .8)
		return true
	glance += 1; Snd.at("sfx_shield_1", p, 0, .7); Game.fx.sparks(p, 8, Color(.8, .8, .9)); if glance in [2, 8]: Game.hud.toast("A stone does nothing to these scales. But he is fire, and fire fears the sea: the Tidelance! ({weapon})" if wet() else "The stone rattles off his scales. Wait until he draws his breath and his throat begins to glow!", 5)
	return true
## his brother's water (tide.gd). On his hide it hisses, hurts a little and soaks him; soaked through, his fire goes out and he has to draw breath to light it again. In the glow of his throat it chokes him.
## In the middle of his fire it puts the fire out and he coughs steam. The great serpent tears him out of the sky whenever his throat is open
const GULP := [1.0, .5, .34, .34]; const GROUND := ["stand", "swipe", "sweep", "gdraw", "gfire"]
var soak := 0.0; var gulp := 0.0; var gut := 0.0; var chip := 0.0; var dry := false; var cough := 0.0; var deep := 0.0; var gagt := 0.0; var low := false; var steamt := 0.0; var zap := 0.0
func wet() -> bool: return Game.flag("arm_tide")
func dried() -> void: soak = 0.0; gulp = 0.0; gut = 0.0; cough = 0.0; dry = false
func water(p: Vector3, great: bool) -> void:
	if not alive() or u == null or st == "fall": return
	u.flash = maxf(u.flash, 1.0 if great else .4); u.shock = maxf(u.shock, 1.0 if great else .3); Tide.steam(p, 3.0 if great else 1.1); steamt = maxf(steamt, 2.6 if great else 1.0); var now := Time.get_ticks_msec() * .001
	if now > zap or great: zap = now + .2; Snd.at("sfx_tide_steam", p, 5 if great else -1, .85 if great else randf_range(1.0, 1.15))
	if st == "rise": return
	if st == "down":
		var k := minf(18.0 if great else 2.6 * Game.power(), left); left -= k; hp -= k; u.flash = 1.0; Snd.at("husk_hurt", u.head_at(), 4, .42); Game.shake(.5 if great else .2)
		if hp <= .5: beaten()
		elif left <= .01: up_again()
		return
	var open_ := minf(p.distance_to(u.throat_at()), p.distance_to(u.muzzle())) < 6.5
	if great:
		if st in ["draw", "gdraw", "fire", "gfire", "gag"]: drowned(); return
		chipped(3.0); soaks(.45)
		if st == "swoop" and not struck: struck = true; t = maxf(t, .6); line = Vector3(line.x, .95, line.z).normalized(); Snd.at("sfx_dragon_roar", pos, 4, 1.35); Game.hud.toast("The sea throws him off!", 1.6)
		elif st == "swipe" and t < 1.3: gagging(1.4)
		elif st == "stand": spd = 0.0; t = minf(t, .3)
		return
	if st in ["draw", "gdraw"] and open_:
		gulp += GULP[mini(round_, 3)]; t = maxf(0.0, t - .35); Game.stop(.05); Game.shake(.25)
		if gulp > .98: choke(true)
		elif round_ < 3: Game.hud.toast("It hisses! More water into the glow!", 1.3)
	elif st in ["fire", "gfire"] and open_:
		gut += .5; cough = .55; breath.drown(u.muzzle(), 7.0)
		if gut > .98: gagging(1.9)
	else:
		chipped(.9); soaks(.16 if st == "swoop" else .08); glance = 0; if not dry: Game.hint("tide1", "On his scales it only hisses. Hurl it into the glow of his throat, or into his fire!", 6)
## so much his hide can lose between two falls, and never the last of it: he has to be fetched down
func chipped(n: float) -> void: var k := maxf(0.0, minf(minf(n, 6.0 - chip), hp - 8.0)); chip += k; hp -= k
func soaks(n: float) -> void:
	if dry: return
	soak += n; if soak < 1.0: return
	soak = 0.0; dry = true; Snd.at("sfx_tide_steam", pos, 6, .6); Tide.steam(u.at("chest"), 3.0); steamt = 3.0; Game.hud.toast("His fire is out! He must draw breath to light it again. Be ready!", 3.5)
func drowned() -> void: breath.stop(); breath.drown(u.muzzle(), 16.0); fires.clear(); Game.stop(.08); Game.shake(.5); choke(true); deep = 2.0; left += 8.0; steamt = 4.0
func gagging(s: float) -> void:
	low = st in GROUND; gagt = s; gut = 0.0; cough = 0.0; breath.stop(); breath.drown(u.muzzle(), 16.0); become("gag"); Snd.at("sfx_dragon_fall", pos, 3, 1.5); if round_ < 2: Game.hud.toast("You have put out his fire!", 2)
func gag(dt: float, h: Player) -> void: # he coughs steam, and his throat stands open
	if low: var d := h.global_position - pos; walk(dt, atan2(d.x, d.z), 0.0); u.fold_to = .55; u.crouch_to = .4
	else: hover(dt, 33.0); u.flare_to = .4
	u.jaw_to = .55 + .35 * sin(t * 10.0); u.ember_to = .05; u.look_to = Vector2(sin(t * 6.0) * .35, .30 + .18 * sin(t * 11.0)); if randf() < dt * 30.0: Game.fx.put(0, u.muzzle(), u.ahead() * randf_range(1, 5) + Vector3(0, 2, 0), .5, 2.6, 1.2, Color(.92, .96, 1, .45), -1.0, 0, 1.2)
	if t > gagt: wait = .8; turn_ = 0.0; spd = 0.0 if low else maxf(spd, 6.0); become("stand" if low else "circle")
func begins() -> void:
	if not wet(): Game.hint("umbral1", "He circles, he dives, and then he draws breath. When his throat glows, use the sling: {spark}!", 8); return
	Game.hero.arm = "tide"; Game.hint("umbral_tide", "He is fire, and you carry the sea. {attack} throws the Tidelance. Hold {attack} for the great serpent. Drown the glow when he draws his breath!" if Game.hero.mount == null else "He is fire, and you carry the sea. {spark} throws the Tidelance from her back. Drown the glow when he draws his breath!", 8)
func hurt(n: float, _from: Vector3, heavy: bool) -> bool:
	if not alive(): return false
	if st in ["draw", "gdraw"] and aim().distance_to(Game.hero.global_position + Vector3(0, 1, 0)) < 5.0: u.flash = 1.0; Game.fx.hit(aim(), Color(1, .7, .3), 2.6); Snd.at("husk_hurt", u.head_at(), 5, .42); Game.stop(.1); choke(); return true # he who dares to fly up to him and strikes into the glow
	if st != "down": Snd.at("sfx_shield_1", Game.hero.global_position + Vector3(0, 2, 0), 1, .6); Game.fx.sparks(Game.hero.global_position + Vector3(0, 1.8, 0), 10, Color(.8, .8, .9)); glance += 1; if glance in [3, 9]: Game.hud.toast("No blade bites this hide. But he is fire, and fire fears the sea: the Tidelance! ({weapon})" if wet() else "No blade bites this hide. His throat! Use the sling when it glows.", 5)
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
	t += dt; u.spoke = true
	if st != "beaten": # what he does not ask for anew each moment he lets be
		u.ember_to = .6; u.jaw_to = 0.0; u.throat_to = 0.0; u.fire_to = 0.0; u.flare_to = 0.0; u.tuck_to = 0.0; u.limp_to = 0.0; u.gear_to = 0.0; u.crouch_to = 0.0; u.lie_to = 0.0; u.bow_to = 0.0; u.push = 0.0; u.throw_to = 0.0
	u.curl = lerpf(u.curl, 0.0, dt * 3); u.whip = lerpf(u.whip, 0.0, dt * 2.2); u.hang = move_toward(u.hang, 1.0 if st == "perch" and rising < 0.0 else 0.0, dt * .8); blowing = false
	if st == "perch": perched(dt, h)
	elif not busy: call(st, dt, h)
	if dry and st not in ["draw", "gdraw"]: u.ember_to = .05
	soak = maxf(0.0, soak - dt * .03); steamt -= dt; if steamt > 0.0 and randf() < dt * 16.0: Game.fx.put(0, u.at(["neck1", "neck2", "neck3", "chest", "head"][randi() % 5]) + Game.fx.rv(.5), Vector3(0, 2.6, 0), .5, 2.2, 1.1, Color(.92, .96, 1, .36), -1.0, 0, 1.2)
	flames(dt, h)
	if u == null: return
	if not blowing and breath.on: breath.stop()
	u.face = face; u.global_position = pos; u.pose(dt); var gp := pos; if st == "down": gp = u.throat_at(); gp.y = floor_(gp)
	if air_ <= .06 and u.fly > .06 and u.fly_to > .5: lift(Vector3(pos.x, step_floor(pos), pos.z))
	air_ = u.fly; wake_.step(dt); steam(dt); press_on(dt, h)
	global_position = gp; solid(st in ["down", "stand", "swipe", "sweep", "gdraw", "gfire"])
## the ground under his feet and his tail; asked once for every two paces, for it does not change
var breath: Breath; var blowing := false; var spots := {}; var spd := 0.0; var turn_ := 0.0; var climb_ := 0.0; var tv := Vector3.ZERO
func step_floor(p: Vector3) -> float:
	if st == "perch": return perch.y
	var k := Vector2i(int(floor(p.x * .5)), int(floor(p.z * .5))); if not spots.has(k): if spots.size() > 900: spots.clear()
	if not spots.has(k): spots[k] = floor_(p)
	return spots[k]
## with the great stroke that lifts him the ground bursts: stones, dust, and a wall of wind that runs out on all sides
var air_ := 0.0; var wake_: WingWake; var puff_ := 0.0
func lift(g: Vector3) -> void:
	var S: Special = Game.hero.great; var k := clampf(1.3 - g.distance_to(target()) / 90.0, .15, 1.0); S.put(0, Transform3D(Basis(), g), Vector4(19.0, 4.6, 0, .9), 1.7, Color(.8, .78, .75)); S.put(0, Transform3D(Basis(), g), Vector4(11.0, 2.4, 0, .8), 1.2, Color(.8, .78, .75), .12); Game.shake(.65 * k); Game.rumble(.9 * k, .35); Snd.at("sfx_slam", g, 5, .55); wing(7); Game.blast(g, 3.6, 120.0); shed(g, 50.0, 5, 1.4); windy = maxf(windy, 1.2 * k)
	for i in 24: var a := randf() * TAU; var o := Vector3(cos(a), 0, sin(a)); S.fling(g + o * randf_range(.5, 4.5) + Vector3(0, .3, 0), o * randf_range(2.0, 9.0) + Vector3(0, randf_range(7.0, 16.0), 0), randf_range(.5, 2.1))
	for i in 54: var a := randf() * TAU; var o := Vector3(cos(a), 0, sin(a)); var r := randf_range(.8, 4.5); Game.fx.put(5, g + o * r + Vector3(0, .2, 0), o * randf_range(1.5, 8.0) + Vector3(0, randf_range(5.0, 14.0), 0), randf_range(.12, .75) * (1.0 if randf() < .3 else .55), .08, randf_range(1.1, 2.2), Color(.30, .27, .27) * randf_range(.7, 1.3), 13.0, randf_range(-7, 7), .15)
	for i in 30: var a := randf() * TAU; var o := Vector3(cos(a), 0, sin(a)); Game.fx.put(0, g + o * randf_range(1.0, 5.0) + Vector3(0, .5, 0), o * randf_range(3.0, 11.0) + Vector3(0, randf_range(.6, 4.0), 0), 1.4, randf_range(4.0, 7.5), randf_range(1.4, 2.8), Color(S.earth(g).lerp(Color(.50, .46, .44), .5), .58), .1, randf_range(-.6, .6), 1.7)
## his breath steams out of his nostrils when he lets it go
func steam(dt: float) -> void:
	puff_ -= dt; if u.fire > .1 or u.fly > .5 or puff_ > 0.0 or u.breath > -.1 or pos.distance_to(target()) > 120.0: return
	puff_ = .05; var m := u.muzzle(); Game.fx.put(0, m, u.ahead() * randf_range(2.5, 4.5) + vel * .6 + Vector3(0, .7, 0), .28, 1.5, randf_range(.6, 1.1), Color(.84, .84, .86, .22), -.5, randf_range(-1, 1), 1.4)
## a foot comes down: stones jump, dust flies, one feels it in the knees
var windy := 0.0; var deeps := 0
func stomp(p: Vector3, w: float, l: String) -> void:
	var d := p.distance_to(target()); var k := clampf(1.0 - d / 70.0, 0.0, 1.0); var S: Special = Game.hero.great; var e := S.earth(p); Snd.at("sfx_slam", p, -6 + 4.0 * w, randf_range(.56, .68)); Game.shake(.24 * w * k); Game.rumble(.45 * k * w, .14); Game.blast(p, .55 + .45 * w, 22.0 + 10.0 * w); if Game.main.press: Game.main.press.blow(p, 3.2, 1.0)
	if d < 90.0 and st != "perch": Touchdown.crack(p, 1.9 + .5 * w)
	for i in int(13 * w): var a := randf() * TAU; var o := Vector3(cos(a), 0, sin(a)); Game.fx.put(0, p + o * 1.5 + Vector3(0, .25, 0), o * randf_range(2.6, 5.6) * w + Vector3(0, randf_range(.4, 1.8), 0), .5, randf_range(2.0, 3.6), randf_range(.9, 1.6), Color(e.lerp(Color(.5, .46, .46), .35), .42), -.15, randf_range(-.6, .6), 1.8)
	for i in int(5 * w): S.fling(p + Game.fx.rv(1.2) * Vector3(1, 0, 1) + Vector3(0, .2, 0), Vector3(randf_range(-2.4, 2.4), randf_range(2.2, 5.4) * w, randf_range(-2.4, 2.4)), randf_range(.14, .46))
	shed(p, 17.0 + 5.0 * w, 2, .8); for q in Game.things: if is_instance_valid(q) and q.global_position.distance_to(p) < 16.0 and q is RigidBody3D: q.sleeping = false; q.apply_central_impulse(Vector3(randf_range(-.6, .6), 2.6 * w, randf_range(-.6, .6)) * q.mass)
## leaves torn out of the trees near by
func shed(p: Vector3, r: float, n: int, s: float) -> void:
	if Game.inside: return
	var m := 0
	for q in Game.main.flora.trees(p, r):
		if q[1] in ["dead", "bush"] or randf() < .25: continue
		m += 1; var top: Vector3 = q[0] + Vector3(0, 4.6 * q[3], 0); var aw := (top - p); aw.y = 0.0; aw = aw.normalized()
		for i in n: Game.fx.put(4, top + Game.fx.rv(1.7 * q[3]), aw * randf_range(3.0, 9.0) * s + Vector3(0, randf_range(-.5, 2.5), 0) + Game.fx.rv(1.2), randf_range(.16, .30), .12, randf_range(1.6, 3.2), q[4] * randf_range(.75, 1.15), 1.1, randf_range(-5, 5), 1.3)
		if m < 3: Snd.at("sfx_bush_%d" % (1 + randi() % 2), top, -4 + 5.0 * s, .8)
		if m > 9: break
## the stroke down: a wall of air strikes the ground and runs out over the land
func gust(e: float) -> void:
	wing(-3.0 + 9.0 * e if pos.distance_to(target()) < 70.0 else -8.0); var g := step_floor(pos); var up := pos.y - g; if up > 46.0: return
	var k := (1.0 - up / 46.0) * clampf(e, .25, 1.2); var at_ := Vector3(pos.x, g, pos.z); Game.blast(at_, 2.9 * k, 52.0 + 50.0 * k); shed(at_, 40.0 * k + 6.0, 3, .6 + .7 * k); var S: Special = Game.hero.great; var c := S.earth(at_).lerp(Color(.55, .52, .55), .4); var d := at_.distance_to(target()); windy = maxf(windy, k * clampf(1.25 - d / 48.0, 0.0, 1.0)); Game.shake(.20 * k * clampf(1.0 - d / 80.0, 0.0, 1.0))
	if up < 32.0:
		var q := pow(1.0 - up / 32.0, .55) * clampf(e, .3, 1.2); S.put(0, Transform3D(Basis(), at_), Vector4(14.0 + 14.0 * q, 2.2 + 2.4 * q, 0, .85 * q), 1.5, Color(.8, .78, .75)); if Game.main.press: Game.main.press.blow(at_, 15.0, .55 * q)
		for i in int(34 * q): var a := randf() * TAU; var o := Vector3(cos(a), 0, sin(a)); Game.fx.put(0, at_ + o * randf_range(4.0, 8.0) + Vector3(0, .4, 0), o * randf_range(9.0, 17.0) * (.5 + .5 * q) + Vector3(0, randf_range(.3, 1.6), 0), .8, randf_range(3.2, 5.4), randf_range(1.0, 1.7), Color(c, .50 * q), 0, randf_range(-.5, .5), 1.3)
		for i in int(30 * q): var a := randf() * TAU; var o := Vector3(cos(a), 0, sin(a)); if World.under(at_.x, at_.z) in [0, 2]: Game.fx.put(4, at_ + o * randf_range(3, 9) + Vector3(0, .3, 0), o * randf_range(8, 16) + Vector3(0, randf_range(1.0, 5.0), 0), randf_range(.10, .20), .08, randf_range(1.0, 2.2), Color(.42, .60, .26) * randf_range(.7, 1.2), 1.6, randf_range(-6, 6), 1.5)
	if World.water(pos.x, pos.z) > 0.0 or World.h(pos.x, pos.z) < 0.0: Game.fx.ring(Vector3(pos.x, maxf(0.0, World.water(pos.x, pos.z)) + .05, pos.z), 9.0 * k); Game.fx.splash(Vector3(pos.x, maxf(0.0, World.water(pos.x, pos.z)), pos.z), 2.2 * k)
## and whoever stands in it leans against it, his hair and his clothes fly, and he is pushed back
func press_on(dt: float, h: Player) -> void:
	windy = maxf(0.0, windy - dt * 1.15); h.locks.extra = Vector3.ZERO; if windy < .02 or h.lock or h.mount: return
	var aw := h.global_position - pos; aw.y = 0.0; aw = aw.normalized(); h.gale = aw * windy * 1.1; h.locks.extra = (aw + Vector3(0, .25, 0)) * windy; if h.st in ["ground", "air"]: h.move_and_collide(aw * windy * 3.4 * dt)
## he sits there and looks; whoever comes near is greeted
var rising := -1.0; var roared := false
func perched(dt: float, h: Player) -> void:
	if busy: # he wakes: he rears up and roars, sinks down, and throws himself off the tower
		u.look_to = Vector2(0, .2); if rising < 0.0: u.fold_to = 0.0 if roared else 1.0; u.rear_to = .75 if roared else 0.0; u.jaw_to = 1.0 if roared else 0.0; return
		rising += dt; u.jaw_to = .3; tv = Flight.takeoff(u, rising, dt, tv); pos += tv * dt; return
	pos = perch; var d := h.global_position - pos; var l := Vector2(d.x, d.z).length(); u.fold_to = 1.0; u.fly_to = 0.0; u.rear_to = 0.0; u.look_to = Vector2(clampf(angle_difference(face, atan2(d.x, d.z)), -1.25, 1.25), clampf(-atan2(d.y, maxf(l, 1.0)) * .8 - .1, -.3, .75)) if l < 700.0 else Vector2(sin(t * .21) * .6, .25)
	var want := clampf(atan2(d.x, d.z), -.5, .5) if absf(atan2(d.x, d.z)) < 1.6 else 0.0; face += clampf(angle_difference(face, want), -dt * .12, dt * .12)
	if fmod(t, 9.0) < 1.6: u.jaw_to = .25; if randf() < dt * 30: Game.fx.put(0, u.muzzle(), u.ahead() * 2.0 + Vector3(0, .8, 0), .5, 3.0, 2.5, Color(.25, .22, .24, .5), -.3, 0, .8)
	if F("passed") and Game.stage >= 13 and not busy and Film.can(false) and (airborne() and l < 430.0 or Vector2(h.global_position.x - O.x, h.global_position.z - O.z - 30.0).length() < 74.0 or l < 330.0 and airborne()): wake(h)
func wake(h: Player) -> void:
	busy = true; rising = -1.0; roared = false; tv = Vector3.ZERO; Game.put("met_umbral"); var air := airborne(); var fr := (h.global_position - perch); fr.y = 0; fr = fr.normalized(); var s := fr.cross(Vector3.UP); face = atan2(fr.x, fr.z); u.face = face; Snd.play("scene_boss", 2); h.face = atan2(-fr.x, -fr.z)
	var top := perch + Vector3(0, 11.0, 0); Game.sky.storm_to = .30; Game.sky.forced = true
	Film.roll(10.8, func(a: float) -> Array:
		if a < 2.6: var w := smoothstep(0.0, 2.6, a); return [perch + fr * (74.0 - 12.0 * w) + s * 26.0 + Vector3(0, -26.0 + 18.0 * w, 0), top, 40.0]
		if a < 5.8: var w := smoothstep(2.6, 5.8, a); return [perch + fr * (31.0 - 5.0 * w) - s * (10.0 - 6.0 * w) + Vector3(0, 9.0 + 3.0 * w, 0), perch + fr * 5.0 + s * 4.6 + Vector3(0, 13.4, 0), 36.0]
		var w := smoothstep(5.8, 10.8, a); return [perch + fr * 62.0 + s * 18.0 + Vector3(0, 2.0, 0), pos + Vector3(0, 9.0 + 2.0 * w, 0), 58.0],
		[[.4, func(): Snd.say("the_umbralith_1" if air else "the_umbralith_2"); Game.hud.speak("The Umbralith", Game.story.lines["the_umbralith_1" if air else "the_umbralith_2"][1]); said["1"] = 1; said["2"] = 1], [2.7, func(): Film.title("The Umbralith", "Brother of the Moralith. Once he sang")], [5.3, func(): Game.hud.speak("", ""); Snd.hush(); roared = true; Snd.play("sfx_dragon_roar", 4); Film.kick(1.4); Game.rumble(1.0, 1.0)], [6.7, func(): roared = false; rising = 0.0]],
		func(): Game.hud.speak("", ""); start())
func start() -> void:
	busy = false; rising = -1.0; on = true; hp = HP * Game.worn(kind); round_ = 0; step = 0; jolts = 0; dried(); chip = 0.0; u.rear_to = 0.0; u.fly_to = 1.0; u.fly = 1.0; u.fold_to = 0.0; spd = 17.0; climb_ = 3.0; turn_ = 0.0; if not Game.foes.has(self): Game.foes.append(self)
	var h: Player = Game.hero; var far := pos - h.global_position; if airborne() and far.length() > 105.0: far.y = 0; pos = h.global_position + far.normalized() * 92.0 + Vector3(0, 17, 0); face = atan2(-far.x, -far.z) # while the film ran he has come near
	vel = Vector3(sin(face), .2, cos(face)) * 14.0; wait = 3.0; become("circle"); begins()
## flying: he can only go where his nose points. He leans, and the turn grows out of the leaning; the faster, the wider
func cruise(w: Vector3, sp: float, dt: float, agile := 1.0) -> float:
	var d := w - pos; var dy := angle_difference(face, atan2(d.x, d.z)); var lim := clampf(14.0 / maxf(spd, 9.0), .35, 1.15) * agile; turn_ = lerpf(turn_, clampf(dy * 1.25, -lim, lim), 1.0 - exp(-dt * 2.3)); face = wrapf(face + turn_ * dt, -PI, PI); spd = move_toward(spd, sp * (1.0 - .22 * clampf(absf(dy) - .5, 0.0, 1.0)), dt * 8.0); climb_ = lerpf(climb_, clampf(d.y * .8, -sp * .55, 8.5), 1.0 - exp(-dt * 1.5))
	var g := step_floor(pos) + 6.0; if pos.y < g: climb_ = maxf(climb_, (g - pos.y) * 2.5)
	vel = Vector3(sin(face), 0, cos(face)) * spd * (1.0 + .10 * Umbral.drive(u.cyc) * u.amp) + Vector3(0, climb_ + 1.3 * Umbral.drive(u.cyc - .05) * u.amp * u.effort, 0); pos += vel * dt; u.fly_to = 1.0; u.fold_to = 0.0; u.rear_to = 0.0; return dy
## hanging in the air: hard work, body steep, every stroke a jerk upward
func hang_at(w: Vector3, dt: float, sp: float, look: Vector3) -> void:
	var d := w - pos; vel = vel.lerp((d * .9).limit_length(sp), 1.0 - exp(-dt * 1.5)); vel.y += 9.0 * Umbral.drive(u.cyc - .05) * u.amp * dt; pos += vel * dt; var g := step_floor(pos) + 3.0; if pos.y < g: pos.y = lerpf(pos.y, g, 1.0 - exp(-dt * 5.0))
	var l := look - pos; turn_ = lerpf(turn_, clampf(angle_difference(face, atan2(l.x, l.z)) * 1.6, -1.1, 1.1), 1.0 - exp(-dt * 3.0)); face = wrapf(face + turn_ * dt, -PI, PI); spd = Vector2(vel.x, vel.z).length(); climb_ = vel.y; u.fly_to = 1.0; u.fold_to = 0.0; u.rear_to = 0.0; u.gear_to = .45
func circle(dt: float, h: Player) -> void:
	var c := target(); var a := atan2(pos.x - c.x, pos.z - c.z) + side * .85; var up := 8.0 if airborne() else 17.0; cruise(c + Vector3(sin(a) * 46.0, up + sin(t * .7) * 3.0, cos(a) * 46.0), 20.0 + round_ * 1.2, dt, 1.2); var d := c - pos; u.look_to = Vector2(clampf(angle_difference(face, atan2(d.x, d.z)), -1.25, 1.25), .22)
	if h.gone: reset(); return
	if Vector2(c.x - O.x, c.z - O.z).length() > 720.0:
		out += dt; if out > 6.0: reset(); Game.hud.toast("The Umbralith goes back to his tower. He can wait.", 5); return
	else: out = 0.0
	if t > wait and dry and not Game.story.busy: become("draw0"); return
	if t > wait and not Game.story.busy: step += 1; side = -side if randf() < .5 else side; become("draw0" if step % (3 if round_ > 0 else 2) == 0 else "swoop0")
## he takes his run: away first if he is too near, then round, until Asa lies straight before him
func swoop0(dt: float, _h: Player) -> void:
	var c := target(); var d := pos - c; var l := Vector2(d.x, d.z).length(); var up := Vector3(0, 15.0 if not airborne() else 9.0, 0); var dy := 9.0
	if l < 46.0 and not struck: cruise(pos + Vector3(sin(face), 0, cos(face)) * 40.0 + up * .3, 24.0, dt)
	else: dy = cruise(c + up, 23.0, dt, 1.55)
	u.look_to = Vector2(clampf(angle_difference(face, atan2(-d.x, -d.z)), -1.2, 1.2), .25)
	if l >= 46.0 and absf(dy) < 1.1 and not struck: struck = true; t = maxf(t, .01); set_meta("seen", t); Snd.at("sfx_dragon_roar", pos, 5, 1.25); if round_ == 0 and step < 3: Game.hud.toast("He dives! Roll away in the last moment ({roll})" if not airborne() else "He dives! Roll out of his way ({roll}), or drop under him!", 3)
	if struck: u.ember_to = 1.5; u.jaw_to = .9 if t - float(get_meta("seen", t)) < 1.0 else .2
	if struck and absf(dy) < .22 and l < 70.0 and t - float(get_meta("seen", t)) > .8 or t > 9.0: become("swoop"); line = (c + h_lead() + Vector3(0, .5, 0) - pos).normalized(); vel = vel.length() * (line + Vector3(sin(face), 0, cos(face)) * .5).normalized()
func h_lead() -> Vector3: var h: Player = Game.hero; var v: Vector3 = h.mount.vel if h.mount and "vel" in h.mount and not h.mount.wing else Vector3(sin(h.mount.face), 0, cos(h.mount.face)) * h.mount.v if h.mount else h.velocity; return v * .55
func swoop(dt: float, h: Player) -> void:
	var c := target() + Vector3(0, .5, 0); var l := pos.distance_to(c); var past := (pos - c).dot(line) > 0.0; u.jaw_to = .55; u.ember_to = 1.3; var sp := 32.0 + round_ * 3.0; if t < .5: line = line.slerp((c - pos).normalized(), dt * 1.6).normalized()
	u.tuck_to = 1.0 if t > .05 and l > 19.0 and not past else 0.0; u.curl = lerpf(u.curl, 1.0 if l < 26.0 and not past else 0.0, dt * 7.0); if past: u.push = .9; line = line.lerp(Vector3(line.x, .42, line.z), dt * 2.6).normalized() # wings shut until he is almost there; then open, claws out, and up again
	vel = vel.lerp(line * sp, 1.0 - exp(-dt * (5.0 if t < .6 else 9.0))); pos += vel * dt; var g := step_floor(pos) + 2.0; if pos.y < g: pos.y = lerpf(pos.y, g, 1.0 - exp(-dt * 16.0)); line.y = maxf(line.y, 0.0); line = line.normalized()
	var fy := atan2(line.x, line.z); face += clampf(angle_difference(face, fy), -dt * 2.6, dt * 2.6); u.look_to = Vector2(0, .1); var claw := pos + Vector3(sin(face), 0, cos(face)) * 3.5 + Vector3(0, 1.2, 0); if not struck and claw.distance_to(c) < 5.2: struck = true; hit_him(h, 2.0 + .5 * minf(round_, 2)); Snd.at("sfx_dragon_wing", pos, 5)
	if t > 3.2 or (pos - c).dot(line) > 24.0: wait = [1.8, 1.4, 1.0, .8][mini(round_, 3)]; spd = Vector2(vel.x, vel.z).length(); climb_ = vel.y; turn_ = 0.0; become("circle")
func hit_him(h: Player, n: float) -> void:
	var m = h.mount; var was := h.hp; if not h.hit(n, pos): return
	if m and h.mount and m.wing:
		jolts += 1; if jolts >= 2 and h.hp > 0.0: jolts = 0; var mm = h.mount; h.mount = null; mm.freed(); mm.fly_to = 1.0; mm.called = false; h.go("air"); h.velocity = Vector3(vel.x * .3, 7.0, vel.z * .3); h.airt = .3; Game.hud.toast("You are thrown off! Hold {jump} to open the cape!", 4); get_tree().create_timer(3.0, false).timeout.connect(func(): if is_instance_valid(mm) and not mm.rider: mm.global_position = World.on(2300, -1700); mm.home = mm.global_position; mm.goal = mm.home; mm.fly_to = 0.0)
	elif was > h.hp and h.st == "hurt": h.velocity = Vector3(vel.x, 0, vel.z).normalized() * 11.0 + Vector3(0, 6.0, 0)
## he hangs in the air before Asa and draws his breath: this is the moment
func draw0(dt: float, _h: Player) -> void:
	var c := target(); var d := pos - c; d.y = 0; var l := d.length(); var w := c + d.normalized() * 29.0 + Vector3(0, 4.0 if not airborne() else -4.0, 0); var dy := angle_difference(face, atan2(-d.x, -d.z)); u.look_to = Vector2(clampf(dy, -1.2, 1.2), .25)
	if not struck and (l > 44.0 or absf(dy) > .9) and t < 7.0: cruise(c + Vector3(0, 6.0, 0) if l > 34.0 else pos + Vector3(sin(face), 0, cos(face)) * 40.0, 20.0, dt, 1.5); return
	if not struck: struck = true; set_meta("seen", t)
	hang_at(w, dt, 15.0, c); u.flare_to = clampf(spd / 11.0, 0.0, 1.0) * .8 # breast against the wind, he brakes
	if t - float(get_meta("seen", t)) > .9 and spd < 6.0 and pos.distance_to(w) < 12.0 or t > 12.0: become("draw"); hitn = 0; gulp = 0.0; gut = 0.0; need = [1, 1, 2, 2][mini(round_, 3)]; Snd.at("sfx_dragon_breath", pos, 6); if round_ == 0: Game.hud.toast(("He draws his breath. Drown the glow in his throat: {attack}!" if Game.hero.mount == null else "He draws his breath. Drown the glow in his throat: {spark}!") if wet() else "He draws his breath. His throat! Now: {spark}" if not airborne() else "He hangs still and draws his breath! {spark}, or fly at him and strike into the glow: {attack}", 3)
func hover(dt: float, k := 29.0) -> void: var c := target(); var d := pos - c; d.y = 0; hang_at(c + d.normalized() * k + Vector3(0, 4.0 if not airborne() else -4.0, 0), dt, 6.0 if not airborne() else 2.0, c)
## the head points where the fire goes
func point() -> void: u.look_to = Vector2(clampf(angle_difference(face, atan2(aimv.x, aimv.z)), -1.1, 1.1), clampf((asin(clampf(-aimv.y, -1, 1)) - .24) * 1.02, -.6, .95))
func draw(dt: float, _h: Player) -> void:
	hover(dt); u.throat_to = .5 + minf(t, 1.0); u.jaw_to = .42; u.look_to = Vector2(0, .05); u.ember_to = 1.0 + t * .4; suck(dt); if t > [3.0, 2.6, 2.4, 2.1][mini(round_, 3)] + (.8 if dry else 0.0): dry = false; become("fire"); aimv = (target() - u.muzzle()).normalized(); Snd.at("sfx_dragon_fire", pos, 8)
func suck(dt: float) -> void: var m := u.muzzle(); if randf() < dt * 60: var o = m + u.ahead() * randf_range(3, 7) + Game.fx.rv(2.5); Game.fx.put(7, o, (m - o) * 2.2, .16, .04, .42, Color(1, .6, .25), 0, 0, 0)
func breathe(dt: float, h: Player, turn: float) -> void:
	u.jaw_to = 1.0; u.fire_to = 1.0; u.ember_to = 1.8; point(); var m := u.muzzle(); var c := target() + Vector3(0, .7, 0); var w := (c - m).normalized(); var a := aimv.angle_to(w); if a > .001: aimv = aimv.slerp(w, minf(1.0, turn * dt / a)).normalized()
	if cough > 0.0: cough -= dt; u.fire_to = .3; u.jaw_to = .75; if randf() < dt * 40.0: Game.fx.put(0, m, u.ahead() * 6.0 + Vector3(0, 2, 0), .5, 2.4, .9, Color(.92, .96, 1, .5), -1.0, 0, 1.2)
	if cough > 0.0: return
	if u.fire < .55: return # first the neck comes forward; then it bursts out of him
	var ts := t - .22; var L := minf(44.0, 8.0 + ts * 46.0); var q := PhysicsRayQueryParameters3D.create(m, m + aimv * L, 1 | 2 | 8); var r := get_world_3d().direct_space_state.intersect_ray(q); var far := m.distance_to(r.position) if r else L; blowing = true; breath.blow(dt, m, (aimv * 2.0 + u.ahead()).normalized() if aimv.angle_to(u.ahead()) < .8 else aimv, far)
	if randf() < dt * 26.0: Game.fx.put(7, m + aimv * randf() * far * .8, aimv * 9.0 + Game.fx.rv(4.0), .12, .02, randf_range(.6, 1.6), Color(1, .62, .22) * 1.5, -2.0, 0, .6)
	if r: burn -= dt; if burn < 0.0: burn = .13; fires.append([r.position + Vector3(0, .1, 0) + Game.fx.rv(1.2) * Vector3(1, 0, 1), (4.5 if wet() else 2.8) + round_ * .4])
	var to := c - m; var along := to.dot(aimv); if along > 0.0 and along < far + 1.5 and (to - aimv * along).length() < 1.0 + along * .050 and h.tide.wyrms.is_empty(): if h.hit(1.2, m, true): Game.shake(.25)
	if randf() < dt * 8: Game.shake(.12)
func fire(dt: float, h: Player) -> void:
	hover(dt, 31.0); breathe(dt, h, .29 + .035 * round_); vel -= aimv * dt * 3.0; if t > 2.7 + .3 * round_: wait = 1.2; turn_ = 0.0; spd = maxf(spd, 6.0); become("circle") # it pushes him back a little
## what he has set alight burns on for a little
func flames(dt: float, h: Player) -> void:
	for f in fires.duplicate():
		f[1] -= dt; if f[1] < 0.0: fires.erase(f); continue
		if randf() < dt * 9.0: Game.fx.put(0, f[0] + Game.fx.rv(.5), Vector3(0, 2.4, 0), .5, 1.3, .7, Color(1, .45, .12, .7) * 1.3, -1.5, 0, .5)
		if f[0].distance_to(h.global_position) < 1.1 and h.inv <= 0.0 and not h.lock: h.hit(1.0, f[0], true)
func choke(sea := false) -> void:
	become("fall"); dried(); Snd.at("sfx_dragon_fall", pos, 8); Game.slow(.3, .25); round_ += 1; left = PART[mini(round_ - 1, 3)]; var c := target(); var flat := Vector2(c.x - O.x, c.z - O.z - 30.0); if flat.length() > 46.0: c = Vector3(O.x, 0, O.z + 30.0) + Vector3(flat.x, 0, flat.y).normalized() * 40.0
	var d := pos - c; d.y = 0; line = c + d.normalized() * minf(d.length(), 21.0); line.y = floor_(line); var hh := maxf(pos.y - line.y, .2); var tf := (sqrt(9.0 + 2.0 * 24.0 * hh) + 3.0) / 24.0; var fl := (line - pos) / tf; vel = Vector3(fl.x, 3.0, fl.z); spots.clear() # thrown up once more, then he drops like a stone
	for i in 30: Game.fx.put(0, u.throat_at(), Game.fx.rv(6.0), .5, 2.5, 1.0, Color(1, .5, .2, .6), 2, 0, 1)
	if sea: speak("8", 1.0)
	elif round_ == 1: speak("3", 1.6)
	if round_ == 1: Game.hud.toast("The water breaks his fire! Run to him, and strike at his throat!" if sea else "He falls! Run to him, and strike at his throat!", 4)
func fall(dt: float, h: Player) -> void:
	u.jaw_to = .7
	if not struck:
		u.limp_to = 1.0; u.look_to = Vector2(sin(t * 5) * .5, .2); if pos.y > line.y + .05: vel.y -= 24.0 * dt; pos += vel * dt; pos.y = maxf(pos.y, line.y); if pos.y > line.y + .05: return
		struck = true; set_meta("seen", t); pos.y = line.y; u.fly_to = 0.0; u.fold_to = .55; u.shock = 1.4; Game.fx.slam(pos, 9.0); Game.shake(1.3); Game.rumble(1.0, .6); Snd.at("sfx_slam", pos, 8, .62); vel.y = 0.0; for i in 40: var a := randf() * TAU; Game.fx.put(0, pos + Vector3(cos(a) * 3, .5, sin(a) * 3), Vector3(cos(a) * 12, 2.4, sin(a) * 12), 1.0, 5.5, 1.9, Color(.5, .47, .48, .5), 0, 0, 1.2)
	var b: float = t - float(get_meta("seen", t)); u.fly_to = 0.0; u.lie_to = 1.0; u.fold_to = .55; vel = vel.lerp(Vector3.ZERO, 1.0 - exp(-dt * 2.6)); pos += vel * dt; pos.y = lerpf(pos.y, floor_(pos), dt * 8); if vel.length() > 1.0 and randf() < dt * 40: Game.fx.put(0, pos + Game.fx.rv(4.0) * Vector3(1, .1, 1), Vector3(vel.x, 1.5, vel.z), 1.0, 4.0, 1.2, Color(.5, .47, .48, .45), 0, 0, 1.2) # he slides, and the stones with him
	var d := h.global_position - pos; face += clampf(angle_difference(face, atan2(d.x, d.z)), -dt * .9, dt * .9)
	if b > 1.5: become("down"); dropt = 0.0
func down(dt: float, h: Player) -> void:
	u.fly_to = 0.0; u.fold_to = .55; u.lie_to = 1.0; u.throat_to = .9; u.jaw_to = .22 + .1 * sin(t * 6); u.look_to = Vector2(sin(t * 1.1) * .16, .03 * sin(t * 2.3)); pos.y = lerpf(pos.y, floor_(pos), dt * 6); if h.global_position.distance_to(pos) > 34.0 and fmod(t, .5) < dt: Game.fx.put(8, u.throat_at() + Vector3(0, 2, 0), Vector3.ZERO, 7.0, 15.0, .6, Color(1.0, .66, .25, .8)) # from the air he is seen lying there
	if h.global_position.distance_to(u.throat_at()) < 15.0: dropt += dt
	if dropt > [7.0, 6.2, 5.6, 5.2][mini(round_ - 1, 3)] + deep or t > 16.0 + deep: up_again()
func up_again() -> void:
	become("rise"); dried(); chip = 0.0; deep = 0.0; for i in 2: Game.main.drop(Game.hero.global_position + Vector3(1.0 - i * 2.0, 2, 0), "heart")
	if round_ == 2: speak("4", 1.4)
func rise(dt: float, h: Player) -> void:
	u.fold_to = 0.0 if t > .55 else .55; u.rear_to = .9 if t > .75 and t < 2.0 else 0.0; u.jaw_to = 1.0 if t > .8 and t < 2.0 else 0.0; u.look_to = Vector2.ZERO; u.crouch_to = .6 if t < .55 else 0.0
	if t > 1.05 and not struck: struck = true; Snd.at("sfx_dragon_roar", pos, 7); Game.shake(.8); wing(6); var d := h.global_position - pos; d.y = 0; if d.length() < 21.0 and not h.lock and not h.gone: h.velocity = d.normalized() * 15.0 + Vector3(0, 6.5, 0); h.go("air"); h.off_ = .8
	if t <= 2.5: return
	if round_ >= 2 and not airborne(): become("stand"); step = 0; return
	become("leave"); tv = Vector3.ZERO
## off the ground again
func leave(dt: float, _h: Player) -> void:
	tv = Flight.takeoff(u, t, dt, tv); pos += tv * dt; var c := target() - pos; if t > 1.4: face += clampf(angle_difference(face, atan2(c.x, c.z) + 1.4 * side), -dt * .5, dt * .5)
	if t > Flight.TOT: spd = Vector2(tv.x, tv.z).length(); climb_ = tv.y; vel = tv; turn_ = 0.0; wait = 1.6; become("circle")
# ---------------------------------------------------------------- on the ground
func walk(dt: float, yaw: float, sp: float) -> void: turn_ = lerpf(turn_, clampf(angle_difference(face, yaw) * 1.3, -.75, .75), 1.0 - exp(-dt * 3.0)); face = wrapf(face + turn_ * dt, -PI, PI); spd = move_toward(spd, sp, dt * 5.0); pos += Vector3(sin(face), 0, cos(face)) * spd * dt; pos.y = lerpf(pos.y, floor_(pos), dt * 8); u.fly_to = 0.0
func stand(dt: float, h: Player) -> void:
	var d := h.global_position - pos; var l := Vector2(d.x, d.z).length(); var yaw := atan2(d.x, d.z); walk(dt, yaw, (13.0 if l > 32.0 else 3.8) if l > 18.0 else 0.0); u.fold_to = .9; u.look_to = Vector2(clampf(angle_difference(face, yaw), -1.1, 1.1), .25); if h.gone: reset(); return
	if (airborne() or l > 46.0 or step > 8) and t > .4: spd = 0.0; tv = Vector3.ZERO; become("leave"); return
	if t > 1.1 and (l < 22.0 or t > 3.6) and spd < 5.0:
		step += 1
		if step % 3 == 0 or dry: become("gdraw"); hitn = 0; gulp = 0.0; gut = 0.0; need = 1 if round_ < 3 else 2; Snd.at("sfx_dragon_breath", pos, 6)
		elif l < 12.0 and absf(angle_difference(face, yaw)) > .7 or step % 3 == 2: become("sweep")
		else: become("swipe")
## the head darts down at him
func swipe(dt: float, h: Player) -> void:
	var d := h.global_position - pos; var yaw := atan2(d.x, d.z); var l := Vector2(d.x, d.z).length(); u.fold_to = .62
	if t < .95:
		walk(dt, yaw, 0.0); u.rear_to = .30; u.look_to = Vector2(clampf(angle_difference(face, yaw), -.9, .9), -.25); u.jaw_to = .9 if t > .35 else 0.0; u.ember_to = 1.6; if t < .1 and not struck: Snd.at("sfx_dragon_roar", pos, 0, 1.5) # first he draws back
	elif t < 1.55:
		u.rear_to = 0.0; u.bow_to = 1.0; u.crouch_to = .7; u.look_to = Vector2(clampf(angle_difference(face, yaw), -.9, .9), .1); u.jaw_to = 1.0 if t < 1.30 else 0.0; pos += Vector3(sin(face), 0, cos(face)) * dt * clampf((l - 10.0) * 2.2, 0.0, 15.0); if not struck and t > 1.10 and u.head_at().distance_to(h.global_position + Vector3(0, 1, 0)) < 4.8: struck = true; if h.hit(3, pos): Game.shake(.5)
	else: walk(dt, yaw, 0.0); if t > 2.4: become("stand")
## the tail goes round along the ground: jump
func sweep(dt: float, h: Player) -> void:
	u.fold_to = .9; spd = 0.0
	if t < .85:
		u.whip = lerpf(u.whip, -.9 * side, dt * 5); u.look_to = Vector2(-side * 1.1, 0); u.crouch_to = .55; u.ember_to = 1.4; if not struck and t > .1 and step < 4: struck = true; Game.hint("umbral_tail", "His tail! Jump!", 2.5) # he looks over his shoulder and winds the tail up
	elif t < 1.95:
		u.whip = lerpf(u.whip, 1.0 * side, dt * 7); turn_ = lerpf(turn_, side * 3.0 * (1.0 - smoothstep(1.55, 1.95, t)), 1.0 - exp(-dt * 8.0)); face = wrapf(face + turn_ * dt, -PI, PI); u.look_to = Vector2(side * .9, 0); if int(t * 30) % 6 == 0: Snd.at("sfx_swing_3", pos, 2, .5)
		for n in ["t4", "t5", "t6"]: var ta := u.at(n); var dd := Vector2(ta.x - h.global_position.x, ta.z - h.global_position.z).length(); if dd < 3.4 and h.global_position.y - floor_(h.global_position) < .9: h.hit(2.5, pos)
		var te := u.at("t5"); for i in 2: Game.fx.put(0, Vector3(te.x, floor_(te) + .3, te.z), Vector3(0, 1.5, 0), .6, 2.4, .7, Color(.5, .47, .48, .5), 0, 0, 1)
	else: var d := h.global_position - pos; walk(dt, atan2(d.x, d.z), 0.0); if t > 2.9: become("stand")
func gdraw(dt: float, h: Player) -> void:
	var d := h.global_position - pos; walk(dt, atan2(d.x, d.z), 0.0); u.fold_to = .5; u.throat_to = .5 + minf(t, 1.0); u.jaw_to = .42; u.look_to = Vector2(clampf(angle_difference(face, atan2(d.x, d.z)), -.8, .8), 0); suck(dt); if t > [2.6, 2.5, 2.4, 2.4][mini(round_, 3)] + (.8 if dry else 0.0): dry = false; become("gfire"); aimv = (target() - u.muzzle()).normalized(); Snd.at("sfx_dragon_fire", pos, 8)
func gfire(dt: float, h: Player) -> void: var d := h.global_position - pos; walk(dt, atan2(d.x, d.z), 0.0); u.fold_to = .5; u.crouch_to = .35; breathe(dt, h, .46); if t > 2.6: become("stand")
func reset() -> void:
	become("perch"); rising = -1.0; on = false; Game.foes.erase(self); pos = perch; face = 0.0; vel = Vector3.ZERO; hp = HP; spd = 0.0; turn_ = 0.0; u.rear_to = 0.0; u.fly_to = 0.0; u.fly = 0.0; u.fold_to = 1.0; u.settle(); fires.clear(); dried(); chip = 0.0; deep = 0.0; Game.sky.forced = false; Game.sky.storm_to = .55; out = 0.0; t = -6.0; spots.clear()
# ---------------------------------------------------------------- the end of his quarrel
func beaten() -> void:
	if free: return
	hp = 0.0; free = true; on = false; busy = true; fires.clear(); become("beaten"); for k in ["fire_to", "flare_to", "tuck_to", "limp_to", "gear_to", "crouch_to", "bow_to", "push", "rear_to", "throw_to"]: u.set(k, 0.0)
	u.lie_to = 1.0; u.fly_to = 0.0; Game.foes.erase(self); Game.put("brother"); var h: Player = Game.hero; Game.slow(.2, .4); Game.hud.speak("", ""); await get_tree().create_timer(.8, false).timeout
	while is_instance_valid(Film.now) or Game.story.busy: await get_tree().process_frame
	if h.gone: return
	h.lock = true; h.velocity = Vector3.ZERO; var fr := h.global_position - pos; fr.y = 0; fr = fr.normalized(); face = atan2(fr.x, fr.z); var s := fr.cross(Vector3.UP); u.lie_to = 1.0; u.fold_to = .8; u.throat_to = .0; u.jaw_to = 0.0; u.look_to = Vector2.ZERO; var hp_ := pos + fr * 24.0; h.global_position = Vector3(hp_.x, floor_(hp_) + .05, hp_.z); h.face = face + PI; h.lastface = h.face; h.reset_physics_interpolation(); Game.hud.film_to = 1.0; Snd.music("", 2.0)
	var hd := func() -> Vector3: return u.head_at()
	shot(pos + fr * 31.0 + s * 10.0 + Vector3(0, 4.0, 0), pos + fr * 8.0 + Vector3(0, 4.0, 0), .6, 42.0, true); await get_tree().create_timer(1.6, false).timeout
	var q: Vector3 = hd.call(); shot(q + fr * 11.5 + s * 4.5 + Vector3(0, .9, 0), q + Vector3(0, .2, 0), .5, 34.0, true); await Game.story.say(["the_umbralith_6"]); h.lock = true
	# far away under the water his brother answers
	Snd.play("sfx_moralith", 2, .9); q = hd.call(); shot(q + fr * 10.0 - s * 7.0 + Vector3(0, 2.4, 0), q, .5, 36.0, true); await Game.story.say(["the_moralith_h7"]); h.lock = true
	var tw := create_tween(); tw.tween_property(u, "healed", 1.0, 4.0); Snd.play("sfx_restore_1", 3); Game.fx.bloom(pos, 22.0); Game.sky.forced = false; Game.sky.storm_to = .3; for i in 60: Game.fx.motes(pos + Vector3(randf_range(-6, 6), randf_range(0, 6), randf_range(-6, 6)), 1, Color(1, .8, .4), 1.0)
	shot(pos + fr * 36.0 - s * 15.0 + Vector3(0, 5.0, 0), pos + Vector3(0, 6.5, 0), .5, 44.0, true); u.lie_to = 0.0; u.fold_to = 1.0; await get_tree().create_timer(2.6, false).timeout; q = hd.call(); shot(q + fr * 13.0 + s * 3.0, q, .5, 34.0, true); await Game.story.say(["the_umbralith_7"]); h.lock = true
	# he opens his wings and goes down to the sea
	u.fold_to = 0.0; u.rear_to = .7; u.look_to = Vector2(0, -.3); await get_tree().create_timer(1.3, false).timeout; u.rear_to = 0.0; u.look_to = Vector2.ZERO; var tm := 0.0; var away := Vector3(-.75, 0, .66).normalized(); tv = Vector3.ZERO; shot(h.global_position - away * -3.0 + Vector3(2.5, 1.6, 3.0), pos + Vector3(0, 8, 0), 1.6, 52.0, false)
	while tm < 9.5:
		await get_tree().physics_frame; var dt := get_physics_process_delta_time(); tm += dt
		if tm < Flight.TOT: tv = Flight.takeoff(u, tm, dt, tv); pos += tv * dt; vel = tv; spd = Vector2(tv.x, tv.z).length(); climb_ = tv.y
		else: cruise(pos + away * 60.0 + Vector3(0, 7.0 if tm < 6.5 else -14.0, 0), 20.0, dt, .8)
		if tm < Flight.TOT and tm > 1.2: face += clampf(angle_difference(face, atan2(away.x, away.z)), -dt * .5, dt * .5)
		Game.cam.shot = [h.global_position + Vector3(2.5, 1.7, 3.4), pos + Vector3(0, 6, 0), 2.2, 46.0]
	Game.hud.film_to = 0.0; Game.hud.unreel(); Game.story.keep_shot = []; Game.cam.shot = []; h.lock = false; busy = false; here(false); h.hp = h.hpmax; Game.hud.pulse("life"); Snd.play("sfx_restore_1", 0); Game.hud.found("Two Brothers", "The Umbralith has heard the song again, and gone down to the deep where his brother waits. The tower stands empty.", "life"); Game.hud.goal(); Game.keep()
func shot(a: Vector3, b: Vector3, k: float, fov: float, cut: bool) -> void:
	a.y = maxf(a.y, World.h(a.x, a.z) + .8); var q := [a, b, k, fov]; Game.story.keep_shot = q; Game.cam.shot = q; if cut: Game.cam.position = a + (a - b) * .10; Game.cam.look_at(b); Game.cam.fov = fov + 3.0; Game.cam.reset_physics_interpolation()

extends Node
## What has happened, and the hands that move the world.
var main: Node3D; var flags := {}; var sea: Node3D; var sky: Node3D; var fx: Node3D; var hero: Player; var cam: Cam; var hud: Control; var story: Node; var foes: Array = []; var wild: Array = []; var things: Array = []; var folk := {}; var inside := false; var gems := 0; var stage := 0; var near = null; var stirs := []; var mode := "title"; var quality_rays := 1.0; var quality := 1.0; var grey := {}; var played := 0.0; var updrafts := []; var slowm := 0.0; var boat; var horse; var griffin
func water_mats() -> Array: return [sea.mat, sea.still, sea.run_, sea.ice] if sea else []
func flag(k: String) -> bool: return flags.has(k)
func num(k: String) -> int: return int(flags.get(k, 0))
func put(k: String, v = 1) -> void: flags[k] = v
func wet() -> bool: return sky and sky.storm > .5
func shake(v: float) -> void: if cam: cam.shk = maxf(cam.shk, v)
func rumble(v: float, s: float) -> void: Input.start_joy_vibration(0, v * .6, v, s); if OS.has_feature("mobile"): Input.vibrate_handheld(int(s * 120))
## a wall of wind runs out over the land from here (scripts/blast.gd)
func blast(p: Vector3, hard: float, far: float) -> void: if main and main.wall: main.wall.add(p, hard, far)
func stir(p: Vector3, r: float) -> void:
	stirs.push_front([p, r, 1.0]); if stirs.size() > 2: stirs.pop_back()
	if main and main.press: main.press.blow(p, r * 1.5, .85)
func updraft(p: Vector3) -> float:
	var o := 0.0; for u in updrafts: if Vector2(p.x - u[0].x, p.z - u[0].z).length() < u[1] and p.y < u[0].y + u[2]: o = maxf(o, 11.0)
	for u in thermals(p): var d := Vector2(p.x - u.x, p.z - u.z).length(); if d < 17.0 and p.y < u.y + 190.0: o = maxf(o, 7.5 * smoothstep(17.0, 9.0, d))
	return maxf(o, main.wrath.lift(p)) if main.wrath else o
## warm air that climbs out of the sunny land, always in the same places; leaves and light go up in it
func thermals(p: Vector3) -> Array:
	var o := []; if sky.night > .7 or sky.storm > .5: return o
	var c := Vector2i(floori(p.x / 230.0), floori(p.z / 230.0))
	for j in range(-1, 2):
		for i in range(-1, 2):
			var q := c + Vector2i(i, j); var a := absf(sin(q.x * 127.1 + q.y * 311.7) * 43758.5453); var b := absf(sin(q.x * 269.5 + q.y * 183.3) * 24634.6345); var v := World.on((q.x + .2 + .6 * fposmod(a, 1.0)) * 230.0, (q.y + .2 + .6 * fposmod(b, 1.0)) * 230.0); if v.y > 2.0: o.append(v)
	return o
func thermal_signs(p: Vector3, dt: float) -> void:
	for u in thermals(p):
		if Vector2(p.x - u.x, p.z - u.z).length() > 175.0 or randf() > dt * 26.0: continue
		var a := randf() * TAU; var r := randf_range(4.0, 13.0); var y := randf_range(0.0, 110.0); var c := Vector3(-sin(a), 0, cos(a)) * 5.0 + Vector3(0, 9.0, 0)
		if randf() < .5: fx.put(4, u + Vector3(cos(a) * r, y, sin(a) * r), c, .34, .30, 3.2, [Color(.95, .78, .30), Color(.62, .80, .32), Color(.95, .55, .25)][randi() % 3], -.5, randf_range(-5, 5), .1)
		else: fx.put(0, u + Vector3(cos(a) * r, y, sin(a) * r), c * 1.2, .8, 2.6, 2.8, Color(1, .96, .84, .20), 0, 0, .1)
func nearest_foe(p: Vector3, r: float, yaw: float) -> Node3D:
	var b: Node3D = null; var bd := 1e9; for f in foes: if is_instance_valid(f) and f.alive(): var d: Vector3 = f.global_position - p; var l := d.length(); if l < r + f.rad and absf(d.y) < 4: var a := absf(angle_difference(yaw, atan2(d.x, d.z))); if a < 1.9 or l < 1.8: if l + a * 1.4 < bd: bd = l + a * 1.4; b = f
	return b
## a blow sweeping round a point
func strike(who, p: Vector3, r: float, dmg: float, seen: Array, heavy: bool) -> void:
	var some := false
	for f in foes + wild: if is_instance_valid(f) and f.alive() and not seen.has(f): var c: Vector3 = f.heart(p) if f is Brother and f.u else f.global_position + Vector3(0, clampf(p.y - f.global_position.y, .2, f.high), 0); if c.distance_to(p) < r + f.rad: seen.append(f); some = true; if f.hurt(dmg * power(), who.global_position, heavy): fx.hit(p.lerp(c, .55), HUE.get(hero.arm, Color(.45, .9, 1)) if not heavy else Color(1, .74, .34), 1.0 if not heavy else 1.55, (f.global_position - who.global_position).normalized()); Snd.at("sfx_hit_%d" % (1 + randi() % 3), c, 0, randf_range(.9, 1.1)); shake(.16 if not heavy else .3); stop(.045 if not heavy else .09); rumble(.4 if not heavy else .8, .1)
	for t in things: if is_instance_valid(t) and not seen.has(t) and t.global_position.distance_to(p) < r + .5 and t != hero.carry: seen.append(t); var d: Vector3 = (t.global_position - who.global_position); d.y = .5; t.apply_central_impulse(d.normalized() * t.mass * (6.0 if heavy else 4.0)); t.knock(9.0 if heavy else 6.0); some = true; Snd.at("sfx_bonk", p, -6)
	if not seen.has("t"): seen.append("t"); for t in main.flora.trees(p, r * .85): if absf(t[0].y - p.y) < 3: seen.append(t[2]); shake_tree(t, heavy); if who == hero and main.lumber: main.lumber.hew(t, heavy)
	if who == hero and main.lumber and not seen.has("v"):
		for t in main.places.orchard(p, r * .85): seen.append("v"); var top: Vector3 = t[0] + Vector3(0, 5.2 * t[3], 0); stir(top, 2.6); fx.leaves(top, 14, t[4], 1.8); Snd.at("sfx_bush_1", t[0], -2); main.lumber.hew(t, heavy)
	stir(p, 1.3)
	if who == hero and main.wilds and not inside: main.wilds.struck(p, r)
	if who == hero and main.wrath and is_instance_valid(main.wrath.fire): main.wrath.fire.struck(p, r)
	if not seen.has("g") and World.under(p.x, p.z) in [0, 2] and p.y - World.h(p.x, p.z) < 1.5: seen.append("g"); fx.leaves(Vector3(p.x, World.h(p.x, p.z) + .3, p.z), 6, Color(.45, .72, .3), .5); Snd.play("sfx_grass_cut_%d" % (1 + randi() % 2), -12); if randf() < .07: main.drop(p, "gem")
const HUE := {"staff": Color(.40, .88, 1.0), "axe": Color(1, .80, .40), "blade": Color(1, .55, .22), "spear": Color(.36, 1, .84), "hammer": Color(.62, .80, 1), "tide": Color(.30, .86, 1.0)}
func power() -> float: return 1.0 + num("hone") * .35
var slowk := .08
## how high the water stands at this place: the sea, or the pool of the grotto in the kingdom below it
func sea_at(p: Vector3) -> float: return main.king.level() if main and main.king and p.y < -20.0 and main.king.held(p) else sea.height(p.x, p.z, sky.storm)
func stop(s: float) -> void: slowm = maxf(slowm, s); slowk = .08
func slow(k: float, s: float) -> void: slowm = s; slowk = k
func shake_tree(t: Array, hard: bool) -> void:
	var p: Vector3 = t[0]; var bush: bool = t[1] == "bush"; var top := p + Vector3(0, .6 if bush else 5.2 * t[3], 0); stir(top, 1.1 if bush else 2.6); Snd.at("sfx_bush_%d" % (1 + randi() % 2), p, -2); fx.leaves(top, 8 if bush else 16, t[4], .7 if bush else 1.8)
	if bush:
		if randf() < .3 and not flags.has("b%d" % t[2]): flags["b%d" % t[2]] = 1; main.drop(top, "gem")
		return
	Snd.at("sfx_bonk", p, -4, .8); var k := "t%d" % t[2]; if num(k) < 2 and randf() < (.75 if hard else .4) and t[1] != "dead": flags[k] = num(k) + 1; var kind := "coconut" if t[1] == "palm" else "apple" if str(t[1]).begins_with("oak") else ""; if kind: main.thing(kind, top + Vector3(randf_range(-1, 1), -.8, randf_range(-1, 1)))
func bump(who, n: Vector3) -> void:
	var p: Vector3 = who.global_position - n * .6; for t in main.flora.trees(p, 1.3): if t[1] != "bush": shake_tree(t, true); shake(.22); rumble(.5, .1); return
func drop(h: Player) -> void: var c = h.carry; h.carry = null; h.throwt = -1; if c and is_instance_valid(c): var f := Vector3(sin(h.face), 0, cos(h.face)); c.global_position = h.global_position + f * (.4 + Thing.K[c.kind][0]) + Vector3(0, Thing.K[c.kind][0] + .06, 0); c.reset_physics_interpolation(); c.let_go(Vector3.ZERO)
func hurl(h: Player) -> void:
	var c = h.carry; h.carry = null; if not is_instance_valid(c): return
	var f := Vector3(sin(h.face), 0, cos(h.face)); var v = f * (15.0 - c.heavy * 4.0) + Vector3(0, 4.4, 0); var b := nearest_foe(h.global_position, 17, h.face); if b: var d: Vector3 = b.global_position + Vector3(0, b.high * .5, 0) - c.global_position; var t := clampf(Vector2(d.x, d.z).length() / 14.0, .12, 1.3); v = d / t + Vector3(0, 4.9 * t, 0)
	c.let_go(v); c.flung = 2.0; Snd.play("sfx_swing_3", -3, .9); if c.heavy > .5: Snd.play("vo_attack_%d" % (1 + randi() % 4), -5)
func fallen() -> void: story.fallen()
func _physics_process(dt: float) -> void:
	for s in stirs: s[2] -= dt * 2.6
	stirs = stirs.filter(func(s): return s[2] > 0); for i in 2: var s = stirs[i] if i < stirs.size() else null; RenderingServer.global_shader_parameter_set("stir%d" % i, Vector4(s[0].x, s[0].y, s[0].z, s[1] * s[2]) if s else Vector4(0, -999, 0, 0))
func _process(dt: float) -> void:
	Keys.fade(dt)
	if slowm > 0: slowm -= dt / maxf(Engine.time_scale, .01); Engine.time_scale = slowk if slowm > 0 else 1.0
	elif Engine.time_scale != 1.0 and mode == "play": Engine.time_scale = 1.0
	if mode != "play" or not hero: return
	fly_bolts(dt)
	if hero.is_on_floor() and hero.global_position.y > .8 and not inside: shore = hero.global_position
	if hero.lock or hero.gone or inside: return
	for q in [["spark", spark], ["weapon", next_arm], ["call", call_horse]]: if Keys.hit(q[0]): Keys.eat(q[0]); q[1].call()
	if Keys.hit("lock"): Keys.eat("lock"); cam.look_for()

func hint(k: String, x: String, s := 5.0) -> void: if not flag("h_" + k): put("h_" + k); hud.toast(x, s)
func keep() -> void:
	if mode != "play" or inside and stage < 1: return
	var p = hero.safe if hero.st != "ground" else hero.global_position
	if hero.mount and not hero.mount.flying(): p = hero.mount.global_position
	elif hero.mount: p = World.on(hero.mount.global_position.x, hero.mount.global_position.z)
	if hero.boat or World.h(p.x, p.z) < -.6 and p.y < .5: p = shore if shore != Vector3.ZERO else World.on(-66, 1434)
	var d := {"f": flags, "stage": stage, "gems": gems, "hp": hero.hp, "max": hero.hpmax, "wind": hero.windmax, "p": [p.x, p.y, p.z], "hour": sky.hour, "arm": hero.arm, "in": inside, "played": played, "boat": [boat.global_position.x, boat.global_position.z, boat.face]}; var f := FileAccess.open("user://save.json", FileAccess.WRITE); f.store_string(JSON.stringify(d))
## a tale that was finished before its last chapters were written may be finished once more
func again_() -> void:
	if flag("done") and not flag("fin2"):
		for k in ["done", "bossmet", "camp_maestro", "mercy", "good_maestro", "said_edran"]: flags.erase(k)
		stage = 13; newtale = true
var newtale := false
func has_save() -> bool: return FileAccess.file_exists("user://save.json")
func restore() -> bool:
	var d = JSON.parse_string(FileAccess.get_file_as_string("user://save.json")); if not d is Dictionary: return false
	flags = d.f; stage = int(d.stage); again_(); if flag("passed") and not flag("arm_tide"): put("arm_tide") # older games: the giver had not yet given it
	gems = int(d.gems); hero.hpmax = d.max; hero.hp = maxf(4, d.hp); hero.windmax = d.wind; hero.arm = d.arm; sky.hour = d.hour; main.pits.agree(); played = d.played; boat.global_position = Vector3(d.boat[0], 0, d.boat[1]); boat.face = d.boat[2]; put_hero(Vector3(d.p[0], d.p[1] + .2, d.p[2]) if not d.in else World.on(-150, 1352, .3)); story.place(); story.resume(); return true
## lets go of whatever carries him or he carries
func dismount() -> void:
	if hero.mount and is_instance_valid(hero.mount):
		var m = hero.mount
		m.freed()
		if m.wing:
			var q := World.on(m.global_position.x, m.global_position.z); if q.y < .5: q = m.home
			m.global_position = q; m.goal = q; m.reset_physics_interpolation()
	if hero.boat and is_instance_valid(hero.boat): hero.boat.left()
	if hero.carry: drop(hero)
	hero.mount = null; hero.boat = null; hero.carry = null
func put_hero(p: Vector3) -> void: dismount(); hero.velocity = Vector3.ZERO; hero.global_position = p; hero.safe = p; hero.go("air"); hero.mantle = -1; hero.reset_physics_interpolation(); main.settle(p); if main.places: main.places.firm(p)
func wake_up() -> void:
	inside = false; main.life.quest.erase("door"); hero.lock = false
	var b := World.on(-196, 1304, .4); var bd := 9e9; for s in main.places.shrines: if flag("shr_" + s[0]): var d: float = s[1].distance_to(hero.global_position) + (1e6 if main.watch.closed(s[1]) else 0.0); if d < bd: bd = d; b = main.places.landing(s[1])
	hero.gone = false; hero.hp = maxf(hero.hp, maxf(6, hero.hpmax * .6)); hero.inv = 3; put_hero(World.on(b.x, b.z, .4))
	for f in foes:
		if not is_instance_valid(f): continue
		var was_on: bool = f.on; f.on = false
		if f.alive(): if f.boss and was_on: put("tries_" + f.kind, num("tries_" + f.kind) + 1)
		if f.alive(): f.hp = f.mx * (worn(f.kind) if f.boss else 1.0); f.st = "back"
		if f.body: f.body.glow = Color.BLACK
		if f is Brother: f.reset.call_deferred()
	hero.hp = maxf(hero.hp, hero.hpmax * .6); hud.toast("The song carried you home.")
## a great one who has beaten him before is not quite as fresh the next time: each try a little shorter
func worn(k: String) -> float: return 1.0 - minf(.36, .12 * num("tries_" + k))
func call_horse() -> void:
	if not flag("darach") or hero.mount or hero.boat or inside: return
	Snd.play("sfx_echo", -2, 1.3); var a := cam.yaw + randf_range(-.6, .6); if horse.global_position.distance_to(hero.global_position) > 60: var p = hero.global_position + Vector3(sin(a), 0, cos(a)) * 38; horse.global_position = World.on(p.x, p.z)
	horse.called = true; Snd.at("sfx_horse", horse.global_position, 2)
func arms() -> Array:
	var o := ["staff"] if flag("staff") else []; for k in ["axe", "blade", "spear", "hammer", "tide"]: if flag("arm_" + k): o.append(k)
	return o
const ARMNAME := {"staff": "Teodor's Staff", "axe": "The Woodsong Axe", "blade": "The Dawn Blade", "spear": "The Heron Spear", "hammer": "The Thunder Maul", "tide": "The Tidelance"}
func next_arm() -> void: var A := arms(); if A.size() > 1: hero.arm = A[(A.find(hero.arm) + 1) % A.size()]; hero.fightt = 3; Snd.play("sfx_arm", -4); hud.toast(ARMNAME[hero.arm], 1.4); hint("gr_" + hero.arm, Keys.say("Hold {attack}, wait for the glint, and let go: %s." % Special.NAME[hero.arm]), 5)
var bolts := []; var shore := Vector3.ZERO
func spark() -> void: # the shepherd's sling: twice round above his head, and away
	if not flag("spark") or hero.sparkcd > 0 or hero.carry or hero.boat or hero.mount and not main.brother.mark() or hero.st in ["climb", "swim"]: return
	var sky_: bool = hero.st in ["air", "glide", "attack"] and hero.aloft(); if hero.st == "glide" and not main.brother.mark(): hero.fold_wings() # a sling wants both hands
	if sky_ and hero.st == "air": hero.hang_t = .75
	hero.sparkcd = .72; hero.fightt = 4; var f: Node3D = main.brother if main.brother.mark() else hero.sky_foe(34.0) if sky_ else nearest_foe(hero.global_position, 26, hero.face); if f: var d = f.global_position - hero.global_position; hero.face = atan2(d.x, d.z)
	hero.body.play("cast", .06, 2.2, .7); Snd.play("sfx_sling", 0); var s := Sling.new(); s.f = f; add_child(s)
func loose(p: Vector3, f: Node3D) -> void:
	var v := Vector3(sin(hero.face), .06, cos(hero.face)) * 31.0; if is_instance_valid(f): v = (f.aim() - p).normalized() * 52.0 if f is Brother else (f.global_position + Vector3(0, f.high * .6, 0) - p).normalized() * 31.0
	var m := Kit.node("rock0", p, 0, .085) if Kit.M.has("rock0") else Node3D.new(); main.add_child(m); m.global_position = p; bolts.append([p, v, 0.0, m, f if f is Brother else null]); fx.dust(p, 2)
func fly_bolts(dt: float) -> void:
	for b in bolts.duplicate():
		b[2] += dt; b[1].y -= dt * 5.0; if b[4] and is_instance_valid(b[4]) and b[4].u: b[1] = b[1].lerp((b[4].aim() - b[0]).normalized() * 52.0, minf(1.0, dt * 9.0))
		b[0] += b[1] * dt; b[3].global_position = b[0]; b[3].rotation += Vector3(17, 9, 5) * dt; fx.put(0, b[0], b[1] * .04, .10, .26, .26, Color(.9, .92, .95, .30), 0, 0, 1.0); var hit_ := false
		if b[4] and is_instance_valid(b[4]) and b[4].alive() and b[4].aim().distance_to(b[0]) < 1.9: hit_ = b[4].stone(b[0])
		for f in foes + wild.filter(func(w): return not w.on): if is_instance_valid(f) and f.alive() and not f is Brother and (f.global_position + Vector3(0, f.high * .5, 0)).distance_to(b[0]) < f.rad + .7: f.hurt(1.5 * power(), hero.global_position, false); hit_ = true
		if hit_ or b[2] > 1.6 or b[0].y < World.h(b[0].x, b[0].z): bolts.erase(b); b[3].queue_free(); fx.chips(b[0], 7, Color(.62, .64, .68)); fx.dust(b[0], 3); Snd.at("sfx_hit_2" if hit_ else "sfx_bonk", b[0], -3 if hit_ else -9, 1.25)
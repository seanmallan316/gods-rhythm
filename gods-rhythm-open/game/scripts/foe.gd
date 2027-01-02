class_name Foe extends CharacterBody3D
## The silenced. They are not killed; struck in time, they remember their song.
const K := {"husk": [1.75, 5.0, 3.3, 1.0, 15.0, 2.0], "sentry": [2.0, 9.0, 4.4, 2.0, 19.0, 2.3], "warden": [2.9, 34.0, 3.2, 2.0, 26.0, 3.2], "wisp": [1.1, 3.0, 4.0, 1.0, 20.0, 9.0], "maestro": [3.1, 60.0, 3.0, 1.5, 60.0, 14.0]}  # height, life, pace, harm, sight, reach
var kind := "husk"; var body: Body; var hp := 5.0; var mx := 5.0; var st := "idle"; var t := 0.0; var face := 0.0; var home := Vector3.ZERO; var goal := Vector3.ZERO; var high := 1.7; var rad := .45; var cd := 0.0; var free := false; var camp := ""; var struck := false; var fl := 0.0; var boss := false; var mesh: MeshInstance3D; var wmat: ShaderMaterial; var orbs := []; var phase := 0; var stagger := 0.0; var hold := 0.0; var boss_name := ""; var on := false; var clip := ""; var hum := randf() * 9; var sway := 0.0; var side := 0.0; var turn_t := 0.0; var stun := 0.0; var bold := 0.0; var backt := 0.0; var lastret := -1
static func make(k: String, p: Vector3, camp_ := "") -> Foe:
	var f: Foe = load("res://scripts/%s.gd" % k).new() if k in ["warden", "maestro"] else Foe.new(); f.kind = k; f.camp = camp_; var q: Array = K[k]; f.high = q[0]; f.mx = q[1]; f.hp = q[1]; f.home = p; f.goal = p; f.position = p + Vector3(0, .2, 0); f.face = randf() * TAU; f.boss = k in ["warden", "maestro"]; f.boss_name = {"warden": "The Grey Warden", "maestro": "The Maestro"}.get(k, ""); f.rad = .45 if not f.boss else .8; f.collision_layer = 16; f.collision_mask = 1 | 2 | 8 | 4 | 16; var c := CollisionShape3D.new(); var s := CapsuleShape3D.new(); s.radius = f.rad * .8; s.height = maxf(f.high * .95, f.rad * 1.7); c.shape = s; c.position.y = s.height * .5 + .03; f.add_child(c); f.floor_snap_length = .5; f.floor_max_angle = deg_to_rad(52)
	if k == "wisp": var m: Node3D = (load("res://people/wisp.glb") as PackedScene).instantiate(); f.add_child(m); f.mesh = m.find_children("*", "MeshInstance3D", true, false)[0]; f.wmat = ShaderMaterial.new(); f.wmat.shader = load("res://shaders/person.gdshader"); f.wmat.set_shader_parameter("tex", (f.mesh.mesh.surface_get_material(0) as BaseMaterial3D).albedo_texture); f.wmat.set_shader_parameter("grey", .55); f.mesh.material_override = f.wmat; m.scale = Vector3.ONE * 1.3 / f.mesh.mesh.get_aabb().size.y; m.position.y = .55
	else: f.body = Body.make(k, f.high); f.body.nm = "The Maestro" if k == "maestro" else ""; f.add_child(f.body); f.body.grey = .62; for m in f.body.mats: m.set_shader_parameter("wild", .8)
	return f
func _ready() -> void: Game.foes.append(self)
## no more than two at a time come at him
func my_turn() -> bool:
	var n := 0
	for f in Game.foes: if is_instance_valid(f) and f != self and f.alive() and f.st == "strike": n += 1
	return n < (2 if Game.stage > 5 else 1)
func alive() -> bool: return not free and hp > 0
var track: Track
func say(c: String, fade := .2, sp := 1.0, from := -1.0) -> void: if body: body.play(c, fade, sp, from)
func hurt(n: float, from: Vector3, heavy: bool) -> bool:
	if not alive(): return false
	if kind == "sentry" and st in ["chase", "guard"] and not heavy and randf() < .4: Snd.at("sfx_shield_1", global_position, 0); Game.fx.sparks(global_position + Vector3(0, 1.2, 0), 8, Color(1, .9, .6)); cd = minf(cd, .2); return false
	hp -= n; fl = 1.0; on = true; stagger += n; var d := global_position - from; d.y = 0; velocity = d.normalized() * (7.0 if heavy else 4.0) * (.25 if boss else 1.0); if body: body.flash = 1
	Snd.at("husk_hurt", global_position, -4, .7 if boss else randf_range(.9, 1.15)); if hp <= 0: release(); return true
	if boss and stagger <= 9 or bold > 0: return true
	stagger = 0; if body: body.glow = Color.BLACK
	if not boss and stun > 2.4: stun = 0; cd = 0; bold = 2.2; st = "chase"; t = 0; Game.fx.puff(global_position); return true   # he has had enough: this one strikes back
	if not boss or stagger == 0: stun += 1.0; st = "hurt"; t = 0; say("hit", .05, 1.7, .2)
	return true
func release() -> void:
	free = true; st = "free"; t = 0; collision_layer = 0; collision_mask = 1 | 2 | 8; velocity = Vector3.ZERO; Snd.at("husk_freed", global_position, 0); for i in 2 + int(boss) * 8: Game.main.drop(global_position + Vector3(0, 1, 0), "gem")
	if randf() < .35 or boss: Game.main.drop(global_position + Vector3(0, 1, 0), "heart")
	for o in orbs: if is_instance_valid(o[0]): o[0].queue_free()
	orbs.clear(); say("freed", .5, 1.0); if body: for m in body.mats: m.set_shader_parameter("wild", 0.0)
	Turn.of(self); if kind != "maestro": turn.begin() # his own is told in the tale (story.gd)
	Game.story.freed(self)
var turn: Turn; var bird: Node3D; var waved := false
## one who was freed here before
func restored() -> void: free = true; st = "free"; hp = 0; collision_layer = 0; collision_mask = 1 | 2 | 8; Turn.of(self); turn.at_once(); goal = position; cd = randf_range(1, 6)
func see() -> bool:
	var h: Player = Game.hero; if h.gone or h.lock or Game.inside: return false
	var d := global_position.distance_to(h.global_position); var r: float = K[kind][4] * (1.5 if on else 1.0) * (.55 if Keys.move().length() < .5 and not on else 1.0); return d < r and h.global_position.distance_to(home) < r * 2.4
func reach_hit(r: float, arc := .3, dmg := -1.0) -> void: var h: Player = Game.hero; var d = h.global_position - global_position; if Vector2(d.x, d.z).length() < r and absf(d.y) < high and Vector2(d.x, d.z).normalized().dot(Vector2(sin(face), cos(face))) > arc: if h.hit(K[kind][3] if dmg < 0 else dmg, global_position): struck = true
func _physics_process(dt: float) -> void:
	var h: Player = Game.hero; var to = h.global_position - global_position; var d := Vector2(to.x, to.z).length(); if d > 110 and not boss: return
	t += dt; cd = maxf(0, cd - dt); fl = maxf(0, fl - dt * 5); stagger = maxf(0, stagger - dt * 1.5); if kind == "wisp": wisp(dt, h, to, d); return
	if free: wake(dt, h, d); return
	if hold > 0.0: hold -= dt; face = lerp_angle(face, atan2(to.x, to.z), dt * 6); body.rotation.y = face; if hold <= 0.0: st = "chase"; t = 0.0
	if hold > 0.0: return
	var sp := 0.0; var pace: float = K[kind][2]; var yaw := atan2(to.x, to.z); var R: float = K[kind][5] + rad
	if st == "chase" and d < Track.FARTH and not h.aloft(): # a wall between them? Then round it
		if track == null: track = Track.new(self)
		var wp := track.to(h.global_position, dt); if track.at < track.way.size(): yaw = atan2(wp.x - global_position.x, wp.z - global_position.z); d = maxf(d, R * 1.3)
	sway = 0.0; stun = maxf(0, stun - dt * .5); bold = maxf(0, bold - dt); turn_t -= dt
	match st:
		"idle":
			if see(): Film.meet(self); st = "notice"; t = 0; on = true; Snd.at("husk_alert" if kind != "warden" else "warden_roar_1", global_position, 0); say("scream" if kind == "husk" else "idle", .15, 1.6)
			elif t > 3.5 and randf() < dt * .4: goal = home + Vector3(randf_range(-6, 6), 0, randf_range(-6, 6)); st = "wander"; t = 0
			else: say("idle", .4)
		"wander":
			var q := goal - global_position; q.y = 0
			if q.length() < .7 or t > 7: st = "idle"; t = 0
			else: face = lerp_angle(face, atan2(q.x, q.z), dt * 3); sp = 1.1; say("walk2" if kind == "husk" else "walk", .3, 1.0)
			if see(): st = "notice"; t = 0; on = true
		"notice": face = lerp_angle(face, yaw, dt * 7); if t > (.7 if kind == "husk" else .5): st = "chase"; t = 0
		"chase":
			if d > 3.5 and not Game.flag("met_" + kind): Film.meet(self)
			face = lerp_angle(face, yaw, dt * 6)
			if not see() and t > 2: st = "back"; on = false
			elif d < R * .85 and cd <= 0 and absf(to.y) < 2.5 and my_turn(): st = "strike"; turn_t = 3.0; t = 0; struck = false; clip = pick(); say(clip, .12, spd(clip), 0.0); Snd.at("husk_windup", global_position, -3, .7 if boss else 1.0)
			elif d < R * 1.25 and (cd > 0 or not my_turn()): # waiting: circles him, never standing like a post
				side += dt * (1.0 if hum > 4.5 else -1.0); sway = 1.5 * signf(hum - 4.5); sp = -1.3 if d < R * .75 else .5 if d > R * 1.1 else 0.0; say("walk", .2, .95)
			else: var run := d > 5 or boss and d > 7; sp = pace * (1.35 if run else .6); say("run" if run else "walk", .2, sp / (3.6 if run else 1.4) / maxf(high / 1.75, .7))
		"strike": strike(dt, h, yaw, d)
		"hurt": if t > .36: st = "chase"; t = 0; cd = maxf(cd, .12)
		"back":
			var q := home - global_position; q.y = 0; face = lerp_angle(face, atan2(q.x, q.z), dt * 5); sp = pace * .7; say("walk", .3, 1.5); hp = minf(mx, hp + dt * 2); if q.length() < 2: st = "idle"; t = 0; backt = 0
			backt += dt; if backt > 12.0 and d > 40.0: global_position = World.on(home.x, home.z, .2); backt = 0; st = "idle"; reset_physics_interpolation()
			if see(): st = "chase"; t = 0
	var f := Vector3(sin(face), 0, cos(face)); var v := f * sp + Vector3(f.z, 0, -f.x) * sway; velocity.x = lerpf(velocity.x, v.x, 1 - exp(-dt * 9)); velocity.z = lerpf(velocity.z, v.z, 1 - exp(-dt * 9)); velocity.y = velocity.y - 20 * dt if not is_on_floor() else -1.0; move_and_slide(); body.rotation.y = face
	if sp > 0 and is_on_wall() and is_on_floor() and (d < 25 or st == "back") and randf() < dt * 3: velocity.y = 6.5
	var gy := World.h(global_position.x, global_position.z); if global_position.y < gy - 1.5: global_position.y = gy + .3
	if gy < -1.2: hp -= 0; global_position = global_position.move_toward(home, dt * 6)
func pick() -> String:
	if kind == "warden": return ["attack", "chop", "slam"][randi() % 3]
	if kind == "maestro": return ["cast", "cast2"][randi() % 2]
	return "attack"
func spd(c: String) -> float: return {"attack": 1.15, "slam": 1.1, "chop": 2.3, "cast": 1.0, "cast2": 1.0}.get(c, 1.0) if kind != "husk" else 1.25
const HITS := {"husk/attack": [.34, .47, 1.0], "sentry/attack": [.24, .36, .8], "warden/attack": [.72, .90, 1.0], "warden/chop": [.55, .64, .80], "warden/slam": [.55, .68, 1.0], "maestro/cast": [.26, .36, .95], "maestro/cast2": [.42, .52, .95]}
func strike(dt: float, h: Player, yaw: float, d: float) -> void:
	var q: Array = HITS[kind + "/" + clip]; var L := body.length(clip) / spd(clip); var k := t / L
	if k < q[0]: face = lerp_angle(face, yaw, dt * 5); body.glow = Color(1, .2, .15) * smoothstep(.0, q[0], k)
	else: body.glow = Color.BLACK
	if k > q[0] and k < q[1]:
		if kind == "maestro":
			if not struck:
				struck = true
				if clip == "cast2" and hp < mx * .7: wave_ring(h)
				else: volley(h)
		elif clip == "slam":
			if not struck: struck = true; Game.fx.slam(global_position + Vector3(sin(face), 0, cos(face)) * 1.6, 6.5); Game.shake(.6); Snd.at("sfx_slam", global_position, 4); if d < 6.5 and h.is_on_floor(): h.hit(3, global_position)
		else: velocity += Vector3(sin(face), 0, cos(face)) * dt * (26 if kind != "sentry" else 50); if not struck: reach_hit(K[kind][5] + rad)
	if k > q[2] * .97: st = "chase"; t = 0; cd = randf_range(.9, 2.0) if not boss else randf_range(.5, 1.3) * (1.0 if hp > mx * .5 else .6)
## a ring of silence that rolls out along the ground: jump over it
func wave_ring(h: Player) -> void:
	var p := global_position + Vector3(0, .15, 0); Game.fx.slam(p, 5.0); Snd.at("sfx_organ", p, 2, .7); var r := 1.0; var done := false
	while r < 15.0:
		await get_tree().physics_frame; if free or not is_inside_tree(): return
		r += 9.0 / 60.0; Game.fx.put(2, p + Vector3(0, .1, 0), Vector3.ZERO, r * 2.0, r * 2.0 + .3, .10, Color(.62, .34, 1.0, .9)); var d := Vector2(h.global_position.x - p.x, h.global_position.z - p.z).length()
		if not done and absf(d - r) < .45 and h.global_position.y - p.y < .75 and h.global_position.y - p.y > -2.0: if h.hit(2, p): done = true
func blink_away(h: Player) -> void:
	Game.fx.hit(global_position + Vector3(0, high * .5, 0), Color(.6, .3, 1), 2.0); var a := atan2(home.x - h.global_position.x, home.z - h.global_position.z) + randf_range(-.8, .8); var q = h.global_position + Vector3(sin(a), 0, cos(a)) * 9.0; if Vector2(q.x - home.x, q.z - home.z).length() > 16.0: q = home
	global_position = Vector3(q.x, Game.main.life.ground(q.x, q.z) + .1, q.z); reset_physics_interpolation(); Game.fx.hit(global_position + Vector3(0, high * .5, 0), Color(.6, .3, 1), 2.0); Snd.at("sfx_wisp_orb_1", global_position, 2, .6)
func volley(h: Player) -> void: var n := 5 if hp < mx * .5 else 3; Snd.at("sfx_organ", global_position, 0); for i in n: orb(global_position + Vector3(0, high * .75, 0), (h.global_position + Vector3(0, .9, 0) - global_position - Vector3(0, high * .75, 0)).normalized().rotated(Vector3.UP, (i - (n - 1) * .5) * .22) * 12.0)
func orb(p: Vector3, v: Vector3) -> void:
	var o := MeshInstance3D.new(); var s := QuadMesh.new(); s.size = Vector2(1.3, 1.3); o.mesh = s; var m := Kit.sm("orb"); m.set_shader_parameter("hue", Color(.62, .30, 1.0)); o.material_override = m; o.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF; get_parent().add_child(o); o.global_position = p; Snd.at("sfx_wisp_orb_1", p, -4); var life := [0.0, v, false]; orbs.append([o, life])
func fly_orbs(dt: float, h: Player) -> void:
	for q in orbs.duplicate():
		var o: MeshInstance3D = q[0]; var L: Array = q[1]; L[0] += dt; o.global_position += L[1] * dt; if randf() < .5: Game.fx.motes(o.global_position, 1, Color(.7, .4, 1), .1)
		var done: bool = L[0] > 4 or o.global_position.y < World.h(o.global_position.x, o.global_position.z)
		if not L[2] and h.st == "attack" and h.swt < .6 and (lastret != h.swings or not boss) and o.global_position.distance_to(h.global_position + Vector3(0, 1, 0)) < 2.3:
			lastret = h.swings; if L.size() > 3 and not L[3]: Snd.play("sfx_parry", -6, .7); Game.fx.hit(o.global_position, Color(.6, .3, 1), .9); o.queue_free(); orbs.erase(q); continue
			L[2] = true; L[1] = (global_position + Vector3(0, high * .6, 0) - o.global_position).normalized() * 22; L[0] = 0; Snd.play("sfx_parry", 0); Game.stop(.06)
		elif not L[2] and o.global_position.distance_to(h.global_position + Vector3(0, .9, 0)) < .75:
			if h.hit(K[kind][3], o.global_position): done = true
		elif L[2] and o.global_position.distance_to(global_position + Vector3(0, high * .6, 0)) < 1.4: noted(h); done = true
		if not done and not get_world_3d().direct_space_state.intersect_ray(PhysicsRayQueryParameters3D.create(o.global_position - L[1] * dt * 1.5, o.global_position, 8)).is_empty(): done = true
		if done: Game.fx.hit(o.global_position, Color(.8, .5, 1), .8); o.queue_free(); orbs.erase(q)
func noted(h: Player) -> void: hurt(4, h.global_position, true)
func _process(dt: float) -> void: if orbs: fly_orbs(dt, Game.hero)
func wisp(dt: float, h: Player, to: Vector3, d: float) -> void:
	hum += dt; var g := maxf(World.h(global_position.x, global_position.z), 0)
	if free: # the songbird circles over the place and sings
		if turn: velocity = velocity.lerp(Vector3.ZERO, 1 - exp(-dt * 4)); move_and_slide(); if bird: turn.bm.set_shader_parameter("beat", hum * 17.0); bird.rotation = Vector3(.25, atan2(to.x, to.z), 0)
		if turn: wmat.set_shader_parameter("flash", 0.0); get_child(1).rotation = Vector3(0, atan2(to.x, to.z), 0); return
		if d > 130.0: Game.foes.erase(self); queue_free(); return
		var r := 5.0 + 2.5 * sin(hum * .31); var w := home + Vector3(cos(hum * .55) * r, 3.6 + sin(hum * .9) * 1.3, sin(hum * .55) * r); w.y = maxf(w.y, g + 2.2); velocity = velocity.lerp((w - global_position).limit_length(5.0), 1 - exp(-dt * 2.4)); move_and_slide(); face = lerp_angle(face, atan2(velocity.x, velocity.z), dt * 5); bird.rotation = Vector3(.85 - velocity.y * .12, face, clampf(angle_difference(bird.rotation.y, atan2(velocity.x, velocity.z)) * -.8, -.6, .6)); (bird.find_children("*", "MeshInstance3D", true, false)[0] as MeshInstance3D).material_override.set_shader_parameter("beat", hum * 14.0); cd -= dt; if cd < 0.0: cd = randf_range(6, 15); Snd.at("sfx_songbird", global_position, -5, randf_range(.92, 1.12)); Game.fx.motes(global_position + Vector3(0, .6, 0), 5, Color(1, .88, .5), .3)
		return
	var goal2 := home + Vector3(sin(hum * .5) * 4, 2.4 + sin(hum * 1.3) * .4, cos(hum * .4) * 4); if see(): goal2 = h.global_position - to.normalized() * 8 + Vector3(sin(hum) * 3, 2.7, cos(hum * .8) * 3); cd -= dt * .4; if cd <= 0: cd = 2.6; orb(global_position + Vector3(0, .6, 0), (h.global_position + Vector3(0, .9, 0) - global_position - Vector3(0, .6, 0)).normalized() * 9.5)
	goal2.y = maxf(goal2.y, g + 1.2) - 1.0; velocity = velocity.lerp((goal2 - global_position).limit_length(4.0), 1 - exp(-dt * 2)); move_and_slide(); face = lerp_angle(face, atan2(to.x, to.z), dt * 4); get_child(1).rotation = Vector3(sin(hum * 1.7) * .1, face, sin(hum * 1.1) * .12); wmat.set_shader_parameter("flash", fl)
## freed: he looks about, thanks with a wave, and stays near the place where he found himself again
func wake(dt: float, h: Player, d: float) -> void:
	velocity = Vector3(0, velocity.y - 20 * dt, 0); if turn or boss and t < 1.0: move_and_slide(); if body: body.rotation.y = face
	if turn: return
	if d > 130.0: Game.foes.erase(self); queue_free(); return
	var to := h.global_position - global_position; body.grey = 0.0; body.glow = Color.BLACK; cd -= dt; var w := 0.0; var q := goal - global_position; q.y = 0
	if d < 4.2 and not h.lock:
		face = lerp_angle(face, atan2(to.x, to.z), 1 - exp(-dt * 4)); goal = global_position; cd = maxf(cd, 1.5); if not waved and d < 4.0: waved = true; hold = 2.6
	elif cd < 0.0 and q.length() < .6:
		goal = home + Vector3(randf_range(-7, 7), 0, randf_range(-7, 7)); cd = randf_range(3, 9) if randf() < .6 else 0.0; if World.h(goal.x, goal.z) < .6: goal = global_position
	elif cd < 0.0: w = 1.25; face = lerp_angle(face, atan2(q.x, q.z), 1 - exp(-dt * 4)); stun += dt; if stun > 9.0 or is_on_wall() and stun > 1.0: stun = 0.0; goal = global_position; cd = 2.0
	if w == 0.0: stun = 0.0
	hold = maxf(0.0, hold - dt); velocity.x = sin(face) * w; velocity.z = cos(face) * w; move_and_slide(); body.rotation.y = face; body.play("walk" if w > 0.0 else "wave" if hold > 0.0 and body.has("wave") else "cheer" if body.has("cheer") and fmod(hum + t, 26.0) < 4.5 and d > 6.0 else "idle", .35, .9 if w > 0.0 else 1.0)
	body.gaze_to = Vector2(clampf(angle_difference(face, atan2(to.x, to.z)), -.7, .7), 0) if d < 7.0 else Vector2.ZERO

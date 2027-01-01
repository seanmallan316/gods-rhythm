class_name Warden extends Foe
## The Grey Warden. His armour turns every blow. But between his shoulders it has burst, and when his weapon sticks in the earth, or he stumbles past one who rolled away in time, he shows his back.
var spot: Weak; var open := 0.0; var left := 0.0; var glanced := 0; var round_ := 0; var step := 0; var rush := Vector3.ZERO; var rusht := 0.0; var deep := false; var twice := false; var say_t := 0.0
const PART := .21 # so much of his life one opening can take
func _ready() -> void: super(); spot = Weak.make(Color(1.0, .58, .16), .78); add_child(spot)
func back_at() -> Vector3: return body.bone("Spine") + Vector3(-sin(face), .05, -cos(face)) * .56
func _process(dt: float) -> void:
	super(dt); if spot == null: return
	if free: spot.queue_free(); spot = null; return
	var b := body.bone("Spine"); var f := Vector3(sin(face), 0, cos(face)); spot.global_position = b - f * .58 + Vector3(0, .05, 0); spot.global_basis = Basis.looking_at(f, Vector3.UP); spot.on_to = 1.0 if open > 0.0 else 0.0; spot.low = .22
func behind(from: Vector3) -> bool: var d := from - global_position; d.y = 0; return d.normalized().dot(Vector3(sin(face), 0, cos(face))) < .12
func hurt(n: float, from: Vector3, heavy: bool) -> bool:
	if not alive(): return false
	on = true
	if open > 0.0 and behind(from):
		var k := minf(minf(n, 4.5), left); left -= k; hp -= k; fl = 1.0; body.flash = 1.0; Snd.at("husk_hurt", global_position, 1, .62); Game.fx.sparks(spot.global_position, 12, Color(1, .8, .4)); Game.shake(.2)
		if hp <= 0.0: open = 0.0; release(); return true
		if left <= .01: shake_off()
		return true
	# it rings on the plates and does next to nothing
	glanced += 1; hp = maxf(1.0, hp - n * .03); var c := global_position + Vector3(0, high * .5, 0) + (from - global_position).normalized() * .7; Snd.at("sfx_shield_1", c, 2, randf_range(.85, 1.05)); Game.fx.sparks(c, 12, Color(.9, .92, 1.0)); Game.shake(.12); Game.stop(.03)
	if glanced == 4 or glanced == 14 and round_ == 0: Game.hud.toast("His armour turns every blow. But look at his back: there is a crack in it, glowing.", 6)
	elif open > 0.0 and say_t <= 0.0: say_t = 9.0; Game.hud.toast("Quickly! Get behind him, to the glowing crack!", 3)
	return false
## he has had enough of it: a wave of earth throws everyone back
func shake_off() -> void:
	open = 0.0; round_ += 1; st = "roar"; t = 0; say("slam", .15, 1.5, .2); Snd.at("warden_roar_1", global_position, 4, .95); Game.main.drop(global_position + Vector3(0, 1.5, 0), "heart"); var h: Player = Game.hero; var d := h.global_position - global_position; d.y = 0
	if d.length() < 7.0 and not h.lock and not h.gone: h.velocity = d.normalized() * 11.0 + Vector3(0, 5.0, 0); h.go("air"); h.off_ = .5
	Game.fx.slam(global_position, 5.0); Game.shake(.6); Game.rumble(.8, .3)
	if round_ == 2: Game.hud.toast("He is furious! When he lowers his head he charges: let him run into a tree or a stone.", 6)
func open_up(s: float, what: String) -> void:
	st = what; t = 0; open = s; left = mx * PART; body.glow = Color.BLACK; Snd.at("sfx_ground_split", global_position, -4, 1.4); Game.hint("w_back", "Now! Behind him, the crack!", 3)
func pick() -> String:
	step += 1; var third := hp < mx * .34; var second := hp < mx * .68
	if second and step % 4 == 2: return "charge"
	if step % (2 if third else 3) == 0: twice = third and not twice; return "slam"
	return ["attack", "chop"][randi() % 2]
func spd(c: String) -> float: return super(c) * (1.0 if hp > mx * .68 else 1.12 if hp > mx * .34 else 1.24)
func strike(dt: float, h: Player, yaw: float, d: float) -> void:
	if clip == "charge": st = "ready"; t = 0; say("run", .2, .0); return
	var was: float = h.perf; super(dt, h, yaw, d)
	if st == "strike" and clip != "slam" and h.perf > 1.15 and was <= 1.15: velocity += Vector3(sin(face), 0, cos(face)) * 7.0; open_up(2.6, "stumble"); say("hit", .1, .55, .1); return
	if clip == "slam" and struck and st == "strike" and t > .05:
		if not deep: deep = true; if hp < mx * .68: earth_ring(h)
		var k := t / (body.length("slam") / spd("slam"))
		if twice and k > .78: st = "chase"; t = 0; cd = .05; deep = false; step -= 1; return # the second one follows at once, and that one sticks
		if not twice and k > .70: deep = false; open_up(4.2 if hp > mx * .68 else 3.6 if hp > mx * .34 else 3.0, "stuck")
	elif clip != "slam": deep = false
## a ring runs out through the earth: over it with a leap
func earth_ring(h: Player) -> void:
	var p := global_position + Vector3(sin(face), 0, cos(face)) * 1.6; var r := 2.0; var done := false; Snd.at("sfx_ground_split", p, 2)
	while r < 17.0:
		await get_tree().physics_frame; if free or not is_inside_tree(): return
		r += 10.5 / 60.0; for i in 3: var a := randf() * TAU; var q := p + Vector3(cos(a), 0, sin(a)) * r; q.y = World.h(q.x, q.z) + .1; Game.fx.put(5, q, Vector3(cos(a) * 2.0, randf_range(3.5, 6.0), sin(a) * 2.0), randf_range(.12, .26), .05, .6, Color(.42, .36, .30), 12, randf_range(-9, 9), .4); Game.fx.put(0, q, Vector3(0, 1.2, 0), .5, 1.6, .5, Color(.62, .55, .46, .45), 0, 0, 1.0)
		var d := Vector2(h.global_position.x - p.x, h.global_position.z - p.z).length(); if not done and absf(d - r) < .5 and h.global_position.y - World.h(h.global_position.x, h.global_position.z) < .6: done = true; h.hit(2, p)
func _physics_process(dt: float) -> void:
	say_t -= dt; if st == "chase" and t > (4.5 if hp > mx * .68 else 3.0) and cd <= 0.0 and see() and not free: var gap := global_position.distance_to(Game.hero.global_position); if gap > 3.6 and gap < 17.0 and my_turn(): st = "ready"; t = 0; Snd.at("husk_windup", global_position, 2, .6) # whoever keeps running away from him is charged
	if not free and hold <= 0.0 and st in ["stuck", "stumble", "roar", "ready", "rush", "dazed"]: own(dt); return
	super(dt)
func own(dt: float) -> void:
	var h: Player = Game.hero; var to := h.global_position - global_position; var d := Vector2(to.x, to.z).length(); var yaw := atan2(to.x, to.z); t += dt; fl = maxf(0, fl - dt * 5); cd = maxf(0, cd - dt); var f := Vector3(sin(face), 0, cos(face)); var v := Vector3.ZERO
	if open > 0.0: open -= dt
	match st:
		"stuck":
			body.ap.speed_scale = 0.0 if t > .1 else 1.0; body.rotation.z = sin(t * 21.0) * .018 * smoothstep(.4, 1.0, fmod(t, 1.3)) # he tugs at it
			if open <= 0.0: body.rotation.z = 0.0; body.ap.speed_scale = 1.0; st = "chase"; t = 0; cd = .25; Snd.at("husk_windup", global_position, 0, .6)
		"stumble": v = f * maxf(0.0, 5.0 - t * 9.0); if open <= 0.0: st = "chase"; t = 0; cd = .3
		"dazed": say("hit", .3, .30, .25); body.gaze_to = Vector2(sin(t * 5.0) * .4, 0); if open <= 0.0: st = "chase"; t = 0; cd = .3; body.gaze_to = Vector2.ZERO
		"roar": face = lerp_angle(face, yaw, dt * 3); if t > 1.3: st = "chase"; t = 0; cd = .3
		"ready": # head down, pawing the ground
			face = lerp_angle(face, yaw, dt * 6); body.glow = Color(1, .2, .15) * minf(1.0, t * 1.2); say("run", .2, .25); body.rotation.x = .16 * minf(1.0, t * 2.0); if randf() < dt * 20: Game.fx.dust(global_position - f * .5, 3)
			if t > .95: st = "rush"; t = 0; rush = Vector3(to.x, 0, to.z).normalized(); struck = false; Snd.at("warden_roar_1", global_position, 2, 1.25)
		"rush":
			face = lerp_angle(face, atan2(rush.x, rush.z), dt * 12); v = rush * (13.5 if hp > mx * .34 else 15.5); say("run", .1, 2.1); body.glow = Color(1, .2, .15) * .7; if randf() < dt * 40: Game.fx.dust(global_position, 3)
			if not struck and d < 1.9 and absf(to.y) < 2.2: if h.hit(3, global_position): struck = true
			var tree := false; for q in Game.main.flora.trees(global_position + rush * 1.1, 1.5): if q[1] != "bush": tree = true; Game.shake_tree(q, true)
			if t > .2 and (tree or is_on_wall() and get_wall_normal().dot(rush) < -.45): body.rotation.x = 0.0; Game.shake(.8); Snd.at("sfx_slam", global_position, 5); Snd.at("sfx_rock_bump", global_position, 3); Game.fx.slam(global_position + rush, 3.0); open_up(4.6, "dazed"); return
			if t > 1.55: body.rotation.x = 0.0; body.glow = Color.BLACK; st = "chase"; t = 0; cd = .8
	if st not in ["ready", "rush"]: body.rotation.x = 0.0
	velocity.x = lerpf(velocity.x, v.x, 1 - exp(-dt * 12)); velocity.z = lerpf(velocity.z, v.z, 1 - exp(-dt * 12)); velocity.y = velocity.y - 20 * dt if not is_on_floor() else -1.0; move_and_slide(); body.rotation.y = face; var gy := World.h(global_position.x, global_position.z); if global_position.y < gy - 1.5: global_position.y = gy + .3

class_name Hushfin extends Swimmer
## A hunter of the deep the Silence has hollowed out. It circles, it lunges. Struck often enough it remembers what it was, and goes in peace.
var kind := "hushfin"; var body = null; var hp := 5.0; var mx := 5.0; var st := "come"; var t := 0.0; var high := 1.4; var rad := 1.1; var boss := false; var boss_name := ""; var on := false; var free := false; var camp := ""; var face := 0.0; var fl := 0.0; var side_ := 1.0; var ang := 0.0; var bit := false; var stunt := 0.0; var goal := Vector3.ZERO; var hunted = null; var gone_ := 0.0; var home := Vector3.ZERO
func _init() -> void: Swimmer.dress(self, "hushfin", 4.4); mat.set_shader_parameter("star", 0.0); mat.set_shader_parameter("side", 1.0); amp = .085; quick = 2.2; crest = .22
func _ready() -> void: Game.foes.append(self); side_ = 1.0 if randf() < .5 else -1.0
func _exit_tree() -> void: Game.foes.erase(self)
func alive() -> bool: return not free and hp > 0
func hurt(n: float, from: Vector3, _heavy: bool) -> bool:
	if not alive(): return false
	hp -= n; fl = 1.0; stunt = 1.1; st = "reel"; t = 0; var d := (global_position - from).normalized(); vel = Vector3(d.x, clampf(d.y, -.3, .5), d.z) * 11.0; Snd.at("husk_hurt", global_position, -2, .55)
	if hp <= 0: free = true; st = "freed"; t = 0; Snd.at("husk_freed", global_position, 2, .8); Snd.at("sfx_restore_1", global_position, -3); Game.fx.bloom(global_position, 2.5); for i in 3: Game.main.drop(Vector3(global_position.x, maxf(global_position.y, -1.0), global_position.z), "gem")
	return true
func prey() -> Vector3: var h: Player = Game.hero; return h.boat.global_position + Vector3(0, -.7, 0) if h.boat else h.global_position + Vector3(0, .5, 0)
func _physics_process(dt: float) -> void:
	var h: Player = Game.hero; var q := prey(); var d := q - global_position; t += dt; fl = maxf(0, fl - dt * 4); stunt -= dt; mat.set_shader_parameter("flash", fl * .5); face = atan2(fwd.x, fwd.z); on = alive() and d.length() < 40.0; rad = 1.1; var sail: float = absf(h.boat.v) if h.boat else 0.0
	match st:
		"come": pace = 11.0 + sail; want = q + Vector3(cos(ang), 0, sin(ang)) * 15.0; want.y = top(want) - .5; ang += dt * .3 * side_; if global_position.distance_to(want) < 6.0 or t > 9.0: st = "ring"; t = 0; Film.meet(self)
		"ring": # round and round, the fin above the water, closer each time
			pace = 8.0 + sail; ang += dt * .62 * side_; want = q + Vector3(cos(ang), 0, sin(ang)) * maxf(8.0, 14.0 - t * .8); want.y = top(want) - .30 if Game.hero.boat or Game.hero.dep_now() < 2.4 else q.y; if t > 3.2 and Game.main.pod.may_lunge(self): st = "aim"; t = 0; Snd.at("husk_windup", global_position, 2, .5)
		"aim": pace = 3.0 + sail; want = q; mat.set_shader_parameter("flash", .25 + .25 * sin(t * 22.0)); if t > 1.0: st = "lunge"; t = 0; bit = false; goal = q + d.normalized() * 7.0; Snd.at("sfx_swing_3", global_position, 0, .6)
		"lunge":
			pace = 17.0 + sail; quick = 5.0; want = goal; var near_ := d.length()
			if not bit and near_ < (3.4 if h.boat else 1.7):
				bit = true
				if h.boat: h.boat.v *= .35; h.boat.bv += 2.6; h.boat.turnv += .8 * side_; Snd.play("sfx_boat_slam", 0); Game.shake(.5); Game.rumble(.6, .25); Game.fx.splash(Vector3(global_position.x, top(global_position), global_position.z), 2.0); h.hit(1, global_position, true)
				elif not h.gone: h.hit(2, global_position)
			if t > 1.5 or global_position.distance_to(goal) < 2.0: st = "come"; t = 0; quick = 2.2; ang = atan2(global_position.z - q.z, global_position.x - q.x)
		"reel": pace = 5.0; want = global_position + vel; if stunt < 0: st = "come"; t = 0; quick = 2.2; ang = atan2(global_position.z - q.z, global_position.x - q.x)
		"freed", "leave":
			pace = 7.0; want = global_position + Vector3(fwd.x, -.35, fwd.z) * 12.0; if st == "freed": mat.set_shader_parameter("freed", clampf(t / 3.4, 0, 1)); if randf() < dt * 14: Game.fx.motes(global_position, 1, Color(.4, .95, 1), 1.4)
			if t > 3.4: queue_free(); return
	if st in ["come", "ring", "aim"] and World.h(global_position.x + fwd.x * 5, global_position.z + fwd.z * 5) > -3.0: want = global_position - Vector3(fwd.x, .1, fwd.z) * 9.0
	swim(dt)

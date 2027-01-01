class_name Hushwing extends Foe
## A bird the silence has taken: slate feathers, a mask of stone. They come in a small flock, out of the clouds, when Asa flies high, circle him and dive at him one after the other.
## He can roll out of their way, or let go of the cape and strike. Freed, it is as white as it was, and flies beside him for a while.
static var M: Mesh; static var diving: Hushwing = null
var mat: ShaderMaterial; var rig := Node3D.new(); var ph := randf() * TAU; var ring := randf() * TAU; var flap := 1.0; var bank := 0.0; var dir := Vector3.FORWARD; var off := 0.0; var healed := 0.0; var gone_ := 0.0; var cry := false; var no := 0
static func at(p: Vector3, n: int) -> Hushwing:
	if M == null: var s: Node = (load("res://things/hushwing.glb") as PackedScene).instantiate(); M = (s.find_children("*", "MeshInstance3D", true, false)[0] as MeshInstance3D).mesh; s.free()
	var f := Hushwing.new(); f.kind = "hushwing"; f.no = n; f.high = .9; f.rad = .8; f.mx = 3.0; f.hp = 3.0; f.position = p; f.home = p; f.cd = 2.5 + n * 1.6; f.on = true; f.collision_layer = 16; f.collision_mask = 1 | 8
	var c := CollisionShape3D.new(); var q := SphereShape3D.new(); q.radius = .55; c.shape = q; c.position.y = .45; f.add_child(c); f.motion_mode = CharacterBody3D.MOTION_MODE_FLOATING
	var m := MeshInstance3D.new(); m.mesh = M; f.mat = Kit.sm("hushwing"); f.mat.set_shader_parameter("tex", load("res://tex/hushwing_c.webp")); f.mat.set_shader_parameter("nrm", load("res://tex/hushwing_n.webp")); m.material_override = f.mat; m.extra_cull_margin = 1.5; f.add_child(f.rig); f.rig.position.y = .45; f.rig.add_child(m); m.scale = Vector3.ONE * 1.7; return f
func alive() -> bool: return not free and hp > 0.0
func say(_c: String, _f := .2, _s := 1.0, _fr := -1.0) -> void: pass
func hurt(n: float, from: Vector3, heavy: bool) -> bool:
	if not alive(): return false
	hp -= n; fl = 1.0; velocity = (global_position - from).normalized() * (13.0 if heavy else 8.0) + Vector3(0, 2, 0); st = "hurt"; t = 0.0; if diving == self: diving = null
	Snd.at("sfx_hushwing", global_position, 0, randf_range(1.2, 1.35)); for i in 7: Game.fx.put(5, global_position + Vector3(0, .5, 0), Game.fx.rv(4.0) + Vector3(0, 1.5, 0), .16, .05, 1.3, Color(.13, .13, .17), 3, randf_range(-6, 6), 1.2)
	if hp <= 0.0: release()
	return true
func release() -> void:
	free = true; st = "free"; t = 0.0; collision_layer = 0; collision_mask = 0; if diving == self: diving = null
	var p := global_position + Vector3(0, .45, 0); Snd.at("sfx_unbound", p, 1, 1.25); Snd.at("sfx_restore_1", p, -2, 1.3); Game.fx.put(10, p, Vector3.ZERO, .5, 4.5, .8, Color(1, .88, .60)); Game.fx.put(8, p, Vector3.ZERO, .4, 3.0, .24, Color(1, .96, .84)); Game.main.drop(p, "gem"); if randf() < .4: Game.main.drop(p, "heart")
	for i in 22: Game.fx.put(5, p, Game.fx.rv(6.0), randf_range(.06, .18), .04, 1.2, Color(.42, .42, .46), 9, randf_range(-9, 9), .2)
	for i in 14: Game.fx.put(7, p + Game.fx.rv(.5), Game.fx.rv(1.2), .12, .02, 1.8, Color(1, .90, .62), -.1)
	Game.put("good_hushwing", Game.num("good_hushwing") + 1); if Game.num("good_hushwing") == 1: Game.hud.toast("It was only a white bird that had lost its song. Now it flies with you.", 5)
func _physics_process(dt: float) -> void:
	var h: Player = Game.hero; t += dt; cd = maxf(0.0, cd - dt); fl = maxf(0.0, fl - dt * 5.0); var c := h.global_position + Vector3(0, .9, 0); var to := c - global_position; var d := to.length(); var want := Vector3.ZERO; var agile := 2.2; var hv := h.velocity if not h.mount else Vector3.ZERO
	if d > 160.0 or gone_ > 1.0 or Game.inside or h.gone: bye(); return
	if free:
		healed = move_toward(healed, 1.0, dt * 1.4); var s := Vector3(cos(h.face), 0, -sin(h.face)) * (3.2 + no * .8) * (1.0 if no % 2 else -1.0); var w := c + s + Vector3(0, .6 + sin(t * 1.3 + no) * .5, 0) + Vector3(sin(h.face), 0, cos(h.face)) * (1.5 - no); if t > 16.0 or h.st != "glide" and t > 9.0: w = global_position + dir * 30.0 + Vector3(0, 12, 0); gone_ += dt * .28
		want = (w - global_position).limit_length(1.0) * minf(w.distance_to(global_position) * 2.0 + hv.length() * .9, 34.0); agile = 3.0
	else:
		match st:
			"hurt": want = velocity * .9; agile = 1.0; if t > .7: st = "ring"; t = 0.0; cd = maxf(cd, 1.2)
			"aim": # he hangs beside him and screams: now he comes
				var w := c - to.normalized() * 13.0 + Vector3(0, 3.0, 0); want = (w - global_position) * 3.0 + hv; agile = 5.0; if not cry: cry = true; Snd.at("sfx_hushwing", global_position, 5); Game.fx.hit(global_position + Vector3(0, .6, 0), Color(.62, .30, 1.0), .8)
				if t > .85: st = "dive"; t = 0.0; struck = false; dir = (c + hv * .42 - global_position).normalized()
			"dive":
				if t < .30: dir = dir.slerp((c + hv * .25 - global_position).normalized(), minf(1.0, dt * 3.0)).normalized()
				want = dir * (27.0 + hv.length() * .35); agile = 9.0
				if not struck and d < 1.9: struck = true; h.hit(1.0, global_position)
				if t > 1.1 or t > .3 and to.dot(dir) < -4.0: st = "ring"; t = 0.0; cd = randf_range(3.0, 5.0); if diving == self: diving = null
			_:
				ring += dt * (1.1 + .15 * no) * (1.0 if no % 2 else -1.0); var w := c + Vector3(sin(ring) * 12.0, 3.5 + sin(t * .9 + no * 2.0) * 2.5, cos(ring) * 12.0) + hv * .3; want = (w - global_position) * 1.6 + hv * .9; want = want.limit_length(36.0)
				var low: bool = h.global_position.y - World.h(h.global_position.x, h.global_position.z) < 7.0 and h.st not in ["glide", "attack", "air"]; gone_ = gone_ + dt * .12 if low else maxf(0.0, gone_ - dt)
				if cd <= 0.0 and not low and (diving == null or not is_instance_valid(diving)) and not h.lock and not is_instance_valid(Film.now): diving = self; st = "aim"; t = 0.0; cry = false
	velocity = velocity.lerp(want, 1.0 - exp(-dt * agile)); move_and_slide(); var g := maxf(World.h(global_position.x, global_position.z), 0.0) + 1.5; if global_position.y < g: global_position.y = g; velocity.y = maxf(velocity.y, 0.0)
	var v := velocity; var sp := v.length()
	if sp > 1.0:
		var yaw := atan2(v.x, v.z); var dy := angle_difference(face, yaw); face += dy * (1.0 - exp(-dt * 7.0)); bank = lerpf(bank, clampf(-dy * 1.6, -1.1, 1.1), 1.0 - exp(-dt * 4.0)); rig.rotation = Vector3(clampf(-asin(clampf(v.y / sp, -1, 1)), -1.2, 1.2), face, bank)
	if st == "aim": rig.rotation = Vector3(-.5, atan2(to.x, to.z), 0)
	flap = lerpf(flap, 0.0 if st == "dive" else 1.5 if st == "aim" else clampf(.55 + v.y * .06, .15, 1.2), 1.0 - exp(-dt * 6.0)); ph += dt * (6.0 + 9.0 * flap); mat.set_shader_parameter("beat", ph); mat.set_shader_parameter("amp", flap); mat.set_shader_parameter("sweep", 1.0 if st == "dive" else 0.0); mat.set_shader_parameter("flash", fl); mat.set_shader_parameter("healed", healed); mat.set_shader_parameter("rage", 1.0 if st in ["aim", "dive"] else .25); mat.set_shader_parameter("ghost", clampf(gone_, 0.0, 1.0))
	if st == "dive" and randf() < dt * 50.0: Game.fx.put(0, global_position + Vector3(0, .45, 0), Vector3.ZERO, .3, .7, .4, Color(.45, .25, .8, .4), 0, 0, .5)
func _process(_dt: float) -> void: pass # no orbs
func bye() -> void:
	Game.foes.erase(self); if diving == self: diving = null
	queue_free()
# ---------------------------------------------------------------- when they come
static var high_t := 0.0; static var next := 24.0
static func watch(dt: float) -> void:
	var h: Player = Game.hero; if Game.mode != "play" or Game.inside or h.gone or h.lock or Shot.has("noflock"): return
	var up: bool = h.st == "glide" and h.global_position.y - maxf(World.h(h.global_position.x, h.global_position.z), 0.0) > 24.0; high_t = high_t + dt if up else maxf(0.0, high_t - dt * .5)
	if high_t < next or not Game.flag("staff") or Game.main.brother.on or Game.main.under: return
	for f in Game.foes: if is_instance_valid(f) and f.alive() and f.on and f.global_position.distance_to(h.global_position) < 90.0: return
	high_t = 0.0; next = randf_range(55.0, 110.0); flock(2 if Game.stage < 5 else 3 if Game.stage < 10 else 4)
static func flock(n: int) -> void:
	var h: Player = Game.hero; var f := Vector3(sin(h.face), 0, cos(h.face)); var s := f.cross(Vector3.UP); var side := 1.0 if randf() < .5 else -1.0
	for i in n: var b := at(h.global_position + f * (58.0 + i * 5.0) + s * side * (26.0 + i * 4.0) + Vector3(0, 16.0 + i * 2.5, 0), i); Game.main.add_child(b)
	Snd.play("sfx_hushwing", -2, .85); Game.hint("hushwing", "Hushwings! {roll} rolls you out of their way. Or let go of the cape with {jump}, and strike with {attack}!", 8)

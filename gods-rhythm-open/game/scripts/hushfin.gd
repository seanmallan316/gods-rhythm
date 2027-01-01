class_name Hushfin extends Swimmer
## A hunter of the deep the Silence has hollowed out. It circles, it lunges. Struck often enough it remembers what it was, and goes in peace.
var kind := "hushfin"; var body = null; var hp := 5.0; var mx := 5.0; var st := "come"; var t := 0.0; var high := 1.4; var rad := 1.1; var boss := false; var boss_name := ""; var on := false; var free := false; var camp := ""; var face := 0.0; var fl := 0.0; var side_ := 1.0; var ang := 0.0; var bit := false; var stunt := 0.0; var goal := Vector3.ZERO; var hunted = null; var gone_ := 0.0; var home := Vector3.ZERO; var off := Vector3.ZERO; const GUARD := [5.2, 8.5] # so near and no nearer: here the Lumari stop it (swimmer, boat)
func _init() -> void: Swimmer.dress(self, "hushfin", 4.4); mat.set_shader_parameter("star", 0.0); mat.set_shader_parameter("side", 1.0); amp = .085; quick = 2.2; crest = .22
func _ready() -> void: Game.foes.append(self); side_ = 1.0 if randf() < .5 else -1.0
func _exit_tree() -> void: Game.foes.erase(self)
func alive() -> bool: return not free and hp > 0
func hurt(n: float, from: Vector3, _heavy: bool) -> bool:
	if not alive(): return false
	hp -= n; fl = 1.0; stunt = 1.1; st = "reel"; t = 0; var d := (global_position - from).normalized(); vel = Vector3(d.x, clampf(d.y, -.3, .5), d.z) * 11.0; Snd.at("husk_hurt", global_position, -2, .55)
	if hp <= 0: free = true; st = "freed"; t = 0; Snd.at("husk_freed", global_position, 0, .8); Snd.at("sfx_unbound", global_position, 5); glad(); for i in 3: Game.main.drop(Vector3(global_position.x, maxf(global_position.y, -1.0), global_position.z), "gem")
	return true
func prey() -> Vector3: var h: Player = Game.hero; return h.boat.global_position + Vector3(0, -.7, 0) if h.boat else h.global_position + Vector3(0, .5, 0)
func _physics_process(dt: float) -> void:
	if puppet: return
	var h: Player = Game.hero; var q := prey(); var d := q - global_position; t += dt; fl = maxf(0, fl - dt * 4); stunt -= dt; mat.set_shader_parameter("flash", fl * .5); face = atan2(fwd.x, fwd.z); on = alive() and d.length() < 40.0; rad = 1.1; var sail: float = absf(h.boat.v) if h.boat else 0.0
	match st:
		"come": pace = 11.0 + sail; want = q + Vector3(cos(ang), 0, sin(ang)) * 15.0; want.y = top(want) - .5; ang += dt * .3 * side_; if global_position.distance_to(want) < 6.0 or t > 9.0: st = "ring"; t = 0; Film.meet(self)
		"ring": # round and round, the fin above the water, closer each time
			pace = 8.0 + sail; ang += dt * .62 * side_; want = q + Vector3(cos(ang), 0, sin(ang)) * maxf(8.0, 14.0 - t * .8); want.y = top(want) - .30 if Game.hero.boat or Game.hero.dep_now() < 2.4 else q.y; if t > 2.6 and Game.main.pod.may_lunge(self): st = "aim"; t = 0; Film.guard(self); Snd.at("husk_windup", global_position, 2, .5)
		"aim": pace = 3.0 + sail; want = q; mat.set_shader_parameter("flash", .25 + .25 * sin(t * 22.0)); if t > 1.0: st = "lunge"; t = 0; bit = false; off = d.normalized() * 7.0; Snd.at("sfx_swing_3", global_position, 0, .6)
		"lunge":
			pace = 19.0 + sail; quick = 6.0; want = q + off; if randf() < dt * 30: Game.fx.bubbles(global_position + fwd * 1.5, 2)
			if d.length() < GUARD[1 if h.boat else 0]: Game.main.pod.ward(self)
			elif t > 2.6: st = "come"; t = 0; quick = 2.2; ang = atan2(global_position.z - q.z, global_position.x - q.x)
		"reel": pace = 7.0 + sail * .5; want = global_position + vel; if stunt < 0: st = "come"; t = 0; quick = 2.2; ang = atan2(global_position.z - q.z, global_position.x - q.x)
		"freed": # the crust breaks off it, and what it was before swims on
			pace = 3.5; want = global_position + Vector3(fwd.x, .25 if global_position.y < top(global_position) - 1.2 else 0.0, fwd.z) * 9.0; quick = 2.0; var g := Color(1, .85, .55); if not airy and not broke and t > .45 and global_position.y > top(global_position) - 2.6 and World.h(global_position.x, global_position.z) < -4.0: leap(2.5); splash(global_position, top(global_position), 1.2)
			if t < 1.2: mat.set_shader_parameter("flash", t * .5); if randf() < dt * 30.0: Game.fx.chips(global_position + Game.fx.rv(1.2), 2, Color(.34, .34, .40)); Game.fx.motes(global_position, 2, g, 1.3)
			if t > 1.2 and not broke: broke = true; Game.fx.put(10, global_position, Vector3.ZERO, .8, 7.0, .9, g); Game.fx.put(8, global_position, Vector3.ZERO, .6, 5.0, .26, Color(1, .97, .88)); Game.fx.motes(global_position, 30, g, 1.8); Game.fx.bubbles(global_position, 20); Snd.at("sfx_restore_1", global_position, 2); for i in 16: Game.fx.put(5, global_position + Game.fx.rv(1.0), Game.fx.rv(4.0), randf_range(.12, .32), .05, 1.4, Color(.34, .34, .40), 2, randf_range(-6, 6), 1.6)
			mat.set_shader_parameter("ghost", clampf((t - 1.2) / .3, 0, 1)); gmat.set_shader_parameter("ghost", 1.0 - clampf((t - 1.25) / .6, 0, 1)); for k in ["beat", "amp", "turn"]: gmat.set_shader_parameter(k, mat.get_shader_parameter(k))
			gmat.set_shader_parameter("flash", .7 * maxf(0.0, 1.0 - absf(t - 1.3) * 1.2)); if t > 2.2: mat = gmat; get_child(0).visible = false; st = "glad"; t = 0; ang = atan2(global_position.z - q.z, global_position.x - q.x); Snd.at("sfx_dolphin_1", global_position, 3, .72)
		"glad": # it goes with him a while, leaping for joy
			pace = 7.5 + sail; quick = 2.4; ang += dt * .42 * side_; want = q + Vector3(cos(ang), 0, sin(ang)) * (7.5 if not h.boat else 11.0); want.y = top(want) - .9 if Game.hero.boat or Game.hero.dep_now() < 2.4 else q.y; cheer -= dt; if cheer < 0.0 and not airy and global_position.y > top(global_position) - 1.6 and World.h(global_position.x, global_position.z) < -4.0: cheer = randf_range(3.2, 6.0); leap(randf_range(1.3, 2.3)); Snd.at("sfx_dolphin_1", global_position, 0, randf_range(.66, .8))
			if t > 26.0 or d.length() > 60.0 or Game.inside: st = "leave"; t = 0
		"leave":
			pace = 8.0; want = global_position + Vector3(fwd.x, -.4, fwd.z) * 12.0; mat.set_shader_parameter("ghost", clampf((t - 3.0) / 1.4, 0, 1)); if t > 4.5: queue_free(); return
	if st in ["come", "ring", "aim"] and alive() and d.length() < GUARD[1 if h.boat else 0] * .85: Game.main.pod.ward(self)
	if st in ["come", "ring", "aim"] and World.h(global_position.x + fwd.x * 5, global_position.z + fwd.z * 5) > -3.0: want = global_position - Vector3(fwd.x, .1, fwd.z) * 9.0
	swim(dt)

var gmat: ShaderMaterial; var broke := false; var cheer := 1.0
## the living creature under the crust
func glad() -> void:
	var m: Node3D = (load("res://people/gladfin.glb") as PackedScene).instantiate(); add_child(m); var mi: MeshInstance3D = m.find_children("*", "MeshInstance3D", true, false)[0]; var bb := mi.mesh.get_aabb(); m.scale = Vector3.ONE * 4.0 / bb.size.z; m.position = -bb.get_center() * m.scale.x
	gmat = Kit.sm("swimmer"); gmat.set_shader_parameter("tex", (mi.mesh.surface_get_material(0) as BaseMaterial3D).albedo_texture); gmat.set_shader_parameter("half_len", bb.size.z * .5); gmat.set_shader_parameter("star", 0.0); gmat.set_shader_parameter("calm", 1.0); gmat.set_shader_parameter("side", 1.0); gmat.set_shader_parameter("ghost", 1.0); mi.material_override = gmat; mi.extra_cull_margin = 2.0
	var h: Player = Game.hero; if Game.num("good_hushfin") > 1 or not Turn.quiet_now() or global_position.distance_to(h.global_position) > 40.0: return
	Game.put("good_hushfin", Game.num("good_hushfin") + 1); var u := h.global_position - global_position; u.y = 0; u = u.normalized(); var s := u.cross(Vector3.UP)
	see_ = global_position; var e0 := (u * .45 + s).normalized(); cheer = 5.0
	Film.roll(6.0, func(t_: float) -> Array: # first over the waves, where it leaps and changes; then with it below them
		if is_instance_valid(self): see_ = see_.lerp(global_position, .30 if t_ > .1 else 1.0)
		var c := see_; var y: float = Game.sea.height(c.x, c.z); var e := c + e0.rotated(Vector3.UP, t_ * .10) * lerpf(7.0, 5.0, smoothstep(0.0, 4.0, t_)); e.y = Game.sea.height(e.x, e.z) + 1.4 if t_ < 2.45 and c.y > y - 3.5 else minf(Game.sea.height(e.x, e.z) - .9, c.y + .7); return [e, c, 48.0],
		[[2.6, func(): Film.title("Gladfin", "So it was, before the silence hollowed it out")]])
static var see_ := Vector3.ZERO

class_name Maestro extends Foe
## The Maestro. About him stands a wall of silence; no blow goes through it. But among the dark notes he throws there are golden ones, which he stole: struck back at him they break the wall,
## he goes down on one knee, and in his breast his own forgotten song lights up. That is where he can be reached.
const PART := .20; const WALL := [2, 3, 3]
var wall := 2; var wallm: MeshInstance3D; var wm: ShaderMaterial; var spot: Weak; var open := 0.0; var left := 0.0; var bumped := 0; var step := 0; var fell := 0; var act := 0; var pipes := []; var pipet := 5.0; var twins := []; var ended := false; var wallt := 0.0; var said := {}; var called := false
func _ready() -> void:
	super(); wallm = MeshInstance3D.new(); var s := SphereMesh.new(); s.radius = 2.25; s.height = 4.5; s.radial_segments = 40; s.rings = 20; wallm.mesh = s; wm = Kit.sm("hush"); wallm.material_override = wm; wallm.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF; add_child(wallm); wallm.position.y = 1.7; spot = Weak.make(Color(1.0, .74, .30), .62, true); add_child(spot)
func _exit_tree() -> void: clear()
func clear() -> void:
	for q in twins: if is_instance_valid(q.b): q.b.queue_free()
	for q in pipes: if is_instance_valid(q.n): q.n.queue_free()
	twins.clear(); pipes.clear()
func line(k: String) -> void: if not said.has(k) and not Game.story.busy: said[k] = 1; Snd.say("the_maestro_" + k); Game.hud.speak("The Maestro", Game.story.lines["the_maestro_" + k][1]); var d: float = (load("res://audio/voice/the_maestro_%s.mp3" % k) as AudioStream).get_length(); await get_tree().create_timer(d + .4, false).timeout; if not Game.story.busy and is_inside_tree(): Game.hud.speak("", "")
func _process(dt: float) -> void:
	super(dt); if spot == null: return
	if free or ended: wallm.visible = false; spot.on_to = 0.0; spot.low = 0.0; return
	wallt = maxf(0.0, wallt - dt * 2.5); var b := body.bone("Spine"); var f := Vector3(sin(face), 0, cos(face)); spot.global_position = b + f * .46 + Vector3(0, .12, 0); spot.global_basis = Basis.looking_at(-f, Vector3.UP); spot.on_to = 1.0 if open > 0.0 else 0.0; spot.low = .30 if act > 1 else .10
	wallm.visible = open <= 0.0; wm.set_shader_parameter("crack", 1.0 - float(wall) / WALL[act]); wm.set_shader_parameter("flash", wallt); wm.set_shader_parameter("there", 1.0)
	act = 0 if hp > mx * .67 else 1 if hp > mx * .34 else 2
	if on and open <= 0.0 and act > 0: pipet -= dt; if pipet < 0.0 and not Game.story.busy and see(): pipet = randf_range(7.5, 10.0) if act == 1 else randf_range(10.0, 14.0); rain_of_pipes(Game.hero)
	for q in pipes.duplicate(): pipe(q, dt)
	for q in twins: twin(q, dt)
func noted(h: Player) -> void: # one of his golden notes has come back to him
	if not alive() or open > 0.0: return
	wall -= 1; wallt = 1.0; Snd.at("sfx_wisp_orb_1", global_position, 4, .6); Game.fx.sparks(global_position + Vector3(0, 1.8, 0), 26, Color(1, .8, .4), 1.8); Game.shake(.3)
	if wall <= 0: broken(h)
func broken(_h: Player) -> void:
	wall = WALL[act]; open = 6.0 if act == 0 else 5.2 if act == 1 else 4.8; left = mx * PART; st = "kneel"; t = 0; fell += 1; for o in orbs: if is_instance_valid(o[0]): o[0].queue_free()
	orbs.clear(); body.glow = Color.BLACK; say("hit", .1, .8, .1); Snd.play("sfx_wallbreak", 3); Game.fx.hit(global_position + Vector3(0, 1.8, 0), Color(.8, .6, 1), 3.0); Game.shake(.7); Game.rumble(.9, .35); Game.slow(.25, .12)
	for i in 40: var v := Vector3(randf_range(-1, 1), randf_range(-.4, 1), randf_range(-1, 1)).normalized(); Game.fx.put(5, global_position + Vector3(0, 1.7, 0) + v * 2.1, v * randf_range(3, 8), randf_range(.08, .24), .04, randf_range(.6, 1.2), Color(.62, .40, 1.0), 10, randf_range(-9, 9), .4)
	for q in twins: if is_instance_valid(q.b): Game.fx.hit(q.b.global_position + Vector3(0, 1.6, 0), Color(.6, .3, 1), 1.6); q.b.queue_free()
	twins.clear(); if fell == 1: Game.hud.toast("The wall of silence is broken! Strike at the light in his breast!", 4); line("f2")
func hurt(n: float, from: Vector3, heavy: bool) -> bool:
	if not alive() or ended: return false
	on = true
	if open > 0.0:
		var k := minf(minf(n, 5.5), left); left -= k; hp -= k; fl = 1.0; body.flash = 1.0; Snd.at("husk_hurt", global_position, 0, .7); Game.fx.sparks(spot.global_position, 12, Color(1, .85, .5)); Game.shake(.2)
		if hp <= 1.0: hp = 1.0; last(); return true
		if left <= .01: rise()
		return true
	wallt = 1.0; bumped += 1; Snd.at("sfx_shield_1", global_position, 1, .55); Game.fx.sparks(global_position + Vector3(0, 1.5, 0) + (from - global_position).normalized() * 2.1, 12, Color(.7, .5, 1)); var h: Player = Game.hero; var d := h.global_position - global_position; d.y = 0; if d.length() < 3.6 and h.st != "roll": h.velocity = d.normalized() * 7.0 + Vector3(0, 2.0, 0)
	if bumped == 1: line("f1")
	if bumped in [3, 12, 24]: Game.hud.toast("No blow goes through silence. But he has stolen golden notes: when he throws one, strike it back at him with {attack}!", 7)
	return false
## the eye he cannot hold: he is gone, and stands somewhere else
func rise() -> void:
	open = 0.0; st = "chase"; t = 0; cd = .9; var was := act; act = 0 if hp > mx * .67 else 1 if hp > mx * .34 else 2; wall = WALL[act]; Game.main.drop(global_position + Vector3(0, 1.5, 0), "heart")
	wave_ring(Game.hero); blink_away(Game.hero); step = 0
	if act == 1 and was == 0: pipet = 2.0; line("f3"); Game.hud.toast("The pipes are coming down! Look for their shadows on the ground.", 5)
	if act == 2: doubles(); if was != 2: line("f4"); Game.hud.toast("Three Maestros! Only in one of them a heart is glowing, and only he throws golden notes.", 6)
func pick() -> String: step += 1; return "cast2" if step % 3 == 0 and (fell > 0 or act > 0) else "cast"
func spd(c: String) -> float: return super(c) * [1.0, 1.12, 1.22][act]
func strike(dt: float, h: Player, yaw: float, d: float) -> void:
	var q: Array = HITS[kind + "/" + clip]; var k := t / (body.length(clip) / spd(clip)); face = lerp_angle(face, yaw, dt * 5) if k < q[0] else face; body.glow = Color(.7, .3, 1.0) * smoothstep(.0, q[0], k) if k < q[0] else Color.BLACK
	if k > q[0] and not struck:
		struck = true
		if clip == "cast2": wave_ring(h)
		else: throw(h)
	if k > q[2] * .97: st = "chase"; t = 0; cd = randf_range(.7, 1.3) * [1.0, .85, .7][act]
## a fan of notes. Golden ones are in it, fewer and fewer
func throw(h: Player) -> void:
	var n: int = [3, 5, 5][act]; var gold: Array = [[1], [1, 3], [2]][act] if step > 1 or act > 0 else [0, 1, 2]; if act == 1 and randf() < .5: gold = [[0, 2], [2, 4]][randi() % 2]
	Snd.at("sfx_organ", global_position, 0); var p := global_position + Vector3(0, high * .72, 0); var w := (h.global_position + Vector3(h.velocity.x, 0, h.velocity.z) * .25 + Vector3(0, .9, 0) - p).normalized()
	for i in n: note(p, w.rotated(Vector3.UP, (i - (n - 1) * .5) * .20) * ([11.0, 12.5, 14.0][act]), i in gold)
func note(p: Vector3, v: Vector3, gold: bool) -> void: orb(p, v); var o: Array = orbs[-1]; o[1].append(gold); (o[0].material_override as ShaderMaterial).set_shader_parameter("hue", Color(1.0, .66, .12) if gold else Color(.50, .16, .95)); if gold: o[0].scale = Vector3.ONE * 1.2; var l := OmniLight3D.new(); l.light_color = Color(1, .75, .3); l.light_energy = 1.6; l.omni_range = 4.0; o[0].add_child(l)
## pipes of the great organ fall where a shadow has warned him, and stand there for a while
func rain_of_pipes(h: Player) -> void:
	var n := 4 if act == 1 else 3; for i in n: var a := randf() * TAU; var r := 0.0 if i == 0 else randf_range(3.5, 8.5); var p := h.global_position + Vector3(h.velocity.x, 0, h.velocity.z) * .5 + Vector3(cos(a) * r, 0, sin(a) * r); p.y = Game.main.life.ground(p.x, p.z) + .06; if Vector2(p.x - home.x, p.z - home.z).length() < 40.0: pipes.append({"n": null, "p": p, "t": -i * .22, "r": randf_range(.55, .8), "hit": false})
func pipe(q: Dictionary, dt: float) -> void:
	q.t += dt; if q.t < 0.0: return
	if q.n == null:
		q.n = Node3D.new(); Game.main.add_child(q.n); q.n.global_position = q.p; var m := MeshInstance3D.new(); var c := CylinderMesh.new(); c.top_radius = q.r; c.bottom_radius = q.r * .86; c.height = 7.5; c.radial_segments = 20; m.mesh = c; var mt := StandardMaterial3D.new(); mt.albedo_color = Color(.30, .25, .16); mt.metallic = .7; mt.roughness = .42; m.material_override = mt; q.n.add_child(m); m.name = "pipe"; m.position.y = 60; var sh := MeshInstance3D.new(); var d := QuadMesh.new(); d.size = Vector2.ONE * 3.2; sh.mesh = d; sh.rotation.x = -PI / 2; var sm := StandardMaterial3D.new(); sm.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED; sm.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA; sm.albedo_color = Color(.55, .08, .12, 0.0); var g := GradientTexture2D.new(); g.fill = GradientTexture2D.FILL_RADIAL; g.fill_from = Vector2(.5, .5); g.fill_to = Vector2(1, .5); var gr := Gradient.new(); gr.set_color(0, Color(1, 1, 1, .85)); gr.set_color(1, Color(1, 1, 1, 0)); gr.add_point(.72, Color(1, 1, 1, .9)); gr.add_point(.78, Color(1, 1, 1, .0)); g.gradient = gr; sm.albedo_texture = g; sh.material_override = sm; sh.name = "mark"; q.n.add_child(sh)
	var pi_: MeshInstance3D = q.n.get_node("pipe"); var mk: MeshInstance3D = q.n.get_node("mark"); const WARN := 1.35
	if q.t < WARN: mk.material_override.albedo_color.a = smoothstep(0.0, .25, q.t) * (.75 + .25 * sin(q.t * 18.0)); mk.scale = Vector3.ONE * lerpf(.5, 1.0, q.t / WARN); pi_.position.y = lerpf(46.0, 3.2, pow(clampf((q.t - WARN + .42) / .42, 0, 1), 2.0)) if q.t > WARN - .42 else 60.0
	elif not q.hit:
		q.hit = true; mk.visible = false; pi_.position.y = 3.2; pi_.rotation = Vector3(randf_range(-.06, .06), 0, randf_range(-.06, .06)); Snd.at("sfx_pipe", q.p, 3, randf_range(.85, 1.15)); Game.fx.slam(q.p, 2.6); Game.shake(.4); var h: Player = Game.hero; if Vector2(h.global_position.x - q.p.x, h.global_position.z - q.p.z).length() < 1.7 and absf(h.global_position.y - q.p.y) < 3.0: h.hit(2.5, q.p)
		var b := StaticBody3D.new(); b.collision_layer = 8; b.collision_mask = 0; var c := CollisionShape3D.new(); var y := CylinderShape3D.new(); y.radius = q.r; y.height = 7.0; c.shape = y; c.position.y = 3.2; b.add_child(c); q.n.add_child(b)
	elif q.t > 6.5: pi_.position.y -= dt * 5.0; if q.t > 8.2: q.n.queue_free(); pipes.erase(q)
## two more of him, made of nothing
func doubles() -> void:
	for q in twins: if is_instance_valid(q.b): q.b.queue_free()
	twins.clear()
	for i in 2:
		var b := Body.make("maestro", high); b.nm = ""; Game.main.add_child(b); b.grey = .85; b.veil = .25; for m in b.mats: m.set_shader_parameter("wild", .8)
		b.play("idle"); twins.append({"b": b, "a": (i + 1) * TAU / 3.0, "t": randf_range(1.0, 2.5), "c": false, "k": 0})
func twin(q: Dictionary, dt: float) -> void:
	if not is_instance_valid(q.b): return
	var h: Player = Game.hero; var b: Body = q.b; var c := h.global_position; var a: float = atan2(global_position.x - c.x, global_position.z - c.z) + q.a; var r := clampf(global_position.distance_to(c), 7.0, 15.0); var w := c + Vector3(sin(a), 0, cos(a)) * r; w.y = Game.main.life.ground(w.x, w.z); b.global_position = w if b.global_position.distance_to(w) > 12.0 else b.global_position.move_toward(w, dt * 5.0); b.rotation.y = atan2(c.x - b.global_position.x, c.z - b.global_position.z); q.t -= dt
	if q.t < .55 and not q.c: q.c = true; b.play("cast", .15, 1.2, 0.0)
	if q.t < 0.0: q.t = randf_range(3.2, 5.0); q.c = false; var p := b.global_position + Vector3(0, high * .72, 0); note(p, (c + Vector3(0, .9, 0) - p).normalized() * 12.0, false); b.play("idle", .6)
	if h.st == "attack" and h.swt > .1 and h.global_position.distance_to(b.global_position) < 2.6: Game.fx.hit(b.global_position + Vector3(0, 1.6, 0), Color(.6, .3, 1), 1.8); Snd.at("sfx_wisp_orb_1", b.global_position, 2, .5); b.queue_free()
func _physics_process(dt: float) -> void:
	if ended: velocity = Vector3(0, velocity.y - 20 * dt, 0); move_and_slide(); return
	if st == "kneel":
		t += dt; open -= dt; velocity = Vector3(0, velocity.y - 20 * dt, 0); move_and_slide(); body.rotation.y = face; if t > .35: say("freed", .3, 0.0, .55)
		if open <= 0.0: rise()
		return
	super(dt)
## the last of his strength. What follows is told in finale.gd
func last() -> void:
	if ended: return
	ended = true; open = 0.0; clear(); for o in orbs: if is_instance_valid(o[0]): o[0].queue_free()
	orbs.clear(); Game.main.finale.begin(self)
## Lio's song, heard in the middle of the fight: for a moment he forgets what he is
func shaken() -> void: if open <= 0.0 and not ended: broken(Game.hero)

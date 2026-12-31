class_name Starfall extends Node3D
## A star comes down: it tears across the whole sky over his head, the eye rides behind it, it strikes, and the land shakes.
const F := 3.75
var goal := Vector3.ZERO; var from := Vector3.ZERO; var way := Vector3.FORWARD; var p0 := Vector3.ZERO; var tm := 0.0; var down := false; var over := false; var tail := MeshInstance3D.new(); var mat: ShaderMaterial; var lamp := OmniLight3D.new(); var skip := false; var roar: AudioStreamPlayer; var pit: ShaderMaterial; var hot := 1.0; var smoke := 0.0; var hush := 0.0
static func can_see(a: Vector3, b: Vector3) -> bool:
	for i in range(1, 12): var q := a.lerp(b, i / 12.0); if World.h(q.x, q.z) > q.y - .3: return false
	return true
static func make(v: Vector3) -> Starfall: var s := Starfall.new(); s.goal = v; return s
func _ready() -> void:
	var h: Player = Game.hero; p0 = h.global_position; way = goal - p0; way.y = 0; way = way.normalized(); from = goal - way * 430.0 + Vector3(0, 265.0, 0) + way.cross(Vector3.UP) * 40.0; var q := QuadMesh.new(); q.size = Vector2.ONE; tail.mesh = q; mat = Kit.sm("comet"); tail.material_override = mat; tail.custom_aabb = AABB(Vector3(-200, -200, -200), Vector3(400, 400, 400)); tail.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF; add_child(tail); lamp.omni_range = 110; lamp.light_color = Color(1, .78, .50); lamp.shadow_enabled = false; add_child(lamp)
	Game.hud.film_to = 1.0; h.lock = true; h.velocity = Vector3.ZERO; h.inv = 12.0; h.face = atan2(-way.x, -way.z); h.lastface = h.face; roar = AudioStreamPlayer.new(); roar.stream = load("res://audio/sfx/sfx_star_roar.mp3"); roar.volume_db = 3.0 + linear_to_db(Snd.vol.sound + .001); add_child(roar); roar.play(); place(); cut(shot())
	for w in Game.wild: if is_instance_valid(w) and not w.on and w.global_position.distance_to(goal) < 90.0: get_tree().create_timer(randf_range(1.4, 3.0), false).timeout.connect(func(): if is_instance_valid(w) and not w.on: w.scare(goal))
func at(t: float) -> Vector3: return from.lerp(goal, pow(clampf(t / F, 0, 1), 1.30))
func cut(s: Array) -> void: Game.cam.shot = s; Game.cam.position = s[0]; Game.cam.look_at(s[1]); Game.cam.fov = s[3]
func shot() -> Array:
	var s := at(tm); var side := way.cross(Vector3.UP)
	if tm < 1.75: var e := p0 + way * 3.7 + side * 1.1; e.y = maxf(World.h(e.x, e.z) + .55, p0.y + .45); return [e, s.lerp(p0 + Vector3(0, 1.5, 0), .10), 99.0, lerpf(58.0, 50.0, tm / 1.75)]   # from the grass at his feet, up into the sky
	if tm < 2.80: var d := (at(tm + .05) - s).normalized(); return [s - d * 30.0 + Vector3(0, 11.0, 0) + side * 21.0, s + d * 26.0, 99.0, 58.0]   # behind it, and down with it
	var e2 := p0 - way * 5.4 - side * 1.9; e2.y = maxf(World.h(e2.x, e2.z) + 1.3, p0.y + 2.0); return [e2, goal + Vector3(0, 7.0 if not down else 5.0, 0), 99.0, lerpf(46.0, 38.0, clampf((tm - 2.8) / 3.0, 0, 1))]   # over his shoulder, where it strikes
func place() -> void:
	var s := at(tm); var d := (at(minf(tm + .04, F)) - at(tm - .04)).normalized(); if d.length() < .5: d = (goal - from).normalized()
	tail.global_transform = Transform3D(Basis.looking_at(-d, Vector3.UP if absf(d.y) < .95 else Vector3.RIGHT), s); var g := clampf(tm / F, 0, 1); mat.set_shader_parameter("wide", lerpf(30.0, 10.0, g)); mat.set_shader_parameter("long_", lerpf(300.0, 130.0, g)); mat.set_shader_parameter("power", smoothstep(0.0, .35, tm) * (1.0 + .25 * sin(tm * 40.0))); lamp.global_position = s + Vector3(0, 3, 0); lamp.light_energy = 7.0 * smoothstep(0.0, .6, tm)
func _process(dt: float) -> void:
	tm += dt; var h: Player = Game.hero
	if not over:
		h.lock = true; h.velocity.x = 0; h.velocity.z = 0; h.poser.sky = move_toward(h.poser.sky, 1.0 if tm < F else 0.0, dt * 3.0)
		if not down and tm > .5 and (Keys.hit("use") or Keys.hit("jump") or Keys.hit("attack") or skip):
			for q in ["use", "jump", "attack"]: Keys.eat(q)
			if roar: roar.stop()
			tm = F
		if tm > 1.75 and h.face != atan2(way.x, way.z): h.face = atan2(way.x, way.z)
		if not down:
			place(); var s := at(tm); for i in 3: Game.fx.put(3, s + Game.fx.rv(1.5), Game.fx.rv(9.0) + Vector3(0, -6, 0), .5, .08, randf_range(.5, 1.1), Color(1, .72, .30), 9, 0, .5)
			Game.cam.shk = maxf(Game.cam.shk, .0); if tm >= F: strike()
		var sh := shot(); var j := clampf((tm - .6) / 3.0, 0.0, 1.0) * .045 if not down else maxf(0.0, 1.0 - (tm - F) / 1.3) * .20; sh[0] += Vector3(sin(tm * 47), sin(tm * 53), sin(tm * 41)) * j * (1.0 if tm < 2.8 or down else .5); Game.cam.shot = sh
		if tm > F + 2.7: end()
	if down: # the ground cools down slowly
		hot = maxf(.25, hot - dt * .012); pit.set_shader_parameter("heat", hot * smoothstep(0.0, .15, tm - F)); lamp.light_energy = lerpf(lamp.light_energy, 1.6 * hot, 1 - exp(-dt * 2.4)); lamp.omni_range = lerpf(lamp.omni_range, 16.0, 1 - exp(-dt * 1.2)); smoke -= dt
		if smoke < 0 and tm < F + 40.0: smoke = .16; Game.fx.put(0, goal + Game.fx.rv(1.8) * Vector3(1, .1, 1), Vector3(.5, randf_range(1.6, 3.0), .2), .8, 3.6, 2.6, Color(.30, .27, .28, .50), -.2)
func end() -> void:
	over = true; Game.hud.film_to = 0.0; Game.hero.poser.sky = 0.0; Game.cam.shot = []; Game.hero.lock = false; Game.hero.inv = 1.0; Game.cam.yaw = atan2(-way.x, -way.z); Game.cam.pitch = .16; Game.hud.toast("A star has fallen! Follow the light and reach it before it fades.", 6)
func strike() -> void:
	down = true; tail.visible = false; tm = F; Snd.play("sfx_star_boom", 5); Snd.play("sfx_slam", 0, .7); Game.hud.white = 1.0; Game.rumble(1.0, .8); lamp.omni_range = 140; lamp.light_energy = 16; lamp.light_color = Color(1, .82, .58); lamp.global_position = goal + Vector3(0, 4, 0); var fx = Game.fx; fx.slam(goal, 12.0); Game.stir(goal, 16.0); add_pit()
	fx.put(2, goal + Vector3(0, 1.5, 0), Vector3.ZERO, 5.0, 44.0, .60, Color(1, .93, .75, .95)); fx.put(9, goal + Vector3(0, .4, 0), Vector3.ZERO, 2.0, 60.0, 1.3, Color(1, .90, .70, .5)); for i in 3: fx.put(10, goal + Vector3(0, 3.0 + i * 2.0, 0), Vector3(0, 3.0 + i * 2.0, 0), 20.0 - i * 4.0, 5.0, .9 + i * .35, [Color(1, .92, .72), Color(1, .60, .20), Color(1, .34, .08)][i])
	for i in 26: fx.put(0, goal + fx.rv(2.0) + Vector3(0, 1.5, 0), fx.rv(1.0).normalized() * randf_range(4, 13) + Vector3(0, 7, 0), 2.2, 7.5, randf_range(.6, 1.3), [Color(1, .72, .28, .95), Color(1, .42, .10, .95)][i % 2], 1.0, 0, 1.4)
	for i in 46: var a := randf() * TAU; var o := Vector3(cos(a), 0, sin(a)); fx.put(5, goal + o * 1.4, o * randf_range(3, 13) + Vector3(0, randf_range(9, 24), 0), randf_range(.4, 1.3), .3, randf_range(1.6, 2.9), Color(.30, .20, .13) * randf_range(.6, 1.4), 14, randf_range(-8, 8), .15)
	for i in 34: var a := i * TAU / 34; var o := Vector3(cos(a), 0, sin(a)); fx.put(0, goal + o * 2.0, o * randf_range(12, 19) + Vector3(0, randf_range(.5, 2.5), 0), 2.4, 10.0, randf_range(1.3, 2.3), Color(.72, .62, .50, .8), 0, 0, 1.6)
	for i in 26: fx.put(0, goal + fx.rv(1.2), Vector3(randf_range(-1.6, 1.6), randf_range(9, 30), randf_range(-1.6, 1.6)), 2.4, 9.5, randf_range(1.8, 3.2), Color(.55, .42, .33, .85), 3, 0, .9)
	for i in 50: fx.put(3, goal + Vector3(0, .8, 0), fx.rv(1.0).normalized() * randf_range(8, 26) + Vector3(0, 12, 0), .55, .08, randf_range(.7, 1.8), [Color(1, .70, .28), Color(.70, .92, 1)][i % 2], 12, 0, .5)
	for i in 30: fx.put(7, goal + fx.rv(5.0) + Vector3(0, 4, 0), Vector3(0, 1.0, 0) + fx.rv(1.0), .5, .05, randf_range(2.0, 4.5), [Color(.75, .93, 1), Color(1, .88, .55)][i % 2], -.2)
## the bowl and its rim, laid on the land as it lies there
func add_pit() -> void:
	var v := PackedVector3Array(); var u := PackedVector2Array(); var ix := PackedInt32Array(); var R := 11; var S := 44; var y0 := World.h(goal.x, goal.z)
	for r in R: for s in S: var a := s * TAU / S; var k := r / (R - 1.0); var d := .15 + k * 5.2 * (1.0 + .10 * sin(a * 5.0 + goal.x) + .07 * sin(a * 11.0)); var x := goal.x + cos(a) * d; var z := goal.z + sin(a) * d; var rim := exp(-pow((k - .62) / .17, 2.0)) * (.72 + .13 * sin(a * 7.0 + 1.0) + .06 * sin(a * 13.0)) + .07 * (1.0 - k) + .05 * (1.0 - smoothstep(.8, 1.0, k)); v.append(Vector3(x - goal.x, World.h(x, z) - y0 + rim, z - goal.z)); u.append(Vector2(k, s / float(S)))
	for r in R - 1: for s in S: var a := r * S + s; var b := r * S + (s + 1) % S; ix.append_array([a, b, a + S, b, b + S, a + S])
	var st := SurfaceTool.new(); st.begin(Mesh.PRIMITIVE_TRIANGLES); for i in ix: st.set_uv(u[i]); st.set_smooth_group(0); st.add_vertex(v[i])
	st.index(); st.generate_normals(); var m := MeshInstance3D.new(); m.mesh = st.commit(); pit = Kit.sm("crater"); m.material_override = pit; add_child(m); m.global_position = Vector3(goal.x, y0, goal.z)
	for i in 13: var a := i * TAU / 13 + randf() * .3; var d := randf_range(3.2, 4.6); var o := World.on(goal.x + cos(a) * d, goal.z + sin(a) * d); var n := Kit.node(["rock0", "rock1"][i % 2], o - Vector3(0, .15, 0), randf() * TAU, randf_range(.22, .55)) if Kit.M.has("rock0") else null; if n: add_child(n); n.rotation = Vector3(randf_range(-.5, .5), randf() * TAU, randf_range(-.5, .5))

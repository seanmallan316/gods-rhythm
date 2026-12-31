class_name Wildfire extends Node3D
## Dry lightning sets a wood alight. The fire creeps from tree to tree round an animal that cannot get out. He beats the flames down, or rolls through them, or prays for rain.
class Blaze extends Node3D:
	var heat := 0.0; var to := 1.0; var mat: ShaderMaterial; var burn: ShaderMaterial; var mm: MultiMeshInstance3D; var r := 2.0; var tall := 3.0; var lamp: OmniLight3D; var smoke := 0.0; var grow := 0.0; var dead := false; var hurt_t := 0.0
	static func make(p: Vector3, r_: float, tall_: float, lit := true) -> Blaze:
		var b := Blaze.new(); b.r = r_; b.tall = tall_; b.position = p; var q := QuadMesh.new(); q.size = Vector2.ONE; var m := MultiMesh.new(); m.transform_format = MultiMesh.TRANSFORM_3D; m.use_custom_data = true; m.mesh = q; var n := 17; m.instance_count = n + 11
		for i in n:
			var c := i < 5; var a := i * 2.4; var d := (.18 if c else sqrt((i - 4.0) / (n - 5.0))) * r_; var s := tall_ * (randf_range(.80, 1.05) if c else randf_range(.30, .58)); var x := cos(a) * d; var z := sin(a) * d
			m.set_instance_transform(i, Transform3D(Basis.from_scale(Vector3.ONE * s), Vector3(x, World.h(p.x + x, p.z + z) - p.y - .15, z))); m.set_instance_custom_data(i, Color(randf(), 1.0, .62 if c else .80, 0))
		for i in 11: # and up in the crown
			var a := i * 2.4; var d := r_ * randf_range(.3, 1.5); var s := tall_ * randf_range(.26, .46); m.set_instance_transform(n + i, Transform3D(Basis.from_scale(Vector3.ONE * s), Vector3(cos(a) * d, tall_ * randf_range(.48, .86), sin(a) * d))); m.set_instance_custom_data(n + i, Color(randf(), 1.0, .85, 0))
		b.mm = MultiMeshInstance3D.new(); b.mm.multimesh = m; b.mat = Kit.sm("flame"); b.mm.material_override = b.mat; b.mm.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF; b.mm.custom_aabb = AABB(Vector3(-r_ - 3, -3, -r_ - 3), Vector3(r_ * 2 + 6, tall_ * 1.6 + 5, r_ * 2 + 6)); b.add_child(b.mm); b.mat.set_shader_parameter("heat", 0.0)
		if lit: b.lamp = OmniLight3D.new(); b.lamp.light_color = Color(1, .50, .16); b.lamp.omni_range = r_ * 5.0; b.lamp.shadow_enabled = false; b.lamp.position.y = 2.0; b.lamp.light_energy = 0.0; b.add_child(b.lamp)
		return b
	func _ready() -> void: # the black ring it leaves on the ground
		var st := SurfaceTool.new(); st.begin(Mesh.PRIMITIVE_TRIANGLES); var N := 22; var R := r * 1.75
		for i in 4 * N: st.set_uv(Vector2((i / N) / 3.0, 0)); var a := (i % N) * TAU / N; var d := (i / N) / 3.0 * R; var x := cos(a) * d; var z := sin(a) * d; st.set_normal(Vector3.UP); st.add_vertex(Vector3(x, World.h(position.x + x, position.z + z) - position.y + .05, z))
		for i in 3: for j in N: var a := i * N + j; var b := i * N + (j + 1) % N; for z in [a, b, a + N, b, b + N, a + N]: st.add_index(z)
		var m := MeshInstance3D.new(); m.mesh = st.commit(); burn = Kit.sm("scorch"); m.material_override = burn; m.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF; add_child(m)
	func cool(v: float) -> void:
		if dead: return
		heat -= v; hurt_t = 1.2; for i in 5: Game.fx.put(0, global_position + Game.fx.rv(r * .7) * Vector3(1, .2, 1) + Vector3(0, .8, 0), Vector3(randf_range(-.6, .6), randf_range(1.5, 3.0), randf_range(-.6, .6)), .7, 2.4, 1.3, Color(.62, .62, .66, .6), -.2)
		Game.fx.sparks(global_position + Vector3(0, 1.0, 0), 9, Color(1, .60, .20), 1.4); Snd.at("sfx_fire", global_position, 0, 1.4)
		if heat <= .06: heat = 0.0; dead = true; Snd.at("sfx_water_zap", global_position, -4, .6); Game.fx.puff(global_position + Vector3(0, .6, 0))
	func _process(dt: float) -> void:
		hurt_t -= dt; grow = minf(1.0, grow + dt * .5); if not dead: heat = move_toward(heat, to, dt * (.75 if grow < 1.0 else .05 if hurt_t < 0.0 else 0.0))
		mat.set_shader_parameter("heat", heat); mm.visible = heat > .01; burn.set_shader_parameter("grown", grow); burn.set_shader_parameter("heat", clampf(heat + .35 * grow, 0, 1)); if lamp: lamp.light_energy = heat * (3.4 + sin(Time.get_ticks_msec() * .013) * .5 + sin(Time.get_ticks_msec() * .031) * .4)
		smoke -= dt; if smoke < 0.0 and (heat > .1 or dead and grow > .99 and randf() < .3): smoke = .20; Game.fx.put(0, global_position + Vector3(randf_range(-r, r) * .5, tall * (.75 if heat > .1 else .1), randf_range(-r, r) * .5), Vector3(.9, randf_range(2.0, 3.6), .4), 1.0, 5.0, 3.4, Color(.17, .15, .16, .50 if heat > .1 else .22), -.25)
		if randf() < dt * 9.0 * heat: Game.fx.put(3, global_position + Game.fx.rv(r * .6) * Vector3(1, .1, 1) + Vector3(0, 1.2, 0), Vector3(randf_range(-.4, 1.6), randf_range(2.4, 5.5), randf_range(-.6, .8)), .09, .02, randf_range(.9, 1.9), Color(1, .62, .20), -1.0, 0, .4)
var c := Vector3.ZERO; var T := []; var B: Array = []; var beast: Wild; var tm := 0.0; var lit := 0; var out := false; var next := 26.0; var gone := 0.0; var noise: AudioStreamPlayer3D; var fork: MeshInstance3D; var ft := 0.0; var singe := 0.0
## a stand of trees he can see, away from houses. [place, its trees]
static func find(p: Vector3) -> Array:
	for i in 30:
		var a: float = Game.cam.yaw + PI + randf_range(-.8, .8) * (1.0 + i * .08); var r := randf_range(26, 46); var v := World.on(p.x + sin(a) * r, p.z + cos(a) * r); if v.y < 2.0 or absf(v.y - p.y) > 12.0 or World.normal(v.x, v.z, 5.0).y < .90 or Game.main.wrath.houses.any(func(h): return h.p.distance_to(v) < 34.0): continue
		var L: Array = Game.main.flora.trees(v, 13.0).filter(func(q): return q[1] != "bush"); if L.size() < 3: continue
		L.sort_custom(func(x, y): return x[0].distance_squared_to(p) < y[0].distance_squared_to(p)); return [v, L.slice(0, 6)]
	return []
static func start(q: Array) -> Wildfire: var w := Wildfire.new(); w.c = q[0]; w.T = q[1]; Game.main.wrath.add_child(w); return w
func _ready() -> void:
	noise = AudioStreamPlayer3D.new(); noise.stream = load("res://audio/sfx/amb_blaze.mp3"); (noise.stream as AudioStreamMP3).loop = true; noise.unit_size = 16.0; noise.max_distance = 140.0; noise.volume_db = -40; add_child(noise); noise.global_position = c + Vector3(0, 2, 0)
	beast = Wild.born("fernhorn", c); beast.name = "caught"; add_child(beast); beast.home = c; beast.root = c
	var p: Vector3 = Game.hero.global_position; var t0: Vector3 = T[0][0]; var u := t0 - p; u.y = 0; u = u.normalized(); var s := u.cross(Vector3.UP); Game.sky.storm_to = .34; Game.sky.wt = 150.0
	if not Film.can(): strike(); while lit < 4 and lit < T.size(): kindle()
	if B: tell(); return
	var h: Player = Game.hero; h.face = atan2(u.x, u.z); h.lastface = h.face; Snd.play("sfx_thunder_far_2", 2); var e1 := Film.clear_way(t0, 12.0, 2.0, -u); var e2 := Film.clear_way(c, 15.0, 7.0, s); var e3 := Film.clear_way(c, 4.6, 1.2, -u)
	Film.roll(9.6, func(t: float) -> Array:
		if t < 1.7: return [Film.over_land(p - u * 4.4 + s * 1.5 + Vector3(0, 1.0, 0), .8), t0 + Vector3(0, 9.0, 0), 54.0]
		if t < 4.0: return [Film.over_land(t0 + e1 * (13.5 - (t - 1.7) * .9) + Vector3(0, 1.6, 0), 1.2), t0 + Vector3(0, 4.2, 0), 58.0]
		if t < 6.4: var g := (t - 5.2) * .10; return [Film.over_land(c + e2.rotated(Vector3.UP, g) * 16.0 + Vector3(0, 7.5, 0), 4.0), c + Vector3(0, 2.0, 0), 58.0]
		if t < 8.2: var b := beast.global_position; return [Film.over_land(b + e3 * (4.7 - (t - 6.4) * .3) + Vector3(0, 1.3, 0), .9), b + Vector3(0, 1.0, 0), 44.0]
		return [Film.over_land(p - u * 4.8 - s * 1.5 + Vector3(0, 2.1, 0), .9), c + Vector3(0, 2.0, 0), 50.0],
		[[.5, func(): Film.title("Fire in the Woods", "A fernhorn is caught in the flames")], [1.9, strike, true], [3.3, kindle, true], [4.1, kindle, true], [4.9, kindle, true], [6.5, func(): beast.voice(false, 4)]], tell)
func tell() -> void: Game.hud.toast("Beat the flames down with {attack}, or {roll} right through them. Do not stand in the fire!%s" % (" The Song of Still Waters is a prayer for rain." if Game.flag("song_still") else ""), 9)
func strike() -> void: # the fork of light, the crack, and the tree stands in flames
	var p: Vector3 = T[0][0]; Snd.play("sfx_bolt", 5); Game.sky.flash = 1.0; Game.hud.white = .55; Game.shake(.8); Game.rumble(1.0, .4); Film.kick(2.0); ft = .34; fork = MeshInstance3D.new(); var im := ImmediateMesh.new(); var m := StandardMaterial3D.new(); m.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED; m.albedo_color = Color(.86, .92, 1.0); m.cull_mode = BaseMaterial3D.CULL_DISABLED; fork.material_override = m; fork.mesh = im; add_child(fork)
	im.surface_begin(Mesh.PRIMITIVE_TRIANGLES); var a := p + Vector3(randf_range(-14, 14), 95.0, randf_range(-14, 14)); var e: Vector3 = Game.cam.global_position; bolt(im, a, p + Vector3(0, 2.0, 0), 13, .17, e); for i in 3: var q = a.lerp(p, .25 + .2 * i) + Game.fx.rv(2.0); bolt(im, q, q + Vector3(randf_range(-20, 20), -24, randf_range(-20, 20)), 6, .06, e)
	im.surface_end(); Game.fx.put(8, p + Vector3(0, 5, 0), Vector3.ZERO, 3.0, 16.0, .4, Color(1, .95, .85)); Game.fx.chips(p + Vector3(0, 4, 0), 26, Color(.50, .34, .20)); Game.fx.leaves(p + Vector3(0, 6, 0), 26, Color(1, .55, .15), 2.4); Game.stir(p, 9.0); kindle(); noise.play()
	for w in Game.wild: if is_instance_valid(w) and w != beast and not w.on and w.global_position.distance_to(p) < 70.0: w.scare(p)
func bolt(im: ImmediateMesh, a: Vector3, b: Vector3, n: int, w: float, e: Vector3) -> void:
	var o := a
	for i in range(1, n + 1):
		var q := a.lerp(b, i / float(n)); if i < n: q += Game.fx.rv(3.4) * Vector3(1, .3, 1)
		var s := (q - o).cross(e - o).normalized() * w * (1.0 - .5 * i / n); for z in [o - s, o + s, q - s, o + s, q + s, q - s]: im.surface_add_vertex(z)
		o = q
func kindle() -> void: # the next tree catches
	if lit >= T.size(): return
	var q: Array = T[lit]; lit += 1; var b := Blaze.make(q[0], 1.7 + .25 * q[3], 4.6 * q[3] + 1.2, lit <= 3); add_child(b); B.append(b); Snd.at("sfx_fire", q[0], 5, .8); Game.fx.leaves(q[0] + Vector3(0, 4.5 * q[3], 0), 12, Color(1, .50, .12), 1.8); Game.main.flora.tint(q[2]) if Game.main.flora.has_method("tint") else null
func burning() -> int: return B.filter(func(b): return not b.dead).size()
func struck(p: Vector3, r: float) -> void: for b in B: if not b.dead and b.hurt_t < .84 and Vector2(b.global_position.x - p.x, b.global_position.z - p.z).length() < r + b.r + .5: b.cool(.30)
func rain() -> void: # an answered prayer
	if out: return
	Game.sky.storm = maxf(Game.sky.storm, .8); Game.sky.storm_to = 1.0; Game.sky.wt = 45.0; Game.hud.toast("God sends the rain!", 4); for b in B: b.to = 0.0
func _process(dt: float) -> void:
	tm += dt; if ft > 0.0: ft -= dt; fork.visible = fmod(ft, .09) > .025; if ft <= 0.0: fork.queue_free()
	var n := burning(); noise.volume_db = lerpf(noise.volume_db, linear_to_db(clampf(n / 3.0, 0.0, 1.0) * Snd.vol.sound + .001) + 2.0, 1 - exp(-dt * 2)); var h: Player = Game.hero; var p := h.global_position; singe -= dt
	if out: gone += dt; if gone > 40.0 and p.distance_to(c) > 90.0 or gone > 200.0: queue_free()
	if out: return
	if is_instance_valid(beast): beast.graze_to = 0.0; beast.face += sin(tm * 2.3) * dt * 1.6; var d := beast.global_position - c; d.y = 0; if d.length() > 1.6: var q := c + d.normalized() * 1.6; beast.global_position = Vector3(q.x, beast.global_position.y, q.z)
	if is_instance_valid(Film.now): return
	for b in B:
		if b.dead: continue
		if b.to == 0.0 or Game.sky.storm > .62: b.heat -= dt * .22; if b.heat <= .05: b.cool(.1)
		var d := Vector2(b.global_position.x - p.x, b.global_position.z - p.z).length(); if d > b.r * .95 or absf(p.y - b.global_position.y) > 3.0: continue
		if h.st == "roll": b.cool(dt * 1.7)
		elif singe < 0.0 and h.inv <= 0.0: singe = 1.0; h.hit(1, b.global_position)
	next -= dt; if next < 0.0 and n > 0 and Game.sky.storm < .5: next = 24.0; kindle()
	if n == 0 and lit > 0: saved(p.distance_to(c) < 70.0)
	elif tm > 170.0 or p.distance_to(c) > 190.0: rain(); tm = -60.0
func saved(near_: bool) -> void:
	out = true; Game.sky.storm_to = 0.0; Game.sky.wt = 240.0; if not is_instance_valid(beast): return
	beast.home = World.on(c.x + 14, c.z + 9); beast.root = beast.home; if not near_: return
	Game.put("fires", Game.num("fires") + 1); beast.friend = 60.0; Snd.play("sfx_restore_1", 0); Game.main.wilds.jewels(Game.hero.global_position + Vector3(0, 1.3, 0), 18); var n := Game.num("fires"); var tell2 := func(): Game.hud.found("The wood is saved", "%s\\n%s" % ["The fernhorn is free, and the trees will grow green again.", "Fires put out: %d" % n], "relics"); if n % 2 == 1: Game.main.wilds.give("vessel" if n % 4 == 1 else "shard")
	Game.keep(); if not Film.can(): tell2.call(); return
	var b0 := c; Film.roll(4.6, func(t: float) -> Array: var g := t * .16; var b := beast.global_position if is_instance_valid(beast) else b0; return [Film.over_land(b + Vector3(sin(g), 0, cos(g)) * (5.0 + t * .5) + Vector3(0, 1.7 + t * .3, 0), .9), b + Vector3(0, 1.0, 0), 46.0], [[.4, func(): beast.voice(false, 3)]], tell2)

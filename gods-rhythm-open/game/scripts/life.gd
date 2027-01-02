extends Node3D
## What waits near him wakes; what he leaves behind sleeps again.
var made := {}; var picks := []; var chests := {}; var tick := 0.0; var n := 0; var night_t := 20.0; var birds: MultiMeshInstance3D; var flock := []; var mounts := []; var gem_mesh := {}; var glow_t := 0.0; var lampl: Array[OmniLight3D] = []; var room: Node3D; var quest := {}
func _ready() -> void:
	for i in 4:
		var l := OmniLight3D.new(); l.light_color = Color(1, .72, .38); l.omni_range = 11; l.light_energy = 0; l.shadow_enabled = false; add_child(l); lampl.append(l)
	make_birds(); var b = Boat.new(); b.name = "boat"; add_child(b); var d: Array = Game.main.places.docks[0]; b.face = d[1]; b.global_position = d[0] + Vector3(sin(d[1]), 0, cos(d[1])) * 1.0 + Vector3(cos(d[1]), 0, -sin(d[1])) * 3.6
	for q in [["darach", 2.35, -900, 215, "Darach"], ["darach", 2.0, -300, 960, "Pony"], ["darach", 1.95, -318, 975, "Pony"], ["darach", 2.05, -280, 985, "Pony"], ["darach", 2.0, 560, 1120, "Pony"], ["darach", 1.95, 575, 1138, "Pony"], ["darach", 2.0, 1000, 860, "Pony"], ["darach", 2.0, 60, -120, "Pony"], ["darach", 1.95, 80, -100, "Pony"]]:
		var m = Mount.mk(q[0], q[1], World.on(q[2], q[3])); m.nm = q[4]; add_child(m); mounts.append(m)
		if q[4] == "Darach": Game.horse = m; m.mat.set_shader_parameter("glow", Color(.10, .28, .08))
		else: m.mat.set_shader_parameter("dye", [Color(3.0, 1.75, 1.1), Color(4.2, 3.7, 3.2), Color(1.9, 1.15, .85), Color(3.2, 2.6, 2.1)][mounts.size() % 4])
	var g = Mount.mk("rimewing", 3.0, World.on(118, -1836), true); g.nm = "The Rimewing"; g.wild = false; add_child(g); mounts.append(g); Game.griffin = g
func make_birds() -> void:
	var v := PackedVector3Array([Vector3(0, 0, .3), Vector3(0, 0, -.25), Vector3(-.9, 0, -.05), Vector3(0, 0, .3), Vector3(.9, 0, -.05), Vector3(0, 0, -.25)]); var A := []; A.resize(Mesh.ARRAY_MAX); A[Mesh.ARRAY_VERTEX] = v; A[Mesh.ARRAY_NORMAL] = PackedVector3Array([Vector3.UP, Vector3.UP, Vector3.UP, Vector3.UP, Vector3.UP, Vector3.UP]); var m := ArrayMesh.new(); m.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES, A)
	var s := Shader.new(); s.code = "shader_type spatial; render_mode cull_disabled, unshaded; void vertex(){ float f = sin(TIME*9.0+INSTANCE_CUSTOM.x*40.0)*step(.35,fract(TIME*.13+INSTANCE_CUSTOM.x)); VERTEX.y += abs(VERTEX.x)*f*.6; } void fragment(){ ALBEDO = mix(vec3(.95,.96,1.0),vec3(.25,.27,.36),step(.6,COLOR.r)); }"
	var mt := ShaderMaterial.new(); mt.shader = s; var mm := MultiMesh.new(); mm.transform_format = MultiMesh.TRANSFORM_3D; mm.use_colors = true; mm.use_custom_data = true; mm.mesh = m; mm.instance_count = 26; birds = MultiMeshInstance3D.new(); birds.multimesh = mm; birds.material_override = mt; birds.custom_aabb = AABB(Vector3(-9999, -999, -9999), Vector3(19999, 1999, 19999)); birds.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF; add_child(birds)
	for i in 26: flock.append([randf() * TAU, randf_range(14, 60), randf_range(14, 42), randf_range(.08, .22) * (1 if randf() < .7 else -1), Vector3.ZERO, 0.0]); mm.set_instance_color(i, Color(randf(), 1, 1)); mm.set_instance_custom_data(i, Color(randf(), 0, 0))
func fly_birds(dt: float, p: Vector3) -> void:
	for i in flock.size():
		var f: Array = flock[i]
		var fresh := false
		if f[4] == Vector3.ZERO or Vector2(f[4].x - p.x, f[4].z - p.z).length() > 170: var a := randf() * TAU; f[4] = p + Vector3(cos(a), 0, sin(a)) * randf_range(20, 120); fresh = true
		f[0] += dt * f[3] * 2.2; var d := Vector3(-sin(f[0]), 0, cos(f[0])) * signf(f[3]); var x: float = f[4].x + cos(f[0]) * f[1]; var z: float = f[4].z + sin(f[0]) * f[1]; var g := World.h(x, z)
		var over: float = maxf(maxf(g, World.h(x + d.x * 14.0, z + d.z * 14.0)), 0.0) + f[2] * .8; f[5] = over if fresh else lerpf(f[5], over, 1.0 - exp(-dt * .8)) # the land rises, and they rise with it
		var o := Vector3(x, maxf(f[5] + sin(f[0] * 2.3) * 3.0, g + 5.0), z); birds.multimesh.set_instance_transform(i, Transform3D(Basis.looking_at(-d).rotated(d, -.35 * signf(f[3])), o))
## a camp that was freed is a place where people live again
func again(c: Array, k: String, d: float) -> void:
	if d < 95.0 and not made.has(k) and c[0] != "maestro" and not Game.inside:
		made[k] = []; var i := 0; for w in c[2]: var a = i * TAU / c[2].size() + .8; var r := 0.0 if c[2].size() == 1 else 4.6; var fp := Vector3(c[1].x + cos(a) * r, 0, c[1].z + sin(a) * r); fp.y = ground(fp.x, fp.z); var f := Foe.make(w, fp, c[0]); add_child(f); f.restored(); made[k].append(f); i += 1
	elif d > 135.0 and made.has(k):
		for f in made[k]: if is_instance_valid(f): Game.foes.erase(f); f.queue_free()
		made.erase(k)
func near(p: Vector3, r: float) -> bool: return Game.hero.global_position.distance_squared_to(p) < r * r
func _physics_process(dt: float) -> void:
	if Game.mode == "title": return
	var h: Player = Game.hero; var p = h.global_position; tick -= dt; fly_birds(dt, p); do_picks(dt, p); Game.main.places.firm(p); stoned -= dt; if stoned < 0.0: stoned = .12; Game.main.places.stones(p)
	if tick < 0: tick = .25; wake(p)
	find(h, p); lights(dt, p)
var stoned := 0.0; var heaps = null
func wake(p: Vector3) -> void:
	var P = Game.main.places
	if heaps == null and P.camps.size() > 0: heaps = Stack.places(P)
	if heaps:
		for i in heaps.size():
			var d: float = (heaps[i][0] as Vector3).distance_to(p); var k := "heap%d" % i
			if d < 80.0 and not made.has(k): var s := Stack.make(Stack.beside(heaps[i][0], heaps[i][1]), heaps[i][1]); add_child(s); made[k] = s
			elif d > 130.0 and made.has(k): made[k].queue_free(); made.erase(k)
	for i in P.drops.size():
		var q: Array = P.drops[i]; var v: Vector2 = q[1]; var d := v.distance_to(Vector2(p.x, p.z)); var k := "o%d" % i
		if d < 62 and not made.has(k):
			var y := ground(v.x, v.y); if y < .3: made[k] = null; continue
			var t := Thing.make(q[0], Vector3(v.x, y, v.y)); add_child(t); made[k] = t
		elif made.has(k) and (made[k].global_position.distance_to(p) if is_instance_valid(made[k]) else d) > 90:
			var t = made[k]; if is_instance_valid(t) and t != Game.hero.carry: Game.things.erase(t); t.queue_free()
			if not is_instance_valid(t) or t != Game.hero.carry: made.erase(k)
	for c in P.camps:
		var k: String = "camp_" + c[0]; var d: float = c[1].distance_to(p); if Game.flag(k): again(c, k, d); continue
		if d < 95 and not made.has(k):
			if c[0] == "maestro" and (Game.stage < 13 or not Game.flag("brother") or Game.main.finale.on) or c[0] == "warden" and Game.stage < 5: continue
			made[k] = []; var i := 0
			for w in c[2]: var a = i * TAU / c[2].size() + .8; var r := 0.0 if c[2].size() == 1 else 4.6; var fp := Vector3(c[1].x + cos(a) * r, 0, c[1].z + sin(a) * r); fp.y = ground(fp.x, fp.z); var f := Foe.make(w, fp, c[0]); add_child(f); made[k].append(f); i += 1
		elif d > 150 and made.has(k):
			for f in made[k]: if is_instance_valid(f): Game.foes.erase(f); f.queue_free()
			made.erase(k)
	for c in P.chests:
		var d: float = c[1].distance_to(p); var k: String = c[0]
		if d < 90 and not chests.has(k):
			var m := Kit.chest(c[1], c[4]); var l: Node3D = m.get_child(0); var bd := StaticBody3D.new(); bd.collision_layer = 8; bd.collision_mask = 0; var bc := CollisionShape3D.new(); var bx := BoxShape3D.new(); bx.size = Vector3(1.0, .8, .7); bc.shape = bx; bc.position.y = .4; bd.add_child(bc); m.add_child(bd); add_child(m); chests[k] = m; if Game.flag("ch_" + k): l.rotation.x = -1.9
		elif d > 130 and chests.has(k): chests[k].queue_free(); chests.erase(k)
	# the land nearest to him that is still silent
	var b = null; var bd := 260.0
	for c in P.camps: if not Game.flag("camp_" + c[0]) and c[2].size() > 1: var d: float = c[1].distance_to(p); if d < bd: bd = d; b = c
	greyto = Vector4(b[1].x, b[1].y, b[1].z, 46) if b else Vector4(0, 0, 0, 0)
	if greyto.x != greynow.x: if greynow.w < 1: greynow = Vector4(greyto.x, greyto.y, greyto.z, 1.0)
	n += 1
var greyto := Vector4.ZERO; var greynow := Vector4.ZERO
func under(v: Vector3) -> float: var g := World.h(v.x, v.z) if not Game.inside else 1500.0; var a := get_world_3d().direct_space_state.intersect_ray(PhysicsRayQueryParameters3D.create(v + Vector3(0, .5, 0), Vector3(v.x, minf(g, v.y) - .5, v.z), 8)); return maxf(g, a.position.y) if a else g
func ground(x: float, z: float) -> float:
	if Game.inside: var y: float = Game.hero.global_position.y; var a := get_world_3d().direct_space_state.intersect_ray(PhysicsRayQueryParameters3D.create(Vector3(x, y + 1.2, z), Vector3(x, 1499, z), 8)); return a.position.y if a else 1500.0
	var g := World.h(x, z); var q := PhysicsRayQueryParameters3D.create(Vector3(x, g + 2.0, z), Vector3(x, g - .5, z), 8); var r := get_world_3d().direct_space_state.intersect_ray(q); return maxf(g, r.position.y) if r else g
func lights(dt: float, p: Vector3) -> void:
	if greynow.x == greyto.x: greynow.w = move_toward(greynow.w, greyto.w, dt * 26)
	else: greynow.w = move_toward(greynow.w, 0, dt * 40)
	if not Game.main.finale.on: RenderingServer.global_shader_parameter_set("grey0", greynow)
	glow_t -= dt
	if glow_t < 0:
		glow_t = .5; var L: Array = Game.main.places.lamps + Game.main.places.fires; var o := []
		for v in L: var d: float = v.distance_squared_to(p); if d < 3600: o.append([d, v])
		o.sort_custom(func(a, b): return a[0] < b[0]); for i in 4: lampl[i].set_meta("on", i < o.size()); if i < o.size(): lampl[i].global_position = o[i][1] + Vector3(0, .5 if o[i][1] in Game.main.places.fires else 0.0, 0)
	for l in lampl: l.light_energy = lerpf(l.light_energy, (4.6 + sin(Time.get_ticks_msec() * .011 + l.position.x) * .4) * Game.sky.night if l.get_meta("on", false) else 0.0, dt * 4)
	for f in Game.main.places.fires: if f.distance_squared_to(p) < 2500 and randf() < dt * 14: Game.fx.put(7, f + Vector3(randf_range(-.25, .25), .3, randf_range(-.25, .25)), Vector3(0, 1.6, 0), .55, .1, .6, Color(1, .5, .15, .8), -1)
	if Game.sky.night > .6 and randf() < dt * 5:
		var a := randf() * TAU; var q := World.on(p.x + cos(a) * randf_range(3, 14), p.z + sin(a) * randf_range(3, 14), randf_range(.4, 2)); if q.y > 1: Game.fx.put(7, q, Vector3(randf_range(-.4, .4), .15, randf_range(-.4, .4)), .10, .10, 2.4, Color(.8, 1, .4), -.03)
	elif randf() < dt * 2.5 and World.region(p) == "The Whispering Woods": Game.fx.put(4, p + Vector3(randf_range(-9, 9), 7, randf_range(-9, 9)), Vector3(.3, -.8, .2), .14, .14, 6.0, Color(.6, .7, .3), .05, randf_range(-1, 1), 1.0)
# ---------------------------------------------------------------- small treasures
func pick(k: String, p: Vector3) -> void:
	var m := MeshInstance3D.new(); m.mesh = shape(k); m.material_override = gem_mesh[k + "m"]; add_child(m); m.global_position = p; picks.append([m, k, Vector3(randf_range(-2.4, 2.4), randf_range(3.5, 5.5), randf_range(-2.4, 2.4)), 0.0])
func shape(k: String) -> Mesh:
	if gem_mesh.has(k): return gem_mesh[k]
	var mt := StandardMaterial3D.new(); mt.roughness = .15; mt.emission_enabled = true
	if k == "gem":
		var s := SphereMesh.new(); s.radial_segments = 6; s.rings = 1; s.radius = .15; s.height = .42; gem_mesh[k] = s; mt.albedo_color = Color(.25, .95, .5); mt.emission = Color(.1, .7, .3); mt.emission_energy_multiplier = .7
	else:
		var st := SurfaceTool.new(); st.begin(Mesh.PRIMITIVE_TRIANGLES); var P := []; for i in 24: var a := i * TAU / 24; P.append(Vector3(.016 * 16 * pow(sin(a), 3), .016 * (13 * cos(a) - 5 * cos(2 * a) - 2 * cos(3 * a) - cos(4 * a)), 0))
		for i in 24:
			for s in [1, -1]: var c := Vector3(0, 0, .11 * s); var a: Vector3 = P[i]; var b: Vector3 = P[(i + 1) % 24]; if s < 0: st.add_vertex(c); st.add_vertex(a); st.add_vertex(b)
			else: st.add_vertex(c); st.add_vertex(b); st.add_vertex(a)
		st.generate_normals(); gem_mesh[k] = st.commit(); mt.albedo_color = Color(1, .22, .3); mt.emission = Color(.8, .08, .12); mt.cull_mode = BaseMaterial3D.CULL_DISABLED
	gem_mesh[k + "m"] = mt; return gem_mesh[k]
func do_picks(dt: float, p: Vector3) -> void:
	for q in picks.duplicate():
		var m: MeshInstance3D = q[0]; q[3] += dt; m.rotation.y += dt * 3; var c := p + Vector3(0, .8, 0); var d := m.global_position.distance_to(c)
		if q[3] > .55 and d < 3.4: m.global_position = m.global_position.move_toward(c, dt * (6 + 10 * (3.4 - d)))
		else:
			var mp := m.global_position; var w: float = Game.sea_at(mp); var gr := under(mp)
			if mp.y < w - .4: # in the water they spread, slow down and hang there
				q[2] = q[2].lerp(Vector3.ZERO, 1.0 - exp(-dt * 2.5)); mp += q[2] * dt; mp.y = maxf(mp.y, gr + .3); m.global_position = mp
			else:
				q[2].y -= 14 * dt; m.global_position += q[2] * dt; var g := maxf(gr, w) + .3
				if m.global_position.y < g: m.global_position.y = g; q[2] = q[2] * .4; q[2].y = absf(q[2].y) if absf(q[2].y) > 1 else 0.0
		if q[3] > .5 and d < .6:
			picks.erase(q); m.queue_free()
			if q[1] == "gem": Game.gems += 1; Snd.play("sfx_jewel_%d" % (1 + randi() % 3), -8, randf_range(.95, 1.1)); Game.fx.sparks(c, 3, Color(.4, 1, .6), .5); Game.hud.pulse("gem")
			else: Game.hero.hp = minf(Game.hero.hpmax, Game.hero.hp + 2); Snd.play("sfx_pickup_heart_1", -4); Game.hud.pulse("life")
		elif q[3] > 60: picks.erase(q); m.queue_free()
# ---------------------------------------------------------------- what his hand may do here
func find(h: Player, p: Vector3) -> void:
	Game.near = null; if h.lock or h.gone or h.mount or h.boat or h.st in ["climb", "glide", "attack", "roll", "hurt"]: return
	var best := [9e9]; var N := func(q: Vector3, r: float, label: String, f: Callable, up := 1.6) -> void:
		var d := Vector2(q.x - p.x, q.z - p.z).length(); if d < r and absf(q.y - p.y) < 2.6 and d < best[0]: best[0] = d; Game.near = {"p": q + Vector3(0, up, 0), "label": label, "f": f}
	if h.carry: Game.near = {"p": p + Vector3(0, 2.7, 0), "label": "Eat" if h.carry.food() and h.hp < h.hpmax else "Put down", "f": func(): (eat(h) if h.carry.food() and h.hp < h.hpmax else Game.drop(h))}
	else:
		if not Game.inside:
			for k in chests: if not Game.flag("ch_" + k): N.call(chests[k].global_position, 2.1, "Open", open.bind(k), 1.1)
			var ga: Vector3 = Game.story.goal_at(); var first: bool = ga != Vector3.INF and Game.folk.values().any(func(f): return f.visible and not f.hid and f.global_position.distance_to(p) < 2.8 and f.global_position.distance_to(ga) < 2.0)   # whom he came to see goes before a door
			if not first: for d in Game.main.places.doors: if absf(d.p.x - p.x) < 3.0 and not d.get("shut", false): N.call(d.p, 1.7, d.label, func(): Game.main.rooms.go_in(d), 2.0)
			for s in Game.main.places.shrines: N.call(s[1], 3.2, "Rest" if Game.flag("shr_" + s[0]) else "Awaken", rest.bind(s), 2.6)
			for m in mounts:
				if m.global_position.distance_to(p) > 5.5: continue
				if m.nm == "The Rimewing":
					if Game.flag("rimewing"): N.call(m.global_position, 3.6, "Fly", mount.bind(m), 2.4)
					else: N.call(m.global_position, 4.6, "Talk", func(): Game.story.talk("rimewing"), 3.2)
				elif m.nm == "Darach" and not Game.flag("darach"): N.call(m.global_position, 3.2, "Speak softly", func(): Game.story.talk("darach"), 2.6)
				else: N.call(m.global_position, 2.7, "Ride", mount.bind(m), 2.3)
			for d in Game.main.places.docks: if Game.stage >= 7 and Game.boat.global_position.distance_to(p) > 40 and d[0].distance_to(p) < 9: N.call(Vector3(d[0].x, p.y, d[0].z), 6.0, "Call the boat", bring.bind(d), 2.0)
			if Game.boat and Game.stage >= 7 and Game.boat.global_position.distance_to(p) < 6.5: N.call(Vector3(Game.boat.global_position.x, p.y, Game.boat.global_position.z), 6.0, "Board", board, 2.2)
			for t in Game.things: if is_instance_valid(t) and t.global_position.distance_squared_to(p) < 5 and h.st == "ground": var q: Vector3 = t.global_position; N.call(Vector3(q.x, p.y, q.z), 1.5 if absf(q.y - p.y) < 1.6 else 0.0, "Lift", lift.bind(t), 1.3)
		if not Game.inside and Game.main.wilds: Game.main.wilds.offers(p, N)
		for id in Game.folk: var f: Folk = Game.folk[id]; if f.visible and not f.hid: N.call(f.global_position, 2.8, "Talk", func(): Game.story.talk(id), f.tall + .35)
		for k in quest: var q: Dictionary = quest[k]; N.call(q.p, q.r, q.label, q.f, q.get("up", 1.4))
	if Game.near == null and not h.carry and not Game.inside: Game.main.fauna.offer(N)   # an animal waits its turn
	Game.main.wrath.offer(p)
	if Game.near and Keys.hit("use"): Keys.eat("use"); Game.near.f.call()

func eat(h: Player) -> void: var t: Thing = h.carry; h.carry = null; Game.things.erase(t); Game.fx.chips(t.global_position, 6, Thing.K[t.kind][5]); t.queue_free(); h.hp = minf(h.hpmax, h.hp + 2); Snd.play("sfx_grass_cut_1", -2, 1.4); Snd.play("sfx_pickup_heart_1", -8); Game.hud.pulse("life")
func lift(t: Thing) -> void:
	var h: Player = Game.hero; h.carry = t; h.liftt = .30 + t.heavy * .3; t.held(true); var d = t.global_position - h.global_position; h.face = atan2(d.x, d.z); h.body.play("pickup", .12, 2.6, 1.0); Snd.play("sfx_step_grass_1", -6, .8); if t.heavy > .6: Snd.play("vo_climb_1", -5)
	Game.hint("lift", "{attack} throws it. {use} puts it down.")
const AT := {"barrel": [.36, .10], "crate": [.42, .16], "pot": [.24, .04], "pumpkin": [.26, .02], "stone": [.27, .02], "apple": [.0, .0], "coconut": [.0, .0]}
func hold(dt: float) -> void:
	var h: Player = Game.hero; var t = h.carry; if t == null or not is_instance_valid(t): return
	if h.st in ["climb", "swim", "glide", "hurt", "dead"]: Game.drop(h); return
	var a = h.body.bone("LeftHand"); var b = h.body.bone("RightHand"); var o: Array = AT[t.kind]; var c: Vector3 = (a + b) * .5 + Vector3(sin(h.face), 0, cos(h.face)) * o[0] + Vector3(0, o[1], 0)
	t.global_position = t.global_position.lerp(c, 1 - exp(-dt * 16)) if h.liftt > 0 else c; t.global_rotation = Vector3(0, h.face, 0)
func _process(dt: float) -> void: hold(dt)
func mount(m: Mount) -> void:
	var h: Player = Game.hero; h.mount = m; h.spd = 0; m.rider = true; m.called = false; m.graze_to = 0; Snd.play("sfx_horse" if not m.wing else "sfx_griffin", -4)
	if m.wing: Game.hint("fly", "{jump} rises, look down to dive, {sprint} to race. {roll} leaps off.", 6)
	elif m.nm == "Pony": m.tame = 1; m.wild = false; Game.hint("ride", ("Push far to gallop" if Keys.mode == "touch" else "{sprint} to gallop") + ", {jump} leaps. {roll} gets off.", 6)
	else: Game.hint("ride2", "Darach comes whenever you call: {call}.", 6)
func bring(d: Array) -> void: var b = Game.boat; Snd.play("sfx_sail", 0); Game.fx.splash(d[0], 1.6); b.v = 0; b.manned = false; b.face = d[1]; b.global_position = d[0] + Vector3(sin(d[1]), 0, cos(d[1])) * 1.0 + Vector3(cos(d[1]), 0, -sin(d[1])) * 3.6; Game.hud.toast("The Refrain comes when you whistle.")
func board() -> void: Game.hero.boat = Game.boat; Game.hero.spd = 0; Snd.play("sfx_sail", -4); Game.hint("sail", "Push up to fill the sail, left and right to steer. {sprint} catches a gust. {jump} leaps off.", 7); Game.story.aboard(); if Game.flag("song_breath") and not Game.flag("fairhint"): Game.put("fairhint"); get_tree().create_timer(9.0, false).timeout.connect(func(): Game.hint("fairwind", "In a hurry? Take out the Helix aboard and sing the Song of Breath: God's wind fills your sail.", 9))
func open(k: String) -> void:
	Game.put("ch_" + k); var m: Node3D = chests[k]; Kit.unlock(m); Snd.play("sfx_chest_1", 0); Game.fx.sparks(m.global_position + Vector3(0, .8, 0), 14, Color(1, .85, .4)); var c: Array = []
	for q in Game.main.places.chests: if q[0] == k: c = q
	match c[2]:
		"gems":
			var at := m.global_position + Vector3(0, .8, 0)
			for i in int(c[3]): get_tree().create_timer(.15 + i * .05, false).timeout.connect(func(): pick("gem", at))
		_: reward(c[2])
	Game.keep()
func reward(k: String) -> void:
	match k:
		"vessel": Game.hero.hpmax += 2; Game.hero.hp = Game.hero.hpmax; Snd.play("sfx_treasure", 0); Game.hud.found("A Heart of the Isles", "Your life grows, and is full again.", "life")
		"tide": Game.put("tide"); Snd.play("sfx_treasure", 0); Game.hud.found("A Singer's Breath", "You can hold your breath far longer.", "life")
		"shard": Game.hero.windmax += .12; Snd.play("sfx_treasure", 0); Game.hud.found("Mountain Honey", "Sweet strength. You can climb, sprint and glide longer.", "wind")
		_:
			if Game.flag("arm_" + k): Game.put("hone", Game.num("hone") + 1); Snd.play("sfx_treasure", 0); Game.hud.found("A whetstone", "Every blow of yours hits harder now.", k); return
			Game.put("arm_" + k); Game.put("staff"); Game.hero.arm = k; Snd.play("sfx_treasure", 0); Game.hud.found(Game.ARMNAME[k], "A new weapon. {weapon} changes what you hold.", k)
func rest(s: Array) -> void:
	var k: String = "shr_" + s[0]; var h: Player = Game.hero
	if not Game.flag(k): Game.put(k); h.hp = h.hpmax; Snd.play("sfx_restore_1", 0); Game.fx.bloom(s[1], 9); Grace.beam(s[1], 3.4, 7.0); Game.shake(.2); Game.hud.found("A place of prayer: " + s[0], "You can travel here from the map, and wake here if you fall.", "shrine"); near_wilds(s[1]); Game.keep(); return
	h.hp = h.hpmax; h.wind = h.windmax; Game.put("home", s[0]); Snd.play("ui_mend", 0); Game.keep(); Game.hud.rest(s)

## a shrine that wakes shows him what lies round about
func near_wilds(p: Vector3) -> void:
	var n := 0; for q in Game.main.wilds.S: if q.t != "shard" and not Game.flag("wm_" + q.k) and q.p.distance_to(p) < 480.0: Game.put("wm_" + q.k); n += 1
	if n: Game.hud.toast("The shrine shows you %d new places. Look at your map." % n, 5)

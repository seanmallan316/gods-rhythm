class_name Kingdom extends Node3D
## Caer Maren, the kingdom on the floor of the sea (tools/deep.py). The Lumari lead Asa down to it; there he learns where he comes from.
## It lies in the same world as everything else: one swims into the cavern, comes up in a grotto that holds air, and walks on.
const AT := Vector2(71, 2580); const YAW := PI; const NEAR := 520.0
var J := {}; var body: Node3D; var y0 := -57.8; var tick := 0.0; var stops: StaticBody3D; var leaves := []; var bar: CollisionShape3D; var open := 0.0; var open_to := 0.0; var folk := {}; var lights := []; var statues := []; var dim := 1.0; var dim_to := 1.0; var busy := false; var pool: MeshInstance3D; var t := 0.0; var fish := []
func _ready() -> void:
	J = JSON.parse_string(FileAccess.get_file_as_string("res://things/deep.json")); y0 = World.h(AT.x, AT.y); global_transform = Transform3D(Basis(Vector3.UP, YAW), Vector3(AT.x, y0, AT.y)); physics_interpolation_mode = Node.PHYSICS_INTERPOLATION_MODE_OFF
func at(x: float, y: float, z: float) -> Vector3: return global_transform * Vector3(x, y, z)
func loc(p: Vector3) -> Vector3: return global_transform.affine_inverse() * p
func far(p: Vector3) -> float: return Vector2(p.x - AT.x, p.z - AT.y).length()
## is this place within the walls, where the sea is held out? Then the only water is the pool of the grotto
func held(p: Vector3) -> bool:
	if absf(p.x - AT.x) > 70.0 or absf(p.z - AT.y) > 70.0: return false
	var q := loc(p); if q.y < J.pool - 8.6: return false
	return Vector2(q.x, q.z - 40.0).length() < 14.6 and q.y < J.pool + 13.5 or absf(q.x) < 3.4 and q.z > 14.0 and q.z < 31.0 and q.y > J.pool - 1.0 or Vector2(q.x, q.z - J.cz).length() < J.r + .4 and q.y > J.floor - .6
func level() -> float: return y0 + float(J.pool)
## in the cavern, the grotto or the halls
func within(p: Vector3) -> bool:
	if far(p) > 110.0: return false
	if held(p): return true
	var q := loc(p); if q.z > 97.0 or q.z < 36.0 or q.y > 16.0: return false
	for a in J.path: if Vector3(a[0], a[1], a[2]).distance_to(q) < 9.0: return true
	return false
func sings(p: Vector3) -> bool: return body != null and (held(p) or p.y < -14.0 and far(p) < 260.0)
func build() -> void:
	body = Node3D.new(); add_child(body); var s: Node = (load("res://things/deep.glb") as PackedScene).instantiate(); var wall: ShaderMaterial = Kit.solid.duplicate(); wall.set_shader_parameter("moss", 0.0); wall.set_shader_parameter("tint", Color(1.30, 1.40, 1.52)); var glass := Kit.sm("pane"); glass.render_priority = 2; var M := {}
	for n in s.find_children("*", "MeshInstance3D", true, false): var me: Mesh = n.mesh; for i in me.get_surface_count(): me.surface_set_material(i, glass if str(n.name) == "dk_glass" else wall)
	for n in s.find_children("*", "MeshInstance3D", true, false): M[str(n.name)] = n.mesh
	s.free()
	for k in M:
		if k in ["dk_stop", "dk_leaf", "dk_fish"]: continue
		var m := MeshInstance3D.new(); m.mesh = M[k]; m.name = k; if k in ["dk_glass", "dk_floor", "dk_rock", "dk_grot"]: m.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
		body.add_child(m)
	stops = StaticBody3D.new(); stops.collision_layer = 1 | 8; stops.collision_mask = 0; var c := CollisionShape3D.new(); var sh := (M.dk_stop as Mesh).create_trimesh_shape(); sh.backface_collision = true; c.shape = sh; stops.add_child(c); body.add_child(stops)
	bar = CollisionShape3D.new(); var bx := BoxShape3D.new(); bx.size = Vector3(7, 9, .5); bar.shape = bx; bar.position = Vector3(0, J.pool + 4.0, 29.0); stops.add_child(bar); leaves.clear()
	for k in [-1.0, 1.0]: var m := MeshInstance3D.new(); m.mesh = M.dk_leaf; m.position = Vector3(-3.1 * k, J.pool + .3, 29.2); m.set_meta("k", k); body.add_child(m); leaves.append(m)
	open = 1.0 if Game.flag("k_gate") else 0.0; open_to = open; hinge()
	# the water of the grotto
	pool = MeshInstance3D.new(); var pm := PlaneMesh.new(); pm.size = Vector2(10.6, 10.6); pm.subdivide_width = 14; pm.subdivide_depth = 14; pool.mesh = pm; pool.position = Vector3(0, J.pool, 40); pool.material_override = Kit.sm("glasswater"); pool.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF; body.add_child(pool)
	var g2 := MeshInstance3D.new(); var cy := CylinderMesh.new(); cy.top_radius = 3.75; cy.bottom_radius = 3.75; cy.height = .02; cy.radial_segments = 40; g2.mesh = cy; g2.position = Vector3(0, J.floor + .36, J.cz); g2.material_override = Kit.sm("glasswater"); g2.material_override.set_shader_parameter("mirror", 1.0); g2.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF; body.add_child(g2)
	# light: pearls on chains, the lamp in the window, the grotto, the place of prayer
	lights.clear(); var W := Color(1, .86, .62)
	for i in [0, 2, 4, 6]: lamp(Vector3(J.lamps[i][0], J.lamps[i][1], J.lamps[i][2]), Color(.86, .96, 1.0), 3.4, 21.0)
	lamp(Vector3(J.lamp[0] + 1.2, J.lamp[1] + .2, J.lamp[2]), W, 2.6, 12.0); lamp(Vector3(0, J.floor + 1.6, J.cz), Color(.40, .90, 1.0), 1.5, 9.0); lamp(Vector3(0, J.pool + 4.2, 40), Color(.55, .90, 1.0), 5.0, 20.0); lamp(Vector3(0, J.floor + 4.6, 22.6), W, 1.6, 10.0)
	for z in J.plinth: statue(Vector3(z[0], z[1], z[2]), 1.0 if z[0] < 0 else -1.0)
	var mm := MultiMesh.new(); mm.transform_format = MultiMesh.TRANSFORM_3D; mm.use_custom_data = true; mm.mesh = M.dk_fish; mm.instance_count = int(150 * lerpf(.5, 1.0, Game.quality)); var rn := RandomNumberGenerator.new(); rn.seed = 4
	for i in mm.instance_count: mm.set_instance_transform(i, Transform3D()); var g := rn.randi() % 6; mm.set_instance_custom_data(i, Color((g + .08 + rn.randf() * .20) / 6.0, rn.randf(), rn.randf(), rn.randf()))
	var sh2 := MultiMeshInstance3D.new(); sh2.multimesh = mm; sh2.material_override = Kit.sm("shoal"); sh2.custom_aabb = AABB(Vector3(-100, 0, -110), Vector3(200, 60, 200)); sh2.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF; body.add_child(sh2)
	beams(); people()
func lamp(p: Vector3, c: Color, e: float, r: float) -> void: var o := OmniLight3D.new(); o.position = p; o.light_color = c; o.light_energy = e; o.omni_range = r; o.omni_attenuation = 1.15; o.shadow_enabled = false; o.set_meta("e", e); body.add_child(o); lights.append(o)
## two Lumari of stone leap on either side of the mouth of the cavern
func statue(p: Vector3, sd: float) -> void:
	var m: Node3D = (load("res://people/lumari.glb") as PackedScene).instantiate(); var mi: MeshInstance3D = m.find_children("*", "MeshInstance3D", true, false)[0]; var q := Kit.sm("person"); q.set_shader_parameter("tex", (mi.mesh.surface_get_material(0) as BaseMaterial3D).albedo_texture); q.set_shader_parameter("grey", .92); q.set_shader_parameter("dye", Vector3(1.05, 1.15, 1.2)); q.set_shader_parameter("weave", .2); mi.material_override = q; m.scale = Vector3.ONE * 4.6; m.basis = Basis.from_euler(Vector3(-.95, .35 * sd, .25 * sd)).scaled(Vector3.ONE * 4.6); m.position = p + Vector3(0, 4.2, 0); body.add_child(m)
## light from far above, down through the crown of the dome and onto the glass; and onto the place of prayer
func beams() -> void:
	for b in [[0.0, J.cz, 3.6, 33.0, .42], [J.pray[0] - .3, J.pray[2], 1.5, 26.0, .62]]:
		var y := CylinderMesh.new(); y.top_radius = b[2] * .8; y.bottom_radius = b[2]; y.height = b[3]; y.cap_top = false; y.cap_bottom = false; y.radial_segments = 32; var i := MeshInstance3D.new(); i.mesh = y; var q := Kit.sm("heavenlight"); q.set_shader_parameter("heart", .25); q.set_shader_parameter("on", b[4]); i.material_override = q; i.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF; i.position = Vector3(b[0], J.floor + b[3] * .5, b[1]); body.add_child(i)
func hinge() -> void:
	for m in leaves: var k: float = m.get_meta("k"); m.rotation.y = (0.0 if k > 0.0 else PI) + smoothstep(0.0, 1.0, open) * 1.75 * k * (1.0 if k > 0.0 else 1.0)
	if bar: bar.disabled = open > .35
func people() -> void:
	folk.clear()
	for q in [["morwenna", "Queen Morwenna", "morwenna", 1.72, Vector3(0, J.floor + .78, J.cz - J.r + 6.4), 0.0], ["brannoc", "Brannoc", "brannoc", 1.95, Vector3(1.9, J.floor, 23.6) if Game.flag("k_gate") else Vector3(0, J.pool + .32, 31.4), 0.0], ["wenna", "Wenna", "wenna", 1.12, Vector3(3.4, J.floor, 8.6), 0.0]]:
		var f := Folk.make(q[0], q[1], q[2], q[3], at(q[4].x, q[4].y, q[4].z), YAW + q[5]); Game.main.life.add_child(f); folk[q[0]] = f; if q[0] == "brannoc": for m in f.body.mats: m.set_shader_parameter("dye", Vector3(1.75, 1.6, 1.5))
	# two who keep watch by the throne
	for x in [-1.0, 1.0]: var g := Body.make("brannoc", 1.86); body.add_child(g); g.position = Vector3(6.6 * x, J.floor, J.cz - J.r + 6.6); g.rotation.y = -.35 * x; g.play("idle"); g.ap.seek(randf() * 3.0); for m in g.mats: m.set_shader_parameter("dye", Vector3(1.3, 1.5, 1.7) if x < 0 else Vector3(1.7, 1.45, 1.45))
func unbuild() -> void:
	for k in folk: Game.folk.erase(k); if is_instance_valid(folk[k]): folk[k].queue_free()
	folk.clear(); leaves.clear(); lights.clear(); bar = null; body.queue_free(); body = null
func _process(dt: float) -> void:
	if not Game.hero: return
	t += dt; tick -= dt; var p := Game.hero.global_position; var d := far(p)
	if tick < 0.0:
		tick = .5
		if body == null and d < NEAR: build()
		elif body and d > NEAR + 150.0: unbuild()
	Game.main.sky.glory = clampf(1.0 - (d - 120.0) / 260.0, 0.0, 1.0) * clampf((-6.0 - Game.cam.global_position.y) / 22.0, 0.0, 1.0) if Game.cam else 0.0
	if body == null: return
	drama(dt)
	if open != open_to: open = move_toward(open, open_to, dt * .28); hinge()
	dim = move_toward(dim, dim_to, dt * .8); for o in lights: o.light_energy = float(o.get_meta("e")) * lerpf(.06, 1.0, dim) * (1.0 + .05 * sin(t * 1.7 + o.position.x))
# ---------------------------------------------------------------- what happens here
func F(k: String) -> bool: return Game.flag(k)
## where the Lumari would have him go, seen from where he is; INF when they are only with him
func lead(i: int, h: Player) -> Vector3:
	if not F("k_call") or F("k_gate") or Game.story.busy: return Vector3.INF
	var p := h.global_position; var d := far(p); var side := Vector3.ZERO
	if h.boat or h.dep_now() < 2.6:
		var g := at(0, 0, 150); var v := Vector3(g.x - p.x, 0, g.z - p.z); if v.length() < 40.0: return Vector3(p.x, -7.0 - i * 2.0, p.z) + v.normalized() * (6.0 + i * 2.0) if not h.boat else Vector3.INF
		v = v.normalized(); side = v.cross(Vector3.UP); return p + v * ((15.0 + absf(h.boat.v) * .12 if h.boat else 7.0) + i * 3.0) + side * (i - 1) * 3.4
	if d > 330.0: return Vector3.INF
	var q := loc(p); var g2 := at(0, 9, 134) if q.y > 17.0 and q.z > 100.0 else at(0, 6.5, 108); var v2 := g2 - p; var L := v2.length(); if L < 5.0: return g2 + Vector3(i * 3.0 - 3.0, 1.5, 0)
	return p + v2.normalized() * minf(L, 7.5 + i * 2.2) + v2.normalized().cross(Vector3.UP) * (i - 1) * 2.0
## the bright ones pull him along in their wake, down to the mouth of the cavern and, later, up again
func tow(p: Vector3) -> float: return 1.0 if not F("k_call") or within(p) else 1.0 + 1.1 * clampf((330.0 - far(p)) / 60.0, 0.0, 1.0)
## what is asked of him while he is out here: [words, where, how high the sign hangs]
func goal() -> Array:
	if not F("k_call") or F("k_home"): return []
	var h: Player = Game.hero; var p := h.global_position; var d := far(p)
	if F("k_done"):
		if held(p): return ["Swim home through the cavern, or let the Lumari carry you up", at(4.6, J.pool + .4, 35.4), 2.2]
		return ["Go home, and talk to Old Teodor", Game.folk.teodor.global_position, 2.4] if p.distance_to(World.places.home) < 420.0 and Game.stage != 1 else []
	if d > 620.0 and not h.boat and h.st != "swim": return []
	if held(p):
		if not F("k_gate"): return ["Go up to the gate", at(0, J.pool + .3, 31), 3.4]
		if not F("k_queen"): return ["Go to the Queen on the throne of shell", folk.morwenna.global_position if folk else at(0, J.floor, -26), 2.6]
		if not F("k_glass"): return ["Look into the Glass of Remembering", at(0, J.floor + .6, J.cz), 2.4]
		if not F("k_pray"): return ["Kneel at the quiet place, and pray", at(J.pray[0], J.floor, J.pray[2]), 2.6]
		return ["Talk to Queen Morwenna", folk.morwenna.global_position if folk else at(0, J.floor, -26), 2.6]
	if within(p): return ["Swim on through the cavern, to the light", at(0, J.pool, 40), 1.0]
	if h.dep_now() > 3.0 and not h.boat: return ["Follow the Lumari down, into the mouth of the cavern", at(0, 5, 97), 3.0]
	return ["Follow the Lumari out to sea", Vector3(at(0, 0, 150).x, 0, at(0, 0, 150).z), 5.0] if d > 215.0 else ["Leap into the sea and dive ({roll}). The Lumari share their breath with you", at(0, 8, 140), 3.0]
var out := 0.0; var told := false; var last9 := Vector3.INF; var lost := 0
func _physics_process(dt: float) -> void:
	var h: Player = Game.hero; if not h or Game.mode != "play" or busy: return
	var p := h.global_position
	if not F("k_call"):
		out = out + dt if h.boat and Game.main.pod.pod[0].visible and Game.stage >= 13 else 0.0
		if out > 9.0 and Game.main.pod.fins.is_empty() and Film.can(false): call_()
		return
	if body == null: return
	if h.st == "swim" and h.drown < .95 and far(p) < 330.0: h.drown = minf(1.0, h.drown + dt * .5)
	var q9 := loc(p)
	if last9 != Vector3.INF and not held(p) and p.y > y0 + J.floor + 6.0 and Vector2(q9.x, q9.z - J.cz).length() < J.r + 6.0 and p.distance_to(last9) < 12.0: h.global_position = last9; h.velocity = Vector3.ZERO; h.go("air"); h.reset_physics_interpolation(); lost += 1
	elif held(p) and h.is_on_floor(): last9 = p
	elif not held(p): last9 = Vector3.INF
	quests()
	if held(p) and h.is_on_floor() and Film.can():
		if not F("k_gate") and folk and p.distance_to(folk.brannoc.global_position) < 8.5: gate()
		elif F("k_gate") and not F("k_wenna") and folk and p.distance_to(folk.wenna.global_position) < 4.6: busy = true; await Game.story.say(["wenna_1", "wenna_2"]); Game.put("k_wenna"); busy = false
	if not told and far(p) < 215.0 and h.boat: told = true; Game.hint("dive_k", "There is a light down there. {jump} leaps off the boat, then {roll} dives. The Lumari share their breath with you.", 9)
func quests() -> void:
	var Q: Dictionary = Game.main.life.quest; var on := held(Game.hero.global_position)
	for q in [["k_glass_", on and F("k_queen") and not F("k_glass"), at(0, J.floor + .1, J.cz + 5.6), 5.8, "Look into the Glass", memory, 1.7], ["k_pray_", on and F("k_glass"), at(J.pray[0], J.floor, J.pray[2]), 3.0, "Kneel and pray", pray, 1.9], ["k_rise_", on and F("k_done"), at(4.6, J.pool + .4, 35.4), 3.0, "Let the Lumari carry you up", rise, 1.6]]:
		if q[1] and not Q.has(q[0]): Q[q[0]] = {"p": q[2], "r": q[3], "label": q[4], "f": q[5], "up": q[6]}
		elif not q[1] and Q.has(q[0]): Q.erase(q[0])
## the Moralith speaks out of the deep, and the bright ones turn their heads
func call_() -> void:
	busy = true; var b: Node3D = Game.boat; var h: Player = Game.hero; Snd.play("sfx_moralith", -4, .8); Game.shake(.2); Game.rumble(.5, .6); var g := at(0, 0, 150); var v := Vector3(g.x - b.global_position.x, 0, g.z - b.global_position.z).normalized(); var s := v.cross(Vector3.UP)
	b.v = minf(b.v, 4.0); Game.hud.film_to = 1.0; var S := [[b.global_position - v * 11.0 + s * 3.4 + Vector3(0, 3.6, 0), b.global_position + v * 14.0 + Vector3(0, .6, 0), 1.6, 44.0], [b.global_position + v * 7.0 - s * 4.0 + Vector3(0, 2.2, 0), b.global_position + Vector3(0, 1.6, 0), 1.6, 40.0]]
	for l in Game.main.pod.pod: l.next = randf_range(.2, 1.4)
	for i in 2: Game.story.keep_shot = S[i]; Game.cam.shot = S[i]; await Game.story.say(["the_moralith_call%d" % (i + 1)]); h.lock = true
	Game.story.keep_shot = []; Game.cam.shot = []; Game.hud.film_to = 0.0; Game.hud.unreel(); h.lock = false; Game.put("k_call"); Snd.play("sfx_learned_1", 0); Game.hud.goal(); Game.hud.toast("The Lumari swim ahead. Follow them.", 6); Game.keep(); busy = false
func shot(e: Vector3, l: Vector3, speed := 1.4, fov := 42.0) -> void: var q := [at(e.x, e.y, e.z), at(l.x, l.y, l.z), speed, fov]; Game.story.keep_shot = q; Game.cam.shot = q
func cut(e: Vector3, l: Vector3, fov := 42.0) -> void: Game.cam.position = at(e.x, e.y, e.z); Game.cam.look_at(at(l.x, l.y, l.z)); Game.cam.fov = fov; Game.cam.reset_physics_interpolation()
func release() -> void: Game.story.keep_shot = []; Game.cam.shot = []; Game.hud.film_to = 0.0; Game.hud.unreel(); Game.hero.lock = false
func gate() -> void:
	busy = true; var h: Player = Game.hero; h.lock = true; h.velocity = Vector3.ZERO; await Game.story.say(["brannoc_1", "brannoc_2"]); h.lock = true; Game.hud.film_to = 1.0; var P: float = J.pool; var FL: float = J.floor
	cut(Vector3(3.8, P + 1.7, 40.5), Vector3(0, P + 4.4, 29), 50.0); shot(Vector3(2.4, P + 1.5, 37.0), Vector3(0, P + 4.2, 28), .5, 48.0); Snd.play("sfx_seagate", 3); Game.rumble(.6, 1.2); await get_tree().create_timer(1.0, false).timeout; open_to = 1.0; Game.shake(.25)
	var br: Folk = folk.brannoc; var b1 := at(2.1, FL, 24.4); br.goal = b1; br.home = b1; for i in 10: Game.fx.put(0, at(randf_range(-3, 3), P + .5, 29.6), Vector3(0, .5, -1.0), .5, 2.6, 2.2, Color(.8, .95, 1, .20), 0, 0, 1.0)
	await get_tree().create_timer(2.8, false).timeout; br.global_position = b1; br.face = YAW + .5; Game.put("k_gate"); h.lock = false
	Film.roll(13.0, func(t: float) -> Array:
		if t < 4.6: var w := smoothstep(0.0, 4.6, t); return [at(0, FL + 1.5 + .5 * w, lerpf(24.0, 11.0, w)), at(0, FL + 3.0 + 1.4 * w, -30), 52.0]
		if t < 9.2: var w := smoothstep(4.6, 9.2, t); var a := lerpf(.5, 1.5, w); return [at(sin(a) * 17.0, FL + 3.2 + 4.5 * w, J.cz + cos(a) * 17.0), at(-4, FL + 12.0 - 2.0 * w, J.cz - 4.0), 62.0]
		var w := smoothstep(9.2, 13.0, t); return [at(lerpf(3.0, 1.4, w), FL + 2.3, lerpf(-14.0, -19.5, w)), at(0, FL + 2.6, J.cz - J.r + 5.4), 40.0],
		[[1.0, func(): Film.title("Caer Maren", "The kingdom under the sea")]], func(): Game.hud.goal(); Game.keep(); busy = false)
	h.global_position = at(0, FL + .05, 21.0); h.face = YAW + PI; h.lastface = h.face; h.reset_physics_interpolation()
func talk(id: String) -> void:
	busy = true
	match id:
		"brannoc": await Game.story.say(["brannoc_3"])
		"wenna": await Game.story.say(["wenna_3"] if F("k_wenna") else ["wenna_1", "wenna_2"]); Game.put("k_wenna")
		"morwenna":
			if not F("k_queen"): await Game.story.say(["morwenna_1", "morwenna_2", "morwenna_3", "morwenna_4"]); Game.put("k_queen")
			elif F("k_pray") and not F("k_done"):
				await Game.story.say(["morwenna_10"]); Game.fx.bloom(Game.hero.global_position, 3.0); Game.story.learn("tideborn", "Born of the Sea", "God wove the sea into you. You breathe under water as long as you wish, and you swim faster."); await get_tree().create_timer(4.2, false).timeout
				await Game.story.say(["morwenna_11", "morwenna_12", "morwenna_f1"]); Game.put("k_done"); Game.hud.found("The Lamp-Pearl", "It was your mother's. Show it to the Moralith, who guards the way in the north.", "life")
			else: await Game.story.say(["morwenna_13"] if F("k_done") else ["morwenna_4"] if not F("k_glass") else ["morwenna_13"])
	Game.hud.goal(); Game.keep(); busy = false
# ---------------------------------------------------------------- the Glass of Remembering
var ghosts := []
func ghost(n: String, high: float, p: Vector3, ry: float) -> Body:
	var b := Body.make(n, high); body.add_child(b); b.position = Vector3(p.x, J.floor + .40 + p.y, J.cz + p.z); b.rotation.y = ry; b.veil = 1.0; b.glow = Color(.22, .62, .85); for m in b.mats: m.set_shader_parameter("dye", Vector3(1.5, 1.7, 1.9))
	b.play("idle", 0); ghosts.append(b); return b
func fade(b: Node, to: float, s: float, after := 0.0) -> Tween:
	var w := b.create_tween(); if after > 0.0: w.tween_interval(after)
	w.tween_property(b, "veil", to, s); return w
## Asa himself, a few days old, asleep in his father's plaid
func baby() -> Node3D:
	var n := Node3D.new(); var m: Node3D = (load("res://people/cradle.glb") as PackedScene).instantiate(); var mi: MeshInstance3D = m.find_children("*", "MeshInstance3D", true, false)[0]; var bb := mi.mesh.get_aabb(); var q := Kit.sm("person"); q.set_shader_parameter("tex", (mi.mesh.surface_get_material(0) as BaseMaterial3D).albedo_texture); q.set_shader_parameter("weave", .4); mi.material_override = q; var k := 1.35 / maxf(bb.size.x, bb.size.z); m.scale = Vector3.ONE * k; m.position = Vector3(-bb.get_center().x * k, -bb.position.y * k - .10, -bb.get_center().z * k); n.add_child(m); return n
## what was, shown upon the water: his mother and his father, the storm, the little boat, the net
func memory() -> void:
	if busy or not Film.can(): return
	busy = true; var h: Player = Game.hero; h.lock = true; h.velocity = Vector3.ZERO; h.global_position = at(0, J.floor + .05, J.cz + 6.0); h.face = YAW + PI; h.lastface = h.face; h.reset_physics_interpolation(); Game.hud.film_to = 1.0; dim_to = .0; var Y: float = J.floor; var Z: float = J.cz
	cut(Vector3(-3.4, Y + 2.5, Z + 8.4), Vector3(0, Y + 1.0, Z), 44.0); shot(Vector3(-2.0, Y + 2.0, Z + 6.6), Vector3(0, Y + 1.0, Z), .5, 40.0); Snd.play("sfx_restore_2" if Snd.get_s("sfx_restore_2") else "sfx_restore_1", -2)
	var mer := ghost("merrin", 1.68, Vector3(1.35, -1.3, 0), -PI / 2); var cal := ghost("callum", 1.80, Vector3(-1.45, 0, .1), PI / 2); mer.nm = "-"; cal.nm = "-"; fade(cal, .07, 2.0); var boat := baby(); boat.position = Vector3(0, Y - 1.0, Z); body.add_child(boat); ghosts.append(boat); var gl := OmniLight3D.new(); gl.light_color = Color(1, .80, .52); gl.light_energy = 2.6; gl.omni_range = 2.6; gl.position = Vector3(.2, 1.1, .1); boat.add_child(gl)
	await get_tree().create_timer(1.6, false).timeout; cal.play("talk", .4, .8); fade(mer, .07, 3.0); mer.create_tween().tween_property(mer, "position:y", Y + .40, 5.0).set_trans(Tween.TRANS_SINE); cut(Vector3(.9, Y + 1.7, Z + 6.0), Vector3(0, Y + 1.0, Z), 40.0); shot(Vector3(.4, Y + 1.7, Z + 5.2), Vector3(0, Y + 1.0, Z), .4, 39.0); await Game.story.say(["morwenna_5"]); h.lock = true
	cal.play("idle", .5); mer.play("talk", .5, .8); boat.position.y = Y + .42; Game.fx.bloom(at(0, Y + .9, Z), 1.6); Game.fx.motes(at(0, Y + 1.0, Z), 20, Color(1, .88, .55), .8); cut(Vector3(-.5, Y + 2.3, Z + 2.0), Vector3(.25, Y + .45, Z), 36.0); shot(Vector3(-.2, Y + 1.9, Z + 1.35), Vector3(.35, Y + .50, Z), .35, 32.0); await Game.story.say(["morwenna_6"]); h.lock = true
	# the storm
	storm_ = true; mer.play("idle", .4); Snd.play("sfx_thunder_near_1", 0); cut(Vector3(-2.8, Y + 1.5, Z + 5.6), Vector3(.2, Y + .8, Z), 44.0); shot(Vector3(-1.8, Y + 1.3, Z + 5.4), Vector3(0, Y + .6, Z + .6), .4, 42.0); boat.create_tween().tween_property(boat, "position:z", Z + 2.5, 11.0).set_delay(4.0).set_trans(Tween.TRANS_SINE); boat.create_tween().tween_property(boat, "rotation:y", 1.2, 14.0); await Game.story.say(["morwenna_7"]); h.lock = true
	mer.create_tween().tween_property(mer, "rotation:y", PI * .97, 1.6); cal.create_tween().tween_property(cal, "rotation:y", PI * 1.03, 1.6); mer.create_tween().tween_property(mer, "position:x", .52, 2.0); cal.create_tween().tween_property(cal, "position:x", -.52, 2.0); cut(Vector3(1.6, Y + 1.5, Z - 4.4), Vector3(0, Y + 1.0, Z), 38.0); shot(Vector3(1.0, Y + 1.5, Z - 5.2), Vector3(0, Y + .95, Z), .3, 39.0); fade(mer, 1.0, 4.5, 3.4); fade(cal, 1.0, 4.5, 3.4); await Game.story.say(["morwenna_8"]); h.lock = true
	storm_ = false; var pair := []; for i in 2: var l: Node3D = (load("res://people/lumari.glb") as PackedScene).instantiate(); var mi: MeshInstance3D = l.find_children("*", "MeshInstance3D", true, false)[0]; var q := Kit.sm("swimmer"); q.set_shader_parameter("tex", (mi.mesh.surface_get_material(0) as BaseMaterial3D).albedo_texture); q.set_shader_parameter("half_len", mi.mesh.get_aabb().size.z * .5); q.set_shader_parameter("glow", 2.4); q.set_shader_parameter("amp", .1); mi.material_override = q; l.scale = Vector3.ONE * .42; body.add_child(l); pair.append([l, q]); ghosts.append(l)
	var teo := ghost("teodor", 1.68, Vector3(0, 0, -2.3), 0.0); teo.nm = "-"; teo.glow = Color(.80, .52, .20); boat.position = Vector3(0, Y + .44, Z + 2.5); cut(Vector3(4.9, Y + 2.5, Z + 3.6), Vector3(.3, Y - .1, Z + 1.0), 46.0); shot(Vector3(4.4, Y + 2.0, Z + .4), Vector3(.2, Y + .45, Z - 1.1), .18, 44.0); voyage = {"b": boat, "l": pair, "t": 0.0}; fade(teo, .07, 2.0, 6.0); teo.play("talk", .4, .6); await Game.story.say(["morwenna_9"]); h.lock = true
	await get_tree().create_timer(1.2, false).timeout; voyage = {}; for g in ghosts: if g is Body: fade(g, 1.0, 1.2)
	dim_to = 1.0; await get_tree().create_timer(1.3, false).timeout; for g in ghosts: if is_instance_valid(g): g.queue_free()
	ghosts.clear(); release(); Game.cam.yaw = h.face + PI; Game.put("k_glass"); Game.hud.goal(); Game.keep(); busy = false
var storm_ := false; var voyage := {}
func drama(dt: float) -> void:
	if storm_:
		for i in int(dt * 260.0) + 1: var a := randf() * TAU; var r := sqrt(randf()) * 4.4; Game.fx.put(1, at(cos(a) * r, J.floor + 5.4, J.cz + sin(a) * r), Vector3(1.6, -13.0, .6), .05, .04, .42, Color(.75, .9, 1, .8), 4)
		if randf() < dt * .55: Game.sky.flash = .5; Snd.play("sfx_thunder_near_1", -6, randf_range(.8, 1.1)); Game.shake(.12)
	if voyage:
		voyage.t += dt; var u := clampf(voyage.t / 9.0, 0.0, 1.0); var a := lerpf(0.0, PI, smoothstep(0.0, 1.0, u)); var R := lerpf(2.5, 1.35, u); var b: Node3D = voyage.b; b.position = Vector3(sin(a) * R, J.floor + .44 + sin(voyage.t * 2.6) * .05, J.cz + cos(a) * R); b.rotation.y = a
		for i in 2: var l: Node3D = voyage.l[i][0]; var c: float = a - .55 + .06 * sin(voyage.t * 2.0 + i); var r2: float = R + (.55 if i else -.5); l.position = Vector3(sin(c) * r2, J.floor + .50 + .22 * maxf(0.0, sin(voyage.t * 2.4 + i * 1.8)), J.cz + cos(c) * r2); l.rotation = Vector3(-.5 * cos(voyage.t * 2.4 + i * 1.8), c + PI / 2, 0); voyage.l[i][1].set_shader_parameter("beat", voyage.t * 12.0 + i)
# ---------------------------------------------------------------- the quiet place
func pray() -> void:
	if busy or not Film.can(): return
	busy = true; var h: Player = Game.hero; h.lock = true; h.velocity = Vector3.ZERO; var px: float = J.pray[0]; var pz: float = J.pray[2]; var Y: float = J.floor + .16; h.global_position = at(px, Y + .02, pz); h.face = YAW + PI / 2; h.lastface = h.face; h.reset_physics_interpolation(); Game.hud.film_to = 1.0; dim_to = .55; h.body.play("idle", .3); h.poser.kneel_to = 1.0; Snd.play("sfx_cloak", -8)
	cut(Vector3(px + 1.8, Y + 1.3, pz + 2.6), Vector3(px, Y + .9, pz), 42.0); shot(Vector3(px + 1.4, Y + 1.1, pz + 2.2), Vector3(px, Y + .8, pz), .5, 38.0); await get_tree().create_timer(2.4, false).timeout
	Snd.play("sfx_heaven", 1); var g := Grace.beam(at(px, Y, pz), 1.7, 34.0, Color(1, .90, .66), 80.0); g.power = .8; Game.put("prayers", Game.num("prayers") + 1); h.hp = h.hpmax; h.wind = h.windmax; Game.hud.pulse("life"); cut(Vector3(px - 4.6, Y + .5, pz + 1.6), Vector3(px, Y + 5.0, pz), 60.0); shot(Vector3(px - 5.0, Y + .5, pz + 1.0), Vector3(px, Y + 7.5, pz), .5, 60.0); await get_tree().create_timer(3.0, false).timeout
	var S := [[Vector3(px + 1.5, Y + .95, pz - 2.2), Vector3(px, Y + .62, pz)], [Vector3(px - 4.2, Y + 2.4, pz + 4.0), Vector3(px, Y + .6, pz)], [Vector3(px + 1.7, Y + .75, pz + 1.6), Vector3(px, Y + .68, pz)], [Vector3(px - 2.6, Y + 1.5, pz - 3.4), Vector3(px + .6, Y + 1.2, pz)]]; var L := ["grace_40", "grace_41", "grace_42", "grace_43"]
	for i in 4: cut(S[i][0], S[i][1], 42.0); shot(S[i][0] * .94 + S[i][1] * .06, S[i][1], .5, 39.0); await Game.story.say([L[i]]); h.lock = true; h.poser.kneel_to = 1.0
	if is_instance_valid(g): g.span = g.tm + 2.2
	h.poser.kneel_to = 0.0; dim_to = 1.0; await get_tree().create_timer(1.3, false).timeout; release(); Game.cam.yaw = h.face + PI; var first := not F("k_pray"); Game.put("k_pray"); if first: Game.hud.found("Known by Name", "“I have called you by your name. You are mine.”\nIsaiah 43:1", "life")
	Game.hud.goal(); Game.keep(); busy = false
## the bright ones take him by the hand, up to the boat and the light
func rise() -> void:
	busy = true; var h: Player = Game.hero; h.lock = true; Game.hud.fade(1); Snd.play("sfx_dive", -2); Snd.play("sfx_dolphin_1", 2); await get_tree().create_timer(1.0, false).timeout
	var g := at(0, 0, 150); var b: Node3D = Game.boat; b.global_position = Vector3(g.x, 0, g.z); b.face = 0.0 if YAW > 3.0 else PI; b.face = PI; b.v = 6.0; h.boat = b; h.go("ground"); h.global_position = b.seat(); h.reset_physics_interpolation(); Game.cam.yaw = b.face + PI; Game.fx.splash(b.global_position + Vector3(3, 0, 0), 3.0)
	await get_tree().create_timer(.5, false).timeout; h.lock = false; Game.hud.fade(0); Game.hud.goal(); busy = false

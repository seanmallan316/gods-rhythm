class_name Sanctuary extends Node3D
## The old sanctuary, deep in the Whispering Woods: a vast bowl of stone steps the forest has taken back. In its middle, under the open sky, he kneels and prays; light comes down, he is made whole, and he is given words that show him the way.
const AT := Vector2(-1034, 694); const YAW := .947; const UP := .66; const DAIS := .66
const WORDS := [[0, ["grace_20", "grace_21"]], [4, ["grace_22", "grace_23"]], [5, ["grace_24", "grace_25"]], [6, ["grace_26", "grace_27"]], [9, ["grace_30", "grace_31"]], [11, ["grace_32", "grace_33"]], [13, ["grace_34", "grace_35", "grace_36"]], [14, ["grace_37", "grace_38"]]]
var body: Node3D; var J := {}; var near := false; var beams := []; var stops: StaticBody3D; var drift := 0.0; var leaf_t := 0.0; var busy := false; var glow: Grace; var tick := 0.0; var lampa: OmniLight3D; var asked := false
static func ground() -> Vector3: return World.on(AT.x, AT.y)
## what may not grow or camp here
static func room() -> Array:
	var o := [spot2(0, 0, 62.5)]; for v in range(62, 86, 6): o.append(spot2(sin((v - 46) * .09) * 3.0, v, 8.5))
	return o
## how high the steps stand at a distance from the middle
const FAN := 1.9722; const TOP := 20.01
static func prof(r: float) -> float: return 0.0 if r < 13.4 else .40 * (int((r - 13.4) / .86) + 1) if r < 37.48 else 11.2 if r < 39.98 else 12.65 + .46 * (int((r - 39.98) / .86) + 1) if r < 53.74 else TOP
static func step_(a: float, r: float) -> Vector3: return Vector3(sin(a) * r, prof(r), -cos(a) * r)
static func spot2(u: float, v: float, r: float) -> Vector3: return Vector3(AT.x + u * cos(YAW) + v * sin(YAW), AT.y - u * sin(YAW) + v * cos(YAW), r)
func holy(p: Vector3) -> bool: var q := to_local(p); return absf(q.x) < 9.0 and q.z < -55.0 and q.z > -65.5 and q.y > TOP - .5 # the choir
func at(u: float, y: float, v: float) -> Vector3: return global_transform * Vector3(u, y, v)
func _ready() -> void:
	var g := ground(); global_transform = Transform3D(Basis(Vector3.UP, YAW), g + Vector3(0, UP, 0)); physics_interpolation_mode = Node.PHYSICS_INTERPOLATION_MODE_OFF
	var bp := at(sin(BROOK) * 12.8, -.1, -cos(BROOK) * 12.8); var bd := (global_position - bp); bd.y = 0; bd = bd.normalized(); Game.main.sea.falls.append({"p": bp, "o": bp + Vector3(0, .5, 0), "d": bd, "s": Vector3(-bd.z, 0, bd.x), "w": .5, "H": .6, "t": 0.0, "k": .42})
	Game.main.life.quest["sanct"] = {"p": at(0, DAIS, 0), "r": 5.2, "label": "Kneel and pray", "f": pray, "up": 2.0}
func build() -> void:
	body = Node3D.new(); add_child(body); J = JSON.parse_string(FileAccess.get_file_as_string("res://things/sanct.json")); var s: Node = (load("res://things/sanct.glb") as PackedScene).instantiate(); var stone: ShaderMaterial = Kit.solid.duplicate(); stone.set_shader_parameter("moss", 1.25); stone.set_shader_parameter("ancient", 1.0); var floor_: ShaderMaterial = stone.duplicate(); floor_.set_shader_parameter("moss", .75); var M := {}; var seat := {}
	for n in s.find_children("*", "MeshInstance3D", true, false):
		var me: Mesh = n.mesh; for i in me.get_surface_count(): me.surface_set_material(i, Kit.leaf if "lea" in str(me.surface_get_material(i).resource_name) else floor_ if str(n.name) in ["sn_floor", "sn_dais"] else stone)
		M[str(n.name)] = me; seat[str(n.name)] = n.position
	s.free()
	for k in M:
		if k in ["sn_stop", "sn_stem", "sn_stumpy"]: continue
		var m := MeshInstance3D.new(); m.mesh = M[k]; m.name = k; m.position = seat[k]; m.extra_cull_margin = 2.0; var sn: String = k.trim_prefix("sn_near").trim_prefix("sn_far")
		if J.sec.has(sn): # broken stones near by, plain ones far away
			var R: float = J.sec[sn].far[3] + lerpf(9.0, 24.0, clampf((Game.quality - .3) / .7, 0, 1))
			if k.begins_with("sn_near"): m.visibility_range_end = R; m.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF if Game.quality < .4 else GeometryInstance3D.SHADOW_CASTING_SETTING_ON
			else: m.visibility_range_begin = R
		if k in ["sn_growth", "sn_floor", "sn_dais"] or k == "sn_wood" and Game.quality < .8: m.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
		if k == "sn_growth": m.visibility_range_end = 130.0
		body.add_child(m)
	for z in [["sn_stem", 0], ["sn_stumpy", 1]]:
		var L := []; for c in J.cols: if int(c[4]) == z[1]: L.append(c)
		var mm := MultiMesh.new(); mm.transform_format = MultiMesh.TRANSFORM_3D; mm.mesh = M[z[0]]; mm.instance_count = L.size(); for i in L.size(): mm.set_instance_transform(i, Transform3D(Basis(Vector3.UP, i * PI * .5 + i * .13), Vector3(L[i][0], L[i][1], L[i][2])))
		var m := MultiMeshInstance3D.new(); m.multimesh = mm; body.add_child(m)
	# still water in the ring round the place of prayer
	var w := MeshInstance3D.new(); var wc := CylinderMesh.new(); wc.top_radius = 12.94; wc.bottom_radius = 12.94; wc.height = .01; wc.radial_segments = 64; wc.rings = 0; wc.cap_bottom = false; w.mesh = wc; w.position = Vector3(0, -.15, 0); w.material_override = Kit.sm("glasswater"); w.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF; body.add_child(w)
	stops = StaticBody3D.new(); stops.collision_layer = 8; stops.collision_mask = 0; var c := CollisionShape3D.new(); c.shape = (M.sn_stop as Mesh).create_trimesh_shape(); stops.add_child(c); body.add_child(stops)
	wood(); brook()
	# the light that falls in: one great shaft in the middle, others aslant between the crowns, onto the steps
	for b in [[0.0, 0.0, 3.7, 62.0, 0.0, .34], [-.95, 31.0, 2.6, 46.0, .40, .40], [-.40, 21.0, 1.8, 48.0, .40, .34], [.55, 34.0, 2.4, 46.0, .40, .40], [1.25, 24.0, 2.0, 46.0, .40, .36], [1.02, 48.0, 2.2, 40.0, .40, .36], [-1.6, 45.0, 2.4, 40.0, .40, .40], [.14, 27.0, 1.3, 46.0, .40, .30]]:
		var y := CylinderMesh.new(); y.top_radius = b[2] * 1.15; y.bottom_radius = b[2]; y.height = b[3]; y.cap_top = false; y.cap_bottom = false; y.radial_segments = 32; var i := MeshInstance3D.new(); i.mesh = y; var q := Kit.sm("heavenlight"); q.set_shader_parameter("heart", .25); q.set_shader_parameter("open", 1.0); i.material_override = q; i.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
		i.basis = Basis(Vector3(-.75, 0, .66).normalized(), b[4]); i.position = step_(b[0], b[1]) + i.basis.y * b[3] * .5; body.add_child(i); beams.append([q, b[5]])
	lampa = OmniLight3D.new(); lampa.position = Vector3(0, TOP + 3.6, -58.2); lampa.omni_range = 15.0; lampa.light_color = Color(1, .74, .38); lampa.shadow_enabled = false; body.add_child(lampa)
	for z in [[Vector3(3.6, TOP + 3.0, -56.0), Color(1, .56, .30)], [Vector3(-3.6, TOP + 3.0, -56.0), Color(.36, .60, 1.0)]]: var o := OmniLight3D.new(); o.position = z[0]; o.light_color = z[1]; o.omni_range = 11.0; o.light_energy = 1.1; o.shadow_enabled = false; body.add_child(o)
## a spring on the rim: it runs down over the steps into the ring of still water
const BROOK := .455
func brook() -> void:
	var v := PackedVector3Array(); var c := PackedColorArray(); var u := PackedVector2Array(); var ix := PackedInt32Array(); var l := 0.0; var P := []; var r := 57.6
	while r > 13.4: # over every edge: a little fall, then a shallow pool on the seat
		var y := prof(r); var e := 13.4 + floorf((r - 13.4) / .86) * .86 if r < 37.48 else 37.48 if r < 39.98 else 39.98 + floorf((r - 39.98) / .86) * .86 if r < 53.74 else 53.74
		P.append([r - .02, y + .05]); P.append([(r + e) * .5, y + .07]); P.append([e + .05, y + .06]); P.append([e - .07, y - .02]); r = e - .01; if r > 13.4: P.append([e - .10, prof(r) + .10])
	P.append([13.25, -.12]); P.append([12.7, -.13])
	for i in P.size():
		if i: l += Vector2(P[i][0] - P[i - 1][0], P[i][1] - P[i - 1][1]).length()
		var a := BROOK + sin(P[i][0] * .42) * .30 / maxf(P[i][0], 10.0) + sin(P[i][0] * 1.13) * .10 / maxf(P[i][0], 10.0); var w := .42 + .26 * smoothstep(50.0, 14.0, P[i][0]) + sin(P[i][0] * 2.7) * .07; var s := Vector3(cos(a), 0, sin(a)); var o := Vector3(sin(a) * P[i][0], P[i][1], -cos(a) * P[i][0])
		for k in 5: var x := k * .5 - 1.0; v.append(o + s * x * w + Vector3(0, .02 * (1.0 - x * x), 0)); u.append(Vector2(x * w * 2.2, l * 1.6 + 3.0)); c.append(Color(x * .5 + .5, .45, 0))
		if i: for k in 4: var b := (i - 1) * 5 + k; ix.append_array([b, b + 1, b + 5, b + 1, b + 6, b + 5])
	var A := []; A.resize(Mesh.ARRAY_MAX); A[Mesh.ARRAY_VERTEX] = v; A[Mesh.ARRAY_COLOR] = c; A[Mesh.ARRAY_TEX_UV] = u; A[Mesh.ARRAY_INDEX] = ix; var me := ArrayMesh.new(); me.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES, A)
	var m := MeshInstance3D.new(); m.mesh = me; m.material_override = Kit.sm("fall"); m.material_override.set_shader_parameter("cling", 1.0); m.material_override.render_priority = 1; m.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF; body.add_child(m)
## the oldest trees of the forest stand round it like a second wall
func wood() -> void:
	var r := RandomNumberGenerator.new(); r.seed = 9; var L := {}; var n := 0
	for i in 900:
		var a := r.randf_range(-PI, PI); var d := r.randf_range(28.0, 86.0); var u := sin(a) * d; var v := -cos(a) * d; var hill := absf(a) < FAN + .10
		if n >= (76 if Game.quality > .8 else 46) or hill and (d < 63.5 or d > 80.0) or absf(a) < 1.0 and d > 67.0 or not hill and (d > 66.0 or absf(u) < 14.0 or v < 21.0 or d < 40.0 and absf(u) < 24.0): continue
		var ok := true; for k in L: for q in L[k]: if Vector2(q[1].x - u, q[1].y - v).length() < 7.2: ok = false
		if not ok: continue
		var k: String = ["oak0", "oak1", "oak2", "pine0", "oak1", "pine1"][r.randi() % 6]; if not L.has(k): L[k] = []
		var w := at(u, 0, v); w.y = World.h(w.x, w.z) - .35; L[k].append([w, Vector2(u, v), r.randf_range(1.75, 2.5) if k[0] == "o" else r.randf_range(1.5, 2.1), r.randf() * TAU]); n += 1
	for k in L:
		var mm := MultiMesh.new(); mm.transform_format = MultiMesh.TRANSFORM_3D; mm.mesh = Kit.M[k + "_1"]; mm.instance_count = L[k].size(); var inv := global_transform.affine_inverse(); var c := StaticBody3D.new(); c.collision_layer = 8; c.collision_mask = 0; body.add_child(c)
		for i in L[k].size(): var q: Array = L[k][i]; mm.set_instance_transform(i, inv * Transform3D(Basis(Vector3.UP, q[3]).scaled(Vector3.ONE * q[2]), q[0])); var y := CylinderShape3D.new(); y.radius = .42 * q[2]; y.height = 9.0; var z := CollisionShape3D.new(); z.shape = y; c.add_child(z); z.global_position = q[0] + Vector3(0, 4.0, 0)
		var m := MultiMeshInstance3D.new(); m.multimesh = mm; body.add_child(m); m.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_ON if Game.quality > .8 else GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
func _process(dt: float) -> void:
	tick -= dt; var p := Game.hero.global_position; var d := Vector2(p.x - AT.x, p.z - AT.y).length()
	if tick < 0.0:
		tick = .5
		if body == null and d < 460.0: build()
		elif body and d > 620.0: body.queue_free(); body = null; beams.clear()
	if body == null or Game.inside: near = false; return
	var day: float = 1.0 - Game.sky.night; var on: float = lerpf(.40, 1.0, day) * (1.0 - .75 * Game.sky.storm); for b in beams: b[0].set_shader_parameter("on", b[1] * on * .8); b[0].set_shader_parameter("hue", Color(.62, .76, 1.0).lerp(Color(1, .84, .52), day))
	lampa.light_energy = 2.3 + sin(Time.get_ticks_msec() * .011) * .2; var was := near; near = d < (62.0 if not near else 76.0) and absf(p.y - global_position.y) < 40.0
	if near and not Game.flag("sanct") and d < 58.0 and Film.can(): enter()
	if d > 84.0: return
	drift += dt * 9.0; while drift > 1.0: drift -= 1.0; var a := randf() * TAU; var r := sqrt(randf()) * 13.0; Game.fx.put(7, p + Vector3(cos(a) * r, randf_range(.2, 6.0), sin(a) * r), Vector3(randf_range(-.2, .2), randf_range(-.10, .22), randf_range(-.2, .2)), .055, .02, randf_range(2.5, 5.0), Color(1, .90, .60) if day > .4 else Color(.62, .90, 1.0), 0, 0, .3)
	leaf_t -= dt; if leaf_t < 0.0: leaf_t = randf_range(.25, .8); Game.fx.put(4, at(randf_range(-26, 26), 24.0, randf_range(-34, 34)), Vector3(randf_range(-.6, .6), -.7, randf_range(-.6, .6)), .15, .15, 9.0, [Color(.50, .72, .26), Color(.85, .70, .26), Color(.36, .60, .24)][randi() % 3], .35, randf_range(-2, 2), .8)
## the first time he comes: the eye goes through the great arch, up over the whole bowl, and down to where one prays
func enter() -> void:
	Game.put("sanct"); Snd.play("sfx_heaven", -5); var h: Player = Game.hero; var u: Vector3 = global_position - h.global_position; h.face = atan2(u.x, u.z); h.lastface = h.face
	Film.roll(16.0, func(t: float) -> Array:
		if t < 3.4: var w := smoothstep(0.0, 3.4, t); return [at(6.0 - 3.6 * w, 1.0 + 1.6 * w, 50.0 - 6.0 * w), at(0, 9.0 + 1.5 * w, 8.0), 60.0]
		if t < 6.4: var w := smoothstep(3.4, 6.4, t); return [at(-1.2 + 1.2 * w, 2.4 + 1.2 * w, 33.0 - 17.0 * w), at(0, 9.0 + 3.0 * w, -30.0), 68.0]
		if t < 12.2: var w := smoothstep(6.4, 12.2, t); var a := lerpf(.52, -.10, w); return [at(sin(a) * 51.0, TOP + 3.2 + 5.5 * w, -cos(a) * 51.0), at(2.0 - 2.0 * w, 1.0, 3.0), 66.0]
		var w := smoothstep(12.2, 16.0, t); return [at(5.6 - 1.4 * w, 9.5 - 4.4 * w, 16.5 - 4.0 * w), at(0, 2.6 - 1.0 * w, -4.0), 56.0],
		[[1.0, func(): Film.title("The Sanctuary", "Be still, and know that I am God")]], func(): Game.hud.toast("Go to the middle, kneel, and pray.", 6); Game.keep())
func words() -> Array:
	var s: int = Game.stage; var g: Array = WORDS[0]; for q in WORDS: if s >= q[0]: g = q
	var n := Game.num("prayers"); var o: Array = []
	if n == 1: o = ["grace_10", "grace_11", "grace_12", "grace_13"] + g[1]
	elif not Game.flag("word_%d" % g[0]): o = g[1].duplicate()
	else: o = ["grace_1%d" % (4 + n % 4), g[1][-1]]
	Game.put("word_%d" % g[0]); return o
func pray() -> void:
	if busy or not Film.can(): return
	busy = true; var h: Player = Game.hero; h.lock = true; h.velocity = Vector3.ZERO; var a := h.global_position; var b := at(0, DAIS, .9); var f := atan2(b.x - a.x, b.z - a.z); if h.mount: Game.dismount()
	if a.distance_to(b) > .5: h.face = f; h.lastface = f; var k := 0.0; var T := a.distance_to(b) / 1.9; while k < 1.0: await get_tree().physics_frame; k = minf(1.0, k + get_physics_process_delta_time() / T); h.global_position = a.lerp(b, k); h.velocity = Vector3.ZERO; h.body.play("walk", .15, 1.0)
	h.body.play("idle", .3); h.face = YAW + PI; h.lastface = h.face; h.lock = false; Game.put("prayers", Game.num("prayers") + 1); var heal := Game.num("prayers") == 1
	Film.roll(10.4, func(t: float) -> Array:
		if t < 3.4: var w := smoothstep(0.0, 3.4, t); return [at(1.9 - .5 * w, DAIS + 1.25 - .25 * w, -2.7), at(0, DAIS + .95, .7), 40.0]
		if t < 6.2: var w := smoothstep(3.4, 6.2, t); return [at(.9, DAIS + .55, 4.6 + .8 * w), at(0, 4.0 + 17.0 * w, -1.8), 64.0]
		var w := smoothstep(6.2, 10.4, t); return [at(5.5 * cos(w * .7 + .5), 9.0 - 5.4 * w, 7.5 - 1.0 * w), at(0, DAIS + 1.1 + 1.2 * (1.0 - w), .4), 48.0],
		[[.25, func(): h.poser.kneel_to = 1.0; Snd.play("sfx_cloak", -8)], [2.6, func(): Snd.play("sfx_heaven", 2), true], [3.5, shine, true], [6.6, whole.bind(heal), true]], speak)
func shine() -> void: glow = Grace.beam(at(0, DAIS, .9), 2.5, 400.0, Color(1, .88, .60), 62.0); glow.power = .80
func whole(first: bool) -> void:
	var h: Player = Game.hero; if first: h.hpmax += 2
	h.hp = h.hpmax; h.wind = h.windmax; Game.hud.pulse("life"); Snd.play("sfx_restore_1", -3); Game.main.life.near_wilds(h.global_position) if Game.main.life.has_method("near_wilds") else null
	for i in 46: var a := i * TAU / 23.0; Game.fx.put(7, h.global_position + Vector3(cos(a) * 1.6, i * .06, sin(a) * 1.6), Vector3(-cos(a) * .35, .55, -sin(a) * .35), .11, .02, randf_range(1.6, 3.2), [Color(1, .90, .58), Color(1, 1, .92)][i % 2], -.05, 0, .3)
func speak() -> void:
	var h: Player = Game.hero; h.lock = true; Game.hud.film_to = 1.0; Game.hud.film = 1.0; h.poser.kneel_to = 1.0; var L := words(); var S := [[at(1.6, DAIS + .85, -3.1), at(0, DAIS + .42, .9), 3.0, 42.0], [at(-4.3, DAIS + 2.3, 5.2), at(0, DAIS - .25, .3), 2.0, 46.0], [at(-1.5, DAIS + .62, -2.5), at(0, DAIS + .52, .9), 3.0, 40.0]]
	for i in L.size(): Game.story.keep_shot = S[i % 3]; Game.cam.shot = S[i % 3]; await Game.story.say([L[i]]); h.lock = true; h.inv = 2.0; h.poser.kneel_to = 1.0
	if is_instance_valid(glow): glow.span = glow.tm + 2.4
	h.poser.kneel_to = 0.0; await get_tree().create_timer(1.3, false).timeout; Game.story.keep_shot = []; Game.cam.shot = []; Game.cam.yaw = h.face + PI; Game.cam.pitch = .2; Game.hud.film_to = 0.0; h.lock = false; busy = false
	Game.hud.found("Words of Knowledge", ("Your life has grown, and is full again.\n" if Game.num("prayers") == 1 else "Your life is full again.\n") + Keys.say(Game.story.now[0]), "life"); Game.hud.goal(); Game.keep()

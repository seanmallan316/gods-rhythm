extends Node3D
## The isles are restless while the Song is broken. Whirlwinds take homes, and people build them again with the wood he brings.
## The ground turns over in its sleep and opens on halls of the First Singers.
const NEED := 3
const HILDE := ["hilde_the_carpenter_c1bf7c18", "hilde_the_carpenter_f5d1b7d5", "hilde_the_carpenter_2699bdc1", "hilde_the_carpenter_dc6e91ca", "hilde_the_carpenter_ff738b53", "hilde_the_carpenter_d8164121"]
const OWN := {"tove": ["tove_38efad2d", "tove_d4e7c370", "tove_7ec66cec"], "gorm": ["gorm_c8294dcd", "gorm_f6840de3", "gorm_370b3126"]}
const QUILL := ["quill_the_lorekeeper_6bc22e83", "quill_the_lorekeeper_ccc8503f", "quill_the_lorekeeper_060bf1ad", "quill_the_lorekeeper_4c45b9cf", "quill_the_lorekeeper_f57825b7"]
const SCROLL := ["the_first_singer_36eed667", "the_first_singer_c1674129", "the_first_singer_e9111467", "the_first_singer_cc696799", "the_first_singer_0eecee79", "the_first_singer_48bc630d", "the_first_singer_64c47847", "the_first_singer_09bc5de4", "the_first_singer_cd290336", "the_first_singer_0009b69e"]
const TEACH := {3: "winds", 5: "timber", 9: "deep"}
const VILLAGE := {"home": "Hearthhaven", "amberh": "Amber Vale", "sea": "Saltwick", "frost": "Frostvil"}
var houses: Array = []; var shown := {}; var stagen := {}; var rifts: Array = []; var open_ := {}; var doors := {}; var folks := {}; var wind_t := 380.0; var quake_t := 560.0; var tick := 0.0; var t := 0.0; var tw := {}; var logn := {}; var hidn := {}; var busy := false; var tremble := 0.0; var fire: Wildfire; var fire_t := 330.0; var warn := 0.0; var opening := -1
func F(k: String) -> bool: return Game.flag(k)
func _ready() -> void:
	houses = Game.main.places.homes; rifts = JSON.parse_string(FileAccess.get_file_as_string("res://world/rifts.json"))
	for i in rifts.size(): rifts[i]["i"] = i; rifts[i]["p"] = World.on(rifts[i].x, rifts[i].z)
func ruins() -> Dictionary: return Game.flags.get("ruins", {})
func box() -> Node3D: var n := Node3D.new(); add_child(n); return n
# ---------------------------------------------------------------- every moment
func _physics_process(dt: float) -> void:
	if Game.mode != "play": return
	t += dt; tick -= dt; var h: Player = Game.hero; var p = h.global_position; h.blow = Vector3.ZERO
	if tick < 0: tick = .5; agree(); near(p); note(p)
	if tw: whirl(dt, h, p)
	if tremble > 0: tremble -= dt; shaking(dt, p)
	if not Game.inside: thin(dt, p)
	for k in logn: var n: Node3D = logn[k]; if n.visible and n.global_position.distance_to(p) < 1.9: pick_log(k); break
	if Game.inside or Game.stage < 5 or busy: return
	if tw.is_empty(): wind_t -= dt
	quake_t -= dt
	if wind_t < 0 and Game.main.wilds.quiet(p): wind_t = randf_range(620, 1100); storm_comes()
	elif quake_t < 0 and tw.is_empty() and Game.main.wilds.quiet(p): quake_t = randf_range(640, 1150); quake()
	if not is_instance_valid(fire): fire_t -= dt
	if fire_t < 0 and tw.is_empty() and tremble <= 0 and Game.sky.storm < .3 and Game.main.lands not in ["Frostcrown", "Frostvil", "The Echo Canyons"] and Game.main.wilds.quiet(p): fire_t = 12.0; var fq := Wildfire.find(p); if fq: fire_t = randf_range(560, 980); fire = Wildfire.start(fq)
## what is seen must be what the save says: after loading, after a new beginning, always
func agree() -> void:
	var want := {}; for i in rifts.size(): if F("rift_%d" % i): want[i] = 1
	var ch := false; for i in open_.keys(): if not want.has(i) and i != opening: close(i); ch = true
	for i in want: if not open_.has(i): carve(i, 1.0); settle_(i); ch = true
	if ch: World.redraw(); nearest_rift(Game.hero.global_position)
	var R := ruins(); for i in shown.keys(): if not R.has(str(i)): show_house(i, 2)
	for k in R: if shown.get(int(k), 2) != int(R[k]): show_house(int(k), int(R[k]))
	var H: Array = Game.flags.get("hid", []); for k in hidn.keys(): if k not in H: Game.main.places.show_spot(k, true); hidn.erase(k)
	for k in H: if not hidn.has(k): hidn[k] = 1; Game.main.places.show_spot(k, false)
	var L: Array = Game.flags.get("logs", []); for k in logn.keys(): if int(k) >= L.size() or L[int(k)] == null: logn[k].queue_free(); logn.erase(k)
	for i in L.size(): if L[i] != null and not logn.has(i): Kit.wreck(); var n := box(); n.add_child(Kit.node("woodlog", Vector3.ZERO, i * 1.9, 1.15)); n.position = World.on(L[i][0], L[i][1], .02); var c: MeshInstance3D = Game.main.wilds.pillar(Color(1, .80, .42)); c.position.y = .4; n.add_child(c); logn[i] = n
	people()
## the places he has come near to, so that the wind can find him a new one
func note(p: Vector3) -> void:
	if Game.inside: return
	var B: Dictionary = Game.flags.get("been", {}); for z in Game.main.places.shrines: if not B.has(z[0]) and Vector2(z[1].x - p.x, z[1].z - p.z).length() < 240.0: B[z[0]] = 1; Game.flags["been"] = B
func near(p: Vector3) -> void:
	for k in logn: logn[k].visible = logn[k].global_position.distance_to(p) < 150
	nearest_rift(p)
func nearest_rift(p: Vector3) -> void:
	var b := 1e9; var v := Vector4(0, 0, 0, 0)
	for i in open_: var d: float = Vector2(rifts[i].x - p.x, rifts[i].z - p.z).length(); if d < b: b = d; v = Vector4(rifts[i].x, rifts[i].z, 62.0, 10.0 + rifts[i].a)
	RenderingServer.global_shader_parameter_set("rift", v)
# ---------------------------------------------------------------- the whirlwind
func whole() -> Array: return houses.filter(func(q): return q.door >= 3 and not ruins().has(str(q.i)))
func storm_comes() -> void:
	var p = Game.hero.global_position; var C := []; if ruins().is_empty(): C = whole().filter(func(q): var d: float = q.p.distance_to(p); return d > 60 and d < 900)
	Game.sky.storm_to = 1.0; Game.sky.wt = 200.0; warn = 16.0; busy = true; Game.hud.toast("The wind turns. The sky goes dark. Something is coming.", 6); Snd.play("amb_wind_2", 2)
	await get_tree().create_timer(14.0, false).timeout; busy = false
	if Game.inside or Game.story.busy: wind_t = 40.0; return
	if C.is_empty(): tornado(-1); return
	C.sort_custom(func(a, b): return a.p.distance_to(p) < b.p.distance_to(p)); tornado(C[randi() % mini(C.size(), 6)].i)
## how strong it is. No two are alike: many are small, a few tear up everything in their way
const MIGHT := [[.55, 3.0, "A Small Whirlwind"], [.8, 3.0, "A Whirlwind"], [1.05, 2.4, "A Strong Whirlwind"], [1.35, 1.4, "A Great Whirlwind"], [1.7, .8, "A Monstrous Whirlwind"]]
static func might() -> Array:
	var s := 0.0; for m in MIGHT: s += m[1]
	var x := randf() * s; for m in MIGHT: x -= m[1]; if x <= 0.0: return m
	return MIGHT[1]
## i: which house it is after; -1: it only crosses the wild
func tornado(i := -1, way := [], force := -1) -> void:
	Kit.wreck(); var p = Game.hero.global_position; var a: Vector3; var dir: Vector3
	if i >= 0:
		a = houses[i].p; var n = null; for q in whole(): if q.i != i and q.p.distance_to(a) < 46 and (n == null or q.p.distance_to(a) < n.p.distance_to(a)): n = q
		dir = (n.p - a) if n else Vector3(randf_range(-1, 1), 0, randf_range(-1, 1))
	else: var g := randf() * TAU; a = p + Vector3(sin(g), 0, cos(g)) * 75.0; dir = Vector3(cos(g), 0, -sin(g))
	if way: dir = way[1] - way[0]
	dir.y = 0; dir = dir.normalized(); if not way and (a - dir * 200).distance_to(p) < (a + dir * 200).distance_to(p) * .5: dir = -dir if i < 0 else dir
	var mt = might() if force < 0 else MIGHT[force]; var size_: float = .52 + .46 * mt[0]; var n := box(); var L := []
	for k in 3:
		var m := MeshInstance3D.new(); m.mesh = tube(); m.material_override = Kit.sm("twister"); m.material_override.set_shader_parameter("layer", float(k)); m.material_override.set_shader_parameter("power", 0.0); m.material_override.render_priority = 3 - k; m.custom_aabb = AABB(Vector3(-70, -10, -70), Vector3(140, 150, 140)); m.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF; n.add_child(m); L.append(m)
	for k in 2:
		var mm := MultiMesh.new(); mm.transform_format = MultiMesh.TRANSFORM_3D; var q := QuadMesh.new(); q.size = Vector2.ONE; mm.mesh = q; mm.instance_count = [420, 110][k]; for j in mm.instance_count: mm.set_instance_transform(j, Transform3D.IDENTITY)
		var m := MultiMeshInstance3D.new(); m.multimesh = mm; m.material_override = Kit.sm("whirl"); m.material_override.set_shader_parameter("mode", k); m.material_override.set_shader_parameter("power", 0.0); m.material_override.render_priority = 4; m.custom_aabb = AABB(Vector3(-70, -20, -70), Vector3(140, 160, 140)); m.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF; n.add_child(m); L.append(m)
	tw = {"n": n, "L": L, "a": a - dir * 230.0, "b": a + dir * 250.0, "dir": dir, "e": mt[0] * randf_range(.94, 1.06), "nm": mt[2], "pace": randf_range(7.2, 11.5), "puppet": false, "safe": 0.0, "straight": false, "s": 0.0, "k": 0.0, "end": false, "aim": i, "broke": [], "fly": [], "tr": 0.0, "up": 0.0, "p": a - dir * 230.0}
	if way: tw.a = way[0]; tw.b = way[1]; tw.p = way[0]
	tw.size = size_; for m in L: m.material_override.set_shader_parameter("size", size_)
	tw.sea = 1.0 if over(tw.p) else 0.0; tw.was = tw.sea > .5; tw.dr = 0.0; tw.shed = 0.0; tw.foam = null
	Game.sky.storm_to = 1.0
	if Film.can(): wind_film()
	else: Game.hud.toast("A waterspout! Stay out of its reach." if tw.was else "A whirlwind! Stay out of its reach.", 5)
func tube() -> ArrayMesh:
	var v := PackedVector3Array(); var u := PackedVector2Array(); var ix := PackedInt32Array(); var W := 28; var H := 34
	for j in H + 1: for i in W + 1: v.append(Vector3.ZERO); u.append(Vector2(i / float(W), pow(j / float(H), 1.35)))
	for j in H: for i in W: var a := j * (W + 1) + i; ix.append_array([a, a + 1, a + W + 2, a, a + W + 2, a + W + 1])
	var A := []; A.resize(Mesh.ARRAY_MAX); A[Mesh.ARRAY_VERTEX] = v; A[Mesh.ARRAY_TEX_UV] = u; A[Mesh.ARRAY_INDEX] = ix; var m := ArrayMesh.new(); m.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES, A); return m
func whirl(dt: float, h: Player, p: Vector3) -> void:
	var full: float = tw.a.distance_to(tw.b); tw.safe = maxf(0.0, tw.safe - dt); if not tw.puppet: tw.s += dt * tw.pace
	tw.k = move_toward(tw.k, 0.0 if tw.end else 1.0, dt * .35); var side := Vector3(tw.dir.z, 0, -tw.dir.x); var c: Vector3 = tw.a + tw.dir * tw.s + side * (0.0 if tw.straight else sin(tw.s * .035) * 11.0 * smoothstep(0.0, 1.0, absf(tw.s - 230.0) / 60.0)); if tw.puppet: c = tw.p
	var wet_ := over(c); c.y = surface(c) if wet_ else maxf(World.h(c.x, c.z), 0.0); tw.p = c; tw.n.position = c; spout(dt, c, wet_)
	for m in tw.L: m.material_override.set_shader_parameter("power", tw.k); m.material_override.set_shader_parameter("sea", tw.sea); m.material_override.set_shader_parameter("level", c.y if wet_ else -999.0)
	if tw.s > full: tw.end = true
	if tw.end and tw.k <= 0.0: finish_wind(); return
	var d := Vector2(c.x - p.x, c.z - p.z).length(); Snd.roar = clampf(1.0 - d / 260.0, 0, 1) * tw.k; if d < 120: Game.shake((1.0 - d / 120.0) * .16 * tw.k * minf(1.3, .4 + .6 * tw.e)); Game.stir(c + Vector3(0, 1, 0), 5.0)
	carry(dt, c)
	if tw.k < .5 or tw.puppet: return
	# homes in its way
	for q in houses: if q.door >= 3 and tw.aim >= 0 and tw.broke.size() < (0 if tw.e < .7 else 1 if tw.e < 1.0 else 2 if tw.e < 1.3 else 3) and not ruins().has(str(q.i)) and Vector2(q.p.x - c.x, q.p.z - c.z).length() < 9.0 * maxf(1.0, tw.size): wreck(q)
	tw.tr -= dt; if tw.tr < 0: tw.tr = .4; sweep(c)
	# and he himself
	trouble = 0.0; if d < reach() and not Game.inside and not h.lock and not h.gone: drag(dt, h, c, p, d)
## it draws everything to itself. Far out one only leans against it; the nearer, the harder every step away from it, until no legs are strong enough
var trouble := 0.0
func reach() -> float: return 34.0 + 26.0 * tw.e
func pull(d: float) -> float: return (5.0 + 8.5 * tw.e) * pow(clampf(1.0 - d / reach(), 0.0, 1.0), 1.45) * (.22 if tw.safe > 0.0 else 1.0)
func drag(dt: float, h: Player, c: Vector3, p: Vector3, d: float) -> void:
	var v := pull(d); var to := Vector3(c.x - p.x, 0, c.z - p.z).normalized(); var b := to * v + to.cross(Vector3.UP) * v * .42; var low = p.y - tw.p.y < 9.0; tw.up -= dt
	if h.boat: h.boat.drag_ = b * .8
	elif h.mount: h.mount.global_position += b * .45 * dt if not h.mount.test_move(h.mount.global_transform, b * .45 * dt) else Vector3.ZERO
	elif h.st != "climb": h.blow = b; h.cape.storm_v = b * 1.7; h.gale = to * clampf(v / 9.0, 0.0, 1.0)
	if v > 2.0 and randf() < dt * v * 3.0: var s := to.cross(Vector3.UP); Game.fx.put([0, 4][randi() % 2], p - to * randf_range(1, 5) + s * randf_range(-3, 3) + Vector3(0, randf_range(.1, 1.8), 0), to * (6.0 + v * 1.4), .10, .06, .8, Color(.55, .46, .30, .7), 0, randf_range(-6, 6), .3)
	if v > 1.6: Game.hint("gale", "It drags at you! Run straight away from it. The nearer it is, the harder it pulls.", 5)
	if low and v > 5.4: trouble = v; Game.hint("gale2", "Too strong to outrun! Grab hold of something: {use}", 4)
	if d < 4.5 + 3.2 * tw.size and low and tw.safe <= 0.0 and Gale.ready_():
		if h.mount: Game.dismount()
		if h.boat: var bo = h.boat; h.boat = null; bo.left()
		Gale.make(self).taken()
## the moment it is too strong for him there is something to catch hold of
func offer(p: Vector3) -> void:
	if trouble <= 0.0 or tw.is_empty() or tw.end or not Gale.ready_() or Game.hero.st not in ["ground", "air", "hurt"]: return
	var q := Gale.trunk(p); Game.near = {"p": (q[0] + Vector3(0, 1.9, 0)) if q else p + Vector3(0, 2.3, 0), "label": "Grab hold!", "f": func(): Gale.make(self).hold_on()}
## where there is water under it, and how high that stands
func surface(p: Vector3) -> float: return World.water(p.x, p.z)
func over(p: Vector3) -> bool: return World.h(p.x, p.z) < surface(p) - .35
## over the sea it drinks: a rope of water, foam round its foot. Where it comes ashore it lets go of the water all at once, and takes up earth instead
func spout(dt: float, c: Vector3, wet_: bool) -> void:
	tw.sea = move_toward(tw.sea, 1.0 if wet_ else 0.0, dt / (2.6 if wet_ else 7.5))
	if tw.foam == null and tw.sea > 0.0: tw.foam = Game.main.sea.disc_(c, 15.0)
	if tw.foam: tw.foam.visible = wet_ and tw.k > .05; tw.foam.position = c + Vector3(0, .32, 0); tw.foam.rotation.y -= dt * 1.9; tw.foam.scale = Vector3.ONE * maxf(.05, tw.k) * (1.0 + .06 * sin(tw.s * .9))
	if tw.k < .25: return
	if wet_:
		tw.dr -= dt; if tw.dr < 0.0: tw.dr = .55; Game.main.sea.drop(c, 1.1)
	if tw.was and not wet_: ashore(c)
	elif wet_ and not tw.was: Snd.at("sfx_rogue_wave", c, 4); Game.main.sea.drop(c, 2.2)
	tw.was = wet_; tw.shed -= dt * (1.0 if wet_ else tw.sea * 1.6)
	while tw.shed < 0.0: # water it cannot hold
		tw.shed += .035; var a := randf() * TAU; var o := Vector3(cos(a), 0, sin(a)); var r := randf_range(4.0, 11.0); var v := o.cross(Vector3.UP) * -randf_range(5, 12) + o * randf_range(3, 9)
		if randf() < .7: Game.fx.put(1, c + o * r + Vector3(0, randf_range(.5, 9.0), 0), v + Vector3(0, randf_range(3, 9), 0), randf_range(.10, .24), .04, randf_range(.8, 1.6), Color(.90, .97, 1, .95), 12)
		else: Game.fx.put(0, c + o * r + Vector3(0, randf_range(.5, 3.0), 0), v * .4 + Vector3(0, 2.4, 0), 1.2, 4.6, randf_range(1.1, 2.0), Color(.74, .85, .92, .15), -.2, randf_range(-.5, .5), .8)
## all its water at once: thrown out on every side, and raining down again
func burst(c: Vector3) -> void:
	var n := Node3D.new(); add_child(n); n.global_position = c; var mt := []
	for k in 2:
		var mm := MultiMesh.new(); mm.transform_format = MultiMesh.TRANSFORM_3D; var q := QuadMesh.new(); q.size = Vector2.ONE; mm.mesh = q; mm.instance_count = [340, 64][k] if Game.quality > .4 else [220, 40][k]; for j in mm.instance_count: mm.set_instance_transform(j, Transform3D.IDENTITY)
		var m := MultiMeshInstance3D.new(); m.multimesh = mm; m.material_override = Kit.sm("burst"); m.material_override.set_shader_parameter("mode", k); m.material_override.render_priority = 5 - k; m.custom_aabb = AABB(Vector3(-90, -20, -90), Vector3(180, 90, 180)); m.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF; n.add_child(m); mt.append(m.material_override)
	var w := n.create_tween(); w.tween_method(func(v: float): for m in mt: m.set_shader_parameter("age", v), 0.0, 4.8, 4.8); w.tween_callback(n.queue_free)
func ashore(c: Vector3) -> void:
	var D := c.distance_to(Game.hero.global_position); Snd.at("sfx_spout_burst", c, 12); (Snd.play("sfx_spout_burst", -4 - D * .06) if D < 220.0 else null); if D < 160.0: Game.shake(.9 * (1.0 - D / 170.0)); Game.rumble(.7, .5)
	Game.main.sea.drop(c - tw.dir * 8.0, 4.0)
	burst(c)
	for w in 3:
		for i in 110: # it flies everywhere: low and far, high and slow
			var a := randf() * TAU; var o := Vector3(cos(a), 0, sin(a)); var f := randf(); var v = o * lerpf(24.0, 7.0, f) * randf_range(.7, 1.15) + Vector3(0, lerpf(6.0, 25.0, f) * randf_range(.8, 1.15), 0) + tw.dir * 5.0
			Game.fx.put(1, c + o * randf_range(1.0, 6.0) + Vector3(0, randf_range(.5, 7.0 + w * 5.0), 0), v, randf_range(.14, .40), .06, randf_range(1.1, 2.4), Color(.88, .96, 1, .95), 14)
		for i in 26: var a := randf() * TAU; var o := Vector3(cos(a), 0, sin(a)); Game.fx.put(0, c + o * randf_range(2.0, 7.0) + Vector3(0, randf_range(.5, 6.0), 0), o * randf_range(5, 15) + Vector3(0, randf_range(1.5, 7.0), 0), 1.8, 7.5, randf_range(1.3, 2.6), Color(.80, .90, .96, .26), -.1, randf_range(-.5, .5), 1.4)
		await get_tree().create_timer(.16, false).timeout
		if tw.is_empty(): return
func lift(p: Vector3) -> float: return 0.0 if tw.is_empty() or tw.k < .3 else 11.0 * clampf(1.0 - Vector2(tw.p.x - p.x, tw.p.z - p.z).length() / 26.0, 0, 1) * clampf(1.0 - (p.y - tw.p.y - 45.0) / 25.0, 0, 1)
## big things that go round with it and are flung away in the end
func carry(dt: float, c: Vector3) -> void:
	for e in tw.fly.duplicate():
		e.t += dt; var y: float = minf(e.t * 7.0, 34.0) * e.h; var r: float = 6.0 + y * .42; var a: float = e.a + e.t * 3.1; var n: Node3D = e.n; n.global_position = c + Vector3(cos(a) * r, y + 1.0, sin(a) * r); n.rotation += Vector3(2.1, 1.3, 1.7) * dt * e.h
		if e.t > e.life or tw.end: tw.fly.erase(e); fling(n, (n.global_position - c).normalized() * 16.0)
func fling(n: Node3D, v: Vector3) -> void:
	var tm := 0.0
	while is_instance_valid(n) and tm < 4.0:
		await get_tree().physics_frame; tm += 1.0 / 60; v.y -= 14.0 / 60; n.global_position += v / 60.0; n.rotation += Vector3(.05, .03, .04); if n.global_position.y < World.h(n.global_position.x, n.global_position.z): break
	if not is_instance_valid(n): return
	Game.fx.dust(n.global_position, 8); Snd.at("sfx_crate_1", n.global_position, 2); n.queue_free()
func toss(mesh: String, p: Vector3, s := 1.0) -> void:
	if tw.is_empty() or tw.fly.size() > 9 or not Kit.M.has(mesh): return
	var n := Kit.node(mesh, p, 0, s); add_child(n); tw.fly.append({"n": n, "t": 0.0, "a": atan2(p.z - tw.p.z, p.x - tw.p.x), "h": randf_range(.6, 1.2), "life": randf_range(3.0, 7.5)})
## trees are torn out, fences and stalls fly, loose things follow
func sweep(c: Vector3) -> void:
	var up := []; for q in Game.main.flora.trees(c, 6.5): if q[1] != "bush" and up.size() < 2 and tw.get("felled", 0) < int(4 + 13 * tw.e): up.append(q)
	for q in up: tw["felled"] = tw.get("felled", 0) + 1; Game.main.flora.fell(q[2]); toss(Game.main.flora.vk(q[1], q[2]) + "_1" if Kit.M.has(Game.main.flora.vk(q[1], q[2]) + "_1") else "log_0", q[0], q[3]); Snd.at("sfx_house_break", q[0], -4, 1.5); if F("torn"): pass
	for k in Game.main.places.loose(c, 8.0): var H: Array = Game.flags.get("hid", []); if H.size() < 40 and k not in H: H.append(k); Game.flags["hid"] = H; hidn[k] = 1; var e = Game.main.places.spots[k]; Game.main.places.show_spot(k, false); toss(e[4], e[3].origin); Game.fx.chips(e[3].origin + Vector3(0, .6, 0), 8, Color(.6, .42, .26))
	for o in Game.things: if is_instance_valid(o) and not o.freeze and o.global_position.distance_to(c) < 13: var to: Vector3 = c - o.global_position; to.y = 0; o.sleeping = false; o.linear_velocity = to.normalized() * 5.0 + to.normalized().cross(Vector3.UP) * 9.0 + Vector3(0, 11, 0)
func wreck(q: Dictionary) -> void:
	tw.broke.append(q.i); var R := ruins(); R[str(q.i)] = 0; Game.flags["ruins"] = R; show_house(q.i, 0); Snd.at("sfx_house_break", q.p, 8); Snd.play("sfx_house_break", -3); Game.shake(.7); Game.rumble(.8, .4); Game.fx.shatter(q.pre + "0x", q.t, tw.dir * 7.0 + Vector3(0, 7.0, 0), 1.0)
	for i in 12: Game.fx.dust(q.p + Vector3(randf_range(-3, 3), randf_range(0, 3), randf_range(-3, 3)), 3)
	Game.fx.chips(q.p + Vector3(0, 2, 0), 30, Color(.62, .44, .28)); toss("fence", q.p + Vector3(2, 1, 0)); toss("crate", q.p + Vector3(-2, 1, 0))
	if Film.can(false) and q.p.distance_to(Game.hero.global_position) < 320.0: wreck_film(q)
## a song of quiet skies, or the end of its way
func calm() -> bool:
	if tw.is_empty() or tw.end: return false
	tw.end = true; Game.sky.storm_to = 0.0; Game.sky.wt = 300.0; Game.fx.bloom(tw.p, 14)
	if tw.aim >= 0 and tw.broke.is_empty(): Game.put("saved", Game.num("saved") + 1); Game.hud.found("The wind lies down", "You sang it to rest, and not one home was harmed.", "song"); Game.main.wilds.jewels(Game.hero.global_position + Vector3(0, 1.2, 0), 25)
	else: Game.hud.toast("The wind hears you, and lies down.")
	return true
func finish_wind() -> void:
	var B: Array = tw.broke; tw.n.queue_free(); if tw.foam: tw.foam.queue_free()
	for e in tw.fly: e.n.queue_free()
	var dir: Vector3 = tw.dir; tw = {}; Snd.roar = 0.0; Game.sky.storm_to = 0.0; Game.sky.wt = 260.0; if B.is_empty(): return
	if Film.can() and houses[B[0]].p.distance_to(Game.hero.global_position) < 450.0: after_film(B[0])
	Game.put("owner", "tove" if Game.num("rebuilt") % 2 == 0 else "gorm"); Game.flags.erase("hmet"); if not Game.flags.has("track"): Game.put("track", "s_hilde")
	Game.hud.toast("%s in %s %s gone. Find Hilde the Carpenter among the ruins." % [["A home", "Two homes", "Three homes"][mini(B.size(), 3) - 1], VILLAGE[houses[B[0]].pre], "is" if B.size() == 1 else "are"], 8); Game.hud.goal(); Game.keep()
# ---------------------------------------------------------------- the homes: 0 a ruin, 1 a frame, 2 whole
func show_house(i: int, s: int) -> void:
	var q: Dictionary = houses[i]; Kit.wreck(); if stagen.has(i): stagen[i].queue_free(); stagen.erase(i)
	Game.main.places.swap(q, "" if s == 2 else "_r" if s == 0 else "_f"); if s == 2: shown.erase(i); return
	shown[i] = s; var n := box(); var m := Kit.node(q.n + ("_r" if s == 0 else "_f")); m.transform = q.t; n.add_child(m); stagen[i] = n
func first() -> int: # the home they are working on: one begun comes first
	var b := -1; for k in ruins(): if b < 0 or int(ruins()[k]) > int(ruins()[str(b)]): b = int(k)
	return b
func front(i: int, d: float, s := 0.0) -> Vector3: var q: Dictionary = houses[i]; var f := Vector3(sin(q.face), 0, cos(q.face)); var v: Vector3 = q.p + f * d + Vector3(f.z, 0, -f.x) * s; return World.on(v.x, v.z)
func who(id: String, n: String, m: String, h: float) -> Folk:
	if not folks.has(id): var f := Folk.make(id, n, m, h, Vector3(0, -50, 0), 0.0); f.hid = true; add_child(f); folks[id] = f
	return folks[id]
func stand(f: Folk, p: Vector3, at: Vector3) -> void:
	if f.id == "s_gorm" and (f.hid or f.home.distance_to(p) > 1.0): var o := f.get_node_or_null("seat"); if o == null: o = Kit.node("stool", Vector3.ZERO); o.name = "seat"; f.add_child(o)
	if f.hid or f.home.distance_to(p) > 1.0: f.hid = false; f.home = p; f.goal = p; f.global_position = p; f.face = atan2(at.x - p.x, at.z - p.z)
func people() -> void:
	var i := first(); var p = Game.hero.global_position
	if i >= 0 and tw.is_empty():
		var o: String = Game.flags.get("owner", "tove"); stand(who("s_hilde", "Hilde the Carpenter", "hilde", 1.68), front(i, 7.6, 2.4), front(i, 2)); stand(who("s_tove", "Tove", "tove", 1.66) if o == "tove" else who("s_gorm", "Gorm", "gorm", 1.72), front(i, 6.6, -2.2), front(i, 0))
	else: for k in ["s_hilde", "s_tove", "s_gorm"]: if folks.has(k) and not folks[k].hid and folks[k].global_position.distance_to(p) > 130: folks[k].hid = true
	var b := -1; for r in open_: if b < 0 or rifts[r].p.distance_to(p) < rifts[b].p.distance_to(p): b = r
	if b >= 0: stand(who("s_quill", "Quill the Lorekeeper", "quill", 1.74), spot(b, -37.0, 3.4), spot(b, -20.0, 0)) if folks.get("s_quill") == null or folks.s_quill.hid or rifts[b].p.distance_to(folks.s_quill.global_position) > 60 else null
	elif folks.has("s_quill"): folks.s_quill.hid = true
func news(id: String) -> bool:
	match id:
		"s_hilde": return first() >= 0 and (not F("hmet") or Game.num("wood") >= NEED)
		"s_quill": return not F("quill") or Game.num("scrolls") > Game.num("told")
	return false
func talk(id: String) -> void:
	var i := first(); var S = Game.story
	if id == "s_quill":
		if not F("quill"): await S.say([QUILL[0]]); Game.put("quill")
		elif Game.num("scrolls") >= 10 and not F("allscrolls"):
			await S.say([QUILL[3]]); Game.put("allscrolls"); Game.put("told", 10); for z in Game.main.wilds.S: Game.put("wm_" + z.k)
		elif Game.num("scrolls") > Game.num("told"): await S.say([QUILL[2]]); Game.put("told", Game.num("scrolls")); Game.main.wilds.jewels(folks.s_quill.global_position + Vector3(0, 1.4, 0), 12)
		else: await S.say([QUILL[1] if F("rift_%d" % near_rift()) and not F("rs_%d" % near_rift()) else QUILL[4]])
		if F("allscrolls") and not F("allgift"): Game.put("allgift"); Game.main.life.reward("vessel"); Game.hud.toast("Quill has drawn every secret of the isles on your map.", 6)
		Game.keep(); return
	if id != "s_hilde": await S.say([OWN[id.substr(2)][0 if i >= 0 else 2]]); return
	if i < 0: await S.say([HILDE[4]]); return
	if not F("hmet"): await S.say([OWN[Game.flags.get("owner", "tove")][0], HILDE[0] if Game.num("rebuilt") == 0 else HILDE[5]]); Game.put("hmet"); Game.put("track", "s_hilde"); Game.hud.goal(); await give_axe(); Game.hud.toast("Fell trees with the axe: %d logs for the frame, %d for the walls. Tall trees give more." % [NEED, NEED], 9); Game.keep(); return
	if Game.num("wood") < NEED: await S.say([HILDE[1]]); return
	await build(i)
func near_rift() -> int:
	var b := 0; for r in open_: if rifts[r].p.distance_to(Game.hero.global_position) < rifts[b].p.distance_to(Game.hero.global_position) or not open_.has(b): b = r
	return b
func build(i: int) -> void:
	var h: Player = Game.hero; var R := ruins(); var s := int(R[str(i)]); busy = true; Game.hud.film_to = 1.0; h.lock = true; Game.put("wood", Game.num("wood") - NEED); var q: Dictionary = houses[i]; var f := front(i, 13.0, 5.0) + Vector3(0, 4.2, 0); f.y = maxf(f.y, World.h(f.x, f.z) + 2.5); Game.story.keep_shot = [f, q.p + Vector3(0, 2.2, 0), 2.6, 44.0]; Game.cam.shot = Game.story.keep_shot
	Snd.play("sfx_hammering", 0); for k in 16: await get_tree().create_timer(.24, false).timeout; var c: Vector3 = q.p + Vector3(randf_range(-3, 3), randf_range(.4, 4.2), randf_range(-3, 3)); Game.fx.chips(c, 4, Color(.86, .66, .42)); Game.fx.dust(c, 2); if k == 8: raise(i, s)
	if s == 0: await Game.story.say([HILDE[2]])
	else:
		Film.title("A home stands again", VILLAGE[q.pre]); Game.put("rebuilt", Game.num("rebuilt") + 1); Game.fx.bloom(q.p, 9); Snd.play("sfx_restore_1", 0); var o: String = Game.flags.get("owner", "tove"); for z in ["s_hilde", "s_" + o]: if folks.has(z) and folks[z].body.has("cheer"): folks[z].wavet = 0.0
		await Game.story.say([HILDE[3], OWN[o][1]]); Game.main.wilds.jewels(h.global_position + Vector3(0, 1.3, 0), 20)
	Game.hud.film_to = 0.0; Game.hud.unreel();Game.story.keep_shot = []; Game.cam.shot = []; h.lock = false; busy = false
	if s == 1:
		var n := Game.num("rebuilt"); Game.hud.found("A home stands again", "%d rebuilt. The isles will not forget it." % n, "relics"); if n % 2 == 0: Game.main.wilds.give(["vessel", "hone", "shard"][(n / 2 - 1) % 3])
		if ruins().is_empty(): Game.flags.erase("ruins"); Game.flags.erase("hid"); if Game.flags.get("track", "") == "s_hilde": Game.flags.erase("track")
	Game.hud.goal(); tick = 0; Game.keep()
func raise(i: int, s: int) -> void:
	var R := ruins()
	if s == 0: R[str(i)] = 1
	else: R.erase(str(i))
	Game.flags["ruins"] = R; show_house(i, s + 1); Snd.play("sfx_crate_2", 0); Game.shake(.2)
	if stagen.has(i): var m: Node3D = stagen[i].get_child(0); var b := m.transform.basis; var w := create_tween(); m.transform.basis = b.scaled(Vector3(1, .05, 1)); w.tween_property(m, "transform:basis", b, .7).set_trans(Tween.TRANS_BACK).set_ease(Tween.EASE_OUT)
## wood is only to be had with an axe, so she lends him hers if he has found none
func give_axe() -> void:
	if F("arm_axe"): return
	Game.put("arm_axe"); Game.put("staff"); Game.hero.arm = "axe"; Snd.play("sfx_treasure", 0); Game.hud.found("The Woodsong Axe", "Hilde's own. {weapon} changes what you hold, {attack} swings it. Hold {attack} and let go: the Earthsplitter.", "axe"); await get_tree().create_timer(2.6, false).timeout
func pick_log(k) -> void:
	var L: Array = Game.flags.get("logs", []); logn[k].queue_free(); logn.erase(k); if int(k) < L.size(): L[int(k)] = null; Game.flags["logs"] = L
	add_wood(1)
func add_wood(n: int) -> void: Game.put("wood", Game.num("wood") + n); Snd.play("sfx_crate_2", -6, 1.2); Game.hud.pulse("gem"); var w := Game.num("wood"); Game.hud.toast("Wood: %d%s" % [w, ". Bring it to Hilde." if w >= NEED and w < NEED + n else ""], 2.6)
# ---------------------------------------------------------------- the earthquake
func quake(k := -1) -> void:
	var p = Game.hero.global_position
	if k < 0: # the nearest place that still sleeps, but not under his feet
		var b := 1e9; for r in rifts: var d: float = r.p.distance_to(p); if not open_.has(r.i) and d > 58 and d < b: b = d; k = r.i
	if k >= 0 and rifts[k].p.distance_to(p) < 420.0 and Film.can(): quake_film(k, p); return
	busy = true; tremble = 7.5; Snd.play("sfx_quake", 2); Game.hud.toast("The ground is moving!", 3.5); await get_tree().create_timer(2.6, false).timeout
	if k < 0: await get_tree().create_timer(4.0, false).timeout; busy = false; Game.hud.toast("The earth groans, and is still again."); return
	var r: Dictionary = rifts[k]; var far: bool = r.p.distance_to(p) > 420; Kit.wreck(); if not far: Snd.play("sfx_ground_split", 2)
	opening = k; open_[k] = {}
	for s in ([1.0] if far else [.12, .30, .52, .74, .90, 1.0]):
		carve(k, s); World.redraw(); nearest_rift(p); tremble = maxf(tremble, 1.5)
		if far: break
		for z in 5: Game.fx.dust(spot(k, randf_range(-26, 14), randf_range(-5, 5)), 6)
		await get_tree().create_timer(.42, false).timeout
	Game.put("rift_%d" % k); opening = -1; settle_(k); World.redraw(); busy = false; if not Game.flags.has("track"): Game.put("track", "s_rift%d" % k)
	Game.hud.toast("The ground has opened%s. Something glitters down there." % (" near by" if r.p.distance_to(p) < 160 else " in " + World.region(r.p)), 7); Game.hud.goal(); Game.keep()
## where a hall lies close under the turf the ground is cracked, breathes dust and sounds hollow; a great blow breaks it open (special.gd)
var hollow := {}; var puff := 0.0
func thin(dt: float, p: Vector3) -> void:
	puff -= dt; if puff > 0.0 or Game.stage < 5: return
	puff = .16
	for r in rifts:
		var k: int = r.i; var d: float = r.p.distance_to(p)
		if open_.has(k) or opening == k or d > 70.0:
			if hollow.has(k): hollow[k].queue_free(); hollow.erase(k)
			continue
		if not hollow.has(k): var n := box(); hollow[k] = n; n.position = r.p; for i in 9: var a = i * TAU / 9.0 + r.a; var s := Kit.node("rock%d" % (i % 3) if Kit.M.has("rock%d" % (i % 3)) else "rock0", World.on(r.x + cos(a) * (2.2 + i % 3 * .7), r.z + sin(a) * (2.2 + i % 3 * .7), -.10) - r.p, i * 1.7, .34 + .14 * (i % 3)); n.add_child(s)
		if d < 45.0: var a := randf() * TAU; var q := World.on(r.x + cos(a) * randf() * 2.4, r.z + sin(a) * randf() * 2.4, .1); Game.fx.put(0, q, Vector3(0, randf_range(.7, 1.6), 0), .15, 1.5, 1.8, Color(.86, .80, .66, .30), -.4, 0, .6)
		if d < 5.0 and Game.hero.st == "ground" and Game.hero.spd > 1.0 and randf() < .5: Snd.at("sfx_slam", p, -17, .5)
		if d < 6.5: Game.hint("hollow", "The ground sounds hollow here. One mighty blow might open it: hold {attack}, then let go.", 6)
func breach(g: Vector3) -> bool:
	if busy or Game.stage < 5: return false
	for r in rifts:
		if open_.has(r.i) or Vector2(r.x - g.x, r.z - g.z).length() > 6.5: continue
		tremble = 2.0; Snd.play("sfx_ground_split", 3); Game.shake(1.0); Game.fx.slam(r.p, 6.0); quake(r.i); return true
	return false
## the ground opens before his eyes: at his feet, from high above, and down in the cleft
func quake_film(k: int, p: Vector3) -> void:
	busy = true; tremble = 9.0; Snd.play("scene_quake", 4); var r: Dictionary = rifts[k]; Kit.wreck(); var h: Player = Game.hero; var u: Vector3 = r.p - p; u.y = 0; u = u.normalized(); h.face = atan2(u.x, u.z); h.lastface = h.face; var s := u.cross(Vector3.UP); var y0: float = r.p.y
	for w in Game.wild: if is_instance_valid(w) and not w.on and w.global_position.distance_to(p) < 60.0: w.scare(r.p)
	var step := func(v: float) -> void:
		opening = k; carve(k, v); World.redraw(); nearest_rift(Game.hero.global_position); Film.kick(1.7); Game.rumble(.8, .3); for z in 7: Game.fx.dust(spot(k, randf_range(-26, 14), randf_range(-6, 6)), 7); Game.fx.chips(spot(k, randf_range(-22, 12), randf_range(-4, 4)) + Vector3(0, 1.5, 0), 4, Color(.42, .33, .26))
	var M := [[.3, func(): Film.title("Earthquake", World.region(r.p))], [2.5, func(): open_[k] = {}, true]]; var S := [.10, .22, .36, .50, .64, .78, .90]
	for z in S.size(): M.append([2.6 + z * .40, step.bind(S[z])])
	M.append([5.5, func(): quake_done(k), true])
	Film.roll(10.0, func(t: float) -> Array:
		if t < 2.4: Film.kick(maxf(Film.now.jolt if is_instance_valid(Film.now) else 0.0, .25 + t * .45)); return [Film.over_land(p + u * 3.1 + s * 1.5 + Vector3(0, .45, 0), .45), p + Vector3(0, 1.15, 0), 52.0]
		if t < 5.6: var w := (t - 2.4) / 3.2; var q := spot(k, -58.0 + 16.0 * w, 22.0 - 10.0 * w); q.y = y0 + 34.0 - 9.0 * w; return [q, Vector3(r.x, y0 - 3.0, r.z), 50.0]
		if t < 8.0: var w := smoothstep(5.6, 8.0, t); var q := spot(k, -24.0 + 12.0 * w, 1.2); q.y += 2.4; var g := spot(k, 15.0, 0.0); g.y = r.lf + 2.2; return [q, g, 56.0]
		var w2 := smoothstep(8.0, 10.0, t); return [Film.over_land(p - u * (5.0 + 1.5 * w2) + s * 1.7 + Vector3(0, 3.4 + 4.6 * w2, 0), 1.2), r.p.lerp(p, .25) + Vector3(0, -1.0, 0), 50.0], M, func(): busy = false; tremble = minf(tremble, 1.0); Game.hud.toast("The ground has opened. Something glitters down there.", 6); Game.hud.goal(); Game.keep())
func quake_done(k: int) -> void:
	if opening != k: Snd.play("sfx_ground_split", 2)
	open_[k] = {}; carve(k, 1.0); Game.put("rift_%d" % k); opening = -1; settle_(k); World.redraw(); Film.kick(2.0); if not Game.flags.has("track"): Game.put("track", "s_rift%d" % k)
	for z in 16: Game.fx.dust(spot(k, randf_range(-28, 16), randf_range(-6, 6)), 7)
## it comes down out of the cloud; it eats its way; it finds the houses
func wind_film() -> void:
	var h: Player = Game.hero; var p := h.global_position; var d: Vector3 = tw.p - p; d.y = 0; d = d.normalized(); h.face = atan2(d.x, d.z); h.lastface = h.face; var s := d.cross(Vector3.UP); Snd.play("scene_twister", 4); var home: Dictionary = houses[tw.aim] if tw.aim >= 0 else {}
	Film.roll(8.2 if home else 6.4, func(t: float) -> Array:
		var c: Vector3 = tw.p if tw else p + d * 80.0; Film.kick(.35 + .35 * smoothstep(1.0, 5.0, t))
		if t < 2.6: return [Film.over_land(p - d * 5.2 + s * 1.6 + Vector3(0, .9 + t * .5, 0), .7), c.lerp(p, clampf(1.0 - 90.0 / maxf(c.distance_to(p), 90.0), 0.0, .8)) + Vector3(0, 13.0, 0), 58.0]
		if t < 5.4: var g := (t - 2.6) * .22; return [Film.over_land(c + (s * cos(g) - d * sin(g)) * 33.0 + Vector3(0, 2.4, 0), 2.0), c + Vector3(0, 13.0, 0), 62.0]
		if home: var fr := front(tw.aim if tw else 0, 19.0 - (t - 5.4), 6.0) + Vector3(0, 3.4, 0); return [Film.over_land(fr, 2.2), home.p + Vector3(0, 5.5, 0), 58.0]
		return [Film.over_land(p - d * 5.0 - s * 1.5 + Vector3(0, 2.0, 0), .9), c.lerp(p, .3) + Vector3(0, 9.0, 0), 50.0],
		[[.5, func(): Film.title((tw.nm.replace("Whirlwind", "Waterspout") if tw.was else tw.nm) if tw else "A Whirlwind", "It is after %s" % VILLAGE[home.pre] if home else "Stay out of its reach")]], func(): Game.hud.toast("Stay out of its reach!%s" % (" The Song of Quiet Skies can still it." if F("song_winds") else ""), 5))
func wreck_film(q: Dictionary) -> void:
	var c: Vector3 = q.p; var e: Vector3 = Film.clear_way(c, 19.0, 4.5, (front(q.i, 10.0) - c).normalized()); var s := e.cross(Vector3.UP)
	Film.roll(3.2, func(t: float) -> Array: Film.kick(maxf(.9 - t * .2, .2)); return [Film.over_land(c + (e * cos(t * .16) + s * sin(t * .16)) * 19.0 + Vector3(0, 4.5, 0), 2.0), c + Vector3(0, 4.5 + t * .8, 0), 54.0])
## the quiet afterwards
func after_film(i: int) -> void:
	var c: Vector3 = houses[i].p; var ew = Film.clear_way(c, 17.0, 4.0, (front(i, 10.0) - c).normalized()); var a0 := atan2(ew.x, ew.z) - .35; Snd.play("amb_wind_1", -8)
	Film.roll(5.4, func(t: float) -> Array: var a := a0 + t * .13; return [Film.over_land(c + Vector3(sin(a), 0, cos(a)) * (15.0 + t * 1.1) + Vector3(0, 2.2 + t * 1.5, 0), 1.6), c + Vector3(0, 1.6, 0), 48.0], [[.5, func(): Film.title("It has passed", "%s will need every hand to build again" % VILLAGE[houses[i].pre])]])
func shaking(dt: float, p: Vector3) -> void:
	var k := clampf(minf(tremble, 7.5 - tremble) * .6, 0, 1); Game.shake(.20 * k); Game.rumble(.35 * k, .1); if Game.inside: return
	if randf() < dt * 14: var v := World.on(p.x + randf_range(-14, 14), p.z + randf_range(-14, 14)); Game.fx.dust(v, 3); Game.stir(v, 1.6)
	if randf() < dt * 5: for o in Game.things: if is_instance_valid(o) and not o.freeze and o.global_position.distance_to(p) < 30: o.sleeping = false; o.linear_velocity += Vector3(randf_range(-1, 1), randf_range(1.5, 3.2), randf_range(-1, 1))
	if randf() < dt * 4: var T: Array = Game.main.flora.trees(p, 18.0); if T: var q: Array = T[randi() % T.size()]; Game.fx.leaves(q[0] + Vector3(0, 4.5 * q[3], 0), 8, q[4], 1.6)
func spot(k: int, u: float, v: float) -> Vector3: var r: Dictionary = rifts[k]; var a: float = r.a; return World.on(r.x + sin(a) * u + cos(a) * v, r.z + cos(a) * u - sin(a) * v)
func ss(a: float, b: float, x: float) -> float: return smoothstep(a, b, x) if a < b else 1.0 - smoothstep(b, a, x)
## how the land looks once it has opened: a way down, a cleft with steep walls, and at its head a cliff with a door in it. e: how far it has got
func carve(k: int, e: float) -> void:
	var r: Dictionary = rifts[k]; var i0 := int((r.x - 48.0 + 3072.0) / 2.0); var j0 := int((r.z - 48.0 + 3072.0) / 2.0); const W := 49
	if not r.has("old"):
		var o := PackedInt32Array(); o.resize(W * W); for j in W: for i in W: o[j * W + i] = World.hb.decode_u16(((j0 + j) * 3072 + i0 + i) * 2)
		r["old"] = o; var g := PackedInt32Array(); g.resize(W * W); var a: float = r.a; var su := sin(a); var cu := cos(a); var H := func(u: float, v: float) -> float: return World.h(r.x + su * u + cu * v, r.z + cu * u - su * v)
		var hs: float = H.call(-33.0, 0.0); var lf: float = minf(H.call(5.0, 0.0), H.call(15.0, 0.0)) - 5.8; r["lf"] = lf
		for j in W:
			for i in W:
				var x := (i0 + i) * 2.0 - 3072.0 - float(r.x); var z := (j0 + j) * 2.0 - 3072.0 - float(r.z); var u := x * su + z * cu; var v := x * cu - z * su; var h0 := o[j * W + i] * 0.009765774013885 - 120.0; var h := h0
				var c := (2.4 * sin(u * .19 + k) + 1.2 * sin(u * .43 + k * 2.0)) * ss(12.0, 3.0, u); var w := lerpf(2.0, 4.4, ss(-34.0, -4.0, u)); var m := ss(w + 2.0, w - .4, absf(v - c)) * ss(-37.0, -31.0, u) * (1.0 if u < 16.4 else 0.0); var fl := lerpf(hs, lf, ss(-33.0, 5.0, u))
				h += 1.7 * ss(w + 1.5, w + 4.5, v - c) * ss(36.0, 14.0, v) * ss(-36.0, -16.0, u) * ss(34.0, 12.0, u)
				if u > 14.8: h += 5.4 * ss(1.0, .15, Vector2((u - 24.0) / 15.0, v / 16.0).length())
				h = lerpf(h, minf(h, fl), m); g[j * W + i] = int(clampf(round((h + 120.0) / 0.009765774013885), 0, 65535))
		r["new"] = g
	for j in W: for i in W: var a := ((j0 + j) * 3072 + i0 + i) * 2; var v := int(lerpf(r.old[j * W + i], r.new[j * W + i], e)); World.hb0.encode_u16(a, clampi(v - World.hb.decode_u16(a) + World.hb0.decode_u16(a), 0, 65535)); World.hb.encode_u16(a, v)
	World.widen(i0, j0, W); if not open_.has(k): open_[k] = {}
## makes it solid, plants what still can stand, hangs the door
func settle_(k: int) -> void:
	var r: Dictionary = rifts[k]; r.p = World.on(r.x, r.z); Game.main.terrain.forget(Vector2(r.x, r.z), 50.0); Game.main.flora.reland(Vector2(r.x, r.z), 48.0); Game.main.terrain.firm(Game.hero.global_position, true); Kit.wreck(); var h: Player = Game.hero; if not Game.inside and h.global_position.distance_to(r.p) < 60: h.global_position.y = maxf(h.global_position.y, World.h(h.global_position.x, h.global_position.z) + .1); h.reset_physics_interpolation()
	if doors.has(k): return
	var n := box(); var a: float = r.a; var o := spot(k, 15.0, 0); o.y = r.lf; var m := Kit.node("riftdoor", o, a + PI, 1.05); n.add_child(m); solid(m, "riftdoor"); for i in 4: var z := Kit.relic("medal", "medal", true); z.position = Vector3(-.84 + i * .56, 3.16, .90); z.scale = Vector3.ONE * .27; z.rotation.z = i * 1.7; z.material_override.set_shader_parameter("hue", Game.hud.NC[i]); z.material_override.set_shader_parameter("lit", .5); m.add_child(z)
	for q in [[9.0, 9.0, 1.0], [-6.0, -9.5, .8], [22.0, -10.0, 1.15]]: var b := Kit.node("basalt", spot(k, q[0], q[1]) - Vector3(0, .4, 0), q[0], q[2]); n.add_child(b); solid(b, "basalt")
	for i in 7: var c := spot(k, -22.0 + i * 5.4, (3.1 if i % 2 else -3.3)); var b := Kit.relic("crys", "crys", true); b.transform = Transform3D(Basis(Vector3.UP, i * 1.7).scaled(Vector3.ONE * (.7 + .13 * (i % 5))), c - Vector3(0, .1, 0)); b.material_override.set_shader_parameter("hue", [Color(.45, .95, .88), Color(.38, .66, 1.0), Color(.74, .62, 1.0)][i % 3]); b.material_override.set_shader_parameter("lit", .35); n.add_child(b)
	var l := OmniLight3D.new(); l.position = o + Vector3(-sin(a) * 2.2, 1.6, -cos(a) * 2.2); l.light_color = Color(.5, 1, .9); l.light_energy = 2.2; l.omni_range = 9.0; n.add_child(l)
	var d := {"id": "rift%d" % (k % 3), "key": "rift%d" % k, "p": Vector3(o.x - sin(a) * 1.5, r.lf, o.z - cos(a) * 1.5), "face": a + PI, "n": "A Hall of the First Singers", "label": "Enter the cave"}; Game.main.places.doors.append(d); doors[k] = [n, d]
func solid(m: Node3D, k: String) -> void: var b := StaticBody3D.new(); b.collision_layer = 8; b.collision_mask = 0; var c := CollisionShape3D.new(); c.shape = Kit.tri(k); b.add_child(c); m.add_child(b)
func close(k: int) -> void:
	carve(k, 0.0); open_.erase(k); var r: Dictionary = rifts[k]; r.p = World.on(r.x, r.z); Game.main.terrain.forget(Vector2(r.x, r.z), 50.0); Game.main.flora.reland(Vector2(r.x, r.z), 48.0, true); Game.main.terrain.firm(Game.hero.global_position, true)
	if doors.has(k): doors[k][0].queue_free(); Game.main.places.doors.erase(doors[k][1]); doors.erase(k)
# ---------------------------------------------------------------- the halls below
func dress(node: Node3D, d: Dictionary, q: Dictionary) -> void:
	for z in q.get("medals", []): # the four notes, set into the wall by those who sang here first
		var m := Kit.relic("medal", "medal", true); m.position = Vector3(z[0], z[1], z[2]); m.scale = Vector3.ONE * (z[3] / .95); m.rotation.z = z[4] * 1.7; m.material_override.set_shader_parameter("hue", Game.hud.NC[int(z[4])]); m.material_override.set_shader_parameter("lit", .55); node.add_child(m)
	if q.has("pool"): var z: Array = q.pool; var pm := PlaneMesh.new(); pm.size = Vector2(z[3], z[4]) * 2.0; var o := MeshInstance3D.new(); o.mesh = pm; o.material_override = Kit.sm("pool"); o.material_override.set_shader_parameter("hue", Color(z[5], z[6], z[7])); o.position = Vector3(z[0], z[1], z[2]); node.add_child(o)
	for z in q.get("crystals", []):
		var m := Kit.relic("crys", "crys", true); m.transform = Transform3D(Basis(Vector3.UP, z[3]).scaled(Vector3.ONE * z[4]), Vector3(z[0], z[1], z[2])); m.material_override.set_shader_parameter("hue", Color(z[5], z[6], z[7])); m.material_override.set_shader_parameter("lit", .40); node.add_child(m)
		var sb := StaticBody3D.new(); sb.collision_layer = 8; sb.collision_mask = 0; var sc := CollisionShape3D.new(); var sh := CylinderShape3D.new(); sh.radius = .55 * z[4]; sh.height = 1.0; sc.shape = sh; sc.position = Vector3(z[0], .5, z[2]); sb.add_child(sc); node.add_child(sb)
	var k := int(d.key.substr(4)); var b := Body.make("teodor", 2.5); b.nm = "The First Singer"; node.add_child(b); b.position = Vector3(q.singer[0], q.singer[1], q.singer[2]); b.rotation.y = -PI / 2 - .35; b.play("idle"); b.ap.speed_scale = 0.0; for z in b.mats: z.set_shader_parameter("dye", Vector3(.74, .82, .84)); z.set_shader_parameter("grey", 1.0)
	b.grey = 1.0; b.glow = Color(.10, .42, .40) if not F("rs_%d" % k) else Color(.25, .9, .8); statue = b
	if F("rs_%d" % k): return
	var s := Kit.node("scroll", Vector3(q.scroll[0], q.scroll[1], q.scroll[2]), PI, 1.2); node.add_child(s); scr = s; Game.main.life.quest["in_scroll"] = {"p": node.position + Vector3(q.scroll[0], 0, q.scroll[2]), "r": 1.9, "label": "Read the scroll", "f": read.bind(k), "up": 1.9}
var statue: Body; var scr: Node3D
func read(k: int) -> void:
	Game.main.life.quest.erase("in_scroll"); Game.put("rs_%d" % k); var n := Game.num("scrolls") + 1; Game.put("scrolls", n); Snd.play("sfx_echo", 0, .7); if is_instance_valid(scr): Game.fx.sparks(scr.global_position, 20, Color(.5, 1, .9), 1.3); scr.queue_free()
	if is_instance_valid(statue): create_tween().tween_property(statue, "glow", Color(.35, 1.2, 1.05), 1.2); Game.fx.motes(statue.global_position + Vector3(0, 1.4, 0), 26, Color(.5, 1, .9), 1.4)
	await Game.story.say([SCROLL[mini(n, 10) - 1]]); if Game.flags.get("track", "") == "s_rift%d" % k: Game.flags.erase("track")
	Game.hud.found("Scroll %d of 10" % n, "You can read it again in your journal.", "relics"); if TEACH.has(n): await get_tree().create_timer(2.4, false).timeout; Game.story.song(TEACH[n])
	Game.main.wilds.jewels(Game.hero.global_position + Vector3(0, 1.2, 0), 10); Game.hud.goal(); Game.keep()
# ---------------------------------------------------------------- three songs of theirs
func sung(k: String) -> void:
	var p = Game.hero.global_position
	match k:
		"winds": if not calm(): Game.sky.storm_to = 0.0; Game.sky.wt = 500.0; Game.hud.toast("God clears the sky, and it is quiet.")
		"timber":
			Game.main.lumber.sharp = 120.0; Game.hud.toast("God gives strength to your arms: for a while every blow of the axe counts twice.", 6)
		"deep": if busy or not tw.is_empty(): return
	if k == "deep": quake()
# ---------------------------------------------------------------- for the signs, the compass, the journal and the map
func tracked(id: String) -> Array:
	if id.begins_with("s_rift"): var k := int(id.substr(6)); return [] if not open_.has(k) or F("rs_%d" % k) else ["Go down into the opened ground and look for the scroll", spot(k, 12.0, 0), 3.0]
	var i := first(); if id != "s_hilde" or i < 0: return []
	var f: Vector3 = folks.s_hilde.global_position if folks.has("s_hilde") and not folks.s_hilde.hid else houses[i].p; if not F("hmet") or Game.num("wood") >= NEED: return ["Bring the wood to Hilde the Carpenter" if F("hmet") else "Talk to Hilde the Carpenter at the ruined home", f, 2.5]
	var b := Vector3.INF; for k in logn: if b == Vector3.INF or logn[k].global_position.distance_to(Game.hero.global_position) < b.distance_to(Game.hero.global_position): b = logn[k].global_position
	if b == Vector3.INF: for q in Game.main.flora.trees(houses[i].p, 170.0): if str(q[1]).rstrip("0123456789") in Lumber.KINDS and q[3] > .7 and (b == Vector3.INF or q[0].distance_to(houses[i].p) < b.distance_to(houses[i].p)): b = q[0]
	return ["Gather wood for the %s (%d of %d)%s" % ["frame" if int(ruins()[str(i)]) == 0 else "walls", Game.num("wood"), NEED, "" if logn else ": fell a tree with the axe"], b if b != Vector3.INF else f, 1.9]
func journal(id: String) -> Array:
	var o := []; if first() >= 0: o.append(["s_hilde", "Rebuild " + VILLAGE[houses[first()].pre], (tracked("s_hilde") + ["Bring wood to Hilde"])[0], id == "s_hilde"])
	for k in open_: if not F("rs_%d" % k): o.append(["s_rift%d" % k, "The opened ground", "Find the scroll in the cave in " + World.region(rifts[k].p), id == "s_rift%d" % k])
	return o
func marks() -> Array:
	var o := []; var p = Game.hero.global_position; if tw: o.append([tw.p, "storm"])
	for k in logn: if logn[k].global_position.distance_to(p) < 120: o.append([logn[k].global_position, "item"])
	if first() >= 0 and houses[first()].p.distance_to(p) < 400: o.append([houses[first()].p, "ask"])
	for k in open_: if not F("rs_%d" % k) and rifts[k].p.distance_to(p) < 260: o.append([rifts[k].p, "find"])
	return o

class_name Tide extends Node3D
## The Tidelance, the gift of the Moralith: a lance of horn and driftwood with living water in its heart. God's sea is in it, no magic.
## Each blow hurls a lance of water (cast). Held and let go, the whole sea rises with him: a great serpent of water in the shape of the giver winds up about him, rushes at the foe and breaks over it (surge).
## The water comes again of itself, sooner where there is water near or rain falls.
const MOST := 5.0; const REST := 15.0; const SPEED := 50.0
var h: Player; var water := MOST; var great := 1.0; var bolts := []; var wyrms := []; var near_ := 0.0; var look := 0.0; var empty := 0.0; static var bm: Mesh; var tided := -1
func _init(p: Player) -> void: h = p; top_level = true; physics_interpolation_mode = Node.PHYSICS_INTERPOLATION_MODE_OFF
func has() -> bool: return Game.flag("arm_tide")
## whom the water is meant for: the dragon before all, else who stands nearest before him
func pick(far := 34.0) -> Node3D:
	var b: Brother = Game.main.brother; if b.u and b.alive() and b.st != "perch" and b.aim().distance_to(h.global_position) < 85.0: return b
	var o: Node3D = null; var best := 1e9; var cy: float = Game.cam.yaw + PI
	for f in Game.foes:
		if not is_instance_valid(f) or not f.alive() or f is Brother: continue
		var d: Vector3 = h.heart_of(f) - h.global_position - Vector3(0, 1, 0); var l := d.length(); if l > far: continue
		var a := minf(absf(angle_difference(h.face, atan2(d.x, d.z))), absf(angle_difference(cy, atan2(d.x, d.z)))); if a > 1.25 and l > 5.0: continue
		var s := l + a * 9.0; if s < best: best = s; o = f
	return o
func heart() -> Vector3: var b := h.body.blade(); return b[1] if b.size() == 2 else h.global_position + Vector3(0, 1.35, 0) + Vector3(sin(h.face), 0, cos(h.face)) * .7
## one lance of water
func cast(spread := 0.0) -> void:
	if water < 1.0: empty = 1.0; Snd.play("sfx_splash", -14, 1.6); Game.fx.splash(heart(), .2); return
	water -= 1.0; var p := heart(); var f := pick(); var v := Vector3(sin(h.face), .03, cos(h.face)); if h.mount or h.boat: v = -Game.cam.global_basis.z
	if f: v = (h.heart_of(f) - p).normalized()
	if spread != 0.0: v = v.rotated(Vector3.UP, spread)
	if bm == null: var c := SphereMesh.new(); c.radius = .5; c.height = 1.0; c.radial_segments = 12; c.rings = 10; bm = c
	var m := MeshInstance3D.new(); m.mesh = bm; var mt := Kit.sm("wyrm"); mt.set_shader_parameter("bolt", 1.0); m.material_override = mt; m.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF; add_child(m); m.top_level = true; bolts.append({"p": p, "v": v * SPEED, "t": 0.0, "m": m, "f": f}); turn(bolts[-1])
	Snd.play("sfx_tide_cast", 1, randf_range(.92, 1.1)); Game.fx.ring(p, .8); Game.rumble(.25, .08)
	for i in 9: Game.fx.put(1, p, v * randf_range(3.0, 10.0) + Game.fx.rv(2.2), randf_range(.05, .12), .02, randf_range(.25, .6), Color(.80, .97, 1, .95), 9)
func turn(b: Dictionary) -> void: var z: Vector3 = b.v.normalized(); var x := Vector3.UP.cross(z).normalized() if absf(z.y) < .98 else Vector3.RIGHT; var g := minf(1.0, b.t * 9.0 + .25); b.m.global_transform = Transform3D(Basis(x * .26 * g, z.cross(x) * .26 * g, z * 2.3 * g), b.p)
func fly(dt: float) -> void:
	for b in bolts.duplicate():
		b.t += dt; var f = b.f
		if f != null and is_instance_valid(f) and f.alive(): b.v = b.v.lerp((h.heart_of(f) - b.p).normalized() * SPEED, minf(1.0, dt * 8.0))
		else: b.v.y -= 7.0 * dt
		var a: Vector3 = b.p; var q: Vector3 = a + b.v * dt; var hit_ := false
		for e in Game.foes + Game.wild.filter(func(w): return not w.on):
			if not is_instance_valid(e) or not e.alive(): continue
			var c := h.heart_of(e); var n := Geometry3D.get_closest_point_to_segment(c, a, q)
			if e is Brother:
				if e.u == null: continue
				var c2: Vector3 = e.heart(n); if n.distance_to(c) < 2.6 or n.distance_to(c2) < 2.4 or n.distance_to(e.u.at("chest")) < 3.2: hit_ = true; q = n; e.water(n, false)
			elif n.distance_to(c) < e.rad + .75: hit_ = true; q = n; e.hurt(1.9 * Game.power() * (2.0 if h.boost > 0.0 else 1.0), h.global_position, false)
			if hit_: break
		if not hit_: var r := get_world_3d().direct_space_state.intersect_ray(PhysicsRayQueryParameters3D.create(a, q, 1 | 2)); if r: hit_ = true; q = r.position
		b.p = q; var sea := Game.sea_at(q); if q.y < sea: hit_ = true; b.p.y = sea
		turn(b); if randf() < dt * 70.0: Game.fx.put(1, a.lerp(q, randf()) + Game.fx.rv(.1), b.v * .12 + Game.fx.rv(1.2), randf_range(.04, .10), .02, randf_range(.25, .6), Color(.82, .97, 1, .9), 9)
		if randf() < dt * 30.0: Game.fx.put(0, a, b.v * .04, .18, .7, .4, Color(.85, .97, 1, .22), 0, 0, 1.0)
		if hit_ or b.t > 1.9: bolts.erase(b); b.m.queue_free(); burst(b.p, 1.0)
## water breaks on something
func burst(p: Vector3, s: float) -> void:
	Game.fx.splash(p, 1.5 * s); Snd.at("sfx_splash", p, -2 + 4.0 * (s - 1.0), randf_range(.8, 1.0) / (.6 + .4 * s)); for i in int(18 * s): var d := Vector3(randf() - .5, randf() * .8, randf() - .5).normalized(); Game.fx.put(1, p, d * randf_range(3.0, 9.0) * sqrt(s), randf_range(.06, .16), .03, randf_range(.4, .9), Color(.82, .97, 1, .95), 11)
	quench(p, 3.6 * s)
## whatever burns there goes out
func quench(p: Vector3, r: float) -> void:
	var b: Brother = Game.main.brother; for f in b.fires.duplicate(): if f[0].distance_to(p) < r: b.fires.erase(f); steam(f[0], .6)
	var w = Game.main.wrath.fire if "fire" in Game.main.wrath else null; if r > 8.0 and is_instance_valid(w) and not w.out and w.global_position.distance_to(p) < 60.0: w.rain()
static func steam(p: Vector3, s: float) -> void: for i in int(12 * s) + 2: Game.fx.put(0, p + Game.fx.rv(.5 * s), Vector3(randf_range(-1.6, 1.6), randf_range(2.0, 6.0), randf_range(-1.6, 1.6)) * sqrt(s), .6 * s, 3.0 * s, randf_range(.9, 1.8), Color(.95, .98, 1, .42), -1.0, randf_range(-.4, .4), 1.2)
# ---------------------------------------------------------------- the whole sea rises
func surge(way: Vector3) -> void:
	if great < 1.0: # not yet: then three lances at once
		for s in [0.0, -.14, .14]: cast(s)
		return
	great = 0.0; var o := h.global_position; var f := pick(46.0); var t: Vector3 = h.heart_of(f) if f else o + Vector3(way.x, 0, way.z).normalized() * 24.0 + Vector3(0, 1.4, 0); var d := t - o; d.y = 0.0; var far := maxf(d.length(), .1); var z := d / far; var x := Vector3(z.z, 0, -z.x); var base := o + Vector3(0, -9.0, 0)
	var L := PackedVector3Array([base - x * 2.9, base - x * 2.9 + Vector3(0, 5.0, 0), o - x * 2.9 + Vector3(0, .4, 0), o - z * 2.9 + Vector3(0, 2.0, 0), o + x * 3.1 + Vector3(0, 3.3, 0), o + z * 3.6 - x * .4 + Vector3(0, 4.2, 0)]); var from := L[5]
	for k in [.3, .6]: L.append(from.lerp(t, k) + x * sin(k * 9.0) * minf(2.6, far * .10) + Vector3(0, minf(3.0, far * .10) * sin(k * PI), 0))
	L.append(t); var on := (t - from).normalized(); on.y = maxf(on.y, .1); L.append(t + on * 9.0 + Vector3(0, 2.5, 0)); L.append(t + on * 22.0 + Vector3(0, -2.0, 0)); L.append(t + on * 40.0 + Vector3(0, -14.0, 0))
	var u := Serpent.new(); u.size = 6.2; add_child(u); u.lay_out(L, 1.0); u.speed = 24.0; u.speed_to = 40.0; u.wave_to = .8; u.sail_to = 1.1; u.jaw_to = .9; u.eyes = 2.0
	for i in 3: var m := Kit.sm("wyrm"); m.set_shader_parameter("nrm", load("res://tex/serpent_%sn.webp" % "frh"[i])); m.set_shader_parameter("head", float(i == 2)); u.mi.set_surface_override_material(i, m)
	u.mi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF; wyrms.append({"u": u, "t": 0.0, "f": f, "to": t, "hit": false, "melt": 0.0}); Game.fx.splash(o, 2.6); Game.fx.ring(o + Vector3(0, .1, 0), 5.0); Game.shake(.5); Game.rumble(.9, .5)
func rush(dt: float) -> void:
	for w in wyrms.duplicate():
		var u: Serpent = w.u; w.t += dt; u.speed = move_toward(u.speed, 40.0, dt * 40.0); u.pose(dt); var n: Vector3 = u.head_at(); 
		if not w.hit and w.f != null and is_instance_valid(w.f) and w.f.alive(): follow(u, w.to, h.heart_of(w.f)); w.to = h.heart_of(w.f)
		for i in 3: var s := u.pts[randi() % (u.M / 2)]; if s.y > World.h(s.x, s.z) and randf() < dt * 60.0: Game.fx.put(1, s + Game.fx.rv(.7), Game.fx.rv(2.0) + Vector3(0, -1.0, 0), randf_range(.08, .2), .03, randf_range(.4, .9), Color(.82, .97, 1, .95), 10)
		if randf() < dt * 40.0: Game.fx.put(0, n + Game.fx.rv(.8), Vector3.ZERO, .5, 1.9, .7, Color(.88, .98, 1, .30), 0, 0, .8)
		if not w.hit and (n.distance_to(w.to) < 4.2 or w.t > 3.4): w.hit = true; wreck(w.to if n.distance_to(w.to) < 14.0 else n, w.f)
		if w.hit: w.melt = minf(1.0, w.melt + dt / 1.1); for i in 3: u.mi.get_surface_override_material(i).set_shader_parameter("melt", w.melt)
		if w.melt >= 1.0: wyrms.erase(w); u.queue_free()
## he whom it is meant for moves on: what is left of its way bends after him
func follow(u: Serpent, was: Vector3, now: Vector3) -> void:
	var i0 := int(u.end / Serpent.SP_) + 1; var n := u.path.size(); var it := i0; var bd := 1e9
	for i in range(i0, n): var e := u.path[i].distance_squared_to(was); if e < bd: bd = e; it = i
	var q := now - was; for i in range(i0, n): u.path[i] += q * smoothstep(0.0, 1.0, float(i - i0 + 1) / maxf(1.0, it - i0 + 1))
func wreck(p: Vector3, f) -> void: # it breaks over him
	for k in 3: burst(p + Game.fx.rv(1.6), 1.9)
	quench(p, 16.0); Game.fx.ring(Vector3(p.x, maxf(World.h(p.x, p.z), Game.sea_at(p)) + .15, p.z), 11.0); Game.shake(1.0); Game.rumble(1.0, .5); Game.stop(.08); Game.slow(.45, .25)
	for i in 46: var a := randf() * TAU; var o := Vector3(cos(a), 0, sin(a)); Game.fx.put(0, p + o * randf_range(.5, 2.5), o * randf_range(4.0, 12.0) + Vector3(0, randf_range(1.0, 8.0), 0), 1.0, randf_range(3.0, 6.0), randf_range(.9, 1.8), Color(.92, .98, 1, .45), 3.0, 0, 1.1)
	if f is Brother and is_instance_valid(f) and f.u and minf(f.heart(p).distance_to(p), f.aim().distance_to(p)) < 9.0: f.water(p, true)
	for e in Game.foes + Game.wild.filter(func(w): return not w.on): if is_instance_valid(e) and e.alive() and not e is Brother and h.heart_of(e).distance_to(p) < 6.5 + e.rad: e.hurt(8.0 * Game.power(), h.global_position, true)
func _physics_process(dt: float) -> void:
	if not has(): return
	look -= dt; if look < 0.0: look = .5; var p := h.global_position; var wet := p.y < Game.sea_at(p) + 1.2 or h.boat != null or World.water(p.x, p.z) > 0.0 and absf(p.y - World.water(p.x, p.z)) < 2.0; near_ = 1.0 if wet else .5 if Game.sky.storm > .5 and not Game.inside else 0.0
	var was := water; water = minf(MOST, water + dt * (.50 + .75 * near_)); empty = maxf(0.0, empty - dt * 2.0); if floorf(was) < floorf(water) and h.arm == "tide" and h.fightt > 0.0: Snd.play("sfx_bubbles" if ResourceLoader.exists("res://audio/sfx/sfx_bubbles.mp3") else "sfx_splash", -20, 1.9)
	if great < 1.0: great = minf(1.0, great + dt / REST * (1.0 + near_)); if great >= 1.0 and h.arm == "tide": Snd.play("spc_ready", -4, .7); Game.hud.toast("The sea is ready to rise again.", 1.6)
	if h.arm == "tide" and h.st == "attack" and h.sw != 20 and tided != h.swings and h.swt > float(Player.COMBO[h.sw][3]): tided = h.swings; cast()
	fly(dt); rush(dt)

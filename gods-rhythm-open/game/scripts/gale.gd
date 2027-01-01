class_name Gale extends Node3D
## Caught by the whirlwind. He catches hold of a tree, or plants his staff, and hangs on while it drags at him; or it has him, and then God knows where he comes down.
static var now: Gale
var X; var h: Player; var skip := false; var grip := -1.0; var tap := 0.0; var t := 0.0; var post: Node3D
const V := Vector3.UP
static func ready_() -> bool: return not is_instance_valid(now) and not is_instance_valid(Film.now) and Game.mode == "play" and not Game.inside and not Game.story.busy and not Game.hero.lock and not Game.hero.gone and not Game.hud.menu and not is_instance_valid(Gate.now)
static func make(x) -> Gale: var g := Gale.new(); g.X = x; g.h = Game.hero; now = g; Game.main.add_child(g); return g
## what there is to hold on to: the nearest trunk, or nothing
static func trunk(p: Vector3) -> Array:
	var b := []; var bd := 9.0; for q in Game.main.flora.trees(p, 9.0): var d: float = Vector2(q[0].x - p.x, q[0].z - p.z).length(); if q[1] != "bush" and d < bd and absf(q[0].y - p.y) < 2.5: bd = d; b = q
	return b
func begin() -> void:
	Game.story.busy = true; Game.story.skip = false; if h.carry: Game.drop(h)
	h.lock = true; h.warp = true; h.velocity = Vector3.ZERO; h.blow = Vector3.ZERO; h.gale = Vector3.ZERO; h.physics_interpolation_mode = Node.PHYSICS_INTERPOLATION_MODE_OFF; Game.hud.film_to = 1.0; Film.freeze(20.0)
func _process(dt: float) -> void:
	t += dt; h.lock = true; h.inv = maxf(h.inv, 1.0); var hit = Game.story.skip; Game.story.skip = false
	for k in ["use", "jump", "attack", "roll"]: if Keys.hit(k): Keys.eat(k); hit = true
	if hit: tap = 1.0; if grip >= 0.0: grip = minf(1.0, grip + .085); Game.rumble(.25, .05)
	tap = maxf(0.0, tap - dt * 5.0); Game.hud.grip = grip; Game.hud.gript = tap
func run(s: float, f: Callable) -> void:
	var u := 0.0; while u < s: await get_tree().process_frame; var dt := get_process_delta_time(); u += dt; f.call(minf(1.0, u / s), dt)
func eye(a: Vector3, b: Vector3, fov: float, j := 0.0) -> void:
	a = Film.over_land(a, .35) + Vector3(sin(t * 47.0), sin(t * 53.0), sin(t * 41.0)) * .03 * j; Game.cam.shot = [a, b, 99.0, fov]; Game.cam.position = a; Game.cam.look_at(b); Game.cam.fov = fov
func free_(stay := false) -> void:
	set_process(false) # or it would hold him fast once more, after letting go
	h.poser.cling = 0.0; h.poser.slip = 0.0; h.body.model.quaternion = Quaternion.IDENTITY; h.body.model.position = Vector3.ZERO; h.warp = false; h.physics_interpolation_mode = Node.PHYSICS_INTERPOLATION_MODE_INHERIT; h.velocity = Vector3.ZERO; h.lastface = h.face; h.reset_physics_interpolation(); h.cape.fresh = true; Game.hud.grip = -1.0; Game.hud.film_to = 0.0; Game.hud.unreel(); Film.freeze(.02); now = null; Game.story.busy = false; if not stay: Game.cam.shot = []; h.lock = false; h.inv = 1.5
	if post: var q := post; post = null; get_tree().create_timer(.2, false).timeout.connect(q.queue_free)
	queue_free()
# ---------------------------------------------------------------- he holds on
func hold_on() -> void:
	begin(); var T := trunk(h.global_position); var w: Dictionary = X.tw; var p0 := h.global_position; var e: float = w.e; var to0: Vector3 = w.p - p0; to0.y = 0; var d0 := clampf(to0.length(), 15.0, 34.0); to0 = to0.normalized()
	var A: Vector3; var r := .17
	if T: A = T[0]; A.y = World.h(A.x, A.z); r = .30 * T[3]
	else: # nothing near: his staff into the earth, as deep as it goes
		A = World.on(p0.x - to0.x * 1.3, p0.z - to0.z * 1.3, 0); var s: Node = (load("res://things/arms.glb") as PackedScene).instantiate(); var q: MeshInstance3D = s.find_child("staff", true, false); post = MeshInstance3D.new(); post.mesh = q.mesh; s.free(); add_child(post); var b: AABB = post.mesh.get_aabb(); var k := 2.25 / b.size.y; post.scale = Vector3.ONE * k; post.global_position = A - Vector3(b.get_center().x, b.position.y + b.size.y * .22, b.get_center().z) * k; r = .03
	w.puppet = true; var s0 := to0.cross(V); var turn := 1.0 if s0.dot(w.dir) > 0.0 else -1.0; var st := {"b": Quaternion.IDENTITY, "gone": false}; var f0 := atan2(-to0.x, -to0.z); var long := 6.2 + e * .9; grip = .66; var drain := .075 + .10 * e; var hi := 1.30
	h.body.band.hold("") if "band" in h.body else null; h.band.hold("", true); Snd.play("vo_jump_1", -3); Snd.play("sfx_cloak", 0, .8); Film.title("Hold on!", "Tap as fast as you can"); var m := {"s1": false, "s2": false, "l": 0.0}
	await run(long, func(u: float, dt: float) -> void:
		if st.gone: return
		var s := u * long; var a := turn * lerpf(-.15, 1.75, u); var W := to0.rotated(V, a); var far := lerpf(d0, 15.5 + 2.0 * e, smoothstep(0.0, .35, u)); far = lerpf(far, d0 + 8.0, smoothstep(.80, 1.0, u)); var c := A + W * far; w.p = Vector3(c.x, maxf(World.h(c.x, c.z), 0.0), c.z); var sd := W.cross(V)
		grip -= dt * drain * (1.0 if s > 1.2 else .0) * (1.0 + .5 * sin(s * 2.1)); if grip <= 0.0: st.gone = true; return
		# arms out to the trunk, and then the ground is gone from under him
		var g := smoothstep(.05, .42, s); var fl := smoothstep(.45, 1.25, s) * (1.0 - .35 * smoothstep(.86, 1.0, u)); var wob := sin(s * 7.3) * .07 + sin(s * 11.9) * .04; var hand := A + W * (r + .02) + V * hi; var Y := V.slerp((-W + V * (.16 + wob * .6) + sd * wob).normalized(), fl).normalized(); var Z := (-W).slerp(-V, fl); Z = (Z - Y * Z.dot(Y)).normalized(); var B := Basis(Y.cross(Z), Y, Z); B = B * Basis(V, sin(s * 3.1) * .30 * fl); var q := B.get_rotation_quaternion()
		var on := hand - q * Vector3(0, 1.25, .05); var stand := A + W * (r + .42); stand.y = World.h(stand.x, stand.z); var at := stand.lerp(on, fl); h.global_position = p0.lerp(at, smoothstep(0.0, .42, s)); h.body.rotation = Vector3.ZERO; h.body.model.quaternion = q; h.body.model.position = Vector3.ZERO; h.cape.storm_v = W * 40.0 * g; h.poser.cling = g; h.poser.clingp = [A + V * hi + sd * .05 + W * .01, A + V * (hi + .14) - sd * .05 + W * .01]; h.body.play("run" if s < .3 else "fall", .2, .7, 1.0)
		var sl := smoothstep(.0, .12, s - 2.9) * (1.0 - smoothstep(.95, 1.15, s - 2.9)); h.poser.slip = sl
		if s > 2.9 and not m.s1: m.s1 = true; Snd.play("vo_hurt_1", -1); Game.rumble(.8, .3); Game.fx.chips(hand, 12, Color(.46, .32, .2)); grip = maxf(.12, grip - .10)
		if s > 4.0 and not m.s2: m.s2 = true; Snd.play("vo_climb_1", -2)
		m.l -= dt; if m.l < 0.0: m.l = .05; var o := A - W * randf_range(2, 9) + sd * randf_range(-6, 6) + V * randf_range(.2, 3.5); Game.fx.put([4, 5, 0][randi() % 3], o, W * randf_range(14, 26) + V * randf_range(0, 3), randf_range(.08, .22), .07, .9, Color(.46, .42, .22).lerp(Color(.5, .36, .22), randf()), 0, randf_range(-9, 9), .2)
		Game.shake(.10 + .05 * e); var mid := h.global_position + q * Vector3(0, 1.0, 0)
		if s < 1.0: eye(A - W * 2.6 + sd * 2.3 + V * 1.35, mid.lerp(hand, .4), 54.0, 1.0)
		elif s < 2.75: eye(A - W * (1.75 - .1 * s) + sd * 1.05 + V * 1.95, mid + W * 5.0 + V * .9, 66.0, 1.6)
		elif s < 4.1: eye(hand + sd * 1.25 - W * .25 + V * .38, hand + W * .55 - V * .03, 50.0, 1.6)
		else: eye(A + sd * (6.4 - .4 * (s - 4.1)) - W * .6 + V * .75, mid + V * .9 + W * 1.8, 60.0, 1.3))
	grip = -1.0; if not is_instance_valid(h): return
	if st.gone: # his fingers slide off
		Snd.play("vo_hurt_2", 0); h.poser.cling = 0.0; h.poser.slip = 0.0; taken(true); return
	# it goes on its way, and he comes down on his feet
	var d: Vector3 = w.p - A; d.y = 0; d = d.normalized(); w.puppet = false; w.a = w.p; w.dir = d; w.b = w.p + d * 210.0; w.s = 0.0; w.safe = 14.0; w.straight = true
	var g0 := h.global_position; var q0 := h.body.model.quaternion; var W2 := d; var land := World.on(A.x + W2.x * (r + .55), A.z + W2.z * (r + .55), 0); h.face = atan2(-W2.x, -W2.z); Snd.play("sfx_step_grass_2", 0, .7); var sd2 := W2.cross(V)
	await run(.55, func(u: float, _dt: float) -> void: var z := u * u; h.global_position = g0.lerp(land, z); h.body.model.quaternion = q0.slerp(Quaternion(V, h.face), smoothstep(0.0, 1.0, u)); h.poser.cling = 1.0 - smoothstep(.4, 1.0, u) * .999; eye(A + sd2 * 4.2 + V * 1.2, land + V * .9, 50.0, .6))
	h.body.rotation = Vector3(0, h.face, 0); h.body.model.quaternion = Quaternion.IDENTITY; h.poser.cling = 0.0; h.body.play("land", .05, 1.0); Game.fx.dust(land, 8); Game.hud.unreel(); Film.title("He held on", "It passes him by"); await run(1.9, func(u: float, _dt: float) -> void: h.global_position = land; (h.body.play("breathe", .5) if u > .45 else null); eye(A + sd2 * (4.2 + u * .5) + V * 1.2, (land + V * .9).lerp(w.p + V * 8.0, .10 * smoothstep(.4, 1.0, u)), 50.0, .3))
	h.wind = h.windmax * .5; free_(); Game.cam.yaw = h.face + PI; h.face += PI; Game.hint("gale_ran", "Run, while you can! It is weaker the farther you are from it.", 5)
# ---------------------------------------------------------------- it has him
func taken(going := false) -> void:
	if not going: begin()
	var w: Dictionary = X.tw; w.puppet = true; var c: Vector3 = w.p; var p0 := h.global_position; var o := p0 - c; var a0 := atan2(o.z, o.x); var r0 := maxf(Vector2(o.x, o.z).length(), 3.0); var e: float = w.e; var va := randf() * TAU; for i in 6: var b := va + i * 1.05; if World.h(c.x + cos(b) * 26.0, c.z + sin(b) * 26.0) < c.y + 3.0: va = b; break
	Snd.play("vo_hurt_2", 2); Snd.play("sfx_sucked", 4) if ResourceLoader.exists("res://audio/sfx/sfx_sucked.mp3") else Snd.play("scene_twister", 3); Game.rumble(1.0, 1.0); Game.hud.unreel(); Film.title("It has him!", "")
	h.body.rotation = Vector3.ZERO; h.body.play("fall", .15, 1.6, 1.0)
	await run(4.6, func(u: float, _dt: float) -> void:
		var s := u * 4.6; var y := 46.0 * u * u * (.8 + .3 * e) + p0.y - c.y; var r := lerpf(r0, 4.0 + y * .24, smoothstep(0.0, .35, u)); var a := a0 + s * 2.2 + s * s * .42; h.global_position = c + Vector3(cos(a) * r, y + .5 * smoothstep(0.0, .1, u), sin(a) * r); h.body.model.quaternion = Quaternion(Vector3(.6, .3, .74).normalized(), s * 3.3 + s * s * .3) ; h.body.model.position = V * .9 - h.body.model.quaternion * (V * .9); var me := h.global_position + V * .9
		if randf() < .9: var b := randf() * TAU; Game.fx.put(5, me + Vector3(cos(b), randf_range(-1, 1), sin(b)) * randf_range(1.5, 5), Vector3(-sin(a), .35, cos(a)) * 11.0, .22, .12, .8, Color(.44, .30, .18), 0, randf_range(-9, 9), .1)
		if s < 2.1: eye(c + Vector3(cos(va), 0, sin(va)) * 25.0 + V * (2.6 + y * .25), c.lerp(me, .75) + V * 2.0, 50.0, 1.6)
		else: var ou := Vector3(cos(a - .55), 0, sin(a - .55)); eye(c + ou * (r + 5.2) + V * (y + 1.2), me + Vector3(-sin(a), 0, cos(a)) * .6, 62.0, 2.2)
		if u > .86: Game.hud.fade(1.0))
	await get_tree().create_timer(.5, false).timeout
	if fatal(e, h.hp): await lost(c)
	else: await thrown()
## how often it is the end of him: the stronger the storm and the weaker he is
static var fate := -1 # for the tests: 0 he lives, 1 he dies
static func fatal(e: float, hp: float) -> bool: return randf() < clampf(.16 + .22 * (e - .5) + (.15 if hp < 4.0 else 0.0), .12, .6) if fate < 0 else fate == 1
func lost(c: Vector3) -> void:
	var a := randf() * TAU; var q := World.on(c.x + cos(a) * 34.0, c.z + sin(a) * 34.0, 0); if q.y < .4: q = World.on(h.safe.x, h.safe.z, 0)
	close_wind(); h.global_position = q; Game.main.settle(q); h.cape.fresh = true; h.body.model.quaternion = Quaternion.IDENTITY; h.body.model.position = Vector3.ZERO; h.body.rotation = Vector3(0, a, 0); h.face = a; h.body.play("dead", 0.0, 1.0, 9.0); var s := Vector3(sin(a + 1.1), 0, cos(a + 1.1)); Game.hud.fade(0.0); Snd.play("sfx_slam", -2, .8); Game.hud.unreel(); Film.title("The storm was stronger", "")
	await run(2.6, func(u: float, _dt: float) -> void: h.global_position = q; eye(q + s * (4.6 + u) + V * (2.4 + u * 1.2), q + V * .3, 48.0))
	free_(true); Game.cam.shot = []; h.lock = false; h.hp = 0.0; h.gone = true; h.go("dead"); h.body.play("dead", 0.0, 1.0, 9.0); Game.fallen()
func close_wind() -> void: X.tw.puppet = false; X.tw.end = true; X.tw.k = 0.0; Snd.roar = 0.0; Game.sky.storm_to = 0.1
## somewhere he has never been, if there still is such a place
static func somewhere(p: Vector3) -> Array:
	var B: Dictionary = Game.flags.get("been", {}); var N := []; var O := []
	for s in Game.main.places.shrines:
		if s[0] in ["The Silent Organ", "The Hush Fortress", "The Drowned Choir"]: continue
		var d: float = s[1].distance_to(p); if d < 420.0: continue
		if B.has(s[0]) or Game.flag("shr_" + s[0]): O.append([d, s])
		else: N.append([d, s])
	var L := N if N else O; L.sort_custom(func(a, b): return a[0] < b[0]); return [L[randi() % mini(4, L.size())][1], not N.is_empty()]
func thrown() -> void:
	var q := somewhere(h.global_position); var s: Array = q[0]; close_wind(); var L: Vector3 = Game.main.places.landing(s[1]); var out := Vector3(L.x - s[1].x, 0, L.z - s[1].z).normalized(); L = World.on(L.x + out.x * 3.0, L.z + out.z * 3.0, 0); if L.y < .5: L = Game.main.places.landing(s[1])
	Game.put_hero(L); h.lock = true; h.warp = true; h.global_position = L; await get_tree().create_timer(.35, false).timeout
	var e := Film.clear_way(L, 7.5, 1.4, (out + out.cross(V)).normalized()); var side := e.cross(V); var from := L + side * -34.0 + V * 52.0 - e * 10.0; h.cape.fresh = true; h.body.play("fall", .05, 1.5, 1.0); h.body.rotation = Vector3.ZERO; Game.hud.fade(0.0); Snd.play("vo_hurt_1", -8, .95)
	await run(2.1, func(u: float, _dt: float) -> void: var z := from.lerp(L, u); z.y = lerpf(from.y, L.y, u * u * .75 + u * .25); h.global_position = z; h.body.model.quaternion = Quaternion(Vector3(.8, .1, .6).normalized(), u * 13.0 * (1.0 - .15 * u)); h.body.model.position = V * .9 - h.body.model.quaternion * (V * .9); var la := z.lerp(L, .30 + .6 * u * u) + V * .8; eye(L + e * 7.5 + V * 1.3, la, 60.0 - 6.0 * u))
	# down he comes
	h.global_position = L; h.face = atan2(e.x, e.z) + .9; h.body.rotation = Vector3(0, h.face, 0); h.body.model.quaternion = Quaternion.IDENTITY; h.body.model.position = Vector3.ZERO; h.body.play("dead", 0.0, 1.0, 9.0); Snd.play("sfx_slam", 0, .9); Snd.play("sfx_bonk", -4, .7); Snd.play("vo_hurt_2", -2); Game.fx.dust(L, 26); Game.stir(L, 5.0); Game.shake(.6); Game.rumble(.9, .3); h.hp = maxf(1.0, h.hp - 4.0); var nm: String = s[0]
	await run(2.0, func(u: float, _dt: float) -> void: h.global_position = L; eye(L + e * (7.5 - 3.2 * smoothstep(0.0, 1.0, u)) + V * (1.3 - .2 * u), L + V * .35, 54.0 - 6.0 * u))
	Game.hud.unreel(); Film.title(nm, "The wind has thrown him where he has never been" if q[1] else "The wind has thrown him far"); h.body.play("wake", .5, 1.0, .0); Snd.play("vo_climb_2", -8)
	await run(3.3, func(u: float, _dt: float) -> void: h.global_position = L; var z := smoothstep(.1, 1.0, u); eye(L + e * (4.3 + 3.6 * z) + V * (1.1 + 1.5 * z) + side * 1.2 * z, L + V * lerpf(.35, 1.2, smoothstep(0.0, .6, u)), 48.0 + 6.0 * z); if u > .93: h.body.play("idle", .3))
	h.safe = L; free_(); Game.cam.yaw = h.face + PI; Game.cam.pitch = .14; Game.hud.toast("Blown to %s! Wake the shrine close by: from there you can always find your way home." % nm, 7); Game.keep()

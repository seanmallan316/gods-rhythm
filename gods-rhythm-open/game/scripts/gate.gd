class_name Gate extends Node3D
## From shrine to shrine. Every shrine has a song of its own; Asa plays it on the Helix (the player need not know it), the shrine far away hears, and a way opens in the air. He jumps in, flies through, and lands beside it.
## The notes, and how long each rings, in beats.
const TUNE := {
	"Hearthhaven": ["ACGTGC", [1, 1, 1, 2, 1, 2]], "The Singing Stone": ["AGCATG", [1, 1, 2, 1, 1, 2]], "Mirror Lake": ["CGCGAT", [2, 1, 2, 1, 1, 3]], "Amber Vale": ["GTGCAC", [1, .5, .5, 1, 1, 2]], "Saltwick": ["ACCGTA", [1, .5, .5, 1, 1, 2]],
	"Palm Reach": ["GAGCTG", [.5, .5, 1, .5, .5, 2]], "The Whispering Woods": ["CATGAC", [1, 2, 1, 1, 2, 2]], "The Old Ruins": ["TCAGCA", [2, 1, 1, 2, 1, 3]], "The High Table": ["AGTGTG", [1, 1, 2, .5, .5, 2]], "The Echo Canyons": ["GGCCAA", [.5, 1.5, .5, 1.5, .5, 2]],
	"The Cold Pass": ["TGCATC", [1, 1, 1, 2, 1, 2]], "Frostvil": ["GCTGCA", [1, 1, 1.5, .5, 1, 2]], "The Crown": ["ACGTTG", [.5, .5, .5, 2, 1, 3]], "Shrine Isle": ["CTAGTA", [1, 1, 1, 1, 1, 3]], "The Hush Fortress": ["AAGCCT", [1, .5, 1.5, 1, .5, 2]],
	"The Drowned Choir": ["CGATCG", [2, 1, 1, 2, 1, 2]], "The Silent Organ": ["TAATGC", [1.5, .5, 1, 1, 1, 3]], "Palm Islet": ["GTCGTC", [.5, .5, 1, .5, .5, 2]], "The Far Spire": ["ATGCGT", [1, 2, 1, 1, 1, 3]], "Gull Rock": ["TGTCAG", [.5, .5, 1, .5, .5, 2]]}
## the light of the land on the other side
const HUE := {"Hearthhaven": ["ffc27a", "ff9ec4"], "The Singing Stone": ["ffe08a", "8be0c0"], "Mirror Lake": ["9adcf5", "f3b7dd"], "Amber Vale": ["ffa63d", "ffdf7a"], "Saltwick": ["7fd4f2", "ffe3a8"], "Palm Reach": ["ffd36e", "4fe0c8"], "The Whispering Woods": ["8fe07a", "ffe38a"], "The Old Ruins": ["d8d07a", "8fd0b0"], "The High Table": ["c8e07a", "8ab4ff"], "The Echo Canyons": ["ff8a4a", "ffd07a"], "The Cold Pass": ["bfe4ff", "ffd9a0"], "Frostvil": ["c2ecff", "ffb870"], "The Crown": ["e4f4ff", "9cb4ff"], "Shrine Isle": ["d6b0ff", "8fe6e0"], "The Hush Fortress": ["a88cff", "ffc07a"], "The Drowned Choir": ["78e6dc", "b6a8ff"], "The Silent Organ": ["b89cff", "ffd070"], "Palm Islet": ["ffe08a", "5fe6d0"], "The Far Spire": ["ffd9a0", "8ad0ff"], "Gull Rock": ["e8f2ff", "7fc4f0"]}
const BEAT := .25; const WIDE := 2.05; const BALL := 1.30
static var now: Gate; const THROUGH := 5.6
var to: Array; var h: Player; var skip := false; var age := 0.0; var open := 0.0; var open_to := 0.0; var fly := 0.0; var pace := 9.0; var card: MeshInstance3D; var mat: ShaderMaterial; var tube: MeshInstance3D; var tmat: ShaderMaterial; var lamp := OmniLight3D.new(); var d := Vector3.FORWARD; var c1: Color; var c2: Color; var wet := false; var puffs := 0.0; var inside_ := false; var far_: MeshInstance3D; var fmat: ShaderMaterial; var echoes: Array = []; var rush := 1.0; var at_ := 0; var ax := Basis.IDENTITY
## once, out of sight, so that the picture never has to wait for it
static func warm(n: Node3D) -> void:
	var g := Gate.new(); n.add_child(g); g.set_process(false); g.visible = false; g.c1 = Color.WHITE; g.c2 = Color.WHITE; g.make(Vector3(0, -500, 0), 0.0); g.throat(); var b := MeshInstance3D.new(); b.mesh = QuadMesh.new(); b.material_override = Kit.sm("bird"); g.add_child(b); var p := MeshInstance3D.new(); p.mesh = QuadMesh.new(); p.material_override = Kit.sm("crater"); g.add_child(p)
static func go(s: Array) -> void:
	var p: Player = Game.hero; if is_instance_valid(now) or is_instance_valid(Film.now) or Game.story.busy: return
	if Game.main.watch.busy: Game.hud.toast("The Moralith is waiting for your answer.", 4); return
	if p.mount: Game.dismount(); p.go("ground") if p.is_on_floor() else null
	if p.boat == null and p.st not in ["ground", "swim"]: Game.hud.toast("Come down to firm ground first, or into the water. Then the shrine will hear you.", 4); return
	var g := Gate.new(); g.to = s; g.h = p; now = g; Game.story.skip = false; Game.main.add_child(g); g.journey()
func _process(dt: float) -> void:
	age += dt; open = lerpf(open, open_to, 1.0 - exp(-dt * (4.2 if open_to > open else 9.0))) if open_to > 0.0 else move_toward(open, 0.0, dt * 2.6); fly += dt * pace
	if inside_: tmat.set_shader_parameter("fly", fly)
	if card: mat.set_shader_parameter("open", open * (1.0 + .02 * sin(age * 3.1))); mat.set_shader_parameter("fly", fly); lamp.light_energy = 5.0 * open
	if card and open > .12 and not inside_: # what lies about is drawn towards it
		var fx = Game.fx; var b := ax; var o := card.global_position; puffs -= dt
		while puffs < 0.0: puffs += .016; var a := randf() * TAU; var r := randf_range(1.5, 3.2) * BALL * open; var e := b.x * cos(a) + b.y * sin(a); var t := b.y * cos(a) - b.x * sin(a); fx.put(7, o + e * r - b.z * randf_range(0.0, .6), t * 2.6 - e * 1.5 * r, .11, .02, randf_range(.5, 1.0), [c1, c2, Color(1, .97, .88)][randi() % 3], 0, 0, .4)
		if randf() < dt * 9.0 and not wet: var a := randf() * TAU; var q := o + Vector3(cos(a), 0, sin(a)) * randf_range(2.5, 4.5); q.y = World.h(q.x, q.z) + .2; fx.put(4, q, (o - q) * .9 + Vector3(0, 1.2, 0), .15, .08, 1.2, Color(.55, .74, .32), 0, randf_range(-6, 6), .2)
	if age > .6 and not skip and (Keys.hit("use") or Keys.hit("jump") or Keys.hit("attack") or Keys.hit("roll") or Game.story.skip):
		for q in ["use", "jump", "attack", "roll"]: Keys.eat(q)
		skip = true; Game.story.skip = false
	if now == self: h.lock = true; h.inv = maxf(h.inv, 1.0)
## lets f(how far 0..1, dt) run for so many seconds, unless he will not wait
func run(s: float, f: Callable) -> void:
	var t := 0.0; while t < s and not skip: await get_tree().process_frame; var dt := get_process_delta_time(); t += dt; f.call(minf(1.0, t / s), dt)
func eye(a: Vector3, b: Vector3, fov: float, k := 99.0) -> void: Game.cam.shot = [a, b, k, fov]; if k > 50.0: Game.cam.position = a; Game.cam.look_at(b); Game.cam.fov = fov
func seen(a: Vector3, b: Vector3, m := 1 | 2 | 8) -> float: # how far one can see from a towards b: 0 .. 1
	var q := PhysicsRayQueryParameters3D.create(a, b, m); q.exclude = [h.get_rid()]; var r := h.get_world_3d().direct_space_state.intersect_ray(q); return 1.0 if r.is_empty() else a.distance_to(r.position) / maxf(.01, a.distance_to(b))
## where in the air it can open: the freest side, as near as can be to where he looks
func side(p: Vector3, face: float, far: float, flat: bool) -> Array:
	var best := [face, 2.2]; var bs := -9.0
	for i in 16:
		var a := face + ceilf(i * .5) * (1.0 if i % 2 else -1.0) * TAU / 16.0; var v := Vector3(sin(a), 0, cos(a)); var w := Vector3(v.z, 0, -v.x); var k := 1.0
		for o in [Vector3(0, .7, 0), Vector3(0, 1.7, 0), w * 1.1 + Vector3(0, 1.3, 0), w * -1.1 + Vector3(0, 1.3, 0)]: k = minf(k, seen(p + o * Vector3(.3, 1, .3), p + o + v * (far + 1.2)))
		var L := clampf(k * (far + 1.2) - .8, 1.6, far); var g := p + v * L; var st := absf(World.h(g.x, g.z) - p.y) if flat else 0.0; var s := L / far - i * .035 - maxf(0.0, st - .5) * .5; if s > bs: bs = s; best = [a, L]
	return best
## where the eye may stand: round c at this distance, first choice a, and nothing between
func stand(c: Vector3, a: float, r: float, up: float, clear := .5, low := Vector3.INF) -> Vector3:
	var b := c + Vector3(sin(a) * r, up, cos(a) * r); var bk := -1.0
	for i in 12:
		var z := a + ceilf(i * .5) * (1.0 if i % 2 else -1.0) * .42; var e = Film.over_land(c + Vector3(sin(z) * r, up, cos(z) * r), clear) if not h.global_position.y < -3.0 else c + Vector3(sin(z) * r, up, cos(z) * r); var k := (seen(c + Vector3(0, .6, 0), e) if low == Vector3.INF else minf(seen(low, e), seen(c + Vector3(0, .6, 0), e))) - i * .04; for t in Game.main.flora.trees(e, 2.6): k -= .25
		if Game.main.flora.trees(c.lerp(e, .6), 2.0): k -= .3
		if k > bk: bk = k; b = e
		if k > .97: break
	return b
func make(p: Vector3, a: float) -> void: # the card itself
	if card: card.queue_free()
	card = ball(BALL); mat = card.material_override; mat.set_shader_parameter("open", 0.0); ax = Basis(Vector3.UP, a); card.global_position = p
	if not lamp.get_parent(): add_child(lamp); lamp.shadow_enabled = false; lamp.omni_range = 11.0; lamp.light_color = c1.lerp(Color.WHITE, .25); lamp.physics_interpolation_mode = Node.PHYSICS_INTERPOLATION_MODE_OFF
	lamp.global_position = p; open = 0.0
## a ball of the other land, this big
func ball(r: float, k := -1) -> MeshInstance3D:
	var o := MeshInstance3D.new(); var q := QuadMesh.new(); q.size = Vector2.ONE; o.mesh = q; var m := Kit.sm("way"); m.set_shader_parameter("worlds", load("res://tex/worlds.webp")); m.set_shader_parameter("land", float(index(to[0]) if k < 0 and not to.is_empty() else maxi(k, 0))); m.set_shader_parameter("hue", c1); m.set_shader_parameter("hue2", c2); o.material_override = m; o.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF; o.extra_cull_margin = 16.0; o.physics_interpolation_mode = Node.PHYSICS_INTERPOLATION_MODE_OFF; add_child(o); o.scale = Vector3.ONE * r; return o
static func index(n: String) -> int:
	var S: Array = Game.main.places.shrines; for i in S.size(): if S[i][0] == n: return i
	return 0
static func nearest(p: Vector3) -> int:
	var b := 0; var bd := 1e9; var S: Array = Game.main.places.shrines; for i in S.size(): var d: float = S[i][1].distance_to(p); if d < bd: bd = d; b = i
	return b
## how the way winds (the same in way.gdshaderinc)
static func bend(s: float) -> Vector2: return Vector2(sin(s * .021) * 9.0 + sin(s * .047 + 1.0) * 2.4, cos(s * .017) * 8.0 + sin(s * .039) * 2.6)
static func bend_d(s: float) -> Vector2: return Vector2(cos(s * .021) * .189 + cos(s * .047 + 1.0) * .1128, sin(s * .017) * -.136 + cos(s * .039) * .1014)
## a moment of himself stays behind, drawn in light
func echo(v: Vector3, s: float) -> void:
	var sk := h.body.sk
	for m: MeshInstance3D in sk.find_children("*", "MeshInstance3D", true, false):
		if not m.is_visible_in_tree() or m.skin == null or m.mesh == null: continue
		var k := m.bake_mesh_from_current_skeleton_pose(); if k == null: continue
		var o := MeshInstance3D.new(); o.mesh = k; var t := Kit.sm("echo"); t.set_shader_parameter("hue", [c1, c2][echoes.size() % 2]); t.set_shader_parameter("life", 0.0); o.material_override = t; o.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF; o.physics_interpolation_mode = Node.PHYSICS_INTERPOLATION_MODE_OFF; add_child(o); o.global_transform = m.global_transform; echoes.append([o, v, 0.0, s])
func fade_echoes(dt: float) -> void:
	for e in echoes.duplicate():
		e[2] += dt; if e[2] > e[3]: e[0].queue_free(); echoes.erase(e); continue
		e[0].global_position += e[1] * dt; var u: float = e[2] / e[3]; (e[0].material_override as ShaderMaterial).set_shader_parameter("life", sin(pow(u, .6) * PI))
func throat() -> void: # the inside
	var st := SurfaceTool.new(); st.begin(Mesh.PRIMITIVE_TRIANGLES); const S := 40; var Z := []; for j in 58: Z.append(-26.0 + 226.0 * pow(j / 57.0, 1.25))
	for j in Z.size(): for i in S + 1: var a := i * TAU / S; st.add_vertex(Vector3(cos(a) * 5.2, sin(a) * 5.2, Z[j]))
	for j in Z.size() - 1: for i in S: var a := j * (S + 1) + i; for k in [a, a + 1, a + S + 1, a + 1, a + S + 2, a + S + 1]: st.add_index(k)
	var n := Z.size() * (S + 1); for z in [-26.0, 200.0]: for q in [[-6, -6], [6, -6], [6, 6], [-6, 6]]: st.add_vertex(Vector3(q[0], q[1], z))
	for o in [0, 4]: for k in [0, 1, 2, 0, 2, 3]: st.add_index(n + o + k)
	tube = MeshInstance3D.new(); tube.mesh = st.commit(); tmat = Kit.sm("way_in"); tmat.set_shader_parameter("hue", c1); tmat.set_shader_parameter("hue2", c2); tmat.set_shader_parameter("worlds", load("res://tex/worlds.webp")); if not to.is_empty(): tmat.set_shader_parameter("land", float(index(to[0]))); tmat.set_shader_parameter("from_", float(at_))
	tube.material_override = tmat; tube.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF; tube.extra_cull_margin = 120.0; tube.physics_interpolation_mode = Node.PHYSICS_INTERPOLATION_MODE_OFF; add_child(tube)
func journey() -> void:
	var H = Game.hud; var fx = Game.fx; var nm: String = to[0]; var hc: Array = HUE.get(nm, ["ffc27a", "8ad0ff"]); c1 = Color(hc[0]); c2 = Color(hc[1]); var T: Array = TUNE.get(nm, TUNE["Hearthhaven"]); wet = h.st == "swim"; var deck = h.boat; var V3 := Vector3(0, 1, 0)
	at_ = nearest(h.global_position); Game.story.busy = true; h.lock = true; h.velocity = Vector3.ZERO; H.film_to = 1.0; throat(); tube.visible = false; Film.freeze(14.0); if h.carry: Game.drop(h)
	# he plays: close to his hands where there is room, on the water from where the eye floats
	var near_: bool = not wet and deck == null; var f: Array = H.room_before(h)
	if near_ or deck:
		if h.helix == null: h.helix = HelixPlay.new(h.body); h.poser.play = h.helix
		if near_: h.face = f[0]; h.lastface = f[0]; h.body.rotation.y = f[0]
		h.helix.far_ = f[1] if near_ else .66; h.helix.open(); var s: Array = h.helix.shot(); eye(s[0], s[1], s[3])
	else: var e := stand(h.global_position + Vector3(0, .5, 0), h.face + .5, 3.4, 1.1); eye(e, h.global_position + Vector3(0, .75, 0), 44.0, 5.0)
	var hands := func(_u: float, _dt: float) -> void:
		h.body.play("breathe" if near_ or deck else "cast", .3, 1.0 if near_ or deck else .15, -1.0 if near_ or deck else .9); if near_ or deck: Game.cam.shot = h.helix.shot()
	await run(.95 if near_ or deck else .5, hands); if not skip: Film.title("Song of " + nm.trim_prefix("The "), "The shrine will hear it")
	for i in T[0].length():
		if skip: break
		var k: int = H.NL.find(T[0][i])
		if near_ or deck: h.helix.note(k)
		else: fx.sparks(h.global_position + Vector3(0, 1.3, 0), 6, H.NC[k], .8)
		Snd.note(k); await run(T[1][i] * BEAT, hands)
	# the answer: the same last note from far away, and the air opens
	if not skip: Snd.play("sfx_echo", -4, 1.0)
	await run(.35, hands); if near_ or deck: h.helix.close_()
	var P = h.global_position; var q := side(P, h.face, 5.0, not wet and deck == null); d = Vector3(sin(q[0]), 0, cos(q[0])); var w := Vector3(d.z, 0, -d.x); var G: Vector3 = P + d * q[1]; G.y = maxf(P.y, World.h(G.x, G.z)) + 1.75; if wet and h.dep_now() < 2.5: G.y = Game.sea_at(P) + 1.1
	if not skip:
		H.unreel(); make(G, q[0]); open_to = 1.0; h.face = q[0]; h.lastface = h.face; Snd.play("sfx_way_open", 3); fx.put(10, G, Vector3.ZERO, .4, 5.0, .9, c1.lerp(Color.WHITE, .4)); Game.rumble(.5, .9); Game.stir(G - V3, 5.0)
		for i in 4: fx.put(7, P + V3 * 1.1, (G - P - V3 * 1.1) * 1.5 + fx.rv(1.2), .30, .10, .7, H.NC[i], 0, 0, .2)
	var sg := 1.0 if seen(P + V3, P - d * 3.4 + w * 2.3 + V3 * 1.5) >= seen(P + V3, P - d * 3.4 - w * 2.3 + V3 * 1.5) else -1.0; var e0 = P - d * 3.5 + w * sg * 2.3 + V3 * 1.35; var ek := seen(P + V3, e0); if ek < 1.0: e0 = (P + V3).lerp(e0, maxf(.35, ek - .12))
	if not wet: e0 = Film.over_land(e0, .5)
	var la := P.lerp(G, .62); la.y = lerpf(P.y + 1.0, G.y, .7); var seen_ := smoothstep(2.2, 5.0, q[1])
	await run(2.3, func(u: float, _dt: float) -> void: eye(e0 + d * .5 * u, la, 58.0 + 4.0 * seen_ - 4.0 * u); h.body.play("swimidle" if wet else "idle", .35))
	# off he goes, and in
	if deck: h.boat = null; deck.left()
	h.warp = true; h.physics_interpolation_mode = Node.PHYSICS_INTERPOLATION_MODE_OFF; h.velocity = Vector3.ZERO; h.body.rotation = Vector3(0, q[0], 0); var hop: Vector3 = P + d * maxf(0.0, q[1] - 2.3); if not wet and deck == null: hop.y = World.h(hop.x, hop.z) if absf(World.h(hop.x, hop.z) - P.y) < 1.2 else P.y
	if not skip and q[1] > 2.5 and deck == null: await run((q[1] - 2.3) / (5.4 if not wet else 3.4), func(u: float, _dt: float) -> void: h.global_position = P.lerp(hop, u); h.body.play("swim" if wet else "run", .12, 1.1); eye(e0 + d * (.5 + u * 1.3), la, 50.0))
	else: hop = P
	if not skip: Snd.play("vo_attack_%d" % (1 + randi() % 4), -7); h.body.play("runjump" if not wet else "jump", .08, 1.3, .35)
	await run(.62, func(u: float, _dt: float) -> void: var o := hop.lerp(G - V3 * .95, u); o.y += sin(u * PI) * .55; h.global_position = o; eye((e0 + d * 1.8).lerp(G - d * 2.6 + w * sg * .5, u * u), la.lerp(G, u), 50.0 + 10.0 * u))
	# through
	H.white = .9 if not skip else 0.0; if skip: H.fade(1); await get_tree().create_timer(.45, false).timeout
	h.visible = false; var land: Vector3 = Game.main.places.landing(to[1]); open_to = 0.0; if card: card.visible = false; lamp.visible = false
	Game.put_hero(land); h.lock = true; h.warp = true; h.velocity = Vector3.ZERO; var S: Vector3 = to[1]
	if not skip:
		inside_ = true; tube.visible = true; var O := land + Vector3(0, 620, 0); tube.global_transform = Transform3D(Basis(Vector3.UP, q[0]), O); h.visible = true; pace = 60.0; Snd.play("sfx_way_through", 3); H.white = .8; h.cape.fresh = true; var tw := 0.0; h.body.play("fall", .1, .5, 1.6); lamp.visible = true; far_ = ball(4.2); fmat = far_.material_override; fmat.set_shader_parameter("wheel", .8); var m := {"e": 0.0, "n": 0}; fly = 0.0; h.poser.fold = 0.0; h.poser.dive = 0.0
		h.poser.wing_to = 1.0; h.poser.wing = 1.0
		await run(THROUGH, func(u: float, dt: float) -> void:
			# he falls; time draws out until it all but stands still; then it lets him go
			var slow := smoothstep(.24, .36, u) * (1.0 - smoothstep(.60, .70, u)); var late := smoothstep(.66, 1.0, u); tw += dt * lerpf(1.0, .22, slow); pace = lerpf(lerpf(70.0, 130.0, smoothstep(0.0, .24, u)), 5.0, slow) + 190.0 * late; rush = lerpf(1.0, .0, slow); tmat.set_shader_parameter("rush", rush); tmat.set_shader_parameter("fly", fly); tmat.set_shader_parameter("end", late)
			var x := w * sin(tw * 1.7) * .60 + V3 * (sin(tw * 2.3) * .28 - .1); var at := O + x + d * 1.2; h.global_position = at - V3 * .85; h.body.rotation = Vector3(0, q[0], 0); h.poser.wing_to = 1.0; h.poser.fold = 0.0; h.cape.spread = 1.0; h.poser.tilt = cos(tw * 1.7) * .5
			var rl := cos(tw * 1.7) * .40 + smoothstep(.62, .92, u) * TAU; var lie := Quaternion(Vector3(0, 0, 1), rl) * Quaternion(Vector3.RIGHT, 1.22 - .35 * slow); h.body.model.quaternion = lie; h.body.model.position = Vector3(0, .85, 0) - lie * Vector3(0, .85, 0); lamp.global_position = at - d * 1.0 + V3 * 1.7; lamp.light_energy = 3.4
			m.e -= dt; if slow > .25 and m.e < 0.0 and m.n < 7: m.e = .24; m.n += 1; echo((-d * 1.1 + w * (1.5 if m.n % 2 else -1.5) + V3 * randf_range(-.2, .5)) * (1.0 if m.n % 3 else -.8), 1.5)
			fade_echoes(dt); var z := lerpf(178.0, 7.0, pow(late, 1.6)); var bo := (bend(fly + z) - bend(fly) - bend_d(fly) * z) * smoothstep(0.0, 26.0, z); far_.global_position = O + d * z + w * bo.x + V3 * bo.y; fmat.set_shader_parameter("open", lerpf(.9, 1.25, late)); fmat.set_shader_parameter("fly", fly)
			if slow < .5: for i in 2: var a := randf() * TAU; fx.put(3, O + d * randf_range(14, 30) + (w * cos(a) + V3 * sin(a)) * randf_range(1.6, 4.4), -d * randf_range(50, 80), .05, .03, .6, [c1, c2, Color.WHITE][randi() % 3], 0, 0, .0)
			var tu := smoothstep(.27, .69, u) * TAU; var far2 := 2.9 + .5 * sin(tu * .5); var ey := at - d * cos(tu) * far2 + w * sin(tu) * far2 + V3 * (1.95 - 1.35 * sin(tu * .5)); eye(ey, at + d * lerpf(2.2, .1, sin(tu * .5)) - V3 * .05, lerpf(lerpf(58.0, 84.0, smoothstep(0.0, .22, u)), 50.0, slow) + 22.0 * late * late))
		far_.queue_free(); far_ = null; for e in echoes: e[0].queue_free()
		echoes.clear()
		tube.visible = false; inside_ = false
	# out again, beside the shrine
	h.poser.wing_to = 0.0; h.poser.wing = 0.0; h.poser.tilt = 0.0; h.cape.spread = 0.0; h.body.model.quaternion = Quaternion.IDENTITY; h.body.model.position = Vector3.ZERO; h.visible = true; wet = false; pace = 9.0
	var away := atan2(land.x - S.x, land.z - S.z); var o2 := side(land, away + PI * .5, 3.4, false); var z2 := Vector3(sin(o2[0]), 0, cos(o2[0])); var G2: Vector3 = land + z2 * o2[1]; G2.y = maxf(land.y, World.h(G2.x, G2.z)) + 2.15; var fd := -z2; var a2 := atan2(fd.x, fd.z); h.body.rotation = Vector3(0, a2, 0); h.face = a2; h.lastface = a2; var ground := World.h(land.x, land.z); ground = maxf(ground, Game.main.life.ground(land.x, land.z)) if absf(Game.main.life.ground(land.x, land.z) - ground) < 1.5 else ground; var L := Vector3(land.x, ground, land.z)
	if not skip:
		H.white = 1.0; lamp.visible = true; make(G2, a2); open = .9; open_to = 1.0; h.cape.fresh = true; var m := L.lerp(G2, .45); m.y = L.y + .9; var e2 := stand(m, lerp_angle(away, a2, .62), 6.6, 1.5, 1.65, L + V3 * .35); var l2 := m.lerp(S, .18); l2.y = L.y + 1.35; h.body.play("jump", .05, .6, .7)
		await run(.72, func(u: float, _dt: float) -> void: var o := (G2 - V3 * .95).lerp(L, u); o.y += sin(u * PI) * .5 * (1.0 - u); h.visible = u > .04; h.global_position = o; eye(e2, l2, 46.0))
		h.body.play("land", .06, 1.5); Snd.play("sfx_step_grass_1", -2, .7); fx.dust(L, 9); Game.stir(L, 2.6); Game.shake(.12); Game.rumble(.5, .15); h.global_position = L
		await run(.55, func(_u: float, _dt: float) -> void: eye(e2, l2, 46.0))
		open_to = 0.0; Snd.play("sfx_way_close", 2); var turn := atan2(S.x - L.x, S.z - L.z)
		await run(1.15, func(u: float, dt: float) -> void:
			h.face = lerp_angle(h.face, turn, 1.0 - exp(-dt * 5.0)); h.body.rotation.y = h.face; h.lastface = h.face; if u > .3: h.body.play("idle", .35)
			eye(e2, l2, 46.0 - 2.0 * u); if card and open < .03 and card.visible: card.visible = false; fx.put(8, G2, Vector3.ZERO, .2, 1.6, .22, Color(1, .96, .86)); fx.motes(G2, 14, c1, .5))
	end(L)
func end(L: Vector3) -> void:
	var p := h; var s := Vector3(to[1].x - L.x, 0, to[1].z - L.z).normalized(); now = null; p.visible = true; p.global_position = L + Vector3(0, .05, 0); p.face = atan2(s.x, s.z); p.lastface = p.face; p.velocity = Vector3.ZERO; p.warp = false; p.physics_interpolation_mode = Node.PHYSICS_INTERPOLATION_MODE_INHERIT; p.go("air"); p.safe = L; p.reset_physics_interpolation(); p.cape.fresh = true
	if p.helix and p.helix.want: p.helix.close_()
	Game.hud.film_to = 0.0; Game.hud.unreel(); Game.hud.fade(0); Game.cam.shot = []; Game.cam.at = L + Vector3(0, 1.4, 0); Game.cam.yaw = p.face + PI + .25; Game.cam.pitch = .16; p.lock = false; p.inv = 1.0; Game.story.busy = false; Film.freeze(.02); Game.hud.toast(to[0], 2.5); Game.keep(); queue_free()

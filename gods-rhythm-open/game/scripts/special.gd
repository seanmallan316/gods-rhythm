class_name Special extends Node3D
## Strike held and let go: each weapon has one great blow of its own. Staff: a whirlwind, then planted in the earth. Axe: the ground splits before him. Blade: gone, silence, and then all the cuts at once. Spear: a thrust that tears the air.
## Hammer: round and up and down like thunder. No magic in it: strength, weight, wind and stone. In the air he does the same, falling on his foe or through him.
const READY := .62; const HUE := {"staff": Color(.62, .90, 1.0), "axe": Color(1, .80, .46), "blade": Color(.90, .94, 1.0), "spear": Color(.66, 1, .92), "hammer": Color(1, .88, .62), "tide": Color(.45, .90, 1.0)}
const NAME := {"staff": "Whirlwind", "axe": "Earthsplitter", "blade": "Silent Cut", "spear": "Skypiercer", "hammer": "Thunderfall", "tide": "The Sea Rises"}
## poses. g: where the fist is, d: where the weapon points, l: where along the shaft the left hand holds (9: it holds nothing and is at h), hip: the hips moved, y: hips turned, s: chest turned, n: bent forward, a, b: the left and the right foot
const P := {
	"staff": {"g": Vector3(-.26, 0.72, .10), "d": Vector3(-.62, .18, -.76), "l": -.42, "h": Vector3(.3, 0.70, .3), "hip": Vector3(0, -.20, -.02), "y": -.55, "s": -.45, "n": .16, "a": Vector3(.20, 0, .30), "b": Vector3(-.26, 0, -.30)},
	"axe": {"g": Vector3(-.24, 1.18, -.04), "d": Vector3(-.10, .62, -.78), "l": .30, "h": Vector3(.3, 0.70, .3), "hip": Vector3(0, -.19, -.06), "y": -.50, "s": -.50, "n": .06, "a": Vector3(.17, 0, .33), "b": Vector3(-.24, 0, -.29)},
	"blade": {"g": Vector3(.06, 0.62, .24), "d": Vector3(.42, -.22, -.88), "l": 9.0, "h": Vector3(.20, 0.60, .10), "hip": Vector3(0, -.32, .0), "y": .35, "s": .55, "n": .46, "a": Vector3(.24, 0, -.36), "b": Vector3(-.16, 0, .36)},
	"spear": {"g": Vector3(-.34, 0.80, -.26), "d": Vector3(.14, .02, .99), "l": .62, "h": Vector3(.3, 0.70, .3), "hip": Vector3(0, -.24, -.12), "y": -.70, "s": -.45, "n": .10, "a": Vector3(.14, 0, .42), "b": Vector3(-.22, 0, -.36)},
	"hammer": {"g": Vector3(-.36, 0.58, -.10), "d": Vector3(-.52, -.10, -.85), "l": .24, "h": Vector3(.3, 0.70, .3), "hip": Vector3(0, -.26, -.03), "y": -.75, "s": -.60, "n": .28, "a": Vector3(.18, 0, .30), "b": Vector3(-.27, 0, -.28)},
	"tide": {"g": Vector3(-.20, 1.20, .16), "d": Vector3(.06, .96, .20), "l": -.34, "h": Vector3(.3, 0.9, .3), "hip": Vector3(0, -.16, -.03), "y": -.35, "s": -.25, "n": -.04, "a": Vector3(.19, 0, .30), "b": Vector3(-.23, 0, -.28)},
	"out": {"g": Vector3(-.16, 0.84, .42), "d": Vector3(-.96, .05, .26), "l": -.30, "h": Vector3(.3, 0.80, .3), "hip": Vector3(0, -.08, .0), "y": .0, "s": .10, "n": .05, "a": Vector3(.11, .10, .07), "b": Vector3(-.10, .12, -.10)},
	"high": {"g": Vector3(-.05, 1.50, .12), "d": Vector3(.02, .98, .10), "l": .28, "h": Vector3(.3, 1.30, .3), "hip": Vector3(0, .02, .0), "y": .0, "s": .0, "n": -.16, "a": Vector3(.13, .06, .10), "b": Vector3(-.13, .10, -.14)},
	"plant": {"g": Vector3(-.03, 0.66, .42), "d": Vector3(.0, .99, .08), "l": .30, "h": Vector3(.3, 0.80, .3), "hip": Vector3(0, -.36, .04), "y": .10, "s": .0, "n": .36, "a": Vector3(.20, 0, .34), "b": Vector3(-.20, 0, -.34)},
	"back": {"g": Vector3(-.03, 1.50, -.06), "d": Vector3(.0, .10, -.99), "l": .28, "h": Vector3(.3, 1.30, .3), "hip": Vector3(0, .0, .0), "y": .0, "s": .0, "n": -.34, "a": Vector3(.13, .34, .20), "b": Vector3(-.13, .22, -.34)},
	"down": {"g": Vector3(-.03, 0.40, .56), "d": Vector3(.02, -.50, .86), "l": .26, "h": Vector3(.3, 0.50, .5), "hip": Vector3(0, -.40, .04), "y": .0, "s": .0, "n": .78, "a": Vector3(.22, 0, .36), "b": Vector3(-.22, 0, -.36)},
	"dash": {"g": Vector3(-.30, 0.70, .46), "d": Vector3(-.55, .05, .83), "l": 9.0, "h": Vector3(.34, 0.76, -.30), "hip": Vector3(0, -.24, .06), "y": -.15, "s": -.35, "n": .62, "a": Vector3(.12, .0, .50), "b": Vector3(-.12, .16, -.52)},
	"still": {"g": Vector3(-.56, 0.66, .02), "d": Vector3(-.72, -.18, .66), "l": 9.0, "h": Vector3(.26, 0.55, .26), "hip": Vector3(0, -.38, .02), "y": -.25, "s": -.40, "n": .34, "a": Vector3(.20, 0, .42), "b": Vector3(-.20, 0, -.40)},
	"thrust": {"g": Vector3(-.10, 0.86, .62), "d": Vector3(.02, .0, 1.0), "l": 9.0, "h": Vector3(.44, 0.84, -.42), "hip": Vector3(0, -.28, .18), "y": .62, "s": .42, "n": .30, "a": Vector3(.14, .0, -.52), "b": Vector3(-.16, .0, .54)},
	"end": {"g": Vector3(-.34, 0.74, .22), "d": Vector3(-.30, .55, .78), "l": 9.0, "h": Vector3(.32, 0.72, .26), "hip": Vector3(0, -.10, .0), "y": -.20, "s": -.10, "n": .06, "a": Vector3(.17, 0, .18), "b": Vector3(-.19, 0, -.16)}}
# when: which pose is reached, and how suddenly (1: even, 3: slow and then all at once, .4: at once and then slowly)
const TIMES := {"staff": [[.10, "out", .6], [.72, "out", 1.0], [.90, "high", .7], [1.00, "plant", 2.2], [1.30, "plant", 1.0], [1.55, "end", 1.0]], "axe": [[.10, "axe", 1.0], [.40, "back", .6], [.52, "down", 2.4], [.95, "down", 1.0], [1.30, "end", 1.0]], "blade": [[.06, "dash", .5], [.20, "dash", 1.0], [.26, "still", .5], [.66, "still", 1.0], [.98, "end", .8]], "spear": [[.07, "thrust", .4], [.56, "thrust", 1.0], [.90, "end", 1.0]], "tide": [[.12, "high", .6], [.44, "high", 1.0], [.56, "thrust", 2.4], [1.15, "thrust", 1.0], [1.45, "end", 1.0]], "hammer": [[.08, "out", .7], [.44, "out", 1.0], [.64, "back", .6], [.74, "down", 2.6], [1.25, "down", 1.0], [1.62, "end", 1.0]]}
var h: Player; var pose := {}; var from := {}; var w := 0.0; var w_to := 0.0; var k := 0.0; var t := -1.0; var arm := ""; var air := false; var hits := []; var hits2 := []; var seg := 0; var did := {}; var fx := []; var draw: MultiMeshInstance3D; var run_ := 0.0; var clock := 0.0; var rang := false; var fell := 0.0; var whirl := 0.0; var heading := Vector3(0, 0, 1); var target: Node3D; var froze := 0.0; var crack := {}; var stones := []; var bits := []; var told := 0
static var G := {}
func _init(p: Player) -> void: h = p; top_level = true; pose = copy("end"); from = pose
func copy(n: String) -> Dictionary: return (P[n] as Dictionary).duplicate()
static func grid(nx: int, ny: int) -> ArrayMesh:
	var key := nx * 1000 + ny; if G.has(key): return G[key]
	var v := PackedVector3Array(); var u := PackedVector2Array(); var ix := PackedInt32Array()
	for j in ny + 1: for i in nx + 1: v.append(Vector3(i, j, 0)); u.append(Vector2(i / float(nx), j / float(ny)))
	for j in ny: for i in nx: var a := j * (nx + 1) + i; ix.append_array([a, a + 1, a + nx + 1, a + 1, a + nx + 2, a + nx + 1])
	var A := []; A.resize(Mesh.ARRAY_MAX); A[Mesh.ARRAY_VERTEX] = v; A[Mesh.ARRAY_TEX_UV] = u; A[Mesh.ARRAY_INDEX] = ix; var m := ArrayMesh.new(); m.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES, A); G[key] = m; return m
func _ready() -> void:
	var q := MultiMesh.new(); q.transform_format = MultiMesh.TRANSFORM_3D; q.mesh = grid(9, 1); q.instance_count = 46; for i in 46: q.set_instance_transform(i, Transform3D.IDENTITY)
	draw = MultiMeshInstance3D.new(); draw.multimesh = q; draw.material_override = Kit.sm("force"); draw.material_override.set_shader_parameter("kind", 4); dress(draw); draw.visible = false
func dress(m: GeometryInstance3D) -> void: m.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF; m.custom_aabb = AABB(Vector3(-9999, -999, -9999), Vector3(19999, 1999, 19999)) if m is MultiMeshInstance3D else AABB(Vector3.ONE * -20, Vector3.ONE * 40); m.physics_interpolation_mode = Node.PHYSICS_INTERPOLATION_MODE_OFF; add_child(m)
func earth(p: Vector3) -> Color: return [Color(.56, .50, .34), Color(.72, .60, .45), Color(.56, .47, .32), Color(.95, .97, 1), Color(.93, .84, .64), Color(.66, .63, .60), Color(.90, .96, 1.0)][clampi(World.under(p.x, p.z), 0, 6)] if not Game.inside else Color(.62, .60, .60)
## one of the shapes of shaders/force, for so long
func put(kind: int, at: Transform3D, size: Vector4, life: float, c: Color, late := 0.0) -> void:
	var m := MeshInstance3D.new(); m.mesh = grid([64, 24, 28, 12, 9, 40][kind], [7, 4, 14, 2, 1, 10][kind]); var s := Kit.sm("force"); s.set_shader_parameter("kind", kind); s.set_shader_parameter("size", size); s.set_shader_parameter("hue", Vector3(c.r, c.g, c.b)); var e := earth(at.origin); s.set_shader_parameter("earth", Vector3(e.r, e.g, e.b)); s.set_shader_parameter("seed", randf()); s.set_shader_parameter("flat_", 1.0 if Game.inside or at.origin.y - World.h(at.origin.x, at.origin.z) > .8 else 0.0); s.render_priority = 5 if kind != 0 else 4
	m.material_override = s; dress(m); m.global_transform = at; m.visible = false; fx.append([m, s, -late, life])
func busy() -> bool: return t >= 0.0
## ---- he gathers his strength
func gather(dt: float, held: bool) -> bool: # true: now it is let go
	if not held:
		var go := k >= READY; if k > 0.0 and not go: stop()
		return go
	if k == 0.0: from = pose.duplicate() if w > .05 else copy("end"); arm = h.arm
	if arm != h.arm: arm = h.arm
	var was := k; k += dt; h.fightt = maxf(h.fightt, 2.0); if was < .16 and k >= .16: Snd.play("spc_charge", -3)
	var u := smoothstep(.12, READY, k); w_to = 1.0 if k > .12 else 0.0; pose = mixed(pose, P[arm], 1.0 - exp(-dt * 9.0)); pose.g += Vector3(sin(clock * 47.0), sin(clock * 53.0 + 1.0), sin(clock * 41.0 + 2.0)) * .0035 * smoothstep(.5, 1.1, k); tip_glow(u)
	if k >= READY and was < READY: rang = true; Snd.play("spc_ready", 1, {"hammer": .74, "axe": .84, "staff": .92}.get(arm, 1.0)); Game.rumble(.35, .09); glint()
	elif k > READY and fmod(k, .62) < dt: glint(.55)
	if k > .2 and randf() < dt * 26.0 and not air_(): var a := randf() * TAU; var o := Vector3(cos(a), 0, sin(a)); Game.fx.put(0, h.global_position + o * randf_range(1.5, 2.4) + Vector3(0, .12, 0), -o * randf_range(2.0, 3.4) + Vector3(0, .25, 0), .22, .62, .55, Color(earth(h.global_position), .30), -.2, 1.0, 1.2)
	return false
func stop() -> void: k = 0.0; w_to = 0.0 if t < 0.0 else w_to; h.body.glow = Color.BLACK; rang = false
func tip_glow(u: float) -> void: var c: Color = HUE[arm]; h.body.glow = c * .10 * u * (1.0 + .5 * sin(clock * 22.0) * float(k > READY))
func tip() -> Vector3: var b := h.body.blade(); return b[1] if b.size() == 2 else h.global_position + Vector3(0, 1.3, 0)
func glint(s := 1.0) -> void: var p := tip(); Game.fx.put(10, p, Vector3.ZERO, 1.5 * s, .2, .30, HUE[arm]); Game.fx.put(10, p, Vector3.ZERO, .7 * s, .1, .42, Color(1, 1, .95))
func air_() -> bool: return h.st == "air" or h.st == "attack" and air
static func mixed(a: Dictionary, b: Dictionary, f: float) -> Dictionary:
	var o := {}
	for n in b:
		if n == "d": o.d = (a.d as Vector3).slerp(b.d, f) if absf((a.d as Vector3).dot(b.d)) < .995 else b.d
		elif n == "l": o.l = b.l if b.l > 8.0 or a.l > 8.0 else lerpf(a.l, b.l, f)
		else: o[n] = lerp(a[n], b[n], f)
	return o
## ---- and lets it go
func begin(in_air: bool) -> void:
	k = 0.0; t = 0.0; seg = 0; chase_ = 0.0; did.clear(); hits = []; hits2 = []; air = in_air; arm = h.arm; from = pose.duplicate(); w_to = 1.0; fell = 0.0; whirl = 0.0; h.body.glow = Color.BLACK; h.wind = maxf(0.0, h.wind - .12); h.swings += 1; h.fightt = 5.0; h.inv = maxf(h.inv, {"staff": 1.15, "axe": .55, "blade": .70, "spear": .40, "hammer": .80, "tide": .90}[arm]); heading = Vector3(sin(h.face), 0, cos(h.face)); rang = false
	target = h.tide.pick(46.0) if arm == "tide" else h.sky_foe(24.0) if air else Game.nearest_foe(h.global_position, 11.0 if arm in ["blade", "spear"] else 6.0, h.face)
	if target and is_instance_valid(target): var d := (h.heart_of(target) - h.global_position - Vector3(0, .9, 0)) if air else target.global_position - h.global_position; if not air: d.y = 0.0; if d.length() > .3: heading = d.normalized(); h.face = atan2(d.x, d.z)
	Snd.play("vo_attack_%d" % (1 + randi() % 4), -3, .94); Snd.play("spc_%s_go" % arm, 1); Game.rumble(.5, .12); did.p0 = h.global_position
	if told < 1: told += 1
func once(n: String) -> bool:
	if did.has(n): return false
	did[n] = 1; return true
## moves him and does the harm; true while it lasts
func step(dt: float) -> bool:
	t += dt; var T: Array = TIMES[arm]; var t0 := 0.0; var i := 0; while i < T.size() and t > T[i][0]: t0 = T[i][0]; i += 1
	if i != seg: from = copy(T[mini(i, T.size()) - 1][1]); seg = i
	if i >= T.size(): finish(); return false
	var f := clampf((t - t0) / (T[i][0] - t0), 0.0, 1.0); var q := pow(f, T[i][2]) if T[i][2] > 1.0 else 1.0 - pow(1.0 - f, 1.0 / T[i][2]) if T[i][2] < 1.0 else f; pose = mixed(from, P[T[i][1]], q); var v := Vector3.ZERO; var p := h.global_position; call(arm, dt)
	return t >= 0.0
func finish() -> void: t = -1.0; w_to = 0.0; whirl = 0.0; fell = 0.0
func move(v: Vector3) -> void: h.velocity = v; h.move_and_slide()
func settle(dt: float) -> void: move(Vector3(h.velocity.x * exp(-dt * 12.0), -7.0 if not air else maxf(h.velocity.y - 14.0 * dt, -12.0), h.velocity.z * exp(-dt * 12.0)))
func power() -> float: return Player.ARMS[arm][2] * (2.0 if h.boost > 0.0 else 1.0)
func foot() -> Vector3: var p := h.global_position; return p
## in the air the foe flies on: he turns after him, and the clock waits a little until he is there
var chase_ := 0.0
func after(dt: float, hold: float, d: float) -> void:
	if not air or not target or not is_instance_valid(target) or not target.alive(): return
	var q := h.heart_of(target) - h.global_position - Vector3(0, .9, 0); if q.length() > .5 and q.length() < 40.0: heading = q.normalized(); h.face = lerp_angle(h.face, atan2(q.x, q.z), 1 - exp(-dt * 20))
	if t > hold and not near(d) and chase_ < .42: chase_ += dt; t = hold
func staff(dt: float) -> void:
	var p := h.global_position; after(dt, .70, 2.6)
	if t < .74: # round and round; what is near is drawn in and beaten again and again
		whirl = -TAU * 3.0 * smoothstep(0.0, .78, t) ; var up := 2.4 * (1.0 - t / .5) if t < .5 else -2.6; move(Vector3(h.velocity.x * .9, up, h.velocity.z * .9) + wishv() * .35 if not air else heading * (26.0 if target and not near(1.6) else 1.0) + Vector3(0, .6, 0))
		if once("w"): put(5, Transform3D(Basis(), ground(p)), Vector4(2.5, 3.4, 0, .9), 1.0, HUE.staff); put(5, Transform3D(Basis(Vector3.UP, 2.0), ground(p)), Vector4(1.6, 2.6, 0, .9), .9, HUE.staff)
		var b := int(t / .17); if b > int(did.get("b", -1)): did.b = b; Game.strike(h, p + Vector3(0, .9, 0), 3.1, .55 * power(), [], false); Game.stir(p + Vector3(0, .5, 0), 3.4); pull(p, 5.0)
		for j in 2: var a := randf() * TAU; var o := Vector3(cos(a), 0, sin(a)); Game.fx.put(4 if World.under(p.x, p.z) in [0, 2] and randf() < .5 else 0, ground(p) + o * randf_range(1.0, 2.3) + Vector3(0, .15, 0), o.cross(Vector3.UP) * 7.0 + Vector3(0, randf_range(1.5, 4.5), 0), .12 if randf() < .5 else .5, .9, randf_range(.5, .9), Color(earth(p), .36) if randf() < .5 else Color(.45, .62, .30), -1.0, randf_range(-5, 5), 1.4)
	elif t < .98: whirl = -TAU * 3.0; move(Vector3(0, (5.0 if t < .84 else -16.0) if not air else 0.0, 0))
	else:
		settle(dt); whirl = 0.0
		if once("hit"): var g := ground(p) + heading * .42; blow(g, 1.0); put(0, Transform3D(Basis(), g), Vector4(7.5, 1.5, 0, .85), .95, HUE.staff); put(0, Transform3D(Basis(), g), Vector4(4.6, .8, 0, .7), .8, HUE.staff, .10); Game.strike(h, g + Vector3(0, .6, 0), 5.6, 2.6 * power(), hits, true); throw_(g, 5.6, 9.0)
func tide(dt: float) -> void: # he holds it up, the water rises about him; then he points, and it goes
	if air: move(Vector3(0, 1.2 * (1.0 - t), 0))
	else: settle(dt)
	if t > .12 and once("go"): h.tide.surge(heading)
func axe(dt: float) -> void:
	if t > .10 and t < .40: move(heading * (9.5 if not air else 20.0) * (1.0 if not near(1.9) else .1) + Vector3(0, 9.4 * (1.0 - (t - .10) / .17) if not air else 2.0, 0))
	elif t <= .10: settle(dt)
	elif not landed(dt): return
	else:
		settle(dt)
		if once("hit"):
			var p := h.global_position; var g := ground(p) + heading * 1.15; arc_(heading, 2.4, .30); blow(g, 1.15); tear(g, flat(heading)); Game.strike(h, g + Vector3(0, .6, 0), 2.5, 3.0 * power(), hits, true)
func blade(dt: float) -> void:
	if t < .21: after(dt, .19, .6)
	var p := h.global_position; var f := heading
	if t < .06: settle(dt)
	elif t < .21:
		if once("go"): did.a = p; h.body.veil = .0; Game.slow(.5, .05)
		move(f * 58.0 + Vector3(0, -3.0 if not air else 0.0, 0)); Game.stir(p, 2.0); ghost()
		for g in Game.foes + Game.wild: if is_instance_valid(g) and g.alive() and not hits2.has(g): var c: Vector3 = g.heart(p + Vector3(0, 1, 0)) if g is Brother and g.u else h.heart_of(g); if c.distance_to(p + Vector3(0, .9, 0)) < 2.5 + g.rad: hits2.append(g)
		Game.strike(h, p + Vector3(0, .9, 0), 1.9, .4 * power(), hits, false)
	else:
		settle(dt); if once("trail"): var a: Vector3 = did.get("a", p) + Vector3(0, 1.0, 0); var b := p + Vector3(0, 1.0, 0); var m := (a + b) * .5; put(3, line(m, b - a), Vector4(a.distance_to(b) * .62, .055, 0, .9), .42, HUE.blade)
		if t > .58 and once("cut"):
			Snd.play("spc_blade_hit", 2); var a: Vector3 = did.get("a", p); var L := [] ; for g in hits2: if is_instance_valid(g): L.append(h.heart_of(g))
			if L.is_empty(): L = [a.lerp(p, .5) + Vector3(0, 1.0, 0)]
			for c in L: for j in 6: var d := Vector3(randf_range(-1, 1), randf_range(-.8, .8), randf_range(-1, 1)).normalized(); put(3, line(c + Game.fx.rv(.35), d), Vector4(randf_range(1.5, 2.5), .055 if j < 5 else .11, 0, 1.0), .30 if j < 5 else .46, HUE.blade, .045 * j if j < 5 else .25)
			did.c = L
		if t > .80 and once("end"):
			for g in hits2.duplicate(): if is_instance_valid(g) and g.alive(): g.hurt(4.2 * power() * Game.power(), did.get("a", p), true); var c := h.heart_of(g); Game.fx.hit(c, HUE.blade, 1.7, f); Snd.at("sfx_hit_%d" % (1 + randi() % 3), c, 2, .86)
			if hits2.size(): Game.shake(.35); Game.stop(.10); Game.rumble(.9, .16)
func spear(dt: float) -> void:
	if t < .20: after(dt, .18, 1.2)
	var p := h.global_position; var f := heading
	if t < .03: settle(dt)
	elif t < .20:
		if once("go"):
			var m := p + Vector3(0, 1.15, 0) + f * .8; put(2, Transform3D(Basis.looking_at(-f, Vector3.UP), m), Vector4(1.05, 0, 13.0, .55), .50, HUE.spear); put(2, Transform3D(Basis.looking_at(-f, Vector3.UP), m), Vector4(.30, 0, 15.0, .9), .34, HUE.spear); Game.shake(.30); Game.slow(.35, .05); did.m = m
			for j in 3: put(0, Transform3D(Basis(Quaternion(Vector3.UP, f)), m + f * (1.6 + j * 2.6)), Vector4(1.5 - j * .28, .16, 0, .55), .36, HUE.spear, .03 + j * .045)
		move(f * (44.0 if not near(1.6) else 4.0) + Vector3(0, -3.0 if not air else 0.0, 0)); Game.stir(p, 2.4)
	else: settle(dt)
	if did.has("m"): # the thrust runs on ahead of the point
		var far := minf(13.0, (t - .03) * 70.0); var n := int(far / 1.5); var k0: int = did.get("n", 0)
		for j in range(k0, n):
			var c: Vector3 = did.m + f * (j + .5) * 1.5; var b := hits.size(); Game.strike(h, c, 1.15, 3.9 * power(), hits, true); did.n = j + 1; if j % 2: Game.stir(c - Vector3(0, .6, 0), 2.0)
			if hits.any(func(x): return not did.has("boom") and x is Node3D and x in Game.foes + Game.wild) and once("boom"): Snd.play("spc_spear_hit", 2); Game.fx.put(8, c, Vector3.ZERO, 1.6, 3.6, .26, HUE.spear); put(2, Transform3D(Basis.looking_at(-f, Vector3.UP), c), Vector4(1.5, 0, 5.0, .8), .5, HUE.spear); for i in 16: Game.fx.put(3, c, (f * 1.6 + Game.fx.rv(.7)).normalized() * randf_range(7, 16), .11, .03, randf_range(.2, .45), HUE.spear, 5, 0, 2.5)
			if not air and j > 0 and randf() < .8: var g := ground(c); if c.y - g.y < 2.5: Game.fx.put(0, g + Vector3(0, .15, 0), f.cross(Vector3.UP) * (3.0 if randf() < .5 else -3.0) + f * 3.0, .35, 1.3, .55, Color(earth(g), .36), -.2, 0, 2.2)
func hammer(dt: float) -> void:
	if t < .44:
		whirl = -TAU * 2.0 * pow(t / .44, 1.5); move(wishv() * .3 + Vector3(0, -3.0 if not air else 0.0, 0) + (heading * 3.0 if not near(2.2) else Vector3.ZERO)); if int(t * 60) % 4 == 0: Game.stir(h.global_position, 2.6)
	elif t < .64: whirl = -TAU * 2.0; move(heading * (5.0 if not near(2.0) else .0) + Vector3(0, 13.0 * (1.0 - (t - .44) / .17) if not air else 4.0, 0))
	elif not landed(dt): return
	else:
		settle(dt)
		if once("hit"):
			var p := h.global_position; var g := ground(p) + heading * 1.1; arc_(heading, 2.7, .34); blow(g, 1.9); put(0, Transform3D(Basis(), g), Vector4(6.5, 2.6, 0, 1.0), 1.0, HUE.hammer); put(0, Transform3D(Basis(), g), Vector4(11.5, 1.3, 0, .8), 1.15, HUE.hammer, .34); ring_of_stone(g, 2.1, 9, .9); Game.strike(h, g + Vector3(0, .6, 0), 4.0, 4.6 * power(), hits, true); throw_(g, 4.0, 11.0); did.g = g
		if t > 1.08 and did.has("g") and once("second"): var g: Vector3 = did.g; Game.shake(.35); Game.rumble(.6, .2); Game.strike(h, g + Vector3(0, .6, 0), 8.0, 1.3 * power(), hits2, true); throw_(g, 8.0, 7.0); ring_of_stone(g, 4.2, 12, .5)
## ---- what they share
func wishv() -> Vector3: return h.wish() * 8.0
func flat(v: Vector3) -> Vector3: v.y = 0.0; return v.normalized() if v.length() > .1 else Vector3(sin(h.face), 0, cos(h.face))
func near(d: float) -> bool: return target != null and is_instance_valid(target) and (h.heart_of(target) if air else Vector3(target.global_position.x, h.global_position.y, target.global_position.z)).distance_to(h.global_position + (Vector3(0, .9, 0) if air else Vector3.ZERO)) < d + target.rad
func ground(p: Vector3) -> Vector3: var r := h.ray(p + Vector3(0, .6, 0), p - Vector3(0, 30.0, 0), 1); return r.position if r else Vector3(p.x, maxf(World.h(p.x, p.z), Game.sea_at(p)), p.z)
func line(c: Vector3, d: Vector3) -> Transform3D: d = d.normalized(); var s := d.cross(Vector3.UP if absf(d.y) < .9 else Vector3.RIGHT).normalized(); return Transform3D(Basis(d, s, d.cross(s)), c)
## coming down with all his weight: the clock of the blow waits for the ground, or for the foe he falls on
func landed(dt: float) -> bool:
	if did.has("down"): return true
	var hold: float = {"axe": .50, "hammer": .72}[arm]
	if h.is_on_floor() and t >= hold - .02: did.down = 1; return true
	if air and target and near(1.8) and t > .3: did.down = 1; did.sky = 1; sky_blow(h.heart_of(target)); return true
	var d := heading if air and target and is_instance_valid(target) else Vector3(0, -1, 0); if air and target and is_instance_valid(target): d = (h.heart_of(target) - h.global_position - Vector3(0, .9, 0)).normalized(); heading = d; h.face = atan2(d.x, d.z)
	fell += dt; move(d * 46.0 if air and target else Vector3(heading.x * 3.0, -44.0 if air else -26.0, heading.z * 3.0)); if t > hold: t = hold
	if h.is_on_floor(): did.down = 1; return true
	if fell > 2.6 or h.global_position.y < Game.sea_at(h.global_position) - .3: finish(); h.go("air")
	return false
func sky_blow(c: Vector3) -> void: # in the air there is no ground to split: the air itself takes the blow
	once("hit"); once("second"); arc_(heading, 2.6, .34); Snd.play("spc_%s_hit" % arm, 1, 1.12); Game.shake(.5); Game.stop(.12); Game.rumble(1.0, .2); put(0, Transform3D(Basis(), c), Vector4(6.0, .8, 0, .8), .7, HUE[arm]); put(0, Transform3D(Basis(Vector3(1, 0, .3).normalized(), 1.2), c), Vector4(5.0, .6, 0, .7), .6, HUE[arm]); Game.fx.put(8, c, Vector3.ZERO, 2.0, 4.5, .28, HUE[arm]); Game.strike(h, c, 3.2, 4.4 * power(), hits, true); h.velocity = Vector3(0, 7.0, 0) - flat(heading) * 3.0; h.move_and_slide()
func blow(g: Vector3, s: float) -> void:
	if Game.main.wrath: Game.main.wrath.breach(g)
	Snd.play("spc_%s_hit" % arm, 2); Game.shake(.34 + .24 * s); Game.rumble(1.0, .16 + .1 * s); Game.stop(.07 + .03 * s); Touchdown.strike(g, minf(1.0, .5 + .3 * s), 1.6 + 1.5 * s); debris(g, s); push_ = 1.0
var push_ := 0.0
func debris(g: Vector3, s: float) -> void: # earth, stones and sparks of steel on rock, thrown up and out
	var e := earth(g); Game.fx.put(10, g + Vector3(0, .25, 0), Vector3.ZERO, 2.2 * s, .4, .10, Color(1, .95, .82))
	for j in int(16 * s): Game.fx.put(3, g + Vector3(0, .1, 0), (Game.fx.rv(1.0) + Vector3(0, .9, 0) + flat(heading) * .5).normalized() * randf_range(6, 15) * (.7 + .3 * s), .09, .02, randf_range(.18, .42), Color(1, .84, .5), 16, 0, 2.2)
	for j in int(20 * s): var a := randf() * TAU; var o := Vector3(cos(a), 0, sin(a)); Game.fx.put(5, g + o * .3, o * randf_range(1.5, 6.5) * (.7 + .3 * s) + Vector3(0, randf_range(4, 10) * (.7 + .3 * s), 0), randf_range(.07, .26) * (.7 + .3 * s), .05, randf_range(.7, 1.4), Color(.55, .49, .44) * randf_range(.7, 1.1), 16, randf_range(-9, 9), .3)
	if s > 1.05:
		for j in int(6 * s): var a := randf() * TAU; var o := Vector3(cos(a), 0, sin(a)); fling(g + o * .5 + Vector3(0, .2, 0), o * randf_range(1.5, 5.0) + Vector3(0, randf_range(5.0, 10.0), 0), randf_range(.18, .52))
	for j in int(12 * s): var a := randf() * TAU; var o := Vector3(cos(a), 0, sin(a)); Game.fx.put(0, g + o * .4 + Vector3(0, .2, 0), o * randf_range(.6, 2.4) * s + Vector3(0, randf_range(2.5, 7.0) * s, 0), .5 * s, 2.1 * s, randf_range(.7, 1.3), Color(e, .40), 1.0, randf_range(-1, 1), 2.6)
func arc_(f: Vector3, r: float, life: float) -> void: var g := flat(f); var s := g.cross(Vector3.UP).normalized(); var b := Basis(g, Vector3.UP, s); put(1, Transform3D(b * Basis(Vector3(0, 0, 1), -.55), h.global_position + Vector3(0, 1.0, 0) + g * .25), Vector4(r, r * .30, 1.45, .9), life, HUE[arm])
func ghost() -> void: for j in 2: Game.fx.put(3, h.global_position + Vector3(0, randf_range(.3, 1.5), 0) + Game.fx.rv(.3), -heading * randf_range(4, 9), .10, .02, randf_range(.18, .32), HUE.blade, 0, 0, 2)
func pull(c: Vector3, r: float) -> void:
	for f in Game.foes: if is_instance_valid(f) and f.alive() and not (f is Brother or f is Warden or f is Maestro) and "velocity" in f: var d: Vector3 = c - f.global_position; d.y = 0; if d.length() < r and d.length() > 1.2: f.velocity += d.normalized() * 5.0
func throw_(c: Vector3, r: float, v: float) -> void:
	Game.stir(c + Vector3(0, .4, 0), r)
	for f in Game.foes: if is_instance_valid(f) and f.alive() and not (f is Brother or f is Warden or f is Maestro) and "velocity" in f: var d: Vector3 = f.global_position - c; d.y = 0; if d.length() < r + f.rad: f.velocity += d.normalized() * v + Vector3(0, v * .45, 0)
## the earth splits, slab after slab stands up beside the tear, and sinks back after a while
func tear(g: Vector3, d: Vector3) -> void:
	var L := 13.0; var s := d.cross(Vector3.UP).normalized(); var n := 0
	while n < 13: # only so far as there is ground at about his height
		var q := g + d * (n + 1.0); if Game.inside or absf(World.h(q.x, q.z) - World.h(q.x - d.x, q.z - d.z)) > .8 or World.h(q.x, q.z) < Game.sea_at(q) + .05: break
		n += 1
	L = float(n); if L < 2.0 or g.y - World.h(g.x, g.z) > .5: crack = {}; ring_of_stone(g, 1.6, 6, .5); return
	var W := 1.25; var NX := n * 3; var v := PackedVector3Array(); var u := PackedVector2Array(); var ix := PackedInt32Array(); var o := g - d * .4
	for i in NX + 1: for j in 7: var q := o + d * (L * i / NX) + s * ((j / 6.0 - .5) * 2.0 * W); v.append(Vector3(q.x - g.x, World.h(q.x, q.z) - g.y + .04, q.z - g.z)); u.append(Vector2(i / float(NX), j / 6.0))
	for i in NX: for j in 6: var a := i * 7 + j; ix.append_array([a, a + 1, a + 7, a + 1, a + 8, a + 7])
	var A := []; A.resize(Mesh.ARRAY_MAX); A[Mesh.ARRAY_VERTEX] = v; A[Mesh.ARRAY_TEX_UV] = u; A[Mesh.ARRAY_INDEX] = ix; var me := ArrayMesh.new(); me.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES, A); var m := MeshInstance3D.new(); m.mesh = me; var mt := Kit.sm("fissure"); mt.set_shader_parameter("seed", randf()); mt.set_shader_parameter("wide", W); mt.set_shader_parameter("long_", L); mt.render_priority = 1; m.material_override = mt; m.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF; Game.main.add_child(m); m.global_position = g; var tw := m.create_tween(); tw.tween_method(func(x: float) -> void: mt.set_shader_parameter("age", x), 0.0, 8.6, 8.6); tw.tween_callback(m.queue_free)
	crack = {"m": mt, "g": g, "d": d, "s": s, "L": L, "t": 0.0, "n": 0, "seen": hits.duplicate(), "pw": power()}
func tearing(dt: float) -> void:
	if crack.is_empty(): return
	crack.t += dt; var x: float = minf(1.0, crack.t / .42); (crack.m as ShaderMaterial).set_shader_parameter("front", x); var n := int(x * crack.L / .75)
	while crack.n < n:
		crack.n += 1; var a: float = crack.n * .75; var p: Vector3 = crack.g + crack.d * a; p.y = World.h(p.x, p.z); var sd := 1.0 if crack.n % 2 else -1.0; var big := lerpf(1.0, .55, a / crack.L) * randf_range(.75, 1.15); stone(p + crack.s * sd * randf_range(.35, .75), (crack.s * sd * .9 + crack.d * .5), .46 * big, .02)
		if crack.n % 2 == 0: Game.strike(h, p + Vector3(0, .7, 0), 1.5, 2.6 * crack.pw, crack.seen, true); Game.shake(.24); Game.stir(p, 2.2)
		for j in 3: Game.fx.put(5, p, crack.s * randf_range(-3, 3) + Vector3(0, randf_range(4, 9), 0) + crack.d * 2.0, randf_range(.08, .26), .05, randf_range(.6, 1.1), Color(.56, .50, .45), 15, randf_range(-9, 9), .3)
		for j in 2: Game.fx.put(0, p + Game.fx.rv(.3), crack.s * randf_range(-2.4, 2.4) + Vector3(0, randf_range(1.0, 3.4), 0), .45, 1.7, randf_range(.6, 1.1), Color(earth(p), .5), .4, randf_range(-1, 1), 2.2)
	if x >= 1.0: crack = {}
func ring_of_stone(g: Vector3, r: float, n: int, s: float) -> void:
	var off := randf()
	for i in n:
		var a := (i + off) * TAU / n + randf_range(-.15, .15); var o := Vector3(cos(a), 0, sin(a)); var p := g + o * r * randf_range(.88, 1.12); if not Game.inside: p.y = World.h(p.x, p.z); if absf(p.y - g.y) > 1.5: continue
		stone(p, o * .95, .46 * s * randf_range(.7, 1.2), randf() * .05); for j in 2: Game.fx.put(5, p, o * randf_range(1, 5) + Vector3(0, randf_range(4, 10), 0), randf_range(.08, .30) * s, .05, randf_range(.7, 1.3), Color(.56, .50, .45), 15, randf_range(-9, 9), .3)
## a broken piece of the ground: uneven, sharp at the top, earth still clinging to its foot
static var shards: Array = []
static func shard(seed_: int) -> ArrayMesh:
	var r := RandomNumberGenerator.new(); r.seed = seed_; var n := 6 + seed_ % 3; var H := [-.35, .0, .42, .74, 1.0]; var R := [1.0, .98, .84, .55, .16]; var P := []; var ang := []; var cut := Vector2(r.randf_range(-.5, .5), r.randf_range(-.5, .5)); var sk := Vector2(r.randf_range(-.18, .18), r.randf_range(-.18, .18)); for i in n: ang.append((i + r.randf_range(-.28, .28)) * TAU / n)
	for k in 5:
		var q := []; for i in n: var rr: float = R[k] * r.randf_range(.66, 1.20) * .34; var x := cos(ang[i]) * rr * 1.25; var z := sin(ang[i]) * rr * .8; q.append(Vector3(x + sk.x * H[k], H[k] * (1.0 + (cut.x * x + cut.y * z) * 1.5 * float(k > 1)) + r.randf_range(-.05, .05) * float(k > 0), z + sk.y * H[k]))
		P.append(q)
	var t := SurfaceTool.new(); t.begin(Mesh.PRIMITIVE_TRIANGLES); var tri := func(a: Vector3, b: Vector3, c: Vector3) -> void:
		var m := (b - a).cross(c - a).normalized(); if m.dot((a + b + c) / 3.0 - Vector3(sk.x * .3, .3, sk.y * .3)) < 0.0: m = -m; var w := b; b = c; c = w
		for v in [a, c, b]: var e := smoothstep(.34, .02, v.y + r.randf_range(-.06, .06)); t.set_normal(m); t.set_uv2(Vector2(17, 0)); t.set_color(Color(.92, .86, .78).lerp(Color(.42, .30, .20), e * .85) * r.randf_range(.9, 1.06) * Color(1, 1, 1, 0)); t.add_vertex(v)
	for k in 4: for i in n: var i2 := (i + 1) % n; tri.call(P[k][i], P[k][i2], P[k + 1][i2]); tri.call(P[k][i], P[k + 1][i2], P[k + 1][i])
	for i in range(1, n - 1): tri.call(P[4][0], P[4][i], P[4][i + 1])
	return t.commit()
func stone(p: Vector3, lean: Vector3, s: float, late: float) -> void:
	if shards.is_empty(): for i in 6: shards.append(shard(11 + i * 7))
	s *= 3.0; var m := MeshInstance3D.new(); m.mesh = shards[randi() % 6]; m.material_override = Kit.solid; var up := (Vector3.UP + lean * randf_range(.45, .95)).normalized(); var b := Basis(Quaternion(Vector3.UP, up)) * Basis(Vector3.UP, randf() * TAU); m.transform = Transform3D(b.scaled_local(Vector3(s * randf_range(.75, 1.2), s * randf_range(.8, 1.25), s * randf_range(.75, 1.1))), p); m.physics_interpolation_mode = Node.PHYSICS_INTERPOLATION_MODE_OFF; m.visible = false; Game.main.add_child(m); stones.append([m, p, up, s * 1.15, -late, randf_range(2.6, 3.6)])
	while stones.size() > 60: var q = stones.pop_front(); if is_instance_valid(q[0]): q[0].queue_free()
## pieces of rock thrown up, turning over as they fly; they bounce, roll out and sink away
var chunks := []
func fling(p: Vector3, v: Vector3, s: float) -> void:
	if shards.is_empty():
		for i in 6: shards.append(shard(11 + i * 7))
	var m := MeshInstance3D.new(); m.mesh = shards[randi() % 6]; m.material_override = Kit.solid; m.physics_interpolation_mode = Node.PHYSICS_INTERPOLATION_MODE_OFF; m.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF; Game.main.add_child(m); m.global_position = p; chunks.append([m, p, v, Vector3(randf_range(-1, 1), randf_range(-1, 1), randf_range(-1, 1)).normalized(), randf() * TAU, randf_range(4.0, 11.0), Vector3(s * randf_range(.8, 1.3), s * randf_range(.55, .9), s * randf_range(.8, 1.3)), 0.0, randf_range(2.6, 4.2)])
	while chunks.size() > 48: var q = chunks.pop_front(); if is_instance_valid(q[0]): q[0].queue_free()
func flying(dt: float) -> void:
	for q in chunks.duplicate():
		if not is_instance_valid(q[0]): chunks.erase(q); continue
		q[7] += dt; if q[7] > q[8]: q[0].queue_free(); chunks.erase(q); continue
		q[2].y -= 19.0 * dt; q[1] += q[2] * dt; q[4] += q[5] * dt; var g: float = World.h(q[1].x, q[1].z) if not Game.inside and absf(World.h(q[1].x, q[1].z) - h.global_position.y) < 40.0 else h.global_position.y; var r: float = q[6].y * .30
		if q[1].y < g + r and q[2].y < 0.0: q[1].y = g + r; if q[2].y < -3.0: Game.fx.put(0, q[1], Vector3(0, .8, 0), .3, 1.1 + r * 2.0, .6, Color(earth(q[1]), .30), -.1, 0, 1.5)
		if q[1].y <= g + r + .01: q[2] = Vector3(q[2].x * .55, absf(q[2].y) * .32 if absf(q[2].y) > 1.2 else 0.0, q[2].z * .55); q[5] *= .5
		var sink := smoothstep(q[8] - .7, q[8], q[7]); q[0].global_transform = Transform3D(Basis(q[3], q[4]).scaled_local(q[6]), q[1] - Vector3(0, sink * (r * 2.5 + .2), 0))
func _physics_process(dt: float) -> void: w = move_toward(w, w_to, dt * (10.0 if w_to > w else 4.5))
func _process(dt: float) -> void:
	clock += dt; run_ += dt * (1.0 + .8 * smoothstep(0.0, READY, k)); push_ = move_toward(push_, 0.0, dt * 2.2); tearing(dt); flying(dt)
	for q in fx.duplicate():
		q[2] += dt; var a: float = q[2] / q[3]; if a >= 1.0: q[0].queue_free(); fx.erase(q); continue
		q[0].visible = a >= 0.0; q[1].set_shader_parameter("age", maxf(a, 0.0)); q[1].set_shader_parameter("run", run_)
	for q in stones.duplicate():
		if not is_instance_valid(q[0]): stones.erase(q); continue
		q[4] += dt; var a: float = q[4]; if a > q[5] + 1.2: q[0].queue_free(); stones.erase(q); continue
		var u := 1.0 - pow(1.0 - clampf(a / .13, 0.0, 1.0), 3.0); var sink := smoothstep(q[5], q[5] + 1.2, a); q[0].visible = a >= 0.0; q[0].global_position = q[1] - q[2] * q[3] * (1.02 - .92 * u - .10 * u * sin(minf(a * 24.0, PI * 2.0)) * exp(-a * 9.0) + .62 * sink)
	var g := smoothstep(.12, READY, k) if k > 0.0 else 0.0; draw.visible = g > .01
	if draw.visible: var s: ShaderMaterial = draw.material_override; var p := tip().lerp(h.get_global_transform_interpolated().origin + Vector3(0, 1.05, 0), .55); s.set_shader_parameter("mid", p); s.set_shader_parameter("run", run_); s.set_shader_parameter("size", Vector4(0, 0, 0, g * .8)); var c: Color = HUE[arm]; s.set_shader_parameter("hue", Vector3(c.r, c.g, c.b))

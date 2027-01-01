class_name HelixPlay extends Node3D
## Asa plays: the Helix unfolds from the band on his wrist, its straps close over his shoulders and round his waist, it stands against him, and he plays it as one plays a piano.
## Everything is laid out in his own space (z ahead of him, x to his left). The keys read A T C G from where the player looks.
const KEYX := [-.078, -.052, .052, .078]; const WHO := [["R", "middle"], ["R", "index"], ["L", "index"], ["L", "middle"]]; const F := ["thumb", "index", "middle", "ring", "pinky"]; const REST := Vector3(0, .90, .275); const LEAN := .16
var body: Body; var on := 0.0; var want := false; var u := 0.0; var pace := 1.0; var first := true; var strand: MeshInstance3D; var keys := []; var case_: MeshInstance3D; var ivory: MeshInstance3D; var strap: MeshInstance3D; var lows := []; var hold := Node3D.new(); var hand := {}; var H: Dictionary; var pose_ := {}; var gm := []; var pm := []; var lm := []; var sm: ShaderMaterial; var skin: ShaderMaterial; var v := [0.0, 0.0, 0.0, 0.0]; var vv := [0.0, 0.0, 0.0, 0.0]; var hit := [9.0, 9.0, 9.0, 9.0]; var glow := [0.0, 0.0, 0.0, 0.0]; var next := -1; var clock := 0.0; var gaze := Vector2.ZERO; var run := -9.0; var push := 0.0; var side := 0.0; var tip := 0.0; var spin := 0.0; var whirl := 0.0; var close := 0.0; var cast := []; var lampx := OmniLight3D.new(); var tilt := Vector2.ZERO; var far_ := .66; var said := 0
func _init(b: Body) -> void:
	body = b; b.add_child(self); add_child(hold); visible = false; H = JSON.parse_string(FileAccess.get_file_as_string("res://people/hands.json")); sm = Band.gilt(); case_ = Kit.relic("hxcase", "helix", true); hold.add_child(case_); ivory = Kit.relic("hxkeys", "helix", true); hold.add_child(ivory); strap = Kit.relic("hxstrap", "helix", true); add_child(strap); strand = Band.put("strand", sm, hold); strand.position = Vector3(0, .047, -.0655); strand.scale = Vector3.ONE * .62
	var font: Font = load("res://ui/fonts/Cinzel-Bold.ttf")
	for i in 4:
		var c: Color = Game.hud.NC[i]; var m := Band.gilt(); m.set_shader_parameter("tint", c); gm.append(m); keys.append(Band.put("key", m, hold)); var lo := Kit.relic("hxkey", "helix", true); keys[i].add_child(lo); lows.append(lo); var p := Band.gilt(); p.set_shader_parameter("tint", c); pm.append(p); var pl := Band.put("plate", p, hold); pl.position = Vector3(KEYX[i], -.0120, .0725 if absf(KEYX[i]) < .06 else .0695); pl.rotation = Vector3(-.10, signf(KEYX[i]) * .13, 0); keys[i].position = Vector3(KEYX[i], .0160, .0005)
		var t := TextMesh.new(); t.font = font; t.text = Game.hud.NL[i]; t.font_size = 64; t.pixel_size = .000265; t.depth = .0016; t.curve_step = 1.0; var l := MeshInstance3D.new(); l.mesh = t; var lmx := Band.gilt(); lmx.set_shader_parameter("hue", c.lerp(Color.WHITE, .72)); l.material_override = lmx; lm.append(lmx); pl.add_child(l); l.position = Vector3(0, 0, .0017)
	var s: Node = (load("res://people/hands.glb") as PackedScene).instantiate(); var tex: Texture2D
	for n in ["R", "L"]:
		var r: Node3D = s.find_child("rig" + n); r.owner = null; r.get_parent().remove_child(r); add_child(r); var sk: Skeleton3D = r.find_children("*", "Skeleton3D", true, false)[0] if r.find_children("*", "Skeleton3D", true, false) else null; var mi: MeshInstance3D = r.find_children("*", "MeshInstance3D", true, false)[0]; tex = (mi.mesh.surface_get_material(0) as BaseMaterial3D).albedo_texture
		if not skin: skin = Kit.sm("person"); skin.set_shader_parameter("tex", tex); skin.set_shader_parameter("foot", 0.0)
		mi.material_override = skin; mi.extra_cull_margin = .5; var bi := {}
		for f in F: for k in 3: bi[f + str(k)] = sk.find_bone(f + str(k))
		hand[n] = {"r": r, "sk": sk, "b": bi, "base": sk.find_bone("hand")}
	s.free()
	for f in F: # every way a finger can lie, for both hands
		for w in H.pose[f]: for k in 3: var q: Array = H.pose[f][w][k]; pose_["R" + f + w + str(k)] = Quaternion(q[0], q[1], q[2], q[3]).normalized(); pose_["L" + f + w + str(k)] = Quaternion(q[0], -q[1], -q[2], q[3]).normalized()
	add_child(lampx); lampx.omni_range = 1.5; lampx.shadow_enabled = false; lampx.light_energy = 0
func grip(n: String) -> Transform3D: # where a wrist lies on the Helix
	var p: Array = H.wrist.p; var q: Array = H.wrist.q; return Transform3D(Basis(Quaternion(q[0], q[1], q[2], q[3])), Vector3(p[0], p[1], p[2])) if n == "R" else Transform3D(Basis(Quaternion(q[0], -q[1], -q[2], q[3])), Vector3(-p[0], p[1], p[2]))
func open() -> void:
	if want: return
	want = true; pace = 1.0 if first else 1.35; first = false; if on <= 0.0: u = 0.0; said = 0; run = -9; push = 0; side = 0; on = 1.0; visible = true; place(true)
	Snd.play("arm_helix_out", -3, pace ** .5)
func close_() -> void:
	if not want: return
	want = false; u = minf(u, 1.0); pace = 1.5; Snd.play("arm_helix_in", -3)
func ready_() -> bool: return u > .62
func note(i: int) -> void: hit[i] = 0.0; glow[i] = 1.0; run = 0.0; push = minf(1.0, push + .22); side = lerpf(side, -1.0 if i < 2 else 1.0, .5); spin = minf(9.0, spin + 2.4); sm.set_shader_parameter("hue", Game.hud.NC[i]); sing(i)
func sing(i: int) -> void:
	if not visible: return
	var c: Color = Game.hud.NC[i]; var p: Vector3 = keys[i].global_position + hold.global_basis.y * .02; var fx = Game.fx; fx.put(8, p, Vector3.ZERO, .02, .13, .16, c); var m := hold.global_position + hold.global_basis.y * .07
	for k in 6: fx.put(7, p + fx.rv(.008), hold.global_basis.y * randf_range(.10, .26) + fx.rv(.05), .016, .003, randf_range(.7, 1.5), c, -.05, 0, .6)
	for k in 4: var a := k * TAU / 4 + clock * 3.0; fx.put(7, m + Vector3(cos(a), 0, sin(a)) * .03, Vector3(cos(a + 1.3) * .10, .16, sin(a + 1.3) * .10), .018, .004, 1.1, c.lerp(Color.WHITE, .3), -.05, 0, .5)
	fx.put(9, m, Vector3.ZERO, .02, .26, .5, Color(c, .5))
static func ease_back(x: float) -> float: x = clampf(x, 0, 1) - 1.0; return 1.0 + 2.4 * x * x * x + 1.4 * x * x
static func span(a: float, b: float, x: float) -> float: return smoothstep(0.0, 1.0, clampf((x - a) / (b - a), 0, 1))
## the eye: first the band, then round to the front, then nearer while he plays
func shot() -> Array:
	var B := body.global_transform; var k := span(.02, .55, u); var near_ := far_ - .10 * close; var a := B * Vector3(-.38, 1.20, .84); var b := B * (Vector3(side * .05 + sin(clock * .35) * .012, 1.165 + .02 * close + sin(clock * .5) * .006, REST.z + near_ + .08)); var la := B * Vector3(-.08, 1.03, .22); var lb := B * Vector3(side * .012, 1.026 - .020 * close, .20)
	return [a.lerp(b, k), la.lerp(lb, k), 14.0, lerpf(26.0, 35.5 - 3.0 * close, k)]
func _process(dt: float) -> void:
	clock += dt
	if want: u += dt / 1.25 * pace
	elif on > 0.0: u -= dt / .62
	if u <= 0.0 and not want: if on > 0.0: on = 0.0; visible = false; Game.hero.band.open_to = 0.0
	if want: on = 1.0; visible = true
	if on <= 0.0: return
	u = minf(u, 1.0 + 1e3 if want else 1.0); push = maxf(0.0, push - dt * .10); close = lerpf(close, push, 1 - exp(-dt * 1.4)); side = lerpf(side, 0.0, 1 - exp(-dt * .5)); spin = lerpf(spin, .9, 1 - exp(-dt * 1.3)); whirl += spin * dt; run += dt * 1.9
	Game.hero.band.open_to = 1.0 if u < .62 else 0.0; Game.hero.band.hue = Color(.72, .93, 1); sm.set_shader_parameter("run", clampf(run, -.4, 2.0) if run > -5 else -.4); var hum := .05 + .04 * sin(clock * 2.0); var lead := Color(0, 0, 0)
	for i in 4: # the finger, its key, its light
		hit[i] += dt; var t: float = hit[i]; var goal := 0.0
		if t < .15: goal = 1.0
		elif t < .30: goal = -.75
		elif i == next: goal = -.42 - .16 * sin(clock * 5.0)
		else: goal = .05 * sin(clock * 1.7 + i * 2.1) + (-.14 if t < 1.6 else 0.0)
		var stiff := 1900.0 if goal > .5 else 420.0; vv[i] += ((goal - v[i]) * stiff - vv[i] * sqrt(stiff) * 1.75) * dt; v[i] = clampf(v[i] + vv[i] * dt, -1.1, 1.06)
		var up := ease_back((u - .74 - i * .055) / .10); keys[i].position.y = .0160 - .0085 * maxf(0.0, v[i]) - .012 * (1.0 - up); glow[i] = maxf(0.0, glow[i] - dt * 1.5); if want and said == i and u > .76 + i * .055: said = i + 1; glow[i] = .8
		var L: float = glow[i] * glow[i] * 1.5 + hum + (.38 + .30 * sin(clock * 5.0) if i == next else 0.0); gm[i].set_shader_parameter("lit", L); pm[i].set_shader_parameter("heat", 0.0); lm[i].set_shader_parameter("heat", 3.2 + L * 2.0); lead += Game.hud.NC[i] * glow[i]
	var tl: float = maxf(0, v[0]) * -1.0 + maxf(0, v[1]) * -.6 + maxf(0, v[2]) * .6 + maxf(0, v[3]); tilt = tilt.lerp(Vector2(tl, maxf(0, v[0]) + maxf(0, v[1]) + maxf(0, v[2]) + maxf(0, v[3])), 1 - exp(-dt * 14)); place()
	var g := lead.r + lead.g + lead.b; lampx.light_color = (lead / maxf(g, .01)).lerp(Color.WHITE, .3) if g > .05 else Color(.75, .92, 1); lampx.light_energy = minf(g, 1.6) * .55 + .16 * span(.4, .8, u); lampx.position = hold.position + Vector3(0, .10, .10); skin.set_shader_parameter("glow", lead * .10)
	gaze = gaze.lerp(Vector2(side * .12 + .03 * sin(clock * .7), .60 + .03 * sin(clock * 1.1) + .05 * tilt.y), 1 - exp(-dt * 6))
## the Helix itself: out of the band, up in a bow, open
func place(_first := false) -> void:
	var wr := wrist_up(); var k := span(.20, .60, u); var bp: Vector3 = body.global_transform.affine_inverse() * Game.hero.band.global_position if Game.hero.band and is_inside_tree() else wr.origin; var a := bp + Vector3(0, .05, .02); var p := a.lerp(REST, k) + Vector3(0, .10 * sin(k * PI), .03 * sin(k * PI)); var s := lerpf(.04, 1.0, ease_back((u - .16) / .40)) if u > .16 else .04
	hold.visible = u > .15; hold.position = p + Vector3(0, .004 * sin(clock * 1.25) - .0028 * tilt.y, .002 * sin(clock * .8)) * k; hold.basis = Basis.from_euler(Vector3(LEAN - .012 * tilt.y + .010 * sin(clock * .9), (1.0 - k) * TAU * 1.0, .018 * tilt.x * -1.0 + .008 * sin(clock * .6))).scaled(Vector3.ONE * maxf(s, .02)); strand.rotation.y = whirl + (1.0 - k) * 9.0
	var o := ease_back((u - .50) / .26); var heat := (1.0 - span(.3, .8, u)) * .9; for q in [case_, ivory]: q.material_override.set_shader_parameter("heat", heat); q.material_override.set_shader_parameter("hue", Color(.72, .93, 1.0))
	case_.scale = Vector3(lerpf(.34, 1.0, o), 1.0, 1.0); ivory.scale.x = case_.scale.x; for i in 4: keys[i].position.x = KEYX[i] * case_.scale.x; pm[i].set_shader_parameter("heat", heat)
	strap.visible = u > .42; strap.material_override.set_shader_parameter("grow", span(.42, .84, u) if want else span(.30, .72, u)); strap.material_override.set_shader_parameter("heat", (1.0 - span(.6, 1.0, u)) * .5)
func wrist_up() -> Transform3D: return Transform3D(Basis(Vector3(.10, .60, .79).cross(Vector3(.93, .10, .36)).normalized(), Vector3(.10, .60, .79).normalized(), Vector3(.93, .10, .36).normalized()).orthonormalized(), Vector3(-.075, 1.01, .285))
## called after the clip: arms, wrists, fingers. k: from his own space into the bones' space
func pose(P: Poser, sk: Skeleton3D, k: Transform3D, _dt: float) -> void:
	var ki := k.affine_inverse(); var T := {}; var grow := k.basis.get_scale().x
	for n in ["R", "L"]:
		var full := "Right" if n == "R" else "Left"; var hb := sk.get_bone_global_pose(P.ix[full + "Hand"]); var y := (ki.basis * hb.basis.y).normalized(); var bk := (ki.basis * (hb.basis * Vector3(.60 if n == "R" else -.56, 0, .80))).normalized(); bk = (bk - y * bk.dot(y)).normalized(); var from := Transform3D(Basis(bk.cross(y), bk, y), ki * hb.origin); var to: Transform3D = Transform3D(hold.basis.orthonormalized(), hold.position) * grip(n) if u > .60 else Transform3D(Basis.from_euler(Vector3(LEAN, 0, 0)), REST) * grip(n)
		var X: Transform3D
		if n == "R": var a := span(0.0, .26, u); var b := span(.56, .84, u); X = mixt(mixt(from, wrist_up(), a), to, b); X.origin += Vector3(-.045, .020, -.01) * sin(b * PI)
		else: var a := span(.22, .80, u); X = mixt(from, to, a); X.origin += Vector3(.07, .0, .05) * sin(a * PI)
		if u > .84: X = to
		T[n] = X; P.reach(full, k * X.origin, k.basis * Vector3(-.62 if n == "R" else .62, -.78, -.12), 1.0, k.basis * X.basis.y)
		var h: int = P.ix[full + "Hand"]; sk.set_bone_pose_scale(h, Vector3.ONE * .02); hand[n].r.transform = Transform3D(X.basis, ki * sk.get_bone_global_pose(h).origin); fingers(n)
func mixt(a: Transform3D, b: Transform3D, t: float) -> Transform3D: return Transform3D(Basis(a.basis.get_rotation_quaternion().slerp(b.basis.get_rotation_quaternion(), t)), a.origin.lerp(b.origin, t))
func fingers(n: String) -> void:
	var h: Dictionary = hand[n]; var s: Skeleton3D = h.sk; var o := span(.10, .34, u) if n == "R" else span(.25, .6, u); var g := span(.70, .88, u); var iv: float = v[1] if n == "R" else v[2]; var mv: float = v[0] if n == "R" else v[3]; var press := maxf(0.0, maxf(iv, mv))
	for f in F:
		for k in 3:
			var key: String = n + f; var a: Quaternion = pose_[key + "hang" + str(k)].slerp(pose_[key + "open" + str(k)], o); var b: Quaternion = pose_[key + "rest" + str(k)]
			if f == "index" or f == "middle": var x: float = (iv if f == "index" else mv) - (.10 * maxf(0.0, mv if f == "index" else iv)); b = b.slerp(pose_[key + ("press" if x > 0 else "lift") + str(k)], absf(x))
			else: var x := press * .8 + .12 * sin(clock * 1.3 + k + F.find(f)) - (.22 * maxf(0.0, -mv) if f == "ring" else 0.0); b = b.slerp(pose_[key + ("tight" if x > 0 else "loose") + str(k)], minf(1.0, absf(x)))
			s.set_bone_pose_rotation(h.b[f + str(k)], a.slerp(b, g))

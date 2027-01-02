class_name Band extends Node3D
## The band on his right wrist. What he owns lives in it: each thing grows out of it and goes back into it in its own way, with its own voice.
const WAY := {"staff": 0, "axe": 1, "blade": 2, "spear": 3, "hammer": 4, "tide": 5}; const NECK := {"staff": .5, "axe": .47, "blade": .24, "spear": .56, "hammer": .54, "tide": .3}; const OUT := {"staff": .46, "axe": .48, "blade": .40, "spear": .34, "hammer": .62, "tide": .44}; const IN := {"staff": .46, "axe": .34, "blade": .40, "spear": .34, "hammer": .42, "tide": .36}
static var M := {}; const ITEMS := ["staff", "axe", "blade", "spear", "hammer", "tide"]
var body: Body; var cur := ""; var d := 0.0; var going := 1; var mat: ShaderMaterial; var parts := {}; var petals := []; var gems: ShaderMaterial; var stone: ShaderMaterial; var spin := 0.0; var turn := 0.0; var open := 0.0; var open_to := 0.0; var pulse := 0.0; var lit := 0.0; var hue := Color(.6, .9, 1); var snap := false; var fast := false; var wait := 0.0; var clock := 0.0; var lamp := OmniLight3D.new(); var back := false
static func part(n: String) -> Mesh:
	if M.is_empty():
		var s: Node = (load("res://things/helix.glb") as PackedScene).instantiate()
		for q in s.find_children("*", "MeshInstance3D", true, false): M[str(q.name)] = q.mesh
		s.free()
	return M[n]
static func gilt() -> ShaderMaterial: return Kit.sm("gilt")
static func put(n: String, m: Material, to: Node3D) -> MeshInstance3D: var i := MeshInstance3D.new(); i.mesh = part(n); i.material_override = m; i.extra_cull_margin = .2; to.add_child(i); return i
func _init(b: Body) -> void:
	body = b; var at := BoneAttachment3D.new(); at.bone_name = "RightForeArm"; b.sk.add_child(at); at.add_child(self); b.add_child(lamp); lamp.light_energy = 0; lamp.omni_range = 2.6; lamp.shadow_enabled = false; lamp.top_level = true
	gems = gilt(); gems.set_shader_parameter("pick", 0.0); stone = gilt(); var gold := gilt(); parts.band = put("band", gems, self); parts.g1 = put("gear1", gold, self); parts.g2 = put("gear2", gems, self); parts.g3 = put("gear1", gold, self); parts.heart = put("heart", stone, self); parts.g1.position.y = -.0160; parts.g3.position.y = .0160
	for q in [parts.g1, parts.g3]: q.position.y *= .97
	for k in 6: var j := Node3D.new(); add_child(j); j.transform = Transform3D(Basis(Vector3(0, 0, 1), k * TAU / 6), Basis(Vector3(0, 0, 1), k * TAU / 6) * Vector3(0, .0136, .0440)); petals.append(put("petal", gold, j))
func _enter_tree() -> void: var g := 1.0 / body.sk.global_basis.get_scale().y if body.sk.is_inside_tree() else 1.0; transform = Transform3D(Basis(Vector3.UP, .97).scaled(Vector3.ONE * g), Vector3(-.002, .146, -.002) * g)
## w: what should be in his hand now
func hold(w: String, now := false) -> void:
	if now: fast = true
	if now and w and cur == w and going > 0 and d < .5: d = .5
	if w == cur and going > 0: return
	if cur == "": if w: draw(w); return
	if w == cur: going = 1; return
	if going > 0: going = -1; if d > .35: Snd.play("arm_%s_in" % cur, -5, randf_range(.97, 1.03))
	if now and w: put_away(); draw(w)
func draw(w: String) -> void:
	cur = w; d = 0.0; going = 1; snap = false; hue = Game.HUE.get(w, Color.WHITE); body.hold(w); var m := body.held; mat = Kit.sm("arm" if w != "tide" else "tidelance"); var b := m.mesh.get_aabb(); if w == "tide": mat.set_shader_parameter("nrm", load("res://tex/tidelance_n.webp"))
	for q in [["tex", (m.mesh.surface_get_material(0) as BaseMaterial3D).albedo_texture if w != "tide" else load("res://tex/tidelance_c.webp")], ["dye", Vector3(1.55, 1.48, 1.40)], ["outed", 0.0], ["lo", b.position.y], ["hi", b.end.y], ["way", WAY[w]], ["neck", NECK[w]], ["hue", hue]]: mat.set_shader_parameter(q[0], q[1])
	m.material_override = mat; m.extra_cull_margin = 1.5; m.set_meta("rest", m.transform); Snd.play("arm_%s_out" % w, -4, 1.12 if fast else randf_range(.97, 1.03)); spin = 1.0
func put_away() -> void: body.hold(""); cur = ""; d = 0.0; mat = null; pulse = 1.0
func place(m: MeshInstance3D) -> void: # along the arm at first, then it swings into his palm
	var r: Transform3D = m.get_meta("rest"); var g := 1.0 / body.sk.global_basis.get_scale().y; var a := smoothstep(.06, .52, d); var s := r.basis.get_scale().x; m.transform = Transform3D(Basis.from_euler(Vector3(PI * .5 * a, (1.0 - a) * 2.4, 0)).scaled(Vector3.ONE * s), Vector3(0, -.045, .012).lerp(Vector3(0, .09, .03), smoothstep(0.0, .40, d)) * g)
func _process(dt: float) -> void:
	clock += dt; pulse = maxf(0.0, pulse - dt * 3.2)
	if cur:
		var t: float = (OUT if going > 0 else IN)[cur]; if fast: t = minf(t * .42, .20)
		d = clampf(d + going * dt / t, 0.0, 1.0); place(body.held); mat.set_shader_parameter("outed", d); mat.set_shader_parameter("pulse", pulse); sparkle(dt)
		if d >= 1.0 and not snap: snap = true; fast = false; pulse = 1.0; landed()
		if d < .97: snap = false
		if going < 0 and d <= 0.0: var h := hue; put_away(); fast = false; Game.fx.put(8, global_position, Vector3.ZERO, .05, .34, .16, h)
	var busy := cur != "" and d < 1.0 or open_to > 0.0; open = move_toward(open, 1.0 if busy else 0.0, dt * (7.0 if busy else 3.0)); lit = lerpf(lit, 1.0 if busy else .16 if cur else .07, 1 - exp(-dt * 9)); spin = lerpf(spin, 1.0 if busy else 0.0, 1 - exp(-dt * 5)); turn += dt * spin * 13.0
	parts.g1.rotation.y = turn; parts.g2.rotation.y = -turn * .7; parts.g3.rotation.y = turn * 1.3; for k in 6: petals[k].rotation.x = -smoothstep(k * .06, .7 + k * .06, open) * 1.95
	parts.heart.scale = Vector3.ONE * (.86 + .14 * open); stone.set_shader_parameter("tint", Color.WHITE.lerp(hue, minf(1.0, .35 + open))); stone.set_shader_parameter("lit", lit * (1.7 + .3 * sin(clock * 21.0)) + pulse * .8); var n: int = ITEMS.find(cur) if cur else -1; gems.set_shader_parameter("pick", (n + 1) / 10.0 if n >= 0 else 0.0)
	lamp.light_color = hue; lamp.light_energy = (open * .9 + pulse * .7) * (1.0 if visible else 0.0); if lamp.light_energy > .01: lamp.global_position = global_position + Vector3(0, .12, 0)
	lamp.visible = lamp.light_energy > .01
func along(s: float) -> Vector3: var b := body.held.mesh.get_aabb(); return body.held.global_transform * Vector3(0, (b.end.y if s > 0 else -b.position.y) * s * clampf(d * 1.1, 0, 1), 0)
func sparkle(dt: float) -> void: # what flies about while it grows
	if d >= 1.0 or d <= 0.0: return
	wait -= dt; if wait > 0: return
	wait = .018; var p := along(randf_range(-1, 1)); var tip := along(1.0); var o := global_position; var sgn := float(going); var fx = Game.fx
	match cur:
		"staff": var a := clock * 26.0; for k in 2: var q := along(d) + (body.held.global_basis.x.normalized() * cos(a + k * PI) + body.held.global_basis.z.normalized() * sin(a + k * PI)) * .10; fx.put(7, q, (o - q) * (2.0 if going < 0 else .3), .055, .01, .42, [Color(1, .45, .42), Color(.45, .75, 1)][k])
		"axe": fx.put(5, p, fx.rv(1.1) + Vector3(0, .8, 0), .035, .02, .45, Color(.62, .40, .20) * randf_range(.7, 1.2), 7, randf_range(-9, 9), .5); fx.put(3, tip, fx.rv(2.2), .030, .01, .22, hue, 6, 0, 2)
		"blade": fx.put(7, tip, fx.rv(.35) + Vector3(0, .5, 0), .07, .01, .5, Color(1, .62, .25), -.5); fx.put(3, tip, fx.rv(1.6), .028, .01, .3, Color(1, .85, .5), 3, 0, 2)
		"spear": for k in 2: var q := along(randf_range(-1, 1)); fx.put(1, q, (fx.rv(1.2) + Vector3(0, .9, 0)) if going > 0 else (o - q) * 4.0, .045, .015, .4, Color(.70, 1, .95, .9), 7 if going > 0 else 0)
		"tide": for k in 2: var q = along(randf_range(-1, 1)) + fx.rv(.05); fx.put(1, q, (fx.rv(1.6) + Vector3(0, 1.4, 0)) if going > 0 else (o - q) * 4.0, .06, .02, .5, Color(.72, .97, 1, .95), 8 if going > 0 else 0)
		"hammer": fx.put(3, tip + fx.rv(.16), fx.rv(3.0), .034, .01, .2, Color(.75, .85, 1), 3, 0, 1); fx.put(10, tip + fx.rv(.14), fx.rv(.6), .15, .03, .14, Color(.60, .75, 1), 0)
func landed() -> void: # it is whole: a last sign
	var tip := along(1.0); var fx = Game.fx; fx.put(8, tip, Vector3.ZERO, .10, .55, .16, hue)
	match cur:
		"staff": for k in 8: fx.put(7, tip + fx.rv(.10), fx.rv(.4) + Vector3(0, .5, 0), .06, .01, randf_range(.5, .9), hue, -.4)
		"axe": for k in 9: fx.put(3, tip, fx.rv(2.6), .035, .01, .3, hue, 7, 0, 2)
		"blade": fx.put(11, tip, Vector3.ZERO, .35, .02, .28, Color(1, .8, .45)); for k in 6: fx.put(7, along(randf()), Vector3(0, .5, 0), .06, .01, .7, Color(1, .7, .3), -.4)
		"spear": fx.put(9, tip, Vector3.ZERO, .05, .5, .35, Color(.8, 1, 1, .7)); for k in 9: fx.put(1, tip, fx.rv(1.4) + Vector3(0, 1.0, 0), .045, .015, .5, Color(.75, 1, .97, .9), 8)
		"tide": fx.ring(tip, .9); for k in 14: fx.put(1, tip, fx.rv(2.4) + Vector3(0, 1.2, 0), .06, .02, .6, Color(.75, .97, 1, .95), 9)
		"hammer": Game.shake(.10); Game.rumble(.35, .1); fx.dust(body.global_position, 3); for k in 12: fx.put(3, tip + fx.rv(.12), fx.rv(4.0), .04, .01, .24, Color(.75, .85, 1), 3, 0, 1)

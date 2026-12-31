class_name Spell extends Node3D
## Dark arts and wild frost: the circle under the Maestro, and the ice a rimebear strikes out of the ground. The hero has no part in it; what comes to him comes from above (grace.gd).
var tm := 0.0; var span := 3.0; var mats: Array = []; var step: Callable
static func add(p: Vector3, s: float) -> Spell: var n := Spell.new(); n.span = s; Game.main.add_child(n); n.global_position = p; return n
func piece(m: Mesh, sh: String, par := {}) -> MeshInstance3D:
	var i := MeshInstance3D.new(); i.mesh = m; var q := Kit.sm(sh); i.material_override = q; i.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF; i.extra_cull_margin = 4.0; for k in par: q.set_shader_parameter(k, par[k])
	mats.append(q); add_child(i); return i
func _process(dt: float) -> void:
	tm += dt; for m in mats: m.set_shader_parameter("age", tm)
	if step.is_valid(): step.call(self, dt)
	if tm > span: queue_free()
static func seal(p: Vector3, hue: Color, hue2: Color, R := 3.4, s := 3.2) -> Spell:
	var n := add(p, s); var g := PlaneMesh.new(); g.size = Vector2.ONE; g.subdivide_width = 22; g.subdivide_depth = 22; var gy := World.h(p.x, p.z); var i := n.piece(g, "seal", {"span": s, "size": R, "hue": hue, "hue2": hue2, "level": p.y if absf(p.y - gy) > .35 else -999.0}); i.scale = Vector3(R * 2.0, 1, R * 2.0); i.extra_cull_margin = 30.0
	var c := CylinderMesh.new(); c.top_radius = R * .62; c.bottom_radius = R * .46; c.height = 7.0; c.cap_top = false; c.cap_bottom = false; c.radial_segments = 40; var l := n.piece(c, "shaftlight", {"span": s, "hue": hue}); l.position.y = 3.5
	for k in 22: var a := k * TAU / 22.0; Game.fx.put(7, p + Vector3(cos(a), .1, sin(a)) * R * .9, Vector3(-sin(a) * 1.3, randf_range(.5, 1.8), cos(a) * 1.3), .10, .02, randf_range(1.0, 2.4), [hue, hue2][k % 2], -.15, 0, .4)
	return n
## spikes of ice break out of the ground in a ring, stand for a breath, and burst
static func ice(p: Vector3, dir: Vector3) -> void:
	var n := add(p, 2.0); var L := []; for i in 11: var a := i * TAU / 11.0 + randf() * .4; var r := .5 + 1.7 * sqrt((i % 4) / 3.0) + randf() * .3; var q := World.on(p.x + cos(a) * r, p.z + sin(a) * r, -.15); var m := MeshInstance3D.new(); m.mesh = Kit.M["icespire"]; n.add_child(m); m.global_position = q; var o := Vector3(cos(a), 0, sin(a)); m.basis = Basis(Quaternion(Vector3.UP, (Vector3.UP + o * .75 + dir * .25).normalized())) * Basis(Vector3.UP, randf() * TAU); L.append([m, randf_range(.075, .15), r * .05, o])
	for e in L: e[0].material_override = Kit.solid; e[0].scale = Vector3.ONE * .001
	n.step = func(me: Spell, _dt: float) -> void:
		if me.tm > .85 and L:
			for e in L: var c: Vector3 = e[0].global_position + Vector3(0, .6, 0); for k in 6: Game.fx.put(5, c + Game.fx.rv(.35), e[3] * randf_range(1, 4) + Vector3(0, randf_range(2, 5), 0), randf_range(.08, .22), .04, randf_range(.6, 1.1), Color(.72, .95, 1), 11, randf_range(-9, 9), .3)
			for e in L: Game.fx.put(0, e[0].global_position + Vector3(0, .4, 0), e[3] * 1.4 + Vector3(0, .8, 0), .4, 1.6, .9, Color(.90, .98, 1, .7), 0, 0, 1.2); e[0].queue_free()
			L.clear(); Snd.at("sfx_ice", me.global_position, 0, 1.35)
		for e in L: var x := clampf((me.tm - e[2]) / .11, 0, 1) - 1.0; var g: float = maxf(.001, (1.0 + 2.4 * x * x * x + 1.4 * x * x) * e[1]); e[0].basis = e[0].basis.orthonormalized().scaled(Vector3(g * .8, g * 1.35, g * .8))

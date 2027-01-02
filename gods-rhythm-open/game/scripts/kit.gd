class_name Kit
## Every model once, with the paint it wears.
static var M := {}; static var S := {}; static var H := {}; static var solid: ShaderMaterial; static var slim: ShaderMaterial; static var wood: ShaderMaterial; static var wood_s: ShaderMaterial; static var solid_i: ShaderMaterial; static var rock: ShaderMaterial; static var leaf: ShaderMaterial; static var leaf_sub: ShaderMaterial; static var plain := {}
static func sm(f: String) -> ShaderMaterial: var m := ShaderMaterial.new(); m.shader = load("res://shaders/%s.gdshader" % f); return m
static var sculpt: ShaderMaterial
static func start() -> void:
	if solid: return
	solid = sm("paint"); rock = solid; solid_i = solid; slim = sm("slim"); slim.set_shader_parameter("behind", 1.0); for w_ in [solid, slim]: w_.set_shader_parameter("weather", load("res://tex/weather.webp"))
	#
	leaf = sm("leaves"); leaf_sub = sm("leaves"); leaf_sub.set_shader_parameter("under_sea", 1.0)
	for k in ["surf_c", "surf_n", "surf_r"]: for q in [solid, slim]: q.set_shader_parameter({"surf_c": "surf"}.get(k, k), load("res://tex/%s.webp" % k))
	wood = solid.duplicate(); wood_s = slim.duplicate(); for w_ in [wood, wood_s]: w_.set_shader_parameter("tree", 1.0) # bends with its crown
	sculpt = solid.duplicate(); sculpt.set_shader_parameter("sculpt", true); sculpt.set_shader_parameter("moss", .25)
	for m in [leaf, leaf_sub]: m.set_shader_parameter("leaf", load("res://tex/leaves.webp"))
	for f in ["nature", "built", "old", "firs", "boat", "songtree", "stone", "detail"]:
		var s: Node = (load("res://things/%s.glb" % f) as PackedScene).instantiate()
		for n in s.find_children("*", "MeshInstance3D", true, false):
			var me: Mesh = n.mesh
			var nm: String = n.name
			var k := nm.rsplit("_", true, 1)[0] if f == "nature" else ""
			if f in ["boat", "songtree", "stone"]: nm = "the_" + f
			for i in me.get_surface_count():
				var lf: bool = "lea" in str(me.surface_get_material(i).resource_name)
				me.surface_set_material(i, (leaf_sub if k in ["coral", "kelp"] else leaf) if lf else sculpt if f in ["boat", "songtree", "stone"] else (wood_s if nm.ends_with("_0") else wood) if k.rstrip("0123456789") in ["oak", "pine", "snowpine", "palm", "dead"] or f in ["old", "firs"] and nm.get_slice("_", 0).rstrip("0123456789") in ["oak", "pine", "snowpine", "palm"] else solid)
			if f == "detail" and nm.contains("_s"): var sk := nm.rsplit("_s", true, 1)[0]; if not S.has(sk): S[sk] = []
			if f == "detail" and nm.contains("_s"): S[nm.rsplit("_s", true, 1)[0]].append([me, n.position])
			M[nm] = me
		s.free()
	if ResourceLoader.exists("res://things/relief.glb"):
		var s: Node = (load("res://things/relief.glb") as PackedScene).instantiate()
		for n in s.find_children("*", "MeshInstance3D", true, false): var me: Mesh = n.mesh; var nm := str(n.name).rsplit("_rel", true, 1)[0]; me.surface_set_material(0, solid); if not R.has(nm): R[nm] = []
		for n in s.find_children("*", "MeshInstance3D", true, false): R[str(n.name).rsplit("_rel", true, 1)[0]].append([n.mesh, n.position])
		s.free()
	carve()
## old things with real relief (tools/relics.py): the chest, the medallions, crystals, the case of the Helix
static var RM := {}; const LID := Vector3(0, .357, -.275)
static func relic(n: String, kind: String, own := false) -> MeshInstance3D:
	if RM.is_empty():
		var s: Node = (load("res://things/relics.glb") as PackedScene).instantiate()
		for q in s.find_children("*", "MeshInstance3D", true, false): RM[str(q.name)] = q.mesh
		s.free()
	if not RM.has(kind + "_m"): var m := sm("relic"); m.set_shader_parameter("tex", load("res://tex/relic_%s_c.webp" % kind)); m.set_shader_parameter("nrm", load("res://tex/relic_%s_n.webp" % kind)); RM[kind + "_m"] = m
	var o := MeshInstance3D.new(); o.mesh = RM[n]; o.material_override = (RM[kind + "_m"] as ShaderMaterial).duplicate() if own else RM[kind + "_m"]; return o
## a chest: first its lid (it turns on its hinge), then the gold, which is only there once it is open
static func chest(p := Vector3.ZERO, ry := 0.0, s := 1.0) -> MeshInstance3D:
	var c := relic("chest", "chest"); c.transform = Transform3D(Basis(Vector3.UP, ry).scaled(Vector3.ONE * s), p); var l := relic("chestlid", "chest"); l.position = LID; c.add_child(l); var g := relic("chestgold", "chest"); g.visible = false; g.name = "gold"; c.add_child(g); return c
static func unlock(c: Node3D) -> void: # it has not been opened for a very long time
	var g: Node3D = c.get_node_or_null("gold"); if g: g.visible = true
	var l: Node3D = c.get_child(0); var t := l.create_tween(); t.tween_property(l, "rotation:x", -.16, .32).set_trans(Tween.TRANS_SINE); t.tween_property(l, "rotation:x", -1.85, .75).set_trans(Tween.TRANS_BACK).set_ease(Tween.EASE_OUT)
## the stones that stand out of a wall (tools/masonry.py): only close to the eye
static var R := {}
static func clad(o: Node3D, n: String) -> void:
	for e in R.get(n, []): var m := MeshInstance3D.new(); m.mesh = e[0]; m.position = e[1]; m.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF; m.visibility_range_end = lerpf(26.0, 44.0, clampf((Game.quality - .3) / .7, 0, 1)) + e[0].get_aabb().size.length() * .5; m.set_meta("clad", 1); o.add_child(m)
## what is left after a storm, and what lies under the ground: fetched when it is first needed
static func wreck() -> void:
	if M.has("woodlog"): return
	var s: Node = (load("res://things/ruin.glb") as PackedScene).instantiate()
	for n in s.find_children("*", "MeshInstance3D", true, false):
		var me: Mesh = n.mesh; var nm := str(n.name)
		for i in me.get_surface_count(): me.surface_set_material(i, slim if nm.begins_with("in_") else solid)
		if nm.contains("_s"): var k := nm.rsplit("_s", true, 1)[0]; if not S.has(k): S[k] = []
		if nm.contains("_s"): S[nm.rsplit("_s", true, 1)[0]].append([me, n.position])
		M[nm] = me
	s.free()
## the rooms are only fetched when the first door opens
static func rooms() -> void:
	var s: Node = (load("res://things/rooms.glb") as PackedScene).instantiate()
	for n in s.find_children("*", "MeshInstance3D", true, false):
		var me: Mesh = n.mesh
		for i in me.get_surface_count(): me.surface_set_material(i, leaf if "lea" in str(me.surface_get_material(i).resource_name) else slim)
		M[str(n.name)] = me
	s.free()
## what hands and feet meet on the lookout tower: a ladder one can trust, a deck, a railing with a gap where the ladder ends, four legs
static func tower() -> Shape3D:
	var F := PackedVector3Array(); var bx := func(c: Vector3, z: Vector3, rx: float) -> void:
		var m := BoxMesh.new(); m.size = z; var t := Transform3D(Basis(Vector3.RIGHT, rx), c); for v in m.get_faces(): F.append(t * v)
	bx.call(Vector3(0, 4.45, 2.98), Vector3(1.15, 9.62, .16), -.056); bx.call(Vector3(-.86, 9.10, -.15), Vector3(6.1, .28, 5.9), 0.0)
	for e in [[Vector3(-.86, 9.75, -3.1), Vector3(6.1, 1.1, .16)], [Vector3(-3.86, 9.75, -.15), Vector3(.16, 1.1, 5.9)], [Vector3(2.14, 9.75, -.15), Vector3(.16, 1.1, 5.9)], [Vector3(-2.28, 9.75, 2.72), Vector3(3.1, 1.1, .16)], [Vector3(1.48, 9.75, 2.72), Vector3(1.3, 1.1, .16)]]: bx.call(e[0], e[1], 0.0)
	for x in [-3.6, 2.0]: for z in [-2.7, 2.5]: bx.call(Vector3(x, 4.3, z), Vector3(.55, 9.4, .55), 0.0)
	var s := ConcavePolygonShape3D.new(); s.set_faces(F); s.backface_collision = true; return s
## what was sculpted whole (tools/sculpt.py) takes the place of what was once put together out of boxes
static var SC := {}; static var SCM := {}
const PANE := {"amber": [Vector4(.69, .87, 1.58, 1.71), -1.5], "seah": [Vector4(.684, 1.21, 1.484, 2.126), -1.74]}
static func carve() -> void:
	if not ResourceLoader.exists("res://things/sculpt.glb") or Shot.has("plain"): return
	SC = JSON.parse_string(FileAccess.get_file_as_string("res://things/sculpt.json")); var s: Node = (load("res://things/sculpt.glb") as PackedScene).instantiate()
	for q in s.find_children("*", "MeshInstance3D", true, false):
		var n := str(q.name); var d: Dictionary = SC[n]; var m := sm("sculpted"); m.set_shader_parameter("tex", load("res://tex/sc_%s_c.webp" % d.tex)); m.set_shader_parameter("nrm", load("res://tex/sc_%s_n.webp" % d.tex)); m.set_shader_parameter("grain", load("res://tex/noise.png")); m.set_shader_parameter("slim", 1.0 if d.has("slim") else 0.0); m.set_shader_parameter("lamp", 1.0 if d.has("glow") else 0.0); m.set_shader_parameter("tint", 1.0 if d.has("tint") else 0.0); m.set_shader_parameter("hue", 1.0 if d.has("hue") else 0.0)
		if PANE.has(d.tex) and d.has("door"): m.set_shader_parameter("pane", PANE[d.tex][0] * (float(d.door[0]) / float(PANE[d.tex][1])))
		if not SCM.has(d.tex): SCM[d.tex] = m
		for i in q.mesh.get_surface_count(): q.mesh.surface_set_material(i, (m if PANE.has(d.tex) else SCM[d.tex]) if i == 0 else slim)
		for k in [n] + d.get("kin", []): M[k] = q.mesh; M.erase(k + "_g"); R.erase(k); SC[k] = d
	if SC.has("watchtower"): H["t:watchtower"] = tower()
	s.free()
static func mesh(n: String) -> Mesh: return M.get(n)
static func hull(k: String) -> Shape3D:
	if not H.has(k): var m: Mesh = M.get(k + "_1", M.get(k + "_0", M.get(k))); H[k] = m.create_convex_shape(true, true)
	return H[k]
static func tri(k: String) -> Shape3D:
	if not H.has("t:" + k): H["t:" + k] = M[k].create_trimesh_shape()
	return H["t:" + k]
static func node(n: String, p := Vector3.ZERO, ry := 0.0, s := 1.0) -> MeshInstance3D: var m := MeshInstance3D.new(); m.mesh = M[n]; m.transform = Transform3D(Basis(Vector3.UP, ry).scaled(Vector3.ONE * s), p); clad(m, n); return m

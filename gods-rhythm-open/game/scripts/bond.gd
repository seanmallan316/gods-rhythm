class_name Bond extends Node3D
## What binds shrine to shrine: over every bowl a Helix of light turns. Its rungs carry that shrine's own song (Gate.TUNE), each note with its partner, so no two are alike. Asleep it is a pale ghost; awake it shines up through the open roof; when a way opens from here or to here it blazes.
const HIGH := 7.0; const FOOT := 1.30; const TURNS := 2.25; const WIDE := .92
var all := []; var lamp := OmniLight3D.new(); var look := 0.0
func _ready() -> void:
	process_mode = Node.PROCESS_MODE_PAUSABLE; lamp.shadow_enabled = false; lamp.omni_range = 7.5; lamp.light_energy = 0.0; lamp.physics_interpolation_mode = Node.PHYSICS_INTERPOLATION_MODE_OFF; add_child(lamp)
	for s in Game.main.places.shrines:
		var i := MeshInstance3D.new(); i.mesh = helix(str(Gate.TUNE.get(s[0], ["ACGTGC"])[0])); var m := Kit.sm("bond"); m.render_priority = 2; var on := 1.0 if Game.flag("shr_" + s[0]) else 0.0; m.set_shader_parameter("awake", on); i.material_override = m; i.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF; i.physics_interpolation_mode = Node.PHYSICS_INTERPOLATION_MODE_OFF; i.custom_aabb = AABB(Vector3(-2.5, -.5, -2.5), Vector3(5, HIGH + 3.0, 5)); i.visibility_range_end = 300.0; add_child(i); i.global_position = s[1] + Vector3(0, FOOT, 0)
		var gl := MeshInstance3D.new(); var qm := QuadMesh.new(); qm.size = Vector2(5.0, HIGH + 2.4); gl.mesh = qm; var gm := Kit.sm("bondglow"); gm.render_priority = 1; gm.set_shader_parameter("hue", Color(str(Gate.HUE.get(s[0], ["8ad0ff"])[0]))); gm.set_shader_parameter("awake", on); gl.material_override = gm; gl.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF; gl.visibility_range_end = 300.0; gl.extra_cull_margin = 4.0; gl.position.y = HIGH * .5; i.add_child(gl)
		all.append({"n": s[0], "i": i, "m": m, "g": gm, "on": on, "blaze": 0.0})
func _process(dt: float) -> void:
	var p: Vector3 = Game.cam.global_position; var g: Gate = Gate.now if is_instance_valid(Gate.now) else null; var best = null; var bd := 60.0
	for q in all:
		var d: float = q.i.global_position.distance_to(p); var want := 1.0 if Game.flag("shr_" + q.n) else 0.0
		if d > 320.0: q.on = want; q.erase("set"); continue
		var hot := 1.0 if g and not g.to.is_empty() and (g.to[0] == q.n or d < 40.0) else 0.0
		if want > q.on and q.on < .02: q.blaze = 1.4
		var was: float = q.on + q.blaze * 10.0; q.on = move_toward(q.on, want, dt / 2.8); q.blaze = move_toward(q.blaze, hot, dt * (1.6 if hot > q.blaze else .45)); if was != q.on + q.blaze * 10.0 or not q.has("set"): q["set"] = true; q.m.set_shader_parameter("awake", q.on); q.m.set_shader_parameter("blaze", q.blaze); q.g.set_shader_parameter("awake", q.on); q.g.set_shader_parameter("blaze", q.blaze)
		if d < bd: bd = d; best = q
	if best: lamp.global_position = best.i.global_position + Vector3(0, 1.7, 0); lamp.light_color = Color(.80, .92, 1.0); lamp.light_energy = (.10 + .90 * best.on + 1.6 * best.blaze) * (.35 + .65 * Game.sky.night) * smoothstep(60.0, 40.0, bd)
	lamp.visible = best != null and lamp.light_energy > .02
# ---------------------------------------------------------------- its shape
static func at(f: float, k: int) -> Vector3: var a := f * TURNS * TAU + k * PI; var r := WIDE * (1.0 - .30 * f) * smoothstep(-.02, .10, f); return Vector3(cos(a) * r, f * HIGH, sin(a) * r)
class Web:
	var v := PackedVector3Array(); var n := PackedVector3Array(); var c := PackedColorArray(); var u := PackedVector2Array(); var ix := PackedInt32Array()
	func tube(P: Array, r0: float, r1: float, col: Color, kind: float, sides: int) -> void:
		var b := v.size(); var m := P.size()
		for i in m:
			var t: Vector3 = (P[mini(i + 1, m - 1)] - P[maxi(i - 1, 0)]).normalized(); var x := t.cross(Vector3.UP if absf(t.y) < .9 else Vector3.RIGHT).normalized(); var y := t.cross(x); var r := lerpf(r0, r1, i / (m - 1.0))
			for s in sides: var a := s * TAU / sides; var d := x * cos(a) + y * sin(a); add(P[i] + d * r, d, col, kind, P[i].y)
		for i in m - 1: for s in sides: var q := b + i * sides; ix.append_array([q + s, q + (s + 1) % sides, q + sides + s, q + (s + 1) % sides, q + sides + (s + 1) % sides, q + sides + s])
	func ball(p: Vector3, r: float, col: Color, kind: float) -> void:
		var b := v.size(); for j in 5: for s in 8: var e := (j / 4.0 - .5) * PI; var a := s * TAU / 8.0; var d := Vector3(cos(e) * cos(a), sin(e), cos(e) * sin(a)); add(p + d * r, d, col, kind, p.y)
		for j in 4: for s in 8: var q := b + j * 8; ix.append_array([q + s, q + (s + 1) % 8, q + 8 + s, q + (s + 1) % 8, q + 8 + (s + 1) % 8, q + 8 + s])
	func add(p: Vector3, d: Vector3, col: Color, kind: float, y: float) -> void: v.append(p); n.append(d); c.append(Color(col.r, col.g, col.b, kind)); u.append(Vector2(0, y / HIGH))
static func helix(tune: String) -> ArrayMesh:
	var w := Web.new(); var HUES := {"A": Color("f0504a"), "T": Color("ffc83c"), "C": Color("4d9ef8"), "G": Color("5cdb73")}; var MATE := {"A": "T", "T": "A", "C": "G", "G": "C"}; var GOLD := Color(1.0, .74, .30); var BLUE := Color(.36, .78, 1.0)
	for k in 2: # two strands, beads of light on a thread
		var P := []; for i in 73: P.append(at(i / 72.0, k))
		w.tube(P, .056, .036, GOLD if k else BLUE, .0, 6); for i in 40: var f := (i + .5) / 40.0; w.ball(at(f, k), lerpf(.135, .080, f) * (1.0 if i % 2 else .74), GOLD if k else BLUE, .25)
	for i in 18: # the song, again and again from the foot to the top: each note and its partner
		var f := .055 + i * .052; var a := at(f, 0); var b := at(f, 1); var mid := (a + b) * .5; var ch := tune[i % tune.length()]; w.tube([a, mid], .060, .046, HUES[ch], .5, 6); w.tube([mid, b], .046, .060, HUES[MATE[ch]], .5, 6); w.ball(mid, .085, Color(1, .97, .88), .5)
	for i in 34: # sparks that climb along with it: small four-cornered stars, moved by the shader
		var b := w.v.size(); var r := fposmod(i * .618, 1.0); var col: Color = [GOLD, BLUE, Color(1, 1, .92)][i % 3]; for q in [Vector2(0, 1), Vector2(1, 0), Vector2(0, -1), Vector2(-1, 0)]: w.v.append(Vector3(i * TAU * .382, r, 1.0 + .6 * fposmod(i * .37, 1.0))); w.n.append(Vector3(q.x, q.y, 0)); w.c.append(Color(col.r, col.g, col.b, 1.0)); w.u.append(Vector2(fposmod(i * .271, 1.0), r))
		w.ix.append_array([b, b + 1, b + 2, b, b + 2, b + 3])
	var A := []; A.resize(Mesh.ARRAY_MAX); A[Mesh.ARRAY_VERTEX] = w.v; A[Mesh.ARRAY_NORMAL] = w.n; A[Mesh.ARRAY_COLOR] = w.c; A[Mesh.ARRAY_TEX_UV] = w.u; A[Mesh.ARRAY_INDEX] = w.ix; var o := ArrayMesh.new(); o.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES, A); return o

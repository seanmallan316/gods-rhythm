extends Node3D
## The sea follows the eye; lakes and rivers lie where the land holds them.
var mat: ShaderMaterial; var still: ShaderMaterial; var ice: ShaderMaterial; var plane: MeshInstance3D
func _ready() -> void:
	mat = Kit.sm("water"); still = Kit.sm("water"); still.set_shader_parameter("sea", 0.0); ice = Kit.sm("water"); ice.set_shader_parameter("sea", 0.0); ice.set_shader_parameter("frozen", 1.0); for m in [mat, still, ice]: m.render_priority = -1
	var v := PackedVector3Array(); var ix := PackedInt32Array(); var S := 96; var ring := 74; v.append(Vector3.ZERO)
	for r in ring: var d := 1.2 * pow(1.112, r) + r * .9; for s in S: v.append(Vector3(cos(s * TAU / S) * d, 0, sin(s * TAU / S) * d))
	for s in S: ix.append_array([0, 1 + s, 1 + (s + 1) % S])
	for r in ring - 1: for s in S: var a := 1 + r * S + s; var b := 1 + r * S + (s + 1) % S; ix.append_array([a, a + S, b, b, a + S, b + S])
	var A := []; A.resize(Mesh.ARRAY_MAX); A[Mesh.ARRAY_VERTEX] = v; A[Mesh.ARRAY_INDEX] = ix; var nn := PackedVector3Array(); nn.resize(v.size()); nn.fill(Vector3.UP); A[Mesh.ARRAY_NORMAL] = nn; var m := ArrayMesh.new(); m.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES, A); plane = MeshInstance3D.new(); plane.mesh = m; plane.material_override = mat; plane.custom_aabb = AABB(Vector3(-5000, -6, -5000), Vector3(10000, 12, 10000)); plane.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF; add_child(plane)
	for l in World.info.lakes: lake(l)
	for r in World.info.rivers: river(r[1])
func lake(l: Array) -> void:
	var v := PackedVector3Array(); var c := PackedColorArray(); var ix := PackedInt32Array(); var R := 1.35; var nr := 10; var S := 40; v.append(Vector3.ZERO)
	var edge := []
	for s in S:
		var e := R
		for q in 40: var k := .55 + q * .02; var x: float = l[1] + cos(s * TAU / S) * l[3] * k; var z: float = l[2] + sin(s * TAU / S) * l[4] * k; if World.h(x, z) > l[5] + .35: e = k + .02; break
		if e == R: for q in 40: var k := .60 + q * .02; if World.water(l[1] + cos(s * TAU / S) * l[3] * k, l[2] + sin(s * TAU / S) * l[4] * k) == 0.0: e = k; break
		edge.append(minf(e, R))
	for r in range(1, nr + 1): for s in S: v.append(Vector3(cos(s * TAU / S) * l[3], 0, sin(s * TAU / S) * l[4]) * edge[s] * r / nr)
	for s in S: ix.append_array([0, 1 + s, 1 + (s + 1) % S])
	for r in nr - 1: for s in S: var a := 1 + r * S + s; var b := 1 + r * S + (s + 1) % S; ix.append_array([a, a + S, b, b, a + S, b + S])
	c.resize(v.size()); c.fill(Color(.5, .5, 0)); add_mesh(v, c, ix, ice if l[0] == "icelake" else still, Vector3(l[1], l[5], l[2]))
func river(P: Array) -> void:
	var v := PackedVector3Array(); var c := PackedColorArray(); var ix := PackedInt32Array(); var n := P.size()
	for i in n: if P[i][2] < .15 and i > 2 and World.h(P[i][0], P[i][1]) < -.8: n = i; break
	for i in n:
		var a := Vector3(P[maxi(i - 1, 0)][0], P[maxi(i - 1, 0)][2], P[maxi(i - 1, 0)][1]); var b := Vector3(P[mini(i + 1, n - 1)][0], P[mini(i + 1, n - 1)][2], P[mini(i + 1, n - 1)][1]); var d := b - a; var sl := clampf(-d.y / maxf(Vector2(d.x, d.z).length(), .1), 0, 1.2); var f := Vector2(d.x, d.z).normalized(); var s: Vector3 = Vector3(-f.y, 0, f.x) * P[i][3] * 1.12; var o := Vector3(P[i][0], P[i][2], P[i][1]); var w: float = .28 + sl * .9
		for k in 5: v.append(o + s * (k / 2.0 - 1.0)); c.append(Color(.5 + f.x * w * .5, .5 + f.y * w * .5, 0))
		if i: for k in 4: var q := (i - 1) * 5 + k; ix.append_array([q, q + 1, q + 5, q + 1, q + 6, q + 5])
	add_mesh(v, c, ix, still, Vector3.ZERO)
func add_mesh(v, c, ix, m, p) -> void:
	var A := []; A.resize(Mesh.ARRAY_MAX); A[Mesh.ARRAY_VERTEX] = v; A[Mesh.ARRAY_COLOR] = c; A[Mesh.ARRAY_INDEX] = ix; var nn := PackedVector3Array(); nn.resize(v.size()); nn.fill(Vector3.UP); A[Mesh.ARRAY_NORMAL] = nn; var me := ArrayMesh.new(); me.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES, A); var i := MeshInstance3D.new(); i.mesh = me; i.material_override = m; i.position = p; i.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF; add_child(i)
func follow(p: Vector3) -> void: plane.position = Vector3(snappedf(p.x, 4.0), 0, snappedf(p.z, 4.0))
## how high the sea stands at a point, waves and all
func height(x: float, z: float, storm := 0.0) -> float:
	var l := World.water(x, z); if l != 0.0: return l
	var dp := -World.h(x, z); var k = smoothstep(.5, 14.0, dp) * (1.0 + (storm if storm > 0.0 or not Game.sky else Game.sky.storm) * 1.6); var o := 0.0; var u := x; var v := z
	for n in 3:
		o = 0.0; var dx := 0.0; var dz := 0.0
		for w in W: var f: float = TAU / w[2] * (w[0] * u + w[1] * v) - w[4] * clk; o += w[3] * sin(f); dx += w[0] * w[3] * cos(f); dz += w[1] * w[3] * cos(f)
		u = x - dx * k; v = z - dz * k
	return o * k
const W := [[.8, .6, 34.0, .42, 1.25], [-.4, .92, 21.0, .26, 1.6], [.98, -.2, 12.0, .14, 2.1]]
## the waves of the picture and the waves things float on keep one clock
var clk := 0.0
func _physics_process(dt: float) -> void: clk = fposmod(clk + dt, 3600.0)
func _process(_dt: float) -> void: mat.set_shader_parameter("clk", clk - (1.0 - Engine.get_physics_interpolation_fraction()) / Engine.physics_ticks_per_second)

extends Node3D
## Dust, spray, leaves, splinters, sparks: one crowd of small cards.
const N := 640; var mm := MultiMesh.new(); var a := []; var i := 0; var trail := MeshInstance3D.new(); var tm := ArrayMesh.new(); var tp := []; var tmat: ShaderMaterial
func _ready() -> void:
	var q := QuadMesh.new(); q.size = Vector2(1, 1); mm.transform_format = MultiMesh.TRANSFORM_3D; mm.use_colors = true; mm.use_custom_data = true; mm.mesh = q; mm.instance_count = N; var m := MultiMeshInstance3D.new(); m.multimesh = mm; m.material_override = Kit.sm("fx"); m.custom_aabb = AABB(Vector3(-9999, -999, -9999), Vector3(19999, 1999, 19999)); m.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF; m.physics_interpolation_mode = Node.PHYSICS_INTERPOLATION_MODE_OFF; add_child(m); a.resize(N)
	for k in N: mm.set_instance_transform(k, Transform3D(Basis.from_scale(Vector3.ONE * .0001), Vector3(0, -900, 0)))
	var v := PackedVector3Array(); v.resize(72); var cc := PackedVector2Array(); var ix := PackedInt32Array(); for k in 36: var f := k / 35.0; cc.append_array([Vector2(f, 1), Vector2(f, 0)]); if k: var o := k * 2; ix.append_array([o - 2, o - 1, o, o - 1, o + 1, o])
	var A := []; A.resize(Mesh.ARRAY_MAX); A[Mesh.ARRAY_VERTEX] = v; A[Mesh.ARRAY_TEX_UV] = cc; A[Mesh.ARRAY_INDEX] = ix; tm.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES, A, [], {}, Mesh.ARRAY_FLAG_USE_DYNAMIC_UPDATE); trail.custom_aabb = AABB(Vector3(-9999, -999, -9999), Vector3(19999, 1999, 19999)); trail.visible = false
	trail.mesh = tm; tmat = Kit.sm("trail"); trail.material_override = tmat; trail.top_level = true; trail.extra_cull_margin = 9; add_child(trail)
func put(k: int, p: Vector3, v: Vector3, s0: float, s1: float, life: float, c: Color, g := 0.0, spin := 0.0, drag := 1.0) -> void: a[i] = [k, p, v, s0, s1, life, 0.0, c, g, spin, randf() * TAU if k != 2 else 0.0, randf(), drag]; i = (i + 1) % N
func rv(s: float) -> Vector3: return Vector3(randf_range(-s, s), randf_range(-s, s), randf_range(-s, s))
func dust(p: Vector3, n: int) -> void: var k := World.under(p.x, p.z); var c: Color = [Color(.62, .66, .42), Color(.72, .60, .45), Color(.60, .52, .34), Color(.95, .97, 1), Color(.93, .84, .64), Color(.72, .70, .70), Color(.90, .96, 1.0)][clampi(k, 0, 6)]; for j in n: put(0, p + rv(.25) * Vector3(1, .2, 1) + Vector3(0, .1, 0), rv(1.3) * Vector3(1, .3, 1) + Vector3(0, .7, 0), .25, .95, randf_range(.45, .85), Color(c, .42), -.3, randf_range(-1, 1), 2.4)
func puff(p: Vector3) -> void:
	put(2, p, Vector3(0, -.6, 0), .5, 2.6, .42, Color(.92, .97, 1, .75))
	for j in 9: var t := j * TAU / 9 + randf() * .4; put(0, p, Vector3(cos(t) * 2.6, -.4, sin(t) * 2.6), .3, .85, randf_range(.32, .5), Color(.94, .97, 1, .55), 0, 0, 4)
func splash(p: Vector3, s: float) -> void:
	ring(p, 1.5 * s)
	for j in int(14 * s) + 5: var t := randf() * TAU; put(1, p, Vector3(cos(t) * 1.7 * s, randf_range(2.4, 5.4) * sqrt(s), sin(t) * 1.7 * s), randf_range(.08, .17), .04, randf_range(.4, .85), Color(.90, .98, 1, .95), 11)
	for j in int(5 * s) + 2: put(0, p + rv(.3 * s), Vector3(0, 1.6 * s, 0) + rv(.7), .35, 1.2 * s, .55, Color(.96, 1, 1, .6), 2)
## he goes in. e: how hard; wide: a ball throws a crown and a column, a blade of a body only a thin thread
func plunge(p: Vector3, e: float, wide: float, way := Vector3.ZERO) -> void:
	var n := int(10 + 26 * e * wide); ring(p, .8 + 1.5 * e * wide); put(2, p + Vector3(0, .1, 0), Vector3.ZERO, .5, 2.2 * e * wide + .6, .30, Color(.94, .99, 1, .75))
	for j in n: var a := j * TAU / n + randf() * .3; var o := Vector3(cos(a), 0, sin(a)); var u := randf_range(.55, 1.0); put(1, p + o * (.25 + .30 * wide), o * u * (1.0 + 3.1 * e * wide) + Vector3(0, (3.2 + 3.4 * e) * u * (.55 + .45 * wide), 0) + way * .25, randf_range(.07, .17) * (.7 + .4 * e), .03, randf_range(.6, 1.2), Color(.92, .98, 1, .95), 11)
	for j in int(5 + 9 * e * wide): var a := randf() * TAU; var o := Vector3(cos(a), 0, sin(a)); put(0, p + o * .3 * wide, o * (.7 + 1.9 * e * wide) * randf() + Vector3(0, 1.0 + 2.6 * e * randf(), 0), .30, (.8 + 1.5 * e) * (.5 + .5 * wide), randf_range(.5, 1.0), Color(.96, 1, 1, .55), 2.4)
	get_tree().create_timer(.24, false).timeout.connect(func(): # the hole closes and shoots a column up
		for j in int(6 + 16 * e): var u := randf(); put(1, p + rv(.12 + .16 * wide), Vector3(randf_range(-.4, .4), (3.0 + 5.2 * e) * (.35 + .65 * u), randf_range(-.4, .4)), randf_range(.09, .20) * (.7 + .5 * e), .04, randf_range(.7, 1.4), Color(.94, .99, 1, .95), 11)
		for j in int(3 + 5 * e): put(0, p + rv(.15), Vector3(0, (1.6 + 3.2 * e) * randf_range(.4, 1), 0), .30, .8 + .7 * e, .8, Color(.96, 1, 1, .5), 3))
	for j in int(6 + 14 * e): put(6, p - Vector3(0, .3 + randf() * 1.6 * e, 0) + rv(.35), rv(.4) + Vector3(0, .9, 0), randf_range(.015, .06), .07, randf_range(.8, 2.0), Color(.85, 1, 1, .8), -.7)
func ring(p: Vector3, s: float) -> void:
	for j in 2: put(9, p + Vector3(0, .05, 0), Vector3.ZERO, .3 + j * .2, (2.0 + j * 1.1) * s, .8 + j * .35, Color(1, 1, 1, .8))
func leaves(p: Vector3, n: int, c: Color, s := .8) -> void: for j in n: put(4, p + rv(s), rv(1.6) + Vector3(0, 1.0, 0), randf_range(.09, .17), .08, randf_range(1.2, 2.4), c * randf_range(.75, 1.15), 1.4, randf_range(-4, 4), 1.6)
func chips(p: Vector3, n: int, c: Color) -> void: for j in n: put(5, p + rv(.2), rv(3.2) + Vector3(0, 3.0, 0), randf_range(.07, .20), .05, randf_range(.5, 1.0), c * randf_range(.7, 1.2), 11, randf_range(-9, 9), .4)
func sparks(p: Vector3, n: int, c: Color, s := 1.0) -> void:
	put(8, p, Vector3.ZERO, 1.1 * s, 1.6 * s, .20, c); for j in n: put(3, p, rv(1.0).normalized() * randf_range(2.5, 7.0) * s + Vector3(0, 1.5, 0), .08 * s, .02, randf_range(.18, .42), c, 7, 0, 3)
	for j in n / 3: put(10, p + rv(.4 * s), rv(.8), .34 * s, .05, randf_range(.25, .6), c, 1)
func motes(p: Vector3, n: int, c: Color, s := .7) -> void: for j in n: put(7, p + rv(s), rv(.4) + Vector3(0, .8, 0), .13, .02, randf_range(.8, 1.8), c, -.6)
func bubbles(p: Vector3, n: int) -> void: for j in n: put(6, p + rv(.22), rv(.3) + Vector3(0, 1.1, 0), .012 + .045 * pow(randf(), 2.0), .018 + .06 * pow(randf(), 2.0), randf_range(1.0, 2.6), Color(.8, 1, 1, .8), -.7)
func bloom(p: Vector3, r: float) -> void: put(2, p + Vector3(0, .3, 0), Vector3.ZERO, 1, r * 2, 1.4, Color(1, .92, .6, .9)); for j in 34: var t := randf() * TAU; var d := randf() * r; put(7, p + Vector3(cos(t) * d, randf() * 2, sin(t) * d), Vector3(0, 1.4, 0), .3, .02, randf_range(1, 2.4), [Color(1, .55, .5), Color(1, .85, .4), Color(.5, .75, 1), Color(.5, 1, .6)][j % 4], -.4)
## the stroke behind a weapon, from its middle to its tip
func swing(b: Vector3, t: Vector3, on: bool, c: Color) -> void:
	if on:
		if tp.is_empty(): tmat.set_shader_parameter("seed", randf())
		tp.append([b, t]); tfade = 1.0
	elif tp: tfade -= .11; if tfade <= 0.0: tp.clear()
	while tp.size() > 14: tp.pop_front()
	trail.visible = tp.size() > 2 and tfade > 0.0; if not trail.visible: return
	var v := PackedVector3Array(); v.resize(72); var n := tp.size() - 1
	for k in 36:
		var u := k / 35.0 * n; var i := mini(int(u), n - 1); var f := u - i
		var a: Array = tp[maxi(i - 1, 0)]; var b2: Array = tp[i]; var c2: Array = tp[i + 1]; var d: Array = tp[mini(i + 2, n)]
		var lo: Vector3 = b2[0].cubic_interpolate(c2[0], a[0], d[0], f); var hi: Vector3 = b2[1].cubic_interpolate(c2[1], a[1], d[1], f); var len0: float = lerpf(b2[0].distance_to(b2[1]), c2[0].distance_to(c2[1]), f); hi = lo + (hi - lo).normalized() * len0
		v[k * 2] = lo.lerp(hi, .30); v[k * 2 + 1] = lo.lerp(hi, 1.08)
	tmat.set_shader_parameter("hue", c); tmat.set_shader_parameter("fade", tfade); RenderingServer.mesh_surface_update_vertex_region(tm.get_rid(), 0, 0, v.to_byte_array())
var tfade := 0.0
func _process(dt: float) -> void:
	for k in N:
		var q = a[k]; if q == null: continue
		q[6] += dt / q[5]; if q[6] >= 1.0: a[k] = null; mm.set_instance_transform(k, Transform3D(Basis.from_scale(Vector3.ONE * .0001), Vector3(0, -900, 0))); continue
		q[2] *= exp(-q[12] * dt) if q[12] > 1.0 else 1.0; q[2].y -= q[8] * dt; q[1] += q[2] * dt; q[10] += q[9] * dt; var s: float = lerpf(q[3], q[4], q[6]); mm.set_instance_transform(k, Transform3D(Basis(Vector3.RIGHT, -PI / 2).scaled(Vector3.ONE * s) if q[0] == 2 or q[0] == 9 else flight(q[2], s) if q[0] == 3 else Basis.from_scale(Vector3.ONE * s), q[1])); mm.set_instance_color(k, q[7]); mm.set_instance_custom_data(k, Color(q[0], q[6], q[10], q[11]))

func flight(v: Vector3, s: float) -> Basis:
	var d := v.normalized() if v.length() > .01 else Vector3.UP
	var a := d.cross(Vector3.UP if absf(d.y) < .95 else Vector3.RIGHT).normalized()
	return Basis(a * s, d * (s * 1.5 + v.length() * .055), a.cross(d) * s)
## a blow lands: a burst with ink behind it, streaks that fly on, a ring of air
func hit(p: Vector3, c: Color, s := 1.0, dir := Vector3.ZERO) -> void:
	if s > .85: put(2, p, dir * 1.5, .25 * s, 1.9 * s, .26, c.lerp(Color(1, .92, .7), .45)); if s > 1.35: put(2, p, dir * .6, .2, 3.4 * s, .42, Color(c.r, c.g, c.b, .6)); put(2, p + Vector3(0, .22, 0), Vector3(0, .8, 0), .3, 2.5 * s, .34, Color(1, .9, .62, .5))
	put(8, p, Vector3.ZERO, 1.5 * s, 2.3 * s, .24, c, 0, 0, 1); put(10, p, Vector3.ZERO, 1.7 * s, .5, .14, c)
	for j in int(7 * s) + 2: put(3, p, (rv(1.0).normalized() + dir * .9 + Vector3(0, .35, 0)) * randf_range(4.5, 10.0) * s, .10, .03, randf_range(.16, .34), c, 9, 0, 3)
## something heavy meets the ground
func slam(p: Vector3, r: float) -> void:
	put(2, p + Vector3(0, .12, 0), Vector3.ZERO, .6, r * 2.0, .55, Color(1, .86, .60)); put(8, p + Vector3(0, .5, 0), Vector3.ZERO, r * .5, r * .75, .22, Color(1, .75, .4)); dust(p, 10)
	for j in 18: var a := randf() * TAU; var d := Vector3(cos(a), 0, sin(a)); put(0, p + d * r * .2 + Vector3(0, .2, 0), d * randf_range(3, 7) + Vector3(0, 1.4, 0), .7, 1.9, randf_range(.5, 1.0), Color(.70, .62, .50, .55), -.2, randf_range(-1, 1), 2.6); if j % 2: put(5, p + d * .5, d * randf_range(2, 5) + Vector3(0, randf_range(4, 8), 0), randf_range(.12, .34), .1, randf_range(.7, 1.3), Color(.62, .56, .54), 14, randf_range(-9, 9), .3)

## a thing breaks into the pieces it is made of (cut beforehand by tools/detail.py), and they fall, bounce and lie about for a while
var bits: Array = []
func shatter(kind: String, t: Transform3D, v: Vector3, s := 1.0) -> void:
	if not Kit.S.has(kind): return
	while bits.size() > 70: var o = bits.pop_front(); if is_instance_valid(o): o.queue_free()
	for e in Kit.S[kind]:
		var b := RigidBody3D.new(); var m := MeshInstance3D.new(); m.mesh = e[0]; m.scale = Vector3.ONE * s; b.add_child(m); var c := CollisionShape3D.new(); var x := BoxShape3D.new(); var a: AABB = e[0].get_aabb(); x.size = (a.size * .72 * s).max(Vector3.ONE * .05); c.shape = x; c.position = a.get_center() * s; b.add_child(c)
		b.collision_layer = 0; b.collision_mask = 1 | 8; b.mass = 1.0; b.continuous_cd = true; add_child(b); var d: Vector3 = t.basis.orthonormalized() * e[1] * s; b.global_transform = Transform3D(t.basis.orthonormalized(), t.origin + d); b.linear_velocity = v * .45 + d.normalized() * randf_range(1.8, 3.8) + Vector3(0, randf_range(1.2, 3.0), 0); b.angular_velocity = rv(9.0); b.reset_physics_interpolation(); bits.append(b); fade_bit(b, m, randf_range(4.5, 8.0), s)
func fade_bit(b: RigidBody3D, m: MeshInstance3D, life: float, s: float) -> void:
	await get_tree().create_timer(life, false).timeout
	if not is_instance_valid(b): return
	var w := create_tween(); w.tween_property(m, "scale", Vector3.ONE * .01, .6); await w.finished
	if is_instance_valid(b): bits.erase(b); b.queue_free()

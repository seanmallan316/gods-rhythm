class_name Chute extends Node3D
## Where a river runs down a mountainside: no sheet of paint but a torrent. It leaps from ledge to ledge between boulders, and whoever steps into it is swept off his feet and goes down with it, on his back, feet first, to the pool at the bottom.
static var all: Array = []
var C := PackedVector3Array(); var S := PackedVector3Array(); var W := PackedFloat32Array(); var L := PackedFloat32Array(); var D := PackedVector3Array(); var long := 0.0; var box := AABB(); var rocks: Array = []; var ledges: Array = []; var mat: ShaderMaterial; var foot := Vector3.ZERO; var spray: MultiMeshInstance3D
const STEP := .8
## P: the points of the river, a..b: where it is steep
static func make(P: Array, a: int, b: int, to: Node3D) -> Chute:
	var c := Chute.new(); to.add_child(c); c.lay(P, maxi(0, a - 2), b); all.append(c); return c
func at_(P: Array, t: float) -> Array: # a smooth way through the points: place, half width
	var i := clampi(int(t), 0, P.size() - 2); var f := t - i; var g := func(k: int) -> Vector3: var q: Array = P[clampi(k, 0, P.size() - 1)]; return Vector3(q[0], q[2], q[1])
	return [(g.call(i) as Vector3).cubic_interpolate(g.call(i + 1), g.call(i - 1), g.call(i + 2), f), lerpf(P[i][3], P[i + 1][3], f)]
func lay(P: Array, a: int, b: int) -> void:
	var rn := RandomNumberGenerator.new(); rn.seed = 77 + a; var t := float(a); var last: Vector3 = at_(P, t)[0]; var raw := [[last, P[a][3]]]; var run := 0.0
	while t < b: t += .02; var q := at_(P, t); var d: float = (q[0] as Vector3).distance_to(last); if d >= STEP: last = q[0]; raw.append([last, q[1]])
	var n := raw.size(); L.resize(n)
	for i in n:
		var p: Vector3 = raw[i][0]; var d: Vector3 = (raw[mini(i + 2, n - 1)][0] - raw[maxi(i - 2, 0)][0]).normalized(); var s := Vector3(-d.z, 0, d.x).normalized(); var w: float = raw[i][1] * (.80 + .10 * sin(i * .23) + .06 * sin(i * .61 + 1.0))
		p += s * (sin(i * .085) * .16 + sin(i * .047 + 2.0) * .12) * raw[i][1] * smoothstep(0.0, 14.0, i) * smoothstep(0.0, 14.0, n - 1 - i) # it winds a little within its bed
		if i: run += p.distance_to(C[i - 1])
		L[i] = run; C.append(p); S.append(s); W.append(w)
	long = run; var k := 5.0; while k < long - 6.0: ledges.append([k, rn.randf_range(.5, 1.15)]); k += rn.randf_range(7.5, 13.0)
	for i in n: C[i].y = maxf(C[i].y, World.h(C[i].x, C[i].z)) + .42 + swell(L[i])
	for i in n: D.append((C[mini(i + 1, n - 1)] - C[maxi(i - 1, 0)]).normalized())
	box = AABB(C[0], Vector3.ZERO); for p in C: box = box.expand(p)
	box = box.grow(11.0); foot = C[n - 1]; var z := 2.0
	while z < long - 2.0: # boulders on both banks, close together, none like the next
		for g in [-1.0, 1.0]: var q := on(z + rn.randf_range(-1.2, 1.2), g * rn.randf_range(.98, 1.16)); var r := rn.randf_range(.9, 2.5) * (1.25 if rn.randf() < .22 else 1.0); q.y = lerpf(q.y, World.h(q.x, q.z), .55) - r * .18; rocks.append([q, r, rn.randf() * TAU, 0.0, 0.0, false])
		z += rn.randf_range(1.5, 2.7)
	z = 16.0; while z < long - 12.0: var x := rn.randf_range(-.62, .62); var q := on(z, x); var r := rn.randf_range(.75, 1.35); q.y -= r * .30; rocks.append([q, r, rn.randf() * TAU, z, x, true]); z += rn.randf_range(9.0, 17.0)
	water(); stones(rn); fly()
## the height of the torrent over its bed: it gathers on every ledge and throws itself over the edge
func swell(s: float) -> float:
	var o := 0.0; for e in ledges: var u: float = s - e[0]; if u > -4.0 and u < 3.5: o += e[1] * (smoothstep(-4.0, -.4, u) * (1.0 - smoothstep(-.2, 1.6, u)) - .25 * smoothstep(.4, 1.6, u) * (1.0 - smoothstep(1.8, 3.5, u)))
	return o
func spot(s: float) -> Array: var i := clampi(L.bsearch(s) - 1, 0, L.size() - 2); return [i, clampf((s - L[i]) / maxf(L[i + 1] - L[i], .001), 0.0, 1.0)]
## the place s metres down, x across (-1 .. 1)
func on(s: float, x: float) -> Vector3: var k := spot(s); var i: int = k[0]; var f: float = k[1]; return C[i].lerp(C[i + 1], f) + S[i].lerp(S[i + 1], f) * x * lerpf(W[i], W[i + 1], f) + Vector3(0, .30 * x * x, 0)
func way(s: float) -> Vector3: var k := spot(s); return D[k[0]].lerp(D[k[0] + 1], k[1]).normalized()
func wide(s: float) -> float: var k := spot(s); return lerpf(W[k[0]], W[k[0] + 1], k[1])
## where he is in it: how far down, how far across, how high over the water. Empty: not in it
func find(p: Vector3) -> Array:
	if not box.has_point(p): return []
	var b := -1; var bd := 1e9; for i in range(0, C.size(), 3): var d := Vector2(C[i].x - p.x, C[i].z - p.z).length_squared(); if d < bd: bd = d; b = i
	for i in range(maxi(0, b - 3), mini(C.size(), b + 4)): var d := Vector2(C[i].x - p.x, C[i].z - p.z).length_squared(); if d < bd: bd = d; b = i
	var q := p - C[b]; var x := q.dot(S[b]) / W[b]; if absf(x) > 1.0: return []
	return [clampf(L[b] + Vector3(q.x, 0, q.z).dot(Vector3(D[b].x, 0, D[b].z).normalized()) * Vector3(D[b].x, 0, D[b].z).length(), 0.0, long), x, p.y - on(L[b], x).y]
func water() -> void:
	var v := PackedVector3Array(); var u := PackedVector2Array(); var c := PackedColorArray(); var nn := PackedVector3Array(); var ix := PackedInt32Array(); var NX := 18; var n := C.size()
	for i in n:
		for k in NX + 1:
			var x := k / float(NX) * 2.0 - 1.0; var e := 1.06 + .07 * sin(i * .9 + signf(x) * 2.0) + .05 * sin(i * 2.3); var p := on(L[i], x * e); p.y = maxf(p.y, World.h(p.x, p.z) + .10); var near := 0.0
			for r in rocks: if r[5]: var d: float = Vector2(p.x - r[0].x, p.z - r[0].z).length(); near = maxf(near, smoothstep(r[1] * 2.1, r[1] * .7, d))
			var wl := 0.0; for l in ledges: wl = maxf(wl, smoothstep(-.6, .6, L[i] - l[0]) * (1.0 - smoothstep(1.5, 5.5, L[i] - l[0])))
			v.append(p); u.append(Vector2(x * W[i], L[i])); c.append(Color(x * .5 + .5, near, wl, clampf(-D[i].y, 0.0, 1.0))); nn.append(S[i].cross(D[i]).normalized() * (1.0 if S[i].cross(D[i]).y > 0.0 else -1.0))
	for i in n - 1: for k in NX: var a := i * (NX + 1) + k; ix.append_array([a, a + 1, a + NX + 1, a + 1, a + NX + 2, a + NX + 1])
	var A := []; A.resize(Mesh.ARRAY_MAX); A[Mesh.ARRAY_VERTEX] = v; A[Mesh.ARRAY_TEX_UV] = u; A[Mesh.ARRAY_COLOR] = c; A[Mesh.ARRAY_NORMAL] = nn; A[Mesh.ARRAY_INDEX] = ix; var m := ArrayMesh.new(); m.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES, A)
	mat = Kit.sm("rush"); var o := MeshInstance3D.new(); o.mesh = m; o.material_override = mat; o.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF; o.extra_cull_margin = 2.0; o.visibility_range_end = 1400.0; add_child(o)
## the boulders are one piece of masonry: dark and wet where the water runs over them
func stones(rn: RandomNumberGenerator) -> void:
	for part in 6:
		var st := SurfaceTool.new(); var fine := SurfaceTool.new(); var got := 0
		for r in rocks:
			if clampi(int(6.0 * (r[0].y - foot.y) / maxf(C[0].y - foot.y, 1.0)), 0, 5) != part: continue
			var nm := "rock%d" % (rn.randi() % 2); var me: Mesh = Kit.M[nm + "_0"] if Kit.M.has(nm + "_0") else Kit.M[nm]; var bb := me.get_aabb().size; var s: float = r[1] * 2.0 / maxf(maxf(bb.x, bb.z), .1); var T := Transform3D(Basis(Vector3.UP, r[2]) * Basis(Vector3.RIGHT, rn.randf_range(-.3, .3)) * Basis.from_scale(Vector3(s, s * rn.randf_range(.8, 1.25), s)), r[0]); st.append_from(me, 0, T); got += 1
		if got == 0: continue
		var m := st.commit(); var o := MeshInstance3D.new(); o.mesh = m; o.material_override = Kit.solid; o.visibility_range_end = 700.0; add_child(o); var b := StaticBody3D.new(); b.collision_layer = 1; b.collision_mask = 0; var c := CollisionShape3D.new(); c.shape = m.create_trimesh_shape(); b.add_child(c); add_child(b)
## what flies over it: drops thrown up at every ledge and every stone
func fly() -> void:
	var E := []; for l in ledges: for k in 9: E.append([on(l[0] + .9, randf_range(-.9, .9)), way(l[0]), 1.0])
	for r in rocks: if r[5]: for k in 7: E.append([on(maxf(0.0, r[3] - r[1]), r[4] + randf_range(-.1, .1)), way(r[3]), 1.2])
	for k in 40: E.append([foot + S[S.size() - 1] * randf_range(-1, 1) * W[W.size() - 1] + Vector3(0, .1, 0), way(long) * Vector3(1, 0, 1), 2.0])
	var q := MultiMesh.new(); q.transform_format = MultiMesh.TRANSFORM_3D; q.use_custom_data = true; var qm := QuadMesh.new(); qm.size = Vector2.ONE; q.mesh = qm; q.instance_count = E.size() * (3 if Game.quality > .6 else 2); var j := 0
	for e in E: for k in q.instance_count / E.size(): q.set_instance_transform(j, Transform3D(Basis.IDENTITY, e[0])); q.set_instance_custom_data(j, Color(e[1].x * .5 + .5, e[1].z * .5 + .5, randf(), e[2] * .25 + .5 * float(k == 0))); j += 1
	spray = MultiMeshInstance3D.new(); spray.multimesh = q; spray.material_override = Kit.sm("rushspray"); spray.material_override.render_priority = 4; spray.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF; spray.custom_aabb = box.grow(8.0); spray.visibility_range_end = 260.0; add_child(spray)
## is there one under these feet
static func under(p: Vector3) -> Array:
	for c: Chute in all: if is_instance_valid(c): var q := c.find(p); if q and q[2] < 1.5 and q[2] > -3.0: return [c, q[0], q[1]]
	return []
## how loud it is here: the rush beside him, the crash at the foot
static func heard(p: Vector3) -> Vector2:
	var o := Vector2.ZERO
	for c: Chute in all:
		if not is_instance_valid(c) or not c.box.grow(150.0).has_point(p): continue
		var b := 1e9; for i in range(0, c.C.size(), 6): b = minf(b, c.C[i].distance_to(p))
		o.x = maxf(o.x, pow(clampf(1.0 - b / 110.0, 0.0, 1.0), 1.6)); o.y = maxf(o.y, pow(clampf(1.0 - c.foot.distance_to(p) / 190.0, 0.0, 1.0), 1.5))
	return o

extends Node3D
## The golden thread: a ribbon of light along the ground that leads him to what he seeks, by roads and passes where he can walk
const M := 384; const G := 16.0
var im := ImmediateMesh.new(); var me := MeshInstance3D.new(); var mt: ShaderMaterial; var grid := AStarGrid2D.new(); var isle := PackedInt32Array(); var ready_ := false; var P := PackedVector2Array(); var goal := Vector3.INF; var from := Vector2.ZERO; var job := -1; var out := PackedVector2Array(); var show_ := 0.0; var tick := 0.0; var draw_t := 0.0; var way: PackedByteArray; var fresh := false
func _ready() -> void:
	add_child(me); mt = Kit.sm("thread"); me.mesh = im; me.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF; me.material_override = mt; me.custom_aabb = AABB(Vector3(-4000, -300, -4000), Vector3(8000, 900, 8000)); way = FileAccess.get_file_as_bytes("res://world/way.bin"); job = WorkerThreadPool.add_task(build)
func _exit_tree() -> void: if job >= 0: WorkerThreadPool.wait_for_task_completion(job)
func build() -> void:
	grid.region = Rect2i(0, 0, M, M); grid.diagonal_mode = AStarGrid2D.DIAGONAL_MODE_ONLY_IF_NO_OBSTACLES; grid.default_compute_heuristic = AStarGrid2D.HEURISTIC_OCTILE; grid.default_estimate_heuristic = AStarGrid2D.HEURISTIC_OCTILE; grid.update(); isle.resize(M * M)
	for s in M * M:
		if way[s]: grid.set_point_weight_scale(Vector2i(s % M, s / M), way[s])
		else: grid.set_point_solid(Vector2i(s % M, s / M))
	var n := 0
	for s in M * M: # which land hangs together
		if way[s] == 0 or isle[s] != 0: continue
		n += 1; var Q := PackedInt32Array([s]); isle[s] = n
		while Q.size(): var c := Q[Q.size() - 1]; Q.remove_at(Q.size() - 1); var x := c % M; for d in [c - 1 if x > 0 else -1, c + 1 if x < M - 1 else -1, c - M, c + M]: if d >= 0 and d < M * M and way[d] and isle[d] == 0: isle[d] = n; Q.append(d)
func cell(p: Vector2) -> Vector2i: return Vector2i(clampi(int((p.x + 3072) / G), 0, M - 1), clampi(int((p.y + 3072) / G), 0, M - 1))
func firm(c: Vector2i, want := 0) -> Vector2i: # the nearest ground one can walk on
	for r in 5:
		var b := Vector2i(-1, -1); var bd := 99.0; for j in range(-r, r + 1): for i in range(-r, r + 1): var q := c + Vector2i(i, j); if q.x >= 0 and q.y >= 0 and q.x < M and q.y < M and way[q.y * M + q.x] and (want == 0 or isle[q.y * M + q.x] == want): var d := Vector2(i, j).length(); if d < bd: bd = d; b = q
		if b.x >= 0: return b
	return Vector2i(-1, -1)
func solve(a: Vector2, b: Vector2) -> void:
	out = PackedVector2Array(); var s := firm(cell(a)); if s.x < 0: return
	var e := firm(cell(b), isle[s.y * M + s.x]); if e.x < 0: return
	var L := grid.get_id_path(s, e); var R := PackedVector2Array(); for c in L: R.append(Vector2(c.x + .5, c.y + .5) * G - Vector2(3072, 3072))
	if R.size() > 2: R[R.size() - 1] = b
	else: R = PackedVector2Array([a, b])
	for k in 2: # soft bends
		var S := PackedVector2Array([R[0]]); for i in R.size() - 1: S.append(R[i].lerp(R[i + 1], .25)); S.append(R[i].lerp(R[i + 1], .75))
		S.append(R[R.size() - 1]); R = S
	out = R
func _process(dt: float) -> void:
	if job >= 0 and WorkerThreadPool.is_task_completed(job):
		WorkerThreadPool.wait_for_task_completion(job); job = -1
		if not ready_: ready_ = true
		else: P = out; lay_new()
	if not ready_ or Game.mode != "play": return
	var h: Player = Game.hero; var p := Vector2(h.global_position.x, h.global_position.z); var g: Vector3 = Game.story.goal_at(); var on: bool = Game.hud.setv.get("thread", 1.0) > .5 and g != Vector3.INF and not Game.inside and not (h.st == "swim" and h.dep_now() > 2.2) and not Game.main.king.within(h.global_position) and not h.boat and not Game.main.wilds.run and h.st not in ["glide", "swim", "dive"] and not (h.mount and h.mount.nm == "The Rimewing" and h.mount.global_position.y > World.h(p.x, p.y) + 5) and not Game.story.busy and Game.hud.film < .1; var near_ := g != Vector3.INF and Vector2(g.x - p.x, g.z - p.y).length() < 7.0
	tick -= dt
	if tick < 0 and on and job < 0:
		tick = .5; if goal.distance_to(g) > 6.0 or P.is_empty() and from.distance_to(p) > 40 or P.size() and off(p) > 26.0: goal = g; from = p; job = WorkerThreadPool.add_task(solve.bind(p, Vector2(g.x, g.z)))
	show_ = move_toward(show_, 1.0 if on and not near_ and P.size() > 1 else 0.0, dt * 1.4); visible = show_ > .01; if not visible: return
	flow(dt, Vector2(p))
var at_ := 0
func off(p: Vector2) -> float:
	var b := 9e9; for i in range(0, P.size(), 2): var d := P[i].distance_to(p); if d < b: b = d; at_ = i
	return b
## The thread lies still in the world: every point of it is measured along the way itself, so nothing slides or jumps when he walks. A new way is woven in while the old one fades.
class Strand:
	var me := MeshInstance3D.new(); var mt: ShaderMaterial; var c := PackedVector3Array(); var s0 := 0.0; var a := 0.0; var to := 1.0; var end := 0.0
var strands: Array = []; var mote := 0.0; var clock := 0.0
func lay_new() -> void:
	for q in strands: q.to = 0.0
	if P.size() < 2: return
	var L := PackedVector2Array(); var d := 0.0; var a := P[0]; L.append(a); var i := 1; var most := 900   # one point to a metre
	while i < P.size() and L.size() < most:
		var l := a.distance_to(P[i])
		if l < 1.0: i += 1
		else: a += (P[i] - a) / l; L.append(a)
	if L.size() < 4: return
	for k in 14:
		var M2 := L.duplicate(); for j in range(1, L.size() - 1): var w := mini(4, mini(j, L.size() - 1 - j)); M2[j] = (L[j - w] + L[j] * 2.0 + L[j + w]) * .25
		L = M2
	var Y := PackedFloat32Array(); for q in L: Y.append(maxf(World.h(q.x, q.y), World.water(q.x, q.y)))
	for k in 6: for j in range(1, Y.size() - 1): Y[j] = maxf(maxf(World.h(L[j].x, L[j].y), World.water(L[j].x, L[j].y)), (Y[j - 1] + Y[j] * 2.0 + Y[j + 1]) * .25)
	var st := Strand.new(); for j in L.size(): var fl: float = Y[j] if j > 140 else Game.main.places.floor_y(L[j], Y[j]); st.c.append(Vector3(L[j].x, fl + .92, L[j].y))
	for k in 5: for j in range(1, st.c.size() - 1): st.c[j].y = maxf(st.c[j].y * .5, (st.c[j - 1].y + st.c[j].y * 2.0 + st.c[j + 1].y) * .25)
	st.end = st.c.size() - 1.0; var V := PackedVector3Array(); var N := PackedVector3Array(); var U := PackedVector2Array(); var X := PackedInt32Array(); var n := st.c.size()
	for j in n:
		var t := (st.c[mini(j + 1, n - 1)] - st.c[maxi(j - 1, 0)]).normalized(); for e in [-1.0, 1.0]: V.append(st.c[j]); N.append(t); U.append(Vector2(e, j))
		if j: var o := j * 2; X.append_array([o - 2, o - 1, o, o - 1, o + 1, o])
	var A := []; A.resize(Mesh.ARRAY_MAX); A[Mesh.ARRAY_VERTEX] = V; A[Mesh.ARRAY_NORMAL] = N; A[Mesh.ARRAY_TEX_UV] = U; A[Mesh.ARRAY_INDEX] = X; var m := ArrayMesh.new(); m.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES, A, [], {}, 0); st.me.mesh = m; st.mt = Kit.sm("thread"); st.me.material_override = st.mt; st.me.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF; st.me.extra_cull_margin = 2.0; st.me.physics_interpolation_mode = Node.PHYSICS_INTERPOLATION_MODE_OFF; add_child(st.me); st.s0 = foot(st, Vector2(Game.hero.global_position.x, Game.hero.global_position.z), true); strands.append(st)
## how far along he is
func foot(st: Strand, p: Vector2, wide := false) -> float:
	var b := st.s0; var bd := 1e9; var i0 := 0 if wide else maxi(0, int(st.s0) - 14); var i1 := mini(st.c.size() - 1, 60 if wide else int(st.s0) + 22)
	for i in range(i0, i1): var u := Vector2(st.c[i].x, st.c[i].z); var v := Vector2(st.c[i + 1].x, st.c[i + 1].z); var e := v - u; var f := clampf((p - u).dot(e) / maxf(e.length_squared(), .0001), 0, 1); var d := (u + e * f).distance_squared_to(p); if d < bd: bd = d; b = i + f
	return b
func flow(dt: float, p: Vector2) -> void:
	clock += dt; me.visible = false
	for st: Strand in strands.duplicate():
		st.a = move_toward(st.a, st.to, dt * (.55 if st.to > 0 else .8)); if st.to <= 0 and st.a <= 0: strands.erase(st); st.me.queue_free(); continue
		st.s0 = lerpf(st.s0, foot(st, p), 1.0 - exp(-dt * 3.2)); st.mt.set_shader_parameter("s0", st.s0); st.mt.set_shader_parameter("end", st.end); st.mt.set_shader_parameter("power", smoothstep(0.0, 1.0, st.a) * show_)
	mote -= dt
	if mote < 0 and strands and strands[-1].a > .5: # a speck of light that floats ahead of him now and then
		mote = randf_range(.25, .6); var st: Strand = strands[-1]; var j := clampi(int(st.s0 + randf_range(4, 24)), 0, st.c.size() - 2); var d := (st.c[j + 1] - st.c[j]).normalized(); Game.fx.put(7, st.c[j] + Game.fx.rv(.25), d * randf_range(.7, 1.5) + Vector3(0, .12, 0), .045, .012, randf_range(1.6, 2.8), Color(1, .86, .50, .8), -.02, 0, .2)

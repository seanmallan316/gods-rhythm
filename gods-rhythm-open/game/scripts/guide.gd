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
		else: P = out; fresh = true
	if not ready_ or Game.mode != "play": return
	var h: Player = Game.hero; var p := Vector2(h.global_position.x, h.global_position.z); var g: Vector3 = Game.story.goal_at(); var on: bool = Game.hud.setv.get("thread", 1.0) > .5 and g != Vector3.INF and not Game.inside and not h.boat and not Game.main.wilds.run and h.st not in ["glide", "swim", "dive"] and not (h.mount and h.mount.nm == "The Rimewing" and h.mount.global_position.y > World.h(p.x, p.y) + 5) and not Game.story.busy; var near_ := g != Vector3.INF and Vector2(g.x - p.x, g.z - p.y).length() < 7.0
	tick -= dt
	if tick < 0 and on and job < 0:
		tick = .5; if goal.distance_to(g) > 6.0 or P.is_empty() and from.distance_to(p) > 40 or P.size() and off(p) > 26.0: goal = g; from = p; job = WorkerThreadPool.add_task(solve.bind(p, Vector2(g.x, g.z)))
	show_ = move_toward(show_, 1.0 if on and not near_ and P.size() > 1 else 0.0, dt * 1.4); visible = show_ > .01; if not visible: return
	mt.set_shader_parameter("power", show_); draw_t -= dt; if draw_t < 0 or fresh: draw_t = .12; fresh = false; ribbon(p)
var at_ := 0
func off(p: Vector2) -> float:
	var b := 9e9; for i in range(0, P.size(), 2): var d := P[i].distance_to(p); if d < b: b = d; at_ = i
	return b
func ribbon(p: Vector2) -> void:
	im.clear_surfaces(); if P.size() < 2: return
	off(p); var i := at_; while i < P.size() - 1 and P[i].distance_to(p) < 7.0: i += 1
	# from just before his feet, bending onto the way
	var L := PackedVector2Array(); var a := p; var b := P[i]; var run := 0.0; var end := 52.0; var seg := 1.3; var d0 := (b - p).normalized(); a += d0 * 1.6
	while run < end:
		var l := a.distance_to(b); if l < seg: i += 1
		if l < seg and i >= P.size(): break
		if l < seg: b = P[i]; continue
		a += (b - a) / l * seg; run += seg; L.append(a)
	if L.size() < 3: return
	for k in 3: for j in range(1, L.size() - 1): L[j] = L[j] * .5 + (L[j - 1] + L[j + 1]) * .25
	im.surface_begin(Mesh.PRIMITIVE_TRIANGLE_STRIP); var n := L.size(); var y0 := Game.hero.global_position.y
	for j in n:
		var t := (L[mini(j + 1, n - 1)] - L[maxi(j - 1, 0)]).normalized(); var s := Vector2(-t.y, t.x); var q := L[j]; var f := j / float(n - 1); var y := maxf(World.h(q.x, q.y), World.water(q.x, q.y)); y = Game.main.places.floor_y(q, y) + .55; if j < 5: y = lerpf(maxf(y, y0 + .2), y, j / 5.0)
		for e in [-1.0, 1.0]: im.surface_set_uv(Vector2(e, j * seg)); im.surface_set_color(Color(1, 1, 1, smoothstep(0.0, .05, f) * smoothstep(1.0, .55, f))); im.surface_add_vertex(Vector3(q.x + s.x * e * .72, y, q.y + s.y * e * .72))
	im.surface_end()

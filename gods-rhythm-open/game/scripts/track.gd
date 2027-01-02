class_name Track
## How a foe gets to him when something stands in the way. While the straight line is free he runs straight; if a wall, a shut gate, a house or a fence is between them, he looks for the way round and takes it.
## The net is laid out only where it is needed, a pace to a mesh, and only as far as the search goes. Each foe looks again after a second, and no two in the same frame.
const MAXN := 620; const FARTH := 26.0; static var last := 0
var way := PackedVector3Array(); var at := 0; var due := 0.0; var who: Node3D; var q: PhysicsShapeQueryParameters3D; var free_ := {}; var fresh := 0
func _init(w: Node3D) -> void: who = w; q = PhysicsShapeQueryParameters3D.new(); var s := SphereShape3D.new(); s.radius = .42; q.shape = s; q.collision_mask = 1 | 8
func ground(x: float, z: float) -> float: return Game.main.life.ground(x, z)
func blocked(a: Vector3, b: Vector3) -> bool: # two feelers, as wide as he is
	var sp := who.get_world_3d().direct_space_state; var d := b - a; d.y = 0; var s := Vector3(d.z, 0, -d.x).normalized() * minf(.45, float(who.rad)); var up := Vector3(0, .75, 0)
	for k in [-1.0, 1.0]: var r := sp.intersect_ray(PhysicsRayQueryParameters3D.create(a + s * k + up, b + s * k + up, 1 | 8)); if r and (r.normal as Vector3).y < .55: return true
	return false
func open(c: Vector2i) -> bool:
	if free_.has(c): return free_[c] > -900.0
	var y := ground(c.x, c.y); var ok := y > -.5
	if ok: q.transform.origin = Vector3(c.x, y + .95, c.y); ok = who.get_world_3d().direct_space_state.intersect_shape(q, 1).is_empty()
	free_[c] = y if ok else -999.0; return ok
## where he should head for now
func to(goal: Vector3, dt: float) -> Vector3:
	due -= dt; var p := who.global_position
	if due < 0.0 and Engine.get_physics_frames() != last:
		due = randf_range(.7, 1.1); last = Engine.get_physics_frames(); var d := Vector2(goal.x - p.x, goal.z - p.z).length()
		if d > FARTH or d < 1.6 or not blocked(p, goal): way.resize(0)
		else: seek(p, goal)
	while at < way.size() and Vector2(way[at].x - p.x, way[at].z - p.z).length() < .75: at += 1
	return way[at] if at < way.size() else goal
func seek(a: Vector3, b: Vector3) -> void:
	if Time.get_ticks_msec() - fresh > 5000: free_.clear(); fresh = Time.get_ticks_msec() # what was open a moment ago is still open
	way.resize(0); at = 0; var s := Vector2i(roundi(a.x), roundi(a.z)); var g := Vector2i(roundi(b.x), roundi(b.z)); free_[s] = a.y; free_[g] = b.y; var from := {s: s}; var cost := {s: 0.0}; var heap := [[0.0, s]]; var best := s; var bh := 1e9; var n := 0
	while heap.size() > 0 and n < MAXN:
		n += 1; var c: Vector2i = pop(heap)[1]; var h := Vector2(g - c).length(); if h < bh: bh = h; best = c
		if c == g: break
		for o in [Vector2i(1, 0), Vector2i(-1, 0), Vector2i(0, 1), Vector2i(0, -1), Vector2i(1, 1), Vector2i(1, -1), Vector2i(-1, 1), Vector2i(-1, -1)]:
			var e: Vector2i = c + o; var w: float = cost[c] + (1.0 if o.x == 0 or o.y == 0 else 1.42); if cost.has(e) and cost[e] <= w: continue
			if not open(e) or absf(free_[e] - free_[c]) > .95: continue
			if o.x != 0 and o.y != 0 and not (open(c + Vector2i(o.x, 0)) and open(c + Vector2i(0, o.y))): continue # never through the corner of a wall
			cost[e] = w; from[e] = c; push(heap, [w + Vector2(g - e).length() * 1.02, e])
	if best == s: return
	var L: Array = []; var k := best; while k != s: L.append(k); k = from[k]
	L.reverse(); var r := PackedVector3Array(); for i in L.size(): if i == L.size() - 1 or i % 2 == 1 or i > 0 and L[i] - L[i - 1] != L[i + 1] - L[i]: r.append(Vector3(L[i].x, free_[L[i]], L[i].y))
	way = r
static func push(h: Array, e: Array) -> void:
	h.append(e); var i := h.size() - 1
	while i > 0:
		var p := (i - 1) >> 1; if h[p][0] <= h[i][0]: break
		var t = h[p]; h[p] = h[i]; h[i] = t; i = p
static func pop(h: Array) -> Array:
	var r: Array = h[0]; var e = h.pop_back(); if h.is_empty(): return r
	h[0] = e; var i := 0
	while true:
		var c := i * 2 + 1; if c >= h.size(): break
		if c + 1 < h.size() and h[c + 1][0] < h[c][0]: c += 1
		if h[i][0] <= h[c][0]: break
		var t = h[c]; h[c] = h[i]; h[i] = t; i = c
	return r

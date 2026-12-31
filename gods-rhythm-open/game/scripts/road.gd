class_name Road extends Node3D
## The roads of the isles. Each is a ribbon of old stones that follows every bend and hill; what it is made of tells where one is.
const STEP := 2.4; const PART := 24; const HALF := 2.42
## paving, colour of the stone, how much grows between them, what lies in the gaps (layer of the ground), how high, moss
const STYLE := {
	"meadow": [0, Color(.60, .545, .48), .50, 2, .00, .38], "home": [0, Color(.64, .56, .475), .42, 2, -.03, .30], "woods": [0, Color(.47, .475, .45), .85, 13, .06, .85], "ruins": [3, Color(.585, .56, .50), .80, 2, .04, .55],
	"amber": [1, Color(.80, .60, .37), .46, 2, -.02, .26], "coast": [2, Color(.86, .80, .71), .26, 1, -.12, .12], "canyon": [3, Color(.76, .42, .27), .06, 1, .12, .0], "high": [1, Color(.56, .575, .59), .55, 2, .02, .55],
	"cold": [3, Color(.50, .53, .60), .0, 5, .08, .0], "crown": [2, Color(.52, .55, .63), .0, 5, .16, .0], "dread": [3, Color(.235, .225, .27), .10, 2, .04, .10]}
var parts := []; var made := {}; var tick := 0.0; var mat: ShaderMaterial; var grid := {}; var stones := {}; var mesh_tuft: ArrayMesh
static func kind(x: float, z: float) -> String:
	var g: Color = World.ground.get_pixel(clampi(int((x + 3072.0) * World.ground.get_width() / 6144.0), 0, World.ground.get_width() - 1), clampi(int((z + 3072.0) * World.ground.get_height() / 6144.0), 0, World.ground.get_height() - 1)); var y := World.h(x, z)
	match World.region(Vector3(x, y, z)):
		"The Hush Fortress", "The Silent Organ": return "dread"
		"Hearthhaven": return "home"
		"The Whispering Woods": return "woods" if z < 960.0 else "ruins"
		"The Old Ruins": return "ruins"
		"Amber Vale": return "amber"
		"Palm Reach", "Saltwick": return "coast"
		"The Echo Canyons": return "canyon"
		"The High Table", "The Cold Pass": return "cold" if g.b > .4 else "high"
		"Frostvil": return "cold"
		"Frostcrown", "The Crown": return "crown" if y > 240.0 else "cold"
	return "coast" if g.a > .5 else "cold" if g.b > .45 else "woods" if g.g > .62 else "meadow"
func _ready() -> void:
	mat = Kit.sm("road"); mat.set_shader_parameter("road_n", load("res://tex/road_n.webp")); mat.set_shader_parameter("road_c", load("res://tex/road_c.webp")); mat.set_shader_parameter("surf", load("res://tex/surf_c.webp")); mat.set_shader_parameter("fine", 1.0 if Game.quality > .4 else 0.0); mat.set_shader_parameter("reach", lerpf(105.0, 150.0, Game.quality)); physics_interpolation_mode = Node.PHYSICS_INTERPOLATION_MODE_OFF
	for rd in World.info.roads: lay(rd[2])
func lay(L: Array) -> void:
	var P := PackedVector2Array(); var n := L.size(); var g := func(i: int) -> Vector2: var q: Array = L[clampi(i, 0, n - 1)]; return Vector2(q[0], q[1])
	for i in n - 1: var a: Vector2 = g.call(i); var b: Vector2 = g.call(i + 1); var k := maxi(1, roundi(a.distance_to(b) / .5)); for j in k: P.append(a.cubic_interpolate(b, g.call(i - 1), g.call(i + 2), j / float(k)))
	# every two metres a mark
	var M := PackedVector2Array([P[0]]); var run := 0.0
	for i in range(1, P.size()):
		var a: Vector2 = P[i - 1]; var l := a.distance_to(P[i]); while run + l >= STEP: a = a.move_toward(P[i], STEP - run); l = a.distance_to(P[i]); run = 0.0; M.append(a)
		run += l
	var ok := []; for i in M.size(): ok.append(open(M[i]) and not taken(M[i]))
	for i in M.size(): var k := Vector2i(floori(M[i].x / 4.0), floori(M[i].y / 4.0)); if not grid.has(k): grid[k] = []; grid[k].append(M[i])
	# where two roads part, the younger one begins under the older
	var i := 0
	while i < M.size():
		if not ok[i]: i += 1; continue
		var j := i; while j + 1 < M.size() and ok[j + 1]: j += 1
		var a := i; var b := j; for q in 1: if a > 0 and open(M[a - 1]): a -= 1; if b < M.size() - 1 and open(M[b + 1]): b += 1
		if b - a >= 3:
			var c := a; while c < b: var e := b if b - c < PART + 5 else c + PART; part(M, c, e, a, b); c = e
		i = j + 1
func open(p: Vector2) -> bool:
	var g2: Color = World.ground2.get_pixel(clampi(int((p.x + 3072.0) * World.ground2.get_width() / 6144.0), 0, World.ground2.get_width() - 1), clampi(int((p.y + 3072.0) * World.ground2.get_height() / 6144.0), 0, World.ground2.get_height() - 1)); if g2.b > .42 or World.h(p.x, p.y) < .55 or World.lake(p.x, p.y): return false
	return not (Vector2(p.x + 2330, p.y + 582).length() < 16.0 or Vector2(p.x - 2330, p.y + 1866).length() < 29.0)
func taken(p: Vector2, r := 2.6) -> bool:
	var k := Vector2i(floori(p.x / 4.0), floori(p.y / 4.0)); for y in range(-1, 2): for x in range(-1, 2): for q in grid.get(k + Vector2i(x, y), []): if q.distance_to(p) < r: return true
	return false
func on(p: Vector3) -> bool: return taken(Vector2(p.x, p.z), 2.3) and open(Vector2(p.x, p.z)) and absf(p.y - World.h(p.x, p.z)) < .4
func part(M: PackedVector2Array, a: int, b: int, a0: int, b0: int) -> void:
	var Q := []; var o := M[(a + b) / 2]; for i in range(a, b + 1): var d := (M[mini(i + 1, M.size() - 1)] - M[maxi(i - 1, 0)]).normalized(); var e := minf((i - a0) * STEP, (b0 - i) * STEP); Q.append([M[i], d, i * STEP, clampf(e / 3.0, 0.0, 1.0), room(M[i], d), i % 4])
	for i in Q.size(): var th := absf((Q[maxi(i - 1, 0)][1] as Vector2).angle_to(Q[mini(i + 1, Q.size() - 1)][1])) * .5; if th > .25: Q[i][4] = minf(Q[i][4], maxf(.75, STEP / th * .62)) # in a tight bend it is as narrow as the bend allows
	for i in Q.size(): Q[i].append(minf(Q[i][4], minf(Q[maxi(i - 1, 0)][4], Q[mini(i + 1, Q.size() - 1)][4]) + .35))
	parts.append({"q": Q, "o": o, "r": o.distance_to(M[a]) + 4.0})
## how wide the road can be here: as wide as the ledge that carries it
func room(p: Vector2, d: Vector2) -> float:
	var h := World.low(p.x, p.y); var o := 2.6
	for k in [-1.0, 1.0]: for x in [1.1, 1.5, 1.9, 2.3]: if absf(World.low(p.x - d.y * x * k, p.y + d.x * x * k) - h) > .22 + x * .16: o = minf(o, maxf(x - .15, 1.0)); break
	return o
func build(p: Dictionary) -> Node3D:
	var v := PackedVector3Array(); var nn := PackedVector3Array(); var uv := PackedVector2Array(); var uv2 := PackedVector2Array(); var col := PackedColorArray(); var cu := PackedFloat32Array(); var ix := PackedInt32Array(); var X := [-2.42, -1.9, -1.4, -.95, -.55, 0.0, .55, .95, 1.4, 1.9, 2.42]; var nx := X.size(); var Q: Array = p.q; var o: Vector2 = p.o; var lo := 1e9; var hi := -1e9; var SUB := 4 if Game.quality > .4 else 2; var S := []; var rows := 0
	for q in Q: S.append(STYLE[kind(q[0].x, q[0].y)])
	for i in Q.size():
		var h := World.low(Q[i][0].x, Q[i][0].y); lo = minf(lo, h); hi = maxf(hi, h)
		for j in (SUB if i < Q.size() - 1 else 1):
			var t := j / float(SUB); var i1 := mini(i + 1, Q.size() - 1); var c: Vector2 = Q[i][0].lerp(Q[i1][0], t); var d: Vector2 = Q[i][1].lerp(Q[i1][1], t).normalized(); var s: float = lerpf(Q[i][2], Q[i1][2], t); var A: Array = S[i]; var B: Array = S[i1]; var k: Color = (A[1] as Color).lerp(B[1], t); k.a = lerpf(A[2], B[2], t); rows += 1; var side := Vector2(-d.y, d.x)
			for x in X: var w = c + side * x - o; v.append(Vector3(w.x, lerpf(Q[i][6], Q[i1][6], t), w.y)); nn.append(Vector3.UP); uv.append(Vector2(x, s)); uv2.append(d); col.append(k); cu.append_array([A[0], A[3], lerpf(A[4], B[4], t), lerpf(A[5], B[5], t)])
	for i in rows - 1: for j in nx - 1: var q = i * nx + j; ix.append_array([q, q + nx, q + 1, q + 1, q + nx, q + nx + 1])
	var A2 := []; A2.resize(Mesh.ARRAY_MAX); A2[Mesh.ARRAY_VERTEX] = v; A2[Mesh.ARRAY_NORMAL] = nn; A2[Mesh.ARRAY_TEX_UV] = uv; A2[Mesh.ARRAY_TEX_UV2] = uv2; A2[Mesh.ARRAY_COLOR] = col; A2[Mesh.ARRAY_CUSTOM0] = cu; A2[Mesh.ARRAY_INDEX] = ix; var me := ArrayMesh.new(); me.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES, A2, [], {}, Mesh.ARRAY_CUSTOM_RGBA_FLOAT << Mesh.ARRAY_FORMAT_CUSTOM0_SHIFT)
	var n := MeshInstance3D.new(); n.mesh = me; n.material_override = mat; n.position = Vector3(o.x, 0, o.y); n.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF; n.custom_aabb = AABB(Vector3(-p.r, lo - 1.5, -p.r), Vector3(p.r * 2, hi - lo + 3.0, p.r * 2)); add_child(n); tufts(n, p, S, lo, hi); return n
## grass that has come up through the cracks: most at the edges and along the middle, none where the wheels run
func tufts(n: Node3D, p: Dictionary, S: Array, lo: float, hi: float) -> void:
	var sw: Sward = Game.main.grass.sward; if sw.mats.is_empty() or Game.quality < .3: return
	var r := RandomNumberGenerator.new(); r.seed = hash(p.o); var B := PackedFloat32Array(); var Q: Array = p.q; var y0 := (lo + hi) * .5
	for i in Q.size() - 1:
		var g: float = S[i][2]; if g < .03: continue
		for j in int(26.0 * g * lerpf(.5, 1.0, Game.quality)):
			var t := r.randf(); var u := r.randf(); var sg := 1.0 if r.randf() < .5 else -1.0; var x := sg * (lerpf(1.55, 2.55, sqrt(u)) if r.randf() < .66 else u * .42 if r.randf() < .7 else lerpf(1.12, 1.6, u)); var c: Vector2 = Q[i][0].lerp(Q[i + 1][0], t); var d: Vector2 = Q[i][1]; var w := c + Vector2(-d.y, d.x) * x; var y := World.low(w.x, w.y) + .04; if absf(x) > lerpf(Q[i][6], Q[i + 1][6], t) + .3 or Sward.nz(w.x * .06, w.y * .06, 0) < .62 - g * .5 - absf(x) * .10: continue
			var pw := (clampi(int((w.y + 3072.0) / 12.0), 0, 511) * 512 + clampi(int((w.x + 3072.0) / 12.0), 0, 511)) * 3; var wa := Vector3(Sward.wash[pw], Sward.wash[pw + 1], Sward.wash[pw + 2]) / 255.0; var wl := maxf(.02, wa.x * .3 + wa.y * .55 + wa.z * .15); var th := .84 + r.randf() * .3; var k := Color(th * lerpf(1.0, wa.x / wl * .80, .35), th * lerpf(1.0, wa.y / wl * .92, .35), th * lerpf(1.0, wa.z / wl * 1.45, .35)) * .86; var sc := r.randf_range(.16, .30) * (1.0 + .8 * smoothstep(1.5, 2.5, absf(x)))
			Sward.push(B, w.x - n.position.x, y - y0 - .02, w.y - n.position.z, r.randf() * TAU, sc * 1.15, sc, 0, 0, k, Color(0, r.randf(), 0, 0))
	if B.is_empty(): return
	var mm := MultiMesh.new(); mm.transform_format = MultiMesh.TRANSFORM_3D; mm.use_colors = true; mm.use_custom_data = true; mm.instance_count = B.size() / 20; mm.mesh = Sward.M.tuft1; mm.buffer = B; var m := MultiMeshInstance3D.new(); m.multimesh = mm; m.material_override = sw.mats.mid; m.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF; m.position.y = y0; m.custom_aabb = AABB(Vector3(-p.r, lo - y0 - 1, -p.r), Vector3(p.r * 2, hi - lo + 3, p.r * 2)); m.visibility_range_end = 62.0 + p.r; n.add_child(m)
func follow(p: Vector3, all := false) -> void:
	var best := -1; var bd := 1e9; var R := lerpf(105.0, 150.0, Game.quality); var c := Vector2(p.x, p.z)
	for i in parts.size():
		var d: float = c.distance_to(parts[i].o) - parts[i].r
		if d < R:
			if not made.has(i): if all: made[i] = build(parts[i])
			if not made.has(i) and d < bd: bd = d; best = i
		elif d > R + 40.0 and made.has(i): made[i].queue_free(); made.erase(i)
	if best >= 0: made[best] = build(parts[best])
	var ey: Vector3 = Game.cam.at if Game.cam else p; var e := Vector2(ey.x, ey.z); stand(e if e.distance_to(c) > 22.0 else c) # in a film it is the eye that counts

# ---------------------------------------------------------------- the stones themselves
var bodies := []; var layers := []; var smat: Array[ShaderMaterial] = []; var spot := Vector2(1e9, 0); var reach := 30.0
func load_bodies() -> void:
	var f := FileAccess.open("res://tex/stones.bin", FileAccess.READ)
	for k in 32:
		var n := f.get_32(); var m := f.get_32(); var A := []; A.resize(Mesh.ARRAY_MAX); A[Mesh.ARRAY_VERTEX] = f.get_buffer(n * 12).to_vector3_array(); A[Mesh.ARRAY_NORMAL] = f.get_buffer(n * 12).to_vector3_array(); A[Mesh.ARRAY_TEX_UV] = f.get_buffer(n * 8).to_vector2_array(); A[Mesh.ARRAY_TEX_UV2] = f.get_buffer(n * 8).to_vector2_array(); A[Mesh.ARRAY_CUSTOM0] = f.get_buffer(n * 16).to_float32_array(); A[Mesh.ARRAY_INDEX] = f.get_buffer(m * 4).to_int32_array()
		var me := ArrayMesh.new(); me.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES, A, [], {}, Mesh.ARRAY_CUSTOM_RGBA_FLOAT << Mesh.ARRAY_FORMAT_CUSTOM0_SHIFT); bodies.append(me) # paving * 8 + coarse * 4 + piece
	reach = lerpf(20.0, 34.0, clampf((Game.quality - .3) / .7, 0, 1)); mat.set_shader_parameter("stand", reach); var close := reach * .42
	for i in 2:
		var m := Kit.sm("stones"); m.set_shader_parameter("road_n", load("res://tex/road_n.webp")); m.set_shader_parameter("road_c", load("res://tex/road_c.webp")); m.set_shader_parameter("surf", load("res://tex/surf_c.webp")); m.set_shader_parameter("stand", reach); m.set_shader_parameter("span", Vector2(close, 999.0) if i else Vector2(0.0, close)); smat.append(m)
	for k in 32:
		var mm := MultiMesh.new(); mm.transform_format = MultiMesh.TRANSFORM_3D; mm.use_colors = true; mm.use_custom_data = true; mm.mesh = bodies[k]; var n := MultiMeshInstance3D.new(); n.multimesh = mm; n.material_override = smat[(k / 4) % 2]; n.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF; n.custom_aabb = AABB(Vector3(-4000, -300, -4000), Vector3(8000, 1200, 8000)); n.visible = false; add_child(n); layers.append(n)
## which pieces of road and square lie close enough to be stones
func stand(c: Vector2) -> void:
	if layers.is_empty(): load_bodies()
	mat.set_shader_parameter("focus", c); for m in smat: m.set_shader_parameter("focus", c)
	if c.distance_to(spot) < 1.5: return
	spot = c; var B := []; for k in 32: B.append(PackedFloat32Array())
	var close := reach * .42
	for p in parts:
		if c.distance_to(p.o) > p.r + reach: continue
		var Q: Array = p.q
		for i in Q.size() - 1:
			var a: Array = Q[i]; var b: Array = Q[i + 1]; var d := c.distance_to((a[0] + b[0]) * .5); if d > reach + 2.4: continue
			if a.size() < 8: a.append(STYLE[kind(a[0].x, a[0].y)])
			var S: Array = a[7]; var k: Color = S[1]
			for far in 2: if d > close - 4.5 if far else d < close + 4.5: B[S[0] * 8 + far * 4 + a[5]].append_array([a[0].x, a[1].y, b[1].x, S[3], a[0].y, b[0].x, b[1].y, S[5], a[1].x, b[0].y, a[2], a[6], k.r, k.g, k.b, S[2], 0.0, b[6], S[0], 0.0])
	var g := World.ground2; var w := g.get_width(); var x0 := floori((c.x - reach) / 4.8); var z0 := floori((c.y - reach) / 2.4)
	for i in int(reach / 2.4) + 2:
		for j in int(reach / 1.2) + 2:
			var q := Vector2((x0 + i) * 4.8, (z0 + j) * 2.4); var d := c.distance_to(q + Vector2(0, 1.2)); if d > reach + 3.0: continue
			var m := 0.0; for u in [-2.0, 0.0, 2.0]: m = maxf(m, g.get_pixel(clampi(int((q.x + u + 3072.0) * w / 6144.0), 0, w - 1), clampi(int((q.y + 1.2 + 3072.0) * w / 6144.0), 0, w - 1)).b)
			if m < .30: continue
			var S: Array = STYLE[kind(q.x, q.y)]; var k := (S[1] as Color).lerp(Color(.60, .57, .53), .4)
			for far in 2: if d > close - 4.5 if far else d < close + 4.5: B[2 * 8 + far * 4 + posmod(z0 + j, 4)].append_array([q.x, 1.0, 0.0, S[3], q.y, q.x, 1.0, S[5], 0.0, q.y + 2.4, posmod(z0 + j, 4) * 2.4, 2.6, k.r, k.g, k.b, .3, 0.0, 2.6, 2.0, 1.0])
	for k in 32: var n: MultiMeshInstance3D = layers[k]; var mm: MultiMesh = n.multimesh; mm.instance_count = 0; n.visible = not B[k].is_empty(); if n.visible: mm.instance_count = B[k].size() / 20; mm.buffer = B[k]

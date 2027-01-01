extends Node3D
## The sea follows the eye; lakes and rivers lie where the land holds them.
var mat: ShaderMaterial; var still: ShaderMaterial; var run_: ShaderMaterial; var ice: ShaderMaterial; var plane: MeshInstance3D
var drift: Drift
func _ready() -> void:
	mat = Kit.sm("water"); still = Kit.sm("water"); still.set_shader_parameter("sea", 0.0); ice = Kit.sm("water"); ice.set_shader_parameter("sea", 0.0); ice.set_shader_parameter("frozen", 1.0); for m in [mat, still, ice]: m.render_priority = -1
	var v := PackedVector3Array(); var ix := PackedInt32Array(); var S := 96; var ring := 74; v.append(Vector3.ZERO)
	for r in ring: var d := 1.2 * pow(1.112, r) + r * .9; for s in S: v.append(Vector3(cos(s * TAU / S) * d, 0, sin(s * TAU / S) * d))
	for s in S: ix.append_array([0, 1 + s, 1 + (s + 1) % S])
	for r in ring - 1: for s in S: var a := 1 + r * S + s; var b := 1 + r * S + (s + 1) % S; ix.append_array([a, a + S, b, b, a + S, b + S])
	var A := []; A.resize(Mesh.ARRAY_MAX); A[Mesh.ARRAY_VERTEX] = v; A[Mesh.ARRAY_INDEX] = ix; var nn := PackedVector3Array(); nn.resize(v.size()); nn.fill(Vector3.UP); A[Mesh.ARRAY_NORMAL] = nn; var m := ArrayMesh.new(); m.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES, A); plane = MeshInstance3D.new(); plane.mesh = m; plane.material_override = mat; plane.custom_aabb = AABB(Vector3(-5000, -6, -5000), Vector3(10000, 12, 10000)); plane.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF; add_child(plane)
	fmat = Kit.sm("fall"); smat = Kit.sm("fall"); smat.set_shader_parameter("cling", 1.0); pmat = Kit.sm("fall"); pmat.set_shader_parameter("pool", 1.0); mmat = Kit.sm("mist"); mmat.render_priority = 3; pmat.render_priority = 1; fmat.render_priority = 2; smat.render_priority = 1
	for l in World.info.lakes: lake(l)
	for f in World.info.falls: fall(f)
	run_ = still.duplicate(); run_.set_shader_parameter("flows", 1.0); run_.render_priority = -1
	for r in World.info.rivers: river(r[1])
	drift = Drift.new(self); add_child(drift)
func lake(l: Array) -> void:
	var v := PackedVector3Array(); var c := PackedColorArray(); var ix := PackedInt32Array(); var R := 1.35; var nr := 10; var S := 40; v.append(Vector3.ZERO)
	var edge := []; var brink := 9.0; var cut_ := []
	for s in S:
		var e := R; brink = 9.0
		for q in 80: # never out over the edge of its own waterfall
			var k := .50 + q * .011; var lv := World.water(l[1] + cos(s * TAU / S) * l[3] * k, l[2] + sin(s * TAU / S) * l[4] * k); if lv != 0.0 and lv < l[5] - .8: brink = k - .012; break
		for q in 40: var k := .55 + q * .02; var x: float = l[1] + cos(s * TAU / S) * l[3] * k; var z: float = l[2] + sin(s * TAU / S) * l[4] * k; if World.h(x, z) > l[5] + .35: e = k + .02; break
		for q in 40: # where the land holds no water any more, the lake ends, even if there is higher ground behind
			var k := .60 + q * .02; if k > e: break
			if World.water(l[1] + cos(s * TAU / S) * l[3] * k, l[2] + sin(s * TAU / S) * l[4] * k) == 0.0: e = k; break
		edge.append(minf(minf(e, R), brink)); cut_.append(brink < 8.0)
	var ed := edge.duplicate(); for s in S: if cut_[s]: for z in [s - 1, (s + 1) % S]: ed[z] = minf(ed[z], edge[s] + .01)
	edge = ed
	for r in range(1, nr + 1): for s in S: v.append(Vector3(cos(s * TAU / S) * l[3], 0, sin(s * TAU / S) * l[4]) * edge[s] * r / nr)
	for s in S: ix.append_array([0, 1 + s, 1 + (s + 1) % S])
	for r in nr - 1: for s in S: var a := 1 + r * S + s; var b := 1 + r * S + (s + 1) % S; ix.append_array([a, a + S, b, b, a + S, b + S])
	c.resize(v.size()); c.fill(Color(.5, .5, 0)); var lu := PackedVector2Array(); for q in v: lu.append(Vector2(q.x, q.z))
	add_mesh(v, c, ix, ice if l[0] == "icelake" else still, Vector3(l[1], l[5], l[2]), lu)
## a river is a ribbon that runs level from fall to fall. The pattern on it is measured along its own length, so it never stretches however long one plays
func river(P: Array) -> void:
	var n := P.size(); for i in n: if P[i][2] < .06: n = i; break
	var v := PackedVector3Array(); var c := PackedColorArray(); var u := PackedVector2Array(); var ix := PackedInt32Array(); var run := 0.0; var from := 0; var steep := []
	var side := func(i: int) -> Vector3: var a: Array = P[maxi(i - 2, 0)]; var b: Array = P[mini(i + 2, P.size() - 1)]; var f := Vector2(b[0] - a[0], b[1] - a[1]).normalized(); return Vector3(-f.y, 0, f.x)
	var row := func(o: Vector3, s: Vector3, w: float, l: float, fast: float) -> void: # as wide as the banks hold it
		var m := [1.12, 1.12]
		for z in 2:
			var g := -1.0 if z == 0 else 1.0; var f := .86
			for q in 9: var k := 1.16 - q * .05; var e: Vector3 = o + s * g * w * k; if World.h(e.x, e.z) > o.y - .25: f = k; break
			m[z] = f
		for k in 5: var x := lerpf(-m[0], m[1], k / 4.0) * w; v.append(o + s * x); u.append(Vector2(x, l)); c.append(Color(.5, .5, fast))
	for i in n:
		var o := Vector3(P[i][0], P[i][2], P[i][1]); var s: Vector3 = side.call(i); var st := Vector2(o.x - P[maxi(i - 1, 0)][0], o.z - P[maxi(i - 1, 0)][1]).length(); var dy: float = P[maxi(i - 1, 0)][2] - o.y; run += Vector2(st, dy).length(); var sl := clampf(dy / maxf(st, .1), 0, 2.0)
		if i and st < 1.6 and dy > 1.0: # a lip: the ribbon ends here, and begins again below, a little behind the falling water
			from = v.size(); var bk := Vector3(P[i - 1][0], o.y, P[i - 1][1]); row.call(bk + (bk - Vector3(P[maxi(i - 3, 0)][0], o.y, P[maxi(i - 3, 0)][1])).normalized() * -.8, s, P[i][3] * 1.15, run - 2.0, 1.0)
		elif i > 1 and sl > .55 and dy > 1.2: steep.append(i); from = v.size() # no ribbon here: the torrent has a shape of its own (chute.gd)
		row.call(o, s, P[i][3], run, clampf(sl * 1.6, 0.0, 1.0)); if v.size() - from >= 10: for k in 4: var q := v.size() - 10 + k; ix.append_array([q, q + 1, q + 5, q + 1, q + 6, q + 5])
	add_mesh(v, c, ix, run_, Vector3.ZERO, u); beds.append(P.slice(0, n))
	var a0 := -1
	for k in steep.size():
		if a0 < 0: a0 = steep[k]
		if k == steep.size() - 1 or steep[k + 1] > steep[k] + 2: Chute.make(P, a0, steep[k], self); a0 = -1
## what the river does to one who stands or swims in it: which way, how fast
var beds: Array = []
var rush := Vector3.ZERO
func murmur(p: Vector3) -> float:
	var bd := 1e9; for P: Array in beds: for i in range(0, P.size(), 2): var d = Vector2(P[i][0] - p.x, P[i][1] - p.z).length() - P[i][3]; if d < bd and absf(P[i][2] - p.y) < 30.0: bd = d
	return pow(clampf(1.0 - maxf(bd, 0.0) / 34.0, 0.0, 1.0), 1.5)
func current(p: Vector3) -> Vector3:
	for P: Array in beds:
		var b := -1; var bd := 400.0; for i in range(1, P.size()): var d := Vector2(P[i][0] - p.x, P[i][1] - p.z).length_squared(); if d < bd: bd = d; b = i
		if b < 0 or absf(P[b][2] - p.y) > 4.0: continue
		var a: Array = P[maxi(b - 2, 0)]; var e: Array = P[mini(b + 2, P.size() - 1)]; var f := Vector3(e[0] - a[0], 0, e[1] - a[1]); if f.length() < .1: continue
		var fl := f.length(); f /= fl; var x := absf((p.x - P[b][0]) * f.z - (p.z - P[b][1]) * f.x) / maxf(P[b][3], 1.0); if x > 1.15: continue
		var near := 0.0; for q in falls: near = maxf(near, smoothstep(16.0, 3.0, Vector2(q.o.x - p.x, q.o.z - p.z).length()) * float(p.y > q.p.y + 1.0)) # the lip of a fall draws everything to it
		return f * (1.9 + clampf((a[2] - e[2]) / fl, 0.0, .5) * 7.0 + near * 4.5) * (1.0 - .55 * x * x)
	return Vector3.ZERO
# ---------------------------------------------------------------- falling water
var falls := []; var fmat: ShaderMaterial; var smat: ShaderMaterial; var mmat: ShaderMaterial; var pmat: ShaderMaterial
func fall(F: Array) -> void: # name, x, z, along x, along z, half width, top, foot
	var o := Vector3(F[1], F[6], F[2]); var d := Vector3(F[3], 0, F[4]); var s := Vector3(-d.z, 0, d.x); var H: float = F[6] - F[7]; var w: float = F[5] * 1.08; var T := sqrt(2.0 * H / 9.8); var NX := 16; var NY := 16
	var v := PackedVector3Array(); var c := PackedColorArray(); var u := PackedVector2Array(); var ix := PackedInt32Array(); var l := 0.0; var last := Vector2(-1.6, 0)
	for j in NY + 1:
		var t := (j - 3) / float(NY - 3); var q := Vector2(-1.6 + j * .62, .03 - .02 * j) if j < 3 else Vector2(.25 + t * T * 1.7, -H * t * t - .02 - .12 * float(j == NY)); l += q.distance_to(last); last = q
		for i in NX + 1:
			var x := i / float(NX) * 2.0 - 1.0; var bow := (1.0 - x * x) * .55 * clampf(t, 0, 1) + sin(i * 2.3 + F[1]) * .16 * clampf(t * 2, 0, 1)
			v.append(o + d * (q.x + bow) + s * x * w * (1.0 + .05 * clampf(t, 0, 1)) + Vector3(0, q.y, 0)); u.append(Vector2(x * w, l)); c.append(Color(x * .5 + .5, clampf(t, 0, 1), 0))
	for j in NY: for i in NX: var a := j * (NX + 1) + i; ix.append_array([a, a + 1, a + NX + 1, a + 1, a + NX + 2, a + NX + 1])
	add_mesh(v, c, ix, fmat, Vector3.ZERO, u)
	var base := Vector3(o.x, F[7], o.z) + d * (.25 + T * 1.7); disc_(base + Vector3(0, .05, 0) + d * w * .22, w); mist(base, s, d, w, H); falls.append({"p": base, "o": o, "d": d, "s": s, "w": w, "H": H, "t": 0.0})
## where the land is steep but not sheer the water clings to it, white and quick
func slide(P: Array, i: int, s0: Vector3, s1: Vector3) -> void:
	var v := PackedVector3Array(); var c := PackedColorArray(); var u := PackedVector2Array(); var ix := PackedInt32Array(); var NX := 12
	for j in 5:
		var t := j / 4.0; var o := Vector3(P[i - 1][0], P[i - 1][2], P[i - 1][1]).lerp(Vector3(P[i][0], P[i][2], P[i][1]), t); var s := s0.lerp(s1, t)
		for k in NX + 1: var x := k / float(NX) * 2.0 - 1.0; var p: Vector3 = o + s * x * P[i][3] * 1.1; p.y = maxf(p.y, World.h(p.x, p.z)) + .22 + .2 * (1.0 - x * x); v.append(p); u.append(Vector2(x * P[i][3], Vector2(P[i][0], P[i][1]).length() * 0.0 + slid + t * Vector3(P[i][0] - P[i - 1][0], P[i][2] - P[i - 1][2], P[i][1] - P[i - 1][1]).length())); c.append(Color(x * .5 + .5, .5, 0))
	slid += Vector3(P[i][0] - P[i - 1][0], P[i][2] - P[i - 1][2], P[i][1] - P[i - 1][1]).length()
	for j in 4: for k in NX: var a := j * (NX + 1) + k; ix.append_array([a, a + 1, a + NX + 1, a + 1, a + NX + 2, a + NX + 1])
	add_mesh(v, c, ix, smat, Vector3.ZERO, u)
var slid := 0.0
func disc_(p: Vector3, r: float) -> MeshInstance3D: # the churned pool
	var v := PackedVector3Array([Vector3.ZERO]); var c := PackedColorArray([Color(0, 0, 0)]); var u := PackedVector2Array([Vector2.ZERO]); var ix := PackedInt32Array(); var S := 28
	for k in 2: for a in S: var q := Vector3(cos(a * TAU / S), 0, sin(a * TAU / S)) * r * (.6 + .65 * k); v.append(q); c.append(Color(0, (k + 1) * .5, 0)); u.append(Vector2(q.x, q.z))
	for a in S: var b := (a + 1) % S; ix.append_array([0, 1 + a, 1 + b, 1 + a, 1 + S + a, 1 + b, 1 + b, 1 + S + a, 1 + S + b])
	add_mesh(v, c, ix, pmat, p, u); return get_child(-1)
func mist(p: Vector3, s: Vector3, d: Vector3, w: float, H: float) -> void:
	var v := PackedVector3Array(); var c := PackedColorArray(); var u := PackedVector2Array(); var ix := PackedInt32Array(); var h := clampf(H * .75, 1.6, 9.0)
	for k in 3:
		var q := p + d * (.3 + k * 1.1); var b := v.size(); for z in [[-1, 0], [1, 0], [1, 1], [-1, 1]]: v.append(q + s * z[0] * w * (1.25 + k * .12) + Vector3(0, z[1] * h * (1.0 - k * .16) - .1, 0)); u.append(Vector2(z[0] * .5 + .5, z[1])); c.append(Color(k / 3.0, 0, 0))
		ix.append_array([b, b + 1, b + 2, b, b + 2, b + 3])
	add_mesh(v, c, ix, mmat, Vector3.ZERO, u)
## drops and clouds at the foot of the nearest falls; how loud they are
func spray(at: Vector3, dt: float) -> float:
	var loud := 0.0
	for f in falls:
		var D: float = f.p.distance_to(at); loud = maxf(loud, clampf(1.0 - (D - f.w) / (38.0 + f.H * 5.0), 0, 1) * f.get("k", 1.0)); if D > 75.0: continue
		f.t += dt * f.w * (2.2 if Game.quality > .4 else 1.2)
		while f.t > 1.0:
			f.t -= 1.0; var q: Vector3 = f.p + f.s * randf_range(-1, 1) * f.w * .95 + f.d * randf_range(-.4, .9)
			if randf() < .6: Game.fx.put(1, q, f.d * randf_range(.3, 2.2) + f.s * randf_range(-1, 1) + Vector3(0, randf_range(1.6, 3.4) + f.H * .18, 0), randf_range(.06, .14), .03, randf_range(.4, .8), Color(.92, .98, 1, .9), 10)
			else: Game.fx.put(0, q, f.d * 1.1 + Vector3(randf_range(-.4, .4), randf_range(.5, 1.3), 0), .5, 2.1, randf_range(.9, 1.6), Color(.93, .98, 1, .20), -.2, randf_range(-.5, .5), 1.0)
	return loud * loud
func add_mesh(v, c, ix, m, p, u = null) -> void:
	var A := []; A.resize(Mesh.ARRAY_MAX); A[Mesh.ARRAY_VERTEX] = v; A[Mesh.ARRAY_COLOR] = c; A[Mesh.ARRAY_INDEX] = ix; var nn := PackedVector3Array(); nn.resize(v.size()); nn.fill(Vector3.UP); A[Mesh.ARRAY_NORMAL] = nn; if u != null: A[Mesh.ARRAY_TEX_UV] = u
	var me := ArrayMesh.new(); me.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES, A); var i := MeshInstance3D.new(); i.mesh = me; i.material_override = m; i.position = p; i.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF; add_child(i)
func follow(p: Vector3) -> void: plane.position = Vector3(snappedf(p.x, 4.0), 0, snappedf(p.z, 4.0))
## how high the sea stands at a point, waves and all
func swell(x: float, z: float, storm := 0.0) -> float:
	var l := World.water(x, z); if l != 0.0: return l
	var dp := -World.h(x, z); var k = smoothstep(.5, 14.0, dp) * (1.0 + (storm if storm > 0.0 or not Game.sky else Game.sky.storm) * 1.6); var o := 0.0; var u := x; var v := z
	for n in 3:
		o = 0.0; var dx := 0.0; var dz := 0.0
		for w in W: var f: float = TAU / w[2] * (w[0] * u + w[1] * v) - w[4] * clk; o += w[3] * sin(f); dx += w[0] * w[3] * cos(f); dz += w[1] * w[3] * cos(f)
		u = x - dx * k; v = z - dz * k
	return o * k
func height(x: float, z: float, storm := 0.0) -> float: return swell(x, z, storm) + (stirred(x, z) if stir_n > 0 else 0.0)
## somebody fell in: a crater, a jet, and a ring that runs outwards and lifts all that floats
var drops: Array = [[0.0, 0.0, 99.0, 0.0], [0.0, 0.0, 99.0, 0.0], [0.0, 0.0, 99.0, 0.0], [0.0, 0.0, 99.0, 0.0]]; var stir_n := 0
func drop(p: Vector3, e: float) -> void:
	var o := 0; for i in 4: if drops[i][2] > drops[o][2]: o = i
	drops[o] = [p.x, p.z, 0.0, e]; stir_n = 4
func stirred(x: float, z: float) -> float:
	var o := 0.0
	for d in drops:
		var a: float = d[2]; var E: float = d[3]; if a > 7.0 or E < .01: continue
		var r := Vector2(x - d[0], z - d[1]).length(); var fr := a * 3.1; var w := .7 + a * .50; if r > fr + w * 3.0: continue
		var q := (r - fr) / w; o += E * .34 * exp(-a * .55) / (1.0 + r * .22) * smoothstep(0.0, .25, a) * exp(-q * q) * cos((r - fr) * 2.7)
	return o
func ripple(dt: float) -> void:
	if stir_n <= 0: return
	var u := PackedVector4Array(); stir_n = 0
	for d in drops: d[2] += dt; if d[2] < 7.0 and d[3] > 0.0: stir_n += 1
	for d in drops: u.append(Vector4(d[0], d[1], d[2], d[3] if d[2] < 7.0 else 0.0))
	for m in [mat, still, run_]: m.set_shader_parameter("drops", u)
const W := [[.8, .6, 34.0, .60, 1.25], [-.4, .92, 21.0, .33, 1.6], [.98, -.2, 12.0, .14, 2.1]]
## the waves of the picture and the waves things float on keep one clock
var clk := 0.0
func _physics_process(dt: float) -> void: clk = fposmod(clk + dt, 3600.0); ripple(dt)
var loud := 0.0
func _process(dt: float) -> void:
	if Game.cam and Engine.get_process_frames() % 12 == 0: var at := Game.cam.global_position; var q := Chute.heard(at); rush = Vector3(q.x, q.y, murmur(at)) if not Game.inside else Vector3.ZERO
	if Game.cam and not Game.inside: drift.go(dt)
	loud = spray(Game.cam.global_position, dt) if Game.cam and Game.fx and not Game.inside else 0.0
	mat.set_shader_parameter("clk", clk - (1.0 - Engine.get_physics_interpolation_fraction()) / Engine.physics_ticks_per_second)

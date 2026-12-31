class_name Lumber extends Node3D
## Felling a tree. Only the axe bites. Every blow opens the notch further; at the last one the trunk groans, tears, and the tree goes over as a tree does:
## slowly at first, then faster and faster, about the hinge of wood he has left standing, away from him. It crashes down, shakes, lies still; the leaves settle, and logs remain.
const KINDS := ["oak", "pine", "snowpine", "palm", "dead"]; const WOOD := Color(.86, .64, .38); const LONG := 90
var hits := {}; var falls := []; var parts := {}; var stumps := {}; var scars := {}; var tick := 0.0; var told := 0.0; var sharp := 0.0; var known := {}
## the trees of the wild are numbers in a list, those of the villages have names; both can be felled
func info(id) -> Dictionary:
	if id is String:
		var e: Array = Game.main.places.spots.get(id, []); if e.is_empty(): return {}
		return {"p": e[3].origin, "ry": e[3].basis.get_euler().y, "g": e[3].basis.y.length(), "v": str(e[4]).trim_suffix("_0"), "c": e[0].get_instance_custom_data(e[1])}
	var F = Game.main.flora; var s := int(id) * 8; if s + 8 > F.data.size(): return {}
	var p := Vector3(F.data[s], F.data[s + 1], F.data[s + 2]); var fam := ""; for k in F.head: if int(id) >= int(F.head[k].at) and int(id) < int(F.head[k].at) + int(F.head[k].n): fam = k
	var B0 := Vector2((floorf((p.x + 3072.0) / F.B) + .5) * F.B - 3072.0, (floorf((p.z + 3072.0) / F.B) + .5) * F.B - 3072.0); var W: Array = F.WEAR.get(World.region(World.on(B0.x, B0.y)), [0, 1, 4]); var h := hash(int(id)) if int(id) % 3 == 0 else hash(Vector2i(int(p.x / 24.0), int(p.z / 24.0)))
	return {"p": p, "ry": F.data[s + 3], "g": F.data[s + 4], "v": F.vk(fam, int(id)), "c": Color((W[absi(h) % W.size()] + .5) / 16.0, fposmod(int(id) * .618, 1.0), 0, 1)}
func away(id) -> void: # out of the world with the standing tree
	if id is String: Game.main.places.show_spot(id, false); Game.main.places.untrunk(info(id).p)
	else: Game.main.flora.fell(int(id))
func back(id) -> void:
	if id is String:
		Game.main.places.show_spot(id, true); var o := info(id); if o: Game.main.places.trunks.append([o.p, .4 * o.g])
	else: Game.main.flora.gone.erase(int(id)); var q := info(id); if q: Game.main.flora.anew(Vector2(q.p.x, q.p.z))
func need(g: float) -> int: return clampi(roundi(1.6 + g * 2.2), 3, 6)
## he strikes a tree with whatever he holds
func hew(t: Array, hard: bool) -> void:
	var fam := str(t[1]).rstrip("0123456789"); if fam not in KINDS: return
	var h: Player = Game.hero
	if h.arm != "axe":
		if Game.main.wrath.first() >= 0 and Game.flag("hmet") and told <= 0.0: told = 14.0; Game.hud.toast("Only an axe fells a tree. {weapon} changes what you hold." if Game.flag("arm_axe") else "Only an axe fells a tree. Hilde has one for you.", 4)
		return
	var id = t[2]; var p: Vector3 = t[0]; var g: float = t[3]; var v: String = info(id).v; var r: float = maxf(.16, Game.main.flora.TRUNK.get(v, [.35, 5.0])[0] * g * .92); var to := h.global_position - p; to.y = 0; to = to.normalized() if to.length() > .05 else Vector3.FORWARD
	var n: float = hits.get(id, 0.0) + (2.0 if hard else 1.0) * (2.0 if sharp > 0.0 else 1.0); hits[id] = n; var m := need(g); var c := p + to * r + Vector3(0, .80, 0); var side := to.cross(Vector3.UP)
	Snd.at("sfx_chop_%d" % (1 + randi() % 3), c, 5, randf_range(.90, 1.06) * (.92 if hard else 1.0)); Game.shake(.14 if not hard else .24); Game.rumble(.55, .09); Game.stop(.05)
	for i in 12 + 6 * int(hard): Game.fx.put(5, c + Game.fx.rv(.08), to * randf_range(1.6, 4.4) + side * randf_range(-2.2, 2.2) + Vector3(0, randf_range(1.0, 4.2), 0), randf_range(.05, .17), .04, randf_range(.6, 1.2), (WOOD if randf() < .7 else Color(.36, .24, .15)) * randf_range(.8, 1.15), 11, randf_range(-11, 11), .4)
	for i in 5: Game.fx.put(0, c, to * randf_range(.4, 1.4) + Game.fx.rv(.5), .10, .5, randf_range(.4, .8), Color(.88, .76, .56, .30), 0, 0, 2.0)
	Game.fx.leaves(p + Vector3(0, 4.6 * g, 0), 9, t[4], 1.7 * g); scar(id, p, to, r, n / m)
	if n >= m: hits.erase(id); timber(t, v, r, -to)
## the notch: pale wood, a dark line where the blade went in
func scar(id, p: Vector3, to: Vector3, r: float, k: float) -> void:
	var o: Node3D = scars.get(id); if o == null: o = Node3D.new(); add_child(o); scars[id] = o; for i in 3: var m := MeshInstance3D.new(); var s := SphereMesh.new(); s.radial_segments = 14; s.rings = 7; m.mesh = s; var q := StandardMaterial3D.new(); q.albedo_color = [Color(.80, .58, .33), Color(.93, .75, .48), Color(.24, .14, .08)][i]; q.roughness = 1.0; m.material_override = q; m.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF; o.add_child(m)
	k = clampf(k, .2, 1.0); o.global_transform = Transform3D(Basis(to.cross(Vector3.UP), Vector3.UP, to), p + Vector3(0, .80, 0) + to * r * .90)
	for i in 3: var m: MeshInstance3D = o.get_child(i); m.scale = [Vector3(r * (1.0 + .75 * k), .34 * (.5 + .6 * k), .16), Vector3(r * (.9 + .65 * k), .22 * (.5 + .6 * k), .20), Vector3(r * (.8 + .6 * k), .05 + .03 * k, .235)][i]; m.rotation.z = [.06, -.05, .02][i]
# ---------------------------------------------------------------- a tree in two: what stays and what falls
func split(v: String) -> Dictionary:
	if parts.has(v): return parts[v]
	var src: Mesh = Kit.M.get(v + "_0", Kit.M.get(v + "_1", Kit.M.get(v))); var leaf := ArrayMesh.new(); var wood := ArrayMesh.new(); var stump := ArrayMesh.new(); const CUT := .80; var rim := []; var top := src.get_aabb().end.y
	for i in src.get_surface_count():
		var mt := src.surface_get_material(i); var A := src.surface_get_arrays(i)
		if mt == Kit.leaf: leaf.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES, A, [], {}, src.surface_get_format(i) & ~Mesh.ARRAY_FLAG_COMPRESS_ATTRIBUTES); leaf.surface_set_material(leaf.get_surface_count() - 1, mt); continue
		for up in [true, false]:
			var o := {"v": PackedVector3Array(), "n": PackedVector3Array(), "c": PackedColorArray(), "u": PackedVector2Array(), "w": PackedVector2Array()}; var V: PackedVector3Array = A[Mesh.ARRAY_VERTEX]; var N: PackedVector3Array = A[Mesh.ARRAY_NORMAL]; var C = A[Mesh.ARRAY_COLOR]; var U = A[Mesh.ARRAY_TEX_UV]; var W = A[Mesh.ARRAY_TEX_UV2]; var X: PackedInt32Array = A[Mesh.ARRAY_INDEX]
			for f in range(0, X.size(), 3):
				var P := []; for k in 3: var a := X[f + k]; P.append([V[a], N[a], C[a] if C else Color.WHITE, U[a] if U else Vector2.ZERO, W[a] if W else Vector2.ZERO])
				var Q := []
				for k in 3:
					var a: Array = P[k]; var b: Array = P[(k + 1) % 3]; var da: float = (a[0].y - CUT) * (1.0 if up else -1.0); var db: float = (b[0].y - CUT) * (1.0 if up else -1.0); if da >= 0: Q.append(a)
					if da * db < 0: var t := da / (da - db); var z := []; for e in 5: z.append(a[e].lerp(b[e], t) if e < 4 else a[e]); Q.append(z); if up and Vector2(z[0].x, z[0].z).length() < 1.4: rim.append(z[0])
				for k in range(1, Q.size() - 1): for z in [Q[0], Q[k], Q[k + 1]]: o.v.append(z[0]); o.n.append(z[1]); o.c.append(z[2]); o.u.append(z[3]); o.w.append(z[4])
			if o.v.is_empty(): continue
			var B := []; B.resize(Mesh.ARRAY_MAX); B[Mesh.ARRAY_VERTEX] = o.v; B[Mesh.ARRAY_NORMAL] = o.n; B[Mesh.ARRAY_COLOR] = o.c; B[Mesh.ARRAY_TEX_UV] = o.u; B[Mesh.ARRAY_TEX_UV2] = o.w; var me: ArrayMesh = wood if up else stump; me.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES, B); me.surface_set_material(me.get_surface_count() - 1, Kit.solid)
	var c := Vector3.ZERO; for z in rim: c += z / rim.size()
	var rr := .0; for z in rim: rr = maxf(rr, Vector2(z.x - c.x, z.z - c.z).length())
	var ring := rim.map(func(z): return [atan2(z.z - c.z, z.x - c.x), Vector2(z.x - c.x, z.z - c.z).length()]); ring.sort_custom(func(a, b): return a[0] < b[0])
	for up in [true, false]: # the cut: rings of years, splinters where it tore
		if ring.size() < 3: break
		var st := SurfaceTool.new(); st.begin(Mesh.PRIMITIVE_TRIANGLES); var sg := -1.0 if up else 1.0; const RG := 7
		for k in ring.size():
			var a: Array = ring[k]; var b: Array = ring[(k + 1) % ring.size()]
			for j in RG:
				var q := []; for e in [[a, j], [b, j], [b, j + 1], [a, j + 1]]: var f: float = e[1] / float(RG); q.append(c + Vector3(cos(e[0][0]), 0, sin(e[0][0])) * e[0][1] * f + Vector3(0, sg * (.05 * absf(sin(e[0][0] * 5.0 + f * 9.0)) * f + .10 * maxf(0.0, cos(e[0][0] * 3.0 + 1.0)) * smoothstep(.2, .6, f) * smoothstep(1.0, .7, f)), 0))
				var col := WOOD * (.98 if j % 2 else .74) if j < RG - 1 else Color(.42, .28, .17); st.set_normal(Vector3(0, sg, 0)); st.set_color(Color(col.r, col.g, col.b, 1)); st.set_uv(Vector2.ZERO); st.set_uv2(Vector2(21, 0)); for z in ([0, 1, 2, 0, 2, 3] if sg > 0 else [0, 2, 1, 0, 3, 2]): st.add_vertex(q[z])
		st.set_material(Kit.solid); st.commit(wood if up else stump)
	parts[v] = {"leaf": leaf, "wood": wood, "stump": stump, "cut": CUT, "top": top, "r": rr}; return parts[v]
func part(me: Mesh, q: Dictionary) -> Node3D:
	var mm := MultiMesh.new(); mm.transform_format = MultiMesh.TRANSFORM_3D; mm.use_custom_data = true; mm.mesh = me; mm.instance_count = 1; mm.set_instance_transform(0, Transform3D.IDENTITY); mm.set_instance_custom_data(0, q.c)
	var m := MultiMeshInstance3D.new(); m.multimesh = mm; m.extra_cull_margin = 4.0; return m
# ---------------------------------------------------------------- the fall
func way(p: Vector3, d: Vector3, L: float) -> Vector3: # away from him; but not onto a roof if it can be helped
	for a in [0.0, .5, -.5, 1.0, -1.0, 1.5, -1.5]:
		var e := d.rotated(Vector3.UP, a); var ok := true
		for q in Game.main.wrath.houses: if ok: for k in 4: if Vector2(q.p.x - p.x - e.x * L * k / 3.0, q.p.z - p.z - e.z * L * k / 3.0).length() < 6.5: ok = false; break
		if ok: return e
	return d
func timber(t: Array, v: String, r: float, dir: Vector3) -> void:
	var p: Vector3 = t[0]; var id = t[2]; var g: float = t[3]; var q := split(v); var of := info(id); var L: float = q.top * g; dir = way(p, dir, L); var ry: float = of.ry; var cut: float = q.cut * g; var o := Node3D.new(); add_child(o); o.global_position = p + Vector3(0, cut, 0) + dir * r; var B := Basis(Vector3.UP, ry).scaled(Vector3.ONE * g); var off := -Vector3(0, cut, 0) - dir * r
	var wood := part(q.wood, of); var leaf := part(q.leaf, of); for m in [wood, leaf]: o.add_child(m); m.transform = Transform3D(B, off)
	away(id); var C: Array = Game.flags.get("cut", []); C.append(id); if C.size() > LONG: back(C[0]); known.erase(C[0]); C.pop_front()
	Game.flags["cut"] = C; known[id] = 1; stand(id); if scars.has(id): scars[id].queue_free(); scars.erase(id)
	var far := p + dir * L * .72; var e := atan2(World.h(far.x, far.z) + 1.0 * g - World.h(p.x, p.z) - r, L * .72)
	falls.append({"o": o, "wood": wood, "leaf": leaf, "p": p, "d": dir, "ax": Vector3.UP.cross(dir).normalized(), "L": L, "g": g, "r": r, "cut": cut, "th": .0, "w": 0.0, "t": 0.0, "st": 0, "end": PI * .5 - e, "col": t[4], "n": 1 if g < .8 else 2 if g < 1.25 else 3, "hit": [], "bn": 0})
	Snd.at("sfx_tree_fall", p + Vector3(0, 1.5, 0), 9, clampf(1.12 - g * .12, .82, 1.1)); Game.shake(.12)
func _process(dt: float) -> void:
	told -= dt; sharp = maxf(0.0, sharp - dt); tick -= dt; if tick < 0.0: tick = .8; near()
	for f in falls.duplicate(): fall(f, minf(dt, .05))
func fall(f: Dictionary, dt: float) -> void:
	f.t += dt; var o: Node3D = f.o; var crown: Vector3 = o.global_position + (Vector3.UP.rotated(f.ax, f.th)) * f.L * .68
	if f.st == 0: # it groans and leans, fibre after fibre
		f.th = .05 * smoothstep(0.0, 1.45, f.t) + .006 * sin(f.t * 21.0) * smoothstep(.2, 1.4, f.t)
		if randf() < dt * 14.0: Game.fx.leaves(crown + Game.fx.rv(1.6 * f.g), 1, f.col, .5)
		if randf() < dt * 9.0: Game.fx.put(5, o.global_position, Game.fx.rv(1.6) + Vector3(0, 1.4, 0), .06, .03, .6, WOOD, 10, 8)
		if f.t > 1.45: f.st = 1; f.w = .16; Game.shake(.2); Game.rumble(.4, .3); for i in 14: Game.fx.put(5, o.global_position - f.d * f.r + Game.fx.rv(.12), Game.fx.rv(2.4) + Vector3(0, 2.6, 0), randf_range(.05, .16), .03, .9, WOOD * randf_range(.8, 1.1), 11, randf_range(-9, 9))
	elif f.st == 1: # as a pendulum stood on its head: nothing pushes it but its own weight, only the air holds the crown a little
		f.w += (1.5 * 9.8 / f.L * sin(f.th) * 1.12 - .30 * f.w * absf(f.w)) * dt; f.th += f.w * dt; var u := smoothstep(.75, 1.30, f.th); o.position.y = lerpf(f.p.y + f.cut, World.h(f.p.x, f.p.z) + f.r * .75, u * u); var z: Vector3 = f.p + f.d * (f.r + .55 * f.g * u); o.position.x = z.x; o.position.z = z.z
		for i in 5: if randf() < dt * 60.0 * minf(1.0, f.w): Game.fx.put(4, crown + Game.fx.rv(1.9 * f.g), Game.fx.rv(1.0) - Vector3(0, .4, 0), randf_range(.13, .24), .11, randf_range(1.2, 2.8), f.col * randf_range(.7, 1.15), 1.3, randf_range(-5, 5), 1.8)
		Game.stir(crown, 3.4)
		if f.th > .9: crush(f)
		if f.th >= f.end: f.th = f.end; land(f)
	elif f.st == 2: # it heaves once more, and lies still
		f.w -= 5.2 * dt; f.th -= f.w * dt
		if f.th >= f.end and f.w < 0: f.th = f.end; f.bn += 1; f.w = -f.w * .30; Game.shake(.10 / f.bn); if f.bn > 2: f.st = 3; f.t = 0.0
	elif f.st == 3:
		if f.t > 1.3: # the leaves let go and settle
			var k := clampf((f.t - 1.3) / 1.5, 0, 1); var y: float = lerpf(1.0, .03, k * k * (3.0 - 2.0 * k)); var m: Node3D = f.leaf; var T0: Transform3D = f.get("lt", m.global_transform); f["lt"] = T0; var gy: float = World.h(f.p.x, f.p.z); m.global_transform = Transform3D(Basis(Vector3(T0.basis.x.x, T0.basis.x.y * y, T0.basis.x.z), Vector3(T0.basis.y.x, T0.basis.y.y * y, T0.basis.y.z), Vector3(T0.basis.z.x, T0.basis.z.y * y, T0.basis.z.z)), Vector3(T0.origin.x, gy + (T0.origin.y - gy) * y - .12 * k, T0.origin.z))
			if randf() < dt * 30.0 * (1.0 - k): var a: Vector3 = f.p + f.d * f.L * randf_range(.45, 1.0) + Game.fx.rv(1.6 * f.g); a.y = World.h(a.x, a.z) + randf_range(.3, 1.8); Game.fx.leaves(a, 2, f.col, .5)
		if f.t > 2.8: logs(f)
	o.basis = Basis(f.ax, f.th)
## whoever stands where it comes down
func crush(f: Dictionary) -> void:
	for w in Game.foes + Game.wild + [Game.hero]:
		if not is_instance_valid(w) or f.hit.has(w): continue
		var q: Vector3 = w.global_position - f.p; var a := clampf(q.dot(f.d), f.r + .8, f.L); if a * cos(f.th) > 3.2 or (q - f.d * a).length() > 1.5 or q.dot(f.d) < 1.2: continue
		f.hit.append(w)
		if w == Game.hero: w.hit(2, f.p, true)
		elif w.alive(): w.hurt(6.0, f.p, true)
func land(f: Dictionary) -> void:
	f.st = 2; f.w = f.w * .20; var D: float = Game.hero.global_position.distance_to(f.p + f.d * f.L * .5); var m: Vector3 = f.p + f.d * f.L * .6; Snd.at("sfx_tree_land_%d" % (1 + randi() % 2), m, 10, clampf(1.10 - f.g * .10, .84, 1.08)); Game.shake(clampf(.75 - D * .012, .1, .7) * minf(1.2, f.g)); Game.rumble(.9, .3); Game.stir(m, 6.0)
	for i in 34: # the ground jumps along the whole trunk
		var a: Vector3 = f.p + f.d * f.L * randf_range(.15, 1.0) + f.ax * randf_range(-.6, .6) * f.g; a.y = World.h(a.x, a.z) + .1; Game.fx.put(0, a, f.ax * randf_range(-3.2, 3.2) + Vector3(0, randf_range(.6, 1.8), 0), .9, randf_range(2.6, 4.6) * f.g, randf_range(1.2, 2.4), Color(.66, .58, .42, .50) if World.under(a.x, a.z) != 3 else Color(.94, .96, 1, .5), -.05, randf_range(-.6, .6), 1.7)
	for i in 190: # and the crown bursts
		var a: Vector3 = f.p + f.d * f.L * randf_range(.45, 1.02) + f.ax * randf_range(-2.0, 2.0) * f.g; a.y = World.h(a.x, a.z) + randf_range(.2, 2.2); Game.fx.put(4, a, f.ax * randf_range(-6.5, 6.5) + f.d * randf_range(-2.0, 5.0) + Vector3(0, randf_range(1.5, 7.5), 0), randf_range(.14, .30), .13, randf_range(1.6, 3.8), f.col * randf_range(.7, 1.2), 1.7, randf_range(-6, 6), 1.5)
	for i in 26: var a: Vector3 = f.p + f.d * f.L * randf_range(.4, .95); a.y = World.h(a.x, a.z) + .4; Game.fx.put(5, a, f.ax * randf_range(-3.4, 3.4) + Vector3(0, randf_range(2.0, 5.0), 0), randf_range(.08, .26), .06, randf_range(.7, 1.3), Color(.40, .27, .17) * randf_range(.8, 1.3), 11, randf_range(-9, 9), .4)
func logs(f: Dictionary) -> void:
	falls.erase(f); var L: Array = Game.flags.get("logs", [])
	for i in f.n: var a: Vector3 = f.p + f.d * (f.r + .9 + f.L * .52 * (i + .5) / f.n); L.append([snappedf(a.x, .1), snappedf(a.z, .1)]); a.y = World.h(a.x, a.z) + .3; Game.fx.chips(a, 9, WOOD); Game.fx.dust(a, 3)
	Game.flags["logs"] = L; Snd.at("sfx_crate_2", f.p, 2, .85); f.o.queue_free(); Game.main.wrath.agree(); Game.keep()
# ---------------------------------------------------------------- what he has felled stays felled, for a long while
func stand(id) -> void:
	if stumps.has(id): return
	var q := info(id); if q.is_empty(): return
	var m := part(split(q.v).stump, q); add_child(m); m.global_transform = Transform3D(Basis(Vector3.UP, q.ry).scaled(Vector3.ONE * q.g), q.p); stumps[id] = m
func off(id, h: Vector3) -> float: var q := info(id); return 1e9 if q.is_empty() else Vector2(q.p.x - h.x, q.p.z - h.z).length()
func near() -> void:
	var h := Game.hero.global_position; var want := {}
	for a in Game.flags.get("cut", []): want[a if a is String else int(a)] = 1
	for id in want: if not known.has(id): known[id] = 1; away(id)
	for id in known.keys(): if not want.has(id): known.erase(id); back(id)
	for id in want: if off(id, h) < 95.0: stand(id)
	for id in stumps.keys(): if not want.has(id) or off(id, h) > 120.0: stumps[id].queue_free(); stumps.erase(id)
	for id in scars.keys(): if off(id, h) > 60.0: scars[id].queue_free(); scars.erase(id); hits.erase(id)

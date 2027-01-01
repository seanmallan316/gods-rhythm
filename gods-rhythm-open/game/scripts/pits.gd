class_name Pits extends Node3D
## Where stars came down. Every one leaves a bowl in the land that stays for ever: one can walk down into it, no grass grows there, the save knows it.
const R := 6.4; const DEEP := 2.3; const FAR := 230.0
static var P := PackedVector3Array() # for the grass (sward.gd): x, z, how wide
var dug := {}; var tick := 0.0
static func key(v) -> String: return "%.1f_%.1f" % [v[0], v[1]]
static func bare(x: float, z: float) -> bool:
	for q in P: if (x - q.x) * (x - q.x) + (z - q.y) * (z - q.y) < q.z * q.z: return true
	return false
## a star has struck: the land opens this instant. Gives back what its glowing ground is painted with
func strike(v: Vector3) -> Dictionary:
	var L: Array = Game.flags.get("pits", []); var q := [snappedf(v.x, .1), snappedf(v.z, .1)]; L.append(q); Game.flags["pits"] = L; var d := dig(q); d.hot = 1.0; done([d]); show_(d); tick = 0.0; return d
## the land must be what the save says: after loading, after a new beginning
func agree() -> void:
	var W := {}; for q in Game.flags.get("pits", []): W[key(q)] = q
	var ch := []
	for k in dug.keys(): if not W.has(k): var d: Dictionary = dug[k]; write(d, d.old, d.old0); if d.n: d.n.queue_free()
	for k in dug.keys(): if not W.has(k): ch.append(dug[k]); dug.erase(k)
	for k in W: if not dug.has(k): ch.append(dig(W[k]))
	if ch: done(ch)
func dig(q: Array) -> Dictionary:
	var c := Vector2(q[0], q[1]); var i0 := int((c.x - 12.0 + 3072.0) / 2.0); var j0 := int((c.y - 12.0 + 3072.0) / 2.0); const W := 14; var o := PackedInt32Array(); var o0 := PackedInt32Array(); var g := PackedInt32Array(); var g0 := PackedInt32Array(); var mid := World.h(c.x, c.y)
	for j in W:
		for i in W:
			var a := ((j0 + j) * 3072 + i0 + i) * 2; var v := World.hb.decode_u16(a); var v0 := World.hb0.decode_u16(a); var d := Vector2((i0 + i) * 2.0 - 3072.0, (j0 + j) * 2.0 - 3072.0).distance_to(c) / R; var e := 0.0
			if d < 1.0: e = -DEEP * pow(1.0 - d * d, .85) + (mid - (v * .009765774013885 - 120.0)) * .5 * (1.0 - d * d)
			e += .62 * exp(-pow((d - 1.14) / .24, 2.0)); var s := int(round(e / .009765774013885)); o.append(v); o0.append(v0); g.append(clampi(v + s, 0, 65535)); g0.append(clampi(v0 + s, 0, 65535))
	var D := {"c": c, "i": i0, "j": j0, "w": W, "old": o, "old0": o0, "n": null, "hot": 0.0, "mat": null}; write(D, g, g0); dug[key(q)] = D; return D
func write(d: Dictionary, g: PackedInt32Array, g0: PackedInt32Array) -> void:
	for j in d.w: for i in d.w: var a: int = ((d.j + j) * 3072 + d.i + i) * 2; World.hb.encode_u16(a, g[j * d.w + i]); World.hb0.encode_u16(a, g0[j * d.w + i])
	World.widen(d.i, d.j, d.w)
func done(L: Array) -> void:
	var n := PackedVector3Array(); for k in dug: n.append(Vector3(dug[k].c.x, dug[k].c.y, R * 1.32))
	P = n; World.redraw(); for d in L: Game.main.terrain.forget(d.c, 14.0); Game.main.flora.reland(d.c, 9.0)
	if Game.hero: Game.main.terrain.firm(Game.hero.global_position, true)
func _process(dt: float) -> void:
	for k in dug: # the ground cools down slowly
		var d: Dictionary = dug[k]
		if d.hot > 0.0: d.hot = maxf(0.0, d.hot - dt * (.05 if d.hot > .5 else .006)); if d.mat: d.mat.set_shader_parameter("heat", d.hot)
	tick -= dt; if tick > 0.0: return
	tick = .6; agree(); var p: Vector3 = Game.cam.global_position
	var b := 1e9; var g := Vector4.ZERO
	for k in dug:
		var d: Dictionary = dug[k]; var l: float = d.c.distance_to(Vector2(p.x, p.z)); if l < b: b = l; g = Vector4(d.c.x, d.c.y, R * 1.3, 0)
		if l < FAR and d.n == null: show_(d)
		elif l > FAR + 40.0 and d.n: d.n.queue_free(); d.n = null; d.mat = null
	RenderingServer.global_shader_parameter_set("pit0", g)
## burnt, torn earth: laid on the bowl, finer than the land itself; clods, stones, and splinters of the star in the middle
func show_(d: Dictionary) -> void:
	if d.n: return
	var v := PackedVector3Array(); var u := PackedVector2Array(); var ix := PackedInt32Array(); const G := 15; const S := 52; var c: Vector2 = d.c; var y0 := World.h(c.x, c.y); var r := RandomNumberGenerator.new(); r.seed = hash(key([c.x, c.y])); var f1 := r.randf() * TAU; var f2 := r.randf() * TAU
	for g in G:
		for s in S:
			var a := s * TAU / S; var k := g / (G - 1.0); var l := .12 + k * R * 1.46 * (1.0 + (.07 * sin(a * 5.0 + f1) + .05 * sin(a * 11.0 + f2)) * k); var x := c.x + cos(a) * l; var z := c.y + sin(a) * l
			var up := .07 + .05 * (1.0 - k) + (.20 * sin(a * 7.0 + f1) * sin(a * 3.0 + f2) + .16 * r.randf()) * exp(-pow((k - .74) / .15, 2.0)) + .05 * r.randf() * smoothstep(.1, .3, k) - .16 * smoothstep(.90, 1.0, k); v.append(Vector3(x - c.x, World.h(x, z) - y0 + up, z - c.y)); u.append(Vector2(k, s / float(S)))
	for g in G - 1: for s in S: var a := g * S + s; var b := g * S + (s + 1) % S; ix.append_array([a, b, a + S, b, b + S, a + S])
	var st := SurfaceTool.new(); st.begin(Mesh.PRIMITIVE_TRIANGLES); for i in ix: st.set_uv(u[i]); st.set_smooth_group(0); st.add_vertex(v[i])
	st.index(); st.generate_normals(); var n := Node3D.new(); add_child(n); n.position = Vector3(c.x, y0, c.y); var m := MeshInstance3D.new(); m.mesh = st.commit(); d.mat = Kit.sm("crater"); d.mat.set_shader_parameter("heat", d.hot); m.material_override = d.mat; n.add_child(m); d.n = n
	for i in 19:
		var a := i * TAU / 19 + r.randf() * .3; var l := r.randf_range(R * .80, R * 1.34) if i % 4 else r.randf_range(1.6, 3.6); var q := World.on(c.x + cos(a) * l, c.y + sin(a) * l) - n.position; var b := Kit.node(["rock0", "rock1"][i % 2], q - Vector3(0, .12, 0), 0.0, r.randf_range(.22, .62) * (1.0 if i % 4 else .6)); n.add_child(b); b.rotation = Vector3(r.randf_range(-.5, .5), r.randf() * TAU, r.randf_range(-.5, .5))

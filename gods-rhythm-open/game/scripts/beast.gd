class_name Beast extends Node3D
## Four legs that really step, a neck that looks about, wings that beat. Darach, the wild ponies, the Rimewing, Neve and the kitten.
var kind := "darach"; var sk: Skeleton3D; var J := {}; var B := {}; var rest := {}; var size := 1.0; var face := 0.0; var v := 0.0; var ph := randf(); var t := randf() * 50; var mat: ShaderMaterial; var fly := 0.0; var fly_to := 0.0; var pitch := 0.0; var graze := 0.0; var graze_to := 0.0; var look := Vector2.ZERO; var bank := 0.0; var turnv := 0.0; var wall := 0.0; var beat := 0.0; var air := 0.0; var vy := 0.0; var LL := .6; var stage := 0.0; var up := Vector3.UP; var lastp := Vector3.ZERO; var far := false; var step0 := 0; var mi: MeshInstance3D; var shapes := {}; var says := false; var ope := 0.0; var rnd := 0.0; var gill := 0.0; var yawn := -1.0; var yawnt := randf_range(9, 20); var fixed := []
const GR := {"cloudwool": .55, "fernhorn": 1.70, "lanternback": .40, "thornback": .40, "stormhorn": .95, "rimebear": .50}
static func make(k: String, h: float) -> Beast:
	var b := Beast.new(); b.kind = k; b.J = JSON.parse_string(FileAccess.get_file_as_string("res://things/%s.json" % k)); var m: Node3D = (load("res://things/%s.glb" % k) as PackedScene).instantiate(); b.add_child(m); b.sk = m.find_children("*", "Skeleton3D", true, false)[0]; var top := 0.0; for q in b.J: top = maxf(top, b.J[q][1])
	var mi: MeshInstance3D = m.find_children("*", "MeshInstance3D", true, false)[0]; b.size = h / mi.mesh.get_aabb().size.y; m.scale = Vector3.ONE * b.size; b.mat = ShaderMaterial.new(); b.mat.shader = load("res://shaders/person.gdshader"); b.mat.set_shader_parameter("tex", (mi.mesh.surface_get_material(0) as BaseMaterial3D).albedo_texture); mi.material_override = b.mat; mi.extra_cull_margin = 3.0; b.mi = mi; for i in mi.mesh.get_blend_shape_count(): b.shapes[str(mi.mesh.get_blend_shape_name(i))] = i
	if b.shapes: b.maw(0.0)
	for i in b.sk.get_bone_count(): b.B[b.sk.get_bone_name(i)] = i
	b.LL = b.J.FLa[1]; return b
func set_b(n: String, e: Vector3) -> void: if B.has(n): sk.set_bone_pose_rotation(B[n], Quaternion.from_euler(e))
## the mouth of one who speaks (tools/talkers.py). Neve's is soft all round: it opens slowly, rounds where a word is round, and now and then, when nobody talks to her, she yawns as an axolotl does: gills back, gills out, and then everything opens
func shape(n: String, v: float) -> void: if shapes.has(n): mi.set_blend_shape_value(shapes[n], clampf(v, 0.0, 1.0))
func maw(dt: float) -> void:
	var on := says and Snd.voice.playing; var m := Snd.mouth() if on else Vector2.ZERO; var soft := kind == "neve"; var wide := 0.0
	ope = lerpf(ope, clampf(m.x * (1.0 if soft else 1.15), 0.0, 1.0) if on else 0.0, 1.0 - exp(-dt * (15.0 if soft else 21.0))); rnd = lerpf(rnd, clampf(-m.y * 1.3, 0.0, 1.0) if on else 0.0, 1.0 - exp(-dt * 11.0))
	if soft:
		if on or says: yawnt = maxf(yawnt, 6.0); yawn = -1.0
		yawnt -= dt; if yawnt < 0.0: yawnt = randf_range(22, 45); yawn = 0.0
		var g := .10 * sin(t * .9) + .05 * sin(t * 2.3) - .25 * ope
		if yawn >= 0.0: yawn += dt; wide = smoothstep(.9, 2.3, yawn) * (1.0 - smoothstep(3.0, 3.9, yawn)); g += -.75 * smoothstep(.1, .5, yawn) * (1.0 - smoothstep(.8, 1.3, yawn)) + .30 * wide; if yawn > 4.2: yawn = -1.0
		gill = lerpf(gill, g, 1.0 - exp(-dt * 7.0))
	var o := maxf(ope * .92, smoothstep(0.0, .5, wide)); var gp := maxf(smoothstep(.45, 1.0, wide), maxf(0.0, ope - .88) * 1.5); var r := rnd * smoothstep(.05, .4, ope) * (1.0 - wide)
	if fixed: o = fixed[0]; r = fixed[1]; gp = fixed[2]
	shape("shut", 1.0 - o); shape("round", r * o); shape("gape", gp)
func N(s: float, p: float) -> float: return sin(t * s + p) * .5 + sin(t * s * 2.37 + p * 1.7) * .3 + sin(t * s * 4.9 + p * 3.1) * .2
func pose(dt: float) -> void:
	t += dt; fly = lerpf(fly, fly_to, 1 - exp(-dt * 5)); graze = lerpf(graze, graze_to, 1 - exp(-dt * 2.4)); if far: return
	var L := LL * size; var run := smoothstep(3.0, 7.5, v) if kind not in GR else smoothstep(1.0, 2.3, v / sqrt(9.8 * L)); if kind == "lanternback": run = 0.0
	var mv := smoothstep(.05, .5, v) * (1 - fly); var stride := L * lerpf(1.15, 2.5, run); var duty := lerpf(.62, .38, run); ph = fposmod(ph + dt * v / stride * duty, 1.0); var P := ph * TAU; beat += dt * lerpf(5.0, 9.5, clampf(vy * .3 + .4, 0, 1)); var gal := run
	var bob := mv * lerpf(sin(P * 2) * .012, sin(P + .6) * .06, gal) * LL * 1.5; sk.set_bone_pose_position(B.hip, Vector3(0, J.hip[1] + bob + fly * sin(beat) * -.04, J.hip[2])); var br := sin(t * (1.5 + run * 3)); set_b("hip", Vector3(gal * sin(P + .4) * .15 * mv - fly * .06, 0, turnv * .03)); set_b("spine", Vector3(-gal * sin(P + .9) * .13 * mv + br * .01, turnv * .10, 0)); set_b("chest", Vector3(graze * (.10 if kind != "fernhorn" else .30) - gal * sin(P + .5) * .11 * mv, turnv * .10, 0))
	var ne := 1.0 if kind == "darach" else .6; var nd := mv * lerpf(sin(P * 2 + .8) * .06, sin(P + .2) * .17, gal); set_b("neck", Vector3((graze * GR.get(kind, 1.25 if kind == "darach" else .5)) - nd * .6 - look.y * .4 + run * .16 * ne, look.x * .45 + turnv * .16, 0)); set_b("head", Vector3((graze * .3 + graze * sin(t * 7) * .04) + nd * .5 - look.y * .6, look.x * .55, N(.4, 2) * .06)); set_b("jaw", Vector3(graze * (.15 + .15 * sin(t * 7)) + maxf(0, stage) * .4, 0, 0))
	if shapes: maw(dt)
	if kind == "neve":
		for s in ["eL", "eR"]: var k := 1.0 if s == "eL" else -1.0; set_b(s, Vector3(N(.9, k) * .05, k * -(gill + run * -.3), k * N(.7, 2.0 + k) * .07))
	else: for s in ["eL", "eR"]: set_b(s, Vector3(-run * .35 + N(.7, 1.0 if s == "eL" else 4.0) * .16, 0, N(.5, 3) * .1)); 
	var ty := N(.6, 4) * .30 * (1 - run * .5) - turnv * .25; for i in 4: set_b("t%d" % (i + 1), Vector3((-run * .16 - fly * .2 if i == 0 else 0.0) + N(.5, 7 + i) * .06, ty * (1.0 + i * .25) + sin(t * 1.9 - i * .9) * .08, 0))
	if B.has("wLa"):
		var fo := 1 - fly; var fl := sin(beat) * fly; for s in [1.0, -1.0]: var q := "wL" if s > 0 else "wR"; sk.set_bone_pose_rotation(B[q + "a"], Quaternion(Vector3.RIGHT, fo * .17) * Quaternion(Vector3.BACK, s * 1.08 * fo) * Quaternion(Vector3.UP, s * 1.25 * fo) * Quaternion(Vector3.BACK, s * (fl * .62 - fly * .12))); sk.set_bone_pose_scale(B[q + "a"], Vector3.ONE * (1.0 - .32 * fo)); set_b(q + "b", Vector3(0, s * fo * .2, s * (sin(beat - .7) * .42 * fly - fo * .3))); set_b(q + "c", Vector3(0, s * fo * .15, s * (sin(beat - 1.5) * .52 * fly - fo * .2)))
	var W := [.25, .75, 0.0, .5]; var F := [.42, .55, 0.0, .12]; var id := 0
	for l in ["FL", "FR", "HL", "HR"]:
		var p := fposmod(ph + lerpf(W[id], F[id], run), 1.0); id += 1; var sw := (p - duty) / (1 - duty) if p > duty else -1.0; var half := stride / size * .5; var z := half * (1 - 2 * p / duty) if sw < 0 else lerpf(-half, half, smoothstep(0, 1, sw)); var h := 0.0 if sw < 0 else sin(sw * PI) * .22 * LL * lerpf(1, 1.5, run); z *= mv; h *= mv; var roll := (smoothstep(.72, 1.0, p / duty) * .6 if sw < 0 else lerpf(.6, -.28, smoothstep(0, .75, sw))) * mv
		var front: bool = l[0] == "F"; var a := v3(J[l + "a"]); var b := v3(J[l + "b"]); var c := v3(J[l + "c"]); var toe := v3(J[l + "d"]); var foot := Vector3(toe.x, toe.y + h, lerpf(toe.z, a.z + (toe.z - a.z) * .5, mv * .7) + z); if fly > .01 or air > .01: var q := maxf(fly, air); foot = foot.lerp(Vector3(toe.x, a.y - LL * (.52 if front else .62), a.z + LL * (.24 if front else -.34)), q); roll = lerpf(roll, .8, q)
		if id - 1 != step0 and sw < 0 and p < .12 and v > .5 and fly < .3: step0 = id - 1; if Game.hero and global_position.distance_to(Game.hero.global_position) < 25: Snd.at("sfx_hoof" if kind in ["darach", "stormhorn"] else "sfx_step_grass_1", global_position, -13 + run * 6 if kind in ["darach", "stormhorn"] else -26, randf_range(.9, 1.1))
		var par := sk.get_bone_parent(B[l + "a"]); var pg := sk.get_bone_global_pose(par); var A := pg * (a - v3(J["chest" if front else "hip"])); var ank := foot + Basis.from_euler(Vector3(roll, 0, 0)) * (c - toe); var l0 := a.distance_to(b); var l1 := b.distance_to(c); var d := ank - A; var m := clampf(d.length(), absf(l0 - l1) + .01, (l0 + l1) * .995); var n := d.normalized(); var bend := (b - a) - (c - a).normalized() * (b - a).dot((c - a).normalized()); bend = pg.basis * bend.normalized(); bend = (bend - n * bend.dot(n)).normalized(); var co := clampf((l0 * l0 + m * m - l1 * l1) / (2 * l0 * m), -1, 1); var kn := A + n * l0 * co + bend * l0 * sqrt(1 - co * co); var en := A + n * m
		var ga := Basis(Quaternion((b - a).normalized(), (kn - A).normalized())); var gb := Basis(Quaternion((c - b).normalized(), (en - kn).normalized())); sk.set_bone_pose_rotation(B[l + "a"], (pg.basis.inverse() * ga).get_rotation_quaternion()); sk.set_bone_pose_rotation(B[l + "b"], (ga.inverse() * gb).get_rotation_quaternion()); sk.set_bone_pose_rotation(B[l + "c"], (gb.inverse() * Basis.from_euler(Vector3(roll, 0, 0))).get_rotation_quaternion())
	rotation = Vector3.ZERO; var bs := Basis(Vector3.UP, face); if fly < .5: var x := bs.x; var y := up; bs = Basis(x, y, x.cross(y)).orthonormalized()
	global_basis = bs * Basis.from_euler(Vector3(pitch, 0, bank))
static func v3(a: Array) -> Vector3: return Vector3(a[0], a[1], a[2])

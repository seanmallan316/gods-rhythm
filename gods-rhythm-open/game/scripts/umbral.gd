class_name Umbral extends Node3D
## The Umbralith, the Moralith's brother: bones, wings, breath. Who he is and how he fights is in brother.gd
const TALL := 18.0; const NK := ["neck1", "neck2", "neck3"]
var sk: Skeleton3D; var J := {}; var B := {}; var PA := {}; var size := 1.0; var skin: ShaderMaterial; var maw: ShaderMaterial; var mi: MeshInstance3D; var t := 0.0
var fly := 0.0; var fly_to := 0.0; var fold := 1.0; var fold_to := 1.0; var beat := 0.0; var rate := 1.0; var look := Vector2.ZERO; var look_to := Vector2.ZERO; var bow := 0.0; var bow_to := 0.0; var jaw := 0.0; var jaw_to := 0.0; var drop := 0.0; var drop_to := 0.0; var rear := 0.0; var rear_to := 0.0; var throat := 0.0; var throat_to := 0.0; var ph := 0.0; var v := 0.0; var tilt := 0.0; var bank := 0.0; var face := 0.0; var hang := 0.0; var whip := 0.0; var curl := 0.0; var flash := 0.0; var ember := .6; var ember_to := .6; var healed := 0.0; var spoke := true; var chew := 0.0
func _ready() -> void:
	J = JSON.parse_string(FileAccess.get_file_as_string("res://things/umbral.json")); var m: Node3D = (load("res://things/umbral.glb") as PackedScene).instantiate(); add_child(m); sk = m.find_children("*", "Skeleton3D", true, false)[0]; mi = m.find_children("*", "MeshInstance3D", true, false)[0]; size = TALL / float(J.tall); m.scale = Vector3.ONE * size; mi.extra_cull_margin = 12.0
	skin = Kit.sm("umbral"); skin.set_shader_parameter("tex", load("res://tex/umbral_c.webp")); skin.set_shader_parameter("nrm", load("res://tex/umbral_n.webp")); skin.set_shader_parameter("grain", load("res://tex/noise.png")); maw = Kit.sm("maw"); mi.set_surface_override_material(0, skin); mi.set_surface_override_material(1, maw)
	for i in sk.get_bone_count(): B[sk.get_bone_name(i)] = i
	for n in B: var p := sk.get_bone_parent(B[n]); PA[n] = sk.get_bone_name(p) if p >= 0 else ""
func j(n: String) -> Vector3: return Beast.v3(J[n])
func rot(n: String, e: Vector3) -> void: sk.set_bone_pose_rotation(B[n], Quaternion.from_euler(e))
func at(n: String, o := Vector3.ZERO) -> Vector3: return sk.global_transform * (sk.get_bone_global_pose(B[n]) * o)
func throat_at() -> Vector3: return at("neck1", j("throat") - j("neck1"))
func muzzle() -> Vector3: return at("head", j("nose") - j("head") + Vector3(0, -.03, .01))
func ahead() -> Vector3: return (sk.global_basis * sk.get_bone_global_pose(B.head).basis * Vector3(0, -.10, 1)).normalized()
func head_at() -> Vector3: return at("head", Vector3(0, .02, .05))
static func arc(a: Vector3, b: Vector3) -> Quaternion: return Quaternion(a.normalized(), b.normalized())
const FOLD := {"a": Vector3(.16, .74, -.64), "b": Vector3(.02, -.34, -.94), "1": Vector3(-.10, -.02, -1.0), "2": Vector3(-.07, -.14, -1.0), "3": Vector3(-.03, -.28, -.97), "4": Vector3(.02, -.44, -.90)}
func wings() -> void:
	var cg := sk.get_bone_global_pose(B.chest).basis.get_rotation_quaternion(); var fl := sin(beat); var up := fl * .62 + .10
	for s in [1.0, -1.0]:
		var w := "wL" if s > 0 else "wR"; var G := {}
		for k in ["a", "b", "1", "2", "3", "4"]:
			var n: String = w + k; var lag: float = {"a": 0.0, "b": .55}.get(k, 1.15); var am: float = {"a": .55, "b": .85}.get(k, 1.12); var f := sin(beat - lag) * am; var end: Vector3 = j(w + "b") if k == "a" else j(w + "1") if k == "b" else j(n + "e"); var d := end - j(n); var F: Vector3 = FOLD[k]; F.x *= s
			var thr := Quaternion(Vector3.UP, s * (.10 * sin(t * .8) * am)) * Quaternion(Vector3.BACK, s * .06 * sin(t * 1.3 - lag)); var air := Quaternion(Vector3.BACK, s * (f * .62 * rate + .06)) * Quaternion(Vector3.UP, s * (.10 if fl < 0.0 else -.05) * am) * Quaternion(Vector3.RIGHT, 1.32 + .22 * cos(beat - lag) * rate)
			if k in ["1", "2", "3", "4"]: air = air * Quaternion(Vector3.BACK, s * [.12, .02, -.10, -.22][int(k) - 1] * 1.0 * (.5 - .5 * fl) * rate)
			var fo := arc(d, F) ; G[k] = cg * thr.slerp(air, fly).slerp(fo, fold * (1.0 - fly)); var pq: Quaternion = cg if k == "a" else G.a if k == "b" else G.b; sk.set_bone_pose_rotation(B[n], pq.inverse() * G[k])
		sk.set_bone_pose_scale(B[w + "a"], Vector3.ONE * (1.0 - .16 * fold * (1.0 - fly)))
## two bones reach for a place
func leg(l: String, foot: Vector3, roll: float) -> void:
	var a := j(l + "a"); var b := j(l + "b"); var c := j(l + "c"); var toe := j(l + "d"); var par := sk.get_bone_parent(B[l + "a"]); var pg := sk.get_bone_global_pose(par); var A := pg * (a - j("chest" if l[0] == "F" else "hip")); var ank := foot + Basis.from_euler(Vector3(roll, 0, 0)) * (c - toe); var l0 := a.distance_to(b); var l1 := b.distance_to(c); var d := ank - A; var m := clampf(d.length(), absf(l0 - l1) + .01, (l0 + l1) * .998); var n := d.normalized()
	var bend := (b - a) - (c - a).normalized() * (b - a).dot((c - a).normalized()); bend = (pg.basis * (bend.normalized() * .3 + Vector3(0, 0, -.5 if l[0] == "F" else 1.0))).normalized(); bend = (bend - n * bend.dot(n)).normalized(); var co := clampf((l0 * l0 + m * m - l1 * l1) / (2 * l0 * m), -1, 1); var kn := A + n * l0 * co + bend * l0 * sqrt(1 - co * co); var en := A + n * m
	var ga := Basis(arc(b - a, kn - A)); var gb := Basis(arc(c - b, en - kn)); sk.set_bone_pose_rotation(B[l + "a"], (pg.basis.inverse() * ga).get_rotation_quaternion()); sk.set_bone_pose_rotation(B[l + "b"], (ga.inverse() * gb).get_rotation_quaternion()); sk.set_bone_pose_rotation(B[l + "c"], (gb.inverse() * Basis.from_euler(Vector3(roll, 0, 0))).get_rotation_quaternion())
func pose(dt: float) -> void:
	t += dt; var E := func(k: float) -> float: return 1.0 - exp(-dt * k)
	fly = lerpf(fly, fly_to, E.call(3.2)); fold = lerpf(fold, fold_to, E.call(2.6)); look = look.lerp(look_to, E.call(3.4)); bow = lerpf(bow, bow_to, E.call(5.0)); drop = lerpf(drop, drop_to, E.call(4.0)); rear = lerpf(rear, rear_to, E.call(3.4)); throat = lerpf(throat, throat_to, E.call(6.0)); flash = maxf(0.0, flash - dt * 4.0); ember = lerpf(ember, ember_to, E.call(2.0)); beat += dt * lerpf(2.0, 5.2, clampf(rate, 0.0, 1.2))
	var on := spoke and Snd.talking("The Umbralith"); var mo := Snd.mouth().x if on else 0.0; chew = lerpf(chew, mo, E.call(12.0)); jaw = lerpf(jaw, maxf(jaw_to, chew * .62), E.call(14.0)); var br := sin(t * 1.15) * .5 + .5
	skin.set_shader_parameter("throat", throat); skin.set_shader_parameter("ember", ember + .25 * chew); skin.set_shader_parameter("flash", flash); skin.set_shader_parameter("healed", healed); maw.set_shader_parameter("healed", healed); maw.set_shader_parameter("fire", clampf(throat * .8 + jaw * .25 * ember, 0.0, 1.6))
	var mv := clampf(v / 2.0, 0.0, 1.0) * (1.0 - fly); ph = fposmod(ph + dt * v / 7.5, 1.0); var P := ph * TAU; sk.set_bone_pose_position(B.hip, j("hip") + Vector3(sin(P) * .008 * mv, -drop * .24 + sin(P * 2.0) * .010 * mv + (sin(beat + .5) * -.05 * rate) * fly + br * .004, 0)); rot("hip", Vector3(-rear * .55 + drop * .05, 0, sin(P) * .04 * mv)); rot("spine", Vector3(-rear * .25 - br * .015 + fly * .05, sin(P + .6) * .05 * mv, 0)); rot("chest", Vector3(rear * .05 + br * .03 - fly * .06, sin(P + 1.2) * .05 * mv, 0))
	var F := fly * (1.0 - .6 * bow); var px := [.98 * F + .95 * bow, .22 * F + .40 * bow, -.10 * F + .05 * bow]; var i := 0
	for n in NK: rot(n, Vector3(px[i] + look.y * [.30, .25, .15][i] - rear * [-.12, .1, .2][i] + sin(t * .7 - i * .7) * .03 - throat * [.16, .05, -.10][i], look.x * [.26, .28, .24][i] + sin(t * .43 - i * .6) * .04, 0)); i += 1
	rot("head", Vector3(-.98 * F - 1.16 * bow + look.y * .30 + rear * .30 - jaw * .20 - throat * .05, look.x * .22, sin(t * .5) * .04)); rot("jaw", Vector3(jaw * .62, 0, 0))
	for k in 6: rot("t%d" % (k + 1), Vector3(.10 * fly * (1.0 if k == 0 else -.2) + hang * [-.55, -.45, -.25, -.1, .05, .1][k] + drop * (-.10 if k == 0 else .05) + sin(t * .8 - k * .6) * .02, sin(t * .9 - k * .55) * .09 * (1.0 + .6 * fly) + whip * [.10, .22, .30, .34, .36, .36][k] + curl * .32 - look.x * .05, 0))
	wings(); var W := {"FL": .25, "FR": .75, "HL": 0.0, "HR": .5}
	for l in ["FL", "FR", "HL", "HR"]:
		var toe := j(l + "d"); var p := fposmod(ph + W[l], 1.0); var du := .64; var sw := (p - du) / (1.0 - du) if p > du else -1.0; var half := .11; var z := (half * (1.0 - 2.0 * p / du) if sw < 0 else lerpf(-half, half, smoothstep(0, 1, sw))) * mv; var h := (sin(sw * PI) * .07 if sw > 0 else 0.0) * mv; var fr: bool = l[0] == "F"; var foot := Vector3(toe.x, toe.y + h, toe.z + z); var roll := (.35 * sin(maxf(sw, 0.0) * PI)) * mv
		if fr and rear > .02: foot = foot.lerp(sk.get_bone_global_pose(B.chest) * (j(l + "a") - j("chest") + Vector3(0, -.24, .14)), rear); roll = lerpf(roll, .7, rear)
		if fly > .01: foot = foot.lerp(sk.get_bone_global_pose(B.chest if fr else B.hip) * (j(l + "a") - j("chest" if fr else "hip") + (Vector3(0, -.19, .10) if fr else Vector3(0, -.24, -.13))), fly); roll = lerpf(roll, .9, fly)
		if curl > .01 and fly > .3: foot += Vector3(0, -.04, .16 if fr else .22) * curl * fly
		leg(l, foot, roll)
	rotation = Vector3.ZERO; basis = Basis(Vector3.UP, face) * Basis.from_euler(Vector3(tilt, 0, bank))

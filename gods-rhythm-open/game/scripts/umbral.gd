class_name Umbral extends Node3D
## The Umbralith, the Moralith's brother: how he moves. Who he is and how he fights is in brother.gd.
## He is told where to be (global_position, face) and what he is about; everything else follows from how he really moves, learned from bats, great birds and crocodiles:
##  - a beat is a quick full-span stroke down and a slow recovery; on the way up elbow and wrist fold and the wing is little more than half as wide; the wrist runs after the elbow, the fingers after the wrist;
##  - the stroke lifts him: he rises through it and sinks while the wings recover, and his nose goes before his body; fast and level he beats softly and sails in between, slow he hangs steep and beats deep;
##  - he leans into every turn, his head stays level, neck and tail run after the body like a whip;
##  - on the ground his feet stand where they stand. One after the other they are lifted, hind foot first, then the fore foot on the same side, each more than two thirds of the time under load.
var who := "umbral"; var tall := 18.0 # who of the two brothers he is: "umbral" or "moralith" (set before he is added)
const SPAN := 1.34; const NK := ["neck1", "neck2", "neck3"]; const LEGS := ["HL", "FL", "HR", "FR"]
var sk: Skeleton3D; var J := {}; var B := {}; var size := 1.0; var skin: ShaderMaterial; var maw: ShaderMaterial; var mi: MeshInstance3D; var model: Node3D; var t := randf() * 20.0
# what he is asked for (..._to) and what he is at the moment
var fly_to := 0.0; var fly := 0.0; var fold_to := 1.0; var fold := 1.0; var look_to := Vector2.ZERO; var bow_to := 0.0; var bow := 0.0; var jaw_to := 0.0; var jaw := 0.0; var drop_to := 0.0; var drop := 0.0; var rear_to := 0.0; var rear := 0.0; var throat_to := 0.0; var throat := 0.0
var fire_to := 0.0; var fire := 0.0; var flare_to := 0.0; var flare := 0.0; var tuck_to := 0.0; var tuck := 0.0; var limp_to := 0.0; var limp := 0.0; var gear_to := 0.0; var gear := 0.0; var crouch_to := 0.0; var crouch := 0.0; var lie_to := 0.0; var lie := 0.0
var face := 0.0; var hang := 0.0; var hangs := 0.0; var tent := 0.0; var run_ := 0.0; var throw_ := 0.0; var throw_to := 0.0; var whip := 0.0; var curl := 0.0; var flash := 0.0; var ember := .6; var ember_to := .6; var healed := 0.0; var spoke := true; var deep_light := 0.0; var voice := "The Umbralith"; var eyes := 1.0; var lid := 0.0; var chew := 0.0; var push := 0.0
# how he really moves, read off from where he is
var vel := Vector3.ZERO; var acc := Vector3.ZERO; var turnv := 0.0; var lastp := Vector3.INF; var lastv := Vector3.ZERO; var lastf := 0.0; var pitch := 0.0; var bank := 0.0; var effort := .5; var cyc := 0.0; var amp := 0.0; var sail := 0.0; var sailing := false; var beats := 0; var strokes := 0; var heave := 0.0; var gait := 0.0; var dt_ := .016
var floor_at := Callable(); var on_step := Callable(); var on_stroke := Callable(); var feet := {}; var S2 := {}; var tail := PackedVector3Array(); var tailq := PackedVector3Array(); var tlen := PackedFloat32Array(); var azx := {}; var breath := 0.0; var shock := 0.0; var jolt := 0.0; var flin := -1.0; var ampv := 0.0
func _ready() -> void:
	J = JSON.parse_string(FileAccess.get_file_as_string("res://things/%s.json" % who)); model = (load("res://things/%s.glb" % who) as PackedScene).instantiate(); add_child(model); sk = model.find_children("*", "Skeleton3D", true, false)[0]; mi = model.find_children("*", "MeshInstance3D", true, false)[0]; size = tall / float(J.tall); model.scale = Vector3.ONE * size; mi.extra_cull_margin = 16.0
	skin = Kit.sm("umbral"); skin.set_shader_parameter("tex", load("res://tex/%s_c.webp" % who)); skin.set_shader_parameter("nrm", load("res://tex/%s_n.webp" % who)); skin.set_shader_parameter("grain", load("res://tex/noise.png")); maw = Kit.sm("umbral"); maw.set_shader_parameter("head", 1.0); maw.set_shader_parameter("tex", load("res://tex/%s_hc.webp" % who)); maw.set_shader_parameter("nrm", load("res://tex/%s_hn.webp" % who)); maw.set_shader_parameter("grain", load("res://tex/noise.png")); mi.set_surface_override_material(0, skin); mi.set_surface_override_material(1, maw); voice = "The Moralith" if who == "moralith" else "The Umbralith"; for g: ShaderMaterial in [skin, maw]: g.set_shader_parameter("sea", float(who == "moralith"))
	for i in sk.get_bone_count(): B[sk.get_bone_name(i)] = i
	for k in ["a", "b", "1", "2", "3", "4"]: var d := wing_dir("wL", k); azx[k] = atan2(d.y, d.x)
	grow(); for l in LEGS: feet[l] = {"w": Vector3.ZERO, "k": -1.0, "from": Vector3.ZERO, "to": Vector3.ZERO, "dur": .6, "was": 0.0, "yaw": 0.0, "yf": 0.0, "yt": 0.0, "new": true}
func j(n: String) -> Vector3: return Beast.v3(J[n])
var talons: Talons
var grip := {} ## a foot that has closed round something: {"HL": 1.0}
func at(n: String, o := Vector3.ZERO) -> Vector3: return sk.global_transform * (sk.get_bone_global_pose(B[n]) * o)
func throat_at() -> Vector3: return at("neck1", j("throat") - j("neck1"))
func muzzle() -> Vector3: return at("head", (j("nose") - j("head")).lerp(j("maw") - j("head"), smoothstep(.15, .5, jaw))) # shut: his nostrils; open: between the jaws
func ahead() -> Vector3: return (sk.global_basis * sk.get_bone_global_pose(B.head).basis * Vector3(0, -.10, 1)).normalized()
func head_at() -> Vector3: return at("head", Vector3(0, .02, .05))
func wing_dir(w: String, k: String) -> Vector3: var e: Vector3 = j(w + "b") if k == "a" else j(w + "1") if k == "b" else j(w + k + "e"); return e - j(w + k)
static func arc(a: Vector3, b: Vector3) -> Quaternion: return Quaternion(a.normalized(), b.normalized())
static func E(dt: float, k: float) -> float: return 1.0 - exp(-dt * k)
## a thing with weight on a spring: f how quick, z how soon it is still, r how it begins (below 0 it first draws back)
func spring(k: String, x: float, f: float, z := .6, r := 0.0) -> float:
	var s: Array = S2.get(k, [x, 0.0, x]); var dt := dt_; var k1 := z / (PI * f); var k2 := 1.0 / ((TAU * f) * (TAU * f)); var k3 := r * z / (TAU * f); var xd: float = (x - s[2]) / maxf(dt, .0001); s[2] = x; k2 = maxf(k2, maxf(dt * dt * .5 + dt * k1 * .5, dt * k1)); s[0] += s[1] * dt; s[1] += dt * (x + k3 * xd - s[0] - k1 * s[1]) / k2; S2[k] = s; return s[0]
func hangs_(slow: float) -> float: return slow * smoothstep(1.5, 5.5, vel.y) * fly # climbing with next to no way on
func toe_over(l: String) -> float: var p := at(l + "t"); return p.y - ground(p) - .10 * size * .18
func settle() -> void: S2.clear(); tail.clear(); lastp = Vector3.INF; for l in LEGS: feet[l].new = true
# ---------------------------------------------------------------- the beat
const DOWN := .42 # so much of a beat is the stroke down
static func stroke(p: float) -> float: # 1 above, -1 below
	p = fposmod(p, 1.0)
	if p < DOWN: var x := p / DOWN; return cos(PI * (x - .10 * sin(TAU * x)))
	var y := (p - DOWN) / (1.0 - DOWN); return -cos(PI * y)
static func drive(p: float) -> float: # how the wing meets the air: 1 in the middle of the stroke down, less than nothing going up
	p = fposmod(p, 1.0); return sin(PI * p / DOWN) if p < DOWN else -.55 * sin(PI * (p - DOWN) / (1.0 - DOWN))
static func flexed(p: float) -> float: p = fposmod(p, 1.0); return smoothstep(.34, .58, p) * (1.0 - smoothstep(.70, .96, p)) # the fold begins before the lowest point
func beating(dt: float) -> void:
	var f := Vector3(sin(face), 0, cos(face)); var vf := vel.dot(f); var want := clampf(.34 + vel.y * .075 + maxf(0.0, 13.0 - vf) * .050 + acc.dot(f) * .045 + acc.y * .05 + push + flare * .5, 0.0, 1.25); if vel.y < -4.5 and vf > 13.0 or tuck_to > .5: want = 0.0
	effort = lerpf(effort, want, E(dt, 2.2)); if want > .62: sailing = false
	var f0 := lerpf(.47, .70, clampf(effort, 0.0, 1.15)); var was := cyc; if amp > .04 or not sailing: cyc += dt * f0
	if int(cyc) != int(was):
		cyc = fposmod(cyc, 1.0); strokes += 1; beats -= 1
		if beats <= 0 and effort < .60 and fly > .9: sailing = true; sail = randf_range(1.5, 2.9); beats = 3 + randi() % 3
		if not sailing and fly > .3 and on_stroke.is_valid(): on_stroke.call(effort)
	if sailing:
		sail -= dt; if sail <= 0.0: sailing = false; cyc = .80
	if tuck_to > .5: sailing = true; sail = maxf(sail, .25)
	var aw := 0.0 if sailing else lerpf(.50, 1.0, clampf(effort, 0.0, 1.0)); var q := 4.6 if sailing else 7.0; ampv += ((aw - amp) * q * q - 2.0 * q * ampv) * dt; amp = maxf(0.0, amp + ampv * dt)
## every bone of the wing is given by three angles: how high it stands, how far it lies swept back in the plane of the wing, how it is turned about its own length
const FOLDED := {"a": [-60.0, -98.0], "b": [-76.0, 86.0], "1": [-80.0, -80.0], "2": [-82.0, -73.0], "3": [-84.0, -65.0], "4": [-86.0, -57.0]}
const UP := {"a": 40.0, "b": -6.0, "1": 60.0, "2": 52.0, "3": 43.0, "4": 32.0}; const SHUT := {"a": 74.0, "b": -22.0, "1": 84.0, "2": 74.0, "3": 62.0, "4": 48.0}; const TENT := {"a": [60.0, -50.0, 0.0], "b": [60.0, 24.0, 0.0], "1": [-58.0, -90.0, -36.0], "2": [-64.0, -77.0, -34.0], "3": [-70.0, -63.0, -30.0], "4": [-74.0, -49.0, -24.0]}; const LAG := {"a": 0.0, "b": .045, "1": .105, "2": .115, "3": .125, "4": .135}
var gale := Vector4.ZERO
func wings() -> void:
	var cg := sk.get_bone_global_pose(B.chest).basis.get_rotation_quaternion(); var hover := clampf(pitch / .75, 0.0, 1.0); var A := deg_to_rad(lerpf(43.0, 68.0, clampf(effort, 0.0, 1.1))) * amp; var load_ := [0.0, 0.0]; var i := 0
	for s in [1.0, -1.0]:
		var w := "wL" if s > 0 else "wR"; var G := {}; var turn = bank * s * .10
		for k in ["a", "b", "1", "2", "3", "4"]:
			var ph: float = cyc - LAG[k]; var st := stroke(ph); var fl := flexed(ph) * amp * lerpf(.62, .92, clampf(effort, 0.0, 1.0)); var hand: bool = k in ["1", "2", "3", "4"]
			var gull: float = (1.0 - amp) * (13.0 if k == "a" else 2.0 if k == "b" else -12.0 - 4.0 * LAG[k] * 7.0) # gliding: the arm raised, the hand bent down like a gull's
			var hi = deg_to_rad(7.0 + gull + 3.0 * sin(t * .9 + i)) + A * st * (1.0 if st > 0 else .92) + turn; if hand: hi += A * .20 * (st - stroke(cyc)) - deg_to_rad(lerpf(16.0, 74.0, hover)) * fl + .05 * sin(t * 1.7 - LAG[k] * 20.0 + i * 2.0) * (1.0 - amp)
			var back := deg_to_rad(UP[k]) * (1.0 - (.55 if hand else .25) * hover) * maxf(fl, .05 + .04 * sin(t * .6 + i)) + deg_to_rad(4.0 + 13.0 * st * lerpf(1.0, 1.8, hover)) * amp; back = lerpf(back, deg_to_rad(SHUT[k]), tuck); var tw := deg_to_rad(20.0 if hand else 9.0) * drive(ph) * amp
			hi = lerpf(hi, deg_to_rad(4.0), tuck * .8); if flare > .01: hi = lerpf(hi, deg_to_rad(16.0) + A * st, flare); back = lerpf(back, deg_to_rad(-10.0 if not hand else -4.0), flare * (1.0 - fl)); tw -= flare * .22
			if limp > .01: hi = lerpf(hi, deg_to_rad([58.0, 66.0, 74.0][0 if k == "a" else 1 if k == "b" else 2]) + sin(t * 9.0 + i * 1.4 + LAG[k] * 30.0) * .12, limp); back = lerpf(back, deg_to_rad(UP[k]) * (.7 + .2 * sin(t * 7.0 + i)), limp)
			# on the ground: spread to threaten, or folded along his sides; it closes from the arm outward and opens from the wrist
			var gh := deg_to_rad(40.0 if not hand else 34.0) + .05 * sin(t * 1.1 - LAG[k] * 9.0 + i); var gb := deg_to_rad(UP[k]) * .34 + .05 * sin(t * .8 + i); var gt := -deg_to_rad(58.0)
			var dip := 0.0
			if run_ > .01: # running he carries them high and half open; they ride on the air and rock with his weight, they do not beat
				var rs := cos(TAU * (gait - .78 - LAG[k] * .9)); gh = lerpf(gh, deg_to_rad(50.0 if not hand else 20.0) + deg_to_rad(7.0 if not hand else 15.0) * rs, run_); gb = lerpf(gb, deg_to_rad(UP[k]) * (.74 - .09 * rs), run_); gt = lerpf(gt, -deg_to_rad(40.0), run_)
			hi = lerpf(gh, hi, fly); back = lerpf(gb, back, fly); tw = lerpf(gt, tw, fly)
			var cl := smoothstep(.0, .80, fold) if not hand else smoothstep(.22, 1.0, fold); cl *= (1.0 - fly) * (1.0 - run_ * .94); var F: Array = FOLDED[k]; var TN: Array = TENT[k]; var shake := (breath * .02 + jolt * .12) * (1.0 if not hand else 1.6)
			hi = lerpf(hi, deg_to_rad(lerpf(F[0], TN[0], tent)) + shake + sin(gait * TAU * 2.0 - LAG[k] * 14.0) * .035 * tent, cl); back = lerpf(back, float(azx[k]) - deg_to_rad(lerpf(F[1], TN[1], tent)), cl); tw = lerpf(tw, 0.0, cl); dip = deg_to_rad(TN[2]) * tent * cl + .62 * hangs * fly # standing on his tail he still strokes up and down, not to and fro
			if lie > .01: var o := 1.0 if s > 0 else .55; hi = lerpf(hi, deg_to_rad(lerpf(-62.0, -46.0 if not hand else -20.0, o)), lie); back = lerpf(back, deg_to_rad(UP[k]) * lerpf(1.5, .55, o), lie); tw = lerpf(tw, 0.0, lie) # fallen: one wing sprawls over the stones
			G[k] = cg * Quaternion(Vector3.RIGHT, dip) * Quaternion(Vector3.BACK, s * hi) * Quaternion(Vector3.UP, s * back) * Quaternion(Vector3.RIGHT, PI * .5 + tw)
			WQ[w + k] = G[k]; var pq: Quaternion = cg if k == "a" else G.a if k == "b" else G.b; sk.set_bone_pose_rotation(B[w + k], pq.inverse() * G[k])
		sk.set_bone_pose_scale(B[w + "a"], Vector3.ONE * lerpf(SPAN, 1.10, fold * (1.0 - fly))); load_[i] = drive(cyc - .09) * amp * fly * (.5 + .6 * effort) + .30 * fly * (1.0 - amp) * (1.0 - tuck) + flare * .5 - limp * .9; LD[i] = load_[i]; skin.set_shader_parameter("wnL" if i == 0 else "wnR", (G["3"] as Quaternion) * Vector3(0, 0, -1)); i += 1
	# the airstream: it tears at the wings with the speed of his flight and of the stroke, at the body with the flight alone
	var air_ := clampf(vel.length() / 22.0, 0.0, 1.4); var beat_ := absf(stroke(cyc + .02) - stroke(cyc - .02)) * 7.0 * amp; var open_ := 1.0 - fold * (1.0 - fly)
	var gw := clampf(.10 + (.62 * air_ + .50 * beat_) * maxf(fly, .55 * run_) + jolt * .10, 0.0, 1.35) * lerpf(.35, 1.0, open_); var gb := clampf((.25 + .85 * air_ + .15 * beat_) * fly, 0.0, 1.2); gale.x = lerpf(gale.x, gw, E(dt_, 5.0)); gale.y = lerpf(gale.y, gb, E(dt_, 3.0)); gale.z = fposmod(gale.z + dt_ * (7.0 + 17.0 * minf(gale.x, 1.2)), TAU * 1000.0); gale.w += dt_ * (3.0 + 3.0 * gale.x); skin.set_shader_parameter("gale_", gale)
	skin.set_shader_parameter("load_", Vector4(load_[0], load_[1], clampf(vel.length() / 24.0, 0.0, 1.4) * (1.0 - fold * (1.0 - fly)), t))
# ---------------------------------------------------------------- the legs
## two bones reach for a place
func leg(l: String, foot: Vector3, roll: float, yaw := 0.0) -> void:
	var a := j(l + "a"); var b := j(l + "b"); var c := j(l + "c"); var toe := j(l + "d"); var fr := l[0] == "F"; var par := sk.get_bone_parent(B[l + "a"]); var pg := sk.get_bone_global_pose(par); var A := pg * (sk.get_bone_pose_position(B[l + "a"])); var fb := Basis.from_euler(Vector3(roll, yaw, 0)); var ank := foot + fb * (c - toe); var l0 := a.distance_to(b); var l1 := b.distance_to(c); var d := ank - A; var n := d.normalized()
	var full := l0 + l1; var x := maxf(d.length(), absf(l0 - l1) + .01); var s0 := full * .93; var m := x if x < s0 else s0 + (full * .998 - s0) * (1.0 - exp(-(x - s0) / (full * .998 - s0))) # near full stretch it gives way softly
	var bend := (b - a) - (c - a).normalized() * (b - a).dot((c - a).normalized()); var out := (1.0 if l[1] == "L" else -1.0) * .16; bend = pg.basis.orthonormalized() * (bend.normalized() * .3 + Vector3(out, 0, -.55 if fr else 1.0)); bend = bend - n * bend.dot(n); var sure := bend.length(); var old: Vector3 = KN.get(l, bend.normalized()); bend = old.lerp(bend.normalized(), E(dt_, 3.0 + 22.0 * smoothstep(.15, .6, sure))); bend = (bend - n * bend.dot(n)).normalized(); KN[l] = bend
	var co := clampf((l0 * l0 + m * m - l1 * l1) / (2 * l0 * m), -1, 1); var kn := A + n * l0 * co + bend * l0 * sqrt(1 - co * co); var en := A + n * m
	var ga := Basis(arc(b - a, kn - A)); var gb := Basis(arc(c - b, en - kn)); sk.set_bone_pose_rotation(B[l + "a"], (pg.basis.orthonormalized().inverse() * ga).get_rotation_quaternion()); sk.set_bone_pose_rotation(B[l + "b"], (ga.inverse() * gb).get_rotation_quaternion()); sk.set_bone_pose_rotation(B[l + "c"], (gb.inverse() * fb).get_rotation_quaternion())
var KN := {}
## how far the heel must come up so that the ankle is in reach
func heel(l: String, foot: Vector3, roll: float, yaw: float) -> float:
	var A := sk.get_bone_global_pose(sk.get_bone_parent(B[l + "a"])) * sk.get_bone_pose_position(B[l + "a"]); var full := (j(l + "a").distance_to(j(l + "b")) + j(l + "b").distance_to(j(l + "c"))) * .94; var h := j(l + "c") - j(l + "d"); var q := Basis(Vector3.UP, yaw).inverse() * (A - foot); var H := Vector2(h.y, h.z); var T := Vector2(q.y, q.z)
	var lim := acos(clampf(((q.x - h.x) * (q.x - h.x) + H.length_squared() + T.length_squared() - full * full) / (2.0 * H.length() * T.length()), -1.0, 1.0)); var ph := wrapf(T.angle() - H.angle() - roll, -PI, PI); return roll + signf(ph) * maxf(0.0, absf(ph) - lim)
func ground(p: Vector3) -> float: return float(floor_at.call(p)) if floor_at.is_valid() else global_position.y
func stand_at(l: String, ahead_: Vector3, yaw: float) -> Vector3: var q := j(l + "d"); q.x *= 1.22; q.z -= (.172 if l[0] == "F" else .004) * clampf(vel.length() / 3.0, 0.0, 1.0) * (1.0 - fly); var p := global_position + Basis(Vector3.UP, yaw) * (Vector3(q.x, 0, q.z) * size) + ahead_; p.y = ground(p); return p
const WALK := {"HL": .0, "FL": .24, "HR": .5, "FR": .74}; const RUN := {"HL": .0, "FL": .47, "HR": .17, "FR": .66} # no bounding gallop, he is far too heavy: a rolling lope, hind, hind, fore, fore, one after the other, and never all feet off the ground
func walk(dt: float) -> void:
	var hv := Vector3(vel.x, 0, vel.z); var sp := hv.length(); var run := smoothstep(7.5, 12.0, sp); var eff := maxf(sp, absf(turnv) * 7.5) * (1.0 - fly); var L := lerpf(8.6, 12.6, run); var du := lerpf(.74, .60, run); run_ = lerpf(run_, run * (1.0 - fly), E(dt, 3.0)); gait = fposmod(gait + dt * eff / L, 1.0); var busy := 0; for l in LEGS: if feet[l].k >= 0.0: busy += 1
	for l in LEGS:
		var f: Dictionary = feet[l]; var home := stand_at(l, Vector3.ZERO, face)
		if f.new or fly > .6 or (f.w if f.k < 0.0 else f.to as Vector3).distance_to(home) > (11.0 if f.k < 0.0 else 24.0): f.w = home; f.k = -1.0; f.yaw = face; f.new = false; f.was = fposmod(gait + lerpf(WALK[l], RUN[l], run), 1.0); continue
		var p := fposmod(gait + lerpf(WALK[l], RUN[l], run), 1.0); var off := Vector2(f.w.x - home.x, f.w.z - home.z).length()
		if f.k < 0.0 and (eff > .35 and f.was < du and p >= du or off > 4.6 or eff <= .35 and (off > .8 or absf(angle_difference(f.yaw, face)) > .22) and busy == 0):
			f.k = 0.0; busy += 1; f.from = f.w; f.yf = f.yaw; f.dur = clampf((1.0 - du) * L / maxf(eff, .01), .34, .95)
		f.was = p
		if f.k >= 0.0:
			f.k += dt / f.dur; var left: float = maxf(0.0, 1.0 - f.k) * f.dur; var hold: float = du * L / maxf(eff, 1.0) * .5 if eff > .35 else 0.0; var ty := face + turnv * (left + hold); f.to = stand_at(l, hv * (left + hold), ty); f.yt = ty
			if f.k >= 1.0:
				f.k = -1.0; f.w = f.to; f.yaw = f.yt; var w := 1.0 + run; shock = minf(1.4, shock + .30 * w)
				if S2.has("bob"): S2["bob"][1] -= 1.1 * w
				if on_step.is_valid(): on_step.call(f.w, w, l)
	for l in LEGS:
		var fk: float = feet[l].k; var stp := fposmod(gait + lerpf(WALK[l], RUN[l], run), 1.0); var slide_ := spring("ss" + l, (fk - .5 if fk >= 0.0 else .5 - clampf(stp / du, 0.0, 1.0)) * clampf(sp / 2.5, 0.0, 1.0) * (1.0 - fly), 2.4, .75); var mvb := clampf(sp / 2.5, 0.0, 1.0) * (1.0 - fly); var up_ := spring("sc" + l, (sin(PI * fk) if fk >= 0.0 else -.45) * mvb, 1.6, .6); sk.set_bone_pose_position(B[l + "a"], j(l + "a") - j("chest" if l[0] == "F" else "hip") + Vector3(0, (.030 if l[0] == "F" else .014) * up_, (.030 if l[0] == "F" else .014) * slide_))
	for l in LEGS:
		var f: Dictionary = feet[l]; var w: Vector3 = f.w; var roll := 0.0; var yw: float = f.yaw
		if f.k >= 0.0: var k: float = f.k; var e := k * k * (3.0 - 2.0 * k); w = f.from.lerp(f.to, e); w.y += pow(sin(PI * pow(k, .85)), 1.35) * size * lerpf(.070, .088, run); roll = lerpf(lerpf(float(f.get("rl", 0.0)), .95, smoothstep(0.0, .30, k)), lerpf(.75, -.22, smoothstep(.3, .9, k)), smoothstep(.15, .45, k)) * (1.0 - smoothstep(.80, 1.0, k)); yw = lerp_angle(f.yf, f.yt, e) # the heel comes off first, the claws hang, then the foot is set down flat
		var loc := sk.global_transform.affine_inverse() * w; var fr: bool = l[0] == "F"; var toe := j(l + "d"); loc.y += toe.y; var sd := 1.0 if l[1] == "L" else -1.0; var yl := angle_difference(face, yw)
		if fr and rear > .02: loc = loc.lerp(sk.get_bone_global_pose(B.chest) * (j(l + "a") - j("chest") + Vector3(.03 * sd, -.21 + .03 * sin(t * 2.0 + sd), .15)), rear); roll = lerpf(roll, .8, rear)
		if fly > .01: # flying: fore legs drawn up under the chest, hind legs stretched out behind; before landing they swing forward and the claws open
			var hg := sk.get_bone_global_pose(B.chest if fr else B.hip); var ob := j(l + "a") - j("chest" if fr else "hip"); var sway := spring("leg" + l, clampf(-heave * .012 - acc.y * .002, -.06, .06), 1.1, .30)
			var air := Vector3(.01 * sd, -.155, .075) if fr else Vector3(.015 * sd, -.115, -.235); var land_ := Vector3(.03 * sd, -.24, .17) if fr else Vector3(.045 * sd, -.25, .15); var loose := Vector3(.06 * sd, -.20 + .05 * sin(t * 6.0 + sd), .02 + .09 * sin(t * 5.0 + sd * 2.0)); var q := air.lerp(land_, maxf(gear, curl)).lerp(loose, limp) + Vector3(0, sway, sway * .6)
			var ge := clampf(gear, 0.0, 1.0); var upr := maxf(hangs, ge) * (1.0 - limp) * (1.0 - clampf(curl, 0.0, 1.0)); var goal := hg * (ob + q)
			if upr > .01: var yb := Basis(Vector3.UP, face); var wj := sk.global_transform * (hg * ob); var sw := sin(cyc * TAU + sd * .5) * .018 - heave * .004; var hq := (Vector3(.02 * sd, -.285 - sway, .085 + sw) if fr else Vector3(.030 * sd, -.405 - sway, -.030 + sw * 1.6)).lerp(Vector3(.025 * sd, -.315 - sway, .100) if fr else Vector3(.050 * sd, -.365 - sway, .150), ge); goal = goal.lerp(sk.global_transform.affine_inverse() * (wj + yb * hq * size), upr) # coming down: the hind feet reach for the ground, the fore feet hang ready
			loc = loc.lerp(goal, fly); roll = lerpf(roll, lerpf(lerpf(.95 if fr else 1.45, -.35, maxf(gear, curl)), lerpf(1.25 if fr else 1.0, .55 if fr else -.10, ge) + pitch, upr), fly); yl *= 1.0 - fly
		if true: # a leg that runs out of length lifts its heel, as every beast does, before it would drag the foot
			f.hc = lerpf(float(f.get("hc", 0.0)), (heel(l, loc, roll, yl) - roll) * (1.0 - smoothstep(.0, .98, fly)) if fly < .98 else 0.0, E(dt, 15.0)); roll += f.hc
			if f.k < 0.0: f.rl = roll - f.hc
		leg(l, loc, roll, yl)
# ---------------------------------------------------------------- the tail: a snake that has grown on to him
## twenty-eight joints. Waves are born at its root and run down to the tip, growing as they go: slow when he stands, in step when he walks, on the stroke when he flies. Each joint only follows the one before it, a little late;
## what swings, swings on. On the ground it lies and slides, in the air it is drawn along.
var tphase := 0.0; var flick := 0.0; var flickt := 2.0; var lastg := 0.0; var tdv := PackedVector3Array(); var tbase := Vector3.ZERO; var tbv := Vector3.ZERO; var tacc := Vector3.ZERO
func tails(dt: float) -> void:
	var M := TL.size(); var hg := sk.global_transform * sk.get_bone_global_pose(B.hip); var hb := hg.basis.orthonormalized(); var base := hg * (TR0 - j("hip"))
	if tail.size() != M:
		tail.resize(M); tailq.resize(M); tdv.resize(M); for i in M: tail[i] = hg * (TP[i] - j("hip")); tailq[i] = (hb * TD[i]).normalized(); tdv[i] = Vector3.ZERO # tailq: which way each joint points; tdv: how it swings
		tbase = base; tbv = Vector3.ZERO
	var bv := (base - tbase) / maxf(dt, .001); var ba := ((bv - tbv) / maxf(dt, .001)).limit_length(60.0); tbase = base; tbv = bv; tacc = tacc.lerp(ba, 1.0 - exp(-dt * 12.0))
	var sp := Vector2(vel.x, vel.z).length(); var mv := clampf(sp / 3.0 + absf(turnv), 0.0, 1.0) * (1.0 - fly); var dg := fposmod(gait - lastg + .5, 1.0) - .5; lastg = gait; tphase += dg * TAU * lerpf(1.0, .55, run_) + dt * TAU * lerpf(.17 + .07 * sin(t * .37) + .05 * sin(t * .91 + 2.0), lerpf(.06, .24, fly), maxf(mv, fly)); flickt -= dt
	if flickt < 0.0: flickt = randf_range(1.4, 4.6); flick = randf_range(-1.0, 1.0)
	flick *= exp(-dt * 3.2); var n := clampi(int(ceil(dt / .012)), 1, 4); var h := dt / n; var amp_ := lerpf(lerpf(.100, .122, mv), .088, fly) * (1.0 - .35 * run_) * (1.0 - limp); var still := 1.0 - maxf(fly, hang)
	var W_ := PackedVector3Array(); W_.resize(M); var F := hb # where every joint would like to point
	for i in range(1, M):
		var u := i / float(M - 1); var yaw_ := amp_ * (.30 + .95 * u) * sin(tphase - TAU * 1.28 * u) + amp_ * .35 * u * sin(tphase * 1.9 - TAU * 2.1 * u + 1.0) - clampf(turnv, -1.4, 1.4) * lerpf(.020, .036, fly) * (1.0 - .4 * u) + whip * .058 * (1.0 - .35 * u) + curl * .040 + flick * .085 * smoothstep(.55, 1.0, u)
		var pit := amp_ * .78 * (.25 + .95 * u) * sin(tphase - TAU * 1.28 * u + 1.45) + (.018 * sin(tphase * .41 - u * 4.0) + lerpf(-.020, .052, smoothstep(.15, .95, u))) * still + HANGS.sample(u) * hang + fly * (-.022 * amp * effort * sin(TAU * (cyc - .08 - u * .55)) * (.35 + u) + .004 * sin(t * 1.1 - u * 4.0)) + flare * (.085 if u < .25 else -.012) + run_ * (.020 * sin(TAU * (gait - .1 - u * .6)) * (.4 + u) + lerpf(.075, -.022, smoothstep(.0, .55, u))) + crouch * .006
		F = F * Basis(Vector3.UP, yaw_) * Basis(Vector3.RIGHT, pit); W_[i] = (F * TD[i] + Vector3(0, -.10 * u * still, 0) - bv.limit_length(26.0) * .030 * u * fly).normalized()
	var low := base.y - ground(base) < size * 1.25; var G := PackedFloat32Array(); G.resize(M) # near the ground it feels the ground, also while he still flies
	if low: for i in M: G[i] = ground(tail[i]) + size * lerpf(.050, .012, i / float(M - 1))
	for q in n:
		tail[0] = base
		for i in range(1, M):
			var u := i / float(M - 1); var d: Vector3 = tailq[i]; var w := lerpf(15.0, 5.2, pow(u, .7)) * (1.0 + .5 * absf(whip)); var v: Vector3 = tdv[i]; v += ((W_[i] - d) * w * w - v * 2.0 * .42 * w - tacc * lerpf(.055, .085, fly) * (.15 + u) - bv * .004 * u * (1.0 - fly)) * h; v -= d * v.dot(d); d = (d + v * h).normalized(); var p := tail[i - 1] + d * TL[i]
			if low and p.y < G[i]: # it is laid down, and slides
				d.y += (G[i] - p.y) / TL[i]; d = d.normalized(); p = tail[i - 1] + d * TL[i]; v.y = maxf(v.y, 0.0); v *= 1.0 - h * 3.0
			tail[i] = p; tailq[i] = d; tdv[i] = v
	var N := ["t1", "t2", "t3", "t4", "t5", "t6", "tEnd"]; var inv := sk.global_transform.basis.orthonormalized().inverse(); var pq := sk.get_bone_global_pose(B.hip).basis.get_rotation_quaternion()
	for i in 6: var bd := j(N[i + 1]) - j(N[i]); var wd := inv * (tail[int(round((i + 1) * (M - 1) / 6.0))] - tail[int(round(i * (M - 1) / 6.0))]); var loc := pq.inverse() * wd; var rr := arc(bd, loc); sk.set_bone_pose_rotation(B[N[i]], rr); pq = pq * rr
# ---------------------------------------------------------------- the flesh: many small bones laid along living curves
var TL := PackedFloat32Array(); var TP := PackedVector3Array(); var TD := PackedVector3Array(); var TR0 := Vector3.ZERO; var TB := PackedInt32Array(); var NB := []; var AB := {}; var GB := {}; var WQ := {}; var LD := [0.0, 0.0]; var HANGS := Curve.new()
static func cat(a: Vector3, b: Vector3, c: Vector3, d: Vector3, t_: float) -> Vector3: return .5 * (2.0 * b + (c - a) * t_ + (2.0 * a - 5.0 * b + 4.0 * c - d) * t_ * t_ + (3.0 * b - a - 3.0 * c + d) * t_ * t_ * t_)
static func catd(a: Vector3, b: Vector3, c: Vector3, d: Vector3, t_: float) -> Vector3: return .5 * ((c - a) + (2.0 * a - 5.0 * b + 4.0 * c - d) * 2.0 * t_ + (3.0 * b - a - 3.0 * c + d) * 3.0 * t_ * t_)
func grow() -> void:
	HANGS.min_value = -1.0; HANGS.max_value = 1.0; for q in [[0.0, -.13], [.2, -.105], [.45, -.06], [.7, -.01], [1.0, .035]]: HANGS.add_point(Vector2(q[0], q[1]))
	var fi: Dictionary = J.fine; TR0 = j("t1"); var last := TR0; TL.append(0.0); TP.append(TR0); TD.append((j(fi.tl[0][0]) - TR0).normalized())
	for q in fi.tl: var p := j(q[0]); TL.append(p.distance_to(last) * size); TP.append(p); TD.append((p - last).normalized()); TB.append(B[q[0]]); last = p
	for e in [["tr", ["t2", "t1", "hip", "spine", "chest", "neck1", "neck2"]], ["nk", ["chest", "neck1", "neck2", "neck3", "head", "+"]]]:
		var P := []; for n in e[1]: P.append(j(n) if n != "+" else j("head") + (j("head") - j("neck3")) * .6)
		for q in fi[e[0]]: var k := int(q[1]); NB.append([B[q[0]], e[0], k, float(q[2]), catd(P[k], P[k + 1], P[k + 2], P[k + 3], q[2]).normalized()])
	for w in ["L", "R"]:
		var S := j("w" + w + "a"); var E_ := j("w" + w + "b"); var H_ := j("w" + w + "1"); var f2 := (j("w" + w + "2e") - H_).normalized(); var P := [S - (E_ - S) * .5, S, E_, H_, H_ + f2 * .12]; AB[w] = []
		for q in fi["a" + w]: var k := int(q[1]); var ln: Vector3 = P[k + 2] - P[k + 1]; AB[w].append([B[q[0]], k, float(q[2]), (ln * .4 + catd(P[k], P[k + 1], P[k + 2], P[k + 3], q[2]) * .6).normalized()])
		for i in 4: var a := []; for q in fi["f%s%d" % [w, i + 1]]: a.append([B[q[0]], float(q[2])]); GB[w + str(i + 1)] = a
func lay(i: int, q: Quaternion, p: Vector3, sc := 1.0) -> void: sk.set_bone_pose(i, Transform3D(Basis(q).scaled(Vector3.ONE * sc), p))
func flesh(dt: float) -> void:
	var O := func(n: String) -> Vector3: return sk.get_bone_global_pose(B[n]).origin
	var Q := func(n: String) -> Quaternion: return sk.get_bone_global_pose(B[n]).basis.get_rotation_quaternion()
	var qh: Quaternion = Q.call("hip"); var qs: Quaternion = Q.call("spine"); var qc: Quaternion = Q.call("chest"); var q1: Quaternion = Q.call("neck1"); var q2: Quaternion = Q.call("neck2"); var q3: Quaternion = Q.call("neck3"); var q4: Quaternion = Q.call("head"); var inv := sk.global_transform.affine_inverse()
	# back and neck: one line from the root of the tail to the skull, no corner anywhere
	var hd: Vector3 = O.call("head"); var n3: Vector3 = O.call("neck3"); var T2 := inv * tail[mini(5, tail.size() - 1)]; var PP := {"tr": [T2, O.call("t1"), O.call("hip"), O.call("spine"), O.call("chest"), O.call("neck1"), O.call("neck2")], "nk": [O.call("chest"), O.call("neck1"), O.call("neck2"), n3, hd, hd + (hd - n3) * .6]}
	var RR := {"tr": [qh, qh, qh.slerp(qs, .5), qs.slerp(qc, .5), qc.slerp(q1, .5)], "nk": [qc.slerp(q1, .5), q1.slerp(q2, .5), q2.slerp(q3, .5), q3.slerp(q4, .6)]}
	for e in NB: var P: Array = PP[e[1]]; var R: Array = RR[e[1]]; var k: int = e[2]; var f: float = e[3]; var q: Quaternion = (R[k] as Quaternion).slerp(R[k + 1], f); var d := catd(P[k], P[k + 1], P[k + 2], P[k + 3], f); q = arc(q * (e[4] as Vector3), d) * q; lay(e[0], q, cat(P[k], P[k + 1], P[k + 2], P[k + 3], f))
	# the tail; in the airstream it flutters besides, quicker and quicker towards its tip
	var q0 := qh; var TT := PackedVector3Array(); TT.resize(tail.size()); var tside := (inv.basis * sk.global_basis.x).normalized()
	for i in tail.size(): var u := i / float(tail.size() - 1); TT[i] = inv * tail[i] + (tside * sin(gale.w * 2.3 - u * 15.0) + Vector3(0, 1, 0) * .6 * sin(gale.w * 1.9 - u * 13.0 + 1.1)) * .016 * u * u * gale.y
	for i in TB.size():
		var a := TT[i]; var b := TT[i + 1]; q0 = arc(q0 * TD[i + 1], b - a) * q0; var nx := q0; if i + 2 < tail.size(): nx = Quaternion.IDENTITY.slerp(arc(q0 * TD[i + 2], TT[i + 2] - TT[i + 1]), .5) * q0
		lay(TB[i], nx, b)
	# the wings: the arm is bent round, not broken, at the elbow; every finger is a rod that gives under the air and springs back
	var z := 0
	for w in ["L", "R"]:
		var W_: String = "w" + w; var sc := sk.get_bone_global_pose(B[W_ + "a"]).basis.get_scale().x; var S: Vector3 = O.call(W_ + "a"); var E_: Vector3 = O.call(W_ + "b"); var H_: Vector3 = O.call(W_ + "1"); var qa: Quaternion = WQ[W_ + "a"]; var qb: Quaternion = WQ[W_ + "b"]; var qf: Quaternion = WQ[W_ + "2"]; var f2 := qf * wing_dir(W_, "2").normalized(); var P := [S - (E_ - S) * .5, S, E_, H_, H_ + f2 * .12 * sc]; var R := [qa, qa.slerp(qb, .5), qb.slerp(qf, .35)]
		for e in AB[w]: var k: int = e[1]; var f: float = e[2]; var ln: Vector3 = P[k + 2] - P[k + 1]; var q: Quaternion = (R[k] as Quaternion).slerp(R[k + 1], f); var d: Vector3 = ln * .4 + catd(P[k], P[k + 1], P[k + 2], P[k + 3], f) * .6; q = arc(q * (e[3] as Vector3), d) * q; lay(e[0], q, (P[k + 1] as Vector3).lerp(P[k + 2], f) * .4 + cat(P[k], P[k + 1], P[k + 2], P[k + 3], f) * .6, lerpf(1.0, sc, smoothstep(.25, 1.2, k + f)))
		var wn: Vector3 = (WQ[W_ + "3"] as Quaternion) * Vector3(0, 0, -1); var wv := 0.0 # how fast the hand moves through the air: what is thin is left behind
		var wp := sk.global_transform * H_; if HV.has(w): wv = 30.0 * tanh(((wp - (HV[w] as Vector3)) / maxf(dt, .001) - vel * .8).dot(sk.global_basis.orthonormalized() * wn) / 30.0)
		HV[w] = wp
		for i in 4:
			var g := str(i + 1); var qg: Quaternion = WQ[W_ + g]; var dr := wing_dir(W_, g); var L := dr.length() * sc; var d := qg * dr.normalized(); var flex: float = [.13, .20, .27, .33][i]; var air = LD[z] * flex * .9 - wv * .0105 * (.7 + .25 * i) * lerpf(.55, 1.0, maxf(fly, run_)) + jolt * .22 * (.5 + .3 * i) * (1.0 - fly); var b := spring("fb" + w + g, air - .10 * (1.0 - fly) * (1.0 - fold * .4), [2.3, 1.9, 1.6, 1.4][i], .34, .3) + .018 * sin(t * (5.1 + i) + i * 2.0 + z) * clampf(vel.length() / 14.0, 0.0, 1.0); var c := spring("fc" + w + g, -.10 - .16 * fold * (1.0 - fly) - .05 * amp, 1.2, .6)
			b = .80 * tanh(b / .80); var side_ := wn.cross(d).normalized() * (1.0 if w == "L" else -1.0)
			for e in GB[w + g]: var f: float = e[1]; var tg := d + wn * 2.0 * b * f + side_ * 2.0 * c * f * .5; lay(e[0], arc(d, tg) * qg, H_ + (d * f * (1.0 - .16 * b * b * f) + wn * b * f * f + side_ * c * .5 * f * f) * L, sc)
		z += 1
	# the toes: they let go last, hang, spread, and grip
	for l in LEGS:
		var ft: Dictionary = feet[l]; var cu := 0.0; var k: float = ft.k
		if k >= 0.0: cu = .95 * sin(PI * clampf(k * 1.9, 0.0, 1.0)) - .55 * smoothstep(.55, .9, k) * (1.0 - smoothstep(.94, 1.0, k))
		cu = lerpf(cu, .55 + .12 * sin(t * 2.0 + l.hash() % 7), fly * (1.0 - clampf(gear, 0.0, 1.0))); cu = lerpf(cu, -.35, clampf(gear, 0.0, 1.0) * fly); cu = lerpf(cu, 1.25, float(grip.get(l, 0.0))); cu = spring("to" + l, cu, 2.6, .55); var G := sk.get_bone_global_pose(B[l + "c"]); var pv := j(l + "d") - j(l + "c"); sk.set_bone_pose(B[l + "t"], Transform3D(G.basis * Basis(Vector3.RIGHT, cu), G * pv))
		if l[0] == "H" and who == "umbral":
			if talons == null: talons = Talons.new(); sk.add_child(talons)
			talons.put(l, G, cu, dt)
var HV := {}
# ---------------------------------------------------------------- neck and head
## how far each part leans forward (0 straight up, half a turn of the clock lying flat), then the head (0 level)
const NECK := {"rest": [.06, -.16, .04, .02], "walk": [.50, .46, .40, .10], "fly": [1.10, 1.36, 1.34, .04], "hover": [.52, .74, .92, .14], "draw": [-.42, -.46, .30, -.20], "fire": [.92, 1.20, 1.18, .20], "run": [1.20, 1.16, 1.02, .05], "bite": [1.56, 1.96, 1.84, .62], "lie": [1.86, 1.66, 1.56, .10], "rear": [-.30, -.20, .36, .22], "flare": [.20, .46, .90, .26], "limp": [1.2, 1.9, 1.9, .9], "climb": [.02, .06, .34, -.22], "stalk": [.52, .60, .58, .10]}
var gz := Vector2.ZERO; var gzt := 1.0; var nbase := Vector3.INF; var nbv := Vector3.ZERO; var nacc := Vector3.ZERO
func neck(up: float) -> void:
	gzt -= dt_; if gzt < 0.0: gzt = randf_range(1.1, 3.6); gz = Vector2(randf_range(-.34, .34), randf_range(-.10, .13)) if randf() < .8 else Vector2.ZERO
	var idle_ := (1.0 - fire) * (1.0 - bow) * (1.0 - limp) * (1.0 - clampf(throat, 0.0, 1.0)) * lerpf(1.0, .55, fly); var gx := spring("gx", gz.x * idle_, 1.1, .70); var gy := spring("gy", gz.y * idle_, 1.0, .72)
	var P := [0.0, 0.0, 0.0, 0.0]; var hover := clampf(pitch / .75, 0.0, 1.0); var mv := clampf(vel.length() / 5.0, 0.0, 1.0); var mix := func(n: String, k: float) -> void: for i in 4: P[i] = lerpf(P[i], NECK[n][i], clampf(k, 0.0, 1.0))
	mix.call("rest", 1.0); mix.call("walk", mv * (1.0 - fly)); mix.call("run", smoothstep(5.0, 10.5, vel.length()) * (1.0 - fly)); mix.call("fly", fly); mix.call("hover", fly * hover); mix.call("climb", maxf(hangs * fly, throw_)); mix.call("flare", flare); mix.call("rear", rear); mix.call("draw", clampf(throat, 0.0, 1.2) * (1.0 - fire) * .95); mix.call("fire", fire); mix.call("bite", bow * (1.0 - lie)); mix.call("lie", lie); mix.call("limp", limp)
	var nod := sin(gait * TAU * 2.0 + .8) * .105 * mv * (1.0 - .75 * run_) * (1.0 - fly); var beatn := -drive(cyc - .03) * .055 * amp * fly * effort; var P_ := gait * TAU; var X := []; var Y := []; var wy := [.34, .66, .90, 1.0]
	# the neck has weight of its own: what the breast does, every joint above it does a little later and a little more; the skull alone is held still, as a bird holds it
	var bp := at("chest"); var loose := (1.0 - clampf(bow, 0.0, 1.0)) * (1.0 - .7 * fire) * (1.0 - clampf(lie, 0.0, 1.0)); if nbase == Vector3.INF or bp.distance_to(nbase) > 20.0: nbase = bp; nbv = vel
	var nv := (bp - nbase) / dt_; var na := ((nv - nbv) / dt_).limit_length(70.0); nbase = bp; nbv = nbv.lerp(nv, E(dt_, 24.0)); nacc = nacc.lerp(na, E(dt_, 14.0)); var la := Basis(Vector3.UP, face).inverse() * nacc; var carry := 0.0; var carry2 := 0.0
	for i in 4:
		var x: float = P[i] + (look_to.y + gy) * [.22, .40, .52, .95][i] + nod * (1.0 - .5 * i / 3.0) + run_ * [.070, .060, .030, -.050][i] * cos(TAU * (gait - .45)) + beatn * (1.0 - i * .3) + sin(t * .62 - i * .8) * .028 + jolt * .03 * (i - 1) - jaw * (.16 if i == 3 else .0) + (sin(t * 31.0 + i) * .012 * fire)
		for n in 2: # the wave runs on up the neck
			var key: String = ["nx", "ny"][n] + str(i)
			if S2.has(key):
				var th: float = S2[key][0] + up; var tq := (-la.z * cos(th) + la.y * sin(th)) if n == 0 else -la.x * sin(clampf(th, .35, 1.6)); S2[key][1] += tq * dt_ * [.030, .046, .060, .018][i] * loose
		x += carry * [.0, .50, .62, -.45][i] * loose
		X.append(spring("nx%d" % i, x, [.95, 1.15, 1.45, 1.9][i] * (1.0 + 1.1 * bow_to + .7 * fire_to), [.50, .44, .40, .62][i], -.35 if i < 2 else .1)); carry = clampf(X[i] - x, -.6, .6); Y.append(spring("ny%d" % i, carry2 * [.0, .5, .6, -.4][i] * loose + (look_to.x + gx) * wy[i] + (sin(P_ - .9) * .16 * (1.0 - .5 * i / 3.0) - sin(P_ - 1.6 - i * .55) * .110) * mv * (1.0 - fly) + sin(t * .41 - i * .7) * .045 * (1.0 - .5 * fly) + clampf(turnv * .44, -.62, .62) * fly * wy[i] + (.30 * lie if i == 0 else .12 * lie * i), [.80, .95, 1.2, 1.6][i], [.52, .46, .42, .62][i])); carry2 = clampf(float(S2["ny%d" % i][0]) - float(S2["ny%d" % i][2]), -.5, .5)
	var last := Quaternion.IDENTITY; var level := -bank * .75 * fly
	for i in 4: var lean_ := clampf(X[i] + up * [.72, .88, 1.0, 1.0][i], -1.1, 2.5); var q := Quaternion(Vector3.BACK, level * wy[i]) * Quaternion(Vector3.UP, Y[i]) * Quaternion(Vector3.RIGHT, lean_); sk.set_bone_pose_rotation(B[NK[i] if i < 3 else "head"], last.inverse() * q); last = q
	sk.set_bone_pose_rotation(B.jaw, Quaternion(Vector3.RIGHT, lerpf(J.bite[0], J.bite[1], jaw)))
# ---------------------------------------------------------------- all of him, once a step
func pose(dt: float) -> void:
	dt = clampf(dt, .0005, .05); dt_ = dt; t += dt; var p := global_position; if lastp == Vector3.INF or p.distance_to(lastp) > 25.0: lastp = p; lastv = vel; lastf = face; tail.clear(); for l in LEGS: feet[l].new = true
	var v := (p - lastp) / dt; vel = vel.lerp(v, E(dt, 9.0)); acc = acc.lerp((vel - lastv) / dt, E(dt, 5.0)).limit_length(30.0); turnv = lerpf(turnv, clampf(angle_difference(lastf, face) / dt, -3.0, 3.0), E(dt, 6.0)); lastp = p; lastv = vel; lastf = face
	
	if absf(fly - smoothstep(0.0, 1.0, flin)) > .002: flin = fly # set from outside
	flin = move_toward(flin, fly_to, dt * (2.3 if fly_to > fly else 2.0)); fly = smoothstep(0.0, 1.0, flin); fold = clampf(spring("fold", fold_to, .44 if fold_to > .5 else .74, .86, -.15), -.05, 1.05); bow = spring("bow", bow_to, 1.5, .72, -.6); drop = spring("drop", drop_to, .95, .62); rear = clampf(spring("rear", rear_to, .72, .72, -.3), 0.0, 1.1); throat = lerpf(throat, throat_to, E(dt, 4.0)); fire = lerpf(fire, fire_to, E(dt, 9.0 if fire_to > fire else 3.0)); flare = clampf(spring("flare", flare_to, .95, .80), 0.0, 1.1); tuck = clampf(spring("tuck", tuck_to, 1.1, .85), 0.0, 1.0); limp = lerpf(limp, limp_to, E(dt, 6.0)); gear = clampf(spring("gear", gear_to, .8, .7), 0.0, 1.1); crouch = spring("crouch", crouch_to, 1.25, .62); lie = clampf(spring("lie", lie_to, .85, .75), 0.0, 1.05)
	flash = maxf(0.0, flash - dt * 4.0); ember = lerpf(ember, ember_to, E(dt, 2.0)); shock = lerpf(shock, 0.0, E(dt, 5.0)); jolt = spring("jolt", shock, 1.9, .34); breath = sin(t * TAU * lerpf(.17, .30, clampf(effort * fly, 0.0, 1.0))); beating(dt)
	var on := spoke and Snd.talking(voice); var mo := Snd.mouth().x if on else 0.0; chew = lerpf(chew, mo, E(dt, 12.0)); jaw = lerpf(jaw, maxf(jaw_to, chew * .62), E(dt, 11.0))
	# how he lies in the air
	var f := Vector3(sin(face), 0, cos(face)); var vf := maxf(0.0, vel.dot(f)); var climb := atan2(vel.y, maxf(vf, 5.0)); var slow_ := 1.0 - smoothstep(5.0, 17.0, vf); var want := lerpf(clampf(climb * .98, -1.30, 1.00) + .05, .72 + clampf(climb * .2, -.2, .2) + .38 * hangs, slow_) - clampf(acc.dot(f) * .018, -.25, .25); want = lerpf(want, clampf(climb, -1.35, .9), tuck); want = lerpf(want, .10, clampf(maxf(flare, gear), 0.0, 1.0) if fly_to > .5 and gear_to > .9 else flare); want = lerpf(want, -.35 + sin(t * 2.3) * .2, limp)
	pitch = spring("pitch", want * fly, lerpf(.55, .9, tuck) if fly_to > .5 else 1.15, .78) + .105 * sin(TAU * (cyc + .06)) * amp * fly * effort * (1.0 - .6 * flare); bank = spring("bank", clampf(-atan(turnv * maxf(vf, 7.0) / 7.6), -1.36, 1.36) * fly + limp * sin(t * 2.9) * .7, .60, .74)
	var bob := spring("bob", drive(cyc - .05) * amp * fly * effort * 2.1 * (1.0 - .72 * flare) - .30 * amp * fly, .85, .50); heave = S2["bob"][1] # the stroke lifts him, and he sinks between
	basis = Basis(Vector3.UP, face) * Basis(Vector3.RIGHT, -pitch) * Basis(Vector3.BACK, bank); var com := Vector3(0, .40 * size, .08 * size); model.position = basis.inverse() * (Basis(Vector3.UP, face) * com + Vector3(0, bob, 0)) - com
	hangs = lerpf(hangs, hangs_(slow_), E(dt, 3.2)); tent = clampf(spring("tent", 1.0 if fly < .3 and fold_to > .5 and lie_to < .1 and Vector2(vel.x, vel.z).length() > 1.0 else 0.0, .55, .8), 0.0, 1.05); throw_ = lerpf(throw_, throw_to, E(dt, 6.5)); var gal := cos(TAU * gait) * run_; var ris := sin(TAU * (gait - .16)) * run_ * .30; gal *= .22
	# the trunk
	var bend := spring("bend", clampf(turnv * .32, -.40, .40) * fly, 1.1, .62, .2); var arch_ := spring("arch", clampf(float(S2["pitch"][1]) * .16, -.22, .22) * fly, 1.2, .65)
	var mv := clampf(vel.length() / 3.0 + absf(turnv), 0.0, 1.0) * (1.0 - fly); var P := gait * TAU; var lift := 0.0; var roll := 0.0
	for l in LEGS: if feet[l].k >= 0.0: roll += (1.0 if l[1] == "L" else -1.0) * .074 * sin(PI * feet[l].k) * (1.0 if l[0] == "H" else .6)
	roll = spring("roll", roll * (1.0 - fly), 1.1, .6); lift = -drop * .235 - crouch * .135 - lie * .245 - mv * .012 + breath * .0035
	var wk := mv * (1.0 - run_); var sway_ := .020 * sin(P + .6) * wk; var sink_ := (-.0105 * cos(P * 2.0 + .5) - .004) * wk; var surge := .016 * sin(P * 2.0 + 1.3) * wk
	sk.set_bone_pose_position(B.hip, j("hip") + Vector3(-roll * .25 + sway_, lift + sink_ + .009 * cos(TAU * (gait - .93)) * run_, surge)); sk.set_bone_pose_rotation(B.hip, Quaternion.from_euler(Vector3(-rear * .62 + crouch * .06 - ris * .10 + gal * .10, sin(P) * .175 * mv - turnv * .10 * (1.0 - fly) - bend * .55, roll + lie * .30))); sk.set_bone_pose_rotation(B.spine, Quaternion.from_euler(Vector3(-rear * .20 - breath * .012 - .05 * drive(cyc - .04) * amp * fly * effort - arch_ + bow * .10 + gal * .15 + .060 * sin(P * 2.0 - .4) * wk, -sin(P - .6) * .215 * mv + turnv * .09 + bend, -roll * .7 + lie * .12)))
	sk.set_bone_pose_rotation(B.chest, Quaternion.from_euler(Vector3(rear * .10 + breath * .014 + .07 * drive(cyc - .02) * amp * fly * effort - throat * (1.0 - fire) * .10 + fire * .07 - arch_ * .8 + bow * .16 + gal * .12 - .084 * sin(P * 2.0 + .5) * wk, -sin(P - 1.3) * .190 * mv + turnv * .09 + bend, -roll * .5 + lie * .10)))
	var up := pitch + rear * .72 + breath * .0; neck(up); wings(); walk(dt); tails(dt); flesh(dt)
	var body := Vector4(breath * .5 + .5 + throat * (1.0 - fire) * 1.5, maxf(0.0, drive(cyc)) * amp * fly * effort, shock, fire)
	for g: ShaderMaterial in [skin, maw]: g.set_shader_parameter("throat", throat + fire * .9); g.set_shader_parameter("ember", ember + .25 * chew + fire * .8); g.set_shader_parameter("flash", flash); g.set_shader_parameter("healed", healed); g.set_shader_parameter("body_", body); g.set_shader_parameter("gale_", gale)
	if J.has("eye"): var hq := sk.get_bone_global_pose(B.head); var e_ := j("eye") - j("head"); maw.set_shader_parameter("eye_l", hq * e_); maw.set_shader_parameter("eye_r", hq * Vector3(-e_.x, e_.y, e_.z)); maw.set_shader_parameter("eyes", eyes); maw.set_shader_parameter("lid", lid)
	maw.set_shader_parameter("glow_", clampf(throat * .9 + fire * 1.7 + (jaw * .05 * ember if who == "umbral" else deep_light), 0.0, 2.6))

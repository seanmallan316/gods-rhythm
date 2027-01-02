class_name Umbral extends Node3D
## The Umbralith, the Moralith's brother: how he moves. Who he is and how he fights is in brother.gd.
## He is told where to be (global_position, face) and what he is about; everything else follows from how he really moves, learned from bats, great birds and crocodiles:
##  - a beat is a quick full-span stroke down and a slow recovery; on the way up elbow and wrist fold and the wing is little more than half as wide; the wrist runs after the elbow, the fingers after the wrist;
##  - the stroke lifts him: he rises through it and sinks while the wings recover, and his nose goes before his body; fast and level he beats softly and sails in between, slow he hangs steep and beats deep;
##  - he leans into every turn, his head stays level, neck and tail run after the body like a whip;
##  - on the ground his feet stand where they stand. One after the other they are lifted, hind foot first, then the fore foot on the same side, each more than two thirds of the time under load.
const TALL := 18.0; const SPAN := 1.34; const NK := ["neck1", "neck2", "neck3"]; const LEGS := ["HL", "FL", "HR", "FR"]
var sk: Skeleton3D; var J := {}; var B := {}; var size := 1.0; var skin: ShaderMaterial; var maw: ShaderMaterial; var mi: MeshInstance3D; var model: Node3D; var t := randf() * 20.0
# what he is asked for (..._to) and what he is at the moment
var fly_to := 0.0; var fly := 0.0; var fold_to := 1.0; var fold := 1.0; var look_to := Vector2.ZERO; var bow_to := 0.0; var bow := 0.0; var jaw_to := 0.0; var jaw := 0.0; var drop_to := 0.0; var drop := 0.0; var rear_to := 0.0; var rear := 0.0; var throat_to := 0.0; var throat := 0.0
var fire_to := 0.0; var fire := 0.0; var flare_to := 0.0; var flare := 0.0; var tuck_to := 0.0; var tuck := 0.0; var limp_to := 0.0; var limp := 0.0; var gear_to := 0.0; var gear := 0.0; var crouch_to := 0.0; var crouch := 0.0; var lie_to := 0.0; var lie := 0.0
var face := 0.0; var hang := 0.0; var hangs := 0.0; var tent := 0.0; var run_ := 0.0; var throw_ := 0.0; var throw_to := 0.0; var whip := 0.0; var curl := 0.0; var flash := 0.0; var ember := .6; var ember_to := .6; var healed := 0.0; var spoke := true; var chew := 0.0; var push := 0.0
# how he really moves, read off from where he is
var vel := Vector3.ZERO; var acc := Vector3.ZERO; var turnv := 0.0; var lastp := Vector3.INF; var lastv := Vector3.ZERO; var lastf := 0.0; var pitch := 0.0; var bank := 0.0; var effort := .5; var cyc := 0.0; var amp := 0.0; var sail := 0.0; var sailing := false; var beats := 0; var strokes := 0; var heave := 0.0; var gait := 0.0; var dt_ := .016
var floor_at := Callable(); var on_step := Callable(); var on_stroke := Callable(); var feet := {}; var S2 := {}; var tail := PackedVector3Array(); var tailq := PackedVector3Array(); var tlen := PackedFloat32Array(); var azx := {}; var breath := 0.0; var shock := 0.0
func _ready() -> void:
	J = JSON.parse_string(FileAccess.get_file_as_string("res://things/umbral.json")); model = (load("res://things/umbral.glb") as PackedScene).instantiate(); add_child(model); sk = model.find_children("*", "Skeleton3D", true, false)[0]; mi = model.find_children("*", "MeshInstance3D", true, false)[0]; size = TALL / float(J.tall); model.scale = Vector3.ONE * size; mi.extra_cull_margin = 16.0
	skin = Kit.sm("umbral"); skin.set_shader_parameter("tex", load("res://tex/umbral_c.webp")); skin.set_shader_parameter("nrm", load("res://tex/umbral_n.webp")); skin.set_shader_parameter("grain", load("res://tex/noise.png")); maw = Kit.sm("maw"); mi.set_surface_override_material(0, skin); mi.set_surface_override_material(1, maw)
	for i in sk.get_bone_count(): B[sk.get_bone_name(i)] = i
	for k in ["a", "b", "1", "2", "3", "4"]: var d := wing_dir("wL", k); azx[k] = atan2(d.y, d.x)
	for l in LEGS: feet[l] = {"w": Vector3.ZERO, "k": -1.0, "from": Vector3.ZERO, "to": Vector3.ZERO, "dur": .6, "was": 0.0, "yaw": 0.0, "yf": 0.0, "yt": 0.0, "new": true}
func j(n: String) -> Vector3: return Beast.v3(J[n])
func at(n: String, o := Vector3.ZERO) -> Vector3: return sk.global_transform * (sk.get_bone_global_pose(B[n]) * o)
func throat_at() -> Vector3: return at("neck1", j("throat") - j("neck1"))
func muzzle() -> Vector3: return at("head", j("nose") - j("head") + Vector3(0, -.03, .01))
func ahead() -> Vector3: return (sk.global_basis * sk.get_bone_global_pose(B.head).basis * Vector3(0, -.10, 1)).normalized()
func head_at() -> Vector3: return at("head", Vector3(0, .02, .05))
func wing_dir(w: String, k: String) -> Vector3: var e: Vector3 = j(w + "b") if k == "a" else j(w + "1") if k == "b" else j(w + k + "e"); return e - j(w + k)
static func arc(a: Vector3, b: Vector3) -> Quaternion: return Quaternion(a.normalized(), b.normalized())
static func E(dt: float, k: float) -> float: return 1.0 - exp(-dt * k)
## a thing with weight on a spring: f how quick, z how soon it is still, r how it begins (below 0 it first draws back)
func spring(k: String, x: float, f: float, z := .6, r := 0.0) -> float:
	var s: Array = S2.get(k, [x, 0.0, x]); var dt := dt_; var k1 := z / (PI * f); var k2 := 1.0 / ((TAU * f) * (TAU * f)); var k3 := r * z / (TAU * f); var xd: float = (x - s[2]) / maxf(dt, .0001); s[2] = x; k2 = maxf(k2, maxf(dt * dt * .5 + dt * k1 * .5, dt * k1)); s[0] += s[1] * dt; s[1] += dt * (x + k3 * xd - s[0] - k1 * s[1]) / k2; S2[k] = s; return s[0]
func hangs_(slow: float) -> float: return slow * smoothstep(1.5, 5.5, vel.y) * fly # climbing with next to no way on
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
	var f0 := lerpf(.46, .66, clampf(effort, 0.0, 1.15)); var was := cyc; if amp > .04 or not sailing: cyc += dt * f0
	if int(cyc) != int(was):
		cyc = fposmod(cyc, 1.0); strokes += 1; beats -= 1
		if beats <= 0 and effort < .60 and fly > .9: sailing = true; sail = randf_range(1.5, 2.9); beats = 3 + randi() % 3
		if not sailing and fly > .3 and on_stroke.is_valid(): on_stroke.call(effort)
	if sailing:
		sail -= dt; if sail <= 0.0: sailing = false; cyc = .80
	if tuck_to > .5: sailing = true; sail = maxf(sail, .25)
	amp = lerpf(amp, 0.0 if sailing else lerpf(.50, 1.0, clampf(effort, 0.0, 1.0)), E(dt, 3.0 if sailing else 4.5))
## every bone of the wing is given by three angles: how high it stands, how far it lies swept back in the plane of the wing, how it is turned about its own length
const FOLDED := {"a": [-60.0, -98.0], "b": [-76.0, 86.0], "1": [-80.0, -80.0], "2": [-82.0, -73.0], "3": [-84.0, -65.0], "4": [-86.0, -57.0]}
const UP := {"a": 40.0, "b": -6.0, "1": 60.0, "2": 52.0, "3": 43.0, "4": 32.0}; const SHUT := {"a": 74.0, "b": -22.0, "1": 84.0, "2": 74.0, "3": 62.0, "4": 48.0}; const TENT := {"a": [60.0, -50.0, 0.0], "b": [60.0, 24.0, 0.0], "1": [-58.0, -90.0, -36.0], "2": [-64.0, -77.0, -34.0], "3": [-70.0, -63.0, -30.0], "4": [-74.0, -49.0, -24.0]}; const LAG := {"a": 0.0, "b": .045, "1": .105, "2": .115, "3": .125, "4": .135}
func wings() -> void:
	var cg := sk.get_bone_global_pose(B.chest).basis.get_rotation_quaternion(); var hover := clampf(pitch / .75, 0.0, 1.0); var A := deg_to_rad(lerpf(36.0, 60.0, clampf(effort, 0.0, 1.1))) * amp; var load_ := [0.0, 0.0]; var i := 0
	for s in [1.0, -1.0]:
		var w := "wL" if s > 0 else "wR"; var G := {}; var turn = bank * s * .10
		for k in ["a", "b", "1", "2", "3", "4"]:
			var ph: float = cyc - LAG[k]; var st := stroke(ph); var fl := flexed(ph) * amp * lerpf(.62, .92, clampf(effort, 0.0, 1.0)); var hand: bool = k in ["1", "2", "3", "4"]
			var hi = deg_to_rad(7.0 + 3.0 * sin(t * .9 + i)) + A * st * (1.0 if st > 0 else .92) + turn; if hand: hi += A * .20 * (st - stroke(cyc)) - deg_to_rad(lerpf(16.0, 74.0, hover)) * fl + .05 * sin(t * 1.7 - LAG[k] * 20.0 + i * 2.0) * (1.0 - amp)
			var back := deg_to_rad(UP[k]) * (1.0 - (.55 if hand else .25) * hover) * maxf(fl, .05 + .04 * sin(t * .6 + i)) + deg_to_rad(4.0 + 13.0 * st * lerpf(1.0, 1.8, hover)) * amp; back = lerpf(back, deg_to_rad(SHUT[k]), tuck); var tw := deg_to_rad(20.0 if hand else 9.0) * drive(ph) * amp
			hi = lerpf(hi, deg_to_rad(4.0), tuck * .8); if flare > .01: hi = lerpf(hi, deg_to_rad(16.0) + A * st, flare); back = lerpf(back, deg_to_rad(-10.0 if not hand else -4.0), flare * (1.0 - fl)); tw -= flare * .22
			if limp > .01: hi = lerpf(hi, deg_to_rad([58.0, 66.0, 74.0][0 if k == "a" else 1 if k == "b" else 2]) + sin(t * 9.0 + i * 1.4 + LAG[k] * 30.0) * .12, limp); back = lerpf(back, deg_to_rad(UP[k]) * (.7 + .2 * sin(t * 7.0 + i)), limp)
			# on the ground: spread to threaten, or folded along his sides; it closes from the arm outward and opens from the wrist
			var gh := deg_to_rad(40.0 if not hand else 34.0) + .05 * sin(t * 1.1 - LAG[k] * 9.0 + i); var gb := deg_to_rad(UP[k]) * .34 + .05 * sin(t * .8 + i); var gt := -deg_to_rad(58.0)
			var dip := 0.0
			if run_ > .01: # the wings help him run: up while the hind legs swing through, down as the fore legs leave the ground
				var rs := cos(TAU * (gait - .78 - LAG[k] * .9)); gh = lerpf(gh, deg_to_rad(34.0 if not hand else 6.0) + deg_to_rad(30.0 if not hand else 48.0) * rs, run_); gb = lerpf(gb, deg_to_rad(UP[k]) * (.62 - .30 * rs), run_); gt = lerpf(gt, -deg_to_rad(40.0), run_)
			hi = lerpf(gh, hi, fly); back = lerpf(gb, back, fly); tw = lerpf(gt, tw, fly)
			var cl := smoothstep(.0, .80, fold) if not hand else smoothstep(.22, 1.0, fold); cl *= (1.0 - fly) * (1.0 - run_ * .94); var F: Array = FOLDED[k]; var TN: Array = TENT[k]; var shake := (breath * .02 + shock * .10) * (1.0 if not hand else 1.6)
			hi = lerpf(hi, deg_to_rad(lerpf(F[0], TN[0], tent)) + shake + sin(gait * TAU * 2.0 - LAG[k] * 14.0) * .035 * tent, cl); back = lerpf(back, float(azx[k]) - deg_to_rad(lerpf(F[1], TN[1], tent)), cl); tw = lerpf(tw, 0.0, cl); dip = deg_to_rad(TN[2]) * tent * cl + .62 * hangs * fly # standing on his tail he still strokes up and down, not to and fro
			if lie > .01: var o := 1.0 if s > 0 else .55; hi = lerpf(hi, deg_to_rad(lerpf(-62.0, -46.0 if not hand else -20.0, o)), lie); back = lerpf(back, deg_to_rad(UP[k]) * lerpf(1.5, .55, o), lie); tw = lerpf(tw, 0.0, lie) # fallen: one wing sprawls over the stones
			G[k] = cg * Quaternion(Vector3.RIGHT, dip) * Quaternion(Vector3.BACK, s * hi) * Quaternion(Vector3.UP, s * back) * Quaternion(Vector3.RIGHT, PI * .5 + tw)
			var pq: Quaternion = cg if k == "a" else G.a if k == "b" else G.b; sk.set_bone_pose_rotation(B[w + k], pq.inverse() * G[k])
		sk.set_bone_pose_scale(B[w + "a"], Vector3.ONE * lerpf(SPAN, 1.10, fold * (1.0 - fly))); load_[i] = drive(cyc - .09) * amp * fly * (.5 + .6 * effort) + .30 * fly * (1.0 - amp) * (1.0 - tuck) + flare * .5 - limp * .9; skin.set_shader_parameter("wnL" if i == 0 else "wnR", (G["3"] as Quaternion) * Vector3(0, 0, -1)); i += 1
	skin.set_shader_parameter("load_", Vector4(load_[0], load_[1], clampf(vel.length() / 24.0, 0.0, 1.4) * (1.0 - fold * (1.0 - fly)), t))
# ---------------------------------------------------------------- the legs
## two bones reach for a place
func leg(l: String, foot: Vector3, roll: float, yaw := 0.0) -> void:
	var a := j(l + "a"); var b := j(l + "b"); var c := j(l + "c"); var toe := j(l + "d"); var fr := l[0] == "F"; var par := sk.get_bone_parent(B[l + "a"]); var pg := sk.get_bone_global_pose(par); var A := pg * (a - j("chest" if fr else "hip")); var fb := Basis.from_euler(Vector3(roll, yaw, 0)); var ank := foot + fb * (c - toe); var l0 := a.distance_to(b); var l1 := b.distance_to(c); var d := ank - A; var m := clampf(d.length(), absf(l0 - l1) + .01, (l0 + l1) * .996); var n := d.normalized()
	var bend := (b - a) - (c - a).normalized() * (b - a).dot((c - a).normalized()); var out := (1.0 if l[1] == "L" else -1.0) * .16; bend = (pg.basis * (bend.normalized() * .3 + Vector3(out, 0, -.55 if fr else 1.0))).normalized(); bend = (bend - n * bend.dot(n)).normalized(); var co := clampf((l0 * l0 + m * m - l1 * l1) / (2 * l0 * m), -1, 1); var kn := A + n * l0 * co + bend * l0 * sqrt(1 - co * co); var en := A + n * m
	var ga := Basis(arc(b - a, kn - A)); var gb := Basis(arc(c - b, en - kn)); sk.set_bone_pose_rotation(B[l + "a"], (pg.basis.orthonormalized().inverse() * ga).get_rotation_quaternion()); sk.set_bone_pose_rotation(B[l + "b"], (ga.inverse() * gb).get_rotation_quaternion()); sk.set_bone_pose_rotation(B[l + "c"], (gb.inverse() * fb).get_rotation_quaternion())
func ground(p: Vector3) -> float: return float(floor_at.call(p)) if floor_at.is_valid() else global_position.y
func stand_at(l: String, ahead_: Vector3, yaw: float) -> Vector3: var q := j(l + "d"); q.x *= 1.22; var p := global_position + Basis(Vector3.UP, yaw) * (Vector3(q.x, 0, q.z) * size) + ahead_; p.y = ground(p); return p
const WALK := {"HL": .0, "FL": .24, "HR": .5, "FR": .74}; const RUN := {"HL": .0, "FL": .46, "HR": .11, "FR": .60} # a gallop: hind, hind, fore, fore
func walk(dt: float) -> void:
	var hv := Vector3(vel.x, 0, vel.z); var sp := hv.length(); var run := smoothstep(7.5, 12.0, sp); var eff := maxf(sp, absf(turnv) * 7.5) * (1.0 - fly); var L := lerpf(8.6, 15.5, run); var du := lerpf(.74, .44, run); run_ = lerpf(run_, run * (1.0 - fly), E(dt, 3.0)); gait = fposmod(gait + dt * eff / L, 1.0); var busy := 0; for l in LEGS: if feet[l].k >= 0.0: busy += 1
	for l in LEGS:
		var f: Dictionary = feet[l]; var home := stand_at(l, Vector3.ZERO, face)
		if f.new or fly > .6 or f.w.distance_to(home) > 11.0: f.w = home; f.k = -1.0; f.yaw = face; f.new = false; f.was = fposmod(gait + lerpf(WALK[l], RUN[l], run), 1.0); continue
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
		var f: Dictionary = feet[l]; var w: Vector3 = f.w; var roll := 0.0; var yw: float = f.yaw
		if f.k >= 0.0: var k: float = f.k; var e := k * k * (3.0 - 2.0 * k); w = f.from.lerp(f.to, e); w.y += sin(PI * pow(k, .85)) * size * lerpf(.070, .125, run); roll = lerpf(.75, -.30, k) * sin(PI * minf(1.0, k * 1.15)); yw = lerp_angle(f.yf, f.yt, e) # the heel comes off first, the claws hang, then the foot is set down flat
		var loc := sk.global_transform.affine_inverse() * w; var fr: bool = l[0] == "F"; var toe := j(l + "d"); loc.y += toe.y; var sd := 1.0 if l[1] == "L" else -1.0; var yl := angle_difference(face, yw)
		if fr and rear > .02: loc = loc.lerp(sk.get_bone_global_pose(B.chest) * (j(l + "a") - j("chest") + Vector3(.03 * sd, -.21 + .03 * sin(t * 2.0 + sd), .15)), rear); roll = lerpf(roll, .8, rear)
		if fly > .01: # flying: fore legs drawn up under the chest, hind legs stretched out behind; before landing they swing forward and the claws open
			var hg := sk.get_bone_global_pose(B.chest if fr else B.hip); var ob := j(l + "a") - j("chest" if fr else "hip"); var sway := spring("leg" + l, clampf(-heave * .012 - acc.y * .002, -.06, .06), 1.1, .30)
			var air := Vector3(.01 * sd, -.155, .075) if fr else Vector3(.015 * sd, -.115, -.235); var land_ := Vector3(.03 * sd, -.24, .17) if fr else Vector3(.045 * sd, -.25, .15); var loose := Vector3(.06 * sd, -.20 + .05 * sin(t * 6.0 + sd), .02 + .09 * sin(t * 5.0 + sd * 2.0)); var q := air.lerp(land_, maxf(gear, curl)).lerp(loose, limp) + Vector3(0, sway, sway * .6)
			var upr := hangs * (1.0 - limp) * (1.0 - maxf(gear * .6, curl)); var goal := hg * (ob + q)
			if upr > .01: var yb := Basis(Vector3.UP, face); var wj := sk.global_transform * (hg * ob); var sw := sin(cyc * TAU + sd * .5) * .018 - heave * .004; goal = goal.lerp(sk.global_transform.affine_inverse() * (wj + yb * (Vector3(.02 * sd, -.285 - sway, .085 + sw) if fr else Vector3(.030 * sd, -.405 - sway, -.030 + sw * 1.6)) * size), upr)
			loc = loc.lerp(goal, fly); roll = lerpf(roll, lerpf(lerpf(.95 if fr else 1.45, -.35, maxf(gear, curl)), (1.25 if fr else 1.0) + pitch, upr), fly); yl *= 1.0 - fly
		leg(l, loc, roll, yl)
# ---------------------------------------------------------------- the tail: a chain that is dragged
func tails(dt: float) -> void:
	var N := ["t1", "t2", "t3", "t4", "t5", "t6", "tEnd"]; var hg := sk.global_transform * sk.get_bone_global_pose(B.hip); var base := hg * (j("t1") - j("hip"))
	if tail.size() != 7: tail.resize(7); tailq.resize(7); tlen.resize(7); for i in 7: tail[i] = hg * (j(N[i]) - j("hip")); tailq[i] = tail[i]; tlen[i] = 0.0 if i == 0 else j(N[i]).distance_to(j(N[i - 1])) * size
	var n := clampi(int(ceil(dt / .017)), 1, 3); var h := dt / n
	for q in n:
		tail[0] = base; var dir := (hg.basis.orthonormalized() * (j("t2") - j("t1"))).normalized()
		for i in range(1, 7):
			var side = sin(t * .85 - i * .62) * (.06 + .03 * i) * (1.0 - .4 * fly) + whip * [0, .16, .24, .30, .34, .38, .40][i] + curl * .18 + clampf(-turnv * .30, -.35, .35); var up = (.03 * sin(t * .6 - i * .5)) + hang * [0, -.62, -.50, -.30, -.12, .05, .16][i] + (.0 if i > 1 else .10 * fly) - fly * .10 * amp * drive(cyc - .10 - i * .055) * (.4 + .15 * i) + flare * (.55 if i == 1 else -.10)
			var ax := hg.basis.y.normalized(); var rx := hg.basis.x.normalized(); var rd := (j(N[i]) - j(N[i - 1])).normalized(); var pd := (j(N[i - 1]) - j(N[maxi(i - 2, 0)])).normalized() if i > 1 else rd; var bendq := arc(pd, rd) if i > 1 else Quaternion.IDENTITY; var want := (Quaternion(ax, side) * Quaternion(rx, up) * ((hg.basis.orthonormalized() * Basis(bendq) * hg.basis.orthonormalized().inverse()) * dir)).normalized()
			var v := (tail[i] - tailq[i]) * (1.0 - h * (2.2 + 1.2 * fly)); tailq[i] = tail[i]; var p := tail[i] + v + Vector3(0, -6.0 * (1.0 - fly) * h * h, 0); var goal := tail[i - 1] + want * tlen[i]; p = p.lerp(goal, 1.0 - exp(-h * lerpf(11.0, 4.2, (i - 1) / 5.0) * (1.0 + absf(whip) * 1.5)))
			if fly < .6 and hang < .2: var g := ground(p) + size * lerpf(.050, .020, i / 6.0); if p.y < g: p.y = g; tailq[i] = tailq[i].lerp(Vector3(p.x, tailq[i].y, p.z), .15)
			p = tail[i - 1] + (p - tail[i - 1]).normalized() * tlen[i]; tail[i] = p; dir = (p - tail[i - 1]).normalized()
	var inv := sk.global_transform.basis.orthonormalized().inverse(); var pq := sk.get_bone_global_pose(B.hip).basis.get_rotation_quaternion()
	for i in 6: var bd := j(N[i + 1]) - j(N[i]); var wd := inv * (tail[i + 1] - tail[i]); var loc := pq.inverse() * wd; var r := arc(bd, loc); sk.set_bone_pose_rotation(B[N[i]], r); pq = pq * r
# ---------------------------------------------------------------- neck and head
## how far each part leans forward (0 straight up, half a turn of the clock lying flat), then the head (0 level)
const NECK := {"rest": [.06, -.16, .04, .02], "walk": [.50, .46, .40, .10], "fly": [1.10, 1.36, 1.34, .04], "hover": [.52, .74, .92, .14], "draw": [-.42, -.46, .30, -.20], "fire": [.92, 1.20, 1.18, .20], "run": [1.08, .98, .84, .06], "bite": [1.56, 1.96, 1.84, .62], "lie": [1.86, 1.66, 1.56, .10], "rear": [-.30, -.20, .36, .22], "flare": [.20, .46, .90, .26], "limp": [1.2, 1.9, 1.9, .9], "climb": [.02, .06, .34, -.22], "stalk": [.52, .60, .58, .10]}
func neck(up: float) -> void:
	var P := [0.0, 0.0, 0.0, 0.0]; var hover := clampf(pitch / .75, 0.0, 1.0); var mv := clampf(vel.length() / 5.0, 0.0, 1.0); var mix := func(n: String, k: float) -> void: for i in 4: P[i] = lerpf(P[i], NECK[n][i], clampf(k, 0.0, 1.0))
	mix.call("rest", 1.0); mix.call("walk", mv * (1.0 - fly)); mix.call("run", smoothstep(5.0, 10.5, vel.length()) * (1.0 - fly)); mix.call("fly", fly); mix.call("hover", fly * hover); mix.call("climb", maxf(hangs * fly, throw_)); mix.call("flare", flare); mix.call("rear", rear); mix.call("draw", clampf(throat, 0.0, 1.2) * (1.0 - fire) * .95); mix.call("fire", fire); mix.call("bite", bow * (1.0 - lie)); mix.call("lie", lie); mix.call("limp", limp)
	var nod := sin(gait * TAU * 2.0 + .8) * .045 * mv * (1.0 - fly); var beatn := -drive(cyc - .03) * .055 * amp * fly * effort; var X := []; var Y := []; var wy := [.34, .66, .90, 1.0]
	for i in 4:
		var x: float = P[i] + look_to.y * [.22, .40, .52, .95][i] + nod * (1.0 - .5 * i / 3.0) + run_ * [.30, .26, .12, -.16][i] * cos(TAU * (gait - .45)) + beatn * (1.0 - i * .3) + sin(t * .62 - i * .8) * .028 + shock * .03 * (i - 1) - jaw * (.16 if i == 3 else .0) + (sin(t * 31.0 + i) * .012 * fire)
		X.append(spring("nx%d" % i, x, [.95, 1.15, 1.45, 1.9][i] * (1.0 + 1.1 * bow_to + .7 * fire_to), [.62, .60, .62, .72][i], -.35 if i < 2 else .1)); Y.append(spring("ny%d" % i, look_to.x * wy[i] + sin(t * .41 - i * .7) * .045 * (1.0 - .5 * fly) + clampf(turnv * .44, -.62, .62) * fly * wy[i] + (.30 * lie if i == 0 else .12 * lie * i), [.80, .95, 1.2, 1.6][i], [.66, .62, .62, .74][i]))
	var last := Quaternion.IDENTITY; var level := -bank * .75 * fly
	for i in 4: var lean_ := clampf(X[i] + up * [.72, .88, 1.0, 1.0][i], -1.1, 2.5); var q := Quaternion(Vector3.BACK, level * wy[i]) * Quaternion(Vector3.UP, Y[i]) * Quaternion(Vector3.RIGHT, lean_); sk.set_bone_pose_rotation(B[NK[i] if i < 3 else "head"], last.inverse() * q); last = q
	sk.set_bone_pose_rotation(B.jaw, Quaternion(Vector3.RIGHT, jaw * .66))
# ---------------------------------------------------------------- all of him, once a step
func pose(dt: float) -> void:
	dt = clampf(dt, .0005, .05); dt_ = dt; t += dt; var p := global_position; if lastp == Vector3.INF or p.distance_to(lastp) > 25.0: lastp = p; lastv = vel; lastf = face; tail.clear(); for l in LEGS: feet[l].new = true
	var v := (p - lastp) / dt; vel = vel.lerp(v, E(dt, 9.0)); acc = acc.lerp((vel - lastv) / dt, E(dt, 5.0)).limit_length(30.0); turnv = lerpf(turnv, clampf(angle_difference(lastf, face) / dt, -3.0, 3.0), E(dt, 6.0)); lastp = p; lastv = vel; lastf = face
	fly = move_toward(fly, fly_to, dt * (2.6 if fly_to > fly else 2.2)); fold = clampf(spring("fold", fold_to, .44 if fold_to > .5 else .74, .86, -.15), -.05, 1.05); bow = spring("bow", bow_to, 1.5, .72, -.6); drop = spring("drop", drop_to, .95, .62); rear = clampf(spring("rear", rear_to, .72, .72, -.3), 0.0, 1.1); throat = lerpf(throat, throat_to, E(dt, 4.0)); fire = lerpf(fire, fire_to, E(dt, 9.0 if fire_to > fire else 3.0)); flare = clampf(spring("flare", flare_to, .95, .80), 0.0, 1.1); tuck = clampf(spring("tuck", tuck_to, 1.1, .85), 0.0, 1.0); limp = lerpf(limp, limp_to, E(dt, 6.0)); gear = clampf(spring("gear", gear_to, .8, .7), 0.0, 1.1); crouch = spring("crouch", crouch_to, 1.25, .62); lie = clampf(spring("lie", lie_to, .85, .75), 0.0, 1.05)
	flash = maxf(0.0, flash - dt * 4.0); ember = lerpf(ember, ember_to, E(dt, 2.0)); shock = lerpf(shock, 0.0, E(dt, 5.0)); breath = sin(t * TAU * lerpf(.17, .30, clampf(effort * fly, 0.0, 1.0))); beating(dt)
	var on := spoke and Snd.talking("The Umbralith"); var mo := Snd.mouth().x if on else 0.0; chew = lerpf(chew, mo, E(dt, 12.0)); jaw = lerpf(jaw, maxf(jaw_to, chew * .62), E(dt, 11.0))
	# how he lies in the air
	var f := Vector3(sin(face), 0, cos(face)); var vf := maxf(0.0, vel.dot(f)); var climb := atan2(vel.y, maxf(vf, 5.0)); var slow_ := 1.0 - smoothstep(5.0, 17.0, vf); var want := lerpf(clampf(climb * .80, -1.25, .75) + .05, .72 + clampf(climb * .2, -.2, .2) + .38 * hangs, slow_) - clampf(acc.dot(f) * .018, -.25, .25); want = lerpf(want, clampf(climb, -1.35, .9), tuck); want = lerpf(want, 1.12, flare); want = lerpf(want, -.35 + sin(t * 2.3) * .2, limp)
	pitch = spring("pitch", want * fly, .55 if tuck_to < .5 else .9, .78) + .075 * sin(TAU * (cyc + .06)) * amp * fly * effort; bank = spring("bank", clampf(-atan(turnv * maxf(vf, 7.0) / 9.0), -1.1, 1.1) * fly + limp * sin(t * 2.9) * .7, .60, .74)
	var bob := spring("bob", drive(cyc - .05) * amp * fly * effort * 1.55 - .25 * amp * fly, .85, .50); heave = S2["bob"][1] # the stroke lifts him, and he sinks between
	basis = Basis(Vector3.UP, face) * Basis(Vector3.RIGHT, -pitch) * Basis(Vector3.BACK, bank); var com := Vector3(0, .40 * size, .08 * size); model.position = basis.inverse() * (Basis(Vector3.UP, face) * com + Vector3(0, bob, 0)) - com
	hangs = lerpf(hangs, hangs_(slow_), E(dt, 3.2)); tent = clampf(spring("tent", 1.0 if fly < .3 and fold_to > .5 and lie_to < .1 and Vector2(vel.x, vel.z).length() > 1.0 else 0.0, .55, .8), 0.0, 1.05); throw_ = lerpf(throw_, throw_to, E(dt, 6.5)); var gal := cos(TAU * gait) * run_; var ris := sin(TAU * (gait - .16)) * run_
	# the trunk
	var bend := spring("bend", clampf(turnv * .20, -.24, .24) * fly, 1.1, .62, .2); var arch_ := spring("arch", clampf(float(S2["pitch"][1]) * .16, -.22, .22) * fly, 1.2, .65)
	var mv := clampf(vel.length() / 3.0 + absf(turnv), 0.0, 1.0) * (1.0 - fly); var P := gait * TAU; var lift := 0.0; var roll := 0.0
	for l in LEGS: if feet[l].k >= 0.0: roll += (1.0 if l[1] == "L" else -1.0) * .035 * sin(PI * feet[l].k) * (1.0 if l[0] == "H" else .6)
	roll = spring("roll", roll * (1.0 - fly), 1.1, .6); lift = -drop * .235 - crouch * .135 - lie * .245 - mv * .012 + breath * .0035
	sk.set_bone_pose_position(B.hip, j("hip") + Vector3(-roll * .25, lift + .022 * cos(TAU * (gait - .93)) * run_, 0)); sk.set_bone_pose_rotation(B.hip, Quaternion.from_euler(Vector3(-rear * .62 + crouch * .06 - ris * .10 + gal * .10, sin(P) * .085 * mv - turnv * .10 * (1.0 - fly) - bend * .55, roll + lie * .30))); sk.set_bone_pose_rotation(B.spine, Quaternion.from_euler(Vector3(-rear * .20 - breath * .012 - .05 * drive(cyc - .04) * amp * fly * effort - arch_ + bow * .10 + gal * .15, -sin(P) * .085 * mv + turnv * .09 + bend, -roll * .7 + lie * .12)))
	sk.set_bone_pose_rotation(B.chest, Quaternion.from_euler(Vector3(rear * .10 + breath * .014 + .07 * drive(cyc - .02) * amp * fly * effort - throat * (1.0 - fire) * .10 + fire * .07 - arch_ * .8 + bow * .16 + gal * .12, -sin(P) * .060 * mv + turnv * .09 + bend, -roll * .5 + lie * .10)))
	var up := pitch + rear * .72 + breath * .0; neck(up); wings(); walk(dt); tails(dt)
	var g := skin; g.set_shader_parameter("throat", throat + fire * .9); g.set_shader_parameter("ember", ember + .25 * chew + fire * .8); g.set_shader_parameter("flash", flash); g.set_shader_parameter("healed", healed); g.set_shader_parameter("body_", Vector4(breath * .5 + .5 + throat * (1.0 - fire) * 1.5, maxf(0.0, drive(cyc)) * amp * fly * effort, shock, fire)); maw.set_shader_parameter("healed", healed); maw.set_shader_parameter("fire", clampf(throat * .8 + jaw * .62 * ember + fire * 1.4, 0.0, 2.2))

class_name Serpent extends Node3D
## How the Moralith moves: a sea dragon without wings, a snake with four legs. What he is about is in moralith.gd; here is only his body.
## - The head draws a path through the water, and every part of him passes where the head has been (path). Over that runs the slither: waves that start behind the head, grow toward the tail and slide slowly backward in the water,
##   as in sea snakes and eels: about one and a half waves on his length, the head almost still, the beat slower the larger the animal.
## - To speak he rears: so much of him (rise, in metres) leaves the water at the front end of the path and stands; the rest is drawn after along the path.
## - When he swims the legs lie back along the flanks; slow or upright he paddles with them. Water lifts him, the swell carries him.
const SIZE := 17.0; const LEGS := ["FL", "FR", "HL", "HR"]
var J := {}; var B := {}; var sk: Skeleton3D; var mi: MeshInstance3D; var model: Node3D; var size := SIZE; var M := 0; var step := 1.4; var long_ := 86.0; var mats: Array[ShaderMaterial] = []; var t := randf() * 30.0; var S2 := {}; var dt_ := .016
# the path: places every SP_ metres, oldest first; end is how far along it the front end is
const SP_ := .5; var path := PackedVector3Array(); var end := 0.0; var goal := 0.0
var pts := PackedVector3Array(); var fwd := PackedVector3Array(); var left := PackedVector3Array(); var old := PackedVector3Array(); var swing := PackedFloat32Array(); var lean := PackedFloat32Array(); var lv := PackedFloat32Array(); var roll_ := PackedFloat32Array()
# what he is asked for
var speed_to := 0.0; var speed := 0.0; var turn := 0.0; var sunk_to := 0.0; var sunk := 0.0 # sunk: 1 all of him lies deep under the sea; coming up his front comes first
var rise_to := 0.0; var rise := 0.0; var rise_k := 1.0; var wave_to := 1.0; var wave := 1.0; var look_to := Vector2.ZERO; var reach_to := 0.0; var jaw_to := 0.0; var jaw := 0.0; var sail_to := .6; var sail := .6; var eyes := 1.0; var lid := 0.0; var ember := .8; var deep_light := 0.0; var flash := 0.0; var wet_ := 0.0
var still_from := -1.0; var still_to := -1.0; var roll_at := 0.0; var rest_k := 0.0; var sf0 := 0.0; var sf1 := 0.0 # a length of him that lies still, turned on its side (Asa stands there)
var beat := 0.0; var head_dir := 0.0; var paddle := 0.0; var breath := 0.0; var heading := Vector3.BACK; var vel := 0.0; var calm := 1.0; var deep_ := 0.0
func _ready() -> void:
	J = JSON.parse_string(FileAccess.get_file_as_string("res://things/serpent.json")); model = (load("res://things/serpent.glb") as PackedScene).instantiate(); add_child(model); sk = model.find_children("*", "Skeleton3D", true, false)[0]; mi = model.find_children("*", "MeshInstance3D", true, false)[0]; model.scale = Vector3.ONE * size; mi.extra_cull_margin = .2
	for i in sk.get_bone_count(): B[sk.get_bone_name(i)] = i
	M = int(J.bones); step = float(J.step) * size; long_ = float(J.long) * size
	for i in 3: var m := Kit.sm("serpent"); var k: String = "frh"[i]; m.set_shader_parameter("tex", load("res://tex/serpent_%sc.webp" % k)); m.set_shader_parameter("nrm", load("res://tex/serpent_%sn.webp" % k)); m.set_shader_parameter("grain", load("res://tex/noise.png")); m.set_shader_parameter("head", float(i == 2)); m.set_shader_parameter("texel", float(J.texel[i])); m.set_shader_parameter("long_", float(J.long)); mi.set_surface_override_material(i, m); mats.append(m)
	for a in [pts, fwd, left, old]: a.resize(M)
	for a in [swing, lean, lv, roll_]: a.resize(M)
	top_level = true; physics_interpolation_mode = Node.PHYSICS_INTERPOLATION_MODE_OFF
func j(n: String) -> Vector3: return Vector3(J[n][0], J[n][1], J[n][2])
static func E(dt: float, k: float) -> float: return 1.0 - exp(-dt * k)
func at(n: String, o := Vector3.ZERO) -> Vector3: return sk.global_transform * (sk.get_bone_global_pose(B[n]) * o)
func muzzle() -> Vector3: return at("head", (j("nose") - j("head")).lerp(j("maw") - j("head"), smoothstep(.15, .5, jaw)))
func ahead() -> Vector3: return (sk.get_bone_global_pose(B.head).basis * Vector3(0, 0, 1)).normalized()
func head_at() -> Vector3: return at("head", Vector3(0, .01, .05))
## a thing with weight on a spring: f how quick, z how soon it is still, r how it begins (below 0 it first draws back)
func spring(k: String, x: float, f: float, z := .6, r := 0.0) -> float:
	var s: Array = S2.get(k, [x, 0.0, x]); var dt := dt_; var k1 := z / (PI * f); var k2 := 1.0 / ((TAU * f) * (TAU * f)); var k3 := r * z / (TAU * f); var xd: float = (x - s[2]) / maxf(dt, .0001); s[2] = x; k2 = maxf(k2, maxf(dt * dt * .5 + dt * k1 * .5, dt * k1)); s[0] += s[1] * dt; s[1] += dt * (x + k3 * xd - s[0] - k1 * s[1]) / k2; S2[k] = s; return s[0]
# ---------------------------------------------------------------- the path
## lays a way through the sea (world places, rounded off): he lies with his front end at `from` metres of it and swims to its end. What comes before its beginning he came straight
func lay_out(line: PackedVector3Array, from := -1.0) -> void:
	var w := even(soft(even(rounded(line)), 0)); var need := int((long_ + 50.0) / SP_); var back := (w[0] - w[2]).normalized() * SP_; var pre := PackedVector3Array()
	for i in range(need, 0, -1): pre.append(w[0] + back * i)
	pre.append_array(w); path = pre; goal = (path.size() - 1) * SP_; end = goal if from < 0.0 else minf(need * SP_ + from, goal); old.fill(Vector3.INF); S2.clear(); bends(0)
## and on from where it ends
func way_on(line: PackedVector3Array) -> void:
	var l := PackedVector3Array([path[path.size() - 1 - int(6.0 / SP_)], path[path.size() - 1]]); l.append_array(line); var w := even(rounded(l)); var i0 := 0; var tip := path[path.size() - 1]
	for i in w.size(): if w[i].distance_to(tip) < w[i0].distance_to(tip): i0 = i
	var n0 := path.size(); for i in range(i0 + 1, w.size()): path.append(w[i])
	path = soft(path, maxi(0, n0 - 1)); bends(maxi(0, n0 - 40))
	goal = (path.size() - 1) * SP_
## no corner sharper than so large an animal can turn: each place drawn to the middle of its neighbours, three times over. What lies before `from` stays as it is
static func soft(l: PackedVector3Array, from: int) -> PackedVector3Array:
	var o := l.duplicate(); var n := l.size()
	for k in 3:
		var a := o.duplicate()
		for i in range(maxi(from, 1), n - 1):
			var w := mini(mini(10, i - from), n - 1 - i); if w < 1: continue
			var m := Vector3.ZERO; for j in range(-w, w + 1): m += a[i + j]
			o[i] = m / (2.0 * w + 1.0)
	return o
var curl := PackedFloat32Array() # how tight the way turns, looked at some metres to both sides: 1 / radius
func tight(l: float) -> float: var f := clampf(l / SP_, 0.0, curl.size() - 1.001); var i := int(f); return lerpf(curl[i], curl[i + 1], f - i)
func bends(from: int) -> void:
	var n := path.size(); curl.resize(n); var c := PackedFloat32Array(); c.resize(n)
	for i in range(from, n): var a := path[clampi(i - 8, 0, n - 1)]; var b := path[i]; var d := path[clampi(i + 8, 0, n - 1)]; var u := Vector2(b.x - a.x, b.z - a.z); var v := Vector2(d.x - b.x, d.z - b.z); c[i] = absf(u.angle_to(v)) / (8.0 * SP_) if u.length() > .5 and v.length() > .5 else 0.0
	for i in range(from, n):
		var m := 0.0; var w := 0.0; for j in range(-16, 17): var q := clampi(i + j, from, n - 1); m += c[q]; w += 1.0
		curl[i] = m / w
static func rounded(l: PackedVector3Array) -> PackedVector3Array: # a soft line through all of them
	if l.size() < 3: return l
	var o := PackedVector3Array()
	for i in l.size() - 1:
		var a := l[maxi(i - 1, 0)]; var b := l[i]; var c := l[i + 1]; var d := l[mini(i + 2, l.size() - 1)]; var n := maxi(2, int(b.distance_to(c) / .8))
		var e := b.distance_to(c); var ta := (c - a) / maxf(a.distance_to(b) + e, .01) * e; var tb := (d - b) / maxf(c.distance_to(d) + e, .01) * e # the direction at each place is that of its two neighbours, as long as the piece itself: no little loops
		for k in n: var x := k / float(n); var x2 := x * x; var x3 := x2 * x; o.append(b * (2 * x3 - 3 * x2 + 1) + ta * (x3 - 2 * x2 + x) + c * (3 * x2 - 2 * x3) + tb * (x3 - x2))
	o.append(l[l.size() - 1]); return o
static func even(l: PackedVector3Array) -> PackedVector3Array: # in steps of the same length
	var o := PackedVector3Array([l[0]]); var left_ := 0.0
	for i in range(1, l.size()):
		var a := l[i - 1]; var b := l[i]; var d := a.distance_to(b); var q := SP_ - left_
		while q <= d: o.append(a.lerp(b, q / d)); q += SP_
		left_ = d - (q - SP_)
	return o
func on_path(l: float) -> Vector3: var f := clampf(l / SP_, 0.0, path.size() - 1.001); var i := int(f); return path[i].lerp(path[i + 1], f - i)
func front() -> Vector3: return on_path(end)
func left_to_go() -> float: return goal - end
## the metres of him from his head back to the place on the way nearest to p
func where(p: Vector3) -> float:
	var b := 1e9; var at_ := 0.0; for i in range(maxi(0, int((end - long_) / SP_)), int(end / SP_)): var d := Vector2(path[i].x - p.x, path[i].z - p.z).length(); if d < b: b = d; at_ = i * SP_
	return end - at_ + rise
func go(dt: float) -> void: # the front end swims on
	end = minf(end + speed * dt, goal); var d := on_path(end) - on_path(end - 2.5); var h := atan2(d.x, d.z); if Vector2(d.x, d.z).length() > .4: turn = lerpf(turn, clampf(angle_difference(head_dir, h) / dt, -.8, .8), E(dt, 3.0)); head_dir = h
func swell(p: Vector3) -> float: return Game.sea.height(p.x, p.z, Game.sky.storm) if Game.sea else 0.0
# ---------------------------------------------------------------- all of him, once a step
## so heavy a neck does not spring up: it starts slowly, is quickest in the middle and comes to rest slowly, and a last sway follows
var r_from := 0.0; var r_goal := 0.0; var r_k := 1.0; var r_sec := 6.4
func risen_(dt: float) -> float:
	if rise_to != r_goal: r_from = rise; r_goal = rise_to; r_k = 0.0; r_sec = 6.4 if rise_to > rise else 4.2
	r_k = minf(1.0, r_k + dt / r_sec); var k := r_k; k = k * k * k * (k * (k * 6.0 - 15.0) + 10.0); return maxf(0.0, lerpf(r_from, r_goal, k))
func pose(dt: float) -> void:
	dt = clampf(dt, .0005, .05); dt_ = dt; t += dt; speed = move_toward(speed, minf(speed_to, sqrt(maxf(0.0, left_to_go()) * 2.0 * 2.6)), dt * 7.0); sunk = move_toward(sunk, sunk_to, dt / 3.6); wave = lerpf(wave, wave_to, E(dt, .9)); sail = spring("sail", sail_to, .55, .55); jaw = lerpf(jaw, jaw_to, E(dt, 11.0)); flash = maxf(0.0, flash - dt * 3.0); go(dt)
	var r0 := rise; rise = risen_(dt); vel = (rise - r0) / dt; breath = sin(t * TAU * .11)
	rest_k = move_toward(rest_k, 1.0 if still_to > 0.0 else 0.0, dt / 2.4) if old[0] != Vector3.INF else float(still_to > 0.0); if still_to > 0.0: sf0 = still_from; sf1 = still_to
	# the beat of the slither: so quick that the waves slide backward a little faster than he advances; never quite still
	var lam := long_ * .44; var hz := maxf(.040, speed / (.78 * lam)); beat += TAU * hz * dt; var swim := smoothstep(1.0, 6.0, speed); var amp := lerpf(3.6, 7.4, swim) * wave * (1.0 + .08 * sin(t * .57)); var tip := on_path(end)
	heading = Vector3(sin(head_dir), 0, cos(head_dir)); stand(dt, tip, swim)
	var NR := clampi(int(ceil(rise / step)), 0, M - 2); var ML := M + 22; var L := PackedVector3Array(); L.resize(ML); var SW := PackedFloat32Array(); SW.resize(ML); var lastl := Vector3(heading.z, 0, -heading.x)
	# what lies in the water: on the path, with the waves across it
	for i in ML: # places at fixed distances behind the front end: however he rises or sinks, none of them leaps
		var d := i * step; var bi := minf((d + rise) / step, M - 1.0); var l := end - d; var p := on_path(l); var q := on_path(l - 2.5) - on_path(l); var h := Vector2(q.x, q.z); var n := Vector3(-h.y, 0, h.x) / h.length() if h.length() > .05 else lastl; if n.dot(lastl) < 0.0: n = -n
		lastl = n; var u := bi / float(M - 1); var room := 1.0 / (1.0 + pow(tight(l) * 15.0, 2.0)); var env := (.10 * swim + .78 * u + .12 * u * u) * smoothstep(0.0, lerpf(16.0, 3.0, swim), d + 2.0 * swim); var ph := beat - TAU * d / (lam * (.84 + .30 * u)); var free := 1.0
		if rest_k > .001: var s := d + rise; free = 1.0 - smoothstep(0.0, 1.0, rest_k) * smoothstep(sf0 - 14.0, sf0 - 2.0, s) * (1.0 - smoothstep(sf1 + 2.0, sf1 + 14.0, s))
		var sw := amp * env * free * room * (sin(ph) + .12 * u * sin(1.9 * ph + 1.0)); p += n * sw; SW[i] = sw
		p.y -= 11.0 * smoothstep(.0, .62, sunk * 1.38 - .38 * (1.0 - u)) if sunk > .001 else 0.0; var sf := smoothstep(-7.0, -1.2, p.y); var g: Array = girth(bi); p.y += sf * (swell(p) * .8 * free * (1.0 - .72 * smoothstep(4.0, 15.0, rise) * smoothstep(26.0, 6.0, d)) + .12 * float(g[1]) * size + .55 * sin(.5 * beat - TAU * 1.1 * u + 1.2) * (1.0 - .5 * swim) * free * smoothstep(4.0, 16.0, d)); L[i] = p
	# and what stands: one curve with that, from the front end of the path upward
	tip.y = L[0].y; L[0] = tip; var C := PackedVector3Array(); column(C, tip, (L[0] - L[1]).normalized())
	# he is laid along this one curve as along a rail, joint by joint the same length: so he can never fold, whatever the curve does
	var P := PackedVector3Array(); P.resize(M); var cur := 0; var gone_ := 0.0; var e0 := L[0].distance_to(L[1])
	for i in M:
		var q := rise - i * step
		if q > 0.0: var f := q / CH; var k := mini(int(f), C.size() - 2); P[i] = C[k].lerp(C[k + 1], f - k); swing[i] = 0.0; continue
		while -q > gone_ + e0 and cur < ML - 2: gone_ += e0; cur += 1; e0 = L[cur].distance_to(L[cur + 1])
		var x := (-q - gone_) / maxf(e0, .01); P[i] = L[cur].lerp(L[cur + 1], x); swing[i] = lerpf(SW[cur], SW[cur + 1], minf(x, 1.0))
	for i in M: pts[i] = P[i] if old[i] == Vector3.INF else P[i]
	frames(dt, NR); lay(); head_(dt); for l in LEGS: leg(l, dt, swim)
	tell(dt); for i in M: old[i] = pts[i]
func girth(i: float) -> Array: var f := clampf(i / float(M - 1) * 39.0, 0.0, 38.99); var a: Array = J.girth[int(f)]; var b: Array = J.girth[int(f) + 1]; var k := f - int(f); return [lerpf(a[1], b[1], k), lerpf(a[2], b[2], k), lerpf(a[3], b[3], k)]
# ---------------------------------------------------------------- what stands out of the water
var face := Vector3.ZERO; var fd := 0.0; var yaw := 0.0; var bow := 0.0; var reach := 0.0; var PT := PackedFloat32Array()
## he may come from any side: standing he turns on his own length until he faces where he shall, and his look goes on from there
func toward(q: float) -> Vector3: var k := q / maxf(rise, 1.0); return heading.rotated(Vector3.UP, fd * smoothstep(.0, .72, k) + yaw * .62 * smoothstep(.30, 1.0, k))
func stand(dt: float, _tip: Vector3, _swim: float) -> void:
	fd = spring("fd", (angle_difference(head_dir, atan2(face.x, face.z)) if face != Vector3.ZERO else 0.0) * smoothstep(2.0, 12.0, rise), .5, .9)
	yaw = spring("yaw", look_to.x, .34, .72); bow = spring("bow", look_to.y, .42, .68); reach = spring("reach", reach_to, .38, .66, -.25)
## the way he stands: q metres above the front end of the path. Nearly all the bending is low down, as in a tree snake that stands up; then a soft S, and the last piece bows forward so that he looks ahead
func slope(q: float) -> float: var full := smoothstep(1.0, 11.0, rise); var top := rise - q; return full * (1.66 * smoothstep(-2.0, lerpf(12.0, 8.0, smoothstep(4.0, 14.0, rise)), q) - (.12 + .24 * reach) * sin(clampf(q / maxf(rise, 1.0), 0, 1) * PI * 1.15) - (1.02 + bow * .35) * smoothstep(7.5, .0, top) * smoothstep(4.0, 17.0, rise)) + sin(t * .44 - q * .10) * .035 * full
const CH := .5
func column(C: PackedVector3Array, base: Vector3, tang: Vector3) -> void: # every CH metres from the front end up to his head; tang: as he lies in the water, and only then up
	var p := base; C.append(p); var n := int(rise / CH) + 2; var k0 := smoothstep(0.0, 6.0, rise)
	for i in n:
		var qm := (i + .5) * CH; var h := toward(qm); var a := slope(qm); var s := Vector3(h.z, 0, -h.x); var side := sin(t * .57 - qm * .12) * .045 * smoothstep(0.0, 8.0, qm)
		p += tang.slerp((h * cos(a) + Vector3.UP * sin(a) + s * side).normalized(), k0 * smoothstep(-.5, 5.5, qm)).normalized() * CH; C.append(p)
## which way every joint looks: toward the head, its left side level (or turned, where he rolls)
func frames(dt: float, NR: int) -> void:
	var h0 := toward(rise); var ll := Vector3(h0.z, 0, -h0.x)
	for i in M:
		var a := pts[maxi(i - 1, 0)]; var b := pts[mini(i + 1, M - 1)]; var f := (a - b).normalized(); var h := Vector3(f.x, 0, f.z); var q := rise - i * step
		if i < NR + 1: h = toward(q)
		var l := Vector3(h.z, 0, -h.x); l = l.normalized() if l.length() > .05 else ll; ll = l; l = (l - f * l.dot(f)).normalized(); fwd[i] = f
		# he leans into his bends, and where he is asked to he lies on his side
		var bend := 0.0; if i > NR + 1 and i < M - 2: var c := (pts[i - 2] - pts[i]).normalized().cross((pts[i] - pts[i + 2]).normalized()).y; bend = clampf(c * .9, -.5, .5)
		var s := i * step; var on := 0.0; if rest_k > .001: on = smoothstep(0.0, 1.0, rest_k) * smoothstep(sf0 - 13.0, sf0, s) * (1.0 - smoothstep(sf1, sf1 + 13.0, s))
		roll_[i] = lerpf(roll_[i], bend * (1.0 - on) + roll_at * on, E(dt, 2.5) if old[i] != Vector3.INF else 1.0); left[i] = l.rotated(f, roll_[i])
		# the fins drag behind his sweep
		var v := 0.0 if old[i] == Vector3.INF else (pts[i] - old[i]).dot(left[i]) / dt; var want := clampf(-v * .20, -.9, .9) * (1.0 if i > NR else .5); lv[i] += ((want - lean[i]) * 14.0 - lv[i] * 3.4) * dt; lean[i] = clampf(lean[i] + lv[i] * dt, -1.1, 1.1)
func lay() -> void:
	global_transform = Transform3D(Basis(), pts[0]); model.position = Vector3.ZERO
	for i in M: var up := fwd[i].cross(left[i]); var b := "sp%02d" % i; var id: int = B[b]; sk.set_bone_pose_position(id, (pts[i] - pts[0]) / size); sk.set_bone_pose_rotation(id, Quaternion(Basis(left[i], up, fwd[i]).orthonormalized()))
func head_(dt: float) -> void:
	var g := Transform3D(Basis(sk.get_bone_pose_rotation(B.sp00)), sk.get_bone_pose_position(B.sp00)); var up_ := smoothstep(3.0, 12.0, rise); var pit := asin(clampf(fwd[0].y, -1, 1)); var want := -bow * .9 - .02 * sin(t * .8) ; var turn_ := lerpf(0.0, want - pit, maxf(up_, .6)) # he carries the head level, whatever the neck does
	var q := Quaternion(Vector3.UP, yaw * .38 + sin(t * .31) * .03) * Quaternion(Vector3.RIGHT, -turn_) * Quaternion(Vector3.BACK, sin(t * .23) * .03 - turn * .2); var pq := spring("hp", 0.0, 1.0); pq = pq
	sk.set_bone_pose_position(B.head, g * j("head")); sk.set_bone_pose_rotation(B.head, g.basis.get_rotation_quaternion() * q); sk.set_bone_pose_rotation(B.jaw, Quaternion(Vector3.RIGHT, lerpf(J.bite[0], J.bite[1], jaw)))
	var hb := Basis(sk.get_bone_pose_rotation(B.head)); var down := hb.inverse() * Vector3.DOWN; var hv := Vector3.ZERO if old[0] == Vector3.INF else (pts[0] - old[0]) / dt # the strands at his chin hang down, and trail
	var dl := (down + (hb.inverse() * (-hv * .09 - Vector3(sin(t * 1.3), 0, cos(t * 1.1)) * .07))).normalized(); var jb := Basis(sk.get_bone_pose_rotation(B.jaw))
	for n in ["sL", "sR", "sC"]:
		var d := (jb.inverse() * dl) if n == "sC" else dl; var ax := spring("ax" + n, clampf(atan2(-d.z, -d.y), -1.3, 1.3), .9, .28); var az := spring("az" + n, clampf(atan2(d.x, -d.y), -1.0, 1.0), .8, .26); var e := Quaternion(Vector3.RIGHT, ax * .62) * Quaternion(Vector3.BACK, az * .62); sk.set_bone_pose_rotation(B[n + "a"], e); sk.set_bone_pose_rotation(B[n + "b"], e)
## the legs: back along the flank when he swims, paddling when he is slow, spread and sculling when he stands. 0 hangs straight down from him, 1.57 lies back
func leg(l: String, dt: float, swim: float) -> void:
	var fore := l[0] == "F"; var g := 1.0 if l[1] == "L" else -1.0; var gi := int(str(J.girdle[0 if fore else 1]).substr(2)); var s := gi * step; var out := clampf((rise - s) / 6.0, 0.0, 1.0); paddle += dt * TAU * .15 * .25; var ph := paddle * (1.0 if fore else .92) + (0.0 if l in ["FL", "HR"] else PI) + (0.0 if fore else 1.6); var c := sin(ph); var pw := maxf(0.0, cos(ph))
	var pit := asin(clampf(fwd[gi].y, -1, 1)); var A := Vector3(1.35 + c * .05, .30 + .05 * sin(ph * .7), .10); var P := Vector3(.35 + c * .42, .30 + pw * .25, .34 + .12 * pw); var H := Vector3(pit * .80 - .10 + c * .10, .55 + .12 * sin(ph + .8), .30 + .05 * c) if fore else P # fold, paddle, stand: swing back, bend of the next joint, out to the side
	var w := A.lerp(P, (1.0 - swim) * (1.0 - .35 * absf(turn))); if fore: w = w.lerp(H, out)
	var steer := clampf(turn * g, 0.0, 1.0) * swim; w = w.lerp(Vector3(.75, .2, .75), steer * .7)
	var x := spring("la" + l, w.x, .55, .6); var y := spring("lb" + l, w.y, .7, .5); var z := spring("lc" + l, w.z, .6, .6); var open := clampf(pw * (1.0 - swim) + out * .5 + steer, 0.0, 1.0)
	sk.set_bone_pose_rotation(B[l + "a"], Quaternion(Vector3.BACK, z * g) * Quaternion(Vector3.RIGHT, x)); sk.set_bone_pose_rotation(B[l + "b"], Quaternion(Vector3.RIGHT, (-y * 1.1 if fore else y * .6) * (1.0 - .6 * swim))); sk.set_bone_pose_rotation(B[l + "c"], Quaternion(Vector3.RIGHT, lerpf(.45, -.15, open))); sk.set_bone_pose_rotation(B[l + "t"], Quaternion(Vector3.RIGHT, lerpf(.5, -.2, open)))
func tell(_dt: float) -> void:
	var arr := []; for k in 18: var i := clampi(int(k / 17.0 * (M - 1)), 0, M - 1); arr.append(Vector4(left[i].x, left[i].y, left[i].z, lean[i] + (1.0 - sail) * .9))
	var body := Vector4(breath, clampf(speed / 14.0, 0.0, 1.0) + .25, t * 1.6 + beat * .8, wet_); var hq := sk.get_bone_global_pose(B.head); var e := j("eye") - j("head")
	for m in mats: m.set_shader_parameter("side_", arr); m.set_shader_parameter("body_", body); m.set_shader_parameter("ember", ember); m.set_shader_parameter("flash", flash); m.set_shader_parameter("sea_y", swell(on_path(end)))
	var h: ShaderMaterial = mats[2]; h.set_shader_parameter("eye_l", hq * e); h.set_shader_parameter("eye_r", hq * Vector3(-e.x, e.y, e.z)); h.set_shader_parameter("eyes", eyes); h.set_shader_parameter("lid", lid); h.set_shader_parameter("glow_", deep_light)
## how far before the front end of the way the head stands when he has risen so high, and how high it is (x, y)
func stands(high: float) -> Vector2:
	var k := rise; rise = high; var p := Vector2.ZERO; var q := .5
	while q < high: p += Vector2(cos(slope(q)), sin(slope(q))) * 1.0; q += 1.0
	rise = k; return p

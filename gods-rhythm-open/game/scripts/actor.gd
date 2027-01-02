class_name Actor extends Poser
## What a villager can do in a film besides his few clips: start and look up at the sky with his arms before his face, go down a ladder rung by rung, hang in a claw and fight it, sink to his knees.
var kn := 0.0; var kn_to := 0.0; var rung := 0.0; var rung_to := 0.0; var rungp := 0.0; var held := 0.0; var held_to := 0.0; var yank := Vector3.ZERO
static func of(f: Folk) -> Actor:
	if f.body.poser is Actor: return f.body.poser
	var a := Actor.new(f.body); f.body.sk.add_child(a); f.body.poser = a; return a
func _process_modification_with_delta(dt: float) -> void:
	if ix.is_empty() or not body: return
	clock += dt; kn = move_toward(kn, kn_to, dt * .75); scare = move_toward(scare, scare_to, dt * (4.5 if scare_to > scare else 1.6)); rung = move_toward(rung, rung_to, dt * 5.0); held = move_toward(held, held_to, dt * 7.0); moved = kn + scare + rung + held > .001; if not moved: return
	var sk := get_skeleton(); var k := sk.global_transform.affine_inverse() * body.model.global_transform
	if rung > .001: climb_down(sk, k, smoothstep(0.0, 1.0, rung))
	if scare > .001: cower(sk, k, smoothstep(0.0, 1.0, scare))
	if held > .001: gripped(sk, k, smoothstep(0.0, 1.0, held))
	if kn > .001: bow(sk, k, smoothstep(0.0, 1.0, kn))
	for i in sk.get_bone_count(): kept[i] = sk.get_bone_global_pose(i)
## hand under hand, foot under foot, his face to the rungs
func climb_down(sk: Skeleton3D, k: Transform3D, w: float) -> void:
	var u := (k.basis * Vector3.UP).normalized(); var f := (k.basis * Vector3(0, 0, 1)).normalized(); var r := (k.basis * Vector3.RIGHT).normalized(); square(sk, w)
	for s in [["Right", -1.0, 0.0], ["Left", 1.0, PI]]:
		var a := sin(rungp + s[2]); var out := maxf(0.0, cos(rungp + s[2])) * .10; limb(sk, ix[s[0] + "UpLeg"], ix[s[0] + "Leg"], ix[s[0] + "Foot"], k * Vector3(.11 * s[1], .28 + .17 * a, .20 - out), (f + r * .55 * s[1]).normalized()); lay(sk, s[0] + "Foot", (f - u * .25).normalized(), w)
		reach(s[0], k * Vector3(.17 * s[1], 1.34 - .16 * a, .30 - out), (r * s[1] * .7 - u * .8 - f * .2).normalized(), w, (r * s[1]).normalized()); lay(sk, s[0] + "Hand", (u + f * .2).normalized(), w)
	lean(sk, "neck", .10 * w); lean(sk, "Head", (-.22 + .30 * sin(clock * 1.7 + own)) * w) # now up at it, now down for the next rung
## round his middle lie the claws. He hangs over them, pushes against them with both hands, and his legs kick in the wind
func gripped(sk: Skeleton3D, k: Transform3D, w: float) -> void:
	var u := (k.basis * Vector3.UP).normalized(); var f := (k.basis * Vector3(0, 0, 1)).normalized(); var r := (k.basis * Vector3.RIGHT).normalized(); square(sk, w); var v := .5 + .5 * sin(clock * 1.3 + own); var gust := sin(clock * 9.0) * .05
	for n in ["Spine02", "Spine01", "Spine"]: lean(sk, n, (.13 + .10 * sin(clock * 3.1)) * w)
	lean(sk, "neck", -.30 * w); lean(sk, "Head", (-.34 + .16 * sin(clock * 2.3)) * w)
	for s in [["Right", -1.0], ["Left", 1.0]]:
		var o: float = s[1]; var ph := clock * (5.2 + 2.2 * v) + o * 1.5; var a := sin(ph); var b := maxf(0.0, sin(ph - 1.1)); lay(sk, s[0] + "UpLeg", (-u + f * (.16 + .44 * a) + r * (.12 + gust) * o).normalized(), w); lay(sk, s[0] + "Leg", (-u - f * (.18 + .95 * b) + r * .05 * o).normalized(), w); lay(sk, s[0] + "Foot", (-u * .9 - f * .2).normalized(), w)
		var beat_ := maxf(0.0, sin(clock * 6.3 + o * 1.4)) * v; reach(s[0], k * Vector3(.20 * o, .98 + .20 * beat_, .30 + .10 * beat_), (r * o - u * .1 + f * .1).normalized(), w, (r * o + f * .5).normalized()); lay(sk, s[0] + "Hand", (f * .7 - u * .5 - r * .2 * o).normalized(), w) # he beats on it with his fists

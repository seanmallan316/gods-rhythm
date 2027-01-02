class_name Poser extends SkeletonModifier3D
## Moves his arms after the clip has spoken: up to the band when something comes out of it, and to the Helix when he plays.
var body: Body; var band: Band; var play: HelixPlay; var ix := {}; var look := 0.0; var lookx := 0.0; var pet := 0.0; var pet_to := 0.0; var pet_at := Vector3.ZERO; var clock := 0.0; var sky := 0.0; var tuck := 0.0; var arrow := 0.0; var swan := 0.0; var up := 0.0; var up_to := 0.0; var wing := 0.0; var wing_to := 0.0; var dive := 0.0; var tilt := 0.0; var fold := 0.0; var dv := 0.0; var kept := {}; var moved := false; var kneel := 0.0; var kneel_to := 0.0; var cling := 0.0; var clingp := []; var slip := 0.0; var flail := 0.0; var fist := 0.0
## falling free, as one who has jumped out of an aeroplane: belly to the wind, hips pushed forward, knees bent, arms wide and bent, head up. fall: how much; track: stick forward, arms swept back and legs straight, he shoots ahead;
## ready: the ground is near, the feet come down; flop: he has been hit and has no hold yet; trail: only the legs, while his arms fight
var fall := 0.0; var fall_to := 0.0; var track := 0.0; var ready_ := 0.0; var flop := 0.0; var trail := 0.0; var trail_to := 0.0; var gale_ := 0.0; var bankf := 0.0
var great: Special
func _init(b: Body) -> void: body = b
func _ready() -> void:
	var sk := get_skeleton()
	for n in ["Hips", "Head", "neck", "Spine", "LeftArm", "LeftForeArm", "LeftHand", "RightArm", "RightForeArm", "RightHand", "Spine01", "Spine02", "LeftUpLeg", "LeftLeg", "LeftFoot", "RightUpLeg", "RightLeg", "RightFoot"]: ix[n] = sk.find_bone(n)
static func arc(a: Vector3, b: Vector3) -> Quaternion:
	a = a.normalized(); b = b.normalized()
	if a.dot(b) < -.9999: return Quaternion(a.cross(Vector3(.3, .5, .8)).normalized(), PI)
	return Quaternion(a, b)
func aim(sk: Skeleton3D, i: int, d: Vector3) -> void: # turns a bone until its length lies along d
	var g := sk.get_bone_global_pose(i); g.basis = Basis(arc(g.basis.y, d)) * g.basis; sk.set_bone_global_pose(i, g)
## shoulder and elbow so that the wrist comes to lie at p. bend: where the elbow goes. back: where the outside of the wrist looks
func reach(side: String, p: Vector3, bend: Vector3, w: float, back := Vector3.ZERO) -> void:
	var sk := get_skeleton(); var a: int = ix[side + "Arm"]; var f: int = ix[side + "ForeArm"]; var h: int = ix[side + "Hand"]; var A := sk.get_bone_global_pose(a).origin; var F := sk.get_bone_global_pose(f).origin; var H := sk.get_bone_global_pose(h).origin; var l1 := A.distance_to(F); var l2 := F.distance_to(H)
	p = H.lerp(p, w); var d := p - A; var L := clampf(d.length(), absf(l1 - l2) * 1.02 + .001, (l1 + l2) * .995); d = d.normalized(); var old := (F - A) - d * (F - A).dot(d); var pole := (bend - d * bend.dot(d)).normalized(); if old.length() > .0001: pole = old.normalized().slerp(pole, w) if absf(old.normalized().dot(pole)) < .999 else pole
	var c := (l1 * l1 + L * L - l2 * l2) / (2.0 * l1 * L); aim(sk, a, d * c + pole * sqrt(maxf(0.0, 1.0 - c * c))); aim(sk, f, A + d * L - sk.get_bone_global_pose(f).origin)
	if back != Vector3.ZERO:
		var g := sk.get_bone_global_pose(f); var y := g.basis.y.normalized(); var now := (g.basis * Vector3((.8 if side == "Right" else -.8), 0, .55)); now = (now - y * now.dot(y)).normalized(); var to := (back - y * back.dot(y)).normalized(); g.basis = Basis(y, now.signed_angle_to(to, y) * w) * g.basis; sk.set_bone_global_pose(f, g)
## after all the bones have found their place the cape is told where they are: it is sewn to what is seen, not to the clip
func _process_modification_with_delta(dt: float) -> void:
	work(dt); if ix.is_empty() or not body: return
	moved = great and great.w > .001 or wing > .001 or fall > .001 or trail > .001 or kneel > .001 or scare > .001 or cling > .001 or tuck + arrow + swan > .004 or play and play.on > 0.0 or pet > .001 or sky > .001 or up > .001 or flail > .03 or fist > 0.0; if not moved: return # whoever asks where a bone is (the cape, the face) must hear of every one of these
	var sk := get_skeleton(); for i in sk.get_bone_count(): kept[i] = sk.get_bone_global_pose(i)
func work(dt: float) -> void:
	var sk := get_skeleton(); if ix.is_empty() or not body: return
	var k := sk.global_transform.affine_inverse() * body.global_transform; up = move_toward(up, up_to, dt * (5.5 if up_to > up else 3.4)); var u := smoothstep(0.0, 1.0, up)
	if play and play.on > 0.0:
		square(sk, smoothstep(0.0, .25, play.u))
		play.pose(self, sk, k, dt); var gw := smoothstep(.05, .45, play.u); face(sk, Vector3(play.gaze.x, -play.gaze.y, 1.0).normalized(), gw); return
	clock += dt; pet = move_toward(pet, pet_to, dt * 3.4)
	if pet > .001: # his hand goes over its coat
		var w := smoothstep(0.0, 1.0, pet); var q := body.global_transform.affine_inverse() * pet_at; q += Vector3(sin(clock * 4.2) * .07, cos(clock * 4.2) * .025, 0); reach("Right", k * q, k.basis * Vector3(-.7, -.7, 0), w, k.basis * Vector3(-.2, 1.0, .1)); face(sk, (q - Vector3(0, 1.25, 0)).normalized(), w * .7); return
	scare = move_toward(scare, scare_to, dt * (4.5 if scare_to > scare else 1.6)); if scare > .001: cower(sk, k, smoothstep(0.0, 1.0, scare)); return
	kneel = move_toward(kneel, kneel_to, dt * .85); if kneel > .001: bow(sk, k, smoothstep(0.0, 1.0, kneel)); return
	if cling > .001: hang(sk, smoothstep(0.0, 1.0, cling)); return
	if fist > 0.0:
		fist += dt
		if fist > 1.15: fist = 0.0
		else: three_point(sk, k, smoothstep(0.0, .07, fist) * (1.0 - smoothstep(.56, 1.12, fist))); return
	if great and great.w > .001: wing = move_toward(wing, 0.0, dt * 5.0); fall = 0.0; trail = 0.0; stance(sk, great.pose, smoothstep(0.0, 1.0, great.w), 1.0 - smoothstep(.5, 1.8, Vector2(Game.hero.velocity.x, Game.hero.velocity.z).length()) if great.k > 0.0 and Game.hero.st == "ground" else 1.0); return
	wing = move_toward(wing, wing_to, dt * (4.2 if wing_to > wing else 3.0)); fall = move_toward(fall, fall_to, dt * (3.6 if fall_to > fall else 5.0)); trail = move_toward(trail, trail_to, dt * 6.0)
	if wing > .001: soar(sk, smoothstep(0.0, 1.0, wing) if fall < .001 else smoothstep(0.0, 1.0, wing) * (1.0 - smoothstep(0.0, 1.0, fall) * .0), dt)
	if fall > .001 or trail > .001: freefall(sk, smoothstep(0.0, 1.0, fall), smoothstep(0.0, 1.0, maxf(fall, trail)))
	if wing > .001 or fall > .001 or trail > .001: return
	if tuck + arrow + swan > .004: leap(sk); return
	if sky > .001: face(sk, Vector3(.10, .62, .80).normalized(), smoothstep(0.0, 1.0, sky)); return
	if flail > .03: # no hold under his feet: his arms go out and row in the air
		var w2 := smoothstep(.0, .55, flail); for s in [["Right", -1.0], ["Left", 1.0]]: var o: float = s[1]; var a := clock * 9.5 + o * 1.3; reach(s[0], k * Vector3((.52 + .06 * sin(a * 1.3)) * o, 1.28 + .24 * sin(a), .12 * cos(a) + .05), (k.basis * Vector3(.2 * o, -1.0, -.3)).normalized(), w2, (k.basis * Vector3(0, 1, .2)).normalized())
		return
	if u > .001: # the right wrist comes up before his chest, the medal to the sky
		reach("Right", k * Vector3(-.055, 1.02, .285), k.basis * Vector3(-.75, -.62, .10), u, k.basis * Vector3(-.12, .80, .58)); face(sk, Vector3(-.16, -.42, 1.0).normalized(), u * .8)
## his face turns to where he looks, whatever the clip had in mind. w: how much of it
func face(sk: Skeleton3D, to: Vector3, w: float) -> void:
	for q in [["neck", .45], ["Head", 1.0]]: var i: int = ix[q[0]]; var g := sk.get_bone_global_pose(i); var r := Quaternion.IDENTITY.slerp(arc(g.basis.z, to), w * q[1]); g.basis = Basis(r) * g.basis; sk.set_bone_global_pose(i, g)
	var h: int = ix.Head; var g2 := sk.get_bone_global_pose(h); var x := g2.basis.x.normalized(); g2.basis = Basis(g2.basis.z.normalized(), asin(clampf(x.y, -1, 1)) * w * -1.0) * g2.basis; sk.set_bone_global_pose(h, g2)
## whatever the clip does with his hips, his chest looks straight ahead
func square(sk: Skeleton3D, w: float) -> void: var i: int = ix.Hips; var g := sk.get_bone_global_pose(i); var z := g.basis.z; g.basis = Basis(Vector3.UP, -atan2(z.x, z.z) * w) * g.basis; sk.set_bone_global_pose(i, g)
func lean(sk: Skeleton3D, n: String, a: float) -> void: var i: int = ix[n]; var g := sk.get_bone_global_pose(i); g.basis = Basis(Vector3.RIGHT, a) * g.basis; sk.set_bone_global_pose(i, g)
func lay(sk: Skeleton3D, n: String, d: Vector3, w: float) -> void: var i: int = ix[n]; var g := sk.get_bone_global_pose(i); g.basis = Basis(Quaternion.IDENTITY.slerp(arc(g.basis.y, d), w)) * g.basis; sk.set_bone_global_pose(i, g)
var scare := 0.0; var scare_to := 0.0; var own := randf() * 9.0
## he starts, ducks, and stares up; one arm goes up against the sky, the other to his chest
func cower(sk: Skeleton3D, k: Transform3D, w: float) -> void:
	var u := (k.basis * Vector3.UP).normalized(); var f := (k.basis * Vector3(0, 0, 1)).normalized(); var r := (k.basis * Vector3.RIGHT).normalized(); var tr := (sin(clock * 23.0 + own) + sin(clock * 31.0)) * .006
	var hp := sk.get_bone_global_pose(ix.Hips); hp.origin -= (k.basis * Vector3(0, .09, .05)) * w; sk.set_bone_global_pose(ix.Hips, hp)
	for s in [["Right", -1.0], ["Left", 1.0]]: lay(sk, s[0] + "UpLeg", (-u + f * .34 + r * .10 * s[1]).normalized(), w * .8); lay(sk, s[0] + "Leg", (-u - f * .30).normalized(), w * .8); lay(sk, s[0] + "Foot", (f - u * .42).normalized(), w * .6)
	for n in ["Spine02", "Spine01", "Spine"]: lean(sk, n, (-.06 + tr) * w)
	lean(sk, "neck", -.26 * w); lean(sk, "Head", (-.36 + tr * 2.0) * w); var c := sk.get_bone_global_pose(ix.Head).origin
	reach("Right", c + k.basis * Vector3(-.17, .15 + tr, .30), (-r - u * .2).normalized(), w, (f * .5 + u).normalized()); lay(sk, "RightHand", (u * .7 + r * .7 + f * .1).normalized(), w)
	reach("Left", c + k.basis * Vector3(.07, -.30 + tr, .21), (r - u * .6).normalized(), w, (f + r * .3).normalized()); lay(sk, "LeftHand", (u * .8 - r * .5).normalized(), w)
## in the air on his way to the water: rolled up small, or wide as a bird, or straight as an arrow
func leap(sk: Skeleton3D) -> void:
	var k := sk.global_transform.affine_inverse() * body.model.global_transform; var str := clampf(arrow + swan, 0.0, 1.0); square(sk, clampf(tuck + str, 0.0, 1.0))
	if tuck > .004:
		for n in ["Spine02", "Spine01", "Spine"]: lean(sk, n, .30 * tuck)
		lean(sk, "neck", .25 * tuck); lean(sk, "Head", .30 * tuck)
		for s in [["Right", -1.0], ["Left", 1.0]]: lay(sk, s[0] + "UpLeg", Vector3(.16 * s[1], .62, .80), tuck); lay(sk, s[0] + "Leg", Vector3(-.05 * s[1], -.93, -.36), tuck); lay(sk, s[0] + "Foot", Vector3(0, -.45, .90), tuck); reach(s[0], k * Vector3(.105 * s[1], .80, .44), k.basis * Vector3(.95 * s[1], -.25, .1), tuck, k.basis * Vector3(.35 * s[1], .2, 1.0))
	if str > .004:
		for n in ["Spine02", "Spine01", "Spine"]: lean(sk, n, -.09 * swan)
		lean(sk, "Head", -.34 * swan + .10 * arrow)
		for s in [["Right", -1.0], ["Left", 1.0]]:
			lay(sk, s[0] + "UpLeg", Vector3(-.055 * s[1], -1.0, -.02 - .10 * swan), str); lay(sk, s[0] + "Leg", Vector3(-.03 * s[1], -1.0, -.05), str); lay(sk, s[0] + "Foot", Vector3(0, -.97, .22), str)
			var a := Vector3(.40 * s[1], 1.30, -.03); var b := Vector3(.045 * s[1], 1.475, .085); reach(s[0], k * a.lerp(b, arrow / maxf(str, .001)), k.basis * Vector3(.9 * s[1], .3, -.25), str, k.basis * Vector3(.5 * s[1], .3, -.8)); lay(sk, s[0] + "Hand", (k.basis * Vector3(.75 * s[1], .5, 0).lerp(Vector3(-.10 * s[1], 1.0, .05), arrow / maxf(str, .001))).normalized(), str)
## down on both knees, hands folded before his chest, his head bowed; he breathes
var slump := 0.0
func bow(sk: Skeleton3D, k: Transform3D, w: float) -> void:
	square(sk, w); var a: Vector3 = sk.get_bone_global_pose(ix.LeftLeg).origin; var b: Vector3 = sk.get_bone_global_pose(ix.LeftFoot).origin; var th: float = sk.get_bone_global_pose(ix.LeftUpLeg).origin.distance_to(a); var shin := a.distance_to(b); var u := (k.basis * Vector3.UP).normalized(); var f := (k.basis * Vector3(0, 0, 1)).normalized(); var r := (k.basis * Vector3.RIGHT).normalized()
	var hp := sk.get_bone_global_pose(ix.Hips); var down := smoothstep(.12, 1.0, w); hp.origin -= u * (shin * 1.02 + th * .13) * down; hp.origin -= f * th * .16 * down; sk.set_bone_global_pose(ix.Hips, hp); var br := sin(clock * 1.5) * .012 * w
	for n in ["Spine02", "Spine01", "Spine"]: lean(sk, n, (.055 + br) * w)
	lean(sk, "neck", .20 * w * (1.0 - absf(slump))); lean(sk, "Head", (.34 * (1.0 - absf(slump) * .9) + br) * w)
	for s in [["Right", -1.0], ["Left", 1.0]]:
		lay(sk, s[0] + "UpLeg", (-u + f * .52 + r * .10 * s[1]).normalized(), down); lay(sk, s[0] + "Leg", (-f - u * .10 + r * .03 * s[1]).normalized(), down); lay(sk, s[0] + "Foot", (-f - u * .32).normalized(), down)
	var c := sk.get_bone_global_pose(ix.Spine02).origin; var l := sk.get_bone_global_pose(ix.LeftArm).origin.distance_to(sk.get_bone_global_pose(ix.LeftForeArm).origin); var hw := smoothstep(.35, 1.0, w)
	for s in [["Right", -1.0], ["Left", 1.0]]:
		var at_ = f * 1.02 + u * (-.10 + br * 2.0) + r * .10 * s[1]; var hd = u * .93 + f * .30 - r * .10 * s[1] # palm to palm
		if slump > 0.0: at_ = at_.lerp(f * .62 - u * 1.30 + r * .50 * s[1], slump); hd = hd.lerp(f * .8 - u * .6, slump) # or the hands have fallen into his lap
		if slump < 0.0: at_ = at_.lerp(f * .78 + u * (.66 + br * 3.0) + r * .16 * s[1], -slump); hd = hd.lerp(u * .9 - r * .45 * s[1], -slump) # or they are before her mouth
		reach(s[0], c + at_ * l, (r * s[1] * .8 - u * .75).normalized(), hw, (r * s[1]).normalized()); lay(sk, s[0] + "Hand", hd.normalized(), hw)
## down on one knee, his fist in the earth, the other arm flung back; then he lifts his head
func three_point(sk: Skeleton3D, k: Transform3D, w: float) -> void:
	square(sk, w); var a: Vector3 = sk.get_bone_global_pose(ix.LeftLeg).origin; var b: Vector3 = sk.get_bone_global_pose(ix.LeftFoot).origin; var th: float = sk.get_bone_global_pose(ix.LeftUpLeg).origin.distance_to(a); var shin := a.distance_to(b); var u := (k.basis * Vector3.UP).normalized(); var f := (k.basis * Vector3(0, 0, 1)).normalized(); var r := (k.basis * Vector3.RIGHT).normalized()
	var sink := 1.0 + .10 * exp(-fist * 9.0) * sin(fist * 26.0); var hp := sk.get_bone_global_pose(ix.Hips); hp.origin -= u * (shin * .98 + th * .26) * w * sink; hp.origin -= f * th * .22 * w; sk.set_bone_global_pose(ix.Hips, hp); var br := sin(clock * 3.0) * .010; var head := smoothstep(.26, .50, fist)
	lean(sk, "Hips", .30 * w); for n in ["Spine02", "Spine01", "Spine"]: lean(sk, n, (.24 + br) * w)
	lean(sk, "neck", lerpf(.20, -.34, head) * w); lean(sk, "Head", lerpf(.24, -.52, head) * w)
	lay(sk, "RightUpLeg", (-u * .95 + f * .30 - r * .22).normalized(), w); lay(sk, "RightLeg", (-f - u * .16 - r * .05).normalized(), w); lay(sk, "RightFoot", (-u * .80 - f * .60).normalized(), w)
	lay(sk, "LeftUpLeg", (f * .90 + u * .10 + r * .42).normalized(), w); lay(sk, "LeftLeg", (-u - f * .06).normalized(), w); lay(sk, "LeftFoot", (f * .92 - u * .38 + r * .15).normalized(), w)
	reach("Right", k * Vector3(-.15, .07, .46), (r * -.8 - f * .3 + u * .2).normalized(), w, (f * .8 + u * .3).normalized()); lay(sk, "RightHand", (-u + f * .12).normalized(), w)
	reach("Left", k * Vector3(.60, .92 + .05 * sin(clock * 5.0), -.34), (r * .6 - f * .8 + u * .4).normalized(), w, (u * .8 - f * .3).normalized()); lay(sk, "LeftHand", (r * .75 + u * .45 - f * .45).normalized(), w)
## both hands round a trunk, the rest of him streaming in the wind. slip: the right hand has lost it
func hang(sk: Skeleton3D, w: float) -> void:
	var inv := sk.global_transform.affine_inverse(); var k := inv * body.model.global_transform; square(sk, w); var f1 := sin(clock * 13.0) * .16; var f2 := sin(clock * 15.5 + 1.6) * .16; var bow_ := sin(clock * 6.1) * .05
	lay(sk, "Hips", Vector3(0, .998, -.06), w); for n in ["Spine02", "Spine01", "Spine"]: lay(sk, n, Vector3(0, .99, -.10 + bow_ - .05 * slip).normalized(), w)
	for s in [["Right", -1.0, f1], ["Left", 1.0, f2]]:
		var o: float = s[1]; lay(sk, s[0] + "UpLeg", Vector3(.13 * o + s[2] * .35, -.97, s[2] - .06).normalized(), w); lay(sk, s[0] + "Leg", Vector3(.10 * o, -.95, -.16 - absf(s[2]) * 1.3).normalized(), w); lay(sk, s[0] + "Foot", Vector3(.06 * o, -.95, -.10).normalized(), w)
	if clingp.size() == 2:
		for s in [["Right", -1.0, 0], ["Left", 1.0, 1]]:
			var o: float = s[1]; var p: Vector3 = inv * (clingp[s[2]] as Vector3); if s[0] == "Right": p = p.lerp(k * Vector3(-.42 + sin(clock * 11.0) * .10, 1.50 + sin(clock * 8.0) * .12, .38), slip)
			reach(s[0], p, (k.basis * Vector3(.6 * o, .0, -.5)).normalized(), w, (k.basis * Vector3(.9 * o, .1, .25)).normalized()); lay(sk, s[0] + "Hand", (k.basis * Vector3(-.30 * o, .95, .0)).normalized(), w * (1.0 if s[0] == "Left" else 1.0 - slip))
	lean(sk, "neck", -.20 * w); lean(sk, "Head", (-.30 + .25 * slip) * w)
## two-handed, with his whole body: hips, back, feet and fists go exactly where the blow wants them (see special.gd for the poses). lw: his legs too, or are they walking?
func limb(sk: Skeleton3D, a: int, b: int, c: int, p: Vector3, pole: Vector3) -> void:
	var A := sk.get_bone_global_pose(a).origin; var l1 := A.distance_to(sk.get_bone_global_pose(b).origin); var l2 := sk.get_bone_global_pose(b).origin.distance_to(sk.get_bone_global_pose(c).origin); var d := p - A; var L := clampf(d.length(), absf(l1 - l2) * 1.05, (l1 + l2) * .992); d = d.normalized(); var x := (pole - d * pole.dot(d)).normalized(); var co := (l1 * l1 + L * L - l2 * l2) / (2.0 * l1 * L); aim(sk, a, d * co + x * sqrt(maxf(0.0, 1.0 - co * co))); aim(sk, b, A + d * L - sk.get_bone_global_pose(b).origin)
func grasp(sk: Skeleton3D, side: String, p: Vector3, z: Vector3, pole: Vector3, u: float) -> void: # the fist closes round the shaft: z runs along it, u is a hand's breadth
	var a: int = ix[side + "Arm"]; var h: int = ix[side + "Hand"]; var S := sk.get_bone_global_pose(a).origin; var y := (p - S); y = (y - z * y.dot(z)); y = y.normalized() if y.length() > .001 else pole; limb(sk, a, ix[side + "ForeArm"], h, p - y * u, pole); var g := sk.get_bone_global_pose(h); var sc := g.basis.get_scale(); g.basis = Basis(y.cross(z).normalized(), y, z).scaled_local(sc); sk.set_bone_global_pose(h, g)
func stance(sk: Skeleton3D, P: Dictionary, w: float, lw: float) -> void:
	var was := {}; for n in ix: was[n] = [sk.get_bone_pose_rotation(ix[n]), sk.get_bone_pose_position(ix[n])]
	var k := sk.global_transform.affine_inverse() * body.model.global_transform; var B := k.basis.orthonormalized(); var m := k.basis.y.length(); square(sk, 1.0); var hp := sk.get_bone_global_pose(ix.Hips); var rest := sk.get_bone_global_rest(ix.Hips).origin; var at := k.affine_inverse() * rest; var hip: Vector3 = P.hip; hp.origin = k * (Vector3(at.x, at.y, at.z) + hip); hp.basis = Basis(B.y, P.y) * Basis(B.x, P.n * .30) * hp.basis; sk.set_bone_global_pose(ix.Hips, hp)
	for n in ["Spine02", "Spine01", "Spine"]: var g := sk.get_bone_global_pose(ix[n]); g.basis = Basis(B.y, float(P.s) / 3.0) * Basis(B.x, float(P.n) * .26) * g.basis; sk.set_bone_global_pose(ix[n], g)
	for s in [["Left", "a", 1.0], ["Right", "b", -1.0]]:
		var f: Vector3 = P[s[1]]; limb(sk, ix[s[0] + "UpLeg"], ix[s[0] + "Leg"], ix[s[0] + "Foot"], k * (f + Vector3(0, .10, 0)), (B * Vector3(.30 * s[2], .05, 1.0)).normalized()); var toe := (B * Vector3(.28 * s[2], -.62 - 1.5 * f.y, 1.0)).normalized(); aim(sk, ix[s[0] + "Foot"], toe)
	var z := (B * (P.d as Vector3)).normalized(); var gp := k * (P.g as Vector3); grasp(sk, "Right", gp, z, (B * Vector3(-.8, -.55, -.35)).normalized(), .085 * m)
	if P.l < 8.0: grasp(sk, "Left", gp + z * float(P.l) * m, z, (B * Vector3(.8, -.55, -.25)).normalized(), .085 * m)
	else: var q := k * (P.h as Vector3); limb(sk, ix.LeftArm, ix.LeftForeArm, ix.LeftHand, q, (B * Vector3(.7, -.5, -.6)).normalized())
	face(sk, (B * Vector3(0, -.10, 1)).normalized(), .85)
	for n in ix:
		var ww := w * (lw if n in ["LeftUpLeg", "LeftLeg", "LeftFoot", "RightUpLeg", "RightLeg", "RightFoot"] else 1.0); if n == "Hips": ww = w * lw
		if ww < .999: sk.set_bone_pose_rotation(ix[n], (was[n][0] as Quaternion).slerp(sk.get_bone_pose_rotation(ix[n]), ww)); sk.set_bone_pose_position(ix[n], (was[n][1] as Vector3).lerp(sk.get_bone_pose_position(ix[n]), ww))
func freefall(sk: Skeleton3D, w: float, lw: float) -> void:
	var k := sk.global_transform.affine_inverse() * body.model.global_transform; square(sk, lw); var g := clampf(gale_, 0.0, 1.0); var arch := (1.0 - track) * (1.0 - ready_)
	lay(sk, "Hips", Vector3(0, .99, .10 * arch - .02).normalized(), w) # the hips are the lowest point of the bow
	for n in ["Spine02", "Spine01", "Spine"]: lay(sk, n, Vector3(.06 * bankf, .99, {"Spine02": -.02, "Spine01": -.14, "Spine": -.26}[n] * arch + .05 * track + .10 * ready_ + .16 * flop * sin(clock * 7.3)).normalized(), w)
	lean(sk, "neck", (-.30 * arch - .22 * track + .05 * ready_) * w); lean(sk, "Head", (-.40 * arch - .30 * track + .18 * ready_) * w)
	for s in [["Right", -1.0], ["Left", 1.0]]:
		var o: float = s[1]; var b := sin(clock * 11.3 + o * 1.9) * .6 + sin(clock * 17.1 + o) * .4; var jit := b * .030 * g; var row := sin(clock * 6.1 + o * 1.6); var t := bankf * o # the wind shakes what sticks out
		var th := Vector3(.34 * o, -.92, -.20 + .5 * jit).lerp(Vector3(.14 * o, -.99, -.05), track).lerp(Vector3(.20 * o, -.90, .36), ready_).lerp(Vector3(.40 * o, -.75, .35 * row), flop); var sh := Vector3(.18 * o, -.66, -.73 + jit).lerp(Vector3(.10 * o, -.99, -.08 + jit), track).lerp(Vector3(.06 * o, -.97, -.22), ready_).lerp(Vector3(.25 * o, -.6, -.55 * row - .3), flop)
		lay(sk, s[0] + "UpLeg", th.normalized(), lw); lay(sk, s[0] + "Leg", sh.normalized(), lw); lay(sk, s[0] + "Foot", Vector3(.10 * o, -.62, -.78).lerp(Vector3(.05 * o, -.99, -.1), track).lerp(Vector3(.05 * o, -.55, .84), ready_).normalized(), lw)
		if w < .001: continue
		var hp := Vector3(.46 * o, 1.60 + .05 * t, .03 - .10 * t + jit).lerp(Vector3(.40 * o, .84, -.16 + jit), track).lerp(Vector3(.60 * o, 1.16 + .03 * row, .14), ready_).lerp(Vector3(.50 * o, 1.35 + .35 * row, .22 * cos(clock * 5.3 + o)), flop); var el := Vector3(1.0 * o, -.35, -.22).lerp(Vector3(.6 * o, .2, -.9), track).lerp(Vector3(.3 * o, -.8, -.5), ready_)
		reach(s[0], k * hp, (k.basis * el).normalized(), w, (k.basis * Vector3(.0, .15, -1.0)).normalized()); lay(sk, s[0] + "Hand", (k.basis * Vector3(.22 * o, 1.0, .10 + jit * 3.0).lerp(Vector3(.45 * o, -.9, .05), track).lerp(Vector3(.9 * o, .1, .2), ready_)).normalized(), w * .9)
## flat on the air, arms and legs flung wide; in a dive he draws them in, in a turn the lower hand drops
func soar(sk: Skeleton3D, w: float, dt: float) -> void:
	var k := sk.global_transform.affine_inverse() * body.model.global_transform; square(sk, w); dv = lerpf(dv, dive, 1 - exp(-dt * 5.0)); var q := smoothstep(0.0, 1.0, fold); var fl := sin(clock * 19.0) * .010 + sin(clock * 11.3 + 1.0) * .012
	for n in ["Spine02", "Spine01", "Spine"]: lean(sk, n, (-.085 + .05 * dv) * w)
	lean(sk, "neck", (-.38 + .16 * dv + .10 * q) * w); lean(sk, "Head", (-.46 + .20 * dv + .12 * q) * w)
	for s in [["Right", -1.0], ["Left", 1.0]]:
		var o: float = s[1]; var t := tilt * o; var spread := (1.0 - .34 * dv) * (1.0 - .84 * q); lay(sk, s[0] + "UpLeg", Vector3(.44 * o * spread, -.90, -.05 + fl).normalized(), w); lay(sk, s[0] + "Leg", Vector3(.33 * o * spread, -.94, -.10 - fl).normalized(), w); lay(sk, s[0] + "Foot", Vector3(.20 * o * (1.0 - .8 * q), -.93, -.28).normalized(), w)
		reach(s[0], k * Vector3((.69 - .16 * dv) * o, 1.42 - .34 * dv + .05 * t, .02 - .07 * t + fl).lerp(Vector3(.235 * o, .80, -.07 + fl), q), (k.basis * Vector3(.1 * o, -.35, -.9)).normalized(), w, (k.basis * Vector3(.0, .1, -1.0)).normalized()); lay(sk, s[0] + "Hand", (k.basis * Vector3(.95 * o, .12 - .5 * dv, .02).lerp(Vector3(.02 * o, -1.0, -.06), q)).normalized(), w)

class_name Cam extends Camera3D
const LENS := 40.0
## Follows him from behind, looks where it is told, never enters the hill.
var chk := 0.0
var yaw := 0.0; var pitch := .19; var dist := 8.0; var zoom := 1.0; var who: Player; var at := Vector3.ZERO; var d2 := 5.2; var still := 0.0; var shk := 0.0; var shot := []; var sens := 1.0; var flip := false; var lockon: Node3D; var fwd := 0.0; var foe: Node3D; var foet := 0.0; var off := Vector3.ZERO; var leapk := 0.0; var roll_ := 0.0
func _ready() -> void: fov = LENS; near = .12; far = 7000; top_level = true; physics_interpolation_mode = Node.PHYSICS_INTERPOLATION_MODE_OFF
func turn(v: Vector2) -> void: yaw = wrapf(yaw - v.x * sens, -PI, PI); pitch = clampf(pitch + v.y * sens * (-1 if flip else 1), -1.15, 1.35); still = 0.0
## fixes the eye on the nearest foe, or lets it go
func look_for() -> void:
	if lockon and is_instance_valid(lockon): lockon = null; return
	lockon = Game.nearest_foe(who.global_position, 22.0, yaw + PI); if lockon == null: yaw = who.face + PI
	Snd.play("ui_key", -8)
func follow(dt: float) -> void:
	if lockon and (not is_instance_valid(lockon) or not lockon.alive() or lockon.global_position.distance_to(who.global_position) > 28.0): lockon = null
	if not who: return
	still += dt; shk = maxf(0, shk - dt * 1.6); var pad := Vector2(Input.get_joy_axis(0, JOY_AXIS_RIGHT_X), Input.get_joy_axis(0, JOY_AXIS_RIGHT_Y)); if pad.length() > .16 and not who.lock: turn(pad * pad.length() * dt * 3.1); Keys.mode = "pad"
	var g = who.get_global_transform_interpolated().origin; var hgt := 1.62; var far2 := dist * zoom
	if who.mount: hgt = 1.7; far2 = 11.5 * zoom if not who.mount.flying() else 17.0 * zoom
	elif who.boat: hgt = 2.0; far2 = (16.0 + clampf(who.boat.v - 14.0, 0.0, 36.0) * .10) * zoom
	elif Game.inside: hgt = 1.25; far2 = 4.3 * zoom
	elif who.st == "glide": far2 = lerpf(5.2 + who.air_v * .11, 4.7 + who.air_v * .02, who.fold) * zoom; hgt = .95
	elif who.skyf > .01: far2 = lerpf(8.0, 6.0, who.skyf) * zoom; hgt = 1.0; g += who.velocity * .066 * who.skyf # falling: he must not run away from the eye
	elif who.st == "climb": far2 = 9.0 * zoom
	elif who.fightt > 0 and foe: far2 = (9.6 + clampf(foe.high - 1.8, 0, 2) * 3.2) * zoom
	elif who.spd > 8 and who.st == "ground": far2 = 9.4 * zoom
	# he jumps into the water: the eye stays above it and a little back, so that the splash is seen
	var leap: bool = who.leapw != "" or who.plunge > 0.0; leapk = move_toward(leapk, 1.0 if leap else 0.0, dt * (3.0 if leap else 1.1)); if leap: far2 = maxf(far2, 8.8 * zoom); g.y = maxf(g.y, Game.sea.swell(g.x, g.z) + .15)
	foet -= dt
	if foet < 0: foet = .25; foe = Game.nearest_foe(g, 13.0, who.face); if who.fightt <= 0 and not (foe and foe.boss and foe.on): foe = null
	var lead := Vector3.ZERO
	if foe and is_instance_valid(foe) and not who.mount: var q = foe.global_position - g; lead = Vector3(q.x, clampf(foe.high * .22, .2, .9), q.z) * (.30 if q.length() < 9 else .16); lead.y = clampf(foe.high * .2, .2, .8)
	if foe and is_instance_valid(foe) and still > .4 and not who.mount: # if he stands between, walk round until both are seen
		var fd := atan2(foe.global_position.x - g.x, foe.global_position.z - g.z); var a := angle_difference(yaw, fd); if absf(a) < 1.25: yaw = wrapf(yaw - signf(a if absf(a) > .02 else 1.0) * dt * 1.5 * (1.0 - absf(a) / 1.4), -PI, PI)
	off = off.lerp(lead, 1 - exp(-dt * 3.0)); g += off; if who.st == "glide": g += who.velocity * .058
	for f in Game.foes: if is_instance_valid(f) and f.body: var a = f.global_position + Vector3(0, f.high * .5, 0); var o := Geometry3D.get_closest_point_to_segment(a, position, who.global_position + Vector3(0, 1, 0)); var hide_: bool = Vector2(o.x - a.x, o.z - a.z).length() < f.rad + .55 and absf(o.y - a.y) < f.high * .75 and o.distance_to(position) < position.distance_to(who.global_position) - 1.2; f.body.veil = move_toward(f.body.veil, .62 if hide_ else 0.0, dt * 3.0)
	at = at.lerp(g + Vector3(0, hgt, 0), 1 - exp(-dt * 14)) if at.distance_to(g) < 12 else g + Vector3(0, hgt, 0)
	if shot: position = position.lerp(shot[0], 1 - exp(-dt * shot[2])); var q := Basis.looking_at((shot[1] - position).normalized()); quaternion = quaternion.slerp(q.get_rotation_quaternion(), 1 - exp(-dt * shot[2])); fov = lerpf(fov, shot[3] if shot.size() > 3 else 34.0, 1 - exp(-dt * 3)); return
	if who.st == "chute" and is_instance_valid(who.chute): # down the torrent: over the water behind him, and it looks where he is being swept to
		var C: Chute = who.chute; var q := C.spot(maxf(who.chs, 0.0)); var d := C.way(who.chs); var nn: Vector3 = C.S[q[0]].cross(d).normalized(); if nn.y < 0.0: nn = -nn
		var b := who.chs - 4.9 * zoom; var bp := C.on(maxf(b, 0.0), who.chx * .85) - Vector3(d.x, 0, d.z).normalized() * maxf(0.0, -b); var want := bp + nn * 2.1 + Vector3(0, .9, 0); want.y = maxf(want.y, World.h(want.x, want.z) + 1.3); var to := C.on(minf(who.chs + 3.2, C.long), who.chx * .7) + nn * .7
		chk = minf(1.0, chk + dt * 1.7); var k := chk * chk * (3.0 - 2.0 * chk); position = position.lerp(want, 1 - exp(-dt * lerpf(4.0, 13.0, k))) + Vector3(sin(shk * 91), sin(shk * 77), sin(shk * 63)) * shk * .16; var ax := (to - position).normalized(); quaternion = quaternion.slerp(Basis.looking_at(ax).get_rotation_quaternion(), 1 - exp(-dt * lerpf(4.0, 11.0, k))); fov = lerpf(fov, LENS + 12.0, 1 - exp(-dt * 3.0)); yaw = atan2(-d.x, -d.z); pitch = .5; at = who.global_position + Vector3(0, .9, 0); d2 = 7.0; return
	chk = 0.0
	var mv := Keys.move(); if still > .9 and mv.length() > .3 and not who.lock and who.st not in ["climb", "glide"]: yaw = wrapf(yaw - mv.x * dt * (1.15 if Keys.mode == "touch" else .75), -PI, PI); if who.boat or who.mount: yaw = lerp_angle(yaw, who.face + PI, dt * 1.1)
	if who.st == "glide" and still > .45: yaw = lerp_angle(yaw, who.face + PI, 1 - exp(-dt * 3.4)); pitch = lerpf(pitch, .24 - who.path * .42, 1 - exp(-dt * 2.6))
	# against the Umbralith the eye keeps both of them in the picture: Asa below, the dragon above
	var B: Brother = Game.main.brother; giant = move_toward(giant, 1.0 if B.on and B.u and not who.gone and B.st != "perch" and B.pos.distance_to(g) < 260.0 else 0.0, dt * 1.6)
	if giant > .01 and B.u:
		var q = (B.aim() if B.st == "down" else B.pos + Vector3(0, 8.0, 0)) - g; var l := Vector2(q.x, q.z).length(); dragon = dragon.lerp(g + q, 1 - exp(-dt * 7)) if dragon.distance_to(g + q) < 60.0 else g + q; far2 = maxf(far2, lerpf(far2, 11.5 if not who.mount else 17.0, giant))
		if still > .55 and l > 3.0: yaw = lerp_angle(yaw, atan2(-q.x, -q.z), 1 - exp(-dt * 3.4 * giant)); pitch = lerpf(pitch, clampf(.20 - atan2(q.y - 1.0, l) * .55, -.22, .34), 1 - exp(-dt * 3.0 * giant))
	if who.st == "climb" and still > 1.0: yaw = lerp_angle(yaw, who.face + PI, dt * 1.5)
	if lockon and is_instance_valid(lockon): var d = lockon.global_position - g; yaw = lerp_angle(yaw, atan2(-d.x, -d.z) + .25, dt * 5); pitch = lerpf(pitch, .24, dt * 3)
	if Game.inside and Game.main.rooms.node: within(dt); return
	var gk := smoothstep(.12, Special.READY, who.great.k) if who.great.k > 0.0 else 0.0; pushk = lerpf(pushk, gk, 1.0 - exp(-dt * 5.0)); far2 *= 1.0 - .20 * pushk
	var pt := lerpf(pitch, maxf(pitch, .40), smoothstep(0.0, 1.0, leapk)); var v := Vector3(sin(yaw) * cos(pt), sin(pt), cos(yaw) * cos(pt)); var q := PhysicsRayQueryParameters3D.create(at, at + v * (far2 + .4), 1 | 8); q.exclude = [who.get_rid()]; var hit = who.get_world_3d().direct_space_state.intersect_ray(q); var L := far2
	if hit:
		var sd := v.cross(Vector3.UP).normalized() * .55; var wide := 0
		for k in [-1.0, 1.0]: var q2 := PhysicsRayQueryParameters3D.create(at + sd * k, at + sd * k + v * (far2 + .4), 1 | 8); if who.get_world_3d().direct_space_state.intersect_ray(q2): wide += 1
		if wide == 0: hit = {}
		else: L = clampf(at.distance_to(hit.position) - .35, .5, far2)
	d2 = (lerpf(d2, L, 1 - exp(-dt * 22)) if L > 1.6 else minf(d2, L)) if hit and L < d2 else lerpf(d2, L, 1 - exp(-dt * 3.4)); var p := at + v * d2; var gy := World.h(p.x, p.z) + .75; if p.y < gy and not Game.inside: p.y = gy
	if not Game.inside: for f in [.3, .55, .8]: var m := at.lerp(p, f); var need: float = World.h(m.x, m.z) + .85 - m.y; if need > 0: p.y += need / f
	var s: float = Game.sea_at(p) if Game.sea else 0.0; if absf(p.y - s) < .22: p.y = s + .22 if who.dep_now() < 1.75 else s - .3
	position = p + Vector3(sin(shk * 91), sin(shk * 77), sin(shk * 63)) * shk * .16; look_at(at + Vector3(0, .1, 0)); up_to(); fov = lerpf(fov, (54.0 if Game.inside else lerpf(LENS, 56.0, giant)) + clampf(who.spd - 7, 0, 4) * 1.2 + (clampf(who.air_v - 8.0, 0.0, 34.0) * (.80 - .40 * who.fold) if who.st == "glide" else 0.0) + (clampf(who.boat.v - 12.0, 0.0, 38.0) * .50 if who.boat else 0.0) - 4.0 * pushk + 9.0 * who.great.push_, 1 - exp(-dt * (4.0 + 10.0 * who.great.push_))); roll_ = lerpf(roll_, who.bank * .16 if who.st == "glide" else 0.0, 1 - exp(-dt * 4)); if absf(roll_) > .001: rotate_object_local(Vector3.BACK, -roll_)

var pushk := 0.0; var giant := 0.0; var dragon := Vector3.ZERO
## turns the eye from Asa part of the way to the dragon, never so far that Asa is lost
func up_to() -> void:
	if giant < .01: return
	var a := -global_basis.z; var b := (dragon - position).normalized(); var w := a.angle_to(b); if w < .01 or w > 2.2: return
	var k := minf(w * .62, deg_to_rad(fov) * .46) * smoothstep(0.0, 1.0, giant); var d := a.slerp(b, clampf(k / w, 0.0, 1.0)); look_at(position + d * 10.0)
## inside a room the eye slides along the walls and never goes through them; pressed to a wall it swings round to where there is space
func within(dt: float) -> void:
	var R = Game.main.rooms; var c: Vector3 = R.node.global_position; var s: Vector3 = R.size * .5 - Vector3(.42, 0, .34); var far2 := 4.3 * zoom
	var v := Vector3(sin(yaw) * cos(pitch), sin(pitch), cos(yaw) * cos(pitch)); var p := at + v * far2; p.x = clampf(p.x, c.x - s.x, c.x + s.x); p.z = clampf(p.z, c.z - s.z, c.z + s.z); p.y = clampf(p.y, c.y + .5, c.y + R.size.y - .62)
	var q := PhysicsRayQueryParameters3D.create(at, p, 8); var hit = who.get_world_3d().direct_space_state.intersect_ray(q); if hit: p = at + (p - at).normalized() * maxf(at.distance_to(hit.position) - .3, .3)
	var f := Vector2(p.x - at.x, p.z - at.z).length()
	if f < 2.1: p.y = minf(p.y + (2.1 - f) * .8, c.y + R.size.y - .62); var a := atan2(c.x - at.x, c.z - at.z); yaw = lerp_angle(yaw, a, 1 - exp(-dt * (9.0 if f < 1.7 else 2.4 if still > .35 else .6)))
	position = position.lerp(p, 1 - exp(-dt * 11)) if position.distance_to(p) < 9 else p; position += Vector3(sin(shk * 91), sin(shk * 77), 0) * shk * .1; look_at(at + Vector3(0, -.05, 0)); fov = lerpf(fov, 56.0, 1 - exp(-dt * 5))

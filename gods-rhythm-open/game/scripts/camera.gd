class_name Cam extends Camera3D
const LENS := 40.0
## Follows him from behind, looks where it is told, never enters the hill.
var yaw := 0.0; var pitch := .19; var dist := 8.0; var zoom := 1.0; var who: Player; var at := Vector3.ZERO; var d2 := 5.2; var still := 0.0; var shk := 0.0; var shot := []; var sens := 1.0; var flip := false; var lockon: Node3D; var fwd := 0.0
func _ready() -> void: fov = LENS; near = .12; far = 7000; top_level = true; physics_interpolation_mode = Node.PHYSICS_INTERPOLATION_MODE_OFF
func turn(v: Vector2) -> void: yaw = wrapf(yaw - v.x * sens, -PI, PI); pitch = clampf(pitch + v.y * sens * (-1 if flip else 1), -1.15, 1.35); still = 0.0
func follow(dt: float) -> void:
	if not who: return
	still += dt; shk = maxf(0, shk - dt * 1.6); var pad := Vector2(Input.get_joy_axis(0, JOY_AXIS_RIGHT_X), Input.get_joy_axis(0, JOY_AXIS_RIGHT_Y)); if pad.length() > .16 and not who.lock: turn(pad * pad.length() * dt * 3.1); Keys.mode = "pad"
	var g := who.get_global_transform_interpolated().origin; var hgt := 1.62; var far2 := dist * zoom
	if who.mount: hgt = 1.7; far2 = 11.5 * zoom if not who.mount.flying() else 17.0 * zoom
	elif who.boat: hgt = 2.0; far2 = 16.0 * zoom
	elif who.st == "glide": far2 = 11.5 * zoom
	elif who.st == "climb": far2 = 9.0 * zoom
	elif who.spd > 8 and who.st == "ground": far2 = 9.4 * zoom
	at = at.lerp(g + Vector3(0, hgt, 0), 1 - exp(-dt * 14)) if at.distance_to(g) < 12 else g + Vector3(0, hgt, 0)
	if shot: position = position.lerp(shot[0], 1 - exp(-dt * shot[2])); var q := Basis.looking_at((shot[1] - position).normalized()); quaternion = quaternion.slerp(q.get_rotation_quaternion(), 1 - exp(-dt * shot[2])); fov = lerpf(fov, shot[3] if shot.size() > 3 else 34.0, 1 - exp(-dt * 3)); return
	var mv := Keys.move(); if still > .9 and mv.length() > .3 and not who.lock and who.st != "climb": yaw = wrapf(yaw - mv.x * dt * (1.15 if Keys.mode == "touch" else .75), -PI, PI); if who.boat or who.mount: yaw = lerp_angle(yaw, who.face + PI, dt * 1.1)
	if who.st == "climb" and still > 1.0: yaw = lerp_angle(yaw, who.face + PI, dt * 1.5)
	if lockon and is_instance_valid(lockon): var d := lockon.global_position - g; yaw = lerp_angle(yaw, atan2(-d.x, -d.z) + .25, dt * 5); pitch = lerpf(pitch, .24, dt * 3)
	var v := Vector3(sin(yaw) * cos(pitch), sin(pitch), cos(yaw) * cos(pitch)); var q := PhysicsRayQueryParameters3D.create(at, at + v * (far2 + .4), 1 | 8); q.exclude = [who.get_rid()]; var hit := who.get_world_3d().direct_space_state.intersect_ray(q); var L := far2; if hit: L = clampf(at.distance_to(hit.position) - .35, .5, far2)
	d2 = L if L < d2 else lerpf(d2, L, 1 - exp(-dt * 3.0)); var p := at + v * d2; var gy := World.h(p.x, p.z) + .75; if p.y < gy and not Game.inside: p.y = gy
	if not Game.inside: for f in [.3, .55, .8]: var m := at.lerp(p, f); var need: float = World.h(m.x, m.z) + .85 - m.y; if need > 0: p.y += need / f
	var s: float = Game.sea.height(p.x, p.z) if Game.sea else 0.0; if absf(p.y - s) < .22: p.y = s + .22 if who.dep_now() < 1.75 else s - .3
	position = p + Vector3(sin(shk * 91), sin(shk * 77), sin(shk * 63)) * shk * .16; look_at(at + Vector3(0, .1, 0)); fov = lerpf(fov, (54.0 if Game.inside else LENS) + clampf(who.spd - 7, 0, 4) * 1.2 + (6 if who.st == "glide" else 0), 1 - exp(-dt * 4))

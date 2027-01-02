class_name Mount extends Beast
## Beasts that carry him, or run free until one is caught.
const G := 24.0; var vel := Vector3.ZERO; var rider := false; var wild := true; var tame := 0.0; var home := Vector3.ZERO; var goal := Vector3.ZERO; var wait := 2.0; var called := false; var nm := "Pony"; var ground := true; var burst := 1.0; var wing := false; var shy := false; var tire := 0.0
static func mk(k: String, h: float, p: Vector3, wing_ := false) -> Mount:
	var b := Beast.make(k, h); var m := Mount.new(); for c in b.get_children(): b.remove_child(c); m.add_child(c)
	for q in ["kind", "sk", "J", "B", "size", "mat", "LL"]: m.set(q, b.get(q))
	b.free(); m.position = p; m.home = p; m.goal = p; m.wing = wing_; m.face = randf() * TAU; return m
func flying() -> bool: return fly_to > .5
func may_leave() -> bool: return true
func seat() -> Vector3: var c := sk.global_transform * sk.get_bone_global_pose(B.spine).origin; return c + global_basis * (Vector3(0, .02, .10) if not wing else Vector3(0, .10, .1)) - Vector3(0, .10 if not wing else .02, 0)
func freed() -> void: rider = false; vel = Vector3.ZERO; wait = 12; goal = global_position; if wing: fly_to = 0
func on_wall(p: Vector3, d: Vector3) -> bool: var q := PhysicsRayQueryParameters3D.create(p + Vector3(0, 1.0, 0), p + Vector3(0, 1.0, 0) + d * (1.3 + v * .12), 2 | 8); return not get_world_3d().direct_space_state.intersect_ray(q).is_empty()
func floor_y(p: Vector3) -> float: var g := World.h(p.x, p.z); var q := PhysicsRayQueryParameters3D.create(p + Vector3(0, 1.4, 0), p - Vector3(0, 1.2, 0), 8); var r := get_world_3d().direct_space_state.intersect_ray(q); return maxf(g, r.position.y) if r else g
func drive(dt: float, w: Vector3) -> void:
	rider = true; var m := w.length(); var fast := (Keys.held("sprint") or Keys.push) and burst > .05
	if fast and m > .3: burst -= dt * .12
	else: burst = minf(1, burst + dt * .1)
	if wing and flying(): soar(dt, w, fast); return
	var to := 0.0 if m < .1 else lerpf(2.2, 8.5, smoothstep(.2, .95, m)); if fast and m > .3: to = 14.0
	walk(dt, atan2(w.x, w.z) if m > .1 else face, to)
	if Game.hero.buf > 0 and ground:
		Game.hero.buf = 0
		if wing: fly_to = 1; vy = 9; global_position.y += 1.2; vel.y = 7; ground = false; Snd.play("sfx_wing", -4); Snd.play("sfx_griffin", -8)
		else: vel.y = 8.6; ground = false; Snd.play("sfx_horse", -12)
func walk(dt: float, yaw: float, to: float) -> void:
	var f0 := face; var d := angle_difference(face, yaw); face = wrapf(face + clampf(d, -dt * lerpf(3.6, 1.7, clampf(v / 12, 0, 1)), dt * lerpf(3.6, 1.7, clampf(v / 12, 0, 1))), -PI, PI); turnv = lerpf(turnv, clampf(angle_difference(f0, face) / maxf(dt, .001), -2, 2), 1 - exp(-dt * 6)); if absf(d) > 1.6: to = minf(to, 3)
	v = move_toward(v, to, dt * (7.0 if to > v else 11.0)); var f := Vector3(sin(face), 0, cos(face)); var p := global_position; if v > .5 and on_wall(p, f): v = 0
	p += f * v * dt; var g := floor_y(p); var sink: float = minf(J.chest[1] - .04, J.get("nose", J.chest)[1] - .06) * size; var s: float = Game.sea.height(p.x, p.z) - sink; # back at the waterline, nose out
	var n := World.normal(p.x, p.z, 1.2); if ground and v > .3 and n.y < .62 and f.dot(Vector3(n.x, 0, n.z)) < -.2: p = global_position; v = 0; g = floor_y(p)
	if g < s:
		g = lerpf(p.y, s, 1 - exp(-dt * 5)); v = minf(v, 4.0); tire = tire + dt if rider and g < s + .05 and World.h(p.x, p.z) < s - .3 else 0.0; if tire > 14.0 and rider: tire = 0; Game.hero.mount = null; freed(); Game.hero.go("air"); Game.hud.toast("Darach is no swimmer. The open sea needs a boat.")
	else: tire = maxf(0, tire - dt)
	if World.h(p.x, p.z) < s - .3 and v > 1 and randf() < dt * 3: Game.fx.ring(Vector3(p.x, s + sink, p.z), 1.5)
	if ground:
		if p.y - g > .7: ground = false; vel.y = 0
		else: p.y = lerpf(p.y, g, 1 - exp(-dt * 18))
	if not ground: vel.y -= G * dt; p.y += vel.y * dt; if p.y <= g: p.y = g; ground = true; Game.fx.dust(p, 6); Snd.at("sfx_land_1", p, -8)
	air = move_toward(air, 0.0 if ground else 1.0, dt * 6); up = up.lerp(n if ground and World.h(p.x, p.z) > g - .3 else Vector3.UP, 1 - exp(-dt * 6)).normalized(); bank = lerpf(bank, -turnv * .05 * clampf(v / 9, 0, 1), 1 - exp(-dt * 5)); pitch = lerpf(pitch, 0, dt * 5); global_position = p; if v > 7 and ground and randf() < dt * 9: Game.fx.dust(p - f, 2)
	if v > 5: Game.stir(p + Vector3(0, .5, 0), 1.1)
func soar(dt: float, w: Vector3, fast: bool) -> void:
	var m := w.length(); var yaw := atan2(w.x, w.z) if m > .1 else face; var d := angle_difference(face, yaw); var f0 := face; face = wrapf(face + clampf(d, -dt * 1.5, dt * 1.5), -PI, PI); turnv = lerpf(turnv, clampf(angle_difference(f0, face) / maxf(dt, .001), -2, 2), 1 - exp(-dt * 4)); var to := lerpf(9.0, 20.0, clampf(m, 0, 1)) * (1.6 if fast else 1.0); v = move_toward(v, to, dt * 9); var rise := 8.0 if Keys.held("jump") else -11.0 if Keys.held("attack") and not (Game.hero.arm == "tide" and Game.hero.tide.pick(60.0) != null) else -sin(Game.cam.pitch - .20) * v * .45 * clampf(m, 0, 1)
	vy = lerpf(vy, rise, 1 - exp(-dt * 2.2)); var f := Vector3(sin(face), 0, cos(face)); var p := global_position + (f * v + Vector3(0, vy, 0)) * dt; if on_wall(global_position, f): v = minf(v, 2.0); p = global_position + Vector3(0, maxf(vy, 4.0), 0) * dt - f * dt * 2.0
	p.x = clampf(p.x, -3000, 3000); p.z = clampf(p.z, -3000, 3000); var g := maxf(World.h(p.x, p.z), 0.0); if p.y < g + .2: p.y = g + .1; fly_to = 0; ground = true; v = minf(v, 8); Game.fx.dust(p, 14)
	p.y = minf(p.y, 760); pitch = lerpf(pitch, clampf(-vy * .045, -.6, .6), 1 - exp(-dt * 3)); bank = lerpf(bank, clampf(-turnv * .55, -.75, .75), 1 - exp(-dt * 3)); global_position = p; if fmod(beat, TAU) < dt * 9.5 and vy > -2: Snd.play("sfx_wing", -12, randf_range(.9, 1.1))
func alone(dt: float) -> void:
	var h: Player = Game.hero; var p = h.global_position; var d := global_position.distance_to(p); far = d > 90; if d > 260 and not called: return
	if wing and fly_to > .5: fly_to = 0
	if called:
		goal = p; if d < 3.2: called = false; wait = 20
	elif wild and nm == "Pony" and d < 11 and tame < 1 and h.spd > 3.4 and h.st == "ground": var a = (global_position - p).normalized() * 34; goal = global_position + Vector3(a.x, 0, a.z); shy = true; wait = 4
	# whoever has something to tell stays where he is, and a friend waits when one comes near
	var tale := nm == "The Rimewing" and not Game.flag("rimewing") or nm == "Darach" and not Game.flag("darach")
	if tale: goal = home; wait = maxf(wait, 1.0); graze_to = 0.0 if d < 14 else graze_to
	elif nm != "Pony" and d < 9.0 and not called: goal = global_position; wait = maxf(wait, 3.0)
	if (tale or nm != "Pony") and d < 10.0 and not rider and Vector2(goal.x - global_position.x, goal.z - global_position.z).length() < 1.5: face = lerp_angle(face, atan2(p.x - global_position.x, p.z - global_position.z), 1 - exp(-dt * 1.6))
	wait -= dt
	if wait < 0 and not called:
		shy = false
		if randf() < .55: goal = home + Vector3(randf_range(-26, 26), 0, randf_range(-26, 26)); wait = randf_range(5, 14); graze_to = 0
		else: graze_to = 1.0 if kind == "darach" else 0.0; wait = randf_range(4, 10); goal = global_position
	var q := Vector2(goal.x - global_position.x, goal.z - global_position.z); var l := q.length(); if l > 1.6: graze_to = 0
	walk(dt, atan2(q.x, q.y) if l > 1.4 else face, 0.0 if l < 1.4 else 12.0 if called or shy else 1.6 if l < 12 else 3.4); look = look.lerp(Vector2(clampf(angle_difference(face, atan2(p.x - global_position.x, p.z - global_position.z)), -1.2, 1.2), 0) if d < 9 and graze < .3 else Vector2(N(.23, 2) * .5, N(.31, 5) * .15), 1 - exp(-dt * 3))
func _physics_process(dt: float) -> void:
	if not rider: alone(dt)
	pose(dt)

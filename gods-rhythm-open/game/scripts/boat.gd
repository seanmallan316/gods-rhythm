class_name Boat extends Node3D
## The Merry Refrain: she leans, lifts and slaps down over real swells.
var face := 0.0; var v := 0.0; var m: MeshInstance3D; var body: AnimatableBody3D; var manned := false; var roll := 0.0; var pit := 0.0; var bob := 0.0; var bv := 0.0; var trim := 0.0; var turnv := 0.0; var creak := 0.0; var wind := 1.0
func _ready() -> void: m = Kit.node("the_boat"); add_child(m); m.rotation.y = -PI / 2; m.position.y = -1.05; body = AnimatableBody3D.new(); body.sync_to_physics = false; body.collision_layer = 8; body.collision_mask = 0; var c := CollisionShape3D.new(); var s := BoxShape3D.new(); s.size = Vector3(1.9, .7, 4.9); c.shape = s; c.position.y = -.31; body.add_child(c); add_child(body); Game.boat = self; scale = Vector3.ONE * 1.25
func seat() -> Vector3: return to_global(Vector3(0, -.01, -1.25))
func left() -> void: manned = false; v = minf(v, 3.0)
func blocked(p: Vector3, f: Vector3) -> bool:
	if absf(v) < .2: return false
	var s := signf(v)
	for x in [-.9, .9]: var o = p + Vector3(f.z, 0, -f.x) * x + Vector3(0, .9, 0); var q := PhysicsRayQueryParameters3D.create(o, o + f * s * (3.7 + absf(v) * .06), 8, [body.get_rid()]); if get_world_3d().direct_space_state.intersect_ray(q): return true
	return false
func steer(dt: float, k: Vector2) -> void:
	manned = true; var gust := (Keys.held("sprint") or Keys.push) and wind > .02
	if gust: wind -= dt * .0055
	else: wind = minf(1, wind + dt * .09)
	var to := clampf(-k.y, -.3, 1.0) * (13.5 if not gust else 21.0); if k.length() > .3 and k.y > -.3 and absf(k.x) > .3: to = 5.0
	v = move_toward(v, to, dt * (3.2 if to > v else 2.4)); turnv = lerpf(turnv, -k.x * lerpf(.5, 1.0, clampf(absf(v) / 8, 0, 1)), 1 - exp(-dt * 1.8)); face = wrapf(face + turnv * dt, -PI, PI)
func _physics_process(dt: float) -> void:
	if not manned: v = move_toward(v, 0, dt * 2); turnv = lerpf(turnv, 0, dt * 2)
	var p := global_position; if p.distance_to(Game.hero.global_position) > 420: return
	var f := Vector3(sin(face), 0, cos(face)); var r := Vector3(f.z, 0, -f.x); var q := p + f * v * dt
	if World.h(q.x + f.x * 3.2 * signf(v), q.z + f.z * 3.2 * signf(v)) > -1.45 or World.h(q.x, q.z) > -1.4 or blocked(p, f):
		if absf(v) > 3: Snd.play("sfx_boat_slam", -4); Game.shake(.25)
		v *= -.25; q = p
	q.x = clampf(q.x, -2990, 2990); q.z = clampf(q.z, -2990, 2990); var st: float = Game.sky.storm; var a: float = Game.sea.height(q.x + f.x * 2.6, q.z + f.z * 2.6, st); var b: float = Game.sea.height(q.x - f.x * 2.6, q.z - f.z * 2.6, st); var c: float = Game.sea.height(q.x + r.x * 1.2, q.z + r.z * 1.2, st); var d: float = Game.sea.height(q.x - r.x * 1.2, q.z - r.z * 1.2, st); var y := (a + b + c + d) * .25; bv += ((y - q.y) * 34 - bv * 5.0) * dt; q.y += bv * dt; pit = lerpf(pit, -atan2(a - b, 5.2) - clampf(v * .010, 0, .16), 1 - exp(-dt * 4)); roll = lerpf(roll, atan2(d - c, 2.4) * -1.0 - turnv * clampf(v * .035, -.4, .4), 1 - exp(-dt * 3)); global_transform = Transform3D(Basis.from_euler(Vector3(pit, face, roll)).scaled(Vector3.ONE * 1.25), q)
	if v > 5 and randf() < dt * v * .8: Game.fx.splash(q + f * randf_range(.6, 2.6) + r * (1.75 if randf() < .5 else -1.75), .42 + v * .022)
	if bv < -2.2 and v > 6 and creak <= 0: creak = 1.2; Snd.play("sfx_boat_slam", -10); Game.fx.splash(q + f * 2.4 + r * 1.9, 1.0); Game.fx.splash(q + f * 2.4 - r * 1.9, 1.0); Game.shake(.12)
	creak -= dt; Game.sea.mat.set_shader_parameter("boat", Vector4(q.x, q.y, q.z, 1.0)); Game.sea.mat.set_shader_parameter("boat2", Vector4(face, clampf(absf(v) / 13.0, .02, 1.3), 1.0 if visible else 0.0, 0))

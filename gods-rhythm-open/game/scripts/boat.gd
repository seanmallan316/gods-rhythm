class_name Boat extends Node3D
## The Merry Refrain: she leans, lifts and slaps down over real swells.
var face := 0.0; var v := 0.0; var m: MeshInstance3D; var body: AnimatableBody3D; var manned := false; var roll := 0.0; var pit := 0.0; var bob := 0.0; var bv := 0.0; var trim := 0.0; var turnv := 0.0; var creak := 0.0; var wind := 1.0
## speeds in metres a second: with the sail, with a gust, with the wind God sends for the Song of Breath (and a gust on top)
const SAIL := 24.0; const GUST := 32.0; const FAIR := 44.0; const FAIRGUST := 50.0
var fair := 0.0; var full := 0.0; var lash := 0.0; var shoal := false
func breathe() -> void: # he sang the Song of Breath aboard
	fair = 80.0; Snd.play("sfx_sail", 4); Snd.play("sfx_wing_open", 0, .7); Game.shake(.25); Game.rumble(.6, .5); bv += 1.2; v = maxf(v, 14.0); Game.hud.toast("God sends a wind! It fills the sail.", 5)
	var f := Vector3(sin(face), 0, cos(face)); for i in 26: Game.fx.put(7, global_position - f * randf_range(2, 9) + Vector3(randf_range(-3, 3), randf_range(1, 7), randf_range(-3, 3)), f * randf_range(12, 26), .10, .02, 1.6, Color(1, .90, .55), 0, 0, 2.0)
func _ready() -> void:
	m = Kit.node("the_boat"); add_child(m); m.rotation.y = -PI / 2; m.position.y = -1.05; if m.mesh.surface_get_material(0) is ShaderMaterial: m.material_override = m.mesh.surface_get_material(0).duplicate()
	body = AnimatableBody3D.new(); body.sync_to_physics = false; body.collision_layer = 8; body.collision_mask = 0; var c := CollisionShape3D.new(); var s := BoxShape3D.new(); s.size = Vector3(1.9, .7, 4.9); c.shape = s; c.position.y = -.31; body.add_child(c); add_child(body); Game.boat = self; scale = Vector3.ONE * 1.25
var drag_ := Vector3.ZERO # what a whirlwind does to her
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
	fair = maxf(0.0, fair - dt); if fair > 0.0 and fair - dt <= 0.0: Game.hud.toast("The wind has done its work. Sing again when you need it."); Snd.play("sfx_sail", -6, .8)
	var top := (FAIRGUST if gust else FAIR) if fair > 0.0 else GUST if gust else SAIL; var to := clampf(-k.y, -.3, 1.0) * top; if k.y < 0.0 and k.length() > .3: to = maxf(to, minf(k.length(), 1.0) * top * .55)
	if k.y < .0: to *= 1.0
	elif k.length() > .3 and absf(k.x) > .3 and k.y < .3: to = maxf(v - dt * 3.0, 6.0)
	# she feels the shallows coming and lets the sail go in time
	var f := Vector3(sin(face), 0, cos(face)); shoal = false; if v > 9.0: for r in [.5, .9, 1.3]: var q = global_position + f * (6.0 + v * r); if World.h(q.x, q.z) > -1.7: shoal = true
	if is_instance_valid(Film.now): to = maxf(v, 0.0)
	if shoal: to = minf(to, 8.0)
	v = move_toward(v, to, dt * ((16.0 if fair > 0.0 else 9.0) if to > v else 26.0 if shoal else 14.0 if k.y > .3 else 5.0)); turnv = lerpf(turnv, -k.x * lerpf(.5, 1.0, clampf(absf(v) / 8, 0, 1)), 1 - exp(-dt * 1.8)); face = wrapf(face + turnv * dt * (1.0 - .35 * smoothstep(20.0, 48.0, absf(v))), -PI, PI)
func _physics_process(dt: float) -> void:
	if not manned: v = move_toward(v, 0, dt * 2); turnv = lerpf(turnv, 0, dt * 2)
	var p := global_position; if p.distance_to(Game.hero.global_position) > 420: return
	var f := Vector3(sin(face), 0, cos(face)); var r := Vector3(f.z, 0, -f.x); var q := p + f * v * dt + drag_ * dt; drag_ = Vector3.ZERO
	if World.h(q.x + f.x * 3.2 * signf(v), q.z + f.z * 3.2 * signf(v)) > -1.45 or World.h(q.x, q.z) > -1.4 or blocked(p, f):
		if absf(v) > 3: Snd.play("sfx_boat_slam", -4); Game.shake(.25)
		v *= -.25; q = p
	q.x = clampf(q.x, -2990, 2990); q.z = clampf(q.z, -2990, 2990); var st: float = Game.sky.storm; var a: float = Game.sea.height(q.x + f.x * 2.6, q.z + f.z * 2.6, st); var b: float = Game.sea.height(q.x - f.x * 2.6, q.z - f.z * 2.6, st); var c: float = Game.sea.height(q.x + r.x * 1.2, q.z + r.z * 1.2, st); var d: float = Game.sea.height(q.x - r.x * 1.2, q.z - r.z * 1.2, st); var y := (a + b + c + d) * .25; bv += ((y - q.y) * 34 - bv * 5.0) * dt; q.y += bv * dt; pit = lerpf(pit, -atan2(a - b, 5.2) - clampf(v * .0075, 0, .17), 1 - exp(-dt * 4)); roll = lerpf(roll, atan2(d - c, 2.4) * -1.0 - turnv * clampf(v * .022, -.42, .42), 1 - exp(-dt * 3)); global_transform = Transform3D(Basis.from_euler(Vector3(pit, face, roll)).scaled(Vector3.ONE * 1.25), q)
	if bv < -2.2 and v > 6 and creak <= 0: creak = 1.2; Snd.play("sfx_boat_slam", -10); Game.fx.splash(q + f * 2.4 + r * 1.9, 1.0); Game.fx.splash(q + f * 2.4 - r * 1.9, 1.0); Game.shake(.12)
	full = lerpf(full, (clampf(absf(v) / 26.0, .12, .75) + (.35 if fair > 0.0 else 0.0)) if manned else .10, 1.0 - exp(-dt * 1.8)); if m.material_override: m.material_override.set_shader_parameter("belly", full)
	if v > 27.0: # flying: foam thrown wide from the bow, air streaming past the sail
		lash -= dt; if lash < 0.0: lash = .05; for z in [-1.0, 1.0]: Game.fx.put(1, q + f * 2.6 + r * z * .7 + Vector3(0, .25, 0), f * v * .55 + r * z * randf_range(3, 7) + Vector3(0, randf_range(2.5, 5.0), 0), randf_range(.04, .10), .03, .8, Color(.90, .97, 1, .7), 10); Game.fx.put(0, q + f * randf_range(1.6, 2.8) + r * z * .9 + Vector3(0, .2, 0), f * v * .62 + r * z * randf_range(2, 4) + Vector3(0, randf_range(1.2, 2.6), 0), .30, randf_range(1.0, 1.7), .7, Color(.90, .97, 1, .30), 4)
		if randf() < dt * 16.0: var w := q + f * randf_range(4, 16) + r * randf_range(-7, 7) + Vector3(0, randf_range(.6, 6.5), 0); Game.fx.put(0, w, -f * 9.0, .05, .16, .45, Color(1, .97, .86, .34 if fair > 0.0 else .2), 0, 0, 1.0)
		if fair > 0.0 and randf() < dt * 12.0: Game.fx.put(7, q - f * 3.0 + r * randf_range(-2.5, 2.5) + Vector3(0, randf_range(1.5, 7), 0), f * (v + randf_range(4, 14)), .09, .02, 1.0, Color(1, .88, .5), 0, 0, 1.8)
	creak -= dt; Game.sea.mat.set_shader_parameter("boat", Vector4(q.x, q.y, q.z, 1.0)); way(q - f * 2.6, dt); for i in [4, 5]: if Game.sky.sw.size() > i: var w: ShaderMaterial = Game.sky.sw[i].material_override; w.set_shader_parameter("hull", Vector4(q.x, q.y, q.z, face)); w.set_shader_parameter("hull2", Vector4(absf(v), turnv, y, 0))
	Game.sea.mat.set_shader_parameter("boat2", Vector4(face, clampf(absf(v) / 13.0, .02, 1.3), 1.0 if visible else 0.0, 0))

## the way she came, a mark every few metres: the wake follows it round every bend
var marks: Array = []; var wake := PackedVector4Array()
func way(p: Vector3, dt: float) -> void:
	var s := clampf(absf(v) / 13.0, 0, 1.3); if marks.is_empty() or Vector2(marks[0][0] - p.x, marks[0][1] - p.z).length() > 4.4: marks.push_front([p.x, p.z, s])
	for m2 in marks: m2[2] = maxf(0.0, m2[2] - dt * .055)
	while marks.size() > 13: marks.pop_back()
	wake.resize(14); wake[0] = Vector4(p.x, p.z, 0, s); var l := 0.0; var a := Vector2(p.x, p.z)
	for i in 13: var e: Array = marks[mini(i, marks.size() - 1)]; var b := Vector2(e[0], e[1]); l += a.distance_to(b); a = b; wake[i + 1] = Vector4(b.x, b.y, l, e[2] if i < marks.size() else 0.0)
	Game.sea.mat.set_shader_parameter("trail", wake)

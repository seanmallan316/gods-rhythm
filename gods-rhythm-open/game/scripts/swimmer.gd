class_name Swimmer extends Node3D
## One body in the water. It is steered by where it wants to be; the bending of its back, the leap and the spray follow from that.
var vel := Vector3.ZERO; var want := Vector3.ZERO; var pace := 6.0; var mat: ShaderMaterial; var beat := randf() * TAU; var fwd := Vector3.FORWARD; var roll := 0.0; var turn := Vector2.ZERO; var airy := false; var len := 2.4; var quick := 2.6; var leapt := 0.0; var amp := .07; var crest := .30; var spin := 0.0
static func dress(n: Node3D, k: String, long: float) -> void:
	var m: Node3D = (load("res://people/%s.glb" % k) as PackedScene).instantiate(); n.add_child(m); var mi: MeshInstance3D = m.find_children("*", "MeshInstance3D", true, false)[0]; var bb := mi.mesh.get_aabb(); m.scale = Vector3.ONE * long / bb.size.z; m.position = -bb.get_center() * m.scale.x
	n.mat = Kit.sm("swimmer"); n.mat.set_shader_parameter("tex", (mi.mesh.surface_get_material(0) as BaseMaterial3D).albedo_texture); n.mat.set_shader_parameter("half_len", bb.size.z * .5); mi.material_override = n.mat; mi.extra_cull_margin = 2.0; n.len = long
func top(p: Vector3) -> float: return Game.sea.height(p.x, p.z)
## leaps so that the arc peaks this high over the water
func leap(h: float) -> bool:
	if airy: return false
	var far := (2.0 * (sqrt(2.0 * 11.0 * h) + 1.0) / 11.0 + .2); for k in [.5, 1.0, 1.3]: if World.h(global_position.x + vel.x * far * k, global_position.z + vel.z * far * k) > -draught() - .6: return false # it would come down on the beach
	airy = true; vel.y = sqrt(2.0 * 11.0 * h) + 1.0; leapt = 0.0; spin = 0.0; return true
## so much water it needs under it; where there is less it does not go
func draught() -> float: return 1.0 + len * .36
## which way the sea grows deeper from here
static func deeper(p: Vector3) -> Vector3:
	for r in [2.5, 7.0, 16.0]: var d := Vector3(World.h(p.x - r, p.z) - World.h(p.x + r, p.z), 0, World.h(p.x, p.z - r) - World.h(p.x, p.z + r)); if d.length() > .05: return d.normalized()
	return Vector3.ZERO
## the nearest place to that one where it can swim
func afloat(p: Vector3) -> Vector3:
	var need := draught() + .5
	for k in 14:
		if World.h(p.x, p.z) < -need: return p
		var d := deeper(p); if d == Vector3.ZERO: break
		p += d * (2.0 + k * .5)
	return p
func swim(dt: float) -> void:
	var p := global_position; var s := top(p); want = afloat(want); var was := p
	if airy:
		vel.y -= 11.0 * dt; p += vel * dt; leapt += dt
		if vel.y < 0 and p.y < s - .1: airy = false; splash(p, s, 1.0)
	else:
		var d := want - p; var L := d.length(); var v := d / maxf(L, .01) * pace * clampf(L / 2.5, .25, 1.0); vel = vel.lerp(v, 1 - exp(-dt * quick)); p += vel * dt
		var g := World.h(p.x, p.z) + .8; if p.y < g: p.y = lerpf(p.y, g, 1 - exp(-dt * 6))
		if p.y > s - crest: p.y = lerpf(p.y, s - crest, 1 - exp(-dt * 9))
		if p.y > s - .45 and vel.length() > 4.0 and randf() < dt * 12: Game.fx.put(1, Vector3(p.x, s + .05, p.z) + fwd * len * .3, vel * .35 + Vector3(randf_range(-1, 1), randf_range(1.2, 2.6), randf_range(-1, 1)), randf_range(.05, .11), .03, .5, Color(.92, .99, 1, .9), 10)
		if p.y > s - .75 and vel.length() > 5.0 and randf() < dt * 7: Game.fx.put(9, Vector3(p.x, s + .04, p.z), Vector3.ZERO, .5, 2.2, .7, Color(.95, 1, 1, .5))
	# the shore: it turns along it and back out, it never slides up on to the sand
	var ground := World.h(p.x, p.z)
	if ground > -draught() and ground > World.h(was.x, was.z) - .001 or ground > -draught() + .6:
		var d := deeper(p); var up_ := vel.dot(d); if up_ < 0.0: vel -= d * up_
		p.x = was.x; p.z = was.z; p += Vector3(vel.x, 0, vel.z) * dt * .6 + d * dt * (3.0 + maxf(0.0, ground + draught()) * 6.0)
	var f0 := fwd; if vel.length() > .4: fwd = fwd.slerp(vel.normalized(), 1 - exp(-dt * (9.0 if airy else 5.0))).normalized()
	var yaw := atan2(fwd.x, fwd.z); var dy := angle_difference(atan2(f0.x, f0.z), yaw) / maxf(dt, .001); var dp := (fwd.y - f0.y) / maxf(dt, .001); turn = turn.lerp(Vector2(clampf(-dy * .22, -.6, .6), clampf(-dp * .20, -.6, .6)), 1 - exp(-dt * 6)); roll = lerpf(roll, clampf(-dy * .35, -.7, .7), 1 - exp(-dt * 4)); if airy: spin += dt
	beat += dt * (3.2 + vel.length() * .95) * (.35 if airy else 1.0); global_position = p; global_basis = Basis(Vector3.UP, yaw) * Basis.from_euler(Vector3(-asin(clampf(fwd.y, -.98, .98)), 0, roll))
	mat.set_shader_parameter("beat", beat); mat.set_shader_parameter("amp", amp * (.75 + clampf(vel.length() * .06, 0, .8))); mat.set_shader_parameter("turn", turn)
func splash(p: Vector3, s: float, k: float) -> void: Game.fx.splash(Vector3(p.x, s, p.z), k * len * .55); Snd.at("sfx_splash", p, -8 + k * 4, randf_range(.9, 1.15))

## in a film it goes where it is told
var puppet := false
func act(p: Vector3, d: Vector3, dt: float, tumble := 0.0) -> void:
	vel = (p - global_position) / maxf(dt, .004); if d.length() > .001: fwd = d.normalized()
	beat += dt * 15.0; global_position = p; global_basis = Basis(Vector3.UP, atan2(fwd.x, fwd.z)) * Basis.from_euler(Vector3(-asin(clampf(fwd.y, -.98, .98)) + tumble, 0, tumble * .6)); mat.set_shader_parameter("beat", beat); mat.set_shader_parameter("amp", amp * 1.5); mat.set_shader_parameter("turn", Vector2.ZERO)

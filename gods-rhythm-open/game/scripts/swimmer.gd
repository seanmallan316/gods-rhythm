class_name Swimmer extends Node3D
## One body in the water. It is steered by where it wants to be; the bending of its back, the leap and the spray follow from that.
var vel := Vector3.ZERO; var want := Vector3.ZERO; var pace := 6.0; var mat: ShaderMaterial; var beat := randf() * TAU; var fwd := Vector3.FORWARD; var roll := 0.0; var turn := Vector2.ZERO; var airy := false; var len := 2.4; var quick := 2.6; var leapt := 0.0; var amp := .07; var crest := .30; var spin := 0.0
static func dress(n: Node3D, k: String, long: float) -> void:
	var m: Node3D = (load("res://people/%s.glb" % k) as PackedScene).instantiate(); n.add_child(m); var mi: MeshInstance3D = m.find_children("*", "MeshInstance3D", true, false)[0]; var bb := mi.mesh.get_aabb(); m.scale = Vector3.ONE * long / bb.size.z; m.position = -bb.get_center() * m.scale.x
	n.mat = Kit.sm("swimmer"); n.mat.set_shader_parameter("tex", (mi.mesh.surface_get_material(0) as BaseMaterial3D).albedo_texture); n.mat.set_shader_parameter("half_len", bb.size.z * .5); mi.material_override = n.mat; mi.extra_cull_margin = 2.0; n.len = long
func top(p: Vector3) -> float: return Game.sea.height(p.x, p.z)
## leaps so that the arc peaks this high over the water
func leap(h: float) -> void: if not airy: airy = true; vel.y = sqrt(2.0 * 11.0 * h) + 1.0; leapt = 0.0; spin = 0.0
func swim(dt: float) -> void:
	var p := global_position; var s := top(p)
	if airy:
		vel.y -= 11.0 * dt; p += vel * dt; leapt += dt
		if vel.y < 0 and p.y < s - .1: airy = false; splash(p, s, 1.0)
	else:
		var d := want - p; var L := d.length(); var v := d / maxf(L, .01) * pace * clampf(L / 2.5, .25, 1.0); vel = vel.lerp(v, 1 - exp(-dt * quick)); p += vel * dt
		var g := maxf(World.h(p.x, p.z) + .8, -58.0); if p.y < g: p.y = lerpf(p.y, g, 1 - exp(-dt * 6))
		if p.y > s - crest: p.y = lerpf(p.y, s - crest, 1 - exp(-dt * 9))
		if p.y > s - .45 and vel.length() > 4.0 and randf() < dt * 12: Game.fx.put(1, Vector3(p.x, s + .05, p.z) + fwd * len * .3, vel * .35 + Vector3(randf_range(-1, 1), randf_range(1.2, 2.6), randf_range(-1, 1)), randf_range(.05, .11), .03, .5, Color(.92, .99, 1, .9), 10)
		if p.y > s - .75 and vel.length() > 5.0 and randf() < dt * 7: Game.fx.put(9, Vector3(p.x, s + .04, p.z), Vector3.ZERO, .5, 2.2, .7, Color(.95, 1, 1, .5))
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

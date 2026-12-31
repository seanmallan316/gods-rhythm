class_name Moralith extends Node3D
## The Moralith: a head and neck as tall as a church, and three arches of its back far behind.
var head := Node3D.new(); var hm: Array = []; var arcs := []; var up := 0.0; var t := 0.0; var talk := 0.0; var eyes := 0.0
static func skin(n: Node, bend: float) -> Array:
	var o := []; for m in n.find_children("*", "MeshInstance3D", true, false): var q := ShaderMaterial.new(); q.shader = load("res://shaders/dragon.gdshader"); q.set_shader_parameter("tex", (m.mesh.surface_get_material(0) as BaseMaterial3D).albedo_texture); q.set_shader_parameter("bend", bend); m.material_override = q; m.extra_cull_margin = 8.0; o.append(q)
	return o
func _ready() -> void:
	var b: Node3D = (load("res://people/moralith.glb") as PackedScene).instantiate(); head.add_child(b); b.scale = Vector3.ONE * 13.0; b.position.y = 12.2; add_child(head); hm = skin(b, 1.0)
	for q in [[-15.0, -20.0, 10.5, .5], [11.0, -34.0, 9.0, -.35], [-4.0, -52.0, 7.5, .2]]: var a: Node3D = (load("res://people/moralith_arch.glb") as PackedScene).instantiate(); a.scale = Vector3.ONE * q[2]; a.position = Vector3(q[0], 0, q[1]); a.rotation.y = q[3]; add_child(a); skin(a, .15); arcs.append([a, q[2]])
func _process(dt: float) -> void:
	t += dt; head.position.y = lerpf(-30.0, -3.2, up) + sin(t * .55) * .35; head.rotation = Vector3(sin(t * .37) * .025, sin(t * .23) * .05, sin(t * .31) * .02)
	for i in arcs.size(): var a: Node3D = arcs[i][0]; a.position.y = lerpf(-arcs[i][1] * 1.1, arcs[i][1] * .42 + sin(t * .5 - i * .9) * .9, clampf(up * 1.4 - i * .18, 0, 1))
	talk = lerpf(talk, Snd.level(), 1 - exp(-dt * 8)); for m in hm: m.set_shader_parameter("talk", talk); m.set_shader_parameter("eyes", eyes + talk * .8)
	if up > .02 and randf() < dt * 26: var a := randf() * TAU; var p := global_position + Vector3(cos(a) * 4.6, .2, sin(a) * 4.2); Game.fx.splash(p, 1.4 if up < .98 else .7)
	if up > .3 and up < 1.0 and randf() < dt * 60: Game.fx.put(1, global_position + Vector3(randf_range(-4, 4), randf_range(4, 20) * up, randf_range(-3, 3)), Vector3(randf_range(-1, 1), -1, 1), .26, .1, 1.5, Color(.86, .97, 1, .9), 9)

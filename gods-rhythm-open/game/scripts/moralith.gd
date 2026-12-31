class_name Moralith extends Node3D
## The Moralith: a head and neck as tall as a church, and three arches of its back far behind.
var head := Node3D.new(); var hm: Array = []; var arcs := []; var up := 0.0; var t := 0.0; var talk := 0.0; var eyes := 0.0
## the great head speaks: jaws in time with the voice, the head turned to Asa, a mood in every sentence
const MOODS := {"": [.0, .0, .0, .6], "joy": [-.10, .10, .6, 1.2], "laugh": [-.16, .10, .6, 1.5], "sad": [.24, -.05, -.2, .5], "cry": [.28, -.05, -.2, .7], "fear": [-.06, -.35, .5, 1.0], "anger": [.10, .85, -1.0, 1.7], "shout": [-.12, .70, -.6, 2.0], "wonder": [-.10, .25, 1.0, .9], "tender": [.16, .45, .4, .6], "solemn": [.05, .15, -.3, .7], "whisper": [.18, .60, .1, .5], "tease": [.0, .3, .5, 1.0], "firm": [.02, .5, -.6, 1.2], "weak": [.30, -.1, .0, .35]} # head down, reach, brows, liveliness
var feel := [0.0, 0.0, 0.0, .6]; var jaw := 0.0; var nod := Vector4.ZERO; var aim := Vector2.ZERO; var push := 0.0; var beat := 0.0; var blinkt := 3.0; var blink := 0.0; var fixed := -1.0; var tilt := 0.0
func muzzle() -> Vector3: return hbody.global_transform * Vector3(sin(nod.y) * .42, .53 - nod.x * .40, .42 + nod.w * .15)
var hbody: Node3D
static func skin(n: Node, bend: float) -> Array:
	var o := []; for m in n.find_children("*", "MeshInstance3D", true, false): var q := ShaderMaterial.new(); q.shader = load("res://shaders/dragon.gdshader"); q.set_shader_parameter("tex", (m.mesh.surface_get_material(0) as BaseMaterial3D).albedo_texture); q.set_shader_parameter("bend", bend); m.material_override = q; m.extra_cull_margin = 8.0; o.append(q)
	return o
func _ready() -> void:
	var b: Node3D = (load("res://people/moralith.glb") as PackedScene).instantiate(); head.add_child(b); b.scale = Vector3.ONE * 13.0; b.position.y = 12.2; add_child(head); hm = skin(b, 1.0); hbody = b
	for q in [[-15.0, -20.0, 10.5, .5], [11.0, -34.0, 9.0, -.35], [-4.0, -52.0, 7.5, .2]]: var a: Node3D = (load("res://people/moralith_arch.glb") as PackedScene).instantiate(); a.scale = Vector3.ONE * q[2]; a.position = Vector3(q[0], 0, q[1]); a.rotation.y = q[3]; add_child(a); skin(a, .15); arcs.append([a, q[2]])
func _process(dt: float) -> void:
	t += dt; head.position.y = lerpf(-30.0, -3.2, up) + sin(t * .55) * .35; head.rotation = Vector3(sin(t * .37) * .025, sin(t * .23) * .05, sin(t * .31) * .02)
	for i in arcs.size(): var a: Node3D = arcs[i][0]; a.position.y = lerpf(-arcs[i][1] * 1.1, arcs[i][1] * .42 + sin(t * .5 - i * .9) * .9, clampf(up * 1.4 - i * .18, 0, 1))
	var on := Snd.talking("The Moralith"); var mt := Snd.mouth() if on else Vector2.ZERO; var M: Array = MOODS.get(Snd.mood() if on else "", MOODS[""]); for k in 4: feel[k] = lerpf(feel[k], M[k], 1.0 - exp(-dt * (2.4 if on else 1.0)))
	var e: float = feel[3]; if mt.x > push + .32 and beat <= 0.0: beat = .7
	push = lerpf(push, mt.x, 1.0 - exp(-dt * 4.0)); beat = maxf(0.0, beat - dt); var nd := sin((1.0 - beat / .7) * PI) if beat > 0.0 else 0.0; talk = lerpf(talk, mt.x, 1.0 - exp(-dt * 9.0))
	# so large a jaw is never quite still, and never as quick as a man's
	var want := .10 + .05 * sin(t * .9) + talk * (.62 + .22 * minf(e, 1.8)) if on else .07 + .06 * sin(t * .8); if fixed >= 0.0: want = fixed
	jaw = lerpf(jaw, want, 1.0 - exp(-dt * 13.0)); if Game.hero and up > .3: var d := hbody.global_transform.affine_inverse() * (Game.hero.global_position + Vector3(0, 1, 0)); aim = aim.lerp(Vector2(clampf(atan2(d.x, maxf(d.z, .05)), -.75, .75), clampf(atan2(.45 - d.y, maxf(Vector2(d.x, d.z).length(), .3)) * .55, -.1, .62)), 1.0 - exp(-dt * .9))
	tilt = lerpf(tilt, sin(t * .37 + 2.0) * .10 * e, 1.0 - exp(-dt * 1.5)); nod = Vector4(aim.y + feel[0] + nd * .10 * e + sin(t * .53) * .02, aim.x + sin(t * .29) * .05 + (sin(t * 2.1) * .07 * push if feel[2] < -.4 else 0.0), tilt, float(feel[1]) + nd * .22 * e)
	blinkt -= dt; if blinkt < 0.0: blinkt = randf_range(3.0, 7.0); blink = 1.0
	blink = maxf(0.0, blink - dt * 1.9); for m in hm: m.set_shader_parameter("jaw", jaw); m.set_shader_parameter("nod", nod); m.set_shader_parameter("lidd", sin(blink * PI)); m.set_shader_parameter("brow", feel[2]); m.set_shader_parameter("eyes", eyes + talk * .9 + maxf(-float(feel[2]), 0.0) * .5)
	if on and talk > .35 and randf() < dt * 40.0 * talk: var mz := muzzle(); var f := (hbody.global_basis * Vector3(sin(nod.y), -.25 - nod.x, 1.0)).normalized(); Game.fx.put(1, mz + Vector3(randf_range(-.8, .8), randf_range(-.5, .3), 0), f * randf_range(4, 9) + Vector3(randf_range(-1, 1), randf_range(0, 2), 0), .16, .06, 1.1, Color(.86, .97, 1, .85), 9); if randf() < .35: Game.fx.put(0, mz, f * randf_range(2, 5), .5, 2.4, 1.3, Color(.85, .95, 1, .16), 0, 0, 1.2)
	if up > .02 and randf() < dt * 26: var a := randf() * TAU; var p := global_position + Vector3(cos(a) * 4.6, .2, sin(a) * 4.2); Game.fx.splash(p, 1.4 if up < .98 else .7)
	if up > .3 and up < 1.0 and randf() < dt * 60: Game.fx.put(1, global_position + Vector3(randf_range(-4, 4), randf_range(4, 20) * up, randf_range(-3, 3)), Vector3(randf_range(-1, 1), -1, 1), .26, .1, 1.5, Color(.86, .97, 1, .9), 9)

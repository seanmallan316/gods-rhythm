class_name Body extends Node3D
## A person's looks and moves: model, clips, crossfades, what the hands hold.
static var armsm := {}; static var clips := {}; var who := ""; var ap: AnimationPlayer; var sk: Skeleton3D; var model: Node3D; var cur := ""; var mats: Array = []; var hand: BoneAttachment3D; var back: BoneAttachment3D; var held: MeshInstance3D; var tall := 1.7; var flash := 0.0; var glow := Color(0, 0, 0); var head := -1; var gaze := Vector2.ZERO; var gaze_to := Vector2.ZERO; var talk := 0.0; var root0 := 0.0; var grey := 0.0; var veil := 0.0; var veiled := 0.0
static func make(n: String, height: float) -> Body:
	if clips.is_empty(): clips = JSON.parse_string(FileAccess.get_file_as_string("res://people/clips.json"))
	var b := Body.new(); b.who = n; b.tall = height; b.model = (load("res://people/%s.glb" % n) as PackedScene).instantiate(); b.add_child(b.model); b.ap = b.model.find_child("AnimationPlayer"); b.sk = b.model.find_children("*", "Skeleton3D", true, false)[0]; var lo := 9.0; var hi := -9.0
	for m in b.model.find_children("*", "MeshInstance3D", true, false):
		var s: Mesh = m.mesh; var q := ShaderMaterial.new(); q.shader = load("res://shaders/person.gdshader"); var o: BaseMaterial3D = s.surface_get_material(0); q.set_shader_parameter("tex", o.albedo_texture); if n in ["warden", "sentry", "darro", "maestro"]: q.set_shader_parameter("metal", .45 if n == "maestro" else 1.0)
		m.material_override = q; b.mats.append(q); m.extra_cull_margin = 2.0; var a := s.get_aabb(); lo = minf(lo, a.position.y); hi = maxf(hi, a.end.y)
	var k := height / maxf(hi - lo, .01); if k > 20: k *= .01
	b.model.scale = Vector3.ONE * (height / 1.7 if n == "asa" or k > 20 or k <= 0 or absf(hi - lo - 1.7) < .02 else k); for n2 in b.ap.get_animation_list(): var an := b.ap.get_animation(n2); an.loop_mode = Animation.LOOP_LINEAR if clips[n].get(n2, {}).get("loop", 0) else Animation.LOOP_NONE
	b.head = b.sk.find_bone("Head"); b.hand = BoneAttachment3D.new(); b.hand.bone_name = "RightHand"; b.sk.add_child(b.hand); b.back = BoneAttachment3D.new(); b.back.bone_name = "Spine02"; b.sk.add_child(b.back); b.ap.playback_process_mode = AnimationPlayer.ANIMATION_CALLBACK_MODE_PROCESS_PHYSICS; return b
func has(c: String) -> bool: return ap.has_animation(c)
func play(c: String, fade := .18, sp := 1.0, from := -1.0) -> void:
	if not ap.has_animation(c): return
	if cur != c or from >= 0.0: ap.play(c, fade, sp); cur = c; if from >= 0.0: ap.seek(from, false)
	ap.speed_scale = 1.0; if ap.is_playing() or cur == c: ap.play(c, -1, sp)
func at() -> float: return ap.current_animation_position if ap.is_playing() else 99.0
func length(c := "") -> float: return clips[who].get(c if c else cur, {}).get("len", 1.0)
func hold(n: String, onback := false) -> void:
	if held: held.queue_free(); held = null
	if n == "": return
	if armsm.is_empty():
		var s: Node = (load("res://things/arms.glb") as PackedScene).instantiate()
		for q0 in s.find_children("*", "MeshInstance3D", true, false): armsm[str(q0.name)] = q0.mesh
		s.free()
	held = MeshInstance3D.new(); held.mesh = armsm[n]; var q := ShaderMaterial.new(); q.shader = load("res://shaders/person.gdshader"); q.set_shader_parameter("tex", (held.mesh.surface_get_material(0) as BaseMaterial3D).albedo_texture); q.set_shader_parameter("dye", Vector3(1.55, 1.48, 1.40)); q.set_shader_parameter("metal", 1.0); held.material_override = q; var g := 1.0 / sk.global_basis.get_scale().y; var L: float = {"staff": 1.25, "axe": 1.25, "blade": 1.2, "spear": 1.35, "hammer": 1.3}.get(n, 1.2)
	if onback: back.add_child(held); held.transform = Transform3D(Basis.from_euler(Vector3(0, PI, .62)).scaled(Vector3.ONE * g * L), Vector3(.05, .05, -.17) * g)
	else: hand.add_child(held); held.transform = Transform3D(Basis.from_euler(Vector3(PI * .5, 0, 0)).scaled(Vector3.ONE * g * L), Vector3(0, .09, .03) * g)
	held.set_meta("n", n); held.set_meta("b", onback)
func _process(dt: float) -> void:
	flash = maxf(0, flash - dt * 5.0); gaze = gaze.lerp(gaze_to, 1.0 - exp(-dt * 7.0)); for m in mats: m.set_shader_parameter("flash", flash); m.set_shader_parameter("glow", glow); m.set_shader_parameter("grey", grey)
	if veil != veiled: veiled = veil; for m in mats: m.set_shader_parameter("ghost", veil)
	if head >= 0 and gaze.length() > .01: var p := sk.get_bone_pose_rotation(head); sk.set_bone_pose_rotation(head, p * Quaternion.from_euler(Vector3(gaze.y, gaze.x, 0)))
func bone(n: String) -> Vector3: var i := sk.find_bone(n); return sk.global_transform * sk.get_bone_global_pose(i).origin if i >= 0 else global_position

## the shaft of what he holds, from hand to tip, in the world
func blade() -> Array:
	if not held: return []
	var b := held.mesh.get_aabb(); var g := held.global_transform; return [g * Vector3(0, 0, 0), g * Vector3(0, b.end.y * .97, 0)]

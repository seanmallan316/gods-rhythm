class_name Body extends Node3D
## A person's looks and moves: model, clips, crossfades, what the hands hold.
static var armsm := {}; static var clips := {}; var who := ""; var ap: AnimationPlayer; var sk: Skeleton3D; var model: Node3D; var cur := ""; var mats: Array = []; var hand: BoneAttachment3D; var back: BoneAttachment3D; var held: MeshInstance3D; var tall := 1.7; var flash := 0.0; var glow := Color(0, 0, 0); var head := -1; var gaze := Vector2.ZERO; var gaze_to := Vector2.ZERO; var talk := 0.0; var root0 := 0.0; var grey := 0.0; var veil := 0.0; var veiled := 0.0
## the face: whose voice moves it, what it feels. mood -> smile, brows up, worried or angry, lower lids, heavy lids, liveliness, head down
const MOODS := {"": [.0, .0, .0, .0, .0, .0, .0], "joy": [.95, .55, .10, .45, .0, 1.0, -.05], "laugh": [1.0, .35, .15, .95, .28, 1.5, -.10], "sad": [-.75, .10, .95, .10, .26, .45, .20], "cry": [-.95, .15, 1.0, .60, .40, .8, .22], "fear": [-.45, .95, .85, .0, .0, 1.1, .02], "anger": [-.65, -.55, -1.0, .45, .0, 1.35, .10], "shout": [.05, .60, -.35, .0, .0, 1.6, -.08], "wonder": [.40, 1.0, .20, .0, .0, .8, -.10], "tender": [.45, .20, .40, .25, .12, .6, .05], "solemn": [-.12, -.15, -.25, .10, .10, .5, .08], "whisper": [.0, .35, .25, .20, .05, .5, .12], "tease": [.70, .40, -.20, .50, .08, 1.0, .0], "firm": [-.10, -.30, -.60, .20, .0, 1.1, .04], "weak": [-.35, .10, .70, .10, .45, .3, .22]}
static var faces := {}; var fd := {}; var nm := ""; var poser = null; var feel := [0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0]; var mood := ""; var mo := Vector2.ZERO; var clock := randf() * 20.0; var blink := 0.0; var blinkt := randf() * 4.0; var push := 0.0; var beat := 0.0; var chest := -1; var alive := false; var F0 := Transform3D(); var turnh := Vector3.ZERO; var leanc := Vector3.ZERO; var solo := false; var fixed := [] # solo: speaks whatever is spoken (the head beside the words); fixed: for tests
static func make(n: String, height: float) -> Body:
	if clips.is_empty(): clips = JSON.parse_string(FileAccess.get_file_as_string("res://people/clips.json"))
	var b := Body.new(); b.who = n; b.tall = height; b.model = (load("res://people/%s.glb" % n) as PackedScene).instantiate(); b.add_child(b.model); b.ap = b.model.find_child("AnimationPlayer"); b.sk = b.model.find_children("*", "Skeleton3D", true, false)[0]; var lo := 9.0; var hi := -9.0
	for m in b.model.find_children("*", "MeshInstance3D", true, false):
		if str(m.name) == "Dress": var g := ShaderMaterial.new(); g.shader = load("res://shaders/garb.gdshader"); g.set_shader_parameter("tex", load("res://tex/dress_c.webp")); g.set_shader_parameter("nrm", load("res://tex/dress_n.webp")); m.material_override = g; b.mats.append(g); m.extra_cull_margin = 2.0; continue
		var s: Mesh = m.mesh; var q := ShaderMaterial.new(); q.shader = load("res://shaders/person.gdshader"); var o: BaseMaterial3D = s.surface_get_material(0); q.set_shader_parameter("tex", o.albedo_texture); if n in ["warden", "sentry", "darro", "maestro", "brannoc"]: q.set_shader_parameter("metal", .45 if n == "maestro" else 1.0)
		m.material_override = q; b.mats.append(q); b.skins.append(m); m.extra_cull_margin = 2.0; var a := s.get_aabb(); lo = minf(lo, a.position.y); hi = maxf(hi, a.end.y)
	var k := height / maxf(hi - lo, .01); if k > 20: k *= .01
	b.model.scale = Vector3.ONE * (height / 1.7 if n == "asa" or k > 20 or k <= 0 or absf(hi - lo - 1.7) < .02 else k); for n2 in b.ap.get_animation_list(): var an := b.ap.get_animation(n2); an.loop_mode = Animation.LOOP_LINEAR if clips[n].get(n2, {}).get("loop", 0) else Animation.LOOP_NONE
	b.head = b.sk.find_bone("Head"); b.chest = b.sk.find_bone("Spine02"); b.learn_face(); b.ap.mixer_applied.connect(b.bear); b.hand = BoneAttachment3D.new(); b.hand.bone_name = "RightHand"; b.sk.add_child(b.hand); b.back = BoneAttachment3D.new(); b.back.bone_name = "Spine02"; b.sk.add_child(b.back); b.ap.playback_process_mode = AnimationPlayer.ANIMATION_CALLBACK_MODE_PROCESS_PHYSICS; return b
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
		s.free(); s = (load("res://things/tidelance.glb") as PackedScene).instantiate(); armsm["tide"] = (s.find_children("*", "MeshInstance3D", true, false)[0] as MeshInstance3D).mesh; s.free()
	held = MeshInstance3D.new(); held.mesh = armsm[n]; var q := ShaderMaterial.new(); q.shader = load("res://shaders/person.gdshader"); q.set_shader_parameter("tex", (held.mesh.surface_get_material(0) as BaseMaterial3D).albedo_texture if n != "tide" else load("res://tex/tidelance_c.webp")); q.set_shader_parameter("dye", Vector3(1.55, 1.48, 1.40)); q.set_shader_parameter("metal", 1.0); held.material_override = q; var g := 1.0 / sk.global_basis.get_scale().y; var L: float = {"staff": 1.25, "axe": 1.25, "blade": 1.2, "spear": 1.35, "hammer": 1.3}.get(n, 1.2)
	if onback: back.add_child(held); held.transform = Transform3D(Basis.from_euler(Vector3(0, PI, .62)).scaled(Vector3.ONE * g * L), Vector3(.05, .05, -.17) * g)
	else: hand.add_child(held); held.transform = Transform3D(Basis.from_euler(Vector3(PI * .5, 0, 0)).scaled(Vector3.ONE * g * L), Vector3(0, .09, .03) * g)
	held.set_meta("n", n); held.set_meta("b", onback)
func _process(dt: float) -> void:
	flash = maxf(0, flash - dt * 5.0); gaze = gaze.lerp(gaze_to, 1.0 - exp(-dt * 7.0)); for m in mats: m.set_shader_parameter("flash", flash); m.set_shader_parameter("glow", glow); m.set_shader_parameter("grey", grey)
	if veil != veiled: veiled = veil; for m in mats: m.set_shader_parameter("ghost", veil)
	if fd: live(dt)
var crv: Array = []; var A4 := Vector4.ZERO; var B4 := Vector4.ZERO; var skins: Array = []; var whole := false
func learn_face() -> void:
	if faces.is_empty(): faces = JSON.parse_string(FileAccess.get_file_as_string("res://people/faces.json"))
	fd = faces.get(who, {}); if fd.is_empty(): return
	var f: Array = fd.f; F0 = Transform3D(Vector3(f[0], f[1], f[2]), Vector3(f[3], f[4], f[5]), Vector3(f[6], f[7], f[8]), Vector3(f[9], f[10], f[11])); var e: Array = fd.eyes
	crv = fd.crv; var fm := Vector4(fd.map[0], fd.map[1], fd.map[2], 0.0); var ft: Texture2D = load("res://people/face_%s.webp" % who) if ResourceLoader.exists("res://people/face_%s.webp" % who) else null
	for m in mats: m.set_shader_parameter("eyes_", Vector4(e[0], e[1], e[2], e[3])); m.set_shader_parameter("fdat", Vector4(e[4], e[5], fd.brow, fd.chin)); m.set_shader_parameter("lid", Color(fd.lid[0], fd.lid[1], fd.lid[2])); m.set_shader_parameter("lipc", Color(fd.lip[0], fd.lip[1], fd.lip[2])); m.set_shader_parameter("teethc", Color(fd.teeth[0], fd.teeth[1], fd.teeth[2])); m.set_shader_parameter("crv", Vector4(crv[0], crv[1], crv[2], crv[3])); m.set_shader_parameter("crv4", crv[4]); m.set_shader_parameter("ends", Vector2(fd.ends[0], fd.ends[1])); m.set_shader_parameter("facet", ft); m.set_shader_parameter("fmap", fm)
## the head turns to whom he looks at and goes with his words: laid on top of the clip each time the clip has moved him
func bear() -> void:
	if head < 0 or poser: return
	var h := Vector3(gaze.y, gaze.x, 0) + turnh; if h.length() > .004: sk.set_bone_pose_rotation(head, sk.get_bone_pose_rotation(head) * Quaternion.from_euler(h))
	if chest >= 0 and leanc.length() > .004: sk.set_bone_pose_rotation(chest, sk.get_bone_pose_rotation(chest) * Quaternion.from_euler(leanc))
func live(dt: float) -> void:
	clock += dt; var cam := get_viewport().get_camera_3d(); var far_ := cam.global_position.distance_to(global_position) if cam else 99.0
	if far_ > 24.0:
		if alive: alive = false; for m in mats: m.set_shader_parameter("alive", 0.0)
		if whole: whole = false; for s in skins: s.lod_bias = 1.0
		return
	var full_ := far_ < (18.0 if solo or Snd.talking(nm) else 7.0)
	if whole != full_: whole = full_; for s in skins: s.lod_bias = 64.0 if whole else 1.0 # the plainer shapes for far away have no lips
	alive = true; var on := Snd.talking(nm) or (solo and (Snd.voice.playing or Snd.hum > 0.0)); mood = Snd.mood() if on else ""; var M: Array = MOODS.get(mood, MOODS[""]); for i in 7: feel[i] = lerpf(feel[i], M[i], 1.0 - exp(-dt * (6.0 if on else 2.2)))
	var sh := Snd.shape() if on else [Vector4.ZERO, Vector4.ZERO]; var qk := 1.0 if on else 1.0 - exp(-dt * 16.0); A4 = A4.lerp(sh[0], qk); B4 = B4.lerp(sh[1], qk); if A4.x > push + .30 and beat <= 0.0: beat = .34 # exactly what is heard now, without delay
	push = lerpf(push, A4.x, 1.0 - exp(-dt * 5.0)); beat = maxf(0.0, beat - dt); var e: float = feel[5]; var nod := sin(clampf(1.0 - beat / .34, 0, 1) * PI) if beat > 0.0 else 0.0
	turnh = Vector3(feel[6] + nod * .085 * e + (sin(clock * 13.0) * .035 * push if mood == "laugh" else 0.0), sin(clock * 1.3) * .055 * e + (sin(clock * 4.1) * .05 if mood in ["sad", "cry", "anger"] and push > .2 else 0.0), sin(clock * .83 + 1.0) * .060 * e + float(feel[2]) * .035)
	leanc = Vector3(float(feel[6]) * .35 + nod * .035 * e + (sin(clock * 13.0) * .020 if mood == "laugh" else 0.0), sin(clock * .9) * .045 * e, sin(clock * .61) * .025 * e)
	blinkt -= dt; if blinkt < 0.0: blinkt = randf_range(.18, .3) if randf() < .15 else randf_range(1.8, 5.2) * (.7 if e > .9 else 1.0); blink = 1.0
	blink = maxf(0.0, blink - dt * 5.6); var lidk := maxf(sin(minf(blink * 1.25, 1.0) * PI) if blink > 0.0 else 0.0, float(feel[4]))
	if fixed: A4 = fixed[0]; B4 = fixed[1]; feel = MOODS[fixed[2]].duplicate(); lidk = fixed[3]; e = 1.0; nod = 0.0; turnh = Vector3.ZERO; leanc = Vector3.ZERO
	var G: Transform3D = (poser.kept[head] if poser and poser.moved and poser.kept.has(head) else sk.get_bone_global_pose(head)) * F0; var k: float = fd.k; var A := Projection(G); var I := Projection(G.affine_inverse()); var smk := float(feel[0]) * (.62 if float(feel[0]) > 0.0 else .8) * (1.0 - .8 * A4.z) * (1.0 - .6 * A4.w) * (1.0 - .35 * A4.x); var v1 := A4; v1.x *= minf(1.0, k + .1) * (.84 + .16 * minf(e, 1.3)); var clear := smoothstep(17.0, 9.0, far_)
	for m in mats: m.set_shader_parameter("face_m", A); m.set_shader_parameter("face_i", I); m.set_shader_parameter("alive", 1.0); m.set_shader_parameter("va", v1); m.set_shader_parameter("vb", B4); m.set_shader_parameter("smile", smk); m.set_shader_parameter("look_", Vector4(float(feel[1]) + nod * .35, feel[2], feel[3], lidk)); m.set_shader_parameter("fmap", Vector4(fd.map[0], fd.map[1], fd.map[2], clear))
func bone(n: String) -> Vector3: var i := sk.find_bone(n); return sk.global_transform * (poser.kept[i] if poser is Actor and poser.moved and poser.kept.has(i) else sk.get_bone_global_pose(i)).origin if i >= 0 else global_position

## the shaft of what he holds, from hand to tip, in the world
func blade() -> Array:
	if not held: return []
	var b := held.mesh.get_aabb(); var g := held.global_transform; return [g * Vector3(0, 0, 0), g * Vector3(0, b.end.y * .97, 0)]

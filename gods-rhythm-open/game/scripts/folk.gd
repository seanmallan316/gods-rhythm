class_name Folk extends Node3D
## People with something to say.
var id := ""; var nm := ""; var body: Body; var face := 0.0; var home := Vector3.ZERO; var goal := Vector3.ZERO; var wait := 1.0; var walks := 0.0; var idle := "idle"; var talkc := "talk"; var speaking := false; var mark: Node3D; var lines := []; var said := 0; var v := 0.0; var wavet := 0.0; var beast: Beast; var tall := 1.7; var float_ := 0.0; var t := randf() * 9; var hid := false; var feels := ""; var big := 0.0
static func make(i: String, n: String, model: String, h: float, p: Vector3, yaw := 0.0) -> Folk:
	var f := Folk.new(); f.id = i; f.nm = n; f.tall = h; f.position = p; f.home = p; f.goal = p; f.face = yaw
	if model in ["neve", "rimewing", "purr", "darach"]: f.beast = Beast.make(model, h); f.add_child(f.beast)
	else: f.body = Body.make(model, h); f.body.nm = n; f.add_child(f.body)
	f.mark = Node3D.new(); f.add_child(f.mark); var l := Label3D.new(); l.text = "!"; l.font = load("res://ui/fonts/UncialAntiqua-Regular.ttf"); l.font_size = 120; l.pixel_size = .006; l.outline_size = 34; l.modulate = Color(1, .82, .35); l.outline_modulate = Color(.25, .12, .05); l.billboard = BaseMaterial3D.BILLBOARD_ENABLED; l.no_depth_test = false; l.position.y = h + .55; f.mark.add_child(l); f.mark.visible = false; Game.folk[i] = f; return f
func head() -> Vector3: return global_position + Vector3(0, tall * .9, 0)
func _physics_process(dt: float) -> void:
	var p: Vector3 = Game.hero.global_position; var d := global_position.distance_to(p); visible = d < 160 and not hid; if not visible: return
	t += dt; mark.visible = Game.story and Game.story.news(id) and not Game.hero.lock; mark.position.y = sin(t * 3) * .08; if d > 70: return
	wait -= dt; var w := 0.0
	if speaking or d < 3.2 and not Game.hero.lock: var a := atan2(p.x - global_position.x, p.z - global_position.z); face = lerp_angle(face, a, 1 - exp(-dt * 4)); goal = global_position
	elif walks > 0:
		var q := Vector2(goal.x - global_position.x, goal.z - global_position.z)
		if q.length() > .4 and wait < 0: face = lerp_angle(face, atan2(q.x, q.y), 1 - exp(-dt * 5)); w = 1.25
		elif wait < 0 or q.length() <= .4 and w == 0 and wait < -6: goal = home + Vector3(randf_range(-walks, walks), 0, randf_range(-walks, walks)); wait = randf_range(3, 9)
	v = move_toward(v, w, dt * 4); if v > .01: global_position += Vector3(sin(face), 0, cos(face)) * v * dt; global_position.y = lerpf(global_position.y, World.h(global_position.x, global_position.z), 1 - exp(-dt * 10))
	if float_ > 0: position.y = home.y + float_ + sin(t * 1.3) * .12
	if beast: beast.face = face; beast.v = v; beast.global_position = global_position; beast.stage = Snd.level() if speaking else 0.0; beast.says = speaking; beast.look = beast.look.lerp(Vector2(clampf(angle_difference(face, atan2(p.x - global_position.x, p.z - global_position.z)), -1, 1), 0) if d < 12 else Vector2.ZERO, dt * 3); beast.pose(dt); return
	body.rotation.y = face
	if v > .2: body.play("walk", .25, v / 1.42)
	elif speaking:
		var m := body.mood; if m != feels: feels = m; big = 1.9 if m in ["joy", "laugh", "shout"] and body.has("cheer") and Game.story.takes % 2 == 1 and randf() < .6 else 0.0
		big -= dt; body.play("cheer" if big > 0.0 else talkc, .35, {"sad": .7, "cry": .75, "weak": .6, "solemn": .75, "whisper": .7, "tender": .85, "anger": 1.25, "shout": 1.3, "fear": 1.2, "joy": 1.1, "laugh": 1.15}.get(m, 1.0))
	elif wavet > 0: wavet -= dt; body.play("wave" if body.has("wave") else idle, .3)
	else: body.play(idle, .35)
	if d < 9 and d > 3.5 and body.has("wave") and said == 0 and randf() < dt * .3: wavet = 2.4
	body.gaze_to = Vector2(clampf(angle_difference(face, atan2(p.x - global_position.x, p.z - global_position.z)), -.7, .7), clampf((head().y - p.y - 1.5) * .3, -.3, .3)) if d < 7 else Vector2.ZERO
	if speaking and not Game.cam.shot.is_empty(): var cp: Vector3 = Game.cam.global_position; body.gaze_to = Vector2(clampf(angle_difference(face, atan2(cp.x - global_position.x, cp.z - global_position.z)) * .7, -.5, .5), clampf((head().y - cp.y) * .25, -.22, .12)) # half to Asa, half to us, as actors do: so the lips can be read

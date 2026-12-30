extends Node3D
var terrain; var flora; var grass; var sea; var sky; var cam: Cam; var hero: Player; var places; var life; var t := 0.0; var lands := ""; var under := false; var warm := 0
func add(f: String) -> Node3D: var n := Node3D.new(); n.set_script(load("res://scripts/%s.gd" % f)); n.name = f; add_child(n); return n
func _ready() -> void:
	if Shot.has("clipview") or Shot.has("modelview"): add("clipview"); return
	Keys.start(); Kit.start(); Game.main = self; Game.quality = float(Shot.o.get("q", "1" if not OS.has_feature("mobile") else ".5")); terrain = add("terrain"); flora = add("flora"); flora.far = lerpf(.5, 1.0, Game.quality); grass = add("grass"); grass.setup(Game.quality); sea = add("sea"); Game.sea = sea; sky = add("sky"); Game.sky = sky; Game.fx = add("fx"); hero = Player.new(); hero.position = World.on(-150, 1352, .3); add_child(hero); Game.hero = hero; cam = Cam.new(); cam.who = hero; add_child(cam); Game.cam = cam; hero.cam = cam; cam.yaw = PI
	if ResourceLoader.exists("res://scripts/places.gd"): places = add("places")
	life = add("life")
	if ResourceLoader.exists("res://scripts/hud.gd"): var l := CanvasLayer.new(); add_child(l); var h := Control.new(); h.set_script(load("res://scripts/hud.gd")); l.add_child(h); Game.hud = h
	if ResourceLoader.exists("res://scripts/story.gd"): var s := Node.new(); s.set_script(load("res://scripts/story.gd")); add_child(s); Game.story = s
	pixels(float(Shot.o.get("px", "0"))); settle(hero.global_position)
	if Shot.has("play"): await get_tree().process_frame; add("bot")
## how fine the picture is drawn. 0: as fine as the screen. 1: broad pixels
func pixels(k: float) -> void:
	var v := get_viewport()
	if k <= 0: v.scaling_3d_mode = Viewport.SCALING_3D_MODE_BILINEAR; v.scaling_3d_scale = 1.0 if Game.quality > .8 else .75; v.msaa_3d = Viewport.MSAA_2X if Game.quality > .5 else Viewport.MSAA_DISABLED
	else: v.scaling_3d_mode = Viewport.SCALING_3D_MODE_NEAREST; v.msaa_3d = Viewport.MSAA_DISABLED; v.scaling_3d_scale = clampf(lerpf(540, 270, k) / maxf(get_window().size.y, 1), .1, 1.0)
func settle(p: Vector3) -> void: # the ground must be there before he is
	terrain.firm(p, true); cam.at = p + Vector3(0, 1.4, 0); world_at(cam.at + Vector3(0, 1, 0), p, true); warm = 3
func world_at(p: Vector3, h: Vector3, all := false) -> void: RenderingServer.global_shader_parameter_set("cam_at", p); RenderingServer.global_shader_parameter_set("hero", h); terrain.show_at(p); flora.follow(h, all); grass.follow(p.lerp(h, .6)); sea.follow(p)
var slowt := 0.0; var calmt := 0.0; var steps := 0
## if the device cannot keep up, draw a little less
func ease_off(dt: float) -> void:
	if Shot.has("play") or Game.mode != "play" or get_tree().paused: return
	calmt += dt; if calmt < 6: return
	slowt = lerpf(slowt, 1.0 if dt > .040 else 0.0, .02)
	if slowt > .55 and steps < 4:
		steps += 1; slowt = 0; calmt = 0
		match steps:
				1: get_viewport().scaling_3d_scale *= .84
				2: grass.setup(minf(Game.quality, .42)); flora.far *= .8; flora.at = Vector2i(999, 999)
				3: sky.sun.directional_shadow_max_distance = 60.0; get_viewport().scaling_3d_scale *= .84
				4: grass.setup(.3); sky.sun.directional_shadow_mode = DirectionalLight3D.SHADOW_ORTHOGONAL
func _process(dt: float) -> void:
	if not hero: return
	ease_off(dt)
	t += dt; var h := hero.get_global_transform_interpolated().origin; if Game.mode != "title": cam.follow(dt)
	world_at(cam.global_position, h); lands = World.region(h); var s: float = sea.height(cam.global_position.x, cam.global_position.z, sky.storm); var u := cam.global_position.y < s - .02; if u != under: under = u; sky.under = 1.0 if u else 0.0
	sky.step(dt, cam.global_position, lands)
	if under and randf() < dt * 5: Game.fx.bubbles(cam.global_position + Vector3(randf_range(-5, 5), -2, randf_range(-5, 5)), 2)
	if hero.st == "swim" and hero.dep_now() > 1.9 and randf() < dt * 6: Game.fx.bubbles(h + Vector3(0, 1.3, 0), 1)
func _physics_process(_d: float) -> void: if hero: terrain.firm(hero.global_position, false)
func drop(p: Vector3, k: String) -> void: life.pick(k, p)
func thing(k: String, p: Vector3) -> void: var t := Thing.make(k, p); life.add_child(t); t.sleeping = false
## Asa's own room: a small world of its own, far above the sea
var room: Node3D
func home_in() -> void:
	var o := Vector3(-150, 1500, 1330)
	if not room:
		room = Node3D.new(); add_child(room); room.global_position = o; var b := StaticBody3D.new(); b.collision_layer = 8; var c := CollisionShape3D.new(); c.shape = Kit.tri("room"); b.add_child(c); room.add_child(Kit.node("room")); room.add_child(b); var l := OmniLight3D.new(); l.position = Vector3(-1.6, 2.2, 1.0); l.light_color = Color(1, .78, .45); l.omni_range = 9; l.light_energy = 1.6; room.add_child(l); var w := SpotLight3D.new(); w.position = Vector3(4.4, 3.6, -1); w.light_color = Color(1, .92, .75); w.light_energy = 5; w.spot_range = 12; w.spot_angle = 34; room.add_child(w); w.look_at(o + Vector3(-1.6, .3, -1.2))
	Game.inside = true; hero.velocity = Vector3.ZERO; hero.global_position = o + Vector3(-2.15, .62, -1.75); hero.face = 0.0; hero.reset_physics_interpolation(); hero.visible = true; cam.yaw = .5; cam.pitch = .5; cam.zoom = .8; life.quest["door"] = {"p": o + Vector3(0, 0, 2.75), "r": 1.4, "label": "Go outside", "f": go_out, "up": 2.0}
func go_out() -> void: Snd.play("sfx_door_wood", 0); hero.lock = true; Game.hud.fade(1); await get_tree().create_timer(.7).timeout; Game.inside = false; life.quest.erase("door"); hero.lock = false; var h: Vector3 = World.places.home; Game.put_hero(World.on(h.x, h.z + 14, .3)); hero.face = PI; cam.yaw = 0; cam.pitch = .16; cam.zoom = 1; Game.hud.fade(0); Game.keep()

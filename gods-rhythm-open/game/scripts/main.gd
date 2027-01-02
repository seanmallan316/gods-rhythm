extends Node3D
var terrain; var press: Press; var wall: Blast; var sanct: Sanctuary; var road: Road; var king: Kingdom; var lumber: Lumber; var pits: Pits; var reef: Reef; var gusts: Gusts; var finale: Finale; var watch: Watch; var brother: Brother; var sunk := false; var fauna; var flora; var grass; var sea; var sky; var cam: Cam; var hero: Player; var places; var life; var shafts; var held := []; var keepers := []; var t := 0.0; var lands := ""; var under := false; var warm := 0
func add(f: String) -> Node3D: var n := Node3D.new(); n.set_script(load("res://scripts/%s.gd" % f)); n.name = f; add_child(n); return n
func _ready() -> void:
	if Shot.has("clipview") or Shot.has("modelview"): add("clipview"); return
	Keys.start(); Kit.start(); Game.main = self; Game.quality = float(Shot.o.get("q", "1" if not OS.has_feature("mobile") else ".5")); terrain = add("terrain"); flora = add("flora"); flora.far = lerpf(.5, 1.0, Game.quality); grass = add("grass"); grass.setup(Game.quality); grown = Game.quality; sea = add("sea"); Game.sea = sea; sky = add("sky"); Game.sky = sky; shafts = add("shafts"); press = Press.new(); add_child(press); wall = Blast.new(); add_child(wall); Game.fx = add("fx"); hero = Player.new(); hero.position = World.on(-150, 1352, .3); add_child(hero); Game.hero = hero; cam = Cam.new(); cam.who = hero; add_child(cam); Game.cam = cam; hero.cam = cam; cam.yaw = PI
	if ResourceLoader.exists("res://scripts/places.gd"): places = add("places")
	for q in Sanctuary.room(): places.cleared.append(q); places.plots.append(q)
	flora.make_room(places.room_for())
	life = add("life"); rooms = add("rooms"); pod = add("pod"); wilds = add("wilds"); guide = add("guide"); fauna = add("fauna"); wrath = add("wrath"); road = Road.new(); add_child(road); sanct = Sanctuary.new(); add_child(sanct); king = Kingdom.new(); add_child(king); lumber = Lumber.new(); add_child(lumber); pits = Pits.new(); add_child(pits); reef = Reef.new(); add_child(reef); gusts = Gusts.new(); add_child(gusts); finale = Finale.new(); add_child(finale); watch = Watch.new(); add_child(watch); add_child(Bond.new()); brother = Brother.new(); add_child(brother); Gate.warm(self)
	if ResourceLoader.exists("res://scripts/hud.gd"): var l := CanvasLayer.new(); add_child(l); var h := Control.new(); h.set_script(load("res://scripts/hud.gd")); l.add_child(h); Game.hud = h
	if ResourceLoader.exists("res://scripts/story.gd"): var s := Node.new(); s.set_script(load("res://scripts/story.gd")); add_child(s); Game.story = s
	for k in ["husk", "sentry", "warden", "maestro", "wisp", "rowan", "elsie", "davin", "alaric", "keeper", "songbird", "gladfin"]: ResourceLoader.load_threaded_request("res://people/%s.glb" % k); held.append("res://people/%s.glb" % k)
	pixels(float(Shot.o.get("px", "0"))); settle(hero.global_position)
	if Shot.has("play"): await get_tree().process_frame; add("bot")
## how fine the picture is drawn. 0: as fine as the screen. 1: broad pixels
var fine := 0.0; var close_ := false
## while somebody speaks the face fills the picture: soft edges then, whatever the phone draws otherwise
func near_faces(on: bool) -> void:
	if on != close_: close_ = on; pixels(fine)
func pixels(k: float) -> void:
	fine = k; var v := get_viewport(); var e: float = [1.0, .86, .80, .72, .62, .52][relief]
	if k <= 0: v.scaling_3d_mode = Viewport.SCALING_3D_MODE_BILINEAR; v.scaling_3d_scale = minf(1.0, (1.0 if Game.quality > .8 else .75) * e * (1.2 if close_ else 1.0)); v.msaa_3d = Viewport.MSAA_4X if close_ else Viewport.MSAA_2X if Game.quality > .5 and relief < 2 else Viewport.MSAA_DISABLED
	else: v.scaling_3d_mode = Viewport.SCALING_3D_MODE_NEAREST; v.msaa_3d = Viewport.MSAA_DISABLED; v.scaling_3d_scale = clampf(lerpf(540, 270, k) / maxf(get_window().size.y, 1), .1, 1.0)
func settle(p: Vector3) -> void: # the ground must be there before he is
	terrain.firm(p, true); cam.at = p + Vector3(0, 1.4, 0); world_at(cam.at + Vector3(0, 1, 0), p, true); warm = 3
## the eye goes somewhere far off for a moment (finale.gd)
func settle_eye(p: Vector3) -> void: terrain.show_at(p); world_at(p, p, true)
func world_at(p: Vector3, h: Vector3, all := false) -> void: RenderingServer.global_shader_parameter_set("cam_at", p); RenderingServer.global_shader_parameter_set("hero", h); terrain.show_at(p); flora.follow(h, all); grass.follow(p.lerp(h, .6), all); (road.follow(h, all) if road else null); (shafts.follow(h) if shafts else null); sea.follow(p)
var slowt := 0.0; var calmt := 0.0; var relief := 0; var grown := 1.0
## how much is left out so that the picture runs smoothly. 0: nothing. 5: whatever can be spared
func ease_to(n: int) -> void:
	n = clampi(n, 0, 5); relief = n; for m in [Kit.solid, Kit.slim, Kit.wood, Kit.wood_s]: m.set_shader_parameter("eye", 1.0 if n < 2 else 0.0)
	var q: float = [Game.quality, Game.quality, minf(Game.quality, .42), .36, .30, .30][n]
	if absf(q - grown) > .01: grown = q; grass.setup(q)
	var fr: float = lerpf(.5, 1.0, Game.quality) * [1.0, 1.0, .85, .75, .65, .55][n]; if absf(fr - flora.far) > .01: flora.far = fr; flora.at = Vector2i(999, 999)
	sky.sun.directional_shadow_max_distance = [130.0, 120.0, 100.0, 62.0, 55.0, 40.0][n]; sky.sun.directional_shadow_mode = DirectionalLight3D.SHADOW_PARALLEL_2_SPLITS if n < 4 else DirectionalLight3D.SHADOW_ORTHOGONAL
	Game.quality_rays = 1.0 if n < 5 else 0.0; sky.blurk = 1.0 if n < 3 else 0.0; for m in Game.water_mats(): if m: m.shader = load("res://shaders/water.gdshader" if n < 3 else "res://shaders/water_plain.gdshader")
	for i in sky.sw.size(): sky.sw[i].multimesh.visible_instance_count = -1 if n < 2 else int(sky.sw[i].multimesh.instance_count * [.7, .5, .35, .2][n - 2])
	pixels(fine)
## if the device cannot keep up, draw a little less
func ease_off(dt: float) -> void:
	if Shot.has("play") or Game.mode != "play" or get_tree().paused: return
	calmt += dt; if calmt < 5: return
	slowt = lerpf(slowt, 1.0 if dt > .034 else 0.0, .02)
	if slowt > .55 and relief < 5: slowt = 0; calmt = 0; ease_to(relief + 1); Game.hud.setv.detail = 1.0 - relief / 5.0
func _process(dt: float) -> void:
	if not hero: return
	ease_off(dt)
	if held and ResourceLoader.load_threaded_get_status(held[0]) == ResourceLoader.THREAD_LOAD_LOADED: keepers.append(ResourceLoader.load_threaded_get(held.pop_front()))
	t += dt; var h = hero.get_global_transform_interpolated().origin; if Game.mode != "title": cam.follow(dt)
	world_at(cam.global_position, h); lands = World.region(h); var s: float = Game.sea_at(cam.global_position); var u := cam.global_position.y < s - .02; sunk = not u and king != null and king.held(cam.global_position); sky.sunk = sunk; if u != under: under = u; sky.under = 1.0 if u else 0.0
	sky.step(dt, cam.global_position, lands)
	gusts.step(dt, h)
	reef.step(dt, cam.global_position, h, under, hero.st == "swim")
	if under and randf() < dt * 4: Game.fx.bubbles(cam.global_position - cam.global_basis.z * randf_range(5, 11) + Vector3(randf_range(-5, 5), -2, randf_range(-5, 5)), 2)
	if hero.st == "swim" and hero.dep_now() > 1.9 and randf() < dt * 6: Game.fx.bubbles(h + Vector3(0, 1.3, 0), 1)
func _physics_process(_d: float) -> void: if hero: terrain.firm(hero.global_position, false)
func drop(p: Vector3, k: String) -> void: life.pick(k, p)
func thing(k: String, p: Vector3) -> void: var t := Thing.make(k, p); life.add_child(t); t.sleeping = false
## the insides of things
var rooms; var pod; var wilds; var guide; var wrath; var room: Node3D
func home_in() -> void: rooms.enter({"id": "asa", "key": "home", "p": Vector3.INF, "face": 0.0}, true)
func go_out() -> void: rooms.leave()

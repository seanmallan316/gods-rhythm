extends Control
## Everything drawn on top: life, wind, compass, speech, map, menus, and fingers.
const NC := [Color("f0504a"), Color("ffc83c"), Color("4d9ef8"), Color("5cdb73")]; const NL := "ATCG"; const GOLD := Color("f6d27a"); const INK := Color("1f1008"); const SHADE := Color(.05, .03, .08, .85)
var U: Texture2D; var MD: Texture2D; var ua: Dictionary; var ma: Dictionary; var chart: Texture2D; var cm: ChartMap; var arms_i: Texture2D; var fc: Font; var fb: Font; var fu: Font; var t := 0.0; var pl := {}
var dn := ""; var dx := ""; var dc := 0.0; var dk := 0.0; var toastx := ""; var toastt := 0.0; var card := []; var cardt := 0.0; var menu := ""; var mt := 0.0; var sel := 0; var btn := []; var fadev := 1.0; var fade_to := 0.0; var reg := ""; var regt := 9.0; var regs := {}; var hx := false; var hist := ""; var hxt := 0.0; var ask := {}; var notes := []; var life := 12.0; var goalt := 9.0
var fingers := {}; var stick_id := -1; var stick0 := Vector2.ZERO; var stickv := Vector2.ZERO; var tb := {}; var mapz := 1.15; var mapo := Vector2.ZERO; var map_from := ""; var shr := ""; var cred := 0.0; var setv := {"pixel": 0.0, "music": .7, "sound": .9, "voice": 1.0, "look": .5, "flip": 0.0, "fly": 0.0, "thread": 1.0, "rich": .55, "detail": 1.0}; var orbit := 0.0; var mouse_on := false; var hov := ""; var drag_look := -1; var pinch := 0.0; var tab := "tasks"; var sure := false; var row := ""; var holdt := 0.0
func safe() -> void:
	var a := DisplayServer.get_display_safe_area()
	var w := DisplayServer.window_get_size()
	if OS.has_feature("mobile") and a.size.x > 0 and w.x > 0: var k := get_viewport().get_visible_rect().size.x / w.x; offset_left = clampf(a.position.x * k, 0, 90); offset_right = -clampf((w.x - a.end.x) * k, 0, 90)
func _ready() -> void:
	Input.joy_connection_changed.connect(func(_d, on): if not on and Keys.mode == "pad" and menu == "" and Game.mode == "play" and not Game.hero.lock: open_menu("pause"))
	set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT); mouse_filter = Control.MOUSE_FILTER_IGNORE; process_mode = Node.PROCESS_MODE_ALWAYS; U = load("res://ui/ui.png"); DT = load("res://ui/dots.png"); PT = load("res://ui/paper.png"); texture_repeat = CanvasItem.TEXTURE_REPEAT_ENABLED; MD = load("res://ui/medals.png"); ua = JSON.parse_string(FileAccess.get_file_as_string("res://ui/ui.json")); ma = JSON.parse_string(FileAccess.get_file_as_string("res://ui/medals.json")); chart = load("res://tex/chart/chart.webp"); cm = ChartMap.new(self); arms_i = load("res://tex/arms_i.webp"); fc = FontVariation.new(); fc.base_font = load("res://ui/fonts/Quill.ttf"); fb = load("res://ui/fonts/QuillText.ttf"); var vm := ShaderMaterial.new(); vm.shader = load("res://shaders/vellum.gdshader"); vm.set_shader_parameter("hide", load("res://ui/hide.webp")); vm.set_shader_parameter("vellum", load("res://ui/vellum.webp")); vm.set_shader_parameter("nz", load("res://tex/noise.png")); IK = load("res://ui/ink.webp"); vm.set_shader_parameter("ink", IK); material = vm; OR = load("res://ui/orn.png"); oa = JSON.parse_string(FileAccess.get_file_as_string("res://ui/orn.json")); fu = load("res://ui/fonts/Quill.ttf"); texture_filter = CanvasItem.TEXTURE_FILTER_LINEAR_WITH_MIPMAPS
	setv.rich = Game.quality; var f := FileAccess.open("user://settings.json", FileAccess.READ); if f: var d = JSON.parse_string(f.get_as_text()); if d is Dictionary: setv.merge(d, true)
	apply()
	if not Shot.has("play") and not Shot.has("shots"): menu = "title"
	else: fadev = 0
func apply() -> void: Snd.vol.music = setv.music; Snd.vol.sound = setv.sound; Snd.vol.voice = setv.voice; Game.cam.sens = lerpf(.4, 2.0, setv.look); Game.cam.flip = setv.flip > .5; Game.main.ease_to(roundi((1.0 - setv.detail) * 5.0)); Game.main.pixels(setv.pixel if not Shot.has("px") else float(Shot.o.px))
func store() -> void: var f := FileAccess.open("user://settings.json", FileAccess.WRITE); f.store_string(JSON.stringify(setv)); apply()
# ---------------------------------------------------------------- pens
var DT: Texture2D; var PT: Texture2D
func disc(c: Vector2, r: float, m: Color) -> void: draw_texture_rect_region(DT, Rect2(c - Vector2(r, r), Vector2(r, r) * 2), Rect2(0, 0, 128, 128), m)
func arc(c: Vector2, r: float, a: float, b: float, n: int, m: Color, w := 2.0, _aa := false) -> void:
	var k := maxi(3, int(ceil(n * absf(b - a) / TAU))); var p := c + Vector2.from_angle(a) * r
	for i in k: var q := c + Vector2.from_angle(lerpf(a, b, (i + 1.0) / k)) * r; draw_line(p, q + (q - p) * .08, m, w); p = q
func poly(P: PackedVector2Array, m: Color, w := 2.0, _aa := false) -> void: for i in P.size() - 1: draw_line(P[i], P[i + 1] + (P[i + 1] - P[i]).normalized() * w * .2, m, w)
func wedge(P: PackedVector2Array, m: Color) -> void: draw_primitive(P, PackedColorArray([m]), PackedVector2Array())
func img(n: String, c: Vector2, s := 1.0, m := Color.WHITE, r := 0.0) -> void:
	var a = ma.get(n); var T := MD; if a == null: a = ua.get(n); T = U
	if a == null: return
	var z := Vector2(a[2], a[3]) * s; draw_set_transform(c, r, Vector2.ONE); draw_texture_rect_region(T, Rect2(-z * .5, z), Rect2(a[0], a[1], a[2], a[3]), m); draw_set_transform(Vector2.ZERO)
func txt(x: String, p: Vector2, sz: int, c: Color, f: Font = null, al := 0, out := 4) -> void:
	if f == null: f = fb
	var w := f.get_string_size(x, HORIZONTAL_ALIGNMENT_LEFT, -1, sz).x; var q := p - Vector2(w * .5 * al, 0); if out: draw_string_outline(f, q, x, HORIZONTAL_ALIGNMENT_LEFT, -1, sz, out, Color(SHADE, SHADE.a * c.a))
	if not out and c.get_luminance() < .45 and sz < 40: draw_string_outline(f, q, x, HORIZONTAL_ALIGNMENT_LEFT, -1, sz, 4, Color(.34, .16, .05, c.a * .20)); draw_string_outline(f, q, x, HORIZONTAL_ALIGNMENT_LEFT, -1, sz, 1, Color(c, c.a * .6)) # ink has run into the fibres a little
	draw_string(f, q, x, HORIZONTAL_ALIGNMENT_LEFT, -1, sz, c)
const INKB := Color(.10, .045, .03)
func wid(x: String, sz: int, f: Font) -> float: return f.get_string_size(x, HORIZONTAL_ALIGNMENT_LEFT, -1, sz).x
## a piece of leather (1 board, 3 strap, 4 strap aglow, 5 round, 6 round aglow) or of parchment (2 torn sheet, 7 scroll): shaders/vellum.gdshader
var OR: Texture2D; var IK: Texture2D; var oa := {}
func blot(c: Vector2, z: float, i: int, m: Color, rot := 0.0) -> void: draw_set_transform(c, rot, Vector2.ONE); draw_texture_rect_region(IK, Rect2(-z * .5, -z * .5, z, z), Rect2((i % 3) * 320, (i / 3) * 320, 320, 320), m); draw_set_transform(Vector2.ZERO) # a splash of ink
func skin(k: int, r: Rect2, a := 1.0, seed_ := -1.0) -> void:
	if a < .01 or r.size.x < 4 or r.size.y < 4: return
	var g := 30.0; var c := Color(r.size.x / 4096.0, r.size.y / 4096.0, seed_ if seed_ >= 0.0 else fposmod(snappedf(r.size.x, 40.0) * .0137 + snappedf(r.position.y, 40.0) * .0071, .97), a).linear_to_srgb(); var o := Vector2(k * 10000.0 + 2000.0 - g, 2000.0 - g); var z := r.size + Vector2(g, g) * 2.0; var p := r.position - Vector2(g, g)
	draw_polygon(PackedVector2Array([p, p + Vector2(z.x, 0), p + z, p + Vector2(0, z.y)]), PackedColorArray([c, c, c, c]), PackedVector2Array([o, o + Vector2(z.x, 0), o + z, o + Vector2(0, z.y)]))
func orn(n: String, c: Vector2, s := 1.0, a := 1.0, rot := 0.0, flip := Vector2.ONE) -> void: var q: Array = oa[n]; var z := Vector2(q[2], q[3]) * s; draw_set_transform(c, rot, flip); draw_texture_rect_region(OR, Rect2(-z * .5, z), Rect2(q[0], q[1], q[2], q[3]), Color(1, 1, 1, a)); draw_set_transform(Vector2.ZERO)
func corners(r: Rect2, s: float, a := 1.0) -> void:
	var z := Vector2(oa.corner[2], oa.corner[3]) * s * .5 - Vector2(7, 7) * s * 2.0
	orn("corner", Vector2(r.end.x - z.x, r.position.y + z.y), s, a); orn("corner", r.position + z, s, a, 0.0, Vector2(-1, 1)); orn("corner", r.end - z, s, a, 0.0, Vector2(1, -1)); orn("corner", Vector2(r.position.x + z.x, r.end.y - z.y), s, a, 0.0, Vector2(-1, -1))
func board(r: Rect2, a := 1.0) -> void: skin(3 if r.size.y < 74 else 1, r, a)
func panel(r: Rect2, a := 1.0) -> void: skin(2, r, a)
func book(r: Rect2, a := 1.0) -> void: # the open journal: a leather cover with bronze on its corners, and the sheet that lies in it
	skin(1, r.grow(26), a); corners(r.grow(26), .74, a); skin(2, r.grow(-4), a)
func plank(r: Rect2, lit := 0.0) -> void: skin(4 if lit > .3 else 3, r)
func pulse(k: String) -> void: pl[k] = 1.0
func arm_icon(k: String, c: Vector2, s: float) -> void: var i := ["staff", "axe", "blade", "spear", "hammer", "tide"].find(k); if i >= 0: draw_texture_rect_region(arms_i, Rect2(c - Vector2(s, s) * .5, Vector2(s, s)), Rect2(i * 192, 0, 192, 192))
func strand(p: Vector2, w: float, n: int, on: float, amp := 11.0) -> void: # life as a stretch of Helix: two strings of beads that turn round each other, clasped in gold
	var K := .052; var T := t * 1.5; draw_texture_rect_region(DT, Rect2(p.x - 26, p.y - amp * 2.3, w + 52, amp * 4.6), Rect2(0, 0, 128, 128), Color(.02, .02, .06, .42))
	for i in n:
		var x := p.x + (i + .5) / n * w; var s := sin(x * K + T); var a := absf(s) * amp; var c: Color = NC[i % 4] if on - i > .5 else Color(.20, .21, .30); var th := clampf(w / n * .46, 3.0, 6.0) * (.72 + .28 * absf(s)); var lit := .62 + .38 * absf(s)
		draw_line(Vector2(x, p.y - a), Vector2(x, p.y + a), Color(.03, .02, .07), th + 2.6); draw_line(Vector2(x, p.y - a), Vector2(x, p.y + a), c * Color(lit, lit, lit), th); if on - i > .5: draw_line(Vector2(x - th * .22, p.y - a), Vector2(x - th * .22, p.y + a), Color(1, 1, 1, .34 * lit), th * .28)
	var m := int(w / 6.4)
	for back in [true, false]:
		for i in m + 1:
			for k in 2:
				var x := p.x + i * w / m; var z := cos(x * K + T + k * PI); if (z < 0.0) != back: continue
				var y := p.y + sin(x * K + T + k * PI) * amp; var r := 3.5 + z * 1.0; var b := .60 + .40 * (z * .5 + .5); var c := Color(.98, .74, .30) if k else Color(.42, .70, 1.0); disc(Vector2(x, y), r + 1.5, Color(.04, .02, .05)); disc(Vector2(x, y), r, Color(c.r * b, c.g * b, c.b * b)); disc(Vector2(x - r * .30, y - r * .34), r * .36, Color(1, 1, 1, .75 * b))
	img("capL", Vector2(p.x - 11, p.y), 1.42); img("capR", Vector2(p.x + w + 11, p.y), 1.42)
func hot(id: String, r: Rect2) -> bool: btn.append([id, r]); return hov == id or btn.size() - 1 == sel and Keys.mode != "touch" and not mouse_on
# ---------------------------------------------------------------- calls from the tale
var toast_in := 0.0
func scroll(top: Vector2, z: Vector2, open: float, a := 1.0) -> void: var w := lerpf(46.0, z.x, 1.0 - pow(1.0 - open, 3.0)); skin(7, Rect2(top.x - w * .5, top.y, w, z.y), a, .37)
func toast(x: String, s := 4.0) -> void:
	if toastt <= 0.0: toast_in = 0.0
	toastx = Keys.say(x); toastt = maxf(s, 1.6 + toastx.length() * .062); Snd.play("ui_sail", -10)
func found(a: String, b: String, ic: String, tn := "") -> void: card.append([a, Keys.say(b), ic, tn]); if card.size() == 1: cardt = 0; Snd.play("ui_unfold", -4)
var dface := ""; var idle := 0.0
func speak(n: String, x: String, pic := "") -> void: dface = pic if pic else n; dn = n; dx = x; dc = 0
func typed() -> bool: return dc >= dx.length()
func type_all() -> void: dc = dx.length()
func goal() -> void: goalt = 0
func sign_(x: String) -> void: reg = x; regt = -.4
func fade(v: float) -> void: fade_to = v
func credits() -> void: cred = .01
func rest(s: Array) -> void: toast("Rested, and full of life. The map brings you back to any lit shrine."); shr = s[0]
func ask_stone(n: Array, f: Callable) -> void: if ask.is_empty(): ask = {"n": n, "i": 0, "t": 1.2, "f": f, "k": -1}
# ---------------------------------------------------------------- the running of it
func _process(dt: float) -> void:
	t += dt; mt += dt; var h: Player = Game.hero; if not h: return
	fadev = move_toward(fadev, fade_to, dt * 1.6); dk = move_toward(dk, 1.0 if dx else 0.0, dt * 5); if dx: dc += dt * 44
	# words never stay when nobody says them any more, whoever forgot to take them away
	idle = idle + dt if dx and typed() and not Snd.voice.playing and Snd.hum <= 0.0 and not Game.story.busy and not is_instance_valid(Film.now) else 0.0; if idle > 2.2: idle = 0.0; speak("", ""); Game.main.near_faces(false)
	toastt -= dt if not card and not Game.cam.shot else 0.0; cardt += dt if not hview and film < .3 else 0.0; goalt += dt; for k in pl.keys(): pl[k] = maxf(0, pl[k] - dt * 2.5)
	life = lerpf(life, h.hp, 1 - exp(-dt * 7)); if card and cardt > card_time() and not menu: card.pop_front(); cardt = 0; if card: Snd.play("ui_unfold", -6)
	if Input.get_vector("left", "right", "up", "down").length() > .3 and Input.get_connected_joypads().size() and absf(Input.get_joy_axis(0, JOY_AXIS_LEFT_X)) + absf(Input.get_joy_axis(0, JOY_AXIS_LEFT_Y)) > .3: Keys.mode = "pad"
	if menu: menus(dt)
	else: play(dt, h)
	orbit += dt; if menu == "title": title_cam(dt)
	queue_redraw()
func play(dt: float, h: Player) -> void:
	if Game.mode != "play": return
	var r: String = Game.main.lands if not Game.inside else reg; if r != reg: reg = r; regt = -1.2; if regs.get(r, -999.0) > t - 240: regt = 9
	regt += dt; if regt > 0 and regt < .1: regs[reg] = t
	if not h.lock and Keys.hit("pause"): Keys.eat("pause"); open_menu("pause"); return
	if not h.lock and Keys.hit("map"): Keys.eat("map"); open_menu("map"); return
	if ask and ask.k >= 0 and Keys.stick.length() > .7: ask["away"] = ask.get("away", 0.0) + dt; if ask.away > .5: ask = {}; ask_rest = 5.0; Keys.touch.erase("helix")
	ask_rest -= dt; var want: bool = Game.flag("helix") and (Keys.held("helix") or not fin.is_empty() or ask and ask.k >= 0) and not h.gone and h.st in ["ground", "swim"] and Game.story and not Game.story.busy or not Game.main.finale.tune.is_empty(); if want != hx: hx = want; h.lock = hx; all_songs = false; if hx: hist = ""; wanted_song()
	if not hx: auto = {}
	if auto: auto.t -= dt; if auto.t < 0: auto.t = .24; auto.i += 1; note(NL.find(Game.story.SONGS[auto.k][1][auto.i - 1])); if auto and auto.i >= 6: auto = {}
	if fin: finish(dt)
	near_shot(h, dt)
	if hx:
		hxt += dt; h.velocity = Vector3.ZERO
		if not hview: h.body.play("cast", .3, .15, .9)
		for i in 4: if Keys.hit("n%d" % i): Keys.eat("n%d" % i); wait_n.append(i)
		if wait_n and (not hview or h.helix.ready_()): note(wait_n.pop_front())
		if Keys.hit("spark") and follow and ask.is_empty(): Keys.eat("spark"); press_song("@auto")
		var dl := Input.is_action_just_pressed("m_left") or Input.is_action_just_pressed("m_up"); var dr := Input.is_action_just_pressed("m_right") or Input.is_action_just_pressed("m_down")
		for q in [[KEY_LEFT, -1], [KEY_UP, -1], [KEY_RIGHT, 1], [KEY_DOWN, 1]]:
			var kd := Input.is_physical_key_pressed(q[0]); var new_: bool = kd and not akey.get(q[0], false)
			dl = dl or new_ and q[1] < 0; dr = dr or new_ and q[1] > 0
			akey[q[0]] = kd
		if dl or dr: pick_song(-1 if dl else 1)
		if h.helix and fin.is_empty(): var T := tune(); h.helix.next = T[0][T[1]] if T[0] and T[1] < T[0].size() and (ask.is_empty() or ask.k >= 0) else -1
	else: wait_n.clear()
	if Keys.touch.get("helix", false) and h.st not in ["ground", "swim"]: Keys.touch.erase("helix")
	for n in notes: n[1] += dt
	notes = notes.filter(func(n): return n[1] < 1.4)
	if ask and fin.is_empty(): asked(dt)
	elif ask_rest < 0 and Game.flag("helix") and not Game.flag("stone") and h.global_position.distance_to(World.places.stone) < 9 and not Game.flag("stone"): ask_stone([0, 3, 1], func(): Game.story.stone_sung())
	audio(h)
var fin := []; var akey := {}; var hview := false; var wait_n := []; var hmin := 0.0
## the last note may ring before anything happens
func finish(dt: float) -> void:
	fin[0] -= dt; if fin[0] > 0: return
	var f: Callable = fin[1]; if fin.size() > 2 and follow == fin[2]: follow = ""
	fin = []; ask = {}; auto = {}; hist = ""; all_songs = false; hx = false; Game.hero.lock = false; Keys.touch.erase("helix"); f.call()
## he plays, and we look at his hands. Where there is room before him the eye comes near; in the water and in a corner it stays where it is
func near_shot(h: Player, dt: float) -> void:
	hmin = maxf(0.0, hmin - dt)
	if hx and not hview and h.st == "ground" and h.is_on_floor() and (not Game.cam.shot) and not h.carry:
		if h.helix == null: h.helix = HelixPlay.new(h.body); h.poser.play = h.helix
		var f := room_before(h); hview = true; h.face = f[0]; h.body.rotation.y = f[0]; h.lastface = f[0]; h.helix.far_ = f[1]; h.velocity = Vector3.ZERO; h.helix.open(); var s: Array = h.helix.shot(); Game.cam.position = s[0]; Game.cam.look_at(s[1]); Game.cam.fov = s[3]; hmin = .5
	if hview:
		h.lock = true; h.velocity.x = 0; h.velocity.z = 0; h.body.play("breathe", .25)
		if not hx and hmin <= 0.0: h.helix.close_()
		if h.helix.on <= 0.0 or not hx and h.helix.u < .30: hview = false; Game.cam.shot = []; h.lock = hx or Game.story.busy; h.helix.close_()
		elif not Game.main.finale.cut: Game.cam.shot = h.helix.shot()
## the way he looks where the most room is, as near to where he looks already as can be, and how far off the eye may stand
func room_before(h: Player) -> Array:
	var sp = h.get_world_3d().direct_space_state; var o = h.global_position + Vector3(0, 1.1, 0); var best := [h.face, .30]
	for k in [0.0, .4, -.4, .8, -.8, 1.3, -1.3, 1.9, -1.9, 2.5, -2.5, PI]:
		var a: float = h.face + k; var L := 9.0
		for d in [Vector2(0, .1), Vector2(.22, .1), Vector2(-.22, .1), Vector2(0, -.35)]: var v := Basis(Vector3.UP, a) * Vector3(d.x, d.y, 1.4); var q := PhysicsRayQueryParameters3D.create(o + Basis(Vector3.UP, a) * Vector3(d.x, 0, 0), o + v, 1 | 2 | 8 | 16); q.exclude = [h.get_rid()]; var r = sp.intersect_ray(q); if r: L = minf(L, o.distance_to(r.position))
		if L > 1.35: return [a, .66]
		if L - .55 > best[1]: best = [a, clampf(L - .55, .36, .66)]
	return best
func note(i: int) -> void:
	if fin: return
	if hview: Game.hero.helix.note(i)
	if Game.main.finale.tune: Snd.note(i); notes.append([i, 0.0]); Game.main.finale.note(i); return
	Snd.note(i); hist = (hist + NL[i]).right(6); notes.append([i, 0.0])
	if not hview: Game.fx.sparks(Game.hero.global_position + Vector3(0, 1.6, 0), 4, NC[i], .7)
	if ask and ask.k >= 0:
		if i == PAIR[ask.n[ask.k]]:
			ask.k += 1; if ask.k >= ask.n.size(): fin = [.60, ask.f]; return
		else: Snd.play("sfx_bonk", -8); wrong = 1.0
		return
	if follow and hist.length() > 1 and tune()[1] == 0: wrong = 1.0; Snd.play("sfx_bonk", -16)
	for k in Game.story.SONGS: if hist == Game.story.SONGS[k][1] and Game.flag("song_" + k): fin = [.60, Game.story.played.bind(k), k]; return
func asked(dt: float) -> void:
	ask.t -= dt
	if ask.k >= 0:
		if Game.hero.global_position.distance_to(World.places.stone) > 30: ask = {}
		return
	if ask.t < 0:
		if ask.i < ask.n.size(): Snd.note(ask.n[ask.i]); ask.i += 1; ask.t = .62; Game.fx.sparks(World.places.stone + Vector3(0, 3, 0), 12, NC[ask.n[ask.i - 1]], 1.5)
		else: ask.k = 0
func audio(h: Player) -> void:
	var p = h.global_position; var g := World.h(p.x, p.z); var sea := clampf(1 - (maxf(p.y, 0) - 2) / 22.0, 0, 1) * (1.0 if World.water(p.x, p.z) == 0 else .3); var n: float = Game.sky.night; var u: bool = Game.main.under or Game.main.sunk; Snd.bed({"amb_caer": .8 * float(Game.main.sunk),"amb_tornado": Snd.roar * 1.1, "amb_flight": smoothstep(6.0, 24.0, h.air_v) * 1.1 if h.st == "glide" else smoothstep(6.0, 30.0, h.velocity.length()) * h.skyf * 1.25 if h.skyf > .02 else smoothstep(12.0, 44.0, h.boat.v) if h.boat else 0.0, "amb_boat": (.35 + .5 * smoothstep(4.0, 30.0, absf(h.boat.v))) if h.boat else 0.0, "amb_ocean": sea * .8 * float(not u), "amb_wind_1": clampf((p.y - 40) / 160.0, .05, .8) * float(not u), "amb_night": n * .6 * float(not u) * (1 - sea * .7), "amb_rain_1": smoothstep(.35, .8, Game.sky.storm) * .9 * float(not u), "amb_deep": .9 * float(Game.main.under), "amb_ice_slide": h.skid, "amb_rapids": (1.15 if h.st == "chute" else Game.sea.rush.x) * (1.0 - .6 * float(u)), "amb_crash": Game.sea.rush.y * 1.1 * (1.0 - .5 * float(u)), "amb_river": Game.sea.rush.z * .8 * float(not u), "amb_waterfall_1": maxf(clampf(1 - p.distance_to(World.places.falls) / 120.0, 0, 1) * .7, Game.sea.loud * .95 * (1.0 - .6 * float(u)))}); Score.lead(h, get_process_delta_time())
	if g > 9e9: return
# ---------------------------------------------------------------- menus
func let_loose() -> void: Keys.touch.clear(); Keys.hits.clear(); Keys.stick = Vector2.ZERO; Keys.push = false; stick_id = -1; stickv = Vector2.ZERO; fingers.clear()
func open_menu(k: String) -> void:
	if k == "map": cm.open()
	let_loose(); Engine.time_scale = 1.0; Game.slowm = 0.0; menu = k; mt = 0; sel = 0; get_tree().paused = k != "title"; Snd.play("ui_unfold", -6); Input.mouse_mode = Input.MOUSE_MODE_VISIBLE; card.clear() if k == "title" else null; mapo = Vector2.ZERO; map_from = ""
func close_menu() -> void:
	cm.close(); menu = ""; get_tree().paused = false; Snd.play("ui_fold", -6); if Keys.mode == "key": Input.mouse_mode = Input.MOUSE_MODE_CAPTURED
	let_loose()
func menus(dt: float) -> void:
	var n := btn.size()
	if n and menu != "map":
		var d := int(Input.is_action_just_pressed("down") or Input.is_action_just_pressed("m_down")) - int(Input.is_action_just_pressed("up") or Input.is_action_just_pressed("m_up")); if d: sel = posmod(sel + d, n); mouse_on = false; hov = ""; Snd.play("ui_move_1", -10)
		var e := int(Input.is_action_just_pressed("right") or Input.is_action_just_pressed("m_right")) - int(Input.is_action_just_pressed("left") or Input.is_action_just_pressed("m_left")); if e and sel < n: nudge(btn[sel][0], e * .1)
		if Input.is_action_just_pressed("jump") and mt > .25 or Input.is_action_just_pressed("use") and mt > .25: press(btn[clampi(sel, 0, n - 1)][0])
	if menu != "title" and mt > .25 and (Input.is_action_just_pressed("pause") or Input.is_action_just_pressed("roll") or menu == "map" and Input.is_action_just_pressed("map")):
		if menu in ["pause", "map"]: close_menu()
		else: menu = "pause" if Game.mode == "play" else "title"; mt = 0
		return
	if menu == "map":
		var v := Input.get_vector("left", "right", "up", "down"); mapo -= v * dt * 900; if Input.is_action_just_pressed("jump"): cm.tap(size * .5, 60.0)
		var z := Input.get_joy_axis(0, JOY_AXIS_RIGHT_Y); if absf(z) > .2: cm.zoom(1.0 - z * dt * 1.8, size * .5)
func nudge(k: String, d: float) -> void: if k.begins_with("s_"): var q := k.substr(2); setv[q] = clampf(setv[q] + d, 0, 1) if q not in ["flip", "fly", "thread"] else 1.0 - setv[q]; store(); Snd.play("ui_bead", -8)
func press(k: String) -> void:
	Snd.play("ui_select_1", -4)
	match k:
		"new":
			if Game.has_save() and not sure: sure = true
			else: start(false)
		"cont": start(true)
		"settings", "book": menu = k; mt = 0; sel = 0
		"resume": close_menu()
		"map": cm.open(); menu = "map"; mt = 0
		"back": menu = "pause" if Game.mode == "play" else "title"; mt = 0; sel = 0
		"shrine": Game.wake_up(); close_menu()
		"quit": Game.keep(); get_tree().paused = false; get_tree().quit()
		_:
			if k in ["s_flip", "s_thread"]: nudge(k, 1.0)
			elif k.begins_with("j_"): track(k.substr(2))
			elif k.begins_with("t_"): tab = k.substr(2)
func start(go_on: bool) -> void:
	sure = false
	fade_to = 1; menu = "wait"; await get_tree().create_timer(.8).timeout; menu = ""; Game.mode = "play"; Keys.hits.clear(); if Keys.mode == "key": Input.mouse_mode = Input.MOUSE_MODE_CAPTURED
	Game.hero.visible = true
	if go_on and Game.restore(): fade_to = 0; Score.forget(); return
	Game.sky.hour = 7.6; Game.cam.pitch = .2; Game.main.home_in(); fade_to = 0; Game.story.intro()
func title_cam(dt: float) -> void:
	var S := [[Vector3(330, 40, 620), Vector3(200, 60, 120)], [Vector3(-40, 26, 1080), Vector3(-120, 14, 1010)], [Vector3(-160, 26, 1420), Vector3(-150, 8, 1330)], [Vector3(1420, 90, -10), Vector3(1520, 70, -300)], [Vector3(-480, 72, -1330), Vector3(-560, 50, -1490)]]; var k := int(orbit / 11) % S.size(); var u := fmod(orbit, 11.0) / 11.0; var a: Vector3 = S[k][0]; var b: Vector3 = S[k][1]; var d := (a - b).rotated(Vector3.UP, (u - .5) * .5); var c := b + d; c.y = maxf(c.y, World.h(c.x, c.z) + 3); Game.cam.position = c; Game.cam.look_at(b); fade_to = 1.0 if u > .94 else 0.0; Game.main.hero.global_position = World.on(b.x, b.z, .1) if not Game.main.hero.visible else Game.main.hero.global_position; Game.main.hero.visible = false; Game.sky.hour = [17.7, 8.0, 9.5, 16.6, 20.5][k]; Snd.music("title")
# ---------------------------------------------------------------- the map
func map_pt(w: Vector3) -> Vector2: var z := mapz * size.y / 1536.0 * 1.6; var c := Vector2(Game.hero.global_position.x + 3072, Game.hero.global_position.z + 3072) * .25; return size * .5 + (Vector2(w.x + 3072, w.z + 3072) * .25 - c) * z + mapo
func map_at(s: Vector2) -> Vector3: var z := mapz * size.y / 1536.0 * 1.6; var c := Vector2(Game.hero.global_position.x + 3072, Game.hero.global_position.z + 3072) * .25; var q := (s - size * .5 - mapo) / z + c; return Vector3(q.x * 4 - 3072, 0, q.y * 4 - 3072)
func near_shrine(w: Vector3) -> Array:
	var b := []; var bd := 260.0 / mapz; for s in Game.main.places.shrines: if Game.flag("shr_" + s[0]): var d := Vector2(s[1].x - w.x, s[1].z - w.z).length(); if d < bd: bd = d; b = s
	return b
func travel(s: Array) -> void:
	if Game.main.watch.closed(s[1]): toast("The Moralith guards the way to the Silent Kingdom. No shrine will carry you past him.", 5); return
	if s.is_empty() or Game.inside or Game.hero.lock: return
	close_menu(); Gate.go(s)
func draw_map() -> void: cm.draw()
func strokes(a: Array, p: Vector2, c: Color, s: float) -> void:
	var P := PackedVector2Array()
	for i in range(0, a.size(), 2): P.append(p + Vector2(a[i], a[i + 1]) * s)
	poly(P, c, 2.2 * s)
func glyph(k: String, p: Vector2, c: Color, s := 1.0) -> void:
	var L := func(a: Array) -> void: strokes(a, p, c, s)
	match k:
		"ask": txt("!", p + Vector2(0, 7 * s), int(20 * s), c, fc, 1, 0)
		"echo": arc(p, 3 * s, 0, TAU, 12, c, 2.0 * s); arc(p, 7 * s, -2.4, .7, 14, c, 2.0 * s)
		"chime": L.call([-6, 6, -6, -1]); L.call([-2, 6, -2, -6]); L.call([2, 6, 2, -4]); L.call([6, 6, 6, 1])
		"race": L.call([-3, 7, -3, -7, 6, -4, -3, -1])
		"hare": L.call([-3, -7, -1, 0, 3, -7]); arc(p + Vector2(0, 3) * s, 3.6 * s, 0, TAU, 14, c, 2.2 * s)
		"wagon": L.call([-7, -3, 7, -3, 5, 2, -5, 2, -7, -3]); arc(p + Vector2(-3, 5) * s, 1.8 * s, 0, TAU, 8, c, 2.0 * s); arc(p + Vector2(4, 5) * s, 1.8 * s, 0, TAU, 8, c, 2.0 * s)
		"rest": L.call([-6, 6, 6, 3]); L.call([-6, 3, 6, 6]); L.call([-3, 2, 0, -7, 3, 2])
		"rift": L.call([-1, -7, 2, -3, -2, 1, 1, 4, -1, 7]); L.call([3, -5, 5, 0, 3, 5])
		"home": L.call([-6, 6, -6, -1, -2, 1, 1, -5, 3, 0, 6, -1, 6, 6])
		"farm": L.call([-6, 0, 0, -6, 6, 0]); L.call([-4, 0, -4, 6, 4, 6, 4, 0])
func button(id: String, x: String, r: Rect2, sz := 22) -> void: var l := hot(id, r); plank(r, .8 if l else 0.0); txt(x, r.get_center() + Vector2(0, sz * .36), sz, Color(1, .96, .80) if l else Color(.97, .83, .58), fc, 1, 3)
# ---------------------------------------------------------------- drawing
func _draw() -> void:
	btn.clear(); var W := size.x; var H := size.y; var h: Player = Game.hero; if not h: return
	if menu == "map": draw_map(); return
	if Game.mode == "play" and film < .5 and menu != "title" and menu != "pause" and menu != "settings" and menu != "book": hud(W, H, h)
	film = move_toward(film, film_to, get_process_delta_time() * 2.4); if film > .004: bars(W, H)
	if dk > .01: dialog(W, H)
	if card and not menu and not hview and film < .3: draw_card(W, H)
	match menu:
		"title": title(W, H)
		"pause", "settings", "book": sheet(W, H)
	if cred > 0: draw_credits(W, H)
	if grip >= 0.0: gripping(W, H)
	if white > 0: draw_rect(Rect2(-90, 0, W + 180, H), Color(1, .97, .90, minf(1.0, white * 1.2))); white = maxf(0.0, white - get_process_delta_time() * 1.5)
	if fadev > 0: draw_rect(Rect2(0, 0, W, H), Color(.02, .02, .05, fadev))
func hud(W: float, H: float, h: Player) -> void:
	if not h.lock:
		var lo = h.hp <= 4 and h.hp > 0; img("Asa", Vector2(66, 58) + Vector2(0, sin(t * 9) * 1.5 if lo else 0.0), .52 + pl.get("life", 0.0) * .04); strand(Vector2(148, 42), clampf(11.5 * h.hpmax, 130, W * .34), int(h.hpmax), life, 11 + pl.get("life", 0.0) * 5); var gc := Vector2(146, 82); var gk = 1.0 + pl.get("gem", 0.0) * .3; for z in [[12.5, Color(.03, .10, .07)], [10.5, Color(.16, .78, .42)], [6.0, Color(.55, 1, .72)]]: var r: float = z[0] * gk; wedge(PackedVector2Array([gc + Vector2(0, -r), gc + Vector2(r * .74, -r * .1), gc + Vector2(0, r), gc + Vector2(-r * .74, -r * .1)]), z[1])
		txt(str(Game.gems), Vector2(164, 91), 25 + int(pl.get("gem", 0.0) * 6), Color(.92, 1, .92), fc)
		seen_t -= 1; if seen_t < 0: seen_t = 12; seen = Game.main.wilds.marks()
		if Game.num("wood") > 0 or Game.main.wrath.first() >= 0: txt("Wood %d" % Game.num("wood"), Vector2(224, 91), 22, Color(1, .86, .62), fc)
		compass(W, h)
		if clock >= 0: var hot_ := clock < 5.0; txt("%.1f" % clock, Vector2(W * .5, 160), 52 if not hot_ else 58, Color(1, .95, .8) if not hot_ else Color(1, .5, .3), fc, 1, 9)
		if not foe_boss(): task(W, H)
	# wind left in him, beside his shoulder
	var show = h.wind < h.windmax - .01 or h.drown < .98; if show and not Game.cam.is_position_behind(h.global_position): var s := Game.cam.unproject_position(h.global_position + Vector3(0, 1.5, 0)) * (size / Vector2(get_viewport().get_visible_rect().size)) + Vector2(64, 0); var k = h.wind / h.windmax; arc(s, 17, 0, TAU, 30, Color(.05, .05, .1, .75), 9, true); arc(s, 17, -PI / 2, -PI / 2 + TAU * k, 30, (Color(1, .35, .3) if h.tired else Color(.5, 1, .45) if k > .3 else Color(1, .75, .3)), 6, true); if h.drown < .98: arc(s, 27, -PI / 2, -PI / 2 + TAU * h.drown, 30, Color(.5, .85, 1), 5, true)
	if Game.near and not h.lock: prompt(W, H)
	boss(W, H); if regt > 0 and regt < 4.2 and goalt > 6.5 and toastt <= 0 and ask.is_empty() and not dx and not card and not foe_boss() and Game.hero.fightt <= 0 and not Game.cam.shot: var a := smoothstep(0, .7, regt) * (1 - smoothstep(3.3, 4.2, regt)); var y := H * .40; draw_texture_rect_region(DT, Rect2(W * .5 - 620, y - 118, 1240, 220), Rect2(0, 0, 128, 128), Color(.02, .02, .07, .62 * a)); txt(reg, Vector2(W * .5, y), 60, Color(1, .96, .82, a), fc, 1, 12); var w := wid(reg, 60, fc) * .5 * smoothstep(.2, 1.2, regt); for i in int(w / 5): var x := W * .5 - w + i * 10; disc(Vector2(x, y + 26 + sin(x * .06 + t * 2) * 5), 2.6, Color(NC[i % 4], a)); disc(Vector2(x, y + 26 - sin(x * .06 + t * 2) * 5), 2.6, Color(GOLD, a))
	toast_in = toast_in + get_process_delta_time() if toastt > 0 else 0.0
	if toastt > 0 and toastx and not card and not Game.cam.shot:
		var big := foe_boss(); var tz := 28 if not big else 23; var ty := 100.0 if not big else 104.0; var L = fold(toastx, tz, minf(W - 160, 720) if not big else 330.0); var w = 0.0; for l in L: w = maxf(w, wid(l, tz, fb))
		var k := minf(1, toastt * 3); var op := smoothstep(0.0, .45, toast_in); var tx_ = W * .5 if not big else w * .5 + 56.0; scroll(Vector2(tx_, ty), Vector2(w + (92 if not big else 76), L.size() * tz * 1.21 + tz * 1.21), op, k); for i in L.size(): txt(L[i], Vector2(tx_, ty + tz * 1.54 + i * tz * 1.21), tz, Color(INK, k * smoothstep(.5, 1.0, op)), fb, 1, 0)
	if hx or ask: helix(W, H)
	if Keys.mode == "touch" and (not h.lock or hx): touch_ui(W, H, h)
	if h.arm == "tide" and h.tide and not h.lock and not hx and (h.fightt > 0.0 or h.tide.water < Tide.MOST or h.tide.great < 1.0): drops(Vector2(W - 196, H - 66) if Keys.mode == "touch" else Vector2(W - 84, H - 84), h)
## what to do now: always in sight under the jewels, and for a moment large when it changes
func task(W: float, H: float) -> void:
	var x: String = Keys.say(Game.story.now[0]); if x == "" or Game.stage < 1: return
	x = x[0].to_upper() + x.substr(1); var Q := fold(x, 25, W * .25); var qw := 0.0; for l in Q: qw = maxf(qw, wid(l, 25, fb))
	var y := 142.0; var big: bool = goalt < 6.5 or toastt > 0 or not card.is_empty()
	if not big:
		skin(2, Rect2(14, 112, qw + 78, Q.size() * 29 + 24), .97, .61); orn("rivet", Vector2(34, 130 + sin(t * 1.3) * .6), .34)
		for l in Q: txt(l, Vector2(56, y), 25, INK, fb, 0, 0); y += 29
	if goalt < 6.5 and toastt <= 0 and not card:
		var a := smoothstep(0, .5, goalt) * (1 - smoothstep(5.6, 6.5, goalt)); var G := fold(x, 34, minf(W - 200, 780)); var gw := 0.0; for l in G: gw = maxf(gw, wid(l, 34, fb))
		scroll(Vector2(W * .5, 96), Vector2(gw + 120, G.size() * 40 + 66), smoothstep(0.0, .6, goalt), a); var ia := a * smoothstep(.35, .8, goalt); txt("New task", Vector2(W * .5, 128), 22, Color(.55, .14, .05, ia), fc, 1, 0); for i in G.size(): txt(G[i], Vector2(W * .5, 164 + i * 40), 34, Color(INK, ia), fb, 1, 0)
		if Game.main.wilds and Game.num("verses") > 0: txt("Verses of the Great Song: %d of %d" % [Game.num("verses"), Game.main.wilds.total()], Vector2(W * .5, 96 + G.size() * 40 + 104), 26, Color(.84, .95, 1, a), fb, 1, 7)
	# a sign over the thing itself
	var g: Vector3 = Game.story.now[1]; if g == Vector3.INF or Game.inside or Game.cam.shot: return
	var p: Vector3 = g + Vector3(0, Game.story.now[2], 0); var d: float = g.distance_to(Game.hero.global_position); if d < 2.6 or Game.cam.is_position_behind(p): return
	var s := Game.cam.unproject_position(p) * (size / Vector2(get_viewport().get_visible_rect().size)); if s.x < 20 or s.x > W - 20 or s.y < 74 or s.y > H - 20: return
	s.y += sin(t * 3.0) * 4.0; for z in [[13.0, Color(.16, .06, .04, .9)], [10.4, GOLD], [7.4, Color(.98, .42, .16)]]: var r: float = z[0]; wedge(PackedVector2Array([s + Vector2(0, -r), s + Vector2(r * .8, 0), s + Vector2(0, r), s + Vector2(-r * .8, 0)]), z[1])
	if d > 9.0: txt("%d m" % d, s + Vector2(0, -18), 25, Color(1, .97, .86), fb, 1, 7)
func compass(W: float, h: Player) -> void: # a band of gold that turns with the eye
	var w := 330.0; var c := Vector2(W * .5, 34); var y := Game.cam.yaw; var put := func(a: float) -> float: return clampf(wrapf(a, -PI, PI) / 1.5, -1.2, 1.2) * w * .5
	skin(3, Rect2(c.x - w * .5 - 26, 9, w + 52, 46), 1.0, .21); orn("rivet", Vector2(c.x - w * .5 - 10, 32), .24); orn("rivet", Vector2(c.x + w * .5 + 10, 32), .24)
	for i in 24:
		var x: float = put.call(y - i * TAU / 24.0); var f := 1.0 - absf(x) / (w * .5); if f <= .02 or i % 6 == 0: continue
		var l := 6.0 if i % 3 == 0 else 3.5; draw_line(c + Vector2(x, -l), c + Vector2(x, l), Color(GOLD, .55 * f), 1.6)
	for q in [["N", 0.0], ["W", PI / 2], ["S", PI], ["E", -PI / 2]]: var x: float = put.call(y - q[1]); if absf(x) < w * .5: txt(q[0], Vector2(c.x + x, 42), 24, Color(1, .95, .8, minf(1, 1.6 * (1 - absf(x) / (w * .5)))), fu, 1, 5)
	for m in seen: # what lies about him
		if Game.inside: break
		var d: Vector3 = m[0] - h.global_position; var x: float = put.call(y - atan2(-d.x, -d.z)); if absf(x) > w * .5: continue
		mark(m[1], Vector2(c.x + x, 51), lerpf(1.15, .72, clampf(Vector2(d.x, d.z).length() / 150.0, 0, 1)))
	var g: Vector3 = Game.story.goal_at() if Game.story and not Game.inside else Vector3.INF
	if g != Vector3.INF:
		var d = g - h.global_position; var x: float = clampf(put.call(y - atan2(-d.x, -d.z)), -w * .5, w * .5); var q := Vector2(c.x + x, 53); var k := 1.0 + sin(t * 4.0) * .10; disc(q, 15 * k, Color(1, .55, .15, .30))
		for z in [[10.5, Color(.16, .06, .04)], [8.0, GOLD], [5.6, Color(.98, .42, .16)]]: var r: float = z[0] * k; wedge(PackedVector2Array([q + Vector2(0, -r), q + Vector2(r * .8, 0), q + Vector2(0, r), q + Vector2(-r * .8, 0)]), z[1])
		var m := Vector2(d.x, d.z).length(); if m > 12: txt("%d m" % m, q + Vector2(0, 33), 24, Color(1, .97, .86), fb, 1, 7)
var seen := []; var seen_t := 0.0; var clock := -1.0
const MC := {"item": Color(1, .82, .30), "ask": Color(1, .78, .22), "find": Color(.62, .86, 1), "shard": Color(1, .88, .55), "star": Color(.80, .93, 1), "storm": Color(.86, .90, 1)}
## one small sign: what is sought, someone who needs him, something not yet found
func mark(k: String, q: Vector2, s := 1.0) -> void:
	var c: Color = MC[k]; disc(q, 13 * s, Color(c, .28))
	match k:
		"item": for z in [[8.5, Color(.16, .06, .04)], [6.2, c]]: var r: float = z[0] * s * (1 + .12 * sin(t * 5)); wedge(PackedVector2Array([q + Vector2(0, -r), q + Vector2(r, 0), q + Vector2(0, r), q + Vector2(-r, 0)]), z[1])
		"shard": for z in [[7.0, Color(.16, .06, .04)], [4.8, c]]: var r: float = z[0] * s; draw_primitive(PackedVector2Array([q + Vector2(0, -r), q + Vector2(r * .9, r * .7), q + Vector2(-r * .9, r * .7)]), PackedColorArray([z[1], z[1], z[1]]), PackedVector2Array())
		"star": for z in [[13.0, Color(.08, .10, .22)], [10.0, c]]: var r: float = z[0] * s * (1 + .1 * sin(t * 6)); for a in 2: var u := Vector2(0, r).rotated(a * PI / 2); var v := u.orthogonal() * .28; wedge(PackedVector2Array([q - u, q + v, q + u, q - v]), z[1])
		"storm": disc(q, 14 * s, Color(.12, .12, .22, .95)); for i in 4: arc(q + Vector2(sin(t * 7 + i) * 1.4, (i - 1.5) * 4.6) * s, (8.0 - i * 1.7) * s, .2, 3.4, 9, c, 2.4 * s)
		_: disc(q, 10.5 * s, Color(.14, .07, .06, .92)); txt("!" if k == "ask" else "?", q + Vector2(0, 7.5 * s), int(22 * s), c, fc, 1, 0)
func prompt(W: float, H: float) -> void:
	var p: Vector3 = Game.near.p; if Game.cam.is_position_behind(p): return
	var s := Game.cam.unproject_position(p); var x: String = Game.near.label; var k := Keys.name_of("use"); var w := wid(x, 27, fb) + 50; var kw := 0.0 if Keys.mode == "touch" else wid(k, 23, fc) + 24; w += kw + (10.0 if kw else 0.0); s.x = clampf(s.x, w * .5 + 8, W - w * .5 - 8); s.y = clampf(s.y, 100, H - 90); var r := Rect2(s.x - w * .5, s.y - 24 + sin(t * 3) * 2, w, 46); skin(3, r, 1.0, .44)
	if kw: skin(2, Rect2(r.position + Vector2(13, 8), Vector2(kw, 30)), 1.0, .8); txt(k, r.position + Vector2(13 + kw * .5, 31), 23, INK, fc, 1, 0)
	txt(x, r.position + Vector2(25 + kw + (6.0 if kw else 0.0), 32), 27, Color(.98, .88, .68), fb, 0, 3)
func foe_boss() -> bool:
	for f in Game.foes: if is_instance_valid(f) and f.boss and f.on and f.alive() and f.global_position.distance_to(Game.hero.global_position) < (60 if not f is Brother else 400): return true
	return false
var bossk := 1.0
## what the silence still holds of a great one: a dark rod with violet fire in it, which goes out as Asa strikes; what has just been taken glows for a moment
func rod(p: Vector2, w: float, k: float, was: float) -> void:
	draw_texture_rect_region(DT, Rect2(p.x - 40, p.y - 34, w + 80, 68), Rect2(0, 0, 128, 128), Color(.02, .02, .06, .5)); var B := func(a: float, b: float, h: float, c: Color) -> void: draw_rect(Rect2(p.x + w * a, p.y - h, w * (b - a), h * 2.0), c)
	B.call(-.006, 1.006, 10.0, Color(.78, .58, .26)); B.call(-.003, 1.003, 8.0, Color(.20, .13, .07)); B.call(0.0, 1.0, 6.0, Color(.05, .03, .08)); B.call(k, was, 6.0, Color(1.0, .86, .55)); B.call(0.0, k, 6.0, Color(.42, .12, .62)); B.call(0.0, k, 2.6, Color(.72, .32, .95))
	for i in int(w * k / 7.0): var x := i * 7.0 + 3.0; var z := sin(t * 3.1 + i * 1.7) * .5 + .5; draw_rect(Rect2(p.x + x, p.y - 6.0 + 7.0 * z, 3.0, 4.0), Color(1.0, .74, 1.0, .18 + .34 * z))
	for q in [.25, .5, .75]: B.call(q - .002, q + .002, 7.0, Color(.78, .58, .26, .9))
func boss(W: float, H: float) -> void:
	for f in Game.foes: if is_instance_valid(f) and f.boss and f.on and f.alive() and f.global_position.distance_to(Game.hero.global_position) < (60 if not f is Brother else 400): var y := H - 46 if Keys.mode != "touch" else 92.0; var k: float = f.hp / f.mx; bossk = minf(bossk, 1.0) if bossk >= k and bossk - k < .5 else k; bossk = move_toward(bossk, k, get_process_delta_time() * .22); rod(Vector2(W * .5 - 230, y), 460, k, bossk); img(f.boss_name, Vector2(W * .5 - 262, y), .30); txt(f.boss_name, Vector2(W * .5, y - 22), 32, Color(1, .95, .84), fc, 1, 8)
func fold(x: String, sz: int, w: float, f: Font = null) -> Array:
	if f == null: f = fb
	var o := []; var l := ""
	for q in x.split(" "):
		var n := q if l == "" else l + " " + q
		if wid(n, sz, f) > w and l: o.append(l); l = q
		else: l = n
	if l: o.append(l)
	return o
func dialog(W: float, H: float) -> void:
	if dn == "": # words that are given, not said: gold letters on the picture itself
		var gz := 44; var G_ := fold(dx, gz, minf(W * .80, 1300.0), fc); var gy := H * .80 - (G_.size() - 1) * 27.0; var gn := int(dc); var gk := smoothstep(0.0, 1.0, dk); var dc2 := Color(.02, .02, .03, .62 * gk); var n0 := Color(.02, .02, .03, 0.0); var ga := gy - 92.0; var gb := gy + G_.size() * 56.0 + 6.0
		draw_polygon(PackedVector2Array([Vector2(-90, ga), Vector2(W + 90, ga), Vector2(W + 90, gy - 20), Vector2(-90, gy - 20)]), PackedColorArray([n0, n0, dc2, dc2])); draw_rect(Rect2(-90, gy - 20, W + 180, maxf(0.0, H - gy + 20.0)), dc2)
		for i in G_.size():
			if gn <= 0: break
			var gl: String = G_[i]; txt(gl.left(gn), Vector2(W * .5 - wid(gl, gz, fc) * .5, gy + 22 + i * 56), gz, Color(1, .92, .70, gk), fc, 0, 5); gn -= gl.length() + 1
		return
	var sz := 25; var nar := dn == "Narrator"; var w := minf(W - 60, 640.0); var L := fold(dx, sz, w - 76); var tw := 0.0; for l in L: tw = maxf(tw, wid(l, sz, fb))
	var nm := "The Singing Stone" if nar else dn; var nw := wid(nm, 20, fc) + 40; w = maxf(tw + 84.0, nw + 90.0); var h := L.size() * 30.0 + 38.0; var e := ease(dk, .4); var r := Rect2((W - w) * .5, H - (h + 24) * e + sin(t * 1.1) * 1.2, w, h); skin(2, r, minf(1.0, dk * 1.6), .17)
	if "G A C, C A G" in dx: for i in 6: gem_note(Vector2(W * .5 + (i - 2.5) * 62, r.position.y - 46), 23, NL.find("GACCAG"[i]), dk, .5 if int(t * 2.6) % 8 == i else 0.0)
	skin(3, Rect2(r.position.x + 26, r.position.y - 20, nw, 35), minf(1.0, dk * 1.6), .66); txt(nm, Vector2(r.position.x + 26 + nw * .5, r.position.y + 5), 20, Color(.98, .84, .58, minf(1.0, dk * 1.6)), fc, 1, 3); var n := int(dc)
	for i in L.size():
		if n <= 0: break
		var l: String = L[i]; var at := Vector2(r.position.x + (w - tw) * .5, r.position.y + 45 + i * 30); var dry := clampi(n - 5, 0, l.length()) if n <= l.length() + 5 else l.length(); txt(l.left(dry), at, sz, INK, fb, 0, 0)
		for z in range(dry, mini(n, l.length())): var wet := (n - z) / 5.0; txt(l[z], at + Vector2(wid(l.left(z), sz, fb), (1.0 - wet) * -2.0), sz, Color(.42, .07, .03, .35 + .65 * wet).lerp(INK, wet * .6), fb, 0, 0) # the ink is still wet
		n -= l.length() + 1
	if typed(): var c := Vector2(r.end.x - 30, r.end.y - 20 + sin(t * 4.2) * 2.5); wedge(PackedVector2Array([c + Vector2(-8, -5), c + Vector2(0, -1), c + Vector2(8, -5), c + Vector2(0, 7)]), Color(.50, .13, .06, .9))
func card_time() -> float: var c: Array = card[0]; return 3.2 + str(c[1]).length() * .050 + (2.4 if c.size() > 3 and c[3] else 0.0)
func draw_card(W: float, H: float) -> void:
	var c: Array = card[0]; var a = smoothstep(0, .3, cardt) * (1 - smoothstep(card_time() - .4, card_time(), cardt)); var w = minf(W - 60, 760); var L = fold(c[1], 28, w - 200); var tn: String = c[3] if c.size() > 3 else ""; var h = maxf(128, 78 + L.size() * 34) + (78 if tn else 0); var r = Rect2((W - w) * .5, H * .15 - (1 - a) * 30, w, h); if a < .02: return
	scroll(Vector2(W * .5, r.position.y), r.size, smoothstep(0.0, .55, cardt), a); var ia = a * smoothstep(.30, .75, cardt); var o = r.position + Vector2(82, h * .5); skin(5, Rect2(o - Vector2(46, 46), Vector2(92, 92)), ia, .3)
	if ma.has(c[2]): img(c[2], o, .42, Color(1, 1, 1, ia))
	elif c[2] in ["staff", "axe", "blade", "spear", "hammer", "tide"]: arm_icon(c[2], o, 74)
	elif c[2] == "life": draw_heart(o, 23, Color(1, .3, .35, ia))
	else: img({"song": "clef", "wind": "i_up", "move": "i_jump", "shrine": "relics"}.get(c[2], "i_spark"), o, 1.7 if c[2] != "shrine" else 1.45, Color(1, 1, 1, ia))
	txt(c[0], r.position + Vector2(150, 54), 36, Color(.50, .12, .04, ia), fc, 0, 0); for i in L.size(): txt(L[i], r.position + Vector2(150, 92 + i * 34), 28, Color(INK, ia), fb, 0, 0)
	for i in tn.length(): gem_note(r.position + Vector2(182 + i * 74, h - 48), 30, NL.find(tn[i]), a, .5 if int(cardt * 3.2) == i + 2 else 0.0)
func draw_heart(o: Vector2, s: float, c: Color) -> void:
	for k in [[1.22, Color(.35, .05, .08, c.a)], [1.0, c]]: draw_texture_rect_region(DT, Rect2(o - Vector2(s, s) * k[0] * 1.1, Vector2(s, s) * k[0] * 2.2), Rect2(128, 0, 128, 128), k[1])
## the notes to press now, left to right, and how many are done. The same letters, colours and order as on the buttons and on the Helix in his hands
func tune() -> Array:
	if Game.main.finale.tune: return [Game.main.finale.tune, Game.main.finale.at]
	if ask: return [ask.n.map(func(i): return PAIR[i]), maxi(ask.k, 0)]
	if follow == "": return [[], 0]
	var s: String = Game.story.SONGS[follow][1]; var k := 0; for n in range(1, 6): if hist.length() >= n and hist.right(n) == s.left(n): k = n
	return [Array(s.split("")).map(func(c): return NL.find(c)), k]
const PAIR := [1, 0, 3, 2]; var follow := ""; var all_songs := false; var wrong := 0.0
func wanted_song() -> void: # what the moment asks for comes first
	if Game.flag("song_lio") and Game.story.has_method("lio_waits") and Game.story.lio_waits(): follow = "lio"
	elif Game.flag("song_winds") and Game.main.wrath and Game.main.wrath.tw: follow = "winds"
	if Game.main.watch.want: follow = ""; return
	if follow and not Game.flag("song_" + follow): follow = ""
	if follow == "" and known().size() == 1: follow = known()[0]
func known() -> Array:
	var o := []; for k in Game.story.SONGS: if Game.flag("song_" + k): o.append(k)
	return o
## a note as it looks everywhere: its letter on its colour in a gold ring
func gem_note(p: Vector2, r: float, i: int, a := 1.0, on := 0.0) -> void:
	disc(p, r * 1.16, Color(.05, .03, .09, .92 * a)); disc(p, r, Color(NC[i].darkened(.12 - on * .12).lerp(Color.WHITE, on * .35), a)); disc(p - Vector2(r * .25, r * .32), r * .55, Color(1, 1, 1, .16 * a)); arc(p, r * 1.07, 0, TAU, 40, Color(GOLD, a), maxf(1.5, r * .09)); txt(NL[i], p + Vector2(0, r * .43), int(r * 1.30), Color(1, 1, 1, a), fc, 1, maxi(3, int(r * .16)))
## which thing under the thumb it is: the four buttons of a pad as they lie, the right one full; or the key
func how(p: Vector2, i: int, a := 1.0) -> void:
	if Keys.mode == "touch": return
	if Keys.mode == "key": var x := "%s or %d" % [NL[i], i + 1]; txt(x, p + Vector2(0, 8), 26, Color(1, .97, .86, a), fb, 1, 7); return
	for k in 4: var q: Vector2 = p + [Vector2(0, 11), Vector2(11, 0), Vector2(-11, 0), Vector2(0, -11)][k]; disc(q, 8.2 if k == i else 5.6, Color(1, .93, .7, a) if k == i else Color(1, 1, 1, .28 * a))
	txt(Keys.name_of(["jump", "roll", "attack", "use"][i]), p + Vector2(32, 9), 26, Color(1, .95, .8, a), fc, 0, 5)
func helix(W: float, H: float) -> void:
	var asking: bool = not ask.is_empty(); var T := tune(); var N: Array = T[0]; var done: int = T[1]; var n := N.size(); wrong = maxf(0.0, wrong - get_process_delta_time() * 3.0)
	if n:
		var gap := minf(88.0, (W * .62) / n); var y := 84.0; dusk(Rect2(-90, 0, W + 180, 176), .80)
		if asking:
			var x = W * .5 - 60.0 - ask.n.size() * 13.0; txt("The Stone sings", Vector2(x + 34, 40), 31, Color(1, .97, .84), fb, 2, 7); for k in ask.n.size(): if k < ask.i: gem_note(Vector2(x + 62 + k * 34, 32), 12, ask.n[k], .95, float(k == ask.i - 1 and ask.k < 0))
			txt("and waits for its other half. Play:" if ask.k >= 0 else "Listen...", Vector2(x + 62 + ask.n.size() * 34, 40), 31, Color(1, .97, .84), fb, 0, 7)
		else: txt(Game.story.SONGS[follow][0] if Game.main.finale.tune.is_empty() else "Song of Breath", Vector2(W * .5, 36), 34, Color(1, .95, .76), fc, 1, 8)
		if ask.is_empty() or ask.k >= 0:
			for i in n:
				var p := Vector2(W * .5 + (i - (n - 1) * .5) * gap + sin(wrong * 26.0) * wrong * 7.0, y + 6); var past := i < done; var now_ := i == done; if i: draw_line(p - Vector2(gap - 34, 0), p - Vector2(34, 0), Color(GOLD, .9 if i <= done else .35), 4)
				if now_: disc(p, 46 + 5 * sin(t * 5), Color(1, .88, .45, .42)); draw_colored_polygon(PackedVector2Array([p + Vector2(-9, 44 + 3 * sin(t * 5)), p + Vector2(9, 44 + 3 * sin(t * 5)), p + Vector2(0, 55 + 3 * sin(t * 5))]), Color(1, .9, .5))
				gem_note(p, 31.0 if now_ else 26.0, N[i], .42 if past else 1.0, .6 if now_ else 0.0)
				if past: draw_polyline(PackedVector2Array([p + Vector2(-12, 1), p + Vector2(-3, 11), p + Vector2(14, -11)]), Color(.75, 1, .72), 6, true)
	if not hx: return
	dusk(Rect2(-90, H, W + 180, -190), .72); var want: int = N[done] if n and done < n and (ask.is_empty() or ask.k >= 0) else -1
	for i in 4:
		var p := note_at(i, W, H); var on := 0.0; for q in notes: if q[0] == i: on = maxf(on, 1 - q[1] * 2.5)
		if i == want: disc(p, 60 + 5 * sin(t * 5), Color(1, .88, .45, .50)); arc(p, 52 + 4 * sin(t * 5), 0, TAU, 40, Color(1, .93, .6), 5)
		disc(p, 48 + on * 12, Color(NC[i], .22 + on * .5)); gem_note(p + Vector2(0, on * 3), 38 - on * 3, i, 1.0, on); how(p + Vector2(0 if Keys.mode == "key" else -10, 74), i)
	songr.clear(); if asking or Game.main.finale.tune: return
	var K := known(); if K.is_empty(): txt("Play what you like. People will teach you songs.", Vector2(W * .5, 46), 32, Color(1, .97, .84), fb, 1, 7); return
	if follow and not all_songs: # one song: play it, let him play it, or look for another
		var y2 := 186.0; var x2 := W - 292.0; for q in [["@auto", "Play it for me", "spark"], ["@all", "All my songs", "m_down"]]: var r := Rect2(x2, y2, 276, 54); songr[q[0]] = r; plank(r, 1.0 if q[0] == "@auto" and auto else 0.0); txt(q[1] + ("" if Keys.mode == "touch" else "  (%s)" % (Keys.name_of("spark") if q[2] == "spark" else "D-pad" if Keys.mode == "pad" else "arrows")), r.get_center() + Vector2(0, 10), 30 if Keys.mode == "touch" else 23, Color(1, .98, .90), fb, 1, 6); y2 += 66
		return
	var rows := K.size(); var hh := minf(54.0, (H - 330.0) / rows); var y := 128.0; txt("Choose a song", Vector2(W - 20, y - 12), 28, Color(1, .97, .84), fb, 2, 7)
	for k in K:
		var s: Array = Game.story.SONGS[k]; var r := Rect2(W - 424, y, 408, hh - 4); songr[k] = r; plank(r, 1.0 if follow == k else 0.0); txt(s[0].replace("Song of ", ""), Vector2(W - 408, y + hh * .5 + 7), 23, Color(1, .97, .84), fb, 0, 5); for i in 6: gem_note(Vector2(W - 184 + i * 31, y + hh * .5 - 2), minf(13.0, hh * .30), NL.find(s[1][i]))
		y += hh
var white := 0.0; var dusk_: GradientTexture2D
func dusk(r: Rect2, a: float) -> void: # the picture gets darker towards its rim, so that what is written there can be read
	if not dusk_: var g := Gradient.new(); g.set_color(0, Color(1, 1, 1, 1)); g.set_color(1, Color(1, 1, 1, 0)); g.add_point(.45, Color(1, 1, 1, .62)); dusk_ = GradientTexture2D.new(); dusk_.gradient = g; dusk_.fill_from = Vector2(0, 0); dusk_.fill_to = Vector2(0, 1); dusk_.width = 8; dusk_.height = 128
	draw_texture_rect(dusk_, r, false, Color(.02, .02, .08, a))
func pick_song(d: int) -> void:
	var K := known(); if K.is_empty() or ask: return
	follow = K[wrapi(K.find(follow) + d, 0, K.size())] if follow else K[0 if d > 0 else K.size() - 1]; hist = ""; auto = {}; Snd.play("ui_move_1", -6)
func press_song(k: String) -> void:
	hist = ""
	if k == "@auto": auto = {} if auto else {"k": follow, "i": 0, "t": .1}
	elif k == "@all": all_songs = true; auto = {}
	else: follow = k; all_songs = false; auto = {}
	Snd.play("ui_move_1", -6)
var songr := {}; var auto := {}; var ask_rest := 0.0
func note_at(i: int, W: float, H: float) -> Vector2: return Vector2(W * .5 + (i - 1.5) * 128, H - (92 if Keys.mode == "touch" else 108))
# ---------------------------------------------------------------- fingers
## the water in the Tidelance: five drops, and the wave of the great serpent
func drops(c: Vector2, h: Player) -> void:
	var td: Tide = h.tide; var R := 68.0
	if Keys.mode != "touch": disc(c, 47, Color(.05, .05, .09, .46)); arm_icon("tide", c, 76); R = 60.0
	arc(c, R - 8.0, PI * .62, PI * 1.12, 24, Color(.02, .05, .09, .6), 7, true); arc(c, R - 8.0, PI * .62, PI * (.62 + .50 * td.great), 24, Color(.30, .86, 1.0, .9) if td.great < 1.0 else Color(.80, 1, 1, .78 + .22 * sin(h.t * 5.0)), 5, true)
	for i in 5:
		var a := PI * (1.20 + .135 * i); var p := c + Vector2(cos(a), sin(a)) * (R + 4.0); var k := clampf(td.water - i, 0.0, 1.0); var r := 8.5 * (1.0 + .18 * td.empty * sin(h.t * 30.0)); var P := PackedVector2Array([p + Vector2(0, -r * 1.6)]); for j in 9: var b := -PI * .18 + PI * 1.36 * j / 8.0; P.append(p + Vector2(cos(b), sin(b)) * r)
		draw_colored_polygon(P, Color(.02, .05, .09, .72)); if k < .05: continue
		var Q := PackedVector2Array(); for v in P: Q.append(p + (v - p) * .76 * (.45 + .55 * k))
		draw_colored_polygon(Q, Color(.42, .90, 1.0, .95) if k >= 1.0 else Color(.30, .62, .78, .7)); disc(p + Vector2(-2, -1), 2.6, Color(1, 1, 1, .8))
func touch_ui(W: float, H: float, h: Player) -> void:
	tb.clear(); var put := func(k: String, p: Vector2, r: float, ic: String, s := 1.0) -> void:
		tb[k] = [p, r]; var dn2: bool = Keys.touch.get(k, false) or Keys.hits.get(k, 0.0) > 0; var q := r * (.92 if dn2 else 1.0); skin(6 if dn2 else 5, Rect2(p - Vector2(q, q) * .98, Vector2(q, q) * 1.96), .94, fposmod(r * .071 + p.y * .0013, .97))
		if ic == "sling": sling_icon(p, q)
		elif ic.begins_with("@"): arm_icon(ic.substr(1), p, q * 1.45)
		else: img(ic, p, s * q / 40.0)
	if hx: if ask.is_empty(): put.call("helix", Vector2(W - 70, H - 74), 44, "relics", 1.4)
	if hx: return
	if stick_id >= 0: disc(stick0, 76, Color(1, 1, 1, .10)); arc(stick0, 76, 0, TAU, 40, Color(1, .9, .6, .55), 3, true); disc(stick0 + stickv * 76, 32, Color(1, .92, .7, .55 if not Keys.push else .85))
	else: arc(Vector2(150, H - 150), 76, 0, TAU, 40, Color(1, .9, .6, .25), 3, true); disc(Vector2(150, H - 150), 30, Color(1, .92, .7, .22))
	put.call("jump", Vector2(W - 78, H - 82), 54, "i_jump", 1.9); if Game.flag("staff") or h.carry: put.call("attack", Vector2(W - 196, H - 66), 48, "d Throw" if h.carry else "@" + h.arm, .30)
	if h.great and h.great.k > .08: var gu := clampf(h.great.k / Special.READY, 0, 1); var gc := Vector2(W - 196, H - 66); arc(gc, 55, -PI / 2, -PI / 2 + TAU * gu, 48, Color(1, .84, .46, .95) if gu < 1.0 else Color(1, .98, .86, .7 + .3 * sin(h.t * 16)), 6, true)
	put.call("roll", Vector2(W - 178, H - 176), 42, "i_roll", 1.9); if Game.flag("spark"): put.call("spark", Vector2(W - 66, H - 196), 40, "sling", 1.0)
	if Game.near: var ic: String = {"Lift": "d Lift", "Eat": "d Eat", "Put down": "d Put down"}.get(Game.near.label, "i_talk"); put.call("use", Vector2(W - 180, H - 284), 44, ic, .30 if ic[0] == "d" else 1.9)
	if Game.flag("helix"): put.call("helix", Vector2(W - 66, H - 298), 36, "relics", 1.2)
	put.call("map", Vector2(W - 112, 48), 30, "flag", .8); put.call("pause", Vector2(W - 42, 48), 30, "i_pause", 1.7); if Game.flag("darach") and not h.mount: put.call("call", Vector2(W - 182, 48), 30, "Darach", .24)
	if Game.arms().size() > 1: var A: Array = Game.arms(); put.call("weapon", Vector2(W - 290, H - 52), 30, "@" + A[(A.find(h.arm) + 1) % A.size()])
func to_local2(p: Vector2) -> Vector2: return p * (size / get_viewport().get_visible_rect().size)
func _input(e: InputEvent) -> void:
	if e is InputEventKey and e.pressed: Keys.mode = "key"
	elif e is InputEventJoypadButton: Keys.mode = "pad"; mouse_on = false; hov = ""
	elif e is InputEventMouseMotion:
		if Input.mouse_mode == Input.MOUSE_MODE_CAPTURED:
			if not Game.hero.lock: Game.cam.turn(e.relative * .0032)
			if Keys.mode == "pad" and e.relative.length() > 3: Keys.mode = "key"
		else:
			mouse_on = true; var p := to_local2(e.position); hov = ""; for b in btn: if b[1].has_point(p): if hov != b[0]: hov = b[0]
			if menu == "map" and e.button_mask & 1: mapo += e.relative; drag_look = 1
			if menu == "settings" and e.button_mask & 1: slide(p)
	elif e is InputEventMouseButton:
		var p := to_local2(e.position)
		if e.button_index in [MOUSE_BUTTON_WHEEL_UP, MOUSE_BUTTON_WHEEL_DOWN] and e.pressed:
			var k := 1.12 if e.button_index == MOUSE_BUTTON_WHEEL_UP else .89
			if menu == "map": cm.zoom(k * k, p)
			else: Game.cam.zoom = clampf(Game.cam.zoom / k, .45, 2.4)
		if e.button_index == MOUSE_BUTTON_LEFT and menu: tap(p, e.pressed)
		elif e.button_index == MOUSE_BUTTON_LEFT and e.pressed and not menu and Game.mode == "play" and Keys.mode != "touch" and Input.mouse_mode != Input.MOUSE_MODE_CAPTURED: Input.mouse_mode = Input.MOUSE_MODE_CAPTURED; Keys.mode = "key"
		if e.pressed and Game.story and (Game.story.busy or is_instance_valid(Film.now)): Game.story.skip = true
	elif e is InputEventScreenTouch: Keys.mode = "touch"; finger(e.index, to_local2(e.position), e.pressed)
	elif e is InputEventScreenDrag: dragf(e.index, to_local2(e.position), e.relative)
func slide(p: Vector2) -> void: for b in btn: if b[0] == row: setv[b[0].substr(2)] = clampf((p.x - b[1].position.x - 250) / (b[1].size.x - 290), 0, 1); store()
func tap(p: Vector2, on: bool) -> void:
	if on:
		if fingers.size() < 2: drag_look = -1
		row = ""
		for b in btn: if b[0].begins_with("s_") and b[0] not in ["s_flip", "s_thread"] and b[1].has_point(p) and p.x > b[1].position.x + 234: row = b[0]
		if menu == "settings": slide(p)
		return
	for b in btn:
		if b[1].has_point(p):
			if b[0] == "close": close_menu()
			elif menu == "map": cm.press(b[0]); Snd.play("ui_select_1", -6)
			else: press(b[0])
			return
	if menu == "map" and drag_look < 0: cm.tap(p)
	drag_look = -1
func finger(i: int, p: Vector2, on: bool) -> void:
	if menu:
		if on: fingers[i] = ["menu", p]; tap(p, true)
		else:
			var down: bool = fingers.get(i, ["none"])[0] == "menu"
			var many := fingers.size() > 1
			fingers.erase(i)
			if many: drag_look = 1; return
			if down: tap(p, false)
		return
	if on:
		if Game.story and (Game.story.busy or is_instance_valid(Film.now)): Game.story.skip = true; return
		if hx: for k in 4: if note_at(k, size.x, size.y).distance_to(p) < 64: note(k); fingers[i] = ["note", p]; return
		if hx: for k in songr: if songr[k].has_point(p): press_song(k); fingers[i] = ["note", p]; return
		for k in tb:
			if tb[k][0].distance_to(p) < tb[k][1] * 1.12:
					fingers[i] = [k, p]; if k == "helix" and hx: Keys.touch.erase("helix"); return
					Keys.touch[k] = true; Keys.press(k); return
		if Game.near and Game.cam.unproject_position(Game.near.p).distance_to(p) < 60: Keys.press("use"); fingers[i] = ["none", p]; return
		if p.x < size.x * .42 and p.y > size.y * .30 and stick_id < 0: stick_id = i; stick0 = p; stickv = Vector2.ZERO; fingers[i] = ["stick", p]
		else: fingers[i] = ["look", p]
	else:
		var k: String = fingers.get(i, ["none"])[0]; fingers.erase(i)
		if i == stick_id: stick_id = -1; stickv = Vector2.ZERO; Keys.stick = Vector2.ZERO; Keys.push = false
		elif k != "helix": Keys.touch.erase(k)
func dragf(i: int, p: Vector2, rel: Vector2) -> void:
	var k: String = fingers.get(i, ["none"])[0]
	if menu == "map" and k == "menu":
		drag_look = 1 if (p - fingers[i][1]).length() > 14 or drag_look == 1 else -1
		if fingers.size() > 1:
			var o := []; for f in fingers: o.append(f)
			var a: Vector2 = fingers[o[0]][1]; var b: Vector2 = fingers[o[1]][1]; var d := a.distance_to(b); fingers[i][1] = p; var d2: float = fingers[o[0]][1].distance_to(fingers[o[1]][1]); if d > 10: cm.zoom(d2 / d, (fingers[o[0]][1] + fingers[o[1]][1]) * .5)
		else: mapo += rel
		return
	if menu == "settings": slide(p); return
	if i == stick_id:
		var v := (p - stick0) / 76.0; Keys.push = v.length() > 1.28; if v.length() > 1.5: stick0 = p - v.normalized() * 76 * 1.5
		stickv = v.limit_length(1.0); Keys.stick = stickv if v.length() > .14 else Vector2.ZERO
	elif k in ["look", "attack", "jump"]: Game.cam.turn(rel * .0052)
	if fingers.has(i) and k != "stick": fingers[i][1] = p
# ---------------------------------------------------------------- sheets
func title(W: float, H: float) -> void:
	for i in 24: draw_rect(Rect2(0, floorf(H * i / 24), W, floorf(H * (i + 1) / 24) - floorf(H * i / 24)), Color(.03, .03, .10, .10 + .42 * absf(i / 23.0 - .45))); 
	var z := Vector2(minf(980, W * .74), 348); var q := Rect2(W * .5 - z.x * .5, H * .5 - 330 + sin(t * .6) * 3.0, z.x, z.y); skin(2, q, 1.0, .445); var y := q.position.y + 168; var k := INKB; blot(Vector2(q.position.x + 96, q.position.y + 84), 250, 2, Color(k, .92), .4); blot(Vector2(q.end.x - 92, q.end.y - 92), 290, 5, Color(k, .92), 2.1); blot(Vector2(q.end.x - 210, q.position.y + 58), 130, 1, Color(k, .85), 4.0); blot(Vector2(q.position.x + 210, q.end.y - 50), 120, 4, Color(k, .8), 1.2)
	txt("God's Rhythm", Vector2(W * .5, y - 4), 116, INKB, fu, 1, 0); var w := 300.0; for i in 61: var x := W * .5 - w + i * 10; var a := sin(x * .045 + t * 1.6) * 11; draw_line(Vector2(x, y + 58 - a), Vector2(x, y + 58 + a), Color(NC[i % 4] * Color(.62, .55, .5), .9), 3); disc(Vector2(x, y + 58 + a), 4.6, INKB); disc(Vector2(x, y + 58 + a), 3.4, GOLD * Color(.85, .8, .7)); disc(Vector2(x, y + 58 - a), 4.6, INKB); disc(Vector2(x, y + 58 - a), 3.4, Color(.36, .52, .72))
	txt("The Open Isles", Vector2(W * .5, y + 128), 50, Color(.43, .09, .05), fu, 1, 0); var by := q.end.y + 44; if Game.has_save(): button("cont", "Continue", Rect2(W * .5 - 160, by, 320, 56), 28); by += 68
	button("new", "Start over? Tap again" if sure else "New journey", Rect2(W * .5 - 160, by, 320, 56), 28); button("settings", "Settings", Rect2(W * .5 - 160, by + 68, 320, 56), 28)
func sheet(W: float, H: float) -> void:
	draw_rect(Rect2(0, 0, W, H), Color(.03, .04, .1, .62))
	if menu == "pause":
		var br := Rect2(W * .5 - 262, H * .5 - 262, 524, 524); skin(1, br, 1.0, .12); corners(br, .78); orn("seal", Vector2(W * .5, br.position.y + 4), .62, 1.0, sin(t * .7) * .03); txt("Rest a while", Vector2(W * .5, br.position.y + 102), 42, Color(.97, .80, .50), fu, 1, 5); var y := br.position.y + 124; for q in [["resume", "Resume"], ["map", "Map of the isles"], ["book", "Journal"], ["settings", "Settings"], ["shrine", "Return to a shrine"], ["quit", "Save and quit"]]: button(q[0], q[1], Rect2(W * .5 - 180, y, 360, 50), 25); y += 60
		return
	var w := minf(W - 60, 1200.0 if menu == "book" else 900.0); var r := Rect2((W - w) * .5, 54, w, H - 140); book(r); button("back", "Back", Rect2(W * .5 - 80, H - 60, 160, 46), 23)
	if menu == "settings":
		txt("Settings", Vector2(W * .5, 104), 40, Color(.45, .2, .06), fu, 1, 0); var y := 116.0
		for q in [["music", "Music"], ["sound", "Sounds"], ["voice", "Voices"], ["look", "Camera speed"], ["detail", "Picture detail"], ["pixel", "Pixel look"], ["flip", "Upside-down look"], ["fly", "Upside-down flight"], ["thread", "Guiding light"]]:
			var b := Rect2(r.position.x + 40, y, w - 80, 52); var l := hot("s_" + q[0], b); if l: draw_rect(b, Color(.9, .6, .2, .22))
			txt(q[1], b.position + Vector2(12, 36), 26, INK, fb, 0, 0)
			if q[0] in ["flip", "fly", "thread"]: txt("On" if setv[q[0]] > .5 else "Off", Vector2(b.position.x + 300, y + 36), 26, Color(.55, .25, .08), fc, 0, 0)
			else: var x0 := b.position.x + 250; var L := b.size.x - 290; skin(3, Rect2(x0 - 12, y + 17, L + 24, 22), 1.0, .2); draw_line(Vector2(x0, y + 28), Vector2(x0 + L * setv[q[0]], y + 28), Color(.95, .58, .16), 5); skin(6 if l else 5, Rect2(x0 + L * setv[q[0]] - 19, y + 9, 38, 38), 1.0, .31)
			y += 51
		txt("Less picture detail runs smoother on a slower phone.", Vector2(W * .5, y + 22), 21, INK, fb, 1, 0)
		return
	var tw := (r.size.x - 60) / 5.0; var tx := r.position.x + 30; for q in [["tasks", "Tasks"], ["moves", "Moves"], ["songs", "Songs"], ["scrolls", "Scrolls"], ["friends", "Friends"]]: var b := Rect2(tx, 66, tw - 11, 44); hot("t_" + q[0], b); plank(b, 1.0 if tab == q[0] else 0.0); txt(q[1], b.get_center() + Vector2(0, 9), 25, Color(1, .95, .8), fc, 1); tx += tw
	var y := 142.0
	if tab == "tasks": tasks(r, H)
	elif tab == "moves":
		var M := [["Go anywhere", "Push the stick in any direction. Push it far to sprint." if Keys.mode == "touch" else "Move in any direction. Hold {sprint} to run faster.", ""], ["Climb", "Walk into any cliff, wall or tree and keep pushing.", ""], ["Roll", "{roll}. Nothing can hurt you in the middle of it.", ""], ["Swim and dive", "{roll} dives, {jump} rises.", ""], ["Rolling Leap", "{jump} during a roll.", "leap"], ["Second Leap", "{jump} again in the air.", "echo"], ["Staff", "Press {attack} up to four times. Hold it for a whirl. In the air it slams down; high up, every blow carries you to your foe.", "staff"], ["The Tidelance", "{attack} hurls water, three times. Hold it, and the great serpent rises. It puts out fire.", "arm_tide"], ["Shepherd's Sling", "{spark} slings a smooth stone at the nearest foe.", "spark"], ["Squirrel Flight", "Hold {jump} while falling. Stick back climbs, forward dives. {roll}: barrel roll. {jump} lets go of the cape, so you can fight, and opens it again.", "glide"], ["Darach", "{call} calls him from anywhere.", "darach"]]
		for m in M:
			var ok: bool = m[2] == "" or Game.flag(m[2]); txt(m[0] if ok else "???", Vector2(r.position.x + 34, y), 23, Color(.45, .2, .06, 1 if ok else .5), fc, 0, 0); var ms := Keys.say(m[1]) if ok else "Not learned yet"; var mz := 27; while mz > 15 and wid(ms, mz, fb) > r.size.x - 280: mz -= 1
			txt(ms, Vector2(r.position.x + 250, y), mz, Color(INK, 1 if ok else .5), fb, 0, 0); y += (H - 250.0) / M.size()
	elif tab == "scrolls": scrolls(r, H)
	elif tab == "songs":
		for k in Game.story.SONGS:
			var s: Array = Game.story.SONGS[k]; var ok := Game.flag("song_" + k); var st = (H - 240) / Game.story.SONGS.size(); var dz := 21; var DL := fold(s[2], dz, r.size.x - 560)
			while DL.size() * (dz + 1) > st - 2 and dz > 14: dz -= 1; DL = fold(s[2], dz, r.size.x - 560)
			txt(s[0] if ok else "A song still lost", Vector2(r.position.x + 34, y + 6), 24, Color(.45, .2, .06, 1 if ok else .5), fc, 0, 0)
			if ok: for q in DL.size(): txt(DL[q], Vector2(r.position.x + 282, y + 5 + (q - (DL.size() - 1) * .5) * (dz + 1)), dz, INK, fb, 0, 0)
			for i in (6 if ok else 0): var c := Vector2(r.end.x - 230 + i * 36, y - 2); disc(c, 15, Color(.2, .1, .05)); disc(c, 13, NC[NL.find(s[1][i])]); txt(s[1][i], c + Vector2(0, 7), 19, Color.WHITE, fc, 1, 0)
			y += (H - 240) / Game.story.SONGS.size()
	else:
		var F := [["Asa", ""], ["Marigold", "saltask"], ["Old Teodor", "netask"], ["Pip", "pipdone"], ["The Messenger", "stone"], ["The Grey Warden", "camp_warden"], ["Darach", "darach"], ["Captain Isolde Brine", "camp_warden"], ["Bosun Tamsin", "dash"], ["Wick", "glide"], ["Oyo", "camp_warden"], ["The Lumari", "lumari"], ["The Moralith", "moralith"], ["Brannoc", "k_gate"], ["Queen Morwenna", "k_queen"], ["Wenna", "k_wenna"], ["The Sea Elder", "elder"], ["Neve", "neve"], ["The Rimewing", "rimewing"], ["The Maestro", "camp_maestro"], ["Edda the Miller", "qs_q_sacks"], ["Bessa", "qs_q_cats"], ["Ilse the Healer", "qs_q_blooms"], ["Old Harl", "qs_q_light"], ["Brenna Bellringer", "qs_q_bells"], ["Corin the Trader", "qs_q_ambush"], ["Wren the Mapmaker", "qs_q_map"], ["Sigga of the Pass", "qs_q_fires"], ["Ser Darro", "qs_q_sword"], ["Nan Perrin", "qs_q_fruit"], ["Hilde the Carpenter", "rebuilt"], ["Quill the Lorekeeper", "quill"], ["The First Singer", "scrolls"]]; for i in F.size(): var ok: bool = F[i][1] == "" or Game.flag(F[i][1]); var c := Vector2(r.position.x + 12 + (w - 24) * (i % 8 + .5) / 8, 172 + (i / 8) * (H - 236) / 4); img(F[i][0] if ok else "dim " + F[i][0], c, minf(.46, (H - 236) / 4 / 262)); txt(F[i][0].replace("Captain Isolde Brine", "The Captain") if ok else "?", c + Vector2(0, minf(64, (H - 236) / 8 + 4)), 16, INK, fb, 1, 0)
## the journal: what there is to do, which one the light leads to, and what he has found so far
func tasks(r: Rect2, H: float) -> void:
	var y := 128.0; var w := r.size.x - 48; var L: Array = Game.main.wilds.journal(); var hh := minf(84.0, (H - 358) / L.size())
	for q in L:
		var b := Rect2(r.position.x + 24, y, w, hh - 6); var l := hot("j_" + q[0], b); draw_rect(b, Color(.95, .70, .28, .34) if q[3] else Color(.9, .6, .2, .20) if l else Color(.5, .3, .1, .08)); var c := b.position + Vector2(24, b.size.y * .5)
		for z in [[12.0, Color(.25, .10, .05)], [8.5, Color(.98, .42, .16) if q[3] else Color(.75, .62, .45)]]: var k: float = z[0]; wedge(PackedVector2Array([c + Vector2(0, -k), c + Vector2(k * .8, 0), c + Vector2(0, k), c + Vector2(-k * .8, 0)]), z[1])
		txt(q[1], b.position + Vector2(50, hh * .36), 22, Color(.45, .2, .06), fc, 0, 0); var s := Keys.say(q[2]); var sz := 22; while sz > 14 and wid(s, sz, fb) > w - 66: sz -= 1
		if s != "": s = s[0].to_upper() + s.substr(1)
		txt(s, b.position + Vector2(50, hh * .74), sz, INK, fb, 0, 0); if q[3] and L.size() > 1: txt("The light leads here", Vector2(b.end.x - 14, b.position.y + hh * .34), 17, Color(.62, .26, .06), fb, 2, 0)
		y += hh
	if L.size() > 1: txt("Tap a task to follow it." if Keys.mode == "touch" else "Choose a task to follow it.", Vector2(r.get_center().x, y + 16), 18, Color(INK, .8), fb, 1, 0)
	var W2: Node3D = Game.main.wilds; var C := [["Verses", [Game.num("verses"), W2.total()]], ["Memories", W2.count("echo")], ["Singing stones", W2.count("chime")], ["Wind runs", W2.count("race")], ["Glimmerhares", W2.count("hare")], ["Wrecked carts", W2.count("wagon")], ["People helped", W2.count("q_")], ["Bell shards", W2.count("shard")], ["Old scrolls", [Game.num("scrolls"), 10]], ["Homes rebuilt", [Game.num("rebuilt"), Game.num("rebuilt")]], ["Animals met", [Wild.K.keys().filter(func(k): return Game.flag("met_" + k)).size(), Wild.K.size()]]]; var y0 := r.end.y - 160
	draw_line(Vector2(r.position.x + 30, y0 - 14), Vector2(r.end.x - 30, y0 - 14), Color(.5, .3, .1, .5), 2)
	for i in C.size(): var c := Vector2(r.position.x + 22 + (r.size.x - 44) * (i % 6 + .5) / 6, y0 + 24 + (i / 6) * 56); txt("%d / %d" % C[i][1] if i != 9 else str(C[i][1][0]), c, 27, Color(.55, .25, .08), fc, 1, 0); txt(C[i][0], c + Vector2(0, 24), 21, INK, fb, 1, 0)
## what the First Singers left behind
func scrolls(r: Rect2, H: float) -> void:
	var n := Game.num("scrolls"); var y := 140.0; var st := (H - 235.0) / 10.0
	for i in 10:
		var x: String = Game.story.lines[Game.main.wrath.SCROLL[i]][1] if i < n else "Still hidden in the ground. It opens when the isles shake."; txt(str(i + 1), Vector2(r.position.x + 40, y + st * .5), 24, Color(.55, .25, .08, 1.0 if i < n else .4), fc, 1, 0); var sz := 21; var L := fold(x, sz, r.size.x - 110); while L.size() > 2 and sz > 13: sz -= 1; L = fold(x, sz, r.size.x - 110)
		for j in L.size(): txt(L[j], Vector2(r.position.x + 74, y + st * .5 + (j - (L.size() - 1) * .5) * (sz + 1) - 2), sz, Color(INK, 1.0 if i < n else .45), fb, 0, 0)
		y += st
func track(id: String) -> void:
	if id == "": Game.flags.erase("track")
	else: Game.put("track", id)
	Snd.play("ui_quest", -4); goal()
func draw_credits(W: float, H: float) -> void:
	cred += get_process_delta_time(); var a := smoothstep(0, 2, cred) * (1 - smoothstep(20, 22, cred)); draw_rect(Rect2(0, 0, W, H), Color(.02, .02, .08, .6 * a)); var L := ["God's Rhythm", "The Open Isles", "", "The isles sing again.", "", "Thank you for playing.", "", "Every shore, peak and song is still yours to find."]; for i in L.size(): txt(L[i], Vector2(W * .5, H * .3 + i * 46), 60 if i == 0 else 32, Color(1, .95, .8, a), fu if i < 2 else fb, 1, 8)
	if cred > 22: cred = 0

# ---------------------------------------------------------------- the phone's own buttons
func _notification(w: int) -> void:
	if w == NOTIFICATION_WM_GO_BACK_REQUEST:
		if menu == "title": get_tree().quit()
		elif menu in ["pause", "map"]: close_menu()
		elif menu in ["settings", "book"]: press("back")
		elif menu == "" and Game.mode == "play" and not Game.hero.lock: open_menu("pause")
	elif w in [NOTIFICATION_APPLICATION_PAUSED, NOTIFICATION_WM_CLOSE_REQUEST]:
		if Game.mode == "play": Game.keep()
		if w == NOTIFICATION_APPLICATION_PAUSED and menu == "" and Game.mode == "play" and not Game.hero.lock: open_menu("pause")
	elif w == NOTIFICATION_APPLICATION_FOCUS_OUT: let_loose()
## a leather sling with its stone
func sling_icon(p: Vector2, q: float) -> void:
	var k := q / 40.0; var L := PackedVector2Array(); for i in 13: var u := i / 12.0; L.append(p + Vector2(lerpf(-15, 9, u), -17 + 30 * u - 9 * sin(u * PI)) * k)
	var M := PackedVector2Array(); for i in 13: var u := i / 12.0; M.append(p + Vector2(lerpf(-6, 17, u), -20 + 27 * u + 3 * sin(u * PI)) * k)
	for z in [[4.6, Color(.20, .10, .05)], [2.6, Color(.78, .52, .28)]]: poly(L, z[1], z[0] * k); poly(M, z[1], z[0] * k)
	disc(p + Vector2(12, 11) * k, 10.5 * k, Color(.24, .13, .07)); disc(p + Vector2(12, 11) * k, 8.6 * k, Color(.60, .38, .20)); disc(p + Vector2(12.5, 9.5) * k, 6.2 * k, Color(.62, .66, .72)); disc(p + Vector2(10.8, 7.8) * k, 2.6 * k, Color(.90, .93, .96))
# ---------------------------------------------------------------- the films
var film := 0.0; var film_to := 0.0; var reely := .74; var rt := ["", ""]; var rk := -1.0; var rfade := 1.0
## how much strength is left in his fingers
var grip := -1.0; var gript := 0.0
func gripping(W: float, H: float) -> void:
	var w := 520.0; var y := H - 150.0; var x := W * .5 - w * .5; var lo := grip < .3; var c := Color(1, .36, .22) if lo else Color(1, .78, .34); var j := Vector2(sin(t * 61.0), sin(t * 47.0)) * (4.0 if lo else 1.2)
	skin(3, Rect2(Vector2(x - 16, y - 15) + j, Vector2(w + 32, 60)), 1.0, .5); draw_rect(Rect2(Vector2(x, y) + j, Vector2(w, 30)), Color(.07, .03, .015, .9)); draw_rect(Rect2(Vector2(x, y) + j, Vector2(w * grip, 30)), c); draw_rect(Rect2(Vector2(x, y) + j, Vector2(w * grip, 11)), Color(1, 1, 1, .22 + .4 * gript)); txt("TAP!" if Keys.mode == "touch" else Keys.name_of("use"), Vector2(W * .5, y - 24) + j, 38 + int(gript * 14.0), Color(1, .96, .84), fc, 1, 8)
func reel(a: String, b: String) -> void: rt = [a, b]; rk = 0.0
func unreel() -> void: if rk >= 0.0: rk = maxf(rk, 90.0)
func bars(W: float, H: float) -> void:
	var b := H * .105 * smoothstep(0.0, 1.0, film); draw_rect(Rect2(-90, 0, W + 180, b), Color(.01, .01, .02)); draw_rect(Rect2(-90, H - b, W + 180, b + 2), Color(.01, .01, .02))
	if rk < 0.0: return
	rk += get_process_delta_time(); if rk > 4.2 and rk < 80.0: rk = 90.0; rfade = 1.0
	var out := rk > 80.0
	if out: rfade = move_toward(rfade, 0.0, get_process_delta_time() * 1.8)
	else: rfade = 1.0
	var k := smoothstep(0.0, .5, rk) if not out else minf(rfade, film); if out and k <= .02: rk = -1.0; return
	var u := 1.0 - pow(1.0 - minf(1.0, rk), 3.0) if not out else 1.0; var x := W * .075; reely = lerpf(reely, .56 if dx else .74, minf(1.0, get_process_delta_time() * 5.0)) if rk > .08 else .56 if dx else .74; var y := H * reely; var wt := maxf(wid(rt[0], 62, fc), wid(rt[1], 30, fb)) + 60.0
	var dc_ := Color(.02, .02, .04, .66 * k); var no := Color(.02, .02, .04, 0.0); var xr := x + wt + 170.0; draw_polygon(PackedVector2Array([Vector2(-90, y - 84), Vector2(xr, y - 84), Vector2(xr, y - 30), Vector2(-90, y - 30)]), PackedColorArray([no, no, no, dc_])); draw_polygon(PackedVector2Array([Vector2(-90, y - 30), Vector2(xr, y - 30), Vector2(xr, y + 70), Vector2(-90, y + 70)]), PackedColorArray([dc_, no, no, dc_]))
	txt(rt[0], Vector2(x - 24.0 * (1.0 - u), y), 62, Color(1, .90, .66, k), fc, 0, 5); draw_rect(Rect2(x, y + 15, (wt - 40) * u, 3), Color(1, .78, .36, k)); txt(rt[1], Vector2(x + 18.0 * (1.0 - u), y + 54), 30, Color(1, .97, .90, k * smoothstep(.25, .8, rk) if not out else k), fb, 0, 4)


class_name Turn extends Node3D
## Nobody is killed. When the last blow falls, what the silence had laid on him cracks, light comes down, and he stands there as he was before: a villager, a guard, a songbird, the keeper of the woods, a father.
const GOOD := {"husk": ["rowan", "elsie", "davin"], "sentry": ["alaric"], "warden": ["keeper"], "maestro": ["edran"]}
const TALL := {"rowan": 1.78, "elsie": 1.66, "davin": 1.72, "alaric": 1.90, "keeper": 2.55, "edran": 1.86}
const FACE := {"rowan": "Rowan", "elsie": "Elsie", "davin": "Davin", "alaric": "Sir Alaric", "keeper": "The Guardian", "edran": "Edran"}
const NAMES := {"rowan": ["Rowan", "Ewan", "Bram", "Colm", "Owen", "Tavish", "Hob", "Martin"], "elsie": ["Elsie", "Isla", "Nora", "Mairi", "Ada", "Greta", "Ruth", "Hanna"], "davin": ["Davin", "Finn", "Rory", "Lewis", "Jory", "Tam", "Neil", "Silas"], "alaric": ["Sir Alaric", "Sir Cedric", "Sir Godwin", "Sir Brandt", "Sir Ector", "Sir Lowen"], "keeper": ["The Guardian"], "edran": ["Edran"]}
const SAYS := {"rowan": 2, "elsie": 2, "davin": 2, "alaric": 2, "keeper": 1, "edran": 1}
const CRUST := {"husk": [Color(.34, .29, .24), Color(.52, .47, .41)], "sentry": [Color(.45, .46, .50), Color(.66, .67, .70)], "warden": [Color(.24, .22, .26), Color(.40, .36, .38)], "maestro": [Color(.10, .07, .13), Color(.30, .20, .34)], "wisp": [Color(.60, .62, .70), Color(.80, .82, .90)]}
static var used := {}
var f: Foe; var who := ""; var nm := ""; var nb: Body; var bird: MeshInstance3D; var bm: ShaderMaterial; var tm := -1.0; var did := {}; var chip := 0.0; var line := ""; var film := false; var d := Vector3.BACK; var T := 1.7; var long := 0.0
static func of(foe: Foe) -> Turn: var n := Turn.new(); n.f = foe; foe.turn = n; foe.add_child(n); return n
## the one he becomes, hidden still
func ready_() -> void:
	T = f.high
	if f.kind == "wisp": make_bird(); return
	var L: Array = GOOD[f.kind]; var c: int = used.get(f.kind, randi() % 3); used[f.kind] = c + 1; who = L[c % L.size()]; var k: int = used.get(who, 0); used[who] = k + 1; nm = NAMES[who][k % NAMES[who].size()]; var s := 1.0 + .035 * sin(k * 2.4 + c) * float(k > 0)
	nb = Body.make(who, TALL[who] * s); nb.nm = FACE[who]; nb.veil = 1.0; f.add_child(nb); nb.rotation.y = f.face; nb.play("idle", 0.0)
	if k > 0 and who in ["rowan", "elsie", "davin", "alaric"]: for m in nb.mats: m.set_shader_parameter("cloth", Vector2([0.0, 1.9, -1.2, 2.9, .8, -2.2][k % 6], [1.0, .9, 1.1, .85, 1.05, .95][k % 6]))
	if who == "alaric": for m in nb.mats: m.set_shader_parameter("metal", .8)
func make_bird() -> void:
	var m: Node3D = (load("res://people/songbird.glb") as PackedScene).instantiate(); f.add_child(m); bird = m.find_children("*", "MeshInstance3D", true, false)[0]; bm = Kit.sm("bird"); bm.set_shader_parameter("tex", (bird.mesh.surface_get_material(0) as BaseMaterial3D).albedo_texture); bm.set_shader_parameter("ghost", 1.0); bird.material_override = bm; bird.extra_cull_margin = 1.0; m.scale = Vector3.ONE * .48; m.position.y = .75; f.bird = m
static func quiet_now() -> bool:
	var h: Player = Game.hero; return not is_instance_valid(Film.now) and Game.mode == "play" and not Game.inside and not Game.story.busy and not h.lock and not h.gone and not Game.hud.menu and not h.mount and (h.boat or h.st in ["ground", "air", "attack", "roll", "hurt", "swim"])
## others of his kind still fighting near by? then the eye does not leave the hero, unless it is the first time
func alone() -> bool:
	for o in Game.foes: if is_instance_valid(o) and o != f and o.alive() and o.on and o.global_position.distance_to(f.global_position) < 45.0: return false
	return true
func begin(must := false) -> void:
	ready_(); tm = 0.0; var n: int = Game.num("good_" + f.kind); film = must or quiet_now() and (n == 0 or alone()); var p := f.global_position; var h: Player = Game.hero; var u := h.global_position - p; u.y = 0; u = u.normalized() if u.length() > .1 else Vector3(sin(f.face), 0, cos(f.face)); f.face = atan2(u.x, u.z)
	if who: var k: int = Game.num("said_" + who); Game.put("said_" + who, k + 1); line = "freed_%s_%d" % [who, 1 + k % SAYS[who] if who != "elsie" or nm == "Elsie" else 1]
	Snd.at("sfx_unbound", p, 5) if not film else Snd.play("sfx_unbound", 3)
	if not film: return
	Game.put("good_" + f.kind, n + 1); var L := 0.0; if line: L = (load("res://audio/voice/%s.mp3" % line) as AudioStream).get_length()
	long = 2.15 + L + .35 if n < 3 or f.boss else 3.7
	if who == "": long = 4.6
	Film.freeze(long + .4); var s := u.cross(Vector3.UP); var hi: float = TALL.get(who, 1.2); d = Film.clear_way(p + Vector3(0, .8, 0), 4.2, 1.0, (u + s * .75).normalized()); if d.dot(u) < .15: d = (u + s * .75).normalized()
	h.face = atan2(-u.x, -u.z); h.lastface = h.face; var M := []; if who == "": M.append([1.7, func(): Film.title("A Songbird", "It was never a thief. It had lost its own song")])
	reel = Film.roll(long, eye.bind(u, hi), M, func(): reel = null; Snd.hush(); Game.hud.speak("", ""); Game.main.near_faces(false))
func eye(t: float, u: Vector3, hi: float) -> Array:
	var p := f.global_position if is_instance_valid(f) else Game.hero.global_position; var up := Vector3.UP; var k := maxf(1.0, T / 1.9)
	if who == "": var a := p + up * .9; var w := smoothstep(1.2, 2.6, t); return [Film.over_land(a + d.rotated(up, .25 * t) * lerpf(3.0, 1.9, w) + up * .35, .5), a, 44.0]
	if t < 1.25: return [Film.over_land(p + d * (3.8 - .35 * t) * k + up * T * .46, .35), p + up * T * .62, 46.0]
	if t < 2.35: var w := (t - 1.25) / 1.1; return [Film.over_land(p + d.rotated(up, .55 * w) * lerpf(2.9, 3.3, w) * k + up * lerpf(T * .46, hi * .72, w), .35), p + up * lerpf(T * .56, hi * .60, w), 48.0]
	var z := clampf((t - 2.35) / maxf(.1, long - 2.35), 0.0, 1.0); var g := hi / 1.75; var hd := nb.bone("Head") + up * .07 * g if nb else p + up * hi * .9; return [Film.over_land(hd + d.rotated(up, .38 - .16 * z) * (1.55 - .18 * z) * g - up * .05, .4), hd.lerp(p + up * hi * .8, .28), 34.0]
var reel = null # the film he is seen in; once it is over, or skipped, he says nothing more: else his words would stay for ever
func once(k: String, at: float) -> bool:
	if tm < at or did.has(k): return false
	did[k] = 1; return true
func _process(dt: float) -> void:
	if tm < 0.0 or not is_instance_valid(f): return
	tm += dt; var fx = Game.fx; var p := f.global_position; var up := Vector3.UP; var C: Array = CRUST[f.kind]; var hi: float = TALL.get(who, 1.0); var mid := p + up * T * (.5 if who else .8); var s := clampf(T / 1.8, .5, 1.7)
	if tm < 1.25: # the crust cracks, light comes through
		var g := tm / 1.25; var q := Color(1, .80, .45) * (g * g * (1.0 + .35 * sin(tm * 38.0)))
		if f.body: f.body.glow = q; f.body.grey = .62 * (1.0 - g * .6)
		elif f.wmat: f.wmat.set_shader_parameter("glow", q)
		chip -= dt; while chip < 0.0: chip += .05 - .032 * g; var a := randf() * TAU; var o := Vector3(cos(a), 0, sin(a)); var b := p + o * .34 * s + up * T * randf_range(.1, .95); fx.put(5, b, o * randf_range(.6, 2.2) + up * randf_range(.2, 1.6), randf_range(.06, .17) * s, .04, randf_range(.6, 1.1), C[randi() % 2], 11, randf_range(-9, 9), .2); fx.put(7, b, o * .6 + up * .8, .09, .02, .7, Color(1, .86, .52), 0, 0, .4)
	if once("burst", 1.25):
		fx.put(10, mid, Vector3.ZERO, .6, 5.5 * s, .85, Color(1, .88, .60)); fx.put(8, mid, Vector3.ZERO, .5, 3.6 * s, .24, Color(1, .96, .84)); fx.put(2, p + up * .2, Vector3.ZERO, .6, 7.0 * s, .8, Color(1, .90, .62, .9)); Game.stir(p, 4.0 * s); Grace.beam(p, .85 * s, 2.7, Color(1, .88, .60), 26.0); Snd.at("sfx_restore_%d" % (1 + randi() % 2), p, 1); if film: Film.kick(.5); Game.rumble(.5, .3)
		for i in 44: var a := randf() * TAU; var o := Vector3(cos(a), 0, sin(a)); fx.put(5, p + o * .3 * s + up * T * randf_range(.05, 1.0), o * randf_range(2.5, 7.0) + up * randf_range(1.0, 5.5), randf_range(.08, .26) * s, .06, randf_range(.8, 1.5), C[randi() % 2], 14, randf_range(-10, 10), .2)
		for i in 26: fx.put(7, mid + fx.rv(.5 * s), up * randf_range(.6, 2.2) + fx.rv(.7), .13, .02, randf_range(1.0, 2.4), [Color(1, .88, .55), Color(.75, .93, 1)][i % 2], -.2)
		if who: nb.rotation.y = f.face; nb.play("idle", 0.0)
	if tm > 1.25: # and there he is
		var o := clampf((tm - 1.25) / .30, 0, 1); var n := clampf((tm - 1.30) / .55, 0, 1); var g := Color(1, .86, .58) * pow(1.0 - clampf((tm - 1.3) / 1.5, 0, 1), 2.0) * 1.3
		if who: if is_instance_valid(f.body) and f.body != nb: f.body.veil = o
		if who: nb.veil = 1.0 - n; nb.glow = g; nb.rotation.y = f.face
		elif bm: f.wmat.set_shader_parameter("ghost", o); bm.set_shader_parameter("ghost", 1.0 - n); bm.set_shader_parameter("glow", g)
		if once("swap", 1.9):
			if who: f.body.queue_free(); f.body = nb; f.high = hi
			elif is_instance_valid(f.mesh): f.mesh.visible = false
		if once("say", 2.1):
			if who: nb.play("talk", .45, 1.1)
			else: Snd.at("sfx_songbird", p, 5)
			if film and line and is_instance_valid(reel): Game.main.near_faces(true); Snd.say(line); Game.hud.speak(nm, Game.story.lines[line][1], FACE[who])
	if tm > maxf(2.6, long): done()
func done() -> void: f.turn = null; f.t = 0.0; f.st = "free"; f.goal = f.global_position; tm = -1.0; queue_free()
## as he is found again later, where he was freed: no show
func at_once() -> void:
	ready_()
	if who: nb.veil = 0.0; f.body.queue_free(); f.body = nb; f.high = TALL[who]
	else: bm.set_shader_parameter("ghost", 0.0); f.mesh.visible = false
	f.turn = null; queue_free()

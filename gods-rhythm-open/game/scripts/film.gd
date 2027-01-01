class_name Film extends Node
## A short film in the middle of the game: black bars, its own eye, a title. While it runs nothing can hurt him; any button ends it, and what had to happen in it still happens.
static var now: Film
const MEET := {"husk": ["Husk", "One of the silenced. Strike in time, and he remembers his song"], "sentry": ["Stone Sentry", "It hides behind its shield. Hold your blow, and break through"], "wisp": ["Wisp", "A thief of songs. It keeps its distance: bring it down with the sling"], "warden": ["The Grey Warden", "Once the guardian of the Whispering Woods"], "umbral": ["The Umbralith", "Brother of the Moralith. Once he sang"], "maestro": ["The Maestro", "Master of dark arts, and of the Silent Organ"], "hushfin": ["Hushfin", "A hunter of the deep, hollowed out by the silence"]}
var tm := 0.0; var long := 5.0; var eye: Callable; var marks := []; var done: Callable; var jolt := 0.0; var over := false
static func can(ground := true) -> bool:
	var h: Player = Game.hero
	return not is_instance_valid(now) and Game.mode == "play" and not Game.inside and not Game.story.busy and not h.lock and not h.gone and not Game.hud.menu and Game.hud.card.is_empty() and (not ground or h.st == "ground" and not h.mount and not h.boat)
## s: how long. e(t) says where the eye is: [place, looks at, how wide]. m: [when, what, must it happen even if he skips]
static func roll(s: float, e: Callable, m := [], d := Callable()) -> Film:
	var f := Film.new(); f.long = s; f.eye = e; f.marks = m; f.done = d; now = f; if Game.story: Game.story.skip = false
	Game.main.add_child(f); return f
static func over_land(p: Vector3, up := .4) -> Vector3: p.y = maxf(p.y, maxf(World.h(p.x, p.z), Game.sea.height(p.x, p.z) if Game.sea else -99.0) + up); return p
## the side from which no tree, bush or hill stands between the eye and c. first: the side he would like best
static func clear_way(c: Vector3, r: float, up: float, first: Vector3) -> Vector3:
	var best := first; var low := 1e9; var T: Array = Game.main.flora.trees(c, r + 5.0); var a0 := atan2(first.x, first.z)
	for i in 16:
		var a := a0 + ceilf(i * .5) * (1.0 if i % 2 else -1.0) * TAU / 16.0; var d := Vector3(sin(a), 0, cos(a)); var e := over_land(c + d * r + Vector3(0, up, 0), .9); var bad := i * .12
		for q in T: var o := Geometry3D.get_closest_point_to_segment(q[0], Vector3(e.x, q[0].y, e.z), Vector3(c.x, q[0].y, c.z)); var l: float = o.distance_to(q[0]); var far: float = o.distance_to(Vector3(c.x, q[0].y, c.z)); if far > 2.6: bad += maxf(0.0, (2.2 if q[1] == "bush" else 3.6) * q[3] - l) * (1.0 + 2.2 * far / r)
		for z in [.35, .7]: var m := e.lerp(c + Vector3(0, 1.0, 0), z); bad += maxf(0.0, World.h(m.x, m.z) + .3 - m.y) * 4.0
		if bad < low: low = bad; best = d
	return best
static func title(a: String, b := "") -> void: Game.hud.reel(a, b)
func _ready() -> void: Game.hud.film_to = 1.0; Game.hud.film = maxf(Game.hud.film, .6); process_priority = 5; hold(); look()
func hold() -> void: var h: Player = Game.hero; h.lock = true; h.velocity.x = 0; h.velocity.z = 0; h.inv = maxf(h.inv, 1.0)
func look() -> void:
	var s: Array = eye.call(tm); var j := jolt * .16; s[0] += Vector3(sin(tm * 47.0), sin(tm * 53.0), sin(tm * 41.0)) * j; var S := [s[0], s[1], 99.0, s[2]]; Game.cam.shot = S; Game.cam.position = S[0]; Game.cam.look_at(S[1]); Game.cam.fov = S[3]
func _process(dt: float) -> void:
	if over: return
	tm += dt; jolt = maxf(0.0, jolt - dt * .9); hold()
	for m in marks.duplicate(): if tm >= m[0]: marks.erase(m); m[1].call()
	if tm > .5 and (Keys.hit("use") or Keys.hit("jump") or Keys.hit("attack") or Keys.hit("roll") or Game.story and Game.story.skip):
		for q in ["use", "jump", "attack", "roll"]: Keys.eat(q)
		tm = long; Game.story.skip = false
	if tm >= long: end(); return
	look()
func end() -> void:
	over = true; for m in marks: if m.size() > 2 and m[2]: m[1].call()
	now = null; Game.cam.shot = []; Game.hud.film_to = 0.0; Game.hud.unreel(); var h: Player = Game.hero; h.lock = false; h.inv = 1.0; if done.is_valid(): done.call()
	queue_free()
# ---------------------------------------------------------------- the first time he meets one of them
static func meet(f: Node3D) -> void:
	var k: String = f.kind; if not MEET.has(k) or Game.flag("met_" + k) or k == "maestro" or not can(k != "hushfin"): return
	Game.put("met_" + k)
	if k == "hushfin": fin(f); return
	if f.boss: tyrant(f); return
	var h: Player = Game.hero; var u := h.global_position - f.global_position; u.y = 0; u = u.normalized(); var s := u.cross(Vector3.UP); var T: float = f.high; freeze(3.5); h.face = atan2(-u.x, -u.z); h.lastface = h.face; Snd.play("scene_sting", 1)
	roll(3.4, func(t: float) -> Array:
		var a: Vector3 = f.global_position if is_instance_valid(f) else h.global_position
		if t < 1.5: return [over_land(a + u * (3.5 - t * .5) + s * .9 + Vector3(0, T * .52, 0)), a + Vector3(0, T * .64, 0), 42.0]
		var w := (t - 1.5) / 1.9; return [over_land(h.global_position - u * -(2.9 + w * .5) - s * 1.25 + Vector3(0, 1.75, 0), .8), a.lerp(h.global_position, .15) + Vector3(0, 1.0, 0), 46.0],
		[[.22, func(): title(MEET[k][0], MEET[k][1])], [.35, func(): Snd.play("husk_alert" if k != "sentry" else "sfx_sentry", 0); kick(.5)]])
static func freeze(s: float) -> void: for z in Game.foes: if is_instance_valid(z) and "hold" in z: z.hold = s
## a great one: his feet, his face, the two of them. The dark circle under him is his own craft, never the hero's
static func tyrant(f: Node3D, d := Callable()) -> void:
	var k: String = f.kind; var h: Player = Game.hero; var u := h.global_position - f.global_position; u.y = 0; var far := u.length(); u = u.normalized(); var s := u.cross(Vector3.UP); var T: float = f.high; var a: Vector3 = f.global_position; freeze(7.4); h.face = atan2(-u.x, -u.z); h.lastface = h.face; Snd.play("scene_boss", 3); f.face = atan2(u.x, u.z); var side := clear_way(a.lerp(h.global_position, .45), clampf(far * .85 + 4.0, 8.0, 15.0), 2.6, s)
	roll(7.2, func(t: float) -> Array:
		if t < 2.1: var w := smoothstep(.5, 2.1, t); return [flat(a, u * (3.7 + .5 * w) + s * 1.3, .32 + .5 * w), a + Vector3(0, lerpf(.35, T * .72, w), 0), 50.0]
		if t < 3.7: return [flat(a, u * (2.9 - (t - 2.1) * .28) * (T / 2.9) - s * .7, T * .50), a + Vector3(0, T * .84, 0), 44.0]
		if t < 5.6: var g := (t - 3.7) * .16; var m := a.lerp(h.global_position, .45); return [flat(m, side.rotated(Vector3.UP, g - .1) * clampf(far * .85 + 4.0, 8.0, 15.0), 2.6), m + Vector3(0, 1.5, 0), 48.0]
		return [flat(h.global_position, u * 3.4 - s * 1.4, 2.0), a + Vector3(0, T * .5, 0), 46.0],
		[[1.9, func(): f.say("slam" if k == "warden" else "cast", .1, 1.0, 0.0)], [2.15, func(): show_off(k, a)]], d)
static func kick(v: float) -> void: if is_instance_valid(now): now.jolt = v
static func show_off(k: String, a: Vector3) -> void:
	title(MEET[k][0], MEET[k][1]); Snd.play("warden_roar_1" if k == "warden" else "sfx_organ", 3); Game.rumble(.9, .6); kick(1.6); Game.fx.slam(a, 5.0)
	if k == "maestro": Spell.seal(a, Color(.62, .30, .95), Color(.25, .10, .5), 5.0, 4.6)
static func flat(a: Vector3, o: Vector3, up: float) -> Vector3: var p := a + o; p.y = a.y + up; return over_land(p, .3) if a.y - World.h(a.x, a.z) < 1.5 else p
static func fin(f: Node3D) -> void:
	var h: Player = Game.hero; Snd.play("scene_sting", 1, .8)
	roll(3.6, func(t: float) -> Array:
		var a: Vector3 = f.global_position if is_instance_valid(f) else h.global_position; var d = h.global_position - a; d.y = 0; d = d.normalized(); var s: Vector3 = d.cross(Vector3.UP); var y: float = maxf(Game.sea.height(a.x, a.z), a.y)
		if t < 1.9: var e = a - d * 5.2 + s * 3.4; e.y = y + 1.1; return [e, Vector3(a.x, y, a.z) + d * 2.0, 46.0]
		var q = h.global_position - d * -4.6 - s * 1.8; q.y = maxf(y, h.global_position.y) + (3.4 if h.boat else 1.9); return [q, Vector3(a.x, y + .2, a.z), 48.0],
		[[.22, func(): title(MEET.hushfin[0], MEET.hushfin[1])]])

## the first time a hunter of the deep goes for him: he sees who stands guard. It charges, jaws out of the water; one of the Lumari leaps and strikes it down; the others leap beside him
static func guard(f: Node3D) -> void:
	if Game.flag("ward_film") or not can(false) or not Game.main.pod.pod[0].visible: return
	Game.put("ward_film"); Snd.play("scene_sting", 0, 1.1); var h: Player = Game.hero; var b = h.boat; var k := 1.0 if b else .66; if b: b.v = minf(b.v, 9.0)
	var P: Array = Game.main.pod.pod; var fw := Vector3(sin(b.face), 0, cos(b.face)) if b else Vector3(sin(h.face), 0, cos(h.face)); var w := Vector3(fw.z, 0, -fw.x); if w.dot(f.global_position - h.global_position) < 0.0: w = -w
	f.puppet = true; f.st = "aim"; for l in P: l.puppet = true; l.prey = null; l.airy = false
	const T := 2.0; var m := {"t": 0.0, "wet": [false, false, false]}
	var base := func() -> Vector3: var q: Vector3 = b.global_position if b else h.global_position; q.y = Game.sea.height(q.x, q.z) if b or h.dep_now() < 2.6 else q.y; return q
	var go_ := func(l, p: Vector3, dt: float, i: int) -> void: # wherever one of them breaks the surface the water flies
		var a: Vector3 = l.global_position; var s: float = Game.sea.height(p.x, p.z); l.act(p, p - a if p.distance_to(a) < 6.0 else fw, dt); var wet := p.y < s; if wet != m.wet[i]: m.wet[i] = wet; Game.fx.splash(Vector3(p.x, s, p.z), 2.2); Game.fx.ring(Vector3(p.x, s + .05, p.z), 3.0); Snd.at("sfx_splash", p, 0, randf_range(.85, 1.1))
	roll(5.4, func(t: float) -> Array:
		var dt: float = clampf(t - m.t, 0.0, .1); m.t = t; var q: Vector3 = base.call(); var up := Vector3.UP
		if is_instance_valid(f) and dt > 0.0:
			if t < T:
				var u := t / T; var y := lerpf(-.12, .55, smoothstep(.45, 1.0, u)); f.act(q + w * lerpf(16.5, 8.6, pow(u, 1.5)) * k + up * y, -w + up * lerpf(0.0, .28, smoothstep(.6, 1.0, u)), dt); if randf() < dt * 40.0: Game.fx.put(1, f.global_position - w * 1.6 + up * .3, -w * 4.0 + Vector3(randf_range(-2, 2), randf_range(1, 4), randf_range(-2, 2)), .16, .05, .7, Color(.93, .99, 1, .9), 10)
			else: var z := t - T; f.act(q + w * (8.6 + 13.0 * (1.0 - exp(-z * 1.3))) * k + fw * -3.0 * z + up * maxf(.55 + 4.6 * z - 5.6 * z * z, -4.0), -w + up * .3, dt, z * 5.0)
		if dt > 0.0:
			var z0 := (t - .95) / (T - .95); var p0 := q + fw * lerpf(11.0, .9, z0) * k + w * lerpf(3.4, 7.6, z0) * k + up * (-1.6 + 6.4 * z0 - 4.0 * z0 * z0) if z0 > 0.0 else q + fw * 11.0 * k + w * 3.4 * k - up * 1.6; go_.call(P[0], p0, dt, 0)
			for i in [1, 2]: var z1 = (t - 3.05 - .28 * (i - 1)) / 1.25; var sd := 1.0 if i == 1 else -1.0; go_.call(P[i], q + fw * lerpf(-6.5, 7.5, z1) * k + w * sd * 3.9 * k + up * (-1.3 + 4.0 * (2.9 if i == 1 else 3.4) * z1 * (1.0 - z1) if z1 > 0.0 and z1 < 1.0 else -1.3), dt, i)
		var g: Vector3 = f.global_position if is_instance_valid(f) else q + w * 9.0
		if t < 1.2: return [q + w * 6.6 * k + fw * 2.2 * k + up * 1.0, g + up * .35, 36.0]
		if t < 3.0: return [q + w * 10.4 * k + fw * 9.8 * k + up * 1.7, q + w * 5.6 * k + up * 1.5, 47.0]
		return [q + w * 11.5 * k + fw * 7.5 * k + up * 2.3, q + up * 1.5, 47.0],
		[[T, func(): Game.slow(.22, .95); Game.fx.hit(P[0].global_position + w, Color(.35, .95, 1), 3.2); Game.fx.put(8, P[0].global_position + w, Vector3.ZERO, 1.4, 7.0, .3, Color(.6, .96, 1, .85), 0, 0, 2.4); Game.fx.motes(P[0].global_position + w, 26, Color(.45, .95, 1), 3.0); Game.fx.splash(P[0].global_position + w - Vector3(0, 1, 0), 3.4); Snd.play("sfx_water_zap", 3); Snd.play("sfx_hit_2", 4, .6); Snd.play("sfx_dolphin_1", 5, 1.2); Game.shake(.5); Game.rumble(.8, .4)],
		[2.9, func(): title("The Lumari", "No hunter of the deep may touch him")], [3.0, func(): Snd.play("sfx_dolphin_1", 3, .9)]],
		func(): _after_guard(P, f, base.call()))
static func _after_guard(P: Array, f, q: Vector3) -> void:
	for l in P: l.puppet = false
	if is_instance_valid(f): f.puppet = false; f.hurt(2.0, q, true)

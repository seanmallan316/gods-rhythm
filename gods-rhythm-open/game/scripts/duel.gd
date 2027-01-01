class_name Duel extends Node
## test only: plays a fight against one of the great ones, badly or well, and says how it went.   --play="duel:warden:mash:90"
var h: Player; var log_ := {}
func toward(p: Vector3, back := false) -> void:
	var d := p - h.global_position; if back: d = -d
	var v := Basis(Vector3.UP, -Game.cam.yaw) * Vector3(d.x, 0, d.z).normalized(); Keys.stick = Vector2(v.x, v.z)
func flat(a: Vector3, b: Vector3) -> float: return Vector2(a.x - b.x, a.z - b.z).length()
func find(k: String) -> Node:
	for f in Game.foes: if is_instance_valid(f) and f.kind == k: return f
	return null
func wait(s: float) -> void: for i in int(s * 60): await get_tree().physics_frame
func run(who: String, how: String, most: float) -> void:
	h = Game.hero; var c: Vector3; seed(3); if Shot.has("every"): pictures(float(Shot.o.every))
	match who:
		"warden": Game.stage = 5; Game.story.place(); Game.put("met_warden"); c = World.places.warden; Game.put_hero(World.on(c.x + 4.0, c.z + 16.0, .3)); h.hpmax = 12.0
		"maestro":
			Game.stage = 13; for k in ["passed", "brother", "bossmet", "k_done", "dash", "echo"]: Game.put(k)
			c = Vector3(2330, 0, -1866); Game.put_hero(Vector3(2330, World.h(2330, -1846) + 1.0, -1846)); h.hpmax = 18.0
		"umbral":
			Game.stage = 13; for k in ["passed", "bossmet", "k_done", "dash", "echo", "spark"]: Game.put(k)
			Game.put_hero(Vector3(2330, World.h(2330, -1846) + 1.0, -1840)); h.hpmax = 18.0
	h.hp = h.hpmax; var tm := 0.0; var f: Node = null; var lost := 0.0; var last := h.hp; var hits := 0; var won := false; var dead := false; var hist := []; var was := ""
	while tm < most:
		await get_tree().physics_frame; tm += 1.0 / 60.0; if Game.story.skip == false and (is_instance_valid(Film.now) or Game.story.busy): Game.story.skip = true; Game.hud.type_all(); continue
		if f == null or not is_instance_valid(f): f = find(who); if f == null: if who != "umbral" and tm > 20.0: break
		if f == null: continue
		if h.hp < last: lost += last - h.hp; hits += 1
		last = h.hp; if f.st != was: was = f.st; log_[was] = log_.get(was, 0) + 1
		if h.gone: dead = true; break
		if f.free or not f.alive() and f.hp <= 0.0 or "ended" in f and f.ended: won = true; break
		if h.lock: continue
		var p: Vector3 = f.global_position; var d := flat(p, h.global_position); Game.cam.yaw = atan2(h.global_position.x - p.x, h.global_position.z - p.z); Keys.touch["jump"] = false
		if how == "mash": toward(p); if d < f.rad + .9: Keys.stick = Vector2.ZERO
		if how == "mash": if int(tm * 60) % 14 == 0 and d < f.rad + 2.0: Keys.press("attack")
		if how == "mash": continue
		match who:
			"warden": warden(f, d, tm)
			"maestro": maestro(f, d, tm)
			"umbral": umbral(f, d, tm)
	Keys.stick = Vector2.ZERO; Keys.touch.clear(); print("DUEL %s %s: %s after %.0f s, life left %.0f of %.0f, taken %.0f in %d hits, foe %.0f of %.0f, states %s" % [who, how, "WON" if won else "DIED" if dead else "not over", tm, h.hp, h.hpmax, lost, hits, f.hp if f else -1.0, f.mx if f else -1.0, log_])
var rollt := 0.0; var ring0 := -1.0
func dodge(side: Vector3) -> void: if rollt < Time.get_ticks_msec() and h.st == "ground": toward(h.global_position + side); Keys.press("roll"); rollt = Time.get_ticks_msec() + 0.0
func warden(f: Warden, d: float, tm: float) -> void:
	var p := f.global_position; var fw := Vector3(sin(f.face), 0, cos(f.face)); var side := fw.cross(Vector3.UP)
	if f.open > 0.0:
		var b := p - fw * 1.7
		if flat(h.global_position, b) > .9 and not f.behind(h.global_position): var s := 1.0 if (h.global_position - p).dot(side) > 0 else -1.0; toward(p + side * s * 2.6 - fw * 1.4 if (h.global_position - p).dot(fw) > -.3 else b)
		else: toward(p); if int(tm * 60) % 14 == 0: Keys.press("attack")
		return
	if f.st == "strike":
		var k: float = f.t / (f.body.length(f.clip) / f.spd(f.clip)); var q: Array = Foe.HITS["warden/" + f.clip] if f.clip != "charge" else [9, 9, 9]
		if k > q[0] - .10 and k < q[1]: dodge(side if (h.global_position - p).dot(side) > 0 else -side)
	elif f.st == "rush":
		if d < 6.0: dodge(f.rush.cross(Vector3.UP))
	elif d < 2.1: toward(p, true)
	elif d > 2.8: toward(p)
	else: Keys.stick = Vector2.ZERO
func maestro(f: Maestro, d: float, tm: float) -> void:
	var p := f.global_position
	if f.open > 0.0: toward(p); if d < 2.4: Keys.stick = Vector2.ZERO
	if f.open > 0.0: if d < 3.0 and int(tm * 60) % 14 == 0: Keys.press("attack")
	if f.open > 0.0: return
	if d > 12.0: toward(p)
	elif d < 7.0: toward(p, true)
	else: Keys.stick = Vector2.ZERO
	for o in f.orbs:
		if is_instance_valid(o[0]) and not o[1][2]:
			var l: float = o[0].global_position.distance_to(h.global_position + Vector3(0, 1, 0))
			if o[1].size() > 3 and o[1][3] and l < 3.6 and l > 1.0:
				if int(tm * 60) % 6 == 0: Keys.press("attack")
			elif l < 2.6: dodge((h.global_position - p).cross(Vector3.UP))
	if f.st == "strike" and f.clip == "cast2" and f.struck and ring0 < 0.0: ring0 = tm
	if ring0 > 0.0: if absf(1.0 + (tm - ring0) * 9.0 - d) < 1.3: Keys.press("jump"); Keys.touch["jump"] = true
	if tm - ring0 > 2.0: ring0 = -1.0
	for q in f.pipes: if q.t > .2 and q.t < 1.35 and flat(q.p, h.global_position) < 2.2: toward(q.p, true); return
func umbral(f: Brother, d: float, tm: float) -> void:
	var p := f.pos
	match f.st:
		"down": var th := f.u.throat_at(); toward(th); if flat(th, h.global_position) < 3.6: Keys.stick = Vector2.ZERO; if int(tm * 60) % 14 == 0: Keys.press("attack")
		"draw", "gdraw": Keys.stick = Vector2.ZERO; if f.t > .5 and int(tm * 60) % 20 == 0: Keys.press("spark")
		"swoop": if p.distance_to(h.global_position) < 17.0: dodge(f.line.cross(Vector3.UP))
		"fire", "gfire": toward(h.global_position + f.aimv.cross(Vector3.UP) * 5.0); Keys.touch["sprint"] = true; return
		"swipe": if f.t > .8 and f.t < 1.0: dodge(Vector3(cos(f.face), 0, -sin(f.face)))
		"sweep": if f.t > .72 and int(tm * 60) % 24 == 0 or f.t > .72 and f.t < .76: Keys.press("jump"); Keys.touch["jump"] = true
		"stand": toward(p, d < 14.0)
		_: Keys.stick = Vector2.ZERO
	Keys.touch["sprint"] = false
# ---------------------------------------------------------------- the last chapters, played through
func skip(most := 60.0) -> void: # lets everything be said and shown, in a hurry
	var tm := 0.0; await wait(.1); while tm < most and (Game.story.busy or is_instance_valid(Film.now) or h.lock and not Game.hud.hx): Game.story.skip = true; Game.hud.type_all(); await wait(.05); tm += .05
func play(s: String) -> void:
	Keys.touch["helix"] = true; await wait(.8); var NL_ = Array(Game.hud.NL.split("")) if Game.hud.NL is String else Game.hud.NL
	for c in s: Keys.press("n%d" % NL_.find(c)); await wait(.45)
	Keys.touch.erase("helix"); await wait(1.2)
func tale(what: String) -> void:
	h = Game.hero; if Shot.has("every"): pictures(float(Shot.o.every))
	var W: Watch = Game.main.watch; var b = Game.boat; var say_ := func(x: String) -> void: print("TALE ", x, " | asked: ", Game.story.task()[0], " | at ", h.global_position.snapped(Vector3.ONE), " st ", h.st, " lock ", h.lock, " boat ", h.boat != null, " mount ", h.mount != null, " stage ", Game.stage)
	for k in ["staff", "helix", "stone", "elder", "neve", "rimewing", "warden", "spark", "glide", "echo", "dash", "song_breath", "song_still", "song_morning", "song_mending", "song_roots", "moralith", "ward_film"]: Game.put(k)
	match what:
		"refuse", "trial":
			Game.stage = 6 if what == "refuse" else 13; if what == "trial": Game.put("k_done"); Game.put("k_call")
			b.global_position = Vector3(2330, 0, -1880 + 690); b.face = PI; b.v = 12.0; h.boat = b; h.global_position = b.seat(); await wait(.5); var tm := 0.0; while tm < 20.0 and not W.busy: Keys.stick = Vector2(0, -1); await get_tree().physics_frame; tm += 1.0 / 60
			Keys.stick = Vector2.ZERO; say_.call("met after %.1f s, %s" % [tm, W.busy]); await skip(60.0); await wait(1.0); say_.call("after his words, want '%s'" % W.want)
			if what == "refuse":
				tm = 0.0; var near_ := 9e9
				while tm < 14.0:
					Keys.stick = Vector2(0, -1); Game.cam.yaw = 0.0; b.face = PI; await get_tree().physics_frame; tm += 1.0 / 60; near_ = minf(near_, Vector2(h.global_position.x - 2330, h.global_position.z + 1880).length())
				Keys.stick = Vector2.ZERO; print("TALE pressed on for 14 s and came no nearer than %.0f m" % near_); await skip(40.0); say_.call("turned back again"); Game.put_hero(Vector3(2330, 200, -1880)); await wait(1.5); say_.call("dropped on the island from above"); return
			await wait(.5); await play("CCGGTA"); await skip(20.0); say_.call("played the wrong one, want '%s'" % W.want)
			for s in ["GACCAG", "CCGGTA", "TAGGAT"]: await play(s); await wait(3.0); await skip(40.0); await wait(.6); say_.call("played %s, want '%s', heard %d" % [s, W.want, W.heard])
			await wait(1.0); print("TALE near: ", Game.near.label if Game.near else "-"); Keys.press("use"); await wait(1.0); tm = 0.0; while tm < 90.0 and not Game.flag("passed"): await skip(4.0); await wait(.3); tm += .3
			await wait(4.0); await skip(20.0); await wait(1.0); say_.call("passed %s" % Game.flag("passed"))
		"finale":
			Game.stage = 13; for k in ["k_done", "passed", "brother", "bossmet"]: Game.put(k)
			Game.put_hero(Vector3(2330, World.h(2330, -1846) + 1.0, -1846)); await wait(2.0); var m = find("maestro"); say_.call("the Maestro is there: %s" % (m != null)); m.hp = 1.0; m.open = 5.0; m.left = 9.0; m.on = true; m.hurt(3.0, h.global_position, false); var tm := 0.0
			while tm < 90.0 and not Game.main.finale.wait: Game.story.skip = true; Game.hud.type_all(); await wait(.05); tm += .05
			say_.call("alone after %.0f s, tune %s" % [tm, Game.main.finale.tune])
			for i in 6:
				tm = 0.0; while tm < 30.0 and not Game.main.finale.wait: Game.story.skip = true; Game.hud.type_all(); await wait(.05); tm += .05
				await wait(1.2); Keys.press("n%d" % Game.main.finale.tune[Game.main.finale.at]); await wait(.7); print("TALE note ", i, " hx ", Game.hud.hx, " view ", Game.hud.hview, " at ", Game.main.finale.at, " friends ", Game.main.finale.ghosts.size())
			tm = 0.0
			while tm < 160.0 and not (Game.flag("fin2") and not h.lock):
				Game.story.skip = true; Game.hud.type_all(); if is_instance_valid(Film.now): Keys.press("use")
				await wait(.05); tm += .05; if int(tm * 20) % 200 == 0: say_.call("t %.0f  music %s  done %s" % [tm, Game.main.finale.music, Game.flag("done")])
			say_.call("the end after %.0f s, done %s fin2 %s" % [tm, Game.flag("done"), Game.flag("fin2")]); await wait(3.0); say_.call("three seconds on")
## test only: a picture every so many seconds while all this goes on.   --every=3.0
func pictures(s: float) -> void:
	var n := 0
	while true:
		await wait(s); get_viewport().disable_3d = false; for i in 4: await get_tree().process_frame
		await Shot.snap(str(Shot.o.dir) + "/e_%03d.png" % n); n += 1; get_viewport().disable_3d = true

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
			Game.stage = 13; for k in ["passed", "bossmet", "k_done", "dash", "echo", "spark", "staff"]: Game.put(k)
			if how == "tide": Game.put("arm_tide"); h.arm = "tide"
			Game.put_hero(Vector3(2330, World.h(2330, -1846) + 1.0, -1840)); h.hpmax = 18.0
	h.hp = h.hpmax; var tm := 0.0; var f: Node = null; var lost := 0.0; var last := h.hp; var hits := 0; var won := false; var dead := false; var hist := []; var was := ""
	while tm < most:
		await get_tree().physics_frame; tm += 1.0 / 60.0; window(tm)
		if Shot.has("film") and f and "st" in f and f.st != seen_: seen_ = f.st; print("AT %.1f %s" % [tm, seen_])
		if Shot.has("show") and f and f.on and (is_instance_valid(Film.now) or Game.story.busy): Keys.stick = Vector2.ZERO; continue # for a film nothing is hurried
		if Game.story.skip == false and (is_instance_valid(Film.now) or Game.story.busy): Game.story.skip = true; Game.hud.type_all(); continue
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
		if Shot.has("short") and f is Brother and f.st == "down" and f.round_ > 1: f.hp = minf(f.hp, 7.0)
	Keys.stick = Vector2.ZERO; Keys.touch.clear(); if Shot.has("show"): await wait(1.0)
	while Shot.has("show") and (is_instance_valid(Film.now) or Game.story.busy or Game.main.brother.busy and Game.main.brother.free): await wait(.5)
	if Shot.has("show"): await wait(4.0)
	print("DUEL %s %s: %s after %.0f s, life left %.0f of %.0f, taken %.0f in %d hits, foe %.0f of %.0f, states %s" % [who, how, "WON" if won else "DIED" if dead else "not over", tm, h.hp, h.hpmax, lost, hits, f.hp if f else -1.0, f.mx if f else -1.0, log_])
var burnt := {}; var seen_ := ""
## a film may leave out what nobody needs to see: --win=12-20+31-44, in seconds; the rest is not drawn
func window(tm: float) -> void:
	if not Shot.has("win"): return
	var yes := false; for w in str(Shot.o.win).split("+"): yes = yes or tm >= float(w.get_slice("-", 0)) and tm <= float(w.get_slice("-", 1))
	get_viewport().disable_3d = not yes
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
func great_or_tap(f: Brother, tm: float) -> void:
	if h.tide.great >= 1.0 and not Shot.has("nogreat") or h.great.k > 0.0: if h.great.k < Special.READY + .05: Keys.touch["attack"] = true
	if h.great.k >= Special.READY + .05: Keys.touch.erase("attack")
	elif h.tide.great < 1.0 and h.great.k <= 0.0: Keys.touch.erase("attack"); if f.t > .3 and int(tm * 60) % 20 == 0: Keys.press("attack")
func umbral(f: Brother, d: float, tm: float) -> void:
	var p := f.pos
	match f.st:
		"down": var th := f.u.throat_at(); toward(th); if flat(th, h.global_position) < 3.6: Keys.stick = Vector2.ZERO; if int(tm * 60) % 14 == 0: Keys.press("attack")
		"draw", "gdraw" when Shot.has("film") and not f.st in burnt: Keys.stick = Vector2.ZERO # for the film he is let have his fire once from the air and once from the ground
		"draw", "gdraw", "gag" when h.arm == "tide": Keys.stick = Vector2.ZERO; great_or_tap(f, tm)
		"draw", "gdraw": Keys.stick = Vector2.ZERO; if f.t > .5 and int(tm * 60) % 20 == 0: Keys.press("spark")
		"swoop": if p.distance_to(h.global_position) < 17.0: dodge(f.line.cross(Vector3.UP))
		"fire", "gfire": burnt["draw" if f.st == "fire" else "gdraw"] = true; toward(h.global_position + f.aimv.cross(Vector3.UP) * 5.0); Keys.touch["sprint"] = true; return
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

## test only: comes flying towards the highest tower, and sees what happens
func fly(secs: float, from := 0.0) -> void: # from: before that nothing is drawn (so a film of the fight does not take for ever)
	h = Game.hero; Game.stage = 13; h.hpmax = 18.0; h.hp = 18.0; seed(3); for k in ["passed", "k_done", "dash", "echo", "spark", "glide", "staff", "h_squirrel", "h_letgo"]: Game.put(k)
	Game.put_hero(Vector3(2330 + 60, World.h(2330, -1938) + 120.0, -1420)); h.face = atan2(-60.0, -517.0); await wait(.1); Keys.touch["jump"] = true; await wait(.5); Keys.touch.clear(); var tm := 0.0
	var b: Brother = Game.main.brother; var rolls := 0; var was := ""; var log2 := []; var air_ := 0
	while tm < secs:
		await get_tree().physics_frame; tm += 1.0 / 60.0; if from > 0.0: get_viewport().disable_3d = tm < from
		if b.st != was: was = b.st; log2.append("%.0f %s/%s %.0f" % [tm, b.st, h.st, b.hp])
		if is_instance_valid(Film.now) or Game.story.busy or h.lock: Keys.stick = Vector2.ZERO; continue
		if b.free or "ended" in b and b.ended or b.on and b.hp <= 0.0: break
		if h.gone: log2.append("DIED"); break
		if Shot.has("short") and b.st == "down" and tm > 70.0: b.hp = minf(b.hp, 7.0) # for the film: the fourth round is the last
		if Shot.has("short"): h.hp = maxf(h.hp, 4.0)
		Keys.touch["jump"] = false; var d := flat(b.pos, h.global_position); var p: Vector3 = b.pos if b.on else b.perch; Game.cam.yaw = atan2(h.global_position.x - p.x, h.global_position.z - p.z)
		if h.st == "glide":
			var tu := angle_difference(h.face, atan2(p.x - h.global_position.x, p.z - h.global_position.z)) # he turns towards him and keeps his height
			Keys.stick = Vector2(clampf(-tu * 1.6, -1, 1), .9 if h.global_position.y < b.perch.y + (18.0 if not b.on else 0.0) else -.15) if b.on else Vector2(0, -1) if fmod(tm, 4.6) < 1.1 and tm < 5.0 else Vector2(0, .7)
			if b.st in ["fall", "down"]: var up_ := h.global_position.y - b.pos.y; Keys.stick = Vector2(clampf(-tu * 2.0, -1, 1), -1.0 if up_ > d * .9 and up_ > 14.0 else -.25 if up_ > d * .35 else .2); if d < 5.0 and up_ < 9.0: Keys.press("jump")
			if b.st == "swoop" and b.pos.distance_to(h.global_position) < 21.0 and h.brl <= 0.0: Keys.press("roll"); rolls += 1
			if b.st == "draw" and b.t > .4 and b.aim().distance_to(h.global_position) < 16.5: Keys.press("attack"); air_ += 1
		elif h.st == "air" and h.airt > .5 and h.aloft() and (b.st not in ["fall", "down"] or flat(b.pos, h.global_position) > 6.0): Keys.press("jump")
		elif h.st in ["air", "attack", "hurt"] and h.aloft(): Keys.stick = Vector2.ZERO
		else: umbral(b, d, tm)
	Keys.stick = Vector2.ZERO; Keys.touch.clear(); await wait(1.0)
	while is_instance_valid(Film.now) or Game.story.busy or Game.main.brother.busy and Game.main.brother.free: await wait(.5)
	await wait(4.0); print("FLY %.0f s, rolls %d, struck from the air %d, life %.0f, %s" % [tm, rolls, air_, h.hp, log2])
## test only: high in the air against a flock of Hushwings: rolls out of their way, lets go of the cape, strikes, opens it again
func sky(secs: float, how: String) -> void:
	h = Game.hero; Game.stage = maxi(Game.stage, 6); for k in ["dash", "echo", "spark", "glide", "staff", "arm_axe", "arm_blade", "arm_spear", "arm_hammer", "arm_tide", "h_squirrel", "h_letgo"]: Game.put(k)
	if Shot.has("every"): pictures(float(Shot.o.every))
	var p0 := Vector3(-420, 0, 1180); Game.put_hero(Vector3(p0.x, 190.0, p0.z)); h.face = PI * .8; await wait(.1); Keys.touch["jump"] = true; await wait(.5); Keys.touch.clear(); await wait(1.0); Hushwing.flock(3); var tm := 0.0; var was := ""; var hp0: float = h.hp; var opened := 0; var arms_ := ["staff", "blade", "axe", "spear", "hammer"]; var n := 0; var freed0: int = Game.num("good_hushwing"); var low := 999.0; var rolls := 0
	while tm < secs:
		await get_tree().physics_frame; tm += 1.0 / 60.0; if h.st != was: log_[h.st] = log_.get(h.st, 0) + 1; if h.st == "glide": opened += 1
		was = h.st; low = minf(low, h.global_position.y); var q: Node3D = h.sky_foe(40.0); Keys.touch["jump"] = false; var close := q != null and h.heart_of(q).distance_to(h.global_position) < 15.0
		if h.brl > 0.0 and h.brl < .03: rolls += 1
		if h.st == "glide":
			Keys.stick = Vector2(.25, 1.0) if fmod(tm, 4.0) > 1.3 or h.global_position.y < 120.0 else Vector2(0, -.4)
			if Hushwing.diving and is_instance_valid(Hushwing.diving) and Hushwing.diving.st == "dive" and Hushwing.diving.global_position.distance_to(h.global_position) < 10.0 and h.brl <= 0.0: Keys.press("roll")
			elif how == "fight" and close and h.airt > 1.6 and h.global_position.y > 90.0: Keys.press("attack"); n += 1; h.arm = arms_[n % 5]
		elif h.st == "attack":
			Keys.stick = Vector2.ZERO; if int(tm * 60) % 12 == 0: Keys.press("attack")
		elif h.st == "air": if h.airt > .25: if close and n % 3 and h.airt < .5: Keys.press("spark" if n % 2 else "attack")
		if h.st == "air" and h.airt > .55: Keys.press("jump")
	Keys.stick = Vector2.ZERO; Keys.touch.clear(); print("SKY %s: %.0f s, states %s, rolls %d, freed %d, life %.0f -> %.0f, lowest %.0f m, now %.0f m" % [how, tm, log_, rolls, Game.num("good_hushwing") - freed0, hp0, h.hp, low, h.global_position.y])

## test only: low over the isles, rolling left and right, and once like a drill in the dive
func rolls(secs: float) -> void:
	h = Game.hero; for k in ["glide", "staff", "h_squirrel", "h_letgo"]: Game.put(k)
	Game.put_hero(Vector3(-330, 46.0, 1620)); h.face = atan2(190.0, -290.0); await wait(.1); Keys.touch["jump"] = true; await wait(.5); Keys.touch.clear(); var tm := 0.0; var done_ := {}
	while tm < secs:
		await get_tree().physics_frame; tm += 1.0 / 60.0; Keys.stick = Vector2(0, .55)
		for q in [[1.2, 1.0], [2.7, -1.0], [4.2, 1.0], [6.4, -1.0]]: if tm > q[0] - .1 and tm < q[0] + .5: Keys.stick = Vector2(q[1] * .8, .3)
		for q in [1.2, 2.7, 4.2, 6.4]: if tm > q and not done_.has(q): done_[q] = 1; Keys.press("roll")
	Keys.stick = Vector2.ZERO

## test only: a strip of pictures of Asa while he falls or strikes. how: fall, track, back, turn, hit, down, fly; side: the angle the camera stands at
func drop(how: String, side: float, every: float, n: int) -> void:
	h = Game.hero; Game.stage = maxi(Game.stage, 6); for k in ["dash", "echo", "spark", "glide", "staff", "arm_axe", "arm_blade", "arm_spear", "arm_hammer", "arm_tide", "h_squirrel", "h_letgo"]: Game.put(k)
	var p0 := Vector3(-420, 0, 1180); var ground_ := World.h(p0.x, p0.z); Game.put_hero(Vector3(p0.x, ground_ + (190.0 if how != "down" else 75.0), p0.z)); h.face = PI * .8; await wait(.1); Keys.touch["jump"] = true; await wait(.5); Keys.touch.clear(); await wait(.9); get_viewport().disable_3d = false
	Keys.press("jump"); var tm := 0.0; var k := 0; var next := 0.0; Game.main.sky.blurk = 0.0
	while k < n:
		await get_tree().physics_frame; tm += 1.0 / 60.0; Keys.touch["jump"] = false; Keys.stick = {"track": Vector2(0, -1), "back": Vector2(0, 1), "turn": Vector2(.9, 0)}.get(how, Vector2.ZERO) if tm > .4 else Vector2.ZERO
		if how == "hit" and tm > 1.0 and tm < 1.02: h.hit(1.0, h.global_position + Vector3(3, 0, 0))
		var c := h.global_position + Vector3(0, .8, 0); var d := Vector3(sin(h.face + side), .12, cos(h.face + side)) * (4.2 if not Shot.has("near") else 2.3); Game.cam.shot = [c + d + h.velocity / 60.0, c, 99.0, 38.0]; Game.cam.global_position = c + d
		if tm >= next: next += every; for i in 2: await get_tree().process_frame
		if k < n and tm >= next - every and int(tm / every) >= k: await Shot.snap(str(Shot.o.dir) + "/f_%03d.png" % k); k += 1
	Game.cam.shot = []; Keys.stick = Vector2.ZERO

## test only, for a film: flies, lets the cape go, falls as he likes, and opens it again
func leapfilm() -> void:
	h = Game.hero; Game.stage = maxi(Game.stage, 6); for k in ["dash", "echo", "spark", "glide", "staff", "h_squirrel", "h_letgo"]: Game.put(k)
	Game.put_hero(Vector3(-420, 470.0, 1180)); h.face = PI * .8; await wait(.1); Keys.touch["jump"] = true; await wait(.4); Keys.touch.clear(); var tm := 0.0; var did := {}; Game.cam.yaw = h.face + PI + .5
	while tm < 13.5:
		await get_tree().physics_frame; tm += 1.0 / 60.0; Keys.touch["jump"] = false; Keys.stick = Vector2.ZERO
		if tm < 1.6: Keys.stick = Vector2(.1, .1)
		elif tm > 4.2 and tm < 5.8: Keys.stick = Vector2(0, -1)
		elif tm > 9.2 and tm < 10.2: Keys.stick = Vector2(.9, -.2)
		elif tm > 10.2 and tm < 11.0: Keys.stick = Vector2(0, 1)
		for q in [1.6, 11.2]: if tm > q and not did.has(q): did[q] = 1; Keys.press("jump")
		if tm > 5.9 and tm < 9.1: # close, from ahead and a little below
			var c := h.get_global_transform_interpolated().origin + Vector3(0, .95, 0); var sd := lerpf(.95, .25, smoothstep(5.9, 9.1, tm)); var d := Vector3(sin(h.face + sd), -.10 + .22 * smoothstep(6.0, 9.0, tm), cos(h.face + sd)) * 2.5; Game.cam.shot = [c + d, c + Vector3(0, .34, 0), 99.0, 50.0]; Game.cam.fov = 44.0
		else: Game.cam.shot = []
		Game.cam.yaw = lerp_angle(Game.cam.yaw, h.face + PI + (.95 if tm < 6.0 else -.7), .018); Game.cam.pitch = lerpf(Game.cam.pitch, .30 if tm > 2.0 else .15, .02)
	Keys.stick = Vector2.ZERO

## test only: the great blow of a weapon, picture by picture. foes: how many stand before him; high: metres above the ground (0: on it)
func great(arm: String, side: float, every: float, n: int, from_ := 0.0, high := 0.0) -> void:
	h = Game.hero; Game.stage = maxi(Game.stage, 6); for k in ["dash", "echo", "spark", "glide", "staff", "arm_axe", "arm_blade", "arm_spear", "arm_hammer", "arm_tide", "h_squirrel", "h_letgo"]: Game.put(k)
	h.arm = arm; Game.main.sky.blurk = 0.0; var p0 := h.global_position; if high > 0.0: Game.put_hero(p0 + Vector3(0, high, 0)); h.go("air"); h.flew = true
	h.fightt = 5.0; await wait(.5); var tm := 0.0; var k := 0; get_viewport().disable_3d = true; var held := 0.0; var t0 := -1.0
	while k < n:
		Keys.touch["attack"] = held < .95; await get_tree().physics_frame; held += 1.0 / 60.0; if h.great.t >= 0.0 and t0 < 0.0: t0 = tm; p0 = h.global_position; print("GREAT ", arm, " from ", h.st)
		tm += 1.0 / 60.0; var c := p0.lerp(h.global_position, .5 if arm not in ["blade", "spear"] else .75) + Vector3(0, 1.1, 0) + Vector3(sin(h.face), 0, cos(h.face)) * 1.6; var d := Vector3(sin(h.face + side), .20, cos(h.face + side)) * ((6.4 if arm not in ["blade", "spear"] else 8.5) if t0 >= 0.0 else 4.6); if t0 < 0.0: c = h.global_position + Vector3(0, 1.0, 0)
		Game.cam.shot = [c + d, c, 99.0, 46.0]; Game.cam.global_position = c + d
		var at := held - .95 if t0 < 0.0 else tm - t0
		if at >= from_ + k * every:
			get_viewport().disable_3d = false; for i in 3: await get_tree().process_frame
			await Shot.snap(str(Shot.o.dir) + "/f_%03d.png" % k); k += 1; get_viewport().disable_3d = true
		if tm > 9.0: break
	Game.cam.shot = []

## test only: all five great blows, one after the other, among foes that can take it. air: against Hushwings, high up
func greats(which: String, air := false) -> void:
	h = Game.hero; Game.stage = maxi(Game.stage, 6); for k in ["dash", "echo", "spark", "glide", "staff", "arm_axe", "arm_blade", "arm_spear", "arm_hammer", "arm_tide", "h_squirrel", "h_letgo", "met_husk", "met_sentry", "met_hushwing"]: Game.put(k)
	h.hpmax = 40.0; h.hp = 40.0; seed(5); var home := h.global_position
	for arm in (which.split("+") if which != "all" else ["staff", "axe", "blade", "spear", "hammer", "tide"]):
		h.arm = arm; var F := []; var hp0 := {}; h.hp = 40.0
		if not air:
			Game.put_hero(World.on(home.x, home.z, .2)); h.face = .6; Game.cam.yaw = h.face + PI - .55; Game.cam.pitch = .24; await wait(.4)
			for i in 4: var a = h.face + [-.35, .30, -.05, .85][i]; var d: float = [3.6, 4.2, 7.0, 3.0][i]; var f := Foe.make(["husk", "sentry"][i % 2], World.on(home.x + sin(a) * d, home.z + cos(a) * d)); Game.main.add_child(f); f.hp = 60.0; f.mx = 60.0; f.on = true; f.st = "chase"; f.cd = 9.0; F.append(f); hp0[f] = 60.0
		else:
			Game.put_hero(Vector3(-420, 190.0, 1180)); h.face = PI * .8; await wait(.1); Keys.touch["jump"] = true; await wait(.5); Keys.touch.clear(); await wait(.6); Hushwing.flock(3); var tm := 0.0
			while tm < 12.0: await get_tree().physics_frame; tm += 1.0 / 60; Keys.stick = Vector2(.1, .2); var q: Node3D = h.sky_foe(30.0); if q and h.heart_of(q).distance_to(h.global_position) < 22.0: break
			Keys.press("jump"); await wait(.25); for f in Game.foes: if f is Hushwing: F.append(f); hp0[f] = f.hp
		Keys.touch["attack"] = true; var tm2 := 0.0; var y0 := h.global_position.y
		while tm2 < 1.5: await get_tree().physics_frame; tm2 += 1.0 / 60; if h.great.k > Special.READY + .18: break
		var kk := h.great.k; Keys.touch.erase("attack"); var p0 := h.global_position; await get_tree().physics_frame; await get_tree().physics_frame; var ran := h.great.t >= 0.0; var t1 := 0.0
		while h.great.busy() and t1 < 6.0: await get_tree().physics_frame; t1 += 1.0 / 60
		await wait(1.3); var L := []; for f in F: L.append("%.1f" % (float(hp0[f]) - f.hp) if is_instance_valid(f) else "gone")
		print("GREAT %s%s: gathered %.2f, let go %s, lasted %.2f s, moved %.1f m, fell %.0f m, harm %s, then %s, life %.0f" % [arm, " in the air" if air else "", kk, ran, t1, p0.distance_to(h.global_position), y0 - h.global_position.y, L, h.st, h.hp])
		for f in F: if is_instance_valid(f): Game.foes.erase(f); f.queue_free()
		await wait(.3)

## test only, for a film: the dragon goes through everything he can do, seen from the side, as in the user's own film of him
func dragonfilm(part: String, where := Vector2(838, -75)) -> void:
	h = Game.hero; var b: Brother = Game.main.brother; Game.stage = 13; for k in ["passed", "k_done"]: Game.put(k)
	var side_ := 1.0; var at_ := Vector3.ZERO
	var g := Vector3(where.x, 0, where.y); Game.put_hero(World.on(g.x, g.z + 30, .3)); h.body.visible = part == "a"; h.lock = part != "a"; await wait(.4); b.set_physics_process(false); b.here(true); var u := b.u; u.hang = 0.0; u.hangs = 0.0; var dir := Vector3(1, 0, 0) if part != "b" else Vector3(1, 0, 0); b.st = "stand"; b.spots.clear(); b.face = atan2(dir.x, dir.z); u.face = b.face; b.pos = g - dir * 30.0 if part == "a" else g + Vector3(-36, 34, 0); b.pos.y = b.floor_(b.pos) + (0.0 if part == "a" else 34.0); u.fold_to = 1.0; u.fold = 1.0; u.fly = 0.0 if part == "a" else 1.0; u.fly_to = u.fly; if part == "b": u.fold_to = 0.0; u.fold = 0.0
	if part == "b" and not Shot.has("seek"): b.pos = g - dir * 62.0; b.pos.y = b.floor_(b.pos) + 34.0; at_ = b.pos
	elif part == "b": # somewhere near by where no tree stands between the eye and him
		var best := 1e9; var g0 := g
		var wide := 1000 if Shot.has("wide") else 60; var stp := 40 if Shot.has("wide") else 20
		for gx in range(-wide, wide + 1, stp):
			for gz in range(-wide, wide + 1, stp):
				for sg in [1.0, -1.0]:
					var q := g0 + Vector3(gx, 0, gz); var sd = Vector3(-dir.z, 0, dir.x) * sg; var n := absf(World.h(q.x - 20, q.z) - World.h(q.x + 20, q.z)) * 1.5
					for f in [0.0, .25, .5, .75, 1.0]:
						if n > best: break
						var to = q + dir * (-30.0 + 40.0 * f); var e = to + sd * 27.0 + dir * 17.0; e.y = World.h(to.x, to.z) + 4.0
						for m in [.0, .15, .3, .5, .7, .85]: var lp = e.lerp(to + Vector3(0, .5, 0), m); n += maxf(0.0, World.h(lp.x, lp.z) + .9 - lp.y) * 6.0
						for m in [.0, .2, .4, .6, .8, 1.0]: n += Game.main.flora.trees(e.lerp(to, m), 7.5 if m < .9 else 9.0).size() * (4.0 if m < .5 else 1.5)
					if n < 12.0 and Shot.has("wide"): print("PLACE %.0f %.0f %.0f %.1f" % [q.x, q.z, sg, n])
					if n < best and World.h(q.x, q.z) > 2.5 and World.h(q.x - 30, q.z) > 2.5: best = n; g = q; side_ = sg
		b.pos = g - dir * 36.0; b.pos.y = b.floor_(b.pos) + 34.0; at_ = b.pos; print("CLEAR ", best, " at ", g, " side ", side_); Game.put_hero(World.on(g.x, g.z + 30, .3)); await wait(.5)
	u.global_position = b.pos; u.settle(); Game.sky.storm_to = 0.0; var tm := 0.0; var v := Vector3.ZERO; var dt := 1.0 / 60.0; var at := b.pos; var tv := Vector3(14, 0, 2.8); var down := -1.0
	var side := Vector3(-dir.z, 0, dir.x) * side_; var T := 13.0 if part == "a" else float(Shot.o.get("secs", 17.0)); var went := false
	while tm < T:
		await get_tree().physics_frame; tm += dt; u.ember_to = .9; u.jaw_to = 0.0; u.throat_to = 0.0; u.fire_to = 0.0; u.bow_to = 0.0; u.rear_to = 0.0; u.crouch_to = 0.0; u.throw_to = 0.0; u.push = 0.0; u.look_to = Vector2.ZERO
		if part == "a":
			if tm < 3.6: v = v.lerp(dir * 3.5, 1 - exp(-dt * 3)); u.jaw_to = .15 + .5 * smoothstep(.5, 1.2, tm) * smoothstep(3.6, 2.6, tm); u.ember_to = 1.6
			elif tm < 7.0: v = v.lerp(dir * 13.0, 1 - exp(-dt * 1.3))
			elif tm < 7.55: v = v.lerp(dir * 2.0, 1 - exp(-dt * 4.0)); u.crouch_to = .5
			else: tv = Flight.takeoff(u, tm - 7.55, dt, tv if went else Vector3.ZERO); went = true; v = tv
			b.pos += v * dt; if u.fly_to < .5: b.pos.y = lerpf(b.pos.y, b.floor_(b.pos), dt * 8)
		else:
			var hh := b.pos.y - b.floor_(b.pos)
			if down < 0.0 or tm - down < 1.6:
				tv = Flight.landing(u, tm, dt, tv, hh); b.pos += tv * dt; if u.fly_to < .5 and down < 0.0: down = tm
			else:
				var a := tm - down - 1.6; u.fold_to = 1.0
				if a < 2.4: u.throat_to = clampf(a * .9, 0.0, 1.4); u.jaw_to = .3
				elif a < 5.2:
					u.throat_to = 1.0; u.fire_to = 1.0; u.jaw_to = 1.0; u.ember_to = 1.8; u.look_to = Vector2(sin((a - 2.4) * 1.5) * .35, .0); if u.fire > .55: b.blowing = true; b.breath.blow(dt, u.muzzle(), (u.ahead() + Vector3(0, -.18, 0)).normalized(), 34.0)
				elif a < 6.0: pass
				elif a < 6.7: u.rear_to = .30; u.jaw_to = .9; u.ember_to = 1.5
				elif a < 7.5: u.bow_to = 1.0; u.crouch_to = .7; u.jaw_to = 1.0 if a < 7.15 else 0.0
			if u.fire_to < .5 and b.breath.on: b.breath.stop()
		u.face = b.face; u.global_position = b.pos; u.pose(dt); b.vel = v
		if b.air_ <= .06 and u.fly > .06 and u.fly_to > .5: b.lift(Vector3(b.pos.x, b.step_floor(b.pos), b.pos.z))
		b.air_ = u.fly; b.wake_.step(dt); b.steam(dt); b.press_on(dt, h)
		if part != "a": h.global_position = b.pos + side * 24.0; h.global_position.y = b.floor_(h.global_position) + .2; h.velocity = Vector3.ZERO
		elif tm < .1: var a0 := g + dir * 21.0 + side * 20.0; Game.put_hero(World.on(a0.x, a0.z, .1)); h.face = atan2(-side.x - dir.x * .5, -side.z - dir.z * .5)
		at = at.lerp(b.pos + dir * 2.5, 1 - exp(-dt * 5.0)); var c := Vector3(at.x, at.y * .92 + b.floor_(b.pos) * .08 + 7.6, at.z); var tu := smoothstep(2.2, 6.8, tm) if part == "a" else 1.0; var e := at + side * lerpf(22.0, lerpf(31.0, 38.0, smoothstep(7.0, 8.6, tm)), tu) + dir * lerpf(-21.0, 5.0, tu) + Vector3(0, 5.5 * (1.0 - tu), 0); e.y = b.floor_(b.pos) + 4.2 + 5.5 * (1.0 - tu) + maxf(0.0, b.pos.y - b.floor_(b.pos)) * .35
		if part == "b": e = at + side * 30.0 + dir * 10.0; e.y = b.floor_(b.pos) + 4.0 + (b.pos.y - b.floor_(b.pos)) * .3
		if part == "b" and down > 0.0 and tm - down > 1.5: var fw := smoothstep(2.6, 3.8, tm - down) * smoothstep(8.2, 7.4, tm - down); e = at + side * lerpf(28.0, 38.0, fw) + dir * lerpf(10.0, 14.0, fw); e.y = b.floor_(b.pos) + lerpf(4.0, 5.5, fw); e.y = maxf(e.y, World.h(e.x, e.z) + 1.8); c = at + dir * lerpf(7.0, 15.0, fw) + Vector3(0, 7.0, 0)
		Game.cam.shot = [e, c, 5.0 if tm > .3 else 99.0, 46.0]
	h.body.visible = true

## test only, for a film: he hangs over the trees and beats the air; Asa stands below. Then he climbs away
func galefilm() -> void:
	h = Game.hero; var b: Brother = Game.main.brother; Game.stage = 13; for k in ["passed", "k_done"]: Game.put(k)
	await wait(.5); var best := -1e9; var g := h.global_position; var g0 := g; var sg := 1.0
	for gx in range(-260, 261, 20):
		for gz in range(-260, 261, 20):
			var q := g0 + Vector3(gx, 0, gz); if World.h(q.x, q.z) < 3.0: continue
			for s0 in [1.0, -1.0]:
				var n := 0.0; for e in Game.main.flora.trees(q - Vector3(0, 0, 6.0 * s0), 30.0): var l := Vector2(e[0].x - q.x, e[0].z - q.z).length(); n += 1.0 if l > 8.0 else -4.0
				for m in [0.0, .25, .5, .75, 1.0]: n -= 6.0 * Game.main.flora.trees(q + Vector3(0, 0, 24.0 * s0 * m), 5.0).size()
				n = minf(n, 9.0) - absf(World.h(q.x, q.z + 22 * s0) - World.h(q.x, q.z)) * 1.2; if n > best: best = n; g = q; sg = s0
	g.y = World.h(g.x, g.z); print("TREES ", best, " at ", g); var side := Vector3(0, 0, sg); var a0 := g + side * 17.0; Game.put_hero(World.on(a0.x, a0.z, .1)); h.face = atan2(-side.x, -side.z); await wait(.6)
	b.set_physics_process(false); b.spots.clear(); b.here(true); var u := b.u; u.hang = 0.0; b.st = "draw"; b.face = atan2(side.x, side.z); b.pos = g + Vector3(0, 11.0, 0) - side * 5.0; u.fly = 1.0; u.fly_to = 1.0; u.fold = 0.0; u.fold_to = 0.0; u.face = b.face; u.global_position = b.pos; u.settle(); b.air_ = 1.0; Game.sky.storm_to = 0.0; var tm := 0.0; var dt := 1.0 / 60.0; var at := b.pos
	while tm < 11.0:
		await get_tree().physics_frame; tm += dt; u.ember_to = 1.2; u.jaw_to = .7 if fmod(tm, 4.0) < 1.4 and tm > 1.0 else .1; u.push = .55; u.look_to = Vector2(0, .35); var v := Vector3(sin(tm * .7) * 1.2, sin(tm * 1.1) * .9, cos(tm * .6) * .8) if tm < 7.6 else Vector3(-side.z * 3.0, 9.0, -side.z * 6.0) * smoothstep(7.6, 9.0, tm)
		b.pos += v * dt; b.vel = v; u.face = b.face; u.global_position = b.pos; u.pose(dt); b.wake_.step(dt); b.press_on(dt, h); at = at.lerp(b.pos, 1 - exp(-dt * 3.0))
		var c := h.global_position + side * 5.6 + Vector3(2.6 - tm * .12, 1.5, 0); c.y = maxf(c.y, World.h(c.x, c.z) + 1.0); Game.cam.shot = [c, at + Vector3(0, 1.5, 0), 99.0 if tm < .2 else 4.0, 66.0]
	Game.cam.shot = []
## test only: he soars over the islands, the eye behind him: a few strokes, a long glide, a steep turn one way, a dive, up again and round the other way
func soarfilm() -> void:
	h = Game.hero; var b: Brother = Game.main.brother; Game.stage = 13; for k in ["passed", "k_done"]: Game.put(k)
	h.body.visible = false; h.lock = true; await wait(.3); b.set_physics_process(false); b.here(true); b.spots.clear(); var u := b.u; u.hang = 0.0; u.hangs = 0.0; u.fly = 1.0; u.fly_to = 1.0; u.fold_to = 0.0; u.fold = 0.0
	var at_ := Game.hero.global_position; b.pos = Vector3(at_.x, maxf(at_.y, 0.0) + 62.0, at_.z); var face_ := 2.3; var tv := 0.0; var climb := 0.0; var sp := 24.0; var tm := 0.0; var dt := 1.0 / 60.0; var eye := b.pos - Vector3(sin(face_), -.25, cos(face_)) * 40.0; var look := b.pos; u.face = face_; u.global_position = b.pos; u.settle(); b.st = "circle"; var roll_ := 0.0
	while tm < 21.0:
		await get_tree().physics_frame; tm += dt
		var want := .0 if tm < 3.2 else .72 if tm < 7.6 else -.1 if tm < 9.6 else .0 if tm < 12.4 else -.85 if tm < 17.4 else .15
		var wc := 1.5 if tm < 2.6 else -1.0 if tm < 9.0 else -19.0 if tm < 11.2 else 10.0 if tm < 13.6 else .5; u.tuck_to = 1.0 if tm > 9.2 and tm < 10.9 else 0.0; u.push = .8 if tm < 2.2 or tm > 11.3 and tm < 13.8 or tm > 17.6 else 0.0
		tv = lerpf(tv, want, 1.0 - exp(-dt * 1.7)); climb = lerpf(climb, wc, 1.0 - exp(-dt * 1.5)); sp = lerpf(sp, 24.0 - climb * .5, 1.0 - exp(-dt * .8)); face_ += tv * dt; var g := maxf(World.h(b.pos.x + sin(face_) * 30.0, b.pos.z + cos(face_) * 30.0), 0.0) + 17.0
		b.vel = Vector3(sin(face_) * sp, climb, cos(face_) * sp); b.pos += b.vel * dt; if b.pos.y < g: b.pos.y = lerpf(b.pos.y, g, 1.0 - exp(-dt * 2.0))
		b.face = face_; u.face = face_; u.global_position = b.pos; u.jaw_to = .9 if tm > 11.6 and tm < 13.2 else .0; u.ember_to = 1.2; u.pose(dt); b.air_ = u.fly; b.wake_.step(dt); h.global_position = b.pos + Vector3(0, 30, 0); h.velocity = Vector3.ZERO
		if tm > 11.6 and tm - dt <= 11.6: Snd.at("sfx_dragon_roar", b.pos, 8, 1.0)
		var back := Vector3(sin(face_ - tv * .55), 0, cos(face_ - tv * .55)); var to := b.pos - back * (34.0 + 8.0 * sin(tm * .35)) + Vector3(cos(face_), 0, -sin(face_)) * (9.0 * sin(tm * .42 + .4)) + Vector3(0, 7.0 + 5.0 * sin(tm * .5) - climb * .25, 0); eye = eye.lerp(to, 1.0 - exp(-dt * 2.6)) + b.vel * dt * .62; eye.y = maxf(eye.y, maxf(World.h(eye.x, eye.z), 0.0) + 3.0); look = look.lerp(b.pos + b.vel * .22 + Vector3(0, 1.5, 0), 1.0 - exp(-dt * 7.0)); roll_ = lerpf(roll_, -tv * .22, 1.0 - exp(-dt * 1.6))
		Game.cam.shot = [eye, look, 99.0, 52.0]; Game.cam.global_position = eye; Game.cam.look_at(look); Game.cam.rotate_object_local(Vector3.BACK, roll_)
	Game.cam.shot = []; b.here(false)

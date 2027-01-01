class_name Score
## The conductor: which music belongs to this moment. First what threatens him, then where he is. Every land, every kind of foe and every great one has its own (tools/score.py)
const LAND := {"Hearthhaven": "hearth", "The Singing Meadow": "explore", "Saltwick": "saltwick", "Amber Vale": "amber", "Frostvil": "frostvil", "The Whispering Woods": "woods", "The Old Ruins": "ruins", "Palm Reach": "palms", "Palm Islet": "palms", "The Echo Canyons": "canyon", "The High Table": "high", "The Cold Pass": "high", "Frostcrown": "crown", "The Crown": "crown", "Mirror Lake": "mirror", "Shrine Isle": "shrine", "The Drowned Choir": "choir", "The Far Spire": "far", "Gull Rock": "far", "The Open Sea": "sea", "The Hush Fortress": "fortress", "The Silent Organ": "organ"}
const FIGHTS := ["husk", "sentry", "wisp", "warden", "maestro", "hushfin", "beast", "storm", "umbral"]
static var land := ""; static var next := ""; static var since := 0.0; static var stay := 0.0; static var fight := ""; static var calm := 0.0
static func forget() -> void: land = ""; next = ""; fight = ""; calm = 0.0
static func near(o, p: Vector3, r: float) -> bool: return is_instance_valid(o) and o.global_position.distance_to(p) < r
## who is after him
static func threat(p: Vector3) -> String:
	var X = Game.main.wrath; var n := {}
	for f in Game.foes:
		if not is_instance_valid(f) or not f.alive(): continue
		if f is Brother: return "umbral"
		if f is Foe:
			if f.boss and f.on and near(f, p, 75.0): return f.kind
			if f.on and near(f, p, 34.0): n[f.kind] = n.get(f.kind, 0.0) + {"sentry": 2.6, "husk": 1.0, "wisp": .9}.get(f.kind, 1.0); if f.kind == "hushwing": n["wisp"] = n.get("wisp", 0.0) + 1.0; n.erase("hushwing")
	if X and not X.tw.is_empty() and X.tw.k > .2 and X.tw.p.distance_to(p) < 230.0 or X and X.tremble > .4 or X and is_instance_valid(X.fire) and near(X.fire, p, 70.0) and X.fire.burning() > 0: return "storm"
	for f in Game.main.pod.fins: if is_instance_valid(f) and f.alive() and near(f, p, 70.0): return "hushfin"
	var best := ""; for k in n: if best == "" or n[k] > n[best]: best = k
	if best: return best
	for w in Game.wild: if is_instance_valid(w) and w is Wild and w.on and w.alive() and near(w, p, 40.0): return "beast"
	return ""
static func place(h: Player, p: Vector3) -> String:
	if Game.story and is_instance_valid(Game.story.moral): return "moralith"
	if Game.main.king.sings(p): return "caer"
	if Game.inside: return "ruins" if str(Game.main.rooms.at.get("id", "")) in ["barrow", "vault", "shrine", "armoury", "rift0", "rift1", "rift2"] else land if land else "hearth"
	if Game.main.sanct.near: return "sanct"
	if h.boat: return "sea"
	var r := World.region(p)
	if r == "The Open Sea": for q in [["hearth", -150, 1330], ["saltwick", 1330, 1080], ["palms", 1080, 1450]]: if Vector2(p.x - q[1], p.z - q[2]).length() < 260.0 and p.y > -2.5: return q[0] # on the dock and in the shallows he is still at home
	return LAND.get(r, "explore")
static func lead(h: Player, dt: float) -> void:
	if Game.stage < 1: Snd.music(""); return
	if Game.main.finale.music: Snd.music("" if Game.main.finale.music == "-" else Game.main.finale.music, 2.0, 2.0); Snd.hushed = .55 if h.helix and h.helix.on > .3 else 1.0; return
	var p := h.global_position; var w := threat(p); calm = 0.0 if w else calm + dt; stay += dt
	if w: fight = w if fight == "" or fight not in ["warden", "maestro", "umbral"] or w in ["warden", "maestro", "umbral"] else fight
	elif calm > 4.5: fight = ""
	# a border crossed for a moment changes nothing
	var q := place(h, p); since = since + dt if q == next else 0.0; next = q; if land == "" or q != land and since > (1.2 if q in ["sanct", "caer", "moralith", "sea"] or land in ["sanct", "caer", "moralith"] else 3.0) and (stay > 10.0 or q in ["sanct", "caer", "moralith"]): land = q; stay = 0.0
	if fight: Snd.music(fight, .7, 1.0)
	else: Snd.music(land, 3.5, 3.0)
	Snd.hushed = .30 if h.helix and h.helix.on > .3 else 1.0

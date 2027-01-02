class_name Wild extends Mount
## An animal that lives its own life. Gentle ones run from haste and come to a quiet hand. Proud ones leave him be, warn him if he storms up to them, and fight only when struck. None of them dies: one that has had enough bows its head and goes.
# height, herd from, to, walk, run, life, harm, proud, room round it, how deep it grazes, glow
const K := {
	"cloudwool": [.98, 4, 7, 1.0, 6.2, 3.0, 0.0, false, .55, .55, Vector4(1, 1, 1, 0)], "fernhorn": [2.35, 2, 5, 1.5, 11.5, 4.0, 0.0, false, .55, 1.70, Vector4(.70, .95, .90, 1.2)], "lanternback": [1.95, 1, 2, .55, .8, 9.0, 0.0, false, 1.25, .40, Vector4(1.0, .55, .16, 1.3)],
	"thornback": [1.20, 1, 3, 1.2, 10.5, 7.0, 1.0, true, .70, .40, Vector4(.62, .46, .95, .7)], "stormhorn": [2.70, 2, 5, 1.2, 11.5, 14.0, 2.0, true, 1.05, .95, Vector4(.72, .93, 1.0, 1.0)], "rimebear": [1.95, 1, 1, 1.3, 7.6, 16.0, 2.0, true, 1.05, .50, Vector4(.55, .92, .95, .8)]}
const NM := {"cloudwool": "Cloudwool", "fernhorn": "Fernhorn", "lanternback": "Lanternback", "thornback": "Thornback", "stormhorn": "Stormhorn", "rimebear": "Rimebear"}
const TALE := {"cloudwool": "Its fleece is made of evening cloud. Gentle: walk up slowly and stroke it.", "fernhorn": "Ferns grow where other deer have horns. Shy: it runs from haste, and comes to a quiet hand.", "lanternback": "It carries a garden, and lamps for whoever is lost. Gentle and in no hurry at all.", "thornback": "A piece of the forest with a temper. It leaves you be, if you leave it be.", "stormhorn": "There is lightning in its horns, and its herd stands together. It leaves you be, if you leave it be.", "rimebear": "The mountain's own keeper. It warns before it strikes, and it strikes only if you do."}
var st := "calm"; var tm := 0.0; var hp := 3.0; var mx := 3.0; var high := 1.0; var rad := .6; var boss := false; var boss_name := ""; var on := false; var body = null; var free := false; var camp := "wild"; var proud := false; var herd: Array = []; var friend := 0.0; var peace := 0.0; var warnt := 0.0; var lost := 0.0; var dirv := Vector3.ZERO; var hit_ := false; var flash := 0.0; var call_t := randf_range(4, 30); var solid: AnimatableBody3D; var acc := 0.0; var idx := randi() % 6; var rear := 0.0; var bow := 0.0; var root := Vector3.ZERO; var lampw: OmniLight3D; var breath := randf() * 3.0; var k: Array; var held_ := 0.0
static func born(kn: String, p: Vector3) -> Wild:
	var s := randf_range(.90, 1.10); var b := Beast.make(kn, K[kn][0] * s); var m := Wild.new(); for c in b.get_children(): b.remove_child(c); m.add_child(c)
	for q in ["kind", "sk", "J", "B", "size", "mat", "LL"]: m.set(q, b.get(q))
	b.free(); m.k = K[kn]; m.position = p; m.home = p; m.root = p; m.goal = p; m.face = randf() * TAU; m.nm = NM[kn]; m.high = K[kn][0] * .8; m.rad = K[kn][8] * s; m.hp = K[kn][5]; m.mx = m.hp; m.proud = K[kn][7]; m.wait = randf_range(0, 6); m.graze_to = float(randf() < .5); var g: Vector4 = K[kn][10]; m.mat.set_shader_parameter("shine", g); m.mat.set_shader_parameter("weave", .45); return m
func _ready() -> void:
	Game.wild.append(self); solid = AnimatableBody3D.new(); solid.sync_to_physics = false; solid.collision_layer = 16 if kind != "lanternback" else 8; solid.collision_mask = 0; var c := CollisionShape3D.new()
	if kind == "lanternback": var y := CylinderShape3D.new(); y.radius = 1.15 * size / 1.9; y.height = high * .98; c.shape = y; c.position.y = y.height * .5
	else: var s := CapsuleShape3D.new(); s.radius = rad * .72; s.height = maxf(high * .95, s.radius * 2.05); c.shape = s; c.position.y = s.height * .5
	solid.add_child(c); add_child(solid)
	if kind == "lanternback": lampw = OmniLight3D.new(); lampw.light_color = Color(1, .66, .28); lampw.omni_range = 7.0; lampw.shadow_enabled = false; lampw.position.y = high * 1.1; add_child(lampw)
func _exit_tree() -> void: Game.wild.erase(self); Game.foes.erase(self)
func alive() -> bool: return st != "yield" and peace <= 0.0
func voice(mad := false, db := 0.0) -> void: Snd.at("beast_" + kind + ("_mad" if mad and proud else ""), global_position + Vector3(0, high, 0), db, randf_range(.92, 1.10) * (1.0 if size < 9 else 1.0))
func become(n: String) -> void: st = n; tm = 0.0
func rage(yes: bool) -> void:
	on = yes; mat.set_shader_parameter("wild", .55 if yes else 0.0); mat.set_shader_parameter("glow", Color.BLACK); mat.set_shader_parameter("shine", k[10])
	if yes and self not in Game.foes: Game.foes.append(self)
	elif not yes: Game.foes.erase(self)
## somebody struck it
func hurt(n: float, from: Vector3, heavy: bool) -> bool:
	if not alive(): return false
	flash = 1.0; friend = 0.0; Game.fx.leaves(global_position + Vector3(0, high * .6, 0), 5, {"cloudwool": Color(.95, .90, 1), "fernhorn": Color(.5, .8, .4), "lanternback": Color(.5, .7, .3), "thornback": Color(.45, .55, .3), "stormhorn": Color(.45, .52, .68), "rimebear": Color(.85, .97, 1)}[kind], .5)
	if not proud:
		voice(false, 2); for w in herd: if is_instance_valid(w) and w.global_position.distance_to(global_position) < 26: w.scare(from)
		Game.hint("gentle", "That one is gentle and will never fight you. Walk up slowly and stroke it instead.", 5); return true
	hp -= n * (1.5 if st == "stun" else 1.0); if hp <= 0.0: give_in(); return true
	var calm_: bool = not on; anger(from)
	if calm_: Game.hint("proud", "Now it fights! Watch how it gathers itself, and step aside. Run far away and it will let you go.", 6)
	if kind == "stormhorn" and calm_: var c := 0; for w in herd: if is_instance_valid(w) and w != self and not w.on and c < 2 and w.alive() and w.global_position.distance_to(global_position) < 24: w.anger(from); w.tm = -randf_range(.6, 1.6); c += 1
	if heavy and st == "wind" and kind != "rimebear": become("stun"); rear = 0.0
	return true
func anger(_from: Vector3) -> void:
	if on: return
	rage(true); voice(true, 3); become("chase"); lost = 0.0; wait = 0.0; graze_to = 0.0
func scare(from: Vector3) -> void:
	if st == "flee" and tm < 1.0 or kind == "lanternback" and st == "hide": return
	if kind == "lanternback": become("hide"); return
	become("flee"); graze_to = 0; var a := global_position - from; a.y = 0; a = (a.normalized() + Vector3(randf_range(-.5, .5), 0, randf_range(-.5, .5))).normalized(); dirv = away(a); goal = global_position + dirv * 30.0
func dry(p: Vector3) -> bool: return World.h(p.x, p.z) > 1.2 and not World.lake(p.x, p.z)
func away(d: Vector3) -> Vector3: # no land animal flees into the water, if there is any other way
	for k in 9:
		var e := d.rotated(Vector3.UP, ceilf(k * .5) * .4 * (1.0 if k % 2 else -1.0)); var o := global_position
		if dry(o + e * 8.0) and dry(o + e * 16.0) and dry(o + e * 28.0): return e
	return d
func give_in() -> void: # it has had enough. nobody is killed here
	rage(false); become("yield"); hp = mx; peace = 120.0; rear = 0.0; voice(false, 1); Game.fx.bloom(global_position, 2.2); for i in 4 if kind != "thornback" else 3: Game.main.drop(global_position + Vector3(0, 1.2, 0), "gem")
	if randf() < .6: Game.main.drop(global_position + Vector3(0, 1.2, 0), "heart")
	Game.flags["bowed"] = int(Game.num("bowed")) + 1; Game.hud.toast("The %s bows its head. It has had enough, and so have you." % nm, 3.5)
func soothe() -> void: # a song does what no blow can
	if on: rage(false)
	if st in ["chase", "wind", "charge", "stun", "warn", "flee", "hide", "rest"]: become("calm")
	peace = maxf(peace, 60.0); friend = maxf(friend, 25.0); rear = 0.0; Game.fx.motes(global_position + Vector3(0, high, 0), 6, Color(1, .85, .5), .6)
func may_stroke() -> bool: return st == "calm" and not on and (not proud or friend > 0.0)
func stroke() -> void:
	# he steps up to its side, the hand goes where the coat really is
	var h: Player = Game.hero; var f := Vector3(sin(face), 0, cos(face)); var p = h.global_position; var hl := absf(v3(J.HLd).z) * size; var c := global_position + f * clampf((p - global_position).dot(f), -hl * .6, hl * .8); var o = p - c; o.y = 0.0; var la := Vector3(f.z, 0, -f.x); o = (la * (1.0 if o.dot(la) >= 0.0 else -1.0) + o.normalized() * .25).normalized(); c = global_position + f * clampf((p - global_position).dot(f), -hl * .15, hl * .75); var wd: float = {"cloudwool": .46, "fernhorn": .15, "lanternback": .42, "thornback": .24, "stormhorn": .27, "rimebear": .32}[kind] * size
	h.face = atan2(-o.x, -o.z); h.lock = true; h.velocity = Vector3.ZERO; become("calm"); goal = global_position; wait = 3.5; graze_to = 0.0; held_ = 2.0; friend = 45.0; h.poser.pet_at = c + o * wd * .72 + Vector3(0, clampf(high * (.92 if high < 1.0 else .66), .55, 1.45), 0); h.poser.pet_to = 1.0
	var to = c + o * (wd + .40); to.y = maxf(World.h(to.x, to.z), minf(p.y, World.h(to.x, to.z) + .6)); var tw := create_tween(); tw.set_process_mode(Tween.TWEEN_PROCESS_PHYSICS); tw.tween_property(h, "global_position", to, .45).set_trans(Tween.TRANS_SINE)
	await get_tree().create_timer(.55, false).timeout; if not is_instance_valid(self) or not is_inside_tree(): h.lock = false; h.poser.pet_to = 0.0; return
	voice(false, -1); for i in 9: Game.fx.put(7, h.poser.pet_at + Game.fx.rv(.35) + Vector3(0, .25, 0), Vector3(0, .55, 0) + Game.fx.rv(.25), .10, .02, randf_range(.8, 1.5), [Color(1, .55, .65), Color(1, .80, .5)][i % 2], -.2)
	if kind == "cloudwool": for i in 5: Game.fx.put(0, h.poser.pet_at + Game.fx.rv(.2), Game.fx.rv(.5) + Vector3(0, .5, 0), .12, .4, .9, Color(.96, .92, 1, .8), -.2)
	h.hp = minf(h.hpmax, h.hp + 1.0); Game.hud.pulse("life"); var key := "pet_" + kind; if not Game.flag(key): Game.put(key); Game.hud.toast("The %s trusts you. It will stay near you for a while." % nm, 3.5); for i in 3: Game.main.drop(global_position + Vector3(0, high, 0), "gem")
	await get_tree().create_timer(.9, false).timeout; h.poser.pet_to = 0.0; h.lock = false
func near(d: float) -> bool: return Vector2(Game.hero.global_position.x - global_position.x, Game.hero.global_position.z - global_position.z).length() < d
func _physics_process(dt: float) -> void:
	idx += 1; acc += dt; var h: Player = Game.hero; var p = h.global_position; var to = p - global_position; var d := Vector2(to.x, to.z).length(); far = d > 85.0; if d > 40.0 and not on and idx % (3 if d > 70.0 else 2) != 0: return
	dt = acc; acc = 0.0; tm += dt; peace = maxf(0, peace - dt); friend = maxf(0, friend - dt); warnt -= dt; flash = maxf(0, flash - dt * 5.0); mat.set_shader_parameter("flash", flash * .7)
	var yaw := atan2(to.x, to.z); var sp := 0.0; var way := face; var run: float = k[4]; var lookh := Vector2.ZERO
	if on and (h.gone or Game.inside or h.mount != null and d > 14.0 or h.boat != null): rage(false); become("calm")
	call_t -= dt; if call_t < 0: call_t = randf_range(12, 45); if d < 60 and st == "calm": voice(false, -5)
	match st:
		"calm":
			wait -= dt; var hush: bool = h.spd < 3.2 and h.fightt <= 0.0 or friend > 0.0
			if d < 34 and not Game.flag("met_" + kind) and d > 1.0 and not Game.story.busy and not h.lock and Game.hud.card.is_empty(): Game.put("met_" + kind); Game.hud.found(nm, TALE[kind], "life" if not proud else "shrine")
			if not proud and kind != "lanternback" and not hush and d < (13.0 if kind == "fernhorn" else 5.5) and absf(to.y) < 6.0:
				for w in herd: if is_instance_valid(w) and w.global_position.distance_to(global_position) < 22: w.scare(p)
			elif proud and peace <= 0 and warnt <= 0.0 and d < (9.0 if kind == "rimebear" else 6.0) + rad and not hush and not h.lock and h.mount == null: become("warn"); warnt = 9.0; voice(false, 1)
			if friend > 0.0 and d > 3.2 + rad: goal = p - to.normalized() * (2.4 + rad); graze_to = 0.0
			elif wait < 0:
				if randf() < .5:
					goal = home + Vector3(randf_range(-13, 13), 0, randf_range(-13, 13)); wait = randf_range(5, 15); graze_to = 0.0; if World.h(goal.x, goal.z) < 1.2 or World.lake(goal.x, goal.z): goal = global_position if dry(global_position) else root
				else: graze_to = 1.0; wait = randf_range(5, 14); goal = global_position
			var q := goal - global_position; var l := Vector2(q.x, q.z).length()
			for w in herd: if is_instance_valid(w) and w != self: var a: Vector3 = global_position - w.global_position; var al := Vector2(a.x, a.z).length(); if al < rad + w.rad + .3 and al > .01: q += a / al * 3.0; if l < 1.2: l = 1.3
			held_ = maxf(0, held_ - dt); if held_ > 0: l = 0.0; lookh = Vector2(clampf(angle_difference(face, yaw), -1.1, 1.1) * .8, .15)
			if l > 1.2: sp = k[3] if l < 14 or friend <= 0 else k[3] * 2.4; way = atan2(q.x, q.z); graze_to = 0.0
			if friend > 0.0 and d > 7.0 and held_ <= 0 and kind != "lanternback": sp = minf(run, maxf(h.spd, k[3] * 2.0))
			if d < 11.0 and held_ <= 0: lookh = Vector2(clampf(angle_difference(face, yaw), -1.1, 1.1), .10 if d < 4 else 0.0)
			if d < 11.0 and graze_to > .5 and kind == "fernhorn" and friend <= 0: graze_to = 0.0; wait = 2.0
		"flee":
			var q := goal - global_position; if Vector2(q.x, q.z).length() < 3.0 or v < .5 and tm > .8: dirv = away(dirv.rotated(Vector3.UP, randf_range(-1.2, 1.2))); goal = global_position + dirv * 24.0
			way = atan2(q.x, q.z); sp = run; if tm > 3.0 and d > 18.0 or tm > 9.0: home = global_position if global_position.distance_to(root) < 55.0 and dry(global_position) else root; goal = home; become("calm"); wait = 2.0
		"hide": sp = 0; lookh = Vector2(0, -.4); bow = lerpf(bow, 1.0, 1 - exp(-dt * 6)); if tm > 5.0 and d > 4.0 or tm > 9.0: become("calm")
		"warn":
			way = yaw; sp = 0.0; lookh = Vector2(0, .0); graze_to = .5 + .5 * sin(tm * 9.0) if kind != "rimebear" else 0.0; rear = lerpf(rear, .30 if kind == "rimebear" and tm < 1.4 else 0.0, 1 - exp(-dt * 6)); if fmod(tm, .55) < dt and kind != "rimebear": Game.fx.dust(global_position + Vector3(sin(face), 0, cos(face)) * size * .5, 3)
			if tm > 2.0: become("calm"); graze_to = 0.0; wait = 3.0
		"chase":
			way = yaw; sp = run * .62; lookh = Vector2(clampf(angle_difference(face, yaw), -.8, .8), 0); lost = lost + dt if d > 30.0 else maxf(0, lost - dt); if lost > 3.0 or global_position.distance_to(root) > 95.0: rage(false); become("calm"); goal = root; return
			var rng := 9.0 if kind != "rimebear" else 3.0
			if d < rng and tm > .6 and absf(angle_difference(face, yaw)) < .6 and absf(to.y) < 3.0 and turn_(): become("wind"); Snd.at("beast_" + kind, global_position, 2, 1.2 if kind != "rimebear" else 1.0)
		"wind": # it gathers itself: this is the moment to see it coming
			way = yaw; sp = 0.0; var need := .80 if kind == "thornback" else 1.0 if kind == "stormhorn" else .72; var a := clampf(tm / need, 0, 1); graze_to = .9 if kind != "rimebear" else 0.0; mat.set_shader_parameter("glow", Color(k[10].x, k[10].y, k[10].z) * a * .42); mat.set_shader_parameter("shine", Vector4(k[10].x, k[10].y, k[10].z, k[10].w + a * 5.0))
			if kind == "rimebear": rear = lerpf(rear, .62, 1 - exp(-dt * 7))
			elif fmod(tm, .26) < dt: Game.fx.dust(global_position + Vector3(sin(face), 0, cos(face)) * size * .4, 3)
			if kind == "stormhorn" and randf() < dt * 26: Game.fx.put(10, nose() + Vector3(0, .7, 0) + Game.fx.rv(.7), Game.fx.rv(1), .35, .04, .14, Color(.65, .9, 1))
			if tm > need: dirv = Vector3(sin(yaw), 0, cos(yaw)); hit_ = false; graze_to = .35 if kind != "rimebear" else 0.0; become("charge" if kind != "rimebear" else "slam"); if kind != "rimebear": voice(true, 0)
		"charge":
			way = atan2(dirv.x, dirv.z); sp = run * 1.12; v = maxf(v, run * .8 if tm < .12 else v); if randf() < dt * 20: Game.fx.dust(global_position, 2)
			if not hit_ and near(rad + .75) and absf(to.y) < high and dirv.dot(Vector3(to.x, 0, to.z).normalized()) > -.2: hit_ = true; if h.hit(k[6], global_position - dirv): Game.shake(.4)
			if on_wall(global_position, dirv) or tm > .3 and v < 2.0:
				become("stun"); Game.shake(.3); Snd.at("sfx_bonk", global_position, 4, .7); Game.fx.chips(nose(), 9, Color(.5, .4, .3)); Game.stir(global_position + dirv * 1.5, 2.5); var T: Array = Game.main.flora.trees(global_position + dirv * 1.5, 2.2); if T: Game.shake_tree(T[0], true)
			elif tm > (1.05 if kind == "thornback" else 1.35):
				become("rest"); if kind == "stormhorn": Game.fx.slam(global_position + dirv * 1.4, 3.6); Snd.at("sfx_thunder_call", global_position, -4, 1.3); for i in 12: Game.fx.put(10, global_position + dirv * 1.4 + Game.fx.rv(2.4) * Vector3(1, .2, 1), Vector3(0, 1.5, 0), .5, .05, .25, Color(.65, .9, 1)); if near(4.2) and not hit_ and h.is_on_floor(): h.hit(1.0, global_position)
		"slam":
			way = yaw if tm < .1 else face; rear = lerpf(rear, -.10, 1 - exp(-dt * 22))
			if tm > .13 and not hit_:
				hit_ = true; var c := global_position + Vector3(sin(face), 0, cos(face)) * (rad + 1.2); Game.fx.slam(c, 3.4); Spell.ice(c, Vector3(sin(face), 0, cos(face))); Snd.at("sfx_slam", c, 0); Snd.at("sfx_ice", c, -2); Game.shake(.35); for i in 14: Game.fx.put(5, c + Game.fx.rv(1.4) * Vector3(1, .2, 1), Game.fx.rv(2.0) + Vector3(0, 4.0, 0), .16, .06, .9, Color(.72, .96, 1), 11, randf_range(-9, 9), .4)
				if Vector2(p.x - c.x, p.z - c.z).length() < 2.7 and p.y - c.y < 1.3: h.hit(k[6], global_position)
			if tm > .5: become("rest")
		"rest": sp = 0.0; graze_to = .3; mat.set_shader_parameter("glow", Color.BLACK); mat.set_shader_parameter("shine", k[10]); if tm > (1.2 if kind != "rimebear" else 1.4): become("chase"); graze_to = 0.0
		"stun": sp = 0.0; graze_to = .6; mat.set_shader_parameter("glow", Color.BLACK); mat.set_shader_parameter("shine", k[10]); if fmod(tm, .2) < dt: var a := tm * 6.0; Game.fx.put(3, nose() + Vector3(cos(a) * .5, .7, sin(a) * .5), Vector3.ZERO, .10, .03, .4, Color(1, .9, .4)); if tm > 2.0: become("chase"); graze_to = 0.0
		"yield": way = yaw if tm < 1.0 else face; sp = 0.0; bow = lerpf(bow, 1.0, 1 - exp(-dt * 4)); if tm > 2.4: become("flee"); dirv = -to.normalized(); dirv.y = 0; goal = global_position + dirv * 26.0; tm = 4.0
	if st not in ["hide", "yield"]: bow = lerpf(bow, 0.0, 1 - exp(-dt * 3))
	if st not in ["warn", "wind", "slam"]: rear = lerpf(rear, 0.0, 1 - exp(-dt * 6))
	walk(dt, way, sp); pitch = -rear; if rear > .01: global_position.y += sin(rear) * absf(v3(J.HLd).z) * size
	var gz := graze * 0.0; look = look.lerp(lookh if graze_to < .4 else Vector2(0, gz), 1 - exp(-dt * 4)); graze = lerpf(graze, maxf(graze_to, bow * .75), 1 - exp(-dt * 2.0)); if d < 75.0: pose(dt)
	if lampw: lampw.light_energy = lerpf(lampw.light_energy, 1.5 * Game.sky.night * float(d < 60), .1); lampw.visible = lampw.light_energy > .02
	if d < 22 and Game.sky.night + float(World.under(global_position.x, global_position.z) == 3) > .6: breath -= dt; if breath < 0 and kind != "lanternback": breath = 2.4; for i in 3: Game.fx.put(0, nose(), Vector3(sin(face), .25, cos(face)) * .7 + Game.fx.rv(.15), .08 * high, .32 * high, .9, Color(1, 1, 1, .30))
func nose() -> Vector3: return sk.global_transform * (sk.get_bone_global_pose(B.head) * (v3(J.nose) - v3(J.head)))
## only two at a time come at him
func turn_() -> bool:
	var n := 0; for f in Game.foes: if is_instance_valid(f) and f != self and f.st in ["strike", "wind", "charge", "slam"]: n += 1
	return n < 2
## for tests
func go_(n: String) -> void:
	if n == "walk": goal = global_position + Vector3(sin(face), 0, cos(face)) * 9.0; wait = 99.0; graze_to = 0.0
	if n == "run": become("flee"); dirv = Vector3(sin(face), 0, cos(face)); goal = global_position + dirv * 60.0

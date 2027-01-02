class_name Moralith extends Node3D
## The Moralith, keeper of the deep: a whole dragon of the sea, built and moved like his brother (umbral.gd, DRAGON_KIT.md). He stands in the water to his belly, his tail rides on the waves behind him, his fins fill like sails.
## His head is above this node, 16 m over the sea (the cameras aim at 14.4, so that the words below never hide his mouth); he looks along +z. up: 0 under the sea .. 1 risen
const TALL_ := 26.0; const HEAD := 15.9
var u: Umbral; var up := 0.0; var was := 0.0; var t := randf() * 9.0; var talk := 0.0; var eyes := 0.0; var wetness := 0.0; var open_ := 0.0; var risen := false; var deep := 0.0; var back := 0.0; var F := Vector3.BACK; var R := Vector3.RIGHT; var burst := false; var wing_bones := []
## the great head speaks: jaws in time with the voice, the head turned to Asa, a mood in every sentence
const MOODS := {"": [.0, .0, .0, .6], "joy": [-.10, .10, .6, 1.2], "laugh": [-.16, .10, .6, 1.5], "sad": [.24, -.05, -.2, .5], "cry": [.28, -.05, -.2, .7], "fear": [-.06, -.35, .5, 1.0], "anger": [.10, .85, -1.0, 1.7], "shout": [-.12, .70, -.6, 2.0], "wonder": [-.10, .25, 1.0, .9], "tender": [.16, .45, .4, .6], "solemn": [.05, .15, -.3, .7], "whisper": [.18, .60, .1, .5], "tease": [.0, .3, .5, 1.0], "firm": [.02, .5, -.6, 1.2], "weak": [.30, -.1, .0, .35]} # head down, reach, fins (spread in wrath and in joy), liveliness
var feel := [0.0, 0.0, 0.0, .6]; var jaw := 0.0; var aim := Vector2.ZERO; var push := 0.0; var beat := 0.0; var blinkt := 3.0; var blink := 0.0
func muzzle() -> Vector3: return u.muzzle()
## slow at first, as so much water has to be lifted, then steady
static func rising(k: float) -> float: k = clampf(k, 0.0, 1.0); return lerpf(k * .55, 1.0 - pow(1.0 - k, 2.0), smoothstep(.15, .85, k))
func _ready() -> void:
	u = Umbral.new(); u.who = "moralith"; u.tall = TALL_; u.spoke = false; add_child(u); u.top_level = true; u.physics_interpolation_mode = Node.PHYSICS_INTERPOLATION_MODE_OFF; u.face = global_rotation.y; u.lastf = u.face; F = Vector3(sin(u.face), 0, cos(u.face)); R = Vector3(F.z, 0, -F.x)
	deep = u.j("head").y * u.size - HEAD; back = u.j("head").z * u.size; u.floor_at = bed; u.global_position = global_position - F * back - Vector3(0, deep, 0); u.fold = 1.0; u.fold_to = 1.0; u.ember = .8; u.ember_to = .8; u.visible = false
	for w in ["fL", "fR"]: for f in "1234": for k in [3, 5, 7]: wing_bones.append("%s%s%02d" % [w, f, k])
## what his feet stand on, and behind him the waves on which the tail lies like a snake
func bed(p: Vector3) -> float: var z := -(p - u.global_position).dot(F); return lerpf(global_position.y - deep, global_position.y - 1.0 + .9 * sin(z * .30 - t * 1.25) + .4 * sin(z * .13 + t * .7), smoothstep(5.0, 11.0, z))
func sea() -> float: return global_position.y
func _process(dt: float) -> void:
	t += dt; var rise := (up - was) / maxf(dt, .001); was = up; u.visible = up > .004; if not u.visible: return
	if up > .97 and not risen: risen = true
	# he comes with folded wings, throws the head back, and then spreads them; going down he folds them again
	if rise < -.01: open_ = 0.0; u.fold_to = 1.0; u.rear_to = 0.0; u.whip = sin(t * 2.0) * .8
	elif up > .72: open_ += dt; u.fold_to = 0.0 if open_ < 3.4 else clampf(.20 + .07 * sin(t * .33) - maxf(0.0, feel[2]) * .16 - maxf(0.0, -float(feel[2])) * .20, 0.0, 1.0); u.rear_to = .34 if open_ < .9 else 0.0
	if rise > .02: wetness = 1.0
	if up > .25 and rise > .05 and not burst: burst = true; surge(1.0)
	if open_ > .25 and open_ - dt <= .25: surge(.7); Snd.play("sfx_dragon_wing", 2, .62)
	wetness = maxf(0.0, wetness - dt * .085)
	# the voice
	var on := Snd.talking("The Moralith"); var mt := Snd.mouth() if on else Vector2.ZERO; var M: Array = MOODS.get(Snd.mood() if on else "", MOODS[""]); for k in 4: feel[k] = lerpf(feel[k], M[k], 1.0 - exp(-dt * (2.4 if on else 1.0)))
	var e: float = feel[3]; if mt.x > push + .32 and beat <= 0.0: beat = .7
	push = lerpf(push, mt.x, 1.0 - exp(-dt * 4.0)); beat = maxf(0.0, beat - dt); var nd := sin((1.0 - beat / .7) * PI) if beat > 0.0 else 0.0; talk = lerpf(talk, mt.x, 1.0 - exp(-dt * 9.0))
	# so large a jaw is never quite still, and never as quick as a man's
	u.jaw_to = .05 + .03 * sin(t * .9) + talk * (.50 + .16 * minf(e, 1.8)) if on else .02 + .02 * sin(t * .8); if rise > .05 and up > .2: u.jaw_to = .75 * smoothstep(.2, .5, up) * smoothstep(1.0, .9, up)
	u.deep_light = lerpf(u.deep_light, talk * .55 + (.16 if rise > .05 else 0.0), 1.0 - exp(-dt * 8.0))
	# he looks at Asa
	if Game.hero and up > .3: var q := Game.hero.global_position + Vector3(0, 1, 0) - u.head_at(); var d := Vector2(q.dot(R), q.dot(F)); aim = aim.lerp(Vector2(clampf(atan2(d.x, maxf(d.y, .5)), -.80, .80), clampf(atan2(-q.y, maxf(d.length(), 3.0)) * (.30 if Game.cam.shot else .95), -.15, .16 if Game.cam.shot else .46)), 1.0 - exp(-dt * .9))
	u.look_to = Vector2(aim.x + sin(t * .29) * .05 + (sin(t * 2.1) * .06 * push if feel[2] < -.4 else 0.0), aim.y - .04 + feel[0] * .45 + nd * .09 * e + sin(t * .53) * .02); u.drop_to = float(feel[1]) * .10 + nd * .02 * e
	blinkt -= dt; if blinkt < 0.0: blinkt = randf_range(3.0, 7.0); blink = 1.0
	blink = maxf(0.0, blink - dt * 1.9); u.lid = sin(blink * PI); u.eyes = eyes * .8 + talk * .5 + maxf(-float(feel[2]), 0.0) * .4; u.ember_to = .75 + .25 * talk + .35 * maxf(-float(feel[2]), 0.0)
	u.pose(dt); u.model.position.y += lerpf(-28.0, 0.0, up) + sin(t * .55) * .30
	water(dt, rise)
	if on and talk > .35 and randf() < dt * 40.0 * talk: var mz := muzzle(); var f := (u.ahead() + Vector3(0, -.2, 0)).normalized(); Game.fx.put(1, mz + R * randf_range(-.8, .8) + Vector3(0, randf_range(-.5, .3), 0), f * randf_range(4, 9) + Vector3(randf_range(-1, 1), randf_range(0, 2), randf_range(-1, 1)), .16, .06, 1.1, Color(.86, .97, 1, .85), 9); if randf() < .35: Game.fx.put(0, mz, f * randf_range(2, 5), .5, 2.4, 1.3, Color(.85, .95, 1, .16), 0, 0, 1.2)
## the sea gives way: a wall of spray runs out over the water
func surge(e: float) -> void:
	var c := u.global_position + F * 4.0; c.y = sea(); Game.blast(c, 2.2 * e, 70.0); Game.shake(.35 * e); Game.rumble(.6 * e, .5);
	for k in 40: var a := k * TAU / 40.0 + randf() * .1; var o := Vector3(cos(a), 0, sin(a)); Game.fx.put(0, c + o * randf_range(6.0, 9.0) + Vector3(0, .5, 0), o * randf_range(9.0, 13.0) * (.5 + .5 * e) + Vector3(0, randf_range(.5, 2.0), 0), 1.6, randf_range(3.6, 5.5), randf_range(1.3, 2.3), Color(.93, .98, 1, .34), .6, randf_range(-.3, .3), .9) # mist that runs out low over the water
	for i in int(90 * e): var a := randf() * TAU; var o := Vector3(cos(a), 0, sin(a)); Game.fx.put(1, c + o * randf_range(3.0, 7.0), o * randf_range(3.0, 9.0) + Vector3(0, randf_range(5.0, 16.0) * e, 0), randf_range(.24, .60), .08, randf_range(1.2, 2.6), Color(.9, .98, 1, .95), 10)
	for i in int(44 * e): var a := randf() * TAU; var o := Vector3(cos(a), 0, sin(a)); Game.fx.put(0, c + o * randf_range(3.0, 7.0), o * randf_range(5.0, 11.0) + Vector3(0, randf_range(2.0, 9.0) * e, 0), 1.6, randf_range(4.0, 8.0), randf_range(1.2, 2.2), Color(.93, .98, 1, .42), 2.0, 0, 1.1)
	Game.fx.ring(c + Vector3(0, .05, 0), 12.0 * e)
## where he goes through the surface it foams; what he has lifted out of the sea runs down from him in streams
func water(dt: float, rise: float) -> void:
	var y := sea(); var busy_ := clampf(absf(rise) * 4.0, 0.0, 1.0); if randf() < dt * (7.0 + 16.0 * busy_): var z := randf_range(-9.0, 9.5); var p := u.global_position + F * z + R * (3.4 if randf() < .5 else -3.4) * randf_range(.8, 1.15); p.y = y + .1; Game.fx.splash(p, .7 + 1.1 * busy_)
	if up > .7 and u.tail.size() > 8 and randf() < dt * 7.0: var q: Vector3 = u.tail[randi_range(u.tail.size() / 2, u.tail.size() - 1)]; if absf(q.y - y) < 1.2: Game.fx.splash(Vector3(q.x, y + .05, q.z), .6)
	if rise > .03 and randf() < dt * 30.0: var a := randf() * TAU; var o := F * cos(a) * 6.0 + R * sin(a) * 4.2; var q := u.global_position + F * 2.0 + o; q.y = y; Game.fx.put(0, q, o * .5 + Vector3(0, randf_range(2.0, 6.0), 0), 1.4, randf_range(3.5, 6.0), randf_range(1.0, 1.8), Color(.94, .98, 1, .5), 3.0) # the water he lifts pours back around him
	var n := wetness * wetness * 150.0 * dt; while n > randf(): n -= 1.0; var b: String = wing_bones.pick_random() if randf() < .55 else ["neck2", "neck3", "head", "jaw", "chest"].pick_random(); var p := u.at(b) + Vector3(randf_range(-1.2, 1.2), randf_range(-1.4, .2), randf_range(-1.2, 1.2)); if p.y > y + 1.0: Game.fx.put(1, p, Vector3(randf_range(-.6, .6), -1.5, randf_range(-.6, .6)) + Vector3(0, rise * 8.0, 0), randf_range(.20, .48), .10, clampf(sqrt(2.0 * (p.y - y) / 9.0), .3, 1.8), Color(.86, .97, 1, .85), 9)

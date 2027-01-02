class_name Moralith extends Node3D
## The Moralith, keeper of the deep: a dragon of the sea. He has no wings and never had any: a head with upright spines, a neck like a tower, four clawed legs and a body longer than three ships, with which he slithers through the water like a snake.
## How the body moves is in serpent.gd, how it was built in tools/serpent.py. Here is what he does: he comes, rises, speaks, listens, and goes down again.
## When he has risen his head is above this node, 16 m over the sea, and he faces along its +z. Places of a way are given from there: x to his left, y up, z ahead.
const UP := 21.5
## at the first meeting: he cuts across before the bow, goes once round the boat, and comes back to his place
const ROUND := [Vector3(-78, -11, -26), Vector3(-50, -6, 0), Vector3(-24, 0, 13), Vector3(4, 0, 15), Vector3(25, 0, 26), Vector3(28, 0, 43), Vector3(13, 0, 61), Vector3(-10, 0, 63), Vector3(-27, 0, 49), Vector3(-28, 0, 28), Vector3(-23, 0, 8), Vector3(-16, 0, -5), Vector3(-8, 0, -6), Vector3(-1, 0, -2)]
## before the gate: he lies across the way behind him, from side to side
const BAR := [Vector3(-46, 0, -44), Vector3(-26, 0, -38), Vector3(-4, 0, -43), Vector3(18, 0, -38), Vector3(24, 0, -25), Vector3(8, 0, -20), Vector3(-10, 0, -19), Vector3(-15, 0, -9), Vector3(-9, 0, -3), Vector3(-2, 0, -2)]
## and when Asa has to prove himself he lies in a ring: the coil before him (COIL) carries Asa
const RING := [Vector3(14, 0, -20), Vector3(0, 0, -19), Vector3(-13, 0, -14), Vector3(-19, 0, -2), Vector3(-17, 0, 9), Vector3(-9, 0, 15.5), Vector3(0, 0, 16.5), Vector3(8, 0, 14.5), Vector3(15, 0, 7), Vector3(16, 0, -1), Vector3(12, 0, -5), Vector3(6, 0, -4)]; const COIL := Vector3(0, 0, 16.5)
var u: Serpent; var froth: Froth; var t := randf() * 9.0; var talk := 0.0; var eyes := 0.0; var wetness := 1.0; var F := Vector3.BACK; var L := Vector3.RIGHT; var phase := ""; var risen := 0.0; var broke := false; var lastup := 0.0; var coil_s := 0.0; var calm := 0.0; var roar := 0.0
## the great head speaks: jaws in time with the voice, the head turned to Asa, a mood in every sentence
const MOODS := {"": [.0, .0, .0, .6], "joy": [-.10, .10, .6, 1.2], "laugh": [-.16, .10, .6, 1.5], "sad": [.24, -.05, -.2, .5], "cry": [.28, -.05, -.2, .7], "fear": [-.06, -.35, .5, 1.0], "anger": [.10, .85, -1.0, 1.7], "shout": [-.12, .70, -.6, 2.0], "wonder": [-.10, .25, 1.0, .9], "tender": [.16, .45, .4, .6], "solemn": [.05, .15, -.3, .7], "whisper": [.18, .60, .1, .5], "tease": [.0, .3, .5, 1.0], "firm": [.02, .5, -.6, 1.2], "weak": [.30, -.1, .0, .35]} # head down, reach, sail (raised in wrath and in joy), liveliness
var feel := [0.0, 0.0, 0.0, .6]; var aim := Vector2.ZERO; var push := 0.0; var beat := 0.0; var blinkt := 3.0; var blink := 0.0
func muzzle() -> Vector3: return u.muzzle()
func _ready() -> void: F = global_basis.z.normalized(); L = Vector3(F.z, 0, -F.x); u = Serpent.new(); add_child(u); froth = Froth.new(); add_child(froth); u.visible = false; u.face = F
func here(v: Vector3) -> Vector3: return Vector3(global_position.x, 0, global_position.z) + L * v.x + F * v.z + Vector3(0, v.y, 0)
func ways(a: Array) -> PackedVector3Array:
	var o := PackedVector3Array(); for v in a: o.append(here(v))
	return o
## he comes swimming along a way and lies at its end
func come(a: Array, fast: float) -> void: u.lay_out(ways(a), 2.0); u.speed = fast; u.speed_to = fast; phase = "swim"; u.visible = true
## he lies there already, deep down, and nobody knows
func lie(a: Array, coil := false) -> void:
	u.lay_out(ways(a)); u.sunk = 1.0; u.sunk_to = 1.0; u.visible = true; phase = "lie"
	if coil: coil_s = UP + u.where(here(COIL)); u.still_from = coil_s - 5.5; u.still_to = coil_s + 5.5; u.roll_at = -1.22
func there() -> bool: return u.left_to_go() < .6
func rise() -> void: phase = "rise"; u.rise_to = UP; u.sunk_to = 0.0; broke = false
func up() -> float: return clampf(u.rise / UP, 0.0, 1.0)
## head first, aside and down, and all of him after it through the same place in the water
func go_down(_side := 1.0) -> float: # on in the way he looks along his own back, in a wide bend away from Asa. Tells to which side he goes
	phase = "down"; u.still_from = -1.0; u.still_to = -1.0; var h := Vector3(u.heading.x, 0, u.heading.z).normalized(); var sd := 1.0 if h.dot(L) > 0.0 else -1.0; var p := u.path[u.path.size() - 1]; var away := atan2(-F.x + L.x * sd * .5, -F.z + L.z * sd * .5); var a := atan2(h.x, h.z); var o := PackedVector3Array(); var deep := [-1.0, -5.0, -10.0, -14.0, -17.0, -18.0, -18.0, -18.0, -18.0, -18.0]
	for k in 10: o.append(Vector3(p.x, deep[k], p.z) + Vector3(sin(a), 0, cos(a)) * 13.0); p = o[k]; a += sd * minf(absf(angle_difference(a, away)), .80)
	u.way_on(o); u.rise_to = 0.0; u.rise_k = 1.25; u.speed_to = 15.0; return sd
func gone() -> bool: return phase == "down" and u.end > u.goal - 46.0
## the top of the coil that carries Asa
func back_at(s: float) -> Vector3: var f = s / u.step; var i := clampi(int(f), 0, u.M - 2); var p = u.pts[i].lerp(u.pts[i + 1], f - i); return p + Vector3(0, float(u.girth(i)[0]) * u.size * .96, 0)
func _process(dt: float) -> void:
	t += dt; if not u.visible: return
	var h0 = u.rise; var on := Snd.talking("The Moralith"); var mt := Snd.mouth() if on else Vector2.ZERO; var M: Array = MOODS.get(Snd.mood() if on else "", MOODS[""]); for k in 4: feel[k] = lerpf(feel[k], M[k], 1.0 - exp(-dt * (2.4 if on else 1.0)))
	var e: float = feel[3]; if mt.x > push + .32 and beat <= 0.0: beat = .7
	push = lerpf(push, mt.x, 1.0 - exp(-dt * 4.0)); beat = maxf(0.0, beat - dt); var nd := sin((1.0 - beat / .7) * PI) if beat > 0.0 else 0.0; talk = lerpf(talk, mt.x, 1.0 - exp(-dt * 9.0)); var climb = u.vel
	# so large a jaw is never quite still, and never as quick as a man's. When he has come up he roars
	if phase == "rise" and up() > .55 and roar == 0.0: roar = .001
	if roar > 0.0: roar += dt
	var cry := smoothstep(0.0, .5, roar) * smoothstep(2.6, 1.7, roar) if roar > 0.0 else 0.0
	u.jaw_to = maxf(cry * .95, .05 + .03 * sin(t * .9) + talk * (.46 + .16 * minf(e, 1.8)) if on else .02 + .02 * sin(t * .8)); u.deep_light = lerpf(u.deep_light, talk * .5 + cry * .35, 1.0 - exp(-dt * 8.0))
	# he looks at Asa: from a boat's length away over his snout, and down to him when he stands at his feet
	if Game.hero and up() > .3: var q = Game.hero.global_position + Vector3(0, 1, 0) - u.head_at(); var d := Vector2(q.dot(L), q.dot(F)); aim = aim.lerp(Vector2(clampf(atan2(d.x, maxf(d.y, .5)), -.85, .85), clampf(atan2(-q.y, maxf(d.length(), 3.0)) * (.34 if Game.cam.shot else .85), -.15, .20 if Game.cam.shot else .62)), 1.0 - exp(-dt * .9))
	elif up() < .3: aim = aim.lerp(Vector2.ZERO, 1.0 - exp(-dt * 1.5))
	u.look_to = Vector2(aim.x + sin(t * .29) * .06 + (sin(t * 2.1) * .06 * push if feel[2] < -.4 else 0.0), aim.y - .04 + feel[0] * .45 + nd * .09 * e + sin(t * .53) * .02 - cry * .42); u.reach_to = float(feel[1]) * .5 + nd * .05 * e - cry * .4
	blinkt -= dt; if blinkt < 0.0: blinkt = randf_range(3.0, 7.0); blink = 1.0
	blink = maxf(0.0, blink - dt * 1.9); u.lid = sin(blink * PI); u.eyes = eyes * .8 + talk * .5 + maxf(-float(feel[2]), 0.0) * .4; u.ember = .75 + .25 * talk + .35 * maxf(-float(feel[2]), 0.0); u.sail_to = clampf(.72 + absf(feel[2]) * .3 + cry * .4 + .05 * sin(t * .5) - (.25 if phase == "down" else 0.0), 0.0, 1.15)
	u.wave_to = (.62 if phase != "swim" and phase != "down" else 1.0) * (1.0 - .6 * calm); u.pose(dt); risen = u.rise; if climb > 1.0 or phase == "swim": wetness = 1.0
	wetness = maxf(0.0, wetness - dt * .075); u.wet_ = wetness; water(dt, climb); froth.lie(u, dt)
	if phase == "rise" and not broke and u.rise > 1.5: broke = true; surge(1.0); Snd.play("sfx_rogue_wave", -4, .8)
	if on and talk > .35 and randf() < dt * 40.0 * talk: var mz := muzzle(); var f = (u.ahead() + Vector3(0, -.2, 0)).normalized(); Game.fx.put(1, mz + L * randf_range(-.8, .8) + Vector3(0, randf_range(-.5, .3), 0), f * randf_range(4, 9) + Vector3(randf_range(-1, 1), randf_range(0, 2), randf_range(-1, 1)), .16, .06, 1.1, Color(.86, .97, 1, .85), 9); if randf() < .35: Game.fx.put(0, mz, f * randf_range(2, 5), .5, 2.4, 1.3, Color(.85, .95, 1, .16), 0, 0, 1.2)
	h0 = h0
## the sea gives way: a crater, columns of water, mist that runs out low
func surge(e: float) -> void:
	var c = u.front(); c.y = u.swell(c); Game.sea.drop(c, 3.4 * e); Game.shake(.35 * e); Game.rumble(.6 * e, .5)
	for i in int(80 * e): var a := randf() * TAU; var o := Vector3(cos(a), 0, sin(a)); Game.fx.put(1, c + o * randf_range(1.5, 5.0), o * randf_range(2.0, 8.0) + Vector3(0, randf_range(5.0, 16.0) * e, 0), randf_range(.24, .60), .08, randf_range(1.2, 2.6), Color(.9, .98, 1, .95), 10)
	for i in int(36 * e): var a := randf() * TAU; var o := Vector3(cos(a), 0, sin(a)); Game.fx.put(0, c + o * randf_range(1.5, 5.0), o * randf_range(4.0, 9.0) + Vector3(0, randf_range(2.0, 9.0) * e, 0), 1.4, randf_range(4.0, 7.5), randf_range(1.2, 2.2), Color(.93, .98, 1, .42), 2.0, 0, 1.1)
	for k in 30: var a := k * TAU / 30.0 + randf() * .1; var o := Vector3(cos(a), 0, sin(a)); Game.fx.put(0, c + o * randf_range(4.0, 7.0) + Vector3(0, .5, 0), o * randf_range(8.0, 12.0) * (.5 + .5 * e) + Vector3(0, randf_range(.5, 2.0), 0), 1.6, randf_range(3.6, 5.5), randf_range(1.3, 2.3), Color(.93, .98, 1, .34), .6, randf_range(-.3, .3), .9)
## where his back goes through the surface it foams; before his breast a wave stands when he swims; what he has lifted out of the sea runs down from him
func water(dt: float, climb: float) -> void:
	var sp := clampf(u.speed / 14.0, 0.0, 1.0); var n := dt * (4.0 + 22.0 * sp + 20.0 * clampf(absf(climb) * .3, 0.0, 1.0))
	while n > randf():
		n -= 1.0; var i := randi_range(0, u.M - 2); var p = u.pts[i]; var g: Array = u.girth(i); var y = u.swell(p); var top = p.y + float(g[1]) * u.size; var bot = p.y - float(g[2]) * u.size
		if top > y - .3 and bot < y: var s := 1.0 if randf() < .5 else -1.0; var o := Vector3(u.left[i].x, 0, u.left[i].z) * s; var w = p + o * float(g[0]) * u.size * 1.02; w.y = y + .1; var mv = (u.pts[i] - u.pts[mini(i + 1, u.M - 1)]).normalized() * u.speed * .25; Game.fx.put(0, w, o * randf_range(.8, 2.2) + mv + Vector3(0, randf_range(.2, .9), 0), .7, randf_range(2.4, 4.4) * (.7 + .5 * sp), randf_range(.9, 1.6), Color(.95, .99, 1, .12 + .12 * sp), .4, randf_range(-.4, .4), 1.2)
		if sp > .3 and top > y and bot < y and randf() < .4: var s := 1.0 if randf() < .5 else -1.0; Game.fx.put(1, Vector3(p.x, y + .2, p.z) + u.left[i] * s * float(g[0]) * u.size, u.left[i] * s * randf_range(1.0, 3.5) + Vector3(0, randf_range(1.5, 4.5), 0), randf_range(.14, .30), .05, randf_range(.5, 1.0), Color(.92, .98, 1, .9), 9)
	if sp > .25 and u.rise < 3.0: # the wave before him
		var c = u.at("head", Vector3(0, -.06, .16)); var y = u.swell(c)
		if absf(c.y - y) < 3.5 and randf() < dt * 46.0 * sp: var s := 1.0 if randf() < .5 else -1.0; var o := Vector3(u.heading.z, 0, -u.heading.x) * s; Game.fx.put(0 if randf() < .6 else 1, Vector3(c.x, y + .2, c.z) + o * randf_range(.6, 1.6), o * randf_range(3.0, 6.0) + u.heading * u.speed * .35 + Vector3(0, randf_range(1.5, 4.0), 0), .5, randf_range(.3, 2.6), randf_range(.7, 1.3), Color(.95, .99, 1, .6), 5.0, 0, .6)
	if climb > .6 and randf() < dt * 30.0: var a := randf() * TAU; var q = u.front() + Vector3(cos(a) * 3.2, 0, sin(a) * 3.2); q.y = u.swell(q); Game.fx.put(0, q, Vector3(cos(a), 0, sin(a)) * 2.0 + Vector3(0, randf_range(2.0, 6.0), 0), 1.4, randf_range(3.0, 5.0), randf_range(1.0, 1.8), Color(.94, .98, 1, .5), 3.0)
	var nn := wetness * wetness * 110.0 * dt * smoothstep(1.0, 6.0, u.rise)
	while nn > randf():
		nn -= 1.0; var i := randi_range(0, maxi(1, int(u.rise / u.step) - 2)); var p = u.pts[i] + Vector3(randf_range(-1.6, 1.6), randf_range(-1.0, .6), randf_range(-1.6, 1.6)) if randf() < .8 else u.at(["jaw", "sLb", "sRb", "sCb"].pick_random()); var y = u.swell(p)
		if p.y > y + 1.0: Game.fx.put(1, p, Vector3(randf_range(-.6, .6), -1.0 + climb * .8, randf_range(-.6, .6)), randf_range(.18, .42), .08, clampf(sqrt(2.0 * (p.y - y) / 9.0), .3, 1.8), Color(.86, .97, 1, .85), 9)

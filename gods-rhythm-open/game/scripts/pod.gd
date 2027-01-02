extends Node3D
## The Lumari: three spirits of the deep with the night sky in their skin. Whoever sails or swims in the open sea is under their care.
var pod := []; var fins := []; var here := 0.0; var t := 0.0; var hunt := 22.0; var call := 3.0; var gift := 0.0; var told := 0.0
class Lumari extends Swimmer:
	var i := 0; var prey = null; var next := 3.0; var cool := 0.0; var state := "with"
	func _init(n: int) -> void: i = n; Swimmer.dress(self, "lumari", [3.0, 2.6, 2.1][n]); amp = .075; quick = 3.0; crest = -.34; next = 2.0 + n * 1.7
func _ready() -> void:
	for i in 3: var l := Lumari.new(i); l.visible = false; add_child(l); pod.append(l)
## out where the sea is the sea: no lake, no river, no wading
func at_sea() -> bool:
	var h: Player = Game.hero; if Game.mode != "play" or Game.inside or Game.main.king.within(h.global_position) or h.gone or not (h.boat or h.st == "swim"): return false
	var p = h.global_position; return World.water(p.x, p.z) == 0.0 and World.h(p.x, p.z) < -4.0
func may_lunge(f: Hushfin) -> bool:
	for o in fins: if is_instance_valid(o) and o != f and o.st in ["aim", "lunge"]: return false
	return not Game.story.busy and not Game.hero.lock
func sea_spot(p: Vector3, a: float, r: float) -> Vector3: # a deep place at about that distance
	for k in 12: var q := p + Vector3(cos(a + k * .5), 0, sin(a + k * .5)) * r; if World.h(q.x, q.z) < -5.0 and World.water(q.x, q.z) == 0.0: return Vector3(q.x, maxf(World.h(q.x, q.z) + 1.5, -5.0), q.z)
	return Vector3.INF
func _physics_process(dt: float) -> void:
	t += dt; var h: Player = Game.hero; if not h: return
	var sea := at_sea(); here = move_toward(here, 4.0 if sea else 0.0, dt * (1.0 if sea else .7)); fins = fins.filter(func(f): return is_instance_valid(f)); gift = maxf(0, gift - dt)
	if here > 1.0 and not pod[0].visible: arrive(h)
	elif here <= 0.0 and pod[0].visible: depart(h, dt); return
	if not pod[0].visible: return
	if sea: enemies(h, dt)
	else: for f in fins: if f.alive() and f.st != "leave": f.st = "leave"; f.t = 0
	call -= dt; if call < 0: call = randf_range(7, 15); var c: Lumari = pod[randi() % 3]; Snd.at("sfx_dolphin_1", c.global_position, 0, randf_range(.72, .98)); if randf() < .5: Game.fx.ring(Vector3(c.global_position.x, c.top(c.global_position) + .05, c.global_position.z), 2.0)
	for l in pod: if not l.puppet: mind(l, h, dt)
	shine()
	if not Game.flag("lumari") and here > 3.0 and pod[0].global_position.distance_to(h.global_position) < 11.0 and not Game.story.busy: Game.put("lumari"); Snd.play("sfx_learned_1", -2); Game.hud.found("The Lumari", "Shining friends from the deep. Whenever you sail or swim in the open sea, they watch over you.", "The Lumari"); Game.keep()
func arrive(h: Player) -> void:
	for l in pod: var q := sea_spot(h.global_position, Game.cam.yaw * -1.0 + PI * .5 + l.i * .5, 22.0 + l.i * 4.0); if q == Vector3.INF: here = .5; return
	for l in pod: var q := sea_spot(h.global_position, Game.cam.yaw * -1.0 + PI * .5 + l.i * .5, 22.0 + l.i * 4.0); l.global_position = q; l.vel = (h.global_position - q).normalized() * 8.0; l.fwd = l.vel.normalized(); l.visible = true; l.airy = false; l.prey = null; l.reset_physics_interpolation()
	Snd.at("sfx_dolphin_1", pod[0].global_position, 4, .8); hunt = 14.0 if h.boat else 18.0
func depart(h: Player, dt: float) -> void: # they turn back to the deep
	var all := true
	for l in pod:
		if not l.visible: continue
		var out := sea_spot(l.global_position, l.i * 2.1, 30.0); l.want = Vector3(l.global_position.x, -9, l.global_position.z) if out == Vector3.INF else out + Vector3(0, -6, 0); l.pace = 9.0; l.swim(dt)
		if l.global_position.distance_to(h.global_position) > 34.0 or l.global_position.y < -5.5: l.visible = false
		else: all = false
	if all: for l in pod: l.visible = false
	shine()
## their light, seen through the water from above
func shine() -> void:
	for i in 3: var l: Lumari = pod[i]; var p := l.global_position; Game.sea.mat.set_shader_parameter("lum%d" % i, Vector4(p.x, p.y, p.z, 1.0 if l.visible else 0.0))
	_dark()
func _dark() -> void:
	var b = null; var bd := 60.0
	for f in fins: if is_instance_valid(f) and f.alive() and f.global_position.distance_to(Game.hero.global_position) < bd: bd = f.global_position.distance_to(Game.hero.global_position); b = f
	Game.sea.mat.set_shader_parameter("lum3", Vector4(b.global_position.x, 0, b.global_position.z, 1.0 if b.global_position.y > -4.5 else 0.0) if b else Vector4.ZERO)
## each of them: beside the boat, about the swimmer, or at the throat of whatever comes for him
func mind(l: Lumari, h: Player, dt: float) -> void:
	l.next -= dt; l.cool -= dt; var p = h.global_position; var s := l.top(l.global_position)
	if l.prey != null and (not is_instance_valid(l.prey) or not l.prey.alive() or l.cool > 0): l.prey = null
	var air = l.i == 0 and h.drown < .34 and gift <= 0 and h.dep_now() > 1.75; if air: l.prey = null   # his breath comes before the hunt
	if l.prey == null and l.cool <= 0 and not air:
		var b = null; for f in fins: if f.alive() and f.hunted in [null, l] and (f.st == "lunge" or f.st == "aim" and f.t > .45 or f.st == "ring" and f.t > 12.0): b = f; if f.st in ["aim", "lunge"]: break
		if b: l.prey = b; b.hunted = l; Snd.at("sfx_dolphin_1", l.global_position, 3, 1.2)
	if l.prey:
		var f: Hushfin = l.prey; var q := f.prey(); var gd: float = Hushfin.GUARD[1 if h.boat else 0]; var sail: float = absf(h.boat.v) if h.boat else 0.0; l.quick = 9.0
		if f.st in ["aim", "lunge"]: # it puts itself between the hunter and him, and goes to meet it
			var away := f.global_position - q; var post := q + away.normalized() * minf(gd, away.length() * .8); l.want = post; l.pace = sail + clampf(l.global_position.distance_to(post) * 5.0, 9.0, 46.0)
		else: l.want = f.global_position + f.vel * .18; l.pace = 21.0 + sail
		l.mat.set_shader_parameter("glow", 2.4); if randf() < dt * 40: Game.fx.motes(l.global_position - l.fwd * 1.0, 1, Color(.35, .9, 1), .8)
		if f.st != "aim" and l.global_position.distance_to(f.global_position) < 2.5: strike(l, f, h)
		l.swim(dt); return
	l.quick = 3.0; l.mat.set_shader_parameter("glow", 1.0 + .5 * float(gift > 5.0))
	var ahead: Vector3 = Game.main.king.lead(l.i, h)
	if ahead != Vector3.INF: # they show him the way
		l.want = ahead; l.quick = 4.0; var sp: float = absf(h.boat.v) if h.boat else h.velocity.length(); if h.boat: l.want.y = l.top(l.want) - .30 + .62 * sin(t * 2.3 + l.i * 1.9)
		l.pace = maxf(5.0, sp * 1.1 + clampf(l.global_position.distance_to(l.want) * 1.2, 0, 13.0)); if h.boat and l.next < 0 and l.global_position.distance_to(l.want) < 9.0 and l.global_position.y > s - 1.6: l.next = randf_range(1.6, 3.4); if l.leap(randf_range(2.0, 3.4)): l.splash(l.global_position, s, .7)
		if randf() < dt * 14.0: Game.fx.motes(l.global_position - l.fwd * 1.0, 1, Color(.45, .95, 1), 1.0)
	elif h.boat:
		var b: Node3D = h.boat; var f := Vector3(sin(b.face), 0, cos(b.face)); var r := Vector3(f.z, 0, -f.x); var o: Array = [[3.9, 5.2], [-4.2, 3.4], [5.0, -2.2]][l.i]; var w := sin(t * .5 + l.i * 2.0)
		l.want = b.global_position + r * (o[0] + w * .9) + f * (o[1] + sin(t * .31 + l.i) * 1.6 + minf(absf(b.v) * .11, 2.4)); l.want.y = l.top(l.want) - .30 + .62 * sin(t * 2.3 + l.i * 1.9); l.pace = maxf(5.0, absf(b.v) * 1.12 + clampf(l.global_position.distance_to(l.want) * 1.3, 0, 13.0))
		if l.next < 0 and absf(b.v) > 5 and l.global_position.distance_to(l.want) < 8.0 and l.global_position.y > s - 1.6: l.next = randf_range(2.4, 5.5); if l.leap(randf_range(1.8, 3.2)): l.splash(l.global_position, s, .7); Snd.at("sfx_dolphin_1", l.global_position, -4, randf_range(.9, 1.15)) if randf() < .4 else null
	else:
		var a: float = t * (.42 - l.i * .05) * (1.0 if l.i != 1 else -1.0) + l.i * TAU / 3.0; var R: float = 3.6 + l.i * .9 + sin(t * .37 + l.i) * .8; l.want = p + Vector3(cos(a) * R, .3 - l.i * .35 + sin(t * .6 + l.i * 2.0) * .7, sin(a) * R) + Vector3(h.velocity.x, h.velocity.y * .5, h.velocity.z) * .6; l.want.y = minf(l.want.y, l.top(l.want) - .45) if h.dep_now() > 1.75 else l.top(l.want) - .32 + .55 * sin(t * 1.7 + l.i * 2.1); l.pace = 3.4 + h.velocity.length() * 1.05 + clampf(l.global_position.distance_to(l.want) - 2.0, 0, 12.0)
		if l.next < 0 and h.dep_now() < 2.2 and l.global_position.distance_to(p) > 3.2 and l.global_position.distance_to(p) < 9.0 and l.global_position.y > s - 1.8: l.next = randf_range(3.5, 8); l.vel = Vector3(l.fwd.x, 0, l.fwd.z).normalized() * 5.5; if l.leap(randf_range(1.4, 2.3)): l.splash(l.global_position, s, .6)
		# he is short of breath down there: the nearest one brings him some
		if air: l.want = p + Vector3(0, .8, 0); l.pace = 14.0; l.quick = 6.0; if l.global_position.distance_to(p) < 2.2: gift = 9.0; h.drown = 1.0; h.wind = h.windmax; h.tired = false; Game.fx.bubbles(p + Vector3(0, 1.0, 0), 20); Game.fx.motes(p + Vector3(0, 1, 0), 12, Color(.4, .95, 1), 1.0); Snd.at("sfx_dolphin_1", p, 2, .9); Game.hint("breath", "The Lumari share their breath with you.", 4)
	l.swim(dt)
## one of the Lumari rams it with all its weight, in a burst of light, and it is thrown far off
func strike(l: Lumari, f: Hushfin, h: Player) -> void:
	var s := l.top(f.global_position); var c := l.global_position.lerp(f.global_position, .6); var q := f.prey(); var sail = Vector3(sin(h.boat.face), 0, cos(h.boat.face)) * h.boat.v if h.boat else Vector3.ZERO; f.hurt(2.0, q, true); f.hunted = null; var o := f.global_position - q; o.y = 0; f.vel = o.normalized() * 17.0 + sail * .6 + Vector3(0, 2.0, 0)
	Game.fx.hit(c, Color(.35, .95, 1), 2.4); Game.fx.bubbles(c, 22); Game.fx.motes(c, 14, Color(.45, .95, 1), 2.2); Game.fx.put(8, c, Vector3.ZERO, 1.0, 5.5, .28, Color(.55, .95, 1, .8), 0, 0, 2.2)
	if c.y > s - 3.0: Game.fx.splash(Vector3(c.x, s, c.z), 2.8); Game.fx.ring(Vector3(c.x, s + .05, c.z), 5.0)
	Snd.at("sfx_water_zap", c, 2); Snd.at("sfx_hit_2", c, 3, .7); Snd.at("sfx_dolphin_1", c, 4, 1.25); Game.shake(.2); Game.rumble(.35, .15); l.prey = null; l.cool = 1.1 + l.i * .3; l.vel = o.normalized() * 6.0 + sail; if not l.airy: l.leap(3.0)
	warded += 1; if warded == 1: Game.hint("ward", "The Lumari stand guard. Nothing in the sea may touch you.", 6)
var warded := 0
## it has come as near as it may: whoever guards him is there, from beside him or up out of the deep
func ward(f: Hushfin) -> void:
	var h: Player = Game.hero; var l: Lumari = f.hunted if f.hunted is Lumari else null; if l == null: for x in pod: if x.visible and (l == null or x.global_position.distance_to(f.global_position) < l.global_position.distance_to(f.global_position)): l = x
	if l == null: f.st = "leave"; f.t = 0.0; return
	var p := f.global_position + (f.prey() - f.global_position).normalized() * 1.6; if l.global_position.distance_to(p) > 4.0: l.global_position = p + Vector3(0, -2.2, 0); l.vel = Vector3(0, 9, 0); l.airy = false; l.reset_physics_interpolation()
	strike(l, f, h)
## the Silence has its own out here. They come seldom, and only far from the shore
func enemies(h: Player, dt: float) -> void:
	var p = h.global_position; hunt -= dt
	if hunt > 0 or Game.story.busy or h.lock or fins.any(func(f): return f.alive()): return
	if World.h(p.x, p.z) > -9.0 or Game.flag("done") and randf() < .5: hunt = 6.0; return
	hunt = randf_range(40, 70); var n := 2 + int(Game.flag("moralith")) + int(randf() < .35); for i in n: spawn(p, i, n)
	Snd.play("husk_alert", -4, .6); Game.hint("hushfin", "Hushfins! Sail on without fear. The Lumari are with you.", 5)
func spawn(p: Vector3, i: int, n: int) -> void:
	var a := randf() * TAU + i * TAU / n; var q := sea_spot(p, a, 38.0); if q == Vector3.INF: return
	var f := Hushfin.new(); f.ang = atan2(q.z - p.z, q.x - p.x); add_child(f); f.global_position = q; f.home = q; f.reset_physics_interpolation(); fins.append(f)

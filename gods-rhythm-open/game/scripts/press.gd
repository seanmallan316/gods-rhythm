class_name Press extends SubViewport
## A small picture of the ground round the hero, drawn on by everyone who walks there: red and green say which way the stalks were pushed, blue how far down.
## It wears off within a few seconds, so the meadow rises again behind them. The plants read it (pressed() in common.gdshaderinc). The picture repeats every 48 m and is wiped where it leaves his neighbourhood.
const W := 48.0; const PX := 256.0; const K := PX / W; const NONE := Color(.502, .502, 0, 1)
class Sheet extends Node2D:
	var todo := []; var tex: Texture2D
	func _draw() -> void:
		for e in todo:
			if tex: draw_texture_rect(tex, e[0], false, e[1])
			else: draw_rect(e[0], e[1])
var wipe := Sheet.new(); var pen := Sheet.new(); var fresh := 3; var was := {}; var last := Vector3.INF; var wear := 0.0; var blows := []; var n := 0
func _ready() -> void:
	size = Vector2i(int(PX), int(PX)); render_target_clear_mode = SubViewport.CLEAR_MODE_NEVER; render_target_update_mode = SubViewport.UPDATE_ALWAYS; disable_3d = true; gui_disable_input = true; msaa_2d = Viewport.MSAA_DISABLED
	var i := Image.create(2, 2, false, Image.FORMAT_RGBA8); i.fill(Color.WHITE); pen.tex = ImageTexture.create_from_image(i); var m := ShaderMaterial.new(); m.shader = load("res://shaders/press.gdshader"); pen.material = m; add_child(wipe); add_child(pen); process_priority = 50
	RenderingServer.global_shader_parameter_set("press_t", get_texture())
## a push from above or from a blast: r metres wide, gone again as fast as the rest
func blow(p: Vector3, r: float, v := 1.0) -> void: blows.append([p, r, v, .22])
func box(L: Array, c: Vector2, half: Vector2, col: Color) -> void: # on a picture that repeats, what crosses the rim comes in again on the other side
	var a := (c - half) * K; var s := half * 2.0 * K; a = Vector2(fposmod(a.x, PX), fposmod(a.y, PX))
	for x in [0.0, -PX]: for y in [0.0, -PX]: var q := a + Vector2(x, y); if q.x + s.x > 0 and q.y + s.y > 0 and q.x < PX and q.y < PX: L.append([Rect2(q, s), col])
func stamp(p: Vector3, r: float, dir: Vector2, deep: float, a: float) -> void: dir = dir.limit_length(1.0) * .5 + Vector2(.5, .5); box(pen.todo, Vector2(p.x, p.z), Vector2(r, r), Color(dir.x, dir.y, deep, clampf(a, 0, 1))); n += 1
## one who walks: low over the ground he presses, high above it he does not
func walker(o: Node3D, r: float, h: Vector3, dt: float, deep := 1.0) -> void:
	var p := o.global_position; if absf(p.x - h.x) > 20 or absf(p.z - h.z) > 20 or absf(p.y - h.y) > 9: return
	var up := p.y - World.h(p.x, p.z); if up > 1.0 or up < -1.5: was.erase(o.get_instance_id()); return
	var id := o.get_instance_id(); var q: Vector3 = was.get(id, p); was[id] = p; var v := Vector2(p.x - q.x, p.z - q.z) / maxf(dt, .001); var s := clampf(v.length() / 5.0, 0, 1); stamp(p, r * (1.0 + .35 * s), v / 6.0, deep * (1.0 - clampf(up, 0, 1) * .7), 1.0 - exp(-dt * (30.0 + 60.0 * s)))
func _process(dt: float) -> void:
	wipe.todo.clear(); pen.todo.clear(); n = 0; var hr: Player = Game.hero; if not hr or Game.inside: return
	var h = hr.global_position; if h.distance_to(last) > 6.0: fresh = 2; was.clear()
	last = h; if fresh > 0: fresh -= 1; wipe.todo.append([Rect2(0, 0, PX, PX), NONE])
	wear += dt; if wear > .066: wipe.todo.append([Rect2(0, 0, PX, PX), Color(NONE, 1.0 - exp(-wear / 1.7))]); wear = 0.0
	var c := Vector2(h.x, h.z); for s in [-1.0, 1.0]: box(wipe.todo, c + Vector2(s * 22.5, 0), Vector2(1.4, 23.9), NONE); box(wipe.todo, c + Vector2(0, s * 22.5), Vector2(23.9, 1.4), NONE)
	if hr.visible and not hr.mount and not hr.boat: walker(hr, 1.7 if hr.st == "roll" else 1.3, h, dt)
	if hr.mount: walker(hr.mount, 1.7, h, dt); var hi: float = hr.mount.global_position.y - World.h(h.x, h.z); if hi > 1.0 and hi < 9.0: stamp(hr.mount.global_position, 5.0, Vector2.ZERO, .75 * (1.0 - hi / 9.0), dt * 5.0)   # wings press the meadow flat from above
	for b in Game.main.life.mounts: if is_instance_valid(b) and b != hr.mount and b.visible: walker(b, 1.5, h, dt)
	for f in Game.foes: if is_instance_valid(f) and f.visible: walker(f, .5 + f.rad * .9, h, dt)
	for w in Game.wild: if is_instance_valid(w) and w.visible: walker(w, .35 + w.rad * 1.15, h, dt)
	for k in Game.folk: var f = Game.folk[k]; if is_instance_valid(f) and f.visible and not f.hid: walker(f, .75, h, dt)
	for t in Game.things: if is_instance_valid(t) and t.visible and not t.sleeping: walker(t, .55, h, dt, .8)
	for b in blows: b[3] -= dt; stamp(b[0], b[1], Vector2.ZERO, b[2], dt * 14.0)
	blows = blows.filter(func(b): return b[3] > 0)
	var T: Dictionary = Game.main.wrath.tw if Game.main.wrath else {}
	if T and T.k > .1: for i in 9: var a = i * TAU / 9.0 + T.s; var o: Vector3 = T.p + Vector3(cos(a), 0, sin(a)) * 9.0; stamp(o, 8.0, Vector2(-sin(a), cos(a)), T.k, dt * 9.0)
	if was.size() > 90: was.clear()
	wipe.queue_redraw(); pen.queue_redraw()

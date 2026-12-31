extends Node3D
## Behind every door there is a room. One stands at a time, high above the land it belongs to.
var info: Dictionary; var at: Dictionary; var node: Node3D; var here := {}; var busy := false; var lamps: Array[OmniLight3D] = []; var fires := []; var t := 0.0; var size := Vector3(8, 4, 5); var cover: Array[MeshInstance3D] = []; var floor_y := 0.0; var props := []
func _ready() -> void: info = JSON.parse_string(FileAccess.get_file_as_string("res://things/rooms.json")); info.merge(JSON.parse_string(FileAccess.get_file_as_string("res://things/rift.json")))
func V(a: Array) -> Vector3: return Vector3(a[0], a[1], a[2])
## d: which room, what its treasures are called, where the door stands outside and which way it looks
func go_in(d: Dictionary) -> void:
	if busy or Game.hero.lock: return
	busy = true; Game.hero.lock = true; Snd.play("sfx_door_wood" if d.id not in ["barrow", "vault", "shrine", "armoury", "rift0", "rift1", "rift2"] else "sfx_door_stone", 0); Game.hud.fade(1); await get_tree().create_timer(.7, false).timeout
	enter(d); Game.hero.lock = false; Game.hud.fade(0); busy = false
func enter(d: Dictionary, abed := false) -> void:
	clear(); var q: Dictionary = info[d.id]; at = d; here = q; size = V(q.size)
	if Kit.M.get("in_" + d.id) == null: Kit.rooms()
	node = Node3D.new(); add_child(node); var from: Vector3 = d.p if d.p != Vector3.INF else World.places.home
	node.position = Vector3(from.x, 1500, from.z); floor_y = 1500.0; Game.main.room = node
	node.add_child(Kit.node("in_" + d.id)); var b := StaticBody3D.new(); b.collision_layer = 8; b.collision_mask = 0; var c := CollisionShape3D.new(); c.shape = Kit.tri("in_" + d.id); b.add_child(c); node.add_child(b)
	# nothing gets out, not even at a corner
	for w in [[Vector3(size.x * .5 + .5, 3, 0), Vector3(1, 9, 9)], [Vector3(-size.x * .5 - .5, 3, 0), Vector3(1, 9, 9)], [Vector3(0, 3, size.z * .5 + .72), Vector3(20, 9, 1)], [Vector3(0, 3, -size.z * .5 - .72), Vector3(20, 9, 1)], [Vector3(0, -.7, 0), Vector3(20, 1, 9)]]: var k := CollisionShape3D.new(); var x := BoxShape3D.new(); x.size = w[1]; k.shape = x; k.position = w[0]; b.add_child(k)
	# and nothing gets out above: a lid over the whole room, wider than its walls
	var lid := CollisionShape3D.new(); var lb := BoxShape3D.new(); lb.size = Vector3(size.x + 4, 3, size.z + 4); lid.shape = lb; lid.position = Vector3(0, size.y + 1.5, 0); b.add_child(lid)
	for l in q.lights: var o := OmniLight3D.new(); o.position = V(l); o.light_color = Color(l[3], l[4], l[5]) / maxf(l[3], maxf(l[4], l[5])); o.light_color = o.light_color.lerp(Color(1, .93, .80), .35); o.light_energy = maxf(l[3], maxf(l[4], l[5])) * 1.05; o.set_meta("e", o.light_energy); o.omni_range = maxf(l[6], 3.2); o.omni_attenuation = 1.1; node.add_child(o); lamps.append(o)
	if q.has("scroll"): for o in lamps: o.light_energy *= 1.7; o.set_meta("e", o.light_energy); o.omni_range *= 1.25
	if q.has("scroll"): Game.main.wrath.dress(node, d, q)
	if d.id in ["barrow", "vault", "shrine", "armoury", "hollow"]:
		for o in lamps: o.light_energy *= 1.5; o.set_meta("e", o.light_energy); o.omni_range *= 1.25
		if d.id != "hollow": beams()
		else: # the light in the knot-holes, and of the mushrooms
			for z in [[-.34, .42], [-.16, .62], [.02, .40], [.20, .60], [.36, .44]]: var l := OmniLight3D.new(); l.position = Vector3(size.x * z[0], size.y * z[1], size.z * .5 - .6); l.light_color = Color(1, .66, .28); l.light_energy = 2.4; l.omni_range = 5.6; l.omni_attenuation = .9; node.add_child(l)
	for f in q.flames: fires.append([node.position + V(f), f[3]])
	var out := Vector3(q.out[0], 0, q.out[1]); var door := node.position + V(q.door); Game.main.life.quest["door"] = {"p": door - out * .5, "r": 1.25, "label": "Go outside", "f": leave, "up": 2.1}
	var u := MeshInstance3D.new(); var ub := BoxMesh.new(); ub.size = Vector3(size.x + 3, .2, size.z + 3); u.mesh = ub; u.position.y = -.62; var um := StandardMaterial3D.new(); um.albedo_color = Color.BLACK; um.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED; u.material_override = um; node.add_child(u)
	var u2 := MeshInstance3D.new(); u2.mesh = ub; u2.position.y = size.y + .42; u2.material_override = um; node.add_child(u2); entry = door - out * .85 + Vector3(0, .12, 0)
	var i := 0
	for z in q.chests:
		var p := node.position + V(z); var k: String = "in_%s_%d" % [d.key, i]; i += 1; var m := Kit.node("chest", p, 0.0, .8); var l := Kit.node("chestlid", Vector3(0, .48, -.35)); m.add_child(l); add_child(m); props.append(m)
		if Game.flag(k): l.rotation.x = -1.9
		else: Game.main.life.quest[k] = {"p": p, "r": 1.5, "label": "Open", "f": treasure.bind(k, m, l, z[3] if k != "in_shrine_1" else {"seeing": 1}), "up": 1.0}
	if not Game.flag("rm_" + d.key):
		for z in q.pots: thing("pot", node.position + V(z))
		for z in q.crates: thing("crate", node.position + V(z))
	if d.key == "h1": Game.main.life.quest["in_buy"] = {"p": node.position + Vector3(.1, 0, -1.25), "r": 1.5, "label": "Honey cake (15 jewels)", "f": buy.bind("cake"), "up": 1.5}
	if d.key == "h2": Game.main.life.quest["in_buy"] = {"p": node.position + Vector3(3.6, 0, -1.4), "r": 1.6, "label": "Sharpen (%d jewels)" % (40 + 30 * Game.num("honed")), "f": buy.bind("hone"), "up": 1.5}
	Game.inside = true; var h: Player = Game.hero; h.velocity = Vector3.ZERO; h.visible = true
	if d.id == "asa": for n in ["in_blanket0", "in_blanket"]: var m := Kit.node(n); node.add_child(m); cover.append(m); m.visible = (n == "in_blanket0") == abed
	if abed: h.global_position = node.position + V(q.bed) + Vector3(-.12, .05, 0); h.face = PI / 2
	else: h.global_position = door - out * .85 + Vector3(0, .12, 0); h.face = atan2(-out.x, -out.z)
	h.go("air"); h.safe = h.global_position; h.reset_physics_interpolation(); Game.cam.yaw = h.face + PI if not abed else .6; Game.cam.pitch = .22; Game.cam.at = h.global_position + Vector3(0, 1.2, 0); Game.cam.d2 = 3.0
	if not d.get("seen", false) and d.id != "asa" and Game.hud: Game.hud.sign_(q.n if not d.has("n") else d.n)
## the light of the coloured windows, falling into the room
func beams() -> void:
	for i in 3:
		var x = size.x * [-.3, 0.0, .3][i]; var y := size.y * .52; var z := size.z * .5 + .10; var m := MeshInstance3D.new(); var im := ImmediateMesh.new(); var mt := Kit.sm("beam"); im.surface_begin(Mesh.PRIMITIVE_TRIANGLES, mt)
		var to := Vector3(1.5, -y + .02, -size.z * .62)
		for k in 5: # slices side by side, so that the beam has a body
			var o := (k - 2) * .17; var a := Vector3(x + o, y - .85, z); var b := Vector3(x + o, y + .95, z); var c := b + to * 1.0 + Vector3(o * 1.2, 0, -.7); var e := a + to * .55 + Vector3(o * .8, 0, .2); e.y = .03; c.y = .03
			for v in [[a, 0, 0], [b, 1, 0], [c, 1, 1], [a, 0, 0], [c, 1, 1], [e, 0, 1]]: im.surface_set_uv(Vector2(v[1], v[2])); im.surface_set_color(Color(k / 4.0, i / 3.0, 0)); im.surface_add_vertex(v[0])
		im.surface_end(); m.mesh = im; m.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF; node.add_child(m)
		var l := OmniLight3D.new(); l.position = Vector3(x, 0, z) + Vector3(to.x, .7, to.z) * .8; l.light_color = [Color(1, .62, .42), Color(.55, .72, 1), Color(1, .84, .5)][i]; l.light_energy = .9; l.omni_range = 3.6; node.add_child(l)
func buy(k: String) -> void:
	var c := 15 if k == "cake" else 40 + 30 * Game.num("honed")
	if k == "hone" and (not Game.flag("staff") or Game.num("honed") >= 3): Game.hud.toast("Nothing left here to sharpen."); return
	if Game.gems < c: Game.hud.toast("You need %d jewels. You have %d." % [c, Game.gems]); Snd.play("sfx_bonk", -8); return
	Game.gems -= c; Snd.play("sfx_jewel_1", 0); Snd.play("sfx_treasure", -6)
	if k == "cake": Game.put("cakes", Game.num("cakes") + 1); Game.hero.hpmax += 1 if Game.num("cakes") in [1, 3, 6] else 0; Game.hero.hp = Game.hero.hpmax; Game.hud.pulse("life"); Game.hud.toast("Marigold's honey cake. Life full!" if Game.num("cakes") not in [1, 3, 6] else "Baked with love: your life grows a little.")
	else: Game.put("honed", Game.num("honed") + 1); Game.put("hone", Game.num("hone") + 1); Game.hud.found("Sharpened on Teodor's wheel", "Every blow you strike is stronger.", "staff"); Game.main.life.quest["in_buy"].label = "Sharpen (%d jewels)" % (40 + 30 * Game.num("honed"))
	Game.keep()
var entry := Vector3.ZERO
## is he at a ladder
func ladder(p: Vector3) -> bool:
	if not node or not here.has("ladders"): return false
	var q := p - node.position
	for l in here.ladders: if absf(q.x - l[0]) < .75 and absf(q.z - 1.14) < 1.25 and q.y < l[1] + .7: return true
	return false
## should he ever leave the room without the door, he is set down inside it again
func mind() -> void:
	if not Game.inside or busy or not node: return
	var q := Game.hero.global_position - node.position
	if absf(q.x) > size.x * .5 + .5 or absf(q.z) > size.z * .5 + 1.0 or q.y < -1.0 or q.y > size.y: Game.hero.velocity = Vector3.ZERO; Game.hero.global_position = entry; Game.hero.go("air"); Game.hero.reset_physics_interpolation(); lost += 1
var lost := 0
func thing(k: String, p: Vector3) -> void: var o := Thing.make(k, p); add_child(o); props.append(o)
func up() -> void: for i in cover.size(): cover[i].visible = i == 1
func treasure(k: String, m: Node3D, l: Node3D, gift: Dictionary) -> void:
	Game.put(k); Game.main.life.quest.erase(k); create_tween().tween_property(l, "rotation:x", -1.9, .5).set_trans(Tween.TRANS_BACK); Snd.play("sfx_chest_1", 0); var p := m.global_position + Vector3(0, .7, 0); Game.fx.sparks(p, 12, Color(1, .85, .4)); var L = Game.main.life
	for g in gift:
		var what: String = g; var n := int(gift[g]) if gift[g] is float else 1; if what == "arm" and Game.flag("arm_" + str(gift[g])): what = "gems"; n = 30
		match what:
			"gems": for i in mini(n, 40): get_tree().create_timer(.15 + i * .05, false).timeout.connect(func(): if Game.inside: L.pick("gem", p))
			"heart": L.reward("vessel")
			"seeing": Game.story.song("seeing")
			"hone": Game.put("hone", Game.num("hone") + 1); Snd.play("sfx_treasure", 0); Game.hud.found("A whetstone of song", "Every blow you strike is stronger.", "staff")
			"arm": L.reward(str(gift[g]))
	Game.keep()
func leave() -> void:
	if busy: return
	busy = true; Snd.play("sfx_door_wood", 0); Game.hero.lock = true; Game.hud.fade(1); await get_tree().create_timer(.7, false).timeout
	var d := at; Game.put("rm_" + d.key) if d.key != "home" else null; clear(); Game.inside = false; Game.hero.lock = false
	var p: Vector3 = d.p; var f: float = d.face
	if p == Vector3.INF: var q: Dictionary = Game.main.places.doors[0]; p = q.p; f = q.face
	Game.put_hero(World.on(p.x + sin(f) * .7, p.z + cos(f) * .7, .25)); Game.hero.face = f; Game.cam.yaw = f + PI; Game.cam.pitch = .17; Game.cam.zoom = 1; Game.hud.fade(0); Game.keep(); busy = false
func clear() -> void:
	if node: node.queue_free(); node = null
	for o in props: if is_instance_valid(o): Game.things.erase(o); o.queue_free()
	for k: String in Game.main.life.quest.keys(): if k == "door" or k.begins_with("in_"): Game.main.life.quest.erase(k)
	props.clear(); lamps.clear(); fires.clear(); cover.clear(); Game.main.room = null
func _process(dt: float) -> void:
	if not node: return
	if not Game.inside: clear(); return
	mind()
	t += dt; for i in lamps.size(): lamps[i].light_energy = float(lamps[i].get_meta("e")) * (.93 + .07 * sin(t * 9.0 + i * 2.0) * sin(t * 5.3 + i))
	for f in fires: if randf() < dt * 16 * f[1]: Game.fx.put(12, f[0] + Vector3(randf_range(-.14, .14) * f[1], .05, randf_range(-.05, .05)), Vector3(0, .9, 0), .42 * f[1], .08, .55, Color(1, .52, .16, .9), -.6)
	if randf() < dt * 5: Game.fx.put(12, node.position + Vector3(randf_range(-.5, .5) * size.x, randf_range(.5, 2.6), randf_range(-.45, .45) * size.z), Vector3(randf_range(-.06, .06), .05, 0), .045, .03, 4.0, Color(1, .9, .66, .8), 0)

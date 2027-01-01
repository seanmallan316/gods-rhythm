extends Node3D
# test only: --clipview=who:clip+clip...  a row of ten moments of each clip, seen from its right front
func relics(k: String) -> Node3D:
	if k == "chest": return Kit.chest()
	if k == "open": var c := Kit.chest(); c.get_child(0).rotation.x = -1.85; c.get_node("gold").visible = true; return c
	return Kit.relic({"case": "hxcase"}.get(k, k), {"case": "helix"}.get(k, k), true)
func model() -> void: # --modelview=res://path : one model from four sides, with its size
	Kit.start(); var e := WorldEnvironment.new(); e.environment = Environment.new(); e.environment.background_mode = Environment.BG_COLOR; e.environment.background_color = Color(.35, .42, .5); e.environment.ambient_light_source = Environment.AMBIENT_SOURCE_COLOR; e.environment.ambient_light_color = Color.WHITE; e.environment.ambient_light_energy = .7; add_child(e); var s := DirectionalLight3D.new(); s.rotation = Vector3(-.8, .6, 0); add_child(s)
	var f := str(Shot.o.modelview); var m: Node3D = relics(f.substr(6)) if f.begins_with("relic:") else Kit.node(f) if Kit.M.has(f) else (load(f) as PackedScene).instantiate(); add_child(m); var b := AABB(); var first := true
	for q in m.find_children("*", "MeshInstance3D", true, false) + ([m] if m is MeshInstance3D else []):
		var a: AABB = q.global_transform * q.get_aabb(); b = a if first else b.merge(a); first = false; print(q.name, " ", a, " surf ", q.mesh.get_surface_count(), " vis ", q.visible, " mat ", q.mesh.surface_get_material(0))
	print("BOX ", b); var c := Camera3D.new(); c.projection = Camera3D.PROJECTION_ORTHOGONAL; c.size = b.size.length() * .8; c.far = 9999; add_child(c); var i := 0
	for v in [Vector3(0, .15, 1), Vector3(1, .15, 0), Vector3(0, 1, .01), Vector3(.7, .5, .7)]:
		c.look_at_from_position(b.get_center() + v.normalized() * b.size.length() * 2, b.get_center()); for k in 3: await get_tree().process_frame
		await Shot.snap(str(Shot.o.dir) + "/m%d.png" % i); i += 1
	get_tree().quit()
## test only: --clipview=cast : the people of the wilds in a row, whole and close
func cast() -> void:
	var W = load("res://scripts/wilds.gd"); var L: Array = W.Q.keys(); var i := 0
	for k in L: var D: Dictionary = W.Q[k]; var b := Body.make(D.m, D.h); add_child(b); b.position = Vector3(i * 1.5, 0, 0); b.play("idle"); i += 1
	var c := Camera3D.new(); c.projection = Camera3D.PROJECTION_ORTHOGONAL; add_child(c); c.size = 15.5; c.keep_aspect = Camera3D.KEEP_WIDTH; c.position = Vector3(6.75, 1.0, 20); for z in 12: await get_tree().process_frame
	await Shot.snap(str(Shot.o.dir) + "/cast.png"); get_tree().quit()
## test only: --clipview=faces:asa+pip : each face shut, half open, wide open and smiling, round, spread, sad with heavy lids, angry
func faces(C: PackedStringArray) -> void:
	var P := [[0.0, 0.0, "", 0.0], [.45, .1, "tender", 0.0], [1.0, 0.0, "joy", 0.0], [.55, -1.0, "wonder", 0.0], [.3, 1.0, "tease", 1.0], [.5, -.3, "cry", 0.0], [.8, .5, "anger", 0.0]]; var c := Camera3D.new(); c.projection = Camera3D.PROJECTION_ORTHOGONAL; add_child(c); c.size = .40 * C.size(); c.position = Vector3(.40 * (P.size() - 1) * .5, 20.2 - .2 * C.size(), 9)
	var B := []; for j in C.size(): for i in P.size(): var b := Body.make(C[j], 1.7); add_child(b); b.fixed = P[i]; b.play("idle", 0); b.ap.seek(.2, true); b.ap.pause(); B.append([b, i, j])
	for k in 3: await get_tree().process_frame
	for r in B:
		var b: Body = r[0]; var f: Array = b.fd.f; var g: Transform3D = b.sk.global_transform * b.sk.get_bone_global_pose(b.head) * b.F0; var z := g.basis.z.normalized(); var ec: Vector3 = g * Vector3((b.fd.eyes[0] + b.fd.eyes[2]) * .5, (b.fd.eyes[1] + b.fd.eyes[3]) * .22, 0); b.rotation.y = -atan2(z.x, z.z) + .25; var s = .092 / (g.basis.x.length() * (b.fd.eyes[2] - b.fd.eyes[0])); b.scale = Vector3.ONE * s; g = b.sk.global_transform * b.sk.get_bone_global_pose(b.head) * b.F0; ec = g * Vector3((b.fd.eyes[0] + b.fd.eyes[2]) * .5, (b.fd.eyes[1] + b.fd.eyes[3]) * .22, 0); b.position += Vector3(.40 * r[1], 20.0 - .40 * r[2], r[2] * 1.5) - ec
	for k in 5: await get_tree().process_frame
	await Shot.snap(str(Shot.o.dir) + "/faces.png"); get_tree().quit()
## test only: --clipview=mouths:asa:.25 : one face, every shape of speech
const SHAPES := [["rest", [0, 0, 0, 0, 0, 0, 0, 0], "", 0.0], ["M B P", [.06, .05, 0, 1, 0, 0, 0, 0], "", 0.0], ["F V", [.13, .15, 0, 0, 1, .48, 0, 0], "", 0.0], ["TH", [.2, .2, 0, 0, 0, .22, .34, 1], "", 0.0], ["L", [.3, .18, 0, 0, 0, .15, .3, .8], "", 0.0], ["S", [.07, .42, 0, 0, 0, .34, .58, .15], "", 0.0], ["SH CH", [.09, 0, .58, 0, 0, .52, .62, .1], "", 0.0], ["EE", [.15, .9, 0, 0, 0, .35, .5, .35], "", 0.0], ["EH", [.47, .46, 0, 0, 0, .26, .38, .1], "", 0.0], ["A cat", [.7, .46, 0, 0, 0, .32, .38, 0], "", 0.0], ["AH", [.88, .06, 0, 0, 0, .18, .22, 0], "", 0.0], ["AH loud", [1.0, .06, 0, 0, 0, .18, .22, 0], "joy", 0.0], ["AW", [.6, 0, .5, 0, 0, .12, .22, 0], "", 0.0], ["OH", [.46, 0, .72, 0, 0, .1, .18, 0], "", 0.0], ["OO", [.2, 0, 1, 0, 0, .1, .16, 0], "", 0.0], ["R", [.2, 0, .55, 0, 0, .24, .28, .2], "", 1.0], ["glad", [0, 0, 0, 0, 0, 0, 0, 0], "joy", 0.0], ["sad", [.25, 0, .1, 0, 0, .1, .2, 0], "cry", 0.0]]
func mouths(C: PackedStringArray, yw: float) -> void:
	get_viewport().msaa_3d = Viewport.MSAA_4X; var c := Camera3D.new(); c.projection = Camera3D.PROJECTION_ORTHOGONAL; add_child(c); c.size = .30 * 3; c.position = Vector3(.2667 * 2.5, 20.0 - .30, 9); var B := []
	for i in SHAPES.size(): var b := Body.make(C[0], 1.7); add_child(b); var v: Array = SHAPES[i][1]; b.fixed = [Vector4(v[0], v[1], v[2], v[3]), Vector4(v[4], v[5], v[6], v[7]), SHAPES[i][2], SHAPES[i][3]]; b.play("idle", 0); b.ap.seek(.2, true); b.ap.pause(); B.append(b)
	for k in 3: await get_tree().process_frame
	for i in B.size():
		var b: Body = B[i]; var g: Transform3D = b.sk.global_transform * b.sk.get_bone_global_pose(b.head) * b.F0; var z := g.basis.z.normalized(); b.rotation.y = -atan2(z.x, z.z) + yw; var s := .030 / g.basis.x.length(); var de: float = b.fd.eyes[2] - b.fd.eyes[0]; s = minf(s, .088 / (g.basis.x.length() * de)) if de > 2.9 else s; b.scale = Vector3.ONE * s; g = b.sk.global_transform * b.sk.get_bone_global_pose(b.head) * b.F0; b.position += Vector3(.2667 * (i % 6), 20.0 - .30 * (i / 6) - .035, (i / 6) * 1.5) - g * Vector3(0, .25, 0)
		var l := Label3D.new(); l.text = SHAPES[i][0]; l.pixel_size = .0005; l.font_size = 48; l.position = Vector3(.2667 * (i % 6), 20.0 - .30 * (i / 6) - .135, 8); add_child(l)
	for k in 5: await get_tree().process_frame
	await Shot.snap(str(Shot.o.dir) + "/faces.png"); get_tree().quit()
## heads  every round picture of the game, drawn from the very head that stands in the world (tools/medals.py live puts them on the sheet)
func heads() -> void:
	var t: Texture2D = load("res://ui/medals.png"); var ma: Dictionary = JSON.parse_string(FileAccess.get_file_as_string("res://ui/medals.json")); var c := Camera3D.new(); add_child(c); c.position = Vector3(0, 30, 0); c.make_current(); var v := SubViewport.new(); v.size = Vector2i(256, 256); v.transparent_bg = true; v.render_target_update_mode = SubViewport.UPDATE_ALWAYS; add_child(v); var p := Portrait.new(t); v.add_child(p); var L := []
	for n in ma: if Portrait.MODEL.has(n) or Portrait.PET.has(n): L.append(n)
	if Shot.o.has("only"): L = L.filter(func(z): return Portrait.PET.has(z))
	for n in L:
		for k in 7: p.show_(n, ma[n], Vector2(128, 128), 1.0, 0, false); await get_tree().process_frame
		await RenderingServer.frame_post_draw; v.get_texture().get_image().save_png(str(Shot.o.dir) + "/f_%s.png" % n.replace(" ", "_")); p.vp.get_texture().get_image().save_png(str(Shot.o.dir) + "/r_%s.png" % n.replace(" ", "_"))
	get_tree().quit()
func portraits() -> void:
	var t: Texture2D = load("res://ui/medals.png"); var ma: Dictionary = JSON.parse_string(FileAccess.get_file_as_string("res://ui/medals.json")); var cl := CanvasLayer.new(); add_child(cl); var c := Camera3D.new(); add_child(c); c.position = Vector3(0, 30, 0); c.make_current(); var P := []
	for n in Portrait.MARKS: var p := Portrait.new(t); cl.add_child(p); P.append([p, n])
	for f in 8:
		for i in P.size():
			var p: Portrait = P[i][0]; p.show_(P[i][1], ma[P[i][1]], Vector2(80 + (i % 9) * 140, 80 + (i / 9) * 142), .62, 0, false); if p.mine: var v: Array = SHAPES[[0, 10, 7, 14, 5][(i + i / 9) % 5]][1]; p.mine.fixed = [Vector4(v[0], v[1], v[2], v[3]), Vector4(v[4], v[5], v[6], v[7]), "", 0.0]
		await get_tree().process_frame
	await Shot.snap(str(Shot.o.dir) + "/faces.png"); get_tree().quit()
## talk:who:line,line,...  one head says real lines, close up; --write-movie films it with the sound, so that lips and voice can be measured against each other (tools/lipcheck.py)
func talk(C: PackedStringArray, ids: PackedStringArray) -> void:
	var c := Camera3D.new(); add_child(c); c.fov = 20.0; c.make_current(); var b := Body.make(C[0], 1.7); add_child(b); b.solo = true; b.play("idle", 0.0); var d := DirectionalLight3D.new(); add_child(d); d.rotation = Vector3(-.6, .5, 0)
	for k in 4: await get_tree().process_frame
	var g: Transform3D = b.sk.global_transform * b.sk.get_bone_global_pose(b.head) * b.F0; var u := g.basis.x.length(); var z := g.basis.z; b.rotation.y = .12 - atan2(z.x, z.z); b.position.y = 30.0; g = b.sk.global_transform * b.sk.get_bone_global_pose(b.head) * b.F0; c.position = g * Vector3(0, .7, 0) + Vector3(0, 0, u * 22.0); var n0 := Engine.get_process_frames(); var L := []
	for id in ids:
		for k in 12: await get_tree().process_frame
		var len_: float = Snd.say(id); var f0 := Engine.get_process_frames() - n0
		while Snd.voice.playing: L.append("%d %s %.4f %.3f %.3f" % [Engine.get_process_frames() - n0, id, Snd.at_s(), b.A4.x, b.A4.w]); await get_tree().process_frame
		print("SAID ", id, " ", len_, " ", f0)
	print("TALK0 ", n0); var fa := FileAccess.open(str(Shot.o.dir) + "/talk.txt", FileAccess.WRITE); fa.store_string("\n".join(L)); fa.close(); get_tree().quit()
func yaw_(q: PackedStringArray) -> float: return float(q[1]) if q.size() > 1 else .6
## beast:who:yaw  its head in every shape its mouth can make
func beast(who: String, yw: float) -> void:
	get_viewport().msaa_3d = Viewport.MSAA_4X; var P := [[0, 0, 0], [.35, 0, 0], [.7, 0, 0], [1, 0, 0], [.7, 1, 0], [1, 0, 1]]; var c := Camera3D.new(); c.projection = Camera3D.PROJECTION_ORTHOGONAL; add_child(c); c.size = 1.6; c.position = Vector3(1.42, 20, 9)
	for i in P.size():
		var b := Beast.make(who, 1.5 if who == "neve" else 2.1); add_child(b); b.fixed = P[i]; b.look = Vector2.ZERO; b.pose(.016); var n := Vector3(0, b.J.nose[1], b.J.head[2]) * b.size; b.rotation.y = yw; b.position = Vector3((i % 3) * 1.42, 20.4 - (i / 3) * .8, 0) - b.global_basis * n
	for k in 5: await get_tree().process_frame
	await Shot.snap(str(Shot.o.dir) + "/faces.png"); get_tree().quit()
## surf:who:height  the skin of somebody who stands and breathes, as points in his own space (tools/relics.py lays the straps of the Helix on it)
func surf(who: String, hi: float) -> void:
	var b := Body.make(who, hi); add_child(b); b.play("breathe", 0.0); b.ap.seek(.5, true); b.ap.pause()
	for k in 3: await get_tree().process_frame
	var f := FileAccess.open(str(Shot.o.dir) + "/surf.txt", FileAccess.WRITE)
	for m: MeshInstance3D in b.find_children("*", "MeshInstance3D", true, false):
		if m.skin == null: continue
		var k := m.bake_mesh_from_current_skeleton_pose(); var v: PackedVector3Array = k.surface_get_arrays(0)[Mesh.ARRAY_VERTEX]; var T := b.global_transform.affine_inverse() * m.global_transform; for p in v: var w := T * p; f.store_line("%.4f %.4f %.4f" % [w.x, w.y, w.z])
	f.close(); get_tree().quit()
func dragon(yw: float) -> void:
	var P := [[0.0, Vector4.ZERO, 0.0, 0.0], [.35, Vector4.ZERO, 0.0, 0.0], [.7, Vector4(.2, .2, .05, .4), 1.0, 1.0], [1.0, Vector4(-.1, -.4, .1, .8), -1.0, 0.0], [1.25, Vector4(.5, .5, -.1, 1.0), 0.0, 0.0]]; var c := Camera3D.new(); c.projection = Camera3D.PROJECTION_ORTHOGONAL; add_child(c); c.size = 1.12; c.position = Vector3(2.2, 20.5, 9)
	for i in P.size():
		var b: Node3D = (load("res://people/moralith.glb") as PackedScene).instantiate(); add_child(b); b.position = Vector3(i * 1.1, 20, 0); b.rotation.y = yw
		for m in Moralith.skin(b, 1.0): m.set_shader_parameter("jaw", P[i][0]); m.set_shader_parameter("nod", P[i][1]); m.set_shader_parameter("brow", P[i][2]); m.set_shader_parameter("lidd", P[i][3]); m.set_shader_parameter("eyes", .8)
	for k in 5: await get_tree().process_frame
	await Shot.snap(str(Shot.o.dir) + "/faces.png"); get_tree().quit()
func _ready() -> void:
	if Shot.has("modelview"): model(); return
	Kit.start(); var q := str(Shot.o.clipview).split(":"); var C := q[1].split("+") if q.size() > 1 else PackedStringArray(); var n := 12; var e := WorldEnvironment.new(); e.environment = Environment.new(); e.environment.background_mode = Environment.BG_COLOR; e.environment.background_color = Color(.35, .42, .5); e.environment.ambient_light_source = Environment.AMBIENT_SOURCE_COLOR; e.environment.ambient_light_color = Color.WHITE; e.environment.ambient_light_energy = .7; add_child(e); var s := DirectionalLight3D.new(); s.rotation = Vector3(-.8, .6, 0); add_child(s)
	if q[0] == "umbral": umbral(); return
	if q[0] == "cast": cast(); return
	if q[0] == "faces": faces(C); return
	if q[0] == "mouths": mouths(C, float(q[2]) if q.size() > 2 else .25); return
	if q[0] == "portraits": portraits(); return
	if q[0] == "heads": heads(); return
	if q[0] == "talk": talk(C, q[2].split(",")); return
	if q[0] == "dragon": dragon(yaw_(q)); return
	if q[0] == "surf": surf(C[0], float(q[2])); return
	if q[0] == "beast": beast(C[0], float(q[2]) if q.size() > 2 else .5); return
	var c := Camera3D.new(); c.projection = Camera3D.PROJECTION_ORTHOGONAL; c.size = 2.3 * C.size(); add_child(c); c.position = Vector3(n * .95 - .95, C.size() * 1.15, 20); var W := q[2] if q.size() > 2 else ""; var yw := float(q[3]) if q.size() > 3 else 1.1
	for j in C.size():
		for i in n:
			var b := Body.make(q[0], 1.7); add_child(b); b.position = Vector3(i * 1.9, (C.size() - 1 - j) * 2.3 + .1, 0); b.rotation.y = yw; b.play(C[j], 0); b.ap.seek(b.length() * i / (n - 1.0) * .999, true); b.ap.pause(); if W: b.hold(W)
	for i in 4: await get_tree().process_frame
	await Shot.snap(str(Shot.o.dir) + "/clip.png"); get_tree().quit()
## test only: --clipview=umbral : the dragon in every state he knows
func umbral() -> void:
	for q in [["sun_c", Vector3(.75, .66, .58)], ["amb_u", Vector3(.20, .22, .30)], ["amb_d", Vector3(.10, .09, .10)], ["fill_c", Vector3(.16, .15, .17)], ["sun_d", Vector3(.5, .7, .5).normalized()], ["haze_c", Vector3(.3, .3, .4)]]: RenderingServer.global_shader_parameter_set(q[0], q[1])
	var c := Camera3D.new(); add_child(c); c.fov = 32; c.far = 900; var u := Umbral.new(); add_child(u); var fl := MeshInstance3D.new(); var pm := PlaneMesh.new(); pm.size = Vector2(90, 90); fl.mesh = pm; var fm := StandardMaterial3D.new(); fm.albedo_color = Color(.3, .3, .34); fl.material_override = fm; add_child(fl)
	var S := [["rest", {"fold": 1.0}], ["threat", {"fold": 0.0, "jaw": .9, "throat": 1.0}], ["fly", {"fly": 1.0, "fold": 0.0, "beat": 1.57}], ["flyd", {"fly": 1.0, "fold": 0.0, "beat": -1.57}], ["down", {"fold": .6, "drop": 1.0, "bow": 1.0, "jaw": .3, "throat": .5}], ["rear", {"fold": 0.0, "rear": 1.0, "jaw": .9, "throat": 1.0}], ["walk", {"fold": 1.0, "v": 4.0, "ph": .3}], ["head", {"fold": 1.0, "jaw": .0}], ["heab", {"fold": 1.0, "jaw": .5}], ["gold", {"fold": 1.0, "healed": 1.0}]]
	for s in S:
		for k in ["fly", "fold", "jaw", "throat", "drop", "bow", "rear"]: u.set(k, s[1].get(k, 0.0)); u.set(k + "_to", s[1].get(k, 0.0))
		u.v = s[1].get("v", 0.0); u.ph = s[1].get("ph", 0.0); u.healed = s[1].get("healed", 0.0); u.beat = s[1].get("beat", 0.0); u.face = 0.0; u.position.y = 14.0 if "fly" in s[0] else 0.0; u.pose(.0001); var ctr := Vector3(0, 5.0, -1.0) + Vector3(0, u.position.y, 0)
		for v in 2:
			var d := Vector3(.62, .16, 1.0) if v == 0 else Vector3(1.0, .25, -.25); var L := 46.0
			if str(s[0]).begins_with("hea"): ctr = u.head_at() + Vector3(0, -.6, .6); L = 13.0
			c.look_at_from_position(ctr + d.normalized() * L, ctr); for k in 3: await get_tree().process_frame
			await Shot.snap(str(Shot.o.dir) + "/u_%s%d.png" % [s[0], v])
	get_tree().quit()

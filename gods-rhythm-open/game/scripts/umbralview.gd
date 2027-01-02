class_name UmbralView extends Node3D
## test only: --clipview=umove:what : the dragon moving, a strip of pictures from the side, from ahead or from a quarter. what: cruise hover turn dive takeoff land walk run spin fall fire bite down threat
var u: Umbral; var br: Breath; var cam := Camera3D.new(); var n := 0
func ground_(_p: Vector3) -> float: return 0.0
func run(what: String, view: String, every: float) -> void:
	for q in [["sun_c", Vector3(.95, .84, .72)], ["amb_u", Vector3(.30, .32, .42)], ["amb_d", Vector3(.16, .14, .16)], ["fill_c", Vector3(.20, .19, .22)], ["sun_d", Vector3(.5, .7, .5).normalized()], ["haze_c", Vector3(.3, .3, .4)]]: RenderingServer.global_shader_parameter_set(q[0], q[1])
	add_child(cam); cam.fov = 34; cam.far = 1500; u = Umbral.new(); u.who = str(Shot.o.get("who", "umbral")); add_child(u); u.top_level = true; u.floor_at = ground_; br = Breath.new(); br.floor_at = ground_; add_child(br); var fm := ShaderMaterial.new(); var sh := Shader.new(); sh.code = "shader_type spatial; render_mode unshaded; varying vec3 w; void vertex(){ w = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz; } void fragment(){ vec2 g = abs(fract(w.xz / 5.0) - .5); ALBEDO = mix(vec3(.25,.27,.31), vec3(.42,.44,.48), step(.47, max(g.x, g.y))); }"; fm.shader = sh
	var fl := MeshInstance3D.new(); var pm := PlaneMesh.new(); pm.size = Vector2(900, 900); fl.mesh = pm; fl.material_override = fm; add_child(fl); var tm := 0.0; var p := Vector3.ZERO; var v := Vector3.ZERO; var dur := 6.0; var dt := 1.0 / 60.0; var snap := 0.0
	if what in ["cruise", "hover", "turn", "dive", "land", "fall", "fire", "rise"]: p.y = 34.0; u.fly = 1.0; u.fly_to = 1.0; u.fold = 0.0; u.fold_to = 0.0
	if what in ["still", "aloft"]: await still(what, fl); return
	if what == "maw": await maws(fl); return
	if what == "raw": await raw(fl); return
	if what == "show": dur = 17.0
	var lead := 2.0 if what in ["cruise", "turn", "walk", "run", "hover"] else .4
	u.global_position = p
	while tm < dur + lead:
		var a := tm - lead
		match what:
			"cruise": v = Vector3(0, 0, 20)
			"hover": v = Vector3(0, sin(tm) * 1.5, 1.0)
			"rise": v = Vector3(0, 7.0, 2.0)
			"turn": u.face += dt * .55; v = Vector3(sin(u.face), 0, cos(u.face)) * 20
			"dive": v = v.lerp(Vector3(0, -24, 24) if a < 2.2 else Vector3(0, 3, 30), dt * 1.5); u.tuck_to = 1.0 if a > .2 and a < 2.2 else 0.0
			"takeoff": takeoff(a, dt); v = tv
			"land": landing(a, dt); v = tv
			"walk": v = Vector3(0, 0, 3.4); u.jaw_to = .5; u.ember_to = 1.4
			"run": v = Vector3(0, 0, 13.0)
			"spin": u.face += dt * .8 if a > 0 and a < 4.0 else 0.0
			"fall": u.limp_to = 1.0 if a > 0 else 0.0; v.y = maxf(v.y - dt * 22.0, -40) if p.y > 0 and a > 0 else 0.0; v.z = 8.0 if p.y > 0 else 0.0; if p.y <= .1 and a > .3: u.limp_to = 0.0; u.fly_to = 0.0; u.lie_to = 1.0
			"fire": u.throat_to = clampf(a * .8, 0.0, 1.5) if a < 2.6 else 0.0; u.fire_to = 1.0 if a > 2.6 and a < 5.0 else 0.0; u.jaw_to = .35 if a < 2.6 else 1.0 if a < 5.0 else 0.0; v = Vector3(0, 0, .5)
			"gfire": u.throat_to = clampf(a * .8, 0.0, 1.5) if a < 2.6 else 0.0; u.fire_to = 1.0 if a > 2.6 and a < 5.0 else 0.0; u.jaw_to = .35 if a < 2.6 else 1.0 if a < 5.0 else 0.0
			"bite": u.rear_to = .25 if a > 0 and a < .8 else 0.0; u.bow_to = 1.0 if a > .85 and a < 1.4 else 0.0; u.jaw_to = 1.0 if a > .5 and a < 1.15 else 0.0
			"down": u.lie_to = 1.0 if a > 0 and a < 4.0 else 0.0
			"show": # everything after everything: the joins are where one sees a machine
				u.face += dt * (.5 if a > 4.0 and a < 7.0 else -.6 if a > 11.0 and a < 13.0 else 0.0); var go := 0.0 if a < 1.0 else 3.4 if a < 8.0 else 13.0 if a < 13.0 else 0.0; sp_ = move_toward(sp_, go, dt * 5.0); v = Vector3(sin(u.face), 0, cos(u.face)) * sp_
			"threat": u.fold_to = 0.0 if a > 0 and a < 4.0 else 1.0; u.rear_to = .5 if a > .6 and a < 3.0 else 0.0; u.jaw_to = 1.0 if a > .9 and a < 2.6 else 0.0
		p += v * dt; p.y = maxf(p.y, 0.0); u.global_position = p; var us := Time.get_ticks_usec(); u.pose(dt); cost += Time.get_ticks_usec() - us; tm += dt
		if u.fire > .35 and u.fire_to > .5: br.blow(dt, u.muzzle(), (u.ahead() + Vector3(0, -.25, 0)).normalized(), 30.0)
		elif br.on: br.stop()
		if view == "lab": note(); continue
		br._process(dt); snap -= dt
		if tm > lead and snap <= 0.0:
			snap = every; var c := p + Vector3(0, 7.5, 0); var L := 54.0; var d: Vector3 = {"side": Vector3(-1, .07, .02), "ref": Vector3(-1, .05, .45), "front": Vector3(.06, .12, 1), "quarter": Vector3(.75, .28, .85), "top": Vector3(.02, 1, .01), "back": Vector3(-.5, .35, -1)}[view]
			if what in ["takeoff", "land", "fall"]: c = Vector3(p.x, p.y * .8 + 9.0, p.z)
			if "fire" in what: L = 66.0; c += Vector3(0, 0, 9)
			if Shot.has("z"): L *= float(Shot.o.z); c += Vector3(0, 1.5, -6)
			if Shot.has("aim"): c = u.at(str(Shot.o.aim)); L = float(Shot.o.get("far", "20")); d = Vector3(float(Shot.o.get("dx", "1")), float(Shot.o.get("dy", ".2")), float(Shot.o.get("dz", "1")))
			cam.look_at_from_position(c + d.normalized() * L, c); for i in 2: await get_tree().process_frame
			await Shot.snap(str(Shot.o.dir) + "/f_%03d.png" % n); n += 1
	if view == "lab": print("COST %.2f ms a step" % (cost / 1000.0 / (LAB.size() / (u.sk.get_bone_count() * 3 + 9.0))))
	if view == "lab": var fo := FileAccess.open(str(Shot.o.dir) + "/%s.bin" % what, FileAccess.WRITE); fo.store_buffer(LAB.to_byte_array()); fo.close(); var fn := FileAccess.open(str(Shot.o.dir) + "/%s.txt" % what, FileAccess.WRITE); for i in u.sk.get_bone_count(): fn.store_line(u.sk.get_bone_name(i) + " " + str(u.sk.get_bone_parent(i)))
	get_tree().quit()
## the dragon lab: where every bone is, sixty times a second, for tools/dragon_lab.py to measure
var LAB := PackedFloat32Array(); var cost := 0
func note() -> void:
	var X := u.sk.global_transform
	for i in u.sk.get_bone_count(): var q := (X * u.sk.get_bone_global_pose(i)).origin; LAB.append_array([q.x, q.y, q.z])
	for l in ["HL", "FL", "HR", "FR"]: LAB.append(1.0 if u.feet[l].k < 0.0 and u.fly < .01 else 0.0)
	LAB.append_array([u.face, u.pitch, u.bank, u.cyc, u.gait])
var tv := Vector3.ZERO; var sp_ := 0.0
func takeoff(a: float, dt: float) -> void: tv = Flight.takeoff(u, a, dt, tv)
func landing(a: float, dt: float) -> void: tv = Flight.landing(u, a, dt, tv, u.global_position.y)

## clean pictures of him on a plain ground, the same pose from every side
func still(what: String, fl: MeshInstance3D) -> void:
	fl.visible = false; var lt := float(Shot.o.get("lt", ".5")); var air := what == "aloft"; var dt := 1.0 / 60.0; var p := Vector3(0, 40.0 if air else 0.0, 0)
	for q in [["sun_c", Vector3(1.0, .90, .78) * lt], ["amb_u", Vector3(.15, .17, .24) * lt], ["amb_d", Vector3(.07, .06, .08) * lt], ["fill_c", Vector3(.16, .16, .20) * lt], ["sun_d", Vector3(.35, .62, .70).normalized()], ["mood", Vector4(0, 0, 1, 0)]]: RenderingServer.global_shader_parameter_set(q[0], q[1])
	var env: Environment = (get_parent().find_children("*", "WorldEnvironment", true, false)[0] as WorldEnvironment).environment; env.background_color = Color(.60, .64, .69); u.ember_to = .9; u.ember = .9
	if air: u.fly = 1.0; u.fly_to = 1.0; u.fold = 0.0
	u.fold_to = 0.0
	for i in 260: u.global_position = p; u.pose(dt); p += Vector3(0, 0, 20.0 * dt) if air else Vector3.ZERO
	var c := p + Vector3(0, 11.5 if not air else 9.0, 0)
	for q in [["1_front", Vector3(0, .06, 1), 64.0], ["2_quarter", Vector3(.8, .20, .9), 70.0], ["3_side", Vector3(1, .05, 0), 70.0], ["4_back", Vector3(-.55, .30, -1), 72.0], ["5_top", Vector3(.01, 1, -.22), 72.0]]:
		cam.look_at_from_position(c + (q[1] as Vector3).normalized() * q[2], c); for i in 4: await get_tree().process_frame
		await Shot.snap(str(Shot.o.dir) + "/f_%s.png" % q[0])
	get_tree().quit()

## his head from near by, the mouth shut, half open, wide open
func maws(fl: MeshInstance3D) -> void:
	fl.visible = false; var dt := 1.0 / 60.0; u.ember_to = .9
	for q in [["sun_c", Vector3(1.0, .90, .78) * .55], ["amb_u", Vector3(.15, .17, .24) * .6], ["amb_d", Vector3(.07, .06, .08) * .6], ["fill_c", Vector3(.16, .16, .20) * .6], ["sun_d", Vector3(-.6, .55, .55).normalized()], ["mood", Vector4(0, 0, 1, 0)]]: RenderingServer.global_shader_parameter_set(q[0], q[1])
	for j in [0.0, .5, 1.0]:
		for i in 120: u.jaw_to = j; u.gz = Vector2.ZERO; u.gzt = 9.0; u.pose(dt)
		var h := u.at("head", Vector3(0, -.01, .09)); var b := Basis(Vector3.UP, u.sk.get_bone_global_pose(u.B.head).basis.get_euler().y + u.face)
		for q in [["side", Vector3(-1, .0, .05)], ["quarter", Vector3(-.75, -.05, .75)], ["front", Vector3(-.15, -.12, 1)], ["under", Vector3(-.5, -.75, .6)]] if not Shot.has("neck") else [["side", Vector3(-1, .1, .05)], ["quarter", Vector3(-.75, .2, .75)], ["front", Vector3(.7, .5, -.7)], ["under", Vector3(1, .15, .2)]]:
			cam.fov = 26; var far := 1.0 if not Shot.has("neck") else 2.2; var hc := h - Vector3(0, 3.0 * (far - 1.0), 0); cam.look_at_from_position(hc + b * (q[1] as Vector3).normalized() * 15.0 * far, hc); for i in 3: await get_tree().process_frame
			await Shot.snap(str(Shot.o.dir) + "/f_%d_%s.png" % [int(j * 10), q[0]])
	get_tree().quit()

## any sculpture from a file, from eight sides
func raw(fl: MeshInstance3D) -> void:
	fl.visible = false; u.visible = false; var g := GLTFDocument.new(); var st := GLTFState.new(); g.append_from_file(str(Shot.o.glb), st); var m: Node3D = g.generate_scene(st); add_child(m); var l := DirectionalLight3D.new(); l.rotation = Vector3(-.7, .5, 0); l.light_energy = 1.3; add_child(l); var l2 := DirectionalLight3D.new(); l2.rotation = Vector3(.3, -2.2, 0); l2.light_energy = .5; add_child(l2)
	var e: Environment = (get_parent().find_children("*", "WorldEnvironment", true, false)[0] as WorldEnvironment).environment; e.ambient_light_source = Environment.AMBIENT_SOURCE_COLOR; e.ambient_light_color = Color(.9, .9, .92); e.ambient_light_energy = .8; cam.fov = 30
	for q in [["1", Vector3(0, 0, 1)], ["2", Vector3(.7, .1, .7)], ["3", Vector3(1, 0, 0)], ["4", Vector3(.6, .3, -.8)], ["5", Vector3(.02, 1, .1)], ["6", Vector3(.3, -.7, .8)], ["7", Vector3(-1, 0, .02)], ["8", Vector3(-.4, -.2, 1)]]:
		cam.look_at_from_position((q[1] as Vector3).normalized() * float(Shot.o.get("z", "4.0")), Vector3.ZERO); for i in 3: await get_tree().process_frame
		await Shot.snap(str(Shot.o.dir) + "/f_%s.png" % q[0])
	get_tree().quit()

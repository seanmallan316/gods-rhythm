class_name SerpentView extends Node3D
## test only: --clipview=smove:what:view:every : the Moralith alone over a plain sheet of water. what: rest swim turn rise dive maws lab ; view: side top front quarter back
var u: Serpent; var cam := Camera3D.new(); var n := 0
func run(what: String, view: String, every: float) -> void:
	var lt := float(Shot.o.get("lt", ".55")); for q in [["sun_c", Vector3(1.0, .90, .78) * lt], ["amb_u", Vector3(.20, .24, .32) * lt * 1.6], ["amb_d", Vector3(.08, .09, .12) * lt], ["fill_c", Vector3(.16, .17, .21) * lt], ["sun_d", Vector3(-.5, .62, .55).normalized()], ["haze_c", Vector3(.3, .34, .4)], ["mood", Vector4(0, 0, 1, 0)]]: RenderingServer.global_shader_parameter_set(q[0], q[1])
	var env: Environment = (get_parent().find_children("*", "WorldEnvironment", true, false)[0] as WorldEnvironment).environment; env.background_color = Color(.55, .60, .66); add_child(cam); cam.fov = 34; cam.far = 1500; u = Serpent.new(); add_child(u); var w := MeshInstance3D.new(); var pm := PlaneMesh.new(); pm.size = Vector2(600, 600); w.mesh = pm; var fm := ShaderMaterial.new(); var sh := Shader.new()
	sh.code = "shader_type spatial; render_mode unshaded, cull_disabled; varying vec3 w; void vertex(){ w = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz; } void fragment(){ vec2 g = abs(fract(w.xz / 10.0) - .5); ALBEDO = mix(vec3(.10, .22, .30), vec3(.3, .42, .5), smoothstep(.485, .495, max(g.x, g.y))); ALPHA = .80; }"; fm.shader = sh; w.material_override = fm; add_child(w); w.visible = not what in ["rest", "maws"]
	var W := {"swim": [Vector3(0, 0, -200), Vector3(0, 0, 200)], "turn": [Vector3(0, 0, -60), Vector3(0, 0, 0), Vector3(20, 0, 30), Vector3(50, 0, 30), Vector3(60, 0, 0), Vector3(40, 0, -25), Vector3(0, 0, -30)], "dive": [Vector3(0, 0, -60), Vector3(0, 0, 10), Vector3(0, -9, 32), Vector3(0, -14, 90)], "ring": Moralith.RING}
	u.lay_out(PackedVector3Array(W.get(what, [Vector3(0, 0, -90), Vector3.ZERO])), 90.0 if what == "swim" else 60.0 if what in ["turn", "dive"] else -1.0); var dt := 1.0 / 60.0; var lead := 3.0; var dur := 8.0; var tm := 0.0; var snap := 0.0; var us := 0; var k := 0
	if what == "rest": u.wave = 0.0; u.wave_to = 0.0
	if what in ["swim", "turn", "dive"]: u.speed = 10.0; u.speed_to = 10.0; dur = 9.0
	if what == "maws": u.rise_to = 19.0
	if what == "maws": for i in 700: u.pose(dt)
	if what == "maws": await maws(); return
	while tm < lead + dur:
		var a = tm - lead
		match what:
			"rise": u.rise_to = 19.5 if a > .5 else 0.0; u.look_to = Vector2(.5 * sin(a * .6), 0)
			"stand": u.rise_to = 19.5; if tm == 0.0: u.rise = 19.5
			"ring": u.face = Vector3.BACK; u.rise_to = Moralith.UP; u.rise = maxf(u.rise, 12.0)
		var x := Time.get_ticks_usec(); u.pose(dt); us += Time.get_ticks_usec() - x; k += 1; tm += dt; snap -= dt
		if tm > lead and snap <= 0.0:
			snap = every; var c = u.pts[int(u.M * .42)]; c.y = 4.0; if what in ["rise", "stand", "ring"]: c = u.front() + Vector3(0, 6, -14)
			var L := float(Shot.o.get("far", "120")); var d: Vector3 = {"side": Vector3(-1, .16, .02), "front": Vector3(.25, .16, 1), "quarter": Vector3(-.8, .35, .9), "top": Vector3(.02, 1, .01), "back": Vector3(-.5, .35, -1)}[view]
			if Shot.has("aim"): c = u.at(str(Shot.o.aim)); d = Vector3(float(Shot.o.get("dx", "-1")), float(Shot.o.get("dy", ".1")), float(Shot.o.get("dz", ".3")))
			cam.look_at_from_position(c + d.normalized() * L, c); for i in 2: await get_tree().process_frame
			await Shot.snap(str(Shot.o.dir) + "/f_%03d.png" % n); n += 1
	print("STANDS ", u.stands(Moralith.UP), " head ", u.head_at() - u.front(), " long ", u.long_)
	print("COST %.2f ms a step" % (us / 1000.0 / k)); get_tree().quit()
func maws() -> void:
	for jw in [0.0, .5, 1.0]:
		for i in 90: u.jaw_to = jw; u.pose(1.0 / 60.0)
		var h = u.at("head", Vector3(0, .02, .16))
		for q in [["side", Vector3(-1, .0, .05)], ["quarter", Vector3(-.75, .05, .75)], ["front", Vector3(-.1, -.05, 1)], ["under", Vector3(-.5, -.75, .6)]]:
			cam.fov = 26; cam.look_at_from_position(h + (q[1] as Vector3).normalized() * 24.0, h); for i in 3: await get_tree().process_frame
			await Shot.snap(str(Shot.o.dir) + "/f_%d_%s.png" % [int(jw * 10), q[0]])
	get_tree().quit()

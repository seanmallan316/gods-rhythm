extends Node3D
# test only: plays a written list of deeds and takes pictures. --play="tp:x:z;yaw:v;hold:up+sprint:1.5;tap:jump;snap:name"
var bad := 0
func _ready() -> void:
	var dir := str(Shot.o.get("dir", "/tmp")); get_viewport().disable_3d = true; Game.mode = "play"
	for c in str(Shot.o.play).split(";"):
		var q := c.split(":"); var h: Player = Game.hero
		match q[0]:
			"tp":
				h.velocity = Vector3.ZERO; h.go("air"); h.global_position = World.on(float(q[1]), float(q[2]), .3 if q.size() < 4 else float(q[3])); h.reset_physics_interpolation()
				if q.size() < 4 and h.global_position.y < 0:
					h.global_position.y = 0
				Game.main.settle(h.global_position); await wait(.1)
			"yaw": Game.cam.yaw = float(q[1]); if q.size() > 2: Game.cam.pitch = float(q[2]); if q.size() > 3: Game.cam.zoom = float(q[3])
			"mode": Keys.mode = q[1]
			"face": h.face = float(q[1])
			"hour": Game.sky.hour = float(q[1])
			"storm": Game.sky.storm = float(q[1]); Game.sky.storm_to = float(q[1]); Game.sky.forced = true
			"flag": for k in q[1].split("+"): Game.put(k)
			"hold":
				for k in q[1].split("+"): Keys.touch[k] = true
				var v := Vector2.ZERO; var d := {"up": Vector2(0, -1), "down": Vector2(0, 1), "left": Vector2(-1, 0), "right": Vector2(1, 0)}; for k in q[1].split("+"): v += d.get(k, Vector2.ZERO)
				Keys.stick = v.limit_length(1.0) * (float(q[3]) if q.size() > 3 else 1.0); await wait(float(q[2])); Keys.stick = Vector2.ZERO; Keys.touch.clear()
			"press":
				var v := Vector2.ZERO; var d := {"up": Vector2(0, -1), "down": Vector2(0, 1), "left": Vector2(-1, 0), "right": Vector2(1, 0)}; Keys.touch.clear()
				for k in q[1].split("+"): Keys.touch[k] = true; v += d.get(k, Vector2.ZERO)
				Keys.stick = v.limit_length(1.0) * (float(q[2]) if q.size() > 2 else 1.0)
			"time":
				var t0 := Time.get_ticks_usec(); await wait(1.0); print("60 steps took ms ", (Time.get_ticks_usec() - t0) / 1000.0, " process ", Performance.get_monitor(Performance.TIME_PROCESS) * 1000, " physics ", Performance.get_monitor(Performance.TIME_PHYSICS_PROCESS) * 1000)
			"off": Game.hero.cape.process_mode = Node.PROCESS_MODE_DISABLED
			"talk", "calm":
				if q[0] == "talk": Game.story.talk(q[1])
				await wait(.1)
				var n := 0
				while (Game.story.busy or h.lock) and n < 900: Game.story.skip = true; Game.hud.type_all(); await wait(.05); n += 1
				await wait(.3); print(q[0], " ", q[1], " stage ", Game.stage, " after ", n, " lock ", h.lock)
			"foes": print("foes ", Game.foes.filter(func(f): return is_instance_valid(f)).map(func(f): return [f.kind, f.st, snappedf(f.hp, .1), snappedf(f.global_position.distance_to(h.global_position), .1)]), " hp ", h.hp)
			"mash": # walks up to the nearest foe and strikes, until none is left or time is up
				var tm := 0.0; var h0 := h.hp
				while tm < float(q[1]):
					var f = null
					for z in Game.foes: if is_instance_valid(z) and z.alive() and (f == null or z.global_position.distance_to(h.global_position) < f.global_position.distance_to(h.global_position)): f = z
					if f == null or h.gone or f.global_position.distance_to(h.global_position) > 60: break
					var d: Vector3 = f.global_position - h.global_position; Game.cam.yaw = atan2(-d.x, -d.z); Keys.stick = Vector2(0, -1) if Vector2(d.x, d.z).length() > f.rad + 1.0 else Vector2.ZERO
					if Vector2(d.x, d.z).length() < f.rad + 1.6 and int(tm * 60) % 14 == 0: Keys.press("attack")
					await get_tree().physics_frame; tm += 1.0 / 60.0
				Keys.stick = Vector2.ZERO; print("mash ", snappedf(tm, .1), " s, life ", h0, " -> ", h.hp, " left ", Game.foes.filter(func(f): return is_instance_valid(f) and f.alive()).size())
			"free": Keys.touch.clear(); Keys.stick = Vector2.ZERO
			"tap": Keys.press(q[1]); await wait(.04)
			"wait": await wait(float(q[1]))
			"do": var e := Expression.new(); e.parse(c.substr(3), ["g", "h", "w"]); var r = e.execute([Game, h, World], self); print("do ", c.substr(3).left(60), " = ", r); if e.has_execute_failed(): print("DO FAILED ", e.get_error_text())
			"say": print(q[1], " st=", h.st, " pos=", h.global_position.snapped(Vector3.ONE * .01), " spd=%.1f" % h.spd, " wind=%.2f" % h.wind, " hp=", h.hp, " clip=", h.body.cur)
			"snap":
				get_viewport().disable_3d = false
				for i in 3: await get_tree().process_frame
				await Shot.snap("%s/%s.png" % [dir, q[1]]); print(q[1], " st=", h.st, " pos=", h.global_position.snapped(Vector3.ONE * .1), " spd=%.1f" % h.spd, " clip=", h.body.cur, " draws ", RenderingServer.get_rendering_info(RenderingServer.RENDERING_INFO_TOTAL_DRAW_CALLS_IN_FRAME), " prims ", RenderingServer.get_rendering_info(RenderingServer.RENDERING_INFO_TOTAL_PRIMITIVES_IN_FRAME))
				get_viewport().disable_3d = true
	print("bot done"); get_tree().quit()
func wait(s: float) -> void: var n := int(ceil(s * 60)); for i in n: await get_tree().physics_frame

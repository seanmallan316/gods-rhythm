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
			"rooms": # through every door: does he stand, open every chest, come out on firm ground?
				for d in Game.main.places.doors:
					Game.put_hero(World.on(d.p.x + sin(d.face), d.p.z + cos(d.face), .3)); await wait(.2); Game.main.rooms.enter(d); await wait(.5); var fl: float = Game.main.rooms.floor_y; var a := h.global_position.y - fl; var ch := 0; var k0: Array = Game.main.life.quest.keys()
					for k in k0:
						if str(k).begins_with("in_") and k != "in_buy": ch += 1; var p: Vector3 = Game.main.life.quest[k].p; var ry := PhysicsRayQueryParameters3D.create(h.global_position + Vector3(0, .9, 0), p + Vector3(0, .9, 0), 8); if get_world_3d().direct_space_state.intersect_ray(ry): print("   chest hidden behind something ", k)
						if str(k).begins_with("in_"): Game.main.life.quest[k].f.call(); await wait(.1)
					await wait(1.4); h.lock = false; Game.main.rooms.leave(); await wait(1.0); var qq := h.global_position; print("room ", d.key, " ", d.id, " stood %.2f chests %d gems %d | out st=%s above ground %.2f moved %.1f" % [a, ch, Game.gems, h.st, qq.y - World.h(qq.x, qq.z), Vector2(qq.x - d.p.x, qq.z - d.p.z).length()])
			"lands": # every shrine and every dock
				for s in Game.main.places.shrines: var b: Vector3 = Game.main.places.landing(s[1]); Game.put_hero(World.on(b.x, b.z, .4)); await wait(.9); var qq := h.global_position; print("shrine ", s[0], " st=", h.st, " over ground %.2f" % (qq.y - World.h(qq.x, qq.z)), " y %.1f" % qq.y, " from shrine %.1f" % qq.distance_to(s[1]))
				for d in Game.main.places.docks: Game.put_hero(Vector3(d[0].x, 3.0, d[0].z) - Vector3(sin(d[1]), 0, cos(d[1])) * 4.0); await wait(.9); print("dock ", d[0], " st=", h.st, " y %.2f" % h.global_position.y, " sea bed %.1f" % World.h(d[0].x, d[0].z))
			"reach": # can each chest, bed and door in every kind of room be walked to?
				var seen := {}
				for d in Game.main.places.doors:
					if seen.has(d.id): continue
					seen[d.id] = 1; Game.main.rooms.enter(d); await wait(.4); var fl: float = Game.main.rooms.floor_y; var sp := get_world_3d().direct_space_state; var pq := PhysicsShapeQueryParameters3D.new(); var cs := SphereShape3D.new(); cs.radius = .28; pq.shape = cs; pq.collision_mask = 8
					var o := h.global_position; var open := [Vector2i.ZERO]; var got := {Vector2i.ZERO: 1}
					while open.size():
						var c0: Vector2i = open.pop_back()
						for dd in [Vector2i(1, 0), Vector2i(-1, 0), Vector2i(0, 1), Vector2i(0, -1)]:
							var c1: Vector2i = c0 + dd; if got.has(c1) or absi(c1.x) > 60 or absi(c1.y) > 60: continue
							pq.transform = Transform3D(Basis(), Vector3(o.x + c1.x * .2, fl + .75, o.z + c1.y * .2))
							if sp.intersect_shape(pq, 1).is_empty(): got[c1] = 1; open.append(c1)
							else: got[c1] = 0
					var txt := ""
					for k in Game.main.life.quest:
						if str(k).begins_with("in_") or k == "door":
							var z = Game.main.life.quest[k]; var bd := 99.0; for g0 in got: if got[g0]: bd = minf(bd, Vector2(o.x + g0.x * .2 - z.p.x, o.z + g0.y * .2 - z.p.z).length())
							txt += "  %s %.2f/%.1f %s" % [k, bd, z.r, "ok" if bd < z.r else "NO"]
					print("reach ", d.id, " cells ", got.values().count(1), txt); Game.main.rooms.leave(); await wait(1.0)
			"go": # go:x:z[:sec] inside a room, jumping whenever something is in the way
				var o: Vector3 = Game.main.rooms.node.position if Game.inside else Vector3.ZERO; var to := Vector3(o.x + float(q[1]), 0, o.z + float(q[2])); var tm := 0.0; var stuck := 0.0; var up_ := 0.0
				while tm < (float(q[3]) if q.size() > 3 else 8.0):
					var d := to - h.global_position; d.y = 0; if d.length() < .5: break
					var v := Basis(Vector3.UP, -Game.cam.yaw) * d.normalized(); Keys.stick = Vector2(v.x, v.z); stuck = stuck + 1.0 / 60 if Vector2(h.velocity.x, h.velocity.z).length() < 1.0 else 0.0; up_ -= 1.0 / 60
					if stuck > .3 and h.st == "ground": print("  blocked by ", range(h.get_slide_collision_count()).map(func(i): return [h.get_slide_collision(i).get_collider().name, h.get_slide_collision(i).get_position() - o, h.get_slide_collision(i).get_normal().snapped(Vector3.ONE * .01)])); Keys.press("jump"); up_ = .4; stuck = 0
					Keys.touch["jump"] = up_ > 0
					await get_tree().physics_frame; tm += 1.0 / 60
				Keys.stick = Vector2.ZERO; Keys.touch.clear(); print("go ", q[1], " ", q[2], " took %.1f" % tm, " at ", (h.global_position - o).snapped(Vector3.ONE * .01), " st=", h.st)
			"cape": # cape:sec  measures how the cape hangs, in his own frame: x to his left, y up, z in front
				var worst := 0.0; var wmin := 9.0; var sum := 0.0; var cnt := 0; var tmx := float(q[1]) * 60
				for f0 in int(tmx):
					await get_tree().physics_frame
					var ne = h.cape.nets[0]; var inv := Transform3D(Basis(Vector3.UP, h.body.global_rotation.y), h.body.global_position).affine_inverse(); var r := 0.0
					for i in range(ne.W * (ne.H - 1), ne.W * ne.H): var z: Vector3 = inv * ne.p[i]; r = maxf(r, Vector2(z.x, z.z).length())
					worst = maxf(worst, r); wmin = minf(wmin, r); sum += r; cnt += 1
				var nn = h.cape.nets[0]; var iv := Transform3D(Basis(Vector3.UP, h.body.global_rotation.y), h.body.global_position).affine_inverse(); var seam := 0.0; for i in nn.W: seam = maxf(seam, Vector2((iv * nn.p[i]).x, (iv * nn.p[i]).z).length())
				print("cape seam %.2f " % seam, "cape hem reach min %.2f mean %.2f max %.2f  W %d H %d kk %.3f clip %s" % [wmin, sum / cnt, worst, nn.W, nn.H, h.cape.kk, h.body.cur])
				if q.size() > 2: for j in nn.H: print("   row ", j, " ", range(nn.W).map(func(i): return (iv * nn.p[j * nn.W + i]).snapped(Vector3.ONE * .01)))
			"seam": # seam:sec  the furthest any sewn point ever gets from his neck, whatever he does
				var far := 0.0; var what := ""
				for f0 in int(float(q[1]) * 60):
					await get_tree().process_frame
					h.cape._process(0.0); var ne = h.cape.nets[0]; var sk0: Skeleton3D = h.cape.sk; var nk: Vector3 = sk0.get_global_transform_interpolated() * sk0.get_bone_global_pose(h.cape.b["neck"]).origin
					for i in ne.W: var dd: float = ne.out[i].distance_to(nk); if dd > far: far = dd; what = h.st + "/" + h.body.cur
				print("seam to neck at most %.2f in " % far, what)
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

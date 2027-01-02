extends Node3D
# test only: plays a written list of deeds and takes pictures. --play="tp:x:z;yaw:v;hold:up+sprint:1.5;tap:jump;snap:name"
var bad := 0
func _ready() -> void:
	var dir := str(Shot.o.get("dir", "/tmp")); get_viewport().disable_3d = true; Game.mode = "play"
	for c in str(Shot.o.play).split(";"):
		var q := c.split(":"); var h: Player = Game.hero
		match q[0]:
			"tp":
				h.velocity = Vector3.ZERO; h.go("air"); h.global_position = World.on(float(q[1]), float(q[2]), .3 if q.size() < 4 or q[3].begins_with("@") else float(q[3])); if q.size() > 3 and q[3].begins_with("@"): h.global_position.y = float(q[3].substr(1)); h.reset_physics_interpolation()
				if q.size() < 4 and h.global_position.y < 0:
					h.global_position.y = 0
				Game.main.settle(h.global_position); await wait(.1)
			"yaw": Game.cam.yaw = float(q[1]); if q.size() > 2: Game.cam.pitch = float(q[2]); if q.size() > 3: Game.cam.zoom = float(q[3])
			"mode": Keys.mode = q[1]
			"face": h.face = float(q[1])
			"hour": Game.sky.hour = float(q[1])
			"storm": Game.sky.storm = float(q[1]); Game.sky.storm_to = float(q[1]); Game.sky.forced = true
			"what":
				for m in Game.main.find_children("*", "MeshInstance3D", true, false): if m.is_visible_in_tree() and m.mesh and m.global_position.distance_to(Game.hero.global_position) < 40.0: print("WHAM ", m.get_path(), " ", m.mesh.resource_name, " ", m.mesh.get_aabb().size, " ", m.material_override.shader.resource_path if m.material_override is ShaderMaterial else "")
				for m in Game.main.find_children("*", "MultiMeshInstance3D", true, false): if m.is_visible_in_tree() and m.multimesh: for i in m.multimesh.instance_count: if (m.global_transform * m.multimesh.get_instance_transform(i)).origin.distance_to(Game.hero.global_position) < 14.0: print("WHAT ", m.get_path(), " ", m.multimesh.mesh.resource_name, " ", m.multimesh.mesh.get_aabb().size, " mat ", m.material_override.shader.resource_path if m.material_override is ShaderMaterial else m.multimesh.mesh.surface_get_material(0)); break
			"flag": for k in q[1].split("+"): Game.put(k)
			"keep": Keys.touch[q[1]] = true
			"tap": Keys.press(q[1])
			"wreck": Kit.wreck()
			"holdon": Gale.make(Game.main.wrath).hold_on()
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
			"herd":
				var hc: Vector3 = Game.main.fauna.nearest(q[1]); Game.put_hero(World.on(hc.x + 34, hc.z + 12)); await wait(3.0); var nw := Game.wild.filter(func(w): return w.kind == q[1]); print("herd ", q[1], " at ", hc, " in ", World.region(hc), " alive ", nw.size(), " of ", Game.wild.size()); var m := Vector3.ZERO; for w in nw: m += w.global_position / nw.size()
				if nw:
					var a := float(q[2]) if q.size() > 2 else 9.0; nw.sort_custom(func(x, y): return x.global_position.distance_to(h.global_position) < y.global_position.distance_to(h.global_position)); m = nw[mini(1, nw.size() - 1)].global_position; var cp := m + Vector3(a, 0, a * .7); cp.y = maxf(World.h(cp.x, cp.z) + 1.7, m.y + a * .22); Game.cam.shot = [cp, m + Vector3(0, .8, 0), 99, 40]; await wait(.2)
			"chart": # everything that stands on the isles, for the painter of the map
				var o := {}
				for e in Game.main.places.placed:
					var T: Transform3D = e[1]; var a := Vector3.ZERO; if Kit.M.has(e[0]): a = Kit.M[e[0]].get_aabb().size * T.basis.get_scale()
					if not o.has(e[0]): o[e[0]] = []
					o[e[0]].append([snappedf(T.origin.x, .1), snappedf(T.origin.z, .1), snappedf(atan2(T.basis.x.z, T.basis.x.x), .01), snappedf(a.x, .1), snappedf(a.z, .1), snappedf(a.y, .1)])
				var TR := PackedFloat32Array(); var fam := ["oak", "pine", "snowpine", "palm", "dead", "bush", "rock", "cliff", "crystal", "shroom", "log"]; var FA = Game.main.flora
				for cell in FA.cells:
					var land := World.region(World.on((cell % 48 + .5) * 128.0 - 3072.0, (cell / 48 + .5) * 128.0 - 3072.0)); var wear: Array = FA.WEAR.get(land, [0, 1, 4])
					for en in FA.cells[cell]:
						var fi: int = fam.find(str(en[0]).rstrip("0123456789")); if fi < 0: continue
						for ii in en[2]:
							var sq: int = (en[1] + ii) * 8
							var hh := hash(Vector2i(int(FA.data[sq] / 24.0), int(FA.data[sq + 2] / 24.0)))
							if (en[1] + ii) % 3 == 0:
								hh = hash(en[1] + ii)
							var pal: int = wear[absi(hh) % wear.size()]
							TR.append_array([FA.data[sq], FA.data[sq + 2], FA.data[sq + 4], float(fi), float(pal)])
				var tf := FileAccess.open(dir + "/trees.bin", FileAccess.WRITE); tf.store_buffer(TR.to_byte_array()); tf.close(); print("trees ", TR.size() / 5)
				var fl := {}; for kk in Game.main.flora.head: fl[kk] = Game.main.flora.head[kk].ch.size()
				var f := FileAccess.open(dir + "/chart.json", FileAccess.WRITE); f.store_string(JSON.stringify({"placed": o, "flora": fl, "doors": Game.main.places.doors.map(func(d): return [d.id, d.key, d.label, d.p.x, d.p.z]), "docks": Game.main.places.docks.map(func(d): return [d[0].x, d[0].z, d[1], d[2].x, d[2].z]), "spans": Game.main.places.spans.map(func(d): return [d[0].x, d[0].z, d[1].x, d[1].z])})); f.close(); print("chart written")
			"film": # film:seconds:yaw from:to:pitch from:to  (with --write-movie)
				get_viewport().disable_3d = false; var ft := 0.0; while ft < float(q[1]): var fu := ft / float(q[1]); fu = fu * fu * (3.0 - 2.0 * fu); Game.cam.yaw = lerpf(float(q[2]), float(q[3]), fu); Game.cam.pitch = lerpf(float(q[4]), float(q[5]), fu); Game.cam.still = 0.0; await get_tree().process_frame; ft += get_process_delta_time()
				get_viewport().disable_3d = true
			"fauna": await fauna(q)
			"foes": print("foes ", Game.foes.filter(func(f): return is_instance_valid(f)).map(func(f): return [f.kind, f.st, snappedf(f.hp, .1), snappedf(f.global_position.distance_to(h.global_position), .1)]), " hp ", h.hp)
			"mash": # walks up to the nearest foe and strikes, until none is left or time is up
				var tm := 0.0; var h0 = h.hp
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
					Game.put_hero(World.on(d.p.x + sin(d.face), d.p.z + cos(d.face), .3)); await wait(.2); Game.main.rooms.enter(d); await wait(.5); var fl: float = Game.main.rooms.floor_y; var a = h.global_position.y - fl; var ch := 0; var k0: Array = Game.main.life.quest.keys()
					for k in k0:
						if str(k).begins_with("in_") and k != "in_buy": ch += 1; var p: Vector3 = Game.main.life.quest[k].p; var ry := PhysicsRayQueryParameters3D.create(h.global_position + Vector3(0, .9, 0), p + Vector3(0, .9, 0), 8); if get_world_3d().direct_space_state.intersect_ray(ry): print("   chest hidden behind something ", k)
						if str(k).begins_with("in_"): Game.main.life.quest[k].f.call(); await wait(.1)
					await wait(1.4); h.lock = false; Game.main.rooms.leave(); await wait(1.0); var qq = h.global_position; print("room ", d.key, " ", d.id, " stood %.2f chests %d gems %d | out st=%s above ground %.2f moved %.1f" % [a, ch, Game.gems, h.st, qq.y - World.h(qq.x, qq.z), Vector2(qq.x - d.p.x, qq.z - d.p.z).length()])
			"lands": # every shrine and every dock
				for s in Game.main.places.shrines: var b: Vector3 = Game.main.places.landing(s[1]); Game.put_hero(World.on(b.x, b.z, .4)); await wait(.9); var qq = h.global_position; print("shrine ", s[0], " st=", h.st, " over ground %.2f" % (qq.y - World.h(qq.x, qq.z)), " y %.1f" % qq.y, " from shrine %.1f" % qq.distance_to(s[1]))
				for d in Game.main.places.docks: Game.put_hero(Vector3(d[0].x, 3.0, d[0].z) - Vector3(sin(d[1]), 0, cos(d[1])) * 4.0); await wait(.9); print("dock ", d[0], " st=", h.st, " y %.2f" % h.global_position.y, " sea bed %.1f" % World.h(d[0].x, d[0].z))
			"reach": # can each chest, bed and door in every kind of room be walked to?
				var seen := {}
				for d in Game.main.places.doors:
					if seen.has(d.id): continue
					seen[d.id] = 1; Game.main.rooms.enter(d); await wait(.4); var fl: float = Game.main.rooms.floor_y; var sp := get_world_3d().direct_space_state; var pq := PhysicsShapeQueryParameters3D.new(); var cs := SphereShape3D.new(); cs.radius = .28; pq.shape = cs; pq.collision_mask = 8
					var o = h.global_position; var open := [Vector2i.ZERO]; var got := {Vector2i.ZERO: 1}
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
					var d = to - h.global_position; d.y = 0; if d.length() < .5: break
					var v = Basis(Vector3.UP, -Game.cam.yaw) * d.normalized(); Keys.stick = Vector2(v.x, v.z); stuck = stuck + 1.0 / 60 if Vector2(h.velocity.x, h.velocity.z).length() < 1.0 else 0.0; up_ -= 1.0 / 60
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
			"monkey": # monkey:sec  in every kind of room: runs, jumps and climbs like mad, trying to get out
				var seen := {}
				for d in Game.main.places.doors:
					if seen.has(d.id): continue
					seen[d.id] = 1; Game.main.rooms.enter(d); await wait(.3); var R = Game.main.rooms; var l0: int = R.lost; var hi := 0.0; var way := Vector2.RIGHT; var cl := 0; seed(7)
					for f0 in int(float(q[1]) * 60):
						if f0 % 50 == 0: way = Vector2.from_angle(randf() * TAU) if randf() < .7 else Vector2(0, -1).rotated(int(randf() * 4) * PI / 2)
						if f0 % 13 == 0 and randf() < .7: Keys.press("jump")
						Keys.touch["jump"] = f0 % 26 < 14; h.wind = 1.0; h.tired = false; Keys.stick = way; await get_tree().physics_frame; hi = maxf(hi, h.global_position.y - R.node.position.y); cl += int(h.st == "climb"); R.mind()
					Keys.stick = Vector2.ZERO; Keys.touch.clear(); print("monkey ", d.id, " highest %.2f of %.2f, climbing %d steps, got out %d times, still inside %s" % [hi, R.size.y, cl, R.lost - l0, Game.inside])
			"crown": # crown:kind  puts him on top of the nearest tree of that kind
				var F = Game.main.flora; var bt = null; var bd := 1e9
				for t0 in F.trees(h.global_position, 400.0): var kd: String = F.vk(t0[1], t0[2]); if kd.begins_with(q[1]) and t0[0].distance_to(h.global_position) < bd: bd = t0[0].distance_to(h.global_position); bt = t0
				if bt == null: print("no ", q[1])
				else:
					var kd: String = F.vk(bt[1], bt[2]); var P: Array = F.TRUNK[kd]; var e: Vector3 = P[-1] if P.size() > 2 else Vector3.ZERO; var row: int = bt[2] * 8; var top: Vector3 = bt[0] + Basis(Vector3.UP, F.data[row + 3]) * Vector3(e.x, 0, e.z) * F.data[row + 4]
					Game.put_hero(Vector3(top.x, bt[0].y + 14.0, top.z)); await wait(2.2); print("on ", kd, " size %.2f stands %.2f above its foot, crown top %.2f, st=%s, off its middle %.2f" % [F.data[row + 4], h.global_position.y - bt[0].y, P[1] * F.data[row + 4], h.st, Vector2(h.global_position.x - top.x, h.global_position.z - top.z).length()])
			"age": # age:seconds  lets the picture's own clock run on, as after a long game
				get_viewport().disable_3d = false; get_tree().paused = true; process_mode = Node.PROCESS_MODE_ALWAYS; var cr := ColorRect.new(); var cs := Shader.new(); cs.code = "shader_type canvas_item; void fragment(){ COLOR = vec4(TIME / 4000.0, 0.0, 0.0, 1.0); }"; var cm := ShaderMaterial.new(); cm.shader = cs; cr.material = cm; cr.size = Vector2(8, 8); cr.z_index = 4000; var cl := CanvasLayer.new(); cl.layer = 99; cl.add_child(cr); add_child(cl)
				Engine.time_scale = 2000.0; for i in int(float(q[1]) / 33.3): await get_tree().process_frame
				Engine.time_scale = 1.0; await RenderingServer.frame_post_draw; print("picture clock now at about ", int(get_viewport().get_texture().get_image().get_pixel(3, 3).r * 4000.0), " s"); cl.queue_free(); get_tree().paused = false; get_viewport().disable_3d = true
			"head": print("head above water ", snappedf(h.body.bone("Head").y - Game.sea.height(h.global_position.x, h.global_position.z), .01), " feet ", snappedf(h.global_position.y - Game.sea.height(h.global_position.x, h.global_position.z), .01), " ", h.body.cur, " ", h.st)
			"quest": # plays the whole tale: walks to each thing the task names, uses it, and sees whether the tale moves on
				var st: Node = Game.story; var same := 0; var lim := int(q[1]) if q.size() > 1 else 14
				while Game.stage < lim and same < 3:
					if Game.stage == 5 and h.global_position.distance_to(World.places.warden) < 40.0: # the fight itself is tried out by duel.gd
						for f9 in Game.foes: if is_instance_valid(f9) and f9.kind == "warden" and f9.alive(): f9.hp = .5; f9.on = true; f9.open = 5.0; f9.hurt(3.0, f9.global_position - Vector3(sin(f9.face), 0, cos(f9.face)) * 2.0, true); await wait(8.0)
					if Game.stage == 13: for k9 in ["k_done", "k_call", "passed", "arm_tide", "brother"]: Game.put(k9) # the kingdom, the guard and his brother are played by king, tale and duel
					await wait(.3); var T0: Array = st.task(); var g: Vector3 = T0[1]; var s0: int = Game.stage; var note_ := ""; h.hp = h.hpmax; h.wind = 1.0
					if s0 == 2 and Game.flag("train0"):
						await walk(g + Vector3(2.0, 0, 2.0), 6.0, 1.0)
						if not Game.flag("train1"):
							for i in 4: Keys.press("attack"); await wait(.42)
						else: Keys.touch["attack"] = true; await wait(1.1); Keys.touch.erase("attack"); await wait(2.2)
						await wait(.8); await hush()
					elif s0 == 4:
						note_ = await approach(g, 7.0); await wait(4.6); Keys.touch["helix"] = true; await wait(.6); for i in [1, 2, 0]: Keys.press("n%d" % i); await wait(.7)
						Keys.touch.erase("helix"); await wait(1.6); await hush(); await wait(1.0); await hush()
					elif s0 in [5, 13]:
						h.hpmax = 80.0; h.hp = 80.0; Game.put_hero(World.on(g.x, g.z + 34.0, .3)); await wait(.6); await hush(); Keys.stick = Vector2.ZERO; Game.cam.yaw = 0.0; await fight(60.0); await wait(3.4); await hush(); await wait(1.2); await hush(); h.hpmax = 12.0; h.hp = 12.0
					elif s0 == 7:
						if not h.boat: Game.put_hero(st.spots.deck + Vector3(0, 1.6, 0)); await wait(.8); note_ = "near %s" % (Game.near.label if Game.near else "NOTHING"); Keys.press("use"); await wait(.6); note_ += ", aboard %s" % (h.boat != null)
						if h.boat: Game.boat.global_position = Vector3(760, 0, 1700); await wait(2.0); await hush(70.0); note_ += ", dragon seen %s" % Game.flag("moralith"); Game.boat.global_position = Vector3(1900, 0, 1500); await wait(1.0)
					elif s0 == 12: Game.put_hero(World.on(World.places.fortress.x, World.places.fortress.z + 30.0, .4)); await wait(1.0); note_ = "walked %s" % (await walk(g, 24.0, 1.9)); Keys.press("use"); await wait(2.2); await hush(); await wait(.8); await hush()
					elif "ladder" in T0[0]: # really climbs it
						Game.put_hero(World.on(300, 1134, .3)); Game.cam.yaw = 0.0; await wait(.8); Keys.stick = Vector2(0, -1); var tc := 0.0
						while tc < 14.0 and h.global_position.y < Game.folk.pip.global_position.y - .6: await wait(.1); tc += .1
						await wait(.5); Keys.stick = Vector2.ZERO; note_ = "climbed in %.1f s" % tc; await walk(Game.folk.pip.global_position, 4.0, 1.9); Keys.press("use"); await wait(.4); await hush(); await wait(.6); await hush()
					elif s0 == 11: Game.put_hero(World.on(g.x, g.z + 80.0, .3)); await wait(1.0); note_ = await approach(g, 30.0)
					else:
						note_ = await approach(g, 1.9); Keys.press("use"); await wait(.4); await hush(); await wait(.6); await hush()
					await wait(.5); var T1: Array = st.task(); var ok: bool = Game.stage != s0 or T1[0] != T0[0]; same = 0 if ok else same + 1; print("stage ", s0, "  ", T0[0], "  ", note_, "  -> ", "OK" if ok else "STUCK near=%s st=%s pos=%s goal=%s" % [Game.near.label if Game.near else "-", h.st, h.global_position.snapped(Vector3.ONE * .1), g.snapped(Vector3.ONE * .1)])
				print("quest ended at stage ", Game.stage, " done ", Game.flag("done"))
			"hunt": # hunt:waves:how many  sends Hushfins at him and tells how it went
				var P0 = Game.main.pod
				for w0 in int(q[1]):
					h.hp = h.hpmax; h.inv = 0; P0.hunt = 999.0; for i in int(q[2]): P0.spawn(h.global_position, i, int(q[2]))
					var tm := 0.0; var n0: int = P0.fins.size(); var seen := {}; var lunges := 0; var was := {}; var nearest := 99.0; var vmin := 99.0
					while tm < 40.0 and P0.fins.any(func(f): return is_instance_valid(f) and f.alive()):
						for f in P0.fins: if is_instance_valid(f): seen[f.st] = 1; lunges += int(f.st == "lunge" and was.get(f) != "lunge"); was[f] = f.st; nearest = minf(nearest, f.global_position.distance_to(f.prey()))
						if h.boat: vmin = minf(vmin, h.boat.v)
						await get_tree().physics_frame; tm += 1.0 / 60
					print("wave ", w0, ": ", n0, " came, all beaten after %.1f s, lunges %d, nearest %.1f m, slowest boat %.1f, life %.0f of %.0f, states %s" % [tm, lunges, nearest, vmin, h.hp, h.hpmax, seen.keys()]); await wait(4.5); print("   left over ", P0.fins.filter(func(f): return is_instance_valid(f)).size(), " foes listed ", Game.foes.filter(func(f): return not is_instance_valid(f)).size(), " broken")
			"eye": # eye:pitch:zoom  turns to the nearest Hushfin
				for f in Game.main.pod.fins: if is_instance_valid(f): var d: Vector3 = f.global_position - h.global_position; Game.cam.yaw = atan2(-d.x, -d.z) + .25; Game.cam.pitch = float(q[1]); Game.cam.zoom = float(q[2]); print("fin ", f.st, " at %.1f m, y %.2f" % [d.length(), f.global_position.y - f.top(f.global_position)])
			"poi": # writes down everything there is to find
				var o := {"doors": Game.main.places.doors.map(func(d): return [d.key, d.p.x, d.p.z]), "chests": Game.main.places.chests.map(func(c): return [c[0], c[1].x, c[1].z]), "shrines": Game.main.places.shrines.map(func(c): return [c[0], c[1].x, c[1].z]), "camps": Game.main.places.camps.map(func(c): return [c[0], c[1].x, c[1].z, str(c[2])]), "folk": Game.folk.values().map(func(f): return [f.nm, f.global_position.x, f.global_position.z]), "mounts": Game.main.life.mounts.map(func(f): return [f.nm, f.global_position.x, f.global_position.z]), "docks": Game.main.places.docks.map(func(d): return ["dock", d[2].x, d[2].z])}
				var fl := FileAccess.open(dir + "/poi.json", FileAccess.WRITE); fl.store_string(JSON.stringify(o)); fl.close()
			"duel": var du = Duel.new(); add_child(du); await du.run(q[1], q[2], float(q[3]))
			"rolls": var dr = Duel.new(); add_child(dr); await dr.rolls(float(q[1]))
			"drop": var dd = Duel.new(); add_child(dd); await dd.drop(q[1], float(q[2]), float(q[3]), int(q[4]))
			"leapfilm": var dl = Duel.new(); add_child(dl); await dl.leapfilm()
			"great": var dg = Duel.new(); add_child(dg); await dg.great(q[1], float(q[2]), float(q[3]), int(q[4]), float(q[5]) if q.size() > 5 else 0.0, float(q[6]) if q.size() > 6 else 0.0)
			"greats": var dq = Duel.new(); add_child(dq); await dq.greats(q[1], q.size() > 2)
			"dragonfilm": var dk = Duel.new(); add_child(dk); await dk.dragonfilm(q[1], Vector2(float(q[2]), float(q[3])) if q.size() > 3 else Vector2(838, -75))
			"flat": # where is there a long level place without trees
				var best := []
				for gx in range(-2600, 2600, 60):
					for gz in range(-2600, 2600, 60):
						var h0 := World.h(gx, gz); if h0 < 3.0 or h0 > 90.0: continue
						var lo := 1e9; var hi := -1e9; for i in range(-5, 6): for k_ in range(-3, 3): var y := World.h(gx + i * 9.0, gz + k_ * 9.0); lo = minf(lo, y); hi = maxf(hi, y)
						if hi - lo < 2.6: best.append([hi - lo, gx, gz])
				best.sort_custom(func(x, y): return x[0] < y[0]); for e in best.slice(0, 40): print("FLAT %.2f at %d %d h %.1f %s under %d water %.1f" % [e[0], e[1], e[2], World.h(e[1], e[2]), World.region(Vector3(e[1], 0, e[2])), World.under(e[1], e[2]), World.water(e[1], e[2])])
			"soarfilm": var ds_ := Duel.new(); add_child(ds_); await ds_.soarfilm()
			"galefilm": var dw = Duel.new(); add_child(dw); await dw.galefilm()
			"flyin": var dv = Duel.new(); add_child(dv); await dv.fly(float(q[1]), float(q[2]) if q.size() > 2 else 0.0)
			"skyfight": var ds = Duel.new(); add_child(ds); await ds.sky(float(q[1]), q[2])
			"tale": var dt_ = Duel.new(); add_child(dt_); await dt_.tale(q[1])
			"king": await king()
			"wild": await wild(q[1], int(q[2]) if q.size() > 2 else 0, int(q[3]) if q.size() > 3 else 99)
			"placed": # where everything stands and what it looks like, for tools/afloat.py
				var P := []; var M := {}; for e in Game.main.places.placed: var t: Transform3D = e[1]; P.append([e[0], [t.basis.x.x, t.basis.x.y, t.basis.x.z, t.basis.y.x, t.basis.y.y, t.basis.y.z, t.basis.z.x, t.basis.z.y, t.basis.z.z, t.origin.x, t.origin.y, t.origin.z]]); M[e[0]] = 1
				for n in M: var F := Kit.mesh(n).get_faces(); var fb := F.to_byte_array(); M[n] = Marshalls.raw_to_base64(fb)
				var fl := FileAccess.open(dir + "/placed.json", FileAccess.WRITE); fl.store_string(JSON.stringify({"p": P, "m": M})); fl.close()
			"crowd":
				var tot := 0; for m in Game.main.find_children("*", "MultiMeshInstance3D", true, false): if m.is_visible_in_tree() and m.multimesh: tot += m.multimesh.instance_count if m.multimesh.visible_instance_count < 0 else m.multimesh.visible_instance_count
				print("instanced things alive around him: ", tot)
			"draws": # how long the picture itself takes
				get_viewport().disable_3d = false; for i in 6: await RenderingServer.frame_post_draw
				var t9 := Time.get_ticks_usec(); for i in 24: await RenderingServer.frame_post_draw
				print("picture ", q[1], " ms ", snappedf((Time.get_ticks_usec() - t9) / 24000.0, .1), " draws ", RenderingServer.get_rendering_info(RenderingServer.RENDERING_INFO_TOTAL_DRAW_CALLS_IN_FRAME), " prims ", RenderingServer.get_rendering_info(RenderingServer.RENDERING_INFO_TOTAL_PRIMITIVES_IN_FRAME)); get_viewport().disable_3d = true
			"wrath": await wrath(q[1])
			"show": get_viewport().disable_3d = false; await wait(float(q[1])); get_viewport().disable_3d = true   # filmed as it is played
			"soar": # soar:way:seconds  way: straight, back, forward, rhythm, left; from where he is, cape open
				if h.st != "glide": Keys.touch.jump = true; await wait(.5); Keys.touch.clear(); await wait(.15)
				var so := h.global_position; var ts := 0.0; var hi_ := -1e9; var lo_ := 1e9; var vm := 0.0
				while ts < float(q[2]):
					var ph_ := fmod(ts, 4.6); Keys.stick = {"straight": Vector2.ZERO, "back": Vector2(0, 1), "forward": Vector2(0, -1), "drop": Vector2(0, -1) if ts < 1.7 else Vector2.ZERO, "falcon": Vector2(0, -1) if fmod(ts, 5.6) < 1.5 else Vector2(0, 1), "left": Vector2(-1, 0), "rhythm": Vector2(0, -1) if ph_ < 1.6 else Vector2(0, 1)}[q[1]]; await get_tree().physics_frame; ts += 1.0 / 60; hi_ = maxf(hi_, h.global_position.y); lo_ = minf(lo_, h.global_position.y); vm = maxf(vm, h.air_v)
					if h.st != "glide": break
				Keys.stick = Vector2.ZERO; print("SOAR %s %.1f s: height %+.1f (most %+.1f, least %+.1f), far %.0f, fastest %.0f, now %.1f, state %s, wind %.2f, turned %.1f" % [q[1], ts, h.global_position.y - so.y, hi_ - so.y, lo_ - so.y, Vector2(h.global_position.x - so.x, h.global_position.z - so.z).length(), vm, h.air_v, h.st, h.wind, h.face])
			"blaze": # a fire breaks out near him; blaze:out then puts it out by hand, blaze:rain by prayer
				if q.size() < 2:
					var fz := Wildfire.find(h.global_position); print("fire site: ", fz.size() > 0, " trees ", fz[1].size() if fz else 0)
					if fz: Game.main.wrath.fire = Wildfire.start(fz)
				else: await blaze(q[1])
			"foe": # one of them stands before him: foe:kind:distance
				var fe := Foe.make(q[1], World.on(h.global_position.x + sin(h.face) * float(q[2]), h.global_position.z + cos(h.face) * float(q[2]))); add_child(fe); fe.face = h.face + 2.2
			"census":
				var W9 := {}; for n in Game.main.get_children(): W9[str(n.name) if not str(n.name).begins_with("@") else (n.get_script().resource_path.get_file() if n.get_script() else n.get_class())] = n.find_children("*", "", true, false).size()
				var K9 := W9.keys(); K9.sort_custom(func(a, b): return W9[a] > W9[b]); print("census ", get_tree().get_node_count(), " ", K9.slice(0, 7).map(func(k): return "%s %d" % [k, W9[k]]))
			"soak": await soak(float(q[1]))
			"free": Keys.touch.clear(); Keys.stick = Vector2.ZERO
			"tap": Keys.press(q[1]); await wait(.04)
			"wait": await wait(float(q[1]))
			"do": var e := Expression.new(); e.parse(c.substr(3), ["g", "h", "w"]); var r = e.execute([Game, h, World], self); print("do ", c.substr(3).left(60), " = ", r); if e.has_execute_failed(): print("DO FAILED ", e.get_error_text())
			"say": print(q[1], " st=", h.st, " pos=", h.global_position.snapped(Vector3.ONE * .01), " spd=%.1f" % h.spd, " wind=%.2f" % h.wind, " hp=", h.hp, " clip=", h.body.cur)
			"travel": # travel:The Cold Pass  as from the map; travel:name:1 waits and tells where he came out
				Game.put("helix"); for k9 in 60: if h.st not in ["ground", "swim"]: await wait(.1)
				for z in Game.main.places.shrines: if z[0] == q[1]: Game.put("shr_" + z[0]); Game.hud.travel(z); if q.size() > 2: var tt := 0.0; while is_instance_valid(Gate.now) and tt < 30.0: await get_tree().process_frame; tt += get_process_delta_time()
				if q.size() > 2: await wait(.8); for z in Game.main.places.shrines: if z[0] == q[1]: var gp: Vector3 = h.global_position; print("travel ", q[1], " st=", h.st, " off %.1f" % Vector2(gp.x - z[1].x, gp.z - z[1].z).length(), " over %.2f" % (gp.y - World.h(gp.x, gp.z)), " lock=", h.lock, " busy=", Game.story.busy, " seen=", h.visible, " warp=", h.warp, " in ", World.region(gp))
			"snap":
				get_viewport().disable_3d = false
				for i in 3: await get_tree().process_frame
				await Shot.snap("%s/%s.png" % [dir, q[1]]); print(q[1], " st=", h.st, " pos=", h.global_position.snapped(Vector3.ONE * .1), " spd=%.1f" % h.spd, " clip=", h.body.cur, " draws ", RenderingServer.get_rendering_info(RenderingServer.RENDERING_INFO_TOTAL_DRAW_CALLS_IN_FRAME), " prims ", RenderingServer.get_rendering_info(RenderingServer.RENDERING_INFO_TOTAL_PRIMITIVES_IN_FRAME))
				get_viewport().disable_3d = true
	print("bot done"); get_tree().quit()
func wait(s: float) -> void: var n := int(ceil(s * 60)); for i in n: await get_tree().physics_frame

func hush(most := 40.0) -> void: # skips through whatever is being said
	var tm := 0.0
	while (Game.story.busy or Game.hero.lock) and tm < most: Game.story.skip = true; Game.hud.type_all(); await wait(.05); tm += .05
func walk(to: Vector3, most: float, near_: float) -> bool:
	await seen_()
	# on foot, with a jump whenever something is in the way
	var h: Player = Game.hero; var tm := 0.0; var stuck := 0.0; var up_ := 0.0
	while tm < most:
		var d = to - h.global_position; var flat := Vector2(d.x, d.z).length(); if flat < near_ and absf(d.y) < 3.0: Keys.stick = Vector2.ZERO; Keys.touch.clear(); return true
		var v := Basis(Vector3.UP, -Game.cam.yaw) * Vector3(d.x, 0, d.z).normalized(); if stuck > 1.6: v = v.rotated(Vector3.UP, 1.2 if int(tm) % 2 else -1.2)
		Keys.touch["sprint"] = Game.main.wilds.run.size() > 0; Keys.stick = Vector2(v.x, v.z); stuck = stuck + 1.0 / 60 if Vector2(h.velocity.x, h.velocity.z).length() < 1.0 else maxf(0.0, stuck - .1); up_ -= 1.0 / 60
		if stuck > .5 and up_ < -.6 and h.st in ["ground", "swim"]: Keys.press("jump"); up_ = .3
		Keys.touch["jump"] = up_ > 0; await get_tree().physics_frame; tm += 1.0 / 60
	Keys.stick = Vector2.ZERO; Keys.touch.clear(); return false
func approach(g: Vector3, near_: float) -> String: # from some way off, on ground that is not too steep
	var h: Player = Game.hero; var best := Vector3.INF; var bs := 1e9
	if g.y - World.h(g.x, g.z) > 5.0: Game.put_hero(g + Vector3(1.2, .4, 0)); await wait(.8)   # up on a tower: the climb has a test of its own
	else:
		for k in 16: var p := World.on(g.x + sin(k * TAU / 16) * 24.0, g.z + cos(k * TAU / 16) * 24.0, .3); var s := absf(p.y - g.y) + (60.0 if p.y < 1.2 or World.lake(p.x, p.z) else 0.0) + (1.0 - World.normal(p.x, p.z).y) * 30.0; if s < bs: bs = s; best = p
		Game.put_hero(best); await wait(.8)
	var ok := await walk(g, 14.0, near_); await wait(.3); return "walked %s, near %s%s" % ["there" if ok else "NOT THERE (%.1f m off)" % h.global_position.distance_to(g), Game.near.label if Game.near else "NOTHING", "" if Game.near else " {lock %s busy %s inside %s mount %s st %s carry %s tick %.2f}" % [h.lock, Game.story.busy, Game.inside, h.mount, h.st, h.carry, Game.main.life.tick]]
func fight(most: float) -> void:
	var h: Player = Game.hero; var tm := 0.0
	while tm < most:
		var f = null; for z in Game.foes: if is_instance_valid(z) and z.alive() and (f == null or z.global_position.distance_to(h.global_position) < f.global_position.distance_to(h.global_position)): f = z
		if Game.story.busy: await hush()
		if f == null or h.gone or f.global_position.distance_to(h.global_position) > 70: break
		var d: Vector3 = f.global_position - h.global_position; Game.cam.yaw = atan2(-d.x, -d.z); Keys.stick = Vector2(0, -1) if Vector2(d.x, d.z).length() > f.rad + 1.0 else Vector2.ZERO
		if Vector2(d.x, d.z).length() < f.rad + 1.6 and int(tm * 60) % 14 == 0: Keys.press("attack")
		await get_tree().physics_frame; tm += 1.0 / 60.0
	Keys.stick = Vector2.ZERO

## plays the places between the villages one after another, just as a player would, and says which could not be finished
func stand_at(p: Vector3) -> void:
	await seen_()
	var h: Player = Game.hero; h.velocity = Vector3.ZERO; h.go("air"); h.global_position = Vector3(p.x, maxf(p.y, World.h(p.x, p.z)) + .4, p.z); h.reset_physics_interpolation(); Game.main.settle(h.global_position); Game.main.places.firm(p); await wait(.7)
func use(label: String) -> bool:
	await seen_()
	# presses the button if it offers just this
	for i in 20:
		if Game.near and str(Game.near.label).begins_with(label): Game.near.f.call(); return true
		await wait(.05)
	print("   WANTED ", label, " GOT ", Game.near.label if Game.near else "nothing", " at ", Game.hero.global_position.snapped(Vector3.ONE * .1), " st ", Game.hero.st, " lock ", Game.hero.lock, " gone ", Game.hero.gone, " mount ", Game.hero.mount, " inside ", Game.inside, " live ", Game.main.wilds.live.keys()); return false
func clear_foes(p: Vector3, tm := 40.0) -> void:
	for f in Game.foes.duplicate(): if is_instance_valid(f) and f.alive() and f.global_position.distance_to(p) < 60: await fight(tm)
func wild(kind: String, a: int, b: int) -> void:
	var W2: Node3D = Game.main.wilds; var h: Player = Game.hero; var n := -1; var good := 0; var all := 0
	for q in W2.S:
		if not (q.t == kind or kind == "q" and q.t.begins_with("q_") or kind == "all"): continue
		n += 1; if n < a or n >= b: continue
		all += 1; h.hp = h.hpmax; await stand_at(q.p + Vector3(1.1, 0, 1.1)); await wait(.4); var why := ""
		var off := Vector2(h.global_position.x - q.p.x, h.global_position.z - q.p.z).length(); if off > 4 or absf(h.global_position.y - World.h(h.global_position.x, h.global_position.z)) > 1.2: why += " STANDS OFF %.1f/%.1f" % [off, h.global_position.y - World.h(h.global_position.x, h.global_position.z)]
		match q.t:
			"echo": await use("Listen"); await wait(.2); await hush()
			"chime":
				await use("Listen"); await wait(.8 * (W2.live[q.k].seq.size() + 2)); for k in W2.live[q.k].seq.duplicate(): var v: Vector3 = W2.live[q.k].st[k][1]; var d = (q.p - v); d.y = 0; await stand_at(World.on(v.x + d.normalized().x * 1.1, v.z + d.normalized().z * 1.1)); await use("Touch")
				await wait(1.0)
			"wagon": await clear_foes(q.p); await stand_at(W2.live[q.k].chest.global_position + Vector3(0, 0, 1.3)); await use("Open"); await wait(.3)
			"shard": await stand_at(q.p); await wait(.4)
			"rest": h.hp = 1; await use("Rest"); why += "" if h.hp == h.hpmax else " NO REST"
			"race":
				await use("Run"); var t0 := 0.0; if W2.run: t0 = W2.run.t
				while W2.run: var i: int = W2.run.i; await walk(W2.run.R[i][0], 12.0, 1.6); print("     ring ", i, " left ", snappedf(W2.run.get("t", 0), .1), " he ", (h.global_position - (W2.run.R[i][0] if W2.run else h.global_position)).snapped(Vector3.ONE * .1), " ", h.st); if W2.run and W2.run.i == i and W2.run.t < 0: break
				print("   run of ", snappedf(t0, .1), " s")
			"hare":
				var tm := 0.0; while tm < 90 and W2.live.has(q.k) and W2.live[q.k].has("step"): await walk(W2.live[q.k].hare.global_position, 6.0, 5.0); await wait(.1); tm += 1.0
				await wait(2.0)
			"farm": continue
			_:
				if q.t == "q_ambush":
					await clear_foes(q.p); await wait(.5); await stand_at(W2.folks[q.t].global_position + Vector3(0, 0, 1.6)); await use("Talk"); await wait(.2); await hush(); await wait(.5)
					for g in W2.GOODS: Game.gems = 100; await stand_at(W2.goods_at(q, W2.GOODS.keys().find(g)) + Vector3(0, 0, 1.1)); await use(W2.GOODS[g][0].left(8)); why += "" if Game.gems < 100 else " NOT SOLD " + g
				else:
					await stand_at(W2.folks[q.t].global_position + Vector3(0, 0, 1.6)); await use("Talk"); await wait(.2); await hush(); await wait(.6); if not W2.active(q): why += " NOT TAKEN"
					for i in q.items.size():
						var v := World.on(q.items[i][0], q.items[i][1]); await stand_at(v + Vector3(0, 0, 1.7)); if absf(h.global_position.y - v.y) > 1.8 or Vector2(h.global_position.x - v.x, h.global_position.z - v.z).length() > 2.6: why += " ITEM %d OFF %s" % [i, (h.global_position - v).snapped(Vector3.ONE * .1)]
						await use(W2.Q[q.t].take); await wait(.3); while W2.busy: await wait(.1)
					await stand_at(W2.folks[q.t].global_position + Vector3(0, 0, 1.6)); await use("Talk"); await wait(.2); await hush(); await wait(.6)
		var ok: bool = why == "" and (q.t == "rest" or W2.done(q)); good += int(ok); print("wild ", q.k, " ok" if ok else " FAILED" + why, "  verses ", Game.num("verses"))
	print("WILD ", kind, " ", good, " of ", all)

## a storm from beginning to end, or an earthquake and what lies under it, as a player would live through them
func wrath(what: String) -> void:
	var X: Node3D = Game.main.wrath; var h: Player = Game.hero; Game.stage = maxi(Game.stage, 5)
	if what == "chance": # does it come by itself, and only when it may
		await stand_at(World.on(-190, 1100)); Game.put("staff"); X.wind_t = 1.0; await wait(20.0); print("by itself: storm ", Game.sky.storm_to, " whirlwind ", X.tw.size() > 0, " after ", X.tw.get("aim", "-")); if X.tw: X.calm()
		await wait(6.0); X.quake_t = .5; await wait(14.0); print("by itself: ground open ", X.open_.keys()); var u0 := Time.get_ticks_usec(); X.carve(3, .5); var u1 := Time.get_ticks_usec(); World.redraw(); var u2 := Time.get_ticks_usec(); X.carve(3, 0.0); Game.main.flora.reland(Vector2(X.rifts[3].x, X.rifts[3].z), 48.0); print("carve ms ", (u1 - u0) / 1000.0, " redraw ms ", (u2 - u1) / 1000.0); return
	if what == "songs":
		var q: Dictionary = X.whole()[0]; await stand_at(X.front(q.i, 60.0)); Game.put("song_winds"); Game.put("song_timber"); Game.put("song_deep"); X.tornado(q.i); await wait(4.0); Game.story.played("winds"); await wait(6.0); print("calmed: saved ", Game.num("saved"), " ruins ", X.ruins(), " tw ", X.tw.size())
		Game.flags["ruins"] = {str(q.i): 0}; await wait(1.0); var T: Array = Game.main.flora.trees(q.p, 60.0); await stand_at(T[0][0] + Vector3(2, 0, 0)); Game.story.played("timber"); await wait(.5); print("timber gave ", Game.num("wood"))
		Game.keep(); var R0 := str(Game.flags.ruins); Game.flags.clear(); await wait(1.2); print("cleared: shown ", X.shown, " shut ", Game.main.places.doors.filter(func(d): return d.get("shut", false)).size()); Game.restore(); await wait(1.2); print("restored: shown ", X.shown, " wood ", Game.num("wood"), " ", R0); Game.flags.erase("ruins"); await wait(1.0)
		var y0 := 0.0; await stand_at(World.on(-190, 1000)); Game.story.played("deep"); await wait(12.5); var k: int = X.open_.keys()[0]; y0 = World.h(X.rifts[k].x, X.rifts[k].z); Game.keep(); Game.flags.clear(); await wait(1.2); var y1: float = World.h(X.rifts[k].x, X.rifts[k].z); Game.restore(); await wait(1.2); var y2: float = World.h(X.rifts[k].x, X.rifts[k].z); print("WRATH songs ", "ok" if Game.num("saved") == 1 and y1 > y0 + 2 and absf(y2 - y0) < .05 else "FAILED", " land open %.1f, closed for a new game %.1f, open again after loading %.1f" % [y0, y1, y2]); return
	if what == "score": # does every place and every foe have its music
		Game.stage = 6; var N: Node = Snd; var bad := 0; var heard := {}
		var L := {"Hearthhaven": [-150, 1330], "The Singing Meadow": [200, 900], "Saltwick": [1330, 1080], "Amber Vale": [980, 640], "Frostvil": [-330, -1290], "The Whispering Woods": [-1330, 330], "The Old Ruins": [-820, 1010], "Palm Reach": [1080, 1480], "The Echo Canyons": [1560, -330], "The High Table": [-150, -120], "Frostcrown": [130, -1820], "Mirror Lake": [330, 520], "Shrine Isle": [2280, 1180], "The Drowned Choir": [-2150, 1560], "The Far Spire": [-1250, 2300], "The Hush Fortress": [-2330, -430], "The Silent Organ": [2330, -1780], "The Open Sea": [71, 2300]}
		for k in L:
			h.inv = 99.0; await stand_at(World.on(L[k][0], L[k][1], .3)); Score.stay = 99.0; for f in Game.foes: if is_instance_valid(f) and f is Foe: f.on = false; f.hold = 30.0
			await wait(5.2); var d = N.deck(N.song); var r := World.region(h.global_position); var ok: bool = Score.LAND.get(r, "?") == N.song and d != null and d.p.playing and d.v > .1; heard[N.song] = 1; bad += int(not ok); print("SCORE ", r, " -> ", N.song, " loud ", snappedf(d.v if d else -1.0, .01), " back to ", snappedf(d.p.stream.loop_offset if d and d.p.stream else -1.0, .01), " ok" if ok else " WRONG", " threat '", Score.threat(h.global_position), "'")
		for k in ["husk", "sentry", "wisp", "warden", "maestro"]:
			await stand_at(World.on(120, 700, .3)); await wait(6.0); var f := Foe.make(k, World.on(128, 700)); Game.main.add_child(f); f.on = true; await wait(.1); f.on = true; f.st = "chase"; await wait(1.6); var ok: bool = N.song == k; bad += int(not ok); print("SCORE foe ", k, " -> ", N.song, " ok" if ok else " WRONG"); f.queue_free(); await wait(.1); Game.foes.erase(f)
		await wait(6.5); print("SCORE afterwards -> ", N.song, " wrong in all: ", bad); return
	if what == "spout": # out of the sea, ashore, inland
		await stand_at(World.on(-190, 1450)); X.tornado(-1, [Vector3(-262, 0, 1590), Vector3(-262, 0, 1330)]); Game.main.wrath.tw.k = 1.0; return
	if what == "tree": # tree:kind — goes to the nearest one of that kind and fells it, blow after blow
		var F = Game.main.flora; var bt := []; for t0 in F.trees(h.global_position, 400.0): if str(t0[1]).begins_with(str(Shot.o.get("kind", "oak"))) and t0[3] > .9 and (bt.is_empty() or t0[0].distance_to(h.global_position) < bt[0].distance_to(h.global_position)): bt = t0
		Game.put("arm_axe"); Game.put("staff"); Game.put("arm_spear"); h.arm = "spear"; await stand_at(bt[0] + Vector3(0, .3, 1.35)); h.face = PI; var id: int = bt[2]; print("TREE ", bt[1], " size ", snappedf(bt[3], .01), " needs ", Game.main.lumber.need(bt[3]))
		var blows := 0; while blows < 4: Game.strike(h, bt[0] + Vector3(0, .95, .8), 1.4, 1.0, [], false); blows += 1; await wait(.2)
		print("with the spear after 4: hits ", Game.main.lumber.hits, " wood ", Game.num("wood")); h.arm = "axe"; blows = 0
		while Game.main.lumber.falls.is_empty() and blows < 12: h.face = PI; h.strike(1); blows += 1; await wait(.75)
		print("with the axe: blows ", blows, " falling ", Game.main.lumber.falls.size()); return
	if what == "wind":
		var q: Dictionary = X.whole().filter(func(z): return z.pre == (str(Shot.o.get("land", "home"))))[0]; await stand_at(X.front(q.i, 125.0)); X.tornado(q.i, [], 3); h.lock = true; var tm := 0.0; var top := 0.0; var worst := 0.0
		while X.tw and tm < 90: h.lock = true; var u0 := Time.get_ticks_usec(); await get_tree().physics_frame; await get_tree().process_frame; worst = maxf(worst, (Time.get_ticks_usec() - u0) / 1000.0); tm += 1.0 / 60; top = maxf(top, h.global_position.y)
		h.lock = false; await wait(1.0); print("slowest moment ms ", snappedf(worst, .1)); print("wind over after %.0f s; ruins %s logs %d hidden %d felled, hp %.0f, highest %.0f" % [tm, X.ruins(), Game.flags.get("logs", []).size(), Game.flags.get("hid", []).size(), h.hp, top]); var ok := true
		while X.first() >= 0 and ok:
			var i: int = X.first(); await stand_at(X.folks.s_hilde.global_position + Vector3(0, 0, 1.5)); await use("Talk"); await wait(.2); await hush(60.0); await wait(.8)
			while X.first() >= 0 and Game.num("wood") < X.NEED:
				var g: Array = X.tracked("s_hilde"); if g.is_empty(): print("   NO WAY TO WOOD"); ok = false; break
				var w0 := Game.num("wood"); await stand_at(g[1] + (Vector3(1.4, 0, 0) if not X.logn else Vector3.ZERO)); await wait(.3)
				if Game.num("wood") == w0 and X.logn.is_empty(): # there stands a tree: down with it
					h.arm = "axe"
					for z in 12:
						if Game.main.lumber.falls: break
						h.face = atan2(g[1].x - h.global_position.x, g[1].z - h.global_position.z); h.strike(1); await wait(.75)
					await wait(8.0); continue
				if Game.num("wood") == w0: print("   no wood at ", g); tries += 1; if tries > 6: ok = false; break
			print("   wood ", Game.num("wood"), " ruins ", X.ruins(), " rebuilt ", Game.num("rebuilt"))
		print("WRATH wind ", "ok" if ok and Game.num("rebuilt") > 0 and X.ruins().is_empty() and X.shown.is_empty() else "FAILED", " rebuilt ", Game.num("rebuilt"), " door open ", not Game.main.places.doors.any(func(d): return d.get("shut", false)))
	else:
		var k := int(what.substr(5)); var r: Dictionary = X.rifts[k]; await stand_at(X.spot(k, -62.0, 0)); var y0 := World.h(r.x, r.z); X.quake(k); await wait(12.5); print("quake ", k, " ", World.region(r.p), ": land here went from %.1f to %.1f, door at %.1f" % [y0, World.h(r.x, r.z), r.lf])
		await stand_at(X.spot(k, -40.0, 0)); var there := await walk(X.doors[k][1].p, 25.0, 1.5); await wait(.3); print("   walked down ", there, " near ", Game.near.label if Game.near else "NOTHING", " y ", snappedf(h.global_position.y, .1))
		if Game.near: Game.near.f.call()
		await wait(3.0); print("   inside ", Game.inside, " ", h.global_position - Game.main.room.global_position if Game.main.room else ""); var c: Vector3 = Game.main.room.global_position; await walk(c + Vector3(2.1, 0, .7), 8.0, .5); await wait(.3); var a := await use("Read"); await wait(.3); await hush(40.0); await wait(3.0); await hush(20.0)
		var L: Dictionary = Game.main.life.quest; var key := "in_rift%d_0" % k; h.global_position = c + Vector3(3.1, .75, -2.3); await wait(.4); var up_ := await walk(L[key].p if L.has(key) else c, 12.0, 1.2); await wait(.3); var b := await use("Open"); await wait(.5); Game.main.rooms.leave(); await wait(2.0)
		print("WRATH quake ", k, " ", "ok" if there and a and b and not Game.inside and Game.flag("rs_%d" % k) else "FAILED", " out at ", h.global_position.snapped(Vector3.ONE * .1), " scrolls ", Game.num("scrolls"), " climbed ", up_)
var tries := 0

## lives in the isles for a while and lets everything happen that happens by chance
func soak(most: float) -> void:
	var X: Node3D = Game.main.wrath; var h: Player = Game.hero; Game.stage = maxi(Game.stage, 6); var tm := 0.0; var seen := {}; var sp := ["home", "amber", "seavil", "frostvil", "stone", "lake", "ruins", "circle"]
	for k in ["winds", "timber", "deep", "breath"]: Game.put("song_" + k)
	while tm < most:
		var p: Vector3 = World.places[sp[randi() % sp.size()]]; h.hp = h.hpmax; await hush(20.0); await stand_at(World.on(p.x + randf_range(-70, 70), p.z + randf_range(-70, 70))); X.wind_t = minf(X.wind_t, 60.0); X.quake_t = minf(X.quake_t, 90.0); Game.main.wilds.star_t = minf(Game.main.wilds.star_t, 40.0); Game.main.wilds.road_t = minf(Game.main.wilds.road_t, 50.0)
		for i in 6:
			await walk(h.global_position + Vector3(randf_range(-30, 30), 0, randf_range(-30, 30)), 4.0, 2.0); tm += 4.0; if X.tw: seen["wind"] = 1; if randf() < .12: Game.story.played("winds")
			if X.tremble > 0: seen["quake"] = 1
			if int(tm) % 60 < 4: print("   soak ", int(tm), " ", seen.keys())
			if Game.main.wilds.star: seen["star"] = 1
			if Game.foes.any(func(f): return is_instance_valid(f) and f is Foe and f.camp == "w_road"): seen["ambush"] = 1
			if randf() < .06: Game.story.played(["timber", "deep", "breath"][randi() % 3])
			if Game.near and randf() < .3 and not h.lock: Game.near.f.call(); await wait(.5); await hush(20.0); if Game.inside: await wait(1.0); seen["room"] = 1; Game.main.rooms.leave(); await wait(2.0)
			if randf() < .05: Game.keep(); Game.restore(); await wait(1.0)
	print("SOAK over: ", int(tm), " s, saw ", seen.keys(), " ruins ", X.ruins(), " opened ", X.open_.keys(), " things ", Performance.get_monitor(Performance.OBJECT_NODE_COUNT))

## what the animals do. fauna:kind
func fauna(q: PackedStringArray) -> void:
	var h: Player = Game.hero; var F = Game.main.fauna; Game.put("staff"); h.hp = h.hpmax
	F.one(q[1]); var w: Wild = Game.wild[0]; w.home = w.global_position; w.wait = 99; await wait(.6); var said := [q[1], "stands %.2f over ground" % (w.global_position.y - World.h(w.global_position.x, w.global_position.z))]
	# he storms up to it
	var d0 = w.global_position.distance_to(h.global_position); h.spd = 6.0; for i in 50: Game.cam.yaw = atan2(h.global_position.x - w.global_position.x, h.global_position.z - w.global_position.z); Keys.stick = Vector2(0, -1); await get_tree().physics_frame
	Keys.stick = Vector2.ZERO; await wait(.8); said.append("rushed at: %s, now %.0f m away" % [w.st, w.global_position.distance_to(h.global_position)])
	# he comes quietly
	F.one(q[1], Vector3(0, 0, 3.2)); w = Game.wild[0]; w.home = w.global_position; await wait(1.2); said.append("quiet: %s, may stroke %s, prompt %s" % [w.st, w.may_stroke(), Game.near.label if Game.near else "-"])
	if w.may_stroke(): var hp0 = h.hp; h.hp = 5; await w.stroke(); said.append("stroked: life 5 -> %.0f, friend %.0f, free again %s" % [h.hp, w.friend, not h.lock]); h.hp = hp0
	w.friend = 0.0; h.hp = h.hpmax; w.hurt(1.0, h.global_position, false); await wait(.3); said.append("struck: %s, angry %s, in foes %s" % [w.st, w.on, w in Game.foes]); var seen := {}; var tm := 0.0; var hp1 = h.hp
	while tm < 16.0 and w.on: seen[w.st] = seen.get(w.st, 0) + 1; await get_tree().physics_frame; tm += 1.0 / 60.0; if h.gone: break
	if w.proud: said.append("fought %.0f s, life %.0f -> %.0f, did %s" % [tm, hp1, h.hp, seen.keys()]); h.gone = false; h.hp = h.hpmax; h.go("ground"); w.hurt(99.0, h.global_position, false); await wait(.5); said.append("beaten: %s, angry %s, foes %d" % [w.st, w.on, Game.foes.size()]); await wait(4.0); said.append("later: %s" % w.st)
	F.one(q[1], Vector3(0, 0, 9)); w = Game.wild[0]; if w.proud: w.hurt(1.0, h.global_position, false); await wait(.5); F.sung(h.global_position); await wait(.4); said.append("song: %s, angry %s" % [w.st, w.on])
	print("fauna ", " | ".join(said))
func blaze(how: String) -> void:
	var W: Wildfire = Game.main.wrath.fire; var h: Player = Game.hero; var g0 := Game.gems; var tb := 0.0
	while is_instance_valid(Film.now) and tb < 20.0: tb += .1; await wait(.1)
	print("film over after ", snappedf(tb, .1), " burning ", W.burning(), " locked ", h.lock); tb = 0.0
	if how == "rain": Game.put("song_still"); Game.story.played("still")
	await wait(3.0)
	while not W.out and tb < 60.0:
		tb += .5; h.hp = h.hpmax
		if how == "out": for bz in W.B: if not bz.dead: await stand_at(World.on(bz.position.x + bz.r + 1.0, bz.position.z)); h.face = -PI / 2; h.lastface = h.face; Keys.press("attack"); break
		await wait(.5)
	await wait(7.0); await hush(); print("FIRE ", how, " ", "ok" if W.out and not h.lock else "FAILED", " after ", tb, " fires ", Game.num("fires"), " jewels +", Game.gems - g0, " animal free ", is_instance_valid(W.beast) and W.beast.global_position.distance_to(W.c) > 1.7)
## whatever is being shown is watched to its end
func seen_() -> void: while is_instance_valid(Film.now): await get_tree().physics_frame

## the whole tale of the kingdom under the sea, played with the hands
func king() -> void:
	var h: Player = Game.hero; var k = Game.main.king; var st = Game.story; var say_ := func(x: String) -> void: print("KING ", x, " | asked: ", k.goal().slice(0, 1), " at ", k.loc(h.global_position).snapped(Vector3.ONE * .1), " st ", h.st, " drown ", snappedf(h.drown, .01), " hp ", h.hp)
	Game.put("moralith"); Game.stage = maxi(Game.stage, 13); Game.boat.global_position = Vector3(500, 0, 2100); Game.boat.face = -2.4; h.boat = Game.boat; await wait(5.0); k.out = 30.0; await wait(1.0); await hush(60.0); say_.call("called" if Game.flag("k_call") else "NOT CALLED")
	var tm := 0.0; var g: Vector3 = k.at(0, 0, 150)
	while tm < 60.0 and Vector2(h.global_position.x - g.x, h.global_position.z - g.z).length() > 30.0: var a := atan2(g.x - h.global_position.x, g.z - h.global_position.z); var df := angle_difference(Game.boat.face, a); Keys.stick = Vector2(clampf(-df * 2.0, -1, 1), -1.0); await get_tree().physics_frame; tm += 1.0 / 60
	Keys.stick = Vector2.ZERO; print("   sailed there in %.0f s, the nearest Lumari %.0f m" % [tm, Game.main.pod.pod[0].global_position.distance_to(h.global_position)]); Game.boat.v = 0.0; await wait(1.0); for z9 in 14: if h.boat: print("   leaves her: lock ", h.lock, " busy ", st.busy, " film ", is_instance_valid(Film.now), " mode ", Game.mode); Keys.press("jump"); await wait(1.6)
	say_.call("in the water"); print("   on ", h.get_last_slide_collision().get_collider() if h.get_last_slide_collision() else null, " boat ", k.loc(Game.boat.global_position), " ", h.boat != null, " depth ", h.dep_now())
	var P: Array = [Vector3(0, 60, 140), Vector3(0, 9, 128), Vector3(0, 5, 103)]; for q in k.J.path: P.append(Vector3(q[0], q[1], q[2]))
	Game.cam.pitch = .42; var t0 := 0.0
	for q in P:
		var to: Vector3 = k.at(q.x, q.y, q.z); tm = 0.0
		while tm < 40.0:
			var d := to - h.global_position; if Vector2(d.x, d.z).length() < 1.6 and absf(d.y) < 1.7 or h.st != "swim" and tm > .5: break
			Game.cam.pitch = .42; var v := Basis(Vector3.UP, -Game.cam.yaw) * Vector3(d.x, 0, d.z).normalized(); Keys.stick = Vector2(v.x, v.z) * clampf(Vector2(d.x, d.z).length() / 2.0, 0.0, 1.0); Keys.touch["roll"] = d.y < -.8; Keys.touch["jump"] = d.y > .5; await get_tree().physics_frame; tm += 1.0 / 60
		t0 += tm; if tm >= 40.0: print("   STUCK swimming to ", q, " at ", k.loc(h.global_position)); break
	Keys.stick = Vector2.ZERO; Keys.touch.clear(); say_.call("swam for %.0f s, under %s" % [t0, Game.main.under])
	await wait(1.5); say_.call("in the pool")
	for i in 6: # out over the rim, towards the gate
		if h.is_on_floor() and h.st == "ground": break
		var d = k.at(0, 13, 32) - h.global_position; var v := Basis(Vector3.UP, -Game.cam.yaw) * Vector3(d.x, 0, d.z).normalized(); Keys.stick = Vector2(v.x, v.z); await wait(1.0); Keys.press("jump"); await wait(1.2)
	Keys.stick = Vector2.ZERO; await wait(.6); say_.call("ashore"); await walk(k.at(0, 13.4, 35), 12.0, 1.2); await wait(1.0); await hush(80.0); tm = 0.0; while tm < 40.0 and (k.busy or is_instance_valid(Film.now)): await wait(.5); tm += .5
	say_.call("through the gate" if Game.flag("k_gate") else "GATE SHUT")
	await walk(k.at(0, 14, 13.0), 14.0, 1.0); await walk(k.at(2.4, 14, 11.0), 10.0, 1.0); await wait(1.0); await hush(40.0); say_.call("Wenna " + str(Game.flag("k_wenna")))
	await walk(k.at(6.0, 14, -8), 16.0, 1.5); await walk(k.at(.5, 14.8, -24.7), 16.0, .7); await wait(.5); print("   near: ", Game.near.label if Game.near else "-"); Keys.press("use"); await wait(1.0); await hush(90.0); await wait(.6); say_.call("the Queen " + str(Game.flag("k_queen")))
	await walk(k.at(6.4, 14, -9), 16.0, 1.5); await walk(k.at(.6, 14, -2.2), 16.0, 1.2); await wait(.6); print("   near: ", Game.near.label if Game.near else "-"); Keys.press("use"); await wait(1.0); tm = 0.0; while tm < 110.0 and k.busy: await hush(2.0); await wait(.3); tm += .3
	say_.call("the Glass " + str(Game.flag("k_glass"))); await walk(k.at(19.6, 14, -8), 22.0, 1.4); await wait(.6); print("   near: ", Game.near.label if Game.near else "-"); Keys.press("use"); await wait(1.0); tm = 0.0; while tm < 80.0 and k.busy: await hush(2.0); await wait(.3); tm += .3
	say_.call("prayed " + str(Game.flag("k_pray"))); await walk(k.at(8.0, 14, -18), 18.0, 1.5); await walk(k.at(.5, 14.8, -24.7), 16.0, .7); await wait(.5); print("   near: ", Game.near.label if Game.near else "-"); Keys.press("use"); await wait(1.0); tm = 0.0; while tm < 90.0 and k.busy: await hush(2.0); await wait(.3); tm += .3
	say_.call("told " + str(Game.flag("k_done")) + ", born of the sea " + str(Game.flag("tideborn"))); await walk(k.at(6.0, 14, -8), 16.0, 1.5); await walk(k.at(0, 14, 14), 22.0, 1.2); await walk(k.at(0, 14, 26), 14.0, 1.0); await walk(k.at(4.6, 13.4, 34.4), 12.0, 1.2); await wait(.6); print("   near: ", Game.near.label if Game.near else "-"); Keys.press("use"); await wait(3.0)
	say_.call("up again, aboard %s" % (h.boat != null)); h.boat = null; var teo_: Vector3 = Game.folk.teodor.global_position; Game.put_hero(World.on(teo_.x + 4.0, teo_.z + 3.0) + Vector3(0, .4, 0)); await wait(2.0); await walk(Game.folk.teodor.global_position, 8.0, 1.5); await wait(.4); print("   st ", h.st, " lock ", h.lock, " gone ", h.gone, " away ", h.global_position - Game.folk.teodor.global_position); print("   asked at home: ", k.goal().slice(0, 1), " near: ", Game.near.label if Game.near else "-"); Keys.press("use"); await wait(1.0); await hush(60.0); await wait(.5); print("KING at home ", Game.flag("k_home"), " life ", h.hp, " of ", h.hpmax, " kingdom still built ", k.body != null)

extends Node3D
## The hours, the weather, and the light they give.
var hour := 9.0; var speed := 24.0 / 1500.0; var storm := 0.0; var storm_to := 0.0; var env: Environment; var sun: DirectionalLight3D; var sky: ShaderMaterial; var we: WorldEnvironment; var night := 0.0; var snow: GPUParticles3D; var wt := 90.0; var flash := 0.0; var cold := 0.0; var under := 0.0; var sunk := false; var glory := 0.0; var wassunk := false; var drift := 0.0; var pn := 0; var wasin := false; var lastc := {}; var lastd := 0.0; var lasts := 0.0; var aur := 0.0; var bow := 0.0; var wetness := 0.0; var fallt := -1.0; var fa := Vector3.UP; var fb := Vector3.RIGHT; var forced := false; var post: Post; var sund := Vector3(0, 1, 0); var roomy := 0.0; var gloom := 0.0
# the colour script of the first game: clear day, dusk, night, storm, storm at night
const MOOD := {"sun": [Vector3(2.95, 2.46, 1.72), Vector3(3.3, 1.42, .62), Vector3(.26, .42, .95), Vector3(.34, .37, .46), Vector3(.10, .13, .24)], "up": [Vector3(.30, .43, .66), Vector3(.30, .25, .50), Vector3(.026, .060, .235), Vector3(.170, .210, .290), Vector3(.050, .062, .115)], "dn": [Vector3(.20, .21, .17), Vector3(.20, .115, .13), Vector3(.016, .030, .110), Vector3(.080, .092, .110), Vector3(.022, .024, .036)], "haze": [Vector3(.36, .72, .88), Vector3(.95, .44, .30), Vector3(.022, .070, .20), Vector3(.150, .215, .250), Vector3(.026, .032, .062)], "fill": [Vector3(.24, .22, .20), Vector3(.26, .18, .14), Vector3(.10, .12, .20), Vector3(.13, .14, .17), Vector3(.075, .085, .13)], "wt": [Vector3(.040, .40, .44), Vector3(.12, .22, .28), Vector3(.012, .070, .14), Vector3(.045, .15, .165), Vector3(.012, .045, .065)], "wd": [Vector3(.007, .078, .128), Vector3(.018, .045, .11), Vector3(.002, .012, .036), Vector3(.008, .030, .045), Vector3(.002, .008, .018)], "ex": [.80, .90, 1.55, 1.22, 1.8]}
const ROOM := {"sun": Vector3(6.4, 4.5, 2.4), "up": Vector3(.36, .345, .38), "dn": Vector3(.25, .20, .165), "fill": Vector3(.34, .30, .26), "haze": Vector3(.014, .012, .012), "wt": Vector3.ZERO, "wd": Vector3.ZERO, "ex": 1.02}
var airrun := 0.0
func hue(k: String, dusk: float, st: float) -> Variant:
	var M: Array = MOOD[k]
	return lerp(lerp(lerp(M[0], M[1], dusk), M[2], night), lerp(M[3], M[4], night), st)
func G(k: String, v: Variant) -> void: RenderingServer.global_shader_parameter_set(k, v)
func C(s: String) -> Color: return Color.html(s)
func _ready() -> void:
	sun = DirectionalLight3D.new(); sun.shadow_enabled = true; sun.directional_shadow_mode = DirectionalLight3D.SHADOW_PARALLEL_2_SPLITS; sun.directional_shadow_max_distance = 130.0; sun.directional_shadow_split_1 = .22; sun.shadow_bias = .04; sun.shadow_normal_bias = 1.4; sun.shadow_blur = 1.1; sun.directional_shadow_fade_start = .8; add_child(sun)
	sky = Kit.sm("sky"); sky.set_shader_parameter("pano", load("res://tex/sky.webp")); var s := Sky.new(); s.sky_material = sky; s.radiance_size = Sky.RADIANCE_SIZE_32; s.process_mode = Sky.PROCESS_MODE_INCREMENTAL
	env = Environment.new(); env.background_mode = Environment.BG_SKY; env.sky = s; env.ambient_light_source = Environment.AMBIENT_SOURCE_COLOR; env.ambient_light_color = Color.WHITE; env.reflected_light_source = Environment.REFLECTION_SOURCE_DISABLED; env.tonemap_mode = Environment.TONE_MAPPER_LINEAR; env.fog_enabled = true; env.fog_density = 0.0; env.fog_sky_affect = 0.0; env.fog_light_energy = 0.0
	post = Post.new(); var co := Compositor.new(); co.compositor_effects = [post]
	we = WorldEnvironment.new(); we.environment = env; we.compositor = co; add_child(we); snow = drops(true); for k in 6: swarm(k)
func drops(sn: bool) -> GPUParticles3D:
	var p := GPUParticles3D.new(); p.amount = 700 if sn else 900; p.lifetime = 6.0 if sn else .9; p.visibility_aabb = AABB(Vector3(-30, -30, -30), Vector3(60, 60, 60)); p.emitting = false; p.local_coords = false; var m := ParticleProcessMaterial.new(); m.emission_shape = ParticleProcessMaterial.EMISSION_SHAPE_BOX; m.emission_box_extents = Vector3(22, 4, 22); m.direction = Vector3(.2, -1, .1); m.spread = 14.0 if sn else 3.0; m.initial_velocity_min = 1.6 if sn else 19.0; m.initial_velocity_max = 3.0 if sn else 24.0; m.gravity = Vector3(.4, -.4, 0) if sn else Vector3(1, -9, 0); m.scale_min = .5; m.scale_max = 1.2; if sn: m.turbulence_enabled = true; m.turbulence_noise_strength = .8
	p.process_material = m; var q := QuadMesh.new(); q.size = Vector2(.07, .07) if sn else Vector2(.022, .85); var mt := StandardMaterial3D.new(); mt.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED; mt.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA; mt.albedo_color = Color(1, 1, 1, .85) if sn else Color(.75, .86, 1, .34); mt.billboard_mode = BaseMaterial3D.BILLBOARD_ENABLED if sn else BaseMaterial3D.BILLBOARD_FIXED_Y; if not sn: var gt := GradientTexture2D.new(); var gr := Gradient.new(); gr.set_color(0, Color(1, 1, 1, 1)); gr.set_color(1, Color(1, 1, 1, 0)); gt.gradient = gr; gt.fill = GradientTexture2D.FILL_RADIAL; gt.fill_from = Vector2(.5, .5); gt.fill_to = Vector2(.5, 0); mt.albedo_texture = gt; mt.albedo_color.a = .55
	mt.distance_fade_mode = BaseMaterial3D.DISTANCE_FADE_PIXEL_ALPHA; mt.distance_fade_min_distance = 1.2; mt.distance_fade_max_distance = 6.0; q.material = mt; p.draw_pass_1 = q; p.position.y = 12; add_child(p); return p
func step(dt: float, at: Vector3, lands: String) -> void:
	airrun += dt * (.62 + storm * 1.5)
	hour = fposmod(hour + dt * speed, 24.0); wt -= dt
	if wt < 0.0 and not forced: wt = randf_range(140, 320); storm_to = 1.0 if randf() < .26 and storm_to < .5 else 0.0
	var gq := Vector2(at.x - 2330.0, at.z + 1880.0).length(); gloom = move_toward(gloom, 0.0 if Game.flag("done") or Game.main.finale.lightr_to > 40.0 else smoothstep(640.0, 330.0, gq), dt * .5); storm = move_toward(storm, maxf(storm_to, .26 * gloom), dt * (.06 if gloom < .01 else .22)); cold = move_toward(cold, 1.0 if lands in ["Frostcrown", "Frostvil"] and World.under(at.x, at.z) == 3 else 0.0, dt * .3); flash = maxf(0, flash - dt * 4.0); pn += 1
	if pn % 3 == 0 or flash > 0.0 or lastc.is_empty() or Game.inside != wasin or sunk != wassunk: wasin = Game.inside; wassunk = sunk; paint(at)
	else: lens(at, lastc, lastd, lasts)
	if storm > .75 and cold < .5 and not sunk and randf() < dt * .07: flash = 1.0; Snd.thunder()
func paint(at: Vector3) -> void:
	# the sun climbs only half way: long light all day
	var a := (hour - 6.0) / 12.0 * PI
	var el := sin(a)
	var lift := clampf(el, 0, 1) * .60 + .10
	var sd := Vector3(cos(a) * .9, lift, .30).normalized()
	var day := smoothstep(.10, .42, el)
	night = 1.0 - smoothstep(-.20, .06, el)
	var dusk := (1.0 - day) * (1.0 - night)
	var na := fposmod(hour - 18.0, 24.0) / 12.0 * PI
	var md := Vector3(cos(na) * .85, .15 + .18 * clampf(sin(na), 0, 1), -.62).normalized()
	var st := storm
	var w := Vector4(day * (1.0 - night), dusk, night, 0) * (1.0 - st)
	if not Game.inside: w = w.lerp(Vector4(0, 0, 0, 0), gloom); st = maxf(st, gloom)
	w.w = st; st = storm; drift = fposmod(Time.get_ticks_msec() * .0000011, 1.0)
	var ld := sd.lerp(md, smoothstep(.45, .55, night)).normalized(); sund = ld
	roomy = 1.0 if Game.inside else 0.0
	if Game.inside: ld = Vector3(-.30, .60, -.74).normalized(); sund = ld
	var c := {}
	for k in MOOD: c[k] = ROOM[k] if Game.inside else hue(k, dusk, st)
	if gloom > .002 and not Game.inside: # over the Silent Kingdom the day is the colour of old bruises
		var g := gloom * (1.0 - .6 * night); c.sun = c.sun.lerp(Vector3(1.10, .62, .40), g); c.up = c.up.lerp(Vector3(.112, .106, .132), g); c.dn = c.dn.lerp(Vector3(.060, .048, .050), g); c.haze = c.haze.lerp(Vector3(.082, .066, .078), g); c.fill = c.fill.lerp(Vector3(.17, .15, .16), g); c.ex = lerpf(c.ex, 1.15, g)
	# between sun and moon there is a moment without either
	c.sun = c.sun * smoothstep(.02, .30, absf(night - .5))
	if sunk: # in the halls of Caer Maren: the light of the lamps, and a blue day that has come a long way down
		var dl := 1.0 - .55 * night; ld = Vector3(-.22, .94, .26).normalized(); sund = ld; c.sun = Vector3(.62, .90, 1.0) * 1.15 * dl; c.up = Vector3(.34, .47, .60) * lerpf(.75, 1.0, dl); c.dn = Vector3(.20, .23, .30); c.fill = Vector3(.34, .37, .42); c.haze = Vector3(.02, .10, .2)
		var gl := lerpf(.10, 1.0, Game.main.king.dim); c.sun *= gl * gl; c.up *= gl; c.dn *= gl; c.fill *= lerpf(.35, 1.0, gl)
	if under > .5:
		var q := .52 + .48 * exp(-maxf(0, -at.y - 2.0) * .095)
		c.sun = c.sun * Vector3(.62, .90, .88) * q * 1.25; c.up = (c.up * Vector3(.80, 1.22, 1.12) + Vector3(.008, .050, .060)) * q * 1.12; c.dn = (c.dn * Vector3(.3, .9, 1.3) + Vector3(.002, .018, .03)) * q; c.fill = c.fill * Vector3(1.5, 1.9, 2.0)
		if glory > .0: c.up += Vector3(.030, .150, .215) * glory; c.dn += Vector3(.030, .095, .150) * glory; c.sun += Vector3(.16, .42, .52) * glory; c.fill += Vector3(.10, .16, .20) * glory # the light of the kingdom, seen from afar
	G("pmix", w); G("pdx", Vector4(drift, c.ex, 0, 0)); G("sun_c", c.sun); G("sun_d", ld); G("amb_u", c.up); G("amb_d", c.dn); G("haze_c", c.haze); talkl = move_toward(talkl, 1.0 if Game.story and Game.story.busy else 0.0, get_process_delta_time() * .8); G("fill_c", c.fill + Vector3(.34, .33, .36) * talkl * maxf(st, night * .8)); G("mood", Vector4(dusk, st, roomy, 1.0 if under > .5 or sunk else 0.0)); var ak := Vector4(lerpf(.40, .62, maxf(st, night * .4)), lerpf(.00055, .0016, st), .5, flash * .8)
	if sunk: ak.x = .013; ak.y = 34.0
	elif under > .5: ak.x = lerpf(.034, .0135, glory); ak.y = lerpf(7.0, 14.0, glory)
	if gloom > .002 and not Game.inside and not sunk: ak.x *= 1.0 - .62 * gloom; ak.y *= 1.0 - .55 * gloom; ak.z *= 1.0 - .5 * gloom # the air over it is dark, not thick
	G("air_k", ak); G("night", night); wetland = maxf(smoothstep(.35, .8, storm), wetness * .8) * (1.0 - cold) * (1.0 - roomy) * float(not sunk); G("wet", wetland); G("wind", Vector3((.62 + storm * 1.5), airrun, .42 * (.62 + storm * 1.5)))
	sun.light_color = Color.WHITE; sun.light_energy = 1.0; sun.look_at_from_position(Vector3.ZERO, -ld, Vector3.UP)
	var cold_ := 1.0 if Game.main.lands in ["Frostcrown", "Frostvil", "The Crown"] else .35 if Game.main.lands == "The High Table" else 0.0
	aur = move_toward(aur, cold_, .006); bow = move_toward(bow, 1.0 if storm < .4 and wetness > .35 and night < .3 else 0.0, .0036); wetness = move_toward(wetness, 1.0 if storm > .6 else 0.0, .0048 if storm > .6 else .001)
	fallt -= 3.0 / 60.0
	if fallt < -1.2 and night > .5 and randf() < .016: fallt = 1.0; var a0 := randf() * TAU; var fd := Vector3(cos(a0), randf_range(.45, .8), sin(a0)).normalized(); fa = fd; fb = (fd + Vector3(-sin(a0), -.45, cos(a0)) * randf_range(.3, .55)).normalized()
	for k in [["moon_d", md], ["moonk", night * (1.0 - st * .85)], ["aurora", aur], ["bow", bow * (1.0 - night)], ["fall", Vector4(fa.x, fa.y, fa.z, maxf(0, fallt))], ["fall2", Vector4(fb.x, fb.y, fb.z, 0)]]: sky.set_shader_parameter(k[0], k[1])
	for k in [["mixr", w], ["drift", drift], ["xpo", c.ex], ["sunk", maxf(0, 1.0 - st * 1.3) * (1.0 - night)]]: sky.set_shader_parameter(k[0], k[1])
	for m in Game.water_mats(): m.set_shader_parameter("w_top", c.wt); m.set_shader_parameter("w_deep", c.wd)
	lastc = c; lastd = dusk; lasts = st; lens(at, c, dusk, st)
	snow.position = at + Vector3(0, 12, 0); snow.emitting = cold > .4 and under < .5 and not Game.inside; snow.amount_ratio = .35 + .65 * storm; swarms(under > .5 or Game.inside or sunk, c)
	var t: Color = Color(c.up.x, c.up.y, c.up.z) * 1.7 + Color(c.haze.x, c.haze.y, c.haze.z) * .5
	(snow.draw_pass_1 as QuadMesh).material.albedo_color = Color(t * 1.5, .9)
## rain, its splashes, dust in the light, petals: they fly on the graphics card (swarm.gdshader)
var sw: Array[MultiMeshInstance3D] = []; const LEAFY := {"Hearthhaven": ["f7b6d2", "fbe3ee"], "The Singing Meadow": ["fbe6a0", "f6a9c4"], "The Whispering Woods": ["7fae4e", "c9b04a"], "Amber Vale": ["e58a2e", "d8482f"], "Shrine Isle": ["c9a4f2", "f2c4e6"], "The Old Ruins": ["a9b45a", "d6b45a"], "Mirror Lake": ["f3c7dd", "ffffff"], "Palm Reach": ["ff9fb8", "ffe08a"], "The Hush Fortress": ["7a62b0", "4c4468"], "The Silent Organ": ["8c78c4", "d8c46a"]}
func swarm(k: int) -> void:
	var m := MultiMeshInstance3D.new(); var mm := MultiMesh.new(); mm.transform_format = MultiMesh.TRANSFORM_3D; var q := QuadMesh.new(); q.size = Vector2.ONE; mm.mesh = q; mm.instance_count = int([1500, 620, 240, 70, 1300, 90][k] * lerpf(.5, 1.0, Game.quality)); for i in mm.instance_count: mm.set_instance_transform(i, Transform3D.IDENTITY)
	m.multimesh = mm; m.custom_aabb = AABB(Vector3(-9999, -999, -9999), Vector3(19999, 2999, 19999)); m.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF; m.material_override = Kit.sm("swarm"); m.material_override.set_shader_parameter("mode", k); m.material_override.render_priority = 5; m.physics_interpolation_mode = Node.PHYSICS_INTERPOLATION_MODE_OFF; add_child(m); sw.append(m)
func swarms(off: bool, _c: Dictionary) -> void:
	var wet_ := clampf((storm - .3) * 1.6, 0, 1) * (1.0 - cold); var am := [wet_, wet_, (1.0 - storm) * .9, (1.0 - storm * .4) if LEAFY.has(Game.main.lands) else 0.0]
	var b: Boat = Game.boat; if b: var hy = b.global_position.y - .55; am.append_array([1.0, 1.0] if absf(b.v) > 1.5 and b.global_position.distance_to(Game.hero.global_position) < 120 else [0.0, 0.0])
	while am.size() < 6: am.append(0.0)
	for k in 6: sw[k].visible = not off and am[k] > .02; sw[k].material_override.set_shader_parameter("amount", am[k])
	if LEAFY.has(Game.main.lands): var t: Array = LEAFY[Game.main.lands]; for j in 2: sw[3].material_override.set_shader_parameter(["tint", "tint2"][j], Color.html(t[j]))
## what the end of the picture needs to know
func lens(at: Vector3, c: Dictionary, dusk: float, st: float) -> void:
	var cam: Camera3D = Game.cam
	if not cam or not post: return
	var u := PackedFloat32Array(); u.resize(Post.N_)
	var fd: float = cam.global_position.distance_to(cam.at) if not cam.shot else cam.global_position.distance_to(cam.shot[1])
	u[2] = cam.near; u[3] = maxf(fd, 1.5); u[4] = dusk; u[5] = st; u[6] = night; u[7] = roomy; u[8] = 1.0 if under > .5 else 0.0; u[9] = fposmod(Time.get_ticks_msec() * .001, 3600.0); u[10] = c.ex; u[11] = sat
	var vs := cam.get_viewport().get_visible_rect().size; u[15] = vs.x / vs.y
	var p := cam.global_position + sund * 900.0; var ahead := (-cam.global_basis.z).dot(sund)
	if ahead > .06 and under < .5 and not Game.inside and not sunk: var q := cam.unproject_position(p) / vs; u[12] = q.x; u[13] = q.y; u[14] = smoothstep(.06, .45, ahead) * (1.0 - st) * lerpf(1.25, .85, night) * Game.quality_rays
	u[16] = c.sun.x * .30; u[17] = c.sun.y * .30; u[18] = c.sun.z * .30
	if under > .5: suns(u, cam, vs)
	u[36] = flash * .8; u[37] = .60; u[38] = 0.0 if Game.inside else .25 if cam.shot else 1.0; u[39] = 0.0 if Game.inside else 1.0; u[11] = .84 if Game.inside else sat; u[43] = 0.0; eye(u, cam, c); film(u); post.feed(u)
var was := []; var went := {}; var wast := 0; var mist := 0.0
## where the eye is and was, the air between, and everything that moves by itself: for mist, puddles and the smear of speed
func eye(u: PackedFloat32Array, cam: Camera3D, c: Dictionary) -> void:
	var b := cam.global_basis; var ty := tan(deg_to_rad(cam.fov) * .5); var n := [cam.global_position, -b.z, b.x * ty * u[15], b.y * ty]; var now := Time.get_ticks_usec(); var dt := clampf((now - wast) * .000001, .004, .1) if not Shot.has("dir") else 1.0 / 60; wast = now; var h: Player = Game.hero; var hp = h.get_global_transform_interpolated().origin
	mist = move_toward(mist, 0.0 if Game.inside or under > .5 or sunk else clampf(.16 + .75 * u[4] + .30 * night + .45 * storm + (.35 if Game.main.lands in ["The Whispering Woods", "The Hush Fortress", "The Drowned Choir"] else 0.0) + .5 * clampf(1.0 - absf(hour - 6.8) / 1.6, 0, 1), 0, 1.3), dt * .5)
	var same: bool = was.size() == 4 and was[0].distance_to(n[0]) < 4.0 and was[1].dot(n[1]) > .8; if not same: was = n
	var ca := Game.cam.global_position; var land := smoothstep(-9.0, -3.0, World.h(ca.x, ca.z)) # puddles lie on the land, not on the faces of the swell
	var ex := [float(Game.main.relief), wetland * land, mist if Game.main.relief < 4 else 0.0, hp.y]; for i in 4: var v: Vector3 = n[i]; var p: Vector3 = was[i]; u[44 + i * 4] = v.x; u[45 + i * 4] = v.y; u[46 + i * 4] = v.z; u[47 + i * 4] = ex[i]; u[60 + i * 4] = p.x; u[61 + i * 4] = p.y; u[62 + i * 4] = p.z
	if h.st == "glide" and not cam.shot: rushk = lerpf(rushk, 1.0 + 2.2 * smoothstep(10.0, 38.0, h.air_v), 1.0 - exp(-dt * 3.0)) # the shutter stays open longer, the faster he flies
	elif h.st == "chute": rushk = lerpf(rushk, .6, 1.0 - exp(-dt * 3.0))
	else: rushk = lerpf(rushk, 1.0, 1.0 - exp(-dt * 5.0))
	u[63] = clampf(.55 / 60.0 / dt, 0, 1.2) * blurk * rushk if same and not get_tree().paused else 0.0; was = n
	u[76] = sund.x; u[77] = sund.y; u[78] = sund.z; u[79] = lerpf(.72, .4, storm); u[80] = c.sun.x; u[81] = c.sun.y; u[82] = c.sun.z; u[84] = c.haze.x; u[85] = c.haze.y; u[86] = c.haze.z
	var L := [[h, hp + Vector3(0, .95, 0), 1.35]]; if h.mount: L[0][1] = hp + Vector3(0, .3, 0); L[0][2] = 3.4
	if h.boat: L[0][1] = hp; L[0][2] = 6.0
	if h.st == "glide" or h.skyf > .01: L[0][1] = hp + Vector3(0, 1.1, 0); L[0][2] = 2.6 # his cape stands high above him
	for f in Game.foes: if is_instance_valid(f) and f.global_position.distance_to(hp) < 32: L.append([f, f.global_position + Vector3(0, f.high * .5, 0), maxf(f.high, f.rad * 2) * .62])
	for t in Game.things: if is_instance_valid(t) and not t.sleeping and t.linear_velocity.length() > 3.0: L.append([t, t.global_position, .7])
	var bu: Brother = Game.main.brother; if bu and bu.u: L.insert(1, [bu, bu.pos + Vector3(0, 7.0, 0), 19.0]); L = L.filter(func(e): return e[0] != bu or e[2] > 18.0) # the dragon stays sharp, the land behind him runs
	var k := {}; var m := 0
	for e in L:
		var id: int = e[0].get_instance_id(); k[id] = e[1]; if m >= 6 or not went.has(id): continue
		var v: Vector3 = e[1] - went[id]; if v.length() > 7.0 or m > 0 and v.length() < .03: continue
		u[88 + m * 4] = e[1].x; u[89 + m * 4] = e[1].y; u[90 + m * 4] = e[1].z; u[91 + m * 4] = e[2]; u[112 + m * 4] = v.x; u[113 + m * 4] = v.y; u[114 + m * 4] = v.z; m += 1
	went = k
# the film each land is shot on: colour of its shadows, colour of its lights
const FILM := {"Hearthhaven": ["d8ecff", "fff2d8"], "The Singing Meadow": ["d6f0f4", "fff0cc"], "The Whispering Woods": ["bfeadf", "fff0b8"], "Amber Vale": ["ffd9c8", "ffe6a8"], "Saltwick": ["c8ecff", "fff4e0"], "Palm Reach": ["c4f0f4", "ffeec4"], "The Echo Canyons": ["f0d0e8", "ffdca8"], "Frostcrown": ["c4dcff", "f4faff"], "Frostvil": ["c4dcff", "fff0dc"], "The Cold Pass": ["c4dcff", "f0f8ff"], "The Crown": ["ccd4ff", "fff4e8"], "The High Table": ["d4e4ff", "fff0d8"], "Mirror Lake": ["c4ecf4", "fff2dc"], "The Old Ruins": ["d8e8dc", "fff0c8"], "Shrine Isle": ["e0d4ff", "fff0e4"], "The Hush Fortress": ["d0c4ff", "f4e4ff"], "The Silent Organ": ["ccc4ff", "ffecc8"], "The Drowned Choir": ["b8e8ec", "e8f8f0"]}
var fs := Color(.86, .94, 1); var fh := Color(1, .95, .86)
func film(u: PackedFloat32Array) -> void:
	var f: Array = FILM.get(Game.main.lands, ["d4eaf8", "fff2d8"]); var dusk: float = u[4]; var a := Color.html(f[0]).lerp(Color(.80, .72, 1.0), dusk * .7).lerp(Color(.72, .82, 1.0), night * .7); var b := Color.html(f[1]).lerp(Color(1, .86, .62), dusk * .7).lerp(Color(.92, .96, 1.0), night * .6); if Game.inside: a = Color(.92, .84, 1.0); b = Color(1, .92, .78)
	fs = fs.lerp(a, .02); fh = fh.lerp(b, .02); u[136] = fs.r; u[137] = fs.g; u[138] = fs.b; u[139] = .95; u[140] = fh.r * 1.03; u[141] = fh.g * 1.03; u[142] = fh.b * 1.03; u[143] = .62
var talkl := 0.0; var blurk := 1.0; var rushk := 1.0; var wetland := 0.0
var sat := 1.0
# the glare of the sun on the surface, and two places where a wave gathers the light
func suns(u: PackedFloat32Array, cam: Camera3D, vs: Vector2) -> void:
	var t: float = u[9]; var f := Vector3(-sin(cam.yaw), 0, -cos(cam.yaw)); var r := Vector3(cos(cam.yaw), 0, -sin(cam.yaw)); var b := Vector3(cam.at.x, .6, cam.at.z); var L := [[3.2 + .9 * sin(t * .31), 10.5, 1.0], [-1.9 + 1.9 * sin(t * .19 + 2), 8.3 + 1.6 * sin(t * .23), .62 * pow(maxf(0, sin(t * .83 + 1)), .6)], [6.6 + 2.2 * sin(t * .17), 9.4 + 1.6 * sin(t * .29 + 1), .55 * pow(maxf(0, sin(t * .67 + 3.4)), .6)]]
	var dp := clampf(1.0 - maxf(0, -cam.global_position.y - 1.0) / 26.0, .12, 1)
	u[16] = .75; u[17] = 1.0; u[18] = .92; u[20] = .16; u[21] = .62; u[22] = .78; u[23] = .62 * dp * (1.0 - night * .8)
	for i in 3: var p: Vector3 = b + r * L[i][0] + f * L[i][1]; if not cam.is_position_behind(p): var q := cam.unproject_position(p) / vs; u[24 + i * 4] = q.x; u[25 + i * 4] = minf(q.y, .02); u[26 + i * 4] = L[i][2]

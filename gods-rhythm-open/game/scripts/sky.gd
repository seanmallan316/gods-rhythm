extends Node3D
## The hours, the weather, and the light they give.
var hour := 9.0; var speed := 24.0 / 1500.0; var storm := 0.0; var storm_to := 0.0; var env: Environment; var sun: DirectionalLight3D; var sky: ShaderMaterial; var we: WorldEnvironment; var night := 0.0; var rain: GPUParticles3D; var snow: GPUParticles3D; var wt := 90.0; var flash := 0.0; var cold := 0.0; var under := 0.0; var drift := 0.0; var pn := 0; var wasin := false; var lastc := {}; var lastd := 0.0; var lasts := 0.0; var aur := 0.0; var bow := 0.0; var wetness := 0.0; var fallt := -1.0; var fa := Vector3.UP; var fb := Vector3.RIGHT; var forced := false; var post: Post; var sund := Vector3(0, 1, 0); var roomy := 0.0
# the colour script of the first game: clear day, dusk, night, storm, storm at night
const MOOD := {"sun": [Vector3(2.95, 2.46, 1.72), Vector3(3.3, 1.42, .62), Vector3(.26, .42, .95), Vector3(.34, .37, .46), Vector3(.10, .13, .24)], "up": [Vector3(.30, .43, .66), Vector3(.30, .25, .50), Vector3(.026, .060, .235), Vector3(.170, .210, .290), Vector3(.050, .062, .115)], "dn": [Vector3(.20, .21, .17), Vector3(.20, .115, .13), Vector3(.016, .030, .110), Vector3(.080, .092, .110), Vector3(.022, .024, .036)], "haze": [Vector3(.36, .72, .88), Vector3(.95, .44, .30), Vector3(.022, .070, .20), Vector3(.150, .215, .250), Vector3(.026, .032, .062)], "fill": [Vector3(.24, .22, .20), Vector3(.26, .18, .14), Vector3(.10, .12, .20), Vector3(.13, .14, .17), Vector3(.075, .085, .13)], "wt": [Vector3(.030, .46, .56), Vector3(.12, .22, .28), Vector3(.012, .070, .14), Vector3(.045, .15, .165), Vector3(.012, .045, .065)], "wd": [Vector3(.004, .085, .20), Vector3(.018, .045, .11), Vector3(.002, .012, .036), Vector3(.008, .030, .045), Vector3(.002, .008, .018)], "ex": [.80, .90, 1.55, 1.22, 1.8]}
const ROOM := {"sun": Vector3(6.4, 4.5, 2.4), "up": Vector3(.36, .345, .38), "dn": Vector3(.25, .20, .165), "fill": Vector3(.34, .30, .26), "haze": Vector3(.014, .012, .012), "wt": Vector3.ZERO, "wd": Vector3.ZERO, "ex": 1.02}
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
	we = WorldEnvironment.new(); we.environment = env; we.compositor = co; add_child(we); rain = drops(false); snow = drops(true)
func drops(sn: bool) -> GPUParticles3D:
	var p := GPUParticles3D.new(); p.amount = 700 if sn else 900; p.lifetime = 6.0 if sn else .9; p.visibility_aabb = AABB(Vector3(-30, -30, -30), Vector3(60, 60, 60)); p.emitting = false; p.local_coords = false; var m := ParticleProcessMaterial.new(); m.emission_shape = ParticleProcessMaterial.EMISSION_SHAPE_BOX; m.emission_box_extents = Vector3(22, 4, 22); m.direction = Vector3(.2, -1, .1); m.spread = 14.0 if sn else 3.0; m.initial_velocity_min = 1.6 if sn else 19.0; m.initial_velocity_max = 3.0 if sn else 24.0; m.gravity = Vector3(.4, -.4, 0) if sn else Vector3(1, -9, 0); m.scale_min = .5; m.scale_max = 1.2; if sn: m.turbulence_enabled = true; m.turbulence_noise_strength = .8
	p.process_material = m; var q := QuadMesh.new(); q.size = Vector2(.07, .07) if sn else Vector2(.022, .85); var mt := StandardMaterial3D.new(); mt.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED; mt.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA; mt.albedo_color = Color(1, 1, 1, .85) if sn else Color(.75, .86, 1, .34); mt.billboard_mode = BaseMaterial3D.BILLBOARD_ENABLED if sn else BaseMaterial3D.BILLBOARD_FIXED_Y; if not sn: var gt := GradientTexture2D.new(); var gr := Gradient.new(); gr.set_color(0, Color(1, 1, 1, 1)); gr.set_color(1, Color(1, 1, 1, 0)); gt.gradient = gr; gt.fill = GradientTexture2D.FILL_RADIAL; gt.fill_from = Vector2(.5, .5); gt.fill_to = Vector2(.5, 0); mt.albedo_texture = gt; mt.albedo_color.a = .55
	mt.distance_fade_mode = BaseMaterial3D.DISTANCE_FADE_PIXEL_ALPHA; mt.distance_fade_min_distance = 1.2; mt.distance_fade_max_distance = 6.0; q.material = mt; p.draw_pass_1 = q; p.position.y = 12; add_child(p); return p
func step(dt: float, at: Vector3, lands: String) -> void:
	hour = fposmod(hour + dt * speed, 24.0); wt -= dt
	if wt < 0.0 and not forced: wt = randf_range(140, 320); storm_to = 1.0 if randf() < .26 and storm_to < .5 else 0.0
	storm = move_toward(storm, storm_to, dt * .06); cold = move_toward(cold, 1.0 if lands in ["Frostcrown", "Frostvil"] and World.under(at.x, at.z) == 3 else 0.0, dt * .3); flash = maxf(0, flash - dt * 4.0); pn += 1
	if pn % 3 == 0 or flash > 0.0 or lastc.is_empty() or Game.inside != wasin: wasin = Game.inside; paint(at)
	else: lens(at, lastc, lastd, lasts)
	if storm > .75 and cold < .5 and randf() < dt * .07: flash = 1.0; Snd.thunder()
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
	w.w = st; drift = fposmod(Time.get_ticks_msec() * .0000011, 1.0)
	var ld := sd.lerp(md, smoothstep(.45, .55, night)).normalized(); sund = ld
	roomy = 1.0 if Game.inside else 0.0
	if Game.inside: ld = Vector3(-.30, .60, -.74).normalized(); sund = ld
	var c := {}
	for k in MOOD: c[k] = ROOM[k] if Game.inside else hue(k, dusk, st)
	# between sun and moon there is a moment without either
	c.sun = c.sun * smoothstep(.02, .30, absf(night - .5))
	if under > .5:
		var q := .52 + .48 * exp(-maxf(0, -at.y - 2.0) * .095)
		c.sun = c.sun * Vector3(.50, .78, .84) * q; c.up = (c.up * Vector3(.62, 1.0, 1.1) + Vector3(.004, .035, .05)) * q; c.dn = (c.dn * Vector3(.3, .9, 1.3) + Vector3(.002, .018, .03)) * q; c.fill = c.fill * Vector3(1.5, 1.9, 2.0)
	G("sun_c", c.sun); G("sun_d", ld); G("amb_u", c.up); G("amb_d", c.dn); G("haze_c", c.haze); G("fill_c", c.fill); G("mood", Vector4(dusk, st, roomy, 1.0 if under > .5 else 0.0)); G("air_k", Vector4(lerpf(.40, .62, maxf(st, night * .4)), lerpf(.00055, .0016, st), .5, flash * .8)); G("night", night); G("wet", smoothstep(.35, .8, storm) * (1.0 - cold) * (1.0 - roomy)); G("wind", Vector3(1, 0, .42) * (.62 + storm * 1.5))
	sun.light_color = Color.WHITE; sun.light_energy = 1.0; sun.look_at_from_position(Vector3.ZERO, -ld, Vector3.UP)
	var cold_ := 1.0 if Game.main.lands in ["Frostcrown", "Frostvil", "The Crown"] else .35 if Game.main.lands == "The High Table" else 0.0
	aur = move_toward(aur, cold_, .006); bow = move_toward(bow, 1.0 if storm < .4 and wetness > .35 and night < .3 else 0.0, .0036); wetness = move_toward(wetness, 1.0 if storm > .6 else 0.0, .0048 if storm > .6 else .001)
	fallt -= 3.0 / 60.0
	if fallt < -1.2 and night > .5 and randf() < .016: fallt = 1.0; var a0 := randf() * TAU; var fd := Vector3(cos(a0), randf_range(.45, .8), sin(a0)).normalized(); fa = fd; fb = (fd + Vector3(-sin(a0), -.45, cos(a0)) * randf_range(.3, .55)).normalized()
	for k in [["moon_d", md], ["moonk", night * (1.0 - st * .85)], ["aurora", aur], ["bow", bow * (1.0 - night)], ["fall", Vector4(fa.x, fa.y, fa.z, maxf(0, fallt))], ["fall2", Vector4(fb.x, fb.y, fb.z, 0)]]: sky.set_shader_parameter(k[0], k[1])
	for k in [["mixr", w], ["drift", drift], ["xpo", c.ex], ["sunk", maxf(0, 1.0 - st * 1.3) * (1.0 - night)]]: sky.set_shader_parameter(k[0], k[1])
	for m in Game.water_mats(): m.set_shader_parameter("w_top", c.wt); m.set_shader_parameter("w_deep", c.wd)
	lastc = c; lastd = dusk; lasts = st; lens(at, c, dusk, st)
	rain.position = at + Vector3(0, 12, 0); snow.position = rain.position; rain.emitting = not Game.inside and storm > .4 and cold < .5 and under < .5; snow.emitting = cold > .4 and under < .5 and not Game.inside; snow.amount_ratio = .35 + .65 * storm; rain.amount_ratio = clampf(storm, .1, 1)
	var t: Color = Color(c.up.x, c.up.y, c.up.z) * 1.7 + Color(c.haze.x, c.haze.y, c.haze.z) * .5
	(rain.draw_pass_1 as QuadMesh).material.albedo_color = Color(t, .30); (snow.draw_pass_1 as QuadMesh).material.albedo_color = Color(t * 1.5, .9)
## what the end of the picture needs to know
func lens(at: Vector3, c: Dictionary, dusk: float, st: float) -> void:
	var cam: Camera3D = Game.cam
	if not cam or not post: return
	var u := PackedFloat32Array(); u.resize(44)
	var fd: float = cam.global_position.distance_to(cam.at) if not cam.shot else cam.global_position.distance_to(cam.shot[1])
	u[2] = cam.near; u[3] = maxf(fd, 1.5); u[4] = dusk; u[5] = st; u[6] = night; u[7] = roomy; u[8] = 1.0 if under > .5 else 0.0; u[9] = fposmod(Time.get_ticks_msec() * .001, 3600.0); u[10] = c.ex; u[11] = sat
	var vs := cam.get_viewport().get_visible_rect().size; u[15] = vs.x / vs.y
	var p := cam.global_position + sund * 900.0; var ahead := (-cam.global_basis.z).dot(sund)
	if ahead > .06 and under < .5 and not Game.inside: var q := cam.unproject_position(p) / vs; u[12] = q.x; u[13] = q.y; u[14] = smoothstep(.06, .45, ahead) * (1.0 - st) * lerpf(1.25, .85, night) * Game.quality_rays
	u[16] = c.sun.x * .30; u[17] = c.sun.y * .30; u[18] = c.sun.z * .30
	if under > .5: suns(u, cam, vs)
	u[36] = flash * .8; u[37] = .60; u[38] = 0.0 if Game.inside else .25 if cam.shot else 1.0; u[39] = 0.0 if Game.inside else 1.0; u[11] = .84 if Game.inside else sat; u[43] = 0.0; post.feed(u)
var sat := 1.0
# the glare of the sun on the surface, and two places where a wave gathers the light
func suns(u: PackedFloat32Array, cam: Camera3D, vs: Vector2) -> void:
	var t: float = u[9]; var f := Vector3(-sin(cam.yaw), 0, -cos(cam.yaw)); var r := Vector3(cos(cam.yaw), 0, -sin(cam.yaw)); var b := Vector3(cam.at.x, .6, cam.at.z); var L := [[3.2 + .9 * sin(t * .31), 10.5, 1.0], [-1.9 + 1.9 * sin(t * .19 + 2), 8.3 + 1.6 * sin(t * .23), .62 * pow(maxf(0, sin(t * .83 + 1)), .6)], [6.6 + 2.2 * sin(t * .17), 9.4 + 1.6 * sin(t * .29 + 1), .55 * pow(maxf(0, sin(t * .67 + 3.4)), .6)]]
	var dp := clampf(1.0 - maxf(0, -cam.global_position.y - 1.0) / 26.0, .12, 1)
	u[16] = .75; u[17] = 1.0; u[18] = .92; u[20] = .16; u[21] = .62; u[22] = .78; u[23] = .62 * dp * (1.0 - night * .8)
	for i in 3: var p: Vector3 = b + r * L[i][0] + f * L[i][1]; if not cam.is_position_behind(p): var q := cam.unproject_position(p) / vs; u[24 + i * 4] = q.x; u[25 + i * 4] = minf(q.y, .02); u[26 + i * 4] = L[i][2]

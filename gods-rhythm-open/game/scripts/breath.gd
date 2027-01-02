class_name Breath extends Node3D
## Fire out of a throat. It is no light and no cloud: it is burning stuff thrown out under pressure. First a cough of sparks and vapour, an arm's length before the teeth it catches; then a hard white-hot jet,
## which frays, slows, swells and rolls over itself, reddens and ends in soot; where it meets the ground it splashes and runs outward. Every ball of it is moved here, the graphics card paints it (breath.gdshader).
const N := 190
var mm := MultiMesh.new(); var mi := MultiMeshInstance3D.new(); var P := []; var on := false; var t := 0.0; var due := 0.0; var lamp := OmniLight3D.new(); var lamp2 := OmniLight3D.new(); var force := 0.0; var floor_at := Callable(); var lit_ := 0.0; var struck := Vector3.INF; var clock := 0.0; var gas := 0.0
func _ready() -> void:
	top_level = true; var q := QuadMesh.new(); q.size = Vector2(2, 2); mm.transform_format = MultiMesh.TRANSFORM_3D; mm.use_custom_data = true; mm.mesh = q; mm.instance_count = N; mm.visible_instance_count = 0; mi.multimesh = mm; mi.material_override = Kit.sm("breath"); (mi.material_override as ShaderMaterial).set_shader_parameter("grain", load("res://tex/noise.png")); mi.custom_aabb = AABB(Vector3(-9999, -999, -9999), Vector3(19999, 2999, 19999)); mi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF; add_child(mi)
	for l in [lamp, lamp2]: l.light_color = Color(1.0, .52, .18); l.light_energy = 0.0; l.shadow_enabled = false; l.omni_attenuation = 1.2; add_child(l)
	lamp.omni_range = 46.0; lamp2.omni_range = 30.0
## m: between the teeth; d: where the throat points; far: how far until something stops it
func blow(dt: float, m: Vector3, d: Vector3, far: float) -> void:
	on = true; t += dt; force = move_toward(force, 1.0, dt * 4.5); var n := 74.0 * (.55 + .45 * Game.quality) * (1.0 if t > .12 else .4); due += dt * n; var puls := .88 + .12 * sin(t * 27.0) + .08 * sin(t * 61.0)
	while due > 1.0:
		due -= 1.0; if P.size() >= N: P.pop_front()
		var r := Vector3(randfn(0, 1), randfn(0, 1), randfn(0, 1)); var v := (d + r * .040).normalized() * randf_range(40.0, 50.0) * (.55 + .45 * force) * puls; P.append([m + d * randf_range(-.1, .3) + r * .12 - v * dt * randf(), v, 0.0, randf_range(.95, 1.55), randf(), randf_range(.34, .52), randf_range(2.6, 4.4), 0.0])
	struck = m + d * far
func stop() -> void: on = false; t = 0.0; force = 0.0
func drown(p: Vector3, r: float) -> void: for q in P: if (q[0] as Vector3).distance_to(p) < r: q[2] = maxf(q[2], .80); q[1] *= .25 # water has met it
func _process(dt: float) -> void:
	clock += dt; if P.is_empty() and lit_ < .01: mm.visible_instance_count = 0; visible = false; return
	visible = true; var i := 0; var sum := Vector3.ZERO; var hot := 0.0
	for q in P.duplicate():
		q[2] += dt / q[3]; if q[2] >= 1.0: P.erase(q); continue
		var a: float = q[2]; var v: Vector3 = q[1]; v *= exp(-dt * (1.05 + 2.6 * a)); var s: float = q[4] * 40.0; v += Vector3(sin(clock * 5.0 + s), sin(clock * 6.3 + s * 1.7) * .6, cos(clock * 4.4 + s * 1.3)) * dt * 26.0 * smoothstep(.12, .6, a); v.y += dt * lerpf(-7.0, 15.0, smoothstep(.15, .55, a)) # it falls like a liquid, then rises like hot air
		q[0] += v * dt; var g: float = floor_at.call(q[0]) if floor_at.is_valid() else -9e9; var sz: float = lerpf(q[5], q[6], 1.0 - pow(1.0 - a, 1.7)); if q[0].y < g + sz * .35: q[0].y = g + sz * .35; var sp := v.length() * .62; var o := Vector3(v.x, 0, v.z); if v.y < -2.0: o += Vector3(sin(s), 0, cos(s)) * absf(v.y) * .8; v = o.limit_length(sp) + Vector3(0, 1.2, 0); q[7] = 1.0
		q[1] = v; if i < N: var st := clampf(v.length() * .020, 0.0, .9) * (1.0 - a); mm.set_instance_transform(i, Transform3D(Basis(v.normalized() * (1.0 + st) if v.length() > .1 else Vector3.RIGHT, Vector3.UP * sz, Vector3(0, 0, 1)), q[0])); mm.set_instance_custom_data(i, Color(a, q[4], sz, q[7])); i += 1
		var h := (1.0 - a) * (1.0 - a); sum += q[0] * h; hot += h
	mm.visible_instance_count = i; var fl := .82 + .12 * sin(clock * 31.0) + .10 * sin(clock * 47.0 + 1.0); lit_ = lerpf(lit_, clampf(hot / 12.0, 0.0, 1.3), 1.0 - exp(-dt * 12.0))
	if hot > .01: lamp.global_position = sum / hot + Vector3(0, 1.5, 0)
	lamp.light_energy = lit_ * fl * 9.0; if struck != Vector3.INF: lamp2.global_position = struck + Vector3(0, 2.2, 0)
	lamp2.light_energy = (lit_ * fl * 6.0) if on else lerpf(lamp2.light_energy, 0.0, 1.0 - exp(-dt * 5.0))

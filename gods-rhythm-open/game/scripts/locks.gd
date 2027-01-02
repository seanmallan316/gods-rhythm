class_name Locks extends MultiMeshInstance3D
## Asa's hair and clothes in the wind of his own speed: tells every cloth and hair of his which way the air streams past him and how hard, and lets loose curls whip about his head.
var body: Body; var h: Player; var extra := Vector3.ZERO; var w := 0.0; var dir := Vector3(0, 1, 0); var clock := 0.0; var R := []; var mat: ShaderMaterial; var bn := -1
func _init(p: Player) -> void: h = p; body = p.body
func _ready() -> void:
	top_level = true; physics_interpolation_mode = Node.PHYSICS_INTERPOLATION_MODE_OFF; R = JSON.parse_string(FileAccess.get_file_as_string("res://people/asa_hair.json")); bn = body.sk.find_bone("Head"); var q := MultiMesh.new(); q.transform_format = MultiMesh.TRANSFORM_3D; q.use_colors = true; q.mesh = Special.grid(9, 1); q.instance_count = R.size(); mat = Kit.sm("locks"); material_override = mat; multimesh = q; cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF; custom_aabb = AABB(Vector3.ONE * -60, Vector3.ONE * 120); visible = false
	for i in R.size(): var v: Array = R[i]; var n := Vector3(v[3], v[4], v[5]).normalized(); var x := n.cross(Vector3(.3, .2, .9)).normalized(); q.set_instance_transform(i, Transform3D(Basis(x, n, x.cross(n)), Vector3(v[0], v[1], v[2]))); q.set_instance_color(i, Color(v[6], v[7], v[8]))
func _process(dt: float) -> void:
	var v := h.velocity; if h.st == "glide": v = h.velocity
	if h.boat and "v" in h.boat: v = Vector3(sin(h.face), 0, cos(h.face)) * h.boat.v
	elif h.mount: v = Vector3(sin(h.face), 0, cos(h.face)) * h.spd
	var sp := v.length() if not Game.inside and h.st != "swim" else 0.0; var st_: float = Game.sky.storm if Game.sky and not Game.inside else 0.0; var to := maxf(maxf(smoothstep(5.5, 27.0, sp), st_ * .30), minf(1.0, extra.length())); w = lerpf(w, to, 1.0 - exp(-dt * (5.0 if to > w else 2.6))); if h.skyf > .3: w = maxf(w, .55 * h.skyf)
	var air := (-v / maxf(sp, .1)) * smoothstep(2.0, 9.0, sp) + Vector3(.9, .1, .4) * st_ * .5 + extra * 2.0; if air.length() > .05: dir = dir.slerp(air.normalized(), 1.0 - exp(-dt * 9.0)).normalized() if dir.dot(air.normalized()) > -.98 else air.normalized()
	clock += dt * (.45 + .75 * w); var o := h.get_global_transform_interpolated().origin; var A := Vector4(dir.x, dir.y, dir.z, w if w > .012 else 0.0); var B := Vector4(o.x, o.y, o.z, clock)
	for m in body.mats: m.set_shader_parameter("gale_", A); m.set_shader_parameter("gale_o", B)
	visible = w > .03 and body.is_visible_in_tree() and not h.cam.global_position.distance_to(o) > 40.0
	if visible: mat.set_shader_parameter("gale_", A); mat.set_shader_parameter("gale_o", B); global_transform = body.sk.get_global_transform_interpolated() * h.cape.bone(bn)

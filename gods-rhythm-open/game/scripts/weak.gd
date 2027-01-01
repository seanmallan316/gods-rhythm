class_name Weak extends Node3D
## A weak spot one can see: a jagged crack full of light (or a beating heart), faint while it is guarded, blazing while it lies open
var crack: MeshInstance3D; var halo: MeshInstance3D; var mat: StandardMaterial3D; var hm: ShaderMaterial; var lamp := OmniLight3D.new(); var hue := Color(1, .62, .18); var on := 0.0; var on_to := 0.0; var low := .16; var t := randf() * 9.0; var size := 1.0
static func make(hue_: Color, tall: float, heart := false) -> Weak:
	var w := Weak.new(); w.hue = hue_; w.size = tall; var s := ImmediateMesh.new(); w.mat = StandardMaterial3D.new(); w.mat.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED; w.mat.cull_mode = BaseMaterial3D.CULL_DISABLED; w.mat.emission_enabled = true; w.mat.albedo_color = hue_
	s.surface_begin(Mesh.PRIMITIVE_TRIANGLES, w.mat); var r := RandomNumberGenerator.new(); r.seed = 7
	if heart: # a small star of light with a few points
		for i in 10: var a := i * TAU / 10.0; var b := (i + 1) * TAU / 10.0; var ra := tall * (.5 if i % 2 == 0 else .24); var rb := tall * (.24 if i % 2 == 0 else .5); s.surface_add_vertex(Vector3.ZERO); s.surface_add_vertex(Vector3(sin(a) * ra, cos(a) * ra, 0)); s.surface_add_vertex(Vector3(sin(b) * rb, cos(b) * rb, 0))
	else:
		for g in [[0.0, .5, -.5, 1.0, 0.0], [.02, .18, -.06, .55, .5], [-.02, .02, -.24, .5, -.55], [.01, -.12, -.34, .4, .45]]: # the long one and three that branch off
			var n := 7; var px: float = g[0] * tall; var py: float = g[1] * tall; var pw := 0.0
			for i in range(1, n + 1):
				var u := float(i) / n; var x: float = (float(g[0]) + float(g[4]) * u * .5) * tall + r.randf_range(-.055, .055) * tall * float(i < n); var y: float = lerpf(g[1], g[2], u) * tall; var w2: float = .055 * tall * float(g[3]) * sin(u * PI) * r.randf_range(.7, 1.3); for v in [[px - pw, py], [px + pw, py], [x + w2, y], [px - pw, py], [x + w2, y], [x - w2, y]]: s.surface_add_vertex(Vector3(v[0], v[1], 0));
				px = x; py = y; pw = w2
	s.surface_end(); w.crack = MeshInstance3D.new(); w.crack.mesh = s; w.crack.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF; w.add_child(w.crack)
	w.halo = MeshInstance3D.new(); var q := QuadMesh.new(); q.size = Vector2.ONE * tall * 1.5; w.halo.mesh = q; w.hm = Kit.sm("orb"); w.hm.set_shader_parameter("hue", hue_); w.halo.material_override = w.hm; w.halo.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF; w.add_child(w.halo); w.lamp.light_color = hue_; w.lamp.omni_range = tall * 5.0; w.lamp.shadow_enabled = false; w.add_child(w.lamp); w.top_level = true; w.physics_interpolation_mode = Node.PHYSICS_INTERPOLATION_MODE_OFF; return w
func _process(dt: float) -> void:
	t += dt; on = lerpf(on, on_to, 1.0 - exp(-dt * 7.0)); var k := maxf(low * (.7 + .3 * sin(t * 2.2)), on * (.82 + .18 * sin(t * 11.0))); mat.albedo_color = Color(hue.r * (.35 + 2.6 * k), hue.g * (.35 + 2.3 * k), hue.b * (.35 + 1.8 * k)); crack.visible = k > .02; crack.scale = Vector3.ONE * (.8 + .35 * on); halo.visible = on > .05; lamp.light_energy = 3.2 * on

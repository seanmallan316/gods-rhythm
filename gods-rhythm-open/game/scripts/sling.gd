class_name Sling extends Node3D
## two thongs and a pouch, whirled above his head; at the end of the second turn one thong is let go
var tm := 0.0; var f: Node3D; var cords := []; var gone := false; const T := .34
func _ready() -> void:
	var c := CylinderMesh.new(); c.top_radius = .011; c.bottom_radius = .011; c.height = 1.0; c.radial_segments = 5; var m := StandardMaterial3D.new(); m.albedo_color = Color(.36, .21, .11); m.roughness = 1.0
	for k in 2: var i := MeshInstance3D.new(); i.mesh = c; i.material_override = m; add_child(i); cords.append(i)
	var p := MeshInstance3D.new(); var s := SphereMesh.new(); s.radius = .065; s.height = .09; p.mesh = s; p.material_override = m; add_child(p); cords.append(p); step_(0.0)
func line(i: MeshInstance3D, a: Vector3, b: Vector3) -> void: var d := b - a; var y := d.normalized(); var x := y.cross(Vector3(.3, .1, .9)).normalized(); i.global_transform = Transform3D(Basis(x, d, x.cross(y)), (a + b) * .5)
func step_(dt: float) -> void:
	tm += dt; var h: Player = Game.hero; var a: Vector3 = h.body.hand.global_position; var u := minf(tm / T, 1.0); var g: float = -h.face + PI * .5 - TAU * 2.0 * (1.0 - u) * (1.0 - .35 * (1.0 - u)); var o := Vector3(cos(g), .22 * (1.0 - u), sin(g)); var r := .72; var top := a.lerp(h.global_position + Vector3(0, 1.95, 0), .5); var q := top + o * r + Vector3(0, .12, 0)
	if not gone: line(cords[0], a, q); line(cords[1], a + Vector3(0, .03, 0), q + Vector3(0, .03, 0)); cords[2].global_position = q
	else: var w := clampf((tm - T) / .22, 0, 1); line(cords[0], a, a + (o * .9 + Vector3(0, -w * 1.1, 0)).normalized() * r); cords[1].visible = false; cords[2].visible = false
	if tm >= T and not gone: gone = true; Game.loose(q, f)
	if tm > T + .24: queue_free()
func _process(dt: float) -> void: step_(dt)

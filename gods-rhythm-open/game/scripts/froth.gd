class_name Froth extends MeshInstance3D
## The foam along the Moralith: one ribbon on each side of his body, where his back goes through the sea, and the wake behind his tail. One mesh, one draw call; every frame only 84 places are told.
const N := 84; const BODY := 64; var st := PackedVector4Array(); var m: ShaderMaterial; var was := PackedVector3Array()
func _ready() -> void:
	var v := PackedVector3Array(); var ix := PackedInt32Array(); const A := 6
	for s in [-1.0, 1.0]:
		var b := v.size(); for i in N: for k in A: v.append(Vector3(i, pow(k / float(A - 1), 1.4), s))
		for i in N - 1: for k in A - 1: var q := b + i * A + k; ix.append_array([q, q + 1, q + A, q + 1, q + A + 1, q + A])
	var a := []; a.resize(Mesh.ARRAY_MAX); a[Mesh.ARRAY_VERTEX] = v; a[Mesh.ARRAY_INDEX] = ix; var me := ArrayMesh.new(); me.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES, a); mesh = me; m = Kit.sm("froth"); material_override = m; custom_aabb = AABB(Vector3(-400, -40, -400), Vector3(800, 90, 800)); cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF; physics_interpolation_mode = Node.PHYSICS_INTERPOLATION_MODE_OFF; top_level = true; st.resize(N)
func lie(u: Serpent, dt: float) -> void:
	global_position = u.front(); var sp := clampf(u.speed / 14.0, 0.0, 1.2); var fresh := was.size() != u.pts.size(); if fresh: was = u.pts.duplicate()
	for i in BODY:
		var j := mini(i, u.M - 1); var p := u.pts[j]; var g: Array = u.girth(j); var y := u.swell(p); var mid: float = p.y + (float(g[1]) - float(g[2])) * .5 * u.size; var half: float = (float(g[1]) + float(g[2])) * .5 * u.size; var q := (y - mid) / half; var wide := float(g[0]) * u.size * sqrt(maxf(0.0, 1.0 - q * q)); var on := smoothstep(1.25, .85, absf(q)) if q > 0.0 else smoothstep(1.05, .80, absf(q))
		var side := absf((p - was[j]).dot(u.left[j])) / maxf(dt, .001); var to := on * clampf(.34 + side * .22 + sp * .45 + absf((p.y - was[j].y) / maxf(dt, .001)) * .12, 0.0, 1.25); var h := st[i].w
		st[i] = Vector4(p.x, p.z, maxf(wide, .25), lerpf(h, to, 1.0 - exp(-dt * (7.0 if to > h else 1.1))) if not fresh else to)
	var tail := u.end - (u.long_ - u.rise); var open_ := st[BODY - 1].w
	for i in N - BODY: # where he has been
		var l := tail - i * 2.6; var p := u.on_path(maxf(l, 0.0)); var away := i * 2.6; var on := (smoothstep(-3.2, -1.2, p.y) if l > 0.0 else 0.0) * sp * exp(-away * .035) * (1.0 if u.sunk < .2 else 0.0); st[BODY + i] = Vector4(p.x, p.z, -(1.1 + away * .20), lerpf(st[BODY + i].w, on, 1.0 - exp(-dt * 2.5)))
	was = u.pts.duplicate(); m.set_shader_parameter("st", st); m.set_shader_parameter("clk", Game.sea.clk)

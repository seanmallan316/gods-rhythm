class_name Talons extends Node3D
## The feet of an eagle for the Umbralith's hind legs: three long toes forward, one behind with the longest claw of all, three joints each, plated above, and every claw a hook.
## As with an eagle the toes do everything by themselves: flat and spread to stand on, hanging half closed in flight, flung wide open before they strike, and then shut in the blink of an eye, claws of front and back past one another, and they do not let go.
## c: below 0 open, 0 standing, about .5 at rest in the air, 1.2 clenched
const TOES := [[-.60, [.046, .040, .031], .056, 1.0], [.0, [.053, .046, .035], .058, 1.08], [.60, [.046, .040, .031], .056, 1.0], [PI, [.040, .034, .0], .074, 1.12]]
const OPEN := [-.62, -.12, .0, -.30]; const FLAT := [-.05, .30, .35, -.35]; const SHUT := [.78, 1.24, 1.16, .50]; const QUICK := [26.0, 34.0, 23.0, 30.0]
var bones := MultiMesh.new(); var hooks := MultiMesh.new(); var st := {}
func _init() -> void:
	for q in [[bones, toe_mesh(), 24], [hooks, claw_mesh(), 8]]:
		var m: MultiMesh = q[0]; m.transform_format = MultiMesh.TRANSFORM_3D; m.mesh = q[1]; m.instance_count = q[2]; var i := MultiMeshInstance3D.new(); i.multimesh = m; var s := Kit.sm("talon"); s.set_shader_parameter("claw", 1.0 if m == hooks else 0.0); i.material_override = s; i.custom_aabb = AABB(Vector3(-3, -3, -3), Vector3(6, 6, 6)); add_child(i)
static func loft(rings: Array, sides: int) -> Mesh: # rings: [middle, x axis, y axis]
	var s := SurfaceTool.new(); s.begin(Mesh.PRIMITIVE_TRIANGLES); s.set_smooth_group(0)
	for i in rings.size(): for k in sides: var a := TAU * k / sides; s.set_uv(Vector2(float(k) / sides, float(i) / (rings.size() - 1))); s.add_vertex(rings[i][0] + rings[i][1] * cos(a) + rings[i][2] * sin(a) * (1.0 if sin(a) > 0.0 else .82))
	for i in rings.size() - 1: for k in sides: var a := i * sides + k; var b := i * sides + (k + 1) % sides; s.add_index(a); s.add_index(b); s.add_index(a + sides); s.add_index(b); s.add_index(b + sides); s.add_index(a + sides)
	s.generate_normals(); return s.commit()
static func toe_mesh() -> Mesh:
	var R := []; var n := 17
	for i in n: var t := i / float(n - 1); var cap := sqrt(maxf(0.0, 1.0 - pow(absf(t * 2.0 - 1.0), 7.0))) + .02; var kn := .74 + .46 * pow(absf(t * 2.0 - 1.0), 2.6); var pl := fposmod(t * 5.0, 1.0); var z := lerpf(-.14, 1.14, t); R.append([Vector3(0, .0, z), Vector3(kn * cap, 0, 0), Vector3(0, kn * cap * (.92 + .20 * pl), 0)])
	return loft(R, 12)
static func claw_mesh() -> Mesh: # a hook: thick at the root, round on its back, hollow beneath
	var R := []; var n := 13; var p := Vector3(0, 0, -.06); var a := -.16
	for i in n: var t := i / float(n - 1); var d := Vector3(0, -sin(a), cos(a)); var w := (1.0 - pow(t, 1.35)) * .175 + .004; R.append([p, Vector3(w * .78, 0, 0), Vector3(0, cos(a), sin(a)) * w * 1.18]); p += d * (1.10 / (n - 1)); a += 1.75 / (n - 1)
	return loft(R, 10)
func put(l: String, g: Transform3D, c: float, dt: float) -> void:
	var o := 0 if l == "HL" else 1; var b := g.basis.orthonormalized(); var ball := g.origin + b * Vector3(0, -.092, .012); var A := g.origin + b * Vector3(0, -.024, -.019); var ax := ball - A; var z := ax.normalized(); var x := b.x
	bones.set_instance_transform(o * 12, Transform3D(Basis(x * .0300, z.cross(x) * .0300, ax), A)); var bi := o * 12 + 1
	for i in 4:
		var T: Array = TOES[i]; var key := l + str(i); var k := lerpf(float(st.get(key, c)), c, 1.0 - exp(-dt * QUICK[i])); st[key] = k; var wide := 1.0 + .38 * clampf(-k * 2.0, 0.0, 1.0) - .50 * clampf(k, 0.0, 1.0); var yaw: float = T[0] * (wide if i != 3 else 1.0); var q := b * Basis(Vector3.UP, yaw); var ang := 0.0; var p := ball + q * Vector3(0, -.002, .016); var th: float = .0112 * T[3]
		for e in 4:
			var to: float = lerpf(FLAT[e], OPEN[e], clampf(-k * 2.0, 0.0, 1.0)) if k < 0.0 else lerpf(FLAT[e], SHUT[e], clampf(k / 1.2, 0.0, 1.08)); ang += to; var d := q * Vector3(0, -sin(ang), cos(ang)); var up := q * Vector3(0, cos(ang), sin(ang))
			if e < 3:
				var L: float = T[1][e]; if L <= 0.0: ang += .25 * clampf(k, 0.0, 1.0); continue
				if bi < bones.instance_count: bones.set_instance_transform(bi, Transform3D(Basis(q.x * th, up * th, d * L), p))
				bi += 1; p += d * L; th *= .90
			else: var L2: float = T[2]; hooks.set_instance_transform(o * 4 + i, Transform3D(Basis(q.x * L2, up * L2, d * L2), p))
## where what he has seized lies
static func palm(u: Umbral, l: String) -> Vector3: return u.at(l + "c", Vector3(0, -.150, .030))

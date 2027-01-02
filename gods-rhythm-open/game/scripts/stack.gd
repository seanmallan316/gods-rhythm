class_name Stack extends Node3D
## Barrels laid up in a heap on a slope, three, two and one, chocked with a stone. One blow, one stone from the sling, one body thrown against them, and the whole heap goes thundering down the hill and takes with it whoever stands in the way.
var L: Array[Thing] = []; var down := Vector3.BACK; var loose := false; var t := 0.0; static var S := []
static func make(p: Vector3, d: Vector3) -> Stack:
	var s := Stack.new(); s.position = p; s.down = d.normalized(); return s
func _ready() -> void:
	var side := Vector3(down.z, 0, -down.x); var y := atan2(side.x, side.z); var i := 0
	for row in 3:
		for k in 3 - row:
			var o := down * ((k - (2 - row) * .5) * .87) ; var q := global_position + o; var b := Thing.make("barrel", Vector3.ZERO); add_child(b); b.top_level = true; var g := World.h(global_position.x + o.x, global_position.z + o.z)
			b.global_transform = Transform3D(Basis(Vector3.UP, y) * Basis(Vector3.RIGHT, PI / 2), Vector3(q.x, (g if row == 0 else global_position.y) + .43 + row * .745, q.z)); b.freeze = true; b.stack = self; b.tough = 17.0; L.append(b); i += 1
	S.append(self)
func _exit_tree() -> void:
	S.erase(self); for b in L: if is_instance_valid(b): Game.things.erase(b)
func go(from: Vector3, hard: float) -> void:
	if loose: return
	loose = true; Snd.at("sfx_tree_land_1", global_position, 2, 1.25); Snd.at("sfx_crate_1", global_position, 3, .8); Game.fx.dust(global_position, 12); Game.fx.chips(global_position + Vector3(0, .6, 0), 10, Color(.5, .36, .24)); Game.shake(.4); Game.rumble(.8, .3); var n := 0
	for b in L:
		if not is_instance_valid(b): continue
		var d := b.global_position - from; d.y = 0; n += 1; b.freeze = false; b.sleeping = false; b.hush = .5; b.flung = 7.0; b.angular_damp = .15; b.linear_damp = .02; b.linear_velocity = down * randf_range(3.0, 5.5) + d.normalized() * hard * randf_range(.4, 1.0) + Vector3(0, randf_range(.5, 2.6), 0); b.angular_velocity = Vector3(down.z, 0, -down.x) * randf_range(5.0, 9.0)
func _physics_process(dt: float) -> void:
	if not loose: return
	t += dt; if t > .2 and fmod(t, .22) < dt: for b in L: if is_instance_valid(b) and b.linear_velocity.length() > 4.0 and b.global_position.y - World.h(b.global_position.x, b.global_position.z) < .7: Snd.at("sfx_bonk", b.global_position, -9 + minf(8.0, b.linear_velocity.length() * .5), randf_range(.5, .8)); Game.fx.dust(b.global_position - Vector3(0, .4, 0), 1)
	if t > 9.0: for b in L: if is_instance_valid(b) and b.angular_damp < 1.0: b.angular_damp = 1.2; b.tough = 0.0
## not in the middle of a tree
static func beside(p: Vector3, d: Vector3) -> Vector3:
	var side := Vector3(d.z, 0, -d.x); for k in [0.0, 3.5, -3.5, 6.0, -6.0, 9.0, -9.0]: var q := World.on(p.x + side.x * k, p.z + side.z * k); if Game.main.flora.trees(q, 3.6).is_empty() and Game.main.flora.trees(q + d * 4.0, 2.4).is_empty() and Game.main.places.clear(q.x, q.z, 1.6): return q
	return p
## good places for them: above a camp, where the slope leads to it
static func places(P) -> Array:
	var r := []
	for c in P.camps:
		if c[0] in ["maestro", "warden"]: continue
		var o: Vector3 = c[1]; var best := 2.0; var at := Vector3.INF
		for i in 20: for d in [15.0, 20.0]: var a := i * TAU / 20.0; var p := World.on(o.x + cos(a) * d, o.z + sin(a) * d); var up := p.y - o.y; if up > best and up < 9.0 and absf(World.h(p.x + 1.3, p.z) - World.h(p.x - 1.3, p.z)) + absf(World.h(p.x, p.z + 1.3) - World.h(p.x, p.z - 1.3)) < 2.0 and P.clear(p.x, p.z, 1.8) and not P.paved(p.x, p.z): best = up; at = p
		if at != Vector3.INF: r.append([at, Vector3(o.x - at.x, 0, o.z - at.z).normalized()])
	return r

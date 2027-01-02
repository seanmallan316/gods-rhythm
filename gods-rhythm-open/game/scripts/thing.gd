class_name Thing extends RigidBody3D
## Something that can be lifted, thrown, rolled, floated and broken.
const K := {"barrel": [.5, 14.0, 8.0, .8, "sfx_crate_1", Color(.72, .52, .36)], "crate": [.42, 12.0, 7.0, .9, "sfx_crate_2", Color(.74, .54, .36)], "pot": [.3, 4.0, 3.5, .35, "sfx_pot_1", Color(.88, .54, .36)], "pumpkin": [.32, 5.0, 6.0, .45, "sfx_bonk", Color(.95, .5, .16)], "stone": [.33, 16.0, 11.5, .7, "sfx_land_2", Color(.7, .68, .7)], "apple": [.12, .6, 9.0, .1, "sfx_step_grass_2", Color(.9, .25, .22)], "coconut": [.16, 1.2, 12.0, .15, "sfx_bonk", Color(.48, .32, .2)]}
var kind := ""; var heavy := .5; var flung := 0.0; var home := Vector3.ZERO; var hush := 0.0; var gone := false; var before := Vector3.ZERO; var life := 0.0; var stack = null; var tough := 0.0
static func make(k: String, p: Vector3) -> Thing:
	var t := Thing.new(); t.kind = k; t.heavy = K[k][3]; t.home = p; var m := Kit.node(k); t.add_child(m); var c := CollisionShape3D.new(); var s: Shape3D
	if k == "crate": s = BoxShape3D.new(); s.size = Vector3(.8, .8, .8)
	elif k == "barrel": s = CylinderShape3D.new(); s.radius = .42; s.height = .9
	else: s = SphereShape3D.new(); s.radius = K[k][0]
	c.shape = s; t.add_child(c); t.mass = K[k][1]; t.position = p + Vector3(0, K[k][0] + .02, 0); t.rotation.y = randf() * TAU; t.collision_layer = 2; t.collision_mask = 1 | 2 | 4 | 8; t.contact_monitor = true; t.max_contacts_reported = 2; t.angular_damp = 1.2; t.linear_damp = .1; var pm := PhysicsMaterial.new(); pm.friction = .8; pm.bounce = .12; t.physics_material_override = pm; t.can_sleep = true; return t
func _ready() -> void: Game.things.append(self); body_entered.connect(func(_b): knock(before.length())); sleeping = true
func food() -> int: return 2 if kind in ["apple", "coconut", "pumpkin"] else 0
func held(on: bool) -> void: freeze = on; collision_layer = 0 if on else 2; collision_mask = 0 if on else 1 | 2 | 4 | 8
func let_go(v: Vector3) -> void: held(false); linear_velocity = v; angular_velocity = Vector3(v.z, 0, -v.x) * .5; sleeping = false; hush = .1
func knock(v: float) -> void:
	if stack and not stack.loose:
		if v > 2.5: stack.go(Game.hero.global_position, minf(v, 9.0) * .6)
		return
	if gone or hush > 0 or v < 1.2: return
	hush = .12; if v > maxf(tough, K[kind][2]): smash(); return
	Snd.at(K[kind][4], global_position, -16 + minf(v, 10) * 1.2, randf_range(.9, 1.15)); if v > 4: Game.fx.dust(global_position - Vector3(0, K[kind][0], 0), 3)
func smash() -> void:
	gone = true; Game.fx.shatter(kind, global_transform, before if before.length() > linear_velocity.length() else linear_velocity); Game.fx.chips(global_position, 7, K[kind][5]); Game.fx.dust(global_position, 6); Snd.at({"pot": "sfx_pot_2", "pumpkin": "sfx_grass_cut_2", "apple": "sfx_grass_cut_1", "coconut": "sfx_crate_2", "stone": "sfx_land_2"}.get(kind, "sfx_crate_1"), global_position, 0); if kind in ["barrel", "crate", "pot"] and randf() < .75: Game.main.drop(global_position, "heart" if randf() < .22 else "gem")
	Game.things.erase(self); if Game.hero.carry == self: Game.hero.carry = null
	queue_free()
func _physics_process(dt: float) -> void:
	hush = maxf(0, hush - dt); before = linear_velocity; life += dt
	if freeze: return
	if flung > 0:
		flung -= dt
		for f in Game.foes:
			if is_instance_valid(f) and f.alive() and (f.global_position + Vector3(0, f.high * .5, 0)).distance_to(global_position) < f.rad + K[kind][0] + .45:
				f.hurt(1.0 + heavy * 3.0, global_position - linear_velocity, heavy > .5); Game.fx.hit(global_position, Color(1, .72, .32), 1.4); Game.stop(.08); flung = 0
				if K[kind][2] < 50: smash()
				else: linear_velocity *= -.3
				return
	if sleeping: return
	var s: float = Game.sea.height(global_position.x, global_position.z, Game.sky.storm); var d := s - global_position.y
	if d > -.1 and World.h(global_position.x, global_position.z) < s:
		if kind == "stone": apply_central_force(-linear_velocity * mass * 2)
		else: apply_central_force(Vector3(0, mass * clampf(9.8 + d * 26, 0, 30), 0) - linear_velocity * mass * 2.4); if absf(linear_velocity.y) > 3 and d < .3: Game.fx.splash(Vector3(global_position.x, s, global_position.z), .7); Snd.at("sfx_splash", global_position, -8)
	if global_position.y < World.h(global_position.x, global_position.z) - 3: global_position.y = World.h(global_position.x, global_position.z) + 1; linear_velocity = Vector3.ZERO

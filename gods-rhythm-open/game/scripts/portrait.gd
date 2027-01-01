class_name Portrait extends Control
## The round picture beside the words. Its mouth moves with the voice, it blinks, it nods a little.
# mouth x, y, half width, tilt; eyes; kind (0 shut lips, 1 painted open, 2 jaws): read from ui/medals.png by eye, in the 256 pixels of each picture
const MARKS := {"Rowan": [127, 140, 13, 0, 111, 109, 142, 109, 1], "Elsie": [117, 149, 14, -.03, 100, 121, 133, 121, 0], "Davin": [133, 151, 14, 0, 121, 121, 149, 121, 1], "Sir Alaric": [138, 136, 8, 0, 124, 108, 149, 109, 0], "The Guardian": [128, 129, 6, 0, 119, 108, 139, 108, 0], "Edran": [121, 139, 13, 0, 105, 110, 133, 110, 0], "Queen Morwenna": [128, 162, 13, 0, 110, 132, 145, 132, 0], "Brannoc": [134, 147, 14, -.06, 117, 115, 150, 114, 0], "Wenna": [128, 149, 9, 0, 111, 126, 147, 126, 0], "Asa": [132, 116, 9, 0, 115, 93, 147, 92, 0], "Marigold": [132, 140, 14, -.12, 113, 117, 145, 110, 0], "Old Teodor": [124, 114, 8, 0, 113, 91, 134, 90, 0], "Pip": [124, 149, 16, 0, 107, 115, 143, 115, 1], "Captain Isolde Brine": [128, 131, 11, 0, 110, 111, 138, 110, 0], "Bosun Tamsin": [133, 117, 16, 0, 117, 94, 145, 94, 1], "Wick": [139, 124, 9, 0, 121, 92, 147, 91, 0], "Oyo": [168, 140, 18, -.1, 136, 109, 193, 110, 1], "The Sea Elder": [129, 113, 8, 0, 0, 0, 0, 0, 0], "The Messenger": [127, 108, 8, 0, 114, 89, 140, 88, 0], "The Maestro": [131, 99, 8, 0, 0, 0, 0, 0, 0], "The Moralith": [158, 134, 24, .35, 0, 0, 0, 0, 2], "The Rimewing": [147, 117, 18, 0, 0, 0, 0, 0, 2], "Neve": [150, 134, 20, 0, 0, 0, 0, 0, 0], "Starlight Purr": [160, 152, 6, -.1, 124, 132, 176, 125, 0], "Edda the Miller": [147, 143, 10, 0, 133, 117, 155, 116, 0], "Bessa": [127, 149, 6, 0, 114, 127, 141, 127, 0], "Ilse the Healer": [122, 138, 10, 0, 104, 108, 140, 108, 0], "Old Harl": [129, 136, 10, 0, 119, 109, 140, 109, 0], "Brenna Bellringer": [126, 146, 10, 0, 106, 116, 140, 116, 0], "Corin the Trader": [128, 142, 8, 0, 117, 117, 139, 117, 0], "Wren the Mapmaker": [144, 147, 9, 0, 125, 117, 158, 117, 0], "Sigga of the Pass": [137, 129, 11, 0, 120, 103, 148, 103, 0], "Ser Darro": [120, 136, 8, 0, 110, 106, 132, 105, 0], "Hilde the Carpenter": [140, 144, 13, 0, 120, 113, 150, 115, 0], "Tove": [136, 145, 9, 0, 122, 116, 146, 117, 0], "Gorm": [129, 152, 9, 0, 119, 111, 140, 111, 0], "Quill the Lorekeeper": [124, 154, 10, 0, 115, 128, 137, 127, 0], "The First Singer": [148, 157, 6, 0, 0, 0, 0, 0, 0], "Nan Perrin": [128, 149, 13, 0, 105, 125, 137, 125, 0]}
var fresh := false; var ring := Vector2(512, 1024); var who := ""; var speaks := false; var tile := Rect2(); var at := Vector2.ZERO; var size_ := 1.0; var lean := 0.0; var clock := 0.0; var open := 0.0; var wide := 0.0; var blink := 0.0; var blinkt := 2.0; var tex: Texture2D; var seen := 0; var mt: ShaderMaterial
# those who have a head of their own are not painted: it is the same head, the same lips and the same clock as in the world behind
const MODEL := {"Asa": ["asa", "24538c"], "Marigold": ["marigold", "a8693c"], "Old Teodor": ["teodor", "5d7a52"], "Pip": ["pip", "b0682a"], "Captain Isolde Brine": ["captain", "3a5f86"], "Bosun Tamsin": ["tamsin", "7d4636"], "Wick": ["wick", "5f8fc4"], "Oyo": ["oyo", "5f95c4"], "The Sea Elder": ["elder", "1e6670"], "The Messenger": ["spirit", "b89a6a"], "The Maestro": ["maestro", "6a4a86"],
	"Edda the Miller": ["edda", "3f7ca6"], "Bessa": ["bessa", "b88a44"], "Ilse the Healer": ["ilse", "2e8a7a"], "Old Harl": ["harl", "2f5f8e"], "Brenna Bellringer": ["brenna", "a66a32"], "Corin the Trader": ["corin", "7e4270"], "Wren the Mapmaker": ["wren", "5a8a4a"], "Sigga of the Pass": ["sigga", "6a93b4"], "Ser Darro": ["darro", "8a3a3c"], "Hilde the Carpenter": ["hilde", "b88e36"], "Tove": ["tove", "8f7cb8"], "Gorm": ["gorm", "5f8f48"], "Quill the Lorekeeper": ["quill", "34467e"], "Nan Perrin": ["nan", "b07a36"],
	"Queen Morwenna": ["morwenna", "2b6694"], "Brannoc": ["brannoc", "24806f"], "Wenna": ["wenna", "2a7d80"], "Rowan": ["rowan", "4f7f3a"], "Elsie": ["elsie", "33819e"], "Davin": ["davin", "c08a48"], "Sir Alaric": ["alaric", "5d82a8"], "The Guardian": ["keeper", "4f8a48"], "Edran": ["edran", "b98a5e"]}
# those who are no people: kind, model, colour behind, how far turned, the middle of the picture (x ahead of the middle, in the model's own measure: y, z), how much of it is seen
const PET := {"Neve": ["beast", "neve", "2f7fae", .50, .46, .30, 1.06], "The Rimewing": ["beast", "rimewing", "4d6f9c", .55, .735, .12, .62], "Starlight Purr": ["beast", "purr", "5b3f8c", .42, 1.03, .16, 1.02], "Darach": ["beast", "darach", "4f7a3a", .95, .93, .68, .88],
	"The Moralith": ["dragon", "moralith", "1f5f66", .55, .50, .12, 1.00], "The Grey Warden": ["body", "warden", "7d4a2c", .35, .80, .10, .52], "The Lumari": ["fish", "lumari", "3a5fae", .75, .48, .30, 1.35]}
var pet: Node3D; var petm: Array = []; var pjaw := 0.0
func call_pet(n: String) -> void:
	if not vp: stage()
	if mine: mine.visible = false; mine.process_mode = Node.PROCESS_MODE_DISABLED; mine = null
	if pet: pet.queue_free(); pet = null
	var q: Array = PET[n]; petm = []; ml.set_shader_parameter("back", Color(q[2])); ml.set_shader_parameter("over", 1.0); var to := Vector3(0, q[4], q[5]); var ext: float = q[6]
	match q[0]:
		"beast": var b := Beast.make(q[1], 1.0); var k := b.size; to *= k; ext *= k; b.look = Vector2.ZERO; b.face = q[3]; pet = b
		"body": var b := Body.make(q[1], 2.0); b.solo = true; root.add_child(b); b.play("walk", 0.0); b.ap.advance(.2); to *= 2.0; ext *= 2.0; pet = b
		"dragon": pet = Node3D.new(); pet.add_child((load("res://people/moralith.glb") as PackedScene).instantiate()); petm = Moralith.skin(pet, 1.0)
		_:
			pet = (load("res://people/%s.glb" % q[1]) as PackedScene).instantiate(); var mi: MeshInstance3D = pet.find_children("*", "MeshInstance3D", true, false)[0]; var sm := Kit.sm("person"); sm.set_shader_parameter("tex", (mi.mesh.surface_get_material(0) as BaseMaterial3D).albedo_texture); mi.material_override = sm; var bb := mi.mesh.get_aabb(); to = bb.position + bb.size * Vector3(.5, q[4], .5 + q[5]); ext = bb.size.y * q[6]
	if not pet.get_parent(): root.add_child(pet)
	pet.rotation.y = q[3]; if pet is Beast: pet.pose(.016)
	var mid := Basis(Vector3.UP, q[3]) * to
	if pet is Beast or pet is Body: # the picture is taken of the head where it really is
		var hs: Skeleton3D = pet.get("sk"); var hb: int = hs.find_bone("head"); if hb < 0: hb = hs.find_bone("Head")
		var hp: Vector3 = pet.transform * ((pet.global_transform.affine_inverse() * hs.global_transform) * hs.get_bone_global_pose(hb).origin); if pet is Body: mid = hp + Basis(Vector3.UP, q[3]) * Vector3(0, .02, .10) * 2.0
	eyeoff = mid + Vector3(0, ext * .05, ext * .5 / tan(deg_to_rad(10.0))); cam.position = eyeoff; cam.rotation = Vector3.ZERO
func animal(dt: float) -> void:
	if pet is Beast: pet.says = speaks; pet.pose(dt)
	elif petm: pjaw = lerpf(pjaw, .06 + (Snd.mouth().x * .85 if speaks else 0.0), 1.0 - exp(-dt * 13.0)); clock += dt; for m in petm: m.set_shader_parameter("jaw", pjaw); m.set_shader_parameter("nod", Vector4(sin(clock * .53) * .02, sin(clock * .29) * .05, 0, 0)); m.set_shader_parameter("lidd", 0.0); m.set_shader_parameter("eyes", pjaw)
var vp: SubViewport; var root: Node3D; var cam: Camera3D; var cast := {}; var mine: Body = null; var ml: ShaderMaterial; var eyeoff := Vector3.ZERO
func stage() -> void:
	vp = SubViewport.new(); vp.size = Vector2i(320, 320); vp.own_world_3d = true; vp.transparent_bg = true; vp.msaa_3d = Viewport.MSAA_4X; vp.render_target_update_mode = SubViewport.UPDATE_DISABLED; vp.gui_disable_input = true; add_child(vp); root = Node3D.new(); vp.add_child(root)
	cam = Camera3D.new(); cam.fov = 20.0; cam.near = .05; cam.far = 30.0; root.add_child(cam); var l := DirectionalLight3D.new(); root.add_child(l); l.rotation = Vector3(-.62, .55, 0); l.shadow_enabled = false
	ml = ShaderMaterial.new(); ml.shader = load("res://shaders/portrait_live.gdshader"); ml.set_shader_parameter("medals", tex); ml.set_shader_parameter("whole", tex.get_size())
## the head comes on: as large as the painter made them, mouth and eyes always in the same place of the ring
func enter(n: String) -> void:
	if not vp: stage()
	if pet: pet.queue_free(); pet = null
	if PET.has(n): call_pet(n); return
	if mine: mine.visible = false; mine.process_mode = Node.PROCESS_MODE_DISABLED
	var m: String = MODEL[n][0]; ml.set_shader_parameter("back", Color(MODEL[n][1])); ml.set_shader_parameter("over", 0.0 if m in ["maestro", "harl"] else 1.0)
	if not cast.has(m):
		if cast.size() > 3: var old: String = cast.keys()[0]; cast[old].queue_free(); cast.erase(old)
		var b := Body.make(m, 1.7); b.solo = true; root.add_child(b); cast[m] = b; b.rotation.y = .38; b.play("idle", 0.0); b.ap.advance(.0)
	mine = cast[m]; mine.visible = true; mine.process_mode = Node.PROCESS_MODE_INHERIT; mine.position = Vector3.ZERO
	hold(1.0); cam.rotation = Vector3.ZERO
## whatever his body does, the head stays in the ring and looks past us at the words; what is left of the movement keeps him alive
func hold(q: float) -> void:
	var g := mine.global_transform.affine_inverse() * mine.sk.global_transform * mine.sk.get_bone_global_pose(mine.head) * mine.F0; var u := g.basis.x.length(); var ey: float = mine.fd.eyes[1]; var k := 256.0 / clampf(30.0 * 2.1 / maxf(ey, 1.3), 28.0, 34.0); var hh := ey * u * k; var z := g.basis.z
	var tw := .36 - atan2(z.x, z.z); mine.rotation.y = tw if q >= 1.0 else lerp_angle(mine.rotation.y, tw, q * .7)
	var mid := Basis(Vector3.UP, mine.rotation.y) * (g * Vector3(0, ey * .35, -1.2)); var to := mid + Vector3(0, hh * 7.0 / 256.0, hh * .5 / tan(deg_to_rad(10.0))); eyeoff = to if q >= 1.0 else eyeoff.lerp(to, q); cam.position = eyeoff
func _init(t: Texture2D) -> void: tex = t; mt = ShaderMaterial.new(); mt.shader = load("res://shaders/portrait.gdshader"); material = mt; mouse_filter = Control.MOUSE_FILTER_IGNORE; visible = false; mt.set_shader_parameter("whole", tex.get_size())
## asked for anew in every picture of the talk; if nobody asks, it is gone
func show_(n: String, r: Array, c: Vector2, s: float, l: float, sp: bool) -> void:
	if n != who: who = n; fresh = false; open = 0.0; tile = Rect2(r[0], r[1], r[2], r[3]); var k: Array = MARKS.get(n, [128, 128, 1, 0, 0, 0, 0, 0, 0]); mt.set_shader_parameter("org", tile.position); mt.set_shader_parameter("m", Vector4(k[0], k[1], k[2], k[3])); mt.set_shader_parameter("eyes", Vector4(k[4], k[5], k[6], k[7])); mt.set_shader_parameter("kind", k[8])
	if live() and (not fresh or (not pet if PET.has(n) else not mine or cast.get(MODEL[n][0]) != mine)): fresh = true; enter(n); ml.set_shader_parameter("org", ring)
	material = ml if live() else mt
	at = c; size_ = s; lean = l; speaks = sp and MARKS.has(n); seen = 3; visible = true; queue_redraw()
func _process(dt: float) -> void:
	seen -= 1
	if seen <= 0:
		visible = false; fresh = false; if vp: vp.render_target_update_mode = SubViewport.UPDATE_DISABLED
		if mine: mine.process_mode = Node.PROCESS_MODE_DISABLED
		return
	if vp: vp.render_target_update_mode = SubViewport.UPDATE_ALWAYS if live() else SubViewport.UPDATE_DISABLED
	if live():
		if pet: animal(dt)
		elif mine: hold(1.0 - exp(-dt * 7.0))
		var w := get_viewport().get_camera_3d(); if w: root.global_position = w.global_position - eyeoff # where the painted world thinks the eye is
		return
	clock += dt; var to := Snd.mouth() if speaks else Vector2.ZERO; open = lerpf(open, to.x, 1.0 - exp(-dt * 34.0)); wide = lerpf(wide, to.y, 1.0 - exp(-dt * 20.0)); blinkt -= dt; if blinkt < 0.0: blinkt = randf_range(1.8, 5.0); blink = 1.0
	blink = maxf(0.0, blink - dt * 5.5); mt.set_shader_parameter("open", open); mt.set_shader_parameter("wide", wide); mt.set_shader_parameter("blink", sin(blink * PI))
func live() -> bool: return MODEL.has(who) or PET.has(who)
func _draw() -> void:
	draw_set_transform(at, 0.0 if live() else lean + open * .03 * sin(clock * 3.0), Vector2.ONE * size_)
	if live() and vp: draw_texture_rect(vp.get_texture(), Rect2(-128, -128, 256, 256), false)
	else: draw_texture_rect_region(tex, Rect2(-tile.size * .5, tile.size), tile)

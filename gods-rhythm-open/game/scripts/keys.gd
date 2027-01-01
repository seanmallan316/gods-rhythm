class_name Keys
## Every way to play: keys and mouse, pads of both kinds, fingers.
const A := {"left": [KEY_A, KEY_LEFT], "right": [KEY_D, KEY_RIGHT], "up": [KEY_W, KEY_UP], "down": [KEY_S, KEY_DOWN], "jump": [KEY_SPACE], "roll": [KEY_CTRL, KEY_C], "sprint": [KEY_SHIFT], "use": [KEY_E], "attack": [KEY_J], "spark": [KEY_F], "helix": [KEY_Q], "lock": [KEY_TAB], "call": [KEY_H], "weapon": [KEY_R], "map": [KEY_M], "pause": [KEY_ESCAPE], "n0": [KEY_1, KEY_A], "n1": [KEY_2, KEY_T], "n2": [KEY_3, KEY_C], "n3": [KEY_4, KEY_G]}
const P := {"jump": [JOY_BUTTON_A], "roll": [JOY_BUTTON_B], "attack": [JOY_BUTTON_X], "use": [JOY_BUTTON_Y], "helix": [JOY_BUTTON_LEFT_SHOULDER], "spark": [JOY_BUTTON_RIGHT_SHOULDER], "sprint": [JOY_BUTTON_LEFT_STICK], "call": [JOY_BUTTON_DPAD_UP], "weapon": [JOY_BUTTON_DPAD_RIGHT], "map": [JOY_BUTTON_BACK], "pause": [JOY_BUTTON_START], "n0": [JOY_BUTTON_A], "n1": [JOY_BUTTON_B], "n2": [JOY_BUTTON_X], "n3": [JOY_BUTTON_Y]}
const LAB := {"jump": ["Space", "A", "B", "Jump"], "roll": ["Ctrl", "B", "A", "Roll"], "sprint": ["Shift", "L3", "L3", "Sprint"], "use": ["E", "Y", "X", "Use"], "attack": ["J or click", "X", "Y", "Strike"], "spark": ["F", "RB", "R", "Sling"], "helix": ["Q", "LB", "L", "Helix"], "lock": ["Tab", "LT", "ZL", "Look"], "call": ["H", "D-pad up", "D-pad up", "Darach"], "weapon": ["R", "D-pad right", "D-pad right", "Arms"], "map": ["M", "Back", "minus", "Map"]}
static var touch := {}; static var hits := {}; static var mode := "key"; static var stick := Vector2.ZERO; static var look := Vector2.ZERO; static var push := false
static func start() -> void:
	for k in A:
		if not InputMap.has_action(k): InputMap.add_action(k, .3)
		for c in A[k]: var e := InputEventKey.new(); e.physical_keycode = c; InputMap.action_add_event(k, e)
	for k in P: for c in P[k]: var e := InputEventJoypadButton.new(); e.button_index = c; e.device = -1; InputMap.action_add_event(k, e)
	for q in [["left", JOY_AXIS_LEFT_X, -1.0], ["right", JOY_AXIS_LEFT_X, 1.0], ["up", JOY_AXIS_LEFT_Y, -1.0], ["down", JOY_AXIS_LEFT_Y, 1.0], ["lock", JOY_AXIS_TRIGGER_LEFT, 1.0], ["sprint", JOY_AXIS_TRIGGER_RIGHT, 1.0]]: var e := InputEventJoypadMotion.new(); e.axis = q[1]; e.axis_value = q[2]; e.device = -1; InputMap.action_add_event(q[0], e)
	for q in [["m_up", JOY_BUTTON_DPAD_UP], ["m_down", JOY_BUTTON_DPAD_DOWN], ["m_left", JOY_BUTTON_DPAD_LEFT], ["m_right", JOY_BUTTON_DPAD_RIGHT]]: InputMap.add_action(q[0]); var e := InputEventJoypadButton.new(); e.button_index = q[1]; e.device = -1; InputMap.action_add_event(q[0], e)
	var m := InputEventMouseButton.new(); m.button_index = MOUSE_BUTTON_LEFT; InputMap.action_add_event("attack", m); m = InputEventMouseButton.new(); m.button_index = MOUSE_BUTTON_RIGHT; InputMap.action_add_event("spark", m)
	if OS.has_feature("mobile") or Shot.has("touch"): mode = "touch"
static func held(k: String) -> bool: return touch.get(k, false) or Input.is_action_pressed(k)
static func hit(k: String) -> bool:
	if hits.get(k, 0.0) > 0.0: return true
	return Input.is_action_just_pressed(k)
static func eat(k: String) -> void: hits.erase(k)
static func press(k: String) -> void: hits[k] = .12
static func fade(dt: float) -> void: for k in hits.keys(): hits[k] -= dt; if hits[k] <= 0: hits.erase(k)
static func move() -> Vector2: var v := Input.get_vector("left", "right", "up", "down", .18); return v if v.length() > stick.length() else stick
static func nintendo() -> bool: var n := Input.get_joy_name(0).to_lower(); return "nintendo" in n or "switch" in n or "pro controller" in n or "joy-con" in n or "mystiluck" in n
static func name_of(k: String) -> String: var L: Array = LAB.get(k, [k, k, k, k]); return L[0] if mode == "key" else L[3] if mode == "touch" else L[2] if nintendo() else L[1]
static func say(t: String) -> String:
	if mode == "touch": t = t.replace("Hold {helix}", "Tap the DNA button").replace("hold {helix}", "tap the DNA button")
	if mode == "touch": for k in LAB: t = t.replace("{%s}" % k, "the %s button" % LAB[k][3] if k != "sprint" else "a far push of the stick")
	if mode == "touch" and t.length() > 1:
		var p := t.split(". ")
		for i in p.size(): if p[i].length() > 1: p[i] = p[i][0].to_upper() + p[i].substr(1)
		t = ". ".join(p)
	for k in LAB: t = t.replace("{%s}" % k, name_of(k))
	return t

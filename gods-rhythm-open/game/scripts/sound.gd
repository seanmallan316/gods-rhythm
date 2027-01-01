extends Node
## Voices, steps, weather and song.
var pool: Array[AudioStreamPlayer] = []; var pool3: Array[AudioStreamPlayer3D] = []; var c := {}; var i := 0; var j := 0; var voice: AudioStreamPlayer; var amb := {}; var song := ""; var vol := {"music": .7, "sound": .9, "voice": 1.0}; var beat := 0.0; var roar := 0.0; var world := 1.0; var world_ := 1.0; var last := {}
var lips := {}; var lipb := PackedByteArray(); var lo := 0; var ln := 0; var vt := 0.0; var lem := []; var who := ""; var lag := 0.0; var hum := 0.0; var humt := 0.0 # what the mouth does in every line (tools/mouth.py)
func _ready() -> void:
	process_mode = Node.PROCESS_MODE_ALWAYS; lips = JSON.parse_string(FileAccess.get_file_as_string("res://people/mouths.json")); lipb = FileAccess.get_file_as_bytes("res://people/mouths.bin"); lag = late()
	for k in 18: var p := AudioStreamPlayer.new(); add_child(p); pool.append(p)
	for k in 14: var p := AudioStreamPlayer3D.new(); p.unit_size = 7; p.max_distance = 90; add_child(p); pool3.append(p)
	# music has a channel of its own: under water it comes through the water
	AudioServer.add_bus(); var b := AudioServer.bus_count - 1; AudioServer.set_bus_name(b, "Music"); AudioServer.set_bus_send(b, "Master"); low = AudioEffectLowPassFilter.new(); low.cutoff_hz = 20000.0; low.resonance = .62; low.db = AudioEffectFilter.FILTER_24DB; AudioServer.add_bus_effect(b, low); echo = AudioEffectReverb.new(); echo.room_size = .86; echo.damping = .78; echo.wet = 0.0; echo.dry = 1.0; AudioServer.add_bus_effect(b, echo); AudioServer.set_bus_effect_enabled(b, 0, false); AudioServer.set_bus_effect_enabled(b, 1, false); mbus = b
	voice = AudioStreamPlayer.new(); add_child(voice); for k in 3: var p := AudioStreamPlayer.new(); add_child(p); p.volume_db = -60; p.bus = "Music"; decks.append({"p": p, "n": "", "v": 0.0, "in": 2.0, "out": 2.0, "wait": false})
	abyss = AudioStreamPlayer.new(); abyss.volume_db = -60; add_child(abyss)
	for k in ["amb_ocean", "amb_wind_1", "amb_night", "amb_rain_1", "amb_deep", "amb_silence", "amb_waterfall_1", "amb_gulls_1", "amb_cave", "amb_organ", "amb_tornado", "amb_flight", "amb_boat", "amb_caer", "amb_ice_slide", "amb_rapids", "amb_crash", "amb_river"]: var p := AudioStreamPlayer.new(); p.volume_db = -60; add_child(p); amb[k] = [p, 0.0, 0.0]
func get_s(n: String) -> AudioStream:
	if not c.has(n): var f := "res://audio/sfx/%s.mp3" % n; c[n] = load(f) if ResourceLoader.exists(f) else null
	return c[n]
func play(n: String, db := 0.0, pitch := 1.0) -> void:
	var s := get_s(n); if s == null: return
	var now := Time.get_ticks_msec(); if now - last.get(n, 0) < 45: return
	last[n] = now; var p := pool[i]; i = (i + 1) % pool.size(); p.stream = s; p.volume_db = db + linear_to_db(vol.sound + .001); p.pitch_scale = pitch; p.play()
func at(n: String, pos: Vector3, db := 0.0, pitch := 1.0) -> void:
	var s := get_s(n); if s == null: return
	var p := pool3[j]; j = (j + 1) % pool3.size(); p.global_position = pos; p.stream = s; p.volume_db = db + 4 + linear_to_db(vol.sound + .001); p.pitch_scale = pitch; p.play()
## how much later than mixed the voice is heard. A phone does not tell (the driver says 0): two buffers and the way to the speaker. Headphones without a wire are later still.
func late() -> float:
	var l := AudioServer.get_output_latency()
	if OS.has_feature("android"):
		l = maxf(l, .070); var rt = Engine.get_singleton("AndroidRuntime") if Engine.has_singleton("AndroidRuntime") else null; var cx = rt.getApplicationContext() if rt else null; var am = cx.getSystemService("audio") if cx else null
		if am and am.isBluetoothA2dpOn(): l += .150
	return clampf(l, 0.0, .30)
func say(id: String) -> float:
	var f := "res://audio/voice/%s.mp3" % id; if not ResourceLoader.exists(f): return 0.0
	var e: Dictionary = lips.get(id, {}); lo = int(e.get("o", 0)); ln = int(e.get("n", 0)); vt = 0.0; lem = e.get("e", []); hum = 0.0; lag = late(); who = Game.story.lines[id][0] if Game.story and Game.story.lines.has(id) else ""; voice.stream = load(f); voice.volume_db = 2 + linear_to_db(vol.voice + .001); voice.play(); return voice.stream.get_length()
func hush() -> void: voice.stop(); hum = 0.0
func mumble(n: String, letters: int) -> void: who = n; hum = minf(6.0, letters * .055)
func talking(n: String) -> bool: return n != "" and n == who and (voice.playing or hum > 0.0)
## where in the line we are, as it is heard: a clock of our own that runs evenly, held to where the player says it is. (That alone jumps with every piece of sound that is mixed.)
func at_s() -> float: return maxf(0.0, vt)
func tick_voice(dt: float) -> void:
	if not voice.playing: return
	var p := voice.get_playback_position() + (0.0 if film_ else AudioServer.get_time_since_last_mix()) - (0.0 if film_ else lag); vt += dt; var d := p - vt; vt = p if absf(d) > .12 else vt + d * minf(1.0, dt * 6.0)
var film_ := OS.has_feature("movie")
## the mouth now: [jaw, wide, round, pressed], [lip under teeth, upper lip up, lower lip down, tongue]   (tools/mouth.py)
func shape() -> Array:
	if voice.playing and ln > 2:
		var x := at_s() * 60.0; var a := clampi(int(x), 0, ln - 2); var k := clampf(x - a, 0.0, 1.0); var o := lo + a * 8; var q := PackedFloat32Array(); q.resize(8); for i in 8: q[i] = lerpf(lipb[o + i], lipb[o + 8 + i], k) / 255.0
		return [Vector4(q[0], q[1], q[2], q[3]), Vector4(q[4], q[5], q[6], q[7])]
	if hum > 0.0: var z := humt * 6.2; return [Vector4(maxf(0.0, sin(z) * .45 + sin(z * .53 + 1.0) * .30) * smoothstep(0.0, .15, hum), maxf(0.0, sin(z * .71)) * .5, maxf(0.0, -sin(z * .71)) * .6, 0.0), Vector4(0, .15, .2, 0)]
	return [Vector4.ZERO, Vector4.ZERO]
## for beasts and for the small pictures: how far open, and how round (-1) or wide (1)
func mouth() -> Vector2: var q := shape(); var v: Vector4 = q[0]; return Vector2(v.x * (1.0 - v.w) * (1.0 - .7 * float(q[1].x)) * 1.15, v.y - v.z)
## the mood of the words he hears just now
func mood() -> String:
	if not voice.playing or lem.is_empty(): return "tender" if hum > 0.0 else ""
	var u := at_s() / maxf(voice.stream.get_length(), .1); var o := ""; for q in lem: if o == "" or q[0] <= u + .03: o = q[1]
	return o
func level() -> float: return mouth().x
func note(k: int) -> void: play("sfx_note_1", -2, [1.0, 1.189, 1.335, 1.498][k])
func thunder() -> void: play("sfx_thunder_far_%d" % (1 + randi() % 7), 0)
## three players take turns, so that one piece can fade while the next comes in; who returns to a place soon hears its music go on where it was
var decks := []; var kept := {}; var turns: Dictionary = {}; var hushed := 1.0; var hush_ := 1.0
func deck(n: String): for d in decks: if d.n == n and n: return d
func music(n: String, fin := 2.5, fout := 2.5) -> void:
	if n == song: return
	for d in decks: if d.n == song: d.out = fout
	song = n; if Shot.has("play"): print("MUSIC -> ", n)
	if n == "": return
	var d = deck(n); if d == null: d = decks[0]; for e in decks: if e.v < d.v or e.n == "" and d.n != "": d = e
	d["in"] = fin; if d.n == n: return
	if d.n and d.p.playing: kept[d.n] = [d.p.get_playback_position(), Time.get_ticks_msec()]
	d.p.stop(); d.n = n; d.v = 0.0; d.wait = true; ResourceLoader.load_threaded_request("res://audio/music/%s.ogg" % n)
func goes_back(n: String) -> float:
	if turns.is_empty(): turns = JSON.parse_string(FileAccess.get_file_as_string("res://audio/music/score.json"))
	return turns.get(n, {}).get("loop", 0.0)
func begin(d: Dictionary) -> void:
	var f := "res://audio/music/%s.ogg" % d.n; var r := ResourceLoader.load_threaded_get_status(f); if r == ResourceLoader.THREAD_LOAD_IN_PROGRESS: return
	d.wait = false; var s: AudioStreamOggVorbis = ResourceLoader.load_threaded_get(f) if r == ResourceLoader.THREAD_LOAD_LOADED else load(f); 	s.loop = true; s.loop_offset = goes_back(d.n); d.p.stream = s; var k: Array = kept.get(d.n, []); var again: bool = k.size() == 2 and Time.get_ticks_msec() - k[1] < 240000 and d.n not in Score.FIGHTS; d.p.volume_db = -60; d.p.play(k[0] if again else 0.0)
func bed(d: Dictionary) -> void: for k in amb: amb[k][1] = d.get(k, 0.0)
## how deep his ears are. Just below the waves the music sounds dull and far; the deeper, the softer, until it is still. Out of that stillness the song of the deep begins
const HUSH := 13.0
var low: AudioEffectLowPassFilter; var echo: AudioEffectReverb; var mbus := 0; var abyss: AudioStreamPlayer; var deep := 0.0; var wetk := 0.0; var abyssk := 0.0; var called := false
func ears() -> float:
	var h: Player = Game.hero; if h == null or not is_instance_valid(h) or Game.main == null or Game.main.sunk or Game.inside or h.boat: return 0.0
	return maxf(0.0, Game.sea_at(h.global_position) - h.global_position.y - 1.25) if h.st in ["swim", "dive"] or h.global_position.y < -2.0 else 0.0
func waters(dt: float) -> float:
	var d := ears(); deep = lerpf(deep, d, 1.0 - exp(-dt * 3.0)); var wk := smoothstep(.05, .7, deep)
	if absf(wk - wetk) > .001 or wk > .001:
		wetk = wk; var on := wk > .01; if on != AudioServer.is_bus_effect_enabled(mbus, 0): AudioServer.set_bus_effect_enabled(mbus, 0, on); AudioServer.set_bus_effect_enabled(mbus, 1, on)
		low.cutoff_hz = exp(lerpf(log(18000.0), log(lerpf(950.0, 260.0, smoothstep(.5, HUSH, deep))), wk)); echo.wet = .34 * wk; echo.dry = 1.0 - .25 * wk
	called = deep > HUSH - (3.5 if called else 0.0); abyssk = move_toward(abyssk, 1.0 if called else 0.0, dt / (5.0 if called else 2.6))
	if abyssk > .001 and not abyss.playing and ResourceLoader.exists("res://audio/music/deep.ogg"): abyss.stream = load("res://audio/music/deep.ogg"); abyss.stream.loop = true; abyss.stream.loop_offset = goes_back("deep"); abyss.play()
	elif abyssk <= .001 and abyss.playing: abyss.stop()
	if abyss.playing: abyss.volume_db = linear_to_db(vol.music * (.6 if voice.playing else 1.0) * .72 * abyssk * abyssk + .0002)
	return 1.0 - smoothstep(.0, HUSH, deep) if deep < HUSH else 0.0
func _process(dt: float) -> void:
	tick_voice(dt / maxf(.01, Engine.time_scale)); hum = maxf(0.0, hum - dt); humt += dt; var heard := waters(dt)
	hush_ = move_toward(hush_, hushed, dt * .8); world_ = move_toward(world_, world, dt * .7)
	for d in decks:
		if d.wait: begin(d); continue
		if d.n == "": continue
		var here: bool = d.n == song; d.v = move_toward(d.v, 1.0 if here else 0.0, dt / maxf(.05, d["in"] if here else d.out)); var a: float = sin(d.v * PI * .5)
		d.p.volume_db = linear_to_db(vol.music * (.62 if voice.playing else 1.0) * .80 * heard * hush_ * a + .0002)
		if not here and d.v <= 0.0: kept[d.n] = [d.p.get_playback_position(), Time.get_ticks_msec()]; d.p.stop(); d.n = ""
	var lead_ = deck(song); beat = fmod(lead_.p.get_playback_position() * 1.6, 1.0) if lead_ and lead_.p.playing else 0.0
	for k in amb:
		var q: Array = amb[k]; q[2] = move_toward(q[2], q[1], dt * .5); if q[2] > .01 and not q[0].playing: q[0].stream = get_s(k); if q[0].stream: q[0].stream.loop = true; q[0].play()
		if q[2] <= .01 and q[0].playing: q[0].stop()
		q[0].volume_db = linear_to_db(q[2] * vol.sound * .7 * world_ + .0002)

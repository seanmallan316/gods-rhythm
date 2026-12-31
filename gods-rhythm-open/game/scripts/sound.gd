extends Node
## Voices, steps, weather and song.
var pool: Array[AudioStreamPlayer] = []; var pool3: Array[AudioStreamPlayer3D] = []; var c := {}; var i := 0; var j := 0; var voice: AudioStreamPlayer; var mus: Array[AudioStreamPlayer] = []; var amb := {}; var song := ""; var vol := {"music": .7, "sound": .9, "voice": 1.0}; var beat := 0.0; var roar := 0.0; var last := {}
var lips := {}; var lm := PackedByteArray(); var lem := []; var who := ""; var lag := 0.0; var hum := 0.0; var humt := 0.0 # what the mouth does in every line (tools/mouth.py)
func _ready() -> void:
	process_mode = Node.PROCESS_MODE_ALWAYS; lips = JSON.parse_string(FileAccess.get_file_as_string("res://people/mouths.json")); lag = clampf(AudioServer.get_output_latency(), 0.0, .25)
	for k in 18: var p := AudioStreamPlayer.new(); add_child(p); pool.append(p)
	for k in 14: var p := AudioStreamPlayer3D.new(); p.unit_size = 7; p.max_distance = 90; add_child(p); pool3.append(p)
	voice = AudioStreamPlayer.new(); add_child(voice); for k in 2: var p := AudioStreamPlayer.new(); add_child(p); mus.append(p); p.volume_db = -60
	for k in ["amb_ocean", "amb_wind_1", "amb_night", "amb_rain_1", "amb_deep", "amb_silence", "amb_waterfall_1", "amb_gulls_1", "amb_cave", "amb_organ", "amb_tornado", "amb_flight", "amb_boat", "amb_caer"]: var p := AudioStreamPlayer.new(); p.volume_db = -60; add_child(p); amb[k] = [p, 0.0, 0.0]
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
func say(id: String) -> float:
	var f := "res://audio/voice/%s.mp3" % id; if not ResourceLoader.exists(f): return 0.0
	var e: Dictionary = lips.get(id, {}); lm = Marshalls.base64_to_raw(e.m) if e else PackedByteArray(); lem = e.get("e", []); hum = 0.0; who = Game.story.lines[id][0] if Game.story and Game.story.lines.has(id) else ""; voice.stream = load(f); voice.volume_db = 2 + linear_to_db(vol.voice + .001); voice.play(); return voice.stream.get_length()
func hush() -> void: voice.stop(); hum = 0.0
func mumble(n: String, letters: int) -> void: who = n; hum = minf(6.0, letters * .055)
func talking(n: String) -> bool: return n != "" and n == who and (voice.playing or hum > 0.0)
func at_s() -> float: return maxf(0.0, voice.get_playback_position() + AudioServer.get_time_since_last_mix() - lag)
## how far the speaker's mouth is open now, 0 to 1, and how round (-1) or wide (1)
func mouth() -> Vector2:
	if voice.playing and lm.size() > 4: var x := at_s() * 30.0; var a := clampi(int(x), 0, lm.size() / 2 - 2); var k := clampf(x - a, 0.0, 1.0); return Vector2(lerpf(lm[a * 2], lm[a * 2 + 2], k) / 255.0, lerpf(lm[a * 2 + 1], lm[a * 2 + 3], k) / 127.5 - 1.0)
	if hum > 0.0: var z := humt * 6.2; return Vector2(maxf(0.0, sin(z) * .55 + sin(z * .53 + 1.0) * .35) * smoothstep(0.0, .15, hum), sin(z * .71) * .6)
	return Vector2.ZERO
## the mood of the words he hears just now
func mood() -> String:
	if not voice.playing or lem.is_empty(): return "tender" if hum > 0.0 else ""
	var u := at_s() / maxf(voice.stream.get_length(), .1); var o := ""; for q in lem: if o == "" or q[0] <= u + .03: o = q[1]
	return o
func level() -> float: return mouth().x
func note(k: int) -> void: play("sfx_note_1", -2, [1.0, 1.189, 1.335, 1.498][k])
func thunder() -> void: play("sfx_thunder_far_%d" % (1 + randi() % 7), 0)
func music(n: String) -> void:
	if n == song: return
	song = n; mus.reverse(); if n: mus[0].stream = load("res://audio/music/%s.mp3" % n); (mus[0].stream as AudioStreamMP3).loop = true; mus[0].play()
func bed(d: Dictionary) -> void: for k in amb: amb[k][1] = d.get(k, 0.0)
func _process(dt: float) -> void:
	hum = maxf(0.0, hum - dt); humt += dt
	for k in 2: var to = vol.music * (.62 if voice.playing else 1.0) * .55 if k == 0 and song else 0.0; mus[k].volume_db = linear_to_db(move_toward(db_to_linear(mus[k].volume_db), to, dt * .35) + .0002); if k == 1 and mus[k].volume_db < -58 and mus[k].playing: mus[k].stop()
	beat = fmod(mus[0].get_playback_position() * 1.6, 1.0) if mus[0].playing else 0.0
	for k in amb:
		var q: Array = amb[k]; q[2] = move_toward(q[2], q[1], dt * .5); if q[2] > .01 and not q[0].playing: q[0].stream = get_s(k); if q[0].stream: q[0].stream.loop = true; q[0].play()
		if q[2] <= .01 and q[0].playing: q[0].stop()
		q[0].volume_db = linear_to_db(q[2] * vol.sound * .7 + .0002)

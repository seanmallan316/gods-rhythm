extends Node
## The land as numbers: how high it is, where water stands, where places lie.
const N := 3072; const CELL := 2.0; const HALF := 3072.0; const LEVELS := 6
var hb: PackedByteArray; var wb: PackedByteArray; var bounds: PackedFloat32Array; var info: Dictionary; var places := {}; var ground: Image; var ground2: Image; var tex: ImageTexture
func _enter_tree() -> void:
	hb = FileAccess.get_file_as_bytes("res://world/height.bin"); wb = FileAccess.get_file_as_bytes("res://world/water.bin"); bounds = FileAccess.get_file_as_bytes("res://world/bounds.bin").to_float32_array(); info = JSON.parse_string(FileAccess.get_file_as_string("res://world/world.json"))
	for f in info.falls: for i in range(-1, 2): for j in range(-1, 2): var k := Vector2i(floori(f[1] / 32.0) + i, floori(f[2] / 32.0) + j); if not fallc.has(k): fallc[k] = []
	for f in info.falls: for i in range(-1, 2): for j in range(-1, 2): fallc[Vector2i(floori(f[1] / 32.0) + i, floori(f[2] / 32.0) + j)].append(f)
	for k in info.places: var v = info.places[k]; places[k] = Vector3(v[0], v[1], v[2])
	tex = ImageTexture.create_from_image(Image.create_from_data(N, N, false, Image.FORMAT_RG8, hb)); RenderingServer.global_shader_parameter_set("height_map", tex)
	hb0 = hb.duplicate(); var lf := FileAccess.get_file_as_bytes("res://world/lift.bin").to_int32_array(); for q in range(0, lf.size(), 2): var a := lf[q] * 2; hb.encode_u16(a, mini(hb.decode_u16(a) + lf[q + 1], 65535))
	for k in ["slope", "ground", "ground2", "wash", "shade"]: var t: Texture2D = load("res://world/%s.png" % k); RenderingServer.global_shader_parameter_set(k + "_map", t); set_meta(k, t)
	# read as they were painted: what the graphics card holds is squeezed on a phone and cannot be looked up
	ground = Image.new(); ground.load_png_from_buffer(FileAccess.get_file_as_bytes("res://world/ground.bin")); ground2 = Image.new(); ground2.load_png_from_buffer(FileAccess.get_file_as_bytes("res://world/ground2.bin"))
## the land as it was drawn; raw() and h() are the land one walks on: the roads lie a hand higher
var hb0: PackedByteArray
func low(x: float, z: float) -> float:
	var u := (x + HALF) / CELL; var v := (z + HALF) / CELL; var i := floori(u); var j := floori(v); u -= i; v -= j; var r := func(a: int, b: int) -> float: return hb0.decode_u16((clampi(b, 0, N - 1) * N + clampi(a, 0, N - 1)) * 2) * 0.009765774013885 - 120.0
	return lerpf(lerpf(r.call(i, j), r.call(i + 1, j), u), lerpf(r.call(i, j + 1), r.call(i + 1, j + 1), u), v)
func raw(i: int, j: int) -> float: return hb.decode_u16((clampi(j, 0, N - 1) * N + clampi(i, 0, N - 1)) * 2) * 0.009765774013885 - 120.0
func h(x: float, z: float) -> float:
	var u := (x + HALF) / CELL; var v := (z + HALF) / CELL; var i := floori(u); var j := floori(v); u -= i; v -= j
	return lerpf(lerpf(raw(i, j), raw(i + 1, j), u), lerpf(raw(i, j + 1), raw(i + 1, j + 1), u), v)
func normal(x: float, z: float, e := 1.0) -> Vector3: return Vector3(h(x - e, z) - h(x + e, z), 2.0 * e, h(x, z - e) - h(x, z + e)).normalized()
## the level of still water at a place: a lake, a river, or the sea at 0
var fallc := {}
func water(x: float, z: float) -> float:
	var fk = fallc.get(Vector2i(floori(x / 32.0), floori(z / 32.0)))
	if fk != null: # close to a fall the level is exact: high up to the lip, low beyond it
		for f in fk: var dx: float = x - f[1]; var dz: float = z - f[2]; var al: float = dx * f[3] + dz * f[4]; var ac: float = absf(dz * f[3] - dx * f[4]); if al > -9.0 and al < 9.0 and ac < f[5] * 1.15: var l: float = f[6] if al < .4 else f[7]; return 0.0 if l < .06 or h(x, z) > l else l
	var i := int((x + HALF) * .25); var j := int((z + HALF) * .25); var q := wv(i, j); if q > 0: return q * 0.009765774013885 - 120.0
	for k in [[1, 0], [0, 1], [-1, 0], [0, -1], [1, 1]]: q = maxi(q, wv(i + k[0], j + k[1]))
	if q > 0: var l := q * 0.009765774013885 - 120.0; if l > h(x, z) and l - h(x, z) < 6.0: return l
	return 0.0
func wv(i: int, j: int) -> int: return wb.decode_u16((clampi(j, 0, 1535) * 1536 + clampi(i, 0, 1535)) * 2)
func lake(x: float, z: float) -> bool: return water(x, z) != 0.0
## what is underfoot: 0 grass 1 path 2 leaves 3 snow 4 sand 5 stone
func under(x: float, z: float) -> int:
	if x > -780 and x < -460 and z > -1625 and z < -1375 and lake(x, z): return 6
	if normal(x, z).y < .72: return 5
	var c := ground.get_pixel(clampi(int((x + HALF) * ground.get_width() / 6144.0), 0, ground.get_width() - 1), clampi(int((z + HALF) * ground.get_height() / 6144.0), 0, ground.get_height() - 1)); if c.b > .5: return 3
	if c.a > .5: return 4
	return 1 if c.r > .5 else 2 if c.g > .5 else 0
## bare ice: the frozen lake, and sheets of it that the wind has swept clear among the snow (the same in terrain.gdshader)
func sheet(x: float, z: float) -> float: return sin(x * .071 + sin(z * .043) * 2.0) * sin(z * .067 + sin(x * .039) * 2.2)
func ice(x: float, z: float) -> bool: return under(x, z) == 6 or sheet(x, z) > .60 and under(x, z) == 3 and normal(x, z, 2.0).y > .955
func on(x: float, z: float, up := 0.0) -> Vector3: return Vector3(x, h(x, z) + up, z)
func region(p: Vector3) -> String:
	if Vector2(p.x - 2280, p.z - 1180).length() < 420: return "Shrine Isle"
	if Vector2(p.x + 2330, p.z + 560).length() < 420: return "The Hush Fortress"
	if Vector2(p.x - 2330, p.z + 1880).length() < 480: return "The Silent Organ"
	if Vector2(p.x + 2150, p.z - 1560).length() < 300: return "The Drowned Choir"
	if Vector2(p.x - 1750, p.z - 2050).length() < 330: return "Palm Islet"
	if Vector2(p.x + 1250, p.z - 2300).length() < 260: return "The Far Spire"
	if Vector2(p.x + 1500, p.z + 2150).length() < 300: return "Gull Rock"
	if p.y < 1.0 and h(p.x, p.z) < -8.0: return "The Open Sea"
	for q in [["Saltwick", 1330, 1080, 170], ["The Old Ruins", -820, 1010, 110], ["Mirror Lake", 330, 330, 210], ["The Cold Pass", 80, -700, 110], ["Frostvil", -330, -1290, 120]]: if Vector2(p.x - q[1], p.z - q[2]).length() < q[3]: return q[0]
	if p.z < -880: return "Frostcrown"
	if Vector2(p.x - 1500, p.z + 300).length() < 620: return "The Echo Canyons"
	if Vector2((p.x - 60) * .87, p.z + 130).length() < 600: return "The High Table"
	if Vector2(p.x + 150, p.z - 1330).length() < 190: return "Hearthhaven"
	if Vector2(p.x + 1050, p.z - 450).length() < 760: return "The Whispering Woods"
	if Vector2(p.x - 1080, p.z - 1400).length() < 420: return "Palm Reach"
	if Vector2(p.x - 920, p.z - 620).length() < 560: return "Amber Vale"
	return "The Singing Meadow"

## the land has changed: tell the graphics card
func redraw() -> void:
	if Game.main and Game.main.grass: Game.main.grass.sward.clear()
	tex.update(Image.create_from_data(N, N, false, Image.FORMAT_RG8, hb0))
## and the tree of squares, which must know how high and low each of them reaches
func widen(i0: int, j0: int, w: int) -> void:
	var lo := 1e9; var hi := -1e9; for j in range(j0, j0 + w, 2): for i in range(i0, i0 + w, 2): var v := raw(i, j); lo = minf(lo, v); hi = maxf(hi, v)
	var o := 0
	for l in LEVELS:
		var n := 128 >> l; var c := 24 << l
		for y in range(j0 / c, (j0 + w) / c + 1): for x in range(i0 / c, (i0 + w) / c + 1): if x < n and y < n: var q := o + (y * n + x) * 2; bounds[q] = minf(bounds[q], lo); bounds[q + 1] = maxf(bounds[q + 1], hi)
		o += n * n * 2

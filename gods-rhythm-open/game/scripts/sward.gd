class_name Sward extends Node3D
## The living carpet: tufts of real blades, five kinds of flowers, ferns, clover and short grass between them. Each cell of land is planted once, by a helper thread, exactly where the soil wants it; nothing turns with the eye.
const C := 12.0; const FC := [Color(1.10, .34, .26), Color(1.12, .86, .22), Color(.46, .60, 1.14), Color(1.06, 1.05, 1.0), Color(.66, .36, 1.02)]   # poppy, buttercup, cornflower, daisy, lupin
static var noise: PackedByteArray; static var shade: PackedByteArray; static var wash: PackedByteArray; static var g1: PackedByteArray; static var g2: PackedByteArray; static var N1 := 1536; static var ready_ := false; static var fat := 1.0; static var M := {}
var cells := {}; var want := []; var jobs := {}; var q := 1.0; var at := Vector2i(99999, 0); var mats := {}; var pool := []; var R := 4; var RF := 4; var lock := Mutex.new(); var done := []; var age := 0
static func bin(f: String, form: int) -> PackedByteArray: var i := Image.new(); i.load_png_from_buffer(FileAccess.get_file_as_bytes("res://world/%s.bin" % f)); i.convert(form); return i.get_data()
static func load_all() -> void:
	if ready_: return
	ready_ = true; noise = bin("noise", Image.FORMAT_RGB8); shade = bin("shade", Image.FORMAT_RGB8); wash = bin("wash", Image.FORMAT_RGB8); var a := World.ground.duplicate() as Image; a.convert(Image.FORMAT_RGBA8); g1 = a.get_data(); N1 = a.get_width(); var b := World.ground2.duplicate() as Image; b.convert(Image.FORMAT_RGB8); g2 = b.get_data()
	for k in 3: M["tuft%d" % k] = tuft([16, 8, 7][k], k); M["fern%d" % mini(k, 1)] = fern(mini(k, 1)); for s in 5: M["flower%d%d" % [s, k]] = flower(s, k)
	M.tuftf = tuft(5, 3); M.lawn = lawn(); M.clover = clover()
# ---------------------------------------------------------------- shapes
class Sh:
	var v := PackedVector3Array(); var n := PackedVector3Array(); var u := PackedVector2Array(); var w := PackedVector2Array(); var ix := PackedInt32Array()
	func p(a: Vector3, nn: Vector3, uv: Vector2, k: Vector2) -> int: v.append(a); n.append(nn); u.append(uv); w.append(k); return v.size() - 1
	## a strip along points; wd: half width at each; side: across; fold: how much its normals lean outwards
	func strip(P: Array, wd: Array, side: Vector3, part: int, r: float, up: Vector3, tip := true) -> void:
		var pa := -1; var pb := -1; var m := P.size()
		for i in m:
			var f := i / (m - 1.0); var t: Vector3 = (P[mini(i + 1, m - 1)] - P[maxi(i - 1, 0)]).normalized(); var nn := side.cross(t).normalized(); if nn.dot(up) < 0: nn = -nn
			if i == m - 1 and tip and pa >= 0: var c := p(P[i], nn, Vector2(.5 if part != 1 else 1.0, f), Vector2(part, r)); ix.append_array([pa, pb, c]); return
			var a := p(P[i] - side * wd[i], (nn - side * .55).normalized(), Vector2(0.0 if part != 1 else f, f), Vector2(part, r)); var b := p(P[i] + side * wd[i], (nn + side * .55).normalized(), Vector2(1.0 if part != 1 else f, f), Vector2(part, r))
			if pa >= 0: ix.append_array([pa, pb, a, pb, b, a])
			pa = a; pb = b
	func mesh() -> ArrayMesh: var A := []; A.resize(Mesh.ARRAY_MAX); A[Mesh.ARRAY_VERTEX] = v; A[Mesh.ARRAY_NORMAL] = n; A[Mesh.ARRAY_TEX_UV] = u; A[Mesh.ARRAY_TEX_UV2] = w; A[Mesh.ARRAY_INDEX] = ix; var m := ArrayMesh.new(); m.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES, A); return m
static func blade(s: Sh, r: RandomNumberGenerator, o: Vector3, a: float, h: float, lean: float, w: float, seg: int, part := 0) -> void: # rises, then bows outwards under its own weight
	var d := Vector3(cos(a), 0, sin(a)); var tw := a + r.randf_range(-.5, .5) + PI * .5; var side := Vector3(cos(tw), 0, sin(tw)); var P := []; var W := []
	for i in seg + 1: var f := i / float(seg); P.append(o + d * lean * h * f * f + Vector3(0, h * (f - .30 * lean * f * f * f), 0)); W.append(w * (1.0 - .55 * f * f) * (.72 + .5 * sin(f * PI)) * .5)
	s.strip(P, W, side, part, r.randf(), Vector3.UP + d * .3)
static func tuft(n: int, lod: int) -> ArrayMesh:
	var s := Sh.new(); var r := RandomNumberGenerator.new(); r.seed = 11 + lod; var heads := lod == 3; var tips := PackedVector3Array(); lod = mini(lod, 2)
	for i in n:
		var a := (i + r.randf_range(-.35, .35)) * TAU * .618; var ro := sqrt((i + .5) / n); var o = Vector3(cos(a), 0, sin(a)) * ro * [.24, .26, .36][lod]; var h := lerpf(.98, .46, ro * r.randf_range(.6, 1.15)); var ba := a + r.randf_range(-.6, .6); var ln := lerpf(.28, 1.30, ro) * r.randf_range(.75, 1.25); blade(s, r, o, ba, h, ln, [.031, .060, .118][lod], [3, 2, 1][lod]); tips.append(o + Vector3(cos(ba), 0, sin(ba)) * ln * h + Vector3(0, h * (1.0 - .30 * ln), 0))
	if heads: # a few heads of colour for those that flower, folded into the foot of the others
		for o in tips: # each sits on the tip of its own blade, small and cupped: never a disc that hangs in the air
			var ph := r.randf() * TAU; var tl := Vector3(r.randf_range(-.02, .02), 0, r.randf_range(-.02, .02)); var c := s.p(o - Vector3(0, .035, 0), Vector3.UP, Vector2(.25, 0), Vector2(4, r.randf()))
			for k in 5: var b := ph + k * TAU / 5.0; var e := Vector3(cos(b), 0, sin(b)); s.p(o + e * .032 + tl + Vector3(0, .030 + e.dot(tl) * .8, 0), (Vector3.UP + e * .9).normalized(), Vector2(.95, 0), Vector2(4, .5))
			for k in 5: s.ix.append_array([c, c + 1 + k, c + 1 + (k + 1) % 5])
	return s.mesh()
## a flower plant: leaves at the foot, stems that part from each other, on each a head that looks its own way
static func flower(kind: int, lod: int) -> ArrayMesh:
	var s := Sh.new(); var r := RandomNumberGenerator.new(); r.seed = 70 + kind; var stems: int = [[5, 6, 5, 5, 4][kind], 4, 3][lod]
	for i in ([4, 2, 0][lod]): blade(s, r, Vector3.ZERO, i * TAU / 4.0 + r.randf() * .8, r.randf_range(.30, .46), r.randf_range(1.0, 1.7), .050, 3 if lod == 0 else 2, 3)
	for i in stems:
		var a := i * TAU / stems + r.randf_range(-.5, .5); var d := Vector3(cos(a), 0, sin(a)); var h = r.randf_range(.70, 1.0) * [.86, .80, .94, .90, 1.06][kind]; var lean := r.randf_range(.14, .40); var P := []; var n := 3 if lod == 0 else 2
		for k in n + 1: var f := k / float(n); P.append(d * (.05 + lean * h * f * f) + Vector3(0, h * f, 0))
		var side := Vector3(-d.z, 0, d.x); var wd := []; for k in n + 1: wd.append([.0085, .021, .032][lod]); 
		s.strip(P, wd, side, 3, r.randf(), Vector3.UP, false); var top: Vector3 = P[n]; var up := (Vector3.UP + d * r.randf_range(.25, .85) + Vector3(r.randf_range(-.3, .3), 0, r.randf_range(-.3, .3))).normalized(); head(s, r, kind, lod, top, up, h)
	return s.mesh()
static func head(s: Sh, r: RandomNumberGenerator, kind: int, lod: int, o: Vector3, up: Vector3, h: float) -> void:
	var x := up.cross(Vector3(.3, .1, .95)).normalized(); var y := up.cross(x); var ph := r.randf() * TAU
	if kind == 4: # a spire of small bells
		var L := h * .46; var rows: int = [9, 6, 3][lod]
		for i in rows:
			var f := i / float(rows); var c := o - Vector3(0, L * (1.0 - f), 0) * .92; var rad = lerpf(.046, .014, f) * [1.0, 1.12, 1.5][lod]; var m: int = [6, 4, 3][lod]
			for k in m: var b := k * TAU / m + i * .7; var d := Vector3(cos(b), 0, sin(b)); var e := Vector3(-d.z, 0, d.x); var g := .46; var a1 := s.p(c, d, Vector2(.15, maxf(f, .02)), Vector2(1, r.randf())); s.p(c + d * rad * .75 + e * rad * g + Vector3(0, .026, 0), (d + e * .4 + Vector3(0, .5, 0)).normalized(), Vector2(.7, maxf(f, .02)), Vector2(1, .5)); s.p(c + d * rad * .75 - e * rad * g + Vector3(0, .026, 0), (d - e * .4 + Vector3(0, .5, 0)).normalized(), Vector2(.7, maxf(f, .02)), Vector2(1, .4)); s.p(c + d * rad * 1.35 - Vector3(0, .020, 0), (d - Vector3(0, .3, 0)).normalized(), Vector2(1, maxf(f, .02)), Vector2(1, .8)); s.ix.append_array([a1, a1 + 1, a1 + 2, a1 + 1, a1 + 3, a1 + 2])
		return
	var m: int = [[6, 5, 9, 11, 0], [5, 5, 6, 6, 0], [4, 4, 4, 5, 0]][lod][kind]; var rad: float = [.068, .047, .060, .062, 0][kind] * [1.0, 1.12, 1.3][lod] * r.randf_range(.88, 1.14); var cup: float = [.80, .62, .34, .16, 0][kind]; var g: float = [.66, .60, .26, .22, 0][kind] * [1.0, 1.0, 1.4][lod] * (1.0 if lod == 0 else 1.5 if kind > 1 else 1.05)
	for k in m: # a petal: narrow at the heart, broad in the middle, its rim turned
		var b := ph + k * TAU / m + r.randf_range(-.08, .08); var d := x * cos(b) + y * sin(b); var e := up.cross(d); var rr := rad * r.randf_range(.9, 1.08); var a0 := o + d * rr * .10; var mm := o + d * rr * .62 + up * rr * cup * .75; var tp := o + d * rr * (1.0 - cup * .30) + up * rr * cup * (1.25 if kind < 2 else .6); var nn := (up - d * cup).normalized(); var rn := r.randf(); var i0 := s.p(a0, nn, Vector2(.05, 0), Vector2(1, rn))
		s.p(mm - e * rr * g, (nn - e * .4).normalized(), Vector2(.62, 0), Vector2(1, rn)); s.p(mm + e * rr * g, (nn + e * .4).normalized(), Vector2(.62, 0), Vector2(1, rn))
		if lod == 0: s.p(tp - e * rr * g * .55, (nn + d * .3).normalized(), Vector2(1, 0), Vector2(1, rn)); s.p(tp + e * rr * g * .55, (nn + d * .3).normalized(), Vector2(1, 0), Vector2(1, rn)); s.ix.append_array([i0, i0 + 2, i0 + 1, i0 + 1, i0 + 2, i0 + 3, i0 + 2, i0 + 4, i0 + 3])
		else: s.p(tp, (nn + d * .3).normalized(), Vector2(1, 0), Vector2(1, rn)); s.ix.append_array([i0, i0 + 2, i0 + 1, i0 + 1, i0 + 2, i0 + 3])
	if lod < 2: # its heart
		var cr: float = [.30, .26, .30, .34, 0][kind] * rad; var c := s.p(o + up * cr * .85, up, Vector2(.5, 0), Vector2(2, .5)); var z := 6 if lod == 0 else 4
		for k in z: var b := k * TAU / z; var d := x * cos(b) + y * sin(b); s.p(o + d * cr + up * cr * .18, (d + up * .4).normalized(), Vector2(.5, 0), Vector2(2, .5))
		for k in z: s.ix.append_array([c, c + 1 + k, c + 1 + (k + 1) % z])
static func fern(lod: int) -> ArrayMesh:
	var s := Sh.new(); var r := RandomNumberGenerator.new(); r.seed = 5; var F := 9 if lod == 0 else 7
	for i in F:
		var a := i * TAU / F + r.randf_range(-.25, .25); var d := Vector3(cos(a), 0, sin(a)); var e := Vector3(-d.z, 0, d.x); var h := r.randf_range(.62, .95); var L := r.randf_range(.62, .86); var rn := r.randf()
		var pt := func(f: float) -> Vector3: return d * L * (f * .55 + f * f * .45) + Vector3(0, h * (1.75 * f - 1.18 * f * f), 0)
		if lod == 1: s.strip([pt.call(.0), pt.call(.35), pt.call(.7), pt.call(1.0)], [.02, .15, .11, .0], e, 3, rn, Vector3.UP); continue
		s.strip([pt.call(.0), pt.call(.34), pt.call(.67), pt.call(1.0)], [.010, .008, .006, .0], e, 3, rn, Vector3.UP); var n := 11
		for k in n: # leaflets in pairs, long below, short at the tip, each hanging a little
			var f := .14 + .84 * k / n; var o: Vector3 = pt.call(f); var t: Vector3 = (pt.call(f + .04) - pt.call(f - .04)).normalized(); var w := .24 * sin(minf(1.0, f * 1.5 + .22) * PI * .5) * (1.06 - f); var nn := e.cross(t).normalized(); if nn.y < 0: nn = -nn
			for sg in [-1.0, 1.0]: var q0 := s.p(o - t * .026, nn, Vector2(.5, 0), Vector2(3, rn)); s.p(o + t * .030, nn, Vector2(.5, 0), Vector2(3, rn)); s.p(o + e * sg * w * .55 + t * (.052 + w * .18), (nn + t * .3).normalized(), Vector2(.8, 0), Vector2(3, minf(1.0, rn + .15))); s.p(o + e * sg * w + t * w * .42 - Vector3(0, w * .24, 0), (nn + e * sg * .5).normalized(), Vector2(1, 0), Vector2(3, minf(1.0, rn + .3))); s.p(o + e * sg * w * .5 - t * .006 - Vector3(0, w * .05, 0), nn, Vector2(.3, 0), Vector2(3, rn)); s.ix.append_array([q0, q0 + 1, q0 + 4, q0 + 1, q0 + 2, q0 + 4, q0 + 2, q0 + 3, q0 + 4])
	return s.mesh()
static func lawn() -> ArrayMesh: # what grows between the tufts: short, close, every way
	var s := Sh.new(); var r := RandomNumberGenerator.new(); r.seed = 21
	for i in 9: var o := Vector3(r.randf_range(-.5, .5), 0, r.randf_range(-.5, .5)); var h := r.randf_range(.10, .22); var a := r.randf() * TAU; var d := Vector3(cos(a), 0, sin(a)); var e := Vector3(-d.z, 0, d.x) * .021; var l := r.randf_range(.5, 1.3); var rn := r.randf(); var b := s.p(o - e, (Vector3.UP - d * .3).normalized(), Vector2(0, 0), Vector2(0, rn)); s.p(o + e, (Vector3.UP - d * .3).normalized(), Vector2(1, 0), Vector2(0, rn)); s.p(o + d * h * l * .4 - e * .8 + Vector3(0, h * .7, 0), Vector3.UP, Vector2(0, .6), Vector2(0, rn)); s.p(o + d * h * l * .4 + e * .8 + Vector3(0, h * .7, 0), Vector3.UP, Vector2(1, .6), Vector2(0, rn)); s.p(o + d * h * l + Vector3(0, h * .92, 0), (Vector3.UP + d * .3).normalized(), Vector2(.5, 1), Vector2(0, rn)); s.ix.append_array([b, b + 1, b + 2, b + 1, b + 4, b + 2])
	return s.mesh()
static func clover() -> ArrayMesh:
	var s := Sh.new(); var r := RandomNumberGenerator.new(); r.seed = 33
	for i in 7:
		var o := Vector3(r.randf_range(-.34, .34), r.randf_range(.07, .16), r.randf_range(-.34, .34)); var ph := r.randf() * TAU; var rn := r.randf(); var tl := Vector3(r.randf_range(-.25, .25), 1, r.randf_range(-.25, .25)).normalized(); var x := tl.cross(Vector3.FORWARD).normalized(); var y := tl.cross(x)
		for k in 3: var b := ph + k * TAU / 3.0; var d := x * cos(b) + y * sin(b); var e := tl.cross(d); var R0 := .062; var q0 := s.p(o, tl, Vector2(.5, 0), Vector2(3, rn)); s.p(o + d * R0 * .72 + e * R0 * .52 + tl * .012, (tl + e * .3).normalized(), Vector2(1, 0), Vector2(3, rn)); s.p(o + d * R0 * .92, tl, Vector2(.5, 0), Vector2(3, rn)); s.p(o + d * R0 * .72 - e * R0 * .52 + tl * .012, (tl - e * .3).normalized(), Vector2(0, 0), Vector2(3, rn)); s.ix.append_array([q0, q0 + 2, q0 + 1, q0, q0 + 3, q0 + 2])
	return s.mesh()
# ---------------------------------------------------------------- planting
static func nz(x: float, y: float, ch: int) -> float: # the same grain the ground is painted with
	x = fposmod(x, 1.0) * 256.0 - .5; y = fposmod(y, 1.0) * 256.0 - .5; var i := floori(x); var j := floori(y); var u := x - i; var v := y - j; var i1 := (i + 1) & 255; var j1 := ((j + 1) & 255) * 256; i &= 255; j = (j & 255) * 256; return lerpf(lerpf(noise[(j + i) * 3 + ch], noise[(j + i1) * 3 + ch], u), lerpf(noise[(j1 + i) * 3 + ch], noise[(j1 + i1) * 3 + ch], u), v) * .00392157
static func ss(a: float, b: float, x: float) -> float: x = clampf((x - a) / (b - a), 0, 1); return x * x * (3.0 - 2.0 * x)
static func push(B: PackedFloat32Array, x: float, y: float, z: float, a: float, s: float, sy: float, nx: float, nz_: float, c: Color, k: Color) -> void: # turned by a, and leaning with the slope
	var ca := cos(a) * s; var sa := sin(a) * s; B.append_array([ca, 0.0, sa, x, -(nx * ca - nz_ * sa) * .8, sy, -(nx * sa + nz_ * ca) * .8, y, -sa, 0.0, ca, z, c.r, c.g, c.b, c.a, k.r, k.g, k.b, k.a])
## what stands in a cell: five lists of numbers for the graphics card
static func plant(c: Vector2i, C0: float, k: int, far: bool) -> Dictionary:
	var r := RandomNumberGenerator.new(); r.seed = hash(c) ^ (77 if far else 0); var T := PackedFloat32Array(); var F := [PackedFloat32Array(), PackedFloat32Array(), PackedFloat32Array(), PackedFloat32Array(), PackedFloat32Array()]; var L := PackedFloat32Array(); var V := PackedFloat32Array(); var E := PackedFloat32Array(); var x0 := c.x * C0; var z0 := c.y * C0; var y0 := World.h(x0 + C0 * .5, z0 + C0 * .5); var O := Vector3(x0, y0, z0); var lo := 1e9; var hi := -1e9; var hole := false; for q in Pits.P: hole = hole or absf(q.x - x0 - C0 * .5) < C0 * .5 + q.z and absf(q.y - z0 - C0 * .5) < C0 * .5 + q.z
	var order := range(k * k); for i in range(order.size() - 1, 0, -1): var j := r.randi() % (i + 1); var t_: int = order[i]; order[i] = order[j]; order[j] = t_
	for i in order:
		var u := r.randf(); var v := r.randf(); var x = x0 + ((i % k) + u) / k * C0; var z = z0 + ((i / k) + v) / k * C0; var r1 := r.randf(); var r2 := r.randf(); var r3 := r.randf(); var y := World.low(x, z); if y < 1.7 + r1 * .9: continue
		var p1 := (clampi(int((z + 3072.0) / 6144.0 * N1), 0, N1 - 1) * N1 + clampi(int((x + 3072.0) / 6144.0 * N1), 0, N1 - 1)); var gr := g1[p1 * 4] / 255.0; var gg := g1[p1 * 4 + 1] / 255.0; var gb := g1[p1 * 4 + 2] / 255.0; var ga := g1[p1 * 4 + 3] / 255.0; if gb > .42: continue
		var hr := g2[p1 * 3] / 255.0; var hg := g2[p1 * 3 + 1] / 255.0; var hb := g2[p1 * 3 + 2] / 255.0; if hg > .5: continue
		var p2 := (clampi(int((z + 3072.0) / 6.0), 0, 1023) * 1024 + clampi(int((x + 3072.0) / 6.0), 0, 1023)) * 3; var sr := shade[p2] / 255.0; var sg := shade[p2 + 1] / 255.0; var sb := shade[p2 + 2] / 255.0
		if hole and Pits.bare(x, z): continue # a star fell here
		if World.h(x, z) - y > .075: continue # stones lie here (scripts/road.gd)
		var lake_ := World.water(x, z); if lake_ > .5 and lake_ - y > .14 + r2 * .12: continue # a river or a lake stands here
		var nx := World.low(x - 1.0, z) - World.low(x + 1.0, z); var nzz := World.low(x, z - 1.0) - World.low(x, z + 1.0); var ny := 2.0 / sqrt(nx * nx + 4.0 + nzz * nzz); if ny < .74: continue
		if absf(x + 2330.0) < 15.6 and absf(z + 582.0) < 12.6 or Vector2(x - 2330.0, z + 1858.0).length() < 46.5: continue
		if absf(x + 1034.0) < 60.0 and absf(z - 694.0) < 60.0: # the steps and the floor of the sanctuary
			var su = (x + 1034.0) * .58392 - (z - 694.0) * .81181; var sv = (x + 1034.0) * .81181 + (z - 694.0) * .58392; var sq := Vector2(su, sv).length()
			if sq < 59.4 and (sv < .3907 * sq + .7 or sq < 15.0 or absf(su) < 4.6 and sv < 50.0): continue
		var dr := nz(x * .034 + .2, z * .034 + .2, 0) * .62 + nz(x * .105, z * .105, 1) * .38; var lit := maxf(gg, sg * .8); var snow := ss(.2, .5, gb); var sand := ss(.3, .6, ga); var path := ss(.22, .55, gr); var cob := ss(.12, .42, hb); var ok := dr + lit * .06 + sb * .10 - lit * .17 - maxf(0, sr - .25) * .12 - path * .50 - cob * .34 - sand * .10 - snow * 1.2 - hg * 1.2 - hr * .16; var bare := path + cob + snow
		var pw := (clampi(int((z + 3072.0) / 12.0), 0, 511) * 512 + clampi(int((x + 3072.0) / 12.0), 0, 511)) * 3; var wa := Vector3(wash[pw], wash[pw + 1], wash[pw + 2]) / 255.0; var wl := maxf(.02, wa.x * .3 + wa.y * .55 + wa.z * .15); var th := .84 + r2 * .30; var dim := 1.0 - maxf(sr, lit * .42) * .46; var dry := 1.0 if sand > .5 or hr > .4 else .55 * float(lit > .55 and r2 > .8); var col := Color(th * lerpf(1.0, wa.x / wl * .80, .35), th * lerpf(1.0, wa.y / wl * .92, .35), th * lerpf(1.0, wa.z / wl * 1.45, .35)) * dim; if hr > .4: col *= Color(1.1, .86, .72)
		var kk := ss(.40, .64, ok); var ax := r3 * TAU; var sx := nx * .5; var sz := nzz * .5; lo = minf(lo, y); hi = maxf(hi, y); x -= O.x; z -= O.z; y -= O.y
		if not far and bare < .25 and sand < .4: # the close carpet
			if r1 < .50: push(L, x, y - .01, z, ax, 1.15 + r2 * .5, .85 + kk * .55 + r3 * .3, sx, sz, col * Color(1.06, 1.06, 1.0), Color(dry, r2, 0, 0))
			elif r1 > .84 and lit < .7: push(V, x, y, z, ax, .9 + r2 * .6, 1.0, sx, sz, col, Color(0, r3, 0, 0))
		if not (ok > .33 + r1 * .10 or r1 < .24 and bare < .2): continue
		if lit > .35 and r3 < .20 * lit + .02 and not far and sand < .3: push(E, x, y - .03, z, ax, .8 + r2 * .5, .62 + r2 * .34, sx, sz, col, Color(0, r2, 0, 0)); continue
		var sc := (.46 + .54 * kk + r2 * .26) * (1.0 if not far else 1.75); var wd := sc * fat; var fl := nz(x * .017 + (O.x * .017) + .43, z * .017 + O.z * .017 + .43, 1)
		if fl > .52 - sb * .2 and r3 > .68 and dry < 1.0:
			var kn := int(nz((x + O.x) * .0085 + .77, (z + O.z) * .0085 + .77, 0) * 8.0 + r2 * 1.3) % 5; var t := .92 + r1 * .16; var fc: Color = FC[kn] * Color(t, t, t) * lerpf(1.0, dim, .5)
			if far: push(L, x, y - .04, z, ax, wd, sc * .60, sx, sz, col, Color(dry, r2, 1.0 + kn, 0)); continue
			push(F[kn], x, y - .03, z, ax, .62 + sc * .30, sc * .66, sx, sz, fc, Color(.8 if kn == 0 else 0.0, r2, 0, 0)); if r1 < .35: push(T, x + .1, y - .04, z - .1, ax + 1.0, sc * .8, sc * .46, sx, sz, col, Color(dry, r2, 0, 0))
			continue
		push(T, x, y - .04, z, ax, wd * 1.10, sc * .62, sx, sz, col, Color(dry, r2, 0, 0))
	var o := {"o": O, "lo": lo - y0 - 1.0, "hi": hi - y0 + 2.5, "far": far}; if T: o.tuft = T
	if L: o["tuftf" if far else "lawn"] = L
	if V: o.clover = V
	if E: o.fern = E
	for i in 5: if F[i]: o["flower%d" % i] = F[i]
	return o
# ---------------------------------------------------------------- round the eye
func setup(quality: float) -> void:
	load_all(); clear(); q = quality; fat = lerpf(1.34, 1.0, q); R = 4 if q > .8 else 3 if q > .38 else 2; RF = 4 if q > .8 else 3; at = Vector2i(99999, 0)
	for n in ["near", "mid", "far"]: var m := Kit.sm("sward" if n == "near" and q > .45 else "sward_far"); mats[n] = m
	mats.near.set_shader_parameter("reach", 9999.0); mats.mid.set_shader_parameter("reach", R * C - 1.5); mats.far.set_shader_parameter("reach", RF * 24.0 - 2.0); mats.far.set_shader_parameter("inner", R * C - 9.0); mats.far.set_shader_parameter("flat_", .2); mats.low = Kit.sm("sward" if q > .45 else "sward_far"); mats.low.set_shader_parameter("reach", 17.0 if q > .8 else 13.0); mats.low.set_shader_parameter("calm", .35); mats.low.set_shader_parameter("low", 1.0)
func clear() -> void:
	age += 1; for k in cells: if cells[k] is Dictionary: cells[k].n.queue_free()
	cells.clear(); want.clear(); jobs.clear(); at = Vector2i(99999, 0)
func _exit_tree() -> void: for k in jobs: WorkerThreadPool.wait_for_task_completion(jobs[k])
func follow(p: Vector3, all := false) -> void:
	if mats.is_empty(): return
	var c := Vector2i(floori(p.x / C), floori(p.z / C))
	if c != at:
		at = c; want.clear(); var keep := {}
		for y in range(-R, R + 1): for x in range(-R, R + 1): var d := Vector2(x, y).length(); if d <= R + .5: var k := Vector3i(c.x + x, c.y + y, 0); keep[k] = d
		var cf := Vector2i(floori(p.x / 24.0), floori(p.z / 24.0)); for y in range(-RF, RF + 1): for x in range(-RF, RF + 1): var d := Vector2(x, y).length(); if d <= RF + .5 and Vector2((cf.x + x + .5) * 24.0 - p.x, (cf.y + y + .5) * 24.0 - p.z).length() > R * C - 26.0: keep[Vector3i(cf.x + x, cf.y + y, 1)] = d * 2.0 + 3.0
		for k in cells.keys():
			if not keep.has(k): if cells[k] is Dictionary: cells[k].n.queue_free()
			if not keep.has(k): cells.erase(k)
		for k in keep:
			if not cells.has(k): want.append([keep[k], k])
			elif cells[k] is Dictionary and k.z == 0: level(cells[k], keep[k])
		want.sort_custom(func(a, b): return a[0] < b[0])
	if all: for w in want: if not jobs.has(w[1]): grown(w[1], plant(Vector2i(w[1].x, w[1].y), C if w[1].z == 0 else 24.0, density(w[1].z), w[1].z == 1), w[0])
	if all: want.clear(); return
	while want and jobs.size() < 3:
		var w: Array = want.pop_front()
		if cells.has(w[1]) or jobs.has(w[1]): continue
		else: var a := age; jobs[w[1]] = WorkerThreadPool.add_task(func(): var o := plant(Vector2i(w[1].x, w[1].y), C if w[1].z == 0 else 24.0, density(w[1].z), w[1].z == 1); lock.lock(); done.append([w[1], o, w[0], a]); lock.unlock())
	lock.lock(); var D := done.slice(0, 2); done = done.slice(2); lock.unlock()
	for d in D: if jobs.has(d[0]): WorkerThreadPool.wait_for_task_completion(jobs[d[0]]); jobs.erase(d[0]); if d[3] == age: grown(d[0], d[1], d[2])
func density(far: int) -> int: return int((25 if far == 0 else 17) * lerpf(.46, 1.0, q))
func grown(k: Vector3i, o: Dictionary, d: float) -> void:
	if cells.has(k): return
	var n := Node3D.new(); n.position = o.o; add_child(n); n.physics_interpolation_mode = Node.PHYSICS_INTERPOLATION_MODE_OFF; var e := {"n": n, "m": {}, "far": o.far}; var ab := AABB(Vector3(-1.5, o.lo, -1.5), Vector3((24.0 if o.far else C) + 3.0, o.hi - o.lo, (24.0 if o.far else C) + 3.0))
	for t in o:
		if not o[t] is PackedFloat32Array: continue
		var mm := MultiMesh.new(); mm.transform_format = MultiMesh.TRANSFORM_3D; mm.use_colors = true; mm.use_custom_data = true; mm.instance_count = o[t].size() / 20; mm.mesh = M.lawn if t == "lawn" else M.clover if t == "clover" else M.tuftf if t == "tuftf" else M.tuft2 if o.far else M[t + "1"]; mm.buffer = o[t]; mm.custom_aabb = ab
		var i := MultiMeshInstance3D.new(); i.multimesh = mm; i.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF; i.custom_aabb = ab; i.material_override = mats.far if o.far else mats.low if t in ["lawn", "clover"] else mats.mid; n.add_child(i); e.m[t] = i
	cells[k] = e; if not o.far: level(e, d)
	# where the ground is laid open or drawn near, the eye never sees a plant appear: it grows out of the soil
## near ones in full, those farther off with fewer blades and fewer of them
func level(e: Dictionary, d: float) -> void:
	var near := d < (1.6 if q > .8 else 1.2)
	for t in e.m:
		var i: MultiMeshInstance3D = e.m[t]; if t in ["lawn", "clover"]: i.visible = d < (2.3 if q > .8 else 1.8) and q > .33; continue
		i.multimesh.mesh = M[t + ("0" if near else "1")]; i.material_override = mats.near if near else mats.mid; i.multimesh.visible_instance_count = -1 if near else int(i.multimesh.instance_count * (.80 if q > .8 else .66))

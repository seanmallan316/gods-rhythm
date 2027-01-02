class_name Flight
## How something as heavy as a dragon leaves the ground and comes back to it, step by step.
## Up, as in the film that was made of him: he sinks into his hind legs, the wings fly up and his neck shoots to the sky; then one huge stroke, and with it both hind legs push him off the stones, his body nearly upright.
## Two more slow beats he climbs standing in the air, legs and tail hanging, before he leans forward and begins to fly.
## Down: he glides in, throws his breast up against the wind, wings wide and tail spread, hind legs forward; two braking beats; hind feet, at once the fore feet, hard; he sinks in, runs out in a few heavy steps, the shock runs out through neck and tail; then the wings are folded.
const UPT := .74; const TOT := 4.1; const SINK := .42
static func takeoff(u: Umbral, a: float, dt: float, v: Vector3) -> Vector3:
	var f := Vector3(sin(u.face), 0, cos(u.face)); u.fold_to = 0.0; u.crouch_to = .90 if a < SINK else -.55 if a < 1.0 else 0.0; u.push = .9 if a > .3 else 0.0; u.rear_to = clampf((a - .20) * 2.6, 0.0, .95) if a < UPT + .12 else 0.0; u.throw_to = 1.0 if a > .10 and a < 2.6 else 0.0; u.jaw_to = .8 if a > .15 and a < 1.5 else 0.0
	if a < SINK: u.cyc = .965; u.amp = 1.0; u.sailing = false # the wings stand high and wait
	elif a < SINK + .50: u.cyc = fposmod(.965 + (a - SINK) / .50 * .44, 1.0); u.amp = 1.0; u.sailing = false # the great stroke
	if a > UPT - .10: u.fly_to = 1.0
	if a > UPT: var k := smoothstep(2.2, TOT, a); v = v.lerp(f * lerpf(1.6, 17.0, k) + Vector3(0, lerpf(9.5, 6.5, k), 0) * (.72 + .62 * Umbral.drive(u.cyc - .10)), 1.0 - exp(-dt * (11.0 if a < UPT + .16 else 2.6)))
	else: v = Vector3.ZERO
	u.gear_to = 0.0; if a > TOT: u.push = 0.0
	return v
## h: how high he still is over the place where he will stand. Gives the speed he should have; touches down by itself
static func landing(u: Umbral, a: float, dt: float, v: Vector3, h: float) -> Vector3:
	var f := Vector3(sin(u.face), 0, cos(u.face)); u.fold_to = 0.0
	var ht := minf(u.toe_over("HL"), u.toe_over("HR")) # the ground is where his hind claws meet it
	if h > .25 and ht > .10 and u.fly_to > .5: # he comes in low and long, breast and wings against the wind, never upright: he has four feet and the weight of a house
		u.gear_to = 1.0 if h < 15.0 else 0.0; u.flare_to = 1.0 if h < 11.0 else 0.0; u.push = .7 if h < 9.0 else 0.0
		var go := f * lerpf(8.5, 16.0, smoothstep(2.0, 24.0, h)) + Vector3(0, -lerpf(4.0, 10.5, smoothstep(2.0, 20.0, h)), 0) * (1.0 - .18 * maxf(0.0, Umbral.drive(u.cyc - .08)) * u.flare); v = v.lerp(go, 1.0 - exp(-dt * 2.4))
	else: # the hind feet take the ground; at once he falls forward on to the fore feet, sinks deep between his shoulders, and needs three, four heavy steps until so much weight stands still
		if u.fly_to > .5: u.fly_to = 0.0; u.set_meta("down", a); u.shock = .8; u.S2["bob"][1] -= 1.0
		var b: float = a - float(u.get_meta("down", a)); var was := b - dt; v = v.lerp(f * 8.0 * (1.0 - smoothstep(.10, 1.50, b)), 1.0 - exp(-dt * 9.0)); v.y = -h * lerpf(2.5, 7.0, smoothstep(0.0, .35, b))
		if b >= .34 and was < .34: u.shock = 1.4; u.S2["bob"][1] -= 2.2
		u.flare_to = 0.0; u.gear_to = 0.0; u.push = 0.0; u.crouch_to = .62 if b > .20 and b < .60 else .18 if b < 1.1 else 0.0; u.fold_to = 0.0 if b < 1.25 else 1.0
	return v

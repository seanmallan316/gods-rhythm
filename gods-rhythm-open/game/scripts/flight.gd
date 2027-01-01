class_name Flight
## How something as heavy as a dragon leaves the ground and comes back to it, step by step.
## Up: he sinks into his legs and throws the wings open above him; hind legs, then fore legs push him off; the first stroke comes while the last claw is still on the stones; two, three deep beats more with hanging legs, then they are drawn up.
## Down: he glides in, throws his breast up against the wind, wings wide and tail spread, hind legs forward; two braking beats; hind feet, then the fore feet hard; the shock runs out through neck and tail; then the wings are folded.
const UPT := 1.02; const TOT := 3.2
static func takeoff(u: Umbral, a: float, dt: float, v: Vector3) -> Vector3:
	var f := Vector3(sin(u.face), 0, cos(u.face)); u.fold_to = 0.0 if a > .10 else 1.0; u.crouch_to = 1.15 if a > .0 and a < .84 else -.35 if a < 1.2 else 0.0; u.push = .8 if a > .6 else 0.0; u.rear_to = .28 if a > .74 and a < 1.15 else 0.0
	if a < .80: u.cyc = .965; u.amp = 1.0; u.sailing = false # the wings stand high and wait
	if a > .92: u.fly_to = 1.0
	if a > UPT: var k := smoothstep(UPT, TOT, a); v = v.lerp(f * lerpf(5.0, 17.0, k) + Vector3(0, lerpf(12.5, 7.5, k), 0) * (.80 + .45 * Umbral.drive(u.cyc - .08)), 1.0 - exp(-dt * (7.0 if a < UPT + .25 else 2.2)))
	else: v = Vector3.ZERO
	u.gear_to = .75 if a < 2.2 else 0.0; if a > TOT: u.push = 0.0
	return v
## h: how high he still is over the place where he will stand. Gives the speed he should have; touches down by itself
static func landing(u: Umbral, a: float, dt: float, v: Vector3, h: float) -> Vector3:
	var f := Vector3(sin(u.face), 0, cos(u.face)); u.fold_to = 0.0
	if h > .25 and u.fly_to > .5:
		u.gear_to = 1.0 if h < 17.0 else 0.0; u.flare_to = 1.0 if h < 13.0 else 0.0; u.push = .7 if h < 9.0 else 0.0; var go := f * lerpf(1.2, 15.0, smoothstep(2.0, 26.0, h)) + Vector3(0, -lerpf(2.6, 11.5, smoothstep(1.0, 22.0, h)), 0) * (1.0 - .35 * maxf(0.0, Umbral.drive(u.cyc - .08)) * u.flare); v = v.lerp(go, 1.0 - exp(-dt * 2.4))
	else:
		if u.fly_to > .5: u.fly_to = 0.0; u.set_meta("down", a); u.shock = 1.4; u.S2["bob"] = [0.0, -5.0, 0.0]; u.crouch_to = 1.0
		var b: float = a - float(u.get_meta("down", a)); v = v.lerp(Vector3.ZERO, 1.0 - exp(-dt * 7.0)); v.y = -h * 6.0; u.flare_to = 0.0; u.gear_to = 0.0; u.push = 0.0; u.crouch_to = 1.0 if b < .30 else 0.0; u.fold_to = 0.0 if b < .75 else 1.0
	return v

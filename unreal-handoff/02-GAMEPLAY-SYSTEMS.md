# God's Rhythm — Gameplay Systems (Unity source of truth, for the Unreal Engine 5 rebuild)

Scope: `unity-package/Runtime/Core` (engine-independent rules) and `unity-package/Runtime/Game/{Player, Camera, Combat, Music, Boat, Ocean, Input, Stealth, Systems, UI, Underwater, Audio, FX}` plus `unity-package/Shaders`. World, story and editor/content tooling are documented elsewhere.

Conventions used throughout:

- Units are metres, seconds, m/s, degrees unless stated. Unity is Y-up, left-handed, 1 unit = 1 m (Unreal: Z-up, 1 unit = 1 cm; multiply lengths and speeds by 100).
- Heading: radians, 0 = +Z, clockwise positive (`Float2.FromHeading`).
- Health is counted in **quarter hearts** ("quarters"); 4 quarters = 1 heart (`Core/Combat/Combat.cs`, `Health.QuartersPerHeart = 4`).
- The player character is Asa. He fights with a staff; the code calls it the sword (`SwordController`, `ComboChain`).
- Identifier names in `code font` are the exact C# names. "Not determined" means the value was not found in the files read.
- Architecture: `Runtime/Core` is plain C# with no engine types (unit-testable rules). `Runtime/Game` holds the Unity components that feed input and collision probes into the Core classes and apply the results.

Contents: 1 Player movement · 2 Camera · 3 Controls · 4 Helix music mechanic · 5 Staff combat · 6 Enemies, bosses and stealth · 7 Sailing, ocean, underwater · 8 Systems · 9 UI · 10 Audio · 11 FX · 12 Shaders · 13 Unity class to Unreal equivalent table

---

## 1. Player movement

Sources: `Core/Locomotion/LocomotionTuning.cs`, `Core/Locomotion/PlayerMotor.cs`, `Core/Locomotion/InputBuffer.cs`, `Game/Player/PlayerController.cs`, `Game/Player/Abilities.cs`, `Game/Player/AbilityMoves.cs`, `Game/Player/TreeClimbing.cs`, `Game/Player/PlayerVisual.cs` (API only).

### 1.1 Structure and the fixed step

- `PlayerMotor` (Core) is a pure state machine. Each step it receives a `LocomotionInput` (world-space move vector 0..1, `JumpPressed`, `JumpHeld`, `RollPressed`, `LockedOn`, `LockOnDirection`, `Crouch`) and an `EnvironmentProbe` (`Grounded`, `InDeepWater`, `FeetHeight`, `DropAhead`, `WallAhead`, `LedgeTopAbove`, `LedgeHasRoom`) and returns a `MotorOutput` (velocity X/Y/Z in m/s and `Heading`).
- `PlayerController` (Unity `CharacterController` capsule) runs the motor on a **fixed 60 Hz step**: `StepDt = 1/60`. Each rendered frame it adds `min(deltaTime, 0.1)` to an accumulator and runs `FixedStep` while the accumulator is at least `StepDt`.
- Jump and roll presses are latched (`_pendingJump`, `_pendingRoll`) until a fixed step consumes them, so presses are not lost at high frame rates.
- The visual child is interpolated between the previous and current step positions (`Lerp(prev, curr, accumulator / StepDt)`); visual yaw slerps to the heading with factor `1 - exp(-20 dt)`.
- Input to motion: stick/WASD vector is made camera-relative by `ThirdPersonCamera.CameraRelative` (camera yaw only). While the Helix is held the move vector is scaled by `0.35` and jump/roll are suppressed. The staff scales it by `SwordController.MoveSpeedScale` (charging/spinning slows Asa). While hurt (`_hurtTimer`, 0.5 s) move, jump and roll are zeroed. `InputLocked` or an open menu zeroes all input.
- After `Motor.Step`: when in a ground state and not rising, vertical velocity is replaced by `-max(2, horizontalSpeed * tan(slopeLimit))` to glue to slopes; then `Controller.Move(v * StepDt)`.
- `startingHearts = 3` (12 quarters). `lockOnRange = 14`. `dodgeInvincibility = 0.25` s.
- Falling below world Y `-40` respawns at the last safe position.
- Last safe position is recorded each step where the probe is grounded, the state is `Grounded` and not in deep water.

### 1.2 Environment probe (`PlayerController.Probe`)

| Probe | How it is measured |
|---|---|
| `Grounded` | `CharacterController.isGrounded`, or (when not rising) a sphere cast down from `feet + (radius + 0.05)` with radius `0.9 * radius`, length `0.2`, accepting hits with normal.y > 0.6 |
| `WallAhead` | Ray from `feet + StepHeight * 0.5` along the heading, length `radius + 0.35`, hit normal.y < 0.5 |
| `LedgeTopAbove` | Ray down from `feet + forward * (radius + 0.45) + up * (JumpGrabMaxHeight + 0.35)`, length `JumpGrabMaxHeight + 0.35`, top normal.y > 0.7; if no top is found the value is `99`. If the top is at or below `StepHeight`, `WallAhead` is cleared |
| `LedgeHasRoom` | Capsule check of standing size (radius `0.9 * radius`) at the ledge top |
| `InDeepWater` | `depth = OceanSystem.HeightAt(feet) - feet.y`; true if depth > `0.95`, or already swimming and depth > `0.75` and not grounded (hysteresis) |

`DropAhead` exists in the struct but is not set by `Probe`.

### 1.3 Motor states (`MoveState`)

| State | Enter | Behaviour | Exit |
|---|---|---|---|
| `Grounded` | default; after landing recovery, skid, roll end, climb end | Run with analog curve; turn toward input; auto-vault ledges; start roll/jump from buffers; lock-on strafe variant; crouch variant | Leaves ground → `Air`; roll → `Roll`; jump → `Air`; hard reverse → `Skid`; ledge → `Climbing`; deep water → `Swimming` |
| `Skid` | Speed > `0.6 * RunSpeed`, input more than `135` deg from heading, stick > 0.8 | Decelerates at `RunSpeed / SkidDuration` | After `SkidDuration` (0.35 s): face the input (or turn 180 deg), speed = `SkidExitSpeed` (2.55) if stick held else 0 → `Grounded` |
| `Roll` | Roll press on the ground (also from lock-on; from a stun-height landing if roll was pressed in the air) | Speed = clamp(`Speed * 1.5 + 0.15`, `1.5`, `7.8`); steer at 120 deg/s; first `dodgeInvincibility` 0.25 s is invincible | After `RollCancelTime` 0.45 s a buffered jump or roll cancels it; ends at `RollDuration` 0.58 s (speed capped to `RunSpeed`); wall ahead with speed ≥ `RollBonkSpeed` 3.0 after 0.1 s → bonk: knockback `-2` m/s back, `3` m/s up, `Air` |
| `Air` | Jump, walk-off, auto-jump, knockback, release from a hold | Gravity; variable jump height; air steering; coyote jump; ledge-grab checks | Grounded with vertical velocity ≤ 0 → `Land` |
| `Landing` | Normal landing | Speed decays at `RunDeceleration * 0.5`; buffered jump fires immediately | After `LandingCancelTime` 0.1 s → `Grounded` |
| `Stunned` | Landing from ≥ `StunFallHeight` 10 m without a roll, or damage falls | No horizontal motion | After `StunDuration` 0.8 s → `Grounded` |
| `SideHop` | Jump while locked on with sideways stick (\|side\| ≥ 0.5) | Ballistic: `7.46` m/s sideways, `5.03` m/s up, gravity `21.6` | Lands (after 0.05 s) → `Landing` |
| `Backflip` | Jump while locked on with stick back (fwd < -0.5, \|side\| < 0.5) | Ballistic: `6.75` m/s back, `5.7` m/s up, gravity `27` | Lands → `Landing` |
| `Climbing` | Automatic ledge vault, or the engine takes over (`BeginHold`: ladder, ledge hang, tree) | Motor outputs zero velocity; the engine animates | `FinishLedgeAction` → `Grounded`; `ReleaseHold` → `Air` |
| `Swimming` | Probe `InDeepWater` (any state except `Climbing`) | Surface swim with stroke pulse; air timer | Probe no longer deep → `Grounded` or `Air` |

### 1.4 Tuning values (`LocomotionTuning`, defaults)

| Field | Value | Meaning |
|---|---|---|
| `RunSpeed` | 5.1 | Top run speed (m/s) |
| `RunAcceleration` | 31.5 | m/s² toward target speed |
| `RunDeceleration` | 19 | m/s² when slowing |
| `StartThreshold` | 0.3 | Stick magnitude needed to start from rest |
| `StickCurveExponent` | 2 | speed fraction = magnitude^2 |
| `RunTurnRateDeg` | 495 | deg/s at full stick while running (scaled by max(curved, 0.35)) |
| `IdleTurnRateDeg` | 1080 | deg/s when speed < 0.5 |
| `SkidSpeedFraction` / `SkidAngleDeg` / `SkidDuration` / `SkidExitSpeed` | 0.6 / 135 / 0.35 / 2.55 | Skid |
| `Gravity` | 22.5 | m/s² |
| `TerminalFallSpeed` | 40 | m/s |
| `JumpApexHeight` | 1.15 | m; `JumpLaunchSpeed = sqrt(2 * Gravity * JumpApexHeight)` ≈ 7.19 m/s |
| `JumpReleaseGravityMultiplier` | 2.2 | Gravity multiplier while rising with jump released |
| `AirAcceleration` | 9 | m/s² air steering; steering cannot exceed max(current speed, `RunSpeed`); heading turns 360 deg/s |
| `CoyoteTime` | 0.1 | s |
| `AutoJumpMinSpeed` / `AutoJumpMinStick` | 2.7 / 0.85 | Running off an edge auto-jumps if stick is within 11.25 deg of heading |
| `AutoJumpLaunchScale` / `AutoJumpAngleDeg` | 1.6 / 60.4 | launch = clamp(speed, 2.7, 5.1) * 1.6 at 60.4 deg |
| `LandingCancelTime` | 0.1 | s |
| `StunFallHeight` / `DamageFallHeight` / `HeavyDamageFallHeight` | 10 / 20 / 60 | m |
| `StunDuration` | 0.8 | s |
| `RollSpeedScale` / `RollSpeedBias` / `RollMinSpeed` / `RollMaxSpeed` | 1.5 / 0.15 / 1.5 / 7.8 | Roll speed |
| `RollDuration` / `RollCancelTime` / `RollBonkSpeed` | 0.58 / 0.45 / 3 | Roll |
| `SideHopHorizontalSpeed` / `SideHopVerticalSpeed` / `SideHopGravity` | 7.46 / 5.03 / 21.6 | Lock-on side hop |
| `BackflipHorizontalSpeed` / `BackflipVerticalSpeed` / `BackflipGravity` | 6.75 / 5.7 / 27 | Lock-on backflip |
| `StrafeSpeed` | 3.6 | Lock-on strafe speed |
| `StepHeight` / `HopUpMaxHeight` / `PullUpMaxHeight` / `JumpGrabMaxHeight` | 0.27 / 0.75 / 1.1 / 1.7 | Ledge classes (m above feet) |
| `InputBufferTime` | 0.15 | Jump and roll press buffer (s) |
| `SwimSpeed` / `SwimStrokePeriod` / `SwimPulseMin` / `SwimAirSeconds` | 5.4 / 0.8 / 0.6 / 30 | Swimming |
| `CrouchSpeed` / `CrouchTurnRateDeg` / `CrouchHeight` | 1.5 / 540 / 0.72 | Crouch |
| `LadderRungSpacing` / `LadderRungTime` / `LadderStandOff` | 0.3 / 0.2 / 0.36 | Ladders |
| `HangDepth` / `HangMinDrop` / `HangGrabMinAbove` / `HangGrabMaxAbove` | 1.2 / 1.9 / 0.9 / 1.4 | Ledge hang |
| `ShimmySpeed` / `HangRegrabDelay` | 1.3 / 0.45 | Ledge hang |

### 1.5 Ground movement details

- Target speed = `CurvedStick(mag) * RunSpeed`, multiplied by `cos(min(angle between input and heading, 90 deg))`, and by `0.4` if `WallAhead`.
- Grounded states apply vertical velocity `-2` m/s.
- Order of checks in `StepGrounded`: left ground → crouch → ledge vault → lock-on branch → roll buffer → jump buffer → run.
- Leaving the ground without a jump: `Air` with current horizontal velocity, vertical 0, coyote timer 0.1 s. Crouch-walk, skid, roll and landing never auto-jump.
- Lock-on (`StepLockedOnGround`): heading snaps to the target; velocity follows the stick directly at up to `StrafeSpeed` with max change `RunAcceleration * dt`; jump = backflip / side hop / forward jump as in the state table; roll re-faces the stick if stick > 0.2.
- Crouch (`StepCrouched`): linear stick, dead zone 0.15, top speed `CrouchSpeed`; jump and roll presses are cleared, not buffered. Keyboard C or Left Ctrl held; gamepad right-stick click toggles. `CrawlSpace.AnyContains(position)` forces crouch; a low ceiling (`CanStand` capsule overlap) keeps Asa down. Capsule height becomes `max(0.72, 2 * radius + 0.02)`; visual scale target `(1.12, 0.6, 1.12)`.

### 1.6 Jump and fall

- Jump: vertical = `JumpLaunchSpeed`, keeps the current horizontal velocity. Releasing jump while rising multiplies gravity by 2.2.
- Buffered jump fires on landing and during the `Landing` state.
- Fall height = peak feet height in the air minus landing height. `ClassifyFall`: ≥ 60 m heavy damage (4 quarters), ≥ 20 m damage (2 quarters), ≥ 10 m stun (camera shake 0.25; avoided by pressing roll in the air, which rolls on landing), else normal. All non-normal outcomes enter `Stunned`.
- Landing from more than 0.6 m plays the land sound and dust; the visual squashes by `clamp01(height / 4)`.

### 1.7 Ledge vault, ledge hang, ladders, trees

Automatic vault (`ClassifyLedge` + `PlayerController.ClimbRoutine`): pushing (stick > 0.5) into a wall with room on top.

| Ledge height above feet | Action | Climb time |
|---|---|---|
| ≤ 0.27 | `Step` (controller steps it; no action) | — |
| ≤ 0.75 | `HopUp`, automatic | 0.28 s |
| ≤ 1.1 | `PullUp`, automatic | 0.55 s |
| ≤ 1.7 | `JumpGrab`, only if a jump press is buffered | 0.8 s |
| > 1.7 | none | — |

Climb motion: the controller is disabled; position eases to `start + forward * (radius + 0.55) + up * (height + 0.02)`; vertical uses `smoothstep(u / 0.65)`, forward uses `smoothstep((u - 0.45) / 0.55)`.

Ledge hang (`TryLedgeGrab`, only in `Air`, not hurt, not within `HangRegrabDelay`):

- Walk-off grab: after walking (not jumping, rolling or auto-jumping) off an edge and once the coyote time has passed, if there is no ground within `HangMinDrop + 0.1` below, Asa turns and grabs the edge (move-to time 0.16 s). If a ladder top is in reach it mounts the ladder instead.
- Air grab: vertical velocity < 1.5, stick pushed (> 0.3) toward a wall whose top is `0.9`–`1.4` m above the feet, and the hanging feet would be more than 0.5 m above the ground (move-to time 0.08 s).
- `ProbeLedge` requires a steep face (|normal.y| ≤ 0.55, no rigidbody), a flat top (normal.y ≥ 0.7) 0.15 m behind the face, and the same height (± 0.3) 0.5 m behind the face.
- While hanging (after 0.2 s): Roll or stick away from the wall (< -0.6) drops with 0.8 m/s outward; Jump or stick toward the wall (> 0.6) climbs up (0.8 s) if there is room; sideways stick (> 0.3) shimmies at `ShimmySpeed` 1.3 m/s, following corners. A walk-off grab ignores the stick until it has been centred once.
- Being hit drops Asa from a ladder or ledge.

Ladders (`Ladder` component lives in World; behaviour in `PlayerController`):

- Mount: in `Grounded`/`Landing`/`Skid`, with a ladder in reach, by pushing the stick toward it (> 0.3, within the facing cone) or pressing Interact. Mount time 0.15 s from the foot, 0.4 s from the top.
- Climb: one rung (`0.3` m) per `0.2` s, eased; stick Y > 0.35 up, < -0.35 down (raw stick, not camera-relative). A rung knock sound plays per rung.
- Top: usable ladder length is `height - 1.1`; pushing up at the top runs a `PullUp` climb and calls `Ladder.NotifyTopReached`. Bottom: steps off 0.1 m back.
- Jump: push off backwards at 2.2 m/s with 3 m/s up. Roll: let go with 0.6 m/s back. Re-grab is blocked for 0.5 s after leaving.

Trees (`TreeClimbing`): climbable trunks are `FoliageInteraction` objects marked climbable.

- Grab: Interact next to a trunk, or push into one while in the air. `grabReach = 0.75` m beyond the capsule radius.
- Phases: `Mount`, `Climb`, `PullUp`, `Perch`, `Descend`.
- `climbSpeed = 1.5` m/s, `descendSpeedScale = 1.3`, `circleSpeed = 1.4` m/s around the trunk, `strokesPerMetre = 1.2`, `leavesPerMetre = 1.6`.
- Jump on the trunk leaps off backwards (`leapBack = 3.6`, `leapUp = 5.5` m/s); Roll lets go (0.8 m/s outward). Pushing up at the top perches in the crown; from the perch Jump leaps (`perchLeapForward = 4`, `perchLeapUp = 6.5`), Roll climbs back down.

### 1.8 Swimming (surface)

- Enter: `InDeepWater`. Horizontal velocity carried in, capped to `SwimSpeed`.
- Speed target = `CurvedStick * SwimSpeed * pulse`, `pulse = lerp(0.6, 1, 0.5 + 0.5 cos(2π t / 0.8))`. Acceleration `SwimSpeed / 0.2` when pushing, `SwimSpeed / 1.2` when gliding to a stop. Turn rate 270 deg/s.
- Height: the controller holds Asa at `sea height - 1.05` m (vertical velocity = `(wantY - y) / StepDt * 0.25`).
- Air: `SwimAir` starts at 30 s and counts down while swimming; at 0 it resets and fires `Drowned`: 2 quarters of damage and respawn at the last safe position. It refills on leaving the water.
- Underwater diving is a separate system (section 7).

### 1.9 Damage, knockback, death, respawn

- `TakeDamage(quarters, from)`: ignored if `DebugInvincible`. If a dodge window is active and `from` is not zero and not on the boat, damage is ignored and the first such hit per roll fires `PerfectDodge` (section 5). Otherwise `Health.Damage(quarters, 1.5)` (1.5 s invincibility), hurt sound, rumble, camera shake 0.2, flash 1.5 s. With a source position: knockback 4 m/s away and 4.5 m/s up (`Motor.ApplyKnockback`), input suppressed 0.5 s.
- Death (`Health.Died`): input locked, HUD message "The song in you is not finished..." for 2.5 s, after 2 s health is fully restored and Asa respawns at the last safe position.
- `EnterBoat` / `ExitBoat` and `EnterRide` / `ExitRide` parent Asa to a seat with the controller disabled.

### 1.10 Learned moves (`Abilities`, `AbilityMoves`)

Each is blocked until learned. Flags are saved as world flags with the ids below. Air charges (one Echo Leap, one Tempo Dash) refill whenever the state is not `Air`, and after a Wall Kick or Rolling Leap.

| Ability | Flag id | Teacher (ready when) | Input | Effect and numbers |
|---|---|---|---|---|
| Echo Leap | `ability:echo-leap` | Pip (story flag `ch1:tower-done`) | Jump in mid-air, outside coyote time, not about to land (ground within 0.55 m while falling) | Vertical speed `echoLeapSpeed = 6.8`; direction blends 30% current / 70% stick; speed = max(current, `RunSpeed * stick * 0.9`); resets fall height; plays the next Helix note (cycling A, T, C, G) with a coloured ring |
| Cloak Glide | `ability:cloak-glide` | Wick (always ready) | Hold Jump while falling, after `glideMinAirTime = 0.12` s in the air | Fall speed eased to `glideFallSpeed = 2.2` m/s at 60 m/s²; fall height reset (no hard landing) |
| Tempo Dash | `ability:tempo-dash` | Bosun Tamsin (always ready) | Roll in mid-air | Level flight at `dashSpeed = 13` m/s for `dashDuration = 0.2` s toward the stick (or heading); `dashInvincibility = 0.3` s dodge window; exits at `RunSpeed * 1.15`; camera FOV kick 7 |
| Wall Kick | `ability:wall-kick` | Old Teodor (story flag `ch1:stage-2`) | Jump in mid-air while a wall is within `radius + wallReach (0.5)` and ground is not within 0.4 m | Velocity = wall normal * `wallKickOut = 6.5` horizontally, `wallKickUp = 8` up; steering locked 0.2 s; not the same wall normal twice in a row (dot > 0.8); wall must have \|normal.y\| ≤ 0.45, no rigidbody, not a character |
| Rolling Leap | `ability:rolling-leap` | Marigold (story flag `ch1:salt-done`) | Jump during a roll (after 0.06 s) | Horizontal = max(speed, `RunSpeed`) * `leapForwardScale = 1.3`; up `leapUp = 6`; FOV kick 5 |
| Tide Rush | `ability:tide-rush` | The Sea Elder (always ready) | Attack while swimming (press queued 0.15 s) | Surface: speed eases from `tideRushSpeed = 10.5` to `SwimSpeed` over `tideRushDuration = 0.35` s; `tideRushCooldown = 0.7` s. Underwater zone: impulse `tideRushUnderwater = 9` via `UnderwaterZone.Surge` |

- Teaching: when a conversation with the teacher ends and the lesson is ready, the teacher speaks three extra lines and the move is learned when the box closes; a "New move learned!" card shows for `CardSeconds = 7.5` s. Teachers with a lesson waiting show a floating note badge.
- Wall kick takes priority over Echo Leap when both are possible. A plunge attack blocks air moves.

### 1.11 PlayerVisual hooks (animation requests the gameplay code makes)

`Stretch()` (jump), `Squash(amount)` (landing), `Roll(duration)`, `Climb(duration)`, `SetTreeClimb(strokes)`, `ShowMovePose(MovePose {Glide, Dash, WallKick, LongJump, SwimDash}, seconds)`, `Flash(duration)` (hurt), `SetMotion(speed01, MoveState, dt)` every frame, `Emote(FaceMouth {Neutral, Smile, OpenSmile, Shout, Frown, Wince, Gasp}, ...)`, `LookAt(target, seconds)`. The Unity version animates a procedural character in code; in Unreal these map to animation blueprint states and montages.

---

## 2. Camera

Source: `Game/Camera/ThirdPersonCamera.cs` (singleton `ThirdPersonCamera.Instance`; runs in `LateUpdate` on unscaled time).

### 2.1 Parameters

| Field | Default | Meaning |
|---|---|---|
| `distance` | 6.5 | Orbit distance on foot (m) |
| `boatDistance` | 11 | Orbit distance on the boat |
| `rideDistance` | 8.2 | Orbit distance while riding the horse (blend rate 1.2 per second, smoothstepped) |
| `height` | 1.5 | Focus point height above the target's feet |
| `minPitch` / `maxPitch` | -25 / 70 | Pitch clamp (deg) |
| `defaultPitch` | 14 | Resting pitch |
| `fieldOfView` | 62 | Vertical FOV (deg) |
| `followSharpness` | 12 | Focus smoothing: `lerp(…, 1 - exp(-12 dt))` |
| `recenterDelay` | 1.4 | Seconds after the last manual look before auto-recentre |
| `recenterSpeed` | 90 | deg/s yaw recentre (scaled by `clamp01(speed / 5)`) |
| `collisionRadius` | 0.3 | Sphere-cast radius for wall avoidance |
| `indoorDistance` / `indoorHeight` / `indoorPitch` / `indoorMinPitch` / `indoorMaxPitch` | 5.2 / 1.0 / 36 / 12 / 68 | House-interior framing; blends at 2.5 per second (smoothstepped) |

### 2.2 Follow behaviour

- Manual look: `InputFrame.Look` (degrees this frame) is added to yaw and pitch; pitch is clamped.
- Auto-recentre: when there is no lock target and no manual look for `recenterDelay`, and the target's speed is above 1.5 m/s, yaw moves toward the direction the player's visual faces and pitch moves to the resting pitch at 20 deg/s. On the boat the speed is treated as 5; while riding it is `RideSpeed`.
- Camera position = smoothed focus + (rotation from pitch and yaw) * back * current distance.
- Collision: sphere cast from the focus toward the camera over the wanted distance. On a hit the distance becomes `max(0.8, hit distance - 0.1)`; pulling in is instant, easing back out uses `1 - exp(-4 dt)`. Indoors, colliders with a `CameraPassThrough` component are ignored (rooms are viewed from outside through one-sided walls).
- The camera never goes below `OceanSystem.HeightAt(pos) + 0.4`.
- `Shake(amount)`: offset by a random point in a sphere of radius `amount * GameSettings.ShakeMultiplier` (metres); decays at 1.5 per second.
- `FovKick(degrees)`: adds to FOV; decays at 12 deg/s.
- `SnapBehind(yawDegrees)`: jumps to the resting framing after a teleport.
- `CameraRelative(Vector2)`: rotates a stick vector by camera yaw; used by all player movement.

### 2.3 Lock-on framing

- Set by `PlayerController.SetLockTarget` (`lockTarget`). Yaw turns at 360 deg/s to look from the player toward the target; pitch moves at 60 deg/s to `defaultPitch + 4 + 8 * big`.
- `big = clamp01((LockOnTarget.markerHeight - 2.2) / 2)` (large enemies).
- Focus = lerp(player focus, target position + up * lerp(1, size * 0.5, big), lerp(0.3, 0.42, big)).
- Extra distance = `big * (3.5 + clamp(distance to target - 4, 0, 6) * 0.3)`, eased with `1 - exp(-3 dt)`.

### 2.4 Cinematic shots

`PlayCinematic(Transform subject, Vector3 startOffset, Vector3 endOffset, float lookHeight, float duration)`

- Offsets are in the subject's local space. Over `duration` (unscaled time) the camera position moves from `startOffset` to `endOffset` with smoothstep, always looking at `subject.position + up * lookHeight`.
- `InCinematic` is true until `duration` has elapsed.
- Blend: `_cineBlend` moves toward 1 while the shot is active and toward 0 afterwards at `dt / 0.6` (0.6 s each way), smoothstepped. The final pose is `lerp/slerp(gameplay pose, cinematic pose, blend)`, so the gameplay camera keeps updating underneath and the shot eases back to it over about 0.6 s from the last cinematic pose.
- Used for boss intros (callers are in the Combat and Story code).

---

## 3. Controls

Source: `Game/Input/GameInput.cs` (`InputFrame`, read once per frame and cached), crouch keys in `Game/Player/PlayerController.cs`. Prompt glyph drawing is in section 9.

### 3.1 Action map

Gamepad buttons are bound by position. "South/East/West/North" are the face-button positions.

| Action (`InputFrame` field) | Keyboard / mouse | Gamepad |
|---|---|---|
| Move (`Move`) | W A S D or arrow keys; Left Alt held = walk (vector × 0.55) | Left stick (used when its magnitude exceeds the keyboard vector) |
| Look (`Look`) | Mouse (only while the cursor is locked), `MouseSensitivity = 0.12` deg/pixel | Right stick, `StickLookSpeed = 160` deg/s |
| Jump (`JumpPressed`, `JumpHeld`) | Space | South |
| Roll / dodge / hop (`RollPressed`) | Left Shift | East |
| Attack (`AttackPressed`) | Left mouse button | West (Xbox, PlayStation styles); North on Nintendo-style pads |
| Interact / talk (`InteractPressed`) | E | North (Xbox, PlayStation styles); West on Nintendo-style pads |
| Lock-on (`LockOnHeld`, hold) | Right mouse button | Left trigger > 0.4 |
| Helix (`HelixHeld`, hold) | Q | Left bumper |
| Note A / T / C / G (`NoteA`..`NoteG`) | 1 / 2 / 3 / 4 or J / K / L / ; | While left bumper held: South / East / West / North |
| Sail toggle on the boat (`SailTogglePressed`) | Space | South |
| Boat hop (`BoatHopPressed`) | Left Shift | East |
| Stow / draw staff (`StowPressed`) | R | D-pad down |
| Help (`HelpPressed`) | F1 | Select / View |
| Pause (`PausePressed`) | Escape | Start |
| Crouch (hold) | C or Left Ctrl | — |
| Crouch (toggle) | — | Right stick click |
| Capture mouse | Left click in the window (when no menu is open) | — |

Notes:

- While the Helix button is held on a gamepad the face buttons play notes and do not jump, roll, attack or interact. On keyboard the player controller suppresses jump and roll while the Helix is held.
- `InvertY` flips vertical look for both mouse and stick.
- Nintendo-style pads swap attack and talk so that Y (left) talks and X (top) attacks, and menus confirm with A (right) and go back with B (bottom). Other styles confirm with South and go back with East.
- Additional keys handled outside `GameInput` (F9 delete save, photo mode keys, map, menus) are listed in sections 8 and 9.
- Context-dependent uses of the same buttons: Jump climbs up from a ledge hang and leaps off ladders and trees; Roll lets go of a hold; Attack while swimming is Tide Rush; East is also "dive" (`DiveKey`).

### 3.2 Controller lettering (`GameInput.Style`)

- `PadStyle { Xbox, Nintendo, PlayStation }`. Forced by `GameSettings.PadLayout` (1 = Nintendo, 2 = Xbox, 3 = PlayStation; 0 = auto).
- Auto: a Switch Pro HID device, or a product/manufacturer string containing "pro controller", "nintendo" or "switch" → Nintendo. A DualShock device, or a string containing "dualshock", "dualsense" or "wireless controller" → PlayStation. Otherwise Xbox.

| Position | Nintendo | Xbox | PlayStation |
|---|---|---|---|
| South | B | A | Cross |
| East | A | B | Circle |
| West | Y | X | Square |
| North | X | Y | Triangle |
| Left bumper | L | LB | L1 |
| Left trigger | ZL | LT | L2 |
| Right bumper | R | RB | R1 |
| Right trigger | ZR | RT | R2 |
| View / select | - | View | Share |

### 3.3 Prompt names (`GameInput.*Key`)

`LastUsedGamepad` switches prompts; it changes only on real activity (pad button, trigger > 0.4, stick² > 0.09; or any key, mouse button, mouse delta² > 4).

| Property | Keyboard text | Gamepad text |
|---|---|---|
| `InteractKey` | E | Nintendo: `PadWest` (Y); others: `PadNorth` |
| `AttackKey` | Click | Nintendo: `PadNorth` (X); others: `PadWest` |
| `JumpKey`, `SailKey` | Space | `PadSouth` |
| `HopKey`, `DiveKey` | Shift | `PadEast` |
| `HelixKey` | Q | `PadLeftBumper` |
| `LockOnKey` | Right mouse | `PadLeftTrigger` |
| `StowKey` | R | D-pad down |
| `MenuConfirmKey` / `MenuBackKey` | — | Nintendo: A / B; others: `PadSouth` / `PadEast` |

---

## 4. The Helix music mechanic

Sources: `Core/Music/Helix.cs`, `Core/Music/SongBook.cs`, `Core/Music/BeatClock.cs`, `Game/Music/GameSession.cs`, `Game/Music/HelixController.cs`, `Game/Music/HelixVisual.cs`, `Game/Music/HelixMesh.cs` (mesh generation only), `Core/World/SongOfPlace.cs`. Rhythm assist values are in section 8 (GameSettings).

### 4.1 The four bases (`enum Base : byte { A = 0, T = 1, C = 2, G = 3 }`)

| Base | Pitch | Hz (`Bases.Frequency`) | Default colour RGB 0..1 (`Bases.Color`) | Complement | Keyboard | Gamepad (Helix held) |
|---|---|---|---|---|---|---|
| A | A4 | 440.00 | (0.98, 0.36, 0.33) warm red | T | 1 or J | South |
| T | E5 | 659.25 | (0.99, 0.80, 0.25) gold | A | 2 or K | East |
| C | C5 | 523.25 | (0.30, 0.62, 0.98) sky blue | G | 3 or L | West |
| G | G4 | 392.00 | (0.36, 0.86, 0.45) leaf green | C | 4 or ; | North |

- `Bases.All` order is A, T, C, G.
- Displayed colours come from `GameSettings.HelixColor` so a colour-blind palette can replace the defaults (section 8).
- Base pairing: A↔T, C↔G (`Bases.Complement`).

### 4.2 Codons and songs

- `Codon`: three bases; 64 possible; `Index = (First << 4) | (Second << 2) | Third`; `Complement()` complements each base.
- `Song`: `Id`, `DisplayName`, `Effect` (`SongEffect`), `Bpm`, list of codons. Notation is codons joined by dashes (for example `GAC-CAG`); `NoteCount = codons * 3`.
- `Song.ComplementSong(id)` builds the answer strand (each base complemented), with effect `Restore` and the display name suffixed " (answer)".

Song list (`StarterSongs`, all six notes long):

| Id | Display name | Notes | Bpm field | `SongEffect` | World effect |
|---|---|---|---|---|---|
| `breath` | Song of Breath | GAC-CAG | 96 | `TurnWind` | `WindSystem.SetWindToward(facing)`; HUD "The wind turns with your song." Known from the start |
| `roots` | Song of Roots | ACT-TCA | 84 | `Growth` | `SongPlant` objects grow (bridges, ladders); handled in World via `GameSession.SongPlayed` |
| `still` | Song of Still Waters | CCG-GTA | 72 | `Calm` | `OceanSystem.waveScale` eases to 0.25 over 2 s, holds 30 s, eases back to the previous value over 4 s |
| `morning` | Song of Morning | TAG-GAT | 108 | `Awaken` | Intended to wake guardians and statues. No built-in effect in `HelixController`; reacts only through `GameSession.SongPlayed` subscribers (sections 6 and 7 list the ones in scope) |
| `seeing` | Song of Seeing | ATC-GCA | 90 | `Reveal` | Intended to reveal hidden paths. No built-in effect in `HelixController`; reacts only through `GameSession.SongPlayed` subscribers |
| `mending` | Song of Mending | GGA-ATC | 80 | `Heal` | `Health.Heal(4)` (one heart) |

- The per-song `Bpm` field is stored but the world beat is not changed by it in the files read; the world beat is `GameSession.worldBpm`.
- `SongEffect` values: `None, TurnWind, Growth, Calm, Awaken, Reveal, Heal, Restore`.
- Any system can react to a completed song through the static event `GameSession.SongPlayed(Song song, Vector3 where, Vector3 facing)`. Subscribers found: `SongPlant`, `DarachHorse`, `Neve` (World), `MaestroBoss`, `FortressStage`, `DrownedBell`, `SilenceJelly`.
- Learning: `GameSession.LearnSong(song)` adds it to the `SongBook`, plays `Sfx.SongLearned`, spawns a gold ring (radius 5) and note bursts in the song's colours, and shows "You learned the {DisplayName}!\n{Notation}" for 4 s. `learnAllSongsAtStart` (default false) is a test switch.

### 4.3 Playing (`HelixController`)

- Hold the Helix button to bring the instrument out (`IsOut`). Not available while input is locked, a menu is open, or `PlayerController.IsClimbing` (vault, ladder, hang, tree, riding). While out, Asa moves at 35% speed and cannot jump or roll.
- Each note press: grades timing with `BeatJudge.Grade(session.Beat, AudioSettings.dspTime)`; plays the tone (`GameAudio.PlayNote`); pulses the key (`HelixVisual.Pulse`: scale 1.6 Perfect, 1.3 Great, 1.0 otherwise, decaying at 4 per second); spawns note particles (14 on Perfect, 8 otherwise); broadcasts the note to song stones within `songRadius = 18` m (`SongStone.BroadcastNote`); then feeds the `SongBook`.
- Notes are free: an off-beat note still sounds and still counts toward a song. Timing only changes the feedback grade.
- `RecentNotes` keeps up to 12 notes for 3 s for the HUD. `LastGrade` holds the last grade.
- Releasing the Helix button clears the current phrase.
- `HelixVisual`: `_out` moves toward 1 at 3.5 per second when drawn and toward 0 at 5 per second when put away; the relic (two bead strands, `beadCount = 40`, `relicHeight = 0.62`, `relicRadius = 0.075`, `turns = 2`, `rungCount = 8`) unfolds into four floating keys (`KeyW 0.21`, `KeyH 0.05`, `KeyD 0.3`, spacing `0.27`, tilt `-14` deg). `Celebrate()` on a recognised song spins it faster (decays at 0.8 per second).

### 4.4 Song recognition (`SongBook`)

- History of (note, time). If the gap since the previous note exceeds `PhraseTimeout = 2.5` s the history is cleared first.
- History is trimmed to `max(longest known song, 12)` notes.
- A song is recognised when the last N notes equal its N notes exactly; if several match, the longest wins. On a match the history is cleared and `SongRecognised` fires.
- `PrefixProgress(song)` returns how many trailing notes are a correct start of a song (UI hint).
- On recognition `HelixController` shows the song name for 2 s, spawns a ring (radius 9), raises `GameSession.SongPlayed`, and applies the built-in effect (TurnWind, Heal, Calm).

### 4.5 Listening and answering

- Listening is implemented by `SongStone` (World folder; summarised here because `HelixController` feeds it). A silenced stone sings its phrase every 7 s while the player is within its `hearRadius` and shows: "The stone is singing... hold {Helix key} and answer it with the matching notes. (A answers T, C answers G)".
- The player answers with the complement strand (`ComplementSong`). Every note played within `songRadius` 18 m is sent to nearby stones; a correct answer restores the stone: `Sfx.Restore`, ring radius 10, saturation animated 0 → 1.2 over 2 s, the local `SongZone`'s `SongOfPlace` is raised by the stone's `restoreAmount`, and the stone may teach a song (`teachesSongId`).
- `SongOfPlace` (Core): per-place value 0 (silenced: grey, still, quiet) to 1 (restored). `Silence = 1 - Current`. `Current` eases toward `Target` with `SmoothFactor(dt, EaseTime / 3)`, `EaseTime = 2.5` s; `FullyRestored` fires when it reaches 0.999. It drives the shader global `_GR_Silence`.
- There is no separate "listening mode" input in the files read; listening is proximity-based.

### 4.6 Beat clock (`BeatClock`, `GameSession`)

- `GameSession.worldBpm = 96`. `Beat = new BeatClock(worldBpm)`, 4 beats per bar (`BeatsPerBar = 4`). Seconds per beat = `60 / Bpm` = 0.625 s at 96.
- Time source: the audio DSP clock. `Beat.SetTime(AudioSettings.dspTime)` every frame (execution order -100), so the beat is sample-accurate with the music and independent of frame rate and time scale.
- `BeatAt(time) = (time - originTime) / SecondsPerBeat`; `BeatPhase` = fractional part (0 = on the beat); `BeatIndex`, `BarIndex`.
- `SetBpm(bpm, atTime)` changes tempo while keeping the current beat position continuous.
- `OffsetFromNearestBeat(time)` = signed seconds from the nearest beat (negative = early). `IsOnBeat(time, window)`, `Accuracy(time, window)` (1 at the beat, 0 at the window edge).

### 4.7 Beat judging (`BeatJudge`)

| Grade | Base window (± seconds from the nearest beat) | Damage multiplier (`DamageMultiplier`) |
|---|---|---|
| Perfect | `BasePerfectWindow = 0.05` | 1.5 |
| Great | `BaseGreatWindow = 0.09` | 1.25 |
| Good | `BaseGoodWindow = 0.14` | 1.1 |
| Miss | outside | 1.0 |

- Effective windows = base × `BeatJudge.Assist` (static, default 1.0). The `RhythmAssist` setting writes it: 0 Off = 1.0, 1 Wide = 1.3, 2 Widest = 1.6 (section 8.2). Resulting Perfect / Great / Good windows: Off ±0.05 / 0.09 / 0.14 s; Wide ±0.065 / 0.117 / 0.182 s; Widest ±0.08 / 0.144 / 0.224 s.
- Off-beat play is never punished; on-beat play is rewarded.

---

## 5. Staff ("sword") combat

Sources: `Core/Combat/Combat.cs` (`Health`, `CombatTuning`, `ComboChain`, `ParryWindow`), `Game/Combat/SwordController.cs`, `Game/Combat/LockOnTarget.cs`, `Game/Combat/HitReaction.cs`, `Game/Combat/StaffSling.cs` (staff rest pose on the back; visual only), `Game/FX/CombatFX.cs` (hit-stop; see section 11).

### 5.1 Health (`Health`)

- Quarters: `MaxQuarters = hearts * 4`. Player starts with 3 hearts = 12 quarters.
- `Damage(quarters, invincibility)` is rejected while `InvincibleTime > 0` or dead. The player passes 1.5 s invincibility.
- `Heal(quarters)`, `AddHeartContainer()` (+4 max and refill), `Revive(quarters)`.
- Events `Changed(current, max)`, `Died`.

### 5.2 Tuning (`CombatTuning` defaults)

| Field | Value | Meaning |
|---|---|---|
| `SwingDuration` | 0.42 s | Basic swing length |
| `ChainTime` | 0.33 s | Point in a basic swing where a buffered press starts the next swing |
| `HitStart` / `HitEnd` | 0.10 / 0.22 s | Active hit window of a basic swing (scaled by duration / `SwingDuration` for other swings) |
| `FinisherDuration` | 0.6 s | Finisher length |
| `ComboLength` | 3 | Basic swings before the finisher (the finisher is swing 4) |
| `BasicDamage` | 1 quarter | |
| `FinisherDamage` | 2 quarters | |
| `SpinDamage` | 3 quarters | |
| `PlungeDamage` | 2 quarters | |
| `HitStopNormal` | 1/30 s | Hit-stop on a basic hit |
| `HitStopFinisher` | 4/30 s | Hit-stop on finisher, spin, plunge hits and on a parry |
| `HitStopKill` | 6/30 s | Defined; the kill path uses `CombatFX.FinishingBlow` (hit-stop 0.1 s, 0.16 s for a boss) |
| `HurtStagger` / `HurtInvincibility` | 0.5 / 1.5 s | Reference values (player uses 0.5 s input lock, 1.5 s invincibility) |
| `ParryLeadTime` | 0.05 s | Parry accepted this long before the window starts |
| `ParryBeatBonus` | 0.08 s | Extra time on both ends of the parry window when the press is on the beat |
| `SpinChargeTime` | 0.7 s | Hold time (from the press) for a full spin charge |
| `SpinDuration` | 0.55 s | Spin attack length |
| `PlungeDuration` | 0.5 s | Recovery after a plunge lands |
| `PerfectBonusTime` | 3 s | How long a perfect-dodge bonus waits |

### 5.3 Combo chain and buffering (`ComboChain`)

- `PressAttack(time, clock)`: if not swinging, starts swing 1; otherwise stores one buffered press (`_buffered`, with its press time). The buffer lasts for the whole current swing.
- `Tick(dt)`: when a press is buffered and `SwingTime >= ChainTime` during a basic swing, the next swing starts immediately (graded with the buffered press time). Swings 1–3 are `Basic`; swing 4 (`ComboIndex > ComboLength`) is `Finisher`.
- Finisher, Spin and Plunge are terminal: presses during them are dropped. When a swing reaches its duration with nothing buffered the combo ends (`ComboIndex = 0`, `ComboEnded`).
- One hit per target per swing (`_struck` set); for arc swings `RegisterHit` closes the hit window after the first frame that touches anything.
- Movement while attacking: `MoveSpeedScale` = 0.15 while the staff is planted after a plunge, 0.5 while spinning, 0.4 while charging, else 1.

### 5.4 Beat bonus

- Each swing is graded when it starts: `BeatJudge.Grade(clock, press time)` using the audio DSP time of the press.
- Damage = `round(base * multiplier)` (round half away from zero), minimum 1. Multipliers: Perfect 1.5, Great 1.25, Good 1.1, Miss 1.0.

| Swing | Base | Good (×1.1) | Great (×1.25) | Perfect (×1.5) |
|---|---|---|---|---|
| Basic | 1 | 1 | 1 | 2 |
| Finisher | 2 | 2 | 3 | 3 |
| Spin | 3 | 3 | 4 | 5 |
| Plunge | 2 | 2 | 3 | 3 |

- A Perfect hit also raises the hit sound pitch (1.25), uses gold sparks (22 instead of 14), rumble ×1.3, and enemy knockback ×1.2.
- Perfect dodge: an enemy attack that would have landed during the roll's 0.25 s (or Tempo Dash's 0.3 s) invincibility calls `ComboChain.GrantPerfectBonus()`: the next swing started within 3 s is graded Perfect. Feedback: slow motion `CombatFX.SlowMo(0.3, 0.3, 0.2)`, screen flash, ring, FOV kick 3, message "Perfect dodge! Your next strike lands on the beat."

### 5.5 Hit shapes (`SwordController`)

| Attack | Shape | Numbers |
|---|---|---|
| Basic / finisher | Overlap sphere at `position + up 0.8 + facing * (reach * 0.5)`, radius `reach * 0.75`; target must be within `arcDegrees / 2` of facing unless closer than 0.6 m | `reach = 1.7`, `arcDegrees = 110` |
| Finisher slam | At 42% of the finisher the staff hits the ground 1.5 m ahead: dust, ring (radius 4.5), shake 0.1. Effects only, no extra damage | |
| Spin | Overlap sphere radius `spinRadius = 2.5` centred on Asa, active from 8% to 90% of the spin; a target is hit when the staff sweeps past it (within 65 deg of the staff direction) or it is closer than 0.6 m, and anything left is hit after 80% | body rotates -360 deg |
| Plunge | Overlap sphere radius `plungeRadius = 2.4` at the landing point, all around | |

- Targets implement `IHittable.TakeHit(int damage, Vector3 from, SwingInfo swing, out bool killed)`.
- Impact feedback: hit sound, rumble, sparks (30 heavy, 22 perfect, 14 normal), camera shake 0.12 heavy or 0.05 light, then hit-stop `HitStopFor(swing)` (1/30 s basic, 4/30 s other). A kill plays `CombatFX.FinishingBlow`.

### 5.6 Spin attack (charged)

- Holding attack after a press: after 0.2 s held, charging starts; `Charge01 = holdTime / 0.7`. Requires feet on the ground, not rolling, no Helix.
- Released at full charge: `Spin` (0.55 s, 3 quarters base). If the release is within the Great window (`BeatJudge.GreatWindow`, 0.09 s × assist) it is forced Perfect and shows "Perfect spin!". Released early: fizzles, no attack.
- The initial press still performs a normal swing.

### 5.7 Plunge (jump attack)

- Attack in `Air` with no ground within `plungeMinHeight (0.7) + 0.1` m below, and no finisher/special in progress.
- Rise phase: knockback 1.2 m/s forward, 4.5 m/s up for 0.16 s. Drop phase: 0.6 m/s forward, -22 m/s vertical.
- On landing: `Plunge` swing (graded at the landing time), area hit radius 2.4, ring radius 6.5, shake 0.16, then 0.5 s planted (movement × 0.15). Cancelled by swimming or after 3 s.

### 5.8 Parry

- On an attack press, `EnemyRegistry.FindParryable(position, 3.6)` looks for an enemy within 3.6 m whose attack is currently parryable; `TryParry(onBeat)` is called with `onBeat = clock.IsOnBeat(now, BeatJudge.GoodWindow)`.
- `ParryWindow(Start, End)` (times from the enemy attack's start): the prompt shows from `Start - 0.05` to `End`; a press is accepted from `Start - 0.05 - bonus` to `End + bonus`, with `bonus = 0.08` s if on the beat.
- A successful parry replaces the swing for that press: parry sound, rumble, shake 0.12, sparks and ring, hit-stop 4/30 s. What the enemy does when parried is per enemy (section 6).

### 5.9 Lock-on (`LockOnTarget`, `PlayerController.UpdateLockOn`)

- Hold the lock-on button. Candidates are all enabled `LockOnTarget` components within `lockOnRange = 14` m and within 100 deg of the camera's forward direction.
- Score = `distance * 1.2 + angle * 0.05 - priority`; lowest wins. `priority` is raised by enemies while they are fighting Asa.
- The lock is held until the button is released, the target is disabled, or it is further than `14 * 1.3 = 18.2` m. There is no target switching input.
- `markerHeight` (default 2) positions the HUD reticle and tells the camera how large the target is.
- Effects on movement: strafe at 3.6 m/s facing the target, side hop and backflip on Jump (section 1).

### 5.10 Staff stow

- R / D-pad down toggles the staff between the hand and the back (`Stowed`). It is forced onto the back on the boat, while climbing or riding, and in water. An attack press draws it and swings in one move.

### 5.11 Enemy hit reaction helper (`HitReaction`)

Shared by enemies for knockback and the "colour bleed" on hit.

- Knock speed by swing (`KnockFor`): Basic 3.6, Finisher 6.5, Spin 8, Plunge 6 m/s; × 1.2 on Perfect; × the enemy's `Weight`. Velocity decays with `exp(-9 dt)`; a wall stops it.
- Hop: 0.26 s / 0.13 m (light) or 0.36 s / 0.32 m (heavy). Wobble: squash-stretch spring amplitude 0.18 (light) or 0.28 (heavy), `exp(-7.5 t) * cos(34 t)`. Tilt: 15 or 24 deg, `exp(-9 t) * cos(18 t)`.
- Saturation written to the material (`_Saturation`): `BaseSaturation 0.05 + LingerAtLowHp 0.14 * hpLost + bleed * lerp(BleedAtFullHp 0.35, BleedAtLowHp 1.05, hpLost)`; `bleed` starts at 1 on each hit and decays at 3.2 per second. Enemies are grey and flash with colour as they are struck; lower health leaves more colour.

---

## 6. Enemies, bosses and stealth

Source folders: `unity-package/Runtime/Game/Combat/` and `unity-package/Runtime/Game/Stealth/`.

Units and shared rules used throughout this section:

- Player health is in quarter-hearts (`Health`, 4 quarters = 1 heart). Every enemy `...Damage` field below is in quarter-hearts.
- Enemy `hitPoints` are plain integers reduced by the staff's damage value. Staff damage (from `CombatTuning`): `BasicDamage = 1`, `FinisherDamage = 2`, `SpinDamage = 3`, `PlungeDamage = 2` (before the beat multiplier; see section 5.4).
- Beat grades: `BeatGrade { Miss, Good, Great, Perfect }`. Swing kinds: `SwingKind { Basic, Finisher, Spin, Plunge }`.
- Any `PlayerController.TakeDamage(quarters, from)` that lands: 1.5 s invincibility, knockback `Motor.ApplyKnockback((away.x*4, away.z*4), 4.5f)` away from `from` (4 m/s horizontal, 4.5 m/s upward), 0.5 s hurt timer. A roll's invincibility negates it and counts as a perfect dodge.
- Enemy knockback when struck (`HitReaction.KnockFor`, m/s before weight): Basic 3.6, Finisher 6.5, Spin 8, Plunge 6; x1.2 on a Perfect grade; multiplied by the enemy's weight (given per enemy). Light enemies also hop (0.13 m basic, 0.32 m heavy, scaled by weight).
- Parry windows use `ParryWindow(start, end)` measured from the attack's wind-up start. `CombatTuning.ParryLeadTime = 0.05` (prompt shows, and the parry is accepted, 0.05 s before `start`); `ParryBeatBonus = 0.08` (an on-beat parry widens both ends by 0.08 s).
- "Freed" enemies are never destroyed. They change to a `Freed` state, regain colour (`_Saturation` shader property from `0.05` grey to about `1.15`) and become harmless.
- No enemy in these files respawns. Freed state persists through `SaveSystem` (list `freed`, keyed by GameObject name, for `SilentHusk`, `MuteWisp`, `GreyWarden`; restored by `SendMessage("SetFreedImmediate")`). The Maestro and the song jar persist through `WorldFlags`.
- Nothing is spawned at runtime from prefabs. All enemies are placed at edit time by the editor scene builder (`Editor/PrototypeSceneBuilder*.cs`), which adds the component and sets fields. None of these classes has a `Create`/`Spawn` static method except the projectiles/attack objects noted below.
- Sounds are `GameAudio.Play(GameAudio.Sfx.X, position, volume, pitch)`; the Sfx key names are listed per enemy.

### Summary table

| Enemy | Health | Contact/attack damage (quarter-hearts) | Key speeds | Freed by | Drops |
|---|---|---|---|---|---|
| Silent Husk (`SilentHusk`) | `hitPoints = 5` | Strike `attackDamage = 2` | `moveSpeed = 2.4` m/s; lunge 5 m/s; dodge 7.5 m/s | HP to 0 (staff hits, parry deals 2) | 1 pickup: Heart if player hurt, else SongShard |
| Shield Husk (`SilentHusk.shielded`) | builder sets `hitPoints = 6` | Shield bash `attackDamage = 2` | `moveSpeed = 2.4`; lunge 7 m/s; turn `shieldTurnSpeed = 95` deg/s | HP to 0 (side/back hits, finisher, Perfect hits, or after parrying the bash) | Same as husk; shield falls off |
| Husk Camp (`HuskCamp`) | none (cleared when all `members` freed) | none | n/a | All member husks freed for 1.6 s | `rewardShards = 3` SongShards + `rewardHearts = 2` Hearts |
| Mute Wisp (`MuteWisp`) | `hitPoints = 4` | Orb `orbDamage = 2` | hover move 2.2 m/s; idle 1.2 m/s; orb flight = 2 beats | HP to 0 (batted orb deals 1, or 2 on Perfect; staff hits while stunned) | 1 pickup: Heart if player hurt, else SongShard |
| Grey Warden (`GreyWarden`) | `hitPoints = 30`; phase 2 at `_hp <= 15` | `sweepDamage = 4`, `slamDamage = 4`, `shockDamage = 3` | `moveSpeed = 2.1` m/s (phase 2: x1.25 and /0.78); shockwave `shockSpeed = 7.5` m/s | HP to 0 | 3 Hearts + 2 SongShards |
| The Maestro (`MaestroBoss`) | `hitPoints = 40`; phase 2 at <= 24, phase 3 at <= 10 | `noteDamage = 2`, `shockDamage = 2`, `columnDamage = 2`, `repelDamage = 2`, `greyFloorDamage = 1` | notes arrive on the beat (flight 2.0 or 1.5 beats); shockwave 9 m/s | HP to 0; final blow must be Perfect | none (triggers ending) |
| Hush Sentry (`HushSentry`) | none (cannot be hit) | none; catch = respawn at checkpoint | `walkSpeed = 1.45`, `runSpeed = 3.7` m/s | Opening the song jar (`CalmAll`) | none |
| Searchlight (`Searchlight`) | none | none; catch after `catchTime = 1.35` s in beam | sweep period `sweepPeriod = 10` s; track `trackTurnSpeed = 30` deg/s | Opening the song jar (`CalmAll`) | none |

"Elder variant" of the Silent Husk: not found in the source. The only husk variant in `SilentHusk.cs` is the shield variant (`shielded`).

---

### 6.1 SilentHusk (Silent Husk and Shield Husk) — `Combat/SilentHusk.cs`

`public sealed class SilentHusk : MonoBehaviour, IHittable, IEnemyStatus, IParryable`. Looks like a grey hollow creature with two glowing eye renderers named "Glint"; the shield variant carries a driftwood shield child.

**Fields (defaults)**

| Field | Value | Meaning |
|---|---|---|
| `hitPoints` | 5 | builder sets 6 for shield husks |
| `attackDamage` | 2 | quarter-hearts |
| `sightRange` | 11 | metres |
| `sightAngle` | 150 | full cone, degrees (half = 75) |
| `callOutRadius` | 10 | idle husks alerted in this radius |
| `ringDistance` | 2.6 | circling distance |
| `moveSpeed` | 2.4 | m/s |
| `attackRollInterval` | 1.2 | s between attack rolls |
| `attackChance` | 0.5 | builder sets 0.45 for shield husks |
| `windUpTime` | 0.7 | s |
| `strikeTime` | 0.25 | s |
| `recoverTime` | 0.6 | s (x1.3 = 0.78 s for shield husk) |
| `strikeReach` | 2.9 | m |
| `parryStart` / `parryEnd` | 0.35 / 0.7 | s from wind-up start |
| `feintChance` | 0.2 | not for shield husks |
| `dodgeChance` | 0.2 | not for shield husks |
| `shieldArc` | 120 | degrees, total frontal arc |
| `shieldOpenTime` | 1.5 | s |
| `shieldTurnSpeed` | 95 | deg/s while circling |

- `DisplayName`: "Silent Husk" or "Shield Husk". `IsBoss = false`. Health bar at `transform.position + up * 2.25`, shown when hurt and (not Idle or hurt within the last 3 s).
- Hit reaction weight: 1.0 (shield husk 0.7), hops.
- Lock-on priority: 0 in Idle/Freed, 6 while attacking, 3 otherwise.

**States** `enum State { Idle, Surprised, Circle, WindUp, Strike, Recover, Stagger, Freed, Dodge }`

| State | Behaviour | Leaves when |
|---|---|---|
| Idle | Drifts back to `_home` at `moveSpeed * 0.5` (1.2 m/s), stops within 0.5 m | Player within `sightRange` and within `sightAngle/2` of forward and not on boat -> Surprised + `CallOut()`. Or a pending `Alert` timer expires and player is not on boat and within `sightRange * 2.2` (24.2 m) -> Surprised with `_engagedUntil = now + 5 s`. Hit while Idle -> Surprised + `CallOut()` |
| Surprised | Faces player (rate 10); body stretches | After 1.0 s -> Circle, first roll at now + `attackRollInterval` |
| Circle | Faces player (shield husk: capped at `shieldTurnSpeed`). Moves at `moveSpeed` along `dir*radial + tangent*0.55 (0.3 shield) + Separation()*0.8`, where radial = clamp(dist - ring, -1, 1) and ring = `ringDistance` (+1.4 if another husk is attacking). 0.4% per-frame chance to flip circle direction. Separation pushes away from husks closer than 2.2 m | Player on boat, or dist > `sightRange * 1.6` (17.6 m) and past `_engagedUntil` -> Idle. Dodge check -> Dodge. Every `attackRollInterval`: if `Random < attackChance` and dist < `ringDistance + 1.5` (4.1 m) and `AttackTokens.TryTake(this)` -> WindUp (feint flag set with `feintChance` for non-shield) |
| WindUp | Tracks player only for the first 0.33 s (rate 10, shield 6). Eyes flare. Feint: at `windUpTime * 0.55` (0.385 s) cancels to Circle, hops back 0.3 m, next roll in 0.45 s; no parry prompt during a feint | At `windUpTime` (0.7 s) -> Strike. Parried -> Stagger |
| Strike | Lunges forward at 5 m/s (shield 7 m/s). Damage check once at 0.08 s (a window of 1.5 frames): if dist < `strikeReach` and player within 70 degrees of forward -> `TakeDamage(attackDamage)` | At `strikeTime` (0.25 s) -> Recover |
| Recover | Stands | After `recoverTime` (0.6 s; shield 0.78 s) -> Circle |
| Stagger | Reels | After `_staggerTime` (0.8 s default; `shieldOpenTime` 1.5 s after a parried bash) -> Circle |
| Dodge | Moves along `_dodgeDir` at `7.5 * (1 - t/0.35)` m/s for 0.35 s. Hits during the first 0.3 s whiff (return false) | After 0.35 s -> Circle, next roll no sooner than 0.3 s |
| Freed | Wanders a 3 m circle round `_home` at 1.2 m/s; harmless | never |

`_engagedUntil` is also set to now + 3 s by `CallOut()` and by every hit taken.

**Dodge trigger (`TryDodge`)**: only in Circle, not shielded; when the player's `ComboChain` starts a new swing (`ComboIndex` changes), dist <= 3.4 m, `SwingTime <= 0.12`, the player's facing is within 50 degrees of the line to the husk, and `Random < dodgeChance`. Direction = away from player + 0.6 sideways (random side). Sfx `Roll`.

**Call-out (`CallOut`)**: every Idle husk within `callOutRadius` gets `Alert(Random 0.25..0.7 s)`. If any were alerted: Sfx `HuskAlert` and a ring effect.

**Attack token**: only one enemy may hold `AttackTokens` at a time (see 6.9). Released on leaving WindUp/Strike/Recover.

**Parry (`TryParry(bool onBeat)`)**

- Valid only in WindUp, not a feint, and `ParryWindow(parryStart, parryEnd).Accepts(_stateTime, tuning, onBeat)`: 0.30 s to 0.70 s off-beat; from 0.22 s on-beat (the state ends at 0.70 s).
- Plain husk: -> Stagger (0.8 s), `Damage(2)`, knockback strike 3 m/s (heavy).
- Shield husk (shield not dropped): `_guardOpenUntil = now + shieldOpenTime`, -> Stagger for `shieldOpenTime` (1.5 s), `Damage(1)`, HUD "Its shield is wide open! Strike now!".

**Taking hits (`TakeHit`)**

- Ignored when Freed or in the first 0.3 s of Dodge.
- `finisher = swing.Kind != Basic`; `perfect = swing.Grade == Perfect`.
- Shield husk with `GuardUp` (shielded, shield not dropped, not Freed, past `_guardOpenUntil`): a hit from within `shieldArc/2` (60 degrees) of its forward that is neither a finisher nor Perfect is blocked (Sfx `Parry` + `Bonk`, husk shoved 0.15 m, next attack roll pulled to within 0.3 s, hint message at most every 6 s). A frontal finisher opens the guard for 1 s and still damages.
- Plain husk "learned block": hits are counted per cut key (`9` for finishers, else `swing.Index % 2`). When a key already has 2 hits and the husk is not in Stagger/WindUp and the hit is not Perfect, the hit is blocked (count reset, Sfx `Parry`, HUD "It blocked! Mix up your swings, or strike on the beat.").
- Otherwise: Sfx `HuskHurt`, white flash, `Damage(damage)`, knockback. If not freed: Idle -> Surprised + call-out; otherwise -> Stagger 0.8 s (except during WindUp or a shield husk's long open stagger).
- Beat interaction: Perfect hits bypass both the shield and the learned block.

**Freed sequence (`Free()` coroutine, when `_hp <= 0`)**

1. Enter Freed; `Pickup.Spawn(position + up*0.6, Pickup.IsPlayerHurt() ? Heart : SongShard)` (always exactly one).
2. Lock-on target disabled; shield dropped (unparented, Rigidbody mass 2, tossed; kinematic after 4 s).
3. Sfx `Restore` and `HuskFreed`; colour burst (Helix palette, 48 particles) and ring.
4. `SongZone.At(position).Place.RestoreBy(0.1f)` if in a song zone.
5. Over 1.5 s: saturation lerps from current bleed value to 1.15, scale pulses to 1.15x and back.
6. HUD "Its song returned. It is free."

`SetFreedImmediate()` (from save): Freed state, saturation 1.15, shield laid on the ground, no effects or reward.

**Sounds**: `HuskAlert` (Surprised, call-out), `HuskWindup` (WindUp; pitch 0.85 for shield), `HuskHurt`, `HuskFreed`, `Restore`, `Parry`, `Bonk`, `ShieldBlock` (bash connects, shield drop), `Roll` (dodge).

**Placement**: editor builder `EnemiesBuildHusk(Mats m, Vector3 p, string name, bool shield, float yaw)` adds `SilentHusk` + `LockOnTarget` (`markerHeight = 2.1`). Day/night rules: none. Save: name in `freed` list.

### 6.2 HuskCamp — `Combat/HuskCamp.cs`

A driftwood tent, cold campfire, grey totem and small chest guarded by husks.

| Field | Default |
|---|---|
| `campId` | "camp" (comment: for saves and debugging; not written to the save by this class) |
| `members` | `SilentHusk[]` |
| `rewardShards` | 3 |
| `rewardHearts` | 2 |
| `clearedMessage` | "The camp's song returns! Its fire burns bright again." |

- `Cleared` (bool). Props start at saturation 0.05.
- Priming: waits until `SaveSystem.Loaded` (max 300 frames; 3 frames if there is no active SaveSystem). If all members are already Freed at that point, calls `SetClearedImmediate()` (no reward).
- Clear condition: `AllFreed()` (at least one non-null member and all in `State.Freed`) continuously for 1.6 s -> `Celebrate()`.
- `Celebrate()` sequence: Sfx `Restore` + `SongLearned`; camera shake 0.12; HUD `clearedMessage` (3 s); `SongZone...RestoreBy(0.08f)`; 3 colour bursts + rings down the totem; saturation 0.05 -> 1.15 over 1.2 s with totem scale pulse; fire lights (sparks, Sfx `Bonk`, flame/ember particles, point light range 7, intensity 1.6 with Perlin flicker); wait 0.5 s; chest lid swings open -105 degrees over 0.35 s; Sfx `SongLearned`; `Pickup.SpawnBurst(drop, SongShard, rewardShards)` and `Pickup.SpawnBurst(drop, Heart, rewardHearts)` at `rewardPoint`.
- `SetClearedImmediate()`: coloured, lid open, fire lit, no rewards.
- Save: no own key; state is derived from members' freed state on load.
- Placement: editor builder `EnemiesBuildCamp(Mats m, string name, string id, Vector3 centre, float yaw, Func<Vector3,Vector3> ground, int husks, int shieldHusks, float scale)`. Calls found: "Husk Camp West" (`camp-west`, 2 husks + 1 shield husk, scale 1), "Husk Camp Island 2" (`camp-island2`, 1 + 1, scale 0.85; scale < 0.95 sets `rewardShards = 2`, `rewardHearts = 1`), and a wilds camp with `campId = "wilds-ruins"` (3 shards, 2 hearts).

### 6.3 MuteWisp and SilenceOrb — `Combat/MuteWisp.cs`

`public sealed class MuteWisp : MonoBehaviour, IHittable, IEnemyStatus`. A hovering wisp with a tattered tail (child named "Tail").

| Field | Value |
|---|---|
| `hitPoints` | 4 |
| `orbDamage` | 2 (quarter-hearts) |
| `sightRange` | 17 m (distance only, no cone) |
| `keepDistance` | 8 m |
| `hoverHeight` | 3.1 m above ground |
| `stunnedHeight` | 1.15 m |
| `stunTime` | 2.6 s |
| `beatsBetweenShots` | 4 beats |

- `DisplayName = "Mute Wisp"`, `IsBoss = false`, bar at `position + up*1.3` when hurt and not Freed. Hit reaction weight 1.3, hops. Lock-on priority 0 in Idle/Freed, else 2.
- Beat source: `GameSession.Instance.Beat.BeatIndex`; fallback `floor(Time.time / 0.625)`. `SecondsPerBeat` fallback 0.625 s.

**States** `enum State { Idle, Alert, Hover, Charge, Stunned, Freed }`

| State | Behaviour | Leaves when |
|---|---|---|
| Idle | Moves back to `_home` at 1.2 m/s; height eases to `hoverHeight` | dist < `sightRange` and player not on boat -> Alert |
| Alert | Faces player. Sfx `HuskAlert` (pitch 1.7) on entry | after 0.7 s -> Hover with `_beatsUntilShot = 2` |
| Hover | Faces player; `Keep()`: moves at 2.2 m/s along `dir * clamp(dist - keepDistance, -1, 1) * 1.4 + tangent * 0.6`; will not go more than 18 m from `_home`; 0.3% per-frame chance to flip strafe direction | dist > `sightRange * 1.5` (25.5 m) or on boat -> Idle. On each beat `_beatsUntilShot--`; at <= 0 with dist < `sightRange` -> Charge |
| Charge | `BeginCharge()`: creates `SilenceOrb` at the muzzle (`forward*0.75 + down*0.1`), `_chargeBeats = 2`, Sfx `ChargeUp`. Orb stays at the muzzle and grows to scale 0.42 | After 2 beats -> `Fire()`, then Hover with `_beatsUntilShot = beatsBetweenShots` |
| Stunned | Sinks to `stunnedHeight`, spins; held orb pops | after `stunTime` -> Hover with `_beatsUntilShot = 3` |
| Freed | Drifts a ~4 m loop round home at 1.5 m/s at `hoverHeight + 0.8`, emits notes | never |

**Fire**: target = player position + up*1.0 at the moment of firing; `orb.Launch(target, SecondsPerBeat * 2, orbDamage)` so the orb arrives exactly two beats later. Sfx `WispOrb`.

**Taking hits**

- `TakeHit`: only when not Freed and `transform.position.y - _groundY <= 2.4` (i.e. effectively only while Stunned). Sfx `HuskHurt`, `Damage(damage)`, knockback.
- `HitByOrb(int damage)` (batted orb reaches it): Sfx `HuskHurt`, sparks, shake 0.06, `Damage(damage)`, knock strike 3 m/s. If that frees it, `CombatFX.FinishingBlow(position)` plays. Otherwise -> Stunned, HUD "It's down! Strike it while it's dazed."

**Freed sequence (`Free()`)**: Enter Freed; `Pickup.Spawn(position, IsPlayerHurt ? Heart : SongShard)`; lock-on off; held orb popped; Sfx `Restore` (pitch 1.2) + `HuskFreed` (pitch 1.5); colour burst (40) and notes (10); `SongZone...RestoreBy(0.08f)`; saturation -> 1.2 over 1.4 s; HUD "The wisp sings again." `SetFreedImmediate()`: Freed, saturation 1.2, no effects.

**SilenceOrb** (`public sealed class SilenceOrb : MonoBehaviour, IHittable`)

- `public static SilenceOrb Create(MuteWisp owner, Vector3 at, Material core, Material halo)`: sphere, start scale 0.05, trigger `SphereCollider` local radius 0.8, optional halo child (scale 1.7).
- `Launch(Vector3 target, float flightTime, int damage)`: velocity = (target - position) / max(0.2, flightTime).
- In flight: for the first 0.6 s it homes slightly on the player (lerp rate 2). Hits the player within 0.65 m of `player + up*0.9` -> `TakeDamage(_damage, orbPosition)`, pops. Pops on any non-trigger scenery (linecast), or after 6 s.
- Batted (`TakeHit` while in flight and not yet returned): `_returned = true`; speed = `max(|velocity|, 6) * (Perfect ? 2.4 : grade != Miss ? 1.9 : 1.5)` toward the owner; `_damage = Perfect ? 2 : 1`; then homes on the owner (lerp rate 8) and calls `owner.HitByOrb(_damage)` within 0.9 m. Sfx `Parry`; HUD "On the beat!" on Perfect.
- `Pop()`: sparks, Sfx `HuskHurt` (pitch 2), destroy.

Placement: editor builder adds `MuteWisp` + `LockOnTarget` (`markerHeight = 0.85`) and assigns `orbMaterial`, `orbHaloMaterial`. No day/night rules.

### 6.4 GreyWarden (mini-boss) — `Combat/GreyWarden.cs`

`public sealed class GreyWarden : MonoBehaviour, IHittable, IEnemyStatus, IParryable`. A kneeling stone-armoured guardian with detachable armour plates (`armorPlates`) and "Glint" eyes.

| Field | Value |
|---|---|
| `hitPoints` | 30 |
| `sweepDamage` | 4 |
| `slamDamage` | 4 |
| `shockDamage` | 3 |
| `wakeRange` | 10 m |
| `leashRange` | 26 m (from `_home`) |
| `moveSpeed` | 2.1 m/s |
| `sweepReach` | 4.4 m |
| `sweepArc` | 150 degrees (half = 75) |
| `sweepWindUp` | 1.0 s |
| `parryStart` / `parryEnd` | 0.55 / 1.0 s |
| `slamWindUp` | 1.15 s |
| `shockSpeed` | 7.5 m/s |
| `shockRange` | 11 m |
| `staggerTime` | 2.2 s |

- `DisplayName`: "The Grey Warden" (phase 2: "The Grey Warden  -  unbroken song"). `IsBoss = true`. Bar shown in every state except Dormant and Freed, at `position + up*4.2`. Hit reaction weight 0.25, no hop. Lock-on priority 8, enabled except Dormant/Freed.
- `_tempo`: 1.0 in phase 1, 0.78 in phase 2. All wind-up/recover timings and the parry window are multiplied by `_tempo`; walk speed is divided by it.

**Day/night rule**: `public static bool DarkEnough => DayNightCycle.Instance == null || DayNightCycle.Instance.NightAmount > 0.35f`.

- Dormant and not dark: all renderers and colliders disabled (`SetDayHidden(true)`), lock-on off; dust and Sfx `WardenRoar` (quiet) if the player is within 60 m when it sinks or rises.
- Wakes only when dark.
- If it becomes day while in Stalk, Recover or Rising: walks to `_home` at `moveSpeed * 1.2` and `ReturnToDormant()` when within 0.6 m (immediately if Rising).
- A Freed warden is always visible.
- `KeepSleepingByDay()`: for a warden whose component is disabled by the story (`ChapterOne` calls it every frame); applies the same hide/show.

**States** `enum State { Dormant, Rising, Stalk, SweepWindUp, Sweep, SlamWindUp, Slam, Recover, Stagger, Shatter, Freed }`

| State | Behaviour | Leaves when |
|---|---|---|
| Dormant | Kneeling statue; cannot be hit | dark and dist < `wakeRange` and player not on boat -> Rising |
| Rising | Sfx `WardenRoar`, shake 0.2, dust, HUD "The Grey Warden stirs...", cinematic (2.5 s), player `InputLocked = true` until the next state. Cannot be hit | after 2.2 s -> Stalk, `_nextAttack = now + 0.8` |
| Stalk | Faces player (rate 5). If dist > `sweepReach * 0.8` (3.52 m) walks toward player at `moveSpeed / _tempo` | If more than `leashRange` from home or player on boat: walks home at `moveSpeed`; when within 0.5 m of home and (dist > `wakeRange * 1.5` = 15 m or on boat) -> `ReturnToDormant()`. Otherwise when `now >= _nextAttack` and `AttackTokens.TryTake` -> `ChooseAttack` |
| SweepWindUp | Tracks player for the first 55% of the wind-up (rate 6) | at `sweepWindUp * _tempo` -> Sweep. Parry -> Stagger |
| Sweep | Lunges forward 3 m/s. Once per swing, after 0.06 s: if dist < `sweepReach` and within `sweepArc/2` -> `TakeDamage(sweepDamage)` | after 0.3 s -> next combo swing if `_comboLeft > 0`, else Recover |
| SlamWindUp | Tracks player for the first 70% (rate 4). Sfx `HuskWindup` (pitch 0.55) | at `slamWindUp * _tempo` -> `Slam()` |
| Slam | see below | after 0.55 s -> Recover |
| Recover | idle | after `0.9 * _tempo` s -> Stalk, `_nextAttack = now + Random(0.6, 1.4) * _tempo` |
| Stagger | Reeling; hits deal double | after `staggerTime` (2.2 s) -> Stalk (`_nextAttack = now + 0.6`); or after 3 hits taken while staggered -> Stalk (`_nextAttack = now + 0.35`) |
| Shatter | Armour-break pause; cannot be hit | after 1.6 s -> Stalk (`_nextAttack = now + 0.4`) |
| Freed | Kneels, coloured | never |

**Attack choice (`ChooseAttack(dist)`)**: `_attackCount++`. Slam if dist > `sweepReach + 1` (5.4 m) or `_attackCount % 3 == 0`. Otherwise sweep; in phase 2 there is a 60% chance of the three-swing combo (`_comboLeft = 2`).

**Sweep details**

- Single sweep: parryable, full wind-up.
- Combo (phase 2): swing 1 and swing 2 are not parryable and start with `_stateTime = sweepWindUp * _tempo * 0.45` (only 55% of the wind-up remains); swing 3 is parryable with the full wind-up. Each swing can hit once.
- Sfx `HuskWindup` per swing (pitch 0.7 parryable, 0.85 not).

**Parry**

- `CanParry`: in SweepWindUp, `_parryable`, and `ParryWindow(parryStart * _tempo, parryEnd * _tempo)` accepts (phase 1: 0.50 s to 1.00 s off-beat; phase 2: 0.379 s to 0.78 s).
- `TryParry(onBeat)` also succeeds at any time during a parryable SweepWindUp if `onBeat` is true.
- Result: combo cancelled, `_hitsSinceGuard = 0`, -> Stagger, `Damage(onBeat ? 2 : 1)`, knock strike 3 m/s, HUD "Its guard is broken! Strike now!" (phase 2: "Staggered! Strike!").

**Slam (`Slam`)**: impact point `at = position + forward * 2.2`. Sfx `Bonk` + `Land`, shake 0.35, controller rumble if player within 14 m. Player within 2.3 m (horizontal) of `at` takes `slamDamage`. Spawns a shockwave ring at `at`; in phase 2 a second ring 0.55 s later.

**Shockwave**: radius starts 0.3 m, grows at `shockSpeed`, removed past `shockRange`. Drawn as a 72-point ground-hugging line. Hits the player once per ring for `shockDamage` when `|horizontalDistance - radius| < 0.55`, `player.IsOnGround`, and `|player.y - centre.y| < 1.5` (jumping avoids it).

**Taking hits (`TakeHit`)**

- Ignored in Dormant, Freed, Shatter, Rising.
- `opened = (state == Stagger)`.
- Phase 1 not opened (armour), or phase 2 "guarding" (not opened and `_hitsSinceGuard >= 3`): damage is 1 only if `swing.Grade == Perfect`, else 0 (Sfx `Parry`, sparks, hint every 6 s: "Its armour holds. Parry its sweep to break its guard!" / "It's guarding! Parry its swing."). In Stalk this also pulls `_nextAttack` to within 0.25 s.
- Otherwise: damage = `damage * 2` if opened, else `damage` (and `_hitsSinceGuard++`). Sfx `HuskHurt` (pitch 0.6).

**Phase 2 (`ShatterArmour`)**: triggered once when `_hp <= hitPoints / 2` (integer division: 15). Sets `_shattered = true`, `_tempo = 0.78`, `moveSpeed *= 1.25` (2.625 m/s; effective walk speed 2.625 / 0.78 = about 3.37 m/s), enters Shatter. Sfx `WardenRoar` + `Bonk`, shake 0.3, HUD "Its armour shatters!". Each plate is unparented with a Rigidbody (mass 4), thrown outward at 5 to 8 m/s, then sinks and is destroyed after 4 to 6 s.

**Leash reset (`ReturnToDormant`)**: teleports to `_home` pose; in phase 1 HP is restored to `hitPoints`; a shattered warden keeps its current HP.

**Freed sequence (`Free()`)**: Enter Freed; `Pickup.SpawnBurst(position + forward*1.5 + up, Heart, 3)` and `SpawnBurst(..., SongShard, 2)`; token released; lock-on off; shake 0.25; Sfx `Restore` (pitch 0.8) + `HuskFreed` (pitch 0.6); HUD "The Warden remembers its song."; 4 times at 0.35 s intervals: colour burst, ring, `SongZone...RestoreBy(0.08f)`; saturation -> 1.15 over 2 s; Sfx `SongLearned`. `SetFreedImmediate()`: HP 0, plates deactivated, saturation 1.15.

**Other**: `DebugDamage(int)` test hook. Placement: editor builder adds `GreyWarden` + `LockOnTarget` (`markerHeight = 4.3`), assigns `armorPlates` (eight plates) and `shockMaterial`. Save: name in `freed` list. Read by `MusicDirector`, `ChapterOne`, `DemoEnding`, HUD/map/quest tracker (not documented here).

### 6.5 MaestroBoss (final boss) — `Combat/MaestroBoss.cs`

`public sealed class MaestroBoss : MonoBehaviour, IHittable, IEnemyStatus, IWorldFlag`. Singleton `MaestroBoss.Instance`. Fought on a circular terrace in front of the Silent Organ. Every attack is scheduled on the beat via `MaestroBeat` (6.6).

| Field | Value |
|---|---|
| `hitPoints` | 40 |
| `phase2At` | 0.6 -> `ceil(40 * 0.6)` = 24 HP |
| `phase3At` | 0.25 -> `ceil(40 * 0.25)` = 10 HP |
| `noteDamage` | 2 |
| `shockDamage` | 2 |
| `columnDamage` | 2 |
| `repelDamage` | 2 |
| `greyFloorDamage` | 1 |
| `levitateHeight` | 4.2 m |
| `chestHeight` | 2.1 m (`NoteTarget = position + up * chestHeight`) |
| `noteStagger` | 2.6 s |
| `songStun` | 3.5 s |
| `arenaRadius` | 12 m |
| `home`, `arenaCentre`, `checkpoint`, `checkpointYaw`, `pipeMuzzles` | set by the builder |
| `nameColor` | (0.62, 0.4, 0.86) |

- `DisplayName = "The Maestro"`, `IsBoss = true`, bar at `position + up*3.6` in Fight/Stagger/Transition/Reset. Hit reaction weight 0.2, no hop. Lock-on priority 8 during the fight.
- Static API: `FightActive` (true from intro until beaten; music uses it), `MusicIntensity` (phase 1: 0.8, phase 2: 0.92, phase 3: 1.0), event `MaestroDefeated`.
- Save flag: `FlagId = "maestro:defeated"` through `WorldFlags`; `RestoreFlag()` -> `SetDefeatedImmediate()`.
- Phase guard in `Damage`: HP cannot go below `p3 + 1` (11) while in phase 1, below 1 while in phase 2, below 0 in phase 3, so no phase is skipped. Phase 2 starts when phase 1 HP <= 24; phase 3 when phase 2 HP <= 10.

**States** `enum State { Dormant, Intro, Fight, Stagger, Transition, Reset, Defeated }`

| State | Meaning | Transitions |
|---|---|---|
| Dormant | On the organ balcony | `organ.PlayerAtGate` or event `SilentOrgan.ReachedGate`, and `CanBegin` (player alive, not on boat, input not locked, no dialogue/title/menu/ending/cutscene/game-over) -> Intro |
| Intro | Cutscene | -> Fight (`BeginFight`) |
| Fight | Attack pattern runs on beats; staff hits are deflected | batted note or song -> Stagger; HP threshold -> Transition; player dead -> Reset; HP 0 -> Defeated |
| Stagger | Dropped to the floor, vulnerable; staff damage doubled | at `_staggerUntil` -> `Recover()` -> Fight (1 s song immunity) |
| Transition | Phase change; invulnerable | -> Fight with a new `_phaseStartBeat` |
| Reset | Player died | -> Fight |
| Defeated | Ending sequence | terminal |

**Intro sequence (`IntroRoutine`)**: lock player; enable the arena walls (28 invisible box colliders, 7 m tall, on a circle of radius `arenaRadius + 0.5`, layer 2 "Ignore Raycast", removed from the camera collision mask; two faint pulsing rings mark it); move the player to `checkpoint` if outside `arenaRadius - 1.2`; Sfx `ThunderFar`; caption "[The organ's drone falls silent]"; cinematic 2.4 s; he glides from the balcony to `home` in three legs (1.3 s, 3.2 s, 0.6 s) in grey mist; landing dust/ring, Sfx `Land`; monologue via `DialogueBox.Open(DisplayName, introLines, nameColor, ...)` (3 lines; fallback `VoiceLines.Speak(DisplayName, line)` with captions); baton raise 0.8 s, Sfx `WardenRoar`, HUD "The Maestro"; wait 1.3 s; `BeginFight()`; HUD "Swing ON THE BEAT to bat his notes back at him!".

`BeginFight()`: phase 1, HP = `hitPoints`, `_phaseStartBeat = NextDownbeat()` (next multiple of 4 beats).

**Beat pattern (`OnBeat(b)`)**: `rel = b - _phaseStartBeat`, `bar = rel / 4`, `bib = rel % 4` (beat in bar). Runs only in state Fight. A scheduled slam fires on its beat (`_slamBeat`).

| Phase | Name / condition | Pattern |
|---|---|---|
| 1 | Overture (HP 40 down to 25) | Each bar on `bib == 0`: bars 0-2 of every 4 -> `NoteWave(b, 4, 0.0, 2.0)` (4 notes launched on beats b..b+3, each with 2.0 beats of flight). Bar 3 of every 4 -> `StartWindup(b, b + 2)` (baton slam on beat b+2). On `bib` 0 and 2: `TryRepel()` |
| 2 | Crescendo (HP <= 24) | He levitates to `levitateHeight`. No repel. On `bib == 0`, by `bar % 3`: (0) four tracked columns, telegraph at beat b+k, impact b+k+1, k = 0..3; (1) four columns in a ring of radius 3.3 m round the player (telegraph b, impact b+1) then one tracked column on her (telegraph b+2, impact b+3); (2) one column at her position (b -> b+1) plus `PipeNote(0, b, 2.0)` and `PipeNote(1, b + 2, 2.0)` |
| 3 | Finale (HP <= 10) | Back on the floor. Even bars: on `bib == 0`, `NoteWave(b, 4, 0.5, 1.5)` (launched on the off-beat, landing on the beat); when `bar % 4 == 0` and `bar > 0`, `ShuffleZones()`. Odd bars: on `bib` 0 and 2, `StartWindup(b, b + 1)` (two slams per bar). On `bib` 0 and 2: `TryRepel()` |

**Attacks**

- `NoteWave(int b, int count, double offset, double flight)`: creates `count` `MaestroNote`s (size 0.42) in an arc 1.5 m in front of him at 1.5 m height; note `i` is scheduled `Schedule(b + offset + i, flight, noteDamage)`. Sfx `ChargeUp`.
- `PipeNote(int muzzle, double launchBeat, double flight)`: one note (size 0.5) from `pipeMuzzles[muzzle % Length]`.
- `Column(Vector3 at, double teleBeat, double impactBeat, bool track)`: `MaestroColumn` of radius 1.7 m, clamped inside the arena (margin 1 m), damage `columnDamage`.
- `StartWindup(from, at)` / `DoSlam()`: wind-up Sfx `HuskWindup` (pitch 0.55) and a violet ring; on beat `at`: slam point = his feet + facing * 1.2; Sfx `Bonk` + `Land`; shake 0.3; player within 2.2 m takes `shockDamage`; spawns `MaestroShockwave.Create(at, 9f, arenaRadius * 2 + 2, shockDamage, ...)` (speed 9 m/s, range 26 m). HUD "Jump the shockwave!" (phase 1, at most every 30 s).
- `TryRepel()`: if the player is within 2.4 m horizontally and 2 m vertically of him: `TakeDamage(repelDamage, feet)`, ring, Sfx `WispOrb`.
- `ShuffleZones()` (phase 3): dismisses old zones and places up to 3 `MaestroGreyZone`s of radius 2.3 m, at radius 2.5 to `arenaRadius - 3` from `arenaCentre`, at least 4 m from `home` and 5.5 m apart. Damage `greyFloorDamage`.

**Damage to the Maestro**

- Staff (`TakeHit`): ignored in Dormant/Intro/Transition/Reset/Defeated. Outside Stagger the baton deflects it (Sfx `Parry`, 0 damage, hint every 6 s). In Stagger: `dmg = max(1, damage) * 2`.
- Final blow rule: in phase 3, a hit that would bring HP to 0 without `swing.Grade == Perfect` is reduced to leave 1 HP (HUD "Strike ON THE BEAT to end it!").
- Batted note (`StruckByNote(int kind)`, kind 1 = Great, 2 = Perfect), only when `CanBeStruckByNotes` (Fight or Stagger): knock strike 2 m/s. In phase 2 while not staggered: `Damage(1)` only (no stagger). Otherwise damage 2 (Perfect) or 1 (Great); in phase 3 a Great note cannot finish him (clamped to leave 1 HP); if in Fight -> `Stagger(noteStagger)` for Perfect (2.6 s) or `noteStagger * 0.7` (1.82 s) for Great. A killing note calls `CombatFX.FinishingBlow(at, true)`.
- Helix song (`GameSession.SongPlayed` -> `OnSongPlayed(song, where, facing)`): any song played within `arenaRadius + 4` (16 m) of `arenaCentre`. Phase 1: no effect (hint "He conducts right over your song... for now."). Phase 2 or 3, in Fight and past `_songImmuneUntil`: `Stagger(songStun)` in phase 2 (3.5 s) or `songStun * 0.7` (2.45 s) in phase 3. Song immunity is 1 s after each recover.
- `Stagger`: height target 0 (rate 7), slam cancelled, token released, Sfx `HuskHurt`, gold ring; by song also colour burst + Sfx `Restore`.

**Transitions (`TransitionRoutine`)**

- To phase 2: rises to `levitateHeight` (rate 1.6), Sfx `WardenRoar`, shake 0.25, HUD "Crescendo! The organ itself plays against you."; 2.6 s; HUD "Every heart holds a song. Play one on the Helix to bring him down!".
- To phase 3: drops (rate 9); after 0.35 s Sfx `Bonk` + `WardenRoar`, shake 0.4, rumble, HUD "Finale! The silence eats the floor. The tempo rises!"; `ShuffleZones()`; 2.2 s; HUD "The last blow must land ON THE BEAT."

**Player death (`ResetRoutine`)**: clears notes/columns/shockwaves; waits for the death and game-over screens; puts the player at `checkpoint` facing `checkpointYaw`; restores his HP to at least the current phase's starting HP (phase 1: 40, phase 2: 24, phase 3: 10); phase 3 reshuffles zones; HUD "The Maestro raises his baton once more..."; 1.6 s; resumes the same phase.

**Pause handling**: while a menu is open or `timeScale` is 0 the pattern stops; on resume all scheduled notes, columns and the slam are shifted by whole beats and `_phaseStartBeat` by whole bars.

**Defeat sequence (`DefeatRoutine`)**: state Defeated; attacks and zones cleared; lock-on off; `CombatFX.SlowMo(0.3f, 1.4f, 1.2f)`; player locked; cinematic; Sfx `HuskFreed` + `Restore`; 0.7 s (real time); mantle pipes shatter into physics shards (Sfx `Parry` + `CrateBreak`); kneels over 1.4 s; colour floods the organ over 5 s (`FloodOrgan`: drone and lightning off, storm clouds fade, warm point light, saturation 1.0 -> 1.35) while the organ's jars burst one every 0.1 s with colour ribbons (`MaestroRibbon`, max 48) streaming away; 5.5 s; last line `defeatLine` ("...so that is what it sounded like.") via `DialogueBox` (fallback `VoiceLines.Speak`); fades into fog over 2.2 s; model and collider disabled; `MusicDirector.Victory()`; HUD "The Silent Organ sings again."; walls off; `SaveSystem.Instance.Save()`; `MaestroDefeated` event; player unlocked after 1.2 s; 3 s later the demo ending starts (`DemoEnding`, title "The world sings again").

`SetDefeatedImmediate()` (from save): gone, walls off, organ flooded instantly, no ending.

Drops: none. Respawn: none. Day/night rules: none. Placement: editor builder (`PrototypeSceneBuilder.MaestroBoss.cs`) adds the component and sets `arenaRadius = 12`, `chestHeight = 2.1`, `levitateHeight = 4.2` plus references. `DebugDamage(int)` test hook.

### 6.6 Maestro attack objects — `Combat/MaestroAttacks.cs`

**MaestroBeat** (static): `Now` = continuous beat number (integer = on a beat), advanced by real time each frame and pulled 15% toward `BeatClock.BeatAt(AudioSettings.dspTime)`, snapping if more than 0.2 beats off. `SecondsPerBeat` from `GameSession.Instance.Beat`, fallback 0.625 s.

**MaestroNote** (`IHittable`)

- `static MaestroNote Create(MaestroBoss boss, Vector3 at, Material core, Material halo, float size)`; trigger sphere, local radius 0.85.
- `Schedule(double launchBeat, double flightBeats, int damage)` (flight minimum 0.5 beats); `ShiftBeats(int)`.
- Before launch: swells over the last beat. At `launchBeat`: aims at a point 1.6 m in front of the player (toward the note) and 0.95 m up, captured at launch (no homing). Sfx `WispOrb`.
- Flight: linear interpolation by beat so it reaches the aim point exactly `flightBeats` later, with a 0.25 m arc. Pops if it overshoots (`u > 1 + 9 / distance`) or after 8 s, or on scenery (ignores layer 2).
- Hits the player within 0.45 m of `player + up*0.9` -> `TakeDamage(damage, notePosition)`.
- Batted (`TakeHit`, once): base speed = `max(distance / (flightBeats * SecondsPerBeat), 8)`. Perfect -> `ReturnKind = 2`, speed x2.4; Great -> `ReturnKind = 1`, speed x1.9; both home on `boss.NoteTarget` (lerp rate 10) and call `boss.StruckByNote(ReturnKind)` within 1.2 m. Good or Miss -> `ReturnKind = 0`: knocked aside harmlessly, pops after 0.7 s, `boss.HintOffBeat()`. Sfx `Parry`; HUD "On the beat!" on Perfect.

**MaestroColumn**

- `static MaestroColumn Create(Vector3 at, float floorY, float radius, double telegraphBeat, double impactBeat, bool trackPlayer, int damage, Material ringMaterial, Material columnMaterial)`.
- Before `telegraphBeat`: follows the player if `trackPlayer`. From telegraph to impact: outer ring shrinks from 1.35x radius to radius and an inner ring fills. At `impactBeat`: column drops (Sfx `Land` + `Bonk`); for 0.15 s the player takes `damage` if within `radius + 0.25` horizontally and between 1 m below and 6 m above the floor point (once). Destroyed after 0.6 s. `ShiftBeats(int)`, `Dismiss()`.

**MaestroShockwave**

- `static MaestroShockwave Create(Vector3 centre, float speed, float range, int damage, Material mat, Color colour)`. Flat ring, radius from 0.4 m growing at `speed`, destroyed past `range`. Hits once when `|distance - radius| < 0.6`, `player.IsOnGround` and `|dy| < 1.5`.

**MaestroGreyZone**

- `static MaestroGreyZone Create(Vector3 at, float radius, int damage, Material discMaterial, Material edgeMaterial)`. `FadeIn = 1.6` s (harmless, flickering), then active: every frame the player is grounded inside the radius (`|dy| < 1.2`) it calls `TakeDamage(damage, centre)`; the player's 1.5 s invincibility spaces the hits and the knockback pushes her out. `Dismiss()` fades over `FadeOut = 0.8` s.

**MaestroRibbon**: `static MaestroRibbon Create(Vector3 from, Vector3 toward, Color colour, Material mat, float duration)`; visual trail only (defeat sequence).

### 6.7 HushSentry — `Stealth/HushSentry.cs`

`public sealed class HushSentry : MonoBehaviour`. A tall hooded figure with glowing eyes, a belt lantern and a smoky hem. It cannot be hit and deals no damage; reaching the player "catches" him.

| Field | Default |
|---|---|
| `patrol` | `Vector3[]` world points |
| `pingPong` | false (loop) |
| `walkSpeed` | 1.45 m/s |
| `runSpeed` | 3.7 m/s |
| `waitAtPoint` | 1.6 s |
| `turnSpeed` | 200 deg/s (x1.6 in Alert, x0.5 when looking around) |
| `sightRange` | 10 m |
| `sightHalfAngle` | 46 degrees |
| `eyeHeight` | 1.72 m |
| `closeRange` | 1.6 m (seen regardless of facing if within 2 m vertically) |
| `crouchSightScale` | 0.6 |
| `hearingScale` | 1 |
| `leashRadius` | 14 m from the patrol centroid |
| `suspicionRiseNear` / `suspicionRiseFar` | 2.4 / 0.65 per second |
| `suspicionDecay` | 0.2 per second |
| `suspiciousAt` | 0.3 |
| `catchRadius` | 1.35 m |

**Sight (`CanSeePlayer`)**: false if the player is on a boat, dead, or `HidingSpot.PlayerHidden`. Target point is the player at 0.95 m height (0.45 m crouched). Beyond `closeRange`: must be within `sightRange` (x `crouchSightScale` when crouching), within `sightHalfAngle` of forward horizontally, and at an elevation between -50 and +30 degrees. Then a clear ray from the eye (ignores triggers, itself, the player and other sentries).

**Suspicion** (0..1): while seen, rises at `lerp(suspicionRiseNear, suspicionRiseFar, distance / range)` per second (x1.5 in Investigate or Search). Otherwise decays at `suspicionDecay` (not in Alert). Shown above the head as a filling "?" disc, "!" when alerted.

Sentries are only "live" (able to see) while `FortressStage.Active` (or no stage exists), not `FortressStage.InGrace`, not `FortressStage.IsCatching`, and not Calm.

**States** `enum State { Patrol, Suspicious, Investigate, Alert, Search, Return, Calm }`

| State | Behaviour | Transitions |
|---|---|---|
| Patrol | Walks point to point at `walkSpeed`, waits `waitAtPoint` at each while looking around (+-40 degrees) | sees player and `Suspicion >= suspiciousAt` -> Suspicious |
| Suspicious | Stands and faces the last seen point. Sfx `HuskWindup` on entry from Patrol | `Suspicion >= 1` -> Alert; not seen for 1.2 s -> `StartInvestigate(lastSeen)`; `Suspicion <= 0.02` -> Return |
| Investigate | Walks carefully to the point at `walkSpeed * 1.25` (1.81 m/s); stops and stares while it sees the player | sees and `Suspicion >= 1` -> Alert; arrived, blocked 0.6 s, or after 12 s -> Search |
| Alert | Runs at `runSpeed` to the player (or last seen point). If it sees the player, height difference < 1.6 m and distance <= `catchRadius` -> `FortressStage.Catch("A Hush Sentry caught you!")` | not seen for 3 s -> Search with `Suspicion = 0.6`; stage not live -> Return |
| Search | Looks around +-70 degrees | sees and `Suspicion >= 1` -> Alert; sees and >= `suspiciousAt` -> Suspicious; after 4.5 s -> Return |
| Return | Walks to the nearest patrol point at `walkSpeed`; if stuck 4 s teleports there | arrived -> Patrol; sees and >= `suspiciousAt` -> Suspicious |
| Calm | Stops, eyes warm (`freedEye`), sways | terminal |

Entering Alert: `Suspicion = 1`, Sfx `HuskAlert` (pitch 0.75), caption "[A sentry's silence breaks: it has seen you]", and `AlarmNearby`: other sentries within 14 m get `Suspicion >= 0.6` and investigate the spot.

`StartInvestigate(at)`: only if the point is within `leashRadius` of the patrol centroid and within 1.6 m of the patrol's height; otherwise it stands Suspicious staring at it.

Careful movement (Investigate/Alert): will not step into a wall (rays at 0.5 m and 1.3 m height) or off an edge (floor more than 0.6 m different ahead).

**Static API**

- `HearNoise(Vector3 at, float radius)`: every active, non-Calm, non-Alert sentry within `radius * hearingScale` and within 3.5 m vertically gets `Suspicion >= suspiciousAt` and investigates.
- `ResetAll()`: back to spawn pose, `Suspicion = 0`, Patrol.
- `CalmAll(bool withEffects)`: all to Calm (colour burst and Sfx `HuskFreed` if `withEffects`).
- `All` (list of sentries).

Placement: editor builder `FortressSentry(..., string name, float y, Vector2[] patrolLocal, bool pingPong, float sight, float halfAngle)`. Five sentries: Courtyard West and Courtyard East (sight 10, half-angle 46, 4-point loops), Terrace Front (2-point ping-pong, 10 / 44), Terrace East (9 / 44), Keep Roof (7 / 42). Health, drops, save keys: none (calm state follows the song jar flag).

### 6.8 Searchlight — `Stealth/Searchlight.cs`

`public sealed class Searchlight : MonoBehaviour`. A tower-mounted spot light with a visible cone (`BuildConeMesh(float length, float halfAngleDeg, int sides = 28, int rings = 10)` builds four nested additive cone shells).

| Field | Default |
|---|---|
| `range` | 30 m |
| `halfAngle` | 11 degrees (detection uses `halfAngle * 1.05`) |
| `pitch` | 28 degrees down |
| `lightIntensity` | 9 |
| `sweepCentreYaw` | 0 |
| `sweepAmplitude` | 50 degrees |
| `sweepPeriod` | 10 s per full back-and-forth |
| `sweepPhase` | 0 |
| `pitchWobble` | 7 degrees |
| `catchTime` | 1.35 s |
| `trackTurnSpeed` | 30 deg/s |
| `lostHoldTime` | 1.6 s |
| `exposureDecay` | 0.9 per second |
| `alarmRadius` | 16 m |

(The builder overrides range, half-angle, pitch, amplitude, period and phase per tower; those per-tower values are not determined here.)

- Sweep: yaw = `sweepCentreYaw + sweepAmplitude * sin(w)`, pitch = `pitch + pitchWobble * sin(w * 0.5 + 1.3)`, `w = time / sweepPeriod * 2 pi`; the head turns toward it at 90 deg/s.
- Detection (`PlayerInBeam`): not on boat, not dead, not `HidingSpot.PlayerHidden`. The player's chest point (0.95 m, or 0.45 m crouched) or, when not crouched, feet point (0.2 m) must be inside the cone and within `range`, with a clear ray from the lens (ignores the tower, the player and sentries). Only live under the same stage conditions as the sentries.
- On first sight: `_tracking = true`, Sfx `HuskAlert` (pitch 1.35), caption "[A searchlight hums and locks on]", `FortressStage.ReportNoise(point, alarmRadius)` (sentries within 16 m investigate).
- While seen: `_exposure += dt`; at `catchTime` -> `FortressStage.Catch("Caught in the searchlight!")`. The head follows the player at `trackTurnSpeed`.
- Lost: holds on the last point; exposure decays at `exposureDecay`; after `lostHoldTime` returns to sweeping with exposure 0.
- Colour: `sweepColour` (cool) -> `trackColour` (amber) -> `alarmColour` (red) as `Exposure01` passes 0.35; flickers above 0.6; `calmColour` when the stage is won.
- Static API: `ResetAll()` (drop lock, exposure 0), `CalmAll()` (stops detecting, time scale 0.35, pitch fixed at `pitch + 12`, intensity 0.7), `All`. Properties `Tracking`, `Exposure01`.

### 6.9 HidingSpot — `Stealth/HidingSpot.cs`

`enum Kind { TallGrass, Barrel }`.

- TallGrass: an oriented box of `size` (default (3, 1.4, 3); local y from -0.4 to `size.y`). No collider. The player is hidden while crouched with his feet (position + 0.1 m) inside any grass box. `PlayerInGrass` is true when the feet are inside whether crouched or not.
- Barrel: `enterRange = 1.5` m (and within 1.2 m vertically). `FindEnterable(pc)` requires: on ground, not on boat/climbing/input-locked, no barrel occupied, no title/menu/dialogue, Helix not out, not being caught. First time in range shows HUD "A barrel. Press {Interact} to hide inside."
  - Enter (Interact): `Occupied = this`, player `InputLocked = true`, all player renderers disabled, barrel collider disabled, player teleported into the barrel, lid pops, Sfx `FootstepWood`.
  - Exit (Interact or Jump, at least 0.35 s after entering): renderers restored, player placed at the entry spot if free, otherwise the first free of 8 spots around the barrel at radius `enterRange * 0.75 + 0.3`; input unlocked; collider re-enabled.
- Static API: `PlayerHidden` (in a barrel, or crouched in grass), `PlayerInGrass`, `Occupied`, `FindEnterable(PlayerController)`, `ForceExit()`, `All`. Values are cached per frame.
- Effects on other systems: `PlayerHidden` blocks sentry and searchlight sight; grass raises running noise radius x1.3 (in `FortressStage`).

### 6.10 SongJar — `Stealth/SongJar.cs`

`public sealed class SongJar : MonoBehaviour, IWorldFlag`. The goal of the fortress: a padlocked glass jar of light under a grey beacon, with silent bells.

- `jarId = "song-jar"`; `FlagId = "fortress:" + jarId` -> save flag `"fortress:song-jar"`. `openRange = 1.9` m horizontally; the jar's height minus the player's height must be between -1.6 m and +1.5 m.
- `openedMessage`: "Pip's song is free!\nIt rushes out over the sea, looking for home."
- Idle: the song light bobs, ribbons spin at `ribbonSpin = 45` deg/s, and the beacon emits a grey ring every `silencePulseInterval = 2.6` s.
- Interaction: when `InReach` (on ground, not locked/climbing/on boat, no menu/dialogue, not being caught, Helix not out, not in a barrel) HUD "Pip's song, trapped in a jar of light. Press {Interact} to open it."; Interact starts `OpenRoutine`.
- `OpenRoutine` sequence: `Busy = true`; player input locked and turned to face it; cinematic (6.5 s); 0.5 s; padlock springs open and falls (Sfx `ShieldBlock`, then `Bonk`); 0.45 s; lid shivers 0.6 s (Sfx `ChestOpen`); lid flies off, Sfx `Restore`, ring + 60-particle colour burst, caption "[The song bursts free: a bright, many-voiced chord]"; over 1.6 s the song light rises 1.6 m and swells, ribbons spin up to 9x and shrink, beacon colour lerps `silenceColour` -> `restoredColour`; `Opened = true`; bells swing (Sfx `SongLearned` per bell, rising pitch); song light streaks 30 m toward the world origin over 1.4 s; `MusicDirector.Victory()`; HUD `openedMessage`; `FortressStage.NotifyJarOpened()`; static event `JarOpened`; 1.2 s; input unlocked.
- `RestoreFlag()` (from save): opened visuals applied instantly and `FortressStage.RestoreCompleted()`.

(The Maestro's defeat also references `organ.jars` on `SilentOrgan`; those are scenery jars with `glow`, `light` and `note` fields and are a different type from this `SongJar`.)

### 6.11 FortressStage — `Stealth/FortressStage.cs`

Singleton that runs the Hush Fortress stealth stage.

| Field | Default |
|---|---|
| `stageRadius` | 48 m (builder also sets 48) |
| `autoBeginOnLanding` | true |
| `introMessage` | "The Hush Fortress. Stay out of the light and keep low.\nHold C (or click the right stick) to crouch." |
| `introDuration` | 4 s |
| `checkpoints` | `Transform[]` (0 = the dock) |
| `checkpointRadius` | per checkpoint, default 3 m (builder: {3, 4, 4}) |
| `checkpointAreas` | optional local `Bounds[]`, used instead of the radius |
| `runNoiseSpeed` | 3.6 m/s |
| `runNoiseRadius` | 4.5 m |
| `rollNoiseRadius` | 6 m |
| `landNoiseRadius` | 7 m |
| `songNoiseRadius` | 18 m |
| `fadeTime` | 0.55 s |
| `graceTime` | 2.5 s |

**Static state**: `Active`, `IsCompleted`, `IsCatching`, `InGrace`, `CurrentCheckpoint`, `Centre`, `DockPosition`.

**Static events**: `StageBegun`, `CheckpointReached(int)`, `PlayerCaught(int)`, `StageCompleted`, `StageLeft`.

**Static methods**

- `Begin()`: no effect if completed or active (queued if no instance yet). Sets active, resets sentries and searchlights, 1.5 s grace, lights the current checkpoint lamp, plays the intro once (`IntroRoutine`: input locked, grace = `introDuration + 1`, cinematic on `introSubject`, caption "[A heavy, ringing silence]", HUD `introMessage`).
- `Leave()`: deactivates, `HidingSpot.ForceExit()`, resets sentries and lights.
- `Catch(string reason)`: ignored if not active, already catching, in grace, on boat, or dead. Runs `CatchRoutine`.
- `ReportNoise(Vector3 at, float radius)`: forwards to `HushSentry.HearNoise` while active and not catching.
- `RespawnAtCheckpoint()`: immediate teleport to the current checkpoint.
- `NotifyJarOpened()` (internal): completed, inactive, `HushSentry.CalmAll(true)`, `Searchlight.CalmAll()`, `StageCompleted`.
- `RestoreCompleted()` (internal): same without effects or event.
- `TeleportPlayer(pc, pos, yawDegrees)` (internal).

**Update rules**

- Auto-begin when the player is within `stageRadius` horizontally, above `transform.y - 3`, not on a boat.
- Auto-leave when the player has been inside and is now (on boat and beyond `stageRadius`) or beyond `stageRadius + 25`.
- Checkpoints: only when grounded; scanning from the highest index down, a checkpoint above the current one is reached when the player is inside its area box, or within its radius horizontally and 2.2 m vertically. On reach: lamp on, Sfx `Beat`, HUD ("Checkpoint: the rampart terrace." for 1, "Checkpoint: the keep roof. The jar is close..." for 2), `CheckpointReached`.
- Noise sources: running (grounded, not crouched, `HorizontalSpeed > runNoiseSpeed`) every 0.4 s with radius `runNoiseRadius` (x1.3 in tall grass); landing from a fall of 1.4 m or more (`landNoiseRadius`); rolling (`rollNoiseRadius`); playing any Helix song (`GameSession.SongPlayed`, `songNoiseRadius`).

**Catch sequence (`CatchRoutine`)**: `_catching = true`; input locked; Sfx `HuskAlert`; shake 0.12; rumble; caption "[A sharp hush]"; fade to black over `fadeTime` with the reason text; force-exit any barrel; `pc.Respawn()`; teleport to the last checkpoint (facing its forward); `HushSentry.ResetAll()`, `Searchlight.ResetAll()`; grace until now + `graceTime + fadeTime + 0.6` (3.65 s); 0.6 s; fade in over `fadeTime`; input unlocked; HUD "Back at the checkpoint. Keep to the shadows."; `PlayerCaught(checkpoint)`. No health is lost.

Save: no own key; completion is restored through the song jar's flag `"fortress:song-jar"`. The checkpoint index is not saved by this class.

### 6.12 EnemyRegistry, AttackTokens and interfaces — `Combat/EnemyRegistry.cs`

- `interface IEnemyStatus { string DisplayName; float Health01; bool IsBoss; bool ShowBar; Vector3 BarPosition; }` — what the HUD needs to draw a health bar.
- `interface IParryable { Vector3 ParryPosition; bool CanParry; bool ParryPromptVisible; bool TryParry(bool onBeat); }`.
- `static class EnemyRegistry`: lists of all enabled enemies. `Register(object)` / `Unregister(object)` (called from each enemy's `OnEnable`/`OnDisable`), `All` (for HUD bars), `FindParryable(Vector3 from, float range)` (first enemy with `CanParry` in range; used by the sword's parry check), `ParryPromptNear(Vector3 from, float range)` (for the parry prompt).
- `static class AttackTokens`: a single global melee token so only one enemy winds up an attack at a time. `TryTake(object who)` succeeds if `who` already holds it, or it is free and `Gap = 0.45` s has passed since the last release. `Release(who)` frees it and starts the gap. `Forget(who)` frees it without a gap (enemy disabled). Used by `SilentHusk`, `GreyWarden` and `MaestroBoss`.

### 6.13 BlockTidy — `Combat/BlockTidy.cs`

`static void BlockTidy.Set(Renderer r, MaterialPropertyBlock b)`: a rendering optimisation only. It applies an enemy's per-renderer property block, but removes the block entirely when the values in it (`_Saturation` within 0.003, `_EmissionColor`, `_Color`, `_BaseColor` within 0.004 per channel) already equal the renderer's shared material, so resting enemies keep batching. No gameplay effect; an Unreal port only needs per-instance material parameters for saturation, hit flash and eye colour.

---

## 7. Sailing, ocean and underwater

### 7a. Sailing and the boat

Sources: `Core/Sailing/SailModel.cs` (`SailTuning`, `SailModel`), `Game/Boat/BoatController.cs`, `Game/Boat/BoatDressing.cs` (visual only), wind from `Game/World/WindSystem.cs` (API only).

#### Wind

- `WindSystem.Instance`: `windYaw = 45` deg (direction the wind blows toward), `strength = 0.75` (0..1). `SetWindToward(direction)` snaps the yaw to the nearest 45 deg (8 compass directions); the Song of Breath calls it with the player's facing.
- The boat passes `HeadingRadians` and `strength` to `SailModel.SetWind` every frame; the model smooths both with time constant `WindSmoothing = 0.33` s.

#### Sail model (`SailTuning` defaults)

| Field | Value | Meaning |
|---|---|---|
| `TopSpeed` | 16.5 m/s | Full tailwind |
| `FullWindStrength` | 0.5 | Wind strength at or above which power = 1 (`power = min(1, strength / 0.5)`) |
| `Acceleration` | 4.5 m/s² | Toward the target speed with the sail up |
| `SailDeceleration` | 2.5 m/s² | When above the target with the sail up |
| `CoastDeceleration` | 0.9 m/s² | Sail down, no rowing |
| `SurgeMultiplier` / `SurgeCap` / `SurgeSettleTime` | 2 / 24 m/s / 1 s | Raising the sail surges toward `min(max(speed, target * 2), 24)`, settling to the target over 1 s; speed is set to at least half the surge start at once; acceleration × 4 during the surge |
| `TurnRateAtRest` / `TurnRateAtTopSpeed` / `MinTurnRate` | 76 / 21 / 6 deg/s | Turn rate interpolated by `speed / TopSpeed` |
| `TillerTime` | 0.4 s | Tiller slews to full lock |
| `MinSpeedForJump` / `MinTargetForJump` | 4.95 / 3.3 m/s | Hop conditions |
| `JumpMinLaunch` / `JumpMaxLaunch` | 4.5 / 12 m/s | Hop vertical launch = clamp(target speed) |
| `Gravity` | 22.5 m/s² | Hop arc |
| `LandingSpeedKeep` | 0.85 | Speed kept after a hop |
| `LandingAgilityTime` | 0.5 s | Rest turn rate after landing a hop |
| `WindSmoothing` | 0.33 s | |
| `MinSailSpeed` | 6 m/s | Minimum target speed with the sail up, at any angle to the wind |
| `PaddleSpeed` / `ReverseSpeed` / `PaddleAcceleration` | 3.5 / 2.2 m/s / 2.5 m/s² | Rowing with the sail down |

- Angle factor (`AngleFactor`, angle between boat heading and the direction the wind blows toward): 0 deg → 1.0; 90 deg → 0.75; 135 deg → 0.30; 140 deg and beyond → 0; linear between.
- `TargetSpeed = max(MinSailSpeed, TopSpeed * power * AngleFactor)`. The boat therefore always makes at least 6 m/s with the sail up.
- No steering while airborne. `Tiller` is the smoothed steer input (-1..1).
- Hop (`TryHop`): needs sail up, not airborne, speed > 4.95 and target ≥ 3.3. Events `Hopped`, `Splashed`.
- Rowing never slows a boat already coasting faster than the oars.

#### Boat controls (`BoatController`)

| Input | Effect |
|---|---|
| Interact within `boardRange = 3` m (not climbing) | Board: player is parented to `seat`, camera `OnBoat = true`. HUD: "Space: raise/lower sail   A/D: steer   Shift: hop   E: go ashore" |
| Stick left / right | Steer |
| Sail toggle (Space / South) | Raise or lower the sail |
| Stick forward past 0.55 (after returning inside 0.3) | Raise the sail (if speed > -0.5) |
| Stick back past 0.55 | Lower the sail; with the sail down, stick Y rows forward or backward |
| Boat hop (Shift / East) | Hop |
| Interact while aboard | Go ashore: searches right, left, ahead, behind at 1.5–4 m (0.5 m steps) for ground with normal.y > 0.7 that is more than 0.1 m above the sea; lowers the sail and places the player there. Otherwise "Sail closer to land to go ashore." (unless a treasure haul is available) |

- Raising the sail: `Sfx.SailUp`, camera FOV kick 6.
- Beaching: a ray ahead (length `halfLength + speed * dt + 0.2`) that hits land stops the boat, lowers the sail if moving forward and sets `Beached`.
- Steering is disabled while the player's input is locked.

#### Buoyancy and feel

- Hull samples: `halfLength = 1.6`, `halfWidth = 0.75`, `draft = 0.25`. Water height = average of `OceanSystem.HeightAt` at bow, stern, port and starboard minus draft.
- Heave: spring `k = 60`, damping `c = 12`, integrated in sub-steps of at most 1/120 s; snaps if more than 6 m off. While hopping, height = water + `Model.Height`.
- Pitch and roll: targets from the height differences × `waveTiltGain = 1.35`; springs `pitchStiffness 55` / `pitchDamping 8.5`, `rollStiffness 38` / `rollDamping 6.5`; clamped to ± 30 deg. Bow lift `bowLift = 5` deg at top speed; heel `maxHeel = 8` deg to leeward with a full sail and beam wind; turn bank up to 12 deg from the tiller.
- Bow slap: speed ≥ `slapMinSpeed 3.5`, nose-down pitch rate > `slapRate 18` deg/s after a rise of `slapMinRise 2.5` deg, cooldown `slapCooldown 0.45` s; triggers wake, bow wave, spray, splash sound and a small camera shake.
- Sail visual: vertical scale 0.15 (furled) to 1 over 1/3 s; the boom swings to leeward by `clamp((180 - |wind angle|) * 0.5, 5, 80)` deg.
- Optional gull flock follows at `gullOffset (5, 4)` with `gullFollow 0.7`.
- `BoatDressing`: steering oar follows the tiller, yard and boom, pennant, rigging. Visual only.

### 7b. Ocean

#### OceanSystem (`Runtime/Game/Ocean/OceanSystem.cs`)

Singleton (`OceanSystem.Instance`), `[ExecuteAlways]`. Owns the wave model (`GerstnerWaves` from `Runtime/Core/Ocean/GerstnerWaves.cs`), pushes it to the shader every frame, and builds one grid mesh that follows the camera.

**Inspector fields and defaults**

| Field | Default | Meaning |
|---|---|---|
| `seaLevel` | `0f` | Rest height of the sea surface (world Y) |
| `gridSize` | `1600f` | Side of the moving grid in metres |
| `cellSize` | `2f` | Nominal vertex spacing in metres |
| `waveScale` | `1f` (Range 0..3) | Overall wave height multiplier |
| `calmFactor` | `0.35f` (Range 0..1) | Waves fall to this fraction near calm points |
| `calmRadius` | `60f` | Default calm radius |
| `calmPoints` | empty `Transform[]` | Island centres |
| `calmRadii` | empty `float[]` | Per-point radius; missing or 0 entries use `calmRadius` |
| `oceanMaterial` | none | Material using `GodsRhythm/Ocean` |
| `waves` | `WaveParams[GerstnerWaves.MaxWaves]` | Filled from `GerstnerWaves.CreateDefault()` if null, wrong length or all amplitudes 0 |

**Mesh (`BuildGrid(size, cell)`)**

- `n = Clamp(RoundToInt(size / cell), 8, 250)`. With defaults 1600 / 2 = 800, clamped to **250 cells per side**: 251 x 251 = 63,001 vertices, 125,000 triangles (16-bit indices; 32-bit only above 65,000 vertices).
- Flat grid centred on the origin, y = 0. Vertices are pulled toward the centre: for `u` in -1..1, `cu = Sign(u) * Pow(Abs(u), 2.2f)`, position = `(cu * half, 0, cw * half)` with `half = size * 0.5`. So detail is dense near the camera and coarse at the edge.
- UV = `(i/n, j/n)`. Mesh name `"OceanGrid"`. Bounds forced to `Bounds(zero, (size, 40, size))` so displaced vertices are never culled.
- Renderer: shadow casting off.

**Follows the camera:** yes. Each `Update`, `focus = Camera.main.transform.position` (falls back to own position). The transform is set to `(Round(focus.x / snap) * snap, seaLevel, Round(focus.z / snap) * snap)` with `snap = cellSize * 2` (4 m), rotation identity, scale one.

**Wave clock:** `WaveTime => Application.isPlaying ? Time.time : (float)(Time.realtimeSinceStartup % 10000.0)`. In play it is scaled game time (`Time.time`), so pause, hit-stop and slow motion slow the waves on CPU and GPU together.

**Shader globals pushed every `Update` (`PushShaderGlobals`)**

| Global | Value |
|---|---|
| `_GR_WaveTime` | `WaveTime` |
| `_GR_Wave0` .. `_GR_Wave3` | `Vector4(DirX, DirZ, Max(0.01, Wavelength), Amplitude * scale)` where `scale = waveScale * _localScale` |
| `_GR_WaveSteepness` | `Vector4` of the four `Steepness` values |
| `_GR_WavePhase` | `Vector4` of the four `Phase` values |

The amplitude scale is baked into the `.w` of each wave vector, so the shader needs no separate scale. The CPU side sets `Model.AmplitudeScale = waveScale * _localScale` before every query, so both use the same amplitudes and the same clock.

**AmplitudeScale changes**

- Near islands: per calm point `i`, `d` = flat XZ distance from the camera focus, `cr = CalmRadiusAt(i)`, `k = SmoothStep(calmFactor, 1, InverseLerp(cr * 0.5, cr * 1.6, d))`; `calm` = minimum over points. `_localScale = Lerp(_localScale, calm, 1 - Exp(-Time.unscaledDeltaTime / 1.5f))` (about 1.5 s ease; snapped outside play mode). The scale is global and based on the **camera** position, not on the queried point.
- Calm song (`Runtime/Game/Music/HelixController.cs`, `SongEffect.Calm` -> `CalmSea()`): lerps `OceanSystem.waveScale` from its current value to `0.25f` over 2 s, holds 30 s (`WaitForSeconds(30f)`), lerps back to the remembered original over 4 s. Replaying the song restarts the routine but keeps the original value.
- `BoatWake.UpdateSeaFoam` uses the same ramp (see section 11) to change foam properties with the sea state.

**Public API**

| Member | Behaviour |
|---|---|
| `static OceanSystem Instance` | Set in `OnEnable`, cleared in `OnDisable` |
| `GerstnerWaves Model` | Lazily built from `waves` |
| `float WaveTime` | Shared clock (above) |
| `float HeightAt(Vector3 worldPos)` | `Model.HeightAt(x, z, WaveTime, seaLevel)` after setting `AmplitudeScale` |
| `Vector3 NormalAt(Vector3 worldPos)` | `Model.NormalAt(x, z, WaveTime, out nx, out ny, out nz)` |
| `float CalmRadiusAt(int i)` | `calmRadii[i]` if > 0, else `calmRadius` |
| `static Mesh BuildGrid(float size, float cell)` | Grid builder |

#### ShoreSurf (`Runtime/Game/Ocean/ShoreSurf.cs`)

One per island (or rock group). Purely visual. Two parts: spray emitters that fire `SurfSpray.Burst` when a crest arrives, and a foam ring mesh on the waterline.

| Field | Default |
|---|---|
| `island` (`IslandGenerator`) | none (empty for rocks at sea) |
| `emitters` (`Emitter { Vector3 position; Vector3 outward; float size; }`) | empty; size 1 = boulder, 8+ = sea stack |
| `activeRange` | `180f` |
| `crestThreshold` | `0.55f` (Range 0.1..0.95) |
| `minInterval` | `1.4f` s |
| `burstChance` | `0.85f` |
| `foamRing` | `true` |
| `ringMaterial` | transparent vertex-colour material |
| `ringSegments` | `160` (Range 24..400) |
| `ringWidth` | `2.6f` m |
| `ringColor` | `(1, 1, 1, 0.8)` |
| `ringLift` | `0.07f` m |
| `maxRunUp` | `3.5f` m |

- **`SampleCoast()`** (build time, or in `Awake` if no samples): `n = Clamp(ringSegments, 24, 400)` rays from `island.LandCentreLocal`. Each ray walks inward from `R * 1.6` (`R = island.LandRadius`) in 0.5 m steps while `island.HeightAt < 0`, then 10 bisection steps. Stores world XZ, beach slope `Clamp((h(rc - 1.5) - h(rc + 1.5)) / 3, 0.05, 3)`, and an outward direction perpendicular to the coast tangent. `RecomputeBounds()` stores centre and `radius = Max(extents.x, extents.z) * 1.05 + 2`.
- **Activation:** nothing updates unless `(camera flat distance to bounds centre) - boundsRadius < activeRange`. The ring object is switched off outside range. Ring updates every frame within 60 m, every second frame beyond.
- **Emitters (`UpdateEmitters`):** per emitter, `reach = spray.maxDistance (or 200) * Lerp(1, 2.2, InverseLerp(1, 10, size))`; skipped beyond reach. `h = ocean.HeightAt(pos) - seaLevel`. Envelope `_env = Max(_env * Exp(-dt / 7), Abs(h), 0.04)` (initial 0.15). Fires when `h` rises through `_env * crestThreshold` and the cooldown is over. Cooldown reset to `minInterval * Random(0.85, 1.5)` (initial `Random(0, minInterval)`). With probability `burstChance`: `power = Clamp01(0.3 + _env * 0.8 + riseRate * 0.25) * Random(0.75, 1.1)`, then `spray.Burst((x, sea + h, z), outward, size, power)`.
- **Foam ring:** 4 rows (`RingRows = 4`) x (n + 1) columns (seam duplicated), dynamic mesh named `"Shore Foam Ring"`, texture `BoatWake.FoamTexture(64)`, U tiles every 5 m and scrolls at `Time.time * 0.03`. Per column: `h` = wave height; `surge = 0.5 + 0.5 * Clamp(h / Max(_ringEnv, 0.05), -1, 1)`; `rising = Clamp01(0.5 + rate * 1.5)`; wet-line shift `Clamp(h / slope, -maxRunUp * 0.6, maxRunUp)` inland; `along = PerlinNoise(i * 0.21 + 3.7, now * 0.25)`; core alpha `ringColor.a * Lerp(0.35, 1, surge * 0.6 + rising * 0.4) * Lerp(0.6, 1.1, along)`; spread `ringWidth * Lerp(1.7, 1, surge) * Lerp(0.85, 1.15, along)`. Row offsets along outward: `-ringWidth * 0.3` (alpha 0), `+ringWidth * 0.08` (core alpha), `spread * 0.55` (lace alpha = `core * Lerp(0.6, 0.35, surge)`), `spread` (alpha 0). V = 0, 0.18, 0.39, 0.6 plus `-shift * 0.15`. Y = `sea + h + ringLift`. `_ringEnv = Max(_ringEnv * Exp(-dt / 8), frameMax)` (initial 0.2). Colour is tinted by `SurfSpray.LightTint()`.

### 7c. Underwater

#### UnderwaterZone (`Runtime/Game/Underwater/UnderwaterZone.cs`)

"The Drowned Choir": a circular dive zone. Singleton, `[DefaultExecutionOrder(200)]`, implements `IWorldFlag`. Static state: `DiverActive` (mode != Off), `Submerged` (mode == Under), `CharmGranted`, `HasCharm => true` (always true: the charm gate is dead code; Asa can always dive).

**Fields and defaults**

| Group | Field | Default |
|---|---|---|
| Zone | `radius` | `58f` m (flat circle) |
| | `floorLimit` | `-47f` (world Y) |
| | `world` (decor root) / `activateRange` | - / `190f` (off again beyond `activateRange + 25`; checked every 0.25 s; forced on while diving) |
| Swimming | `surfaceSpeed` | `5f` |
| | `swimSpeed` | `5.6f` |
| | `verticalSpeed` | `3.8f` |
| | `acceleration` | `9f` m/s per s |
| | `surfaceFloat` | `1.05f` (feet below surface while floating) |
| Breath | `baseBreathSeconds` | `60f` |
| | `breathSeconds` | `60f` (runtime = base + `HiddenBubble.TotalBonus`) |
| | `surfaceRefill` | `40f` per s |
| | `ventRefill` | `30f` per s |
| | `ventRadius` / `ventHeight` | `2.4f` / `40f` |
| | `airVents` | `Transform[]` |
| Sanctum | `bellsRequired` | `3` |
| | `sanctumDoor`, `doorOpenOffset`, `doorOpenRoll` | -, `(3.6, 0, 0.6)`, `-150f` degrees about local Z |
| | `reward`, `rewardLight`, `rewardShards`, `rewardFlagId` | -, -, `15`, `"underwater:choir-heart"` |
| Life | `schools`, `schoolCentres`, `schoolRadius`, `schoolSpeed` | arrays |
| Look | `bubbleMaterial`, `causticRenderers`, `godRays`, `surfaceUnderside` | HelixGlow-based materials / a downward plane |
| | `shallowColour` / `deepColour` | `(0.12, 0.50, 0.56)` / `(0.02, 0.11, 0.21)` |
| | `fogEndShallow` / `fogEndDeep` | `62f` / `34f` |
| | `darkenDepth` | `42f` m |

**Modes:** `Off`, `Surface`, `Under`.

**Entering (`TryBegin` -> `BeginDive`):** player controller enabled, not on boat, not climbing, alive, `Motor.State == MoveState.Swimming`, title screen not active, flat distance <= `radius - 2`, and no walkable ground within 1.6 m below (raycast, normal.y > 0.55). Mode becomes `Surface`; `PlayerController.enabled = false` (CharacterController stays on); first time shows `"The Breath of the Deep stirs. Hold {dive} to dive, {up} to rise."` (4 s).

**Dive input (`DiveHeld`):** keyboard Left Shift, C or Left Ctrl; pad East button or right trigger > 0.4 (ignored while left shoulder held). Jump held = rise. While the Helix is held: no rise/sink and move input x 0.35.

**Surface mode:** horizontal target `wish * surfaceSpeed * 0.95`; move-towards rate `surfaceSpeed / 0.2` with input, `surfaceSpeed / 1.2` without. Vertical `Clamp((sea - surfaceFloat - y) * 4, -4, 4)`. Dive held -> mode `Under`, `vel.y = -verticalSpeed`, breath topped to at least 98%, `Sfx.Splash` (vol 0.8, pitch 0.85), 18 bubbles. Otherwise ends the dive if ground within 1.0 m below, or flat distance > `radius`.

**Under mode:** camera-relative 3D swim. `target = wish * swimSpeed * Lerp(0.8, 1, pulse)`; `target.y = (rise - sink) * verticalSpeed + pitchSteer * swimSpeed` where `pitchSteer = -Sin(pitch) * mv.y * 0.75` when `mv.y > 0.1`; magnitude capped at `swimSpeed * 1.1`. Rate `acceleration` (x 0.45 when idle). Idle bob `Sin(time * 1.6) * 0.25 * dt`. Stroke pulse follows `PlayerVisual.SwimPhase` (gaussians at 0.5 width 0.1 and 0.88 width 0.07). Camera pitch clamped -70..75 (starts 14). Soft wall in the last 4 m before `radius`; `vel.y` clamped at `floorLimit`; cannot rise above `sea - surfaceFloat`. Surfacing (at top, not sinking, target.y >= 0): mode `Surface`, `Sfx.Splash` (0.6, 1.2), `"Air!"` if breath < 50%.

**Leaving (`EndDive`):** boarding the boat; someone re-enables the controller; after death (waits for respawn); flat distance > `radius + 12`; reaching ground or the zone edge at the surface; component disabled. Hands back through `pc.ExitBoat(position, heading)` when `resetMotor`.

**External pushes:** `Push(Vector3)` (jelly sting; adds velocity, camera shake >= 0.12) and `bool Surge(Vector3)` (Tide Rush; y zeroed at the surface). Push velocity decays `*= Exp(-4 * dt)`.

**Breath:** head under = mode Under and `y + 1.45 < sea`. Not under: `+surfaceRefill * dt`. In a vent (within `ventRadius` horizontally, between -1.5 and `ventHeight` above the vent): `+ventRefill * dt`, hint `"Bubbles of air! Asa breathes deep."`, every 0.9 s `Sfx.FishSplash` (0.35, 1.5) and 4 bubbles. Otherwise `-dt` (paused while dialogue is open). Below 25%: one warning `"Your breath is running out! Swim up, find a vent, or a hidden bubble of air."` (re-armed above 30%). At 0: `pc.TakeDamage(1, Vector3.zero)` (one quarter heart) first after 0.4 s then every 1.5 s, with 10 bubbles. `Breath01` = breath / `breathSeconds`. `OnBubbleFound()` recomputes the maximum and refills.

**Breath HUD (OnGUI):** 10 bubble icons, 30 px with 6 px gap at 1080p, centred, y = 70 px; hidden at the surface when full; red blinking (`Sin(unscaledTime * 10)`) below 25%; under water also `"Depth {depth:0} m"`.

**Camera (under only):** own orbit around `player + up * 1`, distance `tpc.distance + 0.6`, sphere-cast collision (min 0.8), clamped to `sea - 0.35`, blended in over 0.45 s.

**Look while the camera is below the surface (`ApplyLook`, depth > 0.02):** saves and later restores fog, ambient and camera clear settings.

| Setting | Value (`deep = Clamp01(depth / darkenDepth)`, `night = DayNightCycle.NightAmount`) |
|---|---|
| Water colour | `Lerp(shallowColour, deepColour, Pow(deep, 0.8)) * Lerp(1, 0.45, night)` |
| Fog | Linear, start `0.5`, end `Lerp(fogEndShallow, fogEndDeep, deep)`, colour = water |
| Ambient sky | `Lerp((0.35, 0.62, 0.68), (0.08, 0.2, 0.3), deep) * Lerp(1, 0.5, night)` |
| Ambient equator | `Lerp((0.22, 0.45, 0.5), (0.05, 0.13, 0.2), deep)` x same night factor |
| Ambient ground | `Lerp((0.12, 0.24, 0.26), (0.03, 0.07, 0.1), deep)` x same night factor |
| Camera | Solid colour clear, background = water |
| Surface underside plane | Active, placed at camera XZ, `sea - 0.15` |
| Post volume (global, priority 60) | colour filter `Lerp((0.78, 0.97, 1), (0.55, 0.78, 0.98), deep)`; post exposure `Lerp(-0.1, -1.05, deep)`; saturation `Lerp(-6, -22, deep)`; contrast `Lerp(6, 14, deep)`; vignette intensity `Lerp(0.28, 0.42, deep)`, smoothness `0.55`, colour `(0.01, 0.05, 0.08)` |
| Audio low-pass on the listener | Q `1.2`; target cutoff `Lerp(1100, 650, deep)`; glides in log space at rate 9 going under, 5 clearing; off above 21000 Hz |
| Hum loop | volume `Lerp(0.22, 0.4, deep) * GameAudio.SfxVolume`; clip is 4 s of double low-passed noise (coefficients 0.025, 0.05, gain 5, seed 77) with a 0.5 s crossfaded seam |
| Entry sound | `Sfx.Splash` (0.5, 0.6) |

**What lives there:** three `DrownedBell`s, `HiddenBubble`s, `SilenceJelly`s, fish schools, air vents, caustic overlays (256 px tileable F2 - F1 texture, 7 cells, seed 4242; two layers scrolling `(t * 0.011, t * 0.007)` and `(-t * 0.008, t * 0.012)`, second layer scale 1.37), god rays (intensity x `Lerp(1, 0.12, night) * (0.85 + 0.15 * Sin(t * 0.7))`), the sanctum door and the reward.

**Bubbles:** diver system max 220 (lifetime 1.6..2.8, speed 0.6..1.4, size 0.04..0.12, cone 18 degrees radius 0.08, rate `2.5 + speed * 1.2` while the head is under); vent systems max 260 each (lifetime 9..13, speed 2.2..3.4, size 0.08..0.32, cone 6 degrees radius 0.45, rate 16). Colour `(0.85, 0.97, 1, 0.9)`, noise 0.35 / 0.5, frequency 0.9.

**Fish schools:** each school orbits `schoolCentres[i]` on an ellipse (`rr = r * (0.85 + 0.15 * Sin(t * 0.13 + i))`, Z x 0.75, Y `Sin(t * 0.21 + i * 2.1) * 2.2`), angular speed `schoolSpeed / r` (defaults 2 and 10), and scatters from Asa within 5 m (`(5 - near) * 1.4`).

**Sanctum:** opens when `DrownedBell.RungCount >= Min(bellsRequired, bell count)`. Sequence: wait 1.4 s; all bells `Toll(0.7)`; message `"The three bells sing as one... the sanctum door rolls open!"`; `Sfx.WardenRoar` (0.5, 0.35) and `Sfx.Restore` (1, 0.7); `Rumble.Play(0.6, 0.25, 1.6)`; door moves by `doorOpenOffset` and rolls `doorOpenRoll` over 3.6 s (smoothstep) with camera shake; then `GameFX.Ring((1, 0.88, 0.55), 6, 56, 0.35)` and `GameFX.ColourBurst(HelixPalette, 30)`. From a save the door is set open instantly. Reward light intensity 3.

**Reward:** taken when Asa's chest (`+0.9` up) is within 1.9 m. Flies to Asa over 0.6 s; then `Health.AddHeartContainer()`, `Pickup.SetShards(Pickup.Shards + rewardShards)`, breath refilled, `Sfx.SongLearned`, `ColourBurst(40)`, `Ring((1, 0.6, 0.65), 6, 64, 0.3)`, `Rumble.Play(0.3, 0.6, 0.3)`, dialogue titled `"The Choir's Heart"`.

**Save flag:** `FlagId = rewardFlagId` (`"underwater:choir-heart"`), `FlagSet = RewardTaken`. `RestoreFlag()` hides the reward and gives the heart container back. The door state follows the bells' own flags.

**Other API:** `static GrantBreathCharm()`, `static string[] BreathGiftLines` (3 Moralith lines), `SanctumOpen`, `RewardTaken`.

#### DrownedBell (`Runtime/Game/Underwater/DrownedBell.cs`)

| Field | Default |
|---|---|
| `bellId` | `""` (GameObject name used) |
| `ringRadius` | `6f` m |
| `pitchHz` | `196f` |
| `glowColour` | `(0.45, 0.95, 0.9)` |
| `riseOffset` | `(0, 2.2, 0)` |
| `lightIntensity` | `2.2f` |

- **Song interaction:** subscribes to `GameSession.SongPlayed`. **Any** song played within `ringRadius` of the bell centre (distance from where the song was played) rings an unrung, idle bell.
- **Ring routine:** `Rung = true` at once. `Toll(1)`, swing 14 degrees, glow 1.4, `GameFX.Ring(glowColour, 7, 64, 0.35)`, `GameFX.Sparks(24, speed 4)`, camera shake 0.12, `Rumble.Play(0.25, 0.5, 0.35)`. Over 3.2 s: lift 0 -> 1 (by `riseOffset`, rotation slerps from the sunken pose to identity), `_Saturation` 0.04 -> 1 (`SmoothStep` on `k * 1.3`), glow 1.4 -> 0.5. Then `Toll(0.85)`, swing 9, `ColourBurst(HelixPalette, 30)`, `Notes(glowColour, 12)`. Message `"A drowned bell rings again! ({n} / {total})"` or `"The last drowned bell sings again! Far below, something great begins to move..."`. Raises `static event Action<DrownedBell, bool> Rang` (bell, fromSave).
- **Idle:** unrung sway `Sin(t * 0.6) * 0.8` degrees; rung sway settles to 3 degrees at `Sin(t * 1.7)`; glow `0.35 + 0.15 * Sin(t * 1.3)`; emission = `glowColour * glow * 0.6` on `_EmissionColor`; self-toll `Toll(0.35)` every `Random(9, 15)` s while Asa is within 45 m. Hint within 9 m while diving: `"A drowned bell, grey and silent. Perhaps a song could wake it."`.
- **Audio:** own 3D `AudioSource` (linear rolloff, min 8, max 90). Clip = `GameAudio.MakeBell(Max(40, pitchHz), 6f, ...)`. `Toll(volume)` uses pitch `Random(0.985, 1.015)` and `volume * GameAudio.SfxVolume`.
- **Save flag:** `"drownedbell:" + (bellId or name)`; `RestoreFlag()` sets rung, full colour, lifted, and raises `Rang(this, true)`.
- **Statics:** `All`, `RungCount`.

#### HiddenBubble (`Runtime/Game/Underwater/HiddenBubble.cs`)

| Field | Default |
|---|---|
| `bubbleId` | `""` |
| `bonusSeconds` | `20f` (permanent breath) |
| `collectRadius` | `1.7f` m (from Asa's chest, `+0.9` up) |
| `glowMaterial` | - |

- Visual: sphere core 0.42 (pulse +-0.04 at 3.1 rad/s), halo 0.8 (+-0.12 at 1.7), 5 beads of 0.12 orbiting at radius 0.55, speed 1.4 rad/s.
- Collect: `Sfx.PickupShard` (1, 0.8), `Sfx.Splash` (0.6, 1.6), `Ring((0.7, 0.95, 1), 3.5, 32, 0.25)`, `Notes((0.75, 0.95, 1), 10)`, `UnderwaterZone.OnBubbleFound()`, message `"A hidden bubble of ancient air! Asa can stay under longer.  ({n}/{total})"`. Renderers hidden; component stays enabled.
- **Save flag:** `"airbubble:" + (bubbleId or name)`. Statics: `All`, `Collected`, `TotalBonus`.
- No song interaction.

#### SilenceJelly (`Runtime/Game/Underwater/SilenceJelly.cs`)

| Field | Default |
|---|---|
| `driftRadius` / `driftHeight` / `driftSpeed` | `4f` / `2f` / `0.22f` |
| `pulseRate` | `1.6f` |
| `touchRadius` | `1.4f` m (Asa's chest to jelly centre) |
| `damageQuarters` | `1` (Range 1..8) |
| `pushSpeed` | `7f` |
| `stingCooldown` | `1.4f` s |
| `calmRadius` | `7f` m |
| `silenceColour` | `(0.36, 0.3, 0.55)` |

- **Drift:** position = home + `(Sin(t * s + ph1) * driftRadius, Sin(t * s * 0.7 + ph2) * driftHeight, Cos(t * s * 0.83 + ph1 * 1.3) * driftRadius)` with `s = driftSpeed * (1 + 0.35 * Max(0, pulse))`, `pulse = Sin(t * pulseRate * PI + ph3)`. Never above `seaLevel - 2.5`. Body squash: X/Z x `(1 - 0.12 * sq)`, Y x `(1 + 0.14 * sq)`.
- **Sting** (not calmed, zone driving Asa, not on boat): `pc.TakeDamage(damageQuarters, position)`, `UnderwaterZone.Push(away * pushSpeed)`, `Sparks(silenceColour, 14, speed 3)`, `Sfx.WispOrb` (0.7, 0.7).
- **Song interaction:** any song within `calmRadius` calms it for good: `Sfx.HuskFreed` (0.6, 1.4), `ColourBurst(20)`, `Notes(bloom, 10)`; colour rises at 0.6 per s (`_Saturation` 0.15 -> 1.2, `_EmissionColor` `silenceColour * 0.25` -> `bloom * 0.9`, halo `_Color` -> bloom); it rises 6 m at 0.35 m/s. Bloom colour is a random Helix palette colour.
- **Not saved.** No collider.


---

## 8. Systems

All paths are relative to `unity-package/Runtime/Game/`. All UI and systems code is in namespace `GodsRhythm.Game`.

### 8.1 Save system (`Systems/SaveSystem.cs`)

**Storage**

- Unity `PlayerPrefs`, one string entry. Key: `GodsRhythm.Save.v1` (`SaveSystem.Key`). Value: `JsonUtility.ToJson(SaveData)`. There is no save file on disk and only one slot.
- `SaveSystem.Version = 2` (version 2 added `layout`). `SaveSystem.LayoutId = "home-2.5x"`.
- Related PlayerPrefs entries owned by other classes (not part of the JSON):
  - `GodsRhythm.Map.Discovered` (MapScreen: `|`-joined point-of-interest ids).
  - `GodsRhythm.Map.Revealed` (MapScreen: `|`-joined ids/patterns marked by map fragments).
  - `GodsRhythm.Quest.ReachedFarIsland` (QuestTracker: int 0/1).
  - `GodsRhythm.Settings.*` (GameSettings, section 8.2).
  - `DemoEnding` progress key: not determined (outside these folders; cleared via `DemoEnding.ClearProgress()`).

**`SaveData` fields** (`[Serializable]` class, public fields)

| Field | Type | Meaning |
|---|---|---|
| `version` | int | Save format version, written as 2 |
| `layout` | string | World layout id the position belongs to (`"home-2.5x"`); empty in old saves |
| `songs` | List\<string\> | `Song.Id` of every song in `GameSession.Instance.Songs.Known` |
| `stones` | List\<string\> | GameObject names of `SongStone`s with `Restored` |
| `plants` | List\<string\> | GameObject names of `SongPlant`s with `Grown` |
| `freed` | List\<string\> | GameObject names of `SilentHusk`, `MuteWisp`, `GreyWarden` whose `Current == State.Freed` |
| `flags` | List\<string\> | `WorldFlags.Capture` output (opened chests, solved puzzles) |
| `zoneIds` | List\<string\> | `SongZone.zoneId` for every zone with a non-null `Place` |
| `zoneLevels` | List\<float\> | Parallel to `zoneIds`: `z.Place.Target` |
| `shards` | int | `Pickup.Shards` |
| `hasPosition` | bool | True if a position was captured |
| `px, py, pz` | float | Asa's last "good" position |
| `yaw` | float | Facing yaw (from `pc.visual.eulerAngles.y`, else the transform) |
| `hasHour` | bool | True if time of day was captured |
| `hour` | float | `DayNightCycle.Instance.Hour` |

All string lists are sorted with `StringComparer.Ordinal` before writing. Objects are found with `FindObjectsByType(..., FindObjectsInactive.Include, ...)` and identified by GameObject name, so names must be unique and stable.

**"Good position" tracking** (every frame once loaded): position is remembered only when the player is not on the boat, not climbing, not dead, `GameOverScreen.Active` and `TitleScreen.Active` are false, `pc.Motor != null` and `pc.IsOnGround`.

**When saves happen**

- Component fields: `loadOnStart = true`, `pollInterval = 1` s, `positionSaveInterval = 30` s (0 = off). `[DefaultExecutionOrder(50)]`.
- `Start` waits two frames, then `Load()` (if `loadOnStart`), sets `SaveSystem.Loaded = true`, and records the starting progress signature.
- Every `pollInterval` (unscaled time) it captures the state and writes if the progress signature changed OR the position save is due. Each write resets the 30 s position timer.
- Progress signature = songs | stones | plants | freed | `zoneId=round(level*100)` list | shards | flags. Position and hour are NOT in the signature (they only go out with the periodic/quit save).
- `OnApplicationQuit` and `OnApplicationPause(true)` save (if loaded and not suppressed).
- Explicit `SaveSystem.Instance.Save()` callers found: pause menu Quit (`UI/HUD.cs`), `MaestroBoss` on defeat (`Combat/MaestroBoss.cs`).
- On write, if no good position has been captured yet and an old save has one, the old `px/py/pz/yaw` are carried over.
- `SuppressSaves()` turns off autosave and save-on-quit for the session (used by the benchmark).

**Load** (`Load()` returns false if no valid save). Order:

1. Songs: each id looked up in `StarterSongs.All()` and `session.Songs.Learn(song)`.
2. Stones: `SendMessage("RestoreSilently")`; if still not restored, `st.Restore()`.
3. Plants: `SendMessage("GrowInstant")`; if still not grown, `GameSession.RaiseSongPlayed(StarterSongs.SongOfRoots, pl.position, pl.forward)`.
4. Freed enemies: `SendMessage("SetFreedImmediate")` on husks, wisps, wardens.
5. Zone levels last: `z.Place.SetTarget(level, instant: true)`.
6. `WorldFlags.Restore(flags)`, `Pickup.SetShards(shards)`.
7. Position: if `hasPosition` and the player is not on the boat, disables the CharacterController and calls `pc.ExitBoat(pos + Vector3.up * 0.05f, yaw)`, sets `pc.visual` rotation to the yaw.
8. Hour: `DayNightCycle.Instance.SetHour(hour)` if `hasHour`.

**Versioning** (`ReadSave`): rejects `version < 1` or `version > 2` (returns null = no save). If `version < 2` or `layout != "home-2.5x"`: keeps all progress, sets `hasPosition = false` (Asa starts at the spawn), upgrades version and layout. A JSON exception logs a warning and is treated as no save.

**New game** (`UI/TitleScreen.cs` `NewGame()`): deletes `SaveSystem.Key`, calls `MapScreen.ClearDiscoveries()`, `QuestTracker.ClearProgress()`, `DemoEnding.ClearProgress()`, `PlayerPrefs.Save()`. If a save had existed (already applied to the scene), sets shards to 0 and reloads the active scene, auto-starting play; otherwise starts immediately.

**Delete / debug hooks**

- F9 (`Keyboard.current.f9Key`, checked every frame, even before load): `DeleteSave()` removes `GodsRhythm.Save.v1`, `GodsRhythm.Map.Discovered`, `GodsRhythm.Quest.ReachedFarIsland`, suppresses saving for the session and shows HUD message `"Save deleted (dev). Restart to begin fresh.\nAutosave is off until then."` for 3 s. It does not delete `GodsRhythm.Map.Revealed`.
- `SaveSystem.HasSave` = `PlayerPrefs.HasKey(Key)`.
- `getsave` / `setsave`: no such identifiers exist anywhere in the repository (not determined; if they exist they are external test tooling).

### 8.2 Game settings (`Systems/GameSettings.cs`)

Static class. Stored in PlayerPrefs with prefix `GodsRhythm.Settings.`. `Boot()` runs `Load()` then `Apply()` at `RuntimeInitializeLoadType.AfterSceneLoad`; `HUD.Start` applies again. Menus change the static fields, call `Apply()` immediately and `Save()` when the settings page closes. `GameSettings.Changed` event fires after every `Apply()`.

| Setting (field) | Key suffix | Type | Allowed values | Default | Runtime effect |
|---|---|---|---|---|---|
| `MasterVolume` | `Master` | float | 0..1 | 1 | `AudioListener.volume` |
| `MusicVolume` | `Music` | float | 0..1 | 0.8 | `GameAudio.MusicVolume`; also `GameAudio.ambientVolume = base * MusicVolume` |
| `SfxVolume` | `Sfx` | float | 0..1 | 1 | Scales `GameAudio.sfxVolume`, `noteVolume`, `voiceVolume` from their scene-authored base values |
| `LookSensitivity` | `Look` | float | 0.25..3 (`MinSensitivity`, `MaxSensitivity`) | 1 | `GameInput.MouseSensitivity = base * v`; `GameInput.StickLookSpeed = base * Lerp(1, v, 0.6)`. Bases in `Input/GameInput.cs`: 0.12 deg/pixel, 160 deg/s |
| `InvertY` | `InvertY` | bool (int) | 0/1 | false | `GameInput.InvertY` |
| `PadLayout` | `PadLayout` | int | 0 Auto, 1 Nintendo, 2 Xbox, 3 PlayStation | 0 | Overrides `GameInput.Style` (button lettering and which face buttons are attack/talk/confirm/back) |
| `QualityLevel` | `Quality` | int | -1 (leave project level) .. `QualitySettings.names.Length - 1` | -1 | If >= 0: `QualitySettings.SetQualityLevel(level, true)` and shadow distance (below) |
| `VSync` | `VSync` | bool (int) | 0/1 | true | `QualitySettings.vSyncCount = VSync ? 1 : 0`; when off, `Application.targetFrameRate = -1` |
| `ShowFps` | `ShowFps` | bool (int) | 0/1 | false | HUD FPS counter |
| `RenderScale` | `RenderScale` | float | -1 (auto) or 0.5..1 (`MinRenderScale = 0.5`) | -1 | URP `renderScale = EffectiveRenderScale` (UI is unaffected) |
| `AntiAliasing` | `AA` | int | -1 auto, 0 off, 1 on | -1 | URP `msaaSampleCount = on ? max(2, authored) : 1` |
| `Effects` | `Effects` | int | -1 auto, 0 Low, 1 Medium, 2 High | -1 | Shadows, SSAO, bloom, grass density (below) |
| `TextScale` | `TextScale` | float | 0.8..1.6 | 1 | Scales dialogue, HUD message, captions and other text |
| `Captions` | `Captions` | bool (int) | 0/1 | true | Sound captions plus a dark plate behind HUD messages |
| `ColorblindHelix` | `CvdHelix` | bool (int) | 0/1 | false | Okabe-Ito Helix colours plus a shape per note |
| `ShakeMode` | `Shake` | int | 0 Full, 1 Reduced, 2 Off | 0 | `ShakeMultiplier` = 1 / 0.3 / 0 |
| `RhythmAssist` | `RhythmAssist` | int | 0 Off, 1 Wide, 2 Widest | 0 | `BeatJudge.Assist` = 1.0 / 1.3 / 1.6 |

Not present: rumble on/off, a frame-rate cap option, resolution/fullscreen options, language, key rebinding.

**Rhythm assist detail** (`Core/Music/BeatClock.cs`, class `BeatJudge`): `Assist` multiplies every timing window. Base windows in seconds: `BasePerfectWindow = 0.05`, `BaseGreatWindow = 0.09`, `BaseGoodWindow = 0.14`. So Off = 0.05/0.09/0.14, Wide (x1.3) = 0.065/0.117/0.182, Widest (x1.6) = 0.08/0.144/0.224.

**Helix colours** (`GameSettings.HelixColor(Base)`):

| Note | Normal (`Bases.Color`, `Core/Music/Helix.cs`) | Colour-blind |
|---|---|---|
| A | (0.98, 0.36, 0.33) warm red | (0.92, 0.42, 0.08) |
| T | (0.99, 0.80, 0.25) gold | (0.96, 0.90, 0.30) |
| C | (0.30, 0.62, 0.98) sky blue | (0.22, 0.56, 0.92) |
| G | (0.36, 0.86, 0.45) leaf green | (0.80, 0.47, 0.70) |

**Reset**: `ResetToDefaults()` resets Master/Music/Sfx/Look/InvertY/PadLayout/Quality/VSync/ShowFps/RenderScale/AA/Effects. `ResetAccessibility()` resets TextScale/Captions/ColorblindHelix/ShakeMode/RhythmAssist. Neither saves by itself.

**Low-power GPU detection** (`LowPowerGpu`), exact rule on `SystemInfo.graphicsDeviceName` lower-cased as `n`:

`n.Contains("intel") || n.Contains("uhd") || n.Contains("iris") || (n.Contains("vega") && !n.Contains("rx ")) || n.Contains("radeon(tm) graphics") || n.Contains("adreno") || n.Contains("mali") || (SystemInfo.graphicsMemorySize > 0 && SystemInfo.graphicsMemorySize < 1500)`

Automatic choices when a setting is at its auto value:

| Setting | Low-power GPU | Otherwise |
|---|---|---|
| `EffectiveRenderScale` | 0.75 | 1 |
| `EffectiveAntiAliasing` | off | on |
| `EffectiveEffects` | 1 (Medium) | 2 (High) |

`EffectsLow` = `EffectiveEffects < 2` (true for Low and Medium).

**Effects levels** (applied in `ApplyResolution()` to the active URP asset; originals are captured once and restored in the editor on quit):

| Item | Low (0) | Medium (1) | High (2) |
|---|---|---|---|
| Shadow cascades | 1 | 1 | authored |
| Main light shadow map | min(1024, authored) | min(1024, authored) | authored |
| Shadow distance | min(45, current) | min(45, current) | authored (when `QualityLevel < 0`) |
| SSAO renderer feature | off | on, `Downsample = true`, `Samples` enum index 1 (Medium), authored blur | authored |
| Bloom (every Volume profile) | `highQualityFiltering = false`, `downscale = Quarter` | same as Low | authored |
| `GrassField.QualityDensity` | 0.5 | 0.75 | 1 |
| `GrassField.QualityDetail` | 0.6 | 0.6 | 1 |

**Quality level and shadow distance**: when `QualityLevel >= 0`, `ShadowDistanceFor(level) = Lerp(40, 160, level / (names.Length - 1))` metres is written to `QualitySettings.shadowDistance` and the URP asset (then the Effects cap of 45 m still applies on Low/Medium). `DisplayedQuality` shows the project's current level until the player picks one. `QualityName(level)` returns `QualitySettings.names[level]` or `"Default"`.

**Frame rate / V-sync**: no frame-rate cap exists. `vSyncCount` is 1 or 0; with V-sync off `Application.targetFrameRate = -1` (uncapped).

### 8.3 Benchmark mode (`Systems/Benchmark.cs`)

Started at `AfterSceneLoad` only if the command line contains `-grbench`. Creates a `DontDestroyOnLoad` object "GR Benchmark". `Benchmark.Running` is true for the session.

| Flag | Effect |
|---|---|
| `-grbench` | Run the benchmark, then quit |
| `-grquality N` | `GameSettings.QualityLevel = N` |
| `-grscale F` | `GameSettings.RenderScale = F` (0.5..1, invariant-culture float) |
| `-graa N` (0 or 1) | `GameSettings.AntiAliasing` |
| `-greffects N` (0, 1 or 2) | `GameSettings.Effects` |
| `-grnopost` | Camera post-processing off on every camera (URP) |
| `-grnoshadows` | Every `Light.shadows = None` |
| `-grnograss` | Every `GrassField` disabled (count logged) |
| `-grnoocean` | `OceanSystem` renderers disabled |
| `-grnofar` | MeshRenderers further than 150 m from (0, 9, -24) disabled (except ocean) |
| `-grshots TAG` | Screenshot per spot: `persistentDataPath/bench_TAG_<spot>.png` |

Sequence:

1. Applies settings, then forces `QualitySettings.vSyncCount = 0`, `Application.targetFrameRate = -1`, and `SaveSystem.Instance.SuppressSaves()`.
2. Logs a header line: GPU name, CPU, resolution, quality name, render scale, AA on/off, effects name, and " (low-power GPU detected)" if applicable. Logs `[GR Bench] probes:...` if any probe flag is set.
3. Waits `SettleSeconds = 2.5` s (real time), measures "title flyover" for `MeasureSeconds = 6` s.
4. Calls `TitleScreen.RequestStart()`, waits 4 s.
5. For each spot: teleport, wait 2.5 s, measure 6 s (plus optional screenshot).

| Spot | Position |
|---|---|
| `village` | (0, 9, -24) |
| `cliffs` | (-13, 10, 8) |
| `fortress` | (847, 81, -480) |
| `dock` | (261.7, 2.5, 219.6) |
| `frostcrown` | (-12, 0, 1110) (height taken from the ground) |

Teleport: raycast down from `pos + up*3` (or from y = 400 if the spot's y is 0), up to 800 m, lands at hit + 0.3 m; CharacterController disabled around the move.

Measurement per spot: frame count, average FPS, average ms, worst frame ms, over 6 s of real time. Line format: `[GR Bench] {name}: {fps:0.0} fps avg ({ms:0.0} ms), worst frame {ms:0.0} ms, {n} frames`.

Output: every line goes to the player log via `Debug.Log` and to `Application.persistentDataPath/grbench.txt`. Ends with `[GR Bench] done` and `Application.Quit()`. Total run time is roughly 2.5 + 6 + 4 + 5 x 8.5 = about 55 s.

### 8.4 Pickups (`Systems/Pickup.cs`, `Systems/PickupSettings.cs`)

`enum PickupKind { Heart, SongShard }`. Pickups are built at runtime (no prefabs).

| Kind | Value on collect | Feedback |
|---|---|---|
| Heart | `pc.Health.Heal(Health.QuartersPerHeart)` (one full heart) | `GameAudio.PlayNote(Base.C, 0.75)`, `Sfx.PickupHeart`, 12 note particles, ring |
| SongShard | `Pickup.Shards + 1` (static counter, saved) | random note at 0.6, `Sfx.PickupShard`, 14 note particles, ring, HUD message `"Song shard  x{Shards}"` for 1.6 s |

**Static API**

- `Pickup.Shards` (int), `Pickup.ShardsChanged` (`Action<int>`), `Pickup.SetShards(int count)` (clamped >= 0).
- `Pickup.Spawn(Vector3 at, PickupKind kind)`: spawns at `at + up*0.35`.
- `Pickup.SpawnBurst(Vector3 at, PickupKind kind, int count)`.
- `Pickup.DropReward(Vector3 at, float heartChance, float shardChance)`: if the player is hurt, heart with `heartChance`; otherwise shard with `shardChance` (never both).
- `Pickup.OnGrassCut(Vector3 p)` = `DropReward(p, 0.15f, 0.10f)`; subscribed to `CuttableGrass.Cut` by `PickupSettings.OnEnable`.
- `Pickup.IsPlayerHurt()`: `Health.Quarters < Health.MaxQuarters`.
- `MaxLive = 40`: at the cap the oldest live pickup is destroyed.

**Behaviour** (phases `Pop`, `Rest`, `Magnet`)

- Pop: initial velocity = random horizontal direction x random 0.8..1.8 m/s plus up 4.2..5.4 m/s; gravity 14 m/s2. Lands at ground + `restHeight * 0.6`; one bounce if falling faster than 2.5 m/s (vertical x -0.35, horizontal x 0.5). Destroyed if y < -40. Ground = highest raycast hit below (80 m, ignoring the player and triggers) or the ocean surface - 0.1.
- Rest: floats at ground + `restHeight`, bob = `sin((time + offset) * 2.6) * 0.08` m, eased with rate 8.
- Magnet: starts when age > 0.35 s, distance to (player + up 0.8) < `magnetRadius`, player alive, no game-over, not on the boat. Speed starts at max(3, current speed), accelerates 22 m/s2. Collected within 0.45 m.
- Spin: 110 deg/s (540 deg/s while magnetised). Hearts tilt +-8 deg. Scale pulse +-4% at 5.2 rad/s; shrinks to 60% while flying in. Halo pulses +-12%.
- Sparkle: one `GameFX.Notes` particle every 0.3..0.65 s.
- Lifetime: blinks for the last `blinkTime` seconds (blink frequency 3 Hz rising to 12 Hz, visible 65% of each cycle), destroyed at `lifetime` with a spark burst. Never expires while magnetised.

**`PickupSettings`** (singleton MonoBehaviour on the Systems object)

| Field | Default |
|---|---|
| `heartMesh`, `heartMaterial` | assigned by the scene builder |
| `heartScale` | 0.22 |
| `heartSparkle` | (1, 0.45, 0.5) |
| `shardMesh`, `shardMaterial` | assigned by the scene builder |
| `shardScale` | 0.22 |
| `shardSparkle` | (0.55, 0.9, 1) |
| `haloMesh`, `heartHaloMaterial`, `shardHaloMaterial` | optional; halo scale = model scale x 3.2, no shadows |
| `magnetRadius` | 2.5 m |
| `lifetime` | 25 s |
| `blinkTime` | 5 s |
| `restHeight` | 0.45 m |

Fallback without `PickupSettings`: scale 0.32, a sphere (heart, colour (0.95, 0.25, 0.32)) or a cube rotated (45, 0, 45) (shard, colour (0.5, 0.85, 1)), primitive scale 1.8; same behaviour defaults.

### 8.5 Day/night

Not in Systems. It lives in `World/DayNightCycle.cs` (class `DayNightCycle`; SaveSystem only reads `Hour` and calls `SetHour`).

---

## 9. UI

All UI is Unity IMGUI (`OnGUI`), no prefabs or image files. Every screen computes `s = Screen.height / 1080f` and multiplies all pixel values below by `s` (values below are in 1080p pixels unless stated). Animations use unscaled time. Lower `GUI.depth` draws on top: GameOverScreen -100, PhotoMode -30, TitleScreen -20, MapScreen -10, SaveIndicator -8, HUD 0 (-5 when paused), HurtFeedback 10.

### 9.1 Style, fonts and palette (`UI/CelticStyle.cs`, `UI/Resources/GRFonts/README.md`)

**Font files** (in `Resources/GRFonts/`, loaded with `Resources.Load<Font>("GRFonts/<name>")`): `UncialAntiqua-Regular.ttf`, `Cinzel-Regular.ttf`, `Cinzel-Bold.ttf`, `CormorantGaramond-Medium.ttf`, `CormorantGaramond-SemiBold.ttf`, `CormorantGaramond-Italic.ttf`.

| `CelticFont` role | Font (fallback order) | Used for |
|---|---|---|
| `Title` | Uncial Antiqua, Cinzel Bold, Cinzel Regular | Logo, page titles, name tags, boss name, map title, game-over title |
| `Heading` | Cinzel Regular, Cinzel Bold | Value text in settings rows, prompt action labels, "Songs you know", "Saving" |
| `HeadingBold` | Cinzel Bold, Cinzel Regular | Menu buttons, key-coin letters, shard count, compass letters, centre message, Helix key labels |
| `Body` | Cormorant Garamond Medium, SemiBold | Dialogue text, controls page, help overlay, song list, photo panel |
| `BodySemi` | Cormorant Garamond SemiBold, Medium | Settings row labels, captions, objective line, FPS, compass landmark labels, title hint line |
| `Italic` | Cormorant Garamond Italic, Medium, SemiBold | Subtitle, game-over hint, pause objective, map footer |

If a file is missing the role falls back as listed, then to the built-in font with a synthetic bold/italic style.

**Size correction** `FontPx(role, px, min)`: Cormorant sizes x1.14, Cinzel sizes x0.93, Uncial x1, rounded, clamped to `min`. `SoftScale(k) = Lerp(1, GameSettings.TextScale, k)`. `FitWidth` / `FitHeight` shrink a font to fit a box.

**Palette constants (`CelticStyle`)**

| Name | RGB (0..1) | Hex |
|---|---|---|
| `Gold` | 0.94, 0.75, 0.38 | #F0BF61 |
| `GoldLight` | 1, 0.91, 0.64 | #FFE8A3 |
| `GoldDeep` | 0.58, 0.38, 0.14 | #946124 |
| `Bronze` | 0.52, 0.33, 0.16 | #855429 |
| `Ink` | 0.06, 0.04, 0.03 | #0F0A08 |
| `Abyss` | 0.01, 0.01, 0.04 | #03030A |
| `Indigo` | 0.07, 0.08, 0.21 | #121436 |
| `Teal` | 0.04, 0.19, 0.23 | #0A303B |
| `Cream` | 1, 0.95, 0.84 | #FFF2D6 |
| `SeaMist` | 0.76, 0.89, 0.98 | #C2E3FA |
| `Vellum` | 0.95, 0.89, 0.74 | #F2E3BD |
| `ParchInk` | 0.19, 0.12, 0.07 | #301F12 |
| `Sapphire` | 0.22, 0.45, 1 | #3873FF |
| `Emerald` | 0.16, 0.80, 0.52 | #29CC85 |
| `Ruby` | 0.90, 0.12, 0.22 | #E61F38 |

`MenuWidgets` (in `UI/SettingsMenu.cs`) also defines: `PanelBody` (0.10, 0.11, 0.22, 0.94), `PanelEdge` (0.03, 0.03, 0.08, 0.6), `Cream` (1, 0.95, 0.82), `Gold` (1, 0.84, 0.45), `Ink` (0.16, 0.12, 0.12).

Plate (enamel plaque) gradients, top to bottom: `Normal` (0.11, 0.15, 0.30) to (0.04, 0.07, 0.16); `Accent` (0.08, 0.31, 0.35) to (0.02, 0.13, 0.17); `Focus` (0.20, 0.27, 0.47) to (0.08, 0.13, 0.27); `Urgent` (0.46, 0.11, 0.20) to (0.22, 0.04, 0.10).

**Frame/panel style**: dark panels are an indigo-to-teal vertical gradient (top (0.075, 0.085, 0.215), bottom (0.035, 0.165, 0.205)) with a vignette, a thin gold hairline, a tiled two-strand gold interlace (knotwork) border and a round gold triquetra medallion at each corner, over a soft drop shadow. Parchment panels (dialogue, map mat) are warm cream (0.95, 0.89, 0.75) with burnt edges, two `GoldDeep` rules and small corner medallions. Other shared pieces: nine-sliced enamel plates with a gold rule, faceted gems in gold bezels, a gold swallowtail ribbon, a three-armed triskele, a twisted-cord divider with a centre triskele, a bronze "astrolabe" compass strip, a bronze dial, bronze key coins, and a knot-rimmed ruby heart. All textures are generated procedurally at runtime.

Panel open animation (`CelticStyle.Panel` with `open < 1`): cubic ease-out, height grows from 60% to 100%, width from 92% to 100%, alpha = `open * 2` clamped. `MenuWidgets.OpenT` runs 0..1 over 0.22 s after each page change; content fades in over the last 70%.

### 9.2 Menu navigation and widgets (`UI/SettingsMenu.cs`: `MenuNav`, `MenuWidgets`)

**`MenuNav`** (polled once per frame):

| Action | Keyboard | Gamepad |
|---|---|---|
| Up/Down/Left/Right | Arrows or W/S/A/D | D-pad; left stick past 0.6 (first repeat after 0.4 s, then every 0.12 s) |
| Confirm | Enter, numpad Enter, Space | Nintendo style: `buttonEast` (A); other styles: `buttonSouth` |
| Back | Esc, Backspace | Nintendo style: `buttonSouth` (B); other styles: `buttonEast` |

**`MenuWidgets`**: rows are focused by up/down (wraps) or by a real mouse move over a row (only when the cursor is visible and unlocked). Up/down plays `Sfx.UiMove`; select plays `Sfx.UiSelect`.

- `Button`: full-width plate; focused = `Focus` plate with gold halo pulse (4 rad/s), shimmer sweep, a gem at each end (Emerald if accent, else Sapphire) and `GoldLight` text; unfocused = small gold lozenges and `Cream` text; disabled = grey text (0.62, 0.62, 0.68, 0.6). Font HeadingBold 27 px.
- `Slider`: label at left (BodySemi 26 px), track from 40% to 82% of the row (12 px high, gold fill, sapphire gem knob 30 px), value text at right (Heading 22 px). Mouse drag, or left/right steps of 5% of the range.
- `Toggle`: label plus a 76 x 34 px switch at the right; on = green groove (0.06, 0.33, 0.24) with emerald knob at right, off = dark groove with dull stone at left. Confirm/left/right flips it. Select sound pitch 1.1 on, 0.9 off.
- `Cycle`: label plus "<" and ">" bronze coins either side of the value; left/right/confirm steps; returns -1/0/+1.

### 9.3 Title screen (`UI/TitleScreen.cs`)

- `TitleScreen.Active` is true until the game begins; player input is locked, the gameplay camera is disabled, the cursor is unlocked. `[DefaultExecutionOrder(1000)]`.
- Flyover camera: orbits `orbitCenter = (-1, 6, -26)` at `orbitRadius = 45`, `orbitHeight = 34` (+ `sin(t * 0.15) * 3`), `orbitSpeed = 4` deg/s, start angle 200 deg, looking at the centre 2 m lower.
- Fades in over 2.5 s. A full-screen dark-blue vignette (0.04, 0.06, 0.14) at up to 0.85 alpha.
- Logo: `title = "GOD'S RHYTHM"`, Title font 118 px (fit to screen width - 160), in a rect at y = 20% of screen height, 160 px high, letter tracking 10 px, gold two-tone face with shine oscillating at 0.6 rad/s, size "breathing" +-1% at 0.8 rad/s.
- Divider under the logo unfolds from 120 px to min(760 px, 60% width) between t = 0.6 s and 1.8 s.
- Subtitle: `subtitle = "Every heart holds a song"`, Italic 36 px, colour (0.86, 0.93, 1), fades in from t = 1 s over 1.5 s.
- Menu appears `menuDelay = 1.6` s after start, fading in over 0.6 s (rising 24 px); presses are ignored until it is at least 50% faded in.

**Main menu** (panel 440 px wide at y = 52% of screen height, rows 58 px with 12 px gap), in order:

| Item | Shown | Action |
|---|---|---|
| Continue | only if `SaveSystem.HasSave` (accent, default focus) | `BeginGame()` |
| New Game | always (accent when no save) | With a save: opens the confirm page. Without: `NewGame()` |
| Settings | always | Opens `SettingsMenu` (section 9.4) |
| Quit | always | `GameSettings.Save()`, then `Application.Quit()` |

**Confirm page** (panel 620 px wide at y = 50%): title "Start a new journey?", text "Your saved progress will be erased." (colour (1, 0.86, 0.7)), buttons "Keep my save" (accent, default; also Back) and "Erase and begin" (`NewGame()`).

**Hint line** (bottom, y = height - 54, BodySemi 22 px, 60% white): keyboard `"Arrows / mouse  choose        Enter  select        Esc  back"`; gamepad `"D-pad / stick  choose        {MenuConfirmKey}  select        {MenuBackKey}  back"`.

**Starting play** (`BeginGame`): sets `Active = false`, `Time.timeScale = 1`, locks the cursor.

- Continue: camera sweeps from the flyover pose into the gameplay camera over `blendSeconds = 1.8` s (double smoothstep, arcing up to 8 m at the midpoint); title fades out in the first 40% of the blend; plays `Sfx.SongLearned` at 0.7; unlocks the player at the end.
- New Game with `playIntro = true`: `IntroCutscene.Play()` takes the camera; the title fades over 1.2 s.
- `RequestStart()` starts as if Continue was chosen (used by the benchmark).

### 9.4 Pause menu, Settings, Accessibility, Controls (`UI/HUD.cs`, `UI/SettingsMenu.cs`)

**Pause**: Esc or gamepad Start (`input.PausePressed`) opens it (not on the title). `Time.timeScale = 0`, cursor unlocked, full-screen dim (0.01, 0.02, 0.05, 0.58). On the main page Esc / Start / Back resumes (after 0.05 s).

Main page: panel 460 px wide, centred, title "Paused"; if `QuestTracker.Current` is non-empty it is shown under the title in Italic 21 px, colour (1, 0.88, 0.62). Rows (60 px, gap 12 px), in order:

| Item | Action |
|---|---|
| Resume (accent) | `HUD.Resume()` |
| Settings | Settings page |
| Controls | Controls page |
| Photo mode (disabled unless `PhotoMode.CanEnter(ignorePause: true)`) | Resume, then `PhotoMode.Enter()` |
| Quit | `GameSettings.Save()`, `SaveSystem.Instance.Save()`, `Application.Quit()` |

**Settings page** (shared by title and pause; panel min(760 px, screen - 40) wide, title "Settings", 15 rows of 52 px with 6 px gap). Changes apply immediately; saved on close if anything changed.

| # | Row label | Widget | Choices / display |
|---|---|---|---|
| 1 | Master volume | Slider | 0..1, shown as "NN%" |
| 2 | Music volume | Slider | 0..1, "NN%" |
| 3 | Sound effects | Slider | 0..1, "NN%" |
| 4 | Look sensitivity | Slider | 0.25..3, shown as "0.00x" |
| 5 | Invert camera Y | Toggle | on/off |
| 6 | Controller buttons | Cycle | "Auto (<detected style>)", "Nintendo (A B X Y as on a Pro Controller)", "Xbox", "PlayStation" |
| 7 | Quality | Cycle | every `QualitySettings.names` entry (wraps) |
| 8 | Resolution scale | Cycle | "Auto (NN%)", 50%, 60%, 70%, 80%, 90%, 100% (`ScaleSteps = { -1, 0.5, 0.6, 0.7, 0.8, 0.9, 1 }`) |
| 9 | Effects | Cycle | "Auto (low/medium/high)", "Low", "Medium", "High" |
| 10 | Anti-aliasing | Cycle | "Auto (on/off)", "Off", "On" |
| 11 | V-sync | Toggle | on/off |
| 12 | Show FPS | Toggle | on/off |
| 13 | Accessibility... | Button | opens the sub-page |
| 14 | Reset to defaults | Button | `GameSettings.ResetToDefaults()` |
| 15 | Back (accent) | Button | closes the page (also Esc / pad back) |

**Accessibility sub-page** (panel min(820 px, screen - 40) wide, title "Accessibility", rows 56 px, gap 8 px):

| # | Row label | Widget | Choices / display |
|---|---|---|---|
| 1 | Text size | Slider | 0.8..1.6, shown as "NN%" |
| 2 | Captions | Toggle | on/off |
| 3 | Colour-blind Helix | Toggle | on/off |
| 4 | Camera shake | Cycle | "Full", "Reduced", "Off" |
| 5 | Rhythm assist | Cycle | "Off", "Wide", "Widest" |
| - | (preview strip, 70 px) | - | the four Helix keys drawn live with current colours/shapes |
| 6 | Reset accessibility | Button | `GameSettings.ResetAccessibility()` |
| 7 | Back (accent) | Button | returns to Settings |

**Controls page** (`ControlsPage`; panel min(980 px, screen - 40) x 640 px, title "Controls", Body 24 px x TextScale, text colour (1, 0.97, 0.90) in a dark inset well, one "Back" button 320 x 56 px). Text (gamepad names follow the pad style; `{s}`=PadSouth, `{e}`=PadEast, `{atk}`/`{talk}` = attack/talk buttons, `{lb}`=PadLeftBumper, `{lt}`=PadLeftTrigger):

```
Move   WASD / left stick          Walk   hold Alt
Camera   mouse / right stick
Jump   Space / {s}          Roll   Left Shift / {e}
Staff   left mouse / {atk}          Lock on   hold right mouse / {lt}
   While locked on: Jump + left/right = side hop, Jump + back = backflip
Put staff away / take it out   R / D-pad down
Helix   hold Q / {lb}, then play notes 1 2 3 4  (A T C G)
   Gamepad: hold {lb} and press {s} {e} {PadWest} {PadNorth}
Boat   E / {talk} to board or go ashore, W / stick forward to sail, S / back to furl and row,
   A/D / stick to steer, Space / {s} sail up or down, Shift / {e} hop
Talk   E / {talk} near people
Map   M / {PadView} button          Pause   Esc / Menu button
Photo mode   P / click both sticks (L3 + R3)
Help overlay   F1
```

### 9.5 Button glyph mapping (`Input/GameInput.cs`, used by all prompts)

- Keyboard vs gamepad: `GameInput.LastUsedGamepad` flips to true on any pad button, trigger past 0.4 or stick past 0.3 magnitude; flips to false on any key press, mouse click or mouse movement over 2 pixels in a frame. An idle device does not change it.
- Pad style (`GameInput.Style`): forced by `GameSettings.PadLayout` 1/2/3; in Auto: `SwitchProControllerHID` or product/manufacturer containing "pro controller", "nintendo" or "switch" = Nintendo; `DualShockGamepad` or name containing "dualshock", "dualsense" or "wireless controller" = PlayStation; anything else = Xbox.
- Glyphs are plain text drawn on a bronze coin (no icon images).

| Physical position | Nintendo | Xbox | PlayStation |
|---|---|---|---|
| South (`PadSouth`) | B | A | Cross |
| East (`PadEast`) | A | B | Circle |
| West (`PadWest`) | Y | X | Square |
| North (`PadNorth`) | X | Y | Triangle |
| Left bumper | L | LB | L1 |
| Right bumper | R | RB | R1 |
| Left trigger | ZL | LT | L2 |
| Right trigger | ZR | RT | R2 |
| View/select (`PadView`) | `-` (the minus button) | View | Share |

| Prompt token | Keyboard text | Gamepad: Nintendo | Gamepad: Xbox / PlayStation |
|---|---|---|---|
| `InteractKey` (`{interact}`) | E | Y (west button) | Y / Triangle (north button) |
| `AttackKey` (`{attack}`) | Click | X (north button) | X / Square (west button) |
| `JumpKey` (`{jump}`), `SailKey` (`{sail}`) | Space | B (south) | A / Cross (south) |
| `HopKey` (`{hop}`), `DiveKey` | Shift | A (east) | B / Circle (east) |
| `HelixKey` (`{helix}`) | Q | L | LB / L1 |
| `LockOnKey` (`{lockon}`) | Right mouse | ZL | LT / L2 |
| `StowKey` | R | D-pad down | D-pad down |
| `MenuConfirmKey` | (Enter) | A | A / Cross |
| `MenuBackKey` | (Esc) | B | B / Circle |

Actions are bound by position: south = jump, east = roll, attack = west (north on Nintendo), talk = north (west on Nintendo). Menus confirm with east on Nintendo, south otherwise.

### 9.6 Context prompts (`UI/ContextPrompt.cs`)

- Stack of badges in the bottom-right: right edge at screen width - 30, bottom row at y = height - 74 - row height, rows stacked upward with 12 px gap. Row height `50 * SoftScale(0.5)`.
- Badge (`CelticStyle.PromptBadge`): enamel plate (0.94 alpha), 6 px padding, a bronze key coin with the key text (HeadingBold 20 px; pill-shaped for long names), 14 px gap, the action label (Heading 24 px, `Cream`; `GoldLight` when urgent). Urgent badges use the `Urgent` plate and a pulsing gold halo (6 rad/s).
- Fade in at 8/s, out at 5/s, sliding 40 px from the right. On content change each row pops (scale +8%) staggered from the bottom up.
- Hidden when: no player, title active, any menu open, dialogue open, `HUD.Hidden`.
- `enemyRange = 7` m, `parryRange = 4.2` m.

| State | Entries (key: label) |
|---|---|
| On boat (no haul in progress) | Interact: "Haul up" (urgent, if a sunken treasure is haulable) / "Talk" (urgent, Moralith) / "Go ashore"; Sail: "Lower sail to stop" (urgent, sail up over a treasure spot) / "Lower sail" / "Raise sail"; Hop: "Hop" |
| Riding (input not locked) | Interact: "Get down"; Hop: "Gallop"; Jump: "Leap" |
| On ladder / hanging (can let go) | Jump: "Climb up" (hanging and can climb) ; Jump: "Jump off" (ladder); Hop: "Let go" |
| On foot, Helix not out, not climbing, input not locked | One Interact entry, first match of: "Board" (free boat in reach), "Talk" (Villager), "Talk" (CastPresence), "Check"/"Open" (locked/unlocked TreasureChest), "Talk" (Rimewing), "Talk" (Neve), `DarachHorse.InteractLabel`, "Climb" (ladder in reach). Plus Attack: "Parry!" (urgent, parryable attack within 4.2 m) or "Attack" (lock target, or an enemy with a visible bar within about 7 m) |

### 9.7 Dialogue box (`UI/DialogueBox.cs`)

- API: `DialogueBox.Open(speaker, lines, nameColor, owner, voicePitch = 1.8f, onClosed, voiceSpeaker)`; `OpenTimed(..., secondsPerLine, ...)` for narration; `CloseNow()`. Statics: `IsOpen`, `IsTyping`, `Owner`, `LastClosedFrame`, `IsVoiced`, `IsSpeaking`, `VoiceLevel`. Empty lines are dropped. Player input is locked while open. `[DefaultExecutionOrder(100)]`.
- Layout: bottom centre. Width `min(1180 * Lerp(1, TextScale, 0.5), screen width - 48)`, height `min(200 * TextScale, 45% of screen height)`, bottom edge 46 px above the screen bottom. Parchment panel at 0.97 alpha. Pop-in over 0.18 s (ease-out; grows from 90% width and zero height).
- Text: Body 30 px x TextScale, colour `ParchInk` (#301F12), word-wrapped, inset 46 px left, 38 px top, 110 px less width. The untyped remainder is drawn fully transparent so words do not reflow; the newest 4 letters fade in.
- Name plate: speaker name in Title font 27 px on a gold swallowtail ribbon, 50 px high, starting 30 px from the box's left edge and overlapping its top edge, with a round jewel in `nameColor` at its left; fades in over 0.35 s. Omitted if the speaker is empty.
- Portrait: none. Choices: none (linear lines only).
- Typewriter: `charsPerSecond = 40`. Extra pause `sentencePause = 0.22` s after `. ! ?` and `commaPause = 0.08` s after `, ; :` (only at the end of a word). A blip (`Sfx.DialogueBlip`, `blipVolume = 0.16`, pitch `Lerp(1, voicePitch, 0.3) * random 0.94..1.06`) every `blipEvery = 3` letters/digits.
- Voice lines: `VoiceLines.Find(voiceSpeaker, rawLine)` (default voice speaker = the shown name). If a clip exists it plays, blips are off, and typing speed becomes `max(6, text length / max(0.3, clip.length * 0.85))` chars/s with no punctuation pauses.
- Advance: Interact, Attack or Jump (not on the opening frame, not while a menu is open). First press completes the typing (voice continues); next press shows the next line (plays one blip at 1.4x volume if unvoiced) or closes on the last line.
- Timed narration: presses ignored; each line holds `max(1, secondsPerLine)` s, or `clip.length + 0.45` s if longer.
- Continue marker (line finished, not timed): a 34 px gold triskele at the bottom-right (66 px from right, 54 px from bottom) spinning at 140 deg/s and bobbing 4 px; on the last line it is still, with a pulsing glow.
- Tokens replaced in lines: `{interact} {attack} {jump} {sail} {hop} {helix} {lockon}` (section 9.5).
- Not drawn during the title or photo mode.

### 9.8 HUD (`UI/HUD.cs`)

`HUD.IsMenuOpen` = paused, map open or photo mode. `HUD.Hidden` = photo mode, intro cutscene, demo ending or a Chapter One cutscene; while hidden only the centre message and captions draw. Nothing draws on the title.

| Element | Position / size | Contents and behaviour |
|---|---|---|
| Hearts | Top-left, first heart at (20, 20), 40 px each, 2 px spacing | `MaxQuarters / QuartersPerHeart` hearts; each ruby fills left-to-right in quarters inside a gold knot rim, dark socket (0.22, 0.06, 0.09) when empty. On one heart or less the first heart beats (+7% at 3.2 rad/s, sharp pulse) |
| Song-shard counter | Right of the hearts (+14 px), 40 px high plate | Rotated pale-blue lozenge (0.50, 0.85, 1) in a gold setting, then the count in HeadingBold 24 px `GoldLight`. Pops +18% with a blue halo when the count rises |
| Song Keys | Right of the shard counter (+10 px), 108 x 40 px plate; only if `SongKey.AnyInScene` | Four small key icons, lit in the note colour once `SongKey.Has(base)`, grey otherwise |
| Compass | Top centre, y = 18, width min(560, 42% of screen), 40 px high | Bronze strip showing +-90 deg around the camera yaw; N/E/S/W letters (N in red (1, 0.50, 0.42), others `GoldLight`), diamonds every 45 deg, ticks every 15 deg, fading toward the edges; ruby gem lubber mark at centre. Landmarks below the strip as coloured lozenges with "Name  NNm": "Warden" (0.72, 0.42, 0.95) until freed, "Boat" (0.85, 0.62, 0.35) when not aboard, "Isle" (0.40, 0.85, 0.65); off-range marks clamp to the edge, smaller, 55% alpha, no label; hidden within 3 m |
| Wind gauge | Top-right, 90 px bronze dial, 24 px from the edges | Nine gold beads (5 to 11 px) along the wind direction relative to camera yaw (`windYaw - cam.Yaw`); label "WIND" below |
| Beat indicator | Bottom centre, 70 px above the bottom | A dot (1, 0.95, 0.7) of 16 px growing to 26 px on each beat (`pulse = (1 - BeatPhase)^6`); alpha 0.25 + 0.6 x pulse (x0.4 when the Helix is put away) |
| Helix note keys | Only while the Helix is out; four keys 120 x 54 px, 10 px apart, centred, 170 px above the bottom | Labels `"A   [1 / J]"`, `"T   [2 / K]"`, `"C   [3 / L]"`, `"G   [4 / ;]"` on enamel keys in the note colour with a gold rim; colour-blind mode adds a white shape (A circle, T triangle, C square, G diamond) |
| Recent notes | Above the keys (about 230 px above the bottom) | Letters of `helix.RecentNotes` in the centre-message font; in colour-blind mode 26 px coloured shapes instead |
| Song list | Left, x = 24, y = 35% of screen height, 400 px wide; only while the Helix is out | Panel titled "Songs you know"; one line per known song: `"> "` if a prefix is in progress else three spaces, then `DisplayName`, three spaces, `Notation` |
| Enemy health bars | World-anchored at `e.BarPosition`, 84 x 9 px, within 30 m, only when `e.ShowBar` | Red fill (0.95, 0.34, 0.3), gold rim, plus a cream "recent damage" trail that drains at 0.35 per second |
| Boss bar | Top centre, y = 150, width min(760, 60% of screen), 18 px high | Purple fill (0.86, 0.3, 0.95), triquetra medallion caps, `boss.DisplayName` above in Title font 30 px |
| Lock-on reticle | At `CurrentLockTarget.MarkerPosition` on screen | 18 px yellow diamond (1, 0.85, 0.2) inside a triskele ring 2.3x larger turning 60 deg/s at 55% alpha |
| Parry prompt | 2.9 m above `parry.ParryPosition`, when a parryable attack is within 4.2 m | Text "PARRY! (attack now)" in `GoldLight` |
| Centre message | `HUD.ShowMessage(text, seconds)`; rect x 15%..85%, y = 68% of screen height, 110 px x TextScale | HeadingBold (26 x 1.15) px x TextScale, colour (1, 0.92, 0.70), fades over its last 0.5 s; with Captions on it sits on a dark plate (0.02, 0.04, 0.09, 0.62) with a gold rule. Not drawn while the map is open |
| Sound caption | `HUD.Caption(text, seconds)`; centred at y = 86% of screen height, or just above the dialogue box when one is open | Only when Captions is on. BodySemi 23 px x TextScale, colour (1, 0.97, 0.86), dark plate (0.01, 0.02, 0.05, 0.72) with gold rule |
| Mouse hint | Bottom centre, 40 px above the bottom | "Click the game to control the camera with the mouse" when the cursor is not locked and no menu is open |
| FPS counter | Right edge, y = 150 | "NN FPS", averaged over 0.5 s; green at >= 55, yellow at >= 30, red below |
| Help overlay | Bottom-right panel 670 x 580 px | Toggled with F1; shown at start and auto-hides after 14 s. Header "GOD'S RHYTHM - controls   (F1 to hide/show)", the controls text (section 9.4), then three tip lines beginning "Try: answer the singing stone, play the Song of Breath (G A C  C A G)" |

Not present in the HUD: air meter, stamina meter, minimap. Map key routing: M or gamepad Select/View toggles `MapScreen`; also closes on pause or Back.

### 9.9 Quest tracker (`UI/QuestTracker.cs`)

- One line at the top-left under the hearts: `offset = (24, 76)` (1080p px). Plate about 44 px high; a 22 px gold triskele icon turning 25 deg/s with a pulsing glow, then the text in BodySemi 23 px, colour (1, 0.96, 0.86). Dimmed to 35% while a menu is open. Hidden on the title, during game over and when `HUD.Hidden`.
- Polls every `pollInterval = 0.5` s (after the save has loaded). `QuestTracker.Current` exposes the text.
- When the step advances: the old text stays 1.6 s with a green tick circle (0.45, 0.85, 0.5), green text (0.75, 0.95, 0.78) and a strike-through drawn over 0.4 s, with `Sfx.Restore` (volume 0.35, pitch 1.3); then the new text slides in from 30 px left over 0.35 s. A count-only change does not slide.

Objective priority (first match wins):

| Condition | Text | Step id |
|---|---|---|
| `MaestroBoss.FightActive` | "Silence the Maestro" | 2000 |
| Diving in the Drowned Choir, reward not taken | "Ring the drowned bells (x/n)" or "Claim the treasure in the sanctum" | -100 + rung, or -90 |
| `ChapterOne.InProgress` | `ChapterOne.Objective` | 1000 + index |
| Chapter One exists, fortress not completed | "Sneak to the top of the Hush Fortress" (stage active, not on boat) else "Sail north-west to the Hush Fortress" | 1500 |
| Fortress completed, Maestro not defeated | "Silence the Maestro in the Silent Organ" (organ approached) else "Sail east-south-east, into the storm" | 1600 |
| Any `SongStone` not restored | "Answer the Singing Stone" | 0 |
| Any `SongPlant` not grown | "Grow the Song Plant" | 1 |
| Husks not all freed (excluding those under the "Wilds" root) | "Free the husks (x/n)" | 2 |
| Wisps not all freed | "Free the wisps (x/n)" | 3 |
| Any `GreyWarden` not freed | "Face the Grey Warden" | 4 |
| Far island not reached | "Sail to the far island" | 5 |
| Silent Organ not approached | "Sail east-south-east, towards the storm on the horizon" | 6 |
| Maestro not defeated | "Silence the Maestro" | 7 |
| Otherwise | (empty) | 8 |

"Reached far island" (persisted in `GodsRhythm.Quest.ReachedFarIsland`): inside the far island's bounds expanded by (16, 200, 16); or within 60 m of it; or, with no second island, more than 280 m from the world origin.

### 9.10 Game-over screen (`UI/GameOverScreen.cs`)

Triggered when `pc.Health.IsDead` (not on the title). `GameOverScreen.Active` stays true for the whole sequence; input is locked throughout.

1. Slow motion: `Time.timeScale = slowMotionScale (0.25)` for `slowMotionSeconds = 0.35` real seconds; camera shake 0.12; `Sfx.Restore` at volume 0.35, pitch 0.55.
2. Fade to black (0.02, 0.02, 0.05) over `fadeOutSeconds = 1.0` s (smoothstep); text fades in during the last 60%.
3. Time scale back to 1. Black is held at least `holdSeconds = 2.2` s and until the player is revived (PlayerController revives itself; fallback after `fallbackReviveSeconds = 3.5` s: `Health.Revive(MaxQuarters)` and `pc.Respawn()`).
4. Fade back in over `fadeInSeconds = 1.1` s; `Sfx.SongLearned` at 0.45; 12 note particles at the player; text fades out in the first 40%.

Contents: `title = "Your song fades..."` in Title font 66 px, pale silver-gold (top (0.96, 0.93, 0.86), bottom (0.78, 0.72, 0.62)), tracking 4 px, at y = 40% of screen height, drifting up 18 px as it appears; a divider min(560 px, 50% width); a random hint in Italic 26 px x TextScale, colour (0.80, 0.86, 0.97), at y = 55%, 60% of screen width. Hints:

- "Hint: strike on the beat - your sword hits harder and wisps' orbs fly back faster."
- "Hint: when a husk's eyes flare, swing as PARRY! appears to stagger it."
- "Hint: cut the grass when you're hurt - hearts hide in it."
- "Hint: the Grey Warden's shockwave rolls along the ground. Jump it!"
- "Hint: hold right mouse / LT to lock on, then jump sideways to dodge."
- "Hint: a husk that blocks you is reading your swings. Mix them up."

No menu or buttons; respawn is automatic.

### 9.11 Hurt feedback (`UI/HurtFeedback.cs`)

- Full-screen edge vignette (clear in the middle, opaque from about 55% out, slightly squared), tinted `tint = (0.85, 0.05, 0.05)`. Drawn behind the HUD; hidden on the title and while a menu is open.
- Hit flash: when quarters drop, flash = clamp(0.6 + 0.15 x quarters lost), peak opacity `flashStrength = 0.75`, fading over `flashFade = 0.55` s; camera shake = clamp(0.12 + 0.04 x lost, 0.12, 0.35).
- Low health: at `lowHealthQuarters` (= `Health.QuartersPerHeart`, one heart) or less and above zero, a "lub-dub" pulse with `heartbeatPeriod = 1.1` s (beats at 0.06 s and 0.30 s, the second at 70%), strength `lowHealthStrength = 0.45`, blending in/out at 1.5 per second.
- Uses unscaled time.

### 9.12 Map screen (`UI/MapScreen.cs`)

- Open/close: M or gamepad View/Select (via HUD); Esc, Start or pad Back also close. Cannot open during dialogue, game over or death. While open `Time.timeScale = 0` and the cursor is unlocked. Sounds: `Sfx.UiSelect` on open, `Sfx.UiMove` on close. No pan, zoom or cursor.
- Layout: screen dim (0, 0, 0.03, 0.55); a square sheet of side `min(height - 190, width - 140)`, centred and 20 px lower; opens over 0.22 s (cubic ease-out, from 94% size and 30 px lower). Gold knotwork frame 22 px outside the sheet on a dark mat, parchment mat 8 px outside.
- Title ribbon on the top edge: "The Sung Isles" if a far island exists, else "The Home Island" (Title font 38 px, `ParchInk`).
- Map image: painted once shortly after scene start (and repainted when a discovered place lies off the sheet): a top-down orthographic render (`resolution = 768`, camera at y = 160) blended onto `parchment = (0.93, 0.85, 0.66)`, with land/sea from a 160 x 160 grid of ground raycasts, coastline in `ink = (0.30, 0.20, 0.12)`, sea wash in `seaInk = (0.45, 0.62, 0.70)`, 3 m contour lines, an 8 x 8 faint grid and burnt edges. Covers the home island, far island, boat and discovered places with `margin = 22` m, clamped to 60..3000 m square. North is up. While painting the sheet shows "Charting the island...".
- Compass rose: top-right of the sheet, radius 42 px, labelled "N".
- Points of interest: 18 px coloured dot with an ink ring and the name beside it; a cream centre dot marks "done" (stone restored, plant grown, warden freed, sunken treasure opened). Only discovered ones show. Discovery: within `discoverRadius = 26` m (x3 for "far-island", "moralith", "snow-island"; x1.5 for "wild-*"), checked every 0.5 s, with HUD message "Map: {Name}" for 1.8 s. Map fragments reveal ids via `MapScreen.Reveal(ids, silent, namesOut)` (a trailing `*` matches a prefix).

| Id | Name | Colour |
|---|---|---|
| `village` | Village (fixed at (-1, 0, -29)) | (0.85, 0.45, 0.25) |
| `stone-<name>-<i>` | Singing Stone | (0.45, 0.55, 0.95) |
| `plant-<name>-<i>` | Song Plant | (0.35, 0.75, 0.35) |
| `song-tree` | Song Tree | (0.95, 0.55, 0.75) |
| `dock` | Dock | (0.65, 0.45, 0.25) |
| `warden` | Grey Warden | (0.62, 0.35, 0.85) |
| `far-island` | The Far Island | (0.30, 0.65, 0.55) |
| `sunken-<TreasureId>` | Sunken Treasure | (0.95, 0.78, 0.3) |
| `sea-stack-cove` | Hidden Cove | (0.55, 0.75, 0.85) |
| `moralith` | The Moralith (once met or revealed) | (0.35, 0.85, 0.95) |
| `rimewing` | The Rimewing (once met or revealed) | (0.75, 0.88, 1) |
| `neve` | Neve's Ice Hole (once met or revealed) | (0.6, 0.92, 1) |
| `drowned-choir` | The Drowned Choir (Moralith met or revealed) | (0.45, 0.95, 0.85) |
| `silent-organ` | The Silent Organ (approached or revealed) | (0.62, 0.55, 0.85) |
| `snow-island` | "The <object name>" (pinned to the sheet edge if off-sheet) | (0.85, 0.93, 1) |
| `wild-<name>` | children of "Wilds/Map Marks", by name | cycles 5 colours (`WildMarkColours`) |

- Boat marker: a 12 x 30 px brown capsule rotated to the boat's yaw, labelled "Boat".
- Player marker: a red arrow (1, 0.35, 0.3) with dark rim, 40 px, rotated to Asa's facing, pulsing +-12% at 6 rad/s over a soft cream disc; clamped inside the sheet.
- Footer (Italic 22 px): `"M / Esc  close"` or `"{PadView} / {MenuBackKey}  close"`, then `"        Undiscovered places appear as you explore"`.

### 9.13 Photo mode (`UI/PhotoMode.cs`)

- Enter: P, clicking both sticks together, or the pause menu item. Not available on the title, during game over, dialogue, map, pause (unless from the pause menu), intro, demo ending, a cinematic camera, or when the player is dead.
- On entry: gameplay camera disabled, `Time.timeScale = 0`, rumble stopped, HUD hidden, cursor locked, a global URP Volume (priority 1000) is created; all removed on exit, FOV restored.
- Limits: `maxDistance = 25` m from (player + 1.2 m up); stays 0.3 m above sea and ground; pitch +-85 deg; roll +-45 deg (60 deg/s); FOV `minFov = 15` to `maxFov = 100`; exposure +-3 stops; `moveSpeed = 5` m/s, `fastMultiplier = 3`.

| Function | Keyboard / mouse | Gamepad |
|---|---|---|
| Move | WASD or arrows | Left stick |
| Up / down | E / Q | Right trigger / left trigger |
| Fast | Shift | Hold left-stick click at full tilt |
| Look | Mouse (uses look sensitivity and invert Y) | Right stick (70% of stick look speed) |
| Roll | Z / C | Left / right bumper |
| FOV | Mouse wheel (3 deg per notch), `-` / `=` (30 deg/s) | D-pad up / down (30 deg/s) |
| Exposure | `[` / `]` (1.2 stops/s) | D-pad left / right |
| Depth of field toggle | F | North button |
| Next filter | G | West button |
| Frame toggle | V | Select/View |
| Hide panel | H | not determined (no pad binding) |
| Reset roll/FOV/exposure | R | not determined (no pad binding) |
| Take photo | Enter, Space, F12 | South button |
| Leave | P or Esc | East button, Start, or both sticks |

- Depth of field: Bokeh, focused on Asa (distance to player + 1 m up, min 0.5), aperture 2.8, focal length `clamp(24 / tan(fov/2), 20, 200)`.
- Filters (`enum Filter`), as offsets to the scene's colour grade:

| Filter | Saturation | Contrast | Temperature | Colour filter | Exposure |
|---|---|---|---|---|---|
| None | - | - | - | - | - |
| Storybook warm | +12 | +4 | +22 | (1, 0.95, 0.86) | +0.05 |
| Moonlit | -45 | +10 | -35 | (0.72, 0.82, 1) | -0.5 |
| Sepia | set to -100 | +8 | +10 | (1, 0.86, 0.66) | - |
| High contrast | +25 | +45 | - | - | - |

- Frame: a brown vignette (0.12, 0.08, 0.06) plus a gold knotwork border (24 px, inset 8 px) with a note-coloured jewel at each corner.
- Panel: top-right, 430 px x TextScale wide, 28 px from the edges; title "Photo mode", six value lines (Field of view, Roll, Exposure, Depth of field, Filter, Frame), then the control help for the device in use.
- Screenshot: hides the panel for one frame, `ScreenCapture.CaptureScreenshot` to `persistentDataPath/Photos/GodsRhythm_yyyyMMdd_HHmmss_fff.png`; white flash (0.8 alpha, fades in about 0.33 s); toast "Photo saved\n<path>" (or "Couldn't save the photo") for 4.5 s at the bottom centre.

### 9.14 Save indicator (`UI/SaveIndicator.cs`)

- Bottom-left: a 46 px icon whose centre is 30 px + half its size from the left and bottom edges, on a plate, with the word "Saving" (Heading 18 px x TextScale, colour (1, 0.97, 0.88)).
- Icon: a double helix of 4 pairs of dots in the four note colours, rotating at 4 rad/s; front dots larger (5 to 10 px) and brighter; faint rungs.
- Shown for `showSeconds = 1.2` s: fades in over 0.15 s, out over the last 0.3 s. Hidden in photo mode.
- Trigger: polls the `GodsRhythm.Save.v1` PlayerPrefs string every `pollInterval = 0.25` s and flashes when it changes (non-empty, not on the title; the first read is ignored). `SaveIndicator.Flash()` can also be called directly (no callers found).

### 9.15 Billboard (`UI/Billboard.cs`)

World-space helper: each `LateUpdate` it rotates its transform to face away from `Camera.main` around the vertical axis only (`LookRotation(position - camera position)` with y zeroed). No other behaviour.

---

## 10. Audio

### GameAudio (`Runtime/Game/Audio/GameAudio.cs`)

**Architecture**

- Singleton `MonoBehaviour`. Sample rate constant `44100`. Resource folder `"GRAudio"`.
- **SFX pool:** 20 `AudioSource`s (`"SFX 0"`..), round-robin (`_next`), linear rolloff, min 4, max 60, no doppler. A new sound steals the next slot (`src.clip = clip; src.Play()`), not `PlayOneShot`.
- **Voice source:** one 2D source for Asa's grunts.
- **Pad source:** looping synthesised ambient pad.
- **Thunder voices:** 6 dedicated sources (`ThunderVoices = 6`), each with an `AudioLowPassFilter`; linear rolloff min 40, max 600, spread 140, priority 32.
- **Ambience:** five `CrossfadeLoop`s (two sources each).
- No `AudioMixer` asset: buses are plain multipliers.

**Volume buses**

| Value | Default | Scope |
|---|---|---|
| `static MusicVolume` | `0.8` | Player setting, read by `MusicDirector` |
| `static SfxVolume` | `1` | Player setting: effects, voice, notes, ambience |
| `masterVolume` | `0.8` | Everything |
| `sfxVolume` | `0.75` | Sound effects |
| `voiceVolume` | `0.8` | Asa's voice and dialogue |
| `noteVolume` | `0.8` | Helix notes |
| `ambientVolume` | `0.6` | Ambience |

Final SFX volume = `sfxVolume * (per-sound factor * caller volume) * masterVolume * SfxVolume`. Spatial blend is forced to 0 when the position is exactly `Vector3.zero`.

**Public API**

| Method | Behaviour |
|---|---|
| `static void Play(Sfx s, Vector3 position, float volume = 1f, float pitch = 1f)` | Routed by the table below |
| `static void PlayNote(Base b, float volume = 1f)` | Helix note, 2D, `noteVolume * volume`, pitch ratio per key |
| `static void Voice(VoiceLine line, float chance = 1f)` | Asa's grunt (see below) |
| `static void PlayThunder(Vector3 position, float distance, float volume = 1f)` | Near pool if `distance < NearThunderDistance` (`400f`) |
| `static AudioClip GetClip(string key)` | Processed bank clip or null (callers fall back to `Resources.Load("GRAudio/<key>_1")`) |
| `void SetAmbientLevel(float song01)` | 0 silenced .. 1 restored; called by `SongZone` with `1 - silence` |
| `static AudioClip MakeBell(float freq, float seconds, string name)` | Synth bell, also used by `DrownedBell` |
| `enum Sfx`, `enum VoiceLine { Jump, Attack, Finisher, Hurt, Climb, Roll }` | |

**Clip-name lookup and variants**

- `LoadBank()` runs `Resources.LoadAll<AudioClip>("GRAudio")`. Key = clip name; if the text after the last `_` parses as an integer it is stripped (`sfx_hit_2` -> `sfx_hit`). All takes of a key go in one list.
- `Pick(key)`: one take returns it; otherwise `i = Random.Range(0, count - 1); if (i >= last) i++` so the same take never plays twice running.
- `Bank(key, fallback, ...)`: picked clip, or the synthesised fallback for that `Sfx` if the key has no takes.
- Load-time processing: `amb_*` -> `Balance(raw, 0.12f)` (RMS target 0.12, peak cap 0.95, gain cap 12); `sfx_thunder*` -> `Trim(raw, 0, 0.02, 0.05, 0.6)`; all others -> `Trim(raw, MaxLength(key))` (start gate 8% of peak, tail gate 25% of that, keep 8 ms pre-attack and 50 ms tail, optional length cap, 40 ms fade, peak normalised to 0.85 with gain cap 10). `amb_rain` and `amb_waterfall` -> `Seamless(clip, 1.5f)` (equal-power crossfade of the last 1.5 s into the start).
- `MaxLength` seconds: `sfx_step_grass`, `sfx_step_wood` 0.45; `sfx_jump`, `sfx_land` 0.7; `sfx_swing` 0.8; `sfx_hit`, `sfx_roll` 1.0; `sfx_bonk`, `sfx_climb` 1.3; `sfx_parry`, `husk_hurt` 1.6; `sfx_blip` 0.16; `ui_move` 0.2; `ui_select` 0.6; `sfx_ladder` 0.6; `sfx_shield`, `sfx_grass_cut` 0.8; `sfx_fish`, `sfx_bush`, `sfx_spin` 1.0; `sfx_pot`, `sfx_pickup_heart` 1.3; `sfx_crate`, `sfx_wisp_orb` 1.6; `sfx_pickup_shard`, `sfx_charge` 2.2; `sfx_chest`, `sfx_dolphin` 2.6; `warden_roar` 3.5; anything else whole take.

**Sfx routing (`PlaySfx`)** - `jitter = Random(0.95, 1.05)`; "vol" is multiplied by the caller's volume; "spatial" is the 3D blend.

| `Sfx` | Bank key | vol | pitch | spatial | Extra |
|---|---|---|---|---|---|
| `Jump` | `sfx_jump` | 0.6 | pitch x jitter | 0.2 | `Voice(Jump, 0.35)` |
| `Land` | `sfx_land` | 0.75 | x jitter | 0.2 | |
| `Roll` | `sfx_roll` | 0.7 | x jitter | 0.2 | `Voice(Roll, 0.5)` |
| `Bonk` | `sfx_bonk` | 0.8 | pitch | 0.2 | |
| `Climb` | `sfx_climb` | 0.7 | x jitter | 0.2 | `Voice(Climb, 0.7)` |
| `Hurt` | `sfx_hit` | 0.45 | fixed 0.8 | 0.2 | `Voice(Hurt)` |
| `Swing` | `sfx_swing` | 0.75 | x jitter | 0.2 | |
| `Hit` | `sfx_hit` | 0.9 | x jitter | 0.4 | |
| `Parry` | `sfx_parry` | 0.85 | pitch | 0.3 | |
| `Splash` | `sfx_splash` | 0.8 | x jitter | 0.6 | |
| `SailUp` | `sfx_sail` | 0.8 | pitch | 0.4 | |
| `SongLearned` | `sfx_learned` | 0.85 | fixed 1 | 0 | |
| `Restore` | `sfx_restore` | 0.8 | pitch | 0 if pos is zero, else 0.5 | |
| `Beat` | none (synth only) | `sfxVolume * volume` | pitch | 0 | |
| `Footstep` | `sfx_step_grass` | 0.35 | x Random(0.92, 1.08) | 0.25 | |
| `FootstepWood` | `sfx_step_wood` | 0.45 | x Random(0.92, 1.08) | 0.25 | |
| `HuskAlert` | `husk_alert` | 0.8 | x jitter | 0.85 | |
| `HuskWindup` | `husk_windup` | 0.75 | x jitter | 0.85 | |
| `HuskHurt` | `husk_hurt` | 0.75 | x jitter | 0.85 | |
| `HuskFreed` | `husk_freed` | 0.9 | pitch | 0.7 | |
| `PotBreak` | `sfx_pot` | 0.8 | x jitter | 0.6 | |
| `CrateBreak` | `sfx_crate` | 0.85 | x jitter | 0.6 | |
| `ChestOpen` | `sfx_chest` | 0.8 | pitch | 0.4 | |
| `LadderCreak` | `sfx_ladder` | 0.4 | x Random(0.92, 1.08) | 0.25 | |
| `ShieldBlock` | `sfx_shield` | 0.85 | x jitter | 0.5 | |
| `Thunder` | thunder near pool | volume | pitch | 0.25 | `PlayThunderTake(true, ..., 250f)` |
| `ThunderFar` | thunder far pool | volume | pitch | 0.25 | `PlayThunderTake(false, ..., 1200f)` |
| `DolphinSplash` | `sfx_dolphin` | 0.75 | x jitter | 0.7 | |
| `FishSplash` | `sfx_fish` | 0.6 | x Random(0.9, 1.15) | 0.7 | |
| `GrassCut` | `sfx_grass_cut` | 0.6 | x Random(0.9, 1.1) | 0.4 | |
| `BushRustle` | `sfx_bush` | 0.55 | x Random(0.9, 1.1) | 0.5 | |
| `DialogueBlip` | `sfx_blip` | 0.5 | pitch | 0 | |
| `PickupHeart` | `sfx_pickup_heart` | 0.7 | pitch | 0 | |
| `PickupShard` | `sfx_pickup_shard` | 0.75 | pitch | 0 | |
| `WispOrb` | `sfx_wisp_orb` | 0.7 | x jitter | 0.75 | |
| `WardenRoar` | `warden_roar` | 1 | x jitter | 0.6 | |
| `SpinAttack` | `sfx_spin` | 0.8 | x jitter | 0.2 | |
| `ChargeUp` | `sfx_charge` | 0.6 | pitch | 0.2 | |
| `UiMove` | `ui_move` | 0.45 | x Random(0.97, 1.03) | 0 (always 2D) | |
| `UiSelect` | `ui_select` | 0.6 | pitch | 0 (always 2D) | |

**Asa's voice (`Voice`):** skipped with probability `1 - chance`; skipped if a grunt started less than 0.35 s ago unless the new line is `Hurt`. Keys: `vo_jump`, `vo_attack`, `vo_finisher`, `vo_hurt`, `vo_climb`, `vo_roll`. Pitch `Random(0.97, 1.04)`. Volume `voiceVolume * masterVolume * SfxVolume * (Finisher ? 1 : 0.85)`. No synth fallback (silent if missing). `Attack` and `Finisher` are called from `SwordController`.

**Thunder:** far pool = all `sfx_thunder_far` takes. Near pool = `sfx_thunder_near` takes plus the `Clamp(farCount / 2, 1, 3)` loudest (RMS) far takes. Shuffle bag per pool; never the last take. Main voice: pitch x `Random(0.85, 1.08)`, volume x `Random(0.85, 1.1)`, cutoff 22000 for near, else `Lerp(9000, 1800, InverseLerp(400, 1800, distance)) * Random(0.8, 1.2)`. With probability 0.55 (near) or 0.75 (far) a second far take is layered: volume x `Random(0.4, 0.65)`, pitch x `Random(0.82, 0.95)` (min 0.5), cutoff `Random(450, 1100)`, delay `Random(0.3, 1.2)` s. Spatial blend 0.25. Callers: `Weather`, `SilentOrgan` (`PlayThunder`), `Moralith`, `MaestroBoss`.

**Helix notes (`BuildNotes`)**

- Pitches from `Bases.Frequency()` (`Runtime/Core/Music/Helix.cs`): `G` = 392.00 Hz (G4), `A` = 440.00 (A4), `C` = 523.25 (C5), `T` = 659.25 (E5).
- Preferred source: one produced `sfx_note` take. Each take's pitch is measured by normalised autocorrelation (4096-sample windows at 0.35, 0.6, 0.9, 1.3 s; lags `fs / 1400` .. `fs / 90`; needs correlation >= 0.6; first peak >= 90% of the best; median of the windows). The take with the smallest summed `|ln(target / measured)|` over the four keys is used; each key plays it with `pitch = target / measured` if the ratio is within 0.3..3.5.
- Fallback per key: `MakeBell(target, 1.6f, "note_" + b)` at pitch 1.

**Procedural synthesis (all mono, 44100 Hz)**

| Generator | Formula |
|---|---|
| `MakeBell(freq, seconds)` | Partials at ratios `{1, 2, 3.01, 4.2, 5.43}`, amplitudes `{1, 0.45, 0.22, 0.12, 0.06}`, decay rates `{2.6, 4, 6, 9, 12}` (`exp(-decay * t)`), sine each; 4 ms linear attack; x 0.35 |
| `MakeChord(freqs, seconds)` | Each note starts `k * 0.09` s later; `exp(-1.6 t) * (sin(2 pi f t) + 0.3 sin(4 pi f t)) * 0.16` |
| `MakeSweep(f0, f1, seconds, gain)` | Sine with linear frequency sweep, linear fade-out `(1 - u)`, x gain |
| `MakeThump(freq, seconds, gain)` | Sine at `freq * (1 + 2 exp(-40 t))`, envelope `exp(-18 t)`, x gain |
| `MakeNoise(seconds, gain, brightness)` | White noise (seed = `name.GetHashCode()`), one-pole low-pass coefficient `Lerp(0.02, 0.6, brightness)`, envelope `sin(pi * u^0.6)` |
| `MakeAmbientPad(8 s)` | Sines at `{196, 293.66, 392, 440}` Hz (rounded to whole cycles over the loop), each with LFO `0.5 + 0.5 sin(2 pi (k + 1) / seconds * t)`, x 0.05 |

Synth fallback per `Sfx` (`BuildSynthFallbacks`):

| Sfx | Fallback |
|---|---|
| Jump | Sweep 320 -> 620, 0.12 s, 0.35 |
| Land | Thump 110, 0.12 s, 0.6 |
| Roll | Noise 0.25 s, 0.25, bright 0.4 |
| Bonk | Thump 80, 0.2 s, 0.9 |
| Climb | Noise 0.18 s, 0.2, 0.25 |
| Hurt | Sweep 500 -> 180, 0.22 s, 0.5 |
| Swing | Noise 0.14 s, 0.35, 0.9 |
| Hit | Thump 160, 0.1 s, 0.9 |
| Parry | Bell 1318.5, 0.6 s |
| Splash | Noise 0.6 s, 0.6, 0.2 |
| SailUp | Noise 0.4 s, 0.4, 0.1 |
| SongLearned | Chord {392, 523.25, 659.25, 784}, 2.4 s |
| Restore | Chord {261.63, 392, 523.25, 659.25, 1046.5}, 3.5 s |
| Beat | Thump 220, 0.05 s, 0.25 (always synthesised) |
| PotBreak | Noise 0.22 s, 0.5, 0.85 |
| CrateBreak | Thump 140, 0.18 s, 0.8 |
| ChestOpen | Sweep 160 -> 120, 0.5 s, 0.3 |
| LadderCreak | Sweep 240 -> 200, 0.12 s, 0.15 |
| ShieldBlock | Thump 180, 0.12 s, 0.8 |
| Thunder | Noise 1.6 s, 0.6, 0.06 |
| ThunderFar | Noise 2.4 s, 0.4, 0.03 |
| DolphinSplash | same clip as Splash |
| FishSplash | Noise 0.25 s, 0.3, 0.35 |
| GrassCut | Noise 0.16 s, 0.3, 0.8 |
| BushRustle | Noise 0.3 s, 0.25, 0.5 |
| DialogueBlip | same clip as Beat |
| PickupHeart | Chord {523.25, 784}, 0.8 s |
| PickupShard | Chord {784, 1046.5, 1318.5}, 1.2 s |
| WispOrb | Noise 0.5 s, 0.3, 0.15 |
| WardenRoar | Sweep 90 -> 55, 1.2 s, 0.6 |
| SpinAttack | Noise 0.4 s, 0.4, 0.8 |
| ChargeUp | Sweep 400 -> 1200, 1.2 s, 0.2 |
| UiMove | Thump 420, 0.04 s, 0.25 |
| UiSelect | Bell 880, 0.35 s |

Footstep, FootstepWood and the four Husk sounds have **no** synth fallback (silent if the files are missing).

**Ambience loops (`Update`)** - `amb = ambientVolume * masterVolume * SfxVolume`; `silence = 1 - _song01`; `shore = SmoothStep(0, 1, InverseLerp(15, 52, flat distance of the player from the world origin))` (1 on the boat; 0.5 with no player); `height01 = InverseLerp(2, 10, player.y)`; `windStrength = WindSystem.strength` (0.7 if none).

| Loop | Key | Crossfade (s) | Target volume |
|---|---|---|---|
| `_ocean` | `amb_ocean` | 2.5 | `amb * Lerp(0.22, 0.75, shore)` |
| `_wind` | `amb_wind` | 2.5 | `amb * (0.18 + 0.3 * height01 + (onBoat ? 0.25 : 0)) * Lerp(0.6, 1.2, windStrength) * Lerp(1, 0.6, silence)` |
| `_silence` | `amb_silence` | 3 | `amb * 0.7 * SmoothStep(0, 1, silence)` |
| `_boatWater` | `amb_boat` | 1.5 | on boat: `amb * Clamp01(boatSpeed / 12) * 0.9` (speed smoothed, capped 30); else 0 |
| `_rain` | `amb_rain` | 2 | `amb * 0.85 * Clamp01(Weather.RainAmount)` |
| pad | synth | - | lerps (rate 1.5) to `amb * 0.12 * _song01 * padDuck`; `padDuck = 0.35` when a `MusicDirector` exists and `MusicVolume > 0.01`, else 1 |

`CrossfadeLoop`: two non-looping 2D sources on one clip. Fade length `Min(fade, clip.length * 0.3)`. Starts at a random time in the first half. When the remaining time <= fade, the other source starts from 0 and the two are mixed with equal-power gains (`sqrt(1 - t)`, `sqrt(t)`). Volume eases to target with `1 - Exp(-1.2 * dt)`.

Gulls: next call after `Random(7, 18) * Lerp(1, 2.5, silence)` s (first after `Random(4, 9)`); one-shot `amb_gulls` at `player + (cos a * 22, 14, sin a * 22)`, volume `ambientVolume * masterVolume * Lerp(0.35, 0.65, shore) * Lerp(1, 0.3, silence)`, pitch `Random(0.94, 1.06)`, spatial 0.75.

**GRAudio clip families** (`Runtime/Game/Audio/Resources/GRAudio/`; take counts from the directory listing; "users" are source files that call the matching `Sfx`)

| Family | Keys (takes) | Trigger |
|---|---|---|
| `amb_` | `amb_ocean` (1), `amb_wind` (2), `amb_silence` (1), `amb_boat` (1), `amb_rain` (1), `amb_waterfall` (1), `amb_gulls` (2) | `GameAudio.Update` beds; `amb_gulls` random one-shots; `amb_waterfall` via `GetClip` in `Waterfall`; `amb_wind` also via `GetClip` in `SnowRegion` and `SilentOrgan` |
| `sfx_` movement | `sfx_jump` (1), `sfx_land` (2), `sfx_roll` (1), `sfx_bonk` (1), `sfx_climb` (1), `sfx_step_grass` (4), `sfx_step_wood` (2), `sfx_ladder` (2) | `PlayerController`, `PlayerVisual`, `AbilityMoves`, `TreeClimbing`, `DarachHorse`, others |
| `sfx_` combat | `sfx_swing` (3), `sfx_hit` (3), `sfx_parry` (1), `sfx_shield` (2), `sfx_spin` (1), `sfx_charge` (1), `sfx_wisp_orb` (1) | `SwordController`; enemies (`SilentHusk`, `GreyWarden`, `MuteWisp`, `MaestroBoss`, `MaestroAttacks`); `sfx_hit` also for `Sfx.Hurt` at pitch 0.8 |
| `sfx_` world | `sfx_splash` (1), `sfx_sail` (1), `sfx_pot` (2), `sfx_crate` (2), `sfx_chest` (1), `sfx_dolphin` (1), `sfx_fish` (2), `sfx_grass_cut` (2), `sfx_bush` (2), `sfx_thunder_near` (1), `sfx_thunder_far` (7) | `BoatController`, `BoatWake`, `SurfSpray`, `UnderwaterZone`, `Breakable`, `TreasureChest`, `SeaLife`, `CuttableGrass`, `Weather`, `Moralith`, `SilentOrgan` |
| `sfx_` rewards / story | `sfx_learned` (2), `sfx_restore` (2), `sfx_pickup_heart` (1), `sfx_pickup_shard` (1), `sfx_blip` (2), `sfx_note` (2) | `GameSession.LearnSong`, restore events, `Pickup`, `HiddenBubble`, `DialogueBox` (blip); `sfx_note` is the Helix note source |
| `ui_` | `ui_move` (2), `ui_select` (1) | `SettingsMenu`, `MapScreen` |
| `vo_` | `vo_jump` (2), `vo_attack` (4), `vo_finisher` (2), `vo_hurt` (2), `vo_climb` (2), `vo_roll` (2) | `GameAudio.Voice` (Asa only) |
| `husk_` | `husk_alert` (1), `husk_windup` (1), `husk_hurt` (1), `husk_freed` (1) | `SilentHusk` and other enemies; `husk_freed` also `SilenceJelly`, `SilenceCage`, `HushSentry` |
| `warden_` | `warden_roar` (2) | `GreyWarden`, `MaestroBoss`, `Moralith`, `Rimewing`, `UnderwaterZone` (door) |

The README (`Resources/GRAudio/README.md`) states the files were produced with a text-to-sound service and that Asa's voice uses one library voice; any `.mp3` named `<key>.mp3` or `<key>_<n>.mp3` dropped in the folder is picked up without code changes.

### MusicDirector (`Runtime/Game/Audio/MusicDirector.cs`)

**States:** `enum State { None, Title, Explore, Combat, Boss, Sailing, Victory }`. `Victory` is a one-shot sting, never the committed state. There is no dedicated "silence" state: silence lowers Explore intensity and gain.

**Fields and defaults**

| Field | Default |
|---|---|
| `clipGain` | `0.8f` |
| `placeholderGain` | `0.32f` |
| `followRestoration` | `true` |
| `pauseDuck` | `0.55f` |
| `combatRadius` / `combatHold` | `15f` m / `4f` s |
| `bossRadius` / `bossHold` | `45f` m / `2f` s |
| `fadeOutBeats` | `2f` |
| `fadeInBeats` | `0.25f` |
| `lookahead` | `0.15f` s |
| `logTracks` | `true` |

**Files (`Resources/GRMusic`)** - loaded with `Resources.LoadAll<AudioClip>("GRMusic")`. Name is lower-cased; a tempo tag matching regex `[_\-\s]*(\d{2,3}(?:\.\d+)?)\s*bpm` is removed and stored; spaces and `-` become `_`; a suffix `_base`, `_rhythm` or `_melody` marks a stem. Valid track keys: `title`, `explore`, `explore_night`, `combat`, `boss`, `sailing`; plus `victory` (sting). Other names log a warning.

| State | Track lookup (`TrackFor`) | Present in the repo |
|---|---|---|
| Title | `title`, else `explore`, else placeholder | `title.mp3` (file) |
| Explore (day) | `explore`, else placeholder | `explore.mp3` (file) |
| Explore (night) | `explore_night`, else `explore` | falls to `explore.mp3` |
| Sailing | `sailing`, else `explore` | falls to `explore.mp3` |
| Combat | `combat`, else placeholder | generated placeholder |
| Boss | `boss`, else `combat`, else placeholder | generated placeholder |
| Victory sting | `victory` clip, else `MusicSynth.Victory()` | generated |

**BPM:** base tempo = the world `BeatClock.Bpm` at `Start` (`GameSession.worldBpm = 96f`; own fallback clock `new BeatClock(96f)`). Neither `title.mp3` nor `explore.mp3` carries a `_NNbpm` tag, so both are untagged (`Bpm = 0`): the world stays at 96 BPM in every state and those tracks loop at their own clip length. A tagged clip would set `LoopSeconds = round(len / bar) * bar` with `bar = 4 * 60 / bpm` and switch the world tempo on commit. Placeholder: 4 bars (`MusicSynth.Bars = 4`) at the base tempo, `LoopSeconds = 4 * 4 * 60 / bpm` (10 s at 96).

**BeatClock sync**

- `GameSession.Update` calls `Beat.SetTime(AudioSettings.dspTime)` every frame, so the world beat runs on the audio DSP clock. `MusicDirector.Clock` returns `GameSession.Instance.Beat` (or its own clock, also set from `dspTime`).
- `NextBoundary(dsp, beats)`: `t0 = dsp + Max(0.02, lookahead)`; `beat = clock.BeatAt(t0)`; `target = Ceiling(beat / beats - 1e-6) * beats`; returns `t0 + (target - beat) * SecondsPerBeat`.
- A track change is scheduled on the next bar (`BeatsPerBar`, default 4): the new track's sources get `PlayScheduled(at)`; the old one fades out from `at`. A same-track state change lands on the next half bar. `Commit()` (when `dsp >= _pendingAt`) sets the committed state and, if the tempo differs by more than 0.01, `clock.SetBpm(bpm, _pendingAt)` (beat position kept continuous).
- Looping: each layer has sources A and B; 1 s before `NextLoopAt` the other source is scheduled at `NextLoopAt`, so tails ring over the loop.
- The first decision waits 0.2 s after `Start`.

**Fades and ducking**

| Item | Value |
|---|---|
| Fade out of old track | `fadeOutBeats` (2 beats = 1.25 s at 96 BPM), linear |
| Fade in of new track | `fadeInBeats` (0.25 beat = 0.156 s at 96 BPM), linear |
| Layer weight changes | move over about one bar (`dt / Max(0.5, SecondsPerBeat * BeatsPerBar)`) |
| Intensity | moves at 0.35 per s |
| State gain | moves at 0.4 per s |
| Victory duck | to 0.25 from `at - 0.05` to `at + clip.length * 0.85`; down at 4 per s, up at 0.6 per s |
| Pause menu | x `pauseDuck` (0.55) while `HUD.IsMenuOpen` |
| Dialogue | x `VoiceLines.MusicDuck` |
| Master | `GameAudio.MusicVolume * GameAudio.masterVolume` |

Per-layer volume = `master * (procedural ? placeholderGain : clipGain) * stateGain * fadeOut * fadeIn * layerWeight`. State gains: Title 0.85, Sailing 0.9, Combat 1, Boss 1.05, Explore `Lerp(0.55, 0.9, 1 - zone.Place.Silence)` (0.9 with no zone).

**State choice (`Desire`), in priority order**

1. `TitleScreen.Active` -> Title, intensity 0.3. `IntroCutscene.Playing` -> Title, 0.25.
2. No player -> Explore, 0.5.
3. `MaestroBoss.FightActive` -> Boss, intensity `MaestroBoss.MusicIntensity`.
4. A `GreyWarden` not `Dormant` / `Freed` within `bossRadius` (held `bossHold` s) -> Boss, 1 if not `Armoured`, else 0.8. A Warden going to `Freed` plays the victory sting.
5. Engaged enemies (scan every 0.25 s over `EnemyRegistry.All`, non-boss, `ShowBar` or a `SilentHusk` in `Circle` / `WindUp` / `Strike`, within `combatRadius` with Y difference halved; held `combatHold` s) -> Combat, `Clamp01(0.6 + 0.15 * engaged)`.
6. `player.IsOnBoat` -> Sailing, 0.8.
7. Else Explore, `Lerp(0.3, 0.8, song) * (night ? 0.65 : 1)`, `song = 1 - SongZone.At(p).Place.Silence`.

Night: `NightProvider` if set, else sun `forward.y > 0.05` or intensity < 0.12.

**Layer weights (`ComputeWeights`)**

- Full-mix file: layer 0 = 1.
- Stems: base 1; rhythm `SmoothStep(InverseLerp(0.2, 0.45, i))`; melody `SmoothStep(InverseLerp(0.5, 0.75, i))`.
- Placeholder layers (pad, pulse, sparkle, drive, boss):

| State | pad | pulse | sparkle | drive | boss |
|---|---|---|---|---|---|
| Title | 1 | 0 | 0.25 | 0 | 0 |
| Sailing | 1 | 0.75 | 0.8 | 0 | 0 |
| Combat | 0.75 | 1 | 0.25 | `Lerp(0.65, 1, i)` | 0 |
| Boss | 0.6 | 1 | 0 | 1 | `Lerp(0.6, 1, i)` |
| Explore | 1 | `SmoothStep(InverseLerp(0.25, 0.55, i)) * 0.8` | `SmoothStep(InverseLerp(0.5, 0.85, i)) * 0.7` | 0 | 0 |

**Generated placeholder (`MusicSynth`, same file)** - four bars, chords C, Am, F, G; mono 44100 Hz; instruments wrap round the buffer end for a seamless loop; each layer peak-normalised.

| Layer (clip name, peak) | Content |
|---|---|
| `music_pad` (0.6) | Per bar, chord voices at amp 0.22 plus root at 0.16. Chords: `{196.00, 261.63, 329.63}`, `{220.00, 261.63, 329.63}`, `{220.00, 261.63, 349.23}`, `{196.00, 246.94, 293.66}`; roots `{130.81, 110.00, 87.31, 98.00}`. Voice = `sin(w) + 0.18 sin(2w) + 0.8 sin(1.0023 w)`, attack 0.55 s smoothstep, release `exp(-(t - hold) / 0.5)`, tremolo `0.85 + 0.15 sin(2.1 t + 0.01 f)` |
| `music_pulse` (0.55) | Even beats: thump 120 -> 52 Hz, decay 9, 0.4 s, amp 0.9. Odd beats: high-passed noise (decay 28, 0.15 s, amp 0.35). Off-beats: noise (decay 60, 0.07 s, amp 0.12) |
| `music_sparkle` (0.5) | Bell arpeggio on eighths, pattern `{0, -1, 1, 2, -1, 3, 2, -1}` (offset `b * 3`), notes per bar `{523.25, 659.25, 783.99, 880.00}`, `{440.00, 523.25, 659.25, 783.99}`, `{440.00, 523.25, 698.46, 880.00}`, `{392.00, 493.88, 587.33, 783.99}`; amp 0.3, 1.4 s. Bell = `exp(-3t) sin(w) + 0.35 exp(-6t) sin(2w) + 0.12 exp(-10t) sin(3.01w)` |
| `music_drive` (0.55) | Eighth-note soft-saw bass (5 harmonics, root, octave up on odd eighths, gate `0.42` beat, amp 0.45); sixteenth hats (noise decay 85, amp 0.22 / 0.1); snare on `s % 8 == 4` (noise decay 16, 0.25 s, amp 0.5, plus thump 230 -> 180) |
| `music_boss` (0.6) | Drone at half the root (`sin + 0.5 sin 2w + 0.2 sin 3w`, amp 0.5, tremolo at `2 / spb` Hz) and toms on sixteenths `{0, 3, 6, 8, 11, 14}` (140 -> 80 Hz or 110 -> 65 Hz, decay 11, 0.35 s, amp 0.75) |
| `music_victory` (0.75) | 4.2 s; bell arpeggio `{523.25, 659.25, 783.99, 1046.5, 1318.51}` 0.1 s apart (amp 0.45, 2.6 s) plus pad voices `{130.81, 261.63, 329.63, 392, 523.25}` from 0.45 s, hold 1.6 s, amp 0.2, release 0.55 |

**API:** `static State Current`; `static void Victory()` (called from `MaestroBoss`, `SongJar`, `ChapterOne`, `DemoEnding`); `static Func<bool> NightProvider`. Sources: 2D, priority 8, bypass reverb zones.

### VoiceLines (`Runtime/Game/Audio/VoiceLines.cs`) and VoiceChannel (`Runtime/Game/Audio/VoiceChannel.cs`)

**Lookup (`VoiceLines.Find(speaker, text)`)**

1. `Key(speaker, text)` returns null (unvoiced) if the text is empty, contains a runtime button token (a `{` followed later by `}`), or has no letters after normalising.
2. `Normalise(text)`: strip Unity rich-text tags whose name is `b`, `i`, `size`, `color`, `material` or `quad` (optional leading `/`, name followed by `=`, space or `>`); collapse every whitespace run (newlines included) to one space; trim both ends.
3. `Slug(speaker)`: lower-case (invariant); keep `a`-`z` and `0`-`9`; every run of other characters becomes a single `_` between kept runs; no leading or trailing `_`; empty -> `"anon"`. Example: `"Captain Isolde Brine"` -> `captain_isolde_brine`.
4. `Fnv1a(normalised)`: FNV-1a 32-bit over the UTF-8 bytes. `h = 2166136261`; for each byte `h ^= byte; h *= 16777619` (unchecked, mod 2^32).
5. Key = `Slug(speaker) + "_" + hash.ToString("x8")` (8 lower-case hex digits), for example `pip_0674c623`.
6. Clip = `Resources.Load<AudioClip>("GRVoice/" + key)`; file on disk `Runtime/Game/Audio/Resources/GRVoice/<key>.mp3`. Hits and misses are cached.

**Fallback when missing:** `Find` returns null; `Speak` / `Narrate` return 0 and play nothing. The dialogue box keeps its typing blips (`Sfx.DialogueBlip`) for unvoiced lines (per the class comment). Narration uses speaker `"Narrator"` (`NarratorSpeaker`).

**Playback API**

| Member | Behaviour |
|---|---|
| `static void Play(AudioClip)` | Plays on the single channel, cutting off the current line |
| `static void Stop()` | Stops the current line |
| `static float Speak(string speaker, string text)` | Finds and plays; returns clip length or 0 |
| `static float Narrate(string text)` | `Speak("Narrator", text)` |
| `static bool IsPlaying`, `static AudioClip Current` | |
| `static float Level` | Smoothed loudness 0..1 for lip sync |
| `static float MusicDuck` | Channel's duck value (1 = none) |
| `static float Volume` | `Clamp01(voiceVolume * masterVolume * GameAudio.SfxVolume * 1.2)`; without a `GameAudio`: `0.64 * GameSettings.SfxVolume` in place of the first two factors |
| `HasButtonToken`, `Normalise`, `Slug`, `Fnv1a`, `Key`, `Find` | Public helpers |

**VoiceChannel** (created on demand as a `DontDestroyOnLoad` object named `"Voice Lines"`)

- One 2D `AudioSource`: no loop, priority 16, `bypassListenerEffects = true` (not muffled by the underwater low-pass).
- **Interruption:** `PlayLine` always stops the current line first; one line at a time. `DialogueBox` stops its own clip when the line is advanced (`VoiceLines.Current == _clip`).
- **Pause:** paused while `HUD.IsMenuOpen`, resumed after.
- **Volume** follows `VoiceLines.Volume` live while speaking.
- **Level:** RMS of 256 output samples divided by `Max(0.05, volume)`, mapped `Clamp01((rms - 0.015) * 6)`, smoothed at rate 40 rising, 18 falling (unscaled time).
- **Music duck:** `musicDuck = 0.55`. `Duck` moves toward 0.55 while speaking or paused at 3 per s, back to 1 at 0.7 per s.

**Speaker slugs with files in `GRVoice`** (file count): `bosun_tamsin` (4), `captain_isolde_brine` (9), `marigold` (24), `narrator` (12), `neve` (12), `old_teodor` (30), `oyo` (2), `pip` (31), `starlight_purr` (2), `the_maestro` (5), `the_moralith` (12), `the_rimewing` (15), `the_sea_elder` (6), `the_song_spirit` (3), `wick` (4).

### Rumble (`Runtime/Game/Audio/Rumble.cs`)

Static settings: `Enabled = true`, `Strength = 1f`, `OnlyWhenUsingGamepad = true`. Auto-creates a hidden `"Rumble"` object. No-op without the Input System package.

| Pattern | Low motor | High motor | Duration (s) |
|---|---|---|---|
| `Hit(strength = 1)` | `0.2 * strength` | `0.5 * strength` | `0.1 + 0.03 * Max(0, strength - 1)` |
| `Hurt()` | 0.75 | 0.35 | 0.28 |
| `Heavy()` | 1 | 0.45 | 0.5 |
| `Parry()` pulse 1 | 0.15 | 0.95 | 0.08 |
| `Parry()` pulse 2 (delay 0.07) | 0.5 | 0.6 | 0.16 |
| `Play(low, high, seconds, delay = 0)` | clamped 0..1 | clamped 0..1 | as given |

- Envelope per pulse: `(1 - u)^2`. Overlapping pulses: maximum per motor. Output x `Clamp01(Strength)`. Up to 16 queued pulses.
- Unscaled time. Ignored / cleared while `HUD.IsMenuOpen`, on focus loss and on pause. `StopAll()` clears at once.
- Motors below 0.01 are zeroed; updates are skipped when the change is below 0.02. With `OnlyWhenUsingGamepad`, output is zero unless `GameInput.LastUsedGamepad`.
- Other uses seen in the files read: `Rumble.Play(0.6, 0.25, 1.6)` (sanctum door), `Rumble.Play(0.3, 0.6, 0.3)` (Choir's Heart), `Rumble.Play(0.25, 0.5, 0.35)` (bell).

## 11. FX

Shared conventions: all particle systems are world-space, never auto-emit (`emission` off) and are fed with `EmitParams` one particle at a time; shadows off. Procedural textures are generated at runtime.

### BoatWake (`Runtime/Game/FX/BoatWake.cs`)

One dynamic world-space mesh rebuilt every `LateUpdate`, on the same object as `BoatController`.

| Field | Default |
|---|---|
| `sternOffset` / `bowOffset` / `halfBeam` | `-1.6f` / `1.85f` / `0.7f` |
| `spacing` | `0.75f` m between trail points |
| `life` | `4.5f` s |
| `kelvinSpread` | `0.36f` |
| `surfaceLift` | `0.1f` |
| `foamColor` | `(1, 1, 1, 0.85)` |
| `sprayMinSpeed` | `5.5f` m/s |
| `sprayRiseThreshold` | `0.9f` m/s |
| `liveSeaFoam` | `true` |
| `nearShoreFoam` | `(0.28, 0.77, 0.3, 0.2)` |
| `openSeaFoam` | `(0.72, 0.62, 0.6, 0.55)` |

- **Trail:** ring buffer of `MaxPoints = 40`. A point is laid when not airborne, not beached and speed > 0.8; a jump > 12 m resets the trail. 41 samples x 3 strips (left arm, right arm, centre), 3 vertices across each, plus a churn fan of 14 rim vertices.
- **Shape per sample:** `spread = halfBeam * 0.85 + age * speed * kelvinSpread`; arm width `0.35 + age * 0.55 + speed * 0.03`; centre width `halfBeam * 1.15 + age * 0.45`. Arm fade `(1 - t)^2 * Clamp01(age / 0.25 + 0.35)`; centre fade `Clamp01(1 - age / (life * 0.55))^2`; alpha x `Clamp01((speed - 0.8) / 6)`. Y = `ocean.HeightAt + surfaceLift`. V coordinates from distance x 0.22 (arms) or 0.3 (centre).
- **Churn disc:** alpha `Clamp01(speedFade * 0.85 + churnBoost)`; radius `halfBeam * (1.1 + 0.6 * Clamp01(speed / 12) + churnBoost * 1.5)`, stretched 1.3 fore-aft, wobbling; `churnBoost` decays at 0.8 per s.
- **Bow spray:** when speed > `sprayMinSpeed`, not airborne and water rise rate at the bow > `sprayRiseThreshold`: `power = Clamp01((rise - 0.9) / 2) * 0.6 + Clamp01((speed - 5.5) / 10) * 0.6`, clamped 0.25..1; cooldown `Lerp(0.6, 0.3, power)`. `BowBurst`: `Lerp(6, 16, power)` drops per side; velocity sideways `Random(1.6, 3.8) * (0.7 + power)`, up `Random(1.8, 4.2) * (0.6 + power)`, plus `fwd * speed * 0.55`; size `Random(0.07, 0.17) * (0.8 + power * 0.5)`; lifetime `Random(0.45, 0.9)`; white. Sound when `power > 0.55`: `Sfx.Splash` at `0.18 + power * 0.2`, pitch `Random(1.15, 1.4)`. Spray system: mesh particles (`dropMesh`), gravity 1.4, drag 0.8, max 300.
- **Open-sea foam (`UpdateSeaFoam`):** `OpenSeaAt(pos, ocean)` = min over calm points of `SmoothStep(0, 1, InverseLerp(cr * 0.5, cr * 1.6, d))`; eased over about 1.5 s; lerps `nearShoreFoam` -> `openSeaFoam` and writes `_Whitecaps`, `_WhitecapThreshold`, `_CrestFoamCoverage`, `_FoamStreaks` through a property block on the ocean renderer.
- **Public API:** `BowSlap(float power)` (called by `BoatController`; one or two bursts, second if power > 0.5), `LandingSplash()` (subscribed to `Model.Splashed`; two bursts, `churnBoost = 1`), `static float OpenSeaAt(Vector3, OceanSystem)`, `internal static Texture2D FoamTexture(int size)` (tileable Perlin foam, shared by `BowWave` and `ShoreSurf`), `internal static float TileNoise(u, v, freq, seed)`.

### BowWave (`Runtime/Game/FX/BowWave.cs`)

Two curling foam sheets off the bow plus a foam strip round the hull waterline; one dynamic mesh and a droplet system.

| Field | Default |
|---|---|
| `hullLength` / `hullBeam` | `3.3f` / `1.55f` |
| `stemZ` / `sternZ` | `1.95f` / `-1.62f` |
| `sheetLength` / `sheetHeight` / `sheetReach` | `1.7f` / `0.5f` / `0.85f` |
| `minSpeed` / `fullSpeed` | `1.2f` / `13f` m/s |
| `foamColor` | `(1, 1, 1, 0.92)` |
| `surfaceLift` | `0.05f` |
| `lineWidth` / `lineWidthAtSpeed` | `0.2f` / `0.5f` |
| `restAlpha` / `speedAlpha` | `0.35f` / `0.85f` |
| `dropletsPerSecond` | `45f` |

- Grid: `N = 12` stations, `K = 7` rows per sheet, `M = 16` waterline stations per side (ring of 32).
- `size = Clamp01(Sqrt(Clamp01((speed - minSpeed) / (fullSpeed - minSpeed))) + slap * 0.45)`. Sheet alpha `SmoothStep(Clamp01(size * 5)) * presence`.
- Sheet station: length `sheetLength * Lerp(0.45, 1, size)`; profile `Sin(PI * v^0.6)`; height `sheetHeight * size * prof * (1 + 0.08 * Sin(now * 9 + v * 7 + side))`; reach `sheetReach * size * (0.15 + 0.85 * v)`; the curl angle goes from 68 degrees to `-48 + wobble - 20 * slap` degrees across the rows. Clamped above the sea.
- Waterline strip: alpha `Lerp(restAlpha, speedAlpha, speedK) * Lerp(0.15, 1, presence)`; width `Lerp(lineWidth, lineWidthAtSpeed, speedK)`, wider at bow (+0.9) and stern (+0.4).
- Droplets: emitted when sheet alpha > 0.2 and speed > `minSpeed + 2`, at `dropletsPerSecond * size`; size `Random(0.045, 0.11)`, lifetime `Random(0.3, 0.65)`; mesh particles, gravity 1.3, drag 0.6, max 260.
- **Public API:** `Slap(float power)` (sheets surge; emits `10 + 24 * power` droplets at power 1.4; slap decays at 1.8 per s).

### CombatFX (`Runtime/Game/FX/CombatFX.cs`)

Single owner of `Time.timeScale` for combat. Auto-created (`"Combat FX"`), `[DefaultExecutionOrder(500)]`.

| API | Behaviour |
|---|---|
| `HitStop(float seconds)` | Time scale `0.02` (`FreezeScale`) for that many real seconds |
| `SlowMo(float scale, float hold, float ramp)` | Scale clamped 0.05..1; held, then smoothstep back over `ramp` (min 0.01) |
| `PunchIn(float fovDegrees, float seconds, Vector3 focus)` | FOV narrows (min 20); in over the first 12%, out from 45%; camera nudged toward focus by `Min(1, p * 0.09)` m when farther than 2.5 m |
| `Flash(Color color, float seconds)` | Full-screen quad, alpha x `u^2` |
| `FinishingBlow(Vector3 at, bool boss = false)` | Normal: `HitStop(0.1)`, `SlowMo(0.25, 0.32, 0.4)`, `PunchIn(7, 0.85)`, `Flash((1, 0.95, 0.85, 0.22), 0.3)`, shake 0.1. Boss: `HitStop(0.16)`, `SlowMo(0.15, 0.55, 0.6)`, `PunchIn(11, 1.3)`, `Flash(alpha 0.35, 0.45)`, shake 0.2 |
| `static bool Active` | Any freeze or slow-down running |

The slowest active request wins. It backs off if another system changes the time scale, and does nothing while `HUD.IsMenuOpen`.

### Footprints (`Runtime/Game/FX/Footprints.cs`)

Footprints on beach sand, one pooled quad mesh.

| Field | Default |
|---|---|
| `maxPrints` | `80` (clamped 4..4000) |
| `life` | `12f` s |
| `stride` | `0.62f` m |
| `footSpacing` | `0.11f` m |
| `printSize` | `(0.15, 0.26)` m |
| `tint` | `(0.40, 0.29, 0.17, 0.55)` |
| `sandMargin` | `0.25f` |
| `groundMask` | everything |

- Trigger: player on the ground, not on boat, not climbing; every `stride` metres travelled (a step > 3 m resets). Raycast from 0.6 m up, 1.6 m long; needs normal.y >= 0.75, an `IslandGenerator` on the collider, local height < `beachHeight + sandMargin`, and the point above the water.
- Print: alternating feet, yaw `+-6` degrees toe-out plus `Random(-5, 5)`, lifted 0.015 m; texture 32 x 64 boot sole (mirrored for the left foot).
- Fade: in over 0.12 s; full until 55% of life; smoothstep out to 100%. One print per frame is tested against `ocean.HeightAt`; a washed print jumps to 85% of its life.
- **Public API:** `Stamp(Vector3 point, Vector3 normal, Vector3 fwd, bool left)`.

### GameFX (`Runtime/Game/FX/GameFX.cs`)

Singleton with pooled particle systems. Materials: `glowMaterial` (HelixGlow, soft-dot texture 64 px), `puffMaterial` (Toon, vertex colour off), `puffMesh`, `petalMesh`.

| System | Material | Gravity | Drag | Max | Notes |
|---|---|---|---|---|---|
| `FX Sparks` | glow dot | 1.4 | 0.6 | 600 | billboard |
| `FX Motes` | glow dot | -0.04 | 2.2 | 800 | billboard |
| `FX Puffs` | toon tint `(0.88, 0.82, 0.70)` | -0.06 | 3 | 300 | mesh, grows (0.4 -> 1 -> 0) |
| `FX Petals <hex>` (one per colour) | toon tint | 0.35 | 1.4 | 160 | mesh, spin +-6 / +-4 / +-6, noise 0.6 |

Default size curve: 1 -> 0.8 at 70% -> 0.

| API | Particles |
|---|---|
| `Dust(Vector3 at, int count, float size = 0.35f, float spread = 1.2f)` | Ring of puffs; offset 0.2..0.4; speed `Random(1.4, 2.4) * spread` out, 0.3..0.8 up; size `size * 0.42 * Random(0.7, 1.2)`; lifetime 0.45..0.8 |
| `Sparks(Vector3 at, Vector3 awayFrom, Color color, int count = 16, float speed = 6f)` | Flung away from the attacker; speed x `Random(0.4, 1.1)`; size 0.06..0.16; lifetime 0.2..0.45; colour x 1.2..2.2; plus a core flash (size 0.9, 0.09 s, colour x 2.5) |
| `Ring(Vector3 at, Color color, float speed = 6f, int count = 56, float size = 0.42f)` | Even ring of motes; start radius 0.3, 0.25 up; speed x `Random(0.92, 1.08)`; size `Max(size, 0.42) * Random(0.8, 1.3)`; lifetime 1.3..1.9; colour x 1.4 |
| `Notes(Vector3 at, Color color, int count = 8)` | Rising motes; velocity `(+-0.9, 1.4..2.8, +-0.9)`; size 0.16..0.32; lifetime 1.0..1.8; colour x 1.45 |
| `ColourBurst(Vector3 at, Color[] palette, int count = 40)` | Petals cycling the palette; speed 2.5..5.5 upward-biased; size `(0.08..0.14, 0.015, 0.06..0.1)`; lifetime 1.4..2.4; plus `Notes(at + up * 0.4, colour, 6)` per palette colour |
| `static Color[] HelixPalette()` | The four `Bases.Color` values: A `(0.98, 0.36, 0.33)`, T `(0.99, 0.80, 0.25)`, C `(0.30, 0.62, 0.98)`, G `(0.36, 0.86, 0.45)` |

### SurfSpray (`Runtime/Game/FX/SurfSpray.cs`)

Singleton shared by every `ShoreSurf`.

| Field | Default |
|---|---|
| `maxDroplets` / `maxMist` | `700` / `180` |
| `maxDistance` | `220f` m |
| `sprayColor` | `(1, 1, 1, 0.9)` |
| `mistColor` | `(0.96, 0.98, 1, 0.38)` |
| `windPush` | `2.6f` |
| `crashVolume` | `0.22f` |
| `audibleDistance` | `45f` m |
| `minSoundInterval` | `0.45f` s |

- Systems: droplets (gravity 1.15, drag 0.9 x velocity, stretched billboards, velocity scale 0.06, length scale 1.2) and mist (gravity -0.02, drag 0.2, billboards, grows 0.45 -> 1.6, noise 0.3). Wind force: `wind * windPush * 0.6` on droplets, `wind * windPush` on mist.
- **`Burst(Vector3 pos, Vector3 outward, float size, float power)`:** with `sz = InverseLerp(1, 10, size)`: skipped beyond `maxDistance * Lerp(1, 2.2, sz)`; `lod = Lerp(1, 0.35, InverseLerp(40, reach, dist))`. Droplets: count `Lerp(10, 34, power) * Lerp(1, 1.8, sz) * lod`; up speed `Random(2.5, 6.5) * (0.55 + power * 0.7) * Lerp(1, 1.9, sz)`; outward `Random(0.4, 2.4) * (0.6 + power)`; sideways +-1.6; size `Random(0.12, 0.32) * Lerp(1, 2.4, sz) / Max(lod, 0.5)`; lifetime `Random(0.7, 1.4) * Lerp(1, 1.5, sz)`; spread width `Clamp(size * 0.6, 0.4, 8)`. Mist: count `Max(1, Lerp(2, 6, power) * Lerp(1, 1.6, sz) * lod)`; size `Random(1.4, 2.8) * Sqrt(size)`; lifetime 1.8..3.2; alpha x `Lerp(0.6, 1, power)`.
- Sound: within `audibleDistance` and at most every `minSoundInterval * Random(0.8, 1.4)`: `Sfx.Splash`, volume `crashVolume * (1 - dist / audibleDistance) * Lerp(0.6, 1, power) * Lerp(1, 1.5, sz)` (if > 0.015), pitch `Random(0.62, 0.82) / Lerp(1, 1.25, sz)`.
- **`static Color LightTint()`:** dims unlit foam with the sun: lerp between `(0.28, 0.33, 0.45) * Lerp(0.8, 1.6, ambLum)` and a sun-tinted white by `Clamp01(sun.intensity * Clamp01(-sun.forward.y * 3))`.

### WindStreaks (`Runtime/Game/FX/WindStreaks.cs`)

Thin white ribbons drifting downwind near the camera; a fixed pool of `LineRenderer`s (36 points each), analytic paths.

| Field | Default |
|---|---|
| `streakMaterial` | HelixGlow copy with a soft ribbon texture (4 x 32) |
| `minAlive` / `maxAlive` | `8` / `14` |
| `minDistance` / `maxDistance` | `6f` / `25f` m |
| `minHeight` / `maxHeight` | `1f` / `8f` m above ground or sea |
| `minWidth` / `maxWidth` | `0.06f` / `0.12f` |
| `loopChance` | `0.4f` |
| `speedRange` | `(3.5, 9)` m/s at wind strength 0 and 1 |

- Target count: 0 when wind strength < 0.05, else `Lerp(minAlive, maxAlive, strength)`; one spawn every `Random(0.12, 0.45)` s. No `WindSystem`: direction `(0.7071, 0, 0.7071)`, strength 0.6.
- Spawn: heading +-12 degrees round the wind; speed x `Random(0.8, 1.2)`; life 2.6..5 s; trail 0.6..1.1 s; sideways wave amp 0.15..0.5 at 0.8..1.8 rad/s; bob 0.08..0.3 at 0.6..1.4. Midpoint placed +-75 degrees round the camera's forward. Height above the highest raycast ground under start, mid and end.
- Loop: duration 0.6..0.9 s, radius `Max(Random(0.35, 0.8), speed * dur / (3 PI) * 1.5)`, smoothstepped full turn, axis mostly up.
- Fade in 0.6 s, fade out over `trail + 0.4`; width x `Lerp(0.5, 1, fade)`; colour `_Color` alpha x fade via property block. Killed beyond `maxDistance + 20` m.
- No public methods beyond the fields.


---

## 12. Shaders

All in `unity-package/Shaders/`. Unity 6 / URP 17, hand-written HLSL. All material properties sit in `CBUFFER_START(UnityPerMaterial)`. Globals are deliberately not material properties.

**Global shader properties**

| Global | Type | Set by | Meaning |
|---|---|---|---|
| `_GR_Silence` | float 0..1 | `SongZone`, `IntroCutscene`, `ChapterOne` | 0 normal, 1 fully silenced |
| `_GR_Wind` | float4 | `WindSystem` | `(dirX * strength, dirZ * strength, strength, time)`; unset -> vector `(0.42, 0.42)`, strength 0.6, time `_Time.y` |
| `_GR_CloudShadow` | float 0..1 | `WindSystem` | Darkness of drifting cloud shadows; unset -> 0.5 |
| `_GR_WaveTime`, `_GR_Wave0`..`_GR_Wave3`, `_GR_WaveSteepness`, `_GR_WavePhase` | float / float4 | `OceanSystem` | See section 7b |
| `_GR_SwimmerPos` | float4 | `PlayerVisual` | xyz = swimmer, w = radius (0 = off); suppresses shore foam and surf round him |
| `_GR_PlayerPos` | float4 | `GrassField` | xyz = Asa's feet, w = push radius (0 = off) |
| `_GR_Blades`, `_GR_BladeOffset`, `_GR_DensityScale` | buffer / per-draw floats | `GrassField` | Grass instance data |

### GodsRhythmCommon.hlsl (include)

Shared helpers.

- **Silence:** `GR_ApplySilence(c)`: `drained = lerp(luma, c, 0.14) * (0.90, 0.95, 1.06)`; contrast `(drained - 0.5) * 1.08 + 0.5`; x `(1 - 0.12)`; `lerp(c, drained, saturate(_GR_Silence))`. Constants `GR_SILENCE_DARKEN 0.12`, `GR_SILENCE_KEEP_COLOUR 0.14`, `GR_SILENCE_TINT (0.90, 0.95, 1.06)`. Luma weights `(0.2126, 0.7152, 0.0722)`.
- **Grading:** `GR_ApplySaturation(c, saturation)` (0 grey, 1 unchanged, 2 double).
- **Toon band:** `GR_Band(x, threshold, softness) = smoothstep(threshold - s, threshold + s, x)`.
- **Noise (texture-free):** `GR_Hash12`, `GR_Hash22` (hash without sine), `GR_ValueNoise`, `GR_FBM` (4 octaves, lacunarity 2.03), `GR_Voronoi(p, time)` (animated, returns F1 and F2 - F1).
- **Wind:** `GR_ApplyWind(positionWS, sway, amount, speed)`: phase `t * speed + dot(xz, (0.21, 0.17))`; gust `0.55 + 0.45 sin(t * 0.6 - dot(xz, dir) * 0.05)`; sway `0.35 + 0.45 sin(phase) + 0.2 sin(phase * 2.7 + 1.3)`; cross-wind `sin(phase * 1.7) * 0.25`; tip pulled down by 0.2.
- **Cloud shadows:** `GR_CloudShadowAt`: FBM of `(xz - windVector * time * 2.2) * 0.011 + 3.7`, `1 - smoothstep(0.56, 0.64, n) * strength`.
- **Caustics:** `GR_Caustics`: two Voronoi layers (scale 0.7 and x 1.37), fade in 0.02..0.5 m below y = 0, out 2..7 m.
- **Fog:** `GR_FogColor` = `unity_FogColor + sun.color * pow(saturate(dot(view, sunDir)), 6) * 0.45`; `GR_MixFog`.
- **Soft shading:** `GR_HemiAmbient`, `GR_WrapDiffuse`, `GR_SoftShadow`, `GR_TerminatorTint`, `GR_GGXSpecular`, `GR_FresnelSchlick`, `GR_CavityOcclusion` (curvature fades 25..60 m).
- **Painted variation:** `GR_PaintVariation(positionWS, scale)` in about -1..1.
- **Rock:** `GR_RockCrackLines`, `GR_RockTone` (strata, vertical cracks, cavities, wet tide line between y 0.3 and 2.2), `GR_MossMask` (no moss below y 0.8..2.0).

### GodsRhythmWaves.hlsl (include)

- Declares the wave globals. `GR_SampleWaves(positionWS)` returns `GRWaveSample { displacement, normal, height01, jacobian, amplitudeSum }` from the four Gerstner waves evaluated at the **undisplaced** world position; same formula as the CPU model (`GR_GRAVITY 9.81`, wavelength clamped >= 0.001, zero direction -> `(1, 0)`). Normal = `normalize(cross(dPdz, dPdx))`; `jacobian = dPdx.x * dPdz.z - dPdx.z * dPdz.x`; `height01 = saturate(disp.y / ampSum * 0.5 + 0.5)`. `GR_GerstnerDisplacement` returns displacement only.
- Steepness Q is used directly (not divided by `k * A * numWaves`); keep the sum of `Q * k * A` at or below about 0.9.
- Shading-only (not mirrored on the CPU): `GR_SampleDetailWaves` (4 octaves, frequency x 2.07, amplitude x 0.62, octaves rotated +-0.3 rad steps, ridge transform by `chop`, faded by pixel footprint, slope x 0.25); `GR_SunGlitter` (per-cell facets that re-roll, pinpoint mask); `GR_ShoreSurf(s, p, time, period, crestWidth, trail, breakAt)` returns crest, wash, face, age for two breaker sets half a period apart (`runEnd = 0.58`).

### GodsRhythmOcean.shader (`GodsRhythm/Ocean`)

Queue `Transparent` but opaque output (`Blend Off`, `ZWrite On`, `Cull Back`), so the depth texture it samples does not contain the water. Passes: `ForwardOcean` (`UniversalForward`), `DepthOnly`, `DepthNormals`; no shadow caster. Needs the camera depth texture (copied after opaques) and, for refraction, the opaque texture. Keywords: `_MAIN_LIGHT_SHADOWS` / `_CASCADE` / `_SCREEN`, `_SHADOWS_SOFT` (+ `_LOW` / `_MEDIUM` / `_HIGH`), fog, instancing; `_SURFACE_TYPE_TRANSPARENT` defined.

Techniques: Gerstner displacement in the vertex shader (world space); per-pixel analytic normal from the undisplaced XZ; wind-aligned detail chop (animated with `_Time.y`, not `_GR_WaveTime`); depth-difference colour and a true vertical `floorDepth` reconstructed from scene depth; toon light band (`GR_Band`) between `_ShadowTint` and the light colour; cloud shadow at 45% strength; subsurface term; Fresnel sky reflection (analytic horizon-to-zenith plus optional reflection probe); refraction of the opaque texture; sun streak plus glitter; Voronoi shore foam (lip + washing bands), crest flecks, wind whitecaps and streaks, breaking surf with lace; foam fades 90..250 m, caps 140..400 m, surf 120..340 m; fog then `GR_ApplySilence`.

| Property | Default |
|---|---|
| `_ShallowColor` | `(0.30, 0.88, 0.85, 1)` |
| `_DeepColor` | `(0.04, 0.32, 0.60, 1)` |
| `_DepthFade` | `5` m |
| `_Refraction` / `_Clarity` / `_RefractionDistortion` | `0` / `2.2` / `0.03` |
| `_ShadowTint` | `(0.55, 0.62, 0.85, 1)` |
| `_BandThreshold` / `_BandSoftness` / `_AmbientStrength` | `0.35` / `0.05` / `0.25` |
| `_HorizonColor` / `_FresnelPower` / `_HorizonStrength` | `(0.78, 0.92, 1.0, 1)` / `4` / `0.65` |
| `_SpecColor` (HDR) / `_SpecSize` / `_SpecSoftness` | `(1.4, 1.35, 1.2, 1)` / `0.012` / `0.003` |
| `_FoamColor` | `(1, 1, 1, 1)` (alpha = opacity) |
| `_ShoreFoamWidth` | `1.5` m |
| `_CrestFoamThreshold` / `_CrestFoamSoftness` / `_CrestFoamCoverage` | `0.72` / `0.08` / `0.75` |
| `_FoamScale` / `_FoamSpeed` / `_FoamDistortion` | `0.6` / `0.8` / `1.2` |
| `_DetailStrength` / `_DetailScale` / `_DetailSpeed` / `_DetailChop` / `_DetailWindStretch` / `_DiffuseDetail` | `0.7` / `0.45` / `1` / `0.55` / `2` / `0.3` |
| `_SkyZenithColor` / `_EnvReflection` | `(0.24, 0.50, 0.92, 1)` / `0.5` |
| `_SSSColor` / `_SSSStrength` | `(0.08, 0.72, 0.62, 1)` / `0.6` |
| `_GlitterStrength` / `_GlitterScale` / `_GlitterSpread` / `_GlitterSpeed` | `2.5` / `5` / `0.35` / `5` |
| `_SunStreak` / `_SunStreakPower` | `0.6` / `300` |
| `_Whitecaps` / `_WhitecapThreshold` / `_WhitecapSoftness` / `_FoamStreaks` | `0.6` / `0.66` / `0.12` / `0.4` |
| `_LagoonColor` / `_LagoonDepth` / `_LagoonStrength` | `(0.36, 0.95, 0.86, 1)` / `3.5` / `0.55` |
| `_Surf` / `_SurfDepth` / `_SurfPeriod` | `1` / `2.2` m / `7` s |
| `_SurfBreakDepth` / `_SurfCrestWidth` / `_SurfTrail` | `0.72` / `0.07` / `0.4` |
| `_SurfLaceScale` / `_SurfLace` | `1.6` / `0.8` |
| `_SurfFaceColor` / `_SurfFaceStrength` | `(0.45, 1.0, 0.88, 1)` / `0.45` |

`_Whitecaps`, `_WhitecapThreshold`, `_CrestFoamCoverage` and `_FoamStreaks` are overridden at runtime by `BoatWake` (section 11).

### GodsRhythmSky.shader (`GodsRhythm/SkyGradient`)

Skybox material. Queue `Background`, `Cull Off`, `ZWrite Off`, one pass. No keywords.

Techniques: three-colour gradient (`1 - pow(1 - |y|, _HorizonSharpness)`); HDR sun disc plus soft halo (`pow(h, 6) * 0.8 + pow(h, 2) * 0.25`), following `_MainLightPosition` unless the custom direction is on; sunset glow by azimuth; night layer (stars from a 3D cell hash that rotates by `_StarRotation`, twinkle, faint milky band, moon with maria, limb darkening and halo); 2D cumulus field on a virtual plane (domain-warped FBM plus inverted Worley billows) with three density taps toward the sun for self-shadowing, underside darkening, silver lining and horizon haze; seamless horizon cloud bank; storm tint and lightning flash; then `GR_ApplySilence`. `_SunsetStrength`, `_NightAmount`, `_StarRotation`, `_MoonDirection`, `_StormAmount`, `_LightningFlash` are driven at runtime by `DayNightCycle` and `Weather` (per the shader comments).

| Property | Default |
|---|---|
| `_TopColor` / `_HorizonColor` / `_BottomColor` | `(0.22, 0.52, 0.95, 1)` / `(0.86, 0.94, 1.0, 1)` / `(0.50, 0.72, 0.90, 1)` |
| `_HorizonSharpness` | `5` |
| `_SunColor` (HDR) | `(1.6, 1.45, 1.1, 1)` |
| `_SunSize` / `_SunSoftness` | `0.0025` / `0.0003` (size is `1 - cos(angle)`) |
| `_SunHaloSize` / `_SunHaloStrength` | `0.06` / `0.35` |
| `_UseCustomSunDirection` / `_SunDirection` | `0` / `(0.3, 0.45, 0.6, 0)` |
| `_CloudColor` / `_CloudShadeColor` | `(1, 1, 1, 1)` / `(0.78, 0.84, 0.96, 1)` |
| `_CloudCoverage` / `_CloudSoftness` | `0.42` / `0.015` |
| `_CloudScale` / `_CloudSpeed` / `_CloudStretch` | `1.6` / `0.012` / `2.5` |
| `_CloudPuff` / `_CloudLining` | `0.9` / `0.6` |
| `_CloudBillow` / `_CloudEdgeWisp` | `0.8` / `0.035` |
| `_CloudSelfShadow` / `_CloudLightStep` | `1.6` / `0.05` |
| `_CloudUnderside` / `_CloudHaze` / `_CloudEvolve` | `0.3` / `0.45` / `0.4` |
| `_BankHeight` / `_BankStrength` | `0.09` / `0.85` |
| `_SunsetColor` (HDR) / `_SunsetStrength` | `(1.5, 0.55, 0.3, 1)` / `0` |
| `_NightAmount` | `0` |
| `_StarColor` (HDR) / `_StarDensity` / `_StarCoverage` / `_StarRotation` | `(1.8, 1.8, 2.0, 1)` / `110` / `0.2` / `0` |
| `_MoonDirection` / `_MoonColor` (HDR) / `_MoonSize` / `_MoonHaloStrength` | `(-0.3, 0.6, 0.5, 0)` / `(1.6, 1.65, 1.8, 1)` / `0.0011` / `0.3` |
| `_StormAmount` / `_StormTint` / `_LightningFlash` | `0` / `(0.62, 0.66, 0.72, 1)` / `0` |

### GodsRhythmToon.shader (`GodsRhythm/Toon`)

Main surface shader. Queue `Geometry`, opaque. Passes: `ForwardToon` (`UniversalForward`), `Outline` (`SRPDefaultUnlit`, `Cull Front`), `ShadowCaster`, `DepthOnly`, `DepthNormals`. Wind sway (`GR_ApplyWind`, weight = vertex colour alpha) is applied in every pass. Keywords: `_MAIN_LIGHT_SHADOWS` / `_CASCADE` / `_SCREEN`, `_ADDITIONAL_LIGHTS_VERTEX` / `_ADDITIONAL_LIGHTS`, `_FORWARD_PLUS` / `_CLUSTER_LIGHT_LOOP`, `_ADDITIONAL_LIGHT_SHADOWS`, `_SHADOWS_SOFT` variants, `_SCREEN_SPACE_OCCLUSION`, fog, instancing, `_CASTING_PUNCTUAL_LIGHT_SHADOW`, `_GBUFFER_NORMALS_OCT`. No lightmaps (shadow mask fixed at 1).

Techniques:

- **Style 0 (banded toon):** `lightAmount = NdotL * shadowAtten * distanceAtten * directAO`; `litBand = GR_Band(lightAmount, _BandThreshold, _BandSoftness)`; colour = `lerp(BaseMap * _ShadeColor, BaseMap * _BaseColor * lightColor, litBand)` (the shade band is not multiplied by the light colour); optional mid band; stepped Blinn-Phong highlight (`GR_Band(NdotH, 1 - _SpecSize, _SpecSoftness)`, lit band only); stepped Fresnel rim on the lit side (`GR_Band(pow(fresnel, _RimPower), 0.5, 0.05)`); sky rim on the shade side; SH ambient x `_AmbientStrength`. Additional lights: banded, with distance attenuation quantised to 4 rings.
- **Style 1 (soft):** wrapped diffuse, warm terminator tint, softened shadow edge, GGX highlight (F0 = `0.04 * _Specular`), translucency, hemispheric ambient with SSAO and procedural cavity AO, Fresnel sky reflection, soft rim. `_ShadingStyle` blends the two results (README: world set to 1, characters to 0.5 by the scene builder).
- **Surface layers before lighting:** vertex-colour tint, painted variation, brush strokes on flat ground (fade by 70 m), rock strata / cracks / cavities, moss.
- **After lighting:** emission, caustics below y = 0, fog (`GR_MixFog`), `_Saturation`, then `GR_ApplySilence`.
- **Outline:** inverted hull extruded in clip space along the normal; width in pixels authored at 1080p (`_OutlineWidth * screenHeight / 1080`), constant on screen; `_OutlineEnabled < 0.5` collapses the hull. The outline also gets fog, saturation and silence.

| Property | Default |
|---|---|
| `_BaseMap` / `_BaseColor` | white / `(1, 1, 1, 1)` |
| `_ShadeColor` | `(0.55, 0.58, 0.82, 1)` |
| `_BandThreshold` / `_BandSoftness` | `0.5` / `0.03` |
| `_AmbientStrength` | `0.4` |
| `_UseVertexColor` | `0` |
| `_PaintStrength` / `_PaintScale` | `0` / `0.15` |
| `_WindAmount` / `_WindSpeed` | `0` / `1.8` |
| `_Caustics` | `0` |
| `_UseSecondBand` / `_SecondBandThreshold` / `_SecondBandColor` | `0` / `0.2` / `(0.8, 0.78, 0.9, 1)` |
| `_SpecColor` / `_SpecSize` / `_SpecSoftness` | `(1, 1, 1, 1)` / `0.03` / `0.01` |
| `_RimColor` / `_RimPower` / `_RimStrength` | `(1, 0.97, 0.9, 1)` / `4` / `0.35` |
| `_SkyRim` / `_Strokes` | `0` / `0` |
| `_Strata` / `_StrataHeight` / `_StrataWarp` | `0` / `1.6` / `0.8` |
| `_StrataColorA` / `_StrataColorB` | `(1, 0.96, 0.88, 1)` / `(0.62, 0.6, 0.64, 1)` |
| `_CrackStrength` / `_CrackScale` / `_CavityStrength` | `0.6` / `0.3` / `0.5` |
| `_MossColor` / `_MossAmount` / `_MossThreshold` | `(0.34, 0.52, 0.2, 1)` / `0` / `0.6` |
| `_EmissionMap` / `_EmissionColor` (HDR) | white / `(0, 0, 0, 1)` |
| `_ShadingStyle` | `0` |
| `_Wrap` | `0.5` |
| `_TerminatorColor` / `_TerminatorStrength` | `(1, 0.55, 0.38, 1)` / `0.25` |
| `_ShadowSoftness` | `0.6` |
| `_SoftAmbient` / `_GroundBounceColor` | `1` / `(1, 0.86, 0.68, 1)` |
| `_AOStrength` / `_CavityAO` | `1` / `0.35` |
| `_Smoothness` / `_Specular` | `0.25` / `1` |
| `_FresnelSky` | `0.35` |
| `_Translucency` / `_TranslucencyColor` | `0` / `(1, 0.9, 0.45, 1)` |
| `_SoftRim` | `0.15` |
| `_Saturation` | `1` (driven at runtime by `DrownedBell`, `SilenceJelly`) |
| `_OutlineEnabled` / `_OutlineColor` / `_OutlineWidth` | `1` / `(0.12, 0.09, 0.11, 1)` / `1.5` px |

### GodsRhythmGrass.shader (`GodsRhythm/Grass`)

Instanced grass blades drawn by `GrassField` (`Graphics.RenderMeshPrimitives`). Each blade is one instance of a strip mesh (x -0.5..0.5, y 0..1); per-blade data from `StructuredBuffer<GRBlade> _GR_Blades` indexed by `_GR_BladeOffset + SV_InstanceID`. `GRBlade` (32 bytes): `float3 position; float height; float facing; float rank; uint color; float lean;`. Passes: `ForwardGrass` (`Cull Off`), `ShadowCaster`, `DepthOnly`, `DepthNormals`. Not listed in the shader README table (the README table predates it; it is described in the README's Toon section).

Techniques:

- **Distance LOD:** density `lerp(1, _FarDensity, 1 - (1 - x)^2)` with `x = saturate((dist - _FullDensityDistance) / (_FadeEndDistance - _FullDensityDistance))`, x `_GR_DensityScale`; a blade whose `rank` exceeds it shrinks into the ground; everything fades over the last 8 m; far blades widen up to `_FarWidening`.
- **Wind:** slow island gust (same as the trees), rolling gust waves (`(0.5 + 0.5 sin(along * _GustScale - t * _GustSpeed))^3`), flutter; bend = `dir * (_WindBend * strength * gust)` plus flutter plus the blade's resting lean; bend length capped at 1.4; quadratic curve (root fixed).
- **Player interaction:** blades within `_GR_PlayerPos.w` bend away by `smoothstep falloff * _PushStrength`, masked to within 1..2 m vertically.
- **Colour:** root = island ground colour (RGBA8 in the blade), per-blade jitter, painted variation; tip = `lerp(root * _TipBrightness, _TipColor, _TipBlend)` plus gust sheen; root darkening as fake AO.
- **Lighting:** normal blended toward up by `_NormalUp`; style 0 banded, style 1 wrapped diffuse with GGX sheen scaled up the blade, hemispheric ambient and SSAO; back-lit tip glow; cloud shadow and ambient per vertex; fog, `_Saturation`, `GR_ApplySilence`.

| Property | Default |
|---|---|
| `_TipColor` / `_TipBlend` / `_TipBrightness` | `(0.86, 0.93, 0.50, 1)` / `0.28` / `1.22` |
| `_RootDarken` / `_ColorJitter` | `0.3` / `0.07` |
| `_PaintStrength` / `_PaintScale` | `0.14` / `0.05` |
| `_Saturation` | `1` |
| `_ShadeColor` | `(0.70, 0.70, 0.82, 1)` |
| `_BandThreshold` / `_BandSoftness` / `_AmbientStrength` | `0.42` / `0.16` / `0.22` |
| `_Translucency` / `_NormalUp` | `0.35` / `0.72` |
| `_ShadingStyle` / `_Wrap` / `_ShadowSoftness` | `0` / `0.5` / `0.6` |
| `_SoftAmbient` / `_GroundBounceColor` / `_AOStrength` | `1` / `(1, 0.86, 0.68, 1)` / `1` |
| `_Smoothness` / `_Specular` | `0.35` / `0.8` |
| `_BladeWidth` | `0.055` m |
| `_WindBend` / `_WindSpeed` | `0.38` / `2.6` |
| `_GustScale` / `_GustSpeed` / `_GustStrength` / `_GustSheen` | `0.13` / `0.95` / `0.75` / `0.3` |
| `_PushStrength` | `1.15` |
| `_FullDensityDistance` / `_FadeEndDistance` / `_FarDensity` / `_FarWidening` | `12` / `55` / `0.1` / `1.9` |

### GodsRhythmHelixGlow.shader (`GodsRhythm/HelixGlow`)

Additive glow (`Blend One One`, `ZWrite Off`, queue `Transparent`, `Cull [_Cull]`), one pass (`SRPDefaultUnlit`). Used for the Helix, note particles, bubbles, caustics, god rays, wind streaks. Ignores `_GR_Silence`.

`color = (tex.rgb * _Color.rgb * vertexColor.rgb * pulse + _FresnelColor.rgb * vertexColor.rgb * fresnel) * (_Intensity * alpha)`; `pulse = 1 + _PulseAmount * sin(_Time.y * _PulseSpeed + worldY * _PulseSpread)`; `fresnel = pow(1 - |N.V|, _FresnelPower) * _FresnelStrength` (skipped when the normal length is below 0.01); fog fades toward black.

| Property | Default |
|---|---|
| `_BaseMap` | white |
| `_Color` (HDR) | `(0.35, 0.85, 1.0, 1)` |
| `_Intensity` | `2` |
| `_PulseSpeed` / `_PulseAmount` / `_PulseSpread` | `4` / `0.3` / `1.5` |
| `_FresnelColor` (HDR) / `_FresnelPower` / `_FresnelStrength` | `(0.8, 0.95, 1.0, 1)` / `2.5` / `1` |
| `_Cull` | `2` (Back) |

### GodsRhythmWorldText.shader (`GodsRhythm/WorldText`)

World-space sign text (TextMesh font atlas) that is depth-tested against terrain and fades with distance. Queue `Transparent+10`, alpha blended, `Cull Off`, `ZWrite Off`, `ZTest LEqual`. Drop shadow = a second atlas sample offset by `_MainTex_TexelSize.xy * _ShadowOffset * (1, -1)`. Fade = `1 - saturate((dist - _FadeStart) / (_FadeEnd - _FadeStart))`. Ignores `_GR_Silence` and fog.

| Property | Default |
|---|---|
| `_MainTex` | white (font texture) |
| `_Color` | `(1, 1, 1, 1)` |
| `_ShadowColor` | `(0.1, 0.08, 0.14, 0.75)` |
| `_ShadowOffset` | `1.5` texels |
| `_FadeStart` / `_FadeEnd` | `18` / `34` m |

### README.md (`Shaders/README.md`)

Documents the above and lists known risks: the shaders were written without compiling in Unity; Forward+ keyword naming (`_FORWARD_PLUS` versus `_CLUSTER_LIGHT_LOOP`); screen-space shadow coordinates; the ocean needs "Transparent Receive Shadows" and the depth copy after opaques; no light layers, cookies, lightmaps, DOTS instancing, APV, deferred GBuffer pass or motion vectors. The README's own table omits `GodsRhythm/Grass` and some newer properties (lagoon, surf, night, storm); the shader source above is authoritative.

---

## 13. Unity class → what it does → suggested Unreal equivalent

Suggestions are starting points only.

| Unity class (file) | What it does | Suggested Unreal equivalent |
|---|---|---|
| `LocomotionTuning`, `PlayerMotor`, `InputBuffer` (`Core/Locomotion`) | Engine-independent movement state machine and tuning | Custom `UCharacterMovementComponent` subclass (custom movement modes for roll, hop, hang, ladder) with a `UDataAsset` for tuning; keep the fixed 60 Hz sub-step |
| `PlayerController` (`Game/Player`) | Capsule, probes, ledge/ladder/hang, crouch, damage, respawn, boat/ride hooks | `ACharacter` + the movement component above; line/sphere traces for probes; `Crouch()`; `APlayerController` for input routing |
| `Abilities`, `AbilityMoves` | Learned moves (double jump, glide, air dash, wall kick, long jump, swim dash) and lessons | Gameplay Ability System abilities with gameplay tags, or movement-component functions gated by a saved flag set |
| `TreeClimbing` | Trunk climbing and perch | Custom movement mode + spline/cylinder trace on climbable actors |
| `PlayerVisual` | Procedural character animation, squash/stretch, face | Skeletal mesh + Animation Blueprint, montages, Control Rig, morph targets |
| `ThirdPersonCamera` | Orbit camera, lock-on framing, collision, shake, FOV kick, cinematic shots | `USpringArmComponent` + `UCameraComponent` (or `APlayerCameraManager` subclass); camera shakes; `SetViewTargetWithBlend` or Sequencer for cinematics (0.6 s blend) |
| `GameInput`, `InputFrame` | Per-frame device-independent input, pad style detection, prompt names | Enhanced Input (`UInputAction`, two `UInputMappingContext`s: default and Helix-held), `UCommonInputSubsystem` for device and glyph switching |
| `Base`, `Codon`, `Song`, `SongBook`, `StarterSongs` (`Core/Music`) | Notes, songs, phrase recognition | Plain C++ structs / `UDataAsset` song table; a `UGameInstanceSubsystem` song book |
| `BeatClock`, `BeatJudge` | Beat position from audio time, timing grades | Quartz (`UQuartzSubsystem` clock at 96 BPM, 4/4) for beat events; grade against the Quartz/audio clock time |
| `GameSession` | Singleton holding the song book, the world beat and the `SongPlayed` event | `UGameInstanceSubsystem` or `AGameStateBase` with a multicast delegate |
| `HelixController`, `HelixVisual`, `HelixMesh` | Instrument input, note playback, song effects, unfolding keyboard model | Actor component on the character; skeletal or Niagara/material-driven prop; MetaSounds for tones |
| `SongOfPlace` (`Core/World`) | Per-place restoration value driving desaturation | Material Parameter Collection scalar (silence) + post-process material; volume actors per place |
| `Health`, `CombatTuning`, `ComboChain`, `ParryWindow` (`Core/Combat`) | Quarter-heart health, combo timing, parry windows | Plain C++ classes or GAS attribute set + abilities; anim notifies for hit windows |
| `SwordController` | Attack input, hit detection, charge spin, plunge, parry, stow | Combat component; anim montages with notify states; overlap sphere traces; `IHittable` → a `UINTERFACE` |
| `LockOnTarget` | Lock-on candidates and scoring | Actor component + targeting subsystem |
| `HitReaction` | Enemy knockback, hop, wobble, colour bleed | Launch character / root motion source, additive hit animation, dynamic material parameter `Saturation` |
| `CombatFX` | Hit-stop, slow motion, screen flash, finishing blow | `SetGlobalTimeDilation` / custom time dilation, camera fades, Niagara |
| `SilentHusk`, `MuteWisp`, `GreyWarden`, `MaestroBoss`, `HushSentry` | Enemy and boss AI state machines | `ACharacter` / `APawn` + `AAIController` with State Tree or Behavior Tree; AI Perception for sentries |
| `MaestroAttacks` (`MaestroNote`, `MaestroColumn`, `MaestroShockwave`, `MaestroGreyZone`, `MaestroRibbon`), `SilenceOrb` | Boss and wisp projectiles and hazards timed to the beat | Projectile actors spawned from Quartz beat callbacks; Niagara visuals |
| `HuskCamp` | Group of husks with a clear reward | Encounter manager actor |
| `EnemyRegistry`, `AttackTokens` | Enemy list, parry lookup, single melee attack token | `UWorldSubsystem` |
| `BlockTidy` | Material property block batching helper | Not needed (custom primitive data / dynamic material instances) |
| `Searchlight`, `HidingSpot`, `SongJar`, `FortressStage` | Stealth stage logic, checkpoints, catch and reset | Actors + a stage manager; spotlight components with cone traces; checkpoints in the game mode |
| `SailTuning`, `SailModel` (`Core/Sailing`) | Wind-driven boat speed, steering, hop | C++ model inside a boat `APawn` movement component |
| `BoatController`, `BoatDressing` | Boarding, input, buoyancy springs, bow slap, sail and rigging visuals | `APawn` possessed on boarding (or attach the character); buoyancy sampled from the shared wave function; skeletal/static mesh rig |
| `GerstnerWaves` (`Core/Ocean`), `OceanSystem`, `ShoreSurf` | CPU wave function matching the shader; ocean mesh and shader globals; shoreline surf | Shared C++ wave function + Material Parameter Collection feeding a custom ocean material (or the Water plugin with matching Gerstner parameters); keep one time source for both |
| `UnderwaterZone`, `DrownedBell`, `HiddenBubble`, `SilenceJelly` | Diving area, underwater movement, objects and hazards | Physics volume (water) + custom swimming mode; post-process volume; actors |
| `SaveSystem` | Single-slot JSON save in PlayerPrefs, autosave | `USaveGame` + `UGameplayStatics::SaveGameToSlot` (async), driven by a `UGameInstanceSubsystem` |
| `GameSettings` | Settings storage, apply, low-power GPU defaults | `UGameUserSettings` subclass + scalability groups; `r.ScreenPercentage`, AA method, custom accessibility values |
| `Benchmark` | Command-line benchmark run | Command-line switch parsed in the game instance; CSV profiler or `FPlatformTime` logging |
| `Pickup`, `PickupSettings` | Hearts, shards and other pickups with magnet and bob | Actor with sphere overlap + Niagara; data asset for settings |
| `HUD`, `QuestTracker`, `SaveIndicator`, `HurtFeedback`, `ContextPrompt` | In-game HUD, pause menu, prompts | UMG widgets (CommonUI for input-aware prompts and menu navigation) |
| `TitleScreen`, `SettingsMenu`, `GameOverScreen`, `MapScreen`, `PhotoMode` | Front-end and full-screen menus, photo mode | UMG / CommonUI activatable widgets; photo mode via a free camera pawn and `HighResShot` |
| `DialogueBox` | Linear dialogue with typewriter and voice | UMG widget + a dialogue subsystem; `DataTable` of lines |
| `CelticStyle` | Fonts, palette, procedurally drawn frames and button coins | Slate/UMG style assets, font assets (Cinzel, Cormorant Garamond, Uncial Antiqua), 9-slice textures |
| `Billboard` | Faces the camera around the vertical axis | Widget component in screen space or a billboard material |
| `GameAudio` | Sound effect playback, synthesised tones, ambience | Sound Cues / MetaSounds, `UAudioComponent` pools, Sound Classes and Submixes for volume buses |
| `MusicDirector` | Music states, layers and crossfades, beat source | MetaSounds music graph or Quartz-quantised stems; audio modulation for ducking |
| `VoiceLines`, `VoiceChannel` | Voice clip lookup by speaker and text hash; single voice channel | `DataTable` keyed by the same speaker slug + hash, Dialogue Voice/Wave assets, one voice `UAudioComponent` with a submix duck |
| `Rumble` | Gamepad vibration patterns | Force Feedback Effect assets |
| `GameFX`, `BoatWake`, `BowWave`, `SurfSpray`, `WindStreaks`, `Footprints` | Particle and mesh effects | Niagara systems; decals or runtime virtual texture for footprints; ribbon emitters for wake |
| `GodsRhythmToon`, `GodsRhythmGrass`, `GodsRhythmOcean`, `GodsRhythmSky`, `GodsRhythmHelixGlow`, `GodsRhythmWorldText` shaders | Toon surface, grass, ocean, sky, additive glow, world-space text | Materials and material functions; post-process or custom shading model for toon bands; Material Parameter Collection for the globals (`_GR_Silence`, wind, waves) |
| `WindSystem` (World, referenced here) | Wind direction and strength, shader globals | Wind subsystem + Material Parameter Collection (and Wind Directional Source if needed) |

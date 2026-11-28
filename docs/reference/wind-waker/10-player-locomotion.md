# 10 - Player locomotion (TWW reference numbers)

Source: zeldaret `tww` decompilation. Paths below are relative to `src/d/actor/` unless noted
(`main` = `d_a_player_main.cpp`, `swim`/`hang`/`ladder`/`climb`/`crawl` = `d_a_player_<x>.inc`).
Tuning values come from `d_a_player_HIO_data.inc`; struct layouts from `include/d/actor/d_a_player_HIO.h`.
Code reads them as `m_HIO->mMove.m.field_0x18` etc.

Status tags: **CONFIRMED** = meaning follows directly from how the code uses it.
**INFERRED** = best reading of the code, not fully certain. **UNKNOWN** = not found / no locomotion use.
"(anim)" fields are animation playback parameters (rate / start frame / end frame / blend "morf" frames)
passed to `setSingleMoveAnime(anm, rate, start, end, morf)` (main:12716) or `setMoveAnime(...)`.

---

## 0. Global conventions

| Item | Value | Meaning | Evidence | Status |
|---|---|---|---|---|
| Logic rate | 30 Hz | All speeds are units/frame, gravity units/frame^2, timers in frames. The FMV player temporarily calls `setFrameRate(1)` (60 Hz) and restores the previous value, implying gameplay runs at a different (slower) rate. | d_a_movie_player.cpp:4210-4250 | INFERRED (30 fps is the known retail rate; code only shows the switch) |
| Integration | `speed.y += gravity; clamp to maxFallSpeed; pos += speed` | Explicit Euler, velocity updated before position | main:2463-2476 | CONFIRMED |
| Horizontal velocity | `speed.xz = speedF * (sin,cos)(current.angle.y)` | Move direction `current.angle.y` is separate from facing `shape_angle.y` | main:2429-2431 | CONFIRMED |
| `speedF` source | `speedF = mNormalSpeed*(1-m3598) + footStride*m3598` | `m3598` = 0..1 "root-motion ratio". At 1 the ground speed equals the measured foot displacement of the animation (anti foot-slide), at 0 it equals `mNormalSpeed`. Every proc init resets it to 0. | main:2399-2405, main:5770 | CONFIRMED |
| Slope factor | `speedF *= cos(groundAngleAlongMove)`; extra `*0.85` when that angle is negative | Running on slopes is slower; negative angle = uphill (the steep-slope walk anim is chosen when the same angle <= -0x11C7) | main:2406-2413, main:3013 | CONFIRMED (uphill sign INFERRED) |
| Angle units | s16, 0x10000 = 360 deg (1 deg = 182.04) | e.g. 0x2000 = 45 deg, 0x4000 = 90 deg | everywhere | CONFIRMED |
| Unit scale | Link standing height **125 u** (`mHeight = 125`, roof correction 125, wall-probe circles at heights 30.1 / 89.9 / 125, radius 35). Hurt cylinder radius 30 (50 when wearing a barrel), height = neck height + 40.1; roll/backflip cylinder height 81.25. Ladder rung pitch 37.5 u. | Treat **1 u = 1 cm** (Link ~1.25 m, a child). All metric numbers below use this. | main:12106-12117, main:9680-9714, main:4800-4822 | values CONFIRMED, cm scale INFERRED |
| Stick magnitude | raw main-stick / 54, clamped to 1 (after SDK `PADClamp` dead zone) | `mStickDistance` in 0..1. Game treats < 0.05 as "no input" everywhere. | libs/JSystem/src/JUtility/JUTGamePad.cpp:303-318, main:10484 | CONFIRMED |
| Stick direction | `m34E8 = stickAngle + 0x8000 + cameraYaw` | camera-relative target heading | main:10485-10490 | CONFIRMED |
| Direction buckets | relative angle: \|a\| > 0x6000 (135 deg) = BACK, a >= 0x2000 = LEFT, a <= -0x2000 = RIGHT, else FORWARD | used for sidehop/backflip/roll choice | main:2276-2286 | CONFIRMED |
| Gravity | **-2.5 u/f^2** (`mAutoJump.field_0xC`) reset on every state entry | = -22.5 m/s^2 (about 2.3 g) | main:5791, main:12112 | CONFIRMED |
| Terminal velocity | **-175 u/f** (`mAutoJump.field_0x10`) | 52.5 m/s; practically uncapped (needs 70 frames of free fall). Deku-leaf / slow fall use -20 then chase to -5 near ground. | main:12113, main:7342-7354 | CONFIRMED |
| Heavy boots | gravity x2.25, terminal x1.5, stick x0.5 | | main:2463-2467, main:10557-10559 | CONFIRMED |

### mBasic (daPy_HIO_basic)

| Field | Value | Meaning | Evidence | Status |
|---|---|---|---|---|
| 0x0 | 1 | no use found in player code | - | UNKNOWN |
| 0x2 | 160 | alpha (u8) of foot smoke particles | particle:846-848 | CONFIRMED |
| 0x4 | 1.0 | in-place turn (ANM_ROT) anim rate | main:6529 | CONFIRMED |
| 0x8 | 50.0 | no use found | - | UNKNOWN |
| 0xC | 2.4 | default animation blend (morf) frames used by almost every locomotion anim switch | main:3003,3018,6045,... | CONFIRMED |
| 0x10 | 700.0 | drop-shadow size/range | main:1587 | CONFIRMED |
| 0x14 | 0.6 | wall slowdown: target speed x(1 - cos(angleIntoWall)*0.6) when a wall circle is hit (head-on = 40% speed) | main:2319 | CONFIRMED |
| 0x18 | 5.0 | no use found | - | UNKNOWN |
| 0x1C | 0.75 | stick threshold above which A = "roll" (do-status ATTACK) when not targeting | main:2181-2222 | CONFIRMED |

---

## 1. Ground speed model (shared by run / strafe / swim)

`setNormalSpeedF(accel, decayScale, maxStep, minStep)` (main:2299-2347):

* target = `mMaxNormalSpeed * stick^2` (quadratic stick curve; linear only during cutscenes/heavy/barrel).
* If current speed > target (decelerating): `cLib_addCalc(speed -> target, decayScale, clamp(diff, minStep..maxStep), minStep)`;
  i.e. move `decayScale*diff` per frame, never more than maxStep, never less than minStep.
* Else if `accel != 0`: `speed += accel`, capped at target (constant acceleration).
* Else (no accel): decays toward 0 with the same addCalc.

### 1.1 Free running - mMove (daPy_HIO_move), used by `setSpeedAndAngleNormal` (main:2749-2847)

| Field | Value | Meaning | Evidence | Status |
|---|---|---|---|---|
| 0x0 | 3000 | max per-frame step of move heading toward stick heading (16.5 deg/f), multiplied by stick^2 (min 10). Facing (shape) uses 2x. Also base for MoveTurn rates. | main:2854, 2788-2799, 2836, 6574-6581 | CONFIRMED |
| 0x2 | 250 | no locomotion use found | - | UNKNOWN |
| 0x4 | 100 | min per-frame heading step (x stick^2, min 1) | main:2775-2794 | CONFIRMED |
| 0x6 | 5 | heading smoothing divisor (step = diff/5) | main:2774-2836 | CONFIRMED |
| 0x8 / 0xA / 0xC | 200 / 100 / 4 | body-lean (bank into turns) max step / min step / divisor | main:9432-9434 | CONFIRMED |
| 0xE | 12 | life threshold at/below which the tired/low-HP idle is used (life units, INFERRED quarter-hearts = 3 hearts) | main:5586 | CONFIRMED (unit INFERRED) |
| 0x10 | 12 | low-HP idle transition anim end frame | main:6037 | CONFIRMED (anim) |
| 0x14 | 3.5 | **run acceleration** u/f^2 (x stick^2 x cos(heading error), cos floored to 0.7 when above half speed, 0 when below) | main:2811, 2821 | CONFIRMED |
| 0x18 | **17.0** | **max run speed** `mMaxNormalSpeed` (5.1 m/s). Also autojump cap, roll formula, landing-roll speed. | main:3326, 4421, 7045, 12111 | CONFIRMED |
| 0x1C | 2.5 | decel max step u/f | main:2844 | CONFIRMED |
| 0x20 | 1.8 | decel min step u/f | main:2845 | CONFIRMED |
| 0x24 | 0.6 | decel proportional factor | main:2844 | CONFIRMED |
| 0x28 | 0.5 | no use found | - | UNKNOWN |
| 0x2C | 0.5 | speed ratio below which anim is idle<->walk blend (root-motion driven); also cutscene-walk speed cap ratio and room-entry walk speed (0.5 x 17) | main:3096, 3177, 6185, 12468 | CONFIRMED |
| 0x30 | 1.0 | speed ratio at which walk->dash blend completes | main:3176-3177 | CONFIRMED |
| 0x34 | 0.8 | speed ratio above which the "dash" hand pose is used | main:3205 | CONFIRMED |
| 0x38 | 1.1 | idle anim rate | main:3155,3164 | CONFIRMED (anim) |
| 0x3C | 0.4 | low-HP idle anim rate | main:3149 | CONFIRMED (anim) |
| 0x40 | 0.8 | walk anim rate | main:2985 | CONFIRMED (anim) |
| 0x44 | 1.2 | walk anim rate in cutscenes | main:2979 | CONFIRMED (anim) |
| 0x48 | 2.3 | dash anim rate (x1.7 with strong wind/ice push) | main:3178-3186 | CONFIRMED (anim) |
| 0x4C | 0.95 | speed ratio above which the body banks into turns | main:9427 | CONFIRMED |
| 0x50 | 1.6 | bank amount multiplier on (input heading - facing) | main:9430 | CONFIRMED |
| 0x54 | 0.35 | bank decay factor when not banking | main:9437 | CONFIRMED |
| 0x58 / 0x5C | 6.0 / 0.5 | no use found | - | UNKNOWN |
| 0x60 | 1.0 | root-motion weight at walk speeds (1 = walk speed fully from foot stride) | main:2986, 3162, 3179 | CONFIRMED |
| 0x64 | 0.87 | same, in cutscenes | main:2980 | CONFIRMED |
| 0x68 / 0x6C / 0x70 | 0.6 / 0.0 / 6.0 | low-HP idle transition anim rate / start / morf | main:6037 | CONFIRMED (anim) |
| 0x74 | 0.8 | stick & accel scale while wearing a barrel/pot (`checkGrabWear`) | main:2759, 2818, 10561 | CONFIRMED |
| 0x78 / 0x7C | 0.85 / 0.7 | iron-boots walk anim rate / root-motion weight | main:2982-2983 | CONFIRMED |
| 0x80 | 0.5 | iron-boots stick scale (=> half speed), also scales roll speed | main:2181, 2756, 6774, 10558 | CONFIRMED |
| 0x84 | 1.3 | "pushed by wind/stunned" wobble anim rate | main:3078, 3126 | CONFIRMED (anim) |

Start threshold: acceleration is only applied when `stick > 0.5*(1 - speed/maxSpeed)` (main:2817-2823). From
standstill the stick must exceed 0.5; below that Link only turns in place. Once moving, the threshold falls
(hysteresis), so a light tilt keeps a slow walk going.

Reversal: if stick heading differs from move heading by > 0x7800 (168.75 deg) and speed > 60% (`mSlip.0x4`)
the run turns into a **skid** (procSlip); otherwise **MoveTurn** (main:4476-4488).

### 1.2 Targeted movement (Z/L-target) - mAtnMove (strafe) and mAtnMoveB (walking backward)

`setSpeedAndAngleAtn` (main:2849-2877) uses the normal run code when the stick points FORWARD, mAtnMoveB when
BACK (main:2880-2905), and mAtnMove for left/right. Facing stays locked (`shape_angle.y = m34E6`).
`checkNextMode` sets max speed to `mAtnMove.0xC` whenever lock is held (main:4419).

| Field | mAtnMove | mAtnMoveB | Meaning | Evidence | Status |
|---|---|---|---|---|---|
| 0x0 | 3000 | 3000 | max heading step | main:2867, 2891 | CONFIRMED |
| 0x2 | 2000 | 2000 | min heading step (high = very snappy direction change) | main:2867, 2892 | CONFIRMED |
| 0x4 | 6 | 6 | heading divisor | main:2866, 2890 | CONFIRMED |
| 0x8 | 5.0 | 2.5 | acceleration (x stick x cos) | main:2868, 2894 | CONFIRMED |
| 0xC | **12.0** | **15.0** | max speed: strafe 3.6 m/s, back-walk 4.5 m/s | main:3309, 3323 | CONFIRMED |
| 0x10 | 7.5 | 8.0 | decel max step | main:2876, 2902 | CONFIRMED |
| 0x14 | 4.0 | 2.0 | decel min step | main:2876, 2903 | CONFIRMED |
| 0x18 | 0.5 | 0.5 | decel factor | main:2875, 2901 | CONFIRMED |
| 0x1C | 0.01 | 0.75 | speed ratio ending stand->walk blend | main:3342, 3225 | CONFIRMED |
| 0x20 | 0.9 | 1.0 | speed ratio ending walk->run blend | main:3359, 3243 | CONFIRMED |
| 0x24 | 1.25 | 0.8 | stand(guard)/walk anim rate | main:3358, 3235 | CONFIRMED (anim) |
| 0x28 | 1.0 | 0.95 | walk/run anim rate | main:3358, 3246 | CONFIRMED (anim) |
| 0x2C | 1.8 | 0.99 | atnMove: strafe-run anim rate. atnMoveB: cos(move-facing) >= 0.99 counts as FORWARD (parallel targeting only) | main:3369, 3299 | CONFIRMED |
| 0x30 | - | -0.99 | cos <= -0.99 counts as BACKWARD | main:3299-3301 | CONFIRMED |

### 1.3 Turning in place - mTurn (only the locomotion subset)

| Field | Value | Meaning | Evidence | Status |
|---|---|---|---|---|
| 0x0 | 0x3CDF (85.6 deg) | WaitTurn max step/frame | main:6546 | CONFIRMED |
| 0x2 | 0x1F40 (44 deg) | WaitTurn min step/frame (dominates: 180 deg in 5 frames) | main:6546 | CONFIRMED |
| 0x4 | 30 | WaitTurn divisor | main:6545 | CONFIRMED |
| 0x6-0x3C | various | cutscene/demo turning anims (dproc, swim:462) | dproc:101-103, 1573-1599 | INFERRED (not gameplay locomotion) |

WaitTurn is entered from idle when stick heading is > 168.75 deg away (main:4464-4466); speed decays with the
normal decel params during it (main:6540).

---

## 2. Skid (slip) - mSlip, procSlip (main:6598-6652)

| Field | Value | Meaning | Evidence | Status |
|---|---|---|---|---|
| 0x0 | 0 | entry speed mode: 1 = force max speed, 2 = cap at max, 0 = no change | main:6603-6605 | CONFIRMED |
| 0x2 | 0 | no use found | - | UNKNOWN |
| 0x4 | 0.6 | speed ratio needed to skid instead of turn | main:2768, 4480 | CONFIRMED |
| 0x8 | 1.1 | entry speed = speedF x 1.1 (small forward lurch) | main:6602 | CONFIRMED |
| 0xC | 0.4 | skid anim rate | main:6601 | CONFIRMED (anim) |
| 0x10 / 0x14 / 0x18 | 1.25 / 0.1875 / 0.6 | skid decel max step / min step / factor | main:6615-6616 | CONFIRMED |
| 0x1C | 1.7 | skid anim blend | main:6601 | CONFIRMED (anim) |
| 0x20 | 2.5 | dust stops below this speed | main:6631 | CONFIRMED |

When speed reaches 0: if stick held, Link snaps 180 deg and starts MoveTurn at **half max speed**; a wall or a
wall within 50 u ahead ends the skid immediately (main:6618-6650).

---

## 3. Roll - mRoll, procFrontRoll (main:6769-6870)

Trigger: A pressed while do-status = ATTACK, i.e. not targeting and stick > 0.75 (`mBasic.0x1C`), or targeting
with stick forward/neutral and no sword (main:2185-2222, 4296-4301). Facing snaps to stick heading.

| Field | Value | Meaning | Evidence | Status |
|---|---|---|---|---|
| 0x0 | 19 | roll anim end frame | main:6771 | CONFIRMED |
| 0x2 | 24 | wall-crash anim end frame | main:6834 | CONFIRMED |
| 0x4 | 5000 (27.5 deg) | max angle to a wall normal that counts as "rolled into wall" | main:6788, 6818 | CONFIRMED |
| 0x8 | 1.1 | roll anim rate | main:6771 | CONFIRMED |
| 0xC | 0.0 | roll start frame (normal roll) | main:4301 | CONFIRMED |
| 0x10 | 17.0 | frame after which the roll can be cancelled by input | main:6813 | CONFIRMED |
| 0x14 | 2.0 | roll blend-in frames | main:6771 | CONFIRMED (anim) |
| 0x18 | 1.5 | roll speed = speedF x 1.5 + 0x1C | main:6772 | CONFIRMED |
| 0x1C | 0.5 | roll speed offset | main:6772, 6779 | CONFIRMED |
| 0x20 | 5.0 | min roll speed; also subtracted at roll end if stick released | main:6776, 6810 | CONFIRMED |
| 0x24 | 0.7 | crash anim rate after touching ground | main:6865 | CONFIRMED (anim) |
| 0x28 / 0x2C | 6.0 / 1.0 | crash anim start / blend | main:6834 | CONFIRMED (anim) |
| 0x30 | 20.0 | crash cancel frame | main:6859 | CONFIRMED |
| 0x34 / 0x38 | 6.0 / 15.0 | frame window in which a wall hit causes a crash | main:6819-6820 | CONFIRMED |
| 0x3C | 10.0 | min speed for a crash (slower rolls just stop at walls) | main:6815 | CONFIRMED |
| 0x40 | 0.4 | crash bounce-back horizontal = speedF x 0.4 (direction reversed) | main:6835 | CONFIRMED |
| 0x44 | 7.0 | crash bounce vertical speed | main:6836 | CONFIRMED |

Roll speed is constant for the whole roll (no friction in procFrontRoll), max = 0.5 + 17 x 1.5 = **26 u/f**.
Landing roll: when landing with stick > 0.5 not backward and the fall was >= 300 u (or after a jump attack),
Link rolls forward starting at frame `mFall.0x38` (6) with speedF forced to 17, or side-rolls (main:4921-4932).

---

## 4. Targeting hops - mSideStep (procSideStep main:6274-6356) and mBackJump (main:6936-7029)

Trigger: A while targeting with stick LEFT/RIGHT (side hop) or BACK (backflip) (main:2188-2192, 4290-4296).

### Side hop

| Field | Value | Meaning | Evidence | Status |
|---|---|---|---|---|
| 0x0 | 1 | if set, keeps re-facing the lock-on target in the air (addCalc 5, 0x5E8, 0x13C) | main:6296-6305 | CONFIRMED |
| 0x1 | 0 | no use found | - | UNKNOWN |
| 0x2 | 6200 (34.1 deg) | launch elevation angle | main:6286-6287 | CONFIRMED |
| 0x4 / 0xC / 0x10 / 0x14 | 4 / 0.3 / 0.0 / 1.0 | hop anim end / rate / start / blend | main:6285 | CONFIRMED (anim) |
| 0x6 / 0x1C / 0x20 / 0x24 | 5 / 0.85 / 1.0 / 0.0 | landing anim end / rate / start / blend | main:6335 | CONFIRMED (anim) |
| 0x8 | 30.0 | launch speed (h = 24.85, v = 16.8) | main:6286-6287 | CONFIRMED |
| 0x18 | -2.4 | gravity during hop | main:6288 | CONFIRMED |
| 0x28 | 1.5 | landing frame after which input cancels | main:6351 | CONFIRMED |
| 0x2C | 14.0 | blend into fall anim if hop overshoots a ledge | main:6318 | CONFIRMED (anim) |
| 0x30 | 50.0 | drop below take-off height that converts hop into a fall | main:6317 | CONFIRMED |

Jump-attack (B) can be started from the air during a side hop (main:6311).

### Backflip

| Field | Value | Meaning | Evidence | Status |
|---|---|---|---|---|
| 0x0 / 0x4 / 0x8 / 0xC | 11 / 0.8 / 2.0 / 0.0 | flip anim end / rate / start / blend (iron boots: rate x1.5) | main:6945-6950 | CONFIRMED (anim) |
| 0x10 | 22.5 | backward speed (iron boots: x0.5) | main:6944-6947 | CONFIRMED |
| 0x14 | 19.0 | vertical launch speed | main:6951 | CONFIRMED |
| 0x18 | -3.0 | gravity during flip (heavier than normal) | main:6952 | CONFIRMED |
| 0x1C | 30.0 | drop below take-off height that converts to fall | main:6966 | CONFIRMED |
| 0x20 | 10.0 | blend into fall | main:6967 | CONFIRMED (anim) |
| 0x24 / 0x28 / 0x2 / 0x2C | 0.8 / 0.0 / 5 / 0.0 | landing anim rate / start / end / blend | main:6980-6983 | CONFIRMED (anim) |
| 0x30 | 2.0 | landing cancel frame | main:7014 | CONFIRMED |

The flip only "lands" once the flip anim has finished AND ground is touched (main:6960). On landing with a sword,
a stored stick-spin (m3578 > 0xF800) launches a spin attack (main:7016-7025).

---

## 5. Auto-jump (running off a ledge) - mAutoJump

Trigger in `changeAutoJumpProc` (main:5269-5354): ground lost and floor is > 30.1 u below; speed >= 9 (0x14),
stick > 0.85, movement within 0x800 (11.25 deg) of facing, not carrying a barrel. Otherwise:
* if the edge face is vertical and the drop is > 125 u (and not into water) -> **grab the ledge** (HangFallStart) or
  climb down ivy;
* else Link is nudged 35 u off the edge and **falls straight down** (`procFall_init(1)` zeroes horizontal speed).

| Field | Value | Meaning | Evidence | Status |
|---|---|---|---|---|
| 0x0 | 0 | no use found | - | UNKNOWN |
| 0x2 / 0x20 / 0x2C / 0x30 | 5 / 0.8 / 1.0 / 1.0 | jump-start anim end / rate / start / blend | main:7044 | CONFIRMED (anim) |
| 0x4 / 0x28 / 0x34 | 11 / 3.0 / 0.0 | landing anim end / start / blend | main:7144 | CONFIRMED (anim) |
| 0x6 | 11000 (60.4 deg) | launch elevation angle | main:7050-7051 | CONFIRMED |
| 0x8 | 100 | air-carry duration (frames) when holding Medli | main:7122 | CONFIRMED |
| 0xC | **-2.5** | global gravity | main:5791 | CONFIRMED |
| 0x10 | **-175** | global terminal velocity | main:12113 | CONFIRMED |
| 0x14 | 9.0 | min speed for auto-jump; launch speed floor | main:5307, 7047 | CONFIRMED |
| 0x18 | 1.6 | launch speed multiplier: launch = clamp(speedF, 9, 17) x 1.6 | main:7050 | CONFIRMED |
| 0x1C | 0.4 | in-air horizontal acceleration back toward 17 | main:7073, 7076 | CONFIRMED |
| 0x24 | 1.3 | landing anim rate (also used by fall / small-jump landings) | main:7083, 7308 | CONFIRMED |
| 0x38 | 0.0 | blend into falling pose at apex | main:7124 | CONFIRMED (anim) |
| 0x3C | 0.8 | in-air braking per frame (x stick) when stick held back - only after a Medli carry | main:7068-7070 | CONFIRMED |
| 0x40 | 7.0 | landing frame after which input cancels | main:7171 | CONFIRMED |

During a normal auto-jump the heading never changes and the horizontal speed always ramps to 17 - there is no
air steering (main:7065-7077). Ledge grab / climb, rope, jump-attack and item use are still checked mid-air
(main:7088-7092).

---

## 6. Fall, landing, fall damage - mFall (procFall main:7236-7361, changeLandProc main:4908-4945)

| Field | Value | Meaning | Evidence | Status |
|---|---|---|---|---|
| 0x0 | 13 | no use found | - | UNKNOWN |
| 0x2 | 30 | frames lying down after a damaging fall | main:7198 | CONFIRMED |
| 0xC | 3 | frames lying down after a non-damaging hard landing | main:7195 | CONFIRMED |
| 0x4 / 0x1C / 0x20 / 0x24 | 9 / 0.8 / 4.0 / 0.0 | hard-landing anim end / rate / start / blend | main:7201 | CONFIRMED (anim) |
| 0x6 / 0x28 / 0x50 / 0x2C / 0x34 | 9 / 0.3 / 1.2 / 1.0 / 5.0 | get-up anim end / rate (damaged) / rate (not damaged) / start / blend | main:7224-7228 | CONFIRMED (anim) |
| 0x30 | 9.0 | get-up cancel frame | main:7215 | CONFIRMED |
| 0x10 | 60.0 | fall >= 60 x 100 = **6000 u** -> heavy fall damage (-2) | main:4911 | CONFIRMED |
| 0x14 | 20.0 | fall >= **2000 u** -> fall damage (-1); >= 1000 u -> stun landing without damage; scream when > 500 u fallen and >= 2000 u above ground; falling > 2000 u into a void restarts the room | main:4910, 4936, 3632, 10683 | CONFIRMED (damage units INFERRED quarter hearts) |
| 0x38 | 6.0 | start frame of the landing roll | main:4931 | CONFIRMED |
| 0x8 / 0x3C / 0x40 / 0x48 | 22 / 1.3 / 6.0 / 6.0 | side landing-roll anim end / rate / start / blend | main:6900 | CONFIRMED (anim) |
| 0x44 | 19.0 | side-roll cancel frame | main:6923 | CONFIRMED |
| 0x4C | 26.0 | side landing-roll speed | main:6901 | CONFIRMED |
| 0xA / 0x18 | 50 / 1.0 | no use found | - | UNKNOWN |

Fall height is measured from `m35F0`, the highest point reached (set when vertical speed changes sign, main:2473).
A landing roll replaces the 1000-2000 u stun landing (it is checked first) but not real fall damage.
Normal landing (procLand main:7138-7176): `ANM_JMPEDS` frames 3 -> 11 at rate 1.3, input-cancel after frame 7,
horizontal speed zeroed, move angle flipped if it differed from facing.

Fall modes (`procFall_init` param): 1 = walked off ledge (horizontal speed zeroed), 2 = overshoot from a hop/flip
(speed decays with addCalc 0.2/1.0/0.1 per frame), 0 = keep momentum (cutscenes) (main:7258-7298).

---

## 7. Ledges, climbing, hanging - mWallCatch, mSmallJump, mHang, mLadder, mCrouch

Ledge classification (`setFrontWallType`, main:4733-4749), height of ledge top above feet:

| Height (u) | Result | Fields |
|---|---|---|
| < 27.09 | nothing (collision step-up) | hard-coded main:4741 |
| 27.09 - 75 | **hop up** (SmallJump) after pushing > 4 frames | `mWallCatch.0xC`=75, `mSmallJump.0x2`=4 (main:4851) |
| 75 - 110 | **pull-up climb** (HangWallCatch) after pushing > 7 frames, or A | `mWallCatch.0x10`=110, `0x8`=7 (main:4856) |
| 110 - 130 | jump and grab (VerticalJump) | `mWallCatch.0x14`=130 |
| 130 - 170 | jump and grab (higher variant) | `mWallCatch.0x18`=170 |
| >= 170 | not climbable | main:4738 |
| mid-air | ledge grab if ground on top is > 125 above ground below | main:4733-4735 |

| Field | Value | Meaning | Evidence | Status |
|---|---|---|---|---|
| mSmallJump 0x10 | 5.0 | hop-up forward speed (x2 for scripted variant) | main:7367, 7372 | CONFIRMED |
| mSmallJump 0x14 | 45.0 | hop apex clearance above ledge top: vy = sqrt(2g(h+45)) | main:7369 | CONFIRMED |
| mSmallJump 0x0/0x4/0x8/0xC/0x18 | 6/0.2/0/0/7 | hop anim end/rate/start/blend, fall blend | main:7365, 7390 | CONFIRMED (anim) |
| mWallCatch 0x0/0x1C/0x34/0x20 | 5/0.8/0/2.5 | pull-up grab anim | hang:604-607 | CONFIRMED (anim) |
| mWallCatch 0x4/0x24/0x28/0x2C/0x30 | 24/0.75/5/0/2 | climb-over anim end/rate/blend/start/start-after-grab | hang:561-564, 620 | CONFIRMED (anim) |
| mWallCatch 0x38 | 23.0 | climb-over cancel frame | hang:576 | CONFIRMED |
| mWallCatch 0x6/0x3C/0x40 | 13/1.0/1.0 | vertical-jump anim end/rate/blend | main:7399 | CONFIRMED (anim) |
| mWallCatch 0x2/0x44/0x48/0x4C/0x50 | 7/0.8/2.0/1.0/6.0 | mid-air ledge catch anim; 0x50 = frame after which stick-forward climbs | hang:221-243 | CONFIRMED (anim) |
| mWallCatch 0x54 | 6.0 | generic blend into the fall pose (used by ~25 call sites) | main:5334 etc. | CONFIRMED (anim) |
| mHang 0x0/0x4/0x8/0x10 | 21/0.8/2.0/10 | drop-and-catch ledge anim end/rate/start/blend | hang:337-341 | CONFIRMED (anim) |
| mHang 0xC | 13.0 | frame after which you can let go / pull up | hang:354 | CONFIRMED |
| mHang 0x2/0x14/0x18/0x20 / 0x1C | 13/0.7/1/8 / 13 | hang-up anim, and its exit frame | hang:385-407 | CONFIRMED (anim) |
| mHang 0x24 / 0x28 | 0.7 / 1.4 | shimmy anim rate at stick 0 / 1 (lerp) | hang:19 | CONFIRMED |
| mHang 0x30 | 1.0 | shimmy speed = foot travel x 1.0 | hang:495 | CONFIRMED |
| mLadder 0x28 / 0x24 | 0.5 / 1.2 | ladder anim rate at stick 0 / 1 (one cycle = 37.5 u rung) | ladder:19, 313-319 | CONFIRMED |
| mLadder 0x34 / 0x30 | 0.8 / 1.0 | ivy-climb anim rate at stick 0 / 1 | climb:20 | CONFIRMED |
| mCrouch 0x34 / 0x30 | 1.0 / 3.0 | crawl anim rate at stick 0 / 1 | crawl:25 | CONFIRMED |
| mCrouch 0x3C | 3.0 | crawl speed = 3.0 x animRate x sin(pi x frame/17) (pulsed, peak 9 u/f, mean about 5.7 u/f at full stick) | crawl:34 | CONFIRMED |
| other mLadder / mCrouch / mWall fields | - | ladder start/end anims, crouch/guard, wall-sidle (whide) anims | ladder/crawl/whide | INFERRED anim params, not analysed |

Ladder/climb/hang motion is animation-driven (root motion); with no animation data, climb speed in u/s cannot be
derived exactly beyond "one rung (37.5 u) per anim cycle".

---

## 8. Slopes - mSlide (procSlide*, main:6654-6765, changeSlideProc main:4870-4892)

| Field | Value | Meaning | Evidence | Status |
|---|---|---|---|---|
| 0x8 | 14336 (78.75 deg) | facing within this of downhill -> slide facing forward, else backward | main:4883 | CONFIRMED |
| 0x44 | 30.0 | max slide speed (9 m/s) | main:6662, 6696 | CONFIRMED |
| 0x48 | 3.0 | slide accel per frame = (1 + 0.5(1-ny)) x 3.0 x cos(heading vs downhill) | main:6675, 6709 | CONFIRMED |
| 0x0..0x40 rest | anims | slide / slide-land anim end/rate/start/blend; 0x2C=5 and 0x3C=6 are land cancel frames | main:6661-6758 | CONFIRMED (anim) |

On entering a slide polygon while moving, speed first bleeds off (addCalc 0.4/5/1) for up to 8 frames.
Slide-land halves speed then decays (0.5/5/1) (main:4876-4881, 6726, 6731).

---

## 9. Swimming - mSwim (swim.inc)

| Field | Value | Meaning | Evidence | Status |
|---|---|---|---|---|
| 0xC | 18.0 | max swim speed (5.4 m/s, before stroke pulsing) | swim:49 | CONFIRMED |
| (code) | 3.0 | swim accel = 3 x stick x cos(turn) (hard-coded) | swim:41 | CONFIRMED |
| 0x18 / 0x1C / 0x20 | 0.02 / 2.0 / 0.5 | swim decel factor / max step / min step (long glide) | swim:81 | CONFIRMED |
| 0x4 / 0x6 / 0x8 | 5000 / 1200 / 17 | swim turn max step / min step / divisor | swim:38 | CONFIRMED |
| 0x24 | 90.0 | water depth over feet that starts swimming | swim:124, main:4833 | CONFIRMED |
| 0x10 / 0x14 | 1.0 / -50 | entry vertical speed scale / floor | swim:149-152 | CONFIRMED |
| 0x64 / 0x68 | 6.0 / 9.5 | surfacing buoyancy accel / max rise speed | swim:183-186 | CONFIRMED |
| 0x28 | 15.0 | depth margin to switch to surface swimming | swim:192 | CONFIRMED |
| 0x60 | 0.4 | stroke pulse: actual speed = v x (0.6 + 0.4 x \|cos(pi x animPhase)\|) | main:2424-2425 | CONFIRMED |
| 0x7C | 0.35 | tiredness: speed / (1 + 0.35 x airUsed) | main:2427 | CONFIRMED |
| 0x50 / 0x54 / 0x74 | 0.6 / 1.1 / 1.0 | stroke anim rate from idle to max speed, + extra when tired | swim:268-270 | CONFIRMED (anim) |
| 0x2 / 0x48 / 0x4C | 2330 / 1.0 / 5.0 | idle bob phase speed / offset / amplitude | swim:436-437 | CONFIRMED |
| 0x6C | 37.5 | max ledge height that can be grabbed from water | main:4731 | CONFIRMED |
| 0x78 | 30.0 | sink depth when air almost gone | swim:305 | CONFIRMED |
| others | - | swim anim params | swim:341-414 | CONFIRMED (anim) |

Air meter: 900 frames (30 s), only runs when water is deeper than 175 u; at 0 the room restarts
(swim:114-115, 248-252, 295).

---

## 10. Ice

On ice (`dBgS_Attr_ICE_e`) 75% of every velocity change is put into a residual slide vector `m36A0`
that decays by only 3% per frame (min 0.5 u/f), and only 25% of the change is applied immediately
(main:2441-2446). `mIceSlip` fields are the ice-slip/fall anims (main:3071-3074, 8256-8370) - INFERRED anim params.

---

## 11. State machine (plain language)

Every state ("proc") has an `_init` (entered once; `commonProcInit` resets gravity to -2.5 and the root-motion
ratio to 0) and a per-frame function. `checkNextMode(0)` = "the action is over, pick the next state";
`checkNextMode(1)` = "cancel window: switch only if stick > 0.05 or an action button is pressed"
(main:4402-4500). That is how input-gated cancel windows work.

Grounded neutral states (Wait, FreeWait, Move, MoveTurn, AtnMove, AtnActorWait/Move) call `checkNextMode(0)`
every frame, which in priority order checks: slide polygon -> button actions (`checkNextActionFromButton`:
items, talk, climb/ledge, sword, guard/crouch, A = sidehop/backflip/roll) -> locomotion choice:

* targeting: speed ~0 -> Wait / AtnActorWait, else AtnMove / AtnActorMove;
* not targeting: speed ~0 -> Wait (or WaitTurn if stick points > 168.75 deg away);
  stick reversed > 168.75 deg -> Slip (if > 60% speed) else MoveTurn; stick backward -> MoveTurn; else Move.
* Wait -> FreeWait (fidget) after 300-450 idle frames (main:6052, 6151).

Edges by source:

| From | To | Condition |
|---|---|---|
| Move / Wait / Atn* | FrontRoll | A, not targeting, stick > 0.75 |
| Atn* | SideStep / BackJump | A while targeting, stick L/R or back |
| Move / Atn* (forward) | SmallJump / HangWallCatch / VerticalJump / ClimbUp / Ladder | pushing into a classified wall (section 7) |
| any grounded | AutoJump / HangFallStart / ClimbDownStart / Fall | ground lost (section 5) |
| any grounded | SlideFront / SlideBack | standing on slide polygon |
| any | Swim* | water deeper than 90 u |
| Slip | MoveTurn (half speed) / Wait | speed reached 0 with / without stick |
| FrontRoll | FrontRollCrash | wall hit in frames 6-15 at speed >= 10 |
| FrontRoll | next | input-cancel after frame 17, full end at 19 |
| SideStep | SideStepLand / Fall / JumpCut | ground / dropped 50 u / B pressed |
| BackJump | BackJumpLand / Fall | anim done + ground / dropped 30 u |
| AutoJump, Fall, SmallJump | Land / LandDamage / FrontRoll / SideRoll | ground hit, via changeLandProc |
| AutoJump, Fall | HangStart / Climb / Ladder / Rope / JumpCut | ledge or vine in front, B pressed |
| Land | next | input-cancel after frame 7 (about 3 frames), end at 11 |
| HangFallStart / HangStart | HangUp / HangClimb / HangWait / Fall | stick forward = climb, sideways = shimmy, A = drop |

Input buffering: **none for locomotion**. A/B/etc. are edge triggers sampled each frame (`mItemTrigger`, built in
`setStickData` main:10493-10535; `doTrigger()` = A this frame). A press that lands while a roll/hop/landing is
not yet in its cancel window is simply lost. The only buffer found is for sword combos (`m34C5` set when B is pressed
mid-swing, sword:625-626), cleared on every state change (main:5795).

---

## 12. Derived feel numbers (30 fps, 1 u = 1 cm)

Integration done frame by frame with the game's own update order (gravity applied before moving).

| Mechanic | Numbers |
|---|---|
| Run top speed | 17 u/f = 510 u/s = **5.1 m/s** |
| Strafe (targeting) | 12 u/f = **3.6 m/s**; back-walk 15 u/f = 4.5 m/s |
| Acceleration 0 -> top | +3.5 u/f per frame -> **5 frames (0.17 s)** at full stick |
| Stop from top speed (stick released) | 8 frames (0.27 s), about 50 u (0.5 m) of slide |
| Strafe stop | 3 frames |
| Analog curve | top speed and accel scale with stick^2 (half tilt = 25% speed); start needs stick > 0.5 |
| Run heading turn rate | max 16.5 deg/frame (495 deg/s) x stick^2; 90 deg reached within 5 deg in about 14 frames (0.47 s) |
| Turn in place (idle) | 180 deg in 5 frames (0.17 s) |
| Skid (reverse at speed) | about 18 frames (0.6 s), about 130 u (1.3 m), then 180 deg turn and restart at 8.5 u/f |
| Roll | speed 1.5 x speed + 0.5, clamp 5..26 u/f (up to **7.8 m/s**); 17.3 frames (**0.58 s**); input-cancel at 15.5 frames (0.52 s); about 450 u (4.5 m) from a full run |
| Side hop | launch 30 u/f at 34 deg, g -2.4: 14 frames air (0.47 s), apex about 50-59 u, distance about **348 u (3.5 m)**; land lag about 1 frame before cancel |
| Backflip | 22.5 u/f back + 19 up, g -3: 12 frames air (0.4 s), apex about 51-60 u, distance about **270 u (2.7 m)**; land 6 frames, cancel after 2.5 |
| Auto-jump (full run) | launch 27.2 u/f at 60.4 deg (h 13.4, v 23.7): apex about **100-112 u (~1.1 m)**, 18 frames to return to take-off height covering about 292 u (2.9 m); for a 3 m drop: 27 frames, 445 u forward |
| Auto-jump (min speed 9) | launch 14.4 u/f: apex about 25-31 u, about 93 u per take-off-height |
| Landing lag | normal landing: about 3 frames (0.1 s) before input can cancel, 6 frames total |
| Gravity | -2.5 u/f^2 = 22.5 m/s^2; terminal 175 u/f |
| Fall thresholds | stun landing >= 10 m (avoid with a landing roll), damage >= 20 m, heavy damage >= 60 m |
| Climb heights | hop-up 0.27-0.75 m, pull-up 0.75-1.1 m, jump-grab 1.1-1.7 m |
| Swim | 18 u/f nominal (5.4 m/s), pulsing 60-100% with strokes (mean about 86%), 6 frames to top speed, about 36 frames glide to stop; 30 s air |

---

## 13. What makes it feel good

* **Near-instant response, soft stop.** 5-frame acceleration but an 8-frame proportional stop (min step 1.8) gives
  responsiveness without a dead "stick to the floor" stop.
* **Quadratic stick curve with start hysteresis.** Fine control at small tilts, full speed only at full tilt; a light
  tilt turns Link in place instead of creeping forward.
* **Feet never slide.** Walk speeds come from measured foot travel (root motion), blending to code speed only at run.
* **Heading lag plus banking.** Move direction chases input at max 16.5 deg/frame while the body faces 2x faster,
  and the torso banks into turns above 95% speed - turns read as weight, not as rotation snaps.
* **Commitment where it matters.** Rolls, hops and flips have fixed speeds and arcs (no air steering), heavier
  gravity on the flip (-3) and lighter on the hop (-2.4), and short input-gated cancel windows near the end.
  Only *pressing* during the window chains moves, so mashing does not lock you in.
* **Forgiving ledges.** Running off an edge auto-jumps (a 1 m high arc), walking off slowly drops straight down or
  grabs the ledge, short ledges are hopped or climbed automatically after a few frames of pushing.
* **Context skid.** Reversing at speed plays a skid that keeps momentum (x1.1) then auto-turns and restarts at half
  speed - a readable, physical turnaround.
* **Wall-aware speed.** Running into walls cuts target speed by up to 60% instead of grinding at full speed; rolling
  into a wall causes a bump-back with controller rumble, a noise event, and a hit on pushable boxes (main:6832-6853).

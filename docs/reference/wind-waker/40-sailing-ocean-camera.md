# 40 — Sailing, Wind, Ocean & Camera (TWW decomp reference)

Source: zeldaret `tww` decomp. Paths relative to the repo root. Logic = **30 fps**; "/f" = per logic frame.
Angles are s16 binary: 0x10000 = 360°, 0x4000 = 90°, 0x2000 = 45°, 0x100 ≈ 1.41°.
Units: world units; community convention 1 unit ≈ 1 cm (**INFERRED**, not stated in code).
Status: **CONFIRMED** = read in code; **INFERRED** = derived/interpreted; **UNKNOWN** = not in decomp (data files or non-decompiled functions).

Easing helpers used everywhere (`src/SSystem/SComponent/c_lib.cpp:22,160`):
- `cLib_addCalc(&v, target, scale, maxStep, minStep)`: step = scale·(target−v), clamped to ±maxStep; if |step| < minStep, step = ±minStep (snaps at target). → exponential approach with a speed cap and a minimum creep.
- `cLib_addCalcAngleS(&a, target, div, maxStep, minStep)`: same with step = diff/div for s16 angles.

---

## 1. The boat actor (`src/d/actor/d_a_ship.cpp`, `include/d/actor/d_a_ship.h`)

### 1.1 State machine (procs)
Wait → Ready (player boarding) → **PaddleMove** (sail down) ↔ **SteerMove** (sail up) ↔ CannonReady/Cannon ↔ CraneReady/Crane/CraneUp (salvage) ; plus GetOff, Talk, Turn (out-of-bounds turnaround), TornadoUp, WhirlDown (whirlpool), StartModeWarp/Throw, TactWarp, ToolDemo/ZevDemo (cutscenes). (`d_a_ship.cpp:1399-2895`, CONFIRMED.)
Player side (`src/d/actor/d_a_player_ship.inc`): the item buttons pick the boat mode while riding — Sail → `procShipSteer`, Bomb bag → `procShipCannon`, Grappling hook → `procShipCrane`, plus telescope, camera, bow, boomerang, hookshot, Wind Waker, bottles (`changeShipEndProc`, `:296-445`). A (do-action) puts the sail away / stops / gets off (get-off only when ship speedF < 3, `:316`).

### 1.2 Core tuning table

| Parameter | Value | Meaning | Evidence | Status |
|---|---|---|---|---|
| Max sail speed | **55.0** /f (=1650/s) | target speed with full wind from behind | `d_a_ship.cpp:1611` (`targetSpeed *= windFactor * 55.0f`) | CONFIRMED |
| Wind-power → speed | `min(1, windPower/0.5)` | wind power ≥0.5 gives full speed | `:1596,1608` | CONFIRMED |
| Wind angle factor 0–90° | `1 − Δ/0x10000` (1.00→0.75) | Δ = |windHeading − shipHeading| | `:1600-1601` | CONFIRMED |
| Wind angle factor 90–135° | `0.75 − (Δ−0x4000)·5.493e-5` (0.75→0.30) | | `:1602-1603` | CONFIRMED |
| Wind angle factor 135–180° | `0.30 − (Δ−0x6000)·3.2967e-4`, floor 0 → **0 beyond ≈140°** | dead zone into the wind | `:1604-1607` | CONFIRMED (140° derived) |
| Sail-raise kick | speedF = min(2·target, **80**) at mast-anim frame 7 | instant surge when sail opens | `:1614-1625` | CONFIRMED |
| Decay from kick | `addCalc(speedF, target, 0.1, 5.0, 1.0)` until within 3 | fast settle (≈1 s) | `firstDecrementShipSpeed`, `:1095` | CONFIRMED |
| Sail acceleration | `addCalc(speedF, target, 0.1, 0.5, 0.1)` | ≤ +0.5/f² | `:1636` | CONFIRMED |
| Coast / slow-down | `addCalc(speedF, target, 0.05, 0.1, 0.015)` | ≤ −0.1/f² — heavy momentum | `decrementShipSpeed`, `:1090` | CONFIRMED |
| No-sail stick drive | target = stick·10·cos(stickAng) | gentle drift with sail stowed | `:1631` | CONFIRMED (direction sign INFERRED) |
| Paddle-mode drive | target = **R analog × 10** | R trigger "putt" when sail down | `setSelfMove`, `:1379` | CONFIRMED |
| Brake (hold A on "STOP") | `addCalc(speedF, 0, 0.1, 1.0, 0.1)` | ≤ −1/f² | `:1376-1377` | CONFIRMED |
| Forced stop (event/aim/no control) | `firstDecrementShipSpeed(0)` (≤5/f²) | | `:1369-1371`, `:1564-1566` | CONFIRMED |
| Wall-facing slowdown (paddle) | wall circle hit with wall angle >0x5000 (112.5°) from heading → fast decel to target | | `:1381-1391` | CONFIRMED |
| Tiller max | **0x2000** (45° visual) = stick·0x2000·(−sin stickAng) | | `:1361,1586` | CONFIRMED |
| Tiller slew | `addCalcAngleS(tiller, target, 4, 700, 0x100)` | full lock in ≈12 f (0.4 s) | `l_HIO.tiller_speed=700`, `:70,1586` | CONFIRMED (time derived) |
| Turn-rate factor | `clamp(4 − |speedF|/55·3, 0.1, 3.6)` | slower turning at speed | `setMoveAngle`, `:1116-1122` | CONFIRMED |
| Yaw per frame | `−turnRate · (tiller >> 6)` | tiller 0x2000 → 128 × factor | `:1130` | CONFIRMED |
| Post-landing agility | factor forced 3.6 while landing timer ≥15, then blends back over 15 f | timer = 30 on landing | `:1124-1128`, `:915` | CONFIRMED |
| Turn bank (visual roll) | target = (oldYaw−newYaw)·7 clamped ±0x600 (8.4°), spring k=0.05, vel damp ÷20 | boat leans into turns | `getAimControllAngle :1102`, `setControllAngle :775` | CONFIRMED |
| Gravity | **−2.5** /f² | while airborne | `:4612`, `:1147` | CONFIRMED |
| Max fall speed | −150 /f | | `:4613` | CONFIRMED |
| Jump trigger | R (`mDoCPd_R_LOCK_TRIGGER`) | | `:1645` | CONFIRMED |
| Jump preconditions | sail up & anim done, not airborne, **fwd velocity > 16.5**, **wind target ≥ 11**, no event/force-move | | `:1638-1644` | CONFIRMED |
| Jump launch vy | `clamp(windTarget, 15, 40)` | stronger wind = higher jump | `:1647-1653` | CONFIRMED |
| Jump: tiller visual halved | `m036C >>= 1` | | `:1657` | CONFIRMED |
| Air pitch | nose up to −0x800 (11.25°), `addCalcAngleS(…,3,0x500,0x300)` | | `:3666` | CONFIRMED |
| Landing | vy clamped ≥ −15; heave vel = vy·0.5; **speedF ×0.85**; turn-agility timer 30 | | `setYPos :905-918` | CONFIRMED |
| Collision bump | speed capped to 55 then ×0.7; pitch/roll kick 0xC00 + vel 500; 30 f cooldown | | `setCrashData :1169-1203` (constants via `wind_inc_speed`=55, `ef_speed_rate`=0.7) | CONFIRMED (trigger source INFERRED: external hit flag) |
| Body hit cylinders | 3 cylinders r=75 h=115 at +100/−20/−100 along heading (middle r=95) | | `:3475`, `:4630`, src cyl `R 75 H 115` | CONFIRMED |
| Head sphere | r=75 on head joint | | sph src, `:4245` | CONFIRMED |
| BG wall circles | r=250 at heights 0/75/150 + one at world y −600 | | `:4601-4604`, `:3863` | CONFIRMED |
| CC weight | 0xF0 (heavy) | | `:4618` | CONFIRMED |
| Attention type | ship uses attention table index 15 (XZ 150/150) | | `f_op_actor.cpp:282`, `d_att_dist.cpp` | CONFIRMED |
| Tornado orbit speed | target `m0404·40+30` (×1.2 unless aiming) | | `:3700-3703` | CONFIRMED (m0404 meaning INFERRED: pull ratio) |
| Whirlpool orbit speed | target `m0404·30+10` | | `:3706` | CONFIRMED |
| Whirl / tornado distance | 4000 / 6000 | influence radius | `l_HIO :97,100` | CONFIRMED value, use INFERRED |
| Out-of-bounds | room paths act as fences; leaving → `procTurn`: camera parked 1600 units back, ship auto-rotates, then speedF → 55 | world edge as a mini-cutscene | `checkOutRange :963`, `procTurn :2490-2560` | CONFIRMED |
| Water currents | ground poly path vector ×(strength/2) added via `addCalcPosXZ(…,0.5,5,1)`, decays 0.05 | | `:3793-3799` | CONFIRMED |
| HIO values marked TODO | paddle_speed 10, fly_rate 0.6, wind_rate 0.5, r_inc_speed 0 … | decomp comment says "TODO: use named constants"; not all verified as used | `:66-104` | values CONFIRMED, usage UNKNOWN |

### 1.3 Movement integration (`execute`, `:3786-3790`, CONFIRMED)
On water: `speed = speedF·(sin yaw·cos pitch, −sin pitch, cos yaw·cos pitch)`; `pos += speed + ccPush`; then `dBgS_Acch::CrrPos` (walls/ground), then `setYPos` (buoyancy). The boat therefore **slides along the wave slope** (pitch feeds vertical speed). Airborne: `fopAcM_posMoveF` (semi-implicit Euler: vy += g, clamp, pos += v; `f_op_actor_mng.cpp:454-485`).

### 1.4 Buoyancy / waves (`setYPos :887-960`, `setWaveAngle :808-850`, CONFIRMED)
- Water height = `daSea_calcWave(x,z)` (open sea) or the water-check plane (lakes) — whichever is higher (`getWaterY :852`).
- speedRatio `s = min(1, |speedF|/55)`.
- Heave: `y += s·0.1·(water−y)`; heave velocity `hv += 0.05·(water−y)`, clamp ±20, `y += hv`, `hv` damped by `addCalc(hv,0,0.05,1,0.05)`; bob `y += s·0.25·sin(phase) + 0.6`, phase += 1000+rnd(1000)+500·s; hard clamp y ∈ [water−60, water+40].
- Pitch/roll: sample wave height at 4 hull points (front z+180, back z−190, left/right x±80, rotated by current orientation); target pitch = atan2(−Δh_fb, dist), roll = atan2(−Δh_lr, dist); spring: vel += 0.045·error; angle += vel; vel → 0 via ÷20 per frame.
- Speed-scaled noise: pitch += s·100·sin(φ1)+30, roll += s·115·sin(φ2)+35, φ advance (s·0.5+1)·(rnd 800..1600 / 600..1200) per frame → choppier when fast.
- Final `shape_angle.x = wavePitch + flightPitch`, `shape_angle.z = turnBank + waveRoll`.

### 1.5 Sail visual (`setSailAngle :738`, CONFIRMED)
Relative wind angle with ±0x800 (11.25°) dead-band and hysteresis; sail target ±0x1555 (30°) to the leeward side; eased `addCalcAngleS(…,0x10,0x800,0x20)`; "sail flap" SE when it flips side. Head (figurehead/dragon boat) and mast animations: mast on/off BCKs, part switch at frame 7.

### 1.6 Cannon (`procCannon :1711-1782`, `execute :3924-3950`, CONFIRMED)

| Parameter | Value | Evidence | Status |
|---|---|---|---|
| Elevation range | internal 0x1556..0x4000 → **0°…60° up** | `:1745-1748`, `getCannonAngleX` in `d_a_ship.h:150` | CONFIRMED |
| Manual aim rate | stick × 384 /f (≈2.1°/f) per axis (×(1+4·m0404)) | `:1741-1743` | CONFIRMED |
| Auto-aim on lock-on | `addCalcAngleS(…,5,0x180,0x40)` toward target eyePos | `:1736-1737` | CONFIRMED |
| Fire cooldown | 30 f (1 s); fire on first frame of countdown | `:1764-1771`, `:3924` | CONFIRMED |
| Muzzle offset | (85,0,10) in barrel joint space | `l_cannon_top :26` | CONFIRMED |
| Shell speed | 110 /f | `cannon_speed :91` | CONFIRMED |
| Shell gravity | −2.5 /f², none for first 8 f | `:92`, `cannon_no_gravity_timer :70` | CONFIRMED |
| Camera | `ForceLockOn(bomb)` — camera tracks the shell | `:3936` | CONFIRMED |
| Max range (flat, 45°) | ≈ 6 000 units, ≈ 2.5 s flight (60°: ≈5 000; 30°: ≈5 500) | derived, assumes no drag in bomb actor | INFERRED |
| Boat speed while aiming | speedF reset to 0 on entry; R held = steer with stick | `:1703`, `:1774-1778` | CONFIRMED |

### 1.7 Derived feel numbers (INFERRED arithmetic from CONFIRMED constants)

Speed vs wind angle (full wind power):

| Wind from | factor | top speed /f | /s | jump allowed (≥11) |
|---|---|---|---|---|
| dead astern (0°) | 1.00 | 55.0 | 1650 | yes, vy 40 |
| 45° | 0.875 | 48.1 | 1444 | yes, vy 40 |
| abeam (90°) | 0.75 | 41.3 | 1238 | yes, vy 40 |
| 112.5° | 0.525 | 28.9 | 866 | yes, vy 28.9 |
| 135° | 0.30 | 16.5 | 495 | yes, vy 16.5 |
| ≥ 140° | 0 | 0 (coasts down at −0.1/f²) | 0 | no |

With a room wind level 0 (power 0.3) everything above is ×0.6 (max 33 /f).

Turning (tiller at full lock, tiller>>6 = 128):

| speedF | factor | yaw °/f | yaw °/s | turn radius (units) |
|---|---|---|---|---|
| 0 | 3.6 | 2.53 | 76 | — (spins in place) |
| 10 | 3.45 | 2.43 | 73 | ≈ 236 |
| 27.5 | 2.5 | 1.76 | 53 | ≈ 900 |
| 55 | 1.0 | 0.70 | 21 | ≈ 4 500 |
| ≥ 70.4 (kick) | 0.1 | 0.07 | 2 | huge — kick speed is "straight line" |

Times: tiller full lock ≈ 0.4 s; 0→55 by acceleration alone ≥ 110 f (3.7 s) but the sail kick makes it effectively instant; 55→0 coasting ≥ 550 f (18 s); A-brake from 55 ≈ 2–2.5 s; crossing one 100 000-unit sea sector at 55 ≈ 61 s; whole 7×7 sea edge-to-edge ≈ 7 min.
Jump: vy 40 → apex ≈ 300 units after 16 f, air time ≈ 32 f (1.07 s), ≈ 1 750 units travelled at 55. vy 15 → apex ≈ 37 units, ≈ 12 f.

---

## 2. Wind system (`src/d/d_kankyo_wether.cpp`, CONFIRMED)

| Parameter | Value | Meaning | Evidence | Status |
|---|---|---|---|---|
| Wind vector | (cos x·cos y, sin x, cos x·sin y) from tact angles (x pitch, y yaw) | unit direction | `dKyw_wind_set :1018-1020` | CONFIRMED |
| Wind heading used by ship | `cM_atan2s(wind.x, wind.z)` | ship compares this to its own yaw | `d_a_ship.cpp:745,1597` | CONFIRMED |
| Power by room level (FILI bits 18-19) | 0 → 0.3, 1 → 0.6, 2 → 0.9, 3 → 0 | | `:1025-1039` | CONFIRMED |
| Sea rooms' actual level | — | stored in game data | — | UNKNOWN |
| Custom power override | `dKyw_custom_windpower(p)` (e.g. 1.0 for scripted gusts) | | `:1062-1065,1362` | CONFIRMED |
| Event "no wind" | mEvtWindSet==2 → 0 | | `:1067` | CONFIRMED |
| Smoothing | vector `addCalc(0.1, 2.0, 0.001)`, power `addCalc(0.1, 1.0, 0.005)` | ≈10-frame time constant | `:1079-1083` | CONFIRMED |
| Direction choices | 8 compass directions, 45° apart (tact y = 0, ±0x2000, ±0x4000, ±0x6000, −0x8000) | song-selected wind | `src/d/d_operate_wind.cpp:465-486` | CONFIRMED |
| Persistence | chosen wind angles saved (`dComIfGs_setWindX/Y`); −1/−1 = none | | `:967-975,1334` | CONFIRMED |
| Point/squall wind | `dKyw_squal_set(pos, …, radius, strength, speed)` | local gusts (fans etc.) | `:1105` | CONFIRMED (details not analysed) |
| Wind-lines VFX count | windPower×10 | | `:413` | CONFIRMED |

---

## 3. Ocean (`src/d/actor/d_a_sea.cpp`)

### 3.1 Wave function (CONFIRMED)
Height at grid vertex p = Σ_{i=0..3} A_i · cos( K_i·(v_i·p) − 2π·(t_i/T_i − 0.5) + φ_i ) + BASE, then × edge fade.
`A_i = 2.5 × S`, where `S = flatInter × smoothedWaveMax` (waveMax per sector from MULT, default 10; smoothed `cur += (target−cur)/100` per frame). `K_i = mKm·6.28`. `BASE = seaActorY + 1`.

| i | A (×S) | mKm | wavelength (1/mKm) | dir (vx, vz) | phase φ | period T | phase speed |
|---|---|---|---|---|---|---|---|
| 0 | 2.5 | 7.3529e-5 | 13 600 | (0.98, 0.2) | 0 | 200 f (6.7 s) | 68 /f |
| 1 | 2.5 | 8.9286e-5 | 11 200 | (0.2, 0.98) | 4000 | 190 f (6.3 s) | 59 /f |
| 2 | 2.5 | 1.1364e-4 | 8 800 | (−0.98, 0.2) | 8000 | 210 f (7.0 s) | 42 /f |
| 3 | 2.5 | 1.5625e-4 | 6 400 | (0.2, −0.98) | 12000 | 180 f (6.0 s) | 36 /f |
(`wi_prm_ocean`, `d_a_sea.cpp:24-60`; evaluation `:505-646`.) Default sector (waveMax 10): each A = 25, crest-to-trough up to ±100 units; slopes ≤ ~1.4° per component → long gentle swell; four near-orthogonal, slightly detuned periods give a non-repeating cross-sea.

### 3.2 Grid & sampling (CONFIRMED)
- Simulated/drawn grid: **65×65 vertices, 800-unit cells, ±25 600** around the player, recomputed each frame; outer 6 rings faded to 0 (`fade = 0, 1/6 … 5/6`) (`:17-18,523-605`).
- `daSea_calcWave(x,z)`: find cell, split on the diagonal, plane-interpolate the triangle (`:349-405`). Outside the window → BASE.
- Per-sector wave strength: 9×9 table (7×7 sea + border), index = (pos+450 000)/100 000 (`:68,122`).
- **Calm near land**: if the player's sector has waveMax 0 → flat; else for each neighbouring zero sector, waves scale by distance to its box (expanded 12 800) / 12 800 → flat within 12 800 of such a sector, full at 25 600 (`CalcFlatInterTarget :247`); transitions interpolate over 150 frames (`:294`). Stage "ADMumi" forces flat (`:510`).
- Textures: `B_SEA_TEX0AND2` twice with different LOD bias (−0.9 and +1.0) + a "yurayura" indirect texture (`:178-219`) → near/far detail blend (INFERRED from bias values).

---

## 4. Camera (`src/d/d_camera.cpp`, `d_cam_param.cpp`, `d_cam_style.cpp`, `d_cam_type.cpp`)

### 4.1 Architecture (CONFIRMED)
- **Type** (per area, from map tool camera ID / `CAMR` name, or forced — e.g. "Field", "Dungeon", "Boat", "BoatBattle") → table of **20 styles, one per mode** (`dCamera_c::types`, `d_cam_type.cpp`).
- **Mode** chosen each frame by `nextMode` from player state (`d_camera.cpp:1006-1175`): 0 normal, 1 L-held without target, 2 lock-on, 3 talk, 4 first-person "subject", 10/11 aim (bow/hook, boomerang), 12 manual, 14 telescope/picto, 19 guard, 16 event, …
- **Style** (`dCamera__Style`: 4cc id, algorithm index, 30 floats, flags) → algorithm in `engine_tbl` (`:123`): let, follow, lockon, talkto, subject, fixedPosition, fixedFrame, tower, **ride**, hung, manual, event, crawl, hookshot, tornado, vomit, shield, nonOwner, follow2, demo.
- Boarding the ship switches type to **"Boat"** (`:1290-1291`).

### 4.2 Global setup (`dCamSetup_c`, `d_cam_param.cpp:303-360`)

| Parameter | Value | Meaning | Status |
|---|---|---|---|
| near / far | 1 / 100 000 | clip planes | CONFIRMED |
| latitude limits | −60° … +80° | `CheckLatitudeRange` (m05C/m060) | CONFIRMED |
| BaseCushion / JumpCushion | 0.28 / 1.0 | vertical follow softness, normal vs jumping (name-based) | CONFIRMED values, use INFERRED |
| CusCus | 0.2 | | CONFIRMED value, meaning UNKNOWN |
| ParallelDist | 60 | look-ahead distance when L-held/no target | CONFIRMED (`:3361,3384`) |
| PlayerHideDist | 70 | hide Link when camera closer than this | CONFIRMED value, use INFERRED |
| ForceLockOffDist / Timer | 1800 / 120 f | auto-release lock-on | CONFIRMED |
| Charge latitude / timer / ratio | 27° / 20 f / 2.0 | camera raise during spin-attack charge | CONFIRMED (`followCamera :2627`) |
| Letterbox heights | vista 52, cinemascope 65 | event trim bars | CONFIRMED |
| DMC value / angle | 0.1 / 30° | | CONFIRMED values, meaning UNKNOWN |
| C-stick | 0.2 dead-zone?, 0.95, 6 | `dCstick_c` | values CONFIRMED, meaning INFERRED |
| FanBank | 10 + rnd(±4)·windPower | camera roll when gliding with Deku Leaf | CONFIRMED (`:FanBank`, follow `:3262-3270`) |

### 4.3 Wall / obstacle handling (`dCamBGChk_c` `d_cam_param.cpp:119-144`; `bumpCheck` `d_camera.cpp:2065`; `forwardCheckAngle` `:1975`) — CONFIRMED

| Parameter | Value | Use |
|---|---|---|
| FloorMargin | 32 | keep eye above ground |
| Forward probe 0 | dist = 1×playerHeight, 25° down-angle, weights H 0.4 / L 0.8 | look ahead along camera forward; terrain rising/falling tilts camera |
| Forward probe 1 | dist = 3×playerHeight, 15°, weights H 0.5 / L 0.3 | longer probe; negative results ×0.75 |
| FwdBackMargin / GazeBackMargin | 10 / 10 | pull back from hit point |
| WallCushion / WallBackCushion | 0.25 / 0.08 | blend rates when pushed by walls |
| CornerCushion / CornerAngleMax | 0.75 / 120° | corner detection: two opposing line hits whose normals form a corner → slide eye around the corner instead of snapping in |
| WallUpDistance | 80 (110–200 while carrying objects) | when a wall is hit within 20–320 units, raise eye up to this height, scaled linearly by distance |

Algorithm (bumpCheck): line test center→eye; if hit, test eye→center; classify (plain wall, corner, repeat-corner); plain wall → place eye at hit point pushed back by margin (`compWallMargin`) and lift it; corner → aim at the corner's bisector point with cushion blending. During lock-on the radius is extended to keep the target in view (`radiusActorInSight`, capped 3500, blend 0.33/0.08).

### 4.4 Follow camera (on foot) — style parameter use (`followCamera :2618-3270`)
Indices from `mCamParam.Val(style, i)`; meanings INFERRED from how the code uses them, values CONFIRMED (`d_cam_style.cpp`).

| idx | Use in followCamera | FN01 "Field" | FN03 "Plain" | Status |
|---|---|---|---|---|
| 0 / 1 / 5 | gaze-center offset Z / X / **Y (height)** relative to player | 1 / 0 / 10 | 1 / 0 / −5 | INFERRED |
| 3 | center follow rate (horizontal) | 0.70 | 0.75 | INFERRED (`center += (target−center)·idx3`) |
| 4 | center follow rate (vertical) | 0.25 | 0.25 | INFERRED |
| 10 | **max distance** | 480 | 350 | CONFIRMED use (clamp `:3200-3208`) |
| 11 | **min distance** | 280 | 260 | CONFIRMED use |
| 13 | radius correction rate when out of range | 0.66 | 0.66 | CONFIRMED use |
| 14 | rate for min/max & latitude target blending | 0.08 | 0.08 | CONFIRMED use |
| 15 | default latitude (elevation) | 10° | 14° | CONFIRMED use (`:3132-3137`) |
| 16 / 17 | latitude min / max | −60° / 60° | 10° / 60° | CONFIRMED use |
| 18 / 19 | latitude bezier ratio / latitude follow rate | 2.0 / 0.05 | 2.0 / 0.05 | INFERRED |
| 20 | longitude (yaw-behind) follow decay | 0.2 | 0.3 | INFERRED |
| 23 / 24 | C-stick response curves (up/down) | 1.0 / 0.18 | 1.0 / 0.2 | INFERRED |
| 25 | **FOV** (deg) | 60 | 60 | CONFIRMED use (`:3251`) |
| 29 | FOV blend rate | 0.05 | 0.05 | CONFIRMED use |
Fixed in code: eye eases to its target at **0.75/frame**; elevation hard-capped at 80°; radius is a **leash** — inside [min,max] the distance is left alone (rate 1 → camera keeps whatever distance it has), outside it's corrected. Style-change blend runs over 80 frames with a rational-Bezier ease (`:2910-2913`).

### 4.5 Lock-on (Z/L-target) camera (`lockonCamera :3291-3640`)
`t = clamp(dist(player,target) / lockonReleaseDistance, 0..1)` drives interpolation between min/max params:

| idx | Meaning | LL01 (Field) | LL03 (Plain) | LL11 (Boat) | Status |
|---|---|---|---|---|---|
| 8 / 9 | lock-on center height min / max | −22.5 / 5 | −17.5 / 0 | 20 / 40 | CONFIRMED (named enum) |
| 13 / 14 | default radius clamp | 420–480 | 350–425 | 800–1500 | CONFIRMED (`DefaultRadius`) |
| 10 / 11 / 12 | radius ratio centre / min / max | 450 / 125 / 750 | 375 / 125 / 750 | 1000 / 300 / 2000 | CONFIRMED (`RadiusRatio`) |
| 16 / 17 | latitude clamp | −60 / 60 | −60 / 60 | −10 / 40 | CONFIRMED use |
| 18 / 19 | lock-on latitude at t=0 / t=1 | 20 / −5 | 20 / 12 | 30 / 40 | CONFIRMED (named enum) |
| 23 / 24 | lock-on longitude (side offset) t=0 / t=1 | 75 / 20 | 70 / 50 | 80 / 30 | CONFIRMED (named enum) |
| 28 / 29 | lock-on FOV t=0 / t=1 | 48 / 62 | 50 / 60 | 52 / 70 | CONFIRMED (named enum) |
Latitude eases at 0.05/f (or `m028`=0.33), radius at 0.05/f, FOV at 0.33/f. Lock distances (attention table `d_att_dist.cpp`): enemy (battle) idx 3: acquire 375 XZ, release 625; ship-type idx 15: 150/150.

### 4.6 Sailing camera ("Boat" type)
Styles per mode: normal **BN07**, L-held **BP07**, lock-on **LL11**, talk TT01, modes 5/6 **BW07/BE07**, manual MM07; "BoatBattle" uses BN08/BP08/LL17 (`d_cam_type.cpp:165-171`). BN07/BP07/BN08/BW07/BE07 use **`rideCamera`, which is NOT decompiled** (`d_camera.cpp:4350` "Nonmatching", empty body) → exact behaviour **UNKNOWN**. Raw parameters (CONFIRMED values; meanings only where the index has an enum name, else UNKNOWN):

| idx | enum name | BN07 (sail) | BP07 (L) | BN08 (battle) | BW07 | BE07 |
|---|---|---|---|---|---|---|
| 0, 1 | UNK0/1 | 90, 150 | 120, 200 | 90, 250 | 120, 80 | 100, 0 |
| 3, 4 | UNK3/4 | 0.65, 0.15 | 0.75, 0.15 | 0.75, 0.15 | 0.2, 0.15 | 0.75, 0.15 |
| 5 | CENTER_HEIGHT_BASE | 10 | 40 | 120 | 40 | 240 |
| 8 | LOCKON_CENTER_HEIGHT_MIN | 5 | −60 | 10 | −60 | 0 |
| 10 | UNK10 (follow cam: max distance) | 800 | 900 | 1000 | 800 | 750 |
| 13, 14 | UNK13/14 | −430, 40 | −500, 40 | 0, 40 | −500, 40 | 0, 40 |
| 15, 16, 17 | UNK15/16/17 (follow: default lat., lat min/max) | 5, −10, 30 | 10, −5, 30 | 20, −5, 30 | 40, 30, 50 | 15, −80, 80 |
| 18 | LOCKON_LATITUDE_MIN | −5 | −10 | 0 | −10 | 0 |
| 20, 21 | UNK20/21 | 0.2, 0.1 | 1.0, 0.1 | 0.2, 0.1 | 1.0, 0.1 | 0.1, 0.1 |
| 25 | FOVY_BASE | **70** | 60 | 60 | 50 | 66 |
| 28, 29 | LOCKON_FOVY_MIN/MAX | 20, −5 | 20, −5 | 0, −5 | 20, −5 | 0, −5 |
INFERRED reading: the sailing camera sits ~800 units out (vs 280–480 on foot), low (≈5° default elevation, −10..30° range), with a **wider 70° FOV** — speed and horizon emphasis; the battle variant raises the look-at point (120) and pulls out to 1000. Other ship-camera behaviours CONFIRMED in the ship code: turnaround parks the camera 1600 units back (`d_a_ship.cpp:2499`); the cannon force-locks the camera onto the fired shell (`:3936`).

---

## 5. What makes it feel good (design reading; INFERRED unless cited)
1. **Instant gratification, earned top speed**: raising the sail gives an immediate surge to 2× target (cap 80) that settles in ~1 s, but losing speed is very slow (−0.1/f²) — momentum feels like mass, and the sail button always feels powerful. (`:1614-1636`, `:1090`)
2. **Forgiving wind curve**: 90° off the wind still gives 75 % speed; only the ~40° cone dead into the wind stalls. Players rarely feel punished; the Wind Waker song (8 directions) is the strategic layer. (`:1600-1607`)
3. **Speed-dependent steering**: 3.6× agility at rest, 1× at cruise, ~0 during the sail-kick (>70) — fast = committed lines, slow = nimble manoeuvring; turning circle ~4.5 k units at cruise conveys scale.
4. **Physical layering**: the tiller slews (0.4 s), the hull *banks* into turns via a spring (±8.4°), pitches/rolls by sampling the actual wave surface at 4 hull points, and gets speed-scaled random chop — many small springs instead of one rigid transform.
5. **Jump reward**: jump height = current wind-driven target speed (15–40), then landing costs only 15 % speed and grants 0.5 s of full agility — encourages hopping over waves/obstacles mid-turn.
6. **Readable ocean**: four long, slow cross-swells (6.4–13.6 k wavelength, 6–7 s periods) give gentle rhythmic heave rather than chaos; seas automatically calm within ~13–26 k units of islands, signalling "harbour".
7. **Camera sells speed**: wider FOV (70°), far distance (~800), low horizon on the boat; cinematic beats (turnaround park, shell tracking) are handled by the camera, not UI.
8. **No hard walls at sea**: map edge = auto turnaround mini-cutscene; currents and whirlpools/tornadoes take control smoothly via orbit targets.
9. **Constant creep helpers**: every easing uses `addCalc` with a *minimum step*, so values always arrive (no asymptotic drift) and a *max step*, so nothing snaps.

## 6. Unknowns / caveats
- `rideCamera`, `tornadoCamera`, `hookshotCamera`, `manualCamera`, `shieldCamera`, `vomitCamera`, `hungCamera` bodies are not decompiled → sailing-camera algorithm UNKNOWN.
- Actual `GlobalWindLevel` and `waveMax` values for each sea room live in stage data → UNKNOWN here.
- Bomb (shell) drag and lifetime not analysed (range numbers assume none) → INFERRED.
- Several HIO constants are flagged "TODO" in the decomp (not verified as the ones used at every site).
- Unit scale (1 unit ≈ 1 cm) is a convention, not in code.

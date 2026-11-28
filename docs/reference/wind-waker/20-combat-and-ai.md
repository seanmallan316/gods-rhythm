# 20 - Combat and Enemy AI (numeric reference)

Source: zeldaret `tww` decompilation (code only, no assets). This is a numeric/behavioural reference for an ORIGINAL game; no code is copied beyond short identifiers.

Conventions
- Game logic runs at **30 fps**; "f" = game frames, s = seconds (f / 30).
- Player animations are driven by a frame controller: `setSingleMoveAnime(anm, rate, startFrame, endFrame, morf)` (d_a_player_main.cpp:12716). Real duration in game frames = (end - start) / rate. An "anim frame N" threshold is reached after (N - start) / rate game frames. All derived timings below use this formula.
- Distances are engine units (Link is roughly 1 unit ~ 1 cm; INFERRED from scale of other values, not stated in code). Speeds are units/frame.
- Angles are s16 binary angles: 0x10000 = 360 deg, 0x4000 = 90 deg.
- Health: **player life is in quarter hearts** (heart pickup adds 4.0, d_item.cpp:549; max life clamped to 0x50 = 80 = 20 hearts, d_meter.cpp:1433). Enemy `health` is an s8 in the same "attack power" (atp) units: one atp point = 1 enemy HP = 1 quarter heart to the player.
- Paths: `S/` = `src/d/actor/`, `H/` = `include/d/actor/`, `P` = scratchpad `tww_player_params.txt`, `D/` = `src/d/actor/d_a_player_HIO_data.inc`.
- CONFIRMED = read directly from code/data with the meaning evident from use. INFERRED = meaning deduced from naming/context. UNKNOWN = not determined.

---

## 1. Collision / hit system (dCcS) - the foundation

| Concept | Value / rule | Meaning | Evidence | Status |
|---|---|---|---|---|
| Three channels | At (attack), Tg (target/hurtbox), Co (push-apart body) | Every collider can have any combination | include/SSystem/SComponent/c_cc_d.h:20-62 | CONFIRMED |
| At group mask | `VsEnemy 0x02, VsPlayer 0x04, VsOther 0x08` | Who an attack may hit | c_cc_d.h:20-26 | CONFIRMED |
| Tg group mask | `IsEnemy 0x02, IsPlayer 0x04, IsOther 0x08` | What kind of target this is | c_cc_d.h:33-39 | CONFIRMED |
| Hit test | hit only if `(atGrp & tgGrp) != 0` AND `(atType & tgType) != 0` | Group filter + damage-type filter (bitmask) | src/SSystem/SComponent/c_cc_s.cpp:105-106 | CONFIRMED |
| Damage-type bits | SWORD 1<<1, BOMB 1<<5, BOOMERANG 1<<6, BOKO_STICK 1<<7, FIRE 1<<9, MACHETE 1<<10, NORMAL_ARROW 1<<14, HOOKSHOT 1<<15, SKULL_HAMMER 1<<16, FIRE/ICE/LIGHT_ARROW 1<<18/19/20, WIND 1<<21, DARKNUT_SWORD 1<<26, MOBLIN_SPEAR 1<<28 ... | Each target declares which types hurt it (e.g. a bomb's Tg mask excludes water/light) | include/d/d_cc_d.h:14-41 | CONFIRMED |
| Damage accumulation | if not shielded, `tgStts.PlusDmg(at.atp)` | Damage = attacker's atp, summed per frame | src/d/d_cc_s.cpp:126-132 | CONFIRMED |
| Shield check | `ChkShield`: if attack has NoGuard flag -> not shielded; if target has TgShield: with FrontRange flag, shielded only if attacker is within +-0x4000 (+-90 deg) of the shield facing; otherwise always shielded | Directional blocking | d_cc_s.cpp:83-123 | CONFIRMED |
| Player shield facing | `mShieldFrontRangeYAngle = shape_angle.y + mBodyAngle.y`, `OnTgShieldFrontRange` | Player blocks a 180 deg frontal arc | S/d_a_player_main.cpp:12127-12128 | CONFIRMED |
| Shield/hit flags | Shielded hits set `AtShieldHit` on attacker and `TgShieldHit` on defender | Lets attacker react (recoil) | d_cc_s.cpp:405-437 | CONFIRMED |
| "Spl" (special) code | `dCcG_At_Spl` 0..0xB carried by each attack | Reaction class: 0 = normal, 1 = big/knock-down; 5/6/7 = heavy (player gets pushed back even when guarding); >= 8 = unguardable | d_cc_d.h:106-119; player use S/d_a_player_main.cpp:5212-5219, 8174-8176, 10873-10877 | CONFIRMED (codes) / INFERRED (names) |
| Hit marks | Nrm (small spark), Big (critical flash + 2x scale spark), shield hit uses defender's hit mark | Visual feedback | d_cc_s.cpp:362-397 | CONFIRMED |
| Mass / push priority | `dComIfG_Ccsp()->SetMass(obj, 3)` used for heavy attacks | Body-push weighting | e.g. S/d_a_bk.cpp:2136, S/d_a_bomb3.inc:701 | INFERRED |

### Enemy-side damage pipeline (`cc_at_check`, src/d/d_cc_uty.cpp)
1. `at_power_check` (d_cc_uty.cpp:87-186): damage = attacker atp; classifies attacker (player sword = type 1, bomb = 2, boomerang = 0xA, hookshot zeroes damage on hookable enemies, Grappling hook steals an item instead of damaging, d_cc_uty.cpp:209-220).
2. A player hit with Spl 1 (finishers, spin, jump attack) or any non-player hit with atp >= 2 sets `mbDead` = "big hit" (knock-down reaction) (d_cc_uty.cpp:177-183).
3. `tgActor->health -= damage` (d_cc_uty.cpp:222-224).
4. **Hit-stop (global pause) for player sword hits**: kill = **6 f**, big hit = **4 f**, normal = **1 f** (`dScnPly_ply_c::setPauseTimer`, d_cc_uty.cpp:226-265). CONFIRMED.
5. Which cut type landed is recorded as a bitmask `mPlCutBit` (A=0x1, F=0x2, R=0x4, L=0x8, parry jump=0x10, EA=0x20, EB=0x40, spin=0x80, jump attack=0x100, bomb 0x200, grapple 0x400, boomerang 0x800, arrow 0x1000) (d_cc_uty.cpp:15-38, 140-160). Bokoblins use this to *learn* (section 6).
6. Hit sound tier: combo count 3 -> sound 1, count 4 -> sound 4, jump attack -> 2, parry attacks -> 3 (d_cc_uty.cpp:117-131).

---

## 2. Player sword combat

### 2.1 Attack parameters shared by all cuts
| Parameter | Hero's Sword (`checkNormalSwordEquip`) | Master Sword | Meaning | Evidence | Status |
|---|---|---|---|---|---|
| Normal cut atp | 1 | 2 | damage of A/F/R/L, ExA, Kesa, non-final ExMJ | S/d_a_player_sword.inc:298-311, 330-343 | CONFIRMED |
| Finisher atp | 2 | 4 | EA/EB, ExB, final ExMJ, parry attacks; Spl=1 (knock-down), Big hit mark | sword.inc:314-327, 346-359 | CONFIRMED |
| Jump attack atp | 2 | 4 | Spl 1 | sword.inc:362-384 | CONFIRMED |
| Spin / Hurricane atp | 2 | 4 | cylinder attack | sword.inc:1340-1366, 1520-1546 | CONFIRMED |
| Elixir-soup power-up | all sword atp x2 (cleared when damaged) | | `setAtParam` doubles atp | S/d_a_player_main.cpp:9521-9523, 4961-4972 | CONFIRMED |
| Blade capsule radius (normal/finisher) | 20 (mCut.m 0x3C) | 30 (0x44) | 3 swept capsules along blade (`mAtCps[3]`) | sword.inc:300-309; P "cut_c1"; D/:92 | CONFIRMED |
| Radius (extra cuts) | 50 (0x5C) | 50 (0x64) | ExA/ExB/ExMJ/Kesa/parry attacks are wider | sword.inc:333-341 | CONFIRMED |
| Radius (jump attack) | 20 (0x4C) | 30 (0x54) | | sword.inc:367-374 | CONFIRMED |
| Second value m35FC | 1.5 / 2.5 / 1.7 / 2.0 | | per-cut scalar paired with radius | sword.inc:304,308,... | UNKNOWN (likely blade-length / trail scale) |

### 2.2 Combo chain rules (`changeCutProc`, sword.inc:404-468; counter logic d_a_player_main.cpp:11295-11304)
- `m34C4` = combo counter, incremented on every sword press that starts a cut.
- `m3522` = combo keep-alive timer. Each cut re-writes it every frame with its table value (2 f for A/F/R/L, 1 f for ExA, 2 f for Kesa/ExMJ). It ticks down every frame; at 0 the counter resets. So after a cut ends you have **2 frames** to press again, but in practice the press is **buffered** (below). CONFIRMED.
- **Hit bonus**: while the counter is 2 or 3 and any of the 3 blade capsules registers a hit (`ChkAtHit`), counter += 2 (main.cpp:11295-11299). Landing hits therefore skips straight into the "extra" moves. CONFIRMED.
- Direction = stick direction relative to the locked-on target (or camera/stick when free); stick dead-zone 0.05 (sword.inc:387-402).

| Counter after press | Stick | Move | Notes |
|---|---|---|---|
| 1-3 | forward | CutF (thrust) | |
| 1-3 | right | CutR | |
| 1-3 | neutral, locked-on | CutA (vertical) | |
| 1-3 | neutral free, or left/back | CutL | |
| 4 (no hits landed) | right or forward | CutEA finisher | counter -> 0 |
| 4 | left/back/neutral | CutEB finisher | counter -> 0 |
| 5 (a hit landed on 2nd cut) | forward | ExMJ right-flip (aerial somersault slash) | |
| 5 | right | Kesa (diagonal) | |
| 5 | other | ExA | |
| 6 (hit on 3rd cut, or chain from 5) | forward | Spin attack (from combo, keeps "held" flag so it can chain to charge) | counter -> 0 |
| 6 | neutral | ExB (big finisher) | counter -> 0 |
| 6 | right / left | ExMJ right / left (finisher version, atp 2/4) | counter -> 0 |

**Input buffer**: pressing B at any time during a cut sets `m34C5` (nonzero = buffered) (e.g. sword.inc:625-627). The next cut fires once the current one passes its *cancel frame* (`checkNextMode(1)` path, sword.inc:605-614; buffered press consumed at main.cpp:4180-4182). Buffer cleared on any state change (`commonProcInit`, main.cpp:5795). CONFIRMED.

**Hold-B to charge**: if B is held from the start of a cut (`daPyFlg0_UNK4`, sword.inc:592-596), when the cut ends the player goes into spin-charge (main.cpp:4174-4176). CONFIRMED.

**Stick-spin shortcut**: rotating the stick in one direction accumulates angle in `m3578` (per-frame stick delta must be between 1748 (~9.6 deg) and 27379 (~150 deg); 4 f grace before reset). When > 0xF800 (~349 deg), a B press does an instant spin attack (main.cpp:10572-10588, 4177-4178; CutTurnR table P line 259). CONFIRMED.

### 2.3 Per-cut frame data
Field mapping derived from the proc code (sword.inc lines given). "Cancel" = earliest point a buffered input/movement takes over. Lunge = forward speed applied at the lunge frame: `|speedF| * mul + add`, then decays each frame by `cLib_addCalc(speed, 0, scale, maxStep, minStep)`. Lunge distance computed by simulating that decay (INFERRED distance: assumes position advances by the decayed speed each frame).

| Move | rate | anim start->end | Total | Cancel | Hit window (game f) | Lunge (stand / running 17 u/f) | Evidence | Status |
|---|---|---|---|---|---|---|---|---|
| CutA (vertical) | 1.2 | 4->19 | 12.5 f (0.42 s) | >16 -> 10 f | anim 5-11 -> 0.8-5.8 f | 10 u/f at f1.7; ~15 u / ~29 u | D/:27; sword.inc:559-656 | CONFIRMED (dist INFERRED) |
| CutF (thrust) | 1.2 | 4->19 | 12.5 f | >17 -> 10.8 f | 5-12 -> 0.8-6.7 f | 8 u/f, slow decay (max step 0.95); ~30 u / ~63 u | D/:31; sword.inc:661-760 | CONFIRMED |
| CutR | 1.2 | 4->19 | 12.5 f | >16 -> 10 f | 6-12 -> 1.7-6.7 f | 1 u/f; ~0 / ~8 u | D/:35; sword.inc:763-861 | CONFIRMED |
| CutL | 1.2 | 4->18 | 11.7 f | >16 -> 10 f | 5-10 -> 0.8-5 f | 1 u/f; ~0 / ~8 u | D/:39; sword.inc:864-960 | CONFIRMED |
| CutEA (finisher) | 1.0 | 4->19 | 15 f (0.5 s), no early cancel | - | 5-11 -> 1-7 f | 15 u/f, step 4.0; ~22 u / ~35 u | D/:43; sword.inc:963-1045 | CONFIRMED |
| CutEB (finisher) | 0.9 | 4->19 | 16.7 f | - | 5-11 -> 1.1-7.8 f | 7 u/f, step 1.5; ~13 / ~31 u | D/:47; sword.inc:1047-1126 | CONFIRMED |
| CutExA | 1.1 | 4->21 | 15.5 f | >18 -> 12.7 f | 12-18 -> 7.3-12.7 f | none (no lunge code) | D/:51; sword.inc:1128-1219 | CONFIRMED |
| CutExB (big finisher) | 0.9 | 5->36 | 34.4 f (1.15 s) | - | 14-20 -> 10-16.7 f | - | D/:55; sword.inc:1221-1308 | CONFIRMED |
| CutKesa (diagonal) | 1.3 | 4->49 | 34.6 f | >32 -> 21.5 f | 22-26 -> 13.8-16.9 f | - | D/:63; sword.inc:2148-2238 | CONFIRMED |
| CutExMJ (somersault) | 0.9 | 0->6 then airborne | ~6.7 f + air time | lands -> land state | from anim f3 (right) / f1 (left) until landing anim | speedF 7.5, jump vy 29, gravity -5 rising, -1.7 once falling | D/:59; sword.inc:2034-2146 | CONFIRMED |
| Cut reverse (blade bounced off shield/wall) | 0.5 | 2->18 | 32 f | >11 -> 18 f | - | knocked back 12 u/f, facing reversed | D/:92 (cut_c1 0x2C/0x30/0x6/0x34); sword.inc:1815-1870; trigger sword.inc:470-555 | CONFIRMED |

Bounce rule: if any blade capsule reports `AtShieldHit`, or a line from chest to sword tip crosses a non-floor wall during the swing, the cut is cancelled into "cut reverse", with rumble, sparks/wood-chips by material, and a **noise event** (`dKy_Sound_set(pos, 100, ...)`) that enemies can hear (sword.inc:470-555). CONFIRMED.

### 2.4 Spin attack, charge, Hurricane Spin
| Parameter | Value | Meaning | Evidence | Status |
|---|---|---|---|---|
| Charge-up anim | rate 0.8, frame 1->9 | **10 f (0.33 s)** of holding B before the charged walk; release earlier = cancel | D/:73 (cutTurnR 0xC/0x10/0x4); sword.inc:1662-1685 | CONFIRMED |
| Charged walk speed | target = 3.5 x stick (mMove 0x14) | very slow strafe while charged (normal run max 17) | sword.inc:1745-1770 | CONFIRMED |
| Release -> spin | `procCutTurn_init(FALSE)` | releasing B any time after charge-up = spin | sword.inc:1805-1811 | CONFIRMED |
| Spin anim | rate 1.2, start 2 (released charge) or 5 (combo/stick), end 21, +1 f hold | 15.8 f (0.53 s) / 13.3 f | D/:67; sword.inc:1310-1335, 1450-1475 | CONFIRMED |
| Spin hit window | anim 3 -> 18.5 | 0.8-13.75 f after release | cutTurn 0x30/0x34; sword.inc:1487-1496 | CONFIRMED |
| Spin radius | Hero 180 (0x40), Master 230 (0x44); cylinder starts at r/2 and grows at 18 u/f | sweeping ring that expands | sword.inc:1340-1360, 1405, 1495 | CONFIRMED |
| Enemy-weapon spin radius | stick 180, machete 200, mace 250, Darknut sword 270, Moblin spear 360 | Link spinning with picked-up enemy weapons | sword.inc:1380-1392; D/:67 | CONFIRMED |
| Hurricane Spin gate | event flag 0x0B20 (or tmp flag 0x0402) + magic >= 2 | learned technique | sword.inc:1695-1708 | CONFIRMED (flag meaning INFERRED) |
| Hurricane charge time | 47 f (1.57 s) after charge-up while holding B | then a status/flash fires; releasing at 0 does Hurricane | sword.inc:1706, 1727-1733, 1805-1806 | CONFIRMED |
| Hurricane cost | -2 magic | | sword.inc:1521 | CONFIRMED |
| Hurricane duration | 90 f (3 s) spinning (cutRoll 0x2) | at speed 30 u/f (0x14), yaw 14000/frame (~77 deg/f), steerable with stick | sword.inc:1590-1610; D/:77 | CONFIRMED |
| Hurricane radius | 180 / 230 | | cutRoll 0x20/0x24 | CONFIRMED |
| Hurricane wind-down | speed decays (addCalc 0.1, 2.5, 1.0) | | sword.inc:1611 | CONFIRMED |
| Dizzy after Hurricane | 60 f (2 s) "piyo" stars, no input | **built-in punishment** | cutRoll 0x6; sword.inc:1630-1660 | CONFIRMED |
| Wall during Hurricane | crash into wall -> FrontRollCrash | | sword.inc:1565-1580 | CONFIRMED |

### 2.5 Jump attack and aerial slash
| Parameter | Ground jump attack (A while locked-on) | Aerial slash (B during side-hop / ledge jump / fall) | Evidence | Status |
|---|---|---|---|---|
| Trigger | do-status `UNK43` shown on A when locked-on with sword and not guarding | `checkJumpCutFromButton` in procSideStep/procAutoJump/procFall | main.cpp:2195-2203, 4161-4163, 3996-4001, 6311, 7089, 7328 | CONFIRMED |
| Anim | rate 0.74, frame 2->15, morf 1 | rate 0.8, frame 1->15, morf 5 | D/:81; sword.inc:1872-1900 | CONFIRMED |
| Launch | speedF 18, vy 27, gravity -3 | speedF 9, vy 18, gravity -3 | same | CONFIRMED |
| Air time (flat) | 2 x 27/3 = 18 f -> ~324 u travel | 12 f | derived | INFERRED |
| Hit | anim 13-15 in air, and again on landing frame | | sword.inc:1925-1935, 1966-1980 | CONFIRMED |
| Landing | rate 1.1, frame 1->14, cancel >12 (10 f), +2 f | | sword.inc:1942-2032 | CONFIRMED |
| Total | ~28 f (0.93 s) | | derived | INFERRED |
| Bonk | if blade hits a shield/wall mid-air, Link flips facing and bounces back at 27 u/f | | sword.inc:1919-1922 | CONFIRMED |
| Spin from landing | stick-spin accumulated >0xF800 at landing -> instant spin | | sword.inc:2018-2031 | CONFIRMED |

### 2.6 Parry / counterattack ("battle", S/d_a_player_battle.inc)
How enemies signal it: every enemy (`fopEn_enemy_c`) publishes, each frame, `BtStartFrame`, `BtEndFrame`, `BtNowFrame`, `BtMaxDis`, `BtAttackType` (include/f_op/f_op_actor.h:326-357). Attack types: 0 none, 1 **jump parry** (vault over), 2 **roll parry** (roll behind), 3 vertical-jump parry, 4 Ganondorf finisher.

| Rule | Value | Evidence | Status |
|---|---|---|---|
| Prompt shown (A button becomes "parry") when: locked-on to an enemy with battle attention type, sword equipped, not guarding, not cursed, enemy type != 0, `BtStart - 1.5 <= BtNow < BtEnd`, XZ distance < BtMaxDis | lead time `mBattle.field_0x4 = 1.5` frames | battle.inc:18-53; D/:153 | CONFIRMED |
| Press A to execute: requires `BtStart <= BtNow` (so the 1.5 f lead is display-only) | | battle.inc:56-78 | CONFIRMED |
| Where it is evaluated | in neutral/lock-on states via A-button status (`setSpecialBattle(0)`) | main.cpp:2269, 4243 | CONFIRMED |
| During your own sword swings | only in stage "GTower" (final boss) - elsewhere you cannot parry mid-combo | battle.inc:19-21 | CONFIRMED |
| Feedback | sword glows green ("chance mode"), rumble shock, light-saber particle; blur colour changes | sword.inc:184-224, 287-297 | CONFIRMED |
| Jump parry (type 1) | ballistic arc computed so Link lands on the far side of the enemy at `enemy.pos - bodyR * facing`; gravity -5; min height 30; then aerial downward slash (Extra-Finish atp 2/4, wide r50) | battle.inc:80-215; D/:131 | CONFIRMED |
| Roll parry (type 2) | Link orbits the enemy 180 deg (angular step up to 1700/frame, min 30), then a leaping slash (speedF 20, vy 40, gravity -4 then -3.5) at the enemy's back | battle.inc:235-357; D/:136 | CONFIRMED |
| Parry hit sound/hit-stop | uses finisher class (big hit, 4 f pause; 6 f on kill) | d_cc_uty.cpp:126-131, 226-265 | CONFIRMED |

Enemy windows found (frames are the enemy's own `BtNowFrame` clock):

| Enemy / attack | Window | Type | Max dist | Evidence | Status |
|---|---|---|---|---|---|
| Bokoblin weapon swing | 12 -> 25 (accumulated anim frames) | roll (2) | 400 | S/d_a_bk.cpp:2230-2245; H/d_a_bk.h:225 (m014) | CONFIRMED |
| Bokoblin jump attack | 0 -> 10 | roll (2) | 400 | d_a_bk.cpp:2238-2242 | CONFIRMED |
| Moblin thrust/overhead/spin | two windows per attack, driven by a timer from attack start: open at T1 for D1 frames, re-open at T2 for D2 frames (thrust-type 1: 8 for 12 f, 34 for 25 f; type 2: 16 for 12, 45 for 30; punch type 5: 8 for 12, 40 for 25) | roll for type 1, jump for 2 and 5 | 650 | S/d_a_mo2.cpp:1264-1285, 3650-3668; H/d_a_mo2.h:274-286 | CONFIRMED |
| Darknut vertical slash | anim 0 -> 25 | roll (2) | 500 | S/d_a_tn.cpp:1527-1570; H/d_a_tn.h:230 | CONFIRMED |
| Darknut horizontal slash | anim 0 -> 25 | jump (1) | 500 | same | CONFIRMED |

Note the Moblin pattern: a window during the wind-up AND a second, longer one during the recovery - you can counter either the telegraph or the follow-through.

### 2.7 Shield / guarding
| Parameter | Value | Meaning | Evidence | Status |
|---|---|---|---|---|
| Guard input | held R (`spActionButton`) while locked-on, shield equipped, `checkGuardAccept` | raises shield as an upper-body overlay (can still move) | main.cpp:4321-4345, 5680-5690 | CONFIRMED |
| Crouch-defense | separate full-body state `CROUCH_DEFENSE` | | main.cpp:1038-1040, 6358 | CONFIRMED |
| Block arc | +-90 deg of body facing | | section 1 | CONFIRMED |
| Unblockable | attacks with Spl >= 8 | | main.cpp:10873-10877 | CONFIRMED |
| Normal block reaction | guard-slip: anim end 11, rate 0.85; pushback speed = 0.02 x hitVecXZ + 7.5, decays (0.5, 1.125, 0.3) | small slide, no damage | main.cpp:8159-8205; D/:175 | CONFIRMED |
| Heavy block (Spl 5/6/7) | pushback 0.02 x v + 52 (large), decays (4.9, 3.0, 12.5); **20% chance to be knocked over** | Moblin/Darknut power hits shove you even through the shield | main.cpp:8174-8186; D/:179 | CONFIRMED |
| Enemy recoil on block | Bokoblin/Darknut play their swing anim backwards (`setPlaySpeed(-1)`); Bokoblin then 50% chance to stagger into "lost" state for 100 f | | d_a_bk.cpp:2250-2266; d_a_tn.cpp:1573-1582 | CONFIRMED |
| Moblin vs guarding player | 50% chance to choose the "hazushi" guard-knocking move (atp 0, frames 9-16) | anti-turtle | d_a_mo2.cpp:1196-1203 | CONFIRMED |
| Magic Armor / Tinkle shield | `checkNoDamageMode` -> no life loss, special SFX | | main.cpp:4961-4977; H/d_a_player_main.h:1830 | CONFIRMED |

### 2.8 Taking damage, knockback, invincibility, death
| Parameter | Value | Meaning | Evidence | Status |
|---|---|---|---|---|
| Damage amount | atp of the hitting collider (sum per frame), in quarter hearts; bombs always 1 to the player; damage floors/walls 1 | | main.cpp:5103-5112 | CONFIRMED |
| Light stagger (procDamage) | anim rate 0.6, 0->9 = **15 f (0.5 s)**; direction-specific anims (front/back/left/right); body tilt up to 8000 (~44 deg) | | main.cpp:7445-7542; D/:189 | CONFIRMED |
| Stagger knockback | speed = 0.05 x hitVecXZ + 13, decays addCalc(0.5, 1.2, 0.25) | | main.cpp:7489-7490, 7533 | CONFIRMED |
| I-frames after stagger | `mDamageWaitTimer = 30` f (1 s); only counts down when not in damage mode | total protection ~ stagger + 30 f | main.cpp:7450, 5037-5046; D/:214 (dam_c1 0x0) | CONFIRMED (countdown gating INFERRED from flag name) |
| "Dash damage" | if running at >= 90% max speed and the hit would not kill: no stagger, just an upper-body flinch, 20 f i-frames | keeps momentum | main.cpp:4980-5004 (checkNormalDamage / setDashDamage); dam_c1 0x2 | CONFIRMED |
| Large damage / knock-down | Spl 1, 6, 9 or while airborne -> fly back; Spl 2, 7, 10 -> other heavy variant; laDamage/huDamage tables | | main.cpp:5212-5219, 7570-7720 | CONFIRMED (anim specifics UNKNOWN) |
| Held enemy weapon | dropped when hit | | main.cpp:5185-5187 | CONFIRMED |
| Fall damage | drop >= 2000 u -> 1 quarter; >= 6000 u -> 2 quarters (+ 30 f i-frames) | | sword.inc:1944-1955; fall_c1 0x10=60, 0x14=20 | CONFIRMED |
| Death | life == 0 and not in damage state: if a Fairy bottle exists -> fairy revive, bottle emptied; else dead state on ground/ship/water, otherwise fall first | | main.cpp:5514-5531 | CONFIRMED |
| Hit-stop on player taking damage | none found in player code (only rumble `StartShock(4,...)`) | | main.cpp:7524-7526 | INFERRED |

---

## 3. Items (brief)

| Item | Param | Value | Evidence | Status |
|---|---|---|---|---|
| Bomb | fuse | **150 f (5.0 s)** | S/d_a_bomb3.inc:1415 | CONFIRMED |
| Bomb | fuse when it hits something while thrown/lit | cut to 30 f (1 s), anim jumps to frame 105 | bomb3.inc:268-278, 384-390 | CONFIRMED |
| Bomb | blast | sphere radius **200** u, atp 4 (enemies), 1 to player, Spl 1 (big), hits all groups | bomb3.inc:846-849, 1355-1380; main.cpp:5109-5111 | CONFIRMED |
| Bomb | physics | gravity -2.9, max fall -100, body radius 30 | bomb3.inc:1405-1414 | CONFIRMED |
| Bomb | noise | explosion emits sound event strength 0xFF (enemies hear) | bomb3.inc:864 | CONFIRMED |
| Arrow | atp | normal 2, fire 4, ice 4, light 0xFF (instakill); Zelda's arrows 4 | S/d_a_arrow.cpp:227-256 | CONFIRMED |
| Arrow | flight | 200 u/f straight; after 25000 u it starts dropping (gravity 2, max fall 100) | d_a_arrow.cpp:270-272, 846-851 | CONFIRMED |
| Boomerang | atp / speed / range | atp 1 (stuns, hit mark "stars"), speed 60 u/f, max range 2500 (5000 at sea/Ganon) | S/d_a_boomerang.cpp:325-335, 487, 761-765 | CONFIRMED |
| Hookshot | atp / range | atp 1 (0 vs hookable/carryable enemies, which get pulled), range 1500 | S/d_a_hookshot.cpp:177-179, 231, 491; d_cc_uty.cpp:209-213 | CONFIRMED |
| Grappling hook | on enemy | steals an item instead of damage (`stealItemLeft`) | d_cc_uty.cpp:215-220 | CONFIRMED; physics UNKNOWN |
| Ice arrow | on Bokoblin | frozen 300 f (10 s) | d_a_bk.cpp:3587-3591 | CONFIRMED |
| Fire | on Bokoblin | burns 100 f | d_a_bk.cpp:3604-3607 | CONFIRMED |

---

## 4. Enemy AI - shared framework
- All enemies derive from `fopEn_enemy_c` and embed a shared `damagereaction` struct (`dr`) that holds `mAction` (state) and `mMode` (sub-step), ragdoll-ish knock-back physics, invincibility timer. AI is a `switch(mAction)` each frame with per-state `switch(mMode)` (e.g. S/d_a_bk.cpp:3321-3440). CONFIRMED.
- Timers `m0300[0..4]` (Bokoblin) / `mCountDownTimers[]` (Darknut) count down each frame (INFERRED from use).
- **Sight** = all three: XZ distance < range, vertical diff < limit, and (angle from facing < cone) OR (point inside a box in front: |x| < W, |y| < H, back limit < z < front limit); plus a line-of-sight ray from eye to player+75 that must not hit geometry (d_a_bk.cpp:856-922). CONFIRMED.
- **Hiding**: if Link is standing still while wearing a barrel/box (`checkGrabWear`), Bokoblins and Darknuts treat him as unseen (d_a_bk.cpp:866-868; d_a_tn.cpp:1989). CONFIRMED.
- **Hearing**: `fopAcM_otoCheck(actor, 1000)` - the most recent world noise event (`dKy_Sound_set`) within 1000 u that the enemy didn't make itself (src/f_op/f_op_actor_mng.cpp:1393-1402). Sources include sword clanks (strength 100), enemy hits (100), bombs (255). CONFIRMED.

---

## 5. Bokoblin (`S/d_a_bk.cpp`, HIO defaults `H/d_a_bk.h:147-225`)

### 5.1 Stats
| Parameter | Value | Meaning | Evidence | Status |
|---|---|---|---|---|
| HP | 5 (plain) / 7 (param bit 0x20 "guard" variant) | Hero's Sword normal cut = 5 hits | d_a_bk.cpp:5103-5107, 4757 | CONFIRMED |
| Hit cooldown | 5 f between accepted hits | | d_a_bk.cpp:3564-3567 | CONFIRMED |
| Spawn invincibility | 5 f | | d_a_bk.cpp:5101 | CONFIRMED |
| Attack atp | weapon swing 1, jump attack 2 (Spl 1 = knocks Link down), unarmed kick 1 | `bk_attack_AP = {1,2,1}`, `bk_at_kind` | d_a_bk.cpp:37-40 | CONFIRMED |
| Weapon hit sphere | r 60 (kick r 25) | | d_a_bk.cpp:1722, 1756 | CONFIRMED |
| Walk / run / armed-run / weapon-fetch run | 45 / 70 / 90 / 90 u/f (m054/m058/m068/m05C) | | H/d_a_bk.h:165-170; d_a_bk.cpp:1805-1812, 2807 | CONFIRMED |
| Strafe / back-step speed | 20 u/f (m060, m064) | | d_a_bk.cpp:1919, 1946, 1968 | CONFIRMED |

### 5.2 Perception
| Parameter | Value | Evidence | Status |
|---|---|---|---|
| Notice range (idle) | 500 u (or spawn-param x 10) | d_a_bk.cpp:1393-1400 | CONFIRMED |
| Sight cone | +-0x6590 (~143 deg) around head/body yaw -> only ~74 deg blind spot behind | H/d_a_bk.h:161; d_a_bk.cpp:902-911 | CONFIRMED (head yaw INFERRED) |
| Sight box | |x| < 500, |y| < 300, -125 < z < 500 | m03C/m040/m048/m044 | CONFIRMED |
| Vertical limit | 300 | m038; d_a_bk.cpp:896 | CONFIRMED |
| Hearing | 1000 u -> "look around" 45-55 f | d_a_bk.cpp:1211, 1384-1387 | CONFIRMED |
| Lose-interest distance | > 400 + 75 = 475 u from player (m02C) | d_a_bk.cpp:1990-1994 | CONFIRMED |
| Leash (some types) | return home if > 750 u (or param x 15) from home | d_a_bk.cpp:3437-3458 | CONFIRMED |
| Weapon search | scans expanding rings 50 -> 1500 u for unheld sticks/machetes (not Moblin spears), cone +-0x1800 (~34 deg) or sight box | d_a_bk.cpp:684-739 | CONFIRMED |
| Bomb awareness | sees a bomb -> flee state (`b_nige`) | d_a_bk.cpp:1415-1418, 2087-2090 | CONFIRMED |

### 5.3 State machine (plain language)
1. **Patrol / stand / sleep** (`jyunkai`, `stand`, `stand2`): idles at home; every 200-500 f stretches; every 3rd stretch falls asleep for 300-600 f (m104/m106/m108/m10A) (d_a_bk.cpp:1240-1290). Hearing a noise -> startled look-around.
2. **Spots player** -> plays "surprise" (BIKKURI) anim + "found Link" shout, **30 f (1 s) freeze** before chasing (d_a_bk.cpp:1401-1411, 1301-1310). Strong telegraph.
3. **Unarmed and sees a weapon** -> `wepon_search`: "found weapon" anim (20 f if < 900 u, else 200 f), runs to it at 90 u/f, pick-up anim 29 f; gives up after 300 f (m08E) (d_a_bk.cpp:2739-2830).
4. **fight_run** (approach / circle): runs at player; inside 400 u (m02C) switches to circling. Every 20-40 f re-decides: 30% pause (20-40 f), else **mirrors the player's stick X** to strafe sideways (it literally reads `CPad_GET_STICK_POS_X`), else steps in/out to hold ~240 u (m030) (d_a_bk.cpp:1777-1985). CONFIRMED (stick read at d_a_bk.cpp:1779, 1903-1915).
   - Attack roll: while within 240 +- 62.5 u, every **35 f (1.17 s)** (m078) there is a **50%** (m07C) chance to attack (d_a_bk.cpp:1996-2004).
   - Very close (< 177.5 u) and in view for 25 f -> 50% chance to **shove** Link (`oshi`) (d_a_bk.cpp:2062-2077).
   - Jumps over low walls (vy 100) and hop-runs when armed (vy 65-75).
5. **Learned defence** (armed): if Link swings while locked onto it and that *cut type has hit this Bokoblin before* (bitmask learned on every hit, d_a_bk.cpp:3627), and Link is facing it: guard variant blocks 50% (or always if debug flag) for 15 f (30 f vs jump attack) using its lid/shield (r 60) then 50/50 attack or keep circling; otherwise it **backflips** (speed -60, vy 80) and immediately follows with a **jump attack** (speedF 80, vy 115) (d_a_bk.cpp:1997-2040, 2153-2168, 2447-2474). Also dodges incoming fast projectiles (speed > 10, within speed x 10 u).
6. **fight** (attack): anim chain of 3 parts (ready at 1.2x, swing, recover). Tracks Link's angle for the first **10 accumulated frames** (m09C) then commits (d_a_bk.cpp:2223-2227). Weapon live frames 23-26 (overhead) / 3-9 (jump) / 0-20 (kick). Parry window 12-25. After the attack: 80% resume circling, 20% attack again; if Link out of view -> search.
7. **Hit reactions** (`damage_check`, d_a_bk.cpp:3633-3760): player sword hits are classed by direction and weight - big hit/finisher or kill -> class 1 (knock-back speed 26, knock-down); hit while its back is to Link (>90 deg) -> class 3 (reaction flag 0x40); front hit on the small sphere collider -> class 4 (flinch, speed 23); front hit on the body cylinder -> class 5, plays the "AOMUKE" (reel backwards) anim; parry jump-slash -> class 2. Damage SFX: small/large/fainted shouts by tier. Exact visual of each class: INFERRED from anim names only. Friendly fire: if its swing hit another Bokoblin it turns to look at it (`aite_miru`) (d_a_bk.cpp:2262-2268, 2309-2312).
8. **Lost player** (`p_lost`), **flee from bomb** (`b_nige`), **recover/get up** (`hukki`), environmental deaths (lava/water `yogan_fail`, `water_fail`).

### 5.4 Derived attack timeline (overhead swing)
| Event | Frame (enemy accumulated anim frames) | s | Status |
|---|---|---|---|
| "Kamae" (ready) shout, track player | 0-10 | 0-0.33 | CONFIRMED |
| Parry prompt available | 10.5-25 | 0.35-0.83 | CONFIRMED |
| Commit (stops turning) | 10 | 0.33 | CONFIRMED |
| Blade active | 23-26 | 0.77-0.87 | CONFIRMED (first anim plays at 1.2x so real time slightly shorter: INFERRED) |

---

## 6. Moblin (`S/d_a_mo2.cpp`, HIO `H/d_a_mo2.h:182-286`)
| Parameter | Value | Evidence | Status |
|---|---|---|---|
| HP | 10 | d_a_mo2.cpp:4172-4173 | CONFIRMED |
| Notice range / cone / vertical | 1250 u / +-0x31C4 (~70 deg) / 400; box 500 x 130 x (-125..500) | H/d_a_mo2.h:197-205; d_a_mo2.cpp:1451-1456, 1015-1033 | CONFIRMED |
| Hearing | 1000 u | d_a_mo2.cpp:1451 | CONFIRMED |
| Approach / attack distances | 575 (m030) / 375 (m034) | d_a_mo2.cpp:1545, 1557 | CONFIRMED (role INFERRED) |
| Spear hit sphere | r 100 (punch r 50) | d_a_mo2.cpp:1196, 1244 | CONFIRMED |
| Attack selection (armed, player in front) | thrust 40% (m07C) / overhead 30% (m080) / spin 30% | d_a_mo2.cpp:1205-1229 | CONFIRMED |

| Attack | atp | Spl | Live frames | Tracking frames | Evidence |
|---|---|---|---|---|---|
| Tsuki (thrust) | 1 | 0 | 17-27 | 10 | d_a_mo2.cpp:59-63, 1215-1220 |
| Tate (overhead) | 2 | 6 (heavy) | 26-34/36 | 59 | 1208-1226 |
| Kaiten (spin) | **4** | 7 (heavy, knocks through guard) | 36-52 | 75 | 1203-1207 |
| Hazushi (guard breaker, when Link guards, 50%) | 0 | 0 | 9-16 | 0 | 1196-1203 |
| Jab (unarmed) | 1 | 0 | 3-8 | 0 | 1243-1249 |
| Big punch (unarmed) | 2 | 7 | 32-39 | 0 | 1250-1255 |

Behaviour notes: long tracking periods (59-75 f) on the heavy moves make them read as slow, telegraphed swings that still follow you; heavy Spl means blocking still shoves you 50+ u with a 20% fall chance (section 2.7). Moblins drop their spear on some hits (50%, always on death or big hits) (d_a_mo2.cpp:3514). Moblin-on-enemy damage capped at 2 (d_cc_uty.cpp:163-167).

---

## 7. Darknut (`S/d_a_tn.cpp`, HIO `H/d_a_tn.h:169-231`)
| Parameter | Value | Evidence | Status |
|---|---|---|---|
| Equipment bits | body armour 1, helmet 2, shield 4 | H/d_a_tn.h:63-66 | CONFIRMED |
| HP ("armour HP" while armoured) | 15, or 30 for the helmeted (elite) type | d_a_tn.cpp:4300-4306 | CONFIRMED |
| Armour broken by damage | health <= 0 while armoured -> armour shatters, health reset to 10 (20 elite), sits stunned | d_a_tn.cpp:2980-2994 | CONFIRMED |
| Armour strap cut | body hit from behind (>90 deg off its facing) while armoured and cape not covering -> armour falls off instantly, 6 f hit-stop, no HP loss | d_a_tn.cpp:2934-2958 | CONFIRMED |
| Helmet | only a parry jump-slash knocks it off; other helmet hits just clank | d_a_tn.cpp:2918-2938 | CONFIRMED |
| Ice arrow on exposed part | frozen 60 f, +4 HP compensation | d_a_tn.cpp:2861-2866 | CONFIRMED |
| Fire | burns 40 f armoured / 100 f unarmoured | d_a_tn.cpp:2908-2913 | CONFIRMED |
| Sight | range 1000 (m028); cone +-23000 (~126 deg) bare-headed, **+-11000 (~60 deg) with helmet** (helmet narrows vision) | d_a_tn.cpp:595-601, 1085; H/d_a_tn.h:182-186 | CONFIRMED |
| Hearing | 1000 u | d_a_tn.cpp:1076 | CONFIRMED |
| Shield block | when Link swings at it (locked-on) or a fast projectile approaches, and it has a shield: **80%** block for 15 f (30 f vs jump attack) | d_a_tn.cpp:1276-1288 | CONFIRMED |
| No armour | instead of blocking, backflips (speed -60, vy 80) | d_a_tn.cpp:1290-1300 | CONFIRMED |

| Attack (m0C48) | atp normal / elite | Live anim frames | Parry | Evidence |
|---|---|---|---|---|
| 0 vertical slash | 2 / 4 | 19-26 | roll, 0-25 | d_a_tn.cpp:1328-1376, 1527-1535 |
| 1 horizontal slash | 2 / 4 | 19-28 armoured, 14-23 unarmoured (faster when armour gone) | jump, 0-25 | same |
| 2 palm strike (unarmed) | 1 / 2 | 7-9 | - | same |
| 3 kick (lunges 50-80 u/f during frames 12-30) | 2 / 4 | 20-24 | - | d_a_tn.cpp:1509-1514 |
| 4 lunge slash (speed during 4-21) | 8 / 12 | 20-26 | - | d_a_tn.cpp:1515 |
| 5 (continuous) | 8 / 12 | 0-1000 | - | |

Key design idea: the Darknut gets *faster and more aggressive as armour comes off* (horizontal slash live window moves 5 f earlier), while armour makes it slow but nearly invulnerable from the front.

---

## 8. Group behaviour (what exists, what doesn't)
- No central "attack token"/director was found in these three actors. Spacing emerges from each enemy's own ring distance (Bokoblin ~240 u) and random 35 f attack rolls, so groups naturally stagger attacks. (Search for a coordinator: none in d_a_bk/d_a_mo2/d_a_tn.) INFERRED.
- Friendly fire is real: enemy weapon hits on other Bokoblins register (`yari_hit_check` records `fpcNm_BK_e`), and the attacker turns to look at the victim (d_a_bk.cpp:2257-2268). CONFIRMED.
- Shared noise system means one fight (sword clanks, hits, bombs) alerts nearby sleepers within 1000 u. CONFIRMED.
- Weapons are world objects (`daBoko_c`): enemies drop them when hit/killed and both enemies and Link can pick them up; Link fights with them using `cutBoko` table and type-specific spin radii. CONFIRMED (sword.inc:1365-1393; main.cpp:4183-4202).

---

## 9. What makes it feel good (design takeaways, all grounded above)
1. **Hit-stop tiers**: 1 f on a normal hit, 4 f on a finisher/big hit, 6 f on a kill, applied as a global pause. Cheap and very effective.
2. **Short, cancelable swings**: basic cuts are ~12.5 f (0.42 s) but can chain at ~10 f; inputs are **buffered for the whole swing**, so mashing B produces a clean rhythm instead of dropped inputs.
3. **Hitting is rewarded with variety**: landing a hit on the 2nd/3rd cut jumps the counter by 2 and unlocks flashier "extra" cuts (flip slash, diagonal, big finisher). Whiffing gives the plain 3+finisher chain.
4. **Directional intent**: stick direction relative to the lock-on target picks thrust/side/vertical; thrusts lunge ~30-60 u, side cuts barely move - you choose between closing distance and holding position.
5. **Every hit-box has a readable life**: blade live for only ~5-7 f of each swing; enemies' live frames are 3-16 f after long, tracking wind-ups (Bokoblin tracks for 10 f then commits; Moblin heavies track 59-75 f).
6. **Telegraphs with sound + pose**: "ready" (kamae) shouts at wind-up, separate "go" shouts at the live frame, "surprise" 1-second freeze when an enemy first spots you.
7. **Parry as a reward window, not a reflex test**: windows are 10-25 f wide (0.33-0.83 s), prompted 1.5 f early on the A button with a green sword glow + rumble, and the counter is an automatic, cinematic vault/roll to the enemy's back with finisher damage.
8. **Blocking has weight**: shields stop damage but heavy attacks still shove you 50+ u and can knock you over (20%); bounced swings recoil you 12 u/f with sparks - you feel the clash.
9. **Damage is forgiving but meaningful**: quarter-heart granularity; 0.5 s stagger + 1 s i-frames; if you're sprinting you only flinch (keeps flow), unless the hit would kill.
10. **Enemies that adapt**: Bokoblins remember which cut types hit them and start blocking/backflipping those; Darknuts block 80% from the front, so players are pushed toward parries, spins and getting behind.
11. **Spin attack is cheap, Hurricane is expensive**: spin needs only ~10 f of charge; Hurricane needs 47 more frames + 2 magic and leaves you dizzy for 2 s.
12. **Readable radii**: spin ring grows from half to full radius over ~5 f, so it visibly "sweeps out".

---

## 10. Unknowns / caveats
- Exact enemy animation lengths (`.bck` assets) are not in the repo, so enemy timelines are in their own anim-frame clocks; real seconds are approximate (INFERRED ~1 anim frame per game frame at speed 1.0).
- `m35FC` (second sword-hitbox scalar), the large-damage animation timings, and grappling-hook swing physics: UNKNOWN.
- Many tuning tables are HIO (debug-tweakable) defaults; release values equal these defaults (they are `const` data in D/ for the player). Enemy HIO constructors are marked "Nonmatching" in the decomp but values are literal constants. INFERRED that they match retail.
- Lunge distances assume position integrates the post-decay speed once per frame (INFERRED).

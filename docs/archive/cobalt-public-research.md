# Phase 1a: Public research on Cobalt (Oxeye Game Studio, 2016)

**Status:** gathered 2026-11-28 from web search excerpts. Direct page fetches of wikipedia, fandom, pcgamingwiki, steamcommunity, oxeyegames.com, cobaltwasd.com and tvtropes were blocked by this session's network policy, so every item must be re-checked against the page itself.

**Labels:**
- **CONFIRMED** means a cited source states it.
- **UNVERIFIED** means a fan or AI-written source, alpha-era material, or sources that conflict.
- **NOT FOUND** means no public source located.

**No game files were analyzed.** The only copy available to the project is the Xbox version. Its files are encrypted, and bypassing that is out of scope, so there are no file, binary or format findings.

## 1. Technology

| Finding | Status | Source |
|---|---|---|
| Release build runs on Autodesk Stingray. Core development and editors still used Oxeye's in-house DaisyMoon. | CONFIRMED | https://www.cobaltwasd.com/press/index.php, https://www.pcgamingwiki.com/wiki/Cobalt |
| Switched from DaisyMoon to Stingray "in order to add online multiplayer". | CONFIRMED | http://www.oxeyegames.com/category/daisymoon/ |
| DaisyMoon began as a modified Irrlicht and became "a full fledged Lua based game engine". | CONFIRMED | http://www.oxeyegames.com/ |
| Per-entity Lua scripts with an `EntityInit()` hook. | UNVERIFIED | https://www.mycompiler.io/view/9FsaaYgSFNV |
| PC DRM: Steam. Config folder `%APPDATA%\Cobalt\`. Steam app ID 357340. | CONFIRMED | PCGamingWiki |
| Released 2 Feb 2016 for Windows, Xbox 360 and Xbox One. Team: Jens Bergensten, Daniel Brynolf, Pontus Hammarberg. | CONFIRMED | MobyGames, Xbox Wire |
| Install layout, asset formats, save path. | NOT FOUND | none |

## 2. Mechanics

### Movement
- You can always jump-kick or double jump, and running first makes it stronger. CONFIRMED, but from the alpha changelog (oxeyegames.com, v123).
- The combat roll is the signature move. It deflects projectiles and lines up headshots. CONFIRMED (Steam store page).
- **Roll-Jump-Hold**, the main speed technique: in the air, press roll, then press jump with the right timing and hold it until you land. CONFIRMED (Steam guide "Mastering Cobalt", id 677864849).
- **Kick-boost:** roll in the air, then kick while your head faces forward. This gives forward boost and keeps momentum. CONFIRMED (same guide).
- **Roll-throws** depend on release timing ("throw back" vs "throw over"). CONFIRMED (same guide).
- Crouch and sneak inputs exist. CONFIRMED.
- Becoming nearly invisible while idle or sneaking. UNVERIFIED (fan wiki).
- Wall jump and wall slide: NOT FOUND. Wall-sticking is mentioned in one review, so it is UNVERIFIED.

### Automatic slow motion
- Trigger: an enemy projectile comes within range. CONFIRMED (PC Gamer).
- Opponents can deny it with sniping, power-ups, blindness or time bombs. CONFIRMED (PC Gamer, 4Players).
- Slow-mo also plays when you hit a grenade and on repeated bullet deflects. CONFIRMED (v124 alpha changelog).
- Bots use it heavily. UNVERIFIED (TV Tropes).
- Duration, slowdown factor, radius, and whether it applies to one player or everyone in multiplayer: NOT FOUND.

### Deflection
- A rolling body has three zones: the head reflects, the feet are a weak spot, and the rest deflects. This was added to stop roll-spam. CONFIRMED (Oxeye blog, "This week in Cobalt #7").
- Starting a roll just as a bullet hits gives a **reflect** (sent back to the shooter, no push, no slowdown) instead of a deflect. CONFIRMED (v121 changelog).
- Railgun: the alpha made it deflectable with partial penetration, but the fan wiki says it cannot be deflected. Release behaviour is UNVERIFIED.
- Melee ("Slugger") weapons can counter deflects. CONFIRMED (v123).
- Timing windows: NOT FOUND.

### Arsenal
- More than 37 ranged weapons, 33 melee weapons and 6 hand shields. CONFIRMED (Steam store page).
- Named examples: Plasma Pistol, Rail Gun, Rail Cannon, Grenade Gun, Gyrojet Gun, Guard Laser, Grenade, Thermal Bomb, Force Device, Time Rod, Flashbang. CONFIRMED (fan wiki).
- Flashbang: no damage, stuns for several seconds, can drain a full shield charge. CONFIRMED (fan wiki).
- Throws charge while held. UNVERIFIED (archive wiki).
- Shield belt: invulnerable to most attacks until it absorbs a set amount of damage, then recharges using a battery. In Survival it is paid for with "Volts". CONFIRMED (fan wiki).
- Headshots exist. CONFIRMED.
- Health, regeneration, knockback numbers and respawn rules: NOT FOUND.

## 3. Enemies
- Robotic: Air Bomb, Guard, Ninja, Predator, Sentry. They are weak to plasma, Blaster Gun, Energy Baton and Flashbang. CONFIRMED (fan wiki).
- Added after launch: Walker, Spring Bot, Protobot. CONFIRMED (Steam patch notes).
- Wildlife and "mushroom folk" are the first encounters. CONFIRMED (Escapist).
- Enemies you can ride. UNVERIFIED.
- The AI actively roll-deflects. CONFIRMED (v108).
- Behaviour trees: NOT FOUND.

## 4. Modes and multiplayer
- Up to 8 players, local or online. "6 multiplayer modes on over 80 maps". CONFIRMED (Steam store page).
- Deathmatch, free-for-all or teams. CONFIRMED.
- **Team Strike.** CONFIRMED:
  - players buy one of 6 classes each round;
  - 4v4, one life per round;
  - a dead player can take over a team bot.
- **Plug Slam:** a ball-into-goal mode with sudden death. CONFIRMED.
- Arcade: Challenges (speed, combat or puzzle, with leaderboards) and Survival (waves, upgrading between them). CONFIRMED.
- Story can be played co-op, and bots are available locally. CONFIRMED.
- Local play uses one shared screen that stretches and zooms, and teleports a player who falls behind. UNVERIFIED (alpha-era).
- Netcode reputation: NOT FOUND.

## 5. Level editor
- Built-in editor with Steam Workshop uploads (Ctrl+W, "Request workshop ID"). CONFIRMED.
- The online host can switch "Resource Storage" to Workshop. CONFIRMED.
- Sensor and trigger tiles, flags, `onActivatedFlags` and `trigger_Activate`, which can be combined into AND gates. CONFIRMED (Steam guide 787771000).

## 6. Reception: lessons for the successor
| Observation | Source | Design response |
|---|---|---|
| Slow-mo trigger "felt incredibly unreliable" and did not fire when needed | Windows Central, GameGrin | Make threat detection predictable and readable. Add a manual focus resource. |
| Difficulty spikes and checkpoint problems | Rotorob, GameGrin | Dense checkpoints and difficulty tuned from playtests. |
| "Bad at explaining most things" | GameGrin, Windows Central | Teach one verb at a time in layered tutorials. |
| Campaign has "a lot of waiting, running out of ammo" | Destructoid | Ammo economy kept fluid. Keep the pace moving. |
| Multiplayer has "the right mix of skill and chaos" | Destructoid | Protect this. Multiplayer is the core. |
| "Layers of poor balancing and technical glitches" | IGN 4.5/10 | Data-driven balance and automated tests. |

## 7. Reference footage for measurement (not yet checked)
- https://www.youtube.com/watch?v=QZcct4FJ2xQ (campaign, PC, HD)
- https://www.youtube.com/watch?v=3R_qWZYuqnI (tutorial playthrough)
- https://www.youtube.com/watch?v=LumVsmzA2Ts (alpha v120 tutorial)
- https://www.youtube.com/watch?v=kMKBg8qGQtQ (alpha 116 plus editor)
- https://news.xbox.com/en-us/2016/02/01/conquer-oxeyes-cobalt-helpful-tutorial-videos/
- User-recorded Xbox clips, using the shot list given in chat (preferred).

## 8. Gaps still open
- Slow-mo numbers and multiplayer rules.
- Deflect windows.
- Health and damage model.
- Respawn rules.
- File formats (blocked: Xbox only).
- Netcode.

## 9. CONFIRMED from the in-game tutorial (text read from footage)
Source: tutorial playthrough https://www.youtube.com/watch?v=3R_qWZYuqnI (PC, 720p30). The text was read directly from the frames.

**Controls (PC keyboard defaults):**
- Left and right move.
- Up jumps.
- Holding C or Down auto-aims.
- X attacks: hold to charge, release to throw.
- Y rolls.
- A, S and D are three item slots: Melee, Ranged and Throwables. Tapping a slot again cycles through the items in it.

**Roll:** "Rolling deflects projectiles."

**Double jump is earned by running:** "When running, your feet will start to glow. While your feet glow, you can do a double jump!" Speed unlocks the double jump. It is not always available.

**Punch Jump:** "punch the ground while rolling to fling yourself forward faster". This gives an instant speed boost and extra jump distance.

**Defensive Punch:** "Explosives cannot be deflected by rolling, but you can punch them away from you! Charge the punch up and time it carefully."

**Roll-Aim:** "shooting while rolling can help with aiming". You can fire while rolling, and the roll rotation sweeps the aim.

**Shield Belt:** "When it glows Green it will protect you from one hit, and make you invulnerable for two seconds! Make sure to have batteries!"

**Enemies:**
- "Some have protective gear, like helmets and shields and plating!"
- "Many enemies are weaker from the back!"
- Damage is directional and depends on armor location.

**Loot and shopping loop:** loot gets converted to Volts, which buy, repair and upgrade gear at vending machines.

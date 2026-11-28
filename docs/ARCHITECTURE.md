# God's Rhythm: technical architecture

## Engine and stack
| Choice | Why |
|---|---|
| **Unity 6 LTS** | Sean's choice. Strong PC support, a large asset ecosystem, and C#. |
| **URP** (Universal Render Pipeline) | Best fit for a cel-shaded look. Runs on modest laptops while still giving modern lighting, shadows, bloom and SSAO. HDRP would cost far more performance and work against a toon style. |
| **Input System package** (falls back to the legacy Input Manager) | Keyboard, mouse and gamepad, with either Active Input Handling setting. |
| **Game code as a local UPM package** (`unity-package/`) | The repo stays the single source of truth. Unity loads it with "Install package from disk", so a `git pull` updates the game. |

## Layers
```
┌──────────────────────────────────────────────────────────────┐
│ Editor (GodsRhythm.Editor)                                    │
│   PrototypeSceneBuilder: one-click playable island            │
├──────────────────────────────────────────────────────────────┤
│ Game layer (GodsRhythm.Game): MonoBehaviours, Unity-specific  │
│   Player: PlayerController, PlayerVisual, SwordController     │
│   Camera: ThirdPersonCamera                                   │
│   Music: GameSession, HelixController, HelixVisual            │
│   World: OceanSystem, WindSystem, SongZone, SongStone,        │
│          SongPlant, IslandGenerator                           │
│   Boat:  BoatController                                       │
│   Combat: SilentHusk, LockOnTarget                            │
│   UI/Audio: HUD, Billboard, GameAudio, GameInput              │
├──────────────────────────────────────────────────────────────┤
│ Core (GodsRhythm.Core): pure C#, no Unity references          │
│   Locomotion: PlayerMotor, LocomotionTuning, InputBuffer      │
│   Music: Base/Codon/Song, SongBook, BeatClock, BeatJudge      │
│   Sailing: SailModel   Ocean: GerstnerWaves                   │
│   Combat: Health, ComboChain, ParryWindow                     │
│   World: SongOfPlace                                          │
├──────────────────────────────────────────────────────────────┤
│ Shaders (HLSL, URP 17)                                        │
│   Toon (+outline pass), Ocean, SkyGradient, HelixGlow         │
│   Shared: GodsRhythmWaves.hlsl, GodsRhythmCommon.hlsl         │
└──────────────────────────────────────────────────────────────┘
```

**Why split out Core?**
- All the rules that decide how the game *feels* are plain C#: speeds, timings, songs, sailing, combat.
- That code is unit-tested outside Unity (`tests/`, 53 tests). Tuning changes can be checked in seconds, and the numbers can be compared against the reference baseline.
- The Game layer only gathers input and collision information, then applies the results.

## Key data flows
- **Player movement:**
  1. `GameInput` reads the input.
  2. `ThirdPersonCamera.CameraRelative` turns it into a world direction.
  3. `PlayerController` probes the world: ground, wall ahead, ledge top, deep water.
  4. `PlayerMotor.Step` runs at a fixed 60 Hz and returns a velocity.
  5. `CharacterController.Move` applies it.
  - Motor events (jumped, landed, ledge started) trigger visuals, sound and climb animations.
- **Waves:**
  - `OceanSystem` pushes the four wave settings into shader globals (`_GR_Wave0..3`, `_GR_WaveTime`, …) every frame.
  - Boats, the swimming player and the camera call `OceanSystem.HeightAt`, which runs the identical formula on the CPU in `GerstnerWaves`.
  - The two must stay in sync. See `unity-package/Shaders/README.md`.
- **Songs:**
  1. `HelixController` plays a note through `GameAudio` (synthesised), grades it against the `BeatClock` (driven by `AudioSettings.dspTime`), and feeds it to the `SongBook`.
  2. A finished song raises `GameSession.SongPlayed(song, position, facing)`.
  3. World objects subscribe: `SongPlant` grows; `WindSystem` turns through a built-in effect.
  4. `SongStone`s hear each note directly, for answer puzzles that use the complementary strand.
- **Colour and silence:**
  - Each `SongZone` holds a `SongOfPlace` (0 means silent, 1 means restored).
  - The zone the player is in drives the global shader float `_GR_Silence`, which desaturates the world, and the ambient music volume.
  - Restoring stones and freeing husks raises the zone's song.
- **Combat:**
  - `SwordController` runs a `ComboChain`. Presses are buffered for the whole swing, swings on the beat deal bonus damage, and there is hit-stop on contact.
  - It overlaps a sphere to find `IHittable` targets.
  - `SilentHusk` follows the reference grunt pattern (notice, circle, roll to attack, telegraphed parry window) and is *freed* rather than destroyed.

## Tuning baseline vs God's Rhythm changes
The reference numbers come from `docs/reference/wind-waker/`, converted at 30 fps with 1 unit = 1 cm. Changes made on purpose are marked `GR:` in the code.

| System | Reference | God's Rhythm |
|---|---|---|
| Run | 5.1 m/s, top speed in 0.17 s | same |
| Analog | quadratic, start threshold 0.5 | quadratic, start threshold 0.3 |
| Jump | automatic off ledges only | automatic kept, plus a manual jump with variable height, coyote time and a 0.15 s input buffer |
| Skid | 0.6 s | 0.35 s (snappier on PC) |
| Fall speed | effectively uncapped | capped at 40 m/s for camera readability |
| Air control | none on auto-jump | light steering |
| Combat | combo buffer, hit-stop 1/4/6 frames | same, plus beat bonus damage and a wider parry window on the beat |
| Sailing | wind-angle table, surge, hops | same model; wind strength comes from the Song of Breath |

## Verifying without Unity
- `dotnet test tests/GodsRhythm.Core.Tests`: unit tests for the core.
- `dotnet build tools/unity-compile-check -p:UnityRef=<UnityEngine dlls>`: compiles all Unity scripts against UnityEngine reference assemblies plus small stubs for the Input System, URP and editor APIs.
  - Add `-p:InputMode=legacy` to check the legacy-input code path.
  - The stubs only cover signatures, so the first real check is opening the project in Unity.
- Shaders cannot be compiled outside Unity. Their known risks are listed in `unity-package/Shaders/README.md`.

## Folder map
```
unity-package/            Unity package (installed into the Unity project from disk)
  package.json
  Runtime/Core/           pure C# rules (tested)
  Runtime/Game/           Unity MonoBehaviours
  Editor/                 scene builder and menus
  Shaders/                URP HLSL shaders
tests/                    NUnit tests for Core
tools/unity-compile-check compile check for the Unity layer
tools/reference/          scripts used to derive reference feel numbers
docs/concept/             game concept and story
docs/reference/           measured reference numbers
```

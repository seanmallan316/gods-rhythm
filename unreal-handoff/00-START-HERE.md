# God's Rhythm: Unreal Engine 5 rebuild handoff

**For the Claude Code session on the new PC.** God's Rhythm was built in Unity 6 (URP) on an older laptop. The owner has a new PC that runs Unreal Engine and wants the game rebuilt there. This folder holds everything needed to do that without Unity. Read this file first, then the others in number order.

## What's in this repository
| Path | What it is |
|---|---|
| `unreal-handoff/00-START-HERE.md` | This file: the plan, the rules and how to begin |
| `unreal-handoff/01-DECISIONS-AND-PREFERENCES.md` | What the owner has asked for, liked and rejected; art direction; working rules |
| `unreal-handoff/02-GAMEPLAY-SYSTEMS.md` | Every gameplay system with exact numbers: movement, camera, controls, the Helix music mechanic, combat, enemies and bosses, sailing, ocean, save, settings, UI and audio. Ends with a Unity → Unreal mapping table |
| `unreal-handoff/03-WORLD-STORY-CONTENT.md` | The world map with coordinates, every NPC and creature with dialogue, the story as built, world systems, how characters are built, and the audio manifest |
| `unreal-handoff/models/` | FBX exports of every character, enemy, creature and key prop, straight from the Unity scene |
| `unreal-handoff/world/` | FBX exports of every world area, and `world-layout.json`, which holds position, rotation, scale, mesh, materials and colours for all 3,713 objects, plus lights and every gameplay script placement |
| `unreal-handoff/screenshots/` | In-game reference shots: characters front and side, plus world views |
| `unreal-handoff/scene-survey.txt` | The scene's top-level structure, with object and triangle counts per area |
| `docs/concept/00-game-concept.md` | The premise, design pillars, the Helix mechanic, the full story outline and art direction |
| `docs/concept-art/` | **The owner's official concept sheets** (characters, locations, props), each folder with a README describing every sheet. These define how everything must look |
| `docs/reference/wind-waker/` | Measured movement, combat, sailing and camera feel numbers used as a tuning baseline (no assets or code copied) |
| `docs/ARCHITECTURE.md`, `docs/ROADMAP.md` | The Unity code's structure and the original roadmap (both written early; the handoff docs are newer) |
| `unity-package/` | The complete Unity game source: 180 C# files (~92,000 lines), shaders, fonts, and all audio |
| `unity-package/**/GRVoice/*.mp3` | 171 recorded voice lines |
| `unity-package/**/GRAudio/*.mp3` | 90 sound effects |
| `unity-package/**/GRMusic/*.mp3` | 2 music tracks |
| `tests/` | Unit tests for the pure-C# gameplay rules (movement, beat timing, sailing, waves, combat) |

The Unity source is the final word on behaviour. When a handoff doc and the code disagree, trust the code (`unity-package/Runtime/...`).

## How the Unity game was made
- Almost everything is **built by code**. `unity-package/Editor/PrototypeSceneBuilder*.cs` creates the whole world in one click: islands, village, cliffs, fortress, sea, props and placements. `Stylised*.cs` build every character mesh from maths, shaped to match the concept sheets.
- Gameplay rules live in pure C# (`Runtime/Core`), with Unity components on top (`Runtime/Game`).
- There are no hand-made 3D models, no animation clips from outside, and no imported textures beyond a few generated maps. That's why the FBX files are **reference and placeholders**, not final art.

## Recommended approach in Unreal
1. **Project:** Unreal Engine 5 (latest), Third Person template, C++ project (C++ plus Blueprints). Use Enhanced Input, Lumen, Nanite for scenery and Virtual Shadow Maps if the new PC's GPU supports them.
2. **Gameplay first, from the docs:** port the rules in `02-GAMEPLAY-SYSTEMS.md` and `unity-package/Runtime/Core` into C++. They're plain maths (speeds, timings, beat windows, combo chains, sailing, Gerstner waves) and port almost line for line. Keep the tests' expected values as your checks.
3. **World layout:** import the `world/*.fbx` areas as a blockout, or rebuild with Unreal landscape and foliage using `world-layout.json` for positions. Coordinates convert as shown below.
4. **Characters: rebuild properly.** The owner has said clearly that the code-built characters "look nothing like" the concept sheets. They want characters and creatures **as realistic as possible, matching the sheets right down to the hair**. On the new PC that's achievable: MetaHuman for the humans, image-to-3D or sculpted models for creatures, groom hair, and proper rigs and animation. Use the FBX models only for scale and placement. See `01-DECISIONS-AND-PREFERENCES.md`.
5. **Audio:** reuse the mp3 voice lines, effects and music as they are. The beat clock should use Quartz or MetaSounds for sample-accurate timing.
6. **Order of work** (suggested): player movement and camera → Helix playing and the beat clock → sword combat and one Silent Husk → home island blockout and village → the intro cutscene → NPCs and dialogue → sailing and ocean → the remaining enemies and bosses → the remaining areas → UI, save and settings.

## Importing the FBX files
- The FBX files come from Unity's FBX Exporter 5.1.7 in binary format. Import with **Import Uniform Scale 1.0** first and check that Asa stands about **1.5 m tall**. Adjust the scale if not.
- Each FBX keeps its object hierarchy and names, and has materials with their base colours, but no textures beyond colours. Materials can be remade in Unreal.
- Models are **static meshes**: the Unity characters were animated by code (procedural bob, sway and limb motion), so there are no skeletons or animation clips to bring over.
- A few huge areas (`Wilds`, `Cliffs`, `Chapter_One`, `Home_Island`, `Hush_Fortress`) are 10–25 MB each.
- Asa's model had a few bad vertices (NaN) that were set to zero during export. If a stray spike shows on Asa, that's why.
- The four Tidecallers crew (Captain Isolde Brine, Bosun Tamsin, Wick, Oyo) are hidden in the scene until later in the story, so there are no screenshots of them. Their FBX files are complete.

## Coordinates: Unity to Unreal
Unity uses metres, left-handed, with **Y up, Z forward**. Unreal uses centimetres, left-handed, with **Z up, X forward**.
- Unreal X = Unity Z × 100
- Unreal Y = Unity X × 100
- Unreal Z = Unity Y × 100

Spots used by the Unity benchmark, in Unity metres (x, y, z). The full coordinate table is in `03-WORLD-STORY-CONTENT.md`.
| Benchmark spot | Unity position | What is actually there |
|---|---|---|
| village | (0, 9, -24) | the home village |
| cliffs | (-13, 10, 8) | the cliffs behind the village (not a named constant in the builder) |
| dock | (261.7, 2.5, 219.6) | the Shrine Isle dock |
| fortress | (847, 81, -480) | the Silent Organ conductor's balcony, in the far fortress area |
| frostcrown | (-12, 0, 1110) | Frostcrown Isles (height taken from the ground) |

## Rules to follow
- **Original work only.** The game uses another classic sea adventure only for *feel* numbers and stage pacing. Never copy its names, characters, art, music, story or level layouts.
- **The owner's concept sheets in `docs/concept-art/` define the look.** Compare every model side by side with its sheet.
- **Work style:** the owner wants Claude to choose the next task and keep going, not ask "what next?". Still ask before spending money or credits, publishing anything, or deleting things.
- **Explain in plain words.** The owner isn't a programmer. Give clear steps when they need to click something.
- Keep secrets, account IDs and personal details out of the repository.

## What was finished in Unity (December 2026)
- A full first chapter on the home island: intro cutscene, village and villagers with voiced dialogue, sword tutorial, Helix songs, Singing Stone and Song Tree, colour-drain "silence" and restoration.
- Enemies and bosses: Silent Husk (and elder), Mute Wisp, Grey Warden (night only, armour shatters when freed), Hush Sentry stealth at the Hush Fortress, and the Maestro boss (intro, three phases, defeat).
- Creatures: the Moralith sea dragon, Darach, Neve, Rimewing and the Starlight Purr.
- Sailing between islands, Frostcrown Isles, the Drowned Choir, the Silent Organ, Shrine Isle, sunken treasure.
- Title screen, pause menu, settings (graphics, audio, controls, accessibility with rhythm assist), save system and controller prompts.

## Known problems to fix in the rebuild
- **Character likeness.** This is the owner's main complaint. See above.
- Oyo's head tears on his left side, and the Captain's and Tamsin's heads streak when seen from the side. These come from the code-built meshes and vanish with proper models.
- The old laptop (i3 with Intel UHD graphics) only managed about 30 fps on low settings. The new PC removes that limit. Target the new PC unless the owner says otherwise.

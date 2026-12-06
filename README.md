# God's Rhythm (working title)

A cel-shaded open-sea action-adventure for PC. The game's premise is that the Maker wrote His song into the blood of every living thing. You play those songs on a living DNA helix to restore a world whose songs are being stolen.

- **Engine:** Unity 6 with URP (planned)
- **Platform:** Windows PC

## Moving to Unreal Engine
**`unreal-handoff/00-START-HERE.md`**: everything needed to rebuild the game in Unreal Engine 5. It covers all systems with exact numbers, the world, story and dialogue, the owner's preferences, FBX models of every character and area, a full world layout and reference screenshots.

## Start here
- **`SETUP.md`**: step-by-step setup of Unity on your laptop, from install to Play.
- **`docs/ARCHITECTURE.md`**: how the code is organised.
- **`docs/ROADMAP.md`**: what's done and what's next.

## Docs
| Path | What it is |
|---|---|
| `unity-package/` | The game itself: a Unity package (scripts, shaders, scene builder) |
| `tests/` | Unit tests for the gameplay core (`dotnet test tests/GodsRhythm.Core.Tests`) |
| `docs/concept/00-game-concept.md` | Premise, pillars, the Helix mechanic, story draft, art direction |
| `docs/reference/wind-waker/10-player-locomotion.md` | Measured movement numbers (run, roll, jumps, ledges, swim) |
| `docs/reference/wind-waker/20-combat-and-ai.md` | Sword combos, parry, damage, items, enemy AI |
| `docs/reference/wind-waker/30-engine-architecture.md` | Engine structure, streaming, file formats, save layout |
| `docs/reference/wind-waker/40-sailing-ocean-camera.md` | Sailing physics, wind, waves, camera |
| `docs/reference/wind-waker/player-param-tables.txt` | Raw player tuning tables with field offsets |
| `tools/reference/` | Small Python scripts used to derive feel numbers from those tables |
| `docs/archive/` | Earlier research for a shelved project |

## About the reference material
The reference numbers come from the public [zeldaret/tww](https://github.com/zeldaret/tww) decompilation, which ships no game assets. They are a tuning baseline for original code.

God's Rhythm does not copy any code, art, audio, names, characters, story or level layouts from any other game. Each finding in the reference docs is marked **CONFIRMED** (meaning traced in code), **INFERRED** or **UNKNOWN**.

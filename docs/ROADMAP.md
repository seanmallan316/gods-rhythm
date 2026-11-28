# God's Rhythm: roadmap

## ✅ Done (night 1)
- Concept, story draft 2, and the reference research.
- Tested gameplay core:
  - movement
  - Helix songs and beat timing
  - sailing
  - ocean waves
  - combat
  - restoration
- Unity package:
  - player, camera, boat, ocean, wind
  - Helix keyboard
  - singing stones, song plants and song zones
  - sword combat and the Silent Husk enemy
  - HUD and synthesised audio
  - toon, ocean, sky and glow shaders
- One-click prototype island builder.
- Setup guide (`SETUP.md`).

## Next: first session in Unity (with Sean)
1. Install, open, and build the island. Fix any shader or runtime errors from the Console.
2. Playtest movement and camera feel, then tune.
3. Playtest Helix input. Is holding Q and pressing 1–4 comfortable? Try alternatives such as mouse buttons or a radial menu.

## Milestone 1: vertical slice of Act 1 (the Quiet Island)
- **Asa:**
  - real character model (stylised, rigged)
  - animations: idle, run, roll, jump, climb, swim, sword, Helix
  - an animator that blends from the motor state
- **Dream-vision opening cutscene:** creation sung into being, the strand in the blood, the dark figure. Built with Timeline.
- **Home island:**
  - hand-built layout (replacing the procedural one)
  - village NPCs: family and townsfolk
  - harvest festival
  - the grey fog event
- **Silence transition:** colour drains during the fog event and floods back as songs return.
- **Helix discovery sequence** and the first song from the vision.
- **Proper UI:** UI Toolkit HUD, title screen, pause menu, settings (mouse sensitivity, invert, volume, quality).
- **Save system** (`Core` save model plus a JSON file).

## Milestone 2: the open sea
- Several islands with streaming: load and unload by distance, like the reference room/sector grid.
- Sea events: storms, whirlpools, sea creatures.
- Wind and weather tied to songs; calm and storm states.
- Boat upgrades and sea charts.

## Milestone 3: the first Singer (Tehom, the Deep Voice)
- Underwater dungeon: rhythm puzzles, new tool, mini-boss and boss.
- New enemy types: an armoured enemy (reference: Darknut pattern) and a brute (reference: Moblin pattern).
- Freeing Tehom restores the region and teaches a new song.

## Later
- Ilan (forest isles) and Liora (sky-reefs) dungeons.
- The Unsung and the Silent Organ finale.
- Full adaptive soundtrack: music layers that follow the restoration level of each place.
- Accessibility: rhythm assist, remappable controls, subtitles.
- Steam build pipeline.

## Assets needed (all original)
| Asset | Options |
|---|---|
| Asa model and rig, 3 Singers, the Unsung, villagers | Commission an artist, or AI image-to-3D then cleanup (needs Sean's OK for credits) |
| Creatures: husks and sea life | Same |
| Island props: huts, trees, docks, stones | Modular kit; the procedural placeholders work until then |
| Music: Helix tones and soundtrack | Original compositions; the current synth tones are placeholders |
| SFX | Recorded or licensed libraries |
| Voice | Optional, later |

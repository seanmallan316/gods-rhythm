# God's Rhythm: The Pixel Isles

A new, separate 2D game made from God's Rhythm: its story, cast, world, songs, voices and sounds, rebuilt as a real 3D world with a pixel-art look. It opens in 3D (turn the camera all the way round); the flat pixel side view is one press of View away. The original 3D game (branch `phase-1-research`) is not changed by anything here.

## Play
It runs in a web browser, on PC or phone. From this folder:

    cd game
    python3 -m http.server 8000

then open http://localhost:8000. (Opening `index.html` by double-clicking won't work, because browsers block game files loaded that way.)

| | Keyboard | Controller |
|---|---|---|
| Move | arrows or A D | stick |
| Jump | Space | B |
| Staff (hold to charge a whirl) | X or left click | Y |
| Song Spark (hold for Thunder Call, once learned) | C or right click | R |
| Roll | Shift | A |
| Talk / use | E | X |
| Helix: hold, then play notes | Q, then 1 2 3 4 | L, then B A Y X |
| Plunge | Down + Staff in the air | same |
| Hop the boat | Up | up |
| Change / straighten the view | V / R | minus / R3 |
| Pause, map, settings | Esc | + |

### Views
Turn the view with the right stick, by holding the mouse wheel and dragging, with `[` `]` `Page Up` `Page Down`, or by dragging a finger on open sky. `V` or the minus button steps through five set views; `R` or clicking the right stick straightens it. While Spark is held, the right stick aims instead.

### Controllers
Switch-style and Xbox-style pads work. The Controller page in the pause menu shows live presses and has a guided set-up for pads that report their buttons in a different order.

## What is where
| Path | What it is |
|---|---|
| `game/js/gl.js` | Layered pixel renderer and the final lighting/water shader |
| `game/js/light.js` | Light that floods through air, rock and water at different rates |
| `game/js/water.js` | Spring-based sea, splashes, rogue waves |
| `game/js/weather.js` | Sky, clouds, rain, snow, branching lightning |
| `game/js/world.js` | The whole map: ground, caves, docks, fortress, scenery |
| `game/js/player.js` | Asa's movement, combat, Harmony meter, riding and flying |
| `game/js/actors.js` | Villagers, enemies, bosses, boat, horse |
| `game/js/story.js` | Quests, dialogue, songs, cutscenes |
| `game/js/orbit.js` | The turning view: raycasts the flat layers as a solid island |
| `game/js/ui.js` | The interface: Helix life bar, crystal keys, sailcloth, sea chart, menus |
| `game/js/main.js`, `audio.js`, `input.js`, `scene.js` | Game loop, menus, sound, controls, drawing order |
| `tools/bake_sprites.py` | Turns the concept sheets into the animated sprites in `game/assets/atlas.png` |
| `tools/bake_ui.py` | Cuts the interface art out of the Helix, Song Key and boat concept sheets |
| `tools/trim_sfx.py`, `tools/elevenlabs_sfx.json` | Levels new sounds; lists the ElevenLabs generation behind each one |
| `audio/`, `tools/pack_audio.py` | Sound and voice sources, and the script that packs them for the game |
| `tools/procedural.py` | Draws the scenery sprites |
| `tools/test/play.js` | Plays the story automatically, in parts A to F |

To rebuild the sprites, check out the original game beside this one and run
`python3 tools/bake_sprites.py <original>/docs/concept-art game/assets` (needs numpy and opencv-python).

## Sound
Every effect was generated with ElevenLabs: 90 from the original game (see its `GRAudio/README.md`) and 37 made for this one (`tools/elevenlabs_sfx.json`). The four Helix notes are synthesised in code. No sound libraries were used.

To run the story test, serve `game/` on port 8123, then `node tools/test/play.js A` (B, C, D, E, F). It needs Playwright.

## Voices

Narrator: a woman. The Captain: an old man. The hero's name is said "AY-sa". Every line was re-recorded as an acted scene and cut into lines with `tools/cut_voice.py` (word timings) or `tools/split_scene.py` (pauses, for scenes too long to have timings). Run `tools/pack_audio.py` after changing anything in `audio/`.

## The 3D side

| File | What it does |
|---|---|
| `js/land3d.js`, `js/room3d.js` | Builds the islands, houses, trees, docks, cave, fortress and Asa's bedroom as solid meshes |
| `js/view3d.js`, `js/orbit.js` | Sun and shadows, lamps, sea, fog, glow, lens blur; the 360-degree camera |
| `js/rig.js`, `js/asa.js`, `js/acting.js` | Skeletons, Asa's moves, and everyone else's own habits |
| `js/life.js`, `js/cloth.js` | Hair and clothes in the wind, eyes, blinking, fingers, breath, talking mouths, Asa's cloak |
| `tools/bake_cast.py`, `tools/meshy_tasks.json` | Packs the sculpted characters; the ids of the original models on the Meshy account |

## How the 3D look is made

- `game/js/shaders3d.js` all lighting: high-range light, soft sun shadows, light shafts marched through the shadow map, wet ground, sea, rain, mist, final grade.
- `game/js/view3d.js` draws a frame and holds the colour script (`MOOD`) for day, dusk, night and storm.
- `game/js/land3d.js` ground, trees, houses and the smooth cave. `things3d.js` pots, chests, bells, fish, the Moralith. `room3d.js` Asa's bedroom.
- `game/js/cloth.js` the cape and the tunic skirt are real cloth. `rig.js` turns the wrist and closes the fingers round the staff.
- `acting.js` `LEVEL` sets people's heads straight where the sculpt leans.
- Surfaces, leaves and skies are made from Poly Haven scans (CC0, polyhaven.com) by `tools/art/`.

- `game/js/beast.js` the horse, Neve, the Rimewing and the kitten: skeletons, gaits, ears, tails, eyes. Baked by `tools/bake_beasts.py`.
- Wind: `gust()` in `shaders3d.js`. Gusts roll over the land; every plant leans and springs back in its own time.

## Rooms, treasure and weapons

- `game/js/rooms.js` lists the nine rooms: where the door is, floors, ladders, chests, gems, crates. Add a room here.
- `game/js/halls.js` builds how each one looks. `game/js/arms.js` holds the weapons: reach, speed and harm. Their sculpts and surface maps are packed by `tools/bake_arms.py`.
- `tools/test/quest.js` walks into every room, takes every chest and walks out again.

## The Android app

`tools/build_apk.sh 0.9.0 1` packs `game/` into an app: no browser, no internet permission, everything on the phone. It needs the Android SDK (platform 35) and Java.
Raise the last number for every new build. `android/keys/test.keystore` is only for test builds, so that a new test installs over the old one.
For Google Play make a private key, keep it out of this folder, and pass it with `KEYSTORE=` and `KEYPASS=`. Play wants an `.aab` rather than an `.apk`.

# God's Rhythm: The Pixel Isles

A new, separate 2D game made from God's Rhythm: its story, cast, world, songs, voices and sounds, rebuilt as a side-on pixel-art adventure. The original 3D game (branch `phase-1-research`) is not changed by anything here.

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
| Pause, map, settings | Esc | + |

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
| `game/js/ui.js` | The interface: Helix life bar, crystal keys, sailcloth, sea chart, menus |
| `game/js/main.js`, `audio.js`, `input.js`, `scene.js` | Game loop, menus, sound, controls, drawing order |
| `tools/bake_sprites.py` | Turns the concept sheets into the animated sprites in `game/assets/atlas.png` |
| `tools/bake_ui.py` | Cuts the interface art out of the Helix, Song Key and boat concept sheets |
| `tools/trim_sfx.py`, `tools/elevenlabs_sfx.json` | Levels new sounds; lists the ElevenLabs generation behind each one |
| `tools/procedural.py` | Draws the scenery sprites |
| `tools/test/play.js` | Plays the story automatically, in parts A to F |

To rebuild the sprites, check out the original game beside this one and run
`python3 tools/bake_sprites.py <original>/docs/concept-art game/assets` (needs numpy and opencv-python).

## Sound
Every effect was generated with ElevenLabs: 90 from the original game (see its `GRAudio/README.md`) and 37 made for this one (`tools/elevenlabs_sfx.json`). The four Helix notes are synthesised in code. No sound libraries were used.

To run the story test, serve `game/` on port 8123, then `node tools/test/play.js A` (B, C, D, E, F). It needs Playwright.

# God's Rhythm: The Open Isles

The open world version, made in Godot 4.8. It is separate from `gods-rhythm-2d`, whose characters, voices, music, story and painted textures it reuses.

A 6 x 6 km world to cross in any direction: meadow, forest, highland table with a waterfall lake, amber vale, red canyons, snowy mountains, palm coast and seven islands. Asa can walk, sprint, roll, climb any cliff, swim, dive, glide, ride, sail and fly.

## Play
| | Keyboard and mouse | Controller (Xbox / Switch style) | Touch |
|---|---|---|---|
| Move | W A S D | left stick | left thumb |
| Look | mouse | right stick | drag |
| Sprint | Shift | L3 or right trigger | push the stick far |
| Jump, glide (hold in the air) | Space | A / B | arrow |
| Roll, dive | Ctrl | B / A | circle arrow |
| Staff, throw | left click or J | X / Y | staff |
| Shepherd's sling | right click or F | RB / R | sling |
| Use | E | Y / X | appears when needed |
| Helix (then its four notes) | Q, 1 2 3 4 | LB / L | helix |
| Call Darach | H | D-pad up | horse |
| Change weapon | R | D-pad right | small weapon |
| Map, pause | M, Esc | Back, Start | flag, pause |

## Between the villages
Ten people with a trouble of their own, eight memories of how the Silence came, singing stones, wind runs, Glimmerhares, wrecked carts, bell shards, resting places with signposts, homesteads and falling stars. Each gives back a verse of the Great Song (journal, first page). A golden thread leads to the task that is being followed; it can be turned off in the settings. What stands where: `tools/wilds.py` (then `tools/tread.py`), what it does: `scripts/wilds.gd`, the thread: `scripts/guide.gd`.

## How the picture is made
Fittings on walls, carved rocks and broken pieces: `tools/detail.py` -> `things/detail.glb`. Sky light, mirrors and relief: `shaders/lit.gdshaderinc`; brushed metal and light through leaves, ice and skin: `shaders/sun.gdshaderinc`. Coloured air, mist, puddles, glow and motion blur: `shaders/post.glsl` (fed by `scripts/sky.gd`). Rain, splashes, dust and petals: `shaders/swarm.gdshader`. What a slower device leaves out: `ease_to` in `scripts/main.gd`.

## Flying
Holding jump while falling opens the cape from wrists to ankles, like the skin of a flying squirrel (`skin()` in `scripts/cape.gd`, `soar()` in `scripts/poser.gd`). `glide()` in `scripts/player.gd`: a dive gives speed and winds him up for the climb after it, so diving and climbing in turn gains height. With the stick well forward he tucks his arms in, the cape shuts (`fold`) and he drops very fast; it opens again when the stick is let go or the ground comes near, but over deep water he goes in hands first. Warm air rises in fixed places by day (`thermals()` in `scripts/game.gd`), shown by swirling leaves.

## Faces
Everybody has a real mouth. `tools/lips.py` cuts each head along its own line between the lips (marks read from a picture of every face: `tools/marks.json`), gives both lips an inner edge and builds what lies behind: teeth, gums, tongue, the dark. Mouths that were painted open are shut first. It also makes a sharp picture of the face (`people/face_*.webp`) and writes `people/faces.json`. `shaders/mouth.gdshaderinc` moves it: jaw, lips wide, round, pressed, lower lip under the teeth, upper lip up, lower lip down, tongue. What lies inside is pushed a little away from the eye, so it never shows through the skin.

What the mouth does is made once, on the computer: `tools/phones.py` hears which sounds are in every line (wav2vec2, Apache 2.0), `tools/lengths.py` sets where each begins and ends (Charsiu, listed as MIT; only its timings are used, nothing of it is in the game; within about a hundredth of a second of the raw wave), `tools/mouth.py` turns the sounds into eight movements sixty times a second (`people/mouths.bin`). `sound.gd shape()` reads them by the clock of the voice. A new recording needs all three again. `tools/lipcheck.py` measures lips against voice in a finished film (`--clipview=talk:who:line`).

In a talk (`story.gd frame_on()`) the camera comes close, goes softly with the face, and a mild lamp lights the one who speaks; he looks half at Asa, half at us. `Snd.late()` holds the lips back by what a phone needs to bring the sound out (70 ms, with wireless headphones 150 more).

How far each sound reaches into the next, and how fast lips can be, was measured on a real person talking: `tools/reallips.py`. Teeth have a colour and a slight unevenness of their own for every head (`OLD` in `tools/lips.py`), the lip goes on round its edge in the colour of the face picture, a lid is the skin above the eye drawn down. In a talk edges are drawn soft (`main.gd near_faces()`).

Words on the screen are taken away by whoever put them there; if he forgets, or was skipped, `hud.gd` does it two seconds after the last word (`idle`). `turn.gd` says nothing any more once its film is over.

The round picture beside the words (`portrait.gd`) is the same head, alive, in a small world of its own, beasts too (`PET`). All other icons of the game are pictures taken of those heads: `--clipview=heads`, then `tools/medals.py live <folder>`. `--clipview=mouths:who:yaw` shows a head in eighteen shapes, `--clipview=portraits:x` all pictures.

What is felt comes from `tools/voice_moods.json` (`Snd.mood()`); `live()` in `scripts/body.gd` moves head, lids and brows with it. The Moralith has real jaws (`shaders/dragon.gdshader`), the animals that speak (Neve, the Rimewing, the kitten) shapes of their own for shut, round and gaping mouths, modelled after films of living ones (`tools/talkers.py`, `maw()` in `scripts/beast.gd`). `tools/cheek.py` was run once to take a second nose off Marigold's cheek.

## The sea
The boat's speeds are at the top of `scripts/boat.gd`; the Song of Breath sung aboard fills the sail (`breathe()`). Hushfins always attack and never arrive: at `GUARD` metres one of the Lumari meets them (`ward()`, `strike()` in `scripts/pod.gd`).

## Caer Maren
The kingdom on the floor of the sea, south of the harbour. `tools/seabed.py` levelled the ground once, `tools/deep.py` models it, `scripts/kingdom.gd` brings it to life. It lies in the same world as everything else: `Game.sea_at()` says how high the water stands at a place, and inside the walls (`held()`) that is only the pool of the grotto. After the Moralith, a while at sea, the Lumari lead Asa there (`call_()`, `lead()`, `tow()`); Brannoc opens the gate, Queen Morwenna is his grandmother, the Glass of Remembering shows his parents Merrin and Callum, he prays, and he is "born of the sea" (`tideborn`: breathes under water, swims faster). At home Old Teodor tells how he found him. Flags `k_*`; `--play="king"` plays all of it.

## The sanctuary
Deep in the Whispering Woods, a vast bowl of stone steps, built as the old theatres of Greece were: two tiers, stairs like rays, a ring of still water and in the middle the place of prayer. `tools/sanct.py` models it (its plan is at the top of that file), `tools/site.py` raised the hill it lies in, once and with the same numbers, `scripts/sanctuary.gd` brings it to life: light, the stream over the steps, the trees round it. In the middle Asa kneels and prays (`bow()` in `scripts/poser.gd`), light comes from above (`scripts/grace.gd`, `shaders/heavenlight.gdshader`), he is healed, and hears Scripture (World English Bible) and a word about the task before him. Asa uses no magic: his songs are praise and prayer, and God answers them. Only the Maestro has dark arts (`scripts/spell.gd`).

## Films
`scripts/film.gd`: black bars, title, its own camera, any button ends it, nobody can hurt him meanwhile. Used for the first meeting with every kind of foe, bosses, earthquakes, whirlwinds, forest fires (`scripts/wildfire.gd`), falling stars and the sanctuary.

## Roads
Every road and every village square is paved with real stones. `tools/paving.py` bakes four pavings (cobbles in rows, flagstones, river stones, slabs) twice: as pictures for the distance and as bodies (`tex/stones.bin`) for what is near. `scripts/road.gd` lays the ribbon of earth and, round the hero, the stones (`stand()`; `STYLE` says which land has which); `shaders/stones.gdshader` bends them along the road. `tools/grade.py` cut level beds where the land was folded, `tools/lift.py` raised roads and squares a hand's breadth: `World.h()` is what one walks on, `World.low()` the land as it is drawn.

## Walls and age
`tools/masonry.py` bakes old masonry into the surfaces 3, 4, 8 and 9 and writes the same stones as bodies that stand out of the walls (`things/relief.glb`, shown near by through `Kit.clad()` and `places.gd stones()`). Everything built ages in `shaders/paint.gdshaderinc`: relief that is looked into, rain streaks, damp from the ground, cracks, plaster fallen from the brick, silvered wood, rust. After changing models run masonry.py again.

## Wood
Only the axe fells a tree (`scripts/lumber.gd`): the notch, the lean, the fall by its own weight, stump and logs. Trees of the wild and of the villages alike; what is felled stays felled (the last 90).

## Grass
Tufts are planted by `scripts/sward.gd` and drawn by `shaders/sward.gdshaderinc`: wind in waves, and a small picture of who walked where (`scripts/press.gd`) that presses them down until they rise again. Phones hand only about 28 values from one shader stage to the next, 15 of them the engine's: keep to that. `tools/phone` makes a layer that gives the test machine a phone's limits, so that a shader a phone would refuse fails here too.

## Storms and earthquakes
`scripts/wrath.gd` runs both. A whirlwind (`shaders/twister.gdshader`, `shaders/whirl.gdshader`) takes one or two homes, fences and trees; Hilde the Carpenter rebuilds with wood that is gathered. An earthquake carves one of the ten places in `world/rifts.json` (`tools/rifts.py`) into the height map while the game runs; below lies a cave with a scroll. Ruins, frames, pieces and caves: `tools/ruin.py` -> `things/ruin.glb`, `things/rift.json`. What has happened is kept in the save (`ruins`, `logs`, `hid`, `rift_N`, `rs_N`).

`MIGHT` in `wrath.gd` draws how strong a whirlwind is. It pulls (`pull()`, `drag()`): the nearer, the harder, also at the boat and at a mount. Where legs are not enough, `scripts/gale.gd` takes over: he may grab hold (tap to hang on), or it takes him and he dies, or is thrown to a shrine he has not seen (`flags.been`).

## Rivers, torrents, ice
`sea.gd current()` pushes whoever stands or swims in a river; `water.gdshaderinc` (`flows`) shows it, `drift.gd` lets leaves ride on it. Where a river falls down a mountain `scripts/chute.gd` builds a torrent with ledges and boulders (`rush.gdshader`) and carries him down (`player.gd shoot_down()`). On bare ice (`World.sheet()`, the same formula as in `terrain.gdshader`) he slips (`glide_on_ice()`), until Neve gives him the boots (`flag boots`, `scripts/spikes.gd`).

## Old things with relief
`tools/relics.py` turns sculpts into `things/relics.glb`: chest, lid and treasure, the medallions of the four notes, crystals, and the case, keys and straps of the Helix (laid on Asa's own skin: `--clipview=surf:asa:1.7`). One shader for all: `shaders/relic.gdshader`. He plays the Helix as one plays a piano: `scripts/helixplay.gd`, hands from `tools/hands.py`.

## Music
No voice sings anywhere in the music: every piece was taken apart by a network that separates voices (htdemucs, MIT), words and voices were listened for, and what had any was recorded anew or had them taken out.
`scripts/score.gd` is the conductor: what threatens him comes first (each kind of foe, each great one, wild beasts, storms), then where he is (`LAND`). `scripts/sound.gd music()` has three players that take turns and remember where a piece was. `tools/score.py <takes> game/audio/music` turns takes into endless pieces: it finds two moments that sound alike and writes where to go back to (`score.json`).
Under water (`waters()`) the music comes through a filter, softer with depth, silent at 13 m, where `deep.ogg` begins.

## Old stone
`tools/weather.py` draws `tex/weather.webp`: cracks that branch, flakes, pits. `shaders/paint.gdshaderinc` looks into it on everything of stone. The sanctuary goes further: `slab()` in `tools/sanct.py` builds every block chipped, split or sunken (`sn_near*`, close to the eye) and once more plain (`sn_far*`).

## From shrine to shrine
Choosing a lit shrine on the map starts `scripts/gate.gd`: Asa plays that shrine's own song on the Helix by himself (`TUNE`: notes and beats, `HUE`: the light of the land), the shrine hears it, a way opens in the air (`shaders/way.gdshader`, a ball that bends the light of the land behind it, with the far land inside; `way_in.gdshader` the winding throat from within, both from `way.gdshaderinc`; what one sees through it is painted from the real shrines by `tools/worlds.py`), he jumps in, flies through while the land on the other side is made ready, and lands beside the shrine. It works on land, in the water and from the boat; any button or a touch ends it. In tests `travel:Palm Reach:1`.

## Where stars fell
`scripts/pits.gd` digs a real bowl into the heights (`World.hb`, `hb0`), keeps its place in the save (`flags.pits`), draws burnt earth on it and keeps the grass away (`pit0` in `common.gdshaderinc`, `Pits.bare()` in `sward.gd`). Nothing takes a crater away again but a new game.

## Nobody is killed
`scripts/turn.gd`: after the last blow the crust cracks, light falls, and there stands who he was before: Husks are villagers (rowan, elsie, davin, with other names and other colours of cloth each time), Stone Sentries guards (alaric), Wisps songbirds, the Grey Warden the Guardian of the woods (keeper), the Maestro Edran, Lio's father; Hushfins become Gladfins (`hushfin.gd`). The first of each kind, every great one and the last of a group get a film; in the middle of a fight it happens without taking the eye away. The freed stay where they were freed and are found there again (`life.gd again()`).

## Build
`tools/build_apk.sh <version> <code> <out.apk>` makes the test app (needs Godot 4.8 with its export templates, and the Android SDK). The test key is only for test builds; the store key must never be put in this repository. A Windows preset is in `game/export_presets.cfg`.

## How it is made
- `tools/world_gen.py` makes the land (heights, paint, lakes, rivers, roads), `scatter.py` plants it, `post.py` prepares slopes, `map_art.py` paints the map.
- `tools/kit.py` models every tree, rock, house, ruin and prop. `convert_2d.py` brings animals, weapons and the boat over; `merge_anims.py` joins each character with their clips; `ui_atlas.js` renders the portraits.
- `game/scripts`: `world` (land as numbers), `terrain`, `flora`, `grass`, `sea`, `sky` (drawing), `player`, `camera`, `mount`, `boat`, `foe`, `folk`, `thing` (the living), `places` (what stands where), `life` (what wakes near him), `story`, `hud`, `sound`, `game`.
- `game/scripts/bot.gd` plays written lists of deeds for testing: `godot --path game -- --play="tp:-150:1352;hold:up:2;snap:a" --dir=/tmp`.

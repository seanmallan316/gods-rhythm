# The dragon kit

The Umbralith, as approved. Everything that makes him move, in one place, so that other dragons can be built on it.
The state that was approved is commit `bb78c49`.

| Part | File |
|---|---|
| Builds the body: thins the sculpture, straightens neck and tail, 177 bones, skin weights, head of its own | `tools/umbral.py` |
| Moves him: gaits, feet that hold the ground, tail of 28 swinging joints, neck with weight, wings, fingers, toes, airstream | `game/scripts/umbral.gd` |
| Take-off and landing | `game/scripts/flight.gd` |
| Skin: scales, embers, wing skin that fills, ripple in the airstream, glow of the throat | `game/shaders/umbral.gdshader` |
| Fire | `game/scripts/breath.gd`, `game/shaders/breath.gdshader` |
| Vapour off the wing tips | `game/scripts/wingwake.gd` |
| Wind on the land: grass, trees, dust | `game/scripts/blast.gd`, `game/shaders/blast.gdshader`, `blasted()`, `bowed()` in `common.gdshaderinc` |
| How he fights | `game/scripts/brother.gd` |
| Measures how he moves: jolts, sliding feet, stiffness | `tools/dragon_lab.py` with `--clipview=umove:<what>:lab` |
| Shows him from near by | `game/scripts/umbralview.gd`: `umove:<what>:<view>`, `maw`, `raw` |
| Films him | `duel.gd`: `dragonfilm:a`, `dragonfilm:b`, `galefilm`, `soarfilm` |

What was learned on the way:
- The back stays level. He never rears up to land; hind feet, at once the fore feet, then he runs out.
- He does not gallop like a dog: a rolling lope, always a foot on the ground.
- The mouth is sculpted open. A closed sculpture cannot be cut open well.
- The neck goes deep into the breast, and both share their bones where they meet.
- Belly and breast belong to the ribs, not to the legs.
- Dark scales take the light of the sky, not its colour.

## The Moralith, built from the same kit

| Part | File |
|---|---|
| His body and head, bent on to the same joints (`python tools/umbral.py <sculptures> game moralith`) | `tools/umbral.py` (everything under `SEA`), `tools/moralith_marks.txt` |
| The same movements: `u.who = "moralith"` before he is added | `game/scripts/umbral.gd` |
| Wet scales, light through the fins, spots that glow, eyes and eyelids (`sea = 1`) | `game/shaders/umbral.gdshader` |
| How he rises, speaks, looks and sinks; spray, streams of water, tail on the waves | `game/scripts/moralith.gd` |
| His open hand, in which Asa stands and plays | `tools/keeper_hand.py`, `platform()` in `game/scripts/watch.gd` |

To look at him: every `umove` view with `--who=moralith`; `--aim=<bone> --far= --dx= --dy= --dz=` shows one place from near by.
- After cutting a sculpture, throw away the points nobody uses: others take their bones from them.
- Fins along the back belong to the back, never to the neck.

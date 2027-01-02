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

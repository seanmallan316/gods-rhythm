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

## The Moralith, the sea serpent

He is the good brother, but not the same body: a dragon of the sea. **He has no wings and must never get any.** Four short clawed legs, a neck like a tower, and a body about 90 m long with which he slithers through the water like a snake.

| Part | File |
|---|---|
| His body: head, forepart and tail as three sculptures, joined in one straight line, three repeated pieces in the middle, 64 joints of the spine, jaw, beards, legs (`python tools/serpent.py`) | `tools/serpent.py` -> `things/serpent.glb`, `things/serpent.json`, `tex/serpent_*.webp` |
| How he moves: the body follows its own way through the water, waves run back along it, the forepart rises like a column, legs fold, steer and paddle | `game/scripts/serpent.gd` |
| Wet scales, light through the fins, spots that glow, eyes and eyelids | `game/shaders/serpent.gdshader` |
| The foam along his body and the wake behind his tail | `game/scripts/froth.gd`, `game/shaders/froth.gdshader` |
| What he does: comes, rises, speaks, listens, dives; the ways he swims (`ROUND`, `BAR`, `RING`) | `game/scripts/moralith.gd` |
| The coil of his body on which Asa stands and plays | `platform()` in `game/scripts/watch.gd` |

To look at him alone: the `smove` view (`game/scripts/serpentview.gd`): rest, swim, turn, rise, stand, dive, ring, maws.

Learned on the way:
- After cutting a sculpture, throw away the points nobody uses: others take their bones from them.
- Fins along the back belong to the back, never to the neck.

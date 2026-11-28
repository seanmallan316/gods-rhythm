# God's Rhythm game audio

Produced with ElevenLabs: sound effects with `eleven_text_to_sound_v3`, and Asa's voice with `eleven_v4`
using the library voice "VALF – Child, Young, Playful". `GameAudio` loads everything in this folder with
`Resources.LoadAll`, so adding or swapping a take needs no code change.

## Naming

`<key>.mp3`, or `<key>_<n>.mp3` for variations (`sfx_hit_1`, `sfx_hit_2`, ...). Variations of a key are picked
at random, never the same take twice in a row, with a small pitch/volume spread.

| Prefix | Use |
|---|---|
| `sfx_` | One-shots: footsteps (grass, wood), jump, land, roll, bonk, ledge climb, staff swing and hit, parry, splash, sail, song learned, restore, and `sfx_note` (the Helix note source) |
| `husk_` | Silent Husk: alert, wind-up, hurt, freed |
| `warden_` | Grey Warden: `warden_roar` (deep stone rumble, non-human) |
| `ui_` | Menus: `ui_move` (soft wooden tick), `ui_select` (wooden knock with a chime) |
| `vo_` | Asa's voice: jump, attack, finisher, hurt, climb, roll |
| `amb_` | Ambience beds: ocean, wind, silenced-island drone, boat water, rain, waterfall; `amb_gulls` are one-shot calls placed around the player |

### Round 3 one-shots (features from rounds 1–2)

| Key | `GameAudio.Sfx` | Sound |
|---|---|---|
| `sfx_pot` (2) | `PotBreak` | Clay pot shattering |
| `sfx_crate` (2) | `CrateBreak` | Wooden crate or barrel smashing |
| `sfx_chest` | `ChestOpen` | Latch click, then a creaking lid |
| `sfx_ladder` (2) | `LadderCreak` | Subtle rung creak |
| `sfx_shield` (2) | `ShieldBlock` | Staff on wooden shield: a hollow block thunk |
| `sfx_thunder_near` | `Thunder` | Close crack and boom |
| `sfx_thunder_far` | `ThunderFar` | Distant rolling rumble |
| `sfx_dolphin` | `DolphinSplash` | Chirp and clicks, then a splash |
| `sfx_fish` (2) | `FishSplash` | Small fish plop |
| `sfx_grass_cut` (2) | `GrassCut` | Swish through tall grass |
| `sfx_bush` (2) | `BushRustle` | Leafy bush rustle |
| `sfx_blip` (2) | `DialogueBlip` | Tiny muted marimba blip for dialogue text |
| `sfx_pickup_heart` | `PickupHeart` | Warm two-note chime |
| `sfx_pickup_shard` | `PickupShard` | Glassy shimmering arpeggio |
| `sfx_wisp_orb` | `WispOrb` | Dark, airy orb whoosh |
| `warden_roar` (2) | `WardenRoar` | Stone golem roar |
| `sfx_spin` | `SpinAttack` | Circular staff whoosh |
| `sfx_charge` | `ChargeUp` | Rising shimmer |
| `ui_move` (2), `ui_select` | `UiMove`, `UiSelect` | Menu ticks |

`amb_rain` is played by `GameAudio` itself, following `Weather.RainAmount`. `amb_waterfall` is for `Waterfall`,
fetched with `GameAudio.GetClip("amb_waterfall")`.

## Processing at load

- One-shots have their leading silence trimmed (generated takes often start late), are capped to a
  per-key length with a short fade, and are peak-normalised.
- Ambience beds are loudness (RMS) matched and played as crossfading loops, so they never click.
  `amb_rain` and `amb_waterfall` are also made seamless at load: their last 1.5 s is crossfaded into the start,
  so they can loop on a single `AudioSource` with `loop = true`.
- The Helix keys come from one `sfx_note` take, retuned to G4, A4, C5 and E5. The take's real pitch is measured
  at load (autocorrelation over the sustain), and the take needing the least retuning is used. If none
  measures cleanly, the keys fall back to the synthesised bell.
- Anything missing falls back to the original procedural synthesis.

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
| `vo_` | Asa's voice: jump, attack, finisher, hurt, climb, roll |
| `amb_` | Ambience beds: ocean, wind, silenced-island drone, boat water; `amb_gulls` are one-shot calls placed around the player |

## Processing at load

- One-shots have their leading silence trimmed (generated takes often start late), are capped to a
  per-key length with a short fade, and are peak-normalised.
- Ambience beds are loudness (RMS) matched and played as crossfading loops, so they never click.
- The Helix keys come from one `sfx_note` take, retuned to G4, A4, C5 and E5. The take's real pitch is measured
  at load (autocorrelation over the sustain), and the take needing the least retuning is used. If none
  measures cleanly, the keys fall back to the synthesised bell.
- Anything missing falls back to the original procedural synthesis.

# Voice acting pipeline

Every spoken line in God's Rhythm can have a recorded voice. When a line has a clip, the dialogue box
plays it, types the text in step with it (finishing about 85% of the way through the clip), and drops
the typing blips. A line with no clip types with the blips as before, so the game works with any number
of clips, including none.

## Files

| Path | What it is |
|---|---|
| `Runtime/Game/Audio/VoiceLines.cs` | Key scheme, clip lookup (`Find`), playback (`Play`, `Speak`, `Narrate`), music duck and loudness for lip sync |
| `Runtime/Game/Audio/VoiceChannel.cs` | The single 2D voice AudioSource (made at runtime) |
| `Runtime/Game/Audio/Resources/GRVoice/<key>.mp3` | The recorded clips |
| `docs/voice/lines.json` | Every voiced line: `speaker`, `text`, `key`, `direction`, `tagged`, `tier`, `context`, `chars` |
| `docs/voice/casting.json` | One ElevenLabs voice per speaker, the model and its settings |
| `docs/voice/tools/lines_data.ps1` | The line list the manifest is built from |
| `docs/voice/tools/build_manifest.ps1` | Rebuilds `lines.json` and checks every key and line |

## Key scheme

```
key = slug(speaker) + "_" + fnv1a32(normalise(text)) as 8 lowercase hex digits
```

- **speaker** is the name the line is spoken under: the name on the dialogue tag (`Pip`, `Old Teodor`,
  `Captain Isolde Brine`, `Bosun Tamsin`, `The Moralith`...), or `Narrator` for the intro, the ending and story
  beats. The intro shows "The Singing Stone" on its tag but looks clips up as `Narrator`
  (`IntroCutscene.voiceSpeaker`).
- **slug**: lowercase, letters and digits kept, every other run of characters becomes one `_`, with no `_`
  at either end. `Captain Isolde Brine` becomes `captain_isolde_brine`.
- **normalise**: strip Unity rich-text tags (`<b>`, `</b>`, `<i>`, `<size=..>`, `<color=..>`, `<material=..>`,
  `<quad ..>`), collapse every run of whitespace (newlines too) into one space, and trim the ends. Case and
  punctuation are kept.
- **fnv1a32**: FNV-1a 32-bit (offset 2166136261, prime 16777619) over the UTF-8 bytes of the normalised text.

Example: `Pip` + "Come on, slowpoke! Climb the ladder!" becomes `pip_xxxxxxxx`. See `lines.json` for the real values.

Changing a line's wording changes its key, so the old clip stops playing and the line falls back to the
blips until it is recorded again. That is deliberate, because a clip should never say different words from
the text on screen.

### Lines that are not voiced

- **Lines with a button token** (`{interact}`, `{attack}`, `{jump}`, `{sail}`, `{hop}`, `{helix}`, `{lockon}`).
  The button shown depends on the device, so a recording can't match the text. `VoiceLines.Key` returns
  null for these lines and they keep the blips. In a conversation where only some lines have tokens, the
  other lines are still voiced.
- **Lines filled in at runtime** (`$"...{_netDir}..."`, shard counts). The words change from game to game, so
  no single clip fits. Two of Marigold's salt-count variants ("you've 1", "you've 2") are listed in tier 3,
  because their key matches whenever that count comes up.
- **Lines with no letters** (Pip's "...").
- **HUD hints, tutorials, pickup and item messages**, which are system text, not speech.

## Where speech is routed

- `DialogueBox.Open` and `DialogueBox.OpenTimed` handle almost everything: villagers, the crew, `StoryNpc.Say` and
  `SayTimed` (Chapter One), `CastPresence` (the Sea Elder, the Song Spirit, the Maestro's farewell), the
  Moralith, the Maestro's intro and defeat lines, and the move lessons in `AbilityMoves`. Both methods take an
  optional `voiceSpeaker` that overrides the tag name for the lookup.
- Timed boxes (cutscenes) keep each voiced line up until its clip has finished. The intro also stretches its
  shot timing to fit the longest narration clip.
- `VoiceLines.Speak(speaker, text)` covers lines spoken outside the box: the caption fallbacks for the Maestro
  and for the Maestro's farewell, Pip's muffled call from the cage, Teodor's training praise, and the Moralith's
  fallback.
- `VoiceLines.Narrate(text)` speaks as `Narrator`. It covers the sail-off and "To be continued" beats and the
  Silent Organ approach. The demo ending narrates three epilogue lines (`DemoEnding.narration`) in the
  dialogue box with no name tag, and the thank-you card waits until the narration has finished.
- Lip sync: `DialogueBox.IsVoiced` and `DialogueBox.VoiceLevel` (0..1, the clip's loudness from
  `AudioSource.GetOutputData`) drive the mouths in `Villager` and `CastPresence` and the Moralith's jaw. Unvoiced
  lines still flap the mouth in random syllables while the text types.
- Mix: the voice plays at Asa's voice volume (`GameAudio.voiceVolume * masterVolume * GameAudio.SfxVolume`,
  which the settings menu scales), x1.2, clamped to 1. It isn't muffled underwater, it pauses with the pause
  menu, and the music ducks to 55% while someone speaks (`MusicDirector`).

## Making the clips

1. Rebuild the manifest after any dialogue change:
   `powershell -ExecutionPolicy Bypass -File docs/voice/tools/build_manifest.ps1`
   The script prints any line that is no longer in the code, any key mismatch between the C# and PowerShell
   versions, and any duplicate key. Add new lines to `tools/lines_data.ps1` with a direction and a tagged
   version.
2. For each entry, generate speech with ElevenLabs:
   - model `eleven_v3` (or `eleven_v4`), voice and settings from `casting.json[speaker]`
   - send the `tagged` text, not the plain `text`, because the [audio tags] carry the acting
   - output mp3 at 44.1 kHz
   - credits are about one per character of `tagged`, and the `chars` field gives the count
3. Save each file as `Runtime/Game/Audio/Resources/GRVoice/<key>.mp3`, named exactly by the `key` field.
   Unity imports it, and no code or scene change is needed.
4. Recommended import settings for the clips: Load Type *Compressed In Memory*, *Preload Audio Data* on,
   Force To Mono, Quality ~70.

Budget order: **tier 1** (story, cast, crew, narration) first, then **tier 2** (move lessons), then **tier 3**
(the builder's default villager lines, which Chapter One replaces while it runs, plus the runtime variants).

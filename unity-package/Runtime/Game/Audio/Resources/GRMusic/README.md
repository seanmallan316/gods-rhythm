# GRMusic: the game's music

Put music files in this folder (`Runtime/Game/Audio/Resources/GRMusic`). `MusicDirector` loads them by file name when the game starts. Until a file exists for a state, the game plays a quiet built-in placeholder (pad chords and a light pulse on the beat, with more drive in fights). So you can add tracks one at a time.

## File names

Use lower case. Any audio format Unity imports works (`.wav`, `.ogg` or `.mp3`).

| File name (no extension) | When it plays | If it's missing |
|---|---|---|
| `title` | The title screen flyover | `explore`, then the placeholder |
| `explore` | Walking the island (daytime) | The placeholder |
| `explore_night` | Exploring at night | `explore` |
| `sailing` | On the boat | `explore` |
| `combat` | An enemy is engaged within 15 m of Asa. Combat music stays on for 4 s after the fight ends. | The placeholder (combat mix) |
| `boss` | The Grey Warden is awake (from the moment it rises until it is freed) | `combat` |
| `victory` | A one-shot sting when the Warden is freed. The music dips under it. | A built-in bell flourish |

### Tempo tag (strongly recommended)

Add `_<bpm>bpm` to the name, for example `combat_120bpm.ogg` or `explore_96bpm.wav`.

- While that track plays, the world's beat (on-beat sword hits, parries, the Helix) switches to its tempo. So gameplay stays on the music.
- The tag also lets the track loop on exact bar lines.
- Without a tag, the track starts on a bar line but loops at its own length, and the world stays at 96 BPM. If the song isn't at 96, on-beat timing will feel wrong.
- Suno shows the BPM in a song's details. You can also measure it with any tap-tempo tool.

The placeholder music and the default world tempo are **96 BPM**. Writing the explore track at 96 keeps the beat steady when the music changes.

### Stems (optional, for layered music)

Instead of one full mix, you can give a state up to three stems. They must share one length and one tempo:

```
combat_base_120bpm.wav     always plays (pads, bass)
combat_rhythm_120bpm.wav   joins as things heat up (drums, percussion)
combat_melody_120bpm.wav   joins at high intensity (lead, hook)
```

How intensity works for each state:

- **Explore:** intensity rises as the island's song is restored. In a silenced place you hear only the base. As you restore the song, rhythm and then melody fade in. The music also gets louder.
- **Combat:** more nearby enemies means more layers.
- **Boss:** the full mix plays once the Warden's armour shatters.

If a state has stems and a full mix, the full mix is used only when there's no `_base` stem. Suno's stem export (or any stem splitter) can give you the three files: put drums in `rhythm`, vocals or lead in `melody`, and everything else in `base`.

## Making loops that sit right

1. **Start on the downbeat.** Trim any silence or pickup before beat 1, so the file's first sample is the first downbeat. The director starts every track on a bar line of the world beat.
2. **Use whole bars.** Cut the loop to a whole number of bars, such as 16 or 32. One bar at 120 BPM lasts 2.0 s; at 96 BPM it lasts 2.5 s. With a tempo tag, the length is rounded to the nearest bar. A short reverb tail past the end is fine, because it rings over the next pass.
3. **Make it loopable.** The track repeats while the state lasts, so pick a section whose end flows back into its start. Avoid Suno's fade-out endings. Cut from the middle of the song instead, or use Suno's extend or loop tools.
4. **Leave headroom.** Peaks should sit around -3 dBFS. The director sets the mix level, and players set **Music** volume in the settings menu.
5. **Name `victory` as a one-shot.** It should be 2 to 5 s with a clear ending. It doesn't loop.

## Import settings (Unity)

Select each music file in the Project window and set:

- **Load Type:** Compressed In Memory (or Streaming for files over about 3 minutes)
- **Preload Audio Data:** on
- **Compression Format:** Vorbis, quality about 70
- **Force To Mono:** off

## Dropping in Suno exports

1. In Suno, download the song (WAV is best) and note its BPM.
2. Trim it in an audio editor (for example Audacity) as described in "Making loops that sit right" above.
3. Rename it, for example `explore_96bpm.wav`, and drop it in this folder.
4. Press Play. The Console logs each track it finds, for example `Music 'explore': full mix, 96 BPM, loop 40.00s`. It also warns about any file whose name doesn't match a state.

## For coders

- `MusicDirector.Current` is the playing state.
- Call `MusicDirector.Victory()` to play the sting for other wins, such as a cleared camp.
- Set `MusicDirector.NightProvider = () => yourClock.IsNight;` from a time-of-day system. Without it, night is guessed from the sun light.
- Volumes are `GameAudio.MusicVolume` and `GameAudio.SfxVolume` (0..1).

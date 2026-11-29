# GRFonts: UI typefaces for God's Rhythm

`CelticStyle` (Runtime/Game/UI/CelticStyle.cs) loads these with `Resources.Load<Font>("GRFonts/<name>")`.
Drop the `.ttf` files straight into this folder with exactly these file names (no sub-folders).
Any file that is missing falls back to the next one in its role, then to Unity's built-in font, so
the game runs with none, some or all of them.

| File name (exact)                    | Role in the UI                                                  |
|--------------------------------------|-----------------------------------------------------------------|
| `UncialAntiqua-Regular.ttf`          | Titles, the logo, character name tags, chapter / ending cards   |
| `Cinzel-Regular.ttf`                 | Headings, HUD labels, button-prompt actions, compass letters    |
| `Cinzel-Bold.ttf`                    | Menu buttons, key-coin letters, strong HUD numbers              |
| `CormorantGaramond-Medium.ttf`       | Body text: dialogue, controls, help, card descriptions          |
| `CormorantGaramond-SemiBold.ttf`     | Captions, settings row labels, objectives, stats                |
| `CormorantGaramond-Italic.ttf`       | Subtitles, hints, "Taught by ...", footers                      |

All six are free fonts under the SIL Open Font License (Google Fonts: "Uncial Antiqua", "Cinzel",
"Cormorant Garamond"). Keep each font's OFL.txt next to it if you redistribute the game.

Import settings: leave the defaults (Font Size 16, Rendering Mode Smooth, Character: Dynamic).
Unicode symbols the fonts lack (for example the music note or the tick) fall back to the OS font.

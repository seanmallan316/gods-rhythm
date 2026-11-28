# God's Rhythm: game concept (working title, draft 1)

## The idea behind it
The core premise comes from a short video Sean shared. In it, a speaker describes straightening out a DNA strand and seeing that it looks like a piano keyboard. A keyboard player then played it, and the speaker connects this to Genesis 4:10: "the voice of thy brother's blood crieth unto me from the ground." He reads that as the blood *singing*, and concludes that "your blood is a DNA code with the song of God placed in it."

The game treats this as its artistic and spiritual premise, not as a science claim:

> **In the beginning the Maker sang creation into being, and wrote His song into the blood of every living thing.**

## Pitch
God's Rhythm is a cel-shaded open-sea action-adventure for PC. A young islander can hear the song in living things, and plays them on a living DNA helix that unwinds into a keyboard. The aim is to restore a world whose songs are being stolen.

It has the same *kind* of journey that makes classic island-hopping adventures great:
- a small home island
- a boat and an open sea
- islands with dungeons
- a growing toolkit
- a big, hopeful ending

Everything else is original: the story, characters, world, music and designs.

## Design pillars
1. **Every living thing has a song.** Music is the world's physics: wind, tides, growth, doors, creatures and people respond to melodies.
2. **Restore, don't just destroy.** Corrupted creatures can be defeated, but playing their true song frees them. This is the better path, and it is rewarded.
3. **The sea is the journey.** Sailing is a joy in itself, and wind and weather follow the songs you play.
4. **Feel first.** Movement, combat and sailing are tuned against measured reference numbers (see `docs/reference/`), then improved.
5. **Warm, bright, readable.** A cel-shaded storybook style with modern lighting.

## The Helix: core mechanic
- The hero carries **the Helix**, a relic double strand that untwists into a glowing keyboard.
- **Four keys, one for each DNA base: A, T, C, G.** Each base has its own pitch and colour.
- **Songs are written in codons, groups of three notes**, just as real DNA is read in three-letter codons. That gives 64 possible "words", so songs are short phrases of codons.
- **Learned songs** have world effects:
  - turn the wind
  - make plants grow into bridges
  - calm a storm
  - wake a sleeping guardian
  - reveal hidden paths
  - heal
- **Listening mode:** hold a button to hear a creature's or object's song. Its notes appear as a helix over it, and you can repeat or answer it. This drives the puzzles and the "restore" mechanic.
- **Rhythm layer in combat:** the world has a pulse that you hear in the music. Actions on the beat get small bonuses, such as stronger hits, wider parry windows and faster recovery. Off-beat play is never punished, so the game stays accessible.

## Story outline (original; draft 2)

**Act 1: The Vision**
- **Asa** (a Hebrew name meaning "healer") is a boy who fishes off a small island with his family.
- **The vision:** one night Asa has a vision in his sleep.
  - He sees creation sung into being.
  - He sees the song written into the blood of every living thing as a shining double strand.
  - He sees a dark figure pulling the songs out of the islands one by one.
  - A voice tells him where the Helix lies buried, and that he must carry it to the three Singers.
- **The silence arrives:** the next day, at the island's harvest festival, a grey fog rolls in. The island's old song-tree falls silent and the colour drains from the land, just as the vision showed.
- **The Helix:** Asa follows the vision to the place it showed him and digs up the Helix. When he holds it, he can hear the songs in living things.
- **Guidance:** through the game, Asa's further dreams and visions are what point him to his next destination. They replace a talking companion.

**Act 2: The Three Singers**
- Asa sets sail on a little boat with a sail painted like a musical stave.
- The sea's islands once sang together in harmony, carried by three ancient Singers. Each has been silenced and imprisoned in a dungeon:
  - **Tehom**, the bass. A towering, gentle keeper of the deep, imprisoned beneath the sea. His name is the Hebrew word for "the deep" in Genesis 1:2.
  - **Ilan**, the tenor. A tall, weathered keeper of the forest isles, sealed inside a petrified grove. His name is Hebrew for "tree".
  - **Liora**, the soprano. A keeper of the sky-reefs, caged above the clouds. Her name is Hebrew for "my light".
- Freeing each Singer restores their region's colour and song, and teaches Asa a new Helix song and tool.

**The antagonist: the Unsung**
- He was once the greatest singer in the Maker's choir.
- He wanted to be the composer instead of a voice, so he is gathering every stolen song into a vast **Silent Organ**, to replay creation in his own tune.

**Act 3: The Organ in the Storm**
- With the three Singers free, Asa has a final vision and sails into a permanent storm to reach the Silent Organ.

**Ending**
- Asa doesn't overpower the Unsung. He plays the song first written in the Unsung's own blood.
- The Unsung is offered restoration, and the stolen songs return to creation.

**Themes:** every life matters and carries meaning; what is lost can be restored; humility versus pride; following God's calling.

## Art direction
- **Style:** cel-shaded and storybook-like, with bold shapes, big expressive faces, flat colour bands and clean outlines.
- **Modern 2026 rendering, while staying cel-shaded:**
  - stylized global illumination
  - soft volumetric light shafts
  - painterly clouds
  - fully simulated, stylized ocean with foam and wakes
  - wind-driven grass and trees
  - stylized fire, smoke and water effects
  - bloom on the Helix glow
  - depth of field in cutscenes
- **Signature colour language:**
  - A, T, C and G each have a colour.
  - Living, singing places are saturated.
  - Silenced places drain to grey and come back to colour as their songs are restored.
- **Originality:** all characters, creatures, islands and props are designed fresh. The reference games give mechanics and feel only, never designs.

## Platform and engine
- **Platform:** PC (Windows). Keyboard, mouse and controller.
- **Engine:** Unity 6 with URP (Universal Render Pipeline), chosen by Sean. URP suits a cel-shaded look and runs on modest laptops. Status: waiting on Sean's laptop specs and a Unity install. Unity can't run in the cloud workspace, so building happens on Sean's laptop through Remote Control.

## Reference material
- `docs/reference/wind-waker/` holds measured movement, combat, AI, sailing, ocean, camera and architecture numbers. They come from the public zeldaret decompilation, which contains no Nintendo assets.
- These numbers are a **tuning baseline only**. No code, assets, names, story or level layouts are copied.
- `docs/archive/cobalt-public-research.md` is earlier research for a shelved Cobalt-inspired project.

## Open questions for Sean
- Hero name: keep Asa?
- Tone: how openly Biblical should dialogue be, versus parable-like?
- How big a role should rhythm play in combat: light bonuses (current plan) or a full rhythm-action layer?
- Any music style preferences for the score?

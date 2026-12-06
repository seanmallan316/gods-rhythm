# What the owner wants: decisions and preferences

These are the owner's requests and reactions collected while building the Unity version (November–December 2026). Carry them into the Unreal rebuild.

## The look
**Characters and creatures**
- The owner's main concern: the code-built characters "look nothing like" the concept sheets in `docs/concept-art/`.
- They want every character and creature **as realistic as possible**, matching its sheet "right down to the hairs on their heads".
- Compare each model side by side with its sheet before calling it done. Show a pilot character before doing them all.

**The world: the main target**
The owner made a short AI video and said "this is the graphics I'm looking for". It shows a semi-realistic, Pixar-like tropical island:
- **Light:** warm HDR sun, soft wrapped shading (not hard cartoon bands), strong ambient occlusion and contact shadows, bloom.
- **Materials:** wood with grain, nails and rope lashings; thatched roofs; sand with footprints; cliffs with vines.
- **Water:** turquoise shallows, surf breaking white with spray on rocks and beach, a road of sun glitter.
- **Plants:** dense grass, broad-leaf tropical plants, many palm trees, tall cliffs behind the village.
- **Camera:** low and close behind the hero.

**The sea and sailing**
- Deep saturated blue, dense chop, scattered white crests and lots of glitter.
- The boat pitches and rolls over swells, its bow rising and slapping down, with a curling white bow wave, foam along the hull and a foamy wake.
- The hero stands in the boat with cape or scarf streaming.
- Gulls overhead, towering vine-covered sea stacks, hazy distant islands.

**Clouds and distance:** volumetric, puffy, bright white clouds; atmospheric haze on distant islands; bright midday sun.

**The spirit of it:** "the old-school vibe, but with realistic effects". Bright, saturated and hopeful, never grim.

## Movement and feel
- A snappy run that leans forward with tight turns.
- Rolling, ladder and rope climbing, crouching, ledge grabs, swimming.
- A context action button whose label changes (Attack / Crouch / Let Go and so on).
- White curling wind-streak trails in the air.
- Grass that the sword cuts, spraying blades.
- The measured feel numbers are in `docs/reference/wind-waker/` and in `02-GAMEPLAY-SYSTEMS.md`.

## Story pacing (stage shapes)
The first chapter follows this rhythm, with God's Rhythm's own story and characters:
1. A cosy home-island opening with villagers and small errands.
2. A sword-training tutorial with a mentor.
3. The inciting incident: someone close is taken, here by the silence.
4. A woodland or cliff rescue with the first real fights.
5. Joining a seafaring ally crew (the Tidecallers).
6. A stealth infiltration stage at an enemy fortress (the Hush Fortress).

## Specific requests the owner made
- **Grey Wardens appear only at night.**
- **Nintendo-style controller prompts** on screen (the owner plays with a Nintendo-layout controller).
- **Enemies are freed, not killed.** Playing their true song restores them. This is a core pillar.
- **Rhythm assist** for accessibility: Off, Wide (timing windows ×1.3), Widest (×1.6).
- Characters should be stylised to match their concept sheets (later strengthened to "as realistic as possible", above).

## Story and tone
- The premise is faith-based: the Maker sang creation into being and wrote His song into the blood of every living thing. It's an artistic premise, not a science claim. Treat it respectfully.
- Themes: every life matters; what is lost can be restored; humility versus pride; following God's calling.
- The full outline is in `docs/concept/00-game-concept.md`.

## Working style
- "You do what's best. Don't ask me what I want to do next. Just keep working." Choose the most valuable next task yourself, do it, and report what you did and why.
- Still ask before anything that costs money or credits, publishes something, or deletes things.
- The owner isn't a programmer. Explain results in plain words, and give click-by-click steps when they need to act.
- The owner plays the game themselves, so tests must never leave changes in their real save.

## Things the owner rejected or parked
- Hard cartoon cel-shading on everything: superseded by the realistic direction above.
- A paid AI-agent plugin for game engines (an ad they shared): not needed, Claude Code does that work.
- Fixing Oyo's head in the Unity version was parked "for much later". It becomes moot once characters are rebuilt properly.

## Hardware
- **Old machine** (Unity version): i3-1005G1 laptop with Intel UHD integrated graphics, 1366×768 screen. GPU-bound, about 30 fps in the village on reduced settings.
- **New machine:** a new PC that runs Unreal Engine. Specs not recorded here. Ask the owner, or check with `dxdiag`, before choosing Lumen, Nanite and other high-end features.

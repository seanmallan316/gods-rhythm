# 03 — World, Story and Content (God's Rhythm, Unity 6 source → Unreal Engine 5 rebuild)

Scope: world layout, NPCs and creatures, story flow, world systems that live in `Runtime/Game/World`, how characters and props are built, audio manifest, unfinished content. Player movement, combat rules, enemy AI internals, UI, settings and save are documented elsewhere.

Conventions used throughout:

- Units are metres. Y is up. +X is east, +Z is north (Unity left-handed). Sea level is Y = 0.
- "Bearing" = degrees from +X towards +Z. A place at bearing b and distance d sits at (d·cos b, 0, d·sin b).
- The Home Island transform is at the world origin, so home-island "local XZ" equals world XZ.
- Colours are Unity float RGB (0..1) as written in code unless a hex is given. Values above 1 are HDR.
- "ground" for Y means the object is dropped on the terrain height at that XZ. "fitted" means the builder searches the generated terrain for a suitable spot at build time, so the final position is not a literal in code.
- Source paths are relative to `unity-package/`. `PSB.X.cs` = `Editor/PrototypeSceneBuilder.X.cs`.
- "Not determined" = could not be established from the code read.

Document order: 1 World map · 2 NPCs and creatures · 3 Story flow · 4 World systems · 5 How characters and props are built · 6 Audio manifest · 7 Unfinished / placeholder content.

---

# 1. World map

## 1.1 How the world is made

- The whole scene is built by one editor menu click: `God's Rhythm/Build Prototype Island` (`Editor/PrototypeSceneBuilder.cs`, `Build()`), saved as `Assets/GodsRhythm/Scenes/PrototypeIsland.unity`. There are no imported models: every mesh is generated in code (primitives, lathes, lofted tubes, signed-distance sculpts).
- Other menu items: `Open Prototype Island`, `Build Windows Player` (`GodsRhythmPlayerBuild.cs`), `Trials/Build Realistic Asa` (`AsaRealisticTrial.cs`).
- It is a single seamless level: one ocean, several islands, all loaded at once. House interiors are rooms built 2000 m up in the same level (section 4.9).
- Main random seed 1234; most modules have their own seed.

Build order (`PSB.cs` `Build()`; each step is a `static partial` module):

| # | Step | Creates |
|---|---|---|
| 1 | Sun, ambient, fog, sky | Directional light, trilight ambient, linear fog 120–950 m, gradient skybox |
| 2 | "GodsRhythm Systems" | GameSession, GameAudio, HUD, TitleScreen, DistanceCull, GameFX, WindSystem (yaw 90, strength 0.8) |
| 3 | Home Island | `IslandGenerator` terrain, after `ShapeWilds` plans the wilderness stamps |
| 4 | Ocean | `OceanSystem` 1600 m camera-following grid |
| 5 | Spawn, `BuildVillage`, `BuildLedgeCourse`, `BuildSongTree`, `BuildSongStone`, `BuildSongPlant` | Village and core landmarks |
| 6 | `BuildHuskV2` ×2, `BuildWispV2` ×2, `BuildWardenV2` | Core enemies |
| 7 | `BuildDock`, `BuildBoat` | Home dock and the player's boat |
| 8 | Nature (`BuildTrees/Rocks/Bushes/GroundCover`), `BuildWildlife`, `BuildAtmosphereParticles`, `BuildWorldFX`, `BuildScenery` | Scatter, gulls, butterflies, pollen, wind streaks, tall grass, sea stacks |
| 9 | `BuildPeople`, `BuildGameSystems`, `BuildTraversal`, `BuildAtmosphere`, `BuildInteractables`, `BuildUI`, `BuildAudioFeel`, `BuildLife`, `BuildEnemies`, `BuildWilds`, `BuildFoliage`, `BuildSea`, `BuildMeta` | Villagers, pickups/save, tower + crawl gap, day/night + weather, pots/chests/Shrine Isle, music, sea life, husk camps, wilderness, GPU grass, flotsam + sunken chests, intro/ending |
| 10 | `BuildArchitecture`, `BuildLandform`, `BuildSurf` | Stilt-hut/dock/tower dressing, cliff crescent + tropical plants, surf |
| 11 | `BuildStory`, `BuildFortress`, `BuildCast`, `BuildSongKeys`, `BuildSailing`, `BuildBoatV2Dressing` | Chapter One, Hush Fortress, cast, Song Keys, boat dressing |
| 12 | `BuildMoralith`, `BuildUnderwater`, `BuildSilentOrgan`, `BuildLandmarks`, `BuildMaestroBoss` | Sea dragon, Drowned Choir, Silent Organ, final Singing Stone + Song Tree, boss |
| 13 | `BuildSnowWorld`, `BuildRimewing`, `BuildInteriors`, `BuildPet`, `BuildNeve`, `BuildDarach` | Frostcrown Isles, griffin, house interiors, kitten, axolotl, horse |
| 14 | `BuildPlayerV2`, camera, post-processing, `BuildOptimize`, `BuildLighting`, `BuildSnowWorldLate`, `SeBuildPerformance` | Player, camera, merging, final lighting pass, character LODs |

## 1.2 Text map (not to scale; north is up)

```
                                 N (+Z)
                                   |
        Gull Rock (-350,560)       |      Frostcrown Isles (0,0,1150)  r~128
                                   |      islets A (-185,1190), B (170,1270)
                                   |
                                   |   Twin Needle Little + Sea Stack Cove (109,513)
                                   |          Twin Needle (206,422)
     HUSH FORTRESS                 |
     (-524,0,367)                  |                  SHRINE ISLE (306,0,257) r 60
                                   |                  dock (262,2.5,220); Sea Elder in shallows
                                   |
 Palm Islet (-570,20)       HOME ISLAND                              E (+X)
 --------------------- land centre (0,35) r 137.5 ---------------------------
                        village (0,9,-24) at origin core
            sunken N reef (-180,200)        sunken E shoal (240,-140)
        sunken S ledge (-120,-216)
                                   |          South Stack (184,-346)
   MORALITH (-426,0,-298)          |
   DROWNED CHOIR (-400,0,-336)     |
   sunken far deep (-400,-520)     |                 SILENT ORGAN (849,0,-490)
 Far Spire (-529,-678)             |                 (Maestro boss)
```

## 1.3 Master coordinate table

| Place | X | Y | Z | Approx size | What is there | How reached | Source |
|---|---|---|---|---|---|---|---|
| Home Island (land centre) | 0 | 0 | 35 | land radius 137.5; mesh 412.5 m square | Main island; village on the old core (radius 55 round the origin) | Start | `PSB.Layout.cs`, `IslandGenerator.cs` |
| Player spawn / village | 0 | ground (~9) | −24 | — | Spawn (benchmark (0,9,−24)) | Start | `PSB.cs` |
| Village square | −1 | ground | −28 | — | Path hub, signpost at (1.2, −27.4) | Walk | `PSB.Layout.cs` |
| Cliff crescent | −2 | ground | −30 | radius 24, cliffs 14–30 m tall, bearings 156°–258° | Rock wall behind the village (benchmark "cliffs" (−13,10,8) is a camera spot north-west of the village, not a named constant) | Backdrop | `PSB.Landform.cs` |
| Shrine Isle | 306.4 | 0 | 257.1 | radius 60, peak 8 | Second island: pillar puzzle, sealed chest, Song Key A, husk camp, Sea Elder offshore | Boat, bearing 40°, 400 m | `PSB.Interactables.cs` |
| Shrine Isle dock | ~261.7 | ~2.5 | ~219.6 | 5 planks | Benchmark "dock" (261.7, 2.5, 219.6) is this dock, not the home dock | Boat | same |
| Hush Fortress | −524.3 | 0 | 367.1 | islet 64 × 66 m, keep roof at Y 13.6 | Stealth stage, Song Jar (Pip's song) | Boat, bearing 145°, 640 m; also cutscene sail-off | `PSB.Fortress.cs` |
| Silent Organ | 848.7 | 0 | −490.0 | islet r 108, plinth r 50 at Y 16, balcony Y 79.2, pipes to ~Y 114 | Maestro's lair and final boss | Boat, bearing 330°, 980 m | `PSB.SilentOrgan.cs` |
| Conductor balcony (benchmark "fortress") | 847.0 | 79.25 | −489.0 | r 12.6 | The benchmark labelled "fortress (847,81,−480)" is the Silent Organ's balcony, not the Hush Fortress | No player route | same |
| Frostcrown Isles | 0 | 0 | 1150 | coast r ~110–150; terrain 500 m square | Snow island: abandoned village, frozen lake (Neve), frozen shrine, peak (Rimewing) | Boat, due north ~1150 m | `PSB.SnowWorld.cs` |
| Benchmark "frostcrown" | −12 | 0 | 1110 | — | Point 40 m south of the isle centre beside the village–lake path; no named constant | — | — |
| The Moralith | −426 | 0 | −298 | 82 m serpent, rise radius 90 | Sea dragon guardian | Boat, south-west ~520 m | `PSB.Layout.cs`, `PSB.Moralith.cs` |
| The Drowned Choir | −399.6 | 0 (floor −36) | −335.7 | dive radius 58 | Underwater temple, 3 bells, Choir's Heart | Sail there, dive | `PSB.Underwater.cs` |
| Choir Spire | −415.2 | 1.5 | −346.6 | 7.2 m deck | Tower top above water with steps into the sea | Boat | same |
| Sea stacks (6) | see 1.9 | | | | Scenery columns; one has a secret cove | Boat | `PSB.Scenery.cs`, `PSB.Sea.cs` |
| Sunken treasures (4) | see 1.9 | | | | Chests hauled from the boat | Boat | `PSB.Sea.cs` |
| House interiors (3) | hut X | 2000 / 2090 / 2180 | hut Z | room 5.0 × 4.4 m | Walk-in rooms far above their huts | Door fade-teleport | `PSB.Interiors.cs` |

## 1.4 Home Island terrain (`Runtime/Game/World/IslandGenerator.cs`; parameters in `PSB.cs`, `PSB.Wilds.cs` `ShapeWilds`)

Generator parameters: seed 7, radius 137.5, coreRadius 55, landCentre (0, 35), peakHeight 9, beachHeight 1.1, terraces 2, resolution 400 (≈1.03 m cells), 8 × 8 chunks, wildBase 3.5, highlandCentre (−50, 100), highlandHeight 20, highlandRadius 48, bayBearing −68°, pathWidth 1.6, wildTrackWidth 2. One mesh collider. The component's own comment says it is used "until hand-made islands exist".

Height function:

- Core island (R = 55 round the origin): `coast = 1 + 0.12 sin(3θ + seed) + 0.07 sin(7θ + 1.7·seed)`; `rr = (dist/R)/coast`; `dome = clamp01(1 − rr²)^0.9`; `h = dome·9 + (Perlin(x·0.035 + seed·13.1, z·0.035 + seed·7.7) − 0.5)·2.5·dome`.
- Core terraces: step = (9 + 2)/3 = 3.667; plateaus near Y 1.1, 4.77 and 8.43 joined by smoothstep slopes. The village sits on the top plateau (~9).
- Inside rr < 0.72 the core is used untouched; between 0.72 and 1.0 it blends to the wilderness height.
- Wilderness (relative to (0,35), R 137.5): coast factor `1 − 0.12 cos(3d) − 0.07 cos(7d) + 0.035 sin(11a + 1.3) + 0.02 sin(17a + 4.1)`, d = angle from the bay bearing (carves a bay towards −68°). Lowlands `(3.5 + noise·2.5) · inland`. Ridged hills 6–14 m fade in 70–115 m from the origin. A Gaussian highland lobe adds +20 m at (−50, 100), sigma 48. Softened terraces (strength 0.45 → 0.1 far out). Then level and dig stamps.
- Beach shelf: from rr 0.92 to 1.15 the ground drops by beachHeight + 4. Past rr 1.15 the seabed is `−5.1 − min((rr − 1.15)·90, 30)`; mesh edge drops to −35.

Terrain vertex colours (`ColourAt`): sand (0.97,0.85,0.60), wet sand (0.78,0.66,0.47); grass (0.36,0.68,0.25), dark (0.19,0.48,0.24), sunlit (0.58,0.76,0.26); rock (0.60,0.54,0.50), dark rock (0.44,0.40,0.42); path (0.80,0.66,0.46); wild meadow deep/lush/sunny (0.19,0.42,0.14)/(0.29,0.56,0.19)/(0.45,0.65,0.22); forest floor (0.12,0.25,0.09)→(0.25,0.21,0.12); heather (0.29,0.32,0.18)→(0.42,0.27,0.40); worn track (0.40,0.30,0.19)→(0.53,0.42,0.28); moss (0.20,0.34,0.14)/(0.32,0.42,0.20). Cliff colouring starts at slope 0.24–0.36. Island material: toon, vertex colour, shade (0.68,0.68,0.80), band softness 0.16, threshold 0.42, ambient 0.22.

Paths (painted earth, width 1.6; XZ polylines):

| Path | Points |
|---|---|
| Spawn → square → west hut | (0,−24) → (−1,−28) → (−4,−30.5) |
| Square → east hut | (−1,−28) → (5,−31) |
| Square → far-west hut | (−1,−28) → (−11,−26.5) |
| Spawn north | (0,−24) → (1,−17) → (2,−10) |
| To Singing Stone | (1,−17) → (−7,−16.5) → (−9,−13) |
| To ledge course | (0,−24) → (9,−22) → (12,−20) |
| East meadow | (2,−10) → (18,−6) → (34,−2) → (48,0) |
| To dock | (5,−31) → (12,−40) → (21,−50) → dock |
| To ridge start | (48,0) → (66,14) → (84,34) |
| North to woods and highland | (2,−10) → (10,4) → (14,18) → (16,34) → (10,52) → (−4,70) → (−28,90) → (−46,102) |

Wild tracks (worn earth, width 2): East (84,34) → ridge entry. West (−4,70) → (−28,64) → (−56,50) → (−80,34) → sea cave. Husk meadow link (−46,8) → (−62,22) → (−80,34). Ruins (−62,22) → (−70,−5) → ruins gate. Falls (−46,102) → falls viewpoint. Old trail loop (−4,70) → (10,84) → (20,100) → (8,118) → (−12,110) → (−28,90).

## 1.5 Home Island: village and core landmarks

| Thing | X | Z | Details | Source |
|---|---|---|---|---|
| Hut 0 "Blue-shutter Cottage" | −4 | −31 | Stilt hut, shutter paint (0.34,0.52,0.60) | `PSB.cs` `BuildVillage`, `PSB.Architecture.cs`, `PSB.Interiors.cs` |
| Hut 1 "Red-shutter Cottage" | 6 | −32.5 | paint (0.56,0.30,0.26) | same |
| Hut 2 "Green-shutter Cottage" | −12 | −27 | paint (0.42,0.54,0.36) | same |
| Village signpost | 1.2 | −27.4 | Post 2.45 m; three arms reading "Dock", "Lookout", "Singing Stone" | `PSB.Architecture.cs` |
| Lanterns | (1.5,−26), (−3,−28.2), (2.4,−30.2) | | Pole 2.2 m with glow sphere; light at night | `PSB.cs` |
| Fences | (−15,−31)→(−7,−35.5); (9.5,−35.5)→(13,−29) | | Posts 0.95 m every ~1.6 m | `PSB.cs` |
| Washing line | (−8.5,−35.6)–(−3.8,−36.8) | | Rope at 1.75 m, 5 cloths | `PSB.cs` |
| Breakables (village) | pots (−2.4,−33.6) tall, (3.8,−28.4) round, (9.4,−29.6) tall, (3.0,−25.6) round; barrel (−9.0,−29.8); crate (−15.5,−28.6) | | See 4.7 | `PSB.Interactables.cs` |
| Singing Stone | −9 | −16 | 2.85 m carved menhir, yaw 150; phrase "GAC" | `PSB.Landmarks.cs`, `PSB.cs` |
| Song Tree | 2 | −6 | Three-strand helix trunk to 8.8 m, canopy r ~7.3 | `PSB.Landmarks.cs` |
| Chest `song-tree` | 2.4 | −2.1 | 8 Song Shards, hidden by bushes behind the tree | `PSB.Interactables.cs` |
| Song Plant seed | −8 | −12 | Grows a leaf ramp to the Lookout Pillar | `PSB.cs` `BuildSongPlant` |
| Lookout Pillar | −16 | −12 | Stone cylinder ~3 m dia × 4.8 m | same |
| Ledge course | 14 … 26.8 | −20 | 5 stone blocks 2.4 × 2.4, heights 0.25 / 0.5 / 0.95 / 1.5 / 2.6 m; chest `ledge-top` (5 shards) on the 2.6 m block at (27.4, −20) | `PSB.cs`, `PSB.Interactables.cs` |
| Lookout Tower | first fit of (−17,−21), (16,−29), (−18.5,−32), (12,−38.5), (−6,−41.5), (−21,−15) | | Deck 6 m up, 3.4 m square, ladder faces the square; fitted | `PSB.Traversal.cs` |
| Crawl Rock | first fit of (20.5,−25.5), (20.5,−14.5), (31.5,−23), (9,−15), (−20,−8) | | 3 m crawl gap, 0.85 m clearance; fitted | `PSB.Traversal.cs` |
| Training Ground | fitted near the village (see section 3.9) | | Teodor's ring with dummies | `PSB.Story.cs` |
| Home dock | fitted: walk from (−1,−28) along (1,0,−1)/√2 until terrain < −0.4 | | 4 planks 2.2 × 0.12 × 1.3 at Y 0.35; sign "Boat Mooring"; cargo barrel/crate/pot; signpost "FROSTCROWN ISLES\nfar to the north" | `PSB.cs` `BuildDock`, `PSB.Architecture.cs`, `PSB.SnowWorld.cs` |
| Player boat | dock shore + 5 m along the dock | | See 1.8 | `PSB.cs`, `PSB.BoatV2.cs` |
| Waterfall (coast) | fitted on the north-west coast | | Lip 5.2 m, width 1.6 | `PSB.Life.cs` |

Stilt hut build (`PSB.Architecture.cs`): 3.4 × 3.0 m, walls 2.3 m, floor raised 0.8 m on stilts, steep thatch roof (7 courses, pitch 1.25), porch 2.6 × ~1.03 with stairs, door 0.96 × 1.84 with Z-brace, shuttered side windows with flower boxes, chimney smoke. Colours: wall boards between (0.60,0.53,0.44) and (0.64,0.47,0.31); logs (0.50,0.40,0.30); thatch fresh (0.92,0.75,0.42), old (0.64,0.56,0.42); rope (0.80,0.68,0.46); iron (0.20,0.19,0.20). Each hut faces the square. Hut ownership (which villager lives where) is not set in code.

Singing Stone build (`PSB.Landmarks.cs`): height 2.85, half-width 0.95→0.62, half-depth 0.6→0.4, slight lean. Carved front: Celtic double helix, three music staves with notes, treble clef, three spirals. Four gem sockets at Y 0.75/1.25/1.75/2.25, top to bottom red (A), gold (T), blue (C), green (G); gems and halos are hidden until the stone is restored; point light (1,0.9,0.75) 1.3, range 5. Rock (0.55,0.53,0.49)/(0.4,0.37,0.33); carving (0.72,0.6,0.42)/(0.86,0.74,0.52); moss (0.3,0.41,0.14). Matches concept sheet `docs/concept-art/props/singing_stone.png`.

Song Tree build (`PSB.Landmarks.cs`, object "Song Tree (silenced)"): three strands twisted as a helix (0.95 rad/m), bark (0.3,0.2,0.13)/(0.56,0.41,0.27), glowing gold staff band (1,0.78,0.36) from Y 0.9 to 4.4; 6 boughs, 10 roots; canopy of 74 clumps coloured across X from red (0.86,0.2,0.13) → gold (0.98,0.62,0.13) → blue (0.2,0.46,0.95) → green (0.36,0.68,0.2); six-petal glowing flowers in 4 colour groups; hanging chimes/crystals/triskele rings in bronze (0.8,0.56,0.27); 4 rune stones with a carved triquetra. Matches `docs/concept-art/props/song_tree.png`.

Cliff crescent (`PSB.Landform.cs`): 11 front columns (height 14–30 m), 10 back columns (12–26 m), 8 foot masses; stratified elliptical rings, crevices, vine curtains, cliff-top palms. Colours light (0.80,0.79,0.77), dark (0.47,0.47,0.50), mossy top (0.50,0.56,0.40). Also places monstera, elephant-ear, banana and fern clusters along paths and huts, 15 beach coconut palms and 7 village palms (5.2–8 m, climbable).

Core scatter (`PSB.cs`): up to 70 trees within 57.75 m of the origin (palm near beaches, pine above 6.5 m, broadleaf otherwise), 90 rocks on the shore ring, 70 bushes (45% with Helix-coloured flowers), ground-cover tufts and flowers. Exclusion zones ("reserves") keep scatter off spawn, huts, landmarks, enemies and dock.

## 1.6 Home Island: wilderness (`PSB.Wilds.cs`)

| Area | Target XZ | Size | Contents | How reached |
|---|---|---|---|---|
| North Woods | (0, 95) | wood r 46 | Dense forest, up to 16 old oaks, stream, loop trail, fireflies, songbirds | North path to the fork at (−4, 70) |
| Highland pinewood / copses | (−60,124) r 30; (42,122) r 22; (64,92) r 20; (−98,70) r 18 | | Extra woods | Off the north path |
| West Highlands lobe | (−50, 100) | r 48, +20 m | Heather moor at (−56,104) r 30 | North path |
| Highland Falls | (−34, 112), fitted ±14 m | pool r 3.6 | Cliff column 7.5 m, waterfall, pool, stream with stepping-stone fords running to the sea or a pond; skipped entirely if no slope fits | Path end (−46,102) then track |
| East Ridge standing stones | (90, 45), fitted within 24 m | plateau r 13 | Ring of 9 menhirs (2–3 m, one fallen) with carved spirals; chest `wilds-ridge-stones` (12 shards) on a plinth at the centre; lookout slab + "LOOKOUT" signpost | Path to (84,34) then east track |
| Singers' Ruins | (−72, −55), fitted within 26 m | sunken floor r 16 | 3-tier amphitheatre, Humming Stone (3.3 m, glowing triskele (0.55,0.85,1.0)), brazier, 3 arches, broken walls, chest `wilds-ruins` (15 shards), 3 husk guardians | Ruins track via (−62,22), (−70,−5) |
| Sea Cave | (−105, 15), fitted on the west coast | tunnel 15 m long, 4.6 wide, 3.3 high | 5 sea cliffs (9–13 m), glowing crystals (0.45,0.95,0.85), tall pot with a Piece of Heart (`wilds-sea-cave`), 2 pots | West track |
| Flower meadows | (68, 8) r 24; (−84, −14) r 20 | | Butterflies | Open ground |
| Husk Camp West | (−30, −5), fitted ±9 m | | 2 husks + 1 shield husk, tent, totem, camp chest | West meadow |
| Darach's glade | (−28, 38), fitted | ring r 7.2 | Standing stones, spring pool, fireflies, the horse Darach; 4 sweetroots nearby | Off the north path |
| Starfall crater | (−3, 33) | r 1.5 | Appears at night after Pip's rescue; the kitten Purr | North of the village |
| Grey Warden clearing | (4, 28) | 10 m clear arena | The Grey Warden; Pip's cage; Song Key G at (4, 31.5) after the Warden is freed | North path |

Scatter targets on the outer land: 540 trees, 26 palms, 10 fallen logs, 130 rocks, 170 bushes, 260 ferns, 80 mushroom clusters (20% glowing), 300 heather clumps, 420 wildflower clusters.

Wilderness signposts (board text; walking up shows a HUD message — messages verbatim in section 2.10): (−4,70) "WEST HIGHLANDS\nSEA CAVE"; (−2.5,73) "NORTH WOODS\nOLD TRAIL"; (84,34) "EAST RIDGE\nOLD STONES"; (−54.8,15.7) "SEA CAVE\nSINGERS' RUINS"; (−62,22) "SINGERS' RUINS"; (−46,102) "HIGHLAND FALLS"; cave end "SEA CAVE"; ruins gate "RUINS OF THE\nOLD SINGERS"; ridge "LOOKOUT".

## 1.7 Shrine Isle (`PSB.Interactables.cs` `InteractablesShrineIsle`)

- `IslandGenerator` seed 23, radius 60, peak 8, beach 1.0, no terraces. Song Zone `shrine-isle` (starting song 0.35, radius 90). Calm water radius 75.
- Dock: 5 planks towards home, sign "Shrine Isle". Dirt path to the hilltop. 12 palms, 18 rocks, 22 bushes.
- Hilltop shrine S at the isle centre: stone disc 11 m across, 2 steps towards the dock; stone gate (posts 0.42 × 2.6, lintel 3.6 m) 4.2 m behind the centre at ≈(309.6, 259.8); lectern 2.7 m on the dock side at ≈(304.4, 255.4); 2 pots.
- Song Pillar puzzle `shrine-isle`: three pillars 3.0 m apart, notes left to right T ≈(304.7, 259.6), C ≈(306.7, 257.3), A ≈(308.6, 255.0). Solution order C, A, T. (Rules in 4.6.)
- Sealed chest `shrine-isle` ≈(309.0, 259.2): Heart Container; unsealed by the puzzle. Song Key A (red) appears under the gate when solved.
- "Husk Camp Island 2" (`camp-island2`): 1 husk + 1 shield husk, 16.8–33.6 m from the centre (fitted).
- The Sea Elder stands in ~0.75 m of water off the home-facing beach, roughly (294, −0.75, 198) (fitted).

## 1.8 The sea, the boat, and sea content

Ocean (`Runtime/Game/Ocean/OceanSystem.cs`, material in `PSB.cs`): 1600 m square camera-following grid (250 × 250 cells, denser at the centre), sea level 0, camera far clip 1600. No world bounds or turn-back logic was found.

Waves — 4 Gerstner waves (`Runtime/Core/Ocean/GerstnerWaves.cs`):

| # | Direction (X,Z) | Wavelength | Amplitude | Steepness | Phase |
|---|---|---|---|---|---|
| 0 | (1, 0.25) | 38 m | 0.55 m | 0.55 | 0 |
| 1 | (0.6, 1) | 24 m | 0.35 m | 0.50 | 1.3 |
| 2 | (−0.4, 1) | 14 m | 0.18 m | 0.45 | 2.1 |
| 3 | (1, −0.7) | 8 m | 0.08 m | 0.40 | 4.0 |

Angular speed `w = sqrt(9.81·k)`, `k = 2π/L`. Calm zones scale all amplitudes to 0.35 near: home (0,0,35) r 170, Shrine Isle r 75, the cove sea stack r 60, the Frostcrown root and its dock.

Ocean material (shader `GodsRhythm/Ocean`): base (0.12,0.45,0.70) #1F73B3; shallow (0.30,0.86,0.80) #4DDBCC; deep (0.02,0.19,0.50) #053080; depth fade 7; horizon (0.72,0.88,1.0) strength 0.65; sky zenith (0.20,0.47,0.92), env reflection 0.5; Fresnel power 5; spec (1.25,1.15,0.95) size 0.02; refraction 0.9, clarity 2.4; SSS (0.08,0.72,0.62) 0.6; shore foam width 3.2; crest foam threshold 0.74; whitecaps 0.5. Surf (`PSB.Surf.cs`): lagoon colour (0.34,0.93,0.84), surf depth 2.0, period 7.5 s, break depth 0.72, face colour (0.45,1.0,0.88); foam rings round Home (400 segments, width 2.6) and Shrine Isle (160, 2.2); spray emitters on rocks and steep coast (700 droplets, 180 mist, audible to 45 m).

The player's boat (`PSB.cs` `BuildBoat`, `PSB.BoatV2.cs`; concept `docs/concept-art/props/boat_*.png`). One boat only; it has no name in code.

- Clinker double-ended Norse hull, 3.3 m long (stern Z −1.65, bow +1.95), beam 1.55 m, 8 strakes per side: 2 cream (0.94,0.88,0.74)/(0.91,0.85,0.70), 2 blue (0.20,0.50,0.74)/(0.17,0.45,0.69), 4 red (0.70,0.18,0.13)→(0.58,0.14,0.10); iron rivets; gold three-strand knotwork panels.
- Carved gold dragon-head stem (to Y 1.6) with red mouth, teeth, horns, frills; spiral-scroll stern post (to Y 1.15).
- Mast 4.0 m at Z 0.55; one square sail in cloth (0.95,0.89,0.74) with four wavy ink stripes (0.16,0.14,0.16) (music-staff motif), laced to yard and boom; red pennant (0.86,0.15,0.12).
- Interior: 8 ribs, floorboards, 2 thwarts, iron-banded chest, rope coil, 4 mooring rings, starboard steering oar.
- Gameplay parts: hull collider 1.5 × 0.55 × 3.2, seat at (0, 0.02, −0.8), bow spray and wake emitters. A flock of 5 gulls follows it.

Other sea content (`PSB.Sea.cs`, `PSB.Scenery.cs`):

| Item | X | Z | Details |
|---|---|---|---|
| Twin Needle | 206.0 | 422.4 | Sea stack h 62, r 11 |
| Twin Needle (Little) | 108.9 | 512.5 | h 34, r 8. Hosts the "Sea Stack Cove": rock ledge at Y 0.9, wooden "Cove Jetty", 6.3 m ladder, hidden plank alcove at Y 7.2 with chest `sea-stack-alcove` (8 shards) and Song Key C (blue) |
| Gull Rock | −349.7 | 559.7 | h 48, r 15 |
| Palm Islet | −569.7 | 19.9 | Low green islet h 26, r 30 |
| Far Spire | −529.5 | −677.7 | h 70, r 17 |
| South Stack | 184.0 | −346.1 | h 38, r 10 |
| Sunken `sunken-east-shoal` | 240 | −140 | 4 shards |
| Sunken `sunken-north-reef` | −180 | 200 | 4 shards |
| Sunken `sunken-south-ledge` | −120 | −216 | 5 shards |
| Sunken `sunken-far-deep` | −400 | −520 | 12 shards ("grand") |
| Flotsam | ring 195–700 m round (0,35) | | 22 drifting pieces: 9 barrels, 9 crates, 4 driftwood (random seeded positions) |

`PSB.Sailing.cs` contains no routes or waypoints; it only adds the bow wave and the boat's gull flock.

## 1.9 The Drowned Choir (`PSB.Underwater.cs`, runtime `Runtime/Game/Underwater/*.cs`)

- Root at (−399.6, 0, −335.7), 46 m beside the Moralith. Local +Z faces home: world = centre + x·(0.5732, 0, −0.8194) + z·(0.8194, 0, 0.5732). Decor is hidden beyond 190 m.
- Seabed mesh 168 m square: basin floor −36 (r 23–34), rim rising to −9 (r 34–60), outside falling to −62, trench pit to about −44 at local (8, −34). Sand (0.76,0.72,0.58)→(0.88,0.83,0.67).
- Temple: 3 round tiers (r 16 / 13.5 / 11, tops −35.5 / −34.8 / −34.1), front stair, colonnade of 14 slots on r 8.3 (7 m columns, some broken), round sanctum (r 4.72, 6 m walls, dome with oculus), rolling stone door at local (0, −32.4, 4.75) with a glowing double-helix carving (1,0.8,0.45), reward "The Choir's Heart" at local (0, −32.05, 0). 6 stone singer statues (~3 m) on the middle tier plus one toppled.
- Choir Spire: square tower 5.6 m from Y −37.5 to a belfry deck at Y 1.5 with an empty bell frame; 12 steps down into the sea.
- Three drowned bells in stone frames: `kelp` world (−406.6, −310.1) 293.7 Hz glow (0.45,0.95,0.60); `coral` (−375.8, −347.1) 246.9 Hz glow (1,0.62,0.55); `trench` (−422.9, −361.7) 196 Hz glow (0.45,0.72,1). A Helix song within 6.5 m rings a bell; 3 bells roll the sanctum door open.
- 5 air vents, 6 hidden air bubbles (`choir-1`…`choir-6`, +20 s breath each), 3 kelp forests, coral gardens, god rays, caustics, fish schools (tang 16, sardine 22, striped 12, blue 14, grouper 6), 6 "silence jellies" (touch = 1 quarter-heart, calmed by a Helix song within 7 m).
- Limits (`UnderwaterZone.cs`): dive zone radius 58, deepest −47, breath 60 s base (max 180 s), fog fully dark at 42 m. Reward: +1 heart and 15 shards, flag `underwater:choir-heart`.

## 1.10 Hush Fortress (`PSB.Fortress.cs`; concept `docs/concept-art/locations/hush_fortress_views.png`)

- Root (−524.3, 0, 367.1), seed 4141. Local +Z points away from home; world = root + lx·(0.5736, 0, 0.8192) + lz·(−0.8192, 0, 0.5736). Tier heights: rock 2.5, courtyard 2.6, terrace/wall-walk 7.6, keep roof 13.6.
- Islet: superellipse sea stack 64 × 66 m, wind-bent pines on the rim.
- Dock: plank pier local x 4.5..7.5, z −52..−42 at Y 1.0 (pier end world ≈(−478.2, 1.0, 342.2)), stone ramp up to Y 2.6.
- Outer strip (local z −34..−21.6): open rock shelf swept by a searchlight; crates; Checkpoint 0.
- Curtain wall (front at local z −21.6..−20, Y to 7.6) with three ways in: (1) main gate at local x 4..8 (portcullis raised, doors open, two gate towers to Y 10.8); (2) culvert crawl at local (−14, 3.2, −20.8), 0.85 m high; (3) wall ladder at local (−19, 2.5, −21.6), 5.1 m.
- Courtyard (local x ±22.4, z −20..4): crates, 2 patrolling sentries, searchlight. Up via Terrace Ladder (local (−12, 2.6, 4), 5.0 m) or Terrace Ramp (local x 16.5..20).
- Rampart terrace (local z 4..25, Y 7.6): Checkpoint 1, 2 sentries, searchlight. Up via Keep Ramp (west) or Keep Ladder (local (9, 7.6, 15), 6.0 m).
- Keep roof (local x ±9, z 10..24, Y 13.6): Checkpoint 2, 1 sentry, searchlight, 2 gagged-bell frames, the silence Beacon (4 pillars, orb at Y 21.55) and the Song Jar on a plinth at local (0, 14.62, 17) = world ≈(−538.2, 14.62, 376.8).
- Enemies: 5 Hush Sentries (patrol loops; sight 7–10 m, half-angle 42–46°) and 4 sweeping searchlights (range 26–32 m, period 9–13 s). 13 tall-grass hiding spots and 9 hiding barrels.
- No keys, locks or boss here. Colours: slate wall (0.30,0.305,0.33), dressed blocks (0.33,0.335,0.36)→(0.47,0.47,0.48), paving (0.48,0.49,0.52), brass (0.82,0.62,0.30), iron (0.27,0.28,0.31), searchlight (0.82,0.88,1.0), black swallow banner cloth (0.075,0.075,0.09) with white swallow (0.90,0.90,0.88), silence orb (0.55,0.56,0.64), song glow (1.0,0.80,0.45).
- Stage text and flow: section 3.11.

## 1.11 The Silent Organ (`PSB.SilentOrgan.cs`, `Runtime/Game/World/SilentOrgan.cs`; concept `docs/concept-art/locations/silent_organ_*.png`)

- Root (848.7, 0, −490.0), seed 7340, facing home: world = root + lx·(0.5, 0, 0.866) + lz·(−0.866, 0, 0.5).
- Islet: dark rock to r 108 with 44 surf rocks and crags.
- Sea landing 20 m wide at local z 95.7..108, Y 1.4 (world ≈(760.4, 1.45, −439.0)), braziers and bollards.
- Grand stair: 42 steps, 14 m wide, from local z 95.7 (Y 1.4) up to z 49.5 (Y 16).
- Plinth: drum r 50, floor Y 16, 30 arcade bays with warm windows, parapet, braziers.
- Case: 76 m wide × 55 m deep block from Y 16 to 40, solid except the gateway recess. Gateway: pointed arch 12 m wide, gate towers to Y 44, pediment with a gold Celtic triquetra.
- Console in the recess at local (0, 17.2, 19.6): 3 ivory manuals, stop knobs, pedalboard, bench, 13 silver display pipes, warm light.
- Tower r 9.6 from Y 40 with the conductor's balcony (r 12.6) at Y 79.2 and a gold treble-clef ring (r 7.4) centred at Y 88.4.
- Pipe ranks on top of the case (bases Y 39.8): lengths 12–74 m, radii 1.1–3.2 m, every third pipe steel, the rest black; tallest tops ~Y 114. Exact pipe count is computed at build (not determined).
- Chained glass song jars (comment says 14; listed groups sum to 16), each ~4.2 m tall, glowing in the four note colours; 2 swallow banners and 4 treble-clef banners.
- Storm: ring of 58 dark clouds r 150 at Y 135, lightning every 4–11 s, grey mist puffs from pipe tops on the beat (fallback 96 BPM).
- Colours: stone (0.25,0.25,0.27)/(0.16,0.16,0.18), black pipes (0.055,0.06,0.07), steel (0.50,0.53,0.58), silver (0.80,0.82,0.86), gold (0.88,0.68,0.30), flame (1,0.55,0.20), jar glow (1,0.80,0.40).
- Boss arena (`PSB.MaestroBoss.cs`): ring radius 12 on the plinth in front of the gateway, centre world ≈(815.4, 16.05, −470.8); boss checkpoint ≈(808.4, 16.1, −466.8); intro trigger = within 9 m of the console anchor ≈(826.6, 16.05, −477.3). Encounter in section 3.12.

## 1.12 Frostcrown Isles (`PSB.SnowWorld.cs`, `Runtime/Game/World/SnowRegion.cs`)

Root (0, 0, 1150), seed 9157; world = local + (0, 0, 1150). No concept sheet for the location. Route: sail due north; a signpost at the home dock gives the hint. No gate or unlock.

| Feature | Local XZ | World XZ | Details |
|---|---|---|---|
| Coast | — | — | r = 128 × (1 + 0.10 sin(3θ+0.7) + 0.06 sin(5θ+2.1) + 0.035 sin(9θ+0.3)); beaches south, sea cliffs north |
| Dock | x 12, south shore | (12, ~1005–1020) | Pier 2.4 × 15 m, 2 lanterns, "FROSTCROWN\nISLES" signpost (exact z fitted) |
| Abandoned village | (12, −76) | (12, 1074) | Terrace r 24. Lodge 8 × 6 m at +(0,11); cabins at +(−14,−1), +(14,−3), +(−8,−14); 4 lantern posts; cold fire pit; woodpiles; red sled; "FROSTCROWN\nLODGE" signpost at +(2.6,−16). No NPCs, no enemies |
| Frozen lake | (−56, −8) | (−56, 1142) | r 24, walkable ice at Y 7.4; frozen waterfall on the north bank; Neve's ice hole ~14 m from the centre at bearing ~225° ≈ world (−66, 7.4, 1132) |
| Frozen shrine | (72, −22) | (72, 1128) | Snow-capped rock dome r 13, h 10.5; ice grotto inside; pillar puzzle `frostcrown-shrine` (pillars G, A, C; solution A, G, C); sealed chest `frostcrown-shrine` (Heart Container) |
| Main peak "Frostcrown" | (18, 40) | (18, 1190) | Summit ~70 m; the Rimewing's perch (fitted within ±14 m) |
| Shoulder peak | (−44, 66) | (−44, 1216) | +28 m |
| Islet A (wooded) | (−185, 40) | (−185, 1190) | r 30, h 13, 16 pines |
| Islet B (ice spires) | (170, 120) | (170, 1270) | r 24, h 22, 17 m ice prism + 8 spires |

Paths: dock → village via (12,−90); village → lake via (6,−70), (−18,−54), (−36,−36); village → shrine via (20,−72), (44,−56) to the shrine door at ≈(59.4, −33.4). Nature: up to 230 snow-laden pines, 60 boulders, 70 drifts, crystal clusters. Song Zone `frostcrown-isles` (starting song 0.85, radius 230). Colours: snow (0.97,0.98,1.0), shade (0.80,0.86,0.96); ice pale (0.84,0.94,1.0), deep (0.46,0.70,0.95); lake ice (0.62,0.82,0.96) alpha 0.62; pine needles (0.17,0.33,0.27); logs (0.48,0.33,0.22); lantern glow (1.0,0.68,0.32); crystal glow (0.45,0.85,1.0). Snow effects in section 4.10.


---

# 2. NPCs and creatures

Dialogue is copied verbatim from source. Tokens in braces (`{interact}`, `{attack}`, `{jump}`, `{hop}`, `{sail}`, `{helix}`) are replaced at run time with the bound key name; lines containing a token have no voice recording. "Voiced" means a matching mp3 exists (section 6).

Shared behaviour:

| Component | Source | Behaviour |
|---|---|---|
| `Villager` | `Runtime/Game/World/Villager.cs` | Capsule collider plus kinematic body. Talk range 2.2 m (default). Notices and turns to Asa within `noticeRange` (default 5.5 m), turn speed 6. Ambles inside `wanderRadius` at `walkSpeed`, pausing `idleSeconds` (random range). Breathing scale, step bounce, blinking lids, brows, closed/open mouth swap while text types (driven by voice loudness when a recording plays). Three dialogue sets: `lines`, `linesAfterStone` (any Singing Stone restored), `linesAfterWarden` (any Grey Warden freed; wins over the stone set). |
| `StoryNpc` | `Runtime/Game/Story/StoryNpc.cs` | Story handle on a Villager: id, replace lines, scripted `Say` / `SayTimed`, `PlaceAt`, `WalkTo` (ground-following, lean 4 degrees), `GoHome`, `Freeze`, `HoldStill`. Shows a bobbing gold "!" coin over the head (visible within 45 m) while `HasNews`. Raises `Talked` when a player-started conversation closes. |
| `CastPresence` | `Runtime/Game/Story/CastPresence.cs` | Stationary story character: bob, breath, sway, glow pulse, blink, mouth swap, head nod, turns to Asa within `faceRange`; optional appear-after-stone or vanish-after-jar; optional conductor baton on a 4-beat pattern and beat-timed mist. |

## 2.1 The villagers (home island village)

Sources: `Editor/PrototypeSceneBuilder.People.cs` (placement, default lines), `Runtime/Game/Story/ChapterOne.cs` (stage lines), `Runtime/Game/Player/AbilityMoves.cs` (lessons). Concept sheets: `docs/concept-art/characters/pip_*.png`, `marigold_*.png`, `teodor_*.png`. Each is first sculpted with the character kit and then replaced by the stylised body built from the concept sheet (`AsaRealisticTrial.BuildVillagerBody`, flags `UseStylisedPip/Marigold/Teodor = true`); see section 5.

| | Marigold | Old Teodor | Pip |
|---|---|---|---|
| Object name | "Villager - Marigold (baker)" | "Villager - Teodor (fisherman)" | "Villager - Pip (kid)" |
| Story id | `marigold` | `teodor` | `pip` |
| Role | Baker; gives the sea-salt errand; teaches Rolling Leap | Old fisherman, Pip's grandfather, former owner of Asa's staff; net errand, training, teaches Wall Kick | Child; tower errand; is abducted and rescued; teaches Echo Leap |
| Home position (x, z) | (-6.5, -27.2), between the west cottages, facing the square (-1, -28) | (6.6, -22.6), on the east path, facing Asa's spawn (0, -24) | (0.7, -20.6), just up the hill path from the spawn, facing it |
| Name colour | (1, 0.62, 0.66) | (1, 0.80, 0.22) | (0.45, 0.78, 1) |
| Voice blip pitch | 1.65 | 1.25 | 2.4 |
| Wander radius / walk speed | 1.8 m / 0.7 m/s | 1.2 m / 0.55 m/s | 2.6 m / 1.5 m/s |
| Idle pause | 3 to 7 s | 4 to 9 s | 1.2 to 3.5 s |
| Notice range | 5.5 m | 5.5 m | 6.5 m |
| Look (from the builder comments) | Plump and rosy, curly red hair in a bun under a cream headscarf with flowers, flour on her cheeks, rose-pink dress with an embroidered leaf-vine hem over a cream petticoat, puffed sleeves, flour-dusted cream apron with a big bow, striped tea towel, short brown boots, a scored round loaf | Wave-motif shawl, wicker creel, fishing rod with a glass float in a rope net and a hook (full sheet: `teodor_*.png`) | Wild spiky red hair, freckles, green eyes, big open grin; burlap vest (olive front, brown back) over a frayed linen tunic, wide belt with brass buckle and pouch, rolled brown shorts, cream shin wraps, leather sandals; a four-blade pinwheel on his back in the sculpted version |
| Voice direction (casting notes) | Warm West-of-Scotland baker | Scottish old islander | Young boy |

### Marigold: dialogue

Chapter One stage lines (`ChapterOne.MarigoldLines`):

| When | Lines |
|---|---|
| Morning, errand not asked | "Asa! There you are, sleepyhead. Did you hear it last night? Not a whisper. Even the gulls held their tongues." / "And now my dough won't rise. It needs a pinch of sea-salt and a song, and I'm out of both." / "Be a dear and fetch me three pots of sea-salt from the crates by the east dock? Three, mind. I'll have something warm for you." |
| Morning, fewer than 3 pots | "Three pots of sea-salt, dear - you've {n}. They're stacked on the crates by the east dock." (n filled at run time; not voiced) |
| Morning, 3 pots brought | "Oh, you angel! Three pots, and not a grain spilled." / "Here - a warm roll for the road. Heroes run on bread, you know." |
| Morning, errand done | "Off you go, dear. And see if old Teodor's found that net of his - he's been grumbling all morning." |
| Training | "Teodor's out at his training ground. Mind he doesn't make you do push-ups." |
| Lookout | "Pip's been up that tower since sunrise. Tell him to come down for a roll, would you?" |
| Abduction cutscene | "Pip! Oh, mercy, mercy - they've carried him off north!" |
| Rescue | "Please, Asa... bring our Pip home. I'll keep the oven warm." |
| Sailors and later | "Sailors! Singing ones! I've not heard a shanty since I was a girl." / "Bring them up for bread before you go, dear. Singers are always hungry." |

Lesson, Rolling Leap (available once `ch1:salt-done`): "Oh, and Asa - before you dash off. You're forever tumbling about like a dropped loaf, aren't you?" / "When I was a girl I won the harbour-gap race three summers running. The trick is to roll, then spring up out of the roll before it's done." / "Roll with {hop}, and press {jump} while you're still tumbling. You'll fly twice as far. And don't tell Teodor - he still thinks he won."

Builder default sets (`PrototypeSceneBuilder.People.cs`; see 3.10 point 5 for when they can be heard):
- Default: "Oh, Asa, dear! Come here, let me look at you. Too thin. Always too thin." / "My bread won't rise since the silence came. Dough needs a song, you know. Everything does." / "If you're going north past the meadow, there's something big kneeling in the clearing up there. Grey as old flour, and twice as stubborn." / "When it swings that great arm round, don't run. Meet it with your blade - {attack} right as the swing comes, on the beat - and it'll stagger. Same as kneading, really. It's all in the timing."
- After the stone: "The stone's singing! And would you believe it, my loaves came up golden this morning. Golden!" / "Here, take a crust. No arguing. Heroes need crusts." / "Now, that grey brute in the north clearing. Remember: when it sweeps, you swing. On the beat. Like kneading."
- After the Warden: "The Warden's free! Oh, I could cry into my dough. I won't, mind. Salt's expensive." / "Come by later, I'm baking a loaf shaped like your Helix. It's mostly a twisty roll, but don't tell anyone."

### Old Teodor: dialogue

Chapter One stage lines (`ChapterOne.TeodorLines`; `{dir}` is the compass word for where the net is):

| When | Lines |
|---|---|
| Morning, errand not asked | "Morning, Asa. You've a look on you like you slept on a pinecone." / "I've lost my good net. Left it drying in the tall grass {dir} of the village, and with this silence I couldn't even hear it flap." / "Find it for an old man? Look for the cork floats. Stand right on it and press {interact}." |
| Morning, net not found | "Tall grass, {dir} of the village. Look for the cork floats - red and white, like my nose." |
| Morning, net found | "My net! Not a knot out of place. You've sharp eyes, Asa." / "Tell you what. When you've helped the others, come and find me. Time you learned to swing that staff properly." |
| Morning, errand done | "See to the others first, then come and find me. We've training to do." |
| Training, before the intro | "There you are! Come into the ring, Asa." |
| Training | Intro, step lines, praise and staff ceremony: see section 3.4 |
| Lookout | "Go on, Pip's waiting for you up the tower. That boy's got more bounce than a herring in a bucket." |
| Abduction cutscene | "The north woods... where the grey thing kneels." / "My old legs won't get me there in time. Asa - you've the staff. Bring my grandson home." |
| Rescue | "Bring him home, Asa. The north woods, past the meadow." |
| Sailors and later | "Sailors at my dock, singing like the old days. A singing ship's a lucky ship, Asa." / "If they're heading where I think they're heading... you take that staff with you." |

Lesson, Wall Kick (available once `ch1:stage-2`, that is after training): "Hold on, Asa. There's one thing I didn't show you in the ring." / "When I was your age the cliffs of this island were my training ground. A wall's only a floor that's standing up. Use it." / "Jump at a wall or a cliff face, and the moment your feet touch it, press {jump} again. Kick off - and kick between two walls to climb higher."

Builder default sets:
- Default: "Ahoy, young Asa. Forty years I've fished these waters, and I've never once heard 'em go this quiet." / "My little boat's tied up at the dock in the bay, south-east of the village. Walk right up to her and press {interact} to climb aboard." / "Mind, a sail's no use if the wind's against you. Play the Song of Breath on that Helix of yours - G A C, C A G - and the wind will swing round to fill her." / "Once you're out, {sail} raises the sail and {hop} gives her a little hop over the swell. Steer gentle. The sea forgives, but she doesn't forget."
- After the stone: "Did you hear that? The old stone up the hill is humming again. Gave me goosebumps right through my shawl." / "If a stone can remember its song, maybe the sea can too. Take the boat out, Asa. Bring an old man back a tune." / "And don't forget: G A C, C A G. Wind at your back, or you're rowing with your hands."
- After the Warden: "They say the Grey Warden's kneeling in the north clearing, singing like a ship's bell. Never thought I'd live to hear it." / "The island's breathing again, Asa. Go on, the sea's waiting. {sail} for the sail, and mind the gulls."

### Pip: dialogue

Chapter One stage lines (`ChapterOne.PipLines` and cutscenes):

| When | Lines |
|---|---|
| Morning, errand not asked | "Asa! Asa! You're awake! I've been awake for HOURS." / "Come up the lookout tower with me! You can see the whole sea from the top, and I found a gull feather up there. It's mine now." / "Race you! Climb the ladder - I'll be at the top!" |
| Morning, on the tower, waiting | "Come on, slowpoke! Climb the ladder!" |
| On the tower platform (automatic) | "You made it! Took you long enough. Look - you can see the WHOLE island from up here!" / "That's Grandpa's training ground, where he smacks straw men with a stick. And way up north, the dark woods. Mum says never go there." / "The sea looks funny today, though. All flat and quiet. Like it's holding its breath." / "Here. This gull feather's for you. ...No, wait, I'm keeping it. You can look at it." |
| Morning, tower done | "I'm keeping watch. Nothing gets past Lookout Pip!" |
| Training | "Grandpa's waiting at the training ground! Whack a dummy for me!" |
| Lookout | "Asa! Come up here, quick! Something's wrong with the sea!" |
| Abduction cutscene | "Asa! Up here, quick! Look at the sea - it's gone all flat and grey..." / "And it's getting quieter. Can you hear it? It's like everything's holding its breath." / "ASAAA! HELP! Let go of me! LET GO!" |
| Rescue (in the cage) | "..." (not voiced); near the cage, as a caption: "Asa...? Is that you?" |
| Reunion | Five lines: see section 3.6 |
| Sailors and later | "I can't hum anymore, Asa. I try, and nothing comes out. Like my song fell out of my pocket." / "The sailors know where songs go. Go and talk to them! I'll keep watch. From the ground. Mostly." |

Lesson, Echo Leap (available once `ch1:tower-done`): "Hey, Asa! Wanna know my secret? I figured it out up the tower, listening to the wind go round and round." / "When you jump, the air hums. Mmmmmm. Hear it? If you jump again right on the hum, you bounce off it! Like a step made of music!" / "Press {jump} again while you're already in the air. BOING! Grandpa says it's impossible. Grandpa can't hear the air."

Builder default sets:
- Default: "Asa! Asa! Did you see the wisps? Floaty grey things that spit little balls of quiet at you!" / "But you can hit the balls right back at 'em! Swing {attack} when one gets close. If you swing on the beat it goes WHOOSH, extra fast!" / "Grandpa Teodor says the Singing Stone up the hill hums half a tune, and you have to sing the other half back. A goes with T, C goes with G. I think." / "Hold {helix} to get your Helix out! ...Can I hold it? No? Okay. Maybe later. Maybe tomorrow?"
- After the stone: "The stone sang back! I heard it all the way down here! Teach me, teach me, teach me!" / "I'm practising the wind one: G A C, C A G. My hair stands up even more when the wind sings. Teodor says it's listening." / "The wisps are still grumpy, though. Remember, hit their quiet-balls back on the beat. WHOOSH!"
- After the Warden: "You beat the big grey stone guy?! No way. NO WAY. You're the bravest person on the whole island. Except me. I'm second." / "When I grow up I'm gonna carry a Helix too. I've been practising my sword face. Grrrr! ...Was that scary?"

"Mum" in Pip's tower line is not a character in the game. There are no other villagers with dialogue.

## 2.2 The Tidecallers (crew of the Merry Refrain)

Sources: `Editor/PrototypeSceneBuilder.Story.cs` (`StoryBuildCrew`, `StoryBuildSailor`), `ChapterOne.cs`, `AbilityMoves.cs`. Concept sheets: `captain_*`, `drummer_*` (Tamsin), `lookout_*` (Wick), `accordionist_*` (Oyo). All four are `Villager` + `StoryNpc`, wander radius 0, idle 3 to 7 s, notice range 7 m, inactive until the ship moors after Pip's rescue, then standing on the shore by the home dock (offsets in section 3.9). While Asa is within 30 m they "sing": one Helix note per beat and note particles over their heads (section 3.7). The stylised concept-sheet bodies replace the sculpted ones (`UseStylisedCaptain/Tamsin/Wick/Oyo = true`).

| | Captain Isolde Brine | Bosun Tamsin | Wick | Oyo |
|---|---|---|---|---|
| Story id | `captain` | `tamsin` | `wick` | `oyo` |
| Role | Captain; tells of the Hush Fortress; talking to her casts off | Bosun, keeps the beat on a drum; teaches Tempo Dash | Lookout with a spyglass; teaches Cloak Glide | Squeezebox player; fish-folk in the casting notes |
| Collider height / radius | 1.98 m / 0.36 | 1.85 m / 0.46 | 1.95 m / 0.30 | 1.45 m / 0.42 |
| Build scale (x, y, z) | (1.05, 1.08, 1.05) | (1.28, 1.08, 1.22) | (0.9, 1.2, 0.9) | (1.15, 0.86, 1.12) |
| Hat / prop | Captain's hat, long coat | Bandana, drum, beard | Beanie, spyglass | No hat, squeezebox |
| Shirt / stripe | Navy (0.14, 0.24, 0.42) / gold (0.96, 0.78, 0.36), no stripes | Cream (0.97, 0.95, 0.9) / red (0.82, 0.24, 0.22) | Cream / blue (0.2, 0.36, 0.66) | Amber (0.98, 0.72, 0.22) / pale (0.98, 0.9, 0.6), no stripes |
| Trousers / boots | (0.9, 0.88, 0.8) / (0.24, 0.16, 0.12) | (0.3, 0.34, 0.46) / (0.2, 0.16, 0.14) | (0.62, 0.5, 0.34) / (0.25, 0.2, 0.16) | (0.24, 0.5, 0.42) / (0.6, 0.26, 0.2) |
| Skin / hair | (0.78, 0.56, 0.42) / white (0.86, 0.86, 0.84) | (0.62, 0.42, 0.3) / (0.2, 0.13, 0.1) | (0.96, 0.78, 0.64) / (0.9, 0.72, 0.36) | (0.44, 0.29, 0.2) / (0.1, 0.07, 0.07) (sculpted fallback values; the shipped Oyo follows the fish-folk sheet) |
| Scarf | (0.12, 0.6, 0.62) | (0.86, 0.26, 0.22) | (0.98, 0.8, 0.3) | (0.36, 0.72, 0.92) |
| Name colour | (0.36, 0.86, 0.82) | (1, 0.55, 0.45) | (0.55, 0.78, 1) | (1, 0.86, 0.4) |
| Voice blip pitch | 1.45 | 1.1 | 1.7 | 2.1 |

Dialogue:

| Speaker | When | Lines |
|---|---|---|
| Captain | Before the meeting cutscene, and default | "Ahoy! Give us a moment, friend - it's rude to stop a shanty halfway." |
| Captain | Meet-the-crew cutscene | Five lines: see section 3.7 |
| Captain | Stage SetSail (talking casts off) | "The Merry Refrain is ready when you are. Say the word and we cast off for the Hush Fortress." / "All aboard, then! Hold fast to that staff, Asa - and sing if you're scared. Works for us." |
| Captain | After departure | "Steady as she goes, Asa." |
| Bosun Tamsin | Talk | "Heave and ho, and a song to go! ...Sorry. Habit. We sing everything aboard the Refrain. Breakfast. Bedtime. Arguments." / "I'm Tamsin, bosun. I keep the beat for the crew on this old drum. Lose the beat at sea and you lose your way - that's what the Captain says." |
| Bosun Tamsin | Lesson, Tempo Dash | "Hold up, little drummer. You've got rhythm in those feet - I saw you hop off the jetty. Want a sailor's trick?" / "When the deck lurches under you, you don't fall. You hit the beat and move. Ba-DUM! Quick as that." / "In mid-air, press {hop} and dash forward on the beat. Nothing can lay a finger on you mid-dash - the drum keeps you safe." |
| Wick | Talk | "Wick. Lookout. I've had my glass on that fortress three nights running." / "Grey walls, no windows, and not a single sound coming out. Even the waves go quiet round it. Gives me the shivers." |
| Wick | Lesson, Cloak Glide | "Psst. That cloak of yours. Saw it flap in the wind when you came down the dock. Good cloth, that." / "I fall out of the crow's nest twice a week. Never hurt myself once. Know why? I spread my coat and the wind catches me, soft as a gull." / "Next time you're falling, hold {jump} and spread that cloak. You'll float down like a feather. Just... don't tell the Captain about the crow's nest." |
| Oyo | Talk | "Ooh, is that a Helix? The twisty singing one? Can you play it? Play something!" / "When this is all over you're joining our band. I've decided. I'm Oyo, by the way. Squeezebox. Best on the seven seas. Only one on the seven seas, but still." |

Oyo teaches nothing. After the ship "departs" the crew are not moved or hidden by `ChapterOne` when the fortress stage takes over (stage Complete keeps ship and crew active at the mooring).

## 2.3 Lessons (tier-2 moves taught by NPCs)

Source: `Runtime/Game/Player/AbilityMoves.cs` (`BuildLessons`, `UpdateLessons`). The moves themselves belong to the player document; only the teaching flow is listed.

- A lesson starts 0.3 s after a conversation that the player started with Interact closes, if that NPC has an unlearned move and its condition is true. It is abandoned after 4 s, if Asa walks more than 9 m away, or while a cutscene, menu, boat or climb is in the way.
- The teacher speaks the three lesson lines; when the box closes the move is learned and a "New move learned!" card shows with the Song Learned sound, a gold ring radius 6 and a 28-particle colour burst.
- The third line of every lesson contains a key token and is not voiced.

| Move | Teacher | Condition |
|---|---|---|
| Echo Leap | Pip | flag `ch1:tower-done` |
| Rolling Leap | Marigold | flag `ch1:salt-done` |
| Wall Kick | Old Teodor | flag `ch1:stage-2` |
| Tempo Dash | Bosun Tamsin | none (crew present) |
| Cloak Glide | Wick | none (crew present) |
| Tide Rush | The Sea Elder | none |

## 2.4 The cast: Sea Elder, Song Spirit, the Maestro

Source: `Editor/PrototypeSceneBuilder.Cast.cs` (`BuildCast`, own random seed 6161), `Runtime/Game/Story/CastPresence.cs`.

| | The Sea Elder | The Song Spirit | The Maestro (fortress appearance) |
|---|---|---|---|
| Concept sheet | `sea_elder_*` | `song_spirit_*` | `maestro_*` |
| Role | Ancient gentle sea being; lore; teaches Tide Rush | The voice sleeping in the Singing Stone; sets the goal. (The intro narration is tagged "The Singing Stone" but uses the Narrator voice, not hers.) | The antagonist; watches the Song Jar, then the final boss (section 3.12) |
| Placement | In the shallows off Shrine Isle: from the isle centre, the direction to the home island rotated -38 degrees about Y, at the first radius (scanning from 0.4 x isle radius in 0.25 m steps) where the seabed is below -0.75 m; feet at seabed height clamped to -1.1 to -0.3 m. Faces 60% toward the Shrine Isle dock, 40% toward the isle centre. Exact coordinates are logged at build time: not determined from source alone. | Beside the Singing Stone at stone-local (1.9, 0, -0.6) on the ground (the rune side), facing mostly the way the stone's back faces | Hush Fortress keep roof, fortress-local (2.6, roof height + 0.9, 23.8), yaw 180 degrees |
| Size | Capsule height 3.4 m, radius 0.75 m | not determined (human scale; talk height 2.5 m) | not determined here (see section 5) |
| Appearance rule | Always | Hidden until the stone is restored, then fades in over 2 s and speaks once | Present until the Song Jar is opened, then farewell and vanishes |
| Talkable | Yes: range 7 m, height tolerance 3.5 m | Yes: range 3 m, height 2.5 m | No |
| Name colour | (0.38, 0.86, 0.9) | (1, 0.86, 0.52) | (0.62, 0.4, 0.86) |
| Voice blip pitch | 0.65 | 1.55 | 0.75 |
| Faces Asa within | 14 m (turn speed 0.8) | 9 m (turn speed 1.8) | 18 m (turn speed 1.2) |
| Idle | Bob 0.012 m at 0.5, sway 0.8 degrees, breath 0.012; three glowing parts (currents, helix, veins) pulse 22% at 1.3; one point light intensity 1.4 | Floats: bob 0.05 m at 0.5, sway 1.4 degrees; a halo spinning 6 degrees per second; three glows pulse 18% at 1.1; point lights colour (1, 0.86, 0.58) | Bob 0.01 m; one glow pulsing 30% at 2.2; violet point light (0.72, 0.45, 1) range 3.2 intensity 1.3; baton arm swings 14 degrees on a 4-beat pattern; grey mist (0.7, 0.7, 0.75, 0.5) puffs from the mantle pipe mouths every second beat; creeping fog radius 1.3 m, colour (0.6, 0.58, 0.66, 0.38), 8 particles per second |
| Body | Painted figure from the concept sheet (`UseStylisedSeaElder = true`) | Painted figure from the concept sheet (`UseStylisedSongSpirit = true`) | Stylised Maestro from `StylisedMaestro.cs` over the sculpted rig (the boss animates his mantle, pipes and baton part by part) |

Sea Elder, talk (all voiced): "Hrrmm... a small one, carrying a Helix. Sit, sit. The tide is in no hurry, and neither am I." / "Every wave is a note, child. The sea has sung since before the first island rose, and it has never sung the same song twice." / "The hush has stolen the songs of the land, but listen beneath it. Down in the deep currents the old music still hums, where the silence cannot reach." / "When your own song falters, sing with the tide. The sea always answers one who truly listens."

Sea Elder, lesson Tide Rush: "Hrrmm. And you, little one... you swim like a pebble. All splash, no current." / "The tide does not push. It gathers... and then it rushes. Let the old sea teach your limbs its breath." / "When you swim, press {attack} and surge forward with the tide. On the waves or in the deep, the water will carry you."

Song Spirit (spoken once on appearing, and again on Interact; all voiced): "You heard me... After so long in the silence, someone answered." / "I am the voice that sleeps in this stone. Every song on this island once passed through me, and the hush has stolen all but a whisper." / "Carry the Helix to the singing places, Asa. Wake each one, and the island will remember its music. I will be listening."

The Maestro: farewell at the jar "Enjoy your little song, Helix-bearer. Every song must end... and when it does, I will conduct the silence that follows. We shall meet again."; boss lines in section 3.12.

Asa (the player) has no dialogue lines; only effort sounds (`vo_*` in section 6). The Narrator speaks the intro (shown as "The Singing Stone"), the ending, the Silent Organ approach line, the two sail-off lines and the two Starlight Purr adoption lines.


## 2.5 The Moralith — sea dragon guardian (`Runtime/Game/World/Moralith.cs`, `PSB.Moralith.cs`; concept `moralith_sheet.png`)

- Role: "Ancient Sea Dragon, Guardian of Deep Truths". Circles a deep spot at world (−426, 0, −298). Map marker "The Moralith".
- Meeting: the player's boat comes within 90 m. First time: input locks, the sail drops, HUD `The sea begins to tremble...`, it swims in (10 m/s) to 30 m from the boat, rears ~20 m out of the sea over 6.5 s with spray and camera shake, roars, then speaks automatically. It stays up 25 s after the last talk, then dives (9 s). It re-arms once the player has gone beyond 150 m. No time-of-day or story condition.
- Idle: circles at radius 20, depth 5, 3.6 m/s, breaching every 12–20 s.
- Saved flag: `moralith:met`. No reward is granted in this file.
- Speaker tag `The Moralith`, name colour (0.45, 0.95, 1); voice pitch 0.5.

HUD: `Press {InteractKey} to speak with the Moralith again.` / `The Moralith rises from the deep. Press {InteractKey} to speak with it.`

First meeting:
1. "Be still, small singer. Do not fear the deep. I am the Moralith, and I have kept these waters since the first tide learned its song."
2. "Beneath your boat the sea is never silent. Whales hum the low notes, the currents carry the high ones, and the coral keeps the time. These are the songs of the deep, and they remember everything."
3. "But the Maestro has hushed the world above. His silence spreads like ink in water, and even down here I feel the old harmonies thinning."
4. "So hear the oldest truth I guard: silence can cover a song, but it can never unmake one. Every heart holds a song. Even his."
5. "Carry the Helix and listen before you strike. Free what the silence has taken, one heart at a time."
6. "And when your courage runs low, sail out to the deep water and remember: the sea is still singing for you."

Repeat sets (cycled):
- "You return, little singer. The deep has been humming of you." / "Remember: every heart holds a song. The silence only teaches us to listen harder."
- "The Maestro conducts a silence, not a song. But no orchestra can play with every instrument shut away." / "Find the hearts he has hushed and give them back their voices. That is how the silence ends."
- "Listen... can you hear it under the waves? The songs of the deep are older than the Maestro, and they will outlast him." / "Go on, singer. The tide is with you."

Unused lines (`UnderwaterZone.BreathGiftLines`; nothing calls them, and diving is currently always allowed): "One more thing, small singer. Beneath my waters lies the Drowned Choir, a temple that sang the tides to sleep." / "The silence reached even there. Its bells lie buried in the sand, and their voices are lost." / "Take this: the Breath of the Deep. With it you may dive where only I have gone. Hold your breath... and your song." HUD: `You received the Breath of the Deep!\nIn the Moralith's waters, swim and hold {dive} to dive.`

Model: body 82 m from skull to tail tip on 54 bones, max diameter ~5.2 m, head ~9 m (scale 1.3); roughly 90 m overall. One lofted tube (480 rings × 64 segments) with belly plates; kite-shaped armour scales; dorsal fin-sails and gold spikes every 4.2 m; 3 pairs of neck fin-wings (2.8–3.9 m); 2 pairs of flippers; tail fan 6.5 m; barnacles; draped seaweed; horned skull (great horns 3.7 m), 44 fangs, head frills, barbels; glowing slit-pupil eyes. Procedural follow-the-leader animation with travelling waves; no animation clips, no colliders, no mesh LODs (detail hidden beyond 300 m).

Colours: hide (0.06, 0.17, 0.2) → (0.13, 0.29, 0.28), blue patches (0.1, 0.2, 0.3), moss (0.27, 0.35, 0.12); belly (0.88, 0.82, 0.64) → (0.74, 0.67, 0.5); scale edges gold (0.46, 0.34, 0.14) → (0.8, 0.64, 0.32); horns root (0.4, 0.28, 0.12), tip (0.97, 0.88, 0.58); fins root (0.04, 0.3, 0.33), mid (0.1, 0.62, 0.62), edge (0.45, 0.86, 0.66); teeth (0.84, 0.78, 0.62) → (0.98, 0.96, 0.88); eye glow (0.3, 0.92, 1); eye light (0.35, 0.95, 1). Hide material: toon shade (0.5, 0.58, 0.74), outline (0.02, 0.07, 0.08), rim (0.75, 1, 0.95).

Audio: no own clips. Reuses thunder (`sfx_thunder_far`, `sfx_thunder_near`), `sfx_splash`, `sfx_dolphin` and the Grey Warden roar (`warden_roar`) pitched down to 0.38–0.5.

## 2.6 Neve — arctic axolotl lake spirit (`Neve.cs`, `PSB.Neve.cs`; concept `neve_arctic_axolotl.jpg`)

- Role: "the Ghost of the Frozen Deeps", a big shy spirit under the frozen lake of the Frostcrown Isles. Map marker "Neve's Ice Hole".
- Place: an ice-fishing hole (radius 1.1) ≈ world (−66, 7.4, 1132), with broken ice slabs, snow banks and a small stone cairn.
- Behaviour: swims under the ice (0.8 m below, within 17 m of the lake centre), following Asa's footsteps when he walks on the ice. When he stands within 4.5 m of the hole she swims over and surfaces, front paws on the rim. Random peeks blow a ring of frost bubbles. If the adopted kitten is near the hole she splashes it. Stepping into the hole pushes the player out.
- Gift: after the first talk, playing any Helix song within 9 m of the hole makes her dive, fetch, and surface with a Piece of Heart (`neve-gift`).
- Flags: `neve:talk-1`, `neve:talk-2`, `houseloot:neve-gift`.
- Speaker tag `Neve`, name colour (0.62, 0.92, 1); voice blip pitch 1.25.

Conversation 1: "Oh! You found my little window in the ice." / "I am Neve. I have dreamed beneath this lake for a thousand winters." / "Your footsteps were warm. I followed them." / "Would you sing for me, here by the water?"

HUD after it: `Neve would love to hear a Helix song, here by the ice hole.`

Conversation 2: "You came back! The ice feels lighter today." / "The silence froze my songs. Yours are melting them." / "Visit when you like. I will always swim up to say hello."

Repeats (cycled): "Hello again, little singer." · "Shh... the fish are dreaming." · "The water is cold, but my heart is not."

Gift: "For you. It was sleeping at the bottom of the lake." / "Keep it warm."

Other HUD: `Brr! Far too cold for a swim.` · `Neve splashes Starlight Purr! They seem to be friends.`

Model: ~3 m nose to tail, 0.9 m at the shoulder, 30 bones (4 spine, head, jaw, 6 gill bones, 4 legs × 3, 6 tail). Lofted tubes with pebbled skin; six feathery gill fronds (132 filaments); webbed feet; translucent ice dorsal crest and tail paddle; belly icicles; glowing vein ribbons. Palette: NvFrost (0.80, 0.90, 0.97); NvFrostBack (0.68, 0.80, 0.91); NvFrostBelly (0.90, 0.95, 0.99); NvSeam (0.47, 0.62, 0.80); NvSparkle (0.97, 0.99, 1); NvLip (0.40, 0.52, 0.70); NvGillBase (0.74, 0.87, 0.97); NvGillMid (0.60, 0.82, 0.97); NvGillTip (0.90, 0.97, 1); NvClaw (0.42, 0.52, 0.66); NvVein (0.35, 0.88, 1). Eyes (0.55, 0.92, 1) with faint emission (the code notes the player disliked big glowing eyes). Ice fin: transparent (0.72, 0.92, 1, alpha 0.5).

Audio: reuses `sfx_splash` and `sfx_dolphin` at shifted pitch.

## 2.7 The Rimewing — snow-leopard griffin (`Rimewing.cs`, `PSB.Rimewing.cs`; concept `rimewing_snow_leopard_griffin.png`)

- Role: ancient guardian of the Frostcrown peak and the frozen shrine. (The concept sheet's "Snowber Eagle" label is not its name.) Map marker "The Rimewing".
- Perch: highest flat spot near world (18, ~70, 1190), facing the village. Seven landing spots near the shrine, village and lake.
- Behaviour: sits, stretches, yawns; takes off to soar (13 m/s, circles of 48–88 m radius, 40–55 m up) for 55–110 s. When the player on foot comes within 25 m of a landing spot or the perch it flies over and lands facing him, walks a little closer and sits. Leaves if he stays beyond 50 m for 6 s. No riding, no gift.
- Flags: `rimewing:met`, `rimewing:talk-2`, `rimewing:talk-3`.
- Speaker tag `The Rimewing`, name colour (0.72, 0.88, 1); voice pitch 0.6.

HUD: `The Rimewing watches you. Press {InteractKey} to speak with it.`

Conversation 1: "Hold, little singer. You stand on the Rimewing's snow." / "I have kept this peak since the ice was young." / "Your song reached me on the wind. Small... but warm." / "Tread softly near the frozen shrine. I guard what sleeps there."

Conversation 2: "You came back. Most who see my wings do not." / "The silence crept even here. The wind forgot its song." / "But when you play, the snow remembers." / "Wake the shrine's ice with your music. I will watch."

Conversation 3: "Listen. The peak hums again, low and deep." / "That is your doing, singer. I do not forget a gift." / "When the world grows quiet, look to the sky. I will be there."

Repeats (cycled): "The wind is kind today, singer." / "Go on. I will keep the peak." · "Your song still warms the snow." · "Sing as you climb. The mountain likes it."

Model: ~4.3 m rump to beak, 2.2 m at the shoulder, 11 m wingspan, 36 bones. Lofted torso with neck ruff and fur-lock blobs; leopard head with hooked beak and small almond eyes; heavy mitten paws; ringed tail with a feather fan; wings of individual lens-shaped feathers (10 primaries, 12 secondaries, 4 tertials, coverts). Palette: RwCream (0.94, 0.92, 0.87); RwCreamBack (0.84, 0.84, 0.86); RwBelly (0.98, 0.97, 0.95); RwSpot (0.11, 0.11, 0.13); RwSpotCentre (0.66, 0.65, 0.64); RwSlate (0.20, 0.22, 0.27); eye (0.62, 0.88, 1); primaries white → blue-grey (0.38, 0.49, 0.64) → near-black tips. Procedural flight, gait (IK foot planting) and wing poses.

Audio: reuses the staff `sfx_swing` for wing beats, `warden_roar` for yawn/voice, `sfx_land`, footsteps.

## 2.8 Darach — forest Clydesdale (`DarachHorse.cs`, `DarachGlade.cs`, `Sweetroot.cs`, `PSB.Darach.cs`; concept `darach_forest_clydesdale.jpg`)

- Role: "the Oakheart", a rideable bark-bodied heavy horse with a leaf mane. Lives in a ring of standing stones at ≈(−28, 38) on Home Island (fitted), with a spring pool, fireflies and a green light shaft.
- Taming (three saved steps):
  1. `darach:approached` — get within 4 m without being noisy inside 12 m (no rolling, jumping, or moving faster than 2.9 m/s unless crouched). If spooked he stamps, snorts and trots away.
  2. `darach:calmed` — play any learned Helix song within 14 m.
  3. `darach:trusted` — press Interact within 3.4 m while holding a sweetroot. He eats, kneels, and a tooled-leather saddle blanket appears.
- Sweetroots: 4 glowing roots near the glade (offsets (9,−5), (−8,−9), (3,−15), (14,3) from the glade centre), picked up by walking over them; flags `sweetroot:north-0..3`.
- Riding: Interact beside him to mount. Walk 1.8, trot 4.6, gallop 9.5 m/s (Roll/Hop button spurs into gallop); Jump button leaps (~1.25 m). No stamina. Will not enter water deeper than 0.8 m or step off drops over 2.4 m. Interact dismounts. The kitten rides behind Asa.
- Calling: with the Helix out play T T T within 1.8 s; he gallops to Asa from anywhere on the island (fails off the island).

Text (verbatim):

| Trigger | Text |
|---|---|
| Prompt | `Give Sweetroot` / `Ride` |
| Step 1 | `Darach lets you come near. He watches you with calm green eyes.\nPerhaps a song would soothe him (hold {HelixKey}).` |
| First spook | `Darach startles and trots away!\nCrouch or walk softly to get close.` |
| Song before step 1 | `Darach's ears turn to your song... but he keeps his distance.\nCome closer, quietly.` |
| Calmed, holding a root | `Darach lowers his great head, calm at last.\nOffer him a sweetroot ({InteractKey}).` |
| Calmed, no root | `Darach lowers his great head, calm at last.\nHe sniffs at your hands... glowing sweetroots grow in these woods.` |
| Near, empty-handed | `Darach sniffs at your empty hands.\nGlowing sweetroots grow somewhere in these woods...` |
| Trusted | `Darach trusts you!` |
| After the kneel | `Press {InteractKey} beside Darach to ride.\nTo call him, hold {HelixKey} and play T T T.` |
| First mount | `Steer with the stick. {HopKey}: gallop   {JumpKey}: leap   {InteractKey}: get down` |
| Deep water | `Darach won't go into deep water.` |
| Call out of range | `Your whistle fades over the water... Darach can't hear you out here.` |
| Call heard | `You whistle for Darach...` |
| First sweetroot | `A glowing sweetroot! It smells of honey and moss.  ({n}/{total})` |
| Later sweetroots | `Another sweetroot!  ({n}/{total})` |

Model: ~1.9 m at the withers, ~2.55 m long, 35 bones. One signed-distance sculpt polygonised by surface nets with bark-grain displacement; root hooves; twig antlers; oak-leaf mane (hundreds of leaves 0.2–0.34 m); back moss and ferns; fern tail; mossy fetlock feathers; glowing sap veins and eyes. Colours: bark #574A3B / #403326 / #1F1712; lichen #4D4F40; moss #33541A / #527526; hoof #2B1F17; leaf greens #4D7A2E, #668F38, #809E40, #597033; russets #9E5C29, #80522B, #AD7533; sap glow (0.40, 1, 0.26) #66FF42; saddle leather #804D2B, trim #D6A85C. Procedural walk/trot/gallop gaits. Audio: reuses player footstep, roll, jump and land sounds pitched down; no whinny or whistle sound exists.

## 2.9 Starlight Purr — starlight kitten pet (`StarlightPurr.cs`, `PurrStarfall.cs`, `PSB.Pet.cs`; concept `starlight_purr_pet.png`)

- Event: after Pip's rescue (Chapter One at or past the Sailors stage, or the Warden freed), 6 s later and once `NightAmount` > 0.3, a shooting star falls into the north woods at ≈(−3, 33). On saves already past the rescue it happens the next time `NightAmount` > 0.5. Optional; nothing waits on it.
- Shooting star: if Asa is within 70 m a short cinematic faces the site; the star travels 1.7 s with a gold trail, impact ring and 30 sparkles, leaving a 1.5 m crater with a glowing ball of starlight.
- Adoption: walk within 1.3 m (or Interact within 3.2 m, prompt `Look closer`). ~10 s scene: the ball swells and shrinks, a curled kitten grows from it, opens her eyes, stretches, shakes her ears, trots to Asa, sniffs three times and sits purring. Flag `pet:purr-adopted`.
- After adoption she follows everywhere (up to 9.5 m/s; teleports with a star puff beyond 40 m), sits and grooms when Asa is still, sleeps after ~32 s, pounces at butterflies or her own conjured fireflies, hides behind Asa near enemies, rides the boat bow, Darach's back and Asa's shoulders when swimming. Interact near her = `Pet Purr`.
- Abilities: treasure sense (within 12 m she trots towards unopened chests / untaken hidden loot, sits and meows; from the boat she points at sunken treasure; underwater at hidden bubbles); night light (point light (1, 0.84, 0.55), range 3.4, on when dark or indoors).

Text (verbatim): `A shooting star fell into the north woods, close by!` · `A shooting star streaks down into Home Island's north woods...` · `[A soft purring comes from the glowing crater]` · `[The ball of starlight stirs]` · `Starlight Purr has chosen you!` · `Purr purrs happily.` Dialogue, speaker `Starlight Purr` (third-person narration, voiced by the narrator): "A kitten made of starlight, fallen from the night sky. She has chosen you!" / "Asa calls her \"Purr\". She'll follow him everywhere, and her stars light the way after dark."

Model: ~0.3 m long, ~0.25 m tall; separate rigid parts posed by script with two-bone leg IK (no skinning). Navy fur with cream face, chest ruff and paws, gold star marks, a big chest star, glowing star tail tuft, large blue eyes with star catch-lights, glowing ear insides. Colours: PetNavy #292E80, PetNavyDeep #14174A, PetIndigo #4742A3, PetCream #FCF2DB, PetCreamShade #EBDBBD, PetGoldFleck #FFD46B, PetGlowGold #FFCC66, nose #F799A8, iris #0D1F73 → #4794FF, ear glow #FFA352. Audio: meow, sniff and purr are synthesised at runtime (no mp3).

## 2.10 Signposts (text only, no voice; `FrostSignpost.cs`, placed by `PSB.Wilds.cs` and `PSB.SnowWorld.cs`)

| Signpost | Message (verbatim) |
|---|---|
| Home dock (north) | `The signpost reads: "Frostcrown Isles, far to the north.\nKeep the sunset on your left, and bring a warm scarf."` |
| Frostcrown dock (welcome) | `Welcome to the Frostcrown Isles.\nThe old lodge is up the hill. The frozen shrine lies east, past the pines; the frozen lake, west.` |
| Frostcrown lodge | `The signpost reads: "Frostcrown Lodge. Keep the fire banked."\nUnderneath, in newer letters: "Gone south till the thaw."` |
| West fork (−4, 70) | `The signpost reads: "West: the Highlands and the Sea Cave."\nNorth, the path runs on into the North Woods.` |
| Woods trail (−2.5, 73) | `The signpost reads: "The old trail: round the North Woods and over the stream."` |
| East ridge (84, 34) | `The signpost reads: "East Ridge. The old stones keep watch over the sea."` |
| West meadow (−54.8, 15.7) | `The signpost reads: "West: the Sea Cave. South: the Ruins of the Old Singers."` |
| Ruins fork (−62, 22) | `The signpost reads: "South: the Ruins of the Old Singers."\nSomeone has scratched underneath: "Mind the husks."` |
| Falls (−46, 102) | `The signpost reads: "Highland Falls. The stream runs down through the woods to the sea."` |
| Sea cave | `The signpost reads: "Sea Cave. Mind the tide."\nScratched underneath: "Something glints in the dark."` |
| Ruins gate | `The signpost reads: "Here the old singers sang the island awake."\nThe stones still hum.` |
| Ridge lookout | `From the old stones you can see the whole east coast, and the sea running out to the sky.` |

## 2.11 Enemies (names and placement only)

| Enemy | Where | Notes | Concept sheet |
|---|---|---|---|
| Silent Husk A, B | Home (−14, 6), (−6, 12) | Gaunt hunched grey figure ~1.6 m with coral antlers and a driftwood club | `silent_husk_front_back.png`, `silent_husk_side_a/b.png` |
| Shield Husk (hooded elder) | In each husk camp | Hooded, net shawl, crooked staff, driftwood shield | `silent_husk_elder_front.png` |
| Husk Camp West `camp-west` | Home ≈(−30, −5) | 2 husks + 1 shield husk round a cold fire, tent, totem, chest | — |
| Husk Camp Island 2 `camp-island2` | Shrine Isle | 1 husk + 1 shield husk | — |
| Ruins Guardians `wilds-ruins` | Singers' Ruins | 2 husks + 1 shield husk; freeing them lights the brazier | — |
| Mute Wisp A, B | Home (−20, 14), (16, 6), 3.1 m up | Round grey owl-chick ~0.6 m with four ribbon tail streamers in the note colours | `mute_wisp_*.png` |
| The Grey Warden | Home (4, 28), yaw 200° | Stone golem ~4.3 m with 11 armour plates that fly off, stone maul, ember cracks | `grey_warden_*.png` |
| Hush Sentry ×5 | Hush Fortress | Floating hooded wraith ~2.2 m with a lantern and an eye spotlight | `hush_sentry_*.png` |
| Silence jelly ×6 | Drowned Choir | Grey jellyfish hazard | none |
| The Maestro | Silent Organ | Final boss, ~3 m (cast model × 1.3) | `maestro_*.png` |

Camp cleared messages: default `The camp's song returns! Its fire burns bright again.`; ruins `The old singers' stone hums again, and the brazier wakes!`

---

# 3. Story flow as implemented

Sources: `Runtime/Game/Story/IntroCutscene.cs`, `ChapterOne.cs`, `StoryNpc.cs`, `CastPresence.cs`, `SilenceCage.cs`, `TrainingDummy.cs`, `DemoEnding.cs`; `Runtime/Game/World/Villager.cs`, `SongStone.cs`, `SongPlant.cs`, `SongZone.cs`, `FortressStage.cs`, `SongJar.cs`, `SilentOrgan.cs`, `MaestroBoss.cs`; `Editor/PrototypeSceneBuilder.Story.cs`.

## 3.1 Overall order

| # | Beat | Driver | Saved as |
|---|---|---|---|
| 0 | Title screen, New Game | TitleScreen | - |
| 1 | Intro cutscene (about 30 s, New Game only) | `IntroCutscene` | not saved (never replays on a loaded save) |
| 2 | Chapter One "The Quiet Morning", stage 0 Morning: three errands in any order | `ChapterOne` | flags `ch1:salt-asked`, `ch1:salt-pot-0..2`, `ch1:salt-done`, `ch1:net-asked`, `ch1:net-found`, `ch1:net-done`, `ch1:tower-asked`, `ch1:tower-done` |
| 3 | Stage 1 Training: Teodor's training ground, three drills, staff ceremony | `ChapterOne` + `TrainingDummy` | `ch1:train-dummies`, `ch1:train-log`, `ch1:stage-1` |
| 4 | Stage 2 Lookout: Pip is carried off by Mute Wisps (cutscene) | `ChapterOne.Abduction` | `ch1:stage-2` |
| 5 | Stage 3 RescuePip: night falls, free the Grey Warden, the cage of silence breaks, reunion | `ChapterOne` + `GreyWarden` + `SilenceCage` | `ch1:stage-3` |
| 6 | Stage 4 Sailors: the Tidecallers' ship arrives at the east dock; meet the crew (cutscene) | `ChapterOne.MeetCrew` | `ch1:stage-4` |
| 7 | Stage 5 SetSail: talk to Captain Brine to cast off | `ChapterOne.Depart` | `ch1:stage-5`, then `ch1:stage-6` (Complete) |
| 8 | Hush Fortress stealth stage; open the Song Jar | `FortressStage`, `SongJar` | `fortress:song-jar` |
| 9 | Silent Organ; the Maestro boss | `SilentOrgan`, `MaestroBoss` | `place:silent-organ`, `maestro:defeated` |
| 10 | Ending cards | `DemoEnding` | see 3.11 |

Independent of that line (can be done any time the player can reach them): the Singing Stone / Song of Roots / Song Plant loop on the home island (3.6), Shrine Isle puzzle, the tier-2 movement lessons from NPCs, the creatures (section 2.5 to 2.9), chests, Song Keys.

`ChapterOne` runs at execution order 1003 so its colour override wins over `SongZone`. It starts when the title screen and intro are finished, the save has loaded and the player exists. Migration rule: a save with no `ch1:` flags but with the Grey Warden already freed starts at stage 4 (Sailors) with all earlier flags set.

## 3.2 Intro cutscene (shot by shot)

Source: `Runtime/Game/Story/IntroCutscene.cs`.

- Plays on New Game only, started by the title screen. Length about 30 s.
- Skip: hold Interact (E / pad North) or Esc / Start for 0.9 s; on-screen hint "Hold {key} to skip"; a skip fades to black over 0.35 to 0.45 s and jumps to the end state.
- Letterbox bars: 10% of screen height top and bottom.
- Speaker tag shown: "The Singing Stone", tag colour RGB (0.52, 0.86, 0.92). Voice clips are looked up under speaker `Narrator`.
- Line length `L = max(2.5, 4.8, longest voiced clip + 0.45)` seconds. Narration starts at 0.8 s.
- Timeline: `tB = 0.8 + L`, `tC1 = 0.8 + 2L`, `tC2 = 0.8 + 3L`, `tD = 0.8 + 4L`, `tFade = tD - 0.6`, `tEnd = 0.8 + 6L + 0.2`. With L = 4.8: tB 5.6, tC1 10.4, tC2 15.2, tD 20.0, tEnd 29.8.

Narration (verbatim, one line per L seconds):

| # | Line |
|---|---|
| 1 | "Listen... Long ago, every heart on this island held a song." |
| 2 | "The wind, the waves and the people kept one rhythm, and the island shone with colour." |
| 3 | "Then a silence came in from the sea." |
| 4 | "It swallowed every song. The colour drained away, and the people stood still and grey." |
| 5 | "But one song is left. Wake up, Asa. The Helix still hums in your hands." |
| 6 | "Come and find me, the Singing Stone. Answer my song, and bring the music home." |

Shots:

| Shot | Time | Camera | Events |
|---|---|---|---|
| 0 Wide over the sea | 0 to tB | From islandCentre + dir(0.75, 0, -0.66) x (137.5 + 55) at +26 m, to the same direction x (137.5 + 12) at +17 m; looks at island centre +5 m. Eases from the title camera over 2.2 s. | Caption "[Gentle music plays]". Melody at 96 BPM, note indices {3, 0, 2, -1, 2, 0, 3, -1, 1, 2, 0, -1, 3, 0, 3, -1} into the four Helix bases (-1 = rest), volume 0.32, fading out around tC1. |
| 1 Village truck | tB to tC1 | Low truck past the village (v = villageCenter (-1, 0, -29)): from v + (-11, 3.2, -9) to v + (9, 3.4, -10), looking at v + (-2 to +2, 1.4, 0). | Villagers idle in colour. |
| 2 The silence arrives | tC1 to tC2 | On the shore at 0.82 x island radius along direction (0.55, 0, 0.85), looking out to sea. | Grey rings RGB (0.62, 0.63, 0.68), radius 10, one every 0.55 s, sweeping in from radius x 1.4 + 40 to radius + 4; quiet splash sound each. Global `_GR_Silence` smoothsteps 0 to 1 from tC1 + 0.8 to tC2 + 1.2. Caption "[A hush rolls in from the sea]". |
| 3 Grey village | tC2 to tD | Push-in v + (7, 3, -9) to v + (3.5, 2.2, -5). | At tC2 + 0.6 all villagers freeze (Villager components disabled, a grey ring on each). Caption "[The music stops]". Fade to black from tFade to tD. |
| 4 Asa wakes | tD to tEnd | Cinematic on Asa: offset (0.9, 0.55, 2.3) to (2.2, 1.7, 4.6), look height 0.95, duration tEnd - tD - 0.3. Black fades out over 0.8 s. | At tD + 1.4: Helix drawn, note bursts in the four Helix colours, gold ring RGB (1, 0.88, 0.55), note C, caption "[The Helix hums softly]"; the colour override is released over 3 s (world returns to the zone's own silence level). At tD + 5: Helix celebrate pose and note G. |

End state: villagers re-enabled, input unlocked, HUD message "Hold {HelixKey} to raise the Helix" for 3.5 s. Chapter One then starts; 3.5 s later the HUD shows "Marigold is waving at you from the village." (only when no errand has been asked yet).

## 3.3 Chapter One, stage 0: Morning (three errands, any order)

Source: `ChapterOne.cs`. All HUD strings verbatim.

Objective line while nothing is active: "Morning errands: help Marigold, Teodor and Pip ({done}/3)".

| Errand | Start | Steps | Objective text | Finish |
|---|---|---|---|---|
| Sea-salt (Marigold) | Talk to Marigold. HUD "Errand: fetch 3 sea-salt pots from the crates by the east dock." | 3 pots on the dock crates, reach 2.2 m, prompt "Take the sea-salt". Each: white sparks, shard pickup sound, HUD "Sea-salt pot ({n}/3)", third: "That's all three pots! Back to Marigold." | "Fetch sea-salt pots from the dock crates ({pots}/3)" then "Bring the sea-salt to Marigold" | Talk to Marigold with 3 pots: a Heart pickup spawns between Asa and her, restore sound, HUD "Errand done: sea-salt for Marigold." |
| Net (Teodor) | Talk to Teodor. HUD "Errand: find Teodor's net in the tall grass {dir} of the village." ({dir} is one of eight compass words computed from net position minus villageCenter; +Z = north) | Net lies in tall grass and glints at random (about 0.6 sparkles per second). Reach 1.9 m, prompt "Pick up the net". HUD "You found Teodor's net!" | "Find Teodor's net in the tall grass {dir} of the village" then "Return the net to Teodor" | Talk to Teodor: HUD "Errand done: Teodor's net." |
| Tower (Pip) | Talk to Pip. HUD "Errand: climb the lookout tower with Pip." Pip runs (4.2 m/s) to the ladder foot (2.8 m from the tower towards the village) and is then placed on the platform at tower-local (0.6, 6.02, 0.7). | Climb the ladder. Trigger: player within 2.4 m horizontally of the platform top (tower root + 6 m) and between -0.7 and +2 m vertically. | "Climb the lookout tower to meet Pip" | Pip's four tower lines play (section 2.1); done when the dialogue closes. |

When all three are done: HUD "All done! Teodor is waiting for you at his training ground." Teodor walks (3.2 m/s) to his training spot (teleports if more than 120 m away). Stage becomes Training.

## 3.4 Stage 1: Training

- Place: Training Ground (section 1); active radius 9 m. Objective "Meet Teodor at the training ground".
- When the player is inside the radius and Teodor is at his spot he gives the intro (3 lines) plus the step 1 lines. Each later step is announced the same way.

| Step | Teodor's instruction (verbatim; `{attack}` is replaced by the bound key) | Pass condition | Objective text | Praise (HUD `Teodor: "..."`, voiced) |
|---|---|---|---|---|
| 1 Dummies | "First, the dummies. Press {attack} to swing, and keep pressing: three quick strikes, and a fourth to finish." / "Swing on the beat and the staff bites deeper. Listen for the drum in your chest." | 5 hits on straw dummies and at least 1 finisher | "Strike the practice dummies ({hits}/5)" then "Finish a full combo on a dummy" | "Ha! That's the rhythm." |
| 2 Log | "Good! Now the log. When it swings at you, meet it with {attack} right as it arrives - on the beat - and knock it back." / "Stand in its path, by the frame. Don't flinch. A parry's just a swing with good timing." | 3 parries of the swinging log | "Parry the swinging log on the beat ({parries}/3)" | "Now THAT'S a parry." |
| 3 Totem | "Last one. Hold {attack} until the staff glows, then let go for a spin." / "Let it go on the beat and it'll sing. Give that totem a proper whirl." | One charged spin hits the spin-target totem | "Hit the totem with a charged spin" | (staff ceremony) |

- If the log hits Asa (at most once per 8 s): HUD `Teodor: "Don't flinch! Press {AttackKey} as it reaches you - on the beat!"`.
- Training intro lines: "There you are. Welcome to my old training ground. Built it with my own two hands, back when they were younger hands." / "That staff you've carried since you were knee-high? It was mine, once. Carved from driftwood the year the Singing Stone first hummed." / "A staff's not for hurting, Asa. It's for keeping time. Let's see if you can keep it."
- Staff ceremony (cutscene): camera on Asa offset (1.3, 1.2, 2.6) to (1.9, 1.4, 3.4), look height 1.1; Song Learned sound, gold ring RGB (1, 0.85, 0.45) radius 5, 10 gold notes; after 0.8 s Teodor: "Ha! Now that's how my old staff used to sound." / "It's yours, Asa. Properly yours, from today. Teodor's staff, keeper of the island's time." / "Now go and tell Pip, before he bursts. He's been up that tower all morning, watching the sea." Then HUD "Received: Teodor's Staff\nA driftwood staff that keeps the island's time.", a 30-particle burst in the Helix palette. Stage becomes Lookout. (No item or stat changes in this file; the staff is the weapon Asa already carries.)
- If the Training Ground object is missing the stage is skipped.

## 3.5 Stage 2: Lookout (the abduction cutscene)

Objective "Find Pip at the lookout tower". Trigger: player within 13 m (horizontal) of the Lookout Tower, not on the boat, alive, no dialogue open.

| Step | Time | What happens |
|---|---|---|
| Setup | 0 | Pip placed on the platform. Marigold placed 5 m and Teodor 5.2 m from the tower towards the village square, 1.6 m either side, facing the tower. |
| Shot 1 | 0 to about 4.6 s | Camera behind Pip looking out to sea (direction = tower minus village centre): offset (-2.2, 1.6, -4.4) to (-1.3, 1.0, -3.1), look height 0.7. Pip (timed, 3.2 s each): "Asa! Up here, quick! Look at the sea - it's gone all flat and grey..." / "And it's getting quieter. Can you hear it? It's like everything's holding its breath." |
| Silence rolls in | 1.6 s | Caption "[The wind drops. Every sound fades away]". Silence weight target 1 at rate 0.32/s (world colour lerps toward silence 0.9). Six grey rings RGB (0.6, 0.61, 0.66), radius 9, one per 0.5 s, from 40 m out to 4 m from the tower along the sea direction, each with a quiet splash. |
| Wisps gather | +3 s | Wisp flock shown; Wisp Orb and Husk Alert sounds. For 2.2 s the flock circles Pip, radius easing from 8 m to 1.1 m (angular speed 2.4 rad/s, bobbing 0.5 m). |
| Pip's cry | +2.2 s | Pip frozen. Timed line (2.4 s): "ASAAA! HELP! Let go of me! LET GO!" Husk Alert at pitch 1.7, camera shake 0.15. Pip rises 0.8 m/s for 1.2 s. |
| Carried north | +1.2 s | Camera follows from behind: offset (0, 3.2, -8) to (0, 5.5, -13). Pip and flock fly a quadratic curve from the platform to the cage (cage position + 1.1 m), apex 16 m above the midpoint, 4.6 s, smoothstepped; grey sparks every 0.7 s. |
| Into the cage | +4.6 s | Silence cage shown and holds Pip; grey ring radius 6; flock hidden. |
| Shot 3 | then | Camera on Asa facing north: offset (1.5, 1.5, 2.8) to (2, 1.7, 3.6), look height 1.2. Caption "[The villagers gasp]". Marigold (timed 3 s): "Pip! Oh, mercy, mercy - they've carried him off north!" Teodor (timed 3.3 s each): "The north woods... where the grey thing kneels." / "My old legs won't get me there in time. Asa - you've the staff. Bring my grandson home." |
| End | | Silence weight target 0 at 0.25/s. Stage becomes RescuePip. Day/night fast-forwards to 20.5 h (`FastForwardTo(20.5, 6, 7.5)`). Grey Warden script enabled. Marigold and Teodor walk home. HUD "Rescue Pip from the north woods!" |

## 3.6 Stage 3: Rescue Pip

- Objective "Rescue Pip from the north woods".
- The Grey Warden is kept asleep (script disabled, `KeepSleepingByDay`) until this stage. If the stage is loaded in daylight the clock is fast-forwarded to 20.5 h again, because the Warden only rises after dark.
- Within 16 m of the cage (once): caption `[Pip's voice, muffled: "Asa...? Is that you?"]` (the line "Asa...? Is that you?" is voiced as Pip) and HUD "Pip is trapped in a cage of silence. Restore the Grey Warden's song to break it!"
- Win condition: `GreyWarden.Current == Freed` for 3 s continuously (boss rules are out of scope here; see the combat document). Fallback when no Warden exists: stand within 4 m of the cage.
- Reunion cutscene: stage set to Sailors immediately (so it plays once); cage opens; victory music; the ship starts sailing in (3.7). After 0.7 s the cage releases Pip, who is placed 1.3 m from the cage towards Asa with dust and 6 gold notes; camera on Pip offset (1.1, 0.9, 2.4) to (0.7, 0.8, 1.8), look height 0.7. Pip:
  1. "Asa! You came! I knew you'd come. I mean, I hoped. I mostly knew."
  2. "It was so quiet in there. Like being inside a held breath, forever."
  3. "The wisps kept whispering about a fortress... a Hush Fortress, out past the sea stacks. They said they were taking the songs there."
  4. "And they took mine, Asa. I tried to hum just now and... nothing. Not one note."
  5. "...Wait. Do you hear that? Singing! Real singing! It's coming from the east dock!"
- Then caption "[A sea shanty drifts up from the east shore]", HUD "Singing at the east dock! Go and see." Pip walks home once the player is more than 22 m from him.

## 3.7 Stages 4 and 5: the Tidecallers, setting sail

- Ship arrival: the ship object is activated and follows a cubic curve over `shipArriveSeconds` = 26 s (ease-out) from `shipStart` (default: mooring - forward x 90 + (60, 0, 0)) through a point 24 m astern of the mooring to `shipMoor`; it rides the ocean height, pitching 1.5 degrees and rolling 2.5 degrees. On arrival: splash sound, the four crew are activated (dust puff each) and hold still. Moored idle sway: pitch 1.2 degrees, roll 2 degrees.
- Shanty: while the stage is Sailors or later and the player is within 30 m of the captain, one Helix note per beat from the pattern {3, 2, 0, 2, 3, -1, 3, 1, 2, 0, -1, 2, 3, 2, 0, -1} (indices into the four bases, -1 = rest), volume 0.24 x (1 - distance/30) (x 1.4 during the cutscene); every second beat a note particle rises over each crew member in the Helix palette. Beat falls back to 0.625 s if no beat clock exists.
- Objective "Meet the singing sailors at the east dock". Trigger: ship moored and player within 11 m of the captain, not on the boat.
- Meet-the-crew cutscene: a 5 s glide along the ship seen from the shore side (13 m to 11 m off, 4 m to 3.4 m up); caption "[The Tidecallers sing a rolling sea shanty]"; after 4.6 s a close shot on the captain, offset (0.9, 1.3, 2.6) to (0.6, 1.2, 2.0), look height 1.4. Captain Isolde Brine:
  1. "Ahoy, the island! Well now. A youngster with a staff, and an island that's lost its voice. We heard your Warden sing clear across the water."
  2. "Captain Isolde Brine, of the good ship Merry Refrain. We're the Tidecallers. We sail where the songs have gone quiet, and we sing them back, one shanty at a time."
  3. "This silence of yours isn't weather, friend. It rolls out of the Hush Fortress - a grey keep far out at sea, where no gull dares fly."
  4. "Those wisps were carrying songs there. Your Pip's song was torn clean out of him and taken to that keep. He'll not hum a note till it's brought home."
  5. "The Refrain sails on the evening tide. Come with us, Asa, and bring that staff. Talk to me when you're ready to cast off."
- Stage becomes SetSail. HUD "Talk to Captain Brine when you're ready to set sail." Objective "Talk to Captain Brine to set sail".
- Talking to the captain in SetSail plays her two set-sail lines ("The Merry Refrain is ready when you are. Say the word and we cast off for the Hush Fortress." / "All aboard, then! Hold fast to that staff, Asa - and sing if you're scared. Works for us.") and then calls `Depart()`: stage becomes Complete; if anything subscribed to `ChapterOne.SetSailRequested` it takes over; otherwise a static `FortressStage.Begin()` is found by reflection and called; if neither exists the fallback sail-off plays.
- Fallback sail-off (only when no fortress stage is present): camera offset (-16, 6, -10) to (-22, 9, 6) on the ship over 9 s; HUD and narrator "The Merry Refrain sets sail for the Hush Fortress..."; the ship moves over 9 s to `shipDepart` (default: 50 m ahead and 70 m east); then HUD and narrator "To be continued: the Hush Fortress."

## 3.8 Silence and colour during the chapter

- `ChapterOne` holds a silence weight (0 to 1) that moves towards its target at `_silenceRate` per second (unscaled time) and, in LateUpdate, sets global shader float `_GR_Silence = lerp(zoneValue, 0.9, smoothstep(weight))`. It is only raised during the abduction cutscene (rate 0.32 in, 0.25 out).
- Cutscene letterbox bars: 10% of screen height, eased in and out at 1.6 per second.
- Cutscenes lock player input and use `ThirdPersonCamera.PlayCinematic(subject, fromOffset, toOffset, lookHeight, seconds)` with offsets in the subject's local frame.

## 3.9 Story props built for Chapter One

Source: `Editor/PrototypeSceneBuilder.Story.cs` (`BuildStory`). All positions are home-island local = world XZ; Y is the terrain height at that point.

| Prop | Placement | Build |
|---|---|---|
| Village centre used by the story | (-1, ground, -29) | Reference point for directions and cutscene staging |
| Training Ground | First candidate site that is dry, unreserved and flat (max rise 1.6 m over radius 6.5 m), tried in order: (11, -34), (15, -27), (8, -39), (19, -18), (20, -30), (-14, -37), each with 8 alternates 2.5 m around it. Which candidate wins depends on the generated terrain: not determined without running the build. Faces away from the village centre. Trees, rocks and bushes within 8.5 m are removed. | Rope fence ring radius 6.8 m with 14 post positions (posts 0.14 x 1.1 m), gate towards the village: two gate posts 2.4 m tall at local x = +/-1.4, beam at 2.1 m, hanging sign 1.6 x 0.4 m with a gold painted staff mark (1, 0.82, 0.38). Three straw dummies at local (-2.7, 0, 2.3), (0, 0, 3.4), (2.7, 0, 2.3). Spin totem at (3.8, 0, -1.4). Swinging log frame at (-3.9, 0, -1.2). Bench at (-1.8, 0, -5.2). Rack with three practice staffs at (1.9, 0, -5.4). "Teodor's Spot" at (0.9, 0, -4.8), facing in. Rope colour (0.86, 0.74, 0.52). |
| Practice dummy | see above | Capsule collider r 0.36, h 2.0. Post, straw body blob (straw (0.94, 0.80, 0.42) / (0.72, 0.55, 0.24)), burlap head (0.82, 0.68, 0.48), crossbar arms 1.2 m, rope belt, two button eyes, stitched mouth, red target ring (0.86, 0.30, 0.26) on the chest. Wobble pivot at 1.0 m: max 22 degrees, spring 90, damping 7. Hit: straw puff; gold notes on a perfect on-beat hit. |
| Spin totem | see above | Capsule r 0.5, h 2.3. Post, foot disc, crown pivot at 1.4 m with a carved head, four arms at 90 degrees each with a paddle (three butterfly colours and the scarf colour) and a gold bell (1, 0.8, 0.36). Only a charged spin sets it whirling and ringing; other hits nudge it (wobble 8 degrees) and show "It barely turns. Hold {AttackKey} until the staff glows, then let go to spin!" |
| Swinging log | see above | A-frame 3.3 m tall, 3.5 m beam; log 1.9 m long, radius about 0.27 m, hung 2.4 m below the beam on two ropes. Swing amplitude 58 degrees, strike radius 1.7 m. Locked to the beat clock: 6-beat cycle, released on beat 2, arrives on beat 3. Parry window 0.24 s early to 0.12 s late. A parry on the beat shows "On the beat!". A miss shoves Asa over (no damage, bonk sound). |
| Teodor's net | First fitting site of (9, -41), (16, -36), (-8, -42), (21, -24), (-13, -38), (-21, -30) (flat within 1.2 m over radius 2.6 m, at least 2.5 m from a path). Which wins: not determined without running the build. | A patch of 70 tall grass tufts in radius 2.6 m (base (0.32, 0.52, 0.2), tip (0.78, 0.86, 0.42)); the net is a tangled heap about 1.1 x 0.85 m, olive (0.46, 0.5, 0.36), with five cork floats alternating red (0.9, 0.3, 0.24) and white, and a three-turn rope coil. |
| Salt crates and pots | On the first dry ground inland of the home dock, 1.5 m inland and 3.2 m to the dock's left | Three wooden crates 0.8, 0.7, 0.75 m at local (0, 0, 0), (1.0, 0, 0.2), (0.45, 0, -0.9); on each a clay jar 0.4 m tall, max radius 0.16 m, clay colour (0.82, 0.5, 0.34), white salt crust, cork, twine, paper label with a painted wave. |
| Silence Cage | (10, ground, 29.5), beside the Grey Warden | Trigger sphere r 1.15 centred 1.1 m up; translucent shell sphere diameter 2.3 m; six meridian bands and three latitude bands radius 1.08 m; four "Hush Orbs" (0.24 m, with halos) orbiting at radius 1.6 m, hover 0.12 m; seven grey standing stones in a ring of radius 1.9 m. Hidden until the abduction. Hitting it with the staff: shield-block sound and "The cage swallows the blow. Only a restored song can break the silence holding it." Opening: restore and husk-freed sounds, a ring of colour. |
| Wisp flock (cutscene prop) | no fixed position; moved by the cutscene | Seven simple wisps: blob body 0.6 x 0.54 x 0.58 m, pale (0.72, 0.72, 0.8) / deep (0.32, 0.32, 0.42), a cone tail, three head spikes, two eyes, a halo sphere 0.85 m. No AI. |
| The Merry Refrain (ship) | Mooring = home dock shore point + 13 m seaward - 3 m along the shore (dock's right), bow along the shore. Start = mooring + (95 m seaward - 75 m along) x 1.5. Departure point = mooring + 90 m seaward + 20 m along. | Hull mesh scaled 2.9 (base hull 3.3 x 1.55): teal (0.12, 0.44, 0.5), gold trim (0.96, 0.78, 0.36), keel red (0.5, 0.18, 0.16). Deck 3.5 x 7.2 m at y 0.87. Stern cabin 2.6 x 1.5 x 1.8 m with door, two windows, two lanterns. Two masts: fore at z 2.0, 8.5 m; main at z -1.0, 10 m, with gaff sails (cream (0.98, 0.95, 0.86) ruled with teal stave lines (0.12, 0.42, 0.48), scale 1.55 and 2.05), shrouds, pennants, a crow's nest at 7.6 m on the main mast, bowsprit, jib, a spiral conch figurehead, rails. Inactive until Pip's rescue. No collider or boarding logic in this builder. |
| Tidecaller rowboat | 1.4 m seaward, 1.4 m right of the landing point | Small hull 2.4 x 1.1, cream with teal trim, one oar; decoration. |
| The crew | Around the landing point, in the dock frame (x seaward, z to the dock's left): Captain (-0.6, 0, -2.0), Tamsin (-1.4, 0, -3.6), Wick (0.2, 0, -4.9), Oyo (-1.9, 0, -0.5); all face the island | See section 2.2. Inactive until the ship moors. |

## 3.10 Singing Stone, Song Spirit, Song Plant, Song Zone (the restoration loop)

Sources: `Runtime/Game/World/SongStone.cs`, `SongPlant.cs`, `SongZone.cs`, `Runtime/Game/Story/CastPresence.cs`, `Runtime/Game/World/Villager.cs`. Numbers for the objects themselves are in section 4.6.

1. The home island starts with its Song Zone at song 0.25, so `_GR_Silence` = 0.75: the world is mostly desaturated and the ambient sound level is 25%.
2. The Singing Stone sings G A C every 7 s when Asa is within 7 m. Answering with the complement C T G on the Helix restores it: the zone's song rises by 0.35 (to 0.60), colour returns over 2 s, and the Song of Roots (`roots`) is learned.
3. 2.2 s after the restore the Song Spirit fades in beside the stone over 2 s (ring, colour burst, gold notes) and, as soon as Asa is free and within 25 m, speaks her three lines by herself (section 2.4). If the stone was already restored when the scene loads she is simply present.
4. Playing the Song of Roots within 12 m of the Song Plant grows the leaf ramp to the Lookout Pillar over 2.5 s.
5. Villagers who are not being driven by Chapter One switch dialogue sets: default lines, then `linesAfterStone` once any stone is restored, then `linesAfterWarden` once any Grey Warden is freed (`Villager.cs`, the Warden check wins). While Chapter One is in progress `StoryNpc.SetLines` overwrites all three sets with the stage lines, so the builder's default sets (section 2.1) are only heard in a scene without the chapter or after `RestoreLines()` is called; nothing in `ChapterOne.cs` calls `RestoreLines()`, so in a normal playthrough those default sets are not reachable for Marigold, Teodor and Pip. They are all recorded in `lines.json` (tier 3).
6. Further zone restores: Shrine Isle pillar puzzle +0.5 (section 4.6). The amounts added by freeing enemies and the Grey Warden are in the combat code and are not covered here.
7. Global colour rule: every toon and grass shader reads the global float `_GR_Silence` (0 = full colour, 1 = grey). Sources that write it: the Song Zone the player stands in (smoothed at 2 per second), the intro cutscene (forces it during shots 2 and 3), and Chapter One (blends toward 0.9 during the abduction).

## 3.11 Hush Fortress stage

Sources: `Runtime/Game/Stealth/FortressStage.cs`, `SongJar.cs`, `HushSentry.cs`, `Searchlight.cs`, `HidingSpot.cs`; layout in section 1.10. Sentry and searchlight detection rules are out of scope here.

- How the stage starts: `FortressStage.Begin()` is called by Chapter One when Asa tells the captain to cast off, and also automatically when Asa sets foot inside the stage radius (48 m) not on the boat. `Begin()` does not move the player or the ship. No code was found that carries Asa from the home dock to the fortress: nothing subscribes to `ChapterOne.SetSailRequested`, and the ship has no boarding logic. As implemented, the player sails there in the ordinary small boat. Because `Begin()` returns void, the reflection call counts as success and the "sets sail" fallback cutscene never plays while `FortressStage` exists in the project.
- Intro (once): cinematic on the beacon, offsets (-16, 2, -52) to (-7, -1, -36) over 4 s; caption "[A heavy, ringing silence]"; message "The Hush Fortress. Stay out of the light and keep low.\nHold C (or click the right stick) to crouch."
- Checkpoints (fortress-local): (6, 2.5, -32.6) start; (-14.5, 7.6, 5.6) "Checkpoint: the rampart terrace."; (-11, 13.6, 23) "Checkpoint: the keep roof. The jar is close..."; any other: "Checkpoint."
- Being caught costs no health: caption "[A sharp hush]", fade to black over 0.55 s with the reason text, respawn at the last checkpoint, fade back, "Back at the checkpoint. Keep to the shadows." Reason texts: "The hush found you...", "A Hush Sentry caught you!", "Caught in the searchlight!". Alert captions: "[A sentry's silence breaks: it has seen you]", "[A searchlight hums and locks on]".
- Barrels: "A barrel. Press {InteractKey} to hide inside." / "Hidden in the barrel. Press {InteractKey} to climb out."
- Leaving: sailing out past the radius, or walking 25 m beyond it, stops the stage without finishing it (sentries and lights reset).
- Goal: the Song Jar on the keep roof. Prompt "Pip's song, trapped in a jar of light. Press {InteractKey} to open it." Opening: padlock falls, caption "[The song bursts free: a bright, many-voiced chord]", a streak of notes flies 30 m toward the home island (world origin, 14 m above the jar), victory music, message "Pip's song is free!\nIt rushes out over the sea, looking for home." Flag `fortress:song-jar`; the stage is completed.
- The Maestro stands on the keep roof's back parapet at fortress-local (2.6, roof + 0.9, 23.8), facing local -Z, conducting on the beat with grey mist from his mantle pipes, and cannot be talked to. 1.4 s after the jar opens: camera on him (2.4, 1.4, 6.5) to (1.1, 1.8, 4.2), look height 1.9, 5.5 s; he says "Enjoy your little song, Helix-bearer. Every song must end... and when it does, I will conduct the silence that follows. We shall meet again." and vanishes into fog over 1.4 s. On a save where the jar is already open he is absent.
- After the jar: the Gold Song Key appears on the keep roof (section 4.6). Nothing in the code read returns Pip's song to Pip: his post-rescue lines ("I can't hum anymore...") do not change after the jar is opened.

## 3.12 The Silent Organ and the Maestro

Sources: `Runtime/Game/World/SilentOrgan.cs`, `Runtime/Game/Combat/MaestroBoss.cs`, `Editor/PrototypeSceneBuilder.SilentOrgan.cs`, `PrototypeSceneBuilder.MaestroBoss.cs`; layout in section 1.11. Fight rules are in the combat document; only the story beats are listed.

| Beat | Trigger | What happens |
|---|---|---|
| Approach | Within 200 m of the organ (once; flag `place:silent-organ`) | Message and narrator: "The Silent Organ... the Maestro's lair. Its pipes breathe out the stolen songs as grey silence." Ambient drone `amb_silence` at pitch 0.32. |
| Boss intro | Within 9 m of the console | Caption "[The organ's drone falls silent]". The Maestro descends from the conductor's balcony on grey mist. Title card "The Maestro" (name colour (0.62, 0.40, 0.86)). Monologue: "So the little Helix-bearer climbs my stair. Listen... do you hear it? Nothing. I gave the world that." / "Every song fades. Every voice cracks, every melody ends. Only silence lasts forever, so I gave the world forever." / "Your song is the last one left out there. Very well: I will conduct it to its end and make it my final note." |
| Phase 1 | start | Hint "Swing ON THE BEAT to bat his notes back at him!" Arena radius 12 m. 40 hit points. |
| Phase 2 | 60% health | "Crescendo! The organ itself plays against you." then "Every heart holds a song. Play one on the Helix to bring him down!" |
| Phase 3 | 25% health | "Finale! The silence eats the floor. The tempo rises!" then "The last blow must land ON THE BEAT." |
| Defeat | 0 health | Slow motion; mantle pipes shatter; he kneels for 1.4 s; colour floods the organ over 5 s; the song jars on the organ burst; he says "...so that is what it sounded like." and fades into fog over 2.2 s; victory music; message "The Silent Organ sings again."; flag `maestro:defeated`; save; 3 s later the ending starts. |

## 3.13 Ending state

Source: `Runtime/Game/Story/DemoEnding.cs`.

Two ways in:
- From the Maestro's defeat: `DemoEnding.PlayNow()` with title "The world sings again" and subtitle "Thank you for playing the God's Rhythm demo". Plays even if seen before.
- Automatic (once per save, PlayerPrefs key `GodsRhythm.Demo.EndingSeen`), checked every 0.5 s, after 3.5 s of calm (on the ground or on the boat, no dialogue, menu, cutscene or death): requires the Maestro defeated if a Maestro exists in the scene, Chapter One complete, every Grey Warden freed, and the Shrine Isle chest (`chest:shrine-isle`, the Heart Container) opened. Default title "Thank you for playing", subtitle "the God's Rhythm demo". Because the shipped scene contains the Maestro, the automatic route cannot fire before he is defeated.

Sequence:

| Time | Event |
|---|---|
| 0 | Gameplay camera off, input locked, Helix put away, victory music, caption "[A joyful fanfare plays]". |
| 0 to 1.2 s | Camera eases from the gameplay view into the pull-back. |
| 0.8 s | 60-particle Helix-palette burst at Asa, gold ring (1, 0.9, 0.6) radius 9, 6 notes in each of the four note colours, restore sound. |
| 0 to 8 s (pullBack 5 s + 3 s) | Camera pulls back from 6 m to 62 m and up from 2.4 m to 32 m while orbiting at 4 to 7 degrees per second; look target drifts from Asa toward 35% of the way to the world origin; kept 2 m above ground, 1 m above the sea, and in front of blocking scenery. |
| 1.6 s | Narrator (no name tag, text colour (1, 0.86, 0.52), 4.5 s per line when there is no recording): "And so the silence broke... not with a battle cry, but with a song." / "The wind remembered its rhythm. The waves remembered their voices. And every heart on the island began to sing again." / "But the sea is wide. And somewhere beyond the horizon, other songs are still waiting to be found." |
| after 5 s and the narration | Stat card fades in over 1.2 s with a Song Learned sound: four jewels in the note colours, the title, the subtitle and six rows sliding in 0.18 s apart: "Time played", "Song shards found", "Enemies freed" (husks + wisps + wardens + the Maestro, as freed / total), "Perfect beats", "Songs learned", "Hearts". |
| card + 2.5 s | Prompt "Press {key} to keep exploring" (E or pad South). |
| on press | 1.6 s ease back to the gameplay camera (with a 4 m arc upward); message "The island is yours to explore." Free play continues; nothing else changes in the world. |

Stats kept in PlayerPrefs: play seconds (`GodsRhythm.Stats.PlaySeconds`, counted outside menus and cutscenes, flushed every 15 s) and perfect Helix beats (`GodsRhythm.Stats.PerfectBeats`). New Game clears all three keys.

## 3.14 Implemented versus only planned

Planned text: `docs/concept/00-game-concept.md` ("draft 1", story outline "draft 2"). Code is the truth.

| Topic | Concept document | Code |
|---|---|---|
| Hero | Asa, a boy who fishes with his family | Asa, islander with a staff and the Helix. Dialogue and the pet text use "him/he" for Asa; code comments use both "she" and "he". No family; Teodor is Pip's grandfather. |
| Opening | A night vision of creation being sung, then a harvest festival where grey fog silences the island's song-tree; Asa digs up the Helix where the vision showed | Not implemented. The intro is narrated by the Singing Stone; Asa already holds the Helix; there is no festival, vision or digging. A song tree exists only as concept art (`props/song_tree.png`). |
| Guidance | Dreams and visions instead of a companion | Not implemented. Guidance is the HUD objective line, "!" markers and NPC dialogue. |
| Act 2: three Singers (Tehom the bass under the sea, Ilan the tenor in a petrified grove, Liora the soprano above the clouds), each in a dungeon | Planned | Not implemented. None of the three names appears in the code. No dungeons. The implemented guardians are different characters: the Moralith (sea), the Rimewing and Neve (Frostcrown), the Sea Elder, the Song Spirit. "Singers' Ruins" exists as a location name only. |
| Antagonist | "The Unsung", once the greatest singer in the Maker's choir | Called "the Maestro" everywhere in code and dialogue. His backstory is not told in game. |
| Silent Organ | Reached by sailing into a permanent storm after a final vision | Built as a place 980 m from home with an approach line and the boss arena; no permanent storm, no vision, no gate on going there. |
| Ending | Asa plays the song written in the Unsung's own blood; he is offered restoration | Partly: phase 2 asks the player to play a song on the Helix, the last blow must land on the beat, and his last line is "...so that is what it sounded like." He fades into fog; no restoration scene. |
| Helix songs in codons, 64 words, listening mode | Planned | Songs are short base sequences (for example Song of Breath G A C, C A G; stone answer C T G). A listening mode as described is not present in the files read for this document. |
| World effects of songs (turn wind, grow plants, calm storm, wake guardian, reveal paths, heal) | Planned | Present in the files read: turn the wind (Song of Breath), grow plants (Song of Roots). The others: not determined from the World and Story folders. |
| Not in the concept document but implemented | - | Chapter One "The Quiet Morning" (errands, training, Pip's abduction, Grey Warden rescue), the Tidecallers and the Merry Refrain, the Hush Fortress stealth stage and Song Jar, Song Keys, tier-2 movement lessons, Darach, Starlight Purr, Frostcrown Isles, the Drowned Choir. |
| Chapters after One | - | Only "Chapter One" exists as a director. The fortress and organ are separate stages with no chapter director. |

---

# 4. World systems (`Runtime/Game/World/`)

## 4.1 Day/night cycle (`DayNightCycle.cs`; added by `PSB.Atmosphere.cs`)

| Item | Value |
|---|---|
| Day length | 60 real minutes per 24 h (150 s per in-game hour) |
| Start time | 09:30 |
| Clock stops | While paused or on the title screen |
| Dev key | F7 adds 2 hours (HUD `"Time " + HH:MM + " (dev)"`) |
| Story hook | `FastForwardTo(hour, seconds, skipIfWithinHours)` sweeps the clock (used by the story; see sections 3.5 and 3.6) |
| Sleep / beds | None |

- Sun direction: `θ = (hour − 6)/24·2π`, noon elevation 62°; `toSun = (cos θ, sin θ·sin 62°, −sin θ·cos 62°)`. Sunrise 06:00 in the east (+X), noon towards the south, sunset 18:00 in the west.
- Moon = opposite the sun, rotated 22° about Y. One directional light serves both, never lower than 12° elevation.
- `NightAmount = 1 − smoothstep(−0.28, 0, sunY)`; night when > 0.5.
- Light: day sun colour (1, 0.91, 0.78) intensity 1.45 (from the lighting pass); moon colour (0.58, 0.70, 1.0) intensity 0.95, shadow strength 0.55. Night darkness comes from grading (exposure −1.15, saturation −14, filter (0.76, 0.85, 1)), not from a dim light.
- Palette keys at hours 0, 4.9, 5.7, 6.4, 8.0, 10.0, 15.5, 17.0, 18.0, 18.8, 19.8, 24 = night, night, dawn, sunrise, goldenAM, day, day, goldenPM, sunset, dusk, night, night (smoothstep between keys).

| Field | night | dawn | sunrise | sunset | dusk |
|---|---|---|---|---|---|
| Sky top | .05,.09,.25 | .16,.22,.46 | .25,.42,.80 | .27,.31,.62 | .11,.13,.36 |
| Sky horizon | .16,.24,.46 | .88,.56,.58 | 1,.73,.52 | 1,.56,.36 | .78,.42,.54 |
| Light colour | .58,.70,1 | 1,.62,.46 | 1,.74,.52 | 1,.58,.34 | .78,.56,.78 |
| Ambient sky | .17,.23,.45 | .42,.45,.72 | .50,.60,.86 | .50,.48,.74 | .30,.30,.56 |
| Fog | .13,.19,.38 | .74,.60,.66 | .92,.79,.70 | .95,.66,.56 | .44,.34,.48 |
| Exposure offset | −1.15 | −0.4 | −0.1 | −0.15 | −0.6 |
| Saturation offset | −14 | 0 | +2 | +5 | −4 |

Day values are whatever the scene has at start: sun (1,0.91,0.78) 1.45; ambient sky (0.60,0.73,1.0), equator (0.80,0.80,0.78), ground (0.52,0.45,0.35); fog (0.74,0.86,0.98) linear 120–950 m; sky fallback top (0.20,0.47,0.92), horizon (0.80,0.90,1), bottom (0.60,0.76,0.92).

What changes at night:

- Stars and moon appear (sky shader `_NightAmount`, stars rotate with the hour).
- Lamps: house windows gain emission (1.7, 1.05, 0.45) and objects named "Lantern"/"Lamp" brighten (×2.6), plus up to 12 point lights (1, 0.74, 0.42), range 8, intensity 2.2. They come on from late golden hour until after dawn, and at half strength in squalls.
- Music switches to the night variant of the explore track.
- Ocean reflection dims (× (1 − 0.85·night)).
- Content gated on night: Starlight Purr's shooting star (needs `NightAmount` > 0.3 or 0.5); Purr's body light and firefly pounces.
- No enemy or other gameplay changes at night were found.

## 4.2 Weather (`Weather.cs`)

Two states only: clear and rain squall.

| Item | Value |
|---|---|
| Time between squalls | random 3–7 in-game hours (450–1050 real seconds) |
| Squall length | random 60–180 real seconds |
| Ramp in/out | 18 s |
| Rain | 1500 drops/s at full strength, max 4000, fall speed 18 m/s, emitted in a 40 × 40 m box 14 m above the camera, slanted by the wind; colour (0.62, 0.70, 0.85, 0.5) |
| Ripples | 70/s within 14 m ahead of the camera on flat surfaces and the sea |
| Lightning | Only at storminess > 0.75; every 7–22 s; 15% "near" (150–400 m), else 520–1700 m; flash light (0.78, 0.84, 1) intensity up to 2.2; thunder delayed by distance/343 s; near strikes shake the camera |
| Storm look | Fog end pulled in to 260 m, ambient ×0.68, exposure −0.35, saturation −18, cloud coverage ≥ 0.86, stars hidden |
| Gameplay effect | Wind strength raised to at least 1.0 (boats read wind); lamps half-lit. No damage, slipperiness or enemy changes |
| Indoors | Rain and wind streaks hidden |
| Dev key | F8 toggles a squall |

## 4.3 Wind (`WindSystem.cs`)

- One global wind: yaw in degrees (direction blown towards, 0 = +Z) and strength 0..1. Scene values: yaw 90, strength 0.8.
- `SetWindToward(dir)` snaps to 8 compass directions; this is what the Song of Breath calls to turn the wind to where Asa faces.
- Publishes shader globals `_GR_Wind` and `_GR_CloudShadow`. Read by the boat, foliage and grass shaders, cloud shadows, rain slant, falling leaves, wind streaks.
- Gust wave used by consumers: `0.55 + 0.45·sin(time·0.6 − dot(posXZ, dir)·0.05)`.
- Frostcrown snow uses its own fixed wind (0.7, 0, 0.25).

## 4.4 Grass and foliage

GPU grass (`GrassField.cs`, built in `PSB.Foliage.cs`): 56 blades/m² × per-cell density baked on a 0.5 m grid (zero on paths, sand, cliffs, under buildings); blade height 0.42 m × (0.65–1.35); blade colour = ground colour, tip (0.86, 0.93, 0.50); full density to 12 m, thinning to 10% at 55 m, none beyond; 3-segment blades within 18 m, single triangles beyond; visible budget 150,000 blades (caps 600,000 home, 120,000 Shrine Isle); bends away from the player within 1.15 m. Not cuttable.

Cuttable tall grass (`CuttableGrass.cs`, placed in `PSB.WorldFX.cs`): up to 24 patches of 3–6 clumps on the old core (seeded random positions, ≥ 17 m from the square). One staff hit cuts a clump to stubble with 10–16 flying slivers and `sfx_grass_cut`; it regrows after 40 s. Drop: 15% chance to raise the drop event, which then rolls a heart (15% if hurt) or a shard (10%). Walking through leans the blades and plays `sfx_bush`.

Bushes and trees (`FoliageInteraction.cs`): bushes lean and rustle when pushed through; trees shed 4–7 leaves when bumped at speed or struck; wind gusts shed occasional leaves. Broadleaf trees and palms are climbable.

## 4.5 Water

- Ocean: section 1.8.
- `Waterfall.cs`: default height 5, width 1.6, throw 1.3; colours top (0.42, 0.78, 0.95), mid (0.62, 0.88, 1), foam (0.96, 0.99, 1); flow 3.2 m/s; foam disc on the sea, mist (16/s) and droplets (34/s); 3D loop audible 3–38 m (`amb_waterfall`).
- Underwater zone: section 1.9.

## 4.6 Song objects

Note colours (`Runtime/Core/Music/Helix.cs`): A (0.98, 0.36, 0.33) #FA5C54 red; T (0.99, 0.80, 0.25) #FCCC40 gold; C (0.30, 0.62, 0.98) #4D9EFA blue; G (0.36, 0.86, 0.45) #5CDB73 green.

| Object | What it does | Numbers / text |
|---|---|---|
| Singing Stone (`SongStone.cs`) | Grey silenced stone. Within 7 m it sings its phrase every 7 s. The player answers with the complement (A↔T, C↔G) on the Helix. The home stone's phrase is G A C, so the answer is C T G. On success: restore sound, ring (0.75, 0.95, 1) r 10, colour returns over 2 s, the zone's song rises by 0.35, and it teaches the song id `roots` (Song of Roots). | Hint: `"The stone is singing... hold {HelixKey} and answer it with the matching notes.\n(A answers T, C answers G)"`. If no song is taught: `"The stone's song returns!"` |
| Song Plant (`SongPlant.cs`) | Dormant seed. When a song with the Growth effect (Song of Roots) is played within 12 m, its hidden shape (leaf ramp/bridge) grows over 2.5 s. The one in the world grows a leaf ramp from the seed at (−8, −12) to the Lookout Pillar at (−16, −12). | `"The roots answer your song."` |
| Song Zone (`SongZone.cs`) | Circular region holding a "song of place" value 0..1. Silence = 1 − song. Drives the global desaturation `_GR_Silence` (smoothed at 2/s) and the ambient audio level (1 − silence). Zones: `home-island` 0.25 (radius 185.6), `shrine-isle` 0.35 (r 90), `frostcrown-isles` 0.85 (r 230). | Restores: stone +0.35, pillar puzzle +0.5; other restore amounts are in the combat/story code |
| Song Pillar puzzle (`IslandPuzzle.cs`) | Pillars sing a phrase in turn when Asa is within the hear radius (11 m default), repeating every 10 s. Ring them back in order by striking with the staff or playing the note on the Helix. Wrong pillar resets (bonk). 6 s timeout. Solved: zone song +0.5, linked chest unseals after 1.2 s, flag `puzzle:<id>`. | `"The pillars sing in turn...\nRing them back in the same order: strike them, or answer on the Helix."` / `"The shrine's song returns!"` |
| Song Key (`SongKey.cs`, `PSB.SongKeys.cs`) | Four collectible bronze keys with a glowing crystal shaft, one per note: A "Red Song Key", T "Gold Song Key", C "Blue Song Key", G "Green Song Key". Float, spin, glow. Collected within 1.3 m. Flag `songkey:<id>`. | `"You found the {Name}!\nSong Keys: {n} / 4"`; last: `"You found the {Name}!\nAll four Song Keys are yours."` |

Song Key placements: A `shrine-isle` under the Shrine Isle gate (after the pillar puzzle); C `sea-stack-alcove` in the Sea Stack Cove alcove (always there); G `warden-clearing` at ≈(4, ground + 1.25, 31.5) (after the Grey Warden is freed); T `fortress-keep` on the Hush Fortress keep roof 3.2 m in front of the Song Jar (after the jar is opened). No door, lock or other consumer of the keys exists in the code read: what the four keys unlock is not determined. Concept: `docs/concept-art/props/song_keys_*.png`.

## 4.7 Breakables, chests, loot, pickups

Breakables (`Breakable.cs`, `PSB.Interactables.cs`): one hit of any damage (or rolling into it) shatters it; respawn after 90 s when the player is ≥ 10 m away and it is off-screen.

| Kind | Heart chance (only if hurt) | Shard chance (otherwise) | Sound |
|---|---|---|---|
| Clay pot (tall / round) | 0.45 | 0.22 | `sfx_pot` |
| Barrel | 0.35 | 0.25 | `sfx_crate` |
| Crate | 0.35 | 0.25 | `sfx_crate` |
| Interior pots | 0.6 | 0.3 | `sfx_pot` |
| Sea cave pots | 0.5 | 0.25 | `sfx_pot` |

Pot colours: (0.88, 0.53, 0.32) / (0.76, 0.43, 0.26) / (0.58, 0.31, 0.20), with a band in note C (tall) or note A (round).

Treasure chests (`TreasureChest.cs`): contents are Song Shards or a Heart Container (+1 max heart). Open range 1.9 m. Open sequence ≈ 4 s cinematic: lid rattles, opens to −105°, golden beam, item rises 1.25 m, fanfare, dialogue box, item flies into Asa. Flag `chest:<id>`. Sealed chests carry a "Silence Seal" and are opened by their puzzle.

| chestId | Where | Contents | Sealed |
|---|---|---|---|
| `ledge-top` | Home, (27.4, −20) on the 2.6 m ledge block | 5 shards | no |
| `song-tree` | Home, (2.4, −2.1) | 8 shards | no |
| `wilds-ridge-stones` | East Ridge ring centre | 12 shards | no |
| `wilds-ruins` | Singers' Ruins | 15 shards | no |
| `house1-heart` | Inside the Red-shutter Cottage | Heart Container | no |
| `shrine-isle` | Shrine Isle hilltop | Heart Container | yes (pillar puzzle) |
| `frostcrown-shrine` | Frozen shrine | Heart Container | yes (frost pillars) |
| `sea-stack-alcove` | Sea Stack Cove | 8 shards | no |
| Camp chests | Husk Camp West: 3 shards + 2 hearts; Camp Island 2: 2 shards + 1 heart; Ruins guardians: 3 shards + 2 hearts (burst at the brazier) | | opened by freeing the camp |

Chest text (verbatim): hint `"A treasure chest! Press {InteractKey} to open it."`; sealed hint `"A treasure chest... sealed by silence."`; default sealed message `"The chest is bound shut by a silent song."`; Shrine Isle `"A knot of silence binds the lid.\nPerhaps the pillars' song could loosen it..."`; Frostcrown `"Frost binds the lid fast.\nThe ice pillars hum a tune... perhaps they want it sung back."`. Dialogue, speaker `"Song Shards"`: `"You found {shardCount} song shards!"`, `"Each one still hums a note of the island's song. (Shards: {total})"`. Speaker `"Heart Container"`: `"You got a Heart Container!"`, `"Your heart grows by one whole heart, and it fills right up with song."`

Interior and hidden loot (`InteriorLoot.cs`): kinds Song Shards, Hearts, Heart Piece (4 pieces = 1 heart container), Map Fragment (reveals map markers). Found once; flag `houseloot:<id>`.

| lootId | Where | Contents |
|---|---|---|
| `house0-pot-door` | Blue cottage, pot by the door | 5 shards |
| `house0-bed` | Blue cottage, under the bed | Piece of Heart |
| `house0-drawer` | Blue cottage, drawer | Map fragment: `moralith`, `drowned-choir`, `sunken-*` |
| `house1-pot-door` | Red cottage | Piece of Heart |
| `house1-pot-hearth` | Red cottage | 3 hearts |
| `house1-drawer` | Red cottage | 10 shards |
| `house2-bed` | Green cottage, under the bed | Map fragment: `silent-organ`, `snow-island`, `far-island`, `sea-stack-cove` |
| `house2-drawer` | Green cottage | Piece of Heart |
| `house2-pot-bed` | Green cottage | Piece of Heart |
| `house2-pot-door` | Green cottage | 8 shards |
| `house2-pot-hearth` | Green cottage | 3 hearts |
| `wilds-sea-cave` | Sea cave tall pot | Piece of Heart |
| `neve-gift` | Given by Neve | Piece of Heart |

Loot text (verbatim): drawer label `Open the drawer`, hint `A chest of drawers.`; bed label `Look under the bed`, hint `Something glints under the bed...`; `"Song shards were hidden here!  (+{amount})"`; `"You found a Piece of Heart!  ({inSet}/4)  Gather 4 to grow a new heart."`; `"A Piece of Heart! That makes 4: your heart grows by one whole heart!"`; `"A torn piece of an old sea chart! Your map now marks: {names}.  ({mapKey}: map)"`; `"A torn piece of an old sea chart! Its marks will show on your map when those waters are near.  ({mapKey}: map)"`.

Pickup models (`PSB.Systems.cs`): heart = plump candy heart, scale 0.22, gradient (0.8, 0.1, 0.2) → (1.0, 0.52, 0.58), halo (0.55, 0.12, 0.18); song shard = six-sided crystal, scale 0.22, colours (0.9, 0.98, 1.0) / (0.5, 0.82, 1.0) / (0.36, 0.5, 0.95), halo (0.2, 0.45, 0.7).

Sunken treasure (`SunkenTreasure.cs`): chest on the seabed marked by a glow pool, glints, bubbles and circling gulls. Stop the boat (speed < 3 m/s) within 7 m and press Interact, or land a boat hop within 10 m; a ~6 s haul cinematic grants the shards. Flag `sunken:<id>`. Text: `"Gulls circling low over a glimmer... Stop the boat over it and press {InteractKey}."`; `"Too fast! Lower the sail and stop over the glimmer to haul it up."`; `"Hauling it up..."`; `"The splash shakes something loose below!"`; dialogue title `"Sunken Treasure"`, then the flavour line and `"Inside: {shardCount} song shards, still humming. (Shards: {total})"` or (grand) `"Inside, a whole hoard: {shardCount} song shards! (Shards: {total})"`. Flavour lines: east shoal `"A barnacled sea chest, lost overboard from some long-ago trading boat."`; north reef `"A chest wrapped in kelp. Its lock has rusted clean through."`; south ledge `"A little chest that settled on a sandy ledge, out of reach of the tide."`; far deep `"A captain's strongbox, far out where the deep water hums. Whoever lost it was carrying something precious."`

Flotsam (`Flotsam.cs`): drifting barrels/crates/driftwood broken by ramming with the boat or striking. Reward: 40% heart if hurt; otherwise barrel 1–3 shards, crate 2–3, driftwood 1–2. Respawns after 150–240 s elsewhere. Text: `"A heart!"`, `"Song shard  x{total}"`.

Underwater text (`UnderwaterZone.cs`, `HiddenBubble.cs`, `DrownedBell.cs`): `"The water here is impossibly deep, and far below, something glimmers.\nPerhaps the guardian of these waters knows a way down."`; `"The Breath of the Deep stirs. Hold {dive} to dive, {up} to rise."`; `"Air!"`; `"Bubbles of air! Asa breathes deep."`; `"Your breath is running out! Swim up, find a vent, or a hidden bubble of air."`; `"A hidden bubble of ancient air! Asa can stay under longer.  ({n}/{total})"`; `"A drowned bell, grey and silent. Perhaps a song could wake it."`; `"A drowned bell rings again! ({n} / {total})"`; `"The last drowned bell sings again! Far below, something great begins to move..."`; `"The three bells sing as one... the sanctum door rolls open!"`; dialogue `"The Choir's Heart"`: `"You found the Choir's Heart!"`, `"The last breath of the Drowned Choir's song, kept safe in the dark. Your heart grows by one whole heart."`, `"Around it lay {rewardShards} song shards, still humming. (Shards: {total})"`; HUD `"Depth {depth:0} m"`.

## 4.8 Ladders, crawl spaces, keys, doors, checkpoints

- `Ladder.cs`: a foot transform with height (default 6) and width 0.62; grabbed by walking into it or Interact; climbing itself is in the player controller. Optional one-time reward at the top. Ladders in the world: Lookout Tower (reward 1 shard, message `From up here, the whole island hums.`), Sea Stack Cove (6.3 m), Hush Fortress wall / terrace / keep ladders (5.1 / 5.0 / 6.0 m).
- `CrawlSpace.cs`: a box volume that auto-crouches the player; real low colliders stop him standing. In the world: Crawl Rock near the ledge course (reward 1 shard) and the fortress culvert.
- Doors: only the three cottage front doors (interior teleport) and the Drowned Choir sanctum door (opens on 3 bells). The fortress gate is permanently open.
- Keys: only the four Song Keys (collectibles; no lock found).
- Checkpoints: Hush Fortress has three (dock, terrace, keep roof); the Maestro fight has one at the top of the grand stair. No general checkpoint object lives in `World/`.

## 4.9 House interiors (`InteriorDirector.cs`, `HouseInterior.cs`, `PSB.Interiors.cs`)

- Each cottage gets a real room built in the same level at (hut X, 2000 + index × 90, hut Z), inside a dark void box (colour (0.035, 0.026, 0.03)) that blocks the sun.
- Entering: prompt `"Go in"` / `"Go outside"` within 0.95–1.15 m of the door; first-time hint `"{houseName}. Press {InteractKey} to go inside."`; input locks, door latch + wood step sounds, fade to (0.03, 0.02, 0.02) over 0.32 s, teleport, fade back over 0.384 s; the HUD shows the house name for 1.8 s.
- Room: 5.0 × 4.4 m, eaves 2.6 m, ridge 4.18 m; one-sided walls so the camera looks in doll's-house style. Board floor, dado + plaster walls tinted with the house paint, window with curtains, hearth with flickering light (1.0, 0.74, 0.46) intensity 1.7, range 7.5.
- Furniture: bed, rug, table with bread/apples, 2 stools, shelves with jars and books, hearth + firewood, chest of drawers, barrel, crates, pots. Loot per house in 4.7.

## 4.10 Snow region (`SnowRegion.cs`) and signposts (`FrostSignpost.cs`)

- Weight = 1 inside 240 m of (0, 0, 1150), 0 beyond 400 m. First visit within 260 m sets `place:frostcrown-isles` and shows `"The Frostcrown Isles.\nSnow squeaks underfoot, and Asa's breath hangs in the air."`
- Fog → (0.80, 0.86, 0.95), start 14, end 380; ambient → sky (0.62, 0.72, 0.92), equator (0.74, 0.80, 0.91), ground (0.62, 0.66, 0.76); white balance temperature −16, tint +3.
- Snowfall 420 flakes/s (max 2600) in a 48 × 48 m box above the camera, fall 0.9–1.7 m/s; none inside the shrine (10.5 m).
- Footprints every 0.62 m (pool 160, life 30 s, tint (0.50, 0.60, 0.82, 0.6)), snow puffs per step, glints on ice, breath puffs every 2.6 s, sparkles 28/s.
- Wind loop `amb_wind` at pitch 0.82. No cold damage or warmth meter.
- `FrostSignpost`: shows its message once per approach, on foot within 2.6 m, for 5 s. All signpost messages are in section 2.10.

## 4.11 Ambient life

| Animal | Count / place | Behaviour | Source |
|---|---|---|---|
| Gulls | 11 over the home coast (centre (5, −5), radius 48, height 17); 5 following the boat; 4–6 over each sunken treasure | Circle, flap/glide; perch on dock posts, roofs and fence posts for 14–40 s and take off when Asa comes within 5.5 m | `AmbientFlock.cs`, `PSB.Life.cs`, `PSB.Sailing.cs` |
| Butterflies | 3 flocks of 4 at (−22,−4), (16,12), (−4,−36); 6 flocks of 3 in the wilds | Jittered loops ~0.9 m up; wings in Helix colours | `AmbientFlock.cs`, `PSB.Wilds.cs` |
| Songbirds | 2 flocks of 5 (East Ridge, North Woods) | Brown, circle at 12 / 22 m | `PSB.Wilds.cs` |
| Fireflies | 26 over the woods stream, 12 at the falls pool, 28 in Darach's glade | Drift and blink, colour (0.8, 1.0, 0.45) | `DarachGlade.cs` |
| Leaping fish | pool of 8 | Leap beside the sailing boat or in shallows near Asa every 1.6–4.5 s (`sfx_fish`) | `SeaLife.cs` |
| Dolphins | pool of 4 | Pod of 2–4 rides beside the boat for 22–40 s when boat speed > 5 m/s and depth > 3.5 m (`sfx_dolphin`) | `SeaLife.cs` |

## 4.12 Small utilities

- `DistanceCull.cs`: per-renderer cull distance = clamp(bounds diagonal × 38, 55, 900) m; shadows stop at 35% of that; objects over 120 m are never culled. `CullOverride.cs` overrides it (terrain chunks never cull).
- `CameraPassThrough.cs`: marker for interior walls the indoor camera may pass through.
- `TrialIdle.cs`: breathing/head-turn idle for a character-trial statue.
- `Sweetroot.cs`, `DarachGlade.cs`, `PurrStarfall.cs`: see section 2 (Darach, Purr).

## 4.13 Scene lighting and post-processing (`PSB.Lighting.cs`, runs last)

Sun (1, 0.91, 0.78) intensity 1.45, soft shadows 0.92, shadow distance 90 m, 2 cascades. ACES tonemapping. Bloom 0.85 (threshold 0.95, scatter 0.72, tint (1, 0.92, 0.80)). Exposure 0.05, contrast 10, saturation 20. White balance +6 / +1. Vignette 0.2. SSAO intensity 3.5, radius 0.35. 4× MSAA, SMAA High, camera FOV 58–62, far clip 1600. All world materials use a soft toon shading style (wrap 0.5, warm terminator (1, 0.55, 0.38), ground bounce (1, 0.86, 0.68)); character materials use style 0.5 with outline width ≤ 1.15.

---

# 5. How characters and props are built

All paths are relative to `unity-package/Editor/` unless stated. Every model is generated at editor time by C# code; no authored mesh, rig or texture files exist. Inputs are concept sheets (PNG/JPG) in `docs/concept-art/characters/` and `docs/concept-art/props/` (also searched first in `Editor/TrialRefs`). Generated meshes, textures and materials are saved under `Assets/GodsRhythm/Trials/<Kit>`. Hex values below are `round(v*255)` per channel.

## 5.1 Common conventions (source: `StylisedCharacter.cs`, `AsaTrialParts.cs`, `AsaTrialImaging.cs`)

- Sheet space: every view is treated as 1024 x 1536 reference pixels, x right, y down.
- Scale: `MetresPerPx = height / (sole - top)`. Model space: soles at y = 0, figure faces +Z, `X = -(x - cx) * s`, `Y = (sole - y) * s`, `Z = z * s`.
- Views per character: `<name>_front.png`, `<name>_back.png`, `<name>_side_a.png` (and `_side_b.png` when the first profile faces the other way).
- Silhouette key (`AsaImg.BuildMask`): studio-grey background estimated per row from 12 edge pixels; a pixel is foreground when chroma difference > 16 or luminance difference > `lumThr` (default 28); flood fill from the border; enclosed holes of at least 900 px² are removed; largest blob kept; a "safe" mask is the silhouette eroded 3 px (used for colour sampling).
- Enemy sheets are on white instead: background = min channel > 222 and (max - min) < 22, flood from border; holes >= max(600, n/1000) px removed; specks < max(150, n/4000) dropped (`StylisedEnemies.cs`).
- Interpolation: key tables are baked with Catmull-Rom (512 samples) or Hermite (`AsaRig.Curve`).
- All generated materials use the custom toon shader (section 5.9). Materials whose name contains "Tint" are skipped by the later lighting pass.

## 5.2 Shell body (source: `StylisedCharacter.cs`, class `StylisedBody`)

Used for villagers, crew, cast, and (in a variant) enemies. One closed two-sided shell is made from the front silhouette.

1. Body mask = front foreground minus the head box (when the character has a rebuilt head). A neutral-grey ground shadow in the last 80 rows is dropped (max - min < 22 and max > 85) unless `keepGround`.
2. Depth field (half-thickness in px per pixel), one of:
   - Two-view hull (default, `hull = true`): for each row, a back and front limit relative to a body axis, taken either from hand-drawn profile triples (5.3) or automatically from the side picture (body axis = mean centre between 35 % and 70 % of the height; median window `round(hullSmooth*1.5)`, then Gaussian sigma = `hullSmooth`, default 5). Each row run is filled with a superellipse of exponent 2.6. Runs at least `bodyShare` x the widest run are "body" (half-depth `min(zh, 1.8*rr)`); narrower runs are limbs (`min(zh, rr, 70)`). `bodyShare` = 0.4 with hand-drawn profile (blur 12), 0.6 automatic (blur `max(6, hullSmooth*1.4)`). Two in-mask smoothing passes.
   - Inflate (fallback): each row run becomes an ellipse; main run depth = `clamp(profile half-depth * 0.94, 0.5*rr, depthRatio*rr)`, Gaussian-smoothed along rows (sigma 20, window +-44), capped at 1.6*rr; side limbs `min(rr, 70)`; three box-blur passes radius 9.
   - Both: edge rounding `z *= sqrt(min(1, dist/9))` using a chamfer distance to the outline; minimum thickness +-0.6 px.
3. Mesh: grid nodes every `g` px, `g = clamp(ceil(sqrt(area*4/38000)), 5, 11)` (about 38 000 triangles per body). Interior nodes are duplicated front/back; rim nodes snap to the nearest mask pixel and are shared by both faces.
4. Submesh 0 = front and back faces; UV left half = front picture, right half = back picture. Submesh 1 = flank quads where the mean sideways-facing component is >= 0.68 (0.84 in "calm" flank mode), with their own chart: `u = 0.5*side + 0.5*clamp((z - rowBack)/span, 0.01, 0.99)`, v runs down the figure.
5. `Patch()` makes small elliptical patches (5 rings x 20 segments) that sit on the shell front, used for painted-face eyelids and mouths.

## 5.3 Hand-drawn profiles (source: `StylisedCharacter.cs`, per-character `StylisedSpec`)

A profile is a list of triples `(row, back, front)` in profile-picture pixels, measured from `profileAxis`; negative = behind the axis. Values are scaled by front-height / profile-height, interpolated with the Hermite curve, and clamped so front >= back + 6. They replace the automatic side-picture measurement when the profile view is unreliable.

| Character | profileAxis | Triples (row, back, front) |
|---|---|---|
| Oyo | 450 | 25,-60,70; 100,-250,320; 230,-300,410; 330,-315,380; 420,-320,260; 520,-305,330; 700,-280,380; 860,-250,370; 950,-220,215; 1100,-200,200; 1200,-165,170; 1300,-120,120; 1420,-110,285; 1505,-105,285 |
| Song Spirit | 250 | 45,-45,45; 130,-100,60; 220,-110,50; 300,-150,70; 450,-170,90; 600,-180,100; 800,-170,100; 1000,-170,110; 1200,-200,120; 1400,-160,150; 1512,-170,150 |
| Teodor | 420 | 215,-110,50; 300,-170,60; 400,-200,50; 500,-270,60; 650,-275,60; 800,-235,80; 950,-230,80; 1050,-200,60; 1150,-170,50; 1250,-150,30; 1350,-130,-35; 1440,-160,55; 1512,-160,60 |

Other shell characters use the automatic profile.

## 5.4 Per-part volumes: Asa, the player (source: `AsaRealisticTrial.cs`, `AsaTrialParts.cs`)

Asa is not a shell. Each body part is a parametric tube (`AsaTube`) of superellipse cross-sections (default exponent 2.12) driven by key tables in sheet pixels; u = 0 back, 0.25 picture-right, 0.5 front, 0.75 picture-left. `AsaRig`: CX 508, TOP 10, SOLE 1512, `S = Height/1502`. Player height constant 1.30 m (about 1.33 with head scale 1.13); the standalone statue is 1.45 m.

| Part | Keys | Mesh resolution (player / statue) | Texture |
|---|---|---|---|
| Torso | 13 keys, y 300-985, half-depth 72-123 px, hem 947-988, caps 0.06 / 0.05 | 88x100 / 104x128 | 2048² |
| Cowl | 7 keys, y 262-426, exponent 2.05 | 80x32 / 88x40 | 1024² |
| Cape (scarf tail) | y 300-1190, inner x 545, thickness +-11 px, folds 12 / 3 px, scalloped hem | upper 96x30 + lower 96x32 hinged (v 0-0.5 and 0.44-1) / 112x64 | 1024² |
| Arms | ArmL 11 keys; ArmR 8 keys (bent, statue only; player mirrors ArmL) | 40x72 / 44x84 | 1024² |
| Legs | 14 keys, y 880-1512, exponent 2.2, snapped to mask rows 1000-1508 (window 12) | 48x96 / 56x116 | 1024² |
| Head | see 5.5 | 120x120 / 140x140 | 2048² |
| Hair cap | see 5.5 | 80x48 / 96x60 | 1024² |
| Hair locks | 170 locks, 12 segments, 6 sides / 210, 14, 8 | - | 128x256 |

Tube shading/projection (`AsaTube.Shade`): front and back pictures blended by a smoothstep on normal z from -0.3 to 0.3; profile picture weight `|n.x|^5`; UV inset 0.45-1 toward the silhouette centre. Emblem emission ellipses: front (531,676; 44x88), back (490,395; 30x40); tunic emission 1.6.

## 5.5 Heads and faces (source: `AsaTrialHead.cs`, `AsaTrialFace.cs`, `StylisedCharacter.cs` classes `StylisedFaceHead`, `StylisedHood`, `StylisedHead`)

Base head (`AsaHead`): centre x 508, z -20, exponent 2.15, forward shear 0.14 about row 95, neck row 258. Ring keys (px):

| Table | Values |
|---|---|
| KY | 26, 28, 36, 50, 70, 90, 110, 135, 160, 185, 205, 220, 230, 245, 265, 300 |
| KW (half-width) | 0.5, 22, 40, 54, 64, 69, 71, 70, 65, 57, 48, 40, 41, 44, 45, 47 |
| KF (front) | 0.5, 30, 55, 78, 96, 102, 104, 100, 101, 103, 101, 92, 66, 52, 50, 50 |
| KB (back) | 0.5, 30, 58, 78, 90, 94, 94, 90, 80, 66, 56, 52, 52, 48, 48, 50 |

- Landmarks: eyes (478,133) and (540,133), nose tip y 158, mouth y 187.5, chin y 228. Relief is a sum of Gaussians: nose 3 to 14 px, sockets -5, brow +2, cheeks +2, lips +3.2, chin +4; ears 14 px out.
- Villager heads reuse the same tables, re-proportioned (`StylisedFaceHead`): width x `1 + cheekFull*gauss((y-195)/38) + jawWide*gauss((y-226)/18)`; front += `chinOut*gauss((y-215)/15)` for rows <= 250; relief adds `cheekPuff` at (+-40,172; sigma 20,18), `-noseSmall` at (0,150; 11,16), `browDeep`, `-cheekHollow` at (+-40,186; 14,16). Head scale = `MetresPerPx * HeadK * headEnlarge`, `HeadK = (chinY - eyeY)/95`.
- Head texture for villagers is painted, not photographed (512²): flat skin, blush toward (240,138,128) at (+-41,169), nose shadows 0.24 / 0.12, freckles on a 6.5 px grid (hash < 0.42, colour (196,112,70)), wrinkles at rows 86/95/104 plus crow's feet, flour toward (250,246,238).
- Face rig layers (`AsaFace`), back to front, no alpha or stencil: eye white (12x8, lift 0.8 px) > iris disc (28 segments) > upper lid (12x10; submesh 0 skin, submesh 1 lash; lift +2) > face mask (skin patch with almond holes, 40 around x 6 rings, head-atlas UVs, lift +4) > brows (12 steps, lift 0.8). Eye half-width 23, up 9.6, down 8.2, iris radius 9.6, lid half-height 29, lid drop 39.5 px (blink = slide lid down by `lidDrop`; lid squashes to 35 %). Brow centres (543,114.5) and (475,114.5).
- Mouth: one mesh per shape under a `Mouth` pivot, shapes swapped by activating one child. Each has submeshes lips / dark interior / teeth, 16 segments.

| Shape | halfWidth | bend | up | down | teeth |
|---|---|---|---|---|---|
| Neutral | 23 | 1.8 | 0.55 | 0.55 | 0 |
| Smile | 27 | 4.2 | 0.6 | 0.6 | 0 |
| OpenSmile | 26 | 3.2 | 0.5 | 10.5 | 1 |
| Shout | 17 | 0 | 6.5 | 10.5 | 1 |
| Frown | 21 | -2.8 | 0.55 | 0.55 | 0 |
| Wince | 21 | -1 | 3 | 3 | 2 |
| Gasp | 10 | 0 | 7 | 8 | 0 |

- Asa has all seven shapes. Villagers get two: `MouthClosed` and `MouthOpen` (inactive), chosen by the spec indices `mouthClosed` / `mouthOpen`.
- Hair cap (`AsaHairCap`): KY 12,15,22,34,56,80,110,140,170,200,228,250; KW 0.5,20,44,62,76,82,82,79,72,62,54,50; KF 0.5,22,52,84,106,113,113,106,98,84,70,58; KB 0.5,22,52,86,104,110,112,110,104,92,76,62; lower edge follows a hairline function.
- Locks (`AsaHairWork.BuildLocks`, seed 4711): tubes rooted on the cap, first third on the crown; radius 10.5-14.5 px, spiral radius 8-14, 0.55-0.95 turns, length <= 92 px. Villagers: 8 segments, 5 sides, scaled by `hairCurl`, `hairLength`, `hairRadius`, optional spiky tips.
- Hair modes (`StylisedSpec.hair`): 0 curls; 1 curls + bun (ellipsoid radii 50,46,46 px at (CXH, 30, ZH-78), 28x18); 2 hood + beard; 3 / 4 painted hat or hair kept, only the face rebuilt (3 with beard); 5 no rebuilt head (painted-face mode).
- Hood (`StylisedHood`): 14 rings, KY 2..345, KW 0.5..152, KF 0.5..122, KB 0.5..146; hem `lerp(76,336,open) + 7 sin(11*2pi*u) + 4 sin(29*2pi*u + 1)`; hood colour = lerp(sampled shawl, `hoodColor`, 0.75), texture 256².
- Beard: 5 rows at y 172,186,198,210,220 with 7 + row locks each (8 points, 6 sides, length 34-52 + 6*row, radius 7.5-10.5), moustache 3 locks per side, seed 77.
- Painted-face mode (hair 5; `WirePaintedFace` in `StylisedVillagers.cs`): eyes and mouth stay as painted pixels on the shell. Per eye an elliptical lid patch (half-size eye hw*1.25 by hh*1.25/0.35) sits 5 px behind the shell and is pushed forward and squashed to 35 % at runtime to blink; a mouth patch lifted 3 px, colour (0.24,0.08,0.09), is shown when talking.

## 5.6 Texture painting and projection (source: `AsaTrialImaging.cs`, `StylisedCharacter.cs`, `StylisedCreatures.cs`)

Image operations (`AsaImg`):

| Operation | What it does |
|---|---|
| `Bake(W,H,P,centre,wrapU,shader)` | Rasterises a surface function into an atlas on a 320x448 sample grid |
| `Inpaint` | Floods colour outward from covered texels into empty ones |
| `Delight(amount)` | Removes painted lighting: 1/8 downsample, blur radius w/14, gain clamped 0.72-1.45 |
| `Painterly(kuwahara, blurRadius, rangeSigma, levels, posterise, saturation, brightness, wrapU)` | Kuwahara + bilateral smoothing, optional posterise, saturation and brightness |
| `LiftSkin(target, desaturate, tintMarks)` | Pulls skin toward a target colour; scale marks re-tinted toward (118,190,204) at 0.75 |
| `MatchMean` | Shifts a texture's mean colour to a reference |
| `EmissionFromAtlas` | Builds an emission map from an atlas |
| `Import` | Mipmaps on, anisotropy 4, max size, high-quality compression when requested |

Recipes:

| Target | Recipe |
|---|---|
| Asa parts (`BakePart`) | Delight 0.6; LiftSkin(skin, 0.18); hair MatchMean 0.85; Painterly per kind: Face (1, 3, 30, sat 0.95, bright 1.1); ArmSkin (2, 3, 26, 1, 1.15); Hair (3, 3, 30); SoftCloth (3, 4, 36, 1.08, 1.25); Cloth (2, 2, 22, posterise 0.1, 1.08, 1.25) |
| Villager/cast body atlas | 2048²: front picture in left half; back picture warped row by row onto the front's extents (smoothed +-8 rows); optional profile projection where the shell is nearly edge-on (smoothstep 0.80-0.95); Inpaint; Delight 0.3; LiftSkin(skin, 0.18) if enabled; Painterly(3, 2, 22, 8, 0, 1.05, paintBrightness) |
| Villager/cast flank atlas | 1024x2048, halves = right / left flank, u back to front; profile picture projected and feathered into edge colours (0.04-0.22 at the back, `flankFrontFade` at the front, default 0.78); edge colours sampled 16-70 px inside the outline, smoothed over 7 rows (24 in calm mode) |
| Cast emission | `e = smooth(195,250,max) * smooth(20,70,max-min)`, emission colour 1.4 x `glow` |
| Enemy albedo | Delight(0.4 default) + Painterly(3, 3, 26, 8, 0, saturation 1.05, brightness 1.12); max 2048 albedo, 1024 glow |

Creature repaint (`ScRepaint(key, root)`, `StylisedCreatures.cs`): geometry, rigs and skin weights are kept; only vertex colours of vertex-coloured toon meshes are rewritten, `colour = lerp(old, target, strength)`, alpha (wind-sway weight) preserved. Default strength 0.85. Sheet is cleaned first: de-glow mask > 0.3, Inpaint, Delight 0.35, Painterly(3,3,26,8,0,1.05,1.08).

- Project mode: side view sampled by z along the body and y; front view weight `max(0,n.z)^3`; side weight `n.x² + 0.6 n.y² + 0.8 max(0,-n.z)² + 0.05`; detail factor `sqrt(clamp(lum/mean, 0.7, 1.35))`.
- Palette mode: 32 equal-count luminance bins from a sheet rectangle; mesh luminance (2nd-98th percentile) stretched onto the palette.

| Creature | Sheet | Material: mode, strength, source |
|---|---|---|
| Darach | `darach_forest_clydesdale.jpg` | "Darach Bark" Project 0.85; "Darach Leaves" Project 0.75; side rect (655,1165,760,450), front (215,1165,235,450) |
| Neve | `neve_arctic_axolotl.jpg` | "NeveFrostSkin" Project 0.85; "NeveGills" Project 0.8; side (660,1180,789,445), front (165,1175,335,450) |
| Purr | `starlight_purr_pet.png` | "PurrFur" Palette 0.85, rect (640,45,250,385), gold stars excluded |
| Rimewing | `rimewing_snow_leopard_griffin.png` | "RimewingFur" Palette 0.85 (1048,215,295,272); "RimewingFeather" 0.8 (1035,510,205,168); "RimewingBeakAndClaws" style only |
| Moralith | `moralith_sheet.png` | "MoralithHide" Palette 0.85 (990,20,180,312); "MoralithFin" 0.8 (600,797,260,165); "MoralithHorn" 0.8 ramp (0.24,0.18,0.10) > (0.60,0.47,0.26) > (0.90,0.82,0.60); "MoralithSeaweed" 0.8 ramp (0.16,0.20,0.06) > (0.42,0.46,0.16) > (0.66,0.66,0.30) |

## 5.7 Enemy kits and the Maestro (source: `StylisedEnemies.cs`, `StylisedMaestro.cs`)

Same shell idea, split into named parts so pieces can move. Part modes: 0 own shell; 1 armour plate lifted off the main surface (`lift` 12, `inner` 24); 2 detached shell hanging in front (`gap` 3). Part defaults: depthRatio 0.8, minHalf 4, maxHalf 150. Inflation uses both row runs and column runs (thinner wins): `d = min(max(rr*ratio, min(minHalf, rr)), maxHalf)`, three blur passes, edge rounding `sqrt(dist/edgeRad)` (9). Grid step per part `clamp(round(sqrt(4*area / max(200, tris*0.9*areaShare))), 3, 16)`. Atlas default 2048x1024. Kits are built once per editor session and shared by all instances; on failure the older sculpted model is kept.

| Enemy | Sheet(s) | Height | Triangles | Parts | Glow tint x intensity | Eyes |
|---|---|---|---|---|---|---|
| Silent Husk | `silent_husk_front_back.png` (front crop 0,0,800,1024; back 800,0,736,1024 flipped) | 1.72 m (s = 1.72/978) | 27 500 | Coral (thin, depthRatio 0.6, maxHalf 26, glow) + Torso (0.85, maxHalf 150) | (1,0.86,0.68) x 0.6 | (446,180), (554,200), size 0.045 |
| Husk Elder | `silent_husk_elder_front.png` mirrored; back from plain husk | 1.9 m (1.9/1246) | 27 500 | Coral (maxHalf 30) + Torso (maxHalf 170) | as Husk | (583,320), (460,340), size 0.05 |
| Mute Wisp | `mute_wisp_front_back.png` (0,0,780,1024 / 780,0,756,1024) | s = 0.0016 m/px (about 0.5 m body; exact not determined) | 28 000 | Head (ellipse 138x162 at (400,298), depthRatio 1), WingL / WingR (0.3, maxHalf 28, pivots (515,270) / (285,270)), Tail (0.4, maxHalf 30, pivot (400,440)) | (1,0.82,0.5) x 0.9 | not determined |
| Grey Warden | `grey_warden_front_back.png` | 4.1 m (4.1/962) | 50 000 | Torso (0.78, maxHalf 190) + 8 plates: PauldronR, PauldronL, Chest, Belt, Tabard, BracerL, GreaveR, GreaveL (lift 12, inner 26; unit meshes scaled by transform) | (1,0.9,0.8) x 1.1 | (428,170), (472,170), size 0.09, colour (0.5,0.45,0.4) |
| Hush Sentry | `hush_sentry_front.png`, `hush_sentry_back.png` | 1.72 m (1.72/1282) | 60 000, atlas 2048² | Robe (0.8, maxHalf 170) + Lantern (ellipse 44x118 at (592,690), mode 2, pivot (585,578)) | (1,0.8,0.55) x 1.2 | (476,158), (538,158), size 0.034, scale (1,0.5,1), colour (0.93,0.95,1) |
| Maestro | `maestro_front.png`, `maestro_back.png` (painted fog keyed out) | 2.15 m (2.15/1495); boss instance scaled 1.3x | 62 000, atlas 2048² | Head (ellipse 90x108 at (490,100), pivot (492,205)), MaestroOrganPipes, MaestroPipeBands (0.75, maxHalf 30), Baton Arm (pivot (330,330)), MaestroRobes, mantle plates MaestroMantle / MaestroPipeMouths (lift 10, inner 20) | (0.85,0.7,1) x 1.1 | (470,125), (513,122), size 0.014, colour (0.82,0.7,1) |

- Glow: a half-resolution glow texture per kit, blurred twice; glow quads are duplicated 2.5 px outside the surface where glow >= 0.035 and |n.z| >= 0.4, drawn with the additive glow shader (pulse 0.2, speed 2.2, two-sided). Eye glints are 3 crossed quads with a 64² radial dot (pulse 0.1).
- Sentry extras: lantern point light (1,0.72,0.4) intensity 1.3 range 3.2; eye spot light (0.72,0.82,1) intensity 2.5; smoke anchor (0,0.18,-0.05); icon anchor y 2.55.
- Maestro extras: baton = tapered tube, length 0.42 m, radius 0.011 to 0.0028, 10 sides, 14 rings, colour (0.07,0.06,0.08); helix point light (0.72,0.45,1) range 3.2 intensity 1.3 at sheet (505,270); up to 9 "Pipe Mouth" mist points per pipe cluster; back picture warp 6 %, smoothing 40 rows.
- Wisp lock-on marker height 0.85; Warden 4.3.

## 5.8 Rig and animation hooks

There are no skeletons on the stylised humanoids. Animation is rigid child transforms rotated about pivots by runtime scripts.

| Model | Hierarchy / pivots | Fields wired |
|---|---|---|
| Asa (`AsaRealisticTrial.BuildPlayerBody`) | Torso; Cowl; ScarfTail > ScarfTailB; ArmL; ArmR; LegL; LegR; Head (scale 1.13) > FaceMask, EyeWhiteL/R > EyeL/R, LidL/R, BrowL/R, Mouth > Mouth{Neutral, Smile, OpenSmile, Shout, Frown, Wince, Gasp}; Hair (scale 1.13) > Strands. Pivots in sheet px: head (508,258,-20), torso (508,640,0), arms (652,392,-4) mirrored, legs (567,880,0) / (446,880,0), cape (430,335,-105), lower cape (430,690,-150), staff row 1064 | `PlayerVisual`: sculpted, eyeWhiteSize, lidDrop, lidForward 0, headCentre, shoulderPivotL/R, hipPivotL/R, neckPivot, headPartMinY, swimPivot, scarfSwing 0.32, staffHandRest |
| Villager (`BuildVillagerBody`) | Torso; Head (at neck) > Hair > Strands, Bun or Beard, FaceMask, EyeWhiteL/R > EyeL/R, LidL/R, BrowL/R, Mouth > MouthClosed, MouthOpen | `Villager`: head, eyes, lids, brows, lidDrop = 39.5 x head scale, lidForward 0, mouthClosed, mouthOpen |
| Crew / cast (painted face) | Torso + lid patches + mouth patch; existing sculpted transforms, lights and anchors kept, sculpted renderers removed | `Villager` or `CastPresence`: lids, lidDrop 0, lidForward = 9 px x MetresPerPx, mouthOpen; `cp.glows` emptied |
| Enemies | One child per part at its pivot (wings, tail, lantern, plates, head, baton arm) | `MuteWisp.body`, bodyRenderers, legacy wing-flap clip; `GreyWarden.armorPlates`; Maestro: `CastPresence` head, glows, lights, baton, mistPoints |
| Creatures | Existing skinned rigs untouched | none changed |

## 5.9 Materials, shading and outline (source: `PrototypeSceneBuilder.cs` class `Mats`, `AsaRealisticTrial.cs`, `StylisedEnemies.cs`)

- Toon shader `GodsRhythm/Toon`: two-band cel shading with a shade colour, band threshold and softness, rim, sky rim, ambient strength, optional specular dot, optional emission, optional vertex colour, wind sway by vertex alpha, optional paint-stroke noise. Fallback when missing: URP Lit.
- Outline: inverted-hull second pass in the same shader (pass tag `SRPDefaultUnlit`), per-material `_OutlineEnabled`, `_OutlineColor`, `_OutlineWidth`.
- `Mats.Toon(name, colour)` defaults: shade = `lerp(c*0.64, (0.38,0.36,0.60), 0.32)`; outline colour = `lerp(c*0.25, (0.06,0.05,0.08), 0.55)`; outline width 1.3; rim 0.25; sky rim 0.3; band softness 0.04; specular black; paint 0.
- Stylised characters override: outline colour (0.30,0.19,0.14) #4D3024, width 0.75 (skin 0.5, hair cap 0.6; builder caps character outlines at 1.15); band threshold 0.5; band softness 0.28 (Asa) or 0.32 (enemies, creatures); rim 0.12; sky rim 0.2; ambient 0.5; paint 0; smoothness 0.05. Face layers, hair strands, flanks' inner parts and LOD copies have no outline.
- Enemy "Tint" materials rest at `_Saturation` 0.05 baked into the material.

## 5.10 LODs and performance (source: `StylisedPerformance.cs`, `SeBuildPerformance()`, runs last in the build)

| Item | Value |
|---|---|
| Character LOD0 > LOD1 switch | 8 % of screen height (about 21 m for a 2 m figure) |
| Character cull | below 1.5 % of screen height (about 115 m) |
| LOD1 triangle share | about 30 % of LOD0 |
| Minimum mesh size to get a LOD | 2000 triangles |
| Scenery LOD threshold | static meshes >= 6000 triangles, bounds diagonal <= 120; LOD1 below 12 %; never culled |
| Scenery exclusions | Island, Terrain, Ocean, Water, Sand, Ground materials; anything under gameplay scripts |
| LOD cross-fade | none |
| LOD1 materials | copies named "<name> LOD" with outline off; LOD1 renderers cast no shadows |
| Shadow distance for LOD0 bodies | about 27 m (`DistanceCull`) |

- Decimation is vertex clustering: cell = `diag / sqrt(tris) * 1.6`, iterated up to 8 times (x1.25 or /1.15) to hit the target; cluster key = cell + dominant normal axis (6 bins) + atlas half (u >= 0.5) so front/back charts never merge; result rejected if above 75 % of the original.
- LODs are applied to roots carrying Villager, StoryNpc, CastPresence, SilentHusk, MuteWisp, GreyWarden, HushSentry or MaestroBoss; LOD1 renderers are appended to each script's `bodyRenderers` array.
- Outline pass is disabled at material level wherever `_OutlineEnabled` is 0.
- Batching: enemy materials carry resting saturation in the material so no per-renderer property block is needed and the SRP Batcher can batch them. Kits (mesh, texture, material) are shared across instances.
- Triangle budgets: shell body about 38 000; husks 27 500; wisp 28 000; warden 50 000; sentry 60 000; Maestro 62 000. The island is noted as about 6 million triangles.

## 5.11 Builder table

Flags `UseStylised*` are all `true` in source; the stylised build is shipped, the sculpted builder runs first and remains the fallback if sheets are missing or the build fails. Heights for sculpted fallbacks: not determined.

| Character | Builder (file) | Stylised hook | Height | Key parts | Concept sheets | Status |
|---|---|---|---|---|---|---|
| Asa (player) | `BuildPlayerV2` (`PrototypeSceneBuilder.Characters.cs`) | `AsaRealisticTrial.BuildPlayerBody`, `BuildPlayerStaff` | 1.30 m (1.33 with head) | Tubes per part, head, 7 mouths, 170 locks, cape, staff | `asa_front/back/side_left/side_right.png` | Shipped |
| Asa (sculpted) | `CharBuildAsa`, `CharAsaStaff` (same file) | - | not determined | Lathed tunic, knot band, helix emblem | `asa_*`, `props/asa_staff.png` | Fallback |
| Asa (primitive) | `BuildPlayer` (`PrototypeSceneBuilder.cs`) | - | controller height 1.25, radius 0.3 | Primitives, cube staff | - | Legacy, unused |
| Asa statue | menu "Build Realistic Asa" (`AsaRealisticTrial.cs`) | - | 1.45 m | Higher-resolution parts, bent right arm | `asa_*` | Trial object |
| Pip (kid) | `BuildKid` (`People.cs`) | `BuildVillagerBody("pip")` | 1.05 m | Shell, head x1.18, 170 spiky curls, freckles | `pip_*.png` | Shipped |
| Marigold (baker) | `BuildBaker` (`People.cs`) | `BuildVillagerBody("marigold")` | 1.45 m | Shell, head x1.22, 140 curls + bun, flour | `marigold_*.png` | Shipped |
| Old Teodor (fisherman) | `BuildFisherman` (`People.cs`) | `BuildVillagerBody("teodor")` | 1.6 m | Shell (hand profile), head x1.3, hood, beard | `teodor_*.png` | Shipped |
| Captain Isolde Brine | `StoryBuildSailor` / `CrewBuildCaptain` (`Story.cs`) | `BuildVillagerBody("captain")` | 1.98 m | Shell, painted face | `captain_*.png` | Shipped |
| Bosun Tamsin | `CrewBuildTamsin` (`Story.cs`) | `BuildVillagerBody("tamsin")` | 1.85 m | Shell, painted face | `drummer_*.png` | Shipped |
| Wick (lookout) | `CrewBuildWick` (`Story.cs`) | `BuildVillagerBody("wick")` | 1.95 m | Shell, painted face | `lookout_*.png` | Shipped |
| Oyo (fish-folk) | `CrewBuildOyo` (`Story.cs`) | `BuildVillagerBody("oyo")` | 1.45 m | Shell (hand profile), painted face | `accordionist_*.png` | Shipped; head deferred |
| Sea Elder | `CastBuildSeaElder` (`Cast.cs`) | `BuildCastBody("elder")` | 3.5 m | Shell, emission glow 1 | `sea_elder_*.png` | Shipped |
| Song Spirit | `CastBuildSongSpirit` (`Cast.cs`) | `BuildCastBody("spirit")` | 1.9 m | Shell (hand profile), glow 0.7 | `song_spirit_*.png` | Shipped |
| Maestro | `CastBuildMaestro` (`Cast.cs`) | `SeMaestro` (`StylisedMaestro.cs`) | 2.15 m (boss x1.3) | See 5.7 | `maestro_front/back.png` | Shipped |
| Silent Husk / Elder | `BuildHuskV2`, `CreatureHuskVisual` (`Creatures.cs`); `EnemiesBuildHusk` (`Enemies.cs`) | `SeHuskVisual` | 1.72 / 1.9 m | See 5.7 | `silent_husk_front_back.png`, `silent_husk_elder_front.png` | Shipped |
| Mute Wisp | `BuildWispV2` (`Creatures.cs`) | `SeWisp` | see 5.7 | Head, 2 wings, tail | `mute_wisp_front_back.png` | Shipped |
| Grey Warden | `BuildWardenV2`, `CreatureWardenPlate` (`Creatures.cs`) | `SeWarden` | 4.1 m | Torso + 8 plates | `grey_warden_front_back.png` | Shipped |
| Hush Sentry | `FortressSentryBuild`, `FortressSentry` (`Fortress.cs`) | `SeSentry` | 1.72 m | Robe + lantern | `hush_sentry_front/back.png` | Shipped |
| Darach (horse) | `DarachBuildHorse` (`Darach.cs`) | `ScRepaint` | not determined | Skinned sculpt, bark + leaves | `darach_forest_clydesdale.jpg` | Shipped (sculpt + repaint) |
| Neve (axolotl) | `NvBuild` (`Neve.cs`) | `ScRepaint` | not determined | Skinned sculpt, frost skin + gills | `neve_arctic_axolotl.jpg` | Shipped |
| Rimewing (griffin) | `RwBuild` (`Rimewing.cs`) | `ScRepaint` | not determined | Fur, feathers, beak/claws | `rimewing_snow_leopard_griffin.png` | Shipped |
| Purr (pet) | `PetBuildModel` (`Pet.cs`) | `ScRepaint` | not determined | Fur | `starlight_purr_pet.png` | Shipped |
| Moralith | builder name not determined (`Moralith.cs`) | `ScRepaint` | not determined | Hide, fins, horns, seaweed | `moralith_sheet.png` | Shipped |

Shell spec numbers per character (`StylisedSpec`):

| Character | lumThr | top / sole | cx | eyeY / chinY | headBoxHalfW | headEnlarge | headZ | depthRatio | hair mode |
|---|---|---|---|---|---|---|---|---|---|
| Pip | 70 | 6 / 1502 | 515 | 185 / 318 | 190 | 1.18 | 0 | 0.72 | 0 |
| Marigold | 95 | 12 / 1506 | 482 | 150 / 275 | 185 | 1.22 | 0 | 0.85 | 1 |
| Teodor | 28 | 8 / 1510 | 505 | 105 / 200 | 140 | 1.3 | 25 | 0.8 | 2 |
| Captain | 80 | auto | 492 | 147 / 203 | 52 | 1.1 | 18 | 0.85 | 5 |
| Tamsin | 80 | auto | 485 | 139 / 200 | 58 | 1.1 | 20 | 0.95 | 5 |
| Wick | 80 | auto | 512 | 123 / 219 | 84 | 1.02 | 10 | 0.85 | 5 |
| Oyo | 80 | auto | 512 | 230 / 420 | default 160 | default 1.05 | 0 | 1.0 | 5 |
| Sea Elder | 60 | auto | 512 | defaults | default | default | 0 | 0.95 (hullSmooth 14) | 5 |
| Song Spirit | 26 | auto | 512 | defaults | default | default | 0 | 0.7 | 5 |

"auto" = top is the first foreground row, sole is the last foreground row minus 3. Painted-face eye boxes (x, y, half-w, half-h): Captain (472,121,10,5.5), (522,114,10,5.5), mouth (503,164,15,6); Tamsin (463,82,13,5), (523,81,13,5), mouth (496,129,24,9); Wick (491,117,15,13), (546,117,15,13), mouth (529,187,17,8); Oyo (523,217,40,38), (708,230,24,36), mouth (613,380,85,42); Sea Elder (486,100,13,7), (566,100,13,7), mouth (526,160,20,8); Song Spirit (490,140,10,5), (536,140,10,5), mouth (512,184,10,4.5).

## 5.12 Colours and materials

### Helix note colours (source: `Runtime/Core/Music/Helix.cs`, `Bases.Color`)

| Base | RGB | Hex |
|---|---|---|
| A (warm red) | 0.98, 0.36, 0.33 | #FA5C54 |
| T (gold) | 0.99, 0.80, 0.25 | #FCCC40 |
| C (sky blue) | 0.30, 0.62, 0.98 | #4D9EFA |
| G (leaf green) | 0.36, 0.86, 0.45 | #5CDB73 |

### `Mats` material list (source: `PrototypeSceneBuilder.cs`)

"vc" = white base, colour from vertex colours. Shader is Toon unless stated.

| Material | Base RGB | Hex | Notes |
|---|---|---|---|
| Island | vc | - | No outline; shade (0.68,0.68,0.80); band softness 0.16, threshold 0.42; rim 0; ambient 0.22; caustics 1; strokes 0.16 |
| Skin | 0.98, 0.80, 0.66 | #FACCA8 | |
| Tunic | 0.20, 0.52, 0.74 | #3385BD | |
| Hair | 0.30, 0.19, 0.13 | #4D3021 | |
| Scarf | 0.93, 0.28, 0.24 | #ED473D | |
| Eye | 0.08, 0.08, 0.12 | #14141F | White specular, size 0.08 |
| EyeWhite | 0.98, 0.97, 0.95 | #FAF7F2 | Shade (0.82,0.82,0.90) |
| Wood | 0.74, 0.52, 0.32 | #BD8552 | |
| WoodDark | 0.46, 0.31, 0.21 | #754F36 | |
| Sail | 0.97, 0.94, 0.85 | #F7F0D9 | |
| Stone | 0.70, 0.70, 0.74 | #B3B3BD | |
| Husk | 0.55, 0.42, 0.78 | #8C6BC7 | |
| Leaf | 0.33, 0.60, 0.25 | #549940 | |
| SongTreeLeaf | 0.95, 0.58, 0.75 | #F294BF | |
| Roof | vc | - | |
| Sign | 0.95, 0.90, 0.75 | #F2E6BF | |
| Foliage | vc | - | Shade (0.58,0.62,0.80); outline (0.09,0.17,0.12); wind 0.22 / 1.4 |
| FoliageThin | vc | - | No outline; wind 0.35 / 2.2 |
| GroundCover | vc | - | Shade (0.70,0.70,0.82); wind 0.16 / 2.6 |
| Rock | vc | - | Shade (0.60,0.60,0.76) |
| SailCloth | vc | - | Shade (0.74,0.74,0.86) |
| Creature | vc | - | Shade (0.62,0.60,0.82); outline (0.12,0.07,0.18); rim 0.35 |
| Petal | 0.99, 0.72, 0.85 | #FCB8D9 | Shade (0.86,0.56,0.76) |
| Spray | 0.97, 0.99, 1.00 | #F7FCFF | Shade (0.78,0.86,0.95) |
| Smoke | 0.93, 0.93, 0.95 | #EDEDF2 | Shade (0.72,0.74,0.84) |
| FXPuff | vc | - | Shade (0.78,0.78,0.88) |
| Cloth | vc | - | Shade (0.70,0.70,0.84); wind 0.3 / 3.2 |
| Butterfly0-2 | Helix A, T, C | see above | |
| Plaster | 0.96, 0.90, 0.78 | #F5E6C7 | |
| Window | 0.20, 0.30, 0.44 | #334D70 | Specular (0.9,0.95,1), size 0.12 |
| HelixGlow | 1.00, 0.95, 0.80 | #FFF2CC | Shader `GodsRhythm/HelixGlow` (additive) |
| SilenceOrb | 0.13, 0.10, 0.22 | #211A38 | Shade (0.06,0.05,0.12); rim 0.8 |
| SilenceOrbHalo | 0.32, 0.27, 0.60 | #524599 | HelixGlow; pulse 0.45, speed 9 |
| Shockwave | 0.90, 0.80, 1.00 | #E6CCFF | HelixGlow, two-sided |
| Ocean | 0.12, 0.45, 0.70 | #1F73B3 | Shader `GodsRhythm/Ocean`; shallow #4DDBCC (0.30,0.86,0.80); deep #053080 (0.02,0.19,0.50); horizon #B8E0FF (0.72,0.88,1); SSS #14B89E (0.08,0.72,0.62); specular (1.25,1.15,0.95) HDR |
| Sky | - | - | Shader `GodsRhythm/SkyGradient`; top #3378EB (0.20,0.47,0.92); horizon #CCE6FF (0.80,0.90,1); bottom #99C2EB (0.60,0.76,0.92); cloud shade #B3C4EB (0.70,0.77,0.92); sun (3.2,2.9,2.3) HDR |
| WorldText | 1.00, 0.98, 0.90 | #FFFAE6 | Shader `GodsRhythm/WorldText` |

### Shared face and shading constants (source: `StylisedVillagers.cs`, `AsaRealisticTrial.cs`, `StylisedEnemies.cs`)

| Name | RGB | Hex |
|---|---|---|
| Character outline | 0.30, 0.19, 0.14 | #4D3024 |
| Skin shade | 0.90, 0.78, 0.78 | #E6C7C7 |
| Villager cloth shade | 0.78, 0.78, 0.88 | #C7C7E0 |
| Villager hair shade | 0.80, 0.70, 0.70 | #CCB3B3 |
| Eye white | 0.97, 0.96, 0.94 | #F7F5F0 |
| Lash | 0.30, 0.18, 0.14 | #4D2E24 |
| Lip target (lerp from skin, 0.7) | 0.72, 0.38, 0.36 | #B8615C |
| Mouth inside | 0.30, 0.13, 0.13 | #4D2121 |
| Teeth | 0.97, 0.96, 0.92 | #F7F5EB |
| Enemy shade | 0.80, 0.79, 0.90 | #CCC9E6 |
| Enemy under-plate | 0.55, 0.52, 0.52 | #8C8585 |
| Enemy lead / pewter | 0.62, 0.62, 0.66 | #9E9EA8 |
| Husk glow | 1.00, 0.86, 0.68 | #FFDBAD |
| Wisp glow | 1.00, 0.82, 0.50 | #FFD180 |
| Warden glow | 1.00, 0.90, 0.80 | #FFE6CC |
| Sentry glow | 1.00, 0.80, 0.55 | #FFCC8C |
| Maestro glow | 0.85, 0.70, 1.00 | #D9B3FF |
| Maestro helix light | 0.72, 0.45, 1.00 | #B873FF |
| Maestro baton | 0.07, 0.06, 0.08 | #120F14 |

### Per-character skin, hair, eye colours (source: `StylisedCharacter.cs`; Asa from `AsaRealisticTrial.cs`)

Painted-face characters (Captain, Tamsin, Wick, Oyo, Sea Elder, Song Spirit) take visible colour from the sheet; only the lid colour is used directly.

| Character | Skin | Hair mid | Hair light | Hair shadow | Iris | Brow | Lid / other |
|---|---|---|---|---|---|---|---|
| Asa | target (0.97,0.80,0.70) #F7CCB3, blended 0.6 with sheet x1.15 | (0.50,0.27,0.15) #804526 | (0.70,0.45,0.26) #B37342 | (0.29,0.15,0.09) #4A2617 | target (0.24,0.56,0.90) #3D8FE6, blend 0.65 | (0.30,0.18,0.12) #4D2E1F | lip (0.76,0.46,0.43) #C2756E |
| Pip | (0.97,0.78,0.66) #F7C7A8 | (0.72,0.31,0.11) #B84F1C | (0.92,0.52,0.22) #EB8538 | (0.44,0.17,0.07) #702B12 | (0.40,0.58,0.22) #669438 | (0.55,0.27,0.12) #8C451F | default lid (0.8,0.6,0.5) #CC9980 |
| Marigold | (0.96,0.76,0.64) #F5C2A3 | (0.58,0.25,0.12) #94401F | (0.80,0.44,0.22) #CC7038 | (0.33,0.13,0.08) #542114 | (0.50,0.32,0.12) #80521F | (0.45,0.22,0.12) #73381F | default lid |
| Teodor | (0.84,0.60,0.46) #D69975 | (0.80,0.79,0.76) #CCC9C2 | (0.96,0.96,0.94) #F5F5F0 | (0.56,0.55,0.56) #8F8C8F | (0.40,0.54,0.66) #668AA8 | (0.78,0.77,0.74) #C7C4BD | hood (0.30,0.38,0.52) #4D6185 |
| Captain | (0.88,0.66,0.52) #E0A885 | (0.74,0.73,0.71) #BDBAB5 | (0.93,0.93,0.91) #EDEDE8 | (0.50,0.49,0.50) #807D80 | (0.38,0.55,0.70) #618CB3 | (0.70,0.69,0.67) #B3B0AB | lid (0.72,0.45,0.30) #B8734D |
| Tamsin | (0.66,0.43,0.30) #A86E4D | (0.14,0.11,0.10) #241C1A | (0.30,0.26,0.24) #4D423D | (0.05,0.04,0.04) #0D0A0A | (0.26,0.16,0.08) #422914 | (0.12,0.09,0.08) #1F1714 | lid (0.52,0.30,0.19) #854D30 |
| Wick | (0.97,0.80,0.68) #F7CCAD | (0.86,0.66,0.30) #DBA84D | (0.97,0.84,0.50) #F7D680 | (0.60,0.42,0.16) #996B29 | (0.36,0.56,0.82) #5C8FD1 | (0.72,0.52,0.24) #B8853D | lid (0.90,0.62,0.45) #E69E73 |
| Oyo | (0.60,0.70,0.85) #99B3D9 | - | - | - | - | - | lid (0.50,0.64,0.82) #80A3D1 |
| Sea Elder | - | - | - | - | - | - | lid (0.20,0.36,0.70) #335CB3 |
| Song Spirit | - | - | - | - | - | - | lid (0.86,0.62,0.46) #DB9E75 |

Asa extra: cloth shade (0.74,0.77,0.90) #BDC4E6; leather shade (0.78,0.72,0.76) #C7B8C2; hair shade (0.80,0.68,0.68) #CCADAD; face glow emission 0.35.

Sculpted fallback Asa (`CharBuildAsa`): AsaTunic (0.34,0.54,0.73) #578ABA; AsaHood (0.18,0.35,0.60) #2E5999; AsaLeather (0.45,0.29,0.18) #734A2E; AsaLeatherCuff (0.60,0.42,0.26) #996B42; AsaStrap (0.36,0.22,0.13) #5C3821; AsaBoot (0.42,0.28,0.18) #6B472E; AsaSole (0.25,0.17,0.13) #402B21; AsaTrousers (0.93,0.87,0.74) #EDDEBD; AsaBronze (0.82,0.60,0.32) #D19952; AsaBronzeDark (0.60,0.42,0.22) #996B38; AsaHair (0.56,0.29,0.15) #8F4A26 with shade (0.36,0.17,0.12) #5C2B1F; plaid navy (0.11,0.20,0.44), green (0.12,0.36,0.30), gold (0.88,0.72,0.30), red (0.66,0.22,0.18); helix emblem gradient (0.45,1,0.62) > (0.40,0.82,1) > (0.78,0.55,1).

## 5.13 Procedural props (source: `ProceduralMeshes.cs`)

Static class with a `Builder` (vertices, normals, vertex colours, triangles; `Add`, `Tri`, `FlatTri`, `Append(matrix, tint)`, `ToMesh`). Colour is per-vertex; vertex alpha is the wind-sway weight.

| Function | Parameters | Result |
|---|---|---|
| `Blob` | seed, top, bottom, lumpiness = 0.22, subdiv = 2 | Lumpy icosphere (canopies, bushes, clouds) |
| `Trunk` | height, r0, r1, bend, seed, c0, c1, sides = 7, rings = 5 | Bent tapered trunk; root flare x1.35; alpha = t² x 0.35 |
| `ConeTier` | radius, height, seed, top, rim, sides = 9 | One conifer tier |
| `Frond` | length, width, droop, c0, c1, segs = 6 | Palm frond |
| `Rock` | seed, light, dark, roughness = 0.3 | Flat-shaded icosphere (subdiv 1), y scaled 0.75 top / 0.45 bottom |
| `GrassTuft` | rng, baseCol, tipCol, blades, height | Blade cluster |
| `Flower` | petal, centre, stem, size | 5 petals; stem height 2.2 x size |
| `Hull` | length, beam, paint, stripe, keel, woodIn, rim | Boat hull, 16 sections x 12, bow +Z |
| `Sail` | tack, clew, peak, throat, billow, cloth, lines, staves = 5 | 10x12 double-sided billowed sail |
| `Spike` | radius, height, baseCol, tipCol, sides = 5 | Cone spike / crystal |
| `GableRoof` | width, depth, rise, thick, top, edge | Pitched roof |
| `GableWall` | width, rise, depth, c | Triangular gable end |
| `Box` | size, top, bottom | Box with vertical gradient |

Private helpers: `Icosphere(subdiv)`, `Noise3`.

### Asa staff (source: `AsaTrialStaff.cs`, class `AsaStaff`; wired by `AsaRealisticTrial.BuildPlayerStaff`)

Built from the staff drawn in `asa_front.png`. Constants (sheet px): depth plane ZS 126, bottom 1506, shaft top 262, tip 30, grip 452, crystal centre (213,140,126), axis `x(y) = 213 + (y - 140) * 0.0155`.

| Submesh | Geometry | Material |
|---|---|---|
| 0 Bark | Core tube 90 points, radius 13.5 px, 12 sides; 3 vines of 200 points (pitch 240 + 22k px, wind radius 12.5 +- 2.2, tube radius 10 / 9 / 7.5, 10 sides); 4 prongs of 48 points (bulge up to 46 px, radius 11 to 5) | Bark texture 64x512 sampled from sheet rows 1200-1495, mirror-wrapped |
| 1 Glowing strand | 220 points, radius 2.4, wind radius 21.5, pitch 300, 6 sides, starts at row 1380 | Colour (0.55,0.88,0.95) #8CE0F2, emission (0.10,0.35,0.40) |
| 2 Crystal | 8 sides, 4 tiers, radius 25, half-height 46; tier y -1, -0.55, -0.05, 0.42, 0.86; tier r 0.02, 0.66, 1, 0.74, 0.02 | Gradient 4x64 (0.30,0.80,0.95) #4DCCF2 to (0.96,1,1) #F5FFFF; emission (0.55,0.9,1.0); shade (0.8,0.88,0.96) |
| 3 Leaves | 6 leaves (x, y, size): (148,224,26), (132,208,22), (262,66,28), (288,88,30), (248,82,18), (300,114,16); 12-point egg outline, double-faced | (0.58,0.80,0.34) #94CC57 |

- Mounting: `StaffModel` under `SwordPivot`, rotated 90 degrees about X, scaled so the crystal sits at z = 0.92 along the pivot; rest slide 0.32; back sling centre (0, torsoY + 0.06, -0.185), axis (0.44,0.88,-0.10). A `StaffTip` sphere of radius 0.075 sits at z 0.92. Statue crystal light (0.45,0.95,1), intensity 0.5, range 0.9.
- Fallback `CharAsaStaff` (`PrototypeSceneBuilder.Characters.cs`): sculpted from `props/asa_staff.png`; brass pommel, leather grip, twisted driftwood shaft (z 0.205-0.716, base radius 0.0182 m, 5-lobe ridges, 7 knots, carved panel facing +X), two-pronged fork, crystal at z 0.92 (emission (0.25,0.75,1.5)), "StaffCharms" child with feather and ribbons (wind 0.045 / 3.2). Wood light (0.76,0.58,0.38) #C29461, dark (0.45,0.30,0.18) #734D2E; brass (0.82,0.62,0.31) #D19E4F.
- `CharBuildStaff`: older lathed staff (length 0.89, radius about 0.023, spiral groove, leather grip 0.055-0.203); not used.

## 5.14 Unfinished, placeholder, trial and deferred items

- Oyo has no true 3D head: the whole figure is one shell with painted eyes and mouth; a proper head is deferred.
- Captain, Tamsin, Wick, Sea Elder and Song Spirit also use painted-face mode: blink patches and one open-mouth patch only; no brows, no iris movement, no expression set.
- Villagers have two mouth shapes (closed, open); only Asa has the seven-shape set.
- Everything stylised lives in a "Trials" asset folder and under a "Trials" menu; class and file names still carry "Trial".
- The Asa statue (1.45 m, bent right arm, plinth helper `BuildPlinth`) is a likeness test object, not gameplay; `BuildPlinth` use was not found.
- `NormalFromAlbedo` and `MaskFromAlbedo` exist in `AsaTrialImaging.cs` but were not seen called; no normal maps are generated.
- Husk Elder has no back picture; the plain husk's back is reused.
- Enemy and Maestro kits are cached per editor session only.
- Creatures (Darach, Neve, Rimewing, Purr, Moralith) are still the earlier sculpted, vertex-coloured models with a colour repaint; they are not rebuilt from sheets.
- Legacy code kept as fallback or unused: `BuildPlayer` (primitive player), `CharBuildAsa`, `CharBuildStaff`, the sculpted villager / crew / cast / enemy builders.
- `docs/concept-art/characters/README.md` still describes the models as sculpted procedurally to match the sheets; it predates the sheet-projection builders.
- Sheets present but not referenced by the builders read: `*_turnaround_parts.png`, `mute_wisp_flying_a/b.png`.
- No TODO or FIXME markers were found in the files read.

---

# 6. Audio manifest

All audio lives under `unity-package/Runtime/Game/Audio/Resources/` and is loaded by name at run time (Unity `Resources`). Counts: GRAudio 90 mp3, GRMusic 2 mp3, GRVoice 171 mp3. The files were not opened; triggers are taken from code (`Runtime/Game/Audio/GameAudio.cs`, `MusicDirector.cs`, `VoiceLines.cs`) and from `docs/voice/lines.json`.

## 6.1 GRAudio (sound effects and ambience, 90 files)

Naming: `<key>_<n>.mp3` are alternative takes of one sound ("bank"); a bank with one take may have no number. A random take is chosen, never the same twice running. Each bank is trimmed and loudness-normalised at load; `amb_rain` and `amb_waterfall` are made seamless with a 1.5 s crossfade. If a bank is missing, a synthesised fallback plays. Gain values below are the per-sound multipliers in `GameAudio.Play` (before master and SFX volume); "3D" is the spatial blend (0 = 2D, 1 = fully positional).

| Files | Bank key | Enum `GameAudio.Sfx` / use | Gain | 3D | Triggered by |
|---|---|---|---|---|---|
| amb_ocean.mp3 | amb_ocean | ambient loop | - | 0 | Always-on sea bed; level follows distance to the shore and the zone's song level |
| amb_boat.mp3 | amb_boat | ambient loop | - | 0 | Water against the hull while on the boat, with speed |
| amb_wind_1.mp3, amb_wind_2.mp3 | amb_wind | ambient loop | - | 0 | Wind bed, follows wind strength. `amb_wind_2` is also loaded directly for the Humming Stone at the Singers' Ruins (pitch 0.42) |
| amb_gulls_1.mp3, amb_gulls_2.mp3 | amb_gulls | random one-shots | - | - | Occasional gull calls (random one-shots) |
| amb_rain_1.mp3 | amb_rain | ambient loop | - | 0 | Level follows `Weather.RainAmount` |
| amb_silence.mp3 | amb_silence | ambient loop | - | 0 | Rises with the zone's silence; also the Silent Organ drone at pitch 0.32 |
| amb_waterfall_1.mp3 | amb_waterfall | positional loop | - | 1 | `Waterfall.cs` and stream sound sources |
| sfx_step_grass_1..4.mp3 | sfx_step_grass | Footstep | 0.35 | 0.25 | Asa's footsteps on ground (pitch 0.92 to 1.08) |
| sfx_step_wood_1..2.mp3 | sfx_step_wood | FootstepWood | 0.45 | 0.25 | Footsteps on docks, decks, bridges |
| sfx_jump.mp3 | sfx_jump | Jump | 0.6 | 0.2 | Jump (also plays a `vo_jump` grunt at 35% chance) |
| sfx_land_1..2.mp3 | sfx_land | Land | 0.75 | 0.2 | Landing |
| sfx_roll.mp3 | sfx_roll | Roll | 0.7 | 0.2 | Roll / dodge (with `vo_roll` at 50%) |
| sfx_climb.mp3 | sfx_climb | Climb | 0.7 | 0.2 | Ledge and tree climbing (with `vo_climb` at 70%) |
| sfx_ladder_1..2.mp3 | sfx_ladder | LadderCreak | 0.4 | 0.25 | Ladder rungs; the training log creaking on its ropes |
| sfx_bonk.mp3 | sfx_bonk | Bonk | 0.8 | 0.2 | Rolling into a wall or tree; wrong puzzle pillar; training log knocks Asa over; log parried |
| sfx_swing_1..3.mp3 | sfx_swing | Swing | 0.75 | 0.2 | Staff swing; reused for creature wing and tail sounds |
| sfx_hit_1..3.mp3 | sfx_hit | Hit (0.9), Hurt (0.45, pitch 0.8) | - | 0.4 / 0.2 | Staff connects; Asa takes damage (with `vo_hurt`) |
| sfx_parry.mp3 | sfx_parry | Parry | 0.85 | 0.3 | Successful parry; training log parry; totem bells (quiet, pitch 1.7 to 2.1) |
| sfx_shield_1..2.mp3 | sfx_shield | ShieldBlock | 0.85 | 0.5 | Blocked blow; staff hitting the Silence Cage |
| sfx_spin_1.mp3 | sfx_spin | SpinAttack | 0.8 | 0.2 | Charged spin release |
| sfx_charge_1.mp3 | sfx_charge | ChargeUp | 0.6 | 0.2 | Holding the charge |
| sfx_splash.mp3 | sfx_splash | Splash | 0.8 | 0.6 | Entering water, boat splashes, ship mooring, silence rings in cutscenes (quiet), creature water sounds |
| sfx_sail.mp3 | sfx_sail | SailUp | 0.8 | 0.4 | Raising the boat's sail; start of a Cloak Glide (pitch 1.45) |
| sfx_fish_1..2.mp3 | sfx_fish | FishSplash | 0.6 | 0.7 | Jumping fish |
| sfx_dolphin_1.mp3 | sfx_dolphin | DolphinSplash | 0.75 | 0.7 | Dolphins leaping |
| sfx_grass_cut_1..2.mp3 | sfx_grass_cut | GrassCut | 0.6 | 0.4 | Cutting tall grass; picking up Teodor's net |
| sfx_bush_1..2.mp3 | sfx_bush | BushRustle | 0.55 | 0.5 | Bushes; straw dummy hit |
| sfx_pot_1..2.mp3 | sfx_pot | PotBreak | 0.8 | 0.6 | Breaking a pot |
| sfx_crate_1..2.mp3 | sfx_crate | CrateBreak | 0.85 | 0.6 | Breaking a crate or barrel |
| sfx_chest_1.mp3 | sfx_chest | ChestOpen | 0.8 | 0.4 | Opening a treasure chest |
| sfx_pickup_heart_1.mp3 | sfx_pickup_heart | PickupHeart | 0.7 | 0 | Heart pickup |
| sfx_pickup_shard_1.mp3 | sfx_pickup_shard | PickupShard | 0.75 | 0 | Song shard pickup; sea-salt pot taken; net picked up |
| sfx_note_1..2.mp3 | sfx_note | `GameAudio.PlayNote(base, volume)` | - | 0 | Helix notes, re-pitched per base A, T, C, G; intro melody; the crew's shanty |
| sfx_learned_1..2.mp3 | sfx_learned | SongLearned | 0.85 | 0 | Song learned; new move learned; staff ceremony; ending card |
| sfx_restore_1..2.mp3 | sfx_restore | Restore | 0.8 | 0.5 (0 when played at the origin) | Stone, pillar puzzle, cage and zone restores; errand done; Teodor's praise; Song Spirit appearing; ending burst |
| sfx_blip_1..2.mp3 | sfx_blip | DialogueBlip | 0.5 | 0 | Per-character text blips in the dialogue box when a line has no recording (pitch = the speaker's voice pitch) |
| ui_move_1..2.mp3 | ui_move | UiMove | 0.45 | 0 | Menu cursor move |
| ui_select_1.mp3 | ui_select | UiSelect | 0.6 | 0 | Menu confirm |
| sfx_thunder_near_1.mp3 | sfx_thunder_near | Thunder | - | 0.25 | Lightning strike nearby (audible range 250 m) |
| sfx_thunder_far_1..7.mp3 | sfx_thunder_far | ThunderFar | - | 0.25 | Distant thunder (range 1200 m) |
| sfx_wisp_orb_1.mp3 | sfx_wisp_orb | WispOrb | 0.7 | 0.75 | Mute Wisp firing an orb; wisps gathering in the abduction; the Maestro vanishing |
| husk_alert.mp3 | husk_alert | HuskAlert | 0.8 | 0.85 | Silent Husk notices Asa; abduction cutscene (pitch 1.3 and 1.7) |
| husk_windup.mp3 | husk_windup | HuskWindup | 0.75 | 0.85 | Husk attack wind-up; the Maestro's farewell (pitch 0.5) |
| husk_hurt.mp3 | husk_hurt | HuskHurt | 0.75 | 0.85 | Husk, wisp or boss struck |
| husk_freed.mp3 | husk_freed | HuskFreed | 0.9 | 0.7 | Enemy freed; Silence Cage bursting (pitch 1.3) |
| warden_roar_1..2.mp3 | warden_roar | WardenRoar | 1.0 | 0.6 | Grey Warden rising and phase changes; reused as a placeholder for large creature voices (Moralith, Rimewing) |
| vo_jump_1..2.mp3 | vo_jump | Asa effort voice | - | 0 | 35% of jumps |
| vo_roll_1..2.mp3 | vo_roll | Asa effort voice | - | 0 | 50% of rolls |
| vo_climb_1..2.mp3 | vo_climb | Asa effort voice | - | 0 | 70% of climbs |
| vo_attack_1..4.mp3 | vo_attack | Asa effort voice | - | 0 | Staff swings (45% to 70% chance by swing type; `SwordController.cs`) |
| vo_finisher_1..2.mp3 | vo_finisher | Asa effort voice | - | 0 | Combo finisher and spin (always; played at full voice volume, others at 85%) |
| vo_hurt_1..2.mp3 | vo_hurt | Asa effort voice | - | 0 | Taking damage |

`Sfx.Beat` (the metronome tick, and the tick when the ending card is dismissed) has no file: it is synthesised. Starlight Purr's purr, mew and chirp are synthesised as well. The "Triggered by" column lists the main callers found by search; it is not an exhaustive call list, and the level curves of the ambient loops were not extracted.

## 6.2 GRMusic (2 files)

Source: `MusicDirector.cs` and `Resources/GRMusic/README.md`. Track keys the code looks for: `title`, `explore`, `explore_night`, `combat`, `boss`, `sailing` (plus an optional `victory` sting). Optional name tags: `_<bpm>bpm` sets the world tempo while that track plays; `_base`, `_rhythm`, `_melody` stems. Default world tempo 96 BPM.

| File | State | Notes |
|---|---|---|
| title.mp3 | Title screen flyover | Falls back to `explore` if missing |
| explore.mp3 | Exploring on foot by day; also used for night and sailing because `explore_night` and `sailing` are absent | No tempo tag in the name, so the world stays at 96 BPM |
| (absent) combat, boss | Enemy engaged within 15 m (held 4 s after); Grey Warden awake / boss fights | Built-in procedural placeholder: a four-bar loop C, Am, F, G, gain 0.32, "combat mix" with more drive |
| (absent) victory | `MusicDirector.Victory()`: Warden freed, Pip's reunion, Song Jar opened, Maestro defeated, ending | Built-in synthesised bell flourish |

## 6.3 GRVoice (171 files)

Source: `VoiceLines.cs`, `docs/voice/lines.json` (171 entries; every entry has a file and every file has an entry).

- File name = `slug(speaker) + "_" + fnv1a32(normalised line text)` as 8 hex digits, `.mp3`. A line is looked up at run time from the speaker's display name and the exact text, so changing a single character of the text loses its recording.
- Trigger: whenever the dialogue box shows that line for that speaker (`DialogueBox.Open` / `OpenTimed`), or `VoiceLines.Speak(speaker, text)` / `VoiceLines.Narrate(text)` is called directly. While a recording plays the text blips are muted and the speaker's mouth follows the clip loudness.
- Not recorded: lines containing key tokens, lines with run-time numbers or directions, and "...".
- The intro lines show the name tag "The Singing Stone" but are stored under `Narrator`. The two Starlight Purr adoption lines are narration stored under the speaker key "Starlight Purr".
- "Context" below is the note from `lines.json` saying where the line is used; see sections 2 and 3 for the exact trigger.

| File (GRVoice/) | Speaker | Context | Line |
|---|---|---|---|
| narrator_7adaed3b.mp3 | Narrator | intro 1/6 | Listen... Long ago, every heart on this island held a song. |
| narrator_947beb20.mp3 | Narrator | intro 2/6 | The wind, the waves and the people kept one rhythm, and the island shone with colour. |
| narrator_2a5b01b9.mp3 | Narrator | intro 3/6 | Then a silence came in from the sea. |
| narrator_fa55b252.mp3 | Narrator | intro 4/6 | It swallowed every song. The colour drained away, and the people stood still and grey. |
| narrator_0a7da3a2.mp3 | Narrator | intro 5/6 | But one song is left. Wake up, Asa. The Helix still hums in your hands. |
| narrator_6558d395.mp3 | Narrator | intro 6/6 | Come and find me, the Singing Stone. Answer my song, and bring the music home. |
| narrator_c27ab44c.mp3 | Narrator | ending 1/3 | And so the silence broke... not with a battle cry, but with a song. |
| narrator_674fec34.mp3 | Narrator | ending 2/3 | The wind remembered its rhythm. The waves remembered their voices. And every heart on the island began to sing again. |
| narrator_5deeb181.mp3 | Narrator | ending 3/3 | But the sea is wide. And somewhere beyond the horizon, other songs are still waiting to be found. |
| narrator_6bb186e8.mp3 | Narrator | sail-off fallback | The Merry Refrain sets sail for the Hush Fortress... |
| narrator_89edc889.mp3 | Narrator | to be continued | To be continued: the Hush Fortress. |
| narrator_4a18f884.mp3 | Narrator | Silent Organ approach | The Silent Organ... the Maestro's lair. Its pipes breathe out the stolen songs as grey silence. |
| marigold_7714a18e.mp3 | Marigold | morning, first talk | Asa! There you are, sleepyhead. Did you hear it last night? Not a whisper. Even the gulls held their tongues. |
| marigold_7797e920.mp3 | Marigold | morning, first talk | And now my dough won't rise. It needs a pinch of sea-salt and a song, and I'm out of both. |
| marigold_45461266.mp3 | Marigold | morning, first talk | Be a dear and fetch me three pots of sea-salt from the crates by the east dock? Three, mind. I'll have something warm for you. |
| marigold_a17b6a2e.mp3 | Marigold | salt delivered | Oh, you angel! Three pots, and not a grain spilled. |
| marigold_70b7f545.mp3 | Marigold | salt delivered | Here - a warm roll for the road. Heroes run on bread, you know. |
| marigold_2f16c803.mp3 | Marigold | after errand | Off you go, dear. And see if old Teodor's found that net of his - he's been grumbling all morning. |
| marigold_172d09c8.mp3 | Marigold | training stage | Teodor's out at his training ground. Mind he doesn't make you do push-ups. |
| marigold_642ec5e0.mp3 | Marigold | lookout stage | Pip's been up that tower since sunrise. Tell him to come down for a roll, would you? |
| marigold_f9024909.mp3 | Marigold | rescue stage | Please, Asa... bring our Pip home. I'll keep the oven warm. |
| marigold_3635cfe1.mp3 | Marigold | sailors stage | Sailors! Singing ones! I've not heard a shanty since I was a girl. |
| marigold_89c3c258.mp3 | Marigold | sailors stage | Bring them up for bread before you go, dear. Singers are always hungry. |
| marigold_629bd27e.mp3 | Marigold | abduction cutscene | Pip! Oh, mercy, mercy - they've carried him off north! |
| old_teodor_f1155278.mp3 | Old Teodor | morning, first talk | Morning, Asa. You've a look on you like you slept on a pinecone. |
| old_teodor_842ef2b3.mp3 | Old Teodor | net returned | My net! Not a knot out of place. You've sharp eyes, Asa. |
| old_teodor_94ba3756.mp3 | Old Teodor | net returned | Tell you what. When you've helped the others, come and find me. Time you learned to swing that staff properly. |
| old_teodor_04a72ba2.mp3 | Old Teodor | after errand | See to the others first, then come and find me. We've training to do. |
| old_teodor_46f3e393.mp3 | Old Teodor | training, before intro | There you are! Come into the ring, Asa. |
| old_teodor_0af00049.mp3 | Old Teodor | training intro | There you are. Welcome to my old training ground. Built it with my own two hands, back when they were younger hands. |
| old_teodor_332391d4.mp3 | Old Teodor | training intro | That staff you've carried since you were knee-high? It was mine, once. Carved from driftwood the year the Singing Stone first hummed. |
| old_teodor_e26ecdea.mp3 | Old Teodor | training intro | A staff's not for hurting, Asa. It's for keeping time. Let's see if you can keep it. |
| old_teodor_197b3d93.mp3 | Old Teodor | training step 1 | Swing on the beat and the staff bites deeper. Listen for the drum in your chest. |
| old_teodor_ab59f0a3.mp3 | Old Teodor | training step 2 | Stand in its path, by the frame. Don't flinch. A parry's just a swing with good timing. |
| old_teodor_8a336431.mp3 | Old Teodor | training step 3 | Let it go on the beat and it'll sing. Give that totem a proper whirl. |
| old_teodor_cf3a366d.mp3 | Old Teodor | training praise (HUD) | Ha! That's the rhythm. |
| old_teodor_956b3703.mp3 | Old Teodor | training praise (HUD) | Now THAT'S a parry. |
| old_teodor_f2ddc694.mp3 | Old Teodor | staff ceremony | Ha! Now that's how my old staff used to sound. |
| old_teodor_d12ebf12.mp3 | Old Teodor | staff ceremony | It's yours, Asa. Properly yours, from today. Teodor's staff, keeper of the island's time. |
| old_teodor_464d9cd5.mp3 | Old Teodor | staff ceremony | Now go and tell Pip, before he bursts. He's been up that tower all morning, watching the sea. |
| old_teodor_277fa5ae.mp3 | Old Teodor | lookout stage | Go on, Pip's waiting for you up the tower. That boy's got more bounce than a herring in a bucket. |
| old_teodor_99caa9ff.mp3 | Old Teodor | rescue stage | Bring him home, Asa. The north woods, past the meadow. |
| old_teodor_6aedb2d9.mp3 | Old Teodor | sailors stage | Sailors at my dock, singing like the old days. A singing ship's a lucky ship, Asa. |
| old_teodor_36c0531e.mp3 | Old Teodor | sailors stage | If they're heading where I think they're heading... you take that staff with you. |
| old_teodor_f2619f18.mp3 | Old Teodor | abduction cutscene | The north woods... where the grey thing kneels. |
| old_teodor_90cdcedb.mp3 | Old Teodor | abduction cutscene | My old legs won't get me there in time. Asa - you've the staff. Bring my grandson home. |
| pip_e596483e.mp3 | Pip | morning, first talk | Asa! Asa! You're awake! I've been awake for HOURS. |
| pip_454dff7e.mp3 | Pip | morning, first talk | Come up the lookout tower with me! You can see the whole sea from the top, and I found a gull feather up there. It's mine now. |
| pip_b5ffaf3a.mp3 | Pip | morning, first talk | Race you! Climb the ladder - I'll be at the top! |
| pip_0a6b79d0.mp3 | Pip | tower errand | Come on, slowpoke! Climb the ladder! |
| pip_0674c623.mp3 | Pip | after tower | I'm keeping watch. Nothing gets past Lookout Pip! |
| pip_92d50c8e.mp3 | Pip | tower top | You made it! Took you long enough. Look - you can see the WHOLE island from up here! |
| pip_3fc9e6e2.mp3 | Pip | tower top | That's Grandpa's training ground, where he smacks straw men with a stick. And way up north, the dark woods. Mum says never go there. |
| pip_78cbdd89.mp3 | Pip | tower top | The sea looks funny today, though. All flat and quiet. Like it's holding its breath. |
| pip_c20d2271.mp3 | Pip | tower top | Here. This gull feather's for you. ...No, wait, I'm keeping it. You can look at it. |
| pip_5c509810.mp3 | Pip | training stage | Grandpa's waiting at the training ground! Whack a dummy for me! |
| pip_e282b8c6.mp3 | Pip | lookout stage | Asa! Come up here, quick! Something's wrong with the sea! |
| pip_4cc1fa4f.mp3 | Pip | abduction cutscene | Asa! Up here, quick! Look at the sea - it's gone all flat and grey... |
| pip_faa69783.mp3 | Pip | abduction cutscene | And it's getting quieter. Can you hear it? It's like everything's holding its breath. |
| pip_22c8e870.mp3 | Pip | abduction cutscene | ASAAA! HELP! Let go of me! LET GO! |
| pip_287e51d6.mp3 | Pip | caged, muffled (caption) | Asa...? Is that you? |
| pip_3b73ffe2.mp3 | Pip | reunion | Asa! You came! I knew you'd come. I mean, I hoped. I mostly knew. |
| pip_b92f22a3.mp3 | Pip | reunion | It was so quiet in there. Like being inside a held breath, forever. |
| pip_ff1df073.mp3 | Pip | reunion | The wisps kept whispering about a fortress... a Hush Fortress, out past the sea stacks. They said they were taking the songs there. |
| pip_3257651c.mp3 | Pip | reunion | And they took mine, Asa. I tried to hum just now and... nothing. Not one note. |
| pip_7ef8363e.mp3 | Pip | reunion | ...Wait. Do you hear that? Singing! Real singing! It's coming from the east dock! |
| pip_528357a0.mp3 | Pip | sailors stage | I can't hum anymore, Asa. I try, and nothing comes out. Like my song fell out of my pocket. |
| pip_c83647b4.mp3 | Pip | sailors stage | The sailors know where songs go. Go and talk to them! I'll keep watch. From the ground. Mostly. |
| captain_isolde_brine_dcc0c116.mp3 | Captain Isolde Brine | before meeting | Ahoy! Give us a moment, friend - it's rude to stop a shanty halfway. |
| captain_isolde_brine_c35482f4.mp3 | Captain Isolde Brine | meet the crew | Ahoy, the island! Well now. A youngster with a staff, and an island that's lost its voice. We heard your Warden sing clear across the water. |
| captain_isolde_brine_767a237a.mp3 | Captain Isolde Brine | meet the crew | Captain Isolde Brine, of the good ship Merry Refrain. We're the Tidecallers. We sail where the songs have gone quiet, and we sing them back, one shanty at a time. |
| captain_isolde_brine_0bda025e.mp3 | Captain Isolde Brine | meet the crew | This silence of yours isn't weather, friend. It rolls out of the Hush Fortress - a grey keep far out at sea, where no gull dares fly. |
| captain_isolde_brine_ccb83ccc.mp3 | Captain Isolde Brine | meet the crew | Those wisps were carrying songs there. Your Pip's song was torn clean out of him and taken to that keep. He'll not hum a note till it's brought home. |
| captain_isolde_brine_8ac6e68c.mp3 | Captain Isolde Brine | meet the crew | The Refrain sails on the evening tide. Come with us, Asa, and bring that staff. Talk to me when you're ready to cast off. |
| captain_isolde_brine_7686ba99.mp3 | Captain Isolde Brine | set sail | The Merry Refrain is ready when you are. Say the word and we cast off for the Hush Fortress. |
| captain_isolde_brine_8279b6bd.mp3 | Captain Isolde Brine | set sail | All aboard, then! Hold fast to that staff, Asa - and sing if you're scared. Works for us. |
| captain_isolde_brine_843ea410.mp3 | Captain Isolde Brine | after departure | Steady as she goes, Asa. |
| bosun_tamsin_8e637de8.mp3 | Bosun Tamsin | talk | Heave and ho, and a song to go! ...Sorry. Habit. We sing everything aboard the Refrain. Breakfast. Bedtime. Arguments. |
| bosun_tamsin_66ed2e2d.mp3 | Bosun Tamsin | talk | I'm Tamsin, bosun. I keep the beat for the crew on this old drum. Lose the beat at sea and you lose your way - that's what the Captain says. |
| wick_438590dc.mp3 | Wick | talk | Wick. Lookout. I've had my glass on that fortress three nights running. |
| wick_56bce9a3.mp3 | Wick | talk | Grey walls, no windows, and not a single sound coming out. Even the waves go quiet round it. Gives me the shivers. |
| oyo_e0fc2db9.mp3 | Oyo | talk | Ooh, is that a Helix? The twisty singing one? Can you play it? Play something! |
| oyo_aa76ada8.mp3 | Oyo | talk | When this is all over you're joining our band. I've decided. I'm Oyo, by the way. Squeezebox. Best on the seven seas. Only one on the seven seas, but still. |
| the_sea_elder_e85f1ff1.mp3 | The Sea Elder | talk | Hrrmm... a small one, carrying a Helix. Sit, sit. The tide is in no hurry, and neither am I. |
| the_sea_elder_7c64e602.mp3 | The Sea Elder | talk | Every wave is a note, child. The sea has sung since before the first island rose, and it has never sung the same song twice. |
| the_sea_elder_acca90c6.mp3 | The Sea Elder | talk | The hush has stolen the songs of the land, but listen beneath it. Down in the deep currents the old music still hums, where the silence cannot reach. |
| the_sea_elder_ef0fb9a8.mp3 | The Sea Elder | talk | When your own song falters, sing with the tide. The sea always answers one who truly listens. |
| the_song_spirit_c93b76d0.mp3 | The Song Spirit | appears at the stone | You heard me... After so long in the silence, someone answered. |
| the_song_spirit_6adebbd4.mp3 | The Song Spirit | appears at the stone | I am the voice that sleeps in this stone. Every song on this island once passed through me, and the hush has stolen all but a whisper. |
| the_song_spirit_da29d250.mp3 | The Song Spirit | appears at the stone | Carry the Helix to the singing places, Asa. Wake each one, and the island will remember its music. I will be listening. |
| the_maestro_86e82730.mp3 | The Maestro | farewell at the jar | Enjoy your little song, Helix-bearer. Every song must end... and when it does, I will conduct the silence that follows. We shall meet again. |
| the_maestro_88229439.mp3 | The Maestro | boss intro | So the little Helix-bearer climbs my stair. Listen... do you hear it? Nothing. I gave the world that. |
| the_maestro_7774a034.mp3 | The Maestro | boss intro | Every song fades. Every voice cracks, every melody ends. Only silence lasts forever, so I gave the world forever. |
| the_maestro_c2eb10f7.mp3 | The Maestro | boss intro | Your song is the last one left out there. Very well: I will conduct it to its end and make it my final note. |
| the_maestro_ed349afa.mp3 | The Maestro | defeat | ...so that is what it sounded like. |
| the_moralith_0e2314d2.mp3 | The Moralith | first meeting | Be still, small singer. Do not fear the deep. I am the Moralith, and I have kept these waters since the first tide learned its song. |
| the_moralith_98890e24.mp3 | The Moralith | first meeting | Beneath your boat the sea is never silent. Whales hum the low notes, the currents carry the high ones, and the coral keeps the time. These are the songs of the deep, and they remember everything. |
| the_moralith_7eb8d202.mp3 | The Moralith | first meeting | But the Maestro has hushed the world above. His silence spreads like ink in water, and even down here I feel the old harmonies thinning. |
| the_moralith_a90d8cba.mp3 | The Moralith | first meeting | So hear the oldest truth I guard: silence can cover a song, but it can never unmake one. Every heart holds a song. Even his. |
| the_moralith_66a8fd5b.mp3 | The Moralith | first meeting | Carry the Helix and listen before you strike. Free what the silence has taken, one heart at a time. |
| the_moralith_47c1a12c.mp3 | The Moralith | first meeting | And when your courage runs low, sail out to the deep water and remember: the sea is still singing for you. |
| the_moralith_4bda33f0.mp3 | The Moralith | again A | You return, little singer. The deep has been humming of you. |
| the_moralith_36bf5892.mp3 | The Moralith | again A | Remember: every heart holds a song. The silence only teaches us to listen harder. |
| the_moralith_65518cd0.mp3 | The Moralith | again B | The Maestro conducts a silence, not a song. But no orchestra can play with every instrument shut away. |
| the_moralith_2c6a5afb.mp3 | The Moralith | again B | Find the hearts he has hushed and give them back their voices. That is how the silence ends. |
| the_moralith_4d420943.mp3 | The Moralith | again C | Listen... can you hear it under the waves? The songs of the deep are older than the Maestro, and they will outlast him. |
| the_moralith_32c752ee.mp3 | The Moralith | again C | Go on, singer. The tide is with you. |
| pip_2723ba5d.mp3 | Pip | lesson: Echo Leap | Hey, Asa! Wanna know my secret? I figured it out up the tower, listening to the wind go round and round. |
| pip_1dd8efcc.mp3 | Pip | lesson: Echo Leap | When you jump, the air hums. Mmmmmm. Hear it? If you jump again right on the hum, you bounce off it! Like a step made of music! |
| marigold_bcebe9d4.mp3 | Marigold | lesson: Rolling Leap | Oh, and Asa - before you dash off. You're forever tumbling about like a dropped loaf, aren't you? |
| marigold_ff2d91de.mp3 | Marigold | lesson: Rolling Leap | When I was a girl I won the harbour-gap race three summers running. The trick is to roll, then spring up out of the roll before it's done. |
| old_teodor_781427df.mp3 | Old Teodor | lesson: Wall Kick | Hold on, Asa. There's one thing I didn't show you in the ring. |
| old_teodor_e35f66fb.mp3 | Old Teodor | lesson: Wall Kick | When I was your age the cliffs of this island were my training ground. A wall's only a floor that's standing up. Use it. |
| bosun_tamsin_b524f5bc.mp3 | Bosun Tamsin | lesson: Tempo Dash | Hold up, little drummer. You've got rhythm in those feet - I saw you hop off the jetty. Want a sailor's trick? |
| bosun_tamsin_f2f4eec0.mp3 | Bosun Tamsin | lesson: Tempo Dash | When the deck lurches under you, you don't fall. You hit the beat and move. Ba-DUM! Quick as that. |
| wick_06686b55.mp3 | Wick | lesson: Cloak Glide | Psst. That cloak of yours. Saw it flap in the wind when you came down the dock. Good cloth, that. |
| wick_4a0409c6.mp3 | Wick | lesson: Cloak Glide | I fall out of the crow's nest twice a week. Never hurt myself once. Know why? I spread my coat and the wind catches me, soft as a gull. |
| the_sea_elder_67ec965c.mp3 | The Sea Elder | lesson: Tide Rush | Hrrmm. And you, little one... you swim like a pebble. All splash, no current. |
| the_sea_elder_12f14679.mp3 | The Sea Elder | lesson: Tide Rush | The tide does not push. It gathers... and then it rushes. Let the old sea teach your limbs its breath. |
| old_teodor_262805ec.mp3 | Old Teodor | default lines | Ahoy, young Asa. Forty years I've fished these waters, and I've never once heard 'em go this quiet. |
| old_teodor_0f89a9fa.mp3 | Old Teodor | default lines | Mind, a sail's no use if the wind's against you. Play the Song of Breath on that Helix of yours - G A C, C A G - and the wind will swing round to fill her. |
| old_teodor_b234f04f.mp3 | Old Teodor | after stone | Did you hear that? The old stone up the hill is humming again. Gave me goosebumps right through my shawl. |
| old_teodor_4c0bae6d.mp3 | Old Teodor | after stone | If a stone can remember its song, maybe the sea can too. Take the boat out, Asa. Bring an old man back a tune. |
| old_teodor_a65c60b7.mp3 | Old Teodor | after stone | And don't forget: G A C, C A G. Wind at your back, or you're rowing with your hands. |
| old_teodor_8f2d79c3.mp3 | Old Teodor | after warden | They say the Grey Warden's kneeling in the north clearing, singing like a ship's bell. Never thought I'd live to hear it. |
| pip_b13abbac.mp3 | Pip | default lines | Asa! Asa! Did you see the wisps? Floaty grey things that spit little balls of quiet at you! |
| pip_95729079.mp3 | Pip | default lines | Grandpa Teodor says the Singing Stone up the hill hums half a tune, and you have to sing the other half back. A goes with T, C goes with G. I think. |
| pip_474b9af2.mp3 | Pip | after stone | The stone sang back! I heard it all the way down here! Teach me, teach me, teach me! |
| pip_31fb471c.mp3 | Pip | after stone | I'm practising the wind one: G A C, C A G. My hair stands up even more when the wind sings. Teodor says it's listening. |
| pip_97d69b3c.mp3 | Pip | after stone | The wisps are still grumpy, though. Remember, hit their quiet-balls back on the beat. WHOOSH! |
| pip_637b082e.mp3 | Pip | after warden | You beat the big grey stone guy?! No way. NO WAY. You're the bravest person on the whole island. Except me. I'm second. |
| pip_b1a0daf4.mp3 | Pip | after warden | When I grow up I'm gonna carry a Helix too. I've been practising my sword face. Grrrr! ...Was that scary? |
| marigold_0e1f9fa9.mp3 | Marigold | default lines | Oh, Asa, dear! Come here, let me look at you. Too thin. Always too thin. |
| marigold_f0181de5.mp3 | Marigold | default lines | My bread won't rise since the silence came. Dough needs a song, you know. Everything does. |
| marigold_8707811f.mp3 | Marigold | default lines | If you're going north past the meadow, there's something big kneeling in the clearing up there. Grey as old flour, and twice as stubborn. |
| marigold_e794d259.mp3 | Marigold | after stone | The stone's singing! And would you believe it, my loaves came up golden this morning. Golden! |
| marigold_862e8d98.mp3 | Marigold | after stone | Here, take a crust. No arguing. Heroes need crusts. |
| marigold_6e4d0ec3.mp3 | Marigold | after stone | Now, that grey brute in the north clearing. Remember: when it sweeps, you swing. On the beat. Like kneading. |
| marigold_06768729.mp3 | Marigold | after warden | The Warden's free! Oh, I could cry into my dough. I won't, mind. Salt's expensive. |
| marigold_13b0bc00.mp3 | Marigold | after warden | Come by later, I'm baking a loaf shaped like your Helix. It's mostly a twisty roll, but don't tell anyone. |
| marigold_a8bc493a.mp3 | Marigold | salt errand, runtime count 1 | Three pots of sea-salt, dear - you've 1. They're stacked on the crates by the east dock. |
| marigold_d37fdeb9.mp3 | Marigold | salt errand, runtime count 2 | Three pots of sea-salt, dear - you've 2. They're stacked on the crates by the east dock. |
| the_rimewing_b1be03ba.mp3 | The Rimewing | talk 1/3 | Hold, little singer. You stand on the Rimewing's snow. |
| the_rimewing_fb454110.mp3 | The Rimewing | talk 1/3 | I have kept this peak since the ice was young. |
| the_rimewing_96d8e4de.mp3 | The Rimewing | talk 1/3 | Your song reached me on the wind. Small... but warm. |
| the_rimewing_1f9051a8.mp3 | The Rimewing | talk 1/3 | Tread softly near the frozen shrine. I guard what sleeps there. |
| the_rimewing_77ef220d.mp3 | The Rimewing | talk 2/3 | You came back. Most who see my wings do not. |
| the_rimewing_a7b8973c.mp3 | The Rimewing | talk 2/3 | The silence crept even here. The wind forgot its song. |
| the_rimewing_59c137b9.mp3 | The Rimewing | talk 2/3 | But when you play, the snow remembers. |
| the_rimewing_62327e12.mp3 | The Rimewing | talk 2/3 | Wake the shrine's ice with your music. I will watch. |
| the_rimewing_468e87d0.mp3 | The Rimewing | talk 3/3 | Listen. The peak hums again, low and deep. |
| the_rimewing_544396fb.mp3 | The Rimewing | talk 3/3 | That is your doing, singer. I do not forget a gift. |
| the_rimewing_275c60d4.mp3 | The Rimewing | talk 3/3 | When the world grows quiet, look to the sky. I will be there. |
| the_rimewing_8e78bfed.mp3 | The Rimewing | repeat | The wind is kind today, singer. |
| the_rimewing_3ddd1aa8.mp3 | The Rimewing | repeat | Go on. I will keep the peak. |
| the_rimewing_ad78144b.mp3 | The Rimewing | repeat | Your song still warms the snow. |
| the_rimewing_4ce23731.mp3 | The Rimewing | repeat | Sing as you climb. The mountain likes it. |
| neve_33f7d8ef.mp3 | Neve | talk 1/2 | Oh! You found my little window in the ice. |
| neve_713f6e73.mp3 | Neve | talk 1/2 | I am Neve. I have dreamed beneath this lake for a thousand winters. |
| neve_413b3e98.mp3 | Neve | talk 1/2 | Your footsteps were warm. I followed them. |
| neve_b48491d3.mp3 | Neve | talk 1/2 | Would you sing for me, here by the water? |
| neve_8064dc4b.mp3 | Neve | talk 2/2 | You came back! The ice feels lighter today. |
| neve_3cab5235.mp3 | Neve | talk 2/2 | The silence froze my songs. Yours are melting them. |
| neve_647ecb53.mp3 | Neve | talk 2/2 | Visit when you like. I will always swim up to say hello. |
| neve_f1cd0b31.mp3 | Neve | repeat | Hello again, little singer. |
| neve_fc090834.mp3 | Neve | repeat | Shh... the fish are dreaming. |
| neve_e277a6cf.mp3 | Neve | repeat | The water is cold, but my heart is not. |
| neve_ae09cf54.mp3 | Neve | gift | For you. It was sleeping at the bottom of the lake. |
| neve_c12cd5c4.mp3 | Neve | gift | Keep it warm. |
| starlight_purr_fa42cebb.mp3 | Starlight Purr | adoption 1/2 | A kitten made of starlight, fallen from the night sky. She has chosen you! |
| starlight_purr_fb09c75c.mp3 | Starlight Purr | adoption 2/2 | Asa calls her "Purr". She'll follow him everywhere, and her stars light the way after dark. |

---

# 7. Unfinished, placeholder and TODO content

Collected from code comments, unused fields and gaps between systems. Items specific to the character builders are in section 5.14. No literal `TODO` or `FIXME` markers were found in the Story folder or in `PrototypeSceneBuilder.Story.cs`, `.People.cs`, `.Cast.cs`.

## 7.1 Story gaps

| Item | Evidence |
|---|---|
| No journey from the home island to the Hush Fortress | `ChapterOne.Depart` calls `FortressStage.Begin()`, which only arms the stage; nothing moves Asa or the ship. `ChapterOne.SetSailRequested` has no subscribers. The Merry Refrain has no collider, deck walking or boarding. The fallback sail-off cutscene ("The Merry Refrain sets sail for the Hush Fortress..." / "To be continued: the Hush Fortress.") is recorded but unreachable while `FortressStage` exists. |
| After "casting off" the ship and crew stay at the home dock | Stage Complete keeps `crewHere` true; the captain's line becomes "Steady as she goes, Asa." |
| Pip's song is never returned to Pip | Opening the Song Jar sends a streak of notes toward home and sets `fortress:song-jar`; Pip's lines stay on "I can't hum anymore, Asa..." |
| Villagers' default / after-stone / after-Warden dialogue sets are unreachable in a normal playthrough | `StoryNpc.SetLines` overwrites all three sets for Marigold, Teodor and Pip; `RestoreLines()` is never called. The sets are still recorded (tier 3 in `lines.json`). |
| "Received: Teodor's Staff" changes nothing | The ceremony shows a message and effects only; no item, stat or model change in `ChapterOne.cs`. |
| Marigold's "warm roll" | Implemented as one Heart pickup; no item. |
| Pip's gull feather | Dialogue only. |
| Only Chapter One has a director | The fortress and the Silent Organ are stand-alone stages; no Chapter Two object, no objective line after Chapter One (objective text is empty at stage Complete). |
| Silent Organ runtime | Comment in `SilentOrgan.cs`: "Ambience only for now". The organ case is solid; there is no walkable route to the conductor's balcony. Jar count differs between places in the builder (14 vs 16). |
| The three Singers, visions, harvest festival, song tree, "the Unsung" | In the concept document only (section 3.14). |
| Song Keys | Four keys can be collected; no lock, door or other consumer exists. |
| Breath of the Deep | `UnderwaterZone.HasCharm => true`: diving is always allowed, so the Moralith's gift line ("Take this: the Breath of the Deep...") and the "You received the Breath of the Deep!" message are bypassed or unused. |
| Rimewing's third conversation | Mentions a gift ("I do not forget a gift.") but gives nothing. |
| Frostcrown Isles | The village is empty of people; the whole build is wrapped in try/catch; no cold or warmth gameplay. |
| Singing Stone gems | `SongStone.RestoreRoutine` never calls `ShowRestoreGlows`; the restored glow gems only appear after a reload. |
| Ending | After the card the world is unchanged ("The island is yours to explore."); no credits. |
| Asa's gender in text | Dialogue and the Purr adoption text say "him/he"; several code comments say "she". |

## 7.2 Placeholder audio and visuals

| Item | Evidence |
|---|---|
| Music | Only `title` and `explore` exist. Night, sailing, combat, boss and victory use fallbacks or the built-in procedural placeholder score and bell flourish. `explore` has no tempo tag. |
| Creature voices | Large creatures reuse `warden_roar`, `sfx_splash` and `sfx_swing`; Darach has no whinny or whistle sound; Starlight Purr's sounds are synthesised. |
| Crew singing | The shanty is single Helix notes on the beat, not a recorded song. |
| Asa has no spoken lines | Effort grunts only (`vo_*`). |
| Dev labels | `ShowDevLabels = false` hides floating world labels that still exist in the builder, for example "Singing Stone\nanswer: C T G", "Play the Song of Roots here\n(learn it from the stone)", "Boat (press E)", and the lectern riddle "Hear the pillars sing,\nthen ring their song back." |
| Legacy builders | Primitive `BuildPlayer`, `BuildHusk`, `BuildWisp`, `BuildWarden`, the sculpted villager / crew / cast bodies and older boat and hut visuals remain as fallbacks behind `UseStylised*` flags (all true). |
| Wisp flock in the abduction | Seven simple blob props, not the shipped Mute Wisp model. |
| Oyo | No true 3D head (deferred); painted face. |
| Ship wash | A comment in `StoryBuildShip` announces "Bow and stern wash" but no such objects are built. |

## 7.3 World-building loose ends

| Item | Evidence |
|---|---|
| Fitted positions | The Training Ground, Teodor's net, many wilderness props and the Sea Elder are placed by searching the generated terrain; their final coordinates exist only in the built scene or the build log. |
| Islands | `IslandGenerator` comment: procedural "until hand-made islands exist". |
| World bounds | None; the sea has no edge handling. |
| Sailing | `Sailing.cs` defines no routes; the player's boat is unnamed in code. |
| Stale comments | Fortress distance "320 m" (actual 640), organ "490 m" (actual 980), Moralith "260 m" (actual about 520), a render-quality log line. |
| Test geometry | A "too high 2.6 m" test ledge with a real chest on the home island. |
| Darach's glade | Comment: "move this when the island grows". |
| Gull perches | `LifeGullPerches` may add perches and birds to every gull flock, not only the intended ones. |
| Weather | One weather type (rain with thunder); no sleep or time-skip for the player other than the story's fast-forward. |
| Loot | Tall grass rolls its drop twice. |
| Debug hooks left in | F7 / F8 dev keys; `DebugTrust`, `DebugMount`, `DebugAdopt`; Neve debug items. |
| Benchmarks given for this document | "fortress (847, 81, -480)" is the Silent Organ conductor's balcony, not the Hush Fortress; "dock (261.7, 2.5, 219.6)" is the Shrine Isle dock; "cliffs (-13, 10, 8)" and "frostcrown (-12, 0, 1110)" match no named constant in the builders (section 1). |

## 7.4 Not determined in this document

- Final world coordinates of terrain-fitted objects: Training Ground, Teodor's net patch, salt crates, crew standing points, ship mooring, Sea Elder (all derive from the generated coastline and the home dock position).
- Song Spirit and Maestro model heights.
- What the four Song Keys are meant to open.
- Which Helix songs beyond the Song of Breath and the Song of Roots have world effects (outside the World and Story folders).
- How much each freed enemy or the Grey Warden raises a Song Zone (combat code).
- The audible content, length and tempo of every mp3 (files were not opened).
- Exact level curves of the ambient loops and a complete caller list for each sound effect.
- Whether `amb_gulls` is limited to daytime.

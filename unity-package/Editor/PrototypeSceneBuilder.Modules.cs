using GodsRhythm.Game;
using UnityEngine;

namespace GodsRhythm.EditorTools
{
    // Extension points for the island builder. Each feature module implements one of these in its own
    // file (PrototypeSceneBuilder.<Module>.cs), after the island, places, nature and wildlife exist and
    // before the player and camera are built. Unimplemented ones compile away.
    public static partial class PrototypeSceneBuilder
    {
        /// <summary>Weather and air effects: wind streaks, cuttable grass patches.</summary>
        static partial void BuildWorldFX(IslandGenerator gen, Transform island, Mats m, GameObject systems);

        /// <summary>Extra scenery: distant sea stacks and islands on the horizon.</summary>
        static partial void BuildScenery(IslandGenerator gen, Transform island, Mats m);

        /// <summary>Villagers and dialogue.</summary>
        static partial void BuildPeople(IslandGenerator gen, Transform island, Mats m, GameObject systems);

        /// <summary>Game systems: pickups, save, game over, settings.</summary>
        static partial void BuildGameSystems(IslandGenerator gen, Transform island, Mats m, GameObject systems);

        // ---- Round 2 modules
        /// <summary>Climbable things: ladders, hang ledges, crawl spaces.</summary>
        static partial void BuildTraversal(IslandGenerator gen, Transform island, Mats m);
        /// <summary>Time of day and weather.</summary>
        static partial void BuildAtmosphere(IslandGenerator gen, Transform island, Mats m, GameObject systems);
        /// <summary>Pots, barrels, chests, and the second island.</summary>
        static partial void BuildInteractables(IslandGenerator gen, Transform island, Mats m, GameObject systems);
        /// <summary>Screens and menus (map, settings, quests).</summary>
        static partial void BuildUI(IslandGenerator gen, Transform island, Mats m, GameObject systems);
        /// <summary>Music director, rumble.</summary>
        static partial void BuildAudioFeel(IslandGenerator gen, Transform island, Mats m, GameObject systems);
        /// <summary>Wildlife and ambient effects: fish, dolphins, footprints, waterfall.</summary>
        static partial void BuildLife(IslandGenerator gen, Transform island, Mats m, GameObject systems);
        /// <summary>Extra enemies and camps.</summary>
        static partial void BuildEnemies(IslandGenerator gen, Transform island, Mats m, GameObject systems);

        // ---- Round 3 modules
        /// <summary>Lush grass fields and interactive foliage.</summary>
        static partial void BuildFoliage(IslandGenerator gen, Transform island, Mats m, GameObject systems);
        /// <summary>Sea treasures: flotsam, sunken chests, sea-stack secrets.</summary>
        static partial void BuildSea(IslandGenerator gen, Transform island, Mats m, GameObject systems);
        /// <summary>Meta: photo mode, accessibility, autosave icon, intro and ending.</summary>
        static partial void BuildMeta(IslandGenerator gen, Transform island, Mats m, GameObject systems);

        // ---- Round 4 modules
        /// <summary>Breaking surf, spray on rocks, shoreline foam.</summary>
        static partial void BuildSurf(IslandGenerator gen, Transform island, Mats m, GameObject systems);
        /// <summary>Tall cliffs behind the village, tropical plants, more palms.</summary>
        static partial void BuildLandform(IslandGenerator gen, Transform island, Mats m, GameObject systems);
        /// <summary>Chapter one: story director, training ground, the abduction, the crew.</summary>
        static partial void BuildStory(IslandGenerator gen, Transform island, Mats m, GameObject systems);
        /// <summary>The Hush Fortress stealth stage.</summary>
        static partial void BuildFortress(IslandGenerator gen, Transform island, Mats m, GameObject systems);
        /// <summary>Village architecture dressing (detailed huts, docks); runs after the village exists.</summary>
        static partial void BuildArchitecture(IslandGenerator gen, Transform island, Mats m, GameObject systems);

        // ---- Snow world
        /// <summary>The Frostcrown Isles: a snowy island group far to the north (PrototypeSceneBuilder.SnowWorld.cs).</summary>
        static partial void BuildSnowWorld(IslandGenerator gen, Transform island, Mats m, GameObject systems);
        /// <summary>Snow and ice material touch-ups; runs after BuildLighting.</summary>
        static partial void BuildSnowWorldLate(Mats m);

        // ---- Creatures
        /// <summary>Darach, the rideable forest-spirit Clydesdale, his hidden glade and the sweetroots (PrototypeSceneBuilder.Darach.cs).</summary>
        static partial void BuildDarach(IslandGenerator gen, Transform island, Mats m, GameObject systems);

        // ---- The wilderness (PrototypeSceneBuilder.Wilds.cs)
        /// <summary>Plans the wild areas and sets the generator's woods, painted ground, levelled / dug places and tracks; runs before Generate.</summary>
        static partial void ShapeWilds(IslandGenerator gen);
        /// <summary>The outer land: North Woods, East Ridge stones, West Highlands and sea cave, the old singers' ruins, the scatter; runs before BuildFoliage.</summary>
        static partial void BuildWilds(IslandGenerator gen, Transform island, Mats m, GameObject systems);
    }
}

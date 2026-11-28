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
    }
}

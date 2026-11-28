using GodsRhythm.Game;
using UnityEngine;
using B = GodsRhythm.EditorTools.ProceduralMeshes.Builder;
using PM = GodsRhythm.EditorTools.ProceduralMeshes;

namespace GodsRhythm.EditorTools
{
    // Screens and menus: the island map and the objective tracker. The HUD (pause menu, settings,
    // compass, shard counter) and the title menu are already on the systems object; settings load
    // themselves at startup (GameSettings).
    public static partial class PrototypeSceneBuilder
    {
        static partial void BuildUI(IslandGenerator gen, Transform island, Mats m, GameObject systems)
        {
            if (systems == null) return;

            var map = systems.GetComponent<MapScreen>();
            if (map == null) map = systems.AddComponent<MapScreen>();
            map.resolution = 768;
            map.margin = 24f;
            map.discoverRadius = 26f;

            var quests = systems.GetComponent<QuestTracker>();
            if (quests == null) quests = systems.AddComponent<QuestTracker>();
            quests.offset = new Vector2(24f, 76f); // just under the hearts row
        }
    }
}

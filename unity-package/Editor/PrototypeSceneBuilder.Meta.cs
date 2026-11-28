using GodsRhythm.Game;
using UnityEngine;
using B = GodsRhythm.EditorTools.ProceduralMeshes.Builder;
using PM = GodsRhythm.EditorTools.ProceduralMeshes;

namespace GodsRhythm.EditorTools
{
    // Meta module: photo mode, the autosave icon, the New Game intro and the end-of-demo sequence, all on
    // the systems object. Accessibility options live in GameSettings / SettingsMenu (no scene objects).
    // The HUD also adds PhotoMode, SaveIndicator and DemoEnding at runtime if a scene was built without them.
    public static partial class PrototypeSceneBuilder
    {
        static partial void BuildMeta(IslandGenerator gen, Transform island, Mats m, GameObject systems)
        {
            if (systems == null) return;

            var photo = systems.GetComponent<PhotoMode>();
            if (photo == null) photo = systems.AddComponent<PhotoMode>();
            photo.maxDistance = 25f;

            if (systems.GetComponent<SaveIndicator>() == null) systems.AddComponent<SaveIndicator>();

            var intro = systems.GetComponent<IntroCutscene>();
            if (intro == null) intro = systems.AddComponent<IntroCutscene>();
            intro.islandCenter = island != null ? new Vector3(island.position.x, 0f, island.position.z) : Vector3.zero;
            intro.islandRadius = 55f;
            intro.villageCenter = new Vector3(-1f, 0f, -29f);
            intro.silenceFrom = new Vector3(0.55f, 0f, 0.85f); // the open north-east sea

            var ending = systems.GetComponent<DemoEnding>();
            if (ending == null) ending = systems.AddComponent<DemoEnding>();
            ending.shrineChestFlag = "chest:shrine-isle";
        }
    }
}

using GodsRhythm.Game;
using UnityEngine;
using B = GodsRhythm.EditorTools.ProceduralMeshes.Builder;
using PM = GodsRhythm.EditorTools.ProceduralMeshes;

namespace GodsRhythm.EditorTools
{
    // Audio feel module: the adaptive music director and gamepad rumble, on the systems object.
    public static partial class PrototypeSceneBuilder
    {
        static partial void BuildAudioFeel(IslandGenerator gen, Transform island, Mats m, GameObject systems)
        {
            if (systems == null) return;
            // Music: tracks from Resources/GRMusic (see the README there), or the built-in placeholder score.
            if (systems.GetComponent<MusicDirector>() == null) systems.AddComponent<MusicDirector>();
            // Rumble: Rumble.Hit() / Hurt() / Heavy() / Parry() from gameplay code.
            if (systems.GetComponent<Rumble>() == null) systems.AddComponent<Rumble>();
        }
    }
}

using GodsRhythm.Core.Music;
using GodsRhythm.Game;
using UnityEngine;
using UnityEngine.Rendering;
using B = GodsRhythm.EditorTools.ProceduralMeshes.Builder;
using PM = GodsRhythm.EditorTools.ProceduralMeshes;

namespace GodsRhythm.EditorTools
{
    // The four Song Keys (docs/concept-art/props/song_keys_*): ornate bronze keys with a glowing crystal shaft
    // in each note's colour, placed as rewards:
    //  - A (red):   Shrine Isle, under the stone gate behind the sealed chest; appears when the pillar puzzle is solved.
    //  - C (blue):  the sea-stack cove's hidden alcove, on the deck beside the chest; always there.
    //  - G (green): the Grey Warden's clearing, behind where it kneels; appears when the Warden is freed.
    //  - T (gold):  the Hush Fortress keep roof, in front of the song jar; appears when the jar is opened.
    // Must run after BuildInteractables, BuildSea and BuildFortress (and after the Warden is built).
    public static partial class PrototypeSceneBuilder
    {
        /// <summary>The four Song Keys.</summary>
        static partial void BuildSongKeys(IslandGenerator gen, Transform island, Mats m, GameObject systems);

        private const float SongKeysScale = 0.8f;   // the mesh is ~1 m tall
        private const float SongKeysPivotDrop = 0.42f; // model tip below the key's centre (at scale)

        static partial void BuildSongKeys(IslandGenerator gen, Transform island, Mats m, GameObject systems)
        {
            var bronze = SongKeysBronzeMaterial();
            var glow = Mats.Make("SongKeyGlow", "GodsRhythm/HelixGlow", "Universal Render Pipeline/Unlit", Color.white);
            Mats.SetFloat(glow, "_Intensity", 2f);
            Mats.SetFloat(glow, "_PulseAmount", 0.15f);
            Mats.SetFloat(glow, "_PulseSpeed", 3f);
            Mats.SetFloat(glow, "_FresnelStrength", 1.2f);
            var mesh = SaveMesh(HelixMesh.SongKey(), "SongKey");

            var root = new GameObject("Song Keys").transform;

            // ---- A: Shrine Isle, under the gate behind the chest (the gate is 4.2 m past the shrine centre,
            // away from home; the chest stands at 3.3 m).
            var puzzle = Object.FindFirstObjectByType<IslandPuzzle>();
            if (puzzle != null)
            {
                Vector3 S = puzzle.transform.position;
                Vector3 away = new Vector3(S.x, 0f, S.z);
                away = away.sqrMagnitude > 1e-4f ? away.normalized : Vector3.forward;
                var k = SongKeysMake(root, "shrine-isle", Base.A, S + away * 4.2f + Vector3.up * 1.3f, mesh, bronze, glow);
                k.revealWhenSolved = puzzle;
            }
            else Debug.LogWarning("[God's Rhythm] Song Keys: no IslandPuzzle (Shrine Isle) found; the red key was not placed.");

            // ---- C: the sea-stack cove alcove, on the deck beside the chest.
            var cove = GameObject.Find("Sea Stack Cove");
            var deck = cove != null ? cove.transform.Find("Alcove Deck") : null;
            if (deck != null)
                SongKeysMake(root, "sea-stack-alcove", Base.C, deck.position + deck.right * 1.5f + Vector3.up * 1.05f, mesh, bronze, glow);
            else Debug.LogWarning("[God's Rhythm] Song Keys: no Sea Stack Cove alcove found; the blue key was not placed.");

            // ---- G: the Grey Warden's clearing, a few metres north of where it kneels.
            var warden = Object.FindFirstObjectByType<GreyWarden>();
            if (warden != null)
            {
                Vector3 local = island.InverseTransformPoint(warden.transform.position + Vector3.forward * 3.5f);
                Vector3 p = Ground(gen, island, local) + Vector3.up * 1.25f;
                var k = SongKeysMake(root, "warden-clearing", Base.G, p, mesh, bronze, glow);
                k.revealWhenFreed = warden;
            }
            else Debug.LogWarning("[God's Rhythm] Song Keys: no Grey Warden found; the green key was not placed.");

            // ---- T: the Hush Fortress keep roof, a few metres in front of the song jar (jar sits on a 1.02 m plinth).
            var jar = Object.FindFirstObjectByType<SongJar>();
            if (jar != null)
            {
                Transform g = jar.transform.parent;
                Vector3 jl = jar.transform.localPosition;
                Vector3 local = new Vector3(jl.x, jl.y - 1.02f + 1.2f, jl.z - 3.2f);
                Vector3 p = g != null ? g.TransformPoint(local) : jar.transform.position + new Vector3(0f, 0.18f, -3.2f);
                var k = SongKeysMake(root, "fortress-keep", Base.T, p, mesh, bronze, glow);
                k.revealWhenOpened = jar;
            }
            else Debug.LogWarning("[God's Rhythm] Song Keys: no Song Jar (Hush Fortress) found; the gold key was not placed.");
        }

        /// <summary>
        /// Bronze for the Song Keys and the Helix (caps, rung collars, key bases): warm, glossy and metallic,
        /// no outline (the parts are small).
        /// </summary>
        internal static Material SongKeysBronzeMaterial()
        {
            var mat = Mats.Toon("SongKeyBronze", new Color(0.80f, 0.55f, 0.26f), outline: false);
            Mats.SetColor(mat, "_ShadeColor", new Color(0.42f, 0.25f, 0.13f));
            Mats.SetColor(mat, "_SpecColor", new Color(1f, 0.88f, 0.6f));
            Mats.SetFloat(mat, "_SpecSize", 0.07f);
            Mats.SetColor(mat, "_RimColor", new Color(1f, 0.85f, 0.55f));
            Mats.SetFloat(mat, "_RimStrength", 0.45f);
            Mats.SetFloat(mat, "_Smoothness", 0.65f);
            return mat;
        }

        private static SongKey SongKeysMake(Transform parent, string id, Base note, Vector3 centre, Mesh mesh, Material bronze, Material glow)
        {
            var go = new GameObject("Song Key (" + note + ")");
            go.transform.SetParent(parent, false);
            go.transform.position = centre;
            go.isStatic = false;

            var model = MeshObj("Model", go.transform, mesh, bronze, new Vector3(0f, -SongKeysPivotDrop, 0f), Quaternion.identity,
                Vector3.one * SongKeysScale, isStatic: false);
            var r = model.GetComponent<MeshRenderer>();
            r.sharedMaterials = new[] { bronze, glow, glow };
            r.shadowCastingMode = ShadowCastingMode.Off;

            var lightGo = new GameObject("Key Light");
            lightGo.transform.SetParent(go.transform, false);
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = BaseCol(note);
            light.intensity = 1.6f;
            light.range = 4.5f;
            light.shadows = LightShadows.None;

            var key = go.AddComponent<SongKey>();
            key.keyId = id;
            key.note = note;
            key.model = model;
            key.keyRenderer = r;
            key.glowLight = light;
            key.lightIntensity = 1.6f;
            return key;
        }
    }
}

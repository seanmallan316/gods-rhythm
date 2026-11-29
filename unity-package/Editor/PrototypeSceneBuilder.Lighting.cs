using System.Collections.Generic;
using GodsRhythm.Game;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
#if GR_URP
using UnityEngine.Rendering.Universal;
#endif
using B = GodsRhythm.EditorTools.ProceduralMeshes.Builder;
using PM = GodsRhythm.EditorTools.ProceduralMeshes;

namespace GodsRhythm.EditorTools
{
    // Lighting pass (Round 4 art direction): moves the WORLD from banded toon shading to the Toon shader's
    // soft, semi-realistic style (_ShadingStyle = 1: wrapped diffuse, GGX, hemispheric ambient, SSAO +
    // cavity, Fresnel sky, leaf translucency), while characters keep a gentle toon/soft blend. Then tunes
    // the sun, ambient, post-processing (ACES, bloom, warm grade) and URP SSAO / soft shadows.
    // Runs LAST in Build(), after the player, camera and post-processing Volume exist.
    public static partial class PrototypeSceneBuilder
    {
        /// <summary>Soft world lighting, grading and AO. Call after everything else is built.</summary>
        static partial void BuildLighting(IslandGenerator gen, Transform island, Mats m, GameObject systems);

        /// <summary>Shading style for character materials (0 = pure toon, 1 = fully soft).</summary>
        private const float LightingCharacterStyle = 0.5f;
        /// <summary>A material used by both characters and the world counts as world when world renderers
        /// outnumber character renderers by more than this (e.g. the shared Wood on a villager's rod).</summary>
        private const int LightingWorldMajority = 3;

        private enum LightingKind { Character, Terrain, Rock, Foliage, Wood, Shiny, Cloth, Prop }

        // Components that mark the root of a character or creature (stylised, not world).
        private static readonly HashSet<string> LightingCharacterTypes = new HashSet<string>
        {
            "PlayerController", "PlayerVisual", "Villager", "SilentHusk", "MuteWisp", "SilenceOrb", "GreyWarden",
            "AmbientFlock", "SeaLife", "HelixVisual", "SwordController",
        };

        static partial void BuildLighting(IslandGenerator gen, Transform island, Mats m, GameObject systems)
        {
            int world = 0, chars = 0;
            LightingMaterials(ref world, ref chars);
            LightingGrass();
            LightingSunAndAmbient();
#if GR_URP
            LightingPostProcessing();
            LightingRenderer();
#endif
            Debug.Log("[God's Rhythm] Lighting: " + world + " world materials set to soft shading, " + chars +
                      " character materials blended at style " + LightingCharacterStyle + ".");
        }

        // =====================================================================
        // Materials
        // =====================================================================

        private static void LightingMaterials(ref int worldCount, ref int charCount)
        {
            // Count, per Toon material, how many character and how many world renderers use it.
            var charUses = new Dictionary<Material, int>();
            var worldUses = new Dictionary<Material, int>();
            var charCache = new Dictionary<Transform, bool>();
            var renderers = Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (var r in renderers)
            {
                if (r == null || r is ParticleSystemRenderer || r is TrailRenderer || r is LineRenderer) continue;
                bool isChar = LightingIsCharacter(r.transform, charCache);
                foreach (var mat in r.sharedMaterials)
                {
                    if (mat == null || mat.shader == null || mat.shader.name != "GodsRhythm/Toon") continue;
                    var dict = isChar ? charUses : worldUses;
                    dict.TryGetValue(mat, out int n);
                    dict[mat] = n + 1;
                }
            }

            var all = new HashSet<Material>(charUses.Keys);
            all.UnionWith(worldUses.Keys);
            foreach (var mat in all)
            {
                charUses.TryGetValue(mat, out int c);
                worldUses.TryGetValue(mat, out int w);
                if (LightingIsEffect(mat.name)) continue;
                bool character = c > 0 && w <= c * LightingWorldMajority;
                var kind = character ? LightingKind.Character : LightingClassify(mat);
                LightingApply(mat, kind);
                EditorUtility.SetDirty(mat);
                if (character) charCount++; else worldCount++;
            }
        }

        private static bool LightingIsCharacter(Transform t, Dictionary<Transform, bool> cache)
        {
            var visited = new List<Transform>();
            bool result = false;
            for (var p = t; p != null; p = p.parent)
            {
                if (cache.TryGetValue(p, out bool known)) { result = known; break; }
                visited.Add(p);
                if (LightingIsCharacterRoot(p)) { result = true; break; }
            }
            // Everything walked below a character root is a character; if no root was found, none of them is.
            foreach (var v in visited) cache[v] = result;
            return result;
        }

        private static bool LightingIsCharacterRoot(Transform t)
        {
            string n = t.name;
            if (n == "Asa" || n.StartsWith("Villager -") || n.StartsWith("Silent Husk") || n.StartsWith("Mute Wisp") ||
                n.Contains("Grey Warden") || n.Contains("Crew") || n.Contains("NPC"))
                return true;
            foreach (var mb in t.GetComponents<MonoBehaviour>())
                if (mb != null && LightingCharacterTypes.Contains(mb.GetType().Name)) return true;
            return false;
        }

        private static bool LightingHas(string name, params string[] keys)
        {
            foreach (var k in keys)
                if (name.IndexOf(k, System.StringComparison.OrdinalIgnoreCase) >= 0) return true;
            return false;
        }

        // FX materials (particles, spray, smoke, orbs) keep their look.
        private static bool LightingIsEffect(string name) =>
            LightingHas(name, "FX", "Spray", "Smoke", "Foam", "Mist", "Orb", "Shock", "Spark", "Tint");

        private static LightingKind LightingClassify(Material mat)
        {
            string n = mat.name;
            if (n == "Island" || LightingHas(n, "Island", "Sand", "Ground", "Terrain", "Beach", "Dirt", "Path", "Mud"))
                return LightingHas(n, "GroundCover") ? LightingKind.Foliage : LightingKind.Terrain;
            if (LightingHas(n, "Window", "Glass", "Metal", "Iron", "Gold", "Brass", "Bell", "Nail", "Coin", "Lantern"))
                return LightingKind.Shiny;
            if (LightingHas(n, "Wood", "Plank", "Bark", "Trunk", "Log", "Dock", "Pier", "Beam", "Post", "Stilt", "Rope",
                    "Thatch", "Straw", "Roof", "Hut", "Barrel", "Crate", "Fence", "Ladder", "Boat", "Hull", "Mast", "Oar", "Chest"))
                return LightingKind.Wood;
            if (LightingHas(n, "Cloth", "Sail", "Flag", "Banner", "Canvas", "Rug", "Net", "Awning"))
                return LightingKind.Cloth;
            if (LightingHas(n, "Rock", "Stone", "Cliff", "Strata", "Boulder", "Pebble", "SeaStack", "Basalt") ||
                (mat.HasProperty("_Strata") && mat.GetFloat("_Strata") > 0.001f))
                return LightingKind.Rock;
            if (LightingHas(n, "Leaf", "Foliage", "Frond", "Palm", "Grass", "Bush", "Fern", "Plant", "Vine", "Moss",
                    "Flower", "Petal", "Hedge", "Tree", "Canopy", "Reed", "Blossom", "Ivy") ||
                (mat.HasProperty("_WindAmount") && mat.GetFloat("_WindAmount") > 0.001f))
                return LightingKind.Foliage;
            return LightingKind.Prop;
        }

        private static void LightingApply(Material mat, LightingKind kind)
        {
            // Defaults shared by every soft material.
            Mats.SetFloat(mat, "_ShadingStyle", 1f);
            Mats.SetFloat(mat, "_Wrap", 0.5f);
            Mats.SetColor(mat, "_TerminatorColor", new Color(1f, 0.55f, 0.38f));
            Mats.SetFloat(mat, "_TerminatorStrength", 0.22f);
            Mats.SetFloat(mat, "_ShadowSoftness", 0.7f);
            Mats.SetFloat(mat, "_SoftAmbient", 1f);
            Mats.SetColor(mat, "_GroundBounceColor", new Color(1f, 0.86f, 0.68f));
            Mats.SetFloat(mat, "_AOStrength", 1f);
            Mats.SetFloat(mat, "_CavityAO", 0.4f);
            Mats.SetFloat(mat, "_Smoothness", 0.25f);
            Mats.SetFloat(mat, "_Specular", 1f);
            Mats.SetFloat(mat, "_FresnelSky", 0.3f);
            Mats.SetFloat(mat, "_Translucency", 0f);
            Mats.SetColor(mat, "_TranslucencyColor", new Color(1f, 0.9f, 0.45f));
            Mats.SetFloat(mat, "_SoftRim", 0.12f);
            bool outline = mat.HasProperty("_OutlineEnabled") && mat.GetFloat("_OutlineEnabled") > 0.5f;
            float outlineWidth = mat.HasProperty("_OutlineWidth") ? mat.GetFloat("_OutlineWidth") : 1.3f;

            switch (kind)
            {
                case LightingKind.Character:
                    // Stylised and readable: half toon bands, half soft light. Outlines are kept (on or off as authored)
                    // but slimmed a touch: a thick inverted hull exaggerates every facet of small rounded parts.
                    if (mat.HasProperty("_OutlineWidth")) Mats.SetFloat(mat, "_OutlineWidth", Mathf.Min(outlineWidth, 1.15f));
                    Mats.SetFloat(mat, "_ShadingStyle", LightingCharacterStyle);
                    Mats.SetFloat(mat, "_Wrap", 0.6f);
                    Mats.SetFloat(mat, "_TerminatorStrength", 0.3f);
                    Mats.SetFloat(mat, "_CavityAO", 0.15f);
                    Mats.SetFloat(mat, "_Smoothness", 0.32f);
                    Mats.SetFloat(mat, "_Specular", 0.6f);
                    Mats.SetFloat(mat, "_FresnelSky", 0.2f);
                    Mats.SetFloat(mat, "_SoftRim", 0.25f);
                    return;
                case LightingKind.Terrain:
                    Mats.SetFloat(mat, "_Wrap", 0.45f);
                    Mats.SetFloat(mat, "_Smoothness", 0.12f);
                    Mats.SetFloat(mat, "_Specular", 0.6f);
                    Mats.SetFloat(mat, "_FresnelSky", 0.18f);
                    Mats.SetFloat(mat, "_CavityAO", 0.3f);
                    Mats.SetFloat(mat, "_SoftRim", 0f);
                    outline = false;
                    break;
                case LightingKind.Rock:
                    Mats.SetFloat(mat, "_Wrap", 0.35f);
                    Mats.SetFloat(mat, "_TerminatorStrength", 0.15f);
                    Mats.SetFloat(mat, "_Smoothness", 0.22f);
                    Mats.SetFloat(mat, "_Specular", 0.8f);
                    Mats.SetFloat(mat, "_FresnelSky", 0.25f);
                    Mats.SetFloat(mat, "_CavityAO", 0.55f);
                    Mats.SetFloat(mat, "_SoftRim", 0.06f);
                    outline = false;
                    break;
                case LightingKind.Foliage:
                    bool thin = LightingHas(mat.name, "Thin", "Frond", "Palm", "Grass", "GroundCover", "Petal", "Blossom");
                    Mats.SetFloat(mat, "_Wrap", 0.6f);
                    Mats.SetColor(mat, "_TerminatorColor", new Color(0.85f, 0.75f, 0.3f));
                    Mats.SetFloat(mat, "_TerminatorStrength", 0.2f);
                    Mats.SetFloat(mat, "_Smoothness", 0.38f); // waxy tropical leaves
                    Mats.SetFloat(mat, "_Specular", 0.9f);
                    Mats.SetFloat(mat, "_CavityAO", 0.3f);
                    Mats.SetFloat(mat, "_Translucency", thin ? 0.7f : 0.5f);
                    Mats.SetColor(mat, "_TranslucencyColor", new Color(0.95f, 1f, 0.45f));
                    Mats.SetFloat(mat, "_SoftRim", 0.1f);
                    outline = false;
                    break;
                case LightingKind.Wood:
                    Mats.SetFloat(mat, "_Wrap", 0.45f);
                    Mats.SetFloat(mat, "_Smoothness", 0.18f);
                    Mats.SetFloat(mat, "_Specular", 0.7f);
                    Mats.SetFloat(mat, "_CavityAO", 0.45f);
                    outlineWidth = Mathf.Min(outlineWidth, 0.6f);
                    break;
                case LightingKind.Shiny:
                    Mats.SetFloat(mat, "_Smoothness", 0.72f);
                    Mats.SetFloat(mat, "_Specular", 1.5f);
                    Mats.SetFloat(mat, "_FresnelSky", 0.5f);
                    Mats.SetFloat(mat, "_CavityAO", 0.25f);
                    outlineWidth = Mathf.Min(outlineWidth, 0.6f);
                    break;
                case LightingKind.Cloth:
                    Mats.SetFloat(mat, "_Wrap", 0.65f);
                    Mats.SetFloat(mat, "_Smoothness", 0.1f);
                    Mats.SetFloat(mat, "_Specular", 0.5f);
                    Mats.SetFloat(mat, "_Translucency", 0.25f); // sails glow when back-lit
                    Mats.SetColor(mat, "_TranslucencyColor", new Color(1f, 0.92f, 0.75f));
                    outlineWidth = Mathf.Min(outlineWidth, 0.5f);
                    break;
                default: // props: buildings, plaster, signs, pots
                    outlineWidth = Mathf.Min(outlineWidth, 0.6f);
                    break;
            }
            Mats.SetFloat(mat, "_OutlineEnabled", outline ? 1f : 0f);
            Mats.SetFloat(mat, "_OutlineWidth", outlineWidth);
        }

        // GrassField draws its blades with GodsRhythm/Grass (no renderer), so its material is set directly.
        private static void LightingGrass()
        {
            foreach (var field in Object.FindObjectsByType<GrassField>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                var mat = field != null ? field.material : null;
                if (mat == null || !mat.HasProperty("_ShadingStyle")) continue;
                Mats.SetFloat(mat, "_ShadingStyle", 1f);
                Mats.SetFloat(mat, "_Wrap", 0.55f);
                Mats.SetFloat(mat, "_ShadowSoftness", 0.7f);
                Mats.SetFloat(mat, "_SoftAmbient", 0.95f);
                Mats.SetColor(mat, "_GroundBounceColor", new Color(1f, 0.86f, 0.68f));
                Mats.SetFloat(mat, "_AOStrength", 1f);
                Mats.SetFloat(mat, "_Smoothness", 0.35f);
                Mats.SetFloat(mat, "_Specular", 0.8f);
                Mats.SetFloat(mat, "_Translucency", 0.45f);
                EditorUtility.SetDirty(mat);
            }
        }

        // =====================================================================
        // Sun and ambient (DayNightCycle captures these as its "day" palette on Awake)
        // =====================================================================

        private static void LightingSunAndAmbient()
        {
            var sun = RenderSettings.sun;
            if (sun == null)
            {
                var go = GameObject.Find("Sun");
                if (go != null) sun = go.GetComponent<Light>();
            }
            if (sun != null)
            {
                // Soft shading falls off with N.L, so the sun can be a warm HDR sun (ACES rolls it off).
                sun.color = new Color(1f, 0.91f, 0.78f);
                sun.intensity = 1.45f;
                sun.shadows = LightShadows.Soft;
                sun.shadowStrength = 0.92f; // the hemispheric ambient fills the shade
#if GR_URP
                var data = sun.GetComponent<UniversalAdditionalLightData>();
                if (data == null) data = sun.gameObject.AddComponent<UniversalAdditionalLightData>();
                var so = new SerializedObject(data);
                var q = so.FindProperty("m_SoftShadowQuality");
                if (q != null) { q.intValue = 3; so.ApplyModifiedPropertiesWithoutUndo(); } // SoftShadowQuality.High
#endif
                EditorUtility.SetDirty(sun);
            }

            // Brighter blue sky dome, neutral horizon, warm sand bounce from below.
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.60f, 0.73f, 1.0f);
            RenderSettings.ambientEquatorColor = new Color(0.80f, 0.80f, 0.78f);
            RenderSettings.ambientGroundColor = new Color(0.52f, 0.45f, 0.35f);
        }

#if GR_URP
        // =====================================================================
        // Post-processing: the global Volume made by BuildPostProcessing
        // =====================================================================

        private static void LightingPostProcessing()
        {
            Volume volume = null;
            foreach (var v in Object.FindObjectsByType<Volume>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (v == null || !v.isGlobal || v.sharedProfile == null) continue;
                if (volume == null || v.gameObject.name == "Post Processing") volume = v; // prefer the builder's own
            }
            if (volume == null) { Debug.LogWarning("[God's Rhythm] Lighting: no global post-processing Volume found."); return; }
            var profile = volume.sharedProfile;

            // Filmic ACES: the HDR sun, sky and bloom roll off naturally instead of clipping.
            var tone = LightingGet<Tonemapping>(profile);
            tone.mode.Override(TonemappingMode.ACES);

            var bloom = LightingGet<Bloom>(profile);
            bloom.intensity.Override(0.85f);
            bloom.threshold.Override(0.95f);
            bloom.scatter.Override(0.72f);
            bloom.tint.Override(new Color(1f, 0.92f, 0.80f));
            bloom.highQualityFiltering.Override(true);

            // ACES darkens mid-tones and adds its own contrast and saturation: lift exposure, ease the rest.
            var color = LightingGet<ColorAdjustments>(profile);
            color.postExposure.Override(0.05f); // ACES + a 1.45 sun is already bright; more bleached the sand and grass
            color.contrast.Override(10f);
            color.saturation.Override(20f);

            var white = LightingGet<WhiteBalance>(profile);
            white.temperature.Override(6f);
            white.tint.Override(1f);

            var vignette = LightingGet<Vignette>(profile);
            vignette.intensity.Override(0.2f);
            vignette.smoothness.Override(0.5f);
            vignette.color.Override(new Color(0.12f, 0.07f, 0.04f));

            // Cool, open shadows; warm, sunlit highlights.
            var smh = LightingGet<ShadowsMidtonesHighlights>(profile);
            smh.shadows.Override(new Vector4(0.95f, 0.98f, 1.06f, 0f));
            smh.midtones.Override(new Vector4(1.01f, 1f, 0.98f, 0f));
            smh.highlights.Override(new Vector4(1.05f, 1.01f, 0.94f, 0f));

            EditorUtility.SetDirty(profile);
        }

        private static T LightingGet<T>(VolumeProfile profile) where T : VolumeComponent
        {
            if (profile.TryGet(out T c)) return c;
            c = profile.Add<T>(true);
            if (AssetDatabase.Contains(profile)) AssetDatabase.AddObjectToAsset(c, profile);
            return c;
        }

        // =====================================================================
        // URP asset: HDR, high-quality soft shadows, stronger and wider SSAO
        // =====================================================================

        private static void LightingRenderer()
        {
            if (!(GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset urp)) return;
            var aso = new SerializedObject(urp);
            LightingSetBool(aso, "m_SupportsHDR", true);
            LightingSetBool(aso, "m_SoftShadowsSupported", true);
            var q = aso.FindProperty("m_SoftShadowQuality");
            if (q != null) q.intValue = 3; // High
            aso.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(urp);

            try
            {
                var listField = typeof(UniversalRenderPipelineAsset).GetField("m_RendererDataList",
                    System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                var list = listField?.GetValue(urp) as ScriptableRendererData[];
                var data = list != null && list.Length > 0 ? list[0] : null;
                if (data == null) return;
                foreach (var f in data.rendererFeatures)
                {
                    if (f == null || f.GetType().Name != "ScreenSpaceAmbientOcclusion") continue;
                    var so = new SerializedObject(f);
                    LightingSetFloat(so, "m_Settings.Intensity", 3.5f);
                    LightingSetFloat(so, "m_Settings.Radius", 0.35f);           // metres: contact shadows under props
                    LightingSetFloat(so, "m_Settings.DirectLightingStrength", 0.45f);
                    LightingSetFloat(so, "m_Settings.Falloff", 150f);           // fade-out distance (m)
                    so.ApplyModifiedPropertiesWithoutUndo();
                    EditorUtility.SetDirty(f);
                    EditorUtility.SetDirty(data);
                }
            }
            catch (System.Exception e)
            {
                Debug.LogWarning("[God's Rhythm] Lighting: couldn't tune SSAO (" + e.Message + ").");
            }
        }

        private static void LightingSetBool(SerializedObject so, string path, bool v)
        {
            var p = so.FindProperty(path);
            if (p != null && p.propertyType == SerializedPropertyType.Boolean) p.boolValue = v;
        }

        private static void LightingSetFloat(SerializedObject so, string path, float v)
        {
            var p = so.FindProperty(path);
            if (p != null && p.propertyType == SerializedPropertyType.Float) p.floatValue = v;
        }
#endif
    }
}

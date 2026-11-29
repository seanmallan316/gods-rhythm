using System.Collections.Generic;
using GodsRhythm.Core.Music;
using GodsRhythm.Game;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using B = GodsRhythm.EditorTools.ProceduralMeshes.Builder;
using PM = GodsRhythm.EditorTools.ProceduralMeshes;

namespace GodsRhythm.EditorTools
{
    /// <summary>
    /// The Silent Organ, the Maestro's lair (docs/concept-art/locations/silent_organ_*.png): a colossal gothic
    /// pipe-organ fortress on a dark rocky islet far out at sea, 490 m from home at a bearing of 330 degrees
    /// (east-south-east, at the far end of the open sailing lane from the east dock). Clear by 300 m+ of every
    /// sea stack, Shrine Isle, the Hush Fortress, the Moralith and the sunken treasures.
    ///
    /// Layout (root-local, +z faces the home island):
    ///  - a craggy basalt islet with surf rocks;
    ///  - a drum-shaped lower tier (r 50 m, floor at 16 m) ringed by an arcade of gothic arches and pilasters,
    ///    with a parapet, braziers, lanterns and treble-clef banners;
    ///  - a grand stair (42 steps) from a sea landing up to the floor, flanked by balustrades and braziers;
    ///  - the organ case (76 x 55 m, roof at 40 m) with blind arcades, swallow banners and an arched gateway under
    ///    a Celtic-knot pediment; inside, a glowing organ console before a wall of silver pipes;
    ///  - ranks of black and steel pipes (up to ~75 m) with mouths, lips and knotwork bands, draped with chains
    ///    and glowing song jars (iron bands, knot straps, padlocks);
    ///  - a central tower with the conductor's balcony, crowned by a gold treble-clef ring.
    /// Walkable stone (floor, stair ramp, landing, balcony) has colliders, so Asa can land and walk up to the gate.
    /// Runtime ambience (storm, lightning, mist, glows, drone, LOD) lives in <see cref="SilentOrgan"/>.
    /// Runs after BuildMoralith.
    /// </summary>
    public static partial class PrototypeSceneBuilder
    {
        /// <summary>The Silent Organ, the Maestro's lair at the edge of the sea.</summary>
        static partial void BuildSilentOrgan(IslandGenerator gen, Transform island, Mats m, GameObject systems);

        private const float SilentOrganBearingDeg = 330f;
        private const float SilentOrganDistance = LayoutOrganDistance; // 980 m from the home island's origin
        private const float SilentOrganFloorY = 16f;
        private const float SilentOrganPlinthR = 50f;
        private const float SilentOrganCaseTop = 40f;
        private const float SilentOrganCaseX = 38f;
        private const float SilentOrganCaseZ0 = -28f;
        private const float SilentOrganCaseZ1 = 27f;
        private const float SilentOrganRecessZ = 14f;
        private const float SilentOrganStairZ0 = 49.5f;
        private const int SilentOrganStairSteps = 42;
        private const float SilentOrganStairRun = 1.1f;
        private const float SilentOrganStairHalf = 7f;
        private const float SilentOrganLandingY = 1.4f;
        private const float SilentOrganLandingZ1 = 108f;
        private const float SilentOrganTowerZ = 2f;
        private const float SilentOrganBalconyY = 79.2f;
        private const float SilentOrganBalconyR = 12.6f;

        private static float SilentOrganRise => (SilentOrganFloorY - SilentOrganLandingY) / SilentOrganStairSteps;
        private static float SilentOrganStairEnd => SilentOrganStairZ0 + SilentOrganStairSteps * SilentOrganStairRun;

        private static readonly Color SilentOrganCStoneA = new Color(0.25f, 0.25f, 0.27f);
        private static readonly Color SilentOrganCStoneB = new Color(0.16f, 0.16f, 0.18f);
        private static readonly Color SilentOrganCStoneTrim = new Color(0.36f, 0.36f, 0.38f);
        private static readonly Color SilentOrganCVoid = new Color(0.03f, 0.03f, 0.04f);
        private static readonly Color SilentOrganCBlack = new Color(0.055f, 0.06f, 0.07f);
        private static readonly Color SilentOrganCSteel = new Color(0.5f, 0.53f, 0.58f);
        private static readonly Color SilentOrganCSilver = new Color(0.8f, 0.82f, 0.86f);
        private static readonly Color SilentOrganCGold = new Color(0.88f, 0.68f, 0.3f);
        private static readonly Color SilentOrganCGoldDark = new Color(0.48f, 0.34f, 0.14f);
        private static readonly Color SilentOrganCIron = new Color(0.17f, 0.16f, 0.16f);
        private static readonly Color SilentOrganCIronRust = new Color(0.28f, 0.21f, 0.16f);
        private static readonly Color SilentOrganCFlame = new Color(1f, 0.55f, 0.2f);

        private sealed class SilentOrganKit
        {
            public Material Stone, Rock, Metal, Gold, Iron, Wood, Cloth, JarGlow, Flame, Lantern, Warm, ClefGlow, Fx, Bolt;
        }

        private sealed class SilentOrganCtx
        {
            public Mats M;
            public SilentOrganKit Kit;
            public System.Random Rng;
            public Transform Root;
            // Big masses (always drawn) and small detail (hidden beyond the LOD distance).
            public readonly B Stone = new B(), Rock = new B(), Metal = new B(), Gold = new B(), Warm = new B();
            public readonly B DIron = new B(), DGold = new B(), DStone = new B(), DMetal = new B(), DWood = new B();
            // Collision only.
            public readonly B Walk = new B(), Block = new B();
            public readonly List<(Vector3 top, float len)> Tops = new List<(Vector3, float)>();
            public readonly List<SilentOrgan.Jar> Jars = new List<SilentOrgan.Jar>();
            public readonly List<SilentOrgan.Flame> Flames = new List<SilentOrgan.Flame>();
            public readonly List<SilentOrgan.Banner> Banners = new List<SilentOrgan.Banner>();
            public readonly List<Renderer> Detail = new List<Renderer>();
            public Mesh FlameMesh, LanternGlowMesh, JarGlowMesh;
            public int Tris, JarCount;
            public float R(float a, float b) => a + (b - a) * (float)Rng.NextDouble();
        }

        static partial void BuildSilentOrgan(IslandGenerator gen, Transform island, Mats m, GameObject systems)
        {
            var ctx = new SilentOrganCtx { M = m, Rng = new System.Random(7340), Kit = SilentOrganMaterials(m) };
            Vector3 home = island != null ? island.position : Vector3.zero;
            float a = SilentOrganBearingDeg * Mathf.Deg2Rad;
            Vector3 spot = new Vector3(home.x + Mathf.Cos(a) * SilentOrganDistance, 0f, home.z + Mathf.Sin(a) * SilentOrganDistance);

            var root = new GameObject("The Silent Organ").transform;
            root.position = spot;
            Vector3 toHome = home - spot;
            toHome.y = 0f;
            root.rotation = Quaternion.LookRotation(toHome.sqrMagnitude > 1f ? toHome.normalized : Vector3.forward, Vector3.up);
            ctx.Root = root;

            ctx.FlameMesh = SilentOrganSave(ctx, SilentOrganFlameBuilder(), "SilentOrganFlame");
            ctx.LanternGlowMesh = SilentOrganSave(ctx, SilentOrganLanternGlowBuilder(), "SilentOrganLanternGlow");
            ctx.JarGlowMesh = SilentOrganSave(ctx, SilentOrganJarGlowBuilder(), "SilentOrganJarGlow");

            SilentOrganIslet(ctx);
            SilentOrganPlinth(ctx);
            SilentOrganStair(ctx);
            SilentOrganCase(ctx);
            SilentOrganGateway(ctx);
            SilentOrganConsole(ctx, out var consoleLight);
            var clefGlow = SilentOrganTower(ctx);
            SilentOrganPipes(ctx);
            SilentOrganChainsAndJars(ctx);
            SilentOrganBanners(ctx);

            // ---- Meshes
            var kit = ctx.Kit;
            var rockT = SilentOrganEmit(ctx, "Islet Rock", ctx.Rock, kit.Rock, false);
            SilentOrganEmit(ctx, "Masonry", ctx.Stone, kit.Stone, false);
            SilentOrganEmit(ctx, "Organ Pipes", ctx.Metal, kit.Metal, false);
            SilentOrganEmit(ctx, "Gold and Knotwork", ctx.Gold, kit.Gold, false);
            var warm = SilentOrganEmit(ctx, "Warm Windows", ctx.Warm, kit.Warm, false);
            if (warm != null) warm.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            SilentOrganEmit(ctx, "Detail Iron (chains, railings, jars)", ctx.DIron, kit.Iron, true);
            SilentOrganEmit(ctx, "Detail Gold", ctx.DGold, kit.Gold, true);
            SilentOrganEmit(ctx, "Detail Stone", ctx.DStone, kit.Stone, true);
            SilentOrganEmit(ctx, "Detail Pipes", ctx.DMetal, kit.Metal, true);
            SilentOrganEmit(ctx, "Organ Console", ctx.DWood, kit.Wood, true);

            // ---- Colliders: the islet (the boat bumps it), walkable stone and blocking walls.
            if (rockT != null) rockT.gameObject.AddComponent<MeshCollider>().sharedMesh = rockT.GetComponent<MeshFilter>().sharedMesh;
            SilentOrganCollider(ctx, "Walkable Stone (collider)", ctx.Walk);
            SilentOrganCollider(ctx, "Walls (collider)", ctx.Block);
            var landing = new GameObject("Sea Landing (collider)");
            landing.transform.SetParent(root, false);
            float lz0 = SilentOrganStairEnd, lz1 = SilentOrganLandingZ1;
            landing.transform.localPosition = new Vector3(0f, (SilentOrganLandingY - 4f) * 0.5f, (lz0 + lz1) * 0.5f);
            landing.isStatic = true;
            landing.AddComponent<BoxCollider>().size = new Vector3(20f, SilentOrganLandingY + 4f, lz1 - lz0);

            // ---- Anchors and lights
            var entrance = SilentOrganAnchor(root, "Entrance (sea landing)", new Vector3(0f, SilentOrganLandingY + 0.05f, lz1 - 6f));
            var consoleA = SilentOrganAnchor(root, "Console Position", new Vector3(0f, SilentOrganFloorY + 0.05f, 25.5f));
            var conductor = SilentOrganAnchor(root, "Conductor Platform", new Vector3(0f, SilentOrganBalconyY + 0.05f, SilentOrganTowerZ));
            var storm = SilentOrganAnchor(root, "Storm Centre", new Vector3(0f, 135f, 0f));
            var boltLightGo = new GameObject("Lightning Light");
            boltLightGo.transform.SetParent(root, false);
            boltLightGo.transform.localPosition = new Vector3(0f, 70f, 60f);
            var boltLight = boltLightGo.AddComponent<Light>();
            boltLight.type = LightType.Point;
            boltLight.color = new Color(0.72f, 0.8f, 1f);
            boltLight.range = 320f;
            boltLight.intensity = 0f;
            boltLight.shadows = LightShadows.None;
            boltLight.enabled = false;

            // ---- Mist vents: the tallest pipe tops.
            ctx.Tops.Sort((x, y) => y.len.CompareTo(x.len));
            var tops = new List<Transform>();
            var ventRoot = new GameObject("Pipe Vents").transform;
            ventRoot.SetParent(root, false);
            for (int i = 0; i < ctx.Tops.Count && tops.Count < 18; i++)
            {
                var vt = new GameObject("Vent " + tops.Count).transform;
                vt.SetParent(ventRoot, false);
                vt.localPosition = ctx.Tops[i].top + Vector3.up * 0.6f;
                tops.Add(vt);
            }

            var so = root.gameObject.AddComponent<SilentOrgan>();
            so.entrance = entrance;
            so.console = consoleA;
            so.conductorPlatform = conductor;
            so.stormCentre = storm;
            so.pipeTops = tops.ToArray();
            so.jars = ctx.Jars.ToArray();
            so.flames = ctx.Flames.ToArray();
            so.banners = ctx.Banners.ToArray();
            so.clefGlow = clefGlow;
            so.consoleLight = consoleLight;
            so.lightningLight = boltLight;
            so.detail = ctx.Detail.ToArray();
            so.fxMaterial = kit.Fx;
            so.boltMaterial = kit.Bolt;
            EditorUtility.SetDirty(so);

            Debug.Log($"[God's Rhythm] The Silent Organ stands at ({spot.x:0}, {spot.z:0}): {ctx.Tris} triangles, {ctx.Tops.Count} pipes, " +
                      $"{ctx.Jars.Count} song jars, {ctx.Flames.Count} flames, {ctx.Banners.Count} banners.");
        }

        // =====================================================================
        // Materials
        // =====================================================================

        private static SilentOrganKit SilentOrganMaterials(Mats m)
        {
            var k = new SilentOrganKit();

            k.Stone = Mats.Toon("SilentOrganStone", Color.white, vertexColor: true, outline: false);
            Mats.SetColor(k.Stone, "_ShadeColor", new Color(0.5f, 0.52f, 0.66f));
            Mats.SetFloat(k.Stone, "_AmbientStrength", 0.3f);
            Mats.SetFloat(k.Stone, "_BandSoftness", 0.12f);
            Mats.SetFloat(k.Stone, "_RimStrength", 0.12f);
            Mats.SetFloat(k.Stone, "_SkyRim", 0.25f);
            Mats.SetFloat(k.Stone, "_ShadingStyle", 0.6f);
            Mats.SetFloat(k.Stone, "_CavityAO", 0.5f);
            Mats.SetFloat(k.Stone, "_MossAmount", 0.18f);
            Mats.SetColor(k.Stone, "_MossColor", new Color(0.22f, 0.3f, 0.13f));
            Mats.SetFloat(k.Stone, "_MossThreshold", 0.78f);
            Mats.Paint(k.Stone, 0.12f, 0.35f);

            k.Rock = Mats.Make("SilentOrganRock", "GodsRhythm/Toon", "Universal Render Pipeline/Lit", Color.white);
            k.Rock.CopyPropertiesFromMaterial(m.RockMat);
            Mats.SetFloat(k.Rock, "_OutlineEnabled", 0f);
            Mats.SetColor(k.Rock, "_ShadeColor", new Color(0.46f, 0.48f, 0.6f));
            Mats.SetFloat(k.Rock, "_AmbientStrength", 0.28f);
            Mats.SetFloat(k.Rock, "_BandSoftness", 0.1f);
            Mats.SetFloat(k.Rock, "_ShadingStyle", 0.6f);
            Mats.SetFloat(k.Rock, "_Caustics", 0f);
            Mats.Paint(k.Rock, 0.08f, 0.1f);
            Mats.SetFloat(k.Rock, "_Strata", 1f);
            Mats.SetFloat(k.Rock, "_StrataHeight", 1.6f);
            Mats.SetFloat(k.Rock, "_StrataWarp", 1.1f);
            Mats.SetColor(k.Rock, "_StrataColorA", new Color(0.86f, 0.85f, 0.88f));
            Mats.SetColor(k.Rock, "_StrataColorB", new Color(0.45f, 0.45f, 0.5f));
            Mats.SetFloat(k.Rock, "_CrackStrength", 0.8f);
            Mats.SetFloat(k.Rock, "_CrackScale", 0.25f);
            Mats.SetFloat(k.Rock, "_CavityStrength", 0.7f);
            Mats.SetColor(k.Rock, "_MossColor", new Color(0.22f, 0.3f, 0.12f));
            Mats.SetFloat(k.Rock, "_MossAmount", 0.45f);
            Mats.SetFloat(k.Rock, "_MossThreshold", 0.66f);
            EditorUtility.SetDirty(k.Rock);

            k.Metal = Mats.Toon("SilentOrganPipeMetal", Color.white, vertexColor: true, outline: false);
            Mats.SetColor(k.Metal, "_ShadeColor", new Color(0.45f, 0.47f, 0.6f));
            Mats.SetFloat(k.Metal, "_ShadingStyle", 0.65f);
            Mats.SetFloat(k.Metal, "_Smoothness", 0.62f);
            Mats.SetFloat(k.Metal, "_Specular", 1.3f);
            Mats.SetColor(k.Metal, "_SpecColor", new Color(0.75f, 0.8f, 0.88f));
            Mats.SetFloat(k.Metal, "_SpecSize", 0.05f);
            Mats.SetFloat(k.Metal, "_RimStrength", 0.35f);
            Mats.SetColor(k.Metal, "_RimColor", new Color(0.7f, 0.78f, 0.95f));
            Mats.SetFloat(k.Metal, "_AmbientStrength", 0.3f);

            k.Gold = Mats.Toon("SilentOrganGold", Color.white, vertexColor: true, outline: false);
            Mats.SetColor(k.Gold, "_ShadeColor", new Color(0.56f, 0.48f, 0.5f));
            Mats.SetFloat(k.Gold, "_ShadingStyle", 0.6f);
            Mats.SetFloat(k.Gold, "_Smoothness", 0.55f);
            Mats.SetFloat(k.Gold, "_Specular", 1.4f);
            Mats.SetColor(k.Gold, "_SpecColor", new Color(1f, 0.88f, 0.6f));
            Mats.SetFloat(k.Gold, "_SpecSize", 0.06f);
            Mats.SetFloat(k.Gold, "_RimStrength", 0.3f);

            k.Iron = Mats.Toon("SilentOrganIron", Color.white, vertexColor: true);
            Mats.SetColor(k.Iron, "_ShadeColor", new Color(0.5f, 0.5f, 0.62f));
            Mats.SetColor(k.Iron, "_OutlineColor", new Color(0.03f, 0.03f, 0.04f));
            Mats.SetFloat(k.Iron, "_OutlineWidth", 0.7f);
            Mats.SetFloat(k.Iron, "_ShadingStyle", 0.55f);
            Mats.SetFloat(k.Iron, "_Smoothness", 0.4f);
            Mats.SetColor(k.Iron, "_SpecColor", new Color(0.5f, 0.5f, 0.55f));
            Mats.SetFloat(k.Iron, "_SpecSize", 0.05f);

            k.Wood = Mats.Toon("SilentOrganConsoleWood", Color.white, vertexColor: true);
            Mats.SetColor(k.Wood, "_ShadeColor", new Color(0.55f, 0.46f, 0.5f));
            Mats.SetFloat(k.Wood, "_OutlineWidth", 0.8f);
            Mats.SetFloat(k.Wood, "_ShadingStyle", 0.5f);
            Mats.Paint(k.Wood, 0.1f, 1.2f);

            // Banners: vertex alpha is the sway weight (0 at the hanging bar, 1 at the hem).
            k.Cloth = Mats.Toon("SilentOrganBannerCloth", Color.white, vertexColor: true, outline: false);
            Mats.SetColor(k.Cloth, "_ShadeColor", new Color(0.6f, 0.6f, 0.74f));
            Mats.SetFloat(k.Cloth, "_BandSoftness", 0.2f);
            Mats.SetFloat(k.Cloth, "_AmbientStrength", 0.3f);
            Mats.SetFloat(k.Cloth, "_WindAmount", 0.35f);
            Mats.SetFloat(k.Cloth, "_WindSpeed", 2.2f);

            // Glows (the runtime sets _Color per renderer; these defaults show in the editor).
            k.JarGlow = SilentOrganGlowMaterial("SilentOrganJarGlow", new Color(1f, 0.8f, 0.4f) * 1.6f, 0.15f, 2.5f, 1.2f);
            k.Flame = SilentOrganGlowMaterial("SilentOrganFlame", SilentOrganCFlame * 2.4f, 0.25f, 9f, 0.6f);
            k.Lantern = SilentOrganGlowMaterial("SilentOrganLanternGlow", new Color(1f, 0.72f, 0.38f) * 2f, 0.12f, 6f, 0.5f);
            k.Warm = SilentOrganGlowMaterial("SilentOrganWarmWindow", new Color(1f, 0.62f, 0.28f) * 1.5f, 0.06f, 1.5f, 0f);
            k.ClefGlow = SilentOrganGlowMaterial("SilentOrganClefGlow", new Color(1f, 0.78f, 0.35f) * 2f, 0.1f, 2f, 0.8f);
            k.Bolt = SilentOrganGlowMaterial("SilentOrganBolt", new Color(0.75f, 0.85f, 1f) * 6f, 0f, 0f, 0f);
            Mats.SetFloat(k.Bolt, "_Cull", 0f);
            k.Fx = SilentOrganAlphaMaterial("SilentOrganFx", 3010);
            return k;
        }

        private static Material SilentOrganGlowMaterial(string name, Color c, float pulse, float speed, float fresnel)
        {
            var mat = Mats.Make(name, "GodsRhythm/HelixGlow", "Universal Render Pipeline/Unlit", c);
            Mats.SetFloat(mat, "_Intensity", 1f);
            Mats.SetFloat(mat, "_PulseAmount", pulse);
            Mats.SetFloat(mat, "_PulseSpeed", speed);
            Mats.SetFloat(mat, "_FresnelStrength", fresnel);
            Mats.SetColor(mat, "_FresnelColor", Color.Lerp(c, Color.white, 0.4f));
            EditorUtility.SetDirty(mat);
            return mat;
        }

        /// <summary>Alpha-blended, vertex-coloured URP particle material drawn after the ocean.</summary>
        private static Material SilentOrganAlphaMaterial(string name, int queue)
        {
            var mat = Mats.Make(name, "Universal Render Pipeline/Particles/Unlit", "Universal Render Pipeline/Unlit", Color.white);
            Mats.SetFloat(mat, "_Surface", 1f);
            Mats.SetFloat(mat, "_Blend", 0f);
            Mats.SetFloat(mat, "_ColorMode", 0f);
            Mats.SetFloat(mat, "_SrcBlend", (float)BlendMode.SrcAlpha);
            Mats.SetFloat(mat, "_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            Mats.SetFloat(mat, "_SrcBlendAlpha", (float)BlendMode.One);
            Mats.SetFloat(mat, "_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
            Mats.SetFloat(mat, "_ZWrite", 0f);
            Mats.SetFloat(mat, "_Cull", 0f);
            Mats.SetFloat(mat, "_SoftParticlesEnabled", 0f);
            mat.SetOverrideTag("RenderType", "Transparent");
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            mat.DisableKeyword("_ALPHAMODULATE_ON");
            mat.DisableKeyword("_ALPHATEST_ON");
            mat.renderQueue = queue;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        // =====================================================================
        // Output helpers
        // =====================================================================

        private static Mesh SilentOrganSave(SilentOrganCtx ctx, B b, string name)
        {
            var mesh = b.ToMesh(name);
            ctx.Tris += b.T.Count / 3;
            return SaveMesh(mesh, name);
        }

        private static Transform SilentOrganEmit(SilentOrganCtx ctx, string name, B b, Material mat, bool detail)
        {
            if (b.V.Count == 0) return null;
            var mesh = SilentOrganSave(ctx, b, "SilentOrgan" + name.Split(' ')[0] + name.Length);
            var t = MeshObj(name, ctx.Root, mesh, mat, Vector3.zero, Quaternion.identity, Vector3.one, isStatic: true);
            if (detail) ctx.Detail.Add(t.GetComponent<MeshRenderer>());
            return t;
        }

        private static void SilentOrganCollider(SilentOrganCtx ctx, string name, B b)
        {
            if (b.V.Count == 0) return;
            var mesh = b.ToMesh("SilentOrganCollider" + name.Length);
            SaveMesh(mesh, "SilentOrganCollider");
            var go = new GameObject(name);
            go.transform.SetParent(ctx.Root, false);
            go.isStatic = true;
            go.AddComponent<MeshCollider>().sharedMesh = mesh;
        }

        private static Transform SilentOrganAnchor(Transform root, string name, Vector3 local)
        {
            var t = new GameObject(name).transform;
            t.SetParent(root, false);
            t.localPosition = local;
            return t;
        }

        private static Transform SilentOrganGlowObj(SilentOrganCtx ctx, string name, Mesh mesh, Material mat, Vector3 pos, Quaternion rot, Vector3 scale)
        {
            var t = MeshObj(name, ctx.Root, mesh, mat, pos, rot, scale, isStatic: false);
            var r = t.GetComponent<MeshRenderer>();
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            return t;
        }

        private static Light SilentOrganLight(SilentOrganCtx ctx, string name, Vector3 local, Color c, float range, float intensity)
        {
            var go = new GameObject(name);
            go.transform.SetParent(ctx.Root, false);
            go.transform.localPosition = local;
            var l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = c;
            l.range = range;
            l.intensity = intensity;
            l.shadows = LightShadows.None;
            return l;
        }

        // =====================================================================
        // Geometry helpers (all in root-local space)
        // =====================================================================

        private static Vector3 SilentOrganSafe(Vector3 v, Vector3 fallback)
        {
            float m = v.sqrMagnitude;
            if (m > 1e-12f && !float.IsNaN(m) && !float.IsInfinity(m)) return v / Mathf.Sqrt(m);
            float f = fallback.sqrMagnitude;
            if (f > 1e-12f && !float.IsNaN(f) && !float.IsInfinity(f)) return fallback / Mathf.Sqrt(f);
            return Vector3.up;
        }

        /// <summary>Horizontal direction at angle th, measured from +z towards +x.</summary>
        private static Vector3 SilentOrganDir(float th) => new Vector3(Mathf.Sin(th), 0f, Mathf.Cos(th));

        /// <summary>A quad with per-vertex normals; the winding follows the normals (front faces them).</summary>
        private static void SilentOrganQuad(B b, Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3,
            Vector3 n0, Vector3 n1, Vector3 n2, Vector3 n3, Color c0, Color c1, Color c2, Color c3)
        {
            Vector3 face = Vector3.Cross(p1 - p0, p2 - p0) + Vector3.Cross(p2 - p0, p3 - p0);
            if (face.sqrMagnitude < 1e-16f) return;
            Vector3 hint = n0 + n1 + n2 + n3;
            bool flip = hint.sqrMagnitude > 1e-12f && Vector3.Dot(face, hint) < 0f;
            Vector3 fb = SilentOrganSafe(flip ? -face : face, Vector3.up);
            int i = b.Add(p0, SilentOrganSafe(n0, fb), c0);
            b.Add(p1, SilentOrganSafe(n1, fb), c1);
            b.Add(p2, SilentOrganSafe(n2, fb), c2);
            b.Add(p3, SilentOrganSafe(n3, fb), c3);
            if (!flip) { b.Tri(i, i + 1, i + 2); b.Tri(i, i + 2, i + 3); }
            else { b.Tri(i, i + 2, i + 1); b.Tri(i, i + 3, i + 2); }
        }

        /// <summary>A flat quad facing <paramref name="outward"/>.</summary>
        private static void SilentOrganFace(B b, Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, Vector3 outward, Color c)
        {
            Vector3 face = Vector3.Cross(p1 - p0, p2 - p0) + Vector3.Cross(p2 - p0, p3 - p0);
            if (face.sqrMagnitude < 1e-16f) return;
            Vector3 n = face.normalized;
            if (Vector3.Dot(n, outward) < 0f) n = -n;
            SilentOrganQuad(b, p0, p1, p2, p3, n, n, n, n, c, c, c, c);
        }

        private static void SilentOrganTri(B b, Vector3 p0, Vector3 p1, Vector3 p2, Vector3 outward, Color c)
        {
            Vector3 n = Vector3.Cross(p1 - p0, p2 - p0);
            if (n.sqrMagnitude < 1e-16f) return;
            if (Vector3.Dot(n, outward) < 0f) { var t = p1; p1 = p2; p2 = t; n = -n; }
            n.Normalize();
            int i = b.Add(p0, n, c);
            b.Add(p1, n, c);
            b.Add(p2, n, c);
            b.Tri(i, i + 1, i + 2);
        }

        private static void SilentOrganBox(B b, Vector3 centre, Vector3 size, Quaternion rot, Color top, Color bottom)
        {
            b.Append(PM.Box(size, top, bottom), Matrix4x4.TRS(centre, rot, Vector3.one), Color.white);
        }

        /// <summary>
        /// A surface of revolution about the vertical axis through <paramref name="centre"/>. Each profile segment
        /// (r, y) -> (r', y') is its own band with a flat profile normal (crisp mouldings), smooth around. List the
        /// profile bottom to top round the outside; cols holds one colour per segment (the last one repeats).
        /// </summary>
        private static void SilentOrganLathe(B b, Vector3 centre, Vector2[] prof, Color[] cols, int sides,
            System.Func<float, float, Color, Color> tint = null)
        {
            for (int s = 0; s < prof.Length - 1; s++)
            {
                Vector2 a = prof[s], c = prof[s + 1];
                Vector2 t = c - a;
                if (t.sqrMagnitude < 1e-10f || (a.x < 1e-5f && c.x < 1e-5f)) continue;
                Vector2 n2 = new Vector2(t.y, -t.x).normalized;
                Color col = cols[Mathf.Min(s, cols.Length - 1)];
                for (int k = 0; k < sides; k++)
                {
                    float u0 = k / (float)sides * Mathf.PI * 2f, u1 = (k + 1) / (float)sides * Mathf.PI * 2f;
                    Vector3 d0 = SilentOrganDir(u0), d1 = SilentOrganDir(u1);
                    Vector3 p00 = centre + d0 * a.x + Vector3.up * a.y, p01 = centre + d1 * a.x + Vector3.up * a.y;
                    Vector3 p11 = centre + d1 * c.x + Vector3.up * c.y, p10 = centre + d0 * c.x + Vector3.up * c.y;
                    Vector3 nn0 = d0 * n2.x + Vector3.up * n2.y, nn1 = d1 * n2.x + Vector3.up * n2.y;
                    Color c00 = tint != null ? tint(u0, a.y, col) : col, c01 = tint != null ? tint(u1, a.y, col) : col;
                    Color c11 = tint != null ? tint(u1, c.y, col) : col, c10 = tint != null ? tint(u0, c.y, col) : col;
                    SilentOrganQuad(b, p00, p01, p11, p10, nn0, nn1, nn1, nn0, c00, c01, c11, c10);
                }
            }
        }

        private static Vector2 SilentOrganV2(float x, float y) => new Vector2(x, y);

        /// <summary>A round tube along a polyline (parallel-transported frames), radius r0 to r1.</summary>
        private static void SilentOrganTube(B b, IList<Vector3> pts, float r0, float r1, int sides, Color col)
        {
            int n = pts.Count;
            if (n < 2) return;
            var ring = new Vector3[n * sides];
            var nrm = new Vector3[n * sides];
            Vector3 prev = Vector3.zero;
            for (int i = 0; i < n; i++)
            {
                Vector3 t = SilentOrganSafe(pts[Mathf.Min(i + 1, n - 1)] - pts[Mathf.Max(i - 1, 0)], Vector3.up);
                Vector3 nn = i == 0 ? Vector3.Cross(t, Mathf.Abs(t.y) < 0.9f ? Vector3.up : Vector3.right) : prev - t * Vector3.Dot(prev, t);
                nn = SilentOrganSafe(nn, Vector3.Cross(t, Vector3.forward));
                if (Mathf.Abs(Vector3.Dot(nn, t)) > 0.9f) nn = SilentOrganSafe(Vector3.Cross(t, Vector3.right), Vector3.up);
                prev = nn;
                Vector3 bn = SilentOrganSafe(Vector3.Cross(t, nn), Vector3.up);
                float r = Mathf.Lerp(r0, r1, i / (n - 1f));
                for (int k = 0; k < sides; k++)
                {
                    float ang = k / (float)sides * Mathf.PI * 2f;
                    Vector3 d = nn * Mathf.Cos(ang) + bn * Mathf.Sin(ang);
                    ring[i * sides + k] = pts[i] + d * r;
                    nrm[i * sides + k] = d;
                }
            }
            for (int i = 0; i < n - 1; i++)
                for (int k = 0; k < sides; k++)
                {
                    int k1 = (k + 1) % sides;
                    int a0 = i * sides + k, a1 = i * sides + k1, b1 = (i + 1) * sides + k1, b0 = (i + 1) * sides + k;
                    SilentOrganQuad(b, ring[a0], ring[a1], ring[b1], ring[b0], nrm[a0], nrm[a1], nrm[b1], nrm[b0], col, col, col, col);
                }
        }

        private static List<Vector3> SilentOrganCircle(Vector3 c, Vector3 ax1, Vector3 ax2, float r, int n, float a0 = 0f, float a1 = Mathf.PI * 2f)
        {
            var pts = new List<Vector3>(n + 1);
            for (int i = 0; i <= n; i++)
            {
                float u = Mathf.Lerp(a0, a1, i / (float)n);
                pts.Add(c + (ax1 * Mathf.Cos(u) + ax2 * Mathf.Sin(u)) * r);
            }
            return pts;
        }

        /// <summary>One elongated chain link (a torus) centred at c, long along t, lying in the plane of t and side.</summary>
        private static void SilentOrganLink(B b, Vector3 c, Vector3 t, Vector3 side, float halfLen, float halfWid, float wire, Color col)
        {
            const int S = 10, W = 5;
            Vector3 pn = SilentOrganSafe(Vector3.Cross(t, side), Vector3.up);
            var ring = new Vector3[S * W];
            var nr = new Vector3[S * W];
            for (int i = 0; i < S; i++)
            {
                float u = i / (float)S * Mathf.PI * 2f;
                Vector3 q = c + t * (Mathf.Cos(u) * halfLen) + side * (Mathf.Sin(u) * halfWid);
                Vector3 o = SilentOrganSafe(t * (Mathf.Cos(u) / halfLen) + side * (Mathf.Sin(u) / halfWid), t);
                for (int k = 0; k < W; k++)
                {
                    float v = k / (float)W * Mathf.PI * 2f;
                    Vector3 d = o * Mathf.Cos(v) + pn * Mathf.Sin(v);
                    ring[i * W + k] = q + d * wire;
                    nr[i * W + k] = d;
                }
            }
            for (int i = 0; i < S; i++)
                for (int k = 0; k < W; k++)
                {
                    int i1 = (i + 1) % S, k1 = (k + 1) % W;
                    int a0 = i * W + k, a1 = i1 * W + k, b1 = i1 * W + k1, b0 = i * W + k1;
                    SilentOrganQuad(b, ring[a0], ring[a1], ring[b1], ring[b0], nr[a0], nr[a1], nr[b1], nr[b0], col, col, col, col);
                }
        }

        /// <summary>A sagging iron chain of alternating links from a to c; returns the lowest (middle) point.</summary>
        private static Vector3 SilentOrganChain(B b, Vector3 a, Vector3 c, float sag, float link, Color col)
        {
            const int N = 80;
            var P = new Vector3[N];
            var L = new float[N];
            for (int i = 0; i < N; i++)
            {
                float s = i / (N - 1f);
                P[i] = Vector3.Lerp(a, c, s) + Vector3.down * (sag * 4f * s * (1f - s));
                L[i] = i > 0 ? L[i - 1] + Vector3.Distance(P[i], P[i - 1]) : 0f;
            }
            float total = L[N - 1];
            int count = Mathf.Max(2, Mathf.FloorToInt(total / (link * 0.8f)));
            int seg = 0;
            for (int i = 0; i <= count; i++)
            {
                float d = i * total / count;
                while (seg < N - 2 && L[seg + 1] < d) seg++;
                float len = L[seg + 1] - L[seg];
                float u = len > 1e-5f ? Mathf.Clamp01((d - L[seg]) / len) : 0f;
                Vector3 p = Vector3.Lerp(P[seg], P[seg + 1], u);
                Vector3 t = SilentOrganSafe(P[seg + 1] - P[seg], Vector3.right);
                Vector3 s0 = SilentOrganSafe(Vector3.Cross(t, Vector3.up), Vector3.Cross(t, Vector3.forward));
                Vector3 s1 = SilentOrganSafe(Vector3.Cross(t, s0), Vector3.up);
                SilentOrganLink(b, p, t, (i & 1) == 0 ? s0 : s1, link * 0.5f, link * 0.3f, link * 0.085f, (i % 5 == 0) ? col * 1.25f : col);
            }
            return P[N / 2];
        }

        /// <summary>Pointed (gothic) arch outline: right foot, up, over the point, down to the left foot.</summary>
        private static List<Vector2> SilentOrganArchContour(float halfW, float spring, float radius, int steps)
        {
            var pts = new List<Vector2>();
            float cx = halfW - radius;
            float thMax = Mathf.Acos(Mathf.Clamp(-cx / radius, -1f, 1f));
            pts.Add(new Vector2(halfW, 0f));
            for (int i = 0; i <= steps; i++)
            {
                float th = thMax * i / steps;
                pts.Add(new Vector2(cx + radius * Mathf.Cos(th), spring + radius * Mathf.Sin(th)));
            }
            for (int i = steps - 1; i >= 0; i--)
            {
                float th = thMax * i / steps;
                pts.Add(new Vector2(-(cx + radius * Mathf.Cos(th)), spring + radius * Mathf.Sin(th)));
            }
            pts.Add(new Vector2(-halfW, 0f));
            return pts;
        }

        /// <summary>
        /// A gothic arch on a wall: a moulded frame standing out by depth, a dark void (unless open) and, when a
        /// glow builder is given, a warm lit window inset in the void.
        /// </summary>
        private static void SilentOrganArch(B frame, B voidB, B glowB, Vector3 o, Vector3 right, Vector3 up, Vector3 outN,
            float halfW, float spring, float radius, float frameW, float depth, Color frameCol, Color voidCol, bool open)
        {
            var ci = SilentOrganArchContour(halfW, spring, radius, 10);
            var co = SilentOrganArchContour(halfW + frameW, spring, radius + frameW, 10);
            System.Func<Vector2, float, Vector3> P = (v, z) => o + right * v.x + up * v.y + outN * z;
            for (int k = 0; k < ci.Count - 1; k++)
            {
                SilentOrganFace(frame, P(ci[k], depth), P(ci[k + 1], depth), P(co[k + 1], depth), P(co[k], depth), outN, frameCol);
                Vector2 di = ci[k + 1] - ci[k];
                Vector3 inward = -(right * di.y - up * di.x);
                SilentOrganFace(frame, P(ci[k], 0f), P(ci[k + 1], 0f), P(ci[k + 1], depth), P(ci[k], depth), inward, frameCol * 0.78f);
                Vector2 dO = co[k + 1] - co[k];
                Vector3 outward = right * dO.y - up * dO.x;
                SilentOrganFace(frame, P(co[k], 0f), P(co[k + 1], 0f), P(co[k + 1], depth), P(co[k], depth), outward, frameCol * 0.9f);
            }
            if (open) return;
            Vector2 centre = new Vector2(0f, spring * 0.55f);
            if (voidB != null)
                for (int k = 0; k < ci.Count; k++)
                    SilentOrganTri(voidB, P(centre, 0.02f), P(ci[k], 0.02f), P(ci[(k + 1) % ci.Count], 0.02f), outN, voidCol);
            if (glowB != null)
                for (int k = 0; k < ci.Count; k++)
                {
                    Vector2 a = ci[k], c = ci[(k + 1) % ci.Count];
                    Vector2 ga = new Vector2(a.x * 0.72f, a.y * 0.86f + spring * 0.1f), gc = new Vector2(c.x * 0.72f, c.y * 0.86f + spring * 0.1f);
                    SilentOrganTri(glowB, P(centre, 0.05f), P(ga, 0.05f), P(gc, 0.05f), outN, Color.white);
                }
        }

        /// <summary>A curved wall segment between angles a0 and a1 (radians from +z towards +x), with end caps.</summary>
        private static void SilentOrganRingWall(B b, float rIn, float rOut, float y0, float y1, float a0, float a1, int segs, Color c, bool caps)
        {
            Vector3 up = Vector3.up;
            for (int s = 0; s < segs; s++)
            {
                float t0 = Mathf.Lerp(a0, a1, s / (float)segs), t1 = Mathf.Lerp(a0, a1, (s + 1) / (float)segs);
                Vector3 d0 = SilentOrganDir(t0), d1 = SilentOrganDir(t1);
                SilentOrganQuad(b, d0 * rOut + up * y0, d1 * rOut + up * y0, d1 * rOut + up * y1, d0 * rOut + up * y1, d0, d1, d1, d0, c * 0.9f, c * 0.9f, c, c);
                SilentOrganQuad(b, d0 * rIn + up * y0, d1 * rIn + up * y0, d1 * rIn + up * y1, d0 * rIn + up * y1, -d0, -d1, -d1, -d0, c * 0.85f, c * 0.85f, c, c);
                SilentOrganFace(b, d0 * rIn + up * y1, d1 * rIn + up * y1, d1 * rOut + up * y1, d0 * rOut + up * y1, up, c * 1.1f);
            }
            if (!caps) return;
            Vector3 e0 = SilentOrganDir(a0), e1 = SilentOrganDir(a1);
            Vector3 tan0 = new Vector3(Mathf.Cos(a0), 0f, -Mathf.Sin(a0)), tan1 = new Vector3(Mathf.Cos(a1), 0f, -Mathf.Sin(a1));
            SilentOrganFace(b, e0 * rIn + up * y0, e0 * rOut + up * y0, e0 * rOut + up * y1, e0 * rIn + up * y1, -tan0, c);
            SilentOrganFace(b, e1 * rIn + up * y0, e1 * rOut + up * y0, e1 * rOut + up * y1, e1 * rIn + up * y1, tan1, c);
        }

        /// <summary>A patch on a vertical cylinder (axis through axisBase), centred on angle phi, half-width half(t).</summary>
        private static void SilentOrganSurfaceStrip(B b, Vector3 axisBase, float rad, float y0, float y1, float phi,
            System.Func<float, float> half, Color c, int rows, int cols)
        {
            if (y1 <= y0 + 1e-4f) return;
            for (int i = 0; i < rows; i++)
                for (int j = 0; j < cols; j++)
                {
                    float t0 = i / (float)rows, t1 = (i + 1) / (float)rows;
                    float s0 = j / (float)cols * 2f - 1f, s1 = (j + 1) / (float)cols * 2f - 1f;
                    float h0 = half(t0), h1 = half(t1);
                    Vector3 n00 = SilentOrganDir(phi + s0 * h0), n01 = SilentOrganDir(phi + s1 * h0);
                    Vector3 n11 = SilentOrganDir(phi + s1 * h1), n10 = SilentOrganDir(phi + s0 * h1);
                    float ya = Mathf.Lerp(y0, y1, t0), yb = Mathf.Lerp(y0, y1, t1);
                    SilentOrganQuad(b,
                        axisBase + n00 * rad + Vector3.up * ya, axisBase + n01 * rad + Vector3.up * ya,
                        axisBase + n11 * rad + Vector3.up * yb, axisBase + n10 * rad + Vector3.up * yb,
                        n00, n01, n11, n10, c, c, c, c);
                }
        }

        private static float SilentOrganSegDist(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a;
            float l2 = ab.sqrMagnitude;
            float t = l2 > 1e-10f ? Mathf.Clamp01(Vector2.Dot(p - a, ab) / l2) : 0f;
            return (p - (a + ab * t)).magnitude;
        }

        private static float SilentOrganPolyDist(Vector2 p, IList<Vector2> pts)
        {
            float best = float.MaxValue;
            for (int i = 0; i < pts.Count - 1; i++) best = Mathf.Min(best, SilentOrganSegDist(p, pts[i], pts[i + 1]));
            return best;
        }

        private static List<Vector2> SilentOrganSpline(Vector2[] ctrl, int perSeg)
        {
            var o = new List<Vector2>();
            int n = ctrl.Length;
            for (int i = 0; i < n - 1; i++)
            {
                Vector2 p0 = ctrl[Mathf.Max(i - 1, 0)], p1 = ctrl[i], p2 = ctrl[i + 1], p3 = ctrl[Mathf.Min(i + 2, n - 1)];
                for (int k = 0; k < perSeg; k++)
                {
                    float t = k / (float)perSeg, t2 = t * t, t3 = t2 * t;
                    o.Add(0.5f * (2f * p1 + (-p0 + p2) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 + (-p0 + 3f * p1 - 3f * p2 + p3) * t3));
                }
            }
            o.Add(ctrl[n - 1]);
            return o;
        }

        /// <summary>A treble clef as a smooth stroke, about 1.3 units tall, centred near the origin.</summary>
        private static List<Vector2> SilentOrganClefStroke()
        {
            var ctrl = new[]
            {
                SilentOrganV2(-0.13f, -0.45f), SilentOrganV2(-0.06f, -0.53f), SilentOrganV2(0.03f, -0.5f), SilentOrganV2(0.06f, -0.38f), SilentOrganV2(0.04f, -0.1f),
                SilentOrganV2(0.02f, 0.2f), SilentOrganV2(0.03f, 0.45f), SilentOrganV2(0.09f, 0.62f), SilentOrganV2(0.07f, 0.75f), SilentOrganV2(-0.01f, 0.73f),
                SilentOrganV2(-0.06f, 0.6f), SilentOrganV2(-0.04f, 0.42f), SilentOrganV2(-0.13f, 0.25f), SilentOrganV2(-0.21f, 0.07f), SilentOrganV2(-0.2f, -0.1f),
                SilentOrganV2(-0.1f, -0.2f), SilentOrganV2(0.05f, -0.2f), SilentOrganV2(0.15f, -0.1f), SilentOrganV2(0.15f, 0.03f), SilentOrganV2(0.05f, 0.1f),
                SilentOrganV2(-0.05f, 0.06f), SilentOrganV2(-0.07f, -0.03f), SilentOrganV2(-0.02f, -0.09f),
            };
            return SilentOrganSpline(ctrl, 8);
        }

        // =====================================================================
        // Unit meshes for the animated glows
        // =====================================================================

        private static B SilentOrganFlameBuilder()
        {
            var b = new B();
            SilentOrganLathe(b, Vector3.zero, new[] { SilentOrganV2(0f, 0f), SilentOrganV2(0.35f, 0.08f), SilentOrganV2(0.5f, 0.32f), SilentOrganV2(0.44f, 0.65f), SilentOrganV2(0.24f, 1.0f), SilentOrganV2(0.08f, 1.28f), SilentOrganV2(0f, 1.4f) },
                new[] { Color.white }, 10);
            return b;
        }

        private static B SilentOrganLanternGlowBuilder()
        {
            var b = new B();
            SilentOrganLathe(b, Vector3.zero, new[] { SilentOrganV2(0f, 0f), SilentOrganV2(0.22f, 0.06f), SilentOrganV2(0.3f, 0.3f), SilentOrganV2(0.27f, 0.62f), SilentOrganV2(0.14f, 0.85f), SilentOrganV2(0f, 0.9f) },
                new[] { Color.white }, 10);
            return b;
        }

        private static B SilentOrganJarGlowBuilder()
        {
            var b = new B();
            SilentOrganLathe(b, Vector3.zero, new[] { SilentOrganV2(0f, 0.4f), SilentOrganV2(1.05f, 0.42f), SilentOrganV2(1.3f, 0.75f), SilentOrganV2(1.34f, 1.6f), SilentOrganV2(1.3f, 2.55f), SilentOrganV2(1.12f, 2.92f), SilentOrganV2(0f, 2.95f) },
                new[] { Color.white }, 20);
            return b;
        }

        // =====================================================================
        // Islet
        // =====================================================================

        /// <summary>Height of the stair ramp at local z (passes through the middle of every tread).</summary>
        private static float SilentOrganStairLine(float z)
        {
            float rise = SilentOrganRise, run = SilentOrganStairRun;
            if (z <= SilentOrganStairZ0 + run * 0.5f) return SilentOrganFloorY;
            float y = SilentOrganFloorY - (z - SilentOrganStairZ0 - run * 0.5f) / run * rise;
            return Mathf.Max(SilentOrganLandingY, y);
        }

        private static float SilentOrganIsletH(float x, float z)
        {
            float r = Mathf.Sqrt(x * x + z * z);
            float h = Mathf.Lerp(4.5f, -7f, Mathf.SmoothStep(0f, 1f, (r - 52f) / 46f));
            float n1 = Mathf.PerlinNoise(x * 0.035f + 31.7f, z * 0.035f + 12.3f);
            float n2 = Mathf.PerlinNoise(x * 0.11f + 5.1f, z * 0.11f + 77.9f);
            float crag = (n1 - 0.45f) * 9f + (n2 - 0.5f) * 3.5f;
            float band = Mathf.Clamp01((r - 46f) / 8f) * Mathf.Clamp01((106f - r) / 20f);
            h += crag * band;
            if (z > 40f)
            {
                // Keep the stair corridor and the sea landing clear of rock.
                float clear = Mathf.Clamp01((14f - Mathf.Abs(x)) / 5f);
                float limit = z > SilentOrganStairEnd ? -2.5f : SilentOrganStairLine(z) - 2f;
                h = Mathf.Lerp(h, Mathf.Min(h, limit), clear);
            }
            return h;
        }

        private static Color SilentOrganRockColour(float x, float y, float z, Vector3 n)
        {
            float nz = Mathf.PerlinNoise(x * 0.07f + 3.3f, z * 0.07f + 8.8f);
            Color c = Color.Lerp(new Color(0.12f, 0.12f, 0.14f), new Color(0.24f, 0.23f, 0.24f), nz);
            float moss = Mathf.Clamp01((n.y - 0.78f) / 0.15f) * Mathf.Clamp01((y - 1.2f) / 1.5f) * Mathf.Clamp01(Mathf.PerlinNoise(x * 0.12f, z * 0.12f + 40f) * 1.6f - 0.3f);
            c = Color.Lerp(c, new Color(0.2f, 0.27f, 0.11f), moss * 0.85f);
            if (y < 0.9f) c = Color.Lerp(c * 0.6f, new Color(0.07f, 0.09f, 0.1f), Mathf.Clamp01((0.9f - y) / 1.5f) * 0.5f);
            if (y < -1.5f) c = Color.Lerp(c, new Color(0.1f, 0.15f, 0.16f), 0.6f);
            return c;
        }

        private static void SilentOrganIslet(SilentOrganCtx ctx)
        {
            var radii = new List<float> { 0f, 12f, 24f, 34f, 42f };
            for (float r = 46f; r <= 108f; r += 2f) radii.Add(r);
            const int A = 120;
            int R = radii.Count;
            var P = new Vector3[R * A];
            var N = new Vector3[R * A];
            var C = new Color[R * A];
            const float e = 0.5f;
            for (int j = 0; j < R; j++)
                for (int k = 0; k < A; k++)
                {
                    float th = k / (float)A * Mathf.PI * 2f;
                    float x = Mathf.Sin(th) * radii[j], z = Mathf.Cos(th) * radii[j];
                    float h = SilentOrganIsletH(x, z);
                    Vector3 n = new Vector3(-(SilentOrganIsletH(x + e, z) - SilentOrganIsletH(x - e, z)), 2f * e,
                                            -(SilentOrganIsletH(x, z + e) - SilentOrganIsletH(x, z - e)));
                    n = SilentOrganSafe(n, Vector3.up);
                    P[j * A + k] = new Vector3(x, h, z);
                    N[j * A + k] = n;
                    C[j * A + k] = SilentOrganRockColour(x, h, z, n);
                }
            for (int j = 0; j < R - 1; j++)
                for (int k = 0; k < A; k++)
                {
                    int k1 = (k + 1) % A;
                    int a0 = j * A + k, a1 = j * A + k1, b1 = (j + 1) * A + k1, b0 = (j + 1) * A + k;
                    SilentOrganQuad(ctx.Rock, P[a0], P[a1], P[b1], P[b0], N[a0], N[a1], N[b1], N[b0], C[a0], C[a1], C[b1], C[b0]);
                }

            // Surf rocks round the waterline and big crags against the drum (clear of the stair).
            Color light = new Color(0.27f, 0.26f, 0.27f), dark = new Color(0.1f, 0.1f, 0.12f);
            for (int i = 0; i < 44; i++)
            {
                bool crag = i < 12;
                float th = ctx.R(0f, Mathf.PI * 2f);
                float r = crag ? ctx.R(54f, 64f) : ctx.R(70f, 104f);
                float x = Mathf.Sin(th) * r, z = Mathf.Cos(th) * r;
                if (z > 30f && Mathf.Abs(x) < (crag ? 19f : 16f)) continue;
                Vector3 s = crag ? new Vector3(ctx.R(6f, 11f), ctx.R(6f, 12f), ctx.R(6f, 11f)) : new Vector3(ctx.R(3f, 8f), ctx.R(2.5f, 7f), ctx.R(3f, 8f));
                float y = SilentOrganIsletH(x, z) - s.y * 0.15f;
                var rock = PM.Rock(ctx.R(0f, 100f), light, dark, 0.38f);
                ctx.Rock.Append(rock, Matrix4x4.TRS(new Vector3(x, y, z), Quaternion.Euler(ctx.R(-10f, 10f), ctx.R(0f, 360f), ctx.R(-10f, 10f)), s), Color.white);
            }
        }

        // =====================================================================
        // Lower tier: the arcaded drum, parapet, floor
        // =====================================================================

        private static void SilentOrganPlinth(SilentOrganCtx ctx)
        {
            float top = SilentOrganFloorY;
            Color knotA = new Color(0.42f, 0.34f, 0.2f), knotB = new Color(0.2f, 0.18f, 0.16f);
            System.Func<float, float, Color, Color> knot = (th, yy, c) =>
                (yy > 14.85f && yy < 15.55f) ? (Mathf.Repeat(th / (Mathf.PI * 2f) * 96f + 0.5f + (yy > 15.2f ? 1f : 0f), 2f) < 1f ? knotA : knotB) : c;
            var drum = new[]
            {
                SilentOrganV2(53.5f, -4f), SilentOrganV2(53f, 2.6f), SilentOrganV2(50.4f, 3.4f), SilentOrganV2(50.4f, 4.2f), SilentOrganV2(50f, 4.2f), SilentOrganV2(50f, 13.9f),
                SilentOrganV2(51.2f, 14.3f), SilentOrganV2(51.2f, 14.9f), SilentOrganV2(51.25f, 14.9f), SilentOrganV2(51.25f, 15.5f), SilentOrganV2(51.6f, 15.5f), SilentOrganV2(51.6f, top), SilentOrganV2(50.8f, top),
                SilentOrganV2(42f, top), SilentOrganV2(34f, top), SilentOrganV2(26f, top), SilentOrganV2(18f, top), SilentOrganV2(10f, top), SilentOrganV2(0f, top),
            };
            var dcol = new[]
            {
                SilentOrganCStoneB, SilentOrganCStoneTrim * 0.8f, SilentOrganCStoneTrim, SilentOrganCStoneB, SilentOrganCStoneA, SilentOrganCStoneTrim, SilentOrganCStoneTrim,
                SilentOrganCStoneTrim, knotA, SilentOrganCStoneTrim, SilentOrganCStoneTrim, SilentOrganCStoneTrim,
                SilentOrganCStoneA, SilentOrganCStoneA * 0.88f, SilentOrganCStoneA, SilentOrganCStoneA * 0.88f, SilentOrganCStoneA, SilentOrganCStoneA * 0.88f,
            };
            SilentOrganLathe(ctx.Stone, Vector3.zero, drum, dcol, 96, knot);
            SilentOrganLathe(ctx.Walk, Vector3.zero, new[] { SilentOrganV2(51.6f, top), SilentOrganV2(0f, top) }, new[] { Color.white }, 48);
            SilentOrganLathe(ctx.Block, Vector3.zero, new[] { SilentOrganV2(50.2f, 2f), SilentOrganV2(50.2f, top) }, new[] { Color.white }, 48);

            // Arcade: 30 bays of pointed arches between pilasters (the stair covers the front ones).
            const int bays = 30;
            float step = Mathf.PI * 2f / bays;
            for (int k = 0; k < bays; k++)
            {
                float thP = k * step;
                float wrapP = Mathf.Abs(Mathf.DeltaAngle(0f, thP * Mathf.Rad2Deg));
                if (wrapP > 10f)
                {
                    Vector3 d = SilentOrganDir(thP);
                    var rot = Quaternion.LookRotation(d, Vector3.up);
                    SilentOrganBox(ctx.Stone, d * 50.9f + Vector3.up * 7.1f, new Vector3(2.4f, 16.2f, 2.2f), rot, SilentOrganCStoneTrim, SilentOrganCStoneB);
                    SilentOrganBox(ctx.Stone, d * 51.1f + Vector3.up * 1.8f, new Vector3(3.1f, 3.6f, 2.8f), rot, SilentOrganCStoneTrim, SilentOrganCStoneB);
                    SilentOrganBox(ctx.Stone, d * 51.1f + Vector3.up * 13.6f, new Vector3(3.0f, 0.7f, 2.6f), rot, SilentOrganCStoneTrim, SilentOrganCStoneTrim);
                    if (k % 3 == 2)
                    {
                        // A lantern on an iron bracket.
                        SilentOrganBox(ctx.DIron, d * 52.6f + Vector3.up * 12.4f, new Vector3(0.25f, 0.25f, 1.6f), rot, SilentOrganCIron, SilentOrganCIron);
                        SilentOrganLantern(ctx, d * 53.3f + Vector3.up * 12.3f, 0.9f);
                    }
                }
                float thC = (k + 0.5f) * step;
                float wrapC = Mathf.Abs(Mathf.DeltaAngle(0f, thC * Mathf.Rad2Deg));
                if (wrapC < 13f) continue;
                Vector3 dc = SilentOrganDir(thC);
                Vector3 right = new Vector3(Mathf.Cos(thC), 0f, -Mathf.Sin(thC));
                bool glow = (k % 3) != 1;
                SilentOrganArch(ctx.Stone, ctx.Stone, glow ? ctx.Warm : null, dc * 50.05f + Vector3.up * 4.2f, right, Vector3.up, dc,
                    3.3f, 5.2f, 4.2f, 0.7f, 0.9f, SilentOrganCStoneTrim, SilentOrganCVoid, false);
            }

            // Parapet round the floor, open where the stair arrives; posts with braziers.
            float gap = 10f * Mathf.Deg2Rad;
            SilentOrganRingWall(ctx.Stone, 49.3f, 50.7f, top, top + 1.3f, gap, Mathf.PI * 2f - gap, 72, SilentOrganCStoneTrim, true);
            SilentOrganRingWall(ctx.Block, 49.3f, 50.7f, top, top + 1.6f, gap, Mathf.PI * 2f - gap, 36, Color.white, true);
            foreach (float deg in new[] { 52f, -52f, 115f, -115f, 160f, -160f })
            {
                Vector3 d = SilentOrganDir(deg * Mathf.Deg2Rad);
                Vector3 postTop = SilentOrganPost(ctx, ctx.Stone, d * 50f + Vector3.up * top, 2.2f, 3.4f, Quaternion.LookRotation(d));
                SilentOrganBrazier(ctx, postTop, 0.9f, false);
            }
        }

        private static Vector3 SilentOrganPost(SilentOrganCtx ctx, B b, Vector3 basePos, float w, float h, Quaternion rot)
        {
            SilentOrganBox(b, basePos + Vector3.up * (h * 0.5f), new Vector3(w, h, w), rot, SilentOrganCStoneTrim, SilentOrganCStoneB);
            SilentOrganBox(b, basePos + Vector3.up * (h + 0.2f), new Vector3(w * 1.2f, 0.4f, w * 1.2f), rot, SilentOrganCStoneTrim, SilentOrganCStoneTrim);
            return basePos + Vector3.up * (h + 0.4f);
        }

        // =====================================================================
        // Grand stair and sea landing
        // =====================================================================

        private static void SilentOrganStair(SilentOrganCtx ctx)
        {
            int n = SilentOrganStairSteps;
            float run = SilentOrganStairRun, rise = SilentOrganRise, hw = SilentOrganStairHalf;
            float z0 = SilentOrganStairZ0, zEnd = SilentOrganStairEnd, top = SilentOrganFloorY, land = SilentOrganLandingY;
            for (int i = 0; i < n; i++)
            {
                float za = z0 + i * run, zb = za + run, y = top - i * rise;
                Color tc = (i % 2 == 0) ? SilentOrganCStoneA : SilentOrganCStoneA * 0.9f;
                SilentOrganFace(ctx.Stone, new Vector3(-hw, y, za), new Vector3(hw, y, za), new Vector3(hw, y, zb), new Vector3(-hw, y, zb), Vector3.up, tc);
                SilentOrganFace(ctx.Stone, new Vector3(-hw, y - rise, zb), new Vector3(hw, y - rise, zb), new Vector3(hw, y, zb), new Vector3(-hw, y, zb), Vector3.forward, SilentOrganCStoneB);
            }

            // Balustrade walls on both sides.
            float yA = top + 1.3f, yB = SilentOrganStairLine(zEnd) + 1.3f;
            foreach (var target in new[] { ctx.Stone, ctx.Block })
                for (int sx = -1; sx <= 1; sx += 2)
                {
                    float xi = sx * hw, xo = sx * (hw + 1.6f);
                    Color c = target == ctx.Stone ? SilentOrganCStoneTrim : Color.white;
                    SilentOrganFace(target, new Vector3(xi, -3f, z0), new Vector3(xi, -3f, zEnd), new Vector3(xi, yB, zEnd), new Vector3(xi, yA, z0), new Vector3(-sx, 0f, 0f), c * 0.9f);
                    SilentOrganFace(target, new Vector3(xo, -3f, z0), new Vector3(xo, -3f, zEnd), new Vector3(xo, yB, zEnd), new Vector3(xo, yA, z0), new Vector3(sx, 0f, 0f), c * 0.85f);
                    SilentOrganFace(target, new Vector3(xi, yA, z0), new Vector3(xo, yA, z0), new Vector3(xo, yB, zEnd), new Vector3(xi, yB, zEnd), Vector3.up, c);
                    SilentOrganFace(target, new Vector3(xi, -3f, zEnd), new Vector3(xo, -3f, zEnd), new Vector3(xo, yB, zEnd), new Vector3(xi, yB, zEnd), Vector3.forward, c * 0.9f);
                }

            // Posts with braziers at the top, middle and foot of the stair; the landing's corner posts.
            float[] postZ = { z0 + 1.4f, z0 + (zEnd - z0) * 0.5f, zEnd - 1.4f };
            for (int p = 0; p < postZ.Length; p++)
                for (int sx = -1; sx <= 1; sx += 2)
                {
                    float z = postZ[p];
                    Vector3 basePos = new Vector3(sx * (hw + 0.8f), SilentOrganStairLine(z) + 1.3f, z);
                    Vector3 pt = SilentOrganPost(ctx, ctx.Stone, basePos, 1.8f, 2.8f, Quaternion.identity);
                    SilentOrganBrazier(ctx, pt, 1.0f, p == 0);
                }

            // Sea landing.
            float lz1 = SilentOrganLandingZ1;
            SilentOrganBox(ctx.Stone, new Vector3(0f, (land - 4f) * 0.5f, (zEnd + lz1) * 0.5f), new Vector3(20f, land + 4f, lz1 - zEnd), Quaternion.identity, SilentOrganCStoneA, SilentOrganCStoneB * 0.6f);
            SilentOrganBox(ctx.Stone, new Vector3(0f, land - 0.15f, lz1 - 0.2f), new Vector3(20.6f, 0.5f, 0.8f), Quaternion.identity, SilentOrganCStoneTrim, SilentOrganCStoneTrim);
            for (int sx = -1; sx <= 1; sx += 2)
            {
                Vector3 pt = SilentOrganPost(ctx, ctx.Stone, new Vector3(sx * 8.6f, land, lz1 - 6f), 1.8f, 2.6f, Quaternion.identity);
                SilentOrganBrazier(ctx, pt, 0.85f, true);
                // Iron mooring bollards at the water's edge.
                SilentOrganLathe(ctx.DIron, new Vector3(sx * 5f, land, lz1 - 1.2f),
                    new[] { SilentOrganV2(0f, 0f), SilentOrganV2(0.4f, 0f), SilentOrganV2(0.32f, 0.7f), SilentOrganV2(0.5f, 0.85f), SilentOrganV2(0.5f, 1f), SilentOrganV2(0f, 1.05f) }, new[] { SilentOrganCIron }, 10);
            }

            // Walkable ramp (through the middle of each tread) for the character controller.
            float zr = z0 + (n + 0.5f) * run;
            SilentOrganFace(ctx.Walk, new Vector3(-hw, top, z0), new Vector3(hw, top, z0), new Vector3(hw, top, z0 + run * 0.5f), new Vector3(-hw, top, z0 + run * 0.5f), Vector3.up, Color.white);
            SilentOrganFace(ctx.Walk, new Vector3(-hw, top, z0 + run * 0.5f), new Vector3(hw, top, z0 + run * 0.5f), new Vector3(hw, land, zr), new Vector3(-hw, land, zr), Vector3.up, Color.white);
        }

        // =====================================================================
        // The organ case: walls, arcades, cornices
        // =====================================================================

        private static void SilentOrganCase(SilentOrganCtx ctx)
        {
            float fy = SilentOrganFloorY, ct = SilentOrganCaseTop, cx = SilentOrganCaseX, z0 = SilentOrganCaseZ0, z1 = SilentOrganCaseZ1, rz = SilentOrganRecessZ;
            float h = ct - fy, yc = (ct + fy) * 0.5f;
            var boxes = new[]
            {
                (new Vector3(0f, yc, (z0 + rz) * 0.5f), new Vector3(cx * 2f, h, rz - z0)),
                (new Vector3(-(6f + cx) * 0.5f, yc, (rz + z1) * 0.5f), new Vector3(cx - 6f, h, z1 - rz)),
                (new Vector3((6f + cx) * 0.5f, yc, (rz + z1) * 0.5f), new Vector3(cx - 6f, h, z1 - rz)),
                (new Vector3(0f, (33f + ct) * 0.5f, (rz + z1) * 0.5f), new Vector3(12f, ct - 33f, z1 - rz)),
            };
            foreach (var (c, s) in boxes)
            {
                SilentOrganBox(ctx.Stone, c, s, Quaternion.identity, SilentOrganCStoneA, SilentOrganCStoneB);
                SilentOrganBox(ctx.Block, c, s, Quaternion.identity, Color.white, Color.white);
            }

            // Cornice and a bronze knot band under it, all round.
            float cy = ct + 0.2f;
            SilentOrganBox(ctx.Stone, new Vector3(0f, cy, z1 + 0.4f), new Vector3(cx * 2f + 1.6f, 1.2f, 1.6f), Quaternion.identity, SilentOrganCStoneTrim, SilentOrganCStoneTrim);
            SilentOrganBox(ctx.Stone, new Vector3(0f, cy, z0 - 0.4f), new Vector3(cx * 2f + 1.6f, 1.2f, 1.6f), Quaternion.identity, SilentOrganCStoneTrim, SilentOrganCStoneTrim);
            SilentOrganBox(ctx.Stone, new Vector3(-cx - 0.4f, cy, (z0 + z1) * 0.5f), new Vector3(1.6f, 1.2f, z1 - z0), Quaternion.identity, SilentOrganCStoneTrim, SilentOrganCStoneTrim);
            SilentOrganBox(ctx.Stone, new Vector3(cx + 0.4f, cy, (z0 + z1) * 0.5f), new Vector3(1.6f, 1.2f, z1 - z0), Quaternion.identity, SilentOrganCStoneTrim, SilentOrganCStoneTrim);
            for (int i = 0; i < 38; i++)
            {
                float x = -cx + (i + 0.5f) * (cx * 2f / 38f);
                Color kc = (i % 2 == 0) ? SilentOrganCGold * 0.8f : SilentOrganCGoldDark;
                SilentOrganBox(ctx.Gold, new Vector3(x, ct - 1.4f, z1 + 0.12f), new Vector3(cx * 2f / 38f - 0.08f, 0.8f, 0.3f), Quaternion.Euler(0f, 0f, (i % 2 == 0) ? 8f : -8f), kc, kc * 0.8f);
            }

            // Facade arcades either side of the gateway.
            float[] pilX = { 20.4f, 28.7f, 37.1f };
            foreach (float px in pilX)
                for (int sx = -1; sx <= 1; sx += 2)
                    SilentOrganBox(ctx.Stone, new Vector3(sx * px, yc, z1 + 0.75f), new Vector3(1.8f, h, 1.6f), Quaternion.identity, SilentOrganCStoneTrim, SilentOrganCStoneB);
            float[] bayX = { 16.25f, 24.55f, 32.85f };
            for (int i = 0; i < bayX.Length; i++)
                for (int sx = -1; sx <= 1; sx += 2)
                    SilentOrganBlindArch(ctx, new Vector3(sx * bayX[i], fy + 1f, z1 + 0.05f), Vector3.right, Vector3.forward, 2.65f, 9f, 3.45f, i != 1);

            // Side walls and the back wall.
            for (int sx = -1; sx <= 1; sx += 2)
                SilentOrganArcadeRow(ctx, new Vector3(sx * cx, 0f, z0), Vector3.forward, new Vector3(sx, 0f, 0f), z1 - z0, 6, fy, sx > 0 ? 0 : 1);
            SilentOrganArcadeRow(ctx, new Vector3(-cx, 0f, z0), Vector3.right, Vector3.back, cx * 2f, 8, fy, 0);
        }

        private static void SilentOrganBlindArch(SilentOrganCtx ctx, Vector3 o, Vector3 along, Vector3 outN, float halfW, float spring, float radius, bool glow)
        {
            SilentOrganArch(ctx.Stone, ctx.Stone, glow ? ctx.Warm : null, o, along, Vector3.up, outN, halfW, spring, radius, 0.6f, 0.7f, SilentOrganCStoneTrim, SilentOrganCVoid, false);
            if (!glow) return;
            // Dark pipes standing in the lit window.
            float len = spring + radius * 0.55f - 0.8f;
            for (int p = -1; p <= 1; p++)
            {
                Vector3 foot = o + along * (p * halfW * 0.36f) + outN * 0.35f + Vector3.up * 0.5f;
                SilentOrganLathe(ctx.DMetal, foot, new[] { SilentOrganV2(0f, 0f), SilentOrganV2(0.3f, 0f), SilentOrganV2(0.3f, len - 0.2f * Mathf.Abs(p) * len), SilentOrganV2(0f, len - 0.2f * Mathf.Abs(p) * len) },
                    new[] { SilentOrganCBlack, SilentOrganCBlack, SilentOrganCSteel }, 8);
            }
        }

        private static void SilentOrganArcadeRow(SilentOrganCtx ctx, Vector3 start, Vector3 along, Vector3 outN, float length, int bays, float baseY, int seed)
        {
            float bay = length / bays, ct = SilentOrganCaseTop;
            float h = ct - baseY;
            var rot = Quaternion.LookRotation(outN, Vector3.up);
            for (int i = 0; i <= bays; i++)
            {
                Vector3 p = start + along * (i * bay) + outN * 0.7f;
                p.y = baseY + h * 0.5f;
                SilentOrganBox(ctx.Stone, p, new Vector3(1.8f, h, 1.6f), rot, SilentOrganCStoneTrim, SilentOrganCStoneB);
            }
            for (int i = 0; i < bays; i++)
            {
                Vector3 o = start + along * ((i + 0.5f) * bay) + outN * 0.05f;
                o.y = baseY + 1f;
                float halfW = (bay - 1.8f) * 0.5f - 0.6f;
                SilentOrganBlindArch(ctx, o, along, outN, halfW, 9f, halfW * 1.3f, (i + seed) % 2 == 0);
            }
        }

        // =====================================================================
        // Gateway, pediment and the Celtic knot
        // =====================================================================

        private static void SilentOrganGateway(SilentOrganCtx ctx)
        {
            float fy = SilentOrganFloorY, z1 = SilentOrganCaseZ1;
            Vector3 o = new Vector3(0f, fy, z1 + 0.05f);
            SilentOrganArch(ctx.Stone, null, null, o, Vector3.right, Vector3.up, Vector3.forward, 6f, 8f, 8.5f, 1.6f, 1.3f, SilentOrganCStoneTrim, SilentOrganCVoid, true);
            // Fill between the arch and the lintel.
            var ci = SilentOrganArchContour(6f, 8f, 8.5f, 10);
            float topY = 33f - fy;
            for (int k = 0; k < ci.Count - 1; k++)
            {
                Vector2 a = ci[k], c = ci[k + 1];
                SilentOrganFace(ctx.Stone, o + new Vector3(a.x, a.y, -0.03f), o + new Vector3(c.x, c.y, -0.03f), o + new Vector3(c.x, topY, -0.03f), o + new Vector3(a.x, topY, -0.03f), Vector3.forward, SilentOrganCStoneA);
            }
            // Gold studs along the arch frame.
            var co = SilentOrganArchContour(6.8f, 8f, 9.3f, 10);
            for (int k = 1; k < co.Count - 1; k += 2)
                SilentOrganBox(ctx.DGold, o + new Vector3(co[k].x, co[k].y, 1.4f), new Vector3(0.45f, 0.45f, 0.25f), Quaternion.Euler(0f, 0f, 45f), SilentOrganCGold, SilentOrganCGoldDark);

            // Gate towers with braziers on top and jar brackets.
            for (int sx = -1; sx <= 1; sx += 2)
            {
                Vector3 tc = new Vector3(sx * 9.8f, 30f, z1 + 0.9f);
                SilentOrganBox(ctx.Stone, tc, new Vector3(4.4f, 28f, 3.8f), Quaternion.identity, SilentOrganCStoneTrim, SilentOrganCStoneB);
                SilentOrganBox(ctx.Block, tc, new Vector3(4.4f, 28f, 3.8f), Quaternion.identity, Color.white, Color.white);
                SilentOrganBox(ctx.Stone, new Vector3(sx * 9.8f, 44.6f, z1 + 0.9f), new Vector3(5.2f, 1.2f, 4.6f), Quaternion.identity, SilentOrganCStoneTrim, SilentOrganCStoneTrim);
                SilentOrganBox(ctx.Stone, new Vector3(sx * 9.8f, fy + 1.2f, z1 + 0.9f), new Vector3(5.2f, 2.4f, 4.6f), Quaternion.identity, SilentOrganCStoneTrim, SilentOrganCStoneB);
                foreach (float by in new[] { 22f, 40.5f })
                    for (int q = 0; q < 6; q++)
                    {
                        Color kc = (q % 2 == 0) ? SilentOrganCGold * 0.85f : SilentOrganCGoldDark;
                        SilentOrganBox(ctx.DGold, new Vector3(sx * 9.8f + (q - 2.5f) * 0.68f, by, z1 + 2.85f), new Vector3(0.6f, 0.9f, 0.2f),
                            Quaternion.Euler(0f, 0f, (q % 2 == 0) ? 30f : -30f), kc, kc * 0.8f);
                    }
                SilentOrganBrazier(ctx, new Vector3(sx * 9.8f, 45.2f, z1 + 0.9f), 1.3f, true);
            }

            // Pediment (a gable over the gateway) with a Celtic knot.
            float py = 33.8f, apex = 45f, zf = z1 + 2.2f, zb = z1;
            Vector3 L0 = new Vector3(-12.5f, py, zf), R0 = new Vector3(12.5f, py, zf), A0 = new Vector3(0f, apex, zf);
            Vector3 L1 = new Vector3(-12.5f, py, zb), R1 = new Vector3(12.5f, py, zb), A1 = new Vector3(0f, apex, zb);
            SilentOrganTri(ctx.Stone, L0, R0, A0, Vector3.forward, SilentOrganCStoneTrim);
            SilentOrganFace(ctx.Stone, L0, A0, A1, L1, new Vector3(-0.7f, 0.7f, 0f), SilentOrganCStoneA);
            SilentOrganFace(ctx.Stone, R0, A0, A1, R1, new Vector3(0.7f, 0.7f, 0f), SilentOrganCStoneA);
            SilentOrganFace(ctx.Stone, L0, R0, R1, L1, Vector3.down, SilentOrganCStoneB);
            var edge = new List<Vector3> { L0 + new Vector3(0.6f, 0.4f, 0.25f), A0 + new Vector3(0f, -0.5f, 0.25f), R0 + new Vector3(-0.6f, 0.4f, 0.25f) };
            SilentOrganTube(ctx.Gold, edge, 0.24f, 0.24f, 8, SilentOrganCGold);
            SilentOrganTube(ctx.Gold, new List<Vector3> { L0 + new Vector3(0.6f, 0.4f, 0.25f), R0 + new Vector3(-0.6f, 0.4f, 0.25f) }, 0.22f, 0.22f, 8, SilentOrganCGoldDark);
            Vector3 kc0 = new Vector3(0f, 38.6f, zf + 0.25f);
            SilentOrganTube(ctx.Gold, SilentOrganCircle(kc0, Vector3.right, Vector3.up, 3.2f, 48), 0.26f, 0.26f, 8, SilentOrganCGold);
            for (int i = 0; i < 3; i++)
            {
                float ang = (90f + i * 120f) * Mathf.Deg2Rad;
                Vector3 lc = kc0 + new Vector3(Mathf.Cos(ang), Mathf.Sin(ang), 0f) * 1.25f + Vector3.forward * (0.08f * i);
                SilentOrganTube(ctx.Gold, SilentOrganCircle(lc, Vector3.right, Vector3.up, 1.9f, 36), 0.22f, 0.22f, 8, i == 1 ? SilentOrganCGold * 0.9f : SilentOrganCGold);
            }
        }

        // =====================================================================
        // The organ console inside the gateway
        // =====================================================================

        private static void SilentOrganConsole(SilentOrganCtx ctx, out Light light)
        {
            float fy = SilentOrganFloorY, rz = SilentOrganRecessZ;
            Color wood = new Color(0.2f, 0.12f, 0.07f), woodLight = new Color(0.36f, 0.22f, 0.12f), ivory = new Color(0.93f, 0.9f, 0.8f), ebony = new Color(0.05f, 0.04f, 0.04f);

            // Lit panel behind a gallery of silver pipes on the back wall.
            SilentOrganFace(ctx.Warm, new Vector3(-5.6f, fy + 3f, rz + 0.06f), new Vector3(5.6f, fy + 3f, rz + 0.06f), new Vector3(5.6f, fy + 15f, rz + 0.06f), new Vector3(-5.6f, fy + 15f, rz + 0.06f), Vector3.forward, Color.white);
            SilentOrganBox(ctx.DStone, new Vector3(0f, fy + 2.6f, rz + 0.7f), new Vector3(11.6f, 0.8f, 1.4f), Quaternion.identity, SilentOrganCStoneTrim, SilentOrganCStoneB);
            for (int k = 0; k < 13; k++)
            {
                float x = -5.4f + k * 0.9f;
                float len = 5f + 5f * (x / 5.4f) * (x / 5.4f) + (k % 2) * 0.8f;
                SilentOrganPipe(ctx.DMetal, ctx.DGold, new Vector3(x, fy + 3f, rz + 0.8f), 0.32f, len, Vector3.forward, false, 10, true);
            }

            // Cabinet, three manuals, stop jambs, music desk, pedalboard and bench.
            SilentOrganBox(ctx.DWood, new Vector3(0f, fy + 1.2f, 19.6f), new Vector3(8f, 2.4f, 3.2f), Quaternion.identity, woodLight, wood);
            SilentOrganBox(ctx.Block, new Vector3(0f, fy + 1.4f, 19.6f), new Vector3(8f, 2.8f, 3.2f), Quaternion.identity, Color.white, Color.white);
            SilentOrganBox(ctx.DWood, new Vector3(0f, fy + 3.3f, 19.0f), new Vector3(7.4f, 1.8f, 2.0f), Quaternion.identity, woodLight, wood);
            for (int i = 0; i < 3; i++)
            {
                float y = fy + 2.55f + i * 0.32f, z = 21.05f - i * 0.45f;
                SilentOrganBox(ctx.DWood, new Vector3(0f, y, z), new Vector3(6.4f, 0.16f, 0.8f), Quaternion.identity, ivory, ivory * 0.85f);
                for (int kk = 0; kk < 20; kk++)
                {
                    if (kk % 7 == 2 || kk % 7 == 6) continue;
                    SilentOrganBox(ctx.DWood, new Vector3(-3.0f + kk * 0.31f, y + 0.12f, z - 0.15f), new Vector3(0.16f, 0.1f, 0.45f), Quaternion.identity, ebony, ebony);
                }
            }
            for (int sx = -1; sx <= 1; sx += 2)
            {
                var jr = Quaternion.Euler(0f, sx * -28f, 0f);
                Vector3 jc = new Vector3(sx * 3.95f, fy + 3.6f, 20.3f);
                SilentOrganBox(ctx.DWood, jc, new Vector3(1.0f, 2.4f, 2.2f), jr, woodLight, wood);
                for (int r = 0; r < 4; r++)
                    for (int c = 0; c < 4; c++)
                    {
                        Vector3 kp = jc + jr * new Vector3(sx * -0.52f, -0.8f + r * 0.5f, -0.75f + c * 0.5f);
                        SilentOrganBox(ctx.DGold, kp, new Vector3(0.18f, 0.18f, 0.18f), jr, (r + c) % 2 == 0 ? SilentOrganCGold : ivory, SilentOrganCGoldDark);
                    }
                // Candles.
                SilentOrganLathe(ctx.DGold, new Vector3(sx * 3.95f, fy + 4.8f, 20.3f), new[] { SilentOrganV2(0f, 0f), SilentOrganV2(0.25f, 0f), SilentOrganV2(0.08f, 0.15f), SilentOrganV2(0.08f, 0.9f), SilentOrganV2(0.2f, 1f), SilentOrganV2(0f, 1.05f) }, new[] { SilentOrganCGold }, 8);
                SilentOrganAddFlame(ctx, ctx.FlameMesh, ctx.Kit.Flame, new Vector3(sx * 3.95f, fy + 5.85f, 20.3f), 0.32f, SilentOrganCFlame, 2.6f, null);
            }
            SilentOrganBox(ctx.DWood, new Vector3(0f, fy + 4.6f, 20.0f), new Vector3(5.5f, 1.6f, 0.15f), Quaternion.Euler(-15f, 0f, 0f), wood, wood);
            SilentOrganBox(ctx.DGold, new Vector3(0f, fy + 4.2f, 20.12f), new Vector3(3.2f, 0.9f, 0.05f), Quaternion.Euler(-15f, 0f, 0f), ivory, ivory);
            for (int s = 0; s < 12; s++)
                SilentOrganBox(ctx.DWood, new Vector3(-3.0f + s * 0.55f, fy + 0.08f, 22.1f), new Vector3(0.22f, 0.14f, 1.8f), Quaternion.identity, s % 3 == 1 ? ebony : woodLight, wood);
            SilentOrganBox(ctx.DWood, new Vector3(0f, fy + 1.05f, 23.4f), new Vector3(5f, 0.25f, 1.1f), Quaternion.identity, woodLight, wood);
            for (int sx = -1; sx <= 1; sx += 2)
                SilentOrganBox(ctx.DWood, new Vector3(sx * 2.3f, fy + 0.46f, 23.4f), new Vector3(0.3f, 0.92f, 1.0f), Quaternion.identity, wood, wood);

            light = SilentOrganLight(ctx, "Console Light", new Vector3(0f, fy + 5.5f, 22.5f), new Color(1f, 0.7f, 0.4f), 20f, 6f);
        }

        // =====================================================================
        // Tower, conductor's balcony and the treble-clef ring
        // =====================================================================

        private static Renderer SilentOrganTower(SilentOrganCtx ctx)
        {
            float ct = SilentOrganCaseTop, by = SilentOrganBalconyY, br = SilentOrganBalconyR;
            Vector3 c = new Vector3(0f, 0f, SilentOrganTowerZ);
            Color knotA = SilentOrganCGold * 0.75f, knotB = SilentOrganCGoldDark;
            System.Func<float, float, Color, Color> knot = (th, yy, col) =>
                (yy >= 58f && yy <= 59.4f) ? (Mathf.Repeat(th / (Mathf.PI * 2f) * 48f + 0.5f + (yy > 58.7f ? 1f : 0f), 2f) < 1f ? knotA : knotB) : col;
            var prof = new[]
            {
                SilentOrganV2(9.6f, ct), SilentOrganV2(9.6f, 42.5f), SilentOrganV2(8.5f, 43.2f), SilentOrganV2(8.5f, 57.6f), SilentOrganV2(9.2f, 58f), SilentOrganV2(9.2f, 59.4f), SilentOrganV2(8.5f, 59.8f),
                SilentOrganV2(8.5f, 72.8f), SilentOrganV2(9.3f, 73.3f), SilentOrganV2(br, 77.8f), SilentOrganV2(br, by), SilentOrganV2(br - 0.6f, by), SilentOrganV2(0f, by),
            };
            var cols = new[] { SilentOrganCStoneTrim, SilentOrganCStoneTrim, SilentOrganCStoneA, SilentOrganCStoneTrim, knotA, SilentOrganCStoneTrim, SilentOrganCStoneA, SilentOrganCStoneTrim, SilentOrganCStoneB, SilentOrganCStoneTrim, SilentOrganCStoneTrim, SilentOrganCStoneA };
            SilentOrganLathe(ctx.Stone, c, prof, cols, 48, knot);
            SilentOrganLathe(ctx.Walk, c, new[] { SilentOrganV2(br, by), SilentOrganV2(0f, by) }, new[] { Color.white }, 24);

            // Lancet windows round the tower.
            for (int k = 0; k < 10; k++)
            {
                float th = k / 10f * Mathf.PI * 2f + 0.31f;
                Vector3 d = SilentOrganDir(th);
                Vector3 right = new Vector3(Mathf.Cos(th), 0f, -Mathf.Sin(th));
                SilentOrganArch(ctx.Stone, ctx.Stone, k % 2 == 0 ? ctx.Warm : null, c + d * 8.56f + Vector3.up * 61f, right, Vector3.up, d,
                    1.2f, 6f, 1.6f, 0.4f, 0.4f, SilentOrganCStoneTrim, SilentOrganCVoid, false);
            }

            // Railing and braziers round the balcony.
            for (int k = 0; k < 36; k++)
            {
                Vector3 d = SilentOrganDir(k / 36f * Mathf.PI * 2f);
                SilentOrganBox(ctx.DIron, c + d * (br - 0.35f) + Vector3.up * (by + 0.65f), new Vector3(0.18f, 1.3f, 0.18f), Quaternion.LookRotation(d), SilentOrganCIron, SilentOrganCIron);
            }
            SilentOrganTube(ctx.DIron, SilentOrganCircle(c + Vector3.up * (by + 1.32f), Vector3.right, Vector3.forward, br - 0.35f, 72), 0.11f, 0.11f, 6, SilentOrganCIronRust);
            SilentOrganTube(ctx.DIron, SilentOrganCircle(c + Vector3.up * (by + 0.7f), Vector3.right, Vector3.forward, br - 0.35f, 72), 0.07f, 0.07f, 5, SilentOrganCIron);
            for (int k = 0; k < 4; k++)
            {
                Vector3 d = SilentOrganDir((45f + 90f * k) * Mathf.Deg2Rad);
                Vector3 pt = SilentOrganPost(ctx, ctx.DStone, c + d * (br - 1.2f) + Vector3.up * by, 1.3f, 1.6f, Quaternion.LookRotation(d));
                SilentOrganBrazier(ctx, pt, 0.8f, false);
            }

            // The gold treble-clef ring, standing up facing the home island.
            float ringR = 7.4f;
            Vector3 rc = c + Vector3.up * (by + 1.8f + ringR);
            SilentOrganTube(ctx.Gold, SilentOrganCircle(rc, Vector3.right, Vector3.up, ringR, 96), 0.42f, 0.42f, 10, SilentOrganCGold);
            SilentOrganTube(ctx.Gold, SilentOrganCircle(rc + Vector3.back * 0.25f, Vector3.right, Vector3.up, ringR - 0.7f, 96), 0.14f, 0.14f, 6, SilentOrganCGoldDark);
            for (int k = 0; k < 16; k++)
            {
                float u = k / 16f * Mathf.PI * 2f;
                Vector3 rd = new Vector3(Mathf.Cos(u), Mathf.Sin(u), 0f);
                SilentOrganTube(ctx.Gold, new List<Vector3> { rc + rd * (ringR + 0.3f), rc + rd * (ringR + (k % 2 == 0 ? 1.4f : 0.8f)) }, 0.22f, 0.03f, 6, SilentOrganCGold);
            }
            SilentOrganTube(ctx.Gold, new List<Vector3> { c + Vector3.up * by, rc + Vector3.down * ringR }, 0.45f, 0.35f, 8, SilentOrganCGoldDark);
            for (int sx = -1; sx <= 1; sx += 2)
            {
                float u = (sx > 0 ? -55f : -125f) * Mathf.Deg2Rad;
                Vector3 ringPt = rc + new Vector3(Mathf.Cos(u), Mathf.Sin(u), 0f) * ringR;
                Vector3 foot = c + new Vector3(sx * 3.4f, by, 0f);
                SilentOrganTube(ctx.Gold, new List<Vector3> { foot, Vector3.Lerp(foot, ringPt, 0.5f) + new Vector3(sx * 0.6f, 0f, 0f), ringPt }, 0.28f, 0.22f, 8, SilentOrganCGoldDark);
            }

            // The clef itself glows (the runtime pulses it on the downbeat).
            var clef = SilentOrganClefStroke();
            var pts = new List<Vector3>(clef.Count);
            foreach (var p in clef) pts.Add(rc + new Vector3(p.x * 6.0f, (p.y - 0.11f) * 6.0f, 0.1f));
            var cb = new B();
            SilentOrganTube(cb, pts, 0.4f, 0.4f, 8, Color.white);
            Vector3 ball = pts[0];
            SilentOrganLathe(cb, ball + Vector3.down * 0.55f, new[] { SilentOrganV2(0f, 0f), SilentOrganV2(0.45f, 0.15f), SilentOrganV2(0.6f, 0.55f), SilentOrganV2(0.45f, 0.95f), SilentOrganV2(0f, 1.1f) }, new[] { Color.white }, 10);
            var clefT = SilentOrganGlowObj(ctx, "Treble Clef (glow)", SilentOrganSave(ctx, cb, "SilentOrganClef"), ctx.Kit.ClefGlow, Vector3.zero, Quaternion.identity, Vector3.one);
            return clefT.GetComponent<MeshRenderer>();
        }

        // =====================================================================
        // Organ pipes
        // =====================================================================

        /// <summary>
        /// One organ pipe standing at foot: a conical foot, a long body, a rolled rim and a dark bore; a mouth
        /// (dark slit and a pointed silver lip) facing <paramref name="facing"/>; knotwork bands in gold.
        /// </summary>
        private static void SilentOrganPipe(B metal, B gold, Vector3 foot, float r, float len, Vector3 facing, bool steel, int sides, bool plain = false)
        {
            float footH = Mathf.Min(len * 0.2f, r * 3.2f);
            float bodyTop = len - 0.35f * r;
            Color body = steel ? SilentOrganCSteel : SilentOrganCBlack;
            Color footC = steel ? SilentOrganCSteel * 0.85f : new Color(0.1f, 0.1f, 0.11f);
            Color rim = steel ? SilentOrganCSilver : SilentOrganCSteel;
            Color bore = new Color(0.015f, 0.015f, 0.02f);
            var prof = new[]
            {
                SilentOrganV2(0f, 0f), SilentOrganV2(r * 0.22f, 0f), SilentOrganV2(r * 0.97f, footH), SilentOrganV2(r, footH), SilentOrganV2(r, bodyTop),
                SilentOrganV2(r * 1.08f, bodyTop), SilentOrganV2(r * 1.08f, len), SilentOrganV2(r * 0.84f, len), SilentOrganV2(r * 0.84f, len - r * 1.2f), SilentOrganV2(0f, len - r * 1.2f),
            };
            SilentOrganLathe(metal, foot, prof, new[] { footC, footC, footC, body, rim, rim, rim, bore, bore }, sides);

            float phi = Mathf.Atan2(facing.x, facing.z);
            float my0 = footH + r * 0.25f, my1 = footH + r * 0.75f, ly1 = Mathf.Min(footH + r * 3.4f, len * 0.45f);
            SilentOrganSurfaceStrip(metal, foot, r * 1.01f, footH + 0.02f, my0, phi, t => 0.45f, rim, 1, 4);
            SilentOrganSurfaceStrip(metal, foot, r * 1.012f, my0, my1, phi, t => 0.5f, bore, 1, 4);
            SilentOrganSurfaceStrip(metal, foot, r * 1.014f, my1, ly1, phi, t => 0.55f * (1f - Mathf.Pow(t, 1.4f)) + 0.01f, steel ? SilentOrganCBlack * 1.6f : SilentOrganCSilver, 6, 4);
            if (plain) return;

            var ys = len > r * 10f ? new[] { footH + r * 0.15f, len - r * 1.9f, len * 0.55f } : new[] { footH + r * 0.15f, len - r * 1.9f };
            int sd = sides;
            System.Func<float, float, Color, Color> knot = (th, yy, cc) =>
                Mathf.Repeat(th / (Mathf.PI * 2f) * sd * 0.5f + yy * 0.7f, 1f) < 0.5f ? SilentOrganCGold : SilentOrganCGoldDark;
            foreach (float y in ys)
            {
                if (y < footH || y + r * 0.5f > bodyTop) continue;
                float bh = r * 0.5f;
                SilentOrganLathe(gold, foot, new[] { SilentOrganV2(r, y), SilentOrganV2(r * 1.06f, y), SilentOrganV2(r * 1.06f, y + bh), SilentOrganV2(r, y + bh) }, new[] { SilentOrganCGold }, sides, knot);
            }
        }

        private static void SilentOrganRank(SilentOrganCtx ctx, Vector3 a, Vector3 b, float gapHalf, System.Func<float, float> len, System.Func<float, float> rad, Vector3 facing)
        {
            Vector3 dir = b - a;
            float L = dir.magnitude;
            if (L < 1f) return;
            dir /= L;
            float d = 0f;
            int idx = 0;
            for (int guard = 0; guard < 200; guard++)
            {
                float r = rad((d / L) * 2f - 1f);
                float cd = d + r;
                if (cd + r > L) break;
                float u = (cd / L) * 2f - 1f;
                r = rad(u);
                bool gap = gapHalf > 0f && Mathf.Abs(cd - L * 0.5f) < gapHalf + r;
                if (!gap)
                {
                    Vector3 foot = a + dir * cd;
                    float ln = len(u) * ctx.R(0.94f, 1.06f);
                    SilentOrganPipe(ctx.Metal, ctx.Gold, foot, r, ln, facing, idx % 3 == 1, r >= 1.6f ? 16 : 12);
                    ctx.Tops.Add((foot + Vector3.up * ln, ln));
                    idx++;
                }
                d = cd + r + 0.3f;
            }
        }

        private static void SilentOrganPipes(SilentOrganCtx ctx)
        {
            float y = SilentOrganCaseTop - 0.2f;
            // Front rank: short in the middle (so the tower and balcony show), tallest either side.
            SilentOrganRank(ctx, new Vector3(-33f, y, 23.2f), new Vector3(33f, y, 23.2f), 0f,
                u => { float bump = Mathf.Exp(-Mathf.Pow((Mathf.Abs(u * 33f) - 15f) / 12f, 2f)); return 12f + 22f * bump; },
                u => { float bump = Mathf.Exp(-Mathf.Pow((Mathf.Abs(u * 33f) - 15f) / 12f, 2f)); return 1.15f + 0.7f * bump; }, Vector3.forward);
            // Second and third ranks rise towards the middle, parted round the tower.
            SilentOrganRank(ctx, new Vector3(-32f, y, 12.6f), new Vector3(32f, y, 12.6f), 10.8f,
                u => 26f + 30f * (1f - u * u), u => 1.55f + 0.8f * (1f - u * u), Vector3.forward);
            SilentOrganRank(ctx, new Vector3(-31f, y, -3f), new Vector3(31f, y, -3f), 10.5f,
                u => 40f + 34f * (1f - u * u), u => 2.0f + 1.2f * (1f - u * u), Vector3.forward);
            // Rear ranks face the back.
            SilentOrganRank(ctx, new Vector3(-30f, y, -15.5f), new Vector3(30f, y, -15.5f), 0f,
                u => 30f + 22f * (1f - u * u), u => 1.7f + 0.7f * (1f - u * u), Vector3.back);
            SilentOrganRank(ctx, new Vector3(-32f, y, -24.5f), new Vector3(32f, y, -24.5f), 0f,
                u => 16f + 12f * (1f - u * u), u => 1.2f + 0.4f * (1f - u * u), Vector3.back);
            // Side ranks along the long walls.
            for (int sx = -1; sx <= 1; sx += 2)
                SilentOrganRank(ctx, new Vector3(sx * 35.8f, y, -21f), new Vector3(sx * 35.8f, y, 19.5f), 0f,
                    u => 18f + 14f * (1f - u * u), u => 1.1f + 0.35f * (1f - u * u), new Vector3(sx, 0f, 0f));
        }

        // =====================================================================
        // Chains and song jars
        // =====================================================================

        private static void SilentOrganChainsAndJars(SilentOrganCtx ctx)
        {
            float fy = SilentOrganFloorY, z1 = SilentOrganCaseZ1;
            float postTop = fy + 3.8f;

            // Front swags across the front rank, each carrying a jar.
            var swags = new[] { (-34f, -22f), (-20f, -10f), (10f, 20f), (22f, 34f) };
            foreach (var (xa, xb) in swags)
            {
                Vector3 a = new Vector3(xa, 53f, z1 - 0.2f), b = new Vector3(xb, 53f, z1 - 0.2f);
                SilentOrganTube(ctx.DIron, new List<Vector3> { a + Vector3.back * 2.4f, a }, 0.18f, 0.18f, 6, SilentOrganCIron);
                SilentOrganTube(ctx.DIron, new List<Vector3> { b + Vector3.back * 2.4f, b }, 0.18f, 0.18f, 6, SilentOrganCIron);
                Vector3 mid = SilentOrganChain(ctx.DIron, a, b, 3.5f, 1.1f, SilentOrganCIron);
                SilentOrganJar(ctx, mid + Vector3.down * 0.2f, 1.0f, 0f, false);
            }

            // Corner drops from the case top to the parapet posts, with jars.
            for (int sx = -1; sx <= 1; sx += 2)
            {
                Vector3 post = SilentOrganDir(sx * 52f * Mathf.Deg2Rad) * 50f + Vector3.up * postTop;
                Vector3 mid = SilentOrganChain(ctx.DIron, new Vector3(sx * 37.5f, 50f, z1 + 1.9f), post, 2.5f, 1.1f, SilentOrganCIron);
                SilentOrganJar(ctx, mid + Vector3.down * 0.2f, 0.95f, 0f, false);
            }
            // Side and back drops (no jars).
            for (int sx = -1; sx <= 1; sx += 2)
            {
                SilentOrganChain(ctx.DIron, new Vector3(sx * 38.9f, 52f, -12f), SilentOrganDir(sx * 115f * Mathf.Deg2Rad) * 50f + Vector3.up * postTop, 3f, 1.2f, SilentOrganCIron);
                SilentOrganChain(ctx.DIron, new Vector3(sx * 17f, 50f, SilentOrganCaseZ0 - 1f), SilentOrganDir(sx * 160f * Mathf.Deg2Rad) * 50f + Vector3.up * postTop, 4f, 1.2f, SilentOrganCIron);
                // High swags from the tower out to the second rank (silhouette chains).
                SilentOrganChain(ctx.DIron, new Vector3(sx * 8.9f, 70f, SilentOrganTowerZ + 4f), new Vector3(sx * 16f, 72f, 14.8f), 2.5f, 0.9f, SilentOrganCIronRust);
            }

            // Jars on iron brackets off the facade pilasters and the gate towers.
            foreach (float px in new[] { 20.4f, 28.7f })
                for (int sx = -1; sx <= 1; sx += 2)
                {
                    float x = sx * px;
                    SilentOrganBox(ctx.DIron, new Vector3(x, 34.5f, z1 + 2.5f), new Vector3(0.4f, 0.4f, 2.2f), Quaternion.identity, SilentOrganCIron, SilentOrganCIron);
                    SilentOrganChain(ctx.DIron, new Vector3(x, 34.3f, z1 + 3.4f), new Vector3(x, 32.7f, z1 + 3.4f), 0f, 0.7f, SilentOrganCIron);
                    SilentOrganJar(ctx, new Vector3(x, 32.6f, z1 + 3.4f), 0.9f, 0f, px < 25f);
                }
            for (int sx = -1; sx <= 1; sx += 2)
            {
                float x = sx * 9.8f;
                SilentOrganBox(ctx.DIron, new Vector3(x, 41f, z1 + 4.3f), new Vector3(0.4f, 0.4f, 2.4f), Quaternion.identity, SilentOrganCIron, SilentOrganCIron);
                SilentOrganChain(ctx.DIron, new Vector3(x, 40.8f, z1 + 5.3f), new Vector3(x, 39.6f, z1 + 5.3f), 0f, 0.6f, SilentOrganCIron);
                SilentOrganJar(ctx, new Vector3(x, 39.5f, z1 + 5.3f), 0.85f, 0f, true);
            }

            // Jars hanging under the conductor's balcony.
            Vector3 tc = new Vector3(0f, 0f, SilentOrganTowerZ);
            foreach (float deg in new[] { 45f, -45f, 80f, -80f })
            {
                Vector3 d = SilentOrganDir(deg * Mathf.Deg2Rad);
                Vector3 hang = tc + d * 10.8f + Vector3.up * 74.1f;
                SilentOrganChain(ctx.DIron, hang + Vector3.up * 1.3f, hang + Vector3.up * 0.05f, 0f, 0.6f, SilentOrganCIron);
                SilentOrganJar(ctx, hang, 0.85f, deg, Mathf.Abs(deg) < 50f);
            }
        }

        /// <summary>
        /// A song jar (props/song_jar.png): glowing glass in iron bands, gold knot straps, a padlock on the front and
        /// a ring handle, hanging from hangTop. The glass glows in a Helix note colour at runtime.
        /// </summary>
        private static void SilentOrganJar(SilentOrganCtx ctx, Vector3 hangTop, float s, float yawDeg, bool light)
        {
            int index = ctx.JarCount++;
            var note = (Base)(index % 4);
            Vector3 o = hangTop - Vector3.up * (4.2f * s);
            var rot = Quaternion.Euler(0f, yawDeg, 0f);
            var iron = new B();
            var gold = new B();
            Color ir = SilentOrganCIron, rust = SilentOrganCIronRust;
            SilentOrganLathe(iron, Vector3.zero, new[] { SilentOrganV2(0f, 0f), SilentOrganV2(1.46f, 0f), SilentOrganV2(1.46f, 0.5f), SilentOrganV2(1.3f, 0.56f) }, new[] { ir, ir, rust }, 16);
            SilentOrganLathe(iron, Vector3.zero, new[] { SilentOrganV2(1.34f, 1.55f), SilentOrganV2(1.4f, 1.55f), SilentOrganV2(1.4f, 1.85f), SilentOrganV2(1.34f, 1.85f) }, new[] { ir }, 16);
            SilentOrganLathe(iron, Vector3.zero, new[] { SilentOrganV2(1.2f, 2.9f), SilentOrganV2(1.44f, 2.95f), SilentOrganV2(1.44f, 3.3f), SilentOrganV2(1.1f, 3.45f), SilentOrganV2(0.4f, 3.62f), SilentOrganV2(0f, 3.66f) }, new[] { ir, ir, rust, ir, ir }, 16);
            SilentOrganLink(iron, new Vector3(0f, 3.98f, 0f), Vector3.up, Vector3.right, 0.36f, 0.3f, 0.09f, ir);
            for (int k = 0; k < 4; k++)
            {
                float th = (45f + 90f * k) * Mathf.Deg2Rad;
                Vector3 d = SilentOrganDir(th);
                var sr = Quaternion.LookRotation(d);
                for (int q = 0; q < 6; q++)
                {
                    Color kc = q % 2 == 0 ? SilentOrganCGold : SilentOrganCGoldDark;
                    gold.Append(PM.Box(new Vector3(0.34f, 0.4f, 0.1f), kc, kc * 0.8f),
                        Matrix4x4.TRS(d * 1.36f + Vector3.up * (0.75f + q * 0.38f), sr * Quaternion.Euler(0f, 0f, q % 2 == 0 ? 25f : -25f), Vector3.one), Color.white);
                }
            }
            for (int k = 0; k < 8; k++)
            {
                Vector3 d = SilentOrganDir(k / 8f * Mathf.PI * 2f);
                SilentOrganBox(iron, d * 1.47f + Vector3.up * 0.25f, new Vector3(0.14f, 0.14f, 0.1f), Quaternion.LookRotation(d), rust, rust);
                SilentOrganBox(gold, d * 1.45f + Vector3.up * 3.12f, new Vector3(0.2f, 0.14f, 0.08f), Quaternion.LookRotation(d), SilentOrganCGold, SilentOrganCGoldDark);
            }
            // Padlock on the front.
            SilentOrganBox(gold, new Vector3(0f, 2.2f, 1.52f), new Vector3(0.72f, 0.78f, 0.28f), Quaternion.identity, SilentOrganCGold * 0.85f, SilentOrganCGoldDark);
            SilentOrganLink(gold, new Vector3(0f, 2.72f, 1.52f), Vector3.up, Vector3.right, 0.26f, 0.22f, 0.07f, SilentOrganCGoldDark);
            SilentOrganBox(iron, new Vector3(0f, 2.14f, 1.67f), new Vector3(0.12f, 0.26f, 0.04f), Quaternion.identity, SilentOrganCVoid, SilentOrganCVoid);

            var m = Matrix4x4.TRS(o, rot, Vector3.one * s);
            ctx.DIron.Append(iron, m, Color.white);
            ctx.DGold.Append(gold, m, Color.white);

            var g = SilentOrganGlowObj(ctx, $"Song Jar {index} ({note})", ctx.JarGlowMesh, ctx.Kit.JarGlow, o, rot, Vector3.one * s);
            var r = g.GetComponent<MeshRenderer>();
            ctx.Detail.Add(r);
            Light l = null;
            if (light) l = SilentOrganLight(ctx, "Song Jar Light " + index, o + Vector3.up * (1.7f * s) + rot * Vector3.forward * (2f * s), Color.white, 12f * s, 4f);
            ctx.Jars.Add(new SilentOrgan.Jar { glow = r, note = note, light = l, phase = ctx.R(0f, 6.28f) });
        }

        // =====================================================================
        // Braziers and lanterns
        // =====================================================================

        private static void SilentOrganAddFlame(SilentOrganCtx ctx, Mesh mesh, Material mat, Vector3 at, float scale, Color col, float strength, Light light)
        {
            var t = SilentOrganGlowObj(ctx, "Flame", mesh, mat, at, Quaternion.Euler(0f, ctx.R(0f, 360f), 0f), Vector3.one * scale);
            var r = t.GetComponent<MeshRenderer>();
            ctx.Detail.Add(r);
            ctx.Flames.Add(new SilentOrgan.Flame { flame = t, glow = r, light = light, color = col, strength = strength, phase = ctx.R(0f, 6.28f) });
        }

        /// <summary>A footed iron brazier with a gold rim and a flame, standing on at.</summary>
        private static void SilentOrganBrazier(SilentOrganCtx ctx, Vector3 at, float s, bool light)
        {
            var prof = new[]
            {
                SilentOrganV2(0f, 0f), SilentOrganV2(0.7f * s, 0f), SilentOrganV2(0.7f * s, 0.15f * s), SilentOrganV2(0.3f * s, 0.3f * s), SilentOrganV2(0.25f * s, 0.9f * s),
                SilentOrganV2(0.45f * s, 1.05f * s), SilentOrganV2(1.05f * s, 1.45f * s), SilentOrganV2(1.15f * s, 1.6f * s), SilentOrganV2(1.0f * s, 1.62f * s), SilentOrganV2(0f, 1.38f * s),
            };
            Color ember = new Color(0.35f, 0.1f, 0.03f);
            SilentOrganLathe(ctx.DIron, at, prof, new[] { SilentOrganCIron, SilentOrganCIron, SilentOrganCIron, SilentOrganCIronRust, SilentOrganCIron, SilentOrganCIron, SilentOrganCIronRust, SilentOrganCIron, ember }, 12);
            SilentOrganLathe(ctx.DGold, at, new[] { SilentOrganV2(1.12f * s, 1.48f * s), SilentOrganV2(1.19f * s, 1.48f * s), SilentOrganV2(1.19f * s, 1.6f * s), SilentOrganV2(1.12f * s, 1.6f * s) }, new[] { SilentOrganCGold }, 12);
            Light l = light ? SilentOrganLight(ctx, "Brazier Light", at + Vector3.up * (2.8f * s), new Color(1f, 0.62f, 0.3f), 18f * s, 5f) : null;
            SilentOrganAddFlame(ctx, ctx.FlameMesh, ctx.Kit.Flame, at + Vector3.up * (1.35f * s), 1.6f * s, SilentOrganCFlame, 2.4f, l);
        }

        /// <summary>A hanging iron lantern with a warm glow, hung from hook.</summary>
        private static void SilentOrganLantern(SilentOrganCtx ctx, Vector3 hook, float s)
        {
            Vector3 o = hook - Vector3.up * (1.95f * s);
            SilentOrganLathe(ctx.DIron, o, new[] { SilentOrganV2(0f, 0f), SilentOrganV2(0.45f * s, 0f), SilentOrganV2(0.45f * s, 0.18f * s), SilentOrganV2(0.36f * s, 0.22f * s), SilentOrganV2(0f, 0.22f * s) }, new[] { SilentOrganCIron }, 8);
            SilentOrganLathe(ctx.DIron, o, new[] { SilentOrganV2(0.36f * s, 1.28f * s), SilentOrganV2(0.5f * s, 1.34f * s), SilentOrganV2(0.15f * s, 1.7f * s), SilentOrganV2(0f, 1.74f * s) }, new[] { SilentOrganCIron, SilentOrganCIronRust, SilentOrganCIron }, 8);
            for (int k = 0; k < 4; k++)
            {
                Vector3 d = SilentOrganDir((45f + 90f * k) * Mathf.Deg2Rad);
                SilentOrganBox(ctx.DIron, o + d * (0.38f * s) + Vector3.up * (0.75f * s), new Vector3(0.07f * s, 1.08f * s, 0.07f * s), Quaternion.LookRotation(d), SilentOrganCIron, SilentOrganCIron);
            }
            SilentOrganLink(ctx.DIron, o + Vector3.up * (1.86f * s), Vector3.up, Vector3.right, 0.14f * s, 0.12f * s, 0.035f * s, SilentOrganCIron);
            SilentOrganAddFlame(ctx, ctx.LanternGlowMesh, ctx.Kit.Lantern, o + Vector3.up * (0.3f * s), s, new Color(1f, 0.72f, 0.38f), 2f, null);
        }

        // =====================================================================
        // Banners
        // =====================================================================

        private static void SilentOrganBanners(SilentOrganCtx ctx)
        {
            float z1 = SilentOrganCaseZ1;
            var swallow = SilentOrganBannerMesh(ctx, 5.6f, 15.5f, false);
            var clefSmall = SilentOrganBannerMesh(ctx, 3.5f, 9.5f, true);

            // Big swallow banners on the facade.
            for (int sx = -1; sx <= 1; sx += 2)
                SilentOrganBanner(ctx, swallow, new Vector3(sx * 24.55f, 37.6f, z1 + 1.9f), Quaternion.identity, 5.6f, 3f);
            // Treble-clef banners from the balcony and on the lower ring.
            Vector3 tc = new Vector3(0f, 0f, SilentOrganTowerZ);
            foreach (float deg in new[] { 20f, -20f })
            {
                Vector3 d = SilentOrganDir(deg * Mathf.Deg2Rad);
                SilentOrganBanner(ctx, clefSmall, tc + d * (SilentOrganBalconyR + 0.15f) + Vector3.up * (SilentOrganBalconyY - 0.6f), Quaternion.LookRotation(d), 3.5f, 4f);
            }
            foreach (float deg in new[] { 30f, -30f })
            {
                Vector3 d = SilentOrganDir(deg * Mathf.Deg2Rad);
                SilentOrganBanner(ctx, clefSmall, d * 52.1f + Vector3.up * 14.1f, Quaternion.LookRotation(d), 3.5f, 4f);
            }
        }

        private static void SilentOrganBanner(SilentOrganCtx ctx, Mesh mesh, Vector3 pivotPos, Quaternion rot, float width, float sway)
        {
            // Iron hanging bar with finials (static), the cloth on a swaying pivot.
            Vector3 right = rot * Vector3.right, fwd = rot * Vector3.forward;
            Vector3 bl = pivotPos - right * (width * 0.5f + 0.4f) + Vector3.up * 0.15f, br = pivotPos + right * (width * 0.5f + 0.4f) + Vector3.up * 0.15f;
            SilentOrganTube(ctx.DIron, new List<Vector3> { bl, br }, 0.13f, 0.13f, 6, SilentOrganCIron);
            foreach (var e in new[] { bl, br })
                SilentOrganBox(ctx.DGold, e, new Vector3(0.36f, 0.36f, 0.36f), rot * Quaternion.Euler(45f, 0f, 45f), SilentOrganCGold, SilentOrganCGoldDark);
            SilentOrganTube(ctx.DIron, new List<Vector3> { pivotPos + Vector3.up * 0.15f - fwd * 0.9f, pivotPos + Vector3.up * 0.15f }, 0.12f, 0.12f, 5, SilentOrganCIron);

            var t = MeshObj("Banner", ctx.Root, mesh, ctx.Kit.Cloth, pivotPos, rot, Vector3.one, isStatic: false);
            ctx.Detail.Add(t.GetComponent<MeshRenderer>());
            ctx.Banners.Add(new SilentOrgan.Banner { pivot = t, sway = sway, phase = ctx.R(0f, 6.28f) });
        }

        /// <summary>A swallow-tailed banner hanging from y = 0 in pivot space, front facing +z, with a painted emblem.</summary>
        private static Mesh SilentOrganBannerMesh(SilentOrganCtx ctx, float W, float L, bool clef)
        {
            const int NX = 28, NY = 64;
            var P = new Vector3[(NX + 1) * (NY + 1)];
            var C = new Color[P.Length];
            float notch = L * 0.13f;
            Color cloth = new Color(0.09f, 0.095f, 0.11f), ink = new Color(0.86f, 0.85f, 0.8f), trim = new Color(0.56f, 0.57f, 0.6f);
            var clefPts = SilentOrganClefStroke();
            var body = new[] { SilentOrganV2(0.22f, 0.22f), SilentOrganV2(-0.12f, -0.12f) };
            var wing1 = new[] { SilentOrganV2(0.06f, 0.06f), SilentOrganV2(-0.1f, 0.2f), SilentOrganV2(-0.34f, 0.3f) };
            var wing2 = new[] { SilentOrganV2(0.06f, 0.06f), SilentOrganV2(0.2f, -0.1f), SilentOrganV2(0.3f, -0.34f) };
            var tail1 = new[] { SilentOrganV2(-0.12f, -0.12f), SilentOrganV2(-0.3f, -0.2f) };
            var tail2 = new[] { SilentOrganV2(-0.12f, -0.12f), SilentOrganV2(-0.2f, -0.3f) };
            for (int iy = 0; iy <= NY; iy++)
                for (int ix = 0; ix <= NX; ix++)
                {
                    float u = ix / (float)NX, v = iy / (float)NY;
                    float bottom = -L + notch * (1f - Mathf.Abs(2f * u - 1f));
                    float y = Mathf.Lerp(0f, bottom, v);
                    float x = (u - 0.5f) * W;
                    float z = 0.12f * Mathf.Sin(u * Mathf.PI * 3f + 0.6f) * v + 0.04f * Mathf.Sin(v * 9f) * v;
                    P[iy * (NX + 1) + ix] = new Vector3(x, y, z);

                    Vector2 e = new Vector2(x, y + L * 0.42f) / (W * 0.82f);
                    bool mark;
                    if (clef) mark = SilentOrganPolyDist(e / 0.9f, clefPts) < 0.065f;
                    else
                        mark = SilentOrganPolyDist(e, body) < 0.09f || (e - SilentOrganV2(0.24f, 0.24f)).magnitude < 0.085f
                            || SilentOrganPolyDist(e, wing1) < 0.065f || SilentOrganPolyDist(e, wing2) < 0.065f
                            || SilentOrganPolyDist(e, tail1) < 0.045f || SilentOrganPolyDist(e, tail2) < 0.045f;
                    bool border = u < 0.05f || u > 0.95f || v < 0.03f || (v > 0.8f && v < 0.83f);
                    Color c = mark ? ink : border ? trim : cloth * (0.92f + 0.08f * Mathf.Sin(u * 40f));
                    c.a = v; // sway weight
                    C[iy * (NX + 1) + ix] = c;
                }
            var b = new B();
            for (int iy = 0; iy < NY; iy++)
                for (int ix = 0; ix < NX; ix++)
                {
                    int a0 = iy * (NX + 1) + ix, a1 = a0 + 1, b0 = a0 + NX + 1, b1 = b0 + 1;
                    Vector3 f = Vector3.forward, bk = Vector3.back;
                    SilentOrganQuad(b, P[a0], P[a1], P[b1], P[b0], f, f, f, f, C[a0], C[a1], C[b1], C[b0]);
                    SilentOrganQuad(b, P[a0], P[a1], P[b1], P[b0], bk, bk, bk, bk, C[a0], C[a1], C[b1], C[b0]);
                }
            return SilentOrganSave(ctx, b, clef ? "SilentOrganBannerClef" : "SilentOrganBannerSwallow");
        }
    }
}

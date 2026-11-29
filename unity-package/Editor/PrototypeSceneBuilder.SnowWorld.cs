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
    /// The Frostcrown Isles: a snow world reached by sailing far to the north. Everything is laid out in
    /// root-local metres around one constant, <see cref="SnowCentre"/> (move the isles by changing it).
    ///
    /// Layout (local; +z is north, the home island lies to the south):
    ///  - main island, ~130 m coast radius: snowy lowlands in the south, a high plateau in the north ending in
    ///    sea cliffs, and the Frostcrown peak (~70 m) inland; rock shows on every steep slope;
    ///  - a frozen lake (translucent walkable ice) in the west, under a curved cliff with a frozen waterfall
    ///    and the frozen stream that fed it;
    ///  - a small, abandoned village round a lodge on the south slope, with a dock below it on the south shore;
    ///  - the Frozen Shrine in the east: a snow-capped rock knoll hollowed into an ice grotto; inside, three ice
    ///    song pillars (an <see cref="IslandPuzzle"/>) unseal a chest holding a Heart Container;
    ///  - snow-laden pine forests, boulders with snow caps, drifts, ice crystals and icicles;
    ///  - two islets: a wooded one to the west and an ice-spire islet to the north-east.
    /// Runtime cold air (snowfall, breath, footprints, glints, fog/ambient tint, LOD) lives in <see cref="SnowRegion"/>.
    /// A carved signpost at the home dock points the way north.
    /// </summary>
    public static partial class PrototypeSceneBuilder
    {
        // ------------------------------------------------------------------ layout

        /// <summary>World position of the isles' centre. Everything else is relative to it.</summary>
        private static readonly Vector3 SnowCentre = new Vector3(0f, 0f, 1150f);

        private const float SnowCoastR = 128f;
        private const float SnowGridHalf = 250f;
        private const float SnowCell = 2f;
        private static readonly Vector2 SnowPeakA = new Vector2(18f, 40f);
        private static readonly Vector2 SnowPeakB = new Vector2(-44f, 66f);
        private static readonly Vector2 SnowLakeC = new Vector2(-56f, -8f);
        private const float SnowLakeR = 24f;
        private const float SnowIceY = 7.4f;
        private static readonly Vector2 SnowVillageC = new Vector2(12f, -76f);
        private const float SnowVillageR = 24f;
        private static readonly Vector2 SnowShrineC = new Vector2(72f, -22f);
        private const float SnowShrineR = 15f;
        private static readonly Vector2 SnowIsletA = new Vector2(-185f, 40f);
        private static readonly Vector2 SnowIsletB = new Vector2(170f, 120f);
        private const float SnowWindYaw = 60f;

        private static float _snowVillageY = 8f, _snowShrineY = 9f;
        private static readonly List<Vector2[]> _snowPaths = new List<Vector2[]>();

        private static readonly Color SnowWhite = new Color(0.97f, 0.98f, 1f);
        private static readonly Color SnowShade = new Color(0.80f, 0.86f, 0.96f);
        private static readonly Color SnowIcePale = new Color(0.84f, 0.94f, 1f);
        private static readonly Color SnowIceDeep = new Color(0.46f, 0.70f, 0.95f);

        private sealed class SnowKit
        {
            public Material Snow, Rock, Ice, Lake, Needles, Bark, Wood, Glow, CrystalGlow, Fx, Glint, Print;
        }

        private sealed class SnowCtx
        {
            public Mats M;
            public SnowKit Kit;
            public System.Random Rng;
            public Transform Root;
            // Always drawn.
            public readonly B Terrain = new B(), Rock = new B(), Ice = new B(), Lake = new B();
            // Detail (hidden far away by SnowRegion).
            public readonly B SnowNear = new B(), IceNear = new B(), Needles = new B(), Bark = new B(), Wood = new B(), Glow = new B(), CrystalGlow = new B();
            // Collision only.
            public readonly B Block = new B();
            public readonly List<Renderer> Detail = new List<Renderer>();
            public readonly List<Light> Lights = new List<Light>();
            public readonly List<(Vector2 c, float r)> Keep = new List<(Vector2, float)>();
            public readonly List<Vector2> Trees = new List<Vector2>();
            public Vector2 DockLand, DockEnd;
            public int Tris, Renderers, Pines, Boulders, Drifts, Crystals, Icicles, Cabins;
            public float R(float a, float b) => a + (b - a) * (float)Rng.NextDouble();
            public Vector3 W(Vector3 local) => Root.TransformPoint(local);
        }

        // ==================================================================== entry

        static partial void BuildSnowWorld(IslandGenerator gen, Transform island, Mats m, GameObject systems)
        {
            try
            {
                SnowBuild(gen, island, m, systems);
            }
            catch (System.Exception ex)
            {
                Debug.LogError("[God's Rhythm] Snow world: build failed, the rest of the scene is unaffected. " + ex);
            }
        }

        private static void SnowBuild(IslandGenerator gen, Transform island, Mats m, GameObject systems)
        {
            var ctx = new SnowCtx { M = m, Rng = new System.Random(9157), Kit = SnowMaterials(m) };
            var root = new GameObject("Frostcrown Isles").transform;
            root.position = SnowCentre;
            ctx.Root = root;

            _snowVillageY = Mathf.Max(3f, SnowBaseH(SnowVillageC.x, SnowVillageC.y));
            _snowShrineY = Mathf.Max(3f, SnowBaseH(SnowShrineC.x, SnowShrineC.y));
            SnowLayout(ctx);
            SnowTerrain(ctx);
            SnowLakeBuild(ctx);
            SnowWaterfall(ctx);
            var shelter = SnowShrine(ctx, m, systems);
            SnowVillage(ctx, m);
            SnowForest(ctx);
            SnowRocks(ctx);
            SnowDrifts(ctx);
            SnowCrystals(ctx);

            // ---- Meshes (one renderer per material and detail class)
            var kit = ctx.Kit;
            var terrainT = SnowEmit(ctx, "Snow Terrain", "FrostcrownTerrain", ctx.Terrain, kit.Snow, false, true);
            MeshCollider terrainCol = null;
            if (terrainT != null)
            {
                terrainCol = terrainT.gameObject.AddComponent<MeshCollider>();
                terrainCol.sharedMesh = terrainT.GetComponent<MeshFilter>().sharedMesh;
            }
            SnowEmit(ctx, "Rock", "FrostcrownRock", ctx.Rock, kit.Rock, false, true);
            SnowEmit(ctx, "Ice Falls and Crystals", "FrostcrownIce", ctx.Ice, kit.Ice, false, true);
            var lakeT = SnowEmit(ctx, "Frozen Lake Ice", "FrostcrownLake", ctx.Lake, kit.Lake, false, false);
            MeshCollider lakeCol = null;
            if (lakeT != null)
            {
                lakeCol = lakeT.gameObject.AddComponent<MeshCollider>();
                lakeCol.sharedMesh = lakeT.GetComponent<MeshFilter>().sharedMesh;
            }
            SnowEmit(ctx, "Pine Needles", "FrostcrownNeedles", ctx.Needles, kit.Needles, true, true);
            SnowEmit(ctx, "Pine Bark", "FrostcrownBark", ctx.Bark, kit.Bark, true, true);
            SnowEmit(ctx, "Snow Drifts and Caps", "FrostcrownSnowNear", ctx.SnowNear, kit.Snow, true, false);
            SnowEmit(ctx, "Icicles and Small Crystals", "FrostcrownIceNear", ctx.IceNear, kit.Ice, true, false);
            SnowEmit(ctx, "Timber (cabins, lodge, dock)", "FrostcrownTimber", ctx.Wood, kit.Wood, true, true);
            SnowEmit(ctx, "Frostcrown Lantern Glow", "FrostcrownGlow", ctx.Glow, kit.Glow, true, false);
            SnowEmit(ctx, "Shrine Crystal Glow", "FrostcrownCrystalGlow", ctx.CrystalGlow, kit.CrystalGlow, true, false);
            SnowCollider(ctx, "Rocks and Shrine Walls (collider)", ctx.Block);

            // ---- Runtime: cold air, snowfall, footprints, LOD
            var sr = root.gameObject.AddComponent<SnowRegion>();
            sr.detail = ctx.Detail.ToArray();
            sr.detailLights = ctx.Lights.ToArray();
            sr.snowGround = terrainCol != null ? new Collider[] { terrainCol } : new Collider[0];
            sr.iceGround = lakeCol != null ? new Collider[] { lakeCol } : new Collider[0];
            sr.shelters = shelter != null ? new[] { shelter } : new Transform[0];
            sr.shelterRadius = 10.5f;
            sr.fxMaterial = kit.Fx;
            sr.glintMaterial = kit.Glint;
            var prints = root.gameObject.AddComponent<Footprints>();
            prints.material = kit.Print;
            prints.maxPrints = 160;
            prints.life = 30f;
            prints.stride = 100000f; // never stamps on its own: SnowRegion calls Stamp on snow only
            prints.tint = new Color(0.50f, 0.60f, 0.82f, 0.6f);
            prints.printSize = new Vector2(0.17f, 0.29f);
            sr.snowPrints = prints;
            EditorUtility.SetDirty(sr);

            var zone = root.gameObject.AddComponent<SongZone>();
            zone.zoneId = "frostcrown-isles";
            zone.startingSong = 0.85f;
            zone.radius = 230f;

            // Calm water round the isles and at the dock, like the home island.
            var dockCalm = new GameObject("Dock Calm Water").transform;
            dockCalm.SetParent(root, false);
            dockCalm.localPosition = new Vector3(ctx.DockEnd.x, 0f, ctx.DockEnd.y);
            var ocean = Object.FindFirstObjectByType<OceanSystem>();
            if (ocean != null)
            {
                var calm = new List<Transform>();
                if (ocean.calmPoints != null) calm.AddRange(ocean.calmPoints);
                calm.Add(root);
                calm.Add(dockCalm);
                ocean.calmPoints = calm.ToArray();
                EditorUtility.SetDirty(ocean);
            }

            // ---- The hint at home: a signpost by the dock pointing north.
            SnowHomeSign(gen, island, m, kit);

            Vector3 village = ctx.W(new Vector3(SnowVillageC.x, _snowVillageY + 0.1f, SnowVillageC.y - 6f));
            Vector3 dock = ctx.W(new Vector3(ctx.DockLand.x, 0.6f, ctx.DockLand.y + 1f));
            Debug.Log($"[God's Rhythm] Snow world: the Frostcrown Isles at ({SnowCentre.x:0}, {SnowCentre.z:0}), coast radius ~{SnowCoastR:0} m + 2 islets; " +
                      $"{ctx.Tris} triangles in {ctx.Renderers} renderers ({ctx.Detail.Count} LOD detail); {ctx.Pines} pines, {ctx.Boulders} boulders, " +
                      $"{ctx.Drifts} drifts, {ctx.Crystals} crystals, {ctx.Icicles} icicles, {ctx.Cabins} cabins; frozen lake, frozen waterfall, ice shrine " +
                      $"(Heart Container, flags puzzle:frostcrown-shrine / chest:frostcrown-shrine). Village ({village.x:0}, {village.y:0.0}, {village.z:0}), " +
                      $"dock ({dock.x:0}, {dock.y:0.0}, {dock.z:0}).");
        }

        /// <summary>Snow and ice shading, set after BuildLighting (which classifies every Toon material by name).</summary>
        static partial void BuildSnowWorldLate(Mats m)
        {
            var snow = SnowLoadMat("FrostcrownSnowTerrain");
            if (snow != null)
            {
                // Mostly soft, with a share of the toon pass for its crisp cool highlight and rim: soft, faintly sparkly.
                Mats.SetFloat(snow, "_ShadingStyle", 0.7f);
                Mats.SetFloat(snow, "_Wrap", 0.55f);
                Mats.SetFloat(snow, "_Smoothness", 0.34f);
                Mats.SetFloat(snow, "_Specular", 0.9f);
                Mats.SetFloat(snow, "_FresnelSky", 0.35f);
                Mats.SetFloat(snow, "_SoftRim", 0.22f);
                Mats.SetFloat(snow, "_CavityAO", 0.2f);
                Mats.SetFloat(snow, "_TerminatorStrength", 0.08f);
                Mats.SetColor(snow, "_TerminatorColor", new Color(0.75f, 0.85f, 1f));
                Mats.SetColor(snow, "_GroundBounceColor", new Color(0.86f, 0.91f, 1f));
                EditorUtility.SetDirty(snow);
            }
            var ice = SnowLoadMat("FrostcrownIceGlass");
            if (ice != null)
            {
                Mats.SetFloat(ice, "_ShadingStyle", 0.55f);
                Mats.SetFloat(ice, "_Wrap", 0.7f);
                Mats.SetFloat(ice, "_Smoothness", 0.86f);
                Mats.SetFloat(ice, "_Specular", 1.8f);
                Mats.SetFloat(ice, "_FresnelSky", 0.75f);
                Mats.SetFloat(ice, "_SoftRim", 0.35f);
                Mats.SetFloat(ice, "_CavityAO", 0.1f);
                Mats.SetFloat(ice, "_TerminatorStrength", 0.05f);
                Mats.SetColor(ice, "_GroundBounceColor", new Color(0.8f, 0.9f, 1f));
                EditorUtility.SetDirty(ice);
            }
            var needles = SnowLoadMat("FrostcrownPineNeedles");
            if (needles != null)
            {
                Mats.SetFloat(needles, "_TerminatorStrength", 0.12f);
                Mats.SetColor(needles, "_TerminatorColor", new Color(0.8f, 0.85f, 1f));
                EditorUtility.SetDirty(needles);
            }
        }

        private static Material SnowLoadMat(string name) => AssetDatabase.LoadAssetAtPath<Material>(Root + "/Materials/" + name + ".mat");

        // ==================================================================== materials

        private static SnowKit SnowMaterials(Mats m)
        {
            var k = new SnowKit();

            k.Snow = Mats.Toon("FrostcrownSnowTerrain", Color.white, vertexColor: true, outline: false);
            Mats.SetColor(k.Snow, "_ShadeColor", new Color(0.64f, 0.72f, 0.92f));
            Mats.SetFloat(k.Snow, "_BandSoftness", 0.14f);
            Mats.SetFloat(k.Snow, "_BandThreshold", 0.4f);
            Mats.SetFloat(k.Snow, "_AmbientStrength", 0.38f);
            Mats.SetFloat(k.Snow, "_RimStrength", 0.45f);
            Mats.SetColor(k.Snow, "_RimColor", new Color(0.85f, 0.93f, 1f));
            Mats.SetFloat(k.Snow, "_RimPower", 3f);
            Mats.SetFloat(k.Snow, "_SkyRim", 0.35f);
            Mats.SetColor(k.Snow, "_SpecColor", new Color(0.5f, 0.6f, 0.75f));
            Mats.SetFloat(k.Snow, "_SpecSize", 0.12f);
            Mats.SetFloat(k.Snow, "_SpecSoftness", 0.01f);
            Mats.SetFloat(k.Snow, "_Strokes", 0.08f);
            Mats.Paint(k.Snow, 0.05f, 0.6f);

            k.Rock = Mats.Make("FrostcrownRock", "GodsRhythm/Toon", "Universal Render Pipeline/Lit", Color.white);
            k.Rock.CopyPropertiesFromMaterial(m.RockMat);
            Mats.SetFloat(k.Rock, "_OutlineEnabled", 0f);
            Mats.SetColor(k.Rock, "_ShadeColor", new Color(0.46f, 0.50f, 0.66f));
            Mats.SetFloat(k.Rock, "_AmbientStrength", 0.32f);
            Mats.SetFloat(k.Rock, "_Caustics", 0f);
            Mats.SetFloat(k.Rock, "_Strata", 0.8f);
            Mats.SetFloat(k.Rock, "_StrataHeight", 1.4f);
            Mats.SetColor(k.Rock, "_StrataColorA", new Color(0.90f, 0.92f, 0.96f));
            Mats.SetColor(k.Rock, "_StrataColorB", new Color(0.50f, 0.52f, 0.58f));
            Mats.SetFloat(k.Rock, "_CrackStrength", 0.6f);
            Mats.SetFloat(k.Rock, "_MossAmount", 0f);
            EditorUtility.SetDirty(k.Rock);

            // "Glass" in the name: BuildLighting treats it as shiny (high smoothness, Fresnel sky).
            k.Ice = Mats.Toon("FrostcrownIceGlass", Color.white, vertexColor: true, outline: false);
            Mats.SetColor(k.Ice, "_ShadeColor", new Color(0.32f, 0.50f, 0.82f));
            Mats.SetFloat(k.Ice, "_BandSoftness", 0.08f);
            Mats.SetFloat(k.Ice, "_AmbientStrength", 0.5f);
            Mats.SetColor(k.Ice, "_SpecColor", Color.white);
            Mats.SetFloat(k.Ice, "_SpecSize", 0.16f);
            Mats.SetFloat(k.Ice, "_SpecSoftness", 0.005f);
            Mats.SetFloat(k.Ice, "_RimStrength", 0.9f);
            Mats.SetColor(k.Ice, "_RimColor", new Color(0.7f, 0.95f, 1f));
            Mats.SetFloat(k.Ice, "_RimPower", 2.5f);
            Mats.SetFloat(k.Ice, "_SkyRim", 0.5f);

            k.Lake = SnowLakeMaterial();

            // No wind (snow-laden boughs) and no "Leaf"/"Tree" in the name: stays a prop, not translucent foliage.
            k.Needles = Mats.Toon("FrostcrownPineNeedles", Color.white, vertexColor: true, outline: false);
            Mats.SetColor(k.Needles, "_ShadeColor", new Color(0.42f, 0.50f, 0.66f));
            Mats.SetFloat(k.Needles, "_BandSoftness", 0.08f);
            Mats.SetFloat(k.Needles, "_RimStrength", 0.15f);
            Mats.SetFloat(k.Needles, "_AmbientStrength", 0.3f);
            Mats.Paint(k.Needles, 0.08f, 1.2f);

            k.Bark = Mats.Toon("FrostcrownBark", Color.white, vertexColor: true, outline: false);
            Mats.SetColor(k.Bark, "_ShadeColor", new Color(0.42f, 0.38f, 0.5f));

            k.Wood = Mats.Toon("FrostcrownWood", Color.white, vertexColor: true);
            Mats.SetColor(k.Wood, "_ShadeColor", new Color(0.50f, 0.48f, 0.64f));
            Mats.SetFloat(k.Wood, "_OutlineWidth", 0.8f);
            Mats.Paint(k.Wood, 0.1f, 1.2f);

            k.Glow = SilentOrganGlowMaterial("FrostcrownLanternGlow", new Color(1f, 0.68f, 0.32f) * 1.8f, 0.06f, 2f, 0.3f);
            k.CrystalGlow = SilentOrganGlowMaterial("FrostcrownCrystalGlow", new Color(0.45f, 0.85f, 1f) * 1.2f, 0.2f, 1.6f, 1.2f);
            k.Fx = SilentOrganAlphaMaterial("FrostcrownSnowFx", 3010);
            k.Glint = SilentOrganGlowMaterial("FrostcrownGlint", new Color(1.5f, 1.7f, 2.1f), 0f, 0f, 0f);
            k.Print = LifeAlphaMaterial("FrostcrownFootprint", 3002);
            return k;
        }

        /// <summary>Translucent blue lake ice: stock URP Lit set up as a transparent, glossy surface.</summary>
        private static Material SnowLakeMaterial()
        {
            var mat = Mats.Make("FrostcrownLakeIce", "Universal Render Pipeline/Lit", "Universal Render Pipeline/Unlit", new Color(0.62f, 0.82f, 0.96f, 0.62f));
            Mats.SetFloat(mat, "_Surface", 1f);
            Mats.SetFloat(mat, "_Blend", 0f);
            Mats.SetFloat(mat, "_SrcBlend", (float)BlendMode.SrcAlpha);
            Mats.SetFloat(mat, "_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            Mats.SetFloat(mat, "_SrcBlendAlpha", (float)BlendMode.One);
            Mats.SetFloat(mat, "_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
            Mats.SetFloat(mat, "_ZWrite", 0f);
            Mats.SetFloat(mat, "_Cull", 2f);
            Mats.SetFloat(mat, "_AlphaClip", 0f);
            Mats.SetFloat(mat, "_Smoothness", 0.93f);
            Mats.SetFloat(mat, "_Metallic", 0f);
            Mats.SetFloat(mat, "_SpecularHighlights", 1f);
            Mats.SetFloat(mat, "_EnvironmentReflections", 1f);
            mat.SetOverrideTag("RenderType", "Transparent");
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            mat.DisableKeyword("_ALPHAMODULATE_ON");
            mat.DisableKeyword("_ALPHATEST_ON");
            mat.renderQueue = 3001;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        // ==================================================================== output helpers

        private static Transform SnowEmit(SnowCtx ctx, string name, string asset, B b, Material mat, bool detail, bool shadows)
        {
            if (b.V.Count == 0) return null;
            ctx.Tris += b.T.Count / 3;
            var mesh = SaveMesh(b.ToMesh(asset), asset);
            var t = MeshObj(name, ctx.Root, mesh, mat, Vector3.zero, Quaternion.identity, Vector3.one, isStatic: true);
            var r = t.GetComponent<MeshRenderer>();
            if (!shadows) r.shadowCastingMode = ShadowCastingMode.Off;
            if (detail) ctx.Detail.Add(r);
            ctx.Renderers++;
            return t;
        }

        private static void SnowCollider(SnowCtx ctx, string name, B b)
        {
            if (b.V.Count == 0) return;
            var mesh = SaveMesh(b.ToMesh("FrostcrownCollider"), "FrostcrownCollider");
            var go = new GameObject(name);
            go.transform.SetParent(ctx.Root, false);
            go.isStatic = true;
            go.AddComponent<MeshCollider>().sharedMesh = mesh;
        }

        private static GameObject SnowBoxCollider(SnowCtx ctx, string name, Vector3 local, Quaternion rot, Vector3 centre, Vector3 size)
        {
            var go = new GameObject(name);
            go.transform.SetParent(ctx.Root, false);
            go.transform.localPosition = local;
            go.transform.localRotation = rot;
            go.isStatic = true;
            var bc = go.AddComponent<BoxCollider>();
            bc.center = centre;
            bc.size = size;
            return go;
        }

        private static Color SnowC(Color c, float k) => new Color(c.r * k, c.g * k, c.b * k, 1f);

        /// <summary>GLSL-style smoothstep (Mathf.SmoothStep interpolates values instead).</summary>
        private static float SnowSS(float e0, float e1, float x)
        {
            float t = Mathf.Clamp01((x - e0) / (e1 - e0));
            return t * t * (3f - 2f * t);
        }

        // ==================================================================== terrain shape

        private static float SnowCoast(float th) =>
            SnowCoastR * (1f + 0.10f * Mathf.Sin(3f * th + 0.7f) + 0.06f * Mathf.Sin(5f * th + 2.1f) + 0.035f * Mathf.Sin(9f * th + 0.3f));

        /// <summary>Ground height (root-local) before the village and shrine terraces are levelled.</summary>
        private static float SnowBaseH(float x, float z)
        {
            float r = Mathf.Sqrt(x * x + z * z);
            float th = Mathf.Atan2(z, x);
            float rr = r / SnowCoast(th);
            float dome = Mathf.Pow(Mathf.Clamp01(1f - rr * rr), 0.8f);
            float n1 = Mathf.PerlinNoise(x * 0.025f + 11.3f, z * 0.025f + 4.1f) - 0.5f;
            float n2 = Mathf.PerlinNoise(x * 0.08f + 2.7f, z * 0.08f + 19.4f) - 0.5f;
            float h = dome * 11f + (n1 * 5f + n2 * 1.4f) * dome;

            // The north is a high plateau that ends in sea cliffs.
            float north = SnowSS(-12f, 52f, z);
            h += 18f * north;

            // The Frostcrown and its shoulder, with ridged crags.
            Vector2 p = new Vector2(x, z);
            float da = Vector2.Distance(p, SnowPeakA), db = Vector2.Distance(p, SnowPeakB);
            float mount = 46f * Mathf.Exp(-(da * da) / (38f * 38f)) + 28f * Mathf.Exp(-(db * db) / (26f * 26f));
            float ridge = 1f - Mathf.Abs(2f * Mathf.PerlinNoise(x * 0.04f + 5.5f, z * 0.04f + 8.8f) - 1f);
            h += mount + ridge * ridge * 9f * Mathf.Clamp01(mount / 20f);

            // The frozen lake: banks a little above the ice, then a shallow basin. The plateau to the north
            // makes the north bank a curved cliff (the frozen waterfall pours down it).
            float dl = Vector2.Distance(p, SnowLakeC);
            if (dl < SnowLakeR + 7f)
                h = Mathf.Max(h, Mathf.Lerp(SnowIceY + 0.35f, h, SnowSS(SnowLakeR, SnowLakeR + 7f, dl)));
            if (dl < SnowLakeR)
            {
                float q = dl / SnowLakeR;
                float bed = SnowIceY - 0.8f - 1.8f * (1f - q * q);
                h = Mathf.Lerp(h, bed, 1f - SnowSS(SnowLakeR - 3f, SnowLakeR, dl));
            }

            // Coast: gentle beaches in the south, steep cliffs in the north.
            float edge0 = Mathf.Lerp(0.80f, 0.94f, north);
            h = Mathf.Lerp(h, -4.5f, SnowSS(edge0, 1.03f, rr));
            if (rr > 1.03f) h = Mathf.Min(h, -4.5f - Mathf.Min((rr - 1.03f) * 70f, 24f));

            // Islets.
            h = Mathf.Max(h, SnowIslet(x, z, SnowIsletA, 30f, 13f, 0.7f, 3.1f));
            h = Mathf.Max(h, SnowIslet(x, z, SnowIsletB, 24f, 22f, 1.25f, 7.7f));

            // The mesh edge always drops deep (no straight seam in shallow water).
            float e = Mathf.Max(Mathf.Abs(x), Mathf.Abs(z)) / SnowGridHalf;
            if (e > 0.93f) h = Mathf.Min(h, Mathf.Lerp(h, -30f, SnowSS(0.93f, 1f, e)));
            return h;
        }

        private static float SnowIslet(float x, float z, Vector2 c, float radius, float height, float pow, float seed)
        {
            float d = Vector2.Distance(new Vector2(x, z), c);
            float t = 1f - d / radius;
            if (t <= 0f) return -1.4f + t * 22f;
            float n = Mathf.PerlinNoise(x * 0.08f + seed, z * 0.08f - seed) - 0.5f;
            return height * Mathf.Pow(t, pow) + n * 3f * t - 1.4f;
        }

        /// <summary>Ground height (root-local), with the village and shrine terraces levelled.</summary>
        private static float SnowH(float x, float z)
        {
            float h = SnowBaseH(x, z);
            Vector2 p = new Vector2(x, z);
            float dv = Vector2.Distance(p, SnowVillageC);
            if (dv < SnowVillageR + 10f)
            {
                float flat = _snowVillageY + (Mathf.PerlinNoise(x * 0.15f + 2f, z * 0.15f) - 0.5f) * 0.35f;
                h = Mathf.Lerp(h, flat, 1f - SnowSS(SnowVillageR, SnowVillageR + 10f, dv));
            }
            float ds = Vector2.Distance(p, SnowShrineC);
            if (ds < SnowShrineR + 8f) h = Mathf.Lerp(h, _snowShrineY, 1f - SnowSS(SnowShrineR, SnowShrineR + 8f, ds));
            return h;
        }

        private static Vector3 SnowNormal(float x, float z)
        {
            const float e = 0.6f;
            float hx = SnowH(x + e, z) - SnowH(x - e, z);
            float hz = SnowH(x, z + e) - SnowH(x, z - e);
            return new Vector3(-hx, 2f * e, -hz).normalized;
        }

        private static Vector2 SnowEntranceDir() => (SnowVillageC - SnowShrineC).normalized;

        private static float SnowPathDistance(Vector2 q)
        {
            float best = float.PositiveInfinity;
            foreach (var path in _snowPaths)
                for (int i = 0; i + 1 < path.Length; i++)
                {
                    Vector2 a = path[i], b = path[i + 1], ab = b - a;
                    float t = Mathf.Clamp01(Vector2.Dot(q - a, ab) / Mathf.Max(ab.sqrMagnitude, 1e-4f));
                    best = Mathf.Min(best, Vector2.Distance(q, a + ab * t));
                }
            return best;
        }

        private static bool SnowKept(SnowCtx ctx, Vector2 p, float margin)
        {
            foreach (var (c, r) in ctx.Keep)
            {
                float rr = r + margin;
                if ((p - c).sqrMagnitude < rr * rr) return true;
            }
            return false;
        }

        /// <summary>Ground colour: soft blue-white snow, rock on steep slopes, dark shingle at the waterline,
        /// trodden paths, and a deep blue lake bed under the ice.</summary>
        private static Color SnowColour(float x, float y, float z, Vector3 n, bool ground)
        {
            float slope = 1f - n.y;
            float nz = Mathf.PerlinNoise(x * 0.06f + 3.3f, z * 0.06f + 7.1f);
            float fine = Mathf.PerlinNoise(x * 0.31f + 1.7f, z * 0.31f + 50.2f);
            Color snow = Color.Lerp(new Color(0.84f, 0.89f, 0.98f), SnowWhite, SnowSS(0.25f, 0.7f, nz));
            snow = SnowC(snow, 0.97f + 0.05f * fine);
            float strata = Mathf.PerlinNoise(y * 0.55f + x * 0.03f, z * 0.03f + 9f);
            Color rock = Color.Lerp(new Color(0.22f, 0.23f, 0.27f), new Color(0.42f, 0.42f, 0.47f), strata);
            float rockT = SnowSS(0.33f, 0.5f, slope + (fine - 0.5f) * 0.14f);
            Color c = Color.Lerp(snow, rock, rockT);
            if (ground)
            {
                Vector2 p = new Vector2(x, z);
                float pd = SnowPathDistance(p);
                if (pd < 2.4f)
                    c = Color.Lerp(c, SnowC(new Color(0.78f, 0.81f, 0.89f), 0.96f + 0.06f * fine), (1f - SnowSS(1.0f, 2.4f, pd)) * (1f - rockT));
                float dl = Vector2.Distance(p, SnowLakeC);
                if (dl < SnowLakeR + 0.5f && y < SnowIceY - 0.1f)
                    c = Color.Lerp(new Color(0.10f, 0.24f, 0.42f), new Color(0.24f, 0.44f, 0.62f), Mathf.Clamp01((y - (SnowIceY - 2.6f)) / 2.4f));
            }
            if (y < 1.3f)
            {
                float wet = 1f - SnowSS(-0.4f, 1.3f, y);
                c = Color.Lerp(c, SnowC(new Color(0.27f, 0.28f, 0.31f), 0.9f + 0.2f * fine), wet * 0.9f);
            }
            if (y < -0.8f) c = Color.Lerp(c, new Color(0.18f, 0.26f, 0.32f), Mathf.Clamp01((-0.8f - y) / 2.5f));
            c.a = 1f;
            return c;
        }

        private static Color SnowIceColour(Vector3 p, float lift)
        {
            float n = Mathf.PerlinNoise(p.x * 0.3f + 4f, p.z * 0.3f + p.y * 0.2f);
            Color c = Color.Lerp(SnowIceDeep, SnowIcePale, Mathf.Clamp01(n * 0.8f + lift));
            c.a = 1f;
            return c;
        }

        // ==================================================================== layout: dock, paths, keep-outs

        private static void SnowLayout(SnowCtx ctx)
        {
            // The dock: walk south from the village to the waterline.
            Vector2 dir = new Vector2(0f, -1f);
            Vector2 shore = SnowVillageC + dir * 50f;
            for (float s = 0f; s < 200f; s += 0.5f)
            {
                Vector2 p = SnowVillageC + dir * s;
                if (SnowBaseH(p.x, p.y) < 0.15f) { shore = p; break; }
            }
            ctx.DockLand = shore - dir * 3f;
            ctx.DockEnd = shore + dir * 12f;

            Vector2 entrance = SnowShrineC + SnowEntranceDir() * 17f;
            _snowPaths.Clear();
            _snowPaths.Add(new[] { ctx.DockLand, SnowVillageC + new Vector2(0f, -14f), SnowVillageC });
            _snowPaths.Add(new[] { SnowVillageC + new Vector2(-6f, 6f), new Vector2(-18f, -54f), new Vector2(-36f, -36f) });
            _snowPaths.Add(new[] { SnowVillageC + new Vector2(8f, 4f), new Vector2(44f, -56f), entrance });

            ctx.Keep.Add((SnowVillageC, SnowVillageR + 4f));
            ctx.Keep.Add((SnowLakeC, SnowLakeR + 5f));
            ctx.Keep.Add((SnowShrineC, SnowShrineR + 3f));
            ctx.Keep.Add((SnowLakeC + new Vector2(0f, SnowLakeR + 4f), 12f)); // the waterfall and its stream
            ctx.Keep.Add((shore, 7f));
        }

        // ==================================================================== terrain mesh

        private static void SnowTerrain(SnowCtx ctx)
        {
            int n = Mathf.RoundToInt(SnowGridHalf * 2f / SnowCell);
            int row = n + 1;
            var H = new float[row * row];
            for (int j = 0; j <= n; j++)
                for (int i = 0; i <= n; i++)
                    H[j * row + i] = SnowH(-SnowGridHalf + i * SnowCell, -SnowGridHalf + j * SnowCell);

            var idx = new int[row * row];
            for (int k = 0; k < idx.Length; k++) idx[k] = -1;
            var b = ctx.Terrain;

            float Hs(int i, int j) => H[Mathf.Clamp(j, 0, n) * row + Mathf.Clamp(i, 0, n)];
            int Vert(int i, int j)
            {
                int k = j * row + i;
                if (idx[k] >= 0) return idx[k];
                float x = -SnowGridHalf + i * SnowCell, z = -SnowGridHalf + j * SnowCell, h = H[k];
                Vector3 nrm = new Vector3(-(Hs(i + 1, j) - Hs(i - 1, j)), 2f * SnowCell, -(Hs(i, j + 1) - Hs(i, j - 1))).normalized;
                idx[k] = b.Add(new Vector3(x, h, z), nrm, SnowColour(x, h, z, nrm, true));
                return idx[k];
            }

            for (int j = 0; j < n; j++)
                for (int i = 0; i < n; i++)
                {
                    float h0 = H[j * row + i], h1 = H[j * row + i + 1], h2 = H[(j + 1) * row + i], h3 = H[(j + 1) * row + i + 1];
                    if (h0 < -10f && h1 < -10f && h2 < -10f && h3 < -10f) continue; // deep sea floor: never seen
                    int a = Vert(i, j), bb = Vert(i + 1, j), c = Vert(i, j + 1), d = Vert(i + 1, j + 1);
                    // Same winding as IslandGenerator (front faces up).
                    b.Tri(a, c, bb);
                    b.Tri(bb, c, d);
                }
        }

        // ==================================================================== frozen lake

        private static void SnowLakeBuild(SnowCtx ctx)
        {
            float[] radii = { 0f, 0.35f, 0.7f, 1f };
            const int S = 48;
            float R = SnowLakeR + 0.8f;
            Color white = Color.white;
            for (int ri = 0; ri + 1 < radii.Length; ri++)
                for (int s = 0; s < S; s++)
                {
                    float a0 = s / (float)S * Mathf.PI * 2f, a1 = (s + 1) / (float)S * Mathf.PI * 2f;
                    Vector3 d0 = SilentOrganDir(a0), d1 = SilentOrganDir(a1);
                    Vector3 c = new Vector3(SnowLakeC.x, SnowIceY, SnowLakeC.y);
                    Vector3 p00 = c + d0 * (radii[ri] * R), p01 = c + d1 * (radii[ri] * R);
                    Vector3 p11 = c + d1 * (radii[ri + 1] * R), p10 = c + d0 * (radii[ri + 1] * R);
                    SilentOrganQuad(ctx.Lake, p00, p01, p11, p10, Vector3.up, Vector3.up, Vector3.up, Vector3.up, white, white, white, white);
                }

            // Powder blown across the ice, and frozen bubbles seen through it.
            for (int i = 0; i < 9; i++)
            {
                float a = ctx.R(0f, Mathf.PI * 2f), r = Mathf.Sqrt(ctx.R(0f, 1f)) * (SnowLakeR - 5f);
                var p = new Vector3(SnowLakeC.x + Mathf.Cos(a) * r, SnowIceY + 0.01f, SnowLakeC.y + Mathf.Sin(a) * r);
                ctx.SnowNear.Append(PM.Blob(ctx.R(0f, 100f), SnowWhite, SnowShade, 0.2f, 1),
                    Matrix4x4.TRS(p, Quaternion.Euler(0f, SnowWindYaw + ctx.R(-25f, 25f), 0f), new Vector3(ctx.R(1.6f, 3.6f), 0.06f, ctx.R(0.8f, 1.8f))), Color.white);
            }
            for (int i = 0; i < 26; i++)
            {
                float a = ctx.R(0f, Mathf.PI * 2f), r = Mathf.Sqrt(ctx.R(0f, 1f)) * (SnowLakeR - 4f);
                var p = new Vector3(SnowLakeC.x + Mathf.Cos(a) * r, SnowIceY - ctx.R(0.2f, 0.6f), SnowLakeC.y + Mathf.Sin(a) * r);
                float s = ctx.R(0.12f, 0.4f);
                ctx.IceNear.Append(PM.Blob(ctx.R(0f, 100f), Color.white, SnowIcePale, 0.1f, 1),
                    Matrix4x4.TRS(p, Quaternion.identity, new Vector3(s, s * 0.25f, s)), Color.white);
            }
        }

        // ==================================================================== frozen waterfall

        /// <summary>Local z on the cliff profile at x where the ground reaches height y (bisection).</summary>
        private static float SnowSolveZ(float x, float y, float zLow, float zHigh)
        {
            float lo = zLow, hi = zHigh;
            for (int i = 0; i < 18; i++)
            {
                float mid = (lo + hi) * 0.5f;
                if (SnowH(x, mid) < y) lo = mid; else hi = mid;
            }
            return (lo + hi) * 0.5f;
        }

        private static void SnowWaterfall(SnowCtx ctx)
        {
            float fx = SnowLakeC.x;
            float zLow = SnowLakeC.y + SnowLakeR - 6f, zHigh = SnowLakeC.y + SnowLakeR + 4f;

            // Strands of frozen water down the cliff, ending in a frozen splash on the lake.
            for (int s = -3; s <= 3; s++)
            {
                float x = fx + s * 1.3f + ctx.R(-0.3f, 0.3f);
                float top = SnowH(x, zHigh);
                if (top < SnowIceY + 3f) continue;
                int K = Mathf.CeilToInt((top - SnowIceY) / 0.85f);
                float zFoot = zLow;
                for (int k = 0; k <= K; k++)
                {
                    float y = Mathf.Lerp(top - 0.2f, SnowIceY + 0.25f, k / (float)K);
                    float z = SnowSolveZ(x, y, zLow, zHigh);
                    zFoot = z;
                    float w = 1f - Mathf.Abs(s) / 4f;
                    ctx.Ice.Append(PM.Blob(ctx.R(0f, 100f), SnowIcePale, SnowIceDeep, 0.18f, 1),
                        Matrix4x4.TRS(new Vector3(x, y, z - 0.45f), Quaternion.Euler(0f, ctx.R(0f, 360f), 0f),
                            new Vector3(ctx.R(0.7f, 1.0f), ctx.R(1.1f, 1.7f), ctx.R(0.5f, 0.75f) + 0.2f * w)), Color.white);
                }
                ctx.Ice.Append(PM.Blob(ctx.R(0f, 100f), SnowIcePale, SnowIceDeep, 0.2f, 1),
                    Matrix4x4.TRS(new Vector3(x, SnowIceY + 0.1f, zFoot - 1.3f), Quaternion.Euler(0f, ctx.R(0f, 360f), 0f),
                        new Vector3(ctx.R(1.4f, 2.0f), ctx.R(0.35f, 0.5f), ctx.R(1.2f, 1.8f))), Color.white);
            }

            // Icicles fringing the cliff lip on either side.
            for (float ox = -15f; ox <= 15f; ox += 0.8f)
            {
                if (Mathf.Abs(ox) < 4.8f) continue;
                float x = fx + ox;
                float top = SnowH(x, zHigh);
                if (top < SnowIceY + 3.5f) continue;
                float yl = top - 0.6f;
                float z = SnowSolveZ(x, yl, zLow, zHigh);
                SnowIcicle(ctx, ctx.IceNear, new Vector3(x, yl, z - 0.25f), ctx.R(0.5f, 2.2f), ctx.R(0.08f, 0.16f));
            }

            // The frozen stream that fed the fall, winding back up onto the plateau.
            Color ice = new Color(0.72f, 0.87f, 0.98f);
            Vector3 PrevL = Vector3.zero, PrevC = Vector3.zero, PrevR = Vector3.zero;
            for (int i = 0; i <= 22; i++)
            {
                float z = zHigh - 0.6f + i * 1.5f;
                float x = fx + Mathf.Sin(i * 0.35f) * 2.2f;
                float x2 = fx + Mathf.Sin((i + 1) * 0.35f) * 2.2f;
                Vector2 t = new Vector2(x2 - x, 1.5f).normalized;
                Vector2 side = new Vector2(t.y, -t.x) * 1.3f;
                Vector3 L = new Vector3(x - side.x, 0f, z - side.y), C = new Vector3(x, 0f, z), R = new Vector3(x + side.x, 0f, z + side.y);
                L.y = SnowH(L.x, L.z) + 0.07f; C.y = SnowH(C.x, C.z) + 0.07f; R.y = SnowH(R.x, R.z) + 0.07f;
                if (i > 0)
                {
                    Vector3 nA = SnowNormal(C.x, C.z), nB = SnowNormal(PrevC.x, PrevC.z);
                    SilentOrganQuad(ctx.Ice, PrevL, PrevC, C, L, nB, nB, nA, nA, ice, ice, ice, ice);
                    SilentOrganQuad(ctx.Ice, PrevC, PrevR, R, C, nB, nB, nA, nA, ice, ice, ice, ice);
                }
                PrevL = L; PrevC = C; PrevR = R;
            }
        }

        // ==================================================================== shapes

        /// <summary>A faceted prism along axis (an ice crystal or column), optionally ending in a point.</summary>
        private static void SnowPrism(B b, Vector3 basePos, Vector3 axis, float len, float rad, int sides, Color c0, Color c1, float tipFrac, float twist)
        {
            axis = SilentOrganSafe(axis, Vector3.up);
            Vector3 u = SilentOrganSafe(Vector3.Cross(axis, Mathf.Abs(axis.y) < 0.9f ? Vector3.up : Vector3.right), Vector3.right);
            Vector3 v = Vector3.Cross(axis, u);
            float body = len * (1f - Mathf.Clamp01(tipFrac));
            Vector3 top = basePos + axis * body, tip = basePos + axis * len;
            for (int s = 0; s < sides; s++)
            {
                float a0 = s / (float)sides * Mathf.PI * 2f + twist, a1 = (s + 1) / (float)sides * Mathf.PI * 2f + twist;
                Vector3 d0 = u * Mathf.Cos(a0) + v * Mathf.Sin(a0), d1 = u * Mathf.Cos(a1) + v * Mathf.Sin(a1);
                Vector3 outN = SilentOrganSafe(d0 + d1, d0);
                Vector3 b0 = basePos + d0 * rad, b1 = basePos + d1 * rad;
                Vector3 t0 = top + d0 * (rad * 0.94f), t1 = top + d1 * (rad * 0.94f);
                if (body > 1e-3f) SilentOrganQuad(b, b0, b1, t1, t0, outN, outN, outN, outN, c0, c0, c1, c1);
                if (tipFrac > 1e-3f) SilentOrganTri(b, t0, t1, tip, outN + axis * 0.6f, c1);
                else SilentOrganTri(b, top, t0, t1, axis, c1);
            }
        }

        private static void SnowIcicle(SnowCtx ctx, B b, Vector3 top, float len, float rad)
        {
            SnowPrism(b, top, Vector3.down, len, rad, 5, SnowIcePale, SnowIceDeep, 0.75f, ctx.R(0f, 1f));
            ctx.Icicles++;
        }

        private static void SnowCrystalCluster(SnowCtx ctx, B b, Vector3 local, float scale, int count)
        {
            for (int i = 0; i < count; i++)
            {
                Vector3 tilt = new Vector3(ctx.R(-1f, 1f), 0f, ctx.R(-1f, 1f)) * (i == 0 ? 0.15f : 0.55f);
                Vector3 axis = (Vector3.up + tilt).normalized;
                float len = scale * (i == 0 ? 1f : ctx.R(0.45f, 0.85f));
                float rad = len * ctx.R(0.13f, 0.2f);
                Vector3 basePos = local + new Vector3(ctx.R(-1f, 1f), 0f, ctx.R(-1f, 1f)) * scale * 0.22f - axis * len * 0.12f;
                SnowPrism(b, basePos, axis, len, rad, 6, SnowIceDeep, SnowIcePale, 0.3f, ctx.R(0f, 1f));
                ctx.Crystals++;
            }
        }

        private static void SnowPine(SnowCtx ctx, Vector3 at, float h, float seed)
        {
            var needles = new B();
            var caps = new B();
            var bark = new B();
            Color barkA = new Color(0.30f, 0.21f, 0.16f), barkB = new Color(0.42f, 0.30f, 0.21f);
            Color top = SnowC(new Color(0.17f, 0.33f, 0.27f), ctx.R(0.9f, 1.1f)), rim = SnowC(new Color(0.09f, 0.20f, 0.18f), ctx.R(0.9f, 1.1f));
            bark.Append(PM.Trunk(h * 0.92f, 0.11f + h * 0.012f, 0.05f, 0.15f, seed, barkA, barkB, 6, 3), Matrix4x4.identity, Color.white);
            int tiers = h > 6.5f ? 5 : 4;
            for (int k = 0; k < tiers; k++)
            {
                float u = k / (float)tiers;
                float rad = Mathf.Lerp(h * 0.33f, h * 0.1f, u) * ctx.R(0.9f, 1.08f);
                float tH = rad * 1.15f;
                float y = Mathf.Lerp(h * 0.2f, h * 0.78f, u);
                float yaw = ctx.R(0f, 360f);
                needles.Append(PM.ConeTier(rad, tH, seed + k, top, rim, 8), Matrix4x4.TRS(new Vector3(0f, y, 0f), Quaternion.Euler(0f, yaw, 0f), Vector3.one), Color.white);
                // A snow cap riding on the tier: narrower and a touch higher, so the green hem shows below it.
                caps.Append(PM.ConeTier(rad * 0.8f, tH * 0.84f, seed + k + 0.5f, SnowWhite, SnowShade, 8),
                    Matrix4x4.TRS(new Vector3(0f, y + tH * 0.24f, 0f), Quaternion.Euler(0f, yaw + 20f, 0f), Vector3.one), Color.white);
            }
            var M = Matrix4x4.TRS(at, Quaternion.Euler(ctx.R(-3f, 3f), ctx.R(0f, 360f), ctx.R(-3f, 3f)), Vector3.one);
            ctx.Needles.Append(needles, M, Color.white);
            ctx.SnowNear.Append(caps, M, Color.white);
            ctx.Bark.Append(bark, M, Color.white);
            ctx.Pines++;
        }

        // ==================================================================== the frozen shrine

        /// <summary>The ice grotto: returns its shelter anchor (no snowfall inside).</summary>
        private static Transform SnowShrine(SnowCtx ctx, Mats m, GameObject systems)
        {
            Vector3 C = new Vector3(SnowShrineC.x, _snowShrineY, SnowShrineC.y);
            Vector2 e2 = SnowEntranceDir();
            Vector3 e = new Vector3(e2.x, 0f, e2.y);
            Vector3 right = Vector3.Cross(Vector3.up, e).normalized;
            const int K = 32, J = 9;
            const float Ro = 13f, Ho = 10.5f, Ri = 10f, Hi = 7.8f, archTop = 4.0f, gapHalf = 17f;
            float thE = Mathf.Atan2(e.x, e.z) * Mathf.Rad2Deg; // same convention as SilentOrganDir

            var O = new Vector3[K, J + 1];
            var I = new Vector3[K, J + 1];
            var ON = new Vector3[K, J + 1];
            var IN = new Vector3[K, J + 1];
            for (int k = 0; k < K; k++)
                for (int j = 0; j <= J; j++)
                {
                    float th = k / (float)K * Mathf.PI * 2f, phi = j / (float)J * Mathf.PI * 0.5f;
                    Vector3 d = SilentOrganDir(th);
                    float cp = Mathf.Cos(phi), sp = Mathf.Sin(phi);
                    float lump = j < J ? 1f + 0.16f * (Mathf.PerlinNoise(k * 0.41f + 2.1f, j * 0.53f + 5.3f) - 0.5f) : 1f;
                    float ilump = j < J ? 1f + 0.08f * (Mathf.PerlinNoise(k * 0.6f + 9.1f, j * 0.7f + 1.3f) - 0.5f) : 1f;
                    O[k, j] = C + d * (Ro * cp * lump) + Vector3.up * (-1.2f + (Ho + 1.2f) * sp);
                    I[k, j] = C + d * (Ri * cp * ilump) + Vector3.up * (-0.3f + (Hi + 0.3f) * sp);
                    ON[k, j] = SilentOrganSafe(d * (cp / Ro) + Vector3.up * (sp / Ho), Vector3.up);
                    IN[k, j] = -SilentOrganSafe(d * (cp / Ri) + Vector3.up * (sp / Hi), Vector3.up);
                }

            bool Skip(int k, int j)
            {
                if (j < 0 || j >= J) return false;
                k = ((k % K) + K) % K;
                float thc = (k + 0.5f) / K * 360f;
                if (Mathf.Abs(Mathf.DeltaAngle(thc, thE)) >= gapHalf) return false;
                float mid = (I[k, j].y + I[k, j + 1].y) * 0.5f - C.y;
                return mid < archTop;
            }

            var outer = new B();
            var inner = new B();
            for (int k = 0; k < K; k++)
                for (int j = 0; j < J; j++)
                {
                    if (Skip(k, j)) continue;
                    int k1 = (k + 1) % K;
                    Vector3 a = O[k, j], b = O[k1, j], c = O[k1, j + 1], d = O[k, j + 1];
                    SilentOrganQuad(outer, a, b, c, d, ON[k, j], ON[k1, j], ON[k1, j + 1], ON[k, j + 1],
                        SnowColour(a.x, a.y, a.z, ON[k, j], false), SnowColour(b.x, b.y, b.z, ON[k1, j], false),
                        SnowColour(c.x, c.y, c.z, ON[k1, j + 1], false), SnowColour(d.x, d.y, d.z, ON[k, j + 1], false));
                    Vector3 ia = I[k, j], ib = I[k1, j], ic = I[k1, j + 1], id = I[k, j + 1];
                    SilentOrganQuad(inner, ia, ib, ic, id, IN[k, j], IN[k1, j], IN[k1, j + 1], IN[k, j + 1],
                        SnowIceColour(ia, (ia.y - C.y) / Hi * 0.4f), SnowIceColour(ib, (ib.y - C.y) / Hi * 0.4f),
                        SnowIceColour(ic, (ic.y - C.y) / Hi * 0.4f), SnowIceColour(id, (id.y - C.y) / Hi * 0.4f));
                }

            // Thick ice faces round the doorway, joining the outer and inner shells.
            Color frame = new Color(0.62f, 0.82f, 0.97f);
            for (int k = 0; k < K; k++)
                for (int j = 0; j < J; j++)
                {
                    if (!Skip(k, j)) continue;
                    int k1 = (k + 1) % K, km = (k - 1 + K) % K;
                    Vector3 hole = (O[k, j] + O[k1, j] + O[k1, j + 1] + O[k, j + 1] + I[k, j] + I[k1, j] + I[k1, j + 1] + I[k, j + 1]) / 8f;
                    if (!Skip(km, j)) SnowBridge(inner, O[k, j], O[k, j + 1], I[k, j + 1], I[k, j], hole, frame);
                    if (!Skip(k1, j)) SnowBridge(inner, O[k1, j], O[k1, j + 1], I[k1, j + 1], I[k1, j], hole, frame);
                    if (!Skip(k, j + 1))
                    {
                        SnowBridge(inner, O[k, j + 1], O[k1, j + 1], I[k1, j + 1], I[k, j + 1], hole, frame);
                        // Icicles from the lintel, inside and out.
                        for (float t = 0.1f; t < 1f; t += 0.22f)
                        {
                            SnowIcicle(ctx, ctx.IceNear, Vector3.Lerp(I[k, j + 1], I[k1, j + 1], t) + Vector3.down * 0.05f, ctx.R(0.3f, 1.0f), ctx.R(0.06f, 0.11f));
                            SnowIcicle(ctx, ctx.IceNear, Vector3.Lerp(O[k, j + 1], O[k1, j + 1], t) + Vector3.down * 0.05f, ctx.R(0.4f, 1.4f), ctx.R(0.07f, 0.13f));
                        }
                    }
                }

            ctx.Terrain.Append(outer, Matrix4x4.identity, Color.white); // shares the terrain's material and collider
            ctx.Ice.Append(inner, Matrix4x4.identity, Color.white);
            ctx.Block.Append(inner, Matrix4x4.identity, Color.white);

            // A polished ice floor.
            float[] fr = { 0f, 0.5f, 1f };
            const int FS = 32;
            Color floorCol = new Color(0.70f, 0.86f, 0.98f);
            for (int ri = 0; ri + 1 < fr.Length; ri++)
                for (int s = 0; s < FS; s++)
                {
                    Vector3 d0 = SilentOrganDir(s / (float)FS * Mathf.PI * 2f), d1 = SilentOrganDir((s + 1) / (float)FS * Mathf.PI * 2f);
                    Vector3 c0 = C + Vector3.up * 0.04f;
                    float r0 = fr[ri] * Ri * 0.92f, r1 = fr[ri + 1] * Ri * 0.92f;
                    SilentOrganQuad(ctx.Ice, c0 + d0 * r0, c0 + d1 * r0, c0 + d1 * r1, c0 + d0 * r1, Vector3.up, Vector3.up, Vector3.up, Vector3.up,
                        floorCol, floorCol, floorCol, floorCol);
                }

            // Crystals guarding the doorway; glowing crystals round the inner wall.
            foreach (float s in new[] { -1f, 1f })
                SnowCrystalCluster(ctx, ctx.Ice, C + e * (Ro + 1.8f) + right * (s * 4.6f), 2.8f, 5);
            foreach (float a in new[] { 135f, 165f, 195f, 225f })
            {
                Vector3 dir = Quaternion.Euler(0f, a, 0f) * e;
                SnowCrystalCluster(ctx, ctx.CrystalGlow, C + dir * (Ri - 1.6f), 1.4f, 4);
            }

            var shrineT = new GameObject("Frozen Shrine").transform;
            shrineT.SetParent(ctx.Root, false);

            // ---- The sealed chest (a Heart Container) against the back wall, facing the doorway.
            var kit = SnowChestKit(m, systems);
            var chest = InteractablesChest(shrineT, "frostcrown-shrine", ctx.W(C - e * 4.8f + Vector3.up * 0.04f), Quaternion.LookRotation(e),
                ChestContents.HeartContainer, 1, true, m, kit, plinth: true);
            chest.lockedMessage = "Frost binds the lid fast.\nThe ice pillars hum a tune... perhaps they want it sung back.";

            // ---- Three ice song pillars: ring them back in order (A, G, C) to thaw the seal.
            var puzzleGo = new GameObject("Frost Song Pillars");
            puzzleGo.transform.SetParent(shrineT, false);
            puzzleGo.transform.position = ctx.W(C);
            var puzzle = puzzleGo.AddComponent<IslandPuzzle>();
            Base[] notes = { Base.G, Base.A, Base.C };
            var pillars = new IslandPuzzle.Pillar[notes.Length];
            Mesh crystalMesh = kit.Pickups != null ? kit.Pickups.shardMesh : null;
            Color stone = new Color(0.55f, 0.57f, 0.62f), stoneDark = new Color(0.36f, 0.37f, 0.42f);
            for (int i = 0; i < notes.Length; i++)
            {
                var col = BaseCol(notes[i]);
                var noteMat = Mats.Toon("FrostPillarCrystal" + notes[i], col, outline: false);
                Mats.SetColor(noteMat, "_SpecColor", Color.white);
                Mats.SetFloat(noteMat, "_SpecSize", 0.1f);
                Mats.SetFloat(noteMat, "_RimStrength", 0.6f);
                var glowMat = Mats.Make("FrostPillarGlow" + notes[i], "GodsRhythm/HelixGlow", "Universal Render Pipeline/Unlit", new Color(col.r * 0.75f, col.g * 0.75f, col.b * 0.75f, 1f));
                Mats.SetFloat(glowMat, "_PulseAmount", 0.2f);
                Mats.SetFloat(glowMat, "_PulseSpeed", 5f);

                Vector3 local = C - e * 1.4f + right * ((i - 1) * 3.2f);
                var pr = new GameObject("Pillar " + notes[i]).transform;
                pr.SetParent(puzzleGo.transform, false);
                pr.position = ctx.W(local);
                var bc = pr.gameObject.AddComponent<BoxCollider>();
                bc.center = new Vector3(0f, 1.2f, 0f);
                bc.size = new Vector3(0.9f, 2.4f, 0.9f);

                SilentOrganBox(ctx.Rock, local + Vector3.up * 0.15f, new Vector3(1.0f, 0.3f, 1.0f), Quaternion.identity, stone, stoneDark);
                SnowPrism(ctx.Ice, local + Vector3.up * 0.28f, Vector3.up, 2.1f, 0.4f, 6, SnowIceDeep, SnowIcePale, 0f, i * 0.4f);
                SnowPrism(ctx.Ice, local + Vector3.up * 1.5f, Vector3.up, 0.14f, 0.45f, 6, SnowC(col, 0.8f), SnowC(col, 0.8f), 0f, i * 0.4f);

                Transform crystal = crystalMesh != null
                    ? MeshObj("Crystal", pr, crystalMesh, noteMat, new Vector3(0f, 2.85f, 0f), Quaternion.identity, Vector3.one * 0.4f, isStatic: false)
                    : Prim(PrimitiveType.Cube, "Crystal", pr, new Vector3(0f, 2.85f, 0f), new Vector3(0.3f, 0.5f, 0.3f), noteMat);
                var glow = Prim(PrimitiveType.Sphere, "Glow", pr, new Vector3(0f, 2.85f, 0f), Vector3.one * 1.3f, glowMat);
                glow.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
                pillars[i] = new IslandPuzzle.Pillar { root = pr, note = notes[i], crystal = crystal, glow = glow };
            }
            puzzle.puzzleId = "frostcrown-shrine";
            puzzle.pillars = pillars;
            puzzle.order = new[] { 1, 0, 2 }; // A, G, C
            puzzle.chest = chest;
            puzzle.hearRadius = 9f;
            EditorUtility.SetDirty(puzzle);

            // ---- Cold blue light inside (on only when the camera is near).
            var lgo = new GameObject("Shrine Light");
            lgo.transform.SetParent(shrineT, false);
            lgo.transform.position = ctx.W(C + Vector3.up * 4.5f);
            var light = lgo.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = new Color(0.55f, 0.8f, 1f);
            light.range = 15f;
            light.intensity = 1.8f;
            light.shadows = LightShadows.None;
            ctx.Lights.Add(light);

            var shelter = new GameObject("Shrine Shelter (no snowfall)").transform;
            shelter.SetParent(shrineT, false);
            shelter.position = ctx.W(C + Vector3.up * 2f);
            return shelter;
        }

        private static void SnowBridge(B b, Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, Vector3 hole, Color col)
        {
            Vector3 mid = (p0 + p1 + p2 + p3) * 0.25f;
            SilentOrganFace(b, p0, p1, p2, p3, hole - mid, col);
        }

        /// <summary>The chest materials Interactables made (reloaded), with fallbacks.</summary>
        private static InteractablesKit SnowChestKit(Mats m, GameObject systems)
        {
            var gold = SnowLoadMat("ChestGold");
            if (gold == null)
            {
                gold = Mats.Toon("ChestGold", new Color(0.98f, 0.78f, 0.32f));
                Mats.SetColor(gold, "_ShadeColor", new Color(0.72f, 0.48f, 0.3f));
                Mats.SetColor(gold, "_SpecColor", new Color(1f, 0.96f, 0.82f));
                Mats.SetFloat(gold, "_SpecSize", 0.1f);
                Mats.SetFloat(gold, "_RimStrength", 0.4f);
            }
            var glow = SnowLoadMat("ChestGlow");
            if (glow == null)
            {
                glow = Mats.Make("ChestGlow", "GodsRhythm/HelixGlow", "Universal Render Pipeline/Unlit", new Color(1f, 0.78f, 0.4f));
                Mats.SetFloat(glow, "_PulseAmount", 0.15f);
                Mats.SetFloat(glow, "_PulseSpeed", 3f);
                Mats.SetFloat(glow, "_Intensity", 1.1f);
            }
            var stoneDark = SnowLoadMat("ShrineStoneDark");
            if (stoneDark == null) stoneDark = m.Stone;
            return new InteractablesKit
            {
                Gold = gold,
                Glow = glow,
                StoneDark = stoneDark,
                Pickups = systems != null ? systems.GetComponent<PickupSettings>() : null,
            };
        }

        // ==================================================================== the village and the dock

        private static Quaternion SnowFace(Vector3 at, Vector3 lookAt)
        {
            Vector3 f = lookAt - at;
            f.y = 0f;
            if (f.sqrMagnitude < 1e-4f) f = Vector3.back;
            return Quaternion.LookRotation(-f.normalized, Vector3.up); // the door (local -Z) faces lookAt
        }

        private static Vector3 SnowGround(float x, float z) => new Vector3(x, SnowH(x, z), z);

        private static void SnowVillage(SnowCtx ctx, Mats m)
        {
            Vector3 V = SnowGround(SnowVillageC.x, SnowVillageC.y);

            // The old lodge and three cabins round a little square.
            var spots = new[]
            {
                (new Vector2(0f, 11f), 8f, 6f, 3.0f, 2.4f, true),
                (new Vector2(-14f, -1f), 5f, 4f, 2.4f, 1.9f, false),
                (new Vector2(14f, -3f), 5.4f, 4.2f, 2.4f, 2.0f, false),
                (new Vector2(-8f, -14f), 4.6f, 3.8f, 2.2f, 1.8f, false),
            };
            foreach (var (off, w, d, wallH, rise, lodge) in spots)
            {
                Vector3 p = SnowGround(SnowVillageC.x + off.x, SnowVillageC.y + off.y);
                SnowCabin(ctx, p, SnowFace(p, V), w, d, wallH, rise, lodge);
            }

            // Lanterns round the square.
            SnowLantern(ctx, SnowGround(V.x - 5f, V.z + 5f), 180f);
            SnowLantern(ctx, SnowGround(V.x + 5f, V.z + 5f), 180f);
            SnowLantern(ctx, SnowGround(V.x - 5f, V.z - 6f), 0f);
            SnowLantern(ctx, SnowGround(V.x + 5f, V.z - 6f), 0f);

            // A cold fire pit in the middle, snowed over.
            for (int i = 0; i < 9; i++)
            {
                float a = i / 9f * Mathf.PI * 2f;
                Vector3 p = V + new Vector3(Mathf.Cos(a) * 1.1f, -0.05f, Mathf.Sin(a) * 1.1f);
                ctx.Rock.Append(PM.Rock(ctx.R(0f, 100f), new Color(0.5f, 0.5f, 0.54f), new Color(0.26f, 0.27f, 0.3f), 0.3f),
                    Matrix4x4.TRS(p, Quaternion.Euler(0f, ctx.R(0f, 360f), 0f), Vector3.one * ctx.R(0.3f, 0.42f)), Color.white);
            }
            Color char0 = new Color(0.12f, 0.1f, 0.1f);
            for (int i = 0; i < 3; i++)
                SilentOrganBox(ctx.Wood, V + new Vector3(0f, 0.08f, 0f), new Vector3(1.2f, 0.12f, 0.14f), Quaternion.Euler(0f, i * 60f, 0f), char0, char0);
            ctx.SnowNear.Append(PM.Blob(3f, SnowWhite, SnowShade, 0.15f, 1), Matrix4x4.TRS(V + Vector3.up * 0.05f, Quaternion.identity, new Vector3(0.75f, 0.22f, 0.75f)), Color.white);

            // Woodpiles, a sled, a snowed-in fence.
            SnowWoodpile(ctx, SnowGround(V.x + 6.4f, V.z + 9f), 0f);
            SnowWoodpile(ctx, SnowGround(V.x - 17.5f, V.z + 2f), 80f);
            SnowSled(ctx, SnowGround(V.x + 3f, V.z - 6.5f), 25f);
            SnowFence(ctx, new Vector2(V.x - 20f, V.z - 10f), new Vector2(V.x - 21f, V.z + 9f));
            SnowFence(ctx, new Vector2(V.x + 19f, V.z + 6f), new Vector2(V.x + 20f, V.z - 10f));

            // A signpost where the dock path enters the village.
            Vector3 sg = SnowGround(V.x + 2.6f, V.z - 16f);
            SnowSignpost(ctx.Root, ctx.W(sg), Vector3.forward, "FROSTCROWN\nLODGE",
                "The signpost reads: \"Frostcrown Lodge. Keep the fire banked.\"\nUnderneath, in newer letters: \"Gone south till the thaw.\"",
                ctx.Kit.Wood, m, true, "Signpost (lodge)");

            SnowDock(ctx, m);
        }

        private static void SnowCabin(SnowCtx ctx, Vector3 local, Quaternion rot, float w, float d, float wallH, float rise, bool lodge)
        {
            var wood = new B();
            var snow = new B();
            var glow = new B();
            var ice = new B();
            Color logA = new Color(0.48f, 0.33f, 0.22f), logB = new Color(0.40f, 0.27f, 0.18f);
            Color dark = new Color(0.25f, 0.17f, 0.12f), stone = new Color(0.46f, 0.46f, 0.5f);
            Color roofTop = new Color(0.34f, 0.24f, 0.18f), roofEdge = new Color(0.24f, 0.17f, 0.12f);
            Color warm = new Color(1f, 0.85f, 0.6f);
            var id = Quaternion.identity;

            SilentOrganBox(wood, new Vector3(0f, -0.05f, 0f), new Vector3(w + 0.5f, 0.6f, d + 0.5f), id, stone, SnowC(stone, 0.8f));
            const float logH = 0.3f;
            int rows = Mathf.CeilToInt(wallH / logH);
            for (int i = 0; i < rows; i++)
            {
                float y = 0.25f + i * logH + logH * 0.5f;
                Color c = (i & 1) == 0 ? logA : logB;
                foreach (float sz in new[] { -1f, 1f })
                    SilentOrganBox(wood, new Vector3(0f, y, sz * d * 0.5f), new Vector3(w + 0.36f, logH * 0.9f, 0.3f), id, c, SnowC(c, 0.85f));
                if (i < rows - 1)
                    foreach (float sx in new[] { -1f, 1f })
                        SilentOrganBox(wood, new Vector3(sx * w * 0.5f, y + logH * 0.5f, 0f), new Vector3(0.3f, logH * 0.9f, d + 0.36f), id, SnowC(c, 0.95f), SnowC(c, 0.8f));
            }
            float top = 0.25f + rows * logH;

            // Door (front, local -Z), glowing windows, snowy sills.
            SilentOrganBox(wood, new Vector3(0f, 0.25f + 0.9f, -d * 0.5f - 0.17f), new Vector3(0.95f, 1.8f, 0.06f), id, dark, dark);
            foreach (float sx in new[] { -1f, 1f })
            {
                SilentOrganBox(glow, new Vector3(sx * (w * 0.5f + 0.16f), 0.25f + 1.4f, 0f), new Vector3(0.05f, 0.55f, 0.7f), id, warm, warm);
                SilentOrganBox(snow, new Vector3(sx * (w * 0.5f + 0.2f), 0.25f + 1.06f, 0f), new Vector3(0.16f, 0.07f, 0.85f), id, SnowWhite, SnowShade);
            }
            if (lodge)
                foreach (float sx in new[] { -1f, 1f })
                    SilentOrganBox(glow, new Vector3(sx * w * 0.3f, 0.25f + 1.5f, -d * 0.5f - 0.16f), new Vector3(0.8f, 0.6f, 0.05f), id, warm, warm);

            // Roof with a thick blanket of snow, gable ends, icicles on the eaves.
            wood.Append(PM.GableRoof(w + 1.0f, d + 1.0f, rise, 0.16f, roofTop, roofEdge), Matrix4x4.Translate(new Vector3(0f, top, 0f)), Color.white);
            wood.Append(PM.GableWall(w + 0.3f, rise * 0.97f, d, logA), Matrix4x4.Translate(new Vector3(0f, top, 0f)), Color.white);
            snow.Append(PM.GableRoof(w + 1.1f, d + 0.9f, rise, 0.24f, SnowWhite, SnowShade), Matrix4x4.Translate(new Vector3(0f, top + 0.16f, 0f)), Color.white);
            foreach (float sx in new[] { -1f, 1f })
                for (float z = -d * 0.5f - 0.4f; z <= d * 0.5f + 0.4f; z += 0.33f)
                    if (ctx.R(0f, 1f) < 0.65f)
                        SnowIcicle(ctx, ice, new Vector3(sx * ((w + 1.0f) * 0.5f - 0.05f), top - 0.17f, z), ctx.R(0.15f, 0.65f), ctx.R(0.035f, 0.07f));

            // Chimney with a snow cap.
            float chH = rise * 1.1f + 0.8f;
            Vector3 ch = new Vector3(w * 0.22f, top + rise * 0.55f, d * 0.18f);
            SilentOrganBox(wood, ch, new Vector3(0.62f, chH, 0.62f), id, stone, SnowC(stone, 0.75f));
            SilentOrganBox(snow, ch + Vector3.up * (chH * 0.5f + 0.05f), new Vector3(0.72f, 0.12f, 0.72f), id, SnowWhite, SnowShade);

            // Snow banked against the back wall.
            snow.Append(PM.Blob(ctx.R(0f, 100f), SnowWhite, SnowShade, 0.15f, 1),
                Matrix4x4.TRS(new Vector3(0f, 0.1f, d * 0.5f + 0.45f), id, new Vector3(w * 0.55f, 0.75f, 0.9f)), Color.white);

            float colH = top + rise;
            if (lodge)
            {
                // A porch across the front.
                SilentOrganBox(wood, new Vector3(0f, 0.16f, -d * 0.5f - 1.0f), new Vector3(w, 0.18f, 1.8f), id, logA, logB);
                foreach (float sx in new[] { -1f, 1f })
                {
                    SilentOrganBox(wood, new Vector3(sx * (w * 0.5f - 0.15f), 1.3f, -d * 0.5f - 1.75f), new Vector3(0.16f, 2.3f, 0.16f), id, logA, logB);
                    snow.Append(PM.Blob(ctx.R(0f, 100f), SnowWhite, SnowShade, 0.15f, 1),
                        Matrix4x4.TRS(new Vector3(sx * (w * 0.5f - 0.7f), 0.28f, -d * 0.5f - 1.6f), id, new Vector3(0.8f, 0.3f, 0.5f)), Color.white);
                }
                SilentOrganBox(wood, new Vector3(0f, 2.5f, -d * 0.5f - 1.75f), new Vector3(w, 0.16f, 0.18f), id, logA, logB);
            }

            var M = Matrix4x4.TRS(local, rot, Vector3.one);
            ctx.Wood.Append(wood, M, Color.white);
            ctx.SnowNear.Append(snow, M, Color.white);
            ctx.Glow.Append(glow, M, Color.white);
            ctx.IceNear.Append(ice, M, Color.white);

            SnowBoxCollider(ctx, lodge ? "Lodge (collider)" : "Cabin (collider)", local, rot, new Vector3(0f, colH * 0.5f, 0f), new Vector3(w + 0.4f, colH, d + 0.4f));
            if (lodge)
                SnowBoxCollider(ctx, "Lodge Porch (collider)", local, rot, new Vector3(0f, 0.12f, -d * 0.5f - 1.0f), new Vector3(w, 0.18f, 1.8f));
            ctx.Cabins++;
        }

        private static void SnowLantern(SnowCtx ctx, Vector3 local, float yaw)
        {
            var w = new B();
            var g = new B();
            var s = new B();
            var id = Quaternion.identity;
            Color post = new Color(0.36f, 0.25f, 0.18f), iron = new Color(0.16f, 0.16f, 0.18f);
            SilentOrganBox(w, new Vector3(0f, 1.1f, 0f), new Vector3(0.14f, 2.4f, 0.14f), id, post, SnowC(post, 0.8f));
            SilentOrganBox(w, new Vector3(0f, 2.2f, 0.28f), new Vector3(0.08f, 0.08f, 0.56f), id, post, post);
            SilentOrganBox(w, new Vector3(0f, 1.82f, 0.5f), new Vector3(0.3f, 0.06f, 0.3f), id, iron, iron);
            SilentOrganBox(w, new Vector3(0f, 2.1f, 0.5f), new Vector3(0.34f, 0.06f, 0.34f), id, iron, iron);
            foreach (float sx in new[] { -1f, 1f })
                foreach (float sz in new[] { -1f, 1f })
                    SilentOrganBox(w, new Vector3(sx * 0.13f, 1.96f, 0.5f + sz * 0.13f), new Vector3(0.03f, 0.26f, 0.03f), id, iron, iron);
            g.Append(PM.Blob(ctx.R(0f, 100f), new Color(1f, 0.85f, 0.55f), new Color(1f, 0.7f, 0.4f), 0.05f, 1),
                Matrix4x4.TRS(new Vector3(0f, 1.96f, 0.5f), id, Vector3.one * 0.11f), Color.white);
            SilentOrganBox(s, new Vector3(0f, 2.15f, 0.5f), new Vector3(0.32f, 0.05f, 0.32f), id, SnowWhite, SnowShade);
            SilentOrganBox(s, new Vector3(0f, 2.33f, 0f), new Vector3(0.18f, 0.06f, 0.18f), id, SnowWhite, SnowShade);
            var M = Matrix4x4.TRS(local, Quaternion.Euler(0f, yaw, 0f), Vector3.one);
            ctx.Wood.Append(w, M, Color.white);
            ctx.Glow.Append(g, M, Color.white);
            ctx.SnowNear.Append(s, M, Color.white);
        }

        private static void SnowWoodpile(SnowCtx ctx, Vector3 local, float yaw)
        {
            var w = new B();
            Color c0 = new Color(0.42f, 0.3f, 0.2f), c1 = new Color(0.55f, 0.4f, 0.27f);
            for (int r = 0; r < 3; r++)
                for (int i = 0; i < 4 - r; i++)
                {
                    float z = (i - (3 - r) * 0.5f) * 0.27f;
                    w.Append(PM.Trunk(1.3f, 0.13f, 0.12f, 0f, r * 4f + i, c0, c1, 6, 1),
                        Matrix4x4.TRS(new Vector3(0.65f, 0.13f + r * 0.23f, z), Quaternion.Euler(0f, 0f, 90f), Vector3.one), Color.white);
                }
            var M = Matrix4x4.TRS(local, Quaternion.Euler(0f, yaw, 0f), Vector3.one);
            ctx.Wood.Append(w, M, Color.white);
            ctx.SnowNear.Append(PM.Blob(ctx.R(0f, 100f), SnowWhite, SnowShade, 0.12f, 1),
                M * Matrix4x4.TRS(new Vector3(0f, 0.72f, 0f), Quaternion.identity, new Vector3(0.75f, 0.12f, 0.5f)), Color.white);
        }

        private static void SnowSled(SnowCtx ctx, Vector3 local, float yaw)
        {
            var w = new B();
            var id = Quaternion.identity;
            Color red = new Color(0.62f, 0.2f, 0.17f), wood = new Color(0.6f, 0.44f, 0.3f);
            foreach (float sx in new[] { -0.32f, 0.32f })
            {
                SilentOrganBox(w, new Vector3(sx, 0.06f, 0f), new Vector3(0.06f, 0.08f, 1.6f), id, red, red);
                SilentOrganBox(w, new Vector3(sx, 0.12f, 0.86f), new Vector3(0.06f, 0.2f, 0.12f), Quaternion.Euler(-40f, 0f, 0f), red, red);
                foreach (float z in new[] { -0.5f, 0.45f })
                    SilentOrganBox(w, new Vector3(sx, 0.17f, z), new Vector3(0.05f, 0.2f, 0.05f), id, red, red);
            }
            for (int i = 0; i < 4; i++)
                SilentOrganBox(w, new Vector3(0f, 0.29f, -0.6f + i * 0.36f), new Vector3(0.8f, 0.05f, 0.22f), id, wood, SnowC(wood, 0.85f));
            var M = Matrix4x4.TRS(local, Quaternion.Euler(0f, yaw, 0f), Vector3.one);
            ctx.Wood.Append(w, M, Color.white);
            ctx.SnowNear.Append(PM.Blob(ctx.R(0f, 100f), SnowWhite, SnowShade, 0.15f, 1),
                M * Matrix4x4.TRS(new Vector3(0f, 0.33f, -0.1f), Quaternion.identity, new Vector3(0.38f, 0.07f, 0.6f)), Color.white);
        }

        private static void SnowFence(SnowCtx ctx, Vector2 a, Vector2 b)
        {
            Color post = new Color(0.38f, 0.27f, 0.19f), rail = new Color(0.47f, 0.34f, 0.23f);
            float len = Vector2.Distance(a, b);
            int n = Mathf.Max(1, Mathf.RoundToInt(len / 1.8f));
            for (int i = 0; i < n; i++)
            {
                Vector2 p0 = Vector2.Lerp(a, b, i / (float)n), p1 = Vector2.Lerp(a, b, (i + 1) / (float)n);
                Vector3 g0 = SnowGround(p0.x, p0.y), g1 = SnowGround(p1.x, p1.y);
                float tilt = ctx.R(-6f, 6f);
                SilentOrganBox(ctx.Wood, g0 + Vector3.up * 0.45f, new Vector3(0.12f, 1.3f, 0.12f), Quaternion.Euler(tilt, 0f, 0f), post, SnowC(post, 0.8f));
                Vector3 dir = g1 - g0;
                float segLen = dir.magnitude;
                if (segLen < 0.1f) continue;
                var rot = Quaternion.LookRotation(dir / segLen, Vector3.up);
                foreach (float h in new[] { 0.5f, 0.85f })
                {
                    Vector3 mid = (g0 + g1) * 0.5f + Vector3.up * h;
                    SilentOrganBox(ctx.Wood, mid, new Vector3(0.07f, 0.08f, segLen + 0.1f), rot, rail, SnowC(rail, 0.85f));
                    if (h > 0.6f) SilentOrganBox(ctx.SnowNear, mid + Vector3.up * 0.06f, new Vector3(0.1f, 0.05f, segLen * 0.8f), rot, SnowWhite, SnowShade);
                }
                if (i == n - 1)
                    SilentOrganBox(ctx.Wood, g1 + Vector3.up * 0.45f, new Vector3(0.12f, 1.3f, 0.12f), Quaternion.identity, post, SnowC(post, 0.8f));
            }
            ctx.SnowNear.Append(PM.Blob(ctx.R(0f, 100f), SnowWhite, SnowShade, 0.15f, 1),
                Matrix4x4.TRS(SnowGround((a.x + b.x) * 0.5f, (a.y + b.y) * 0.5f), Quaternion.LookRotation(new Vector3(b.x - a.x, 0f, b.y - a.y).normalized + Vector3.forward * 1e-3f),
                    new Vector3(0.9f, 0.45f, len * 0.4f)), Color.white);
        }

        private static void SnowDock(SnowCtx ctx, Mats m)
        {
            Vector2 a = ctx.DockLand, b = ctx.DockEnd;
            Vector2 d2 = (b - a).normalized;
            Vector3 dir = new Vector3(d2.x, 0f, d2.y);
            Vector3 side = Vector3.Cross(Vector3.up, dir).normalized;
            float len = Vector2.Distance(a, b);
            var rot = Quaternion.LookRotation(dir, Vector3.up);
            Color plankA = new Color(0.52f, 0.38f, 0.26f), plankB = new Color(0.44f, 0.31f, 0.21f), post = new Color(0.32f, 0.23f, 0.17f);
            Vector3 start = new Vector3(a.x, 0f, a.y);
            int planks = Mathf.RoundToInt(len / 0.5f);
            for (int i = 0; i < planks; i++)
            {
                Vector3 c = start + dir * (i * 0.5f + 0.25f) + Vector3.up * 0.45f;
                Color col = (i % 3 == 0) ? plankB : plankA;
                SilentOrganBox(ctx.Wood, c, new Vector3(2.4f, 0.1f, 0.46f), rot, col, SnowC(col, 0.8f));
                if (i % 4 == 1 && ctx.R(0f, 1f) < 0.7f)
                    SilentOrganBox(ctx.SnowNear, c + Vector3.up * 0.06f + side * ctx.R(-0.8f, 0.8f), new Vector3(ctx.R(0.5f, 1.1f), 0.04f, 0.4f), rot, SnowWhite, SnowShade);
            }
            for (float t = 0f; t <= len + 0.01f; t += 2.4f)
                foreach (float s in new[] { -1.15f, 1.15f })
                {
                    Vector3 p = start + dir * t + side * s;
                    SilentOrganBox(ctx.Wood, p + Vector3.up * -0.6f, new Vector3(0.2f, 2.4f, 0.2f), rot, post, SnowC(post, 0.6f));
                    SilentOrganBox(ctx.SnowNear, p + Vector3.up * 0.63f, new Vector3(0.24f, 0.06f, 0.24f), rot, SnowWhite, SnowShade);
                }
            SnowBoxCollider(ctx, "Dock (collider)", start + dir * (len * 0.5f), rot, new Vector3(0f, 0.35f, 0f), new Vector3(2.4f, 0.3f, len));

            // Lanterns at the far end, and a welcome sign at the landward end.
            foreach (float s in new[] { -1f, 1f })
                SnowLantern(ctx, start + dir * (len - 0.4f) + side * (s * 1.3f) + Vector3.up * 0.5f, Quaternion.LookRotation(-side * s).eulerAngles.y);
            Vector3 sg = SnowGround(a.x + side.x * 2.4f - dir.x * 1.5f, a.y + side.z * 2.4f - dir.z * 1.5f);
            SnowSignpost(ctx.Root, ctx.W(sg), -dir, "FROSTCROWN\nISLES",
                "Welcome to the Frostcrown Isles.\nThe old lodge is up the hill. The frozen shrine lies east, past the pines; the frozen lake, west.",
                ctx.Kit.Wood, m, true, "Signpost (welcome)");
        }

        // ==================================================================== signposts

        /// <summary>
        /// A two-post board with an arrow tip pointing along <paramref name="along"/>, carved on both faces, that
        /// shows its message when Asa walks up (<see cref="FrostSignpost"/>). One renderer.
        /// </summary>
        private static Transform SnowSignpost(Transform parent, Vector3 worldGround, Vector3 along, string text, string message,
            Material wood, Mats m, bool snowy, string name)
        {
            along.y = 0f;
            along = along.sqrMagnitude > 1e-4f ? along.normalized : Vector3.forward;
            var root = new GameObject(name).transform;
            if (parent != null) root.SetParent(parent, true);
            root.SetPositionAndRotation(worldGround, Quaternion.LookRotation(along, Vector3.up));
            root.gameObject.isStatic = true;

            var b = new B();
            var id = Quaternion.identity;
            Color post = new Color(0.45f, 0.33f, 0.23f), board = new Color(0.76f, 0.64f, 0.47f);
            foreach (float z in new[] { -0.6f, 0.6f })
                SilentOrganBox(b, new Vector3(0f, 0.8f, z), new Vector3(0.13f, 2.4f, 0.13f), id, post, SnowC(post, 0.8f));
            SilentOrganBox(b, new Vector3(0f, 1.6f, 0f), new Vector3(0.07f, 0.52f, 1.9f), id, board, SnowC(board, 0.9f));
            const float hx = 0.035f;
            Vector3 A1 = new Vector3(hx, 1.86f, 0.95f), B1 = new Vector3(hx, 1.34f, 0.95f), T1 = new Vector3(hx, 1.6f, 1.3f);
            Vector3 A0 = new Vector3(-hx, 1.86f, 0.95f), B0 = new Vector3(-hx, 1.34f, 0.95f), T0 = new Vector3(-hx, 1.6f, 1.3f);
            SilentOrganTri(b, A1, B1, T1, Vector3.right, board);
            SilentOrganTri(b, A0, B0, T0, Vector3.left, board);
            SilentOrganFace(b, A1, T1, T0, A0, new Vector3(0f, 1f, 1f), board);
            SilentOrganFace(b, B1, T1, T0, B0, new Vector3(0f, -1f, 1f), board);
            if (snowy)
            {
                SilentOrganBox(b, new Vector3(0f, 1.89f, 0f), new Vector3(0.12f, 0.07f, 1.85f), id, SnowWhite, SnowShade);
                foreach (float z in new[] { -0.6f, 0.6f })
                    SilentOrganBox(b, new Vector3(0f, 2.03f, z), new Vector3(0.17f, 0.06f, 0.17f), id, SnowWhite, SnowShade);
            }
            MeshObj("Sign Timber", root, SaveMesh(b.ToMesh("FrostSign"), "FrostSign"), wood, Vector3.zero, Quaternion.identity, Vector3.one);
            // TextMesh reads from its local -Z side: one face looks out along +X, the other along -X.
            SnowCarve(root, text, new Vector3(hx + 0.006f, 1.6f, 0f), Quaternion.LookRotation(Vector3.left), 0.13f, m);
            SnowCarve(root, text, new Vector3(-hx - 0.006f, 1.6f, 0f), Quaternion.LookRotation(Vector3.right), 0.13f, m);
            var bc = root.gameObject.AddComponent<BoxCollider>();
            bc.center = new Vector3(0f, 1.0f, 0f);
            bc.size = new Vector3(0.3f, 2.0f, 1.5f);
            var sp = root.gameObject.AddComponent<FrostSignpost>();
            sp.message = message;
            return root;
        }

        private static void SnowCarve(Transform parent, string text, Vector3 localPos, Quaternion localRot, float letterH, Mats m)
        {
            var go = new GameObject("Carved Text");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot;
            var tm = go.AddComponent<TextMesh>();
            tm.text = text;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            tm.fontSize = 64;
            tm.characterSize = letterH / (64f * 0.1f);
            tm.color = new Color(0.22f, 0.13f, 0.07f);
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var r = go.GetComponent<MeshRenderer>();
            if (r == null) return;
            if (font != null)
            {
                tm.font = font;
                r.sharedMaterial = m.Text != null && m.Text.shader != null && m.Text.shader.name == "GodsRhythm/WorldText" ? m.Text : font.material;
            }
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
        }

        /// <summary>The quest-free hint: a signpost by the home dock pointing north to the isles.</summary>
        private static void SnowHomeSign(IslandGenerator gen, Transform island, Mats m, SnowKit kit)
        {
            if (gen == null || island == null) return;
            // Beside the landward end of the dock (4.5 m inland, 4 m to its left), stepping inland onto dry ground.
            Vector3 shore = HomeDockShore(gen, island);
            Vector3 l = island.InverseTransformPoint(shore + HomeDockOffset(island, -4.5f, 0f, 4f));
            Vector3 inland = island.InverseTransformDirection(-HomeDockDir(island));
            float lx = l.x, lz = l.z;
            Vector3 g = Ground(gen, island, new Vector3(lx, 0f, lz));
            for (int k = 0; k < 16 && g.y < island.position.y + 0.45f; k++)
            {
                lx += inland.x * 0.6f; lz += inland.z * 0.6f;
                g = Ground(gen, island, new Vector3(lx, 0f, lz));
            }
            var dockGo = GameObject.Find("Dock");
            // (Named without "frost" or "isle": the map finds the snow isle by name.)
            SnowSignpost(dockGo != null ? dockGo.transform : null, g, Vector3.forward, "FROSTCROWN ISLES\nfar to the north",
                "The signpost reads: \"Frostcrown Isles, far to the north.\nKeep the sunset on your left, and bring a warm scarf.\"",
                kit.Wood, m, false, "Signpost (north)");
        }

        // ==================================================================== nature

        private static void SnowForest(SnowCtx ctx)
        {
            int tries = 0;
            while (ctx.Pines < 230 && tries++ < 14000)
            {
                float a = ctx.R(0f, Mathf.PI * 2f), r = Mathf.Sqrt(ctx.R(0f, 1f)) * 160f;
                float x = Mathf.Cos(a) * r, z = Mathf.Sin(a) * r;
                if (SnowTryPine(ctx, x, z, true)) continue;
            }
            // The wooded western islet.
            tries = 0;
            int islet = 0;
            while (islet < 16 && tries++ < 600)
            {
                float a = ctx.R(0f, Mathf.PI * 2f), r = Mathf.Sqrt(ctx.R(0f, 1f)) * 24f;
                if (SnowTryPine(ctx, SnowIsletA.x + Mathf.Cos(a) * r, SnowIsletA.y + Mathf.Sin(a) * r, false)) islet++;
            }
        }

        private static bool SnowTryPine(SnowCtx ctx, float x, float z, bool patchy)
        {
            float h = SnowH(x, z);
            if (h < 1.6f || h > 48f) return false;
            if (SnowNormal(x, z).y < 0.8f) return false;
            var p = new Vector2(x, z);
            if (SnowKept(ctx, p, 2f) || SnowPathDistance(p) < 3f) return false;
            if (patchy)
            {
                float dens = Mathf.PerlinNoise(x * 0.02f + 40f, z * 0.02f + 13f);
                if (dens < 0.45f && ctx.R(0f, 1f) > 0.12f) return false;
            }
            foreach (var t in ctx.Trees) if ((t - p).sqrMagnitude < 3.2f * 3.2f) return false;
            ctx.Trees.Add(p);
            float th = ctx.R(4.5f, 9.5f) * (h > 30f ? 0.75f : 1f);
            SnowPine(ctx, new Vector3(x, h - 0.15f, z), th, ctx.Pines * 7.3f + 1f);
            return true;
        }

        private static void SnowRocks(SnowCtx ctx)
        {
            Color light = new Color(0.55f, 0.56f, 0.6f), dark = new Color(0.28f, 0.29f, 0.33f);
            int tries = 0, placed = 0;
            while (placed < 60 && tries++ < 4000)
            {
                float a = ctx.R(0f, Mathf.PI * 2f), r = Mathf.Sqrt(ctx.R(0f, 1f)) * 210f;
                float x = Mathf.Cos(a) * r, z = Mathf.Sin(a) * r;
                float h = SnowH(x, z);
                if (h < 0.6f) continue;
                Vector3 n = SnowNormal(x, z);
                if (n.y < 0.55f) continue;
                var p = new Vector2(x, z);
                if (SnowKept(ctx, p, 1f) || SnowPathDistance(p) < 2.5f) continue;
                float s = ctx.R(0f, 1f) < 0.15f ? ctx.R(3.2f, 5f) : ctx.R(0.7f, 3.2f);
                var scale = new Vector3(s * ctx.R(0.9f, 1.4f), s * ctx.R(0.6f, 1f), s * ctx.R(0.9f, 1.3f));
                var rot = Quaternion.Euler(ctx.R(-6f, 6f), ctx.R(0f, 360f), ctx.R(-6f, 6f));
                var pos = new Vector3(x, h - scale.y * 0.25f, z);
                var rock = PM.Rock(ctx.R(0f, 100f), light, dark, 0.35f);
                var M = Matrix4x4.TRS(pos, rot, scale);
                ctx.Rock.Append(rock, M, Color.white);
                if (s > 1.4f) ctx.Block.Append(rock, M, Color.white);
                ctx.SnowNear.Append(PM.Blob(ctx.R(0f, 100f), SnowWhite, SnowShade, 0.12f, 1),
                    Matrix4x4.TRS(pos + Vector3.up * (scale.y * 0.62f), rot, new Vector3(scale.x * 0.72f, scale.y * 0.22f, scale.z * 0.72f)), Color.white);
                placed++;
                ctx.Boulders++;
            }

            // Fallen blocks at the foot of the northern sea cliffs.
            for (int i = 0; i < 26; i++)
            {
                float th = ctx.R(25f, 155f) * Mathf.Deg2Rad;
                float r = SnowCoast(th) * ctx.R(0.96f, 1.03f);
                float x = Mathf.Cos(th) * r, z = Mathf.Sin(th) * r;
                float h = SnowH(x, z);
                if (h < -3.5f) continue;
                float s = ctx.R(3f, 7f);
                var M = Matrix4x4.TRS(new Vector3(x, h - s * 0.3f, z), Quaternion.Euler(ctx.R(-12f, 12f), ctx.R(0f, 360f), ctx.R(-12f, 12f)),
                    new Vector3(s * ctx.R(0.9f, 1.3f), s * ctx.R(0.8f, 1.2f), s * ctx.R(0.9f, 1.3f)));
                var rock = PM.Rock(ctx.R(0f, 100f), light, dark, 0.38f);
                ctx.Rock.Append(rock, M, Color.white);
                ctx.Block.Append(rock, M, Color.white);
                ctx.Boulders++;
            }
        }

        private static void SnowDrifts(SnowCtx ctx)
        {
            int tries = 0;
            while (ctx.Drifts < 70 && tries++ < 4000)
            {
                float a = ctx.R(0f, Mathf.PI * 2f), r = Mathf.Sqrt(ctx.R(0f, 1f)) * 200f;
                float x = Mathf.Cos(a) * r, z = Mathf.Sin(a) * r;
                float h = SnowH(x, z);
                if (h < 1.2f || SnowNormal(x, z).y < 0.85f) continue;
                var p = new Vector2(x, z);
                if (SnowKept(ctx, p, 0f) || SnowPathDistance(p) < 2f) continue;
                float s = ctx.R(0.8f, 2.0f);
                ctx.SnowNear.Append(PM.Blob(ctx.R(0f, 100f), SnowWhite, SnowShade, 0.15f, 1),
                    Matrix4x4.TRS(new Vector3(x, h - 0.25f * s, z), Quaternion.Euler(0f, SnowWindYaw + ctx.R(-20f, 20f), 0f),
                        new Vector3(s * ctx.R(1.6f, 2.8f), s * ctx.R(0.35f, 0.55f), s * ctx.R(0.9f, 1.4f))), Color.white);
                ctx.Drifts++;
            }
        }

        private static void SnowCrystals(SnowCtx ctx)
        {
            // Small clusters on the high ground.
            int tries = 0, placed = 0;
            while (placed < 16 && tries++ < 3000)
            {
                float a = ctx.R(0f, Mathf.PI * 2f), r = Mathf.Sqrt(ctx.R(0f, 1f)) * 130f;
                float x = Mathf.Cos(a) * r, z = Mathf.Sin(a) * r;
                float h = SnowH(x, z);
                if (h < 14f || SnowNormal(x, z).y < 0.6f) continue;
                var p = new Vector2(x, z);
                if (SnowKept(ctx, p, 1f) || SnowPathDistance(p) < 2f) continue;
                SnowCrystalCluster(ctx, ctx.IceNear, new Vector3(x, h - 0.1f, z), ctx.R(0.8f, 2.2f), 3 + (int)ctx.R(0f, 3.99f));
                placed++;
            }

            // The ice-spire islet: a crown of great crystals.
            Vector3 top = new Vector3(SnowIsletB.x, SnowH(SnowIsletB.x, SnowIsletB.y) - 1.2f, SnowIsletB.y);
            SnowPrism(ctx.Ice, top, Vector3.up, 17f, 2.3f, 6, SnowIceDeep, SnowIcePale, 0.3f, 0.2f);
            ctx.Crystals++;
            for (int i = 0; i < 8; i++)
            {
                float a = i / 8f * Mathf.PI * 2f + ctx.R(-0.2f, 0.2f);
                Vector3 outDir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                Vector3 axis = (Vector3.up + outDir * ctx.R(0.3f, 0.6f)).normalized;
                float rr = ctx.R(2.5f, 6f);
                float x = top.x + outDir.x * rr, z = top.z + outDir.z * rr;
                SnowPrism(ctx.Ice, new Vector3(x, SnowH(x, z) - 0.8f, z), axis, ctx.R(5f, 12f), ctx.R(0.9f, 1.8f), 6, SnowIceDeep, SnowIcePale, 0.3f, ctx.R(0f, 1f));
                ctx.Crystals++;
            }
            for (int i = 0; i < 6; i++)
            {
                float a = ctx.R(0f, Mathf.PI * 2f), rr = ctx.R(8f, 16f);
                float x = SnowIsletB.x + Mathf.Cos(a) * rr, z = SnowIsletB.y + Mathf.Sin(a) * rr;
                float h = SnowH(x, z);
                if (h < 0.5f) continue;
                SnowCrystalCluster(ctx, ctx.Ice, new Vector3(x, h, z), ctx.R(1.5f, 3.5f), 4);
            }
        }
    }
}

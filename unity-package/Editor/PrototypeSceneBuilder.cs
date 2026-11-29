using System.Collections.Generic;
using GodsRhythm.Core.Music;
using GodsRhythm.Game;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
#if GR_URP
using UnityEngine.Rendering.Universal;
#endif
using B = GodsRhythm.EditorTools.ProceduralMeshes.Builder;
using PM = GodsRhythm.EditorTools.ProceduralMeshes;

namespace GodsRhythm.EditorTools
{
    /// <summary>
    /// One-click builder for the playable prototype: a cel-shaded island with a village,
    /// a ledge course, a singing stone, a song plant, two silent husks, a sailboat, the
    /// ocean, sky, lighting and post-processing. Menu: God's Rhythm > Build Prototype Island.
    /// Everything is generated (meshes, colours, scatter), so it works with no art assets yet.
    /// </summary>
    [InitializeOnLoad]
    public static partial class PrototypeSceneBuilder
    {
        public const string Root = "Assets/GodsRhythm";
        public const string ScenePath = Root + "/Scenes/PrototypeIsland.unity";
        private const string GenMeshes = Root + "/Meshes/Generated";
        private const string AskedKey = "GodsRhythm.AskedToBuild";

        static PrototypeSceneBuilder()
        {
            EditorApplication.delayCall += OfferFirstBuild;
        }

        private static void OfferFirstBuild()
        {
            if (Application.isBatchMode || EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (SessionState.GetBool(AskedKey, false) || EditorPrefs.GetBool(AskedKey + "." + Application.dataPath, false)) return;
            SessionState.SetBool(AskedKey, true);
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) != null) return;
            EditorPrefs.SetBool(AskedKey + "." + Application.dataPath, true);
            if (EditorUtility.DisplayDialog("God's Rhythm",
                    "Build the God's Rhythm prototype island now?\n\nThis creates a playable test scene (island, ocean, boat, Helix, enemies) in Assets/GodsRhythm. " +
                    "You can rebuild it any time from the menu: God's Rhythm > Build Prototype Island.",
                    "Build it", "Later"))
                Build();
        }

        // Places kept clear of trees, rocks and bushes (world XZ centre, radius).
        private static readonly List<(Vector2 c, float r)> Clear = new List<(Vector2, float)>();
        private static System.Random _rng;
        private static float R01() => (float)_rng.NextDouble();
        private static float RRange(float a, float b) => a + (b - a) * R01();

        [MenuItem("God's Rhythm/Build Prototype Island", priority = 0)]
        public static void Build()
        {
            // A quiet rebuild (set by editor tooling) replaces the prototype scene without asking to save it first.
            bool quiet = SessionState.GetBool("GodsRhythm.QuietBuild", false);
            if (!(quiet && SceneManager.GetActiveScene().path == ScenePath) && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            EnsureFolder("Assets", "GodsRhythm");
            EnsureFolder(Root, "Materials");
            EnsureFolder(Root, "Meshes");
            EnsureFolder(Root, "Scenes");
            EnsureFolder(Root, "Settings");
            if (AssetDatabase.IsValidFolder(GenMeshes)) AssetDatabase.DeleteAsset(GenMeshes);
            EnsureFolder(Root + "/Meshes", "Generated");
            _rng = new System.Random(1234);
            _meshCount = 0;
            _smokeMesh = null;
            Clear.Clear();

            var m = new Mats();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // ---------------- Lighting, sky, fog
            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.transform.rotation = Quaternion.Euler(38f, -40f, 0f);
            // Toon lighting puts the full light colour on the lit band (no N.L fall-off), so the sun stays
            // near 1: brighter just bleaches the grass to yellow.
            sun.color = new Color(1f, 0.95f, 0.86f);
            sun.intensity = 1.05f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.9f;
            sun.shadowBias = 0.04f;
            sun.shadowNormalBias = 0.35f;
            RenderSettings.sun = sun;
            RenderSettings.skybox = m.Sky;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.56f, 0.70f, 0.98f);
            RenderSettings.ambientEquatorColor = new Color(0.74f, 0.78f, 0.80f);
            RenderSettings.ambientGroundColor = new Color(0.44f, 0.39f, 0.33f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogStartDistance = 120f;
            RenderSettings.fogEndDistance = 950f;
            RenderSettings.fogColor = new Color(0.74f, 0.86f, 0.98f);

            // ---------------- Systems
            var systems = new GameObject("GodsRhythm Systems");
            systems.AddComponent<GameSession>();
            systems.AddComponent<GameAudio>();
            systems.AddComponent<HUD>();
            systems.AddComponent<TitleScreen>();
            systems.AddComponent<HurtFeedback>();
            systems.AddComponent<DistanceCull>(); // far detail stops drawing (and casting shadows) by size
            var fx = systems.AddComponent<GameFX>();
            fx.glowMaterial = m.Glow;
            fx.puffMaterial = m.FXPuff;
            fx.puffMesh = SaveMesh(PM.Blob(11f, Color.white, Color.white, 0.25f, 1).ToMesh("FXPuff"), "FXPuff");
            fx.petalMesh = SaveMesh(PM.Blob(12f, Color.white, Color.white, 0.1f, 1).ToMesh("FXPetal"), "FXPetal");
            var wind = systems.AddComponent<WindSystem>();
            wind.windYaw = 90f;
            wind.strength = 0.8f;

            // ---------------- Island
            var island = new GameObject("Home Island");
            island.transform.position = Vector3.zero;
            var gen = island.AddComponent<IslandGenerator>();
            // The land is 2.5x the old island, centred north of the village (PrototypeSceneBuilder.Layout.cs);
            // the old 55 m island is its core, unchanged inside its interior. The transform stays at the origin.
            gen.radius = LayoutHomeRadius;
            gen.coreRadius = LayoutHomeCore;
            gen.landCentre = LayoutHomeLandCentre;
            gen.resolution = LayoutHomeResolution; // ~1 m grid over the ~412 m mesh
            gen.chunks = LayoutHomeChunks;
            // The dock sits in the bay south-east of the village (found first: a path leads down to it).
            Vector3 dockShoreLocal = island.transform.InverseTransformPoint(HomeDockShore(gen, island.transform));
            Vector2 dockLand = new Vector2(dockShoreLocal.x, dockShoreLocal.z) - new Vector2(LayoutDockWalkDir.x, LayoutDockWalkDir.z) * 3f;
            gen.pathPoints = new[]
            {
                // spawn -> village square, with spurs to the huts
                new Vector2(0f, -24f), new Vector2(-1f, -28f), new Vector2(-4f, -30.5f), new Vector2(float.NaN, 0f),
                new Vector2(-1f, -28f), new Vector2(5f, -31f), new Vector2(float.NaN, 0f),
                new Vector2(-1f, -28f), new Vector2(-11f, -26.5f), new Vector2(float.NaN, 0f),
                // spawn -> song tree, branching to the stone and the plant
                new Vector2(0f, -24f), new Vector2(1f, -17f), new Vector2(2f, -10f), new Vector2(float.NaN, 0f),
                new Vector2(1f, -17f), new Vector2(-7f, -16.5f), new Vector2(-9f, -13f), new Vector2(float.NaN, 0f),
                // spawn -> ledge course -> east shore and the dock
                new Vector2(0f, -24f), new Vector2(9f, -22f), new Vector2(12f, -20f), new Vector2(float.NaN, 0f),
                new Vector2(2f, -10f), new Vector2(18f, -6f), new Vector2(34f, -2f), new Vector2(48f, 0f), new Vector2(float.NaN, 0f),
                // village -> the dock in the south-east bay (via the east hut's spur)
                new Vector2(5f, -31f), new Vector2(12f, -40f), new Vector2(21f, -50f), dockLand, new Vector2(float.NaN, 0f),
                // the old east shore path runs on into the east meadows
                new Vector2(48f, 0f), new Vector2(66f, 14f), new Vector2(84f, 34f), new Vector2(float.NaN, 0f),
                // song tree -> past the Warden's clearing -> the north woods -> up onto the north-west ridge
                new Vector2(2f, -10f), new Vector2(10f, 4f), new Vector2(14f, 18f), new Vector2(16f, 34f), new Vector2(10f, 52f),
                new Vector2(-4f, 70f), new Vector2(-28f, 90f), new Vector2(-46f, 102f),
            };
            island.GetComponent<MeshRenderer>().sharedMaterial = m.Island;
            gen.Generate();
            var islandMesh = island.GetComponent<MeshFilter>().sharedMesh;
            SaveAsset(islandMesh, Root + "/Meshes/HomeIsland.asset");
            island.GetComponent<MeshCollider>().sharedMesh = islandMesh; // one collider for the whole land
            island.isStatic = true;
            // Render chunks: one saved mesh each, static, never distance-culled (the camera frustum culls them).
            var chunkRoot = gen.ChunkRoot;
            if (chunkRoot != null)
            {
                chunkRoot.gameObject.isStatic = true;
                foreach (Transform ch in chunkRoot)
                {
                    var cmf = ch.GetComponent<MeshFilter>();
                    if (cmf != null && cmf.sharedMesh != null) SaveMesh(cmf.sharedMesh, "HomeIslandChunk");
                    ch.gameObject.isStatic = true;
                    ch.gameObject.AddComponent<CullOverride>().distance = 0f;
                }
            }
            var zone = island.AddComponent<SongZone>();
            zone.zoneId = "home-island";
            zone.startingSong = 0.25f;
            zone.radius = gen.LandRadius * 1.35f;
            zone.centreOffset = new Vector3(gen.LandCentreLocal.x, 0f, gen.LandCentreLocal.y);

            // ---------------- Ocean
            var oceanGo = new GameObject("Ocean");
            var ocean = oceanGo.AddComponent<OceanSystem>();
            ocean.oceanMaterial = m.Ocean;
            ocean.gridSize = 1600f;
            // Calm water round the home land (its centre, not the island origin, with its own radius).
            var homeCalm = new GameObject("Home Calm Water").transform;
            homeCalm.position = new Vector3(gen.LandCentreWorld.x, 0f, gen.LandCentreWorld.z);
            ocean.calmPoints = new[] { homeCalm };
            ocean.calmRadii = new[] { LayoutHomeCalmRadius };
            oceanGo.GetComponent<MeshRenderer>().sharedMaterial = m.Ocean;

            // ---------------- Places (each one also reserves clear ground around it)
            Vector3 spawn = Ground(gen, island.transform, new Vector3(0f, 0f, -24f));
            Reserve(spawn, 4.5f);
            BuildVillage(gen, island.transform, m);
            Vector3 ledgeStart = Ground(gen, island.transform, new Vector3(14f, 0f, -20f));
            for (int i = 0; i < 5; i++) Reserve(ledgeStart + Vector3.right * (i * 3.2f), 3.4f);
            BuildLedgeCourse(gen, island.transform, m, ledgeStart);
            BuildSongTree(gen, island.transform, m);

            var stone = BuildSongStone(m, Ground(gen, island.transform, new Vector3(-9f, 0f, -16f)));
            stone.transform.rotation = Quaternion.Euler(0f, 150f, 0f);
            Reserve(stone.transform.position, 3.5f);

            BuildSongPlant(gen, island.transform, m);

            Vector3 huskA = Ground(gen, island.transform, new Vector3(-14f, 0f, 6f));
            Vector3 huskB = Ground(gen, island.transform, new Vector3(-6f, 0f, 12f));
            BuildHuskV2(m, huskA, "Silent Husk A");
            BuildHuskV2(m, huskB, "Silent Husk B");
            Reserve(huskA, 4f); Reserve(huskB, 4f);

            // Mute Wisps: ranged enemies that float near the husks' meadow and the eastern slope.
            Vector3 wispA = Ground(gen, island.transform, new Vector3(-20f, 0f, 14f));
            Vector3 wispB = Ground(gen, island.transform, new Vector3(16f, 0f, 6f));
            BuildWispV2(m, wispA, "Mute Wisp A");
            BuildWispV2(m, wispB, "Mute Wisp B");
            Reserve(wispA, 3f); Reserve(wispB, 3f);

            // The Grey Warden kneels in a clearing on the north side: a mini-boss arena kept free of trees.
            Vector3 warden = Ground(gen, island.transform, new Vector3(4f, 0f, 28f));
            BuildWardenV2(m, warden, "The Grey Warden");
            Reserve(warden, 10f);

            // ---------------- Boat at the dock (the bay south-east of the village)
            Vector3 shore = HomeDockShore(gen, island.transform);
            Vector3 dockDir = HomeDockDir(island.transform);
            BuildDock(m, shore, dockDir);
            BuildBoat(m, shore + dockDir * 5f, dockDir);
            Reserve(shore, 6f);

            // ---------------- Nature: trees, bushes, rocks, grass and flowers
            var nature = new GameObject("Nature").transform;
            nature.gameObject.isStatic = true;
            BuildTrees(gen, island.transform, m, nature);
            BuildRocks(gen, island.transform, m, nature);
            BuildBushes(gen, island.transform, m, nature);
            BuildGroundCover(gen, island.transform, m, nature);

            // ---------------- Life: gulls, butterflies, drifting pollen and falling blossom
            BuildWildlife(gen, island.transform, m);
            BuildAtmosphereParticles(gen, island.transform, m);

            // Feature modules in their own files (PrototypeSceneBuilder.*.cs). Each is a partial
            // method: a module that isn't there simply compiles to nothing.
            BuildWorldFX(gen, island.transform, m, systems);
            BuildScenery(gen, island.transform, m);
            BuildPeople(gen, island.transform, m, systems);
            BuildGameSystems(gen, island.transform, m, systems);
            BuildTraversal(gen, island.transform, m);
            BuildAtmosphere(gen, island.transform, m, systems);
            BuildInteractables(gen, island.transform, m, systems);
            BuildUI(gen, island.transform, m, systems);
            BuildAudioFeel(gen, island.transform, m, systems);
            BuildLife(gen, island.transform, m, systems);
            BuildEnemies(gen, island.transform, m, systems);
            BuildFoliage(gen, island.transform, m, systems);
            BuildSea(gen, island.transform, m, systems);
            BuildMeta(gen, island.transform, m, systems);
            BuildArchitecture(gen, island.transform, m, systems);
            BuildLandform(gen, island.transform, m, systems);
            BuildSurf(gen, island.transform, m, systems);
            BuildStory(gen, island.transform, m, systems);
            BuildFortress(gen, island.transform, m, systems);
            BuildCast(gen, island.transform, m, systems);
            BuildSongKeys(gen, island.transform, m, systems);
            BuildSailing(gen, island.transform, m, systems);
            BuildBoatV2Dressing(gen, island.transform, m, systems);
            BuildMoralith(gen, island.transform, m, systems);
            BuildUnderwater(gen, island.transform, m, systems);
            BuildSilentOrgan(gen, island.transform, m, systems);
            BuildLandmarks(gen, island.transform, m, systems);
            BuildMaestroBoss(gen, island.transform, m, systems);
            BuildSnowWorld(gen, island.transform, m, systems);
            BuildRimewing(gen, island.transform, m, systems); // the snow-leopard griffin of the Frostcrown peak
            BuildInteriors(gen, island.transform, m, systems); // walk-in village houses with hidden finds
            BuildPet(gen, island.transform, m, systems); // Starlight Purr, Asa's cosmic kitten, and her starfall crater
            BuildNeve(gen, island.transform, m, systems); // Neve the Arctic Axolotl, under the Frostcrown lake's ice
            BuildDarach(gen, island.transform, m, systems); // Darach the Oakheart, the rideable forest horse, in his north-woods glade
            // Trees, rocks and bushes on the wilderness beyond the old island: last, so they keep clear of
            // every place the modules reserved or built.
            BuildWildScatter(gen, island.transform, m);
            // (Debug-only invincibility lives on PlayerController.DebugInvincible; it is static, never saved.)

            // ---------------- Player
            var player = BuildPlayerV2(m, spawn + Vector3.up * 0.05f);

            // ---------------- Camera
            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>();
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 1600f;
            cam.fieldOfView = 62f;
            camGo.AddComponent<AudioListener>();
            var tpc = camGo.AddComponent<ThirdPersonCamera>();
            tpc.target = player.transform;
            // Low and close behind Asa, like the target footage: the world fills the frame and he reads big.
            tpc.distance = 5.2f;
            tpc.height = 1.25f;
            tpc.defaultPitch = 9f;
            tpc.fieldOfView = 58f;
            camGo.transform.position = spawn + new Vector3(0f, 3f, -7f);
            camGo.transform.LookAt(spawn + Vector3.up * 1.2f);

#if GR_URP
            var camData = cam.GetUniversalAdditionalCameraData();
            camData.renderPostProcessing = true;
            camData.requiresDepthTexture = true;
            camData.requiresColorTexture = true;
            camData.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            camData.antialiasingQuality = AntialiasingQuality.High;
            BuildPostProcessing();
            ConfigureRenderQuality();
#endif

            // Soft, semi-realistic world lighting (materials, sun, ambient, post, SSAO): runs last, once
            // everything exists.
            BuildOptimize(gen, island.transform, m, systems); // merge static character parts, drop tiny shadows
            BuildLighting(gen, island.transform, m, systems);
            BuildSnowWorldLate(m); // snow / ice shading touch-ups that BuildLighting would otherwise overwrite

            EditorSceneManager.SaveScene(scene, ScenePath);
            AddToBuildSettings(ScenePath);
            AssetDatabase.SaveAssets();
            Selection.activeGameObject = player;
            if (_sanitizedMeshes > 0) Debug.Log("[God's Rhythm] Repaired NaN normals/positions in " + _sanitizedMeshes + " generated meshes.");
            _sanitizedMeshes = 0;
            Debug.Log("[God's Rhythm] Prototype island built at " + ScenePath + ". Press Play!");
            if (!Application.isBatchMode && !SessionState.GetBool("GodsRhythm.QuietBuild", false))
                EditorUtility.DisplayDialog("God's Rhythm", "The prototype island is ready.\n\nPress the Play button (top middle) to try it. Press F1 in game for controls.", "OK");
        }

        // =====================================================================
        // Materials
        // =====================================================================

        internal sealed class Mats
        {
            public readonly Material Island, Skin, Tunic, Hair, Scarf, Eye, Wood, WoodDark, Sail, Stone, Husk, Leaf, LeafGrey, Roof, Glow, Ocean, Sky, Sign;
            public readonly Material Foliage, FoliageThin, Grass, RockMat, Plaster, Window, Text, EyeWhite, SailCloth, Creature, Petal, Spray, Smoke, Cloth, FXPuff;
            public readonly Material[] Butterfly;
            public readonly Material OrbCore, OrbHalo, Shock;

            public Mats()
            {
                Island = Toon("Island", Color.white, vertexColor: true, outline: false);
                SetColor(Island, "_ShadeColor", new Color(0.68f, 0.68f, 0.80f));
                SetFloat(Island, "_BandSoftness", 0.16f);
                SetFloat(Island, "_BandThreshold", 0.42f);
                SetFloat(Island, "_RimStrength", 0f);
                SetFloat(Island, "_AmbientStrength", 0.22f); // the lit band is already at full sun
                SetFloat(Island, "_Caustics", 1f);
                SetFloat(Island, "_Strokes", 0.16f);
                SetFloat(Island, "_SkyRim", 0f);
                Paint(Island, 0.14f, 0.05f);

                Skin = Toon("Skin", new Color(0.98f, 0.80f, 0.66f));
                Tunic = Toon("Tunic", new Color(0.20f, 0.52f, 0.74f));
                Hair = Toon("Hair", new Color(0.30f, 0.19f, 0.13f));
                Scarf = Toon("Scarf", new Color(0.93f, 0.28f, 0.24f));
                Eye = Toon("Eye", new Color(0.08f, 0.08f, 0.12f), outline: false);
                SetColor(Eye, "_SpecColor", Color.white); SetFloat(Eye, "_SpecSize", 0.08f); // a catch-light
                EyeWhite = Toon("EyeWhite", new Color(0.98f, 0.97f, 0.95f), outline: false);
                SetColor(EyeWhite, "_ShadeColor", new Color(0.82f, 0.82f, 0.9f));
                Wood = Toon("Wood", new Color(0.74f, 0.52f, 0.32f)); Paint(Wood, 0.12f, 1.1f);
                WoodDark = Toon("WoodDark", new Color(0.46f, 0.31f, 0.21f)); Paint(WoodDark, 0.12f, 1.1f);
                Sail = Toon("Sail", new Color(0.97f, 0.94f, 0.85f));
                Stone = Toon("Stone", new Color(0.70f, 0.70f, 0.74f)); Paint(Stone, 0.18f, 0.45f);
                Husk = Toon("Husk", new Color(0.55f, 0.42f, 0.78f));
                Leaf = Toon("Leaf", new Color(0.33f, 0.60f, 0.25f)); Paint(Leaf, 0.14f, 0.8f);
                SetFloat(Leaf, "_AmbientStrength", 0.25f);
                LeafGrey = Toon("SongTreeLeaf", new Color(0.95f, 0.58f, 0.75f));
                Roof = Toon("Roof", Color.white, vertexColor: true); Paint(Roof, 0.1f, 1.4f);
                Sign = Toon("Sign", new Color(0.95f, 0.9f, 0.75f));

                Foliage = Toon("Foliage", Color.white, vertexColor: true);
                SetColor(Foliage, "_ShadeColor", new Color(0.58f, 0.62f, 0.80f));
                SetColor(Foliage, "_OutlineColor", new Color(0.09f, 0.17f, 0.12f));
                SetFloat(Foliage, "_BandSoftness", 0.06f);
                SetFloat(Foliage, "_RimStrength", 0.18f);
                SetFloat(Foliage, "_AmbientStrength", 0.25f);
                SetFloat(Foliage, "_WindAmount", 0.22f);
                SetFloat(Foliage, "_WindSpeed", 1.4f);
                Paint(Foliage, 0.1f, 1.3f);
                // Thin leaves (palm fronds) are mostly outline at a distance and turn black: no outline.
                FoliageThin = Toon("FoliageThin", Color.white, vertexColor: true, outline: false);
                SetColor(FoliageThin, "_ShadeColor", new Color(0.58f, 0.62f, 0.80f));
                SetFloat(FoliageThin, "_BandSoftness", 0.1f);
                SetFloat(FoliageThin, "_AmbientStrength", 0.3f);
                SetFloat(FoliageThin, "_WindAmount", 0.35f);
                SetFloat(FoliageThin, "_WindSpeed", 2.2f);
                Grass = Toon("GroundCover", Color.white, vertexColor: true, outline: false);
                SetColor(Grass, "_ShadeColor", new Color(0.70f, 0.70f, 0.82f));
                SetFloat(Grass, "_BandSoftness", 0.2f);
                SetFloat(Grass, "_BandThreshold", 0.42f);
                SetFloat(Grass, "_RimStrength", 0f);
                SetFloat(Grass, "_AmbientStrength", 0.22f);
                SetFloat(Grass, "_WindAmount", 0.16f);
                SetFloat(Grass, "_WindSpeed", 2.6f);
                RockMat = Toon("Rock", Color.white, vertexColor: true);
                SetColor(RockMat, "_ShadeColor", new Color(0.60f, 0.60f, 0.76f));
                SetFloat(RockMat, "_AmbientStrength", 0.28f);
                SetFloat(RockMat, "_Caustics", 1f);
                Paint(RockMat, 0.12f, 0.9f);
                SailCloth = Toon("SailCloth", Color.white, vertexColor: true, outline: false);
                SetColor(SailCloth, "_ShadeColor", new Color(0.74f, 0.74f, 0.86f));
                SetFloat(SailCloth, "_BandSoftness", 0.22f);
                SetFloat(SailCloth, "_AmbientStrength", 0.3f);
                Creature = Toon("Creature", Color.white, vertexColor: true);
                SetColor(Creature, "_ShadeColor", new Color(0.62f, 0.6f, 0.82f));
                SetColor(Creature, "_OutlineColor", new Color(0.12f, 0.07f, 0.18f));
                SetFloat(Creature, "_RimStrength", 0.35f);
                SetFloat(Creature, "_AmbientStrength", 0.3f);
                Petal = Toon("Petal", new Color(0.99f, 0.72f, 0.85f), outline: false);
                SetColor(Petal, "_ShadeColor", new Color(0.86f, 0.56f, 0.76f));
                Spray = Toon("Spray", new Color(0.97f, 0.99f, 1f), outline: false);
                SetColor(Spray, "_ShadeColor", new Color(0.78f, 0.86f, 0.95f));
                Smoke = Toon("Smoke", new Color(0.93f, 0.93f, 0.95f), outline: false);
                SetColor(Smoke, "_ShadeColor", new Color(0.72f, 0.74f, 0.84f));
                SetFloat(Smoke, "_BandSoftness", 0.12f);
                // Effects: colour comes from each particle (dust tan, petals in the Helix colours).
                FXPuff = Toon("FXPuff", Color.white, vertexColor: true, outline: false);
                SetColor(FXPuff, "_ShadeColor", new Color(0.78f, 0.78f, 0.88f));
                SetFloat(FXPuff, "_BandSoftness", 0.2f);
                SetFloat(FXPuff, "_SkyRim", 0f);
                Cloth = Toon("Cloth", Color.white, vertexColor: true, outline: false);
                SetColor(Cloth, "_ShadeColor", new Color(0.7f, 0.7f, 0.84f));
                SetFloat(Cloth, "_WindAmount", 0.3f);
                SetFloat(Cloth, "_WindSpeed", 3.2f);
                Butterfly = new Material[3];
                for (int i = 0; i < 3; i++)
                {
                    var (r, g, bl) = ((Base)i).Color();
                    Butterfly[i] = Toon("Butterfly" + i, new Color(r, g, bl), outline: false);
                }
                Plaster = Toon("Plaster", new Color(0.96f, 0.90f, 0.78f)); Paint(Plaster, 0.08f, 0.9f);
                Window = Toon("Window", new Color(0.20f, 0.30f, 0.44f));
                SetColor(Window, "_SpecColor", new Color(0.9f, 0.95f, 1f)); SetFloat(Window, "_SpecSize", 0.12f);

                Glow = Make("HelixGlow", "GodsRhythm/HelixGlow", "Universal Render Pipeline/Unlit", new Color(1f, 0.95f, 0.8f));
                // Enemy attacks: a wisp's orb of silence (an ink-dark core in a pale violet haze) and the
                // Warden's ground shockwave.
                OrbCore = Toon("SilenceOrb", new Color(0.13f, 0.10f, 0.22f));
                SetColor(OrbCore, "_ShadeColor", new Color(0.06f, 0.05f, 0.12f));
                SetColor(OrbCore, "_SpecColor", new Color(0.8f, 0.75f, 1f)); SetFloat(OrbCore, "_SpecSize", 0.06f);
                SetFloat(OrbCore, "_RimStrength", 0.8f);
                OrbHalo = Make("SilenceOrbHalo", "GodsRhythm/HelixGlow", "Universal Render Pipeline/Unlit", new Color(0.32f, 0.27f, 0.6f));
                SetFloat(OrbHalo, "_PulseAmount", 0.45f); SetFloat(OrbHalo, "_PulseSpeed", 9f);
                SetFloat(OrbHalo, "_FresnelStrength", 0f);
                SetFloat(OrbHalo, "_Intensity", 1f);
                Shock = Make("Shockwave", "GodsRhythm/HelixGlow", "Universal Render Pipeline/Unlit", new Color(0.9f, 0.8f, 1f));
                SetFloat(Shock, "_FresnelStrength", 0f); SetFloat(Shock, "_PulseAmount", 0f);
                SetFloat(Shock, "_Cull", 0f); // the line is seen from both sides
                Ocean = Make("Ocean", "GodsRhythm/Ocean", "Universal Render Pipeline/Lit", new Color(0.12f, 0.45f, 0.7f));
                SetColor(Ocean, "_ShallowColor", new Color(0.30f, 0.86f, 0.80f));
                SetColor(Ocean, "_DeepColor", new Color(0.05f, 0.30f, 0.62f));
                SetFloat(Ocean, "_DepthFade", 7f);
                SetColor(Ocean, "_HorizonColor", new Color(0.72f, 0.88f, 1f));
                SetFloat(Ocean, "_HorizonStrength", 0.55f);
                SetFloat(Ocean, "_ShoreFoamWidth", 3.2f);
                SetFloat(Ocean, "_CrestFoamThreshold", 0.74f);
                SetFloat(Ocean, "_CrestFoamCoverage", 0.55f);
                SetFloat(Ocean, "_FoamScale", 1.1f);
                SetFloat(Ocean, "_FoamDistortion", 1.4f);
                SetColor(Ocean, "_SpecColor", new Color(1.25f, 1.15f, 0.95f));
                SetFloat(Ocean, "_SpecSize", 0.02f);   // wider glint area, broken into glitter by the shader
                SetFloat(Ocean, "_SpecSoftness", 0.002f);
                // Clear shallows (the builder turns on the URP Opaque Texture this needs).
                SetFloat(Ocean, "_Refraction", 0.9f);
                SetFloat(Ocean, "_Clarity", 2.4f);
                SetFloat(Ocean, "_RefractionDistortion", 0.035f);
                // Realistic surface detail on top of the toon water: wind chop, sun road and glitter,
                // sky reflection, light through the wave backs, whitecaps with streaky foam.
                SetColor(Ocean, "_DeepColor", new Color(0.02f, 0.19f, 0.50f));
                SetFloat(Ocean, "_HorizonStrength", 0.65f);
                SetFloat(Ocean, "_FresnelPower", 5f);
                SetFloat(Ocean, "_SpecSoftness", 0.004f);
                SetFloat(Ocean, "_CrestFoamCoverage", 0.45f);
                SetFloat(Ocean, "_DetailStrength", 0.7f); SetFloat(Ocean, "_DetailScale", 0.45f);
                SetFloat(Ocean, "_DetailSpeed", 1f); SetFloat(Ocean, "_DetailChop", 0.55f);
                SetFloat(Ocean, "_DetailWindStretch", 2f); SetFloat(Ocean, "_DiffuseDetail", 0.3f);
                SetColor(Ocean, "_SkyZenithColor", new Color(0.20f, 0.47f, 0.92f));
                SetFloat(Ocean, "_EnvReflection", 0.5f);
                SetColor(Ocean, "_SSSColor", new Color(0.08f, 0.72f, 0.62f)); SetFloat(Ocean, "_SSSStrength", 0.6f);
                SetFloat(Ocean, "_GlitterStrength", 0.9f); SetFloat(Ocean, "_GlitterScale", 16f); // fine sparkle, not big flakes up close
                SetFloat(Ocean, "_GlitterSpread", 0.35f); SetFloat(Ocean, "_GlitterSpeed", 5f);
                SetFloat(Ocean, "_SunStreak", 0.6f); SetFloat(Ocean, "_SunStreakPower", 300f);
                SetFloat(Ocean, "_Whitecaps", 0.5f); SetFloat(Ocean, "_WhitecapThreshold", 0.68f);
                SetFloat(Ocean, "_WhitecapSoftness", 0.14f); SetFloat(Ocean, "_FoamStreaks", 0.4f);

                Sky = Make("Sky", "GodsRhythm/SkyGradient", "Skybox/Procedural", Color.white);
                SetColor(Sky, "_TopColor", new Color(0.20f, 0.47f, 0.92f));
                SetColor(Sky, "_HorizonColor", new Color(0.80f, 0.90f, 1f));
                SetColor(Sky, "_BottomColor", new Color(0.60f, 0.76f, 0.92f));
                SetColor(Sky, "_CloudShadeColor", new Color(0.70f, 0.77f, 0.92f));
                SetFloat(Sky, "_CloudCoverage", 0.44f);
                SetFloat(Sky, "_CloudScale", 1.25f);
                SetFloat(Sky, "_CloudSoftness", 0.012f);
                SetFloat(Sky, "_CloudPuff", 1.0f);
                SetFloat(Sky, "_BankHeight", 0.075f);
                SetColor(Sky, "_SunColor", new Color(3.2f, 2.9f, 2.3f)); // HDR, so bloom gives it a natural glare
                SetFloat(Sky, "_SunSize", 0.0018f);
                SetFloat(Sky, "_SunHaloSize", 0.12f);
                SetFloat(Sky, "_SunHaloStrength", 0.22f);
                SetFloat(Sky, "_CloudLining", 0.3f); // the HDR sun makes linings glow; keep them a rim, not a flare
                // Volumetric-looking cumulus: billowed puffs, self-shadow toward the sun, soft grey undersides.
                SetFloat(Sky, "_CloudBillow", 0.8f); SetFloat(Sky, "_CloudEdgeWisp", 0.03f);
                SetFloat(Sky, "_CloudSelfShadow", 1.6f); SetFloat(Sky, "_CloudLightStep", 0.05f);
                SetFloat(Sky, "_CloudUnderside", 0.3f); SetFloat(Sky, "_CloudHaze", 0.45f);
                SetFloat(Sky, "_CloudEvolve", 0.4f);

                Text = Make("WorldText", "GodsRhythm/WorldText", "GUI/Text Shader", new Color(1f, 0.98f, 0.9f));
                var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                if (font != null && font.material != null) Text.mainTexture = font.material.mainTexture;
            }

            internal static Material Toon(string name, Color c, bool vertexColor = false, bool outline = true)
            {
                var mat = Make(name, "GodsRhythm/Toon", "Universal Render Pipeline/Lit", c);
                SetColor(mat, "_ShadeColor", Color.Lerp(c * 0.64f, new Color(0.38f, 0.36f, 0.6f), 0.32f));
                SetFloat(mat, "_UseVertexColor", vertexColor ? 1f : 0f);
                SetFloat(mat, "_OutlineEnabled", outline ? 1f : 0f);
                SetColor(mat, "_OutlineColor", Color.Lerp(c * 0.25f, new Color(0.06f, 0.05f, 0.08f), 0.55f));
                SetFloat(mat, "_OutlineWidth", 1.3f);
                SetFloat(mat, "_RimStrength", 0.25f);
                SetFloat(mat, "_SkyRim", 0.3f);
                SetFloat(mat, "_BandSoftness", 0.04f);
                // No plastic highlights by default (they read as glossy "eyes" on round foliage).
                SetColor(mat, "_SpecColor", Color.black);
                SetFloat(mat, "_PaintStrength", 0f);
                return mat;
            }

            internal static void Paint(Material m, float strength, float scale)
            {
                SetFloat(m, "_PaintStrength", strength);
                SetFloat(m, "_PaintScale", scale);
            }

            /// <summary>Creates (or updates) a material, falling back to a stock URP shader if ours has errors.</summary>
            internal static Material Make(string name, string shaderName, string fallback, Color c)
            {
                string path = Root + "/Materials/" + name + ".mat";
                var shader = Shader.Find(shaderName);
                if (shader == null || ShaderUtil.ShaderHasError(shader))
                {
                    Debug.LogWarning($"[God's Rhythm] Shader '{shaderName}' missing or has errors; using '{fallback}' for {name}. Check the Console for shader errors.");
                    shader = Shader.Find(fallback) ?? Shader.Find("Standard");
                }
                var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (mat == null)
                {
                    mat = new Material(shader) { name = name };
                    AssetDatabase.CreateAsset(mat, path);
                }
                else mat.shader = shader;
                SetColor(mat, "_BaseColor", c);
                SetColor(mat, "_Color", c);
                EditorUtility.SetDirty(mat);
                return mat;
            }

            internal static void SetColor(Material m, string prop, Color c) { if (m.HasProperty(prop)) m.SetColor(prop, c); }
            internal static void SetFloat(Material m, string prop, float v) { if (m.HasProperty(prop)) m.SetFloat(prop, v); }
        }

        // =====================================================================
        // Pieces
        // =====================================================================

        private static GameObject BuildPlayer(Mats m, Vector3 pos)
        {
            var go = new GameObject("Asa");
            go.transform.position = pos;
            var cc = go.AddComponent<CharacterController>();
            cc.height = 1.25f;
            cc.radius = 0.3f;
            cc.center = new Vector3(0f, 0.63f, 0f);
            cc.stepOffset = 0.3f;
            cc.slopeLimit = 50f;
            cc.skinWidth = 0.04f;

            var visualGo = new GameObject("Visual");
            visualGo.transform.SetParent(go.transform, false);
            var visual = visualGo.AddComponent<PlayerVisual>();
            visual.skinMaterial = m.Skin;
            visual.tunicMaterial = m.Tunic;
            visual.hairMaterial = m.Hair;
            visual.scarfMaterial = m.Scarf;
            visual.eyeMaterial = m.Eye;
            visual.eyeWhiteMaterial = m.EyeWhite;
            visual.leatherMaterial = m.WoodDark;
            visual.Build();

            // Song-staff "sword" in the right hand.
            var pivot = new GameObject("SwordPivot").transform;
            pivot.SetParent(visualGo.transform, false);
            pivot.localPosition = new Vector3(0.32f, 0.62f, 0.08f);
            var blade = Prim(PrimitiveType.Cube, "Staff", pivot, new Vector3(0f, 0f, 0.45f), new Vector3(0.05f, 0.05f, 0.9f), m.Wood);
            var tip = Prim(PrimitiveType.Sphere, "StaffTip", pivot, new Vector3(0f, 0f, 0.92f), Vector3.one * 0.12f, m.Glow);
            // Glowing swing trail from the tip (SwordController turns it on during swings).
            var trail = tip.gameObject.AddComponent<TrailRenderer>();
            trail.sharedMaterial = m.Glow;
            trail.time = 0.14f;
            trail.minVertexDistance = 0.03f;
            trail.widthCurve = new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0f));
            trail.widthMultiplier = 0.22f;
            var tg = new Gradient();
            tg.SetKeys(new[] { new GradientColorKey(new Color(1f, 0.95f, 0.75f), 0f), new GradientColorKey(new Color(0.6f, 0.85f, 1f), 1f) },
                       new[] { new GradientAlphaKey(0.9f, 0f), new GradientAlphaKey(0f, 1f) });
            trail.colorGradient = tg;
            trail.shadowCastingMode = ShadowCastingMode.Off;
            trail.emitting = false;
            blade.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.On;

            // The Helix, floating in front of Asa when drawn out.
            var helixGo = new GameObject("Helix");
            helixGo.transform.SetParent(visualGo.transform, false);
            helixGo.transform.localPosition = new Vector3(0f, 0.95f, 0.6f);
            var hv = helixGo.AddComponent<HelixVisual>();
            hv.glowMaterial = m.Glow;

            var pc = go.AddComponent<PlayerController>();
            pc.visual = visualGo.transform;
            var sword = go.AddComponent<SwordController>();
            sword.swordVisual = pivot;
            sword.trail = trail;
            var helix = go.AddComponent<HelixController>();
            helix.visual = hv;
            return go;
        }

        // ---------------------------------------------------------------- village

        private static readonly Color[] RoofColours =
        {
            new Color(0.86f, 0.40f, 0.28f), // terracotta
            new Color(0.36f, 0.50f, 0.70f), // slate blue
            new Color(0.80f, 0.56f, 0.26f), // straw
        };

        private static void BuildVillage(IslandGenerator gen, Transform island, Mats m)
        {
            var parent = new GameObject("Village").transform;
            (Vector3 at, float yaw)[] huts = { (new Vector3(-4f, 0f, -31f), 8f), (new Vector3(6f, 0f, -32.5f), -20f), (new Vector3(-12f, 0f, -27f), 30f) };
            for (int i = 0; i < huts.Length; i++)
            {
                var p = Ground(gen, island, huts[i].at);
                Reserve(p, 4.2f);
                // Face the village square (the path junction).
                Vector3 square = Ground(gen, island, new Vector3(-1f, 0f, -28f));
                Vector3 to = square - p; to.y = 0f;
                float yaw = Quaternion.LookRotation(-to.normalized).eulerAngles.y + huts[i].yaw * 0.3f;
                BuildHut(parent, p, yaw, RoofColours[i % RoofColours.Length], m, i);
            }

            // Lantern posts along the village path.
            Vector2[] lamps = { new Vector2(1.5f, -26f), new Vector2(-3f, -28.2f), new Vector2(2.4f, -30.2f) };
            foreach (var l in lamps) BuildLantern(parent, Ground(gen, island, new Vector3(l.x, 0f, l.y)), m);

            // A low fence around the village edge.
            BuildFence(gen, island, parent, m, new Vector2(-15f, -31f), new Vector2(-7f, -35.5f));
            BuildFence(gen, island, parent, m, new Vector2(9.5f, -35.5f), new Vector2(13f, -29f));
            BuildVillageProps(gen, island, parent, m);
        }

        private static Mesh _smokeMesh;

        private static void ChimneySmoke(Transform hut, Vector3 localTop, Mats m)
        {
            if (_smokeMesh == null) _smokeMesh = SaveMesh(PM.Blob(3f, Color.white, Color.white, 0.22f, 1).ToMesh("SmokePuff"), "SmokePuff");
            var ps = new GameObject("Chimney Smoke").AddComponent<ParticleSystem>();
            ps.transform.SetParent(hut, false);
            ps.transform.localPosition = localTop;
            ps.transform.rotation = Quaternion.Euler(-90f, 0f, 0f); // emit upwards whatever the hut's yaw
            var main = ps.main;
            main.loop = true; main.prewarm = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(3.5f, 5f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.5f, 0.8f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.25f, 0.4f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.maxParticles = 40;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var em = ps.emission; em.rateOverTime = 2.2f;
            var shape = ps.shape; shape.shapeType = ParticleSystemShapeType.Cone; shape.angle = 8f; shape.radius = 0.08f;
            var vel = ps.velocityOverLifetime; vel.enabled = true; vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(0.35f, 0.6f); vel.y = new ParticleSystem.MinMaxCurve(0.1f); vel.z = new ParticleSystem.MinMaxCurve(0.15f, 0.35f);
            var sol = ps.sizeOverLifetime; sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.35f), new Keyframe(0.35f, 1f), new Keyframe(0.8f, 1.15f), new Keyframe(1f, 0f)));
            var noise = ps.noise; noise.enabled = true; noise.strength = 0.25f; noise.frequency = 0.5f;
            var r = ps.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Mesh;
            r.mesh = _smokeMesh;
            r.sharedMaterial = m.Smoke;
            r.alignment = ParticleSystemRenderSpace.World;
            r.shadowCastingMode = ShadowCastingMode.Off;
        }

        private static void BuildVillageProps(IslandGenerator gen, Transform island, Transform parent, Mats m)
        {
            // Barrels and crates by the cottages and the dock.
            (Vector2 at, bool barrel)[] props =
            {
                (new Vector2(-1.6f, -33.4f), true), (new Vector2(-0.9f, -33.9f), true), (new Vector2(-1.3f, -34.6f), false),
                (new Vector2(8.4f, -30.4f), false), (new Vector2(8.9f, -31.2f), true),
                (new Vector2(-14.6f, -24.6f), true),
            };
            foreach (var (at, barrel) in props) Prop(parent, Ground(gen, island, new Vector3(at.x, 0f, at.y)), barrel, m);
            Vector3 shore = HomeDockShore(gen, island);
            // On the first dock plank, at its edges so the walkway stays clear.
            Prop(parent, shore + HomeDockOffset(island, -1.45f, 0.41f, 0.78f), true, m);
            Prop(parent, shore + HomeDockOffset(island, -1.0f, 0.41f, -0.78f), false, m);

            // A washing line between two posts, the laundry flapping in the wind.
            var a = Ground(gen, island, new Vector3(-8.5f, 0f, -35.6f));
            var b = Ground(gen, island, new Vector3(-3.8f, 0f, -36.8f));
            var line = new GameObject("Washing Line").transform;
            line.SetParent(parent, true);
            foreach (var p in new[] { a, b })
                Prim(PrimitiveType.Cylinder, "Post", line, p + Vector3.up * 0.9f, new Vector3(0.08f, 0.9f, 0.08f), m.WoodDark);
            Vector3 ta = a + Vector3.up * 1.75f, tb = b + Vector3.up * 1.75f;
            var rope = Prim(PrimitiveType.Cylinder, "Rope", line, (ta + tb) * 0.5f, new Vector3(0.015f, Vector3.Distance(ta, tb) * 0.5f, 0.015f), m.Sail);
            rope.rotation = Quaternion.FromToRotation(Vector3.up, tb - ta);
            var cloth = new B();
            Color[] cols = { new Color(0.96f, 0.95f, 0.9f), BaseCol(Base.C) * 0.95f, new Color(0.95f, 0.85f, 0.55f), BaseCol(Base.A) * 0.9f, new Color(0.96f, 0.95f, 0.9f) };
            for (int i = 0; i < cols.Length; i++)
            {
                float t = (i + 0.6f) / (cols.Length + 0.2f);
                var at = Vector3.Lerp(ta, tb, t);
                var top = cols[i]; top.a = 0f;                       // pinned to the line
                var bottom = cols[i] * 0.86f; bottom.a = 1f;          // free hem flutters
                float h = RRange(0.45f, 0.7f), w = RRange(0.4f, 0.6f);
                cloth.Append(PM.Box(new Vector3(w, h, 0.02f), top, bottom),
                    Matrix4x4.TRS(at - Vector3.up * (h * 0.5f + 0.02f), Quaternion.LookRotation(Vector3.Cross(tb - ta, Vector3.up)), Vector3.one), Color.white);
            }
            MeshObj("Laundry", line, SaveMesh(cloth.ToMesh("Laundry"), "Laundry"), m.Cloth, Vector3.zero, Quaternion.identity, Vector3.one);
        }

        private static void Prop(Transform parent, Vector3 p, bool barrel, Mats m)
        {
            var t = new GameObject(barrel ? "Barrel" : "Crate").transform;
            t.SetParent(parent, true);
            t.position = p;
            t.rotation = Quaternion.Euler(0f, R01() * 360f, 0f);
            if (barrel)
            {
                Prim(PrimitiveType.Cylinder, "Staves", t, new Vector3(0f, 0.45f, 0f), new Vector3(0.62f, 0.45f, 0.62f), m.Wood, collider: true);
                foreach (float y in new[] { 0.16f, 0.74f })
                    Prim(PrimitiveType.Cylinder, "Hoop", t, new Vector3(0f, y, 0f), new Vector3(0.66f, 0.035f, 0.66f), m.WoodDark);
                Prim(PrimitiveType.Cylinder, "Lid", t, new Vector3(0f, 0.905f, 0f), new Vector3(0.54f, 0.01f, 0.54f), m.WoodDark);
            }
            else
            {
                Prim(PrimitiveType.Cube, "Crate", t, new Vector3(0f, 0.32f, 0f), Vector3.one * 0.64f, m.Wood, collider: true);
                // Planked frame on the edges.
                for (int i = 0; i < 4; i++)
                {
                    float sx = (i & 1) == 0 ? -1f : 1f, sz = (i & 2) == 0 ? -1f : 1f;
                    Prim(PrimitiveType.Cube, "Edge", t, new Vector3(sx * 0.31f, 0.32f, sz * 0.31f), new Vector3(0.07f, 0.66f, 0.07f), m.WoodDark);
                }
                Prim(PrimitiveType.Cube, "Band", t, new Vector3(0f, 0.32f, 0f), new Vector3(0.66f, 0.08f, 0.66f), m.WoodDark);
            }
        }

        private static void BuildHut(Transform parent, Vector3 p, float yaw, Color roofCol, Mats m, int index)
        {
            var hut = new GameObject("Hut").transform;
            hut.SetParent(parent, true);
            hut.position = p;
            hut.rotation = Quaternion.Euler(0f, yaw, 0f);

            const float W = 3.4f, D = 3.0f, H = 2.3f;
            // Plaster walls on a stone footing (the footing hides the slope under the hut).
            var footing = Prim(PrimitiveType.Cube, "Footing", hut, new Vector3(0f, -0.25f, 0f), new Vector3(W + 0.25f, 0.9f, D + 0.25f), m.Stone);
            Prim(PrimitiveType.Cube, "Walls", hut, new Vector3(0f, H * 0.5f, 0f), new Vector3(W, H, D), m.Plaster, collider: true);
            // Timber frame: corner posts, a mid beam and the top plate.
            for (int sx = -1; sx <= 1; sx += 2)
                for (int sz = -1; sz <= 1; sz += 2)
                    Prim(PrimitiveType.Cube, "Post", hut, new Vector3(sx * (W * 0.5f), H * 0.5f, sz * (D * 0.5f)), new Vector3(0.22f, H + 0.05f, 0.22f), m.WoodDark);
            Prim(PrimitiveType.Cube, "Beam", hut, new Vector3(0f, H - 0.06f, 0f), new Vector3(W + 0.12f, 0.16f, D + 0.12f), m.WoodDark);
            Prim(PrimitiveType.Cube, "Beam", hut, new Vector3(0f, 0.95f, -D * 0.5f), new Vector3(W, 0.1f, 0.06f), m.WoodDark);

            // Gable roof with overhang, plus the plaster gable triangles.
            float rise = 1.55f;
            // The roof mesh's ridge runs along its local Z; turned 90 degrees it runs along the hut's X,
            // so its "width" (across the ridge) is the hut depth and its "depth" is the hut width.
            var roofMesh = SaveMesh(PM.GableRoof(D + 0.9f, W + 0.9f, rise, 0.18f, roofCol, roofCol * 0.55f + new Color(0.05f, 0.03f, 0.03f)).ToMesh("HutRoof" + index), "HutRoof" + index);
            var roof = MeshObj("Roof", hut, roofMesh, m.Roof, new Vector3(0f, H + 0.05f, 0f), Quaternion.Euler(0f, 90f, 0f), Vector3.one);
            var rc = roof.gameObject.AddComponent<MeshCollider>(); rc.sharedMesh = roofMesh; rc.convex = true;
            var gableMesh = SaveMesh(PM.GableWall(D - 0.02f, rise - 0.1f, W - 0.02f, Color.white).ToMesh("Gable" + index), "Gable" + index);
            MeshObj("Gables", hut, gableMesh, m.Plaster, new Vector3(0f, H, 0f), Quaternion.Euler(0f, 90f, 0f), Vector3.one, outline: true);

            // Door with frame and step; two windows with sills and shutters.
            Prim(PrimitiveType.Cube, "DoorFrame", hut, new Vector3(0f, 0.85f, -D * 0.5f - 0.03f), new Vector3(1.15f, 1.75f, 0.06f), m.WoodDark);
            Prim(PrimitiveType.Cube, "Door", hut, new Vector3(0f, 0.8f, -D * 0.5f - 0.06f), new Vector3(0.9f, 1.6f, 0.05f), m.Wood);
            Prim(PrimitiveType.Sphere, "Knob", hut, new Vector3(0.3f, 0.8f, -D * 0.5f - 0.1f), Vector3.one * 0.08f, m.WoodDark);
            Prim(PrimitiveType.Cube, "Step", hut, new Vector3(0f, 0.05f, -D * 0.5f - 0.35f), new Vector3(1.3f, 0.22f, 0.6f), m.Stone, collider: true);
            foreach (float sx in new[] { -1f, 1f })
            {
                Vector3 wp = new Vector3(sx * W * 0.5f + sx * 0.02f, 1.35f, 0f);
                Prim(PrimitiveType.Cube, "Window", hut, wp, new Vector3(0.05f, 0.7f, 0.8f), m.Window);
                Prim(PrimitiveType.Cube, "WindowFrame", hut, wp + new Vector3(sx * 0.01f, 0f, 0f), new Vector3(0.04f, 0.08f, 0.85f), m.WoodDark);
                Prim(PrimitiveType.Cube, "Sill", hut, wp + new Vector3(sx * 0.06f, -0.4f, 0f), new Vector3(0.14f, 0.08f, 0.95f), m.WoodDark);
                // Flower box under the window, in the Helix colours.
                Prim(PrimitiveType.Cube, "FlowerBox", hut, wp + new Vector3(sx * 0.12f, -0.52f, 0f), new Vector3(0.18f, 0.16f, 0.85f), m.Wood);
                var box = new B();
                for (int f = 0; f < 5; f++)
                {
                    var col = BaseCol((Base)((f + index) % 3)); // A, T or C (green G would vanish in the leaves)
                    box.Append(PM.Blob(f * 3.3f + index, col * 1.1f, col * 0.7f, 0.25f, 1),
                        Matrix4x4.TRS(new Vector3(0f, 0f, -0.32f + f * 0.16f), Quaternion.identity, Vector3.one * 0.09f), Sway(0.12f));
                }
                var boxMesh = SaveMesh(box.ToMesh("Flowers"), "WindowFlowers");
                MeshObj("Flowers", hut, boxMesh, m.Foliage, wp + new Vector3(sx * 0.12f, -0.4f, 0f), Quaternion.identity, Vector3.one, outline: false);
            }
            // Stone chimney on one side of the ridge, with puffs of cartoon smoke drifting downwind.
            Prim(PrimitiveType.Cube, "Chimney", hut, new Vector3(0.75f, H + rise * 0.9f, 0.7f), new Vector3(0.45f, 1.3f, 0.45f), m.Stone);
            ChimneySmoke(hut, new Vector3(0.75f, H + rise * 0.9f + 0.7f, 0.7f), m);
            footing.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.On;
        }

        private static void BuildLantern(Transform parent, Vector3 p, Mats m)
        {
            var t = new GameObject("Lantern").transform;
            t.SetParent(parent, true);
            t.position = p;
            Prim(PrimitiveType.Cylinder, "Pole", t, new Vector3(0f, 1.1f, 0f), new Vector3(0.09f, 1.1f, 0.09f), m.WoodDark, collider: true);
            Prim(PrimitiveType.Cube, "Arm", t, new Vector3(0.22f, 2.1f, 0f), new Vector3(0.5f, 0.06f, 0.06f), m.WoodDark);
            // Open lantern: a cap and a base with the glowing light between them.
            Prim(PrimitiveType.Cube, "Cap", t, new Vector3(0.42f, 2.0f, 0f), new Vector3(0.28f, 0.07f, 0.28f), m.WoodDark);
            Prim(PrimitiveType.Cube, "Base", t, new Vector3(0.42f, 1.7f, 0f), new Vector3(0.2f, 0.05f, 0.2f), m.WoodDark);
            Prim(PrimitiveType.Sphere, "Light", t, new Vector3(0.42f, 1.85f, 0f), new Vector3(0.18f, 0.24f, 0.18f), m.Glow);
        }

        private static void BuildFence(IslandGenerator gen, Transform island, Transform parent, Mats m, Vector2 a, Vector2 b)
        {
            var t = new GameObject("Fence").transform;
            t.SetParent(parent, true);
            int posts = Mathf.Max(2, Mathf.RoundToInt(Vector2.Distance(a, b) / 1.6f) + 1);
            Vector3 prev = Vector3.zero;
            for (int i = 0; i < posts; i++)
            {
                var q = Vector2.Lerp(a, b, i / (float)(posts - 1));
                var p = Ground(gen, island, new Vector3(q.x, 0f, q.y));
                Prim(PrimitiveType.Cube, "FencePost", t, p + Vector3.up * 0.45f, new Vector3(0.14f, 0.95f, 0.14f), m.Wood);
                if (i > 0)
                {
                    foreach (float h in new[] { 0.35f, 0.7f })
                    {
                        var rail = Prim(PrimitiveType.Cube, "Rail", t, (p + prev) * 0.5f + Vector3.up * h, new Vector3(0.06f, 0.08f, Vector3.Distance(p, prev) + 0.1f), m.Wood);
                        rail.rotation = Quaternion.LookRotation(p - prev);
                    }
                }
                prev = p;
            }
        }

        // ---------------------------------------------------------------- nature

        private static void BuildTrees(IslandGenerator gen, Transform island, Mats m, Transform parent)
        {
            var placed = new List<Vector3>();
            TreeClimbData.Clear();
            int attempts = 0, broad = 0, pines = 0, palms = 0;
            while (attempts++ < 2600 && broad + pines + palms < 70)
            {
                // The old island (the core); the wilderness beyond gets BuildWildScatter.
                float a = R01() * Mathf.PI * 2f, r = Mathf.Sqrt(R01()) * CoreR(gen) * 1.05f;
                var lp = new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r);
                float h = gen.HeightAt(lp.x, lp.z);
                if (h < gen.beachHeight - 0.25f) continue;
                Vector3 p = island.TransformPoint(new Vector3(lp.x, h, lp.z));
                if (Slope(gen, lp) > 0.3f || IsReserved(p, 1.5f) || gen.PathDistance(new Vector2(lp.x, lp.z)) < 2.4f) continue;
                bool tooClose = false;
                foreach (var q in placed) if ((q - p).sqrMagnitude < 4.2f * 4.2f) { tooClose = true; break; }
                if (tooClose) continue;
                // Groves: trees cluster where a slow noise is high, leaving open meadows elsewhere.
                float grove = Mathf.PerlinNoise(lp.x * 0.045f + 3.3f, lp.z * 0.045f + 8.1f);
                bool beach = h < gen.beachHeight + 0.9f;
                if (!beach && grove < 0.48f && R01() > 0.15f) continue;

                if (beach) { if (palms >= 14) continue; BuildPalm(parent, p, m, RRange(0.85f, 1.2f)); palms++; }
                else if (h > 6.5f && R01() < 0.55f) { BuildPine(parent, p, m, RRange(0.8f, 1.25f)); pines++; }
                else { BuildBroadleaf(parent, p, m, RRange(0.8f, 1.3f)); broad++; }
                placed.Add(p);
            }
        }

        private static Color Jitter(Color c, float amount)
        {
            Color.RGBToHSV(c, out float h, out float s, out float v);
            h = Mathf.Repeat(h + RRange(-amount, amount) * 0.08f, 1f);
            s = Mathf.Clamp01(s * RRange(1f - amount, 1f + amount * 0.5f));
            v = Mathf.Clamp01(v * RRange(1f - amount * 0.6f, 1f + amount * 0.4f));
            return Color.HSVToRGB(h, s, v);
        }

        /// <summary>A broadleaf tree's mesh (pivot at the trunk foot). Also used for the shared wilderness variants.</summary>
        private static B BroadleafShape(out float seed, out float height, out float trunkBend)
        {
            var tree = new B();
            seed = RRange(0f, 100f);
            height = RRange(2.2f, 2.9f);
            var barkLo = new Color(0.36f, 0.24f, 0.17f); var barkHi = new Color(0.52f, 0.36f, 0.24f);
            trunkBend = RRange(0.1f, 0.45f);
            tree.Append(PM.Trunk(height + 0.4f, 0.3f, 0.15f, trunkBend, seed, barkLo, barkHi), Matrix4x4.identity, Color.white);
            var top = Jitter(new Color(0.44f, 0.72f, 0.24f), 0.35f);
            var bottom = Jitter(new Color(0.09f, 0.30f, 0.22f), 0.3f);
            int clumps = 3 + _rng.Next(3);
            for (int i = 0; i < clumps; i++)
            {
                float a = i / (float)clumps * Mathf.PI * 2f + R01();
                float rr = i == 0 ? 0f : RRange(0.55f, 0.95f);
                Vector3 c = new Vector3(Mathf.Cos(a) * rr, height + 0.6f + RRange(-0.2f, 0.55f) + (i == 0 ? 0.45f : 0f), Mathf.Sin(a) * rr);
                float s = i == 0 ? RRange(1.25f, 1.5f) : RRange(0.85f, 1.15f);
                tree.Append(PM.Blob(seed + i * 7.1f, top, bottom), Matrix4x4.TRS(c, Quaternion.Euler(0f, R01() * 360f, 0f), Vector3.one * s), Sway(0.6f));
            }
            return tree;
        }

        private static void BuildBroadleaf(Transform parent, Vector3 p, Mats m, float scale)
        {
            var tree = BroadleafShape(out float seed, out float height, out float trunkBend);
            var placedTree = PlaceTree(parent, "Tree", p, scale, tree, m.Foliage, 0.28f, height);

            // Climbing data (FoliageTrees copies it onto the tree's FoliageInteraction). PM.Trunk's centre line is
            // the quadratic curve pivot -> (0, H/2, 0) -> H up + bend sideways; Asa perches on top of the
            // central leaf clump (the highest leaves near the axis).
            float trunkH = height + 0.4f;
            var bendDir = new Vector3(Mathf.Cos(seed * 3.1f), 0f, Mathf.Sin(seed * 3.1f));
            float perchY = trunkH;
            foreach (var v in tree.V) if (v.x * v.x + v.z * v.z < 0.25f) perchY = Mathf.Max(perchY, v.y);
            TreeClimbData[placedTree] = new TreeClimbInfo
            {
                Bend = Vector3.up * (trunkH * 0.5f),
                Top = Vector3.up * trunkH + bendDir * trunkBend,
                Perch = new Vector3(0f, perchY - 0.12f, 0f),
            };
        }

        /// <summary>A pine's mesh (pivot at the trunk foot). Also used for the shared wilderness variants.</summary>
        private static B PineShape()
        {
            var tree = new B();
            float seed = RRange(0f, 100f);
            tree.Append(PM.Trunk(4.2f, 0.26f, 0.08f, 0.05f, seed, new Color(0.34f, 0.22f, 0.16f), new Color(0.45f, 0.30f, 0.2f)), Matrix4x4.identity, Color.white);
            var top = Jitter(new Color(0.30f, 0.62f, 0.38f), 0.25f);
            var rim = Jitter(new Color(0.12f, 0.34f, 0.28f), 0.2f);
            int tiers = 4;
            for (int i = 0; i < tiers; i++)
            {
                float t = i / (float)(tiers - 1);
                float rad = Mathf.Lerp(1.9f, 0.7f, t);
                tree.Append(PM.ConeTier(rad, Mathf.Lerp(1.7f, 1.2f, t), seed + i, Color.Lerp(top, top * 1.15f, t), rim),
                    Matrix4x4.TRS(Vector3.up * (1.3f + i * 1.05f), Quaternion.Euler(0f, i * 23f + seed, 0f), Vector3.one), Color.white);
            }
            return tree;
        }

        private static void BuildPine(Transform parent, Vector3 p, Mats m, float scale)
        {
            var tree = PineShape();
            PlaceTree(parent, "Pine", p, scale, tree, m.Foliage, 0.26f, 2.5f);
        }

        private static void BuildPalm(Transform parent, Vector3 p, Mats m, float scale)
        {
            var tree = PalmShape(out float height, out Vector3 crown);
            var placedPalm = PlaceTree(parent, "Palm", p, scale, tree, m.FoliageThin, 0.2f, height);
            // Climbing data: the trunk curves from the pivot through (0, H/2, 0) to the crown; Asa perches on
            // the boss of frond bases.
            TreeClimbData[placedPalm] = new TreeClimbInfo
            {
                Bend = Vector3.up * (height * 0.5f),
                Top = crown,
                Perch = crown + Vector3.up * 0.1f,
            };
        }

        /// <summary>A palm's mesh (pivot at the trunk foot) and its crown. Also used for the shared wilderness variants.</summary>
        private static B PalmShape(out float height, out Vector3 crown)
        {
            var tree = new B();
            float seed = RRange(0f, 100f);
            height = RRange(3.6f, 4.6f);
            float bend = RRange(0.9f, 1.6f);
            // Ringed trunk: alternate light/dark bands per ring.
            var trunk = PM.Trunk(height, 0.2f, 0.13f, bend, seed, new Color(0.50f, 0.38f, 0.26f), new Color(0.66f, 0.52f, 0.36f), 6, 9);
            for (int i = 0; i < trunk.C.Count; i++) if ((i / 7) % 2 == 1) trunk.C[i] *= 0.82f;
            tree.Append(trunk, Matrix4x4.identity, Color.white);
            var dir = new Vector3(Mathf.Cos(seed * 3.1f), 0f, Mathf.Sin(seed * 3.1f));
            crown = Vector3.up * height + dir * bend;
            int fronds = 7 + _rng.Next(3);
            var c0 = Jitter(new Color(0.26f, 0.52f, 0.26f), 0.2f); var c1 = Jitter(new Color(0.55f, 0.80f, 0.32f), 0.25f);
            for (int i = 0; i < fronds; i++)
            {
                float yaw = i / (float)fronds * 360f + RRange(-12f, 12f);
                tree.Append(PM.Frond(RRange(1.9f, 2.5f), 0.42f, RRange(0.55f, 0.9f), c0, c1),
                    Matrix4x4.TRS(crown, Quaternion.Euler(RRange(-12f, 8f), yaw, 0f), Vector3.one), Color.white);
            }
            for (int i = 0; i < 3; i++)
                tree.Append(PM.Blob(seed + i, new Color(0.5f, 0.34f, 0.2f), new Color(0.3f, 0.2f, 0.12f), 0.1f, 1),
                    Matrix4x4.TRS(crown + new Vector3(Mathf.Cos(i * 2.1f) * 0.2f, -0.2f, Mathf.Sin(i * 2.1f) * 0.2f), Quaternion.identity, Vector3.one * 0.16f), Sway(0.35f));
            return tree;
        }

        /// <summary>Mesh-space trunk curve and perch of a climbable tree (see FoliageInteraction.climbable).</summary>
        private struct TreeClimbInfo
        {
            public Vector3 Bend, Top, Perch;
        }

        // Filled by BuildBroadleaf / BuildPalm, read by the Foliage module when it adds FoliageInteraction.
        private static readonly Dictionary<Transform, TreeClimbInfo> TreeClimbData = new Dictionary<Transform, TreeClimbInfo>();

        private static Transform PlaceTree(Transform parent, string name, Vector3 p, float scale, B mesh, Material mat, float trunkRadius, float trunkHeight)
        {
            var saved = SaveMesh(mesh.ToMesh(name), name);
            var t = MeshObj(name, parent, saved, mat, p - Vector3.up * 0.15f, Quaternion.Euler(0f, R01() * 360f, 0f), Vector3.one * scale);
            var col = t.gameObject.AddComponent<CapsuleCollider>();
            col.radius = trunkRadius;
            col.height = trunkHeight;
            col.center = new Vector3(0f, trunkHeight * 0.5f, 0f);
            return t;
        }

        // ---------------------------------------------------------------- wilderness scatter

        private const float WildCellSize = 100f; // m: one merged mesh per material per cell
        private const int WildTreeTarget = 200, WildPalmMax = 30, WildRockTarget = 110, WildBushTarget = 140;

        private sealed class WildCell
        {
            public readonly B Foliage = new B(), Thin = new B(), Rock = new B();
        }

        /// <summary>
        /// Trees, rocks and bushes on the wilderness beyond the old island (only on an island with a core), at a
        /// controlled density. Trees reuse 12 shared shapes per species; everything is merged into one mesh per
        /// material per 100 m cell, with collider-only trunks and boulders. Not interactive (no rustle, no
        /// climbing). Runs after every module, so it keeps off their reserved places, paths and colliders, and has
        /// its own random stream (nothing built before or after it changes).
        /// </summary>
        private static void BuildWildScatter(IslandGenerator gen, Transform island, Mats m)
        {
            if (gen == null || island == null || gen.coreRadius <= 0f) return;
            var savedRng = _rng;
            _rng = new System.Random(2626);
            try { WildScatter(gen, island, m); }
            finally { _rng = savedRng; }
        }

        private static void WildScatter(IslandGenerator gen, Transform island, Mats m)
        {
            Physics.SyncTransforms();
            var natureGo = GameObject.Find("Nature");
            if (natureGo == null) { natureGo = new GameObject("Nature"); natureGo.isStatic = true; }
            var wild = new GameObject("Wilderness").transform;
            wild.SetParent(natureGo.transform, false);
            wild.gameObject.isStatic = true;
            var colliders = new GameObject("Wilderness Colliders").transform;
            colliders.SetParent(wild, false);
            colliders.gameObject.isStatic = true;
            // The island's boulders wear the strata copy of the rock material (Scenery module), when it exists.
            var rockMat = AssetDatabase.LoadAssetAtPath<Material>(Root + "/Materials/RockStrata.mat");
            if (rockMat == null) rockMat = m.RockMat;

            // Shared shapes.
            const int variants = 12;
            var broad = new B[variants];
            var broadH = new float[variants];
            var pines = new B[variants];
            var palms = new B[8];
            var palmH = new float[palms.Length];
            for (int i = 0; i < variants; i++) broad[i] = BroadleafShape(out _, out broadH[i], out _);
            for (int i = 0; i < variants; i++) pines[i] = PineShape();
            for (int i = 0; i < palms.Length; i++) palms[i] = PalmShape(out palmH[i], out _);

            var cells = new Dictionary<Vector2Int, WildCell>();
            WildCell CellAt(Vector3 p)
            {
                var key = new Vector2Int(Mathf.FloorToInt(p.x / WildCellSize), Mathf.FloorToInt(p.z / WildCellSize));
                if (!cells.TryGetValue(key, out var c)) { c = new WildCell(); cells[key] = c; }
                return c;
            }

            Vector2 lc = gen.LandCentreLocal;
            float sampleR = gen.LandRadius * 1.2f;
            float coreR = gen.coreRadius;
            // A random point on the land, outside the old island (its own scatter covers that; a little overlap at the seam).
            bool Sample(out Vector3 lp)
            {
                float a = R01() * Mathf.PI * 2f, r = Mathf.Sqrt(R01()) * sampleR;
                lp = new Vector3(lc.x + Mathf.Cos(a) * r, 0f, lc.y + Mathf.Sin(a) * r);
                lp.y = gen.HeightAt(lp.x, lp.z);
                return new Vector2(lp.x, lp.z).magnitude > coreR * 0.95f;
            }
            var overlap = new Collider[16];
            // Anything solid already there (not the ground itself): huts, cliffs, the dock, props, trunks.
            bool Blocked(Vector3 p, float radius)
            {
                int n = Physics.OverlapSphereNonAlloc(p + Vector3.up * (radius + 0.3f), radius, overlap, ~(1 << 2), QueryTriggerInteraction.Ignore);
                for (int i = 0; i < n; i++)
                {
                    var c = overlap[i];
                    if (c == null || IsIslandGround(c) || c is CharacterController) continue;
                    return true;
                }
                return false;
            }
            // Woods where a slow noise is high, meadows between.
            float Grove(Vector3 lp) => Mathf.PerlinNoise(lp.x * 0.022f + 13.3f, lp.z * 0.022f - 4.1f);

            var placed = new List<Vector3>();
            foreach (Transform ch in natureGo.transform)
                if (ch.name == "Tree" || ch.name == "Pine" || ch.name == "Palm") placed.Add(ch.position);

            // ---- Trees
            int trees = 0, palmCount = 0, attempts = 0;
            while (attempts++ < 14000 && trees < WildTreeTarget)
            {
                if (!Sample(out var lp)) continue;
                float h = lp.y;
                if (h < gen.beachHeight - 0.25f || Slope(gen, lp) > 0.32f) continue;
                if (gen.PathDistance(new Vector2(lp.x, lp.z)) < 2.6f) continue;
                Vector3 p = island.TransformPoint(lp);
                if (IsReserved(p, 2f)) continue;
                bool beach = h < gen.beachHeight + 0.9f;
                if (beach) { if (palmCount >= WildPalmMax || R01() > 0.5f) continue; }
                else if (Grove(lp) < 0.5f && R01() > 0.1f) continue;
                float spacing = beach ? 5f : 4.4f;
                bool close = false;
                foreach (var q in placed) if ((q - p).sqrMagnitude < spacing * spacing) { close = true; break; }
                if (close || Blocked(p, 1.2f)) continue;

                Vector3 foot = p - Vector3.up * 0.15f;
                var rot = Quaternion.Euler(0f, R01() * 360f, 0f);
                var cell = CellAt(p);
                if (beach)
                {
                    int v = _rng.Next(palms.Length);
                    float s = RRange(0.85f, 1.2f);
                    cell.Thin.Append(palms[v], Matrix4x4.TRS(foot, rot, Vector3.one * s), Color.white);
                    WildTrunk(colliders, foot, 0.2f * s, palmH[v] * s);
                    palmCount++;
                }
                else if (h > 6.5f && R01() < 0.6f)
                {
                    int v = _rng.Next(variants);
                    float s = RRange(0.8f, 1.3f);
                    cell.Foliage.Append(pines[v], Matrix4x4.TRS(foot, rot, Vector3.one * s), Color.white);
                    WildTrunk(colliders, foot, 0.26f * s, 2.5f * s);
                }
                else
                {
                    int v = _rng.Next(variants);
                    float s = RRange(0.8f, 1.35f);
                    cell.Foliage.Append(broad[v], Matrix4x4.TRS(foot, rot, Vector3.one * s), Color.white);
                    WildTrunk(colliders, foot, 0.28f * s, broadH[v] * s);
                }
                placed.Add(p);
                trees++;
            }

            Physics.SyncTransforms(); // the new trunks block rocks and bushes too

            // ---- Rocks: on the beaches, the steep slopes and the odd lone boulder in the grass
            var light = new Color(0.78f, 0.74f, 0.70f); var dark = new Color(0.46f, 0.43f, 0.46f);
            int rocks = 0;
            attempts = 0;
            while (attempts++ < 9000 && rocks < WildRockTarget)
            {
                if (!Sample(out var lp)) continue;
                float h = lp.y;
                float slope = Slope(gen, lp);
                bool shoreline = h > -0.8f && h < gen.beachHeight + 0.2f;
                bool steep = slope > 0.22f && h > gen.beachHeight;
                bool lone = !shoreline && !steep && h > gen.beachHeight + 0.5f && R01() < 0.06f;
                if (!shoreline && !steep && !lone) continue;
                if (gen.PathDistance(new Vector2(lp.x, lp.z)) < 1.8f) continue;
                Vector3 p = island.TransformPoint(lp);
                if (IsReserved(p, 1f) || Blocked(p, 0.6f)) continue;
                float size = shoreline ? RRange(0.35f, 1.5f) : RRange(0.3f, 1.0f);
                if (R01() < 0.1f) size *= 1.9f; // the odd big boulder
                var rock = PM.Rock(RRange(0f, 50f), Jitter(light, 0.1f), dark, RRange(0.22f, 0.38f));
                var mtx = Matrix4x4.TRS(p - Vector3.up * size * 0.25f, Quaternion.Euler(RRange(-8f, 8f), R01() * 360f, RRange(-8f, 8f)),
                    new Vector3(size * RRange(0.9f, 1.4f), size * RRange(0.6f, 1f), size * RRange(0.9f, 1.3f)));
                CellAt(p).Rock.Append(rock, mtx, Color.white);
                if (size > 1.2f) WildBoulder(colliders, p, size);
                rocks++;
            }

            // ---- Bushes, gathered round the wood edges
            int bushes = 0;
            attempts = 0;
            while (attempts++ < 7000 && bushes < WildBushTarget)
            {
                if (!Sample(out var lp)) continue;
                float h = lp.y;
                if (h < gen.beachHeight + 0.2f || Slope(gen, lp) > 0.28f) continue;
                if (gen.PathDistance(new Vector2(lp.x, lp.z)) < 1.6f) continue;
                if (Grove(lp) < 0.38f && R01() > 0.3f) continue;
                Vector3 p = island.TransformPoint(lp);
                if (IsReserved(p, 0.8f) || Blocked(p, 0.5f)) continue;
                var b = CellAt(p).Foliage;
                float s = RRange(0.45f, 0.9f);
                var top = Jitter(new Color(0.40f, 0.68f, 0.24f), 0.3f);
                var bottom = Jitter(new Color(0.08f, 0.28f, 0.20f), 0.25f);
                int lumps = 1 + _rng.Next(3);
                for (int i = 0; i < lumps; i++)
                {
                    var off = new Vector3(RRange(-0.5f, 0.5f), 0f, RRange(-0.5f, 0.5f)) * s;
                    b.Append(PM.Blob(RRange(0f, 80f), top, bottom, 0.25f, 1),
                        Matrix4x4.TRS(p + off + Vector3.up * s * 0.45f, Quaternion.Euler(0f, R01() * 360f, 0f), Vector3.one * s * RRange(0.8f, 1.1f)), Sway(0.35f));
                }
                if (R01() < 0.35f)
                {
                    var col = BaseCol((Base)_rng.Next(3));
                    for (int f = 0; f < 6; f++)
                    {
                        float fa = R01() * Mathf.PI * 2f;
                        var fp = p + new Vector3(Mathf.Cos(fa) * s * 0.75f, s * RRange(0.6f, 1.15f), Mathf.Sin(fa) * s * 0.75f);
                        b.Append(PM.Blob(f, col * 1.15f, col * 0.8f, 0.2f, 0), Matrix4x4.TRS(fp, Quaternion.identity, Vector3.one * 0.1f), Sway(0.35f));
                    }
                }
                bushes++;
            }

            // ---- One mesh per material per cell
            int renderers = 0, verts = 0;
            foreach (var kv in cells)
            {
                var c = kv.Value;
                renderers += WildEmit(wild, "Wild Trees", c.Foliage, m.Foliage, ref verts);
                renderers += WildEmit(wild, "Wild Palms", c.Thin, m.FoliageThin, ref verts);
                renderers += WildEmit(wild, "Wild Rocks", c.Rock, rockMat, ref verts);
            }
            Debug.Log($"[God's Rhythm] Wilderness: {trees} trees ({palmCount} palms), {rocks} rocks, {bushes} bushes in {renderers} merged meshes ({verts} vertices).");
        }

        private static int WildEmit(Transform parent, string name, B b, Material mat, ref int verts)
        {
            if (b.V.Count == 0) return 0;
            verts += b.V.Count;
            var mesh = SaveMesh(b.ToMesh(name), name.Replace(" ", ""));
            MeshObj(name, parent, mesh, mat, Vector3.zero, Quaternion.identity, Vector3.one);
            return 1;
        }

        /// <summary>A collider-only trunk for a merged wilderness tree (static; the mesh is drawn by its cell).</summary>
        private static void WildTrunk(Transform parent, Vector3 foot, float radius, float height)
        {
            var go = new GameObject("Wild Trunk");
            go.transform.SetParent(parent, false);
            go.transform.position = foot;
            go.isStatic = true;
            var col = go.AddComponent<CapsuleCollider>();
            col.radius = radius;
            col.height = Mathf.Max(height, radius * 2f);
            col.center = new Vector3(0f, col.height * 0.5f, 0f);
        }

        /// <summary>A collider-only boulder for a big merged wilderness rock.</summary>
        private static void WildBoulder(Transform parent, Vector3 p, float size)
        {
            var go = new GameObject("Wild Boulder");
            go.transform.SetParent(parent, false);
            go.transform.position = p;
            go.isStatic = true;
            var col = go.AddComponent<SphereCollider>();
            col.radius = size * 0.5f;
            col.center = new Vector3(0f, size * 0.1f, 0f);
        }

        private static void BuildRocks(IslandGenerator gen, Transform island, Mats m, Transform parent)
        {
            var light = new Color(0.78f, 0.74f, 0.70f); var dark = new Color(0.46f, 0.43f, 0.46f);
            var all = new B();
            int count = 0, attempts = 0;
            while (attempts++ < 3000 && count < 90)
            {
                float a = R01() * Mathf.PI * 2f, r = Mathf.Lerp(0.55f, 1.12f, Mathf.Sqrt(R01())) * CoreR(gen);
                var lp = new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r);
                float h = gen.HeightAt(lp.x, lp.z);
                float slope = Slope(gen, lp);
                bool shoreline = h > -0.8f && h < gen.beachHeight + 0.2f;
                bool cliff = slope > 0.25f && h > gen.beachHeight;
                if (!shoreline && !cliff) continue;
                Vector3 p = island.TransformPoint(new Vector3(lp.x, h, lp.z));
                if (IsReserved(p, 1f) || gen.PathDistance(new Vector2(lp.x, lp.z)) < 1.8f) continue;
                float size = shoreline ? RRange(0.35f, 1.5f) : RRange(0.3f, 0.9f);
                if (R01() < 0.08f) size *= 1.8f; // the odd boulder
                var rock = PM.Rock(RRange(0f, 50f), Jitter(light, 0.1f), dark, RRange(0.22f, 0.38f));
                var mtx = Matrix4x4.TRS(p - Vector3.up * size * 0.25f, Quaternion.Euler(RRange(-8f, 8f), R01() * 360f, RRange(-8f, 8f)),
                    new Vector3(size * RRange(0.9f, 1.4f), size * RRange(0.6f, 1f), size * RRange(0.9f, 1.3f)));
                if (size > 1.2f)
                {
                    // Big rocks get their own object and a collider.
                    var mesh = SaveMesh(rock.ToMesh("Boulder"), "Boulder");
                    var go = MeshObj("Boulder", parent, mesh, m.RockMat, Vector3.zero, Quaternion.identity, Vector3.one);
                    go.position = mtx.GetColumn(3);
                    go.rotation = mtx.rotation;
                    go.localScale = mtx.lossyScale;
                    var mc = go.gameObject.AddComponent<MeshCollider>(); mc.sharedMesh = mesh; mc.convex = true;
                }
                else all.Append(rock, mtx, Color.white);
                count++;
            }
            var small = SaveMesh(all.ToMesh("Rocks"), "Rocks");
            MeshObj("Rocks", parent, small, m.RockMat, Vector3.zero, Quaternion.identity, Vector3.one);
        }

        private static void BuildBushes(IslandGenerator gen, Transform island, Mats m, Transform parent)
        {
            var all = new B();
            int count = 0, attempts = 0;
            while (attempts++ < 2500 && count < 70)
            {
                float a = R01() * Mathf.PI * 2f, r = Mathf.Sqrt(R01()) * CoreR(gen);
                var lp = new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r);
                float h = gen.HeightAt(lp.x, lp.z);
                if (h < gen.beachHeight + 0.2f || Slope(gen, lp) > 0.28f) continue;
                Vector3 p = island.TransformPoint(new Vector3(lp.x, h, lp.z));
                if (IsReserved(p, 0.8f) || gen.PathDistance(new Vector2(lp.x, lp.z)) < 1.6f) continue;
                float s = RRange(0.45f, 0.9f);
                var top = Jitter(new Color(0.40f, 0.68f, 0.24f), 0.3f);
                var bottom = Jitter(new Color(0.08f, 0.28f, 0.20f), 0.25f);
                int lumps = 1 + _rng.Next(3);
                for (int i = 0; i < lumps; i++)
                {
                    var off = new Vector3(RRange(-0.5f, 0.5f), 0f, RRange(-0.5f, 0.5f)) * s;
                    all.Append(PM.Blob(RRange(0f, 80f), top, bottom, 0.25f, 1),
                        Matrix4x4.TRS(p + off + Vector3.up * s * 0.45f, Quaternion.Euler(0f, R01() * 360f, 0f), Vector3.one * s * RRange(0.8f, 1.1f)), Sway(0.35f));
                }
                // Some bushes flower in the Helix colours.
                if (R01() < 0.45f)
                {
                    var col = BaseCol((Base)_rng.Next(3));
                    for (int f = 0; f < 6; f++)
                    {
                        float fa = R01() * Mathf.PI * 2f;
                        var fp = p + new Vector3(Mathf.Cos(fa) * s * 0.75f, s * RRange(0.6f, 1.15f), Mathf.Sin(fa) * s * 0.75f);
                        all.Append(PM.Blob(f, col * 1.15f, col * 0.8f, 0.2f, 0), Matrix4x4.TRS(fp, Quaternion.identity, Vector3.one * 0.1f), Sway(0.35f));
                    }
                }
                count++;
            }
            var mesh = SaveMesh(all.ToMesh("Bushes"), "Bushes");
            MeshObj("Bushes", parent, mesh, m.Foliage, Vector3.zero, Quaternion.identity, Vector3.one);
        }

        /// <summary>Grass tufts and flower patches, merged into a few big meshes (cheap to draw, no shadows).</summary>
        private static void BuildGroundCover(IslandGenerator gen, Transform island, Mats m, Transform parent)
        {
            const float cell = 1.05f;
            float extent = CoreR(gen) * 1.1f; // the old island only: the wilderness has the (thinner) grass field
            var chunks = new Dictionary<Vector2Int, B>();
            Color[] petals = { BaseCol(Base.A), BaseCol(Base.T), BaseCol(Base.C), new Color(0.98f, 0.97f, 0.92f), new Color(0.96f, 0.62f, 0.82f) };
            for (float x = -extent; x < extent; x += cell)
                for (float z = -extent; z < extent; z += cell)
                {
                    float jx = x + RRange(-0.45f, 0.45f) * cell, jz = z + RRange(-0.45f, 0.45f) * cell;
                    float h = gen.HeightAt(jx, jz);
                    if (h < gen.beachHeight + 0.15f) continue;
                    var lp = new Vector3(jx, h, jz);
                    Vector3 n = Normal(gen, lp);
                    if (1f - n.y > 0.22f) continue;
                    float pathD = gen.PathDistance(new Vector2(jx, jz));
                    if (pathD < gen.pathWidth * 0.75f) continue;
                    Vector3 p = island.TransformPoint(lp);
                    if (IsReserved(p, -1.2f)) continue; // keep the very centre of each place tidy
                    // Lush meadows and thinner patches.
                    float lush = Mathf.PerlinNoise(jx * 0.07f + 11f, jz * 0.07f - 4f);
                    if (R01() > Mathf.Lerp(0.15f, 0.95f, lush) * (pathD < gen.pathWidth * 1.5f ? 0.35f : 1f)) continue;

                    var key = new Vector2Int(Mathf.FloorToInt(jx / 24f), Mathf.FloorToInt(jz / 24f));
                    if (!chunks.TryGetValue(key, out var b)) { b = new B(); chunks[key] = b; }
                    Color ground = gen.ColourAt(lp, n);
                    var rot = Quaternion.FromToRotation(Vector3.up, Vector3.Lerp(Vector3.up, n, 0.5f)) * Quaternion.Euler(0f, R01() * 360f, 0f);
                    var mtx = Matrix4x4.TRS(p - Vector3.up * 0.03f, rot, Vector3.one * RRange(0.8f, 1.25f));
                    b.Append(PM.GrassTuft(_rng, ground * 0.92f, Color.Lerp(ground * 1.22f, new Color(0.85f, 0.92f, 0.5f), 0.2f), 5 + _rng.Next(4), RRange(0.28f, 0.48f)), mtx, Color.white);

                    // Flower patches.
                    float bloom = Mathf.PerlinNoise(jx * 0.11f - 7f, jz * 0.11f + 2f);
                    if (bloom > 0.68f && R01() < 0.55f)
                    {
                        var petal = petals[Mathf.Abs(Mathf.FloorToInt(jx * 0.05f + jz * 0.03f + bloom * 9f)) % petals.Length];
                        var fm = Matrix4x4.TRS(p + new Vector3(RRange(-0.3f, 0.3f), 0f, RRange(-0.3f, 0.3f)), Quaternion.Euler(0f, R01() * 360f, 0f), Vector3.one);
                        b.Append(PM.Flower(petal, new Color(1f, 0.86f, 0.35f), ground * 0.8f, RRange(0.07f, 0.11f)), fm, Color.white);
                    }
                }
            int idx = 0;
            foreach (var kv in chunks)
            {
                var mesh = SaveMesh(kv.Value.ToMesh("GroundCover" + idx), "GroundCover" + idx);
                var t = MeshObj("Ground Cover", parent, mesh, m.Grass, Vector3.zero, Quaternion.identity, Vector3.one, outline: false);
                t.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
                t.gameObject.AddComponent<CullOverride>().distance = 120f; // tiny tufts: not worth drawing from afar
                idx++;
            }
        }

        // ---------------------------------------------------------------- life

        private static void BuildWildlife(IslandGenerator gen, Transform island, Mats m)
        {
            var root = new GameObject("Wildlife").transform;

            // Gulls wheeling over the coast.
            var gulls = new GameObject("Gulls").transform;
            gulls.SetParent(root, false);
            var gullFlock = gulls.gameObject.AddComponent<AmbientFlock>();
            gullFlock.kind = AmbientFlock.Kind.Gull;
            gullFlock.center = new Vector3(5f, 0f, -5f);
            gullFlock.radius = 48f; gullFlock.height = 17f; gullFlock.speed = 7.5f;
            gullFlock.flapRate = 2.6f; gullFlock.flapAngle = 32f;
            var body = SaveMesh(PM.Blob(1f, new Color(0.98f, 0.98f, 0.97f), new Color(0.8f, 0.82f, 0.86f), 0.08f, 1).ToMesh("GullBody"), "GullBody");
            var beak = SaveMesh(PM.Spike(0.035f, 0.16f, new Color(0.98f, 0.7f, 0.2f), new Color(0.98f, 0.6f, 0.15f), 4).ToMesh("GullBeak"), "GullBeak");
            var wing = new B();
            wing.Append(PM.Box(new Vector3(0.62f, 0.025f, 0.24f), new Color(0.92f, 0.93f, 0.95f), new Color(0.86f, 0.87f, 0.9f)), Matrix4x4.Translate(new Vector3(0.31f, 0f, 0f)), Color.white);
            wing.Append(PM.Box(new Vector3(0.2f, 0.026f, 0.18f), new Color(0.22f, 0.22f, 0.26f), new Color(0.2f, 0.2f, 0.24f)), Matrix4x4.Translate(new Vector3(0.7f, 0f, -0.02f)), Color.white);
            var wingR = SaveMesh(wing.ToMesh("GullWing"), "GullWing");
            for (int i = 0; i < 7; i++)
            {
                var g = new GameObject("Gull").transform;
                g.SetParent(gulls, false);
                MeshObj("Body", g, body, m.Creature, Vector3.zero, Quaternion.identity, new Vector3(0.13f, 0.11f, 0.34f), isStatic: false);
                MeshObj("Head", g, body, m.Creature, new Vector3(0f, 0.06f, 0.3f), Quaternion.identity, Vector3.one * 0.09f, isStatic: false);
                MeshObj("Beak", g, beak, m.Creature, new Vector3(0f, 0.05f, 0.38f), Quaternion.Euler(90f, 0f, 0f), Vector3.one, isStatic: false);
                foreach (float sx in new[] { -1f, 1f })
                {
                    var pivot = new GameObject(sx < 0 ? "WingL" : "WingR").transform;
                    pivot.SetParent(g, false);
                    pivot.localPosition = new Vector3(sx * 0.08f, 0.03f, 0.02f);
                    MeshObj("Wing", pivot, wingR, m.Creature, Vector3.zero, Quaternion.identity, new Vector3(sx, 1f, 1f), isStatic: false);
                }
            }

            // Butterflies in the Helix colours over two flowery meadows.
            var wingMesh = SaveMesh(PM.Blob(2f, Color.white, Color.white * 0.85f, 0.05f, 1).ToMesh("ButterflyWing"), "ButterflyWing");
            Vector2[] meadows = { new Vector2(-22f, -4f), new Vector2(16f, 12f), new Vector2(-4f, -36f) };
            for (int f = 0; f < meadows.Length; f++)
            {
                var ground = Ground(gen, island, new Vector3(meadows[f].x, 0f, meadows[f].y));
                var flock = new GameObject("Butterflies").transform;
                flock.SetParent(root, false);
                var bf = flock.gameObject.AddComponent<AmbientFlock>();
                bf.kind = AmbientFlock.Kind.Butterfly;
                bf.center = ground; bf.radius = 3.5f; bf.height = 0.9f; bf.speed = 1.3f;
                bf.flapRate = 7f; bf.flapAngle = 65f;
                for (int i = 0; i < 4; i++)
                {
                    var b = new GameObject("Butterfly").transform;
                    b.SetParent(flock, false);
                    b.position = ground + Vector3.up;
                    var mat = m.Butterfly[(f + i) % m.Butterfly.Length];
                    MeshObj("Body", b, wingMesh, m.Creature, Vector3.zero, Quaternion.identity, new Vector3(0.015f, 0.015f, 0.06f), isStatic: false);
                    foreach (float sx in new[] { -1f, 1f })
                    {
                        var pivot = new GameObject(sx < 0 ? "WingL" : "WingR").transform;
                        pivot.SetParent(b, false);
                        MeshObj("Wing", pivot, wingMesh, mat, new Vector3(sx * 0.055f, 0f, 0f), Quaternion.identity, new Vector3(0.055f, 0.006f, 0.05f), isStatic: false);
                    }
                }
            }
        }

        private static void BoatFoam(Transform boat, string name, Vector3 localPos, Quaternion localRot, Mesh mesh, Material mat,
            float rate, Vector2 speed, Vector2 life, Vector2 size, float gravity, float angle, bool flat = false)
        {
            var ps = new GameObject(name).AddComponent<ParticleSystem>();
            ps.transform.SetParent(boat, false);
            ps.transform.localPosition = localPos;
            ps.transform.localRotation = localRot;
            var main = ps.main;
            main.loop = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(life.x, life.y);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speed.x, speed.y);
            main.startSize = new ParticleSystem.MinMaxCurve(size.x, size.y);
            main.gravityModifier = gravity;
            main.maxParticles = 300;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            if (flat)
            {
                main.startSize3D = true;
                main.startSizeX = new ParticleSystem.MinMaxCurve(size.x, size.y);
                main.startSizeY = new ParticleSystem.MinMaxCurve(size.x * 0.15f, size.y * 0.15f);
                main.startSizeZ = new ParticleSystem.MinMaxCurve(size.x, size.y);
            }
            var em = ps.emission; em.rateOverTime = 0f; em.rateOverDistance = rate;
            var shape = ps.shape; shape.shapeType = ParticleSystemShapeType.Cone; shape.angle = angle; shape.radius = 0.25f;
            var sol = ps.sizeOverLifetime; sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.6f), new Keyframe(0.2f, 1f), new Keyframe(1f, 0f)));
            var r = ps.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Mesh;
            r.mesh = mesh;
            r.sharedMaterial = mat;
            r.alignment = ParticleSystemRenderSpace.World;
        }

        private static void BuildAtmosphereParticles(IslandGenerator gen, Transform island, Mats m)
        {
            var root = new GameObject("Atmosphere").transform;

            // Pollen and seeds drifting in the sunlight over the island.
            var pollen = new GameObject("Pollen").AddComponent<ParticleSystem>();
            pollen.transform.SetParent(root, false);
            pollen.transform.position = new Vector3(0f, 9f, -5f);
            var main = pollen.main;
            main.loop = true; main.prewarm = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(9f, 14f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.05f, 0.2f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.03f, 0.07f);
            main.startColor = new Color(1f, 0.94f, 0.72f, 0.55f);
            main.maxParticles = 800;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var em = pollen.emission; em.rateOverTime = 55f;
            var shape = pollen.shape; shape.shapeType = ParticleSystemShapeType.Box; shape.scale = new Vector3(110f, 9f, 110f);
            var noise = pollen.noise; noise.enabled = true; noise.strength = 0.35f; noise.frequency = 0.15f; noise.scrollSpeed = 0.1f;
            var vel = pollen.velocityOverLifetime; vel.enabled = true; vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(0.25f); vel.y = new ParticleSystem.MinMaxCurve(0.02f); vel.z = new ParticleSystem.MinMaxCurve(0.05f);
            var col = pollen.colorOverLifetime; col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                         new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.2f), new GradientAlphaKey(1f, 0.8f), new GradientAlphaKey(0f, 1f) });
            col.color = grad;
            var pr = pollen.GetComponent<ParticleSystemRenderer>();
            pr.sharedMaterial = m.Glow;
            pr.renderMode = ParticleSystemRenderMode.Billboard;

            // Blossom petals drifting down from the song tree's crown.
            var treeBase = Ground(gen, island, new Vector3(2f, 0f, -6f));
            var petals = new GameObject("Blossom Petals").AddComponent<ParticleSystem>();
            petals.transform.SetParent(root, false);
            petals.transform.position = treeBase + Vector3.up * 8.2f;
            var pm = petals.main;
            pm.loop = true; pm.prewarm = true;
            pm.startLifetime = new ParticleSystem.MinMaxCurve(8f, 12f);
            pm.startSpeed = new ParticleSystem.MinMaxCurve(0.05f, 0.25f);
            pm.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.13f);
            pm.startRotation3D = true;
            pm.startRotationX = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            pm.startRotationY = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            pm.startRotationZ = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            pm.gravityModifier = 0.025f;
            pm.maxParticles = 120;
            pm.simulationSpace = ParticleSystemSimulationSpace.World;
            var pe = petals.emission; pe.rateOverTime = 4f;
            var ps = petals.shape; ps.shapeType = ParticleSystemShapeType.Sphere; ps.radius = 3.6f;
            var pv = petals.velocityOverLifetime; pv.enabled = true; pv.space = ParticleSystemSimulationSpace.World;
            pv.x = new ParticleSystem.MinMaxCurve(0.45f, 0.8f); pv.y = new ParticleSystem.MinMaxCurve(0f); pv.z = new ParticleSystem.MinMaxCurve(-0.1f, 0.25f);
            var prot = petals.rotationOverLifetime; prot.enabled = true; prot.separateAxes = true;
            prot.x = new ParticleSystem.MinMaxCurve(-2f, 2f); prot.y = new ParticleSystem.MinMaxCurve(-1.5f, 1.5f); prot.z = new ParticleSystem.MinMaxCurve(-2f, 2f);
            var pn = petals.noise; pn.enabled = true; pn.strength = 0.4f; pn.frequency = 0.4f;
            var petalMesh = SaveMesh(PM.Blob(4f, Color.white, Color.white, 0.1f, 1).ToMesh("Petal"), "Petal");
            var ppr = petals.GetComponent<ParticleSystemRenderer>();
            ppr.renderMode = ParticleSystemRenderMode.Mesh;
            ppr.mesh = petalMesh;
            ppr.sharedMaterial = m.Petal;
            petals.transform.localScale = Vector3.one;
            // Flatten each petal mesh particle: a petal, not a pink pebble.
            ppr.alignment = ParticleSystemRenderSpace.Local;
            pm.startSize3D = true;
            pm.startSizeX = new ParticleSystem.MinMaxCurve(0.09f, 0.13f);
            pm.startSizeY = new ParticleSystem.MinMaxCurve(0.012f, 0.018f);
            pm.startSizeZ = new ParticleSystem.MinMaxCurve(0.06f, 0.09f);
        }

        private static void BuildSongTree(IslandGenerator gen, Transform island, Mats m)
        {
            // The island's song-tree, silenced at the start of the story.
            var p = Ground(gen, island, new Vector3(2f, 0f, -6f));
            Reserve(p, 6f);
            var t = new GameObject("Song Tree (silenced)").transform;
            t.position = p;
            var tree = new B();
            var barkLo = new Color(0.32f, 0.22f, 0.18f); var barkHi = new Color(0.50f, 0.36f, 0.28f);
            tree.Append(PM.Trunk(6.2f, 1.05f, 0.5f, 0.5f, 3f, barkLo, barkHi, 10, 7), Matrix4x4.identity, Color.white);
            // Boughs reaching out from the upper trunk.
            for (int i = 0; i < 5; i++)
            {
                float yaw = i * 72f + 15f;
                tree.Append(PM.Trunk(3.2f, 0.34f, 0.12f, 0.6f, i * 2.3f, barkLo * 1.1f, barkHi, 7, 4),
                    Matrix4x4.TRS(new Vector3(0f, 4.6f + (i % 2) * 0.6f, 0f), Quaternion.Euler(0f, yaw, 52f), Vector3.one), Color.white);
            }
            // Blossom crown: big soft clumps in pinks, the brightest on top.
            var pinkTop = new Color(0.99f, 0.74f, 0.86f); var pinkBottom = new Color(0.72f, 0.36f, 0.58f);
            for (int i = 0; i < 11; i++)
            {
                float a = i * 2.39996f;
                float rr = i == 0 ? 0f : Mathf.Lerp(1.6f, 3.6f, (i % 4) / 3f);
                Vector3 c = new Vector3(Mathf.Cos(a) * rr, 7.4f + (i == 0 ? 1.6f : (i % 3) * 0.55f) - rr * 0.18f, Mathf.Sin(a) * rr);
                float s = i == 0 ? 2.6f : RRange(1.5f, 2.1f);
                tree.Append(PM.Blob(i * 4.4f, Jitter(pinkTop, 0.12f), pinkBottom), Matrix4x4.TRS(c, Quaternion.Euler(0f, a * 57f, 0f), Vector3.one * s), Sway(0.35f));
            }
            var mesh = SaveMesh(tree.ToMesh("SongTree"), "SongTree");
            var go = MeshObj("Tree", t, mesh, m.Foliage, Vector3.zero, Quaternion.identity, Vector3.one);
            var col = go.gameObject.AddComponent<CapsuleCollider>();
            col.radius = 1.0f; col.height = 6f; col.center = new Vector3(0f, 3f, 0f);
            // A ring of stones around its roots.
            var ring = new B();
            for (int i = 0; i < 10; i++)
            {
                float a = i / 10f * Mathf.PI * 2f;
                var rp = Ground(gen, island, new Vector3(p.x + Mathf.Cos(a) * 2.6f, 0f, p.z + Mathf.Sin(a) * 2.6f)) - p;
                ring.Append(PM.Rock(i * 3.1f, new Color(0.8f, 0.76f, 0.72f), new Color(0.5f, 0.47f, 0.5f)),
                    Matrix4x4.TRS(rp, Quaternion.Euler(0f, a * Mathf.Rad2Deg, 0f), new Vector3(0.45f, 0.35f, 0.4f)), Color.white);
            }
            MeshObj("Root Stones", t, SaveMesh(ring.ToMesh("RootStones"), "RootStones"), m.RockMat, Vector3.zero, Quaternion.identity, Vector3.one);
        }

        private static void BuildLedgeCourse(IslandGenerator gen, Transform island, Mats m, Vector3 start)
        {
            // Blocks of each climb class, labelled, so the feel can be tested quickly.
            var parent = new GameObject("Ledge Course").transform;
            (float h, string label)[] blocks =
            {
                (0.25f, "step 0.25 m"), (0.5f, "hop up 0.5 m"), (0.95f, "pull up 0.95 m"),
                (1.5f, "jump + grab 1.5 m"), (2.6f, "too high 2.6 m"),
            };
            for (int i = 0; i < blocks.Length; i++)
            {
                var local = island.InverseTransformPoint(start) + new Vector3(i * 3.2f, 0f, 0f);
                // Measure the ground under the block's footprint: top height is set from the highest
                // corner (so the labelled height is true there) and the block reaches down to the lowest.
                float hi = float.MinValue, lo = float.MaxValue;
                for (int cx = -1; cx <= 1; cx++)
                    for (int cz = -1; cz <= 1; cz++)
                    {
                        float g = gen.HeightAt(local.x + cx * 1.2f, local.z + cz * 1.2f);
                        hi = Mathf.Max(hi, g); lo = Mathf.Min(lo, g);
                    }
                var p = island.TransformPoint(new Vector3(local.x, hi, local.z));
                float bottom = lo - hi - 0.3f; // relative to p
                float height = blocks[i].h - bottom;
                Prim(PrimitiveType.Cube, "Ledge " + blocks[i].label, parent, p + Vector3.up * (bottom + height * 0.5f),
                    new Vector3(2.4f, height, 2.4f), m.Stone, collider: true);
                // Weathering: moss creeping over the top edges and a few stones at the foot (no colliders,
                // kept off the top face so the labelled climb heights stay exact).
                var dress = new B();
                for (int e = 0; e < 8; e++)
                {
                    float a = e / 8f * Mathf.PI * 2f + i;
                    var edge = new Vector3(Mathf.Clamp(Mathf.Cos(a) * 1.6f, -1.2f, 1.2f), blocks[i].h - 0.06f, Mathf.Clamp(Mathf.Sin(a) * 1.6f, -1.2f, 1.2f));
                    dress.Append(PM.Blob(e + i * 9f, new Color(0.44f, 0.7f, 0.28f), new Color(0.18f, 0.4f, 0.24f), 0.3f, 1),
                        Matrix4x4.TRS(edge, Quaternion.Euler(0f, a * 40f, 0f), new Vector3(0.32f, 0.12f, 0.32f)), Sway(0.05f));
                }
                for (int r = 0; r < 3; r++)
                {
                    float a = r * 2.3f + i;
                    dress.Append(PM.Rock(r + i * 4f, new Color(0.8f, 0.77f, 0.74f), new Color(0.5f, 0.47f, 0.5f)),
                        Matrix4x4.TRS(new Vector3(Mathf.Cos(a) * 1.55f, bottom + 0.35f, Mathf.Sin(a) * 1.55f), Quaternion.Euler(0f, a * 50f, 0f), Vector3.one * 0.25f), Color.white);
                }
                MeshObj("Weathering", parent, SaveMesh(dress.ToMesh("LedgeDress"), "LedgeDress"), m.Foliage, p, Quaternion.identity, Vector3.one);
                Label(parent, blocks[i].label, p + new Vector3(0f, blocks[i].h + 0.9f, -1.3f), m);
            }
        }

        private static GameObject BuildSongStone(Mats m, Vector3 p)
        {
            var go = new GameObject("Singing Stone");
            go.transform.position = p;
            // A weathered standing stone (faceted), leaning slightly.
            var stoneMesh = SaveMesh(PM.Rock(17f, new Color(0.86f, 0.84f, 0.86f), new Color(0.56f, 0.54f, 0.62f), 0.18f).ToMesh("SingingStone"), "SingingStone");
            // The rock mesh's base sits ~0.45 below its centre, so a 2x height scale puts the centre at 0.85.
            var body = MeshObj("Stone", go.transform, stoneMesh, m.RockMat, new Vector3(0f, 0.85f, 0f), Quaternion.Euler(0f, 0f, 4f), new Vector3(0.75f, 2.0f, 0.42f), isStatic: false);
            var mc = body.gameObject.AddComponent<MeshCollider>(); mc.sharedMesh = stoneMesh; mc.convex = true;
            var rune = Prim(PrimitiveType.Sphere, "Rune", go.transform, new Vector3(0f, 1.6f, -0.44f), new Vector3(0.4f, 0.4f, 0.1f), m.Husk);
            // Small stones at its foot.
            var foot = new B();
            for (int i = 0; i < 5; i++)
            {
                float a = i * 1.3f + 0.4f;
                foot.Append(PM.Rock(i + 40f, new Color(0.8f, 0.77f, 0.74f), new Color(0.5f, 0.47f, 0.5f)),
                    Matrix4x4.TRS(new Vector3(Mathf.Cos(a) * 1.05f, 0.05f, Mathf.Sin(a) * 0.9f), Quaternion.Euler(0f, a * 60f, 0f), Vector3.one * RRange(0.22f, 0.4f)), Color.white);
            }
            MeshObj("Foot Stones", go.transform, SaveMesh(foot.ToMesh("FootStones"), "FootStones"), m.RockMat, Vector3.zero, Quaternion.identity, Vector3.one);
            var s = go.AddComponent<SongStone>();
            s.phrase = "GAC";
            s.teachesSongId = "roots";
            s.glowRenderers = new[] { body.GetComponent<Renderer>(), rune.GetComponent<Renderer>() };
            go.AddComponent<LockOnTarget>().markerHeight = 3f;
            Label(go.transform, "Singing Stone\nanswer: C T G", p + new Vector3(0f, 3.3f, 0f), m);
            return go;
        }

        private static void BuildSongPlant(IslandGenerator gen, Transform island, Mats m)
        {
            // A lookout pillar only reachable once the Song of Roots grows a ramp of leaves.
            var basePos = Ground(gen, island, new Vector3(-16f, 0f, -12f));
            Reserve(basePos, 3.5f);
            Reserve(Ground(gen, island, new Vector3(-12f, 0f, -12f)), 3f);
            var pillar = Prim(PrimitiveType.Cylinder, "Lookout Pillar", null, basePos + Vector3.up * 2f, new Vector3(3f, 2.4f, 3f), m.Stone, collider: false);
            // Flat-topped collider (a primitive cylinder gets a domed capsule collider).
            pillar.gameObject.AddComponent<MeshCollider>().convex = true;
            pillar.gameObject.isStatic = true;
            // Dress the pillar: a mossy crown on top and tumbled stones around its foot.
            var dress = new B();
            for (int i = 0; i < 9; i++)
            {
                float a = i / 9f * Mathf.PI * 2f;
                dress.Append(PM.Blob(i * 1.7f, new Color(0.46f, 0.72f, 0.28f), new Color(0.16f, 0.4f, 0.24f), 0.3f, 1),
                    Matrix4x4.TRS(new Vector3(Mathf.Cos(a) * 1.35f, 4.4f, Mathf.Sin(a) * 1.35f), Quaternion.Euler(0f, a * 50f, 0f), new Vector3(0.55f, 0.28f, 0.55f)), Sway(0.08f));
            }
            MeshObj("Moss", null, SaveMesh(dress.ToMesh("PillarMoss"), "PillarMoss"), m.Foliage, basePos, Quaternion.identity, Vector3.one);
            var rubble = new B();
            for (int i = 0; i < 8; i++)
            {
                float a = i / 8f * Mathf.PI * 2f + 0.3f;
                rubble.Append(PM.Rock(i * 5.3f, new Color(0.8f, 0.77f, 0.74f), new Color(0.48f, 0.45f, 0.5f)),
                    Matrix4x4.TRS(new Vector3(Mathf.Cos(a) * 1.75f, 0.1f, Mathf.Sin(a) * 1.75f), Quaternion.Euler(0f, a * 60f, 0f), Vector3.one * RRange(0.3f, 0.55f)), Color.white);
            }
            MeshObj("Rubble", null, SaveMesh(rubble.ToMesh("PillarRubble"), "PillarRubble"), m.RockMat, basePos, Quaternion.identity, Vector3.one);
            Label(null, "Play the Song of Roots here\n(learn it from the stone)", basePos + new Vector3(0f, 5.4f, 0f), m);

            var plantGo = new GameObject("Song Plant");
            plantGo.transform.position = Ground(gen, island, new Vector3(-8f, 0f, -12f));
            Reserve(plantGo.transform.position, 2.5f);
            var seed = PM.Blob(5f, new Color(0.62f, 0.86f, 0.42f, 0.15f), new Color(0.22f, 0.5f, 0.3f, 0.15f), 0.15f, 2); // alpha: barely sways
            MeshObj("Seed", plantGo.transform, SaveMesh(seed.ToMesh("Seed"), "Seed"), m.Foliage, new Vector3(0f, 0.3f, 0f), Quaternion.identity, Vector3.one * 0.32f, isStatic: false);
            var grown = new GameObject("Leaf Ramp").transform;
            grown.SetParent(plantGo.transform, false);
            // Ramp rises from the seed toward the top of the pillar.
            Vector3 top = basePos + Vector3.up * 4.4f + new Vector3(1.2f, 0f, 0f);
            Vector3 from = plantGo.transform.position + Vector3.up * 0.2f;
            grown.position = from;
            grown.rotation = Quaternion.LookRotation(top - from);
            float len = Vector3.Distance(from, top);
            Prim(PrimitiveType.Cube, "Leaves", grown, new Vector3(0f, 0f, len * 0.5f), new Vector3(1.6f, 0.25f, len + 0.4f), m.Leaf, collider: true, local: true);
            // Leafy edges along the ramp so it reads as a vine, not a plank.
            var vine = new B();
            int n = Mathf.CeilToInt(len / 0.7f);
            for (int i = 0; i <= n; i++)
                foreach (float sx in new[] { -0.85f, 0.85f })
                    vine.Append(PM.Blob(i * 2f + sx, new Color(0.58f, 0.85f, 0.38f), new Color(0.2f, 0.48f, 0.28f), 0.3f, 1),
                        Matrix4x4.TRS(new Vector3(sx, 0.05f, i * len / n), Quaternion.Euler(0f, i * 40f, 0f), new Vector3(0.38f, 0.22f, 0.38f)), Sway(0.2f));
            MeshObj("Vine Leaves", grown, SaveMesh(vine.ToMesh("Vine"), "Vine"), m.Foliage, Vector3.zero, Quaternion.identity, Vector3.one, local: true, isStatic: false);
            var plant = plantGo.AddComponent<SongPlant>();
            plant.grownShape = grown;
            // A reward on top.
            Label(null, "Lookout", basePos + new Vector3(0f, 4.9f, 0f), m);
        }

        private static void BuildHusk(Mats m, Vector3 p, string name)
        {
            var go = new GameObject(name);
            go.transform.position = p;
            var col = go.AddComponent<CapsuleCollider>();
            col.height = 1.7f;
            col.radius = 0.45f;
            col.center = new Vector3(0f, 0.85f, 0f);
            var body = new GameObject("Body").transform;
            body.SetParent(go.transform, false);
            float seed = name.GetHashCode() % 97;

            // Colours are vivid on purpose: the husk is drawn grey (silenced) until it is freed,
            // then its song (and this colour) floods back.
            var hide = new Color(0.66f, 0.50f, 0.90f); var hideDark = new Color(0.30f, 0.19f, 0.50f);
            var belly = new Color(0.93f, 0.84f, 0.97f); var coral = new Color(0.98f, 0.52f, 0.42f);
            var flesh = new B();
            // Hunched body and head as two overlapping lumpy masses, with a paler belly.
            flesh.Append(PM.Blob(seed, hide, hideDark, 0.16f), Matrix4x4.TRS(new Vector3(0f, 0.78f, -0.02f), Quaternion.Euler(12f, 0f, 0f), new Vector3(0.56f, 0.74f, 0.5f)), Color.white);
            flesh.Append(PM.Blob(seed + 3f, hide, hide * 0.75f, 0.12f), Matrix4x4.TRS(new Vector3(0f, 1.36f, 0.1f), Quaternion.identity, new Vector3(0.42f, 0.4f, 0.4f)), Color.white);
            flesh.Append(PM.Blob(seed + 5f, belly, belly * 0.82f, 0.1f), Matrix4x4.TRS(new Vector3(0f, 0.72f, 0.24f), Quaternion.Euler(12f, 0f, 0f), new Vector3(0.38f, 0.46f, 0.3f)), Color.white);
            // Long arms hanging from the shoulders, with knobbly hands.
            foreach (float sx in new[] { -1f, 1f })
            {
                // Shoulder, elbow and a big knobbly hand: overlapping soft lumps read better in toon than a tube.
                flesh.Append(PM.Blob(seed + sx, hide, hideDark, 0.12f), Matrix4x4.TRS(new Vector3(sx * 0.5f, 1.02f, 0.04f), Quaternion.identity, new Vector3(0.17f, 0.2f, 0.17f)), Color.white);
                flesh.Append(PM.Blob(seed + sx * 1.5f, hide * 0.92f, hideDark, 0.12f), Matrix4x4.TRS(new Vector3(sx * 0.6f, 0.72f, 0.08f), Quaternion.Euler(0f, 0f, sx * 10f), new Vector3(0.13f, 0.2f, 0.13f)), Color.white);
                flesh.Append(PM.Blob(seed + sx * 2f, hide, hideDark, 0.28f, 1), Matrix4x4.TRS(new Vector3(sx * 0.66f, 0.42f, 0.12f), Quaternion.identity, Vector3.one * 0.17f), Color.white);
                // Stubby feet.
                flesh.Append(PM.Blob(seed + sx * 4f, hide * 0.8f, hideDark, 0.15f, 1), Matrix4x4.TRS(new Vector3(sx * 0.22f, 0.1f, 0.08f), Quaternion.identity, new Vector3(0.2f, 0.14f, 0.26f)), Color.white);
            }
            // Coral spikes down the back: the creature's lost song, still glowing faintly under the grey.
            for (int i = 0; i < 5; i++)
            {
                float t = i / 4f;
                var at = new Vector3(0f, Mathf.Lerp(1.5f, 0.55f, t), Mathf.Lerp(-0.12f, -0.38f, Mathf.Sin(t * Mathf.PI) * 0.6f + t * 0.4f));
                flesh.Append(PM.Spike(0.08f, Mathf.Lerp(0.3f, 0.18f, t), coral * 0.8f, Color.Lerp(coral, Color.white, 0.4f)),
                    Matrix4x4.TRS(at, Quaternion.Euler(-70f + t * 30f, 0f, 0f), Vector3.one), Color.white);
            }
            // A heavy brow ridge, so the hollow eyes glower.
            flesh.Append(PM.Blob(seed + 8f, hide * 0.85f, hideDark, 0.1f), Matrix4x4.TRS(new Vector3(0f, 1.5f, 0.42f), Quaternion.Euler(-12f, 0f, 0f), new Vector3(0.34f, 0.07f, 0.12f)), Color.white);
            var fleshMesh = SaveMesh(flesh.ToMesh("Husk"), "Husk");
            MeshObj("Torso", body, fleshMesh, m.Creature, Vector3.zero, Quaternion.identity, Vector3.one, isStatic: false);
            // Hollow eye sockets with a faint glow deep inside, and a grim little mouth.
            foreach (float sx in new[] { -1f, 1f })
            {
                // Set on the head's front surface (it bulges to z ~0.5 here).
                Prim(PrimitiveType.Sphere, sx < 0 ? "EyeL" : "EyeR", body, new Vector3(sx * 0.15f, 1.41f, 0.48f), new Vector3(0.2f, 0.13f, 0.08f), m.Eye)
                    .localRotation = Quaternion.Euler(0f, 0f, sx * 22f); // inner ends lower (towards the nose): a glower
                Prim(PrimitiveType.Sphere, "Glint", body, new Vector3(sx * 0.14f, 1.405f, 0.52f), Vector3.one * 0.05f, m.Glow);
            }
            Prim(PrimitiveType.Sphere, "Mouth", body, new Vector3(0f, 1.24f, 0.47f), new Vector3(0.24f, 0.05f, 0.06f), m.Eye);
            // Driftwood club in the right hand.
            var club = new B();
            club.Append(PM.Trunk(0.95f, 0.06f, 0.13f, 0.08f, seed + 9f, new Color(0.42f, 0.3f, 0.22f), new Color(0.58f, 0.45f, 0.33f), 7, 4), Matrix4x4.identity, Color.white);
            for (int i = 0; i < 3; i++)
                club.Append(PM.Blob(seed + i, new Color(0.55f, 0.42f, 0.3f), new Color(0.38f, 0.27f, 0.2f), 0.3f, 1),
                    Matrix4x4.TRS(new Vector3(Mathf.Cos(i * 2.1f) * 0.1f, 0.8f + i * 0.06f, Mathf.Sin(i * 2.1f) * 0.1f), Quaternion.identity, Vector3.one * 0.08f), Color.white);
            MeshObj("Club", body, SaveMesh(club.ToMesh("Club"), "Club"), m.Creature, new Vector3(0.66f, 0.38f, 0.14f), Quaternion.Euler(70f, 0f, 0f), Vector3.one, isStatic: false);
            var husk = go.AddComponent<SilentHusk>();
            husk.bodyRenderers = body.GetComponentsInChildren<Renderer>();
            husk.body = body;
            go.AddComponent<LockOnTarget>().markerHeight = 2.1f;
        }

        /// <summary>
        /// A Mute Wisp: a small floating spirit with a tattered tail and a round, soundless mouth,
        /// drawn grey until freed. The root floats at hover height.
        /// </summary>
        private static void BuildWisp(Mats m, Vector3 ground, string name)
        {
            var go = new GameObject(name);
            go.transform.position = ground + Vector3.up * 3.1f;
            var col = go.AddComponent<SphereCollider>();
            col.radius = 0.6f;
            col.isTrigger = true; // the staff still finds it; it never blocks or lifts the player
            var body = new GameObject("Body").transform;
            body.SetParent(go.transform, false);
            float seed = (name.GetHashCode() & 0xff) * 0.37f;

            var pale = new Color(0.62f, 0.86f, 0.98f); var deep = new Color(0.26f, 0.44f, 0.86f);
            var gold = new Color(1f, 0.82f, 0.38f);
            var head = new B();
            head.Append(PM.Blob(seed, pale, deep, 0.1f), Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(0.48f, 0.44f, 0.46f)), Color.white);
            // Three swept-back crest feathers and two little fins at the sides.
            for (int i = 0; i < 3; i++)
                head.Append(PM.Spike(0.07f, 0.42f - i * 0.08f, deep, gold),
                    Matrix4x4.TRS(new Vector3((i - 1) * 0.12f, 0.36f, -0.08f), Quaternion.Euler(-55f, 0f, (i - 1) * -18f), Vector3.one), Color.white);
            foreach (float sx in new[] { -1f, 1f })
                head.Append(PM.Spike(0.06f, 0.3f, pale, gold), Matrix4x4.TRS(new Vector3(sx * 0.42f, 0.04f, -0.05f), Quaternion.Euler(-20f, 0f, sx * 80f), Vector3.one), Color.white);
            MeshObj("Head", body, SaveMesh(head.ToMesh("WispHead"), "WispHead"), m.Creature, Vector3.zero, Quaternion.identity, Vector3.one, isStatic: false);

            // A tattered, streaming tail: a downward cone with ragged points around its hem.
            var tailT = new GameObject("Tail").transform;
            tailT.SetParent(body, false);
            tailT.localPosition = new Vector3(0f, -0.1f, -0.05f);
            var tail = new B();
            tail.Append(PM.ConeTier(0.4f, 1.05f, seed + 2f, pale, deep), Matrix4x4.TRS(Vector3.zero, Quaternion.Euler(180f + 14f, 0f, 0f), Vector3.one), Color.white);
            for (int i = 0; i < 6; i++)
            {
                float a = i / 6f * Mathf.PI * 2f;
                tail.Append(PM.Spike(0.08f, 0.45f + (i % 2) * 0.2f, deep, pale),
                    Matrix4x4.TRS(new Vector3(Mathf.Cos(a) * 0.12f, -0.9f, Mathf.Sin(a) * 0.12f - 0.22f), Quaternion.Euler(180f + 25f * Mathf.Sin(a), 0f, 25f * Mathf.Cos(a)), Vector3.one), Color.white);
            }
            MeshObj("TailMesh", tailT, SaveMesh(tail.ToMesh("WispTail"), "WispTail"), m.Creature, Vector3.zero, Quaternion.identity, Vector3.one, isStatic: false);

            // Big sad eyes and a little round "O" of a mouth that makes no sound.
            foreach (float sx in new[] { -1f, 1f })
            {
                Prim(PrimitiveType.Sphere, sx < 0 ? "EyeL" : "EyeR", body, new Vector3(sx * 0.17f, 0.06f, 0.4f), new Vector3(0.15f, 0.19f, 0.08f), m.Eye);
                Prim(PrimitiveType.Sphere, "Glint", body, new Vector3(sx * 0.16f, 0.1f, 0.44f), Vector3.one * 0.045f, m.Glow);
            }
            Prim(PrimitiveType.Sphere, "Mouth", body, new Vector3(0f, -0.14f, 0.42f), new Vector3(0.1f, 0.1f, 0.05f), m.Eye);

            var wisp = go.AddComponent<MuteWisp>();
            wisp.body = body;
            wisp.bodyRenderers = body.GetComponentsInChildren<Renderer>();
            wisp.orbMaterial = m.OrbCore;
            wisp.orbHaloMaterial = m.OrbHalo;
            go.AddComponent<LockOnTarget>().markerHeight = 0.85f;
        }

        /// <summary>
        /// The Grey Warden: a husk twice Asa's height in plates of weathered stone, kneeling over a huge
        /// stone maul. The armour plates are separate objects so they can be knocked loose in phase 2.
        /// </summary>
        private static void BuildWarden(Mats m, Vector3 p, string name)
        {
            var go = new GameObject(name);
            go.transform.position = p;
            go.transform.rotation = Quaternion.Euler(0f, 200f, 0f); // faces the way Asa arrives (from the south)
            var col = go.AddComponent<CapsuleCollider>();
            col.height = 4.2f;
            col.radius = 1.1f;
            col.center = new Vector3(0f, 2.1f, 0f);
            var body = new GameObject("Body").transform;
            body.SetParent(go.transform, false);
            var model = new GameObject("Model").transform;
            model.SetParent(body, false);
            model.localScale = Vector3.one * 2.4f;
            const float seed = 41f;

            var hide = new Color(0.52f, 0.58f, 0.86f); var hideDark = new Color(0.22f, 0.24f, 0.46f);
            var belly = new Color(0.86f, 0.88f, 0.98f); var ember = new Color(1f, 0.62f, 0.3f);
            var flesh = new B();
            flesh.Append(PM.Blob(seed, hide, hideDark, 0.14f), Matrix4x4.TRS(new Vector3(0f, 0.8f, -0.04f), Quaternion.Euler(14f, 0f, 0f), new Vector3(0.62f, 0.72f, 0.52f)), Color.white);
            flesh.Append(PM.Blob(seed + 3f, hide, hideDark, 0.1f), Matrix4x4.TRS(new Vector3(0f, 1.38f, 0.16f), Quaternion.identity, new Vector3(0.34f, 0.32f, 0.34f)), Color.white);
            flesh.Append(PM.Blob(seed + 5f, belly, belly * 0.8f, 0.08f), Matrix4x4.TRS(new Vector3(0f, 0.7f, 0.26f), Quaternion.Euler(14f, 0f, 0f), new Vector3(0.42f, 0.44f, 0.3f)), Color.white);
            foreach (float sx in new[] { -1f, 1f })
            {
                flesh.Append(PM.Blob(seed + sx, hide, hideDark, 0.12f), Matrix4x4.TRS(new Vector3(sx * 0.6f, 1.04f, 0.02f), Quaternion.identity, new Vector3(0.24f, 0.26f, 0.24f)), Color.white);
                flesh.Append(PM.Blob(seed + sx * 1.5f, hide * 0.92f, hideDark, 0.12f), Matrix4x4.TRS(new Vector3(sx * 0.72f, 0.66f, 0.1f), Quaternion.Euler(0f, 0f, sx * 8f), new Vector3(0.17f, 0.26f, 0.17f)), Color.white);
                flesh.Append(PM.Blob(seed + sx * 2f, hide, hideDark, 0.25f, 1), Matrix4x4.TRS(new Vector3(sx * 0.76f, 0.34f, 0.16f), Quaternion.identity, Vector3.one * 0.21f), Color.white);
                flesh.Append(PM.Blob(seed + sx * 4f, hide * 0.8f, hideDark, 0.15f, 1), Matrix4x4.TRS(new Vector3(sx * 0.26f, 0.1f, 0.08f), Quaternion.identity, new Vector3(0.24f, 0.15f, 0.3f)), Color.white);
            }
            // Ember-coloured spines: its song, smouldering under the grey.
            for (int i = 0; i < 6; i++)
            {
                float t = i / 5f;
                var at = new Vector3(0f, Mathf.Lerp(1.45f, 0.5f, t), Mathf.Lerp(-0.18f, -0.42f, Mathf.Sin(t * Mathf.PI) * 0.6f + t * 0.4f));
                flesh.Append(PM.Spike(0.09f, Mathf.Lerp(0.34f, 0.2f, t), ember * 0.75f, Color.Lerp(ember, Color.white, 0.4f)),
                    Matrix4x4.TRS(at, Quaternion.Euler(-70f + t * 30f, 0f, 0f), Vector3.one), Color.white);
            }
            MeshObj("Torso", model, SaveMesh(flesh.ToMesh("Warden"), "Warden"), m.Creature, Vector3.zero, Quaternion.identity, Vector3.one, isStatic: false);

            // Eyes deep under the helmet.
            foreach (float sx in new[] { -1f, 1f })
            {
                Prim(PrimitiveType.Sphere, sx < 0 ? "EyeL" : "EyeR", model, new Vector3(sx * 0.12f, 1.4f, 0.47f), new Vector3(0.15f, 0.08f, 0.06f), m.Eye)
                    .localRotation = Quaternion.Euler(0f, 0f, sx * 18f);
                Prim(PrimitiveType.Sphere, "Glint", model, new Vector3(sx * 0.115f, 1.4f, 0.5f), Vector3.one * 0.045f, m.Glow);
            }

            // Stone armour plates (separate, so they can fly off). Weathered stone colours, slightly mossy.
            var plates = new System.Collections.Generic.List<Transform>();
            var stoneL = new Color(0.74f, 0.73f, 0.7f); var stoneD = new Color(0.42f, 0.42f, 0.46f);
            void Plate(string pn, Vector3 at, Vector3 euler, Vector3 size, float s)
            {
                var mesh = SaveMesh(PM.Rock(seed + s, stoneL, stoneD, 0.18f).ToMesh("WardenPlate" + pn), "WardenPlate" + pn);
                plates.Add(MeshObj("Plate " + pn, model, mesh, m.RockMat, at, Quaternion.Euler(euler), size, isStatic: false));
            }
            Plate("Helm", new Vector3(0f, 1.52f, 0.14f), new Vector3(-8f, 0f, 0f), new Vector3(0.4f, 0.22f, 0.4f), 1f);
            Plate("Chest", new Vector3(0f, 0.92f, 0.3f), new Vector3(16f, 0f, 0f), new Vector3(0.46f, 0.36f, 0.16f), 2f);
            Plate("Back", new Vector3(0f, 1.0f, -0.3f), new Vector3(-12f, 0f, 0f), new Vector3(0.5f, 0.4f, 0.16f), 3f);
            foreach (float sx in new[] { -1f, 1f })
            {
                Plate(sx < 0 ? "ShoulderL" : "ShoulderR", new Vector3(sx * 0.64f, 1.18f, 0.02f), new Vector3(0f, 0f, -sx * 25f), new Vector3(0.3f, 0.14f, 0.3f), 4f + sx);
                Plate(sx < 0 ? "ArmL" : "ArmR", new Vector3(sx * 0.76f, 0.6f, 0.14f), new Vector3(0f, 0f, sx * 8f), new Vector3(0.18f, 0.2f, 0.2f), 6f + sx);
            }

            // The maul: a driftwood haft with a great lump of song-stone lashed on.
            var maul = new B();
            maul.Append(PM.Trunk(1.1f, 0.05f, 0.07f, 0.04f, seed + 9f, new Color(0.42f, 0.3f, 0.22f), new Color(0.58f, 0.45f, 0.33f), 7, 4), Matrix4x4.identity, Color.white);
            MeshObj("Haft", model, SaveMesh(maul.ToMesh("WardenHaft"), "WardenHaft"), m.Creature, new Vector3(0.78f, 0.3f, 0.2f), Quaternion.Euler(70f, 0f, 0f), Vector3.one, isStatic: false);
            var headMesh = SaveMesh(PM.Rock(seed + 12f, stoneL, stoneD, 0.25f).ToMesh("WardenMaul"), "WardenMaul");
            MeshObj("MaulHead", model, headMesh, m.RockMat, new Vector3(0.78f, 0.68f, 1.2f), Quaternion.Euler(20f, 30f, 0f), new Vector3(0.36f, 0.3f, 0.3f), isStatic: false);

            var w = go.AddComponent<GreyWarden>();
            w.body = body;
            w.bodyRenderers = body.GetComponentsInChildren<Renderer>();
            w.armorPlates = plates.ToArray();
            w.shockMaterial = m.Shock;
            go.AddComponent<LockOnTarget>().markerHeight = 4.3f;
        }

        /// <param name="dir">Direction the dock runs out to sea (flat, normalised).</param>
        private static void BuildDock(Mats m, Vector3 shore, Vector3 dir)
        {
            var parent = new GameObject("Dock").transform;
            var rot = Quaternion.LookRotation(dir, Vector3.up);
            var left = new Vector3(-dir.z, 0f, dir.x);
            for (int i = 0; i < 4; i++)
            {
                var p = shore + dir * (i * 1.4f - 1.5f);
                // 2.2 m across the walkway (local x), 1.3 m along it (local z).
                var plank = Prim(PrimitiveType.Cube, "DockPlank", parent, p + Vector3.up * 0.35f, new Vector3(2.2f, 0.12f, 1.3f), m.Wood, collider: true);
                plank.rotation = rot;
                foreach (float s in new[] { -1.1f, 1.1f })
                    Prim(PrimitiveType.Cylinder, "DockPost", parent, p + left * s + Vector3.up * -0.3f, new Vector3(0.18f, 1.0f, 0.18f), m.WoodDark);
            }
        }

        /// <param name="dir">Direction the boat's bow points (out to sea, along the dock).</param>
        private static void BuildBoat(Mats m, Vector3 p, Vector3 dir)
        {
            var go = new GameObject("Boat");
            go.transform.position = new Vector3(p.x, 0f, p.z);
            go.transform.rotation = Quaternion.LookRotation(dir, Vector3.up);
            // Gameplay collider: the same box the boat always had, now invisible behind the real hull.
            var hull = Prim(PrimitiveType.Cube, "Hull", go.transform, new Vector3(0f, 0.25f, 0f), new Vector3(1.5f, 0.55f, 3.2f), m.Wood, collider: true);
            hull.GetComponent<MeshRenderer>().enabled = false;

            // Painted, lofted hull: cream topsides, a blue band (the Helix's C colour), red bottom.
            var hullMesh = PM.Hull(3.3f, 1.55f, new Color(0.95f, 0.91f, 0.82f), BaseCol(Base.C) * 0.9f,
                new Color(0.62f, 0.22f, 0.2f), new Color(0.74f, 0.54f, 0.34f), new Color(0.46f, 0.31f, 0.21f));
            MeshObj("Hull Model", go.transform, SaveMesh(hullMesh.ToMesh("BoatHull"), "BoatHull"), m.Roof, Vector3.zero, Quaternion.identity, Vector3.one, isStatic: false);
            Prim(PrimitiveType.Cube, "Thwart", go.transform, new Vector3(0f, 0.3f, 0.15f), new Vector3(1.3f, 0.06f, 0.32f), m.Wood);
            Prim(PrimitiveType.Cube, "Stern Seat", go.transform, new Vector3(0f, 0.28f, -1.35f), new Vector3(1.0f, 0.06f, 0.4f), m.Wood);
            // Rudder and tiller.
            Prim(PrimitiveType.Cube, "Rudder", go.transform, new Vector3(0f, -0.05f, -1.72f), new Vector3(0.06f, 0.7f, 0.3f), m.WoodDark);
            var tiller = Prim(PrimitiveType.Cylinder, "Tiller", go.transform, new Vector3(0f, 0.42f, -1.45f), new Vector3(0.05f, 0.3f, 0.05f), m.Wood);
            tiller.localRotation = Quaternion.Euler(75f, 0f, 0f);

            // Tall mast with a pennant in Asa's scarf red.
            Prim(PrimitiveType.Cylinder, "Mast", go.transform, new Vector3(0f, 2.0f, 0.55f), new Vector3(0.11f, 2.0f, 0.11f), m.WoodDark);
            Prim(PrimitiveType.Sphere, "Mast Cap", go.transform, new Vector3(0f, 4.02f, 0.55f), Vector3.one * 0.14f, m.Wood);
            var pennant = PM.Spike(0.12f, 0.65f, m.Scarf.color, m.Scarf.color * 1.1f, 3);
            var pen = MeshObj("Pennant", go.transform, SaveMesh(pennant.ToMesh("Pennant"), "Pennant"), m.FoliageThin, new Vector3(0f, 3.85f, 0.5f), Quaternion.Euler(-90f, 0f, 0f), new Vector3(0.15f, 1f, 1f), isStatic: false);
            pen.GetComponent<MeshRenderer>().sharedMaterial = m.Scarf;

            var sailPivot = new GameObject("SailPivot").transform;
            sailPivot.SetParent(go.transform, false);
            sailPivot.localPosition = new Vector3(0f, 0.75f, 0.55f);
            // Boom and gaff spars, then the billowing gaff sail drawn like music paper (five stave lines).
            var boom = Prim(PrimitiveType.Cylinder, "Boom", sailPivot, new Vector3(0f, 0f, -0.95f), new Vector3(0.07f, 0.95f, 0.07f), m.WoodDark, local: true);
            boom.localRotation = Quaternion.Euler(90f, 0f, 0f);
            var gaff = Prim(PrimitiveType.Cylinder, "Gaff", sailPivot, new Vector3(0f, 2.62f, -0.8f), new Vector3(0.06f, 0.85f, 0.06f), m.WoodDark, local: true);
            gaff.localRotation = Quaternion.Euler(90f + 15f, 0f, 0f); // rises ~15 degrees towards the peak (aft)
            var sail = PM.Sail(new Vector3(0f, 0.04f, -0.08f), new Vector3(0f, 0.04f, -1.85f), new Vector3(0f, 2.82f, -1.6f), new Vector3(0f, 2.42f, -0.08f),
                0.24f, new Color(0.98f, 0.95f, 0.86f), new Color(0.24f, 0.2f, 0.26f));
            MeshObj("Sail", sailPivot, SaveMesh(sail.ToMesh("Sail"), "Sail"), m.SailCloth, Vector3.zero, Quaternion.identity, Vector3.one, isStatic: false);

            var seat = new GameObject("Seat").transform;
            seat.SetParent(go.transform, false);
            seat.localPosition = new Vector3(0f, 0.02f, -0.8f); // Asa stands on the floorboards, inside the hull
            var boat = go.AddComponent<BoatController>();
            boat.seat = seat;
            boat.sail = sailPivot;
            hull.gameObject.layer = 0;
            Label(go.transform, "Boat (press E)", go.transform.position + Vector3.up * 4.8f, m);

            // Bow spray and a foamy wake. Emission is per metre travelled, so they only appear under way.
            var dropMesh = SaveMesh(PM.Blob(7f, Color.white, Color.white, 0.2f, 1).ToMesh("Spray"), "Spray");
            BoatFoam(go.transform, "Bow Spray", new Vector3(0f, 0.15f, 1.85f), Quaternion.Euler(-35f, 0f, 0f), dropMesh, m.Spray,
                rate: 7f, speed: new Vector2(1.6f, 3.2f), life: new Vector2(0.5f, 0.9f), size: new Vector2(0.07f, 0.16f), gravity: 1.3f, angle: 38f);
            BoatFoam(go.transform, "Wake", new Vector3(0f, 0.02f, -1.6f), Quaternion.Euler(180f, 0f, 0f), dropMesh, m.Spray,
                rate: 3f, speed: new Vector2(0.2f, 0.6f), life: new Vector2(1.2f, 2.2f), size: new Vector2(0.12f, 0.28f), gravity: 0.05f, angle: 60f, flat: true);
        }

        // =====================================================================
        // Helpers
        // =====================================================================

        /// <summary>Append tint that sets the wind sway weight (vertex alpha) of a piece of foliage.</summary>
        private static Color Sway(float weight) => new Color(1f, 1f, 1f, weight);

        private static Color BaseCol(Base b)
        {
            var (r, g, bl) = b.Color();
            return new Color(r, g, bl);
        }

        private static void Reserve(Vector3 p, float radius) => Clear.Add((new Vector2(p.x, p.z), radius));

        /// <summary>True if p is inside any reserved place (grown by margin; a negative margin shrinks them).</summary>
        private static bool IsReserved(Vector3 p, float margin)
        {
            var q = new Vector2(p.x, p.z);
            foreach (var (c, r) in Clear)
            {
                float rr = r + margin;
                if (rr > 0f && (q - c).sqrMagnitude < rr * rr) return true;
            }
            return false;
        }

        private static Vector3 Normal(IslandGenerator gen, Vector3 lp)
        {
            const float e = 0.5f;
            float hx = gen.HeightAt(lp.x + e, lp.z) - gen.HeightAt(lp.x - e, lp.z);
            float hz = gen.HeightAt(lp.x, lp.z + e) - gen.HeightAt(lp.x, lp.z - e);
            return new Vector3(-hx, 2f * e, -hz).normalized;
        }

        private static float Slope(IslandGenerator gen, Vector3 lp) => 1f - Normal(gen, lp).y;

        private static int _meshCount;

        private static Mesh SaveMesh(Mesh mesh, string name)
        {
            string path = $"{GenMeshes}/{name}_{_meshCount++}.asset";
            SanitizeMesh(mesh);
            AssetDatabase.CreateAsset(mesh, path);
            return mesh;
        }

        /// <summary>
        /// Guards against broken procedural geometry: NaN/infinite positions are zeroed, and NaN, infinite
        /// or zero-length normals are replaced with recalculated ones. A single NaN normal makes the shader
        /// output NaN, which renders black and spreads into blocky black patches through bloom.
        /// </summary>
        private static void SanitizeMesh(Mesh mesh)
        {
            var v = mesh.vertices;
            var n = mesh.normals;
            int badV = 0, badN = 0;
            // A bad position copies its nearest valid neighbour in the vertex list (procedural meshes lay
            // vertices out in rings/rows, so that keeps its triangles collapsed in place, not stretched to 0,0,0).
            Vector3 lastGood = Vector3.zero;
            bool haveGood = false;
            for (int i = 0; i < v.Length; i++)
            {
                if (IsFinite(v[i])) { lastGood = v[i]; haveGood = true; continue; }
                if (!haveGood)
                    for (int k = i + 1; k < v.Length; k++) if (IsFinite(v[k])) { lastGood = v[k]; haveGood = true; break; }
                v[i] = lastGood;
                badV++;
            }
            if (badV > 0) mesh.vertices = v;
            if (n == null || n.Length != v.Length) return;
            Vector3[] fallback = null;
            for (int i = 0; i < n.Length; i++)
            {
                if (IsFinite(n[i]) && n[i].sqrMagnitude > 1e-8f) continue;
                if (fallback == null)
                {
                    var tmp = Object.Instantiate(mesh);
                    tmp.RecalculateNormals();
                    fallback = tmp.normals;
                    Object.DestroyImmediate(tmp);
                }
                Vector3 f = i < fallback.Length ? fallback[i] : Vector3.up;
                n[i] = IsFinite(f) && f.sqrMagnitude > 1e-8f ? f.normalized : Vector3.up;
                badN++;
            }
            if (badN > 0) mesh.normals = n;
            if (badV > 0 || badN > 0) _sanitizedMeshes++;
        }

        private static int _sanitizedMeshes;

        private static bool IsFinite(Vector3 p) =>
            !(float.IsNaN(p.x) || float.IsNaN(p.y) || float.IsNaN(p.z) || float.IsInfinity(p.x) || float.IsInfinity(p.y) || float.IsInfinity(p.z));

        /// <param name="isStatic">Only for scenery that never moves: static batching freezes static objects
        /// in Play mode, so anything animated, grown, sailed or pulsed must pass false.</param>
        private static Transform MeshObj(string name, Transform parent, Mesh mesh, Material mat, Vector3 pos, Quaternion rot, Vector3 scale, bool outline = true, bool local = false, bool isStatic = true)
        {
            var go = new GameObject(name);
            if (parent != null) go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = rot;
            go.transform.localScale = scale;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            go.isStatic = isStatic;
            return go.transform;
        }

        private static Transform Prim(PrimitiveType type, string name, Transform parent, Vector3 pos, Vector3 scale, Material mat, bool collider = false, bool local = false)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            if (!collider) Object.DestroyImmediate(go.GetComponent<Collider>());
            // Positions are local to the parent (group roots sit at the origin, so world == local there).
            if (parent != null) go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            if (mat != null) go.GetComponent<Renderer>().sharedMaterial = mat;
            return go.transform;
        }

        private static void Label(Transform parent, string text, Vector3 worldPos, Mats m)
        {
            var go = new GameObject("Label: " + text.Split('\n')[0]);
            if (parent != null) go.transform.SetParent(parent, true);
            go.transform.position = worldPos;
            var tm = go.AddComponent<TextMesh>();
            tm.text = text;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            tm.characterSize = 0.12f;
            tm.fontSize = 48;
            tm.color = new Color(1f, 0.98f, 0.9f);
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (font != null)
            {
                tm.font = font;
                // Depth-tested, distance-faded sign text (the stock font material draws through hills).
                go.GetComponent<MeshRenderer>().sharedMaterial = m.Text.shader.name == "GodsRhythm/WorldText" ? m.Text : font.material;
            }
            go.AddComponent<Billboard>();
            // Floating prototype hints are off in the finished game: the action prompt, quest tracker,
            // dialogue and carved signs carry this now. Flip ShowDevLabels to bring them back for testing.
            if (!ShowDevLabels) go.SetActive(false);
        }

        /// <summary>Show the floating text hints over the boat, ledges, stone and plant (a testing aid).</summary>
        private const bool ShowDevLabels = false;

        /// <summary>World position on the island surface above a local XZ point.</summary>
        private static Vector3 Ground(IslandGenerator gen, Transform island, Vector3 localXZ)
        {
            float h = gen.HeightAt(localXZ.x, localXZ.z);
            return island.TransformPoint(new Vector3(localXZ.x, h, localXZ.z));
        }

        /// <summary>Walks outward from the island's land centre until the ground drops below sea level.</summary>
        private static Vector3 FindShore(IslandGenerator gen, Transform island, Vector3 dir)
        {
            dir.y = 0f;
            dir.Normalize();
            Vector2 c = gen.LandCentreLocal;
            var centre = new Vector3(c.x, 0f, c.y);
            for (float r = 0f; r < gen.LandRadius * 1.5f; r += 0.5f)
            {
                var lp = centre + dir * r;
                if (gen.HeightAt(lp.x, lp.z) < -0.4f) return island.TransformPoint(new Vector3(lp.x, 0f, lp.z));
            }
            return island.TransformPoint(centre + dir * gen.LandRadius * 1.2f);
        }

        private static void EnsureFolder(string parent, string name)
        {
            if (!AssetDatabase.IsValidFolder(parent + "/" + name)) AssetDatabase.CreateFolder(parent, name);
        }

        private static void SaveAsset(Object obj, string path)
        {
            var existing = AssetDatabase.LoadAssetAtPath<Object>(path);
            if (existing != null) AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(obj, path);
        }

        private static void AddToBuildSettings(string path)
        {
            var list = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            list.RemoveAll(s => s.path == path);
            list.Insert(0, new EditorBuildSettingsScene(path, true));
            EditorBuildSettings.scenes = list.ToArray();
        }

#if GR_URP
        private static void BuildPostProcessing()
        {
            string path = Root + "/Settings/PostProcessing.asset";
            var existing = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
            if (existing != null) AssetDatabase.DeleteAsset(path);
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, path);

            var bloom = profile.Add<Bloom>(true);
            bloom.intensity.Override(0.5f);
            bloom.threshold.Override(1.05f);
            bloom.scatter.Override(0.65f);
            bloom.tint.Override(new Color(1f, 0.93f, 0.82f));
            var tone = profile.Add<Tonemapping>(true);
            tone.mode.Override(TonemappingMode.Neutral);
            var color = profile.Add<ColorAdjustments>(true);
            color.postExposure.Override(0.15f); // brighter, more saturated midday
            color.saturation.Override(22f);
            color.contrast.Override(12f);
            var white = profile.Add<WhiteBalance>(true);
            white.temperature.Override(3f);
            var lgg = profile.Add<LiftGammaGain>(true);
            lgg.lift.Override(new Vector4(0.99f, 1.0f, 1.03f, 0f));  // cool shadows
            lgg.gain.Override(new Vector4(1.02f, 1.01f, 0.99f, 0.03f)); lgg.gamma.Override(new Vector4(1f, 1f, 1f, 0.04f));   // faintly warm highlights
            var vignette = profile.Add<Vignette>(true);
            vignette.intensity.Override(0.15f);
            vignette.smoothness.Override(0.45f);
            // (No depth of field: URP's distance blur also blurs the sky, which reads as out-of-focus clouds.)
            // Shadows and midtones a touch cooler, highlights warmer: sunlit storybook contrast.
            var smh = profile.Add<ShadowsMidtonesHighlights>(true);
            smh.shadows.Override(new Vector4(0.94f, 0.97f, 1.06f, 0f));
            smh.highlights.Override(new Vector4(1.04f, 1.01f, 0.96f, 0f));
            foreach (var c in profile.components) AssetDatabase.AddObjectToAsset(c, profile);
            EditorUtility.SetDirty(profile);

            var go = new GameObject("Post Processing");
            var vol = go.AddComponent<Volume>();
            vol.isGlobal = true;
            vol.sharedProfile = profile;
        }

        /// <summary>
        /// Raises the active URP asset to what the island needs: shadows that reach across it (the
        /// template's 50 m stopped mid-island) and MSAA so the outlines and foliage edges are smooth.
        /// </summary>
        private static void ConfigureRenderQuality()
        {
            if (!(GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset urp)) return;
            bool changed = false;
            // 2 cascades over 90 m: a big saving (every shadow-casting mesh is redrawn per cascade), and the toon
            // and soft shading hide the softer far shadows. Distant detail stops casting via DistanceCull.
            if (Mathf.Abs(urp.shadowDistance - 90f) > 0.5f) { urp.shadowDistance = 90f; changed = true; }
            if (urp.shadowCascadeCount != 2) { urp.shadowCascadeCount = 2; changed = true; }
            if (urp.msaaSampleCount < 4) { urp.msaaSampleCount = 4; changed = true; }
            // The clear shallows refract the scene behind the water, which needs the opaque texture.
            if (!urp.supportsCameraOpaqueTexture) { urp.supportsCameraOpaqueTexture = true; changed = true; }
            if (!urp.supportsCameraDepthTexture) { urp.supportsCameraDepthTexture = true; changed = true; }
            changed |= EnsureSSAO(urp);
            if (changed)
            {
                EditorUtility.SetDirty(urp);
                Debug.Log("[God's Rhythm] Render quality raised on " + urp.name + ": shadow distance 140 m, 4 cascades, 4x MSAA, opaque + depth textures.");
            }
        }
#endif

#if GR_URP
        /// <summary>
        /// Adds URP's Screen Space Ambient Occlusion feature to the active renderer (soft contact shadows
        /// under props, in crevices and where buildings meet the ground; the toon shader reads it through
        /// _SCREEN_SPACE_OCCLUSION). The feature class is internal to URP, so it is found by reflection;
        /// if anything is missing it just skips.
        /// </summary>
        private static bool EnsureSSAO(UniversalRenderPipelineAsset urp)
        {
            try
            {
                var listField = typeof(UniversalRenderPipelineAsset).GetField("m_RendererDataList",
                    System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                var list = listField?.GetValue(urp) as ScriptableRendererData[];
                var data = list != null && list.Length > 0 ? list[0] : null;
                if (data == null) return false;
                foreach (var f in data.rendererFeatures)
                    if (f != null && f.GetType().Name == "ScreenSpaceAmbientOcclusion") return false;
                var type = typeof(ScriptableRendererFeature).Assembly.GetType("UnityEngine.Rendering.Universal.ScreenSpaceAmbientOcclusion");
                if (type == null) return false;
                var feature = (ScriptableRendererFeature)ScriptableObject.CreateInstance(type);
                feature.name = "ScreenSpaceAmbientOcclusion";
                AssetDatabase.AddObjectToAsset(feature, data);
                data.rendererFeatures.Add(feature);
                // Keep URP's internal feature-map list in step with the features list.
                var mapField = typeof(ScriptableRendererData).GetField("m_RendererFeatureMap",
                    System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                if (mapField?.GetValue(data) is List<long> map &&
                    AssetDatabase.TryGetGUIDAndLocalFileIdentifier(feature, out string _, out long localId))
                    map.Add(localId);
                data.SetDirty();
                EditorUtility.SetDirty(data);
                Debug.Log("[God's Rhythm] Added Screen Space Ambient Occlusion to " + data.name + ".");
                return true;
            }
            catch (System.Exception e)
            {
                Debug.LogWarning("[God's Rhythm] Couldn't add SSAO automatically (" + e.Message + "). Add it on the URP renderer by hand if you like.");
                return false;
            }
        }
#endif

        [MenuItem("God's Rhythm/Open Prototype Island", priority = 1)]
        public static void OpenScene()
        {
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) == null) { Build(); return; }
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) EditorSceneManager.OpenScene(ScenePath);
        }
    }
}

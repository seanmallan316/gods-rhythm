using GodsRhythm.Game;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
#if GR_URP
using UnityEngine.Rendering.Universal;
#endif

namespace GodsRhythm.EditorTools
{
    /// <summary>
    /// One-click builder for the playable prototype: a cel-shaded island with a village,
    /// a ledge course, a singing stone, a song plant, two silent husks, a sailboat, the
    /// ocean, sky, lighting and post-processing. Menu: God's Rhythm > Build Prototype Island.
    /// Everything is generated, so it works with no art assets yet.
    /// </summary>
    [InitializeOnLoad]
    public static class PrototypeSceneBuilder
    {
        public const string Root = "Assets/GodsRhythm";
        public const string ScenePath = Root + "/Scenes/PrototypeIsland.unity";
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

        [MenuItem("God's Rhythm/Build Prototype Island", priority = 0)]
        public static void Build()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            EnsureFolder("Assets", "GodsRhythm");
            EnsureFolder(Root, "Materials");
            EnsureFolder(Root, "Meshes");
            EnsureFolder(Root, "Scenes");
            EnsureFolder(Root, "Settings");

            var m = new Mats();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // ---------------- Lighting, sky, fog
            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.transform.rotation = Quaternion.Euler(42f, -35f, 0f);
            sun.color = new Color(1f, 0.95f, 0.84f);
            sun.intensity = 1.35f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.85f;
            RenderSettings.sun = sun;
            RenderSettings.skybox = m.Sky;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.62f, 0.75f, 0.95f);
            RenderSettings.ambientEquatorColor = new Color(0.72f, 0.78f, 0.82f);
            RenderSettings.ambientGroundColor = new Color(0.45f, 0.42f, 0.38f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogDensity = 0.0042f;
            RenderSettings.fogColor = new Color(0.74f, 0.86f, 0.96f);

            // ---------------- Systems
            var systems = new GameObject("GodsRhythm Systems");
            systems.AddComponent<GameSession>();
            systems.AddComponent<GameAudio>();
            systems.AddComponent<HUD>();
            var wind = systems.AddComponent<WindSystem>();
            wind.windYaw = 90f;
            wind.strength = 0.8f;

            // ---------------- Island
            var island = new GameObject("Home Island");
            island.transform.position = Vector3.zero;
            var gen = island.AddComponent<IslandGenerator>();
            island.GetComponent<MeshRenderer>().sharedMaterial = m.Island;
            gen.Generate();
            var islandMesh = island.GetComponent<MeshFilter>().sharedMesh;
            SaveAsset(islandMesh, Root + "/Meshes/HomeIsland.asset");
            island.GetComponent<MeshCollider>().sharedMesh = islandMesh;
            var zone = island.AddComponent<SongZone>();
            zone.zoneId = "home-island";
            zone.startingSong = 0.25f;
            zone.radius = gen.radius * 1.35f;

            // ---------------- Ocean
            var oceanGo = new GameObject("Ocean");
            var ocean = oceanGo.AddComponent<OceanSystem>();
            ocean.oceanMaterial = m.Ocean;
            ocean.calmPoints = new[] { island.transform };
            oceanGo.GetComponent<MeshRenderer>().sharedMaterial = m.Ocean;

            // ---------------- Spawn area and village (south side of the island)
            Vector3 spawn = Ground(gen, island.transform, new Vector3(0f, 0f, -24f));
            BuildVillage(gen, island.transform, m);
            BuildLedgeCourse(gen, island.transform, m, Ground(gen, island.transform, new Vector3(14f, 0f, -20f)));
            BuildSongTree(gen, island.transform, m);

            var stone = BuildSongStone(m, Ground(gen, island.transform, new Vector3(-9f, 0f, -16f)));
            stone.transform.rotation = Quaternion.Euler(0f, 150f, 0f);

            BuildSongPlant(gen, island.transform, m);

            BuildHusk(m, Ground(gen, island.transform, new Vector3(-14f, 0f, 6f)), "Silent Husk A");
            BuildHusk(m, Ground(gen, island.transform, new Vector3(-6f, 0f, 12f)), "Silent Husk B");

            // ---------------- Boat at the shore (east side, downwind)
            Vector3 shore = FindShore(gen, island.transform, Vector3.right);
            BuildBoat(m, shore + Vector3.right * 5f);

            // ---------------- Player
            var player = BuildPlayer(m, spawn + Vector3.up * 0.05f);

            // ---------------- Camera
            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>();
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 1200f;
            cam.fieldOfView = 62f;
            camGo.AddComponent<AudioListener>();
            var tpc = camGo.AddComponent<ThirdPersonCamera>();
            tpc.target = player.transform;
            camGo.transform.position = spawn + new Vector3(0f, 3f, -7f);
            camGo.transform.LookAt(spawn + Vector3.up * 1.2f);

#if GR_URP
            var camData = cam.GetUniversalAdditionalCameraData();
            camData.renderPostProcessing = true;
            camData.requiresDepthTexture = true;
            camData.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            BuildPostProcessing();
#endif

            EditorSceneManager.SaveScene(scene, ScenePath);
            AddToBuildSettings(ScenePath);
            AssetDatabase.SaveAssets();
            Selection.activeGameObject = player;
            Debug.Log("[God's Rhythm] Prototype island built at " + ScenePath + ". Press Play!");
            EditorUtility.DisplayDialog("God's Rhythm", "The prototype island is ready.\n\nPress the Play button (top middle) to try it. Press F1 in game for controls.", "OK");
        }

        // =====================================================================
        // Materials
        // =====================================================================

        private sealed class Mats
        {
            public readonly Material Island, Skin, Tunic, Hair, Scarf, Eye, Wood, WoodDark, Sail, Stone, Husk, Leaf, LeafGrey, Roof, Glow, Ocean, Sky, Sign;

            public Mats()
            {
                Island = Toon("Island", Color.white, vertexColor: true, outline: false);
                Skin = Toon("Skin", new Color(0.98f, 0.82f, 0.68f));
                Tunic = Toon("Tunic", new Color(0.22f, 0.56f, 0.72f));
                Hair = Toon("Hair", new Color(0.33f, 0.21f, 0.14f));
                Scarf = Toon("Scarf", new Color(0.92f, 0.3f, 0.26f));
                Eye = Toon("Eye", new Color(0.08f, 0.08f, 0.12f), outline: false);
                Wood = Toon("Wood", new Color(0.72f, 0.5f, 0.3f));
                WoodDark = Toon("WoodDark", new Color(0.48f, 0.32f, 0.2f));
                Sail = Toon("Sail", new Color(0.97f, 0.94f, 0.85f));
                Stone = Toon("Stone", new Color(0.66f, 0.68f, 0.75f));
                Husk = Toon("Husk", new Color(0.55f, 0.42f, 0.78f));
                Leaf = Toon("Leaf", new Color(0.4f, 0.75f, 0.35f));
                LeafGrey = Toon("SongTreeLeaf", new Color(0.95f, 0.58f, 0.75f));
                Roof = Toon("Roof", new Color(0.85f, 0.42f, 0.3f));
                Sign = Toon("Sign", new Color(0.95f, 0.9f, 0.75f));
                Glow = Make("HelixGlow", "GodsRhythm/HelixGlow", "Universal Render Pipeline/Unlit", new Color(1f, 0.95f, 0.8f));
                Ocean = Make("Ocean", "GodsRhythm/Ocean", "Universal Render Pipeline/Lit", new Color(0.12f, 0.45f, 0.7f));
                Sky = Make("Sky", "GodsRhythm/SkyGradient", "Skybox/Procedural", Color.white);
                SetColor(Ocean, "_ShallowColor", new Color(0.35f, 0.86f, 0.85f));
                SetColor(Ocean, "_DeepColor", new Color(0.08f, 0.36f, 0.68f));
                SetColor(Sky, "_TopColor", new Color(0.33f, 0.58f, 0.95f));
                SetColor(Sky, "_HorizonColor", new Color(0.8f, 0.9f, 0.98f));
            }

            private static Material Toon(string name, Color c, bool vertexColor = false, bool outline = true)
            {
                var mat = Make(name, "GodsRhythm/Toon", "Universal Render Pipeline/Lit", c);
                SetColor(mat, "_ShadeColor", Color.Lerp(c * 0.62f, new Color(0.35f, 0.32f, 0.55f), 0.35f));
                SetFloat(mat, "_UseVertexColor", vertexColor ? 1f : 0f);
                SetFloat(mat, "_OutlineEnabled", outline ? 1f : 0f);
                SetColor(mat, "_OutlineColor", Color.Lerp(c * 0.25f, Color.black, 0.5f));
                SetFloat(mat, "_OutlineWidth", 1.4f);
                SetFloat(mat, "_RimStrength", 0.35f);
                return mat;
            }

            /// <summary>Creates (or updates) a material, falling back to a stock URP shader if ours has errors.</summary>
            private static Material Make(string name, string shaderName, string fallback, Color c)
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

            private static void SetColor(Material m, string prop, Color c) { if (m.HasProperty(prop)) m.SetColor(prop, c); }
            private static void SetFloat(Material m, string prop, float v) { if (m.HasProperty(prop)) m.SetFloat(prop, v); }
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
            visual.Build();

            // Song-staff "sword" in the right hand.
            var pivot = new GameObject("SwordPivot").transform;
            pivot.SetParent(visualGo.transform, false);
            pivot.localPosition = new Vector3(0.32f, 0.62f, 0.08f);
            var blade = Prim(PrimitiveType.Cube, "Staff", pivot, new Vector3(0f, 0f, 0.45f), new Vector3(0.05f, 0.05f, 0.9f), m.Wood);
            Prim(PrimitiveType.Sphere, "StaffTip", pivot, new Vector3(0f, 0f, 0.92f), Vector3.one * 0.12f, m.Glow);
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
            var helix = go.AddComponent<HelixController>();
            helix.visual = hv;
            return go;
        }

        private static void BuildVillage(IslandGenerator gen, Transform island, Mats m)
        {
            var parent = new GameObject("Village").transform;
            Vector3[] huts = { new Vector3(-4f, 0f, -30f), new Vector3(6f, 0f, -32f), new Vector3(-12f, 0f, -26f) };
            foreach (var h in huts)
            {
                var p = Ground(gen, island, h);
                var hut = new GameObject("Hut").transform;
                hut.SetParent(parent, true);
                hut.position = p;
                hut.rotation = Quaternion.Euler(0f, Random.Range(-25f, 25f), 0f);
                Prim(PrimitiveType.Cube, "Walls", hut, new Vector3(0f, 1.1f, 0f), new Vector3(3.2f, 2.2f, 2.8f), m.Wood, collider: true);
                var roof = Prim(PrimitiveType.Cube, "Roof", hut, new Vector3(0f, 2.55f, 0f), new Vector3(2.6f, 2.6f, 3.3f), m.Roof, collider: true);
                roof.localRotation = Quaternion.Euler(0f, 0f, 45f);
                roof.localScale = new Vector3(2.4f, 2.4f, 3.3f);
                Prim(PrimitiveType.Cube, "Door", hut, new Vector3(0f, 0.75f, -1.41f), new Vector3(0.9f, 1.5f, 0.05f), m.WoodDark);
            }
            // Trees around the village.
            for (int i = 0; i < 14; i++)
            {
                float a = i * 2.39996f; // golden angle
                float r = 14f + (i % 5) * 4.5f;
                var p = Ground(gen, island, new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r - 8f));
                if (p.y < 1.4f) continue;
                BuildTree(parent, p, m.Leaf, m.WoodDark, 0.8f + (i % 3) * 0.25f);
            }
            // Dock posts toward the boat.
            Vector3 shore = FindShore(gen, island, Vector3.right);
            for (int i = 0; i < 4; i++)
            {
                var p = shore + Vector3.right * (i * 1.4f - 1.5f);
                Prim(PrimitiveType.Cube, "DockPlank", parent, p + Vector3.up * 0.35f, new Vector3(1.3f, 0.12f, 2.2f), m.Wood, collider: true);
                Prim(PrimitiveType.Cylinder, "DockPost", parent, p + new Vector3(0f, -0.4f, 1.1f), new Vector3(0.18f, 0.9f, 0.18f), m.WoodDark);
            }
        }

        private static void BuildTree(Transform parent, Vector3 p, Material leaf, Material wood, float scale)
        {
            var t = new GameObject("Tree").transform;
            t.SetParent(parent, true);
            t.position = p;
            t.localScale = Vector3.one * scale;
            Prim(PrimitiveType.Cylinder, "Trunk", t, new Vector3(0f, 1.3f, 0f), new Vector3(0.45f, 1.3f, 0.45f), wood, collider: true);
            Prim(PrimitiveType.Sphere, "Canopy", t, new Vector3(0f, 3.2f, 0f), new Vector3(2.8f, 2.3f, 2.8f), leaf);
            Prim(PrimitiveType.Sphere, "Canopy2", t, new Vector3(0.7f, 2.7f, 0.4f), new Vector3(1.8f, 1.5f, 1.8f), leaf);
        }

        private static void BuildSongTree(IslandGenerator gen, Transform island, Mats m)
        {
            // The island's song-tree, silenced at the start of the story.
            var p = Ground(gen, island, new Vector3(2f, 0f, -6f));
            var t = new GameObject("Song Tree (silenced)").transform;
            t.position = p;
            Prim(PrimitiveType.Cylinder, "Trunk", t, new Vector3(0f, 3f, 0f), new Vector3(1.4f, 3f, 1.4f), m.WoodDark, collider: true);
            for (int i = 0; i < 6; i++)
            {
                float a = i * 60f * Mathf.Deg2Rad;
                Prim(PrimitiveType.Sphere, "Blossom", t, new Vector3(Mathf.Cos(a) * 2.6f, 6.8f + (i % 2) * 0.8f, Mathf.Sin(a) * 2.6f), Vector3.one * 3.2f, m.LeafGrey);
            }
            Prim(PrimitiveType.Sphere, "Crown", t, new Vector3(0f, 8.2f, 0f), Vector3.one * 4f, m.LeafGrey);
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
                var b = Prim(PrimitiveType.Cube, "Ledge " + blocks[i].label, parent, p + Vector3.up * (bottom + height * 0.5f),
                    new Vector3(2.4f, height, 2.4f), m.Stone, collider: true);
                Label(parent, blocks[i].label, p + new Vector3(0f, blocks[i].h + 0.9f, -1.3f));
            }
        }

        private static GameObject BuildSongStone(Mats m, Vector3 p)
        {
            var go = new GameObject("Singing Stone");
            go.transform.position = p;
            var body = Prim(PrimitiveType.Cube, "Stone", go.transform, new Vector3(0f, 1.3f, 0f), new Vector3(1.2f, 2.6f, 0.7f), m.Stone, collider: true);
            body.localRotation = Quaternion.Euler(0f, 0f, 4f);
            var rune = Prim(PrimitiveType.Sphere, "Rune", go.transform, new Vector3(0f, 1.8f, -0.36f), new Vector3(0.45f, 0.45f, 0.1f), m.Husk);
            var s = go.AddComponent<SongStone>();
            s.phrase = "GAC";
            s.teachesSongId = "roots";
            s.glowRenderers = new[] { body.GetComponent<Renderer>(), rune.GetComponent<Renderer>() };
            go.AddComponent<LockOnTarget>().markerHeight = 3f;
            Label(go.transform, "Singing Stone\nanswer: C T G", p + new Vector3(0f, 3.3f, 0f));
            return go;
        }

        private static void BuildSongPlant(IslandGenerator gen, Transform island, Mats m)
        {
            // A lookout pillar only reachable once the Song of Roots grows a ramp of leaves.
            var basePos = Ground(gen, island, new Vector3(-16f, 0f, -12f));
            var pillar = Prim(PrimitiveType.Cylinder, "Lookout Pillar", null, basePos + Vector3.up * 2f, new Vector3(3f, 2.4f, 3f), m.Stone, collider: false);
            // Flat-topped collider (a primitive cylinder gets a domed capsule collider).
            pillar.gameObject.AddComponent<MeshCollider>().convex = true;
            pillar.gameObject.isStatic = true;
            Label(null, "Play the Song of Roots here\n(learn it from the stone)", basePos + new Vector3(0f, 5.4f, 0f));

            var plantGo = new GameObject("Song Plant");
            plantGo.transform.position = Ground(gen, island, new Vector3(-8f, 0f, -12f));
            Prim(PrimitiveType.Sphere, "Seed", plantGo.transform, new Vector3(0f, 0.3f, 0f), Vector3.one * 0.6f, m.Leaf);
            var grown = new GameObject("Leaf Ramp").transform;
            grown.SetParent(plantGo.transform, false);
            // Ramp rises from the seed toward the top of the pillar.
            Vector3 top = basePos + Vector3.up * 4.4f + new Vector3(1.2f, 0f, 0f);
            Vector3 from = plantGo.transform.position + Vector3.up * 0.2f;
            grown.position = from;
            grown.rotation = Quaternion.LookRotation(top - from);
            float len = Vector3.Distance(from, top);
            Prim(PrimitiveType.Cube, "Leaves", grown, new Vector3(0f, 0f, len * 0.5f), new Vector3(1.6f, 0.25f, len + 0.4f), m.Leaf, collider: true, local: true);
            var plant = plantGo.AddComponent<SongPlant>();
            plant.grownShape = grown;
            // A reward on top.
            Label(null, "Lookout", basePos + new Vector3(0f, 4.9f, 0f));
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
            var torso = Prim(PrimitiveType.Capsule, "Torso", body, new Vector3(0f, 0.85f, 0f), new Vector3(0.9f, 0.85f, 0.9f), m.Husk);
            Prim(PrimitiveType.Sphere, "EyeL", body, new Vector3(-0.15f, 1.3f, 0.38f), new Vector3(0.14f, 0.2f, 0.08f), m.Eye);
            Prim(PrimitiveType.Sphere, "EyeR", body, new Vector3(0.15f, 1.3f, 0.38f), new Vector3(0.14f, 0.2f, 0.08f), m.Eye);
            Prim(PrimitiveType.Cube, "Club", body, new Vector3(0.55f, 0.8f, 0.3f), new Vector3(0.15f, 0.15f, 0.9f), m.WoodDark);
            var husk = go.AddComponent<SilentHusk>();
            husk.bodyRenderers = body.GetComponentsInChildren<Renderer>();
            husk.body = body;
            go.AddComponent<LockOnTarget>().markerHeight = 2.1f;
        }

        private static void BuildBoat(Mats m, Vector3 p)
        {
            var go = new GameObject("Boat");
            go.transform.position = new Vector3(p.x, 0f, p.z);
            go.transform.rotation = Quaternion.Euler(0f, 90f, 0f);
            var hull = Prim(PrimitiveType.Cube, "Hull", go.transform, new Vector3(0f, 0.25f, 0f), new Vector3(1.5f, 0.55f, 3.2f), m.Wood, collider: true);
            var bow = Prim(PrimitiveType.Cube, "Bow", go.transform, new Vector3(0f, 0.3f, 1.75f), new Vector3(1.05f, 0.5f, 1.05f), m.Wood);
            bow.localRotation = Quaternion.Euler(0f, 45f, 0f);
            Prim(PrimitiveType.Cube, "Rim", go.transform, new Vector3(0f, 0.55f, 0f), new Vector3(1.6f, 0.1f, 3.3f), m.WoodDark);
            Prim(PrimitiveType.Cylinder, "Mast", go.transform, new Vector3(0f, 2.1f, 0.5f), new Vector3(0.12f, 1.8f, 0.12f), m.WoodDark);
            var sailPivot = new GameObject("SailPivot").transform;
            sailPivot.SetParent(go.transform, false);
            sailPivot.localPosition = new Vector3(0f, 0.8f, 0.5f);
            Prim(PrimitiveType.Cube, "Sail", sailPivot, new Vector3(0f, 1.6f, -0.9f), new Vector3(0.04f, 2.6f, 1.7f), m.Sail, local: true);
            // Stave lines painted on the sail (the boat's sail is drawn like music paper).
            for (int i = 0; i < 5; i++)
                Prim(PrimitiveType.Cube, "StaveLine", sailPivot, new Vector3(0.025f, 0.9f + i * 0.35f, -0.9f), new Vector3(0.01f, 0.03f, 1.5f), m.WoodDark, local: true);
            var seat = new GameObject("Seat").transform;
            seat.SetParent(go.transform, false);
            seat.localPosition = new Vector3(0f, 0.45f, -0.8f);
            var boat = go.AddComponent<BoatController>();
            boat.seat = seat;
            boat.sail = sailPivot;
            hull.gameObject.layer = 0;
            Label(go.transform, "Boat (press E)", go.transform.position + Vector3.up * 4.8f);
        }

        // =====================================================================
        // Helpers
        // =====================================================================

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

        private static void Label(Transform parent, string text, Vector3 worldPos)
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
                go.GetComponent<MeshRenderer>().sharedMaterial = font.material;
            }
            go.AddComponent<Billboard>();
        }

        /// <summary>World position on the island surface above a local XZ point.</summary>
        private static Vector3 Ground(IslandGenerator gen, Transform island, Vector3 localXZ)
        {
            float h = gen.HeightAt(localXZ.x, localXZ.z);
            return island.TransformPoint(new Vector3(localXZ.x, h, localXZ.z));
        }

        /// <summary>Walks outward from the island centre until the ground drops below sea level.</summary>
        private static Vector3 FindShore(IslandGenerator gen, Transform island, Vector3 dir)
        {
            dir.y = 0f;
            dir.Normalize();
            for (float r = 0f; r < gen.radius * 1.5f; r += 0.5f)
            {
                var lp = dir * r;
                if (gen.HeightAt(lp.x, lp.z) < -0.4f) return island.TransformPoint(new Vector3(lp.x, 0f, lp.z));
            }
            return island.TransformPoint(dir * gen.radius * 1.2f);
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
            var list = new System.Collections.Generic.List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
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
            bloom.intensity.Override(0.65f);
            bloom.threshold.Override(1.05f);
            bloom.scatter.Override(0.65f);
            var tone = profile.Add<Tonemapping>(true);
            tone.mode.Override(TonemappingMode.Neutral);
            var color = profile.Add<ColorAdjustments>(true);
            color.saturation.Override(12f);
            color.contrast.Override(6f);
            var vignette = profile.Add<Vignette>(true);
            vignette.intensity.Override(0.16f);
            foreach (var c in profile.components) AssetDatabase.AddObjectToAsset(c, profile);
            EditorUtility.SetDirty(profile);

            var go = new GameObject("Post Processing");
            var vol = go.AddComponent<Volume>();
            vol.isGlobal = true;
            vol.sharedProfile = profile;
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

using System.Collections.Generic;
using GodsRhythm.Game;
using UnityEngine;
using UnityEngine.Rendering;
using B = GodsRhythm.EditorTools.ProceduralMeshes.Builder;
using PM = GodsRhythm.EditorTools.ProceduralMeshes;

namespace GodsRhythm.EditorTools
{
    /// <summary>
    /// The Drowned Choir: a sunken temple of song in a deep basin beside the Moralith's spot (south-west, about
    /// 260 m out). The basin is a crater in a seamount: a sandy floor 36 m down (a trench behind falls to ~44 m),
    /// a craggy rim ~9 m under the surface, and beyond it the sea floor drops away into the deep.
    ///
    /// In it: a three-tiered round platform of pale stone with a front stair, a colonnade (some columns
    /// broken, arches between the whole ones) around a domed round sanctum with an oculus and a sealed round
    /// door, statues of stone singers with open mouths, fallen blocks and drums; the Choir Spire, a square bell
    /// tower rising from the floor to 1.5 m above the sea (its belfry is empty: the bells fell), with steps
    /// down into the water (the boat can put Asa ashore on it); three bell shrines with a drowned bell each
    /// (kelp forest, coral garden, deep trench); kelp forests (swaying ribbons via the toon wind and vertex
    /// alpha), coral clusters with glowing tips, rocks, five air vents, five schools of fish, six silence
    /// jellies, shafts of sunlight and caustics. Colliders on the seabed, ruins, rocks and the spire.
    ///
    /// Root "The Drowned Choir" (always on) carries <see cref="UnderwaterZone"/>; its "Decor" child is the
    /// decor root the zone switches off while the camera is far. The spire, the bells, the sanctum door and
    /// the treasure stay on (they hold save flags or are seen from the sea). Run after BuildMoralith.
    /// </summary>
    public static partial class PrototypeSceneBuilder
    {
        /// <summary>The Drowned Choir: the underwater level beneath the Moralith's waters.</summary>
        static partial void BuildUnderwater(IslandGenerator gen, Transform island, Mats m, GameObject systems);

        // Sideways from the Moralith's spot (perpendicular to the line home), so its coils stay clear above.
        private const float UnderwaterSideOffset = 46f;
        private const float UnderwaterFloor = -36f;
        private const float UnderwaterT1 = -35.5f, UnderwaterT2 = -34.8f, UnderwaterT3 = -34.1f;
        private const float UnderwaterR1 = 16f, UnderwaterR2 = 13.5f, UnderwaterR3 = 11f;
        private static readonly Vector2 UnderwaterSpire = new Vector2(0f, -19f);
        private const float UnderwaterSpireTop = 1.5f;

        private sealed class UnderwaterKit
        {
            public Material Stone, Sand, Kelp, Coral, Glow, GlowSoft, Bronze, Jelly, Fish, Rays, Caustic, Surface, Bubble, Heart;
            public Mats M;
            public System.Random Rng;
            public int Tris;
            public float R(float a, float b) => a + (b - a) * (float)Rng.NextDouble();
        }

        static partial void BuildUnderwater(IslandGenerator gen, Transform island, Mats m, GameObject systems)
        {
            var k = UnderwaterMaterials(m);
            Vector3 home = island != null ? island.position : Vector3.zero;
            Vector3 spot = new Vector3(home.x + MoralithSpotOffset.x, 0f, home.z + MoralithSpotOffset.y);
            Vector3 toHome = home - spot; toHome.y = 0f;
            toHome = toHome.sqrMagnitude > 1f ? toHome.normalized : Vector3.forward;
            Vector3 side = new Vector3(toHome.z, 0f, -toHome.x);
            Vector3 centre = spot + side * UnderwaterSideOffset;
            centre.y = 0f;

            var root = new GameObject("The Drowned Choir").transform;
            root.position = centre;
            root.rotation = Quaternion.LookRotation(toHome); // local +z faces home; the sanctum door and stairs face it
            var decor = new GameObject("Decor").transform;
            decor.SetParent(root, false);

            // ---- Seabed, rocks, debris
            var seabed = UnderwaterSeabedMesh(k);
            var floorT = MeshObj("Seabed", decor, seabed, k.Sand, Vector3.zero, Quaternion.identity, Vector3.one);
            floorT.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            floorT.gameObject.AddComponent<MeshCollider>().sharedMesh = seabed;

            var rocks = new B();
            UnderwaterRocks(k, rocks);
            var vents = UnderwaterVentSpots();
            var ventGlow = new B();
            foreach (var v in vents) UnderwaterVentRocks(k, rocks, ventGlow, v);
            UnderwaterSolid("Rocks", decor, rocks, m.RockMat, k);

            // ---- The temple
            var temple = new GameObject("Temple").transform;
            temple.SetParent(decor, false);
            var stone = new B();
            UnderwaterPlatform(k, stone);
            UnderwaterSolid("Platform and Stair", temple, stone, k.Stone, k);
            var cols = new B();
            UnderwaterColonnade(k, cols);
            UnderwaterSolid("Colonnade", temple, cols, k.Stone, k);
            var sanct = new B();
            UnderwaterSanctum(k, sanct);
            UnderwaterSolid("Sanctum", temple, sanct, k.Stone, k);
            var singers = new B();
            UnderwaterSingers(k, singers);
            UnderwaterSolid("Stone Singers", temple, singers, k.Stone, k);
            var debris = new B();
            UnderwaterDebris(k, debris);
            UnderwaterSolid("Fallen Stones", temple, debris, k.Stone, k);

            // ---- Plants and coral
            var kelp = new B();
            var coral = new B();
            var glow = new B();
            UnderwaterPlants(k, kelp, coral, glow);
            UnderwaterRender("Kelp", decor, kelp, k.Kelp, k, false);
            UnderwaterRender("Coral", decor, coral, k.Coral, k, true);
            UnderwaterRender("Coral Glow", decor, glow, k.Glow, k, false);
            UnderwaterRender("Vent Glow", decor, ventGlow, k.Glow, k, false);

            // ---- Light: shafts of sun and caustics on the sand
            var rays = new B();
            UnderwaterGodRays(k, rays);
            var raysT = UnderwaterRender("God Rays", decor, rays, k.Rays, k, false);
            var causticMesh = SaveMesh(UnderwaterCausticMesh(), "UnderwaterCaustics");
            var c0 = MeshObj("Caustics A", decor, causticMesh, k.Caustic, Vector3.zero, Quaternion.identity, Vector3.one, isStatic: false);
            var c1 = MeshObj("Caustics B", decor, causticMesh, k.Caustic, Vector3.zero, Quaternion.identity, Vector3.one, isStatic: false);
            foreach (var c in new[] { c0, c1 }) { var r = c.GetComponent<MeshRenderer>(); r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false; }

            // ---- Air vents
            var ventTs = new List<Transform>();
            foreach (var v in vents)
            {
                var vt = new GameObject("Air Vent").transform;
                vt.SetParent(decor, false);
                vt.localPosition = new Vector3(v.x, UnderwaterSeabed(v.x, v.y) + 0.25f, v.y);
                ventTs.Add(vt);
            }

            // ---- Hidden bubbles of ancient air: tucked into nooks round the basin, each lengthens Asa's breath
            // for good. Spread out by angle and distance (kelp edge, behind the temple, the trench, the rim).
            var bubblesRoot = new GameObject("Hidden Bubbles").transform;
            bubblesRoot.SetParent(root, false); // not under Decor: they must stay registered when the decor sleeps
            (float ang, float rad, float lift)[] bubbleSpots =
            {
                (20f, 30f, 0.9f), (95f, 24f, 1.4f), (160f, 33f, 0.8f), (215f, 18f, 2.2f), (290f, 31f, 1.0f), (335f, 40f, 3.5f),
            };
            for (int i = 0; i < bubbleSpots.Length; i++)
            {
                float a = bubbleSpots[i].ang * Mathf.Deg2Rad;
                float bx = Mathf.Cos(a) * bubbleSpots[i].rad, bz = Mathf.Sin(a) * bubbleSpots[i].rad;
                var bt = new GameObject("Hidden Bubble " + (i + 1)).transform;
                bt.SetParent(bubblesRoot, false);
                bt.localPosition = new Vector3(bx, UnderwaterSeabed(bx, bz) + bubbleSpots[i].lift, bz);
                var hb = bt.gameObject.AddComponent<HiddenBubble>();
                hb.bubbleId = "choir-" + (i + 1);
                hb.bonusSeconds = 20f;
                hb.glowMaterial = k.Bubble;
            }

            // ---- Fish and jellies
            var schoolsRoot = new GameObject("Fish Schools").transform;
            schoolsRoot.SetParent(decor, false);
            var schools = new List<Transform>();
            var sCentres = new List<Vector3>();
            var sRadius = new List<float>();
            var sSpeed = new List<float>();
            UnderwaterSchools(k, root, schoolsRoot, schools, sCentres, sRadius, sSpeed);
            UnderwaterJellies(k, decor);

            // ---- Always on: the spire, the bells, the door, the treasure, the surface seen from below
            UnderwaterChoirSpire(k, root);
            UnderwaterBells(k, root);
            var door = UnderwaterDoor(k, root);
            var reward = UnderwaterReward(k, root, out var rewardLight);
            var surface = UnderwaterSurfacePlane(k, root);

            // ---- The zone
            var zone = root.gameObject.AddComponent<UnderwaterZone>();
            zone.world = decor.gameObject;
            zone.airVents = ventTs.ToArray();
            zone.sanctumDoor = door;
            zone.doorOpenOffset = new Vector3(3.5f, 0f, 0.75f);
            zone.doorOpenRoll = -125f;
            zone.reward = reward;
            zone.rewardLight = rewardLight;
            zone.schools = schools.ToArray();
            zone.schoolCentres = sCentres.ToArray();
            zone.schoolRadius = sRadius.ToArray();
            zone.schoolSpeed = sSpeed.ToArray();
            zone.bubbleMaterial = k.Bubble;
            zone.causticRenderers = new Renderer[] { c0.GetComponent<MeshRenderer>(), c1.GetComponent<MeshRenderer>() };
            zone.godRays = raysT != null ? new Renderer[] { raysT.GetComponent<MeshRenderer>() } : new Renderer[0];
            zone.surfaceUnderside = surface;

            Debug.Log($"[God's Rhythm] The Drowned Choir lies at ({centre.x:0}, {centre.z:0}), {k.Tris} triangles; the spire top is at ({root.TransformPoint(new Vector3(UnderwaterSpire.x, 0f, UnderwaterSpire.y)).x:0}, {root.TransformPoint(new Vector3(UnderwaterSpire.x, 0f, UnderwaterSpire.y)).z:0}).");
        }

        // =====================================================================
        // Materials
        // =====================================================================

        private static UnderwaterKit UnderwaterMaterials(Mats m)
        {
            var k = new UnderwaterKit { M = m, Rng = new System.Random(8128) };

            k.Stone = Mats.Toon("UnderwaterTempleStone", Color.white, vertexColor: true);
            Mats.SetColor(k.Stone, "_ShadeColor", new Color(0.58f, 0.64f, 0.74f));
            Mats.SetColor(k.Stone, "_OutlineColor", new Color(0.05f, 0.11f, 0.12f));
            Mats.SetFloat(k.Stone, "_OutlineWidth", 1.0f);
            Mats.SetFloat(k.Stone, "_RimStrength", 0.12f);
            Mats.SetFloat(k.Stone, "_CavityAO", 0.5f);
            Mats.SetFloat(k.Stone, "_MossAmount", 0.3f);
            Mats.SetColor(k.Stone, "_MossColor", new Color(0.33f, 0.47f, 0.33f));
            Mats.SetFloat(k.Stone, "_MossThreshold", 0.72f);
            Mats.Paint(k.Stone, 0.1f, 0.7f);

            k.Sand = Mats.Toon("UnderwaterSand", Color.white, vertexColor: true, outline: false);
            Mats.SetColor(k.Sand, "_ShadeColor", new Color(0.62f, 0.66f, 0.76f));
            Mats.SetFloat(k.Sand, "_BandSoftness", 0.2f);
            Mats.SetFloat(k.Sand, "_RimStrength", 0f);
            Mats.SetFloat(k.Sand, "_SkyRim", 0f);
            Mats.SetFloat(k.Sand, "_Strokes", 0.1f);
            Mats.Paint(k.Sand, 0.08f, 0.3f);

            // Kelp and sea fans sway in the current (the toon wind, weighted by vertex alpha).
            k.Kelp = Mats.Toon("UnderwaterKelp", Color.white, vertexColor: true, outline: false);
            Mats.SetColor(k.Kelp, "_ShadeColor", new Color(0.55f, 0.62f, 0.6f));
            Mats.SetFloat(k.Kelp, "_BandSoftness", 0.2f);
            Mats.SetFloat(k.Kelp, "_AmbientStrength", 0.35f);
            Mats.SetFloat(k.Kelp, "_WindAmount", 1f);
            Mats.SetFloat(k.Kelp, "_WindSpeed", 0.55f);
            Mats.SetFloat(k.Kelp, "_Translucency", 0.5f);
            Mats.SetColor(k.Kelp, "_TranslucencyColor", new Color(0.7f, 0.9f, 0.3f));

            k.Coral = Mats.Toon("UnderwaterCoral", Color.white, vertexColor: true);
            Mats.SetColor(k.Coral, "_ShadeColor", new Color(0.6f, 0.58f, 0.78f));
            Mats.SetColor(k.Coral, "_OutlineColor", new Color(0.12f, 0.06f, 0.12f));
            Mats.SetFloat(k.Coral, "_OutlineWidth", 0.8f);
            Mats.SetFloat(k.Coral, "_RimStrength", 0.4f);
            Mats.SetColor(k.Coral, "_RimColor", new Color(0.8f, 1f, 1f));
            Mats.SetColor(k.Coral, "_EmissionColor", new Color(0.06f, 0.05f, 0.07f));

            // Additive glows: colour comes from the vertex colours.
            k.Glow = Mats.Make("UnderwaterGlow", "GodsRhythm/HelixGlow", "Universal Render Pipeline/Unlit", Color.white);
            Mats.SetFloat(k.Glow, "_Intensity", 1.5f);
            Mats.SetFloat(k.Glow, "_PulseAmount", 0.25f);
            Mats.SetFloat(k.Glow, "_PulseSpeed", 1.3f);
            Mats.SetFloat(k.Glow, "_PulseSpread", 0.6f);
            Mats.SetFloat(k.Glow, "_FresnelStrength", 0.6f);
            k.GlowSoft = Mats.Make("UnderwaterGlowSoft", "GodsRhythm/HelixGlow", "Universal Render Pipeline/Unlit", Color.white);
            Mats.SetFloat(k.GlowSoft, "_Intensity", 0.5f);
            Mats.SetFloat(k.GlowSoft, "_PulseAmount", 0.15f);
            Mats.SetFloat(k.GlowSoft, "_PulseSpeed", 2f);
            Mats.SetFloat(k.GlowSoft, "_FresnelStrength", 0f);

            k.Bronze = Mats.Toon("UnderwaterBellBronze", Color.white, vertexColor: true);
            Mats.SetColor(k.Bronze, "_ShadeColor", new Color(0.45f, 0.4f, 0.44f));
            Mats.SetColor(k.Bronze, "_OutlineColor", new Color(0.1f, 0.07f, 0.04f));
            Mats.SetColor(k.Bronze, "_SpecColor", new Color(1f, 0.85f, 0.6f));
            Mats.SetFloat(k.Bronze, "_SpecSize", 0.06f);
            Mats.SetFloat(k.Bronze, "_RimStrength", 0.4f);
            Mats.SetColor(k.Bronze, "_RimColor", new Color(1f, 0.85f, 0.6f));
            Mats.SetFloat(k.Bronze, "_Saturation", 1f); // the runtime copies start grey

            k.Jelly = Mats.Toon("UnderwaterSilenceJelly", Color.white, vertexColor: true, outline: false);
            Mats.SetColor(k.Jelly, "_ShadeColor", new Color(0.66f, 0.62f, 0.8f));
            Mats.SetFloat(k.Jelly, "_RimStrength", 0.8f);
            Mats.SetColor(k.Jelly, "_RimColor", new Color(0.8f, 0.75f, 1f));
            Mats.SetFloat(k.Jelly, "_WindAmount", 0.35f);
            Mats.SetFloat(k.Jelly, "_WindSpeed", 1.3f);
            Mats.SetColor(k.Jelly, "_EmissionColor", new Color(0.08f, 0.07f, 0.12f));

            k.Fish = Mats.Toon("UnderwaterFish", Color.white, vertexColor: true, outline: false);
            Mats.SetColor(k.Fish, "_ShadeColor", new Color(0.6f, 0.62f, 0.8f));
            Mats.SetColor(k.Fish, "_SpecColor", new Color(0.9f, 0.95f, 1f));
            Mats.SetFloat(k.Fish, "_SpecSize", 0.05f);
            Mats.SetFloat(k.Fish, "_RimStrength", 0.35f);

            k.Rays = Mats.Make("UnderwaterGodRays", "GodsRhythm/HelixGlow", "Universal Render Pipeline/Unlit", new Color(0.55f, 0.9f, 0.85f));
            Mats.SetFloat(k.Rays, "_Intensity", 0.35f);
            Mats.SetFloat(k.Rays, "_PulseAmount", 0.25f);
            Mats.SetFloat(k.Rays, "_PulseSpeed", 1.1f);
            Mats.SetFloat(k.Rays, "_PulseSpread", 0.15f);
            Mats.SetFloat(k.Rays, "_FresnelStrength", 0f);
            Mats.SetFloat(k.Rays, "_Cull", 0f);

            k.Caustic = Mats.Make("UnderwaterCaustics", "GodsRhythm/HelixGlow", "Universal Render Pipeline/Unlit", new Color(0.6f, 1f, 0.92f));
            Mats.SetFloat(k.Caustic, "_Intensity", 0.55f);
            Mats.SetFloat(k.Caustic, "_PulseAmount", 0.15f);
            Mats.SetFloat(k.Caustic, "_PulseSpeed", 0.8f);
            Mats.SetFloat(k.Caustic, "_FresnelStrength", 0f);

            // The sea surface seen from below: flat and bright ("FX" keeps BuildLighting from re-styling it).
            var aqua = new Color(0.42f, 0.78f, 0.82f);
            k.Surface = Mats.Toon("UnderwaterSurfaceFX", aqua, outline: false);
            Mats.SetColor(k.Surface, "_ShadeColor", aqua);
            Mats.SetFloat(k.Surface, "_AmbientStrength", 0.3f);
            Mats.SetFloat(k.Surface, "_RimStrength", 0f);
            Mats.SetFloat(k.Surface, "_SkyRim", 0f);
            Mats.SetFloat(k.Surface, "_ShadingStyle", 0f);
            Mats.SetColor(k.Surface, "_EmissionColor", new Color(0.18f, 0.42f, 0.46f));

            k.Bubble = Mats.Make("UnderwaterBubbleFX", "GodsRhythm/HelixGlow", "Universal Render Pipeline/Unlit", new Color(0.85f, 0.97f, 1f));
            Mats.SetFloat(k.Bubble, "_Intensity", 1.1f);
            Mats.SetFloat(k.Bubble, "_PulseAmount", 0f);
            Mats.SetFloat(k.Bubble, "_FresnelStrength", 0f);

            k.Heart = Mats.Toon("UnderwaterChoirHeart", Color.white, vertexColor: true);
            Mats.SetColor(k.Heart, "_ShadeColor", new Color(0.72f, 0.5f, 0.66f));
            Mats.SetColor(k.Heart, "_OutlineColor", new Color(0.3f, 0.04f, 0.08f));
            Mats.SetColor(k.Heart, "_SpecColor", new Color(1f, 0.95f, 0.95f));
            Mats.SetFloat(k.Heart, "_SpecSize", 0.07f);
            Mats.SetFloat(k.Heart, "_RimStrength", 0.35f);
            Mats.SetColor(k.Heart, "_EmissionColor", new Color(0.25f, 0.05f, 0.08f));
            return k;
        }

        // =====================================================================
        // Terrain
        // =====================================================================

        private static float UnderwaterSmooth(float a, float b, float x)
        {
            float t = Mathf.Clamp01((x - a) / (b - a));
            return t * t * (3f - 2f * t);
        }

        /// <summary>Seabed height (world y) at a point in the Choir's local XZ.</summary>
        private static float UnderwaterSeabed(float x, float z)
        {
            float r = Mathf.Sqrt(x * x + z * z);
            float h = Mathf.Lerp(UnderwaterFloor, -9f, UnderwaterSmooth(34f, 60f, r));
            h = Mathf.Lerp(h, -62f, UnderwaterSmooth(66f, 84f, r)); // past the rim the seamount falls away
            float tx = x - 8f, tz = z + 34f;
            h -= 7.5f * Mathf.Exp(-(tx * tx + tz * tz) / (2f * 8.5f * 8.5f)); // the deep trench behind the spire
            float n = (Mathf.PerlinNoise(x * 0.055f + 31.7f, z * 0.055f + 12.3f) - 0.5f) * 2.6f
                    + (Mathf.PerlinNoise(x * 0.19f + 5.1f, z * 0.19f + 77.9f) - 0.5f) * 0.7f;
            float crag = (Mathf.PerlinNoise(x * 0.09f + 50.3f, z * 0.09f + 9.1f) - 0.5f) * 6f
                         * UnderwaterSmooth(40f, 58f, r) * (1f - UnderwaterSmooth(66f, 76f, r));
            h += n + crag + Mathf.Sin(x * 1.1f + z * 0.35f + n * 3f) * 0.06f; // sand ripples
            return Mathf.Lerp(UnderwaterFloor - 0.25f, h, UnderwaterSmooth(17f, 23f, r)); // level under the temple
        }

        private static Vector3 UnderwaterSeabedNormal(float x, float z)
        {
            const float e = 0.5f;
            float hx = UnderwaterSeabed(x + e, z) - UnderwaterSeabed(x - e, z);
            float hz = UnderwaterSeabed(x, z + e) - UnderwaterSeabed(x, z - e);
            var n = new Vector3(-hx, 2f * e, -hz);
            return n.sqrMagnitude > 1e-10f ? n.normalized : Vector3.up;
        }

        private static Mesh UnderwaterSeabedMesh(UnderwaterKit k)
        {
            const float Half = 84f, Cell = 2f;
            int n = Mathf.RoundToInt(Half * 2f / Cell);
            int row = n + 1;
            var b = new B();
            for (int j = 0; j <= n; j++)
                for (int i = 0; i <= n; i++)
                {
                    float x = -Half + i * Cell, z = -Half + j * Cell;
                    float h = UnderwaterSeabed(x, z);
                    var nrm = UnderwaterSeabedNormal(x, z);
                    float n1 = Mathf.PerlinNoise(x * 0.08f + 3f, z * 0.08f + 9f);
                    float n2 = Mathf.PerlinNoise(x * 0.23f + 40f, z * 0.23f + 1f);
                    Color c = Color.Lerp(new Color(0.76f, 0.72f, 0.58f), new Color(0.88f, 0.83f, 0.67f), n1);
                    c = Color.Lerp(c, new Color(0.46f, 0.58f, 0.44f), UnderwaterSmooth(0.55f, 0.8f, n2) * 0.7f);
                    c = Color.Lerp(c, new Color(0.5f, 0.54f, 0.55f), UnderwaterSmooth(0.12f, 0.4f, 1f - nrm.y));
                    c.a = 0f;
                    b.Add(new Vector3(x, h, z), nrm, c);
                }
            for (int j = 0; j < n; j++)
                for (int i = 0; i < n; i++)
                {
                    int a = j * row + i;
                    b.Tri(a, a + row, a + 1);
                    b.Tri(a + 1, a + row, a + row + 1);
                }
            k.Tris += b.T.Count / 3;
            var mesh = b.ToMesh("UnderwaterSeabed");
            return SaveMesh(mesh, "UnderwaterSeabed");
        }

        /// <summary>The light lines on the sand around the temple and on the platform tiers (with UVs).</summary>
        private static Mesh UnderwaterCausticMesh()
        {
            var verts = new List<Vector3>();
            var norms = new List<Vector3>();
            var uvs = new List<Vector2>();
            var cols = new List<Color>();
            var tris = new List<int>();
            const float Half = 38f, Cell = 2f, Tile = 9f;
            int n = Mathf.RoundToInt(Half * 2f / Cell), row = n + 1;
            var col = new Color(1f, 1f, 1f, 1f);
            for (int j = 0; j <= n; j++)
                for (int i = 0; i <= n; i++)
                {
                    float x = -Half + i * Cell, z = -Half + j * Cell;
                    verts.Add(new Vector3(x, UnderwaterSeabed(x, z) + 0.08f, z));
                    norms.Add(UnderwaterSeabedNormal(x, z));
                    uvs.Add(new Vector2(x / Tile, z / Tile));
                    // fade out at the edges of the patch
                    float r = Mathf.Sqrt(x * x + z * z);
                    float a = 1f - UnderwaterSmooth(30f, 37f, r);
                    cols.Add(new Color(1f, 1f, 1f, a));
                }
            for (int j = 0; j < n; j++)
                for (int i = 0; i < n; i++)
                {
                    float cx = -Half + (i + 0.5f) * Cell, cz = -Half + (j + 0.5f) * Cell;
                    float r = Mathf.Sqrt(cx * cx + cz * cz);
                    if (r < UnderwaterR1 + 0.8f || r > 37.5f) continue;
                    int a = j * row + i;
                    tris.Add(a); tris.Add(a + row); tris.Add(a + 1);
                    tris.Add(a + 1); tris.Add(a + row); tris.Add(a + row + 1);
                }
            // Rings on the three tier tops (the sanctum floor too).
            void Ring(float r0, float r1, float y)
            {
                const int Sides = 48;
                int start = verts.Count;
                for (int s = 0; s <= Sides; s++)
                {
                    float an = s / (float)Sides * Mathf.PI * 2f;
                    foreach (float rr in new[] { r0, r1 })
                    {
                        float x = Mathf.Cos(an) * rr, z = Mathf.Sin(an) * rr;
                        verts.Add(new Vector3(x, y + 0.06f, z));
                        norms.Add(Vector3.up);
                        uvs.Add(new Vector2(x / Tile, z / Tile));
                        cols.Add(col);
                    }
                }
                for (int s = 0; s < Sides; s++)
                {
                    int i0 = start + s * 2, o0 = i0 + 1, i1 = i0 + 2, o1 = i0 + 3;
                    // Facing up: inner -> outer -> next (see the seabed winding).
                    tris.Add(i0); tris.Add(i1); tris.Add(o0);
                    tris.Add(o0); tris.Add(i1); tris.Add(o1);
                }
            }
            Ring(0.4f, UnderwaterR3 - 0.15f, UnderwaterT3);
            Ring(UnderwaterR3 + 0.1f, UnderwaterR2 - 0.15f, UnderwaterT2);
            Ring(UnderwaterR2 + 0.1f, UnderwaterR1 - 0.15f, UnderwaterT1);
            var mesh = new Mesh { name = "UnderwaterCaustics" };
            if (verts.Count > 65000) mesh.indexFormat = IndexFormat.UInt32;
            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
            mesh.SetUVs(0, uvs);
            mesh.SetColors(cols);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        // =====================================================================
        // Mesh helpers
        // =====================================================================

        /// <summary>
        /// Surface of revolution: profile points (radius, y) turned about local Y, then placed by m. Each profile
        /// segment gets its own ring (crisp edges along the profile, smooth around). A profile going up faces
        /// outwards; one going down faces inwards.
        /// </summary>
        private static void UnderwaterLathe(B b, Vector2[] prof, int sides, Matrix4x4 m, System.Func<Vector3, Color> col)
        {
            var nm = m.inverse.transpose;
            for (int s = 0; s < prof.Length - 1; s++)
            {
                Vector2 p0 = prof[s], p1 = prof[s + 1];
                Vector2 d = p1 - p0;
                if (d.sqrMagnitude < 1e-10f) continue;
                Vector2 n2 = new Vector2(d.y, -d.x).normalized;
                int start = b.V.Count;
                for (int i = 0; i <= sides; i++)
                {
                    float a = i / (float)sides * Mathf.PI * 2f;
                    float ca = Mathf.Cos(a), sa = Mathf.Sin(a);
                    Vector3 nw = nm.MultiplyVector(new Vector3(ca * n2.x, n2.y, sa * n2.x));
                    nw = nw.sqrMagnitude > 1e-12f ? nw.normalized : Vector3.up;
                    Vector3 q0 = m.MultiplyPoint3x4(new Vector3(ca * p0.x, p0.y, sa * p0.x));
                    Vector3 q1 = m.MultiplyPoint3x4(new Vector3(ca * p1.x, p1.y, sa * p1.x));
                    b.Add(q0, nw, col(q0));
                    b.Add(q1, nw, col(q1));
                }
                for (int i = 0; i < sides; i++)
                {
                    int a0 = start + i * 2, a1 = a0 + 1, b0 = a0 + 2, b1 = a0 + 3;
                    b.Tri(a0, a1, b0);
                    b.Tri(b0, a1, b1);
                }
            }
        }

        private static Vector2[] UnderwaterSphereProfile(float r, int steps)
        {
            var p = new Vector2[steps + 1];
            for (int i = 0; i <= steps; i++)
            {
                float a = i / (float)steps * Mathf.PI;
                p[i] = new Vector2(Mathf.Sin(a) * r, -Mathf.Cos(a) * r);
            }
            p[0].x = 0f; p[steps].x = 0f;
            return p;
        }

        private static void UnderwaterSphere(B b, Vector3 c, float r, int sides, Color col)
        {
            UnderwaterLathe(b, UnderwaterSphereProfile(r, Mathf.Max(3, sides / 2)), sides, Matrix4x4.TRS(c, Quaternion.identity, Vector3.one), _ => col);
        }

        /// <summary>A box (flat faces) coloured per corner by position.</summary>
        private static void UnderwaterBox(B b, Vector3 c, Vector3 size, Quaternion rot, System.Func<Vector3, Color> col)
        {
            Vector3 h = new Vector3(Mathf.Max(size.x, 0.01f), Mathf.Max(size.y, 0.01f), Mathf.Max(size.z, 0.01f)) * 0.5f;
            var p = new[]
            {
                new Vector3(-h.x, -h.y, -h.z), new Vector3(h.x, -h.y, -h.z), new Vector3(h.x, h.y, -h.z), new Vector3(-h.x, h.y, -h.z),
                new Vector3(-h.x, -h.y, h.z), new Vector3(h.x, -h.y, h.z), new Vector3(h.x, h.y, h.z), new Vector3(-h.x, h.y, h.z),
            };
            for (int i = 0; i < 8; i++) p[i] = c + rot * p[i];
            void Quad(int a, int bb, int cc, int d)
            {
                b.FlatTri(p[a], p[bb], p[cc], col(p[a]), col(p[bb]), col(p[cc]));
                b.FlatTri(p[a], p[cc], p[d], col(p[a]), col(p[cc]), col(p[d]));
            }
            Quad(0, 3, 2, 1); Quad(4, 5, 6, 7); Quad(0, 4, 7, 3); Quad(1, 2, 6, 5); Quad(3, 7, 6, 2); Quad(0, 1, 5, 4);
        }

        /// <summary>A two-sided ribbon along pts, width across side[i] (unit, roughly perpendicular to the path).</summary>
        private static void UnderwaterRibbon(B b, Vector3[] pts, Vector3[] side, float[] width, Color[] col)
        {
            int n = pts.Length;
            if (n < 2) return;
            var nrm = new Vector3[n];
            for (int i = 0; i < n; i++)
            {
                Vector3 t = pts[Mathf.Min(i + 1, n - 1)] - pts[Mathf.Max(i - 1, 0)];
                t = t.sqrMagnitude > 1e-10f ? t.normalized : Vector3.up;
                Vector3 nn = Vector3.Cross(t, side[i]);
                nrm[i] = nn.sqrMagnitude > 1e-8f ? nn.normalized : Vector3.forward;
            }
            int f = b.V.Count;
            for (int i = 0; i < n; i++)
            {
                b.Add(pts[i] - side[i] * width[i], nrm[i], col[i]);
                b.Add(pts[i] + side[i] * width[i], nrm[i], col[i]);
            }
            for (int i = 0; i < n - 1; i++)
            {
                int l0 = f + i * 2, r0 = l0 + 1, l1 = l0 + 2, r1 = l0 + 3;
                b.Tri(l0, l1, r0); b.Tri(r0, l1, r1);
            }
            int g = b.V.Count;
            for (int i = 0; i < n; i++)
            {
                b.Add(pts[i] - side[i] * width[i], -nrm[i], col[i]);
                b.Add(pts[i] + side[i] * width[i], -nrm[i], col[i]);
            }
            for (int i = 0; i < n - 1; i++)
            {
                int l0 = g + i * 2, r0 = l0 + 1, l1 = l0 + 2, r1 = l0 + 3;
                b.Tri(l0, r0, l1); b.Tri(r0, r1, l1);
            }
        }

        /// <summary>Pale temple stone: sun-bleached above the sea, weedy at the waterline, algae-streaked below.</summary>
        private static Color UnderwaterStoneCol(Vector3 p)
        {
            float n = Mathf.PerlinNoise(p.x * 0.35f + 13.1f, p.z * 0.35f + p.y * 0.21f + 4.7f);
            float n2 = Mathf.PerlinNoise(p.x * 0.9f + 2.3f, p.y * 0.9f + p.z * 0.4f + 8.1f);
            Color pale = new Color(0.87f, 0.85f, 0.77f);
            Color c;
            if (p.y > 0.25f) c = Color.Lerp(new Color(0.94f, 0.92f, 0.85f), pale, n * 0.5f);
            else if (p.y > -2.6f) c = Color.Lerp(new Color(0.42f, 0.56f, 0.36f), new Color(0.3f, 0.44f, 0.3f), n);
            else c = Color.Lerp(pale, new Color(0.5f, 0.64f, 0.56f), Mathf.Clamp01(n * 0.9f + n2 * 0.4f - 0.3f));
            c *= 0.9f + 0.14f * n2;
            c.a = 0f;
            return c;
        }

        private static Transform UnderwaterRender(string name, Transform parent, B b, Material mat, UnderwaterKit k, bool shadows, bool isStatic = true)
        {
            if (b.V.Count == 0) return null;
            k.Tris += b.T.Count / 3;
            var mesh = SaveMesh(b.ToMesh("Underwater " + name), "Underwater" + name.Replace(" ", ""));
            var t = MeshObj(name, parent, mesh, mat, Vector3.zero, Quaternion.identity, Vector3.one, isStatic: isStatic);
            var r = t.GetComponent<MeshRenderer>();
            r.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            return t;
        }

        /// <summary>A static, shadow-casting mesh with a matching mesh collider.</summary>
        private static Transform UnderwaterSolid(string name, Transform parent, B b, Material mat, UnderwaterKit k)
        {
            var t = UnderwaterRender(name, parent, b, mat, k, true);
            if (t != null) t.gameObject.AddComponent<MeshCollider>().sharedMesh = t.GetComponent<MeshFilter>().sharedMesh;
            return t;
        }

        // =====================================================================
        // Temple
        // =====================================================================

        private static void UnderwaterPlatform(UnderwaterKit k, B b)
        {
            System.Func<Vector3, Color> sc = UnderwaterStoneCol;
            float[] R = { UnderwaterR1, UnderwaterR2, UnderwaterR3 };
            float[] T = { UnderwaterT1, UnderwaterT2, UnderwaterT3 };
            for (int i = 0; i < 3; i++)
            {
                var prof = new[]
                {
                    new Vector2(R[i] + 0.1f, -37.6f), new Vector2(R[i], T[i] - 0.12f), new Vector2(R[i] - 0.12f, T[i]),
                    new Vector2(0f, T[i]),
                };
                UnderwaterLathe(b, prof, 48, Matrix4x4.identity, sc);
            }
            // The front stair (towards +z), six steps from the sand to the top tier, with cheek walls.
            float y0 = UnderwaterFloor - 0.2f;
            for (int i = 0; i < 6; i++)
            {
                float top = y0 + 0.35f * (i + 1);
                float zFront = 17.8f - i * 1.05f, zBack = 10.5f;
                float yb = -37.6f;
                UnderwaterBox(b, new Vector3(0f, (top + yb) * 0.5f, (zFront + zBack) * 0.5f), new Vector3(5f, top - yb, zFront - zBack), Quaternion.identity, sc);
            }
            foreach (float sx in new[] { -1f, 1f })
                UnderwaterBox(b, new Vector3(sx * 2.85f, (UnderwaterT3 + 0.45f - 37.6f) * 0.5f, 14.3f), new Vector3(0.7f, UnderwaterT3 + 0.45f + 37.6f, 7.2f),
                    Quaternion.Euler(-5f, 0f, 0f), sc);
            // Chipped edges: a few blocks broken off the tiers.
            for (int i = 0; i < 10; i++)
            {
                int tier = k.Rng.Next(3);
                float a = k.R(0f, Mathf.PI * 2f);
                if (Mathf.Abs(Mathf.DeltaAngle(a * Mathf.Rad2Deg, 90f)) < 25f) continue;
                Vector3 p = new Vector3(Mathf.Cos(a) * R[tier], T[tier] - 0.2f, Mathf.Sin(a) * R[tier]);
                UnderwaterBox(b, p, new Vector3(k.R(0.6f, 1.2f), k.R(0.35f, 0.6f), k.R(0.5f, 0.9f)), Quaternion.Euler(k.R(-8f, 8f), -a * Mathf.Rad2Deg + 90f, k.R(-8f, 8f)), sc);
            }
        }

        private static void UnderwaterColonnade(UnderwaterKit k, B b)
        {
            System.Func<Vector3, Color> sc = UnderwaterStoneCol;
            const int N = 14;
            const float Rc = 8.3f, Full = 7f;
            float baseY = UnderwaterT3;
            var tops = new List<Vector3>();
            var whole = new List<bool>();
            for (int i = 0; i < N; i++)
            {
                float deg = i / (float)N * 360f + 90f + 360f / N * 0.5f; // a gap straight in front of the door
                if (Mathf.Abs(Mathf.DeltaAngle(deg, 90f)) < 22f) { tops.Add(Vector3.zero); whole.Add(false); continue; }
                float a = deg * Mathf.Deg2Rad;
                Vector3 p = new Vector3(Mathf.Cos(a) * Rc, baseY, Mathf.Sin(a) * Rc);
                bool intact = k.Rng.NextDouble() < 0.62;
                float hs = intact ? Full : k.R(1.8f, 4.6f);
                var prof = intact
                    ? new[]
                    {
                        new Vector2(0.8f, -0.05f), new Vector2(0.8f, 0.35f), new Vector2(0.6f, 0.45f), new Vector2(0.5f, 0.6f),
                        new Vector2(0.46f, hs - 0.6f), new Vector2(0.56f, hs - 0.4f), new Vector2(0.82f, hs - 0.25f), new Vector2(0.82f, hs),
                        new Vector2(0f, hs),
                    }
                    : new[]
                    {
                        new Vector2(0.8f, -0.05f), new Vector2(0.8f, 0.35f), new Vector2(0.6f, 0.45f), new Vector2(0.5f, 0.6f),
                        new Vector2(0.47f, hs), new Vector2(0.2f, hs + 0.12f), new Vector2(0f, hs + 0.05f),
                    };
                var mtx = Matrix4x4.TRS(p, Quaternion.Euler(intact ? 0f : k.R(-4f, 4f), k.R(0f, 360f), intact ? 0f : k.R(-4f, 4f)), Vector3.one);
                UnderwaterLathe(b, prof, 14, mtx, sc);
                tops.Add(p + Vector3.up * Full);
                whole.Add(intact);
                if (!intact)
                {
                    // Its fallen drum lies beside it.
                    Vector3 outward = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                    Vector3 dp = p + outward * k.R(1.5f, 2.6f) + Vector3.up * 0.46f;
                    var drum = new[] { new Vector2(0f, -0.7f), new Vector2(0.46f, -0.7f), new Vector2(0.46f, 0.7f), new Vector2(0f, 0.7f) };
                    UnderwaterLathe(b, drum, 12, Matrix4x4.TRS(dp, Quaternion.Euler(0f, k.R(0f, 360f), 90f), Vector3.one), sc);
                }
            }
            // Arches over neighbouring whole columns.
            for (int i = 0; i < N; i++)
            {
                int j = (i + 1) % N;
                if (!whole[i] || !whole[j]) continue;
                Vector3 p1 = tops[i], p2 = tops[j];
                Vector3 mid = (p1 + p2) * 0.5f;
                Vector3 along = p2 - p1;
                float half = along.magnitude * 0.5f;
                if (half < 0.5f) continue;
                along /= half * 2f;
                const int Seg = 8;
                Vector3 prev = p1;
                for (int s = 1; s <= Seg; s++)
                {
                    float th = s / (float)Seg * Mathf.PI;
                    Vector3 q = mid - along * (Mathf.Cos(th) * half) + Vector3.up * (Mathf.Sin(th) * half * 0.8f);
                    Vector3 d = q - prev;
                    Vector3 c = (q + prev) * 0.5f;
                    Vector3 radial = c - mid;
                    if (d.sqrMagnitude > 1e-6f && radial.sqrMagnitude > 1e-6f)
                    {
                        var rot = Quaternion.LookRotation(d.normalized, radial.normalized);
                        UnderwaterBox(b, c + Vector3.up * 0.2f, new Vector3(0.55f, 0.5f, d.magnitude + 0.08f), rot, sc);
                    }
                    prev = q;
                }
            }
        }

        private static void UnderwaterSanctum(UnderwaterKit k, B b)
        {
            System.Func<Vector3, Color> sc = UnderwaterStoneCol;
            float y0 = UnderwaterT3;
            const int N = 22;
            const float Rw = 4.72f, Thick = 0.66f, H = 6f, DoorTop = 3.5f;
            for (int i = 0; i < N; i++)
            {
                float deg = (i + 0.5f) / N * 360f;
                float a = deg * Mathf.Deg2Rad;
                Vector3 radial = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                var rot = Quaternion.LookRotation(radial);
                float w = 2f * Mathf.PI * Rw / N * 1.06f;
                bool door = Mathf.Abs(Mathf.DeltaAngle(deg, 90f)) < 20f;
                float yb = door ? y0 + DoorTop : y0 - 0.1f;
                float h = y0 + H - yb;
                UnderwaterBox(b, radial * Rw + Vector3.up * (yb + h * 0.5f), new Vector3(w, h, Thick), rot, sc);
            }
            // A round door frame (a raised ring) around the doorway on the outside.
            const int Fr = 16;
            Vector3 dc = new Vector3(0f, y0 + 1.7f, Rw + Thick * 0.5f + 0.05f);
            for (int s = 0; s < Fr; s++)
            {
                float a0 = s / (float)Fr * Mathf.PI * 2f, a1 = (s + 1) / (float)Fr * Mathf.PI * 2f;
                Vector3 q0 = dc + new Vector3(Mathf.Cos(a0), Mathf.Sin(a0), 0f) * 1.95f;
                Vector3 q1 = dc + new Vector3(Mathf.Cos(a1), Mathf.Sin(a1), 0f) * 1.95f;
                if (q0.y < y0 && q1.y < y0) continue;
                Vector3 d = q1 - q0;
                Vector3 c = (q0 + q1) * 0.5f;
                UnderwaterBox(b, c, new Vector3(0.45f, 0.45f, d.magnitude + 0.05f), Quaternion.LookRotation(d.normalized, Vector3.forward), sc);
            }
            // Cornice and dome (with an oculus), inside and out.
            UnderwaterLathe(b, new[] { new Vector2(5.3f, y0 + H - 0.2f), new Vector2(5.3f, y0 + H + 0.2f), new Vector2(4.4f, y0 + H + 0.2f) }, 40, Matrix4x4.identity, sc);
            const int DS = 9;
            var outer = new List<Vector2>();
            float thMax = Mathf.Acos(0.95f / 5.1f);
            for (int i = 0; i <= DS; i++)
            {
                float th = i / (float)DS * thMax;
                outer.Add(new Vector2(5.1f * Mathf.Cos(th), y0 + H + 0.2f + 4f * Mathf.Sin(th)));
            }
            float topY = outer[outer.Count - 1].y;
            outer.Add(new Vector2(0.75f, topY - 0.05f));
            float thIn = Mathf.Acos(0.75f / 4.4f);
            for (int i = DS; i >= 0; i--)
            {
                float th = i / (float)DS * thIn;
                // (the inner shell starts at the wall top, so no slit shows between wall and dome from inside)
                outer.Add(new Vector2(4.4f * Mathf.Cos(th), y0 + H + (topY - 0.4f - (y0 + H)) * Mathf.Sin(th) / Mathf.Sin(thIn)));
            }
            UnderwaterLathe(b, outer.ToArray(), 40, Matrix4x4.identity, sc);
            // The treasure's pedestal.
            UnderwaterLathe(b, new[]
            {
                new Vector2(0.75f, y0 - 0.05f), new Vector2(0.75f, y0 + 0.2f), new Vector2(0.42f, y0 + 0.35f), new Vector2(0.36f, y0 + 0.95f),
                new Vector2(0.62f, y0 + 1.05f), new Vector2(0.62f, y0 + 1.2f), new Vector2(0f, y0 + 1.2f),
            }, 16, Matrix4x4.identity, sc);
        }

        /// <summary>Stone singers on the middle tier: robed figures with raised arms and open mouths, some broken.</summary>
        private static void UnderwaterSingers(UnderwaterKit k, B b)
        {
            float[] angles = { 35f, 145f, 200f, 245f, 295f, 340f };
            for (int i = 0; i < angles.Length; i++)
            {
                float a = angles[i] * Mathf.Deg2Rad;
                Vector3 outward = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                Vector3 p = outward * 12.25f + Vector3.up * UnderwaterT2;
                float yaw = Mathf.Atan2(outward.x, outward.z) * Mathf.Rad2Deg + k.R(-12f, 12f);
                int variant = i == 1 ? 1 : i == 4 ? 2 : 0; // 1: head fallen, 2: an arm lost
                UnderwaterSinger(k, b, Matrix4x4.TRS(p, Quaternion.Euler(0f, yaw, 0f), Vector3.one * k.R(1.05f, 1.2f)), variant);
            }
            // One more lies toppled beside the front stair.
            UnderwaterSinger(k, b, Matrix4x4.TRS(new Vector3(-5.2f, UnderwaterFloor + 0.35f, 18.5f), Quaternion.Euler(-84f, 140f, 0f), Vector3.one * 1.1f), 0);
        }

        private static void UnderwaterSinger(UnderwaterKit k, B b, Matrix4x4 m, int variant)
        {
            System.Func<Vector3, Color> sc = UnderwaterStoneCol;
            Color dark = new Color(0.1f, 0.12f, 0.13f, 0f);
            System.Func<Vector3, Color> dk = _ => dark;
            // Pedestal and robe.
            UnderwaterBox(b, m.MultiplyPoint3x4(new Vector3(0f, 0.25f, 0f)), new Vector3(1.3f, 0.5f, 1.3f) * m.lossyScale.x, m.rotation, sc);
            UnderwaterLathe(b, new[]
            {
                new Vector2(0.7f, 0.5f), new Vector2(0.62f, 1.0f), new Vector2(0.5f, 1.8f), new Vector2(0.42f, 2.3f),
                new Vector2(0.3f, 2.5f), new Vector2(0.12f, 2.6f), new Vector2(0f, 2.62f),
            }, 14, m, sc);
            // Head, its open singing mouth and closed eyes.
            if (variant != 1)
            {
                var head = m * Matrix4x4.TRS(new Vector3(0f, 2.9f, 0f), Quaternion.identity, new Vector3(1f, 1.12f, 1f));
                UnderwaterLathe(b, UnderwaterSphereProfile(0.27f, 6), 10, head, sc);
                UnderwaterLathe(b, UnderwaterSphereProfile(0.15f, 4), 8, m * Matrix4x4.Translate(new Vector3(0f, 3.05f, -0.17f)), sc); // a bun
                var disc = new[] { new Vector2(0.08f, 0f), new Vector2(0f, 0.012f) };
                UnderwaterLathe(b, disc, 10, m * Matrix4x4.TRS(new Vector3(0f, 2.8f, 0.262f), Quaternion.Euler(90f, 0f, 0f), new Vector3(1f, 1f, 1.4f)), dk);
                foreach (float sx in new[] { -1f, 1f })
                    UnderwaterLathe(b, new[] { new Vector2(0.05f, 0f), new Vector2(0f, 0.008f) }, 8,
                        m * Matrix4x4.TRS(new Vector3(sx * 0.1f, 2.97f, 0.248f), Quaternion.Euler(90f, 0f, 0f), new Vector3(1f, 1f, 0.3f)), dk);
            }
            else
            {
                // The head lies in the sand-silt at the statue's feet.
                UnderwaterLathe(b, UnderwaterSphereProfile(0.29f, 6), 10, m * Matrix4x4.TRS(new Vector3(0.9f, 0.1f, 0.7f), Quaternion.Euler(70f, 30f, 0f), Vector3.one), sc);
            }
            // Arms raised to the surface.
            foreach (float sx in new[] { -1f, 1f })
            {
                if (variant == 2 && sx > 0f) continue;
                Vector3 shoulder = new Vector3(sx * 0.38f, 2.3f, 0.05f);
                Vector3 dir = new Vector3(sx * 0.55f, 0.8f, 0.3f).normalized;
                Vector3 c = shoulder + dir * 0.45f;
                var rot = Quaternion.FromToRotation(Vector3.up, dir);
                UnderwaterBox(b, m.MultiplyPoint3x4(c), new Vector3(0.18f, 0.9f, 0.18f) * m.lossyScale.x, m.rotation * rot, sc);
                UnderwaterLathe(b, UnderwaterSphereProfile(0.11f, 4), 8, m * Matrix4x4.Translate(shoulder + dir * 0.95f), sc);
            }
            k.Tris += 0;
        }

        private static void UnderwaterDebris(UnderwaterKit k, B b)
        {
            System.Func<Vector3, Color> sc = UnderwaterStoneCol;
            for (int i = 0; i < 24; i++)
            {
                float a = k.R(0f, Mathf.PI * 2f), r = k.R(16.8f, 30f);
                if (Mathf.Abs(Mathf.DeltaAngle(a * Mathf.Rad2Deg, 90f)) < 14f && r < 20f) continue; // keep the stair clear
                float x = Mathf.Cos(a) * r, z = Mathf.Sin(a) * r;
                Vector3 size = new Vector3(k.R(0.6f, 1.5f), k.R(0.4f, 0.9f), k.R(0.6f, 1.3f));
                Vector3 p = new Vector3(x, UnderwaterSeabed(x, z) + size.y * 0.3f, z);
                UnderwaterBox(b, p, size, Quaternion.Euler(k.R(-15f, 15f), k.R(0f, 360f), k.R(-15f, 15f)), sc);
            }
            var drum = new[] { new Vector2(0f, -0.65f), new Vector2(0.46f, -0.65f), new Vector2(0.46f, 0.65f), new Vector2(0f, 0.65f) };
            for (int i = 0; i < 6; i++)
            {
                float a = k.R(0f, Mathf.PI * 2f), r = k.R(17f, 26f);
                float x = Mathf.Cos(a) * r, z = Mathf.Sin(a) * r;
                Vector3 p = new Vector3(x, UnderwaterSeabed(x, z) + 0.3f, z);
                UnderwaterLathe(b, drum, 12, Matrix4x4.TRS(p, Quaternion.Euler(k.R(-10f, 10f), k.R(0f, 360f), 90f), Vector3.one), sc);
            }
        }

        // =====================================================================
        // The Choir Spire (always on: the boat can land Asa on it)
        // =====================================================================

        private static void UnderwaterChoirSpire(UnderwaterKit k, Transform root)
        {
            System.Func<Vector3, Color> sc = UnderwaterStoneCol;
            var b = new B();
            Vector3 c = new Vector3(UnderwaterSpire.x, 0f, UnderwaterSpire.y);
            float top = UnderwaterSpireTop;
            // Base plinth and the shaft, in stacked sections so the colour bands (algae below, weed at the
            // waterline, bleached above) land on vertices.
            UnderwaterBox(b, c + Vector3.up * -36.6f, new Vector3(7.6f, 2.4f, 7.6f), Quaternion.identity, sc);
            float[] cuts = { -37.5f, -26f, -15f, -6f, -2.8f, -1.2f, 0.25f, top - 0.6f };
            for (int i = 0; i < cuts.Length - 1; i++)
            {
                float y0 = cuts[i], y1 = cuts[i + 1];
                UnderwaterBox(b, c + Vector3.up * ((y0 + y1) * 0.5f), new Vector3(5.6f, y1 - y0 + 0.01f, 5.6f), Quaternion.identity, sc);
            }
            // Bands and window recesses.
            foreach (float y in new[] { -30f, -22f, -14f, -6.5f })
                UnderwaterBox(b, c + Vector3.up * y, new Vector3(6.1f, 0.5f, 6.1f), Quaternion.identity, sc);
            System.Func<Vector3, Color> dark = _ => new Color(0.12f, 0.16f, 0.17f, 0f);
            foreach (float y in new[] { -26f, -18f, -10f })
                for (int f = 0; f < 4; f++)
                {
                    var rot = Quaternion.Euler(0f, f * 90f, 0f);
                    UnderwaterBox(b, c + Vector3.up * y + rot * new Vector3(0f, 0f, 2.82f), new Vector3(0.9f, 2.2f, 0.08f), rot, dark);
                }
            // The belfry deck, its low parapet (open towards the temple) and the empty bell frame.
            UnderwaterBox(b, c + Vector3.up * (top - 0.3f), new Vector3(7.2f, 0.6f, 7.2f), Quaternion.identity, sc);
            UnderwaterBox(b, c + new Vector3(-3.4f, top + 0.27f, 0f), new Vector3(0.4f, 0.55f, 7.2f), Quaternion.identity, sc);
            UnderwaterBox(b, c + new Vector3(3.4f, top + 0.27f, 0f), new Vector3(0.4f, 0.55f, 7.2f), Quaternion.identity, sc);
            UnderwaterBox(b, c + new Vector3(0f, top + 0.27f, -3.4f), new Vector3(6.4f, 0.55f, 0.4f), Quaternion.identity, sc);
            foreach (float sx in new[] { -1f, 1f })
                foreach (float sz in new[] { -1f, 1f })
                    UnderwaterBox(b, c + new Vector3(sx * 3.3f, top + 1.3f, sz * 3.3f), new Vector3(0.55f, 2.6f, 0.55f), Quaternion.identity, sc);
            foreach (float sx in new[] { -1f, 1f })
                UnderwaterBox(b, c + new Vector3(sx * 3.3f, top + 2.8f, 0f), new Vector3(0.5f, 0.45f, 7.2f), Quaternion.identity, sc);
            UnderwaterBox(b, c + new Vector3(0f, top + 2.8f, 0f), new Vector3(6.6f, 0.4f, 0.45f), Quaternion.identity, sc);
            UnderwaterBox(b, c + new Vector3(0f, top + 2.35f, 0f), new Vector3(0.9f, 0.5f, 0.5f), Quaternion.Euler(0f, 0f, 14f), sc); // the broken yoke
            // Steps down the front into the sea (towards the temple and home).
            for (int i = 0; i < 12; i++)
            {
                float st = top - 0.3f * (i + 1);
                float z0 = c.z + 3.6f + 0.5f * i, z1 = z0 + 0.5f;
                const float yb = -4.6f;
                UnderwaterBox(b, new Vector3(c.x, (st + yb) * 0.5f, (z0 + z1) * 0.5f), new Vector3(3.2f, st - yb, 0.52f), Quaternion.identity, sc);
            }
            var spire = new GameObject("Choir Spire").transform;
            spire.SetParent(root, false);
            UnderwaterSolid("Spire", spire, b, k.Stone, k);
        }

        // =====================================================================
        // Bells, door, treasure, surface
        // =====================================================================

        private static void UnderwaterBells(UnderwaterKit k, Transform root)
        {
            var group = new GameObject("Drowned Bells").transform;
            group.SetParent(root, false);
            var spots = new[] { new Vector2(-25f, 9f), new Vector2(23f, 13f), new Vector2(8f, -34f) };
            string[] ids = { "kelp", "coral", "trench" };
            float[] pitch = { 293.7f, 246.9f, 196f };
            float[] scale = { 1f, 1.15f, 1.3f };
            Color[] glow = { new Color(0.45f, 0.95f, 0.6f), new Color(1f, 0.62f, 0.55f), new Color(0.45f, 0.72f, 1f) };
            for (int i = 0; i < spots.Length; i++)
            {
                Vector2 s = spots[i];
                float g = UnderwaterSeabed(s.x, s.y);
                var shrine = new GameObject("Drowned Bell (" + ids[i] + ")").transform;
                shrine.SetParent(group, false);
                shrine.localPosition = new Vector3(s.x, g, s.y);
                Vector3 toC = new Vector3(-s.x, 0f, -s.y);
                shrine.localRotation = Quaternion.LookRotation(toC.sqrMagnitude > 0.01f ? toC.normalized : Vector3.forward);
                float sc = scale[i];

                // Piers, lintel and cap (local to the shrine; colours by world-ish height via the root frame).
                var b = new B();
                float yOff = g;
                System.Func<Vector3, Color> col = p => UnderwaterStoneCol(p + Vector3.up * yOff);
                float span = 2.1f * sc, high = 4.5f * sc;
                foreach (float sx in new[] { -1f, 1f })
                {
                    UnderwaterBox(b, new Vector3(sx * span, (high - 0.7f) * 0.5f, 0f), new Vector3(0.7f, high + 0.7f, 0.7f), Quaternion.identity, col);
                    UnderwaterBox(b, new Vector3(sx * span, 0.05f, 0f), new Vector3(1.1f, 0.5f, 1.1f), Quaternion.Euler(0f, 8f * sx, 0f), col);
                }
                UnderwaterBox(b, new Vector3(0f, high + 0.25f, 0f), new Vector3(span * 2f + 1.1f, 0.6f, 0.95f), Quaternion.identity, col);
                UnderwaterBox(b, new Vector3(0f, high + 0.68f, 0f), new Vector3(span * 2f + 1.5f, 0.26f, 1.4f), Quaternion.identity, col);
                k.Tris += b.T.Count / 3;
                var frameMesh = SaveMesh(b.ToMesh("Underwater Bell Shrine"), "UnderwaterBellShrine");
                var frame = MeshObj("Shrine", shrine, frameMesh, k.Stone, Vector3.zero, Quaternion.identity, Vector3.one);
                frame.gameObject.AddComponent<MeshCollider>().sharedMesh = frameMesh;

                // A sand mound where the bell lies.
                var mound = PM.Blob(k.R(0f, 50f), new Color(0.86f, 0.81f, 0.65f, 0f), new Color(0.7f, 0.66f, 0.52f, 0f), 0.15f, 1);
                var mb = new B();
                mb.Append(mound, Matrix4x4.TRS(new Vector3(0f, -0.2f, 0f), Quaternion.identity, new Vector3(1.9f * sc, 0.45f, 1.7f * sc)), Color.white);
                var moundMesh = SaveMesh(mb.ToMesh("Underwater Bell Mound"), "UnderwaterBellMound");
                MeshObj("Sand Mound", shrine, moundMesh, k.Sand, Vector3.zero, Quaternion.identity, Vector3.one);

                // The bell: modelled with its lip at the origin; it starts sunk and tilted in the sand.
                var bellMesh = UnderwaterBellMesh(k, sc);
                var bell = MeshObj("Bell", shrine, bellMesh, k.Bronze, new Vector3(0.3f, -0.45f * sc, 0.2f), Quaternion.Euler(16f, 25f, -11f), Vector3.one, isStatic: false);
                float hangLip = high - 2.05f * sc;
                var halo = new B();
                UnderwaterSphere(halo, Vector3.zero, 1.7f * sc, 16, glow[i] * 0.8f);
                var haloMesh = SaveMesh(halo.ToMesh("Underwater Bell Halo"), "UnderwaterBellHalo");
                var haloT = MeshObj("Halo", bell, haloMesh, k.GlowSoft, new Vector3(0f, 1f * sc, 0f), Quaternion.identity, Vector3.one, isStatic: false);
                haloT.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;

                var lightGo = new GameObject("Bell Light");
                lightGo.transform.SetParent(shrine, false);
                lightGo.transform.localPosition = new Vector3(0f, hangLip + 0.6f, 1.2f);
                var light = lightGo.AddComponent<Light>();
                light.type = LightType.Point;
                light.color = glow[i];
                light.range = 10f;
                light.intensity = 0f;
                light.shadows = LightShadows.None;

                var db = shrine.gameObject.AddComponent<DrownedBell>();
                db.bellId = ids[i];
                db.pitchHz = pitch[i];
                db.glowColour = glow[i];
                db.ringRadius = 6.5f;
                db.bell = bell;
                db.riseOffset = new Vector3(-0.3f, hangLip + 0.45f * sc, -0.2f);
                db.tinted = new Renderer[] { bell.GetComponent<MeshRenderer>() };
                db.halo = haloT;
                db.bellLight = light;
                db.lightIntensity = 2.2f;
            }
        }

        private static Mesh UnderwaterBellMesh(UnderwaterKit k, float s)
        {
            var b = new B();
            float seed = k.R(0f, 50f);
            System.Func<Vector3, Color> col = p =>
            {
                float n = Mathf.PerlinNoise(p.x * 2.1f + seed, p.y * 2.1f + p.z * 1.3f + seed * 0.7f);
                Color bronze = Color.Lerp(new Color(0.72f, 0.48f, 0.22f), new Color(0.86f, 0.62f, 0.3f), Mathf.PerlinNoise(p.y * 1.7f + seed, 3.1f));
                float yy = p.y / s;
                if (Mathf.Abs(yy - 0.25f) < 0.06f || Mathf.Abs(yy - 1.45f) < 0.05f) bronze = new Color(0.95f, 0.75f, 0.4f); // raised bands
                Color c = Color.Lerp(bronze, new Color(0.32f, 0.6f, 0.5f), UnderwaterSmooth(0.45f, 0.75f, n) * 0.85f); // verdigris
                c.a = 0f;
                return c;
            };
            var prof = new[]
            {
                new Vector2(0f, 1.72f), new Vector2(0.42f, 1.62f), new Vector2(0.5f, 1.3f), new Vector2(0.56f, 0.9f),
                new Vector2(0.68f, 0.5f), new Vector2(0.86f, 0.18f), new Vector2(0.92f, 0.02f),
                new Vector2(1f, 0f), new Vector2(1.02f, 0.08f), new Vector2(0.95f, 0.2f), new Vector2(0.78f, 0.5f),
                new Vector2(0.66f, 0.9f), new Vector2(0.6f, 1.3f), new Vector2(0.58f, 1.6f), new Vector2(0.5f, 1.78f),
                new Vector2(0.3f, 1.88f), new Vector2(0f, 1.9f),
            };
            for (int i = 0; i < prof.Length; i++) prof[i] *= s;
            UnderwaterLathe(b, prof, 20, Matrix4x4.identity, col);
            // Crown: a knob and a hanging bar.
            UnderwaterLathe(b, UnderwaterSphereProfile(0.16f * s, 4), 10, Matrix4x4.Translate(new Vector3(0f, 1.95f * s, 0f)), col);
            UnderwaterBox(b, new Vector3(0f, 2.05f * s, 0f), new Vector3(0.6f, 0.16f, 0.16f) * s, Quaternion.identity, col);
            k.Tris += b.T.Count / 3;
            return SaveMesh(b.ToMesh("Underwater Drowned Bell"), "UnderwaterDrownedBell");
        }

        private static Transform UnderwaterDoor(UnderwaterKit k, Transform root)
        {
            var b = new B();
            System.Func<Vector3, Color> col = p => UnderwaterStoneCol(p + new Vector3(0f, UnderwaterT3 + 1.7f, 4.75f)) * 0.95f;
            var prof = new[]
            {
                new Vector2(0f, -0.22f), new Vector2(1.55f, -0.22f), new Vector2(1.62f, -0.12f), new Vector2(1.62f, 0.12f),
                new Vector2(1.55f, 0.22f), new Vector2(1.2f, 0.22f), new Vector2(1.15f, 0.3f), new Vector2(1.0f, 0.3f),
                new Vector2(0.95f, 0.22f), new Vector2(0f, 0.22f),
            };
            // Lathe Y becomes the door's facing (+z, out of the sanctum).
            UnderwaterLathe(b, prof, 32, Matrix4x4.Rotate(Quaternion.Euler(90f, 0f, 0f)), col);
            k.Tris += b.T.Count / 3;
            var mesh = SaveMesh(b.ToMesh("Underwater Sanctum Door"), "UnderwaterSanctumDoor");
            var door = MeshObj("Sanctum Door", root, mesh, k.Stone, new Vector3(0f, UnderwaterT3 + 1.7f, 4.75f), Quaternion.identity, Vector3.one, isStatic: false);
            var bc = door.gameObject.AddComponent<BoxCollider>();
            bc.size = new Vector3(3.2f, 3.2f, 0.5f);

            // A carved double helix glowing faintly across its face.
            var g = new B();
            const int Seg = 18;
            var warm = new Color(1f, 0.8f, 0.45f, 1f);
            for (int strand = 0; strand < 2; strand++)
            {
                var pts = new Vector3[Seg + 1];
                var sides = new Vector3[Seg + 1];
                var w = new float[Seg + 1];
                var cc = new Color[Seg + 1];
                for (int i = 0; i <= Seg; i++)
                {
                    float u = i / (float)Seg;
                    float x = Mathf.Lerp(-1.05f, 1.05f, u);
                    float y = 0.42f * Mathf.Sin(u * Mathf.PI * 3f + strand * Mathf.PI);
                    pts[i] = new Vector3(x, y, 0.235f);
                    sides[i] = Vector3.up;
                    w[i] = 0.045f;
                    cc[i] = warm;
                }
                UnderwaterRibbon(g, pts, sides, w, cc);
            }
            for (int i = 1; i < 6; i++)
            {
                float u = i / 6f;
                float x = Mathf.Lerp(-1.05f, 1.05f, u);
                float y = 0.42f * Mathf.Sin(u * Mathf.PI * 3f);
                UnderwaterRibbon(g, new[] { new Vector3(x, y, 0.235f), new Vector3(x, -y, 0.235f) }, new[] { Vector3.right, Vector3.right },
                    new[] { 0.025f, 0.025f }, new[] { warm * 0.7f, warm * 0.7f });
            }
            k.Tris += g.T.Count / 3;
            var gm = SaveMesh(g.ToMesh("Underwater Door Helix"), "UnderwaterDoorHelix");
            var gt = MeshObj("Helix Carving", door, gm, k.Glow, Vector3.zero, Quaternion.identity, Vector3.one, isStatic: false);
            gt.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            return door;
        }

        private static Transform UnderwaterReward(UnderwaterKit k, Transform root, out Light light)
        {
            var reward = new GameObject("The Choir's Heart").transform;
            reward.SetParent(root, false);
            reward.localPosition = new Vector3(0f, UnderwaterT3 + 2.05f, 0f);
            var heart = SaveMesh(BuildHeartMesh(), "UnderwaterChoirHeart");
            MeshObj("Heart", reward, heart, k.Heart, Vector3.zero, Quaternion.identity, Vector3.one * 0.42f, isStatic: false);
            var halo = new B();
            UnderwaterSphere(halo, Vector3.zero, 1.1f, 16, new Color(0.9f, 0.35f, 0.4f));
            var hm = SaveMesh(halo.ToMesh("Underwater Heart Halo"), "UnderwaterHeartHalo");
            var ht = MeshObj("Halo", reward, hm, k.GlowSoft, Vector3.zero, Quaternion.identity, Vector3.one, isStatic: false);
            ht.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;

            var lightGo = new GameObject("Treasure Light");
            lightGo.transform.SetParent(root, false);
            lightGo.transform.localPosition = new Vector3(0f, UnderwaterT3 + 3.2f, 0.8f);
            light = lightGo.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = new Color(1f, 0.75f, 0.6f);
            light.range = 12f;
            light.intensity = 0f;
            light.shadows = LightShadows.None;
            return reward;
        }

        private static Transform UnderwaterSurfacePlane(UnderwaterKit k, Transform root)
        {
            const float H = 400f;
            var b = new B();
            var c = new Color(1f, 1f, 1f, 0f);
            int p00 = b.Add(new Vector3(-H, 0f, -H), Vector3.down, c);
            int p10 = b.Add(new Vector3(H, 0f, -H), Vector3.down, c);
            int p01 = b.Add(new Vector3(-H, 0f, H), Vector3.down, c);
            int p11 = b.Add(new Vector3(H, 0f, H), Vector3.down, c);
            b.Tri(p00, p10, p01);
            b.Tri(p10, p11, p01);
            var mesh = SaveMesh(b.ToMesh("Underwater Surface From Below"), "UnderwaterSurface");
            var t = MeshObj("Sea Surface (from below)", root, mesh, k.Surface, new Vector3(0f, -0.15f, 0f), Quaternion.identity, Vector3.one, isStatic: false);
            var r = t.GetComponent<MeshRenderer>();
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            return t;
        }

        // =====================================================================
        // Nature
        // =====================================================================

        private static void UnderwaterRocks(UnderwaterKit k, B rocks)
        {
            for (int i = 0; i < 44; i++)
            {
                bool rim = i >= 30;
                float a = k.R(0f, Mathf.PI * 2f), r = rim ? k.R(50f, 62f) : k.R(18f, 52f);
                float x = Mathf.Cos(a) * r, z = Mathf.Sin(a) * r;
                if (Mathf.Abs(x) < 4.5f && z < -15f && z > -23f) continue; // the spire
                float s = rim ? k.R(2.5f, 5f) : k.R(0.6f, 2.2f);
                var rock = PM.Rock(k.R(0f, 100f), new Color(0.62f, 0.66f, 0.6f), new Color(0.36f, 0.42f, 0.44f), 0.32f);
                Vector3 p = new Vector3(x, UnderwaterSeabed(x, z) + s * 0.15f, z);
                rocks.Append(rock, Matrix4x4.TRS(p, Quaternion.Euler(k.R(-8f, 8f), k.R(0f, 360f), k.R(-8f, 8f)), new Vector3(s * k.R(0.9f, 1.4f), s * k.R(0.7f, 1.1f), s)), Color.white);
            }
        }

        private static Vector2[] UnderwaterVentSpots() => new[]
        {
            new Vector2(-17f, 21f), new Vector2(25f, -2f), new Vector2(-3f, -38f), new Vector2(-31f, -3f), new Vector2(12f, 31f),
        };

        private static void UnderwaterVentRocks(UnderwaterKit k, B rocks, B glow, Vector2 v)
        {
            float g = UnderwaterSeabed(v.x, v.y);
            for (int i = 0; i < 7; i++)
            {
                float a = i / 7f * Mathf.PI * 2f + k.R(-0.2f, 0.2f);
                float s = k.R(0.4f, 0.75f);
                Vector3 p = new Vector3(v.x + Mathf.Cos(a) * 0.95f, g + s * 0.2f, v.y + Mathf.Sin(a) * 0.95f);
                var rock = PM.Rock(k.R(0f, 100f), new Color(0.5f, 0.5f, 0.5f), new Color(0.26f, 0.28f, 0.3f), 0.35f);
                rocks.Append(rock, Matrix4x4.TRS(p, Quaternion.Euler(0f, k.R(0f, 360f), 0f), Vector3.one * s), Color.white);
            }
            // A dark vent mouth with a faint aqua glow in it.
            UnderwaterLathe(rocks, new[] { new Vector2(0.75f, g + 0.02f), new Vector2(0f, g + 0.06f) }, 12, Matrix4x4.Translate(new Vector3(v.x, 0f, v.y)),
                _ => new Color(0.1f, 0.12f, 0.13f, 0f));
            UnderwaterLathe(glow, new[] { new Vector2(0.5f, g + 0.09f), new Vector2(0f, g + 0.1f) }, 12, Matrix4x4.Translate(new Vector3(v.x, 0f, v.y)),
                _ => new Color(0.35f, 0.85f, 0.9f, 1f));
        }

        private static void UnderwaterPlants(UnderwaterKit k, B kelp, B coral, B glow)
        {
            var bells = new[] { new Vector2(-25f, 9f), new Vector2(23f, 13f), new Vector2(8f, -34f) };
            var vents = UnderwaterVentSpots();
            bool Clear(float x, float z, float margin)
            {
                if (x * x + z * z < (UnderwaterR1 + 1.2f) * (UnderwaterR1 + 1.2f)) return false;
                if (Mathf.Abs(x - UnderwaterSpire.x) < 4.6f && z > UnderwaterSpire.y - 4.6f && z < UnderwaterSpire.y + 4.6f) return false;
                foreach (var b in bells) if ((new Vector2(x, z) - b).sqrMagnitude < (3.6f + margin) * (3.6f + margin)) return false;
                foreach (var v in vents) if ((new Vector2(x, z) - v).sqrMagnitude < (1.8f + margin) * (1.8f + margin)) return false;
                return true;
            }

            // ---- Kelp forests
            void Forest(Vector2 c, float radius, int count, float hMin, float hMax)
            {
                for (int i = 0; i < count; i++)
                {
                    float a = k.R(0f, Mathf.PI * 2f), d = radius * Mathf.Sqrt(k.R(0f, 1f));
                    float x = c.x + Mathf.Cos(a) * d, z = c.y + Mathf.Sin(a) * d;
                    if (!Clear(x, z, 0.4f)) continue;
                    float g = UnderwaterSeabed(x, z);
                    float h = Mathf.Min(k.R(hMin, hMax), -g - 4f); // never up to the surface
                    if (h < 2f) continue;
                    UnderwaterKelpStalk(k, kelp, new Vector3(x, g - 0.2f, z), h);
                }
            }
            Forest(new Vector2(-26f, 8f), 11f, 30, 8f, 15f);
            Forest(new Vector2(-14f, -33f), 7f, 15, 7f, 12f);
            Forest(new Vector2(31f, -17f), 8f, 16, 6f, 11f);
            for (int i = 0; i < 16; i++)
            {
                float a = k.R(0f, Mathf.PI * 2f), d = k.R(38f, 54f);
                Forest(new Vector2(Mathf.Cos(a) * d, Mathf.Sin(a) * d), 2.5f, 2, 4f, 8f);
            }

            // ---- Coral: the garden to the east, clusters around the temple, a few up on the sunlit rim.
            void Cluster(float x, float z, float s)
            {
                if (!Clear(x, z, 0.6f)) return;
                UnderwaterCoralCluster(k, coral, glow, kelp, new Vector3(x, UnderwaterSeabed(x, z), z), s);
            }
            for (int i = 0; i < 10; i++)
            {
                float a = k.R(0f, Mathf.PI * 2f), d = 10f * Mathf.Sqrt(k.R(0f, 1f));
                Cluster(23f + Mathf.Cos(a) * d, 13f + Mathf.Sin(a) * d, k.R(0.9f, 1.4f));
            }
            for (int i = 0; i < 10; i++)
            {
                float a = k.R(0f, Mathf.PI * 2f), d = k.R(18f, 30f);
                Cluster(Mathf.Cos(a) * d, Mathf.Sin(a) * d, k.R(0.7f, 1.1f));
            }
            for (int i = 0; i < 6; i++)
            {
                float a = k.R(0f, Mathf.PI * 2f), d = k.R(44f, 54f);
                Cluster(Mathf.Cos(a) * d, Mathf.Sin(a) * d, k.R(0.8f, 1.3f));
            }
        }

        private static void UnderwaterKelpStalk(UnderwaterKit k, B b, Vector3 g, float height)
        {
            const int Segs = 12;
            var pts = new Vector3[Segs + 1];
            var side = new Vector3[Segs + 1];
            var w = new float[Segs + 1];
            var col = new Color[Segs + 1];
            float th0 = k.R(0f, Mathf.PI * 2f), twist = k.R(-2.5f, 2.5f), ba = k.R(0f, Mathf.PI * 2f);
            Vector3 bend = new Vector3(Mathf.Cos(ba), 0f, Mathf.Sin(ba));
            Color c0 = new Color(0.32f, 0.29f, 0.12f);
            Color c1 = Color.Lerp(new Color(0.64f, 0.6f, 0.2f), new Color(0.42f, 0.56f, 0.18f), k.R(0f, 1f));
            for (int j = 0; j <= Segs; j++)
            {
                float t = j / (float)Segs;
                pts[j] = g + Vector3.up * (height * t) + bend * (Mathf.Sin(t * Mathf.PI * 0.9f) * 0.5f + t * t * 0.9f);
                float th = th0 + t * twist;
                side[j] = new Vector3(Mathf.Cos(th), 0f, Mathf.Sin(th));
                w[j] = Mathf.Lerp(0.12f, 0.27f, Mathf.Sin(t * Mathf.PI)) * (t > 0.9f ? 0.55f : 1f);
                var c = Color.Lerp(c0, c1, t);
                c.a = Mathf.Pow(t, 1.3f);
                col[j] = c;
            }
            UnderwaterRibbon(b, pts, side, w, col);
            int blades = 4 + k.Rng.Next(4);
            for (int bl = 0; bl < blades; bl++)
            {
                float t = Mathf.Clamp01(0.22f + 0.7f * (bl + 0.5f) / blades + k.R(-0.04f, 0.04f));
                int j = Mathf.Clamp(Mathf.RoundToInt(t * Segs), 1, Segs);
                Vector3 p = pts[j];
                float sgn = bl % 2 == 0 ? 1f : -1f;
                Vector3 dir = (side[j] * sgn + Vector3.up * 0.6f).normalized;
                Vector3 bs = Vector3.Cross(Vector3.up, dir);
                bs = bs.sqrMagnitude > 1e-6f ? bs.normalized : Vector3.right;
                const int BS = 3;
                var bp = new Vector3[BS + 1];
                var bsd = new Vector3[BS + 1];
                var bw = new float[BS + 1];
                var bc = new Color[BS + 1];
                float len = k.R(0.8f, 1.3f);
                for (int u = 0; u <= BS; u++)
                {
                    float f = u / (float)BS;
                    bp[u] = p + dir * (len * f) + Vector3.up * (0.25f * f * f);
                    bsd[u] = bs;
                    bw[u] = 0.02f + 0.15f * Mathf.Sin(f * Mathf.PI);
                    var c = c1 * 1.05f;
                    c.a = Mathf.Min(1f, col[j].a + 0.15f * f);
                    bc[u] = c;
                }
                UnderwaterRibbon(b, bp, bsd, bw, bc);
            }
        }

        private static void UnderwaterCoralCluster(UnderwaterKit k, B coral, B glow, B sway, Vector3 g, float s)
        {
            Color[] bodies =
            {
                new Color(0.95f, 0.55f, 0.6f), new Color(0.98f, 0.66f, 0.38f), new Color(0.7f, 0.5f, 0.85f),
                new Color(0.95f, 0.85f, 0.5f), new Color(0.45f, 0.75f, 0.8f),
            };
            var pal = new[] { new Color(1f, 0.35f, 0.4f), new Color(1f, 0.85f, 0.3f), new Color(0.3f, 0.6f, 1f), new Color(0.35f, 1f, 0.55f) };
            Color body = bodies[k.Rng.Next(bodies.Length)];
            Color glowC = pal[k.Rng.Next(pal.Length)] * 0.8f; glowC.a = 1f;
            Vector3 Off(float r) { float a = k.R(0f, Mathf.PI * 2f); return new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r); }

            // Brain coral.
            var top = body; top.a = 0f;
            var bottom = body * 0.6f; bottom.a = 0f;
            var blob = PM.Blob(k.R(0f, 50f), top, bottom, 0.12f, 1);
            float bs = s * k.R(0.6f, 1.1f);
            coral.Append(blob, Matrix4x4.TRS(g + Off(0.6f * s) + Vector3.up * 0.15f * bs, Quaternion.Euler(0f, k.R(0f, 360f), 0f), new Vector3(1.1f, 0.65f, 1.1f) * bs), Color.white);

            // Branching staghorn with glowing tips.
            int horns = 1 + k.Rng.Next(2);
            Color hornC = bodies[k.Rng.Next(bodies.Length)];
            for (int i = 0; i < horns; i++)
            {
                Vector3 p = g + Off(k.R(0.8f, 1.6f) * s);
                Vector3 dir = (Vector3.up + Off(0.35f)).normalized;
                UnderwaterStaghorn(k, coral, glow, p - Vector3.up * 0.1f, dir, 0.6f * s, 0.09f * s, 3, hornC, glowC);
            }

            // Tube sponges.
            Color tubeC = Color.Lerp(new Color(0.95f, 0.55f, 0.2f), new Color(0.65f, 0.4f, 0.8f), k.R(0f, 1f));
            Vector3 tp = g + Off(k.R(1f, 1.8f) * s);
            int tubes = 3 + k.Rng.Next(3);
            for (int i = 0; i < tubes; i++)
            {
                float h = k.R(0.5f, 1.2f) * s, rr = k.R(0.12f, 0.2f) * s;
                var prof = new[] { new Vector2(rr * 1.1f, -0.15f), new Vector2(rr, h * 0.5f), new Vector2(rr * 1.15f, h), new Vector2(rr * 0.8f, h + 0.01f), new Vector2(rr * 0.75f, h * 0.3f) };
                var c = tubeC * k.R(0.85f, 1.1f);
                c.a = 0f;
                UnderwaterLathe(coral, prof, 8, Matrix4x4.TRS(tp + Off(0.3f * s), Quaternion.Euler(k.R(-12f, 12f), 0f, k.R(-12f, 12f)), Vector3.one), p =>
                    Color.Lerp(c * 0.7f, c, Mathf.Clamp01((p.y - g.y) / Mathf.Max(0.2f, h))));
            }

            // A sea fan (sways).
            Color fanC = Color.Lerp(new Color(0.85f, 0.3f, 0.45f), new Color(0.6f, 0.35f, 0.85f), k.R(0f, 1f));
            UnderwaterFan(k, sway, g + Off(k.R(1.2f, 2f) * s), k.R(0.9f, 1.5f) * s, k.R(0f, 360f), fanC);

            // A few sprigs that glow all over.
            for (int i = 0; i < 3; i++)
            {
                Vector3 p = g + Off(k.R(0.5f, 2.2f) * s);
                var sp = PM.Spike(0.05f * s, k.R(0.35f, 0.7f) * s, glowC * 0.6f, glowC);
                glow.Append(sp, Matrix4x4.TRS(p, Quaternion.Euler(k.R(-20f, 20f), 0f, k.R(-20f, 20f)), Vector3.one), Color.white);
            }
        }

        private static void UnderwaterStaghorn(UnderwaterKit k, B coral, B glow, Vector3 p, Vector3 dir, float len, float r, int depth, Color c, Color glowC)
        {
            var c0 = c * 0.75f; c0.a = 0f;
            var c1 = c; c1.a = 0f;
            var trunk = PM.Trunk(len, r, r * 0.72f, 0f, k.R(0f, 9f), c0, c1, 5, 2);
            coral.Append(trunk, Matrix4x4.TRS(p, Quaternion.FromToRotation(Vector3.up, dir), Vector3.one), Color.white);
            Vector3 end = p + dir * len;
            if (depth <= 0)
            {
                UnderwaterSphere(glow, end, r * 1.7f, 6, glowC);
                return;
            }
            Vector3 hz = new Vector3(Mathf.Cos(k.R(0f, 6.28f)), 0f, Mathf.Sin(k.R(0f, 6.28f)));
            Vector3 axis = Vector3.Cross(dir, hz);
            if (axis.sqrMagnitude < 1e-4f) axis = Vector3.right;
            axis.Normalize();
            for (int i = 0; i < 2; i++)
            {
                Vector3 nd = Quaternion.AngleAxis(k.R(25f, 45f) * (i == 0 ? 1f : -1f), axis) * dir;
                nd = (nd + Vector3.up * 0.3f).normalized;
                UnderwaterStaghorn(k, coral, glow, end - dir * 0.03f, nd, len * 0.75f, r * 0.72f, depth - 1, c, glowC);
            }
        }

        private static void UnderwaterFan(UnderwaterKit k, B b, Vector3 g, float r, float yaw, Color col)
        {
            Quaternion q = Quaternion.Euler(0f, yaw, 0f);
            Vector3 basePt = g + Vector3.up * 0.2f;
            const int N = 9;
            var arc = new Vector3[N + 1];
            for (int i = 0; i <= N; i++)
            {
                float a = Mathf.Lerp(25f, 155f, i / (float)N) * Mathf.Deg2Rad;
                arc[i] = basePt + q * new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r * 0.95f, 0f);
            }
            var c0 = col * 0.7f; c0.a = 0f;
            var c1 = col; c1.a = 0.45f;
            for (int i = 0; i < N; i++)
            {
                b.FlatTri(basePt, arc[i + 1], arc[i], c0, c1, c1);
                b.FlatTri(basePt, arc[i], arc[i + 1], c0, c1, c1);
            }
            UnderwaterBox(b, g + Vector3.up * 0.12f, new Vector3(0.08f, 0.3f, 0.08f), q, _ => c0);
        }

        // =====================================================================
        // Light shafts
        // =====================================================================

        private static void UnderwaterGodRays(UnderwaterKit k, B b)
        {
            Vector3 lean = new Vector3(0.16f, -1f, 0.09f).normalized;
            // (x, z, length, width)
            var rays = new[]
            {
                new Vector4(-9f, 6f, 30f, 3.5f), new Vector4(8f, 9f, 31f, 4f), new Vector4(-15f, -8f, 28f, 3f), new Vector4(14f, -12f, 30f, 3.5f),
                new Vector4(3f, 18f, 26f, 3f), new Vector4(-22f, 14f, 27f, 4f), new Vector4(24f, 6f, 28f, 3.5f), new Vector4(-4f, -28f, 24f, 3f),
                new Vector4(18f, 22f, 22f, 3f), new Vector4(-26f, -18f, 22f, 3.2f),
            };
            foreach (var r in rays)
                UnderwaterShaft(b, new Vector3(r.x - lean.x * 15f, -0.8f, r.y - lean.z * 15f), lean, r.z, r.w, r.w * 1.6f, k.R(0f, 180f), 1f);
            // Straight down through the sanctum's oculus onto the treasure.
            float len = -0.8f - (UnderwaterT3 + 0.5f);
            UnderwaterShaft(b, new Vector3(0f, -0.8f, 0f), Vector3.down, len, 1.1f, 1.5f, 0f, 1.3f);
            k.Tris += 0;
        }

        private static void UnderwaterShaft(B b, Vector3 top, Vector3 dir, float len, float w0, float w1, float yaw, float strength)
        {
            float[] u = { 0f, 0.07f, 0.35f, 0.7f, 1f };
            float[] a = { 0f, 0.55f, 0.4f, 0.18f, 0f };
            for (int plane = 0; plane < 2; plane++)
            {
                float ang = (yaw + plane * 90f) * Mathf.Deg2Rad;
                Vector3 side = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang));
                side -= dir * Vector3.Dot(side, dir);
                side = side.sqrMagnitude > 1e-6f ? side.normalized : Vector3.right;
                Vector3 n = Vector3.Cross(dir, side);
                n = n.sqrMagnitude > 1e-6f ? n.normalized : Vector3.forward;
                int start = b.V.Count;
                for (int i = 0; i < u.Length; i++)
                {
                    Vector3 c = top + dir * (len * u[i]);
                    float w = Mathf.Lerp(w0, w1, u[i]) * 0.5f;
                    var col = new Color(1f, 1f, 1f, Mathf.Clamp01(a[i] * strength));
                    b.Add(c - side * w, n, col);
                    b.Add(c + side * w, n, col);
                }
                for (int i = 0; i < u.Length - 1; i++)
                {
                    int l0 = start + i * 2, r0 = l0 + 1, l1 = l0 + 2, r1 = l0 + 3;
                    b.Tri(l0, l1, r0); b.Tri(r0, l1, r1);
                }
            }
        }

        // =====================================================================
        // Fish and jellies
        // =====================================================================

        private static Mesh UnderwaterFishMesh(UnderwaterKit k, string name, float length, float height, Color back, Color belly, Color stripe, int stripes)
        {
            var b = new B();
            var prof = new[]
            {
                new Vector2(0.03f, -0.5f), new Vector2(0.09f, -0.38f), new Vector2(0.17f, -0.2f), new Vector2(0.22f, 0f),
                new Vector2(0.2f, 0.2f), new Vector2(0.13f, 0.36f), new Vector2(0.05f, 0.47f), new Vector2(0f, 0.5f),
            };
            // Lathe Y -> fish +Z (nose), lathe Z -> fish -Y; narrow sideways, taller by `height`.
            var mtx = Matrix4x4.TRS(Vector3.zero, Quaternion.Euler(90f, 0f, 0f), new Vector3(0.45f, 1f, height) * length);
            Color Col(Vector3 p)
            {
                float zn = p.z / length, yn = p.y / (length * height);
                Color c = Color.Lerp(belly, back, UnderwaterSmooth(-0.08f, 0.1f, yn));
                if (stripes > 0 && Mathf.Abs(Mathf.Sin((zn + 0.5f) * Mathf.PI * stripes)) > 0.85f) c = stripe;
                Vector3 eye = new Vector3(Mathf.Sign(p.x) * 0.06f, 0.03f * height, 0.3f) * length;
                if ((p - eye).sqrMagnitude < (0.045f * length) * (0.045f * length)) c = new Color(0.05f, 0.05f, 0.07f);
                c.a = 0f;
                return c;
            }
            UnderwaterLathe(b, prof, 8, mtx, Col);
            // Tail and dorsal fins (two-sided).
            Color fin = Color.Lerp(back, stripe, 0.4f); fin.a = 0f;
            void Fin(Vector3 p0, Vector3 p1, Vector3 p2)
            {
                b.FlatTri(p0, p1, p2, fin, fin, fin);
                b.FlatTri(p0, p2, p1, fin, fin, fin);
            }
            float L = length, Hh = height * length;
            Fin(new Vector3(0f, 0f, -0.44f * L), new Vector3(0f, 0.22f * Hh, -0.74f * L), new Vector3(0f, -0.22f * Hh, -0.74f * L));
            Fin(new Vector3(0f, 0.19f * Hh, 0.05f * L), new Vector3(0f, 0.36f * Hh, -0.18f * L), new Vector3(0f, 0.16f * Hh, -0.28f * L));
            k.Tris += 0;
            return SaveMesh(b.ToMesh("Underwater Fish " + name), "UnderwaterFish" + name);
        }

        private static void UnderwaterSchools(UnderwaterKit k, Transform root, Transform parent, List<Transform> schools, List<Vector3> centres, List<float> radii, List<float> speeds)
        {
            var tang = UnderwaterFishMesh(k, "Tang", 0.42f, 1.55f, new Color(1f, 0.85f, 0.2f), new Color(1f, 0.95f, 0.6f), new Color(0.25f, 0.3f, 0.6f), 0);
            var sardine = UnderwaterFishMesh(k, "Sardine", 0.28f, 0.9f, new Color(0.35f, 0.5f, 0.7f), new Color(0.88f, 0.92f, 0.95f), new Color(0.6f, 0.75f, 0.9f), 0);
            var stripe = UnderwaterFishMesh(k, "Striped", 0.38f, 1.2f, new Color(1f, 0.5f, 0.2f), new Color(1f, 0.7f, 0.45f), new Color(0.98f, 0.97f, 0.95f), 3);
            var blue = UnderwaterFishMesh(k, "Blue", 0.34f, 1.1f, new Color(0.2f, 0.5f, 0.95f), new Color(0.6f, 0.85f, 1f), new Color(0.95f, 0.85f, 0.3f), 1);
            var grouper = UnderwaterFishMesh(k, "Grouper", 0.95f, 1.2f, new Color(0.45f, 0.32f, 0.6f), new Color(0.75f, 0.65f, 0.8f), new Color(0.3f, 0.22f, 0.45f), 2);
            // (mesh, count, local centre, radius, speed, spread)
            var specs = new (Mesh mesh, int count, Vector3 c, float r, float speed, float spread)[]
            {
                (tang, 16, new Vector3(0f, -24f, 0f), 15f, 2f, 2.2f),
                (sardine, 22, new Vector3(-24f, -25f, 6f), 8f, 3.2f, 1.8f),
                (stripe, 12, new Vector3(23f, -29f, 13f), 6f, 1.7f, 1.6f),
                (blue, 14, new Vector3(0f, -10f, -19f), 7f, 2.6f, 1.8f),
                (grouper, 6, new Vector3(0f, -18f, 0f), 30f, 3.2f, 4f),
            };
            for (int i = 0; i < specs.Length; i++)
            {
                var s = specs[i];
                var school = new GameObject("Fish School " + (i + 1)).transform;
                school.SetParent(parent, false);
                school.localPosition = s.c + new Vector3(s.r, 0f, 0f);
                school.gameObject.isStatic = false;
                for (int f = 0; f < s.count; f++)
                {
                    Vector3 off = new Vector3(k.R(-1f, 1f) * s.spread, k.R(-0.5f, 0.5f) * s.spread * 0.6f, k.R(-1f, 1f) * s.spread * 1.3f);
                    var fish = MeshObj("Fish", school, s.mesh, k.Fish, off, Quaternion.Euler(0f, k.R(-10f, 10f), 0f), Vector3.one * k.R(0.85f, 1.15f), isStatic: false);
                    fish.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
                }
                schools.Add(school);
                centres.Add(root.TransformPoint(s.c));
                radii.Add(s.r);
                speeds.Add(s.speed);
                k.Tris += s.count * (s.mesh.triangles.Length / 3);
            }
        }

        private static void UnderwaterJellies(UnderwaterKit k, Transform parent)
        {
            var body = UnderwaterJellyMesh(k);
            var halo = new B();
            UnderwaterSphere(halo, Vector3.zero, 0.95f, 12, Color.white);
            var haloMesh = SaveMesh(halo.ToMesh("Underwater Jelly Halo"), "UnderwaterJellyHalo");
            var spots = new[] { new Vector2(3f, -30f), new Vector2(14f, -38f), new Vector2(-6f, -41f), new Vector2(14f, 4f), new Vector2(-20f, -12f), new Vector2(2f, 24f) };
            for (int i = 0; i < spots.Length; i++)
            {
                Vector2 s = spots[i];
                float g = s.sqrMagnitude < UnderwaterR1 * UnderwaterR1 ? UnderwaterT2 : UnderwaterSeabed(s.x, s.y);
                float y = g + k.R(6f, 9f);
                float sc = k.R(1f, 1.4f);
                var go = new GameObject("Silence Jelly");
                go.transform.SetParent(parent, false);
                go.transform.localPosition = new Vector3(s.x, y, s.y);
                var bodyT = MeshObj("Body", go.transform, body, k.Jelly, Vector3.zero, Quaternion.identity, Vector3.one * sc, isStatic: false);
                bodyT.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
                var haloT = MeshObj("Glow", go.transform, haloMesh, k.GlowSoft, Vector3.up * 0.15f * sc, Quaternion.identity, Vector3.one * sc, isStatic: false);
                haloT.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
                var j = go.AddComponent<SilenceJelly>();
                j.body = bodyT;
                j.tinted = new Renderer[] { bodyT.GetComponent<MeshRenderer>() };
                j.halo = haloT.GetComponent<MeshRenderer>();
                j.touchRadius = 1.15f * sc;
                j.driftRadius = k.R(2.5f, 4.5f);
                j.driftHeight = k.R(1.2f, 2.2f);
                j.driftSpeed = k.R(0.16f, 0.28f);
                k.Tris += body.triangles.Length / 3;
            }
        }

        private static Mesh UnderwaterJellyMesh(UnderwaterKit k)
        {
            var b = new B();
            Color top = new Color(0.62f, 0.58f, 0.76f, 0f), rim = new Color(0.82f, 0.78f, 0.92f, 0f), inner = new Color(0.72f, 0.55f, 0.7f, 0f);
            UnderwaterLathe(b, new[]
            {
                new Vector2(0.5f, -0.05f), new Vector2(0.56f, 0.08f), new Vector2(0.5f, 0.3f), new Vector2(0.32f, 0.48f), new Vector2(0f, 0.55f),
            }, 16, Matrix4x4.identity, p => Color.Lerp(rim, top, Mathf.Clamp01(p.y / 0.5f)));
            UnderwaterLathe(b, new[]
            {
                new Vector2(0f, 0.36f), new Vector2(0.3f, 0.28f), new Vector2(0.47f, 0.02f), new Vector2(0.5f, -0.05f),
            }, 16, Matrix4x4.identity, _ => inner);
            // Frilly oral arms and long thin tentacles (they sway: alpha grows down their length).
            for (int i = 0; i < 4; i++)
            {
                float a = i / 4f * Mathf.PI * 2f + 0.4f;
                Vector3 o = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 0.1f;
                Vector3 sd = new Vector3(-Mathf.Sin(a), 0f, Mathf.Cos(a));
                UnderwaterTentacle(b, o + Vector3.up * 0.2f, 0.95f, 0.09f, sd, inner, 6, 0.08f);
            }
            for (int i = 0; i < 10; i++)
            {
                float a = i / 10f * Mathf.PI * 2f;
                Vector3 o = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 0.46f;
                Vector3 sd = new Vector3(-Mathf.Sin(a), 0f, Mathf.Cos(a));
                UnderwaterTentacle(b, o + Vector3.up * -0.02f, k.R(1.5f, 2.2f), 0.025f, sd, rim, 7, 0.05f);
            }
            return SaveMesh(b.ToMesh("Underwater Silence Jelly"), "UnderwaterSilenceJelly");
        }

        private static void UnderwaterTentacle(B b, Vector3 from, float len, float width, Vector3 side, Color col, int segs, float wave)
        {
            var pts = new Vector3[segs + 1];
            var sd = new Vector3[segs + 1];
            var w = new float[segs + 1];
            var cc = new Color[segs + 1];
            for (int i = 0; i <= segs; i++)
            {
                float t = i / (float)segs;
                pts[i] = from + Vector3.down * (len * t) + side * (Mathf.Sin(t * Mathf.PI * 2.5f) * wave);
                sd[i] = side;
                w[i] = width * (1f - 0.6f * t);
                var c = col;
                c.a = 0.1f + 0.9f * t;
                cc[i] = c;
            }
            UnderwaterRibbon(b, pts, sd, w, cc);
        }
    }
}

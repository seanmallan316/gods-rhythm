using GodsRhythm.Core.Music;
using System.Collections.Generic;
using GodsRhythm.Game;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using B = GodsRhythm.EditorTools.ProceduralMeshes.Builder;
using PM = GodsRhythm.EditorTools.ProceduralMeshes;

namespace GodsRhythm.EditorTools
{
    // Fortress module: the Hush Fortress, a stealth stage on a rocky sea-stack islet 320 m north-west of home.
    //
    // Layout (fortress-local: +Z points away from home, the dock is on the -Z side facing home):
    //  - Dock: a plank pier on posts (deck y 1.0) and a stone ramp up to the islet top (rock y 2.5).
    //  - Tier 0 (y 2.6): the outer rock strip, a curtain wall with a watched gate and a hidden crawl culvert,
    //    and the paved courtyard inside. Two searchlights (one outside, one in the courtyard), two sentries.
    //  - Tier 1 (y 7.6): the rampart terrace. Up by a ladder, a long ramp, or the wall-walk along the
    //    battlements (ladder from the outer strip). One searchlight, two sentries.
    //  - Tier 2 (y 13.6): the keep roof. Up by a ramp along the keep or a ladder on its side. The song jar
    //    sits under the grey beacon between four pillars, beside two gagged silent bells. One searchlight on
    //    the keep corner watches the terrace below; one sentry circles the jar.
    // Hiding: tall grass patches (crouch in them) and barrels (climb in). Checkpoints: dock, terrace, roof.
    // Architecture (hush_fortress_views.png): dark weathered stone with dressed blocks over the outer faces,
    // battlements, buttresses and corner bartizans, an arched gate between towers with a raised portcullis and
    // torches, black banners with a white swallow, searchlight drum lamps on wooden cradles, gagged silent bells,
    // scrubby pines and grass on the cliff rim. New dressing on the outer strip adds no colliders that could
    // change a searchlight's or sentry's line of sight, except the shallow buttresses (FortressBuildDressing).
    public static partial class PrototypeSceneBuilder
    {
        private const float FortressBearing = 145f;     // degrees from +x (east) towards +z (north): north-west
        private const float FortressDistance = LayoutFortressDistance; // metres from the home island's origin (640)
        private const float FortRock = 2.5f;            // islet top
        private const float FortT0 = 2.6f;              // courtyard paving
        private const float FortT1 = 7.6f;              // rampart terrace and wall-walks
        private const float FortT2 = 13.6f;             // keep roof
        private const float FortDockX = 6f;
        private const float FortKeepOut = 50f;          // flotsam and sunken spots stay this far from the centre

        private sealed class FortressKit
        {
            public Material Slate, SlateDark, Paving, Rock, Iron, Painted, Banner, Soil;
            public Material Beam, Lens, Silence, SilenceHalo, JarGlass, Song, Lamp, Eye;
            public Material Blocks, Brass, Ribbons;
            public Mesh Barrel, BarrelLid, Bell, Banner1, Banner2, Jar, JarLid, Drum;
            public FortressSentryParts Sentry;
        }

        /// <summary>Shared meshes and materials for every Hush Sentry (built once).</summary>
        private sealed class FortressSentryParts
        {
            public Mesh Body, Cloth, Void, Belt, Brass, LanternMetal, LanternGlass, LanternFlame;
            public Material BodyMat, ClothMat, VoidMat, LeatherMat, BrassMat, GlassMat, EyeHalo, Smoke;
            public Vector3 LanternPivot;
        }

        static partial void BuildFortress(IslandGenerator gen, Transform island, Mats m, GameObject systems)
        {
            // Own random stream (restored afterwards), so this module doesn't reshuffle the ones after it.
            var savedRng = _rng;
            _rng = new System.Random(4141);
            try
            {
                Vector3 home = island.position;
                float a = FortressBearing * Mathf.Deg2Rad;
                Vector3 dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                Vector3 centre = new Vector3(home.x, 0f, home.z) + dir * FortressDistance;

                var root = new GameObject("Hush Fortress").transform;
                root.position = centre;
                root.rotation = Quaternion.LookRotation(dir, Vector3.up);

                var kit = FortressMakeKit(m);
                FortressBuildIslet(root, kit, m);
                FortressBuildDock(root, kit, m);
                FortressBuildWalls(root, kit, m);
                FortressBuildTerrace(root, kit, m);
                FortressBuildKeep(root, kit, m, out var jar);
                var lights = FortressBuildSearchlights(root, kit, m);
                FortressBuildSentries(root, kit, m);
                FortressBuildHiding(root, kit, m);
                FortressBuildDressing(root, kit, m);
                var stage = FortressBuildStage(root, kit, m, jar);
                FortressClearSea(centre, FortKeepOut);
                Debug.Log($"[God's Rhythm] Hush Fortress built at {centre} ({lights} searchlights).");
            }
            finally
            {
                _rng = savedRng;
            }
        }

        // ------------------------------------------------------------------ materials and meshes

        private static FortressKit FortressMakeKit(Mats m)
        {
            var k = new FortressKit();

            // Dark slate masonry: the rock-layer shader feature draws stone courses on the walls.
            // Dark weathered stone (hush_fortress_views): the wall cores read as the mortar between the dressed
            // blocks laid over their outer faces (FortressClad).
            k.Slate = Mats.Toon("FortressSlate", new Color(0.3f, 0.305f, 0.33f));
            FortressStone(k.Slate, 0.55f, new Color(0.17f, 0.18f, 0.24f));
            k.SlateDark = Mats.Toon("FortressSlateDark", new Color(0.24f, 0.245f, 0.27f));
            FortressStone(k.SlateDark, 0.42f, new Color(0.13f, 0.14f, 0.2f));
            k.Blocks = Mats.Toon("FortressBlockStone", Color.white, vertexColor: true);
            Mats.SetColor(k.Blocks, "_ShadeColor", new Color(0.5f, 0.5f, 0.64f));
            Mats.SetColor(k.Blocks, "_OutlineColor", new Color(0.07f, 0.07f, 0.09f));
            Mats.SetFloat(k.Blocks, "_OutlineWidth", 0.8f);
            Mats.Paint(k.Blocks, 0.14f, 1.4f);
            Mats.SetFloat(k.Blocks, "_Strata", 0.05f);
            Mats.SetFloat(k.Blocks, "_CrackStrength", 0.55f);
            Mats.SetFloat(k.Blocks, "_CrackScale", 1.8f);
            Mats.SetFloat(k.Blocks, "_CavityStrength", 0.5f);
            Mats.SetColor(k.Blocks, "_MossColor", new Color(0.4f, 0.45f, 0.33f));
            Mats.SetFloat(k.Blocks, "_MossAmount", 0.2f);
            Mats.SetFloat(k.Blocks, "_MossThreshold", 0.75f);
            Mats.SetFloat(k.Blocks, "_AmbientStrength", 0.3f);
            EditorUtility.SetDirty(k.Blocks);
            k.Brass = Mats.Toon("FortressJarBrass", new Color(0.82f, 0.62f, 0.3f));
            Mats.SetColor(k.Brass, "_SpecColor", new Color(1f, 0.9f, 0.65f));
            Mats.SetFloat(k.Brass, "_SpecSize", 0.12f);
            Mats.SetFloat(k.Brass, "_RimStrength", 0.45f);
            Mats.SetColor(k.Brass, "_ShadeColor", new Color(0.42f, 0.3f, 0.2f));
            k.Paving = Mats.Toon("FortressPaving", new Color(0.48f, 0.49f, 0.52f));
            Mats.SetColor(k.Paving, "_ShadeColor", new Color(0.3f, 0.31f, 0.39f));
            Mats.Paint(k.Paving, 0.2f, 1.6f);
            Mats.SetFloat(k.Paving, "_CrackStrength", 0.75f);
            Mats.SetFloat(k.Paving, "_CrackScale", 0.8f);
            Mats.SetFloat(k.Paving, "_CavityStrength", 0.5f);
            Mats.SetColor(k.Paving, "_MossColor", new Color(0.4f, 0.46f, 0.34f));
            Mats.SetFloat(k.Paving, "_MossAmount", 0.15f);
            Mats.SetFloat(k.Paving, "_MossThreshold", 0.7f);
            Mats.SetFloat(k.Paving, "_AmbientStrength", 0.3f);

            // The islet: the island's rock with strong strata, cracks and grey-green lichen.
            k.Rock = Mats.Make("FortressRock", "GodsRhythm/Toon", "Universal Render Pipeline/Lit", Color.white);
            k.Rock.CopyPropertiesFromMaterial(m.RockMat);
            Mats.SetColor(k.Rock, "_ShadeColor", new Color(0.42f, 0.44f, 0.58f));
            Mats.SetFloat(k.Rock, "_Strata", 0.85f);
            Mats.SetFloat(k.Rock, "_StrataHeight", 1.3f);
            Mats.SetFloat(k.Rock, "_StrataWarp", 1.1f);
            Mats.SetColor(k.Rock, "_StrataColorA", new Color(1.04f, 1.03f, 1.02f));
            Mats.SetColor(k.Rock, "_StrataColorB", new Color(0.62f, 0.62f, 0.68f));
            Mats.SetFloat(k.Rock, "_CrackStrength", 0.7f);
            Mats.SetFloat(k.Rock, "_CrackScale", 0.45f);
            Mats.SetFloat(k.Rock, "_CavityStrength", 0.6f);
            Mats.SetColor(k.Rock, "_MossColor", new Color(0.46f, 0.52f, 0.36f));
            Mats.SetFloat(k.Rock, "_MossAmount", 0.35f);
            Mats.SetFloat(k.Rock, "_MossThreshold", 0.7f);
            EditorUtility.SetDirty(k.Rock);

            k.Iron = Mats.Toon("FortressIron", new Color(0.27f, 0.28f, 0.31f));
            Mats.SetColor(k.Iron, "_SpecColor", new Color(0.55f, 0.58f, 0.62f));
            Mats.SetFloat(k.Iron, "_SpecSize", 0.05f);
            Mats.SetFloat(k.Iron, "_RimStrength", 0.3f);
            k.Painted = Mats.Toon("FortressPainted", Color.white, vertexColor: true);
            Mats.SetColor(k.Painted, "_ShadeColor", new Color(0.6f, 0.6f, 0.74f));
            Mats.Paint(k.Painted, 0.1f, 1.3f);
            k.Banner = Mats.Toon("FortressBanner", Color.white, vertexColor: true, outline: false);
            Mats.SetColor(k.Banner, "_ShadeColor", new Color(0.62f, 0.62f, 0.76f));
            Mats.SetFloat(k.Banner, "_BandSoftness", 0.18f);
            Mats.SetFloat(k.Banner, "_AmbientStrength", 0.32f);
            Mats.SetFloat(k.Banner, "_WindAmount", 0.12f);
            Mats.SetFloat(k.Banner, "_WindSpeed", 2.2f);
            k.Soil = Mats.Toon("FortressSoil", new Color(0.31f, 0.3f, 0.28f), outline: false);
            Mats.Paint(k.Soil, 0.2f, 2f);

            // Glows (additive). The beam is pale; the searchlight tints it per light at runtime.
            k.Beam = Mats.Make("FortressBeam", "GodsRhythm/HelixGlow", "Universal Render Pipeline/Unlit", new Color(0.82f, 0.88f, 1f));
            Mats.SetFloat(k.Beam, "_Intensity", 0.9f);
            Mats.SetFloat(k.Beam, "_PulseAmount", 0f);
            Mats.SetFloat(k.Beam, "_FresnelStrength", 0f);
            Mats.SetFloat(k.Beam, "_Cull", 0f);
            k.Lens = CreatureGlowMaterial("FortressLens", new Color(0.92f, 0.95f, 1f), 2.2f, 0f, 1f);
            k.Silence = CreatureGlowMaterial("FortressSilence", new Color(0.55f, 0.56f, 0.64f), 1.2f, 0.3f, 1.8f);
            k.SilenceHalo = CreatureGlowMaterial("FortressSilenceHalo", new Color(0.45f, 0.46f, 0.55f), 0.35f, 0.4f, 1.8f);
            k.JarGlass = Mats.Make("FortressJarGlass", "GodsRhythm/HelixGlow", "Universal Render Pipeline/Unlit", new Color(0.55f, 0.65f, 0.75f));
            Mats.SetFloat(k.JarGlass, "_Intensity", 0.22f);
            Mats.SetFloat(k.JarGlass, "_PulseAmount", 0f);
            Mats.SetFloat(k.JarGlass, "_FresnelStrength", 1.6f);
            Mats.SetFloat(k.JarGlass, "_FresnelPower", 2.5f);
            k.Song = CreatureGlowMaterial("FortressSong", new Color(1f, 0.8f, 0.45f), 2f, 0.25f, 4f);
            // The ribbons inside the jar: colour comes from the vertex colours (white material colour).
            k.Ribbons = CreatureGlowMaterial("FortressJarRibbons", Color.white, 1.7f, 0.25f, 3f);
            Mats.SetFloat(k.Ribbons, "_FresnelStrength", 0.2f);
            Mats.SetFloat(k.Ribbons, "_Cull", 0f);
            k.Lamp = CreatureGlowMaterial("FortressLamp", new Color(1f, 0.78f, 0.45f), 1.6f, 0.1f, 2f);
            k.Eye = CreatureGlowMaterial("FortressSentryEye", new Color(0.72f, 0.82f, 1f), 2f, 0.15f, 3f);
            Mats.SetFloat(k.Eye, "_FresnelStrength", 0f);

            // Meshes.
            Color wood = new Color(0.47f, 0.4f, 0.33f), woodLight = new Color(0.56f, 0.49f, 0.4f), hoop = new Color(0.2f, 0.2f, 0.23f);
            k.Barrel = SaveMesh(FortressLathe(
                new[] { V2(0.36f, 0f), V2(0.39f, 0.08f), V2(0.41f, 0.16f), V2(0.43f, 0.3f), V2(0.445f, 0.55f), V2(0.43f, 0.8f), V2(0.41f, 0.92f), V2(0.39f, 1.0f), V2(0.36f, 1.07f) },
                new[] { wood, hoop, hoop, wood, woodLight, wood, hoop, hoop, wood }, 18, true, true, new Color(0.22f, 0.18f, 0.15f), 0.06f).ToMesh("FortressBarrel"), "FortressBarrel");
            k.BarrelLid = SaveMesh(FortressLathe(new[] { V2(0.35f, 0f), V2(0.35f, 0.05f) }, new[] { wood, woodLight }, 18, true, true, woodLight, 0.05f).ToMesh("FortressBarrelLid"), "FortressBarrelLid");

            var bell = FortressBellBuilder(new Color(0.46f, 0.44f, 0.4f), new Color(0.6f, 0.58f, 0.54f), new Color(0.5f, 0.51f, 0.55f));
            k.Bell = SaveMesh(bell.ToMesh("FortressBell"), "FortressBell");

            // The song jar (song_jar.png): a barrel-shaped glass jar with a wide mouth under a flat iron lid.
            var jar = FortressLathe(new[] { V2(0.38f, 0f), V2(0.41f, 0.06f), V2(0.43f, 0.25f), V2(0.435f, 0.5f), V2(0.43f, 0.72f), V2(0.41f, 0.86f), V2(0.37f, 0.95f), V2(0.36f, 1.0f) },
                new[] { Color.white, Color.white, Color.white, Color.white, Color.white, Color.white, Color.white, Color.white }, 32, true, false, Color.white, 0f);
            k.Jar = SaveMesh(jar.ToMesh("FortressJar"), "FortressJar");
            Color lidIron = Color.white;
            k.JarLid = SaveMesh(FortressLathe(new[] { V2(0.455f, 0f), V2(0.465f, 0.025f), V2(0.465f, 0.06f), V2(0.43f, 0.075f), V2(0.33f, 0.1f), V2(0.2f, 0.135f), V2(0.11f, 0.15f), V2(0.1f, 0.17f), V2(0f, 0.175f) },
                new[] { lidIron, lidIron, lidIron, lidIron, lidIron, lidIron, lidIron, lidIron, lidIron }, 32, true, false, lidIron, 0f).ToMesh("FortressJarLid"), "FortressJarLid");

            k.Banner1 = SaveMesh(FortressBannerBuilder(1.3f, 3.2f).ToMesh("FortressBanner"), "FortressBanner");
            k.Banner2 = SaveMesh(FortressBannerBuilder(1.9f, 2.5f).ToMesh("FortressBannerLarge"), "FortressBannerLarge");
            k.Sentry = FortressSentryBuild(m);
            return k;
        }

        private static Vector2 V2(float x, float y) => new Vector2(x, y);

        private static void FortressStone(Material mat, float coursesHeight, Color shade)
        {
            Mats.SetColor(mat, "_ShadeColor", shade);
            Mats.Paint(mat, 0.16f, 0.7f);
            Mats.SetFloat(mat, "_Strata", 0.45f);
            Mats.SetFloat(mat, "_StrataHeight", coursesHeight);
            Mats.SetFloat(mat, "_StrataWarp", 0.12f);
            Mats.SetColor(mat, "_StrataColorA", new Color(1.06f, 1.06f, 1.08f));
            Mats.SetColor(mat, "_StrataColorB", new Color(0.74f, 0.75f, 0.8f));
            Mats.SetFloat(mat, "_CrackStrength", 0.45f);
            Mats.SetFloat(mat, "_CrackScale", 1.4f);
            Mats.SetFloat(mat, "_CavityStrength", 0.45f);
            Mats.SetColor(mat, "_MossColor", new Color(0.42f, 0.47f, 0.38f));
            Mats.SetFloat(mat, "_MossAmount", 0.25f);
            Mats.SetFloat(mat, "_MossThreshold", 0.8f);
            Mats.SetFloat(mat, "_AmbientStrength", 0.3f);
            Mats.SetFloat(mat, "_RimStrength", 0.15f);
            EditorUtility.SetDirty(mat);
        }

        /// <summary>
        /// A surface of revolution: profile points (radius, height) from the bottom up (height never decreasing),
        /// one colour per profile point, smooth normals, optional flat caps. Odd segments are shaded a little
        /// (staves) when staveShade &gt; 0.
        /// </summary>
        private static B FortressLathe(Vector2[] prof, Color[] cols, int sides, bool capBottom, bool capTop, Color capColour, float staveShade)
        {
            var b = new B();
            int rings = prof.Length;
            for (int k = 0; k < rings; k++)
            {
                Vector2 t = prof[Mathf.Min(rings - 1, k + 1)] - prof[Mathf.Max(0, k - 1)];
                Vector2 n2 = new Vector2(t.y, -t.x);
                if (n2.sqrMagnitude < 1e-8f) n2 = Vector2.right;
                n2.Normalize();
                for (int i = 0; i < sides; i++)
                {
                    float a = i / (float)sides * Mathf.PI * 2f;
                    float ca = Mathf.Cos(a), sa = Mathf.Sin(a);
                    Color c = cols[Mathf.Min(k, cols.Length - 1)];
                    if (staveShade > 0f && (i & 1) == 1) c *= 1f - staveShade;
                    c.a = 1f;
                    b.Add(new Vector3(ca * prof[k].x, prof[k].y, sa * prof[k].x), new Vector3(ca * n2.x, n2.y, sa * n2.x).normalized, c);
                }
            }
            for (int k = 0; k < rings - 1; k++)
                for (int i = 0; i < sides; i++)
                {
                    int j = (i + 1) % sides;
                    int p0 = k * sides + i, p1 = k * sides + j, p2 = (k + 1) * sides + i, p3 = (k + 1) * sides + j;
                    b.Tri(p0, p2, p1);
                    b.Tri(p1, p2, p3);
                }
            capColour.a = 1f;
            if (capBottom && prof[0].x > 0.001f) FortressCap(b, prof[0], sides, capColour, false);
            if (capTop && prof[rings - 1].x > 0.001f) FortressCap(b, prof[rings - 1], sides, capColour, true);
            return b;
        }

        private static void FortressCap(B b, Vector2 ring, int sides, Color c, bool up)
        {
            Vector3 n = up ? Vector3.up : Vector3.down;
            int centre = b.Add(new Vector3(0f, ring.y, 0f), n, c);
            int start = b.V.Count;
            for (int i = 0; i < sides; i++)
            {
                float a = i / (float)sides * Mathf.PI * 2f;
                b.Add(new Vector3(Mathf.Cos(a) * ring.x, ring.y, Mathf.Sin(a) * ring.x), n, c);
            }
            for (int i = 0; i < sides; i++)
            {
                int pi = start + i, pj = start + (i + 1) % sides;
                if (up) b.Tri(centre, pj, pi);
                else b.Tri(centre, pi, pj);
            }
        }

        /// <summary>A bell hanging from its crown at the origin (mouth down), gagged with a band of grey cloth.</summary>
        private static B FortressBellBuilder(Color bronze, Color bronzeLight, Color cloth)
        {
            var b = new B();
            var body = FortressLathe(
                new[] { V2(0.42f, 0f), V2(0.41f, 0.05f), V2(0.34f, 0.18f), V2(0.28f, 0.42f), V2(0.26f, 0.62f), V2(0.21f, 0.76f), V2(0.1f, 0.84f), V2(0.02f, 0.86f) },
                new[] { bronzeLight, bronze, bronze, bronze, bronzeLight, bronzeLight, bronzeLight, bronzeLight }, 20, true, false, new Color(0.08f, 0.08f, 0.1f), 0f);
            b.Append(body, Matrix4x4.Translate(new Vector3(0f, -0.86f, 0f)), Color.white);
            // The gag: a band of cloth tied round the waist of the bell, with a knot.
            var band = FortressLathe(new[] { V2(0.335f, 0f), V2(0.355f, 0.04f), V2(0.345f, 0.1f), V2(0.315f, 0.14f) },
                new[] { cloth * 0.85f, cloth, cloth, cloth * 0.85f }, 20, false, false, cloth, 0f);
            b.Append(band, Matrix4x4.Translate(new Vector3(0f, -0.86f + 0.24f, 0f)), Color.white);
            b.Append(PM.Blob(2.2f, cloth, cloth * 0.8f, 0.2f, 1), Matrix4x4.TRS(new Vector3(0f, -0.86f + 0.31f, 0.34f), Quaternion.identity, new Vector3(0.08f, 0.07f, 0.06f)), Color.white);
            return b;
        }

        /// <summary>
        /// A black banner hanging down from the origin (facing -Z) with a swallowtail, a grey border and the
        /// fortress emblem (hush_fortress_views): a white swallow in flight. Vertex alpha = flutter weight.
        /// </summary>
        private static B FortressBannerBuilder(float w, float h)
        {
            var b = new B();
            const int cols = 6, rows = 14;
            Color cloth = new Color(0.075f, 0.075f, 0.09f), border = new Color(0.3f, 0.31f, 0.34f);
            float Flutter(float y) => Mathf.Pow(Mathf.Clamp01(-y / h), 1.2f);
            Vector3 P(int c, int r)
            {
                float x = -w * 0.5f + c * w / cols;
                float y = -r * h / rows;
                if (r == rows) y += 0.45f * (1f - Mathf.Abs(2f * c / cols - 1f)); // swallowtail notch
                return new Vector3(x, y, 0f);
            }
            Color Col(int c, int r, Vector3 p)
            {
                bool edge = c == 0 || c == cols || r >= rows - 1;
                var col = edge ? border : Color.Lerp(cloth, cloth * 1.08f, Mathf.PerlinNoise(c * 0.7f, r * 0.4f));
                col.a = Flutter(p.y);
                return col;
            }
            var idx = new int[cols + 1, rows + 1];
            for (int r = 0; r <= rows; r++)
                for (int c = 0; c <= cols; c++)
                {
                    var p = P(c, r);
                    idx[c, r] = b.Add(p, Vector3.back, Col(c, r, p));
                }
            for (int r = 0; r < rows; r++)
                for (int c = 0; c < cols; c++)
                {
                    b.Tri(idx[c, r], idx[c + 1, r], idx[c + 1, r + 1]);
                    b.Tri(idx[c, r], idx[c + 1, r + 1], idx[c, r + 1]);
                }

            // Emblem: a white swallow flying up and to the right, layered just in front of the cloth.
            float ey = -h * 0.4f;
            FortressSwallow(b, new Vector2(0f, ey), w * 0.4f, -24f, -0.01f, new Color(0.9f, 0.9f, 0.88f), Flutter);
            return b;
        }

        /// <summary>
        /// A swallow silhouette in the banner plane (facing -Z): body, head, two long swept wings and a forked
        /// tail. size = half the wingspan; rollDeg turns it (negative = clockwise, flying up-right).
        /// </summary>
        private static void FortressSwallow(B b, Vector2 centre, float size, float rollDeg, float z, Color col, System.Func<float, float> flutter)
        {
            float ca = Mathf.Cos(rollDeg * Mathf.Deg2Rad), sa = Mathf.Sin(rollDeg * Mathf.Deg2Rad);
            System.Func<Vector2, Vector3> P = q =>
            {
                var r = new Vector2(q.x * ca - q.y * sa, q.x * sa + q.y * ca) * size + centre;
                return new Vector3(r.x, r.y, z);
            };
            System.Action<Vector2, Vector2, Vector2> tri = (a, bb, c) => FortressBannerTri(b, P(a), P(bb), P(c), col, flutter);
            System.Action<Vector2, float, float, float> ellipse = (c, rx, ry, rot) =>
            {
                const int n = 16;
                float cr = Mathf.Cos(rot), sr = Mathf.Sin(rot);
                for (int i = 0; i < n; i++)
                {
                    float a0 = i / (float)n * Mathf.PI * 2f, a1 = (i + 1) / (float)n * Mathf.PI * 2f;
                    var e0 = new Vector2(Mathf.Cos(a0) * rx, Mathf.Sin(a0) * ry);
                    var e1 = new Vector2(Mathf.Cos(a1) * rx, Mathf.Sin(a1) * ry);
                    tri(c, c + new Vector2(e0.x * cr - e0.y * sr, e0.x * sr + e0.y * cr), c + new Vector2(e1.x * cr - e1.y * sr, e1.x * sr + e1.y * cr));
                }
            };
            ellipse(new Vector2(0f, 0.02f), 0.1f, 0.25f, 0f);       // body
            ellipse(new Vector2(0f, 0.28f), 0.085f, 0.08f, 0f);     // head
            tri(new Vector2(-0.025f, 0.34f), new Vector2(0.025f, 0.34f), new Vector2(0f, 0.41f)); // beak
            // Wings: tapered blades sweeping out and back from the shoulders.
            for (int side = -1; side <= 1; side += 2)
            {
                const int n = 10;
                Vector2 s0 = new Vector2(side * 0.05f, 0.08f), c1 = new Vector2(side * 0.5f, 0.2f), tip = new Vector2(side * 1f, -0.12f);
                Vector2 prevA = Vector2.zero, prevB = Vector2.zero;
                for (int i = 0; i <= n; i++)
                {
                    float t = i / (float)n;
                    Vector2 c = (1f - t) * (1f - t) * s0 + 2f * (1f - t) * t * c1 + t * t * tip;
                    Vector2 d = 2f * (1f - t) * (c1 - s0) + 2f * t * (tip - c1);
                    Vector2 nrm = d.sqrMagnitude > 1e-8f ? new Vector2(-d.y, d.x).normalized : Vector2.up;
                    float half = Mathf.Lerp(0.12f, 0.004f, Mathf.Pow(t, 0.85f));
                    // The trailing edge is fuller than the leading edge (a swept, curved wing).
                    Vector2 a = c + nrm * (half * 0.55f) * side, bb = c - nrm * (half * 1.25f) * side;
                    if (i > 0)
                    {
                        tri(prevA, a, bb);
                        tri(prevA, bb, prevB);
                    }
                    prevA = a; prevB = bb;
                }
            }
            // The forked tail.
            tri(new Vector2(-0.08f, -0.16f), new Vector2(0.08f, -0.16f), new Vector2(0f, -0.34f));
            for (int side = -1; side <= 1; side += 2)
            {
                tri(new Vector2(side * 0.01f, -0.2f), new Vector2(side * 0.075f, -0.2f), new Vector2(side * 0.24f, -0.68f));
                tri(new Vector2(side * 0.01f, -0.2f), new Vector2(side * 0.24f, -0.68f), new Vector2(side * 0.05f, -0.34f));
            }
        }

        /// <summary>A flat triangle in a banner (facing -Z, any input winding), vertex alpha = flutter at its height.</summary>
        private static void FortressBannerTri(B b, Vector3 a, Vector3 bb, Vector3 c, Color col, System.Func<float, float> flutter)
        {
            // Clockwise as seen from -Z (x right, y up) is front-facing: a positive 2D cross means anticlockwise.
            float cross = (bb.x - a.x) * (c.y - a.y) - (bb.y - a.y) * (c.x - a.x);
            if (Mathf.Abs(cross) < 1e-9f) return;
            if (cross > 0f) { var t = bb; bb = c; c = t; }
            Color ca = col, cb = col, cc = col;
            ca.a = flutter(a.y); cb.a = flutter(bb.y); cc.a = flutter(c.y);
            int i0 = b.Add(a, Vector3.back, ca);
            b.Add(bb, Vector3.back, cb);
            b.Add(c, Vector3.back, cc);
            b.Tri(i0, i0 + 1, i0 + 2);
        }

        private static void FortressBannerDisc(B b, Vector3 c, float r, Color col, float flutter)
        {
            col.a = flutter;
            const int seg = 20;
            int centre = b.Add(c, Vector3.back, col);
            int start = b.V.Count;
            for (int i = 0; i < seg; i++)
            {
                float a = i / (float)seg * Mathf.PI * 2f;
                b.Add(c + new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r, 0f), Vector3.back, col);
            }
            for (int i = 0; i < seg; i++) b.Tri(centre, start + (i + 1) % seg, start + i);
        }

        private static void FortressBannerRect(B b, Vector3 c, float w, float h, float rollDeg, Color col, float flutter)
        {
            col.a = flutter;
            var rot = Quaternion.Euler(0f, 0f, rollDeg);
            Vector3 tl = c + rot * new Vector3(-w * 0.5f, h * 0.5f, 0f), tr = c + rot * new Vector3(w * 0.5f, h * 0.5f, 0f);
            Vector3 br = c + rot * new Vector3(w * 0.5f, -h * 0.5f, 0f), bl = c + rot * new Vector3(-w * 0.5f, -h * 0.5f, 0f);
            int i0 = b.Add(tl, Vector3.back, col), i1 = b.Add(tr, Vector3.back, col), i2 = b.Add(br, Vector3.back, col), i3 = b.Add(bl, Vector3.back, col);
            b.Tri(i0, i1, i2);
            b.Tri(i0, i2, i3);
        }

        /// <summary>
        /// The Hush Sentry (concept sheets hush_sentry_*, definitive: hush_sentry_turnaround_parts.png): a floating
        /// hooded wraith. Outer hood with a bent tip and a pale sun-circle glyph on each side, a trimmed opening and
        /// a violet inner hood round a black void with two glowing white eyes; a cowl with a bronze disc brooch and
        /// tassels; a dark violet robe under three ragged violet cape layers (shoulder, hip, hem) fading to
        /// lavender; bell sleeves with ragged cuffs, bandaged forearms and long grey clawed hands; a gold-edged
        /// tabard with the circle glyph; a brown leather double belt with a ring and a brass lantern at the left
        /// hip; and a hem that thins into smoke (particles, added at runtime by HushSentry).
        /// </summary>
        private static FortressSentryParts FortressSentryBuild(Mats m)
        {
            var p = new FortressSentryParts();
            var id = Quaternion.identity;
            // Colours from the definitive turnaround (hush_sentry_turnaround_parts.png): a dark violet-navy robe
            // under three ragged violet cape layers fading to lavender, gold-beige trim and glyphs.
            Color robe = new Color(0.5f, 0.44f, 0.62f), robeD = new Color(0.24f, 0.21f, 0.34f);
            Color vio = new Color(0.45f, 0.3f, 0.62f), vioD = new Color(0.22f, 0.16f, 0.33f), lav = new Color(0.7f, 0.64f, 0.8f);
            Color trim = new Color(0.84f, 0.74f, 0.52f), skin = new Color(0.62f, 0.62f, 0.66f), claw = new Color(0.28f, 0.27f, 0.31f), wrap = new Color(0.74f, 0.72f, 0.68f);

            // ---------------------------------------------------------- the robe, hood and sleeves (one sculpt)
            var s = new CreatureShape(0.035f);
            s.Capsule(CV(0f, 0.7f, 0f), CV(0f, 1.3f, 0f), 0.3f, 0.2f, robeD, 0f);                          // body under the capelet
            s.Capsule(CV(0f, 0.44f, 0f), CV(0f, 0.92f, 0f), 0.36f, 0.29f, robeD, 0.1f);                     // skirt top
            s.Ellipsoid(CV(0f, 1.36f, -0.01f), CV(0.36f, 0.15f, 0.27f), id, robe, 0.1f);                   // capelet
            s.Ellipsoid(CV(0f, 1.5f, 0.02f), CV(0.23f, 0.1f, 0.23f), id, robeD, 0.05f);                    // the cowl
            s.Ellipsoid(CV(0f, 1.56f, 0.03f), CV(0.2f, 0.07f, 0.2f), id, robeD, 0.04f);
            s.Ellipsoid(CV(0f, 1.74f, 0f), CV(0.23f, 0.27f, 0.25f), id, robe, 0.08f);                      // hood
            s.Ellipsoid(CV(0f, 1.72f, 0.12f), CV(0.2f, 0.24f, 0.14f), id, robe, 0.05f);                    // hood brim
            s.Capsule(CV(0f, 1.9f, -0.05f), CV(0f, 2.17f, -0.15f), 0.15f, 0.035f, robe, 0.08f);            // the tall point
            s.Capsule(CV(0f, 2.17f, -0.15f), CV(0.1f, 2.22f, -0.12f), 0.035f, 0.02f, vio, 0.03f);          // ...bent over to one side
            s.Capsule(CV(0.1f, 2.22f, -0.12f), CV(0.2f, 2.16f, -0.02f), 0.02f, 0.014f, vio, 0.02f); // soft rounded tip
            var sleeveEnd = new Vector3[2];
            var sleeveDir = new Vector3[2];
            for (int k = 0; k < 2; k++)
            {
                float sx = k == 0 ? -1f : 1f;
                Vector3 sh = CV(sx * 0.27f, 1.39f, 0f), el = CV(sx * 0.5f, 1.13f, 0.06f), en = CV(sx * 0.67f, 0.9f, 0.12f);
                s.Capsule(sh, el, 0.1f, 0.12f, robe, 0.06f);
                s.Capsule(el, en, 0.12f, 0.19f, robe, 0.05f);                                            // the bell
                sleeveEnd[k] = en;
                sleeveDir[k] = (en - el).normalized;
            }
            s.CutEllipsoid(CV(0f, 1.68f, 0.27f), CV(0.15f, 0.2f, 0.17f), id, 0.035f);                      // face opening
            s.CutEllipsoid(CV(0f, 1.7f, 0.12f), CV(0.13f, 0.17f, 0.13f), id, 0.03f);                       // the hollow inside
            for (int k = 0; k < 2; k++)
                s.CutEllipsoid(sleeveEnd[k] + sleeveDir[k] * 0.05f, CV(0.15f, 0.15f, 0.08f), Quaternion.LookRotation(sleeveDir[k]), 0.02f);
            s.ClipPlane(CV(0f, 0.42f, 0f), Vector3.down, 0.03f);                                           // the tatters take over below

            // Paint: violet lining and underlayers, pale trim, swirl glyphs on the hood and capelet.
            s.PaintEllipsoid(CV(0f, 1.7f, 0.1f), CV(0.15f, 0.19f, 0.13f), id, vioD, 0.02f);
            s.PaintEllipsoid(CV(0f, 1.68f, 0.27f), CV(0.19f, 0.24f, 0.08f), id, trim, 0.012f);
            s.PaintEllipsoid(CV(0f, 0.5f, 0f), CV(0.5f, 0.16f, 0.5f), id, vio, 0.08f);
            s.PaintEllipsoid(CV(0f, 1.25f, -0.01f), CV(0.42f, 0.025f, 0.32f), id, trim, 0.01f);
            for (int k = 0; k < 2; k++)
            {
                s.PaintEllipsoid(sleeveEnd[k] + sleeveDir[k] * 0.02f, CV(0.17f, 0.17f, 0.07f), Quaternion.LookRotation(sleeveDir[k]), vio, 0.02f);
                float sx = k == 0 ? -1f : 1f;
                // The pale sun-circle glyph on each side of the outer hood.
                FortressPaintSunGlyph(s, CV(0f, 1.8f, 0f), CV(sx, 0.45f, 0.15f), 0.6f, trim, 0.008f);
            }

            var b = new B();
            s.Mesh(b, 0.016f, 0.05f, 0.35f);

            // ---------------------------------------------------------- long grey clawed hands (fine sculpts)
            for (int k = 0; k < 2; k++)
            {
                float sx = k == 0 ? -1f : 1f;
                var h = new CreatureShape(0.008f);
                Vector3 wrist = sleeveEnd[k] + sleeveDir[k] * 0.14f + Vector3.down * 0.06f; // bandaged forearm shows
                FortressClawHand(h, wrist, new Vector3(sx * 0.35f, -1f, 0.18f), Vector3.forward, skin, claw, wrap);
                h.Mesh(b, 0.005f, 0.012f, 0.3f);
            }
            p.Body = SaveMesh(b.ToMesh("HushSentryRobe"), "HushSentryRobe");

            // ---------------------------------------------------------- cloth: tatters, stole and tab (they sway)
            var c = new B();
            var rng = new System.Random(515);
            float Rnd(float a0, float a1) => a0 + (a1 - a0) * (float)rng.NextDouble();
            // Outer layer of the hem: grey, pointed, longer at the back where the robe trails.
            for (int i = 0; i < 15; i++)
            {
                float a = (i + Rnd(-0.25f, 0.25f)) / 15f * Mathf.PI * 2f;
                Vector3 o = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                float back = Mathf.Clamp01(-o.z);
                Vector3 root = o * 0.31f + Vector3.up * 0.64f;
                Vector3 along = (Vector3.down + o * 0.26f + Vector3.back * (0.25f * back)).normalized;
                Color c0 = (i % 3 == 1) ? vio : robe;
                CastStrip(c, root, along, o, Rnd(0.5f, 0.62f) + back * 0.18f, 0.08f, 0.06f, 0.012f, c0, Color.Lerp(c0, lav, 0.6f), 0.05f, Rnd(0f, 6f), 0f, 0.9f, back * 0.12f);
            }
            // Inner layer: violet, longer, thinning to lavender smoke-pale tips.
            for (int i = 0; i < 12; i++)
            {
                float a = (i + 0.5f + Rnd(-0.2f, 0.2f)) / 12f * Mathf.PI * 2f;
                Vector3 o = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                float back = Mathf.Clamp01(-o.z);
                Vector3 root = o * 0.27f + Vector3.up * 0.5f;
                Vector3 along = (Vector3.down + o * 0.18f + Vector3.back * (0.3f * back)).normalized;
                CastStrip(c, root, along, o, Rnd(0.45f, 0.55f) + back * 0.2f, 0.07f, 0.05f, 0.01f, vioD, lav, 0.06f, Rnd(0f, 6f), 0f, 1f, back * 0.15f);
            }
            // Three ragged violet cape layers (the sheet's "Cape Layers (3)"): the shoulder cape, a middle tier
            // falling to the hips, and the long hem layers above. Lighter at the ragged ends; the gaps between the
            // strips read as the burnt holes. The front stays open for the tabard.
            for (int tier = 0; tier < 2; tier++)
            {
                int count = tier == 0 ? 15 : 13;
                float y = tier == 0 ? 1.31f : 1.13f;
                for (int i = 0; i < count; i++)
                {
                    float a = (i + Rnd(-0.2f, 0.2f)) / count * Mathf.PI * 2f;
                    Vector3 o = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                    if (tier == 1 && (o.z > 0.8f || (o.x < -0.55f && o.z > -0.1f))) continue; // the tabard and the lantern
                    float back = Mathf.Clamp01(-o.z);
                    Vector3 root = tier == 0 ? new Vector3(o.x * 0.33f, y, o.z * 0.24f - 0.01f) : new Vector3(o.x * 0.25f, y, o.z * 0.24f);
                    float len = tier == 0 ? Rnd(0.2f, 0.32f) : Rnd(0.32f, 0.46f) + back * 0.12f;
                    Color c0 = tier == 0 ? (i % 3 == 0 ? robe : vio) : vio;
                    CastStrip(c, root, (Vector3.down + o * (tier == 0 ? 0.4f : 0.3f)).normalized, o, len, tier == 0 ? 0.075f : 0.08f, 0.055f, 0.01f,
                        c0, Color.Lerp(c0, lav, 0.55f), 0.03f, Rnd(0f, 6f), 0f, tier == 0 ? 0.5f : 0.8f, 0.03f + back * 0.05f);
                }
            }
            // Ragged sleeve cuffs, hanging from the bell rims.
            for (int k = 0; k < 2; k++)
            {
                Vector3 d = sleeveDir[k];
                Vector3 e1 = Vector3.Cross(d, Vector3.up).normalized, e2 = Vector3.Cross(e1, d).normalized;
                for (int i = 0; i < 7; i++)
                {
                    float a = (i + 0.5f) / 7f * Mathf.PI * 2f;
                    Vector3 o = e1 * Mathf.Cos(a) + e2 * Mathf.Sin(a);
                    Vector3 root = sleeveEnd[k] + o * 0.15f - d * 0.03f;
                    float under = Mathf.Clamp01(-Vector3.Dot(o, Vector3.up) + 0.4f);
                    Color c0 = (i & 1) == 0 ? robe : vio;
                    CastStrip(c, root, (Vector3.down + d * 0.5f).normalized, o, Rnd(0.22f, 0.3f) + under * 0.2f, 0.07f, 0.05f, 0.01f, c0, Color.Lerp(c0, lav, 0.5f), 0.03f, Rnd(0f, 6f), 0f, 0.8f, 0.03f);
                }
            }
            // The tabard: a lavender panel down the front, conformed to the robe, gold-edged, with the sun-circle glyph
            // and a pointed end.
            Color stole = new Color(0.52f, 0.44f, 0.66f), glyph = trim;
            System.Func<float, float, Vector3> front = (x, t) => CreatureSurface(s, new Vector3(x, Mathf.Lerp(1.4f, 0.52f, t), 0f), Vector3.forward) + Vector3.forward * 0.03f;
            {
                const int n = 14;
                var pts = new Vector3[n]; var w = new float[n]; var th = new float[n]; var cols = new Color[n];
                for (int i = 0; i < n; i++)
                {
                    float t = i / (n - 1f);
                    pts[i] = front(0f, t);
                    w[i] = 0.068f * (t < 0.85f ? 1f : Mathf.Lerp(1f, 0.08f, (t - 0.85f) / 0.15f));
                    th[i] = 0.007f;
                    cols[i] = stole;
                }
                CreatureTube(c, pts, w, th, cols, Vector3.right, 8, 0f, 0.15f, true, true);
            }
            // Gold edges down both sides, meeting at the point.
            foreach (float ex in new[] { -1f, 1f })
            {
                const int n = 16;
                var pts = new Vector3[n]; var w = new float[n]; var th = new float[n]; var cols = new Color[n];
                for (int i = 0; i < n; i++)
                {
                    float t = i / (n - 1f);
                    float half = 0.062f * (t < 0.85f ? 1f : Mathf.Lerp(1f, 0.05f, (t - 0.85f) / 0.15f));
                    pts[i] = front(ex * half, t) + Vector3.forward * 0.006f;
                    w[i] = 0.0055f; th[i] = 0.004f; cols[i] = glyph;
                }
                CreatureTube(c, pts, w, th, cols, Vector3.right, 5, 0f, 0.15f, true, true);
            }
            // The sun-circle glyph (a ring crossed by a long vertical stroke and a short bar) low on the tabard.
            {
                Vector3 gc = front(0f, 0.6f) + Vector3.forward * 0.008f;
                const int n = 28;
                var ring = new Vector3[n]; var w = new float[n]; var th = new float[n]; var cols = new Color[n];
                for (int i = 0; i < n; i++)
                {
                    float a = i / (float)n * Mathf.PI * 2f;
                    ring[i] = gc + new Vector3(Mathf.Cos(a) * 0.04f, Mathf.Sin(a) * 0.045f, 0f);
                    w[i] = 0.005f; th[i] = 0.003f; cols[i] = glyph;
                }
                var ringB = new B();
                CreatureTube(ringB, ring, w, th, cols, Vector3.forward, 5, 0f, 0f, false, false);
                // Close the loop by repeating the first ring point.
                c.Append(ringB, Matrix4x4.identity, Color.white);
                CreatureTube(c, new[] { ring[n - 1], ring[0] }, new[] { 0.005f, 0.005f }, new[] { 0.003f, 0.003f }, new[] { glyph, glyph }, Vector3.forward, 5, 0f, 0f, false, false);
                var stroke = new Vector3[8];
                for (int i = 0; i < stroke.Length; i++) stroke[i] = front(0f, Mathf.Lerp(0.38f, 0.86f, i / 7f)) + Vector3.forward * 0.008f;
                CreatureTube(c, stroke, new[] { 0.004f, 0.004f, 0.004f, 0.004f, 0.004f, 0.004f, 0.004f, 0.002f }, new[] { 0.003f, 0.003f, 0.003f, 0.003f, 0.003f, 0.003f, 0.003f, 0.002f },
                    new[] { glyph, glyph, glyph, glyph, glyph, glyph, glyph, glyph }, Vector3.right, 5, 0f, 0f, true, true);
                CreatureTube(c, new[] { gc + new Vector3(-0.07f, 0f, 0f), gc, gc + new Vector3(0.07f, 0f, 0f) }, new[] { 0.002f, 0.004f, 0.002f }, new[] { 0.003f, 0.003f, 0.003f },
                    new[] { glyph, glyph, glyph }, Vector3.up, 5, 0f, 0f, true, true);
                // The same glyph's top half repeated on the chest of the tabard, small.
                Vector3 gt = front(0f, 0.12f) + Vector3.forward * 0.008f;
                CreatureBall(c, gt, new Vector3(0.012f, 0.012f, 0.004f), Quaternion.identity, glyph, glyph, 8, 5, 0f);
            }
            p.Cloth = SaveMesh(c.ToMesh("HushSentryCloth"), "HushSentryCloth");

            // ---------------------------------------------------------- the void in the hood
            p.Void = SaveMesh(CharEllipsoid(new Vector3(0.13f, 0.17f, 0.1f), 24, 16).ToMesh("HushSentryVoid"), "HushSentryVoid");

            // ---------------------------------------------------------- leather double belt, brass buckle, lantern
            float rx = CreatureSurface(s, CV(0f, 1.04f, 0f), Vector3.right).x;
            float rz = CreatureSurface(s, CV(0f, 1.04f, 0f), Vector3.forward).z;
            rx = Mathf.Clamp(rx, 0.15f, 0.4f);
            rz = Mathf.Clamp(rz, 0.15f, 0.4f);
            var belt = new B();
            belt.Append(CharRing(CV(0f, 1.04f, 0f), Vector3.up, rx + 0.012f, rz + 0.012f, 0.034f, 0.013f, 28), Matrix4x4.identity, Color.white);
            belt.Append(CharRing(CV(0f, 1.0f, 0f), new Vector3(0.2f, 1f, 0f), rx + 0.026f, rz + 0.024f, 0.024f, 0.011f, 28), Matrix4x4.identity, Color.white);
            p.Belt = SaveMesh(belt.ToMesh("HushSentryBelt"), "HushSentryBelt");

            var brass = new B();
            brass.Append(CharRing(CV(0.08f, 1.04f, rz + 0.03f), Vector3.forward, 0.03f, 0.026f, 0.007f, 0.006f, 16), Matrix4x4.identity, Color.white); // buckle
            p.LanternPivot = CV(-rx * 0.93f, 1.03f, rz * 0.38f);
            // The belt ring the lantern hangs from.
            brass.Append(CharRing(p.LanternPivot + Vector3.up * 0.012f, Vector3.right, 0.024f, 0.024f, 0.006f, 0.006f, 16), Matrix4x4.identity, Color.white);
            // The bronze disc brooch on the cowl, with two tassels.
            {
                Vector3 bp = CreatureSurface(s, CV(0f, 1.46f, 0f), Vector3.forward) + Vector3.forward * 0.012f;
                brass.Append(CharEllipsoid(new Vector3(0.042f, 0.042f, 0.01f), 20, 10), Matrix4x4.Translate(bp), Color.white);
                brass.Append(CharRing(bp + Vector3.forward * 0.008f, Vector3.forward, 0.034f, 0.034f, 0.005f, 0.005f, 24), Matrix4x4.identity, Color.white);
                brass.Append(CharEllipsoid(new Vector3(0.014f, 0.014f, 0.008f), 12, 8), Matrix4x4.Translate(bp + Vector3.forward * 0.01f), Color.white);
                foreach (float tx in new[] { -0.014f, 0.014f })
                    brass.Append(CharTube(new[] { bp + new Vector3(tx, -0.04f, 0.004f), bp + new Vector3(tx * 1.1f, -0.1f, 0.02f), bp + new Vector3(tx * 1.2f, -0.16f, 0.03f) },
                        CharFill(Vector3.forward, 3), v => 0.008f * CharCapEnd(v, 0.1f), v => 0.003f, 16, 6), Matrix4x4.identity, Color.white);
            }
            // The lantern (in pivot space, appended into a separate mesh below).
            var lantern = new B();
            lantern.Append(CharRing(CV(0f, -0.025f, 0f), Vector3.forward, 0.022f, 0.022f, 0.005f, 0.005f, 16), Matrix4x4.identity, Color.white);
            lantern.Append(CharLimb(new[] { CV(0f, -0.042f, 0f), CV(0f, -0.072f, 0f) }, 0.005f, 0.005f, Vector3.forward, 0.3f, -1f, 8, 8), Matrix4x4.identity, Color.white);
            lantern.Append(CharLathe(new[] { CV(-0.118f, 0.058f, 0.058f), CV(-0.106f, 0.062f, 0.062f), CV(-0.092f, 0.046f, 0.046f), CV(-0.08f, 0.022f, 0.022f), CV(-0.072f, 0.008f, 0.008f), CV(-0.068f, 0f, 0f) }, 6, 14), Matrix4x4.identity, Color.white);
            for (int i = 0; i < 6; i++)
            {
                float a = (i + 0.5f) / 6f * Mathf.PI * 2f;
                Vector3 o = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 0.047f;
                lantern.Append(CharLimb(new[] { o + Vector3.up * -0.112f, o + Vector3.up * -0.248f }, 0.0045f, 0.0045f, Vector3.forward, 0.2f, -1f, 8, 8), Matrix4x4.identity, Color.white);
                // Crossed bars on alternate faces (the concept's X lattice).
                if ((i & 1) == 0)
                {
                    Vector3 o2 = new Vector3(Mathf.Cos(a + Mathf.PI / 3f), 0f, Mathf.Sin(a + Mathf.PI / 3f)) * 0.047f;
                    lantern.Append(CharLimb(new[] { o + Vector3.up * -0.12f, o2 + Vector3.up * -0.24f }, 0.0028f, 0.0028f, Vector3.forward, 0.2f, -1f, 8, 6), Matrix4x4.identity, Color.white);
                    lantern.Append(CharLimb(new[] { o2 + Vector3.up * -0.12f, o + Vector3.up * -0.24f }, 0.0028f, 0.0028f, Vector3.forward, 0.2f, -1f, 8, 6), Matrix4x4.identity, Color.white);
                }
            }
            lantern.Append(CharLathe(new[] { CV(-0.29f, 0f, 0f), CV(-0.284f, 0.02f, 0.02f), CV(-0.27f, 0.042f, 0.042f), CV(-0.257f, 0.06f, 0.06f), CV(-0.247f, 0.06f, 0.06f), CV(-0.242f, 0.046f, 0.046f) }, 6, 14), Matrix4x4.identity, Color.white);
            lantern.Append(CharEllipsoid(new Vector3(0.008f, 0.014f, 0.008f), 10, 8), Matrix4x4.Translate(CV(0f, -0.3f, 0f)), Color.white);
            p.Brass = SaveMesh(brass.ToMesh("HushSentryBuckle"), "HushSentryBuckle");
            p.LanternMetal = SaveMesh(lantern.ToMesh("HushSentryLantern"), "HushSentryLantern");
            // Glow meshes need opaque white vertex colour (HelixGlow multiplies by vertex alpha).
            var glassB = CharLathe(new[] { CV(-0.246f, 0.041f, 0.041f), CV(-0.238f, 0.043f, 0.043f), CV(-0.122f, 0.043f, 0.043f), CV(-0.114f, 0.039f, 0.039f) }, 6, 10);
            CastWhite(glassB);
            p.LanternGlass = SaveMesh(glassB.ToMesh("HushSentryLanternGlass"), "HushSentryLanternGlass");
            var flameB = CharEllipsoid(new Vector3(0.013f, 0.026f, 0.013f), 12, 10);
            CastWhite(flameB);
            p.LanternFlame = SaveMesh(flameB.ToMesh("HushSentryFlame"), "HushSentryFlame");

            // ---------------------------------------------------------- materials
            p.BodyMat = Mats.Toon("HushSentryRobe", Color.white, vertexColor: true);
            Mats.SetColor(p.BodyMat, "_ShadeColor", new Color(0.6f, 0.57f, 0.78f));
            Mats.SetColor(p.BodyMat, "_OutlineColor", new Color(0.12f, 0.08f, 0.18f));
            Mats.SetFloat(p.BodyMat, "_RimStrength", 0.3f);
            Mats.SetFloat(p.BodyMat, "_AmbientStrength", 0.32f);
            Mats.SetFloat(p.BodyMat, "_BandSoftness", 0.12f);
            Mats.Paint(p.BodyMat, 0.12f, 2.2f);
            p.ClothMat = Mats.Toon("HushSentryCloth", Color.white, vertexColor: true, outline: false);
            Mats.SetColor(p.ClothMat, "_ShadeColor", new Color(0.6f, 0.57f, 0.78f));
            Mats.SetFloat(p.ClothMat, "_BandSoftness", 0.16f);
            Mats.SetFloat(p.ClothMat, "_AmbientStrength", 0.34f);
            Mats.SetFloat(p.ClothMat, "_WindAmount", 0.08f);
            Mats.SetFloat(p.ClothMat, "_WindSpeed", 2.4f);
            p.VoidMat = Mats.Toon("HushSentryVoid", new Color(0.035f, 0.03f, 0.055f), outline: false);
            Mats.SetColor(p.VoidMat, "_ShadeColor", new Color(0.02f, 0.018f, 0.035f));
            Mats.SetFloat(p.VoidMat, "_RimStrength", 0f);
            Mats.SetFloat(p.VoidMat, "_SkyRim", 0f);
            Mats.SetFloat(p.VoidMat, "_AmbientStrength", 0.05f);
            p.LeatherMat = Mats.Toon("HushSentryLeather", new Color(0.44f, 0.29f, 0.19f));
            Mats.Paint(p.LeatherMat, 0.12f, 6f);
            p.BrassMat = Mats.Toon("HushSentryBrass", new Color(0.72f, 0.55f, 0.3f));
            Mats.SetColor(p.BrassMat, "_SpecColor", new Color(1f, 0.9f, 0.7f));
            Mats.SetFloat(p.BrassMat, "_SpecSize", 0.12f);
            Mats.SetFloat(p.BrassMat, "_RimStrength", 0.4f);
            p.GlassMat = CreatureGlowMaterial("HushSentryLanternGlass", new Color(1f, 0.72f, 0.38f), 1.3f, 0.12f, 7f);
            p.EyeHalo = CreatureGlowMaterial("HushSentryEyeHalo", Color.white, 0.35f, 0.1f, 3f);
            Mats.SetFloat(p.EyeHalo, "_FresnelStrength", 0f);
            p.Smoke = CastAlphaMaterial("HushSentrySmoke", 3100);
            return p;
        }

        /// <summary>
        /// Paints the sentry's sun-circle glyph onto a sculpt: a ring round <paramref name="axis"/> (seen from
        /// <paramref name="centre"/>), crossed by a long stroke and a short bar, each marched onto the surface.
        /// </summary>
        private static void FortressPaintSunGlyph(CreatureShape s, Vector3 centre, Vector3 axis, float size, Color col, float width)
        {
            axis.Normalize();
            Vector3 e1 = Vector3.Cross(axis, Mathf.Abs(axis.y) < 0.9f ? Vector3.up : Vector3.right).normalized; // across
            Vector3 e2 = Vector3.Cross(axis, e1).normalized;                                                       // up-ish
            System.Func<float, float, Vector3> on = (x, y) => CreatureSurface(s, centre, (axis + e1 * x + e2 * y).normalized);
            const int n = 18;
            Vector3 prev = on(size * 0.5f, 0f);
            for (int i = 1; i <= n; i++)
            {
                float a = i / (float)n * Mathf.PI * 2f;
                Vector3 hit = on(Mathf.Cos(a) * size * 0.5f, Mathf.Sin(a) * size * 0.5f);
                s.PaintCapsule(prev, hit, width, width, col, width * 0.4f);
                prev = hit;
            }
            for (int i = 0; i < 6; i++)
                s.PaintCapsule(on(0f, Mathf.Lerp(-size, size, i / 6f)), on(0f, Mathf.Lerp(-size, size, (i + 1) / 6f)), width * 0.8f, width * 0.8f, col, width * 0.4f);
            s.PaintCapsule(on(-size * 0.75f, 0f), on(0f, 0f), width * 0.7f, width * 0.7f, col, width * 0.4f);
            s.PaintCapsule(on(0f, 0f), on(size * 0.75f, 0f), width * 0.7f, width * 0.7f, col, width * 0.4f);
        }

        /// <summary>
        /// A long grey clawed hand on a thin wrapped forearm: four long jointed fingers curling to dark claws, and a
        /// thumb on the <paramref name="spread"/> side. <paramref name="along"/> points from the wrist to the fingertips.
        /// </summary>
        private static void FortressClawHand(CreatureShape h, Vector3 wrist, Vector3 along, Vector3 spread, Color skin, Color claw, Color wrap)
        {
            Vector3 a = along.normalized;
            Vector3 f = spread - a * Vector3.Dot(spread, a);
            if (f.sqrMagnitude < 1e-6f) f = Vector3.Cross(a, Vector3.up);
            f.Normalize();
            Vector3 n = Vector3.Cross(f, a).normalized; // the back of the hand
            var rot = Quaternion.LookRotation(n, a);
            h.Capsule(wrist - a * 0.17f, wrist, 0.027f, 0.021f, skin, 0.01f);
            h.Ellipsoid(wrist + a * 0.05f, new Vector3(0.036f, 0.052f, 0.014f), rot, skin, 0.012f);
            for (int i = 0; i < 4; i++)
            {
                float o = i - 1.5f;
                float len = (i == 0 || i == 3) ? 0.85f : 1f;
                Vector3 dir = (a + f * (o * 0.14f)).normalized;
                Vector3 k0 = wrist + a * 0.088f + f * (o * 0.017f);
                Vector3 k1 = k0 + dir * (0.052f * len) - n * 0.004f;
                Vector3 k2 = k1 + (dir - n * 0.35f).normalized * (0.044f * len);
                Vector3 k3 = k2 + (dir - n * 0.9f).normalized * (0.036f * len);
                h.Capsule(k0, k1, 0.0088f, 0.0076f, skin, 0.004f);
                h.Capsule(k1, k2, 0.0076f, 0.0064f, skin, 0.003f);
                h.Capsule(k2, k3, 0.0062f, 0.003f, claw, 0.002f); // claws end in a rounded tip
            }
            Vector3 t0 = wrist + a * 0.03f + f * 0.03f;
            Vector3 t1 = t0 + (a * 0.5f + f * 0.8f - n * 0.25f).normalized * 0.042f;
            Vector3 t2 = t1 + (a - n * 0.6f).normalized * 0.036f;
            h.Capsule(t0, t1, 0.01f, 0.0085f, skin, 0.004f);
            h.Capsule(t1, t2, 0.0075f, 0.0034f, claw, 0.002f);
            // Cloth wraps round the wrist.
            // Bandages wound up the whole forearm (with thin gaps between the turns).
            for (int i = 0; i < 6; i++)
                h.PaintCapsule(wrist - a * (0.015f + i * 0.027f), wrist - a * (0.033f + i * 0.027f), 0.031f, 0.031f, wrap, 0.003f);
        }

        // ------------------------------------------------------------------ islet

        private static void FortressBuildIslet(Transform root, FortressKit k, Mats m)
        {
            var g = FortressGroup("Islet", root);
            var mesh = SaveMesh(FortressIsletMesh(new Vector2(0f, -3f), 32f, 33f), "FortressIslet");
            var islet = MeshObj("Rock", g, mesh, k.Rock, Vector3.zero, Quaternion.identity, Vector3.one);
            islet.gameObject.AddComponent<MeshCollider>().sharedMesh = mesh;

            // Boulders along the strip and round the back, and grey tussocks in the cracks.
            var dress = new B();
            Vector3[] boulders =
            {
                new Vector3(-26f, 0f, -26f), new Vector3(-28.5f, 0f, -14f), new Vector3(27f, 0f, -24f), new Vector3(24f, 0f, -33f),
                new Vector3(-17f, 0f, -33.5f), new Vector3(-27f, 0f, 9f), new Vector3(28f, 0f, 6f), new Vector3(-6f, 0f, 28f), new Vector3(13f, 0f, 27.5f),
            };
            for (int i = 0; i < boulders.Length; i++)
            {
                float sc = RRange(0.9f, 1.8f);
                dress.Append(PM.Rock(i * 3.7f + 1f, new Color(0.56f, 0.57f, 0.6f), new Color(0.3f, 0.31f, 0.35f), 0.35f),
                    Matrix4x4.TRS(boulders[i] + Vector3.up * (FortRock + sc * 0.15f), Quaternion.Euler(0f, RRange(0f, 360f), 0f), Vector3.one * sc), Color.white);
            }
            MeshObj("Boulders", g, SaveMesh(dress.ToMesh("FortressBoulders"), "FortressBoulders"), m.RockMat, Vector3.zero, Quaternion.identity, Vector3.one);

            var rng = new System.Random(77);
            var tufts = new B();
            Vector2[] spots = { V2(-22f, -30f), V2(18f, -34f), V2(-10f, -34f), V2(27f, -15f), V2(-27.5f, -4f), V2(-14f, 27f), V2(20f, 26f), V2(25.5f, 16f) };
            foreach (var sp in spots)
                for (int t = 0; t < 4; t++)
                    tufts.Append(PM.GrassTuft(rng, new Color(0.34f, 0.38f, 0.3f), new Color(0.62f, 0.64f, 0.52f), 7, 0.5f),
                        Matrix4x4.Translate(new Vector3(sp.x + RRange(-1f, 1f), FortRock, sp.y + RRange(-1f, 1f))), Color.white);
            MeshObj("Tussocks", g, SaveMesh(tufts.ToMesh("FortressTussocks"), "FortressTussocks"), m.Grass, Vector3.zero, Quaternion.identity, Vector3.one);
            FortressCliffPlants(g, m, new Vector2(0f, -3f), 32f, 33f);
        }

        /// <summary>One point of the islet's outline at a height (the same formula as FortressIsletMesh's rings).</summary>
        private static Vector2 FortressIsletRing(Vector2 c, float rx, float rz, float th, float y)
        {
            float cx = Mathf.Cos(th), sz = Mathf.Sin(th);
            float R = 1f / Mathf.Pow(Mathf.Pow(Mathf.Abs(cx) / rx, 4f) + Mathf.Pow(Mathf.Abs(sz) / rz, 4f), 0.25f);
            float n1 = Mathf.PerlinNoise(th * 2.1f + 3.3f, 0.5f) - 0.5f;
            float n2 = Mathf.PerlinNoise(th * 9f + 7.1f, y * 0.35f + 1.7f) - 0.5f;
            float flare = (FortRock - y) * 0.3f;
            float rad = R * (1f + n1 * 0.08f) + flare + n2 * 1.6f * Mathf.Clamp01((FortRock - y) / 2f + 0.25f);
            Vector2 p = c + new Vector2(cx, sz) * rad;
            if (y >= 0f && Mathf.Abs(p.x - FortDockX) < 3.6f && p.y < -34.5f) p.y = -34.5f;
            return p;
        }

        /// <summary>
        /// Scrubby wind-bent pines and dark bushes round the islet's rim (kept off the outer strip, the walls and
        /// the dock), grass along the cliff edge and tufts clinging to the ledges below it. Visual only.
        /// </summary>
        private static void FortressCliffPlants(Transform g, Mats m, Vector2 c, float rx, float rz)
        {
            var rng = new System.Random(3131);
            float Rnd(float a, float bb) => a + (bb - a) * (float)rng.NextDouble();
            bool Blocked(Vector2 q)
            {
                if (Mathf.Abs(q.x) < 25.6f && q.y > -23f && q.y < 26.2f) return true;     // walls, buttresses, terrace
                if (Mathf.Abs(q.x) < 26.5f && q.y < -21f) return true;                    // the outer strip (stealth space)
                if (Mathf.Abs(q.x - FortDockX) < 5.5f && q.y < -29f) return true;          // the dock ramp
                return false;
            }
            var pines = new B();
            var grass = new B();
            Color bark0 = new Color(0.3f, 0.23f, 0.18f), bark1 = new Color(0.42f, 0.33f, 0.25f);
            Color needleTop = new Color(0.26f, 0.38f, 0.22f), needleRim = new Color(0.14f, 0.24f, 0.15f);
            const int samples = 64;
            for (int i = 0; i < samples; i++)
            {
                float th = (i + Rnd(-0.3f, 0.3f)) / samples * Mathf.PI * 2f;
                Vector2 rim = FortressIsletRing(c, rx, rz, th, FortRock);
                Vector2 inward = (c - rim).normalized;
                // Grass along the rim (everywhere but the dock notch).
                Vector2 gq = rim + inward * Rnd(0.3f, 0.9f);
                if (!(Mathf.Abs(gq.x - FortDockX) < 4.5f && gq.y < -32f))
                    for (int t = 0; t < 3; t++)
                        grass.Append(PM.GrassTuft(rng, new Color(0.3f, 0.36f, 0.24f), new Color(0.6f, 0.62f, 0.46f), 7, Rnd(0.35f, 0.6f)),
                            Matrix4x4.Translate(new Vector3(gq.x + Rnd(-0.6f, 0.6f), FortRock, gq.y + Rnd(-0.6f, 0.6f))), Color.white);
                // Tufts clinging to the ledge just below, where the cliff steps out.
                Vector2 ledge = FortressIsletRing(c, rx, rz, th, 1.95f);
                if ((ledge - c).magnitude > (rim - c).magnitude + 0.35f && !(Mathf.Abs(ledge.x - FortDockX) < 4.5f && ledge.y < -32f))
                {
                    Vector2 lq = Vector2.Lerp(ledge, rim, 0.45f);
                    grass.Append(PM.GrassTuft(rng, new Color(0.28f, 0.34f, 0.22f), new Color(0.56f, 0.6f, 0.42f), 6, Rnd(0.3f, 0.5f)),
                        Matrix4x4.Translate(new Vector3(lq.x, Mathf.Lerp(1.95f, FortRock, 0.45f) - 0.04f, lq.y)), Color.white);
                }

                Vector2 q = rim + inward * Rnd(1.3f, 2.8f);
                if (Blocked(q) || rng.NextDouble() < 0.35) continue;
                Vector3 at = new Vector3(q.x, FortRock - 0.05f, q.y);
                Vector3 away = new Vector3(-inward.x, 0f, -inward.y);
                if (rng.NextDouble() < 0.55)
                {
                    // A scrubby pine, leaning out over the sea.
                    float h = Rnd(2.2f, 4.3f);
                    var tree = new B();
                    tree.Append(PM.Trunk(h * 0.9f, 0.13f, 0.05f, 0.35f, i * 1.3f, bark0, bark1, 6, 4), Matrix4x4.identity, Color.white);
                    int tiers = h > 3.2f ? 4 : 3;
                    for (int k = 0; k < tiers; k++)
                    {
                        float u = k / (float)tiers;
                        float rad = Mathf.Lerp(h * 0.34f, h * 0.12f, u) * Rnd(0.85f, 1.1f);
                        tree.Append(PM.ConeTier(rad, rad * 1.25f, i * 3.1f + k, needleTop, needleRim, 8),
                            Matrix4x4.TRS(new Vector3(Rnd(-0.1f, 0.1f), Mathf.Lerp(h * 0.32f, h * 0.82f, u), Rnd(-0.1f, 0.1f)), Quaternion.Euler(0f, Rnd(0f, 360f), 0f), Vector3.one),
                            Color.white);
                    }
                    var lean = Quaternion.AngleAxis(Rnd(4f, 11f), Vector3.Cross(Vector3.up, away).normalized) * Quaternion.Euler(0f, Rnd(0f, 360f), 0f);
                    pines.Append(tree, Matrix4x4.TRS(at, lean, Vector3.one), Color.white);
                }
                else
                {
                    float s = Rnd(0.55f, 1.05f);
                    pines.Append(PM.Blob(i * 2.3f + 5f, new Color(0.26f, 0.36f, 0.2f), new Color(0.12f, 0.19f, 0.12f), 0.3f, 1),
                        Matrix4x4.TRS(at + Vector3.up * (s * 0.35f), Quaternion.Euler(0f, Rnd(0f, 360f), 0f), new Vector3(s * 1.2f, s * 0.8f, s)), Sway(0.2f));
                }
            }
            MeshObj("Cliff Pines", g, SaveMesh(pines.ToMesh("FortressCliffPines"), "FortressCliffPines"), m.Foliage, Vector3.zero, Quaternion.identity, Vector3.one);
            MeshObj("Cliff Grass", g, SaveMesh(grass.ToMesh("FortressCliffGrass"), "FortressCliffGrass"), m.Grass, Vector3.zero, Quaternion.identity, Vector3.one);
        }

        /// <summary>
        /// The sea stack: a squarish, lumpy rock column from the sea bed up to a flat top at FortRock, flaring
        /// out below the waterline, with a notch cut straight where the dock ramp comes up. Smooth-shaded cliff,
        /// separate flat top (so the edge stays crisp), vertex-coloured: wet dark foot, barnacles, lichen.
        /// </summary>
        private static Mesh FortressIsletMesh(Vector2 c, float rx, float rz)
        {
            const int N = 96, K = 10;
            float[] ys = { -10f, -6.5f, -3.5f, -1.2f, 0.3f, 1.2f, 1.95f, FortRock };
            var verts = new List<Vector3>();
            var cols = new List<Color>();
            var tris = new List<int>();
            var top = new Vector2[N];

            for (int r = 0; r < ys.Length; r++)
            {
                float y = ys[r];
                for (int i = 0; i < N; i++)
                {
                    float th = i / (float)N * Mathf.PI * 2f;
                    float cx = Mathf.Cos(th), sz = Mathf.Sin(th);
                    float R = 1f / Mathf.Pow(Mathf.Pow(Mathf.Abs(cx) / rx, 4f) + Mathf.Pow(Mathf.Abs(sz) / rz, 4f), 0.25f);
                    float n1 = Mathf.PerlinNoise(th * 2.1f + 3.3f, 0.5f) - 0.5f;          // broad bays
                    float n2 = Mathf.PerlinNoise(th * 9f + 7.1f, y * 0.35f + 1.7f) - 0.5f; // ledges, different per height
                    float flare = (FortRock - y) * 0.3f;
                    float rad = R * (1f + n1 * 0.08f) + flare + n2 * 1.6f * Mathf.Clamp01((FortRock - y) / 2f + 0.25f);
                    Vector2 p = c + new Vector2(cx, sz) * rad;
                    // The dock notch: a straight face behind the ramp (above the waterline).
                    if (y >= 0f && Mathf.Abs(p.x - FortDockX) < 3.6f && p.y < -34.5f) p.y = -34.5f;
                    if (r == ys.Length - 1) top[i] = p;
                    verts.Add(new Vector3(p.x, y, p.y));
                    cols.Add(FortressCliffColour(y, th, n2));
                }
            }
            for (int r = 0; r < ys.Length - 1; r++)
                for (int i = 0; i < N; i++)
                {
                    int j = (i + 1) % N;
                    int p0 = r * N + i, p1 = r * N + j, p2 = (r + 1) * N + i, p3 = (r + 1) * N + j;
                    tris.Add(p0); tris.Add(p2); tris.Add(p1);
                    tris.Add(p1); tris.Add(p2); tris.Add(p3);
                }

            // Flat top: concentric rings toward the middle (they carry the colour variation).
            int capStart = verts.Count;
            for (int kk = 0; kk < K; kk++)
            {
                float s = 1f - kk / (float)K;
                for (int i = 0; i < N; i++)
                {
                    Vector2 p = c + (top[i] - c) * s;
                    verts.Add(new Vector3(p.x, FortRock, p.y));
                    cols.Add(FortressCapColour(p));
                }
            }
            int centreIdx = verts.Count;
            verts.Add(new Vector3(c.x, FortRock, c.y));
            cols.Add(FortressCapColour(c));
            for (int kk = 0; kk < K - 1; kk++)
                for (int i = 0; i < N; i++)
                {
                    int j = (i + 1) % N;
                    int o0 = capStart + kk * N + i, o1 = capStart + kk * N + j, i0 = capStart + (kk + 1) * N + i, i1 = capStart + (kk + 1) * N + j;
                    tris.Add(o0); tris.Add(i0); tris.Add(o1);
                    tris.Add(o1); tris.Add(i0); tris.Add(i1);
                }
            for (int i = 0; i < N; i++)
            {
                int a = capStart + (K - 1) * N + i, bb = capStart + (K - 1) * N + (i + 1) % N;
                tris.Add(a); tris.Add(centreIdx); tris.Add(bb);
            }

            var mesh = new Mesh { name = "FortressIslet" };
            mesh.SetVertices(verts);
            mesh.SetColors(cols);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Color FortressCliffColour(float y, float th, float n)
        {
            Color slate = new Color(0.5f, 0.51f, 0.54f), dark = new Color(0.32f, 0.33f, 0.36f), wet = new Color(0.2f, 0.22f, 0.24f);
            Color lichen = new Color(0.56f, 0.6f, 0.46f), barnacle = new Color(0.72f, 0.7f, 0.64f);
            float v = Mathf.PerlinNoise(th * 13f + 0.3f, y * 0.6f + 0.7f);
            Color col = Color.Lerp(dark, slate, v);
            if (y < 0.9f) col = Color.Lerp(wet, col, Mathf.Clamp01(Mathf.InverseLerp(-1.5f, 0.9f, y)) * 0.7f);
            if (y > -0.4f && y < 0.7f) col = Color.Lerp(col, barnacle, 0.4f * Mathf.PerlinNoise(th * 31f, 2f));
            if (y > 1.5f) col = Color.Lerp(col, lichen, 0.35f * Mathf.PerlinNoise(th * 7f, 5f + n));
            col.a = 1f;
            return col;
        }

        private static Color FortressCapColour(Vector2 p)
        {
            Color rock = new Color(0.52f, 0.53f, 0.55f), dark = new Color(0.4f, 0.41f, 0.44f);
            Color lichen = new Color(0.55f, 0.6f, 0.44f), moss = new Color(0.36f, 0.45f, 0.28f);
            Color col = Color.Lerp(dark, rock, Mathf.PerlinNoise(p.x * 0.21f + 5f, p.y * 0.21f + 9f));
            col = Color.Lerp(col, lichen, 0.45f * Mathf.Clamp01(Mathf.PerlinNoise(p.x * 0.11f + 2f, p.y * 0.11f) * 1.6f - 0.6f));
            col = Color.Lerp(col, moss, 0.4f * Mathf.Clamp01(Mathf.PerlinNoise(p.x * 0.07f + 11f, p.y * 0.07f + 3f) * 1.8f - 0.9f));
            col.a = 1f;
            return col;
        }

        // ------------------------------------------------------------------ dock

        private static void FortressBuildDock(Transform root, FortressKit k, Mats m)
        {
            var g = FortressGroup("Dock", root);
            const float x0 = FortDockX - 1.5f, x1 = FortDockX + 1.5f, zEnd = -52f, zLand = -42f, deck = 1.0f;

            // Planks across the pier, one mesh; one collider from below the waterline (so the boat bumps it).
            var planks = new B();
            for (float z = zEnd + 0.16f; z < zLand; z += 0.32f)
            {
                float sh = 0.9f + 0.18f * Mathf.PerlinNoise(z * 3.1f, 0.4f);
                var top = new Color(0.62f, 0.55f, 0.46f) * sh; top.a = 1f;
                var bot = new Color(0.4f, 0.35f, 0.29f); bot.a = 1f;
                planks.Append(PM.Box(new Vector3(3.1f + RRange(-0.06f, 0.06f), 0.09f, 0.29f), top, bot),
                    Matrix4x4.TRS(new Vector3(FortDockX + RRange(-0.04f, 0.04f), deck - 0.045f, z), Quaternion.Euler(0f, RRange(-1f, 1f), 0f), Vector3.one), Color.white);
            }
            MeshObj("Deck Planks", g, SaveMesh(planks.ToMesh("FortressDeck"), "FortressDeck"), k.Painted, Vector3.zero, Quaternion.identity, Vector3.one);
            FortressCollider("Deck Collider", g, new Vector3(x0, -1f, zEnd), new Vector3(x1, deck, zLand));
            for (int s = -1; s <= 1; s += 2)
                FortressBox("Stringer", g, new Vector3(FortDockX + s * 1.55f - 0.1f, deck - 0.35f, zEnd), new Vector3(FortDockX + s * 1.55f + 0.1f, deck - 0.09f, zLand), m.WoodDark, false);
            for (float z = zEnd + 0.3f; z <= zLand; z += 2.5f)
                for (int s = -1; s <= 1; s += 2)
                {
                    Prim(PrimitiveType.Cylinder, "Pile", g, new Vector3(FortDockX + s * 1.6f, (deck + 0.35f - 4f) * 0.5f, z), new Vector3(0.26f, (deck + 0.35f + 4f) * 0.5f, 0.26f), m.WoodDark);
                    // Rope lashing near the top of each pile.
                    Prim(PrimitiveType.Cylinder, "Lashing", g, new Vector3(FortDockX + s * 1.6f, deck - 0.2f, z), new Vector3(0.29f, 0.06f, 0.29f), m.Sail);
                }
            // Iron bollards at the end.
            for (int s = -1; s <= 1; s += 2)
            {
                Prim(PrimitiveType.Cylinder, "Bollard", g, new Vector3(FortDockX + s * 1.1f, deck + 0.22f, zEnd + 0.6f), new Vector3(0.22f, 0.22f, 0.22f), k.Iron, collider: true);
                Prim(PrimitiveType.Cylinder, "Bollard Cap", g, new Vector3(FortDockX + s * 1.1f, deck + 0.46f, zEnd + 0.6f), new Vector3(0.3f, 0.04f, 0.3f), k.Iron);
            }

            // Stone ramp up the notch to the islet top, with low curbs.
            FortressWedge("Dock Ramp", g, x0, x1, zLand, deck, -34f, FortT0, -1f, k.Slate);
            for (int s = -1; s <= 1; s += 2)
            {
                float x = FortDockX + s * 1.68f;
                FortressSloped("Ramp Curb", g, new Vector3(x, deck, zLand), new Vector3(x, FortT0, -34.6f), 0.36f, 0.55f, k.SlateDark, true);
            }
        }

        // ------------------------------------------------------------------ tier 0: curtain walls, courtyard

        private static void FortressBuildWalls(Transform root, FortressKit k, Mats m)
        {
            var g = FortressGroup("Curtain Walls", root);
            const float zo = -21.6f, zi = -20f, wb = 1.5f;

            // Front wall: solid stretches, the crawl culvert (0.85 m high) and the gate (3.8 m high).
            FortressBox("Front Wall West", g, new Vector3(-24f, wb, zo), new Vector3(-14.6f, FortT1, zi), k.Slate);
            FortressBox("Culvert Lintel", g, new Vector3(-14.6f, FortRock + 0.85f, zo), new Vector3(-13.4f, FortT1, zi), k.Slate);
            FortressBox("Front Wall Middle", g, new Vector3(-13.4f, wb, zo), new Vector3(4f, FortT1, zi), k.Slate);
            FortressBox("Gate Lintel", g, new Vector3(4f, FortRock + 3.8f, zo), new Vector3(8f, FortT1, zi), k.Slate);
            FortressBox("Front Wall East", g, new Vector3(8f, wb, zo), new Vector3(24f, FortT1, zi), k.Slate);
            // Side walls back to the terrace.
            FortressBox("West Wall", g, new Vector3(-24f, wb, zi), new Vector3(-22.4f, FortT1, 4f), k.Slate);
            FortressBox("East Wall", g, new Vector3(22.4f, wb, zi), new Vector3(24f, FortT1, 4f), k.Slate);

            // Dark plinth course along the foot of the walls, and a string course under the battlements.
            FortressBox("Plinth", g, new Vector3(-24.15f, FortRock - 0.2f, zo - 0.15f), new Vector3(-14.6f, FortRock + 0.5f, zo), k.SlateDark, false);
            FortressBox("Plinth", g, new Vector3(-13.4f, FortRock - 0.2f, zo - 0.15f), new Vector3(4f, FortRock + 0.5f, zo), k.SlateDark, false);
            FortressBox("Plinth", g, new Vector3(8f, FortRock - 0.2f, zo - 0.15f), new Vector3(24.15f, FortRock + 0.5f, zo), k.SlateDark, false);
            FortressBox("String Course", g, new Vector3(-24.15f, FortT1 - 0.55f, zo - 0.12f), new Vector3(24.15f, FortT1 - 0.3f, zo), k.SlateDark, false);

            // Battlements: merlons on the outer edges (visual) with one invisible rail per stretch, a gap for the ladder.
            System.Func<Vector3, bool> ladderGap = p => p.z < -21f && Mathf.Abs(p.x + 19f) < 1.1f;
            FortressMerlons(g, new Vector3(-23.6f, FortT1, zo + 0.25f), new Vector3(23.6f, FortT1, zo + 0.25f), true, k.SlateDark, ladderGap);
            FortressMerlons(g, new Vector3(-23.75f, FortT1, -20.6f), new Vector3(-23.75f, FortT1, 3.6f), false, k.SlateDark, null);
            FortressMerlons(g, new Vector3(23.75f, FortT1, -20.6f), new Vector3(23.75f, FortT1, 3.6f), false, k.SlateDark, null);
            FortressCollider("Rail Front West", g, new Vector3(-24f, FortT1, zo), new Vector3(-20.1f, FortT1 + 1f, zo + 0.5f));
            FortressCollider("Rail Front East", g, new Vector3(-17.9f, FortT1, zo), new Vector3(24f, FortT1 + 1f, zo + 0.5f));
            FortressCollider("Rail West", g, new Vector3(-24f, FortT1, zo), new Vector3(-23.5f, FortT1 + 1f, 4f));
            FortressCollider("Rail East", g, new Vector3(23.5f, FortT1, zo), new Vector3(24f, FortT1 + 1f, 4f));

            // Ladder from the outer strip up the front wall to the wall-walk.
            FortressLadder(g, k, "Wall Ladder", new Vector3(-19f, FortRock, zo), 0f, FortT1 - FortRock);

            // The culvert: an old drain through the wall, its grate bent open. Crouch to crawl through.
            var crawl = new GameObject("Culvert Crawl Space");
            crawl.transform.SetParent(g, false);
            crawl.transform.localPosition = new Vector3(-14f, FortRock + 0.7f, (zo + zi) * 0.5f);
            crawl.AddComponent<CrawlSpace>().size = new Vector3(1.3f, 1.4f, 3.4f);
            var bar = Prim(PrimitiveType.Cylinder, "Bent Grate Bar", g, new Vector3(-14.45f, FortRock + 0.5f, zo - 0.05f), new Vector3(0.05f, 0.42f, 0.05f), k.Iron);
            bar.localRotation = Quaternion.Euler(-35f, 0f, 12f);
            bar = Prim(PrimitiveType.Cylinder, "Bent Grate Bar", g, new Vector3(-13.55f, FortRock + 0.5f, zo - 0.05f), new Vector3(0.05f, 0.42f, 0.05f), k.Iron);
            bar.localRotation = Quaternion.Euler(-30f, 0f, -15f);
            FortressBox("Culvert Sill", g, new Vector3(-14.8f, FortRock - 0.1f, zo - 0.35f), new Vector3(-13.2f, FortRock + 0.05f, zo), k.SlateDark, false);

            // The gate: a big arched portal between two towers, a raised iron portcullis inside the arch, torches,
            // banners (FortressBuildGate, visual only: no new colliders), and two heavy doors swung back inside.
            FortressBuildGate(g, k, m);
            for (int s = -1; s <= 1; s += 2)
            {
                var door = Prim(PrimitiveType.Cube, "Gate Door", g, new Vector3(6f + s * 2.35f, FortRock + 1.8f, zi + 1.05f), new Vector3(0.16f, 3.6f, 1.95f), m.WoodDark, collider: true);
                door.localRotation = Quaternion.Euler(0f, s * 8f, 0f);
                for (int bnd = 0; bnd < 3; bnd++)
                    Prim(PrimitiveType.Cube, "Door Strap", door, new Vector3(0f, -0.35f + bnd * 0.33f, 0f), new Vector3(1.15f, 0.025f, 1.02f), k.Iron, local: true);
            }

            // Courtyard paving.
            FortressBox("Courtyard Paving", g, new Vector3(-22.4f, FortRock - 0.2f, zi), new Vector3(22.4f, FortT0, 4f), k.Paving);
            FortressBox("Gate Threshold", g, new Vector3(4f, FortRock - 0.2f, zo), new Vector3(8f, FortRock + 0.05f, zi), k.Paving);

            // Banners on the outer face of the front wall (by the culvert and toward the west end); the ones
            // flanking the gate hang on its towers (FortressBuildGate).
            foreach (float x in new[] { -8f, 18.2f })
                FortressBannerAt(g, k, new Vector3(x, FortT1 - 0.75f, zo - 0.13f), 0f);

            // Crates in the courtyard and on the strip: cover to crouch behind.
            FortressCrate(g, m, new Vector3(-9f, FortT0, -11f), 1.2f, 15f);
            FortressCrate(g, m, new Vector3(10.5f, FortT0, -10.5f), 1.25f, -10f);
            FortressCrate(g, m, new Vector3(10.5f, FortT0 + 1.25f, -10.5f), 0.85f, 25f);
            FortressCrate(g, m, new Vector3(13f, FortT0, 1.8f), 1.3f, 5f);
            FortressCrate(g, m, new Vector3(3f, FortRock, -25f), 1.2f, 30f);
            FortressCrate(g, m, new Vector3(-6f, FortRock, -27.5f), 1.1f, -20f);
            FortressCrate(g, m, new Vector3(-7.1f, FortRock, -27.3f), 0.9f, 10f);
        }

        // ------------------------------------------------------------------ tier 1: the rampart terrace

        private static void FortressBuildTerrace(Transform root, FortressKit k, Mats m)
        {
            var g = FortressGroup("Rampart Terrace", root);
            FortressBox("Terrace", g, new Vector3(-24f, 1.5f, 4f), new Vector3(24f, FortT1, 25f), k.Slate);
            FortressBox("Terrace String Course", g, new Vector3(-22.4f, FortT1 - 0.5f, 3.88f), new Vector3(22.4f, FortT1 - 0.25f, 4f), k.SlateDark, false);

            // Parapets: low walls (crouch behind them) with gaps for the ladder, the ramp and the wall-walks.
            const float ph = 0.9f;
            FortressBox("Parapet", g, new Vector3(-22.4f, FortT1, 4f), new Vector3(-12.8f, FortT1 + ph, 4.4f), k.SlateDark);
            FortressBox("Parapet", g, new Vector3(-11.2f, FortT1, 4f), new Vector3(16.3f, FortT1 + ph, 4.4f), k.SlateDark);
            FortressBox("Parapet", g, new Vector3(20.2f, FortT1, 4f), new Vector3(22.4f, FortT1 + ph, 4.4f), k.SlateDark);
            FortressBox("Parapet", g, new Vector3(-24f, FortT1, 4f), new Vector3(-23.6f, FortT1 + ph, 25f), k.SlateDark);
            FortressBox("Parapet", g, new Vector3(23.6f, FortT1, 4f), new Vector3(24f, FortT1 + ph, 25f), k.SlateDark);
            FortressBox("Parapet", g, new Vector3(-23.6f, FortT1, 24.6f), new Vector3(23.6f, FortT1 + ph, 25f), k.SlateDark);
            FortressMerlons(g, new Vector3(-23.8f, FortT1 + ph, 5f), new Vector3(-23.8f, FortT1 + ph, 24.4f), false, k.SlateDark, null, 0.5f);
            FortressMerlons(g, new Vector3(23.8f, FortT1 + ph, 5f), new Vector3(23.8f, FortT1 + ph, 24.4f), false, k.SlateDark, null, 0.5f);

            // Ladder up the terrace's front face from the courtyard.
            FortressLadder(g, k, "Terrace Ladder", new Vector3(-12f, FortT0, 4f), 0f, FortT1 - FortT0);

            // The long ramp up the east side of the courtyard, with curbs.
            FortressWedge("Terrace Ramp", g, 16.5f, 20f, -12f, FortT0, 4f, FortT1, FortRock - 0.2f, k.Slate);
            FortressSloped("Ramp Curb", g, new Vector3(16.35f, FortT0, -12f), new Vector3(16.35f, FortT1, 4f), 0.3f, 0.6f, k.SlateDark, true);
            FortressSloped("Ramp Curb", g, new Vector3(20.15f, FortT0, -12f), new Vector3(20.15f, FortT1, 4f), 0.3f, 0.6f, k.SlateDark, true);

            // Banners on the terrace's front face (they hang over the courtyard).
            foreach (float x in new[] { -4f, 8f })
                FortressBannerAt(g, k, new Vector3(x, FortT1 - 0.6f, 3.9f), 0f);

            // Crates on the terrace.
            FortressCrate(g, m, new Vector3(-7.5f, FortT1, 6.5f), 1.15f, 12f);
            FortressCrate(g, m, new Vector3(-20.5f, FortT1, 13.5f), 1.2f, -8f);
            FortressCrate(g, m, new Vector3(21.8f, FortT1, 23f), 1.1f, 20f);
        }

        // ------------------------------------------------------------------ tier 2: the keep, the beacon, the jar

        private static void FortressBuildKeep(Transform root, FortressKit k, Mats m, out SongJar jar)
        {
            var g = FortressGroup("Keep", root);
            FortressBox("Keep", g, new Vector3(-9f, FortT1 - 0.1f, 10f), new Vector3(9f, FortT2, 24f), k.Slate);
            FortressBox("Keep Plinth", g, new Vector3(-9.15f, FortT1 - 0.1f, 9.85f), new Vector3(9.15f, FortT1 + 0.6f, 24.15f), k.SlateDark, false);
            FortressBox("Keep String Course", g, new Vector3(-9.15f, FortT2 - 0.55f, 9.85f), new Vector3(9.15f, FortT2 - 0.3f, 24.15f), k.SlateDark, false);
            // Arrow slits (dark recesses) on the front face.
            foreach (float x in new[] { -6f, -2f, 2f, 6f })
                Prim(PrimitiveType.Cube, "Slit", g, new Vector3(x, FortT1 + 3.2f, 9.97f), new Vector3(0.22f, 1.3f, 0.08f), m.Eye);

            // The ramp along the keep's west face, and its landing at the top.
            FortressWedge("Keep Ramp", g, -13f, -9.05f, 6f, FortT1, 22f, FortT2, FortT1 - 0.1f, k.Slate);
            FortressSloped("Ramp Curb", g, new Vector3(-13.15f, FortT1, 6f), new Vector3(-13.15f, FortT2, 22f), 0.3f, 0.7f, k.SlateDark, true);
            FortressSloped("Ramp Curb", g, new Vector3(-8.9f, FortT1, 6f), new Vector3(-8.9f, FortT1 + 1.5f, 10f), 0.3f, 0.6f, k.SlateDark, true);
            FortressBox("Ramp Landing", g, new Vector3(-13.3f, FortT1 - 0.1f, 22f), new Vector3(-9f, FortT2, 24f), k.Slate);
            FortressBox("Landing Parapet", g, new Vector3(-13.3f, FortT2, 22f), new Vector3(-12.9f, FortT2 + 0.9f, 24f), k.SlateDark);
            FortressBox("Landing Parapet", g, new Vector3(-12.9f, FortT2, 23.6f), new Vector3(-9f, FortT2 + 0.9f, 24f), k.SlateDark);

            // Roof parapets with gaps for the ramp landing (west, back) and the ladder (east).
            const float ph = 0.9f;
            FortressBox("Roof Parapet", g, new Vector3(-9f, FortT2, 10f), new Vector3(9f, FortT2 + ph, 10.4f), k.SlateDark);
            FortressBox("Roof Parapet", g, new Vector3(-9f, FortT2, 10.4f), new Vector3(-8.6f, FortT2 + ph, 22f), k.SlateDark);
            FortressBox("Roof Parapet", g, new Vector3(-9f, FortT2, 23.6f), new Vector3(9f, FortT2 + ph, 24f), k.SlateDark);
            FortressBox("Roof Parapet", g, new Vector3(8.6f, FortT2, 10.4f), new Vector3(9f, FortT2 + ph, 14.2f), k.SlateDark);
            FortressBox("Roof Parapet", g, new Vector3(8.6f, FortT2, 15.8f), new Vector3(9f, FortT2 + ph, 23.6f), k.SlateDark);
            FortressMerlons(g, new Vector3(-8.2f, FortT2 + ph, 10.2f), new Vector3(8.2f, FortT2 + ph, 10.2f), true, k.SlateDark, null, 0.5f);

            // Ladder up the keep's east face from the terrace.
            FortressLadder(g, k, "Keep Ladder", new Vector3(9f, FortT1, 15f), -90f, FortT2 - FortT1);

            // Banners on the keep's front face.
            foreach (float x in new[] { -5f, 5f })
                FortressBannerAt(g, k, new Vector3(x, FortT2 - 0.8f, 9.82f), 0f);

            // Silent bells on two frames, each bell gagged with grey cloth.
            var bells = new List<Transform>();
            bells.Add(FortressBellFrame(g, k, m, new Vector3(-6.8f, FortT2, 15.2f)));
            bells.Add(FortressBellFrame(g, k, m, new Vector3(6.6f, FortT2, 19.6f)));

            // The beacon: four slender pillars round the jar carrying an iron cage with the grey orb of silence.
            Vector3 jc = new Vector3(0f, FortT2, 17f);
            foreach (var off in new[] { new Vector3(-1.7f, 0f, -1.7f), new Vector3(1.7f, 0f, -1.7f), new Vector3(-1.7f, 0f, 1.7f), new Vector3(1.7f, 0f, 1.7f) })
            {
                FortressBox("Beacon Pillar", g, jc + off + new Vector3(-0.24f, 0f, -0.24f), jc + off + new Vector3(0.24f, 9f, 0.24f), k.SlateDark);
                FortressBox("Pillar Foot", g, jc + off + new Vector3(-0.36f, 0f, -0.36f), jc + off + new Vector3(0.36f, 0.45f, 0.36f), k.Slate, false);
            }
            for (int s = -1; s <= 1; s += 2)
            {
                FortressBox("Beacon Beam", g, jc + new Vector3(-2f, 8.6f, s * 1.7f - 0.22f), jc + new Vector3(2f, 9f, s * 1.7f + 0.22f), k.SlateDark, false);
                FortressBox("Beacon Beam", g, jc + new Vector3(s * 1.7f - 0.22f, 8.6f, -2f), jc + new Vector3(s * 1.7f + 0.22f, 9f, 2f), k.SlateDark, false);
            }
            var roofCap = new B();
            roofCap.Append(PM.Spike(2.9f, 2.2f, new Color(0.3f, 0.31f, 0.35f), new Color(0.46f, 0.47f, 0.5f), 4), Matrix4x4.Rotate(Quaternion.Euler(0f, 45f, 0f)), Color.white);
            MeshObj("Beacon Cap", g, SaveMesh(roofCap.ToMesh("FortressBeaconCap"), "FortressBeaconCap"), k.Painted, jc + Vector3.up * 9f, Quaternion.identity, Vector3.one);
            // Cage bars round the orb, hanging from the beams.
            for (int i = 0; i < 6; i++)
            {
                float a = i / 6f * Mathf.PI * 2f;
                Prim(PrimitiveType.Cylinder, "Cage Bar", g, jc + new Vector3(Mathf.Cos(a) * 0.95f, 7.95f, Mathf.Sin(a) * 0.95f), new Vector3(0.05f, 0.7f, 0.05f), k.Iron);
            }
            Prim(PrimitiveType.Cylinder, "Cage Chain", g, jc + Vector3.up * 8.8f, new Vector3(0.06f, 0.2f, 0.06f), k.Iron);
            var orbRoot = new GameObject("Beacon Orb").transform;
            orbRoot.SetParent(g, false);
            orbRoot.localPosition = jc + Vector3.up * 7.95f;
            var orb = Prim(PrimitiveType.Sphere, "Silence Orb", orbRoot, Vector3.zero, Vector3.one * 1.15f, k.Silence);
            var halo = Prim(PrimitiveType.Sphere, "Silence Halo", orbRoot, Vector3.zero, Vector3.one * 2.3f, k.SilenceHalo);
            CreatureNoShadow(orb); CreatureNoShadow(halo);
            var beaconLight = new GameObject("Beacon Light").AddComponent<Light>();
            beaconLight.transform.SetParent(orbRoot, false);
            beaconLight.type = LightType.Point;
            beaconLight.color = new Color(0.6f, 0.6f, 0.7f);
            beaconLight.intensity = 1.6f;
            beaconLight.range = 14f;

            // The plinth and the jar.
            FortressBox("Jar Plinth", g, jc + new Vector3(-0.6f, 0f, -0.6f), jc + new Vector3(0.6f, 1f, 0.6f), k.Slate);
            FortressBox("Plinth Cap", g, jc + new Vector3(-0.7f, 0.92f, -0.7f), jc + new Vector3(0.7f, 1.02f, 0.7f), k.SlateDark, false);
            var jarGo = new GameObject("Song Jar");
            jarGo.transform.SetParent(g, false);
            jarGo.transform.localPosition = jc + Vector3.up * 1.02f;
            var glass = MeshObj("Glass", jarGo.transform, k.Jar, k.JarGlass, Vector3.zero, Quaternion.identity, Vector3.one, isStatic: false);
            CreatureNoShadow(glass);
            // Iron bands and straps with brass knotwork and a band of music notes (song_jar.png).
            FortressJarBands(jarGo.transform, k);
            var lid = MeshObj("Lid", jarGo.transform, k.JarLid, k.Iron, new Vector3(0f, 0.98f, 0f), Quaternion.identity, Vector3.one, isStatic: false);
            FortressJarLidFittings(lid, k);
            var padlock = FortressJarPadlock(jarGo.transform, k, m);
            FortressJarRibbons(jarGo.transform, k, out var ribbons, out var ribbonNotes);
            var song = new GameObject("Song").transform;
            song.SetParent(jarGo.transform, false);
            song.localPosition = new Vector3(0f, 0.45f, 0f);
            CreatureNoShadow(Prim(PrimitiveType.Sphere, "Song Light", song, Vector3.zero, Vector3.one * 0.3f, k.Song));
            CreatureNoShadow(Prim(PrimitiveType.Sphere, "Song Core", song, Vector3.zero, Vector3.one * 0.13f, m.Glow));
            var glow = new GameObject("Jar Light").AddComponent<Light>();
            glow.transform.SetParent(jarGo.transform, false);
            glow.transform.localPosition = new Vector3(0f, 0.5f, 0f);
            glow.type = LightType.Point;
            glow.color = new Color(1f, 0.8f, 0.48f);
            glow.intensity = 2f;
            glow.range = 6f;

            jar = jarGo.AddComponent<SongJar>();
            jar.lid = lid;
            jar.songLight = song;
            jar.glowLight = glow;
            jar.beacon = orbRoot;
            jar.beaconGlows = new[] { orb.GetComponent<Renderer>(), halo.GetComponent<Renderer>() };
            jar.beaconLight = beaconLight;
            jar.bells = bells.ToArray();
            jar.silenceColour = new Color(0.55f, 0.56f, 0.64f);
            jar.padlock = padlock;
            jar.padlockLandY = 0.235f;
            jar.padlockLieY = 0.032f;
            jar.ribbons = ribbons;
            jar.ribbonNotes = ribbonNotes;
        }

        /// <summary>A bell frame (two posts and a beam, along local Z) with a gagged bell; returns the bell's pivot.</summary>
        private static Transform FortressBellFrame(Transform g, FortressKit k, Mats m, Vector3 at)
        {
            for (int s = -1; s <= 1; s += 2)
                FortressBox("Bell Post", g, at + new Vector3(-0.14f, 0f, s * 0.95f - 0.14f), at + new Vector3(0.14f, 2.9f, s * 0.95f + 0.14f), m.WoodDark);
            FortressBox("Bell Beam", g, at + new Vector3(-0.16f, 2.75f, -1.2f), at + new Vector3(0.16f, 3.05f, 1.2f), m.WoodDark, false);
            var pivot = new GameObject("Silent Bell").transform;
            pivot.SetParent(g, false);
            pivot.localPosition = at + Vector3.up * 2.72f;
            MeshObj("Bell", pivot, k.Bell, k.Painted, Vector3.zero, Quaternion.identity, Vector3.one * 1.15f, isStatic: false);
            Prim(PrimitiveType.Cylinder, "Yoke", pivot, new Vector3(0f, -0.02f, 0f), new Vector3(0.1f, 0.05f, 0.1f), k.Iron, local: true);
            return pivot;
        }

        // ------------------------------------------------------------------ searchlights

        private static int FortressBuildSearchlights(Transform root, FortressKit k, Mats m)
        {
            var g = FortressGroup("Searchlights", root);
            int n = 0;
            // Outer strip: sweeps the landing, the strip and the gate.
            FortressTower(g, k, "Searchlight Tower (Strip)", new Vector3(17f, FortRock, -28f), 8f, new Vector3(-1f, 0f, -0.05f), 29f, 62f, 11f, 0f, 30f, 10.5f, false); n++;
            // Courtyard: the front of the courtyard, the gate from inside and the west wall-walk.
            FortressTower(g, k, "Searchlight Tower (Courtyard)", new Vector3(-20.2f, FortT0, -2f), 9f, new Vector3(0.75f, 0f, -1f), 30f, 80f, 13f, 0.3f, 32f, 10f, false); n++;
            // Terrace: the west band, the keep ramp and the front of the terrace.
            FortressTower(g, k, "Searchlight Tower (Terrace)", new Vector3(-21f, FortT1, 21f), 6f, new Vector3(1f, 0f, -1f), 22f, 50f, 12f, 0.55f, 30f, 10f, false); n++;
            // Keep corner: looks down over the east band of the terrace and the keep ladder.
            FortressTower(g, k, "Searchlight (Keep Corner)", new Vector3(7.9f, FortT2, 11.1f), 1.6f, new Vector3(1f, 0f, -0.5f), 38f, 55f, 9f, 0.8f, 26f, 11f, true); n++;
            return n;
        }

        private static Searchlight FortressTower(Transform parent, FortressKit k, string name, Vector3 basePos, float height, Vector3 aim,
                                                 float pitch, float amp, float period, float phase, float range, float halfAngle, bool pedestal)
        {
            var tower = new GameObject(name).transform;
            tower.SetParent(parent, false);
            tower.localPosition = basePos;
            aim.y = 0f;
            tower.localRotation = Quaternion.LookRotation(aim.normalized, Vector3.up);

            float w = pedestal ? 0.9f : 2.2f;
            FortressBox("Column", tower, new Vector3(-w * 0.5f, -0.9f, -w * 0.5f), new Vector3(w * 0.5f, height, w * 0.5f), k.Slate);
            float top = height;
            if (!pedestal)
            {
                FortressBox("Corbels", tower, new Vector3(-1.3f, height - 0.5f, -1.3f), new Vector3(1.3f, height, 1.3f), k.SlateDark);
                FortressBox("Crown", tower, new Vector3(-1.5f, height, -1.5f), new Vector3(1.5f, height + 0.35f, 1.5f), k.SlateDark);
                for (int i = 0; i < 4; i++)
                {
                    float sx = (i & 1) == 0 ? -1f : 1f, sz = (i & 2) == 0 ? -1f : 1f;
                    FortressBox("Merlon", tower, new Vector3(sx * 1.25f - 0.25f, height + 0.35f, sz * 1.25f - 0.25f), new Vector3(sx * 1.25f + 0.25f, height + 1.05f, sz * 1.25f + 0.25f), k.SlateDark, false);
                }
                top = height + 0.35f;
                // A gagged bell hung under the crown on the side facing the sweep.
                var bp = new GameObject("Tower Bell").transform;
                bp.SetParent(tower, false);
                bp.localPosition = new Vector3(0f, height - 0.55f, 1.35f);
                MeshObj("Bell", bp, k.Bell, k.Painted, Vector3.zero, Quaternion.identity, Vector3.one * 0.6f);
            }
            // Dressed stone over the column's faces, and the wooden cradle the lamp turns on (static).
            FortressCladTower(tower, k, w, pedestal ? height : height - 0.5f, !pedestal);
            FortressLampCradle(tower, k, top, pedestal ? 0.42f : 0.68f);

            var head = new GameObject("Lamp Head").transform;
            head.SetParent(tower, false);
            head.localPosition = new Vector3(0f, top + 1.15f, 0f);
            // The drum lamp: a ribbed iron drum with a bezel, a vented rear cap, a carry handle and trunnions in
            // an iron fork (it all turns and tilts with the head; the cradle below stays put).
            if (k.Drum == null) k.Drum = FortressDrumMesh();
            MeshObj("Drum", head, k.Drum, k.Iron, Vector3.zero, Quaternion.identity, Vector3.one, isStatic: false);
            var lens = Prim(PrimitiveType.Cylinder, "Lens", head, new Vector3(0f, 0f, 0.13f), new Vector3(0.86f, 0.02f, 0.86f), k.Lens, local: true);
            lens.localRotation = Quaternion.Euler(90f, 0f, 0f);
            foreach (var t in head.GetComponentsInChildren<Transform>())
            {
                t.gameObject.isStatic = false;
                CreatureNoShadow(t); // the lamp sits inside its housing: it must not shadow its own light
            }

            var spotGo = new GameObject("Spot");
            spotGo.transform.SetParent(head, false);
            spotGo.transform.localPosition = new Vector3(0f, 0f, 0.25f);
            var spot = spotGo.AddComponent<Light>();
            spot.type = LightType.Spot;
            spot.range = range * 1.15f;
            spot.spotAngle = halfAngle * 2.3f;
            spot.innerSpotAngle = halfAngle * 1.2f;
            spot.intensity = 9f;
            spot.color = new Color(0.82f, 0.88f, 1f);
            spot.shadows = LightShadows.Soft;
            spot.shadowStrength = 0.85f;

            var coneMesh = SaveMesh(Searchlight.BuildConeMesh(range, halfAngle), "SearchlightBeam");
            var cone = MeshObj("Beam", head, coneMesh, k.Beam, new Vector3(0f, 0f, 0.16f), Quaternion.identity, Vector3.one, isStatic: false);
            var coneR = cone.GetComponent<MeshRenderer>();
            coneR.shadowCastingMode = ShadowCastingMode.Off;
            coneR.receiveShadows = false;

            var sl = tower.gameObject.AddComponent<Searchlight>();
            sl.head = head;
            sl.spot = spot;
            sl.coneFilter = cone.GetComponent<MeshFilter>();
            sl.coneRenderer = coneR;
            sl.lensGlow = lens.GetComponent<Renderer>();
            sl.range = range;
            sl.halfAngle = halfAngle;
            sl.pitch = pitch;
            sl.sweepCentreYaw = 0f;
            sl.sweepAmplitude = amp;
            sl.sweepPeriod = period;
            sl.sweepPhase = phase;
            return sl;
        }

        // ------------------------------------------------------------------ sentries

        private static void FortressBuildSentries(Transform root, FortressKit k, Mats m)
        {
            var g = FortressGroup("Hush Sentries", root);
            // Courtyard west, courtyard east, terrace front (there and back), terrace east, keep roof round the jar.
            FortressSentry(g, root, k, m, "Hush Sentry (Courtyard West)", FortT0, new[] { V2(-17f, -14f), V2(-3f, -14f), V2(-3f, -6f), V2(-17f, -6f) }, false, 10f, 46f);
            FortressSentry(g, root, k, m, "Hush Sentry (Courtyard East)", FortT0, new[] { V2(3f, -15f), V2(15f, -15f), V2(15f, -3f), V2(3f, -3f) }, false, 10f, 46f);
            FortressSentry(g, root, k, m, "Hush Sentry (Terrace Front)", FortT1, new[] { V2(-5f, 8f), V2(15f, 8f) }, true, 10f, 44f);
            FortressSentry(g, root, k, m, "Hush Sentry (Terrace East)", FortT1, new[] { V2(13f, 12f), V2(20f, 12f), V2(20f, 21f), V2(13f, 21f) }, false, 9f, 44f);
            FortressSentry(g, root, k, m, "Hush Sentry (Keep Roof)", FortT2, new[] { V2(-4.5f, 12.5f), V2(4.5f, 12.5f), V2(4.5f, 21f), V2(-4.5f, 21f) }, false, 7f, 42f);
        }

        private static void FortressSentry(Transform g, Transform root, FortressKit k, Mats m, string name, float y, Vector2[] patrolLocal, bool pingPong, float sight, float halfAngle)
        {
            var patrol = new Vector3[patrolLocal.Length];
            for (int i = 0; i < patrol.Length; i++) patrol[i] = root.TransformPoint(new Vector3(patrolLocal[i].x, y, patrolLocal[i].y));
            Vector3 face = patrol.Length > 1 ? patrol[1] - patrol[0] : root.forward;
            face.y = 0f;

            var go = new GameObject(name);
            go.transform.SetParent(g, true);
            go.transform.position = patrol[0];
            go.transform.rotation = Quaternion.LookRotation(face.sqrMagnitude > 0.01f ? face.normalized : root.forward, Vector3.up);
            var col = go.AddComponent<CapsuleCollider>();
            col.height = 2.1f;
            col.radius = 0.4f;
            col.center = new Vector3(0f, 1.05f, 0f);

            var body = new GameObject("Body").transform;
            body.SetParent(go.transform, false);
            body.localPosition = new Vector3(0f, 0.12f, 0f);
            var sp = k.Sentry;
            if (SeSentry(go, body, sp.Smoke, patrol, pingPong, sight, halfAngle)) return; // stylised sentry from the concept sheet (StylisedEnemies.cs); falls through on failure
            MeshObj("Robe", body, sp.Body, sp.BodyMat, Vector3.zero, Quaternion.identity, Vector3.one, isStatic: false);
            MeshObj("Tatters", body, sp.Cloth, sp.ClothMat, Vector3.zero, Quaternion.identity, Vector3.one, isStatic: false);
            CreatureNoShadow(MeshObj("Void", body, sp.Void, sp.VoidMat, new Vector3(0f, 1.69f, 0.12f), Quaternion.identity, Vector3.one, isStatic: false));
            MeshObj("Belt", body, sp.Belt, sp.LeatherMat, Vector3.zero, Quaternion.identity, Vector3.one, isStatic: false);
            MeshObj("Buckle", body, sp.Brass, sp.BrassMat, Vector3.zero, Quaternion.identity, Vector3.one, isStatic: false);
            var lantern = new GameObject("Lantern").transform;
            lantern.SetParent(body, false);
            lantern.localPosition = sp.LanternPivot;
            MeshObj("Lantern Frame", lantern, sp.LanternMetal, sp.BrassMat, Vector3.zero, Quaternion.identity, Vector3.one, isStatic: false);
            CreatureNoShadow(MeshObj("Lantern Glass", lantern, sp.LanternGlass, sp.GlassMat, Vector3.zero, Quaternion.identity, Vector3.one, isStatic: false));
            CreatureNoShadow(MeshObj("Lantern Flame", lantern, sp.LanternFlame, m.Glow, new Vector3(0f, -0.18f, 0f), Quaternion.identity, Vector3.one, isStatic: false));
            var lanternLight = new GameObject("Lantern Light").AddComponent<Light>();
            lanternLight.transform.SetParent(lantern, false);
            lanternLight.transform.localPosition = new Vector3(0f, -0.18f, 0f);
            lanternLight.type = LightType.Point;
            lanternLight.color = new Color(1f, 0.72f, 0.4f);
            lanternLight.intensity = 1.3f;
            lanternLight.range = 3.2f;
            lanternLight.shadows = LightShadows.None;
            var smoke = new GameObject("Smoke Anchor").transform;
            smoke.SetParent(body, false);
            smoke.localPosition = new Vector3(0f, 0.18f, -0.05f);
            var eyes = new List<Renderer>();
            foreach (float sx in new[] { -1f, 1f })
            {
                // Two glowing almond eyes in the dark of the hood, each with a faint halo (both take the mood colour).
                var e = Prim(PrimitiveType.Sphere, sx < 0 ? "EyeL" : "EyeR", body, new Vector3(sx * 0.058f, 1.72f, 0.222f), new Vector3(0.062f, 0.026f, 0.02f), k.Eye, local: true);
                e.localRotation = Quaternion.Euler(0f, 0f, -sx * 14f);
                CreatureNoShadow(e);
                eyes.Add(e.GetComponent<Renderer>());
                var halo = Prim(PrimitiveType.Sphere, sx < 0 ? "EyeHaloL" : "EyeHaloR", body, new Vector3(sx * 0.058f, 1.72f, 0.226f), new Vector3(0.13f, 0.08f, 0.02f), sp.EyeHalo, local: true);
                halo.localRotation = e.localRotation;
                CreatureNoShadow(halo);
                eyes.Add(halo.GetComponent<Renderer>());
            }
            var eyeLightGo = new GameObject("Eye Light");
            eyeLightGo.transform.SetParent(body, false);
            eyeLightGo.transform.localPosition = new Vector3(0f, 1.72f, 0.3f);
            eyeLightGo.transform.localRotation = Quaternion.Euler(20f, 0f, 0f);
            var eyeLight = eyeLightGo.AddComponent<Light>();
            eyeLight.type = LightType.Spot;
            eyeLight.range = sight * 1.1f;
            eyeLight.spotAngle = Mathf.Min(120f, halfAngle * 2f);
            eyeLight.innerSpotAngle = halfAngle;
            eyeLight.intensity = 2.5f;
            eyeLight.color = new Color(0.72f, 0.82f, 1f);
            eyeLight.shadows = LightShadows.None;
            var icon = new GameObject("Icon Anchor").transform;
            icon.SetParent(go.transform, false);
            icon.localPosition = new Vector3(0f, 2.55f, 0f);

            var s = go.AddComponent<HushSentry>();
            s.patrol = patrol;
            s.pingPong = pingPong;
            s.sightRange = sight;
            s.sightHalfAngle = halfAngle;
            s.body = body;
            s.eyeLight = eyeLight;
            s.eyeGlows = eyes.ToArray();
            s.iconAnchor = icon;
            s.calmEye = new Color(0.93f, 0.95f, 1f); // the concept's glowing white eyes
            s.lantern = lantern;
            s.lanternLight = lanternLight;
            s.smokeMaterial = sp.Smoke;
            s.smokeAnchor = smoke;
        }

        // ------------------------------------------------------------------ hiding spots

        private static void FortressBuildHiding(Transform root, FortressKit k, Mats m)
        {
            var g = FortressGroup("Hiding Spots", root);
            int seed = 0;
            // Tall grass (x, z, width, depth, floor height).
            float[,] grass =
            {
                { -1f, -30.5f, 5f, 3f, FortRock }, { -14f, -25f, 4f, 2.6f, FortRock }, { 14f, -32.5f, 3f, 2.4f, FortRock },
                { -11f, -17.8f, 4f, 2.6f, FortT0 }, { -12f, 1.2f, 3f, 2.6f, FortT0 }, { 6.5f, -7.5f, 3f, 2.6f, FortT0 }, { 19.5f, -17f, 3f, 3f, FortT0 },
                { -15f, 6.4f, 2.6f, 2f, FortT1 }, { -17.5f, 15f, 3f, 4f, FortT1 }, { 11f, 18.5f, 2.4f, 4f, FortT1 }, { 2f, 5.5f, 4f, 1.8f, FortT1 },
                { -7.2f, 12f, 2f, 2.4f, FortT2 }, { 7f, 22.4f, 2f, 2.2f, FortT2 },
            };
            for (int i = 0; i < grass.GetLength(0); i++)
                FortressGrass(g, k, m, "Tall Grass", new Vector3(grass[i, 0], grass[i, 4], grass[i, 1]), grass[i, 2], grass[i, 3], seed++);

            // Barrels to climb into.
            Vector3[] barrels =
            {
                new Vector3(11.5f, FortRock, -29f), new Vector3(-20f, FortRock, -29.5f), new Vector3(-9f, FortRock, -23f),
                new Vector3(10f, FortT0, -18.6f), new Vector3(-7.5f, FortT0, -1.6f), new Vector3(-20.5f, FortT0, -15f),
                new Vector3(-22f, FortT1, 10.5f), new Vector3(22.3f, FortT1, 16.5f), new Vector3(6f, FortT1, 5.2f),
            };
            for (int i = 0; i < barrels.Length; i++) FortressBarrel(g, k, "Hiding Barrel", barrels[i], i * 47f);
        }

        private static void FortressGrass(Transform parent, FortressKit k, Mats m, string name, Vector3 centre, float sx, float sz, int seed)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = centre;
            var rng = new System.Random(900 + seed * 31);
            var b = new B();
            int tufts = Mathf.Clamp(Mathf.RoundToInt(sx * sz * 4.5f), 8, 90);
            for (int i = 0; i < tufts; i++)
            {
                float x = ((float)rng.NextDouble() - 0.5f) * sx;
                float z = ((float)rng.NextDouble() - 0.5f) * sz;
                // Shorter at the edges so the patch reads as a clump.
                float edge = 1f - Mathf.Max(Mathf.Abs(x) / (sx * 0.5f), Mathf.Abs(z) / (sz * 0.5f));
                float hgt = Mathf.Lerp(0.75f, 1.2f, Mathf.Clamp01(edge * 2.2f));
                b.Append(PM.GrassTuft(rng, new Color(0.3f, 0.35f, 0.26f), new Color(0.6f, 0.63f, 0.47f), 9, hgt),
                    Matrix4x4.Translate(new Vector3(x, 0.02f, z)), Color.white);
            }
            MeshObj("Blades", go.transform, SaveMesh(b.ToMesh("FortressGrass"), "FortressGrass"), m.Grass, Vector3.zero, Quaternion.identity, Vector3.one);
            Prim(PrimitiveType.Cube, "Soil", go.transform, new Vector3(0f, 0.015f, 0f), new Vector3(sx * 0.9f, 0.03f, sz * 0.9f), k.Soil, local: true);
            var spot = go.AddComponent<HidingSpot>();
            spot.kind = HidingSpot.Kind.TallGrass;
            spot.size = new Vector3(sx, 1.4f, sz);
        }

        private static void FortressBarrel(Transform parent, FortressKit k, string name, Vector3 at, float yaw)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = at;
            go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            MeshObj("Body", go.transform, k.Barrel, k.Painted, Vector3.zero, Quaternion.identity, Vector3.one, isStatic: false);
            var lid = MeshObj("Lid", go.transform, k.BarrelLid, k.Painted, new Vector3(0f, 1.06f, 0f), Quaternion.identity, Vector3.one, isStatic: false);
            var col = go.AddComponent<CapsuleCollider>();
            col.radius = 0.45f;
            col.height = 1.15f;
            col.center = new Vector3(0f, 0.575f, 0f);
            var spot = go.AddComponent<HidingSpot>();
            spot.kind = HidingSpot.Kind.Barrel;
            spot.lid = lid;
            spot.barrelCollider = col;
            spot.enterRange = 1.5f;
        }

        // ------------------------------------------------------------------ stage, checkpoints

        private static FortressStage FortressBuildStage(Transform root, FortressKit k, Mats m, SongJar jar)
        {
            var g = FortressGroup("Checkpoints", root);
            var cps = new Transform[3];
            var lamps = new GameObject[3];
            cps[0] = FortressCheckpoint(g, k, m, "Checkpoint 0 (Dock)", new Vector3(FortDockX, FortRock, -32.6f), 0f, new Vector3(FortDockX + 2.3f, FortRock, -33.2f), out lamps[0]);
            cps[1] = FortressCheckpoint(g, k, m, "Checkpoint 1 (Terrace)", new Vector3(-14.5f, FortT1, 5.6f), 90f, new Vector3(-16.6f, FortT1, 4.9f), out lamps[1]);
            cps[2] = FortressCheckpoint(g, k, m, "Checkpoint 2 (Keep Roof)", new Vector3(-11f, FortT2, 23f), 90f, new Vector3(-12.5f, FortT2, 22.4f), out lamps[2]);

            var stage = root.gameObject.AddComponent<FortressStage>();
            stage.stageRadius = 48f;
            stage.checkpoints = cps;
            stage.checkpointRadius = new[] { 3f, 4f, 4f };
            stage.checkpointAreas = new[]
            {
                new Bounds(Vector3.zero, Vector3.zero),
                new Bounds(new Vector3(0f, FortT1 + 1f, 14.5f), new Vector3(48f, 3f, 21f)),
                new Bounds(new Vector3(-2f, FortT2 + 1f, 17f), new Vector3(22.6f, 3f, 14f)),
            };
            stage.checkpointLamps = lamps;
            stage.introSubject = jar != null ? jar.beacon : null;
            stage.introStartOffset = new Vector3(-16f, 2f, -52f);
            stage.introEndOffset = new Vector3(-7f, -1f, -36f);
            stage.introDuration = 4f;
            return stage;
        }

        private static Transform FortressCheckpoint(Transform g, FortressKit k, Mats m, string name, Vector3 at, float yaw, Vector3 lampAt, out GameObject lamp)
        {
            var cp = new GameObject(name).transform;
            cp.SetParent(g, false);
            cp.localPosition = at;
            cp.localRotation = Quaternion.Euler(0f, yaw, 0f);

            // A short stone post with an iron cage: a cold grey bulb until reached, then a warm flame.
            FortressBox("Lamp Post", g, lampAt + new Vector3(-0.18f, 0f, -0.18f), lampAt + new Vector3(0.18f, 1.1f, 0.18f), k.SlateDark);
            Prim(PrimitiveType.Cylinder, "Lamp Cage", g, lampAt + Vector3.up * 1.3f, new Vector3(0.32f, 0.2f, 0.32f), k.Iron);
            Prim(PrimitiveType.Sphere, "Cold Bulb", g, lampAt + Vector3.up * 1.32f, Vector3.one * 0.2f, m.Stone);
            lamp = new GameObject("Lamp (lit)");
            lamp.transform.SetParent(g, false);
            lamp.transform.localPosition = lampAt + Vector3.up * 1.32f;
            CreatureNoShadow(Prim(PrimitiveType.Sphere, "Flame", lamp.transform, Vector3.zero, Vector3.one * 0.3f, k.Lamp, local: true));
            var l = lamp.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = new Color(1f, 0.78f, 0.45f);
            l.intensity = 1.4f;
            l.range = 5f;
            lamp.SetActive(false);
            return cp;
        }

        // ------------------------------------------------------------------ sea keep-out

        /// <summary>Keeps drifting flotsam and sunken-treasure spots (built earlier) off the fortress islet.</summary>
        private static void FortressClearSea(Vector3 centre, float radius)
        {
            var fl = Object.FindFirstObjectByType<Flotsam>();
            if (fl != null)
            {
                var list = new List<Flotsam.KeepOut>(fl.keepOut ?? new Flotsam.KeepOut[0]);
                list.Add(new Flotsam.KeepOut(new Vector2(centre.x, centre.z), radius));
                fl.keepOut = list.ToArray();
                if (fl.pieces != null)
                    foreach (var p in fl.pieces)
                        if (p != null && p.root != null) FortressPushOut(p.root, centre, radius);
                EditorUtility.SetDirty(fl);
            }
            foreach (var st in Object.FindObjectsByType<SunkenTreasure>(FindObjectsSortMode.None))
                if (st != null) FortressPushOut(st.transform, centre, radius);
        }

        private static void FortressPushOut(Transform t, Vector3 centre, float radius)
        {
            Vector3 d = t.position - centre;
            d.y = 0f;
            if (d.magnitude >= radius) return;
            Vector3 outDir = d.sqrMagnitude > 0.01f ? d.normalized : Vector3.right;
            Vector3 np = centre + outDir * (radius + 8f);
            np.y = t.position.y;
            t.position = np;
        }

        // ------------------------------------------------------------------ the gate (hush_fortress_views, front view)

        /// <summary>
        /// The front gate dressed as in the concept: shallow pilasters carrying two gate towers corbelled out above
        /// the wall, a gatehouse over a big slightly pointed arch of dressed voussoirs, spandrels filling the
        /// opening's top corners, a raised iron portcullis inside the arch, torches, and swallow banners. All of
        /// it is visual (no colliders), so the searchlights and sentries see the gate exactly as before.
        /// </summary>
        private static void FortressBuildGate(Transform g, FortressKit k, Mats m)
        {
            const float zo = -21.6f, x0g = 4f, x1g = 8f;
            float ys = FortRock + 1.5f, apex = FortRock + 3.8f, tTop = FortT1 + 3.2f;
            var rng = new System.Random(2727);
            var clad = new B();

            foreach (var (x0, x1) in new[] { (1.5f, 4.0f), (8.0f, 10.5f) })
            {
                FortressDressedBox(g, clad, rng, new Vector3(x0, FortRock - 0.2f, zo - 0.22f), new Vector3(x1, FortT1 - 1.2f, zo), k.Slate, false,
                    Vector3.back, Vector3.left, Vector3.right);
                for (int c = 0; c < 3; c++)
                {
                    float d = Mathf.Lerp(0.42f, 0.96f, c / 2f), y = FortT1 - 1.2f + c * 0.22f;
                    FortressBox("Gate Tower Corbel", g, new Vector3(x0 + 0.04f, y, zo - d), new Vector3(x1 - 0.04f, y + 0.22f, zo), k.SlateDark, false);
                }
                FortressDressedBox(g, clad, rng, new Vector3(x0, FortT1 - 0.54f, zo - 1.0f), new Vector3(x1, tTop, zo), k.Slate, false,
                    Vector3.back, Vector3.left, Vector3.right);
                FortressBox("Gate Tower Crown", g, new Vector3(x0 - 0.1f, tTop - 0.32f, zo - 1.1f), new Vector3(x1 + 0.1f, tTop, zo), k.SlateDark, false);
                FortressMerlons(g, new Vector3(x0 + 0.35f, tTop, zo - 0.83f), new Vector3(x1 - 0.35f, tTop, zo - 0.83f), true, k.SlateDark, null, 0.8f);
                foreach (float x in new[] { x0 + 0.27f, x1 - 0.27f })
                    FortressBox("Merlon", g, new Vector3(x - 0.25f, tTop, zo - 0.4f), new Vector3(x + 0.25f, tTop + 0.8f, zo - 0.0f), k.SlateDark, false);
                float cx = (x0 + x1) * 0.5f;
                FortressBannerAt(g, k, new Vector3(cx, tTop - 0.8f, zo - 1.13f), 0f);
                FortressTorch(g, k, m, new Vector3(cx, FortRock + 2.4f, zo - 0.22f), Vector3.back);
            }

            // The gatehouse over the arch, on two corbel courses, with merlons and the big banner.
            for (int c = 0; c < 2; c++)
                FortressBox("Gatehouse Corbel", g, new Vector3(x0g, apex + 0.75f + c * 0.2f, zo - 0.3f - c * 0.25f), new Vector3(x1g, apex + 0.95f + c * 0.2f, zo), k.SlateDark, false);
            FortressDressedBox(g, clad, rng, new Vector3(x0g, apex + 1.15f, zo - 0.62f), new Vector3(x1g, tTop - 0.5f, zo), k.Slate, false, Vector3.back);
            FortressBox("Gatehouse Crown", g, new Vector3(x0g, tTop - 0.75f, zo - 0.72f), new Vector3(x1g, tTop - 0.5f, zo), k.SlateDark, false);
            FortressMerlons(g, new Vector3(x0g + 0.45f, tTop - 0.5f, zo - 0.45f), new Vector3(x1g - 0.45f, tTop - 0.5f, zo - 0.45f), true, k.SlateDark, null, 0.75f);
            FortressBannerAt(g, k, new Vector3(6f, tTop - 0.95f, zo - 0.75f), 0f, large: true);

            // The arch: voussoirs round two arcs meeting at the apex, a taller keystone, spandrels and the soffit.
            float span = x1g - x0g, rise = apex - ys;
            float R = (span * span * 0.25f + rise * rise) / span;
            float alpha = Mathf.Acos(Mathf.Clamp((span * 0.5f - R) / R, -1f, 1f));
            var arch = new B();
            var spand = new B();
            const int N = 13;
            float zf = zo - 0.26f, zb = zo + 0.05f;
            for (int j = 0; j < N; j++)
            {
                float t0 = (j + 0.04f) / N, t1 = (j + 0.96f) / N;
                float ring = j == N / 2 ? 0.74f : 0.52f;
                Vector3 i0 = FortressArchPoint(t0, x0g, x1g, ys, R, alpha, out var r0), i1 = FortressArchPoint(t1, x0g, x1g, ys, R, alpha, out var r1);
                Vector3 o0 = i0 + r0 * ring, o1 = i1 + r1 * ring;
                float v = (float)rng.NextDouble();
                Color col = Color.Lerp(new Color(0.36f, 0.365f, 0.39f), new Color(0.5f, 0.5f, 0.51f), v);
                col.a = 1f;
                Vector3 F = new Vector3(0f, 0f, zf), Bk = new Vector3(0f, 0f, zb);
                FortressHexa(arch, new[] { i0 + F, i1 + F, o1 + F, o0 + F, i0 + Bk, i1 + Bk, o1 + Bk, o0 + Bk }, col);
            }
            Color sp = new Color(0.33f, 0.335f, 0.36f);
            Vector3 SF = new Vector3(0f, 0f, zo - 0.01f), SB = new Vector3(0f, 0f, zo + 0.42f);
            const int M = 16;
            for (int side = 0; side < 2; side++)
            {
                Vector3 corner = new Vector3(side == 0 ? x0g : x1g, apex, 0f);
                for (int s = 0; s < M; s++)
                {
                    float ta = side == 0 ? 0.5f * s / M : 0.5f + 0.5f * s / M;
                    float tb = side == 0 ? 0.5f * (s + 1) / M : 0.5f + 0.5f * (s + 1) / M;
                    Vector3 pa = FortressArchPoint(ta, x0g, x1g, ys, R, alpha, out _), pb = FortressArchPoint(tb, x0g, x1g, ys, R, alpha, out _);
                    LandmarkTri(spand, corner + SF, pa + SF, pb + SF, Vector3.back, sp, sp, sp);
                    LandmarkTri(spand, corner + SB, pa + SB, pb + SB, Vector3.forward, sp, sp, sp);
                }
            }
            for (int s = 0; s < 2 * M; s++)
            {
                Vector3 pa = FortressArchPoint(s / (2f * M), x0g, x1g, ys, R, alpha, out var ra);
                Vector3 pb = FortressArchPoint((s + 1) / (2f * M), x0g, x1g, ys, R, alpha, out var rb);
                Vector3 n = -(ra + rb);
                if (n.sqrMagnitude < 1e-8f) n = Vector3.down;
                Color soffit = sp * 0.85f; soffit.a = 1f;
                LandmarkTri(spand, pa + SF, pb + SF, pb + SB, n, soffit, soffit, soffit);
                LandmarkTri(spand, pa + SF, pb + SB, pa + SB, n, soffit, soffit, soffit);
            }
            MeshObj("Gate Arch", g, SaveMesh(arch.ToMesh("FortressGateArch"), "FortressGateArch"), k.Blocks, Vector3.zero, Quaternion.identity, Vector3.one);
            MeshObj("Gate Spandrels", g, SaveMesh(spand.ToMesh("FortressGateSpandrels"), "FortressGateSpandrels"), k.Blocks, Vector3.zero, Quaternion.identity, Vector3.one);
            MeshObj("Gate Masonry", g, SaveMesh(clad.ToMesh("FortressGateMasonry"), "FortressGateMasonry"), k.Blocks, Vector3.zero, Quaternion.identity, Vector3.one);

            // The portcullis, raised inside the arch: a grid of iron bars with pointed feet (visual only).
            float pz = zo + 0.6f, pBottom = FortRock + 2.35f, pTop = apex + 0.3f;
            for (int i = 0; i < 9; i++)
            {
                float x = 4.2f + i * 0.45f;
                Prim(PrimitiveType.Cube, "Portcullis Bar", g, new Vector3(x, (pBottom + pTop) * 0.5f, pz), new Vector3(0.08f, pTop - pBottom, 0.08f), k.Iron);
                var spike = Prim(PrimitiveType.Cube, "Portcullis Spike", g, new Vector3(x, pBottom - 0.02f, pz), new Vector3(0.075f, 0.075f, 0.075f), k.Iron);
                spike.localRotation = Quaternion.Euler(0f, 0f, 45f);
            }
            foreach (float y in new[] { pBottom + 0.3f, pBottom + 0.8f, pBottom + 1.3f })
                Prim(PrimitiveType.Cube, "Portcullis Rail", g, new Vector3(6f, y, pz), new Vector3(3.75f, 0.07f, 0.09f), k.Iron);
        }

        /// <summary>A point on the gate arch's intrados, t 0..1 from the left springing to the right (two arcs).</summary>
        private static Vector3 FortressArchPoint(float t, float x0, float x1, float ys, float R, float alpha, out Vector3 radial)
        {
            float th, cx;
            if (t <= 0.5f) { th = Mathf.Lerp(Mathf.PI, alpha, t / 0.5f); cx = x0 + R; }
            else { th = Mathf.Lerp(Mathf.PI - alpha, 0f, (t - 0.5f) / 0.5f); cx = x1 - R; }
            radial = new Vector3(Mathf.Cos(th), Mathf.Sin(th), 0f);
            return new Vector3(cx + R * radial.x, ys + R * radial.y, 0f);
        }

        /// <summary>A wall torch: an iron bracket, a wooden handle in a ring, an iron cup and a flame with a warm light.</summary>
        private static void FortressTorch(Transform g, FortressKit k, Mats m, Vector3 wallPoint, Vector3 outDir)
        {
            var t = new GameObject("Torch").transform;
            t.SetParent(g, false);
            t.localPosition = wallPoint;
            t.localRotation = Quaternion.LookRotation(outDir, Vector3.up);
            Prim(PrimitiveType.Cube, "Torch Plate", t, new Vector3(0f, 0f, 0.03f), new Vector3(0.16f, 0.32f, 0.06f), k.Iron, local: true);
            Prim(PrimitiveType.Cube, "Torch Arm", t, new Vector3(0f, -0.06f, 0.2f), new Vector3(0.05f, 0.05f, 0.36f), k.Iron, local: true);
            Prim(PrimitiveType.Cylinder, "Torch Ring", t, new Vector3(0f, 0.02f, 0.38f), new Vector3(0.13f, 0.02f, 0.13f), k.Iron, local: true);
            var stick = Prim(PrimitiveType.Cylinder, "Torch Handle", t, new Vector3(0f, 0.08f, 0.41f), new Vector3(0.065f, 0.24f, 0.065f), m.WoodDark, local: true);
            stick.localRotation = Quaternion.Euler(14f, 0f, 0f);
            Prim(PrimitiveType.Cylinder, "Torch Cup", t, new Vector3(0f, 0.33f, 0.47f), new Vector3(0.14f, 0.06f, 0.14f), k.Iron, local: true);
            var flame = new GameObject("Flame").transform;
            flame.SetParent(t, false);
            flame.localPosition = new Vector3(0f, 0.5f, 0.48f);
            CreatureNoShadow(Prim(PrimitiveType.Sphere, "Flame Outer", flame, Vector3.zero, new Vector3(0.22f, 0.36f, 0.22f), k.Lamp, local: true));
            CreatureNoShadow(Prim(PrimitiveType.Sphere, "Flame Core", flame, new Vector3(0f, -0.04f, 0f), new Vector3(0.11f, 0.2f, 0.11f), m.Glow, local: true));
            var l = flame.gameObject.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = new Color(1f, 0.68f, 0.36f);
            l.intensity = 2.2f;
            l.range = 7f;
            l.shadows = LightShadows.None;
        }

        // ------------------------------------------------------------------ masonry dressing

        /// <summary>
        /// Dressed stone blocks over every outer face (curtain walls, terrace, keep), buttresses along the long
        /// walls (shallow; only their lower part has a collider) and square bartizans corbelled out at the corners
        /// above the wall-walk (visual).
        /// </summary>
        private static void FortressBuildDressing(Transform root, FortressKit k, Mats m)
        {
            var g = FortressGroup("Masonry", root);
            var rng = new System.Random(8181);
            var walls = new B();
            var keep = new B();
            var extra = new B();
            float wallH = FortT1 - FortRock;

            // Curtain walls and the terrace's outer faces (holes: gate and its towers, culvert, wall ladder).
            FortressClad(walls, rng, new Vector3(-24f, FortRock + 0.5f, -21.6f), Vector3.right, 48f, FortT1 - 0.55f - (FortRock + 0.5f),
                new[] { 25.5f, -1f, 34.5f, 99f, 9.3f, -1f, 10.7f, 0.45f, 4.45f, -1f, 5.55f, 99f });
            FortressClad(walls, rng, new Vector3(-24f, FortRock, 25f), Vector3.back, 46.6f, wallH, null);
            FortressClad(walls, rng, new Vector3(24f, FortRock, -21.6f), Vector3.forward, 46.6f, wallH, null);
            FortressClad(walls, rng, new Vector3(24f, FortRock, 25f), Vector3.left, 48f, wallH, null);

            // The keep (holes: the arrow slits, the ladder on the east face).
            float kh = FortT2 - 0.55f - (FortT1 + 0.6f);
            FortressClad(keep, rng, new Vector3(-9f, FortT1 + 0.6f, 10f), Vector3.right, 18f, kh,
                new[] { 2.8f, 1.9f, 3.2f, 3.3f, 6.8f, 1.9f, 7.2f, 3.3f, 10.8f, 1.9f, 11.2f, 3.3f, 14.8f, 1.9f, 15.2f, 3.3f });
            FortressClad(keep, rng, new Vector3(9f, FortT1 + 0.6f, 10f), Vector3.forward, 14f, kh, new[] { 4.35f, -1f, 5.65f, 99f });
            FortressClad(keep, rng, new Vector3(9f, FortT1 + 0.6f, 24f), Vector3.left, 18f, kh, null);
            FortressClad(keep, rng, new Vector3(-9f, FortT1 + 0.6f, 24f), Vector3.back, 14f, kh, null);

            // Buttresses.
            foreach (float x in new[] { -21.6f, -10.5f, 16.5f }) FortressButtress(g, extra, rng, k, new Vector3(x, 0f, -21.6f), Vector3.back);
            foreach (float z in new[] { -10f, 2f, 13f, 21f })
            {
                FortressButtress(g, extra, rng, k, new Vector3(-24f, 0f, z), Vector3.left);
                FortressButtress(g, extra, rng, k, new Vector3(24f, 0f, z), Vector3.right);
            }
            foreach (float x in new[] { -12f, 0f, 12f }) FortressButtress(g, extra, rng, k, new Vector3(x, 0f, 25f), Vector3.forward);

            // Corner bartizans.
            foreach (var c in new[] { new Vector2(-24.6f, -22.2f), new Vector2(24.6f, -22.2f), new Vector2(-24.6f, 25.6f), new Vector2(24.6f, 25.6f) })
                FortressBartizan(g, extra, rng, k, c);

            MeshObj("Wall Masonry", g, SaveMesh(walls.ToMesh("FortressWallMasonry"), "FortressWallMasonry"), k.Blocks, Vector3.zero, Quaternion.identity, Vector3.one);
            MeshObj("Keep Masonry", g, SaveMesh(keep.ToMesh("FortressKeepMasonry"), "FortressKeepMasonry"), k.Blocks, Vector3.zero, Quaternion.identity, Vector3.one);
            MeshObj("Buttress Masonry", g, SaveMesh(extra.ToMesh("FortressButtressMasonry"), "FortressButtressMasonry"), k.Blocks, Vector3.zero, Quaternion.identity, Vector3.one);
        }

        /// <summary>A stepped buttress against a wall face (foot on the face, out = away from the wall).</summary>
        private static void FortressButtress(Transform g, B clad, System.Random rng, FortressKit k, Vector3 foot, Vector3 outDir)
        {
            Vector3 along = Vector3.Cross(Vector3.up, outDir).normalized;
            System.Func<float, float, float, float, (Vector3, Vector3)> box = (half, depth, y0, y1) =>
            {
                Vector3 a = foot + along * half + Vector3.up * y0, b = foot - along * half + outDir * depth + Vector3.up * y1;
                return (Vector3.Min(a, b), Vector3.Max(a, b));
            };
            Vector3 left = -along, right = along;
            var (lo, hi) = box(0.7f, 0.45f, FortRock - 0.2f, FortT1 - 2.0f);
            FortressDressedBox(g, clad, rng, lo, hi, k.Slate, true, outDir, left, right);
            var (lo2, hi2) = box(0.6f, 0.3f, FortT1 - 2.0f, FortT1 - 0.75f);
            FortressDressedBox(g, clad, rng, lo2, hi2, k.Slate, false, outDir, left, right);
            var (c1, c2) = box(0.74f, 0.5f, FortT1 - 2.08f, FortT1 - 1.94f);
            FortressBox("Buttress Cap", g, c1, c2, k.SlateDark, false);
            var (c3, c4) = box(0.64f, 0.36f, FortT1 - 0.8f, FortT1 - 0.62f);
            FortressBox("Buttress Cap", g, c3, c4, k.SlateDark, false);
        }

        /// <summary>A square turret corbelled out at a wall corner above the wall-walk, with battlements (visual only).</summary>
        private static void FortressBartizan(Transform g, B clad, System.Random rng, FortressKit k, Vector2 c)
        {
            Vector3 cc = new Vector3(c.x, 0f, c.y);
            for (int i = 0; i < 3; i++)
            {
                float h = Mathf.Lerp(0.45f, 0.85f, i / 2f), y = FortT1 - 2.1f + i * 0.24f;
                FortressBox("Bartizan Corbel", g, cc + new Vector3(-h, y, -h), cc + new Vector3(h, y + 0.24f, h), k.SlateDark, false);
            }
            FortressDressedBox(g, clad, rng, cc + new Vector3(-0.9f, FortT1 - 1.38f, -0.9f), cc + new Vector3(0.9f, FortT1 + 1.3f, 0.9f), k.Slate, false,
                Vector3.back, Vector3.forward, Vector3.left, Vector3.right);
            FortressBox("Bartizan Crown", g, cc + new Vector3(-1f, FortT1 + 1.05f, -1f), cc + new Vector3(1f, FortT1 + 1.35f, 1f), k.SlateDark, false);
            for (int i = 0; i < 8; i++)
            {
                float a = i / 8f * Mathf.PI * 2f;
                var p = cc + new Vector3(Mathf.Clamp(Mathf.Cos(a) * 1.3f, -0.78f, 0.78f), FortT1 + 1.35f, Mathf.Clamp(Mathf.Sin(a) * 1.3f, -0.78f, 0.78f));
                FortressBox("Merlon", g, p + new Vector3(-0.22f, 0f, -0.22f), p + new Vector3(0.22f, 0.7f, 0.22f), k.SlateDark, false);
            }
        }

        /// <summary>Dressed stone over a searchlight tower's column (tower-local), leaving room for its bell.</summary>
        private static void FortressCladTower(Transform tower, FortressKit k, float w, float top, bool bellHole)
        {
            var rng = new System.Random(97 + tower.name.Length * 13);
            var b = new B();
            float h = w * 0.5f;
            var min = new Vector3(-h, 0f, -h);
            var max = new Vector3(h, top, h);
            FortressCladFace(b, rng, min, max, Vector3.back, null);
            FortressCladFace(b, rng, min, max, Vector3.left, null);
            FortressCladFace(b, rng, min, max, Vector3.right, null);
            FortressCladFace(b, rng, min, max, Vector3.forward, bellHole ? new[] { h - 0.5f, top - 1.3f, h + 0.5f, 99f } : null);
            MeshObj("Tower Masonry", tower, SaveMesh(b.ToMesh("FortressTowerMasonry"), "FortressTowerMasonry"), k.Blocks, Vector3.zero, Quaternion.identity, Vector3.one);
        }

        /// <summary>The wooden cradle on a tower top that the searchlight turns on: posts, rails, X braces, a plank deck and an iron turntable.</summary>
        private static void FortressLampCradle(Transform tower, FortressKit k, float top, float half)
        {
            var b = new B();
            Color wood = new Color(0.52f, 0.4f, 0.28f), woodD = new Color(0.37f, 0.27f, 0.19f);
            const float pH = 0.5f;
            float e = half - 0.06f;
            for (int i = 0; i < 4; i++)
            {
                float sx = (i & 1) == 0 ? -1f : 1f, sz = (i & 2) == 0 ? -1f : 1f;
                FortressBlockBox(b, new Vector3(sx * e, top + pH * 0.5f, sz * e), Vector3.right, Vector3.up, new Vector3(0.12f, pH, 0.12f), woodD);
            }
            foreach (float y in new[] { top + 0.1f, top + pH - 0.05f })
                for (int s = -1; s <= 1; s += 2)
                {
                    FortressBlockBox(b, new Vector3(0f, y, s * e), Vector3.right, Vector3.up, new Vector3(2f * half, 0.1f, 0.1f), wood);
                    FortressBlockBox(b, new Vector3(s * e, y, 0f), Vector3.forward, Vector3.up, new Vector3(2f * half, 0.1f, 0.1f), wood);
                }
            // X braces on each side.
            for (int s = -1; s <= 1; s += 2)
                for (int d = -1; d <= 1; d += 2)
                {
                    Vector3 p0 = new Vector3(-e * d, top + 0.12f, s * e), p1 = new Vector3(e * d, top + pH - 0.08f, s * e);
                    Vector3 ax = (p1 - p0).normalized;
                    FortressBlockBox(b, (p0 + p1) * 0.5f, ax, Vector3.Cross(Vector3.forward, ax), new Vector3((p1 - p0).magnitude, 0.07f, 0.06f), woodD);
                    Vector3 q0 = new Vector3(s * e, top + 0.12f, -e * d), q1 = new Vector3(s * e, top + pH - 0.08f, e * d);
                    Vector3 bx = (q1 - q0).normalized;
                    FortressBlockBox(b, (q0 + q1) * 0.5f, bx, Vector3.Cross(Vector3.right, bx), new Vector3((q1 - q0).magnitude, 0.07f, 0.06f), woodD);
                }
            // The plank deck.
            for (int i = 0; i < 5; i++)
            {
                float z = Mathf.Lerp(-(half - 0.1f), half - 0.1f, i / 4f);
                Color c = i % 2 == 0 ? wood : wood * 0.9f; c.a = 1f;
                FortressBlockBox(b, new Vector3(0f, top + pH + 0.035f, z), Vector3.right, Vector3.up, new Vector3(2f * half + 0.06f, 0.07f, 2f * half / 5f - 0.03f), c);
            }
            MeshObj("Lamp Cradle", tower, SaveMesh(b.ToMesh("FortressLampCradle"), "FortressLampCradle"), k.Painted, Vector3.zero, Quaternion.identity, Vector3.one);
            Prim(PrimitiveType.Cylinder, "Turntable", tower, new Vector3(0f, top + pH + 0.1f, 0f), new Vector3(half * 1.3f, 0.03f, half * 1.3f), k.Iron);
        }

        /// <summary>
        /// The searchlight drum (head-local, lens toward +Z at z 0.12): a ribbed iron drum with a front bezel and
        /// a rounded rear cap, a carry handle, trunnions and the fork that holds it, its pin under the head's pivot.
        /// </summary>
        private static Mesh FortressDrumMesh()
        {
            var b = new B();
            var prof = new[]
            {
                V2(0.16f, -1.0f), V2(0.3f, -0.985f), V2(0.4f, -0.94f), V2(0.45f, -0.86f), V2(0.46f, -0.78f),
                V2(0.49f, -0.76f), V2(0.49f, -0.71f), V2(0.46f, -0.69f), V2(0.46f, -0.47f), V2(0.49f, -0.45f), V2(0.49f, -0.4f),
                V2(0.46f, -0.38f), V2(0.46f, -0.17f), V2(0.49f, -0.15f), V2(0.49f, -0.1f), V2(0.47f, -0.08f), V2(0.47f, 0f),
                V2(0.53f, 0.02f), V2(0.53f, 0.1f), V2(0.47f, 0.12f),
            };
            var white = new Color[prof.Length];
            for (int i = 0; i < white.Length; i++) white[i] = Color.white;
            b.Append(FortressLathe(prof, white, 28, true, true, Color.white, 0f), Matrix4x4.Rotate(Quaternion.Euler(90f, 0f, 0f)), Color.white);
            LandmarkEllipsoid(b, new Vector3(0f, 0f, -1.0f), Vector3.right, Vector3.up, 0.1f, 0.1f, 0.05f, Color.white, 12, 6);
            var handle = LandmarkCurve(new[] { new Vector3(0f, 0.45f, -0.64f), new Vector3(0f, 0.6f, -0.52f), new Vector3(0f, 0.63f, -0.32f), new Vector3(0f, 0.59f, -0.17f), new Vector3(0f, 0.45f, -0.08f) }, 16);
            LandmarkTube(b, handle, null, LandmarkFill(handle.Length, 0.025f), LandmarkFill(handle.Length, 0.025f), LandmarkFill(handle.Length, Color.white), 8, true, true);
            for (int s = -1; s <= 1; s += 2)
            {
                LandmarkTube(b, new[] { new Vector3(s * 0.44f, 0f, -0.42f), new Vector3(s * 0.6f, 0f, -0.42f) }, null,
                    new[] { 0.065f, 0.065f }, new[] { 0.065f, 0.065f }, new[] { Color.white, Color.white }, 12, true, true);
                // The fork arm, from the trunnion down and forward to the base bar under the pivot.
                LandmarkTube(b, new[] { new Vector3(s * 0.6f, 0f, -0.42f), new Vector3(s * 0.62f, -0.3f, -0.2f), new Vector3(s * 0.62f, -0.52f, 0f) }, null,
                    new[] { 0.04f, 0.04f, 0.045f }, new[] { 0.04f, 0.04f, 0.045f }, new[] { Color.white, Color.white, Color.white }, 8, true, true);
            }
            LandmarkTube(b, new[] { new Vector3(-0.64f, -0.53f, 0f), new Vector3(0.64f, -0.53f, 0f) }, null,
                new[] { 0.05f, 0.05f }, new[] { 0.05f, 0.05f }, new[] { Color.white, Color.white }, 10, true, true);
            LandmarkTube(b, new[] { new Vector3(0f, -0.53f, 0f), new Vector3(0f, -0.62f, 0f) }, null,
                new[] { 0.08f, 0.08f }, new[] { 0.08f, 0.08f }, new[] { Color.white, Color.white }, 12, true, true);
            return SaveMesh(b.ToMesh("FortressSearchlightDrum"), "FortressSearchlightDrum");
        }

        // ------------------------------------------------------------------ the song jar (song_jar.png)

        /// <summary>The glass jar's radius at a height (its lathe profile).</summary>
        private static float FortressJarR(float y)
        {
            float[] ys = { 0f, 0.06f, 0.25f, 0.5f, 0.72f, 0.86f, 0.95f, 1f };
            float[] rs = { 0.38f, 0.41f, 0.43f, 0.435f, 0.43f, 0.41f, 0.37f, 0.36f };
            if (y <= ys[0]) return rs[0];
            for (int i = 1; i < ys.Length; i++)
                if (y <= ys[i]) return Mathf.Lerp(rs[i - 1], rs[i], (y - ys[i - 1]) / (ys[i] - ys[i - 1]));
            return rs[rs.Length - 1];
        }

        private static Color[] FortressWhite(int n)
        {
            var c = new Color[n];
            for (int i = 0; i < n; i++) c[i] = Color.white;
            return c;
        }

        /// <summary>The jar's iron base and top bands, four straps with brass knot inlay, bosses, and the brass music-note band.</summary>
        private static void FortressJarBands(Transform jar, FortressKit k)
        {
            var iron = new B();
            var brass = new B();
            Color w = Color.white;
            var baseProf = new[] { V2(0.47f, 0f), V2(0.475f, 0.03f), V2(0.455f, 0.045f), V2(0.455f, 0.215f), V2(0.47f, 0.225f), V2(0.47f, 0.255f), V2(0.44f, 0.27f) };
            iron.Append(FortressLathe(baseProf, FortressWhite(baseProf.Length), 36, true, false, w, 0f), Matrix4x4.identity, w);
            var topProf = new[] { V2(0.425f, 0.79f), V2(0.448f, 0.8f), V2(0.448f, 0.95f), V2(0.42f, 0.965f), V2(0.37f, 0.975f) };
            iron.Append(FortressLathe(topProf, FortressWhite(topProf.Length), 36, false, false, w, 0f), Matrix4x4.identity, w);

            for (int s = 0; s < 4; s++)
            {
                float a = (-90f + s * 90f) * Mathf.Deg2Rad;
                var o = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                var tan = new Vector3(-Mathf.Sin(a), 0f, Mathf.Cos(a));
                const int N = 14;
                var pts = new Vector3[N]; var ups = new Vector3[N];
                for (int i = 0; i < N; i++)
                {
                    float y = Mathf.Lerp(0.25f, 0.8f, i / (N - 1f));
                    pts[i] = o * (FortressJarR(y) + 0.012f) + Vector3.up * y;
                    ups[i] = o;
                }
                LandmarkTube(iron, pts, ups, LandmarkFill(N, 0.045f), LandmarkFill(N, 0.012f), FortressWhite(N), 8, true, true);
                // Knot inlay: two brass threads braiding down the strap.
                for (int ph = 0; ph < 2; ph++)
                {
                    const int M = 46;
                    var bp = new Vector3[M]; var bu = new Vector3[M];
                    for (int i = 0; i < M; i++)
                    {
                        float y = Mathf.Lerp(0.28f, 0.77f, i / (M - 1f));
                        float wv = Mathf.Sin(y / 0.09f * Mathf.PI * 2f + ph * Mathf.PI);
                        bp[i] = o * (FortressJarR(y) + 0.025f) + Vector3.up * y + tan * (0.026f * wv);
                        bu[i] = o;
                    }
                    LandmarkTube(brass, bp, bu, LandmarkFill(M, 0.007f), LandmarkFill(M, 0.005f), FortressWhite(M), 5, true, true);
                }
            }
            // Bosses on the bands: big where the straps meet them, small between.
            for (int i = 0; i < 8; i++)
            {
                float a = (-90f + i * 45f) * Mathf.Deg2Rad;
                var o = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                var tan = new Vector3(-Mathf.Sin(a), 0f, Mathf.Cos(a));
                float r = i % 2 == 0 ? 0.034f : 0.02f;
                LandmarkEllipsoid(iron, o * 0.457f + Vector3.up * 0.13f, tan, Vector3.up, r, r, r * 0.6f, w, 12, 6);
                LandmarkEllipsoid(iron, o * 0.449f + Vector3.up * 0.875f, tan, Vector3.up, r * 0.85f, r * 0.85f, r * 0.5f, w, 12, 6);
            }
            // The music-note band round the base: a staff of three lines and notes between the straps.
            foreach (float y in new[] { 0.095f, 0.13f, 0.165f })
                LandmarkRing(brass, new Vector3(0f, y, 0f), Vector3.up, 0.459f, 0.0035f, w, 64);
            for (int sct = 0; sct < 4; sct++)
                for (int n = 0; n < 3; n++)
                {
                    float a = (-45f + sct * 90f + (n - 1) * 17f) * Mathf.Deg2Rad;
                    var o = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                    var right = Vector3.Cross(o, Vector3.up).normalized;
                    float y = 0.11f + ((n + sct) % 3) * 0.0175f;
                    LandmarkNote(brass, o * 0.462f + Vector3.up * y, right, Vector3.up, o, 0.02f, w, (n + sct) % 3 == 1 ? 1 : 0);
                }
            // Knotwork round the top band: two threads braiding all the way round.
            for (int ph = 0; ph < 2; ph++)
            {
                const int M = 120;
                var bp = new Vector3[M]; var bu = new Vector3[M];
                for (int i = 0; i < M; i++)
                {
                    float a = i / (float)M * Mathf.PI * 2f;
                    var o = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                    bp[i] = o * 0.451f + Vector3.up * (0.875f + 0.034f * Mathf.Sin(a * 12f + ph * Mathf.PI));
                    bu[i] = o;
                }
                LandmarkTube(brass, bp, bu, LandmarkFill(M, 0.006f), LandmarkFill(M, 0.005f), FortressWhite(M), 5, false, false, true);
            }
            MeshObj("Iron Bands", jar, SaveMesh(iron.ToMesh("FortressJarBands"), "FortressJarBands"), k.Iron, Vector3.zero, Quaternion.identity, Vector3.one, isStatic: false);
            MeshObj("Brass Knotwork", jar, SaveMesh(brass.ToMesh("FortressJarKnotwork"), "FortressJarKnotwork"), k.Brass, Vector3.zero, Quaternion.identity, Vector3.one, isStatic: false);
        }

        /// <summary>The lid's brass rim, bosses, the upright ring handle and the hasp with its staple (they fly off with the lid).</summary>
        private static void FortressJarLidFittings(Transform lid, FortressKit k)
        {
            var iron = new B();
            var brass = new B();
            Color w = Color.white;
            LandmarkRing(brass, new Vector3(0f, 0.035f, 0f), Vector3.up, 0.468f, 0.012f, w, 56);
            for (int i = 0; i < 8; i++)
            {
                float a = (i + 0.5f) / 8f * Mathf.PI * 2f;
                var o = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                LandmarkEllipsoid(brass, o * 0.37f + Vector3.up * 0.1f, Vector3.right, Vector3.forward, 0.024f, 0.024f, 0.012f, w, 10, 6);
            }
            LandmarkTube(iron, new[] { new Vector3(0f, 0.15f, 0f), new Vector3(0f, 0.21f, 0f) }, null, new[] { 0.05f, 0.04f }, new[] { 0.05f, 0.04f }, new[] { w, w }, 12, true, true);
            LandmarkRing(iron, new Vector3(0f, 0.29f, 0f), Vector3.right, 0.085f, 0.02f, w, 28);
            FortressBlockBox(iron, new Vector3(0f, -0.07f, -0.468f), Vector3.right, Vector3.up, new Vector3(0.085f, 0.2f, 0.02f), w);
            LandmarkEllipsoid(iron, new Vector3(0f, 0.005f, -0.479f), Vector3.right, Vector3.up, 0.016f, 0.016f, 0.008f, w, 10, 6);
            LandmarkRing(iron, new Vector3(0f, -0.135f, -0.497f), Vector3.right, 0.024f, 0.007f, w, 16);
            MeshObj("Lid Fittings", lid, SaveMesh(iron.ToMesh("FortressJarLidFittings"), "FortressJarLidFittings"), k.Iron, Vector3.zero, Quaternion.identity, Vector3.one, isStatic: false);
            MeshObj("Lid Trim", lid, SaveMesh(brass.ToMesh("FortressJarLidTrim"), "FortressJarLidTrim"), k.Brass, Vector3.zero, Quaternion.identity, Vector3.one, isStatic: false);
        }

        /// <summary>The padlock hooked through the hasp's staple (pivot at the top of its shackle, body hanging below).</summary>
        private static Transform FortressJarPadlock(Transform jar, FortressKit k, Mats m)
        {
            var pl = new GameObject("Padlock").transform;
            pl.SetParent(jar, false);
            pl.localPosition = new Vector3(0f, 0.82f, -0.497f);
            Color w = Color.white;

            var shackle = new List<Vector3> { new Vector3(-0.045f, -0.085f, 0f), new Vector3(-0.045f, -0.02f, 0f) };
            for (int i = 1; i < 12; i++)
            {
                float a = Mathf.PI - i / 12f * Mathf.PI;
                shackle.Add(new Vector3(Mathf.Cos(a) * 0.045f, -0.02f + Mathf.Sin(a) * 0.045f, 0f));
            }
            shackle.Add(new Vector3(0.045f, -0.02f, 0f));
            shackle.Add(new Vector3(0.045f, -0.085f, 0f));
            var sb = new B();
            LandmarkTube(sb, shackle.ToArray(), null, LandmarkFill(shackle.Count, 0.009f), LandmarkFill(shackle.Count, 0.009f), FortressWhite(shackle.Count), 8, true, true);
            MeshObj("Shackle", pl, SaveMesh(sb.ToMesh("FortressPadlockShackle"), "FortressPadlockShackle"), k.Iron, Vector3.zero, Quaternion.identity, Vector3.one, isStatic: false);

            var body = new B();
            FortressBlockBox(body, new Vector3(0f, -0.147f, 0f), Vector3.right, Vector3.up, new Vector3(0.15f, 0.13f, 0.055f), w);
            FortressBlockBox(body, new Vector3(0f, -0.08f, 0f), Vector3.right, Vector3.up, new Vector3(0.16f, 0.02f, 0.065f), w);
            FortressBlockBox(body, new Vector3(0f, -0.213f, 0f), Vector3.right, Vector3.up, new Vector3(0.16f, 0.02f, 0.065f), w);
            foreach (float sx in new[] { -0.05f, 0.05f })
                LandmarkEllipsoid(body, new Vector3(sx, -0.105f, -0.028f), Vector3.right, Vector3.up, 0.01f, 0.01f, 0.006f, w, 8, 5);
            MeshObj("Body", pl, SaveMesh(body.ToMesh("FortressPadlockBody"), "FortressPadlockBody"), k.Brass, Vector3.zero, Quaternion.identity, Vector3.one, isStatic: false);

            var key = new B();
            LandmarkEllipsoid(key, new Vector3(0f, -0.135f, -0.0285f), Vector3.right, Vector3.up, 0.014f, 0.014f, 0.004f, w, 10, 5);
            FortressBlockBox(key, new Vector3(0f, -0.16f, -0.0285f), Vector3.right, Vector3.up, new Vector3(0.012f, 0.034f, 0.004f), w);
            MeshObj("Keyhole", pl, SaveMesh(key.ToMesh("FortressPadlockKeyhole"), "FortressPadlockKeyhole"), m.Eye, Vector3.zero, Quaternion.identity, Vector3.one, isStatic: false);
            return pl;
        }

        /// <summary>
        /// The song inside the jar: four swirling ribbons of light in the Helix colours (with bright cores and
        /// faded ends), sparkles, and a ring of glowing notes. The runtime spins them (SongJar.ribbons / ribbonNotes).
        /// </summary>
        private static void FortressJarRibbons(Transform jar, FortressKit k, out Transform ribbons, out Transform notes)
        {
            ribbons = new GameObject("Song Ribbons").transform;
            ribbons.SetParent(jar, false);
            var rb = new B();
            Base[] bases = { Base.A, Base.T, Base.C, Base.G };
            for (int i = 0; i < 4; i++)
            {
                Color col = Color.Lerp(BaseCol(bases[i]), Color.white, 0.08f);
                const int N = 64;
                var pts = new Vector3[N]; var ups = new Vector3[N]; var w = new float[N]; var cols = new Color[N];
                var core = new Vector3[N]; var coreCols = new Color[N];
                float turns = 1.15f + 0.12f * i, phase = i * Mathf.PI * 0.5f;
                for (int j = 0; j < N; j++)
                {
                    float u = j / (N - 1f);
                    float a = phase + u * turns * Mathf.PI * 2f;
                    float y = Mathf.Lerp(0.14f, 0.84f, u);
                    float r = Mathf.Max(0.12f, 0.17f + 0.11f * Mathf.Sin(u * Mathf.PI + i * 0.7f));
                    var o = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                    pts[j] = o * r + Vector3.up * y;
                    ups[j] = o;
                    float s = Mathf.Sin(u * Mathf.PI);
                    float fade = Mathf.Clamp01(s * 1.8f);
                    w[j] = 0.045f * Mathf.Sqrt(Mathf.Max(0.05f, s));
                    cols[j] = new Color(col.r, col.g, col.b, fade);
                    core[j] = pts[j] + o * 0.004f;
                    Color cc = Color.Lerp(col, Color.white, 0.65f);
                    coreCols[j] = new Color(cc.r, cc.g, cc.b, fade);
                }
                LandmarkTube(rb, pts, ups, w, LandmarkFill(N, 0.003f), cols, 6, false, false);
                LandmarkTube(rb, core, ups, LandmarkFill(N, 0.009f), LandmarkFill(N, 0.003f), coreCols, 5, false, false);
            }
            var rng = new System.Random(717);
            for (int i = 0; i < 26; i++)
            {
                float a = (float)rng.NextDouble() * Mathf.PI * 2f, r = 0.05f + 0.25f * (float)rng.NextDouble();
                var p = new Vector3(Mathf.Cos(a) * r, Mathf.Lerp(0.15f, 0.85f, (float)rng.NextDouble()), Mathf.Sin(a) * r);
                LandmarkGem(rb, p, Vector3.right, Vector3.up, Vector3.forward, 0.008f, 0.018f, 0.008f, Color.white, new Color(1f, 0.9f, 0.6f), 4);
            }
            var rm = MeshObj("Ribbons", ribbons, SaveMesh(rb.ToMesh("FortressJarRibbons"), "FortressJarRibbons"), k.Ribbons, Vector3.zero, Quaternion.identity, Vector3.one, isStatic: false);
            CreatureNoShadow(rm);

            notes = new GameObject("Song Notes").transform;
            notes.SetParent(jar, false);
            var nb = new B();
            for (int i = 0; i < 9; i++)
            {
                float a = i / 9f * Mathf.PI * 2f + 0.3f;
                var o = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                float r = 0.2f + 0.08f * ((i * 7) % 3) / 2f;
                float y = 0.26f + 0.5f * ((i * 5) % 9) / 8f;
                Color col = Color.Lerp(BaseCol(bases[i % 4]), Color.white, 0.3f);
                LandmarkNote(nb, o * r + Vector3.up * y, Vector3.Cross(o, Vector3.up).normalized, Vector3.up, o, 0.03f, col, i % 3 == 0 ? 1 : 0);
            }
            var nm = MeshObj("Notes", notes, SaveMesh(nb.ToMesh("FortressJarNotes"), "FortressJarNotes"), k.Ribbons, Vector3.zero, Quaternion.identity, Vector3.one, isStatic: false);
            CreatureNoShadow(nm);
        }

        // ------------------------------------------------------------------ masonry helpers

        /// <summary>A quad facing n (v = its up, extents hu across and hv up), wound to face n.</summary>
        private static void FortressQuad(B b, Vector3 c, Vector3 n, Vector3 v, float hu, float hv, Color col)
        {
            Vector3 u = Vector3.Cross(n, v).normalized;
            int i0 = b.Add(c - u * hu + v * hv, n, col);
            b.Add(c + u * hu + v * hv, n, col);
            b.Add(c + u * hu - v * hv, n, col);
            b.Add(c - u * hu - v * hv, n, col);
            b.Tri(i0, i0 + 1, i0 + 2);
            b.Tri(i0, i0 + 2, i0 + 3);
        }

        /// <summary>
        /// An oriented box (size along ax, ay and their cross product) with flat faces; the top (+ay) face is a
        /// little lighter. skipFace (0..5 = +ax, -ax, +ay, -ay, +az, -az) leaves one face out.
        /// </summary>
        private static void FortressBlockBox(B b, Vector3 c, Vector3 ax, Vector3 ay, Vector3 size, Color col, int skipFace = -1)
        {
            ax = ax.sqrMagnitude > 1e-12f ? ax.normalized : Vector3.right;
            ay = ay - ax * Vector3.Dot(ay, ax);
            ay = ay.sqrMagnitude > 1e-12f ? ay.normalized : Vector3.Cross(ax, Mathf.Abs(ax.y) < 0.9f ? Vector3.up : Vector3.forward).normalized;
            Vector3 az = Vector3.Cross(ax, ay).normalized;
            float hx = size.x * 0.5f, hy = size.y * 0.5f, hz = size.z * 0.5f;
            col.a = 1f;
            Color top = col * 1.07f; top.a = 1f;
            Color bot = col * 0.88f; bot.a = 1f;
            if (skipFace != 0) FortressQuad(b, c + ax * hx, ax, ay, hz, hy, col);
            if (skipFace != 1) FortressQuad(b, c - ax * hx, -ax, ay, hz, hy, col);
            if (skipFace != 2) FortressQuad(b, c + ay * hy, ay, az, hx, hz, top);
            if (skipFace != 3) FortressQuad(b, c - ay * hy, -ay, az, hx, hz, bot);
            if (skipFace != 4) FortressQuad(b, c + az * hz, az, ax, hy, hx, col);
            if (skipFace != 5) FortressQuad(b, c - az * hz, -az, ax, hy, hx, col);
        }

        /// <summary>A convex block from 8 corners (front 0-3, back 4-7, same order), each facet facing out.</summary>
        private static void FortressHexa(B b, Vector3[] c, Color col)
        {
            Vector3 centre = Vector3.zero;
            foreach (var p in c) centre += p;
            centre /= c.Length;
            int[,] faces = { { 0, 1, 2, 3 }, { 4, 5, 6, 7 }, { 0, 1, 5, 4 }, { 3, 2, 6, 7 }, { 0, 3, 7, 4 }, { 1, 2, 6, 5 } };
            for (int f = 0; f < 6; f++)
            {
                Color fc = f == 3 ? col * 1.06f : col; fc.a = 1f;
                LandmarkFacet(b, c[faces[f, 0]], c[faces[f, 1]], c[faces[f, 2]], centre, fc);
                LandmarkFacet(b, c[faces[f, 0]], c[faces[f, 2]], c[faces[f, 3]], centre, fc);
            }
        }

        /// <summary>
        /// Dressed stone blocks laid in staggered courses over a vertical face: origin = the face's bottom-left
        /// (seen from outside), right = along the face; the blocks stand out of it (Cross(up, right)). holes =
        /// rectangles (x0, y0, x1, y1 in face metres) kept clear. Mortar is the wall showing in the gaps.
        /// </summary>
        private static void FortressClad(B b, System.Random rng, Vector3 origin, Vector3 right, float width, float height, float[] holes, float course = 0.5f)
        {
            if (width <= 0.1f || height <= 0.1f) return;
            right.Normalize();
            Vector3 up = Vector3.up, outN = Vector3.Cross(up, right).normalized;
            int rows = Mathf.Max(1, Mathf.RoundToInt(height / course));
            float ch = height / rows;
            const float gap = 0.045f;
            var segs = new List<Vector2>();
            var next = new List<Vector2>();
            for (int r = 0; r < rows; r++)
            {
                float y0 = r * ch, y1 = y0 + ch;
                float x = -(r % 2 == 0 ? 0f : 0.5f) - (float)rng.NextDouble() * 0.25f;
                while (x < width)
                {
                    float len = Mathf.Lerp(0.75f, 1.3f, (float)rng.NextDouble());
                    float a = Mathf.Max(0f, x), c = Mathf.Min(width, x + len);
                    x += len;
                    segs.Clear();
                    segs.Add(new Vector2(a, c));
                    if (holes != null)
                        for (int h = 0; h + 3 < holes.Length; h += 4)
                        {
                            if (holes[h + 3] <= y0 || holes[h + 1] >= y1) continue;
                            next.Clear();
                            foreach (var s in segs)
                            {
                                if (holes[h + 2] <= s.x || holes[h] >= s.y) { next.Add(s); continue; }
                                if (holes[h] > s.x) next.Add(new Vector2(s.x, holes[h]));
                                if (holes[h + 2] < s.y) next.Add(new Vector2(holes[h + 2], s.y));
                            }
                            segs.Clear();
                            segs.AddRange(next);
                        }
                    foreach (var s in segs)
                    {
                        if (s.y - s.x < 0.15f) continue;
                        float depth = Mathf.Lerp(0.025f, 0.065f, (float)rng.NextDouble());
                        Color col = Color.Lerp(new Color(0.33f, 0.335f, 0.36f), new Color(0.47f, 0.47f, 0.48f), (float)rng.NextDouble());
                        if (rng.NextDouble() < 0.12) col *= 0.78f;
                        if (rng.NextDouble() < 0.08) col = Color.Lerp(col, new Color(0.52f, 0.47f, 0.4f), 0.5f);
                        float damp = Mathf.Clamp01(1f - (origin.y + y0 - FortRock) / 1.6f);
                        col = Color.Lerp(col, new Color(0.3f, 0.34f, 0.28f), damp * 0.45f * (float)rng.NextDouble());
                        col.a = 1f;
                        Vector3 centre = origin + right * ((s.x + s.y) * 0.5f) + up * ((y0 + y1) * 0.5f) + outN * (depth * 0.5f - 0.01f);
                        FortressBlockBox(b, centre, right, up, new Vector3(s.y - s.x - gap, ch - gap, depth + 0.01f), col, 4);
                    }
                }
            }
        }

        /// <summary>Clads one vertical face (outward dir = ±X or ±Z) of an axis-aligned box.</summary>
        private static void FortressCladFace(B b, System.Random rng, Vector3 min, Vector3 max, Vector3 dir, float[] holes)
        {
            float hgt = max.y - min.y;
            if (dir.z < -0.5f) FortressClad(b, rng, new Vector3(min.x, min.y, min.z), Vector3.right, max.x - min.x, hgt, holes);
            else if (dir.z > 0.5f) FortressClad(b, rng, new Vector3(max.x, min.y, max.z), Vector3.left, max.x - min.x, hgt, holes);
            else if (dir.x < -0.5f) FortressClad(b, rng, new Vector3(min.x, min.y, max.z), Vector3.back, max.z - min.z, hgt, holes);
            else FortressClad(b, rng, new Vector3(max.x, min.y, min.z), Vector3.forward, max.z - min.z, hgt, holes);
        }

        /// <summary>A stone box (core material, optional collider) with dressed blocks over the given faces.</summary>
        private static void FortressDressedBox(Transform g, B clad, System.Random rng, Vector3 min, Vector3 max, Material core, bool collider, params Vector3[] faces)
        {
            FortressBox("Dressed Stone", g, min, max, core, collider);
            foreach (var f in faces) FortressCladFace(clad, rng, min, max, f, null);
        }

        // ------------------------------------------------------------------ building helpers

        private static Transform FortressGroup(string name, Transform root)
        {
            var g = new GameObject(name).transform;
            g.SetParent(root, false);
            return g;
        }

        /// <summary>A static box between two local corners (with a collider unless told otherwise).</summary>
        private static Transform FortressBox(string name, Transform parent, Vector3 min, Vector3 max, Material mat, bool collider = true)
        {
            Vector3 lo = Vector3.Min(min, max), hi = Vector3.Max(min, max);
            var t = Prim(PrimitiveType.Cube, name, parent, (lo + hi) * 0.5f, hi - lo, mat, collider);
            t.gameObject.isStatic = true;
            return t;
        }

        /// <summary>An invisible box collider between two local corners.</summary>
        private static void FortressCollider(string name, Transform parent, Vector3 min, Vector3 max)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = (min + max) * 0.5f;
            go.isStatic = true;
            var bc = go.AddComponent<BoxCollider>();
            bc.size = new Vector3(Mathf.Abs(max.x - min.x), Mathf.Abs(max.y - min.y), Mathf.Abs(max.z - min.z));
        }

        /// <summary>A box lying along the line a→b (its bottom on the line), width across, height up.</summary>
        private static void FortressSloped(string name, Transform parent, Vector3 a, Vector3 b, float width, float height, Material mat, bool collider)
        {
            Vector3 d = b - a;
            var rot = Quaternion.LookRotation(d.normalized, Vector3.up);
            var t = Prim(PrimitiveType.Cube, name, parent, (a + b) * 0.5f + rot * Vector3.up * (height * 0.5f), new Vector3(width, height, d.magnitude), mat, collider);
            t.localRotation = rot;
            t.gameObject.isStatic = true;
        }

        /// <summary>
        /// A solid ramp (wedge) between x0 and x1, rising from (z0, y0) to (z1, y1), down to yb underneath,
        /// with a mesh collider. z1 must be greater than z0.
        /// </summary>
        private static void FortressWedge(string name, Transform parent, float x0, float x1, float z0, float y0, float z1, float y1, float yb, Material mat)
        {
            var b = new B();
            Color w = Color.white;
            Vector3 A = new Vector3(x0, y0, z0), Bt = new Vector3(x1, y0, z0), C = new Vector3(x1, y1, z1), D = new Vector3(x0, y1, z1);
            Vector3 a = new Vector3(x0, yb, z0), bb = new Vector3(x1, yb, z0), c = new Vector3(x1, yb, z1), d = new Vector3(x0, yb, z1);
            b.FlatTri(A, D, C, w, w, w); b.FlatTri(A, C, Bt, w, w, w);      // top
            b.FlatTri(a, A, Bt, w, w, w); b.FlatTri(a, Bt, bb, w, w, w);    // low end
            b.FlatTri(d, c, C, w, w, w); b.FlatTri(d, C, D, w, w, w);       // high end
            b.FlatTri(a, d, D, w, w, w); b.FlatTri(a, D, A, w, w, w);       // -x side
            b.FlatTri(bb, Bt, C, w, w, w); b.FlatTri(bb, C, c, w, w, w);    // +x side
            var mesh = SaveMesh(b.ToMesh("FortressRamp"), "FortressRamp");
            var t = MeshObj(name, parent, mesh, mat, Vector3.zero, Quaternion.identity, Vector3.one);
            t.gameObject.AddComponent<MeshCollider>().sharedMesh = mesh;
        }

        /// <summary>Merlons (visual only) along a straight edge at height y; skip(p) leaves gaps.</summary>
        private static void FortressMerlons(Transform parent, Vector3 from, Vector3 to, bool alongX, Material mat, System.Func<Vector3, bool> skip, float height = 0.9f)
        {
            Vector3 d = to - from;
            float len = d.magnitude;
            int n = Mathf.Max(1, Mathf.FloorToInt(len / 1.6f));
            for (int i = 0; i <= n; i++)
            {
                Vector3 p = from + d * (i / (float)n);
                if (skip != null && skip(p)) continue;
                Vector3 size = alongX ? new Vector3(0.8f, height, 0.5f) : new Vector3(0.5f, height, 0.8f);
                var t = Prim(PrimitiveType.Cube, "Merlon", parent, p + Vector3.up * (height * 0.5f), size, mat);
                t.gameObject.isStatic = true;
            }
        }

        /// <summary>An iron-railed ladder with wooden rungs: foot at a local point, facing (into the wall) along yaw.</summary>
        private static void FortressLadder(Transform parent, FortressKit k, string name, Vector3 foot, float yaw, float height)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = foot;
            go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            var ladder = go.AddComponent<Ladder>();
            ladder.height = height;
            ladder.width = 0.62f;

            var b = new B();
            Color iron = new Color(0.3f, 0.31f, 0.34f), ironDark = new Color(0.18f, 0.18f, 0.21f);
            Color wood = new Color(0.55f, 0.46f, 0.36f), woodDark = new Color(0.38f, 0.31f, 0.25f);
            float railH = height + 0.9f;
            for (int s = -1; s <= 1; s += 2)
            {
                b.Append(PM.Box(new Vector3(0.06f, railH, 0.07f), iron, ironDark), Matrix4x4.Translate(new Vector3(s * 0.31f, railH * 0.5f, -0.06f)), Color.white);
                // Brackets pinning the rails to the wall.
                for (float y = 1.2f; y < height; y += 2.2f)
                    b.Append(PM.Box(new Vector3(0.05f, 0.05f, 0.14f), ironDark, ironDark), Matrix4x4.Translate(new Vector3(s * 0.31f, y, 0.0f)), Color.white);
            }
            for (float y = 0.3f; y < height + 0.05f; y += 0.3f)
                b.Append(PM.Box(new Vector3(0.62f, 0.05f, 0.06f), wood, woodDark), Matrix4x4.Translate(new Vector3(0f, y, -0.06f)), Color.white);
            MeshObj("Ladder Mesh", go.transform, SaveMesh(b.ToMesh("FortressLadder"), "FortressLadder"), k.Painted, Vector3.zero, Quaternion.identity, Vector3.one);
        }

        private static void FortressBannerAt(Transform parent, FortressKit k, Vector3 top, float yaw, bool large = false)
        {
            float half = large ? 1.1f : 0.78f;
            var rod = Prim(PrimitiveType.Cylinder, "Banner Rod", parent, top + new Vector3(0f, 0.05f, -0.06f), new Vector3(0.05f, half, 0.05f), k.Iron);
            rod.localRotation = Quaternion.Euler(0f, yaw, 90f);
            MeshObj("Banner", parent, large && k.Banner2 != null ? k.Banner2 : k.Banner1, k.Banner, top, Quaternion.Euler(0f, yaw, 0f), Vector3.one);
            // Iron finials on the rod ends.
            foreach (float sx in new[] { -1f, 1f })
                Prim(PrimitiveType.Sphere, "Rod Finial", parent, top + Quaternion.Euler(0f, yaw, 0f) * new Vector3(sx * half, 0.05f, -0.06f), Vector3.one * 0.09f, k.Iron);
        }

        private static void FortressCrate(Transform parent, Mats m, Vector3 floor, float size, float yaw)
        {
            var t = Prim(PrimitiveType.Cube, "Crate", parent, floor + Vector3.up * (size * 0.5f), Vector3.one * size, m.Wood, collider: true);
            t.localRotation = Quaternion.Euler(0f, yaw, 0f);
            t.gameObject.isStatic = true;
            // Dark edge battens.
            for (int s = -1; s <= 1; s += 2)
                Prim(PrimitiveType.Cube, "Batten", t, new Vector3(0f, s * 0.42f, 0f), new Vector3(1.03f, 0.1f, 1.03f), m.WoodDark, local: true);
        }
    }
}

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
    // Architecture: dark coursed slate, iron, grey banners with a closed-mouth emblem, gagged silent bells.
    public static partial class PrototypeSceneBuilder
    {
        private const float FortressBearing = 145f;     // degrees from +x (east) towards +z (north): north-west
        private const float FortressDistance = 320f;    // metres from the home island's centre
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
            public Mesh Barrel, BarrelLid, Bell, Banner1, Jar, JarLid;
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
            k.Slate = Mats.Toon("FortressSlate", new Color(0.41f, 0.43f, 0.48f));
            FortressStone(k.Slate, 0.55f, new Color(0.24f, 0.25f, 0.33f));
            k.SlateDark = Mats.Toon("FortressSlateDark", new Color(0.28f, 0.29f, 0.33f));
            FortressStone(k.SlateDark, 0.42f, new Color(0.17f, 0.18f, 0.25f));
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

            var jar = FortressLathe(new[] { V2(0.3f, 0f), V2(0.38f, 0.08f), V2(0.42f, 0.35f), V2(0.41f, 0.62f), V2(0.33f, 0.8f), V2(0.23f, 0.9f), V2(0.22f, 1.0f) },
                new[] { Color.white, Color.white, Color.white, Color.white, Color.white, Color.white, Color.white }, 24, true, false, new Color(0.6f, 0.6f, 0.6f), 0f);
            k.Jar = SaveMesh(jar.ToMesh("FortressJar"), "FortressJar");
            Color lidIron = new Color(0.3f, 0.3f, 0.33f), lidTop = new Color(0.42f, 0.42f, 0.46f);
            k.JarLid = SaveMesh(FortressLathe(new[] { V2(0.27f, 0f), V2(0.28f, 0.06f), V2(0.24f, 0.1f), V2(0.12f, 0.13f), V2(0.07f, 0.17f), V2(0.08f, 0.24f), V2(0f, 0.26f) },
                new[] { lidIron, lidIron, lidTop, lidIron, lidIron, lidTop, lidTop }, 20, true, false, lidIron, 0f).ToMesh("FortressJarLid"), "FortressJarLid");

            k.Banner1 = SaveMesh(FortressBannerBuilder(1.3f, 3.2f).ToMesh("FortressBanner"), "FortressBanner");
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
        /// An iron-grey banner hanging down from the origin (facing -Z) with a swallowtail and the fortress
        /// emblem: a pale round face with closed eyes and a stitched-shut mouth. Vertex alpha = flutter weight.
        /// </summary>
        private static B FortressBannerBuilder(float w, float h)
        {
            var b = new B();
            const int cols = 6, rows = 14;
            Color cloth = new Color(0.38f, 0.4f, 0.44f), border = new Color(0.24f, 0.25f, 0.29f);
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

            // Emblem: a dark ring, a pale face, closed eyes and a stitched mouth, layered just in front.
            float ey = -h * 0.36f;
            FortressBannerDisc(b, new Vector3(0f, ey, -0.006f), 0.47f, border * 0.8f, Flutter(ey));
            FortressBannerDisc(b, new Vector3(0f, ey, -0.012f), 0.4f, new Color(0.84f, 0.84f, 0.82f), Flutter(ey));
            Color ink = new Color(0.14f, 0.13f, 0.17f);
            foreach (float sx in new[] { -1f, 1f })
                FortressBannerRect(b, new Vector3(sx * 0.14f, ey + 0.1f, -0.018f), 0.13f, 0.028f, sx * 8f, ink, Flutter(ey));
            float my = ey - 0.13f;
            FortressBannerRect(b, new Vector3(0f, my, -0.018f), 0.36f, 0.04f, 0f, ink, Flutter(my));
            for (int s = -2; s <= 2; s++)
                FortressBannerRect(b, new Vector3(s * 0.065f, my, -0.022f), 0.022f, 0.13f, 0f, ink, Flutter(my));
            return b;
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
            s.Capsule(CV(0.1f, 2.22f, -0.12f), CV(0.2f, 2.16f, -0.02f), 0.02f, 0.008f, vio, 0.02f);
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
            s.Mesh(b, 0.02f, 0.05f, 0.35f);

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
                h.Capsule(k2, k3, 0.0062f, 0.0018f, claw, 0.002f);
            }
            Vector3 t0 = wrist + a * 0.03f + f * 0.03f;
            Vector3 t1 = t0 + (a * 0.5f + f * 0.8f - n * 0.25f).normalized * 0.042f;
            Vector3 t2 = t1 + (a - n * 0.6f).normalized * 0.036f;
            h.Capsule(t0, t1, 0.01f, 0.0085f, skin, 0.004f);
            h.Capsule(t1, t2, 0.0075f, 0.002f, claw, 0.002f);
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

            // The gate: a raised iron portcullis under the lintel and two heavy doors swung back inside.
            for (float x = 4.25f; x < 8f; x += 0.42f)
                Prim(PrimitiveType.Cube, "Portcullis Bar", g, new Vector3(x, FortRock + 3.55f, zo + 0.8f), new Vector3(0.07f, 0.55f, 0.07f), k.Iron);
            Prim(PrimitiveType.Cube, "Portcullis Rail", g, new Vector3(6f, FortRock + 3.32f, zo + 0.8f), new Vector3(3.9f, 0.08f, 0.08f), k.Iron);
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

            // Banners on the outer face of the front wall (flanking the gate and by the culvert).
            foreach (float x in new[] { 1.8f, 10.2f, -8f })
                FortressBannerAt(g, k, new Vector3(x, FortT1 - 0.75f, zo - 0.07f), 0f);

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
                FortressBannerAt(g, k, new Vector3(x, FortT2 - 0.8f, 9.88f), 0f);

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
            var lid = MeshObj("Lid", jarGo.transform, k.JarLid, k.Painted, new Vector3(0f, 0.98f, 0f), Quaternion.identity, Vector3.one, isStatic: false);
            var song = new GameObject("Song").transform;
            song.SetParent(jarGo.transform, false);
            song.localPosition = new Vector3(0f, 0.45f, 0f);
            CreatureNoShadow(Prim(PrimitiveType.Sphere, "Song Light", song, Vector3.zero, Vector3.one * 0.42f, k.Song));
            CreatureNoShadow(Prim(PrimitiveType.Sphere, "Song Core", song, Vector3.zero, Vector3.one * 0.2f, m.Glow));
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
            Prim(PrimitiveType.Cylinder, "Lamp Pedestal", tower, new Vector3(0f, top + 0.25f, 0f), new Vector3(0.7f, 0.25f, 0.7f), k.Iron);

            var head = new GameObject("Lamp Head").transform;
            head.SetParent(tower, false);
            head.localPosition = new Vector3(0f, top + 1.15f, 0f);
            var housing = Prim(PrimitiveType.Cylinder, "Housing", head, new Vector3(0f, 0f, -0.35f), new Vector3(1.0f, 0.45f, 1.0f), k.Iron, local: true);
            housing.localRotation = Quaternion.Euler(90f, 0f, 0f);
            var rim = Prim(PrimitiveType.Cylinder, "Rim", head, new Vector3(0f, 0f, 0.1f), new Vector3(1.12f, 0.05f, 1.12f), k.Iron, local: true);
            rim.localRotation = Quaternion.Euler(90f, 0f, 0f);
            var back = Prim(PrimitiveType.Sphere, "Back", head, new Vector3(0f, 0f, -0.8f), new Vector3(0.95f, 0.95f, 0.5f), k.Iron, local: true);
            var lens = Prim(PrimitiveType.Cylinder, "Lens", head, new Vector3(0f, 0f, 0.13f), new Vector3(0.86f, 0.02f, 0.86f), k.Lens, local: true);
            lens.localRotation = Quaternion.Euler(90f, 0f, 0f);
            for (int s = -1; s <= 1; s += 2)
                Prim(PrimitiveType.Cube, "Yoke Arm", head, new Vector3(s * 0.6f, -0.35f, -0.3f), new Vector3(0.1f, 0.8f, 0.26f), k.Iron, local: true);
            Prim(PrimitiveType.Cube, "Yoke Base", head, new Vector3(0f, -0.75f, -0.3f), new Vector3(1.3f, 0.1f, 0.3f), k.Iron, local: true);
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

        private static void FortressBannerAt(Transform parent, FortressKit k, Vector3 top, float yaw)
        {
            var rod = Prim(PrimitiveType.Cylinder, "Banner Rod", parent, top + new Vector3(0f, 0.05f, -0.06f), new Vector3(0.05f, 0.78f, 0.05f), k.Iron);
            rod.localRotation = Quaternion.Euler(0f, yaw, 90f);
            MeshObj("Banner", parent, k.Banner1, k.Banner, top, Quaternion.Euler(0f, yaw, 0f), Vector3.one);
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

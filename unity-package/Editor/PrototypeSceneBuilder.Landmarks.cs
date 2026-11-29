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
    // Landmarks module: rebuilds the look of two landmark props from the creator's concept art
    // (docs/concept-art/props/singing_stone.png and song_tree.png), in place, after everything else is built.
    //
    //  - The Singing Stone (built by BuildSongStone in the main builder): a tall mossy weathered standing stone,
    //    carved in relief with a Celtic-knot double helix, music staves, a treble clef and spiral glyphs, set
    //    with four gems in a column in the Helix colours (red A, gold T, blue C, green G, top to bottom). The
    //    object, its SongStone, LockOnTarget, label and the "Stone" collider object are kept; the visual
    //    renderers are replaced and handed to SongStone.glowRenderers (it greys them through _Saturation until
    //    restored, and the gems carry their own emission so they glow once colour returns). Gem halos are
    //    built switched off and handed to SongStone.restoreGlows if that field exists.
    //  - The Song Tree ("Song Tree (silenced)", BuildSongTree in the main builder): a giant tree whose trunk is
    //    three strands twisting in a helix (one carries a glowing band of carved notes), sprawling roots over
    //    rune stones carved with triquetra knots, a wide umbrella canopy shading red, gold, blue and green with
    //    glowing flowers, and bronze wind chimes, crystals, cylinders and triskele charms hanging on cords from
    //    the boughs (they sway in the wind through the toon shader's vertex-alpha wind). The root object, its
    //    name (MapScreen finds it), the "Tree" child and its CapsuleCollider are kept.
    //
    // Must run late (after BuildCast, which places the Song Spirit beside the stone, and after BuildSilentOrgan).
    public static partial class PrototypeSceneBuilder
    {
        static partial void BuildLandmarks(IslandGenerator gen, Transform island, Mats m, GameObject systems);

        static partial void BuildLandmarks(IslandGenerator gen, Transform island, Mats m, GameObject systems)
        {
            // Own random stream (restored afterwards), so this module doesn't reshuffle the ones after it.
            var savedRng = _rng;
            _rng = new System.Random(6262);
            try
            {
                LandmarkRebuildStone(m);
                LandmarkRebuildSongTree(gen, island, m);
            }
            finally
            {
                _rng = savedRng;
            }
        }

        // ================================================================== the Singing Stone

        private const float LandmarkStoneH = 2.85f;

        private static float LandmarkStoneTop(float t) =>
            t > 0.8f ? Mathf.Sqrt(Mathf.Max(0.03f, 1f - Mathf.Pow((t - 0.8f) / 0.2f, 2f))) : 1f;

        /// <summary>Half width of the stone (local X) at a height.</summary>
        private static float LandmarkStoneW(float y)
        {
            float t = Mathf.Clamp01(y / LandmarkStoneH);
            return (Mathf.Lerp(0.95f, 0.62f, t) + 0.18f * Mathf.Clamp01((0.35f - y) / 0.8f)) * LandmarkStoneTop(t);
        }

        /// <summary>Half depth of the stone (local Z) at a height.</summary>
        private static float LandmarkStoneD(float y)
        {
            float t = Mathf.Clamp01(y / LandmarkStoneH);
            return (Mathf.Lerp(0.6f, 0.4f, t) + 0.14f * Mathf.Clamp01((0.35f - y) / 0.8f)) * LandmarkStoneTop(t);
        }

        private static float LandmarkStoneLean(float y)
        {
            float t = Mathf.Clamp01(y / LandmarkStoneH);
            return 0.07f * t * t;
        }

        /// <summary>How much of the carved front panel a point is in (0 = rough rock, 1 = smooth carved face).</summary>
        private static float LandmarkStoneCalm(float ex, float ez, float y)
        {
            float front = Mathf.Clamp01((-ez - 0.45f) / 0.3f) * Mathf.Clamp01((0.99f - Mathf.Abs(ex)) / 0.25f);
            float band = Mathf.Clamp01((y - 0.2f) / 0.2f) * Mathf.Clamp01((2.75f - y) / 0.2f);
            return front * band;
        }

        /// <summary>
        /// The stone's surface: a superellipse cross-section (flat-ish front for the carvings) tapering to a
        /// rounded top, with weathered lumps that calm down over the carved front panel. Front is local -Z.
        /// </summary>
        private static Vector3 LandmarkStoneSurf(float th, float y)
        {
            float c = Mathf.Cos(th), s = Mathf.Sin(th);
            float ex = Mathf.Sign(c) * Mathf.Pow(Mathf.Abs(c), 0.77f);
            float ez = Mathf.Sign(s) * Mathf.Pow(Mathf.Abs(s), 0.77f);
            float w = LandmarkStoneW(y), d = LandmarkStoneD(y);
            var p = new Vector3(ex * w + LandmarkStoneLean(y), y, ez * d);
            float calm = LandmarkStoneCalm(ex, ez, y);
            var q = new Vector3(p.x * 1.3f, y * 0.9f, p.z * 1.3f);
            float n = LandmarkNoise(q * 1.4f, 3.1f) * 0.085f + LandmarkNoise(q * 3.7f, 7.7f) * 0.03f;
            // A few broken chunks (stepped noise) on the rough sides.
            float chunk = Mathf.Round(LandmarkNoise(q * 0.9f, 11.3f) * 3f) / 3f * 0.05f;
            n = (n + chunk) * (1f - 0.88f * calm);
            return p + new Vector3(c, 0f, s) * n;
        }

        /// <summary>The point (and outward normal) on the carved front at a front-panel x (from the centre line) and height.</summary>
        private static void LandmarkStoneFront(float x, float y, out Vector3 p, out Vector3 n)
        {
            float w = Mathf.Max(0.05f, LandmarkStoneW(y));
            float ex = Mathf.Clamp(x / w, -0.97f, 0.97f);
            float c = Mathf.Sign(ex) * Mathf.Pow(Mathf.Abs(ex), 1f / 0.77f);
            float s = -Mathf.Sqrt(Mathf.Max(0f, 1f - c * c));
            float th = Mathf.Atan2(s, c);
            p = LandmarkStoneSurf(th, y);
            const float e = 0.01f;
            Vector3 dTh = LandmarkStoneSurf(th + e, y) - LandmarkStoneSurf(th - e, y);
            Vector3 dY = LandmarkStoneSurf(th, y + e) - LandmarkStoneSurf(th, y - e);
            n = Vector3.Cross(dY, dTh);
            var outward = new Vector3(c, 0f, s);
            if (n.sqrMagnitude < 1e-12f) n = outward;
            n.Normalize();
            if (Vector3.Dot(n, outward) < 0f) n = -n;
        }

        /// <summary>A frame on the carved front: right (viewer's right), up (world-up-ish), out (the normal).</summary>
        private static void LandmarkStoneFrame(Vector3 n, out Vector3 right, out Vector3 up)
        {
            up = Vector3.up - n * Vector3.Dot(Vector3.up, n);
            if (up.sqrMagnitude < 1e-6f) up = Vector3.forward;
            up.Normalize();
            right = Vector3.Cross(n, up).normalized;
        }

        private static void LandmarkRebuildStone(Mats m)
        {
            SongStone stone = null;
            foreach (var st in Object.FindObjectsByType<SongStone>(FindObjectsSortMode.None))
                if (st != null && st.name == "Singing Stone") { stone = st; break; }
            if (stone == null) stone = Object.FindFirstObjectByType<SongStone>();
            if (stone == null) { Debug.LogWarning("[God's Rhythm] Landmarks: no Singing Stone found; it keeps its old look."); return; }
            var root = stone.transform;

            // ---------------------------------------------------------- materials
            var stoneMat = Mats.Toon("LandmarkSingingStone", Color.white, vertexColor: true);
            Mats.SetColor(stoneMat, "_ShadeColor", new Color(0.56f, 0.56f, 0.7f));
            Mats.SetColor(stoneMat, "_OutlineColor", new Color(0.1f, 0.09f, 0.07f));
            Mats.Paint(stoneMat, 0.12f, 2.2f);
            Mats.SetFloat(stoneMat, "_AmbientStrength", 0.3f);
            Mats.SetFloat(stoneMat, "_Strata", 0.12f);
            Mats.SetFloat(stoneMat, "_StrataHeight", 0.35f);
            Mats.SetFloat(stoneMat, "_StrataWarp", 1.2f);
            Mats.SetFloat(stoneMat, "_CrackStrength", 0.5f);
            Mats.SetFloat(stoneMat, "_CrackScale", 2.2f);
            Mats.SetFloat(stoneMat, "_CavityStrength", 0.55f);
            Mats.SetColor(stoneMat, "_MossColor", new Color(0.34f, 0.45f, 0.17f));
            Mats.SetFloat(stoneMat, "_MossAmount", 0.4f);
            Mats.SetFloat(stoneMat, "_MossThreshold", 0.62f);
            EditorUtility.SetDirty(stoneMat);

            // ---------------------------------------------------------- the stone and its carvings (one mesh)
            var b = new B();
            LandmarkStoneBody(b);
            var gemSpots = new List<(Vector3 p, Vector3 n)>();
            LandmarkStoneCarvings(b, gemSpots);
            var mesh = SaveMesh(b.ToMesh("LandmarkSingingStone"), "LandmarkSingingStone");
            var hull = SaveMesh(LandmarkStoneHull(), "LandmarkSingingStoneHull");

            var body = root.Find("Stone");
            if (body == null)
            {
                body = new GameObject("Stone").transform;
                body.SetParent(root, false);
                body.gameObject.AddComponent<MeshFilter>();
                body.gameObject.AddComponent<MeshRenderer>();
            }
            body.localPosition = Vector3.zero;
            body.localRotation = Quaternion.Euler(0f, 0f, 2f);
            body.localScale = Vector3.one;
            body.gameObject.isStatic = false;
            LandmarkGetOrAdd<MeshFilter>(body.gameObject).sharedMesh = mesh;
            var bodyR = LandmarkGetOrAdd<MeshRenderer>(body.gameObject);
            bodyR.sharedMaterial = stoneMat;
            var mc = LandmarkGetOrAdd<MeshCollider>(body.gameObject);
            mc.sharedMesh = hull;
            mc.convex = true;

            // The old rune disc goes (the gems take its place).
            var rune = root.Find("Rune");
            if (rune != null) Object.DestroyImmediate(rune.gameObject);

            // ---------------------------------------------------------- the four gems (red A, gold T, blue C, green G, top down)
            var glows = new List<Renderer> { bodyR };
            var restore = new List<GameObject>();
            Base[] order = { Base.A, Base.T, Base.C, Base.G };
            string[] names = { "Red", "Gold", "Blue", "Green" };
            for (int k = 0; k < 4 && k < gemSpots.Count; k++)
            {
                Color col = BaseCol(order[k]);
                var gemMat = Mats.Toon("LandmarkStoneGem" + names[k], col, outline: false);
                Mats.SetColor(gemMat, "_ShadeColor", col * 0.62f);
                Mats.SetColor(gemMat, "_SpecColor", Color.white);
                Mats.SetFloat(gemMat, "_SpecSize", 0.2f);
                Mats.SetFloat(gemMat, "_RimStrength", 0.7f);
                Mats.SetColor(gemMat, "_RimColor", Color.Lerp(col, Color.white, 0.5f));
                Mats.SetColor(gemMat, "_EmissionColor", col * 1.25f);
                EditorUtility.SetDirty(gemMat);

                var (gp, gn) = gemSpots[k];
                LandmarkStoneFrame(gn, out var right, out var up);
                var gb = new B();
                LandmarkGem(gb, gp + gn * 0.022f, right, up, gn, 0.072f, 0.13f, 0.05f,
                    Color.Lerp(col, Color.white, 0.35f), col, 8);
                var gem = MeshObj("Gem " + names[k], body, SaveMesh(gb.ToMesh("LandmarkStoneGem"), "LandmarkStoneGem"), gemMat,
                    Vector3.zero, Quaternion.identity, Vector3.one, isStatic: false);
                glows.Add(gem.GetComponent<Renderer>());

                // A soft halo in front of the gem, off until the stone is restored.
                var haloMat = CreatureGlowMaterial("LandmarkStoneGemHalo" + names[k], col, 0.9f, 0.35f, 2.4f);
                Mats.SetFloat(haloMat, "_FresnelStrength", 0f);
                var halo = Prim(PrimitiveType.Sphere, "Gem Halo " + names[k], body, gp + gn * 0.05f, new Vector3(0.3f, 0.46f, 0.1f), haloMat);
                halo.localRotation = Quaternion.LookRotation(gn, up);
                CreatureNoShadow(halo);
                halo.gameObject.isStatic = false;
                halo.gameObject.SetActive(false);
                restore.Add(halo.gameObject);
            }
            if (gemSpots.Count > 0)
            {
                var lightGo = new GameObject("Gem Light");
                lightGo.transform.SetParent(body, false);
                lightGo.transform.localPosition = new Vector3(0f, 1.5f, -1.0f);
                var gl = lightGo.AddComponent<Light>();
                gl.type = LightType.Point;
                gl.color = new Color(1f, 0.9f, 0.75f);
                gl.intensity = 1.3f;
                gl.range = 5f;
                gl.shadows = LightShadows.None;
                lightGo.SetActive(false);
                restore.Add(lightGo);
            }

            // ---------------------------------------------------------- rubble, moss and ferns at its foot
            var rocks = new B();
            var green = new B();
            LandmarkStoneFoot(rocks, green);
            var foot = root.Find("Foot Stones");
            if (foot == null) foot = MeshObj("Foot Stones", root, null, m.RockMat, Vector3.zero, Quaternion.identity, Vector3.one, isStatic: false);
            LandmarkGetOrAdd<MeshFilter>(foot.gameObject).sharedMesh = SaveMesh(rocks.ToMesh("LandmarkStoneRubble"), "LandmarkStoneRubble");
            LandmarkGetOrAdd<MeshRenderer>(foot.gameObject).sharedMaterial = stoneMat;
            foot.gameObject.isStatic = false;
            MeshObj("Moss and Ferns", root, SaveMesh(green.ToMesh("LandmarkStoneMoss"), "LandmarkStoneMoss"), m.Foliage,
                Vector3.zero, Quaternion.identity, Vector3.one, isStatic: false);

            // ---------------------------------------------------------- hand the renderers to the SongStone
            stone.glowRenderers = glows.ToArray();
            var so = new SerializedObject(stone);
            var prop = so.FindProperty("restoreGlows");
            if (prop != null && prop.isArray)
            {
                prop.arraySize = restore.Count;
                for (int i = 0; i < restore.Count; i++) prop.GetArrayElementAtIndex(i).objectReferenceValue = restore[i];
                so.ApplyModifiedPropertiesWithoutUndo();
            }
            EditorUtility.SetDirty(stone);
            Debug.Log("[God's Rhythm] Landmarks: Singing Stone rebuilt (" + gemSpots.Count + " gems).");
        }

        private static void LandmarkStoneBody(B b)
        {
            const int NS = 56, NY = 34;
            float y0 = -0.45f, y1 = LandmarkStoneH * 0.985f;
            int start = b.V.Count, tStart = b.T.Count;
            for (int k = 0; k <= NY; k++)
            {
                float y = Mathf.Lerp(y0, y1, k / (float)NY);
                for (int i = 0; i < NS; i++)
                    b.Add(LandmarkStoneSurf(i / (float)NS * Mathf.PI * 2f, y), Vector3.up, Color.white);
            }
            int top = b.Add(new Vector3(LandmarkStoneLean(LandmarkStoneH), LandmarkStoneH + 0.02f, 0.02f), Vector3.up, Color.white);
            for (int k = 0; k < NY; k++)
                for (int i = 0; i < NS; i++)
                {
                    int j = (i + 1) % NS;
                    int p0 = start + k * NS + i, p1 = start + k * NS + j, p2 = start + (k + 1) * NS + i, p3 = start + (k + 1) * NS + j;
                    b.Tri(p0, p2, p1);
                    b.Tri(p1, p2, p3);
                }
            for (int i = 0; i < NS; i++)
                b.Tri(top, start + NY * NS + (i + 1) % NS, start + NY * NS + i);
            LandmarkSmoothNormals(b, start, tStart);

            // Weathered colour: grey-brown rock, ochre stains, pale lichen speckle, moss on the foot, the top,
            // upward ledges and a band down the left side; the carved front panel stays cleaner.
            Color rockA = new Color(0.55f, 0.53f, 0.49f), rockB = new Color(0.4f, 0.37f, 0.33f), ochre = new Color(0.58f, 0.47f, 0.32f);
            Color lichen = new Color(0.74f, 0.74f, 0.64f), moss = new Color(0.3f, 0.41f, 0.14f), mossL = new Color(0.47f, 0.56f, 0.2f);
            for (int idx = start; idx < b.V.Count; idx++)
            {
                Vector3 p = b.V[idx], n = b.N[idx];
                int rel = idx - start;
                float th = rel < (NY + 1) * NS ? (rel % NS) / (float)NS * Mathf.PI * 2f : 0f;
                float cth = Mathf.Cos(th), sth = Mathf.Sin(th);
                float ex = Mathf.Sign(cth) * Mathf.Pow(Mathf.Abs(cth), 0.77f), ez = Mathf.Sign(sth) * Mathf.Pow(Mathf.Abs(sth), 0.77f);
                float calm = rel < (NY + 1) * NS ? LandmarkStoneCalm(ex, ez, p.y) : 0f;
                float n1 = Mathf.PerlinNoise(p.x * 3.1f + p.y * 1.7f + 4f, p.z * 3.1f + p.y * 0.8f);
                float n2 = Mathf.PerlinNoise(p.x * 1.2f + 9f, p.y * 1.6f + p.z * 1.2f);
                Color c = Color.Lerp(rockB, rockA, n1);
                c = Color.Lerp(c, ochre, 0.4f * n2 * (1f - calm * 0.5f));
                float speck = Mathf.PerlinNoise(p.x * 9f + p.z * 3f + 1f, p.y * 9f + 2f);
                if (speck > 0.66f) c = Color.Lerp(c, lichen, Mathf.Clamp01((speck - 0.66f) * 4f) * 0.75f);
                float mossy = Mathf.Clamp01(n.y * 1.8f - 0.25f) * 0.9f
                              + Mathf.Clamp01((0.55f - p.y) / 0.6f) * 0.8f
                              + Mathf.Clamp01((p.y - 2.45f) / 0.3f)
                              + (p.x < -0.35f ? Mathf.Clamp01((-p.x - 0.35f) * 2f) * 0.6f : 0f);
                mossy *= Mathf.Clamp01(Mathf.PerlinNoise(p.x * 2.4f + 7f, p.y * 2.4f + p.z * 2.4f) * 1.7f - 0.35f);
                mossy *= 1f - 0.8f * calm;
                c = Color.Lerp(c, Color.Lerp(moss, mossL, n1), Mathf.Clamp01(mossy));
                c.a = 1f;
                b.C[idx] = c;
            }
        }

        /// <summary>A low-poly convex hull for the collider (no noise, slightly inside the lumps).</summary>
        private static Mesh LandmarkStoneHull()
        {
            var verts = new List<Vector3>();
            float[] ys = { -0.4f, 0.4f, 1.3f, 2.1f, 2.6f };
            const int sides = 10;
            foreach (float y in ys)
                for (int i = 0; i < sides; i++)
                {
                    float th = i / (float)sides * Mathf.PI * 2f;
                    float c = Mathf.Cos(th), s = Mathf.Sin(th);
                    float ex = Mathf.Sign(c) * Mathf.Pow(Mathf.Abs(c), 0.77f), ez = Mathf.Sign(s) * Mathf.Pow(Mathf.Abs(s), 0.77f);
                    verts.Add(new Vector3(ex * LandmarkStoneW(y) * 0.97f + LandmarkStoneLean(y), y, ez * LandmarkStoneD(y) * 0.97f));
                }
            verts.Add(new Vector3(LandmarkStoneLean(LandmarkStoneH), LandmarkStoneH, 0f));
            var tris = new List<int>();
            for (int k = 0; k < ys.Length - 1; k++)
                for (int i = 0; i < sides; i++)
                {
                    int j = (i + 1) % sides;
                    int p0 = k * sides + i, p1 = k * sides + j, p2 = (k + 1) * sides + i, p3 = (k + 1) * sides + j;
                    tris.Add(p0); tris.Add(p2); tris.Add(p1);
                    tris.Add(p1); tris.Add(p2); tris.Add(p3);
                }
            int topIdx = verts.Count - 1, last = (ys.Length - 1) * sides;
            for (int i = 0; i < sides; i++) { tris.Add(topIdx); tris.Add(last + (i + 1) % sides); tris.Add(last + i); }
            int bot = verts.Count;
            verts.Add(new Vector3(0f, -0.4f, 0f));
            for (int i = 0; i < sides; i++) { tris.Add(bot); tris.Add(i); tris.Add((i + 1) % sides); }
            var mesh = new Mesh { name = "LandmarkSingingStoneHull" };
            mesh.SetVertices(verts);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>
        /// The relief: a Celtic-knot double helix (two braided bands crossing over and under, four loops with a
        /// gem socket in each), music staves with notes and a treble clef either side, and spiral glyphs.
        /// </summary>
        private static void LandmarkStoneCarvings(B b, List<(Vector3 p, Vector3 n)> gemSpots)
        {
            Color carve = new Color(0.72f, 0.6f, 0.42f), carveHi = new Color(0.86f, 0.74f, 0.52f), carveLo = new Color(0.46f, 0.37f, 0.26f);
            Color socket = new Color(0.1f, 0.09f, 0.08f);
            const float y0 = 0.5f, L = 0.5f, A = 0.21f;

            // ---------------------------------------------------------- the double helix
            for (int sIdx = 0; sIdx < 2; sIdx++)
            {
                const int N = 150;
                var pts = new Vector3[N]; var ups = new Vector3[N]; var w = new float[N]; var th = new float[N]; var cols = new Color[N];
                for (int i = 0; i < N; i++)
                {
                    float u = i / (N - 1f);
                    float y = Mathf.Lerp(0.3f, 2.72f, u);
                    float x = (sIdx == 0 ? 1f : -1f) * A * Mathf.Sin(Mathf.PI * (y - y0) / L);
                    // Over and under at each crossing, alternating like knotwork.
                    float lift = 0f;
                    for (int k = 0; k <= 4; k++)
                    {
                        float g = Mathf.Exp(-Mathf.Pow((y - (y0 + k * L)) / 0.1f, 2f));
                        lift += ((k + sIdx) % 2 == 0) ? 0.028f * g : -0.012f * g;
                    }
                    float end = Mathf.Clamp01(u / 0.05f) * Mathf.Clamp01((1f - u) / 0.05f);
                    LandmarkStoneFront(x, y, out var p, out var n);
                    pts[i] = p + n * (0.014f + lift);
                    ups[i] = n;
                    w[i] = 0.052f * (0.35f + 0.65f * end);
                    th[i] = 0.026f;
                    cols[i] = carve;
                }
                LandmarkTube(b, pts, ups, w, th, cols, 10, true, true);

                // Braid inlay (two interlacing threads) and raised rims along the band.
                float sLen = 0f;
                var braidA = new Vector3[N]; var braidB = new Vector3[N]; var rimA = new Vector3[N]; var rimB = new Vector3[N];
                for (int i = 0; i < N; i++)
                {
                    if (i > 0) sLen += (pts[i] - pts[i - 1]).magnitude;
                    Vector3 tan = (pts[Mathf.Min(i + 1, N - 1)] - pts[Mathf.Max(i - 1, 0)]);
                    tan = tan.sqrMagnitude > 1e-12f ? tan.normalized : Vector3.up;
                    Vector3 side = Vector3.Cross(ups[i], tan);
                    side = side.sqrMagnitude > 1e-12f ? side.normalized : Vector3.right;
                    float ph = sLen / 0.1f * Mathf.PI * 2f;
                    braidA[i] = pts[i] + side * (0.55f * w[i] * Mathf.Sin(ph)) + ups[i] * (th[i] * 0.85f);
                    braidB[i] = pts[i] + side * (0.55f * w[i] * Mathf.Sin(ph + Mathf.PI)) + ups[i] * (th[i] * 0.85f);
                    rimA[i] = pts[i] + side * (w[i] * 0.9f) + ups[i] * (th[i] * 0.35f);
                    rimB[i] = pts[i] - side * (w[i] * 0.9f) + ups[i] * (th[i] * 0.35f);
                }
                LandmarkTube(b, braidA, ups, LandmarkFill(N, 0.011f), LandmarkFill(N, 0.008f), LandmarkFill(N, carveHi), 5, true, true);
                LandmarkTube(b, braidB, ups, LandmarkFill(N, 0.011f), LandmarkFill(N, 0.008f), LandmarkFill(N, carveLo), 5, true, true);
                LandmarkTube(b, rimA, ups, LandmarkFill(N, 0.009f), LandmarkFill(N, 0.011f), LandmarkFill(N, carveHi), 5, true, true);
                LandmarkTube(b, rimB, ups, LandmarkFill(N, 0.009f), LandmarkFill(N, 0.011f), LandmarkFill(N, carveHi), 5, true, true);
            }

            // ---------------------------------------------------------- gem sockets (top down: red, gold, blue, green)
            for (int k = 3; k >= 0; k--)
            {
                float gy = y0 + (k + 0.5f) * L;
                LandmarkStoneFront(0f, gy, out var gp, out var gn);
                gemSpots.Add((gp, gn));
                LandmarkStoneFrame(gn, out var right, out var up);
                LandmarkEllipsoid(b, gp + gn * 0.004f, right, up, 0.088f, 0.15f, 0.012f, socket, 16, 6);
                const int R = 32;
                var ring = new Vector3[R]; var rUps = new Vector3[R];
                for (int i = 0; i < R; i++)
                {
                    float a = i / (float)R * Mathf.PI * 2f;
                    LandmarkStoneFront(Mathf.Cos(a) * 0.105f, gy + Mathf.Sin(a) * 0.17f, out var rp, out var rn);
                    ring[i] = rp + rn * 0.012f;
                    rUps[i] = rn;
                }
                LandmarkTube(b, ring, rUps, LandmarkFill(R, 0.016f), LandmarkFill(R, 0.014f), LandmarkFill(R, carveHi), 6, false, false, true);
            }

            // ---------------------------------------------------------- music staves, notes and a treble clef
            float wl = LandmarkStoneW(1.85f) * 0.95f;
            LandmarkStoneStaff(b, -wl, 1.92f, -0.3f, 1.66f, carve);
            LandmarkStoneClef(b, -wl + 0.07f, 1.86f, 0.85f, carve);
            LandmarkStoneStaffNote(b, -wl, 1.92f, -0.3f, 1.66f, 0.45f, -0.5f, carve, 1);
            LandmarkStoneStaffNote(b, -wl, 1.92f, -0.3f, 1.66f, 0.64f, 1f, carve, 0);
            LandmarkStoneStaffNote(b, -wl, 1.92f, -0.3f, 1.66f, 0.82f, 0f, carve, 2);

            float wr = LandmarkStoneW(1.1f) * 0.95f;
            LandmarkStoneStaff(b, 0.3f, 1.0f, wr, 1.24f, carve);
            LandmarkStoneStaffNote(b, 0.3f, 1.0f, wr, 1.24f, 0.25f, 0.5f, carve, 1);
            LandmarkStoneStaffNote(b, 0.3f, 1.0f, wr, 1.24f, 0.5f, -1f, carve, 0);
            LandmarkStoneStaffNote(b, 0.3f, 1.0f, wr, 1.24f, 0.75f, 1f, carve, 1);

            float wu = LandmarkStoneW(2.3f) * 0.95f;
            LandmarkStoneStaff(b, 0.3f, 2.2f, wu, 2.34f, carve);
            LandmarkStoneStaffNote(b, 0.3f, 2.2f, wu, 2.34f, 0.35f, 0f, carve, 1);
            LandmarkStoneStaffNote(b, 0.3f, 2.2f, wu, 2.34f, 0.7f, 1f, carve, 1);

            // ---------------------------------------------------------- spiral glyphs
            LandmarkStoneSpiral(b, -0.44f, 1.12f, 0.1f, carve);
            LandmarkStoneSpiral(b, 0.44f, 0.6f, 0.085f, carve);
            LandmarkStoneSpiral(b, -0.4f, 2.4f, 0.07f, carve);
        }

        private static void LandmarkStoneStaff(B b, float xa, float ya, float xb, float yb, Color col)
        {
            const int N = 22;
            for (int line = -2; line <= 2; line++)
            {
                var pts = new Vector3[N]; var ups = new Vector3[N];
                for (int i = 0; i < N; i++)
                {
                    float u = i / (N - 1f);
                    float x = Mathf.Lerp(xa, xb, u);
                    float y = Mathf.Lerp(ya, yb, u) + line * 0.036f + 0.02f * Mathf.Sin(u * Mathf.PI);
                    LandmarkStoneFront(x, y, out var p, out var n);
                    pts[i] = p + n * 0.006f;
                    ups[i] = n;
                }
                LandmarkTube(b, pts, ups, LandmarkFill(N, 0.0075f), LandmarkFill(N, 0.008f), LandmarkFill(N, col), 5, true, true);
            }
        }

        /// <summary>A note on a staff (same line as LandmarkStoneStaff): at u along it, on line/space `line` (-2..2, halves = spaces).</summary>
        private static void LandmarkStoneStaffNote(B b, float xa, float ya, float xb, float yb, float u, float line, Color col, int flags)
        {
            float x = Mathf.Lerp(xa, xb, u);
            float y = Mathf.Lerp(ya, yb, u) + line * 0.036f + 0.02f * Mathf.Sin(u * Mathf.PI);
            LandmarkStoneFront(x, y, out var p, out var n);
            LandmarkStoneFrame(n, out var right, out var up);
            LandmarkNote(b, p + n * 0.01f, right, up, n, 0.034f, col, flags);
        }

        /// <summary>A treble clef in relief, centred at (x, y) on the carved front.</summary>
        private static void LandmarkStoneClef(B b, float x, float y, float scale, Color col)
        {
            var ctrl = new List<Vector2>();
            // The curl round the G line, opening out.
            for (int i = 0; i <= 14; i++)
            {
                float t = i / 14f;
                float a = t * Mathf.PI * 2.1f;
                float r = Mathf.Lerp(0.012f, 0.055f, t);
                ctrl.Add(new Vector2(Mathf.Cos(a) * r, -0.03f + Mathf.Sin(a) * r));
            }
            ctrl.Add(new Vector2(-0.04f, 0.04f));
            ctrl.Add(new Vector2(-0.012f, 0.11f));
            ctrl.Add(new Vector2(0.026f, 0.165f));
            ctrl.Add(new Vector2(0.016f, 0.205f));
            ctrl.Add(new Vector2(-0.012f, 0.172f));
            ctrl.Add(new Vector2(-0.006f, 0.06f));
            ctrl.Add(new Vector2(0.002f, -0.06f));
            ctrl.Add(new Vector2(0f, -0.125f));
            ctrl.Add(new Vector2(-0.022f, -0.15f));
            ctrl.Add(new Vector2(-0.04f, -0.13f));
            var c3 = new Vector3[ctrl.Count];
            for (int i = 0; i < ctrl.Count; i++) c3[i] = new Vector3(ctrl[i].x * scale, ctrl[i].y * scale, 0f);
            var path = LandmarkCurve(c3, 70);
            var pts = new Vector3[path.Length]; var ups = new Vector3[path.Length];
            for (int i = 0; i < path.Length; i++)
            {
                LandmarkStoneFront(x + path[i].x, y + path[i].y, out var p, out var n);
                pts[i] = p + n * 0.008f;
                ups[i] = n;
            }
            var w = new float[pts.Length];
            for (int i = 0; i < w.Length; i++) w[i] = Mathf.Lerp(0.006f, 0.012f, Mathf.Sin(i / (w.Length - 1f) * Mathf.PI));
            LandmarkTube(b, pts, ups, w, LandmarkFill(pts.Length, 0.01f), LandmarkFill(pts.Length, col), 6, true, true);
            LandmarkStoneFront(x - 0.035f * scale, y - 0.13f * scale, out var dp, out var dn);
            LandmarkStoneFrame(dn, out var right, out var up);
            LandmarkEllipsoid(b, dp + dn * 0.008f, right, up, 0.016f, 0.016f, 0.01f, col, 10, 6);
        }

        /// <summary>A spiral glyph inside a ring, with a dot at its heart.</summary>
        private static void LandmarkStoneSpiral(B b, float x, float y, float radius, Color col)
        {
            const int N = 80;
            var pts = new Vector3[N]; var ups = new Vector3[N];
            for (int i = 0; i < N; i++)
            {
                float t = i / (N - 1f);
                float a = t * Mathf.PI * 2f * 2.2f;
                float r = Mathf.Lerp(0.15f, 0.78f, t) * radius;
                LandmarkStoneFront(x + Mathf.Cos(a) * r, y + Mathf.Sin(a) * r, out var p, out var n);
                pts[i] = p + n * 0.007f;
                ups[i] = n;
            }
            LandmarkTube(b, pts, ups, LandmarkFill(N, 0.008f), LandmarkFill(N, 0.009f), LandmarkFill(N, col), 5, true, true);
            const int R = 36;
            var ring = new Vector3[R]; var rUps = new Vector3[R];
            for (int i = 0; i < R; i++)
            {
                float a = i / (float)R * Mathf.PI * 2f;
                LandmarkStoneFront(x + Mathf.Cos(a) * radius, y + Mathf.Sin(a) * radius, out var p, out var n);
                ring[i] = p + n * 0.008f;
                rUps[i] = n;
            }
            LandmarkTube(b, ring, rUps, LandmarkFill(R, 0.01f), LandmarkFill(R, 0.01f), LandmarkFill(R, col), 5, false, false, true);
            LandmarkStoneFront(x, y, out var cp, out var cn);
            LandmarkStoneFrame(cn, out var right, out var up);
            LandmarkEllipsoid(b, cp + cn * 0.006f, right, up, radius * 0.12f, radius * 0.12f, 0.008f, col, 10, 6);
        }

        /// <summary>Tumbled mossy rocks round the stone's foot, moss cushions, grass and little ferns.</summary>
        private static void LandmarkStoneFoot(B rocks, B green)
        {
            Color rl = new Color(0.56f, 0.54f, 0.5f), rd = new Color(0.36f, 0.34f, 0.31f);
            Color mossT = new Color(0.44f, 0.56f, 0.2f), mossB = new Color(0.24f, 0.34f, 0.12f);
            for (int i = 0; i < 9; i++)
            {
                float a = i / 9f * Mathf.PI * 2f + RRange(-0.25f, 0.25f);
                float r = RRange(0.85f, 1.25f);
                float sc = RRange(0.28f, 0.5f);
                var pos = new Vector3(Mathf.Cos(a) * r * 1.05f, sc * 0.12f - 0.05f, Mathf.Sin(a) * r * 0.8f);
                var rot = Quaternion.Euler(RRange(-10f, 10f), RRange(0f, 360f), RRange(-10f, 10f));
                rocks.Append(PM.Rock(i * 5.3f + 2f, rl, rd, 0.32f), Matrix4x4.TRS(pos, rot, new Vector3(sc * 1.2f, sc * 0.85f, sc)), Color.white);
                // A moss cushion on top of the rock.
                green.Append(PM.Blob(i * 3.1f + 1f, mossT, mossB, 0.3f, 1),
                    Matrix4x4.TRS(pos + Vector3.up * (sc * 0.5f), Quaternion.Euler(0f, a * 50f, 0f), new Vector3(sc * 0.9f, sc * 0.32f, sc * 0.8f)), Sway(0.02f));
            }
            // Moss skirt at the stone's base, all round.
            for (int i = 0; i < 14; i++)
            {
                float a = i / 14f * Mathf.PI * 2f;
                float th = a;
                Vector3 edge = LandmarkStoneSurf(th, 0.1f);
                green.Append(PM.Blob(i * 2.7f + 30f, mossT, mossB, 0.3f, 1),
                    Matrix4x4.TRS(edge * 1.02f + Vector3.up * 0.02f, Quaternion.Euler(0f, a * Mathf.Rad2Deg, 0f), new Vector3(0.32f, 0.16f, 0.26f)), Sway(0.02f));
            }
            // Grass and small ferns poking out between the rocks.
            var rng = new System.Random(4242);
            for (int i = 0; i < 16; i++)
            {
                float a = (float)rng.NextDouble() * Mathf.PI * 2f;
                float r = Mathf.Lerp(0.75f, 1.45f, (float)rng.NextDouble());
                var pos = new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r * 0.85f);
                green.Append(PM.GrassTuft(rng, new Color(0.3f, 0.42f, 0.18f), new Color(0.62f, 0.7f, 0.36f), 7, 0.36f), Matrix4x4.Translate(pos), Color.white);
            }
            for (int f = 0; f < 5; f++)
            {
                float a = f / 5f * Mathf.PI * 2f + 0.6f;
                var pos = new Vector3(Mathf.Cos(a) * 1.05f, 0.02f, Mathf.Sin(a) * 0.9f);
                for (int k = 0; k < 6; k++)
                    green.Append(PM.Frond(0.42f, 0.06f, 0.5f, new Color(0.22f, 0.4f, 0.14f), new Color(0.45f, 0.62f, 0.24f), 5),
                        Matrix4x4.TRS(pos, Quaternion.Euler(-30f, k * 60f + f * 17f, 0f), Vector3.one), Color.white);
            }
        }

        // ================================================================== the Song Tree

        private const float LandmarkTreeTop = 8.8f; // the strands' limbs end inside the canopy
        private const float LandmarkTreeTwist = 0.95f;

        private static Vector3 LandmarkTreeStrand(int s, float y)
        {
            float ang = s * Mathf.PI * 2f / 3f + LandmarkTreeTwist * y + 0.4f;
            float splay = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(3.4f, LandmarkTreeTop, y));
            float rc = Mathf.Lerp(0.5f, 2.1f, splay * splay) + 0.18f * Mathf.Clamp01((0.6f - y) / 1.1f);
            return new Vector3(Mathf.Cos(ang) * rc, y, Mathf.Sin(ang) * rc);
        }

        private static float LandmarkTreeStrandR(float y)
        {
            float r = Mathf.Lerp(0.54f, 0.4f, Mathf.InverseLerp(0.3f, 3.6f, y));
            r = Mathf.Lerp(r, 0.07f, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(3.6f, LandmarkTreeTop, y)));
            return r + 0.14f * Mathf.Clamp01((0.5f - y) / 1f);
        }

        private sealed class LandmarkCharmSpot
        {
            public Vector3 Pos;
            public int Kind;
        }

        private static void LandmarkRebuildSongTree(IslandGenerator gen, Transform island, Mats m)
        {
            var go = GameObject.Find("Song Tree (silenced)");
            if (go == null) go = GameObject.Find("Song Tree");
            if (go == null) { Debug.LogWarning("[God's Rhythm] Landmarks: no Song Tree found; it keeps its old look."); return; }
            var t = go.transform;
            Vector3 p = t.position;
            // Ground height (relative to the tree's foot) at a tree-local XZ offset.
            System.Func<float, float, float> gh = (dx, dz) =>
            {
                Vector3 w = t.TransformPoint(new Vector3(dx, 0f, dz));
                Vector3 lp = island.InverseTransformPoint(w);
                return Ground(gen, island, new Vector3(lp.x, 0f, lp.z)).y - p.y;
            };

            // ---------------------------------------------------------- materials
            var bark = Mats.Toon("LandmarkSongTreeBark", Color.white, vertexColor: true);
            Mats.SetColor(bark, "_ShadeColor", new Color(0.55f, 0.52f, 0.68f));
            Mats.SetColor(bark, "_OutlineColor", new Color(0.1f, 0.07f, 0.05f));
            Mats.Paint(bark, 0.12f, 3f);
            Mats.SetFloat(bark, "_RimStrength", 0.2f);
            Mats.SetFloat(bark, "_AmbientStrength", 0.3f);
            EditorUtility.SetDirty(bark);
            var leaf = Mats.Toon("LandmarkSongTreeLeaf", Color.white, vertexColor: true);
            Mats.SetColor(leaf, "_ShadeColor", new Color(0.62f, 0.6f, 0.78f));
            Mats.SetColor(leaf, "_OutlineColor", new Color(0.12f, 0.07f, 0.1f));
            Mats.SetFloat(leaf, "_BandSoftness", 0.08f);
            Mats.SetFloat(leaf, "_RimStrength", 0.2f);
            Mats.SetFloat(leaf, "_AmbientStrength", 0.28f);
            Mats.SetFloat(leaf, "_WindAmount", 0.16f);
            Mats.SetFloat(leaf, "_WindSpeed", 1.3f);
            Mats.Paint(leaf, 0.1f, 1.2f);
            EditorUtility.SetDirty(leaf);
            var charmMat = Mats.Toon("LandmarkSongTreeChimeBrass", Color.white, vertexColor: true, outline: false);
            Mats.SetColor(charmMat, "_ShadeColor", new Color(0.6f, 0.56f, 0.7f));
            Mats.SetColor(charmMat, "_SpecColor", new Color(1f, 0.86f, 0.6f));
            Mats.SetFloat(charmMat, "_SpecSize", 0.12f);
            Mats.SetFloat(charmMat, "_RimStrength", 0.4f);
            Mats.SetFloat(charmMat, "_WindAmount", 0.14f);
            Mats.SetFloat(charmMat, "_WindSpeed", 1.5f);
            EditorUtility.SetDirty(charmMat);
            var runeMat = Mats.Toon("LandmarkRuneStone", Color.white, vertexColor: true);
            Mats.SetColor(runeMat, "_ShadeColor", new Color(0.56f, 0.56f, 0.7f));
            Mats.Paint(runeMat, 0.1f, 2.5f);
            Mats.SetFloat(runeMat, "_Strata", 0.1f);
            Mats.SetFloat(runeMat, "_CrackStrength", 0.45f);
            Mats.SetFloat(runeMat, "_CrackScale", 2.4f);
            Mats.SetFloat(runeMat, "_CavityStrength", 0.5f);
            Mats.SetColor(runeMat, "_MossColor", new Color(0.34f, 0.45f, 0.17f));
            Mats.SetFloat(runeMat, "_MossAmount", 0.35f);
            Mats.SetFloat(runeMat, "_MossThreshold", 0.6f);
            EditorUtility.SetDirty(runeMat);
            var glowMat = CreatureGlowMaterial("LandmarkSongTreeGlow", Color.white, 1.4f, 0.3f, 2.2f);

            // ---------------------------------------------------------- trunk, boughs and roots (bark mesh)
            var wood = new B();
            var glow = new B();
            var charms = new List<LandmarkCharmSpot>();
            LandmarkTreeTrunk(wood, glow);
            LandmarkTreeBoughs(wood, charms, gh);

            // Rune stones first, so the roots can run between them.
            var runeAz = new float[4];
            for (int i = 0; i < 4; i++) runeAz[i] = (i * 90f + 40f + RRange(-12f, 12f)) * Mathf.Deg2Rad;
            LandmarkTreeRoots(wood, gh, runeAz);

            var treeT = t.Find("Tree");
            if (treeT == null) treeT = MeshObj("Tree", t, null, bark, Vector3.zero, Quaternion.identity, Vector3.one);
            LandmarkGetOrAdd<MeshFilter>(treeT.gameObject).sharedMesh = SaveMesh(wood.ToMesh("LandmarkSongTree"), "LandmarkSongTree");
            LandmarkGetOrAdd<MeshRenderer>(treeT.gameObject).sharedMaterial = bark;
            var cap = treeT.GetComponent<CapsuleCollider>();
            if (cap == null) { cap = treeT.gameObject.AddComponent<CapsuleCollider>(); cap.height = 6f; cap.center = new Vector3(0f, 3f, 0f); }
            cap.radius = 1.15f;

            var notes = MeshObj("Carved Notes", t, SaveMesh(glow.ToMesh("LandmarkSongTreeNotes"), "LandmarkSongTreeNotes"), glowMat,
                Vector3.zero, Quaternion.identity, Vector3.one);
            CreatureNoShadow(notes);

            // ---------------------------------------------------------- the umbrella canopy and its glowing flowers
            var canopy = new B();
            var flowers = new[] { new B(), new B(), new B(), new B() };
            LandmarkTreeCanopy(canopy, flowers);
            MeshObj("Canopy", t, SaveMesh(canopy.ToMesh("LandmarkSongTreeCanopy"), "LandmarkSongTreeCanopy"), leaf, Vector3.zero, Quaternion.identity, Vector3.one);
            string[] fNames = { "Red", "Gold", "Blue", "Green" };
            Color[] fGlow = { new Color(1f, 0.42f, 0.3f), new Color(1f, 0.8f, 0.35f), new Color(0.45f, 0.72f, 1f), new Color(0.82f, 1f, 0.5f) };
            for (int k = 0; k < 4; k++)
            {
                var fm = Mats.Toon("LandmarkSongTreeFlower" + fNames[k], Color.white, vertexColor: true, outline: false);
                Mats.SetColor(fm, "_ShadeColor", new Color(0.8f, 0.78f, 0.9f));
                Mats.SetColor(fm, "_EmissionColor", fGlow[k] * 0.85f);
                Mats.SetFloat(fm, "_RimStrength", 0.5f);
                Mats.SetFloat(fm, "_WindAmount", 0.16f);  // same wind as the canopy, so they move together
                Mats.SetFloat(fm, "_WindSpeed", 1.3f);
                EditorUtility.SetDirty(fm);
                var fo = MeshObj("Glow Flowers " + fNames[k], t, SaveMesh(flowers[k].ToMesh("LandmarkSongTreeFlowers"), "LandmarkSongTreeFlowers"), fm,
                    Vector3.zero, Quaternion.identity, Vector3.one);
                CreatureNoShadow(fo);
            }

            // ---------------------------------------------------------- chimes, crystals and charms on cords
            var charmB = new B();
            int made = 0;
            foreach (var spot in charms)
            {
                var local = new B();
                switch (spot.Kind % 4)
                {
                    case 0: LandmarkChimeSet(local); break;
                    case 1: LandmarkCrystalCharm(local, made); break;
                    case 2: LandmarkBronzeCylinder(local); break;
                    default: LandmarkTriskeleCharm(local); break;
                }
                for (int i = 0; i < local.C.Count; i++)
                {
                    var c = local.C[i];
                    c.a = Mathf.Clamp01(-local.V[i].y / 1.7f) * 0.95f; // sway: rooted at the cord's knot, freest at the bottom
                    local.C[i] = c;
                }
                charmB.Append(local, Matrix4x4.TRS(spot.Pos, Quaternion.Euler(0f, RRange(0f, 360f), 0f), Vector3.one), Color.white);
                made++;
            }
            MeshObj("Wind Chimes and Charms", t, SaveMesh(charmB.ToMesh("LandmarkSongTreeCharms"), "LandmarkSongTreeCharms"), charmMat,
                Vector3.zero, Quaternion.identity, Vector3.one);

            // ---------------------------------------------------------- rune stones and the dressing round the roots
            var runes = new B();
            var runeGlow = new B();
            var dress = new B();
            for (int i = 0; i < 4; i++)
                LandmarkRuneStone(runes, runeGlow, runeAz[i], RRange(2.7f, 3.1f), RRange(0.9f, 1.15f), i * 7.3f + 1f, gh);
            LandmarkTreeDressing(dress, runes, gh, runeAz);
            var rootStones = t.Find("Root Stones");
            if (rootStones == null) rootStones = MeshObj("Root Stones", t, null, runeMat, Vector3.zero, Quaternion.identity, Vector3.one);
            LandmarkGetOrAdd<MeshFilter>(rootStones.gameObject).sharedMesh = SaveMesh(runes.ToMesh("LandmarkRuneStones"), "LandmarkRuneStones");
            LandmarkGetOrAdd<MeshRenderer>(rootStones.gameObject).sharedMaterial = runeMat;
            var rg = MeshObj("Rune Glow", t, SaveMesh(runeGlow.ToMesh("LandmarkRuneGlow"), "LandmarkRuneGlow"), glowMat, Vector3.zero, Quaternion.identity, Vector3.one);
            CreatureNoShadow(rg);
            MeshObj("Root Dressing", t, SaveMesh(dress.ToMesh("LandmarkSongTreeDressing"), "LandmarkSongTreeDressing"), m.Foliage,
                Vector3.zero, Quaternion.identity, Vector3.one);

            Debug.Log("[God's Rhythm] Landmarks: Song Tree rebuilt (" + made + " chimes and charms).");
        }

        private static Color LandmarkBark(float u, float a, Vector3 pos, Vector3 nor, float seed)
        {
            Color barkD = new Color(0.3f, 0.2f, 0.13f), barkL = new Color(0.56f, 0.41f, 0.27f), moss = new Color(0.3f, 0.42f, 0.15f);
            float groove = 0.5f + 0.5f * Mathf.Sin(a * 5f + u * 9f + seed);
            float n = Mathf.PerlinNoise(pos.x * 2.3f + pos.y * 0.6f + seed, pos.z * 2.3f + pos.y * 0.9f);
            Color c = Color.Lerp(barkD, barkL, 0.25f + 0.5f * groove * n + 0.25f * n);
            if (pos.y < 2.8f)
            {
                float mossy = Mathf.Clamp01(nor.y * 1.4f + 0.15f) * Mathf.Clamp01((2.8f - pos.y) / 2.2f)
                              * Mathf.Clamp01(Mathf.PerlinNoise(pos.x * 1.7f + 3f, pos.z * 1.7f + pos.y) * 1.8f - 0.6f);
                c = Color.Lerp(c, moss, mossy);
            }
            c.a = 0f;
            return c;
        }

        /// <summary>Three strands twisting up in a helix, splaying into limbs, one carrying a glowing band of notes.</summary>
        private static void LandmarkTreeTrunk(B wood, B glow)
        {
            const int N = 80;
            for (int s = 0; s < 3; s++)
            {
                var pts = new Vector3[N]; var w = new float[N]; var cols = new Color[N];
                for (int i = 0; i < N; i++)
                {
                    float y = Mathf.Lerp(-0.5f, LandmarkTreeTop, i / (N - 1f));
                    pts[i] = LandmarkTreeStrand(s, y);
                    w[i] = LandmarkTreeStrandR(y);
                    cols[i] = Color.white;
                }
                float seed = s * 2.1f;
                LandmarkTube(wood, pts, null, w, w, cols, 14, false, true, false,
                    (i, a, pos, nor, c) => LandmarkBark(i / (N - 1f), a, pos, nor, seed));
            }

            // The glowing band on strand 0: three staff lines following the twist, with notes along it.
            Color gold = new Color(1f, 0.78f, 0.36f);
            const int M = 90;
            var lines = new[] { new Vector3[M], new Vector3[M], new Vector3[M] };
            var lineUps = new Vector3[M];
            var centre = new Vector3[M];
            var across = new Vector3[M];
            var outs = new Vector3[M];
            for (int i = 0; i < M; i++)
            {
                float y = Mathf.Lerp(0.9f, 4.4f, i / (M - 1f));
                Vector3 c = LandmarkTreeStrand(0, y);
                Vector3 o = new Vector3(c.x, 0f, c.z);
                o = o.sqrMagnitude > 1e-6f ? o.normalized : Vector3.forward;
                Vector3 tan = LandmarkTreeStrand(0, y + 0.02f) - LandmarkTreeStrand(0, y - 0.02f);
                tan = tan.sqrMagnitude > 1e-12f ? tan.normalized : Vector3.up;
                Vector3 ac = Vector3.Cross(o, tan);
                ac = ac.sqrMagnitude > 1e-12f ? ac.normalized : Vector3.up;
                float r = LandmarkTreeStrandR(y);
                centre[i] = c + o * (r * 1.0f);
                across[i] = ac;
                outs[i] = o;
                lineUps[i] = o;
                for (int l = 0; l < 3; l++)
                {
                    float off = (l - 1) * 0.055f;
                    // Keep the line on the round strand as it moves off the centre line.
                    float ang = off / Mathf.Max(0.1f, r);
                    lines[l][i] = c + (o * Mathf.Cos(ang) + ac * Mathf.Sin(ang)) * (r + 0.012f);
                }
            }
            for (int l = 0; l < 3; l++)
                LandmarkTube(glow, lines[l], lineUps, LandmarkFill(M, 0.008f), LandmarkFill(M, 0.008f), LandmarkFill(M, gold), 5, true, true);
            for (int i = 4; i < M - 3; i += 7)
            {
                Vector3 tan = (centre[Mathf.Min(i + 1, M - 1)] - centre[i - 1]).normalized;
                Vector3 up = across[i];
                int flags = (i / 7) % 3 == 0 ? 0 : 1;
                float shift = ((i / 7) % 3 - 1) * 0.04f;
                float r = LandmarkTreeStrandR(Mathf.Lerp(0.9f, 4.4f, i / (M - 1f)));
                float ang = shift / Mathf.Max(0.1f, r);
                Vector3 c0 = centre[i] - outs[i] * r;
                Vector3 pos = c0 + (outs[i] * Mathf.Cos(ang) + up * Mathf.Sin(ang)) * (r + 0.02f);
                LandmarkNote(glow, pos, tan, up, outs[i], 0.05f, gold, flags);
            }
        }

        /// <summary>Six main boughs spreading out under the canopy, with side branches and twigs up into the leaves.</summary>
        private static void LandmarkTreeBoughs(B wood, List<LandmarkCharmSpot> charms, System.Func<float, float, float> gh)
        {
            int kind = 0;
            for (int k = 0; k < 6; k++)
            {
                int s = k / 2;
                float yb = 4.7f + 0.35f * (k % 2);
                Vector3 start = LandmarkTreeStrand(s, yb);
                float baseAz = Mathf.Atan2(start.z, start.x) + (k % 2 == 0 ? -0.5f : 0.55f) + RRange(-0.12f, 0.12f);
                var d = new Vector3(Mathf.Cos(baseAz), 0f, Mathf.Sin(baseAz));
                var perp = new Vector3(-d.z, 0f, d.x);
                float reach = RRange(6.2f, 6.9f);
                var ctrl = new[]
                {
                    start,
                    d * 1.9f + perp * RRange(-0.25f, 0.25f) + Vector3.up * (yb + 0.75f),
                    d * 3.4f + perp * RRange(-0.35f, 0.35f) + Vector3.up * RRange(6.15f, 6.45f),
                    d * 5.1f + perp * RRange(-0.4f, 0.4f) + Vector3.up * RRange(6.1f, 6.4f),
                    d * reach + perp * RRange(-0.3f, 0.3f) + Vector3.up * RRange(6.4f, 6.7f),
                };
                var pts = LandmarkCurve(ctrl, 40);
                var w = new float[pts.Length];
                for (int i = 0; i < w.Length; i++) w[i] = Mathf.Lerp(0.34f, 0.05f, Mathf.Pow(i / (w.Length - 1f), 0.8f));
                float seed = k * 1.7f + 4f;
                LandmarkTube(wood, pts, null, w, w, LandmarkFill(pts.Length, Color.white), 10, false, true, false,
                    (i, a, pos, nor, c) => LandmarkBark(i / 39f, a, pos, nor, seed));

                // Charms hang from the underside of the bough.
                foreach (float u in new[] { 0.52f, 0.8f })
                {
                    int idx = Mathf.Clamp(Mathf.RoundToInt(u * (pts.Length - 1)), 0, pts.Length - 1);
                    Vector3 hp = pts[idx] - Vector3.up * (w[idx] * 0.85f);
                    if (hp.y - 1.7f - gh(hp.x, hp.z) > 2.3f) charms.Add(new LandmarkCharmSpot { Pos = hp, Kind = kind++ });
                }

                // Side branches (one each way) and twigs reaching up into the canopy.
                for (int sb = 0; sb < 2; sb++)
                {
                    float su = sb == 0 ? 0.42f : 0.62f;
                    int si = Mathf.RoundToInt(su * (pts.Length - 1));
                    Vector3 q = pts[si];
                    float side = sb == 0 ? -1f : 1f;
                    var sctrl = new[]
                    {
                        q,
                        q + d * 1.0f + perp * (side * 1.0f) + Vector3.up * 0.35f,
                        q + d * 2.0f + perp * (side * 1.9f) + Vector3.up * RRange(0.4f, 0.8f),
                        q + d * 2.6f + perp * (side * 2.5f) + Vector3.up * RRange(0.6f, 1.0f),
                    };
                    var sp = LandmarkCurve(sctrl, 20);
                    var sw = new float[sp.Length];
                    for (int i = 0; i < sw.Length; i++) sw[i] = Mathf.Lerp(w[si] * 0.6f, 0.035f, i / (sw.Length - 1f));
                    float sseed = seed + sb * 3f;
                    LandmarkTube(wood, sp, null, sw, sw, LandmarkFill(sp.Length, Color.white), 8, false, true, false,
                        (i, a, pos, nor, c) => LandmarkBark(i / 19f, a, pos, nor, sseed));
                    int hi = Mathf.RoundToInt(0.75f * (sp.Length - 1));
                    Vector3 hp = sp[hi] - Vector3.up * (sw[hi] * 0.85f);
                    if (hp.y - 1.7f - gh(hp.x, hp.z) > 2.3f) charms.Add(new LandmarkCharmSpot { Pos = hp, Kind = kind++ });

                    float tu = sb == 0 ? 0.3f : 0.7f;
                    int ti = Mathf.RoundToInt(tu * (pts.Length - 1));
                    Vector3 tq = pts[ti];
                    var tp = LandmarkCurve(new[] { tq, tq + d * 0.3f + Vector3.up * 0.8f, tq + d * 0.6f + perp * (side * 0.4f) + Vector3.up * 1.7f }, 12);
                    var tw = new float[tp.Length];
                    for (int i = 0; i < tw.Length; i++) tw[i] = Mathf.Lerp(w[ti] * 0.5f, 0.03f, i / (tw.Length - 1f));
                    LandmarkTube(wood, tp, null, tw, tw, LandmarkFill(tp.Length, Color.white), 7, false, true, false,
                        (i, a, pos, nor, c) => LandmarkBark(i / 11f, a, pos, nor, sseed + 1f));
                }
            }
        }

        /// <summary>Sprawling roots flaring out over the ground and diving in, running between the rune stones.</summary>
        private static void LandmarkTreeRoots(B wood, System.Func<float, float, float> gh, float[] runeAz)
        {
            var azs = new List<float>();
            for (int i = 0; i < 10; i++)
            {
                float a = i / 10f * Mathf.PI * 2f + RRange(-0.15f, 0.15f);
                bool clash = false;
                foreach (float ra in runeAz)
                    if (Mathf.Abs(Mathf.DeltaAngle(a * Mathf.Rad2Deg, ra * Mathf.Rad2Deg)) < 14f) clash = true;
                if (clash) a += 0.32f;
                azs.Add(a);
            }
            for (int r = 0; r < azs.Count; r++)
            {
                float a = azs[r];
                var d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                var perp = new Vector3(-d.z, 0f, d.x);
                float len = RRange(3.4f, 4.6f);
                bool big = r % 2 == 0;
                System.Func<float, float, Vector3> at = (dist, lift) =>
                {
                    Vector3 q = d * dist + perp * (Mathf.Sin(dist * 1.3f + r) * 0.25f);
                    return new Vector3(q.x, gh(q.x, q.z) + lift, q.z);
                };
                var ctrl = new[]
                {
                    new Vector3(d.x * 0.45f, 1.0f, d.z * 0.45f),
                    at(1.1f, 0.48f),
                    at(2.0f, 0.2f),
                    at(3.0f, 0.06f),
                    at(len, -0.22f),
                };
                var pts = LandmarkCurve(ctrl, 34);
                var w = new float[pts.Length]; var th = new float[pts.Length]; var ups = new Vector3[pts.Length];
                float r0 = big ? 0.46f : 0.32f;
                for (int i = 0; i < pts.Length; i++)
                {
                    float u = i / (pts.Length - 1f);
                    float rad = Mathf.Lerp(r0, 0.05f, Mathf.Pow(u, 0.7f));
                    w[i] = rad * 1.18f;
                    th[i] = rad * 0.82f;
                    ups[i] = Vector3.up;
                }
                float seed = r * 2.9f + 1f;
                LandmarkTube(wood, pts, ups, w, th, LandmarkFill(pts.Length, Color.white), 10, false, true, false,
                    (i, ang, pos, nor, c) => LandmarkBark(i / 33f, ang, pos, nor, seed));
            }
        }

        /// <summary>Colour ramp across the canopy: red (west) to gold to blue to green (east).</summary>
        private static Color LandmarkCanopyColour(float x, out int group)
        {
            Color red = new Color(0.86f, 0.2f, 0.13f), gold = new Color(0.98f, 0.62f, 0.13f), blue = new Color(0.2f, 0.46f, 0.95f), green = new Color(0.36f, 0.68f, 0.2f);
            float t = Mathf.InverseLerp(-7.2f, 7.2f, x);
            group = Mathf.Clamp(Mathf.FloorToInt(t * 4f), 0, 3);
            if (t < 0.33f) return Color.Lerp(red, gold, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.18f, 0.33f, t)));
            if (t < 0.6f) return Color.Lerp(gold, blue, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.44f, 0.6f, t)));
            return Color.Lerp(blue, green, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.68f, 0.82f, t)));
        }

        /// <summary>A wide umbrella of leaf clumps, with big glowing flowers set on their tops and edges.</summary>
        private static void LandmarkTreeCanopy(B canopy, B[] flowers)
        {
            const float lump = 0.16f;
            float[] ringR = { 0f, 1.9f, 3.6f, 5.1f, 6.4f, 7.3f };
            int[] ringN = { 1, 6, 11, 15, 19, 22 };
            int seedN = 0;
            var rng = new System.Random(919);
            float Rnd(float a, float bb) => a + (bb - a) * (float)rng.NextDouble();
            System.Action<Vector3, float, bool> clump = (c, s, under) =>
            {
                float seed = seedN++ * 3.7f + 0.5f;
                Color col = LandmarkCanopyColour(c.x + Rnd(-0.6f, 0.6f), out int group);
                col *= Rnd(0.9f, 1.08f);
                Color top = Color.Lerp(col, Color.white, 0.12f) * 1.04f, bottom = col * 0.55f + new Color(0.04f, 0.04f, 0.1f);
                if (under) { top = col * 0.8f; bottom = col * 0.45f + new Color(0.03f, 0.03f, 0.08f); }
                top.a = 1f; bottom.a = 1f;
                var scale = new Vector3(s, s * 0.7f, s);
                var rot = Quaternion.Euler(0f, Rnd(0f, 360f), 0f);
                canopy.Append(PM.Blob(seed, top, bottom, lump, 2), Matrix4x4.TRS(c, rot, scale), Sway(0.55f));
                if (under) return;

                // Flowers on the upper and outer side of the clump.
                int count = 2 + (rng.NextDouble() < 0.5 ? 1 : 0);
                Vector3 radial = new Vector3(c.x, 0f, c.z);
                radial = radial.sqrMagnitude > 0.01f ? radial.normalized : Vector3.forward;
                for (int f = 0; f < count; f++)
                {
                    Vector3 dir = new Vector3(Rnd(-1f, 1f), Rnd(0.1f, 1f), Rnd(-1f, 1f)) + radial * 0.6f;
                    if (dir.sqrMagnitude < 0.01f) dir = Vector3.up;
                    dir.Normalize();
                    // dir is in the clump's local space (before its yaw): find the surface exactly.
                    Vector3 local = LandmarkBlobSurface(dir, seed, lump);
                    Vector3 surf = c + rot * Vector3.Scale(local, scale);
                    Vector3 n = (rot * new Vector3(dir.x / scale.x, dir.y / scale.y, dir.z / scale.z)).normalized;
                    n = (n + Vector3.up * 0.35f).normalized;
                    float fr = Rnd(0.26f, 0.42f);
                    Color petal = Color.Lerp(col, Color.white, 0.25f) * 1.08f;
                    Color heart = Color.Lerp(new Color(1f, 0.95f, 0.65f), col, 0.2f);
                    LandmarkFlower(flowers[group], surf + n * 0.04f, n, fr, petal, heart, 0.55f, Rnd(0f, 6.28f));
                }
            };
            for (int ring = 0; ring < ringR.Length; ring++)
                for (int i = 0; i < ringN[ring]; i++)
                {
                    float a = (i + Rnd(-0.3f, 0.3f)) / ringN[ring] * Mathf.PI * 2f + ring * 0.7f;
                    float r = ringR[ring] + (ring == 0 ? 0f : Rnd(-0.35f, 0.35f));
                    float y = 9.9f - 0.064f * r * r + Rnd(-0.2f, 0.2f);
                    float s = ring == 0 ? 2.4f : Mathf.Lerp(2.15f, 1.45f, ring / 5f) * Rnd(0.88f, 1.12f);
                    clump(new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r), s, false);
                }
            // An under-layer so the canopy has depth and a shaded underside.
            float[] underR = { 3.0f, 4.6f, 6.0f };
            int[] underN = { 8, 12, 16 };
            for (int ring = 0; ring < underR.Length; ring++)
                for (int i = 0; i < underN[ring]; i++)
                {
                    float a = (i + 0.5f) / underN[ring] * Mathf.PI * 2f;
                    float r = underR[ring] + Rnd(-0.3f, 0.3f);
                    float y = 9.9f - 0.064f * r * r - 0.85f;
                    clump(new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r), Rnd(1.2f, 1.6f), true);
                }
        }

        /// <summary>A big six-petal flower facing n, double-sided, its heart a pale dome. Vertex alpha = sway.</summary>
        private static void LandmarkFlower(B b, Vector3 c, Vector3 n, float r, Color petal, Color heart, float sway, float spin)
        {
            Vector3 t1 = Vector3.Cross(n, Mathf.Abs(n.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
            Vector3 t2 = Vector3.Cross(n, t1).normalized;
            petal.a = sway; heart.a = sway;
            Color petalBase = Color.Lerp(petal, heart, 0.55f); petalBase.a = sway;
            Vector3 baseP = c + n * (0.03f * r);
            for (int k = 0; k < 6; k++)
            {
                float a = spin + k * Mathf.PI / 3f;
                Vector3 dir(float ang) => t1 * Mathf.Cos(ang) + t2 * Mathf.Sin(ang);
                Vector3 tip = c + dir(a) * r + n * (0.18f * r);
                Vector3 l = c + dir(a - 0.36f) * (0.45f * r) + n * (0.07f * r);
                Vector3 rr = c + dir(a + 0.36f) * (0.45f * r) + n * (0.07f * r);
                LandmarkTri(b, baseP, l, tip, n, petalBase, petal, petal);
                LandmarkTri(b, baseP, tip, rr, n, petalBase, petal, petal);
                LandmarkTri(b, baseP, l, tip, -n, petalBase, petal, petal);
                LandmarkTri(b, baseP, tip, rr, -n, petalBase, petal, petal);
            }
            LandmarkEllipsoid(b, c + n * (0.08f * r), t1, t2, 0.16f * r, 0.16f * r, 0.09f * r, heart, 10, 6);
        }

        // ------------------------------------------------------------------ hanging charms (built at the origin, hanging -Y)

        private static readonly Color LandmarkRope = new Color(0.6f, 0.5f, 0.34f);
        private static readonly Color LandmarkBronze = new Color(0.8f, 0.56f, 0.27f);
        private static readonly Color LandmarkBronzeDark = new Color(0.5f, 0.33f, 0.15f);

        private static void LandmarkCord(B b, Vector3 from, Vector3 to, float radius)
        {
            LandmarkTube(b, new[] { from, to }, null, new[] { radius, radius }, new[] { radius, radius }, new[] { LandmarkRope, LandmarkRope }, 5, true, true);
        }

        private static void LandmarkBead(B b, Vector3 at, float r, Color c)
        {
            LandmarkEllipsoid(b, at, Vector3.right, Vector3.up, r, r * 0.85f, r, c, 10, 6);
        }

        /// <summary>A set of bronze chimes on a wooden bar, slung from two cords, with a striker and a wind sail.</summary>
        private static void LandmarkChimeSet(B b)
        {
            Color barWood = new Color(0.46f, 0.31f, 0.18f);
            float barY = -0.46f;
            LandmarkCord(b, new Vector3(0f, 0.1f, 0f), new Vector3(0f, -0.12f, 0f), 0.013f);
            LandmarkCord(b, new Vector3(0f, -0.12f, 0f), new Vector3(-0.27f, barY, 0f), 0.01f);
            LandmarkCord(b, new Vector3(0f, -0.12f, 0f), new Vector3(0.27f, barY, 0f), 0.01f);
            LandmarkBead(b, new Vector3(0f, -0.12f, 0f), 0.028f, LandmarkBronze);
            LandmarkTube(b, new[] { new Vector3(-0.32f, barY, 0f), new Vector3(0.32f, barY, 0f) }, null,
                new[] { 0.035f, 0.035f }, new[] { 0.035f, 0.035f }, new[] { barWood, barWood }, 8, true, true);
            LandmarkBead(b, new Vector3(-0.34f, barY, 0f), 0.04f, LandmarkBronzeDark);
            LandmarkBead(b, new Vector3(0.34f, barY, 0f), 0.04f, LandmarkBronzeDark);
            float[] lens = { 0.55f, 0.72f, 0.88f, 0.95f, 0.8f, 0.62f };
            for (int i = 0; i < lens.Length; i++)
            {
                float x = Mathf.Lerp(-0.26f, 0.26f, i / (lens.Length - 1f));
                float z = (i % 2 == 0 ? 0.03f : -0.03f);
                float top = barY - 0.1f;
                LandmarkCord(b, new Vector3(x, barY, z * 0.5f), new Vector3(x, top, z), 0.006f);
                float r = 0.03f + 0.006f * (i % 3);
                LandmarkTube(b, new[] { new Vector3(x, top, z), new Vector3(x, top - lens[i], z) }, null,
                    new[] { r, r }, new[] { r, r }, new[] { LandmarkBronze, LandmarkBronzeDark }, 10, true, true);
                // Knotwork bands near the top and bottom of each tube.
                foreach (float f in new[] { 0.12f, 0.88f })
                    LandmarkRing(b, new Vector3(x, top - lens[i] * f, z), Vector3.up, r + 0.005f, 0.006f, LandmarkBronzeDark, 14);
            }
            // The striker and the wind sail below it.
            LandmarkCord(b, new Vector3(0f, barY, 0f), new Vector3(0f, -1.25f, 0f), 0.006f);
            LandmarkEllipsoid(b, new Vector3(0f, -0.95f, 0f), Vector3.right, Vector3.forward, 0.08f, 0.08f, 0.018f, LandmarkBronze, 14, 6);
            var sail = new B();
            Vector3 s0 = new Vector3(0f, -1.25f, 0f), s1 = new Vector3(-0.07f, -1.38f, 0f), s2 = new Vector3(0f, -1.55f, 0f), s3 = new Vector3(0.07f, -1.38f, 0f);
            LandmarkTri(sail, s0, s1, s2, Vector3.back, LandmarkBronze, LandmarkBronze, LandmarkBronzeDark);
            LandmarkTri(sail, s0, s2, s3, Vector3.back, LandmarkBronze, LandmarkBronzeDark, LandmarkBronze);
            LandmarkTri(sail, s0, s1, s2, Vector3.forward, LandmarkBronze, LandmarkBronze, LandmarkBronzeDark);
            LandmarkTri(sail, s0, s2, s3, Vector3.forward, LandmarkBronze, LandmarkBronzeDark, LandmarkBronze);
            b.Append(sail, Matrix4x4.identity, Color.white);
        }

        /// <summary>A crystal (in a Helix colour) on a beaded cord, under a bronze cap.</summary>
        private static void LandmarkCrystalCharm(B b, int index)
        {
            Base[] order = { Base.A, Base.C, Base.G, Base.T };
            Color col = BaseCol(order[index % order.Length]);
            float len = RRange(0.35f, 0.7f);
            LandmarkCord(b, new Vector3(0f, 0.1f, 0f), new Vector3(0f, -len, 0f), 0.009f);
            Color[] beads = { BaseCol(Base.A), new Color(0.5f, 0.32f, 0.18f), BaseCol(Base.G), LandmarkBronze };
            for (int i = 0; i < 3; i++) LandmarkBead(b, new Vector3(0f, -0.12f - i * (len - 0.12f) / 3f, 0f), 0.026f, beads[(i + index) % beads.Length]);
            LandmarkTube(b, new[] { new Vector3(0f, -len, 0f), new Vector3(0f, -len - 0.05f, 0f) }, null,
                new[] { 0.014f, 0.034f }, new[] { 0.014f, 0.034f }, new[] { LandmarkBronze, LandmarkBronzeDark }, 8, true, true);
            LandmarkGem(b, new Vector3(0f, -len - 0.22f, 0f), Vector3.right, Vector3.up, Vector3.back, 0.05f, 0.17f, 0.05f,
                Color.Lerp(col, Color.white, 0.4f), col, 6);
        }

        /// <summary>A big bronze cylinder chime with knotwork bands, on a beaded cord.</summary>
        private static void LandmarkBronzeCylinder(B b)
        {
            float len = RRange(0.3f, 0.55f);
            LandmarkCord(b, new Vector3(0f, 0.1f, 0f), new Vector3(0f, -len, 0f), 0.012f);
            LandmarkBead(b, new Vector3(0f, -len * 0.4f, 0f), 0.03f, BaseCol(Base.A));
            LandmarkBead(b, new Vector3(0f, -len * 0.75f, 0f), 0.026f, LandmarkBronzeDark);
            float top = -len - 0.04f, bot = top - RRange(0.65f, 0.85f);
            const float r = 0.085f;
            LandmarkTube(b, new[] { new Vector3(0f, top, 0f), new Vector3(0f, bot, 0f) }, null, new[] { r, r }, new[] { r, r },
                new[] { LandmarkBronze, LandmarkBronzeDark }, 14, true, true);
            foreach (float f in new[] { 0.04f, 0.5f, 0.96f })
                LandmarkRing(b, new Vector3(0f, Mathf.Lerp(top, bot, f), 0f), Vector3.up, r + 0.007f, 0.01f, LandmarkBronzeDark, 18);
            // Knotwork: two threads winding round the body in opposite directions.
            for (int k = 0; k < 2; k++)
            {
                const int N = 40;
                var pts = new Vector3[N]; var ups = new Vector3[N];
                for (int i = 0; i < N; i++)
                {
                    float u = i / (N - 1f);
                    float a = (k == 0 ? 1f : -1f) * u * Mathf.PI * 2f * 2.5f;
                    var o = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                    pts[i] = new Vector3(0f, Mathf.Lerp(top - 0.07f, bot + 0.07f, u), 0f) + o * (r + 0.004f);
                    ups[i] = o;
                }
                LandmarkTube(b, pts, ups, LandmarkFill(N, 0.008f), LandmarkFill(N, 0.005f), LandmarkFill(N, new Color(0.95f, 0.75f, 0.42f)), 5, true, true);
            }
        }

        /// <summary>A bronze ring with a triskele (three spirals) inside, on a beaded cord.</summary>
        private static void LandmarkTriskeleCharm(B b)
        {
            float len = RRange(0.3f, 0.6f);
            LandmarkCord(b, new Vector3(0f, 0.1f, 0f), new Vector3(0f, -len, 0f), 0.009f);
            LandmarkBead(b, new Vector3(0f, -len * 0.5f, 0f), 0.025f, BaseCol(Base.C));
            const float R = 0.095f;
            Vector3 c = new Vector3(0f, -len - R - 0.01f, 0f);
            LandmarkRing(b, c, Vector3.forward, R, 0.012f, LandmarkBronze, 28);
            LandmarkTriskele(b, c, Vector3.right, Vector3.up, Vector3.back, R * 0.82f, 0.008f, 0.006f, LandmarkBronze);
            LandmarkBead(b, c - Vector3.up * (R + 0.04f), 0.022f, BaseCol(Base.T));
            LandmarkCord(b, c - Vector3.up * R, c - Vector3.up * (R + 0.03f), 0.006f);
        }

        /// <summary>A triskele: three spirals joined at the centre, in the plane of (right, up), lying along out.</summary>
        private static void LandmarkTriskele(B b, Vector3 c, Vector3 right, Vector3 up, Vector3 outN, float R, float w, float th, Color col)
        {
            for (int k = 0; k < 3; k++)
            {
                float phi = k * Mathf.PI * 2f / 3f + Mathf.PI * 0.5f;
                Vector3 sc = c + (right * Mathf.Cos(phi) + up * Mathf.Sin(phi)) * (R * 0.48f);
                const int N = 30;
                var pts = new Vector3[N]; var ups = new Vector3[N];
                for (int i = 0; i < N; i++)
                {
                    float u = i / (N - 1f);
                    // From the centre out to the spiral's rim, then curling inward round its own heart.
                    float a = phi + Mathf.PI + u * Mathf.PI * 2.4f;
                    float r = Mathf.Lerp(R * 0.48f, R * 0.08f, u);
                    pts[i] = sc + (right * Mathf.Cos(a) + up * Mathf.Sin(a)) * r;
                    ups[i] = outN;
                }
                LandmarkTube(b, pts, ups, LandmarkFill(N, w), LandmarkFill(N, th), LandmarkFill(N, col), 5, true, true);
            }
        }

        // ------------------------------------------------------------------ rune stones and root dressing

        private static Vector3 LandmarkRuneSurf(Vector3 dir, Vector3 scale, float seed)
        {
            dir.Normalize();
            Vector3 p = dir * (1f + LandmarkNoise(dir * 1.8f, seed) * 0.1f + LandmarkNoise(dir * 4.5f, seed + 2f) * 0.03f);
            if (p.z > 0.42f) p.z = 0.42f + (p.z - 0.42f) * 0.4f; // the carved face is flattened
            if (p.y < -0.5f) p.y = Mathf.Lerp(p.y, -0.5f, 0.6f);
            return Vector3.Scale(p, scale);
        }

        /// <summary>A grey boulder among the roots, its outward face carved with a triquetra in a ring, glowing faintly gold.</summary>
        private static void LandmarkRuneStone(B b, B glowOut, float az, float dist, float size, float seed, System.Func<float, float, float> gh)
        {
            var glow = new B(); // this stone's glow lines, in stone space (placed with the stone at the end)
            var scale = new Vector3(0.66f, 0.55f, 0.46f) * size;
            Vector3 outDir = new Vector3(Mathf.Cos(az), 0f, Mathf.Sin(az));
            Vector3 pos = outDir * dist;
            pos.y = gh(pos.x, pos.z) + 0.12f * size;
            var rot = Quaternion.LookRotation(outDir, Vector3.up) * Quaternion.Euler(RRange(-6f, 2f), RRange(-15f, 15f), RRange(-6f, 6f));

            var s = new B();
            const int NU = 24, NV = 14;
            for (int k = 0; k <= NV; k++)
            {
                float lat = Mathf.Lerp(-Mathf.PI * 0.5f, Mathf.PI * 0.5f, k / (float)NV);
                for (int i = 0; i < NU; i++)
                {
                    float lon = i / (float)NU * Mathf.PI * 2f;
                    var dir = new Vector3(Mathf.Cos(lat) * Mathf.Cos(lon), Mathf.Sin(lat), Mathf.Cos(lat) * Mathf.Sin(lon));
                    s.Add(LandmarkRuneSurf(dir, scale, seed), dir, Color.white);
                }
            }
            for (int k = 0; k < NV; k++)
                for (int i = 0; i < NU; i++)
                {
                    int j = (i + 1) % NU;
                    int p0 = k * NU + i, p1 = k * NU + j, p2 = (k + 1) * NU + i, p3 = (k + 1) * NU + j;
                    s.Tri(p0, p2, p1);
                    s.Tri(p1, p2, p3);
                }
            LandmarkSmoothNormals(s, 0, 0);
            Color g0 = new Color(0.52f, 0.52f, 0.54f), g1 = new Color(0.38f, 0.38f, 0.41f), moss = new Color(0.32f, 0.44f, 0.16f), lichen = new Color(0.7f, 0.72f, 0.62f);
            for (int i = 0; i < s.V.Count; i++)
            {
                Vector3 v = s.V[i], n = s.N[i];
                float n1 = Mathf.PerlinNoise(v.x * 3f + seed, v.y * 3f + v.z * 3f);
                Color c = Color.Lerp(g1, g0, n1);
                if (Mathf.PerlinNoise(v.x * 8f + 3f, v.y * 8f + v.z * 5f + seed) > 0.68f) c = Color.Lerp(c, lichen, 0.5f);
                float mossy = Mathf.Clamp01(n.y * 2f - 0.6f) * Mathf.Clamp01(Mathf.PerlinNoise(v.x * 2.5f + seed, v.z * 2.5f) * 1.8f - 0.4f);
                c = Color.Lerp(c, moss, mossy);
                c.a = 1f;
                s.C[i] = c;
            }

            // The carving: a three-looped knot (r = cos 3θ) inside a circle, on the flattened outward face (+Z).
            Color carve = new Color(0.82f, 0.62f, 0.3f), glowGold = new Color(1f, 0.78f, 0.36f);
            float R = 0.36f;
            System.Func<float, float, (Vector3 p, Vector3 n)> face = (fx, fy) =>
            {
                var dir = new Vector3(fx, fy, 0.42f);
                Vector3 p0 = LandmarkRuneSurf(dir, scale, seed);
                Vector3 t1 = LandmarkRuneSurf(dir + Vector3.right * 0.01f, scale, seed) - p0;
                Vector3 t2 = LandmarkRuneSurf(dir + Vector3.up * 0.01f, scale, seed) - p0;
                Vector3 n = Vector3.Cross(t2, t1);
                if (n.sqrMagnitude < 1e-12f) n = Vector3.forward;
                n.Normalize();
                if (n.z < 0f) n = -n;
                return (p0, n);
            };
            const int K = 120;
            var knot = new Vector3[K]; var kUps = new Vector3[K]; var knotG = new Vector3[K];
            for (int i = 0; i < K; i++)
            {
                float a = i / (float)K * Mathf.PI;
                float r = R * Mathf.Cos(3f * a);
                var (fp, fn) = face(Mathf.Cos(a) * r, Mathf.Sin(a) * r + 0.03f);
                knot[i] = fp + fn * 0.012f;
                knotG[i] = fp + fn * 0.026f;
                kUps[i] = fn;
            }
            LandmarkTube(s, knot, kUps, LandmarkFill(K, 0.022f * size), LandmarkFill(K, 0.014f), LandmarkFill(K, carve), 6, false, false, true);
            LandmarkTube(glow, knotG, kUps, LandmarkFill(K, 0.008f * size), LandmarkFill(K, 0.004f), LandmarkFill(K, glowGold), 5, false, false, true);
            const int C = 48;
            var circ = new Vector3[C]; var cUps = new Vector3[C]; var circG = new Vector3[C];
            for (int i = 0; i < C; i++)
            {
                float a = i / (float)C * Mathf.PI * 2f;
                var (fp, fn) = face(Mathf.Cos(a) * R * 0.55f, Mathf.Sin(a) * R * 0.55f + 0.03f);
                circ[i] = fp + fn * 0.012f;
                circG[i] = fp + fn * 0.026f;
                cUps[i] = fn;
            }
            LandmarkTube(s, circ, cUps, LandmarkFill(C, 0.018f * size), LandmarkFill(C, 0.013f), LandmarkFill(C, carve), 6, false, false, true);
            LandmarkTube(glow, circG, cUps, LandmarkFill(C, 0.007f * size), LandmarkFill(C, 0.004f), LandmarkFill(C, glowGold), 5, false, false, true);

            var mtx = Matrix4x4.TRS(pos, rot, Vector3.one);
            b.Append(s, mtx, Color.white);
            glowOut.Append(glow, mtx, Color.white);
        }

        /// <summary>Ferns, small red and blue flowers, moss on the roots, grass, and pebbles (into the stone mesh).</summary>
        private static void LandmarkTreeDressing(B green, B stones, System.Func<float, float, float> gh, float[] runeAz)
        {
            var rng = new System.Random(5151);
            float Rnd(float a, float bb) => a + (bb - a) * (float)rng.NextDouble();
            Vector3 OnGround(float a, float r) { var q = new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r); q.y = gh(q.x, q.z); return q; }
            // Ferns beside the rune stones and between roots.
            for (int f = 0; f < 8; f++)
            {
                float a = f < 4 ? runeAz[f] + Rnd(0.25f, 0.45f) * (f % 2 == 0 ? 1f : -1f) : Rnd(0f, 6.28f);
                var pos = OnGround(a, Rnd(2.2f, 3.6f));
                for (int k = 0; k < 7; k++)
                    green.Append(PM.Frond(Rnd(0.55f, 0.8f), 0.1f, 0.5f, new Color(0.2f, 0.38f, 0.13f), new Color(0.45f, 0.64f, 0.24f), 6),
                        Matrix4x4.TRS(pos, Quaternion.Euler(-32f, k * 51f + f * 13f, 0f), Vector3.one), Color.white);
            }
            // Small flowers in the concept's red and blue, in clusters.
            for (int c = 0; c < 9; c++)
            {
                float a = Rnd(0f, 6.28f), r = Rnd(1.8f, 4f);
                Color petal = c % 2 == 0 ? new Color(0.35f, 0.62f, 1f) : new Color(0.95f, 0.32f, 0.22f);
                for (int k = 0; k < 4; k++)
                {
                    var pos = OnGround(a + Rnd(-0.12f, 0.12f), r + Rnd(-0.3f, 0.3f));
                    green.Append(PM.Flower(petal, new Color(1f, 0.92f, 0.5f), new Color(0.28f, 0.48f, 0.2f), Rnd(0.07f, 0.1f)),
                        Matrix4x4.TRS(pos, Quaternion.Euler(0f, Rnd(0f, 360f), 0f), Vector3.one), Color.white);
                }
            }
            // Grass tufts.
            for (int i = 0; i < 26; i++)
            {
                var pos = OnGround(Rnd(0f, 6.28f), Rnd(1.4f, 4.4f));
                green.Append(PM.GrassTuft(rng, new Color(0.3f, 0.44f, 0.18f), new Color(0.62f, 0.72f, 0.36f), 7, Rnd(0.3f, 0.45f)),
                    Matrix4x4.Translate(pos), Color.white);
            }
            // Moss cushions where the roots leave the trunk.
            Color mossT = new Color(0.44f, 0.56f, 0.2f), mossB = new Color(0.24f, 0.34f, 0.12f);
            for (int i = 0; i < 10; i++)
            {
                float a = i / 10f * Mathf.PI * 2f + 0.3f;
                var pos = OnGround(a, Rnd(1.0f, 1.6f)) + Vector3.up * 0.32f;
                green.Append(PM.Blob(i * 2.3f + 7f, mossT, mossB, 0.3f, 1),
                    Matrix4x4.TRS(pos, Quaternion.Euler(0f, a * 57f, 0f), new Vector3(0.45f, 0.18f, 0.35f)), Sway(0.02f));
            }
            // Pebbles (into the stone mesh).
            for (int i = 0; i < 12; i++)
            {
                var pos = OnGround(Rnd(0f, 6.28f), Rnd(2f, 4.4f));
                float sc = Rnd(0.08f, 0.18f);
                stones.Append(PM.Rock(i * 1.9f + 50f, new Color(0.58f, 0.57f, 0.56f), new Color(0.38f, 0.37f, 0.38f), 0.3f),
                    Matrix4x4.TRS(pos + Vector3.up * (sc * 0.15f), Quaternion.Euler(0f, Rnd(0f, 360f), 0f), Vector3.one * sc), Color.white);
            }
        }

        // ================================================================== shared mesh helpers

        /// <summary>GetComponent, or AddComponent if missing (no ?? on Unity objects: the editor returns fake nulls).</summary>
        private static T LandmarkGetOrAdd<T>(GameObject go) where T : Component
        {
            var c = go.GetComponent<T>();
            if (c == null) c = go.AddComponent<T>();
            return c;
        }

        private static float[] LandmarkFill(int n, float v)
        {
            var a = new float[n];
            for (int i = 0; i < n; i++) a[i] = v;
            return a;
        }

        private static Color[] LandmarkFill(int n, Color v)
        {
            var a = new Color[n];
            for (int i = 0; i < n; i++) a[i] = v;
            return a;
        }

        /// <summary>Smooth noise in -1..1.</summary>
        private static float LandmarkNoise(Vector3 p, float seed)
        {
            float a = Mathf.PerlinNoise(p.x + seed * 1.37f, p.y + seed * 0.71f);
            float b = Mathf.PerlinNoise(p.y + seed * 2.11f, p.z - seed * 1.93f);
            float c = Mathf.PerlinNoise(p.z - seed * 0.53f, p.x + seed * 2.77f);
            return (a + b + c) / 3f * 2f - 1f;
        }

        /// <summary>The surface of a ProceduralMeshes.Blob along a unit direction (same formula, so things can sit on it).</summary>
        private static Vector3 LandmarkBlobSurface(Vector3 dir, float seed, float lump)
        {
            Vector3 v = dir.normalized;
            float n = LandmarkNoise(v * 1.7f, seed) * lump + LandmarkNoise(v * 4.1f, seed + 3f) * lump * 0.35f;
            Vector3 p = v * (1f + n);
            p.y *= 0.82f;
            if (p.y < -0.35f) p.y = Mathf.Lerp(p.y, -0.35f, 0.6f);
            return p;
        }

        /// <summary>Uniform Catmull-Rom through the control points (clamped ends), n samples.</summary>
        private static Vector3[] LandmarkCurve(Vector3[] ctrl, int n)
        {
            var r = new Vector3[Mathf.Max(2, n)];
            if (ctrl.Length < 2) { for (int i = 0; i < r.Length; i++) r[i] = ctrl.Length > 0 ? ctrl[0] : Vector3.zero; return r; }
            int segs = ctrl.Length - 1;
            for (int i = 0; i < r.Length; i++)
            {
                float t = i / (r.Length - 1f) * segs;
                int k = Mathf.Min(segs - 1, Mathf.FloorToInt(t));
                float u = t - k;
                Vector3 p0 = ctrl[Mathf.Max(0, k - 1)], p1 = ctrl[k], p2 = ctrl[k + 1], p3 = ctrl[Mathf.Min(ctrl.Length - 1, k + 2)];
                r[i] = 0.5f * (2f * p1 + (-p0 + p2) * u + (2f * p0 - 5f * p1 + 4f * p2 - p3) * (u * u) + (-p0 + 3f * p1 - 3f * p2 + p3) * (u * u * u));
            }
            return r;
        }

        /// <summary>Recomputes smooth normals for the vertices from vStart, from the triangles from tStart.</summary>
        private static void LandmarkSmoothNormals(B b, int vStart, int tStart)
        {
            int count = b.V.Count - vStart;
            if (count <= 0) return;
            var acc = new Vector3[count];
            for (int t = tStart; t + 2 < b.T.Count; t += 3)
            {
                int i0 = b.T[t], i1 = b.T[t + 1], i2 = b.T[t + 2];
                if (i0 < vStart || i1 < vStart || i2 < vStart) continue;
                Vector3 fn = Vector3.Cross(b.V[i1] - b.V[i0], b.V[i2] - b.V[i0]);
                acc[i0 - vStart] += fn; acc[i1 - vStart] += fn; acc[i2 - vStart] += fn;
            }
            for (int i = 0; i < count; i++)
                if (acc[i].sqrMagnitude > 1e-16f) b.N[vStart + i] = acc[i].normalized;
        }

        /// <summary>A triangle facing n (the winding is fixed up to match), flat normal n.</summary>
        private static void LandmarkTri(B b, Vector3 p0, Vector3 p1, Vector3 p2, Vector3 n, Color c0, Color c1, Color c2)
        {
            if (Vector3.Dot(Vector3.Cross(p1 - p0, p2 - p0), n) < 0f)
            {
                var tp = p1; p1 = p2; p2 = tp;
                var tc = c1; c1 = c2; c2 = tc;
            }
            if (n.sqrMagnitude < 1e-12f) n = Vector3.up;
            n.Normalize();
            int i0 = b.Add(p0, n, c0);
            b.Add(p1, n, c1);
            b.Add(p2, n, c2);
            b.Tri(i0, i0 + 1, i0 + 2);
        }

        /// <summary>A flat facet facing away from a centre point.</summary>
        private static void LandmarkFacet(B b, Vector3 p0, Vector3 p1, Vector3 p2, Vector3 centre, Color c)
        {
            Vector3 n = Vector3.Cross(p1 - p0, p2 - p0);
            Vector3 away = (p0 + p1 + p2) / 3f - centre;
            if (n.sqrMagnitude < 1e-14f) n = away;
            if (Vector3.Dot(n, away) < 0f) n = -n;
            LandmarkTri(b, p0, p1, p2, n, c, c, c);
        }

        /// <summary>
        /// A faceted gem: a bipyramid with a girdle and crown ring, elongated along up; w across (right), d along out.
        /// Upper facets take the highlight colour.
        /// </summary>
        private static void LandmarkGem(B b, Vector3 c, Vector3 right, Vector3 up, Vector3 outN, float w, float h, float d, Color hi, Color col, int sides)
        {
            sides = Mathf.Max(4, sides);
            Vector3 top = c + up * h, bot = c - up * h;
            var girdle = new Vector3[sides];
            var crown = new Vector3[sides];
            for (int i = 0; i < sides; i++)
            {
                float a = (i + 0.5f) / sides * Mathf.PI * 2f;
                Vector3 o = right * (Mathf.Cos(a) * w) + outN * (Mathf.Sin(a) * d);
                girdle[i] = c + o;
                crown[i] = c + o * 0.62f + up * (h * 0.42f);
            }
            hi.a = 1f; col.a = 1f;
            Color mid = Color.Lerp(hi, col, 0.5f); mid.a = 1f;
            Color dark = col * 0.7f; dark.a = 1f;
            for (int i = 0; i < sides; i++)
            {
                int j = (i + 1) % sides;
                LandmarkFacet(b, top, crown[i], crown[j], c, hi);
                LandmarkFacet(b, crown[i], girdle[i], girdle[j], c, (i & 1) == 0 ? mid : hi);
                LandmarkFacet(b, crown[i], girdle[j], crown[j], c, (i & 1) == 0 ? hi : mid);
                LandmarkFacet(b, bot, girdle[j], girdle[i], c, (i & 1) == 0 ? col : dark);
            }
        }

        /// <summary>A closed ring (torus) round an axis.</summary>
        private static void LandmarkRing(B b, Vector3 centre, Vector3 axis, float radius, float tube, Color col, int segs)
        {
            axis.Normalize();
            Vector3 e1 = Vector3.Cross(axis, Mathf.Abs(axis.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
            Vector3 e2 = Vector3.Cross(axis, e1).normalized;
            var pts = new Vector3[segs]; var ups = new Vector3[segs];
            for (int i = 0; i < segs; i++)
            {
                float a = i / (float)segs * Mathf.PI * 2f;
                Vector3 o = e1 * Mathf.Cos(a) + e2 * Mathf.Sin(a);
                pts[i] = centre + o * radius;
                ups[i] = o;
            }
            LandmarkTube(b, pts, ups, LandmarkFill(segs, tube), LandmarkFill(segs, tube), LandmarkFill(segs, col), 6, false, false, true);
        }

        /// <summary>
        /// An ellipsoid with radii along ax, ay and their cross product; analytic normals (never NaN).
        /// </summary>
        private static void LandmarkEllipsoid(B b, Vector3 c, Vector3 ax, Vector3 ay, float rx, float ry, float rz, Color col, int nu, int nv)
        {
            ax = ax.sqrMagnitude > 1e-12f ? ax.normalized : Vector3.right;
            ay = ay - ax * Vector3.Dot(ay, ax);
            ay = ay.sqrMagnitude > 1e-12f ? ay.normalized : Vector3.Cross(ax, Mathf.Abs(ax.y) < 0.9f ? Vector3.up : Vector3.forward).normalized;
            Vector3 az = Vector3.Cross(ax, ay).normalized;
            rx = Mathf.Max(1e-4f, rx); ry = Mathf.Max(1e-4f, ry); rz = Mathf.Max(1e-4f, rz);
            nu = Mathf.Max(4, nu); nv = Mathf.Max(2, nv);
            int start = b.V.Count;
            for (int k = 0; k <= nv; k++)
            {
                float phi = Mathf.Lerp(-Mathf.PI * 0.5f, Mathf.PI * 0.5f, k / (float)nv);
                float cp = Mathf.Cos(phi), sp = Mathf.Sin(phi);
                for (int i = 0; i < nu; i++)
                {
                    float th = i / (float)nu * Mathf.PI * 2f;
                    float ct = Mathf.Cos(th), st = Mathf.Sin(th);
                    Vector3 p = c + ax * (cp * ct * rx) + ay * (sp * ry) + az * (cp * st * rz);
                    Vector3 n = ax * (cp * ct / rx) + ay * (sp / ry) + az * (cp * st / rz);
                    n = n.sqrMagnitude > 1e-12f ? n.normalized : (sp >= 0f ? ay : -ay);
                    b.Add(p, n, col);
                }
            }
            for (int k = 0; k < nv; k++)
                for (int i = 0; i < nu; i++)
                {
                    int j = (i + 1) % nu;
                    int p0 = start + k * nu + i, p1 = start + k * nu + j, p2 = start + (k + 1) * nu + i, p3 = start + (k + 1) * nu + j;
                    b.Tri(p0, p2, p1);
                    b.Tri(p1, p2, p3);
                }
        }

        /// <summary>
        /// A music note in relief: an oval head, a stem rising along up, and flags (0 = crotchet). The note lies
        /// in the (right, up) plane of a surface, out = its normal.
        /// </summary>
        private static void LandmarkNote(B b, Vector3 pos, Vector3 right, Vector3 up, Vector3 outN, float s, Color col, int flags)
        {
            col.a = 1f;
            Vector3 rr = (right * 0.94f + up * 0.34f).normalized;
            Vector3 uu = up - rr * Vector3.Dot(up, rr);
            uu = uu.sqrMagnitude > 1e-10f ? uu.normalized : up;
            LandmarkEllipsoid(b, pos, rr, uu, 0.55f * s, 0.38f * s, 0.22f * s, col, 10, 6);
            Vector3 stemBase = pos + right * (0.48f * s) + up * (0.1f * s);
            Vector3 stemTop = stemBase + up * (2.5f * s);
            LandmarkTube(b, new[] { stemBase, stemTop }, new[] { outN, outN }, new[] { 0.08f * s, 0.08f * s }, new[] { 0.09f * s, 0.09f * s },
                new[] { col, col }, 6, true, true);
            for (int f = 0; f < flags; f++)
            {
                Vector3 ft = stemTop - up * (0.5f * s * f);
                var fp = LandmarkCurve(new[] { ft, ft + right * (0.45f * s) - up * (0.35f * s), ft + right * (0.62f * s) - up * (0.95f * s) }, 8);
                var fw = new float[fp.Length];
                for (int i = 0; i < fw.Length; i++) fw[i] = Mathf.Lerp(0.11f, 0.04f, i / (fw.Length - 1f)) * s;
                var fu = new Vector3[fp.Length];
                for (int i = 0; i < fu.Length; i++) fu[i] = outN;
                LandmarkTube(b, fp, fu, fw, LandmarkFill(fp.Length, 0.07f * s), LandmarkFill(fp.Length, col), 5, true, true);
            }
        }

        /// <summary>
        /// A tube along the points with an elliptical cross-section: w across (in the plane of the up vector's
        /// perpendicular), th along the up vector (ups null = parallel transport). Optional caps, closed loops,
        /// and a per-vertex shade(pointIndex, angle, position, normal, colour). Normals are analytic (never NaN).
        /// </summary>
        private static void LandmarkTube(B b, Vector3[] pts, Vector3[] ups, float[] w, float[] th, Color[] cols, int sides,
            bool capStart, bool capEnd, bool closed = false, System.Func<int, float, Vector3, Vector3, Color, Color> shade = null)
        {
            int n = pts.Length;
            if (n < 2) return;
            sides = Mathf.Max(3, sides);
            var tan = new Vector3[n];
            for (int i = 0; i < n; i++)
            {
                Vector3 d = closed ? pts[(i + 1) % n] - pts[(i - 1 + n) % n] : pts[Mathf.Min(i + 1, n - 1)] - pts[Mathf.Max(i - 1, 0)];
                tan[i] = d.sqrMagnitude > 1e-12f ? d.normalized : (i > 0 ? tan[i - 1] : Vector3.up);
            }
            var nor = new Vector3[n];
            var bin = new Vector3[n];
            Vector3 prev = Mathf.Abs(tan[0].y) < 0.9f ? Vector3.up : Vector3.right;
            for (int i = 0; i < n; i++)
            {
                Vector3 hint = ups != null && ups.Length > 0 ? ups[Mathf.Min(i, ups.Length - 1)] : prev;
                Vector3 nn = hint - tan[i] * Vector3.Dot(hint, tan[i]);
                if (nn.sqrMagnitude < 1e-8f)
                {
                    nn = prev - tan[i] * Vector3.Dot(prev, tan[i]);
                    if (nn.sqrMagnitude < 1e-8f) nn = Vector3.Cross(tan[i], Mathf.Abs(tan[i].y) < 0.9f ? Vector3.up : Vector3.right);
                }
                nn.Normalize();
                nor[i] = nn;
                Vector3 bb = Vector3.Cross(tan[i], nn);
                bin[i] = bb.sqrMagnitude > 1e-12f ? bb.normalized : Vector3.Cross(nn, Vector3.up).normalized;
                prev = nn;
            }
            int start = b.V.Count;
            for (int i = 0; i < n; i++)
            {
                float wi = Mathf.Max(1e-4f, w[Mathf.Min(i, w.Length - 1)]);
                float ti = Mathf.Max(1e-4f, th[Mathf.Min(i, th.Length - 1)]);
                Color ci = cols[Mathf.Min(i, cols.Length - 1)];
                for (int s = 0; s < sides; s++)
                {
                    float a = s / (float)sides * Mathf.PI * 2f;
                    float ca = Mathf.Cos(a), sa = Mathf.Sin(a);
                    Vector3 p = pts[i] + bin[i] * (ca * wi) + nor[i] * (sa * ti);
                    Vector3 nv = bin[i] * (ca / wi) + nor[i] * (sa / ti);
                    nv = nv.sqrMagnitude > 1e-12f ? nv.normalized : nor[i];
                    b.Add(p, nv, shade != null ? shade(i, a, p, nv, ci) : ci);
                }
            }
            int segs = closed ? n : n - 1;
            for (int i = 0; i < segs; i++)
            {
                int i2 = (i + 1) % n;
                for (int s = 0; s < sides; s++)
                {
                    int s2 = (s + 1) % sides;
                    int a0 = start + i * sides + s, a1 = start + i * sides + s2, b0 = start + i2 * sides + s, b1 = start + i2 * sides + s2;
                    b.Tri(a0, b0, a1);
                    b.Tri(a1, b0, b1);
                }
            }
            if (closed) return;
            if (capStart) LandmarkTubeCap(b, pts[0], -tan[0], start, sides, false, shade != null ? shade(0, 0f, pts[0], -tan[0], cols[0]) : cols[0]);
            if (capEnd)
            {
                Color ce = cols[Mathf.Min(n - 1, cols.Length - 1)];
                LandmarkTubeCap(b, pts[n - 1], tan[n - 1], start + (n - 1) * sides, sides, true, shade != null ? shade(n - 1, 0f, pts[n - 1], tan[n - 1], ce) : ce);
            }
        }

        private static void LandmarkTubeCap(B b, Vector3 centre, Vector3 normal, int ringStart, int sides, bool end, Color col)
        {
            int c = b.Add(centre, normal, col);
            int first = b.V.Count;
            for (int s = 0; s < sides; s++) b.Add(b.V[ringStart + s], normal, col);
            for (int s = 0; s < sides; s++)
            {
                int s2 = (s + 1) % sides;
                if (end) b.Tri(c, first + s2, first + s);
                else b.Tri(c, first + s, first + s2);
            }
        }
    }
}

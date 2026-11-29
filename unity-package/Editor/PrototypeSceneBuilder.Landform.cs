using System.Collections.Generic;
using GodsRhythm.Game;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using B = GodsRhythm.EditorTools.ProceduralMeshes.Builder;
using PM = GodsRhythm.EditorTools.ProceduralMeshes;

namespace GodsRhythm.EditorTools
{
    /// <summary>
    /// Landform module: a crescent of tall grey cliffs behind the village (stacked, stratified rock masses
    /// with ledges, overhangs, grassy shelves, hanging vine curtains and fallen boulders), clumps of big
    /// tropical broad-leaf plants (monstera, elephant ear, banana) and ferns along the paths, around the huts
    /// and at the cliff feet, and detailed coconut palms along the beaches and around the village.
    ///
    /// Everything sways through the Toon shader's wind (vertex colour alpha = sway weight). Plants and palms
    /// get a FoliageInteraction so they rustle when Asa pushes through. Uses its own random stream.
    /// </summary>
    public static partial class PrototypeSceneBuilder
    {
        private static System.Random _landRng;
        private static float LandR01() => (float)_landRng.NextDouble();
        private static float LandRange(float a, float b) => a + (b - a) * LandR01();
        private static int LandInt(int a, int bExclusive) => _landRng.Next(a, bExclusive);

        private static readonly Collider[] LandOverlap = new Collider[32];
        private static readonly List<LandColumn> LandColumns = new List<LandColumn>();

        /// <summary>Village square the cliffs curve around (island local XZ).</summary>
        private static readonly Vector2 LandVillage = new Vector2(-2f, -30f);

        static partial void BuildLandform(IslandGenerator gen, Transform island, Mats m, GameObject systems)
        {
            _landRng = new System.Random(80817);
            LandColumns.Clear();
            Physics.SyncTransforms();

            var islandCol = island.GetComponent<Collider>();
            var natureGo = GameObject.Find("Nature");
            if (natureGo == null) { natureGo = new GameObject("Nature"); natureGo.isStatic = true; }
            Transform nature = natureGo.transform;

            var rockMat = LandCliffMaterial(m);
            var vineMat = LandVineMaterial(m);
            var leafMat = LandLeafMaterial(m);

            // Shared plant and palm shapes (instances reuse these meshes).
            var plants = LandBuildPlantVariants();
            var palms = LandBuildPalmVariants();
            var fernShapes = new List<B>();
            foreach (var v in plants) if (v.Species == 3) fernShapes.Add(v.Shape);

            // ---------------- Cliffs
            var cliffs = new GameObject("Cliffs").transform;
            cliffs.gameObject.isStatic = true;
            LandBuildCliffs(gen, island, islandCol, nature, cliffs, rockMat);
            Physics.SyncTransforms();
            int vines = LandDressCliffs(gen, island, m, rockMat, vineMat, cliffs, fernShapes, palms);

            // ---------------- Leaves shed by rustled plants: reuse the Foliage module's, if it ran.
            Mesh fxLeaf = null;
            Material fxLeafMat = m.FXPuff;
            foreach (var fi in Object.FindObjectsByType<FoliageInteraction>(FindObjectsSortMode.None))
            {
                if (fi.leafMesh == null) continue;
                fxLeaf = fi.leafMesh;
                if (fi.leafMaterial != null) fxLeafMat = fi.leafMaterial;
                break;
            }
            if (fxLeaf == null) fxLeaf = SaveMesh(LandFallingLeaf().ToMesh("LandFallingLeaf"), "LandFallingLeaf");

            // ---------------- Tropical plants and palms
            Physics.SyncTransforms();
            LandBuildPlants(gen, island, islandCol, nature, m, leafMat, plants, fxLeaf, fxLeafMat, out int broad, out int ferns);
            int palmCount = LandBuildPalms(gen, island, islandCol, nature, m, palms, fxLeaf, fxLeafMat);

            // Keep later modules off the cliffs.
            foreach (var c in LandColumns) Reserve(c.Pos, Mathf.Max(c.Ra, c.Rf) * 1.05f);

            Debug.Log($"[God's Rhythm] Landform: {LandColumns.Count} cliff masses, {vines} vines, {broad} tropical plants, {ferns} ferns, {palmCount} palms.");
        }

        // =====================================================================
        // Materials
        // =====================================================================

        /// <summary>Grey cliff rock: the rock material with the Toon shader's world-space strata, crevices and moss.</summary>
        private static Material LandCliffMaterial(Mats m)
        {
            var mat = Mats.Make("CliffRock", "GodsRhythm/Toon", "Universal Render Pipeline/Lit", Color.white);
            mat.CopyPropertiesFromMaterial(m.RockMat);
            Mats.SetColor(mat, "_ShadeColor", new Color(0.58f, 0.60f, 0.76f));
            Mats.SetColor(mat, "_OutlineColor", new Color(0.16f, 0.15f, 0.18f));
            Mats.SetFloat(mat, "_OutlineWidth", 1f);
            Mats.SetFloat(mat, "_BandSoftness", 0.12f);
            Mats.SetFloat(mat, "_AmbientStrength", 0.3f);
            Mats.SetFloat(mat, "_RimStrength", 0.12f);
            Mats.SetFloat(mat, "_SkyRim", 0.25f);
            Mats.SetFloat(mat, "_Caustics", 1f);
            Mats.SetFloat(mat, "_WindAmount", 0f);
            Mats.Paint(mat, 0.06f, 0.12f);
            Mats.SetFloat(mat, "_Strata", 1f);
            Mats.SetFloat(mat, "_StrataHeight", 1.1f);
            Mats.SetFloat(mat, "_StrataWarp", 1f);
            Mats.SetColor(mat, "_StrataColorA", new Color(1f, 0.97f, 0.92f));
            Mats.SetColor(mat, "_StrataColorB", new Color(0.62f, 0.60f, 0.64f));
            Mats.SetFloat(mat, "_CrackStrength", 0.6f);
            Mats.SetFloat(mat, "_CrackScale", 0.35f);
            Mats.SetFloat(mat, "_CavityStrength", 0.55f);
            Mats.SetColor(mat, "_MossColor", new Color(0.30f, 0.50f, 0.18f));
            Mats.SetFloat(mat, "_MossAmount", 0.5f);
            Mats.SetFloat(mat, "_MossThreshold", 0.6f);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        /// <summary>Vines and ledge ferns: thin leaves, so no outline; a gentle sway (they hang against rock).</summary>
        private static Material LandVineMaterial(Mats m)
        {
            var mat = Mats.Toon("CliffVines", Color.white, vertexColor: true, outline: false);
            mat.CopyPropertiesFromMaterial(m.FoliageThin);
            Mats.SetFloat(mat, "_OutlineEnabled", 0f);
            Mats.SetFloat(mat, "_WindAmount", 0.16f);
            Mats.SetFloat(mat, "_WindSpeed", 1.7f);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        /// <summary>Big glossy tropical leaves: foliage shading plus a soft stepped highlight.</summary>
        private static Material LandLeafMaterial(Mats m)
        {
            var mat = Mats.Toon("TropicalLeaf", Color.white, vertexColor: true, outline: true);
            mat.CopyPropertiesFromMaterial(m.Foliage);
            Mats.SetFloat(mat, "_OutlineEnabled", 1f);
            Mats.SetColor(mat, "_OutlineColor", new Color(0.06f, 0.15f, 0.08f));
            Mats.SetFloat(mat, "_OutlineWidth", 1f);
            Mats.SetFloat(mat, "_WindAmount", 0.2f);
            Mats.SetFloat(mat, "_WindSpeed", 1.5f);
            Mats.SetColor(mat, "_SpecColor", new Color(0.30f, 0.34f, 0.24f));
            Mats.SetFloat(mat, "_SpecSize", 0.12f);
            Mats.SetFloat(mat, "_SpecSoftness", 0.05f);
            Mats.SetFloat(mat, "_RimStrength", 0.22f);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        // =====================================================================
        // Cliffs
        // =====================================================================

        /// <summary>One stacked rock mass: an elliptical, stratified column (local +Z faces the village).</summary>
        private sealed class LandColumn
        {
            public Vector3 Pos;          // world, at the buried base
            public Quaternion Rot;
            public float Ra, Rf;         // ellipse radii along local X and Z
            public float Height;         // top of the walls above the base
            public float GroundLocal;    // mean ground height above the base
            public float DomeH, OverhangZ, Sx, Sy;
            public bool Front, Foot;
            public readonly List<float> LayerTop = new List<float>();
            public readonly List<float> LayerMul = new List<float>();
            public readonly List<Vector2> LayerOff = new List<Vector2>();
            public float[] CrevA, CrevW, CrevD, CrevY0, CrevY1;

            public int Last => LayerTop.Count - 1;
            public Vector3 ToWorld(Vector3 local) => Pos + Rot * local;
            public Vector3 ToLocal(Vector3 world) => Quaternion.Inverse(Rot) * (world - Pos);

            public int LayerAt(float y)
            {
                for (int k = 0; k < LayerTop.Count; k++) if (y <= LayerTop[k] + 0.175f) return k;
                return Last;
            }

            public float Taper(float y)
            {
                float t = Mathf.Clamp01(y / Mathf.Max(Height, 0.01f));
                return Mathf.Lerp(1.1f, 0.8f, Mathf.Pow(t, 1.1f));
            }

            public Vector2 Offset(int layer, float y)
            {
                float t = Mathf.Clamp01(y / Mathf.Max(Height, 0.01f));
                return LayerOff[layer] + new Vector2(0f, OverhangZ * t * t);
            }

            public float RadiusAt(float ang, float y, int layer, out float groove)
            {
                float ca = Mathf.Cos(ang), sa = Mathf.Sin(ang);
                float re = 1f / Mathf.Sqrt(ca * ca / (Ra * Ra) + sa * sa / (Rf * Rf));
                // Broad buttresses running up the face, finer knobs, and a few deep gullies.
                float n1 = Mathf.PerlinNoise(Sx + ca * 1.5f, Sy + sa * 1.5f + y * 0.016f);
                float n2 = Mathf.PerlinNoise(Sx + 40f + ca * 4.2f, Sy + sa * 4.2f + y * 0.06f);
                float cut = 0f;
                for (int j = 0; j < CrevA.Length; j++)
                {
                    float da = Mathf.DeltaAngle(ang * Mathf.Rad2Deg, CrevA[j]) * Mathf.Deg2Rad;
                    float span = Mathf.InverseLerp(CrevY0[j] - 3f, CrevY0[j], y) * Mathf.InverseLerp(CrevY1[j] + 3f, CrevY1[j], y);
                    float d = CrevD[j] * Mathf.Exp(-(da * da) / (CrevW[j] * CrevW[j])) * span;
                    if (d > cut) cut = d;
                }
                float shape = (0.8f + 0.38f * n1) * (0.92f + 0.16f * n2) * (1f - cut);
                groove = Mathf.Clamp01((1f - shape) * 2.5f);
                return re * Taper(y) * LayerMul[layer] * shape;
            }

            public Vector3 Surface(float ang, float y, int layer, out float groove)
            {
                float r = RadiusAt(ang, y, layer, out groove);
                Vector2 off = Offset(layer, y);
                return new Vector3(off.x + Mathf.Cos(ang) * r, y, off.y + Mathf.Sin(ang) * r);
            }

            public Vector3 Surface(float ang, float y) => Surface(ang, y, LayerAt(y), out _);
        }

        private static void LandBuildCliffs(IslandGenerator gen, Transform island, Collider islandCol, Transform nature, Transform root, Material rockMat)
        {
            // A crescent around the village's west and south-west side: from west-north-west round to
            // south-south-west, leaving the paths, the village, the south-east beach and the east dock open.
            const float R = 24f;   // distance from the village square to the cliff face
            const int n = 11;
            const float a0 = 156f, a1 = 258f;
            var frontH = new float[n];
            var frontRf = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)(n - 1);
                float ang = (Mathf.Lerp(a0, a1, t) + LandRange(-2f, 2f)) * Mathf.Deg2Rad;
                float rf = LandRange(4.6f, 6.4f), ra = LandRange(5.2f, 7.0f);
                float h = Mathf.Lerp(13f, 28f, Mathf.Pow(Mathf.Sin(Mathf.PI * Mathf.Lerp(0.1f, 0.9f, t)), 0.8f)) * LandRange(0.9f, 1.1f);
                h = Mathf.Clamp(h, 14f, 30f);
                var dir = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang));
                Vector2 xz = LandVillage + dir * (R + rf);
                var c = LandPlaceColumn(gen, island, islandCol, nature, root, rockMat, xz, new Vector3(-dir.x, 0f, -dir.y),
                    ra, rf, h, rf * LandRange(0.06f, 0.16f), true, false, "Cliff");
                frontH[i] = c != null ? h : 0f;
                frontRf[i] = rf;
            }

            // A second, lower row behind, so the cliff is a solid massif from the sea side too.
            for (int i = 0; i < n - 1; i++)
            {
                float t = (i + 0.5f) / (n - 1);
                float ang = (Mathf.Lerp(a0, a1, t) + LandRange(-2f, 2f)) * Mathf.Deg2Rad;
                float rf = LandRange(5f, 7f), ra = LandRange(6f, 8f);
                float hn = Mathf.Max(frontH[i], frontH[i + 1]);
                if (hn <= 0f) hn = 16f;
                float h = Mathf.Clamp(hn * LandRange(0.72f, 0.92f), 12f, 26f);
                var dir = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang));
                Vector2 xz = LandVillage + dir * (R + Mathf.Max(frontRf[i], frontRf[i + 1]) * 2f + rf * 0.6f);
                Vector3 lp = island.InverseTransformPoint(island.TransformPoint(new Vector3(xz.x, 0f, xz.y)));
                // Out in deep water on the old island: skipped, as before the land grew (keeps the massif's shape).
                if (gen.CoreHeightAt(lp.x, lp.z) < -2.5f) continue;
                LandPlaceColumn(gen, island, islandCol, nature, root, rockMat, xz, new Vector3(-dir.x, 0f, -dir.y),
                    ra, rf, h, 0f, false, false, "Cliff (Back)");
            }

            // Lower rock masses stacked against the foot of the face.
            for (int i = 0; i < 8; i++)
            {
                float ang = LandRange(a0 + 4f, a1 - 4f) * Mathf.Deg2Rad;
                float rf = LandRange(1.8f, 2.8f), ra = LandRange(2.4f, 3.6f);
                var dir = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang));
                Vector2 xz = LandVillage + dir * (R + rf * 0.4f);
                LandPlaceColumn(gen, island, islandCol, nature, root, rockMat, xz, new Vector3(-dir.x, 0f, -dir.y),
                    ra, rf, LandRange(3.5f, 7.5f), 0f, false, true, "Cliff Foot");
            }
        }

        /// <summary>Fits a rock mass (shrinking it if it would cover a path, a place or a building), builds it and clears the trees under it.</summary>
        private static LandColumn LandPlaceColumn(IslandGenerator gen, Transform island, Collider islandCol, Transform nature, Transform root,
            Material rockMat, Vector2 xz, Vector3 facing, float ra, float rf, float h, float overhang, bool front, bool foot, string name)
        {
            facing.y = 0f;
            if (facing.sqrMagnitude < 1e-6f) facing = Vector3.forward;
            Quaternion rot = Quaternion.LookRotation(facing.normalized, Vector3.up);
            Vector3 pos = island.TransformPoint(new Vector3(xz.x, 0f, xz.y));
            bool fits = false;
            for (int attempt = 0; attempt < 4 && !fits; attempt++)
            {
                if (LandFootprintFree(gen, island, islandCol, nature, root, pos, rot, ra, rf)) { fits = true; break; }
                ra *= 0.82f; rf *= 0.82f;
                if (Mathf.Min(ra, rf) < 1.5f) break;
            }
            if (!fits) return null;

            float minG = float.MaxValue, sumG = 0f;
            int cnt = 0;
            for (int k = 0; k <= 16; k++)
            {
                float a = k / 16f * Mathf.PI * 2f;
                Vector3 o = k == 16 ? Vector3.zero : new Vector3(Mathf.Cos(a) * ra, 0f, Mathf.Sin(a) * rf);
                float g = LandGroundY(gen, island, pos + rot * o);
                minG = Mathf.Min(minG, g);
                sumG += g;
                cnt++;
            }
            float meanG = sumG / cnt;
            pos.y = minG - 2.5f;
            var c = LandNewColumn(pos, rot, ra, rf, meanG + h - pos.y, meanG - pos.y, overhang, front, foot);
            var mesh = SaveMesh(LandColumnMesh(c), "CliffRock");
            var t = MeshObj(name, root, mesh, rockMat, Vector3.zero, Quaternion.identity, Vector3.one);
            t.position = pos;
            t.rotation = rot;
            t.gameObject.AddComponent<MeshCollider>().sharedMesh = mesh; // solid: Asa can't walk through
            t.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.On;
            LandColumns.Add(c);
            LandClearNature(nature, c);
            return c;
        }

        private static bool LandFootprintFree(IslandGenerator gen, Transform island, Collider islandCol, Transform nature, Transform root,
            Vector3 pos, Quaternion rot, float ra, float rf)
        {
            for (int k = 0; k < 25; k++)
            {
                Vector3 o;
                if (k == 24) o = Vector3.zero;
                else
                {
                    float a = (k % 16) / 16f * Mathf.PI * 2f + (k >= 16 ? 0.2f : 0f);
                    float s = k < 16 ? 1.15f : 0.6f;
                    o = new Vector3(Mathf.Cos(a) * ra * s, 0f, Mathf.Sin(a) * rf * s);
                }
                Vector3 w = pos + rot * o;
                Vector3 lp = island.InverseTransformPoint(w);
                if (gen.PathDistance(new Vector2(lp.x, lp.z)) < gen.pathWidth * 0.5f + 2f) return false;
                w.y = LandGroundY(gen, island, w);
                if (IsReserved(w, 1f)) return false;
                if (LandBlocked(w + Vector3.up * 1.3f, 1.1f, islandCol, nature, root)) return false;
            }
            return true;
        }

        private static LandColumn LandNewColumn(Vector3 pos, Quaternion rot, float ra, float rf, float height, float groundLocal, float overhang, bool front, bool foot)
        {
            var c = new LandColumn
            {
                Pos = pos, Rot = rot, Ra = ra, Rf = rf, Height = Mathf.Max(height, groundLocal + 1.5f), GroundLocal = groundLocal,
                OverhangZ = overhang, Front = front, Foot = foot,
                DomeH = LandRange(0.8f, 1.8f) * (foot ? 0.5f : 1f),
                Sx = LandRange(0f, 500f), Sy = LandRange(0f, 500f),
            };
            float y = 0f;
            Vector2 drift = Vector2.zero;
            while (y < c.Height - 0.01f)
            {
                float step = c.LayerTop.Count == 0 ? groundLocal + LandRange(1.2f, 2.8f) : LandRange(1.6f, 4.2f) * (foot ? 0.6f : 1f);
                y += Mathf.Max(step, 1f);
                if (y > c.Height - 1f) y = c.Height;
                int k = c.LayerTop.Count;
                c.LayerTop.Add(y);
                // Alternating hard (proud) and soft (recessed) beds leave ledges and overhangs.
                c.LayerMul.Add((k % 2 == 0 ? 1.035f : 0.95f) * LandRange(0.96f, 1.04f));
                drift += new Vector2(LandRange(-1f, 1f), LandRange(-1f, 1f)) * (Mathf.Min(ra, rf) * 0.035f);
                c.LayerOff.Add(drift);
            }
            int nCrev = LandInt(2, 6);
            c.CrevA = new float[nCrev]; c.CrevW = new float[nCrev]; c.CrevD = new float[nCrev];
            c.CrevY0 = new float[nCrev]; c.CrevY1 = new float[nCrev];
            for (int j = 0; j < nCrev; j++)
            {
                c.CrevA[j] = LandRange(0f, 360f);
                c.CrevW[j] = LandRange(0.06f, 0.14f);
                c.CrevD[j] = LandRange(0.08f, 0.22f);
                c.CrevY0[j] = LandRange(0f, c.Height * 0.5f);
                c.CrevY1[j] = LandRange(c.Height * 0.55f, c.Height + 2f);
            }
            return c;
        }

        private static Color LandLayerTint(int k)
        {
            switch (k % 3)
            {
                case 0: return new Color(1f, 0.99f, 0.97f, 1f);
                case 1: return new Color(0.94f, 0.94f, 0.97f, 1f);
                default: return new Color(1.02f, 1f, 0.95f, 1f);
            }
        }

        /// <summary>Rings per stratum (the 0.35 m step between strata forms the ledges and overhangs), then a low dome on top.</summary>
        private static Mesh LandColumnMesh(LandColumn c)
        {
            int sides = c.Foot ? 24 : 36;
            var ringY = new List<float>();
            var ringLayer = new List<int>();
            var ringScale = new List<float>();
            var ringUnder = new List<bool>();
            for (int k = 0; k < c.LayerTop.Count; k++)
            {
                float y0 = k == 0 ? 0f : c.LayerTop[k - 1] + 0.35f;
                float y1 = Mathf.Max(c.LayerTop[k], y0 + 0.05f);
                int steps = Mathf.Max(1, Mathf.CeilToInt((y1 - y0) / 1.5f));
                for (int i = 0; i <= steps; i++)
                {
                    ringY.Add(Mathf.Lerp(y0, y1, i / (float)steps));
                    ringLayer.Add(k);
                    ringScale.Add(1f);
                    ringUnder.Add(i == 0 && k > 0);
                }
            }
            float top = c.Height;
            int last = c.Last;
            float[] fr = { 0.8f, 0.52f, 0.22f };
            float[] fy = { 0.42f, 0.8f, 0.97f };
            for (int i = 0; i < fr.Length; i++)
            {
                ringY.Add(top + c.DomeH * fy[i]);
                ringLayer.Add(last);
                ringScale.Add(fr[i]);
                ringUnder.Add(false);
            }

            var b = new B();
            Vector2 offTop = c.Offset(last, top);
            var light = new Color(0.80f, 0.79f, 0.77f);
            var dark = new Color(0.47f, 0.47f, 0.50f);
            for (int r = 0; r < ringY.Count; r++)
            {
                float y = ringY[r];
                int L = ringLayer[r];
                float sc = ringScale[r];
                for (int j = 0; j < sides; j++)
                {
                    float ang = j / (float)sides * Mathf.PI * 2f;
                    float groove;
                    Vector3 p;
                    if (sc < 1f)
                    {
                        Vector3 e = c.Surface(ang, top, last, out groove);
                        p = new Vector3(offTop.x + (e.x - offTop.x) * sc, y, offTop.y + (e.z - offTop.y) * sc);
                    }
                    else p = c.Surface(ang, y, L, out groove);

                    float nz = Mathf.PerlinNoise(c.Sx * 0.37f + ang * 2.3f, y * 0.21f + c.Sy * 0.11f);
                    Color col = Color.Lerp(dark, light, 0.3f + 0.6f * nz) * LandLayerTint(L);
                    float cav = 1f - 0.42f * groove;            // baked cavity: gullies darker
                    if (ringUnder[r]) cav *= 0.8f;               // underside of a stratum (overhang shadow)
                    if (y < c.GroundLocal + 0.6f) cav *= 0.86f;  // damp foot
                    col *= cav;
                    if (sc < 1f) col = Color.Lerp(col, new Color(0.50f, 0.56f, 0.40f), 0.35f); // mossy top
                    col.a = 1f;
                    b.Add(p, Vector3.up, col);
                }
            }
            for (int r = 0; r + 1 < ringY.Count; r++)
                for (int j = 0; j < sides; j++)
                {
                    int a = r * sides + j, a1 = r * sides + (j + 1) % sides;
                    int u = (r + 1) * sides + j, u1 = (r + 1) * sides + (j + 1) % sides;
                    b.Tri(a, u, a1);
                    b.Tri(a1, u, u1);
                }
            var capCol = new Color(0.46f, 0.52f, 0.38f, 1f);
            int centre = b.Add(new Vector3(offTop.x, top + c.DomeH, offTop.y), Vector3.up, capCol);
            int lastRing = (ringY.Count - 1) * sides;
            for (int j = 0; j < sides; j++) b.Tri(lastRing + j, centre, lastRing + (j + 1) % sides);

            var mesh = b.ToMesh("CliffRock");
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>Removes scattered trees, boulders and bushes that the cliff now stands in.</summary>
        private static void LandClearNature(Transform nature, LandColumn c)
        {
            if (nature == null) return;
            var doomed = new List<GameObject>();
            foreach (Transform ch in nature)
            {
                string n = ch.name;
                if (n != "Tree" && n != "Pine" && n != "Palm" && n != "Boulder" && n != "Bush") continue;
                if (LandInsideColumn(c, ch.position, 0.8f)) doomed.Add(ch.gameObject);
            }
            foreach (var g in doomed) Object.DestroyImmediate(g);
        }

        /// <summary>True if a world point (at its own height) is inside a rock mass grown by margin.</summary>
        private static bool LandInsideColumn(LandColumn c, Vector3 world, float margin)
        {
            Vector3 l = c.ToLocal(world);
            float y = Mathf.Clamp(l.y, 0f, c.Height);
            int layer = c.LayerAt(y);
            Vector2 off = c.Offset(layer, y);
            Vector2 d = new Vector2(l.x, l.z) - off;
            if (d.sqrMagnitude < 1e-6f) return true;
            float ang = Mathf.Atan2(d.y, d.x);
            float r = c.RadiusAt(ang, y, layer, out _);
            return d.magnitude < r + margin;
        }

        private static bool LandInsideCliff(Vector3 world, float margin)
        {
            foreach (var c in LandColumns)
            {
                Vector3 l = c.ToLocal(world);
                float reach = Mathf.Max(c.Ra, c.Rf) * 1.5f + margin + 1f;
                if (l.x * l.x + l.z * l.z > reach * reach) continue;
                if (LandInsideColumn(c, world, margin) || LandInsideColumn(c, world + Vector3.up * 1.5f, margin)) return true;
            }
            return false;
        }

        // ---------------------------------------------------------------- cliff dressing

        private static int LandDressCliffs(IslandGenerator gen, Transform island, Mats m, Material rockMat, Material vineMat, Transform root,
            List<B> fernShapes, List<LandPalmVariant> palms)
        {
            int vineBudget = 190, vinesMade = 0, topPalms = 0;
            var tuftLo = new Color(0.20f, 0.40f, 0.16f);
            var tuftHi = new Color(0.50f, 0.70f, 0.26f);
            foreach (var c in LandColumns)
            {
                var green = new B();
                var grass = new B();
                var vines = new B();
                var scree = new B();
                int last = c.Last;

                // ---- Ledges: grass, small bushes and ferns where a stratum sticks out; vines off overhang lips.
                for (int k = 0; k < last; k++)
                {
                    float yk = c.LayerTop[k];
                    if (yk < c.GroundLocal + 1.2f) continue;
                    int samples = c.Foot ? 6 : 14;
                    for (int j = 0; j < samples; j++)
                    {
                        float ang = (j + LandR01()) / samples * Mathf.PI * 2f;
                        float facing = Mathf.Sin(ang); // +1 toward the village
                        if (facing < -0.35f && LandR01() < 0.7f) continue;
                        Vector3 pk = c.Surface(ang, yk, k, out _);
                        Vector3 pk1 = c.Surface(ang, yk + 0.35f, k + 1, out _);
                        float ca = Mathf.Cos(ang), sa = Mathf.Sin(ang);
                        float wk = pk.x * ca + pk.z * sa, wk1 = pk1.x * ca + pk1.z * sa;
                        if (wk - wk1 > 0.35f)
                        {
                            Vector3 spot = Vector3.Lerp(pk, pk1, 0.45f);
                            spot.y = yk + 0.12f;
                            Vector3 w = c.ToWorld(spot);
                            LandLedgeGreen(green, grass, vines, w, fernShapes, tuftLo, tuftHi, wk - wk1);
                            if (!c.Foot && facing > 0.2f && wk - wk1 > 0.6f && LandR01() < 0.12f && vineBudget > 0)
                                vinesMade += LandVineCurtain(vines, c, ang, yk, LandInt(2, 5), (yk - c.GroundLocal) * 0.8f, gen, island, ref vineBudget);
                        }
                        else if (!c.Foot && wk1 - wk > 0.45f && facing > 0.15f && LandR01() < 0.22f && vineBudget > 0)
                            vinesMade += LandVineCurtain(vines, c, ang, yk + 0.4f, LandInt(3, 7), (yk - c.GroundLocal) * 0.9f, gen, island, ref vineBudget);
                    }
                }

                // ---- Top: a grassy, bushy crown, the odd palm, and vine curtains spilling over the edge.
                int blobs = c.Foot ? LandInt(1, 3) : LandInt(6, 12);
                for (int i = 0; i < blobs; i++)
                {
                    Vector3 p = c.ToWorld(LandDomePoint(c, LandRange(0f, Mathf.PI * 2f), Mathf.Sqrt(LandR01()) * 0.85f)) - Vector3.up * 0.15f;
                    float s = LandRange(0.5f, 1.1f);
                    green.Append(PM.Blob(LandRange(0f, 90f), LandJitter(new Color(0.40f, 0.66f, 0.22f), 0.25f), LandJitter(new Color(0.10f, 0.30f, 0.18f), 0.2f), 0.25f, 1),
                        Matrix4x4.TRS(p + Vector3.up * s * 0.3f, Quaternion.Euler(0f, LandRange(0f, 360f), 0f), new Vector3(s, s * 0.7f, s)), Sway(0.3f));
                }
                int tufts = c.Foot ? LandInt(4, 9) : LandInt(14, 26);
                for (int i = 0; i < tufts; i++)
                {
                    Vector3 p = c.ToWorld(LandDomePoint(c, LandRange(0f, Mathf.PI * 2f), Mathf.Sqrt(LandR01()) * 0.95f)) - Vector3.up * 0.05f;
                    grass.Append(PM.GrassTuft(_landRng, tuftLo, tuftHi, 6 + LandInt(0, 4), LandRange(0.3f, 0.55f)),
                        Matrix4x4.TRS(p, Quaternion.Euler(0f, LandRange(0f, 360f), 0f), Vector3.one * LandRange(0.9f, 1.4f)), Color.white);
                }
                if (!c.Foot && topPalms < 4 && palms.Count > 0 && LandR01() < 0.3f)
                {
                    var v = palms[LandInt(0, palms.Count)];
                    Vector3 p = c.ToWorld(LandDomePoint(c, LandRange(0f, Mathf.PI * 2f), LandRange(0f, 0.4f))) - Vector3.up * 0.25f;
                    var pt = MeshObj("Palm (Cliff Top)", root, v.Mesh, m.FoliageThin, Vector3.zero, Quaternion.identity, Vector3.one, outline: false);
                    pt.position = p;
                    pt.rotation = Quaternion.Euler(0f, LandRange(0f, 360f), 0f);
                    pt.localScale = Vector3.one * LandRange(0.75f, 0.95f);
                    topPalms++;
                }
                if (!c.Foot && vineBudget > 0)
                {
                    int curtains = c.Front ? LandInt(1, 4) : LandInt(0, 2);
                    for (int i = 0; i < curtains && vineBudget > 0; i++)
                    {
                        // Front masses drape toward the village; back masses toward the sea.
                        float ang = c.Front ? LandRange(0.2f, 0.8f) * Mathf.PI : LandRange(1.2f, 1.8f) * Mathf.PI;
                        float drop = c.Height - c.GroundLocal;
                        vinesMade += LandVineCurtain(vines, c, ang, c.Height - 0.05f, LandInt(4, 10), Mathf.Min(drop * 0.95f, 16f), gen, island, ref vineBudget);
                    }
                }

                // ---- Fallen boulders at the foot, village side.
                if (c.Front || c.Foot)
                {
                    int count = c.Foot ? LandInt(1, 3) : LandInt(2, 5);
                    for (int i = 0; i < count; i++)
                    {
                        float ang = LandRange(0.05f, 0.95f) * Mathf.PI;
                        float size = LandRange(0.7f, 2.4f);
                        float ca = Mathf.Cos(ang), sa = Mathf.Sin(ang);
                        Vector3 foot = c.Surface(ang, c.GroundLocal);
                        Vector3 w = c.ToWorld(foot + new Vector3(ca, 0f, sa) * (size * 0.5f + LandRange(0.1f, 0.9f)));
                        Vector3 lp = island.InverseTransformPoint(w);
                        if (gen.PathDistance(new Vector2(lp.x, lp.z)) < gen.pathWidth * 0.5f + size + 0.4f) continue;
                        w.y = LandGroundY(gen, island, w);
                        if (IsReserved(w, size * 0.5f)) continue;
                        var rock = PM.Rock(LandRange(0f, 50f), LandJitter(new Color(0.78f, 0.77f, 0.75f), 0.08f), new Color(0.45f, 0.45f, 0.48f), LandRange(0.22f, 0.36f));
                        Quaternion rr = Quaternion.Euler(LandRange(-10f, 10f), LandRange(0f, 360f), LandRange(-10f, 10f));
                        Vector3 sc = new Vector3(size * LandRange(0.9f, 1.3f), size * LandRange(0.6f, 0.95f), size * LandRange(0.9f, 1.2f));
                        Vector3 at = w - Vector3.up * size * 0.22f;
                        if (size > 1.3f)
                        {
                            var bm = SaveMesh(rock.ToMesh("CliffBoulder"), "CliffBoulder");
                            var bt = MeshObj("Cliff Boulder", root, bm, rockMat, Vector3.zero, Quaternion.identity, Vector3.one);
                            bt.position = at; bt.rotation = rr; bt.localScale = sc;
                            var mc = bt.gameObject.AddComponent<MeshCollider>(); mc.sharedMesh = bm; mc.convex = true;
                        }
                        else scree.Append(rock, Matrix4x4.TRS(at, rr, sc), Color.white);
                    }
                }

                if (green.V.Count > 0)
                    MeshObj("Cliff Greenery", root, SaveMesh(green.ToMesh("CliffGreenery"), "CliffGreenery"), m.Foliage, Vector3.zero, Quaternion.identity, Vector3.one);
                if (grass.V.Count > 0)
                {
                    var gt = MeshObj("Cliff Grass", root, SaveMesh(grass.ToMesh("CliffGrass"), "CliffGrass"), m.Grass, Vector3.zero, Quaternion.identity, Vector3.one, outline: false);
                    gt.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
                }
                if (vines.V.Count > 0)
                    MeshObj("Cliff Vines", root, SaveMesh(vines.ToMesh("CliffVines"), "CliffVines"), vineMat, Vector3.zero, Quaternion.identity, Vector3.one, outline: false);
                if (scree.V.Count > 0)
                    MeshObj("Cliff Scree", root, SaveMesh(scree.ToMesh("CliffScree"), "CliffScree"), rockMat, Vector3.zero, Quaternion.identity, Vector3.one);
            }
            return vinesMade;
        }

        /// <summary>A point on a rock mass's domed top (local), rho 0 = centre, 1 = the rim.</summary>
        private static Vector3 LandDomePoint(LandColumn c, float ang, float rho)
        {
            Vector3 e = c.Surface(ang, c.Height, c.Last, out _);
            Vector2 off = c.Offset(c.Last, c.Height);
            return new Vector3(off.x + (e.x - off.x) * rho, c.Height + c.DomeH * (1f - rho * rho) * 0.95f, off.y + (e.z - off.y) * rho);
        }

        private static void LandLedgeGreen(B green, B grass, B ferns, Vector3 w, List<B> fernShapes, Color tuftLo, Color tuftHi, float width)
        {
            int tufts = LandInt(2, 5);
            for (int i = 0; i < tufts; i++)
            {
                Vector3 o = new Vector3(LandRange(-0.5f, 0.5f), 0f, LandRange(-0.5f, 0.5f)) * Mathf.Min(width, 1f);
                grass.Append(PM.GrassTuft(_landRng, tuftLo, tuftHi, 5 + LandInt(0, 4), LandRange(0.28f, 0.5f)),
                    Matrix4x4.TRS(w + o, Quaternion.Euler(0f, LandRange(0f, 360f), 0f), Vector3.one * LandRange(0.8f, 1.3f)), Color.white);
            }
            if (LandR01() < 0.5f)
            {
                float s = LandRange(0.28f, 0.55f) * Mathf.Clamp(width, 0.6f, 1.3f);
                green.Append(PM.Blob(LandRange(0f, 90f), LandJitter(new Color(0.42f, 0.68f, 0.24f), 0.25f), LandJitter(new Color(0.10f, 0.30f, 0.18f), 0.2f), 0.25f, 1),
                    Matrix4x4.TRS(w + Vector3.up * s * 0.25f, Quaternion.Euler(0f, LandRange(0f, 360f), 0f), new Vector3(s, s * 0.65f, s)), Sway(0.25f));
            }
            if (fernShapes.Count > 0 && LandR01() < 0.3f)
                ferns.Append(fernShapes[LandInt(0, fernShapes.Count)], Matrix4x4.TRS(w, Quaternion.Euler(0f, LandRange(0f, 360f), 0f), Vector3.one * LandRange(0.5f, 0.8f)), Color.white);
        }

        /// <summary>A curtain of vines hanging from a lip at local angle a0 and height y. Returns how many vines it made.</summary>
        private static int LandVineCurtain(B b, LandColumn c, float a0, float y, int count, float maxLen, IslandGenerator gen, Transform island, ref int budget)
        {
            if (maxLen < 1f) return 0;
            Vector3 s0 = c.Surface(a0, y);
            Vector2 off = c.Offset(c.LayerAt(y), y);
            float rTop = Mathf.Max(1f, new Vector2(s0.x - off.x, s0.z - off.y).magnitude);
            float dTheta = 0.3f / rTop;
            int made = 0;
            for (int v = 0; v < count && budget > 0; v++)
            {
                float a = a0 + (v - (count - 1) * 0.5f) * dTheta * LandRange(0.7f, 1.3f);
                float centreBias = 1f - 0.5f * Mathf.Abs(v - (count - 1) * 0.5f) / Mathf.Max(1f, count * 0.5f);
                float len = maxLen * LandRange(0.35f, 1f) * centreBias;
                var pts = LandVinePath(c, a, y, len, gen, island);
                if (pts.Count < 4) continue;
                Vector3 dirL = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                Vector3 sideL = new Vector3(-dirL.z, 0f, dirL.x);
                LandVine(b, pts, c.Rot * dirL, c.Rot * sideL);
                budget--;
                made++;
            }
            return made;
        }

        /// <summary>
        /// Points down a vine (world): it starts just over the lip, then hangs straight down, pushed out wherever
        /// the wall below bulges further than it hangs, and stops at the ground.
        /// </summary>
        private static List<Vector3> LandVinePath(LandColumn c, float a, float y0, float len, IslandGenerator gen, Transform island)
        {
            var pts = new List<Vector3>();
            Vector3 dirL = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
            Vector3 sideL = new Vector3(-dirL.z, 0f, dirL.x);
            Vector3 s0 = c.Surface(a, y0);
            float d = s0.x * dirL.x + s0.z * dirL.z;
            Vector3 lat = new Vector3(s0.x, 0f, s0.z) - dirL * d;
            d += 0.1f;
            pts.Add(c.ToWorld(new Vector3(s0.x, y0 + 0.15f, s0.z) - dirL * 0.3f));
            float phase = LandRange(0f, 6.28f);
            for (float dy = 0f; dy <= len; dy += 0.3f)
            {
                float y = y0 - dy;
                if (y < 0.2f) break;
                Vector3 s = c.Surface(a, y);
                float wall = s.x * dirL.x + s.z * dirL.z;
                d = Mathf.Max(d, wall + 0.12f);
                float wig = Mathf.Sin(dy * 1.1f + phase) * 0.06f;
                Vector3 local = lat + dirL * d + sideL * wig;
                local.y = y;
                Vector3 w = c.ToWorld(local);
                if (w.y < LandGroundY(gen, island, w) + 0.15f) break;
                pts.Add(w);
            }
            return pts;
        }

        /// <summary>A thin double-sided stem ribbon lying against the rock, set with small heart-ish leaves.</summary>
        private static void LandVine(B b, List<Vector3> pts, Vector3 outward, Vector3 side)
        {
            var stemA = new Color(0.20f, 0.27f, 0.11f);
            var stemB = new Color(0.28f, 0.42f, 0.15f);
            var leafLo = new Color(0.11f, 0.32f, 0.12f);
            var leafHi = new Color(0.34f, 0.58f, 0.20f);
            float dist = 0f;
            int pf0 = -1, pf1 = -1, pb0 = -1, pb1 = -1;
            const float w = 0.022f;
            for (int i = 0; i < pts.Count; i++)
            {
                if (i > 0) dist += Vector3.Distance(pts[i], pts[i - 1]);
                float sw = Mathf.Clamp01(0.02f + dist * 0.09f) * 0.9f; // pinned at the lip, free at the end
                Color sc = Color.Lerp(stemA, stemB, i / (float)pts.Count);
                sc.a = sw;
                Vector3 p = pts[i];
                int f0 = b.Add(p - side * w, outward, sc), f1 = b.Add(p + side * w, outward, sc);
                int k0 = b.Add(p - side * w, -outward, sc), k1 = b.Add(p + side * w, -outward, sc);
                if (i > 0)
                {
                    LandTriFacing(b, pf0, f0, pf1, outward); LandTriFacing(b, pf1, f0, f1, outward);
                    LandTriFacing(b, pb0, pb1, k0, -outward); LandTriFacing(b, pb1, k1, k0, -outward);
                }
                pf0 = f0; pf1 = f1; pb0 = k0; pb1 = k1;

                if (i == 0 || LandR01() > 0.85f) continue;
                int leaves = LandR01() < 0.4f ? 2 : 1;
                for (int l = 0; l < leaves; l++)
                {
                    float s = ((i + l) % 2 == 0) ? 1f : -1f;
                    Vector3 axis = (Vector3.down * 0.55f + side * (s * 0.75f) + outward * 0.3f).normalized;
                    float len = LandRange(0.08f, 0.16f);
                    Color lc = LandJitter(Color.Lerp(leafLo, leafHi, LandR01()), 0.15f);
                    lc.a = Mathf.Min(1f, sw + 0.08f);
                    Color lt = lc * 1.15f;
                    lt.a = Mathf.Min(1f, sw + 0.15f);
                    LandLeafDiamond(b, p + outward * 0.02f, axis, outward, len, len * 0.42f, lc, lt);
                }
            }
        }

        // =====================================================================
        // Mesh helpers
        // =====================================================================

        /// <summary>Adds triangle (i0, i1, i2), flipped if needed so its front face points along want.</summary>
        private static void LandTriFacing(B b, int i0, int i1, int i2, Vector3 want)
        {
            Vector3 f = Vector3.Cross(b.V[i1] - b.V[i0], b.V[i2] - b.V[i0]);
            if (Vector3.Dot(f, want) >= 0f) b.Tri(i0, i1, i2);
            else b.Tri(i0, i2, i1);
        }

        /// <summary>A double-sided diamond leaf from basePt along axis (front faces toward hint).</summary>
        private static void LandLeafDiamond(B b, Vector3 basePt, Vector3 axis, Vector3 hint, float len, float halfW, Color cBase, Color cTip)
        {
            if (axis.sqrMagnitude < 1e-8f) axis = Vector3.forward;
            axis.Normalize();
            Vector3 wdir = Vector3.Cross(axis, hint);
            if (wdir.sqrMagnitude < 1e-6f) wdir = Vector3.Cross(axis, Vector3.up);
            if (wdir.sqrMagnitude < 1e-6f) wdir = Vector3.Cross(axis, Vector3.right);
            wdir.Normalize();
            Vector3 n = Vector3.Cross(wdir, axis).normalized;
            if (Vector3.Dot(n, hint) < 0f) n = -n;
            Vector3 mid = basePt + axis * (len * 0.42f) + n * (len * 0.04f);
            Vector3 p0 = basePt, p1 = mid + wdir * halfW, p2 = basePt + axis * len, p3 = mid - wdir * halfW;
            Color cMid = Color.Lerp(cBase, cTip, 0.4f);
            int f = b.Add(p0, n, cBase); b.Add(p1, n, cMid); b.Add(p2, n, cTip); b.Add(p3, n, cMid);
            LandTriFacing(b, f, f + 1, f + 2, n); LandTriFacing(b, f, f + 2, f + 3, n);
            int k = b.Add(p0, -n, cBase); b.Add(p1, -n, cMid); b.Add(p2, -n, cTip); b.Add(p3, -n, cMid);
            LandTriFacing(b, k, k + 1, k + 2, -n); LandTriFacing(b, k, k + 2, k + 3, -n);
        }

        /// <summary>A double-sided surface from a grid of points, with smooth finite-difference normals.</summary>
        private static void LandGrid(B b, Vector3[,] P, Color[,] C)
        {
            int R = P.GetLength(0), K = P.GetLength(1);
            var n = new Vector3[R, K];
            Vector3 lastN = Vector3.up;
            for (int i = 0; i < R; i++)
                for (int j = 0; j < K; j++)
                {
                    Vector3 du = P[i, Mathf.Min(j + 1, K - 1)] - P[i, Mathf.Max(j - 1, 0)];
                    Vector3 dv = P[Mathf.Min(i + 1, R - 1), j] - P[Mathf.Max(i - 1, 0), j];
                    Vector3 nn = Vector3.Cross(dv, du);
                    if (nn.sqrMagnitude > 1e-12f) { nn.Normalize(); lastN = nn; }
                    else nn = lastN;
                    n[i, j] = nn;
                }
            int f0 = b.V.Count;
            for (int i = 0; i < R; i++) for (int j = 0; j < K; j++) b.Add(P[i, j], n[i, j], C[i, j]);
            int k0 = b.V.Count;
            for (int i = 0; i < R; i++) for (int j = 0; j < K; j++) b.Add(P[i, j], -n[i, j], C[i, j]);
            for (int i = 0; i + 1 < R; i++)
                for (int j = 0; j + 1 < K; j++)
                {
                    int a = i * K + j, bq = a + 1, c = a + K, d = c + 1;
                    Vector3 want = n[i, j] + n[i, j + 1] + n[i + 1, j] + n[i + 1, j + 1];
                    LandTriFacing(b, f0 + a, f0 + c, f0 + bq, want); LandTriFacing(b, f0 + bq, f0 + c, f0 + d, want);
                    LandTriFacing(b, k0 + a, k0 + bq, k0 + c, -want); LandTriFacing(b, k0 + bq, k0 + d, k0 + c, -want);
                }
        }

        /// <summary>A tapered tube along a polyline (stems, rachises, pseudostems), radial normals.</summary>
        private static void LandTube(B b, List<Vector3> pts, float r0, float r1, Color c0, Color c1, float sway0, float sway1, int sides)
        {
            int n = pts.Count;
            if (n < 2) return;
            Vector3 avg = pts[n - 1] - pts[0];
            Vector3 refAxis = avg.sqrMagnitude > 1e-8f && Mathf.Abs(Vector3.Dot(avg.normalized, Vector3.forward)) > 0.9f ? Vector3.right : Vector3.forward;
            int start = b.V.Count;
            for (int i = 0; i < n; i++)
            {
                Vector3 tan = pts[Mathf.Min(i + 1, n - 1)] - pts[Mathf.Max(i - 1, 0)];
                if (tan.sqrMagnitude < 1e-10f) tan = Vector3.up;
                tan.Normalize();
                Vector3 N = Vector3.Cross(tan, refAxis);
                if (N.sqrMagnitude < 1e-8f) N = Vector3.Cross(tan, Vector3.up);
                if (N.sqrMagnitude < 1e-8f) N = Vector3.right;
                N.Normalize();
                Vector3 Bn = Vector3.Cross(N, tan).normalized;
                float t = i / (n - 1f);
                float r = Mathf.Lerp(r0, r1, t);
                Color col = Color.Lerp(c0, c1, t);
                col.a = Mathf.Lerp(sway0, sway1, t);
                for (int j = 0; j <= sides; j++)
                {
                    float a = j / (float)sides * Mathf.PI * 2f;
                    Vector3 radial = N * Mathf.Cos(a) + Bn * Mathf.Sin(a);
                    b.Add(pts[i] + radial * r, radial, col);
                }
            }
            int row = sides + 1;
            for (int i = 0; i + 1 < n; i++)
                for (int j = 0; j < sides; j++)
                {
                    int a = start + i * row + j, bb = a + 1, c = a + row, d = c + 1;
                    LandTriFacing(b, a, c, bb, b.N[a] + b.N[bb]);
                    LandTriFacing(b, bb, c, d, b.N[a] + b.N[bb]);
                }
        }

        private static List<Vector3> LandBezier(Vector3 p0, Vector3 p1, Vector3 p2, int count)
        {
            var list = new List<Vector3>(count);
            for (int i = 0; i < count; i++)
            {
                float t = i / (count - 1f), u = 1f - t;
                list.Add(p0 * (u * u) + p1 * (2f * u * t) + p2 * (t * t));
            }
            return list;
        }

        private static Color LandJitter(Color c, float amount)
        {
            Color.RGBToHSV(c, out float h, out float s, out float v);
            h = Mathf.Repeat(h + LandRange(-amount, amount) * 0.08f, 1f);
            s = Mathf.Clamp01(s * LandRange(1f - amount, 1f + amount * 0.5f));
            v = Mathf.Clamp01(v * LandRange(1f - amount * 0.6f, 1f + amount * 0.4f));
            var o = Color.HSVToRGB(h, s, v);
            o.a = c.a;
            return o;
        }

        private static float LandGroundY(IslandGenerator gen, Transform island, Vector3 world)
        {
            Vector3 l = island.InverseTransformPoint(world);
            return island.TransformPoint(new Vector3(l.x, gen.HeightAt(l.x, l.z), l.z)).y;
        }

        /// <summary>Is something solid (not the island, not moving, not under the ignored roots) inside this sphere?</summary>
        private static bool LandBlocked(Vector3 centre, float radius, Collider islandCol, Transform ignoreA, Transform ignoreB)
        {
            int count = Physics.OverlapSphereNonAlloc(centre, radius, LandOverlap, ~(1 << 2), QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                var c = LandOverlap[i];
                if (c == null || c == islandCol || IsIslandGround(c) || c is CharacterController) continue;
                if (c.attachedRigidbody != null && !c.attachedRigidbody.isKinematic) continue;
                if (ignoreA != null && c.transform.IsChildOf(ignoreA)) continue;
                if (ignoreB != null && c.transform.IsChildOf(ignoreB)) continue;
                return true;
            }
            return false;
        }

        /// <summary>Living foliage keeps every static flag except batching, which would freeze its rustle.</summary>
        private static void LandMakeLiving(GameObject go)
        {
            var flags = GameObjectUtility.GetStaticEditorFlags(go);
            GameObjectUtility.SetStaticEditorFlags(go, flags & ~StaticEditorFlags.BatchingStatic);
        }

        private static B LandFallingLeaf()
        {
            var b = new B();
            LandLeafDiamond(b, new Vector3(0f, 0f, -0.06f), Vector3.forward, Vector3.up, 0.15f, 0.045f, Color.white, Color.white);
            return b;
        }

        // =====================================================================
        // Tropical plants
        // =====================================================================

        private sealed class LandLeafSpec
        {
            public float Length = 0.6f, HalfWidth = 0.25f, Pitch = 20f, Droop = 50f, Cup = 0.1f, LobeBack, Wave;
            public int Rows = 12;
            public System.Func<float, float> Width = t => Mathf.Sin(Mathf.PI * t);
            public System.Func<int, float> EdgePull;   // row -> how far the edge is pulled in (lobes, slits, tears)
            public Color Base, Tip, Rib, Edge;
            public float Sway0 = 0.3f, Sway1 = 1f;
        }

        private sealed class LandPlantVariant
        {
            public int Species; // 0 monstera, 1 elephant ear, 2 banana, 3 fern
            public B Shape;
            public Mesh Mesh;
            public float Radius, Height;
            public Color Leaf;
        }

        /// <summary>
        /// A broad leaf from the origin along +Z: an arched, drooping midrib (lighter), a cupped blade five
        /// vertices across, optional basal lobes swept back, wavy edges and slits. Double-sided.
        /// </summary>
        private static B LandLeaf(LandLeafSpec s)
        {
            int R = Mathf.Max(2, s.Rows);
            float[] us = { -1f, -0.5f, 0f, 0.5f, 1f };
            var P = new Vector3[R + 1, 5];
            var C = new Color[R + 1, 5];
            Vector3 mid = Vector3.zero;
            float ds = s.Length / R;
            float th = s.Pitch * Mathf.Deg2Rad;
            for (int i = 0; i <= R; i++)
            {
                float t = i / (float)R;
                if (i > 0)
                {
                    th = (s.Pitch - s.Droop * ((i - 0.5f) / R)) * Mathf.Deg2Rad;
                    mid += new Vector3(0f, Mathf.Sin(th), Mathf.Cos(th)) * ds;
                }
                Vector3 T = new Vector3(0f, Mathf.Sin(th), Mathf.Cos(th));
                Vector3 up = new Vector3(0f, Mathf.Cos(th), -Mathf.Sin(th));
                float w = Mathf.Max(0.012f, s.HalfWidth * Mathf.Max(0f, s.Width(t)));
                float pull = s.EdgePull != null ? Mathf.Clamp01(s.EdgePull(i)) : 0f;
                Color along = Color.Lerp(s.Base, s.Tip, t);
                for (int j = 0; j < 5; j++)
                {
                    float u = us[j], au = Mathf.Abs(u);
                    float uu = u;
                    if (au > 0.99f) uu *= 1f - pull;
                    else if (au > 0.4f) uu *= 1f - pull * 0.35f;
                    float x = uu * w;
                    float yOff = -s.Cup * w * uu * uu + (au < 0.01f ? 0.012f : 0f) + s.Wave * w * Mathf.Sin(t * 23f + u * 1.7f) * au;
                    float back = s.LobeBack * s.Length * Mathf.Pow(1f - t, 5f) * au;
                    P[i, j] = mid + Vector3.right * x + up * yOff - T * back;
                    Color col = along;
                    if (au < 0.01f) col = Color.Lerp(col, s.Rib, 0.75f - 0.35f * t);
                    else if (au < 0.6f) col = Color.Lerp(col, s.Rib, 0.1f);
                    else col = Color.Lerp(col, s.Edge, 0.55f);
                    col.a = Mathf.Lerp(s.Sway0, s.Sway1, t) * (0.9f + 0.1f * au);
                    C[i, j] = col;
                }
            }
            var b = new B();
            LandGrid(b, P, C);
            return b;
        }

        private static List<LandPlantVariant> LandBuildPlantVariants()
        {
            var list = new List<LandPlantVariant>();
            int[] counts = { 5, 4, 4, 5 };
            string[] names = { "Monstera", "ElephantEar", "Banana", "Fern" };
            for (int sp = 0; sp < 4; sp++)
                for (int i = 0; i < counts[sp]; i++)
                {
                    Color leaf;
                    B b;
                    switch (sp)
                    {
                        case 0: b = LandMonstera(out leaf); break;
                        case 1: b = LandElephantEar(out leaf); break;
                        case 2: b = LandBanana(out leaf); break;
                        default: b = LandFern(out leaf); break;
                    }
                    float rad = 0.2f, hgt = 0.2f;
                    foreach (var v in b.V)
                    {
                        rad = Mathf.Max(rad, new Vector2(v.x, v.z).magnitude);
                        hgt = Mathf.Max(hgt, v.y);
                    }
                    list.Add(new LandPlantVariant
                    {
                        Species = sp, Shape = b, Radius = rad, Height = hgt, Leaf = leaf,
                        Mesh = SaveMesh(b.ToMesh(names[sp]), names[sp]),
                    });
                }
            return list;
        }

        /// <summary>Monstera: arching stems, big glossy deep-green leaves with deep slits between the lobes.</summary>
        private static B LandMonstera(out Color leaf)
        {
            var b = new B();
            Color baseC = LandJitter(new Color(0.10f, 0.31f, 0.12f), 0.15f), tipC = LandJitter(new Color(0.17f, 0.44f, 0.17f), 0.15f);
            var rib = new Color(0.42f, 0.60f, 0.28f);
            Color edge = baseC * 0.8f; edge.a = 1f;
            var stem0 = new Color(0.20f, 0.36f, 0.14f);
            var stem1 = new Color(0.30f, 0.50f, 0.20f);
            int n = LandInt(6, 10);
            for (int k = 0; k < n; k++)
            {
                float yaw = k / (float)n * 360f + LandRange(-18f, 18f);
                Vector3 dir = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
                bool inner = k % 3 == 0;
                float reach = inner ? LandRange(0.12f, 0.3f) : LandRange(0.3f, 0.6f);
                float hgt = inner ? LandRange(0.7f, 1.1f) : LandRange(0.35f, 0.8f);
                Vector3 p0 = dir * 0.04f, p1 = dir * (reach * 0.15f) + Vector3.up * (hgt * 0.75f), p2 = dir * reach + Vector3.up * hgt;
                LandTube(b, LandBezier(p0, p1, p2, 7), 0.022f, 0.013f, stem0, stem1, 0f, 0.3f, 5);
                float L = LandRange(0.42f, 0.72f) * (inner ? 0.85f : 1f);
                int slitOff = LandInt(0, 3);
                var spec = new LandLeafSpec
                {
                    Length = L, HalfWidth = L * 0.44f, Pitch = LandRange(15f, 40f), Droop = LandRange(55f, 85f), Cup = 0.14f, LobeBack = 0.16f, Rows = 16,
                    Width = t => Mathf.Pow(Mathf.Max(0f, Mathf.Sin(Mathf.PI * Mathf.Lerp(0.22f, 1f, t))), 0.65f),
                    EdgePull = i => (i >= 3 && i <= 13 && (i + slitOff) % 3 == 0) ? 0.6f : 0f,
                    Base = baseC, Tip = tipC, Rib = rib, Edge = edge, Sway0 = 0.3f, Sway1 = 0.85f,
                };
                b.Append(LandLeaf(spec), Matrix4x4.TRS(p2, Quaternion.Euler(0f, yaw, LandRange(-12f, 12f)), Vector3.one), Color.white);
            }
            leaf = tipC;
            return b;
        }

        /// <summary>Elephant ear: tall upright stems, huge arrow-shaped leaves hanging tip-down, pale veins.</summary>
        private static B LandElephantEar(out Color leaf)
        {
            var b = new B();
            Color baseC = LandJitter(new Color(0.22f, 0.48f, 0.19f), 0.15f), tipC = LandJitter(new Color(0.32f, 0.58f, 0.22f), 0.15f);
            var rib = new Color(0.72f, 0.82f, 0.55f);
            Color edge = baseC * 0.85f; edge.a = 1f;
            var stem0 = new Color(0.30f, 0.33f, 0.20f);
            var stem1 = new Color(0.36f, 0.48f, 0.22f);
            int n = LandInt(3, 7);
            for (int k = 0; k < n; k++)
            {
                float yaw = k / (float)n * 360f + LandRange(-25f, 25f);
                Vector3 dir = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
                float lean = LandRange(8f, 28f) * Mathf.Deg2Rad;
                float hgt = LandRange(0.8f, 1.6f);
                Vector3 p0 = dir * 0.05f, p2 = dir * (hgt * Mathf.Tan(lean)) + Vector3.up * hgt;
                Vector3 p1 = (p0 + p2) * 0.5f + Vector3.up * 0.1f - dir * 0.05f;
                LandTube(b, LandBezier(p0, p1, p2, 8), 0.03f, 0.018f, stem0, stem1, 0f, 0.35f, 6);
                float L = LandRange(0.7f, 1.15f);
                var spec = new LandLeafSpec
                {
                    Length = L, HalfWidth = L * 0.38f, Pitch = LandRange(-12f, 12f), Droop = LandRange(30f, 55f), Cup = 0.06f, LobeBack = 0.3f, Wave = 0.05f, Rows = 14,
                    Width = t => t < 0.15f ? Mathf.Lerp(0.8f, 1f, t / 0.15f) : Mathf.Pow(Mathf.Max(0f, 1f - (t - 0.15f) / 0.85f), 0.8f),
                    Base = baseC, Tip = tipC, Rib = rib, Edge = edge, Sway0 = 0.35f, Sway1 = 1f,
                };
                b.Append(LandLeaf(spec), Matrix4x4.TRS(p2, Quaternion.Euler(0f, yaw, LandRange(-10f, 10f)), Vector3.one), Color.white);
            }
            leaf = tipC;
            return b;
        }

        /// <summary>Banana: a fleshy pseudostem with long paddle leaves arching over, torn here and there, the odd dry leaf.</summary>
        private static B LandBanana(out Color leaf)
        {
            var b = new B();
            float h = LandRange(1.3f, 2.2f);
            Vector3 lean = new Vector3(LandRange(-0.12f, 0.12f), 0f, LandRange(-0.12f, 0.12f));
            Vector3 topP = Vector3.up * h + lean;
            LandTube(b, LandBezier(Vector3.zero, Vector3.up * (h * 0.5f), topP, 6), 0.13f, 0.085f,
                new Color(0.32f, 0.40f, 0.20f), new Color(0.42f, 0.56f, 0.24f), 0f, 0.25f, 7);
            Color baseC = LandJitter(new Color(0.30f, 0.54f, 0.18f), 0.12f), tipC = LandJitter(new Color(0.44f, 0.68f, 0.25f), 0.12f);
            var rib = new Color(0.74f, 0.80f, 0.46f);
            var edge = new Color(0.50f, 0.58f, 0.22f);
            int n = LandInt(5, 9);
            for (int k = 0; k < n; k++)
            {
                float yaw = k * 137.5f + LandRange(-15f, 15f);
                Vector3 dir = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
                Vector3 at = Vector3.Lerp(Vector3.zero, topP, Mathf.Lerp(0.88f, 1f, k / (float)n)) + dir * 0.05f;
                var tears = new HashSet<int>();
                int nt = LandInt(1, 5);
                for (int i = 0; i < nt; i++) tears.Add(LandInt(4, 17));
                var spec = new LandLeafSpec
                {
                    Length = LandRange(1.3f, 2.1f), HalfWidth = LandRange(0.17f, 0.25f), Pitch = LandRange(45f, 78f), Droop = LandRange(105f, 150f), Cup = 0.05f, Rows = 18,
                    Width = t => t < 0.08f ? 0.08f : Mathf.Pow(Mathf.Max(0f, Mathf.Sin(Mathf.PI * Mathf.Lerp(0.03f, 0.97f, (t - 0.08f) / 0.92f))), 0.3f),
                    EdgePull = i => tears.Contains(i) ? 0.55f : 0f,
                    Base = baseC, Tip = tipC, Rib = rib, Edge = edge, Sway0 = 0.25f, Sway1 = 1f,
                };
                b.Append(LandLeaf(spec), Matrix4x4.TRS(at, Quaternion.Euler(0f, yaw, LandRange(-8f, 8f)), Vector3.one), Color.white);
            }
            if (LandR01() < 0.45f)
            {
                // An old leaf, dry and hanging against the stem.
                float yaw = LandRange(0f, 360f);
                var dry = new LandLeafSpec
                {
                    Length = LandRange(0.9f, 1.3f), HalfWidth = 0.12f, Pitch = -55f, Droop = 15f, Cup = 0.02f, Rows = 10,
                    Width = t => Mathf.Pow(Mathf.Max(0f, Mathf.Sin(Mathf.PI * Mathf.Lerp(0.05f, 0.95f, t))), 0.5f),
                    Base = new Color(0.52f, 0.42f, 0.22f), Tip = new Color(0.62f, 0.50f, 0.28f), Rib = new Color(0.66f, 0.56f, 0.34f), Edge = new Color(0.45f, 0.35f, 0.18f),
                    Sway0 = 0.2f, Sway1 = 0.5f,
                };
                b.Append(LandLeaf(dry), Matrix4x4.TRS(topP * 0.85f + Quaternion.Euler(0f, yaw, 0f) * Vector3.forward * 0.12f, Quaternion.Euler(0f, yaw, 0f), Vector3.one), Color.white);
            }
            // A young leaf still rolled up, standing out of the top.
            LandTube(b, LandBezier(topP, topP + Vector3.up * 0.3f, topP + Vector3.up * 0.6f + lean, 5), 0.04f, 0.008f,
                new Color(0.42f, 0.66f, 0.26f), new Color(0.56f, 0.78f, 0.34f), 0.25f, 0.5f, 5);
            leaf = tipC;
            return b;
        }

        /// <summary>Fern: a rosette of arching fronds, each a rachis lined with small pinnae.</summary>
        private static B LandFern(out Color leaf)
        {
            var b = new B();
            Color pBase = LandJitter(new Color(0.18f, 0.44f, 0.16f), 0.15f), pTip = LandJitter(new Color(0.42f, 0.66f, 0.24f), 0.15f);
            int n = LandInt(10, 17);
            for (int k = 0; k < n; k++)
            {
                float yaw = k / (float)n * 360f + LandRange(-12f, 12f);
                float L = LandRange(0.55f, 1.0f);
                float pitch = LandRange(35f, 70f), droop = LandRange(70f, 120f);
                const int R = 14;
                var pts = new List<Vector3>(R + 1);
                Vector3 p = Vector3.zero;
                pts.Add(p);
                for (int i = 1; i <= R; i++)
                {
                    float th = (pitch - droop * ((i - 0.5f) / R)) * Mathf.Deg2Rad;
                    p += new Vector3(0f, Mathf.Sin(th), Mathf.Cos(th)) * (L / R);
                    pts.Add(p);
                }
                var fb = new B();
                LandTube(fb, pts, 0.012f, 0.004f, new Color(0.24f, 0.36f, 0.14f), new Color(0.30f, 0.48f, 0.18f), 0.05f, 0.6f, 4);
                for (int i = 1; i <= R; i++)
                {
                    float t = i / (float)R;
                    Vector3 T = (pts[i] - pts[i - 1]).normalized;
                    float sw = Mathf.Lerp(0.05f, 0.6f, t);
                    for (int s = -1; s <= 1; s += 2)
                    {
                        float len = 0.035f + L * 0.2f * Mathf.Pow(Mathf.Max(0f, Mathf.Sin(Mathf.PI * Mathf.Lerp(0.1f, 1f, t))), 0.8f) * (1f - 0.35f * t);
                        Vector3 dir = (Vector3.right * (s * 0.85f) + T * 0.55f + Vector3.down * 0.15f).normalized;
                        Color cb = Color.Lerp(pBase, pTip, t * 0.6f); cb.a = sw;
                        Color ct = Color.Lerp(pBase, pTip, 0.4f + t * 0.6f); ct.a = Mathf.Min(1f, sw + 0.1f);
                        LandLeafDiamond(fb, pts[i], dir, Vector3.up, len, len * 0.2f, cb, ct);
                    }
                }
                b.Append(fb, Matrix4x4.TRS(Vector3.zero, Quaternion.Euler(0f, yaw, 0f), Vector3.one), Color.white);
            }
            leaf = pTip;
            return b;
        }

        private static void LandBuildPlants(IslandGenerator gen, Transform island, Collider islandCol, Transform nature, Mats m, Material leafMat,
            List<LandPlantVariant> variants, Mesh fxLeaf, Material fxLeafMat, out int broad, out int ferns)
        {
            broad = 0; ferns = 0;
            var bySpecies = new List<LandPlantVariant>[4];
            for (int i = 0; i < 4; i++) bySpecies[i] = new List<LandPlantVariant>();
            foreach (var v in variants) bySpecies[v.Species].Add(v);
            var placed = new List<(Vector3 p, float r)>();

            // ---- Cluster centres: beside the paths, around the huts, at the cliff feet.
            var centres = new List<(Vector3 p, int ctx)>();
            var pp = gen.pathPoints ?? new Vector2[0];
            for (int i = 0; i + 1 < pp.Length; i++)
            {
                Vector2 a = pp[i], bpt = pp[i + 1];
                if (float.IsNaN(a.x) || float.IsNaN(bpt.x)) continue;
                float len = Vector2.Distance(a, bpt);
                if (len < 0.5f) continue;
                Vector2 d = (bpt - a) / len, perp = new Vector2(-d.y, d.x);
                for (float s = 1.5f; s < len; s += 3.2f)
                    for (int side = -1; side <= 1; side += 2)
                    {
                        if (LandR01() > 0.5f) continue;
                        Vector2 q = a + d * s + perp * (side * (gen.pathWidth * 0.5f + LandRange(1.4f, 2.6f)));
                        if (q.magnitude > CoreR(gen)) continue; // tropical clusters stay round the village (old island)
                        centres.Add((island.TransformPoint(new Vector3(q.x, 0f, q.y)), 0));
                    }
            }
            var huts = new List<Vector3>();
            var villageGo = GameObject.Find("Village");
            if (villageGo != null)
                foreach (Transform ch in villageGo.transform)
                    if (ch.name.Contains("Hut")) huts.Add(ch.position);
            if (huts.Count == 0)
                foreach (var h in new[] { new Vector2(-4f, -31f), new Vector2(6f, -32.5f), new Vector2(-12f, -27f) })
                    huts.Add(island.TransformPoint(new Vector3(h.x, 0f, h.y)));
            foreach (var h in huts)
                for (int i = 0; i < 4; i++)
                {
                    float a = LandRange(0f, Mathf.PI * 2f), r = LandRange(4.6f, 5.8f);
                    centres.Add((h + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * r, 1));
                }
            foreach (var c in LandColumns)
            {
                if (!c.Front && !c.Foot) continue;
                int k = c.Foot ? 1 : 3;
                for (int i = 0; i < k; i++)
                {
                    float ang = LandRange(0.12f, 0.88f) * Mathf.PI;
                    Vector3 foot = c.Surface(ang, c.GroundLocal);
                    centres.Add((c.ToWorld(foot + new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang)) * LandRange(1.6f, 3.4f)), 2));
                }
            }
            for (int i = centres.Count - 1; i > 0; i--)
            {
                int j = LandInt(0, i + 1);
                var tmp = centres[i]; centres[i] = centres[j]; centres[j] = tmp;
            }

            // ---- Species mix per place: path edges favour monstera, huts bananas, cliff feet elephant ears and ferns.
            float[][] mix = { new[] { 0.45f, 0.35f, 0.2f }, new[] { 0.35f, 0.25f, 0.4f }, new[] { 0.3f, 0.35f, 0.35f } };
            const int maxBroad = 100, maxFerns = 36;
            foreach (var (centre, ctx) in centres)
            {
                if (broad >= maxBroad && ferns >= maxFerns) break;
                int nb = LandInt(2, 5);
                for (int i = 0; i < nb && broad < maxBroad; i++)
                {
                    float roll = LandR01();
                    int sp = roll < mix[ctx][0] ? 0 : roll < mix[ctx][0] + mix[ctx][1] ? 1 : 2;
                    if (LandPlacePlant(gen, island, islandCol, nature, leafMat, bySpecies[sp], centre, 1.8f, placed, fxLeaf, fxLeafMat)) broad++;
                }
                int nf = ctx == 2 ? LandInt(1, 4) : LandInt(0, 3);
                for (int i = 0; i < nf && ferns < maxFerns; i++)
                    if (LandPlacePlant(gen, island, islandCol, nature, m.FoliageThin, bySpecies[3], centre, 2.2f, placed, fxLeaf, fxLeafMat)) ferns++;
            }

            // ---- Top up around the village if the clusters came out thin.
            Vector3 village = island.TransformPoint(new Vector3(LandVillage.x, 0f, LandVillage.y));
            for (int attempt = 0; attempt < 900 && (broad < 70 || ferns < 24); attempt++)
            {
                float a = LandRange(0f, Mathf.PI * 2f), r = LandRange(6f, 32f);
                Vector3 c = village + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * r;
                if (broad < 70)
                {
                    if (LandPlacePlant(gen, island, islandCol, nature, leafMat, bySpecies[LandInt(0, 3)], c, 0.5f, placed, fxLeaf, fxLeafMat)) broad++;
                }
                else if (LandPlacePlant(gen, island, islandCol, nature, m.FoliageThin, bySpecies[3], c, 0.5f, placed, fxLeaf, fxLeafMat)) ferns++;
            }
        }

        private static bool LandPlacePlant(IslandGenerator gen, Transform island, Collider islandCol, Transform nature, Material mat,
            List<LandPlantVariant> pool, Vector3 centre, float spread, List<(Vector3 p, float r)> placed, Mesh fxLeaf, Material fxLeafMat)
        {
            if (pool.Count == 0) return false;
            var v = pool[LandInt(0, pool.Count)];
            float scale = LandRange(0.8f, 1.25f);
            float radius = v.Radius * scale;
            for (int tries = 0; tries < 3; tries++)
            {
                float a = LandRange(0f, Mathf.PI * 2f), r = Mathf.Sqrt(LandR01()) * spread;
                Vector3 w = centre + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * r;
                Vector3 lp = island.InverseTransformPoint(w);
                float h = gen.HeightAt(lp.x, lp.z);
                if (h < gen.beachHeight + 0.25f) continue;
                Vector3 lp3 = new Vector3(lp.x, h, lp.z);
                if (Slope(gen, lp3) > 0.38f) continue;
                if (gen.PathDistance(new Vector2(lp.x, lp.z)) < gen.pathWidth * 0.5f + radius * 0.6f + 0.35f) continue;
                Vector3 p = island.TransformPoint(lp3);
                if (IsReserved(p, radius * 0.4f)) continue;
                if (LandInsideCliff(p, 0.3f)) continue;
                bool crowded = false;
                foreach (var (q, qr) in placed)
                {
                    float need = (qr + radius) * 0.55f;
                    if ((q - p).sqrMagnitude < need * need) { crowded = true; break; }
                }
                if (crowded) continue;
                if (LandBlocked(p + Vector3.up * 0.75f, Mathf.Min(0.5f, radius * 0.5f), islandCol, null, null)) continue;

                string name = v.Species == 3 ? "Fern" : "Tropical Plant";
                var t = MeshObj(name, nature, v.Mesh, mat, Vector3.zero, Quaternion.identity, Vector3.one, outline: v.Species != 3);
                t.position = p - Vector3.up * 0.05f;
                t.rotation = Quaternion.Euler(0f, LandRange(0f, 360f), 0f);
                t.localScale = Vector3.one * scale;
                LandMakeLiving(t.gameObject);
                var fi = t.gameObject.AddComponent<FoliageInteraction>();
                fi.kind = FoliageInteraction.Kind.Bush;
                fi.radius = Mathf.Max(0.3f, radius * 0.8f);
                fi.height = Mathf.Max(0.3f, v.Height * scale);
                fi.canopyHeight = fi.height * 0.6f;
                fi.leafColor = new Color(v.Leaf.r, v.Leaf.g, v.Leaf.b, 1f);
                fi.petalColor = new Color(1f, 1f, 1f, 0f);
                fi.leafMesh = fxLeaf;
                fi.leafMaterial = fxLeafMat;
                fi.maxTilt = v.Species == 2 ? 5f : 9f;
                placed.Add((p, radius));
                return true;
            }
            return false;
        }

        // =====================================================================
        // Palms
        // =====================================================================

        private sealed class LandPalmVariant
        {
            public Mesh Mesh;
            public float Radius, Height, CrownY;
            public Color Leaf;
            public Vector3 TrunkBend, Crown; // mesh-space trunk curve for climbing (FoliageInteraction.climbable)
        }

        private static List<LandPalmVariant> LandBuildPalmVariants()
        {
            var list = new List<LandPalmVariant>();
            for (int i = 0; i < 7; i++)
            {
                float h = Mathf.Lerp(5.2f, 8f, i / 6f) * LandRange(0.95f, 1.05f);
                float lean = LandRange(0.18f, 0.42f);
                var b = LandPalmMesh(h, lean, out Vector3 crown, out Color leaf);
                // The trunk is a cubic curve (LandPalmMesh's P0..P3); climbing uses the closest quadratic, whose
                // control point is (3(P1 + P2) - P0 - P3) / 4 = (0, 0.485 h, 0.9325 h lean).
                var bendPoint = new Vector3(0f, 0.485f * h, 0.9325f * h * lean);
                float rad = 0.5f, top = h;
                foreach (var v in b.V)
                {
                    rad = Mathf.Max(rad, new Vector2(v.x, v.z).magnitude);
                    top = Mathf.Max(top, v.y);
                }
                list.Add(new LandPalmVariant { Mesh = SaveMesh(b.ToMesh("CoconutPalm"), "CoconutPalm"), Radius = rad, Height = top, CrownY = crown.y, Leaf = leaf, TrunkBend = bendPoint, Crown = crown });
            }
            return list;
        }

        private static Vector3 LandCubic(Vector3 a, Vector3 b, Vector3 c, Vector3 d, float t)
        {
            float u = 1f - t;
            return a * (u * u * u) + b * (3f * u * u * t) + c * (3f * u * t * t) + d * (t * t * t);
        }

        /// <summary>
        /// A coconut palm leaning toward local +Z: a curved trunk that leans out then turns up, ringed with leaf
        /// scars and flared at the root; a crown of drooping pinnate fronds (young ones upright, old ones hanging
        /// and yellowing) and a cluster of coconuts.
        /// </summary>
        private static B LandPalmMesh(float h, float leanFrac, out Vector3 crown, out Color leafCol)
        {
            var b = new B();
            Vector3 fwd = Vector3.forward, up = Vector3.up;
            Vector3 P0 = Vector3.zero;
            Vector3 P1 = fwd * (h * leanFrac * 0.55f) + up * (h * 0.3f);
            Vector3 P2 = fwd * (h * leanFrac) + up * (h * 0.68f);
            Vector3 P3 = fwd * (h * leanFrac * 0.92f) + up * h;
            const int sides = 10;
            int rings = Mathf.Max(24, Mathf.RoundToInt(h / 0.11f));
            var light = new Color(0.58f, 0.51f, 0.41f);
            var lightTop = new Color(0.50f, 0.44f, 0.30f);
            var scar = new Color(0.36f, 0.30f, 0.24f);
            int start = b.V.Count;
            for (int k = 0; k <= rings; k++)
            {
                float t = k / (float)rings;
                Vector3 pos = LandCubic(P0, P1, P2, P3, t);
                Vector3 tan = LandCubic(P0, P1, P2, P3, Mathf.Min(1f, t + 0.01f)) - LandCubic(P0, P1, P2, P3, Mathf.Max(0f, t - 0.01f));
                if (tan.sqrMagnitude < 1e-10f) tan = up;
                tan.Normalize();
                Vector3 N = Vector3.Cross(tan, Vector3.right);
                if (N.sqrMagnitude < 1e-8f) N = Vector3.forward;
                N.Normalize();
                Vector3 Bn = Vector3.Cross(N, tan).normalized;
                float radius = Mathf.Lerp(0.27f, 0.16f, Mathf.Pow(t, 0.6f)) * (1f + 0.45f * Mathf.Pow(Mathf.Max(0f, 1f - t * 9f), 2f));
                bool isScar = k % 2 == 0 && t > 0.03f;
                float r = radius * (isScar ? 0.93f : 1f);
                Color col = isScar ? scar : Color.Lerp(light, lightTop, t);
                col *= 0.94f + 0.12f * Mathf.PerlinNoise(k * 0.37f, 3.1f);
                col.a = 0.22f * t * t;
                for (int j = 0; j <= sides; j++)
                {
                    float a = j / (float)sides * Mathf.PI * 2f;
                    Vector3 radial = N * Mathf.Cos(a) + Bn * Mathf.Sin(a);
                    b.Add(pos + radial * r, radial, col);
                }
            }
            int row = sides + 1;
            for (int k = 0; k < rings; k++)
                for (int j = 0; j < sides; j++)
                {
                    int a = start + k * row + j, bb = a + 1, c = a + row, d = c + 1;
                    LandTriFacing(b, a, c, bb, b.N[a] + b.N[bb]);
                    LandTriFacing(b, bb, c, d, b.N[a] + b.N[bb]);
                }
            crown = P3;
            const float crownSway = 0.22f;

            // Boss of old frond bases where the crown meets the trunk.
            b.Append(PM.Blob(LandRange(0f, 50f), new Color(0.46f, 0.40f, 0.24f), new Color(0.30f, 0.24f, 0.15f), 0.25f, 1),
                Matrix4x4.TRS(crown + up * 0.02f, Quaternion.identity, new Vector3(0.3f, 0.36f, 0.3f)), Sway(crownSway));

            // Coconuts.
            int nuts = LandInt(3, 7);
            for (int i = 0; i < nuts; i++)
            {
                float a = i / (float)nuts * Mathf.PI * 2f + LandRange(-0.3f, 0.3f);
                bool green = LandR01() < 0.5f;
                Color top = green ? new Color(0.42f, 0.50f, 0.16f) : new Color(0.48f, 0.36f, 0.18f);
                Color bot = green ? new Color(0.28f, 0.36f, 0.10f) : new Color(0.30f, 0.21f, 0.11f);
                float s = LandRange(0.15f, 0.2f);
                b.Append(PM.Blob(LandRange(0f, 50f), top, bot, 0.08f, 1),
                    Matrix4x4.TRS(crown + new Vector3(Mathf.Cos(a) * 0.22f, -0.25f - LandRange(0f, 0.12f), Mathf.Sin(a) * 0.22f), Quaternion.Euler(LandRange(0f, 360f), LandRange(0f, 360f), 0f), new Vector3(s, s * 1.1f, s)),
                    Sway(crownSway));
            }

            // Fronds.
            int fronds = LandInt(9, 13);
            int old = LandInt(0, 3);
            leafCol = new Color(0.34f, 0.60f, 0.22f);
            float lenScale = Mathf.Lerp(2.3f, 3.3f, Mathf.InverseLerp(5f, 8f, h));
            for (int f = 0; f < fronds; f++)
            {
                float yaw = f / (float)fronds * 360f + LandRange(-10f, 10f);
                Quaternion yr = Quaternion.Euler(0f, yaw, 0f);
                Vector3 fdir = yr * Vector3.forward, side = yr * Vector3.right;
                int kind = f < old ? 2 : (f % 3 == 0 ? 0 : 1); // 0 young, 1 mature, 2 old
                float L = lenScale * LandRange(0.85f, 1.1f) * (kind == 0 ? 0.8f : kind == 2 ? 0.85f : 1f);
                float th0 = kind == 0 ? LandRange(50f, 68f) : kind == 1 ? LandRange(12f, 35f) : LandRange(-35f, -10f);
                float droop = kind == 0 ? LandRange(30f, 55f) : kind == 1 ? LandRange(70f, 110f) : LandRange(25f, 45f);
                Color cBase, cTip;
                if (kind == 0) { cBase = new Color(0.40f, 0.64f, 0.24f); cTip = new Color(0.52f, 0.74f, 0.30f); }
                else if (kind == 1) { cBase = LandJitter(new Color(0.18f, 0.40f, 0.14f), 0.12f); cTip = LandJitter(new Color(0.36f, 0.62f, 0.22f), 0.12f); }
                else { cBase = new Color(0.60f, 0.52f, 0.24f); cTip = new Color(0.52f, 0.40f, 0.20f); }
                if (kind == 1) leafCol = cTip;

                const int R = 16;
                var pts = new List<Vector3>(R + 1);
                Vector3 p = crown + fdir * 0.08f;
                pts.Add(p);
                for (int i = 1; i <= R; i++)
                {
                    float t = (i - 0.5f) / R;
                    float th = (th0 - droop * Mathf.Pow(t, 1.3f)) * Mathf.Deg2Rad;
                    p += (fdir * Mathf.Cos(th) + up * Mathf.Sin(th)) * (L / R);
                    pts.Add(p);
                }
                Color rib0 = Color.Lerp(cBase, new Color(0.55f, 0.52f, 0.30f), 0.5f), rib1 = cTip;
                LandTube(b, pts, 0.035f, 0.008f, rib0, rib1, crownSway, 1f, 4);
                float lmax = LandRange(0.5f, 0.7f) * (L / 3f) + 0.1f;
                for (int i = 1; i <= R; i++)
                {
                    Vector3 T = (pts[i] - pts[i - 1]).normalized;
                    for (int half = 0; half < 2; half++)
                    {
                        float t = (i - 0.5f * half) / R;
                        if (t < 0.06f) continue;
                        Vector3 at = Vector3.Lerp(pts[i - 1], pts[i], half == 0 ? 1f : 0.5f);
                        float sw = Mathf.Clamp01(crownSway + (1f - crownSway) * t);
                        for (int s = -1; s <= 1; s += 2)
                        {
                            float len = lmax * Mathf.Pow(Mathf.Max(0f, Mathf.Sin(Mathf.PI * Mathf.Lerp(0.12f, 1f, t))), 0.6f) * (1f - 0.3f * t) + 0.06f;
                            if (kind == 2 && LandR01() < 0.2f) continue; // ragged old frond
                            Vector3 dir = (side * (s * 0.82f) + T * 0.55f + Vector3.down * (0.35f * (0.4f + t) + (kind == 2 ? 0.4f : 0f))).normalized;
                            float wid = 0.055f * (1f - 0.4f * t) + 0.015f;
                            Color cb = Color.Lerp(cBase, cTip, t * 0.7f); cb.a = sw;
                            Color ct = Color.Lerp(cBase, cTip, 0.3f + 0.7f * t) * 1.08f; ct.a = Mathf.Min(1f, sw + 0.05f);
                            LandLeafDiamond(b, at, dir, Vector3.up, len, wid, cb, ct);
                        }
                    }
                }
            }
            return b;
        }

        private static int LandBuildPalms(IslandGenerator gen, Transform island, Collider islandCol, Transform nature, Mats m,
            List<LandPalmVariant> variants, Mesh fxLeaf, Material fxLeafMat)
        {
            if (variants.Count == 0) return 0;
            // Existing palms (the main builder's beach palms, sea-stack palms are far away anyway).
            var existing = new List<Vector3>();
            foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsSortMode.None))
                if (t.name == "Palm") existing.Add(t.position);
            var mine = new List<Vector3>();
            Vector3 village = island.TransformPoint(new Vector3(-1f, 0f, -29f));
            Vector3 dockLocal = island.InverseTransformPoint(HomeDockShore(gen, island));
            Vector3 dockDirLocal = island.InverseTransformDirection(HomeDockDir(island));
            Vector2 lc = gen.LandCentreLocal;
            int beach = 0, near = 0;
            const int beachMax = 15, nearMax = 7;
            for (int attempt = 0; attempt < 4000 && (beach < beachMax || near < nearMax); attempt++)
            {
                bool wantBeach = beach < beachMax && (near >= nearMax || LandR01() < 0.7f);
                Vector3 lp;
                if (wantBeach)
                {
                    // Round the land's centre, across the band the (wobbly) beaches lie in.
                    float a = LandRange(0f, Mathf.PI * 2f), r = gen.LandRadius * LandRange(0.68f, 1.2f);
                    lp = new Vector3(lc.x + Mathf.Cos(a) * r, 0f, lc.y + Mathf.Sin(a) * r);
                }
                else
                {
                    Vector3 vl = island.InverseTransformPoint(village);
                    float a = LandRange(0f, Mathf.PI * 2f), r = LandRange(8f, 22f);
                    lp = new Vector3(vl.x + Mathf.Cos(a) * r, 0f, vl.z + Mathf.Sin(a) * r);
                }
                float h = gen.HeightAt(lp.x, lp.z);
                if (wantBeach) { if (h < gen.beachHeight - 0.3f || h > gen.beachHeight + 1.8f) continue; }
                else if (h < gen.beachHeight + 0.1f || h > 6f) continue;
                lp.y = h;
                if (Slope(gen, lp) > 0.35f) continue;
                if (gen.PathDistance(new Vector2(lp.x, lp.z)) < gen.pathWidth * 0.5f + 1.4f) continue;
                // The dock and the sailing lane out of the bay.
                Vector3 fromDock = lp - dockLocal; fromDock.y = 0f;
                float along = Vector3.Dot(fromDock, dockDirLocal);
                if (along > -10f && (fromDock - dockDirLocal * along).magnitude < 12f) continue;
                Vector3 p = island.TransformPoint(lp);
                if (IsReserved(p, 1.5f)) continue;
                if (LandInsideCliff(p, 2f)) continue;
                bool close = false;
                foreach (var q in existing) if (new Vector2(q.x - p.x, q.z - p.z).sqrMagnitude < 5.5f * 5.5f) { close = true; break; }
                if (!close) foreach (var q in mine) if (new Vector2(q.x - p.x, q.z - p.z).sqrMagnitude < 4.8f * 4.8f) { close = true; break; }
                if (close) continue;
                if (LandBlocked(p + Vector3.up * 1.2f, 0.7f, islandCol, null, null)) continue;

                // Beach palms lean out over the sand toward the sea.
                Vector3 leanDir;
                if (wantBeach)
                {
                    Vector3 outward = new Vector3(lp.x - lc.x, 0f, lp.z - lc.y).normalized;
                    leanDir = Quaternion.Euler(0f, LandRange(-35f, 35f), 0f) * outward;
                }
                else leanDir = Quaternion.Euler(0f, LandRange(0f, 360f), 0f) * Vector3.forward;
                var v = variants[LandInt(0, variants.Count)];
                float s = LandRange(0.9f, 1.1f);
                var palm = MeshObj("Palm", nature, v.Mesh, m.FoliageThin, Vector3.zero, Quaternion.identity, Vector3.one, outline: false);
                palm.position = p - Vector3.up * 0.2f;
                palm.rotation = Quaternion.LookRotation(island.TransformDirection(leanDir), Vector3.up);
                palm.localScale = Vector3.one * s;
                var cap = palm.gameObject.AddComponent<CapsuleCollider>();
                cap.radius = 0.3f;
                cap.height = 2.2f;
                cap.center = new Vector3(0f, 1.1f, 0.15f);
                LandMakeLiving(palm.gameObject);
                var fi = palm.gameObject.AddComponent<FoliageInteraction>();
                fi.kind = FoliageInteraction.Kind.Palm;
                fi.radius = v.Radius * s;
                fi.height = v.Height * s;
                fi.canopyHeight = v.CrownY * s * 0.95f;
                fi.trunkRadius = 0.26f * s;
                fi.leafColor = new Color(v.Leaf.r, v.Leaf.g, v.Leaf.b, 1f);
                fi.petalColor = new Color(1f, 1f, 1f, 0f);
                fi.leafMesh = fxLeaf;
                fi.leafMaterial = fxLeafMat;
                fi.maxTilt = 3f;
                fi.gustLeafChance = 0.12f;
                // Climbable: Asa shins up the leaning trunk and perches on the crown.
                fi.climbable = true;
                fi.trunkBend = v.TrunkBend;
                fi.trunkTop = v.Crown;
                fi.perchPoint = v.Crown + Vector3.up * 0.1f;
                mine.Add(p);
                if (wantBeach) beach++; else near++;
            }
            return beach + near;
        }
    }
}

using System.Collections.Generic;
using GodsRhythm.Game;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using B = GodsRhythm.EditorTools.ProceduralMeshes.Builder;
using PM = GodsRhythm.EditorTools.ProceduralMeshes;

namespace GodsRhythm.EditorTools
{
    // Scenery module: distant sea stacks and a small palm islet on the horizon, built from stratified,
    // creviced rock columns with mossy green caps. They use a copy of the rock material with the Toon
    // shader's realistic rock layer (_Strata) turned on, and sit in the fog so they read as hazy and far.
    // The east (+x) sailing lane from the dock is kept open.
    public static partial class PrototypeSceneBuilder
    {
        private sealed class SeaStackSpec
        {
            public string Name;
            public float AngleDeg;  // around the home island, from +x (east) towards +z (north)
            public float Distance;  // metres from the island centre
            public float Height;    // highest point above sea level
            public float Radius;    // radius at the waterline
            public float Lean;      // horizontal drift per metre of height
            public bool Islet;      // low, wide and green instead of a tall column
            public int Palms, Trees;
        }

        private sealed class SeaStackTop
        {
            public Vector3 Centre;  // local, at the cliff top
            public float Radius;
            public float DomeHeight;
        }

        // Nothing inside +-55 degrees of east, so the sailing lanes stay open. Distances are the original layout's:
        // BuildSeaStack spreads them by LayoutWorldSpread (2x) round the bigger home island.
        private static readonly SeaStackSpec[] SeaStacks =
        {
            new SeaStackSpec { Name = "Twin Needle", AngleDeg = 64f, Distance = 235f, Height = 62f, Radius = 11f, Lean = 0.06f, Palms = 1, Trees = 1 },
            new SeaStackSpec { Name = "Twin Needle (Little)", AngleDeg = 78f, Distance = 262f, Height = 34f, Radius = 8f, Lean = 0.1f, Palms = 0, Trees = 1 },
            new SeaStackSpec { Name = "Gull Rock", AngleDeg = 122f, Distance = 330f, Height = 48f, Radius = 15f, Lean = 0.03f, Palms = 2, Trees = 1 },
            new SeaStackSpec { Name = "Palm Islet", AngleDeg = 178f, Distance = 285f, Height = 26f, Radius = 30f, Islet = true, Palms = 4, Trees = 3 },
            new SeaStackSpec { Name = "Far Spire", AngleDeg = 232f, Distance = 430f, Height = 70f, Radius = 17f, Lean = 0.04f, Palms = 1, Trees = 2 },
            new SeaStackSpec { Name = "South Stack", AngleDeg = 298f, Distance = 196f, Height = 38f, Radius = 10f, Lean = 0.05f, Palms = 1, Trees = 0 },
        };

        static partial void BuildScenery(IslandGenerator gen, Transform island, Mats m)
        {
            // Own random stream, so adding scenery doesn't reshuffle anything built after it.
            var rng = new System.Random(5150);
            var stackMat = SeaStackMaterial(m);
            ApplyIslandRockStrata(island, m);

            var root = new GameObject("Distant Scenery").transform;
            root.gameObject.isStatic = true;
            Vector3 centre = island.position;
            foreach (var s in SeaStacks)
                BuildSeaStack(s, centre, root, stackMat, m, rng);
        }

        // ------------------------------------------------------------------ materials

        /// <summary>Copy of the rock material with the full realistic rock layer, no outline (it reads as a
        /// hard black edge through the haze at this distance).</summary>
        private static Material SeaStackMaterial(Mats m)
        {
            var mat = Mats.Make("SeaStackRock", "GodsRhythm/Toon", "Universal Render Pipeline/Lit", Color.white);
            mat.CopyPropertiesFromMaterial(m.RockMat);
            Mats.SetColor(mat, "_ShadeColor", new Color(0.56f, 0.58f, 0.74f));
            Mats.SetFloat(mat, "_OutlineEnabled", 0f);
            Mats.SetFloat(mat, "_BandSoftness", 0.07f);
            Mats.SetFloat(mat, "_AmbientStrength", 0.3f);
            Mats.SetFloat(mat, "_RimStrength", 0.12f);
            Mats.SetFloat(mat, "_SkyRim", 0.3f);
            Mats.SetFloat(mat, "_Caustics", 1f);
            Mats.Paint(mat, 0.08f, 0.08f); // broad blotches only; the strata carry the detail
            Mats.SetFloat(mat, "_Strata", 1f);
            Mats.SetFloat(mat, "_StrataHeight", 2.4f);
            Mats.SetFloat(mat, "_StrataWarp", 0.9f);
            Mats.SetColor(mat, "_StrataColorA", new Color(1f, 0.95f, 0.86f));
            Mats.SetColor(mat, "_StrataColorB", new Color(0.6f, 0.58f, 0.62f));
            Mats.SetFloat(mat, "_CrackStrength", 0.7f);
            Mats.SetFloat(mat, "_CrackScale", 0.2f);
            Mats.SetFloat(mat, "_CavityStrength", 0.6f);
            Mats.SetColor(mat, "_MossColor", new Color(0.32f, 0.5f, 0.19f));
            Mats.SetFloat(mat, "_MossAmount", 0.55f);
            Mats.SetFloat(mat, "_MossThreshold", 0.62f);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        /// <summary>
        /// Subtle strata, cracks and moss on the island's own boulders. This is a copy of the rock material
        /// swapped in only under "Nature": the shared RockMat is also used by the Grey Warden's moving plates
        /// and maul, where a world-space pattern would swim across the surface as it moves.
        /// </summary>
        private static void ApplyIslandRockStrata(Transform island, Mats m)
        {
            var mat = Mats.Make("RockStrata", "GodsRhythm/Toon", "Universal Render Pipeline/Lit", Color.white);
            mat.CopyPropertiesFromMaterial(m.RockMat);
            Mats.SetFloat(mat, "_Strata", 0.5f);
            Mats.SetFloat(mat, "_StrataHeight", 0.5f);
            Mats.SetFloat(mat, "_StrataWarp", 0.5f);
            Mats.SetColor(mat, "_StrataColorA", new Color(1f, 0.96f, 0.9f));
            Mats.SetColor(mat, "_StrataColorB", new Color(0.7f, 0.68f, 0.72f));
            Mats.SetFloat(mat, "_CrackStrength", 0.35f);
            Mats.SetFloat(mat, "_CrackScale", 0.9f);
            Mats.SetFloat(mat, "_CavityStrength", 0.3f);
            Mats.SetColor(mat, "_MossColor", new Color(0.36f, 0.54f, 0.21f));
            Mats.SetFloat(mat, "_MossAmount", 0.3f);
            Mats.SetFloat(mat, "_MossThreshold", 0.72f);
            EditorUtility.SetDirty(mat);

            foreach (var go in island.gameObject.scene.GetRootGameObjects())
            {
                if (go.name != "Nature") continue;
                foreach (var r in go.GetComponentsInChildren<MeshRenderer>(true))
                    if (r.sharedMaterial == m.RockMat) r.sharedMaterial = mat;
            }
        }

        // ------------------------------------------------------------------ one stack

        private static void BuildSeaStack(SeaStackSpec s, Vector3 islandCentre, Transform root, Material rockMat, Mats m, System.Random rng)
        {
            float a = s.AngleDeg * Mathf.Deg2Rad;
            float dist = s.Distance * LayoutWorldSpread; // spread out with the bigger home island
            var group = new GameObject(s.Name).transform;
            group.SetParent(root, false);
            group.position = islandCentre + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * dist;
            group.rotation = Quaternion.Euler(0f, ScRange(rng, 0f, 360f), 0f);
            group.gameObject.isStatic = true;

            // Far scenery is past the shadow distance anyway; skip it in the shadow pass.
            var shadows = dist > 400f ? ShadowCastingMode.Off : ShadowCastingMode.On;

            var rockMesh = SaveMesh(SeaStackRockMesh(s, rng, out var top), "SeaStack");
            var rock = MeshObj("Rock", group, rockMesh, rockMat, Vector3.zero, Quaternion.identity, Vector3.one, outline: false, local: true);
            rock.gameObject.AddComponent<MeshCollider>().sharedMesh = rockMesh; // the boat can't sail through it
            SetSceneryShadows(rock, shadows);

            var green = new B();
            var fronds = new B();
            SeaStackGreenery(s, top, rng, green, fronds);
            if (green.V.Count > 0)
            {
                var t = MeshObj("Greenery", group, SaveMesh(green.ToMesh("SeaStackGreenery"), "SeaStackGreenery"), m.Foliage,
                    Vector3.zero, Quaternion.identity, Vector3.one, local: true);
                SetSceneryShadows(t, shadows);
            }
            if (fronds.V.Count > 0)
            {
                var t = MeshObj("Palm Fronds", group, SaveMesh(fronds.ToMesh("SeaStackFronds"), "SeaStackFronds"), m.FoliageThin,
                    Vector3.zero, Quaternion.identity, Vector3.one, outline: false, local: true);
                SetSceneryShadows(t, shadows);
            }
        }

        private static void SetSceneryShadows(Transform t, ShadowCastingMode mode)
        {
            var r = t.GetComponent<MeshRenderer>();
            if (r == null) return;
            r.shadowCastingMode = mode;
            r.receiveShadows = true;
        }

        /// <summary>
        /// A stratified rock column: stacked layers of alternating hard (proud) and soft (recessed) rock that
        /// leave ledges, broad vertical buttresses and a few deep crevices, a wave-cut foot below the waterline,
        /// and a domed top for the moss cap. Smooth normals; vertex colours carry baked cavity AO.
        /// </summary>
        private static Mesh SeaStackRockMesh(SeaStackSpec s, System.Random rng, out SeaStackTop top)
        {
            const int sides = 30;
            const float yBottom = -9f;
            float cliffTop = s.Islet ? s.Height * 0.5f : s.Height * 0.94f;
            float domeH = Mathf.Max(1.5f, s.Height - cliffTop);

            // ---- Layers (strata) from the sea floor up to the cliff top
            var layerTop = new List<float>();
            var layerMul = new List<float>();
            var layerOff = new List<Vector2>();
            float y = yBottom;
            Vector2 drift = Vector2.zero;
            while (y < cliffTop - 0.01f)
            {
                y += s.Islet ? ScRange(rng, 1.6f, 3.4f) : ScRange(rng, 2.2f, 5.5f);
                if (y > cliffTop - 1.2f) y = cliffTop;
                layerTop.Add(y);
                int k = layerMul.Count;
                layerMul.Add((k % 2 == 0 ? 1.03f : 0.955f) * ScRange(rng, 0.97f, 1.03f));
                drift += new Vector2(ScRange(rng, -1f, 1f), ScRange(rng, -1f, 1f)) * (s.Radius * 0.02f);
                layerOff.Add(drift);
            }
            float leanAng = ScRange(rng, 0f, Mathf.PI * 2f);
            Vector2 leanDir = new Vector2(Mathf.Cos(leanAng), Mathf.Sin(leanAng)) * s.Lean;

            // ---- Deep crevices (gullies) at a few angles, each over part of the height
            int nCrev = rng.Next(3, 7);
            var crevA = new float[nCrev];
            var crevW = new float[nCrev];
            var crevD = new float[nCrev];
            var crevY0 = new float[nCrev];
            var crevY1 = new float[nCrev];
            for (int j = 0; j < nCrev; j++)
            {
                crevA[j] = ScRange(rng, 0f, 360f);
                crevW[j] = ScRange(rng, 0.05f, 0.13f);
                crevD[j] = ScRange(rng, 0.12f, 0.3f);
                crevY0[j] = ScRange(rng, yBottom, cliffTop * 0.5f);
                crevY1[j] = ScRange(rng, cliffTop * 0.55f, cliffTop + 2f);
            }
            float sx = ScRange(rng, 0f, 500f), sy = ScRange(rng, 0f, 500f);

            float Taper(float yy)
            {
                float t = Mathf.Clamp01(yy / s.Height);
                float taper = s.Islet ? Mathf.Lerp(1.04f, 0.9f, t) : Mathf.Lerp(1.15f, 0.8f, Mathf.Pow(t, 1.2f));
                if (yy < 1.5f) taper *= 1f + 0.12f * Mathf.InverseLerp(1.5f, -5f, yy); // wave-cut foot
                return taper;
            }

            float RadiusAt(float ang, float yy, int layer, out float groove)
            {
                float ca = Mathf.Cos(ang), sa = Mathf.Sin(ang);
                // Low vertical frequency: broad buttresses and columns running up the cliff.
                float n1 = Mathf.PerlinNoise(sx + ca * 1.3f, sy + sa * 1.3f + yy * 0.012f);
                float n2 = Mathf.PerlinNoise(sx + 40f + ca * 3.4f, sy + sa * 3.4f + yy * 0.05f);
                float cut = 0f;
                for (int j = 0; j < nCrev; j++)
                {
                    float da = Mathf.DeltaAngle(ang * Mathf.Rad2Deg, crevA[j]) * Mathf.Deg2Rad;
                    float span = Mathf.InverseLerp(crevY0[j] - 3f, crevY0[j], yy) * Mathf.InverseLerp(crevY1[j] + 3f, crevY1[j], yy);
                    float d = crevD[j] * Mathf.Exp(-(da * da) / (crevW[j] * crevW[j])) * span;
                    if (d > cut) cut = d;
                }
                float shape = (0.82f + 0.36f * n1) * (0.93f + 0.14f * n2) * (1f - cut);
                groove = Mathf.Clamp01((1f - shape) * 2.5f);
                return s.Radius * Taper(yy) * layerMul[layer] * shape;
            }

            Vector2 RingCentre(int layer, float yy) => layerOff[layer] + leanDir * Mathf.Max(0f, yy);

            // ---- Rings: each layer gets its own rings; the 0.3 m gap between layers forms the ledge.
            var ringY = new List<float>();
            var ringLayer = new List<int>();
            for (int k = 0; k < layerTop.Count; k++)
            {
                float y0 = k == 0 ? yBottom : layerTop[k - 1] + 0.3f;
                float y1 = layerTop[k];
                int steps = Mathf.Max(1, Mathf.CeilToInt((y1 - y0) / 1.6f));
                for (int i = 0; i <= steps; i++)
                {
                    ringY.Add(Mathf.Lerp(y0, y1, (float)i / steps));
                    ringLayer.Add(k);
                }
            }

            var b = new B();
            var grooves = new List<float>();
            float step = Mathf.PI * 2f / sides;
            for (int r = 0; r < ringY.Count; r++)
            {
                float yy = ringY[r];
                int k = ringLayer[r];
                Vector2 c = RingCentre(k, yy);
                for (int i = 0; i < sides; i++)
                {
                    float ang = i * step;
                    float rad = RadiusAt(ang, yy, k, out float g);
                    b.Add(new Vector3(c.x + Mathf.Cos(ang) * rad, yy, c.y + Mathf.Sin(ang) * rad), Vector3.up, Color.white);
                    grooves.Add(g);
                }
            }
            // No duplicated seam column (indices wrap), so recalculated normals stay smooth all the way round.
            for (int r = 0; r < ringY.Count - 1; r++)
                for (int i = 0; i < sides; i++)
                {
                    int a0 = r * sides + i, a1 = r * sides + (i + 1) % sides;
                    int c0 = a0 + sides, c1 = a1 + sides;
                    b.Tri(a0, c0, a1);
                    b.Tri(a1, c0, c1);
                }

            // ---- Domed top: an overhanging lip, then rings closing in and rising to the crown.
            int lastLayer = layerTop.Count - 1;
            Vector2 topC = RingCentre(lastLayer, cliffTop);
            float[] fractions = { 1.03f, 0.9f, 0.72f, 0.5f, 0.26f };
            int prevStart = (ringY.Count - 1) * sides;
            float lipRadiusSum = 0f;
            for (int d = 0; d < fractions.Length; d++)
            {
                float f = fractions[d];
                float rise = d == 0 ? 0.3f : domeH * (1f - f * f);
                int start = b.V.Count;
                for (int i = 0; i < sides; i++)
                {
                    float ang = i * step;
                    float rad = RadiusAt(ang, cliffTop, lastLayer, out _) * f;
                    float lump = d == 0 ? 0f : domeH * 0.15f * (Mathf.PerlinNoise(sx + 7f + Mathf.Cos(ang) * f * 2f, sy + 3f + Mathf.Sin(ang) * f * 2f) - 0.5f);
                    b.Add(new Vector3(topC.x + Mathf.Cos(ang) * rad, cliffTop + rise + lump, topC.y + Mathf.Sin(ang) * rad), Vector3.up, Color.white);
                    grooves.Add(0f);
                    if (d == 0) lipRadiusSum += rad;
                }
                for (int i = 0; i < sides; i++)
                {
                    int a0 = prevStart + i, a1 = prevStart + (i + 1) % sides;
                    int c0 = start + i, c1 = start + (i + 1) % sides;
                    b.Tri(a0, c0, a1);
                    b.Tri(a1, c0, c1);
                }
                prevStart = start;
            }
            int crown = b.Add(new Vector3(topC.x, cliffTop + domeH, topC.y), Vector3.up, Color.white);
            grooves.Add(0f);
            for (int i = 0; i < sides; i++) b.Tri(crown, prevStart + (i + 1) % sides, prevStart + i);
            int columnVerts = b.V.Count;

            // ---- Fallen blocks around the foot, breaking up the waterline
            int sats = rng.Next(2, 6);
            float footR = s.Radius * Taper(0f) * layerMul[0];
            for (int i = 0; i < sats; i++)
            {
                float ang = ScRange(rng, 0f, Mathf.PI * 2f);
                float size = ScRange(rng, 2.5f, 7f) * (s.Islet ? 1.3f : 1f);
                float dist = footR * ScRange(rng, 0.95f, 1.3f) + size * 0.4f;
                var piece = PM.Rock(ScRange(rng, 0f, 80f), new Color(0.74f, 0.69f, 0.62f), new Color(0.42f, 0.4f, 0.42f), 0.34f);
                var pos = new Vector3(layerOff[0].x + Mathf.Cos(ang) * dist, ScRange(rng, -0.55f, -0.15f) * size, layerOff[0].y + Mathf.Sin(ang) * dist);
                var mtx = Matrix4x4.TRS(pos, Quaternion.Euler(ScRange(rng, -12f, 12f), ScRange(rng, 0f, 360f), ScRange(rng, -12f, 12f)),
                    new Vector3(size * ScRange(rng, 1f, 1.5f), size * ScRange(rng, 0.7f, 1.2f), size * ScRange(rng, 1f, 1.4f)));
                b.Append(piece, mtx, Color.white);
            }

            var mesh = b.ToMesh("SeaStack");
            mesh.RecalculateNormals(); // the fallen blocks keep their own (unshared) vertices, so they stay faceted
            var normals = mesh.normals;
            var cols = mesh.colors;
            // Weathered sandstone-grey, a little different per stack. Alpha 0: no wind sway.
            var rockCol = new Color(ScRange(rng, 0.76f, 0.84f), ScRange(rng, 0.7f, 0.76f), ScRange(rng, 0.62f, 0.68f), 0f);
            for (int i = 0; i < columnVerts; i++)
            {
                // Baked cavity AO: grooves and crevices darker, undersides of ledges and the lip darker still.
                float ao = 1f - grooves[i] * 0.45f;
                float ny = normals[i].y;
                if (ny < -0.15f) ao *= Mathf.Lerp(1f, 0.68f, Mathf.InverseLerp(-0.15f, -0.7f, ny));
                var c = rockCol * ao;
                c.a = 0f;
                cols[i] = c;
            }
            mesh.colors = cols;
            mesh.RecalculateBounds();

            top = new SeaStackTop
            {
                Centre = new Vector3(topC.x, cliffTop, topC.y),
                Radius = lipRadiusSum / sides / 1.03f,
                DomeHeight = domeH,
            };
            return mesh;
        }

        private static float SeaStackDomeY(SeaStackTop top, float r)
        {
            float rho = Mathf.Clamp01(r / Mathf.Max(top.Radius, 0.01f));
            return top.Centre.y + top.DomeHeight * (1f - rho * rho);
        }

        // ------------------------------------------------------------------ greenery on top

        private static void SeaStackGreenery(SeaStackSpec s, SeaStackTop top, System.Random rng, B green, B fronds)
        {
            // Alpha is the wind sway weight: shrubs barely move, palm fronds flutter (set by PM.Frond).
            var leafTop = new Color(0.42f, 0.66f, 0.26f, 0.3f);
            var leafBottom = new Color(0.17f, 0.33f, 0.16f, 0.3f);
            var bark0 = new Color(0.44f, 0.34f, 0.25f);
            var bark1 = new Color(0.6f, 0.48f, 0.34f);

            // Grass and shrub skirt along the rim, spilling over the edge like the cap of a sea stack.
            int tufts = Mathf.Clamp(Mathf.RoundToInt(2f * Mathf.PI * top.Radius / 4.5f), 6, 30);
            for (int i = 0; i < tufts; i++)
            {
                float ang = (i + ScRange(rng, -0.3f, 0.3f)) / tufts * Mathf.PI * 2f;
                float rr = top.Radius * ScRange(rng, 0.84f, 1.0f);
                var pos = top.Centre + new Vector3(Mathf.Cos(ang) * rr, 0f, Mathf.Sin(ang) * rr);
                pos.y = SeaStackDomeY(top, rr) + 0.1f;
                float w = ScRange(rng, 2.2f, 4f);
                var blob = PM.Blob(ScRange(rng, 0f, 90f), ScJitter(rng, leafTop, 0.06f), leafBottom, 0.3f, 1);
                green.Append(blob, Matrix4x4.TRS(pos, Quaternion.Euler(0f, -ang * Mathf.Rad2Deg, 0f),
                    new Vector3(w, w * ScRange(rng, 0.45f, 0.7f), w)), Color.white);
            }

            // Shrubs scattered over the dome.
            int shrubs = s.Islet ? 9 : 3;
            for (int i = 0; i < shrubs; i++)
            {
                float ang = ScRange(rng, 0f, Mathf.PI * 2f);
                float rr = top.Radius * Mathf.Sqrt(ScRange(rng, 0f, 0.6f));
                var pos = top.Centre + new Vector3(Mathf.Cos(ang) * rr, 0f, Mathf.Sin(ang) * rr);
                pos.y = SeaStackDomeY(top, rr) - 0.2f;
                float w = ScRange(rng, 1.6f, 3.2f);
                green.Append(PM.Blob(ScRange(rng, 0f, 90f), ScJitter(rng, leafTop, 0.06f), leafBottom, 0.28f, 1),
                    Matrix4x4.TRS(pos, Quaternion.Euler(0f, ScRange(rng, 0f, 360f), 0f), new Vector3(w, w * 0.7f, w)), Color.white);
            }

            // Palms: tall leaning trunks with a crown of fronds, the classic silhouette on a sea stack.
            for (int p = 0; p < s.Palms; p++)
            {
                var basePos = SeaStackSpot(top, rng, 0.1f, 0.6f);
                float h = ScRange(rng, 6.5f, 10f);
                float seed = ScRange(rng, 0f, 50f);
                float bend = ScRange(rng, 0.8f, 2.2f);
                green.Append(PM.Trunk(h, 0.4f, 0.24f, bend, seed, bark0, bark1, 6, 5), Matrix4x4.Translate(basePos), Color.white);
                // Same lean direction PM.Trunk uses internally.
                var dir = new Vector3(Mathf.Cos(seed * 3.1f), 0f, Mathf.Sin(seed * 3.1f));
                var crownPos = basePos + Vector3.up * h + dir * bend;
                const int count = 8;
                float yaw0 = ScRange(rng, 0f, 360f);
                for (int f = 0; f < count; f++)
                {
                    var frond = PM.Frond(ScRange(rng, 3.6f, 5f), 0.75f, ScRange(rng, 0.45f, 0.7f),
                        new Color(0.3f, 0.52f, 0.2f), new Color(0.48f, 0.7f, 0.28f));
                    var rot = Quaternion.Euler(ScRange(rng, -12f, 6f), yaw0 + f * (360f / count) + ScRange(rng, -10f, 10f), 0f);
                    fronds.Append(frond, Matrix4x4.TRS(crownPos, rot, Vector3.one), Color.white);
                }
                var knot = PM.Blob(seed, new Color(0.36f, 0.3f, 0.18f, 0f), new Color(0.24f, 0.2f, 0.12f, 0f), 0.15f, 1);
                green.Append(knot, Matrix4x4.TRS(crownPos - Vector3.up * 0.25f, Quaternion.identity, Vector3.one * 0.55f), Color.white);
            }

            // Round-crowned trees: a short trunk under a few canopy clumps.
            for (int t = 0; t < s.Trees; t++)
            {
                var basePos = SeaStackSpot(top, rng, 0f, 0.65f);
                float h = ScRange(rng, 2.5f, 4.5f);
                float seed = ScRange(rng, 0f, 50f);
                green.Append(PM.Trunk(h, 0.35f, 0.22f, 0.4f, seed, bark0, bark1, 6, 4), Matrix4x4.Translate(basePos), Color.white);
                var dir = new Vector3(Mathf.Cos(seed * 3.1f), 0f, Mathf.Sin(seed * 3.1f));
                var crownPos = basePos + Vector3.up * h + dir * 0.4f;
                int clumps = rng.Next(2, 4);
                for (int c = 0; c < clumps; c++)
                {
                    var off = new Vector3(ScRange(rng, -1.2f, 1.2f), ScRange(rng, 0f, 1.2f), ScRange(rng, -1.2f, 1.2f));
                    float size = ScRange(rng, 2.2f, 3.4f);
                    green.Append(PM.Blob(seed + c * 3.7f, ScJitter(rng, leafTop, 0.06f), leafBottom, 0.25f, 2),
                        Matrix4x4.TRS(crownPos + off, Quaternion.Euler(0f, ScRange(rng, 0f, 360f), 0f), Vector3.one * size), Color.white);
                }
            }
        }

        /// <summary>A random point on the dome between two fractions of its radius, sunk a little into it.</summary>
        private static Vector3 SeaStackSpot(SeaStackTop top, System.Random rng, float minFrac, float maxFrac)
        {
            float ang = ScRange(rng, 0f, Mathf.PI * 2f);
            float rr = top.Radius * ScRange(rng, minFrac, maxFrac);
            var pos = top.Centre + new Vector3(Mathf.Cos(ang) * rr, 0f, Mathf.Sin(ang) * rr);
            pos.y = SeaStackDomeY(top, rr) - 0.3f;
            return pos;
        }

        // ------------------------------------------------------------------ helpers (own random stream)

        private static float ScRange(System.Random rng, float a, float b) => a + (b - a) * (float)rng.NextDouble();

        private static Color ScJitter(System.Random rng, Color c, float amount)
        {
            float k = 1f + ScRange(rng, -amount, amount);
            return new Color(c.r * k, c.g * k, c.b * k, c.a);
        }
    }
}

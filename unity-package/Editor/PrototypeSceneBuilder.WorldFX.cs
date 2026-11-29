using System.Collections.Generic;
using GodsRhythm.Game;
using UnityEngine;
using UnityEngine.Rendering;
using B = GodsRhythm.EditorTools.ProceduralMeshes.Builder;
using PM = GodsRhythm.EditorTools.ProceduralMeshes;

namespace GodsRhythm.EditorTools
{
    /// <summary>World FX module: drifting wind streaks and patches of tall, cuttable grass.</summary>
    public static partial class PrototypeSceneBuilder
    {
        static partial void BuildWorldFX(IslandGenerator gen, Transform island, Mats m, GameObject systems)
        {
            BuildWindStreaks(systems);
            BuildTallGrass(gen, island, m);
        }

        // ---------------------------------------------------------------- wind streaks

        private static void BuildWindStreaks(GameObject systems)
        {
            // A soft white, low-intensity copy of the Helix glow: no pulse, no fresnel, seen from both sides.
            var mat = Mats.Make("WindStreak", "GodsRhythm/HelixGlow", "Universal Render Pipeline/Unlit", new Color(0.92f, 0.96f, 1f, 1f));
            Mats.SetFloat(mat, "_Intensity", 0.65f);
            Mats.SetFloat(mat, "_FresnelStrength", 0f);
            Mats.SetFloat(mat, "_PulseAmount", 0f);
            Mats.SetFloat(mat, "_Cull", 0f);
            var ws = systems.AddComponent<WindStreaks>();
            ws.streakMaterial = mat;
        }

        // ---------------------------------------------------------------- tall grass

        private static void BuildTallGrass(IslandGenerator gen, Transform island, Mats m)
        {
            var tallMat = Mats.Toon("TallGrass", Color.white, vertexColor: true, outline: false);
            Mats.SetColor(tallMat, "_ShadeColor", new Color(0.66f, 0.68f, 0.82f));
            Mats.SetFloat(tallMat, "_BandSoftness", 0.16f);
            Mats.SetFloat(tallMat, "_BandThreshold", 0.42f);
            Mats.SetFloat(tallMat, "_RimStrength", 0.1f);
            Mats.SetFloat(tallMat, "_AmbientStrength", 0.24f);
            Mats.SetFloat(tallMat, "_WindAmount", 0.28f);
            Mats.SetFloat(tallMat, "_WindSpeed", 2.3f);

            // A few shared mesh variants (dense, tall blade clumps; short stubble; one flying piece).
            Color baseDark = Color.Lerp(gen.grassDark, gen.grass, 0.35f);
            Color tipLight = Color.Lerp(gen.grassSun, new Color(0.85f, 0.92f, 0.5f), 0.25f);
            const int variants = 5;
            var bladeMeshes = new Mesh[variants];
            for (int v = 0; v < variants; v++)
            {
                var b = new B();
                int tufts = 4 + _rng.Next(2);
                for (int t = 0; t < tufts; t++)
                {
                    float a = t / (float)tufts * Mathf.PI * 2f + RRange(-0.4f, 0.4f);
                    float r = t == 0 ? 0f : RRange(0.12f, 0.3f);
                    var off = new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r);
                    var tint = Color.Lerp(Color.white, new Color(1.05f, 1.02f, 0.85f), R01() * 0.5f);
                    tint.a = 1f; // keep the tuft's sway weights (alpha) as they are
                    b.Append(PM.GrassTuft(_rng, baseDark * 0.9f, tipLight, 7 + _rng.Next(4), RRange(0.62f, 0.9f)),
                        Matrix4x4.TRS(off, Quaternion.Euler(0f, R01() * 360f, 0f), Vector3.one), tint);
                }
                bladeMeshes[v] = SaveMesh(b.ToMesh("TallGrass" + v), "TallGrass" + v);
            }
            var stubbleMeshes = new Mesh[2];
            for (int v = 0; v < stubbleMeshes.Length; v++)
            {
                var b = new B();
                for (int t = 0; t < 4; t++)
                {
                    float a = t / 4f * Mathf.PI * 2f + R01();
                    float r = t == 0 ? 0f : RRange(0.1f, 0.26f);
                    var off = new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r);
                    b.Append(PM.GrassTuft(_rng, baseDark * 0.85f, Color.Lerp(tipLight, new Color(0.86f, 0.8f, 0.45f), 0.45f), 8, RRange(0.09f, 0.14f)),
                        Matrix4x4.TRS(off, Quaternion.Euler(0f, R01() * 360f, 0f), Vector3.one), Color.white);
                }
                stubbleMeshes[v] = SaveMesh(b.ToMesh("GrassStubble" + v), "GrassStubble" + v);
            }
            var piece = SaveMesh(GrassPiece().ToMesh("GrassPiece"), "GrassPiece");
            Color pieceColor = Color.Lerp(gen.grass, gen.grassSun, 0.4f);

            var parent = new GameObject("Tall Grass").transform;
            var centres = new List<Vector3>();
            var placed = new List<Vector3>();
            Vector2 village = new Vector2(-1f, -29f); // village square (local XZ)
            int patches = 0, attempts = 0, clumps = 0;
            while (patches < 24 && attempts++ < 4000)
            {
                float a = R01() * Mathf.PI * 2f, r = Mathf.Sqrt(R01()) * CoreR(gen) * 0.95f; // the old island
                var lp = new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r);
                if (!GoodGrassSpot(gen, island, lp, village, 1.5f, out Vector3 centre)) continue;
                bool crowded = false;
                foreach (var c in centres)
                    if ((c - centre).sqrMagnitude < 7f * 7f) { crowded = true; break; }
                if (crowded) continue;

                int want = 3 + _rng.Next(4); // 3-6 clumps
                int made = 0;
                for (int k = 0; k < want * 6 && made < want; k++)
                {
                    float ca = R01() * Mathf.PI * 2f, cr = k == 0 ? 0f : RRange(0.7f, 2.2f);
                    var clp = lp + new Vector3(Mathf.Cos(ca) * cr, 0f, Mathf.Sin(ca) * cr);
                    if (!GoodGrassSpot(gen, island, clp, village, 0.4f, out Vector3 p)) continue;
                    bool close = false;
                    foreach (var q in placed)
                        if ((q - p).sqrMagnitude < 0.85f * 0.85f) { close = true; break; }
                    if (close) continue;

                    Vector3 n = Normal(gen, new Vector3(clp.x, 0f, clp.z));
                    var rot = Quaternion.FromToRotation(Vector3.up, Vector3.Lerp(Vector3.up, n, 0.4f)) * Quaternion.Euler(0f, R01() * 360f, 0f);
                    BuildGrassClump(parent, p - Vector3.up * 0.03f, rot, RRange(0.85f, 1.15f),
                        bladeMeshes[_rng.Next(variants)], stubbleMeshes[_rng.Next(stubbleMeshes.Length)], tallMat, m.FXPuff, piece, pieceColor);
                    placed.Add(p);
                    made++;
                }
                if (made == 0) continue;
                centres.Add(centre);
                patches++;
                clumps += made;
            }
            Debug.Log($"[God's Rhythm] Tall grass: {patches} patches, {clumps} cuttable clumps.");
        }

        /// <summary>Grassy, gently sloped, inland, off the paths and away from places and the village.</summary>
        private static bool GoodGrassSpot(IslandGenerator gen, Transform island, Vector3 lp, Vector2 village, float reserveMargin, out Vector3 world)
        {
            world = Vector3.zero;
            float h = gen.HeightAt(lp.x, lp.z);
            if (h < gen.beachHeight + 0.9f) return false; // keep off the beach and shore
            var lp3 = new Vector3(lp.x, h, lp.z);
            Vector3 n = Normal(gen, lp3);
            if (1f - n.y > 0.14f) return false;
            Color c = gen.ColourAt(lp3, n);
            if (c.g < c.r || c.g < c.b) return false; // grass, not sand, rock or path
            var q = new Vector2(lp.x, lp.z);
            if (gen.PathDistance(q) < gen.pathWidth * 1.2f) return false;
            if ((q - village).sqrMagnitude < 17f * 17f) return false;
            world = island.TransformPoint(lp3);
            return !IsReserved(world, reserveMargin);
        }

        private static void BuildGrassClump(Transform parent, Vector3 pos, Quaternion rot, float scale, Mesh bladesMesh, Mesh stubbleMesh,
            Material grassMat, Material pieceMat, Mesh pieceMesh, Color pieceColor)
        {
            var go = new GameObject("Tall Grass Clump");
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.rotation = rot;
            go.transform.localScale = Vector3.one * scale;
            go.layer = 2; // Ignore Raycast: raycasts, the camera and cut pieces pass through; the sword still finds it
            go.isStatic = false;

            var blades = MeshObj("Blades", go.transform, bladesMesh, grassMat, Vector3.zero, Quaternion.identity, Vector3.one, outline: false, local: true, isStatic: false);
            blades.gameObject.layer = 2;
            var stub = MeshObj("Stubble", go.transform, stubbleMesh, grassMat, Vector3.zero, Quaternion.identity, Vector3.one, outline: false, local: true, isStatic: false);
            stub.gameObject.layer = 2;
            stub.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            stub.gameObject.SetActive(false);

            var col = go.AddComponent<SphereCollider>();
            col.isTrigger = true;
            col.radius = 0.5f;
            col.center = new Vector3(0f, 0.4f, 0f);

            var cg = go.AddComponent<CuttableGrass>();
            cg.blades = blades;
            cg.stubble = stub.gameObject;
            cg.pieceMaterial = pieceMat;
            cg.pieceMesh = pieceMesh;
            cg.pieceColor = pieceColor;
        }

        /// <summary>One cut blade piece: a thin double-sided sliver about 0.22 m long.</summary>
        private static B GrassPiece()
        {
            var b = new B();
            const float l = 0.11f, w = 0.022f;
            Vector3 bottom = new Vector3(0f, -l, 0f), right = new Vector3(w, 0f, 0f), top = new Vector3(0f, l, 0f), left = new Vector3(-w, 0f, 0f);
            Color c = Color.white;
            // Front and back faces (the toon pass culls back faces).
            b.FlatTri(bottom, left, top, c, c, c);
            b.FlatTri(bottom, top, right, c, c, c);
            b.FlatTri(bottom, top, left, c, c, c);
            b.FlatTri(bottom, right, top, c, c, c);
            return b;
        }
    }
}

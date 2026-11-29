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
    /// Surf module: breaking-wave and lagoon settings on the ocean material (the surf itself is drawn by
    /// the ocean shader), pooled spray + mist bursts (SurfSpray) where waves crash on rocks, and a ShoreSurf
    /// per island (home island, Shrine Isle) with a pulsing foam ring on its waterline and spray emitters
    /// on its rocky points. Rocks out at sea (sea stacks, the cove) get an island-less ShoreSurf.
    /// Emitters are found by scanning rock-like meshes in the scene for vertices on the waterline whose
    /// outside faces open water.
    /// </summary>
    public static partial class PrototypeSceneBuilder
    {
        private struct SurfCandidate
        {
            public Vector3 Pos;
            public Vector3 Out;
            public float Size;
            public int Weight;
        }

        static partial void BuildSurf(IslandGenerator gen, Transform island, Mats m, GameObject systems)
        {
            SurfOceanSettings(m);

            var fxMat = SurfAlphaMaterial("SurfSpray", 3012);
            var ringMat = SurfAlphaMaterial("SurfFoamRing", 3004);

            var spray = systems.AddComponent<SurfSpray>();
            spray.fxMaterial = fxMat;
            spray.maxDroplets = 700;
            spray.maxMist = 180;
            spray.maxDistance = 220f;
            spray.crashVolume = 0.22f;
            spray.audibleDistance = 45f;

            // Islands that get a foam ring and their own emitters.
            var islands = new List<IslandGenerator> { gen };
            var isleGo = GameObject.Find("Shrine Isle");
            var isleGen = isleGo != null ? isleGo.GetComponent<IslandGenerator>() : null;
            if (isleGen != null) islands.Add(isleGen);

            var candidates = SurfFindRockCandidates(island.gameObject.scene, islands);
            SurfAddSteepCoast(islands, candidates);

            var root = new GameObject("Surf").transform;
            var perIsland = new List<SurfCandidate>[islands.Count];
            for (int i = 0; i < islands.Count; i++) perIsland[i] = new List<SurfCandidate>();
            var openSea = new List<SurfCandidate>();
            foreach (var c in candidates)
            {
                int best = -1;
                float bestD = float.MaxValue;
                for (int i = 0; i < islands.Count; i++)
                {
                    Vector3 d = c.Pos - islands[i].LandCentreWorld; d.y = 0f;
                    float reach = islands[i].LandRadius * 1.7f;
                    if (d.magnitude < reach && d.magnitude < bestD) { best = i; bestD = d.magnitude; }
                }
                if (best >= 0) perIsland[best].Add(c); else openSea.Add(c);
            }

            for (int i = 0; i < islands.Count; i++)
            {
                var ig = islands[i];
                bool home = ig == gen;
                var go = new GameObject("Shore Surf (" + ig.name + ")");
                go.transform.SetParent(root, false);
                var surf = go.AddComponent<ShoreSurf>();
                surf.island = ig;
                surf.ringMaterial = ringMat;
                // ~2 m foam segments round the (now much longer) home coast.
                surf.ringSegments = home ? 400 : 160;
                surf.ringWidth = home ? 2.6f : 2.2f;
                surf.ringColor = new Color(1f, 1f, 1f, 0.78f);
                surf.activeRange = home ? 260f : 180f;
                surf.emitters = SurfThin(perIsland[i], home ? 80 : 32);
                surf.SampleCoast();
                EditorUtility.SetDirty(surf);
            }

            if (openSea.Count > 0)
            {
                var go = new GameObject("Shore Surf (Open Sea)");
                go.transform.SetParent(root, false);
                var surf = go.AddComponent<ShoreSurf>();
                surf.island = null;
                surf.foamRing = false;
                surf.activeRange = 450f;
                surf.minInterval = 2.2f;
                surf.burstChance = 0.7f;
                surf.emitters = SurfThin(openSea, 64);
                surf.SampleCoast(); // no island: just the bounds
                EditorUtility.SetDirty(surf);
            }
        }

        // ---------------------------------------------------------------- materials

        /// <summary>Breaking surf, lace and lagoon turquoise on the ocean material (GodsRhythm/Ocean).</summary>
        private static void SurfOceanSettings(Mats m)
        {
            var o = m.Ocean;
            if (o == null) return;
            Mats.SetColor(o, "_LagoonColor", new Color(0.34f, 0.93f, 0.84f));
            Mats.SetFloat(o, "_LagoonDepth", 3.2f);
            Mats.SetFloat(o, "_LagoonStrength", 0.55f);
            Mats.SetFloat(o, "_Surf", 1f);
            Mats.SetFloat(o, "_SurfDepth", 2.0f);
            Mats.SetFloat(o, "_SurfPeriod", 7.5f);
            Mats.SetFloat(o, "_SurfBreakDepth", 0.72f);
            Mats.SetFloat(o, "_SurfCrestWidth", 0.07f);
            Mats.SetFloat(o, "_SurfTrail", 0.4f);
            Mats.SetFloat(o, "_SurfLaceScale", 1.6f);
            Mats.SetFloat(o, "_SurfLace", 0.8f);
            Mats.SetColor(o, "_SurfFaceColor", new Color(0.45f, 1f, 0.88f));
            Mats.SetFloat(o, "_SurfFaceStrength", 0.4f);
            EditorUtility.SetDirty(o);
        }

        /// <summary>Alpha-blended, unlit, vertex-coloured URP Particles/Unlit material (same setup as the Life module's).</summary>
        private static Material SurfAlphaMaterial(string name, int queue)
        {
            var mat = Mats.Make(name, "Universal Render Pipeline/Particles/Unlit", "Universal Render Pipeline/Unlit", Color.white);
            Mats.SetFloat(mat, "_Surface", 1f);
            Mats.SetFloat(mat, "_Blend", 0f);
            Mats.SetFloat(mat, "_ColorMode", 0f);
            Mats.SetFloat(mat, "_SrcBlend", (float)BlendMode.SrcAlpha);
            Mats.SetFloat(mat, "_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            Mats.SetFloat(mat, "_SrcBlendAlpha", (float)BlendMode.One);
            Mats.SetFloat(mat, "_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
            Mats.SetFloat(mat, "_ZWrite", 0f);
            Mats.SetFloat(mat, "_Cull", 0f);
            Mats.SetFloat(mat, "_SoftParticlesEnabled", 0f);
            mat.SetOverrideTag("RenderType", "Transparent");
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            mat.DisableKeyword("_ALPHAMODULATE_ON");
            mat.DisableKeyword("_ALPHATEST_ON");
            mat.renderQueue = queue; // after the ocean (Transparent 3000, writes depth)
            EditorUtility.SetDirty(mat);
            return mat;
        }

        // ---------------------------------------------------------------- finding rocks on the waterline

        private static bool SurfIsRocky(Transform t, Renderer r)
        {
            string n = t.name.ToLowerInvariant();
            string mat = r.sharedMaterial != null ? r.sharedMaterial.name.ToLowerInvariant() : "";
            if (n.Contains("label") || n.Contains("text")) return false;
            return n.Contains("rock") || n.Contains("boulder") || n.Contains("stone") || n.Contains("outcrop") ||
                   n.Contains("cliff") || n.Contains("stack") || n.Contains("reef") || n.Contains("cove ledge") ||
                   mat.Contains("rock") || mat.Contains("stack") || mat.Contains("cliff");
        }

        /// <summary>Seabed height at a world point if it's over one of the islands' meshes, else deep sea.</summary>
        private static float SurfSeabed(List<IslandGenerator> islands, Vector3 w)
        {
            float h = -50f;
            foreach (var ig in islands)
            {
                Vector3 l = ig.transform.InverseTransformPoint(w);
                float ext = ig.LandRadius * 1.5f; // the mesh's square, round the land centre
                Vector2 lc = ig.LandCentreLocal;
                if (Mathf.Abs(l.x - lc.x) > ext || Mathf.Abs(l.z - lc.y) > ext) continue;
                h = Mathf.Max(h, ig.transform.TransformPoint(new Vector3(l.x, ig.HeightAt(l.x, l.z), l.z)).y);
            }
            return h;
        }

        private static List<SurfCandidate> SurfFindRockCandidates(UnityEngine.SceneManagement.Scene scene, List<IslandGenerator> islands)
        {
            var result = new List<SurfCandidate>();
            const float band = 0.5f;   // vertices within this of sea level count as the waterline
            foreach (var rootGo in scene.GetRootGameObjects())
            {
                if (!rootGo.activeInHierarchy) continue;
                foreach (var mf in rootGo.GetComponentsInChildren<MeshFilter>(false))
                {
                    var r = mf.GetComponent<MeshRenderer>();
                    var mesh = mf.sharedMesh;
                    if (r == null || !r.enabled || mesh == null || !mesh.isReadable) continue;
                    var owner = mf.GetComponentInParent<IslandGenerator>();
                    if (owner != null && owner.IsTerrainPart(mf.transform)) continue; // island ground (root or chunk)
                    if (mf.GetComponentInParent<BoatController>() != null) continue;
                    if (!SurfIsRocky(mf.transform, r)) continue;
                    var wb = r.bounds;
                    if (wb.min.y > band || wb.max.y < -band) continue; // doesn't reach the waterline

                    float objSize = Mathf.Max(wb.size.x, wb.size.z);
                    bool combined = mf.name == "Rocks" || objSize > 120f;
                    float cell = (combined || objSize < 15f) ? 3f : 7f;
                    // Big columns have sparse rings of vertices; take a taller band so one lands on the waterline.
                    float vb = cell > 3f ? 1.3f : band;
                    var l2w = mf.transform.localToWorldMatrix;
                    var verts = mesh.vertices;
                    var norms = mesh.normals;
                    bool hasN = norms != null && norms.Length == verts.Length;

                    // Cluster qualifying vertices into grid cells.
                    var cells = new Dictionary<Vector2Int, (Vector3 sum, Vector3 nsum, Vector2 min, Vector2 max, int count)>();
                    for (int i = 0; i < verts.Length; i++)
                    {
                        Vector3 w = l2w.MultiplyPoint3x4(verts[i]);
                        if (w.y < -vb || w.y > vb) continue;
                        Vector3 nw = hasN ? l2w.MultiplyVector(norms[i]) : (w - wb.center);
                        nw.y = 0f;
                        if (nw.sqrMagnitude < 1e-6f) continue;
                        nw.Normalize();
                        // Exposed: open water a little way out from this face.
                        if (SurfSeabed(islands, w + nw * 1.5f) > -0.25f) continue;
                        var key = new Vector2Int(Mathf.FloorToInt(w.x / cell), Mathf.FloorToInt(w.z / cell));
                        var xz = new Vector2(w.x, w.z);
                        if (cells.TryGetValue(key, out var e))
                            cells[key] = (e.sum + w, e.nsum + nw, Vector2.Min(e.min, xz), Vector2.Max(e.max, xz), e.count + 1);
                        else
                            cells[key] = (w, nw, xz, xz, 1);
                    }

                    var mine = new List<SurfCandidate>();
                    foreach (var kv in cells)
                    {
                        var e = kv.Value;
                        if (e.count < 2) continue;
                        Vector3 c = e.sum / e.count;
                        Vector3 o = e.nsum; o.y = 0f;
                        if (o.sqrMagnitude < 1e-4f) { o = c - wb.center; o.y = 0f; }
                        if (o.sqrMagnitude < 1e-6f) o = Vector3.forward;
                        o.Normalize();
                        float ext = (e.max - e.min).magnitude;
                        float size = Mathf.Clamp(Mathf.Max(ext, combined ? 0.6f : Mathf.Min(objSize * 0.5f, cell)), 0.6f, 14f);
                        c.y = 0f;
                        mine.Add(new SurfCandidate { Pos = c + o * 0.2f, Out = o, Size = size, Weight = e.count });
                    }
                    // A big single rock (sea stack) shouldn't swallow the budget: keep its best faces.
                    if (!combined && mine.Count > 10)
                    {
                        mine.Sort((a, b) => b.Weight.CompareTo(a.Weight));
                        mine.RemoveRange(10, mine.Count - 10);
                    }
                    result.AddRange(mine);
                }
            }
            return result;
        }

        /// <summary>Steep, rocky stretches of the islands' own coast (where the ground plunges into the sea).</summary>
        private static void SurfAddSteepCoast(List<IslandGenerator> islands, List<SurfCandidate> into)
        {
            foreach (var ig in islands)
            {
                float R = ig.LandRadius;
                Vector2 lc = ig.LandCentreLocal; // rays go out from the land's centre
                int n = Mathf.Clamp(Mathf.RoundToInt(2f * Mathf.PI * R / 4f), 24, 220);
                for (int i = 0; i < n; i++)
                {
                    float a = i / (float)n * Mathf.PI * 2f;
                    float cx = Mathf.Cos(a), cz = Mathf.Sin(a);
                    float r = R * 1.6f;
                    while (r > 0.5f && ig.HeightAt(lc.x + cx * r, lc.y + cz * r) < 0f) r -= 0.5f;
                    float rise = ig.HeightAt(lc.x + cx * (r - 1f), lc.y + cz * (r - 1f)) - ig.HeightAt(lc.x + cx * (r + 1f), lc.y + cz * (r + 1f));
                    float slope = rise / 2f;
                    if (slope < 0.75f) continue; // a beach, not a rocky point
                    Vector3 p = ig.transform.TransformPoint(new Vector3(lc.x + cx * r, 0f, lc.y + cz * r));
                    Vector3 o = ig.transform.TransformDirection(new Vector3(cx, 0f, cz));
                    p.y = 0f;
                    into.Add(new SurfCandidate { Pos = p + o * 0.3f, Out = o, Size = Mathf.Clamp(slope * 1.5f, 1f, 4f), Weight = 3 });
                }
            }
        }

        /// <summary>Biggest first; drops any emitter too close to one already kept; caps the count.</summary>
        private static ShoreSurf.Emitter[] SurfThin(List<SurfCandidate> list, int max)
        {
            list.Sort((a, b) => (b.Size * 4f + b.Weight * 0.05f).CompareTo(a.Size * 4f + a.Weight * 0.05f));
            var kept = new List<SurfCandidate>();
            foreach (var c in list)
            {
                bool ok = true;
                foreach (var k in kept)
                {
                    float minD = Mathf.Max(2.5f, Mathf.Max(c.Size, k.Size) * 0.6f);
                    Vector3 d = c.Pos - k.Pos; d.y = 0f;
                    if (d.sqrMagnitude < minD * minD) { ok = false; break; }
                }
                if (!ok) continue;
                kept.Add(c);
                if (kept.Count >= max) break;
            }
            var arr = new ShoreSurf.Emitter[kept.Count];
            for (int i = 0; i < kept.Count; i++)
                arr[i] = new ShoreSurf.Emitter { position = kept[i].Pos, outward = kept[i].Out, size = kept[i].Size };
            return arr;
        }
    }
}

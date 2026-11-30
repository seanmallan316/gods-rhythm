using System;
using System.Collections.Generic;
using GodsRhythm.Game;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace GodsRhythm.EditorTools
{
    /// <summary>
    /// A performance pass run once at the end of the build (after Optimize and Lighting):
    ///
    /// 1) Outline passes: GodsRhythm/Toon draws its inverted-hull outline in a second pass ("SRPDefaultUnlit") and, when
    ///    _OutlineEnabled is 0, only collapses it in the vertex shader, so every outline-off material still pays a full
    ///    extra draw of its mesh. Those materials get that pass switched off (Material.SetShaderPassEnabled), which
    ///    draws exactly the same picture. Runtime code only ever sets _OutlineEnabled to 0 (never back to 1), so a
    ///    disabled pass can never be wanted again.
    ///
    /// 2) LODs for the stylised characters (villagers, crew, cast, husks, wisps, the Warden, sentries, the Maestro):
    ///    every MeshRenderer whose mesh is one of the stylised assets (Assets/GodsRhythm/Trials) and has 2000+
    ///    triangles gets an "... LOD1" child with a decimated copy (vertex clustering that never merges front and back
    ///    faces or the two picture halves of the atlas, ~30% of the triangles), the same materials minus the outline
    ///    pass, and no shadow. An LODGroup on the character root shows LOD0 (everything as built) above 8% of the
    ///    screen height (~21 m for a 2 m figure), LOD1 below, and culls it under 1.5% (~115 m). Small parts and glows
    ///    stay in both levels. Decimated meshes and the outline-less materials are shared by every instance.
    ///    The LOD1 renderers are appended to the enemy renderer arrays the runtime tints and flashes
    ///    (SilentHusk / MuteWisp / GreyWarden / MaestroBoss.bodyRenderers), so a distant husk stays grey.
    ///
    /// 3) Shadows: LOD1 casts none, so only LOD0 bodies (which DistanceCull already stops at ~27 m) cast shadows.
    /// </summary>
    public static partial class PrototypeSceneBuilder
    {
        private static readonly bool UseOutlinePassCull = true;
        private static readonly bool UseCharacterLods = true;
        private const float SeLod1Height = 0.08f, SeLodCullHeight = 0.015f, SeLodShare = 0.3f;
        private const int SeLodMinTris = 2000;
        private const string SeOutlinePass = "SRPDefaultUnlit";

        private static void SeBuildPerformance()
        {
            try { if (UseOutlinePassCull) SeCullOutlinePasses(); }
            catch (Exception e) { Debug.LogError("[God's Rhythm] Performance: outline pass culling failed (nothing lost, materials as before): " + e); }
            try { SeRestGrey(); }
            catch (Exception e) { Debug.LogError("[God's Rhythm] Performance: resting-grey materials failed (enemies keep their property blocks): " + e); }
            try { if (UseCharacterLods) SeBuildCharacterLods(); }
            catch (Exception e) { Debug.LogError("[God's Rhythm] Performance: character LODs failed part-way (characters keep LOD0): " + e); }
            try { if (UseSceneryLods) SeBuildSceneryLods(); }
            catch (Exception e) { Debug.LogError("[God's Rhythm] Performance: scenery LODs failed part-way (scenery keeps LOD0): " + e); }
        }

        // ------------------------------------------------------------------ resting grey

        /// <summary>
        /// Husks, wisps and the Warden rest at _Saturation 0.05 (they SetSaturation(0.05f) on Awake). Baking that into
        /// their own Toon materials lets BlockTidy drop the property block while they rest, keeping them in the SRP
        /// Batcher. Only the enemy kits' own "Tint" materials under the trials folder are touched, never shared ones.
        /// </summary>
        private static void SeRestGrey()
        {
            var mats = new HashSet<Material>();
            void Take(Renderer[] rs)
            {
                if (rs == null) return;
                foreach (var r in rs)
                {
                    if (r == null) continue;
                    foreach (var m in r.sharedMaterials)
                        if (m != null && m.shader != null && m.shader.name == "GodsRhythm/Toon" && m.name.Contains("Tint") && m.HasProperty("_Saturation") &&
                            AssetDatabase.GetAssetPath(m).StartsWith(SeRoot + "/", StringComparison.Ordinal)) mats.Add(m);
                }
            }
            foreach (var h in UnityEngine.Object.FindObjectsByType<SilentHusk>(FindObjectsInactive.Include, FindObjectsSortMode.None)) Take(h.bodyRenderers);
            foreach (var w in UnityEngine.Object.FindObjectsByType<MuteWisp>(FindObjectsInactive.Include, FindObjectsSortMode.None)) Take(w.bodyRenderers);
            foreach (var g in UnityEngine.Object.FindObjectsByType<GreyWarden>(FindObjectsInactive.Include, FindObjectsSortMode.None)) Take(g.bodyRenderers);
            foreach (var m in mats) { m.SetFloat("_Saturation", 0.05f); EditorUtility.SetDirty(m); }
            AssetDatabase.SaveAssets();
            Debug.Log("[God's Rhythm] Performance: " + mats.Count + " enemy materials rest at saturation 0.05 (no property block while resting).");
        }

        // ------------------------------------------------------------------ 3) scenery LODs

        private static readonly bool UseSceneryLods = true;
        private const int SeSceneryMinTris = 6000;
        private const float SeSceneryLod1Height = 0.12f;

        /// <summary>
        /// Cliff faces, vines, trees, ferns and big props: a long tail of 6-80k-triangle static meshes that make up
        /// most of the island's ~6M triangles. Each gets a decimated child (about 30%) shown below 12% of screen
        /// height, with the same materials and shadow setting, so the look holds. Nothing is LOD-culled: DistanceCull
        /// (which scans renderers on Start, so it finds these children too) still culls by size. Skipped: terrain and
        /// whole-island meshes (decimation would open seams), anything moving, and anything with a game script on it
        /// or above it (scripts may hide just the renderer, which would leave the child showing).
        /// </summary>
        private static void SeBuildSceneryLods()
        {
            string dir = SeRoot + "/SceneryLODs";
            SePrepare(dir);
            var cache = new Dictionary<Mesh, Mesh>();
            int made = 0; long t0 = 0, t1 = 0;
            foreach (var mr in UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (mr == null || !mr.gameObject.isStatic) continue;
                var mf = mr.GetComponent<MeshFilter>();
                if (mf == null || mf.sharedMesh == null) continue;
                var src = mf.sharedMesh;
                int tris = SeTriCount(src);
                if (tris < SeSceneryMinTris) continue;
                if (mr.bounds.size.magnitude > 120f) continue;
                if (mr.GetComponentInParent<LODGroup>(true) != null) continue;
                bool skip = false;
                foreach (var m in mr.sharedMaterials)
                {
                    if (m == null) { skip = true; break; }
                    string n = m.name;
                    if (n.Contains("Island") || n.Contains("Terrain") || n.Contains("Ocean") || n.Contains("Water") || n.Contains("Sand") || n.Contains("Ground")) { skip = true; break; }
                }
                if (skip) continue;
                for (var p = mr.transform; p != null && !skip; p = p.parent)
                    foreach (var mb in p.GetComponents<MonoBehaviour>())
                        if (mb != null && mb.GetType().Namespace != null && mb.GetType().Namespace.StartsWith("GodsRhythm", StringComparison.Ordinal)) { skip = true; break; }
                if (skip) continue;
                if (!cache.TryGetValue(src, out var dm))
                {
                    dm = SeDecimate(src, SeLodShare);
                    if (dm != null) AssetDatabase.CreateAsset(dm, dir + "/Meshes/" + ScSafe(dm.name) + "_" + cache.Count + ".asset");
                    cache[src] = dm;
                }
                if (dm == null) continue;
                var go = new GameObject(mr.name + " LOD1");
                go.transform.SetParent(mr.transform, false);
                go.isStatic = true;
                go.layer = mr.gameObject.layer;
                go.AddComponent<MeshFilter>().sharedMesh = dm;
                var nr = go.AddComponent<MeshRenderer>();
                nr.sharedMaterials = mr.sharedMaterials;
                nr.shadowCastingMode = mr.shadowCastingMode;
                nr.receiveShadows = mr.receiveShadows;
                var lg = mr.gameObject.AddComponent<LODGroup>();
                lg.fadeMode = LODFadeMode.None;
                lg.SetLODs(new[] { new LOD(SeSceneryLod1Height, new Renderer[] { mr }), new LOD(0f, new Renderer[] { nr }) });
                lg.RecalculateBounds();
                made++; t0 += tris; t1 += SeTriCount(dm);
            }
            AssetDatabase.SaveAssets();
            Debug.Log(string.Format("[God's Rhythm] Performance: scenery LODs on {0} meshes ({1} shared): {2} to {3} triangles beyond the switch.", made, cache.Count, t0, t1));
        }

        // ------------------------------------------------------------------ 1) outline passes

        private static void SeCullOutlinePasses()
        {
            var seen = new HashSet<Material>();
            int mats = 0, draws = 0;
            var perMat = new Dictionary<Material, int>();
            foreach (var r in UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (r == null) continue;
                foreach (var m in r.sharedMaterials)
                {
                    if (m == null || m.shader == null || m.shader.name != "GodsRhythm/Toon") continue;
                    perMat.TryGetValue(m, out int c); perMat[m] = c + 1;
                    if (!seen.Add(m)) continue;
                    bool want = !(m.HasProperty("_OutlineEnabled") && m.GetFloat("_OutlineEnabled") < 0.5f);
                    if (m.GetShaderPassEnabled(SeOutlinePass) == want) continue;
                    m.SetShaderPassEnabled(SeOutlinePass, want);
                    EditorUtility.SetDirty(m);
                    if (!want) mats++;
                }
            }
            foreach (var kv in perMat) if (!kv.Key.GetShaderPassEnabled(SeOutlinePass)) draws += kv.Value;
            Debug.Log("[God's Rhythm] Performance: outline pass off on " + mats + " outline-less Toon materials (" + draws +
                      " renderer-material slots no longer draw an invisible outline).");
        }

        // ------------------------------------------------------------------ 2) character LODs

        private static List<Transform> SeFindCharRoots()
        {
            var found = new HashSet<Transform>();
            void Add<T>() where T : Component
            {
                foreach (var c in UnityEngine.Object.FindObjectsByType<T>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                    if (c != null) found.Add(c.transform);
            }
            Add<Villager>(); Add<StoryNpc>(); Add<CastPresence>();
            Add<SilentHusk>(); Add<MuteWisp>(); Add<GreyWarden>(); Add<HushSentry>(); Add<MaestroBoss>();
            var roots = new List<Transform>();
            foreach (var t in found)
            {
                bool nested = false;
                for (var p = t.parent; p != null; p = p.parent) if (found.Contains(p)) { nested = true; break; }
                if (!nested) roots.Add(t);
            }
            return roots;
        }

        private static void SeBuildCharacterLods()
        {
            string dir = SeRoot + "/CharacterLODs";
            SePrepare(dir);
            var meshCache = new Dictionary<Mesh, Mesh>();
            var matCache = new Dictionary<Material, Material>();
            int roots = 0, lodRenderers = 0;
            long tris0 = 0, tris1 = 0;
            foreach (var root in SeFindCharRoots())
            {
                if (root == null || root.GetComponent<LODGroup>() != null) continue;
                var lod0 = new List<Renderer>();
                var lod1 = new List<Renderer>();
                var made = new List<Renderer>();
                foreach (var r in root.GetComponentsInChildren<Renderer>(true))
                {
                    if (!(r is MeshRenderer) && !(r is SkinnedMeshRenderer)) continue;
                    lod0.Add(r);
                    Mesh src = null;
                    if (r is MeshRenderer) { var mf = r.GetComponent<MeshFilter>(); if (mf != null) src = mf.sharedMesh; }
                    int tris = src != null ? SeTriCount(src) : 0;
                    bool decimate = src != null && tris >= SeLodMinTris && SeAllToon(r.sharedMaterials) &&
                                    AssetDatabase.GetAssetPath(src).StartsWith(SeRoot + "/", StringComparison.Ordinal);
                    if (!decimate) { lod1.Add(r); continue; } // small parts, glows, props: drawn at both levels
                    if (!meshCache.TryGetValue(src, out var dm))
                    {
                        dm = SeDecimate(src, SeLodShare);
                        if (dm != null) AssetDatabase.CreateAsset(dm, dir + "/Meshes/" + ScSafe(dm.name) + "_" + meshCache.Count + ".asset");
                        meshCache[src] = dm;
                    }
                    if (dm == null) { lod1.Add(r); continue; }
                    var go = new GameObject(r.name + " LOD1");
                    go.transform.SetParent(r.transform, false);
                    go.isStatic = r.gameObject.isStatic;
                    go.layer = r.gameObject.layer;
                    go.AddComponent<MeshFilter>().sharedMesh = dm;
                    var nr = go.AddComponent<MeshRenderer>();
                    var mats = r.sharedMaterials;
                    for (int i = 0; i < mats.Length; i++) mats[i] = SeLodMaterial(mats[i], matCache, dir + "/Materials");
                    nr.sharedMaterials = mats;
                    nr.shadowCastingMode = ShadowCastingMode.Off;
                    nr.receiveShadows = r.receiveShadows;
                    lod1.Add(nr);
                    made.Add(nr);
                    tris0 += tris; tris1 += SeTriCount(dm);
                }
                if (made.Count == 0) continue;
                var lg = root.gameObject.AddComponent<LODGroup>();
                lg.fadeMode = LODFadeMode.None;
                lg.SetLODs(new[] { new LOD(SeLod1Height, lod0.ToArray()), new LOD(SeLodCullHeight, lod1.ToArray()) });
                lg.RecalculateBounds();
                SeAppendRuntimeRenderers(root, made);
                roots++; lodRenderers += made.Count;
            }
            AssetDatabase.SaveAssets();
            Debug.Log(string.Format("[God's Rhythm] Performance: LODs on {0} characters ({1} LOD1 renderers, {2} shared meshes): the decimated parts drop from {3} to {4} triangles at LOD1, no LOD1 shadows or outlines.",
                roots, lodRenderers, meshCache.Count, tris0, tris1));
        }

        /// <summary>The runtime tints (_Saturation) and flashes every renderer in these arrays: LOD1 must be in them too.</summary>
        private static void SeAppendRuntimeRenderers(Transform root, List<Renderer> made)
        {
            Renderer[] Join(Renderer[] a) { var l = new List<Renderer>(a ?? new Renderer[0]); foreach (var r in made) if (!l.Contains(r)) l.Add(r); return l.ToArray(); }
            foreach (var h in root.GetComponentsInChildren<SilentHusk>(true)) { h.bodyRenderers = Join(h.bodyRenderers); EditorUtility.SetDirty(h); }
            foreach (var w in root.GetComponentsInChildren<MuteWisp>(true)) { w.bodyRenderers = Join(w.bodyRenderers); EditorUtility.SetDirty(w); }
            foreach (var g in root.GetComponentsInChildren<GreyWarden>(true)) { g.bodyRenderers = Join(g.bodyRenderers); EditorUtility.SetDirty(g); }
            foreach (var mb in root.GetComponentsInChildren<MaestroBoss>(true)) { mb.bodyRenderers = Join(mb.bodyRenderers); EditorUtility.SetDirty(mb); }
        }

        private static bool SeAllToon(Material[] mats)
        {
            if (mats == null || mats.Length == 0) return false;
            foreach (var m in mats) if (m == null || m.shader == null || m.shader.name != "GodsRhythm/Toon") return false;
            return true;
        }

        private static int SeTriCount(Mesh m)
        {
            long t = 0;
            for (int i = 0; i < m.subMeshCount; i++) t += m.GetIndexCount(i) / 3;
            return (int)t;
        }

        /// <summary>A shared copy of a Toon material without the outline pass (LOD1 is a few pixels tall: the line would be noise).</summary>
        private static Material SeLodMaterial(Material src, Dictionary<Material, Material> cache, string dir)
        {
            if (src == null) return null;
            if (cache.TryGetValue(src, out var m)) return m;
            m = new Material(src) { name = src.name + " LOD" };
            if (m.HasProperty("_OutlineEnabled")) m.SetFloat("_OutlineEnabled", 0f);
            m.SetShaderPassEnabled(SeOutlinePass, false);
            AssetDatabase.CreateAsset(m, dir + "/" + ScSafe(m.name) + "_" + cache.Count + ".mat");
            cache[src] = m;
            return m;
        }

        // ------------------------------------------------------------------ decimation

        /// <summary>
        /// Vertex clustering to about <paramref name="share"/> of the triangles. A cluster key is the grid cell plus the
        /// dominant normal axis and the atlas half (u &lt; 0.5 front picture / back picture), so the two faces of a thin
        /// shell, its rim and the two painted halves never collapse into each other. Submeshes are kept.
        /// </summary>
        private static Mesh SeDecimate(Mesh src, float share)
        {
            var v = src.vertices; var n = src.normals; var uv = src.uv; var col = src.colors;
            if (v.Length == 0) return null;
            bool hasN = n != null && n.Length == v.Length, hasUv = uv != null && uv.Length == v.Length, hasC = col != null && col.Length == v.Length;
            int subs = src.subMeshCount;
            var tri = new int[subs][];
            int total = 0;
            for (int s = 0; s < subs; s++) { tri[s] = src.GetTriangles(s); total += tri[s].Length / 3; }
            if (total < 8) return null;
            int target = Mathf.Max(4, Mathf.RoundToInt(total * share));
            float diag = Mathf.Max(1e-4f, src.bounds.size.magnitude);
            float cell = diag / Mathf.Sqrt(total) * 1.6f;
            SeCluster best = null;
            for (int it = 0; it < 8; it++)
            {
                var c = SeClusterAt(v, n, uv, col, hasN, hasUv, hasC, tri, cell);
                int cnt = c.TriCount;
                if (best == null || Mathf.Abs(cnt - target) < Mathf.Abs(best.TriCount - target)) best = c;
                if (cnt > target * 1.12f) cell *= 1.25f;
                else if (cnt < target * 0.8f) cell /= 1.15f;
                else break;
            }
            if (best == null || best.TriCount == 0 || best.TriCount > total * 0.75f) return null;
            var mesh = new Mesh { name = src.name + " LOD1" };
            if (best.V.Count > 65000) mesh.indexFormat = IndexFormat.UInt32;
            mesh.SetVertices(best.V);
            if (hasN) mesh.SetNormals(best.N);
            if (hasUv) mesh.SetUVs(0, best.UV);
            if (hasC) mesh.SetColors(best.C);
            mesh.subMeshCount = subs;
            for (int s = 0; s < subs; s++) mesh.SetTriangles(best.T[s], s);
            if (!hasN) mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            if (hasUv) mesh.RecalculateTangents();
            return mesh;
        }

        private sealed class SeCluster
        {
            public readonly List<Vector3> V = new List<Vector3>(), N = new List<Vector3>();
            public readonly List<Vector2> UV = new List<Vector2>();
            public readonly List<Color> C = new List<Color>();
            public List<int>[] T;
            public int TriCount;
        }

        private static SeCluster SeClusterAt(Vector3[] v, Vector3[] n, Vector2[] uv, Color[] col, bool hasN, bool hasUv, bool hasC, int[][] tri, float cell)
        {
            var res = new SeCluster { T = new List<int>[tri.Length] };
            var map = new Dictionary<long, int>();
            var remap = new int[v.Length];
            var cnt = new List<int>();
            float inv = 1f / cell;
            for (int i = 0; i < v.Length; i++)
            {
                long ix = Mathf.FloorToInt(v[i].x * inv) + 32768, iy = Mathf.FloorToInt(v[i].y * inv) + 32768, iz = Mathf.FloorToInt(v[i].z * inv) + 32768;
                int bin = 0;
                if (hasN)
                {
                    Vector3 q = n[i]; float ax = Mathf.Abs(q.x), ay = Mathf.Abs(q.y), az = Mathf.Abs(q.z);
                    bin = ax >= ay && ax >= az ? (q.x >= 0 ? 0 : 1) : ay >= az ? (q.y >= 0 ? 2 : 3) : (q.z >= 0 ? 4 : 5);
                }
                int half = hasUv && uv[i].x >= 0.5f ? 1 : 0;
                long key = (ix & 0xFFFF) | ((iy & 0xFFFF) << 16) | ((iz & 0xFFFF) << 32) | ((long)bin << 48) | ((long)half << 52);
                if (!map.TryGetValue(key, out int k))
                {
                    k = res.V.Count; map[key] = k;
                    res.V.Add(Vector3.zero); res.N.Add(Vector3.zero); res.UV.Add(Vector2.zero); res.C.Add(Color.clear); cnt.Add(0);
                }
                remap[i] = k;
                res.V[k] += v[i];
                if (hasN) res.N[k] += n[i];
                if (hasUv) res.UV[k] += uv[i];
                if (hasC) res.C[k] += col[i];
                cnt[k]++;
            }
            for (int k = 0; k < res.V.Count; k++)
            {
                float f = 1f / cnt[k];
                res.V[k] *= f;
                res.N[k] = res.N[k].sqrMagnitude > 1e-12f ? res.N[k].normalized : Vector3.up;
                res.UV[k] *= f;
                res.C[k] *= f;
            }
            var seen = new HashSet<long>();
            for (int s = 0; s < tri.Length; s++)
            {
                var t = new List<int>(tri[s].Length / 3);
                for (int i = 0; i + 2 < tri[s].Length; i += 3)
                {
                    int a = remap[tri[s][i]], b = remap[tri[s][i + 1]], c = remap[tri[s][i + 2]];
                    if (a == b || b == c || a == c) continue;
                    // the same triangle twice (two source triangles collapsed onto one): keep one
                    int lo = Mathf.Min(a, Mathf.Min(b, c)), hi = Mathf.Max(a, Mathf.Max(b, c)), mid = a + b + c - lo - hi;
                    long tk = ((long)s << 60) ^ ((long)lo << 40) ^ ((long)mid << 20) ^ hi;
                    if (!seen.Add(tk)) continue;
                    t.Add(a); t.Add(b); t.Add(c);
                }
                res.T[s] = t;
                res.TriCount += t.Count / 3;
            }
            return res;
        }
    }
}

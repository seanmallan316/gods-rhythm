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
    /// Foliage module: lush GPU grass meadows (GrassField) on the home island and Shrine Isle, and living
    /// bushes and trees (FoliageInteraction) that rustle and shed leaves when Asa brushes past or strikes them.
    /// </summary>
    public static partial class PrototypeSceneBuilder
    {
        private const float FoliageCell = 0.5f;
        // Home island grass: full density within this distance (m) of the old island's centre, then (over 20 m)
        // this fraction of it in the wilderness, patched by a meadow noise. The whole field is capped at
        // FoliageGrassBladeCap blades (GrassField's default bladesPerSquareMetre is assumed).
        // In the wilderness the budget goes to the open meadows near the paths and tracks: woods (WildForest) and slopes
        // keep only a thin layer, so the cap thins the far forest floor instead of every meadow alike.
        private const float FoliageFullGrassRange = 60f, FoliageWildGrass = 0.7f;
        private const float FoliageBladesPerSquareMetre = 56f;
        private const double FoliageGrassBladeCap = 600000;
        private const double FoliageShrineBladeCap = 120000; // Shrine Isle (was ~400k blades)

        static partial void BuildFoliage(IslandGenerator gen, Transform island, Mats m, GameObject systems)
        {
            Physics.SyncTransforms();

            // ---------------- Grass meadows
            var grassMat = FoliageGrassMaterial();
            var avoid = new List<Vector3>();
            foreach (var cg in Object.FindObjectsByType<CuttableGrass>(FindObjectsSortMode.None)) avoid.Add(cg.transform.position);
            FoliageBuildGrassField(gen, island, grassMat, "Grass Field (Home Island)", avoid, true, 1, FoliageGrassBladeCap);
            var isle = GameObject.Find("Shrine Isle");
            if (isle != null)
            {
                var gen2 = isle.GetComponent<IslandGenerator>();
                if (gen2 != null) FoliageBuildGrassField(gen2, isle.transform, grassMat, "Grass Field (Shrine Isle)", avoid, false, 2, FoliageShrineBladeCap);
            }

            // ---------------- Living bushes and trees
            Mesh leafMesh = SaveMesh(FoliageLeafMesh().ToMesh("FallingLeaf"), "FallingLeaf");
            Material leafMat = m.FXPuff; // tinted copies are made at runtime
            int bushes = 0, trees = 0;
            var nature = GameObject.Find("Nature");
            if (nature != null)
            {
                bushes = FoliageSplitBushes(nature.transform, leafMesh, leafMat);
                trees += FoliageTrees(nature.transform, leafMesh, leafMat);
            }
            var isleNature = GameObject.Find("Shrine Isle Nature");
            if (isleNature != null) trees += FoliageTrees(isleNature.transform, leafMesh, leafMat);
            TreeClimbData.Clear();
            Debug.Log($"[God's Rhythm] Foliage: {bushes} interactive bushes, {trees} interactive trees.");
        }

        // ================================================================== grass

        private static Material FoliageGrassMaterial()
        {
            var mat = Mats.Make("GrassBlades", "GodsRhythm/Grass", "Universal Render Pipeline/Unlit", Color.white);
            // Lighting matched to the island ground (Mats.Island) so blade roots melt into the terrain.
            Mats.SetColor(mat, "_ShadeColor", new Color(0.70f, 0.70f, 0.82f));
            Mats.SetFloat(mat, "_BandThreshold", 0.42f);
            Mats.SetFloat(mat, "_BandSoftness", 0.16f);
            Mats.SetFloat(mat, "_AmbientStrength", 0.22f);
            Mats.SetFloat(mat, "_PaintStrength", 0.14f);
            Mats.SetFloat(mat, "_PaintScale", 0.05f);
            Mats.SetColor(mat, "_TipColor", new Color(0.86f, 0.93f, 0.50f));
            Mats.SetFloat(mat, "_TipBlend", 0.28f);
            Mats.SetFloat(mat, "_TipBrightness", 1.22f);
            Mats.SetFloat(mat, "_RootDarken", 0.3f);
            Mats.SetFloat(mat, "_BladeWidth", 0.055f);
            Mats.SetFloat(mat, "_WindBend", 0.38f);
            Mats.SetFloat(mat, "_GustStrength", 0.75f);
            Mats.SetFloat(mat, "_GustSpeed", 0.95f);
            Mats.SetFloat(mat, "_GustScale", 0.13f);
            Mats.SetFloat(mat, "_PushStrength", 1.15f);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        /// <summary>
        /// Bakes the island's grass cells (0.5 m): ground height, slope and colour, and a density that is zero on
        /// sand, cliffs, paths, at the centre of each reserved place and wherever something with a collider
        /// stands (huts, rocks, trunks, chests, platforms), found with one raycast and one overlap per cell.
        /// </summary>
        private static void FoliageBuildGrassField(IslandGenerator gen, Transform island, Material mat, string name,
            List<Vector3> avoid, bool homeVillage, int seed, double bladeCap)
        {
            float extent = gen.LandRadius * 1.25f; // the coast wobbles out to ~1.19 radii
            Vector3 c = gen.LandCentreWorld;       // the island origin, or an extended island's land centre
            var origin = new Vector2(c.x - extent, c.z - extent);
            int width = Mathf.CeilToInt(extent * 2f / FoliageCell);
            var idx = new List<int>();
            var heights = new List<float>();
            var cellCol = new List<Color>();
            var dens = new List<float>();
            var wildCell = new List<bool>();
            var slopes = new List<int>();
            var overlap = new Collider[16];
            int mask = ~(1 << 2); // skip Ignore Raycast (grass-clump triggers and the like)
            var village = new Vector2(-1f, -29f);

            for (int iz = 0; iz < width; iz++)
                for (int ix = 0; ix < width; ix++)
                {
                    float wx = origin.x + (ix + 0.5f) * FoliageCell, wz = origin.y + (iz + 0.5f) * FoliageCell;
                    Vector3 lp = island.InverseTransformPoint(new Vector3(wx, c.y, wz));
                    float h = gen.HeightAt(lp.x, lp.z);
                    if (h < gen.beachHeight + 0.1f) continue;
                    var lp3 = new Vector3(lp.x, h, lp.z);
                    Vector3 n = Normal(gen, lp3);
                    float slope = 1f - n.y;
                    if (slope > 0.3f) continue;

                    float ragged = Mathf.PerlinNoise(lp.x * 0.4f + 3.3f, lp.z * 0.4f - 1.1f) - 0.5f;
                    float d = FoliageSmooth(gen.beachHeight + 0.2f, gen.beachHeight + 0.75f, h + ragged * 0.3f); // sand edge
                    d *= 1f - FoliageSmooth(0.16f, 0.3f, slope);                                                 // cliffs
                    if (d <= 0.01f) continue;
                    float pd = gen.PathDistance(new Vector2(lp.x, lp.z));
                    d *= FoliageSmooth(gen.pathWidth * 0.55f, gen.pathWidth * 1.3f, pd + ragged * 0.5f);         // paths
                    if (d <= 0.01f) continue;
                    Color col = gen.ColourAt(lp3, n);
                    d *= FoliageSmooth(0f, 0.1f, col.g - Mathf.Max(col.r, col.b));                              // grass-coloured ground only
                    if (d <= 0.01f) continue;
                    float lush = Mathf.PerlinNoise(lp.x * 0.07f + 11f, lp.z * 0.07f - 4f);
                    d *= Mathf.Lerp(0.5f, 1f, FoliageSmooth(0.2f, 0.7f, lush));                                 // lush meadows, thinner patches
                    Vector3 wp = island.TransformPoint(lp3);
                    d *= FoliageReserveFactor(wp);
                    if (homeVillage)
                    {
                        float vd = Vector2.Distance(new Vector2(lp.x, lp.z), village);
                        if (vd < 13f) d *= Mathf.Lerp(0.45f, 1f, FoliageSmooth(8f, 13f, vd));                  // a trodden village green
                    }
                    // The wilderness beyond the old island: meadow patches, thick in the open near the paths and tracks,
                    // thin under the woods and on the slopes.
                    bool wild = false;
                    if (gen.coreRadius > 0f)
                    {
                        float wt = FoliageSmooth(FoliageFullGrassRange, FoliageFullGrassRange + 20f, new Vector2(lp.x, lp.z).magnitude);
                        if (wt > 0f)
                        {
                            float meadow = Mathf.PerlinNoise(lp.x * 0.018f + 71f, lp.z * 0.018f - 23f);
                            float patch = Mathf.Lerp(0.25f, 1.9f, FoliageSmooth(0.3f, 0.72f, meadow));
                            float forest = gen.WildForest(lp.x, lp.z);
                            float slopeKeep = Mathf.Lerp(1f, 0.3f, FoliageSmooth(0.07f, 0.24f, slope));
                            float near = 1f - FoliageSmooth(6f, 32f, Mathf.Min(pd, gen.TrackDistance(new Vector2(lp.x, lp.z))));
                            float wildD = FoliageWildGrass * patch * Mathf.Lerp(1f, 0.1f, forest) * slopeKeep * Mathf.Lerp(0.35f, 1.3f, near);
                            d *= Mathf.Lerp(1f, Mathf.Min(wildD, 1f), wt);
                            wild = true;
                        }
                    }
                    for (int a = 0; a < avoid.Count && d > 0f; a++)
                    {
                        float ax = avoid[a].x - wp.x, az = avoid[a].z - wp.z;
                        if (ax * ax + az * az < 0.55f * 0.55f) d = 0f; // under a cuttable tall-grass clump
                    }
                    if (d <= 0.01f) continue;

                    // Something standing here? (A roof, rock, trunk, chest, platform, wall...)
                    float groundY = wp.y;
                    if (Physics.Raycast(new Vector3(wx, groundY + 4f, wz), Vector3.down, out RaycastHit hit, 4.6f, mask, QueryTriggerInteraction.Ignore))
                    {
                        if (!gen.IsIslandCollider(hit.collider)) continue;
                        groundY = hit.point.y;
                    }
                    int count = Physics.OverlapSphereNonAlloc(new Vector3(wx, groundY + 0.5f, wz), 0.32f, overlap, mask, QueryTriggerInteraction.Ignore);
                    bool blocked = false;
                    for (int k = 0; k < count; k++)
                    {
                        var oc = overlap[k];
                        if (oc == null || gen.IsIslandCollider(oc) || oc is CharacterController) continue;
                        if (oc.attachedRigidbody != null && !oc.attachedRigidbody.isKinematic) continue; // things that move
                        blocked = true;
                        break;
                    }
                    if (blocked) continue;

                    Vector3 nw = island.TransformDirection(n);
                    float ny = Mathf.Max(nw.y, 0.2f);
                    idx.Add(ix + iz * width);
                    heights.Add(groundY);
                    cellCol.Add(col);
                    dens.Add(d);
                    wildCell.Add(wild);
                    slopes.Add(GrassField.PackSlope(-nw.x / ny, -nw.z / ny));
                }

            // Blade budget: GrassField scatters density x bladesPerSquareMetre x cell area per cell. Over the cap, the
            // wilderness thins first (then everything, if the core alone is over).
            float perCell = FoliageBladesPerSquareMetre * FoliageCell * FoliageCell;
            double coreBlades = 0, wildBlades = 0;
            for (int i = 0; i < dens.Count; i++)
                if (wildCell[i]) wildBlades += dens[i] * perCell; else coreBlades += dens[i] * perCell;
            float wildScale = 1f, allScale = 1f;
            if (coreBlades + wildBlades > bladeCap)
            {
                if (coreBlades >= bladeCap) { wildScale = 0f; allScale = (float)(bladeCap / coreBlades); }
                else wildScale = (float)((bladeCap - coreBlades) / System.Math.Max(wildBlades, 1.0));
            }
            var colours = new List<int>(dens.Count);
            for (int i = 0; i < dens.Count; i++)
                colours.Add(GrassField.PackColour(cellCol[i], dens[i] * allScale * (wildCell[i] ? wildScale : 1f)));

            var go = new GameObject(name);
            go.isStatic = false;
            var field = go.AddComponent<GrassField>();
            field.material = mat;
            field.seed = seed;
            field.SetCells(origin, FoliageCell, width, idx.ToArray(), heights.ToArray(), colours.ToArray(), slopes.ToArray());
            EditorUtility.SetDirty(field);
            Debug.Log($"[God's Rhythm] {name}: {idx.Count} grass cells, {field.BladeCount} blades (cap {bladeCap:0}; core {coreBlades:0}, wilderness {wildBlades * wildScale:0} after x{wildScale:0.00}).");
            if (idx.Count > 0 && field.BladeCount == 0)
                Debug.LogWarning("[God's Rhythm] " + name + " has grass cells but no blades: check the Console for errors in GodsRhythm/Grass " +
                                 "(the material falls back to Unlit and GrassField switches itself off).");
        }

        /// <summary>1 away from places, 0 at the centre of each reserved place (at most 3.2 m), soft between.</summary>
        private static float FoliageReserveFactor(Vector3 wp)
        {
            float f = 1f;
            var q = new Vector2(wp.x, wp.z);
            foreach (var (centre, r) in Clear)
            {
                float clearR = Mathf.Min(r - 1.2f, 3.2f);
                if (clearR <= 0f) continue;
                float dist = (q - centre).magnitude;
                if (dist > clearR + 1f) continue;
                f = Mathf.Min(f, FoliageSmooth(clearR, clearR + 1f, dist));
            }
            return f;
        }

        private static float FoliageSmooth(float edge0, float edge1, float x)
        {
            float t = Mathf.Clamp01((x - edge0) / Mathf.Max(edge1 - edge0, 1e-5f));
            return t * t * (3f - 2f * t);
        }

        // ================================================================== bushes

        /// <summary>
        /// BuildBushes merges every bush into one static mesh, which can't rustle one bush at a time. This
        /// splits it back into one object per bush (connected blobs that touch are one bush, flowers included),
        /// each with its pivot at its base and a FoliageInteraction. Bushes that ended up inside places reserved
        /// after they were scattered (husk camps, the waterfall outcrop...) are dropped.
        /// </summary>
        private static int FoliageSplitBushes(Transform nature, Mesh leafMesh, Material leafMat)
        {
            Transform src = null;
            foreach (Transform ch in nature)
                if (ch.name == "Bushes" && ch.GetComponent<MeshFilter>() != null) { src = ch; break; }
            if (src == null) return 0;
            var srcMf = src.GetComponent<MeshFilter>();
            var srcMr = src.GetComponent<MeshRenderer>();
            var mesh = srcMf.sharedMesh;
            if (mesh == null || mesh.vertexCount == 0) return 0;

            Vector3[] v = mesh.vertices;
            Vector3[] nrm = mesh.normals;
            Color[] col = mesh.colors;
            int[] tri = mesh.triangles;
            bool hasN = nrm != null && nrm.Length == v.Length;
            bool hasC = col != null && col.Length == v.Length;
            var l2w = src.localToWorldMatrix;
            var world = new Vector3[v.Length];
            for (int i = 0; i < v.Length; i++) world[i] = l2w.MultiplyPoint3x4(v[i]);

            // 1) Connected pieces (each blob or flower is one closed piece with shared vertices).
            var parent = new int[v.Length];
            for (int i = 0; i < parent.Length; i++) parent[i] = i;
            for (int t = 0; t + 2 < tri.Length; t += 3)
            {
                FoliageUnion(parent, tri[t], tri[t + 1]);
                FoliageUnion(parent, tri[t + 1], tri[t + 2]);
            }
            var pieceOf = new int[v.Length];
            var pieceIds = new Dictionary<int, int>();
            var pSum = new List<Vector3>();
            var pCount = new List<int>();
            for (int i = 0; i < v.Length; i++)
            {
                int root = FoliageFind(parent, i);
                if (!pieceIds.TryGetValue(root, out int id))
                {
                    id = pSum.Count;
                    pieceIds[root] = id;
                    pSum.Add(Vector3.zero);
                    pCount.Add(0);
                }
                pieceOf[i] = id;
                pSum[id] += world[i];
                pCount[id]++;
            }
            int pieces = pSum.Count;
            var pCentre = new Vector3[pieces];
            var pRadius = new float[pieces];
            for (int p = 0; p < pieces; p++) pCentre[p] = pSum[p] / Mathf.Max(1, pCount[p]);
            for (int i = 0; i < v.Length; i++)
            {
                int p = pieceOf[i];
                pRadius[p] = Mathf.Max(pRadius[p], (world[i] - pCentre[p]).magnitude);
            }

            // 2) Pieces that touch (or nearly) belong to the same bush.
            var bushParent = new int[pieces];
            for (int p = 0; p < pieces; p++) bushParent[p] = p;
            for (int a = 0; a < pieces; a++)
                for (int b = a + 1; b < pieces; b++)
                {
                    float reach = pRadius[a] + pRadius[b] + 0.2f;
                    if ((pCentre[a] - pCentre[b]).sqrMagnitude < reach * reach) FoliageUnion(bushParent, a, b);
                }
            // A stray flower that touched nothing joins the nearest real bush within 1.5 m.
            var groupVerts = new Dictionary<int, int>();
            for (int p = 0; p < pieces; p++)
            {
                int r = FoliageFind(bushParent, p);
                groupVerts.TryGetValue(r, out int nv0);
                groupVerts[r] = nv0 + pCount[p];
            }
            for (int p = 0; p < pieces; p++)
            {
                if (groupVerts[FoliageFind(bushParent, p)] >= 40) continue;
                int best = -1;
                float bestD = 1.5f * 1.5f;
                for (int q = 0; q < pieces; q++)
                {
                    if (groupVerts[FoliageFind(bushParent, q)] < 40) continue;
                    float dq = (pCentre[p] - pCentre[q]).sqrMagnitude;
                    if (dq < bestD) { bestD = dq; best = q; }
                }
                if (best >= 0) FoliageUnion(bushParent, best, p);
            }

            // 3) Vertices and triangles per bush.
            var bushOfPiece = new Dictionary<int, int>();
            var bushVerts = new List<List<int>>();
            var vertBush = new int[v.Length];
            for (int i = 0; i < v.Length; i++)
            {
                int root = FoliageFind(bushParent, pieceOf[i]);
                if (!bushOfPiece.TryGetValue(root, out int bi))
                {
                    bi = bushVerts.Count;
                    bushOfPiece[root] = bi;
                    bushVerts.Add(new List<int>());
                }
                vertBush[i] = bi;
                bushVerts[bi].Add(i);
            }
            var bushTris = new List<List<int>>();
            for (int bi = 0; bi < bushVerts.Count; bi++) bushTris.Add(new List<int>());
            for (int t = 0; t + 2 < tri.Length; t += 3) bushTris[vertBush[tri[t]]].Add(t);

            var remap = new int[v.Length];
            int made = 0;
            for (int bi = 0; bi < bushVerts.Count; bi++)
            {
                var vs = bushVerts[bi];
                if (vs.Count < 3 || bushTris[bi].Count == 0) continue;
                Vector3 sum = Vector3.zero;
                float minY = float.MaxValue, maxY = float.MinValue;
                foreach (int i in vs)
                {
                    sum += world[i];
                    minY = Mathf.Min(minY, world[i].y);
                    maxY = Mathf.Max(maxY, world[i].y);
                }
                Vector3 avg = sum / vs.Count;
                var pivot = new Vector3(avg.x, minY, avg.z);
                if (IsReserved(pivot, 0f)) continue; // a place was built here after the bushes

                var go = new GameObject("Bush");
                go.transform.SetParent(nature, false);
                go.transform.position = pivot;
                go.transform.rotation = Quaternion.identity;
                go.isStatic = false;
                var w2l = go.transform.worldToLocalMatrix;
                var nv = new List<Vector3>(vs.Count);
                var nn = new List<Vector3>(vs.Count);
                var nc = new List<Color>(vs.Count);
                float reachXZ = 0f;
                for (int k = 0; k < vs.Count; k++)
                {
                    int i = vs[k];
                    remap[i] = k;
                    nv.Add(w2l.MultiplyPoint3x4(world[i]));
                    if (hasN) nn.Add(w2l.MultiplyVector(l2w.MultiplyVector(nrm[i])).normalized);
                    nc.Add(hasC ? col[i] : Color.white);
                    reachXZ = Mathf.Max(reachXZ, new Vector2(world[i].x - pivot.x, world[i].z - pivot.z).magnitude);
                }
                var nt = new List<int>(bushTris[bi].Count * 3);
                foreach (int t in bushTris[bi])
                {
                    // A triangle's three vertices are always in the same piece, so the same bush.
                    nt.Add(remap[tri[t]]); nt.Add(remap[tri[t + 1]]); nt.Add(remap[tri[t + 2]]);
                }
                var bm = new Mesh { name = "Bush" };
                bm.SetVertices(nv);
                if (hasN) bm.SetNormals(nn);
                bm.SetColors(nc);
                bm.SetTriangles(nt, 0);
                if (!hasN) bm.RecalculateNormals();
                bm.RecalculateBounds();
                SaveMesh(bm, "Bush");

                go.AddComponent<MeshFilter>().sharedMesh = bm;
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterials = srcMr != null ? srcMr.sharedMaterials : new Material[0];
                if (srcMr != null)
                {
                    mr.shadowCastingMode = srcMr.shadowCastingMode;
                    mr.receiveShadows = srcMr.receiveShadows;
                }

                FoliageLeafColours(nc, nv, out Color leaf, out Color petal);
                var fi = go.AddComponent<FoliageInteraction>();
                fi.kind = FoliageInteraction.Kind.Bush;
                fi.radius = Mathf.Max(0.3f, reachXZ);
                fi.height = Mathf.Max(0.3f, maxY - minY);
                fi.canopyHeight = fi.height * 0.55f;
                fi.leafColor = leaf;
                fi.petalColor = petal;
                fi.leafMesh = leafMesh;
                fi.leafMaterial = leafMat;
                fi.maxTilt = 10f;
                go.AddComponent<CullOverride>().distance = 150f; // small, but they pop visibly across the bigger island
                made++;
            }

            if (made > 0)
            {
                string oldPath = AssetDatabase.GetAssetPath(mesh);
                Object.DestroyImmediate(src.gameObject);
                if (!string.IsNullOrEmpty(oldPath) && oldPath.StartsWith(GenMeshes)) AssetDatabase.DeleteAsset(oldPath);
            }
            return made;
        }

        private static int FoliageFind(int[] parent, int i)
        {
            while (parent[i] != i)
            {
                parent[i] = parent[parent[i]];
                i = parent[i];
            }
            return i;
        }

        private static void FoliageUnion(int[] parent, int a, int b)
        {
            int ra = FoliageFind(parent, a), rb = FoliageFind(parent, b);
            if (ra != rb) parent[rb] = ra;
        }

        /// <summary>Leaf colour = average green of the upper foliage; petal colour = average of the flowers (alpha 0 if none).</summary>
        private static void FoliageLeafColours(List<Color> colours, List<Vector3> localVerts, out Color leaf, out Color petal)
        {
            float maxY = float.MinValue;
            foreach (var p in localVerts) maxY = Mathf.Max(maxY, p.y);
            Color leafSum = Color.clear, petalSum = Color.clear;
            int leafN = 0, petalN = 0;
            for (int i = 0; i < colours.Count; i++)
            {
                Color c = colours[i];
                bool green = c.g >= c.r && c.g >= c.b;
                float sat = Mathf.Max(c.r, Mathf.Max(c.g, c.b)) - Mathf.Min(c.r, Mathf.Min(c.g, c.b));
                if (green && localVerts[i].y > maxY * 0.45f) { leafSum += c; leafN++; }
                else if (!green && sat > 0.25f) { petalSum += c; petalN++; }
            }
            leaf = leafN > 0 ? leafSum / leafN : new Color(0.36f, 0.62f, 0.24f);
            leaf.a = 1f;
            if (petalN >= 6) { petal = petalSum / petalN; petal.a = 1f; }
            else petal = new Color(1f, 1f, 1f, 0f);
        }

        // ================================================================== trees

        private static int FoliageTrees(Transform root, Mesh leafMesh, Material leafMat)
        {
            int made = 0;
            foreach (Transform ch in root)
            {
                string n = ch.name;
                FoliageInteraction.Kind kind;
                if (n == "Tree") kind = FoliageInteraction.Kind.Tree;
                else if (n == "Pine") kind = FoliageInteraction.Kind.Pine;
                else if (n == "Palm") kind = FoliageInteraction.Kind.Palm;
                else continue;
                var mf = ch.GetComponent<MeshFilter>();
                if (mf == null || mf.sharedMesh == null || ch.GetComponent<FoliageInteraction>() != null) continue;

                // Static batching would freeze the rustle: keep every other static flag.
                var flags = GameObjectUtility.GetStaticEditorFlags(ch.gameObject);
                GameObjectUtility.SetStaticEditorFlags(ch.gameObject, flags & ~StaticEditorFlags.BatchingStatic);

                var mesh = mf.sharedMesh;
                Bounds b = mesh.bounds;
                float s = ch.lossyScale.y;
                var verts = new List<Vector3>(mesh.vertices);
                var cols = new List<Color>(mesh.colors);
                Color leaf = new Color(0.36f, 0.62f, 0.24f), petal;
                if (cols.Count == verts.Count && cols.Count > 0) FoliageLeafColours(cols, verts, out leaf, out petal);

                var fi = ch.gameObject.AddComponent<FoliageInteraction>();
                fi.kind = kind;
                fi.radius = Mathf.Max(b.extents.x, b.extents.z) * s;
                fi.height = b.max.y * s;
                fi.canopyHeight = b.max.y * s * (kind == FoliageInteraction.Kind.Palm ? 0.88f : kind == FoliageInteraction.Kind.Pine ? 0.6f : 0.72f);
                var cap = ch.GetComponent<CapsuleCollider>();
                fi.trunkRadius = (cap != null ? cap.radius : 0.28f) * s;
                fi.leafColor = leaf;
                fi.petalColor = new Color(1f, 1f, 1f, 0f);
                fi.leafMesh = leafMesh;
                fi.leafMaterial = leafMat;
                fi.maxTilt = 3f;
                fi.gustLeafChance = kind == FoliageInteraction.Kind.Tree ? 0.3f : 0.12f;
                // Broadleaf trees and palms from BuildTrees carry their trunk curve: Asa can climb them.
                if (kind != FoliageInteraction.Kind.Pine && TreeClimbData.TryGetValue(ch, out var climb))
                {
                    fi.climbable = true;
                    fi.trunkBend = climb.Bend;
                    fi.trunkTop = climb.Top;
                    fi.perchPoint = climb.Perch;
                }
                made++;
            }
            return made;
        }

        // ================================================================== leaf mesh

        /// <summary>A small double-sided leaf (~0.15 m), slightly folded along its midrib.</summary>
        private static B FoliageLeafMesh()
        {
            var b = new B();
            Vector3 stem = new Vector3(0f, 0f, -0.06f), tip = new Vector3(0f, 0f, 0.09f);
            Vector3 left = new Vector3(-0.045f, 0.012f, 0.01f), right = new Vector3(0.045f, 0.012f, 0.01f);
            Color c = Color.white;
            // Front and back faces (the toon pass culls back faces).
            b.FlatTri(stem, left, tip, c, c, c);
            b.FlatTri(stem, tip, right, c, c, c);
            b.FlatTri(stem, tip, left, c, c, c);
            b.FlatTri(stem, right, tip, c, c, c);
            return b;
        }
    }
}

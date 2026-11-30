using System.Collections.Generic;
using GodsRhythm.Game;
using UnityEngine;
using UnityEngine.Rendering;
using B = GodsRhythm.EditorTools.ProceduralMeshes.Builder;

namespace GodsRhythm.EditorTools
{
    // Darach, "the Oakheart" (Scottish Gaelic darach, oak): a forest-spirit Clydesdale of living wood, his hidden
    // glade in the north woods (ring of mossy stones, roots, ferns, a spring, fireflies, a soft green light shaft)
    // and the glowing sweetroots in the woods around it. Runtime: DarachHorse, DarachGlade, Sweetroot.
    //
    // The horse is one skinned rig (35 bones: body, pelvis, chest, two neck bones, head, mane and forelock bones,
    // four legs of upper / lower / cannon / hoof plus a fetlock-feather bone, six tail bones) with three skinned
    // renderers: the bark body (a signed-distance sculpt with carved muscle masses and bark grain, the only one that
    // casts shadows), the foliage (layered rounded oak-leaf mane, moss, ferns on the back, the fern tail, fetlock
    // feathers, twig antlers) and the soft green sap veins and eyes (additive glow). Vertices are skinned to the two
    // nearest bone segments (by region, so legs never pull on the belly or the other side). The Celtic saddle
    // blanket is a plain mesh on the body bone, shown once he trusts Asa.
    public static partial class PrototypeSceneBuilder
    {
        /// <summary>
        /// The one place Darach's glade is defined: home-island local XZ (y is ignored; the ground decides it). Everything
        /// in the glade, his home and the sweetroots are placed relative to this (the spot is nudged to good ground).
        /// When the island grows and the north woods become a big forest, move this.
        /// </summary>
        static readonly Vector3 DarachGlade = new Vector3(-28f, 0f, 38f);

        // Sweetroots, relative to the glade (XZ metres).
        static readonly Vector3[] DarachSweetrootOffsets =
        {
            new Vector3(9f, 0f, -5f), new Vector3(-8f, 0f, -9f), new Vector3(3f, 0f, -15f), new Vector3(14f, 0f, 3f),
        };

        // Places to keep clear of (home-island local XZ, radius): the Grey Warden, the cage / Chapter One rescue,
        // the husk camp, Purr's starfall crater.
        static readonly Vector4[] DarachKeepAway =
        {
            new Vector4(4f, 0f, 28f, 14f), new Vector4(10f, 0f, 29.5f, 13f), new Vector4(-30f, 0f, -5f, 16f), new Vector4(-3f, 0f, 33f, 11f),
        };

        static partial void BuildDarach(IslandGenerator gen, Transform island, Mats m, GameObject systems)
        {
            Physics.SyncTransforms();
            var natureGo = GameObject.Find("Nature");
            Transform nature = natureGo != null ? natureGo.transform : null;

            Vector3 lc = DarachFindSpot(gen, island, DarachGlade, 6.5f, 20f, nature);
            Vector3 centre = Ground(gen, island, lc);
            DarachClearTrees(nature, centre, 10.5f);

            var root = new GameObject("Darach's Glade").transform;
            root.position = centre;
            var kit = new DarachKit(m);

            // Spots Darach grazes at / flees to (home first).
            var spots = new List<Vector3> { centre };
            for (int i = 0; i < 6; i++)
            {
                float a = i / 6f * Mathf.PI * 2f + 0.4f;
                float r = i % 2 == 0 ? 3.5f : 11f;
                Vector3 want = lc + new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r);
                Vector3 l = DarachFindSpot(gen, island, want, 2.2f, 3f, nature);
                if (DarachSpotPenalty(gen, island, l, 2.2f, nature) < 100f) spots.Add(Ground(gen, island, l));
            }

            DarachDressGlade(gen, island, root, kit, lc, centre, nature);

            // Darach himself, at home, facing out of the glade toward the island centre.
            Vector3 toIsland = island.position - centre; toIsland.y = 0f;
            float yaw = toIsland.sqrMagnitude > 0.01f ? Mathf.Atan2(toIsland.x, toIsland.z) * Mathf.Rad2Deg + 35f : 0f;
            var horse = DarachBuildHorse(kit, centre + Vector3.up * 0.05f, yaw);
            horse.transform.SetParent(root, true);
            var dh = horse.GetComponent<DarachHorse>();
            dh.gladeSpots = spots.ToArray();
            // Calling works anywhere on the home land (its centre and wobbly coast, plus a margin).
            dh.islandCentre = gen.LandCentreWorld;
            dh.islandRadius = gen.LandRadius * 1.2f + 12f;

            // Sweetroots in the woods around the glade.
            int made = 0;
            for (int i = 0; i < DarachSweetrootOffsets.Length; i++)
            {
                Vector3 l = DarachFindSpot(gen, island, lc + DarachSweetrootOffsets[i], 1.2f, 7f, nature);
                if (DarachSpotPenalty(gen, island, l, 1.2f, nature) >= 100f) continue;
                DarachBuildSweetroot(kit, root, Ground(gen, island, l), "north-" + i, i);
                made++;
            }
            ScRepaint("darach", horse.transform); // repainted to its concept sheet (StylisedCreatures.cs); left as built on failure
            Debug.Log($"[God's Rhythm] Darach: glade at {centre} ({spots.Count} spots), {made} sweetroots, horse {kit.Tris} triangles.");
        }

        // =====================================================================
        // Placement
        // =====================================================================

        private static float DarachSpotPenalty(IslandGenerator gen, Transform island, Vector3 lp, float clear, Transform nature)
        {
            float h = gen.HeightAt(lp.x, lp.z);
            float pen = 0f;
            if (h < gen.beachHeight + 0.9f) pen += 1000f;
            if (new Vector2(lp.x, lp.z).magnitude > CoreR(gen) - 6f) pen += 1000f; // inside the old island, as before the land grew
            foreach (var k in DarachKeepAway)
                if (new Vector2(lp.x - k.x, lp.z - k.z).magnitude < k.w) pen += 1000f;
            float worst = 0f;
            for (int i = 0; i < 8; i++)
            {
                float a = i / 8f * Mathf.PI * 2f;
                float hh = gen.HeightAt(lp.x + Mathf.Cos(a) * clear, lp.z + Mathf.Sin(a) * clear);
                worst = Mathf.Max(worst, Mathf.Abs(hh - h));
            }
            pen += worst > clear * 0.45f ? 500f : worst * 2f;
            // Anything solid in the way (cliffs, huts, rocks), apart from the island itself and trees we can clear.
            Vector3 w = Ground(gen, island, lp);
            var cols = Physics.OverlapSphere(w + Vector3.up * (clear * 0.5f + 1f), clear * 0.5f, ~0, QueryTriggerInteraction.Ignore);
            foreach (var c in cols)
            {
                if (c == null || c.transform == island || IsIslandGround(c)) continue;
                if (nature != null && c.transform.IsChildOf(nature)) continue;
                if (c is CharacterController) continue;
                pen += 400f;
                break;
            }
            return pen;
        }

        /// <summary>The best spot near <paramref name="want"/> (home-island local XZ): good dry, fairly flat, open ground.</summary>
        private static Vector3 DarachFindSpot(IslandGenerator gen, Transform island, Vector3 want, float clear, float maxR, Transform nature)
        {
            Vector3 best = want;
            float bestScore = float.MaxValue;
            for (float r = 0f; r <= maxR + 0.01f; r += Mathf.Max(1f, maxR / 10f))
            {
                int n = r < 0.01f ? 1 : 12;
                for (int k = 0; k < n; k++)
                {
                    float a = k / (float)n * Mathf.PI * 2f;
                    Vector3 lp = want + new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r);
                    float score = r + DarachSpotPenalty(gen, island, lp, clear, nature);
                    if (score < bestScore) { bestScore = score; best = lp; }
                }
            }
            return new Vector3(best.x, 0f, best.z);
        }

        private static void DarachClearTrees(Transform nature, Vector3 at, float radius)
        {
            if (nature == null) return;
            for (int i = nature.childCount - 1; i >= 0; i--)
            {
                var c = nature.GetChild(i);
                if (c.name != "Tree" && c.name != "Pine" && c.name != "Palm" && !c.name.StartsWith("Bush")) continue;
                Vector3 d = c.position - at; d.y = 0f;
                if (d.magnitude < radius) Object.DestroyImmediate(c.gameObject);
            }
        }

        // =====================================================================
        // Materials and colours
        // =====================================================================

        private sealed class DarachKit
        {
            public readonly Mats M;
            public readonly Material Bark, Leaves, Sap, Saddle, Water, Firefly, Shaft, RootMat, RootGlow, LeafFx;
            public int Tris;
            public DarachKit(Mats m)
            {
                M = m;
                Bark = Mats.Toon("Darach Bark", Color.white, vertexColor: true, outline: true);
                Mats.SetColor(Bark, "_ShadeColor", new Color(0.6f, 0.58f, 0.74f));
                Mats.SetColor(Bark, "_OutlineColor", new Color(0.1f, 0.08f, 0.06f));
                Mats.SetFloat(Bark, "_RimStrength", 0.3f);
                Mats.SetFloat(Bark, "_AmbientStrength", 0.3f);
                Mats.Paint(Bark, 0.1f, 1.2f);
                Leaves = Mats.Toon("Darach Leaves", Color.white, vertexColor: true, outline: false);
                Mats.SetColor(Leaves, "_ShadeColor", new Color(0.58f, 0.62f, 0.8f));
                Mats.SetFloat(Leaves, "_BandSoftness", 0.1f);
                Mats.SetFloat(Leaves, "_AmbientStrength", 0.32f);
                Mats.SetFloat(Leaves, "_WindAmount", 0.08f);
                Mats.SetFloat(Leaves, "_WindSpeed", 2.5f);
                // Soft sap glow, kept low (no blown-out blobs).
                Sap = CreatureGlowMaterial("Darach Sap", new Color(0.4f, 1f, 0.26f), 1.7f, 0.12f, 1.1f);
                Saddle = Mats.Toon("Darach Saddle", Color.white, vertexColor: true, outline: true);
                Mats.SetColor(Saddle, "_ShadeColor", new Color(0.62f, 0.56f, 0.72f));
                Water = Mats.Toon("Darach Spring Water", new Color(0.3f, 0.6f, 0.58f), outline: false);
                Mats.SetColor(Water, "_ShadeColor", new Color(0.18f, 0.4f, 0.46f));
                Mats.SetColor(Water, "_SpecColor", new Color(0.95f, 1f, 0.95f));
                Mats.SetFloat(Water, "_SpecSize", 0.1f);
                Firefly = CreatureGlowMaterial("Darach Firefly", new Color(0.75f, 1f, 0.4f), 1.2f, 0.3f, 2.5f);
                // Front faces only: from inside the cone (the camera often is) it vanishes instead of washing the screen.
                Shaft = CreatureGlowMaterial("Darach Light Shaft", new Color(0.6f, 0.95f, 0.45f), 0.18f, 0.06f, 0.4f);
                Mats.SetFloat(Shaft, "_FresnelStrength", 0f);
                Mats.SetFloat(Shaft, "_Cull", 2f);
                RootMat = Mats.Toon("Darach Sweetroot", Color.white, vertexColor: true, outline: true);
                RootGlow = CreatureGlowMaterial("Darach Sweetroot Glow", new Color(1f, 0.85f, 0.42f), 0.9f, 0.35f, 2.2f);
                LeafFx = Mats.Toon("Darach Leaf FX", Color.white, vertexColor: true, outline: false);
                Mats.SetFloat(LeafFx, "_AmbientStrength", 0.35f);
            }
        }

        // Dark, rich bark (greyish brown), deep moss greens: the lighting brightens everything, so keep these low.
        private static readonly Color DBarkL = new Color(0.34f, 0.29f, 0.23f), DBarkM = new Color(0.25f, 0.2f, 0.15f), DBarkD = new Color(0.12f, 0.09f, 0.07f);
        private static readonly Color DLichen = new Color(0.3f, 0.31f, 0.25f), DMoss = new Color(0.2f, 0.33f, 0.1f), DMossL = new Color(0.32f, 0.46f, 0.15f);
        private static readonly Color DHoof = new Color(0.17f, 0.12f, 0.09f), DMuzzle = new Color(0.3f, 0.26f, 0.21f), DSapBed = new Color(0.3f, 0.62f, 0.18f, 0.9f);
        private static readonly Color[] DLeafCols =
        {
            new Color(0.3f, 0.48f, 0.18f), new Color(0.4f, 0.56f, 0.22f), new Color(0.5f, 0.62f, 0.25f), new Color(0.35f, 0.44f, 0.2f),
            new Color(0.62f, 0.36f, 0.16f), new Color(0.5f, 0.32f, 0.17f), new Color(0.68f, 0.46f, 0.2f),
        };

        // =====================================================================
        // Geometry helpers: leaves, ferns, skinning
        // =====================================================================

        /// <summary>
        /// A double-sided leaf card from root along dir, face toward nrm: a rounded outline (round tip, no needle points),
        /// optionally with soft oak lobes, cupped a little and curled along its length.
        /// </summary>
        private static void DarachLeaf(B b, Vector3 root, Vector3 dir, Vector3 nrm, float len, float wid, Color c, float curl, int n, bool lobed, float alpha)
        {
            dir.Normalize();
            Vector3 side = Vector3.Cross(nrm, dir);
            if (side.sqrMagnitude < 1e-8f) side = Vector3.Cross(dir, Vector3.up);
            if (side.sqrMagnitude < 1e-8f) side = Vector3.Cross(dir, Vector3.right);
            side.Normalize();
            Vector3 fn = Vector3.Cross(dir, side).normalized;
            int start = b.V.Count;
            Color cEdge = new Color(c.r * 0.82f, c.g * 0.82f, c.b * 0.82f, alpha);
            Color cMid = new Color(Mathf.Min(1f, c.r * 1.1f), Mathf.Min(1f, c.g * 1.1f), Mathf.Min(1f, c.b * 1.1f), alpha);
            for (int k = 0; k <= n; k++)
            {
                float t = k / (float)n;
                // (Sin(PI) is a tiny negative number in floats, and Pow of a negative base is NaN: clamp first.)
                float w = wid * Mathf.Pow(Mathf.Max(0f, Mathf.Sin(Mathf.PI * Mathf.Lerp(0.06f, 1f, t))), 0.65f);
                if (lobed) w *= 0.72f + 0.28f * Mathf.Abs(Mathf.Sin(t * Mathf.PI * 3.5f));
                Vector3 sp = root + dir * (len * t) + fn * (curl * len * t * t);
                Vector3 cup = fn * (w * 0.2f);
                b.Add(sp - side * w + cup, (fn - side * 0.3f).normalized, cEdge);
                b.Add(sp, fn, cMid);
                b.Add(sp + side * w + cup, (fn + side * 0.3f).normalized, cEdge);
            }
            for (int k = 0; k < n; k++)
            {
                int a = start + k * 3;
                b.Tri(a, a + 3, a + 1); b.Tri(a + 1, a + 3, a + 4);
                b.Tri(a + 1, a + 4, a + 2); b.Tri(a + 2, a + 4, a + 5);
            }
            int back = b.V.Count;
            for (int i = start; i < back; i++)
            {
                Color cc = b.C[i];
                b.Add(b.V[i] - fn * 0.002f, -b.N[i], new Color(cc.r * 0.85f, cc.g * 0.85f, cc.b * 0.85f, cc.a));
            }
            for (int k = 0; k < n; k++)
            {
                int a = back + k * 3;
                b.Tri(a, a + 1, a + 3); b.Tri(a + 1, a + 4, a + 3);
                b.Tri(a + 1, a + 2, a + 4); b.Tri(a + 2, a + 5, a + 4);
            }
        }

        /// <summary>A fern frond: a drooping rachis with pairs of small rounded leaflets and a rounded tip leaflet.</summary>
        private static void DarachFern(B b, Vector3 root, Vector3 dir, Vector3 up, float len, float wid, float droop, Color c0, Color c1, int pairs, float alpha0, float alpha1)
        {
            dir.Normalize();
            Vector3 side = Vector3.Cross(up, dir);
            if (side.sqrMagnitude < 1e-8f) side = Vector3.Cross(dir, Vector3.right);
            side.Normalize();
            Vector3 upn = Vector3.Cross(dir, side).normalized;
            System.Func<float, Vector3> R = t => root + dir * (len * t) - upn * (droop * len * t * t);
            for (int k = 1; k <= pairs; k++)
            {
                float t = k / (pairs + 1f);
                Vector3 p = R(t);
                Vector3 tan = (R(Mathf.Min(1f, t + 0.01f)) - R(Mathf.Max(0f, t - 0.01f))).normalized;
                Vector3 fUp = (upn - tan * Vector3.Dot(upn, tan)).normalized;
                float pl = wid * Mathf.Sin(Mathf.PI * Mathf.Lerp(0.18f, 1f, t)) * (1.15f - 0.5f * t);
                Color c = Color.Lerp(c0, c1, t);
                float al = Mathf.Lerp(alpha0, alpha1, t);
                for (int sd = -1; sd <= 1; sd += 2)
                    DarachLeaf(b, p, (side * sd + tan * 0.55f).normalized, fUp, pl, pl * 0.32f, c, -0.15f, 2, false, al);
            }
            Vector3 tipT = (R(1f) - R(0.97f)).normalized;
            DarachLeaf(b, R(pairs / (pairs + 1f)), tipT, (upn - tipT * Vector3.Dot(upn, tipT)).normalized, wid * 0.5f, wid * 0.16f, c1, -0.1f, 2, false, alpha1);
        }

        private static void DarachMoss(B b, Vector3 p, Vector3 n, float r, uint seed)
        {
            var blob = ProceduralMeshes.Blob(seed * 0.37f + 1f, new Color(DMossL.r, DMossL.g, DMossL.b, 0f), new Color(DMoss.r, DMoss.g, DMoss.b, 0f), 0.35f, 1);
            b.Append(blob, Matrix4x4.TRS(p, Quaternion.FromToRotation(Vector3.up, n), new Vector3(r, r * 0.45f, r)), Color.white);
        }

        /// <summary>The rig, and 2-bone skin weights from the nearest bone segments.</summary>
        private sealed class DarachRig
        {
            public const int KTorso = 0, KLeg = 1, KNeck = 2, KTail = 3, KMane = 4, KFeather = 5;
            public readonly List<Transform> Bones = new List<Transform>();
            private readonly List<Vector3> _a = new List<Vector3>(), _b = new List<Vector3>();
            private readonly List<int> _kind = new List<int>(), _side = new List<int>();

            public int Add(Transform t, Vector3 a, Vector3 b, int kind, int side)
            {
                Bones.Add(t); _a.Add(a); _b.Add(b); _kind.Add(kind); _side.Add(side);
                return Bones.Count - 1;
            }

            private static float Seg(Vector3 p, Vector3 a, Vector3 b)
            {
                Vector3 ab = b - a;
                float t = Mathf.Clamp01(Vector3.Dot(p - a, ab) / Mathf.Max(ab.sqrMagnitude, 1e-8f));
                return (p - (a + ab * t)).magnitude;
            }

            public BoneWeight Auto(Vector3 p, int mask)
            {
                int b0 = -1, b1 = -1;
                float d0 = float.MaxValue, d1 = float.MaxValue;
                for (int i = 0; i < Bones.Count; i++)
                {
                    if ((mask & (1 << _kind[i])) == 0) continue;
                    if (_side[i] != 0 && p.x * _side[i] < -0.04f) continue; // never the leg on the other side
                    float d = Seg(p, _a[i], _b[i]);
                    if (d < d0) { d1 = d0; b1 = b0; d0 = d; b0 = i; }
                    else if (d < d1) { d1 = d; b1 = i; }
                }
                if (b0 < 0) b0 = 0;
                if (b1 < 0) return new BoneWeight { boneIndex0 = b0, weight0 = 1f };
                float x = Mathf.Clamp01((d1 - d0) / 0.12f);
                float w0 = 0.5f + 0.5f * (x * x * (3f - 2f * x));
                return new BoneWeight { boneIndex0 = b0, weight0 = w0, boneIndex1 = b1, weight1 = 1f - w0 };
            }

            public static BoneWeight Two(int a, int b, float wb)
            {
                wb = Mathf.Clamp01(wb);
                return wb <= 0.5f
                    ? new BoneWeight { boneIndex0 = a, weight0 = 1f - wb, boneIndex1 = b, weight1 = wb }
                    : new BoneWeight { boneIndex0 = b, weight0 = wb, boneIndex1 = a, weight1 = 1f - wb };
            }

            public static BoneWeight One(int a) => new BoneWeight { boneIndex0 = a, weight0 = 1f };
        }

        private sealed class DarachSkin
        {
            public readonly B G = new B();
            public readonly List<BoneWeight> W = new List<BoneWeight>();
            public void Add(B part, System.Func<Vector3, BoneWeight> weight)
            {
                if (part == null || part.V.Count == 0) return;
                int start = G.V.Count;
                G.Append(part, Matrix4x4.identity, Color.white);
                for (int i = start; i < G.V.Count; i++) W.Add(weight(G.V[i]));
            }
        }

        private static SkinnedMeshRenderer DarachSkinned(DarachKit kit, string name, Transform parent, Transform rootBone, Transform[] bones, DarachSkin sk, Material mat, bool shadows, bool smooth)
        {
            var mesh = new Mesh { name = name };
            if (sk.G.V.Count > 65000) mesh.indexFormat = IndexFormat.UInt32;
            mesh.SetVertices(sk.G.V);
            mesh.SetNormals(sk.G.N);
            mesh.SetColors(sk.G.C);
            mesh.SetTriangles(sk.G.T, 0);
            mesh.boneWeights = sk.W.ToArray();
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.isStatic = false;
            var bind = new Matrix4x4[bones.Length];
            for (int i = 0; i < bones.Length; i++) bind[i] = bones[i].worldToLocalMatrix * go.transform.localToWorldMatrix;
            mesh.bindposes = bind;
            mesh.RecalculateBounds();
            if (smooth) SmoothNormalsWelded(mesh, 65f);
            kit.Tris += sk.G.T.Count / 3;
            SaveMesh(mesh, name.Replace(" ", ""));
            var smr = go.AddComponent<SkinnedMeshRenderer>();
            smr.sharedMesh = mesh;
            smr.bones = bones;
            smr.rootBone = rootBone;
            smr.sharedMaterial = mat;
            smr.quality = SkinQuality.Bone2;
            smr.updateWhenOffscreen = false;
            smr.localBounds = new Bounds(Vector3.zero, new Vector3(4f, 5f, 6f));
            smr.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            smr.receiveShadows = true;
            return smr;
        }

        // =====================================================================
        // The horse
        // =====================================================================

        private static float DarachGrain(Vector3 q)
        {
            float legW = CreatureSmooth(1.02f, 0.82f, q.y);
            float neckW = CreatureSmooth(0.78f, 1.0f, q.z) * CreatureSmooth(1.55f, 1.78f, q.y);
            float gLeg = Mathf.Abs(CreatureNoise(new Vector3(q.x * 10f, q.y * 1.6f, q.z * 10f), 2f));
            float gBody = Mathf.Abs(CreatureNoise(new Vector3(q.x * 8f, q.y * 8f, q.z * 1.5f), 4f));
            float along = q.y * 0.87f + q.z * 0.49f, across = q.y * 0.49f - q.z * 0.87f;
            float gNeck = Mathf.Abs(CreatureNoise(new Vector3(q.x * 8f, along * 1.6f, across * 8f), 6f));
            float g = Mathf.Lerp(gBody, gLeg, legW);
            return Mathf.Lerp(g, gNeck, neckW * (1f - legW));
        }

        private static GameObject DarachBuildHorse(DarachKit kit, Vector3 pos, float yaw)
        {
            var id = Quaternion.identity;
            var go = new GameObject("Darach");
            go.transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f));
            var cc = go.AddComponent<CharacterController>();
            cc.height = 2.1f;
            cc.radius = 0.72f;
            cc.center = new Vector3(0f, 1.08f, 0f);
            cc.stepOffset = 0.45f;
            cc.slopeLimit = 40f;
            cc.skinWidth = 0.06f;
            var model = new GameObject("Model").transform;
            model.SetParent(go.transform, false);

            // ---------------- the rig (model space: +Z forward, ground at y 0; ~1.9 m at the withers, ~2.55 m long)
            var rig = new DarachRig();
            Transform Bone(string n, Transform parent, Vector3 at, Vector3 parentAt)
            {
                var t = new GameObject(n).transform;
                t.SetParent(parent, false);
                t.localPosition = at - parentAt;
                return t;
            }
            Vector3 BODY = CV(0f, 1.4f, 0f), PELV = CV(0f, 1.42f, -0.45f), CHST = CV(0f, 1.42f, 0.45f);
            Vector3 NK1 = CV(0f, 1.6f, 0.84f), NK2 = CV(0f, 1.98f, 1.05f), HEAD = CV(0f, 2.32f, 1.26f);
            Vector3 MN1 = CV(0f, 1.92f, 0.72f), MN2 = CV(0f, 2.2f, 0.96f), FLK = CV(0f, 2.46f, 1.3f);
            Vector3 MUZ = CV(0f, 1.92f, 1.86f);
            var tBody = Bone("Body", model, BODY, Vector3.zero);
            var tPelv = Bone("Pelvis", tBody, PELV, BODY);
            var tChst = Bone("Chest", tBody, CHST, BODY);
            var tNk1 = Bone("Neck1", tChst, NK1, CHST);
            var tNk2 = Bone("Neck2", tNk1, NK2, NK1);
            var tHead = Bone("Head", tNk2, HEAD, NK2);
            var tMn1 = Bone("Mane1", tNk1, MN1, NK1);
            var tMn2 = Bone("Mane2", tNk2, MN2, NK2);
            var tFlk = Bone("Forelock", tHead, FLK, HEAD);
            int iBody = rig.Add(tBody, CV(0f, 1.4f, -0.32f), CV(0f, 1.4f, 0.32f), DarachRig.KTorso, 0);
            int iPelv = rig.Add(tPelv, PELV, CV(0f, 1.46f, -1.15f), DarachRig.KTorso, 0);
            int iChst = rig.Add(tChst, CHST, CV(0f, 1.42f, 1.0f), DarachRig.KTorso, 0);
            rig.Add(tNk1, NK1, NK2, DarachRig.KNeck, 0);
            rig.Add(tNk2, NK2, HEAD, DarachRig.KNeck, 0);
            int iHead = rig.Add(tHead, HEAD, MUZ, DarachRig.KNeck, 0);
            rig.Add(tMn1, MN1, MN2, DarachRig.KMane, 0);
            rig.Add(tMn2, MN2, CV(0f, 2.44f, 1.2f), DarachRig.KMane, 0);
            rig.Add(tFlk, FLK, CV(0f, 2.36f, 1.46f), DarachRig.KMane, 0);

            // Legs: FL, FR, HL, HR. Joints: shoulder/hip, elbow/stifle, knee/hock, fetlock, hoof.
            var jUp = new Vector3[4]; var jLo = new Vector3[4]; var jCa = new Vector3[4]; var jFe = new Vector3[4]; var jHf = new Vector3[4];
            var tUp = new Transform[4]; var tLo = new Transform[4]; var tCa = new Transform[4]; var tHo = new Transform[4]; var tFt = new Transform[4];
            var iCa = new int[4]; var iHo = new int[4]; var iFt = new int[4];
            for (int leg = 0; leg < 4; leg++)
            {
                float sx = leg % 2 == 0 ? -1f : 1f;
                bool front = leg < 2;
                if (front)
                {
                    jUp[leg] = CV(sx * 0.27f, 1.28f, 0.86f); jLo[leg] = CV(sx * 0.28f, 1.0f, 0.74f); jCa[leg] = CV(sx * 0.27f, 0.55f, 0.76f);
                    jFe[leg] = CV(sx * 0.27f, 0.2f, 0.78f); jHf[leg] = CV(sx * 0.27f, 0.06f, 0.82f);
                }
                else
                {
                    jUp[leg] = CV(sx * 0.27f, 1.32f, -0.82f); jLo[leg] = CV(sx * 0.3f, 0.97f, -0.66f); jCa[leg] = CV(sx * 0.27f, 0.6f, -0.98f);
                    jFe[leg] = CV(sx * 0.27f, 0.2f, -0.94f); jHf[leg] = CV(sx * 0.27f, 0.06f, -0.9f);
                }
                string nm = (front ? "F" : "H") + (sx < 0f ? "L" : "R");
                Transform par = front ? tChst : tPelv;
                Vector3 parAt = front ? CHST : PELV;
                tUp[leg] = Bone(nm + " Upper", par, jUp[leg], parAt);
                tLo[leg] = Bone(nm + " Lower", tUp[leg], jLo[leg], jUp[leg]);
                tCa[leg] = Bone(nm + " Cannon", tLo[leg], jCa[leg], jLo[leg]);
                tHo[leg] = Bone(nm + " Hoof", tCa[leg], jFe[leg], jCa[leg]);
                tFt[leg] = Bone(nm + " Feather", tCa[leg], jFe[leg], jCa[leg]);
                int side = sx < 0f ? -1 : 1;
                rig.Add(tUp[leg], jUp[leg], jLo[leg], DarachRig.KLeg, side);
                rig.Add(tLo[leg], jLo[leg], jCa[leg], DarachRig.KLeg, side);
                iCa[leg] = rig.Add(tCa[leg], jCa[leg], jFe[leg], DarachRig.KLeg, side);
                iHo[leg] = rig.Add(tHo[leg], jFe[leg], CV(jHf[leg].x, 0f, jHf[leg].z + 0.04f), DarachRig.KLeg, side);
                iFt[leg] = rig.Add(tFt[leg], jFe[leg], CV(jFe[leg].x, 0.03f, jFe[leg].z), DarachRig.KFeather, side);
            }

            // Tail: a hanging chain off the pelvis.
            Vector3[] TP = { CV(0f, 1.6f, -1.33f), CV(0f, 1.42f, -1.47f), CV(0f, 1.22f, -1.55f), CV(0f, 1.02f, -1.61f), CV(0f, 0.82f, -1.65f), CV(0f, 0.64f, -1.67f), CV(0f, 0.46f, -1.67f) };
            var tTail = new Transform[6];
            for (int i = 0; i < 6; i++)
            {
                tTail[i] = Bone("Tail" + i, i == 0 ? tPelv : tTail[i - 1], TP[i], i == 0 ? PELV : TP[i - 1]);
                rig.Add(tTail[i], TP[i], TP[i + 1], DarachRig.KTail, 0);
            }
            var tTip = Bone("TailTip", tTail[5], TP[6], TP[5]);

            // ---------------- the bark body: a signed-distance sculpt
            var s = new CreatureShape(0.05f);
            // Proportions (v2): a deep barrel and chest that hang low, big round quarters, a level back with only a
            // soft rise at the withers, a strong arched neck carried high and a long, big head.
            s.Ellipsoid(CV(0f, 1.36f, 0.02f), CV(0.47f, 0.47f, 0.95f), id, DBarkM, 0f);                       // barrel (belly at ~0.9 m)
            s.Ellipsoid(CV(0f, 1.38f, 0.7f), CV(0.45f, 0.53f, 0.46f), id, DBarkM, 0.12f);                     // deep chest
            s.Ellipsoid(CV(0f, 1.44f, -0.8f), CV(0.47f, 0.44f, 0.55f), id, DBarkM, 0.12f);                    // rump
            s.Capsule(CV(0f, 1.66f, -1.2f), CV(0f, 1.56f, -1.42f), 0.12f, 0.085f, DBarkD, 0.06f);            // tail dock
            for (int i = 0; i < 2; i++)
            {
                float sx = i == 0 ? -1f : 1f;
                // Carved muscle masses: the grooves between them read as carved wood.
                s.Ellipsoid(CV(sx * 0.32f, 1.44f, 0.72f), CV(0.15f, 0.38f, 0.23f), Quaternion.Euler(-25f, 0f, 0f), DBarkL, 0.05f); // shoulder blade
                s.Sphere(CV(sx * 0.19f, 1.16f, 1.02f), 0.23f, DBarkL, 0.06f);                                   // breast
                s.Ellipsoid(CV(sx * 0.31f, 1.1f, 0.62f), CV(0.14f, 0.2f, 0.18f), id, DBarkM, 0.05f);           // triceps
                s.Ellipsoid(CV(sx * 0.34f, 1.33f, 0f), CV(0.16f, 0.32f, 0.58f), id, DBarkL, 0.06f);            // flank
                s.Ellipsoid(CV(sx * 0.26f, 1.42f, -0.82f), CV(0.25f, 0.41f, 0.47f), Quaternion.Euler(10f, 0f, 0f), DBarkL, 0.06f); // round quarters
                s.Ellipsoid(CV(sx * 0.3f, 1.08f, -0.8f), CV(0.17f, 0.32f, 0.26f), Quaternion.Euler(-15f, 0f, 0f), DBarkM, 0.05f); // thigh
                s.Sphere(CV(sx * 0.31f, 0.96f, -0.64f), 0.16f, DBarkM, 0.05f);                                 // stifle
            }
            // Neck: thick at the base, arched, carried high (about 60 degrees), with a heavy crest.
            s.Capsule(CV(0f, 1.52f, 0.8f), CV(0f, 2.24f, 1.2f), 0.38f, 0.24f, DBarkM, 0.12f);
            s.Ellipsoid(CV(0f, 2.0f, 0.86f), CV(0.17f, 0.16f, 0.42f), Quaternion.Euler(-60f, 0f, 0f), DBarkM, 0.09f); // crest
            for (int i = 0; i < 2; i++)
            {
                float sx = i == 0 ? -1f : 1f;
                s.Ellipsoid(CV(sx * 0.15f, 1.8f, 1.0f), CV(0.13f, 0.18f, 0.34f), Quaternion.Euler(-60f, 0f, 0f), DBarkL, 0.05f);
            }
            // Head: long and big, a Roman-nosed Clydesdale face, round cheeks and jaw, a broad soft muzzle, rounded ears.
            s.Capsule(CV(0f, 2.12f, 1.16f), CV(0f, 2.12f, 1.36f), 0.19f, 0.16f, DBarkM, 0.08f);              // throatlatch
            s.Capsule(CV(0f, 2.32f, 1.32f), CV(0f, 1.96f, 1.82f), 0.16f, 0.115f, DBarkM, 0.06f);             // face
            s.Ellipsoid(CV(0f, 2.15f, 1.38f), CV(0.165f, 0.18f, 0.2f), id, DBarkL, 0.07f);                   // cheeks and jaw
            s.Sphere(CV(0f, 2.35f, 1.38f), 0.135f, DBarkM, 0.05f);                                           // forehead
            s.Ellipsoid(CV(0f, 1.92f, 1.86f), CV(0.13f, 0.12f, 0.14f), id, DMuzzle, 0.05f);                  // muzzle
            s.Ellipsoid(CV(0f, 1.83f, 1.79f), CV(0.095f, 0.055f, 0.09f), id, DMuzzle, 0.03f);                // lower lip
            for (int i = 0; i < 2; i++)
            {
                float sx = i == 0 ? -1f : 1f;
                s.Capsule(CV(sx * 0.08f, 2.43f, 1.29f), CV(sx * 0.11f, 2.62f, 1.25f), 0.06f, 0.032f, DBarkM, 0.03f); // ears
            }
            // Legs: thick, straight Clydesdale bone, heavy knees and hocks, big fetlocks, wide root hooves.
            for (int leg = 0; leg < 4; leg++)
            {
                bool front = leg < 2;
                if (front)
                {
                    s.Capsule(jUp[leg], jLo[leg], 0.2f, 0.19f, DBarkM, 0.08f);
                    s.Capsule(jLo[leg], jCa[leg], 0.19f, 0.135f, DBarkM, 0.06f);
                    s.Ellipsoid(Vector3.Lerp(jLo[leg], jCa[leg], 0.3f) + CV(0f, 0f, 0.03f), CV(0.16f, 0.2f, 0.16f), id, DBarkL, 0.05f);
                }
                else
                {
                    s.Capsule(jUp[leg], jLo[leg], 0.23f, 0.2f, DBarkM, 0.08f);
                    s.Capsule(jLo[leg], jCa[leg], 0.19f, 0.13f, DBarkM, 0.06f);
                    s.Ellipsoid(Vector3.Lerp(jLo[leg], jCa[leg], 0.3f) + CV(0f, 0f, -0.03f), CV(0.15f, 0.2f, 0.17f), Quaternion.Euler(40f, 0f, 0f), DBarkL, 0.05f);
                    s.Sphere(jCa[leg] + CV(0f, 0.04f, -0.08f), 0.09f, DBarkL, 0.03f); // point of hock
                }
                s.Sphere(jCa[leg], front ? 0.15f : 0.145f, DBarkL, 0.04f);       // heavy knee / hock
                s.Capsule(jCa[leg], jFe[leg], 0.13f, 0.125f, DBarkM, 0.04f);     // thick cannon
                s.Sphere(jFe[leg], 0.14f, DBarkM, 0.04f);                       // big fetlock
                s.Capsule(jFe[leg], jHf[leg] + CV(0f, 0.04f, 0f), 0.125f, 0.135f, DBarkD, 0.04f);
                s.Ellipsoid(jHf[leg], CV(0.175f, 0.09f, 0.19f), id, DHoof, 0.04f);   // broad hoof
            }

            // Eyes: small, soft (found on the surface before the sockets are carved).
            var eyePos = new Vector3[2]; var eyeN = new Vector3[2];
            for (int i = 0; i < 2; i++)
            {
                float sx = i == 0 ? -1f : 1f;
                eyePos[i] = CreatureSurfaceF(s.Eval, CV(sx * 0.03f, 2.27f, 1.46f), CV(sx, 0.1f, 0.25f), 0.4f);
                Vector3 g = CreatureGrad(s.Eval, eyePos[i], 0.004f);
                eyeN[i] = g.sqrMagnitude > 1e-10f ? g.normalized : CV(sx, 0f, 0f);
            }
            for (int i = 0; i < 2; i++)
            {
                float sx = i == 0 ? -1f : 1f;
                s.CutSphere(eyePos[i] + eyeN[i] * 0.012f, 0.034f, 0.015f);
                s.CutSphere(CV(sx * 0.065f, 1.95f, 1.98f), 0.03f, 0.012f); // nostrils
            }

            // Sap veins: random walks over the surface (glow lines, sitting in a painted bed of green).
            var glow = new B();
            var rng = new CreatureRng(1717u);
            System.Func<Vector3, float> F = s.Eval;
            void Vein(Vector3 start, Vector3 dir, Vector3 bias, int steps, float width, bool branch)
            {
                var pts = DarachVeinWalk(F, start, dir, bias, steps, 0.06f, rng);
                if (pts.Count < 2) return;
                var lifted = new List<Vector3>(pts.Count);
                for (int k = 0; k < pts.Count; k++)
                {
                    Vector3 g = CreatureGrad(F, pts[k], 0.004f);
                    lifted.Add(pts[k] + (g.sqrMagnitude > 1e-10f ? g.normalized : Vector3.up) * 0.008f);
                    if (k > 1 && (k % 2 == 0 || k == pts.Count - 1)) s.PaintCapsule(pts[k - 2], pts[k], 0.026f, 0.026f, DSapBed, 0.014f);
                }
                CreatureGlowLine(glow, lifted, width, 4, 2);
                if (branch && pts.Count > 6)
                {
                    int at = pts.Count / 2 + (int)(rng.Next() * 2f);
                    Vector3 bd = Vector3.Cross(dir, Vector3.up);
                    if (bd.sqrMagnitude < 1e-4f) bd = Vector3.right;
                    Vein(pts[Mathf.Min(at, pts.Count - 1)], (dir + bd.normalized * (rng.Next() < 0.5f ? -0.9f : 0.9f)).normalized, bias, 5, width * 0.7f, false);
                }
            }
            for (int i = 0; i < 2; i++)
            {
                float sx = i == 0 ? -1f : 1f;
                for (int k = 0; k < 8; k++)
                {
                    Vector3 st = CV(sx * 0.6f, 1.15f + rng.Range(0f, 0.5f), Mathf.Lerp(-0.95f, 0.65f, k / 7f));
                    Vein(st, CV(0f, rng.Range(-0.6f, 0.6f), rng.Next() < 0.5f ? 1f : -1f), CV(0f, -0.25f, 0f), 11, rng.Range(0.013f, 0.017f), true);
                }
                Vein(CV(sx * 0.4f, 1.3f, 0.78f), Vector3.down, Vector3.down, 19, 0.015f, false);   // down the front leg
                Vein(CV(sx * 0.42f, 1.25f, -0.86f), Vector3.down, Vector3.down, 19, 0.015f, false); // down the hind leg
                Vein(CV(sx * 0.3f, 0.9f, 0.86f), Vector3.down, Vector3.down, 10, 0.012f, false);
                Vein(CV(sx * 0.33f, 0.85f, -0.72f), Vector3.down, Vector3.down, 10, 0.012f, false);
                Vein(CV(sx * 0.24f, 1.62f, 0.95f), CV(0f, 0.87f, 0.49f), CV(0f, 0.45f, 0.25f), 11, 0.014f, true); // neck
                Vein(CV(sx * 0.2f, 1.75f, 0.82f), CV(0f, 0.87f, 0.49f), CV(0f, 0.45f, 0.25f), 9, 0.012f, false);
                Vein(CV(sx * 0.16f, 2.22f, 1.5f), CV(0f, -0.58f, 0.8f), CV(0f, -0.45f, 0.6f), 6, 0.011f, false); // down the face
                Vein(CV(sx * 0.14f, 1.25f, 1.15f), Vector3.down, Vector3.down, 9, 0.014f, false);      // chest
                Vein(CV(sx * 0.34f, 1.62f, -0.95f), CV(0f, -0.4f, -1f), CV(0f, -0.5f, 0f), 10, 0.014f, true); // rump
                Vein(CV(sx * 0.24f, 0.95f, 0.3f), Vector3.back, CV(0f, 0f, -0.3f), 9, 0.012f, false);    // belly
            }
            // Eyes: a small soft glow in each socket (deliberately small: no blob-glow).
            for (int i = 0; i < 2; i++)
                CreatureBall(glow, eyePos[i] - eyeN[i] * 0.003f, CV(0.021f, 0.018f, 0.011f), Quaternion.LookRotation(eyeN[i], Vector3.up), Color.white, Color.white, 8, 6, 0.45f);

            s.ClipPlane(Vector3.zero, Vector3.down, 0.01f); // flat soles (last, so it clips everything)
            s.Post = (q, n, c) =>
            {
                float g = DarachGrain(q);
                float groove = 1f - CreatureSmooth(0.015f, 0.11f, g);
                c = Color.Lerp(c, DBarkD, groove * 0.7f);
                c *= 0.92f + 0.16f * CreatureNoise(q * 13f, 3f);
                c = Color.Lerp(c, DLichen, 0.45f * CreatureSmooth(0.15f, 0.45f, CreatureNoise(q * 2.2f, 11f)));
                // Moss on the back and the tops of the quarters; a little on the legs.
                float top = CreatureSmooth(0.5f, 0.85f, n.y) * CreatureSmooth(1.5f, 1.72f, q.y) * CreatureSmooth(-1.25f, -1.0f, q.z) * CreatureSmooth(0.8f, 0.6f, q.z);
                float patch = CreatureSmooth(-0.12f, 0.12f, CreatureNoise(q * 4f, 7f) + 0.08f);
                float legMoss = CreatureSmooth(0.95f, 0.7f, q.y) * CreatureSmooth(0.05f, 0.25f, CreatureNoise(q * 5f, 13f));
                c = Color.Lerp(c, Color.Lerp(DMoss, DMossL, patch), Mathf.Clamp01(top * patch + legMoss * 0.6f));
                if (q.y < 0.1f) c = Color.Lerp(c, DHoof * 0.85f, 0.6f);
                c.a = 1f;
                return c;
            };
            float Bark(Vector3 q)
            {
                float d = s.Eval(q);
                if (d > 0.08f) return d; // far from the surface: skip the noise
                float g = DarachGrain(q);
                return d + 0.011f * (1f - CreatureSmooth(0.015f, 0.11f, g)) + 0.006f * CreatureNoise(q * 3.5f, 9f);
            }
            var bark = new B();
            s.MeshWith(bark, Bark, 0.033f, 0.07f, 0.35f, 0f);

            // Skinning regions for the body and anything stuck to it.
            int maskAll = (1 << DarachRig.KTorso) | (1 << DarachRig.KNeck) | (1 << DarachRig.KLeg) | (1 << DarachRig.KTail);
            System.Func<Vector3, BoneWeight> BodyW = p =>
            {
                int mask = maskAll;
                if (Mathf.Abs(p.x) < 0.16f && p.y > 0.86f) mask &= ~(1 << DarachRig.KLeg);   // belly and back midline
                if (p.z < 0.55f) mask &= ~(1 << DarachRig.KNeck);
                if (p.z > -1.1f || Mathf.Abs(p.x) > 0.15f || p.y < 1.3f) mask &= ~(1 << DarachRig.KTail); // only the dock follows the tail
                return rig.Auto(p, mask);
            };

            var barkSkin = new DarachSkin();
            barkSkin.Add(bark, BodyW);

            // Root hooves: roots spreading from each hoof over the ground.
            for (int leg = 0; leg < 4; leg++)
            {
                var rb = new B();
                // A few short, thick roots (long thin ones read as bird feet).
                for (int k = 0; k < 5; k++)
                {
                    float a = k / 5f * Mathf.PI * 2f + leg * 0.7f + rng.Range(-0.25f, 0.25f);
                    Vector3 o = CV(Mathf.Cos(a), 0f, Mathf.Sin(a));
                    Vector3 h = jHf[leg];
                    var pts = new[]
                    {
                        CV(h.x, 0.07f, h.z) + o * 0.13f, CV(h.x, 0.04f, h.z) + o * 0.18f, CV(h.x, 0.02f, h.z) + o * 0.23f + Vector3.Cross(o, Vector3.up) * 0.02f,
                        CV(h.x, 0.012f, h.z) + o * rng.Range(0.26f, 0.3f),
                    };
                    var w = new[] { 0.045f, 0.036f, 0.025f, 0.014f };
                    var cols = new[] { DBarkD, DHoof, DBarkM, DBarkD };
                    CreatureTube(rb, pts, w, w, cols, Vector3.up, 6, 0f, 0f, false, true);
                }
                barkSkin.Add(rb, p => DarachRig.One(iHo[leg]));
            }
            // Twig antlers between the ears, with a few small leaves.
            var twigs = new B();
            var twigLeaves = new B();
            for (int i = 0; i < 2; i++)
            {
                float sx = i == 0 ? -1f : 1f;
                Vector3 b0 = CV(sx * 0.055f, 2.45f, 1.33f);
                Vector3[] main = { b0, b0 + CV(sx * 0.04f, 0.12f, -0.03f), b0 + CV(sx * 0.1f, 0.22f, -0.06f), b0 + CV(sx * 0.15f, 0.3f, -0.04f) };
                CreatureTube(twigs, main, new[] { 0.022f, 0.017f, 0.012f, 0.008f }, new[] { 0.022f, 0.017f, 0.012f, 0.008f }, new[] { DBarkM, DBarkM, DBarkL, DBarkL }, Vector3.forward, 6, 0f, 0f, false, true);
                Vector3 m1 = main[1] + (main[2] - main[1]) * 0.5f;
                Vector3[] sub = { m1, m1 + CV(sx * 0.02f, 0.06f, 0.05f), m1 + CV(sx * 0.03f, 0.1f, 0.09f) };
                CreatureTube(twigs, sub, new[] { 0.011f, 0.009f, 0.006f }, new[] { 0.011f, 0.009f, 0.006f }, new[] { DBarkM, DBarkL, DBarkL }, Vector3.right, 5, 0f, 0f, false, true);
                DarachLeaf(twigLeaves, main[3], CV(sx * 0.5f, 0.6f, -0.3f), CV(sx, 0.2f, 0.3f), 0.08f, 0.035f, DLeafCols[1], 0.1f, 3, true, 0.3f);
                DarachLeaf(twigLeaves, main[2], CV(sx * 0.8f, 0.3f, 0.3f), CV(0f, 1f, 0.2f), 0.07f, 0.03f, DLeafCols[4], 0.1f, 3, true, 0.3f);
                DarachLeaf(twigLeaves, sub[2], CV(0f, 0.6f, 0.8f), CV(sx, 0.5f, 0f), 0.06f, 0.026f, DLeafCols[2], 0.1f, 3, true, 0.3f);
            }
            barkSkin.Add(twigs, p => DarachRig.One(iHead));

            // ---------------- foliage
            var leafSkin = new DarachSkin();
            leafSkin.Add(twigLeaves, p => DarachRig.One(iHead));
            int maneMask = (1 << DarachRig.KMane);
            // The mane: rows of layered oak leaves along the crest, hanging down both sides of the neck.
            Vector3[] crest = { CV(0f, 2.44f, 1.24f), CV(0f, 2.3f, 1.06f), CV(0f, 2.14f, 0.9f), CV(0f, 1.98f, 0.74f), CV(0f, 1.9f, 0.6f), CV(0f, 1.9f, 0.46f) };
            var mane = new B();
            var withers = new B();
            const int rows = 26;
            for (int r = 0; r < rows; r++)
            {
                float t = r / (rows - 1f);
                Vector3 cp = CharSpline(crest, t);
                Vector3 tan = (CharSpline(crest, Mathf.Min(1f, t + 0.02f)) - CharSpline(crest, Mathf.Max(0f, t - 0.02f))).normalized; // poll -> withers
                Vector3 inside = cp + CV(0f, -0.2f, 0f);
                int per = 10;
                for (int k = 0; k < per; k++)
                {
                    float phi = Mathf.Lerp(-82f, 82f, (k + rng.Range(0.1f, 0.9f)) / per) * Mathf.Deg2Rad;
                    Vector3 outDir = CV(Mathf.Sin(phi), Mathf.Cos(phi), 0f);
                    Vector3 rootP = CreatureSurfaceF(F, inside, outDir, 0.6f) + outDir * 0.01f;
                    Vector3 hang = (outDir * 0.35f + Vector3.down * 0.75f + tan * 0.35f).normalized;
                    Vector3 nrm = (outDir - hang * Vector3.Dot(outDir, hang)).normalized;
                    float len = rng.Range(0.2f, 0.3f) * (t < 0.15f ? 0.8f : 1f);
                    var col = DLeafCols[(int)(rng.Next() * DLeafCols.Length) % DLeafCols.Length] * rng.Range(0.92f, 1.08f);
                    DarachLeaf(t > 0.82f ? withers : mane, rootP, hang, nrm, len, len * rng.Range(0.36f, 0.46f), col, rng.Range(0.05f, 0.18f), 5, true, 0.3f);
                }
            }
            // A second, longer layer further down the neck sides.
            for (int r = 0; r < 16; r++)
            {
                float t = Mathf.Lerp(0.1f, 0.8f, r / 15f);
                Vector3 cp = CharSpline(crest, t);
                Vector3 tan = (CharSpline(crest, Mathf.Min(1f, t + 0.02f)) - CharSpline(crest, Mathf.Max(0f, t - 0.02f))).normalized;
                for (int k = 0; k < 6; k++)
                {
                    float sx = k % 2 == 0 ? -1f : 1f;
                    float phi = sx * rng.Range(70f, 105f) * Mathf.Deg2Rad;
                    Vector3 outDir = CV(Mathf.Sin(phi), Mathf.Cos(phi), 0f);
                    Vector3 rootP = CreatureSurfaceF(F, cp + CV(0f, -0.24f, 0f), outDir, 0.6f) + outDir * 0.01f;
                    Vector3 hang = (outDir * 0.25f + Vector3.down * 0.85f + tan * 0.3f).normalized;
                    Vector3 nrm = (outDir - hang * Vector3.Dot(outDir, hang)).normalized;
                    float len = rng.Range(0.24f, 0.34f);
                    var col = DLeafCols[(int)(rng.Next() * DLeafCols.Length) % DLeafCols.Length] * rng.Range(0.9f, 1.05f);
                    DarachLeaf(mane, rootP, hang, nrm, len, len * 0.4f, col, rng.Range(0.08f, 0.2f), 5, true, 0.3f);
                }
            }
            leafSkin.Add(mane, p => rig.Auto(p, maneMask));
            leafSkin.Add(withers, p => rig.Auto(p, (1 << DarachRig.KTorso) | maneMask));
            // Forelock over the forehead.
            var fore = new B();
            for (int k = 0; k < 12; k++)
            {
                float a = Mathf.Lerp(-0.7f, 0.7f, (k % 6) / 5f);
                Vector3 rp = CV(a * 0.09f, 2.46f + rng.Range(-0.02f, 0.02f) - (k / 6) * 0.03f, 1.32f + (k / 6) * 0.02f);
                Vector3 d = CV(a * 0.4f, -0.6f, 0.8f).normalized;
                DarachLeaf(fore, rp, d, CV(a * 0.5f, 0.8f, 0.4f).normalized, rng.Range(0.16f, 0.24f), 0.075f, DLeafCols[k % 7], 0.15f, 5, true, 0.3f);
            }
            leafSkin.Add(fore, p => DarachRig.One(rig.Bones.IndexOf(tFlk)));

            // Moss tufts and little ferns on the back (clear of the saddle and seat).
            var backMoss = new B();
            for (int k = 0; k < 46; k++)
            {
                float z = rng.Range(-1.1f, 0.62f), x = rng.Range(-0.38f, 0.38f);
                if (z > -0.36f && z < 0.5f && Mathf.Abs(x) < 0.44f) continue;
                Vector3 p0 = CreatureSurfaceF(F, CV(x * 0.6f, 1.4f, z), CV(x, 1f, 0f), 0.8f);
                Vector3 n = CreatureGrad(F, p0, 0.004f).normalized;
                if (n.y < 0.45f) continue;
                DarachMoss(backMoss, p0 - n * 0.01f, n, rng.Range(0.05f, 0.11f), (uint)k);
            }
            for (int k = 0; k < 6; k++)
            {
                float z = k < 3 ? rng.Range(-1.0f, -0.55f) : rng.Range(0.52f, 0.66f);
                float x = rng.Range(-0.2f, 0.2f);
                Vector3 p0 = CreatureSurfaceF(F, CV(x, 1.4f, z), CV(x, 1f, 0f), 0.8f);
                Vector3 n = CreatureGrad(F, p0, 0.004f).normalized;
                for (int f = 0; f < 3; f++)
                {
                    float a = f / 3f * Mathf.PI * 2f + rng.Next();
                    Vector3 d = (n * 0.8f + CV(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 0.7f).normalized;
                    DarachFern(backMoss, p0, d, n, rng.Range(0.3f, 0.42f), 0.09f, 0.5f, DMoss, DMossL, 7, 0f, 0.15f);
                }
            }
            leafSkin.Add(backMoss, BodyW);

            // The fern-and-moss tail.
            var tailB = new B();
            for (int k = 0; k < 30; k++)
            {
                float t = rng.Range(0f, 0.45f);
                Vector3 rp = Vector3.Lerp(TP[0], TP[3], t) + CV(rng.Range(-0.06f, 0.06f), 0f, rng.Range(-0.04f, 0.04f));
                float a = rng.Range(-1f, 1f);
                Vector3 d = (CV(a * 0.35f, -1f, -0.35f - rng.Next() * 0.3f)).normalized;
                Vector3 up = (CV(a, 0.1f, -1f) - d * Vector3.Dot(CV(a, 0.1f, -1f), d)).normalized;
                var c0 = k % 3 == 0 ? DMoss : DLeafCols[k % 3];
                DarachFern(tailB, rp, d, up, rng.Range(0.65f, 1.1f), rng.Range(0.12f, 0.17f), 0.25f, c0, DMossL, 9, 0.1f, 0.5f);
            }
            for (int k = 0; k < 14; k++) // hanging moss strands
            {
                Vector3 rp = Vector3.Lerp(TP[0], TP[2], rng.Next()) + CV(rng.Range(-0.05f, 0.05f), 0f, 0f);
                Vector3 d = CV(rng.Range(-0.2f, 0.2f), -1f, rng.Range(-0.3f, 0f)).normalized;
                DarachLeaf(tailB, rp, d, CV(0f, 0f, -1f), rng.Range(0.5f, 0.8f), 0.025f, DMoss * 0.9f, 0f, 5, false, 0.6f);
            }
            leafSkin.Add(tailB, p => rig.Auto(p, 1 << DarachRig.KTail));

            // Feathered fetlocks of moss and fern, hanging over the root hooves.
            for (int leg = 0; leg < 4; leg++)
            {
                var fb = new B();
                Vector3 ca = jCa[leg], fe = jFe[leg];
                // Heavy Clydesdale feathering: two rings of long strands from mid-cannon down over the hoof.
                for (int k = 0; k < 38; k++)
                {
                    float a = k / 38f * Mathf.PI * 2f + rng.Range(-0.1f, 0.1f);
                    Vector3 o = CV(Mathf.Cos(a), 0f, Mathf.Sin(a));
                    float y = rng.Range(0.2f, 0.48f);
                    Vector3 axis = Vector3.Lerp(fe, ca, (y - fe.y) / Mathf.Max(0.01f, ca.y - fe.y));
                    Vector3 rp = axis + o * 0.12f;
                    Vector3 d = (Vector3.down + o * 0.45f).normalized;
                    var col = Color.Lerp(DMoss, k % 4 == 0 ? DLeafCols[5] : DMossL, rng.Next());
                    DarachLeaf(fb, rp, d, o, rng.Range(0.24f, 0.36f) * Mathf.Clamp01(y / 0.3f + 0.4f), rng.Range(0.035f, 0.05f), col, 0.1f, 3, false, 0.25f);
                }
                int ic = iCa[leg], ift = iFt[leg];
                float fy = fe.y, cy = fe.y + 0.25f;
                leafSkin.Add(fb, p => DarachRig.Two(ic, ift, CreatureSmooth(cy, fy, p.y)));
            }

            // ---------------- skinned renderers
            var bones = rig.Bones.ToArray();
            DarachSkinned(kit, "Darach Bark", model, tBody, bones, barkSkin, kit.Bark, true, true);
            DarachSkinned(kit, "Darach Foliage", model, tBody, bones, leafSkin, kit.Leaves, false, false);
            var glowSkin = new DarachSkin();
            glowSkin.Add(glow, p => (p.z > 1.3f && p.y > 2.1f) ? DarachRig.One(iHead) : BodyW(p));
            DarachSkinned(kit, "Darach Sap", model, tBody, bones, glowSkin, kit.Sap, false, false);

            // ---------------- saddle blanket (shown once trusted), seat and Purr's spot
            Vector3 seatTop = CreatureSurfaceF(F, CV(0f, 1.4f, 0.08f), Vector3.up, 1.2f);
            var saddle = DarachBlanket(kit, F, tBody, BODY);
            var seat = new GameObject("Seat").transform;
            seat.SetParent(tBody, false);
            seat.localPosition = seatTop + Vector3.up * (0.035f - 0.3f) - BODY;
            var purr = new GameObject("Purr Seat").transform;
            purr.SetParent(tBody, false);
            purr.localPosition = CreatureSurfaceF(F, CV(0f, 1.4f, -0.5f), Vector3.up, 1.2f) + Vector3.up * 0.03f - BODY;

            // Falling-leaf particle mesh.
            var lp = new B();
            DarachLeaf(lp, CV(0f, 0f, -0.07f), Vector3.forward, Vector3.up, 0.14f, 0.055f, Color.white, 0.1f, 3, true, 1f);
            var leafMesh = SaveMesh(lp.ToMesh("DarachLeafParticle"), "DarachLeafParticle");

            var dh = go.AddComponent<DarachHorse>();
            dh.model = model;
            dh.body = tBody; dh.pelvis = tPelv; dh.chest = tChst;
            dh.neck1 = tNk1; dh.neck2 = tNk2; dh.head = tHead; dh.forelock = tFlk; dh.mane1 = tMn1; dh.mane2 = tMn2;
            dh.legUpper = tUp; dh.legLower = tLo; dh.legCannon = tCa; dh.legHoof = tHo; dh.legFeather = tFt;
            dh.tail = tTail; dh.tailTip = tTip;
            dh.seat = seat; dh.purrSeat = purr;
            dh.saddle = saddle;
            dh.leafParticleMesh = leafMesh;
            dh.leafParticleMaterial = kit.LeafFx;
            saddle.SetActive(false);
            return go;
        }

        /// <summary>Walks a line over the field's surface from start, wandering a little and pulled by bias.</summary>
        private static List<Vector3> DarachVeinWalk(System.Func<Vector3, float> f, Vector3 start, Vector3 dir, Vector3 bias, int steps, float step, CreatureRng rng)
        {
            var pts = new List<Vector3>(steps + 1);
            var one = new List<Vector3>(1) { start };
            Vector3 p = CreatureOnSurface(f, one, 0f)[0];
            Vector3 d = dir.sqrMagnitude > 1e-6f ? dir.normalized : Vector3.down;
            for (int i = 0; i <= steps; i++)
            {
                if (p.y < 0.12f) break; // stop at the hoof
                pts.Add(p);
                Vector3 g = CreatureGrad(f, p, 0.004f);
                Vector3 n = g.sqrMagnitude > 1e-10f ? g.normalized : Vector3.up;
                d = d + bias * 0.35f + new Vector3(rng.Range(-1f, 1f), rng.Range(-1f, 1f), rng.Range(-1f, 1f)) * 0.4f;
                d -= n * Vector3.Dot(d, n);
                if (d.sqrMagnitude < 1e-6f) break;
                d.Normalize();
                one[0] = p + d * step;
                p = CreatureOnSurface(f, one, 0f)[0];
            }
            return pts;
        }

        /// <summary>The Celtic-knot leather saddle blanket, draped over the back (a mesh on the body bone).</summary>
        private static GameObject DarachBlanket(DarachKit kit, System.Func<Vector3, float> f, Transform bodyBone, Vector3 bodyAt)
        {
            const int nu = 56, nv = 34;
            const float th0 = -64f, th1 = 64f, z0 = -0.3f, z1 = 0.42f;
            var b = new B();
            var edge = new List<Vector3>();
            var grid = new Vector3[nu + 1, nv + 1];
            for (int j = 0; j <= nv; j++)
                for (int i = 0; i <= nu; i++)
                {
                    float th = Mathf.Lerp(th0, th1, i / (float)nu) * Mathf.Deg2Rad;
                    float z = Mathf.Lerp(z0, z1, j / (float)nv);
                    Vector3 dir = new Vector3(Mathf.Sin(th), Mathf.Cos(th), 0f);
                    Vector3 p = CreatureSurfaceF(f, CV(0f, 1.4f, z), dir, 1.2f);
                    Vector3 g = CreatureGrad(f, p, 0.004f);
                    Vector3 n = g.sqrMagnitude > 1e-10f ? g.normalized : dir;
                    grid[i, j] = p + n * 0.032f;
                    b.Add(grid[i, j], n, DarachBlanketColour(i / (float)nu * 2f - 1f, j / (float)nv * 2f - 1f));
                }
            int row = nu + 1;
            for (int j = 0; j < nv; j++)
                for (int i = 0; i < nu; i++)
                {
                    int a = j * row + i;
                    CreatureTri(b, a, a + row, a + 1);
                    CreatureTri(b, a + 1, a + row, a + row + 1);
                }
            // A rolled leather binding round the edge.
            for (int i = 0; i <= nu; i++) edge.Add(grid[i, 0]);
            for (int j = 1; j <= nv; j++) edge.Add(grid[nu, j]);
            for (int i = nu - 1; i >= 0; i--) edge.Add(grid[i, nv]);
            for (int j = nv - 1; j >= 1; j--) edge.Add(grid[0, j]);
            var ep = new List<Vector3>();
            for (int k = 0; k < edge.Count; k += 2) ep.Add(edge[k]);
            ep.Add(ep[0]);
            var ew = new float[ep.Count]; var ec = new Color[ep.Count];
            for (int k = 0; k < ep.Count; k++) { ew[k] = 0.011f; ec[k] = new Color(0.24f, 0.13f, 0.08f); }
            CreatureTube(b, ep.ToArray(), ew, ew, ec, Vector3.up, 6, 0f, 0f, false, false);
            // Gold tassels at the four corners.
            var gold = new Color(0.86f, 0.66f, 0.3f);
            foreach (var c in new[] { grid[0, 0], grid[nu, 0], grid[0, nv], grid[nu, nv] })
                CreatureBall(b, c + Vector3.down * 0.04f, CV(0.022f, 0.04f, 0.022f), Quaternion.identity, gold, gold * 0.7f, 8, 6, 0f);
            var mesh = b.ToMesh("DarachSaddle");
            SmoothNormalsWelded(mesh, 50f);
            kit.Tris += b.T.Count / 3;
            var t = MeshObj("Saddle Blanket", bodyBone, SaveMesh(mesh, "DarachSaddle"), kit.Saddle, -bodyAt, Quaternion.identity, Vector3.one, isStatic: false);
            var r = t.GetComponent<MeshRenderer>();
            if (r != null) r.shadowCastingMode = ShadowCastingMode.Off;
            return t.gameObject;
        }

        /// <summary>Tooled leather: a cream-and-gold border with a running knot, and an interlaced three-ring knot on each flank.</summary>
        private static Color DarachBlanketColour(float u, float v)
        {
            var leather = new Color(0.5f, 0.3f, 0.17f);
            var tooled = new Color(0.36f, 0.2f, 0.11f);
            var trim = new Color(0.84f, 0.66f, 0.36f);
            var binding = new Color(0.24f, 0.13f, 0.08f);
            float e = Mathf.Max(Mathf.Abs(u), Mathf.Abs(v));
            if (e > 0.93f) return binding;
            if (e > 0.84f) return trim;
            if (e > 0.66f)
            {
                float along = Mathf.Abs(u) > Mathf.Abs(v) ? v : u;
                float wave = Mathf.Sin(along * Mathf.PI * 6f) * 0.045f;
                bool line = Mathf.Abs(e - 0.75f - wave) < 0.022f || Mathf.Abs(e - 0.75f + wave) < 0.022f;
                return line ? trim : tooled;
            }
            // Three interlaced rings (a triquetra-like knot) on each flank.
            Vector2 q = new Vector2((Mathf.Abs(u) - 0.52f) * 1.7f, v * 0.85f);
            for (int i = 0; i < 3; i++)
            {
                float a = (90f + i * 120f) * Mathf.Deg2Rad;
                Vector2 c = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 0.2f;
                float d = Mathf.Abs((q - c).magnitude - 0.24f);
                if (d < 0.035f) return trim;
                if (d < 0.055f) return tooled;
            }
            return leather;
        }

        // =====================================================================
        // The glade
        // =====================================================================

        private static void DarachDressGlade(IslandGenerator gen, Transform island, Transform root, DarachKit kit, Vector3 lc, Vector3 centre, Transform nature)
        {
            var rng = new CreatureRng(4242u);
            Vector3 G(Vector3 world) => Ground(gen, island, island.InverseTransformPoint(new Vector3(world.x, 0f, world.z)));
            Vector3 toIsland = island.position - centre; toIsland.y = 0f;
            float entry = toIsland.sqrMagnitude > 0.01f ? Mathf.Atan2(toIsland.z, toIsland.x) : 0f;

            // ---- a ring of old mossy standing stones (a gap toward the island for the way in)
            var stones = new B();
            var moss = new B();
            var stonePos = new List<Vector3>();
            const int slots = 10;
            for (int i = 0; i < slots; i++)
            {
                float a = entry + (i + 0.5f) / slots * Mathf.PI * 2f;
                if (i == slots - 1 || i == 4) continue; // the entry gap, and one fallen away
                float r = 7.2f + rng.Range(-0.4f, 0.4f);
                Vector3 p = G(centre + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * r);
                float h = rng.Range(1.3f, 2.1f), w = rng.Range(0.55f, 0.8f), d = rng.Range(0.45f, 0.6f);
                var rot = Quaternion.Euler(rng.Range(-6f, 6f), rng.Range(0f, 360f), rng.Range(-6f, 6f));
                var rock = ProceduralMeshes.Rock(i * 1.7f + 3f, new Color(0.64f, 0.62f, 0.57f), new Color(0.4f, 0.4f, 0.42f), 0.25f);
                Vector3 local = p - centre;
                stones.Append(rock, Matrix4x4.TRS(local, rot, new Vector3(w, h / 0.75f, d)), Color.white);
                var cap = ProceduralMeshes.Blob(i * 0.9f + 2f, DMossL, DMoss, 0.3f, 1);
                moss.Append(cap, Matrix4x4.TRS(local + rot * new Vector3(0f, h * 0.9f, 0f), rot, new Vector3(w * 0.85f, 0.2f, d * 0.85f)), Color.white);
                var colGo = new GameObject("Stone Collider");
                colGo.transform.SetParent(root, false);
                colGo.transform.localPosition = local;
                colGo.transform.localRotation = rot;
                colGo.isStatic = true;
                var cap2 = colGo.AddComponent<CapsuleCollider>();
                cap2.radius = Mathf.Min(w, d) * 0.85f;
                cap2.height = Mathf.Max(h, cap2.radius * 2f);
                cap2.center = new Vector3(0f, h * 0.5f, 0f);
                stonePos.Add(p);
            }
            MeshObj("Standing Stones", root, SaveMesh(stones.ToMesh("DarachStones"), "DarachStones"), kit.M.RockMat, Vector3.zero, Quaternion.identity, Vector3.one);
            MeshObj("Stone Moss", root, SaveMesh(moss.ToMesh("DarachStoneMoss"), "DarachStoneMoss"), kit.M.Foliage, Vector3.zero, Quaternion.identity, Vector3.one);

            // ---- old roots snaking over the ground from the stones
            var roots = new B();
            for (int i = 0; i < stonePos.Count; i++)
            {
                if (i % 3 == 2) continue;
                Vector3 s0 = stonePos[i];
                Vector3 inward = (centre - s0); inward.y = 0f; inward.Normalize();
                Vector3 side = Vector3.Cross(Vector3.up, inward);
                float bend = rng.Range(-1.2f, 1.2f);
                var pts = new Vector3[6];
                var wds = new float[6];
                var cols = new Color[6];
                for (int k = 0; k < 6; k++)
                {
                    float t = k / 5f;
                    Vector3 p = s0 + inward * (0.3f + t * rng.Range(2.4f, 3.4f)) + side * (Mathf.Sin(t * Mathf.PI) * bend);
                    pts[k] = G(p) + Vector3.up * (0.05f + 0.06f * Mathf.Sin(t * Mathf.PI * 2f + i)) - centre;
                    wds[k] = Mathf.Lerp(0.13f, 0.035f, t);
                    cols[k] = Color.Lerp(DBarkM, DMoss, k % 2 == 0 ? 0.15f : 0.4f);
                }
                CreatureTube(roots, pts, wds, wds, cols, Vector3.up, 7, 0f, 0f, true, true);
            }
            MeshObj("Old Roots", root, SaveMesh(roots.ToMesh("DarachRoots"), "DarachRoots"), kit.Bark, Vector3.zero, Quaternion.identity, Vector3.one);

            // ---- a mossy fallen log on the way in (something to leap)
            {
                Vector3 dir = toIsland.sqrMagnitude > 0.01f ? toIsland.normalized : Vector3.forward;
                Vector3 want = island.InverseTransformPoint(centre + dir * 11.5f);
                Vector3 l = DarachFindSpot(gen, island, want, 2.8f, 4f, nature);
                if (DarachSpotPenalty(gen, island, l, 2.8f, nature) < 100f)
                {
                    Vector3 at = Ground(gen, island, l);
                    DarachClearTrees(nature, at, 3.5f);
                    Vector3 across = Vector3.Cross(Vector3.up, dir).normalized;
                    var log = new B();
                    var pts = new Vector3[8]; var wd = new float[8]; var cl = new Color[8];
                    for (int k = 0; k < 8; k++)
                    {
                        float t = k / 7f - 0.5f;
                        Vector3 p = at + across * (t * 5f);
                        pts[k] = G(p) + Vector3.up * 0.32f - centre;
                        wd[k] = 0.38f - Mathf.Abs(t) * 0.08f;
                        cl[k] = k % 2 == 0 ? DBarkM : DBarkL;
                    }
                    CreatureTube(log, pts, wd, wd, cl, Vector3.up, 12, 0f, 0f, true, true);
                    for (int k = 0; k < 7; k++)
                        DarachMoss(log, Vector3.Lerp(pts[1], pts[6], k / 6f) + Vector3.up * 0.33f, Vector3.up, rng.Range(0.16f, 0.26f), (uint)(k + 90));
                    MeshObj("Fallen Log", root, SaveMesh(log.ToMesh("DarachLog"), "DarachLog"), kit.Bark, Vector3.zero, Quaternion.identity, Vector3.one);
                    var lg = new GameObject("Fallen Log Collider");
                    lg.transform.SetParent(root, false);
                    lg.transform.localPosition = (pts[0] + pts[7]) * 0.5f;
                    lg.transform.localRotation = Quaternion.LookRotation(pts[7] - pts[0]);
                    lg.isStatic = true;
                    var lc2 = lg.AddComponent<CapsuleCollider>();
                    lc2.direction = 2;
                    lc2.radius = 0.36f;
                    lc2.height = (pts[7] - pts[0]).magnitude + 0.6f;
                }
            }

            // ---- the spring: a small still pool ringed with wet stones
            Vector3 poolC = G(centre + new Vector3(Mathf.Cos(entry + 2.3f), 0f, Mathf.Sin(entry + 2.3f)) * 3.8f);
            {
                var pool = new B();
                const int n = 24;
                float top = float.MinValue;
                var rim = new Vector3[n];
                for (int k = 0; k < n; k++)
                {
                    float a = k / (float)n * Mathf.PI * 2f;
                    float r = 1.35f * (1f + 0.12f * Mathf.Sin(a * 3f + 1f) + 0.06f * Mathf.Sin(a * 5f));
                    rim[k] = poolC + new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r);
                    top = Mathf.Max(top, G(rim[k]).y);
                }
                top = Mathf.Max(top, poolC.y) + 0.04f;
                var wc = new Color(1f, 1f, 1f, 0f);
                int ci = pool.Add(new Vector3(poolC.x, top, poolC.z) - centre, Vector3.up, wc);
                for (int k = 0; k < n; k++) pool.Add(new Vector3(rim[k].x, top, rim[k].z) - centre, Vector3.up, wc);
                for (int k = 0; k < n; k++) pool.Tri(ci, ci + 1 + (k + 1) % n, ci + 1 + k);
                var pt = MeshObj("Spring Pool", root, SaveMesh(pool.ToMesh("DarachPool"), "DarachPool"), kit.Water, Vector3.zero, Quaternion.identity, Vector3.one, isStatic: true);
                CreatureNoShadow(pt);
                var wet = new B();
                for (int k = 0; k < 10; k++)
                {
                    Vector3 p = rim[(k * 5) % n] + (rim[(k * 5) % n] - poolC).normalized * 0.12f;
                    p = G(p);
                    var rock = ProceduralMeshes.Rock(k * 2.3f + 11f, new Color(0.55f, 0.56f, 0.55f), new Color(0.32f, 0.34f, 0.36f), 0.3f);
                    float sc = rng.Range(0.22f, 0.38f);
                    wet.Append(rock, Matrix4x4.TRS(p - centre, Quaternion.Euler(0f, rng.Range(0f, 360f), 0f), new Vector3(sc * 1.3f, sc, sc)), Color.white);
                }
                MeshObj("Spring Stones", root, SaveMesh(wet.ToMesh("DarachSpringStones"), "DarachSpringStones"), kit.M.RockMat, Vector3.zero, Quaternion.identity, Vector3.one);
            }

            // ---- ferns everywhere (but not on the pool)
            var ferns = new B();
            for (int k = 0; k < 36; k++)
            {
                float a = rng.Range(0f, Mathf.PI * 2f), r = rng.Range(3f, 9.5f);
                Vector3 p = G(centre + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * r);
                if ((p - poolC).magnitude < 2f) continue;
                int fronds = 5 + (int)(rng.Next() * 3f);
                float size = rng.Range(0.6f, 1.05f);
                for (int f = 0; f < fronds; f++)
                {
                    float fa = f / (float)fronds * Mathf.PI * 2f + rng.Range(-0.3f, 0.3f);
                    Vector3 d = new Vector3(Mathf.Cos(fa), rng.Range(0.7f, 1.1f), Mathf.Sin(fa)).normalized;
                    DarachFern(ferns, p - centre, d, Vector3.up, size * rng.Range(0.8f, 1.1f), 0.13f * size, 0.55f, DMoss, DMossL, 9, 0.05f, 0.7f);
                }
            }
            CreatureNoShadow(MeshObj("Glade Ferns", root, SaveMesh(ferns.ToMesh("DarachFerns"), "DarachFerns"), kit.M.FoliageThin, Vector3.zero, Quaternion.identity, Vector3.one, isStatic: true));

            // ---- fireflies, the light shaft and a soft green light
            var glade = root.gameObject.AddComponent<DarachGlade>();
            var ball = new B();
            CreatureBall(ball, Vector3.zero, Vector3.one * 0.045f, Quaternion.identity, Color.white, Color.white, 8, 6, 1f);
            var ballMesh = SaveMesh(ball.ToMesh("DarachFirefly"), "DarachFirefly");
            var flies = new List<Transform>();
            for (int k = 0; k < 28; k++)
            {
                float a = rng.Range(0f, Mathf.PI * 2f), r = rng.Range(0.5f, 8.5f);
                Vector3 p = G(centre + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * r) + Vector3.up * rng.Range(0.6f, 2.6f);
                var t = MeshObj("Firefly", root, ballMesh, kit.Firefly, p - centre, Quaternion.identity, Vector3.one, isStatic: false);
                CreatureNoShadow(t);
                flies.Add(t);
            }
            glade.fireflies = flies.ToArray();

            var shaft = new B();
            {
                const int sides = 20, rings = 6;
                const float h = 11f;
                int start = shaft.V.Count;
                for (int j = 0; j <= rings; j++)
                {
                    float t = j / (float)rings; // 0 bottom, 1 top
                    float r = Mathf.Lerp(1.9f, 1.0f, t);
                    // Faint near the ground (where the camera is), strongest high up, fading out at the top.
                    float al = Mathf.Sin(Mathf.Clamp01(t * 1.1f) * Mathf.PI) * 0.25f * Mathf.Clamp01(t * 2.5f);
                    for (int i = 0; i < sides; i++)
                    {
                        float a = i / (float)sides * Mathf.PI * 2f;
                        Vector3 n = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                        shaft.Add(n * r + Vector3.up * (t * h), n, new Color(1f, 1f, 1f, al));
                    }
                }
                for (int j = 0; j < rings; j++)
                    for (int i = 0; i < sides; i++)
                    {
                        int a0 = start + j * sides + i, a1 = start + j * sides + (i + 1) % sides;
                        shaft.Tri(a0, a0 + sides, a1);
                        shaft.Tri(a1, a0 + sides, a1 + sides);
                    }
            }
            var st = MeshObj("Light Shaft", root, SaveMesh(shaft.ToMesh("DarachShaft"), "DarachShaft"), kit.Shaft, Vector3.up * 0.05f, Quaternion.Euler(10f, 25f, 0f), Vector3.one, isStatic: false);
            CreatureNoShadow(st);
            glade.shaft = st;
            var lightGo = new GameObject("Glade Light");
            lightGo.transform.SetParent(root, false);
            lightGo.transform.localPosition = Vector3.up * 2.8f;
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = new Color(0.62f, 1f, 0.5f);
            light.range = 10f;
            light.intensity = 0.9f;
            light.shadows = LightShadows.None;
            glade.glowLight = light;
        }

        // =====================================================================
        // Sweetroots
        // =====================================================================

        private static void DarachBuildSweetroot(DarachKit kit, Transform parent, Vector3 at, string id, int seed)
        {
            var go = new GameObject("Sweetroot " + id);
            go.transform.SetParent(parent, true);
            go.transform.position = at;
            go.transform.rotation = Quaternion.Euler(0f, seed * 73f, 0f);
            var s = new CreatureShape(0.02f);
            var skin = new Color(0.9f, 0.68f, 0.36f);
            s.Capsule(CV(0f, -0.04f, 0f), CV(0.02f, 0.11f, 0.01f), 0.065f, 0.03f, skin, 0f);
            s.Sphere(CV(0f, 0.02f, 0f), 0.07f, skin * 1.05f, 0.03f);
            s.Capsule(CV(0.05f, 0f, 0f), CV(0.14f, -0.03f, 0.05f), 0.025f, 0.01f, skin * 0.85f, 0.02f); // a side root
            s.Post = (q, n, c) => c * (0.9f + 0.18f * CreatureNoise(new Vector3(q.x * 30f, q.y * 60f, q.z * 30f), 3f));
            var b = new B();
            s.Mesh(b, 0.008f, 0.02f, 0.3f);
            for (int k = 0; k < 5; k++)
            {
                float a = k / 5f * Mathf.PI * 2f;
                Vector3 d = new Vector3(Mathf.Cos(a) * 0.5f, 1f, Mathf.Sin(a) * 0.5f).normalized;
                DarachLeaf(b, CV(0.02f, 0.11f, 0.01f), d, new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)), 0.17f, 0.045f, DLeafCols[k % 3], -0.2f, 4, false, 0f);
            }
            MeshObj("Root", go.transform, SaveMesh(b.ToMesh("DarachSweetroot"), "DarachSweetroot"), kit.RootMat, Vector3.zero, Quaternion.identity, Vector3.one, isStatic: false);
            var gb = new B();
            CreatureBall(gb, Vector3.zero, Vector3.one * 0.13f, Quaternion.identity, Color.white, new Color(1f, 1f, 1f, 0.4f), 12, 8, 0.55f);
            for (int k = 0; k < 4; k++)
            {
                float a = k * 1.7f;
                CreatureBall(gb, new Vector3(Mathf.Cos(a) * 0.2f, 0.12f + k * 0.07f, Mathf.Sin(a) * 0.2f), Vector3.one * 0.018f, Quaternion.identity, Color.white, Color.white, 6, 4, 1f);
            }
            var glow = MeshObj("Glow", go.transform, SaveMesh(gb.ToMesh("DarachSweetrootGlow"), "DarachSweetrootGlow"), kit.RootGlow, CV(0f, 0.05f, 0f), Quaternion.identity, Vector3.one, isStatic: false);
            CreatureNoShadow(glow);
            var sr = go.AddComponent<Sweetroot>();
            sr.rootId = id;
            sr.glow = glow;
        }
    }
}

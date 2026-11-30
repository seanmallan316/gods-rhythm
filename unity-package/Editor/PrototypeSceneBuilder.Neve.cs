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
    /// Neve the Arctic Axolotl, "the Ghost of the Frozen Deeps" (docs/concept-art/characters/neve_arctic_axolotl.jpg):
    /// a big, gentle axolotl of frosted pale-blue ice, ~3 m nose to tail and 0.9 m at the shoulder. Pebbly frosted
    /// skin (vertex colour and small domes from cellular noise: big plates on the back, fine pebbles on the belly),
    /// glowing cyan crack-veins (thin additive ribbons on the skin, low intensity), three feathery frond gills each
    /// side of a broad smiling head, small softly glowing eyes, translucent ice fins as a rounded, scalloped dorsal
    /// crest and tail paddle, short blunt icicles under the chin and belly, and four legs with webbed feet and blunt claws.
    ///
    /// Rig (identity rest rotations, axes as the model root: +z forward, +y up): Rig > Spine1 (hips) > Spine2 >
    /// Spine3 > Spine4 (chest) > Head > Jaw and six gill bones; legs (upper, lower, foot) on the chest (front) and hips
    /// (hind); Tail1..6 on the hips. Two SkinnedMeshRenderers: "Body" (skin, gills, eyes, glow veins) and "Ice Fins"
    /// (translucent fins and icicles, no shadows). No colliders.
    ///
    /// Her home: an ice-fishing hole in the south-west of the frozen lake (the lake's ice mesh is rebuilt with a round
    /// hole; its collider stays solid, <see cref="Neve"/> nudges Asa back out of the water), a broken-ice rim, a little
    /// cairn and a Piece of Heart she fetches from the bottom when Asa sings for her. Runs after BuildSnowWorld.
    /// </summary>
    public static partial class PrototypeSceneBuilder
    {
        /// <summary>Neve, the arctic axolotl spirit under the Frostcrown lake.</summary>
        static partial void BuildNeve(IslandGenerator gen, Transform island, Mats m, GameObject systems);

        private const string NvRootName = "Neve, Ghost of the Frozen Deeps (NPC)"; // "NPC": lit as a character

        // Bone indices.
        private const int NvSp0 = 0;    // + 0..3: Spine1 (hips, the rig root) .. Spine4 (chest)
        private const int NvHeadB = 4, NvJawB = 5;
        private const int NvGill0 = 6;  // + side * 3 + k (k 0 top, 1 middle, 2 low); left, right
        private const int NvLeg0 = 12;  // + leg * 3 + (0 upper, 1 lower, 2 foot); legs FL, FR, HL, HR
        private const int NvTail0 = 24; // six tail bones
        private const int NvBoneCount = 30;

        private const float NvHoleR = 1.1f;

        // Rest joints (model-local metres, the model root on the "ground" under her body).
        private static readonly Vector3[] NvSpineJ =
        {
            new Vector3(0f, 0.60f, -0.60f), new Vector3(0f, 0.62f, -0.28f), new Vector3(0f, 0.63f, 0.04f), new Vector3(0f, 0.64f, 0.32f),
        };
        private static readonly Vector3 NvHd = new Vector3(0f, 0.67f, 0.42f);
        private static readonly Vector3 NvJawJ = new Vector3(0f, 0.60f, 0.58f);
        private static readonly Vector3[] NvTailJ =
        {
            new Vector3(0f, 0.58f, -0.86f), new Vector3(0f, 0.555f, -1.08f), new Vector3(0f, 0.53f, -1.30f), new Vector3(0f, 0.505f, -1.51f),
            new Vector3(0f, 0.48f, -1.70f), new Vector3(0f, 0.455f, -1.86f), new Vector3(0f, 0.43f, -2.00f),
        };
        // The skin chain along the torso and head (joint i starts bone i's segment).
        private static readonly Vector3[] NvTorsoJ =
        {
            new Vector3(0f, 0.58f, -0.86f), new Vector3(0f, 0.62f, -0.28f), new Vector3(0f, 0.63f, 0.04f), new Vector3(0f, 0.64f, 0.32f),
            new Vector3(0f, 0.67f, 0.40f), new Vector3(0f, 0.69f, 0.72f),
        };
        private static readonly int[] NvTorsoBones = { NvSp0, NvSp0 + 1, NvSp0 + 2, NvSp0 + 3, NvHeadB };
        private static readonly int[] NvTailBones = { NvTail0, NvTail0 + 1, NvTail0 + 2, NvTail0 + 3, NvTail0 + 4, NvTail0 + 5 };

        // Palette: frosted pale-blue ice.
        private static readonly Color NvFrost = new Color(0.80f, 0.90f, 0.97f);
        private static readonly Color NvFrostBack = new Color(0.68f, 0.80f, 0.91f);
        private static readonly Color NvFrostBelly = new Color(0.90f, 0.95f, 0.99f);
        private static readonly Color NvSeam = new Color(0.47f, 0.62f, 0.80f);
        private static readonly Color NvSparkle = new Color(0.97f, 0.99f, 1f);
        private static readonly Color NvLip = new Color(0.40f, 0.52f, 0.70f);
        private static readonly Color NvGillBase = new Color(0.74f, 0.87f, 0.97f);
        private static readonly Color NvGillMid = new Color(0.60f, 0.82f, 0.97f);
        private static readonly Color NvGillTip = new Color(0.90f, 0.97f, 1f);
        private static readonly Color NvClaw = new Color(0.42f, 0.52f, 0.66f);
        private static readonly Color NvVein = new Color(0.35f, 0.88f, 1f);

        private sealed class NvKit
        {
            public Material Skin, Gill, Eye, Glow, Ice, Water;
        }

        private sealed class NvCtx
        {
            public System.Random Rng;
            public readonly RwSkin Skin = new RwSkin(), Gill = new RwSkin(), Eye = new RwSkin(), Glow = new RwSkin(), Ice = new RwSkin();
            public int Tris, Veins, Filaments, Icicles;
            public float R(float a, float b) => a + (b - a) * (float)Rng.NextDouble();
        }

        /// <summary>A tube surface that veins can be drawn on (same frame, radius and bumps as the tube).</summary>
        private sealed class NvSurf
        {
            public RwPath Path;
            public Vector3 Side0;
            public RwRadius Radius;
            public RwBump Bump;
            public Vector3[] Joints;
            public int[] Bones;
            public int Parent;

            public void At(float s, float th, out Vector3 p, out Vector3 n, out BoneWeight w, out float rr)
            {
                RwTubeAt(Path, Side0, Radius, s, th, out Vector3 p0, out Vector3 radial, out Vector3 tan, out float u);
                Path.Eval(s, out Vector3 c, out Vector3 t2, out float u2);
                float d = Bump != null ? Bump(p0, u, s, th) : 0f;
                p = p0 + radial * d;
                n = radial;
                rr = (p0 - c).magnitude;
                w = Joints != null ? RwChainSkin(RwChainParam(c, Joints), Bones, Parent) : RwW(Bones[0]);
            }
        }

        // ==================================================================== entry

        static partial void BuildNeve(IslandGenerator gen, Transform island, Mats m, GameObject systems)
        {
            if (GameObject.Find("Frostcrown Isles") == null)
            {
                Debug.LogWarning("[God's Rhythm] Neve: no Frostcrown Isles in the scene, skipped.");
                return;
            }
            try
            {
                NvBuild(m, systems);
            }
            catch (System.Exception ex)
            {
                var half = GameObject.Find(NvRootName);
                if (half != null) Object.DestroyImmediate(half);
                Debug.LogError("[God's Rhythm] Neve: build failed, the rest of the scene is unaffected. " + ex);
            }
        }

        private static void NvBuild(Mats m, GameObject systems)
        {
            var isles = GameObject.Find("Frostcrown Isles").transform;
            var ctx = new NvCtx { Rng = new System.Random(6113) };
            var kit = NvMaterials();

            // ---- Her home: the ice-fishing hole (root-local x/z of the isles), the rim and the cairn.
            Vector2 hole = NvPickHole(isles);
            bool carved = NvCarveLake(isles, hole, NvHoleR);
            NvHoleDressing(isles, hole, NvHoleR, m, kit, ctx);

            // ---- The model, built at the origin in its rest pose (model-local = world), then moved to the hole.
            var root = new GameObject(NvRootName).transform;
            root.position = Vector3.zero;
            root.rotation = Quaternion.identity;
            var modelT = new GameObject("Body").transform;
            modelT.SetParent(root, false);
            var rig = new GameObject("Rig").transform;
            rig.SetParent(modelT, false);
            var bones = NvSkeleton(rig);

            var torso = NvTorso(ctx);
            var headSurf = NvHeadParts(ctx);
            for (int side = 0; side < 2; side++)
                for (int k = 0; k < 3; k++) NvGill(ctx, side, k);
            var legSurfs = new NvSurf[4];
            for (int leg = 0; leg < 4; leg++) legSurfs[leg] = NvLeg(ctx, leg);
            var tailSurf = NvTail(ctx);
            NvFins(ctx, torso, tailSurf);
            NvIcicles(ctx, torso);

            // Glowing crack-veins: mostly on the flanks and back, a few on the head, tail and legs.
            NvVeins(ctx, torso, 18, 0.12f, 0.9f, 0f, Mathf.PI * 2f, 0.016f, 14);
            NvVeins(ctx, tailSurf, 8, 0.05f, 0.82f, 0f, Mathf.PI * 2f, 0.013f, 12);
            NvVeins(ctx, headSurf, 5, 0.1f, 0.72f, 0.35f, Mathf.PI - 0.35f, 0.010f, 7);
            for (int leg = 0; leg < 4; leg++) NvVeins(ctx, legSurfs[leg], 2, 0.2f, 0.85f, 0f, Mathf.PI * 2f, 0.009f, 7);

            var body = NvSkinned(ctx, "Body", modelT, bones, new[] { ctx.Skin, ctx.Gill, ctx.Eye, ctx.Glow }, new[] { kit.Skin, kit.Gill, kit.Eye, kit.Glow }, true);
            var fins = NvSkinned(ctx, "Ice Fins", modelT, bones, new[] { ctx.Ice }, new[] { kit.Ice }, false);

            Vector3 holeW = SnowCentre + new Vector3(hole.x, SnowIceY, hole.y);
            Vector3 lakeW = SnowCentre + new Vector3(SnowLakeC.x, SnowIceY, SnowLakeC.y);

            // ---- The gift: a Piece of Heart (house-loot logic, so it counts with the others and saves itself), hidden
            // far below the lake bed, out of reach of the drawer prompt and the kitten's treasure sense, until she brings it.
            // (Under the isles, not the "NPC" root: the shared heart material must stay a world material for BuildLighting.)
            var giftGo = new GameObject("Neve's Gift (Piece of Heart)");
            giftGo.transform.SetParent(isles, false);
            giftGo.transform.position = holeW + Vector3.down * 40f;
            var usePoint = new GameObject("Neve's Gift Use Point (out of reach)").transform;
            usePoint.SetParent(isles, false);
            usePoint.position = holeW + Vector3.down * 40f;
            var loot = giftGo.AddComponent<InteriorLoot>();
            loot.lootId = "neve-gift";
            loot.kind = InteriorLootKind.HeartPiece;
            loot.spot = InteriorLootSpot.Drawer; // no drawer: Use() just rises and grants it
            loot.amount = 1;
            loot.drawer = null;
            loot.usePoint = usePoint;
            loot.useRange = 0.01f;
            loot.searchLabel = "Search";
            loot.hint = "";
            loot.item = NvHeartItem(giftGo.transform, systems);
            EditorUtility.SetDirty(loot);

            // ---- Behaviour
            var nv = root.gameObject.AddComponent<Neve>();
            nv.model = modelT;
            nv.spine = new Transform[4];
            for (int i = 0; i < 4; i++) nv.spine[i] = bones[NvSp0 + i];
            nv.head = bones[NvHeadB];
            nv.jaw = bones[NvJawB];
            nv.gills = new Transform[6];
            for (int i = 0; i < 6; i++) nv.gills[i] = bones[NvGill0 + i];
            nv.legUpper = new Transform[4];
            nv.legLower = new Transform[4];
            nv.legFoot = new Transform[4];
            for (int leg = 0; leg < 4; leg++)
            {
                nv.legUpper[leg] = bones[NvLeg0 + leg * 3];
                nv.legLower[leg] = bones[NvLeg0 + leg * 3 + 1];
                nv.legFoot[leg] = bones[NvLeg0 + leg * 3 + 2];
            }
            nv.tail = new Transform[6];
            for (int i = 0; i < 6; i++) nv.tail[i] = bones[NvTail0 + i];
            nv.centreLocal = new Vector3(0f, 0.62f, -0.1f);
            nv.holeCentre = holeW;
            nv.holeRadius = NvHoleR;
            nv.lakeCentre = lakeW;
            nv.lakeRadius = SnowLakeR;
            nv.swimRadius = 17f;
            nv.swimDepth = 0.8f;
            nv.rimHeight = 0.06f;
            nv.gift = loot;
            nv.fxMaterial = SilentOrganAlphaMaterial("NeveFx", 3012);

            // Placed at the hole; she starts under the ice (the runtime moves only the Body).
            root.position = holeW;
            Vector3 toCentre = lakeW - holeW;
            toCentre.y = 0f;
            modelT.position = holeW + toCentre.normalized * 4f + Vector3.down * (0.8f + 0.62f);
            modelT.rotation = Quaternion.LookRotation(toCentre.normalized, Vector3.up);
            EditorUtility.SetDirty(nv);

            ScRepaint("neve", modelT); // repainted to its concept sheet (StylisedCreatures.cs); left as built on failure
            int vb = body.sharedMesh != null ? body.sharedMesh.vertexCount : 0;
            int vf = fins.sharedMesh != null ? fins.sharedMesh.vertexCount : 0;
            Debug.Log($"[God's Rhythm] Neve the Arctic Axolotl lives under the Frostcrown lake: ice-fishing hole at ({holeW.x:0.0}, {holeW.y:0.0}, {holeW.z:0.0}) " +
                      $"(radius {NvHoleR:0.0} m, ice mesh {(carved ? "carved" : "NOT carved")}; collider solid), {NvBoneCount} bones, {ctx.Tris} triangles ({vb + vf} vertices), " +
                      $"{ctx.Veins} glow veins, {ctx.Filaments} gill filaments, {ctx.Icicles} icicles, 2 skinned renderers; gift flag houseloot:neve-gift, " +
                      "talk flags neve:talk-1 / neve:talk-2.");
        }

        // ==================================================================== the hole

        /// <summary>A spot in the lake's south-west, clear of the powder drifts and frozen bubbles the snow module scattered.</summary>
        private static Vector2 NvPickHole(Transform isles)
        {
            var pts = new List<Vector2>();
            void Collect(string child, float yMin, float yMax)
            {
                var t = isles.Find(child);
                var mf = t != null ? t.GetComponent<MeshFilter>() : null;
                if (mf == null || mf.sharedMesh == null) return;
                var vs = mf.sharedMesh.vertices;
                float r2 = (SnowLakeR + 1f) * (SnowLakeR + 1f);
                for (int i = 0; i < vs.Length; i++)
                {
                    Vector3 v = vs[i];
                    if (v.y < yMin || v.y > yMax) continue;
                    var q = new Vector2(v.x, v.z);
                    if ((q - SnowLakeC).sqrMagnitude > r2) continue;
                    pts.Add(q);
                }
            }
            Collect("Snow Drifts and Caps", SnowIceY - 0.1f, SnowIceY + 0.25f);
            Collect("Icicles and Small Crystals", SnowIceY - 0.8f, SnowIceY + 0.05f);

            Vector2 best = SnowLakeC + new Vector2(-11f, -11f);
            float bestScore = float.MinValue;
            float[] radii = { 12.5f, 14f, 15.5f };
            foreach (float r in radii)
                for (float deg = 200f; deg <= 250.1f; deg += 5f)
                {
                    float a = deg * Mathf.Deg2Rad;
                    Vector2 c = SnowLakeC + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r;
                    float near = 99f;
                    for (int i = 0; i < pts.Count; i++) near = Mathf.Min(near, Vector2.Distance(pts[i], c));
                    float score = Mathf.Min(near, 5f) - 0.01f * Mathf.Abs(deg - 225f) - 0.1f * Mathf.Abs(r - 14f);
                    if (score > bestScore) { bestScore = score; best = c; }
                }
            return best;
        }

        /// <summary>Rebuilds the lake's ice mesh with a round hole (the collider keeps the solid original).</summary>
        private static bool NvCarveLake(Transform isles, Vector2 hole, float rh)
        {
            var lake = isles.Find("Frozen Lake Ice");
            var mf = lake != null ? lake.GetComponent<MeshFilter>() : null;
            if (mf == null)
            {
                Debug.LogWarning("[God's Rhythm] Neve: 'Frozen Lake Ice' not found; the ice hole is drawn without a gap in the ice.");
                return false;
            }
            float R = SnowLakeR + 0.8f; // the snow module's lake disc
            var b = new B();
            const int N = 128, K = 9;
            Vector2 o = hole - SnowLakeC;
            for (int j = 0; j <= N; j++)
            {
                float a = j / (float)N * Mathf.PI * 2f;
                Vector2 d = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                // Where a ray from the hole meets the lake's edge (the hole is inside, so exactly once).
                float bb = Vector2.Dot(o, d), cc = o.sqrMagnitude - R * R;
                float tmax = -bb + Mathf.Sqrt(Mathf.Max(0f, bb * bb - cc));
                for (int k = 0; k <= K; k++)
                {
                    float f = k / (float)K;
                    float t = Mathf.Lerp(rh, tmax, f * f * 0.6f + f * 0.4f); // denser near the hole
                    Vector2 q = hole + d * t;
                    b.Add(new Vector3(q.x, SnowIceY, q.y), Vector3.up, Color.white);
                }
            }
            int row = K + 1;
            for (int j = 0; j < N; j++)
                for (int k = 0; k < K; k++)
                {
                    int A = j * row + k, Bv = (j + 1) * row + k, C = A + 1, D = Bv + 1;
                    b.Tri(A, Bv, C);
                    b.Tri(Bv, D, C);
                }
            var mesh = SaveMesh(b.ToMesh("FrostcrownLakeHoled"), "FrostcrownLakeHoled");
            mf.sharedMesh = mesh;
            EditorUtility.SetDirty(mf);
            return true;
        }

        /// <summary>The hole's open water, its broken-ice rim and wall, snow drifts and a little cairn (root-local).</summary>
        private static void NvHoleDressing(Transform isles, Vector2 hole, float rh, Mats m, NvKit kit, NvCtx ctx)
        {
            var ice = new B();
            var water = new B();
            var rock = new B();
            var snow = new B();
            float y = SnowIceY;
            Vector3 c = new Vector3(hole.x, y, hole.y);
            const int S = 64;

            // ---- Open water, a little below the ice.
            int o = water.Add(c + Vector3.down * 0.10f, Vector3.up, Color.white);
            for (int i = 0; i <= S; i++)
            {
                float a = i / (float)S * Mathf.PI * 2f;
                water.Add(c + new Vector3(Mathf.Cos(a) * (rh + 0.06f), -0.10f, Mathf.Sin(a) * (rh + 0.06f)), Vector3.up, Color.white);
            }
            for (int i = 0; i < S; i++) water.Tri(o, o + 2 + i, o + 1 + i);

            // ---- The ice wall inside the hole (faces inwards) and a low, rounded rim of pushed-up ice.
            float[] wob = new float[S + 1];
            for (int i = 0; i <= S; i++) wob[i] = Mathf.PerlinNoise(i * 0.37f + 3.1f, 7.7f);
            wob[S] = wob[0];
            int w0 = ice.V.Count;
            for (int i = 0; i <= S; i++)
            {
                float a = i / (float)S * Mathf.PI * 2f;
                Vector3 d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                Vector3 top = c + d * (rh - 0.02f) + Vector3.down * 0.02f, bot = c + d * (rh - 0.05f) + Vector3.down * 0.32f;
                ice.Add(top, -d, SnowIceColour(top, 0.2f));
                ice.Add(bot, -d, SnowIceColour(bot, -0.2f));
            }
            for (int i = 0; i < S; i++)
            {
                int A = w0 + i * 2, C = A + 1, Bv = A + 2, D = A + 3;
                ice.Tri(A, C, Bv);
                ice.Tri(Bv, C, D);
            }
            const int M = 7;
            int r0 = ice.V.Count;
            for (int i = 0; i <= S; i++)
            {
                float a = i / (float)S * Mathf.PI * 2f;
                Vector3 d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                for (int k = 0; k <= M; k++)
                {
                    float f = k / (float)M;
                    float r = Mathf.Lerp(rh - 0.02f, rh + 0.48f + 0.08f * wob[i], f);
                    float h = 0.085f * Mathf.Pow(Mathf.Sin(Mathf.PI * Mathf.Clamp01(f * 1.15f)), 0.7f) * (0.75f + 0.5f * wob[i]);
                    if (k == 0) h = -0.02f;
                    if (k == M) h = 0.004f;
                    Vector3 p = c + d * r + Vector3.up * h;
                    ice.Add(p, Vector3.up, SnowIceColour(p, 0.35f + 0.3f * (1f - f)));
                }
            }
            int row = M + 1;
            for (int i = 0; i < S; i++)
                for (int k = 0; k < M; k++)
                {
                    int A = r0 + i * row + k, Bv = r0 + (i + 1) * row + k, C = A + 1, D = Bv + 1;
                    ice.Tri(A, Bv, C);
                    ice.Tri(Bv, D, C);
                }

            // ---- Broken ice slabs pushed up round the rim, and two little floes at the water's edge.
            for (int i = 0; i < 16; i++)
            {
                float a = (i + ctx.R(-0.3f, 0.3f)) / 16f * Mathf.PI * 2f;
                float r = rh + ctx.R(0.3f, 0.8f);
                float s = ctx.R(0.14f, 0.32f);
                Vector3 p = c + new Vector3(Mathf.Cos(a) * r, ctx.R(0.0f, 0.03f), Mathf.Sin(a) * r);
                ice.Append(PM.Blob(ctx.R(0f, 100f), SnowIcePale, SnowIceDeep, 0.22f, 1),
                    Matrix4x4.TRS(p, Quaternion.Euler(ctx.R(-14f, 14f), ctx.R(0f, 360f), ctx.R(-14f, 14f)), new Vector3(s * 1.3f, s * 0.32f, s)), Color.white);
            }
            for (int i = 0; i < 2; i++)
            {
                float a = ctx.R(0f, Mathf.PI * 2f);
                float s = ctx.R(0.12f, 0.18f);
                Vector3 p = c + new Vector3(Mathf.Cos(a) * (rh - 0.18f), -0.09f, Mathf.Sin(a) * (rh - 0.18f));
                ice.Append(PM.Blob(ctx.R(0f, 100f), SnowIcePale, SnowIceDeep, 0.2f, 1),
                    Matrix4x4.TRS(p, Quaternion.Euler(0f, ctx.R(0f, 360f), 0f), new Vector3(s * 1.4f, s * 0.25f, s)), Color.white);
            }

            // ---- Snow banked up beside the rim.
            for (int i = 0; i < 6; i++)
            {
                float a = ctx.R(0f, Mathf.PI * 2f);
                float r = rh + ctx.R(0.7f, 1.4f);
                Vector3 p = c + new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r);
                snow.Append(PM.Blob(ctx.R(0f, 100f), SnowWhite, SnowShade, 0.18f, 1),
                    Matrix4x4.TRS(p, Quaternion.Euler(0f, a * Mathf.Rad2Deg + 90f, 0f), new Vector3(ctx.R(0.45f, 0.8f), ctx.R(0.07f, 0.12f), ctx.R(0.3f, 0.5f))), Color.white);
            }

            // ---- The cairn: five stacked stones with a cap of snow, on the bank side of the hole.
            Vector2 outward = (hole - SnowLakeC).normalized;
            Vector2 perp = new Vector2(-outward.y, outward.x);
            Vector2 cz = hole + outward * 2.3f + perp * 0.7f;
            Vector3 cairn = new Vector3(cz.x, y, cz.y);
            float[] sizes = { 0.42f, 0.34f, 0.27f, 0.2f, 0.14f };
            float stack = 0f;
            for (int i = 0; i < sizes.Length; i++)
            {
                float s = sizes[i];
                float hgt = s * 0.55f;
                Vector3 p = cairn + new Vector3(ctx.R(-0.03f, 0.03f), stack + hgt * 0.5f, ctx.R(-0.03f, 0.03f));
                float g = ctx.R(0.42f, 0.56f);
                rock.Append(PM.Blob(ctx.R(0f, 100f), new Color(g, g, g * 1.05f), new Color(g * 0.6f, g * 0.6f, g * 0.68f), 0.15f, 1),
                    Matrix4x4.TRS(p, Quaternion.Euler(ctx.R(-6f, 6f), ctx.R(0f, 360f), ctx.R(-6f, 6f)), new Vector3(s, hgt * 0.62f, s * 0.9f)), Color.white);
                stack += hgt * 0.95f;
                if (i < sizes.Length - 1 && ctx.R(0f, 1f) < 0.6f)
                    snow.Append(PM.Blob(ctx.R(0f, 100f), SnowWhite, SnowShade, 0.15f, 1),
                        Matrix4x4.TRS(p + Vector3.up * (hgt * 0.32f) + new Vector3(ctx.R(-0.1f, 0.1f), 0f, ctx.R(-0.1f, 0.1f)), Quaternion.identity, new Vector3(s * 0.5f, 0.03f, s * 0.4f)), Color.white);
            }
            snow.Append(PM.Blob(ctx.R(0f, 100f), SnowWhite, SnowShade, 0.15f, 1),
                Matrix4x4.TRS(cairn + Vector3.up * (stack + 0.01f), Quaternion.identity, new Vector3(0.13f, 0.06f, 0.12f)), Color.white);
            snow.Append(PM.Blob(ctx.R(0f, 100f), SnowWhite, SnowShade, 0.2f, 1),
                Matrix4x4.TRS(cairn, Quaternion.identity, new Vector3(0.6f, 0.08f, 0.55f)), Color.white);

            // ---- Output (static scenery under the isles).
            var iceMat = SnowLoadMat("FrostcrownIceGlass");
            if (iceMat == null) iceMat = kit.Skin;
            var snowMat = SnowLoadMat("FrostcrownSnowTerrain");
            if (snowMat == null) snowMat = kit.Skin;
            var rockMat = SnowLoadMat("FrostcrownRock");
            if (rockMat == null) rockMat = m.RockMat;

            var iceMesh = ice.ToMesh("NeveHoleRim");
            iceMesh.RecalculateNormals();
            var tIce = MeshObj("Neve's Ice Hole (rim)", isles, SaveMesh(iceMesh, "NeveHoleRim"), iceMat, Vector3.zero, Quaternion.identity, Vector3.one, isStatic: true);
            tIce.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            var tWater = MeshObj("Neve's Ice Hole (open water)", isles, SaveMesh(water.ToMesh("NeveHoleWater"), "NeveHoleWater"), kit.Water, Vector3.zero, Quaternion.identity, Vector3.one, isStatic: true);
            var wr = tWater.GetComponent<MeshRenderer>();
            wr.shadowCastingMode = ShadowCastingMode.Off;
            wr.receiveShadows = false;
            var snowMesh = snow.ToMesh("NeveHoleSnow");
            var tSnow = MeshObj("Neve's Ice Hole (snow)", isles, SaveMesh(snowMesh, "NeveHoleSnow"), snowMat, Vector3.zero, Quaternion.identity, Vector3.one, isStatic: true);
            tSnow.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            var tRock = MeshObj("Neve's Cairn", isles, SaveMesh(rock.ToMesh("NeveCairn"), "NeveCairn"), rockMat, Vector3.zero, Quaternion.identity, Vector3.one, isStatic: true);
            var col = new GameObject("Neve's Cairn (collider)");
            col.transform.SetParent(isles, false);
            col.transform.localPosition = cairn;
            col.isStatic = true;
            var cap = col.AddComponent<CapsuleCollider>();
            cap.center = new Vector3(0f, 0.45f, 0f);
            cap.radius = 0.34f;
            cap.height = 0.95f;
            ctx.Tris += (ice.T.Count + water.T.Count + rock.T.Count + snow.T.Count) / 3;
            if (tRock == null) Debug.LogWarning("[God's Rhythm] Neve: cairn mesh missing.");
        }

        /// <summary>The Piece of Heart model that rises from the water (hidden until given).</summary>
        private static Transform NvHeartItem(Transform parent, GameObject systems)
        {
            var item = new GameObject("Piece of Heart").transform;
            item.SetParent(parent, false);
            var ps = systems != null ? systems.GetComponent<PickupSettings>() : null;
            if (ps != null && ps.heartMesh != null && ps.heartMaterial != null)
            {
                var heart = MeshObj("Heart", item, ps.heartMesh, ps.heartMaterial, Vector3.zero, Quaternion.identity, Vector3.one * 0.3f, isStatic: false);
                heart.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            }
            else
            {
                var s = Prim(PrimitiveType.Sphere, "Heart", item, Vector3.zero, Vector3.one * 0.35f, Mats.Toon("NeveGiftHeart", new Color(1f, 0.45f, 0.55f)));
                s.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            }
            if (ps != null && ps.haloMesh != null && ps.heartHaloMaterial != null)
            {
                var halo = MeshObj("Halo", item, ps.haloMesh, ps.heartHaloMaterial, Vector3.zero, Quaternion.identity, Vector3.one * 0.95f, isStatic: false);
                halo.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            }
            return item;
        }

        // ==================================================================== materials

        private static NvKit NvMaterials()
        {
            var k = new NvKit();
            k.Skin = Mats.Toon("NeveFrostSkin", Color.white, vertexColor: true);
            Mats.SetColor(k.Skin, "_ShadeColor", new Color(0.55f, 0.66f, 0.86f));
            Mats.SetColor(k.Skin, "_OutlineColor", new Color(0.14f, 0.22f, 0.36f));
            Mats.SetFloat(k.Skin, "_OutlineWidth", 0.8f);
            Mats.SetFloat(k.Skin, "_BandSoftness", 0.16f);
            Mats.SetFloat(k.Skin, "_BandThreshold", 0.42f);
            Mats.SetFloat(k.Skin, "_AmbientStrength", 0.4f);
            Mats.SetFloat(k.Skin, "_RimStrength", 0.55f);
            Mats.SetColor(k.Skin, "_RimColor", new Color(0.75f, 0.95f, 1f));
            Mats.SetFloat(k.Skin, "_RimPower", 2.6f);
            Mats.SetFloat(k.Skin, "_SkyRim", 0.4f);
            Mats.SetColor(k.Skin, "_SpecColor", new Color(0.7f, 0.85f, 1f));
            Mats.SetFloat(k.Skin, "_SpecSize", 0.06f);
            Mats.SetFloat(k.Skin, "_SpecSoftness", 0.01f);
            Mats.Paint(k.Skin, 0.03f, 0.9f);

            // The gill filaments are small and thin: no inverted-hull outline (it would make them heavy and dark).
            k.Gill = Mats.Toon("NeveGills", Color.white, vertexColor: true, outline: false);
            Mats.SetColor(k.Gill, "_ShadeColor", new Color(0.52f, 0.68f, 0.9f));
            Mats.SetFloat(k.Gill, "_BandSoftness", 0.2f);
            Mats.SetFloat(k.Gill, "_AmbientStrength", 0.45f);
            Mats.SetFloat(k.Gill, "_RimStrength", 0.6f);
            Mats.SetColor(k.Gill, "_RimColor", new Color(0.8f, 0.97f, 1f));
            Mats.SetFloat(k.Gill, "_SkyRim", 0.4f);

            // Small and only softly self-lit: the player disliked big glowing blob eyes.
            k.Eye = Mats.Toon("NeveEye", new Color(0.55f, 0.92f, 1f), vertexColor: false, outline: false);
            Mats.SetColor(k.Eye, "_ShadeColor", new Color(0.35f, 0.7f, 0.92f));
            Mats.SetColor(k.Eye, "_EmissionColor", new Color(0.12f, 0.42f, 0.62f));
            Mats.SetColor(k.Eye, "_SpecColor", Color.white);
            Mats.SetFloat(k.Eye, "_SpecSize", 0.08f);
            Mats.SetFloat(k.Eye, "_SpecSoftness", 0.01f);
            Mats.SetFloat(k.Eye, "_RimStrength", 0.2f);

            // The crack-veins: a soft additive glow at low intensity, slowly pulsing along her body.
            // (Near-white material colour: the ribbons' vertex colour carries the cyan.)
            k.Glow = CreatureGlowMaterial("NeveVeinGlow", new Color(0.85f, 1f, 1f), 0.85f, 0.25f, 1.1f);
            Mats.SetFloat(k.Glow, "_FresnelStrength", 0f);
            Mats.SetFloat(k.Glow, "_PulseSpread", 0.8f);
            Mats.SetFloat(k.Glow, "_Cull", 0f);

            k.Ice = NvLitTransparent("NeveIceFin", new Color(0.72f, 0.92f, 1f, 0.5f), 0f, 0.9f, new Color(0.04f, 0.10f, 0.14f), 3000);
            k.Water = NvLitTransparent("NeveHoleWater", new Color(0.08f, 0.22f, 0.34f, 0.86f), 2f, 0.95f, Color.black, 3000);
            return k;
        }

        /// <summary>Stock URP Lit set up as a transparent, glossy surface (like the snow module's lake ice).</summary>
        private static Material NvLitTransparent(string name, Color c, float cull, float smooth, Color emission, int queue)
        {
            var mat = Mats.Make(name, "Universal Render Pipeline/Lit", "Universal Render Pipeline/Unlit", c);
            Mats.SetFloat(mat, "_Surface", 1f);
            Mats.SetFloat(mat, "_Blend", 0f);
            Mats.SetFloat(mat, "_SrcBlend", (float)BlendMode.SrcAlpha);
            Mats.SetFloat(mat, "_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            Mats.SetFloat(mat, "_SrcBlendAlpha", (float)BlendMode.One);
            Mats.SetFloat(mat, "_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
            Mats.SetFloat(mat, "_ZWrite", 0f);
            Mats.SetFloat(mat, "_Cull", cull);
            Mats.SetFloat(mat, "_AlphaClip", 0f);
            Mats.SetFloat(mat, "_Smoothness", smooth);
            Mats.SetFloat(mat, "_Metallic", 0f);
            Mats.SetFloat(mat, "_SpecularHighlights", 1f);
            Mats.SetFloat(mat, "_EnvironmentReflections", 1f);
            mat.SetOverrideTag("RenderType", "Transparent");
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            mat.DisableKeyword("_ALPHAMODULATE_ON");
            mat.DisableKeyword("_ALPHATEST_ON");
            if (emission.maxColorComponent > 0.001f)
            {
                Mats.SetColor(mat, "_EmissionColor", emission);
                mat.EnableKeyword("_EMISSION");
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            }
            else mat.DisableKeyword("_EMISSION");
            mat.renderQueue = queue;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        // ==================================================================== skeleton

        private static void NvGillSpec(int k, float sx, out Vector3 basePos, out Vector3 dir, out float len)
        {
            switch (k)
            {
                case 0:
                    basePos = new Vector3(sx * 0.25f, 0.83f, 0.50f);
                    dir = new Vector3(sx * 0.55f, 0.78f, -0.30f);
                    len = 0.40f;
                    break;
                case 1:
                    basePos = new Vector3(sx * 0.31f, 0.74f, 0.49f);
                    dir = new Vector3(sx * 0.88f, 0.32f, -0.36f);
                    len = 0.44f;
                    break;
                default:
                    basePos = new Vector3(sx * 0.27f, 0.65f, 0.50f);
                    dir = new Vector3(sx * 0.82f, -0.10f, -0.56f);
                    len = 0.34f;
                    break;
            }
            dir.Normalize();
        }

        /// <summary>Leg joints: k 0 shoulder / hip, 1 elbow / knee, 2 wrist / ankle (the foot bone), 3 the pad.</summary>
        private static Vector3 NvLegJ(int leg, int k)
        {
            float sx = (leg % 2 == 0) ? -1f : 1f;
            bool front = leg < 2;
            switch (k)
            {
                case 0: return front ? new Vector3(sx * 0.26f, 0.52f, 0.28f) : new Vector3(sx * 0.25f, 0.52f, -0.58f);
                case 1: return front ? new Vector3(sx * 0.40f, 0.30f, 0.24f) : new Vector3(sx * 0.40f, 0.30f, -0.50f);
                case 2: return front ? new Vector3(sx * 0.44f, 0.07f, 0.32f) : new Vector3(sx * 0.44f, 0.07f, -0.64f);
                default: return front ? new Vector3(sx * 0.47f, 0.025f, 0.40f) : new Vector3(sx * 0.48f, 0.025f, -0.56f);
            }
        }

        private static Transform[] NvSkeleton(Transform rig)
        {
            var bones = new Transform[NvBoneCount];
            Transform Mk(int idx, string name, Transform parent, Vector3 pos)
            {
                var t = new GameObject(name).transform;
                t.SetParent(parent, false);
                t.position = pos;
                t.rotation = Quaternion.identity;
                bones[idx] = t;
                return t;
            }

            var s0 = Mk(NvSp0, "Spine1 (Hips)", rig, NvSpineJ[0]);
            var s1 = Mk(NvSp0 + 1, "Spine2", s0, NvSpineJ[1]);
            var s2 = Mk(NvSp0 + 2, "Spine3", s1, NvSpineJ[2]);
            var s3 = Mk(NvSp0 + 3, "Spine4 (Chest)", s2, NvSpineJ[3]);
            var head = Mk(NvHeadB, "Head", s3, NvHd);
            Mk(NvJawB, "Jaw", head, NvJawJ);
            string[] gk = { "Top", "Middle", "Low" };
            for (int side = 0; side < 2; side++)
                for (int k = 0; k < 3; k++)
                {
                    float sx = side == 0 ? -1f : 1f;
                    NvGillSpec(k, sx, out Vector3 bp, out Vector3 dir, out float len);
                    Mk(NvGill0 + side * 3 + k, "Gill " + (side == 0 ? "L " : "R ") + gk[k], head, bp);
                }

            string[] legName = { "FL", "FR", "HL", "HR" };
            for (int leg = 0; leg < 4; leg++)
            {
                int b = NvLeg0 + leg * 3;
                var up = Mk(b, legName[leg] + " Upper", leg < 2 ? s3 : s0, NvLegJ(leg, 0));
                var lo = Mk(b + 1, legName[leg] + " Lower", up, NvLegJ(leg, 1));
                Mk(b + 2, legName[leg] + " Foot", lo, NvLegJ(leg, 2));
            }

            Transform parentT = s0;
            for (int i = 0; i < 6; i++) parentT = Mk(NvTail0 + i, "Tail" + (i + 1), parentT, NvTailJ[i]);
            return bones;
        }

        // ==================================================================== skinned output

        private static SkinnedMeshRenderer NvSkinned(NvCtx ctx, string name, Transform parent, Transform[] bones, RwSkin[] parts, Material[] mats, bool shadows)
        {
            var v = new List<Vector3>();
            var n = new List<Vector3>();
            var c = new List<Color>();
            var w = new List<BoneWeight>();
            var tris = new List<int>[parts.Length];
            for (int k = 0; k < parts.Length; k++)
            {
                var g = parts[k].Geo;
                parts[k].Pin(RwW(NvSp0)); // (anything not weighted rides the hips)
                int start = v.Count;
                v.AddRange(g.V);
                n.AddRange(g.N);
                c.AddRange(g.C);
                for (int i = 0; i < g.V.Count; i++) w.Add(parts[k].W[i]);
                var t = new List<int>(g.T.Count);
                foreach (int idx in g.T) t.Add(start + idx);
                tris[k] = t;
                ctx.Tris += g.T.Count / 3;
            }
            var mesh = new Mesh { name = "Neve" + name.Replace(" ", "") };
            if (v.Count > 65000) mesh.indexFormat = IndexFormat.UInt32;
            mesh.SetVertices(v);
            mesh.SetNormals(n);
            mesh.SetColors(c);
            mesh.subMeshCount = parts.Length;
            for (int k = 0; k < parts.Length; k++) mesh.SetTriangles(tris[k], k);
            mesh.boneWeights = w.ToArray();
            mesh.RecalculateBounds();
            SmoothNormalsWelded(mesh, 60f); // closes the tube seams and caps

            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.isStatic = false;
            var bind = new Matrix4x4[bones.Length];
            for (int i = 0; i < bones.Length; i++) bind[i] = bones[i].worldToLocalMatrix * go.transform.localToWorldMatrix;
            mesh.bindposes = bind;
            SaveMesh(mesh, mesh.name);

            var smr = go.AddComponent<SkinnedMeshRenderer>();
            smr.sharedMesh = mesh;
            smr.bones = bones;
            smr.rootBone = bones[NvSp0];
            smr.sharedMaterials = mats;
            smr.quality = SkinQuality.Bone2;
            smr.updateWhenOffscreen = false;
            // Hips space: room for the long tail, the raised head and the flared gills.
            smr.localBounds = new Bounds(new Vector3(0f, 0.1f, 0.2f), new Vector3(3.4f, 2.8f, 4.6f));
            if (!shadows) smr.shadowCastingMode = ShadowCastingMode.Off;
            return smr;
        }

        // ==================================================================== skin

        /// <summary>
        /// Pebbly frosted skin: cells of <paramref name="scale"/> metres, each pebble domed and lighter, the seams
        /// between them a deeper blue; greyer on the back, paler underneath, a few frost sparkles.
        /// </summary>
        private static Color NvSkinColour(Vector3 p, Vector3 radial, float scale)
        {
            float up = radial.y;
            Color c = Color.Lerp(NvFrost, NvFrostBack, Mathf.Clamp01(up) * 0.6f);
            c = Color.Lerp(c, NvFrostBelly, Mathf.Clamp01(-up) * 0.8f);
            float f1 = RwCell(p / Mathf.Max(0.02f, scale));
            c = Color.Lerp(c, NvSeam, RwSS(0.32f, 0.55f, f1) * 0.55f);
            c = Color.Lerp(c, NvSparkle, (1f - RwSS(0.05f, 0.3f, f1)) * 0.25f);
            float speck = RwHash(Mathf.FloorToInt(p.x * 60f), Mathf.FloorToInt(p.y * 60f), Mathf.FloorToInt(p.z * 60f), 7);
            if (speck > 0.94f) c = Color.Lerp(c, Color.white, 0.5f);
            c.a = 1f;
            return c;
        }

        /// <summary>The pebble dome height (m) at a point.</summary>
        private static float NvPebble(Vector3 p, float scale, float amp)
        {
            float f1 = RwCell(p / Mathf.Max(0.02f, scale));
            return amp * (1f - RwSS(0.1f, 0.5f, f1));
        }

        private static float NvScaleAt(Vector3 radial) => Mathf.Lerp(0.05f, 0.10f, Mathf.Clamp01(radial.y * 0.5f + 0.5f));

        /// <summary>Skin weight for any point along the body axis (the torso chain in front, the tail chain behind).</summary>
        private static BoneWeight NvBodyW(Vector3 p)
        {
            return p.z > -0.75f ? RwChainSkin(RwChainParam(p, NvTorsoJ), NvTorsoBones, -1)
                                : RwChainSkin(RwChainParam(p, NvTailJ), NvTailBones, NvSp0);
        }

        // ==================================================================== torso

        private static readonly Vector3[] NvTorsoCtrl =
        {
            new Vector3(0f, 0.58f, -0.86f), new Vector3(0f, 0.60f, -0.62f), new Vector3(0f, 0.62f, -0.30f), new Vector3(0f, 0.63f, 0.02f),
            new Vector3(0f, 0.64f, 0.30f), new Vector3(0f, 0.66f, 0.44f), new Vector3(0f, 0.68f, 0.54f),
        };
        private static readonly float[] NvTorsoRX = { 0.17f, 0.27f, 0.31f, 0.31f, 0.29f, 0.26f, 0.23f };
        private static readonly float[] NvTorsoRU = { 0.16f, 0.24f, 0.26f, 0.26f, 0.26f, 0.22f, 0.19f };
        private static readonly float[] NvTorsoRD = { 0.16f, 0.22f, 0.25f, 0.25f, 0.23f, 0.19f, 0.16f };

        private static Vector3 NvTorsoRadius(float u)
        {
            float f = u * (NvTorsoCtrl.Length - 1);
            return new Vector3(RwKey(NvTorsoRX, f), RwKey(NvTorsoRU, f), RwKey(NvTorsoRD, f));
        }

        private static NvSurf NvTorso(NvCtx ctx)
        {
            var path = new RwPath(NvTorsoCtrl, 360);
            RwBump bump = (p, u, s, th) =>
            {
                Vector3 radial = new Vector3(Mathf.Cos(th), Mathf.Sin(th), 0f);
                float peb = NvPebble(p, NvScaleAt(radial), 0.011f) * Mathf.Lerp(0.6f, 1f, Mathf.Clamp01(radial.y + 0.5f));
                // Soft vertical folds down the flanks, like an axolotl's.
                float flank = RwSS(0.35f, 0.85f, Mathf.Abs(Mathf.Cos(th))) * RwGauss(p.z, -0.15f, 0.45f);
                float fold = 0.006f * Mathf.Cos(p.z * Mathf.PI * 2f / 0.12f) * flank;
                return peb + fold;
            };
            RwColour colour = (p, radial, u, s, th) => NvSkinColour(p, radial, NvScaleAt(radial));
            RwTube(ctx.Skin, path, Vector3.right, 100, 64, NvTorsoRadius, bump, colour, 0.12f, 0.1f, NvTorsoJ, NvTorsoBones, -1);
            return new NvSurf { Path = path, Side0 = Vector3.right, Radius = NvTorsoRadius, Bump = bump, Joints = NvTorsoJ, Bones = NvTorsoBones, Parent = -1 };
        }

        // ==================================================================== head

        private static readonly Vector3[] NvHeadCtrl =
        {
            new Vector3(0f, 0.69f, 0.36f), new Vector3(0f, 0.71f, 0.52f), new Vector3(0f, 0.71f, 0.68f), new Vector3(0f, 0.70f, 0.84f),
            new Vector3(0f, 0.67f, 0.96f), new Vector3(0f, 0.65f, 1.02f),
        };
        private static readonly float[] NvHeadRX = { 0.25f, 0.31f, 0.33f, 0.31f, 0.25f, 0.18f };
        private static readonly float[] NvHeadRU = { 0.19f, 0.21f, 0.21f, 0.19f, 0.15f, 0.10f };
        private static readonly float[] NvHeadRD = { 0.15f, 0.14f, 0.12f, 0.10f, 0.08f, 0.07f };

        private static Vector3 NvHeadRadius(float u)
        {
            float f = u * (NvHeadCtrl.Length - 1);
            return new Vector3(RwKey(NvHeadRX, f), RwKey(NvHeadRU, f), RwKey(NvHeadRD, f));
        }

        private static NvSurf NvHeadParts(NvCtx ctx)
        {
            var headW = RwW(NvHeadB);
            var jawW = RwW(NvJawB);
            var path = new RwPath(NvHeadCtrl, 240);

            // Nostrils: two small dark dots near the front of the snout.
            var nost = new Vector3[2];
            for (int side = 0; side < 2; side++)
            {
                RwTubeAt(path, Vector3.right, NvHeadRadius, 0.955f, Mathf.PI * 0.5f + (side == 0 ? 0.45f : -0.45f), out Vector3 np, out Vector3 nr, out Vector3 nt, out float nu);
                nost[side] = np;
            }

            RwBump bump = (p, u, s, th) => NvPebble(p, 0.045f, 0.005f);
            RwColour colour = (p, radial, u, s, th) =>
            {
                Color c = NvSkinColour(p, radial, 0.045f);
                // A wide, gentle smile: a soft darker line round the snout, its corners curling up at the back.
                float sn = Mathf.Sin(th);
                float front = RwSS(0.56f, 0.66f, p.z);
                float centre = -0.50f + 0.22f * (1f - RwSS(0.62f, 0.80f, p.z));
                c = Color.Lerp(c, NvLip, RwGauss(sn, centre, 0.07f) * front * 0.85f);
                for (int i = 0; i < 2; i++)
                    c = Color.Lerp(c, NvSeam * 0.6f, (1f - RwSS(0.008f, 0.016f, (p - nost[i]).magnitude)) * 0.9f);
                c.a = 1f;
                return c;
            };
            RwTube(ctx.Skin, path, Vector3.right, 48, 56, NvHeadRadius, bump, colour, 0f, 0.12f, NvTorsoJ, NvTorsoBones, -1);

            // ---- Eyes: small, soft cyan, high on the sides of the head, each in a slightly deeper socket.
            for (int side = 0; side < 2; side++)
            {
                float sx = side == 0 ? -1f : 1f;
                float th = sx > 0f ? 0.62f : Mathf.PI - 0.62f;
                RwTubeAt(path, Vector3.right, NvHeadRadius, 0.60f, th, out Vector3 p, out Vector3 radial, out Vector3 t, out float u);
                Vector3 a = (radial + Vector3.forward * 0.5f + Vector3.up * 0.1f).normalized;
                Vector3 h = Vector3.Cross(Vector3.up, a);
                if (h.sqrMagnitude < 1e-4f) h = Vector3.right;
                h.Normalize();
                Vector3 v = Vector3.Cross(a, h).normalized;
                RwBlob(ctx.Skin, p - a * 0.004f, h * 0.056f, v * 0.046f, a * 0.02f, 8, 14, (q, r) => Color.Lerp(NvSeam, NvFrost, 0.25f), headW);
                RwBlob(ctx.Eye, p + a * 0.006f, h * 0.040f, v * 0.032f, a * 0.022f, 8, 14, (q, r) => Color.white, headW);
            }

            // ---- The mouth: a soft blue inside (seen when she talks), then the lower jaw on the Jaw bone.
            RwBlob(ctx.Skin, new Vector3(0f, 0.62f, 0.76f), new Vector3(0.2f, 0f, 0f), new Vector3(0f, 0.03f, 0f), new Vector3(0f, 0f, 0.17f), 6, 12,
                (q, r) => new Color(0.30f, 0.38f, 0.58f), headW);
            var jawCtrl = new[] { new Vector3(0f, 0.585f, 0.56f), new Vector3(0f, 0.585f, 0.70f), new Vector3(0f, 0.59f, 0.84f), new Vector3(0f, 0.60f, 0.95f) };
            float[] jX = { 0.26f, 0.27f, 0.22f, 0.12f }, jU = { 0.05f, 0.05f, 0.04f, 0.03f }, jD = { 0.09f, 0.085f, 0.07f, 0.05f };
            var jawPath = new RwPath(jawCtrl, 120);
            RwRadius jawR = uu => { float f = uu * 3f; return new Vector3(RwKey(jX, f), RwKey(jU, f), RwKey(jD, f)); };
            RwTube(ctx.Skin, jawPath, Vector3.right, 24, 40, jawR, (p, uu, s, th) => NvPebble(p, 0.04f, 0.004f), (p, radial, uu, s, th) =>
            {
                Color c = NvSkinColour(p, radial, 0.04f);
                c = Color.Lerp(c, new Color(0.34f, 0.44f, 0.62f), RwSS(0.55f, 0.85f, Mathf.Sin(th))); // inside the mouth
                c.a = 1f;
                return c;
            }, 0.04f, 0.06f, null, new[] { NvJawB }, -1);

            // ---- Short, blunt icicles hanging from her chin.
            for (int i = 0; i < 5; i++)
            {
                float x = Mathf.Lerp(-0.12f, 0.12f, i / 4f);
                float s = Mathf.Lerp(0.35f, 0.75f, 1f - Mathf.Abs(x) / 0.12f) + ctx.R(-0.05f, 0.05f);
                RwTubeAt(jawPath, Vector3.right, jawR, s, -Mathf.PI * 0.5f + x / 0.22f, out Vector3 p, out Vector3 radial, out Vector3 t, out float u);
                NvIcicle(ctx, p + Vector3.up * 0.012f, ctx.R(0.045f, 0.085f), ctx.R(0.014f, 0.018f), null, new[] { NvJawB }, -1);
            }
            return new NvSurf { Path = path, Side0 = Vector3.right, Radius = NvHeadRadius, Bump = bump, Joints = NvTorsoJ, Bones = NvTorsoBones, Parent = -1 };
        }

        // ==================================================================== gills

        /// <summary>One feathery frond gill: a tapered stalk with two rows of soft filaments, rigid on its gill bone.</summary>
        private static void NvGill(NvCtx ctx, int side, int k)
        {
            float sx = side == 0 ? -1f : 1f;
            NvGillSpec(k, sx, out Vector3 bp, out Vector3 dir, out float len);
            int bone = NvGill0 + side * 3 + k;
            var w = RwW(bone);
            // The frond's plane faces out to the side (as near as it can, square to the stalk).
            Vector3 np = Vector3.right * sx - dir * Vector3.Dot(Vector3.right * sx, dir);
            if (np.sqrMagnitude < 1e-4f) np = Vector3.up - dir * Vector3.Dot(Vector3.up, dir);
            np.Normalize();
            Vector3 sd = Vector3.Cross(np, dir).normalized;

            var ctrl = new[] { bp - dir * 0.03f, bp + dir * (len * 0.5f) + Vector3.up * 0.02f, bp + dir * len + Vector3.back * 0.04f };
            var path = new RwPath(ctrl, 80);
            RwRadius rad = u => { float r = Mathf.Lerp(0.032f, 0.012f, u); return new Vector3(r, r * 0.8f, r * 0.8f); };
            RwTube(ctx.Gill, path, np, 12, 10, rad, null, (p, r, u, s, th) => { Color c = Color.Lerp(NvGillBase, NvGillMid, s); c.a = 1f; return c; },
                0f, 0.015f, null, new[] { bone }, -1);

            const int per = 11;
            for (int row = -1; row <= 1; row += 2)
                for (int i = 0; i < per; i++)
                {
                    float s = Mathf.Clamp01(Mathf.Lerp(0.14f, 0.96f, i / (per - 1f)) + ctx.R(-0.015f, 0.015f));
                    path.Eval(s, out Vector3 c, out Vector3 tan, out float uu);
                    Vector3 across = sd - tan * Vector3.Dot(sd, tan);
                    if (across.sqrMagnitude < 1e-6f) across = sd;
                    across.Normalize();
                    Vector3 fdir = (across * row + tan * 0.75f).normalized;
                    float fl = Mathf.Lerp(0.12f, 0.045f, s) * ctx.R(0.85f, 1.1f);
                    Vector3 wv = Vector3.Cross(fdir, np);
                    if (wv.sqrMagnitude < 1e-6f) wv = across;
                    wv.Normalize();
                    Vector3 fc = c + fdir * (fl * 0.45f);
                    Vector3 c0 = c;
                    RwBlob(ctx.Gill, fc, np * 0.009f, wv * 0.022f, fdir * (fl * 0.5f), 4, 6,
                        (q, r) => { Color col = Color.Lerp(NvGillMid, NvGillTip, Mathf.Clamp01(Vector3.Dot(q - c0, fdir) / fl)); col.a = 1f; return col; }, w, 0.55f);
                    ctx.Filaments++;
                }
        }

        // ==================================================================== legs and feet

        private static NvSurf NvLeg(NvCtx ctx, int leg)
        {
            float sx = (leg % 2 == 0) ? -1f : 1f;
            bool front = leg < 2;
            int b = NvLeg0 + leg * 3;
            var bones = new[] { b, b + 1, b + 2 };
            int parent = front ? NvSp0 + 3 : NvSp0;
            Vector3 j0 = NvLegJ(leg, 0), j1 = NvLegJ(leg, 1), j2 = NvLegJ(leg, 2), pad = NvLegJ(leg, 3);
            var ctrl = new[] { j0 + new Vector3(-sx * 0.04f, 0.14f, 0f), j0, j1, j2, pad + Vector3.up * 0.02f };
            var joints = new[] { j0, j1, j2, pad };
            float[] rx = front ? new[] { 0.10f, 0.095f, 0.075f, 0.055f, 0.05f } : new[] { 0.12f, 0.11f, 0.085f, 0.06f, 0.055f };
            var path = new RwPath(ctrl, 160);
            RwRadius radius = u => { float f = u * 4f; float r = RwKey(rx, f); return new Vector3(r, r * 1.05f, r * 1.05f); };
            RwBump bump = (p, u, s, th) => NvPebble(p, 0.045f, 0.006f);
            RwColour colour = (p, radial, u, s, th) => NvSkinColour(p, radial, 0.045f);
            RwTube(ctx.Skin, path, Vector3.right, 28, 18, radius, bump, colour, 0f, 0.04f, joints, bones, parent);

            // ---- The foot: a flat palm, webbing between the toes, splayed toes with short blunt claws.
            var footW = RwW(b + 2);
            Vector3 f0 = Quaternion.Euler(0f, sx * (front ? 15f : 30f), 0f) * Vector3.forward;
            Vector3 sideV = Vector3.Cross(Vector3.up, f0).normalized;
            RwBlob(ctx.Skin, pad, sideV * 0.075f, Vector3.up * 0.03f, f0 * 0.07f, 10, 14, (q, r) => NvSkinColour(q, r, 0.035f), footW);
            RwBlob(ctx.Skin, pad + f0 * 0.07f + Vector3.down * 0.006f, sideV * 0.11f, Vector3.up * 0.008f, f0 * 0.07f, 6, 12,
                (q, r) => new Color(0.86f, 0.94f, 1f), footW);
            int toes = front ? 4 : 5;
            for (int i = 0; i < toes; i++)
            {
                float a = Mathf.Lerp(-45f, 45f, i / (toes - 1f));
                Vector3 td = Quaternion.AngleAxis(a, Vector3.up) * f0;
                float tl = (front ? 0.12f : 0.13f) * (1f - 0.18f * Mathf.Abs(a) / 45f);
                Vector3 t0 = pad + td * 0.04f, t1 = pad + td * (0.04f + tl * 0.6f) + Vector3.down * 0.004f, t2 = pad + td * (0.04f + tl);
                t2.y = 0.014f;
                var toePath = new RwPath(new[] { t0, t1, t2 }, 40);
                RwRadius toeR = u => { float r = Mathf.Lerp(0.02f, 0.013f, u); return new Vector3(r, r * 0.8f, r * 0.8f); };
                RwTube(ctx.Skin, toePath, Vector3.up, 10, 8, toeR, null, (p, r, u, s, th) => NvSkinColour(p, r, 0.03f), 0f, 0.008f, null, new[] { b + 2 }, -1);
                // A short, blunt, rounded claw (never a needle).
                var clawPath = new RwPath(new[] { t2 - td * 0.004f, t2 + td * 0.016f + Vector3.down * 0.004f, t2 + td * 0.028f + Vector3.down * 0.01f }, 24);
                RwRadius clawR = u => { float r = Mathf.Lerp(0.012f, 0.0065f, u); return new Vector3(r, r, r); };
                RwTube(ctx.Skin, clawPath, Vector3.up, 4, 8, clawR, null, (p, r, u, s, th) => NvClaw, 0f, 0.006f, null, new[] { b + 2 }, -1);
            }
            return new NvSurf { Path = path, Side0 = Vector3.right, Radius = radius, Bump = bump, Joints = joints, Bones = bones, Parent = parent };
        }

        // ==================================================================== tail

        private static readonly float[] NvTailRX = { 0.19f, 0.17f, 0.14f, 0.11f, 0.085f, 0.06f, 0.04f, 0.02f };
        private static readonly float[] NvTailRY = { 0.21f, 0.20f, 0.17f, 0.14f, 0.11f, 0.08f, 0.055f, 0.03f };

        private static NvSurf NvTail(NvCtx ctx)
        {
            var ctrl = new Vector3[NvTailJ.Length + 1];
            ctrl[0] = new Vector3(0f, 0.60f, -0.78f); // starts inside the rump
            for (int i = 0; i < NvTailJ.Length; i++) ctrl[i + 1] = NvTailJ[i];
            var path = new RwPath(ctrl, 300);
            float last = ctrl.Length - 1f;
            // Laterally flattened, like an axolotl's tail ("up" is +y: the path runs backwards, so side0 is -x).
            RwRadius radius = u => { float f = u * last; return new Vector3(RwKey(NvTailRX, f), RwKey(NvTailRY, f), RwKey(NvTailRY, f)); };
            RwBump bump = (p, u, s, th) => NvPebble(p, Mathf.Lerp(0.07f, 0.04f, s), 0.009f * (1f - 0.6f * s));
            RwColour colour = (p, radial, u, s, th) => NvSkinColour(p, radial, Mathf.Lerp(0.07f, 0.04f, s));
            RwTube(ctx.Skin, path, Vector3.left, 80, 32, radius, bump, colour, 0f, 0.08f, NvTailJ, NvTailBones, NvSp0);
            return new NvSurf { Path = path, Side0 = Vector3.left, Radius = radius, Bump = bump, Joints = NvTailJ, Bones = NvTailBones, Parent = NvSp0 };
        }

        // ==================================================================== fins and icicles

        /// <summary>The body's top and bottom (y) along z, from the torso and tail tubes.</summary>
        private sealed class NvProfile
        {
            private readonly List<Vector3> _torso = new List<Vector3>(), _tail = new List<Vector3>();
            public float TipY;

            public NvProfile(NvSurf torso, NvSurf tail)
            {
                Sample(torso, _torso);
                Sample(tail, _tail);
                TipY = NvTailJ[NvTailJ.Length - 1].y;
            }

            private static void Sample(NvSurf s, List<Vector3> into)
            {
                for (int i = 0; i <= 200; i++)
                {
                    s.Path.Eval(i / 200f, out Vector3 c, out Vector3 t, out float u);
                    Vector3 r = s.Radius(u);
                    into.Add(new Vector3(c.z, c.y + r.y, c.y - r.z));
                }
            }

            private static bool Look(List<Vector3> l, float z, out float top, out float bot)
            {
                for (int i = 0; i + 1 < l.Count; i++)
                {
                    float za = l[i].x, zb = l[i + 1].x;
                    float lo = Mathf.Min(za, zb), hi = Mathf.Max(za, zb);
                    if (z < lo || z > hi) continue;
                    float x = hi - lo > 1e-6f ? (z - za) / (zb - za) : 0f;
                    top = Mathf.Lerp(l[i].y, l[i + 1].y, x);
                    bot = Mathf.Lerp(l[i].z, l[i + 1].z, x);
                    return true;
                }
                top = bot = 0f;
                return false;
            }

            public void At(float z, out float top, out float bot)
            {
                bool a = Look(_torso, z, out float ta, out float ba);
                bool b = Look(_tail, z, out float tb, out float bb);
                if (a && b) { top = Mathf.Max(ta, tb); bot = Mathf.Min(ba, bb); }
                else if (a) { top = ta; bot = ba; }
                else if (b) { top = tb; bot = bb; }
                else
                {
                    var end = z < 0f ? _tail[_tail.Count - 1] : _torso[_torso.Count - 1];
                    top = end.y;
                    bot = end.z;
                }
            }
        }

        /// <summary>Rounded, scalloped fin edge: smooth lobes, never points.</summary>
        private static float NvScallop(float z, float h)
        {
            float sc = Mathf.Abs(Mathf.Sin(Mathf.PI * z / 0.13f));
            return h * (0.74f + 0.26f * Mathf.Sqrt(sc));
        }

        private static float NvDorsalH(float z)
        {
            float h;
            if (z > 0.30f) h = Mathf.Lerp(0.07f, 0f, RwSS(0.30f, 0.52f, z));
            else if (z > -0.60f) h = Mathf.Lerp(0.09f, 0.07f, RwSS(-0.60f, 0.30f, z));
            else if (z > -1.40f) h = Mathf.Lerp(0.17f, 0.09f, RwSS(-1.40f, -0.60f, z));
            else h = Mathf.Lerp(0.14f, 0.17f, RwSS(-2.0f, -1.40f, z));
            if (z < -2.0f) { float q = (-2.0f - z) / 0.13f; h *= Mathf.Sqrt(Mathf.Max(0f, 1f - q * q)); }
            return NvScallop(z, h);
        }

        private static float NvVentralH(float z)
        {
            float h = 0.11f * (1f - RwSS(-1.35f, -1.0f, z));
            if (z < -2.0f) { float q = (-2.0f - z) / 0.13f; h *= Mathf.Sqrt(Mathf.Max(0f, 1f - q * q)); }
            return NvScallop(z + 0.05f, h);
        }

        private static void NvFins(NvCtx ctx, NvSurf torso, NvSurf tail)
        {
            var prof = new NvProfile(torso, tail);
            NvFinSheet(ctx, prof, 0.52f, -2.13f, 200, 4, true);
            NvFinSheet(ctx, prof, -1.0f, -2.13f, 90, 4, false);
        }

        /// <summary>A thin translucent sheet in the body's midline, from z0 back to z1, along the back (or belly).</summary>
        private static void NvFinSheet(NvCtx ctx, NvProfile prof, float z0, float z1, int cols, int rows, bool dorsal)
        {
            var sk = ctx.Ice;
            var b = sk.Geo;
            sk.Pin(RwW(NvSp0));
            int v0 = b.V.Count;
            float dirY = dorsal ? 1f : -1f;
            for (int i = 0; i <= cols; i++)
            {
                float z = Mathf.Lerp(z0, z1, i / (float)cols);
                prof.At(Mathf.Max(z, -1.99f), out float top, out float bot);
                float edge = dorsal ? top - 0.03f : bot + 0.03f;
                float tipT = RwSS(-2.05f, -1.92f, z); // the tail tip: both fins meet round its end
                float baseY = Mathf.Lerp(prof.TipY, edge, tipT);
                float h = dorsal ? NvDorsalH(z) : NvVentralH(z);
                var w = NvBodyW(new Vector3(0f, baseY, z));
                for (int j = 0; j <= rows; j++)
                {
                    float t = j / (float)rows;
                    Vector3 p = new Vector3(0f, baseY + dirY * (h + 0.03f) * t, z - 0.05f * t * t);
                    b.Add(p, Vector3.right, Color.white);
                    sk.W.Add(w);
                }
            }
            int row = rows + 1;
            for (int i = 0; i < cols; i++)
                for (int j = 0; j < rows; j++)
                {
                    int A = v0 + i * row + j, Bv = A + row, C = A + 1, D = Bv + 1;
                    b.Tri(A, C, Bv);
                    b.Tri(Bv, C, D);
                }
        }

        private static void NvIcicles(NvCtx ctx, NvSurf torso)
        {
            // Short, blunt icicles under her belly.
            for (int i = 0; i < 8; i++)
            {
                float s = Mathf.Lerp(0.28f, 0.74f, i / 7f) + ctx.R(-0.02f, 0.02f);
                float th = -Mathf.PI * 0.5f + ctx.R(-0.5f, 0.5f);
                RwTubeAt(torso.Path, torso.Side0, torso.Radius, s, th, out Vector3 p, out Vector3 radial, out Vector3 t, out float u);
                NvIcicle(ctx, p + Vector3.up * 0.015f, ctx.R(0.06f, 0.11f), ctx.R(0.017f, 0.022f), NvTorsoJ, NvTorsoBones, -1);
            }
        }

        /// <summary>A short, blunt icicle hanging from top (a rounded tip, not a needle).</summary>
        private static void NvIcicle(NvCtx ctx, Vector3 top, float len, float r0, Vector3[] joints, int[] bones, int parent)
        {
            var path = new RwPath(new[] { top, top + new Vector3(0.002f, -len * 0.5f, 0.003f), top + new Vector3(0f, -len, 0.006f) }, 30);
            RwRadius rad = u => { float r = Mathf.Lerp(r0, r0 * 0.45f, u); return new Vector3(r, r, r); };
            RwTube(ctx.Ice, path, Vector3.right, 7, 8, rad, null, (p, r, u, s, th) => Color.white, 0f, r0 * 0.6f, joints, bones, parent);
            ctx.Icicles++;
        }

        // ==================================================================== glow veins

        private static void NvVeins(NvCtx ctx, NvSurf surf, int count, float sMin, float sMax, float thMin, float thMax, float width, int steps)
        {
            for (int i = 0; i < count; i++)
            {
                float s = ctx.R(sMin, sMax), th = ctx.R(thMin, thMax);
                float ang = ctx.R(0f, Mathf.PI * 2f);
                NvVeinWalk(ctx, surf, s, th, ang, Mathf.Max(4, steps + Mathf.RoundToInt(ctx.R(-3f, 3f))), width, sMin, sMax, 1);
            }
        }

        /// <summary>A wandering crack over a tube's surface (random walk in arc length and angle), branching now and then.</summary>
        private static void NvVeinWalk(NvCtx ctx, NvSurf surf, float s, float th, float ang, int steps, float width, float sMin, float sMax, int depth)
        {
            var pts = new List<Vector3>();
            var nrm = new List<Vector3>();
            var ws = new List<BoneWeight>();
            const float step = 0.035f;
            for (int k = 0; k <= steps; k++)
            {
                surf.At(s, th, out Vector3 p, out Vector3 n, out BoneWeight w, out float rr);
                pts.Add(p + n * 0.012f);
                nrm.Add(n);
                ws.Add(w);
                s += step * Mathf.Cos(ang) / surf.Path.Length;
                th += step * Mathf.Sin(ang) / Mathf.Max(0.02f, rr);
                ang += ctx.R(-0.45f, 0.45f);
                if (s < sMin || s > sMax) break;
                if (depth > 0 && k > 2 && ctx.R(0f, 1f) < 0.1f)
                    NvVeinWalk(ctx, surf, s, th, ang + (ctx.R(0f, 1f) < 0.5f ? 0.9f : -0.9f), steps / 2, width * 0.7f, sMin, sMax, depth - 1);
            }
            NvRibbon(ctx, pts, nrm, ws, width);
        }

        private static void NvRibbon(NvCtx ctx, List<Vector3> pts, List<Vector3> nrm, List<BoneWeight> ws, float width)
        {
            int n = pts.Count;
            if (n < 3) return;
            var sk = ctx.Glow;
            var b = sk.Geo;
            sk.Pin(RwW(NvSp0));
            int v0 = b.V.Count;
            for (int i = 0; i < n; i++)
            {
                Vector3 tng = pts[Mathf.Min(i + 1, n - 1)] - pts[Mathf.Max(i - 1, 0)];
                Vector3 side = Vector3.Cross(nrm[i], tng);
                if (side.sqrMagnitude < 1e-10f) side = Vector3.Cross(nrm[i], Vector3.up);
                if (side.sqrMagnitude < 1e-10f) side = Vector3.right;
                side.Normalize();
                float t = i / (n - 1f);
                float taper = Mathf.Sqrt(Mathf.Clamp01(Mathf.Sin(t * Mathf.PI))) * 0.8f + 0.2f;
                float hw = width * 0.5f * taper;
                Color c = NvVein * (0.45f + 0.55f * taper);
                c.a = 1f;
                b.Add(pts[i] - side * hw, nrm[i], c);
                sk.W.Add(ws[i]);
                b.Add(pts[i] + side * hw, nrm[i], c);
                sk.W.Add(ws[i]);
            }
            for (int i = 0; i + 1 < n; i++)
            {
                int l0 = v0 + i * 2, r0 = l0 + 1, l1 = l0 + 2, r1 = l0 + 3;
                b.Tri(l0, l1, r0);
                b.Tri(r0, l1, r1);
            }
            ctx.Veins++;
        }
    }
}

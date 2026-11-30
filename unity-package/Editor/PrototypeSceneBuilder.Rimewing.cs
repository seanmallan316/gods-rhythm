using System.Collections.Generic;
using GodsRhythm.Game;
using UnityEditor;
using UnityEngine;
using B = GodsRhythm.EditorTools.ProceduralMeshes.Builder;

namespace GodsRhythm.EditorTools
{
    /// <summary>
    /// The Rimewing (docs/concept-art/characters/rimewing_snow_leopard_griffin.png; the sheet's "Snowber Eagle"
    /// label is not its name): a snow-leopard griffin that keeps the Frostcrown peak. A big cat ~4.3 m from rump
    /// to beak and 2.2 m at the shoulder, with an 11 m wingspan: cream fur with black rosettes (vertex colour
    /// from cellular noise rings), a thick soft ruff of fur locks at the chest and neck, fluffy cheeks and legs,
    /// heavy paws with short, blunt dark claws, a long thick spotted tail ending in dark-banded feathers, an
    /// eagle's hooked slate beak on a leopard's face, small icy-blue eyes, and huge wings whose feathers run from
    /// white spotted coverts to steel blue and near-black tips.
    ///
    /// Rig (identity rest rotations, axes as the root: +z forward, +y up): Rig > Hips > Spine1 > Spine2 > Chest
    /// > Neck1 > Neck2 > Head > Jaw; legs (upper, lower, paw) on the Chest (front) and Hips (hind); Tail1..6 on
    /// the Hips; wings (shoulder > elbow > wrist, with Primaries on the wrist and Secondaries on the elbow as
    /// the feather-fan bones) on the Chest. Two SkinnedMeshRenderers: "Body" (fur, beak/claws/pupils, eyes;
    /// casts shadows) and "Feathers" (no shadows). No colliders. Animated by <see cref="Rimewing"/>.
    /// Runs after BuildSnowWorld (uses its layout and terrain height).
    /// </summary>
    public static partial class PrototypeSceneBuilder
    {
        /// <summary>The Rimewing, the snow-leopard griffin of the Frostcrown Isles.</summary>
        static partial void BuildRimewing(IslandGenerator gen, Transform island, Mats m, GameObject systems);

        private const string RwRootName = "The Rimewing (NPC)"; // "NPC": lit as a character by BuildLighting

        // Bone indices.
        private const int RwHips = 0, RwSpine1 = 1, RwSpine2 = 2, RwChest = 3, RwNeck1 = 4, RwNeck2 = 5, RwHead = 6, RwJaw = 7;
        private const int RwLeg0 = 8;   // + leg * 3 + (0 upper, 1 lower, 2 paw); legs FL, FR, HL, HR
        private const int RwTail0 = 20; // six tail bones
        private const int RwWing0 = 26; // + side * 5 + (0 shoulder, 1 elbow, 2 wrist, 3 primaries, 4 secondaries); left, right
        private const int RwBoneCount = 36;

        // Rest joints (root-local metres, root on the ground under the body).
        private static readonly Vector3 RwH = new Vector3(0f, 1.62f, -1.05f);
        private static readonly Vector3 RwS1 = new Vector3(0f, 1.66f, -0.45f);
        private static readonly Vector3 RwS2 = new Vector3(0f, 1.69f, 0.12f);
        private static readonly Vector3 RwC = new Vector3(0f, 1.70f, 0.62f);
        private static readonly Vector3 RwN1 = new Vector3(0f, 1.90f, 1.02f);
        private static readonly Vector3 RwN2 = new Vector3(0f, 2.14f, 1.34f);
        private static readonly Vector3 RwHd = new Vector3(0f, 2.34f, 1.62f);
        private static readonly Vector3 RwJawOff = new Vector3(0f, -0.10f, 0.20f);
        private static readonly Vector3[] RwTailJ =
        {
            new Vector3(0f, 1.62f, -1.58f), new Vector3(0f, 1.50f, -2.00f), new Vector3(0f, 1.36f, -2.42f),
            new Vector3(0f, 1.21f, -2.84f), new Vector3(0f, 1.06f, -3.25f), new Vector3(0f, 0.93f, -3.64f),
            new Vector3(0f, 0.83f, -4.00f),
        };

        private static Vector3 RwFS(float sx) => new Vector3(sx * 0.34f, 1.44f, 0.66f);
        private static Vector3 RwFE(float sx) => new Vector3(sx * 0.37f, 0.86f, 0.50f);
        private static Vector3 RwFW(float sx) => new Vector3(sx * 0.37f, 0.26f, 0.60f);
        private static Vector3 RwFPad(float sx) => new Vector3(sx * 0.37f, 0f, 0.76f);
        private static Vector3 RwHH(float sx) => new Vector3(sx * 0.32f, 1.46f, -1.10f);
        private static Vector3 RwHK(float sx) => new Vector3(sx * 0.35f, 0.98f, -0.80f);
        private static Vector3 RwHO(float sx) => new Vector3(sx * 0.35f, 0.48f, -1.22f);
        private static Vector3 RwHPad(float sx) => new Vector3(sx * 0.35f, 0f, -1.02f);
        private static Vector3 RwWS(float sx) => new Vector3(sx * 0.40f, 2.02f, 0.52f);
        private static Vector3 RwWE(float sx) => new Vector3(sx * 1.72f, 2.10f, 0.28f);
        private static Vector3 RwWW(float sx) => new Vector3(sx * 3.30f, 2.16f, 0.40f);
        private static Vector3 RwWT(float sx) => new Vector3(sx * 4.35f, 2.13f, 0.15f);

        // Fur palette.
        private static readonly Color RwCream = new Color(0.94f, 0.92f, 0.87f);
        private static readonly Color RwCreamBack = new Color(0.84f, 0.84f, 0.86f);
        private static readonly Color RwBelly = new Color(0.98f, 0.97f, 0.95f);
        private static readonly Color RwSpot = new Color(0.11f, 0.11f, 0.13f);
        private static readonly Color RwSpotCentre = new Color(0.66f, 0.65f, 0.64f);
        private static readonly Color RwSlate = new Color(0.20f, 0.22f, 0.27f);

        private sealed class RwKit
        {
            public Material Fur, Dark, Eye, Feather;
        }

        /// <summary>Geometry for one submesh plus a bone weight per vertex.</summary>
        private sealed class RwSkin
        {
            public readonly B Geo = new B();
            public readonly List<BoneWeight> W = new List<BoneWeight>();

            /// <summary>Gives every vertex added since the last call this weight (a rigid part).</summary>
            public void Pin(BoneWeight w)
            {
                while (W.Count < Geo.V.Count) W.Add(w);
            }
        }

        private sealed class RwCtx
        {
            public RwKit Kit;
            public System.Random Rng;
            public readonly RwSkin Fur = new RwSkin(), Dark = new RwSkin(), Eye = new RwSkin(), Feather = new RwSkin();
            public int Tris, Feathers, Locks;
            public float R(float a, float b) => a + (b - a) * (float)Rng.NextDouble();
        }

        /// <summary>An arc-length parametrised uniform Catmull-Rom path.</summary>
        private sealed class RwPath
        {
            public readonly Vector3[] P;
            public readonly float[] L;
            public readonly float Length;
            private readonly int _n;

            public RwPath(Vector3[] ctrl, int samples = 320)
            {
                _n = Mathf.Max(2, samples);
                P = new Vector3[_n];
                L = new float[_n];
                for (int i = 0; i < _n; i++) P[i] = RwSpline(ctrl, i / (_n - 1f));
                for (int i = 1; i < _n; i++) L[i] = L[i - 1] + Vector3.Distance(P[i], P[i - 1]);
                Length = Mathf.Max(1e-4f, L[_n - 1]);
            }

            /// <summary>Point and tangent at arc fraction s, and the spline parameter u (0..1) there.</summary>
            public void Eval(float s, out Vector3 p, out Vector3 t, out float u)
            {
                float target = Mathf.Clamp01(s) * Length;
                int lo = 0, hi = _n - 1;
                while (hi - lo > 1)
                {
                    int mid = (lo + hi) / 2;
                    if (L[mid] < target) lo = mid; else hi = mid;
                }
                float seg = L[hi] - L[lo];
                float x = seg > 1e-7f ? Mathf.Clamp01((target - L[lo]) / seg) : 0f;
                p = Vector3.Lerp(P[lo], P[hi], x);
                Vector3 d = P[hi] - P[lo];
                t = d.sqrMagnitude > 1e-12f ? d.normalized : Vector3.forward;
                u = (lo + x) / (_n - 1f);
            }
        }

        /// <summary>Cross-section radii (x = side, y = towards the tube's "up", z = the other way) at spline parameter u.</summary>
        private delegate Vector3 RwRadius(float u);
        /// <summary>Outward displacement (m) of a tube point (rest position before it, spline u, arc s, angle).</summary>
        private delegate float RwBump(Vector3 p, float u, float s, float th);
        private delegate Color RwColour(Vector3 p, Vector3 radial, float u, float s, float th);

        // ==================================================================== entry

        static partial void BuildRimewing(IslandGenerator gen, Transform island, Mats m, GameObject systems)
        {
            if (GameObject.Find("Frostcrown Isles") == null)
            {
                Debug.LogWarning("[God's Rhythm] Rimewing: no Frostcrown Isles in the scene, skipped.");
                return;
            }
            try
            {
                RwBuild();
            }
            catch (System.Exception ex)
            {
                var half = GameObject.Find(RwRootName);
                if (half != null) Object.DestroyImmediate(half);
                Debug.LogError("[God's Rhythm] Rimewing: build failed, the rest of the scene is unaffected. " + ex);
            }
        }

        private static void RwBuild()
        {
            var ctx = new RwCtx { Rng = new System.Random(4471), Kit = RwMaterials() };

            // Built at the origin (rest pose, root-local = world), then moved to the peak.
            var root = new GameObject(RwRootName).transform;
            root.position = Vector3.zero;
            root.rotation = Quaternion.identity;
            var rig = new GameObject("Rig").transform;
            rig.SetParent(root, false);
            var bones = RwSkeleton(rig);

            RwTorso(ctx);
            RwHeadParts(ctx);
            for (int leg = 0; leg < 4; leg++) RwLeg(ctx, leg);
            RwTail(ctx);
            for (int side = 0; side < 2; side++) RwWing(ctx, side);

            var body = RwSkinned(ctx, "Body", root, bones, new[] { ctx.Fur, ctx.Dark, ctx.Eye }, new[] { ctx.Kit.Fur, ctx.Kit.Dark, ctx.Kit.Eye }, true);
            var feathers = RwSkinned(ctx, "Feathers", root, bones, new[] { ctx.Feather }, new[] { ctx.Kit.Feather }, false);

            // ---- Behaviour
            var rw = root.gameObject.AddComponent<Rimewing>();
            rw.hips = bones[RwHips];
            rw.spine1 = bones[RwSpine1];
            rw.spine2 = bones[RwSpine2];
            rw.chest = bones[RwChest];
            rw.neck1 = bones[RwNeck1];
            rw.neck2 = bones[RwNeck2];
            rw.head = bones[RwHead];
            rw.jaw = bones[RwJaw];
            rw.legUpper = new Transform[4];
            rw.legLower = new Transform[4];
            rw.legPaw = new Transform[4];
            rw.padOffset = new Vector3[4];
            rw.padRest = new Vector3[4];
            for (int leg = 0; leg < 4; leg++)
            {
                rw.legUpper[leg] = bones[RwLeg0 + leg * 3];
                rw.legLower[leg] = bones[RwLeg0 + leg * 3 + 1];
                rw.legPaw[leg] = bones[RwLeg0 + leg * 3 + 2];
                float sx = (leg % 2 == 0) ? -1f : 1f;
                Vector3 pad = leg < 2 ? RwFPad(sx) : RwHPad(sx);
                rw.padRest[leg] = pad;
                rw.padOffset[leg] = pad - rw.legPaw[leg].position; // rest rotations are identity
            }
            rw.tail = new Transform[6];
            for (int i = 0; i < 6; i++) rw.tail[i] = bones[RwTail0 + i];
            rw.wingShoulder = new Transform[2];
            rw.wingElbow = new Transform[2];
            rw.wingWrist = new Transform[2];
            rw.wingPrimaries = new Transform[2];
            rw.wingSecondaries = new Transform[2];
            for (int side = 0; side < 2; side++)
            {
                int b = RwWing0 + side * 5;
                rw.wingShoulder[side] = bones[b];
                rw.wingElbow[side] = bones[b + 1];
                rw.wingWrist[side] = bones[b + 2];
                rw.wingPrimaries[side] = bones[b + 3];
                rw.wingSecondaries[side] = bones[b + 4];
            }
            rw.centreHeight = 1.66f;

            // ---- Places: the perch on the Frostcrown, landing hints by the shrine, the village and the lake.
            Vector2 top = SnowPeakA;
            float bestScore = float.MinValue;
            for (float dx = -14f; dx <= 14f; dx += 1f)
                for (float dz = -14f; dz <= 14f; dz += 1f)
                {
                    float x = SnowPeakA.x + dx, z = SnowPeakA.y + dz;
                    float score = SnowH(x, z) - 25f * (1f - SnowNormal(x, z).y);
                    if (score > bestScore) { bestScore = score; top = new Vector2(x, z); }
                }
            Vector3 perch = SnowCentre + new Vector3(top.x, SnowH(top.x, top.y), top.y);
            Vector2 toVillage = SnowVillageC - top;
            float perchYaw = Mathf.Atan2(toVillage.x, toVillage.y) * Mathf.Rad2Deg;
            rw.perchPoint = perch;
            rw.perchYaw = perchYaw;

            Vector2 ent = SnowEntranceDir();
            Vector2 perp = new Vector2(-ent.y, ent.x);
            var hints = new List<Vector3>
            {
                RwFlatSpot(SnowShrineC + ent * 25f + perp * 9f),
                RwFlatSpot(SnowShrineC + ent * 24f - perp * 11f),
                RwFlatSpot(SnowShrineC + new Vector2(0f, 25f)),
                RwFlatSpot(SnowVillageC + new Vector2(0f, 31f)),
                RwFlatSpot(SnowVillageC + new Vector2(-31f, 6f)),
                RwFlatSpot(SnowVillageC + new Vector2(31f, 8f)),
                RwFlatSpot(SnowLakeC + new Vector2(SnowLakeR + 9f, -4f)),
            };
            rw.landingHints = hints.ToArray();
            rw.soarCentres = new[]
            {
                perch,
                SnowCentre + new Vector3(0f, Mathf.Max(0f, SnowH(0f, 0f)), 0f),
                SnowCentre + new Vector3(SnowLakeC.x, SnowIceY, SnowLakeC.y),
                SnowCentre + new Vector3(SnowShrineC.x, _snowShrineY, SnowShrineC.y),
                SnowCentre + new Vector3(SnowVillageC.x, _snowVillageY, SnowVillageC.y),
            };

            root.SetPositionAndRotation(perch, Quaternion.Euler(0f, perchYaw, 0f));
            EditorUtility.SetDirty(rw);

            ScRepaint("rimewing", root); // repainted to its concept sheet (StylisedCreatures.cs); left as built on failure
            int vb = body.sharedMesh != null ? body.sharedMesh.vertexCount : 0;
            int vf = feathers.sharedMesh != null ? feathers.sharedMesh.vertexCount : 0;
            Debug.Log($"[God's Rhythm] The Rimewing perches on the Frostcrown at ({perch.x:0}, {perch.y:0.0}, {perch.z:0}), facing {perchYaw:0} deg: " +
                      $"{RwBoneCount} bones, {ctx.Tris} triangles ({vb + vf} vertices), {ctx.Feathers} feathers, {ctx.Locks} fur locks, 2 skinned renderers; " +
                      $"{hints.Count} landing hints (checked by raycast at runtime).");
        }

        /// <summary>The flattest open snow near a point (root-local x/z), as a world position.</summary>
        private static Vector3 RwFlatSpot(Vector2 around)
        {
            Vector2 best = around;
            float bestScore = float.MinValue;
            for (float dx = -10f; dx <= 10f; dx += 2f)
                for (float dz = -10f; dz <= 10f; dz += 2f)
                {
                    var p = new Vector2(around.x + dx, around.y + dz);
                    float h = SnowH(p.x, p.y);
                    if (h < 2f) continue;
                    if (Vector2.Distance(p, SnowVillageC) < SnowVillageR + 2f) continue; // the cabins
                    if (Vector2.Distance(p, SnowShrineC) < SnowShrineR + 6f) continue;  // the shrine walls
                    if (Vector2.Distance(p, SnowLakeC) < SnowLakeR + 3f) continue;      // the ice
                    float score = SnowNormal(p.x, p.y).y - 0.004f * Vector2.Distance(p, around);
                    if (score > bestScore) { bestScore = score; best = p; }
                }
            return SnowCentre + new Vector3(best.x, SnowH(best.x, best.y), best.y);
        }

        // ==================================================================== materials

        private static RwKit RwMaterials()
        {
            var k = new RwKit();
            k.Fur = Mats.Toon("RimewingFur", Color.white, vertexColor: true);
            Mats.SetColor(k.Fur, "_ShadeColor", new Color(0.66f, 0.69f, 0.84f));
            Mats.SetColor(k.Fur, "_OutlineColor", new Color(0.16f, 0.16f, 0.21f));
            Mats.SetFloat(k.Fur, "_OutlineWidth", 0.9f);
            Mats.SetFloat(k.Fur, "_BandSoftness", 0.2f);
            Mats.SetFloat(k.Fur, "_BandThreshold", 0.42f);
            Mats.SetFloat(k.Fur, "_AmbientStrength", 0.36f);
            Mats.SetFloat(k.Fur, "_RimStrength", 0.4f);
            Mats.SetColor(k.Fur, "_RimColor", new Color(0.92f, 0.96f, 1f));
            Mats.SetFloat(k.Fur, "_RimPower", 3f);
            Mats.SetFloat(k.Fur, "_SkyRim", 0.35f);
            Mats.Paint(k.Fur, 0.04f, 0.8f);

            k.Dark = Mats.Toon("RimewingBeakAndClaws", Color.white, vertexColor: true);
            Mats.SetColor(k.Dark, "_ShadeColor", new Color(0.5f, 0.52f, 0.62f));
            Mats.SetColor(k.Dark, "_OutlineColor", new Color(0.05f, 0.05f, 0.07f));
            Mats.SetFloat(k.Dark, "_OutlineWidth", 0.7f);
            Mats.SetFloat(k.Dark, "_BandSoftness", 0.12f);
            Mats.SetColor(k.Dark, "_SpecColor", new Color(0.55f, 0.6f, 0.7f));
            Mats.SetFloat(k.Dark, "_SpecSize", 0.05f);
            Mats.SetFloat(k.Dark, "_RimStrength", 0.3f);

            // Small and only softly self-lit: the player disliked big glowing eyes.
            k.Eye = Mats.Toon("RimewingEye", new Color(0.62f, 0.88f, 1f), vertexColor: false, outline: false);
            Mats.SetColor(k.Eye, "_ShadeColor", new Color(0.42f, 0.66f, 0.9f));
            Mats.SetColor(k.Eye, "_EmissionColor", new Color(0.18f, 0.48f, 0.8f));
            Mats.SetColor(k.Eye, "_SpecColor", Color.white);
            Mats.SetFloat(k.Eye, "_SpecSize", 0.08f);
            Mats.SetFloat(k.Eye, "_SpecSoftness", 0.01f);
            Mats.SetFloat(k.Eye, "_RimStrength", 0.2f);

            // Thin layered feathers: no inverted-hull outline (it would draw every feather edge black far away).
            k.Feather = Mats.Toon("RimewingFeather", Color.white, vertexColor: true, outline: false);
            Mats.SetColor(k.Feather, "_ShadeColor", new Color(0.56f, 0.61f, 0.8f));
            Mats.SetFloat(k.Feather, "_BandSoftness", 0.16f);
            Mats.SetFloat(k.Feather, "_AmbientStrength", 0.38f);
            Mats.SetFloat(k.Feather, "_RimStrength", 0.32f);
            Mats.SetColor(k.Feather, "_RimColor", new Color(0.85f, 0.93f, 1f));
            Mats.SetFloat(k.Feather, "_SkyRim", 0.3f);
            Mats.Paint(k.Feather, 0.03f, 1.4f);
            return k;
        }

        // ==================================================================== skeleton

        private static Transform[] RwSkeleton(Transform rig)
        {
            var bones = new Transform[RwBoneCount];
            Transform Mk(int idx, string name, Transform parent, Vector3 pos)
            {
                var t = new GameObject(name).transform;
                t.SetParent(parent, false);
                t.position = pos;
                t.rotation = Quaternion.identity;
                bones[idx] = t;
                return t;
            }

            var hips = Mk(RwHips, "Hips", rig, RwH);
            var sp1 = Mk(RwSpine1, "Spine1", hips, RwS1);
            var sp2 = Mk(RwSpine2, "Spine2", sp1, RwS2);
            var chest = Mk(RwChest, "Chest", sp2, RwC);
            var n1 = Mk(RwNeck1, "Neck1", chest, RwN1);
            var n2 = Mk(RwNeck2, "Neck2", n1, RwN2);
            var head = Mk(RwHead, "Head", n2, RwHd);
            Mk(RwJaw, "Jaw", head, RwHd + RwJawOff);

            string[] legName = { "FL", "FR", "HL", "HR" };
            for (int leg = 0; leg < 4; leg++)
            {
                float sx = (leg % 2 == 0) ? -1f : 1f;
                bool front = leg < 2;
                int b = RwLeg0 + leg * 3;
                var up = Mk(b, legName[leg] + " Upper", front ? chest : hips, front ? RwFS(sx) : RwHH(sx));
                var lo = Mk(b + 1, legName[leg] + " Lower", up, front ? RwFE(sx) : RwHK(sx));
                Mk(b + 2, legName[leg] + " Paw", lo, front ? RwFW(sx) : RwHO(sx));
            }

            Transform parentT = hips;
            for (int i = 0; i < 6; i++) parentT = Mk(RwTail0 + i, "Tail" + (i + 1), parentT, RwTailJ[i]);

            for (int side = 0; side < 2; side++)
            {
                float sx = side == 0 ? -1f : 1f;
                string nm = side == 0 ? "L" : "R";
                int b = RwWing0 + side * 5;
                var sh = Mk(b, "Wing " + nm + " Shoulder", chest, RwWS(sx));
                var el = Mk(b + 1, "Wing " + nm + " Elbow", sh, RwWE(sx));
                var wr = Mk(b + 2, "Wing " + nm + " Wrist", el, RwWW(sx));
                Mk(b + 3, "Wing " + nm + " Primaries", wr, RwWW(sx));
                Mk(b + 4, "Wing " + nm + " Secondaries", el, RwWE(sx));
            }
            return bones;
        }

        // ==================================================================== skinned output

        private static SkinnedMeshRenderer RwSkinned(RwCtx ctx, string name, Transform root, Transform[] bones, RwSkin[] parts, Material[] mats, bool shadows)
        {
            var v = new List<Vector3>();
            var n = new List<Vector3>();
            var c = new List<Color>();
            var w = new List<BoneWeight>();
            var tris = new List<int>[parts.Length];
            for (int k = 0; k < parts.Length; k++)
            {
                var g = parts[k].Geo;
                parts[k].Pin(RwW(RwHips)); // (anything not weighted rides the hips)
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
            var mesh = new Mesh { name = "Rimewing" + name };
            if (v.Count > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(v);
            mesh.SetNormals(n);
            mesh.SetColors(c);
            mesh.subMeshCount = parts.Length;
            for (int k = 0; k < parts.Length; k++) mesh.SetTriangles(tris[k], k);
            mesh.boneWeights = w.ToArray();
            mesh.RecalculateBounds();
            SmoothNormalsWelded(mesh, 60f); // closes the tube seams and caps

            var go = new GameObject(name);
            go.transform.SetParent(root, false);
            go.isStatic = false;
            var bind = new Matrix4x4[bones.Length];
            for (int i = 0; i < bones.Length; i++) bind[i] = bones[i].worldToLocalMatrix * go.transform.localToWorldMatrix;
            mesh.bindposes = bind;
            SaveMesh(mesh, mesh.name);

            var smr = go.AddComponent<SkinnedMeshRenderer>();
            smr.sharedMesh = mesh;
            smr.bones = bones;
            smr.rootBone = bones[RwHips];
            smr.sharedMaterials = mats;
            smr.quality = SkinQuality.Bone2;
            smr.updateWhenOffscreen = false;
            // Hips space: room for the spread wings, a raised tail and a reared neck.
            smr.localBounds = new Bounds(new Vector3(0f, 0.2f, 0f), new Vector3(13f, 8f, 11f));
            if (!shadows) smr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return smr;
        }

        // ==================================================================== weights

        private static BoneWeight RwW(int b) => new BoneWeight { boneIndex0 = b, weight0 = 1f };

        /// <summary>Two bones, x = the weight of b (heaviest first).</summary>
        private static BoneWeight RwW2(int a, int b, float x)
        {
            if (a == b || x <= 0.001f) return RwW(a);
            if (x >= 0.999f) return RwW(b);
            return x <= 0.5f
                ? new BoneWeight { boneIndex0 = a, weight0 = 1f - x, boneIndex1 = b, weight1 = x }
                : new BoneWeight { boneIndex0 = b, weight0 = x, boneIndex1 = a, weight1 = 1f - x };
        }

        /// <summary>Where a point projects onto a joint polyline: segment index + fraction (may run a little past the ends).</summary>
        private static float RwChainParam(Vector3 p, Vector3[] j)
        {
            float best = float.MaxValue, u = 0f;
            int last = j.Length - 2;
            for (int i = 0; i <= last; i++)
            {
                Vector3 a = j[i], ab = j[i + 1] - a;
                float l2 = Mathf.Max(1e-8f, ab.sqrMagnitude);
                float t = Vector3.Dot(p - a, ab) / l2;
                float tc = Mathf.Clamp01(t);
                float d = (a + ab * tc - p).sqrMagnitude;
                if (d < best - 1e-9f)
                {
                    best = d;
                    float tt = tc;
                    if (i == 0 && t < 0f) tt = Mathf.Max(t, -0.6f);
                    if (i == last && t > 1f) tt = Mathf.Min(t, 1.5f);
                    u = i + tt;
                }
            }
            return u;
        }

        /// <summary>
        /// Skin weight along a chain: full weight to a bone in the middle of its segment, a smooth 50/50 blend at
        /// each joint; above the first joint it blends into <paramref name="parent"/> (if any).
        /// </summary>
        private static BoneWeight RwChainSkin(float u, int[] bones, int parent)
        {
            int n = bones.Length;
            float v = u - 0.5f;
            int i0 = Mathf.FloorToInt(v);
            float x = v - i0;
            x = x * x * (3f - 2f * x);
            int a = i0 < 0 ? (parent >= 0 ? parent : bones[0]) : bones[Mathf.Min(i0, n - 1)];
            int b = bones[Mathf.Clamp(i0 + 1, 0, n - 1)];
            return RwW2(a, b, x);
        }

        // ==================================================================== geometry helpers

        private static Vector3 RwSpline(Vector3[] p, float t)
        {
            int n = p.Length;
            if (n == 1) return p[0];
            int segs = n - 1;
            float f = Mathf.Clamp01(t) * segs;
            int i = Mathf.Min(Mathf.FloorToInt(f), segs - 1);
            float u = f - i;
            Vector3 p0 = p[Mathf.Max(i - 1, 0)], p1 = p[i], p2 = p[i + 1], p3 = p[Mathf.Min(i + 2, n - 1)];
            float u2 = u * u, u3 = u2 * u;
            return 0.5f * (2f * p1 + (-p0 + p2) * u + (2f * p0 - 5f * p1 + 4f * p2 - p3) * u2 + (-p0 + 3f * p1 - 3f * p2 + p3) * u3);
        }

        private static float RwKey(float[] a, float f)
        {
            int n = a.Length;
            if (f <= 0f) return a[0];
            if (f >= n - 1) return a[n - 1];
            int i = Mathf.FloorToInt(f);
            float x = f - i;
            x = x * x * (3f - 2f * x);
            return Mathf.Lerp(a[i], a[i + 1], x);
        }

        private static float RwSS(float a, float b, float x)
        {
            float t = Mathf.Clamp01((x - a) / Mathf.Max(1e-5f, b - a));
            return t * t * (3f - 2f * t);
        }

        private static float RwGauss(float x, float c, float w)
        {
            float d = (x - c) / Mathf.Max(1e-5f, w);
            return Mathf.Exp(-d * d);
        }

        /// <summary>Area-weighted normals from the triangles added since tStart, for the vertices added since vStart.</summary>
        private static void RwFaceNormals(B b, int vStart, int tStart)
        {
            int n = b.V.Count - vStart;
            if (n <= 0) return;
            var acc = new Vector3[n];
            for (int k = tStart; k + 2 < b.T.Count; k += 3)
            {
                int i0 = b.T[k], i1 = b.T[k + 1], i2 = b.T[k + 2];
                if (i0 < vStart || i1 < vStart || i2 < vStart) continue;
                Vector3 f = Vector3.Cross(b.V[i1] - b.V[i0], b.V[i2] - b.V[i0]);
                acc[i0 - vStart] += f;
                acc[i1 - vStart] += f;
                acc[i2 - vStart] += f;
            }
            for (int i = 0; i < n; i++)
            {
                Vector3 f = acc[i];
                Vector3 old = b.N[vStart + i];
                b.N[vStart + i] = f.sqrMagnitude > 1e-16f ? f.normalized : (old.sqrMagnitude > 1e-8f ? old.normalized : Vector3.up);
            }
        }

        /// <summary>The frame of a tube at arc fraction s: centre, tangent, side and "up" (= tangent x side).</summary>
        private static void RwFrame(RwPath path, Vector3 side0, float s, out Vector3 c, out Vector3 t, out Vector3 side, out Vector3 up, out float u)
        {
            path.Eval(s, out c, out t, out u);
            side = side0 - t * Vector3.Dot(side0, t);
            if (side.sqrMagnitude < 1e-6f) side = Vector3.Cross(t, Vector3.up);
            if (side.sqrMagnitude < 1e-6f) side = Vector3.Cross(t, Vector3.forward);
            side.Normalize();
            up = Vector3.Cross(t, side);
        }

        /// <summary>A point on a tube's (unbumped, uncapped) surface and its outward direction.</summary>
        private static void RwTubeAt(RwPath path, Vector3 side0, RwRadius radius, float s, float th, out Vector3 p, out Vector3 radial, out Vector3 tangent, out float u)
        {
            RwFrame(path, side0, s, out Vector3 c, out tangent, out Vector3 side, out Vector3 up, out u);
            Vector3 r = radius(u);
            float cs = Mathf.Cos(th), sn = Mathf.Sin(th);
            radial = side * cs + up * sn;
            p = c + side * (cs * r.x) + up * (sn * (sn >= 0f ? r.y : r.z));
        }

        /// <summary>
        /// A closed tube along a path with an elliptical cross-section (rounded caps of the given lengths), an
        /// outward bump, vertex colour and per-ring skin weights along a joint chain (or one rigid bone).
        /// </summary>
        private static void RwTube(RwSkin sk, RwPath path, Vector3 side0, int rings, int segs, RwRadius radius, RwBump bump, RwColour colour,
                                   float capStart, float capEnd, Vector3[] joints, int[] bones, int parent)
        {
            var b = sk.Geo;
            sk.Pin(RwW(RwHips));
            int v0 = b.V.Count, t0 = b.T.Count;
            for (int i = 0; i <= rings; i++)
            {
                float s = i / (float)rings;
                RwFrame(path, side0, s, out Vector3 c, out Vector3 t, out Vector3 side, out Vector3 up, out float u);
                float arc = s * path.Length, back = path.Length - arc;
                float k = 1f;
                if (capStart > 0f && arc < capStart) { float q = 1f - arc / capStart; k *= Mathf.Sqrt(Mathf.Max(0f, 1f - q * q)); }
                if (capEnd > 0f && back < capEnd) { float q = 1f - back / capEnd; k *= Mathf.Sqrt(Mathf.Max(0f, 1f - q * q)); }
                Vector3 r = radius(u);
                BoneWeight w = joints != null ? RwChainSkin(RwChainParam(c, joints), bones, parent) : RwW(bones[0]);
                for (int j = 0; j <= segs; j++)
                {
                    float th = j / (float)segs * Mathf.PI * 2f;
                    float cs = Mathf.Cos(th), sn = Mathf.Sin(th);
                    Vector3 radial = side * cs + up * sn;
                    Vector3 p0 = c + (side * (cs * r.x) + up * (sn * (sn >= 0f ? r.y : r.z))) * k;
                    float d = bump != null ? bump(p0, u, s, th) * k : 0f;
                    Vector3 p = p0 + radial * d;
                    b.Add(p, radial, colour(p0, radial, u, s, th));
                    sk.W.Add(w);
                }
            }
            int row = segs + 1;
            for (int i = 0; i < rings; i++)
                for (int j = 0; j < segs; j++)
                {
                    int a = v0 + i * row + j, a1 = a + 1, c2 = a + row, d2 = c2 + 1;
                    // (angle step) x (path step) points outward.
                    b.Tri(a, a1, c2);
                    b.Tri(a1, d2, c2);
                }
            RwFaceNormals(b, v0, t0);
        }

        /// <summary>
        /// An ellipsoid on orthogonal semi-axes (ax, ay, az), optionally tapered towards +az (a soft teardrop),
        /// rigid on one weight.
        /// </summary>
        private static void RwBlob(RwSkin sk, Vector3 c, Vector3 ax, Vector3 ay, Vector3 az, int rings, int segs,
                                   System.Func<Vector3, Vector3, Color> colour, BoneWeight w, float taper = 0f)
        {
            var b = sk.Geo;
            sk.Pin(RwW(RwHips));
            int v0 = b.V.Count, t0 = b.T.Count;
            Vector3 nx = ax.normalized, ny = ay.normalized, nz = az.normalized;
            for (int i = 0; i <= rings; i++)
            {
                float phi = -Mathf.PI * 0.5f + Mathf.PI * i / rings;
                float cp = Mathf.Cos(phi), sp = Mathf.Sin(phi);
                for (int j = 0; j <= segs; j++)
                {
                    float lam = Mathf.PI * 2f * j / segs;
                    var q = new Vector3(cp * Mathf.Cos(lam), sp, cp * Mathf.Sin(lam));
                    float tz = Mathf.Max(0f, q.z);
                    float k = 1f - taper * tz * tz;
                    Vector3 p = c + ax * (q.x * k) + ay * (q.y * k) + az * q.z;
                    Vector3 radial = nx * q.x + ny * q.y + nz * q.z;
                    b.Add(p, radial, colour(p, radial));
                }
            }
            bool flip = Vector3.Dot(Vector3.Cross(ay, az), ax) < 0f;
            int row = segs + 1;
            for (int i = 0; i < rings; i++)
                for (int j = 0; j < segs; j++)
                {
                    int a = v0 + i * row + j, up = a + row, nx1 = a + 1, d = up + 1;
                    if (!flip) { b.Tri(a, up, nx1); b.Tri(up, d, nx1); }
                    else { b.Tri(a, nx1, up); b.Tri(up, nx1, d); }
                }
            sk.Pin(w);
            RwFaceNormals(b, v0, t0);
        }

        /// <summary>A soft fur lock: a teardrop lying on the surface at p (normal n), flowing along flow.</summary>
        private static void RwLock(RwCtx ctx, Vector3 p, Vector3 n, Vector3 flow, float len, float width, float thick, Color col, BoneWeight w)
        {
            n = n.normalized;
            Vector3 f = flow - n * Vector3.Dot(flow, n);
            if (f.sqrMagnitude < 1e-6f) f = Vector3.Cross(n, Vector3.right);
            if (f.sqrMagnitude < 1e-6f) f = Vector3.Cross(n, Vector3.forward);
            f.Normalize();
            Vector3 side = Vector3.Cross(n, f).normalized;
            Vector3 c = p + n * (thick * 0.25f) + f * (len * 0.38f);
            Color tip = Color.Lerp(col, Color.white, 0.12f);
            RwBlob(ctx.Fur, c, side * (width * 0.5f), n * thick, f * (len * 0.5f), 5, 8,
                (q, r) => Color.Lerp(col, tip, Mathf.Clamp01(Vector3.Dot(q - c, f) / (len * 0.5f) * 0.5f + 0.5f)), w, 0.55f);
            ctx.Locks++;
        }

        // ==================================================================== colour

        private static float RwHash(int x, int y, int z, int k)
        {
            unchecked
            {
                uint h = (uint)x * 73856093u ^ (uint)y * 19349663u ^ (uint)z * 83492791u ^ (uint)k * 2654435761u;
                h ^= h >> 13;
                h *= 1274126177u;
                h ^= h >> 16;
                return (h & 0xFFFFFFu) / 16777216f;
            }
        }

        /// <summary>3D cellular noise: distance to the nearest jittered feature point (cells of size 1).</summary>
        private static float RwCell(Vector3 q)
        {
            int cx = Mathf.FloorToInt(q.x), cy = Mathf.FloorToInt(q.y), cz = Mathf.FloorToInt(q.z);
            float d1 = 9f;
            for (int dz = -1; dz <= 1; dz++)
                for (int dy = -1; dy <= 1; dy++)
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        int x = cx + dx, y = cy + dy, z = cz + dz;
                        var fp = new Vector3(x + 0.1f + 0.8f * RwHash(x, y, z, 0), y + 0.1f + 0.8f * RwHash(x, y, z, 1), z + 0.1f + 0.8f * RwHash(x, y, z, 2));
                        float d = (fp - q).magnitude;
                        if (d < d1) d1 = d;
                    }
            return d1;
        }

        /// <summary>
        /// Snow-leopard fur: cream, greyer on the back and white underneath, with black rosettes (open rings broken
        /// into blotches round a grey centre) or solid spots, cells of <paramref name="scale"/> metres.
        /// </summary>
        private static Color RwFurColour(Vector3 p, Vector3 radial, float scale, float rosette, float spotAmt)
        {
            float up = radial.y;
            Color c = Color.Lerp(RwCream, RwCreamBack, Mathf.Clamp01(up) * 0.7f);
            c = Color.Lerp(c, RwBelly, Mathf.Clamp01(-up) * 0.8f);
            float nz = Mathf.PerlinNoise(p.x * 3.1f + 7f, p.z * 3.1f + p.y * 1.7f);
            c *= 0.96f + 0.08f * nz;
            if (spotAmt > 0f)
            {
                Vector3 q = p / Mathf.Max(0.02f, scale);
                float f1 = RwCell(q);
                // Rosettes: a ring broken into blotches, a darker grey centre.
                float ring = RwSS(0.20f, 0.26f, f1) * (1f - RwSS(0.36f, 0.43f, f1));
                float brk = Mathf.PerlinNoise(q.x * 2.3f + 3f, (q.y + q.z) * 2.3f + 11f);
                ring *= RwSS(0.30f, 0.46f, brk);
                float centre = (1f - RwSS(0.15f, 0.22f, f1)) * rosette;
                c = Color.Lerp(c, RwSpotCentre, centre * 0.45f * spotAmt);
                float solid = 1f - RwSS(0.20f, 0.28f, f1);
                float dark = Mathf.Lerp(solid, ring, rosette);
                dark *= spotAmt * Mathf.Lerp(1f, 0.25f, Mathf.Clamp01(-up));
                c = Color.Lerp(c, RwSpot, Mathf.Clamp01(dark));
            }
            c.a = 1f;
            return c;
        }

        // ==================================================================== torso and neck

        private static readonly Vector3[] RwTorsoCtrl =
        {
            new Vector3(0f, 1.58f, -1.74f), new Vector3(0f, 1.62f, -1.30f), new Vector3(0f, 1.64f, -0.80f), new Vector3(0f, 1.66f, -0.25f),
            new Vector3(0f, 1.68f, 0.30f), new Vector3(0f, 1.70f, 0.70f), new Vector3(0f, 1.92f, 1.05f), new Vector3(0f, 2.16f, 1.36f),
            new Vector3(0f, 2.34f, 1.62f), new Vector3(0f, 2.40f, 1.80f),
        };
        private static readonly float[] RwTorsoRX = { 0.38f, 0.50f, 0.46f, 0.42f, 0.47f, 0.50f, 0.40f, 0.29f, 0.24f, 0.20f };
        private static readonly float[] RwTorsoRU = { 0.40f, 0.48f, 0.45f, 0.44f, 0.50f, 0.53f, 0.42f, 0.30f, 0.25f, 0.21f };
        private static readonly float[] RwTorsoRD = { 0.40f, 0.50f, 0.42f, 0.36f, 0.44f, 0.54f, 0.44f, 0.30f, 0.24f, 0.20f };

        private static Vector3 RwTorsoRadius(float u)
        {
            float f = u * (RwTorsoCtrl.Length - 1);
            return new Vector3(RwKey(RwTorsoRX, f), RwKey(RwTorsoRU, f), RwKey(RwTorsoRD, f));
        }

        private static void RwTorso(RwCtx ctx)
        {
            var path = new RwPath(RwTorsoCtrl, 400);
            var joints = new[] { RwTorsoCtrl[0], RwS1, RwS2, RwC, RwN1, RwN2, RwHd, RwHd + new Vector3(0f, 0.08f, 0.34f) };
            var bones = new[] { RwHips, RwSpine1, RwSpine2, RwChest, RwNeck1, RwNeck2, RwHead };
            float last = RwTorsoCtrl.Length - 1f;

            RwBump bump = (p, u, s, th) =>
            {
                float f = u * last;
                float sn = Mathf.Sin(th);
                float fluff = (Mathf.PerlinNoise(p.x * 6f + 3f, p.y * 6f + p.z * 6f) - 0.5f) * 0.03f;
                // The ruff: thick soft scallops round the base of the neck, fullest at the front and underneath.
                float ruff = RwGauss(f, 6.2f, 1.1f);
                float bib = RwGauss(f, 5.3f, 0.8f) * Mathf.Clamp01(0.4f - sn * 0.8f);
                float lumpA = 0.5f + 0.5f * Mathf.Cos(th * 11f + 2.5f * Mathf.PerlinNoise(p.x * 4f + 1f, p.z * 4f));
                float lumpB = 0.5f + 0.5f * Mathf.Cos(s * 70f + th * 3f);
                float amt = ruff * (0.06f + 0.05f * Mathf.Clamp01(0.3f - sn)) + bib * 0.07f;
                // A soft fringe along the belly.
                float belly = RwGauss(f, 3.0f, 1.2f) * Mathf.Clamp01(-sn - 0.6f) * 0.08f * lumpB;
                return fluff + amt * (0.55f + 0.45f * lumpA * lumpB) + belly;
            };
            RwColour colour = (p, radial, u, s, th) =>
            {
                float f = u * last;
                float neck = RwSS(5.3f, 6.4f, f);
                Color body = RwFurColour(p, radial, 0.30f, 1f, 1f);
                Color nk = RwFurColour(p, radial, 0.12f, 0f, Mathf.Lerp(0.85f, 0.3f, RwGauss(f, 6.4f, 0.9f)));
                return Color.Lerp(body, nk, neck);
            };
            RwTube(ctx.Fur, path, Vector3.right, 110, 64, RwTorsoRadius, bump, colour, 0.36f, 0.18f, joints, bones, -1);

            // ---- Fur locks: the ruff at the base of the neck, the chest bib and the belly fringe.
            float[] rowS = { 0.66f, 0.71f, 0.76f, 0.81f };
            for (int r = 0; r < rowS.Length; r++)
            {
                int count = 20 - r * 2;
                for (int k = 0; k < count; k++)
                {
                    float th = (k + 0.5f * (r & 1)) / count * Mathf.PI * 2f + ctx.R(-0.08f, 0.08f);
                    float sn = Mathf.Sin(th);
                    if (sn > 0.8f && (k & 1) == 0) continue; // thinner over the top of the neck
                    float s = rowS[r] + ctx.R(-0.012f, 0.012f);
                    RwTubeAt(path, Vector3.right, RwTorsoRadius, s, th, out Vector3 p, out Vector3 n, out Vector3 t, out float u);
                    Vector3 flow = -t * 0.75f + Vector3.down * 0.65f;
                    float big = sn < 0f ? 1.2f : 1f;
                    float len = (0.25f - 0.025f * r) * big * ctx.R(0.85f, 1.15f);
                    Color col = Color.Lerp(RwFurColour(p, n, 0.12f, 0f, 0.25f), RwBelly, 0.35f);
                    RwLock(ctx, p, n, flow, len, 0.15f * big, 0.06f, col, RwChainSkin(RwChainParam(p, joints), bones, -1));
                }
            }
            for (int k = 0; k < 10; k++)
            {
                float th = -Mathf.PI * 0.5f + ctx.R(-0.9f, 0.9f);
                float s = ctx.R(0.58f, 0.66f);
                RwTubeAt(path, Vector3.right, RwTorsoRadius, s, th, out Vector3 p, out Vector3 n, out Vector3 t, out float u);
                RwLock(ctx, p, n, -t * 0.3f + Vector3.down, ctx.R(0.22f, 0.3f), 0.16f, 0.06f, RwBelly, RwChainSkin(RwChainParam(p, joints), bones, -1));
            }
            for (int k = 0; k < 14; k++)
            {
                float th = -Mathf.PI * 0.5f + ctx.R(-0.45f, 0.45f);
                float s = Mathf.Lerp(0.3f, 0.56f, k / 13f) + ctx.R(-0.01f, 0.01f);
                RwTubeAt(path, Vector3.right, RwTorsoRadius, s, th, out Vector3 p, out Vector3 n, out Vector3 t, out float u);
                RwLock(ctx, p, n, -t * 0.6f + Vector3.down, ctx.R(0.16f, 0.22f), 0.13f, 0.05f, RwBelly, RwChainSkin(RwChainParam(p, joints), bones, -1));
            }
        }

        // ==================================================================== head

        private static readonly float[] RwSkullT = { 0f, 0.15f, 0.35f, 0.55f, 0.72f, 0.86f, 1f };
        private static readonly float[] RwSkullW = { 0.20f, 0.29f, 0.32f, 0.30f, 0.24f, 0.17f, 0.11f };
        private static readonly float[] RwSkullHt = { 0.18f, 0.27f, 0.30f, 0.25f, 0.18f, 0.12f, 0.08f };
        private static readonly float[] RwSkullHb = { 0.18f, 0.24f, 0.24f, 0.21f, 0.15f, 0.10f, 0.07f };
        private static readonly float[] RwSkullCy = { 0f, 0.02f, 0.04f, 0.03f, 0f, -0.02f, -0.03f };

        private static Vector3 RwSkullRadius(float u)
        {
            float f = u * (RwSkullT.Length - 1);
            return new Vector3(RwKey(RwSkullW, f), RwKey(RwSkullHt, f), RwKey(RwSkullHb, f));
        }

        private static void RwHeadParts(RwCtx ctx)
        {
            var kit = ctx.Kit;
            var headW = RwW(RwHead);
            var jawW = RwW(RwJaw);
            int n = RwSkullT.Length;
            var ctrl = new Vector3[n];
            for (int k = 0; k < n; k++) ctrl[k] = RwHd + new Vector3(0f, RwSkullCy[k], -0.20f + 0.76f * RwSkullT[k]);
            var path = new RwPath(ctrl, 200);
            float last = n - 1f;

            // ---- Skull: a leopard's broad head with fluffy cheeks and an eagle's heavy brow.
            RwBump bump = (p, u, s, th) =>
            {
                float f = u * last;
                float cs = Mathf.Cos(th), sn = Mathf.Sin(th);
                float cheek = RwGauss(f, 2.6f, 1.0f) * RwGauss(sn, -0.25f, 0.5f) * Mathf.Abs(cs);
                float cheekLumps = 0.6f + 0.4f * Mathf.Cos(th * 9f + f * 3f);
                float brow = RwGauss(f, 4.1f, 0.5f) * RwGauss(sn, 0.6f, 0.25f) * RwGauss(Mathf.Abs(cs), 0.7f, 0.3f);
                float fluff = (Mathf.PerlinNoise(p.x * 9f + 5f, p.y * 9f + p.z * 9f) - 0.5f) * 0.012f;
                return cheek * 0.075f * cheekLumps + brow * 0.03f + fluff;
            };
            RwColour colour = (p, radial, u, s, th) =>
            {
                float f = u * last;
                Color c = RwFurColour(p, radial, 0.065f, 0f, Mathf.Lerp(1f, 0.15f, RwSS(4.6f, 5.6f, f)));
                // The face round the beak is clean cream.
                return Color.Lerp(c, RwCream, RwSS(4.8f, 5.8f, f) * 0.6f);
            };
            RwTube(ctx.Fur, path, Vector3.right, 40, 44, RwSkullRadius, bump, colour, 0.16f, 0.09f, null, new[] { RwHead }, -1);

            // ---- Eyes: small icy-blue almonds facing forward, each set in a dark rim with a small pupil.
            for (int side = 0; side < 2; side++)
            {
                float sx = side == 0 ? -1f : 1f;
                float th = sx > 0f ? 0.42f : Mathf.PI - 0.42f;
                RwTubeAt(path, Vector3.right, RwSkullRadius, 0.78f, th, out Vector3 p, out Vector3 radial, out Vector3 t, out float u);
                Vector3 a = (radial + Vector3.forward * 0.9f).normalized;
                Vector3 h = Vector3.Cross(Vector3.up, a);
                if (h.sqrMagnitude < 1e-4f) h = Vector3.right;
                h.Normalize();
                Vector3 v = Vector3.Cross(a, h).normalized;
                Vector3 c = p - a * 0.012f;
                RwBlob(ctx.Dark, c - a * 0.006f, h * 0.066f, v * 0.045f, a * 0.03f, 8, 14, (q, r) => new Color(0.1f, 0.1f, 0.12f), headW);
                RwBlob(ctx.Eye, c, h * 0.052f, v * 0.034f, a * 0.032f, 8, 14, (q, r) => Color.white, headW);
                RwBlob(ctx.Dark, c + a * 0.024f, h * 0.014f, v * 0.024f, a * 0.012f, 6, 10, (q, r) => new Color(0.04f, 0.05f, 0.07f), headW);
                // A soft brow lock over each eye.
                RwLock(ctx, p + v * 0.05f, radial + Vector3.up * 0.6f, -Vector3.forward + Vector3.up * 0.2f, 0.16f, 0.09f, 0.04f,
                    RwFurColour(p, radial, 0.065f, 0f, 0.5f), headW);
            }

            // ---- Ears: small, rounded leopard ears, dark on the back.
            for (int side = 0; side < 2; side++)
            {
                float sx = side == 0 ? -1f : 1f;
                float th = sx > 0f ? 1.1f : Mathf.PI - 1.1f;
                RwTubeAt(path, Vector3.right, RwSkullRadius, 0.22f, th, out Vector3 p, out Vector3 radial, out Vector3 t, out float u);
                Vector3 upDir = (Vector3.up * 0.85f + radial * 0.35f).normalized;
                Vector3 outDir = Vector3.Cross(upDir, Vector3.forward).normalized * sx;
                Vector3 c = p + upDir * 0.07f;
                RwBlob(ctx.Fur, c, outDir * 0.075f, upDir * 0.105f, Vector3.forward * 0.03f, 8, 12,
                    (q, r) => Vector3.Dot(r, Vector3.forward) > 0.2f ? new Color(0.88f, 0.84f, 0.82f) : new Color(0.16f, 0.16f, 0.18f), headW);
            }

            // ---- Cheek ruff and chin locks.
            for (int side = 0; side < 2; side++)
            {
                float sx = side == 0 ? -1f : 1f;
                for (int k = 0; k < 12; k++)
                {
                    float a = ctx.R(-0.9f, 0.3f);
                    float th = sx > 0f ? a : Mathf.PI - a;
                    float s = ctx.R(0.32f, 0.6f);
                    RwTubeAt(path, Vector3.right, RwSkullRadius, s, th, out Vector3 p, out Vector3 radial, out Vector3 t, out float u);
                    Vector3 flow = -Vector3.forward * 0.8f + Vector3.down * 0.5f + radial * 0.2f;
                    RwLock(ctx, p + radial * 0.03f, radial, flow, ctx.R(0.15f, 0.21f), ctx.R(0.09f, 0.12f), 0.045f,
                        RwFurColour(p, radial, 0.065f, 0f, 0.35f), headW);
                }
            }

            // ---- Mouth: a dark throat behind the beak.
            RwBlob(ctx.Dark, RwHd + new Vector3(0f, -0.05f, 0.42f), new Vector3(0.08f, 0f, 0f), new Vector3(0f, 0.05f, 0f), new Vector3(0f, 0f, 0.12f), 6, 10,
                (q, r) => new Color(0.32f, 0.12f, 0.15f), headW);

            // ---- The hooked beak: dark slate, a lighter cere at the base, a rounded (not needle) hook.
            var beakCtrl = new[]
            {
                RwHd + new Vector3(0f, 0.03f, 0.42f), RwHd + new Vector3(0f, 0.06f, 0.60f), RwHd + new Vector3(0f, 0.02f, 0.75f),
                RwHd + new Vector3(0f, -0.07f, 0.86f), RwHd + new Vector3(0f, -0.17f, 0.90f),
            };
            float[] bW = { 0.12f, 0.10f, 0.075f, 0.045f, 0.018f }, bU = { 0.11f, 0.095f, 0.07f, 0.042f, 0.018f }, bD = { 0.06f, 0.05f, 0.035f, 0.022f, 0.014f };
            var beakPath = new RwPath(beakCtrl, 160);
            RwRadius beakR = u => { float f = u * 4f; return new Vector3(RwKey(bW, f), RwKey(bU, f), RwKey(bD, f)); };
            RwTube(ctx.Dark, beakPath, Vector3.right, 22, 18, beakR, null, (p, r, u, s, th) =>
            {
                Color c = Color.Lerp(new Color(0.44f, 0.46f, 0.52f), RwSlate, RwSS(0.08f, 0.2f, s));
                c = Color.Lerp(c, new Color(0.14f, 0.15f, 0.18f), RwSS(0.7f, 1f, s));
                c = Color.Lerp(c, new Color(0.32f, 0.34f, 0.4f), RwSS(0.75f, 0.95f, Mathf.Sin(th)) * 0.6f);
                return c;
            }, 0f, 0.02f, null, new[] { RwHead }, -1);

            // ---- Lower jaw: the lower mandible and a furry chin, on the Jaw bone.
            var jawCtrl = new[] { RwHd + new Vector3(0f, -0.05f, 0.42f), RwHd + new Vector3(0f, -0.06f, 0.58f), RwHd + new Vector3(0f, -0.085f, 0.73f) };
            float[] jW = { 0.10f, 0.07f, 0.03f }, jU = { 0.03f, 0.025f, 0.012f }, jD = { 0.06f, 0.045f, 0.018f };
            var jawPath = new RwPath(jawCtrl, 100);
            RwRadius jawR = u => { float f = u * 2f; return new Vector3(RwKey(jW, f), RwKey(jU, f), RwKey(jD, f)); };
            RwTube(ctx.Dark, jawPath, Vector3.right, 14, 14, jawR, null, (p, r, u, s, th) => Color.Lerp(RwSlate, new Color(0.15f, 0.16f, 0.19f), s),
                0f, 0.016f, null, new[] { RwJaw }, -1);
            RwBlob(ctx.Fur, RwHd + new Vector3(0f, -0.13f, 0.30f), new Vector3(0.15f, 0f, 0f), new Vector3(0f, 0.08f, 0f), new Vector3(0f, 0f, 0.18f), 8, 14,
                (q, r) => RwFurColour(q, r, 0.065f, 0f, 0.2f), jawW);
            for (int k = 0; k < 6; k++)
            {
                float x = Mathf.Lerp(-0.1f, 0.1f, k / 5f);
                Vector3 p = RwHd + new Vector3(x, -0.19f, 0.24f + ctx.R(-0.03f, 0.03f));
                RwLock(ctx, p, Vector3.down + Vector3.back * 0.3f, Vector3.back + Vector3.down * 0.8f, ctx.R(0.14f, 0.19f), 0.09f, 0.04f, RwBelly, jawW);
            }
        }

        // ==================================================================== legs and paws

        private static void RwLeg(RwCtx ctx, int leg)
        {
            float sx = (leg % 2 == 0) ? -1f : 1f;
            bool front = leg < 2;
            int b = RwLeg0 + leg * 3;
            var bones = new[] { b, b + 1, b + 2 };
            int parent = front ? RwChest : RwHips;
            Vector3 j0 = front ? RwFS(sx) : RwHH(sx), j1 = front ? RwFE(sx) : RwHK(sx), j2 = front ? RwFW(sx) : RwHO(sx);
            Vector3 pawC = front ? new Vector3(sx * 0.37f, 0.12f, 0.70f) : new Vector3(sx * 0.35f, 0.12f, -1.06f);
            Vector3 topIn = j0 + (front ? new Vector3(0f, 0.18f, 0f) : new Vector3(0f, 0.2f, 0.06f));
            var ctrl = new[] { topIn, j0, j1, j2, pawC };
            var joints = new[] { j0, j1, j2, pawC };
            float[] rx = front ? new[] { 0.20f, 0.22f, 0.18f, 0.14f, 0.13f } : new[] { 0.30f, 0.28f, 0.19f, 0.12f, 0.12f };
            float[] ry = front ? new[] { 0.22f, 0.25f, 0.20f, 0.15f, 0.15f } : new[] { 0.30f, 0.30f, 0.20f, 0.13f, 0.14f };
            var path = new RwPath(ctrl, 200);
            RwRadius radius = u => { float f = u * 4f; return new Vector3(RwKey(rx, f), RwKey(ry, f), RwKey(ry, f)); };
            RwBump bump = (p, u, s, th) =>
            {
                float f = u * 4f;
                float fluff = (Mathf.PerlinNoise(p.x * 7f + 2f, p.y * 7f + p.z * 7f) - 0.5f) * 0.03f;
                // Shaggy at the elbow / the back of the thigh.
                float shag = RwGauss(f, front ? 2f : 1.5f, 0.7f) * Mathf.Clamp01(-Mathf.Sin(th)) * (0.6f + 0.4f * Mathf.Cos(th * 7f + f * 4f));
                return fluff + shag * 0.05f;
            };
            RwColour colour = (p, radial, u, s, th) => RwFurColour(p, radial, front ? 0.10f : 0.13f, 0f, 0.9f);
            RwTube(ctx.Fur, path, Vector3.right, 36, 24, radius, bump, colour, 0f, 0.1f, joints, bones, parent);

            // ---- Fluffy locks round the elbows and down the back of the thighs.
            int locks = front ? 8 : 6;
            for (int k = 0; k < locks; k++)
            {
                float th = -Mathf.PI * 0.5f + ctx.R(-1.1f, 1.1f); // the back of the leg ("up" here is forward)
                float s = front ? ctx.R(0.3f, 0.52f) : ctx.R(0.12f, 0.38f);
                RwTubeAt(path, Vector3.right, radius, s, th, out Vector3 p, out Vector3 n, out Vector3 t, out float u);
                Vector3 flow = Vector3.down * 0.9f + Vector3.back * 0.3f;
                RwLock(ctx, p, n, flow, ctx.R(0.17f, 0.24f), 0.12f, 0.05f, RwFurColour(p, n, 0.12f, 0f, 0.35f),
                    RwChainSkin(RwChainParam(p, joints), bones, parent));
            }

            // ---- The paw: a heavy rounded mitten, four toes, dark pads and short blunt claws (rigid on the paw bone).
            var pawW = RwW(b + 2);
            Vector3 pc = front ? new Vector3(sx * 0.37f, 0.115f, 0.74f) : new Vector3(sx * 0.35f, 0.10f, -1.03f);
            Vector3 size = front ? new Vector3(0.17f, 0.115f, 0.21f) : new Vector3(0.15f, 0.10f, 0.19f);
            System.Func<Vector3, Vector3, Color> pawCol = (q, r) =>
                r.y < -0.65f ? new Color(0.3f, 0.29f, 0.32f) : RwFurColour(q, r, 0.08f, 0f, 0.7f);
            RwBlob(ctx.Fur, pc, new Vector3(size.x, 0f, 0f), new Vector3(0f, size.y, 0f), new Vector3(0f, 0f, size.z), 12, 18, pawCol, pawW);
            float toeZ = pc.z + size.z * 0.78f;
            float[] toeX = { -0.105f, -0.035f, 0.035f, 0.105f };
            float k2 = front ? 1f : 0.88f;
            for (int k = 0; k < 4; k++)
            {
                Vector3 tc = new Vector3(pc.x + toeX[k] * k2, 0.072f * k2 + 0.005f, toeZ - Mathf.Abs(toeX[k]) * 0.35f);
                RwBlob(ctx.Fur, tc, new Vector3(0.05f * k2, 0f, 0f), new Vector3(0f, 0.065f * k2, 0f), new Vector3(0f, 0f, 0.07f * k2), 8, 10, pawCol, pawW);
                // A short, blunt, curved claw.
                Vector3 c0 = tc + new Vector3(0f, 0.01f, 0.055f * k2);
                var clawPath = new RwPath(new[] { c0, c0 + new Vector3(0f, -0.02f, 0.05f) * k2, c0 + new Vector3(0f, -0.065f, 0.068f) * k2 }, 40);
                RwRadius clawR = u => { float f = u * 2f; float r = Mathf.Lerp(0.022f, 0.009f, f * 0.5f) * k2; return new Vector3(r, r, r); };
                RwTube(ctx.Dark, clawPath, Vector3.right, 6, 8, clawR, null, (p, r, u, s, th) => Color.Lerp(new Color(0.24f, 0.24f, 0.27f), new Color(0.08f, 0.08f, 0.1f), s),
                    0f, 0.012f, null, new[] { b + 2 }, -1);
            }
        }

        // ==================================================================== tail

        private static void RwTail(RwCtx ctx)
        {
            var ctrl = new Vector3[RwTailJ.Length + 2];
            ctrl[0] = new Vector3(0f, 1.66f, -1.35f); // starts inside the rump
            for (int i = 0; i < RwTailJ.Length; i++) ctrl[i + 1] = RwTailJ[i];
            ctrl[ctrl.Length - 1] = new Vector3(0f, 0.80f, -4.12f);
            float[] rad = { 0.20f, 0.22f, 0.21f, 0.20f, 0.19f, 0.18f, 0.16f, 0.12f, 0.06f };
            var bones = new int[6];
            for (int i = 0; i < 6; i++) bones[i] = RwTail0 + i;
            var path = new RwPath(ctrl, 300);
            float last = ctrl.Length - 1f;
            RwRadius radius = u => { float r = RwKey(rad, u * last); return new Vector3(r, r, r); };
            RwBump bump = (p, u, s, th) =>
                (Mathf.PerlinNoise(p.x * 6f + 9f, p.y * 6f + p.z * 6f) - 0.5f) * 0.05f + 0.02f * (0.5f + 0.5f * Mathf.Cos(th * 7f + s * 30f));
            RwColour colour = (p, radial, u, s, th) =>
            {
                Color c = RwFurColour(p, radial, 0.2f, 0.8f, 1f);
                // Dark rings towards the tip.
                float band = RwSS(0.55f, 0.75f, Mathf.Sin(s * 38f)) * RwSS(0.6f, 0.75f, s);
                c = Color.Lerp(c, RwSpot, band * 0.85f);
                c = Color.Lerp(c, RwSpot, RwSS(0.9f, 0.97f, s) * 0.7f);
                return c;
            };
            RwTube(ctx.Fur, path, Vector3.right, 70, 28, radius, bump, colour, 0f, 0.1f, RwTailJ, bones, RwHips);

            // ---- Dark-banded feathers fanned at the tip (rigid on the last tail bone).
            var w = RwW(RwTail0 + 5);
            Vector3 root = new Vector3(0f, 0.86f, -3.86f);
            Vector3 back = new Vector3(0f, -0.15f, -1f).normalized;
            for (int k = 0; k < 7; k++)
            {
                float a = Mathf.Lerp(-36f, 36f, k / 6f);
                Vector3 dir = Quaternion.AngleAxis(a, Vector3.up) * back;
                float len = Mathf.Lerp(0.9f, 0.72f, Mathf.Abs(a) / 36f);
                RwFeather(ctx, root + Vector3.up * (0.006f * (3 - Mathf.Abs(k - 3))), dir, Vector3.up, len, 0.2f, 6, 4, (t, r) =>
                {
                    Color c = Color.Lerp(new Color(0.95f, 0.95f, 0.95f), new Color(0.55f, 0.62f, 0.72f), t);
                    float bands = Mathf.Max(RwGauss(t, 0.42f, 0.06f), RwGauss(t, 0.66f, 0.06f));
                    c = Color.Lerp(c, new Color(0.1f, 0.11f, 0.14f), bands * 0.9f);
                    c = Color.Lerp(c, new Color(0.08f, 0.09f, 0.12f), RwSS(0.82f, 0.95f, t));
                    return c;
                }, w, 0.05f);
            }
        }

        // ==================================================================== wings

        /// <summary>The wing's leading edge (rest pose): u 0..1 humerus, 1..2 forearm, 2..3 hand.</summary>
        private static Vector3 RwArm(float sx, float u)
        {
            u = Mathf.Clamp(u, 0f, 3f);
            if (u <= 1f) return Vector3.Lerp(RwWS(sx), RwWE(sx), u);
            if (u <= 2f) return Vector3.Lerp(RwWE(sx), RwWW(sx), u - 1f);
            return Vector3.Lerp(RwWW(sx), RwWT(sx), u - 2f);
        }

        /// <summary>A direction in the wing plane: 0 deg = straight out along the span, 90 = straight back.</summary>
        private static Vector3 RwWingDir(float sx, float deg)
        {
            float a = deg * Mathf.Deg2Rad;
            return new Vector3(sx * Mathf.Cos(a), -0.03f, -Mathf.Sin(a)).normalized;
        }

        private static Color RwGradient(Color a, Color b, Color c, float mid, float t)
        {
            return t < mid ? Color.Lerp(a, b, RwSS(0f, mid, t)) : Color.Lerp(b, c, RwSS(mid, 1f, t));
        }

        private static void RwWing(RwCtx ctx, int side)
        {
            float sx = side == 0 ? -1f : 1f;
            int wb = RwWing0 + side * 5;
            int shoulder = wb, elbow = wb + 1, wrist = wb + 2, prim = wb + 3, sec = wb + 4;
            var armJ = new[] { RwWS(sx), RwWE(sx), RwWW(sx), RwWT(sx) };
            var armB = new[] { shoulder, elbow, wrist };

            // ---- The arm: a furry leading edge (covered by coverts on top).
            var ctrl = new[] { RwWS(sx) + new Vector3(-sx * 0.14f, -0.04f, 0f), RwWS(sx), RwWE(sx), RwWW(sx), RwWT(sx) };
            float[] rx = { 0.17f, 0.15f, 0.11f, 0.08f, 0.04f }, ry = { 0.13f, 0.12f, 0.08f, 0.06f, 0.03f };
            var path = new RwPath(ctrl, 200);
            RwRadius radius = u => { float f = u * 4f; return new Vector3(RwKey(rx, f), RwKey(ry, f), RwKey(ry, f)); };
            RwTube(ctx.Fur, path, Vector3.forward, 40, 20, radius,
                (p, u, s, th) => (Mathf.PerlinNoise(p.x * 7f, p.y * 7f + p.z * 7f) - 0.5f) * 0.02f,
                (p, r, u, s, th) => RwFurColour(p, r, 0.1f, 0f, 0.8f), 0f, 0.05f, armJ, armB, RwChest);

            // ---- Flight feathers: tertials (shoulder), secondaries (secondary fan), primaries (primary fan).
            Color white = new Color(0.93f, 0.94f, 0.96f);
            for (int k = 0; k < 4; k++)
            {
                float u = 0.35f + 0.17f * k;
                Vector3 root = RwArm(sx, u) + new Vector3(0f, -0.02f + 0.004f * k, -0.05f);
                RwFeather(ctx, root, RwWingDir(sx, 102f - 2f * k), Vector3.up, 1.0f + 0.08f * k, 0.27f, 6, 4,
                    (t, r) => RwFeatherShaft(RwGradient(white, new Color(0.62f, 0.68f, 0.78f), new Color(0.3f, 0.34f, 0.42f), 0.55f, t), r, t), RwW(shoulder), 0.06f);
            }
            for (int k = 0; k < 12; k++)
            {
                float u = 1f + (k + 0.5f) / 12f;
                Vector3 root = RwArm(sx, u) + new Vector3(0f, -0.03f + 0.004f * k, -0.07f);
                RwFeather(ctx, root, RwWingDir(sx, 94f - 0.8f * k), Vector3.up, 1.32f + 0.01f * k, 0.29f, 6, 4,
                    (t, r) => RwFeatherShaft(RwGradient(white, new Color(0.48f, 0.58f, 0.72f), new Color(0.14f, 0.16f, 0.21f), 0.55f, t), r, t), RwW(sec), 0.07f);
            }
            float[] primLen = { 1.45f, 1.52f, 1.58f, 1.62f, 1.65f, 1.66f, 1.64f, 1.58f, 1.48f, 1.32f };
            for (int k = 0; k < 10; k++)
            {
                float f = 0.06f + 0.94f * k / 9f;
                Vector3 root = RwArm(sx, 2f + f) + new Vector3(0f, -0.03f + 0.005f * k, -0.05f);
                float deg = Mathf.Lerp(80f, 14f, Mathf.Pow(k / 9f, 0.85f));
                float dk = k / 9f;
                Color mid = Color.Lerp(new Color(0.38f, 0.49f, 0.64f), new Color(0.28f, 0.36f, 0.5f), dk);
                Color tip = Color.Lerp(new Color(0.08f, 0.09f, 0.12f), new Color(0.05f, 0.06f, 0.08f), dk);
                RwFeather(ctx, root, RwWingDir(sx, deg), Vector3.up, primLen[k], Mathf.Lerp(0.27f, 0.21f, dk), 6, 4,
                    (t, r) => RwFeatherShaft(RwGradient(new Color(0.86f, 0.89f, 0.93f), mid, tip, 0.48f, t), r, t), RwW(prim), 0.08f);
            }

            // ---- Coverts in rows over the feather bases: greater (blue-grey tips), median and lesser (white,
            // leopard-spotted like the fur).
            for (int k = 0; k < 15; k++)
            {
                float u = Mathf.Lerp(1.02f, 2.6f, k / 14f);
                bool onHand = u > 2f;
                float deg = onHand ? Mathf.Lerp(80f, 32f, (u - 2f) / 0.6f) : 92f;
                Vector3 root = RwArm(sx, u) + new Vector3(0f, 0.02f + 0.003f * k, -0.03f);
                RwFeather(ctx, root, RwWingDir(sx, deg), Vector3.up, onHand ? 0.7f : 0.62f, 0.23f, 4, 4,
                    (t, r) => RwGradient(new Color(0.95f, 0.95f, 0.96f), new Color(0.76f, 0.81f, 0.88f), new Color(0.4f, 0.46f, 0.56f), 0.55f, t),
                    RwW(onHand ? prim : sec), 0.05f);
            }
            for (int k = 0; k < 13; k++)
            {
                float u = Mathf.Lerp(0.5f, 2.3f, k / 12f);
                Vector3 root = RwArm(sx, u) + new Vector3(0f, 0.05f + 0.003f * k, -0.01f);
                bool spot = ctx.R(0f, 1f) < 0.6f;
                RwFeather(ctx, root, RwWingDir(sx, u > 2f ? 70f : 95f), Vector3.up, 0.38f, 0.18f, 4, 4,
                    (t, r) => RwCovertSpot(t, r, spot), RwChainSkin(RwChainParam(root, armJ), armB, RwChest), 0.04f);
            }
            for (int row = 0; row < 2; row++)
                for (int k = 0; k < 14; k++)
                {
                    float u = Mathf.Lerp(0.25f, 2.5f, (k + 0.5f * row) / 14f);
                    Vector3 root = RwArm(sx, u) + (row == 0 ? new Vector3(0f, 0.09f, 0.03f) : new Vector3(0f, 0.075f, -0.09f));
                    bool spot = ctx.R(0f, 1f) < 0.5f;
                    RwFeather(ctx, root, RwWingDir(sx, 100f), Vector3.up, row == 0 ? 0.24f : 0.26f, 0.14f, 4, 4,
                        (t, r) => RwCovertSpot(t, r, spot), RwChainSkin(RwChainParam(root, armJ), armB, RwChest), 0.03f);
                }
        }

        private static Color RwFeatherShaft(Color c, float r, float t)
        {
            // A slightly darker shaft down the middle and paler vane edges.
            float shaft = 1f - RwSS(0.04f, 0.12f, Mathf.Abs(r));
            c = Color.Lerp(c, c * 0.8f, shaft * RwSS(0.1f, 0.3f, t) * 0.7f);
            c = Color.Lerp(c, Color.white, RwSS(0.8f, 1f, Mathf.Abs(r)) * 0.08f);
            c.a = 1f;
            return c;
        }

        private static Color RwCovertSpot(float t, float r, bool spot)
        {
            Color c = Color.Lerp(new Color(0.95f, 0.93f, 0.89f), new Color(0.86f, 0.87f, 0.9f), t);
            if (spot)
            {
                float d = Mathf.Sqrt(r * r * 0.6f + (t - 0.62f) * (t - 0.62f) * 4f);
                c = Color.Lerp(c, RwSpot, 1f - RwSS(0.3f, 0.42f, d));
            }
            c.a = 1f;
            return c;
        }

        /// <summary>Feather outline half-width (0..1) along its length: a narrow quill, a broad vane, a rounded tip.</summary>
        private static float RwFeatherShape(float t)
        {
            if (t < 0.12f) return Mathf.Lerp(0.35f, 0.82f, t / 0.12f);
            if (t < 0.68f) return Mathf.Lerp(0.82f, 1f, (t - 0.12f) / 0.56f);
            float q = (t - 0.68f) / 0.32f;
            return Mathf.Sqrt(Mathf.Max(0f, 1f - q * q));
        }

        /// <summary>
        /// One rounded feather: a thin closed lens (domed top, flatter underside, edges meeting) from root along
        /// dir, its top facing nrm, cupped a little and drooping at the tip; colour(t along, r across -1..1).
        /// </summary>
        private static void RwFeather(RwCtx ctx, Vector3 root, Vector3 dir, Vector3 nrm, float len, float width, int rows, int cols,
                                      System.Func<float, float, Color> colour, BoneWeight w, float droop)
        {
            var sk = ctx.Feather;
            var b = sk.Geo;
            sk.Pin(RwW(RwHips));
            int v0 = b.V.Count, t0 = b.T.Count;
            Vector3 L = dir.normalized;
            Vector3 N = nrm - L * Vector3.Dot(nrm, L);
            if (N.sqrMagnitude < 1e-6f) N = Vector3.Cross(L, Vector3.right);
            N.Normalize();
            Vector3 W = Vector3.Cross(N, L).normalized;
            float th = 0.022f * Mathf.Clamp(width / 0.28f, 0.6f, 1.2f);
            for (int surf = 0; surf < 2; surf++)
                for (int i = 0; i <= rows; i++)
                {
                    float t = i / (float)rows;
                    float hw = width * 0.5f * RwFeatherShape(t);
                    for (int j = 0; j <= cols; j++)
                    {
                        float r = -1f + 2f * j / cols;
                        float bulge = 1f - r * r;
                        float y = surf == 0 ? th * bulge : -0.45f * th * bulge;
                        float camber = -droop * len * t * t - 0.12f * width * r * r;
                        Vector3 p = root + L * (t * len) + W * (r * hw) + N * (y + camber);
                        Color c = colour(t, r);
                        c.a = 1f;
                        b.Add(p, surf == 0 ? N : -N, c);
                    }
                }
            int row = cols + 1, grid = (rows + 1) * row;
            for (int surf = 0; surf < 2; surf++)
            {
                int start = v0 + surf * grid;
                for (int i = 0; i < rows; i++)
                    for (int j = 0; j < cols; j++)
                    {
                        int a = start + i * row + j, a1 = a + 1, c2 = a + row, d2 = c2 + 1;
                        // (across) x (along) faces -N, so the top winds the other way.
                        if (surf == 0) { b.Tri(a, c2, a1); b.Tri(a1, c2, d2); }
                        else { b.Tri(a, a1, c2); b.Tri(a1, d2, c2); }
                    }
            }
            sk.Pin(w);
            RwFaceNormals(b, v0, t0);
            ctx.Feathers++;
        }
    }
}

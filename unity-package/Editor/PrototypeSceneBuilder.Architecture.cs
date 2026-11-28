using System.Collections.Generic;
using GodsRhythm.Game;
using UnityEngine;
using UnityEngine.Rendering;
using B = GodsRhythm.EditorTools.ProceduralMeshes.Builder;
using PM = GodsRhythm.EditorTools.ProceduralMeshes;

namespace GodsRhythm.EditorTools
{
    // Architecture module (round 4): re-dresses the village, docks and lookout tower after everything
    // else exists. Old primitive visuals are stripped (their colliders stay), and detailed merged meshes
    // take their place: stilted huts with weathered board walls and thick layered thatch, plank docks
    // with gaps, nail heads and rope-lashed piles, a rope-lashed log lookout tower, carved signposts.
    //
    // Gameplay contract kept:
    //  - Colliders: hut "Walls" (now from the ground up to the eaves), "Step", dock "DockPlank",
    //    tower "Post"/"Platform"/"Railing Collider" all stay. New colliders: hut porch ("Porch Plank"),
    //    stair treads ("Step"), signposts.
    //  - Names other code looks up: hut "Window" panes (night glow), "Roof" and "DockPost" (gull perches,
    //    reused in place with new meshes), "Flowers", "Chimney Smoke", the "Ladder" component.
    public static partial class PrototypeSceneBuilder
    {
        private static Material _archWood, _archThatch, _archText;
        private static System.Random _archRng;

        private static readonly Color ArchRopeTan = new Color(0.80f, 0.68f, 0.46f);
        private static readonly Color ArchStrawFresh = new Color(0.92f, 0.75f, 0.42f);
        private static readonly Color ArchStrawOld = new Color(0.64f, 0.56f, 0.42f);
        private static readonly Color ArchIron = new Color(0.20f, 0.19f, 0.20f);

        // Hut dimensions, matching BuildHut in the main builder.
        private const float ArchHutW = 3.4f, ArchHutD = 3.0f, ArchHutH = 2.3f;
        private const float ArchHutF = 0.8f;      // floor height on the stilts
        private const float ArchHutPitch = 1.25f; // roof rise per metre

        static partial void BuildArchitecture(IslandGenerator gen, Transform island, Mats m, GameObject systems)
        {
            // Own random stream, so the modules after this one lay out exactly as before.
            _archRng = new System.Random(5150);
            ArchMaterials();

            var village = GameObject.Find("Village");
            if (village != null)
            {
                var huts = new List<Transform>();
                foreach (Transform c in village.transform) if (c.name == "Hut") huts.Add(c);
                for (int i = 0; i < huts.Count; i++) ArchHut(huts[i], gen, island, i);
            }

            var dock = GameObject.Find("Dock");
            if (dock != null) ArchDock(dock.transform, false);
            var shrineDock = GameObject.Find("Shrine Isle Dock");
            if (shrineDock != null) ArchDock(shrineDock.transform, true);

            var tower = GameObject.Find("Lookout Tower");
            if (tower != null) ArchTower(tower.transform);

            ArchVillageSignpost(gen, island, village != null ? village.transform : null);
        }

        // =====================================================================
        // Materials
        // =====================================================================

        private static void ArchMaterials()
        {
            // Weathered wood, nails and rope: all colour is in the vertex colours, the shader's painted
            // variation breaks it up into grain-like blotches.
            _archWood = Mats.Toon("ArchWood", Color.white, vertexColor: true);
            Mats.SetColor(_archWood, "_ShadeColor", new Color(0.62f, 0.58f, 0.72f));
            Mats.SetColor(_archWood, "_OutlineColor", new Color(0.14f, 0.10f, 0.07f));
            Mats.SetFloat(_archWood, "_OutlineWidth", 0.7f);
            Mats.SetFloat(_archWood, "_BandSoftness", 0.22f);
            Mats.SetFloat(_archWood, "_AmbientStrength", 0.3f);
            Mats.SetFloat(_archWood, "_RimStrength", 0.12f);
            Mats.Paint(_archWood, 0.24f, 2.6f);

            _archThatch = Mats.Toon("ArchThatch", Color.white, vertexColor: true);
            Mats.SetColor(_archThatch, "_ShadeColor", new Color(0.66f, 0.58f, 0.64f));
            Mats.SetColor(_archThatch, "_OutlineColor", new Color(0.22f, 0.15f, 0.08f));
            Mats.SetFloat(_archThatch, "_OutlineWidth", 0.9f);
            Mats.SetFloat(_archThatch, "_BandSoftness", 0.3f);
            Mats.SetFloat(_archThatch, "_AmbientStrength", 0.3f);
            Mats.SetFloat(_archThatch, "_RimStrength", 0.2f);
            Mats.Paint(_archThatch, 0.3f, 4.5f);

            // Carved sign letters: dark grooves with a pale lower lip (the font shader's offset "shadow").
            _archText = Mats.Make("ArchCarvedText", "GodsRhythm/WorldText", "GUI/Text Shader", Color.white);
            Mats.SetColor(_archText, "_ShadowColor", new Color(0.93f, 0.82f, 0.62f, 0.55f));
            Mats.SetFloat(_archText, "_ShadowOffset", 1.2f);
            Mats.SetFloat(_archText, "_FadeStart", 22f);
            Mats.SetFloat(_archText, "_FadeEnd", 40f);
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (font != null && font.material != null) _archText.mainTexture = font.material.mainTexture;
        }

        // =====================================================================
        // Stilt huts
        // =====================================================================

        private static void ArchHut(Transform hut, IslandGenerator gen, Transform island, int index)
        {
            const float W = ArchHutW, D = ArchHutD, H = ArchHutH, F = ArchHutF;
            float GroundY(float x, float z)
            {
                Vector3 w = hut.TransformPoint(new Vector3(x, 0f, z));
                Vector3 g = Ground(gen, island, island.InverseTransformPoint(w));
                return hut.InverseTransformPoint(g).y;
            }

            // ---- Old visuals out. Colliders, window panes, flowers, roof and smoke stay (moved up).
            Transform roof = null, smoke = null;
            var kids = new List<Transform>();
            foreach (Transform c in hut) kids.Add(c);
            foreach (var c in kids)
            {
                switch (c.name)
                {
                    case "Roof": roof = c; break;
                    case "Chimney Smoke": smoke = c; break;
                    case "Walls":
                        // Solid from the ground to the eaves, so nobody crawls in under the floor.
                        ArchStrip(c);
                        c.localPosition = new Vector3(0f, (F + H - 0.35f) * 0.5f, 0f);
                        c.localScale = new Vector3(W, F + H + 0.35f, D);
                        break;
                    case "Window":
                    {
                        float sx = c.localPosition.x >= 0f ? 1f : -1f;
                        c.localPosition = new Vector3(sx * (W * 0.5f - 0.005f), F + 1.35f, 0f);
                        c.localScale = new Vector3(0.04f, 0.7f, 0.8f);
                        break;
                    }
                    case "Flowers":
                    {
                        float sx = c.localPosition.x >= 0f ? 1f : -1f;
                        c.localPosition = new Vector3(sx * (W * 0.5f + 0.13f), F + 0.98f, 0f);
                        break;
                    }
                    case "Footing": case "Post": case "Beam": case "Gables": case "DoorFrame": case "Door":
                    case "Knob": case "Step": case "WindowFrame": case "Sill": case "FlowerBox": case "Chimney":
                        ArchStrip(c);
                        break;
                }
            }

            var am = new ArchMesh();
            Color tone = Color.Lerp(new Color(0.60f, 0.53f, 0.44f), new Color(0.64f, 0.47f, 0.31f), 0.25f + 0.5f * ArchR01());
            Color logCol = new Color(0.50f, 0.40f, 0.30f);
            int seed = 300 + index * 97;
            float plateY = F + H + 0.05f;
            float RoofBaseAt(float absZ) => plateY + ArchHutPitch * (D * 0.5f - absZ);

            // ---- Stilts: corner logs run right up to the eaves as the wall posts.
            for (int ix = -1; ix <= 1; ix++)
                for (int iz = -1; iz <= 1; iz++)
                {
                    if (ix == 0 && iz == 0) continue;
                    float x = ix * W * 0.5f, z = iz * D * 0.5f;
                    bool corner = ix != 0 && iz != 0;
                    float foot = GroundY(x, z) - 0.35f;
                    float topY = corner ? F + H + 0.14f : F - 0.07f;
                    ArchLog(am, new Vector3(x, foot, z), new Vector3(x, topY, z), corner ? 0.145f : 0.115f, corner ? 0.125f : 0.1f, ArchWoodCol(logCol), seed + ix * 7 + iz * 13, 9);
                    ArchLash(am, new Vector3(x, F - 0.19f, z), Vector3.up, corner ? 0.14f : 0.11f, 0.22f, 3.5f);
                    if (corner) ArchLash(am, new Vector3(x, F + H - 0.1f, z), Vector3.up, 0.13f, 0.24f, 3.5f);
                }

            // ---- Bearers under the floor and the floor boards.
            foreach (float z in new[] { -D * 0.5f, 0f, D * 0.5f })
                ArchPlank(am, ArchTRS(new Vector3(-W * 0.5f - 0.22f, F - 0.17f, z), Quaternion.LookRotation(Vector3.right, Vector3.up)),
                    W + 0.44f, 0.15f, 0.2f, ArchWoodCol(tone * 0.85f), 3, 0f, 0.02f);
            foreach (var (xc, w) in ArchSplit(-W * 0.5f - 0.06f, W * 0.5f + 0.06f, 0.2f, 0.015f))
                ArchPlank(am, ArchTRS(new Vector3(xc, F - 0.025f, -D * 0.5f - 0.12f), Quaternion.identity),
                    D + 0.24f, w, 0.05f, ArchWoodCol(tone), 2, ArchRange(-0.008f, 0.008f));

            // ---- Board walls. Each wall: origin at its first plank edge (floor level), running along tangent.
            var frontNails = new List<Vector2> { new Vector2(F + 0.06f, 0.025f + 0.07f), new Vector2(F + H - 0.09f, 0.025f + 0.12f) };
            // front (door), back
            ArchWallPlanks(am, new Vector3(-W * 0.5f + 0.1f, 0f, -D * 0.5f), Vector3.right, Vector3.back, W - 0.2f, F - 0.06f,
                (s, w) => F + H, true, W * 0.5f - 0.1f - 0.5f, W * 0.5f - 0.1f + 0.5f, F - 0.06f, F + 1.86f, tone, frontNails);
            ArchWallPlanks(am, new Vector3(-W * 0.5f + 0.1f, 0f, D * 0.5f), Vector3.right, Vector3.forward, W - 0.2f, F - 0.06f,
                (s, w) => F + H, false, 0f, 0f, 0f, 0f, tone, frontNails);
            // gable sides (windows); the boards run up to the roof underside
            foreach (float sx in new[] { -1f, 1f })
            {
                float z0 = -D * 0.5f + 0.1f;
                var sideNails = new List<Vector2> { new Vector2(F + 0.06f, 0.025f + 0.07f), new Vector2(F + H - 0.09f, 0.025f + 0.12f) };
                ArchWallPlanks(am, new Vector3(sx * W * 0.5f, 0f, z0), Vector3.forward, new Vector3(sx, 0f, 0f), D - 0.2f, F - 0.06f,
                    (s, w) => RoofBaseAt(Mathf.Abs(z0 + s) + w * 0.5f) - 0.03f,
                    true, D * 0.5f - 0.1f - 0.4f, D * 0.5f - 0.1f + 0.4f, F + 1.0f, F + 1.7f, tone, sideNails);
            }

            // ---- Top plates, tie beams and sill rails (outside the boards, nailed through).
            foreach (float sz in new[] { -1f, 1f })
            {
                Vector3 n = new Vector3(0f, 0f, sz);
                ArchPlank(am, ArchTRS(new Vector3(-W * 0.5f - 0.25f, F + H - 0.09f, sz * (D * 0.5f + 0.025f + 0.06f)), Quaternion.LookRotation(Vector3.right, n)),
                    W + 0.5f, 0.18f, 0.12f, ArchWoodCol(tone * 0.9f), 3, 0f, 0.02f);
                if (sz > 0f)
                    ArchPlank(am, ArchTRS(new Vector3(-W * 0.5f - 0.05f, F + 0.06f, sz * (D * 0.5f + 0.025f + 0.035f)), Quaternion.LookRotation(Vector3.right, n)),
                        W + 0.1f, 0.12f, 0.07f, ArchWoodCol(tone * 0.9f), 3);
                else
                {
                    // the front sill stops at the door
                    ArchPlank(am, ArchTRS(new Vector3(-W * 0.5f - 0.05f, F + 0.06f, -(D * 0.5f + 0.06f)), Quaternion.LookRotation(Vector3.right, n)),
                        W * 0.5f + 0.05f - 0.58f, 0.12f, 0.07f, ArchWoodCol(tone * 0.9f), 2);
                    ArchPlank(am, ArchTRS(new Vector3(0.58f, F + 0.06f, -(D * 0.5f + 0.06f)), Quaternion.LookRotation(Vector3.right, n)),
                        W * 0.5f + 0.05f - 0.58f, 0.12f, 0.07f, ArchWoodCol(tone * 0.9f), 2);
                }
            }
            foreach (float sx in new[] { -1f, 1f })
            {
                Vector3 n = new Vector3(sx, 0f, 0f);
                ArchPlank(am, ArchTRS(new Vector3(sx * (W * 0.5f + 0.025f + 0.06f), F + H - 0.09f, -D * 0.5f - 0.25f), Quaternion.LookRotation(Vector3.forward, n)),
                    D + 0.5f, 0.18f, 0.12f, ArchWoodCol(tone * 0.9f), 3, 0f, 0.02f);
                ArchPlank(am, ArchTRS(new Vector3(sx * (W * 0.5f + 0.06f), F + 0.06f, -D * 0.5f - 0.05f), Quaternion.LookRotation(Vector3.forward, n)),
                    D + 0.1f, 0.12f, 0.07f, ArchWoodCol(tone * 0.9f), 3);
            }

            ArchHutDoor(am, D, F, tone);
            foreach (float sx in new[] { -1f, 1f }) ArchHutWindow(am, sx, W, F, tone, index);
            ArchHutPorch(am, hut, D, F, tone, logCol, seed, GroundY);

            MeshObj("Hut Timber", hut, SaveMesh(am.B.ToMesh("ArchHutTimber" + index), "ArchHutTimber" + index), _archWood, Vector3.zero, Quaternion.identity, Vector3.one);

            // ---- Thick layered thatch on the existing "Roof" object (a gull perch).
            float xe = W * 0.5f + 0.5f, ze = D * 0.5f + 0.6f;
            float yE = RoofBaseAt(ze), yR = RoofBaseAt(0f);
            var th = new ArchMesh();
            float ridgeTop = ArchGableThatch(th, xe, ze, yE, yR, 0.26f, seed);
            var thatchMesh = SaveMesh(th.B.ToMesh("ArchHutThatch" + index), "ArchHutThatch" + index);
            if (roof == null) roof = MeshObj("Roof", hut, thatchMesh, _archThatch, Vector3.zero, Quaternion.identity, Vector3.one);
            roof.localPosition = Vector3.zero;
            roof.localRotation = Quaternion.identity;
            roof.localScale = Vector3.one;
            var mf = roof.GetComponent<MeshFilter>(); if (mf == null) mf = roof.gameObject.AddComponent<MeshFilter>();
            mf.sharedMesh = thatchMesh;
            var mr = roof.GetComponent<MeshRenderer>(); if (mr == null) mr = roof.gameObject.AddComponent<MeshRenderer>();
            mr.sharedMaterial = _archThatch;
            mr.shadowCastingMode = ShadowCastingMode.On;
            var rc = roof.GetComponent<MeshCollider>(); if (rc == null) rc = roof.gameObject.AddComponent<MeshCollider>();
            rc.sharedMesh = ArchRoofCollider(xe, ze, yE, ridgeTop);
            rc.convex = true;

            // Smoke now rises from a smoke hole at the ridge.
            if (smoke != null) smoke.localPosition = new Vector3(0.75f, ridgeTop + 0.05f, 0f);
        }

        /// <summary>
        /// One wall of vertical boards. Opening (in tangent metres s0..s1, heights y0..y1) splits the boards
        /// crossing it so its edges fall on board seams. nails: (height, offset out from the wall plane).
        /// </summary>
        private static void ArchWallPlanks(ArchMesh am, Vector3 origin, Vector3 tangent, Vector3 outN, float len, float bottom,
            System.Func<float, float, float> topAt, bool opening, float s0, float s1, float oy0, float oy1, Color tone, List<Vector2> nails)
        {
            var ranges = new List<(float a, float b, bool cut)>();
            if (opening) { ranges.Add((0f, s0, false)); ranges.Add((s0, s1, true)); ranges.Add((s1, len, false)); }
            else ranges.Add((0f, len, false));
            Quaternion rot = Quaternion.LookRotation(Vector3.up, outN);
            foreach (var (ra, rb, cut) in ranges)
            {
                foreach (var (sc, w) in ArchSplit(ra, rb, 0.21f, 0.006f))
                {
                    float top = topAt(sc, w);
                    var pieces = new List<Vector2>();
                    if (!cut) pieces.Add(new Vector2(bottom, top));
                    else
                    {
                        if (oy0 - bottom > 0.04f) pieces.Add(new Vector2(bottom, oy0));
                        if (top - oy1 > 0.04f) pieces.Add(new Vector2(oy1, top));
                    }
                    Color col = ArchWoodCol(tone);
                    float jit = ArchRange(-0.008f, 0.008f);
                    foreach (var pc in pieces)
                    {
                        float L = pc.y - pc.x;
                        if (L < 0.03f) continue;
                        Vector3 p = origin + tangent * sc + Vector3.up * pc.x + outN * jit;
                        ArchPlank(am, ArchTRS(p, rot), L, w, 0.05f, col, L > 1.6f ? 3 : 2, ArchRange(-0.006f, 0.006f));
                        foreach (var nl in nails)
                        {
                            if (nl.x < pc.x + 0.05f || nl.x > pc.y - 0.05f) continue;
                            foreach (float d in new[] { -0.22f, 0.22f })
                                ArchNail(am, origin + tangent * (sc + d * w) + Vector3.up * (nl.x + ArchRange(-0.02f, 0.02f)) + outN * (nl.y + 0.001f), outN);
                        }
                    }
                }
            }
        }

        private static void ArchHutDoor(ArchMesh am, float D, float F, Color tone)
        {
            Color doorTone = Color.Lerp(tone, new Color(0.56f, 0.36f, 0.22f), 0.45f);
            float zf = -D * 0.5f;
            Quaternion vert = Quaternion.LookRotation(Vector3.up, Vector3.back);
            Quaternion horiz = Quaternion.LookRotation(Vector3.right, Vector3.back);
            var boards = ArchSplit(-0.48f, 0.48f, 0.24f, 0.008f);
            foreach (var (xc, w) in boards)
                ArchPlank(am, ArchTRS(new Vector3(xc, F - 0.02f, zf + 0.005f), vert), 1.84f, w, 0.04f, ArchWoodCol(doorTone), 2);
            // ledges and a Z brace on the outside, nailed through each board
            foreach (float y in new[] { F + 0.35f, F + 1.5f })
            {
                ArchPlank(am, ArchTRS(new Vector3(-0.44f, y, zf - 0.035f), horiz), 0.88f, 0.12f, 0.03f, ArchWoodCol(doorTone * 0.92f), 2);
                foreach (var (xc, _) in boards) ArchNail(am, new Vector3(xc, y + ArchRange(-0.02f, 0.02f), zf - 0.051f), Vector3.back, 0.012f);
            }
            Vector3 b0 = new Vector3(-0.36f, F + 0.42f, zf - 0.035f), b1 = new Vector3(0.36f, F + 1.43f, zf - 0.035f);
            ArchPlank(am, ArchTRS(b0, Quaternion.LookRotation((b1 - b0).normalized, Vector3.back)), (b1 - b0).magnitude, 0.1f, 0.03f, ArchWoodCol(doorTone * 0.92f), 2);
            for (int i = 1; i <= 3; i++) ArchNail(am, Vector3.Lerp(b0, b1, i / 4f) + Vector3.back * 0.016f, Vector3.back, 0.012f);
            // iron ring pull
            ArchRing(am, new Vector3(0.3f, F + 0.95f, zf - 0.06f), Vector3.forward, 0.05f, 0.011f, 12, ArchIron, 5);
            ArchNail(am, new Vector3(0.3f, F + 0.995f, zf - 0.025f), Vector3.back, 0.018f);
            // frame
            foreach (float sx in new[] { -1f, 1f })
                ArchPlank(am, ArchTRS(new Vector3(sx * 0.57f, F - 0.06f, zf - 0.05f), vert), 2.0f, 0.13f, 0.05f, ArchWoodCol(tone * 0.85f), 2, 0f, 0.015f);
            ArchPlank(am, ArchTRS(new Vector3(-0.7f, F + 1.93f, zf - 0.05f), horiz), 1.4f, 0.14f, 0.06f, ArchWoodCol(tone * 0.85f), 2, 0f, 0.015f);
        }

        private static void ArchHutWindow(ArchMesh am, float sx, float W, float F, Color tone, int index)
        {
            Vector3 n = new Vector3(sx, 0f, 0f);
            float plane = sx * W * 0.5f;
            Quaternion vert = Quaternion.LookRotation(Vector3.up, n);
            Quaternion horiz = Quaternion.LookRotation(Vector3.forward, n);
            Color frame = ArchWoodCol(tone * 0.85f);
            float xo = plane + sx * 0.05f;
            foreach (float z in new[] { -0.46f, 0.46f })
                ArchPlank(am, ArchTRS(new Vector3(xo, F + 0.94f, z), vert), 0.82f, 0.1f, 0.05f, frame, 1, 0f, 0.012f);
            ArchPlank(am, ArchTRS(new Vector3(xo, F + 1.75f, -0.52f), horiz), 1.04f, 0.1f, 0.05f, frame, 2, 0f, 0.012f);
            ArchPlank(am, ArchTRS(new Vector3(plane + sx * 0.07f, F + 0.96f, -0.55f), horiz), 1.1f, 0.07f, 0.09f, frame, 2, 0f, 0.012f);

            // Shutters folded back against the wall, in faded paint (a different colour per hut).
            Color[] paints = { new Color(0.34f, 0.52f, 0.60f), new Color(0.56f, 0.30f, 0.26f), new Color(0.42f, 0.54f, 0.36f) };
            Color paint = Color.Lerp(paints[index % paints.Length], tone, 0.3f);
            foreach (float sz in new[] { -1f, 1f })
            {
                float zc = sz * 0.75f;
                foreach (var (z, w) in ArchSplit(zc - 0.22f, zc + 0.22f, 0.15f, 0.008f))
                    ArchPlank(am, ArchTRS(new Vector3(plane + sx * 0.06f, F + 1.0f, z), vert), 0.7f, w, 0.03f, ArchVary(paint, 0.12f), 1, 0f, 0.008f);
                foreach (float y in new[] { F + 1.15f, F + 1.55f })
                {
                    ArchPlank(am, ArchTRS(new Vector3(plane + sx * 0.0875f, y, zc - 0.22f), horiz), 0.44f, 0.07f, 0.025f, ArchVary(paint * 0.85f, 0.08f), 1, 0f, 0.006f);
                    ArchNail(am, new Vector3(plane + sx * 0.101f, y, zc), n, 0.011f);
                }
            }
            // Flower box (the existing "Flowers" sit on it).
            ArchPlank(am, ArchTRS(new Vector3(plane + sx * 0.125f, F + 0.86f, -0.45f), horiz), 0.9f, 0.18f, 0.2f, ArchWoodCol(tone), 2, 0f, 0.015f);
            foreach (float z in new[] { -0.36f, 0.36f })
                ArchNail(am, new Vector3(plane + sx * 0.226f, F + 0.86f, z), n, 0.012f);
        }

        private static void ArchHutPorch(ArchMesh am, Transform hut, float D, float F, Color tone, Color logCol, int seed, System.Func<float, float, float> groundY)
        {
            float zBack = -D * 0.5f - 0.12f, zF = -D * 0.5f - 1.15f;
            const float half = 1.3f;
            // boards across, nailed to three joists
            foreach (var (zc, w) in ArchSplit(zF, zBack, 0.2f, 0.018f))
            {
                float jx = ArchRange(-0.02f, 0.02f);
                ArchPlank(am, ArchTRS(new Vector3(-half + jx, F - 0.025f, zc), Quaternion.LookRotation(Vector3.right, Vector3.up)),
                    half * 2f, w, 0.05f, ArchWoodCol(tone), 2, ArchRange(-0.008f, 0.004f));
                foreach (float x in new[] { -1.2f, 0f, 1.2f })
                    foreach (float d in new[] { -0.25f, 0.25f })
                        ArchNail(am, new Vector3(x + jx * 0.2f, F + 0.001f, zc + d * w), Vector3.up);
            }
            foreach (float x in new[] { -1.2f, 0f, 1.2f })
                ArchPlank(am, ArchTRS(new Vector3(x, F - 0.13f, zF), Quaternion.identity), -D * 0.5f - zF, 0.1f, 0.16f, ArchWoodCol(tone * 0.85f), 2);
            float zPost = zF + 0.08f;
            ArchPlank(am, ArchTRS(new Vector3(-half - 0.12f, F - 0.31f, zPost), Quaternion.LookRotation(Vector3.right, Vector3.up)),
                half * 2f + 0.24f, 0.15f, 0.2f, ArchWoodCol(tone * 0.85f), 3, 0f, 0.02f);

            // posts (corner and stair newels) with handrails, rope-lashed at every joint
            float railTop = F + 0.92f, railMid = F + 0.5f;
            foreach (float px in new[] { -1.25f, -0.68f, 0.68f, 1.25f })
            {
                bool corner = Mathf.Abs(px) > 1f;
                ArchLog(am, new Vector3(px, groundY(px, zPost) - 0.35f, zPost), new Vector3(px, F + 1.0f, zPost), corner ? 0.1f : 0.085f, corner ? 0.088f : 0.075f,
                    ArchWoodCol(logCol), seed + (int)(px * 100f), 8);
                ArchLash(am, new Vector3(px, F - 0.31f, zPost), Vector3.up, corner ? 0.1f : 0.085f, 0.22f, 3f);
                ArchLash(am, new Vector3(px, railTop, zPost), Vector3.up, corner ? 0.09f : 0.078f, 0.12f, 2.5f);
                ArchLash(am, new Vector3(px, railMid, zPost), Vector3.up, corner ? 0.095f : 0.08f, 0.1f, 2f);
            }
            foreach (float sx in new[] { -1f, 1f })
            {
                foreach (float y in new[] { railTop, railMid })
                {
                    ArchLog(am, new Vector3(sx * 1.25f, y, zPost - 0.05f), new Vector3(sx * 1.25f, y, -D * 0.5f - 0.02f), 0.045f, 0.042f, ArchWoodCol(logCol), seed + 50, 6);
                    ArchLog(am, new Vector3(sx * 1.3f, y + 0.02f, zPost - 0.06f), new Vector3(sx * 0.63f, y + 0.02f, zPost - 0.06f), 0.042f, 0.04f, ArchWoodCol(logCol), seed + 60, 6);
                }
            }

            // stairs down to the ground
            float gFoot = groundY(0f, zF - 0.9f);
            float rise = F - gFoot;
            float gLow = Mathf.Min(Mathf.Min(groundY(-half, zF), groundY(half, zF)), Mathf.Min(groundY(-half, -D * 0.5f), groundY(half, -D * 0.5f)));
            ArchCollider(hut, "Porch Plank", new Vector3(0f, (F + gLow - 0.3f) * 0.5f, (zF + -D * 0.5f) * 0.5f), new Vector3(half * 2f, F - gLow + 0.3f, -D * 0.5f - zF));
            if (rise > 0.32f)
            {
                int steps = Mathf.Clamp(Mathf.RoundToInt(rise / 0.2f), 2, 7);
                float stepR = rise / steps;
                const float run = 0.28f;
                for (int i = 1; i < steps; i++)
                {
                    float top = F - stepR * i;
                    float zc = zF - run * (i - 0.5f);
                    foreach (float dz in new[] { -run * 0.25f, run * 0.25f })
                    {
                        ArchPlank(am, ArchTRS(new Vector3(-0.62f, top - 0.0225f, zc + dz), Quaternion.LookRotation(Vector3.right, Vector3.up)),
                            1.24f, run * 0.5f - 0.012f, 0.045f, ArchWoodCol(tone), 1, 0f, 0.01f);
                        foreach (float x in new[] { -0.6f, 0.6f }) ArchNail(am, new Vector3(x, top + 0.001f, zc + dz), Vector3.up, 0.012f);
                    }
                    ArchCollider(hut, "Step", new Vector3(0f, (top + gFoot - 0.3f) * 0.5f, zc), new Vector3(1.25f, top - gFoot + 0.3f, run));
                }
                foreach (float x in new[] { -0.64f, 0.64f })
                {
                    Vector3 a = new Vector3(x, F - 0.16f, zF + 0.02f);
                    Vector3 b = new Vector3(x, gFoot - 0.04f, zF - run * (steps - 1) - 0.08f);
                    ArchPlank(am, ArchTRS(a, Quaternion.LookRotation((b - a).normalized, Vector3.right)), (b - a).magnitude, 0.24f, 0.06f, ArchWoodCol(tone * 0.85f), 3, 0f, 0.015f);
                }
            }
        }

        private static void ArchCollider(Transform parent, string name, Vector3 localCentre, Vector3 size)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localCentre;
            go.transform.localRotation = Quaternion.identity;
            go.isStatic = true;
            go.AddComponent<BoxCollider>().size = new Vector3(Mathf.Abs(size.x), Mathf.Abs(size.y), Mathf.Abs(size.z));
        }

        private static Mesh ArchRoofCollider(float xe, float ze, float yE, float top)
        {
            var mesh = new Mesh { name = "ArchHutRoofCollider" };
            mesh.vertices = new[]
            {
                new Vector3(-xe, yE, -ze), new Vector3(xe, yE, -ze), new Vector3(xe, yE, ze), new Vector3(-xe, yE, ze),
                new Vector3(-xe, top, 0f), new Vector3(xe, top, 0f),
            };
            mesh.triangles = new[] { 0, 4, 5, 0, 5, 1, 2, 5, 4, 2, 4, 3, 0, 1, 2, 0, 2, 3, 0, 3, 4, 1, 5, 2 };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return SaveMesh(mesh, "ArchHutRoofCollider");
        }

        // =====================================================================
        // Thatch
        // =====================================================================

        /// <summary>Gable thatch with the ridge along local X; returns the height of the ridge top.</summary>
        private static float ArchGableThatch(ArchMesh am, float xe, float ze, float yE, float yR, float thick, int seed)
        {
            float rise = yR - yE;
            ArchThatchFace(am, new Vector3(-xe, yE, -ze), new Vector3(xe, yE, -ze), new Vector3(-xe, yR, 0f), new Vector3(xe, yR, 0f),
                new Vector3(0f, 1f, -1f), 7, thick, 0.12f, 0.075f, seed, true);
            ArchThatchFace(am, new Vector3(xe, yE, ze), new Vector3(-xe, yE, ze), new Vector3(xe, yR, 0f), new Vector3(-xe, yR, 0f),
                new Vector3(0f, 1f, 1f), 7, thick, 0.12f, 0.075f, seed + 7, true);

            Color soffit = new Color(0.36f, 0.28f, 0.17f);
            Color roll = Color.Lerp(ArchStrawOld, ArchStrawFresh, 0.45f);
            foreach (float s in new[] { -1f, 1f })
            {
                Vector3 n = ArchSafeN(new Vector3(0f, ze, s * rise), Vector3.up);
                Vector3 off = -n * 0.012f;
                am.FlatQuad(new Vector3(-xe, yE, s * ze) + off, new Vector3(xe, yE, s * ze) + off, new Vector3(xe, yR, 0f) + off, new Vector3(-xe, yR, 0f) + off,
                    -n, soffit, soffit, ArchC(soffit, 0.8f), ArchC(soffit, 0.8f));
                // rolled straw along both rakes (the gable edges)
                foreach (float sx in new[] { -1f, 1f })
                {
                    var pts = new List<Vector3>();
                    for (int i = 0; i <= 7; i++)
                    {
                        float t = i / 7f;
                        pts.Add(Vector3.Lerp(new Vector3(sx * (xe + 0.01f), yE, s * ze), new Vector3(sx * (xe + 0.01f), yR, 0f), t) + n * (thick * 0.62f) - new Vector3(0f, 0f, s) * 0.03f);
                    }
                    ArchTube(am, pts, null, 0.11f, 7, roll, false, true, 0.08f, 0.12f, seed + (int)(sx * 3f + s * 5f) + 40);
                }
            }

            // Ridge roll with rope bindings.
            float ry = yR + thick * 0.35f;
            const float rr = 0.21f;
            var ridge = new List<Vector3>();
            for (float x = -xe - 0.1f; x <= xe + 0.1f + 1e-3f; x += 0.16f) ridge.Add(new Vector3(x, ry, 0f));
            ArchTube(am, ridge, null, rr, 9, ArchC(roll, 0.92f), false, true, 0.07f, 0.1f, seed + 90);
            for (float x = -xe + 0.25f; x < xe - 0.1f; x += 0.6f)
                ArchRing(am, new Vector3(x, ry, 0f), Vector3.right, rr + 0.012f, 0.026f, 14, ArchRopeCol(), 4);
            return ry + rr;
        }

        /// <summary>Four-sided (hip) thatch centred on the origin; returns the height of the top knot.</summary>
        private static float ArchHipThatch(ArchMesh am, float hb, float yE, float topHalf, float yTop, float thick, int seed)
        {
            Color soffit = new Color(0.36f, 0.28f, 0.17f);
            Color roll = Color.Lerp(ArchStrawOld, ArchStrawFresh, 0.45f);
            for (int side = 0; side < 4; side++)
            {
                Vector3 ns = ArchSideN(side), tg = new Vector3(ns.z, 0f, -ns.x);
                Vector3 e0 = ns * hb - tg * hb + Vector3.up * yE, e1 = ns * hb + tg * hb + Vector3.up * yE;
                Vector3 r0 = ns * topHalf - tg * topHalf + Vector3.up * yTop, r1 = ns * topHalf + tg * topHalf + Vector3.up * yTop;
                ArchThatchFace(am, e0, e1, r0, r1, ns + Vector3.up, 6, thick, 0.1f, 0.09f, seed + side * 13, false);
                Vector3 n = Vector3.Cross(e1 - e0, r0 - e0);
                if (Vector3.Dot(n, ns + Vector3.up) < 0f) n = -n;
                n = ArchSafeN(n, Vector3.up);
                Vector3 off = -n * 0.012f;
                am.FlatQuad(e0 + off, e1 + off, r1 + off, r0 + off, -n, soffit, soffit, ArchC(soffit, 0.8f), ArchC(soffit, 0.8f));

                // hip roll over the corner seam (corner between this side and the next)
                Vector3 c = (ns + tg).normalized;
                float run = (hb - topHalf) * 1.41421f, riseH = yTop - yE;
                Vector3 hipN = ArchSafeN(c * riseH + Vector3.up * run, Vector3.up);
                var pts = new List<Vector3>();
                for (int i = 0; i <= 8; i++)
                {
                    float t = i / 8f;
                    pts.Add(Vector3.Lerp((ns + tg) * hb + Vector3.up * yE, (ns + tg) * topHalf + Vector3.up * yTop, t) + hipN * (thick * 0.6f));
                }
                ArchTube(am, pts, null, 0.12f, 7, roll, false, true, 0.08f, 0.12f, seed + side * 7 + 70);
            }
            // top knot, bound with rope
            var knot = PM.Blob(seed * 0.37f, ArchStrawFresh, ArchC(ArchStrawOld, 0.75f), 0.3f, 1);
            am.B.Append(knot, am.M * Matrix4x4.TRS(new Vector3(0f, yTop + 0.15f, 0f), Quaternion.identity, new Vector3(0.36f, 0.32f, 0.36f)), Color.white);
            ArchRing(am, new Vector3(0f, yTop + 0.04f, 0f), Vector3.up, 0.3f, 0.03f, 16, ArchRopeCol(), 4);
            return yTop + 0.15f + 0.3f;
        }

        /// <summary>
        /// One thatched face: courses of straw from the eave line (e0-e1) up to the top line (r0-r1). Each
        /// course is a bundled, bulging band whose butt ends hang raggedly over the course below; the next
        /// course up covers its tucked-in top. Smooth normals per course.
        /// </summary>
        private static void ArchThatchFace(ArchMesh am, Vector3 e0, Vector3 e1, Vector3 r0, Vector3 r1, Vector3 outHint,
            int courses, float thick, float rag, float colStep, int seed, bool capEnds)
        {
            Vector3 n = Vector3.Cross(e1 - e0, r0 - e0);
            if (Vector3.Dot(n, outHint) < 0f) n = -n;
            n = ArchSafeN(n, outHint);
            Vector3 eMid = (e0 + e1) * 0.5f, rMid = (r0 + r1) * 0.5f;
            float slopeLen = Mathf.Max(0.1f, (rMid - eMid).magnitude);
            Vector3 upSlope = (rMid - eMid) / slopeLen;
            Vector3 along = ArchSafeN(e1 - e0, Vector3.right);
            float eaveLen = (e1 - e0).magnitude;
            int cols = Mathf.Clamp(Mathf.RoundToInt(eaveLen / colStep), 6, 140);

            for (int j = 0; j < courses; j++)
            {
                bool eave = j == 0;
                float uLow = j / (float)courses;
                float uHigh = j == courses - 1 ? 1f : Mathf.Min(1f, (j + 1.6f) / courses);
                float hb = eave ? -0.03f : thick * 0.3f + j * 0.004f;
                float bundleW = 0.13f + 0.07f * ArchHash(seed, j, 1);
                float phase = ArchHash(seed, j, 2) * 10f;
                float age = Mathf.Clamp01(0.25f + 0.75f * (j + 0.5f) / courses + 0.2f * (ArchHash(seed, j, 3) - 0.5f));
                Color courseCol = Color.Lerp(ArchStrawOld, ArchStrawFresh, age);

                // Rows (eave course has an extra underside row first): butt underside, butt top, bulge, mid, tucked top.
                float[] rowT = eave ? new[] { 0.32f, 0f, 0.012f, 0.22f, 0.55f, 1f } : new[] { 0f, 0.012f, 0.22f, 0.55f, 1f };
                float[] rowCol = eave ? new[] { 0.3f, 0.46f, 1.04f, 1f, 0.86f, 0.55f } : new[] { 0.46f, 1.04f, 1f, 0.86f, 0.55f };
                float[] rowRag = eave ? new[] { 0.15f, 1f, 0.95f, 0.45f, 0.12f, 0f } : new[] { 1f, 0.95f, 0.45f, 0.12f, 0f };
                int rows = rowT.Length, butt = eave ? 1 : 0;

                int vStart = am.B.V.Count, tStart = am.B.T.Count;
                var idx = new int[rows, cols + 1];
                var pos = new Vector3[rows, cols + 1];
                for (int i = 0; i <= cols; i++)
                {
                    float x = i / (float)cols;
                    float bpos = x * eaveLen / bundleW + phase;
                    int bid = Mathf.FloorToInt(bpos);
                    float fr = bpos - bid;
                    float bump = Mathf.Pow(Mathf.Max(0f, Mathf.Sin(Mathf.PI * fr)), 0.6f);
                    float brand = ArchHash(seed + j * 31, bid, 4);
                    float ragM = rag * (0.2f + 0.8f * bump * (0.4f + 0.6f * brand)) + rag * 0.3f * (ArchHash(seed, i, j * 7 + 5) - 0.5f);
                    float bF = 0.78f + 0.22f * bump * (0.6f + 0.4f * brand);
                    float strand = 1f + 0.18f * (ArchHash(seed, i * 3 + 1, j) - 0.5f);
                    Vector3 eav = Vector3.Lerp(e0, e1, x), tl = Vector3.Lerp(r0, r1, x);
                    for (int r = 0; r < rows; r++)
                    {
                        int k = r - butt; // standard row index (-1 = eave underside)
                        float h;
                        switch (k)
                        {
                            case -1: h = -0.015f; break;
                            case 0: h = hb; break;
                            case 1: h = hb + 0.8f * thick * bF; break;
                            case 2: h = hb + 0.95f * thick * bF; break;
                            case 3: h = hb * 0.6f + 0.55f * thick * bF; break;
                            default: h = 0.012f + j * 0.004f; break;
                        }
                        float u = uLow + rowT[r] * (uHigh - uLow) - ragM * rowRag[r] / slopeLen;
                        Vector3 p = Vector3.LerpUnclamped(eav, tl, u) + n * h;
                        pos[r, i] = p;
                        idx[r, i] = am.V(p, n, ArchC(courseCol, rowCol[r] * strand));
                    }
                }
                for (int r = 0; r < rows - 1; r++)
                {
                    int k = r - butt;
                    Vector3 o = k == -1 ? (-n - upSlope) : k == 0 ? (-upSlope + n * 0.25f) : n;
                    for (int i = 0; i < cols; i++)
                    {
                        int a = idx[r, i], b = idx[r, i + 1], c = idx[r + 1, i + 1], d = idx[r + 1, i];
                        am.Tri(a, b, c, o);
                        am.Tri(a, c, d, o);
                    }
                }
                ArchSmooth(am.B, vStart, tStart);

                if (capEnds)
                {
                    foreach (int ci in new[] { 0, cols })
                    {
                        var poly = new List<Vector3>();
                        for (int r = 0; r < rows; r++) poly.Add(pos[r, ci]);
                        am.FlatPoly(poly, ci == 0 ? -along : along, ArchC(courseCol, 0.5f), ArchC(courseCol, 0.62f));
                    }
                }
            }
        }

        // =====================================================================
        // Docks
        // =====================================================================

        private static void ArchDock(Transform root, bool shrine)
        {
            var planks = new List<Transform>();
            var posts = new List<Transform>();
            Transform label = null;
            foreach (Transform c in root)
            {
                if (c.name == "DockPlank") planks.Add(c);
                else if (c.name == "DockPost") posts.Add(c);
                else if (c.name.StartsWith("Label:")) label = c;
            }
            if (planks.Count == 0) return;

            // Walk direction: landward first plank to seaward last.
            Vector3 walk = planks[planks.Count - 1].position - planks[0].position;
            walk.y = 0f;
            if (walk.sqrMagnitude < 0.01f) { walk = planks[0].forward; walk.y = 0f; }
            walk = ArchSafeN(walk, Vector3.right);
            Vector3 side = Vector3.Cross(Vector3.up, walk);
            Quaternion secRot = Quaternion.LookRotation(walk, Vector3.up);
            var am = new ArchMesh { M = root.worldToLocalMatrix };
            Color deckTone = new Color(0.62f, 0.55f, 0.45f), darkTone = new Color(0.44f, 0.36f, 0.28f);
            const float bt = 0.065f;
            float firstWalkLen = 1.3f, deckTop = planks[0].position.y;

            for (int pi = 0; pi < planks.Count; pi++)
            {
                var pl = planks[pi];
                Vector3 s = pl.lossyScale;
                Vector3 ax = pl.right * s.x, az = pl.forward * s.z;
                float sideLen = Mathf.Abs(Vector3.Dot(ax, side)) + Mathf.Abs(Vector3.Dot(az, side));
                float walkLen = Mathf.Abs(Vector3.Dot(ax, walk)) + Mathf.Abs(Vector3.Dot(az, walk));
                float top = pl.position.y + s.y * 0.5f;
                deckTop = top;
                if (pi == 0) firstWalkLen = walkLen;
                var frame = Matrix4x4.TRS(new Vector3(pl.position.x, top, pl.position.z), secRot, Vector3.one);
                float stringerX = sideLen * 0.5f - 0.3f;

                // Boards across the walkway with gaps between, nailed to two stringers.
                foreach (var (zc, w) in ArchSplit(-walkLen * 0.5f, walkLen * 0.5f, 0.2f, 0.024f))
                {
                    float L = sideLen + ArchRange(-0.04f, 0.03f), jx = ArchRange(-0.025f, 0.025f);
                    ArchPlank(am, frame * ArchTRS(new Vector3(-L * 0.5f + jx, -bt * 0.5f, zc), Quaternion.LookRotation(Vector3.right, Vector3.up)),
                        L, w, bt, ArchWoodCol(deckTone), 2, ArchRange(-0.01f, 0.004f));
                    foreach (float sx in new[] { -stringerX, stringerX })
                        foreach (float dz in new[] { -0.27f, 0.27f })
                            ArchNail(am, frame.MultiplyPoint3x4(new Vector3(sx + jx * 0.2f, 0.001f, zc + dz * w)), Vector3.up);
                }
                foreach (float sx in new[] { -stringerX, stringerX })
                    ArchPlank(am, frame * ArchTRS(new Vector3(sx, -bt - 0.08f, -walkLen * 0.5f - 0.012f), Quaternion.identity),
                        walkLen + 0.024f, 0.12f, 0.16f, ArchWoodCol(darkTone), 2, 0f, 0.015f);
                // Cap beam across the two piles.
                ArchPlank(am, frame * ArchTRS(new Vector3(-sideLen * 0.5f - 0.16f, -bt - 0.16f - 0.1f, 0f), Quaternion.LookRotation(Vector3.right, Vector3.up)),
                    sideLen + 0.32f, 0.14f, 0.2f, ArchWoodCol(darkTone), 3, 0f, 0.02f);
            }

            // Piles: the "DockPost" objects stay (gull perches) with new log meshes, rope-lashed to the cap beam.
            foreach (var post in posts)
            {
                float top = post.position.y + 0.7f, best = float.MaxValue;
                foreach (var pl in planks)
                {
                    Vector3 d = pl.position - post.position; d.y = 0f;
                    if (d.sqrMagnitude < best) { best = d.sqrMagnitude; top = pl.position.y + pl.lossyScale.y * 0.5f; }
                }
                float topRel = top - post.position.y;
                var pm = new ArchMesh();
                int sd = _archRng.Next(100000);
                ArchLog(pm, new Vector3(0f, -1.8f, 0f), new Vector3(0f, topRel + 0.42f, 0f), 0.125f, 0.11f, ArchWoodCol(new Color(0.52f, 0.46f, 0.38f)), sd, 9,
                    new Color(0.26f, 0.29f, 0.22f), 0.15f - post.position.y);
                ArchLash(pm, new Vector3(0f, topRel - bt - 0.16f - 0.1f, 0f), Vector3.up, 0.12f, 0.3f, 4.5f);
                ArchRing(pm, new Vector3(0f, topRel + 0.24f, 0f), Vector3.up, 0.135f, 0.022f, 12, ArchRopeCol(), 4);
                var mesh = SaveMesh(pm.B.ToMesh("ArchDockPost"), "ArchDockPost");
                post.localRotation = Quaternion.identity;
                post.localScale = Vector3.one;
                var mf = post.GetComponent<MeshFilter>(); if (mf == null) mf = post.gameObject.AddComponent<MeshFilter>();
                mf.sharedMesh = mesh;
                var mr = post.GetComponent<MeshRenderer>(); if (mr == null) mr = post.gameObject.AddComponent<MeshRenderer>();
                mr.sharedMaterial = _archWood;
                post.gameObject.isStatic = true;
            }

            // Sagging rope between the piles along each side.
            var bySide = new Dictionary<int, List<Transform>>();
            foreach (var p in posts)
            {
                int sgn = Vector3.Dot(p.position - planks[0].position, side) >= 0f ? 1 : -1;
                if (!bySide.TryGetValue(sgn, out var list)) { list = new List<Transform>(); bySide[sgn] = list; }
                list.Add(p);
            }
            foreach (var kv in bySide)
            {
                var list = kv.Value;
                list.Sort((x, y) => Vector3.Dot(x.position, walk).CompareTo(Vector3.Dot(y.position, walk)));
                for (int i = 0; i + 1 < list.Count; i++)
                {
                    Vector3 a = list[i].position, b = list[i + 1].position;
                    a.y = deckTop + 0.24f; b.y = deckTop + 0.24f;
                    if (Vector3.Distance(a, b) > 3f || Vector3.Distance(a, b) < 0.3f) continue;
                    var pts = new List<Vector3>();
                    for (int k = 0; k <= 9; k++)
                    {
                        float t = k / 9f;
                        pts.Add(Vector3.Lerp(a, b, t) - Vector3.up * (0.4f * t * (1f - t)));
                    }
                    ArchTube(am, pts, null, 0.02f, 4, ArchRopeCol(), false, false, 0.18f, 0.03f, _archRng.Next(100000));
                }
            }

            MeshObj("Dock Boards", root, SaveMesh(am.B.ToMesh("ArchDock"), "ArchDock"), _archWood, Vector3.zero, Quaternion.identity, Vector3.one);
            foreach (var pl in planks) ArchStrip(pl); // the box colliders stay, still named "DockPlank"

            // A carved sign by the landward end, beside the path.
            Vector3 landEnd = planks[0].position - walk * (firstWalkLen * 0.5f);
            Vector3 sp = landEnd - walk * 1.3f + side * 1.75f;
            Vector3 g = ArchGroundAt(sp);
            for (int k = 0; k < 12 && g.y < 0.25f; k++) { sp -= walk * 0.5f; g = ArchGroundAt(sp); }
            if (shrine)
            {
                ArchSignBoard(root, g, walk, "Shrine Isle");
                if (label != null) label.gameObject.SetActive(false); // the carved sign replaces the floating label
            }
            else ArchSignBoard(root, g, -walk, "Boat Mooring");
        }

        // =====================================================================
        // Lookout tower
        // =====================================================================

        private static void ArchTower(Transform tower)
        {
            float deckTop = 6f, half = 1.7f, ringY = 2.7f, roofBase = 8.3f;
            bool haveRing = false;
            Transform roof = null;
            Ladder ladder = null;
            var feet = new List<Vector3>();
            var braces = new List<(Vector3 a, Vector3 b)>();
            var kids = new List<Transform>();
            foreach (Transform c in tower) kids.Add(c);
            foreach (var c in kids)
            {
                switch (c.name)
                {
                    case "Post":
                        feet.Add(c.localPosition - Vector3.up * c.localScale.y);
                        ArchStrip(c); // the capsule collider stays
                        break;
                    case "Platform":
                        deckTop = c.localPosition.y + c.localScale.y * 0.5f;
                        half = c.localScale.x * 0.5f;
                        ArchStrip(c);
                        break;
                    case "Ring Beam":
                        if (!haveRing) { ringY = c.localPosition.y; haveRing = true; }
                        ArchStrip(c);
                        break;
                    case "Brace":
                    {
                        Vector3 d = c.localRotation * Vector3.up * (c.localScale.y * 0.5f);
                        braces.Add((c.localPosition - d, c.localPosition + d));
                        ArchStrip(c);
                        break;
                    }
                    case "Beam": case "Rail": case "Baluster":
                        ArchStrip(c);
                        break;
                    case "Roof":
                        roof = c;
                        roofBase = c.localPosition.y;
                        break;
                    case "Ladder":
                        ladder = c.GetComponent<Ladder>();
                        break;
                }
            }

            var am = new ArchMesh();
            Color logCol = new Color(0.52f, 0.42f, 0.32f), tone = new Color(0.62f, 0.54f, 0.44f);
            int sd = 900;
            float inset = 1.55f;
            foreach (var f in feet)
            {
                inset = Mathf.Max(Mathf.Abs(f.x), Mathf.Abs(f.z));
                ArchLog(am, f, new Vector3(f.x, roofBase + 0.05f, f.z), 0.15f, 0.12f, ArchWoodCol(logCol), sd++, 9);
                ArchLash(am, new Vector3(f.x, deckTop - 0.33f, f.z), Vector3.up, 0.14f, 0.42f, 5f);
                ArchLash(am, new Vector3(f.x, ringY, f.z), Vector3.up, 0.14f, 0.3f, 3.5f);
                ArchLash(am, new Vector3(f.x, roofBase - 0.12f, f.z), Vector3.up, 0.125f, 0.26f, 3.5f);
            }

            // Deck: boards with gaps on three joists, carried by two beams lashed to the posts.
            float joistY = deckTop - 0.06f - 0.09f, beamY = deckTop - 0.06f - 0.18f - 0.09f;
            foreach (float x in new[] { -inset, 0f, inset })
                ArchPlank(am, ArchTRS(new Vector3(x, joistY, -half - 0.1f), Quaternion.identity), half * 2f + 0.2f, 0.14f, 0.18f, ArchWoodCol(tone * 0.85f), 3, 0f, 0.02f);
            foreach (float z in new[] { -inset, inset })
                ArchPlank(am, ArchTRS(new Vector3(-half - 0.15f, beamY, z), Quaternion.LookRotation(Vector3.right, Vector3.up)), half * 2f + 0.3f, 0.15f, 0.18f, ArchWoodCol(tone * 0.85f), 3, 0f, 0.02f);
            foreach (var (zc, w) in ArchSplit(-half, half, 0.2f, 0.02f))
            {
                float jx = ArchRange(-0.02f, 0.02f);
                ArchPlank(am, ArchTRS(new Vector3(-half - 0.02f + jx, deckTop - 0.03f, zc), Quaternion.LookRotation(Vector3.right, Vector3.up)),
                    half * 2f + 0.04f, w, 0.06f, ArchWoodCol(tone), 2, ArchRange(-0.008f, 0.004f));
                foreach (float x in new[] { -inset, 0f, inset })
                    foreach (float d in new[] { -0.25f, 0.25f })
                        ArchNail(am, new Vector3(x + jx * 0.2f, deckTop + 0.001f, zc + d * w), Vector3.up);
            }

            // Ring beams and the roof plate: poles lashed to the outside of the posts.
            foreach (var (y, r) in new[] { (ringY, 0.065f), (roofBase - 0.12f, 0.07f) })
                for (int s = -1; s <= 1; s += 2)
                {
                    float o = inset + 0.15f + r;
                    ArchLog(am, new Vector3(-inset - 0.32f, y + 0.045f, s * o), new Vector3(inset + 0.32f, y + 0.045f, s * o), r, r * 0.92f, ArchWoodCol(logCol), sd++, 7);
                    ArchLog(am, new Vector3(s * o, y - 0.045f, -inset - 0.32f), new Vector3(s * o, y - 0.045f, inset + 0.32f), r, r * 0.92f, ArchWoodCol(logCol), sd++, 7);
                }

            // X braces: poles outside the ring beams, bound at both ends.
            foreach (var (a, b) in braces)
            {
                Vector3 mid = (a + b) * 0.5f;
                Vector3 o = Mathf.Abs(mid.x) > Mathf.Abs(mid.z) ? new Vector3(Mathf.Sign(mid.x), 0f, 0f) : new Vector3(0f, 0f, Mathf.Sign(mid.z));
                Vector3 off = o * 0.32f;
                Vector3 dir = ArchSafeN(b - a, Vector3.up);
                ArchLog(am, a + off - dir * 0.1f, b + off + dir * 0.1f, 0.055f, 0.05f, ArchWoodCol(logCol), sd++, 7);
                ArchLash(am, a + off + dir * 0.1f, dir, 0.055f, 0.1f, 2f, 0.014f);
                ArchLash(am, b + off - dir * 0.1f, dir, 0.05f, 0.1f, 2f, 0.014f);
            }

            // Railing: pole rails lashed to slim balusters, with the ladder gap on side 0 (-Z).
            const float gap = 0.45f;
            for (int side = 0; side < 4; side++)
            {
                Vector3 n = ArchSideN(side), tg = new Vector3(n.z, 0f, -n.x);
                Vector3 edge = n * (half - 0.04f);
                var segs = side == 0 ? new[] { new Vector2(-half, -gap), new Vector2(gap, half) } : new[] { new Vector2(-half, half) };
                foreach (var sg in segs)
                {
                    foreach (float hy in new[] { 0.95f, 0.5f })
                        ArchLog(am, edge + n * 0.065f + tg * sg.x + Vector3.up * (deckTop + hy), edge + n * 0.065f + tg * sg.y + Vector3.up * (deckTop + hy),
                            0.045f, 0.042f, ArchWoodCol(logCol), sd++, 6);
                    int balusters = Mathf.Max(1, Mathf.RoundToInt((sg.y - sg.x) / 0.55f));
                    for (int bI = 0; bI <= balusters; bI++)
                    {
                        Vector3 bp = edge + tg * Mathf.Lerp(sg.x, sg.y, bI / (float)balusters) + Vector3.up * deckTop;
                        ArchLog(am, bp, bp + Vector3.up * 1.02f, 0.032f, 0.03f, ArchWoodCol(logCol), sd++, 6);
                        ArchLash(am, bp + Vector3.up * 0.95f + n * 0.03f, Vector3.up, 0.045f, 0.08f, 2f, 0.013f);
                    }
                }
            }

            MeshObj("Tower Timber", tower, SaveMesh(am.B.ToMesh("ArchTower"), "ArchTower"), _archWood, Vector3.zero, Quaternion.identity, Vector3.one);

            // Hip thatch on the existing "Roof" (a gull perch), built in its own space at the roof base.
            if (roof != null)
            {
                var th = new ArchMesh();
                ArchHipThatch(th, half + 0.45f, -0.5f, 0.14f, 1.55f, 0.24f, 777);
                var mf = roof.GetComponent<MeshFilter>(); if (mf == null) mf = roof.gameObject.AddComponent<MeshFilter>();
                mf.sharedMesh = SaveMesh(th.B.ToMesh("ArchTowerThatch"), "ArchTowerThatch");
                var mr = roof.GetComponent<MeshRenderer>(); if (mr == null) mr = roof.gameObject.AddComponent<MeshRenderer>();
                mr.sharedMaterial = _archThatch;
                roof.localRotation = Quaternion.identity;
                roof.localScale = Vector3.one;
            }

            if (ladder != null) ArchLadder(ladder);
        }

        /// <summary>Log rails and rungs, every rung lashed to both rails (same footprint as the old ladder mesh).</summary>
        private static void ArchLadder(Ladder ladder)
        {
            var meshT = ladder.transform.Find("Ladder Mesh");
            if (meshT == null) return;
            var am = new ArchMesh();
            am.M = meshT.worldToLocalMatrix * ladder.transform.localToWorldMatrix; // ladder-local geometry
            float h = ladder.height, w = ladder.width, railH = h + 0.9f;
            Color col = new Color(0.56f, 0.45f, 0.33f);
            int sd = 1300;
            foreach (float s in new[] { -1f, 1f })
                ArchLog(am, new Vector3(s * w * 0.5f, -0.05f, -0.06f), new Vector3(s * w * 0.5f, railH, -0.06f), 0.045f, 0.04f, ArchWoodCol(col), sd++, 7);
            for (float y = 0.3f; y < h + 0.05f; y += 0.3f)
            {
                ArchLog(am, new Vector3(-w * 0.5f - 0.05f, y, -0.06f), new Vector3(w * 0.5f + 0.05f, y, -0.06f), 0.026f, 0.026f, ArchWoodCol(col), sd++, 6);
                foreach (float s in new[] { -1f, 1f })
                    ArchLash(am, new Vector3(s * w * 0.5f, y, -0.06f), Vector3.up, 0.045f, 0.075f, 2f, 0.012f);
            }
            var mf = meshT.GetComponent<MeshFilter>(); if (mf == null) mf = meshT.gameObject.AddComponent<MeshFilter>();
            mf.sharedMesh = SaveMesh(am.B.ToMesh("ArchLadder"), "ArchLadder");
            var mr = meshT.GetComponent<MeshRenderer>(); if (mr == null) mr = meshT.gameObject.AddComponent<MeshRenderer>();
            mr.sharedMaterial = _archWood;
        }

        private static Vector3 ArchSideN(int side)
        {
            switch (side)
            {
                case 0: return Vector3.back;
                case 1: return Vector3.right;
                case 2: return Vector3.forward;
                default: return Vector3.left;
            }
        }

        // =====================================================================
        // Signs
        // =====================================================================

        private static void ArchVillageSignpost(IslandGenerator gen, Transform island, Transform parent)
        {
            Vector3 at = Ground(gen, island, new Vector3(1.2f, 0f, -27.4f));
            var arms = new List<(string text, Vector3 dir)>();
            void Arm(string text, string objName)
            {
                var go = GameObject.Find(objName);
                if (go == null) return;
                Vector3 d = ArchCentre(go.transform) - at;
                d.y = 0f;
                if (d.sqrMagnitude < 1f) return;
                arms.Add((text, d.normalized));
            }
            Arm("Dock", "Dock");
            Arm("Lookout", "Lookout Tower");
            Arm("Singing Stone", "Singing Stone");
            if (arms.Count == 0) return;
            ArchFingerpost(parent, at, arms);
        }

        /// <summary>Where a place is: a dock's planks (its root sits at the origin), otherwise its position.</summary>
        private static Vector3 ArchCentre(Transform t)
        {
            Vector3 sum = Vector3.zero;
            int n = 0;
            foreach (Transform c in t)
                if (c.name == "DockPlank") { sum += c.position; n++; }
            return n > 0 ? sum / n : t.position;
        }

        /// <summary>A post with pointed arm boards, each carved with a place name, pointing at it.</summary>
        private static void ArchFingerpost(Transform parent, Vector3 ground, List<(string text, Vector3 dir)> arms)
        {
            var root = new GameObject("Signpost: Village").transform;
            if (parent != null) root.SetParent(parent, true);
            root.position = ground;
            root.rotation = Quaternion.identity;
            root.gameObject.isStatic = true;
            var am = new ArchMesh();
            ArchLog(am, new Vector3(0f, -0.4f, 0f), new Vector3(0f, 2.45f, 0f), 0.09f, 0.08f, ArchWoodCol(new Color(0.5f, 0.41f, 0.31f)), 2001, 9);
            ArchLash(am, new Vector3(0f, 2.3f, 0f), Vector3.up, 0.08f, 0.1f, 2.5f);
            Color[] paints = { new Color(0.86f, 0.79f, 0.64f), new Color(0.80f, 0.70f, 0.54f), new Color(0.84f, 0.76f, 0.58f) };
            float y = 2.08f;
            const float t = 0.045f, tip = 0.16f, letterH = 0.12f;
            for (int i = 0; i < arms.Count; i++)
            {
                var (text, dir) = arms[i];
                float L = Mathf.Max(0.75f, text.Length * 0.56f * letterH + 0.3f + tip);
                Quaternion rot = Quaternion.LookRotation(Vector3.Cross(dir, Vector3.up), Vector3.up); // local +X points at the place
                var frame = ArchTRS(new Vector3(0f, y, 0f), rot);
                var poly = new[] { new Vector2(-0.14f, -0.11f), new Vector2(L - tip, -0.11f), new Vector2(L, 0f), new Vector2(L - tip, 0.11f), new Vector2(-0.14f, 0.11f) };
                ArchSlab(am, frame, poly, t, ArchVary(paints[i % paints.Length], 0.06f));
                var saved = am.M;
                am.M = saved * frame;
                foreach (float v in new[] { -0.055f, 0.055f })
                {
                    ArchNail(am, new Vector3(-0.06f, v, -t * 0.5f), Vector3.back, 0.013f);
                    ArchNail(am, new Vector3(-0.06f, v, t * 0.5f), Vector3.forward, 0.013f);
                }
                am.M = saved;
                float uc = (-0.14f + L - tip) * 0.5f;
                Quaternion wr = root.rotation * rot;
                ArchCarve(root, text, root.TransformPoint(frame.MultiplyPoint3x4(new Vector3(uc, 0f, -t * 0.5f - 0.004f))), wr, letterH);
                ArchCarve(root, text, root.TransformPoint(frame.MultiplyPoint3x4(new Vector3(uc, 0f, t * 0.5f + 0.004f))), wr * Quaternion.Euler(0f, 180f, 0f), letterH);
                y -= 0.3f;
            }
            MeshObj("Sign Timber", root, SaveMesh(am.B.ToMesh("ArchFingerpost"), "ArchFingerpost"), _archWood, Vector3.zero, Quaternion.identity, Vector3.one);
            var cap = root.gameObject.AddComponent<CapsuleCollider>();
            cap.center = new Vector3(0f, 1.1f, 0f);
            cap.height = 2.3f;
            cap.radius = 0.12f;
        }

        /// <summary>A two-post sign board, carved on both faces. faceN is the way the front faces.</summary>
        private static void ArchSignBoard(Transform parent, Vector3 ground, Vector3 faceN, string text)
        {
            faceN.y = 0f;
            faceN = ArchSafeN(faceN, Vector3.forward);
            var root = new GameObject("Signpost: " + text).transform;
            if (parent != null) root.SetParent(parent, true);
            root.position = ground;
            root.rotation = Quaternion.LookRotation(-faceN, Vector3.up); // local -Z is the front
            root.gameObject.isStatic = true;
            const float letterH = 0.15f, boardY = 1.2f, boardH = 0.34f, t = 0.05f;
            float L = Mathf.Max(0.9f, text.Length * 0.56f * letterH + 0.35f);
            var am = new ArchMesh();
            Color post = new Color(0.5f, 0.41f, 0.31f), board = new Color(0.78f, 0.68f, 0.52f);
            foreach (float s in new[] { -1f, 1f })
            {
                float x = s * (L * 0.5f + 0.07f);
                ArchLog(am, new Vector3(x, -0.4f, 0f), new Vector3(x, 1.62f, 0f), 0.075f, 0.065f, ArchWoodCol(post), 2100 + (int)s, 8);
                ArchLash(am, new Vector3(x, boardY + 0.1f, 0f), Vector3.up, 0.07f, 0.12f, 2.5f);
                ArchLash(am, new Vector3(x, boardY - 0.1f, 0f), Vector3.up, 0.07f, 0.12f, 2.5f);
            }
            for (int i = 0; i < 2; i++)
            {
                float yc = boardY - boardH * 0.25f + i * boardH * 0.5f;
                ArchPlank(am, ArchTRS(new Vector3(-L * 0.5f - 0.08f, yc, 0f), Quaternion.LookRotation(Vector3.right, Vector3.back)),
                    L + 0.16f, boardH * 0.5f - 0.008f, t, ArchVary(board, 0.06f), 2, 0f, 0.01f);
                foreach (float s in new[] { -1f, 1f })
                    ArchNail(am, new Vector3(s * (L * 0.5f + 0.02f), yc, -t * 0.5f - 0.001f), Vector3.back, 0.013f);
            }
            MeshObj("Sign Timber", root, SaveMesh(am.B.ToMesh("ArchSignBoard"), "ArchSignBoard"), _archWood, Vector3.zero, Quaternion.identity, Vector3.one);
            ArchCarve(root, text, root.TransformPoint(new Vector3(0f, boardY, -t * 0.5f - 0.004f)), root.rotation, letterH);
            ArchCarve(root, text, root.TransformPoint(new Vector3(0f, boardY, t * 0.5f + 0.004f)), root.rotation * Quaternion.Euler(0f, 180f, 0f), letterH);
            var bc = root.gameObject.AddComponent<BoxCollider>();
            bc.center = new Vector3(0f, 0.8f, 0f);
            bc.size = new Vector3(L + 0.35f, 1.6f, 0.2f);
        }

        /// <summary>Dark carved lettering (a fixed, depth-tested TextMesh), read from its local -Z side.</summary>
        private static void ArchCarve(Transform parent, string text, Vector3 worldPos, Quaternion worldRot, float letterH)
        {
            var go = new GameObject("Carved Text: " + text);
            go.transform.SetParent(parent, true);
            go.transform.position = worldPos;
            go.transform.rotation = worldRot;
            var tm = go.AddComponent<TextMesh>();
            tm.text = text;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            tm.fontSize = 64;
            tm.characterSize = letterH / (64f * 0.1f);
            tm.color = new Color(0.22f, 0.13f, 0.07f);
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var r = go.GetComponent<MeshRenderer>();
            if (font != null)
            {
                tm.font = font;
                r.sharedMaterial = _archText != null && _archText.shader != null && _archText.shader.name == "GodsRhythm/WorldText" ? _archText : font.material;
            }
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
        }

        /// <summary>Convex polygon (u,v in the frame's XY) extruded t along Z, flat shaded.</summary>
        private static void ArchSlab(ArchMesh am, Matrix4x4 frame, Vector2[] poly, float t, Color col)
        {
            var saved = am.M;
            am.M = saved * frame;
            int n = poly.Length;
            var front = new List<Vector3>(); var back = new List<Vector3>();
            Vector2 cen = Vector2.zero;
            foreach (var p in poly) { front.Add(new Vector3(p.x, p.y, -t * 0.5f)); back.Add(new Vector3(p.x, p.y, t * 0.5f)); cen += p; }
            cen /= n;
            am.FlatPoly(front, Vector3.back, ArchC(col, 0.95f), col);
            am.FlatPoly(back, Vector3.forward, ArchC(col, 0.9f), ArchC(col, 0.95f));
            for (int i = 0; i < n; i++)
            {
                Vector2 a = poly[i], b = poly[(i + 1) % n];
                Vector2 e = b - a;
                Vector2 en = new Vector2(e.y, -e.x);
                if (Vector2.Dot(en, (a + b) * 0.5f - cen) < 0f) en = -en;
                Color sc = ArchC(col, 0.78f);
                am.FlatQuad(front[i], front[(i + 1) % n], back[(i + 1) % n], back[i], new Vector3(en.x, en.y, 0f), sc, sc, sc, sc);
            }
            am.M = saved;
        }

        /// <summary>Highest island surface (any IslandGenerator) under a world point.</summary>
        private static Vector3 ArchGroundAt(Vector3 world)
        {
            float best = float.MinValue;
            foreach (var g in Object.FindObjectsByType<IslandGenerator>(FindObjectsSortMode.None))
            {
                Vector3 l = g.transform.InverseTransformPoint(world);
                float h = g.HeightAt(l.x, l.z);
                Vector3 w = g.transform.TransformPoint(new Vector3(l.x, h, l.z));
                if (w.y > best) best = w.y;
            }
            if (best == float.MinValue) best = 0f;
            return new Vector3(world.x, best, world.z);
        }

        // =====================================================================
        // Mesh helpers
        // =====================================================================

        /// <summary>Builder with a current local frame (rigid: rotation and translation only).</summary>
        private sealed class ArchMesh
        {
            public readonly B B = new B();
            public Matrix4x4 M = Matrix4x4.identity;

            public int V(Vector3 p, Vector3 n, Color c) => B.Add(M.MultiplyPoint3x4(p), ArchSafeN(M.MultiplyVector(n), Vector3.up), c);

            /// <summary>Triangle wound so that it faces along outward (given in the current frame).</summary>
            public void Tri(int a, int b, int c, Vector3 outward)
            {
                Vector3 o = M.MultiplyVector(outward);
                Vector3 fn = Vector3.Cross(B.V[b] - B.V[a], B.V[c] - B.V[a]);
                if (Vector3.Dot(fn, o) < 0f) B.Tri(a, c, b); else B.Tri(a, b, c);
            }

            /// <summary>Triangle wound to agree with its vertices' outward normals.</summary>
            public void TriN(int a, int b, int c)
            {
                Vector3 o = B.N[a] + B.N[b] + B.N[c];
                Vector3 fn = Vector3.Cross(B.V[b] - B.V[a], B.V[c] - B.V[a]);
                if (Vector3.Dot(fn, o) < 0f) B.Tri(a, c, b); else B.Tri(a, b, c);
            }

            public void FlatQuad(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, Vector3 outward, Color c0, Color c1, Color c2, Color c3)
            {
                Vector3 n = Vector3.Cross(p1 - p0, p2 - p0) + Vector3.Cross(p2 - p0, p3 - p0);
                if (Vector3.Dot(n, outward) < 0f) n = -n;
                n = ArchSafeN(n, outward);
                int a = V(p0, n, c0), b = V(p1, n, c1), c = V(p2, n, c2), d = V(p3, n, c3);
                Tri(a, b, c, n);
                Tri(a, c, d, n);
            }

            /// <summary>Flat polygon fanned from its centroid.</summary>
            public void FlatPoly(IList<Vector3> pts, Vector3 outward, Color rim, Color centre)
            {
                int count = pts.Count;
                if (count < 3) return;
                Vector3 cen = Vector3.zero;
                for (int i = 0; i < count; i++) cen += pts[i];
                cen /= count;
                Vector3 n = Vector3.zero;
                for (int i = 0; i < count; i++) n += Vector3.Cross(pts[i] - cen, pts[(i + 1) % count] - cen);
                if (Vector3.Dot(n, outward) < 0f) n = -n;
                n = ArchSafeN(n, outward);
                int ci = V(cen, n, centre);
                int first = B.V.Count;
                for (int i = 0; i < count; i++) V(pts[i], n, rim);
                for (int i = 0; i < count; i++) Tri(ci, first + i, first + (i + 1) % count, n);
            }
        }

        private static Matrix4x4 ArchTRS(Vector3 p, Quaternion r) => Matrix4x4.TRS(p, r, Vector3.one);

        /// <summary>
        /// A board along local +Z (0..len), width on X, thickness on Y (the show face is +Y). Chamfered
        /// edges, split along its length, the show face in three grain strips of slightly different tone,
        /// darker weathered ends and end grain. bow lifts the middle (a warped board).
        /// </summary>
        private static void ArchPlank(ArchMesh am, Matrix4x4 frame, float len, float w, float t, Color col, int segs = 2, float bow = 0f, float bevel = 0.012f)
        {
            if (len < 0.01f || w < 0.005f || t < 0.005f) return;
            var saved = am.M;
            am.M = saved * frame;
            float hw = w * 0.5f, ht = t * 0.5f, e = Mathf.Min(bevel, Mathf.Min(hw, ht) * 0.45f);
            var P = new[]
            {
                new Vector2(-hw + e, ht), new Vector2(hw - e, ht), new Vector2(hw, ht - e), new Vector2(hw, -ht + e),
                new Vector2(hw - e, -ht), new Vector2(-hw + e, -ht), new Vector2(-hw, -ht + e), new Vector2(-hw, ht - e),
            };
            float[] faceShade = { 1f, 0.95f, 0.86f, 0.8f, 0.7f, 0.8f, 0.86f, 0.95f };
            float[] grain = { 1f + ArchRange(-0.09f, 0.09f), 1f + ArchRange(-0.09f, 0.09f), 1f + ArchRange(-0.09f, 0.09f) };
            float sd = ArchRange(0f, 100f);
            segs = Mathf.Max(1, segs);
            float Bow(float z) => bow * Mathf.Sin(Mathf.PI * Mathf.Clamp01(z / len));
            Color Shade(float z, float f)
            {
                float edge = Mathf.Min(z, len - z);
                float endF = Mathf.Lerp(0.8f, 1f, Mathf.Clamp01(edge / 0.15f));
                float mot = 1f + 0.06f * Mathf.Sin(z * 6.3f + sd) + 0.04f * Mathf.Sin(z * 15.7f + sd * 0.37f);
                return ArchC(col, f * endF * mot);
            }
            for (int k = 0; k < 8; k++)
            {
                Vector2 a = P[k], b = P[(k + 1) % 8];
                Vector2 mid = (a + b) * 0.5f;
                Vector3 outw = new Vector3(mid.x, mid.y, 0f);
                int strips = k == 0 ? 3 : 1;
                for (int s = 0; s < segs; s++)
                {
                    float z0 = len * s / segs, z1 = len * (s + 1) / segs;
                    float y0 = Bow(z0), y1 = Bow(z1);
                    for (int st = 0; st < strips; st++)
                    {
                        Vector2 sa = Vector2.Lerp(a, b, st / (float)strips), sb = Vector2.Lerp(a, b, (st + 1) / (float)strips);
                        float f = faceShade[k] * (k == 0 ? grain[st] : 1f);
                        Color c0 = Shade(z0, f), c1 = Shade(z1, f);
                        am.FlatQuad(new Vector3(sa.x, sa.y + y0, z0), new Vector3(sb.x, sb.y + y0, z0), new Vector3(sb.x, sb.y + y1, z1), new Vector3(sa.x, sa.y + y1, z1),
                            outw, c0, c0, c1, c1);
                    }
                }
            }
            var cap0 = new Vector3[8];
            var cap1 = new Vector3[8];
            float yEnd = Bow(len);
            for (int k = 0; k < 8; k++)
            {
                cap0[k] = new Vector3(P[k].x, P[k].y, 0f);
                cap1[k] = new Vector3(P[k].x, P[k].y + yEnd, len);
            }
            am.FlatPoly(cap0, Vector3.back, ArchC(col, 0.6f), ArchC(col, 0.72f));
            am.FlatPoly(cap1, Vector3.forward, ArchC(col, 0.6f), ArchC(col, 0.72f));
            am.M = saved;
        }

        /// <summary>A round pole from a to b (tapering r0 to r1) with grain streaks and end grain. An optional
        /// wet colour takes over below wetY (in the same frame), for piles standing in the sea.</summary>
        private static void ArchLog(ArchMesh am, Vector3 a, Vector3 b, float r0, float r1, Color col, int seed, int sides = 8, Color? wet = null, float wetY = float.MinValue)
        {
            Vector3 axis = b - a;
            float L = axis.magnitude;
            if (L < 0.01f) return;
            Vector3 d = axis / L;
            ArchBasis(d, out Vector3 u, out Vector3 v);
            int rings = Mathf.Clamp(Mathf.CeilToInt(L / 0.45f), 1, 14);
            var idx = new int[rings + 1, sides];
            var ring = new Vector3[rings + 1, sides];
            for (int j = 0; j <= rings; j++)
            {
                float t = j / (float)rings;
                Vector3 c = a + axis * t;
                float r = Mathf.Lerp(r0, r1, t);
                float ringMot = 1f + 0.07f * (ArchHash(seed, j, 3) - 0.5f) * 2f;
                Color baseC = col;
                if (wet.HasValue) baseC = Color.Lerp(col, wet.Value, Mathf.Clamp01((wetY - c.y) / 0.25f + 0.5f));
                for (int i = 0; i < sides; i++)
                {
                    float ang = i / (float)sides * Mathf.PI * 2f;
                    Vector3 dir = u * Mathf.Cos(ang) + v * Mathf.Sin(ang);
                    float bump = 1f + 0.05f * (ArchHash(seed, i, j + 7) - 0.5f) * 2f;
                    float streak = 1f + 0.1f * (ArchHash(seed + 17, i, 1) - 0.5f) * 2f;
                    ring[j, i] = c + dir * r * bump;
                    idx[j, i] = am.V(ring[j, i], dir, ArchC(baseC, ringMot * streak));
                }
            }
            for (int j = 0; j < rings; j++)
                for (int i = 0; i < sides; i++)
                {
                    int i2 = (i + 1) % sides;
                    am.TriN(idx[j, i], idx[j, i2], idx[j + 1, i2]);
                    am.TriN(idx[j, i], idx[j + 1, i2], idx[j + 1, i]);
                }
            var cap0 = new List<Vector3>(); var cap1 = new List<Vector3>();
            for (int i = 0; i < sides; i++) { cap0.Add(ring[0, i]); cap1.Add(ring[rings, i]); }
            Color c0 = wet.HasValue && a.y < wetY ? wet.Value : col;
            am.FlatPoly(cap0, -d, ArchC(c0, 0.7f), ArchC(c0, 1.05f));
            am.FlatPoly(cap1, d, ArchC(col, 0.7f), ArchC(col, 1.05f));
        }

        /// <summary>Tube through points. pref (optional) gives each ring's preferred normal direction (keeps
        /// helices and rings untwisted); otherwise frames are parallel-transported.</summary>
        private static void ArchTube(ArchMesh am, List<Vector3> pts, List<Vector3> pref, float radius, int sides, Color col, bool closed, bool caps, float stripe, float lump, int seed)
        {
            int n = pts.Count;
            if (n < 2 || sides < 3) return;
            var T = new Vector3[n];
            for (int i = 0; i < n; i++)
            {
                Vector3 prev = closed ? pts[(i - 1 + n) % n] : pts[Mathf.Max(0, i - 1)];
                Vector3 next = closed ? pts[(i + 1) % n] : pts[Mathf.Min(n - 1, i + 1)];
                T[i] = ArchSafeN(next - prev, i > 0 ? T[i - 1] : Vector3.forward);
            }
            var idx = new int[n, sides];
            var ringPos = new Vector3[n, sides];
            Vector3 N = Vector3.zero;
            for (int i = 0; i < n; i++)
            {
                Vector3 Ni;
                if (pref != null) Ni = pref[i] - T[i] * Vector3.Dot(pref[i], T[i]);
                else if (i == 0) ArchBasis(T[0], out Ni, out _);
                else Ni = N - T[i] * Vector3.Dot(N, T[i]);
                if (Ni.sqrMagnitude < 1e-8f) ArchBasis(T[i], out Ni, out _);
                Ni.Normalize();
                N = Ni;
                Vector3 Bi = Vector3.Cross(T[i], Ni);
                float rr = radius * (1f + lump * (ArchHash(seed, i, 5) - 0.5f) * 2f);
                for (int k = 0; k < sides; k++)
                {
                    float phi = k / (float)sides * Mathf.PI * 2f;
                    Vector3 dir = Ni * Mathf.Cos(phi) + Bi * Mathf.Sin(phi);
                    float f = 1f + stripe * Mathf.Sin(phi * 2f + i * 1.9f) + lump * 0.8f * (ArchHash(seed, i, k + 11) - 0.5f);
                    ringPos[i, k] = pts[i] + dir * rr;
                    idx[i, k] = am.V(ringPos[i, k], dir, ArchC(col, f));
                }
            }
            int segCount = closed ? n : n - 1;
            for (int i = 0; i < segCount; i++)
            {
                int i2 = (i + 1) % n;
                for (int k = 0; k < sides; k++)
                {
                    int k2 = (k + 1) % sides;
                    am.TriN(idx[i, k], idx[i, k2], idx[i2, k2]);
                    am.TriN(idx[i, k], idx[i2, k2], idx[i2, k]);
                }
            }
            if (caps && !closed)
            {
                var c0 = new List<Vector3>(); var c1 = new List<Vector3>();
                for (int k = 0; k < sides; k++) { c0.Add(ringPos[0, k]); c1.Add(ringPos[n - 1, k]); }
                am.FlatPoly(c0, -T[0], ArchC(col, 0.8f), ArchC(col, 0.9f));
                am.FlatPoly(c1, T[n - 1], ArchC(col, 0.8f), ArchC(col, 0.9f));
            }
        }

        /// <summary>Rope wound in a helix round a post (or pole) of radius postR along axis.</summary>
        private static void ArchLash(ArchMesh am, Vector3 c, Vector3 axis, float postR, float height, float turns, float ropeR = 0.017f)
        {
            axis = ArchSafeN(axis, Vector3.up);
            ArchBasis(axis, out Vector3 u, out Vector3 v);
            int n = Mathf.Max(6, Mathf.RoundToInt(turns * 8f));
            var pts = new List<Vector3>(n + 1);
            var pref = new List<Vector3>(n + 1);
            float R = postR + ropeR * 0.8f, start = ArchR01() * Mathf.PI * 2f;
            for (int i = 0; i <= n; i++)
            {
                float t = i / (float)n, th = start + t * turns * Mathf.PI * 2f;
                Vector3 radial = u * Mathf.Cos(th) + v * Mathf.Sin(th);
                pts.Add(c + axis * ((t - 0.5f) * height) + radial * R);
                pref.Add(radial);
            }
            ArchTube(am, pts, pref, ropeR, 4, ArchRopeCol(), false, true, 0.18f, 0.05f, _archRng.Next(100000));
        }

        /// <summary>A closed ring (torus) round axis: rope bindings and iron rings.</summary>
        private static void ArchRing(ArchMesh am, Vector3 c, Vector3 axis, float R, float r, int segs, Color col, int sides)
        {
            axis = ArchSafeN(axis, Vector3.up);
            ArchBasis(axis, out Vector3 u, out Vector3 v);
            var pts = new List<Vector3>(segs);
            var pref = new List<Vector3>(segs);
            for (int i = 0; i < segs; i++)
            {
                float th = i / (float)segs * Mathf.PI * 2f;
                Vector3 radial = u * Mathf.Cos(th) + v * Mathf.Sin(th);
                pts.Add(c + radial * R);
                pref.Add(radial);
            }
            ArchTube(am, pts, pref, r, sides, col, true, false, 0.15f, 0.03f, _archRng.Next(100000));
        }

        /// <summary>A small domed nail head on a surface at p facing n.</summary>
        private static void ArchNail(ArchMesh am, Vector3 p, Vector3 n, float r = 0.014f)
        {
            n = ArchSafeN(n, Vector3.up);
            ArchBasis(n, out Vector3 u, out Vector3 v);
            float rust = ArchR01();
            Color c = Color.Lerp(ArchIron, new Color(0.46f, 0.25f, 0.13f), rust * rust);
            int top = am.V(p + n * 0.007f, n, ArchC(c, 1.3f));
            int first = am.B.V.Count;
            for (int i = 0; i < 6; i++)
            {
                float a = (i + rust) / 6f * Mathf.PI * 2f;
                Vector3 d = u * Mathf.Cos(a) + v * Mathf.Sin(a);
                am.V(p + d * r + n * 0.0015f, n + d * 0.9f, c);
            }
            for (int i = 0; i < 6; i++) am.Tri(top, first + i, first + (i + 1) % 6, n);
        }

        /// <summary>Recomputes smooth (area-weighted) normals for vertices from vStart using triangles from tStart.</summary>
        private static void ArchSmooth(B b, int vStart, int tStart)
        {
            int count = b.V.Count - vStart;
            if (count <= 0) return;
            var acc = new Vector3[count];
            for (int i = tStart; i + 2 < b.T.Count; i += 3)
            {
                int i0 = b.T[i], i1 = b.T[i + 1], i2 = b.T[i + 2];
                Vector3 fn = Vector3.Cross(b.V[i1] - b.V[i0], b.V[i2] - b.V[i0]);
                if (!IsFinite(fn)) continue;
                if (i0 >= vStart) acc[i0 - vStart] += fn;
                if (i1 >= vStart) acc[i1 - vStart] += fn;
                if (i2 >= vStart) acc[i2 - vStart] += fn;
            }
            for (int k = 0; k < count; k++) b.N[vStart + k] = ArchSafeN(acc[k], b.N[vStart + k]);
        }

        /// <summary>Normalised v, or the fallback (or up) when v is zero or not finite. Never NaN.</summary>
        private static Vector3 ArchSafeN(Vector3 v, Vector3 fallback)
        {
            if (IsFinite(v) && v.sqrMagnitude > 1e-12f) return v.normalized;
            if (IsFinite(fallback) && fallback.sqrMagnitude > 1e-12f) return fallback.normalized;
            return Vector3.up;
        }

        private static void ArchBasis(Vector3 d, out Vector3 u, out Vector3 v)
        {
            d = ArchSafeN(d, Vector3.up);
            Vector3 r = Mathf.Abs(d.y) < 0.9f ? Vector3.up : Vector3.right;
            u = Vector3.Cross(r, d).normalized;
            v = Vector3.Cross(d, u);
        }

        /// <summary>Splits a..b into boards of about target width (random ±18%), returning centre and width less the gap.</summary>
        private static List<(float c, float w)> ArchSplit(float a, float b, float target, float gap)
        {
            var list = new List<(float c, float w)>();
            float len = b - a;
            if (len <= 0.01f) return list;
            int n = Mathf.Max(1, Mathf.RoundToInt(len / target));
            var ws = new float[n];
            float sum = 0f;
            for (int i = 0; i < n; i++) { ws[i] = ArchRange(0.82f, 1.18f); sum += ws[i]; }
            float x = a;
            for (int i = 0; i < n; i++)
            {
                float w = ws[i] / sum * len;
                list.Add((x + w * 0.5f, Mathf.Max(0.01f, w - gap)));
                x += w;
            }
            return list;
        }

        /// <summary>A weathered board colour: the tone, silvered by a random amount, lighter or darker.</summary>
        private static Color ArchWoodCol(Color tone)
        {
            Color c = Color.Lerp(tone, new Color(0.64f, 0.62f, 0.58f), ArchR01() * 0.45f);
            return ArchC(c, ArchRange(0.82f, 1.08f));
        }

        private static Color ArchRopeCol() => ArchC(ArchRopeTan, ArchRange(0.88f, 1.06f));

        private static Color ArchVary(Color c, float amount) => ArchC(c, 1f + ArchRange(-amount, amount));

        /// <summary>Colour scaled by f, alpha 1 (vertex alpha is the toon shader's wind weight).</summary>
        private static Color ArchC(Color c, float f) => new Color(c.r * f, c.g * f, c.b * f, 1f);

        private static float ArchR01() => (float)_archRng.NextDouble();
        private static float ArchRange(float a, float b) => a + (b - a) * ArchR01();

        private static float ArchHash(int a, int b, int c)
        {
            unchecked
            {
                uint h = (uint)(a * 73856093) ^ (uint)(b * 19349663) ^ (uint)(c * 83492791);
                h ^= h >> 13;
                h *= 0x5bd1e995;
                h ^= h >> 15;
                return (h & 0xFFFFFF) / 16777215f;
            }
        }

        /// <summary>Removes an object's mesh renderer and filter; drops the object entirely if nothing else is on it.</summary>
        private static void ArchStrip(Transform t)
        {
            if (t == null) return;
            var r = t.GetComponent<MeshRenderer>();
            if (r != null) Object.DestroyImmediate(r);
            var f = t.GetComponent<MeshFilter>();
            if (f != null) Object.DestroyImmediate(f);
            if (t.childCount == 0 && t.GetComponents<Component>().Length == 1) Object.DestroyImmediate(t.gameObject);
        }
    }
}

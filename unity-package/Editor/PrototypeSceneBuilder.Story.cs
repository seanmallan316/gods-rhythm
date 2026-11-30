using System.Collections.Generic;
using GodsRhythm.Game;
using UnityEngine;
using B = GodsRhythm.EditorTools.ProceduralMeshes.Builder;
using PM = GodsRhythm.EditorTools.ProceduralMeshes;

namespace GodsRhythm.EditorTools
{
    // Chapter One (story module): the ChapterOne director on the systems object, story handles on the three
    // villagers, Teodor's training ground (straw dummies, a spin totem, a swinging log), the morning errand
    // props (sea-salt pots on the dock crates, Teodor's net in a patch of tall grass), the cage of silence by
    // the Grey Warden, a flock of Mute Wisp props for the abduction, and the Tidecallers: their ship, the
    // Merry Refrain, and a crew of four singing sailors sculpted with the character kit to the creator's
    // concept sheets (docs/concept-art/characters: captain_*, drummer_*, lookout_*, accordionist_*).
    public static partial class PrototypeSceneBuilder
    {
        static partial void BuildStory(IslandGenerator gen, Transform island, Mats m, GameObject systems)
        {
            var root = new GameObject("Chapter One").transform;
            var director = systems.GetComponent<ChapterOne>();
            if (director == null) director = systems.AddComponent<ChapterOne>();

            // Story handles on the villagers People.cs built.
            StoryTagVillager("Villager - Marigold (baker)", "marigold");
            StoryTagVillager("Villager - Teodor (fisherman)", "teodor");
            StoryTagVillager("Villager - Pip (kid)", "pip");

            Vector3 square = Ground(gen, island, new Vector3(-1f, 0f, -29f));
            director.villageCenter = square;
            var tower = GameObject.Find("Lookout Tower");
            if (tower != null) director.lookoutTower = tower.transform;

            StoryBuildTrainingGround(gen, island, m, root, square, director);
            StoryBuildNet(gen, island, m, root, director);

            // The crew land and the ship moors by the dock, in the bay south-east of the village.
            Vector3 shore = HomeDockShore(gen, island);
            Vector3 seaward = HomeDockDir(island);
            Vector3 land = StoryLandFrom(gen, island, shore, -seaward);
            // Beside the landing (laid out as when the dock faced east: 1.5 m inland, 3.2 m to the dock's left).
            float dockTurn = Mathf.Atan2(seaward.x, seaward.z) * Mathf.Rad2Deg - 90f;
            StoryBuildSaltCrates(m, root, StoryGroundAt(gen, island, land + HomeDockOffset(island, -1.5f, 0f, 3.2f)), dockTurn, director);
            StoryBuildCage(gen, island, m, root, director);
            StoryBuildWispFlock(m, root, director);
            StoryBuildShip(m, root, shore, seaward, director);
            StoryBuildCrew(gen, island, m, root, land);
        }

        private static void StoryTagVillager(string objectName, string id)
        {
            var go = GameObject.Find(objectName);
            if (go == null) return;
            var n = go.GetComponent<StoryNpc>();
            if (n == null) n = go.AddComponent<StoryNpc>();
            n.storyId = id;
        }

        // ------------------------------------------------------------------ site helpers

        private static bool StoryFindSite(IslandGenerator gen, Transform island, Vector2[] candidates, float radius,
                                          float maxRise, float minPathDist, out Vector3 site)
        {
            foreach (var c in candidates)
                for (int k = 0; k < 9; k++)
                {
                    Vector2 q = k == 0 ? c : c + new Vector2(Mathf.Cos(k * Mathf.PI * 0.25f), Mathf.Sin(k * Mathf.PI * 0.25f)) * 2.5f;
                    float h = gen.HeightAt(q.x, q.y);
                    if (h < gen.beachHeight + 0.4f) continue;
                    if (minPathDist > 0f && gen.PathDistance(q) < minPathDist) continue;
                    Vector3 p = Ground(gen, island, new Vector3(q.x, 0f, q.y));
                    if (IsReserved(p, radius)) continue;
                    float lo = float.MaxValue, hi = float.MinValue, e = radius * 0.6f;
                    for (int ix = -1; ix <= 1; ix++)
                        for (int iz = -1; iz <= 1; iz++)
                        {
                            float g = gen.HeightAt(q.x + ix * e, q.y + iz * e);
                            lo = Mathf.Min(lo, g); hi = Mathf.Max(hi, g);
                        }
                    if (hi - lo > maxRise) continue;
                    site = p;
                    return true;
                }
            site = Ground(gen, island, new Vector3(candidates[0].x, 0f, candidates[0].y));
            return false;
        }

        private static void StoryClearNature(Vector3 centre, float radius)
        {
            var nature = GameObject.Find("Nature");
            if (nature == null) return;
            var doomed = new List<GameObject>();
            foreach (Transform ch in nature.transform)
            {
                string n = ch.name;
                if (n != "Tree" && n != "Pine" && n != "Palm" && n != "Boulder" && n != "Bush" && n != "Rock") continue;
                Vector3 d = ch.position - centre; d.y = 0f;
                if (d.magnitude < radius) doomed.Add(ch.gameObject);
            }
            foreach (var g in doomed) Object.DestroyImmediate(g);
        }

        /// <summary>Walks from <paramref name="from"/> along <paramref name="dir"/> to the first dry ground (above the beach line).</summary>
        private static Vector3 StoryLandFrom(IslandGenerator gen, Transform island, Vector3 from, Vector3 dir)
        {
            dir.y = 0f; dir.Normalize();
            for (float d = 0f; d < 30f; d += 0.5f)
            {
                Vector3 l = island.InverseTransformPoint(from + dir * d);
                if (gen.HeightAt(l.x, l.z) > 0.45f) return Ground(gen, island, new Vector3(l.x, 0f, l.z) + new Vector3(dir.x, 0f, dir.z) * 1.5f);
            }
            Vector3 f = island.InverseTransformPoint(from);
            return Ground(gen, island, new Vector3(f.x, 0f, f.z));
        }

        private static Vector3 StoryGroundAt(IslandGenerator gen, Transform island, Vector3 world)
        {
            Vector3 l = island.InverseTransformPoint(world);
            return Ground(gen, island, new Vector3(l.x, 0f, l.z));
        }

        /// <summary>A stretched cylinder between two points (rope, rail, brace).</summary>
        private static Transform StoryRope(Transform parent, string name, Vector3 a, Vector3 b, float radius, Material mat, bool worldSpace)
        {
            var t = Prim(PrimitiveType.Cylinder, name, parent, Vector3.zero, Vector3.one, mat);
            Vector3 d = b - a;
            if (worldSpace) t.position = (a + b) * 0.5f; else t.localPosition = (a + b) * 0.5f;
            Quaternion r = Quaternion.FromToRotation(Vector3.up, d.sqrMagnitude > 1e-6f ? d.normalized : Vector3.up);
            if (worldSpace) t.rotation = r; else t.localRotation = r;
            t.localScale = new Vector3(radius * 2f, d.magnitude * 0.5f, radius * 2f);
            return t;
        }

        // ------------------------------------------------------------------ training ground

        private static void StoryBuildTrainingGround(IslandGenerator gen, Transform island, Mats m, Transform parent, Vector3 square, ChapterOne director)
        {
            Vector2[] candidates =
            {
                // East and south-east first: the cliff crescent (Landform, reserved) wraps the west / south-west.
                new Vector2(11f, -34f), new Vector2(15f, -27f), new Vector2(8f, -39f), new Vector2(19f, -18f),
                new Vector2(20f, -30f), new Vector2(-14f, -37f),
            };
            StoryFindSite(gen, island, candidates, 6.5f, 1.6f, 0f, out Vector3 site);
            StoryClearNature(site, 8.5f);
            Reserve(site, 7.5f);

            Vector3 away = site - square; away.y = 0f;
            if (away.sqrMagnitude < 0.01f) away = Vector3.forward;
            Quaternion rot = Quaternion.LookRotation(away.normalized, Vector3.up);
            var ground = new GameObject("Training Ground").transform;
            ground.SetParent(parent, false);
            ground.SetPositionAndRotation(site, rot);
            director.trainingGround = ground;

            Vector3 W(Vector3 local) => StoryGroundAt(gen, island, site + rot * local);
            Quaternion Facing(Vector3 local)
            {
                Vector3 d = -(rot * local); d.y = 0f;
                return Quaternion.LookRotation(d.sqrMagnitude > 0.001f ? d.normalized : rot * Vector3.forward, Vector3.up);
            }

            // Rope fence: posts in a ring with an opening toward the village.
            var rope = Mats.Toon("StoryRope", new Color(0.86f, 0.74f, 0.52f));
            var fence = new GameObject("Fence").transform;
            fence.SetParent(ground, true);
            const int posts = 14;
            Vector3 prevTop = Vector3.zero;
            bool havePrev = false;
            for (int i = 0; i <= posts; i++)
            {
                float a = i / (float)posts * Mathf.PI * 2f;
                Vector3 local = new Vector3(Mathf.Sin(a), 0f, -Mathf.Cos(a)) * 6.8f; // i = 0 is the gate (toward the village)
                bool gate = i == 0 || i == posts;
                Vector3 g = W(local);
                if (!gate && i < posts)
                {
                    var p = Prim(PrimitiveType.Cylinder, "Fence Post", fence, Vector3.zero, new Vector3(0.14f, 0.55f, 0.14f), m.WoodDark, collider: true);
                    p.position = g + Vector3.up * 0.45f;
                    p.rotation = Quaternion.Euler(StoryRandom01(i) * 6f - 3f, 0f, StoryRandom01(i + 7) * 6f - 3f);
                }
                Vector3 top = g + Vector3.up * 0.82f;
                if (havePrev && !gate && i != 1) StoryRope(fence, "Fence Rope", prevTop, top, 0.025f, rope, true);
                prevTop = top;
                havePrev = !gate;
            }
            // Gate posts, taller, with a crossbar and a hanging plank.
            foreach (float sx in new[] { -1f, 1f })
            {
                Vector3 g = W(new Vector3(sx * 1.4f, 0f, -6.8f));
                var p = Prim(PrimitiveType.Cylinder, "Gate Post", fence, Vector3.zero, new Vector3(0.2f, 1.2f, 0.2f), m.WoodDark, collider: true);
                p.position = g + Vector3.up * 1.0f;
            }
            {
                Vector3 l = W(new Vector3(-1.5f, 0f, -6.8f)) + Vector3.up * 2.1f, r = W(new Vector3(1.5f, 0f, -6.8f)) + Vector3.up * 2.1f;
                StoryRope(fence, "Gate Beam", l, r, 0.09f, m.Wood, true);
                var sign = Prim(PrimitiveType.Cube, "Gate Sign", fence, Vector3.zero, new Vector3(1.6f, 0.4f, 0.06f), m.Wood);
                sign.position = (l + r) * 0.5f + Vector3.down * 0.4f;
                sign.rotation = rot;
                foreach (float sx in new[] { -0.6f, 0.6f })
                    StoryRope(fence, "Sign Rope", (l + r) * 0.5f + rot * new Vector3(sx, 0f, 0f), sign.position + rot * new Vector3(sx, 0.2f, 0f), 0.012f, rope, true);
                // Painted staff and note on the sign (Helix gold).
                var gold = Mats.Toon("StorySignPaint", new Color(1f, 0.82f, 0.38f), outline: false);
                var mark = Prim(PrimitiveType.Cube, "Sign Staff", sign, new Vector3(0f, 0f, -0.6f), new Vector3(0.8f, 0.12f, 0.5f), gold);
                mark.localRotation = Quaternion.Euler(0f, 0f, 20f);
            }

            // Straw dummies in an arc at the back.
            Vector3[] dummyAt = { new Vector3(-2.7f, 0f, 2.3f), new Vector3(0f, 0f, 3.4f), new Vector3(2.7f, 0f, 2.3f) };
            for (int i = 0; i < dummyAt.Length; i++)
                StoryBuildDummy(m, ground, W(dummyAt[i]), Facing(dummyAt[i]), i);

            // The spin totem and the swinging log either side of the gate.
            Vector3 totemLocal = new Vector3(3.8f, 0f, -1.4f);
            StoryBuildTotem(m, ground, W(totemLocal), Facing(totemLocal));
            Vector3 logLocal = new Vector3(-3.9f, 0f, -1.2f);
            StoryBuildLogFrame(m, ground, W(logLocal), Facing(logLocal), rope);

            // A bench and a rack of practice staffs.
            Vector3 benchAt = W(new Vector3(-1.8f, 0f, -5.2f));
            var bench = new GameObject("Bench").transform;
            bench.SetParent(ground, true);
            bench.SetPositionAndRotation(benchAt, rot * Quaternion.Euler(0f, 15f, 0f));
            Prim(PrimitiveType.Cube, "Seat", bench, new Vector3(0f, 0.42f, 0f), new Vector3(1.6f, 0.08f, 0.4f), m.Wood, collider: true);
            foreach (float sx in new[] { -0.65f, 0.65f })
                Prim(PrimitiveType.Cube, "Leg", bench, new Vector3(sx, 0.2f, 0f), new Vector3(0.1f, 0.4f, 0.34f), m.WoodDark);
            Vector3 rackAt = W(new Vector3(1.9f, 0f, -5.4f));
            var rack = new GameObject("Staff Rack").transform;
            rack.SetParent(ground, true);
            rack.SetPositionAndRotation(rackAt, rot);
            foreach (float sx in new[] { -0.6f, 0.6f })
                Prim(PrimitiveType.Cylinder, "Rack Post", rack, new Vector3(sx, 0.6f, 0f), new Vector3(0.1f, 0.6f, 0.1f), m.WoodDark, collider: true);
            StoryRope(rack, "Rack Bar", new Vector3(-0.65f, 1.05f, 0f), new Vector3(0.65f, 1.05f, 0f), 0.04f, m.Wood, false);
            for (int i = 0; i < 3; i++)
            {
                float x = -0.35f + i * 0.35f;
                StoryRope(rack, "Practice Staff", new Vector3(x, 0.02f, 0.25f), new Vector3(x + 0.05f, 1.45f, -0.06f), 0.03f, i == 1 ? m.WoodDark : m.Wood, false);
            }

            // Where Teodor stands to teach: just inside the gate, facing in.
            var spot = new GameObject("Teodor's Spot").transform;
            spot.SetParent(ground, true);
            spot.SetPositionAndRotation(W(new Vector3(0.9f, 0f, -4.8f)), rot);
            director.teodorTrainingSpot = spot;
        }

        private static float StoryRandom01(int i) => Mathf.Repeat(Mathf.Sin(i * 12.9898f) * 43758.5453f, 1f);

        private static void StoryBuildDummy(Mats m, Transform parent, Vector3 at, Quaternion facing, int index)
        {
            var go = new GameObject("Practice Dummy " + (index + 1));
            go.transform.SetParent(parent, true);
            go.transform.SetPositionAndRotation(at, facing);
            var col = go.AddComponent<CapsuleCollider>();
            col.radius = 0.36f; col.height = 2f; col.center = new Vector3(0f, 1f, 0f);
            Prim(PrimitiveType.Cylinder, "Post", go.transform, new Vector3(0f, 0.55f, 0f), new Vector3(0.13f, 0.55f, 0.13f), m.WoodDark);

            var pivot = new GameObject("Wobble").transform;
            pivot.SetParent(go.transform, false);
            pivot.localPosition = new Vector3(0f, 1.0f, 0f);
            Color straw = new Color(0.94f, 0.80f, 0.42f), strawD = new Color(0.72f, 0.55f, 0.24f);
            Color burlap = new Color(0.82f, 0.68f, 0.48f), burlapD = new Color(0.6f, 0.48f, 0.32f);
            var body = new B();
            body.Append(PM.Blob(31f + index, straw, strawD, 0.18f), Matrix4x4.TRS(new Vector3(0f, 0.3f, 0f), Quaternion.identity, new Vector3(0.34f, 0.4f, 0.28f)), Color.white);
            body.Append(PM.Blob(37f + index, burlap, burlapD, 0.08f), Matrix4x4.TRS(new Vector3(0f, 0.86f, 0f), Quaternion.identity, new Vector3(0.22f, 0.24f, 0.21f)), Color.white);
            // Straw sticking out at the neck, the waist and the ends of the crossbar arms.
            for (int i = 0; i < 8; i++)
            {
                float a = i / 8f * Mathf.PI * 2f;
                body.Append(PM.Spike(0.04f, 0.16f, straw, strawD), Matrix4x4.TRS(new Vector3(Mathf.Cos(a) * 0.12f, 0.64f, Mathf.Sin(a) * 0.1f),
                    Quaternion.Euler(Mathf.Sin(a) * 40f, 0f, -Mathf.Cos(a) * 40f), Vector3.one), Color.white);
                body.Append(PM.Spike(0.05f, 0.18f, straw, strawD), Matrix4x4.TRS(new Vector3(Mathf.Cos(a) * 0.26f, -0.04f, Mathf.Sin(a) * 0.22f),
                    Quaternion.Euler(180f + Mathf.Sin(a) * 30f, 0f, Mathf.Cos(a) * 30f), Vector3.one), Color.white);
            }
            foreach (float sx in new[] { -1f, 1f })
                for (int i = 0; i < 4; i++)
                    body.Append(PM.Spike(0.035f, 0.18f, straw, strawD), Matrix4x4.TRS(new Vector3(sx * 0.6f, 0.45f, 0f),
                        Quaternion.Euler(i * 40f - 60f, 0f, -sx * 90f + (i - 1.5f) * 12f), Vector3.one), Color.white);
            MeshObj("Straw Body", pivot, SaveMesh(body.ToMesh("Dummy"), "Dummy"), m.Roof, Vector3.zero, Quaternion.identity, Vector3.one, isStatic: false);
            var arms = Prim(PrimitiveType.Cylinder, "Arms", pivot, new Vector3(0f, 0.45f, 0f), new Vector3(0.07f, 0.6f, 0.07f), m.Wood);
            arms.localRotation = Quaternion.Euler(0f, 0f, 90f);
            var rope = Mats.Toon("StoryRope", new Color(0.86f, 0.74f, 0.52f));
            CharObj("Belt", pivot, CharRing(new Vector3(0f, 0.2f, 0f), Vector3.up, 0.33f, 0.27f, 0.04f, 0.015f, 24), rope, Vector3.zero, Quaternion.identity);
            // A painted face: two button eyes and a stitched grin.
            foreach (float sx in new[] { -1f, 1f })
                Prim(PrimitiveType.Sphere, "Button Eye", pivot, new Vector3(sx * 0.07f, 0.9f, 0.19f), new Vector3(0.06f, 0.06f, 0.03f), m.Eye);
            var grin = Prim(PrimitiveType.Cube, "Stitches", pivot, new Vector3(0f, 0.8f, 0.2f), new Vector3(0.13f, 0.014f, 0.01f), m.Eye);
            grin.localRotation = Quaternion.Euler(0f, 0f, 0f);
            // A target ring painted on the chest.
            var paint = Mats.Toon("StoryTargetRed", new Color(0.86f, 0.3f, 0.26f), outline: false);
            CharObj("Target", pivot, CharRing(new Vector3(0f, 0.32f, 0.27f), Vector3.forward, 0.1f, 0.1f, 0.012f, 0.025f, 24), paint, Vector3.zero, Quaternion.identity, false);

            var d = go.AddComponent<TrainingDummy>();
            d.kind = TrainingDummy.Kind.Dummy;
            d.wobble = pivot;
        }

        private static void StoryBuildTotem(Mats m, Transform parent, Vector3 at, Quaternion facing)
        {
            var go = new GameObject("Spin Totem");
            go.transform.SetParent(parent, true);
            go.transform.SetPositionAndRotation(at, facing);
            var col = go.AddComponent<CapsuleCollider>();
            col.radius = 0.5f; col.height = 2.3f; col.center = new Vector3(0f, 1.15f, 0f);
            Prim(PrimitiveType.Cylinder, "Post", go.transform, new Vector3(0f, 0.7f, 0f), new Vector3(0.2f, 0.7f, 0.2f), m.WoodDark);
            Prim(PrimitiveType.Cylinder, "Foot", go.transform, new Vector3(0f, 0.08f, 0f), new Vector3(0.6f, 0.08f, 0.6f), m.Wood);

            var pivot = new GameObject("Crown Pivot").transform;
            pivot.SetParent(go.transform, false);
            pivot.localPosition = new Vector3(0f, 1.4f, 0f);
            var spinner = new GameObject("Crown").transform;
            spinner.SetParent(pivot, false);
            var gold = Mats.Toon("StoryBellGold", new Color(1f, 0.8f, 0.36f));
            Mats.SetColor(gold, "_SpecColor", new Color(1f, 0.95f, 0.8f)); Mats.SetFloat(gold, "_SpecSize", 0.08f);
            // A carved face on top, painted in the Helix colours round its middle.
            var head = new B();
            head.Append(PM.Blob(53f, new Color(0.8f, 0.6f, 0.4f), new Color(0.55f, 0.38f, 0.24f), 0.06f), Matrix4x4.TRS(new Vector3(0f, 0.5f, 0f), Quaternion.identity, new Vector3(0.3f, 0.36f, 0.3f)), Color.white);
            MeshObj("Head", spinner, SaveMesh(head.ToMesh("TotemHead"), "TotemHead"), m.Roof, Vector3.zero, Quaternion.identity, Vector3.one, isStatic: false);
            foreach (float sx in new[] { -1f, 1f })
                Prim(PrimitiveType.Sphere, "Eye", spinner, new Vector3(sx * 0.1f, 0.58f, 0.27f), new Vector3(0.08f, 0.1f, 0.04f), m.Eye);
            Prim(PrimitiveType.Sphere, "Mouth", spinner, new Vector3(0f, 0.4f, 0.28f), new Vector3(0.1f, 0.1f, 0.04f), m.Eye);
            Prim(PrimitiveType.Sphere, "Hub", spinner, Vector3.zero, Vector3.one * 0.3f, m.Wood);
            Material[] paddle = { m.Butterfly[0], m.Butterfly[1], m.Butterfly[2], m.Scarf };
            for (int i = 0; i < 4; i++)
            {
                var arm = new GameObject("Arm").transform;
                arm.SetParent(spinner, false);
                arm.localRotation = Quaternion.Euler(0f, i * 90f, 0f);
                var bar = Prim(PrimitiveType.Cylinder, "Bar", arm, new Vector3(0f, 0f, 0.45f), new Vector3(0.06f, 0.45f, 0.06f), m.Wood);
                bar.localRotation = Quaternion.Euler(90f, 0f, 0f);
                Prim(PrimitiveType.Cube, "Paddle", arm, new Vector3(0f, 0f, 0.82f), new Vector3(0.04f, 0.34f, 0.26f), paddle[i]);
                Vector3[] bell = { new Vector3(-0.1f, 0f, 0f), new Vector3(-0.09f, 0.03f, 0.03f), new Vector3(-0.02f, 0.06f, 0.06f), new Vector3(0.06f, 0.1f, 0.1f), new Vector3(0.08f, 0.1f, 0.1f), new Vector3(0.081f, 0f, 0f) };
                CharObj("Bell", arm, CharLathe(bell, 16, 12), gold, new Vector3(0f, -0.25f, 0.95f), Quaternion.Euler(180f, 0f, 0f));
                StoryRope(arm, "Bell Cord", new Vector3(0f, 0f, 0.95f), new Vector3(0f, -0.17f, 0.95f), 0.01f, m.WoodDark, false);
            }

            var d = go.AddComponent<TrainingDummy>();
            d.kind = TrainingDummy.Kind.SpinTarget;
            d.wobble = pivot;
            d.spinner = spinner;
            d.wobbleDegrees = 8f;
        }

        private static void StoryBuildLogFrame(Mats m, Transform parent, Vector3 at, Quaternion facing, Material rope)
        {
            var go = new GameObject("Swinging Log");
            go.transform.SetParent(parent, true);
            go.transform.SetPositionAndRotation(at, facing); // +Z points into the ring, where Asa stands
            const float beamY = 3.3f;
            foreach (float sx in new[] { -1.5f, 1.5f })
            {
                // A-frame legs.
                StoryRope(go.transform, "Leg", new Vector3(sx, beamY + 0.1f, 0f), new Vector3(sx * 1.08f, 0f, -0.75f), 0.1f, m.WoodDark, false);
                StoryRope(go.transform, "Leg", new Vector3(sx, beamY + 0.1f, 0f), new Vector3(sx * 1.08f, 0f, 0.75f), 0.1f, m.WoodDark, false);
                var foot = Prim(PrimitiveType.Cube, "Foot Block", go.transform, new Vector3(sx * 1.08f, 0.08f, 0f), new Vector3(0.3f, 0.16f, 1.8f), m.Wood, collider: true);
                foot.localRotation = Quaternion.identity;
            }
            StoryRope(go.transform, "Beam", new Vector3(-1.75f, beamY, 0f), new Vector3(1.75f, beamY, 0f), 0.12f, m.Wood, false);

            var pivot = new GameObject("Log Pivot").transform;
            pivot.SetParent(go.transform, false);
            pivot.localPosition = new Vector3(0f, beamY - 0.05f, 0f);
            const float hang = 2.4f;
            foreach (float sx in new[] { -0.6f, 0.6f })
                StoryRope(pivot, "Rope", new Vector3(sx, 0f, 0f), new Vector3(sx, -hang + 0.2f, 0f), 0.025f, rope, false);
            var logMesh = PM.Trunk(1.9f, 0.28f, 0.26f, 0.02f, 71f, new Color(0.55f, 0.4f, 0.28f), new Color(0.68f, 0.52f, 0.36f), 9, 4);
            var log = MeshObj("Log", pivot, SaveMesh(logMesh.ToMesh("TrainingLog"), "TrainingLog"), m.Roof, new Vector3(-0.95f, -hang, 0f), Quaternion.Euler(0f, 0f, -90f), Vector3.one, isStatic: false);
            var logCentre = new GameObject("Log Centre").transform;
            logCentre.SetParent(pivot, false);
            logCentre.localPosition = new Vector3(0f, -hang, 0f);
            // Padded ends: straw bundles lashed on.
            foreach (float sx in new[] { -0.95f, 0.95f })
                CharObj("Lashing", pivot, CharRing(new Vector3(sx * 0.7f, -hang, 0f), Vector3.right, 0.3f, 0.3f, 0.06f, 0.02f, 20), rope, Vector3.zero, Quaternion.identity);
            log.name = "Log";

            var d = go.AddComponent<TrainingDummy>();
            d.kind = TrainingDummy.Kind.SwingingLog;
            d.logPivot = pivot;
            d.logBody = logCentre;
        }

        // ------------------------------------------------------------------ errands

        private static void StoryBuildNet(IslandGenerator gen, Transform island, Mats m, Transform parent, ChapterOne director)
        {
            Vector2[] candidates =
            {
                new Vector2(9f, -41f), new Vector2(16f, -36f), new Vector2(-8f, -42f), new Vector2(21f, -24f),
                new Vector2(-13f, -38f), new Vector2(-21f, -30f),
            };
            StoryFindSite(gen, island, candidates, 2.6f, 1.2f, 2.5f, out Vector3 site);
            StoryClearNature(site, 3f);
            Reserve(site, 2.8f);

            var patch = new GameObject("Tall Grass (net)").transform;
            patch.SetParent(parent, false);
            patch.position = site;
            var rng = new System.Random(4242);
            var grass = new B();
            Color baseCol = new Color(0.32f, 0.52f, 0.2f), tip = new Color(0.78f, 0.86f, 0.42f);
            for (int i = 0; i < 70; i++)
            {
                float a = (float)rng.NextDouble() * Mathf.PI * 2f;
                float r = Mathf.Sqrt((float)rng.NextDouble()) * 2.6f;
                Vector3 local = new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r);
                float gy = StoryGroundAt(gen, island, site + local).y - site.y;
                var tuft = PM.GrassTuft(rng, baseCol, tip, 7, 0.85f + (float)rng.NextDouble() * 0.5f);
                grass.Append(tuft, Matrix4x4.TRS(local + Vector3.up * (gy - 0.03f), Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f), Vector3.one), Color.white);
            }
            MeshObj("Tall Grass", patch, SaveMesh(grass.ToMesh("NetGrass"), "NetGrass"), m.Grass, Vector3.zero, Quaternion.identity, Vector3.one);

            // The net: a heap of tangled mesh with cork floats and a coil of rope.
            var netRoot = new GameObject("Teodor's Net").transform;
            netRoot.SetParent(parent, false);
            netRoot.position = site + Vector3.up * 0.02f;
            netRoot.rotation = Quaternion.Euler(0f, 35f, 0f);
            var heap = new B();
            Color netC = new Color(0.46f, 0.5f, 0.36f), netD = new Color(0.28f, 0.3f, 0.22f);
            heap.Append(PM.Blob(91f, netC, netD, 0.35f), Matrix4x4.TRS(new Vector3(0f, 0.12f, 0f), Quaternion.identity, new Vector3(0.55f, 0.18f, 0.42f)), Color.white);
            heap.Append(PM.Blob(93f, netC, netD, 0.4f), Matrix4x4.TRS(new Vector3(0.3f, 0.2f, 0.1f), Quaternion.Euler(0f, 30f, 10f), new Vector3(0.32f, 0.16f, 0.28f)), Color.white);
            Color cork = new Color(0.9f, 0.3f, 0.24f), corkW = new Color(0.98f, 0.95f, 0.9f);
            for (int i = 0; i < 5; i++)
            {
                float a = i / 5f * Mathf.PI * 2f + 0.4f;
                heap.Append(PM.Blob(95f + i, i % 2 == 0 ? cork : corkW, (i % 2 == 0 ? cork : corkW) * 0.8f, 0.05f, 1),
                    Matrix4x4.TRS(new Vector3(Mathf.Cos(a) * 0.45f, 0.18f + 0.05f * (i % 2), Mathf.Sin(a) * 0.35f), Quaternion.identity, new Vector3(0.09f, 0.07f, 0.09f)), Color.white);
            }
            MeshObj("Net Heap", netRoot, SaveMesh(heap.ToMesh("Net"), "Net"), m.Roof, Vector3.zero, Quaternion.identity, Vector3.one, isStatic: false);
            var rope = Mats.Toon("StoryRope", new Color(0.86f, 0.74f, 0.52f));
            for (int i = 0; i < 3; i++)
                CharObj("Rope Coil", netRoot, CharRing(new Vector3(-0.45f, 0.05f + i * 0.04f, -0.25f), Vector3.up, 0.18f - i * 0.02f, 0.18f - i * 0.02f, 0.035f, 0.03f, 20), rope, Vector3.zero, Quaternion.identity);
            director.net = netRoot;
        }

        /// <param name="at">Ground point for the stack.</param>
        /// <param name="turn">Extra yaw (degrees) turning the layout with the dock.</param>
        private static void StoryBuildSaltCrates(Mats m, Transform parent, Vector3 at, float turn, ChapterOne director)
        {
            var root = new GameObject("Salt Crates").transform;
            root.SetParent(parent, false);
            root.position = at;
            root.rotation = Quaternion.Euler(0f, -15f + turn, 0f);
            var clay = Mats.Toon("StorySaltClay", new Color(0.82f, 0.5f, 0.34f));
            Mats.Paint(clay, 0.12f, 1.4f);
            var salt = Mats.Toon("StorySalt", new Color(0.98f, 0.98f, 0.96f), outline: false);
            var corkMat = Mats.Toon("StoryCork", new Color(0.78f, 0.62f, 0.42f));
            var twine = Mats.Toon("StoryRope", new Color(0.86f, 0.74f, 0.52f));
            Vector3[] crates = { new Vector3(0f, 0f, 0f), new Vector3(1.0f, 0f, 0.2f), new Vector3(0.45f, 0f, -0.9f) };
            float[] sizes = { 0.8f, 0.7f, 0.75f };
            var pots = new List<Transform>();
            Vector3[] potKeys =
            {
                new Vector3(0f, 0f, 0f), new Vector3(0.005f, 0.1f, 0.1f), new Vector3(0.08f, 0.15f, 0.15f), new Vector3(0.2f, 0.16f, 0.16f),
                new Vector3(0.3f, 0.12f, 0.12f), new Vector3(0.35f, 0.085f, 0.085f), new Vector3(0.39f, 0.095f, 0.095f), new Vector3(0.4f, 0f, 0f),
            };
            var potMesh = CharLathe(potKeys, 28, 24, (th, y) => 1f + 0.015f * Mathf.Sin(th * 9f + y * 20f));
            for (int i = 0; i < crates.Length; i++)
            {
                float s = sizes[i];
                var crate = Prim(PrimitiveType.Cube, "Crate", root, crates[i] + Vector3.up * s * 0.5f, Vector3.one * s, m.Wood, collider: true);
                crate.localRotation = Quaternion.Euler(0f, i * 23f, 0f);
                // Slats and corner battens.
                foreach (float sy in new[] { -0.3f, 0.3f })
                    Prim(PrimitiveType.Cube, "Slat", crate, new Vector3(0f, sy, 0f), new Vector3(1.04f, 0.12f, 1.04f), m.WoodDark);
                var pot = new GameObject("Sea-Salt Pot " + (i + 1)).transform;
                pot.SetParent(root, false);
                pot.localPosition = crates[i] + Vector3.up * s;
                pot.localRotation = Quaternion.Euler(0f, i * 70f, 0f);
                CharObj("Jar", pot, potMesh, clay, Vector3.zero, Quaternion.identity);
                CharObj("Salt Crust", pot, CharEllipsoid(new Vector3(0.085f, 0.02f, 0.085f), 16, 8), salt, new Vector3(0f, 0.405f, 0f), Quaternion.identity, false);
                CharObj("Cork", pot, CharEllipsoid(new Vector3(0.06f, 0.035f, 0.06f), 14, 8, 0.6f), corkMat, new Vector3(0f, 0.43f, 0f), Quaternion.identity);
                CharObj("Twine", pot, CharRing(new Vector3(0f, 0.35f, 0f), Vector3.up, 0.09f, 0.09f, 0.015f, 0.01f, 16), twine, Vector3.zero, Quaternion.identity);
                // A paper label tied on, with a painted wave.
                var label = Prim(PrimitiveType.Cube, "Label", pot, new Vector3(0f, 0.2f, 0.158f), new Vector3(0.12f, 0.1f, 0.01f), m.Sail);
                Prim(PrimitiveType.Cube, "Wave", label, new Vector3(0f, 0f, 0.6f), new Vector3(0.7f, 0.15f, 0.5f), m.Tunic);
                pots.Add(pot);
            }
            director.saltPots = pots.ToArray();
        }

        // ------------------------------------------------------------------ the cage of silence

        private static void StoryBuildCage(IslandGenerator gen, Transform island, Mats m, Transform parent, ChapterOne director)
        {
            Vector3 at = Ground(gen, island, new Vector3(10f, 0f, 29.5f));
            var go = new GameObject("Silence Cage");
            go.transform.SetParent(parent, false);
            go.transform.position = at;
            var col = go.AddComponent<SphereCollider>();
            col.isTrigger = true; // the staff finds it; the Warden and Asa aren't blocked
            col.radius = 1.15f;
            col.center = new Vector3(0f, 1.1f, 0f);

            var slot = new GameObject("Slot").transform;
            slot.SetParent(go.transform, false);
            slot.localPosition = new Vector3(0f, 1.1f, 0f);

            var shell = Prim(PrimitiveType.Sphere, "Shell", go.transform, new Vector3(0f, 1.1f, 0f), Vector3.one * 2.3f, m.OrbHalo);
            shell.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            var bars = new GameObject("Bars").transform;
            bars.SetParent(go.transform, false);
            bars.localPosition = new Vector3(0f, 1.1f, 0f);
            var cage = new B();
            for (int i = 0; i < 6; i++)
            {
                float a = i / 6f * Mathf.PI;
                cage.Append(CharRing(Vector3.zero, new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)), 1.08f, 1.08f, 0.06f, 0.035f, 36), Matrix4x4.identity, Color.white);
            }
            foreach (float y in new[] { -0.55f, 0f, 0.55f })
            {
                float r = Mathf.Sqrt(Mathf.Max(0.01f, 1.08f * 1.08f - y * y));
                cage.Append(CharRing(new Vector3(0f, y, 0f), Vector3.up, r, r, 0.05f, 0.03f, 36), Matrix4x4.identity, Color.white);
            }
            CharObj("Hush Bands", bars, cage, m.OrbCore, Vector3.zero, Quaternion.identity);

            var orbiters = new List<Transform>();
            for (int i = 0; i < 4; i++)
            {
                var o = Prim(PrimitiveType.Sphere, "Hush Orb", go.transform, new Vector3(1.6f, 1.1f, 0f), Vector3.one * 0.24f, m.OrbCore);
                var halo = Prim(PrimitiveType.Sphere, "Halo", o, Vector3.zero, Vector3.one * 1.8f, m.OrbHalo);
                halo.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                orbiters.Add(o);
            }

            // A ring of grey standing stones round its foot.
            var stoneL = new Color(0.66f, 0.66f, 0.68f); var stoneD = new Color(0.38f, 0.38f, 0.42f);
            var ring = new B();
            for (int i = 0; i < 7; i++)
            {
                float a = i / 7f * Mathf.PI * 2f;
                Vector3 p = new Vector3(Mathf.Cos(a) * 1.9f, 0f, Mathf.Sin(a) * 1.9f);
                float gy = StoryGroundAt(gen, island, at + p).y - at.y;
                ring.Append(PM.Rock(130f + i, stoneL, stoneD, 0.25f), Matrix4x4.TRS(p + Vector3.up * (gy + 0.15f), Quaternion.Euler(0f, i * 47f, 6f), new Vector3(0.28f, 0.5f + 0.15f * (i % 3), 0.28f)), Color.white);
            }
            MeshObj("Hush Stones", go.transform, SaveMesh(ring.ToMesh("CageStones"), "CageStones"), m.RockMat, Vector3.zero, Quaternion.identity, Vector3.one, isStatic: false);

            var sc = go.AddComponent<SilenceCage>();
            sc.slot = slot;
            sc.shell = shell;
            sc.bars = bars;
            sc.orbiters = orbiters.ToArray();
            director.cage = sc;
            go.SetActive(false); // shown when Pip is carried here
        }

        // ------------------------------------------------------------------ the wisp flock

        private static void StoryBuildWispFlock(Mats m, Transform parent, ChapterOne director)
        {
            var flock = new GameObject("Wisp Flock").transform;
            flock.SetParent(parent, false);
            var pale = new Color(0.72f, 0.72f, 0.8f); var deep = new Color(0.32f, 0.32f, 0.42f);
            var b = new B();
            b.Append(PM.Blob(61f, pale, deep, 0.1f), Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(0.3f, 0.27f, 0.29f)), Color.white);
            b.Append(PM.ConeTier(0.25f, 0.7f, 62f, pale, deep), Matrix4x4.TRS(new Vector3(0f, -0.06f, -0.05f), Quaternion.Euler(180f + 60f, 0f, 0f), Vector3.one), Color.white);
            for (int i = 0; i < 3; i++)
                b.Append(PM.Spike(0.045f, 0.26f - i * 0.05f, deep, pale), Matrix4x4.TRS(new Vector3((i - 1) * 0.08f, 0.22f, -0.05f), Quaternion.Euler(-55f, 0f, (i - 1) * -18f), Vector3.one), Color.white);
            var mesh = SaveMesh(b.ToMesh("FlockWisp"), "FlockWisp");
            for (int i = 0; i < 7; i++)
            {
                var w = new GameObject("Wisp " + (i + 1)).transform;
                w.SetParent(flock, false);
                MeshObj("Body", w, mesh, m.Creature, Vector3.zero, Quaternion.identity, Vector3.one, isStatic: false);
                foreach (float sx in new[] { -1f, 1f })
                    Prim(PrimitiveType.Sphere, "Eye", w, new Vector3(sx * 0.1f, 0.03f, 0.25f), new Vector3(0.09f, 0.11f, 0.05f), m.Eye);
                var halo = Prim(PrimitiveType.Sphere, "Halo", w, Vector3.zero, Vector3.one * 0.85f, m.OrbHalo);
                halo.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            director.wispFlock = flock;
            flock.gameObject.SetActive(false);
        }

        // ------------------------------------------------------------------ the Merry Refrain

        /// <param name="seaward">Flat direction the dock runs out to sea.</param>
        private static void StoryBuildShip(Mats m, Transform parent, Vector3 shore, Vector3 seaward, ChapterOne director)
        {
            seaward.y = 0f;
            seaward = seaward.sqrMagnitude > 1e-6f ? seaward.normalized : Vector3.right;
            var along = new Vector3(-seaward.z, 0f, seaward.x); // the dock's left: along the shore
            // 13 m out past the dock end, 3 m to its right, bow along the shore (as with the old east dock).
            Vector3 moorPos = shore + seaward * 13f - along * 3f;
            moorPos.y = 0f;
            var moorRot = Quaternion.LookRotation(along, Vector3.up);
            var moor = new GameObject("Ship Mooring").transform;
            moor.SetParent(parent, false);
            moor.SetPositionAndRotation(moorPos, moorRot);
            // It sails in from far out on the dock's right (1.5x the old offset, for the bigger world)...
            var start = new GameObject("Ship Start").transform;
            start.SetParent(parent, false);
            start.position = moorPos + (seaward * 95f - along * 75f) * 1.5f;
            // ...and leaves straight out of the bay, clear of the headland on its left.
            var depart = new GameObject("Ship Departure").transform;
            depart.SetParent(parent, false);
            depart.position = moorPos + seaward * 90f + along * 20f;
            director.shipMoor = moor;
            director.shipStart = start;
            director.shipDepart = depart;

            var ship = new GameObject("Tidecaller Ship (Merry Refrain)").transform;
            ship.SetParent(parent, false);
            ship.SetPositionAndRotation(moorPos, moorRot);
            director.ship = ship;

            const float S = 2.9f;
            Color teal = new Color(0.12f, 0.44f, 0.5f), gold = new Color(0.96f, 0.78f, 0.36f), keel = new Color(0.5f, 0.18f, 0.16f);
            Color woodIn = new Color(0.72f, 0.52f, 0.34f), rim = new Color(0.42f, 0.28f, 0.19f);
            var hull = PM.Hull(3.3f, 1.55f, teal, gold, keel, woodIn, rim);
            MeshObj("Hull", ship, SaveMesh(hull.ToMesh("ShipHull"), "ShipHull"), m.Roof, Vector3.zero, Quaternion.identity, Vector3.one * S, isStatic: false);
            float deckY = 0.3f * S;
            Prim(PrimitiveType.Cube, "Deck", ship, new Vector3(0f, deckY, -0.4f), new Vector3(3.5f, 0.12f, 7.2f), m.Wood);
            // Planks across the deck.
            for (int i = 0; i < 9; i++)
                Prim(PrimitiveType.Cube, "Deck Seam", ship, new Vector3(0f, deckY + 0.065f, -3.8f + i * 0.85f), new Vector3(3.4f, 0.01f, 0.04f), m.WoodDark);

            // Stern cabin with a little roof and lanterns.
            var cabin = Prim(PrimitiveType.Cube, "Cabin", ship, new Vector3(0f, deckY + 0.75f, -3.3f), new Vector3(2.6f, 1.5f, 1.8f), m.Plaster);
            Prim(PrimitiveType.Cube, "Cabin Roof", ship, new Vector3(0f, deckY + 1.6f, -3.3f), new Vector3(2.9f, 0.18f, 2.1f), m.WoodDark);
            Prim(PrimitiveType.Cube, "Cabin Door", ship, new Vector3(0f, deckY + 0.6f, -2.39f), new Vector3(0.6f, 1.1f, 0.05f), m.WoodDark);
            foreach (float sx in new[] { -0.8f, 0.8f })
                Prim(PrimitiveType.Cube, "Cabin Window", ship, new Vector3(sx, deckY + 0.9f, -2.39f), new Vector3(0.36f, 0.36f, 0.05f), m.Window);
            foreach (float sx in new[] { -1.2f, 1.2f })
            {
                Prim(PrimitiveType.Sphere, "Lantern", ship, new Vector3(sx, deckY + 2.0f, -4.1f), Vector3.one * 0.24f, m.Glow);
                Prim(PrimitiveType.Cylinder, "Lantern Post", ship, new Vector3(sx, deckY + 1.75f, -4.1f), new Vector3(0.06f, 0.2f, 0.06f), m.WoodDark);
            }
            _ = cabin;

            // Two masts, gaff sails ruled like music paper, a jib, a crow's nest and pennants.
            var cream = new Color(0.98f, 0.95f, 0.86f); var staveCol = new Color(0.12f, 0.42f, 0.48f);
            float[] mastZ = { 2.0f, -1.0f };
            float[] mastH = { 8.5f, 10f };
            float[] sailScale = { 1.55f, 2.05f };
            for (int i = 0; i < 2; i++)
            {
                float z = mastZ[i], h = mastH[i], sc = sailScale[i];
                Prim(PrimitiveType.Cylinder, "Mast", ship, new Vector3(0f, deckY + h * 0.5f, z), new Vector3(0.22f, h * 0.5f, 0.22f), m.WoodDark);
                Prim(PrimitiveType.Sphere, "Mast Cap", ship, new Vector3(0f, deckY + h + 0.05f, z), Vector3.one * 0.26f, m.Wood);
                var pivot = new GameObject("Sail Pivot").transform;
                pivot.SetParent(ship, false);
                pivot.localPosition = new Vector3(0f, deckY + 0.9f, z);
                pivot.localRotation = Quaternion.Euler(0f, 10f, 0f);
                var sail = PM.Sail(new Vector3(0f, 0.1f, -0.15f) * 1f, new Vector3(0f, 0.04f, -1.85f) * sc, new Vector3(0f, 2.82f, -1.6f) * sc, new Vector3(0f, 2.42f, -0.08f) * sc,
                    0.3f * sc, cream, staveCol);
                MeshObj("Sail", pivot, SaveMesh(sail.ToMesh("ShipSail"), "ShipSail"), m.SailCloth, Vector3.zero, Quaternion.identity, Vector3.one, isStatic: false);
                StoryRope(pivot, "Boom", new Vector3(0f, 0f, 0f), new Vector3(0f, 0f, -1.95f * sc), 0.07f, m.WoodDark, false);
                StoryRope(pivot, "Gaff", new Vector3(0f, 2.42f * sc, -0.05f), new Vector3(0f, 2.86f * sc, -1.7f * sc), 0.06f, m.WoodDark, false);
                // Shrouds from the masthead down to the rails.
                foreach (float sx in new[] { -1f, 1f })
                    StoryRope(ship, "Shroud", new Vector3(0f, deckY + h - 0.3f, z), new Vector3(sx * 2.05f, deckY + 0.6f, z - 0.5f), 0.025f, m.WoodDark, false);
                var pennant = PM.Spike(0.14f, 0.9f, i == 0 ? m.Scarf.color : gold, i == 0 ? m.Scarf.color * 1.1f : gold * 1.1f, 3);
                MeshObj("Pennant", ship, SaveMesh(pennant.ToMesh("ShipPennant"), "ShipPennant"), m.Roof, new Vector3(0f, deckY + h - 0.1f, z - 0.05f),
                    Quaternion.Euler(-90f, 0f, 0f), new Vector3(0.2f, 1f, 1f), isStatic: false);
            }
            // Crow's nest on the main mast.
            var nest = new Vector3[] { new Vector3(0f, 0f, 0f), new Vector3(0.01f, 0.5f, 0.5f), new Vector3(0.5f, 0.55f, 0.55f), new Vector3(0.52f, 0.5f, 0.5f), new Vector3(0.53f, 0f, 0f) };
            CharObj("Crow's Nest", ship, CharLathe(nest, 24, 12), m.Wood, new Vector3(0f, deckY + 7.6f, -1.0f), Quaternion.identity);
            // Bowsprit and jib.
            StoryRope(ship, "Bowsprit", new Vector3(0f, 0.62f * S, 4.4f), new Vector3(0f, 0.95f * S, 7.6f), 0.11f, m.WoodDark, false);
            var jib = PM.Sail(new Vector3(0f, 0f, 0f), new Vector3(0f, 0.02f, 0.05f), new Vector3(0f, 6.6f, -2.9f), new Vector3(0f, 6.6f, -2.95f), 0.35f, cream, staveCol, 3);
            MeshObj("Jib", ship, SaveMesh(jib.ToMesh("ShipJib"), "ShipJib"), m.SailCloth, new Vector3(0f, 0.95f * S + 0.05f, 7.3f), Quaternion.Euler(0f, 180f, 0f), Vector3.one, isStatic: false);
            // Figurehead: a great spiralled conch, the Tidecallers' sign.
            var conch = new B();
            for (int k = 0; k < 5; k++)
            {
                float t = k / 4f;
                conch.Append(PM.Blob(140f + k, new Color(1f, 0.86f, 0.78f), new Color(0.92f, 0.6f, 0.55f), 0.05f, 1),
                    Matrix4x4.TRS(new Vector3(0f, 0.1f * Mathf.Sin(t * 6f), t * 0.6f), Quaternion.Euler(0f, 0f, t * 140f), Vector3.one * Mathf.Lerp(0.34f, 0.1f, t)), Color.white);
            }
            MeshObj("Conch Figurehead", ship, SaveMesh(conch.ToMesh("ShipConch"), "ShipConch"), m.Roof, new Vector3(0f, 0.62f * S, 4.75f), Quaternion.Euler(-20f, 0f, 0f), Vector3.one, isStatic: false);
            // Rails along the gunwales: posts and a top rail.
            foreach (float sx in new[] { -1f, 1f })
            {
                StoryRope(ship, "Rail", new Vector3(sx * 2.0f, deckY + 1.05f, -4.2f), new Vector3(sx * 1.75f, deckY + 1.15f, 3.2f), 0.05f, m.Wood, false);
                for (int i = 0; i < 6; i++)
                {
                    float z = Mathf.Lerp(-4.2f, 3.2f, i / 5f);
                    float x = sx * Mathf.Lerp(2.0f, 1.75f, i / 5f);
                    StoryRope(ship, "Rail Post", new Vector3(x, deckY + 0.3f, z), new Vector3(x, deckY + 1.08f, z), 0.04f, m.WoodDark, false);
                }
            }
            // Bow and stern wash, so she reads as moving through the water.
            ship.gameObject.SetActive(false); // sails in after Pip's rescue
        }

        // ------------------------------------------------------------------ the crew

        private sealed class StorySailorLook
        {
            public string Name, Id, Hat = "none", Prop = "none";
            public Color Shirt, Stripe, Trousers, Boots, Skin, Hair, Scarf, NameColor;
            public bool Stripes = true, Beard, Coat;
            public Vector3 Scale = Vector3.one;
            public float Pitch = 1.5f;
            public float Height = 1.8f, Radius = 0.38f; // collider (the sculpted body is built at true size)
            public string[] Lines;
        }

        private static void StoryBuildCrew(IslandGenerator gen, Transform island, Mats m, Transform parent, Vector3 land)
        {
            var crew = new GameObject("The Tidecallers").transform;
            crew.SetParent(parent, false);
            // Laid out in the dock's frame (x seaward, z to the dock's left), so it turns with the dock.
            Vector3 Frame(Vector3 o) => HomeDockOffset(island, o.x, o.y, o.z);
            Vector3 seaward = HomeDockDir(island);
            float dockTurn = Mathf.Atan2(seaward.x, seaward.z) * Mathf.Rad2Deg - 90f;
            Vector3 look = Frame(new Vector3(-1f, 0f, 0.15f)); // toward the island

            var looks = new[]
            {
                new StorySailorLook
                {
                    Name = "Captain Isolde Brine", Id = "captain", Hat = "captain", Coat = true, Stripes = false,
                    Shirt = new Color(0.14f, 0.24f, 0.42f), Stripe = new Color(0.96f, 0.78f, 0.36f), Trousers = new Color(0.9f, 0.88f, 0.8f),
                    Boots = new Color(0.24f, 0.16f, 0.12f), Skin = new Color(0.78f, 0.56f, 0.42f), Hair = new Color(0.86f, 0.86f, 0.84f),
                    Scarf = new Color(0.12f, 0.6f, 0.62f), NameColor = new Color(0.36f, 0.86f, 0.82f), Scale = new Vector3(1.05f, 1.08f, 1.05f), Pitch = 1.45f, Height = 1.98f, Radius = 0.36f,
                    Lines = new[] { "Ahoy! Give us a moment, friend - it's rude to stop a shanty halfway." },
                },
                new StorySailorLook
                {
                    Name = "Bosun Tamsin", Id = "tamsin", Hat = "bandana", Prop = "drum", Beard = true,
                    Shirt = new Color(0.97f, 0.95f, 0.9f), Stripe = new Color(0.82f, 0.24f, 0.22f), Trousers = new Color(0.3f, 0.34f, 0.46f),
                    Boots = new Color(0.2f, 0.16f, 0.14f), Skin = new Color(0.62f, 0.42f, 0.3f), Hair = new Color(0.2f, 0.13f, 0.1f),
                    Scarf = new Color(0.86f, 0.26f, 0.22f), NameColor = new Color(1f, 0.55f, 0.45f), Scale = new Vector3(1.28f, 1.08f, 1.22f), Pitch = 1.1f, Height = 1.85f, Radius = 0.46f,
                    Lines = new[]
                    {
                        "Heave and ho, and a song to go! ...Sorry. Habit. We sing everything aboard the Refrain. Breakfast. Bedtime. Arguments.",
                        "I'm Tamsin, bosun. I keep the beat for the crew on this old drum. Lose the beat at sea and you lose your way - that's what the Captain says.",
                    },
                },
                new StorySailorLook
                {
                    Name = "Wick", Id = "wick", Hat = "beanie", Prop = "spyglass",
                    Shirt = new Color(0.97f, 0.95f, 0.9f), Stripe = new Color(0.2f, 0.36f, 0.66f), Trousers = new Color(0.62f, 0.5f, 0.34f),
                    Boots = new Color(0.25f, 0.2f, 0.16f), Skin = new Color(0.96f, 0.78f, 0.64f), Hair = new Color(0.9f, 0.72f, 0.36f),
                    Scarf = new Color(0.98f, 0.8f, 0.3f), NameColor = new Color(0.55f, 0.78f, 1f), Scale = new Vector3(0.9f, 1.2f, 0.9f), Pitch = 1.7f, Height = 1.95f, Radius = 0.3f,
                    Lines = new[]
                    {
                        "Wick. Lookout. I've had my glass on that fortress three nights running.",
                        "Grey walls, no windows, and not a single sound coming out. Even the waves go quiet round it. Gives me the shivers.",
                    },
                },
                new StorySailorLook
                {
                    Name = "Oyo", Id = "oyo", Hat = "none", Prop = "squeezebox", Stripes = false,
                    Shirt = new Color(0.98f, 0.72f, 0.22f), Stripe = new Color(0.98f, 0.9f, 0.6f), Trousers = new Color(0.24f, 0.5f, 0.42f),
                    Boots = new Color(0.6f, 0.26f, 0.2f), Skin = new Color(0.44f, 0.29f, 0.2f), Hair = new Color(0.1f, 0.07f, 0.07f),
                    Scarf = new Color(0.36f, 0.72f, 0.92f), NameColor = new Color(1f, 0.86f, 0.4f), Scale = new Vector3(1.15f, 0.86f, 1.12f), Pitch = 2.1f, Height = 1.45f, Radius = 0.42f,
                    Lines = new[]
                    {
                        "Ooh, is that a Helix? The twisty singing one? Can you play it? Play something!",
                        "When this is all over you're joining our band. I've decided. I'm Oyo, by the way. Squeezebox. Best on the seven seas. Only one on the seven seas, but still.",
                    },
                },
            };
            Vector3[] offsets = { new Vector3(-0.6f, 0f, -2.0f), new Vector3(-1.4f, 0f, -3.6f), new Vector3(0.2f, 0f, -4.9f), new Vector3(-1.9f, 0f, -0.5f) };
            for (int i = 0; i < looks.Length; i++)
            {
                Vector3 at = StoryGroundAt(gen, island, land + Frame(offsets[i]));
                var v = StoryBuildSailor(crew, at, PeopleYaw(at, at + look + Frame(new Vector3(0f, 0f, (i - 1.5f) * 0.3f))), m, looks[i]);
                v.gameObject.SetActive(false); // they come ashore when the ship arrives
            }

            // The rowboat they came ashore in, pulled up on the sand.
            Vector3 boatAt = StoryGroundAt(gen, island, land + Frame(new Vector3(1.4f, 0f, -1.4f)));
            var row = PM.Hull(2.4f, 1.1f, new Color(0.96f, 0.9f, 0.8f), new Color(0.12f, 0.44f, 0.5f), new Color(0.5f, 0.18f, 0.16f), new Color(0.72f, 0.52f, 0.34f), new Color(0.42f, 0.28f, 0.19f));
            var rb = MeshObj("Tidecaller Rowboat", crew, SaveMesh(row.ToMesh("Rowboat"), "Rowboat"), m.Roof, boatAt + Vector3.up * 0.25f, Quaternion.Euler(4f, 70f + dockTurn, 8f), Vector3.one, isStatic: false);
            StoryRope(rb, "Oar", new Vector3(-0.3f, 0.45f, -0.6f), new Vector3(0.4f, 0.5f, 0.7f), 0.03f, m.Wood, false);
        }

        private static readonly bool UseStylisedCaptain = true, UseStylisedTamsin = true, UseStylisedWick = true, UseStylisedOyo = true;

        private static Villager StoryBuildSailor(Transform parent, Vector3 pos, float yaw, Mats m, StorySailorLook L)
        {
            float capH = L.Height;
            var v = PeopleRoot(parent, "Villager - " + L.Name, pos, yaw, capH, L.Radius, out var body);
            // Each sailor is sculpted at true size to match the concept sheets (docs/concept-art/characters).
            switch (L.Id)
            {
                case "captain": CrewBuildCaptain(body, v, m); break;
                case "tamsin": CrewBuildTamsin(body, v, m); break;
                case "wick": CrewBuildWick(body, v, m); break;
                default: CrewBuildOyo(body, v, m); break;
            }
            // Stylised crew built from the concept sheets (replaces the sculpted body above; kept if it fails).
            bool stylisedCrew = L.Id == "captain" ? UseStylisedCaptain : L.Id == "tamsin" ? UseStylisedTamsin : L.Id == "wick" ? UseStylisedWick : UseStylisedOyo;
            if (stylisedCrew) AsaRealisticTrial.BuildVillagerBody(L.Id, body, v);

            v.displayName = L.Name;
            v.nameColor = L.NameColor;
            v.body = body;
            v.voicePitch = L.Pitch;
            v.wanderRadius = 0f;
            v.idleSeconds = new Vector2(3f, 7f);
            v.breathRate = 0.3f;
            v.breathAmount = 0.03f;
            v.stepBounce = 0.03f;
            v.noticeRange = 7f;
            v.lines = L.Lines;
            v.linesAfterStone = new string[0];
            v.linesAfterWarden = new string[0];
            var npc = v.gameObject.AddComponent<StoryNpc>();
            npc.storyId = L.Id;
            npc.markerHeight = capH + 0.45f;
            return v;
        }

        // ================================================================== crew sculpting helpers
        // Everything is built in the sailor's body space: feet at y 0, facing +Z, +X is the sailor's right.

        private static readonly Matrix4x4 CrewI = Matrix4x4.identity;

        private static Material CrewMat(string key, Color c, bool outline = true) => Mats.Toon("Tide" + key, c, false, outline);

        /// <summary>A toon material tinted by vertex colour (patterned cloth, stripes, scales, fins).</summary>
        private static Material CrewVc(string key, bool outline = true) => Mats.Toon("Tide" + key, Color.white, true, outline);

        /// <summary>A vertex colour with alpha 0 (alpha drives the toon shader's wind sway).</summary>
        private static Color CrewCol(float r, float g, float b) => new Color(r, g, b, 0f);

        private static Material CrewBrass()
        {
            var brass = Mats.Toon("TideBrass", new Color(0.95f, 0.74f, 0.32f));
            Mats.SetColor(brass, "_SpecColor", new Color(1f, 0.95f, 0.8f));
            Mats.SetFloat(brass, "_SpecSize", 0.1f);
            return brass;
        }

        /// <summary>A lathe profile sampled into a table, for laying straps and panels on a torso.</summary>
        private sealed class CrewProfile
        {
            private readonly float[] _y, _rx, _rz;

            public CrewProfile(Vector3[] keys)
            {
                const int n = 240;
                _y = new float[n + 1];
                _rx = new float[n + 1];
                _rz = new float[n + 1];
                for (int i = 0; i <= n; i++)
                {
                    Vector3 k = CharSpline(keys, i / (float)n);
                    _y[i] = k.x;
                    _rx[i] = k.y;
                    _rz[i] = k.z;
                }
            }

            public Vector2 At(float y)
            {
                int n = _y.Length;
                if (y <= _y[0]) return new Vector2(_rx[0], _rz[0]);
                for (int i = 1; i < n; i++)
                    if (_y[i] >= y)
                    {
                        float t = Mathf.InverseLerp(_y[i - 1], _y[i], y);
                        return new Vector2(Mathf.Lerp(_rx[i - 1], _rx[i], t), Mathf.Lerp(_rz[i - 1], _rz[i], t));
                    }
                return new Vector2(_rx[n - 1], _rz[n - 1]);
            }

            public Vector3 Normal(float y, float th)
            {
                Vector2 r = At(y);
                return new Vector3(Mathf.Cos(th) / Mathf.Max(r.x, 0.01f), 0f, Mathf.Sin(th) / Mathf.Max(r.y, 0.01f)).normalized;
            }

            public Vector3 Point(float y, float th, float off)
            {
                Vector2 r = At(y);
                return new Vector3(Mathf.Cos(th) * r.x, y, Mathf.Sin(th) * r.y) + Normal(y, th) * off;
            }

            /// <summary>The point x along the surface (seen from outside: +x to the right) and at height y on the side facing angle thc.</summary>
            public Vector3 XY(float thc, float x, float y, float off) => Point(y, Angle(thc, x, y), off);

            public Vector3 NormalXY(float thc, float x, float y) => Normal(y, Angle(thc, x, y));

            private float Angle(float thc, float x, float y)
            {
                Vector2 r = At(y);
                float sp = Mathf.Sqrt(r.x * Mathf.Sin(thc) * r.x * Mathf.Sin(thc) + r.y * Mathf.Cos(thc) * r.y * Mathf.Cos(thc));
                return thc - x / Mathf.Max(sp, 0.02f);
            }
        }

        /// <summary>
        /// A closed thin shell round a mid-surface mid(s, t) (s across 0..1, t along 0..1): a lens cross-section,
        /// thick(s, t) at the middle, tapering to knife edges at s 0 and 1. Fade thick to 0 at t 0 / 1 to close the ends.
        /// </summary>
        private static B CrewSheet(System.Func<float, float, Vector3> mid, System.Func<float, float, float> thick, int nu, int nv,
            System.Func<float, float, Color> col = null)
        {
            System.Func<float, float, Vector3> nrm = (qs, qt) =>
            {
                const float e = 0.002f;
                Vector3 nn = Vector3.Cross(mid(qs + e, qt) - mid(qs - e, qt), mid(qs, qt + e) - mid(qs, qt - e));
                return nn.sqrMagnitude > 1e-14f ? nn.normalized : Vector3.zero;
            };
            System.Func<float, float> sOf = qu => 0.5f - 0.5f * Mathf.Cos(qu * Mathf.PI * 2f);
            System.Func<float, float, Vector3> P = (qu, qt) =>
            {
                float ls = sOf(qu), lt = Mathf.Clamp01(qt);
                return mid(ls, lt) + nrm(ls, lt) * (thick(ls, lt) * Mathf.Sin(qu * Mathf.PI * 2f));
            };
            System.Func<float, float, Color> vc = null;
            if (col != null) vc = (qu, qt) => col(sOf(qu), Mathf.Clamp01(qt));
            return CharSurface(P, (qu, qt) => mid(sOf(qu), Mathf.Clamp01(qt)), nu, nv, vc);
        }

        /// <summary>A puffed flat shape (outline round centre) in the plane through o spanned by right / up, optionally bent along its normal.</summary>
        private static B CrewFlat(Vector3 o, Vector3 right, Vector3 up, System.Func<float, Vector2> outline, float thick,
            System.Func<float, float, float> bend = null, int nu = 28, int nv = 10, System.Func<float, float, Color> col = null, Vector2 centre = default)
        {
            Vector3 rr = right.normalized, uu = up.normalized;
            Vector3 nn = Vector3.Cross(rr, uu).normalized;
            System.Func<float, float, Vector3> mapP = (qx, qy) => o + rr * qx + uu * qy + nn * (bend != null ? bend(qx, qy) : 0f);
            return CharPanel(mapP, (qx, qy) => CharMapNormal(mapP, qx, qy), centre, outline, thick, 0f, nu, nv, col);
        }

        private static Vector2 CrewCentre(Vector2[] pts)
        {
            Vector2 c = Vector2.zero;
            foreach (var p in pts) c += p;
            return c / Mathf.Max(1, pts.Length);
        }

        /// <summary>Outline of a polygon (star-shaped about c), as the boundary point in direction th from c.</summary>
        private static System.Func<float, Vector2> CrewPoly(Vector2[] pts, Vector2 c)
        {
            return th =>
            {
                Vector2 d = new Vector2(Mathf.Cos(th), Mathf.Sin(th));
                float best = 0f;
                bool hit = false;
                for (int i = 0; i < pts.Length; i++)
                {
                    Vector2 a = pts[i] - c, e = pts[(i + 1) % pts.Length] - pts[i];
                    float den = d.x * e.y - d.y * e.x;
                    if (Mathf.Abs(den) < 1e-9f) continue;
                    float t = (a.x * e.y - a.y * e.x) / den;
                    float s = (a.x * d.y - a.y * d.x) / den;
                    if (s < -1e-4f || s > 1f + 1e-4f || t <= 0f) continue;
                    if (!hit || t < best) { best = t; hit = true; }
                }
                return d * (hit ? best : 0f);
            };
        }

        /// <summary>A scale / shield outline: rounded top (+y), tapering to a point at the bottom (-y).</summary>
        private static System.Func<float, Vector2> CrewShield(float w, float top, float bottom)
        {
            return th =>
            {
                float c = Mathf.Cos(th), s = Mathf.Sin(th);
                if (s >= 0f) return new Vector2(w * c, top * s);
                float k = -s;
                return new Vector2(w * c * (1f - 0.5f * k * k), -bottom * Mathf.Pow(k, 0.8f));
            };
        }

        private static System.Func<float, Vector2> CrewStar(int points, float inner, float outer, float sharp)
        {
            return th =>
            {
                float k = Mathf.Pow(Mathf.Abs(Mathf.Cos(th * points * 0.5f)), sharp);
                float r = Mathf.Lerp(inner, outer, k);
                return new Vector2(Mathf.Cos(th) * r, Mathf.Sin(th) * r);
            };
        }

        /// <summary>A lathe (keys: y, radiusX, radiusZ) with per-vertex colour col(angle, y): stripes and bands.</summary>
        private static B CrewLatheVc(Vector3[] keys, int nu, int nv, System.Func<float, float, float> radial, System.Func<float, float, Color> col)
        {
            System.Func<float, float, Vector3> P = (qu, qt) =>
            {
                Vector3 k = CharSpline(keys, qt);
                float th = qu * Mathf.PI * 2f;
                float r = radial != null ? radial(th, k.x) : 1f;
                return new Vector3(Mathf.Cos(th) * k.y * r, k.x, Mathf.Sin(th) * k.z * r);
            };
            return CharSurface(P, (qu, qt) => new Vector3(0f, CharSpline(keys, qt).x, 0f), nu, nv,
                (qu, qt) => col(qu * Mathf.PI * 2f, CharSpline(keys, qt).x));
        }

        /// <summary>A round limb with colour along its length (striped sleeves).</summary>
        private static B CrewLimbC(Vector3[] pts, float r0, float r1, float rMid, System.Func<float, Color> col)
        {
            System.Func<float, float> w = qa =>
            {
                float r = rMid > 0f ? (qa < 0.5f ? Mathf.Lerp(r0, rMid, qa * 2f) : Mathf.Lerp(rMid, r1, qa * 2f - 1f)) : Mathf.Lerp(r0, r1, qa);
                return r * CharCap(qa, 0.15f);
            };
            return CharTube(pts, CharFill(Vector3.forward, pts.Length), w, w, 64, 16, false, (qa, qb) => col(qb));
        }

        /// <summary>A panel (polygon in surface x / height y) laid on a lathe on the side facing thc.</summary>
        private static B CrewLathePanel(CrewProfile pr, float thc, Vector2[] poly, float off, float thick, int nu = 36, int nv = 10)
        {
            Vector2 c = CrewCentre(poly);
            return CharPanel((qx, qy) => pr.XY(thc, qx, qy, 0f), (qx, qy) => pr.NormalXY(thc, qx, qy), c, CrewPoly(poly, c), thick, off, nu, nv);
        }

        /// <summary>A flat strap laid over a lathe through (height, angle) points, with optional free end points.</summary>
        private static B CrewLatheStrap(CrewProfile pr, Vector2[] path, float off, float width, float thick, Vector3[] extra = null)
        {
            var pts = new List<Vector3>();
            var ups = new List<Vector3>();
            foreach (var q in path)
            {
                pts.Add(pr.Point(q.x, q.y, off));
                ups.Add(pr.Normal(q.x, q.y));
            }
            if (extra != null)
                foreach (var e in extra)
                {
                    pts.Add(e);
                    ups.Add(ups[ups.Count - 1]);
                }
            return CharTube(pts.ToArray(), ups.ToArray(), qa => width * CharCap(qa, 0.015f), qa => thick * CharCap(qa, 0.015f), pts.Count * 10, 8);
        }

        /// <summary>A row of hanging threads between a and b (scarf and sash fringes, tassels).</summary>
        private static void CrewFringe(B into, Vector3 a, Vector3 b, int n, Vector3 hang, float r, Color tint)
        {
            for (int i = 0; i < n; i++)
            {
                float f = n == 1 ? 0.5f : i / (float)(n - 1);
                Vector3 p = Vector3.Lerp(a, b, f);
                float len = 0.75f + 0.25f * Mathf.Sin(i * 2.3f + 0.7f);
                Vector3 wob = new Vector3(0.004f * Mathf.Sin(i * 1.7f), 0f, 0.003f * Mathf.Cos(i * 2.1f));
                into.Append(CharLimb(new[] { p, p + hang * (0.5f * len) + wob, p + hang * len + wob * 1.5f }, r, r * 0.75f, Vector3.forward, 0.3f, -1f, 6, 6), CrewI, tint);
            }
        }

        /// <summary>A boot: shaft, rounded foot, sole and heel, with buckled straps at the given heights.</summary>
        private static void CrewBoot(B leather, B sole, B straps, B brass, float x, float top, float r, float foot, float[] strapYs, float outSide)
        {
            var W = Color.white;
            leather.Append(CharLimb(new[] { new Vector3(x, top, 0f), new Vector3(x, (top + 0.09f) * 0.5f, 0.006f), new Vector3(x, 0.09f, 0.016f) }, r, r * 0.92f, Vector3.forward, 0.1f), CrewI, W);
            float fy = 0.062f * foot;
            leather.Append(CharEllipsoid(new Vector3(0.078f, 0.062f, 0.14f) * foot, 24, 14, 0.6f, qp =>
                {
                    if (qp.y < -0.7f * fy) qp.y = Mathf.Lerp(qp.y, -0.75f * fy, 0.6f);
                    return qp;
                }),
                Matrix4x4.Translate(new Vector3(x, fy + 0.012f, 0.055f * foot)), W);
            sole.Append(CharEllipsoid(new Vector3(0.083f * foot, 0.016f, 0.15f * foot), 24, 10, 0.5f), Matrix4x4.Translate(new Vector3(x, 0.017f, 0.055f * foot)), W);
            sole.Append(CharEllipsoid(new Vector3(0.066f * foot, 0.03f, 0.05f * foot), 16, 10, 0.4f), Matrix4x4.Translate(new Vector3(x, 0.03f, -0.05f * foot)), W);
            foreach (float sy in strapYs)
            {
                float rr = r * Mathf.Lerp(0.92f, 1f, Mathf.InverseLerp(0.09f, top, sy)) + 0.006f;
                float z = 0.016f * (1f - Mathf.InverseLerp(0.09f, top, sy));
                straps.Append(CharRing(new Vector3(x, sy, z), Vector3.up, rr, rr, 0.013f, 0.007f, 28), CrewI, W);
                brass.Append(CharRing(new Vector3(x + outSide * (rr + 0.01f), sy, z), Vector3.right, 0.016f, 0.014f, 0.004f, 0.005f, 16), CrewI, W);
            }
        }

        /// <summary>The Villager-wired head (PeopleHead), scaled as one so the standard face parameters still apply.</summary>
        private static Transform CrewHead(Transform body, Villager v, Vector3 at, float scale, CharHead hs, CharFaceStyle st, Material skin,
            string mouth, Vector3 nose, Vector2 noseAt, Material noseMat, Vector3 ear)
        {
            var head = PeopleHead(body, at, hs, st, skin, v, mouth, nose, noseAt, noseMat, ear);
            head.localScale = Vector3.one * scale;
            return head;
        }

        /// <summary>
        /// A beard shell over the jaw: phi round the head from the front (±phiMax), elevation from the top edge
        /// (eCentre under the mouth, rising to eSide at the sideburns) down to eBottom under the chin.
        /// </summary>
        private static B CrewBeard(CharHead hs, float phiMax, float eCentre, float eSide, float eBottom, float thick, float lump, float chin)
        {
            System.Func<float, float, Vector3> dirOf = (qs, qt) =>
            {
                float phi = Mathf.LerpUnclamped(-phiMax, phiMax, qs);
                float top = Mathf.Lerp(eCentre, eSide, CharSmooth(0.28f, 1.05f, Mathf.Abs(phi)));
                float el = Mathf.LerpUnclamped(top, eBottom, qt);
                return new Vector3(Mathf.Sin(phi) * Mathf.Cos(el), Mathf.Sin(el), Mathf.Cos(phi) * Mathf.Cos(el));
            };
            return CrewSheet((qs, qt) => hs.Surface(dirOf(qs, qt)), (qs, qt) =>
            {
                float phi = Mathf.Lerp(-phiMax, phiMax, qs);
                float fade = Mathf.Pow(Mathf.Sin(Mathf.Clamp01(qt) * Mathf.PI), 0.55f);
                float bulge = 1f + chin * Mathf.Max(0f, Mathf.Cos(phi)) * CharSmooth(0.15f, 0.65f, qt);
                float lumps = 1f + lump * Mathf.Sin(qs * 43f + qt * 7f) * Mathf.Sin(qt * 31f + qs * 11f);
                return thick * fade * bulge * lumps;
            }, 64, 30);
        }

        private static B CrewMoustache(CharHead hs, float y, float half, float droop, float w, float t, float off)
        {
            var pts = new Vector3[7];
            var ups = new Vector3[7];
            for (int i = 0; i < 7; i++)
            {
                float nx = i / 3f - 1f;
                float px = nx * half, py = y - droop * nx * nx + 0.004f * (1f - nx * nx);
                ups[i] = hs.NormalAt(px, py);
                pts[i] = hs.On(px, py, off);
            }
            return CharTube(pts, ups, qa => w * (0.5f + 0.5f * Mathf.Sin(Mathf.PI * qa)) * CharCap(qa, 0.08f), qa => t * CharCap(qa, 0.08f), 40, 10);
        }

        /// <summary>Wavy locks hanging from the scalp between two angles round the head (phi from the front).</summary>
        private static B CrewHangLocks(CharHead hs, float phiFrom, float phiTo, int n, float rootEl, float len, float w, float t, float wave, float outAmt, float seed)
        {
            var b = new B();
            for (int i = 0; i < n; i++)
            {
                float f = n == 1 ? 0.5f : i / (float)(n - 1);
                float phi = Mathf.Lerp(phiFrom, phiTo, f) + 0.05f * Mathf.Sin(i * 3.1f + seed);
                float el = rootEl + 0.06f * Mathf.Sin(i * 1.9f + seed);
                Vector3 dir = new Vector3(Mathf.Sin(phi) * Mathf.Cos(el), Mathf.Sin(el), Mathf.Cos(phi) * Mathf.Cos(el));
                Vector3 root = hs.OnDir(dir, 0.01f);
                Vector3 outw = new Vector3(Mathf.Sin(phi), 0f, Mathf.Cos(phi));
                Vector3 side = new Vector3(Mathf.Cos(phi), 0f, -Mathf.Sin(phi));
                float l = len * (0.8f + 0.2f * Mathf.Sin(i * 2.7f + seed));
                var pts = new Vector3[5];
                var ups = new Vector3[5];
                for (int k = 0; k < 5; k++)
                {
                    float tt = k / 4f;
                    pts[k] = root + Vector3.down * (l * tt) + outw * (outAmt * Mathf.Sin(tt * Mathf.PI * 0.8f) + 0.01f * tt) + side * (wave * Mathf.Sin(tt * Mathf.PI * 2f + i));
                    ups[k] = outw;
                }
                float ww = w, tk = t;
                b.Append(CharTube(pts, ups, qa => ww * (1f - 0.55f * qa) * CharCap(qa, 0.1f), qa => tk * (1f - 0.4f * qa) * CharCap(qa, 0.1f), 24, 8), CrewI, Color.white);
            }
            return b;
        }

        /// <summary>A shingle plate (a scale) at p on a surface with outward normal n, its point trailing along 'down'; the tip lifts off.</summary>
        private static B CrewPlate(Vector3 p, Vector3 n, Vector3 down, float w, float top, float bottom, float thick, float lift, float curve,
            System.Func<float, float, Color> col)
        {
            Vector3 nn = n.normalized;
            Vector3 up = -(down - nn * Vector3.Dot(down, nn)).normalized;
            Vector3 right = Vector3.Cross(up, nn);
            return CrewFlat(p, right, up, CrewShield(w, top, bottom), thick, (qx, qy) => -lift * qy - curve * qx * qx, 26, 10, col);
        }

        /// <summary>A coil of rope: loops round 'axis' stacked along it.</summary>
        private static B CrewCoil(Vector3 c, Vector3 axis, float rx, float rz, int loops, float r)
        {
            var b = new B();
            Vector3 ax = axis.normalized;
            for (int i = 0; i < loops; i++)
            {
                float k = i - (loops - 1) * 0.5f;
                float ph = i * 1.3f;
                b.Append(CharRing(c + ax * (k * r * 1.7f), ax, rx * (1f + 0.04f * Mathf.Sin(i * 2.1f)), rz * (1f + 0.05f * Mathf.Cos(i * 1.3f)), r, r, 30,
                    qa => 0.006f * Mathf.Sin(qa * 2f + ph)), CrewI, Color.white);
            }
            return b;
        }

        /// <summary>A leather pouch at c with its face toward n (size: half width, half height, half depth), a flap and a stud.</summary>
        private static void CrewPouch(B leather, B flap, B brass, Vector3 c, Vector3 n, Vector3 size)
        {
            Vector3 nn = n.normalized;
            Vector3 right = Vector3.Cross(Vector3.up, nn).normalized;
            Quaternion rot = Quaternion.LookRotation(nn, Vector3.up);
            leather.Append(CharEllipsoid(size, 20, 14, 0.35f), Matrix4x4.TRS(c, rot, Vector3.one), Color.white);
            Vector2[] fp =
            {
                new Vector2(-size.x * 1.05f, size.y * 1.02f), new Vector2(size.x * 1.05f, size.y * 1.02f), new Vector2(size.x, -size.y * 0.15f),
                new Vector2(0f, -size.y * 0.45f), new Vector2(-size.x, -size.y * 0.15f),
            };
            Vector2 fc = CrewCentre(fp);
            flap.Append(CrewFlat(c + nn * (size.z * 0.98f), right, Vector3.up, CrewPoly(fp, fc), 0.005f, null, 30, 8, null, fc), CrewI, Color.white);
            brass.Append(CharEllipsoid(new Vector3(0.011f, 0.011f, 0.006f), 10, 8), Matrix4x4.TRS(c + nn * (size.z + 0.008f) + Vector3.up * (-size.y * 0.35f), rot, Vector3.one), Color.white);
        }

        /// <summary>A sewn-on cloth patch conforming to a roughly cylindrical leg (axis point, outward direction, radius).</summary>
        private static B CrewPatch(Vector3 axisPt, Vector3 n, float radius, float w, float h, float tilt)
        {
            Vector3 nn = new Vector3(n.x, 0f, n.z).normalized;
            Vector3 right = Vector3.Cross(Vector3.up, nn).normalized;
            Quaternion q = Quaternion.AngleAxis(tilt, nn);
            Vector2[] poly = { new Vector2(-w, h), new Vector2(w * 0.9f, h * 1.05f), new Vector2(w * 1.05f, -h * 0.9f), new Vector2(-w * 0.95f, -h) };
            Vector2 c = CrewCentre(poly);
            float rad = radius;
            return CrewFlat(axisPt + nn * (radius + 0.003f), q * right, q * Vector3.up, CrewPoly(poly, c), 0.004f, (qx, qy) => -(qx * qx) / (2f * rad), 30, 8, null, c);
        }

        /// <summary>The captain's coat skirt, one half (side +1 right, -1 left): s from the front opening round to the back vent, t from waist to hem.</summary>
        private static Vector3 CrewCoatSkirt(float side, float s, float t)
        {
            float g = 0.2f + 0.55f * t, b = 0.025f + 0.1f * t;
            float th = side > 0f
                ? Mathf.LerpUnclamped(Mathf.PI * 0.5f - g, -Mathf.PI * 0.5f + b, s)
                : Mathf.LerpUnclamped(Mathf.PI * 0.5f + g, Mathf.PI * 1.5f - b, s);
            float f = Mathf.Pow(Mathf.Clamp(t, 0f, 1.1f), 1.15f);
            float rx = Mathf.LerpUnclamped(0.214f, 0.34f, f), rz = Mathf.LerpUnclamped(0.168f, 0.29f, f);
            float fold = 1f + 0.035f * f * Mathf.Sin(th * 7f + 0.6f);
            float back = 0.5f - 0.5f * Mathf.Sin(th);
            float y = Mathf.LerpUnclamped(0.92f, 0.38f - 0.06f * back, t);
            return new Vector3(Mathf.Cos(th) * rx * fold, y, Mathf.Sin(th) * rz * fold);
        }

        private static Vector3 CrewSkirtOut(float side, float s, float t)
        {
            Vector3 p = CrewCoatSkirt(side, s, t);
            Vector3 h = new Vector3(p.x, 0f, p.z).normalized;
            return p + h * 0.004f;
        }

        // ================================================================== Captain Isolde Brine

        private static void CrewBuildCaptain(Transform body, Villager v, Mats m)
        {
            var I = CrewI;
            var W = Color.white;
            var navy = CrewMat("CapCoat", new Color(0.13f, 0.17f, 0.32f));
            var gold = CrewMat("CapGold", new Color(0.9f, 0.7f, 0.32f), false);
            var brass = CrewBrass();
            var leather = CrewMat("CapLeather", new Color(0.45f, 0.26f, 0.15f));
            var leatherDk = CrewMat("CapLeatherDark", new Color(0.33f, 0.19f, 0.11f));
            var bootMat = CrewMat("CapBoots", new Color(0.34f, 0.22f, 0.14f));
            var soleMat = CrewMat("CapSole", new Color(0.17f, 0.12f, 0.09f));
            var breeches = CrewMat("CapBreeches", new Color(0.93f, 0.87f, 0.72f));
            var vestMat = CrewMat("CapVest", new Color(0.5f, 0.3f, 0.16f));
            var shirtMat = CrewMat("CapShirt", new Color(0.97f, 0.94f, 0.86f));
            var skin = CrewMat("CapSkin", new Color(0.88f, 0.64f, 0.5f));
            var hair = CrewMat("CapHair", new Color(0.8f, 0.79f, 0.77f));
            var ropeMat = CrewMat("CapRope", new Color(0.8f, 0.67f, 0.43f));
            var hatMat = CrewMat("CapHat", new Color(0.12f, 0.15f, 0.28f));
            var scarfMat = CrewVc("CapScarfVC");
            var brassB = new B();
            var goldB = new B();
            var leatherB = new B();
            var navyB = new B();
            var skinB = new B();

            // Tall cuffed, buckled boots under cream breeches.
            var boots = new B();
            var soles = new B();
            var legs = new B();
            Vector3[] hips = { new Vector3(0.64f, 0f, 0f), new Vector3(0.65f, 0.17f, 0.135f), new Vector3(0.76f, 0.19f, 0.15f), new Vector3(0.88f, 0.19f, 0.15f), new Vector3(0.9f, 0f, 0f) };
            legs.Append(CharLathe(hips, 40, 20), I, W);
            foreach (float sx in new[] { -1f, 1f })
            {
                float x = sx * 0.115f;
                legs.Append(CharLimb(new[] { new Vector3(sx * 0.1f, 0.84f, 0f), new Vector3(sx * 0.118f, 0.64f, 0.012f), new Vector3(x, 0.47f, 0.01f) },
                    0.1f, 0.07f, Vector3.forward, 0.12f, 0.104f), I, W);
                CrewBoot(boots, soles, leatherB, brassB, x, 0.54f, 0.074f, 1.05f, new[] { 0.15f, 0.41f }, sx);
                boots.Append(CharRing(new Vector3(x, 0.5f, 0.008f), Vector3.up, 0.094f, 0.092f, 0.05f, 0.022f, 30), I, W);
            }
            CharObj("Legs", body, legs, breeches, Vector3.zero, Quaternion.identity);
            CharObj("Boots", body, boots, bootMat, Vector3.zero, Quaternion.identity);
            CharObj("Soles", body, soles, soleMat, Vector3.zero, Quaternion.identity);

            // The long navy coat: body, and a skirt open at the front with a back vent.
            Vector3[] coat =
            {
                new Vector3(0.84f, 0f, 0f), new Vector3(0.845f, 0.19f, 0.15f), new Vector3(0.92f, 0.2f, 0.155f), new Vector3(1.06f, 0.212f, 0.16f),
                new Vector3(1.22f, 0.232f, 0.168f), new Vector3(1.36f, 0.245f, 0.172f), new Vector3(1.44f, 0.226f, 0.16f), new Vector3(1.5f, 0.15f, 0.12f),
                new Vector3(1.545f, 0.08f, 0.075f), new Vector3(1.56f, 0f, 0f),
            };
            var pr = new CrewProfile(coat);
            navyB.Append(CharLathe(coat, 60, 48, (qa, qb) => 1f + 0.01f * Mathf.Sin(qa * 6f + qb * 9f)), I, W);
            foreach (float sd in new[] { -1f, 1f })
            {
                float side = sd;
                navyB.Append(CrewSheet((qs, qt) => CrewCoatSkirt(side, qs, qt), (qs, qt) => 0.011f * CharCap(qt, 0.05f), 84, 40), I, W);

                // Gold trim down the front edge, round the hem and up the vent.
                var trim = new List<Vector3>();
                for (int k = 0; k <= 7; k++) trim.Add(CrewSkirtOut(side, 0f, Mathf.Lerp(0.05f, 1f, k / 7f)));
                for (int k = 1; k <= 14; k++) trim.Add(CrewSkirtOut(side, k / 14f, 1f));
                for (int k = 1; k <= 5; k++) trim.Add(CrewSkirtOut(side, 1f, Mathf.Lerp(1f, 0.55f, k / 5f)));
                var tp = trim.ToArray();
                goldB.Append(CharTube(tp, CharFill(Vector3.up, tp.Length), qa => 0.012f * CharCap(qa, 0.01f), qa => 0.012f * CharCap(qa, 0.01f), 220, 8), I, W);

                // Embroidered gold wave crests above the hem.
                foreach (float s0 in new[] { 0.06f, 0.6f })
                {
                    Vector2[] crest = { new Vector2(0f, 0.95f), new Vector2(0.03f, 0.89f), new Vector2(0.07f, 0.84f), new Vector2(0.105f, 0.835f), new Vector2(0.125f, 0.87f), new Vector2(0.11f, 0.895f), new Vector2(0.092f, 0.88f) };
                    var cp = new Vector3[crest.Length];
                    for (int k = 0; k < crest.Length; k++) cp[k] = CrewSkirtOut(side, s0 + crest[k].x, crest[k].y);
                    goldB.Append(CharTube(cp, CharFill(Vector3.up, cp.Length), qa => 0.0055f * CharCap(qa, 0.05f), qa => 0.004f * CharCap(qa, 0.05f), 60, 6), I, W);
                    var sw = new Vector3[8];
                    for (int k = 0; k < 8; k++)
                    {
                        float f = k / 7f;
                        sw[k] = CrewSkirtOut(side, s0 - 0.04f + 0.24f * f, 0.955f - 0.02f * Mathf.Sin(f * Mathf.PI * 2f));
                    }
                    goldB.Append(CharTube(sw, CharFill(Vector3.up, 8), qa => 0.0045f * CharCap(qa, 0.05f), qa => 0.0035f * CharCap(qa, 0.05f), 60, 6), I, W);
                }
                // A brass button or two down each front edge of the skirt.
                foreach (float bt in new[] { 0.12f, 0.36f })
                    brassB.Append(CharEllipsoid(Vector3.one * 0.015f, 10, 8), Matrix4x4.Translate(CrewSkirtOut(side, 0.05f, bt) + Vector3.up * 0.0f), W);
            }

            // Brown waistcoat and shirt in the coat's opening, gold-piped lapels and brass buttons.
            Vector2[] vestPoly = { new Vector2(-0.1f, 1.43f), new Vector2(0.1f, 1.43f), new Vector2(0.07f, 0.93f), new Vector2(-0.07f, 0.93f) };
            CharObj("Waistcoat", body, CrewLathePanel(pr, Mathf.PI * 0.5f, vestPoly, 0.004f, 0.007f, 40, 10), vestMat, Vector3.zero, Quaternion.identity);
            Vector2[] neckPoly = { new Vector2(-0.07f, 1.515f), new Vector2(0.07f, 1.515f), new Vector2(0f, 1.35f) };
            CharObj("Shirt", body, CrewLathePanel(pr, Mathf.PI * 0.5f, neckPoly, 0.01f, 0.006f, 30, 8), shirtMat, Vector3.zero, Quaternion.identity);
            foreach (float sx in new[] { -1f, 1f })
            {
                var lp = new Vector3[6];
                for (int k = 0; k < 6; k++)
                {
                    float f = k / 5f;
                    lp[k] = pr.XY(Mathf.PI * 0.5f, sx * Mathf.Lerp(0.1f, 0.07f, f), Mathf.Lerp(1.43f, 0.93f, f), 0.011f);
                }
                goldB.Append(CharTube(lp, CharFill(Vector3.forward, 6), qa => 0.011f * CharCap(qa, 0.03f), qa => 0.008f * CharCap(qa, 0.03f), 40, 8), I, W);
                for (int k = 0; k < 4; k++)
                    brassB.Append(CharEllipsoid(Vector3.one * 0.016f, 10, 8), Matrix4x4.Translate(pr.XY(Mathf.PI * 0.5f, sx * 0.14f, 1.0f + k * 0.12f, 0.012f)), W);
            }
            for (int k = 0; k < 4; k++)
                brassB.Append(CharEllipsoid(Vector3.one * 0.011f, 10, 8), Matrix4x4.Translate(pr.XY(Mathf.PI * 0.5f, 0f, 1.0f + k * 0.1f, 0.013f)), W);
            // Two button pairs and a gold cord on the back of the coat.
            foreach (float by in new[] { 0.98f, 1.08f })
            {
                Vector3 b1 = pr.Point(by, -Mathf.PI * 0.5f - 0.24f, 0.012f), b2 = pr.Point(by, -Mathf.PI * 0.5f + 0.24f, 0.012f);
                brassB.Append(CharEllipsoid(Vector3.one * 0.016f, 10, 8), Matrix4x4.Translate(b1), W);
                brassB.Append(CharEllipsoid(Vector3.one * 0.016f, 10, 8), Matrix4x4.Translate(b2), W);
                goldB.Append(CharLimb(new[] { b1, (b1 + b2) * 0.5f + pr.Normal(by, -Mathf.PI * 0.5f) * 0.006f, b2 }, 0.005f, 0.005f, Vector3.up, 0.2f), I, W);
            }

            // Wide brown belts (one slung lower), brass buckle, and the baldric from the right shoulder to the left hip.
            leatherB.Append(CharRing(new Vector3(0f, 0.92f, 0.003f), Vector3.up, 0.228f, 0.182f, 0.032f, 0.013f, 44), I, W);
            leatherB.Append(CharRing(new Vector3(0f, 0.845f, 0.004f), new Vector3(0.14f, 1f, 0f), 0.247f, 0.202f, 0.024f, 0.011f, 44), I, W);
            brassB.Append(CharRing(new Vector3(0f, 0.92f, 0.2f), Vector3.forward, 0.036f, 0.03f, 0.006f, 0.007f, 20), I, W);
            Vector2[] baldric =
            {
                new Vector2(0.95f, -2.25f), new Vector2(1.1f, -1.6f), new Vector2(1.28f, -0.9f), new Vector2(1.43f, -0.3f), new Vector2(1.48f, 0.12f),
                new Vector2(1.42f, 0.55f), new Vector2(1.28f, 1.05f), new Vector2(1.12f, 1.6f), new Vector2(0.96f, 2.22f),
            };
            leatherB.Append(CrewLatheStrap(pr, baldric, 0.016f, 0.028f, 0.006f), I, W);
            brassB.Append(CharRing(pr.Point(1.2f, 1.3f, 0.024f), pr.Normal(1.2f, 1.3f), 0.022f, 0.018f, 0.004f, 0.005f, 16), I, W);

            // Gold fringed epaulettes.
            foreach (float sx in new[] { -1f, 1f })
            {
                Vector3 pad = new Vector3(sx * 0.212f, 1.48f, 0f);
                goldB.Append(CharEllipsoid(new Vector3(0.085f, 0.022f, 0.078f), 18, 10, 0.8f), Matrix4x4.TRS(pad, Quaternion.Euler(0f, 0f, -sx * 22f), Vector3.one), W);
                for (int k = 0; k < 13; k++)
                {
                    float a = Mathf.Lerp(-1.25f, 1.25f, k / 12f);
                    Vector3 p = pad + new Vector3(sx * 0.075f * Mathf.Cos(a), -0.03f * Mathf.Cos(a) - 0.004f, 0.072f * Mathf.Sin(a));
                    Vector3 hang = new Vector3(sx * 0.012f, -0.062f, 0.004f * Mathf.Sin(a));
                    goldB.Append(CharLimb(new[] { p, p + hang * 0.5f, p + hang }, 0.0058f, 0.0048f, Vector3.forward, 0.3f, -1f, 6, 6), I, W);
                }
            }

            // Sleeves with big turned-back cuffs (gold edged, two brass buttons), a shirt ruffle and weathered hands.
            var ruff = new B();
            foreach (float sx in new[] { -1f, 1f })
            {
                Vector3 sh = new Vector3(sx * 0.2f, 1.385f, -0.005f), el = new Vector3(sx * 0.305f, 1.14f, -0.035f), wr = new Vector3(sx * 0.34f, 0.9f, 0.03f);
                navyB.Append(CharLimb(new[] { sh, el, wr }, 0.08f, 0.066f, Vector3.forward, 0.12f, 0.072f), I, W);
                Vector3 ax = (el - wr).normalized;
                Vector3 cc = wr + ax * 0.06f;
                navyB.Append(CharRing(cc, ax, 0.086f, 0.086f, 0.05f, 0.02f, 28), I, W);
                goldB.Append(CharRing(cc + ax * 0.05f, ax, 0.093f, 0.093f, 0.008f, 0.009f, 28), I, W);
                goldB.Append(CharRing(cc - ax * 0.05f, ax, 0.093f, 0.093f, 0.008f, 0.009f, 28), I, W);
                Vector3 o = new Vector3(sx, 0f, 0f);
                o = (o - ax * Vector3.Dot(o, ax)).normalized;
                brassB.Append(CharEllipsoid(Vector3.one * 0.013f, 10, 8), Matrix4x4.Translate(cc + o * 0.108f + ax * 0.022f), W);
                brassB.Append(CharEllipsoid(Vector3.one * 0.013f, 10, 8), Matrix4x4.Translate(cc + o * 0.108f - ax * 0.022f), W);
                ruff.Append(CharRing(wr - ax * 0.004f, ax, 0.06f, 0.06f, 0.018f, 0.012f, 30, qa => 0.008f * Mathf.Sin(qa * 10f)), I, W);
                skinB.Append(CharHand(wr - ax * 0.055f, -sx, 1.55f), I, W);
            }
            CharObj("Shirt Ruffles", body, ruff, shirtMat, Vector3.zero, Quaternion.identity);
            skinB.Append(CharLimb(new[] { new Vector3(0f, 1.47f, 0f), new Vector3(0f, 1.55f, 0.01f), new Vector3(0f, 1.62f, 0.02f) }, 0.056f, 0.054f, Vector3.forward, 0.1f), I, W);

            // The teal patterned scarf: a chunky wrap, a knot, and tails down the front and back on the left.
            var scarf = new B();
            Color teal = CrewCol(0.12f, 0.5f, 0.52f), tealDk = CrewCol(0.07f, 0.35f, 0.38f), tealGd = CrewCol(0.5f, 0.6f, 0.42f);
            System.Func<float, float, Color> weave = (qa, qb) =>
            {
                float lp = Mathf.Sin(qa * 23f + qb * 31f) * Mathf.Sin(qa * 9f - qb * 19f);
                return lp > 0.5f ? tealGd : (lp < -0.45f ? tealDk : teal);
            };
            scarf.Append(CharRing(new Vector3(0f, 1.5f, 0.012f), Vector3.up, 0.145f, 0.128f, 0.05f, 0.036f, 36, qa => 0.012f * Mathf.Sin(qa * 3f)), I, teal);
            scarf.Append(CharRing(new Vector3(-0.01f, 1.548f, 0.02f), new Vector3(0.12f, 1f, 0.18f), 0.118f, 0.106f, 0.034f, 0.03f, 32), I, tealDk);
            scarf.Append(CharEllipsoid(new Vector3(0.062f, 0.05f, 0.042f), 16, 10, 1f, qp => qp * (1f + 0.08f * Mathf.Sin(qp.x * 60f))), Matrix4x4.Translate(new Vector3(-0.075f, 1.47f, 0.15f)), teal);
            System.Func<float, float, Vector3> tailF = (qa, qb) =>
            {
                float ly = Mathf.LerpUnclamped(1.46f, 0.99f, qb);
                float lth = Mathf.PI * 0.5f + Mathf.LerpUnclamped(0.42f, 0.95f, qa) + 0.08f * qb;
                return pr.Point(ly, lth, 0.03f + 0.012f * Mathf.Sin(Mathf.Clamp01(qa) * Mathf.PI) + 0.01f * Mathf.Sin(qb * 5f + qa * 2f));
            };
            scarf.Append(CrewSheet(tailF, (qa, qb) => 0.009f * CharCapEnd(qb, 0.04f), 40, 30, weave), I, W);
            CrewFringe(scarf, tailF(0f, 1f), tailF(1f, 1f), 10, new Vector3(-0.005f, -0.05f, 0.012f), 0.0042f, teal);
            System.Func<float, float, Vector3> tailB = (qa, qb) =>
            {
                float ly = Mathf.LerpUnclamped(1.46f, 1.07f, qb);
                float lth = -Mathf.PI * 0.5f - Mathf.LerpUnclamped(0.35f, 0.9f, qa) - 0.06f * qb;
                return pr.Point(ly, lth, 0.026f + 0.012f * Mathf.Sin(Mathf.Clamp01(qa) * Mathf.PI) + 0.008f * Mathf.Sin(qb * 4f + qa * 3f));
            };
            scarf.Append(CrewSheet(tailB, (qa, qb) => 0.009f * CharCapEnd(qb, 0.04f), 40, 26, weave), I, W);
            CrewFringe(scarf, tailB(0f, 1f), tailB(1f, 1f), 10, new Vector3(-0.004f, -0.05f, -0.01f), 0.0042f, teal);
            CharObj("Scarf", body, scarf, scarfMat, Vector3.zero, Quaternion.identity);

            // Head: weathered smile, grey brows, grey trimmed beard and moustache, wavy grey hair to the collar.
            var hs = new CharHead { C = new Vector3(0f, 0.15f, 0f), R = new Vector3(0.2f, 0.225f, 0.205f), Jaw = 0.14f, Chin = 0.016f, Cheek = 0.016f, CheekY = -0.26f, Back = 0.02f };
            var st = PeopleStyle(m, CharIrisMat("TideCapIris", new Color(0.32f, 0.46f, 0.56f)), hair);
            st.EyeX = 0.078f; st.EyeY = 0.006f; st.EyeA = 0.036f; st.EyeB = 0.03f; st.EyeDepth = 0.01f; st.EyeRoll = -4f;
            st.IrisW = 0.72f; st.IrisH = 0.8f; st.LashW = 0.004f; st.LashFlick = 0.006f;
            st.BrowY = 0.064f; st.BrowIn = 0.03f; st.BrowOut = 0.118f; st.BrowW = 0.018f; st.BrowArch = 0.01f; st.BrowThick = 0.009f;
            st.MouthY = -0.108f; st.MouthScale = 1.05f; st.MouthOff = 0.008f;
            var head = CrewHead(body, v, new Vector3(0f, 1.6f, 0.02f), 0.74f, hs, st, skin, "Smile",
                new Vector3(0.032f, 0.046f, 0.042f), new Vector2(0f, -0.035f), CrewMat("CapNose", new Color(0.9f, 0.57f, 0.47f)), new Vector3(0.03f, 0.05f, 0.036f));
            PeopleBlush(head, hs, Mats.Toon("VillagerBlush", new Color(1f, 0.6f, 0.6f), outline: false), 0.105f, -0.05f, new Vector2(0.026f, 0.015f));
            CharObj("Beard", head, CrewBeard(hs, 1.42f, -0.64f, -0.05f, -1.25f, 0.032f, 0.12f, 0.6f), hair, Vector3.zero, Quaternion.identity);
            CharObj("Moustache", head, CrewMoustache(hs, -0.083f, 0.05f, 0.022f, 0.014f, 0.011f, 0.012f), hair, Vector3.zero, Quaternion.identity);
            CharObj("Hair", head, CharHairCap(hs, 0.62f, 0.05f, -0.45f, 0.02f, 9, 0.008f), hair, Vector3.zero, Quaternion.identity);
            CharObj("Hair Locks", head, CrewHangLocks(hs, 1.15f, Mathf.PI * 2f - 1.15f, 13, 0.02f, 0.26f, 0.036f, 0.016f, 0.016f, 0.06f, 1.3f), hair, Vector3.zero, Quaternion.identity);

            // Navy tricorne: crown, a brim cocked up on three sides (corners front-left, front-right and back),
            // gold edge trim and a gold compass-rose badge on the front.
            var hat = new GameObject("Hat").transform;
            hat.SetParent(head, false);
            hat.localRotation = Quaternion.Euler(-5f, 0f, 0f);
            float cy = hs.C.y;
            Vector3[] crown = { new Vector3(cy + 0.08f, 0f, 0f), new Vector3(cy + 0.085f, 0.222f, 0.215f), new Vector3(cy + 0.19f, 0.205f, 0.2f), new Vector3(cy + 0.26f, 0.145f, 0.14f), new Vector3(cy + 0.285f, 0f, 0f) };
            CharObj("Crown", hat, CharLathe(crown, 44, 24), hatMat, Vector3.zero, Quaternion.identity);
            float y0 = cy + 0.095f;
            float[] corners = { Mathf.PI / 6f, Mathf.PI * 5f / 6f, Mathf.PI * 1.5f };
            System.Func<float, float> cornerAt = qa =>
            {
                float lc = 0f;
                foreach (float ck in corners)
                {
                    float ld = Mathf.DeltaAngle(qa * Mathf.Rad2Deg, ck * Mathf.Rad2Deg) * Mathf.Deg2Rad;
                    lc = Mathf.Max(lc, Mathf.Exp(-ld * ld / 0.1f));
                }
                return lc;
            };
            System.Func<float, float, Vector3> brim = (qs, qt) =>
            {
                float lth = Mathf.PI * 1.5f + qt * Mathf.PI * 2f;
                float lc = cornerAt(lth);
                float ro = 0.31f + 0.075f * lc;
                float lu = 0.15f * (1f - 0.8f * lc);
                float lr = Mathf.LerpUnclamped(0.2f, ro, qs) - lu * 0.3f * qs * qs;
                float ly = y0 + lu * qs * qs - 0.012f * lc * qs;
                return new Vector3(Mathf.Cos(lth) * lr, ly, Mathf.Sin(lth) * lr);
            };
            CharObj("Brim", hat, CrewSheet(brim, (qs, qt) => 0.012f, 24, 110), hatMat, Vector3.zero, Quaternion.identity);
            var hatGold = new B();
            var rim = new Vector3[64];
            for (int k = 0; k < 64; k++) rim[k] = brim(1f, k / 64f) + Vector3.up * 0.004f;
            hatGold.Append(CharTube(rim, CharFill(Vector3.up, 64), qa => 0.011f, qa => 0.011f, 256, 8, true), I, W);
            {
                Vector3 bp = brim(0.72f, 0.5f);
                Vector3 dS = brim(0.74f, 0.5f) - brim(0.7f, 0.5f), dT = brim(0.72f, 0.505f) - brim(0.72f, 0.495f);
                Vector3 bn = Vector3.Cross(dT, dS).normalized;
                if (Vector3.Dot(bn, new Vector3(bp.x, 0f, bp.z)) < 0f) bn = -bn;
                Vector3 bu = (dS - bn * Vector3.Dot(dS, bn)).normalized;
                Vector3 bo = bp + bn * 0.01f;
                hatGold.Append(CrewFlat(bo, dT, bu, CrewStar(4, 0.008f, 0.038f, 6f), 0.003f), I, W);
                hatGold.Append(CrewFlat(bo + bn * 0.001f, dT, bu, CrewStar(8, 0.006f, 0.022f, 4f), 0.0035f), I, W);
                hatGold.Append(CharRing(bo, bn, 0.03f, 0.03f, 0.003f, 0.003f, 28), I, W);
            }
            CharObj("Hat Trim", hat, hatGold, gold, Vector3.zero, Quaternion.identity, false);

            // Compass on a chain at the front of the belt.
            var comp = new GameObject("Compass").transform;
            comp.SetParent(body, false);
            comp.localPosition = new Vector3(0.11f, 0.775f, 0.205f);
            comp.localRotation = Quaternion.Euler(78f, 0f, 0f);
            Vector3[] caseK = { new Vector3(-0.012f, 0f, 0f), new Vector3(-0.011f, 0.036f, 0.036f), new Vector3(0.004f, 0.04f, 0.04f), new Vector3(0.011f, 0.035f, 0.035f), new Vector3(0.012f, 0f, 0f) };
            CharObj("Case", comp, CharLathe(caseK, 28, 12), brass, Vector3.zero, Quaternion.identity);
            CharObj("Dial", comp, CharEllipsoid(new Vector3(0.031f, 0.0025f, 0.031f), 24, 6), shirtMat, new Vector3(0f, 0.012f, 0f), Quaternion.identity, false);
            CharObj("Rose", comp, CrewFlat(new Vector3(0f, 0.0145f, 0f), Vector3.right, Vector3.forward, CrewStar(8, 0.005f, 0.024f, 8f), 0.0012f), gold, Vector3.zero, Quaternion.identity, false);
            CharObj("Needle", comp, CharEllipsoid(new Vector3(0.003f, 0.0015f, 0.022f), 10, 6), CrewMat("CapNeedle", new Color(0.75f, 0.18f, 0.15f), false), new Vector3(0f, 0.0165f, 0f), Quaternion.Euler(0f, 30f, 0f), false);
            CharObj("Bow", comp, CharRing(new Vector3(0f, 0f, -0.046f), Vector3.right, 0.009f, 0.009f, 0.0025f, 0.0025f, 12), brass, Vector3.zero, Quaternion.identity, false);
            Vector3 bow = comp.localPosition + comp.localRotation * new Vector3(0f, 0f, -0.052f);
            goldB.Append(CharLimb(new[] { new Vector3(0.1f, 0.905f, 0.2f), new Vector3(0.106f, 0.86f, 0.208f), bow }, 0.0035f, 0.0035f, Vector3.forward, 0.2f), I, W);

            // Brass spyglass in a leather holster on the left hip.
            var glass = new GameObject("Spyglass").transform;
            glass.SetParent(body, false);
            glass.localPosition = new Vector3(-0.205f, 0.72f, 0.19f);
            glass.localRotation = Quaternion.Euler(12f, 0f, -10f);
            Vector3[] tube =
            {
                new Vector3(-0.2f, 0f, 0f), new Vector3(-0.198f, 0.034f, 0.034f), new Vector3(-0.17f, 0.036f, 0.036f), new Vector3(-0.162f, 0.03f, 0.03f),
                new Vector3(0f, 0.03f, 0.03f), new Vector3(0.008f, 0.025f, 0.025f), new Vector3(0.14f, 0.024f, 0.024f), new Vector3(0.15f, 0.02f, 0.02f), new Vector3(0.16f, 0f, 0f),
            };
            CharObj("Tube", glass, CharLathe(tube, 24, 40), brass, Vector3.zero, Quaternion.identity);
            Vector3[] holster = { new Vector3(-0.06f, 0f, 0f), new Vector3(-0.058f, 0.036f, 0.036f), new Vector3(0.1f, 0.033f, 0.033f), new Vector3(0.11f, 0.03f, 0.03f), new Vector3(0.112f, 0f, 0f) };
            CharObj("Holster", glass, CharLathe(holster, 24, 16), leatherDk, Vector3.zero, Quaternion.identity);
            leatherB.Append(CharLimb(new[] { glass.localPosition + glass.localRotation * new Vector3(0f, 0.1f, 0f), new Vector3(-0.2f, 0.865f, 0.17f) }, 0.009f, 0.009f, Vector3.forward, 0.2f), I, W);

            // Cutlass in its scabbard on the left side, hilt forward by the belt.
            var scab = new B();
            Vector3[] sp = { new Vector3(-0.272f, 0.865f, 0.085f), new Vector3(-0.305f, 0.64f, -0.04f), new Vector3(-0.335f, 0.43f, -0.16f), new Vector3(-0.348f, 0.31f, -0.235f) };
            scab.Append(CharTube(sp, CharFill(Vector3.right, 4), qa => 0.026f * Mathf.Lerp(1f, 0.75f, qa) * CharCap(qa, 0.04f), qa => 0.012f * CharCap(qa, 0.04f), 40, 12), I, W);
            CharObj("Scabbard", body, scab, leatherDk, Vector3.zero, Quaternion.identity);
            Vector3 sdir = (sp[0] - sp[1]).normalized;
            brassB.Append(CharRing(sp[0] - sdir * 0.03f, sdir, 0.016f, 0.028f, 0.012f, 0.005f, 20), I, W);
            brassB.Append(CharEllipsoid(new Vector3(0.016f, 0.03f, 0.026f), 12, 8), Matrix4x4.Translate(sp[3] + new Vector3(0f, 0.012f, 0.008f)), W);
            Vector3 g0 = sp[0] + new Vector3(0.002f, 0.012f, 0.008f);
            brassB.Append(CharEllipsoid(new Vector3(0.016f, 0.014f, 0.042f), 14, 8), Matrix4x4.Translate(g0), W);
            leatherB.Append(CharLimb(new[] { g0, g0 + new Vector3(0.006f, 0.05f, 0.035f), g0 + new Vector3(0.012f, 0.09f, 0.065f) }, 0.0135f, 0.012f, Vector3.right, 0.2f), I, W);
            brassB.Append(CharEllipsoid(Vector3.one * 0.017f, 12, 8), Matrix4x4.Translate(g0 + new Vector3(0.013f, 0.1f, 0.072f)), W);
            brassB.Append(CharLimb(new[] { g0 + new Vector3(0f, 0.004f, 0.04f), g0 + new Vector3(-0.008f, 0.05f, 0.1f), g0 + new Vector3(0.008f, 0.1f, 0.09f) }, 0.006f, 0.006f, Vector3.right, 0.2f), I, W);

            // Leather satchel on the right hip.
            var flaps = new B();
            CrewPouch(leatherB, flaps, brassB, new Vector3(0.315f, 0.7f, 0.04f), Vector3.right, new Vector3(0.1f, 0.085f, 0.045f));
            leatherB.Append(CharLimb(new[] { new Vector3(0.31f, 0.785f, 0.0f), new Vector3(0.28f, 0.81f, 0.0f), new Vector3(0.245f, 0.83f, 0.0f) }, 0.009f, 0.009f, Vector3.forward, 0.2f), I, W);
            CharObj("Satchel Flap", body, flaps, leatherDk, Vector3.zero, Quaternion.identity);

            // A coil of rope at the back of the right hip, with two tasselled ends.
            Vector3 coilC = new Vector3(0.245f, 0.66f, -0.165f);
            var ropeB = CrewCoil(coilC, new Vector3(0.7f, 0f, -0.71f), 0.07f, 0.085f, 4, 0.011f);
            foreach (float ox in new[] { -0.012f, 0.014f })
                ropeB.Append(CharLimb(new[] { coilC + new Vector3(ox, -0.08f, ox), coilC + new Vector3(ox * 1.3f, -0.14f, ox + 0.004f), coilC + new Vector3(ox, -0.2f, ox) }, 0.0095f, 0.008f, Vector3.forward, 0.2f), I, W);
            leatherB.Append(CharLimb(new[] { new Vector3(0.232f, 0.8f, -0.15f), new Vector3(0.24f, 0.77f, -0.16f), coilC + new Vector3(0f, 0.08f, 0f) }, 0.008f, 0.008f, Vector3.forward, 0.2f), I, W);
            CharObj("Rope Coil", body, ropeB, ropeMat, Vector3.zero, Quaternion.identity);

            CharObj("Coat", body, navyB, navy, Vector3.zero, Quaternion.identity);
            CharObj("Gold Trim", body, goldB, gold, Vector3.zero, Quaternion.identity);
            CharObj("Brass", body, brassB, brass, Vector3.zero, Quaternion.identity);
            CharObj("Belts", body, leatherB, leather, Vector3.zero, Quaternion.identity);
            CharObj("Skin", body, skinB, skin, Vector3.zero, Quaternion.identity);
        }

        // ================================================================== Bosun Tamsin

        private static void CrewBuildTamsin(Transform body, Villager v, Mats m)
        {
            var I = CrewI;
            var W = Color.white;
            Color cream = CrewCol(0.93f, 0.87f, 0.76f), red = CrewCol(0.74f, 0.2f, 0.17f);
            var shirtMat = CrewVc("TamShirtVC");
            var redMat = CrewMat("TamRed", new Color(0.76f, 0.17f, 0.15f));
            var blue = CrewMat("TamTrousers", new Color(0.25f, 0.3f, 0.43f));
            var patchMat = CrewMat("TamPatch", new Color(0.2f, 0.24f, 0.36f));
            var leather = CrewMat("TamLeather", new Color(0.37f, 0.23f, 0.14f));
            var leatherDk = CrewMat("TamLeatherDark", new Color(0.27f, 0.17f, 0.1f));
            var bootMat = CrewMat("TamBoots", new Color(0.28f, 0.19f, 0.13f));
            var soleMat = CrewMat("TamSole", new Color(0.14f, 0.1f, 0.08f));
            var skin = CrewMat("TamSkin", new Color(0.64f, 0.42f, 0.3f));
            var hair = CrewMat("TamHair", new Color(0.1f, 0.075f, 0.065f));
            var creamMat = CrewMat("TamCream", new Color(0.93f, 0.87f, 0.76f));
            var brass = CrewBrass();
            var brassB = new B();
            var leatherB = new B();
            var darkB = new B();
            var redB = new B();
            var blueB = new B();
            var skinB = new B();
            var creamB = new B();
            System.Func<float, Color> stripeY = qa => Mathf.Repeat((qa - 0.78f) / 0.074f, 1f) < 0.42f ? red : cream;

            // Barrel chest in the red-and-cream striped shirt.
            Vector3[] torso =
            {
                new Vector3(0.78f, 0f, 0f), new Vector3(0.785f, 0.3f, 0.25f), new Vector3(0.86f, 0.33f, 0.28f), new Vector3(0.98f, 0.35f, 0.295f),
                new Vector3(1.12f, 0.35f, 0.29f), new Vector3(1.26f, 0.34f, 0.27f), new Vector3(1.36f, 0.31f, 0.24f), new Vector3(1.42f, 0.24f, 0.19f),
                new Vector3(1.46f, 0.12f, 0.1f), new Vector3(1.48f, 0f, 0f),
            };
            var pr = new CrewProfile(torso);
            System.Func<float, float, float> belly = (qa, qb) =>
            {
                float lb = (qb - 1.05f) / 0.15f;
                float ls = Mathf.Max(0f, Mathf.Sin(qa));
                return 1f + 0.04f * ls * ls * Mathf.Exp(-lb * lb) + 0.008f * Mathf.Sin(qa * 7f + qb * 11f);
            };
            CharObj("Shirt", body, CrewLatheVc(torso, 64, 120, belly, (qa, qb) => stripeY(qb)), shirtMat, Vector3.zero, Quaternion.identity);
            // Open collar.
            foreach (float sx in new[] { -1f, 1f })
                creamB.Append(CrewLathePanel(pr, Mathf.PI * 0.5f - sx * 0.42f, new[] { new Vector2(-0.05f, 1.445f), new Vector2(0.05f, 1.445f), new Vector2(sx * 0.02f, 1.36f) }, 0.012f, 0.007f, 24, 8), I, W);

            // Rolled striped sleeves, brawny forearms with buckled leather bracers, big hands.
            var sleeves = new B();
            foreach (float sx in new[] { -1f, 1f })
            {
                Vector3 sh = new Vector3(sx * 0.29f, 1.33f, 0f), el = new Vector3(sx * 0.42f, 1.07f, 0f), wr = new Vector3(sx * 0.47f, 0.83f, 0.07f);
                float len = Vector3.Distance(sh, el);
                sleeves.Append(CrewLimbC(new[] { sh, (sh + el) * 0.5f + new Vector3(sx * 0.01f, 0f, 0f), el }, 0.118f, 0.105f, 0.118f, qa => stripeY(0.78f + qa * len)), I, W);
                Vector3 ax = (sh - el).normalized;
                creamB.Append(CharRing(el + ax * 0.012f, ax, 0.113f, 0.113f, 0.042f, 0.03f, 30, qa => 0.006f * Mathf.Sin(qa * 4f)), I, W);
                Vector3 ax2 = (el - wr).normalized;
                skinB.Append(CharLimb(new[] { el, (el + wr) * 0.5f, wr }, 0.09f, 0.074f, Vector3.forward, 0.12f, 0.088f), I, W);
                Vector3 bc = wr + ax2 * 0.075f;
                leatherB.Append(CharRing(bc, ax2, 0.088f, 0.088f, 0.05f, 0.015f, 28), I, W);
                darkB.Append(CharRing(bc + ax2 * 0.026f, ax2, 0.095f, 0.095f, 0.008f, 0.007f, 24), I, W);
                darkB.Append(CharRing(bc - ax2 * 0.026f, ax2, 0.095f, 0.095f, 0.008f, 0.007f, 24), I, W);
                Vector3 o = new Vector3(sx, 0f, 0f);
                o = (o - ax2 * Vector3.Dot(o, ax2)).normalized;
                brassB.Append(CharRing(bc + o * 0.102f + ax2 * 0.026f, o, 0.012f, 0.01f, 0.003f, 0.004f, 12), I, W);
                brassB.Append(CharRing(bc + o * 0.102f - ax2 * 0.026f, o, 0.012f, 0.01f, 0.003f, 0.004f, 12), I, W);
                skinB.Append(CharHand(wr - ax2 * 0.06f, -sx, 1.95f), I, W);
            }
            CharObj("Sleeves", body, sleeves, shirtMat, Vector3.zero, Quaternion.identity);

            // Baggy blue trousers (a patch on the left shin) into big cuffed boots.
            Vector3[] hips = { new Vector3(0.6f, 0f, 0f), new Vector3(0.61f, 0.29f, 0.24f), new Vector3(0.72f, 0.315f, 0.262f), new Vector3(0.82f, 0.31f, 0.255f), new Vector3(0.86f, 0f, 0f) };
            blueB.Append(CharLathe(hips, 48, 20, (qa, qb) => 1f + 0.01f * Mathf.Sin(qa * 9f + qb * 13f)), I, W);
            var boots = new B();
            var soles = new B();
            foreach (float sx in new[] { -1f, 1f })
            {
                float x = sx * 0.165f;
                blueB.Append(CharLimb(new[] { new Vector3(sx * 0.15f, 0.74f, 0f), new Vector3(sx * 0.172f, 0.53f, 0.015f), new Vector3(x, 0.4f, 0.01f) },
                    0.15f, 0.1f, Vector3.forward, 0.12f, 0.168f), I, W);
                blueB.Append(CharRing(new Vector3(x, 0.5f, 0.012f), Vector3.up, 0.13f, 0.13f, 0.03f, 0.03f, 30, qa => 0.008f * Mathf.Sin(qa * 6f)), I, W);
                CrewBoot(boots, soles, leatherB, brassB, x, 0.42f, 0.095f, 1.28f, new[] { 0.17f }, sx);
                boots.Append(CharRing(new Vector3(x, 0.415f, 0.012f), Vector3.up, 0.124f, 0.122f, 0.058f, 0.03f, 30), I, W);
            }
            CharObj("Patch", body, CrewPatch(new Vector3(-0.17f, 0.53f, 0.015f), new Vector3(-0.15f, 0f, 1f), 0.166f, 0.055f, 0.06f, 6f), patchMat, Vector3.zero, Quaternion.identity);
            CharObj("Boots", body, boots, bootMat, Vector3.zero, Quaternion.identity);
            CharObj("Soles", body, soles, soleMat, Vector3.zero, Quaternion.identity);

            // Red fringed sash knotted on the right hip, two wide belts, brass buckle.
            redB.Append(CharRing(new Vector3(0f, 0.835f, 0.006f), Vector3.up, 0.336f, 0.282f, 0.055f, 0.026f, 52, qa => 0.01f * Mathf.Sin(qa * 5f)), I, W);
            redB.Append(CharEllipsoid(new Vector3(0.065f, 0.055f, 0.048f), 16, 10, 1f, qp => qp * (1f + 0.1f * Mathf.Sin(qp.y * 70f))), Matrix4x4.Translate(new Vector3(0.25f, 0.83f, 0.225f)), W);
            System.Func<float, float, Vector3> sashTail = (qa, qb) => new Vector3(
                0.225f + Mathf.LerpUnclamped(0.1f, 0.06f, qb) * qa + 0.03f * qb,
                Mathf.LerpUnclamped(0.81f, 0.42f, qb),
                0.222f - 0.035f * qa - 0.03f * qb + 0.012f * Mathf.Sin(qa * 3.1f + qb * 6f));
            redB.Append(CrewSheet(sashTail, (qa, qb) => 0.008f * CharCapEnd(qb, 0.03f), 36, 30), I, W);
            CrewFringe(redB, sashTail(0f, 1f), sashTail(1f, 1f), 9, new Vector3(0f, -0.055f, 0.004f), 0.005f, W);
            leatherB.Append(CharRing(new Vector3(0f, 0.92f, 0.006f), Vector3.up, 0.348f, 0.3f, 0.03f, 0.014f, 52), I, W);
            brassB.Append(CharRing(new Vector3(0f, 0.92f, 0.322f), Vector3.forward, 0.04f, 0.032f, 0.007f, 0.008f, 20), I, W);
            darkB.Append(CharRing(new Vector3(0f, 0.775f, 0.006f), new Vector3(-0.12f, 1f, 0f), 0.33f, 0.276f, 0.022f, 0.012f, 52), I, W);
            CrewPouch(leatherB, darkB, brassB, new Vector3(0.28f, 0.85f, -0.2f), new Vector3(0.55f, 0f, -0.83f), new Vector3(0.055f, 0.055f, 0.03f));

            // Red neckerchief tied at the throat.
            redB.Append(CharRing(new Vector3(0f, 1.415f, 0.012f), Vector3.up, 0.248f, 0.2f, 0.032f, 0.026f, 40, qa => 0.008f * Mathf.Sin(qa * 4f)), I, W);
            redB.Append(CharEllipsoid(new Vector3(0.05f, 0.045f, 0.04f), 14, 10, 1f, qp => qp * (1f + 0.1f * Mathf.Sin(qp.x * 70f))), Matrix4x4.Translate(pr.Point(1.35f, Mathf.PI * 0.5f, 0.04f)), W);
            redB.Append(CrewLathePanel(pr, Mathf.PI * 0.5f, new[] { new Vector2(-0.07f, 1.34f), new Vector2(0.065f, 1.34f), new Vector2(0.012f, 1.13f) }, 0.022f, 0.008f, 30, 8), I, W);

            // The snare drum on its shoulder strap, low on the left hip: wooden shell, hoops, rope tension, sticks.
            var drum = new GameObject("Drum").transform;
            drum.SetParent(body, false);
            drum.localPosition = new Vector3(-0.41f, 0.68f, 0.22f);
            drum.localRotation = Quaternion.Euler(18f, -20f, 14f);
            Vector3[] shell = { new Vector3(-0.1f, 0f, 0f), new Vector3(-0.1f, 0.15f, 0.15f), new Vector3(0f, 0.153f, 0.153f), new Vector3(0.1f, 0.15f, 0.15f), new Vector3(0.1f, 0f, 0f) };
            CharObj("Shell", drum, CharLathe(shell, 44, 14, (qa, qb) => 1f + 0.006f * Mathf.Abs(Mathf.Sin(qa * 9f))), CrewMat("TamDrumWood", new Color(0.66f, 0.38f, 0.18f)), Vector3.zero, Quaternion.identity);
            var hoops = new B();
            foreach (float hy in new[] { -0.094f, 0.094f }) hoops.Append(CharRing(new Vector3(0f, hy, 0f), Vector3.up, 0.158f, 0.158f, 0.017f, 0.012f, 44), I, W);
            CharObj("Hoops", drum, hoops, CrewMat("TamDrumHoop", new Color(0.45f, 0.26f, 0.13f)), Vector3.zero, Quaternion.identity);
            CharObj("Drum Head", drum, CharEllipsoid(new Vector3(0.146f, 0.006f, 0.146f), 32, 8), CrewMat("TamDrumSkin", new Color(0.93f, 0.87f, 0.72f)), new Vector3(0f, 0.1f, 0f), Quaternion.identity);
            var lace = new Vector3[16];
            var laceUp = new Vector3[16];
            for (int k = 0; k < 16; k++)
            {
                float a = k / 16f * Mathf.PI * 2f;
                lace[k] = new Vector3(Mathf.Cos(a) * 0.163f, (k % 2 == 0) ? 0.078f : -0.078f, Mathf.Sin(a) * 0.163f);
                laceUp[k] = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
            }
            var lacing = new B();
            lacing.Append(CharTube(lace, laceUp, qa => 0.0055f, qa => 0.0055f, 200, 6, true), I, W);
            for (int k = 1; k < 16; k += 2)
            {
                float a = (k - 0.5f) / 16f * Mathf.PI * 2f;
                lacing.Append(CharEllipsoid(new Vector3(0.011f, 0.016f, 0.011f), 10, 8), Matrix4x4.Translate(new Vector3(Mathf.Cos(a) * 0.165f, -0.035f, Mathf.Sin(a) * 0.165f)), W);
            }
            CharObj("Rope Tension", drum, lacing, CrewMat("TamRope", new Color(0.82f, 0.7f, 0.48f)), Vector3.zero, Quaternion.identity);
            var sticks = new B();
            foreach (float so in new[] { 0f, 0.035f })
            {
                Vector3 a0 = new Vector3(0.06f + so, 0.06f, -0.135f), a1 = new Vector3(0.12f + so * 1.4f, 0.36f, -0.05f);
                sticks.Append(CharLimb(new[] { a0, (a0 + a1) * 0.5f, a1 }, 0.009f, 0.008f, Vector3.forward, 0.2f), I, W);
                sticks.Append(CharEllipsoid(Vector3.one * 0.013f, 10, 8), Matrix4x4.Translate(a1 + (a1 - a0).normalized * 0.008f), W);
            }
            CharObj("Drumsticks", drum, sticks, CrewMat("TamSticks", new Color(0.84f, 0.68f, 0.44f)), Vector3.zero, Quaternion.identity);
            Vector3 lug = drum.localPosition + drum.localRotation * new Vector3(0.12f, 0.1f, 0.09f);
            Vector2[] strapPath =
            {
                new Vector2(0.97f, -2.45f), new Vector2(1.1f, -1.75f), new Vector2(1.24f, -1.0f), new Vector2(1.37f, -0.4f), new Vector2(1.43f, 0.1f),
                new Vector2(1.37f, 0.6f), new Vector2(1.23f, 1.1f), new Vector2(1.08f, 1.65f), new Vector2(0.95f, 2.2f),
            };
            leatherB.Append(CrewLatheStrap(pr, strapPath, 0.02f, 0.034f, 0.008f, new[] { lug }), I, W);
            brassB.Append(CharRing(pr.Point(1.2f, 1.2f, 0.03f), pr.Normal(1.2f, 1.2f), 0.024f, 0.02f, 0.005f, 0.006f, 16), I, W);

            // Head: big grin in a full curly black beard, red bandana knotted at the back, curls beneath it.
            var hs = new CharHead { C = new Vector3(0f, 0.15f, 0f), R = new Vector3(0.235f, 0.215f, 0.215f), Jaw = 0.06f, Chin = 0.01f, Cheek = 0.03f, CheekY = -0.24f, Back = 0.02f };
            var st = PeopleStyle(m, CharIrisMat("TideTamIris", new Color(0.32f, 0.2f, 0.12f)), hair);
            st.EyeX = 0.086f; st.EyeY = 0.012f; st.EyeA = 0.034f; st.EyeB = 0.034f; st.EyeDepth = 0.01f; st.EyeRoll = -3f;
            st.IrisW = 0.74f; st.IrisH = 0.76f; st.LashW = 0.0045f; st.LashFlick = 0.006f;
            st.BrowY = 0.074f; st.BrowIn = 0.034f; st.BrowOut = 0.128f; st.BrowW = 0.021f; st.BrowArch = 0.016f; st.BrowThick = 0.011f;
            st.MouthY = -0.1f; st.MouthScale = 1.3f; st.MouthOff = 0.012f;
            var head = CrewHead(body, v, new Vector3(0f, 1.43f, 0.06f), 0.86f, hs, st, skin, "OpenSmile",
                new Vector3(0.046f, 0.04f, 0.045f), new Vector2(0f, -0.032f), CrewMat("TamNose", new Color(0.66f, 0.4f, 0.3f)), new Vector3(0.034f, 0.05f, 0.036f));
            PeopleBlush(head, hs, Mats.Toon("VillagerBlush", new Color(1f, 0.6f, 0.6f), outline: false), 0.12f, -0.045f, new Vector2(0.03f, 0.018f));
            CharObj("Beard", head, CrewBeard(hs, 1.45f, -0.74f, -0.02f, -1.3f, 0.062f, 0.18f, 0.9f), hair, Vector3.zero, Quaternion.identity);
            CharObj("Moustache", head, CrewMoustache(hs, -0.073f, 0.066f, 0.03f, 0.02f, 0.016f, 0.014f), hair, Vector3.zero, Quaternion.identity);
            CharObj("Bandana", head, CharHairCap(hs, 0.5f, 0.16f, -0.3f, 0.04f, 6, 0.01f), redMat, Vector3.zero, Quaternion.identity);
            Vector3 bk = hs.OnDir(new Vector3(0.12f, 0.25f, -1f), 0.045f);
            var band = new B();
            band.Append(CharEllipsoid(new Vector3(0.062f, 0.052f, 0.046f), 16, 10, 1f, qp => qp * (1f + 0.1f * Mathf.Sin(qp.x * 60f + qp.y * 40f))), Matrix4x4.Translate(bk), W);
            Vector2[] bandTail = { new Vector2(-0.035f, 0.05f), new Vector2(0.035f, 0.05f), new Vector2(0.045f, -0.03f), new Vector2(0.008f, -0.13f), new Vector2(-0.03f, -0.05f) };
            Vector2 btc = CrewCentre(bandTail);
            foreach (float sx in new[] { -1f, 1f })
                band.Append(CrewFlat(bk + new Vector3(sx * 0.04f, -0.07f, -0.03f), new Vector3(1f, sx * 0.35f, 0f), new Vector3(sx * 0.3f, 1f, -0.4f),
                    CrewPoly(bandTail, btc), 0.008f, (qx, qy) => -0.15f * qy * qy, 30, 8, null, btc), I, W);
            CharObj("Bandana Knot", head, band, redMat, Vector3.zero, Quaternion.identity);
            var curls = new B();
            for (int k = 0; k < 22; k++)
            {
                float f = k / 21f;
                float phi = Mathf.Lerp(1.65f, Mathf.PI * 2f - 1.65f, f);
                float el = 0.06f - 0.46f * Mathf.Sin(f * Mathf.PI) + 0.06f * Mathf.Sin(k * 1.9f);
                Vector3 d = new Vector3(Mathf.Sin(phi) * Mathf.Cos(el), Mathf.Sin(el), Mathf.Cos(phi) * Mathf.Cos(el));
                float cr = 0.04f + 0.012f * Mathf.Sin(k * 2.7f);
                curls.Append(CharEllipsoid(Vector3.one * cr, 12, 8, 1f, qp => qp * (1f + 0.12f * Mathf.Sin(qp.x * 90f) * Mathf.Sin(qp.y * 80f))), Matrix4x4.Translate(hs.OnDir(d, 0.03f)), W);
            }
            CharObj("Curls", head, curls, hair, Vector3.zero, Quaternion.identity);

            CharObj("Sash", body, redB, redMat, Vector3.zero, Quaternion.identity);
            CharObj("Trousers", body, blueB, blue, Vector3.zero, Quaternion.identity);
            CharObj("Cuffs", body, creamB, creamMat, Vector3.zero, Quaternion.identity);
            CharObj("Belts", body, leatherB, leather, Vector3.zero, Quaternion.identity);
            CharObj("Straps", body, darkB, leatherDk, Vector3.zero, Quaternion.identity);
            CharObj("Brass", body, brassB, brass, Vector3.zero, Quaternion.identity);
            CharObj("Skin", body, skinB, skin, Vector3.zero, Quaternion.identity);
        }

        // ================================================================== Wick, the lookout

        private static void CrewBuildWick(Transform body, Villager v, Mats m)
        {
            var I = CrewI;
            var W = Color.white;
            Color cream = CrewCol(0.93f, 0.89f, 0.79f), blueS = CrewCol(0.22f, 0.3f, 0.52f);
            var shirtMat = CrewVc("WickShirtVC");
            var creamMat = CrewMat("WickCream", new Color(0.93f, 0.89f, 0.79f));
            var khaki = CrewMat("WickTrousers", new Color(0.72f, 0.58f, 0.38f));
            var khakiDk = CrewMat("WickCuffs", new Color(0.64f, 0.5f, 0.32f));
            var leather = CrewMat("WickLeather", new Color(0.5f, 0.3f, 0.16f));
            var bootMat = CrewMat("WickBoots", new Color(0.46f, 0.29f, 0.17f));
            var soleMat = CrewMat("WickSole", new Color(0.2f, 0.14f, 0.1f));
            var sockMat = CrewMat("WickSocks", new Color(0.86f, 0.8f, 0.68f));
            var skin = CrewMat("WickSkin", new Color(0.97f, 0.78f, 0.64f));
            var hair = CrewMat("WickHair", new Color(0.93f, 0.75f, 0.4f));
            var scarfMat = CrewMat("WickScarf", new Color(0.83f, 0.62f, 0.18f));
            var knit = CrewMat("WickBeanie", new Color(0.17f, 0.25f, 0.46f));
            var ropeMat = CrewMat("WickRope", new Color(0.8f, 0.67f, 0.43f));
            var brass = CrewBrass();
            var brassB = new B();
            var leatherB = new B();
            var skinB = new B();
            var khakiB = new B();

            // Long thin legs: patched baggy khaki trousers with rolled cuffs, knit socks, lace-up boots.
            Vector3[] hips = { new Vector3(0.76f, 0f, 0f), new Vector3(0.765f, 0.162f, 0.125f), new Vector3(0.86f, 0.172f, 0.13f), new Vector3(0.96f, 0.168f, 0.128f), new Vector3(1.0f, 0f, 0f) };
            khakiB.Append(CharLathe(hips, 40, 20, (qa, qb) => 1f + 0.012f * Mathf.Sin(qa * 7f + qb * 17f)), I, W);
            var cuffs = new B();
            var socks = new B();
            var boots = new B();
            var soles = new B();
            var laces = new B();
            foreach (float sx in new[] { -1f, 1f })
            {
                float x = sx * 0.1f;
                khakiB.Append(CharLimb(new[] { new Vector3(sx * 0.085f, 0.9f, 0f), new Vector3(sx * 0.095f, 0.62f, 0.012f), new Vector3(x, 0.4f, 0f) },
                    0.095f, 0.082f, Vector3.forward, 0.12f, 0.088f), I, W);
                cuffs.Append(CharRing(new Vector3(x, 0.4f, 0.002f), Vector3.up, 0.089f, 0.088f, 0.035f, 0.026f, 30, qa => 0.006f * Mathf.Sin(qa * 3f)), I, W);
                socks.Append(CharLimb(new[] { new Vector3(x, 0.42f, 0f), new Vector3(x, 0.34f, 0.002f), new Vector3(x, 0.27f, 0.006f) }, 0.052f, 0.05f, Vector3.forward, 0.1f), I, W);
                CrewBoot(boots, soles, leatherB, brassB, x, 0.31f, 0.064f, 1.15f, new[] { 0.23f }, sx);
                boots.Append(CharRing(new Vector3(x, 0.305f, 0.002f), Vector3.up, 0.071f, 0.071f, 0.02f, 0.013f, 28), I, W);
                var lp = new Vector3[10];
                for (int k = 0; k < 10; k++)
                {
                    float f = k / 9f;
                    float ly = Mathf.Lerp(0.15f, 0.3f, f);
                    lp[k] = new Vector3(x + ((k % 2 == 0) ? -0.022f : 0.022f), ly, 0.072f + (0.3f - ly) * 0.35f);
                }
                laces.Append(CharTube(lp, CharFill(Vector3.forward, 10), qa => 0.0042f, qa => 0.0042f, 90, 6), I, W);
            }
            CharObj("Trouser Cuffs", body, cuffs, khakiDk, Vector3.zero, Quaternion.identity);
            CharObj("Socks", body, socks, sockMat, Vector3.zero, Quaternion.identity);
            CharObj("Boots", body, boots, bootMat, Vector3.zero, Quaternion.identity);
            CharObj("Soles", body, soles, soleMat, Vector3.zero, Quaternion.identity);
            CharObj("Laces", body, laces, CrewMat("WickLaces", new Color(0.78f, 0.6f, 0.38f), false), Vector3.zero, Quaternion.identity);
            var patches = new B();
            patches.Append(CrewPatch(new Vector3(0.095f, 0.6f, 0.012f), new Vector3(0.1f, 0f, 1f), 0.088f, 0.045f, 0.05f, 8f), I, W);
            CharObj("Patch Knee", body, patches, CrewMat("WickPatchA", new Color(0.56f, 0.45f, 0.28f)), Vector3.zero, Quaternion.identity);
            CharObj("Patch Thigh", body, CrewPatch(new Vector3(-0.09f, 0.78f, 0.006f), new Vector3(-0.7f, 0f, 0.7f), 0.092f, 0.04f, 0.045f, -10f),
                CrewMat("WickPatchB", new Color(0.42f, 0.46f, 0.52f)), Vector3.zero, Quaternion.identity);
            var backPatches = new B();
            foreach (float sx in new[] { -1f, 1f })
                backPatches.Append(CrewPatch(new Vector3(sx * 0.095f, 0.56f, 0.01f), new Vector3(sx * 0.2f, 0f, -1f), 0.087f, 0.038f, 0.04f, sx * 20f), I, W);
            CharObj("Patch Back", body, backPatches, CrewMat("WickPatchC", new Color(0.52f, 0.32f, 0.19f)), Vector3.zero, Quaternion.identity);

            // Slim torso in the blue-and-cream striped shirt, sleeves rolled to the elbow.
            Vector3[] torso =
            {
                new Vector3(0.9f, 0f, 0f), new Vector3(0.905f, 0.158f, 0.12f), new Vector3(0.98f, 0.162f, 0.12f), new Vector3(1.1f, 0.168f, 0.12f),
                new Vector3(1.24f, 0.182f, 0.125f), new Vector3(1.36f, 0.19f, 0.128f), new Vector3(1.44f, 0.172f, 0.118f), new Vector3(1.49f, 0.11f, 0.085f),
                new Vector3(1.53f, 0.055f, 0.05f), new Vector3(1.55f, 0f, 0f),
            };
            var pr = new CrewProfile(torso);
            CharObj("Shirt", body, CrewLatheVc(torso, 56, 110, (qa, qb) => 1f + 0.012f * Mathf.Sin(qa * 5f + qb * 13f),
                (qa, qb) => Mathf.Repeat((qb - 0.9f) / 0.068f, 1f) < 0.45f ? blueS : cream), shirtMat, Vector3.zero, Quaternion.identity);
            var sleeves = new B();
            var rolls = new B();
            Vector3 rightHand = new Vector3(0.27f, 0.845f, 0.05f);
            foreach (float sx in new[] { -1f, 1f })
            {
                Vector3 sh = new Vector3(sx * 0.165f, 1.415f, 0f), el = new Vector3(sx * 0.225f, 1.14f, -0.02f), wr = new Vector3(sx * 0.265f, 0.89f, 0.045f);
                float len = Vector3.Distance(sh, el);
                sleeves.Append(CrewLimbC(new[] { sh, (sh + el) * 0.5f, el }, 0.064f, 0.058f, 0.062f, qa => Mathf.Repeat(qa * len / 0.068f, 1f) < 0.45f ? blueS : cream), I, W);
                Vector3 ax = (sh - el).normalized;
                rolls.Append(CharRing(el + ax * 0.01f, ax, 0.062f, 0.062f, 0.035f, 0.024f, 28, qa => 0.005f * Mathf.Sin(qa * 4f)), I, W);
                skinB.Append(CharLimb(new[] { el, (el + wr) * 0.5f, wr }, 0.046f, 0.036f, Vector3.forward, 0.12f, 0.044f), I, W);
                Vector3 ax2 = (el - wr).normalized;
                Vector3 hc = wr - ax2 * 0.045f;
                skinB.Append(CharHand(hc, -sx, 1.3f), I, W);
                if (sx < 0f) leatherB.Append(CharRing(wr + ax2 * 0.03f, ax2, 0.042f, 0.042f, 0.02f, 0.01f, 20), I, W);
                else rightHand = hc;
            }
            CharObj("Sleeves", body, sleeves, shirtMat, Vector3.zero, Quaternion.identity);
            CharObj("Rolled Cuffs", body, rolls, creamMat, Vector3.zero, Quaternion.identity);
            skinB.Append(CharLimb(new[] { new Vector3(0f, 1.48f, 0f), new Vector3(0f, 1.54f, 0.005f), new Vector3(0f, 1.6f, 0.012f) }, 0.042f, 0.04f, Vector3.forward, 0.1f), I, W);

            // Crossed leather braces (an X with a diamond patch at the back), belt, brass buckle and clips.
            Vector2[] braceA =
            {
                new Vector2(0.98f, Mathf.PI * 0.5f - 0.45f), new Vector2(1.2f, Mathf.PI * 0.5f - 0.5f), new Vector2(1.42f, Mathf.PI * 0.5f - 0.62f),
                new Vector2(1.5f, 0.15f), new Vector2(1.42f, -0.95f), new Vector2(1.2f, -1.57f), new Vector2(0.98f, -2.05f),
            };
            var braceB = new Vector2[braceA.Length];
            for (int k = 0; k < braceA.Length; k++) braceB[k] = new Vector2(braceA[k].x, Mathf.PI - braceA[k].y);
            leatherB.Append(CrewLatheStrap(pr, braceA, 0.008f, 0.016f, 0.005f), I, W);
            leatherB.Append(CrewLatheStrap(pr, braceB, 0.012f, 0.016f, 0.005f), I, W);
            leatherB.Append(CrewLathePanel(pr, -Mathf.PI * 0.5f, new[] { new Vector2(0f, 1.255f), new Vector2(0.036f, 1.2f), new Vector2(0f, 1.145f), new Vector2(-0.036f, 1.2f) }, 0.016f, 0.006f, 24, 8), I, W);
            foreach (float sx in new[] { -1f, 1f })
                brassB.Append(CharEllipsoid(new Vector3(0.01f, 0.012f, 0.007f), 10, 8), Matrix4x4.Translate(pr.Point(0.995f, Mathf.PI * 0.5f - sx * 0.45f, 0.016f)), W);
            leatherB.Append(CharRing(new Vector3(0f, 0.975f, 0.002f), Vector3.up, 0.178f, 0.138f, 0.024f, 0.012f, 40), I, W);
            brassB.Append(CharRing(new Vector3(0f, 0.975f, 0.153f), Vector3.forward, 0.028f, 0.024f, 0.005f, 0.006f, 18), I, W);

            // Mustard scarf: a chunky wrap with fringed tails hanging down the front and back on the left.
            var scarf = new B();
            scarf.Append(CharRing(new Vector3(0f, 1.525f, 0.012f), Vector3.up, 0.112f, 0.1f, 0.045f, 0.04f, 36, qa => 0.012f * Mathf.Sin(qa * 3f + 1f)), I, W);
            scarf.Append(CharRing(new Vector3(0f, 1.565f, 0.018f), new Vector3(-0.1f, 1f, 0.15f), 0.095f, 0.085f, 0.03f, 0.03f, 32), I, W);
            scarf.Append(CharEllipsoid(new Vector3(0.05f, 0.045f, 0.038f), 14, 10, 1f, qp => qp * (1f + 0.1f * Mathf.Sin(qp.y * 60f))), Matrix4x4.Translate(new Vector3(-0.05f, 1.49f, 0.12f)), W);
            System.Func<float, float, Vector3> tailF = (qa, qb) =>
            {
                float ly = Mathf.LerpUnclamped(1.49f, 1.16f, qb);
                float lth = Mathf.PI * 0.5f + Mathf.LerpUnclamped(0.35f, 0.85f, qa) + 0.05f * qb;
                return pr.Point(ly, lth, 0.022f + 0.01f * Mathf.Sin(Mathf.Clamp01(qa) * Mathf.PI) + 0.006f * Mathf.Sin(qb * 5f));
            };
            scarf.Append(CrewSheet(tailF, (qa, qb) => 0.009f * CharCapEnd(qb, 0.04f), 36, 26), I, W);
            CrewFringe(scarf, tailF(0f, 1f), tailF(1f, 1f), 9, new Vector3(0f, -0.045f, 0.01f), 0.0045f, W);
            System.Func<float, float, Vector3> tailB = (qa, qb) =>
            {
                float ly = Mathf.LerpUnclamped(1.5f, 1.2f, qb);
                float lth = -Mathf.PI * 0.5f - Mathf.LerpUnclamped(0.25f, 0.75f, qa);
                return pr.Point(ly, lth, 0.022f + 0.01f * Mathf.Sin(Mathf.Clamp01(qa) * Mathf.PI) + 0.006f * Mathf.Sin(qb * 4f + 1f));
            };
            scarf.Append(CrewSheet(tailB, (qa, qb) => 0.009f * CharCapEnd(qb, 0.04f), 36, 26), I, W);
            CrewFringe(scarf, tailB(0f, 1f), tailB(1f, 1f), 9, new Vector3(0f, -0.045f, -0.01f), 0.0045f, W);
            CharObj("Scarf", body, scarf, scarfMat, Vector3.zero, Quaternion.identity);

            // Head: young and worried (brows up in the middle, a small frown), freckles, blue eyes, big ears,
            // tousled blond hair poking out under a slouchy blue knit beanie.
            var hs = new CharHead { C = new Vector3(0f, 0.15f, 0f), R = new Vector3(0.2f, 0.225f, 0.205f), Jaw = 0.2f, Chin = 0.02f, Cheek = 0.012f, CheekY = -0.3f, Back = 0.02f };
            var st = PeopleStyle(m, CharIrisMat("TideWickIris", new Color(0.35f, 0.55f, 0.72f)), CrewMat("WickBrow", new Color(0.72f, 0.52f, 0.26f)));
            st.EyeX = 0.08f; st.EyeY = 0f; st.EyeA = 0.042f; st.EyeB = 0.05f; st.EyeDepth = 0.011f; st.EyeRoll = -2f;
            st.IrisW = 0.56f; st.IrisH = 0.58f; st.LashW = 0.0042f; st.LashFlick = 0.008f;
            st.BrowY = 0.09f; st.BrowIn = 0.03f; st.BrowOut = 0.11f; st.BrowW = 0.011f; st.BrowArch = 0.006f; st.BrowThick = 0.005f;
            st.MouthY = -0.125f; st.MouthScale = 0.85f;
            var head = CrewHead(body, v, new Vector3(0f, 1.565f, 0.015f), 0.72f, hs, st, skin, "Frown",
                new Vector3(0.033f, 0.04f, 0.052f), new Vector2(0f, -0.045f), CrewMat("WickNose", new Color(0.98f, 0.66f, 0.56f)), new Vector3(0.036f, 0.056f, 0.04f));
            if (v.brows != null && v.brows.Length == 2)
            {
                if (v.brows[0] != null) v.brows[0].localRotation = Quaternion.Euler(0f, 0f, 15f);
                if (v.brows[1] != null) v.brows[1].localRotation = Quaternion.Euler(0f, 0f, -15f);
            }
            PeopleBlush(head, hs, Mats.Toon("VillagerBlush", new Color(1f, 0.6f, 0.6f), outline: false), 0.1f, -0.07f, new Vector2(0.028f, 0.016f));
            var freck = new B();
            Vector2[] fr = { new Vector2(0.06f, -0.068f), new Vector2(0.075f, -0.082f), new Vector2(0.09f, -0.066f), new Vector2(0.104f, -0.085f), new Vector2(0.084f, -0.098f), new Vector2(0.066f, -0.09f), new Vector2(0.115f, -0.07f) };
            foreach (var fp in fr)
                foreach (float sx in new[] { -1f, 1f })
                    freck.Append(CharFaceDecal(hs, new Vector2(sx * fp.x, fp.y), new Vector2(0.0055f, 0.005f), 0.0008f, 0.0024f, 10, 6), I, W);
            CharObj("Freckles", head, freck, CrewMat("WickFreckles", new Color(0.82f, 0.5f, 0.32f), false), Vector3.zero, Quaternion.identity, false);
            CharObj("Hair", head, CharHairCap(hs, 0.5f, 0f, -0.55f, 0.024f, 9, 0.012f), hair, Vector3.zero, Quaternion.identity);
            var locks = new B();
            foreach (float lx in new[] { -0.55f, -0.3f, -0.05f, 0.2f, 0.45f, 0.62f })
                locks.Append(CharLock(hs, new[] { new Vector3(lx, 0.62f, 0.78f), new Vector3(lx * 1.08f + 0.04f, 0.42f, 0.9f), new Vector3(lx * 1.12f + 0.08f, 0.24f, 0.96f) },
                    new[] { 0.028f, 0.03f, 0.024f }, 0.034f, 0.014f), I, W);
            foreach (float sx in new[] { -1f, 1f })
            {
                locks.Append(CharLock(hs, new[] { new Vector3(sx * 0.85f, 0.45f, 0.35f), new Vector3(sx * 0.97f, 0.2f, 0.32f), new Vector3(sx * 1f, 0.05f, 0.38f) },
                    new[] { 0.03f, 0.036f, 0.042f }, 0.04f, 0.016f), I, W);
                locks.Append(CharLock(hs, new[] { new Vector3(sx * 0.85f, 0.35f, -0.4f), new Vector3(sx * 0.95f, 0.05f, -0.35f), new Vector3(sx * 1.02f, -0.15f, -0.25f) },
                    new[] { 0.03f, 0.036f, 0.04f }, 0.04f, 0.016f), I, W);
                locks.Append(CharLock(hs, new[] { new Vector3(sx * 0.35f, 0.15f, -0.95f), new Vector3(sx * 0.4f, -0.15f, -0.92f), new Vector3(sx * 0.45f, -0.32f, -0.86f) },
                    new[] { 0.028f, 0.03f, 0.032f }, 0.042f, 0.016f), I, W);
            }
            CharObj("Hair Tufts", head, locks, hair, Vector3.zero, Quaternion.identity);
            var beanie = new GameObject("Beanie").transform;
            beanie.SetParent(head, false);
            beanie.localPosition = new Vector3(0f, 0f, 0.012f);
            beanie.localRotation = Quaternion.Euler(-10f, 0f, 0f);
            float cy = hs.C.y;
            Vector3[] bkeys = { new Vector3(cy + 0.04f, 0f, 0f), new Vector3(cy + 0.045f, 0.235f, 0.232f), new Vector3(cy + 0.16f, 0.238f, 0.234f), new Vector3(cy + 0.27f, 0.2f, 0.2f), new Vector3(cy + 0.34f, 0.12f, 0.12f), new Vector3(cy + 0.37f, 0f, 0f) };
            CharObj("Knit", beanie, CharLathe(bkeys, 64, 26, (qa, qb) => 1f + 0.016f * Mathf.Abs(Mathf.Sin(qa * 18f))), knit, Vector3.zero, Quaternion.identity);
            CharObj("Fold", beanie, CharRing(new Vector3(0f, cy + 0.08f, 0f), Vector3.up, 0.248f, 0.245f, 0.05f, 0.026f, 48), knit, Vector3.zero, Quaternion.identity);

            // Brass spyglass in the right hand, held low.
            var glass = new GameObject("Spyglass").transform;
            glass.SetParent(body, false);
            glass.localPosition = rightHand;
            glass.localRotation = Quaternion.FromToRotation(Vector3.up, new Vector3(0.22f, -0.55f, 0.8f).normalized);
            Vector3[] tube =
            {
                new Vector3(-0.12f, 0f, 0f), new Vector3(-0.118f, 0.018f, 0.018f), new Vector3(-0.1f, 0.02f, 0.02f), new Vector3(-0.095f, 0.024f, 0.024f), new Vector3(0.02f, 0.024f, 0.024f),
                new Vector3(0.025f, 0.03f, 0.03f), new Vector3(0.17f, 0.03f, 0.03f), new Vector3(0.175f, 0.038f, 0.038f), new Vector3(0.205f, 0.04f, 0.04f), new Vector3(0.21f, 0f, 0f),
            };
            CharObj("Tube", glass, CharLathe(tube, 24, 44), brass, Vector3.zero, Quaternion.identity);
            Vector3[] grip = { new Vector3(-0.09f, 0f, 0f), new Vector3(-0.088f, 0.027f, 0.027f), new Vector3(0f, 0.027f, 0.027f), new Vector3(0.002f, 0f, 0f) };
            CharObj("Grip", glass, CharLathe(grip, 24, 12), CrewMat("WickGrip", new Color(0.36f, 0.2f, 0.12f)), Vector3.zero, Quaternion.identity);
            CharObj("Lens", glass, CharEllipsoid(new Vector3(0.032f, 0.003f, 0.032f), 20, 6), CrewMat("WickLens", new Color(0.55f, 0.7f, 0.78f), false), new Vector3(0f, 0.211f, 0f), Quaternion.identity, false);

            // Rope coil on the right hip, a pouch on the left, a small one at the back.
            Vector3 coil = new Vector3(0.222f, 0.82f, -0.06f);
            var ropeB = CrewCoil(coil, Vector3.right, 0.055f, 0.085f, 4, 0.01f);
            ropeB.Append(CharLimb(new[] { coil + new Vector3(0.02f, -0.085f, 0f), coil + new Vector3(0.025f, -0.15f, 0.008f), coil + new Vector3(0.022f, -0.21f, 0.004f) }, 0.009f, 0.008f, Vector3.forward, 0.2f), I, W);
            CharObj("Rope Coil", body, ropeB, ropeMat, Vector3.zero, Quaternion.identity);
            var flaps = new B();
            CrewPouch(leatherB, flaps, brassB, new Vector3(-0.115f, 0.87f, 0.162f), Vector3.forward, new Vector3(0.065f, 0.06f, 0.03f));
            leatherB.Append(CharLimb(new[] { new Vector3(-0.1f, 0.97f, 0.148f), new Vector3(-0.105f, 0.95f, 0.16f), new Vector3(-0.11f, 0.93f, 0.165f) }, 0.007f, 0.007f, Vector3.right, 0.2f), I, W);
            CrewPouch(leatherB, flaps, brassB, new Vector3(0.085f, 0.92f, -0.16f), Vector3.back, new Vector3(0.05f, 0.045f, 0.025f));
            CharObj("Pouch Flaps", body, flaps, CrewMat("WickLeatherDark", new Color(0.4f, 0.23f, 0.12f)), Vector3.zero, Quaternion.identity);

            CharObj("Trousers", body, khakiB, khaki, Vector3.zero, Quaternion.identity);
            CharObj("Braces", body, leatherB, leather, Vector3.zero, Quaternion.identity);
            CharObj("Brass", body, brassB, brass, Vector3.zero, Quaternion.identity);
            CharObj("Skin", body, skinB, skin, Vector3.zero, Quaternion.identity);
        }

        // ================================================================== Oyo, the fish-folk accordionist

        private static void CrewBuildOyo(Transform body, Villager v, Mats m)
        {
            var I = CrewI;
            var W = Color.white;
            var shirtMat = CrewMat("OyoShirt", new Color(0.97f, 0.7f, 0.16f));
            var shirtDk = CrewMat("OyoShirtCuff", new Color(0.92f, 0.6f, 0.12f));
            var green = CrewMat("OyoTrousers", new Color(0.17f, 0.47f, 0.42f));
            var bootMat = CrewMat("OyoBoots", new Color(0.74f, 0.21f, 0.14f));
            var soleMat = CrewMat("OyoSole", new Color(0.36f, 0.2f, 0.12f));
            var leather = CrewMat("OyoLeather", new Color(0.5f, 0.28f, 0.14f));
            var leatherDk = CrewMat("OyoLeatherDark", new Color(0.4f, 0.21f, 0.1f));
            var scaleSkin = CrewMat("OyoScales", new Color(0.56f, 0.66f, 0.84f));
            var faceMat = CrewMat("OyoFace", new Color(0.93f, 0.89f, 0.8f));
            var scarfMat = CrewMat("OyoNeckerchief", new Color(0.18f, 0.56f, 0.86f));
            var platesMat = CrewVc("OyoPlatesVC");
            var finMat = CrewVc("OyoFinsVC");
            var gold = CrewMat("OyoGold", new Color(0.95f, 0.75f, 0.32f), false);
            var brass = CrewBrass();
            var brassB = new B();
            var leatherB = new B();
            var flapB = new B();
            var goldB = new B();
            var armB = new B();
            var scalesB = new B();
            Color pBlue = CrewCol(0.42f, 0.56f, 0.84f), pEdge = CrewCol(0.86f, 0.86f, 0.92f), pDeep = CrewCol(0.3f, 0.42f, 0.74f);
            System.Func<float, float, Color> plateCol = (qa, qb) =>
            {
                float lr = Mathf.Sin(Mathf.Clamp01(qb) * Mathf.PI);
                return Color.Lerp(Color.Lerp(pDeep, pBlue, lr), pEdge, CharSmooth(0.72f, 0.97f, lr));
            };
            Color fBlue = CrewCol(0.5f, 0.62f, 0.86f), fOrange = CrewCol(0.98f, 0.56f, 0.3f);
            System.Func<float, float, Color> finCol = (qa, qb) =>
            {
                float lr = Mathf.Sin(Mathf.Clamp01(qb) * Mathf.PI);
                float rib = 1f - 0.18f * Mathf.Pow(Mathf.Abs(Mathf.Cos(qa * Mathf.PI * 8f)), 10f);
                Color lc = Color.Lerp(fBlue, fOrange, CharSmooth(0.45f, 0.95f, lr));
                return new Color(lc.r * rib, lc.g * rib, lc.b * rib, 0f);
            };

            // Round red boots with slouched cuffs under very baggy green patched trousers.
            var boots = new B();
            var soles = new B();
            var greenB = new B();
            Vector3[] hips = { new Vector3(0.36f, 0f, 0f), new Vector3(0.365f, 0.3f, 0.27f), new Vector3(0.46f, 0.335f, 0.295f), new Vector3(0.56f, 0.32f, 0.28f), new Vector3(0.6f, 0f, 0f) };
            greenB.Append(CharLathe(hips, 48, 20, (qa, qb) => 1f + 0.012f * Mathf.Sin(qa * 8f + qb * 15f)), I, W);
            foreach (float sx in new[] { -1f, 1f })
            {
                float x = sx * 0.155f;
                greenB.Append(CharLimb(new[] { new Vector3(sx * 0.15f, 0.48f, 0f), new Vector3(sx * 0.168f, 0.36f, 0.02f), new Vector3(x, 0.27f, 0.02f) },
                    0.16f, 0.105f, Vector3.forward, 0.14f, 0.178f), I, W);
                CrewBoot(boots, soles, leatherB, brassB, x, 0.28f, 0.1f, 1.45f, new[] { 0.17f }, sx);
                boots.Append(CharRing(new Vector3(x, 0.255f, 0.02f), Vector3.up, 0.13f, 0.128f, 0.05f, 0.036f, 32, qa => 0.008f * Mathf.Sin(qa * 3f)), I, W);
                boots.Append(CharRing(new Vector3(x, 0.19f, 0.022f), Vector3.up, 0.112f, 0.11f, 0.026f, 0.022f, 30), I, W);
            }
            CharObj("Boots", body, boots, bootMat, Vector3.zero, Quaternion.identity);
            CharObj("Soles", body, soles, soleMat, Vector3.zero, Quaternion.identity);
            CharObj("Patch A", body, CrewPatch(new Vector3(0.165f, 0.37f, 0.02f), new Vector3(0.3f, 0f, 1f), 0.172f, 0.05f, 0.055f, 10f), CrewMat("OyoPatchA", new Color(0.3f, 0.6f, 0.5f)), Vector3.zero, Quaternion.identity);
            CharObj("Patch B", body, CrewPatch(new Vector3(-0.165f, 0.38f, 0.02f), new Vector3(-1f, 0f, 0.25f), 0.172f, 0.05f, 0.05f, -8f), CrewMat("OyoPatchB", new Color(0.56f, 0.64f, 0.3f)), Vector3.zero, Quaternion.identity);

            // Puffy yellow shirt with short puffed sleeves.
            Vector3[] torso =
            {
                new Vector3(0.55f, 0f, 0f), new Vector3(0.555f, 0.315f, 0.285f), new Vector3(0.6f, 0.345f, 0.305f), new Vector3(0.68f, 0.322f, 0.29f),
                new Vector3(0.8f, 0.31f, 0.28f), new Vector3(0.9f, 0.28f, 0.25f), new Vector3(0.96f, 0.22f, 0.2f), new Vector3(1.0f, 0.12f, 0.11f), new Vector3(1.02f, 0f, 0f),
            };
            var pr = new CrewProfile(torso);
            var shirtB = new B();
            shirtB.Append(CharLathe(torso, 60, 40, (qa, qb) => 1f + 0.018f * Mathf.Sin(qa * 7f + qb * 10f) * CharSmooth(0.75f, 0.55f, qb)), I, W);
            var cuffB = new B();

            // Scaly arms (shingled scales down the forearms) and four-fingered hands gripping the accordion ends.
            foreach (float sx in new[] { -1f, 1f })
            {
                Vector3 sh = new Vector3(sx * 0.235f, 0.9f, 0f), md = new Vector3(sx * 0.315f, 0.82f, 0.035f), el = new Vector3(sx * 0.335f, 0.745f, 0.1f);
                shirtB.Append(CharLimb(new[] { sh, md, el }, 0.1f, 0.094f, Vector3.forward, 0.12f, 0.118f), I, W);
                Vector3 ax = (md - el).normalized;
                cuffB.Append(CharRing(el + ax * 0.012f, ax, 0.098f, 0.098f, 0.034f, 0.03f, 30, qa => 0.006f * Mathf.Sin(qa * 5f)), I, W);
                Vector3 wr = new Vector3(sx * 0.3f, 0.735f, 0.31f);
                armB.Append(CharLimb(new[] { el, (el + wr) * 0.5f + new Vector3(sx * 0.01f, -0.01f, 0f), wr }, 0.074f, 0.058f, Vector3.up, 0.15f, 0.07f), I, W);
                Vector3 t = (wr - el).normalized;
                Vector3 baseOut = new Vector3(sx * 0.8f, 0.6f, 0f);
                baseOut = (baseOut - t * Vector3.Dot(baseOut, t)).normalized;
                for (int row = 0; row < 3; row++)
                    for (int k = 0; k < 5; k++)
                    {
                        float f = 0.16f + row * 0.26f + ((k % 2 == 0) ? 0f : 0.1f);
                        Vector3 c0 = Vector3.Lerp(el, wr, f);
                        float rr = Mathf.Lerp(0.074f, 0.058f, f);
                        float ang = (k - 2f) * 0.75f;
                        Vector3 outw = Quaternion.AngleAxis(ang * Mathf.Rad2Deg, t) * baseOut;
                        scalesB.Append(CrewPlate(c0 + outw * rr, outw, t, 0.03f, 0.02f, 0.04f, 0.005f, 0.25f, 0.5f / rr, plateCol), I, W);
                    }
                Vector3 palm = new Vector3(sx * 0.272f, 0.75f, 0.37f);
                armB.Append(CharEllipsoid(new Vector3(0.036f, 0.047f, 0.042f), 16, 12, 0.85f), Matrix4x4.Translate(palm), W);
                foreach (float dy in new[] { 0.03f, 0f, -0.03f })
                    armB.Append(CharLimb(new[] { palm + new Vector3(-sx * 0.004f, dy, 0.03f), palm + new Vector3(-sx * 0.016f, dy * 1.05f, 0.09f), palm + new Vector3(-sx * 0.052f, dy * 1.05f, 0.112f) },
                        0.0175f, 0.0155f, Vector3.up, 0.3f, -1f, 12, 10), I, W);
                armB.Append(CharLimb(new[] { palm + new Vector3(0f, 0.035f, -0.015f), palm + new Vector3(-sx * 0.03f, 0.09f, -0.005f), palm + new Vector3(-sx * 0.065f, 0.115f, 0f) },
                    0.018f, 0.015f, Vector3.forward, 0.3f, -1f, 12, 10), I, W);
            }
            CharObj("Shirt", body, shirtB, shirtMat, Vector3.zero, Quaternion.identity);
            CharObj("Sleeve Cuffs", body, cuffB, shirtDk, Vector3.zero, Quaternion.identity);
            CharObj("Arms", body, armB, scaleSkin, Vector3.zero, Quaternion.identity);
            CharObj("Arm Scales", body, scalesB, platesMat, Vector3.zero, Quaternion.identity);

            // The red-and-gold accordion: carved end boxes with gold scrollwork, brass buttons, dark pleated bellows.
            var acc = new GameObject("Accordion").transform;
            acc.SetParent(body, false);
            acc.localPosition = new Vector3(0f, 0.75f, 0.37f);
            acc.localRotation = Quaternion.Euler(0f, 0f, -4f);
            var ends = new B();
            var accGold = new B();
            var accBrass = new B();
            foreach (float sx in new[] { -1f, 1f })
            {
                ends.Append(CharEllipsoid(new Vector3(0.04f, 0.13f, 0.105f), 20, 16, 0.3f), Matrix4x4.Translate(new Vector3(sx * 0.2f, 0f, 0f)), W);
                accGold.Append(CharRing(new Vector3(sx * 0.2f, 0f, 0.104f), Vector3.forward, 0.03f, 0.112f, 0.004f, 0.004f, 40), I, W);
                var sw = new Vector3[9];
                for (int k = 0; k < 9; k++)
                {
                    float f = k / 8f;
                    sw[k] = new Vector3(sx * 0.2f + 0.016f * Mathf.Sin(f * Mathf.PI * 3f), Mathf.Lerp(-0.09f, 0.09f, f), 0.108f);
                }
                accGold.Append(CharTube(sw, CharFill(Vector3.forward, 9), qa => 0.0045f * CharCap(qa, 0.05f), qa => 0.003f * CharCap(qa, 0.05f), 60, 6), I, W);
            }
            for (int k = 0; k < 5; k++)
                accBrass.Append(CharEllipsoid(new Vector3(0.011f, 0.011f, 0.007f), 10, 8), Matrix4x4.Translate(new Vector3(0.226f, -0.08f + k * 0.04f, 0.1f)), W);
            var bellows = new B();
            for (int k = 0; k < 11; k++)
            {
                float px = Mathf.Lerp(-0.15f, 0.15f, k / 10f);
                bellows.Append(CharEllipsoid(new Vector3(0.0135f, 0.12f, 0.098f), 12, 10, 0.4f), Matrix4x4.Translate(new Vector3(px, 0f, 0f)),
                    (k % 2 == 0) ? CrewCol(0.16f, 0.12f, 0.11f) : CrewCol(0.86f, 0.78f, 0.62f));
            }
            CharObj("Ends", acc, ends, CrewMat("OyoAccordion", new Color(0.72f, 0.16f, 0.11f)), Vector3.zero, Quaternion.identity);
            CharObj("Scrollwork", acc, accGold, gold, Vector3.zero, Quaternion.identity, false);
            CharObj("Buttons", acc, accBrass, brass, Vector3.zero, Quaternion.identity, false);
            CharObj("Bellows", acc, bellows, CrewVc("OyoBellowsVC"), Vector3.zero, Quaternion.identity);

            // Belt, crossed straps and pouches with a sun badge and a shell badge, and a tassel.
            leatherB.Append(CharRing(new Vector3(0f, 0.655f, 0.006f), Vector3.up, 0.336f, 0.306f, 0.024f, 0.014f, 52), I, W);
            brassB.Append(CharRing(new Vector3(0f, 0.655f, 0.327f), Vector3.forward, 0.034f, 0.028f, 0.006f, 0.007f, 20), I, W);
            Vector2[] sA =
            {
                new Vector2(0.67f, Mathf.PI * 0.5f - 0.78f), new Vector2(0.8f, Mathf.PI * 0.5f - 0.72f), new Vector2(0.92f, Mathf.PI * 0.5f - 0.62f),
                new Vector2(0.985f, 0.2f), new Vector2(0.92f, -0.55f), new Vector2(0.8f, -1.25f), new Vector2(0.67f, -2.1f),
            };
            var sB = new Vector2[sA.Length];
            for (int k = 0; k < sA.Length; k++) sB[k] = new Vector2(sA[k].x, Mathf.PI - sA[k].y);
            leatherB.Append(CrewLatheStrap(pr, sA, 0.01f, 0.022f, 0.006f), I, W);
            leatherB.Append(CrewLatheStrap(pr, sB, 0.015f, 0.022f, 0.006f), I, W);
            foreach (float sx in new[] { -1f, 1f })
                brassB.Append(CharRing(pr.Point(0.84f, Mathf.PI * 0.5f - sx * 0.71f, 0.022f), pr.Normal(0.84f, Mathf.PI * 0.5f - sx * 0.71f), 0.016f, 0.013f, 0.004f, 0.005f, 14), I, W);
            CrewPouch(leatherB, flapB, brassB, new Vector3(0.37f, 0.555f, 0.06f), Vector3.right, new Vector3(0.08f, 0.07f, 0.035f));
            goldB.Append(CrewFlat(new Vector3(0.415f, 0.54f, 0.06f), Vector3.back, Vector3.up, CrewStar(8, 0.012f, 0.026f, 4f), 0.004f), I, W);
            CrewPouch(leatherB, flapB, brassB, new Vector3(-0.37f, 0.555f, 0f), Vector3.left, new Vector3(0.08f, 0.07f, 0.035f));
            System.Func<float, Vector2> shellOutline = qa =>
            {
                float ls = Mathf.Sin(qa), lc = Mathf.Cos(qa);
                float lr = ls > -0.2f ? 0.024f * (0.86f + 0.14f * Mathf.Abs(Mathf.Cos(qa * 4.5f))) : 0.024f * Mathf.Lerp(0.86f, 0.42f, CharSmooth(-0.2f, -0.6f, ls));
                return new Vector2(lc * lr, ls * lr * 0.9f);
            };
            Vector3 shellO = new Vector3(-0.415f, 0.54f, 0f);
            goldB.Append(CrewFlat(shellO, Vector3.forward, Vector3.up, shellOutline, 0.004f), I, W);
            for (int k = 0; k < 5; k++)
            {
                float a = Mathf.Lerp(0.4f, Mathf.PI - 0.4f, k / 4f);
                Vector3 e0 = shellO + Vector3.up * -0.008f + Vector3.left * 0.0035f;
                Vector3 e1 = shellO + Vector3.forward * (Mathf.Cos(a) * 0.02f) + Vector3.up * (Mathf.Sin(a) * 0.019f) + Vector3.left * 0.0035f;
                goldB.Append(CharLimb(new[] { e0, (e0 + e1) * 0.5f, e1 }, 0.0018f, 0.0016f, Vector3.left, 0.2f), I, W);
            }
            CrewPouch(leatherB, flapB, brassB, new Vector3(0.17f, 0.6f, -0.31f), new Vector3(0.45f, 0f, -0.9f), new Vector3(0.06f, 0.055f, 0.03f));
            var tassel = new B();
            tassel.Append(CharEllipsoid(new Vector3(0.014f, 0.016f, 0.014f), 10, 8), Matrix4x4.Translate(new Vector3(-0.36f, 0.6f, 0.085f)), W);
            CrewFringe(tassel, new Vector3(-0.368f, 0.59f, 0.078f), new Vector3(-0.352f, 0.59f, 0.092f), 7, new Vector3(0f, -0.085f, 0f), 0.006f, W);
            brassB.Append(CharRing(new Vector3(-0.36f, 0.632f, 0.085f), Vector3.left, 0.016f, 0.016f, 0.004f, 0.004f, 16), I, W);
            CharObj("Tassel", body, tassel, CrewMat("OyoTassel", new Color(0.86f, 0.55f, 0.24f)), Vector3.zero, Quaternion.identity);

            // Blue neckerchief: a puffy wrap, knotted at the back with two tails.
            var scarf = new B();
            scarf.Append(CharRing(new Vector3(0f, 0.935f, 0.012f), Vector3.up, 0.255f, 0.232f, 0.048f, 0.045f, 44, qa => 0.01f * Mathf.Sin(qa * 3f)), I, W);
            scarf.Append(CharRing(new Vector3(0f, 0.905f, 0.03f), new Vector3(0f, 1f, -0.25f), 0.24f, 0.225f, 0.035f, 0.035f, 40), I, W);
            Vector3 knotP = new Vector3(0f, 0.93f, -0.31f);
            scarf.Append(CharEllipsoid(new Vector3(0.055f, 0.048f, 0.045f), 14, 10, 1f, qp => qp * (1f + 0.1f * Mathf.Sin(qp.x * 70f))), Matrix4x4.Translate(knotP), W);
            Vector2[] scTail = { new Vector2(-0.035f, 0.04f), new Vector2(0.035f, 0.04f), new Vector2(0.04f, -0.04f), new Vector2(0.0f, -0.12f), new Vector2(-0.035f, -0.05f) };
            Vector2 sct = CrewCentre(scTail);
            foreach (float sx in new[] { -1f, 1f })
                scarf.Append(CrewFlat(knotP + new Vector3(sx * 0.035f, -0.075f, -0.035f), new Vector3(1f, -sx * 0.3f, 0f), new Vector3(sx * 0.25f, 1f, 0.1f),
                    CrewPoly(scTail, sct), 0.008f, (qx, qy) => -0.2f * qy * qy, 30, 8, null, sct), I, W);
            CharObj("Neckerchief", body, scarf, scarfMat, Vector3.zero, Quaternion.identity);

            // Head: a big round fish face with a pale muzzle and a huge happy open mouth, big brown eyes, a blue
            // scaly cap, orange-tipped fin ears and a mane of overlapping blue scale plates.
            var hs = new CharHead { C = new Vector3(0f, 0.15f, 0f), R = new Vector3(0.245f, 0.22f, 0.225f), Jaw = 0.05f, Chin = 0f, Cheek = 0.03f, CheekY = -0.3f, CheekX = 0.6f, Back = 0.02f };
            var st = PeopleStyle(m, CharIrisMat("TideOyoIris", new Color(0.45f, 0.24f, 0.1f)), CrewMat("OyoBrow", new Color(0.14f, 0.18f, 0.3f)));
            st.EyeX = 0.1f; st.EyeY = 0.02f; st.EyeA = 0.046f; st.EyeB = 0.054f; st.EyeDepth = 0.012f; st.EyeRoll = 6f;
            st.IrisW = 0.74f; st.IrisH = 0.76f; st.LashW = 0.0045f; st.LashFlick = 0.01f;
            st.BrowY = 0.09f; st.BrowIn = 0.055f; st.BrowOut = 0.14f; st.BrowW = 0.008f; st.BrowArch = 0.012f; st.BrowThick = 0.012f;
            st.MouthY = -0.1f; st.MouthScale = 2f; st.MouthOff = 0.004f;
            var head = CrewHead(body, v, new Vector3(0f, 1f, 0.05f), 1f, hs, st, faceMat, "OpenSmile",
                new Vector3(0.055f, 0.034f, 0.05f), new Vector2(0f, -0.052f), faceMat, new Vector3(0.01f, 0.012f, 0.01f));
            PeopleBlush(head, hs, Mats.Toon("VillagerBlush", new Color(1f, 0.6f, 0.6f), outline: false), 0.125f, -0.075f, new Vector2(0.03f, 0.018f));
            CharObj("Scale Cap", head, CharHairCap(hs, 0.45f, -0.25f, -0.85f, 0.007f, 1, 0f), scaleSkin, Vector3.zero, Quaternion.identity);

            var fins = new B();
            Vector2[] finPoly =
            {
                new Vector2(0f, -0.03f), new Vector2(0f, 0.03f), new Vector2(0.06f, 0.085f), new Vector2(0.083f, 0.062f), new Vector2(0.11f, 0.095f), new Vector2(0.124f, 0.052f),
                new Vector2(0.148f, 0.046f), new Vector2(0.134f, 0.006f), new Vector2(0.15f, -0.03f), new Vector2(0.106f, -0.034f), new Vector2(0.07f, -0.062f),
            };
            Vector2 finC = new Vector2(0.065f, 0.012f);
            foreach (float sx in new[] { -1f, 1f })
            {
                Vector3 root = hs.OnDir(new Vector3(sx, 0.06f, -0.12f), -0.008f);
                Vector3 fr = new Vector3(sx * 0.86f, 0.22f, -0.46f).normalized;
                Vector3 fu0 = new Vector3(0f, 1f, -0.2f);
                Vector3 fu = (fu0 - fr * Vector3.Dot(fu0, fr)).normalized;
                fins.Append(CrewFlat(root, fr, fu, CrewPoly(finPoly, finC), 0.007f, (qx, qy) => 0.04f * qx * qx, 40, 10, finCol, finC), I, W);
                foreach (int ti in new[] { 2, 4, 6, 8, 10 })
                {
                    Vector3 a0 = root + fr * 0.01f, a1 = root + fr * (finPoly[ti].x * 0.92f) + fu * (finPoly[ti].y * 0.92f);
                    fins.Append(CharLimb(new[] { a0, (a0 + a1) * 0.5f, a1 }, 0.004f, 0.0025f, Vector3.up, 0.2f), I, CrewCol(0.85f, 0.45f, 0.3f));
                }
            }
            CharObj("Fin Ears", head, fins, finMat, Vector3.zero, Quaternion.identity);

            var plates = new B();
            float[] psi = { 0.34f, 0.47f, 0.6f, 0.73f, 0.86f, 0.99f, 1.12f, 1.24f };
            int[] count = { 3, 4, 5, 5, 5, 5, 4, 3 };
            for (int row = 0; row < psi.Length; row++)
            {
                float ps = psi[row] * Mathf.PI;
                Vector3 d0 = new Vector3(0f, Mathf.Sin(ps), Mathf.Cos(ps));
                Vector3 t0 = new Vector3(0f, Mathf.Cos(ps), -Mathf.Sin(ps)); // down the cascade: over the crown, then down the back
                for (int k = 0; k < count[row]; k++)
                {
                    float a = (k - (count[row] - 1) * 0.5f) * 0.4f;
                    Vector3 d = Quaternion.AngleAxis(a * Mathf.Rad2Deg, t0) * d0;
                    float sz = 1f + 0.1f * Mathf.Sin(row * 1.3f + k * 2.1f) - 0.18f * Mathf.Abs(a);
                    plates.Append(CrewPlate(hs.OnDir(d, 0.014f + 0.003f * row), hs.Normal(d), t0, 0.058f * sz, 0.04f * sz, 0.09f * sz, 0.009f, 0.32f, 6f, plateCol), I, W);
                }
            }
            CharObj("Scale Plates", head, plates, platesMat, Vector3.zero, Quaternion.identity);

            // The mane carries on down the back, and a scaly tail with a fan fin hangs behind.
            var backPlates = new B();
            float[] ry = { 0.9f, 0.8f, 0.7f };
            for (int row = 0; row < ry.Length; row++)
            {
                int cnt = row == 1 ? 2 : 3;
                for (int k = 0; k < cnt; k++)
                {
                    float a = (k - (cnt - 1) * 0.5f) * 0.5f;
                    float th = -Mathf.PI * 0.5f + a;
                    backPlates.Append(CrewPlate(pr.Point(ry[row], th, 0.045f + 0.012f * row), pr.Normal(ry[row], th), Vector3.down, 0.075f, 0.05f, 0.11f, 0.01f, 0.28f, 5f, plateCol), I, W);
                }
            }
            Vector3[] tailPts = { new Vector3(0f, 0.52f, -0.22f), new Vector3(0f, 0.42f, -0.33f), new Vector3(0f, 0.32f, -0.43f), new Vector3(0f, 0.25f, -0.52f) };
            backPlates.Append(CharTube(tailPts, CharFill(Vector3.up, 4), qa => Mathf.Lerp(0.085f, 0.036f, qa) * CharCap(qa, 0.06f), qa => Mathf.Lerp(0.075f, 0.03f, qa) * CharCap(qa, 0.06f), 48, 18, false,
                (qa, qb) => Color.Lerp(pDeep, pBlue, 0.5f + 0.5f * Mathf.Sin(qb * Mathf.PI * 12f))), I, W);
            foreach (float tt in new[] { 0.22f, 0.48f, 0.72f })
            {
                Vector3 tp = CharSpline(tailPts, tt);
                Vector3 tg = (CharSpline(tailPts, tt + 0.02f) - CharSpline(tailPts, tt - 0.02f)).normalized;
                Vector3 tn = Vector3.Cross(Vector3.right, tg).normalized;
                float tr = Mathf.Lerp(0.075f, 0.03f, tt);
                backPlates.Append(CrewPlate(tp + tn * (tr * 0.95f), tn, tg, 0.05f * (1.1f - tt * 0.5f), 0.03f, 0.065f, 0.007f, 0.25f, 6f, plateCol), I, W);
            }
            CharObj("Back Scales", body, backPlates, platesMat, Vector3.zero, Quaternion.identity);
            Vector3 td = (tailPts[3] - tailPts[2]).normalized;
            Vector3 fUp = new Vector3(0f, -td.z, td.y);
            Vector2[] tailFin =
            {
                new Vector2(-0.012f, 0.028f), new Vector2(-0.012f, -0.028f), new Vector2(0.09f, -0.095f), new Vector2(0.165f, -0.135f), new Vector2(0.125f, -0.04f),
                new Vector2(0.135f, 0f), new Vector2(0.125f, 0.04f), new Vector2(0.165f, 0.135f), new Vector2(0.09f, 0.095f),
            };
            Vector2 tfc = new Vector2(0.07f, 0f);
            var tailFinB = new B();
            tailFinB.Append(CrewFlat(tailPts[3], td, fUp, CrewPoly(tailFin, tfc), 0.008f, null, 44, 10, finCol, tfc), I, W);
            foreach (int ti in new[] { 2, 3, 7, 8 })
            {
                Vector3 a0 = tailPts[3] + td * 0.01f, a1 = tailPts[3] + td * (tailFin[ti].x * 0.92f) + fUp * (tailFin[ti].y * 0.92f);
                tailFinB.Append(CharLimb(new[] { a0, (a0 + a1) * 0.5f, a1 }, 0.0045f, 0.003f, Vector3.right, 0.2f), I, CrewCol(0.85f, 0.45f, 0.3f));
            }
            CharObj("Tail Fin", body, tailFinB, finMat, Vector3.zero, Quaternion.identity);

            CharObj("Trousers", body, greenB, green, Vector3.zero, Quaternion.identity);
            CharObj("Straps", body, leatherB, leather, Vector3.zero, Quaternion.identity);
            CharObj("Pouch Flaps", body, flapB, leatherDk, Vector3.zero, Quaternion.identity);
            CharObj("Badges", body, goldB, gold, Vector3.zero, Quaternion.identity, false);
            CharObj("Brass", body, brassB, brass, Vector3.zero, Quaternion.identity);
        }
    }
}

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
    // Merry Refrain, and a crew of four chunky singing sailors sculpted with the character kit.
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

            Vector3 shore = FindShore(gen, island, Vector3.right);
            Vector3 land = StoryLandFrom(gen, island, shore, Vector3.left);
            StoryBuildSaltCrates(m, root, land, director);
            StoryBuildCage(gen, island, m, root, director);
            StoryBuildWispFlock(m, root, director);
            StoryBuildShip(m, root, shore, director);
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

        private static void StoryBuildSaltCrates(Mats m, Transform parent, Vector3 land, ChapterOne director)
        {
            var root = new GameObject("Salt Crates").transform;
            root.SetParent(parent, false);
            root.position = land + new Vector3(-1.5f, 0f, 3.2f);
            root.rotation = Quaternion.Euler(0f, -15f, 0f);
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

        private static void StoryBuildShip(Mats m, Transform parent, Vector3 shore, ChapterOne director)
        {
            Vector3 moorPos = new Vector3(shore.x + 13f, 0f, shore.z - 3f);
            var moor = new GameObject("Ship Mooring").transform;
            moor.SetParent(parent, false);
            moor.SetPositionAndRotation(moorPos, Quaternion.identity); // bow north, along the shore
            var start = new GameObject("Ship Start").transform;
            start.SetParent(parent, false);
            start.position = moorPos + new Vector3(95f, 0f, -75f);
            director.shipMoor = moor;
            director.shipStart = start;

            var ship = new GameObject("Tidecaller Ship (Merry Refrain)").transform;
            ship.SetParent(parent, false);
            ship.SetPositionAndRotation(moorPos, Quaternion.identity);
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
            public string[] Lines;
        }

        private static void StoryBuildCrew(IslandGenerator gen, Transform island, Mats m, Transform parent, Vector3 land)
        {
            var crew = new GameObject("The Tidecallers").transform;
            crew.SetParent(parent, false);
            Vector3 look = new Vector3(-1f, 0f, 0.15f); // toward the island

            var looks = new[]
            {
                new StorySailorLook
                {
                    Name = "Captain Isolde Brine", Id = "captain", Hat = "captain", Coat = true, Stripes = false,
                    Shirt = new Color(0.14f, 0.24f, 0.42f), Stripe = new Color(0.96f, 0.78f, 0.36f), Trousers = new Color(0.9f, 0.88f, 0.8f),
                    Boots = new Color(0.24f, 0.16f, 0.12f), Skin = new Color(0.78f, 0.56f, 0.42f), Hair = new Color(0.86f, 0.86f, 0.84f),
                    Scarf = new Color(0.12f, 0.6f, 0.62f), NameColor = new Color(0.36f, 0.86f, 0.82f), Scale = new Vector3(1.05f, 1.08f, 1.05f), Pitch = 1.45f,
                    Lines = new[] { "Ahoy! Give us a moment, friend - it's rude to stop a shanty halfway." },
                },
                new StorySailorLook
                {
                    Name = "Bosun Tamsin", Id = "tamsin", Hat = "bandana", Prop = "drum", Beard = true,
                    Shirt = new Color(0.97f, 0.95f, 0.9f), Stripe = new Color(0.82f, 0.24f, 0.22f), Trousers = new Color(0.3f, 0.34f, 0.46f),
                    Boots = new Color(0.2f, 0.16f, 0.14f), Skin = new Color(0.62f, 0.42f, 0.3f), Hair = new Color(0.2f, 0.13f, 0.1f),
                    Scarf = new Color(0.86f, 0.26f, 0.22f), NameColor = new Color(1f, 0.55f, 0.45f), Scale = new Vector3(1.28f, 1.08f, 1.22f), Pitch = 1.1f,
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
                    Scarf = new Color(0.98f, 0.8f, 0.3f), NameColor = new Color(0.55f, 0.78f, 1f), Scale = new Vector3(0.9f, 1.2f, 0.9f), Pitch = 1.7f,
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
                    Scarf = new Color(0.36f, 0.72f, 0.92f), NameColor = new Color(1f, 0.86f, 0.4f), Scale = new Vector3(1.15f, 0.86f, 1.12f), Pitch = 2.1f,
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
                Vector3 at = StoryGroundAt(gen, island, land + offsets[i]);
                var v = StoryBuildSailor(crew, at, PeopleYaw(at, at + look + new Vector3(0f, 0f, (i - 1.5f) * 0.3f)), m, looks[i]);
                v.gameObject.SetActive(false); // they come ashore when the ship arrives
            }

            // The rowboat they came ashore in, pulled up on the sand.
            Vector3 boatAt = StoryGroundAt(gen, island, land + new Vector3(1.4f, 0f, -1.4f));
            var row = PM.Hull(2.4f, 1.1f, new Color(0.96f, 0.9f, 0.8f), new Color(0.12f, 0.44f, 0.5f), new Color(0.5f, 0.18f, 0.16f), new Color(0.72f, 0.52f, 0.34f), new Color(0.42f, 0.28f, 0.19f));
            var rb = MeshObj("Tidecaller Rowboat", crew, SaveMesh(row.ToMesh("Rowboat"), "Rowboat"), m.Roof, boatAt + Vector3.up * 0.25f, Quaternion.Euler(4f, 70f, 8f), Vector3.one, isStatic: false);
            StoryRope(rb, "Oar", new Vector3(-0.3f, 0.45f, -0.6f), new Vector3(0.4f, 0.5f, 0.7f), 0.03f, m.Wood, false);
        }

        private static Villager StoryBuildSailor(Transform parent, Vector3 pos, float yaw, Mats m, StorySailorLook L)
        {
            float capH = 1.7f * L.Scale.y;
            var v = PeopleRoot(parent, "Villager - " + L.Name, pos, yaw, capH, 0.4f * Mathf.Max(L.Scale.x, L.Scale.z), out var body);
            body.localScale = L.Scale;
            string k = L.Id;
            var shirt = Mats.Toon("Tide" + k + "Shirt", L.Shirt);
            var stripe = Mats.Toon("Tide" + k + "Stripe", L.Stripe);
            var trousers = Mats.Toon("Tide" + k + "Trousers", L.Trousers);
            var boots = Mats.Toon("Tide" + k + "Boots", L.Boots);
            var skin = Mats.Toon("Tide" + k + "Skin", L.Skin);
            var hair = Mats.Toon("Tide" + k + "Hair", L.Hair);
            var scarf = Mats.Toon("Tide" + k + "Scarf", L.Scarf);
            var brass = Mats.Toon("TideBrass", new Color(0.95f, 0.74f, 0.32f));
            Mats.SetColor(brass, "_SpecColor", new Color(1f, 0.95f, 0.8f)); Mats.SetFloat(brass, "_SpecSize", 0.1f);
            var blush = Mats.Toon("VillagerBlush", new Color(1f, 0.6f, 0.6f), outline: false);

            // Legs and boots.
            foreach (float sx in new[] { -1f, 1f })
            {
                string side = sx < 0f ? "L" : "R";
                float x = sx * 0.13f;
                CharObj("Leg" + side, body, CharLimb(new[] { new Vector3(x, 0.52f, 0f), new Vector3(x, 0.36f, 0.01f), new Vector3(x, 0.2f, 0f) }, 0.1f, 0.088f, Vector3.forward, 0.1f),
                    trousers, Vector3.zero, Quaternion.identity);
                var boot = new B();
                boot.Append(CharLimb(new[] { new Vector3(x, 0.27f, 0f), new Vector3(x, 0.15f, 0.01f), new Vector3(x, 0.07f, 0.02f) }, 0.092f, 0.088f, Vector3.forward, 0.08f), Matrix4x4.identity, Color.white);
                boot.Append(CharEllipsoid(new Vector3(0.09f, 0.065f, 0.14f), 22, 14, 0.6f, p => { if (p.y < -0.045f) p.y = Mathf.Lerp(p.y, -0.05f, 0.6f); return p; }),
                    Matrix4x4.Translate(new Vector3(x, 0.065f, 0.06f)), Color.white);
                boot.Append(CharRing(new Vector3(x, 0.26f, 0f), Vector3.up, 0.1f, 0.1f, 0.03f, 0.014f, 20), Matrix4x4.identity, Color.white);
                CharObj("Boot" + side, body, boot, boots, Vector3.zero, Quaternion.identity);
            }

            // Torso: a striped jersey, or the captain's long coat.
            Vector3[] keys = L.Coat
                ? new[]
                {
                    new Vector3(0.22f, 0f, 0f), new Vector3(0.23f, 0.36f, 0.32f), new Vector3(0.35f, 0.33f, 0.29f), new Vector3(0.5f, 0.32f, 0.27f),
                    new Vector3(0.68f, 0.33f, 0.27f), new Vector3(0.84f, 0.32f, 0.26f), new Vector3(0.95f, 0.23f, 0.19f), new Vector3(1.02f, 0.12f, 0.1f), new Vector3(1.04f, 0f, 0f),
                }
                : new[]
                {
                    new Vector3(0.42f, 0f, 0f), new Vector3(0.44f, 0.28f, 0.24f), new Vector3(0.5f, 0.31f, 0.26f), new Vector3(0.66f, 0.33f, 0.27f),
                    new Vector3(0.82f, 0.32f, 0.26f), new Vector3(0.94f, 0.25f, 0.2f), new Vector3(1.0f, 0.14f, 0.12f), new Vector3(1.04f, 0f, 0f),
                };
            System.Func<float, float, float> folds = (th, y) => 1f + (L.Coat ? 0.03f * CharSmooth(0.45f, 0.25f, y) * Mathf.Sin(th * 8f) : 0.01f * Mathf.Sin(th * 6f + y * 9f));
            CharObj("Torso", body, CharLathe(keys, 56, 52, folds), shirt, Vector3.zero, Quaternion.identity);
            if (L.Stripes)
            {
                var rings = new B();
                foreach (float y in new[] { 0.53f, 0.61f, 0.69f, 0.77f, 0.85f })
                {
                    Vector2 r = PeopleProfileAt(keys, y);
                    rings.Append(CharRing(new Vector3(0f, y, 0f), Vector3.up, r.x + 0.004f, r.y + 0.004f, 0.024f, 0.006f, 32), Matrix4x4.identity, Color.white);
                }
                CharObj("Stripes", body, rings, stripe, Vector3.zero, Quaternion.identity);
            }
            {
                Vector2 r = PeopleProfileAt(keys, 0.48f);
                CharObj("Belt", body, CharRing(new Vector3(0f, 0.48f, 0f), Vector3.up, r.x * 1.03f, r.y * 1.03f, 0.045f, 0.016f, 32), boots, Vector3.zero, Quaternion.identity);
                CharObj("Buckle", body, CharEllipsoid(new Vector3(0.05f, 0.04f, 0.015f), 12, 8, 0.5f), brass, new Vector3(0f, 0.48f, r.y * 1.03f + 0.012f), Quaternion.identity);
            }
            if (L.Coat)
            {
                // Brass buttons, gold epaulettes and turned-back cuffs.
                for (int i = 0; i < 4; i++)
                {
                    float y = 0.58f + i * 0.1f;
                    Vector2 r = PeopleProfileAt(keys, y);
                    foreach (float sx in new[] { -0.07f, 0.07f })
                        CharObj("Button", body, CharEllipsoid(Vector3.one * 0.018f, 10, 6), brass, new Vector3(sx, y, r.y * Mathf.Sqrt(Mathf.Max(0f, 1f - (sx / r.x) * (sx / r.x))) + 0.008f), Quaternion.identity);
                }
                foreach (float sx in new[] { -1f, 1f })
                    CharObj("Epaulette", body, CharEllipsoid(new Vector3(0.1f, 0.035f, 0.09f), 16, 8), stripe, new Vector3(sx * 0.27f, 0.96f, 0f), Quaternion.Euler(0f, 0f, -sx * 18f));
            }
            // Neckerchief with a knot.
            CharObj("Neckerchief", body, CharRing(new Vector3(0f, 1.0f, 0f), Vector3.up, 0.15f, 0.135f, 0.05f, 0.03f, 24), scarf, Vector3.zero, Quaternion.identity);
            CharObj("Knot", body, CharEllipsoid(new Vector3(0.05f, 0.04f, 0.035f), 12, 8), scarf, new Vector3(0f, 0.97f, 0.15f), Quaternion.identity);
            CharObj("Kerchief Tail", body, CharEllipsoid(new Vector3(0.05f, 0.08f, 0.015f), 12, 8), scarf, new Vector3(0.02f, 0.89f, 0.17f), Quaternion.Euler(10f, 0f, 12f));

            // Arms (in the shirt or coat colour) and big hands.
            foreach (float sx in new[] { -1f, 1f })
            {
                string side = sx < 0f ? "L" : "R";
                Vector3 hand = L.Prop == "squeezebox" ? new Vector3(sx * 0.36f, 0.6f, 0.26f) : new Vector3(sx * 0.42f, 0.52f, 0.07f);
                Vector3 elbow = L.Prop == "squeezebox" ? new Vector3(sx * 0.4f, 0.72f, 0.1f) : new Vector3(sx * 0.37f, 0.76f, 0.03f);
                if (L.Prop == "spyglass" && sx > 0f) { hand = new Vector3(0.3f, 0.9f, 0.26f); elbow = new Vector3(0.4f, 0.8f, 0.1f); }
                CharObj("Arm" + side, body, CharLimb(new[] { new Vector3(sx * 0.27f, 0.94f, 0f), elbow, hand + new Vector3(0f, 0.06f, -0.01f) },
                    0.088f, 0.075f, Vector3.forward, 0.15f), shirt, Vector3.zero, Quaternion.identity);
                CharObj("Cuff" + side, body, CharRing(hand + new Vector3(0f, 0.05f, -0.01f), (elbow - hand).normalized, 0.072f, 0.072f, 0.035f, 0.016f, 20),
                    L.Coat ? stripe : shirt, Vector3.zero, Quaternion.identity);
                CharObj("Hand" + side, body, CharHand(hand, -sx, 1.4f), skin, Vector3.zero, Quaternion.identity);
            }

            // Head.
            var hs = new CharHead { C = new Vector3(0f, 0.15f, 0f), R = new Vector3(0.22f, 0.215f, 0.21f), Jaw = 0.12f, Chin = 0.012f, Cheek = 0.02f, CheekY = -0.26f, Back = 0.02f };
            var st = PeopleStyle(m, CharIrisMat("Tide" + k + "Iris", L.Id == "wick" ? new Color(0.3f, 0.5f, 0.7f) : new Color(0.3f, 0.22f, 0.14f)), hair);
            st.EyeX = 0.082f; st.EyeY = 0f; st.EyeA = 0.04f; st.EyeB = 0.046f; st.EyeDepth = 0.01f; st.EyeRoll = L.Id == "oyo" ? 4f : -3f;
            st.IrisW = 0.7f; st.IrisH = 0.72f; st.LashW = 0.004f; st.LashFlick = 0.006f;
            st.BrowY = 0.072f; st.BrowIn = 0.032f; st.BrowOut = 0.12f; st.BrowW = L.Beard ? 0.02f : 0.012f; st.BrowArch = 0.014f; st.BrowThick = L.Beard ? 0.01f : 0.005f;
            st.MouthY = -0.11f; st.MouthScale = 1f;
            if (L.Beard) st.MouthOff = 0.03f;
            var head = PeopleHead(body, new Vector3(0f, 1.06f, 0.02f), hs, st, skin, v, L.Id == "captain" ? "Smile" : "Smile",
                new Vector3(0.036f, 0.03f, 0.034f), new Vector2(0f, -0.04f), null, new Vector3(0.03f, 0.05f, 0.038f));
            PeopleBlush(head, hs, blush, 0.115f, -0.055f, new Vector2(0.03f, 0.018f));
            float cy = hs.C.y;

            if (L.Beard)
            {
                System.Func<Vector3, Vector3> lumpy = p => p * (1f + 0.07f * Mathf.Sin(p.x * 38f) * Mathf.Sin(p.y * 33f + 1f));
                var beard = new B();
                beard.Append(CharEllipsoid(new Vector3(0.2f, 0.15f, 0.14f), 30, 20, 1f, lumpy), Matrix4x4.Translate(hs.C + new Vector3(0f, -0.14f, 0.07f)), Color.white);
                CharObj("Beard", head, beard, hair, Vector3.zero, Quaternion.identity);
            }

            switch (L.Hat)
            {
                case "captain":
                {
                    // White hair swept back into a short tail, under a teal tricorne trimmed in gold with a white plume.
                    CharObj("Hair", head, CharHairCap(hs, 0.6f, 0f, -0.5f, 0.028f, 8, 0.01f), hair, Vector3.zero, Quaternion.identity);
                    CharObj("Hair Tail", head, CharEllipsoid(new Vector3(0.05f, 0.11f, 0.05f), 14, 10), hair, hs.C + new Vector3(0f, -0.12f, -0.24f), Quaternion.Euler(-20f, 0f, 0f));
                    var hatMat = Mats.Toon("TideCaptainHat", new Color(0.1f, 0.22f, 0.3f));
                    var hat = new GameObject("Hat").transform;
                    hat.SetParent(head, false);
                    hat.localRotation = Quaternion.Euler(-6f, 0f, 0f);
                    Vector3[] crown = { new Vector3(cy + 0.08f, 0f, 0f), new Vector3(cy + 0.085f, 0.21f, 0.21f), new Vector3(cy + 0.19f, 0.2f, 0.2f), new Vector3(cy + 0.26f, 0.13f, 0.13f), new Vector3(cy + 0.28f, 0f, 0f) };
                    CharObj("Crown", hat, CharLathe(crown, 36, 24), hatMat, Vector3.zero, Quaternion.identity);
                    Vector3[] brim =
                    {
                        new Vector3(cy + 0.1f, 0.2f, 0.2f), new Vector3(cy + 0.095f, 0.3f, 0.3f), new Vector3(cy + 0.1f, 0.37f, 0.37f),
                        new Vector3(cy + 0.115f, 0.36f, 0.36f), new Vector3(cy + 0.11f, 0.29f, 0.29f), new Vector3(cy + 0.112f, 0.2f, 0.2f),
                    };
                    System.Func<float, float, float> brimLift = (th, y) => 0.16f * Mathf.Pow(Mathf.Abs(Mathf.Cos(1.5f * th + Mathf.PI * 0.5f)), 3f) * CharSmooth(cy + 0.1f, cy + 0.115f, y + 0.02f);
                    CharObj("Brim", hat, CharLathe(brim, 60, 30, null, brimLift), hatMat, Vector3.zero, Quaternion.identity);
                    CharObj("Hat Band", hat, CharRing(new Vector3(0f, cy + 0.11f, 0f), Vector3.up, 0.213f, 0.213f, 0.03f, 0.008f, 32), stripe, Vector3.zero, Quaternion.identity);
                    var plume = Mats.Toon("TidePlume", new Color(0.98f, 0.97f, 0.94f));
                    var pts = new[] { new Vector3(0.15f, cy + 0.2f, -0.05f), new Vector3(0.24f, cy + 0.34f, -0.12f), new Vector3(0.22f, cy + 0.45f, -0.26f), new Vector3(0.12f, cy + 0.48f, -0.36f) };
                    CharObj("Plume", hat, CharTube(pts, CharFill(new Vector3(1f, 0.3f, 0f), 4), w => 0.05f * Mathf.Sin(Mathf.PI * (0.1f + 0.85f * w)) * CharCap(w, 0.1f), w => 0.012f * CharCap(w, 0.1f), 24, 10),
                        plume, Vector3.zero, Quaternion.identity);
                    break;
                }
                case "bandana":
                {
                    CharObj("Bandana", head, CharHairCap(hs, 0.5f, 0.02f, -0.55f, 0.03f, 5, 0.008f), scarf, Vector3.zero, Quaternion.identity);
                    var dots = new B();
                    for (int i = 0; i < 6; i++)
                        dots.Append(CharEllipsoid(Vector3.one * 0.016f, 8, 6), Matrix4x4.Translate(hs.OnDir(new Vector3(-0.6f + i * 0.24f, 0.8f, 0.3f - Mathf.Abs(i - 2.5f) * 0.08f), 0.03f)), Color.white);
                    CharObj("Bandana Dots", head, dots, Mats.Toon("TideDots", new Color(0.98f, 0.95f, 0.9f), outline: false), Vector3.zero, Quaternion.identity, false);
                    Vector3 back = hs.OnDir(new Vector3(0.1f, 0.15f, -1f), 0.02f);
                    CharObj("Knot", head, CharEllipsoid(new Vector3(0.05f, 0.04f, 0.04f), 12, 8), scarf, back, Quaternion.identity);
                    foreach (float sx in new[] { -1f, 1f })
                        CharObj("Tail", head, CharEllipsoid(new Vector3(0.035f, 0.1f, 0.015f), 12, 8), scarf, back + new Vector3(sx * 0.04f, -0.09f, -0.02f), Quaternion.Euler(-15f, 0f, sx * 20f));
                    // A gold hoop earring.
                    CharObj("Earring", head, CharRing(hs.OnDir(new Vector3(-1f, -0.25f, 0.05f), 0.01f), Vector3.right, 0.025f, 0.025f, 0.008f, 0.006f, 16), brass, Vector3.zero, Quaternion.identity);
                    break;
                }
                case "beanie":
                {
                    CharObj("Hair", head, CharHairCap(hs, 0.55f, 0.08f, -0.45f, 0.03f, 9, 0.014f), hair, Vector3.zero, Quaternion.identity);
                    Vector3[] beanie = { new Vector3(cy + 0.05f, 0f, 0f), new Vector3(cy + 0.055f, 0.235f, 0.232f), new Vector3(cy + 0.15f, 0.23f, 0.228f), new Vector3(cy + 0.26f, 0.17f, 0.17f), new Vector3(cy + 0.32f, 0.08f, 0.08f), new Vector3(cy + 0.33f, 0f, 0f) };
                    var knit = Mats.Toon("TideBeanie", new Color(0.16f, 0.58f, 0.6f));
                    CharObj("Beanie", head, CharLathe(beanie, 40, 26, (th, y) => 1f + 0.018f * Mathf.Abs(Mathf.Sin(th * 14f))), knit, new Vector3(0f, 0.01f, -0.01f), Quaternion.Euler(-10f, 0f, 0f));
                    CharObj("Fold", head, CharRing(new Vector3(0f, cy + 0.085f, -0.01f), Vector3.up, 0.245f, 0.242f, 0.06f, 0.022f, 36, null, th => 1f), knit, Vector3.zero, Quaternion.Euler(-10f, 0f, 0f));
                    CharObj("Pompom", head, CharEllipsoid(Vector3.one * 0.06f, 14, 10, 1f, p => p * (1f + 0.15f * Mathf.Sin(p.x * 80f) * Mathf.Sin(p.y * 70f))), stripe, new Vector3(0f, cy + 0.33f, -0.06f), Quaternion.identity);
                    break;
                }
                default:
                {
                    // A cloud of tight dark curls.
                    var curls = new B();
                    curls.Append(CharHairCap(hs, 0.62f, 0.1f, -0.55f, 0.035f, 16, 0.025f), Matrix4x4.identity, Color.white);
                    for (int i = 0; i < 14; i++)
                    {
                        float a = i / 14f * Mathf.PI * 2f;
                        Vector3 d = new Vector3(Mathf.Cos(a) * 0.9f, 0.55f + 0.25f * Mathf.Sin(i * 1.7f), Mathf.Sin(a) * 0.9f);
                        if (d.z > 0.5f && d.y < 0.7f) d.y = 0.8f;
                        curls.Append(CharEllipsoid(Vector3.one * 0.06f, 12, 8), Matrix4x4.Translate(hs.OnDir(d, 0.02f)), Color.white);
                    }
                    CharObj("Curls", head, curls, hair, Vector3.zero, Quaternion.identity);
                    CharObj("Earring", head, CharRing(hs.OnDir(new Vector3(1f, -0.25f, 0.05f), 0.01f), Vector3.right, 0.022f, 0.022f, 0.008f, 0.006f, 16), brass, Vector3.zero, Quaternion.identity);
                    break;
                }
            }

            // Props.
            switch (L.Prop)
            {
                case "drum":
                {
                    var drum = new GameObject("Drum").transform;
                    drum.SetParent(body, false);
                    drum.localPosition = new Vector3(-0.36f, 0.62f, 0.12f);
                    drum.localRotation = Quaternion.Euler(0f, 0f, 70f);
                    Vector3[] shell = { new Vector3(-0.1f, 0f, 0f), new Vector3(-0.1f, 0.16f, 0.16f), new Vector3(0f, 0.17f, 0.17f), new Vector3(0.1f, 0.16f, 0.16f), new Vector3(0.1f, 0f, 0f) };
                    CharObj("Shell", drum, CharLathe(shell, 28, 12), Mats.Toon("TideDrum", new Color(0.72f, 0.34f, 0.2f)), Vector3.zero, Quaternion.identity);
                    CharObj("Skin", drum, CharEllipsoid(new Vector3(0.158f, 0.008f, 0.158f), 24, 6), Mats.Toon("TideDrumSkin", new Color(0.96f, 0.9f, 0.76f)), new Vector3(0f, 0.1f, 0f), Quaternion.identity);
                    for (int i = 0; i < 8; i++)
                    {
                        float a = i / 8f * Mathf.PI * 2f;
                        StoryRope(drum, "Lacing", new Vector3(Mathf.Cos(a) * 0.165f, 0.09f, Mathf.Sin(a) * 0.165f), new Vector3(Mathf.Cos(a + 0.4f) * 0.165f, -0.09f, Mathf.Sin(a + 0.4f) * 0.165f), 0.006f, stripe, false);
                    }
                    StoryRope(body, "Drum Strap", new Vector3(0.25f, 0.96f, 0.05f), new Vector3(-0.32f, 0.66f, 0.18f), 0.015f, boots, false);
                    break;
                }
                case "spyglass":
                {
                    var glass = new GameObject("Spyglass").transform;
                    glass.SetParent(body, false);
                    glass.localPosition = new Vector3(0.3f, 0.92f, 0.3f);
                    glass.localRotation = Quaternion.Euler(-60f, 10f, 0f);
                    Vector3[] tube = { new Vector3(-0.02f, 0f, 0f), new Vector3(-0.015f, 0.03f, 0.03f), new Vector3(0.14f, 0.03f, 0.03f), new Vector3(0.15f, 0.036f, 0.036f), new Vector3(0.3f, 0.036f, 0.036f), new Vector3(0.31f, 0.044f, 0.044f), new Vector3(0.42f, 0.044f, 0.044f), new Vector3(0.43f, 0f, 0f) };
                    CharObj("Tube", glass, CharLathe(tube, 18, 30), brass, Vector3.zero, Quaternion.identity);
                    break;
                }
                case "squeezebox":
                {
                    var box = new GameObject("Squeezebox").transform;
                    box.SetParent(body, false);
                    box.localPosition = new Vector3(0f, 0.62f, 0.3f);
                    var end = Mats.Toon("TideBoxEnd", new Color(0.62f, 0.2f, 0.24f));
                    foreach (float sx in new[] { -1f, 1f })
                    {
                        CharObj("End", box, CharEllipsoid(new Vector3(0.05f, 0.13f, 0.11f), 16, 10, 0.35f), end, new Vector3(sx * 0.26f, 0f, 0f), Quaternion.identity);
                        for (int i = 0; i < 3; i++)
                            CharObj("Button", box, CharEllipsoid(Vector3.one * 0.016f, 8, 6), brass, new Vector3(sx * 0.31f, 0.06f - i * 0.05f, 0.03f), Quaternion.identity);
                    }
                    var pleats = new B();
                    for (int i = 0; i < 7; i++)
                    {
                        float x = -0.2f + i * (0.4f / 6f);
                        pleats.Append(CharEllipsoid(new Vector3(0.018f, 0.12f, 0.1f), 10, 8, 0.4f), Matrix4x4.Translate(new Vector3(x, 0f, 0f)), Color.white);
                    }
                    CharObj("Bellows", box, pleats, Mats.Toon("TideBellows", new Color(0.96f, 0.9f, 0.76f)), Vector3.zero, Quaternion.identity);
                    break;
                }
            }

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
    }
}

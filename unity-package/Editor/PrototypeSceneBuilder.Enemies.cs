using System.Collections.Generic;
using GodsRhythm.Game;
using UnityEngine;
using B = GodsRhythm.EditorTools.ProceduralMeshes.Builder;
using PM = GodsRhythm.EditorTools.ProceduralMeshes;

namespace GodsRhythm.EditorTools
{
    // Extra enemies and encounters: husk camps (a driftwood tent, a cold campfire, a grey totem and a
    // chest, guarded by two husks and a shield husk). One camp on the west side of the home island and,
    // if another module built a GameObject named "Island 2", a small one there.
    public static partial class PrototypeSceneBuilder
    {
        private static System.Random _enemiesRng;
        private static float EnemiesR01() => (float)_enemiesRng.NextDouble();
        private static float EnemiesRange(float a, float b) => a + (b - a) * EnemiesR01();

        static partial void BuildEnemies(IslandGenerator gen, Transform island, Mats m, GameObject systems)
        {
            _enemiesRng = new System.Random(5150);
            Physics.SyncTransforms();

            // ---------------- West camp on the home island
            System.Func<Vector3, Vector3> homeGround = p =>
            {
                Vector3 lp = island.InverseTransformPoint(new Vector3(p.x, 0f, p.z));
                return Ground(gen, island, new Vector3(lp.x, 0f, lp.z));
            };
            Vector3 want = island.TransformPoint(new Vector3(-30f, 0f, -5f));
            var nature = GameObject.Find("Nature");
            Vector3 west = EnemiesFindCampSpot(want, 9f, 6f, homeGround, island, nature != null ? nature.transform : null,
                minHeight: gen.beachHeight + 0.6f, pathCheck: lp => gen.PathDistance(new Vector2(lp.x, lp.z)) > 3f, islandRoot: island);
            EnemiesClearTrees(nature != null ? nature.transform : null, west, 7.5f);
            Vector3 toCentre = island.position - west; toCentre.y = 0f;
            float westYaw = toCentre.sqrMagnitude > 0.01f ? Quaternion.LookRotation(toCentre).eulerAngles.y : 90f;
            EnemiesBuildCamp(m, "Husk Camp West", "camp-west", west, westYaw, homeGround, 2, 1, 1f);
            Reserve(west, 8f);

            // ---------------- Small camp on the second island (built by the Interactables module, if present)
            var island2 = GameObject.Find("Shrine Isle"); // the second island (BuildInteractables)
            if (island2 == null) island2 = GameObject.Find("Island 2");
            if (island2 != null)
            {
                Transform t2 = island2.transform;
                var g2 = island2.GetComponent<IslandGenerator>();
                System.Func<Vector3, Vector3> ground2;
                float radius2;
                if (g2 != null)
                {
                    ground2 = p =>
                    {
                        Vector3 lp = t2.InverseTransformPoint(p);
                        return t2.TransformPoint(new Vector3(lp.x, g2.HeightAt(lp.x, lp.z), lp.z));
                    };
                    radius2 = g2.radius * Mathf.Max(t2.lossyScale.x, t2.lossyScale.z);
                }
                else
                {
                    ground2 = p => EnemiesRaycastGround(t2, p);
                    radius2 = EnemiesIslandRadius(island2);
                }
                // Look for open ground about a third of the way out from the middle (the centre is likely taken).
                Vector3 best = Vector3.zero;
                float bestScore = float.MaxValue;
                for (int ring = 0; ring < 3; ring++)
                {
                    float r = radius2 * (0.28f + ring * 0.14f);
                    for (int i = 0; i < 12; i++)
                    {
                        float a = i / 12f * Mathf.PI * 2f + ring * 0.4f;
                        Vector3 c = t2.position + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * r;
                        float score = EnemiesSpotScore(c, 4.5f, ground2, t2, null, 0.8f, null, t2);
                        if (score < bestScore) { bestScore = score; best = ground2(c); }
                    }
                }
                if (bestScore < 1000f)
                {
                    Vector3 to2 = t2.position - best; to2.y = 0f;
                    float yaw2 = to2.sqrMagnitude > 0.01f ? Quaternion.LookRotation(to2).eulerAngles.y : 0f;
                    var camp2 = EnemiesBuildCamp(m, "Husk Camp Island 2", "camp-island2", best, yaw2, ground2, 1, 1, 0.85f);
                    // Keep it with its island in the hierarchy (only under an unscaled root, so nothing gets skewed).
                    if ((t2.lossyScale - Vector3.one).sqrMagnitude < 0.0001f) camp2.transform.SetParent(t2, true);
                    Reserve(best, 6.5f);
                }
                else Debug.LogWarning("[God's Rhythm] Enemies: no open ground found on 'Island 2' for a husk camp.");
            }
            else Debug.Log("[God's Rhythm] Enemies: no 'Island 2' in the scene; only the home island camp was built.");
        }

        // =====================================================================
        // Placement
        // =====================================================================

        /// <summary>Best open, level spot within searchRadius of want (falls back to want itself).</summary>
        private static Vector3 EnemiesFindCampSpot(Vector3 want, float searchRadius, float campRadius, System.Func<Vector3, Vector3> ground,
            Transform island, Transform ignoreUnder, float minHeight, System.Func<Vector3, bool> pathCheck, Transform islandRoot)
        {
            Vector3 best = ground(want);
            float bestScore = float.MaxValue;
            for (float dx = -searchRadius; dx <= searchRadius + 0.01f; dx += 1.5f)
                for (float dz = -searchRadius; dz <= searchRadius + 0.01f; dz += 1.5f)
                {
                    Vector3 c = want + new Vector3(dx, 0f, dz);
                    if (pathCheck != null && !pathCheck(island.InverseTransformPoint(c))) continue;
                    float score = EnemiesSpotScore(c, campRadius, ground, islandRoot, ignoreUnder, minHeight, island, islandRoot);
                    score += new Vector2(dx, dz).magnitude * 0.08f; // prefer near the requested spot
                    if (score < bestScore) { bestScore = score; best = ground(c); }
                }
            if (bestScore >= 1000f) Debug.LogWarning("[God's Rhythm] Enemies: no clear level spot near " + want + "; building the camp there anyway.");
            return best;
        }

        /// <summary>
        /// Lower is better: unevenness of the ground over the camp's footprint. 1000+ means unusable
        /// (under water, reserved by another place, or something solid already standing there).
        /// </summary>
        private static float EnemiesSpotScore(Vector3 c, float radius, System.Func<Vector3, Vector3> ground, Transform groundRoot,
            Transform ignoreUnder, float minHeight, Transform heightSpace, Transform islandRoot)
        {
            Vector3 g = ground(c);
            float localY = heightSpace != null ? heightSpace.InverseTransformPoint(g).y : g.y;
            if (localY < minHeight || g.y < 0.6f) return 5000f;
            if (IsReserved(g, radius)) return 4000f;
            float lo = g.y, hi = g.y;
            for (int i = 0; i < 8; i++)
            {
                float a = i / 8f * Mathf.PI * 2f;
                for (int k = 1; k <= 2; k++)
                {
                    Vector3 s = ground(c + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * (radius * k * 0.5f));
                    if (s.y < 0.6f) return 3000f; // part of it in the sea
                    lo = Mathf.Min(lo, s.y); hi = Mathf.Max(hi, s.y);
                }
            }
            float uneven = hi - lo;
            if (uneven > 1.4f) return 2000f + uneven;
            // Anything solid already standing there (houses, chests, rocks with colliders; not trees we may clear).
            var hits = Physics.OverlapSphere(g + Vector3.up * 1.2f, radius * 0.85f, ~0, QueryTriggerInteraction.Ignore);
            foreach (var h in hits)
            {
                if (h == null) continue;
                Transform t = h.transform;
                if (t == groundRoot || (islandRoot != null && t == islandRoot) || h.GetComponent<IslandGenerator>() != null) continue;
                if (ignoreUnder != null && t.IsChildOf(ignoreUnder)) continue;
                return 1000f + uneven;
            }
            return uneven;
        }

        /// <summary>Removes trees (whole objects under the Nature root) standing inside the camp.</summary>
        private static void EnemiesClearTrees(Transform nature, Vector3 at, float radius)
        {
            if (nature == null) return;
            int removed = 0;
            for (int i = nature.childCount - 1; i >= 0; i--)
            {
                var c = nature.GetChild(i);
                if (c.name != "Tree" && c.name != "Pine" && c.name != "Palm") continue;
                Vector3 d = c.position - at; d.y = 0f;
                if (d.magnitude > radius) continue;
                Object.DestroyImmediate(c.gameObject);
                removed++;
            }
            if (removed > 0) Debug.Log($"[God's Rhythm] Enemies: cleared {removed} tree(s) for the husk camp.");
        }

        private static Vector3 EnemiesRaycastGround(Transform root, Vector3 p)
        {
            var hits = Physics.RaycastAll(new Vector3(p.x, root.position.y + 200f, p.z), Vector3.down, 400f, ~0, QueryTriggerInteraction.Ignore);
            bool found = false;
            float y = float.MaxValue;
            foreach (var h in hits)
            {
                if (h.transform != root && !h.transform.IsChildOf(root)) continue;
                // The lowest hit on the island is its ground (props stand on top of it).
                if (h.point.y < y) { y = h.point.y; found = true; }
            }
            return new Vector3(p.x, found ? y : -10f, p.z);
        }

        private static float EnemiesIslandRadius(GameObject go)
        {
            var rends = go.GetComponentsInChildren<Renderer>();
            if (rends.Length == 0) return 30f;
            Bounds b = rends[0].bounds;
            foreach (var r in rends) b.Encapsulate(r.bounds);
            return Mathf.Max(10f, Mathf.Min(b.extents.x, b.extents.z));
        }

        // =====================================================================
        // Camp
        // =====================================================================

        private static HuskCamp EnemiesBuildCamp(Mats m, string name, string id, Vector3 centre, float yaw, System.Func<Vector3, Vector3> ground,
            int husks, int shieldHusks, float scale)
        {
            var root = new GameObject(name);
            root.transform.position = centre;
            root.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            Quaternion rot = root.transform.rotation;
            Vector3 At(float x, float z) => ground(centre + rot * new Vector3(x, 0f, z) * scale);
            var grey = new List<Renderer>();

            // Fire pit at the centre: a ring of stones, cold logs and ash.
            var fire = new GameObject("Campfire").transform;
            fire.SetParent(root.transform, false);
            fire.position = At(0f, 0f) + Vector3.up * 0.05f;
            var stones = new B();
            for (int i = 0; i < 8; i++)
            {
                float a = i / 8f * Mathf.PI * 2f;
                stones.Append(PM.Rock(EnemiesRange(0f, 40f), new Color(0.72f, 0.70f, 0.68f), new Color(0.42f, 0.40f, 0.44f), 0.25f),
                    Matrix4x4.TRS(new Vector3(Mathf.Cos(a) * 0.72f, 0.05f, Mathf.Sin(a) * 0.72f), Quaternion.Euler(0f, EnemiesRange(0f, 360f), 0f), Vector3.one * EnemiesRange(0.18f, 0.26f)), Color.white);
            }
            MeshObj("FireStones", fire, SaveMesh(stones.ToMesh("CampStones"), "CampStones"), m.RockMat, Vector3.zero, Quaternion.identity, Vector3.one * scale);
            var logs = new B();
            var barkLo = new Color(0.40f, 0.28f, 0.2f); var barkHi = new Color(0.62f, 0.5f, 0.38f);
            for (int i = 0; i < 4; i++)
            {
                float a = i / 4f * Mathf.PI * 2f + 0.4f;
                Vector3 foot = new Vector3(Mathf.Cos(a) * 0.45f, 0f, Mathf.Sin(a) * 0.45f);
                Vector3 tip = new Vector3(0f, 0.62f, 0f);
                Vector3 d = tip - foot;
                logs.Append(PM.Trunk(d.magnitude * 1.1f, 0.06f, 0.04f, 0.02f, i * 3.1f, barkLo, barkHi, 6, 2),
                    Matrix4x4.TRS(foot, Quaternion.FromToRotation(Vector3.up, d.normalized), Vector3.one), Color.white);
            }
            logs.Append(PM.Blob(2f, new Color(0.35f, 0.33f, 0.33f), new Color(0.2f, 0.19f, 0.2f), 0.2f, 1),
                Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(0.5f, 0.06f, 0.5f)), Color.white);
            grey.Add(MeshObj("FireLogs", fire, SaveMesh(logs.ToMesh("CampLogs"), "CampLogs"), m.Creature, Vector3.zero, Quaternion.identity, Vector3.one * scale, isStatic: false).GetComponent<Renderer>());

            // Driftwood tent behind the fire, its open end facing the fire.
            var tent = EnemiesBuildTent(m, root.transform, At(0f, -3.6f), rot, scale);
            grey.AddRange(tent.GetComponentsInChildren<Renderer>());

            // A driftwood log to sit on.
            if (scale > 0.95f)
            {
                var seat = new B();
                seat.Append(PM.Trunk(1.8f, 0.18f, 0.15f, 0.05f, 7.7f, barkLo, barkHi, 8, 3), Matrix4x4.TRS(new Vector3(0f, 0.15f, -0.9f), Quaternion.Euler(90f, 0f, 0f), Vector3.one), Color.white);
                var seatT = MeshObj("Seat Log", root.transform, SaveMesh(seat.ToMesh("CampSeat"), "CampSeat"), m.Creature, Vector3.zero, Quaternion.identity, Vector3.one, isStatic: false);
                Vector3 seatAt = At(1.9f, 0.2f);
                seatT.position = seatAt;
                seatT.rotation = rot * Quaternion.Euler(0f, 70f, 0f);
                grey.Add(seatT.GetComponent<Renderer>());
            }

            // The grey totem at one side, facing the fire.
            Vector3 totemAt = At(-2.6f, -1.2f);
            var totem = EnemiesBuildTotem(m, root.transform, totemAt, Quaternion.LookRotation(EnemiesFlat(fire.position - totemAt, rot * Vector3.forward)), scale);
            foreach (var r in totem.GetComponentsInChildren<Renderer>()) if (r.name != "Glint") grey.Add(r);

            // A little chest on the other side, holding the camp's reward.
            Vector3 chestAt = At(2.5f, -1.6f);
            Transform lid, reward;
            EnemiesBuildChest(m, root.transform, chestAt, Quaternion.LookRotation(EnemiesFlat(fire.position - chestAt, rot * Vector3.forward)), out lid, out reward);

            // Guards idling round the fire, looking outwards.
            var members = new List<SilentHusk>();
            int total = husks + shieldHusks;
            for (int i = 0; i < total; i++)
            {
                bool shield = i >= husks;
                // Plain husks spread across the sides of the camp; shield husks stand guard at the front.
                float a;
                if (shield)
                {
                    int s = i - husks;
                    a = shieldHusks == 1 ? 0f : Mathf.Lerp(-30f, 30f, s / (float)(shieldHusks - 1));
                }
                else
                {
                    float spread = shieldHusks > 0 ? 80f : 60f;
                    a = husks == 1 ? -spread : Mathf.Lerp(-spread, spread, i / (float)(husks - 1));
                }
                float r = shield ? 3.6f : 3.1f;
                Vector3 local = Quaternion.Euler(0f, a, 0f) * new Vector3(0f, 0f, r);
                Vector3 p = At(local.x, local.z);
                Vector3 outward = EnemiesFlat(p - fire.position, rot * Vector3.forward);
                string hName = $"{name} {(shield ? "Shield Husk" : "Husk")} {i + 1}";
                var h = EnemiesBuildHusk(m, p, hName, shield, Quaternion.LookRotation(outward).eulerAngles.y);
                h.transform.SetParent(root.transform, true);
                members.Add(h);
            }

            var camp = root.AddComponent<HuskCamp>();
            camp.campId = id;
            camp.members = members.ToArray();
            camp.totem = totem;
            camp.fire = fire;
            camp.flameMaterial = m.Glow;
            camp.chestLid = lid;
            camp.rewardPoint = reward;
            camp.greyRenderers = grey.ToArray();
            if (scale < 0.95f) { camp.rewardShards = 2; camp.rewardHearts = 1; }
            return camp;
        }

        private static Vector3 EnemiesFlat(Vector3 v, Vector3 fallback)
        {
            v.y = 0f;
            return v.sqrMagnitude > 0.0001f ? v.normalized : fallback;
        }

        private static Transform EnemiesBuildTent(Mats m, Transform parent, Vector3 at, Quaternion rot, float scale)
        {
            var tent = new GameObject("Tent").transform;
            tent.SetParent(parent, false);
            tent.position = at - Vector3.up * 0.05f;
            tent.rotation = rot; // local +Z (the ridge) points at the fire: the open end faces it
            float w = 2.7f, depth = 2.6f, rise = 1.75f;
            var cloth = new Color(0.86f, 0.62f, 0.44f); var clothEdge = new Color(0.55f, 0.36f, 0.3f);
            var b = new B();
            b.Append(PM.GableRoof(w, depth, rise, 0.05f, cloth, clothEdge), Matrix4x4.identity, Color.white);
            // Closed back wall (both windings, so it shows from inside and out).
            Vector3 l = new Vector3(-w * 0.5f, 0f, -depth * 0.5f), r = new Vector3(w * 0.5f, 0f, -depth * 0.5f), t = new Vector3(0f, rise, -depth * 0.5f);
            var back = clothEdge * 1.15f; back.a = 1f;
            b.FlatTri(l, t, r, back, back, back);
            b.FlatTri(l, r, t, back, back, back);
            // A sun-faded patch stripe down each slope.
            var stripe = new Color(0.55f, 0.72f, 0.78f);
            foreach (float sx in new[] { -1f, 1f })
            {
                Vector3 e = new Vector3(sx * w * 0.5f, 0f, 0f), top = new Vector3(0f, rise, 0f);
                Vector3 n = (Vector3.Cross(Vector3.forward, top - e) * -sx).normalized * 0.03f;
                Vector3 a0 = e + Vector3.forward * 0.25f + n, a1 = e - Vector3.forward * 0.25f + n;
                Vector3 b0 = Vector3.Lerp(e, top, 0.85f) + Vector3.forward * 0.25f + n, b1 = Vector3.Lerp(e, top, 0.85f) - Vector3.forward * 0.25f + n;
                b.FlatTri(a0, b0, b1, stripe, stripe, stripe); b.FlatTri(a0, b1, a1, stripe, stripe, stripe);
                b.FlatTri(a0, b1, b0, stripe, stripe, stripe); b.FlatTri(a0, a1, b1, stripe, stripe, stripe);
            }
            // Driftwood A-frames at both ends and a ridge pole.
            var poleLo = new Color(0.5f, 0.4f, 0.32f); var poleHi = new Color(0.72f, 0.62f, 0.5f);
            foreach (float z in new[] { -depth * 0.5f - 0.05f, depth * 0.5f + 0.05f })
                foreach (float sx in new[] { -1f, 1f })
                {
                    Vector3 foot = new Vector3(sx * w * 0.5f, 0f, z), ridge = new Vector3(0f, rise, z);
                    Vector3 d = ridge - foot;
                    b.Append(PM.Trunk(d.magnitude * 1.18f, 0.06f, 0.045f, 0.03f, sx * 2f + z, poleLo, poleHi, 6, 2),
                        Matrix4x4.TRS(foot, Quaternion.FromToRotation(Vector3.up, d.normalized), Vector3.one), Color.white);
                }
            b.Append(PM.Trunk(depth + 0.5f, 0.055f, 0.05f, 0.02f, 3.3f, poleLo, poleHi, 6, 2),
                Matrix4x4.TRS(new Vector3(0f, rise + 0.03f, -depth * 0.5f - 0.25f), Quaternion.Euler(90f, 0f, 0f), Vector3.one), Color.white);
            MeshObj("TentMesh", tent, SaveMesh(b.ToMesh("CampTent"), "CampTent"), m.Creature, Vector3.zero, Quaternion.identity, Vector3.one * scale, isStatic: false);
            var col = tent.gameObject.AddComponent<BoxCollider>();
            col.size = new Vector3(w * 0.85f, rise * 0.8f, depth) * scale;
            col.center = new Vector3(0f, rise * 0.4f, 0f) * scale;
            return tent;
        }

        private static Transform EnemiesBuildTotem(Mats m, Transform parent, Vector3 at, Quaternion rot, float scale)
        {
            var totem = new GameObject("Totem").transform;
            totem.SetParent(parent, false);
            totem.position = at - Vector3.up * 0.1f;
            totem.rotation = rot;
            totem.localScale = Vector3.one * scale;
            var b = new B();
            b.Append(PM.Trunk(2.6f, 0.2f, 0.15f, 0.04f, 4.4f, new Color(0.46f, 0.34f, 0.26f), new Color(0.62f, 0.48f, 0.36f), 8, 3), Matrix4x4.identity, Color.white);
            // Three carved faces, each in one of the Helix colours (grey until the camp is freed).
            Color[] faces = { new Color(0.25f, 0.72f, 0.66f), new Color(0.98f, 0.5f, 0.4f), new Color(0.98f, 0.8f, 0.3f) };
            for (int i = 0; i < 3; i++)
            {
                float y = 0.65f + i * 0.68f;
                Color c = faces[i];
                b.Append(PM.Blob(11f + i * 3f, c, c * 0.6f, 0.08f, 1), Matrix4x4.TRS(new Vector3(0f, y, 0.02f), Quaternion.identity, new Vector3(0.34f, 0.32f, 0.32f)), Color.white);
                // A beak-like nose and a carved brow.
                b.Append(PM.Spike(0.07f, 0.24f, c * 0.8f, Color.Lerp(c, Color.white, 0.4f), 5),
                    Matrix4x4.TRS(new Vector3(0f, y - 0.04f, 0.28f), Quaternion.Euler(80f, 0f, 0f), Vector3.one), Color.white);
                b.Append(PM.Blob(20f + i, c * 0.75f, c * 0.5f, 0.05f, 1), Matrix4x4.TRS(new Vector3(0f, y + 0.12f, 0.24f), Quaternion.identity, new Vector3(0.28f, 0.05f, 0.08f)), Color.white);
            }
            // Song "horns" fanning out at the top.
            foreach (float sx in new[] { -1f, 1f })
                b.Append(PM.Spike(0.1f, 0.75f, new Color(0.35f, 0.55f, 0.95f), new Color(0.85f, 0.9f, 1f), 6),
                    Matrix4x4.TRS(new Vector3(sx * 0.12f, 2.35f, 0f), Quaternion.Euler(0f, 0f, -sx * 55f), Vector3.one), Color.white);
            b.Append(PM.Blob(31f, new Color(0.95f, 0.55f, 0.8f), new Color(0.6f, 0.3f, 0.55f), 0.1f, 1), Matrix4x4.TRS(new Vector3(0f, 2.6f, 0f), Quaternion.identity, Vector3.one * 0.18f), Color.white);
            MeshObj("TotemMesh", totem, SaveMesh(b.ToMesh("CampTotem"), "CampTotem"), m.Creature, Vector3.zero, Quaternion.identity, Vector3.one, isStatic: false);
            // Faint glints deep in the top face's eyes.
            foreach (float sx in new[] { -1f, 1f })
                Prim(PrimitiveType.Sphere, "Glint", totem, new Vector3(sx * 0.1f, 2.05f, 0.3f), Vector3.one * 0.05f, m.Glow);
            var col = totem.gameObject.AddComponent<CapsuleCollider>();
            col.radius = 0.3f;
            col.height = 2.8f;
            col.center = new Vector3(0f, 1.4f, 0f);
            return totem;
        }

        private static void EnemiesBuildChest(Mats m, Transform parent, Vector3 at, Quaternion rot, out Transform lid, out Transform reward)
        {
            var chest = new GameObject("Camp Chest").transform;
            chest.SetParent(parent, false);
            chest.position = at;
            chest.rotation = rot;
            var wood = new Color(0.62f, 0.42f, 0.26f); var woodDark = new Color(0.38f, 0.24f, 0.16f);
            var band = new Color(0.36f, 0.5f, 0.55f);
            var box = new B();
            box.Append(PM.Box(new Vector3(0.8f, 0.48f, 0.55f), wood, woodDark), Matrix4x4.Translate(new Vector3(0f, 0.24f, 0f)), Color.white);
            foreach (float x in new[] { -0.28f, 0.28f })
                box.Append(PM.Box(new Vector3(0.07f, 0.5f, 0.58f), band, band * 0.7f), Matrix4x4.Translate(new Vector3(x, 0.24f, 0f)), Color.white);
            MeshObj("ChestBox", chest, SaveMesh(box.ToMesh("CampChestBox"), "CampChestBox"), m.Creature, Vector3.zero, Quaternion.identity, Vector3.one, isStatic: false);
            // The lid hinges along its back top edge.
            lid = new GameObject("Lid").transform;
            lid.SetParent(chest, false);
            lid.localPosition = new Vector3(0f, 0.48f, -0.275f);
            var top = new B();
            top.Append(PM.Box(new Vector3(0.84f, 0.16f, 0.59f), wood * 1.08f, woodDark), Matrix4x4.Translate(new Vector3(0f, 0.08f, 0.29f)), Color.white);
            foreach (float x in new[] { -0.28f, 0.28f })
                top.Append(PM.Box(new Vector3(0.08f, 0.18f, 0.62f), band, band * 0.7f), Matrix4x4.Translate(new Vector3(x, 0.08f, 0.29f)), Color.white);
            top.Append(PM.Box(new Vector3(0.12f, 0.14f, 0.05f), new Color(0.95f, 0.8f, 0.35f), new Color(0.7f, 0.5f, 0.2f)), Matrix4x4.Translate(new Vector3(0f, 0.02f, 0.6f)), Color.white);
            MeshObj("LidMesh", lid, SaveMesh(top.ToMesh("CampChestLid"), "CampChestLid"), m.Creature, Vector3.zero, Quaternion.identity, Vector3.one, isStatic: false);
            reward = new GameObject("Reward Point").transform;
            reward.SetParent(chest, false);
            reward.localPosition = new Vector3(0f, 0.7f, 0.1f);
            var col = chest.gameObject.AddComponent<BoxCollider>();
            col.size = new Vector3(0.82f, 0.6f, 0.58f);
            col.center = new Vector3(0f, 0.3f, 0f);
        }

        // =====================================================================
        // Husks (copied from the main builder's BuildHusk, plus the shield variant)
        // =====================================================================

        private static SilentHusk EnemiesBuildHusk(Mats m, Vector3 p, string name, bool shield, float yaw)
        {
            var go = new GameObject(name);
            go.transform.position = p;
            go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            var col = go.AddComponent<CapsuleCollider>();
            col.height = 1.7f;
            col.radius = 0.45f;
            col.center = new Vector3(0f, 0.85f, 0f);
            var body = new GameObject("Body").transform;
            body.SetParent(go.transform, false);
            float seed = name.GetHashCode() % 97;

            // Vivid colours, drawn grey (silenced) until freed. Shield husks are a sea-green kind.
            Color hide, hideDark, belly, coral;
            if (shield)
            {
                hide = new Color(0.36f, 0.74f, 0.62f); hideDark = new Color(0.14f, 0.38f, 0.40f);
                belly = new Color(0.86f, 0.96f, 0.84f); coral = new Color(0.98f, 0.78f, 0.36f);
            }
            else
            {
                hide = new Color(0.66f, 0.50f, 0.90f); hideDark = new Color(0.30f, 0.19f, 0.50f);
                belly = new Color(0.93f, 0.84f, 0.97f); coral = new Color(0.98f, 0.52f, 0.42f);
            }
            var flesh = new B();
            flesh.Append(PM.Blob(seed, hide, hideDark, 0.16f), Matrix4x4.TRS(new Vector3(0f, 0.78f, -0.02f), Quaternion.Euler(12f, 0f, 0f), new Vector3(0.56f, 0.74f, 0.5f) * (shield ? 1.08f : 1f)), Color.white);
            flesh.Append(PM.Blob(seed + 3f, hide, hide * 0.75f, 0.12f), Matrix4x4.TRS(new Vector3(0f, 1.36f, 0.1f), Quaternion.identity, new Vector3(0.42f, 0.4f, 0.4f)), Color.white);
            flesh.Append(PM.Blob(seed + 5f, belly, belly * 0.82f, 0.1f), Matrix4x4.TRS(new Vector3(0f, 0.72f, 0.24f), Quaternion.Euler(12f, 0f, 0f), new Vector3(0.38f, 0.46f, 0.3f)), Color.white);
            foreach (float sx in new[] { -1f, 1f })
            {
                float shoulder = shield ? 1.2f : 1f; // shield husks are broad in the shoulder
                flesh.Append(PM.Blob(seed + sx, hide, hideDark, 0.12f), Matrix4x4.TRS(new Vector3(sx * 0.5f, 1.02f, 0.04f), Quaternion.identity, new Vector3(0.17f, 0.2f, 0.17f) * shoulder), Color.white);
                flesh.Append(PM.Blob(seed + sx * 1.5f, hide * 0.92f, hideDark, 0.12f), Matrix4x4.TRS(new Vector3(sx * 0.6f, 0.72f, 0.08f), Quaternion.Euler(0f, 0f, sx * 10f), new Vector3(0.13f, 0.2f, 0.13f)), Color.white);
                flesh.Append(PM.Blob(seed + sx * 2f, hide, hideDark, 0.28f, 1), Matrix4x4.TRS(new Vector3(sx * 0.66f, 0.42f, 0.12f), Quaternion.identity, Vector3.one * 0.17f), Color.white);
                flesh.Append(PM.Blob(seed + sx * 4f, hide * 0.8f, hideDark, 0.15f, 1), Matrix4x4.TRS(new Vector3(sx * 0.22f, 0.1f, 0.08f), Quaternion.identity, new Vector3(0.2f, 0.14f, 0.26f)), Color.white);
            }
            for (int i = 0; i < 5; i++)
            {
                float t = i / 4f;
                var at = new Vector3(0f, Mathf.Lerp(1.5f, 0.55f, t), Mathf.Lerp(-0.12f, -0.38f, Mathf.Sin(t * Mathf.PI) * 0.6f + t * 0.4f));
                flesh.Append(PM.Spike(0.08f, Mathf.Lerp(0.3f, 0.18f, t), coral * 0.8f, Color.Lerp(coral, Color.white, 0.4f)),
                    Matrix4x4.TRS(at, Quaternion.Euler(-70f + t * 30f, 0f, 0f), Vector3.one), Color.white);
            }
            if (shield)
            {
                // Two stubby horns: a readable silhouette difference from the plain husk.
                foreach (float sx in new[] { -1f, 1f })
                    flesh.Append(PM.Spike(0.07f, 0.26f, hideDark, coral), Matrix4x4.TRS(new Vector3(sx * 0.2f, 1.62f, 0.05f), Quaternion.Euler(-10f, 0f, -sx * 30f), Vector3.one), Color.white);
            }
            flesh.Append(PM.Blob(seed + 8f, hide * 0.85f, hideDark, 0.1f), Matrix4x4.TRS(new Vector3(0f, 1.5f, 0.42f), Quaternion.Euler(-12f, 0f, 0f), new Vector3(0.34f, 0.07f, 0.12f)), Color.white);
            var fleshMesh = SaveMesh(flesh.ToMesh(shield ? "ShieldHusk" : "Husk"), shield ? "ShieldHusk" : "Husk");
            MeshObj("Torso", body, fleshMesh, m.Creature, Vector3.zero, Quaternion.identity, Vector3.one, isStatic: false);
            foreach (float sx in new[] { -1f, 1f })
            {
                Prim(PrimitiveType.Sphere, sx < 0 ? "EyeL" : "EyeR", body, new Vector3(sx * 0.15f, 1.41f, 0.48f), new Vector3(0.2f, 0.13f, 0.08f), m.Eye)
                    .localRotation = Quaternion.Euler(0f, 0f, sx * 22f);
                Prim(PrimitiveType.Sphere, "Glint", body, new Vector3(sx * 0.14f, 1.405f, 0.52f), Vector3.one * 0.05f, m.Glow);
            }
            Prim(PrimitiveType.Sphere, "Mouth", body, new Vector3(0f, 1.24f, 0.47f), new Vector3(0.24f, 0.05f, 0.06f), m.Eye);
            // Driftwood club in the right hand.
            var club = new B();
            club.Append(PM.Trunk(0.95f, 0.06f, 0.13f, 0.08f, seed + 9f, new Color(0.42f, 0.3f, 0.22f), new Color(0.58f, 0.45f, 0.33f), 7, 4), Matrix4x4.identity, Color.white);
            for (int i = 0; i < 3; i++)
                club.Append(PM.Blob(seed + i, new Color(0.55f, 0.42f, 0.3f), new Color(0.38f, 0.27f, 0.2f), 0.3f, 1),
                    Matrix4x4.TRS(new Vector3(Mathf.Cos(i * 2.1f) * 0.1f, 0.8f + i * 0.06f, Mathf.Sin(i * 2.1f) * 0.1f), Quaternion.identity, Vector3.one * 0.08f), Color.white);
            MeshObj("Club", body, SaveMesh(club.ToMesh("Club"), "Club"), m.Creature, new Vector3(0.66f, 0.38f, 0.14f), Quaternion.Euler(70f, 0f, 0f), Vector3.one, isStatic: false);

            Transform shieldT = null;
            if (shield)
            {
                // A driftwood shield on the left arm: three lashed planks, two battens and a shell boss.
                var sb = new B();
                var plank = new Color(0.72f, 0.6f, 0.46f); var plankDark = new Color(0.48f, 0.38f, 0.3f);
                for (int i = 0; i < 3; i++)
                {
                    float x = (i - 1) * 0.24f;
                    float h = i == 1 ? 0.95f : 0.82f;
                    Color c = plank * (0.92f + 0.08f * i); c.a = 1f;
                    sb.Append(PM.Box(new Vector3(0.23f, h, 0.07f), c, plankDark), Matrix4x4.TRS(new Vector3(x, 0f, 0f), Quaternion.Euler(0f, 0f, (i - 1) * 2.5f), Vector3.one), Color.white);
                }
                var lash = new Color(0.55f, 0.75f, 0.72f);
                foreach (float y in new[] { -0.25f, 0.25f })
                    sb.Append(PM.Box(new Vector3(0.78f, 0.08f, 0.05f), lash, lash * 0.7f), Matrix4x4.Translate(new Vector3(0f, y, 0.05f)), Color.white);
                sb.Append(PM.Blob(seed + 21f, new Color(0.98f, 0.86f, 0.78f), new Color(0.85f, 0.55f, 0.5f), 0.15f, 1),
                    Matrix4x4.TRS(new Vector3(0f, 0f, 0.09f), Quaternion.identity, new Vector3(0.14f, 0.14f, 0.08f)), Color.white);
                shieldT = MeshObj("Shield", body, SaveMesh(sb.ToMesh("HuskShield"), "HuskShield"), m.Creature,
                    new Vector3(-0.42f, 0.82f, 0.5f), Quaternion.Euler(0f, -12f, 0f), Vector3.one, isStatic: false);
            }

            var husk = go.AddComponent<SilentHusk>();
            husk.bodyRenderers = body.GetComponentsInChildren<Renderer>();
            husk.body = body;
            if (shield)
            {
                husk.shielded = true;
                husk.shield = shieldT;
                husk.hitPoints = 6;
                husk.attackChance = 0.45f;
            }
            go.AddComponent<LockOnTarget>().markerHeight = 2.1f;
            return husk;
        }
    }
}

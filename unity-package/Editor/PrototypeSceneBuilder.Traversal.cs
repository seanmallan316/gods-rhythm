using System.Collections.Generic;
using GodsRhythm.Game;
using UnityEngine;
using B = GodsRhythm.EditorTools.ProceduralMeshes.Builder;
using PM = GodsRhythm.EditorTools.ProceduralMeshes;

namespace GodsRhythm.EditorTools
{
    // Traversal module: a lookout tower with a ladder near the village (reward on top), and a low
    // crawl gap through a rock by the ledge course. Both pick the first free, fairly flat spot from a
    // short list of candidates, clear the trees and boulders already scattered there, and reserve it.
    public static partial class PrototypeSceneBuilder
    {
        private const float TraversalTowerHeight = 6f;    // platform floor above the highest ground under it
        private const float TraversalTowerHalf = 1.7f;    // half the platform's width
        private const float TraversalPostInset = 1.55f;   // corner posts, from the centre
        private const float TraversalCrawlClearance = 0.85f;

        static partial void BuildTraversal(IslandGenerator gen, Transform island, Mats m)
        {
            var root = new GameObject("Traversal").transform;
            TraversalBuildTower(gen, island, m, root);
            TraversalBuildCrawlGap(gen, island, m, root);
        }

        // ---------------------------------------------------------------- lookout tower

        private static void TraversalBuildTower(IslandGenerator gen, Transform island, Mats m, Transform parent)
        {
            // Around the village edge: west between the huts and the singing stone first, then the other edges.
            Vector2[] candidates =
            {
                new Vector2(-17f, -21f), new Vector2(16f, -29f), new Vector2(-18.5f, -32f),
                new Vector2(12f, -38.5f), new Vector2(-6f, -41.5f), new Vector2(-21f, -15f),
            };
            TraversalFindSite(gen, island, candidates, 4.2f, 1.6f, 3.2f, out Vector3 site);

            // The ladder faces the village square, so it is the first thing you see.
            Vector3 square = Ground(gen, island, new Vector3(-1f, 0f, -28f));
            Vector3 away = site - square; away.y = 0f;
            if (away.sqrMagnitude < 0.01f) away = Vector3.forward;
            Quaternion rot = Quaternion.LookRotation(away.normalized, Vector3.up);

            // Ground under the footprint (corner posts and the ladder foot).
            float hi = float.MinValue, lo = float.MaxValue;
            var cornerGround = new float[4];
            for (int i = 0; i < 4; i++)
            {
                float sx = (i & 1) == 0 ? -1f : 1f, sz = (i & 2) == 0 ? -1f : 1f;
                cornerGround[i] = TraversalHeight(gen, island, site + rot * new Vector3(sx * TraversalPostInset, 0f, sz * TraversalPostInset));
                hi = Mathf.Max(hi, cornerGround[i]); lo = Mathf.Min(lo, cornerGround[i]);
            }
            Vector3 ladderFootXZ = site + rot * new Vector3(0f, 0f, -TraversalTowerHalf);
            float ladderGround = TraversalHeight(gen, island, ladderFootXZ);
            float centreGround = TraversalHeight(gen, island, site);
            hi = Mathf.Max(hi, Mathf.Max(ladderGround, centreGround));
            lo = Mathf.Min(lo, Mathf.Min(ladderGround, centreGround));

            TraversalClearNature(site, 4.8f);
            Reserve(site, 4.2f);
            Reserve(site + rot * new Vector3(0f, 0f, -3f), 1.8f);

            var tower = new GameObject("Lookout Tower").transform;
            tower.SetParent(parent, false);
            tower.position = new Vector3(site.x, hi, site.z);
            tower.rotation = rot;
            float top = TraversalTowerHeight; // local y of the platform floor
            float roofBase = top + 2.3f;

            // Corner posts: from below the ground up to the roof, with colliders.
            for (int i = 0; i < 4; i++)
            {
                float sx = (i & 1) == 0 ? -1f : 1f, sz = (i & 2) == 0 ? -1f : 1f;
                float y0 = cornerGround[i] - hi - 0.3f;
                float len = roofBase - y0;
                Prim(PrimitiveType.Cylinder, "Post", tower, new Vector3(sx * TraversalPostInset, y0 + len * 0.5f, sz * TraversalPostInset),
                    new Vector3(0.24f, len * 0.5f, 0.24f), m.WoodDark, collider: true);
                // A flat stone footing so the post reads as set into the ground.
                Prim(PrimitiveType.Cylinder, "Footing", tower, new Vector3(sx * TraversalPostInset, cornerGround[i] - hi + 0.05f, sz * TraversalPostInset),
                    new Vector3(0.5f, 0.1f, 0.5f), m.Stone);
            }

            // Platform deck with beams under it.
            Prim(PrimitiveType.Cube, "Platform", tower, new Vector3(0f, top - 0.1f, 0f),
                new Vector3(TraversalTowerHalf * 2f, 0.2f, TraversalTowerHalf * 2f), m.Wood, collider: true);
            for (int s = -1; s <= 1; s += 2)
            {
                Prim(PrimitiveType.Cube, "Beam", tower, new Vector3(0f, top - 0.28f, s * TraversalPostInset), new Vector3(3.5f, 0.16f, 0.16f), m.WoodDark);
                Prim(PrimitiveType.Cube, "Beam", tower, new Vector3(s * TraversalPostInset, top - 0.28f, 0f), new Vector3(0.16f, 0.16f, 3.5f), m.WoodDark);
            }

            // A ring beam half way up and X braces above it (kept above head height so Asa can walk under).
            float ringY = top * 0.45f;
            for (int s = -1; s <= 1; s += 2)
            {
                Prim(PrimitiveType.Cube, "Ring Beam", tower, new Vector3(0f, ringY, s * TraversalPostInset), new Vector3(3.2f, 0.13f, 0.13f), m.WoodDark);
                Prim(PrimitiveType.Cube, "Ring Beam", tower, new Vector3(s * TraversalPostInset, ringY, 0f), new Vector3(0.13f, 0.13f, 3.2f), m.WoodDark);
            }
            for (int side = 0; side < 4; side++)
            {
                if (side == 0) continue; // the ladder side stays open
                Vector3 n = TraversalSideNormal(side);
                Vector3 tg = new Vector3(n.z, 0f, -n.x);
                Vector3 c = n * TraversalPostInset;
                TraversalBrace(tower, c - tg * TraversalPostInset + Vector3.up * ringY, c + tg * TraversalPostInset + Vector3.up * (top - 0.35f), m.Wood);
                TraversalBrace(tower, c + tg * TraversalPostInset + Vector3.up * ringY, c - tg * TraversalPostInset + Vector3.up * (top - 0.35f), m.Wood);
            }

            // Railing on all four edges with a gap where the ladder comes up (side 0 = local -Z).
            const float gap = 0.45f;
            for (int side = 0; side < 4; side++)
            {
                Vector3 n = TraversalSideNormal(side);
                Vector3 tg = new Vector3(n.z, 0f, -n.x);
                Vector3 edge = n * (TraversalTowerHalf - 0.04f);
                // Segments along the edge, as (from, to) in tangent units.
                var segs = side == 0
                    ? new[] { new Vector2(-TraversalTowerHalf, -gap), new Vector2(gap, TraversalTowerHalf) }
                    : new[] { new Vector2(-TraversalTowerHalf, TraversalTowerHalf) };
                foreach (var sg in segs)
                {
                    float len = sg.y - sg.x;
                    Vector3 mid = edge + tg * ((sg.x + sg.y) * 0.5f);
                    bool alongX = Mathf.Abs(tg.x) > 0.5f;
                    Vector3 railSize = alongX ? new Vector3(len, 0.08f, 0.08f) : new Vector3(0.08f, 0.08f, len);
                    Prim(PrimitiveType.Cube, "Rail", tower, mid + Vector3.up * (top + 0.95f), railSize, m.Wood);
                    Prim(PrimitiveType.Cube, "Rail", tower, mid + Vector3.up * (top + 0.5f), railSize * 0.9f + (alongX ? new Vector3(len * 0.1f, 0f, 0f) : new Vector3(0f, 0f, len * 0.1f)), m.Wood);
                    int balusters = Mathf.Max(1, Mathf.RoundToInt(len / 0.55f));
                    for (int b = 0; b <= balusters; b++)
                    {
                        Vector3 bp = edge + tg * Mathf.Lerp(sg.x, sg.y, b / (float)balusters);
                        Prim(PrimitiveType.Cube, "Baluster", tower, bp + Vector3.up * (top + 0.48f), new Vector3(0.07f, 0.96f, 0.07f), m.WoodDark);
                    }
                    // One invisible collider per segment, from the floor up, so Asa can't walk (or vault) over it.
                    var colGo = new GameObject("Railing Collider");
                    colGo.transform.SetParent(tower, false);
                    colGo.transform.localPosition = mid + Vector3.up * (top + 0.55f);
                    colGo.isStatic = true;
                    var bc = colGo.AddComponent<BoxCollider>();
                    bc.size = alongX ? new Vector3(len, 1.1f, 0.12f) : new Vector3(0.12f, 1.1f, len);
                }
            }

            // Pyramid roof on the corner posts (outer shell plus a mirrored inner shell so it shows from below).
            var roof = new B();
            var roofCol = new Color(0.86f, 0.40f, 0.28f); var roofTip = new Color(0.98f, 0.62f, 0.42f);
            var spike = PM.Spike(TraversalTowerHalf * 1.62f, 1.5f, roofCol * 0.85f, roofTip, 4);
            roof.Append(spike, Matrix4x4.TRS(Vector3.zero, Quaternion.Euler(0f, 45f, 0f), Vector3.one), Color.white);
            roof.Append(spike, Matrix4x4.TRS(Vector3.down * 0.06f, Quaternion.Euler(0f, 45f, 0f), new Vector3(1f, 1f, -1f)), new Color(0.7f, 0.6f, 0.55f));
            MeshObj("Roof", tower, SaveMesh(roof.ToMesh("LookoutRoof"), "LookoutRoof"), m.Roof, new Vector3(0f, roofBase, 0f), Quaternion.identity, Vector3.one);
            Prim(PrimitiveType.Cylinder, "Flag Pole", tower, new Vector3(0f, roofBase + 1.9f, 0f), new Vector3(0.05f, 0.55f, 0.05f), m.WoodDark);
            var flag = Prim(PrimitiveType.Cube, "Pennant", tower, new Vector3(0.28f, roofBase + 2.25f, 0f), new Vector3(0.5f, 0.26f, 0.02f), m.Scarf);
            flag.localRotation = Quaternion.Euler(0f, 0f, -6f);

            // The ladder: foot on the ground in front of the open side, climbing into the gap.
            var ladderGo = new GameObject("Ladder");
            ladderGo.transform.SetParent(tower, false);
            float footY = ladderGround - hi;
            ladderGo.transform.localPosition = new Vector3(0f, footY, -TraversalTowerHalf);
            ladderGo.transform.localRotation = Quaternion.identity;
            var ladder = ladderGo.AddComponent<Ladder>();
            ladder.height = top - footY;
            ladder.width = 0.62f;
            TraversalLadderMesh(ladderGo.transform, ladder.height, ladder.width, m);

            // The reward spot on the deck: a glowing marker that goes out once the reward pops.
            var spot = new GameObject("Lookout Reward").transform;
            spot.SetParent(tower, false);
            spot.localPosition = new Vector3(0.55f, top + 0.02f, 0.6f);
            Prim(PrimitiveType.Cylinder, "Glow Disc", spot, new Vector3(0f, 0.01f, 0f), new Vector3(0.6f, 0.01f, 0.6f), m.Glow);
            Prim(PrimitiveType.Sphere, "Glow Orb", spot, new Vector3(0f, 0.6f, 0f), Vector3.one * 0.18f, m.Glow);
            ladder.rewardSpot = spot;
            ladder.rewardKind = PickupKind.SongShard;
            ladder.rewardCount = 1;
            ladder.rewardMessage = "From up here, the whole island hums.";
        }

        /// <summary>Side normals in tower-local space; side 0 (-Z) is the ladder side.</summary>
        private static Vector3 TraversalSideNormal(int side)
        {
            switch (side)
            {
                case 0: return Vector3.back;
                case 1: return Vector3.right;
                case 2: return Vector3.forward;
                default: return Vector3.left;
            }
        }

        private static void TraversalBrace(Transform parent, Vector3 a, Vector3 b, Material mat)
        {
            Vector3 d = b - a;
            var t = Prim(PrimitiveType.Cube, "Brace", parent, (a + b) * 0.5f, new Vector3(0.1f, d.magnitude, 0.1f), mat);
            t.localRotation = Quaternion.FromToRotation(Vector3.up, d.normalized);
        }

        /// <summary>Two rails and rungs every 0.3 m as one mesh (ladder-local: rails at x = +-width/2, just outside z = 0).</summary>
        private static void TraversalLadderMesh(Transform ladder, float height, float width, Mats m)
        {
            var b = new B();
            var wood = new Color(0.74f, 0.52f, 0.32f); var woodDark = new Color(0.50f, 0.34f, 0.22f);
            float railH = height + 0.9f; // the rails stand up past the deck as handholds
            for (int s = -1; s <= 1; s += 2)
                b.Append(PM.Box(new Vector3(0.07f, railH, 0.08f), wood, woodDark),
                    Matrix4x4.Translate(new Vector3(s * width * 0.5f, railH * 0.5f, -0.06f)), Color.white);
            for (float y = 0.3f; y < height + 0.05f; y += 0.3f)
                b.Append(PM.Box(new Vector3(width, 0.05f, 0.06f), wood * 1.05f, woodDark),
                    Matrix4x4.Translate(new Vector3(0f, y, -0.06f)), Color.white);
            MeshObj("Ladder Mesh", ladder, SaveMesh(b.ToMesh("Ladder"), "Ladder"), m.Roof, Vector3.zero, Quaternion.identity, Vector3.one);
        }

        // ---------------------------------------------------------------- crawl gap

        private static void TraversalBuildCrawlGap(IslandGenerator gen, Transform island, Mats m, Transform parent)
        {
            // Beside the ledge course (it is the climbing playground), then a couple of fallbacks.
            Vector2[] candidates =
            {
                new Vector2(20.5f, -25.5f), new Vector2(20.5f, -14.5f), new Vector2(31.5f, -23f),
                new Vector2(9f, -15f), new Vector2(-20f, -8f),
            };
            TraversalFindSite(gen, island, candidates, 3f, 0.8f, 2.2f, out Vector3 site);

            // The gap runs toward the ledge course, so you can crawl through on the way there.
            Vector3 course = Ground(gen, island, new Vector3(20.4f, 0f, -20f));
            Vector3 axis = course - site; axis.y = 0f;
            if (axis.sqrMagnitude < 0.01f) axis = Vector3.right;
            Quaternion rot = Quaternion.LookRotation(axis.normalized, Vector3.up);

            const float len = 3f, inner = 1f, outer = 3.6f, rockTop = 1.9f;
            float floorHi = float.MinValue, lo = float.MaxValue;
            for (int iz = -1; iz <= 1; iz++)
            {
                float z = iz * len * 0.5f;
                floorHi = Mathf.Max(floorHi, TraversalHeight(gen, island, site + rot * new Vector3(0f, 0f, z)));
                for (int ix = -1; ix <= 1; ix += 2)
                    lo = Mathf.Min(lo, TraversalHeight(gen, island, site + rot * new Vector3(ix * outer * 0.5f, 0f, z)));
            }
            lo = Mathf.Min(lo, floorHi);

            TraversalClearNature(site, 3.8f);
            Reserve(site, 3.2f);

            var rock = new GameObject("Crawl Rock").transform;
            rock.SetParent(parent, false);
            rock.position = new Vector3(site.x, floorHi, site.z);
            rock.rotation = rot;

            // Two stone walls and a roof slab with a 0.85 m gap under it (Asa is 1.25 m standing, 0.72 m crouched).
            float wallW = (outer - inner) * 0.5f;
            float yb = lo - floorHi - 0.4f;
            for (int s = -1; s <= 1; s += 2)
                Prim(PrimitiveType.Cube, "Crawl Wall", rock, new Vector3(s * (inner + wallW) * 0.5f, (yb + rockTop) * 0.5f, 0f),
                    new Vector3(wallW, rockTop - yb, len), m.Stone, collider: true);
            Prim(PrimitiveType.Cube, "Crawl Roof", rock, new Vector3(0f, (TraversalCrawlClearance + rockTop) * 0.5f, 0f),
                new Vector3(inner + 0.04f, rockTop - TraversalCrawlClearance, len), m.Stone, collider: true);

            // Weathering: moss over the top edges, a few stones at the foot of the sides (none in the gap).
            var dress = new B();
            for (int e = 0; e < 10; e++)
            {
                float fz = Mathf.Lerp(-len * 0.5f + 0.2f, len * 0.5f - 0.2f, (e % 5) / 4f);
                float fx = (e < 5 ? -1f : 1f) * RRange(0.6f, outer * 0.5f - 0.1f);
                dress.Append(PM.Blob(e * 3.3f, new Color(0.44f, 0.7f, 0.28f), new Color(0.18f, 0.4f, 0.24f), 0.3f, 1),
                    Matrix4x4.TRS(new Vector3(fx, rockTop - 0.04f, fz), Quaternion.Euler(0f, e * 37f, 0f), new Vector3(0.36f, 0.12f, 0.32f)), Sway(0.05f));
            }
            for (int r = 0; r < 4; r++)
            {
                float sx = (r & 1) == 0 ? -1f : 1f;
                dress.Append(PM.Rock(r * 5.1f + 2f, new Color(0.8f, 0.77f, 0.74f), new Color(0.5f, 0.47f, 0.5f)),
                    Matrix4x4.TRS(new Vector3(sx * (outer * 0.5f + 0.15f), yb + 0.55f, (r < 2 ? -0.6f : 0.7f)), Quaternion.Euler(0f, r * 70f, 0f), Vector3.one * 0.3f), Color.white);
            }
            MeshObj("Weathering", rock, SaveMesh(dress.ToMesh("CrawlDress"), "CrawlDress"), m.Foliage, Vector3.zero, Quaternion.identity, Vector3.one);

            // Auto-crouch volume, a little longer than the roof at both ends.
            var volume = new GameObject("Crawl Space");
            volume.transform.SetParent(rock, false);
            volume.transform.localPosition = new Vector3(0f, 0.7f, 0f);
            var crawl = volume.AddComponent<CrawlSpace>();
            crawl.size = new Vector3(inner + 0.1f, 1.4f, len + 1.4f);

            // Reward at the far end (away from the course): pops when Asa reaches the middle of the gap.
            var spot = new GameObject("Crawl Reward").transform;
            spot.SetParent(rock, false);
            spot.localPosition = new Vector3(0f, TraversalHeight(gen, island, site + rot * new Vector3(0f, 0f, -len * 0.5f - 0.8f)) - floorHi + 0.02f, -len * 0.5f - 0.8f);
            Prim(PrimitiveType.Cylinder, "Glow Disc", spot, new Vector3(0f, 0.01f, 0f), new Vector3(0.45f, 0.01f, 0.45f), m.Glow);
            crawl.rewardSpot = spot;
            crawl.rewardKind = PickupKind.SongShard;
            crawl.rewardCount = 1;

            Label(rock, "crawl gap\n(crouch)", rock.position + Vector3.up * (rockTop + 0.9f), m);
        }

        // ---------------------------------------------------------------- helpers

        /// <summary>Island ground height under a world point.</summary>
        private static float TraversalHeight(IslandGenerator gen, Transform island, Vector3 world)
        {
            Vector3 l = island.InverseTransformPoint(world);
            return island.TransformPoint(new Vector3(l.x, gen.HeightAt(l.x, l.z), l.z)).y;
        }

        /// <summary>
        /// First candidate (or a point on a small ring around it) that is above the beach, clear of reserved
        /// places by <paramref name="radius"/>, off the paths, and flat enough (rise across the footprint at most
        /// <paramref name="maxRise"/>). Falls back to the first candidate if none fits.
        /// </summary>
        private static bool TraversalFindSite(IslandGenerator gen, Transform island, Vector2[] candidates, float radius,
                                              float maxRise, float minPathDist, out Vector3 site)
        {
            foreach (var c in candidates)
            {
                for (int k = 0; k < 9; k++)
                {
                    Vector2 q = k == 0 ? c : c + new Vector2(Mathf.Cos(k * Mathf.PI * 0.25f), Mathf.Sin(k * Mathf.PI * 0.25f)) * 2.5f;
                    float h = gen.HeightAt(q.x, q.y);
                    if (h < gen.beachHeight + 0.4f) continue;
                    if (gen.PathDistance(q) < minPathDist) continue;
                    Vector3 p = Ground(gen, island, new Vector3(q.x, 0f, q.y));
                    if (IsReserved(p, radius)) continue;
                    float lo = float.MaxValue, hi = float.MinValue;
                    float e = radius * 0.6f;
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
            }
            Debug.LogWarning("[God's Rhythm] Traversal: no free flat spot among the candidates; building at the first one.");
            site = Ground(gen, island, new Vector3(candidates[0].x, 0f, candidates[0].y));
            return false;
        }

        /// <summary>Removes scattered trees and boulders (built before the modules run) from a new place.</summary>
        private static void TraversalClearNature(Vector3 centre, float radius)
        {
            var nature = GameObject.Find("Nature");
            if (nature == null) return;
            var doomed = new List<GameObject>();
            foreach (Transform ch in nature.transform)
            {
                string n = ch.name;
                if (n != "Tree" && n != "Pine" && n != "Palm" && n != "Boulder") continue;
                Vector3 d = ch.position - centre; d.y = 0f;
                if (d.magnitude < radius) doomed.Add(ch.gameObject);
            }
            foreach (var g in doomed) Object.DestroyImmediate(g);
        }
    }
}

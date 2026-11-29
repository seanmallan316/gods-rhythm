using System.Collections.Generic;
using GodsRhythm.Core.Music;
using GodsRhythm.Game;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using B = GodsRhythm.EditorTools.ProceduralMeshes.Builder;
using PM = GodsRhythm.EditorTools.ProceduralMeshes;

namespace GodsRhythm.EditorTools
{
    /// <summary>
    /// The wilderness of the enlarged home island (everything beyond the old 55 m island):
    ///  - ShapeWilds (before the island mesh is generated) plans the wild places and hands the generator its woods,
    ///    painted ground (heather, bare earth, flowery meadows), levelled plateaus, a sunken amphitheatre floor, the
    ///    stream bed and pool, and the worn earth tracks (IslandGenerator.wild*), so terrain colour and shape match.
    ///  - BuildWilds (before the grass bake, so the grass keeps off its colliders) builds four places:
    ///      North Woods: tall old forest of broadleaves and pines, big old oaks, ferns, mushrooms, fallen logs, a stream
    ///        from the highland falls with fireflies over it, a loop trail.
    ///      East Ridge: a levelled grassy top with a ring of spiral-carved standing stones round a chest, wind-bent trees,
    ///        a lookout.
    ///      West Highlands: heather and boulders, a cliff waterfall into a pool; on the coast sea cliffs and a walk-in sea
    ///        cave with a Piece of Heart in a pot at the back.
    ///      Singers' Ruins: a sunken amphitheatre round a humming spiral stone, arches, broken walls, vines, and silent husks
    ///        guarding a chest (a HuskCamp: freeing them lights the brazier).
    ///    plus the scatter of the whole outer land (trees, palms, rocks, bushes, undergrowth, flowers, tufts), life
    ///    (fireflies, butterflies, birds, stream sounds), signposts at the forks and the map marks (Wilds/Map Marks).
    /// Static detail is merged per material per cell (60 m for trees and stone, 30 m for small detail, which has no
    /// shadows and a CullOverride); colliders only on trunks, logs, boulders, stones and walls. Own random streams.
    /// </summary>
    public static partial class PrototypeSceneBuilder
    {
        // ---- Targets (home-island local XZ); each place is fitted to the ground near its target.
        private static readonly Vector2 WildsWoodsTarget = new Vector2(0f, 95f);
        private static readonly Vector2 WildsRidgeTarget = new Vector2(90f, 45f);
        private static readonly Vector2 WildsCaveTarget = new Vector2(-105f, 15f);
        private static readonly Vector2 WildsFallsTarget = new Vector2(-34f, 112f);
        private static readonly Vector2 WildsRuinsTarget = new Vector2(-72f, -55f);
        // The village square the Landform cliffs curve round (kept clear: those cliffs are built later).
        private static readonly Vector2 WildsVillageCliffs = new Vector2(-2f, -30f);
        // Where the west track turns down towards the sea cave.
        private static readonly Vector2 WildsWestJoin = new Vector2(-80f, 34f);

        private const float WildsCaveLength = 15f, WildsCaveHalfWidth = 2.3f, WildsCaveHeight = 3.3f;
        private const float WildsBigCell = 60f, WildsSmallCell = 30f;
        private const int WildsTreeTarget = 540, WildsPalmMax = 26, WildsRockTarget = 130, WildsBushTarget = 170;
        private const int WildsFernTarget = 260, WildsMushroomTarget = 80, WildsHeatherTarget = 300, WildsFlowerClusters = 420;

        private sealed class WildsPlan
        {
            public Vector2 Woods, Ridge, Ruins, CaveMouth, CaveIn, CaveTan, Pool, FallsDown, FallsCol;
            public Vector2 RidgeEntryDir, RuinsEntryDir;
            public float RidgeY, RuinsFloorY;
            public bool HasFalls, StreamPond;
            public readonly List<Vector2> Stream = new List<Vector2>();
            public readonly List<WildsCliffPlan> Cliffs = new List<WildsCliffPlan>();
            public readonly List<WildsSignPlan> Signs = new List<WildsSignPlan>();
        }

        private struct WildsCliffPlan
        {
            public Vector2 At, Facing;
            public float Ra, Rf, H;
        }

        private struct WildsSignPlan
        {
            public Vector2 At, Along;
            public string Text, Message, Name;
        }

        private static WildsPlan _wilds;

        // =====================================================================
        // Planning (before the island mesh is generated)
        // =====================================================================

        static partial void ShapeWilds(IslandGenerator gen)
        {
            _wilds = null;
            if (gen == null || gen.coreRadius <= 0f) return;
            // Deterministic: no random numbers here (the main stream must not shift for everything built after).
            var plan = new WildsPlan();
            gen.wildTerraceFar = 0.1f; // far out the terrace rings would read as contour lines: nearly smooth slopes
            gen.wildWoods = new Vector4[0];
            gen.wildPaint = new Vector4[0];
            gen.wildLevels = new Vector4[0];
            gen.wildDigs = new Vector4[0];
            gen.wildTracks = new Vector2[0];
            var levels = new List<Vector4>();
            var digs = new List<Vector4>();
            var paint = new List<Vector4>();
            Vector2 lc = gen.LandCentreLocal;

            // ---- North Woods
            plan.Woods = WildsWoodsTarget;

            // ---- East Ridge: the highest fairly even ground near the target, levelled into a small plateau.
            plan.Ridge = WildsBestSpot(gen, WildsRidgeTarget, 24f, 8f, 0.86f, true, 0f, 13f);
            plan.RidgeY = WildsMeanHeight(gen, plan.Ridge, 5f);
            levels.Add(new Vector4(plan.Ridge.x, plan.Ridge.y, 13f, plan.RidgeY));
            paint.Add(new Vector4(plan.Ridge.x, plan.Ridge.y, 30f, 2f));

            // ---- Ruins: even, inland ground well clear of the village cliffs, sunk into an amphitheatre floor.
            plan.Ruins = WildsBestSpot(gen, WildsRuinsTarget, 26f, 13f, 0.8f, false, 72f, 16f);
            float rim = 0.5f * (WildsMeanHeight(gen, plan.Ruins, 7f) + WildsMeanHeight(gen, plan.Ruins, 14f));
            plan.RuinsFloorY = Mathf.Max(rim - 1.5f, gen.beachHeight + 1.1f);
            levels.Add(new Vector4(plan.Ruins.x, plan.Ruins.y, 16f, plan.RuinsFloorY));
            paint.Add(new Vector4(plan.Ruins.x, plan.Ruins.y, 21f, 1f));

            // ---- Sea cave: where the coast meets the line from the land centre to the target (backed by rising ground).
            Vector2 toCave = (WildsCaveTarget - lc).normalized;
            Vector2 shore = lc + toCave * gen.LandRadius * 0.9f, inDir = -toCave;
            float bestScore = float.MaxValue;
            for (float off = -12f; off <= 12.01f; off += 2f)
            {
                Vector2 d = WildsRotate(toCave, off);
                float sr = -1f;
                for (float r = 40f; r < gen.LandRadius * 1.4f; r += 0.5f)
                    if (gen.HeightAt(lc.x + d.x * r, lc.y + d.y * r) < 0f) { sr = r; break; }
                if (sr < 0f) continue;
                Vector2 s = lc + d * sr;
                float back = gen.HeightAt(lc.x + d.x * (sr - 16f), lc.y + d.y * (sr - 16f));
                float score = Vector2.Distance(s, WildsCaveTarget) + (back < 2.2f ? 30f : 0f) + (back > 12f ? 20f : 0f);
                if (score < bestScore) { bestScore = score; shore = s; inDir = -d; }
            }
            plan.CaveIn = inDir;
            plan.CaveMouth = shore + inDir * 3f;
            Vector2 tan = new Vector2(-inDir.y, inDir.x);
            if (Vector2.Dot(WildsWestJoin - plan.CaveMouth, tan) > 0f) tan = -tan; // the track comes in on the -tan side
            plan.CaveTan = tan;
            Vector2 M = plan.CaveMouth;
            // Tall masses stepping along the coast on one side, a lower one on the track side, one the cave runs into.
            for (int k = 0; k < 3; k++)
                plan.Cliffs.Add(new WildsCliffPlan { At = M + inDir * (2.5f + k * 1.5f) + tan * (12f + k * 8.5f), Facing = -inDir, Ra = 5.6f - k * 0.4f, Rf = 4.6f, H = 13f - k * 2f });
            plan.Cliffs.Add(new WildsCliffPlan { At = M + inDir * 2.5f - tan * 12f, Facing = -inDir, Ra = 5.0f, Rf = 4.2f, H = 9f });
            plan.Cliffs.Add(new WildsCliffPlan { At = M + inDir * (WildsCaveLength + 8.5f), Facing = -inDir, Ra = 6.5f, Rf = 4.8f, H = 12f });
            paint.Add(new Vector4(M.x + inDir.x * 18f, M.y + inDir.y * 18f, 18f, 0f)); // heather on the cliff tops

            // ---- Highland falls: a moderately steep highland slope near the target, a pool on a levelled shelf at its foot.
            plan.HasFalls = false;
            float bestFalls = float.MaxValue;
            for (float dx = -14f; dx <= 14.01f; dx += 2f)
                for (float dz = -14f; dz <= 14.01f; dz += 2f)
                {
                    Vector2 q = WildsFallsTarget + new Vector2(dx, dz);
                    float h = gen.HeightAt(q.x, q.y);
                    if (h < 6f || h > 26f || !WildsOutsideCoreSquare(q, 7f)) continue;
                    Vector2 g = WildsGradient(gen, q, 1.5f);
                    float gm = g.magnitude;
                    if (gm < 0.12f) continue;
                    Vector2 down = -g / gm;
                    Vector2 col = q - down * 5.9f;
                    if (gen.PathDistance(q) < 8f || gen.PathDistance(col) < 10f) continue;
                    float score = Mathf.Abs(gm - 0.3f) * 10f + new Vector2(dx, dz).magnitude * 0.05f;
                    if (score < bestFalls)
                    {
                        bestFalls = score;
                        plan.Pool = q; plan.FallsDown = down; plan.FallsCol = col; plan.HasFalls = true;
                    }
                }
            if (plan.HasFalls)
            {
                float hp = gen.HeightAt(plan.Pool.x, plan.Pool.y);
                levels.Add(new Vector4(plan.Pool.x, plan.Pool.y, 7f, hp - 0.2f));
                WildsTraceStream(gen, plan, lc);
            }

            // ---- Woods (x, z, radius, density)
            var woods = new List<Vector4>
            {
                new Vector4(WildsWoodsTarget.x, WildsWoodsTarget.y, 46f, 1f), // the North Woods
                new Vector4(-60f, 124f, 30f, 0.8f),                           // highland pinewood
                new Vector4(42f, 122f, 22f, 0.65f),                           // north-east copse
                new Vector4(64f, 92f, 20f, 0.55f),
                new Vector4(-98f, 70f, 18f, 0.55f),                           // west copse
            };

            // ---- More painted ground: heather on the highland lobe, flowery meadows east and west.
            paint.Add(new Vector4(-56f, 104f, 30f, 0f));
            paint.Add(new Vector4(68f, 8f, 24f, 2f));
            paint.Add(new Vector4(-84f, -14f, 20f, 2f));

            // ---- Tracks (worn earth, separate from the generator's paths so no village module moves for them).
            var tracks = new List<Vector2>();
            // East: from the meadow path's end up onto the ridge, stopping at the stone ring.
            Vector2 eastStart = new Vector2(84f, 34f);
            plan.RidgeEntryDir = (eastStart - plan.Ridge).sqrMagnitude > 1f ? (eastStart - plan.Ridge).normalized : Vector2.left;
            Vector2 ridgeEntry = plan.Ridge + plan.RidgeEntryDir * 9.5f;
            if (Vector2.Distance(eastStart, plan.Ridge) > 12f)
            {
                Vector2 side = new Vector2(-plan.RidgeEntryDir.y, plan.RidgeEntryDir.x);
                WildsAddLine(tracks, eastStart, Vector2.Lerp(eastStart, ridgeEntry, 0.5f) + side * 3f, ridgeEntry);
            }
            // West: from the woods path round the highland's foot and down to the coast beside the sea cave.
            Vector2 caveApproach = M - tan * 24f + inDir * 16f, caveEnd = M - tan * 20f + inDir * 2f;
            WildsAddLine(tracks, new Vector2(-4f, 70f), new Vector2(-28f, 64f), new Vector2(-56f, 50f), WildsWestJoin, caveApproach, caveEnd);
            // From the husk meadow west of the village, joining the west track.
            WildsAddLine(tracks, new Vector2(-46f, 8f), new Vector2(-62f, 22f), WildsWestJoin);
            // South to the ruins.
            Vector2 ruinsVia = new Vector2(-70f, -5f);
            plan.RuinsEntryDir = (ruinsVia - plan.Ruins).sqrMagnitude > 1f ? (ruinsVia - plan.Ruins).normalized : Vector2.up;
            Vector2 ruinsEntry = plan.Ruins + plan.RuinsEntryDir * 17f;
            WildsAddLine(tracks, new Vector2(-62f, 22f), ruinsVia, ruinsEntry);
            // The highland path's end on to the falls.
            Vector2 fallsView = plan.Pool;
            if (plan.HasFalls)
            {
                Vector2 side = new Vector2(-plan.FallsDown.y, plan.FallsDown.x);
                Vector2 a = plan.Pool + side * 7f, b = plan.Pool - side * 7f;
                Vector2 hl = new Vector2(-46f, 102f);
                fallsView = Vector2.Distance(a, hl) < Vector2.Distance(b, hl) ? a : b;
                WildsAddLine(tracks, hl, fallsView);
            }
            // The old trail: a loop through the North Woods and over the stream.
            WildsAddLine(tracks, new Vector2(-4f, 70f), new Vector2(10f, 84f), new Vector2(20f, 100f), new Vector2(8f, 118f), new Vector2(-12f, 110f), new Vector2(-28f, 90f));
            gen.wildTracks = tracks.ToArray();

            // ---- Stream bed and pool (fords where a path or track crosses).
            if (plan.HasFalls)
            {
                digs.Add(new Vector4(plan.Pool.x, plan.Pool.y, 4.6f, 0.9f));
                foreach (var q in plan.Stream)
                {
                    bool ford = Mathf.Min(gen.PathDistance(q), gen.TrackDistance(q)) < 2f;
                    digs.Add(new Vector4(q.x, q.y, 2.4f, ford ? 0.22f : 0.42f));
                }
                if (plan.StreamPond && plan.Stream.Count > 0)
                {
                    Vector2 e = plan.Stream[plan.Stream.Count - 1];
                    digs.Add(new Vector4(e.x, e.y, 3.6f, 0.7f));
                }
            }

            gen.wildWoods = woods.ToArray();
            gen.wildPaint = paint.ToArray();
            gen.wildLevels = levels.ToArray();
            gen.wildDigs = digs.ToArray();

            // ---- Signposts at the forks (text and messages only: no voice).
            WildsAddSign(plan, new Vector2(-4f, 70f), new Vector2(-28f, 64f) - new Vector2(-4f, 70f), "WEST HIGHLANDS\nSEA CAVE",
                "The signpost reads: \"West: the Highlands and the Sea Cave.\"\nNorth, the path runs on into the North Woods.", "Signpost (west)");
            WildsAddSign(plan, new Vector2(-4f, 70f) + new Vector2(1.5f, 3f), new Vector2(10f, 84f) - new Vector2(-4f, 70f), "NORTH WOODS\nOLD TRAIL",
                "The signpost reads: \"The old trail: round the North Woods and over the stream.\"", "Signpost (woods trail)");
            WildsAddSign(plan, eastStart, ridgeEntry - eastStart, "EAST RIDGE\nOLD STONES",
                "The signpost reads: \"East Ridge. The old stones keep watch over the sea.\"", "Signpost (east ridge)");
            WildsAddSign(plan, Vector2.Lerp(new Vector2(-46f, 8f), new Vector2(-62f, 22f), 0.55f), new Vector2(-62f, 22f) - new Vector2(-46f, 8f),
                "SEA CAVE\nSINGERS' RUINS", "The signpost reads: \"West: the Sea Cave. South: the Ruins of the Old Singers.\"", "Signpost (west meadow)");
            WildsAddSign(plan, new Vector2(-62f, 22f), ruinsVia - new Vector2(-62f, 22f), "SINGERS' RUINS",
                "The signpost reads: \"South: the Ruins of the Old Singers.\"\nSomeone has scratched underneath: \"Mind the husks.\"", "Signpost (ruins)");
            if (plan.HasFalls)
                WildsAddSign(plan, new Vector2(-46f, 102f), fallsView - new Vector2(-46f, 102f), "HIGHLAND FALLS",
                    "The signpost reads: \"Highland Falls. The stream runs down through the woods to the sea.\"", "Signpost (falls)");
            WildsAddSign(plan, caveEnd, tan, "SEA CAVE",
                "The signpost reads: \"Sea Cave. Mind the tide.\"\nScratched underneath: \"Something glints in the dark.\"", "Signpost (sea cave)");
            WildsAddSign(plan, ruinsEntry, -plan.RuinsEntryDir, "RUINS OF THE\nOLD SINGERS",
                "The signpost reads: \"Here the old singers sang the island awake.\"\nThe stones still hum.", "Signpost (ruins gate)");

            // (Nothing is reserved yet: the old island's scatter runs before BuildWilds and must not shift.)
            _wilds = plan;
            Debug.Log($"[God's Rhythm] Wilds plan: woods {plan.Woods}, ridge {plan.Ridge} (y {plan.RidgeY:0.0}), sea cave {plan.CaveMouth}, " +
                      $"falls {(plan.HasFalls ? plan.Pool.ToString() : "none")} (stream {plan.Stream.Count} points{(plan.StreamPond ? ", ends in a pond" : ", reaches the sea")}), " +
                      $"ruins {plan.Ruins} (floor y {plan.RuinsFloorY:0.0}); {levels.Count} levels, {digs.Count} digs, {tracks.Count} track points.");
        }

        // Levelled / dug ground stays outside this square (local XZ half-size) plus the stamp's radius: the old island's
        // trees, rocks and ground cover are scattered inside it before the wilderness exists, and must not move.
        private const float WildsCoreSquare = 61.5f;

        private static bool WildsOutsideCoreSquare(Vector2 q, float radius) =>
            Mathf.Max(Mathf.Abs(q.x), Mathf.Abs(q.y)) >= WildsCoreSquare + radius;

        /// <summary>Best even, dry, inland spot near target (optionally the highest), local XZ; stampR keeps its levelling off the core.</summary>
        private static Vector2 WildsBestSpot(IslandGenerator gen, Vector2 target, float searchR, float footR, float maxCoast, bool high, float minFromVillage, float stampR)
        {
            Vector2 best = target;
            float bestScore = float.MaxValue;
            for (float r = 0f; r <= searchR + 0.01f; r += 3f)
            {
                int n = r < 0.01f ? 1 : Mathf.Max(8, Mathf.RoundToInt(r * 1.2f));
                for (int k = 0; k < n; k++)
                {
                    float a = k / (float)n * Mathf.PI * 2f + r * 0.37f;
                    Vector2 q = target + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r;
                    if (gen.CoastFraction(q.x, q.y) > maxCoast) continue;
                    if (minFromVillage > 0f && Vector2.Distance(q, WildsVillageCliffs) < minFromVillage) continue;
                    if (q.magnitude < gen.coreRadius + footR + 8f || !WildsOutsideCoreSquare(q, stampR)) continue;
                    float h = gen.HeightAt(q.x, q.y);
                    if (h < gen.beachHeight + 1.2f) continue;
                    float lo = h, hi = h;
                    for (int i = 0; i < 8; i++)
                    {
                        float b = i / 8f * Mathf.PI * 2f;
                        for (int ring = 1; ring <= 2; ring++)
                        {
                            float rr = footR * ring * 0.5f;
                            float s = gen.HeightAt(q.x + Mathf.Cos(b) * rr, q.y + Mathf.Sin(b) * rr);
                            lo = Mathf.Min(lo, s); hi = Mathf.Max(hi, s);
                        }
                    }
                    float score = (hi - lo) * 1.5f + r * 0.04f - (high ? h * 0.6f : 0f);
                    if (score < bestScore) { bestScore = score; best = q; }
                }
            }
            if (bestScore == float.MaxValue)
            {
                // Nothing fitted: keep the target, moved out past the core square so its levelling can't reach the core.
                Vector2 dir = target.sqrMagnitude > 1e-4f ? target.normalized : Vector2.up;
                for (int i = 0; i < 100 && !WildsOutsideCoreSquare(best, stampR); i++) best += dir * 2f;
            }
            return best;
        }

        private static float WildsMeanHeight(IslandGenerator gen, Vector2 c, float r)
        {
            float sum = gen.HeightAt(c.x, c.y);
            for (int i = 0; i < 8; i++)
            {
                float a = i / 8f * Mathf.PI * 2f;
                sum += gen.HeightAt(c.x + Mathf.Cos(a) * r, c.y + Mathf.Sin(a) * r);
            }
            return sum / 9f;
        }

        /// <summary>Uphill gradient (dh/dx, dh/dz) of the ground, local XZ.</summary>
        private static Vector2 WildsGradient(IslandGenerator gen, Vector2 q, float e)
        {
            float gx = (gen.HeightAt(q.x + e, q.y) - gen.HeightAt(q.x - e, q.y)) / (2f * e);
            float gz = (gen.HeightAt(q.x, q.y + e) - gen.HeightAt(q.x, q.y - e)) / (2f * e);
            return new Vector2(gx, gz);
        }

        private static Vector2 WildsRotate(Vector2 v, float degrees)
        {
            float a = degrees * Mathf.Deg2Rad, c = Mathf.Cos(a), s = Mathf.Sin(a);
            return new Vector2(v.x * c - v.y * s, v.x * s + v.y * c);
        }

        private static void WildsAddLine(List<Vector2> tracks, params Vector2[] pts)
        {
            if (pts == null || pts.Length < 2) return;
            if (tracks.Count > 0) tracks.Add(new Vector2(float.NaN, 0f));
            tracks.AddRange(pts);
        }

        private static void WildsAddSign(WildsPlan plan, Vector2 at, Vector2 along, string text, string message, string name)
        {
            plan.Signs.Add(new WildsSignPlan { At = at, Along = along, Text = text, Message = message, Name = name });
        }

        /// <summary>
        /// The stream from the falls pool: always downhill, leaning towards the north-north-east coast, never onto the
        /// old island. Ends at the sea, or in a pond where there is no lower way on.
        /// </summary>
        private static void WildsTraceStream(IslandGenerator gen, WildsPlan plan, Vector2 lc)
        {
            Vector2 goal = lc + new Vector2(0.3f, 1f).normalized * gen.LandRadius * 1.1f;
            Vector2 dir = plan.FallsDown;
            Vector2 q = plan.Pool + dir * 3.6f;
            float hPrev = gen.HeightAt(q.x, q.y);
            plan.Stream.Add(q);
            plan.StreamPond = true;
            for (int i = 0; i < 150; i++)
            {
                float bestScore = float.MaxValue;
                Vector2 bestDir = dir;
                for (int a = -4; a <= 4; a++)
                {
                    Vector2 d = WildsRotate(dir, a * 15f);
                    Vector2 nq = q + d * 2.4f;
                    float nh = gen.HeightAt(nq.x, nq.y);
                    if (nh > hPrev + 0.04f) continue;
                    if (nq.magnitude < 70f || !WildsOutsideCoreSquare(nq, 4f)) continue; // never onto the old island
                    if (Vector2.Distance(nq, plan.Pool) < 4.5f) continue;    // not back into the pool
                    float score = nh + Vector2.Distance(nq, goal) * 0.02f + Mathf.Abs(a) * 0.03f;
                    if (score < bestScore) { bestScore = score; bestDir = d; }
                }
                if (bestScore == float.MaxValue) break; // nowhere lower: it ends in a pond here
                dir = bestDir;
                q += dir * 2.4f;
                hPrev = gen.HeightAt(q.x, q.y);
                plan.Stream.Add(q);
                if (hPrev < 0.35f || gen.CoastFraction(q.x, q.y) > 0.95f) { plan.StreamPond = false; break; }
            }
        }

        // =====================================================================
        // Building (before the grass bake)
        // =====================================================================

        private sealed class WildsKit
        {
            public Material Rock, Cliff, Vines, Water, Foam, Glow, Firefly, SpiralGlow, Wood;
            public Mesh FireflyMesh;
        }

        private sealed class WildsCell
        {
            // Big cells: shadows on.
            public readonly B Trees = new B(), Thin = new B(), Rock = new B(), Stone = new B();
            // Small cells: no shadows, culled at a distance.
            public readonly B Detail = new B(), Ferns = new B(), Ground = new B(), Pebbles = new B(), Glow = new B();
        }

        private sealed class WildsCtx
        {
            public IslandGenerator Gen;
            public Transform Island, Root, Cols;
            public Mats M;
            public WildsKit K;
            public WildsPlan P;
            public InteractablesKit IKit;
            public readonly Dictionary<Vector2Int, WildsCell> Big = new Dictionary<Vector2Int, WildsCell>();
            public readonly Dictionary<Vector2Int, WildsCell> Small = new Dictionary<Vector2Int, WildsCell>();
            public readonly List<(Vector2 c, float r)> Keep = new List<(Vector2 c, float r)>();
            public readonly List<Vector3> Placed = new List<Vector3>();
            public readonly Collider[] Overlap = new Collider[16];
            public B[] Broad, Pines, Palms, Old, FernShapes;
            public float[] BroadH, PalmH, OldH;
            public int Trees, OldTrees, PalmCount, Logs, Rocks, Bushes, Ferns, Mushrooms, Heather, Flowers, Tufts;
            public int Stones, RuinBlocks, Cliffs, ColliderCount, Fireflies, Birds, Butterflies, Signs;

            public WildsCell BigAt(Vector3 p) => At(Big, p, WildsBigCell);
            public WildsCell SmallAt(Vector3 p) => At(Small, p, WildsSmallCell);

            private static WildsCell At(Dictionary<Vector2Int, WildsCell> d, Vector3 p, float size)
            {
                var key = new Vector2Int(Mathf.FloorToInt(p.x / size), Mathf.FloorToInt(p.z / size));
                if (!d.TryGetValue(key, out var c)) { c = new WildsCell(); d[key] = c; }
                return c;
            }
        }

        static partial void BuildWilds(IslandGenerator gen, Transform island, Mats m, GameObject systems)
        {
            if (gen == null || island == null || gen.coreRadius <= 0f || _wilds == null) return;
            // Own random streams (restored afterwards), so nothing built before or after this changes.
            var savedRng = _rng;
            var savedLand = _landRng;
            var savedEnemies = _enemiesRng;
            _rng = new System.Random(2626);
            _landRng = new System.Random(7717);
            _enemiesRng = new System.Random(9191);
            try { WildsBuild(gen, island, m, systems, _wilds); }
            finally
            {
                _rng = savedRng;
                _landRng = savedLand;
                _enemiesRng = savedEnemies;
                LandColumns.Clear(); // the Landform module keeps its own list of cliff masses
            }
        }

        private static void WildsBuild(IslandGenerator gen, Transform island, Mats m, GameObject systems, WildsPlan plan)
        {
            Physics.SyncTransforms();
            var x = new WildsCtx { Gen = gen, Island = island, M = m, P = plan };
            x.K = WildsMakeKit(m);
            x.IKit = InteractablesMakeKit(m, systems);
            x.Root = new GameObject("Wilds").transform;
            x.Root.gameObject.isStatic = true;
            x.Cols = WildsArea(x, "Wild Colliders");

            // ---- Keep-outs: Darach's glade (where he will settle), its neighbours, and the places built below.
            var natureGo = GameObject.Find("Nature");
            Transform nature = natureGo != null ? natureGo.transform : null;
            Vector3 glade = DarachFindSpot(gen, island, DarachGlade, 6.5f, 20f, nature);
            x.Keep.Add((new Vector2(glade.x, glade.z), 24f));
            x.Keep.Add((new Vector2(DarachGlade.x, DarachGlade.z), 14f));
            foreach (var k in DarachKeepAway) x.Keep.Add((new Vector2(k.x, k.z), k.w));
            x.Keep.Add((plan.Ridge, 15f));
            x.Keep.Add((plan.Ruins, 25f));
            for (float s = -2f; s <= WildsCaveLength + 4f; s += 3f) x.Keep.Add((plan.CaveMouth + plan.CaveIn * s, 6.5f));
            if (plan.HasFalls) { x.Keep.Add((plan.Pool, 6.5f)); x.Keep.Add((plan.FallsCol, 6.5f)); }

            // ---- Shared shapes (instances are merged).
            const int variants = 10;
            x.Broad = new B[variants]; x.BroadH = new float[variants];
            x.Pines = new B[variants];
            for (int i = 0; i < variants; i++) x.Broad[i] = BroadleafShape(out _, out x.BroadH[i], out _);
            for (int i = 0; i < variants; i++) x.Pines[i] = PineShape();
            x.Palms = new B[6]; x.PalmH = new float[6];
            for (int i = 0; i < x.Palms.Length; i++) x.Palms[i] = PalmShape(out x.PalmH[i], out _);
            x.Old = new B[4]; x.OldH = new float[4];
            for (int i = 0; i < x.Old.Length; i++) x.Old[i] = WildsOldTreeShape(out x.OldH[i]);
            x.FernShapes = new B[6];
            for (int i = 0; i < x.FernShapes.Length; i++) x.FernShapes[i] = WildsFernShape();

            // ---- The places
            WildsSeaCave(x);
            Physics.SyncTransforms();
            WildsFalls(x);
            WildsRidge(x);
            WildsRuins(x);
            Physics.SyncTransforms();

            // ---- The outer land's scatter, life, signs, map marks
            WildsScatter(x);
            WildsLife(x);
            WildsSigns(x);
            var marks = WildsArea(x, "Map Marks");
            WildsMark(x, marks, "North Woods", plan.Woods);
            WildsMark(x, marks, "East Ridge Stones", plan.Ridge);
            WildsMark(x, marks, "Sea Cave", plan.CaveMouth);
            if (plan.HasFalls) WildsMark(x, marks, "Highland Falls", plan.Pool);
            WildsMark(x, marks, "Singers' Ruins", plan.Ruins);

            // ---- Merged meshes
            var scatterRoot = WildsArea(x, "Wild Scatter");
            int renderers = 0, tris = 0;
            foreach (var kv in x.Big)
            {
                var c = kv.Value;
                renderers += WildsEmit(scatterRoot, "Wild Trees", c.Trees, m.Foliage, true, 0f, ref tris);
                renderers += WildsEmit(scatterRoot, "Wild Palms", c.Thin, m.FoliageThin, true, 0f, ref tris);
                renderers += WildsEmit(scatterRoot, "Wild Rocks", c.Rock, x.K.Rock, true, 0f, ref tris);
                renderers += WildsEmit(scatterRoot, "Wild Stonework", c.Stone, m.RockMat, true, 0f, ref tris);
            }
            int detailTris = 0;
            foreach (var kv in x.Small)
            {
                var c = kv.Value;
                renderers += WildsEmit(scatterRoot, "Wild Undergrowth", c.Detail, m.Foliage, false, 90f, ref detailTris);
                renderers += WildsEmit(scatterRoot, "Wild Ferns", c.Ferns, m.FoliageThin, false, 80f, ref detailTris);
                renderers += WildsEmit(scatterRoot, "Wild Flowers", c.Ground, m.Grass, false, 70f, ref detailTris);
                renderers += WildsEmit(scatterRoot, "Wild Pebbles", c.Pebbles, x.K.Rock, false, 80f, ref detailTris);
                renderers += WildsEmit(scatterRoot, "Wild Glow Caps", c.Glow, x.K.Glow, false, 80f, ref detailTris);
            }

            // ---- Keep later modules off the places.
            Reserve(WildsW(x, plan.Ridge), 15f);
            Reserve(WildsW(x, plan.Ruins), 22f);
            Reserve(WildsW(x, plan.CaveMouth + plan.CaveIn * 7f), 11f);
            if (plan.HasFalls) { Reserve(WildsW(x, plan.Pool), 6f); Reserve(WildsW(x, plan.FallsCol), 6f); }

            Debug.Log($"[God's Rhythm] Wilds: {x.Trees} trees ({x.OldTrees} old oaks, {x.PalmCount} palms), {x.Logs} fallen logs, {x.Rocks} rocks, " +
                      $"{x.Bushes} bushes, {x.Ferns} ferns, {x.Mushrooms} mushroom clusters, {x.Heather} heather clumps, {x.Flowers} flowers, {x.Tufts} tufts; " +
                      $"{x.Stones} standing stones, {x.RuinBlocks} ruin blocks, {x.Cliffs} cliff masses, stream {plan.Stream.Count * 2.4f:0} m; " +
                      $"{x.Fireflies} fireflies, {x.Butterflies} butterflies, {x.Birds} birds, {x.Signs} signposts; " +
                      $"{renderers} merged renderers ({tris} big triangles + {detailTris} small-detail triangles, no shadows), {x.ColliderCount} colliders.");
        }

        private static WildsKit WildsMakeKit(Mats m)
        {
            var k = new WildsKit();
            // The island's boulders wear the strata copy of the rock material (Scenery module), when it exists.
            k.Rock = AssetDatabase.LoadAssetAtPath<Material>(Root + "/Materials/RockStrata.mat");
            if (k.Rock == null) k.Rock = m.RockMat;
            k.Cliff = LandCliffMaterial(m);
            k.Vines = LandVineMaterial(m);
            k.Water = AssetDatabase.LoadAssetAtPath<Material>(Root + "/Materials/WaterfallWater.mat"); // the Life module's
            if (k.Water == null)
            {
                k.Water = Mats.Toon("WaterfallWater", Color.white, vertexColor: true, outline: false);
                Mats.SetColor(k.Water, "_ShadeColor", new Color(0.70f, 0.82f, 0.96f));
                Mats.SetFloat(k.Water, "_BandSoftness", 0.3f);
                Mats.SetFloat(k.Water, "_RimStrength", 0.45f);
                Mats.SetFloat(k.Water, "_AmbientStrength", 0.35f);
            }
            k.Foam = AssetDatabase.LoadAssetAtPath<Material>(Root + "/Materials/LifeFoam.mat"); // may be null: the waterfall copes
            k.Glow = CreatureGlowMaterial("Wilds Glow Cap", new Color(0.45f, 0.95f, 0.85f), 1.3f, 0.25f, 1.4f);
            k.Firefly = CreatureGlowMaterial("Wilds Firefly", new Color(0.8f, 1f, 0.45f), 1.2f, 0.3f, 2.5f);
            k.SpiralGlow = CreatureGlowMaterial("Wilds Spiral Glow", new Color(0.55f, 0.85f, 1f), 1.1f, 0.35f, 1.2f);
            k.Wood = Mats.Toon("WildsSignWood", Color.white, vertexColor: true);
            Mats.SetColor(k.Wood, "_ShadeColor", new Color(0.52f, 0.48f, 0.62f));
            Mats.SetFloat(k.Wood, "_OutlineWidth", 0.8f);
            Mats.Paint(k.Wood, 0.1f, 1.2f);
            var ball = new B();
            CreatureBall(ball, Vector3.zero, Vector3.one * 0.045f, Quaternion.identity, Color.white, Color.white, 8, 6, 1f);
            k.FireflyMesh = SaveMesh(ball.ToMesh("WildsFirefly"), "WildsFirefly");
            return k;
        }

        // ---------------------------------------------------------------- small helpers

        private static Transform WildsArea(WildsCtx x, string name)
        {
            var t = new GameObject(name).transform;
            t.SetParent(x.Root, false);
            t.gameObject.isStatic = true;
            return t;
        }

        /// <summary>World ground point under a local XZ point.</summary>
        private static Vector3 WildsG(WildsCtx x, Vector2 q) => Ground(x.Gen, x.Island, new Vector3(q.x, 0f, q.y));

        /// <summary>World point at a local XZ point (y = 0).</summary>
        private static Vector3 WildsW(WildsCtx x, Vector2 q) => x.Island.TransformPoint(new Vector3(q.x, 0f, q.y));

        private static void WildsMark(WildsCtx x, Transform parent, string name, Vector2 q)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = WildsG(x, q);
        }

        private static int WildsEmit(Transform parent, string name, B b, Material mat, bool shadows, float cull, ref int tris)
        {
            if (b.V.Count == 0 || mat == null) return 0;
            tris += b.T.Count / 3;
            var mesh = SaveMesh(b.ToMesh(name), name.Replace(" ", ""));
            var t = MeshObj(name, parent, mesh, mat, Vector3.zero, Quaternion.identity, Vector3.one);
            var r = t.GetComponent<MeshRenderer>();
            if (!shadows) r.shadowCastingMode = ShadowCastingMode.Off;
            if (cull > 0f) t.gameObject.AddComponent<CullOverride>().distance = cull;
            return 1;
        }

        private static void WildsBox(WildsCtx x, string name, Vector3 centre, Quaternion rot, Vector3 size)
        {
            var go = new GameObject(name);
            go.transform.SetParent(x.Cols, false);
            go.transform.SetPositionAndRotation(centre, rot);
            go.isStatic = true;
            go.AddComponent<BoxCollider>().size = size;
            x.ColliderCount++;
        }

        /// <summary>Keep-outs (local XZ): the village cliff crescent, Darach's glade and its neighbours, the built places.</summary>
        private static bool WildsKeepOut(WildsCtx x, Vector2 q, float margin)
        {
            Vector2 v = q - WildsVillageCliffs;
            float reach = 60f + margin;
            if (v.sqrMagnitude < reach * reach)
            {
                float ang = Mathf.Atan2(v.y, v.x) * Mathf.Rad2Deg;
                if (ang < 0f) ang += 360f;
                if (ang > 138f && ang < 278f) return true;
            }
            foreach (var (c, r) in x.Keep)
            {
                float rr = r + margin;
                if ((q - c).sqrMagnitude < rr * rr) return true;
            }
            return false;
        }

        private static float WildsStreamDist(WildsCtx x, Vector2 q)
        {
            var s = x.P.Stream;
            float best = float.PositiveInfinity;
            if (x.P.HasFalls && s.Count > 0) best = Vector2.Distance(q, x.P.Pool) - 3.5f;
            for (int i = 0; i + 1 < s.Count; i++)
            {
                Vector2 a = s[i], ab = s[i + 1] - a;
                float t = Mathf.Clamp01(Vector2.Dot(q - a, ab) / Mathf.Max(ab.sqrMagnitude, 1e-4f));
                best = Mathf.Min(best, Vector2.Distance(q, a + ab * t));
            }
            return best;
        }

        /// <summary>Anything solid already there (not the ground itself): cliffs, stones, walls, trunks, signs.</summary>
        private static bool WildsBlocked(WildsCtx x, Vector3 p, float radius)
        {
            int n = Physics.OverlapSphereNonAlloc(p + Vector3.up * (radius + 0.3f), radius, x.Overlap, ~(1 << 2), QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                var c = x.Overlap[i];
                if (c == null || IsIslandGround(c) || c is CharacterController) continue;
                return true;
            }
            return false;
        }

        private static bool WildsCrowded(List<Vector3> placed, Vector3 p, float spacing)
        {
            float s2 = spacing * spacing;
            foreach (var q in placed)
            {
                float dx = q.x - p.x, dz = q.z - p.z;
                if (dx * dx + dz * dz < s2) return true;
            }
            return false;
        }

        /// <summary>A random point of the outer land (beyond the old island), local, with its ground height.</summary>
        private static bool WildsSample(WildsCtx x, out Vector3 lp)
        {
            var gen = x.Gen;
            Vector2 lc = gen.LandCentreLocal;
            float a = R01() * Mathf.PI * 2f, r = Mathf.Sqrt(R01()) * gen.LandRadius * 1.2f;
            lp = new Vector3(lc.x + Mathf.Cos(a) * r, 0f, lc.y + Mathf.Sin(a) * r);
            lp.y = gen.HeightAt(lp.x, lp.z);
            return new Vector2(lp.x, lp.z).magnitude > gen.coreRadius * 0.96f && lp.y > -0.8f;
        }

        /// <summary>Open ground for a small thing: off paths, tracks, the stream and the places, nothing solid there.</summary>
        private static bool WildsFree(WildsCtx x, Vector3 lp, float pathMargin, float keepMargin, float blockRadius, out Vector3 world)
        {
            world = Vector3.zero;
            var q = new Vector2(lp.x, lp.z);
            if (WildsKeepOut(x, q, keepMargin)) return false;
            if (x.Gen.PathDistance(q) < pathMargin || x.Gen.TrackDistance(q) < pathMargin) return false;
            if (WildsStreamDist(x, q) < pathMargin * 0.8f) return false;
            world = x.Island.TransformPoint(lp);
            if (IsReserved(world, keepMargin)) return false;
            return blockRadius <= 0f || !WildsBlocked(x, world, blockRadius);
        }

        private static void WildsAudio(Transform parent, string name, Vector3 at, string clipName, float volume, float pitch, float maxDistance, bool lowPass)
        {
            var clip = Resources.Load<AudioClip>("GRAudio/" + clipName);
            if (clip == null) return;
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = at;
            var src = go.AddComponent<AudioSource>();
            src.clip = clip;
            src.loop = true;
            src.playOnAwake = true;
            src.volume = volume;
            src.pitch = pitch;
            src.spatialBlend = 1f;
            src.rolloffMode = AudioRolloffMode.Linear;
            src.minDistance = 1.5f;
            src.maxDistance = maxDistance;
            src.dopplerLevel = 0f;
            if (lowPass) go.AddComponent<AudioLowPassFilter>().cutoffFrequency = 700f;
        }

        /// <summary>A flat disc of water (fan), world space.</summary>
        private static B WildsWaterDisc(Vector3 centre, float radius, int sides, Color inner, Color outer)
        {
            var b = new B();
            int c = b.Add(centre, Vector3.up, inner);
            for (int i = 0; i < sides; i++)
            {
                float a = i / (float)sides * Mathf.PI * 2f;
                float r = radius * (0.92f + 0.08f * Mathf.Sin(a * 3f + radius));
                b.Add(centre + new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r), Vector3.up, outer);
            }
            // Rim angles run from +X towards +Z: (rim i, centre, rim i+1) faces up (as the cap of a standing stone).
            for (int i = 0; i < sides; i++) b.Tri(c + 1 + i, c, c + 1 + (i + 1) % sides);
            return b;
        }

        /// <summary>A vine hanging from top: pairs of small leaves down a gently waving line (vertex alpha = sway).</summary>
        private static void WildsVine(B b, Vector3 top, float length, Vector3 outward, float seed)
        {
            outward.y = 0f;
            outward = outward.sqrMagnitude > 1e-6f ? outward.normalized : Vector3.forward;
            Vector3 side = Vector3.Cross(Vector3.up, outward);
            int n = Mathf.Max(3, Mathf.RoundToInt(length / 0.16f));
            Color c0 = new Color(0.20f, 0.40f, 0.15f), c1 = new Color(0.40f, 0.60f, 0.24f);
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)(n - 1);
                Vector3 p = top + Vector3.down * (length * t) + outward * (0.06f * Mathf.Sin(t * 5f + seed)) + side * (0.08f * Mathf.Sin(t * 3f + seed * 2f));
                float sway = Mathf.Lerp(0.1f, 0.9f, t);
                Color cb = c0; cb.a = sway;
                Color ct = c1; ct.a = sway;
                Vector3 axis = (side * (i % 2 == 0 ? 1f : -1f) + outward * 0.6f + Vector3.down * 0.35f).normalized;
                LandLeafDiamond(b, p, axis, outward, 0.13f, 0.05f, cb, ct);
            }
        }

        // =====================================================================
        // Shapes
        // =====================================================================

        /// <summary>A big old oak (pivot at the trunk foot): thick flared trunk, heavy limbs, a broad layered crown.</summary>
        private static B WildsOldTreeShape(out float trunkH)
        {
            var tree = new B();
            float seed = RRange(0f, 100f);
            trunkH = RRange(3.4f, 4.4f);
            var barkLo = new Color(0.30f, 0.22f, 0.16f);
            var barkHi = new Color(0.44f, 0.33f, 0.23f);
            var still = new Color(1f, 1f, 1f, 0f);
            tree.Append(PM.Trunk(trunkH, 0.62f, 0.34f, RRange(0.2f, 0.5f), seed, barkLo, barkHi, 10, 6), Matrix4x4.identity, Color.white);
            // Root flares round the foot.
            for (int i = 0; i < 5; i++)
            {
                float a = i / 5f * Mathf.PI * 2f + R01();
                tree.Append(PM.Blob(seed + i, barkHi, barkLo, 0.2f, 1),
                    Matrix4x4.TRS(new Vector3(Mathf.Cos(a) * 0.55f, 0.12f, Mathf.Sin(a) * 0.55f), Quaternion.Euler(0f, -a * Mathf.Rad2Deg, 0f), new Vector3(0.45f, 0.28f, 0.22f)), still);
            }
            // Heavy limbs reaching out under the crown.
            int limbs = 3 + _rng.Next(2);
            for (int i = 0; i < limbs; i++)
            {
                float yaw = i / (float)limbs * 360f + RRange(-20f, 20f);
                Vector3 dir = Quaternion.Euler(0f, yaw, 0f) * (Quaternion.Euler(RRange(40f, 60f), 0f, 0f) * Vector3.up);
                tree.Append(PM.Trunk(RRange(1.6f, 2.4f), 0.22f, 0.1f, 0.15f, seed + i * 5f, barkLo, barkHi, 6, 3),
                    Matrix4x4.TRS(Vector3.up * (trunkH * RRange(0.62f, 0.85f)), Quaternion.FromToRotation(Vector3.up, dir), Vector3.one), Color.white);
            }
            // A broad, layered crown.
            var top = Jitter(new Color(0.36f, 0.62f, 0.22f), 0.25f);
            var bottom = Jitter(new Color(0.07f, 0.24f, 0.15f), 0.25f);
            int clumps = 6 + _rng.Next(3);
            for (int i = 0; i < clumps; i++)
            {
                float a = i / (float)clumps * Mathf.PI * 2f + R01();
                float rr = i == 0 ? 0f : RRange(1.4f, 2.4f);
                var c = new Vector3(Mathf.Cos(a) * rr, trunkH + 1.1f + RRange(-0.4f, 0.9f) + (i == 0 ? 1.0f : 0f), Mathf.Sin(a) * rr);
                float s = i == 0 ? RRange(2.0f, 2.4f) : RRange(1.3f, 1.8f);
                tree.Append(PM.Blob(seed + i * 7.1f, top, bottom), Matrix4x4.TRS(c, Quaternion.Euler(0f, R01() * 360f, 0f), Vector3.one * s), Sway(0.4f));
            }
            // Moss on the trunk.
            var moss = new Color(0.30f, 0.46f, 0.18f, 0f);
            for (int i = 0; i < 3; i++)
            {
                float a = R01() * Mathf.PI * 2f;
                tree.Append(PM.Blob(seed + 50f + i, moss, moss * 0.7f, 0.3f, 0),
                    Matrix4x4.TRS(new Vector3(Mathf.Cos(a) * 0.5f, RRange(0.3f, 1.6f), Mathf.Sin(a) * 0.5f), Quaternion.identity, new Vector3(0.22f, 0.3f, 0.22f)), still);
            }
            return tree;
        }

        /// <summary>A fern: arching fronds of paired leaflets (pivot at the crown, vertex alpha = sway).</summary>
        private static B WildsFernShape()
        {
            var b = new B();
            Color pBase = Jitter(new Color(0.16f, 0.40f, 0.14f), 0.15f), pTip = Jitter(new Color(0.38f, 0.62f, 0.22f), 0.15f);
            int fronds = 5 + _rng.Next(3);
            for (int k = 0; k < fronds; k++)
            {
                float yaw = k / (float)fronds * 360f + RRange(-15f, 15f);
                float L = RRange(0.55f, 0.95f), pitch = RRange(35f, 60f), droop = RRange(70f, 110f);
                const int segs = 7;
                var rot = Quaternion.Euler(0f, yaw, 0f);
                Vector3 side = rot * Vector3.right;
                Vector3 p = Vector3.zero;
                for (int i = 1; i <= segs; i++)
                {
                    float th = (pitch - droop * ((i - 0.5f) / segs)) * Mathf.Deg2Rad;
                    Vector3 step = new Vector3(0f, Mathf.Sin(th), Mathf.Cos(th)) * (L / segs);
                    p += step;
                    float t = i / (float)segs;
                    Vector3 T = rot * step.normalized;
                    float len = 0.04f + L * 0.2f * Mathf.Sin(Mathf.PI * Mathf.Lerp(0.15f, 1f, t)) * (1f - 0.4f * t);
                    Color cb = Color.Lerp(pBase, pTip, t * 0.6f); cb.a = Mathf.Lerp(0.05f, 0.6f, t);
                    Color ct = Color.Lerp(pBase, pTip, 0.4f + t * 0.6f); ct.a = Mathf.Min(1f, cb.a + 0.1f);
                    Vector3 at = rot * p;
                    for (int s = -1; s <= 1; s += 2)
                        LandLeafDiamond(b, at, side * (s * 0.85f) + T * 0.5f + Vector3.down * 0.15f, Vector3.up, len, len * 0.24f, cb, ct);
                }
            }
            return b;
        }

        /// <summary>A cluster of mushrooms at a ground point (world): stems and caps on the foliage mesh, or glowing caps.</summary>
        private static void WildsMushrooms(B body, B glowCaps, Vector3 at, bool glow, int count)
        {
            Color stem = new Color(0.90f, 0.86f, 0.74f), stemD = new Color(0.70f, 0.64f, 0.52f);
            Color[] caps = { new Color(0.80f, 0.22f, 0.16f), new Color(0.55f, 0.36f, 0.22f), new Color(0.82f, 0.58f, 0.26f) };
            Color cap = caps[_rng.Next(caps.Length)];
            Color under = new Color(0.86f, 0.80f, 0.66f);
            var still = new Color(1f, 1f, 1f, 0f);
            for (int i = 0; i < count; i++)
            {
                Vector3 p = at + new Vector3(RRange(-0.25f, 0.25f), 0f, RRange(-0.25f, 0.25f));
                float s = RRange(0.6f, 1.25f);
                float hgt = 0.16f * s;
                body.Append(PM.Trunk(hgt + 0.02f, 0.035f * s, 0.026f * s, 0.01f, RRange(0f, 50f), stemD, stem, 6, 1), Matrix4x4.Translate(p - Vector3.up * 0.02f), still);
                var capB = PM.Blob(RRange(0f, 60f), glow ? Color.white : cap, glow ? Color.white : under, 0.12f, 1);
                var mtx = Matrix4x4.TRS(p + Vector3.up * hgt, Quaternion.Euler(RRange(-10f, 10f), 0f, RRange(-10f, 10f)), new Vector3(0.11f, 0.06f, 0.11f) * s);
                if (glow) glowCaps.Append(capB, mtx, Color.white);
                else body.Append(capB, mtx, still);
            }
        }

        // ---------------------------------------------------------------- standing stones

        private static float WildsMenhirTaper(float t) => Mathf.Lerp(1f, 0.74f, t);

        /// <summary>The menhir's planar front face (+Z) at height y: carvings sit on it.</summary>
        private static float WildsMenhirFrontZ(float h, float d, float y) => d * WildsMenhirTaper(Mathf.Clamp01(y / Mathf.Max(h, 0.01f)));

        /// <summary>
        /// A rough standing stone (local; base at y = 0, buried by the caller), half-extents w (x) and d (z), tapering
        /// upwards, faceted, with a mossy foot and a planar front face (+Z) for carvings.
        /// </summary>
        private static B WildsMenhir(float h, float w, float d, Color light, Color dark)
        {
            var b = new B();
            const int R = 5;
            Vector2[] sec =
            {
                new Vector2(1f, 0.55f), new Vector2(0.62f, 1f), new Vector2(-0.62f, 1f), new Vector2(-1f, 0.55f),
                new Vector2(-1f, -0.55f), new Vector2(-0.62f, -1f), new Vector2(0.62f, -1f), new Vector2(1f, -0.55f),
            };
            int S = sec.Length;
            var P = new Vector3[R + 1, S];
            float seed = RRange(0f, 100f);
            float topY = 0f;
            for (int j = 0; j <= R; j++)
            {
                float t = j / (float)R;
                float tp = WildsMenhirTaper(t);
                for (int i = 0; i < S; i++)
                {
                    float jx = (Mathf.PerlinNoise(seed + i * 1.7f, t * 2.3f) - 0.5f) * 0.18f;
                    float jz = (Mathf.PerlinNoise(seed + 40f + i * 1.3f, t * 2.1f) - 0.5f) * 0.18f;
                    bool front = i == 1 || i == 2; // the front face stays planar
                    float y = h * t;
                    if (j == R) y += (Mathf.PerlinNoise(seed + 80f + i, 0.5f) - 0.5f) * w * 0.7f;
                    P[j, i] = new Vector3(sec[i].x * w * tp * (1f + jx), y, sec[i].y * d * tp * (front ? 1f : 1f + jz));
                    if (j == R) topY = Mathf.Max(topY, y);
                }
            }
            Color moss = new Color(0.33f, 0.43f, 0.22f);
            for (int j = 0; j < R; j++)
                for (int i = 0; i < S; i++)
                {
                    int i1 = (i + 1) % S;
                    float t = (j + 0.5f) / R;
                    Color col = Color.Lerp(dark, light, 0.35f + 0.55f * t) * (0.92f + 0.12f * Mathf.PerlinNoise(seed + i * 3.1f, j * 1.7f));
                    if (j == 0) col = Color.Lerp(col, moss, 0.45f);
                    col.a = 1f;
                    b.FlatTri(P[j, i], P[j + 1, i], P[j, i1], col, col, col);
                    b.FlatTri(P[j, i1], P[j + 1, i], P[j + 1, i1], col, col, col);
                }
            Vector3 cap = Vector3.zero;
            for (int i = 0; i < S; i++) cap += P[R, i];
            cap /= S;
            cap.y = topY + w * 0.12f;
            Color capCol = Color.Lerp(light, moss, 0.3f);
            capCol.a = 1f;
            for (int i = 0; i < S; i++) b.FlatTri(P[R, i], cap, P[R, (i + 1) % S], capCol, capCol, capCol);
            return b;
        }

        /// <summary>A carved spiral (a thin raised tube) on a menhir's front face, centred at (centre.x, centre.y), local.</summary>
        private static void WildsSpiral(B b, float h, float d, Vector2 centre, float radius, float turns, float tube, Color c, bool clockwise)
        {
            var pts = new List<Vector3>();
            int n = Mathf.Max(12, Mathf.RoundToInt(turns * 26f));
            for (int i = 0; i <= n; i++)
            {
                float t = i / (float)n;
                float ang = t * turns * Mathf.PI * 2f * (clockwise ? -1f : 1f);
                float r = Mathf.Lerp(radius * 0.08f, radius, t);
                float px = centre.x + Mathf.Cos(ang) * r, py = centre.y + Mathf.Sin(ang) * r;
                pts.Add(new Vector3(px, py, WildsMenhirFrontZ(h, d, py) + tube * 0.6f));
            }
            LandTube(b, pts, tube, tube, c, c, 0f, 0f, 4);
        }

        // =====================================================================
        // West Highlands: sea cliffs and the sea cave
        // =====================================================================

        private static void WildsSeaCave(WildsCtx x)
        {
            var gen = x.Gen;
            var island = x.Island;
            var P = x.P;
            var area = WildsArea(x, "West Highlands - Sea Cave");
            var islandCol = island.GetComponent<Collider>();
            var natureGo = GameObject.Find("Nature");
            Transform nature = natureGo != null ? natureGo.transform : null;

            // Cliffs first (the cave isn't there yet to block their footprint check).
            foreach (var cp in P.Cliffs)
            {
                var c = LandPlaceColumn(gen, island, islandCol, nature, area, x.K.Cliff, cp.At, new Vector3(cp.Facing.x, 0f, cp.Facing.y),
                    cp.Ra, cp.Rf, cp.H, cp.Rf * 0.08f, true, false, "Sea Cliff");
                if (c != null) { x.Cliffs++; x.ColliderCount++; }
            }

            // The cave: a rough rock tunnel running inland from the beach, its floor the ground itself.
            var caveB = WildsCaveMesh(gen, P.CaveMouth, P.CaveIn);
            var caveMesh = caveB.ToMesh("SeaCave");
            caveMesh.RecalculateNormals();
            caveMesh.RecalculateBounds();
            SaveMesh(caveMesh, "SeaCave");
            var cave = MeshObj("Sea Cave", area, caveMesh, x.K.Cliff, Vector3.zero, Quaternion.identity, Vector3.one);
            cave.gameObject.AddComponent<MeshCollider>().sharedMesh = caveMesh;
            x.ColliderCount++;

            Vector3 fwd = new Vector3(P.CaveIn.x, 0f, P.CaveIn.y).normalized;
            Vector3 right = Vector3.Cross(Vector3.up, fwd);
            Vector2 right2 = new Vector2(right.x, right.z);

            // ---- The Piece of Heart, in a pot at the back (house-loot logic: saved, counted with the others).
            Vector2 back2 = P.CaveMouth + P.CaveIn * (WildsCaveLength - 1.6f) + right2 * 0.9f;
            var br = InteractablesBreakable(area, BreakableKind.Pot, true, WildsG(x, back2), x.M, x.IKit);
            br.respawnSeconds = 0f;
            br.heartChance = 0f;
            br.shardChance = 0f;
            foreach (var r in br.GetComponentsInChildren<Renderer>(true)) r.shadowCastingMode = ShadowCastingMode.Off;
            var loot = br.gameObject.AddComponent<InteriorLoot>();
            loot.lootId = "wilds-sea-cave";
            loot.kind = InteriorLootKind.HeartPiece;
            loot.spot = InteriorLootSpot.Pot;
            loot.amount = 1;
            loot.pot = br;
            loot.item = IntHeartPieceModel(loot.transform, x.IKit);
            EditorUtility.SetDirty(loot);
            // Two ordinary pots nearer the mouth (a heart now and then).
            foreach (var (s, side) in new[] { (WildsCaveLength - 3.4f, -0.9f), (WildsCaveLength - 2.6f, 1.2f) })
            {
                var pot = InteractablesBreakable(area, BreakableKind.Pot, side > 0f, WildsG(x, P.CaveMouth + P.CaveIn * s + right2 * side), x.M, x.IKit);
                pot.heartChance = 0.5f;
                pot.shardChance = 0.25f;
                foreach (var r in pot.GetComponentsInChildren<Renderer>(true)) r.shadowCastingMode = ShadowCastingMode.Off;
            }

            // ---- Glowing crystals along the walls, and a soft sea-green light.
            var crystals = new B();
            for (int i = 0; i < 7; i++)
            {
                float s = Mathf.Lerp(4f, WildsCaveLength - 1f, i / 6f);
                float side = i % 2 == 0 ? 1f : -1f;
                Vector2 c2 = P.CaveMouth + P.CaveIn * s + right2 * side * (WildsCaveHalfWidth - 0.35f);
                Vector3 g = WildsG(x, c2);
                int n = 2 + _rng.Next(3);
                for (int k = 0; k < n; k++)
                {
                    var tilt = Quaternion.AngleAxis(RRange(10f, 35f) * -side, fwd) * Quaternion.Euler(RRange(-12f, 12f), RRange(0f, 360f), 0f);
                    crystals.Append(PM.Spike(RRange(0.07f, 0.13f), RRange(0.35f, 0.75f), Color.white, Color.white, 5),
                        Matrix4x4.TRS(g + fwd * RRange(-0.3f, 0.3f) - Vector3.up * 0.05f, tilt, Vector3.one), Color.white);
                }
            }
            var cr = MeshObj("Cave Crystals", area, SaveMesh(crystals.ToMesh("WildsCaveCrystals"), "WildsCaveCrystals"), x.K.Glow, Vector3.zero, Quaternion.identity, Vector3.one);
            cr.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            var lgo = new GameObject("Sea Cave Light");
            lgo.transform.SetParent(area, false);
            lgo.transform.position = WildsG(x, P.CaveMouth + P.CaveIn * (WildsCaveLength * 0.6f)) + Vector3.up * 1.9f;
            var li = lgo.AddComponent<Light>();
            li.type = LightType.Point;
            li.range = 9f;
            li.intensity = 1.1f;
            li.color = new Color(0.45f, 0.9f, 0.85f);
            li.shadows = LightShadows.None;

            // ---- Vines over the mouth.
            var vines = new B();
            Vector3 mouth3 = WildsW(x, P.CaveMouth);
            for (int i = 0; i < 10; i++)
            {
                float th = Mathf.Lerp(0.45f, 2.7f, i / 9f) + RRange(-0.08f, 0.08f);
                float lateral = Mathf.Cos(th) * (WildsCaveHalfWidth + 0.9f);
                Vector2 q = P.CaveMouth + right2 * lateral;
                float gy = gen.HeightAt(q.x, q.y);
                Vector3 top = new Vector3(mouth3.x + right.x * lateral, gy + Mathf.Sin(th) * (WildsCaveHeight + 0.9f), mouth3.z + right.z * lateral) - fwd * 0.25f;
                WildsVine(vines, top, RRange(0.8f, 2.0f), -fwd, i * 1.7f);
            }
            var vt = MeshObj("Cave Vines", area, SaveMesh(vines.ToMesh("WildsCaveVines"), "WildsCaveVines"), x.K.Vines, Vector3.zero, Quaternion.identity, Vector3.one);
            vt.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;

            // ---- The rocky cove in front: boulders round the mouth, the way in left open.
            Vector2 sea = -P.CaveIn;
            var light = new Color(0.76f, 0.73f, 0.70f); var dark = new Color(0.44f, 0.42f, 0.45f);
            for (int i = 0; i < 14; i++)
            {
                float a = RRange(-105f, 105f);
                if (Mathf.Abs(a) < 28f) continue; // the way in stays open (and nothing lands inside the tunnel)
                Vector2 q = P.CaveMouth + WildsRotate(sea, a) * RRange(4f, 10f);
                float h = gen.HeightAt(q.x, q.y);
                if (h < -0.9f) continue;
                Vector3 p = x.Island.TransformPoint(new Vector3(q.x, h, q.y));
                float size = RRange(0.5f, 2.2f);
                var rock = PM.Rock(RRange(0f, 50f), Jitter(light, 0.1f), dark, RRange(0.22f, 0.38f));
                var mtx = Matrix4x4.TRS(p - Vector3.up * size * 0.25f, Quaternion.Euler(RRange(-8f, 8f), RRange(0f, 360f), RRange(-8f, 8f)),
                    new Vector3(size * RRange(0.9f, 1.4f), size * RRange(0.6f, 1f), size * RRange(0.9f, 1.3f)));
                x.BigAt(p).Rock.Append(rock, mtx, Color.white);
                if (size > 1.2f) { WildBoulder(x.Cols, p, size); x.ColliderCount++; }
                x.Rocks++;
            }
        }

        /// <summary>
        /// The sea cave shell (world space): an inner arched tunnel (faces inward) and a thick rough outer mound (faces
        /// outward) whose edges are buried in the ground, closed at the inland end, joined by a band round the mouth.
        /// </summary>
        private static B WildsCaveMesh(IslandGenerator gen, Vector2 mouth, Vector2 inDir)
        {
            var b = new B();
            Vector3 fwd = new Vector3(inDir.x, 0f, inDir.y).normalized;
            Vector3 right = Vector3.Cross(Vector3.up, fwd);
            const int arc = 14;
            float L = WildsCaveLength, W = WildsCaveHalfWidth, Hh = WildsCaveHeight;
            var st = new List<float>();
            var sc = new List<float>();
            for (float s = 0f; s <= L + 0.01f; s += 1f) { st.Add(s); sc.Add(1f); }
            st.Add(L + 0.9f); sc.Add(0.62f);
            st.Add(L + 1.5f); sc.Add(0.22f);
            int R = st.Count;
            var inner = new int[R, arc + 1];
            var outer = new int[R, arc + 1];
            var innerP = new Vector3[R, arc + 1];
            var outerP = new Vector3[R, arc + 1];
            var innerC = new Color[R, arc + 1];
            var outerC = new Color[R, arc + 1];
            Color innerDark = new Color(0.36f, 0.36f, 0.40f), innerLight = new Color(0.56f, 0.55f, 0.56f);
            Color outerDark = new Color(0.47f, 0.47f, 0.50f), outerLight = new Color(0.80f, 0.79f, 0.77f), moss = new Color(0.46f, 0.52f, 0.38f);
            for (int r = 0; r < R; r++)
            {
                float s = st[r], k = sc[r];
                float outerS = r >= R - 2 ? s + 1.2f * (r - (R - 3)) : s;
                for (int j = 0; j <= arc; j++)
                {
                    float th = j / (float)arc * Mathf.PI;
                    float cs = Mathf.Cos(th), sn = Mathf.Sin(th);
                    float n1 = Mathf.PerlinNoise(s * 0.45f + th * 1.3f, 3.7f) - 0.5f;
                    float n2 = Mathf.PerlinNoise(s * 0.3f + th * 0.9f + 20f, 8.1f);
                    // Inner arch
                    Vector3 lat = right * (cs * W * k);
                    Vector2 q = mouth + inDir * s + new Vector2(lat.x, lat.z);
                    float gy = gen.HeightAt(q.x, q.y);
                    float bury = 0.45f * Mathf.Pow(1f - sn, 4f);
                    float rough = n1 * 0.45f * sn;
                    Vector3 radial = right * cs + Vector3.up * sn;
                    innerP[r, j] = new Vector3(q.x, gy - bury + sn * Hh * k, q.y) + radial * rough;
                    float lit = Mathf.Clamp01(1f - s / 4f);
                    Color ic = Color.Lerp(innerDark, innerLight, 0.25f + 0.5f * lit) * (0.88f + 0.2f * n2);
                    if (s < 2.5f && sn > 0.5f) ic = Color.Lerp(ic, moss, 0.35f);
                    ic.a = 1f;
                    innerC[r, j] = ic;
                    // Outer mound
                    float T = 1.5f + 0.9f * n2;
                    Vector3 latO = right * (cs * (W * k + T));
                    Vector2 qo = mouth + inDir * outerS + new Vector2(latO.x, latO.z);
                    float go = gen.HeightAt(qo.x, qo.y);
                    float buryO = 0.7f * Mathf.Pow(1f - sn, 3f);
                    outerP[r, j] = new Vector3(qo.x, go - buryO + sn * (Hh * k + T), qo.y) + radial * (n1 * 0.6f);
                    Color oc = Color.Lerp(outerDark, outerLight, 0.3f + 0.6f * n2);
                    if (sn > 0.75f) oc = Color.Lerp(oc, moss, 0.45f);
                    oc.a = 1f;
                    outerC[r, j] = oc;
                }
            }
            for (int r = 0; r < R; r++)
                for (int j = 0; j <= arc; j++)
                {
                    inner[r, j] = b.Add(innerP[r, j], Vector3.up, innerC[r, j]);
                    outer[r, j] = b.Add(outerP[r, j], Vector3.up, outerC[r, j]);
                }
            for (int r = 0; r + 1 < R; r++)
                for (int j = 0; j < arc; j++)
                {
                    // Outer faces out, inner faces in.
                    b.Tri(outer[r, j], outer[r, j + 1], outer[r + 1, j]);
                    b.Tri(outer[r, j + 1], outer[r + 1, j + 1], outer[r + 1, j]);
                    b.Tri(inner[r, j], inner[r + 1, j], inner[r, j + 1]);
                    b.Tri(inner[r, j + 1], inner[r + 1, j], inner[r + 1, j + 1]);
                }
            // Close both shells at the inland end.
            Vector2 endIn = mouth + inDir * (L + 1.7f), endOut = mouth + inDir * (L + 4.6f); // past the last rings of each shell
            int apexIn = b.Add(new Vector3(endIn.x, gen.HeightAt(endIn.x, endIn.y) + 0.25f, endIn.y), Vector3.up, innerC[R - 1, arc / 2]);
            int apexOut = b.Add(new Vector3(endOut.x, gen.HeightAt(endOut.x, endOut.y) + 1.0f, endOut.y), Vector3.up, outerC[R - 1, arc / 2]);
            for (int j = 0; j < arc; j++)
            {
                b.Tri(inner[R - 1, j], apexIn, inner[R - 1, j + 1]);
                b.Tri(outer[R - 1, j], outer[R - 1, j + 1], apexOut);
            }
            // The band round the mouth, facing the sea (own vertices, so the rim keeps a crisp edge).
            for (int j = 0; j < arc; j++)
            {
                Color c = outerC[0, j];
                int a0 = b.Add(innerP[0, j], Vector3.up, c), a1 = b.Add(innerP[0, j + 1], Vector3.up, c);
                int o0 = b.Add(outerP[0, j], Vector3.up, c), o1 = b.Add(outerP[0, j + 1], Vector3.up, c);
                b.Tri(a0, a1, o0);
                b.Tri(a1, o1, o0);
            }
            return b;
        }

        // =====================================================================
        // West Highlands: the falls, the pool and the stream
        // =====================================================================

        private static void WildsFalls(WildsCtx x)
        {
            var P = x.P;
            if (!P.HasFalls) return;
            var gen = x.Gen;
            var island = x.Island;
            var area = WildsArea(x, "West Highlands - Falls");
            var islandCol = island.GetComponent<Collider>();
            var natureGo = GameObject.Find("Nature");
            Transform nature = natureGo != null ? natureGo.transform : null;
            Vector3 down3 = new Vector3(P.FallsDown.x, 0f, P.FallsDown.y).normalized;

            var col = LandPlaceColumn(gen, island, islandCol, nature, area, x.K.Cliff, P.FallsCol, down3, 4.2f, 3.4f, 7.5f, 0f, true, false, "Highland Falls Cliff");
            if (col != null) { x.Cliffs++; x.ColliderCount++; }

            // The pool: just under the lowest ground round its rim, so its edge never floats.
            float rimMin = float.MaxValue;
            for (int i = 0; i < 12; i++)
            {
                float a = i / 12f * Mathf.PI * 2f;
                rimMin = Mathf.Min(rimMin, gen.HeightAt(P.Pool.x + Mathf.Cos(a) * 3.4f, P.Pool.y + Mathf.Sin(a) * 3.4f));
            }
            Vector3 poolG = WildsG(x, P.Pool);
            float waterY = Mathf.Min(rimMin - 0.08f, poolG.y + 0.7f);
            var pool = WildsWaterDisc(new Vector3(poolG.x, waterY, poolG.z), 3.6f, 24, new Color(0.22f, 0.48f, 0.62f), new Color(0.40f, 0.70f, 0.80f));
            var pt = MeshObj("Highland Pool", area, SaveMesh(pool.ToMesh("WildsPool"), "WildsPool"), x.K.Water, Vector3.zero, Quaternion.identity, Vector3.one);
            pt.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;

            // The fall itself, pouring off the cliff's top edge facing the pool.
            if (col != null)
            {
                Vector3 lip = col.ToWorld(col.Surface(Mathf.PI * 0.5f, col.Height));
                var fallGo = new GameObject("Highland Waterfall");
                fallGo.transform.SetParent(area, false);
                fallGo.transform.position = lip + down3 * 0.15f + Vector3.up * 0.05f;
                fallGo.transform.rotation = Quaternion.LookRotation(down3);
                var fall = fallGo.AddComponent<Waterfall>();
                fall.height = Mathf.Max(1f, fallGo.transform.position.y - waterY);
                fall.width = 1.5f;
                fall.throwDistance = 2.4f;
                fall.bodyMaterial = x.K.Water;
                fall.fxMaterial = x.K.Foam;
                fall.volume = 0.55f;
            }

            // The stream: a water ribbon in its bed, pebbles and ferns on the banks, stepping stones at the fords.
            var s = P.Stream;
            if (s.Count < 2) return;
            var water = new B();
            int prevL = -1, prevR = -1;
            for (int i = 0; i < s.Count; i++)
            {
                Vector2 q = s[i];
                Vector2 t = (s[Mathf.Min(i + 1, s.Count - 1)] - s[Mathf.Max(i - 1, 0)]).normalized;
                Vector2 left = new Vector2(-t.y, t.x);
                const float w = 0.7f;
                float y = Mathf.Min(gen.HeightAt(q.x, q.y), Mathf.Min(gen.HeightAt(q.x + left.x * w, q.y + left.y * w), gen.HeightAt(q.x - left.x * w, q.y - left.y * w))) + 0.1f;
                if (i == 0) y = Mathf.Min(y, waterY);
                Color c = Color.Lerp(new Color(0.34f, 0.64f, 0.78f), new Color(0.58f, 0.84f, 0.93f), i % 3 == 0 ? 0.8f : 0.2f);
                c.a = 1f;
                int l = water.Add(new Vector3(q.x + left.x * w, y, q.y + left.y * w), Vector3.up, c);
                int r = water.Add(new Vector3(q.x - left.x * w, y, q.y - left.y * w), Vector3.up, c);
                if (prevL >= 0)
                {
                    water.Tri(prevL, l, prevR);
                    water.Tri(prevR, l, r);
                }
                prevL = l; prevR = r;

                Vector3 here = x.Island.TransformPoint(new Vector3(q.x, gen.HeightAt(q.x, q.y), q.y));
                bool ford = Mathf.Min(gen.PathDistance(q), gen.TrackDistance(q)) < 2f;
                if (ford)
                {
                    for (int k = -1; k <= 1; k++)
                    {
                        Vector2 sq = q + left * (k * 0.62f);
                        Vector3 sp = x.Island.TransformPoint(new Vector3(sq.x, y - 0.05f, sq.y));
                        x.BigAt(sp).Rock.Append(PM.Rock(RRange(0f, 50f), new Color(0.72f, 0.70f, 0.66f), new Color(0.42f, 0.42f, 0.44f), 0.2f),
                            Matrix4x4.TRS(sp, Quaternion.Euler(0f, RRange(0f, 360f), 0f), new Vector3(0.55f, 0.22f, 0.48f)), Color.white);
                    }
                }
                else if (i % 2 == 0)
                {
                    for (int side = -1; side <= 1; side += 2)
                    {
                        Vector2 pq = q + left * (side * RRange(1.0f, 1.5f));
                        Vector3 pp = x.Island.TransformPoint(new Vector3(pq.x, gen.HeightAt(pq.x, pq.y), pq.y));
                        float ps = RRange(0.16f, 0.34f);
                        x.SmallAt(pp).Pebbles.Append(PM.Rock(RRange(0f, 50f), new Color(0.70f, 0.68f, 0.64f), new Color(0.40f, 0.40f, 0.42f), 0.28f),
                            Matrix4x4.TRS(pp - Vector3.up * ps * 0.2f, Quaternion.Euler(0f, RRange(0f, 360f), 0f), new Vector3(ps * 1.3f, ps * 0.7f, ps)), Color.white);
                    }
                }
                if (i % 3 == 1 && !ford)
                {
                    Vector2 fq = q + left * ((i % 2 == 0 ? 1f : -1f) * RRange(1.6f, 2.2f));
                    Vector3 fp = x.Island.TransformPoint(new Vector3(fq.x, gen.HeightAt(fq.x, fq.y), fq.y));
                    x.SmallAt(fp).Ferns.Append(x.FernShapes[_rng.Next(x.FernShapes.Length)], Matrix4x4.TRS(fp - Vector3.up * 0.04f, Quaternion.Euler(0f, RRange(0f, 360f), 0f), Vector3.one * RRange(0.8f, 1.2f)), Color.white);
                    x.Ferns++;
                }
                if (i == s.Count / 4 || i == s.Count / 2 || i == (s.Count * 3) / 4)
                    WildsAudio(area, "Stream Sound", here + Vector3.up * 0.4f, "amb_waterfall_1", 0.22f, 1.35f, 16f, false);
            }
            var wt = MeshObj("Woods Stream", area, SaveMesh(water.ToMesh("WildsStream"), "WildsStream"), x.K.Water, Vector3.zero, Quaternion.identity, Vector3.one);
            wt.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;

            if (P.StreamPond)
            {
                Vector2 e = s[s.Count - 1];
                float pondMin = float.MaxValue;
                for (int i = 0; i < 10; i++)
                {
                    float a = i / 10f * Mathf.PI * 2f;
                    pondMin = Mathf.Min(pondMin, gen.HeightAt(e.x + Mathf.Cos(a) * 2.4f, e.y + Mathf.Sin(a) * 2.4f));
                }
                Vector3 eg = WildsG(x, e);
                var pond = WildsWaterDisc(new Vector3(eg.x, Mathf.Min(pondMin - 0.06f, eg.y + 0.5f), eg.z), 2.6f, 20, new Color(0.22f, 0.46f, 0.58f), new Color(0.40f, 0.68f, 0.78f));
                var pd = MeshObj("Woods Pond", area, SaveMesh(pond.ToMesh("WildsPond"), "WildsPond"), x.K.Water, Vector3.zero, Quaternion.identity, Vector3.one);
                pd.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            }
        }

        // =====================================================================
        // East Ridge: the standing stones
        // =====================================================================

        private static void WildsRidge(WildsCtx x)
        {
            var gen = x.Gen;
            var P = x.P;
            var area = WildsArea(x, "East Ridge");
            Vector3 S = WildsG(x, P.Ridge);
            var light = new Color(0.78f, 0.76f, 0.72f);
            var dark = new Color(0.48f, 0.47f, 0.48f);
            var carve = new Color(0.88f, 0.90f, 0.86f);

            // ---- The ring: nine spiral-carved stones facing in, one of them fallen.
            const int n = 9;
            const float ringR = 7.2f;
            float start = R01() * 40f;
            int fallen = _rng.Next(n);
            for (int i = 0; i < n; i++)
            {
                float a = (start + i * 360f / n + RRange(-5f, 5f)) * Mathf.Deg2Rad;
                Vector2 q = P.Ridge + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * ringR;
                Vector3 g = WildsG(x, q);
                float h = RRange(2.0f, 3.0f), w = RRange(0.42f, 0.55f), d = RRange(0.22f, 0.3f);
                Vector3 inward = S - g; inward.y = 0f;
                inward = inward.sqrMagnitude > 1e-4f ? inward.normalized : Vector3.forward;
                var stone = WildsMenhir(h, w, d, Jitter(light, 0.08f), dark);
                // (The planar front face is about 0.53 w wide each side at mid height, 0.58 w low down.)
                WildsSpiral(stone, h, d, new Vector2(0f, h * 0.55f), w * 0.46f, 2.4f, 0.024f, carve, i % 2 == 0);
                if (i % 3 == 0)
                    WildsSpiral(stone, h, d, new Vector2(0f, h * 0.25f), w * 0.3f, 1.8f, 0.02f, carve, i % 2 != 0);
                Quaternion rot;
                Vector3 basePos;
                if (i == fallen)
                {
                    // Toppled outwards onto its back, carvings to the sky, half sunk in the turf.
                    rot = Quaternion.LookRotation(inward) * Quaternion.Euler(-84f, RRange(-10f, 10f), 0f);
                    basePos = g + Vector3.up * (d * 0.8f) + inward * 0.3f;
                }
                else
                {
                    rot = Quaternion.LookRotation(inward) * Quaternion.Euler(RRange(-4f, 4f), RRange(-8f, 8f), RRange(-4f, 4f));
                    basePos = g - Vector3.up * 0.3f;
                }
                x.BigAt(g).Stone.Append(stone, Matrix4x4.TRS(basePos, rot, Vector3.one), Color.white);
                WildsBox(x, "Standing Stone", basePos + rot * new Vector3(0f, h * 0.5f, 0f), rot, new Vector3(w * 2f, h, d * 2f));
                x.Stones++;
            }

            // ---- The reward in the middle: a chest of song shards on a stone slab.
            Vector3 entry = new Vector3(P.RidgeEntryDir.x, 0f, P.RidgeEntryDir.y);
            InteractablesChest(area, "wilds-ridge-stones", S + Vector3.up * 0.02f, Quaternion.LookRotation(entry), ChestContents.SongShards, 12, false, x.M, x.IKit, plinth: true);

            // ---- The lookout: the rim with the longest drop towards the sea (away from the way up).
            Vector2 lookDir = -P.RidgeEntryDir;
            float bestView = float.MinValue;
            for (int k = 0; k < 24; k++)
            {
                Vector2 d = WildsRotate(Vector2.right, k * 15f);
                if (Vector2.Dot(d, P.RidgeEntryDir) > 0.6f) continue;
                Vector2 q13 = P.Ridge + d * 13f, q32 = P.Ridge + d * 32f;
                float view = gen.HeightAt(q13.x, q13.y) - gen.HeightAt(q32.x, q32.y) + (gen.CoastFraction(q32.x, q32.y) - gen.CoastFraction(P.Ridge.x, P.Ridge.y)) * 10f;
                if (view > bestView) { bestView = view; lookDir = d; }
            }
            Vector3 look3 = new Vector3(lookDir.x, 0f, lookDir.y);
            Vector3 lk = WildsG(x, P.Ridge + lookDir * 12.5f);
            var slabRot = Quaternion.LookRotation(look3) * Quaternion.Euler(0f, RRange(-15f, 15f), 0f);
            x.BigAt(lk).Rock.Append(PM.Rock(RRange(0f, 50f), Jitter(light, 0.08f), dark, 0.2f), Matrix4x4.TRS(lk - Vector3.up * 0.3f, slabRot, new Vector3(2.4f, 0.9f, 2.0f)), Color.white);
            WildsBox(x, "Lookout Rock", lk + Vector3.up * 0.05f, slabRot, new Vector3(3.6f, 0.7f, 3.0f));
            x.Rocks++;
            Vector2 lookSide = new Vector2(-lookDir.y, lookDir.x);
            SnowSignpost(area, WildsG(x, P.Ridge + lookDir * 10f + lookSide * 2.6f), look3, "LOOKOUT",
                "From the old stones you can see the whole east coast, and the sea running out to the sky.", x.K.Wood, x.M, false, "Signpost (lookout)");
            x.Signs++;

            // ---- Wind-bent trees round the top, leaning inland (the wind comes off the sea).
            Vector3 lean = -look3;
            var shear = Matrix4x4.identity;
            shear.m21 = 0.32f; // z += 0.32 y: the crown pushed downwind
            int bent = 0;
            for (int tries = 0; tries < 80 && bent < 9; tries++)
            {
                float a = R01() * Mathf.PI * 2f, r = RRange(16f, 30f);
                Vector2 q = P.Ridge + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r;
                float h = gen.HeightAt(q.x, q.y);
                if (h < gen.beachHeight + 1f) continue;
                var lp = new Vector3(q.x, h, q.y);
                if (Slope(gen, lp) > 0.3f) continue;
                if (!WildsFree(x, lp, 2.6f, 1.5f, 1.1f, out Vector3 p)) continue;
                if (WildsCrowded(x.Placed, p, 5f)) continue;
                int v = _rng.Next(x.Broad.Length);
                float s = RRange(0.8f, 1.1f);
                Vector3 foot = p - Vector3.up * 0.15f;
                var mtx = Matrix4x4.TRS(foot, Quaternion.LookRotation(lean), Vector3.one) * shear * Matrix4x4.TRS(Vector3.zero, Quaternion.Euler(0f, R01() * 360f, 0f), Vector3.one * s);
                x.BigAt(p).Trees.Append(x.Broad[v], mtx, Color.white);
                WildTrunk(x.Cols, foot, 0.28f * s, x.BroadH[v] * s * 0.8f);
                x.ColliderCount++;
                x.Placed.Add(p);
                x.Trees++;
                bent++;
            }
        }

        // =====================================================================
        // Singers' Ruins
        // =====================================================================

        private static void WildsRuins(WildsCtx x)
        {
            var gen = x.Gen;
            var P = x.P;
            var area = WildsArea(x, "Singers' Ruins");
            Vector2 C = P.Ruins;
            Vector3 Cw = WildsG(x, C);
            Vector2 E = P.RuinsEntryDir;
            Vector3 E3 = new Vector3(E.x, 0f, E.y);
            float entryAng = Mathf.Atan2(E.y, E.x) * Mathf.Rad2Deg;
            var light = new Color(0.76f, 0.73f, 0.66f);
            var dark = new Color(0.52f, 0.50f, 0.47f);
            var moss = new Color(0.34f, 0.44f, 0.24f);
            var vines = new B();

            void Block(Vector3 bCentre, Quaternion bRot, Vector3 bSize, bool bCollider)
            {
                Color bTop = Jitter(light, 0.1f);
                if (R01() < 0.3f) bTop = Color.Lerp(bTop, moss, 0.5f);
                bTop.a = 1f;
                Color bBottom = dark * RRange(0.9f, 1.05f); bBottom.a = 1f;
                x.BigAt(bCentre).Stone.Append(PM.Box(bSize, bTop, bBottom), Matrix4x4.TRS(bCentre, bRot, Vector3.one), Color.white);
                if (bCollider) WildsBox(x, "Ruin Stone", bCentre, bRot, bSize);
                x.RuinBlocks++;
            }
            Vector2 Dir(float deg) => new Vector2(Mathf.Cos(deg * Mathf.Deg2Rad), Mathf.Sin(deg * Mathf.Deg2Rad));

            // ---- The sunken amphitheatre: three broken tiers of seats round the bowl, open towards the entrance.
            float[] tierR = { 9.0f, 10.4f, 11.8f };
            foreach (float tr in tierR)
            {
                const float arcDeg = 284f;
                int nb = Mathf.FloorToInt(arcDeg * Mathf.Deg2Rad * tr / 1.35f);
                for (int j = 0; j < nb; j++)
                {
                    if (R01() < 0.2f) continue; // fallen away
                    float a = entryAng + 38f + arcDeg * (j + 0.5f) / nb;
                    Vector2 d = Dir(a);
                    Vector2 q = C + d * tr;
                    Vector3 g = WildsG(x, q);
                    Vector3 tangent = new Vector3(-d.y, 0f, d.x);
                    var rot = Quaternion.LookRotation(tangent) * Quaternion.Euler(RRange(-4f, 4f), RRange(-5f, 5f), RRange(-4f, 4f));
                    Block(g + Vector3.up * 0.12f, rot, new Vector3(0.75f, 0.45f, 1.2f), true);
                }
            }

            // ---- The humming stone at the centre, carved with a glowing triple spiral front and back.
            var hum = new GameObject("Humming Stone").transform;
            hum.SetParent(area, false);
            hum.position = Cw - Vector3.up * 0.3f;
            hum.rotation = Quaternion.LookRotation(E3);
            const float hh = 3.3f, hw = 0.7f, hd = 0.4f;
            var stoneB = WildsMenhir(hh, hw, hd, light * 0.95f, dark);
            var glowFront = new B();
            for (int k = 0; k < 3; k++)
            {
                // A triskele that fits the planar face (about 0.37 m each side at this height).
                float a = (90f + k * 120f) * Mathf.Deg2Rad;
                var c = new Vector2(Mathf.Cos(a) * 0.18f, 1.9f + Mathf.Sin(a) * 0.18f);
                WildsSpiral(glowFront, hh, hd, c, 0.16f, 1.8f, 0.024f, Color.white, k % 2 == 0);
            }
            var glowB = new B();
            glowB.Append(glowFront, Matrix4x4.identity, Color.white);
            glowB.Append(glowFront, Matrix4x4.Rotate(Quaternion.Euler(0f, 180f, 0f)), Color.white);
            var stoneR = MeshObj("Stone", hum, SaveMesh(stoneB.ToMesh("WildsHummingStone"), "WildsHummingStone"), x.M.RockMat, Vector3.zero, Quaternion.identity, Vector3.one, isStatic: false).GetComponent<MeshRenderer>();
            var glowR = MeshObj("Spiral Glow", hum, SaveMesh(glowB.ToMesh("WildsHummingSpirals"), "WildsHummingSpirals"), x.K.SpiralGlow, Vector3.zero, Quaternion.identity, Vector3.one, isStatic: false).GetComponent<MeshRenderer>();
            glowR.shadowCastingMode = ShadowCastingMode.Off;
            var humCol = hum.gameObject.AddComponent<BoxCollider>();
            humCol.center = new Vector3(0f, hh * 0.5f, 0f);
            humCol.size = new Vector3(hw * 2f, hh, hd * 2f);
            x.ColliderCount++;
            var hlGo = new GameObject("Humming Stone Light");
            hlGo.transform.SetParent(hum, false);
            hlGo.transform.localPosition = new Vector3(0f, 1.8f, 0.9f);
            var hl = hlGo.AddComponent<Light>();
            hl.type = LightType.Point;
            hl.color = new Color(0.55f, 0.8f, 1f);
            hl.range = 6f;
            hl.intensity = 0.7f;
            hl.shadows = LightShadows.None;
            WildsAudio(hum, "Hum", Cw + Vector3.up * 1.5f, "amb_wind_2", 0.32f, 0.42f, 14f, true);
            // A kerb of low stones round it.
            for (int k = 0; k < 7; k++)
            {
                Vector2 d = Dir(entryAng + k * (360f / 7f) + 25f);
                Vector3 g = WildsG(x, C + d * 1.7f);
                Block(g + Vector3.up * 0.05f, Quaternion.LookRotation(new Vector3(-d.y, 0f, d.x)) * Quaternion.Euler(RRange(-6f, 6f), RRange(-10f, 10f), 0f), new Vector3(0.5f, 0.3f, 0.6f), false);
            }
            x.Stones++;

            // ---- A stone brazier between the stone and the entrance (it lights when the guardians are freed).
            Vector3 braz = WildsG(x, C + E * 2.8f);
            Block(braz + Vector3.up * 0.35f, Quaternion.LookRotation(E3), new Vector3(0.5f, 0.8f, 0.5f), true);
            x.BigAt(braz).Stone.Append(PM.Blob(7f, new Color(0.46f, 0.44f, 0.42f), new Color(0.26f, 0.25f, 0.25f), 0.12f, 1),
                Matrix4x4.TRS(braz + Vector3.up * 0.86f, Quaternion.identity, new Vector3(0.62f, 0.22f, 0.62f)), Color.white);
            var fire = new GameObject("Brazier Fire").transform;
            fire.SetParent(area, false);
            fire.position = braz + Vector3.up * 0.95f;

            // ---- Arches on the rim: a gateway at the entrance, one standing, one fallen.
            float[] archAngles = { entryAng, entryAng + 125f, entryAng - 118f };
            for (int k = 0; k < archAngles.Length; k++)
            {
                bool broken = k == 2;
                Vector2 d = Dir(archAngles[k]);
                Vector2 tan = new Vector2(-d.y, d.x);
                Vector2 q = C + d * 15.5f;
                Vector3 tan3 = new Vector3(tan.x, 0f, tan.y), d3 = new Vector3(d.x, 0f, d.y);
                var face = Quaternion.LookRotation(d3);
                float topY = float.MinValue;
                for (int side = -1; side <= 1; side += 2)
                {
                    Vector3 g = WildsG(x, q + tan * (side * 1.6f));
                    int courses = broken && side > 0 ? 1 + _rng.Next(2) : 4;
                    float y = g.y - 0.2f;
                    for (int c = 0; c < courses; c++)
                    {
                        Vector3 j = new Vector3(RRange(-0.04f, 0.04f), 0f, RRange(-0.04f, 0.04f));
                        Block(new Vector3(g.x, y + 0.375f, g.z) + j, face * Quaternion.Euler(0f, RRange(-4f, 4f), 0f), new Vector3(0.8f, 0.75f, 0.8f), false);
                        y += 0.75f;
                    }
                    WildsBox(x, "Arch Pillar", new Vector3(g.x, (g.y - 0.2f + y) * 0.5f, g.z), face, new Vector3(0.85f, y - g.y + 0.2f, 0.85f));
                    topY = Mathf.Max(topY, y);
                    // Vines down the pillar.
                    if (R01() < 0.7f) WildsVine(vines, new Vector3(g.x, y, g.z) + d3 * 0.42f, RRange(1.0f, 2.2f), d3, k * 3f + side);
                }
                Vector3 mid = WildsW(x, q);
                if (!broken)
                {
                    // Seven voussoirs on a half circle over the gap.
                    Vector3 centre = new Vector3(mid.x, topY, mid.z);
                    for (int v = 0; v < 7; v++)
                    {
                        float ang = Mathf.PI * (v + 0.5f) / 7f;
                        Vector3 radial = tan3 * Mathf.Cos(ang) + Vector3.up * Mathf.Sin(ang);
                        Vector3 pos = centre + radial * 1.6f;
                        Block(pos, Quaternion.LookRotation(d3, radial), new Vector3(0.62f, 0.55f, 0.8f), false);
                    }
                    WildsBox(x, "Arch Top", centre + Vector3.up * 1.25f, face, new Vector3(4.0f, 0.8f, 0.85f));
                    WildsVine(vines, centre + Vector3.up * 2.0f + d3 * 0.42f, RRange(1.2f, 2.0f), d3, k * 5f);
                    WildsVine(vines, centre + Vector3.up * 2.0f - d3 * 0.42f, RRange(0.8f, 1.6f), -d3, k * 7f);
                }
                else
                {
                    // The fallen arch's stones lie scattered in the grass.
                    for (int f = 0; f < 5; f++)
                    {
                        Vector2 fq = q + tan * RRange(-2.5f, 3.5f) + d * RRange(-2.5f, 2.5f);
                        Vector3 g = WildsG(x, fq);
                        Block(g + Vector3.up * 0.2f, Quaternion.Euler(RRange(-15f, 15f), RRange(0f, 360f), RRange(-25f, 25f)), new Vector3(0.62f, 0.55f, 0.8f), true);
                    }
                }
            }

            // ---- Broken walls: a ring of crumbled wall segments outside the bowl, with gaps, the entrance open.
            const float wallR = 19.5f;
            const int segs = 16;
            for (int sg = 0; sg < segs; sg++)
            {
                if (R01() < 0.3f) continue;
                float a0 = entryAng + 20f + sg * (320f / segs), a1 = a0 + (320f / segs) * 0.72f;
                Vector2 p0 = C + Dir(a0) * wallR, p1 = C + Dir(a1) * wallR;
                Vector2 along = p1 - p0;
                float len = along.magnitude;
                if (len < 0.5f) continue;
                along /= len;
                var rot = Quaternion.LookRotation(new Vector3(along.x, 0f, along.y));
                int cols = Mathf.Max(1, Mathf.FloorToInt(len / 1.0f));
                int maxCourses = 0;
                float lowG = float.MaxValue;
                for (int c = 0; c < cols; c++)
                {
                    Vector2 q = p0 + along * ((c + 0.5f) * len / cols);
                    Vector3 g = WildsG(x, q);
                    lowG = Mathf.Min(lowG, g.y);
                    int courses = 1 + _rng.Next(4);
                    maxCourses = Mathf.Max(maxCourses, courses);
                    for (int k = 0; k < courses; k++)
                        Block(new Vector3(g.x, g.y - 0.15f + 0.25f + k * 0.5f, g.z), rot * Quaternion.Euler(0f, RRange(-3f, 3f), 0f), new Vector3(0.7f, 0.5f, len / cols * 0.96f), false);
                    if (courses >= 3 && R01() < 0.35f)
                    {
                        Vector3 outward = new Vector3(q.x - C.x, 0f, q.y - C.y).normalized;
                        WildsVine(vines, new Vector3(g.x, g.y - 0.15f + courses * 0.5f, g.z) + outward * 0.36f, RRange(0.6f, 1.4f), outward, sg + c);
                    }
                }
                Vector2 m2 = (p0 + p1) * 0.5f;
                Vector3 mw = WildsW(x, m2);
                float hgt = maxCourses * 0.5f + 0.3f;
                WildsBox(x, "Ruin Wall", new Vector3(mw.x, lowG - 0.15f + hgt * 0.5f, mw.z), rot, new Vector3(0.75f, hgt, len));
            }

            // ---- Fallen column drums on the floor.
            for (int k = 0; k < 3; k++)
            {
                Vector2 d = Dir(entryAng + 60f + k * 95f + RRange(-15f, 15f));
                Vector3 g = WildsG(x, C + d * RRange(5f, 7.5f));
                float yaw = RRange(0f, 360f);
                Vector3 axis = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
                float len = RRange(1.0f, 1.5f), r = RRange(0.38f, 0.46f);
                Vector3 a = g + Vector3.up * (r * 0.85f) - axis * (len * 0.5f);
                x.BigAt(g).Stone.Append(PM.Trunk(len, r, r * 0.96f, 0f, k * 3.3f, dark, light, 10, 1), Matrix4x4.TRS(a, Quaternion.FromToRotation(Vector3.up, axis), Vector3.one), Color.white);
                var cgo = new GameObject("Column Drum");
                cgo.transform.SetParent(x.Cols, false);
                cgo.transform.SetPositionAndRotation(a + axis * (len * 0.5f), Quaternion.LookRotation(axis));
                cgo.isStatic = true;
                var cap = cgo.AddComponent<CapsuleCollider>();
                cap.direction = 2;
                cap.radius = r;
                cap.height = Mathf.Max(len, r * 2f);
                x.ColliderCount++;
                x.RuinBlocks++;
            }

            var vt = MeshObj("Ruin Vines", area, SaveMesh(vines.ToMesh("WildsRuinVines"), "WildsRuinVines"), x.K.Vines, Vector3.zero, Quaternion.identity, Vector3.one);
            vt.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;

            // ---- The treasure behind the stone, and its guardians (silent husks; freeing them all lights the brazier).
            InteractablesChest(area, "wilds-ruins", WildsG(x, C - E * 3.4f), Quaternion.LookRotation(E3), ChestContents.SongShards, 15, false, x.M, x.IKit, plinth: true);
            var members = new List<SilentHusk>();
            (Vector2 at, bool shield)[] guards =
            {
                (C + WildsRotate(E, 62f) * 5.2f, false),
                (C + WildsRotate(E, -62f) * 5.2f, false),
                (C - E * 5.4f + WildsRotate(E, 90f) * 1.6f, true),
            };
            for (int i = 0; i < guards.Length; i++)
            {
                Vector3 p = WildsG(x, guards[i].at);
                Vector3 outward = p - Cw; outward.y = 0f;
                outward = outward.sqrMagnitude > 1e-4f ? outward.normalized : E3;
                string hName = "Silent Husk (Ruins) " + (guards[i].shield ? "Shield " : "") + (i + 1);
                var h = EnemiesBuildHusk(x.M, p, hName, guards[i].shield, Quaternion.LookRotation(outward).eulerAngles.y);
                h.transform.SetParent(area, true);
                members.Add(h);
            }
            var campGo = new GameObject("Ruins Guardians");
            campGo.transform.SetParent(area, false);
            campGo.transform.position = Cw;
            var camp = campGo.AddComponent<HuskCamp>();
            camp.campId = "wilds-ruins";
            camp.members = members.ToArray();
            camp.totem = hum;
            camp.fire = fire;
            camp.flameMaterial = x.M.Glow;
            camp.chestLid = null;
            camp.rewardPoint = fire;
            camp.rewardShards = 3;
            camp.rewardHearts = 2;
            camp.greyRenderers = new Renderer[] { stoneR, glowR };
            camp.clearedMessage = "The old singers' stone hums again, and the brazier wakes!";
        }

        // =====================================================================
        // The scatter over the whole outer land
        // =====================================================================

        private static void WildsScatter(WildsCtx x)
        {
            var gen = x.Gen;
            var island = x.Island;
            var P = x.P;

            // ---- Trees: dense tall forest in the woods, the odd lone tree in the meadows, palms on the beaches.
            int attempts = 0;
            while (attempts++ < 30000 && x.Trees < WildsTreeTarget)
            {
                if (!WildsSample(x, out var lp)) continue;
                float h = lp.y;
                if (h < gen.beachHeight - 0.25f || Slope(gen, lp) > 0.34f) continue;
                var q = new Vector2(lp.x, lp.z);
                if (WildsKeepOut(x, q, 2f)) continue;
                if (gen.PathDistance(q) < 2.8f || gen.TrackDistance(q) < 2.6f || WildsStreamDist(x, q) < 2.6f) continue;
                Vector3 p = island.TransformPoint(lp);
                if (IsReserved(p, 2f)) continue;
                float forest = gen.WildForest(lp.x, lp.z);
                bool beach = h < gen.beachHeight + 0.9f;
                if (beach) { if (x.PalmCount >= WildsPalmMax || forest > 0.3f || R01() > 0.45f) continue; }
                else
                {
                    float accept = forest > 0.05f ? 0.06f + 0.94f * forest : 0.025f;
                    if (R01() > accept) continue;
                }
                bool deep = forest > 0.55f;
                float spacing = beach ? 5f : deep ? 3.9f : 5.2f;
                if (WildsCrowded(x.Placed, p, spacing) || WildsBlocked(x, p, 1.1f)) continue;

                Vector3 foot = p - Vector3.up * 0.15f;
                var rot = Quaternion.Euler(0f, R01() * 360f, 0f);
                var cell = x.BigAt(p);
                bool oldOak = deep && x.OldTrees < 16 && Vector2.Distance(q, P.Woods) < 40f && R01() < 0.12f && !WildsCrowded(x.Placed, p, 7.5f);
                if (beach)
                {
                    int v = _rng.Next(x.Palms.Length);
                    float s = RRange(0.85f, 1.2f);
                    cell.Thin.Append(x.Palms[v], Matrix4x4.TRS(foot, rot, Vector3.one * s), Color.white);
                    WildTrunk(x.Cols, foot, 0.2f * s, x.PalmH[v] * s);
                    x.PalmCount++;
                }
                else if (oldOak)
                {
                    int v = _rng.Next(x.Old.Length);
                    float s = RRange(1.0f, 1.3f);
                    cell.Trees.Append(x.Old[v], Matrix4x4.TRS(foot, rot, Vector3.one * s), Color.white);
                    WildTrunk(x.Cols, foot, 0.62f * s, x.OldH[v] * s);
                    x.OldTrees++;
                }
                else
                {
                    bool pine = h > 9f ? R01() < 0.7f : R01() < (deep ? 0.38f : 0.25f);
                    int v = _rng.Next(pine ? x.Pines.Length : x.Broad.Length);
                    if (pine)
                    {
                        float s = deep ? RRange(1.15f, 1.75f) : RRange(0.85f, 1.3f);
                        cell.Trees.Append(x.Pines[v], Matrix4x4.TRS(foot, rot, Vector3.one * s), Color.white);
                        WildTrunk(x.Cols, foot, 0.26f * s, 2.5f * s);
                    }
                    else
                    {
                        float s = deep ? RRange(1.1f, 1.6f) : RRange(0.85f, 1.3f);
                        cell.Trees.Append(x.Broad[v], Matrix4x4.TRS(foot, rot, Vector3.one * s), Color.white);
                        WildTrunk(x.Cols, foot, 0.28f * s, x.BroadH[v] * s);
                    }
                }
                x.ColliderCount++;
                x.Placed.Add(p);
                x.Trees++;
            }
            Physics.SyncTransforms(); // the trunks now block everything below

            // ---- Fallen logs on the forest floor, mossy, with mushrooms.
            var still = new Color(1f, 1f, 1f, 0f);
            var barkLo = new Color(0.30f, 0.24f, 0.18f);
            var barkHi = new Color(0.42f, 0.38f, 0.26f);
            attempts = 0;
            while (attempts++ < 6000 && x.Logs < 10)
            {
                if (!WildsSample(x, out var lp)) continue;
                if (gen.WildForest(lp.x, lp.z) < 0.45f || Slope(gen, lp) > 0.18f) continue;
                float len = RRange(3.2f, 5.5f), r = RRange(0.26f, 0.38f);
                float yaw = R01() * Mathf.PI * 2f;
                Vector2 d = new Vector2(Mathf.Cos(yaw), Mathf.Sin(yaw));
                Vector2 qa = new Vector2(lp.x, lp.z) - d * (len * 0.5f), qb = new Vector2(lp.x, lp.z) + d * (len * 0.5f);
                if (!WildsFree(x, lp, 2.4f, 1.5f, 0.9f, out Vector3 mid)) continue;
                Vector3 a = WildsG(x, qa), bpt = WildsG(x, qb);
                if (Mathf.Abs(a.y - bpt.y) > 0.7f) continue;
                if (WildsBlocked(x, a, 0.6f) || WildsBlocked(x, bpt, 0.6f)) continue;
                if (WildsKeepOut(x, qa, 1f) || WildsKeepOut(x, qb, 1f) || gen.PathDistance(qa) < 2f || gen.PathDistance(qb) < 2f || gen.TrackDistance(qa) < 2f || gen.TrackDistance(qb) < 2f) continue;
                a += Vector3.up * (r * 0.7f);
                bpt += Vector3.up * (r * 0.7f);
                Vector3 axis = bpt - a;
                var cell = x.BigAt(mid);
                cell.Trees.Append(PM.Trunk(axis.magnitude, r, r * 0.85f, 0.08f, RRange(0f, 50f), barkLo, barkHi, 8, 3),
                    Matrix4x4.TRS(a, Quaternion.FromToRotation(Vector3.up, axis.normalized), Vector3.one), still);
                for (int k = 0; k < 3; k++)
                {
                    Vector3 mp = Vector3.Lerp(a, bpt, RRange(0.15f, 0.85f)) + Vector3.up * (r * 0.8f);
                    cell.Trees.Append(PM.Blob(RRange(0f, 50f), new Color(0.32f, 0.48f, 0.18f), new Color(0.18f, 0.30f, 0.12f), 0.3f, 1),
                        Matrix4x4.TRS(mp, Quaternion.Euler(0f, RRange(0f, 360f), 0f), new Vector3(0.38f, 0.12f, 0.3f)), still);
                }
                var sc = x.SmallAt(mid);
                WildsMushrooms(sc.Detail, sc.Glow, Vector3.Lerp(a, bpt, 0.8f) + Vector3.up * (r * 0.85f), R01() < 0.3f, 3);
                var lgo = new GameObject("Wild Log");
                lgo.transform.SetParent(x.Cols, false);
                lgo.transform.SetPositionAndRotation((a + bpt) * 0.5f, Quaternion.LookRotation(axis.normalized));
                lgo.isStatic = true;
                var cap = lgo.AddComponent<CapsuleCollider>();
                cap.direction = 2;
                cap.radius = r;
                cap.height = Mathf.Max(axis.magnitude, r * 2f);
                x.ColliderCount++;
                x.Logs++;
            }
            Physics.SyncTransforms();

            // ---- Rocks: beaches, steep slopes, highland boulders among the heather, the odd lone stone.
            var light = new Color(0.78f, 0.74f, 0.70f); var dark = new Color(0.46f, 0.43f, 0.46f);
            var mossy = new Color(0.46f, 0.54f, 0.34f);
            attempts = 0;
            while (attempts++ < 12000 && x.Rocks < WildsRockTarget)
            {
                if (!WildsSample(x, out var lp)) continue;
                float h = lp.y;
                float slope = Slope(gen, lp);
                float heath = gen.WildPaintWeight(lp.x, lp.z, 0);
                bool shoreline = h > -0.8f && h < gen.beachHeight + 0.2f;
                bool steep = slope > 0.22f && h > gen.beachHeight;
                bool moor = heath > 0.4f && h > gen.beachHeight + 0.5f && R01() < 0.22f;
                bool lone = !shoreline && !steep && h > gen.beachHeight + 0.5f && R01() < 0.05f;
                if (!shoreline && !steep && !moor && !lone) continue;
                if (!WildsFree(x, lp, 1.8f, 1f, 0.6f, out Vector3 p)) continue;
                float size = shoreline ? RRange(0.35f, 1.5f) : moor ? RRange(0.6f, 1.6f) : RRange(0.3f, 1.0f);
                if (R01() < 0.1f) size *= 1.9f; // the odd big boulder
                Color top = Jitter(light, 0.1f);
                if (!shoreline && (heath > 0.3f || gen.WildForest(lp.x, lp.z) > 0.3f)) top = Color.Lerp(top, mossy, 0.45f);
                var rock = PM.Rock(RRange(0f, 50f), top, dark, RRange(0.22f, 0.38f));
                var mtx = Matrix4x4.TRS(p - Vector3.up * size * 0.25f, Quaternion.Euler(RRange(-8f, 8f), R01() * 360f, RRange(-8f, 8f)),
                    new Vector3(size * RRange(0.9f, 1.4f), size * RRange(0.6f, 1f), size * RRange(0.9f, 1.3f)));
                x.BigAt(p).Rock.Append(rock, mtx, Color.white);
                if (size > 1.2f) { WildBoulder(x.Cols, p, size); x.ColliderCount++; }
                x.Rocks++;
            }
            Physics.SyncTransforms();

            // ---- Bushes, gathered round the wood edges (some flowering in the Helix colours).
            attempts = 0;
            while (attempts++ < 9000 && x.Bushes < WildsBushTarget)
            {
                if (!WildsSample(x, out var lp)) continue;
                if (lp.y < gen.beachHeight + 0.2f || Slope(gen, lp) > 0.28f) continue;
                float forest = gen.WildForest(lp.x, lp.z);
                bool edge = forest > 0.12f && forest < 0.7f;
                if (!edge && R01() > 0.25f) continue;
                if (!WildsFree(x, lp, 1.6f, 0.8f, 0.5f, out Vector3 p)) continue;
                var b = x.BigAt(p).Trees;
                float s = RRange(0.45f, 0.95f);
                var top = Jitter(new Color(0.36f, 0.64f, 0.22f), 0.3f);
                var bottom = Jitter(new Color(0.07f, 0.26f, 0.18f), 0.25f);
                int lumps = 1 + _rng.Next(3);
                for (int i = 0; i < lumps; i++)
                {
                    var off = new Vector3(RRange(-0.5f, 0.5f), 0f, RRange(-0.5f, 0.5f)) * s;
                    b.Append(PM.Blob(RRange(0f, 80f), top, bottom, 0.25f, 1),
                        Matrix4x4.TRS(p + off + Vector3.up * s * 0.45f, Quaternion.Euler(0f, R01() * 360f, 0f), Vector3.one * s * RRange(0.8f, 1.1f)), Sway(0.35f));
                }
                if (R01() < 0.35f)
                {
                    var col = BaseCol((Base)_rng.Next(3));
                    for (int f = 0; f < 6; f++)
                    {
                        float fa = R01() * Mathf.PI * 2f;
                        var fp = p + new Vector3(Mathf.Cos(fa) * s * 0.75f, s * RRange(0.6f, 1.15f), Mathf.Sin(fa) * s * 0.75f);
                        b.Append(PM.Blob(f, col * 1.15f, col * 0.8f, 0.2f, 0), Matrix4x4.TRS(fp, Quaternion.identity, Vector3.one * 0.1f), Sway(0.35f));
                    }
                }
                x.Bushes++;
            }

            // ---- Ferns and mushrooms on the forest floor.
            attempts = 0;
            while (attempts++ < 30000 && x.Ferns < WildsFernTarget)
            {
                if (!WildsSample(x, out var lp)) continue;
                if (lp.y < gen.beachHeight + 0.4f || Slope(gen, lp) > 0.32f) continue;
                if (gen.WildForest(lp.x, lp.z) < 0.3f) continue;
                if (!WildsFree(x, lp, 1.3f, 0.5f, 0.35f, out Vector3 p)) continue;
                x.SmallAt(p).Ferns.Append(x.FernShapes[_rng.Next(x.FernShapes.Length)],
                    Matrix4x4.TRS(p - Vector3.up * 0.04f, Quaternion.Euler(0f, R01() * 360f, 0f), Vector3.one * RRange(0.8f, 1.35f)), Color.white);
                x.Ferns++;
            }
            attempts = 0;
            while (attempts++ < 20000 && x.Mushrooms < WildsMushroomTarget)
            {
                if (!WildsSample(x, out var lp)) continue;
                if (lp.y < gen.beachHeight + 0.4f || Slope(gen, lp) > 0.3f) continue;
                if (gen.WildForest(lp.x, lp.z) < 0.4f) continue;
                if (!WildsFree(x, lp, 1.2f, 0.5f, 0.25f, out Vector3 p)) continue;
                var sc = x.SmallAt(p);
                WildsMushrooms(sc.Detail, sc.Glow, p, R01() < 0.2f, 3 + _rng.Next(3));
                x.Mushrooms++;
            }

            // ---- Heather on the moors (low purple-flecked clumps).
            attempts = 0;
            var purple = new Color(0.62f, 0.36f, 0.62f);
            while (attempts++ < 25000 && x.Heather < WildsHeatherTarget)
            {
                if (!WildsSample(x, out var lp)) continue;
                if (lp.y < gen.beachHeight + 0.5f || Slope(gen, lp) > 0.3f) continue;
                if (gen.WildPaintWeight(lp.x, lp.z, 0) < 0.35f) continue;
                if (!WildsFree(x, lp, 1.2f, 0.5f, 0.3f, out Vector3 p)) continue;
                var b = x.SmallAt(p).Detail;
                float s = RRange(0.6f, 1.2f);
                var top = Jitter(new Color(0.42f, 0.30f, 0.40f), 0.2f);
                b.Append(PM.Blob(RRange(0f, 80f), top, new Color(0.16f, 0.22f, 0.12f), 0.3f, 1),
                    Matrix4x4.TRS(p + Vector3.up * 0.12f * s, Quaternion.Euler(0f, R01() * 360f, 0f), new Vector3(0.55f, 0.32f, 0.5f) * s), Sway(0.25f));
                for (int f = 0; f < 5; f++)
                {
                    var fp = p + new Vector3(RRange(-0.4f, 0.4f) * s, RRange(0.22f, 0.34f) * s, RRange(-0.4f, 0.4f) * s);
                    b.Append(PM.Blob(f, purple * 1.1f, purple * 0.8f, 0.2f, 0), Matrix4x4.TRS(fp, Quaternion.identity, Vector3.one * 0.07f * s), Sway(0.3f));
                }
                x.Heather++;
            }

            // ---- Wildflower clusters in the open meadows (more in the flowery ones).
            Color[] petals =
            {
                BaseCol(Base.A), BaseCol(Base.T), BaseCol(Base.C), new Color(0.98f, 0.97f, 0.92f), new Color(0.96f, 0.62f, 0.82f),
                new Color(0.98f, 0.85f, 0.30f), new Color(0.66f, 0.50f, 0.92f),
            };
            int clusters = 0;
            attempts = 0;
            while (attempts++ < 40000 && clusters < WildsFlowerClusters)
            {
                if (!WildsSample(x, out var lp)) continue;
                if (lp.y < gen.beachHeight + 0.4f || Slope(gen, lp) > 0.2f) continue;
                if (gen.WildForest(lp.x, lp.z) > 0.15f || gen.WildPaintWeight(lp.x, lp.z, 0) > 0.2f || gen.WildPaintWeight(lp.x, lp.z, 1) > 0.3f) continue;
                float bloom = Mathf.PerlinNoise(lp.x * 0.11f + 5f, lp.z * 0.11f + 9f) + gen.WildPaintWeight(lp.x, lp.z, 2) * 0.35f;
                if (R01() > Mathf.Lerp(0.08f, 1f, Mathf.InverseLerp(0.45f, 0.85f, bloom))) continue;
                if (!WildsFree(x, lp, 1.4f, 0.5f, 0f, out Vector3 p)) continue;
                var g = x.SmallAt(p).Ground;
                Color petal = petals[_rng.Next(petals.Length)];
                Vector3 n = Normal(gen, lp);
                Color stem = gen.ColourAt(lp, n) * 0.8f;
                int count = 4 + _rng.Next(4);
                for (int i = 0; i < count; i++)
                {
                    Vector3 fp = p + new Vector3(RRange(-0.6f, 0.6f), -0.02f, RRange(-0.6f, 0.6f));
                    g.Append(PM.Flower(petal, new Color(1f, 0.86f, 0.35f), stem, RRange(0.07f, 0.12f)), Matrix4x4.TRS(fp, Quaternion.Euler(0f, R01() * 360f, 0f), Vector3.one), Color.white);
                    x.Flowers++;
                }
                clusters++;
            }

            // ---- Grass tufts and the odd flower along the tracks (where the eye goes while walking).
            var tr = gen.wildTracks;
            for (int i = 0; tr != null && i + 1 < tr.Length; i++)
            {
                Vector2 a = tr[i], bq = tr[i + 1];
                if (float.IsNaN(a.x) || float.IsNaN(bq.x)) continue;
                float len = Vector2.Distance(a, bq);
                if (len < 0.5f) continue;
                Vector2 d = (bq - a) / len, perp = new Vector2(-d.y, d.x);
                for (float s = 0.8f; s < len; s += 1.6f)
                    for (int side = -1; side <= 1; side += 2)
                    {
                        if (R01() > 0.7f) continue;
                        Vector2 q = a + d * s + perp * (side * RRange(1.5f, 4.5f));
                        if (q.magnitude < gen.coreRadius + 2f) continue; // the old island keeps its own ground cover
                        float h = gen.HeightAt(q.x, q.y);
                        if (h < gen.beachHeight + 0.3f) continue;
                        var lp = new Vector3(q.x, h, q.y);
                        Vector3 n = Normal(gen, lp);
                        if (1f - n.y > 0.22f) continue;
                        if (!WildsFree(x, lp, 1.3f, 0.3f, 0f, out Vector3 p)) continue;
                        Color ground = gen.ColourAt(lp, n);
                        var g = x.SmallAt(p).Ground;
                        int tufts = 1 + _rng.Next(3);
                        for (int k = 0; k < tufts; k++)
                        {
                            var trot = Quaternion.FromToRotation(Vector3.up, Vector3.Lerp(Vector3.up, n, 0.5f)) * Quaternion.Euler(0f, R01() * 360f, 0f);
                            Vector3 tp = p + new Vector3(RRange(-0.4f, 0.4f), -0.03f, RRange(-0.4f, 0.4f));
                            g.Append(PM.GrassTuft(_rng, ground * 0.92f, Color.Lerp(ground * 1.22f, new Color(0.85f, 0.92f, 0.5f), 0.2f), 5 + _rng.Next(4), RRange(0.3f, 0.5f)),
                                Matrix4x4.TRS(tp, trot, Vector3.one * RRange(0.8f, 1.25f)), Color.white);
                            x.Tufts++;
                        }
                        if (R01() < 0.12f)
                        {
                            Color petal = petals[_rng.Next(petals.Length)];
                            g.Append(PM.Flower(petal, new Color(1f, 0.86f, 0.35f), ground * 0.8f, RRange(0.07f, 0.11f)),
                                Matrix4x4.TRS(p + new Vector3(RRange(-0.3f, 0.3f), -0.02f, RRange(-0.3f, 0.3f)), Quaternion.Euler(0f, R01() * 360f, 0f), Vector3.one), Color.white);
                            x.Flowers++;
                        }
                    }
            }
        }

        // =====================================================================
        // Life: fireflies, butterflies, birds
        // =====================================================================

        private static void WildsLife(WildsCtx x)
        {
            var P = x.P;
            var life = WildsArea(x, "Wild Life");

            // ---- Fireflies over the stream in the woods, and round the falls pool.
            Vector2 hollow = P.Woods;
            if (P.Stream.Count > 0)
            {
                float best = float.MaxValue;
                foreach (var q in P.Stream)
                {
                    float d = Vector2.Distance(q, P.Woods);
                    if (d < best) { best = d; hollow = q; }
                }
            }
            WildsFireflies(x, life, "Fireflies (North Woods)", hollow, 26, 9f);
            if (P.HasFalls) WildsFireflies(x, life, "Fireflies (Highland Falls)", P.Pool, 12, 5f);

            // ---- Butterflies over the meadows and the moor.
            var wingMesh = SaveMesh(PM.Blob(2f, Color.white, Color.white * 0.85f, 0.05f, 1).ToMesh("WildsButterflyWing"), "WildsButterflyWing");
            Vector2[] meadows =
            {
                P.Ridge + P.RidgeEntryDir * 12f, new Vector2(68f, 8f), new Vector2(-84f, -14f), new Vector2(-56f, 104f),
                P.Ruins + P.RuinsEntryDir * 22f, P.Woods + new Vector2(28f, -24f),
            };
            for (int f = 0; f < meadows.Length; f++)
            {
                Vector3 ground = WildsG(x, meadows[f]);
                var flock = new GameObject("Butterflies").transform;
                flock.SetParent(life, false);
                var bf = flock.gameObject.AddComponent<AmbientFlock>();
                bf.kind = AmbientFlock.Kind.Butterfly;
                bf.center = ground;
                bf.radius = 4f; bf.height = 0.9f; bf.speed = 1.3f;
                bf.flapRate = 7f; bf.flapAngle = 65f;
                for (int i = 0; i < 3; i++)
                {
                    var b = new GameObject("Butterfly").transform;
                    b.SetParent(flock, false);
                    b.position = ground + Vector3.up;
                    var mat = x.M.Butterfly[(f + i) % x.M.Butterfly.Length];
                    MeshObj("Body", b, wingMesh, x.M.Creature, Vector3.zero, Quaternion.identity, new Vector3(0.015f, 0.015f, 0.06f), isStatic: false);
                    foreach (float sx in new[] { -1f, 1f })
                    {
                        var pivot = new GameObject(sx < 0 ? "WingL" : "WingR").transform;
                        pivot.SetParent(b, false);
                        MeshObj("Wing", pivot, wingMesh, mat, new Vector3(sx * 0.055f, 0f, 0f), Quaternion.identity, new Vector3(0.055f, 0.006f, 0.05f), isStatic: false);
                    }
                    x.Butterflies++;
                }
            }

            // ---- Small birds wheeling over the ridge and the woods.
            var body = SaveMesh(PM.Blob(3f, new Color(0.40f, 0.30f, 0.22f), new Color(0.80f, 0.72f, 0.60f), 0.08f, 1).ToMesh("WildsBirdBody"), "WildsBirdBody");
            var beak = SaveMesh(PM.Spike(0.02f, 0.08f, new Color(0.9f, 0.7f, 0.3f), new Color(0.85f, 0.6f, 0.25f), 4).ToMesh("WildsBirdBeak"), "WildsBirdBeak");
            var wingB = new B();
            wingB.Append(PM.Box(new Vector3(0.30f, 0.015f, 0.12f), new Color(0.36f, 0.27f, 0.20f), new Color(0.30f, 0.22f, 0.17f)), Matrix4x4.Translate(new Vector3(0.15f, 0f, 0f)), Color.white);
            wingB.Append(PM.Box(new Vector3(0.10f, 0.016f, 0.09f), new Color(0.16f, 0.13f, 0.12f), new Color(0.14f, 0.12f, 0.11f)), Matrix4x4.Translate(new Vector3(0.34f, 0f, -0.01f)), Color.white);
            var wing = SaveMesh(wingB.ToMesh("WildsBirdWing"), "WildsBirdWing");
            (Vector2 at, float radius, float height)[] flocks = { (P.Ridge, 24f, 12f), (P.Woods, 32f, 22f) };
            foreach (var (at, radius, height) in flocks)
            {
                var flockT = new GameObject("Songbirds").transform;
                flockT.SetParent(life, false);
                var af = flockT.gameObject.AddComponent<AmbientFlock>();
                af.kind = AmbientFlock.Kind.Gull; // the wheeling flight; no perches given
                af.center = WildsG(x, at);
                af.radius = radius; af.height = height; af.speed = 6f;
                af.flapRate = 4.5f; af.flapAngle = 40f;
                for (int i = 0; i < 5; i++)
                {
                    var g = new GameObject("Bird").transform;
                    g.SetParent(flockT, false);
                    MeshObj("Body", g, body, x.M.Creature, Vector3.zero, Quaternion.identity, new Vector3(0.07f, 0.06f, 0.17f), isStatic: false);
                    MeshObj("Head", g, body, x.M.Creature, new Vector3(0f, 0.035f, 0.15f), Quaternion.identity, Vector3.one * 0.05f, isStatic: false);
                    MeshObj("Beak", g, beak, x.M.Creature, new Vector3(0f, 0.03f, 0.2f), Quaternion.Euler(90f, 0f, 0f), Vector3.one, isStatic: false);
                    foreach (float sx in new[] { -1f, 1f })
                    {
                        var pivot = new GameObject(sx < 0 ? "WingL" : "WingR").transform;
                        pivot.SetParent(g, false);
                        pivot.localPosition = new Vector3(sx * 0.04f, 0.015f, 0.01f);
                        MeshObj("Wing", pivot, wing, x.M.Creature, Vector3.zero, Quaternion.identity, new Vector3(sx, 1f, 1f), isStatic: false);
                    }
                    foreach (var r in g.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = ShadowCastingMode.Off;
                    x.Birds++;
                }
            }
        }

        private static void WildsFireflies(WildsCtx x, Transform parent, string name, Vector2 at, int count, float spread)
        {
            var root = new GameObject(name).transform;
            root.SetParent(parent, false);
            root.position = WildsG(x, at);
            var glade = root.gameObject.AddComponent<GodsRhythm.Game.DarachGlade>(); // drifting, blinking fireflies
            glade.activeRange = 70f;
            var flies = new List<Transform>();
            for (int k = 0; k < count; k++)
            {
                float a = R01() * Mathf.PI * 2f, r = RRange(0.5f, spread);
                Vector3 p = WildsG(x, at + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r) + Vector3.up * RRange(0.6f, 2.6f);
                var t = MeshObj("Firefly", root, x.K.FireflyMesh, x.K.Firefly, p - root.position, Quaternion.identity, Vector3.one, isStatic: false);
                t.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
                flies.Add(t);
            }
            glade.fireflies = flies.ToArray();
            root.gameObject.AddComponent<CullOverride>().distance = 60f;
            x.Fireflies += count;
        }

        // =====================================================================
        // Signposts
        // =====================================================================

        private static void WildsSigns(WildsCtx x)
        {
            var gen = x.Gen;
            var signs = WildsArea(x, "Signposts");
            foreach (var s in x.P.Signs)
            {
                Vector2 al = s.Along.sqrMagnitude > 1e-4f ? s.Along.normalized : Vector2.up;
                Vector2 side = new Vector2(-al.y, al.x);
                Vector2 at = s.At + side * 2.6f;
                if (Mathf.Min(gen.PathDistance(at), gen.TrackDistance(at)) < 1.8f) at = s.At - side * 2.6f;
                SnowSignpost(signs, WildsG(x, at), new Vector3(al.x, 0f, al.y), s.Text, s.Message, x.K.Wood, x.M, false, s.Name);
                x.Signs++;
                x.ColliderCount++;
            }
        }
    }
}

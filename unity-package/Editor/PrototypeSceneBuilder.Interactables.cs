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
    // Interactables module: clay pots, barrels and crates to smash around the village and the dock;
    // two treasure chests on the home island (on top of the ledge course, and hidden behind the Song
    // Tree); and Shrine Isle, a second island ~400 m north-east with a beach, palms, a dock and a
    // song-pillar shrine whose puzzle unseals a chest holding a Heart Container.
    public static partial class PrototypeSceneBuilder
    {
        /// <summary>Shrine Isle: bearing 40 degrees (from +x towards +z), 400 m from the home island origin
        /// (Layout). ~190 m from the nearest sea stack (Twin Needle at 64 degrees / 470 m).</summary>
        private const float InteractablesIsleBearing = LayoutShrineBearing, InteractablesIsleDistance = LayoutShrineDistance;

        private sealed class InteractablesKit
        {
            public Material Clay, ClayShard, ClayShardDark, Chip, ChipDark, Gold, Glow, StoneDark;
            public Mesh PotShard, Splinter, ShortSplinter, PotTall, PotRound;
            public PickupSettings Pickups;
        }

        static partial void BuildInteractables(IslandGenerator gen, Transform island, Mats m, GameObject systems)
        {
            // Own random stream (restored afterwards), so this module doesn't reshuffle the ones after it.
            var savedRng = _rng;
            _rng = new System.Random(4242);
            try
            {
                var kit = InteractablesMakeKit(m, systems);
                var root = new GameObject("Interactables").transform;
                InteractablesBreakables(gen, island, m, kit, root);
                InteractablesHomeChests(gen, island, m, kit, root);
                InteractablesShrineIsle(m, kit);
            }
            finally
            {
                _rng = savedRng;
            }
        }

        // ------------------------------------------------------------------ materials and meshes

        private static InteractablesKit InteractablesMakeKit(Mats m, GameObject systems)
        {
            var k = new InteractablesKit();
            k.Pickups = systems != null ? systems.GetComponent<PickupSettings>() : null;

            k.Clay = Mats.Toon("ClayPot", Color.white, vertexColor: true);
            Mats.SetColor(k.Clay, "_ShadeColor", new Color(0.7f, 0.58f, 0.66f));
            Mats.SetColor(k.Clay, "_OutlineColor", new Color(0.22f, 0.09f, 0.05f));
            Mats.Paint(k.Clay, 0.1f, 1.4f);
            // Debris: plain tinted colours (no vertex colour), no outline (tiny pieces would read as black specks).
            k.ClayShard = Mats.Toon("ClayShard", new Color(0.84f, 0.47f, 0.28f), outline: false);
            k.ClayShardDark = Mats.Toon("ClayShardDark", new Color(0.6f, 0.31f, 0.2f), outline: false);
            k.Chip = Mats.Toon("WoodChip", new Color(0.76f, 0.54f, 0.33f), outline: false);
            k.ChipDark = Mats.Toon("WoodChipDark", new Color(0.47f, 0.32f, 0.22f), outline: false);

            k.Gold = Mats.Toon("ChestGold", new Color(0.98f, 0.78f, 0.32f));
            Mats.SetColor(k.Gold, "_ShadeColor", new Color(0.72f, 0.48f, 0.3f));
            Mats.SetColor(k.Gold, "_SpecColor", new Color(1f, 0.96f, 0.82f));
            Mats.SetFloat(k.Gold, "_SpecSize", 0.1f);
            Mats.SetFloat(k.Gold, "_RimStrength", 0.4f);

            k.Glow = Mats.Make("ChestGlow", "GodsRhythm/HelixGlow", "Universal Render Pipeline/Unlit", new Color(1f, 0.78f, 0.4f));
            Mats.SetFloat(k.Glow, "_PulseAmount", 0.15f);
            Mats.SetFloat(k.Glow, "_PulseSpeed", 3f);
            Mats.SetFloat(k.Glow, "_Intensity", 1.1f);

            k.StoneDark = Mats.Toon("ShrineStoneDark", new Color(0.56f, 0.56f, 0.62f));
            Mats.Paint(k.StoneDark, 0.16f, 0.5f);

            var shard = new B();
            shard.Append(PM.Rock(3f, Color.white, Color.white, 0.45f), Matrix4x4.Scale(new Vector3(0.11f, 0.035f, 0.085f)), Color.white);
            k.PotShard = SaveMesh(shard.ToMesh("PotShard"), "PotShard");
            k.Splinter = SaveMesh(PM.Box(new Vector3(0.05f, 0.04f, 0.26f), Color.white, Color.white).ToMesh("Splinter"), "Splinter");
            k.ShortSplinter = SaveMesh(PM.Box(new Vector3(0.09f, 0.035f, 0.14f), Color.white, Color.white).ToMesh("SplinterShort"), "SplinterShort");

            var light = new Color(0.88f, 0.53f, 0.32f);
            var mid = new Color(0.76f, 0.43f, 0.26f);
            var dark = new Color(0.58f, 0.31f, 0.2f);
            var inside = new Color(0.2f, 0.11f, 0.08f);
            var bandA = BaseCol(Base.C) * 0.95f; bandA.a = 1f;
            var bandB = BaseCol(Base.A) * 0.95f; bandB.a = 1f;
            k.PotTall = SaveMesh(InteractablesLathe("PotTall", new[]
            {
                new Vector2(0.13f, 0f), new Vector2(0.20f, 0.02f), new Vector2(0.26f, 0.10f), new Vector2(0.295f, 0.22f),
                new Vector2(0.30f, 0.255f), new Vector2(0.30f, 0.265f), new Vector2(0.297f, 0.335f), new Vector2(0.295f, 0.345f),
                new Vector2(0.27f, 0.44f), new Vector2(0.20f, 0.53f), new Vector2(0.13f, 0.59f), new Vector2(0.12f, 0.64f),
                new Vector2(0.16f, 0.68f), new Vector2(0.155f, 0.71f), new Vector2(0.11f, 0.70f), new Vector2(0.09f, 0.64f),
            }, new[]
            {
                dark, dark, mid, light, light, bandA, bandA, light, light, light, mid, mid, light, light, dark, inside,
            }, 14, inside), "PotTall");
            k.PotRound = SaveMesh(InteractablesLathe("PotRound", new[]
            {
                new Vector2(0.12f, 0f), new Vector2(0.22f, 0.02f), new Vector2(0.31f, 0.10f), new Vector2(0.35f, 0.20f),
                new Vector2(0.352f, 0.215f), new Vector2(0.35f, 0.27f), new Vector2(0.345f, 0.285f), new Vector2(0.30f, 0.38f),
                new Vector2(0.20f, 0.45f), new Vector2(0.15f, 0.47f), new Vector2(0.17f, 0.51f), new Vector2(0.16f, 0.535f),
                new Vector2(0.12f, 0.525f), new Vector2(0.10f, 0.49f),
            }, new[]
            {
                dark, dark, mid, light, bandB, bandB, light, light, light, mid, light, light, dark, inside,
            }, 14, inside), "PotRound");
            return k;
        }

        /// <summary>
        /// A closed solid of revolution from a (radius, height) profile running bottom to top, one colour
        /// per ring, with flat caps (the top cap is the dark inside of the mouth).
        /// </summary>
        private static Mesh InteractablesLathe(string name, Vector2[] profile, Color[] cols, int sides, Color topCap)
        {
            var b = new B();
            int rings = profile.Length;
            for (int j = 0; j < rings; j++)
                for (int i = 0; i < sides; i++)
                {
                    float a = i / (float)sides * Mathf.PI * 2f;
                    var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                    b.Add(dir * profile[j].x + Vector3.up * profile[j].y, dir, cols[j]);
                }
            // Side quads, clockwise from outside (Unity's front face).
            for (int j = 0; j + 1 < rings; j++)
                for (int i = 0; i < sides; i++)
                {
                    int i1 = (i + 1) % sides;
                    int qa = j * sides + i, qb = j * sides + i1, qc = (j + 1) * sides + i, qd = (j + 1) * sides + i1;
                    b.Tri(qa, qc, qd);
                    b.Tri(qa, qd, qb);
                }
            // Bottom cap (faces down).
            int cb = b.Add(new Vector3(0f, profile[0].y, 0f), Vector3.down, cols[0]);
            int r0 = b.V.Count;
            for (int i = 0; i < sides; i++)
            {
                float a = i / (float)sides * Mathf.PI * 2f;
                b.Add(new Vector3(Mathf.Cos(a) * profile[0].x, profile[0].y, Mathf.Sin(a) * profile[0].x), Vector3.down, cols[0]);
            }
            for (int i = 0; i < sides; i++) b.Tri(cb, r0 + i, r0 + (i + 1) % sides);
            // Top cap (faces up).
            var last = profile[rings - 1];
            int ct = b.Add(new Vector3(0f, last.y, 0f), Vector3.up, topCap);
            int rt = b.V.Count;
            for (int i = 0; i < sides; i++)
            {
                float a = i / (float)sides * Mathf.PI * 2f;
                b.Add(new Vector3(Mathf.Cos(a) * last.x, last.y, Mathf.Sin(a) * last.x), Vector3.up, topCap);
            }
            for (int i = 0; i < sides; i++) b.Tri(ct, rt + (i + 1) % sides, rt + i);
            var mesh = b.ToMesh(name);
            mesh.RecalculateNormals(); // smooth sides; the caps have their own vertices so they stay flat
            mesh.RecalculateBounds();
            return mesh;
        }

        // ------------------------------------------------------------------ breakables

        private static void InteractablesBreakables(IslandGenerator gen, Transform island, Mats m, InteractablesKit kit, Transform root)
        {
            var parent = new GameObject("Breakables").transform;
            parent.SetParent(root, false);

            // Village: by the cottages and along the paths, clear of the static props and the walkways.
            (Vector2 at, BreakableKind kind, bool tall)[] village =
            {
                (new Vector2(-2.4f, -33.6f), BreakableKind.Pot, true),
                (new Vector2(3.8f, -28.4f), BreakableKind.Pot, false),
                (new Vector2(9.4f, -29.6f), BreakableKind.Pot, true),
                (new Vector2(-9.0f, -29.8f), BreakableKind.Barrel, false),
                (new Vector2(-15.5f, -28.6f), BreakableKind.Crate, false),
                (new Vector2(3.0f, -25.6f), BreakableKind.Pot, false),
            };
            foreach (var (at, kind, tall) in village)
                InteractablesBreakable(parent, kind, tall, Ground(gen, island, new Vector3(at.x, 0f, at.y)), m, kit);

            // Dock: a little stack of cargo on the sand just before the planks.
            Vector3 shore = HomeDockShore(gen, island);
            // Offsets in the dock's frame: x seaward along the dock, y to its left.
            Vector3 inland = island.InverseTransformDirection(-HomeDockDir(island));
            (Vector2 off, BreakableKind kind, bool tall)[] dock =
            {
                (new Vector2(-3.6f, 1.7f), BreakableKind.Barrel, false),
                (new Vector2(-4.3f, -1.9f), BreakableKind.Crate, false),
                (new Vector2(-3.4f, -2.9f), BreakableKind.Pot, true),
            };
            foreach (var (off, kind, tall) in dock)
            {
                var lp = island.InverseTransformPoint(shore + HomeDockOffset(island, off.x, 0f, off.y));
                lp.y = 0f;
                // Step inland until it stands on dry sand.
                for (int t = 0; t < 8 && gen.HeightAt(lp.x, lp.z) < 0.25f; t++) lp += inland * 0.8f;
                InteractablesBreakable(parent, kind, tall, Ground(gen, island, lp), m, kit);
            }
        }

        private static Breakable InteractablesBreakable(Transform parent, BreakableKind kind, bool tall, Vector3 p, Mats m, InteractablesKit kit)
        {
            var go = new GameObject(kind == BreakableKind.Pot ? "Clay Pot" : kind == BreakableKind.Barrel ? "Barrel (breakable)" : "Crate (breakable)");
            go.transform.SetParent(parent, true);
            go.transform.position = p;
            go.transform.rotation = Quaternion.Euler(0f, R01() * 360f, 0f);
            var visual = new GameObject("Visual").transform;
            visual.SetParent(go.transform, false);
            Reserve(p, 0.8f);

            var br = go.AddComponent<Breakable>();
            br.kind = kind;
            br.visual = visual;
            switch (kind)
            {
                case BreakableKind.Pot:
                {
                    MeshObj("Pot", visual, tall ? kit.PotTall : kit.PotRound, kit.Clay, Vector3.zero, Quaternion.identity,
                        Vector3.one * RRange(0.92f, 1.08f), isStatic: false);
                    var col = go.AddComponent<CapsuleCollider>();
                    col.radius = tall ? 0.3f : 0.34f;
                    col.height = tall ? 0.72f : 0.68f;
                    col.center = new Vector3(0f, col.height * 0.5f, 0f);
                    br.debrisMeshes = new[] { kit.PotShard };
                    br.debrisMaterials = new[] { kit.ClayShard, kit.ClayShardDark, kit.ClayShard };
                    br.debrisCount = 11;
                    br.centreHeight = tall ? 0.36f : 0.28f;
                    br.radius = col.radius;
                    br.heartChance = 0.45f;
                    br.shardChance = 0.22f;
                    break;
                }
                case BreakableKind.Barrel:
                {
                    Prim(PrimitiveType.Cylinder, "Staves", visual, new Vector3(0f, 0.45f, 0f), new Vector3(0.62f, 0.45f, 0.62f), m.Wood);
                    foreach (float y in new[] { 0.16f, 0.74f })
                        Prim(PrimitiveType.Cylinder, "Hoop", visual, new Vector3(0f, y, 0f), new Vector3(0.66f, 0.035f, 0.66f), m.WoodDark);
                    Prim(PrimitiveType.Cylinder, "Lid", visual, new Vector3(0f, 0.905f, 0f), new Vector3(0.54f, 0.01f, 0.54f), m.WoodDark);
                    var col = go.AddComponent<CapsuleCollider>();
                    col.radius = 0.31f;
                    col.height = 0.92f;
                    col.center = new Vector3(0f, 0.46f, 0f);
                    br.debrisMeshes = new[] { kit.Splinter, kit.ShortSplinter };
                    br.debrisMaterials = new[] { kit.Chip, kit.Chip, kit.ChipDark };
                    br.debrisCount = 12;
                    br.centreHeight = 0.45f;
                    br.radius = 0.32f;
                    br.heartChance = 0.35f;
                    br.shardChance = 0.25f;
                    break;
                }
                default:
                {
                    Prim(PrimitiveType.Cube, "Crate", visual, new Vector3(0f, 0.32f, 0f), Vector3.one * 0.64f, m.Wood);
                    for (int i = 0; i < 4; i++)
                    {
                        float sx = (i & 1) == 0 ? -1f : 1f, sz = (i & 2) == 0 ? -1f : 1f;
                        Prim(PrimitiveType.Cube, "Edge", visual, new Vector3(sx * 0.31f, 0.32f, sz * 0.31f), new Vector3(0.07f, 0.66f, 0.07f), m.WoodDark);
                    }
                    Prim(PrimitiveType.Cube, "Band", visual, new Vector3(0f, 0.32f, 0f), new Vector3(0.66f, 0.08f, 0.66f), m.WoodDark);
                    var col = go.AddComponent<BoxCollider>();
                    col.size = new Vector3(0.66f, 0.66f, 0.66f);
                    col.center = new Vector3(0f, 0.33f, 0f);
                    br.debrisMeshes = new[] { kit.Splinter, kit.ShortSplinter };
                    br.debrisMaterials = new[] { kit.Chip, kit.ChipDark };
                    br.debrisCount = 12;
                    br.centreHeight = 0.33f;
                    br.radius = 0.34f;
                    br.heartChance = 0.35f;
                    br.shardChance = 0.25f;
                    break;
                }
            }
            return br;
        }

        // ------------------------------------------------------------------ chests on the home island

        private static void InteractablesHomeChests(IslandGenerator gen, Transform island, Mats m, InteractablesKit kit, Transform root)
        {
            var parent = new GameObject("Treasure Chests").transform;
            parent.SetParent(root, false);

            // 1. On top of the last ("too high 2.6 m") block of the ledge course, reached by jump-grabbing up
            // from the 1.5 m block. Same footprint measurement as BuildLedgeCourse, so it sits on the top face.
            Vector3 ledgeStart = Ground(gen, island, new Vector3(14f, 0f, -20f));
            var local = island.InverseTransformPoint(ledgeStart) + new Vector3(4 * 3.2f, 0f, 0f);
            float hi = float.MinValue;
            for (int cx = -1; cx <= 1; cx++)
                for (int cz = -1; cz <= 1; cz++)
                    hi = Mathf.Max(hi, gen.HeightAt(local.x + cx * 1.2f, local.z + cz * 1.2f));
            // Towards the far (east) side of the block, facing west where Asa climbs up.
            Vector3 ledgeTop = island.TransformPoint(new Vector3(local.x + 0.6f, hi + 2.6f, local.z));
            InteractablesChest(parent, "ledge-top", ledgeTop, Quaternion.LookRotation(Vector3.left), ChestContents.SongShards, 5, false, m, kit, plinth: false);

            // 2. Hidden behind the Song Tree (north of it, out of sight from the path), tucked between bushes.
            Vector3 treeChest = Ground(gen, island, new Vector3(2.4f, 0f, -2.1f));
            var chest = InteractablesChest(parent, "song-tree", treeChest, Quaternion.LookRotation(Vector3.forward), ChestContents.SongShards, 8, false, m, kit, plinth: true);
            var bushes = new B();
            foreach (float sx in new[] { -1f, 1f })
            {
                var top = Jitter(new Color(0.42f, 0.7f, 0.26f), 0.2f);
                bushes.Append(PM.Blob(RRange(0f, 50f), top, new Color(0.1f, 0.32f, 0.22f)),
                    Matrix4x4.TRS(new Vector3(sx * 1.05f, 0.25f, -0.15f), Quaternion.Euler(0f, RRange(0f, 360f), 0f), new Vector3(0.62f, 0.55f, 0.6f)), Sway(0.3f));
                bushes.Append(PM.Blob(RRange(0f, 50f), top * 0.95f, new Color(0.1f, 0.3f, 0.22f)),
                    Matrix4x4.TRS(new Vector3(sx * 0.75f, 0.2f, -0.55f), Quaternion.Euler(0f, RRange(0f, 360f), 0f), new Vector3(0.45f, 0.42f, 0.45f)), Sway(0.3f));
            }
            MeshObj("Chest Bushes", chest.transform.parent, SaveMesh(bushes.ToMesh("ChestBushes"), "ChestBushes"), m.Foliage,
                chest.transform.position - Vector3.up * 0.25f, chest.transform.rotation, Vector3.one);
        }

        /// <summary>
        /// Builds a treasure chest (forward = local +Z, the latch side) standing at pos. With a plinth it sits on
        /// a half-buried stone slab, which levels it on sloping ground.
        /// </summary>
        private static TreasureChest InteractablesChest(Transform parent, string id, Vector3 pos, Quaternion rot, ChestContents contents,
            int shards, bool locked, Mats m, InteractablesKit kit, bool plinth)
        {
            if (plinth)
            {
                var slab = Prim(PrimitiveType.Cube, "Chest Plinth", parent, pos + Vector3.up * -0.2f, new Vector3(1.5f, 0.5f, 1.15f), m.Stone, collider: true);
                slab.rotation = rot;
                pos += Vector3.up * 0.05f;
            }
            Reserve(pos, 2f);

            const float W = 1.0f, D = 0.68f, H = 0.5f;
            var go = new GameObject("Treasure Chest (" + id + ")");
            go.transform.SetParent(parent, true);
            go.transform.SetPositionAndRotation(pos, rot);
            var t = go.transform;

            // Body: planked box with dark bands, gold corners, base rim and latch plate.
            Prim(PrimitiveType.Cube, "Body", t, new Vector3(0f, H * 0.5f, 0f), new Vector3(W, H, D), m.Wood);
            foreach (float y in new[] { 0.14f, 0.36f })
                Prim(PrimitiveType.Cube, "Band", t, new Vector3(0f, y, 0f), new Vector3(W + 0.02f, 0.05f, D + 0.02f), m.WoodDark);
            for (int i = 0; i < 4; i++)
            {
                float sx = (i & 1) == 0 ? -1f : 1f, sz = (i & 2) == 0 ? -1f : 1f;
                Prim(PrimitiveType.Cube, "Corner", t, new Vector3(sx * W * 0.5f, H * 0.5f, sz * D * 0.5f), new Vector3(0.09f, H + 0.01f, 0.09f), kit.Gold);
            }
            Prim(PrimitiveType.Cube, "Rim", t, new Vector3(0f, 0.03f, 0f), new Vector3(W + 0.06f, 0.06f, D + 0.06f), kit.Gold);
            Prim(PrimitiveType.Cube, "Latch Plate", t, new Vector3(0f, H - 0.08f, D * 0.5f + 0.02f), new Vector3(0.16f, 0.18f, 0.04f), kit.Gold);

            // Lid on a hinge along the back top edge: a planked slab with a rounded top and gold straps.
            var lid = new GameObject("Lid Pivot").transform;
            lid.SetParent(t, false);
            lid.localPosition = new Vector3(0f, H, -D * 0.5f);
            Prim(PrimitiveType.Cube, "Lid", lid, new Vector3(0f, 0.07f, D * 0.5f), new Vector3(W + 0.04f, 0.14f, D + 0.04f), m.Wood);
            var round = Prim(PrimitiveType.Cylinder, "Lid Round", lid, new Vector3(0f, 0.14f, D * 0.5f), new Vector3(0.26f, (W + 0.04f) * 0.5f, D + 0.04f), m.Wood);
            round.localRotation = Quaternion.Euler(0f, 0f, 90f);
            foreach (float sx in new[] { -0.32f, 0.32f })
            {
                var strap = Prim(PrimitiveType.Cylinder, "Strap", lid, new Vector3(sx, 0.14f, D * 0.5f), new Vector3(0.285f, 0.04f, D + 0.075f), kit.Gold);
                strap.localRotation = Quaternion.Euler(0f, 0f, 90f);
                Prim(PrimitiveType.Cube, "Strap Side", lid, new Vector3(sx, 0.07f, D * 0.5f), new Vector3(0.08f, 0.15f, D + 0.06f), kit.Gold);
            }
            Prim(PrimitiveType.Cube, "Lid Latch", lid, new Vector3(0f, 0.03f, D + 0.035f), new Vector3(0.13f, 0.12f, 0.04f), kit.Gold);

            // Light that spills out when it opens.
            var glow = Prim(PrimitiveType.Sphere, "Glow", t, new Vector3(0f, H + 0.02f, 0f), new Vector3(W * 0.85f, 0.32f, D * 0.8f), kit.Glow);
            glow.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            var beam = Prim(PrimitiveType.Cylinder, "Light Beam", t, new Vector3(0f, H + 1.1f, 0f), new Vector3(0.55f, 1.1f, 0.45f), kit.Glow);
            beam.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            var lightGo = new GameObject("Chest Light");
            lightGo.transform.SetParent(t, false);
            lightGo.transform.localPosition = new Vector3(0f, H + 0.5f, 0.1f);
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Point;
            light.range = 5f;
            light.intensity = 0f;
            light.color = new Color(1f, 0.85f, 0.55f);
            light.shadows = LightShadows.None;

            // The treasure, hidden inside until it rises out.
            var item = new GameObject("Treasure").transform;
            item.SetParent(t, false);
            item.localPosition = new Vector3(0f, H - 0.15f, 0f);
            InteractablesTreasureModel(item, contents, kit);

            // A knot of silence binding the lid shut (locked chests only).
            Transform seal = null;
            if (locked)
            {
                seal = new GameObject("Silence Seal").transform;
                seal.SetParent(t, false);
                seal.localPosition = new Vector3(0f, H - 0.02f, D * 0.5f + 0.1f);
                Prim(PrimitiveType.Sphere, "Seal Core", seal, Vector3.zero, Vector3.one * 0.2f, m.OrbCore);
                var halo = Prim(PrimitiveType.Sphere, "Seal Halo", seal, Vector3.zero, Vector3.one * 0.48f, m.OrbHalo);
                halo.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
                var band = Prim(PrimitiveType.Cylinder, "Seal Band", seal, new Vector3(0f, 0f, -(D * 0.5f + 0.1f)), new Vector3(W + 0.12f, 0.025f, D + 0.12f), m.OrbHalo);
                band.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            }

            var box = go.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, 0.34f, 0f);
            box.size = new Vector3(W + 0.08f, 0.68f, D + 0.08f);

            var chest = go.AddComponent<TreasureChest>();
            chest.chestId = id;
            chest.contents = contents;
            chest.shardCount = shards;
            chest.locked = locked;
            chest.lidPivot = lid;
            chest.glow = glow;
            chest.beam = beam;
            chest.glowLight = light;
            chest.item = item;
            chest.seal = seal;
            return chest;
        }

        private static void InteractablesTreasureModel(Transform item, ChestContents contents, InteractablesKit kit)
        {
            var ps = kit.Pickups;
            if (contents == ChestContents.HeartContainer)
            {
                // A big heart in a rosy glow.
                if (ps != null && ps.heartMesh != null && ps.heartMaterial != null)
                {
                    var heart = MeshObj("Heart Container", item, ps.heartMesh, ps.heartMaterial, Vector3.zero, Quaternion.identity, Vector3.one * 0.42f, isStatic: false);
                    heart.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
                }
                else Prim(PrimitiveType.Sphere, "Heart Container", item, Vector3.zero, Vector3.one * 0.6f, kit.Gold);
                if (ps != null && ps.haloMesh != null && ps.heartHaloMaterial != null)
                {
                    var halo = MeshObj("Halo", item, ps.haloMesh, ps.heartHaloMaterial, Vector3.zero, Quaternion.identity, Vector3.one * 1.3f, isStatic: false);
                    halo.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
                }
                return;
            }
            // A little cluster of song shards.
            for (int i = 0; i < 3; i++)
            {
                float a = i / 3f * Mathf.PI * 2f;
                var at = new Vector3(Mathf.Cos(a) * 0.14f, i == 0 ? 0.08f : 0f, Mathf.Sin(a) * 0.14f);
                var tilt = Quaternion.Euler(Mathf.Sin(a) * 18f, 0f, -Mathf.Cos(a) * 18f);
                if (ps != null && ps.shardMesh != null && ps.shardMaterial != null)
                {
                    var s = MeshObj("Shard", item, ps.shardMesh, ps.shardMaterial, at, tilt, Vector3.one * 0.26f, isStatic: false);
                    s.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
                }
                else Prim(PrimitiveType.Cube, "Shard", item, at, Vector3.one * 0.2f, kit.Glow);
            }
            if (ps != null && ps.haloMesh != null && ps.shardHaloMaterial != null)
            {
                var halo = MeshObj("Halo", item, ps.haloMesh, ps.shardHaloMaterial, Vector3.zero, Quaternion.identity, Vector3.one * 1.1f, isStatic: false);
                halo.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            }
        }

        // ------------------------------------------------------------------ Shrine Isle

        private static void InteractablesShrineIsle(Mats m, InteractablesKit kit)
        {
            float bearing = InteractablesIsleBearing * Mathf.Deg2Rad;
            Vector3 centre = new Vector3(Mathf.Cos(bearing), 0f, Mathf.Sin(bearing)) * InteractablesIsleDistance;
            Vector3 toHome = new Vector3(-centre.x, 0f, -centre.z).normalized; // the dock faces the home island
            Vector3 away = -toHome;
            Vector3 right = Vector3.Cross(Vector3.up, away).normalized;

            // ---- The island: a low, round, sandy-edged hill.
            var isle = new GameObject("Shrine Isle");
            isle.transform.position = centre;
            var gen2 = isle.AddComponent<IslandGenerator>();
            gen2.seed = 23;
            gen2.radius = LayoutShrineRadius;
            gen2.peakHeight = 8f;
            gen2.beachHeight = 1.0f;
            gen2.terraces = 0;
            gen2.resolution = 160; // ~1.1 m grid
            Vector3 shoreWorld = FindShore(gen2, isle.transform, toHome);
            Vector3 shoreLocal = shoreWorld - centre;
            Vector2 s2 = new Vector2(shoreLocal.x, shoreLocal.z);
            Vector2 inward = -s2.normalized;
            gen2.pathPoints = new[] { s2 + inward * 2f, s2 * 0.55f, s2 * 0.3f };
            gen2.pathWidth = 1.5f;
            isle.GetComponent<MeshRenderer>().sharedMaterial = m.Island;
            gen2.Generate();
            var isleMesh = isle.GetComponent<MeshFilter>().sharedMesh;
            SaveAsset(isleMesh, Root + "/Meshes/ShrineIsle.asset");
            isle.GetComponent<MeshCollider>().sharedMesh = isleMesh;
            isle.isStatic = true;
            var zone = isle.AddComponent<SongZone>();
            zone.zoneId = "shrine-isle";
            zone.startingSong = 0.35f;
            zone.radius = gen2.radius * 1.5f;

            // Calm water around it, like the home island.
            var ocean = Object.FindFirstObjectByType<OceanSystem>();
            if (ocean != null)
            {
                var calm = new List<Transform>();
                if (ocean.calmPoints != null) calm.AddRange(ocean.calmPoints);
                // Radii line up with the points (0 = the ocean's default radius).
                var radii = new List<float>();
                if (ocean.calmRadii != null) radii.AddRange(ocean.calmRadii);
                while (radii.Count < calm.Count) radii.Add(0f);
                if (radii.Count > calm.Count) radii.RemoveRange(calm.Count, radii.Count - calm.Count);
                calm.Add(isle.transform);
                radii.Add(LayoutShrineCalmRadius);
                ocean.calmPoints = calm.ToArray();
                ocean.calmRadii = radii.ToArray();
                EditorUtility.SetDirty(ocean);
            }

            Vector3 G(Vector3 local) => isle.transform.TransformPoint(new Vector3(local.x, gen2.HeightAt(local.x, local.z), local.z));

            // ---- Dock reaching out towards home, so the boat can tie up and Asa can step ashore.
            var dock = new GameObject("Shrine Isle Dock").transform;
            var plankRot = Quaternion.LookRotation(toHome);
            for (int i = 0; i < 5; i++)
            {
                var c = shoreWorld + toHome * (i * 1.4f - 1.5f);
                var plank = Prim(PrimitiveType.Cube, "DockPlank", dock, c + Vector3.up * 0.35f, new Vector3(2.2f, 0.12f, 1.3f), m.Wood, collider: true);
                plank.rotation = plankRot;
                foreach (float s in new[] { -1.1f, 1.1f })
                    Prim(PrimitiveType.Cylinder, "DockPost", dock, c + right * s + Vector3.up * -0.3f, new Vector3(0.18f, 1.0f, 0.18f), m.WoodDark);
            }
            Label(dock, "Shrine Isle", shoreWorld - toHome * 2.5f + Vector3.up * 2.6f, m);

            // ---- Beach palms all round (not across the dock approach).
            var nature = new GameObject("Shrine Isle Nature").transform;
            nature.gameObject.isStatic = true;
            float dockAngle = Mathf.Atan2(toHome.z, toHome.x);
            const int isPalms = 12; // round the (bigger) coast
            for (int k = 0; k < isPalms; k++)
            {
                float a = dockAngle + (35f + k * (290f / (isPalms - 1)) + RRange(-8f, 8f)) * Mathf.Deg2Rad;
                var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                float r = gen2.radius * 0.45f;
                while (r < gen2.radius * 1.3f && gen2.HeightAt(dir.x * r, dir.z * r) > gen2.beachHeight * 0.55f) r += 0.3f;
                r -= RRange(1.2f, 2.6f);
                Vector3 p = G(dir * r);
                if (p.y < 0.3f) continue;
                BuildPalm(nature, p, m, RRange(0.9f, 1.2f));
            }

            // ---- The shrine on the hilltop: a round stone platform.
            // Highest ground under the platform (radius 5.5 m): two rings, so no hump pokes through its rim.
            float top = gen2.HeightAt(0f, 0f);
            for (int i = 0; i < 16; i++)
            {
                float a = i / 16f * Mathf.PI * 2f;
                foreach (float rr in new[] { 3f, 5.8f })
                    top = Mathf.Max(top, gen2.HeightAt(Mathf.Cos(a) * rr, Mathf.Sin(a) * rr));
            }
            top += 0.25f;
            Vector3 S = centre + Vector3.up * top;
            var shrine = new GameObject("Shrine").transform;
            var platform = Prim(PrimitiveType.Cylinder, "Shrine Platform", shrine, S + Vector3.up * -0.9f, new Vector3(11f, 0.9f, 11f), m.Stone);
            var pmc = platform.gameObject.AddComponent<MeshCollider>();
            pmc.sharedMesh = platform.GetComponent<MeshFilter>().sharedMesh;
            Prim(PrimitiveType.Cylinder, "Platform Lip", shrine, S + Vector3.up * -0.32f, new Vector3(11.5f, 0.12f, 11.5f), kit.StoneDark);
            Reserve(S, 7f);

            // Steps down towards the dock if the platform stands proud of the hill there.
            for (int s = 0; s < 2; s++)
            {
                Vector3 sp = S + toHome * (6.0f + s * 1.0f);
                float gy = gen2.HeightAt(sp.x - centre.x, sp.z - centre.z) + centre.y;
                float stepTop = Mathf.Lerp(S.y, gy, (s + 1) / 3f);
                if (stepTop - gy < 0.12f) break;
                float bottom = gy - 0.5f;
                var step = Prim(PrimitiveType.Cube, "Shrine Step", shrine, new Vector3(sp.x, (stepTop + bottom) * 0.5f, sp.z),
                    new Vector3(2.6f, stepTop - bottom, 1.0f), m.Stone, collider: true);
                step.rotation = Quaternion.LookRotation(toHome);
            }

            // A stone gate behind the chest.
            foreach (float s in new[] { -1.4f, 1.4f })
                Prim(PrimitiveType.Cube, "Gate Post", shrine, S + away * 4.2f + right * s + Vector3.up * 1.3f, new Vector3(0.42f, 2.6f, 0.42f), kit.StoneDark, collider: true);
            var lintel = Prim(PrimitiveType.Cube, "Gate Lintel", shrine, S + away * 4.2f + Vector3.up * 2.78f, new Vector3(3.6f, 0.36f, 0.6f), kit.StoneDark);
            lintel.rotation = Quaternion.LookRotation(away);

            // A lectern stone with the riddle, on the dock side.
            var lectern = Prim(PrimitiveType.Cube, "Lectern", shrine, S - away * 2.7f + Vector3.up * 0.45f, new Vector3(0.8f, 0.9f, 0.35f), kit.StoneDark, collider: true);
            lectern.rotation = Quaternion.LookRotation(away);
            Label(shrine, "Hear the pillars sing,\nthen ring their song back.", S - away * 2.7f + Vector3.up * 1.5f, m);

            // ---- The sealed chest (a Heart Container).
            var chest = InteractablesChest(shrine, "shrine-isle", S + away * 3.3f, Quaternion.LookRotation(toHome), ChestContents.HeartContainer, 1, true, m, kit, plinth: false);
            chest.lockedMessage = "A knot of silence binds the lid.\nPerhaps the pillars' song could loosen it...";

            // ---- Three song pillars, each crowned with a crystal of one Helix note (left to right: T, C, A).
            var puzzleGo = new GameObject("Song Pillar Shrine");
            puzzleGo.transform.position = S;
            var puzzle = puzzleGo.AddComponent<IslandPuzzle>();
            Base[] notes = { Base.T, Base.C, Base.A };
            var pillars = new IslandPuzzle.Pillar[notes.Length];
            Mesh crystalMesh = kit.Pickups != null ? kit.Pickups.shardMesh : null;
            for (int i = 0; i < notes.Length; i++)
            {
                var col = BaseCol(notes[i]);
                var noteMat = Mats.Toon("PillarCrystal" + notes[i], col, outline: false);
                Mats.SetColor(noteMat, "_SpecColor", Color.white);
                Mats.SetFloat(noteMat, "_SpecSize", 0.1f);
                Mats.SetFloat(noteMat, "_RimStrength", 0.6f);
                var bandMat = Mats.Toon("PillarRune" + notes[i], new Color(col.r * 0.9f, col.g * 0.9f, col.b * 0.9f, 1f));
                var glowMat = Mats.Make("PillarGlow" + notes[i], "GodsRhythm/HelixGlow", "Universal Render Pipeline/Unlit", new Color(col.r * 0.75f, col.g * 0.75f, col.b * 0.75f, 1f));
                Mats.SetFloat(glowMat, "_PulseAmount", 0.2f);
                Mats.SetFloat(glowMat, "_PulseSpeed", 5f);

                var pr = new GameObject("Pillar " + notes[i]).transform;
                pr.SetParent(puzzleGo.transform, true);
                pr.position = S + right * ((i - 1) * 3.0f) + away * 0.3f;
                Prim(PrimitiveType.Cube, "Plinth", pr, new Vector3(0f, 0.15f, 0f), new Vector3(0.9f, 0.3f, 0.9f), m.Stone, collider: true);
                Prim(PrimitiveType.Cylinder, "Column", pr, new Vector3(0f, 1.25f, 0f), new Vector3(0.55f, 0.95f, 0.55f), m.Stone, collider: true);
                foreach (float y in new[] { 0.75f, 1.75f })
                    Prim(PrimitiveType.Cylinder, "Rune Band", pr, new Vector3(0f, y, 0f), new Vector3(0.6f, 0.05f, 0.6f), bandMat);
                Prim(PrimitiveType.Cube, "Cap", pr, new Vector3(0f, 2.29f, 0f), new Vector3(0.75f, 0.18f, 0.75f), m.Stone);
                Transform crystal;
                if (crystalMesh != null) crystal = MeshObj("Crystal", pr, crystalMesh, noteMat, new Vector3(0f, 2.9f, 0f), Quaternion.identity, Vector3.one * 0.4f, isStatic: false);
                else crystal = Prim(PrimitiveType.Cube, "Crystal", pr, new Vector3(0f, 2.9f, 0f), new Vector3(0.3f, 0.5f, 0.3f), noteMat);
                var glow = Prim(PrimitiveType.Sphere, "Glow", pr, new Vector3(0f, 2.9f, 0f), Vector3.one * 1.3f, glowMat);
                glow.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
                pillars[i] = new IslandPuzzle.Pillar { root = pr, note = notes[i], crystal = crystal, glow = glow };
            }
            puzzle.puzzleId = "shrine-isle";
            puzzle.pillars = pillars;
            puzzle.order = new[] { 1, 2, 0 }; // C, A, T
            puzzle.chest = chest;

            // A pair of pots by the steps, for luck.
            foreach (float s in new[] { -1f, 1f })
                InteractablesBreakable(shrine, BreakableKind.Pot, s > 0f, S + toHome * 4.6f + right * (s * 2.3f), m, kit);

            // ---- Dressing: a few boulders and bushes on the slopes.
            var rocks = new B();
            var bush = new B();
            int placedRocks = 0, placedBushes = 0, attempts = 0;
            const int isRocks = 18, isBushes = 22; // sized for the 60 m isle
            while (attempts++ < 900 && (placedRocks < isRocks || placedBushes < isBushes))
            {
                float a = R01() * Mathf.PI * 2f, r = RRange(7.5f, gen2.radius * 0.8f);
                var lp = new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r);
                float h = gen2.HeightAt(lp.x, lp.z);
                if (h < gen2.beachHeight - 0.2f || gen2.PathDistance(new Vector2(lp.x, lp.z)) < 2.2f) continue;
                if (Vector3.Distance(lp, shoreLocal) < 5f) continue;
                var at = new Vector3(lp.x, h, lp.z); // local to the isle (merged meshes sit at its origin)
                if (placedRocks < isRocks && R01() < 0.5f)
                {
                    float s = RRange(0.45f, 1.1f);
                    rocks.Append(PM.Rock(RRange(0f, 100f), new Color(0.8f, 0.76f, 0.72f), new Color(0.47f, 0.44f, 0.47f)),
                        Matrix4x4.TRS(at - Vector3.up * 0.15f * s, Quaternion.Euler(0f, RRange(0f, 360f), 0f), Vector3.one * s), Color.white);
                    placedRocks++;
                }
                else if (placedBushes < isBushes)
                {
                    float s = RRange(0.55f, 0.9f);
                    bush.Append(PM.Blob(RRange(0f, 100f), Jitter(new Color(0.44f, 0.72f, 0.26f), 0.25f), new Color(0.1f, 0.32f, 0.22f)),
                        Matrix4x4.TRS(at + Vector3.up * 0.3f * s, Quaternion.Euler(0f, RRange(0f, 360f), 0f), Vector3.one * s), Sway(0.3f));
                    placedBushes++;
                }
            }
            MeshObj("Isle Rocks", nature, SaveMesh(rocks.ToMesh("IsleRocks"), "IsleRocks"), m.RockMat, centre, Quaternion.identity, Vector3.one);
            MeshObj("Isle Bushes", nature, SaveMesh(bush.ToMesh("IsleBushes"), "IsleBushes"), m.Foliage, centre, Quaternion.identity, Vector3.one);
        }
    }
}

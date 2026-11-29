using System.Collections.Generic;
using GodsRhythm.Game;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using B = GodsRhythm.EditorTools.ProceduralMeshes.Builder;
using PM = GodsRhythm.EditorTools.ProceduralMeshes;

namespace GodsRhythm.EditorTools
{
    // Sea module: makes sailing rewarding.
    //  - Flotsam: barrels, crates and driftwood bundles bobbing across the sailing area (kept 40 m clear of
    //    the islands and clear of the sea stacks). Ram one to burst it for song shards (a heart when hurt).
    //  - Sunken treasure: four spots marked by gulls circling low, glints and bubbles. Stop over one and
    //    press Interact (or land a boat hop on it) to haul up a chest. The farthest holds the most.
    //  - Sea-stack secret: on the shortest sea stack, a rock ledge and little jetty at the waterline on the
    //    side facing home, and a ladder up to a hidden alcove with a treasure chest.
    public static partial class PrototypeSceneBuilder
    {
        private sealed class SeaKit
        {
            public Material Gold, ChestGlow, Glint, GlimmerPool, Chip, ChipDark, Rope, Driftwood, Barnacle, Kelp, BeamGlow;
            public Mesh GullBody, GullBeak, GullWing;
            public Mesh[] Debris;
            public PickupSettings Pickups;
        }

        static partial void BuildSea(IslandGenerator gen, Transform island, Mats m, GameObject systems)
        {
            // Own random stream (restored afterwards), so this module doesn't reshuffle the ones after it.
            var savedRng = _rng;
            _rng = new System.Random(8080);
            try
            {
                var kit = SeaMakeKit(m, systems);
                var root = new GameObject("Sea Treasures").transform;
                var keepOut = SeaKeepOuts(gen, island);
                SeaBuildFlotsam(gen, island, root, m, kit, keepOut);
                SeaBuildSunken(gen, island, root, m, kit, keepOut);
                SeaBuildStackSecret(island, m, kit);
            }
            finally
            {
                _rng = savedRng;
            }
        }

        // ------------------------------------------------------------------ materials and meshes

        private static SeaKit SeaMakeKit(Mats m, GameObject systems)
        {
            var k = new SeaKit();
            k.Pickups = systems != null ? systems.GetComponent<PickupSettings>() : null;

            k.Gold = Mats.Toon("SeaChestGold", new Color(0.9f, 0.74f, 0.36f));
            Mats.SetColor(k.Gold, "_ShadeColor", new Color(0.62f, 0.46f, 0.32f));
            Mats.SetColor(k.Gold, "_SpecColor", new Color(1f, 0.95f, 0.8f));
            Mats.SetFloat(k.Gold, "_SpecSize", 0.1f);
            Mats.SetFloat(k.Gold, "_RimStrength", 0.4f);

            k.ChestGlow = Mats.Make("SeaChestGlow", "GodsRhythm/HelixGlow", "Universal Render Pipeline/Unlit", new Color(1f, 0.8f, 0.45f));
            Mats.SetFloat(k.ChestGlow, "_PulseAmount", 0.15f);
            Mats.SetFloat(k.ChestGlow, "_PulseSpeed", 3f);
            Mats.SetFloat(k.ChestGlow, "_Intensity", 1.1f);

            k.BeamGlow = Mats.Make("SeaChestBeam", "GodsRhythm/HelixGlow", "Universal Render Pipeline/Unlit", new Color(1f, 0.78f, 0.4f));
            Mats.SetFloat(k.BeamGlow, "_PulseAmount", 0.15f);
            Mats.SetFloat(k.BeamGlow, "_Intensity", 1.1f);

            // Surface glints: bright little flecks with no edge glow (they are flat).
            k.Glint = Mats.Make("SeaGlint", "GodsRhythm/HelixGlow", "Universal Render Pipeline/Unlit", new Color(1f, 0.92f, 0.65f));
            Mats.SetFloat(k.Glint, "_Intensity", 1.4f);
            Mats.SetFloat(k.Glint, "_FresnelStrength", 0f);
            Mats.SetFloat(k.Glint, "_PulseAmount", 0.25f);
            Mats.SetFloat(k.Glint, "_PulseSpeed", 5f);
            Mats.SetFloat(k.Glint, "_Cull", 0f);
            k.GlimmerPool = Mats.Make("SeaGlimmerPool", "GodsRhythm/HelixGlow", "Universal Render Pipeline/Unlit", new Color(0.9f, 0.82f, 0.5f));
            Mats.SetFloat(k.GlimmerPool, "_Intensity", 0.3f);
            Mats.SetFloat(k.GlimmerPool, "_FresnelStrength", 0f);
            Mats.SetFloat(k.GlimmerPool, "_PulseAmount", 0.35f);
            Mats.SetFloat(k.GlimmerPool, "_PulseSpeed", 1.5f);
            Mats.SetFloat(k.GlimmerPool, "_Cull", 0f);

            // Debris: plain tinted colours (no vertex colour), no outline (tiny pieces would read as black specks).
            k.Chip = Mats.Toon("SeaChip", new Color(0.78f, 0.58f, 0.37f), outline: false);
            k.ChipDark = Mats.Toon("SeaChipDark", new Color(0.5f, 0.35f, 0.24f), outline: false);
            k.Rope = Mats.Toon("SeaRope", new Color(0.86f, 0.76f, 0.55f));
            k.Driftwood = Mats.Toon("Driftwood", new Color(0.78f, 0.72f, 0.62f));
            Mats.Paint(k.Driftwood, 0.12f, 1.2f);
            k.Barnacle = Mats.Toon("Barnacle", new Color(0.88f, 0.86f, 0.78f), outline: false);
            k.Kelp = Mats.Toon("Kelp", new Color(0.33f, 0.47f, 0.22f), outline: false);

            k.Debris = new[]
            {
                SaveMesh(PM.Box(new Vector3(0.06f, 0.04f, 0.32f), Color.white, Color.white).ToMesh("SeaChipLong"), "SeaChipLong"),
                SaveMesh(PM.Box(new Vector3(0.12f, 0.04f, 0.16f), Color.white, Color.white).ToMesh("SeaChipShort"), "SeaChipShort"),
                SaveMesh(PM.Box(new Vector3(0.2f, 0.03f, 0.09f), Color.white, Color.white).ToMesh("SeaChipPlank"), "SeaChipPlank"),
            };

            // Gulls, made like the coast gulls.
            k.GullBody = SaveMesh(PM.Blob(1f, new Color(0.98f, 0.98f, 0.97f), new Color(0.8f, 0.82f, 0.86f), 0.08f, 1).ToMesh("SeaGullBody"), "SeaGullBody");
            k.GullBeak = SaveMesh(PM.Spike(0.035f, 0.16f, new Color(0.98f, 0.7f, 0.2f), new Color(0.98f, 0.6f, 0.15f), 4).ToMesh("SeaGullBeak"), "SeaGullBeak");
            var wing = new B();
            wing.Append(PM.Box(new Vector3(0.62f, 0.025f, 0.24f), new Color(0.92f, 0.93f, 0.95f), new Color(0.86f, 0.87f, 0.9f)), Matrix4x4.Translate(new Vector3(0.31f, 0f, 0f)), Color.white);
            wing.Append(PM.Box(new Vector3(0.2f, 0.026f, 0.18f), new Color(0.22f, 0.22f, 0.26f), new Color(0.2f, 0.2f, 0.24f)), Matrix4x4.Translate(new Vector3(0.7f, 0f, -0.02f)), Color.white);
            k.GullWing = SaveMesh(wing.ToMesh("SeaGullWing"), "SeaGullWing");
            return k;
        }

        // ------------------------------------------------------------------ keep-out circles

        /// <summary>Islands (plus 40 m) and sea stacks (plus 15 m) that flotsam and sunken spots stay out of.</summary>
        private static List<Flotsam.KeepOut> SeaKeepOuts(IslandGenerator gen, Transform island)
        {
            var list = new List<Flotsam.KeepOut>();
            // The home land: its centre and radius (the coast wobbles out to ~1.2 radii), plus 30 m of water.
            Vector3 home = gen.LandCentreWorld;
            list.Add(new Flotsam.KeepOut(new Vector2(home.x, home.z), gen.LandRadius * 1.2f + 30f));

            bool shrine = false;
            foreach (var g in Object.FindObjectsByType<IslandGenerator>(FindObjectsSortMode.None))
            {
                if (g == null || g == gen) continue;
                if (g.name == "Shrine Isle") shrine = true;
                Vector3 gc = g.LandCentreWorld;
                list.Add(new Flotsam.KeepOut(new Vector2(gc.x, gc.z), g.LandRadius + 40f));
            }
            // Shrine Isle (Interactables module), from the Layout, in case it isn't built.
            if (!shrine)
            {
                float a = LayoutShrineBearing * Mathf.Deg2Rad;
                list.Add(new Flotsam.KeepOut(new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * LayoutShrineDistance, LayoutShrineRadius + 40f));
            }

            var scenery = GameObject.Find("Distant Scenery");
            if (scenery != null)
            {
                foreach (Transform s in scenery.transform)
                {
                    if (!SeaBounds(s, out var b)) continue;
                    list.Add(new Flotsam.KeepOut(new Vector2(b.center.x, b.center.z), Mathf.Max(b.extents.x, b.extents.z) + 15f));
                }
            }
            return list;
        }

        private static bool SeaBounds(Transform t, out Bounds b)
        {
            b = new Bounds(t.position, Vector3.zero);
            bool any = false;
            foreach (var r in t.GetComponentsInChildren<Renderer>())
            {
                if (r == null) continue;
                if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds);
            }
            return any;
        }

        private static bool SeaOutside(List<Flotsam.KeepOut> keepOut, Vector3 p)
        {
            var q = new Vector2(p.x, p.z);
            foreach (var k in keepOut)
                if ((q - k.centre).sqrMagnitude < k.radius * k.radius) return false;
            return true;
        }

        // ------------------------------------------------------------------ flotsam

        private static void SeaBuildFlotsam(IslandGenerator gen, Transform island, Transform root, Mats m, SeaKit kit, List<Flotsam.KeepOut> keepOut)
        {
            var go = new GameObject("Flotsam");
            go.transform.SetParent(root, false);
            var field = go.AddComponent<Flotsam>();
            Vector3 home = gen.LandCentreWorld;
            field.centre = new Vector2(home.x, home.z);
            field.ringMin = gen.LandRadius * 1.2f + 30f;
            field.ringMax = 700f;
            field.keepOut = keepOut.ToArray();
            field.minSpacing = 25f;
            field.debrisMeshes = kit.Debris;
            field.debrisMaterials = new[] { kit.Chip, kit.ChipDark, kit.Chip };
            field.debrisCount = 9;

            const int count = 22; // a wider sea
            var placed = new List<Vector3>();
            for (int i = 0; i < count; i++)
            {
                // Mostly barrels and crates, a few driftwood bundles.
                var kind = i % 5 == 4 ? FlotsamKind.Driftwood : (i % 2 == 0 ? FlotsamKind.Barrel : FlotsamKind.Crate);
                Vector3 at = Vector3.zero;
                bool ok = false;
                for (int tries = 0; tries < 200 && !ok; tries++)
                {
                    float a = RRange(0f, Mathf.PI * 2f);
                    float r = Mathf.Sqrt(Mathf.Lerp(field.ringMin * field.ringMin, field.ringMax * field.ringMax, R01()));
                    at = home + new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r);
                    at.y = 0f;
                    if (!SeaOutside(keepOut, at)) continue;
                    ok = true;
                    foreach (var q in placed)
                        if ((new Vector2(q.x - at.x, q.z - at.z)).sqrMagnitude < field.minSpacing * field.minSpacing) { ok = false; break; }
                }
                if (!ok) continue;
                placed.Add(at);
                field.pieces.Add(SeaFlotsamPiece(go.transform, i, kind, at, m, kit));
            }
            EditorUtility.SetDirty(field);
        }

        private static Flotsam.Piece SeaFlotsamPiece(Transform parent, int index, FlotsamKind kind, Vector3 at, Mats m, SeaKit kit)
        {
            var pr = new GameObject($"Flotsam {index:00} ({kind})").transform;
            pr.SetParent(parent, false);
            pr.SetPositionAndRotation(at, Quaternion.Euler(0f, RRange(0f, 360f), 0f));
            var vis = new GameObject("Visual").transform;
            vis.SetParent(pr, false);

            var piece = new Flotsam.Piece { root = pr, visual = vis, kind = kind, driftRadius = RRange(0.8f, 1.8f) };
            switch (kind)
            {
                case FlotsamKind.Barrel:
                {
                    // A barrel floating on its side, half under.
                    var barrel = new GameObject("Barrel").transform;
                    barrel.SetParent(vis, false);
                    barrel.localRotation = Quaternion.Euler(0f, 0f, 90f);
                    Prim(PrimitiveType.Cylinder, "Staves", barrel, Vector3.zero, new Vector3(0.64f, 0.5f, 0.64f), m.Wood);
                    Prim(PrimitiveType.Cylinder, "Belly", barrel, Vector3.zero, new Vector3(0.7f, 0.3f, 0.7f), m.Wood);
                    foreach (float y in new[] { -0.36f, 0.36f })
                        Prim(PrimitiveType.Cylinder, "Hoop", barrel, new Vector3(0f, y, 0f), new Vector3(0.68f, 0.035f, 0.68f), m.WoodDark);
                    foreach (float y in new[] { -0.5f, 0.5f })
                        Prim(PrimitiveType.Cylinder, "End", barrel, new Vector3(0f, y, 0f), new Vector3(0.58f, 0.012f, 0.58f), m.WoodDark);
                    piece.radius = 0.6f;
                    piece.floatOffset = -0.06f;
                    break;
                }
                case FlotsamKind.Crate:
                {
                    var crate = new GameObject("Crate").transform;
                    crate.SetParent(vis, false);
                    crate.localRotation = Quaternion.Euler(RRange(-6f, 6f), 0f, RRange(-6f, 6f));
                    Prim(PrimitiveType.Cube, "Box", crate, Vector3.zero, Vector3.one * 0.78f, m.Wood);
                    for (int c = 0; c < 4; c++)
                    {
                        float sx = (c & 1) == 0 ? -1f : 1f, sz = (c & 2) == 0 ? -1f : 1f;
                        Prim(PrimitiveType.Cube, "Edge", crate, new Vector3(sx * 0.38f, 0f, sz * 0.38f), new Vector3(0.07f, 0.8f, 0.07f), m.WoodDark);
                    }
                    Prim(PrimitiveType.Cube, "Band", crate, Vector3.zero, new Vector3(0.8f, 0.08f, 0.8f), m.WoodDark);
                    Prim(PrimitiveType.Cube, "Lid Slat", crate, new Vector3(0f, 0.395f, 0f), new Vector3(0.1f, 0.02f, 0.78f), m.WoodDark);
                    piece.radius = 0.62f;
                    piece.floatOffset = -0.12f;
                    break;
                }
                default:
                {
                    // A bundle of pale driftwood logs tied with rope, a green sprig still on one.
                    var bundle = new GameObject("Driftwood").transform;
                    bundle.SetParent(vis, false);
                    float[] zs = { -0.3f, -0.03f, 0.26f };
                    for (int l = 0; l < zs.Length; l++)
                    {
                        var log = Prim(PrimitiveType.Cylinder, "Log", bundle, new Vector3(RRange(-0.15f, 0.15f), 0f, zs[l]),
                            new Vector3(0.28f, RRange(0.85f, 1.05f), 0.28f), l == 1 ? m.WoodDark : kit.Driftwood);
                        log.localRotation = Quaternion.Euler(0f, RRange(-6f, 6f), 90f);
                    }
                    var top = Prim(PrimitiveType.Cylinder, "Log", bundle, new Vector3(0.05f, 0.2f, -0.02f), new Vector3(0.24f, 0.8f, 0.24f), kit.Driftwood);
                    top.localRotation = Quaternion.Euler(0f, 4f, 90f);
                    foreach (float x in new[] { -0.5f, 0.5f })
                    {
                        var band = Prim(PrimitiveType.Cylinder, "Rope", bundle, new Vector3(x, 0.05f, -0.02f), new Vector3(0.5f, 0.04f, 0.88f), kit.Rope);
                        band.localRotation = Quaternion.Euler(0f, 0f, 90f);
                    }
                    Prim(PrimitiveType.Sphere, "Sprig", bundle, new Vector3(-0.6f, 0.32f, -0.02f), new Vector3(0.26f, 0.1f, 0.18f), m.Leaf);
                    piece.radius = 0.95f;
                    piece.floatOffset = -0.04f;
                    break;
                }
            }

            // No collider: the boat's bow raycast doesn't ignore triggers, so even a trigger would stop the
            // boat dead in front of the flotsam. Ramming is detected by distance in Flotsam instead.
            return piece;
        }

        // ------------------------------------------------------------------ sunken treasure

        private static void SeaBuildSunken(IslandGenerator gen, Transform island, Transform root, Mats m, SeaKit kit, List<Flotsam.KeepOut> keepOut)
        {
            // Three inside the area the island map covers; the fourth, farthest and richest, off the chart.
            var specs = new (string id, Vector2 xz, int shards, string flavour, bool grand)[]
            {
                ("sunken-east-shoal", new Vector2(120f, -70f) * LayoutWorldSpread, 4, "A barnacled sea chest, lost overboard from some long-ago trading boat.", false),
                ("sunken-north-reef", new Vector2(-90f, 100f) * LayoutWorldSpread, 4, "A chest wrapped in kelp. Its lock has rusted clean through.", false),
                ("sunken-south-ledge", new Vector2(-60f, -108f) * LayoutWorldSpread, 5, "A little chest that settled on a sandy ledge, out of reach of the tide.", false),
                ("sunken-far-deep", new Vector2(-200f, -260f) * LayoutWorldSpread, 12, "A captain's strongbox, far out where the deep water hums. Whoever lost it was carrying something precious.", true),
            };
            var parent = new GameObject("Sunken Treasure").transform;
            parent.SetParent(root, false);
            // Nudged outward from the home land's centre.
            Vector3 land = gen.LandCentreWorld;
            Vector3 home = new Vector3(land.x, 0f, land.z);
            foreach (var s in specs)
            {
                // Nudge outward until it is clear of every island and stack.
                Vector3 at = new Vector3(s.xz.x, 0f, s.xz.y);
                Vector3 dir = at - home; dir.y = 0f;
                dir = dir.sqrMagnitude > 1e-3f ? dir.normalized : Vector3.forward;
                for (int i = 0; i < 30 && !SeaOutside(keepOut, at); i++) at += dir * 10f;
                SeaSunkenSpot(parent, s.id, at, s.shards, s.flavour, s.grand, m, kit);
            }
        }

        private static void SeaSunkenSpot(Transform parent, string id, Vector3 at, int shards, string flavour, bool grand, Mats m, SeaKit kit)
        {
            var go = new GameObject("Sunken Treasure (" + id + ")");
            go.transform.SetParent(parent, false);
            go.transform.position = at;
            var t = go.transform;

            // Glints on the surface (they ride the waves and twinkle at runtime) and a faint pool of light.
            var glimmer = new GameObject("Glimmer").transform;
            glimmer.SetParent(t, false);
            glimmer.localPosition = new Vector3(0f, 0.08f, 0f);
            var pool = Prim(PrimitiveType.Cylinder, "Glow Pool", glimmer, Vector3.zero, new Vector3(3.6f, 0.004f, 3.6f), kit.GlimmerPool);
            pool.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            int glints = grand ? 10 : 7;
            for (int i = 0; i < glints; i++)
            {
                float a = RRange(0f, Mathf.PI * 2f), r = Mathf.Sqrt(R01()) * 1.7f;
                float s = RRange(0.16f, 0.3f) * (grand ? 1.2f : 1f);
                var g = Prim(PrimitiveType.Sphere, "Glint", glimmer, new Vector3(Mathf.Cos(a) * r, 0.02f, Mathf.Sin(a) * r), new Vector3(s, 0.02f, s * 0.6f), kit.Glint);
                g.localRotation = Quaternion.Euler(0f, RRange(0f, 180f), 0f);
                g.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            }

            // Gulls circling low overhead: the far-off sign that something is down there.
            var gullsGo = new GameObject("Gulls");
            gullsGo.transform.SetParent(t, false);
            var flock = gullsGo.AddComponent<AmbientFlock>();
            flock.kind = AmbientFlock.Kind.Gull;
            flock.center = new Vector3(at.x, 0f, at.z);
            flock.radius = 7f;
            flock.height = 6.5f;
            flock.speed = 5.5f;
            flock.flapRate = 2.6f;
            flock.flapAngle = 32f;
            flock.perches = new Transform[0];
            flock.perchChance = 0f;
            int gulls = grand ? 6 : 4;
            for (int i = 0; i < gulls; i++)
            {
                float a = i / (float)gulls * Mathf.PI * 2f;
                var g = new GameObject("Gull").transform;
                g.SetParent(gullsGo.transform, false);
                g.position = at + new Vector3(Mathf.Cos(a) * 7f, 6.5f, Mathf.Sin(a) * 7f);
                g.localScale = Vector3.one * 1.3f; // a touch bigger, so they read from across the water
                MeshObj("Body", g, kit.GullBody, m.Creature, Vector3.zero, Quaternion.identity, new Vector3(0.13f, 0.11f, 0.34f), isStatic: false);
                MeshObj("Head", g, kit.GullBody, m.Creature, new Vector3(0f, 0.06f, 0.3f), Quaternion.identity, Vector3.one * 0.09f, isStatic: false);
                MeshObj("Beak", g, kit.GullBeak, m.Creature, new Vector3(0f, 0.05f, 0.38f), Quaternion.Euler(90f, 0f, 0f), Vector3.one, isStatic: false);
                foreach (float sx in new[] { -1f, 1f })
                {
                    var pivot = new GameObject(sx < 0 ? "WingL" : "WingR").transform;
                    pivot.SetParent(g, false);
                    pivot.localPosition = new Vector3(sx * 0.08f, 0.03f, 0.02f);
                    MeshObj("Wing", pivot, kit.GullWing, m.Creature, Vector3.zero, Quaternion.identity, new Vector3(sx, 1f, 1f), isStatic: false);
                }
            }

            // The chest on the sea bed (hidden until it is hauled up).
            var chestGo = new GameObject("Sea Chest");
            chestGo.transform.SetParent(t, false);
            chestGo.transform.localPosition = new Vector3(0f, -4.5f, 0f);
            SeaChestModel(chestGo.transform, m, kit, true, out var lid, out var glow, out var light);
            chestGo.SetActive(false);

            var st = go.AddComponent<SunkenTreasure>();
            st.treasureId = id;
            st.shardCount = shards;
            st.flavour = flavour;
            st.grand = grand;
            st.chest = chestGo.transform;
            st.lidPivot = lid;
            st.chestGlow = glow;
            st.chestLight = light;
            st.glimmer = glimmer;
            st.gulls = flock;
        }

        /// <summary>
        /// A small treasure chest (forward = local +Z, the latch side), standing on its base at the origin.
        /// Weathered: dark old wood with barnacles and trailing kelp. Returns the lid hinge, inner glow and light.
        /// </summary>
        private static void SeaChestModel(Transform t, Mats m, SeaKit kit, bool weathered, out Transform lid, out Transform glow, out Light light)
        {
            const float W = 0.9f, D = 0.62f, H = 0.46f;
            var wood = weathered ? m.WoodDark : m.Wood;
            Prim(PrimitiveType.Cube, "Body", t, new Vector3(0f, H * 0.5f, 0f), new Vector3(W, H, D), wood);
            foreach (float y in new[] { 0.12f, 0.33f })
                Prim(PrimitiveType.Cube, "Band", t, new Vector3(0f, y, 0f), new Vector3(W + 0.02f, 0.05f, D + 0.02f), weathered ? kit.Gold : m.WoodDark);
            for (int i = 0; i < 4; i++)
            {
                float sx = (i & 1) == 0 ? -1f : 1f, sz = (i & 2) == 0 ? -1f : 1f;
                Prim(PrimitiveType.Cube, "Corner", t, new Vector3(sx * W * 0.5f, H * 0.5f, sz * D * 0.5f), new Vector3(0.08f, H + 0.01f, 0.08f), kit.Gold);
            }
            Prim(PrimitiveType.Cube, "Rim", t, new Vector3(0f, 0.03f, 0f), new Vector3(W + 0.06f, 0.06f, D + 0.06f), kit.Gold);
            Prim(PrimitiveType.Cube, "Latch Plate", t, new Vector3(0f, H - 0.08f, D * 0.5f + 0.02f), new Vector3(0.15f, 0.17f, 0.04f), kit.Gold);

            lid = new GameObject("Lid Pivot").transform;
            lid.SetParent(t, false);
            lid.localPosition = new Vector3(0f, H, -D * 0.5f);
            Prim(PrimitiveType.Cube, "Lid", lid, new Vector3(0f, 0.065f, D * 0.5f), new Vector3(W + 0.04f, 0.13f, D + 0.04f), wood);
            var round = Prim(PrimitiveType.Cylinder, "Lid Round", lid, new Vector3(0f, 0.13f, D * 0.5f), new Vector3(0.24f, (W + 0.04f) * 0.5f, D + 0.04f), wood);
            round.localRotation = Quaternion.Euler(0f, 0f, 90f);
            foreach (float sx in new[] { -0.3f, 0.3f })
            {
                var strap = Prim(PrimitiveType.Cylinder, "Strap", lid, new Vector3(sx, 0.13f, D * 0.5f), new Vector3(0.265f, 0.04f, D + 0.07f), kit.Gold);
                strap.localRotation = Quaternion.Euler(0f, 0f, 90f);
            }
            Prim(PrimitiveType.Cube, "Lid Latch", lid, new Vector3(0f, 0.03f, D + 0.035f), new Vector3(0.12f, 0.11f, 0.04f), kit.Gold);

            if (weathered)
            {
                // Barnacles crusting the sides and lid, kelp trailing from the base.
                for (int i = 0; i < 10; i++)
                {
                    bool onLid = i < 3;
                    float s = RRange(0.06f, 0.11f);
                    Vector3 p = onLid
                        ? new Vector3(RRange(-W * 0.4f, W * 0.4f), 0.14f, RRange(0.1f, D * 0.9f))
                        : new Vector3(RRange(-W * 0.5f, W * 0.5f), RRange(0.03f, H * 0.6f), (i & 1) == 0 ? D * 0.5f + 0.01f : -D * 0.5f - 0.01f);
                    Prim(PrimitiveType.Sphere, "Barnacle", onLid ? lid : t, p, new Vector3(s, s * 0.6f, s), kit.Barnacle);
                }
                for (int i = 0; i < 6; i++)
                {
                    float len = RRange(0.35f, 0.7f);
                    float sx = RRange(-W * 0.45f, W * 0.45f);
                    float sz = (i & 1) == 0 ? D * 0.5f + 0.02f : -D * 0.5f - 0.02f;
                    var kelp = Prim(PrimitiveType.Cube, "Kelp", t, new Vector3(sx, 0.12f - len * 0.3f, sz), new Vector3(0.05f, len, 0.015f), kit.Kelp);
                    kelp.localRotation = Quaternion.Euler(RRange(-15f, 15f), RRange(-20f, 20f), RRange(-25f, 25f));
                }
            }

            glow = Prim(PrimitiveType.Sphere, "Glow", t, new Vector3(0f, H + 0.02f, 0f), new Vector3(W * 0.85f, 0.3f, D * 0.8f), kit.ChestGlow);
            glow.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            var lightGo = new GameObject("Chest Light");
            lightGo.transform.SetParent(t, false);
            lightGo.transform.localPosition = new Vector3(0f, H + 0.5f, 0.1f);
            light = lightGo.AddComponent<Light>();
            light.type = LightType.Point;
            light.range = 5f;
            light.intensity = 0f;
            light.color = new Color(1f, 0.85f, 0.55f);
            light.shadows = LightShadows.None;
        }

        // ------------------------------------------------------------------ sea-stack secret

        private static void SeaBuildStackSecret(Transform island, Mats m, SeaKit kit)
        {
            var stack = SeaShortestStack();
            if (stack == null)
            {
                Debug.LogWarning("[God's Rhythm] Sea module: no sea stack found (is the Scenery module built?); skipping the sea-stack cove.");
                return;
            }
            var rockT = stack.Find("Rock");
            var mf = rockT != null ? rockT.GetComponent<MeshFilter>() : null;
            if (mf == null || mf.sharedMesh == null)
            {
                Debug.LogWarning("[God's Rhythm] Sea module: the sea stack has no rock mesh; skipping the sea-stack cove.");
                return;
            }
            var rockRenderer = rockT.GetComponent<MeshRenderer>();
            var rockMat = rockRenderer != null && rockRenderer.sharedMaterial != null ? rockRenderer.sharedMaterial : m.RockMat;

            // The rock in world space, for measuring its surface.
            var mesh = mf.sharedMesh;
            var l2w = rockT.localToWorldMatrix;
            var lv = mesh.vertices;
            var wv = new Vector3[lv.Length];
            for (int i = 0; i < lv.Length; i++) wv[i] = l2w.MultiplyPoint3x4(lv[i]);
            var tris = mesh.triangles;

            Vector3 c = stack.position; c.y = 0f;
            Vector3 outDir = island.position - c; outDir.y = 0f;
            outDir = outDir.sqrMagnitude > 1e-3f ? outDir.normalized : Vector3.back;
            Vector3 right = Vector3.Cross(Vector3.up, outDir).normalized;
            float fallbackR = SeaBounds(rockT, out var rb) ? Mathf.Min(rb.extents.x, rb.extents.z) : 10f;

            const float ledgeTop = 0.9f;  // the ledge at the waterline
            const float H = 7.2f;         // the alcove floor
            if (!SeaBand(wv, tris, c, outDir, right, 0.2f, 2.4f, 3f, out float lowMin, out float lowMax)) lowMin = lowMax = fallbackR;
            if (!SeaBand(wv, tris, c, outDir, right, H - 0.4f, H + 3.4f, 2.8f, out float shelfMin, out float shelfMax)) shelfMin = shelfMax = fallbackR;
            if (!SeaBand(wv, tris, c, outDir, right, ledgeTop, H, 0.7f, out _, out float midMax)) midMax = fallbackR;

            // Radial layout from the stack's axis towards home.
            float ladderR = Mathf.Max(shelfMax + 3f, midMax + 0.7f);        // ladder plane = front edge of the alcove floor
            float shelfBack = Mathf.Max(shelfMin - 0.6f, shelfMax - 2.5f);
            float ledgeFront = Mathf.Max(lowMax + 4f, ladderR + 2.4f);
            float ledgeBack = Mathf.Min(ladderR - 1.2f, Mathf.Max(lowMin - 0.6f, lowMax - 3f));
            Vector3 P(float r, float tan, float y) => c + outDir * r + right * tan + Vector3.up * y;
            var rotOut = Quaternion.LookRotation(outDir);

            var root = new GameObject("Sea Stack Cove").transform;
            root.gameObject.isStatic = true;
            var rockLight = new Color(0.8f, 0.74f, 0.66f, 0f);
            var rockDark = new Color(0.52f, 0.5f, 0.52f, 0f);
            var woodLight = new Color(0.74f, 0.52f, 0.32f);
            var woodDark = new Color(0.5f, 0.34f, 0.22f);

            // ---- The ledge at the waterline: a flat-topped shelf of rock with tumbled stones round its edge.
            const float ledgeW = 5.2f;
            float ledgeDepth = ledgeFront - ledgeBack;
            const float slabH = 3.4f;
            var slab = MeshObj("Cove Ledge", root, SaveMesh(PM.Box(new Vector3(ledgeW, slabH, ledgeDepth), rockLight, rockDark).ToMesh("CoveLedge"), "CoveLedge"),
                rockMat, P((ledgeBack + ledgeFront) * 0.5f, 0f, ledgeTop - slabH * 0.5f), rotOut, Vector3.one);
            slab.gameObject.AddComponent<BoxCollider>();
            for (int i = 0; i < 5; i++)
            {
                float side = i % 2 == 0 ? -1f : 1f;
                float r = Mathf.Lerp(ledgeBack + 0.5f, ledgeFront, i / 4f);
                float s = RRange(0.9f, 1.6f);
                var rk = PM.Rock(RRange(0f, 80f), rockLight, rockDark, 0.3f);
                MeshObj("Cove Stone", root, SaveMesh(rk.ToMesh("CoveStone"), "CoveStone"), rockMat,
                    P(r, side * (ledgeW * 0.5f + s * 0.3f), ledgeTop - 0.9f), Quaternion.Euler(0f, RRange(0f, 360f), 0f), new Vector3(s, s * 1.1f, s));
            }
            SeaWall(root, P(ledgeBack - 0.2f, 0f, ledgeTop + 1.5f), rotOut, new Vector3(ledgeW, 3f, 0.4f));

            // ---- A little jetty with a mooring post, where the boat can tie up.
            const float jettyLen = 3.4f, jettyW = 1.8f, jettyTop = 0.85f;
            Vector3 jettyMid = P(ledgeFront + jettyLen * 0.5f - 0.2f, 0f, jettyTop - 0.07f);
            var jb = new B();
            jb.Append(PM.Box(new Vector3(jettyW, 0.14f, jettyLen), woodLight, woodDark), Matrix4x4.identity, Color.white);
            for (float z = -jettyLen * 0.5f + 0.25f; z < jettyLen * 0.5f; z += 0.5f)
                jb.Append(PM.Box(new Vector3(jettyW + 0.02f, 0.02f, 0.04f), woodDark, woodDark), Matrix4x4.Translate(new Vector3(0f, 0.07f, z)), Color.white);
            var jetty = MeshObj("Cove Jetty", root, SaveMesh(jb.ToMesh("CoveJetty"), "CoveJetty"), m.Roof, jettyMid, rotOut, Vector3.one);
            jetty.gameObject.AddComponent<BoxCollider>();
            // Solid below the planks so the boat bumps the jetty instead of sliding under it.
            var under = new GameObject("Jetty Piles Collider").transform;
            under.SetParent(root, false);
            under.SetPositionAndRotation(jettyMid + Vector3.down * 1.4f, rotOut);
            under.gameObject.isStatic = true;
            under.gameObject.AddComponent<BoxCollider>().size = new Vector3(jettyW, 2.6f, jettyLen);
            for (int i = 0; i < 4; i++)
            {
                float sx = (i & 1) == 0 ? -1f : 1f, sz = (i & 2) == 0 ? -1f : 1f;
                Vector3 pile = jettyMid + rotOut * new Vector3(sx * (jettyW * 0.5f - 0.05f), -1.2f, sz * (jettyLen * 0.5f - 0.15f));
                Prim(PrimitiveType.Cylinder, "Pile", root, pile, new Vector3(0.2f, 1.2f, 0.2f), m.WoodDark);
            }
            Vector3 postAt = jettyMid + rotOut * new Vector3(jettyW * 0.5f - 0.22f, 0.65f, jettyLen * 0.5f - 0.25f);
            Prim(PrimitiveType.Cylinder, "Mooring Post", root, postAt, new Vector3(0.24f, 0.6f, 0.24f), m.WoodDark, collider: true);
            Prim(PrimitiveType.Cylinder, "Post Cap", root, postAt + Vector3.up * 0.62f, new Vector3(0.3f, 0.04f, 0.3f), m.Wood);
            Prim(PrimitiveType.Cylinder, "Post Rope", root, postAt + Vector3.up * 0.25f, new Vector3(0.28f, 0.06f, 0.28f), kit.Rope);
            Prim(PrimitiveType.Cylinder, "Rope Coil", root, jettyMid + rotOut * new Vector3(-0.45f, 0.1f, 0.6f), new Vector3(0.5f, 0.04f, 0.5f), kit.Rope);
            Prim(PrimitiveType.Cylinder, "Rope Coil", root, jettyMid + rotOut * new Vector3(-0.45f, 0.14f, 0.6f), new Vector3(0.36f, 0.04f, 0.36f), kit.Rope);

            // ---- The alcove floor: a plank deck on braces, high on the cliff.
            float shelfDepth = ladderR - shelfBack;
            float shelfMid = (ladderR + shelfBack) * 0.5f;
            const float shelfW = 5f;
            var db = new B();
            db.Append(PM.Box(new Vector3(shelfW, 0.3f, shelfDepth), woodLight, woodDark), Matrix4x4.identity, Color.white);
            for (float x = -shelfW * 0.5f + 0.5f; x < shelfW * 0.5f; x += 0.5f)
                db.Append(PM.Box(new Vector3(0.04f, 0.02f, shelfDepth + 0.02f), woodDark, woodDark), Matrix4x4.Translate(new Vector3(x, 0.15f, 0f)), Color.white);
            var deck = MeshObj("Alcove Deck", root, SaveMesh(db.ToMesh("AlcoveDeck"), "AlcoveDeck"), m.Roof, P(shelfMid, 0f, H - 0.15f), rotOut, Vector3.one);
            deck.gameObject.AddComponent<BoxCollider>();
            foreach (float side in new[] { -1.9f, 1.9f })
                SeaBrace(root, P(ladderR - 0.3f, side, H - 0.3f), P(Mathf.Max(midMax, shelfMin) - 0.3f, side, H - 3.2f), m.WoodDark);

            // Rock walls either side and an overhang above: a nook you can't see into from far off.
            float wallDepth = shelfDepth * 0.5f + 0.4f;
            foreach (float side in new[] { -1f, 1f })
            {
                var rk = PM.Rock(RRange(0f, 80f), rockLight, rockDark, 0.28f);
                MeshObj("Alcove Wall", root, SaveMesh(rk.ToMesh("AlcoveWall"), "AlcoveWall"), rockMat,
                    P(shelfMid - 0.2f, side * (shelfW * 0.5f + 0.6f), H + 1.4f), rotOut * Quaternion.Euler(0f, RRange(-8f, 8f), 0f), new Vector3(1.1f, 3.3f, wallDepth));
                SeaWall(root, P(shelfMid, side * (shelfW * 0.5f - 0.15f), H + 1.7f), rotOut, new Vector3(0.4f, 3.4f, shelfDepth));
            }
            var roofRock = PM.Rock(RRange(0f, 80f), rockLight, rockDark, 0.25f);
            MeshObj("Alcove Overhang", root, SaveMesh(roofRock.ToMesh("AlcoveRoof"), "AlcoveRoof"), rockMat,
                P(shelfMid - 0.4f, 0f, H + 4.1f), rotOut, new Vector3(shelfW * 0.5f + 1.2f, 1.2f, wallDepth + 0.4f));
            var backRock = PM.Rock(RRange(0f, 80f), rockLight, rockDark, 0.25f);
            MeshObj("Alcove Back", root, SaveMesh(backRock.ToMesh("AlcoveBack"), "AlcoveBack"), rockMat,
                P(shelfBack - 0.7f, 0f, H + 1.6f), rotOut, new Vector3(shelfW * 0.5f + 0.4f, 2.6f, 0.9f));
            SeaWall(root, P(shelfBack - 0.2f, 0f, H + 1.7f), rotOut, new Vector3(shelfW, 3.4f, 0.4f));

            // Vines hanging over the mouth of the nook (kept clear of the ladder).
            for (int i = 0; i < 7; i++)
            {
                float tan = Mathf.Lerp(-2.3f, 2.3f, i / 6f);
                if (Mathf.Abs(tan) < 0.7f) continue;
                float len = RRange(1.2f, 2.4f);
                var vine = Prim(PrimitiveType.Cube, "Vine", root, P(ladderR - 0.15f, tan, H + 3.5f - len * 0.5f), new Vector3(0.12f, len, 0.05f), m.Leaf);
                vine.rotation = rotOut * Quaternion.Euler(0f, 0f, RRange(-6f, 6f));
            }

            // Railing on the open front, with a gap where the ladder arrives.
            foreach (float side in new[] { -1f, 1f })
            {
                float a = side * 0.55f, b = side * (shelfW * 0.5f - 0.1f);
                float len = Mathf.Abs(b - a), midTan = (a + b) * 0.5f;
                var rail = Prim(PrimitiveType.Cube, "Rail", root, P(ladderR - 0.06f, midTan, H + 0.95f), new Vector3(len, 0.08f, 0.08f), m.Wood);
                rail.rotation = rotOut;
                for (int k = 0; k <= 3; k++)
                    Prim(PrimitiveType.Cube, "Baluster", root, P(ladderR - 0.06f, Mathf.Lerp(a, b, k / 3f), H + 0.48f), new Vector3(0.07f, 0.96f, 0.07f), m.WoodDark).rotation = rotOut;
                SeaWall(root, P(ladderR - 0.06f, midTan, H + 0.55f), rotOut, new Vector3(len, 1.1f, 0.12f));
            }

            // ---- The ladder: foot on the ledge, top at the alcove floor, +Z into the cliff.
            var ladderGo = new GameObject("Ladder");
            ladderGo.transform.SetParent(root, false);
            ladderGo.transform.SetPositionAndRotation(P(ladderR, 0f, ledgeTop), Quaternion.LookRotation(-outDir));
            var ladder = ladderGo.AddComponent<Ladder>();
            ladder.height = H - ledgeTop;
            ladder.width = 0.62f;
            SeaLadderMesh(ladderGo.transform, ladder.height, ladder.width, m);

            // ---- The chest in the nook, facing the ladder.
            float chestR = Mathf.Clamp(shelfMax + 0.9f, shelfBack + 1.2f, ladderR - 1.8f);
            SeaTreasureChest(root, "sea-stack-alcove", P(chestR, 0f, H), rotOut, 8, m, kit);

            // A lantern hung under the overhang: a warm speck that catches the eye from the water.
            var lantern = Prim(PrimitiveType.Sphere, "Lantern Glow", root, P(ladderR - 0.6f, 1.6f, H + 2.4f), Vector3.one * 0.22f, kit.ChestGlow);
            lantern.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            Prim(PrimitiveType.Cylinder, "Lantern Cord", root, P(ladderR - 0.6f, 1.6f, H + 2.95f), new Vector3(0.02f, 0.45f, 0.02f), kit.Rope);

            // Calmer water round the stack, so mooring here isn't a fight with the swell.
            var ocean = Object.FindFirstObjectByType<OceanSystem>();
            if (ocean != null)
            {
                var calm = new List<Transform>();
                if (ocean.calmPoints != null) calm.AddRange(ocean.calmPoints);
                if (!calm.Contains(stack)) calm.Add(stack);
                ocean.calmPoints = calm.ToArray();
                EditorUtility.SetDirty(ocean);
            }
        }

        /// <summary>The shortest column-shaped sea stack (islets excluded), by its rock's height.</summary>
        private static Transform SeaShortestStack()
        {
            var scenery = GameObject.Find("Distant Scenery");
            if (scenery == null) return null;
            Transform best = null;
            float bestTop = float.MaxValue;
            foreach (Transform s in scenery.transform)
            {
                var rock = s.Find("Rock");
                var r = rock != null ? rock.GetComponent<Renderer>() : null;
                if (r == null) continue;
                var b = r.bounds;
                if (Mathf.Max(b.size.x, b.size.z) > b.max.y * 1.3f) continue; // a low, wide islet
                if (b.max.y < bestTop) { bestTop = b.max.y; best = s; }
            }
            return best;
        }

        /// <summary>
        /// Rock surface distance from the stack's axis, measured along the line towards home, over a band of
        /// heights and sideways offsets. False if nothing was hit.
        /// </summary>
        private static bool SeaBand(Vector3[] v, int[] tri, Vector3 c, Vector3 outDir, Vector3 right, float y0, float y1, float halfW, out float rMin, out float rMax)
        {
            const float R0 = 150f;
            rMin = float.MaxValue;
            rMax = float.MinValue;
            bool any = false;
            for (float y = y0; y <= y1 + 1e-3f; y += 0.4f)
            {
                for (float tan = -halfW; tan <= halfW + 1e-3f; tan += 0.5f)
                {
                    Vector3 o = c + outDir * R0 + right * tan + Vector3.up * y;
                    if (!SeaRay(v, tri, o, -outDir, out float hit)) continue;
                    float r = R0 - hit;
                    if (r < rMin) rMin = r;
                    if (r > rMax) rMax = r;
                    any = true;
                }
            }
            if (!any) { rMin = 0f; rMax = 0f; }
            return any;
        }

        /// <summary>Nearest ray / triangle hit (Moller-Trumbore, both faces).</summary>
        private static bool SeaRay(Vector3[] v, int[] tri, Vector3 o, Vector3 d, out float best)
        {
            best = float.MaxValue;
            bool hit = false;
            for (int i = 0; i + 2 < tri.Length; i += 3)
            {
                Vector3 a = v[tri[i]], b = v[tri[i + 1]], c = v[tri[i + 2]];
                Vector3 e1 = b - a, e2 = c - a;
                Vector3 p = Vector3.Cross(d, e2);
                float det = Vector3.Dot(e1, p);
                if (Mathf.Abs(det) < 1e-8f) continue;
                float inv = 1f / det;
                Vector3 s = o - a;
                float u = Vector3.Dot(s, p) * inv;
                if (u < 0f || u > 1f) continue;
                Vector3 q = Vector3.Cross(s, e1);
                float w = Vector3.Dot(d, q) * inv;
                if (w < 0f || u + w > 1f) continue;
                float t = Vector3.Dot(e2, q) * inv;
                if (t > 0f && t < best) { best = t; hit = true; }
            }
            return hit;
        }

        /// <summary>An invisible box collider (walls and railings).</summary>
        private static void SeaWall(Transform parent, Vector3 centre, Quaternion rot, Vector3 size)
        {
            var go = new GameObject("Cove Collider");
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(centre, rot);
            go.isStatic = true;
            go.AddComponent<BoxCollider>().size = size;
        }

        private static void SeaBrace(Transform parent, Vector3 a, Vector3 b, Material mat)
        {
            Vector3 d = b - a;
            var t = Prim(PrimitiveType.Cube, "Brace", parent, (a + b) * 0.5f, new Vector3(0.16f, d.magnitude, 0.16f), mat);
            t.rotation = Quaternion.FromToRotation(Vector3.up, d.normalized);
        }

        /// <summary>Two rails and rungs every 0.3 m as one mesh (ladder-local: rails at x = +-width/2, just outside z = 0).</summary>
        private static void SeaLadderMesh(Transform ladder, float height, float width, Mats m)
        {
            var b = new B();
            var wood = new Color(0.74f, 0.52f, 0.32f); var woodDark = new Color(0.50f, 0.34f, 0.22f);
            float railH = height + 0.9f; // the rails stand up past the floor as handholds
            for (int s = -1; s <= 1; s += 2)
                b.Append(PM.Box(new Vector3(0.07f, railH, 0.08f), wood, woodDark),
                    Matrix4x4.Translate(new Vector3(s * width * 0.5f, railH * 0.5f, -0.06f)), Color.white);
            for (float y = 0.3f; y < height + 0.05f; y += 0.3f)
                b.Append(PM.Box(new Vector3(width, 0.05f, 0.06f), wood * 1.05f, woodDark),
                    Matrix4x4.Translate(new Vector3(0f, y, -0.06f)), Color.white);
            MeshObj("Ladder Mesh", ladder, SaveMesh(b.ToMesh("CoveLadder"), "CoveLadder"), m.Roof, Vector3.zero, Quaternion.identity, Vector3.one);
        }

        /// <summary>A <see cref="TreasureChest"/> of song shards, built like the island's chests (forward = latch side).</summary>
        private static TreasureChest SeaTreasureChest(Transform parent, string id, Vector3 pos, Quaternion rot, int shards, Mats m, SeaKit kit)
        {
            var go = new GameObject("Treasure Chest (" + id + ")");
            go.transform.SetParent(parent, true);
            go.transform.SetPositionAndRotation(pos, rot);
            var t = go.transform;
            SeaChestModel(t, m, kit, false, out var lid, out var glow, out var light);
            const float H = 0.46f;

            var beam = Prim(PrimitiveType.Cylinder, "Light Beam", t, new Vector3(0f, H + 1.1f, 0f), new Vector3(0.5f, 1.1f, 0.42f), kit.BeamGlow);
            beam.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;

            // The treasure, hidden inside until it rises out: a little cluster of song shards.
            var item = new GameObject("Treasure").transform;
            item.SetParent(t, false);
            item.localPosition = new Vector3(0f, H - 0.15f, 0f);
            var ps = kit.Pickups;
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
                else Prim(PrimitiveType.Cube, "Shard", item, at, Vector3.one * 0.2f, kit.Glint);
            }
            if (ps != null && ps.haloMesh != null && ps.shardHaloMaterial != null)
            {
                var halo = MeshObj("Halo", item, ps.haloMesh, ps.shardHaloMaterial, Vector3.zero, Quaternion.identity, Vector3.one * 1.1f, isStatic: false);
                halo.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            }

            var box = go.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, 0.34f, 0f);
            box.size = new Vector3(0.98f, 0.68f, 0.7f);

            var chest = go.AddComponent<TreasureChest>();
            chest.chestId = id;
            chest.contents = ChestContents.SongShards;
            chest.shardCount = shards;
            chest.locked = false;
            chest.lidPivot = lid;
            chest.glow = glow;
            chest.beam = beam;
            chest.glowLight = light;
            chest.item = item;
            return chest;
        }
    }
}

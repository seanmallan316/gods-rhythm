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
    /// Life module: footprints in the beach sand, the boat's foam wake and bow spray, leaping fish and a
    /// dolphin pod, gulls that perch on posts and roofs, and a waterfall pouring off a rock outcrop on the
    /// north-west coast.
    /// </summary>
    public static partial class PrototypeSceneBuilder
    {
        static partial void BuildLife(IslandGenerator gen, Transform island, Mats m, GameObject systems)
        {
            var root = new GameObject("Life").transform;
            // Stock URP transparent particle material (multiplies by vertex colour); textures are made at runtime.
            var printMat = LifeAlphaMaterial("LifeFootprint", 3002);
            var foamMat = LifeAlphaMaterial("LifeFoam", 3010);
            var dropMesh = SaveMesh(PM.Blob(7f, Color.white, Color.white, 0.2f, 1).ToMesh("LifeSpray"), "LifeSpray");

            var prints = systems.AddComponent<Footprints>();
            prints.material = printMat;

            LifeBoatWake(m, foamMat, dropMesh);
            LifeSeaCreatures(m, root);
            LifeGullPerches();
            LifeWaterfall(gen, island, m, foamMat, root);
        }

        /// <summary>
        /// An alpha-blended, unlit, vertex-coloured material on URP's Particles/Unlit shader (no custom shader),
        /// set up the way URP's material inspector would set a Transparent surface.
        /// </summary>
        private static Material LifeAlphaMaterial(string name, int queue)
        {
            var mat = Mats.Make(name, "Universal Render Pipeline/Particles/Unlit", "Universal Render Pipeline/Unlit", Color.white);
            Mats.SetFloat(mat, "_Surface", 1f);
            Mats.SetFloat(mat, "_Blend", 0f);
            Mats.SetFloat(mat, "_ColorMode", 0f);
            Mats.SetFloat(mat, "_SrcBlend", (float)BlendMode.SrcAlpha);
            Mats.SetFloat(mat, "_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            Mats.SetFloat(mat, "_SrcBlendAlpha", (float)BlendMode.One);
            Mats.SetFloat(mat, "_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
            Mats.SetFloat(mat, "_ZWrite", 0f);
            Mats.SetFloat(mat, "_Cull", 0f);
            Mats.SetFloat(mat, "_SoftParticlesEnabled", 0f);
            mat.SetOverrideTag("RenderType", "Transparent");
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            mat.DisableKeyword("_ALPHAMODULATE_ON");
            mat.DisableKeyword("_ALPHATEST_ON");
            mat.renderQueue = queue; // after the ocean (Transparent, 3000), which writes depth
            EditorUtility.SetDirty(mat);
            return mat;
        }

        // ---------------------------------------------------------------- boat wake

        private static void LifeBoatWake(Mats m, Material foamMat, Mesh dropMesh)
        {
            var boat = Object.FindFirstObjectByType<BoatController>();
            if (boat == null) { Debug.LogWarning("[God's Rhythm] Life: no boat found for the wake."); return; }
            var wake = boat.gameObject.AddComponent<BoatWake>();
            wake.foamMaterial = foamMat;
            wake.sprayMaterial = m.Spray;
            wake.dropMesh = dropMesh;
            wake.sternOffset = -1.6f;
            wake.bowOffset = 1.85f;
            wake.halfBeam = 0.75f;
        }

        // ---------------------------------------------------------------- fish and dolphins

        private static void LifeSeaCreatures(Mats m, Transform root)
        {
            var go = new GameObject("Sea Life");
            go.transform.SetParent(root, false);
            var life = go.AddComponent<SeaLife>();

            // Fish: a silvery blue blob with a flat forked tail.
            var fishBody = SaveMesh(PM.Blob(31f, new Color(0.30f, 0.52f, 0.74f), new Color(0.90f, 0.94f, 0.96f), 0.06f, 1).ToMesh("LifeFish"), "LifeFish");
            var fishTail = SaveMesh(PM.Spike(0.09f, 0.16f, new Color(0.34f, 0.56f, 0.78f), new Color(0.62f, 0.80f, 0.92f), 3).ToMesh("LifeFishTail"), "LifeFishTail");
            var fish = new List<Transform>();
            for (int i = 0; i < 8; i++)
            {
                var f = new GameObject("Fish").transform;
                f.SetParent(go.transform, false);
                MeshObj("Body", f, fishBody, m.Creature, Vector3.zero, Quaternion.identity, new Vector3(0.07f, 0.09f, 0.22f), isStatic: false);
                var tail = new GameObject("Tail").transform;
                tail.SetParent(f, false);
                tail.localPosition = new Vector3(0f, 0f, -0.18f);
                MeshObj("Fin", tail, fishTail, m.Creature, Vector3.zero, Quaternion.Euler(-90f, 0f, 0f), new Vector3(0.3f, 1f, 1.4f), isStatic: false);
                f.gameObject.SetActive(false);
                fish.Add(f);
            }

            // Dolphins: grey-blue backs, pale bellies, a swept dorsal fin and a beating tail.
            var top = new Color(0.40f, 0.49f, 0.62f); var belly = new Color(0.86f, 0.89f, 0.93f);
            var dBody = SaveMesh(PM.Blob(21f, top, belly, 0.05f, 2).ToMesh("LifeDolphin"), "LifeDolphin");
            var dFin = SaveMesh(PM.Spike(0.24f, 0.48f, top * 0.95f, top * 0.8f, 4).ToMesh("LifeDolphinFin"), "LifeDolphinFin");
            var dFluke = SaveMesh(PM.Box(new Vector3(0.95f, 0.06f, 0.3f), top, top * 0.85f).ToMesh("LifeDolphinFluke"), "LifeDolphinFluke");
            var dolphins = new List<Transform>();
            for (int i = 0; i < 4; i++)
            {
                var d = new GameObject("Dolphin").transform;
                d.SetParent(go.transform, false);
                MeshObj("Body", d, dBody, m.Creature, Vector3.zero, Quaternion.identity, new Vector3(0.42f, 0.4f, 1.25f), isStatic: false);
                MeshObj("Snout", d, dBody, m.Creature, new Vector3(0f, -0.06f, 1.28f), Quaternion.identity, new Vector3(0.12f, 0.1f, 0.3f), isStatic: false);
                MeshObj("Dorsal Fin", d, dFin, m.Creature, new Vector3(0f, 0.28f, -0.15f), Quaternion.Euler(-35f, 0f, 0f), new Vector3(0.3f, 1f, 1f), isStatic: false);
                foreach (float sx in new[] { -1f, 1f })
                {
                    MeshObj("Flipper", d, dFin, m.Creature, new Vector3(sx * 0.32f, -0.18f, 0.45f), Quaternion.Euler(-60f, 0f, sx * 70f), new Vector3(0.35f, 0.8f, 0.8f), isStatic: false);
                    Prim(PrimitiveType.Sphere, "Eye", d, new Vector3(sx * 0.27f, 0.04f, 0.98f), Vector3.one * 0.07f, m.Eye);
                }
                var tail = new GameObject("Tail").transform;
                tail.SetParent(d, false);
                tail.localPosition = new Vector3(0f, 0f, -1.0f);
                MeshObj("Stock", tail, dBody, m.Creature, new Vector3(0f, 0f, -0.3f), Quaternion.identity, new Vector3(0.17f, 0.15f, 0.42f), isStatic: false);
                MeshObj("Fluke", tail, dFluke, m.Creature, new Vector3(0f, 0f, -0.72f), Quaternion.identity, Vector3.one, isStatic: false);
                d.gameObject.SetActive(false);
                dolphins.Add(d);
            }
            life.fish = fish.ToArray();
            life.dolphins = dolphins.ToArray();
        }

        // ---------------------------------------------------------------- perching gulls

        private static void LifeGullPerches()
        {
            var all = Object.FindObjectsByType<Transform>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            var boat = Object.FindFirstObjectByType<BoatController>();
            var perches = new List<Transform>();
            int fence = 0;
            foreach (var t in all)
            {
                if (t.GetComponent<Renderer>() == null) continue;
                if (boat != null && t.IsChildOf(boat.transform)) continue; // nothing that sails away
                string n = t.name;
                if (n == "DockPost" || n == "Roof") perches.Add(t);
                // Free-standing posts only (a hut's corner posts sit under its roof).
                else if (n == "Post" && (t.parent == null || t.parent.Find("Roof") == null)) perches.Add(t);
                else if (n == "FencePost" && (fence++ % 3) == 0) perches.Add(t);
            }
            if (perches.Count == 0) return;

            foreach (var flock in Object.FindObjectsByType<AmbientFlock>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (flock.kind != AmbientFlock.Kind.Gull) continue;
                flock.perches = perches.ToArray();
                flock.perchChance = 0.4f;
                flock.scareRadius = 5.5f;
                // A few more gulls, so a perched one or two leaves the sky still busy.
                int have = flock.transform.childCount;
                if (have > 0)
                {
                    var template = flock.transform.GetChild(0).gameObject;
                    for (int i = 0; i < 4; i++)
                    {
                        var copy = Object.Instantiate(template, flock.transform);
                        copy.name = "Gull";
                    }
                }
            }
        }

        // ---------------------------------------------------------------- waterfall

        private static void LifeWaterfall(IslandGenerator gen, Transform island, Mats m, Material foamMat, Transform root)
        {
            // Find a stretch of coast, north-west first: walk out from the land's centre until the seabed is a
            // metre or so deep. The lip is a fixed 5.2 m, so the ground just inland must be 2-6 m high (not a
            // highland it would be buried in, nor a flat beach it would tower over).
            Vector3 dir = Vector3.zero, landing = Vector3.zero;
            bool found = false;
            Vector2 lc2 = gen.LandCentreLocal;
            var lc = new Vector3(lc2.x, 0f, lc2.y);
            var tryAngles = new List<float> { 0f };
            for (float da = 12f; da <= 180f; da += 12f) { tryAngles.Add(da); tryAngles.Add(-da); }
            foreach (float da in tryAngles)
            {
                var d = Quaternion.Euler(0f, da, 0f) * new Vector3(-1f, 0f, 1f).normalized;
                float shore = -1f, deep = -1f;
                for (float r = 15f; r < gen.LandRadius * 1.6f; r += 0.5f)
                {
                    float h = gen.HeightAt(lc.x + d.x * r, lc.z + d.z * r);
                    if (shore < 0f && h < -0.2f) shore = r;
                    if (h < -1.3f) { deep = r; break; }
                }
                if (shore < 0f || deep < 0f) continue;
                float inland = gen.HeightAt(lc.x + d.x * (shore - 7f), lc.z + d.z * (shore - 7f));
                if (inland < 2f || inland > 6f) continue;
                var candidate = lc + new Vector3(d.x * deep, 0f, d.z * deep);
                if (IsReserved(island.TransformPoint(candidate), 3f)) continue;
                dir = d; landing = candidate; found = true;
                break;
            }
            if (!found)
            {
                dir = new Vector3(-1f, 0f, 1f).normalized;
                landing = lc + dir * gen.LandRadius * 1.15f;
            }

            const float throwDist = 1.4f, fallWidth = 1.6f, lipHeight = 5.2f;
            Vector3 right = new Vector3(dir.z, 0f, -dir.x);
            Vector3 lipXZ = landing - dir * throwDist;
            Vector3 centreXZ = lipXZ - dir * 2.6f;
            float groundC = gen.HeightAt(centreXZ.x, centreXZ.z);
            float baseY = Mathf.Clamp(groundC, -1.5f, 0f);
            float lipY = lipHeight;

            var outcrop = new GameObject("Waterfall Outcrop").transform;
            outcrop.SetParent(root, false);
            var light = new Color(0.76f, 0.72f, 0.68f); var dark = new Color(0.44f, 0.41f, 0.45f);

            void Rock(string name, Vector3 localXZ, float y, Vector3 scale, float yaw, float seed)
            {
                var mesh = SaveMesh(PM.Rock(seed, light, dark, 0.26f).ToMesh("LifeOutcrop"), "LifeOutcrop");
                var p = island.TransformPoint(new Vector3(localXZ.x, y, localXZ.z));
                var t = MeshObj(name, outcrop, mesh, m.RockMat, Vector3.zero, Quaternion.identity, Vector3.one);
                t.position = p;
                t.rotation = Quaternion.LookRotation(dir) * Quaternion.Euler(0f, yaw, 0f);
                t.localScale = scale;
                var mc = t.gameObject.AddComponent<MeshCollider>(); mc.sharedMesh = mesh; mc.convex = true;
            }

            // The cliff: a broad foot in the surf, a taller block on it, and a shelf the water pours over.
            // Rock meshes are radius ~1 (+26% lumps), squashed to 0.75 above and 0.45 below their centre, so
            // these stay behind the falling sheet (which curves out to throwDist in front of the lip).
            Rock("Outcrop Base", centreXZ, baseY + 0.4f, new Vector3(3.6f, 3.8f, 2.6f), 8f, 41f);
            Rock("Outcrop Block", lipXZ - dir * 3.2f, lipY - 2.2f, new Vector3(2.8f, 3.6f, 2.6f), -14f, 43f);
            Rock("Outcrop Crown", lipXZ - dir * 4.0f + right * 0.6f, lipY - 0.2f, new Vector3(2.0f, 1.6f, 1.8f), 30f, 47f);
            Rock("Outcrop Lip", lipXZ - dir * 1.45f, lipY - 0.22f, new Vector3(1.35f, 0.42f, 1.15f), 0f, 53f);
            // Shoulders framing the fall (kept clear of the widening sheet).
            float side = fallWidth * 0.65f + 1.35f + 0.45f;
            foreach (float s in new[] { -1f, 1f })
            {
                Rock("Outcrop Shoulder", lipXZ - dir * 0.4f + right * s * side, baseY + lipHeight * 0.3f,
                    new Vector3(1.35f, lipHeight * 0.48f, 1.7f), s * 20f, 60f + s * 3f);
                Rock("Outcrop Shoulder Top", lipXZ - dir * 1.0f + right * s * (side - 0.3f), lipY - 1.1f,
                    new Vector3(1.0f, 1.1f, 1.2f), s * -25f, 66f + s * 5f);
            }
            // Boulders half-sunk around the plunge pool, open to the sea.
            for (int i = 0; i < 6; i++)
            {
                float a = Mathf.Lerp(-110f, 110f, i / 5f) + RRange(-10f, 10f);
                var d = Quaternion.Euler(0f, a, 0f) * dir;
                if (Vector3.Dot(d, dir) < -0.2f) continue;
                float r = RRange(2.3f, 3.1f);
                if (Mathf.Abs(a) < 30f) r += 1.2f; // leave the front open
                float s = RRange(0.45f, 0.85f);
                Rock("Pool Rock", landing + d * r, -0.25f, new Vector3(s * 1.3f, s, s * 1.2f), RRange(0f, 360f), RRange(70f, 120f));
            }

            // A little spring welling up behind the lip, so the water comes from somewhere.
            var waterMat = Mats.Toon("WaterfallWater", Color.white, vertexColor: true, outline: false);
            Mats.SetColor(waterMat, "_ShadeColor", new Color(0.70f, 0.82f, 0.96f));
            Mats.SetFloat(waterMat, "_BandSoftness", 0.3f);
            Mats.SetFloat(waterMat, "_RimStrength", 0.45f);
            Mats.SetFloat(waterMat, "_AmbientStrength", 0.35f);
            var springMesh = SaveMesh(PM.Blob(5f, new Color(0.5f, 0.82f, 0.97f), new Color(0.42f, 0.74f, 0.92f), 0.05f, 1).ToMesh("LifeSpring"), "LifeSpring");
            var spring = MeshObj("Spring", outcrop, springMesh, waterMat, Vector3.zero, Quaternion.identity, Vector3.one, isStatic: false);
            spring.position = island.TransformPoint(new Vector3(lipXZ.x, lipY + 0.1f, lipXZ.z) - dir * 0.9f);
            spring.localScale = new Vector3(0.95f, 0.06f, 0.8f);

            // The falling water itself.
            var fallGo = new GameObject("Waterfall");
            fallGo.transform.SetParent(root, false);
            fallGo.transform.position = island.TransformPoint(new Vector3(lipXZ.x, lipY + 0.05f, lipXZ.z));
            fallGo.transform.rotation = Quaternion.LookRotation(dir);
            var fall = fallGo.AddComponent<Waterfall>();
            fall.height = lipY + 0.05f; // down to sea level
            fall.width = fallWidth;
            fall.throwDistance = throwDist;
            fall.bodyMaterial = waterMat;
            fall.fxMaterial = foamMat;

            // Clear trees and boulders the outcrop now stands in, and keep later modules off it.
            var nature = GameObject.Find("Nature");
            if (nature != null)
            {
                var doomed = new List<GameObject>();
                Vector3 c = island.TransformPoint(centreXZ);
                foreach (Transform t in nature.transform)
                {
                    Vector2 d = new Vector2(t.position.x - c.x, t.position.z - c.z);
                    if (d.sqrMagnitude < 6f * 6f) doomed.Add(t.gameObject);
                }
                foreach (var g in doomed) Object.DestroyImmediate(g);
            }
            Reserve(island.TransformPoint(centreXZ), 5.5f);
            Reserve(island.TransformPoint(landing), 3.5f);
        }
    }
}

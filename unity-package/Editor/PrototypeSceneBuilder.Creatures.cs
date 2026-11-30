using System.Collections.Generic;
using GodsRhythm.Game;
using UnityEditor;
using UnityEngine;
using B = GodsRhythm.EditorTools.ProceduralMeshes.Builder;
using PM = GodsRhythm.EditorTools.ProceduralMeshes;

namespace GodsRhythm.EditorTools
{
    // Stylised enemy models: the Silent Husk, the Mute Wisp and the Grey Warden, built to match the creator's
    // concept sheets (docs/concept-art/characters/silent_husk_*, mute_wisp_*, grey_warden_*). Bodies are
    // signed-distance sculpts (smoothly blended spheres, ellipsoids, capsules and boxes, with carved hollows and
    // painted colour zones) polygonised with surface nets; thin parts (coral, feathers, ribbons, rope, rags) are
    // swept tubes; carved armour is faceted (intersections of planes) so it reads as chiselled stone. Glowing
    // parts (coral bulbs, gold swirls, molten cracks, runes) are separate additive HelixGlow meshes. Colours are
    // the creatures' true colours: the runtime draws them grey (_Saturation) while silenced and floods the
    // colour back when they are freed.
    //
    // BuildHuskV2 / BuildWispV2 / BuildWardenV2 keep the exact contracts of BuildHusk / BuildWisp / BuildWarden
    // in the main builder (components, fields, child names, colliders, lock-on heights).
    public static partial class PrototypeSceneBuilder
    {
        // =====================================================================
        // Silent Husk
        // =====================================================================

        /// <summary>
        /// A Silent Husk: gaunt, hunched and long-limbed, with a big hairless head, huge glowing round eyes and a
        /// small sad mouth, ridged grey hide full of hollows, branching coral antlers with glowing bulbs, tattered
        /// seaweed-and-net cloth, rope wraps, big clawed feet and a barnacled driftwood club. Same contract as BuildHusk.
        /// </summary>
        private static void BuildHuskV2(Mats m, Vector3 p, string name)
        {
            var go = new GameObject(name);
            go.transform.position = p;
            var col = go.AddComponent<CapsuleCollider>();
            col.height = 1.7f;
            col.radius = 0.45f;
            col.center = new Vector3(0f, 0.85f, 0f);
            var body = new GameObject("Body").transform;
            body.SetParent(go.transform, false);

            CreatureHuskVisual(m, body, false);

            var husk = go.AddComponent<SilentHusk>();
            husk.bodyRenderers = body.GetComponentsInChildren<Renderer>();
            husk.body = body;
            go.AddComponent<LockOnTarget>().markerHeight = 2.1f;
        }

        private const float CreatureHuskEyeX = 0.085f, CreatureHuskEyeY = 1.39f, CreatureHuskEyeZ = 0.515f;

        /// <summary>
        /// The husk's visual parts under its Body: "Torso" (hide, hands, feet, coral, cloth, rope, shells,
        /// barnacles), "Rags" (fluttering cloth strips), "EyeL"/"EyeR" with a glowing "Glint" each (the runtime
        /// flares these), "Mouth", the "Club" (or the elder's "Staff") and the "SongGlow" coral bulbs. Shield
        /// husks are the hooded elder kind (sheet silent_husk_elder_front): bulkier, a hood and net shawl, golden
        /// veins, a tall driftwood staff in the right hand and the left arm held forward behind the shield
        /// (-0.42, 0.82, 0.5).
        /// </summary>
        private static void CreatureHuskVisual(Mats m, Transform body, bool shield)
        {
            if (SeHuskVisual(body, shield)) return; // stylised husk from the concept sheet (StylisedEnemies.cs); falls through on failure
            var kit = CreatureGetHuskKit(shield);
            MeshObj("Torso", body, kit.Torso, m.Creature, Vector3.zero, Quaternion.identity, Vector3.one, isStatic: false);
            MeshObj("Rags", body, kit.Rags, CreatureFlutterMaterial(), Vector3.zero, Quaternion.identity, Vector3.one, isStatic: false);
            foreach (float sx in new[] { -1f, 1f })
            {
                // A dark rim (the eyeball) with a big glowing iris filling it.
                Prim(PrimitiveType.Sphere, sx < 0 ? "EyeL" : "EyeR", body, new Vector3(sx * CreatureHuskEyeX, CreatureHuskEyeY, CreatureHuskEyeZ),
                    new Vector3(0.13f, 0.13f, 0.08f), m.Eye);
                CreatureNoShadow(Prim(PrimitiveType.Sphere, "Glint", body, new Vector3(sx * CreatureHuskEyeX, CreatureHuskEyeY, CreatureHuskEyeZ + 0.017f),
                    Vector3.one * 0.098f, m.Glow));
            }
            Prim(PrimitiveType.Sphere, "Mouth", body, new Vector3(0f, 1.268f, 0.548f), new Vector3(0.07f, 0.016f, 0.02f), m.Eye);
            MeshObj(shield ? "Staff" : "Club", body, kit.Club, m.Creature, kit.Grip, kit.ClubRot, Vector3.one, isStatic: false);
            var glow = CreatureGlowMaterial("CreatureSongGlow", new Color(1f, 0.78f, 0.56f), 1.1f, 0.45f, 3f);
            CreatureNoShadow(MeshObj("SongGlow", body, kit.Glow, glow, Vector3.zero, Quaternion.identity, Vector3.one, isStatic: false));
        }

        private sealed class CreatureHuskKit
        {
            public Mesh Torso, Club, Rags, Glow;
            public Vector3 Grip;
            public Quaternion ClubRot;
        }

        private static readonly Dictionary<string, CreatureHuskKit> CreatureHuskKits = new Dictionary<string, CreatureHuskKit>();

        private static CreatureHuskKit CreatureGetHuskKit(bool elder)
        {
            string key = elder ? "HuskV3Elder" : "HuskV3";
            if (CreatureHuskKits.TryGetValue(key, out var cached) && CreatureMeshAlive(cached.Torso) && CreatureMeshAlive(cached.Club)
                && CreatureMeshAlive(cached.Rags) && CreatureMeshAlive(cached.Glow))
                return cached;

            // ---------------- True colours (greyed by the runtime while silenced)
            Color hide = elder ? new Color(0.56f, 0.55f, 0.55f) : new Color(0.55f, 0.54f, 0.64f);
            Color hideDark = elder ? new Color(0.35f, 0.34f, 0.34f) : new Color(0.34f, 0.32f, 0.44f);
            Color face = elder ? new Color(0.74f, 0.72f, 0.69f) : new Color(0.73f, 0.72f, 0.78f);
            Color limb = Color.Lerp(hide, hideDark, 0.18f);
            Color socket = new Color(0.16f, 0.14f, 0.2f);
            Color nail = new Color(0.86f, 0.82f, 0.74f);
            Color claw = new Color(0.93f, 0.89f, 0.80f);
            Color coral0 = elder ? new Color(0.62f, 0.50f, 0.55f) : new Color(0.58f, 0.52f, 0.74f);
            Color coral1 = elder ? new Color(0.99f, 0.70f, 0.60f) : new Color(0.97f, 0.62f, 0.78f);
            Color bulb = new Color(1f, 0.91f, 0.80f);
            Color cloth = elder ? new Color(0.45f, 0.49f, 0.42f) : new Color(0.40f, 0.52f, 0.58f);
            Color clothDark = elder ? new Color(0.26f, 0.28f, 0.23f) : new Color(0.24f, 0.32f, 0.38f);
            Color moss = new Color(0.58f, 0.57f, 0.26f);
            Color net = new Color(0.78f, 0.67f, 0.48f);
            Color rope = new Color(0.76f, 0.61f, 0.40f), ropeDark = new Color(0.52f, 0.39f, 0.25f);
            Color shellA = new Color(0.98f, 0.91f, 0.80f), shellB = new Color(0.91f, 0.64f, 0.50f);
            Color barn = new Color(0.90f, 0.87f, 0.80f), barnHole = new Color(0.22f, 0.20f, 0.20f);
            Color vein = new Color(0.94f, 0.76f, 0.38f);
            Color wood = new Color(0.58f, 0.43f, 0.30f), woodDark = new Color(0.36f, 0.26f, 0.19f), bleached = new Color(0.80f, 0.74f, 0.64f);
            float w = elder ? 1.14f : 1f;  // torso breadth
            float g = elder ? 1.32f : 1f;  // limb girth (the elder is sturdier, the plain husk gaunt)
            var id = Quaternion.identity;
            var rng = new CreatureRng(elder ? 71u : 37u);

            // ---------------- Body and head: one hunched sculpt
            var s = new CreatureShape(0.03f);
            s.Ellipsoid(CV(0f, 0.80f, -0.06f), CV(0.15f * w, 0.12f, 0.12f * w), id, hide, 0f);                          // pelvis
            s.Ellipsoid(CV(0f, 0.93f, -0.01f), CV(0.13f * w, 0.12f, 0.11f * w), Quaternion.Euler(25f, 0f, 0f), hide, 0.07f); // thin waist
            s.Ellipsoid(CV(0f, 1.09f, 0.07f), CV(0.21f * w, 0.17f, 0.16f * w), Quaternion.Euler(40f, 0f, 0f), hide, 0.08f); // ribcage, leaning forward
            s.Sphere(CV(0f, 1.17f, -0.01f), 0.13f * w, Color.Lerp(hide, hideDark, 0.3f), 0.08f);                        // hunched upper back
            foreach (float sx in new[] { -1f, 1f })
            {
                s.Sphere(CV(sx * 0.19f * w, 1.19f, 0.11f), 0.075f * g, hide, 0.05f);                                     // bony shoulders
                s.Capsule(CV(sx * 0.05f, 1.2f, 0.2f), CV(sx * 0.17f * w, 1.2f, 0.15f), 0.025f, 0.025f, hide, 0.03f);      // collarbones
            }
            s.Capsule(CV(0f, 1.20f, 0.13f), CV(0f, 1.30f, 0.27f), 0.065f * g, 0.06f, hide, 0.05f);                         // neck thrust forward
            s.Ellipsoid(CV(0f, 1.41f, 0.35f), CV(0.185f, 0.175f, 0.2f), id, hide, 0.05f);                                  // big bald cranium
            s.Sphere(CV(0f, 1.45f, 0.26f), 0.15f, hide, 0.06f);                                                          // the back of the skull
            s.Ellipsoid(CV(0f, 1.31f, 0.45f), CV(0.13f, 0.10f, 0.11f), id, face, 0.05f);                                  // lower face
            s.Sphere(CV(0f, 1.24f, 0.48f), 0.045f, face, 0.03f);                                                         // little chin
            foreach (float sx in new[] { -1f, 1f })
            {
                s.Sphere(CV(sx * 0.10f, 1.34f, 0.48f), 0.045f, face, 0.03f);                                            // cheekbones
                s.Capsule(CV(sx * 0.16f, 1.445f, 0.47f), CV(sx * 0.03f, 1.475f, 0.53f), 0.022f, 0.02f, hide, 0.025f);   // sad brows (inner ends up)
                s.Ellipsoid(CV(sx * 0.17f, 1.37f, 0.33f), CV(0.02f, 0.05f, 0.035f), Quaternion.Euler(0f, sx * 20f, 0f), hide, 0.02f); // ear nubs
            }
            s.Sphere(CV(0f, 1.335f, 0.555f), 0.018f, face, 0.015f);                                                      // tiny nose
            foreach (float sx in new[] { -1f, 1f })
            {
                s.CutSphere(CV(sx * 0.009f, 1.327f, 0.572f), 0.006f, 0.003f);                                            // nostrils
                s.CutEllipsoid(CV(sx * CreatureHuskEyeX, CreatureHuskEyeY, 0.545f), CV(0.072f, 0.072f, 0.05f), id, 0.02f); // round eye sockets
                s.CutEllipsoid(CV(sx * 0.03f, 1.262f, 0.552f), CV(0.016f, 0.007f, 0.014f), Quaternion.Euler(0f, 0f, sx * 25f), 0.004f); // drooping mouth corners
            }
            s.CutEllipsoid(CV(0f, 1.268f, 0.556f), CV(0.035f, 0.01f, 0.02f), id, 0.006f);                                 // the small sad mouth

            // Long thin arms. The plain husk drags its club; the elder holds its staff up and its left arm forward
            // behind the shield.
            Vector3 shR = CV(0.2f * w, 1.18f, 0.11f), shL = CV(-0.2f * w, 1.18f, 0.11f);
            Vector3 elR, wrR, elL, wrL;
            if (elder) { elR = CV(0.33f * w, 0.93f, 0.10f); wrR = CV(0.42f * w, 0.98f, 0.27f); elL = CV(-0.38f, 0.94f, 0.04f); wrL = CV(-0.40f, 0.86f, 0.22f); }
            else { elR = CV(0.30f, 0.86f, 0.17f); wrR = CV(0.31f, 0.56f, 0.25f); elL = CV(-0.29f, 0.87f, 0.12f); wrL = CV(-0.30f, 0.57f, 0.18f); }
            void Arm(Vector3 sh, Vector3 el, Vector3 wr)
            {
                s.Capsule(sh, el, 0.052f * g, 0.042f * g, hide, 0.04f);
                s.Sphere(el, 0.047f * g, limb, 0.03f);                                                                   // knobbly elbow
                s.Capsule(el, wr, 0.046f * g, 0.036f * g, limb, 0.03f);
            }
            Arm(shR, elR, wrR);
            Arm(shL, elL, wrL);
            // Long legs with knobbly knees, bent under the hunched body.
            var hips = new Vector3[2]; var knees = new Vector3[2]; var ankles = new Vector3[2];
            for (int i = 0; i < 2; i++)
            {
                float sx = i == 0 ? -1f : 1f;
                hips[i] = CV(sx * 0.09f * w, 0.8f, -0.06f); knees[i] = CV(sx * 0.13f * w, 0.47f, 0.07f); ankles[i] = CV(sx * 0.13f * w, 0.13f, -0.03f);
                s.Capsule(hips[i], knees[i], 0.065f * g, 0.05f * g, hide, 0.05f);
                s.Sphere(knees[i], 0.056f * g, limb, 0.03f);
                s.Capsule(knees[i], ankles[i], 0.05f * g, 0.035f * g, limb, 0.03f);
                s.Ellipsoid(CV(sx * 0.13f * w, 0.35f, 0.0f), CV(0.042f, 0.08f, 0.042f) * g, Quaternion.Euler(-15f, 0f, 0f), limb, 0.03f); // calf
            }

            // Ribs showing through the hide, and hollows (holes) worn into it.
            Vector3 ribC = CV(0f, 1.09f, 0.07f);
            foreach (float sx in new[] { -1f, 1f })
                for (int k = 0; k < 3; k++)
                {
                    Vector3 a = CreatureSurface(s, ribC, CV(sx * 0.9f, 0.35f - 0.25f * k, 0.45f));
                    Vector3 b2 = CreatureSurface(s, ribC, CV(sx * 0.45f, 0.3f - 0.25f * k, 0.9f));
                    s.Capsule(a, b2, 0.012f, 0.01f, Color.Lerp(hide, face, 0.2f), 0.018f);
                }
            void Hollow(Vector3 from, Vector3 dir, float r)
            {
                dir.Normalize();
                Vector3 hit = CreatureSurface(s, from, dir);
                s.CutSphere(hit + dir * (r * 0.35f), r, 0.012f);
            }
            foreach (float sx in new[] { -1f, 1f })
            {
                Hollow(ribC, CV(sx, 0.2f, 0.3f), 0.03f);
                Hollow(ribC, CV(sx * 0.8f, -0.3f, 0.6f), 0.022f);
                Hollow(ribC, CV(sx * 0.5f, 0.3f, -1f), 0.035f);
                Hollow(CV(0f, 0.93f, -0.01f), CV(sx, 0f, 0.2f), 0.02f);
                Hollow(CV(0f, 0.80f, -0.06f), CV(sx * 0.6f, 0f, -1f), 0.022f);
                Hollow(Vector3.Lerp(hips[sx < 0 ? 0 : 1], knees[sx < 0 ? 0 : 1], 0.45f), CV(sx, 0f, 0.3f), 0.018f);
            }
            Hollow(ribC, CV(0.3f, -0.2f, 1f), 0.025f);
            Hollow(ribC, CV(0f, -0.2f, -1f), 0.03f);
            Hollow(CV(0f, 1.17f, -0.01f), CV(-0.2f, 0.6f, -1f), 0.028f);

            // Colour zones: pale face, dark socket rims, darker back, and (elder) golden veins.
            s.PaintEllipsoid(CV(0f, 1.33f, 0.52f), CV(0.17f, 0.15f, 0.08f), id, face, 0.04f);
            foreach (float sx in new[] { -1f, 1f })
                s.PaintSphere(CV(sx * CreatureHuskEyeX, CreatureHuskEyeY, 0.535f), 0.082f, socket, 0.012f);
            s.PaintEllipsoid(CV(0f, 1.268f, 0.55f), CV(0.045f, 0.018f, 0.03f), id, socket, 0.006f);
            s.PaintEllipsoid(CV(0f, 1.1f, -0.2f), CV(0.3f, 0.3f, 0.15f), id, hideDark, 0.08f);
            if (elder)
            {
                Vector3[,] segs =
                {
                    { shL, elL }, { elL, wrL }, { shR, elR }, { elR, wrR }, { hips[0], knees[0] }, { knees[0], ankles[0] },
                    { hips[1], knees[1] }, { knees[1], ankles[1] }, { CV(0f, 1.15f, 0.05f), CV(0f, 0.82f, -0.04f) },
                };
                for (int i = 0; i < segs.GetLength(0); i++)
                {
                    Vector3 a = segs[i, 0], e = segs[i, 1];
                    Vector3 outward = (a + e) * 0.5f; outward.y = 0f; outward.z += 0.6f;
                    Vector3 prev = Vector3.zero;
                    for (int k = 0; k <= 6; k++)
                    {
                        float t = k / 6f;
                        Vector3 pAx = Vector3.Lerp(a, e, Mathf.Lerp(0.1f, 0.9f, t)) + Vector3.Cross((e - a).normalized, outward.normalized) * (0.015f * Mathf.Sin(k * 2.3f + i));
                        Vector3 hit = CreatureSurface(s, pAx, outward);
                        if (k > 0) s.PaintCapsule(prev, hit, 0.009f, 0.008f, vein, 0.004f);
                        prev = hit;
                    }
                }
            }
            s.Post = (q, n, c) =>
            {
                // Ridged, wrinkled hide: long streaks along the limbs plus mottling.
                float r = Mathf.Abs(CreatureNoise(new Vector3(q.x * 22f, q.y * 5f, q.z * 22f), 11f));
                c *= 0.8f + 0.26f * CreatureSmooth(0f, 0.1f, r);
                return c * (0.94f + 0.1f * CreatureNoise(q * 9f, 2f));
            };
            float HideField(Vector3 q) => s.Eval(q) + 0.0035f * CreatureNoise(new Vector3(q.x * 34f, q.y * 9f, q.z * 34f), 5f);

            var b = new B();
            s.MeshWith(b, HideField, 0.018f, 0.05f, 0.38f); // fine enough for a smooth silhouette (0.03 read as blocky)

            // ---------------- Long-fingered hands and big clawed feet
            var hR = new CreatureShape(0.015f);
            Vector3 grip = CreatureHuskHand(hR, wrR, wrR - elR, 1f, elder ? 1.2f : 1.05f, limb, nail, true);
            hR.Mesh(b, 0.006f, 0.015f, 0.35f);
            var hL = new CreatureShape(0.015f);
            CreatureHuskHand(hL, wrL, wrL - elL, -1f, elder ? 1.15f : 1.05f, limb, nail, elder);
            hL.Mesh(b, 0.006f, 0.015f, 0.35f);
            for (int i = 0; i < 2; i++)
            {
                var fs = new CreatureShape(0.015f);
                CreatureClawFoot(fs, ankles[i], elder ? 1.2f : 1f, limb, claw, i == 0 ? -1f : 1f);
                fs.ClipPlane(CV(0f, 0.004f, 0f), Vector3.down, 0.008f);
                fs.Mesh(b, 0.0075f, 0.02f, 0.32f);
            }

            // ---------------- Coral antlers: its lost song, branching from the back and shoulders
            var gb = new B();
            float cr = elder ? 1.55f : 1f;
            void Tree(Vector3 from, Vector3 dir, float len, float rad, int depth)
            {
                Vector3 hit = CreatureSurface(s, from, dir.normalized);
                CreatureCoralTree(b, gb, hit - dir.normalized * 0.03f, dir, len, rad, depth, depth, coral0, coral1, bulb, rng);
            }
            foreach (float sx in new[] { -1f, 1f })
            {
                Tree(CV(sx * 0.08f, 1.17f, 0f), CV(sx * 0.55f, 0.8f, -0.35f), 0.24f * (elder ? 1.1f : 1f), 0.028f * cr, elder ? 2 : 3);
                Tree(CV(sx * 0.15f, 1.19f, 0.1f), CV(sx * 0.9f, 0.5f, 0.05f), 0.2f, 0.024f * cr, 2);
            }
            Tree(CV(0f, 1.2f, 0.05f), CV(0.05f, 1f, -0.5f), 0.22f * (elder ? 1.15f : 1f), 0.027f * cr, elder ? 2 : 3);
            Tree(CV(0.04f, 1.02f, -0.05f), CV(0.3f, 0.5f, -1f), 0.14f, 0.02f * cr, 2);
            Tree(CV(-0.05f, 1.08f, -0.04f), CV(-0.4f, 0.6f, -1f), 0.15f, 0.02f * cr, 2);

            // ---------------- Cloth: a tattered seaweed shawl with a net (the elder's covers its head as a hood)
            float clothTh = 0.022f;
            float Hem(Vector3 q)
            {
                float ang = Mathf.Atan2(q.x, q.z - 0.05f);
                float baseY = elder ? 1.0f + 0.09f * Mathf.Cos(ang) : 0.96f + 0.1f * Mathf.Cos(ang);
                float tat = Mathf.Pow(0.5f + 0.5f * Mathf.Sin(ang * 7f + 1.3f + 2f * CreatureNoise(q * 3f, 4f)), 4f);
                return baseY - 0.09f * tat;
            }
            float Region(Vector3 q)
            {
                float r = Mathf.Max(Hem(q) - q.y, Mathf.Abs(q.x) - 0.35f * w);
                if (!elder) return Mathf.Max(r, Mathf.Max(q.y - 1.27f, q.z - 0.36f)); // stop below the neck, clear of the chin
                float ex = q.x / 0.17f, ey = (q.y - 1.37f) / 0.15f;
                float opening = Mathf.Max((Mathf.Sqrt(ex * ex + ey * ey) - 1f) * 0.15f, 0.36f - q.z);
                return Mathf.Max(r, -opening);
            }
            float Cloth(Vector3 q)
            {
                float reg = Region(q);
                if (reg > 0.04f) return reg;
                float d = s.Eval(q);
                float gap = 0.016f + (elder ? 0.03f * CreatureSmooth(1.2f, 1.42f, q.y) : 0f);
                float f = Mathf.Abs(d - gap - clothTh * 0.5f) - clothTh * 0.5f;
                f = CreatureSMax(f, reg, 0.008f);
                float holes = (CreatureNoise(q * 15f, elder ? 21f : 13f) - (elder ? 0.36f : 0.27f)) * 0.08f;
                return Mathf.Max(f, holes);
            }
            Color ClothCol(Vector3 q, Vector3 n)
            {
                Color c = Color.Lerp(cloth, clothDark, Mathf.Clamp01(0.5f + CreatureNoise(q * 5f, 8f) * 1.4f));
                c = Color.Lerp(c, moss, Mathf.Clamp01(CreatureNoise(q * 7f, 3f) * 3f - 0.4f) * 0.8f);
                if (!elder && q.z < 0.12f)
                {
                    float u = Mathf.Repeat((q.x + q.y) * 14f, 1f), v = Mathf.Repeat((q.x - q.y) * 14f, 1f);
                    if (Mathf.Min(Mathf.Abs(u - 0.5f), Mathf.Abs(v - 0.5f)) < 0.1f) c = net;
                }
                return c * (0.9f + 0.12f * CreatureNoise(q * 20f, 6f));
            }
            if (elder) CreatureNets(b, Cloth, ClothCol, CV(-0.45f * w, 0.78f, -0.32f), CV(0.45f * w, 1.68f, 0.66f), 0.011f, 0.02f, 0.3f, 0f);
            else CreatureNets(b, Cloth, ClothCol, CV(-0.42f * w, 0.72f, -0.3f), CV(0.42f * w, 1.33f, 0.48f), 0.009f, 0.02f, 0.3f, 0f);

            // Rags hanging from the shawl's hem, and a rope belt with a skirt of strips.
            var rb = new B();
            for (int i = 0; i < 18; i++)
            {
                float ang = (i + rng.Range(-0.3f, 0.3f)) / 18f * Mathf.PI * 2f;
                Vector3 dir = new Vector3(Mathf.Sin(ang), 0f, Mathf.Cos(ang));
                float hy = Hem(new Vector3(dir.x * 0.2f, 1f, 0.05f + dir.z * 0.2f)) + 0.012f;
                Vector3 from = new Vector3(0f, hy, 0.05f);
                if (s.Eval(from) >= 0f) continue;
                Vector3 top = CreatureSurface(s, from, dir) + dir * (0.016f + clothTh);
                if (Mathf.Abs(top.x) > 0.33f * w) continue;
                CreatureRag(rb, top, dir, Vector3.down, rng.Range(0.1f, 0.26f) * (elder ? 1.2f : 1f), rng.Range(0.016f, 0.03f), cloth, moss, i * 1.7f);
            }
            if (elder)
            {
                // Long strands falling either side of the face from the hood's rim.
                foreach (float sx in new[] { -1f, 1f })
                    for (int k = 0; k < 3; k++)
                    {
                        Vector3 top = CV(sx * (0.16f + 0.02f * k), 1.42f - 0.08f * k, 0.44f - 0.03f * k);
                        CreatureRag(rb, top, CV(sx * 0.4f, 0f, 1f), Vector3.down, rng.Range(0.16f, 0.3f), rng.Range(0.014f, 0.022f), moss, cloth, k * 2.1f + sx);
                    }
            }
            var belt = new Vector3[20];
            for (int i = 0; i < belt.Length; i++)
            {
                float ang = i / (float)belt.Length * Mathf.PI * 2f;
                Vector3 dir = new Vector3(Mathf.Sin(ang), 0f, Mathf.Cos(ang));
                belt[i] = CreatureSurface(s, CV(0f, 0.875f, -0.04f), dir) + dir * 0.01f;
            }
            CreatureRopeLoop(b, belt, 0.012f, rope, ropeDark);
            var belt2 = new Vector3[belt.Length];
            for (int i = 0; i < belt.Length; i++) belt2[i] = belt[i] + Vector3.down * 0.022f + (belt[i] - CV(0f, belt[i].y, -0.04f)).normalized * 0.002f;
            CreatureRopeLoop(b, belt2, 0.011f, rope, ropeDark);
            for (int i = 0; i < 16; i++)
            {
                float ang = (i + 0.5f) / 16f * Mathf.PI * 2f;
                Vector3 dir = new Vector3(Mathf.Sin(ang), 0f, Mathf.Cos(ang));
                Vector3 top = CreatureSurface(s, CV(0f, 0.85f, -0.04f), dir) + dir * 0.012f;
                float len = (0.14f + 0.16f * Mathf.Abs(Mathf.Cos(ang)) + rng.Range(0f, 0.05f)) * (elder ? 1.15f : 1f);
                CreatureRag(rb, top, dir, Vector3.down, len, rng.Range(0.03f, 0.045f), i % 3 == 0 ? clothDark : cloth, moss, i * 2.9f);
            }

            // Rope wraps on wrists and ankles.
            CreatureRopeCoil(b, Vector3.Lerp(wrR, elR, 0.05f), Vector3.Lerp(wrR, elR, 0.32f), 0.036f * g + 0.012f, 4f, 0.009f, rope, ropeDark);
            CreatureRopeCoil(b, Vector3.Lerp(wrL, elL, 0.05f), Vector3.Lerp(wrL, elL, 0.3f), 0.036f * g + 0.012f, 3.5f, 0.009f, rope, ropeDark);
            for (int i = 0; i < 2; i++)
                CreatureRopeCoil(b, ankles[i] + CV(0f, 0.02f, 0f), Vector3.Lerp(ankles[i], knees[i], 0.25f), 0.036f * g + 0.012f, 3f, 0.009f, rope, ropeDark);

            // Shells and barnacles.
            void ShellAt(Vector3 from, Vector3 dir, float size, float lift)
            {
                dir.Normalize();
                Vector3 hit = CreatureSurface(s, from, dir) + dir * lift;
                Vector3 up = Vector3.up - dir * Vector3.Dot(Vector3.up, dir);
                if (up.sqrMagnitude < 1e-4f) up = Vector3.forward;
                CreatureScallop(b, hit, dir, -up.normalized, size, shellA, shellB);
            }
            void BarnacleAt(Vector3 from, Vector3 dir, float r)
            {
                dir.Normalize();
                CreatureBarnacle(b, CreatureSurface(s, from, dir) - dir * 0.004f, dir, r, barn, barnHole);
            }
            float clothLift = 0.016f + clothTh + 0.003f;
            ShellAt(ribC, CV(-0.25f, 0.35f, -1f), 0.06f, clothLift);
            ShellAt(CV(0f, 1.17f, -0.01f), CV(0.5f, 0.25f, -1f), 0.05f, clothLift);
            ShellAt(CV(0f, 0.86f, -0.04f), CV(-0.9f, 0f, 0.45f), 0.045f, 0.03f);
            ShellAt(CV(0f, 0.86f, -0.04f), CV(0.95f, 0f, -0.2f), 0.04f, 0.03f);
            foreach (float sx in new[] { -1f, 1f })
                for (int k = 0; k < 3; k++)
                    BarnacleAt(elder ? CV(sx * 0.19f * w, 1.19f, 0.11f) : CV(sx * 0.12f, 1.16f, 0f),
                        CV(sx * (0.3f + 0.25f * k), 1f, -0.2f + 0.25f * k), 0.016f + 0.004f * (k % 2));
            if (elder)
            {
                // Barnacles crusting the elder's limbs and a net necklace with a big shell.
                foreach (var seg in new[] { (shL, elL), (elL, wrL), (knees[0], ankles[0]), (knees[1], ankles[1]), (elR, wrR) })
                    for (int k = 0; k < 3; k++)
                    {
                        Vector3 pAx = Vector3.Lerp(seg.Item1, seg.Item2, 0.25f + 0.25f * k);
                        Vector3 outward = new Vector3(pAx.x, 0f, 0.5f);
                        BarnacleAt(pAx, outward, 0.014f + 0.005f * (k % 2));
                    }
                float neckLift = 0.016f + clothTh + 0.03f;
                Vector3 NeckPt(float x, float y)
                {
                    Vector3 dir = new Vector3(x / 0.16f * 0.6f, 0.1f, 1f).normalized;
                    return CreatureSurface(s, CV(0f, y, 0.07f), dir) + dir * neckLift;
                }
                var loops = new List<Vector3[]>();
                foreach (float sag in new[] { 0.1f, 0.15f, 0.2f })
                {
                    var pts = new Vector3[11];
                    for (int k = 0; k < pts.Length; k++)
                    {
                        float t = k / (pts.Length - 1f);
                        pts[k] = NeckPt(Mathf.Lerp(-0.15f, 0.15f, t) * w, 1.2f - sag * Mathf.Sin(t * Mathf.PI));
                    }
                    loops.Add(pts);
                    CreatureRopeLine(b, pts, 0.0055f, net, ropeDark);
                }
                for (int k = 1; k < 10; k += 2)
                    CreatureRopeLine(b, new[] { loops[0][k], loops[1][k], loops[2][k] }, 0.005f, net, ropeDark);
                Vector3 shellPos = NeckPt(0f, 1.0f);
                CreatureScallop(b, shellPos, CV(0f, 0.1f, 1f).normalized, Vector3.down, 0.075f, shellA, shellB);
            }

            // ---------------- The weapon: a barnacled driftwood club, or the elder's tall staff
            Mesh weapon;
            Quaternion weaponRot;
            if (elder)
            {
                weaponRot = Quaternion.Euler(0f, 0f, -3f);
                var staff = CreatureHuskStaff(grip, wood, woodDark, bleached, barn, barnHole, rope, ropeDark, out Vector3 tipLocal);
                weapon = SaveMesh(staff.ToMesh(key + "Staff"), key + "Staff");
                Vector3 tip = grip + weaponRot * tipLocal;
                CreatureBall(gb, tip, Vector3.one * 0.03f, id, Color.white, Color.white, 8, 5, 1f);
            }
            else
            {
                weaponRot = Quaternion.FromToRotation(Vector3.up, CV(0.1f, -0.3f, 0.95f).normalized); // dragged low, the head just off the ground
                var club = CreatureHuskClub(wood, woodDark, bleached, barn, barnHole, rope, ropeDark, moss, Quaternion.Inverse(weaponRot) * Vector3.down);
                weapon = SaveMesh(club.ToMesh(key + "Club"), key + "Club");
            }

            var kit = new CreatureHuskKit
            {
                Torso = SaveMesh(b.ToMesh(key), key),
                Rags = SaveMesh(rb.ToMesh(key + "Rags"), key + "Rags"),
                Glow = SaveMesh(gb.ToMesh(key + "Glow"), key + "Glow"),
                Club = weapon,
                Grip = grip,
                ClubRot = weaponRot,
            };
            CreatureHuskKits[key] = kit;
            return kit;
        }

        /// <summary>
        /// A long-fingered husk hand (palm, four knuckled fingers, thumb, pale nails) at the wrist pointing along
        /// 'along'; sx mirrors it. Fist curls the fingers round a grip. Returns where a held weapon passes.
        /// </summary>
        private static Vector3 CreatureHuskHand(CreatureShape hs, Vector3 wrist, Vector3 along, float sx, float sc, Color skin, Color nail, bool fist)
        {
            Quaternion r = Quaternion.FromToRotation(Vector3.down, along.normalized);
            Vector3 H(float x, float y, float z) => wrist + r * (new Vector3(sx * x, y, z) * sc);
            hs.Capsule(H(0f, 0.03f, 0f), H(0.005f, -0.04f, 0.005f), 0.04f * sc, 0.038f * sc, skin, 0.015f * sc);
            hs.Ellipsoid(H(0.005f, -0.085f, 0.01f), new Vector3(0.032f, 0.06f, 0.055f) * sc, r, skin, 0.025f * sc);
            for (int f = 0; f < 4; f++)
            {
                float zo = (f - 1.5f) * 0.026f;
                float lk = f == 0 || f == 3 ? 0.85f : 1f;
                Vector3 k0 = H(0.004f, -0.135f, zo);
                Vector3 k1, k2, k3;
                if (fist) { k1 = H(-0.03f, -0.175f, zo); k2 = H(-0.06f, -0.16f, zo); k3 = H(-0.068f, -0.128f, zo); }
                else { k1 = H(-0.006f, -0.135f - 0.06f * lk, zo * 1.15f); k2 = H(-0.02f, -0.135f - 0.105f * lk, zo * 1.25f); k3 = H(-0.04f, -0.135f - 0.14f * lk, zo * 1.3f); }
                hs.Sphere(k0, 0.017f * sc, skin, 0.008f * sc);
                hs.Capsule(k0, k1, 0.015f * sc, 0.013f * sc, skin, 0.006f * sc);
                hs.Capsule(k1, k2, 0.013f * sc, 0.011f * sc, skin, 0.005f * sc);
                hs.Capsule(k2, k3, 0.011f * sc, 0.009f * sc, skin, 0.004f * sc);
                hs.PaintSphere(k3 + (k3 - k2).normalized * (0.006f * sc), 0.011f * sc, nail, 0.003f * sc);
            }
            Vector3 t0 = H(-0.02f, -0.05f, 0.05f), t1 = H(-0.035f, -0.095f, 0.075f);
            Vector3 t2 = fist ? H(-0.06f, -0.13f, 0.045f) : H(-0.05f, -0.135f, 0.08f);
            hs.Capsule(t0, t1, 0.017f * sc, 0.014f * sc, skin, 0.008f * sc);
            hs.Capsule(t1, t2, 0.014f * sc, 0.011f * sc, skin, 0.005f * sc);
            hs.PaintSphere(t2 + (t2 - t1).normalized * (0.006f * sc), 0.011f * sc, nail, 0.003f * sc);
            return H(-0.035f, -0.15f, 0f);
        }

        /// <summary>A big clawed foot: heel, long sole, three knuckled toes with long pale claws and a dewclaw.</summary>
        private static void CreatureClawFoot(CreatureShape fs, Vector3 ankle, float sc, Color skin, Color claw, float sx)
        {
            Vector3 ballP = new Vector3(ankle.x, 0.045f * sc, ankle.z + 0.08f * sc);
            fs.Sphere(ankle, 0.045f * sc, skin, 0.02f * sc);
            fs.Sphere(new Vector3(ankle.x, 0.045f * sc, ankle.z - 0.035f * sc), 0.045f * sc, skin, 0.03f * sc);
            fs.Capsule(ankle, ballP, 0.042f * sc, 0.045f * sc, skin, 0.03f * sc);
            fs.Ellipsoid(ballP + new Vector3(0f, -0.005f, -0.03f) * sc, new Vector3(0.06f, 0.035f, 0.07f) * sc, Quaternion.identity, skin, 0.03f * sc);
            for (int t = -1; t <= 1; t++)
            {
                float a = (t * 22f + sx * 8f) * Mathf.Deg2Rad;
                Vector3 d = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
                Vector3 p1 = ballP + d * (0.07f * sc) + Vector3.down * (0.008f * sc);
                Vector3 p2 = p1 + d * (0.05f * sc) + Vector3.down * (0.008f * sc);
                Vector3 p3 = p2 + d * (0.045f * sc) + Vector3.down * (0.022f * sc);
                fs.Capsule(ballP + d * 0.02f * sc, p1, 0.03f * sc, 0.026f * sc, skin, 0.012f * sc);
                fs.Sphere(p1, 0.027f * sc, skin, 0.008f * sc);
                fs.Capsule(p1, p2, 0.026f * sc, 0.021f * sc, skin, 0.008f * sc);
                fs.Capsule(p2, p3, 0.019f * sc, 0.0085f * sc, claw, 0.004f * sc); // chunky claw with a rounded tip
            }
            Vector3 dew = new Vector3(ankle.x - sx * 0.02f * sc, 0.03f * sc, ankle.z - 0.09f * sc);
            fs.Capsule(new Vector3(ankle.x, 0.05f * sc, ankle.z - 0.04f * sc), dew, 0.016f * sc, 0.0075f * sc, claw, 0.006f * sc);
        }

        /// <summary>A knotted driftwood club along +Y (grip at the origin), barnacle-crusted, rope-bound, splintered at the end.</summary>
        private static B CreatureHuskClub(Color wood, Color woodDark, Color bleached, Color barn, Color hole, Color rope, Color ropeDark, Color weed, Vector3 down)
        {
            var cs = new CreatureShape(0.03f);
            Vector3[] path = { CV(0f, -0.12f, 0f), CV(0.01f, 0.15f, 0f), CV(0.02f, 0.4f, 0.01f), CV(0f, 0.6f, 0.03f), CV(-0.02f, 0.78f, 0.02f), CV(0f, 0.92f, 0f) };
            float[] rad = { 0.04f, 0.038f, 0.05f, 0.075f, 0.095f, 0.09f };
            for (int i = 0; i < path.Length - 1; i++)
                cs.Capsule(path[i], path[i + 1], rad[i], rad[i + 1], Color.Lerp(woodDark, wood, i / 4f), 0.03f);
            cs.Sphere(CV(0.07f, 0.74f, 0.03f), 0.055f, wood, 0.04f);
            cs.Sphere(CV(-0.06f, 0.82f, -0.04f), 0.05f, wood, 0.04f);
            cs.Sphere(CV(0.05f, 0.5f, -0.03f), 0.035f, woodDark, 0.03f);
            cs.Sphere(CV(-0.03f, -0.12f, 0.01f), 0.045f, woodDark, 0.02f);
            // Splintered, hollow end.
            cs.CutSphere(CV(0f, 0.98f, 0f), 0.06f, 0.012f);
            for (int k = 0; k < 6; k++)
            {
                float a = k / 6f * Mathf.PI * 2f + 0.4f;
                Vector3 o = CV(Mathf.Cos(a), 0f, Mathf.Sin(a));
                cs.Capsule(CV(0f, 0.86f, 0f) + o * 0.06f, CV(0f, 0.97f + 0.04f * (k % 3), 0f) + o * (0.07f + 0.01f * (k % 2)), 0.026f, 0.012f, bleached, 0.012f); // blunt splinters
            }
            // Barnacles crusting the head end.
            for (int i = 0; i < 12; i++)
            {
                float a = i * 2.4f, y = 0.5f + (i % 6) * 0.07f;
                Vector3 d = CV(Mathf.Cos(a), 0.15f, Mathf.Sin(a)).normalized;
                Vector3 hit = CreatureSurface(cs, CV(0f, y, 0.01f), d);
                float r = 0.022f + 0.008f * (i % 3);
                cs.Sphere(hit + d * 0.004f, r, barn, 0.01f);
                cs.CutSphere(hit + d * (r + 0.006f), r * 0.55f, 0.005f);
            }
            cs.Post = (p, n, c) =>
            {
                float grain = CreatureNoise(new Vector3(p.x * 30f, p.y * 4f, p.z * 30f), 3f);
                c *= 0.84f + 0.24f * grain;
                return Color.Lerp(c, bleached, Mathf.Clamp01(n.y * 0.5f + 0.2f) * 0.25f);
            };
            var b = new B();
            cs.Mesh(b, 0.011f, 0.035f, 0.35f);
            // Rope bindings at the grip and round the head.
            CreatureRopeCoil(b, CV(0.005f, 0.02f, 0f), CV(0.01f, 0.16f, 0f), 0.05f, 5f, 0.01f, rope, ropeDark);
            CreatureRopeCoil(b, CV(0.005f, 0.52f, 0.02f), CV(0f, 0.62f, 0.03f), 0.088f, 3f, 0.011f, rope, ropeDark);
            // Seaweed hanging off it.
            Vector3 dn = down.normalized;
            for (int k = 0; k < 3; k++)
            {
                Vector3 top = CV(0.02f * k, 0.58f + 0.08f * k, 0f) + Vector3.Cross(Vector3.up, dn).normalized * 0.05f;
                CreatureRag(b, top, Vector3.Cross(Vector3.up, dn).normalized, dn, 0.12f + 0.05f * k, 0.012f, weed, Color.Lerp(weed, Color.black, 0.3f), k * 1.9f);
            }
            return b;
        }

        /// <summary>
        /// The elder's staff along +Y with the grip at the origin, standing on the ground (the grip is at 'grip' in
        /// body space): gnarled, rope-wound, barnacled, with a hooked crook at the top. Returns the crook tip.
        /// </summary>
        private static B CreatureHuskStaff(Vector3 grip, Color wood, Color woodDark, Color bleached, Color barn, Color hole, Color rope, Color ropeDark, out Vector3 tipLocal)
        {
            float y0 = -grip.y + 0.01f, y1 = 1.9f - grip.y;
            var cs = new CreatureShape(0.03f);
            const int n = 8;
            Vector3 prev = CV(0f, y0, 0f);
            for (int i = 1; i <= n; i++)
            {
                float t = i / (float)n;
                Vector3 pt = CV(0.015f * Mathf.Sin(t * 9f), Mathf.Lerp(y0, y1, t), 0.012f * Mathf.Cos(t * 7f));
                cs.Capsule(prev, pt, Mathf.Lerp(0.04f, 0.034f, t - 1f / n), Mathf.Lerp(0.04f, 0.034f, t), Color.Lerp(woodDark, wood, t), 0.02f);
                if (i % 3 == 0) cs.Sphere(pt + CV(0.02f, 0f, -0.01f), 0.03f, wood, 0.02f);
                prev = pt;
            }
            cs.Sphere(CV(0f, y0 + 0.04f, 0f), 0.05f, woodDark, 0.03f);              // root knot at the foot
            Vector3 c0 = prev, c1 = c0 + CV(0.07f, 0.1f, 0f), c2 = c1 + CV(0.07f, -0.04f, 0f), c3 = c2 + CV(-0.01f, -0.07f, 0f);
            cs.Capsule(c0, c1, 0.036f, 0.03f, wood, 0.02f);
            cs.Capsule(c1, c2, 0.03f, 0.022f, wood, 0.015f);
            cs.Capsule(c2, c3, 0.022f, 0.01f, bleached, 0.01f);
            for (int i = 0; i < 9; i++)
            {
                float a = i * 2.2f, y = i < 6 ? y1 - 0.05f - i * 0.05f : y0 + 0.25f + (i - 6) * 0.12f;
                Vector3 d = CV(Mathf.Cos(a), 0.1f, Mathf.Sin(a)).normalized;
                Vector3 hit = CreatureSurface(cs, CV(0f, y, 0f), d);
                float r = 0.02f + 0.007f * (i % 3);
                cs.Sphere(hit + d * 0.004f, r, barn, 0.008f);
                cs.CutSphere(hit + d * (r + 0.006f), r * 0.55f, 0.005f);
            }
            cs.Post = (p, nrm, c) => c * (0.84f + 0.24f * CreatureNoise(new Vector3(p.x * 30f, p.y * 4f, p.z * 30f), 7f));
            var b = new B();
            cs.Mesh(b, 0.01f, 0.035f, 0.35f);
            CreatureRopeCoil(b, CV(0f, 0.07f, 0f), CV(0f, 0.2f, 0f), 0.048f, 4f, 0.01f, rope, ropeDark);
            CreatureRopeCoil(b, CV(0f, -0.22f, 0f), CV(0f, -0.08f, 0f), 0.05f, 4f, 0.01f, rope, ropeDark);
            tipLocal = c1;
            return b;
        }

        // =====================================================================
        // Mute Wisp
        // =====================================================================

        private static readonly Vector3 CreatureWispHead = new Vector3(0f, 0.15f, 0.06f);
        private const float CreatureWispHeadR = 0.235f;
        private static Vector3 CreatureWispEyeDir(float sx) => new Vector3(sx * 0.42f, 0.1f, 0.9f).normalized;
        private static Vector3 CreatureWispBeakDir => new Vector3(0f, -0.25f, 1f).normalized;

        /// <summary>
        /// A Mute Wisp: a round, fluffy grey owl-chick spirit with layered feathers, enormous glossy eyes with gold
        /// rims, a small open "O" beak, a crest, glowing gold swirls, two layered wings with gold edges (WingL /
        /// WingR, beaten by a legacy Animation), little talons and four long ribbon streamers in the Helix colours
        /// under a tail fan ("Tail", swayed by the runtime). Same contract as BuildWisp. The root floats at hover height.
        /// </summary>
        private static void BuildWispV2(Mats m, Vector3 ground, string name)
        {
            var go = new GameObject(name);
            go.transform.position = ground + Vector3.up * 3.1f;
            var col = go.AddComponent<SphereCollider>();
            col.radius = 0.6f;
            col.isTrigger = true; // the staff still finds it; it never blocks or lifts the player
            var body = new GameObject("Body").transform;
            body.SetParent(go.transform, false);
            if (SeWisp(m, go, body, name)) return; // stylised wisp from the concept sheet (StylisedEnemies.cs); falls through on failure

            var kit = CreatureGetWispKit();
            var flutter = CreatureFlutterMaterial();
            var gold = CreatureGlowMaterial("CreatureWispGold", new Color(1f, 0.76f, 0.36f), 1.2f, 0.3f, 2.5f);
            var glyph = CreatureGlowMaterial("CreatureRibbonGlyph", new Color(1f, 0.93f, 0.78f), 0.8f, 0.35f, 3.5f);
            MeshObj("Head", body, kit.Body, m.Creature, Vector3.zero, Quaternion.identity, Vector3.one, isStatic: false);
            CreatureNoShadow(MeshObj("Swirls", body, kit.Swirls, gold, Vector3.zero, Quaternion.identity, Vector3.one, isStatic: false));

            // Enormous glossy eyes (sparkling catch-lights) inside gold rims, and the dark hollow of the "O" beak.
            foreach (float sx in new[] { -1f, 1f })
            {
                Vector3 dir = CreatureWispEyeDir(sx);
                Vector3 pt = CreatureWispHead + dir * CreatureWispHeadR;
                var eye = Prim(PrimitiveType.Sphere, sx < 0 ? "EyeL" : "EyeR", body, pt - dir * 0.03f, CV(0.15f, 0.16f, 0.09f), m.Eye);
                eye.localRotation = Quaternion.LookRotation(dir);
                Vector3 outer = Vector3.Cross(Vector3.up, dir).normalized * -sx; // towards the outer corner
                CreatureNoShadow(Prim(PrimitiveType.Sphere, "Glint", body, pt + dir * 0.012f + Vector3.up * 0.035f + outer * 0.015f, Vector3.one * 0.035f, m.Glow));
                CreatureNoShadow(Prim(PrimitiveType.Sphere, "Glint", body, pt + dir * 0.008f - Vector3.up * 0.03f - outer * 0.018f, Vector3.one * 0.016f, m.Glow));
            }
            Prim(PrimitiveType.Sphere, "Mouth", body, CreatureWispHead + CreatureWispBeakDir * (CreatureWispHeadR + 0.034f), Vector3.one * 0.03f, m.Eye);

            // Layered wings, pivoting at the shoulders, with their gold edges as children.
            var wingL = MeshObj("WingL", body, kit.WingL, flutter, CV(-0.2f, 0f, -0.05f), Quaternion.identity, Vector3.one, isStatic: false);
            var wingR = MeshObj("WingR", body, kit.WingR, flutter, CV(0.2f, 0f, -0.05f), Quaternion.identity, Vector3.one, isStatic: false);
            CreatureNoShadow(MeshObj("WingGlow", wingL, kit.WingGlowL, gold, Vector3.zero, Quaternion.identity, Vector3.one, isStatic: false));
            CreatureNoShadow(MeshObj("WingGlow", wingR, kit.WingGlowR, gold, Vector3.zero, Quaternion.identity, Vector3.one, isStatic: false));

            // The tail fan and ribbon streamers (MuteWisp sways body.Find("Tail")).
            var tailT = new GameObject("Tail").transform;
            tailT.SetParent(body, false);
            tailT.localPosition = CV(0f, -0.2f, -0.16f);
            MeshObj("TailMesh", tailT, kit.Tail, flutter, Vector3.zero, Quaternion.identity, Vector3.one, isStatic: false);
            CreatureNoShadow(MeshObj("TailGlow", tailT, kit.TailGlow, glyph, Vector3.zero, Quaternion.identity, Vector3.one, isStatic: false));

            // Wing beats: a small legacy Animation on the Body (it only drives the two wing rotations).
            int h = Mathf.Abs(name.GetHashCode() % 1000);
            CreatureAddWingFlap(body, wingL, wingR, 0.36f + (h % 7) * 0.015f, "WispV2Flap_" + h + "_" + (_meshCount++));

            var wisp = go.AddComponent<MuteWisp>();
            wisp.body = body;
            wisp.bodyRenderers = body.GetComponentsInChildren<Renderer>();
            wisp.orbMaterial = m.OrbCore;
            wisp.orbHaloMaterial = m.OrbHalo;
            go.AddComponent<LockOnTarget>().markerHeight = 0.85f;
        }

        private sealed class CreatureWispKit { public Mesh Body, Swirls, WingL, WingR, WingGlowL, WingGlowR, Tail, TailGlow; }
        private static CreatureWispKit _creatureWisp;

        /// <summary>The four Helix colours from Bases.Color (A red, T gold, C blue, G green), in sheet order: C, A, T, G.</summary>
        private static Color[] CreatureHelixColours()
        {
            var order = new[] { GodsRhythm.Core.Music.Base.C, GodsRhythm.Core.Music.Base.A, GodsRhythm.Core.Music.Base.T, GodsRhythm.Core.Music.Base.G };
            var res = new Color[order.Length];
            for (int i = 0; i < order.Length; i++)
            {
                var c = GodsRhythm.Core.Music.Bases.Color(order[i]);
                res[i] = new Color(c.r, c.g, c.b);
            }
            return res;
        }

        private static CreatureWispKit CreatureGetWispKit()
        {
            var k = _creatureWisp;
            if (k != null && CreatureMeshAlive(k.Body) && CreatureMeshAlive(k.Swirls) && CreatureMeshAlive(k.WingL) && CreatureMeshAlive(k.WingR)
                && CreatureMeshAlive(k.WingGlowL) && CreatureMeshAlive(k.WingGlowR) && CreatureMeshAlive(k.Tail) && CreatureMeshAlive(k.TailGlow))
                return k;

            var grey = new Color(0.64f, 0.66f, 0.73f); var back = new Color(0.52f, 0.55f, 0.66f); var pale = new Color(0.86f, 0.86f, 0.89f);
            var face = new Color(0.91f, 0.90f, 0.92f); var brow = new Color(0.42f, 0.44f, 0.52f); var beak = new Color(0.42f, 0.34f, 0.32f);
            var ringGold = new Color(0.97f, 0.78f, 0.40f); var talon = new Color(0.36f, 0.30f, 0.27f); var clawC = new Color(0.18f, 0.15f, 0.14f);
            var featherTip = new Color(0.80f, 0.85f, 0.97f);
            var id = Quaternion.identity;
            var rng = new CreatureRng(11u);
            Vector3 H = CreatureWispHead;
            float R = CreatureWispHeadR;

            // ---------------- Round fluffy body and head
            var s = new CreatureShape(0.02f);
            s.Ellipsoid(CV(0f, -0.07f, -0.02f), CV(0.27f, 0.26f, 0.27f), id, grey, 0f);
            s.Sphere(H, R, grey, 0.12f);
            s.Ellipsoid(CV(0f, -0.05f, 0.12f), CV(0.2f, 0.2f, 0.16f), id, pale, 0.08f);       // fluffy chest
            foreach (float sx in new[] { -1f, 1f })
            {
                s.Sphere(CV(sx * 0.16f, 0.07f, 0.17f), 0.085f, face, 0.06f);                 // facial-disc puffs
                Vector3 dir = CreatureWispEyeDir(sx);
                Vector3 pt = H + dir * R;
                // Soft sad brows (inner ends raised) and shallow sockets for the big eyes.
                s.Ellipsoid(pt + Vector3.up * 0.088f - dir * 0.01f, CV(0.06f, 0.018f, 0.035f), Quaternion.LookRotation(dir) * Quaternion.Euler(0f, 0f, -sx * 20f), brow, 0.02f);
                s.CutEllipsoid(pt, CV(0.075f, 0.08f, 0.03f), Quaternion.LookRotation(dir), 0.02f);
                s.Capsule(CV(sx * 0.07f, -0.22f, 0.08f), CV(sx * 0.075f, -0.3f, 0.1f), 0.04f, 0.03f, grey, 0.04f); // feathered legs
            }
            Vector3 bd = CreatureWispBeakDir;
            s.Capsule(H + bd * (R * 0.9f), H + bd * (R + 0.04f), 0.03f, 0.024f, beak, 0.012f);
            s.CutSphere(H + bd * (R + 0.05f), 0.016f, 0.006f);                                   // the silent "O"
            s.PaintSphere(H + CV(0f, -0.03f, 1f).normalized * (R * 0.85f), 0.2f, face, 0.05f);   // pale facial disc
            s.PaintEllipsoid(CV(0f, 0.05f, -0.26f), CV(0.36f, 0.42f, 0.24f), id, back, 0.08f);  // darker back
            s.PaintSphere(H + Vector3.up * R, 0.12f, Color.Lerp(grey, back, 0.6f), 0.04f);       // crown
            foreach (float sx in new[] { -1f, 1f })
                s.PaintSphere(H + CreatureWispEyeDir(sx) * R, 0.092f, ringGold, 0.008f);         // gold eye rims
            s.Post = (q, n, c) => c * (0.9f + 0.13f * CreatureNoise(new Vector3(q.x * 40f, q.y * 55f, q.z * 40f), 6f));
            float Fluff(Vector3 q) => s.Eval(q) + 0.005f * CreatureNoise(q * 26f, 9f);
            var bb = new B();
            s.MeshWith(bb, Fluff, 0.011f, 0.03f, 0.3f);

            // Little talons.
            var ts = new CreatureShape(0.008f);
            foreach (float sx in new[] { -1f, 1f })
            {
                Vector3 f = CV(sx * 0.075f, -0.31f, 0.11f);
                ts.Sphere(f, 0.018f, talon, 0f);
                for (int t = -1; t <= 1; t++)
                {
                    Vector3 d = CV(t * 0.45f, -0.35f, 1f).normalized;
                    Vector3 a = f + d * 0.045f;
                    ts.Capsule(f, a, 0.013f, 0.01f, talon, 0.006f);
                    ts.Capsule(a, a + d * 0.02f + Vector3.down * 0.016f, 0.009f, 0.0042f, clawC, 0.003f); // rounded claw tips
                }
                Vector3 bk = f + CV(0f, -0.3f, -1f).normalized * 0.03f;
                ts.Capsule(f, bk, 0.011f, 0.008f, talon, 0.005f);
                ts.Capsule(bk, bk + CV(0f, -0.018f, -0.01f), 0.008f, 0.0038f, clawC, 0.003f);
            }
            ts.Mesh(bb, 0.0042f, 0.01f, 0.3f);

            // Layered body feathers over the back, sides and belly, and a skirt round the bottom.
            Vector3 bc = CV(0f, -0.07f, -0.02f);
            void Feather(Vector3 from, Vector3 dir, Vector3 lean, float len, float wid)
            {
                dir.Normalize();
                Vector3 hit = CreatureSurface(s, from, dir);
                Vector3 nrm = CreatureGrad(s.Eval, hit, 0.004f);
                if (nrm.sqrMagnitude < 1e-8f) return;
                nrm.Normalize();
                Vector3 t = lean - nrm * Vector3.Dot(lean, nrm);
                if (t.sqrMagnitude < 1e-6f) return;
                t.Normalize();
                Color c0 = Color.Lerp(s.ColourAt(hit, nrm), back, 0.2f) * rng.Range(0.94f, 1.04f);
                CreatureFeather(bb, null, hit - nrm * 0.006f, t, nrm, len, wid, c0, Color.Lerp(c0, featherTip, 0.35f), 0f, 0.12f);
            }
            for (int j = 0; j <= 6; j++)
            {
                float el = Mathf.Lerp(-78f, 18f, j / 6f) * Mathf.Deg2Rad;
                int count = Mathf.RoundToInt(Mathf.Lerp(9f, 18f, Mathf.Cos(el)));
                for (int i = 0; i < count; i++)
                {
                    float az = (i / (float)count * 360f + j * 13f) * Mathf.Deg2Rad;
                    var dir = new Vector3(Mathf.Sin(az) * Mathf.Cos(el), Mathf.Sin(el), Mathf.Cos(az) * Mathf.Cos(el));
                    if (dir.z > 0.3f && dir.y > -0.55f) continue; // keep the fluffy chest and face clear
                    Feather(bc, dir, Vector3.down + Vector3.back * 0.2f, Mathf.Lerp(0.09f, 0.06f, j / 6f) * rng.Range(0.9f, 1.1f), 0.026f);
                }
            }
            for (int j = 0; j < 3; j++)
            {
                float el = Mathf.Lerp(5f, 60f, j / 2f) * Mathf.Deg2Rad;
                for (int i = 0; i < 9; i++)
                {
                    float az = Mathf.Lerp(110f, 250f, i / 8f) * Mathf.Deg2Rad;
                    var dir = new Vector3(Mathf.Sin(az) * Mathf.Cos(el), Mathf.Sin(el), Mathf.Cos(az) * Mathf.Cos(el));
                    Feather(H, dir, Vector3.down + Vector3.back * 0.3f, 0.07f, 0.024f);
                }
            }
            for (int i = 0; i < 16; i++)
            {
                float az = i / 16f * Mathf.PI * 2f;
                var flat = new Vector3(Mathf.Sin(az), 0f, Mathf.Cos(az));
                Feather(bc, flat * 0.5f + Vector3.down * 0.86f, Vector3.down * 0.8f + flat * 0.45f, 0.13f * rng.Range(0.9f, 1.1f), 0.03f);
            }

            // A crest of five curling plumes with glowing gold tips.
            var gw = new B();
            for (int i = -2; i <= 2; i++)
            {
                Vector3 baseDir = CV(i * 0.25f, 1f, -0.15f).normalized;
                Vector3 root = H + baseDir * (R * 0.93f);
                Vector3 side = CV(1f, 0f, 0f);
                const int n = 8;
                var pts = new Vector3[n]; var wd = new float[n]; var th = new float[n]; var cols = new Color[n];
                float hgt = 0.17f + 0.05f * (2 - Mathf.Abs(i)) / 2f;
                for (int q = 0; q < n; q++)
                {
                    float t = q / (n - 1f);
                    pts[q] = root + Vector3.up * (hgt * t) + Vector3.back * (0.09f * t * t) + side * (i * 0.045f * t) + Vector3.forward * (0.05f * t * t * t);
                    wd[q] = 0.02f * Mathf.Sin(Mathf.Lerp(0.4f, 2.9f, t)) + 0.003f;
                    th[q] = Mathf.Max(0.005f, wd[q] * 0.3f);
                    cols[q] = Color.Lerp(grey, ringGold, Mathf.Clamp01((t - 0.5f) * 2f));
                }
                CreatureTube(bb, pts, wd, th, cols, side, 7, 0f, 0f, false, true);
                CreatureGlowLine(gw, new[] { pts[5], pts[6], pts[7] }, 0.006f);
                CreatureBall(gw, pts[n - 1], Vector3.one * 0.012f, id, Color.white, Color.white, 6, 4, 1f);
            }

            // Glowing gold swirls on the cheeks and a helix on the chest.
            foreach (float sx in new[] { -1f, 1f })
            {
                Vector3 cd = CV(sx * 0.66f, -0.14f, 0.74f).normalized;
                Vector3 u = Vector3.Cross(Vector3.up, cd).normalized * sx, v = Vector3.Cross(cd, u);
                if (v.y < 0f) v = -v;
                var sp = CreatureSpiral(H + cd * (R + 0.02f), u, v, 0.006f, 0.032f, 1.5f, 26, 0f);
                sp.Add(H + (cd + u * 0.32f - v * 0.12f).normalized * (R + 0.02f));
                CreatureGlowLine(gw, CreatureOnSurface(s.Eval, sp, 0.004f), 0.0055f);
            }
            {
                var lines = new List<List<Vector3>>();
                Vector3 chest = CreatureSurface(s, CV(0f, -0.05f, 0f), Vector3.forward);
                CreatureHelixGlyph(lines, chest + Vector3.forward * 0.03f, Vector3.up, Vector3.right, 0.18f, 0.022f, 1.6f, 30);
                foreach (var ln in lines) CreatureGlowLine(gw, CreatureOnSurface(s.Eval, ln, 0.004f), 0.005f);
            }

            k = new CreatureWispKit
            {
                Body = SaveMesh(bb.ToMesh("WispV3Body"), "WispV3Body"),
                Swirls = SaveMesh(gw.ToMesh("WispV3Swirls"), "WispV3Swirls"),
            };
            var glowL = new B(); var glowR = new B();
            k.WingL = SaveMesh(CreatureWispWingV3(-1f, glowL).ToMesh("WispV3WingL"), "WispV3WingL");
            k.WingR = SaveMesh(CreatureWispWingV3(1f, glowR).ToMesh("WispV3WingR"), "WispV3WingR");
            k.WingGlowL = SaveMesh(glowL.ToMesh("WispV3WingGlowL"), "WispV3WingGlowL");
            k.WingGlowR = SaveMesh(glowR.ToMesh("WispV3WingGlowR"), "WispV3WingGlowR");
            var tailGlow = new B();
            k.Tail = SaveMesh(CreatureWispTailV3(grey, featherTip, tailGlow).ToMesh("WispV3Tail"), "WispV3Tail");
            k.TailGlow = SaveMesh(tailGlow.ToMesh("WispV3TailGlow"), "WispV3TailGlow");
            _creatureWisp = k;
            return k;
        }

        /// <summary>
        /// One layered wing in its own space (pivot at the shoulder, spreading out along sx and up): long
        /// primaries, secondaries and two rows of coverts, a downy arm, gold edges and a gold swirl (into glow).
        /// </summary>
        private static B CreatureWispWingV3(float sx, B glow)
        {
            var wingRoot = new Color(0.50f, 0.54f, 0.65f); var wingTip = new Color(0.76f, 0.82f, 0.97f);
            var covert0 = new Color(0.60f, 0.63f, 0.72f); var covert1 = new Color(0.72f, 0.75f, 0.84f);
            Vector3 outP = CV(sx, 0f, -0.2f).normalized, upP = CV(0f, 1f, -0.15f).normalized;
            Vector3 nrm = Vector3.Cross(outP, upP).normalized;
            if (nrm.z < 0f) nrm = -nrm;
            Vector3 D(float deg) => (outP * Mathf.Cos(deg * Mathf.Deg2Rad) + upP * Mathf.Sin(deg * Mathf.Deg2Rad)).normalized;
            Vector3 r0 = CV(sx * 0.02f, 0f, 0f);
            Vector3 wr = r0 + D(35f) * 0.17f;
            var b = new B();
            for (int k = 0; k < 7; k++)
            {
                float f = k / 6f;
                Vector3 root = wr + D(35f) * (0.01f - 0.02f * f) - nrm * (0.002f * k);
                CreatureFeather(b, glow, root, D(Mathf.Lerp(80f, 18f, f)), nrm, 0.3f + 0.13f * Mathf.Sin(f * Mathf.PI), 0.032f, wingRoot, wingTip, 0.5f, -0.06f);
            }
            for (int k = 0; k < 6; k++)
            {
                float f = k / 5f;
                Vector3 root = Vector3.Lerp(wr, r0, 0.1f + 0.8f * f) + nrm * 0.006f;
                CreatureFeather(b, glow, root, D(Mathf.Lerp(12f, -55f, f)), nrm, Mathf.Lerp(0.27f, 0.2f, f), 0.03f, wingRoot, wingTip, 0.5f, -0.05f);
            }
            for (int k = 0; k < 7; k++)
            {
                float f = k / 6f;
                Vector3 root = Vector3.Lerp(wr, r0, f * 0.95f) + nrm * 0.013f + D(125f) * 0.01f;
                CreatureFeather(b, null, root, D(Mathf.Lerp(-5f, -70f, f)), nrm, Mathf.Lerp(0.14f, 0.1f, f), 0.026f, covert0, covert1, 0.35f, -0.03f);
            }
            for (int k = 0; k < 6; k++)
            {
                float f = k / 5f;
                Vector3 root = Vector3.Lerp(wr, r0, f) + nrm * 0.018f + D(90f) * 0.015f;
                CreatureFeather(b, null, root, D(Mathf.Lerp(-20f, -80f, f)), nrm, 0.07f, 0.022f, covert0, covert1, 0.25f, -0.02f);
            }
            Vector3 arm = (wr - r0).normalized;
            CreatureBall(b, Vector3.Lerp(r0, wr, 0.5f) + nrm * 0.008f, CV(0.1f, 0.04f, 0.035f), Quaternion.FromToRotation(Vector3.right, arm),
                covert1, covert0, 12, 7, 0f);
            // A gold swirl across the coverts.
            Vector3 c = Vector3.Lerp(r0, wr, 0.55f) + D(-60f) * 0.07f + nrm * 0.03f;
            var sp = CreatureSpiral(c, outP, upP, 0.006f, 0.03f, 1.6f, 26, 0f);
            sp.Add(c + D(-20f) * 0.07f + nrm * 0.004f);
            sp.Add(c + D(-5f) * 0.11f + nrm * 0.008f);
            CreatureGlowLine(glow, sp, 0.005f);
            return b;
        }

        /// <summary>
        /// The wisp's tail (in Tail space): a fan of grey feathers and four long twisting ribbon streamers in the
        /// Helix colours; their double-helix glyphs go into glyphGlow.
        /// </summary>
        private static B CreatureWispTailV3(Color grey, Color tipC, B glyphGlow)
        {
            var b = new B();
            for (int k = 0; k < 7; k++)
            {
                float phi = Mathf.Lerp(-45f, 45f, k / 6f) * Mathf.Deg2Rad;
                Vector3 dir = CV(Mathf.Sin(phi) * 0.55f, -0.7f, -0.75f).normalized;
                Vector3 side = Vector3.Cross(dir, Vector3.up).normalized;
                Vector3 nrm = Vector3.Cross(side, dir).normalized;
                CreatureFeather(b, null, CV(Mathf.Sin(phi) * 0.03f, 0.02f, 0.02f), dir, nrm, 0.17f + 0.03f * Mathf.Cos(phi), 0.034f, grey, tipC, 0.6f, 0.03f);
            }
            Color[] pal = CreatureHelixColours();
            for (int i = 0; i < pal.Length; i++)
            {
                float x0 = (i - 1.5f) * 0.03f;
                Vector3 start = CV(x0, -0.01f, 0.01f);
                Vector3 dir = CV(x0 * 3.5f, -0.75f, -0.66f).normalized;
                Vector3 side0 = Vector3.Cross(Vector3.up, dir).normalized;
                if (side0.x < 0f) side0 = -side0;
                Vector3 perpB = Vector3.Cross(dir, side0).normalized;
                float len = 1.0f + 0.12f * (i % 2) - 0.05f * Mathf.Abs(i - 1.5f);
                const int n = 34;
                var pts = new Vector3[n]; var wd = new float[n]; var cols = new Color[n];
                for (int q = 0; q < n; q++)
                {
                    float t = q / (n - 1f);
                    pts[q] = start + dir * (len * t) + side0 * (0.07f * Mathf.Sin(t * 7.5f + i * 1.4f) * t) + perpB * (0.05f * Mathf.Sin(t * 5.2f + i * 2.1f) * t);
                    float wv = 0.036f;
                    if (t < 0.06f) wv *= Mathf.Lerp(0.5f, 1f, t / 0.06f);
                    if (t > 0.85f) wv *= Mathf.Max(0.08f, (1f - t) / 0.15f);
                    wd[q] = wv;
                    cols[q] = Color.Lerp(pal[i] * 0.9f, Color.Lerp(pal[i], Color.white, 0.25f), t);
                }
                var sides = new Vector3[n];
                for (int q = 0; q < n; q++)
                {
                    Vector3 tan = (pts[Mathf.Min(q + 1, n - 1)] - pts[Mathf.Max(q - 1, 0)]).normalized;
                    Vector3 sd = side0 - tan * Vector3.Dot(side0, tan);
                    if (sd.sqrMagnitude < 1e-6f) sd = Vector3.Cross(tan, Vector3.up);
                    sd.Normalize();
                    float ang = 0.7f * Mathf.Sin(q / (n - 1f) * 4f + i) * Mathf.Rad2Deg;
                    sides[q] = Quaternion.AngleAxis(ang, tan) * sd;
                }
                var th = new float[n];
                for (int q = 0; q < n; q++) th[q] = 0.005f;
                CreatureTubeSides(b, pts, sides, wd, th, cols, 6, 0.1f, 1f, true);

                // The glyph: a double helix running down both faces of the ribbon.
                var strandA = new List<Vector3>[2]; var strandB = new List<Vector3>[2];
                for (int f = 0; f < 2; f++) { strandA[f] = new List<Vector3>(); strandB[f] = new List<Vector3>(); }
                float arc = 0f;
                int rungEvery = 4, sample = 0;
                for (int q = 4; q < n - 5; q++)
                    for (int sub = 0; sub < 3; sub++)
                    {
                        float u = sub / 3f;
                        Vector3 pc = Vector3.Lerp(pts[q], pts[q + 1], u);
                        Vector3 sd = Vector3.Lerp(sides[q], sides[q + 1], u).normalized;
                        Vector3 tan = (pts[q + 1] - pts[q]).normalized;
                        Vector3 fn = Vector3.Cross(tan, sd).normalized;
                        float wv = Mathf.Lerp(wd[q], wd[q + 1], u);
                        arc += (pts[q + 1] - pts[q]).magnitude / 3f;
                        float ph = arc * 60f;
                        for (int f = 0; f < 2; f++)
                        {
                            Vector3 lift = fn * ((f == 0 ? 1f : -1f) * 0.0058f);
                            Vector3 pa = pc + sd * (wv * 0.6f * Mathf.Sin(ph)) + lift;
                            Vector3 pb = pc - sd * (wv * 0.6f * Mathf.Sin(ph)) + lift;
                            strandA[f].Add(pa); strandB[f].Add(pb);
                            if (sample % rungEvery == 0 && Mathf.Abs(Mathf.Sin(ph)) > 0.35f)
                                CreatureGlowLine(glyphGlow, new[] { pa, pb }, 0.0025f, 4, 2);
                        }
                        sample++;
                    }
                for (int f = 0; f < 2; f++)
                {
                    CreatureGlowLine(glyphGlow, strandA[f], 0.0033f, 4, 2);
                    CreatureGlowLine(glyphGlow, strandB[f], 0.0033f, 4, 2);
                }
            }
            return b;
        }

        /// <summary>
        /// Adds a looping legacy Animation to the body that beats the two wings (only their local rotations).
        /// Legacy clips run in builds with no extra runtime script.
        /// </summary>
        private static void CreatureAddWingFlap(Transform body, Transform wingL, Transform wingR, float period, string clipName)
        {
            var clip = new AnimationClip { name = clipName, legacy = true, wrapMode = WrapMode.Loop };
            const int keys = 16;
            var wings = new[] { wingL, wingR };
            for (int wi = 0; wi < 2; wi++)
            {
                Transform wing = wings[wi];
                float sx = wi == 0 ? -1f : 1f;
                Quaternion q0 = wing.localRotation;
                var qs = new Quaternion[keys + 1];
                for (int k = 0; k <= keys; k++)
                {
                    float ph = k / (float)keys * Mathf.PI * 2f;
                    float flap = Mathf.Sin(ph);
                    var q = q0 * Quaternion.Euler(10f * Mathf.Cos(ph), sx * -10f * flap, sx * (6f + 38f * flap));
                    if (k > 0 && Quaternion.Dot(q, qs[k - 1]) < 0f) q = new Quaternion(-q.x, -q.y, -q.z, -q.w);
                    qs[k] = q;
                }
                float dt = period / keys;
                for (int c = 0; c < 4; c++)
                {
                    var frames = new Keyframe[keys + 1];
                    for (int k = 0; k <= keys; k++)
                    {
                        int kp = k == 0 ? keys - 1 : k - 1;
                        int kn = k == keys ? 1 : k + 1;
                        float tan = (qs[kn][c] - qs[kp][c]) / (2f * dt);
                        frames[k] = new Keyframe(k * dt, qs[k][c], tan, tan);
                    }
                    clip.SetCurve(wing.name, typeof(Transform), "localRotation." + "xyzw"[c], new AnimationCurve(frames));
                }
            }
            clip.EnsureQuaternionContinuity();
            AssetDatabase.CreateAsset(clip, GenMeshes + "/" + clipName + ".anim");
            var anim = body.gameObject.AddComponent<Animation>();
            anim.AddClip(clip, clip.name);
            anim.clip = clip;
            anim.playAutomatically = true;
            anim.wrapMode = WrapMode.Loop;
            anim.cullingType = AnimationCullingType.BasedOnRenderers;
        }

        // =====================================================================
        // Grey Warden
        // =====================================================================

        /// <summary>
        /// The Grey Warden: a stone golem (twice Asa's height) in carved slate armour - a horned helm with a glowing
        /// T-slit, spiked pauldrons with spiral runes, a chest plate with a glowing helix rune, a spiked back plate,
        /// a belt with rings, a tabard and tassets, rune bracers and greaves - each a separate "Plate ..." object
        /// (unit-sized mesh on its own pivot, its runes riding along as a "Glow" child) that flies off in phase 2.
        /// Underneath: dark rock with molten cracks, blocky stone fists and hoof-like boots, a tattered cloth, and a
        /// huge banded stone maul with a helix rune, a leather-wrapped haft and a ring pommel. Same contract as BuildWarden.
        /// </summary>
        private static void BuildWardenV2(Mats m, Vector3 p, string name)
        {
            var go = new GameObject(name);
            go.transform.position = p;
            go.transform.rotation = Quaternion.Euler(0f, 200f, 0f); // faces the way Asa arrives (from the south)
            var col = go.AddComponent<CapsuleCollider>();
            col.height = 4.2f;
            col.radius = 1.1f;
            col.center = new Vector3(0f, 2.1f, 0f);
            var body = new GameObject("Body").transform;
            body.SetParent(go.transform, false);
            if (SeWarden(m, go, body)) return; // stylised Warden from the concept sheet (StylisedEnemies.cs); falls through on failure
            var model = new GameObject("Model").transform;
            model.SetParent(body, false);
            model.localScale = Vector3.one * 2.4f;

            var core = new Color(0.30f, 0.28f, 0.30f); var coreL = new Color(0.40f, 0.37f, 0.37f);
            var slate = new Color(0.54f, 0.49f, 0.46f); var slateL = new Color(0.67f, 0.61f, 0.56f); var slateD = new Color(0.36f, 0.33f, 0.32f);
            var grout = new Color(0.20f, 0.18f, 0.19f);
            var ember = new Color(1f, 0.52f, 0.14f);
            var horn = new Color(0.64f, 0.58f, 0.52f); var hornD = new Color(0.42f, 0.38f, 0.35f);
            var iron = new Color(0.44f, 0.39f, 0.36f); var bronze = new Color(0.74f, 0.51f, 0.30f);
            var leather = new Color(0.47f, 0.29f, 0.19f); var leatherD = new Color(0.30f, 0.18f, 0.12f);
            var clothC = new Color(0.47f, 0.19f, 0.28f); var clothD = new Color(0.27f, 0.10f, 0.16f);
            var woodC = new Color(0.40f, 0.28f, 0.20f);
            var id = Quaternion.identity;
            var emberMat = CreatureGlowMaterial("CreatureEmber", new Color(1.5f, 0.55f, 0.18f), 1.3f, 0.35f, 2.4f);
            var none = Matrix4x4.identity;
            var eb = new B();   // glowing seams on the body and maul (model space)
            var rng = new CreatureRng(5u);

            // ---------------- The rock body (model space; the model is scaled 2.4x)
            Vector3 HC = CV(0f, 1.38f, 0.08f), HR = CV(0.15f, 0.16f, 0.155f);
            var s = new CreatureShape(0.04f);
            s.Ellipsoid(CV(0f, 0.62f, 0f), CV(0.33f, 0.17f, 0.25f), id, core, 0f);
            s.Ellipsoid(CV(0f, 0.78f, 0.01f), CV(0.36f, 0.18f, 0.27f), id, core, 0.1f);
            s.Ellipsoid(CV(0f, 1.0f, 0.02f), CV(0.46f, 0.28f, 0.32f), id, coreL, 0.12f);
            s.Ellipsoid(CV(0f, 1.12f, -0.1f), CV(0.4f, 0.2f, 0.25f), id, core, 0.1f);
            s.Capsule(CV(0f, 1.18f, 0f), CV(0f, 1.3f, 0.05f), 0.13f, 0.12f, core, 0.06f);
            s.Ellipsoid(HC, HR, id, coreL, 0.05f);
            var shA = new Vector3[2]; var elA = new Vector3[2]; var wrA = new Vector3[2];
            var hipA = new Vector3[2]; var knA = new Vector3[2]; var anA = new Vector3[2];
            for (int i = 0; i < 2; i++)
            {
                float sx = i == 0 ? -1f : 1f;
                shA[i] = CV(sx * 0.56f, 1.1f, 0f); elA[i] = CV(sx * 0.68f, 0.8f, 0.06f); wrA[i] = CV(sx * 0.72f, 0.52f, 0.14f);
                hipA[i] = CV(sx * 0.2f, 0.6f, 0f); knA[i] = CV(sx * 0.24f, 0.36f, 0.05f); anA[i] = CV(sx * 0.25f, 0.16f, 0.02f);
                s.Sphere(CV(sx * 0.52f, 1.14f, 0f), 0.2f, coreL, 0.08f);
                s.Capsule(shA[i], elA[i], 0.16f, 0.14f, core, 0.06f);
                s.Sphere(Vector3.Lerp(shA[i], elA[i], 0.45f) + CV(sx * 0.05f, 0f, 0.04f), 0.12f, coreL, 0.06f); // rocky bicep
                s.Sphere(elA[i], 0.14f, core, 0.04f);
                s.Capsule(elA[i], wrA[i], 0.145f, 0.13f, coreL, 0.05f);
                s.Capsule(hipA[i], knA[i], 0.17f, 0.15f, core, 0.08f);
                s.Sphere(knA[i], 0.15f, coreL, 0.04f);
                s.Capsule(knA[i], anA[i], 0.15f, 0.14f, core, 0.05f);
            }
            // Molten cracks through the rock (painted, plus glowing seams).
            for (int i = 0; i < 2; i++)
            {
                float sx = i == 0 ? -1f : 1f;
                CreatureCrack(s, eb, none, Vector3.Lerp(shA[i], elA[i], 0.15f), Vector3.Lerp(shA[i], elA[i], 0.85f), CV(sx, 0f, 0.3f), 5, 0.03f, ember, 0.014f, 0.008f);
                CreatureCrack(s, eb, none, Vector3.Lerp(elA[i], wrA[i], 0.1f), Vector3.Lerp(elA[i], wrA[i], 0.9f), CV(sx, 0f, 0.5f), 4, 0.03f, ember, 0.013f, 0.008f);
                CreatureCrack(s, eb, none, Vector3.Lerp(hipA[i], knA[i], 0.1f), Vector3.Lerp(hipA[i], knA[i], 0.9f), CV(sx * 0.6f, 0f, 1f), 4, 0.035f, ember, 0.014f, 0.008f);
                CreatureCrack(s, eb, none, Vector3.Lerp(knA[i], anA[i], 0.1f), Vector3.Lerp(knA[i], anA[i], 0.9f), CV(sx * 0.3f, 0f, 1f), 3, 0.03f, ember, 0.013f, 0.008f);
                CreatureCrack(s, eb, none, CV(sx * 0.3f, 1.05f, 0f), CV(sx * 0.3f, 0.82f, 0.05f), CV(sx, 0f, 0.2f), 4, 0.03f, ember, 0.014f, 0.008f);
            }
            CreatureCrack(s, eb, none, CV(-0.1f, 0.85f, 0.1f), CV(0.12f, 0.72f, 0.1f), CV(0f, 0f, 1f), 5, 0.03f, ember, 0.014f, 0.008f);
            CreatureCrack(s, eb, none, CV(-0.05f, 1.25f, 0.02f), CV(0.06f, 1.2f, 0.02f), CV(0f, 0f, 1f), 3, 0.02f, ember, 0.012f, 0.008f);
            s.Post = (q, n, c) => c * (0.86f + 0.2f * CreatureNoise(q * 11f, 5f));
            float Rock(Vector3 q) => s.Eval(q) + 0.006f * CreatureNoise(q * 7f, 3f) + 0.0025f * CreatureNoise(q * 19f, 8f);
            var tb = new B();
            s.MeshWith(tb, Rock, 0.021f, 0.06f, 0.4f);

            // Blocky stone fists (the right one gripping the maul) and hoof-like stone boots.
            System.Func<Vector3, Vector3, Color, Color> slatePost = (q, n, c) => Color.Lerp(c, grout, 1f - CreatureSlateEdge(q, 0.06f, 4f));
            var fr = new CreatureShape(0.02f);
            Vector3 grip = CreatureStoneFist(fr, wrA[1], wrA[1] - elA[1], 1f, 1f, slate, slateD, true);
            fr.Post = slatePost;
            fr.Mesh(tb, 0.011f, 0.03f, 0.35f);
            var fl = new CreatureShape(0.02f);
            CreatureStoneFist(fl, wrA[0], wrA[0] - elA[0], -1f, 1f, slate, slateD, false);
            fl.Post = slatePost;
            fl.Mesh(tb, 0.011f, 0.03f, 0.35f);
            for (int i = 0; i < 2; i++)
            {
                float sx = i == 0 ? -1f : 1f;
                var fs = new CreatureShape(0.02f);
                fs.Box(CV(sx * 0.25f, 0.085f, 0.07f), CV(0.15f, 0.085f, 0.2f), id, 0.04f, slate, 0f);
                fs.Box(CV(sx * 0.25f, 0.2f, 0.02f), CV(0.13f, 0.07f, 0.13f), Quaternion.Euler(-6f, 0f, 0f), 0.035f, slateD, 0.02f); // cuff (inside the greave's wall)
                fs.Ellipsoid(CV(sx * 0.25f, 0.07f, 0.22f), CV(0.15f, 0.08f, 0.09f), id, slate, 0.03f);
                foreach (float t in new[] { -1f, 1f })
                    fs.CutEllipsoid(CV(sx * 0.25f + t * 0.05f, 0.07f, 0.28f), CV(0.012f, 0.09f, 0.07f), id, 0.006f); // split hoof toes
                fs.ClipPlane(CV(0f, 0.004f, 0f), Vector3.down, 0.01f);
                CreatureCrack(fs, eb, none, CV(sx * 0.2f, 0.12f, 0.1f), CV(sx * 0.3f, 0.05f, 0.2f), CV(sx * 0.3f, 0.3f, 1f), 3, 0.02f, ember, 0.012f, 0.006f);
                CreatureCrack(fs, eb, none, CV(sx * 0.25f, 0.22f, 0.02f), CV(sx * 0.3f, 0.1f, 0.05f), CV(sx, 0f, 0.2f), 3, 0.02f, ember, 0.012f, 0.006f);
                fs.Post = slatePost;
                fs.Mesh(tb, 0.012f, 0.03f, 0.3f);
            }
            MeshObj("Torso", model, SaveMesh(tb.ToMesh("WardenV3"), "WardenV3"), m.Creature, Vector3.zero, Quaternion.identity, Vector3.one, isStatic: false);

            // Eyes glowering through the helm's slit.
            foreach (float sx in new[] { -1f, 1f })
            {
                Prim(PrimitiveType.Sphere, sx < 0 ? "EyeL" : "EyeR", model, CV(sx * 0.06f, 1.405f, 0.212f), CV(0.08f, 0.04f, 0.035f), m.Eye);
                CreatureNoShadow(Prim(PrimitiveType.Sphere, "Glint", model, CV(sx * 0.06f, 1.405f, 0.228f), Vector3.one * 0.042f, m.Glow));
            }

            // Tattered cloth hanging from the belt, front and back.
            var lb = new B();
            for (int k = 0; k < 5; k++)
            {
                float x = (k - 2) * 0.06f;
                CreatureRag(lb, CV(x, 0.69f, 0.29f), Vector3.forward, Vector3.down, rng.Range(0.3f, 0.42f), 0.032f, clothC, clothD, k * 1.3f);
            }
            for (int k = 0; k < 8; k++)
            {
                float x = Mathf.Lerp(-0.24f, 0.24f, k / 7f);
                CreatureRag(lb, CV(x, 0.69f, -0.29f), Vector3.back, Vector3.down, rng.Range(0.35f, 0.5f), 0.034f, clothC, clothD, k * 2.1f);
            }
            MeshObj("Loincloth", model, SaveMesh(lb.ToMesh("WardenV3Cloth"), "WardenV3Cloth"), CreatureFlutterMaterial(), Vector3.zero, Quaternion.identity, Vector3.one, isStatic: false);

            // ---------------- Armour: faceted slate plates
            var plates = new List<Transform>();
            Color Slate(Vector3 q, float seed) => CreatureSlate(q, 0.075f, seed, slateL, slateD, grout);

            // Helm: faceted dome with a front ridge, a glowing T-slit and curved horns on bolted bosses.
            var helmF = CreatureFacetsAround(HC, CreatureSupportEll(HR), new[]
            {
                CV(0.4f, 0f, 1f), CV(-0.4f, 0f, 1f), CV(1f, 0f, 0.1f), CV(-1f, 0f, 0.1f), CV(0.7f, 0f, -0.75f), CV(-0.7f, 0f, -0.75f),
                CV(0f, 0.1f, -1f), CV(0.55f, 0.85f, 0f), CV(-0.55f, 0.85f, 0f), CV(0f, 1f, 0f), CV(0.3f, 0.6f, 0.75f), CV(-0.3f, 0.6f, 0.75f),
                CV(0f, 0.7f, -0.7f), CV(0.55f, -0.35f, 0.75f), CV(-0.55f, -0.35f, 0.75f), CV(0f, -0.5f, 0.9f),
            }, null, 0.02f, 0.045f);
            float Horns(Vector3 q)
            {
                float d = 1e4f;
                foreach (float hx in new[] { -1f, 1f })
                {
                    Vector3 h0 = CV(hx * 0.19f, 1.45f, 0.06f), h1 = CV(hx * 0.29f, 1.49f, 0.05f), h2 = CV(hx * 0.37f, 1.57f, 0.03f), h3 = CV(hx * 0.40f, 1.68f, 0.01f), h4 = CV(hx * 0.36f, 1.79f, 0f);
                    d = Mathf.Min(d, CreatureSdCap(q, h0, h1, 0.048f, 0.042f));
                    d = Mathf.Min(d, CreatureSdCap(q, h1, h2, 0.042f, 0.033f));
                    d = Mathf.Min(d, CreatureSdCap(q, h2, h3, 0.033f, 0.021f));
                    d = Mathf.Min(d, CreatureSdCap(q, h3, h4, 0.021f, 0.012f)); // rounded horn tip
                    d = Mathf.Min(d, (q - CV(hx * 0.2f, 1.45f, 0.06f)).magnitude - 0.055f);
                }
                return d;
            }
            float HelmShell(Vector3 q)
            {
                float d = Mathf.Max(helmF.Shell(q), 1.215f - q.y);
                d = Mathf.Max(d, -CreatureSdBoxLocal(q - CV(0f, 1.405f, 0.27f), CV(0.105f, 0.012f, 0.09f), 0.004f));
                d = Mathf.Max(d, -CreatureSdBoxLocal(q - CV(0f, 1.335f, 0.27f), CV(0.013f, 0.058f, 0.09f), 0.004f));
                return d;
            }
            float Helm(Vector3 q) => CreatureSMin(HelmShell(q), Horns(q), 0.015f);
            var hg = new B();
            CreatureGlowLine(hg, CreatureOnSurface(HelmShell, new[] { CV(0f, 1.57f, 0.24f), CV(0f, 1.52f, 0.28f), CV(0f, 1.46f, 0.31f), CV(0f, 1.425f, 0.32f) }, 0.002f), 0.008f);
            CreatureGlowLine(hg, new[] { CV(-0.1f, 1.405f, 0.262f), CV(0.1f, 1.405f, 0.262f) }, 0.009f);
            CreatureGlowLine(hg, new[] { CV(0f, 1.39f, 0.262f), CV(0f, 1.285f, 0.262f) }, 0.009f);
            CreatureWardenPlate(m, model, "Helm", Helm, (q, n) =>
            {
                if (Horns(q) < 0.006f) return Color.Lerp(hornD, horn, 0.55f + 0.45f * Mathf.Sin(q.y * 90f)) * (0.92f + 0.1f * CreatureNoise(q * 30f, 2f));
                return Slate(q, 1f);
            }, CV(-0.48f, 1.18f, -0.15f), CV(0.48f, 1.86f, 0.36f), 0.012f, plates, hg, emberMat);

            // Pauldrons: faceted domes with a stepped lame, a fan of spikes (ember-tipped) and a spiral rune.
            for (int i = 0; i < 2; i++)
            {
                float sx = i == 0 ? -1f : 1f;
                Vector3 pc = CV(sx * 0.53f, 1.16f, 0f);
                var pDirs = new[]
                {
                    CV(0f, 1f, 0f), CV(sx * 0.6f, 0.8f, 0f), CV(sx * 0.95f, 0.3f, 0f), CV(sx, -0.15f, 0f), CV(sx * 0.5f, 0.6f, 0.62f), CV(sx * 0.5f, 0.6f, -0.62f),
                    CV(0f, 0.6f, 0.8f), CV(0f, 0.6f, -0.8f), CV(sx * 0.8f, 0.1f, 0.6f), CV(sx * 0.8f, 0.1f, -0.6f), CV(-sx * 0.6f, 0.8f, 0f), CV(0f, 0.1f, 1f), CV(0f, 0.1f, -1f),
                };
                var pf = CreatureFacetsAround(pc, n => 0.21f, pDirs, null, 0.03f, 0.06f);
                var lame = CreatureFacetsAround(pc, n => 0.21f, pDirs, null, 0.06f, 0.05f);
                Vector3 upN = CV(sx * 0.35f, 1f, 0f).normalized;
                var spikeDirs = new[] { CV(sx * 0.1f, 1f, -0.25f).normalized, CV(sx * 0.55f, 0.85f, -0.4f).normalized, CV(sx * 0.9f, 0.45f, -0.35f).normalized, CV(sx * 0.3f, 0.55f, -0.85f).normalized };
                var spikeLen = new[] { 0.26f, 0.24f, 0.2f, 0.22f };
                float Spikes(Vector3 q)
                {
                    float d = 1e4f;
                    for (int k = 0; k < spikeDirs.Length; k++)
                        d = Mathf.Min(d, CreatureSdCap(q, pc + spikeDirs[k] * 0.27f, pc + spikeDirs[k] * (0.27f + spikeLen[k]), 0.06f, 0.019f)); // chunky, round-tipped
                    return d;
                }
                float PShell(Vector3 q)
                {
                    float hgt = Vector3.Dot(q - pc, upN);
                    float inner = -sx * (q.x - pc.x) - 0.2f;
                    float a = Mathf.Max(pf.Shell(q), Mathf.Max(-0.1f - hgt, inner));
                    float l = Mathf.Max(lame.Shell(q), Mathf.Max(Mathf.Max(-0.19f - hgt, hgt + 0.08f), inner));
                    return Mathf.Min(a, l);
                }
                float Paul(Vector3 q) => CreatureSMin(PShell(q), Spikes(q), 0.02f);
                var pg = new B();
                Vector3 fn = CV(sx * 0.8f, 0.1f, 0.6f).normalized;
                Vector3 u = Vector3.Cross(fn, Vector3.up).normalized, v = Vector3.Cross(u, fn);
                var spiral = CreatureSpiral(pc + fn * 0.3f, u, v, 0.01f, 0.065f, 1.75f, 40, 0f);
                CreatureGlowLine(pg, CreatureOnSurface(PShell, spiral, 0.002f), 0.011f);
                CreatureGlowLine(pg, CreatureOnSurface(PShell, CreatureJagged(pc + CV(sx * 0.12f, 0.28f, 0.05f), pc + CV(sx * 0.28f, 0.12f, -0.12f), 4, 0.02f, rng), 0.002f), 0.007f);
                for (int k = 0; k < spikeDirs.Length; k++)
                    CreatureBall(pg, pc + spikeDirs[k] * (0.27f + spikeLen[k] + 0.008f), CV(0.016f, 0.016f, spikeLen[k] * 0.16f), Quaternion.LookRotation(spikeDirs[k]), Color.white, Color.white, 6, 4, 1f);
                CreatureWardenPlate(m, model, sx < 0 ? "ShoulderL" : "ShoulderR", Paul, (q, n) =>
                {
                    if (Spikes(q) < 0.006f) return Color.Lerp(slateD, slateL, Mathf.Clamp01(0.55f + 0.3f * CreatureNoise(q * 20f, 3f)));
                    return Slate(q, 4f + sx);
                }, pc - CV(0.62f, 0.45f, 0.62f), pc + CV(0.62f, 0.62f, 0.62f), 0.014f, plates, pg, emberMat);
            }

            // Chest plate: a faceted breastplate with a central ridge and a glowing helix rune.
            Vector3 Ce = CV(0f, 1.0f, 0.02f), Ra = CV(0.46f, 0.28f, 0.32f);
            var chestF = CreatureFacetsAround(Ce, CreatureSupportEll(Ra), new[]
            {
                CV(0.32f, 0f, 0.95f), CV(-0.32f, 0f, 0.95f), CV(0f, 0.6f, 0.8f), CV(0.5f, 0.45f, 0.74f), CV(-0.5f, 0.45f, 0.74f), CV(0.45f, -0.5f, 0.74f),
                CV(-0.45f, -0.5f, 0.74f), CV(0f, -0.65f, 0.76f), CV(0.88f, 0.05f, 0.48f), CV(-0.88f, 0.05f, 0.48f), CV(0.6f, 0.75f, 0.25f), CV(-0.6f, 0.75f, 0.25f),
            }, null, 0.025f, 0.055f);
            float ChestP(Vector3 q)
            {
                float d = Mathf.Max(chestF.Shell(q), (Ce.z - 0.02f) - q.z);
                return Mathf.Max(d, 0.2f - CreatureSdCap(q, CV(0f, 1.15f, 0f), CV(0f, 1.4f, 0.05f), 0f, 0f));
            }
            var cg = new B();
            {
                var lines = new List<List<Vector3>>();
                CreatureHelixGlyph(lines, CV(0f, 0.99f, 0.5f), Vector3.up, Vector3.right, 0.26f, 0.045f, 1.6f, 40);
                foreach (var ln in lines) CreatureGlowLine(cg, CreatureOnSurface(ChestP, ln, 0.002f), ln.Count > 2 ? 0.012f : 0.008f);
                var cracks = new[] { (CV(0.07f, 1.1f, 0.5f), CV(0.32f, 1.2f, 0.45f)), (CV(-0.07f, 0.9f, 0.5f), CV(-0.32f, 0.8f, 0.45f)), (CV(0.07f, 0.87f, 0.5f), CV(0.26f, 0.76f, 0.45f)), (CV(-0.08f, 1.12f, 0.5f), CV(-0.3f, 1.16f, 0.45f)) };
                foreach (var cr in cracks) CreatureGlowLine(cg, CreatureOnSurface(ChestP, CreatureJagged(cr.Item1, cr.Item2, 5, 0.02f, rng), 0.002f), 0.007f);
            }
            CreatureWardenPlate(m, model, "Chest", ChestP, (q, n) => Slate(q, 2f), CV(-0.62f, 0.62f, -0.05f), CV(0.62f, 1.38f, 0.5f), 0.014f, plates, cg, emberMat);

            // Back plate: faceted, with a row of great spikes down the spine and smaller ones beside them.
            Vector3 Cb = CV(0f, 1.03f, -0.04f), Rb = CV(0.47f, 0.32f, 0.33f);
            var backF = CreatureFacetsAround(Cb, CreatureSupportEll(Rb), new[]
            {
                CV(0.32f, 0f, -0.95f), CV(-0.32f, 0f, -0.95f), CV(0f, 0.6f, -0.8f), CV(0.5f, 0.45f, -0.74f), CV(-0.5f, 0.45f, -0.74f), CV(0.45f, -0.5f, -0.74f),
                CV(-0.45f, -0.5f, -0.74f), CV(0f, -0.65f, -0.76f), CV(0.88f, 0.05f, -0.48f), CV(-0.88f, 0.05f, -0.48f), CV(0.6f, 0.75f, -0.25f), CV(-0.6f, 0.75f, -0.25f),
            }, null, 0.025f, 0.055f);
            var bSpikes = new List<(Vector3 a, Vector3 b, float r)>();
            void BackSpike(float x, float y, Vector3 dir, float len, float r)
            {
                dir.Normalize();
                Vector3 from = CV(x * 0.5f, y, Cb.z);
                Vector3 baseP = CreatureSurfaceF(backF.Outer, from, (CV(x, y, Cb.z) - from) + CV(0f, 0f, -1f), 1.2f) - dir * 0.02f;
                bSpikes.Add((baseP, baseP + dir * len, r));
            }
            BackSpike(0f, 1.2f, CV(0f, 0.45f, -1f), 0.3f, 0.07f);
            BackSpike(0f, 1.04f, CV(0f, 0.4f, -1f), 0.34f, 0.075f);
            BackSpike(0f, 0.88f, CV(0f, 0.3f, -1f), 0.26f, 0.065f);
            foreach (float sx in new[] { -1f, 1f })
            {
                BackSpike(sx * 0.24f, 1.12f, CV(sx * 0.45f, 0.55f, -0.9f), 0.18f, 0.05f);
                BackSpike(sx * 0.22f, 0.92f, CV(sx * 0.4f, 0.4f, -0.9f), 0.15f, 0.045f);
            }
            float BSpikes(Vector3 q)
            {
                float d = 1e4f;
                foreach (var sp in bSpikes) d = Mathf.Min(d, CreatureSdCap(q, sp.a, sp.b, sp.r, sp.r * 0.3f)); // round-tipped
                return d;
            }
            float BackShell(Vector3 q)
            {
                float d = Mathf.Max(backF.Shell(q), q.z - (Cb.z + 0.02f));
                return Mathf.Max(d, 0.2f - CreatureSdCap(q, CV(0f, 1.15f, 0f), CV(0f, 1.4f, 0.05f), 0f, 0f));
            }
            float BackP(Vector3 q) => CreatureSMin(BackShell(q), BSpikes(q), 0.025f);
            var bg = new B();
            foreach (float sx in new[] { -1f, 1f })
            {
                var chev = new List<Vector3> { CV(sx * 0.42f, 1.18f, -0.6f), CV(sx * 0.25f, 1.02f, -0.6f), CV(sx * 0.06f, 0.86f, -0.6f) };
                CreatureGlowLine(bg, CreatureOnSurface(BackShell, CreatureJaggedPath(chev, 3, 0.015f, rng), 0.002f), 0.009f);
                var chev2 = new List<Vector3> { CV(sx * 0.4f, 0.92f, -0.6f), CV(sx * 0.18f, 0.78f, -0.6f) };
                CreatureGlowLine(bg, CreatureOnSurface(BackShell, CreatureJaggedPath(chev2, 3, 0.015f, rng), 0.002f), 0.008f);
            }
            CreatureWardenPlate(m, model, "Back", BackP, (q, n) => BSpikes(q) < 0.006f ? Color.Lerp(slateD, slateL, 0.6f) : Slate(q, 3f),
                CV(-0.62f, 0.62f, -0.85f), CV(0.62f, 1.55f, 0.1f), 0.014f, plates, bg, emberMat);

            // Bracers: octagonal stone sleeves with raised cuffs and a spiral rune.
            for (int i = 0; i < 2; i++)
            {
                float sx = i == 0 ? -1f : 1f;
                Vector3 e = elA[i], wr = wrA[i];
                Vector3 a = Vector3.Lerp(e, wr, 0.12f), bEnd = Vector3.Lerp(e, wr, 0.95f);
                Vector3 ax = (bEnd - a).normalized;
                float blen = Vector3.Distance(a, bEnd);
                Vector3 outward = CV(sx, 0f, 0.35f);
                Vector3 u = (outward - ax * Vector3.Dot(outward, ax)).normalized, v = Vector3.Cross(ax, u);
                var main = CreatureFacetsPrism((a + bEnd) * 0.5f, ax, u, v, 8, 0.5f, 0.145f, blen * 0.5f, 0.015f, 0.045f);
                var rims = CreatureFacetsPrism((a + bEnd) * 0.5f, ax, u, v, 8, 0.5f, 0.145f, blen * 0.5f, 0.015f, 0.07f);
                float Bracer(Vector3 q)
                {
                    float tt = Vector3.Dot(q - a, ax);
                    float band = Mathf.Min(Mathf.Max(-tt, tt - 0.06f), Mathf.Max(-(tt - (blen - 0.06f)), tt - blen));
                    return Mathf.Min(main.Shell(q), Mathf.Max(rims.Shell(q), band));
                }
                var rgB = new B();
                Vector3 mid = (a + bEnd) * 0.5f;
                var spiral = CreatureSpiral(mid + u * 0.21f, ax, v, 0.008f, 0.05f, 1.6f, 34, 0f);
                CreatureGlowLine(rgB, CreatureOnSurface(Bracer, spiral, 0.002f), 0.01f);
                CreatureGlowLine(rgB, CreatureOnSurface(Bracer, CreatureJagged(a + v * 0.2f + ax * 0.08f, bEnd + v * 0.15f - ax * 0.1f, 4, 0.02f, rng), 0.002f), 0.007f);
                CreatureWardenPlate(m, model, sx < 0 ? "ArmL" : "ArmR", Bracer, (q, n) => Slate(q, 6f + sx),
                    Vector3.Min(e, wr) - Vector3.one * 0.3f, Vector3.Max(e, wr) + Vector3.one * 0.3f, 0.013f, plates, rgB, emberMat);
            }

            // Greaves: ridged shin plates with pointed knee cops and a glowing Y rune.
            for (int i = 0; i < 2; i++)
            {
                float sx = i == 0 ? -1f : 1f;
                Vector3 kn = knA[i], an = anA[i];
                Vector3 a = Vector3.Lerp(kn, an, 0.12f), bEnd = Vector3.Lerp(kn, an, 0.8f);
                Vector3 ax = (bEnd - a).normalized;
                float glen = Vector3.Distance(a, bEnd);
                Vector3 u = (Vector3.forward - ax * Vector3.Dot(Vector3.forward, ax)).normalized, v = Vector3.Cross(ax, u);
                var shin = CreatureFacetsPrism((a + bEnd) * 0.5f, ax, u, v, 8, 0.5f, 0.15f, glen * 0.5f, 0.015f, 0.045f);
                var knee = CreatureFacetsAround(kn, n => 0.15f, new[]
                {
                    CV(0f, 0.5f, 0.86f), CV(0.6f, 0.3f, 0.74f), CV(-0.6f, 0.3f, 0.74f), CV(0f, -0.3f, 0.95f), CV(0.7f, -0.3f, 0.65f), CV(-0.7f, -0.3f, 0.65f),
                    CV(0f, 0.9f, 0.4f), CV(0.95f, 0f, 0.3f), CV(-0.95f, 0f, 0.3f),
                }, null, 0.02f, 0.05f);
                float Greave(Vector3 q)
                {
                    float kc = Mathf.Max(knee.Shell(q), -0.03f - Vector3.Dot(q - kn, Vector3.forward));
                    return Mathf.Min(shin.Shell(q), kc);
                }
                var gg = new B();
                Vector3 P(float t, float off) => Vector3.Lerp(a, bEnd, t) + u * 0.3f + v * off;
                var stem = new List<Vector3> { P(0.15f, 0f), P(0.35f, 0f), P(0.55f, 0f) };
                CreatureGlowLine(gg, CreatureOnSurface(Greave, CreatureJaggedPath(stem, 2, 0.008f, rng), 0.002f), 0.01f);
                foreach (float t in new[] { -1f, 1f })
                    CreatureGlowLine(gg, CreatureOnSurface(Greave, new List<Vector3> { P(0.55f, 0f), P(0.72f, t * 0.05f), P(0.9f, t * 0.09f) }, 0.002f), 0.01f);
                CreatureWardenPlate(m, model, sx < 0 ? "ShinL" : "ShinR", Greave, (q, n) => Slate(q, 8f + sx),
                    Vector3.Min(kn, an) - Vector3.one * 0.32f, Vector3.Max(kn, an) + Vector3.one * 0.32f, 0.013f, plates, gg, emberMat);
            }

            // Belt: a faceted leather band with bronze rings and a stone buckle, a stone tabard and tassets.
            Vector3 bc = CV(0f, 0.76f, 0.01f);
            var beltDirs = new Vector3[12];
            for (int k = 0; k < 12; k++) { float ang = k / 12f * Mathf.PI * 2f; beltDirs[k] = CV(Mathf.Sin(ang), 0f, Mathf.Cos(ang)); }
            var beltF = CreatureFacetsAround(bc, CreatureSupportEll(CV(0.36f, 0.2f, 0.27f)), beltDirs, null, 0.03f, 0.045f);
            Quaternion buckleInv = Quaternion.Inverse(Quaternion.Euler(0f, 0f, 45f));
            Quaternion tabardInv = Quaternion.Inverse(Quaternion.Euler(-6f, 0f, 0f));
            var tassets = new List<(Vector3 c, Quaternion inv)>();
            foreach (float sx in new[] { -1f, 1f })
                foreach (float angDeg in new[] { 35f, 78f })
                {
                    float ang = angDeg * Mathf.Deg2Rad;
                    tassets.Add((CV(sx * 0.2f, 0.585f, 0f) + CV(sx * Mathf.Sin(ang), 0f, Mathf.Cos(ang)) * 0.215f, Quaternion.Inverse(Quaternion.Euler(-7f, sx * angDeg, 0f))));
                }
            float Band(Vector3 q) => Mathf.Max(beltF.Shell(q), Mathf.Max(0.7f - q.y, q.y - 0.82f));
            float Rings(Vector3 q)
            {
                float d = 1e4f;
                foreach (float sx in new[] { -1f, 1f })
                {
                    Vector3 r = q - CV(sx * 0.19f, 0.665f, 0.33f);
                    float qx = Mathf.Sqrt(r.x * r.x + r.y * r.y) - 0.045f;
                    d = Mathf.Min(d, Mathf.Sqrt(qx * qx + r.z * r.z) - 0.015f);
                }
                return d;
            }
            float Buckle(Vector3 q) => CreatureSdBoxLocal(buckleInv * (q - CV(0f, 0.755f, 0.36f)), CV(0.042f, 0.042f, 0.014f), 0.008f);
            float Tabard(Vector3 q)
            {
                float d = CreatureSdBoxLocal(tabardInv * (q - CV(0f, 0.505f, 0.33f)), CV(0.075f, 0.195f, 0.012f), 0.01f);
                d = Mathf.Max(d, Vector3.Dot(q - CV(0f, 0.3f, 0f), CV(0.6f, -0.8f, 0f)));
                return Mathf.Max(d, Vector3.Dot(q - CV(0f, 0.3f, 0f), CV(-0.6f, -0.8f, 0f)));
            }
            float Tassets(Vector3 q)
            {
                float d = 1e4f;
                foreach (var t in tassets) d = Mathf.Min(d, CreatureSdBoxLocal(t.inv * (q - t.c), CV(0.075f, 0.11f, 0.012f), 0.008f));
                return d;
            }
            float Belt(Vector3 q) => Mathf.Min(Mathf.Min(Band(q), Rings(q)), Mathf.Min(Buckle(q), Mathf.Min(Tabard(q), Tassets(q))));
            var beltG = new B();
            CreatureGlowLine(beltG, CreatureOnSurface(Tabard, new List<Vector3> { CV(0f, 0.66f, 0.4f), CV(0f, 0.52f, 0.4f), CV(0f, 0.4f, 0.4f) }, 0.002f), 0.009f);
            CreatureGlowLine(beltG, CreatureOnSurface(Tabard, new List<Vector3> { CV(-0.045f, 0.42f, 0.4f), CV(0f, 0.37f, 0.4f), CV(0.045f, 0.42f, 0.4f) }, 0.002f), 0.008f);
            CreatureWardenPlate(m, model, "Belt", Belt, (q, n) =>
            {
                if (Rings(q) < 0.005f) return bronze * (0.9f + 0.15f * CreatureNoise(q * 40f, 1f));
                if (Band(q) < 0.005f)
                {
                    bool edge = q.y < 0.712f || q.y > 0.808f;
                    float ang = Mathf.Atan2(q.x, q.z - 0.01f);
                    bool rivet = Mathf.Abs(q.y - 0.76f) < 0.014f && Mathf.Abs(Mathf.Repeat(ang * 12f / (2f * Mathf.PI) + 0.5f, 1f) - 0.5f) < 0.06f;
                    return rivet ? bronze : (edge ? leatherD : leather * (0.9f + 0.12f * CreatureNoise(q * 25f, 4f)));
                }
                return Slate(q, 10f);
            }, CV(-0.52f, 0.26f, -0.4f), CV(0.52f, 0.86f, 0.42f), 0.011f, plates, beltG, emberMat);

            // ---------------- The maul: a leather-wrapped haft with a ring pommel, and a great banded stone head
            Vector3 dirM = CV(0.12f, 1f, 0.5f).normalized;    // held upright at its side, the head up by its shoulder
            Quaternion rotM = Quaternion.FromToRotation(Vector3.up, dirM);
            var toModel = Matrix4x4.TRS(grip, rotM, Vector3.one);
            var haft = new B();
            {
                var hs = new CreatureShape(0.01f);
                hs.Capsule(CV(0f, -0.25f, 0f), CV(0f, 0.74f, 0f), 0.04f, 0.042f, woodC, 0f);
                hs.Box(CV(0f, -0.27f, 0f), CV(0.05f, 0.03f, 0.05f), id, 0.012f, iron, 0.01f);   // pommel cap
                hs.Capsule(CV(0f, -0.29f, 0f), CV(0f, -0.318f, 0f), 0.016f, 0.016f, iron, 0.005f);
                hs.Box(CV(0f, 0.585f, 0f), CV(0.056f, 0.03f, 0.056f), id, 0.01f, iron, 0.01f);   // collar
                hs.Post = (q, n, c) => c * (0.86f + 0.2f * CreatureNoise(new Vector3(q.x * 40f, q.y * 5f, q.z * 40f), 3f));
                hs.Mesh(haft, 0.0075f, 0.02f, 0.3f);
                CreatureStrapSpiral(haft, -0.22f, 0.54f, 0.045f, 8f, 0.012f, 0.0055f, leather, leatherD);
                var ring = new Vector3[17];
                for (int k = 0; k < ring.Length; k++)
                {
                    float a = k / 16f * Mathf.PI * 2f;
                    ring[k] = CV(Mathf.Cos(a) * 0.042f, -0.36f + Mathf.Sin(a) * 0.042f, 0f);
                }
                var rr = new float[ring.Length]; var rc = new Color[ring.Length];
                for (int k = 0; k < ring.Length; k++) { rr[k] = 0.013f; rc[k] = iron; }
                CreatureTube(haft, ring, rr, rr, rc, Vector3.forward, 8, 0f, 0f, false, false);
            }
            MeshObj("Haft", model, SaveMesh(haft.ToMesh("WardenV3Haft"), "WardenV3Haft"), m.Creature, grip, rotM, Vector3.one, isStatic: false);
            var ms = new CreatureShape(0.015f);
            Vector3 hcM = CV(0f, 0.86f, 0f);
            ms.Box(hcM, CV(0.24f, 0.13f, 0.14f), id, 0.025f, slate, 0f);
            foreach (float sxx in new[] { -1f, 1f })
            {
                ms.Box(hcM + CV(sxx * 0.255f, 0f, 0f), CV(0.03f, 0.15f, 0.16f), id, 0.02f, slateL, 0.008f);   // flared striking faces
                ms.Box(hcM + CV(sxx * 0.12f, 0f, 0f), CV(0.022f, 0.142f, 0.152f), id, 0.008f, iron, 0.004f);   // iron bands
                foreach (float sy in new[] { -1f, 1f })
                    foreach (float sz in new[] { -1f, 1f })
                        ms.Sphere(hcM + CV(sxx * 0.12f, sy * 0.1f, sz * 0.152f), 0.014f, bronze, 0.003f);
            }
            ms.Capsule(CV(0f, 0.6f, 0f), CV(0f, 0.74f, 0f), 0.05f, 0.055f, iron, 0.01f);   // socket
            foreach (float sxx in new[] { -1f, 1f })
                CreatureCrack(ms, eb, toModel, hcM + CV(sxx * 0.2f, 0.1f, 0f), hcM + CV(sxx * 0.17f, -0.11f, 0f), CV(0f, 0f, 1f), 4, 0.015f, ember, 0.012f, 0.004f);
            CreatureCrack(ms, eb, toModel, hcM + CV(-0.2f, 0.05f, 0f), hcM + CV(0.2f, 0.06f, 0f), CV(0f, 1f, 0f), 6, 0.02f, ember, 0.012f, 0.004f);
            ms.Post = (q, n, c) => Color.Lerp(c * (0.9f + 0.16f * CreatureNoise(q * 9f, 12f)), grout, 1f - CreatureSlateEdge(q, 0.06f, 12f));
            foreach (float face in new[] { -1f, 1f })
            {
                var lines = new List<List<Vector3>>();
                CreatureHelixGlyph(lines, hcM + CV(0f, 0f, face * 0.22f), Vector3.up, Vector3.right, 0.2f, 0.045f, 1.5f, 30);
                foreach (var ln in lines)
                {
                    var on = CreatureOnSurface(ms.Eval, ln, 0.002f);
                    for (int k = 0; k < on.Count; k++) on[k] = toModel.MultiplyPoint3x4(on[k]);
                    CreatureGlowLine(eb, on, ln.Count > 2 ? 0.011f : 0.007f);
                }
            }
            var mb = new B();
            ms.Mesh(mb, 0.012f, 0.04f, 0.35f);
            MeshObj("MaulHead", model, SaveMesh(mb.ToMesh("WardenV3Maul"), "WardenV3Maul"), m.RockMat, grip, rotM, Vector3.one, isStatic: false);

            // Glowing seams on the rock body, boots and maul (they glow faintly even while silenced).
            CreatureNoShadow(MeshObj("Embers", model, SaveMesh(eb.ToMesh("WardenV3Embers"), "WardenV3Embers"), emberMat, Vector3.zero, Quaternion.identity, Vector3.one, isStatic: false));

            var wd = go.AddComponent<GreyWarden>();
            wd.body = body;
            wd.bodyRenderers = body.GetComponentsInChildren<Renderer>();
            wd.armorPlates = plates.ToArray();
            wd.shockMaterial = m.Shock;
            go.AddComponent<LockOnTarget>().markerHeight = 4.3f;
        }

        /// <summary>
        /// A blocky stone fist at the wrist pointing along 'along' (sx = side, for the thumb): a palm block, four
        /// finger blocks (curled round a grip, or half open) and a thumb. Returns where a held haft passes.
        /// </summary>
        private static Vector3 CreatureStoneFist(CreatureShape hs, Vector3 wrist, Vector3 along, float sx, float sc, Color c, Color cDark, bool grip)
        {
            Vector3 dn = along.normalized;
            Vector3 fwd = Vector3.forward - dn * Vector3.Dot(Vector3.forward, dn);
            if (fwd.sqrMagnitude < 1e-4f) fwd = Vector3.right - dn * Vector3.Dot(Vector3.right, dn);
            fwd.Normalize();
            Quaternion r = Quaternion.LookRotation(fwd, -dn); // local z = forward, local y = back up the arm
            Vector3 L(float x, float y, float z) => wrist + r * (new Vector3(x, y, z) * sc);
            hs.Box(L(0f, -0.11f, 0f), new Vector3(0.12f, 0.10f, 0.11f) * sc, r, 0.03f * sc, c, 0.02f * sc);
            for (int f = 0; f < 4; f++)
            {
                float x = (f - 1.5f) * 0.058f;
                if (grip)
                {
                    hs.Box(L(x, -0.2f, 0.06f), new Vector3(0.027f, 0.04f, 0.05f) * sc, r * Quaternion.Euler(-20f, 0f, 0f), 0.012f * sc, c, 0.008f * sc);
                    hs.Box(L(x, -0.17f, 0.13f), new Vector3(0.027f, 0.045f, 0.035f) * sc, r, 0.012f * sc, cDark, 0.006f * sc);
                }
                else
                {
                    hs.Box(L(x, -0.23f, 0.03f), new Vector3(0.027f, 0.05f, 0.04f) * sc, r, 0.012f * sc, c, 0.008f * sc);
                    hs.Box(L(x, -0.31f, 0.06f), new Vector3(0.025f, 0.045f, 0.035f) * sc, r * Quaternion.Euler(25f, 0f, 0f), 0.012f * sc, cDark, 0.006f * sc);
                }
            }
            hs.Box(L(-sx * 0.12f, -0.12f, 0.08f), new Vector3(0.035f, 0.06f, 0.035f) * sc, r * Quaternion.Euler(0f, 0f, sx * 20f), 0.012f * sc, c, 0.01f * sc);
            return L(0f, -0.14f, 0.1f); // through the curled fingers, in front of the palm (keeps a haft clear of the forearm)
        }

        /// <summary>
        /// Polygonises one armour plate, re-centres it on its own pivot and normalises it to roughly unit size
        /// (the transform carries the size), so GreyWarden's 0.9-unit box collider fits it when it flies off.
        /// Its glowing runes (model space, in 'glow') are normalised the same way and ride along as a "Glow" child.
        /// </summary>
        private static Transform CreatureWardenPlate(Mats m, Transform model, string pn, System.Func<Vector3, float> sdf, System.Func<Vector3, Vector3, Color> colour,
            Vector3 min, Vector3 max, float cell, List<Transform> plates, B glow = null, Material glowMat = null)
        {
            var b = new B();
            CreatureNets(b, sdf, colour, min, max, cell, 0.03f, 0.3f, 0f);
            if (b.V.Count == 0) { Debug.LogWarning("[God's Rhythm] Creatures: Warden plate " + pn + " came out empty."); return null; }
            Vector3 lo = b.V[0], hi = b.V[0];
            foreach (var v in b.V) { lo = Vector3.Min(lo, v); hi = Vector3.Max(hi, v); }
            Vector3 c = (lo + hi) * 0.5f;
            Vector3 sz = Vector3.Max(hi - lo, Vector3.one * 0.05f);
            for (int i = 0; i < b.V.Count; i++)
            {
                Vector3 v = b.V[i] - c;
                b.V[i] = new Vector3(v.x / sz.x, v.y / sz.y, v.z / sz.z);
                b.N[i] = Vector3.Scale(b.N[i], sz).normalized; // normals under the inverse scale
            }
            var mesh = SaveMesh(b.ToMesh("WardenV3Plate" + pn), "WardenV3Plate" + pn);
            var plate = MeshObj("Plate " + pn, model, mesh, m.RockMat, c, Quaternion.identity, sz, isStatic: false);
            if (glow != null && glowMat != null && glow.V.Count > 0)
            {
                for (int i = 0; i < glow.V.Count; i++)
                {
                    Vector3 v = glow.V[i] - c;
                    glow.V[i] = new Vector3(v.x / sz.x, v.y / sz.y, v.z / sz.z);
                    glow.N[i] = Vector3.Scale(glow.N[i], sz).normalized;
                }
                var gm = SaveMesh(glow.ToMesh("WardenV3Rune" + pn), "WardenV3Rune" + pn);
                CreatureNoShadow(MeshObj("Glow", plate, gm, glowMat, Vector3.zero, Quaternion.identity, Vector3.one, isStatic: false));
            }
            plates.Add(plate);
            return plate;
        }

        // =====================================================================
        // Shared parts (round 4): glow lines, runes, rope, rags, shells, coral, feathers, facets
        // =====================================================================

        /// <summary>A tiny deterministic xorshift random source.</summary>
        private sealed class CreatureRng
        {
            private uint _s;
            public CreatureRng(uint seed) { _s = seed * 747796405u + 2891336453u; if (_s == 0u) _s = 1u; }
            public float Next() { _s ^= _s << 13; _s ^= _s >> 17; _s ^= _s << 5; return (_s & 0xFFFFFFu) / 16777216f; }
            public float Range(float a, float b) => a + (b - a) * Next();
        }

        /// <summary>A glowing line (elongated balls along a polyline, vertex alpha 1 for the HelixGlow shader).</summary>
        private static void CreatureGlowLine(B glow, IList<Vector3> pts, float width, int seg = 5, int rings = 3)
        {
            if (glow == null || pts == null) return;
            width = Mathf.Max(width, 1e-4f);
            for (int i = 1; i < pts.Count; i++)
            {
                Vector3 a = pts[i - 1], c = pts[i];
                Vector3 d = c - a;
                float l = d.magnitude;
                if (l < 1e-5f) continue;
                Vector3 dir = d / l;
                Quaternion rot = Quaternion.LookRotation(dir, Mathf.Abs(dir.y) > 0.98f ? Vector3.right : Vector3.up);
                CreatureBall(glow, (a + c) * 0.5f, new Vector3(width, width, l * 0.5f + width * 0.6f), rot, Color.white, Color.white, seg, rings, 1f);
            }
        }

        /// <summary>Projects points onto a field's zero surface (Newton steps) and lifts them off it along the normal.</summary>
        private static List<Vector3> CreatureOnSurface(System.Func<Vector3, float> sdf, IList<Vector3> pts, float lift)
        {
            var res = new List<Vector3>(pts.Count);
            foreach (var p0 in pts)
            {
                Vector3 q = p0;
                for (int it = 0; it < 8; it++)
                {
                    float d = sdf(q);
                    if (Mathf.Abs(d) < 1e-5f) break;
                    Vector3 gv = CreatureGrad(sdf, q, 0.003f);
                    float gg = gv.sqrMagnitude;
                    if (gg < 1e-10f) break;
                    Vector3 step = gv * (d / gg);
                    if (step.sqrMagnitude > 0.04f) step = step.normalized * 0.2f;
                    q -= step;
                }
                Vector3 n = CreatureGrad(sdf, q, 0.003f);
                if (n.sqrMagnitude > 1e-10f) q += n.normalized * lift;
                res.Add(q);
            }
            return res;
        }

        /// <summary>Marches from a point inside a field along dir to its surface.</summary>
        private static Vector3 CreatureSurfaceF(System.Func<Vector3, float> sdf, Vector3 from, Vector3 dir, float maxDist = 1.5f)
        {
            dir.Normalize();
            if (sdf(from) >= 0f) return from;
            float t = 0f;
            for (int i = 0; i < 600 && t < maxDist; i++)
            {
                float nt = t + Mathf.Max(0.003f, -sdf(from + dir * t) * 0.7f);
                if (sdf(from + dir * nt) >= 0f)
                {
                    float lo = t, hi = nt;
                    for (int k = 0; k < 8; k++)
                    {
                        float mid = (lo + hi) * 0.5f;
                        if (sdf(from + dir * mid) >= 0f) hi = mid; else lo = mid;
                    }
                    return from + dir * hi;
                }
                t = nt;
            }
            return from + dir * t;
        }

        private static List<Vector3> CreatureSpiral(Vector3 c, Vector3 u, Vector3 v, float r0, float r1, float turns, int n, float phase)
        {
            var pts = new List<Vector3>(n);
            for (int i = 0; i < n; i++)
            {
                float t = i / (n - 1f);
                float a = phase + t * turns * Mathf.PI * 2f;
                pts.Add(c + (u * Mathf.Cos(a) + v * Mathf.Sin(a)) * Mathf.Lerp(r0, r1, t));
            }
            return pts;
        }

        /// <summary>A double-helix glyph: two crossing sine strands along 'along' plus base-pair rungs (each a line).</summary>
        private static void CreatureHelixGlyph(List<List<Vector3>> lines, Vector3 c, Vector3 along, Vector3 across, float len, float amp, float turns, int n)
        {
            var a = new List<Vector3>(n); var b = new List<Vector3>(n);
            for (int i = 0; i < n; i++)
            {
                float t = i / (n - 1f);
                float ph = t * turns * Mathf.PI * 2f;
                Vector3 p = c + along * (len * (t - 0.5f));
                a.Add(p + across * (amp * Mathf.Sin(ph)));
                b.Add(p - across * (amp * Mathf.Sin(ph)));
            }
            lines.Add(a); lines.Add(b);
            for (int j = 0; j < 64; j++)
            {
                float t = (Mathf.PI * 0.5f + j * Mathf.PI) / (turns * Mathf.PI * 2f);
                if (t >= 0.97f) break;
                if (t < 0.03f) continue;
                Vector3 p = c + along * (len * (t - 0.5f));
                float s = Mathf.Sin(t * turns * Mathf.PI * 2f) * amp * 0.8f;
                lines.Add(new List<Vector3> { p + across * s, p - across * s });
            }
        }

        /// <summary>A jagged line from a to b (zig-zag across, in a random-ish plane).</summary>
        private static List<Vector3> CreatureJagged(Vector3 a, Vector3 b, int segs, float jag, CreatureRng rng)
        {
            Vector3 ax = (b - a).normalized;
            Vector3 perp = Vector3.Cross(ax, Mathf.Abs(ax.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
            var pts = new List<Vector3>(segs + 1);
            for (int i = 0; i <= segs; i++)
            {
                float t = i / (float)segs;
                float z = (i == 0 || i == segs) ? 0f : ((i & 1) == 0 ? 1f : -1f) * jag * rng.Range(0.5f, 1.2f);
                pts.Add(Vector3.Lerp(a, b, t) + perp * z);
            }
            return pts;
        }

        private static List<Vector3> CreatureJaggedPath(List<Vector3> path, int segsPer, float jag, CreatureRng rng)
        {
            var res = new List<Vector3>();
            for (int i = 1; i < path.Count; i++)
            {
                var part = CreatureJagged(path[i - 1], path[i], segsPer, jag, rng);
                for (int k = i == 1 ? 0 : 1; k < part.Count; k++) res.Add(part[k]);
            }
            return res;
        }

        /// <summary>A rope coiled round the axis a->e (helix tube, light and dark twist bands).</summary>
        private static void CreatureRopeCoil(B b, Vector3 a, Vector3 e, float radius, float turns, float ropeR, Color c0, Color c1)
        {
            Vector3 ax = e - a;
            float len = ax.magnitude;
            if (len < 1e-4f) return;
            ax /= len;
            Vector3 u = Vector3.Cross(ax, Mathf.Abs(ax.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
            Vector3 v = Vector3.Cross(ax, u);
            int n = Mathf.Max(8, Mathf.CeilToInt(turns * 14f));
            var pts = new Vector3[n + 1]; var rad = new float[n + 1]; var cols = new Color[n + 1];
            for (int i = 0; i <= n; i++)
            {
                float t = i / (float)n, ang = t * turns * Mathf.PI * 2f;
                pts[i] = a + ax * (len * t) + (u * Mathf.Cos(ang) + v * Mathf.Sin(ang)) * radius;
                rad[i] = ropeR;
                cols[i] = (i % 3 == 0) ? c1 : c0;
            }
            CreatureTube(b, pts, rad, rad, cols, ax, 6, 0f, 0f, true, true);
        }

        /// <summary>A closed rope loop through the given points.</summary>
        private static void CreatureRopeLoop(B b, Vector3[] loop, float ropeR, Color c0, Color c1)
        {
            var pts = new Vector3[loop.Length + 1];
            for (int i = 0; i < loop.Length; i++) pts[i] = loop[i];
            pts[loop.Length] = loop[0];
            CreatureRopeLine(b, pts, ropeR, c0, c1);
        }

        /// <summary>A rope along a polyline (resampled smoothly), with twist bands.</summary>
        private static void CreatureRopeLine(B b, IList<Vector3> path, float ropeR, Color c0, Color c1)
        {
            if (path.Count < 2) return;
            var pts = new List<Vector3>();
            for (int i = 0; i < path.Count - 1; i++)
            {
                Vector3 p0 = path[Mathf.Max(i - 1, 0)], p1 = path[i], p2 = path[i + 1], p3 = path[Mathf.Min(i + 2, path.Count - 1)];
                for (int k = 0; k < 4; k++)
                {
                    float t = k / 4f, t2 = t * t, t3 = t2 * t;
                    pts.Add(0.5f * ((2f * p1) + (-p0 + p2) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 + (-p0 + 3f * p1 - 3f * p2 + p3) * t3));
                }
            }
            pts.Add(path[path.Count - 1]);
            var rad = new float[pts.Count]; var cols = new Color[pts.Count];
            for (int i = 0; i < pts.Count; i++) { rad[i] = ropeR; cols[i] = (i % 2 == 0) ? c1 : c0; }
            CreatureTube(b, pts.ToArray(), rad, rad, cols, Vector3.up, 6, 0f, 0f, true, true);
        }

        /// <summary>
        /// A hanging rag: a thin, tapering strip falling from 'top' (vertex alpha ramps 0 -> 1 down it, the
        /// flutter weight for the wind material).
        /// </summary>
        private static void CreatureRag(B b, Vector3 top, Vector3 outDir, Vector3 down, float len, float wid, Color c0, Color c1, float seed)
        {
            down.Normalize();
            outDir -= down * Vector3.Dot(outDir, down);
            if (outDir.sqrMagnitude < 1e-6f) outDir = Vector3.forward;
            outDir.Normalize();
            Vector3 side = Vector3.Cross(down, outDir).normalized;
            const int n = 7;
            var pts = new Vector3[n]; var wd = new float[n]; var th = new float[n]; var cols = new Color[n];
            for (int k = 0; k < n; k++)
            {
                float t = k / (n - 1f);
                pts[k] = top + down * (len * t) + outDir * (0.025f * t + 0.012f * Mathf.Sin(t * 4f + seed) * t) + side * (0.015f * Mathf.Sin(t * 3f + seed * 1.7f) * t);
                wd[k] = Mathf.Max(0.002f, wid * Mathf.Lerp(1f, 0.15f, t * t) * (0.85f + 0.15f * Mathf.Sin(t * 11f + seed)));
                th[k] = 0.0045f;
                cols[k] = Color.Lerp(c0, c1, t * 0.85f);
            }
            CreatureTube(b, pts, wd, th, cols, side, 6, 0f, 1f, false, true);
        }

        /// <summary>A ribbed scallop shell lying on a surface (normal n), its hinge at 'hinge' and its fan opening towards 'up'.</summary>
        private static void CreatureScallop(B b, Vector3 hinge, Vector3 n, Vector3 up, float size, Color c0, Color c1)
        {
            n.Normalize();
            up = (up - n * Vector3.Dot(up, n));
            if (up.sqrMagnitude < 1e-6f) up = Vector3.Cross(n, Vector3.right);
            up.Normalize();
            Vector3 right = Vector3.Cross(n, up);
            const int nr = 6, na = 13;
            Vector3 P(float r, float a)
            {
                float dome = size * 0.22f * Mathf.Sin(Mathf.PI * Mathf.Min(r * 0.9f + 0.1f, 1f));
                float rib = size * 0.025f * r * (0.5f + 0.5f * Mathf.Cos(a * 14f));
                return hinge + (up * Mathf.Cos(a) + right * Mathf.Sin(a)) * (r * size) + n * (dome + rib);
            }
            for (int face = 0; face < 2; face++)
            {
                int start = b.V.Count;
                for (int i = 0; i <= nr; i++)
                    for (int j = 0; j < na; j++)
                    {
                        float r = i / (float)nr, a = Mathf.Lerp(-1.3f, 1.3f, j / (na - 1f));
                        Vector3 p = P(r, a);
                        Vector3 dr = P(Mathf.Min(r + 0.02f, 1f), a) - P(Mathf.Max(r - 0.02f, 0f), a);
                        Vector3 da = P(Mathf.Max(r, 0.05f), a + 0.02f) - P(Mathf.Max(r, 0.05f), a - 0.02f);
                        Vector3 nn = Vector3.Cross(dr, da);
                        nn = nn.sqrMagnitude > 1e-12f ? nn.normalized : n;
                        if (Vector3.Dot(nn, n) < 0f) nn = -nn;
                        Color c = Color.Lerp(c0, c1, (0.5f + 0.5f * Mathf.Cos(a * 14f)) * (0.3f + 0.7f * r));
                        if (face == 1) { p -= n * (size * 0.04f); nn = -nn; c *= 0.85f; }
                        c.a = 0f;
                        b.Add(p, nn, c);
                    }
                for (int i = 0; i < nr; i++)
                    for (int j = 0; j < na - 1; j++)
                    {
                        int a0 = start + i * na + j, a1 = a0 + 1, b0 = a0 + na, b1 = b0 + 1;
                        CreatureTri(b, a0, a1, b1);
                        CreatureTri(b, a0, b1, b0);
                    }
            }
        }

        /// <summary>A barnacle: a little ridged cone on a surface with a dark opening at the top.</summary>
        private static void CreatureBarnacle(B b, Vector3 p, Vector3 n, float r, Color shell, Color hole)
        {
            n.Normalize();
            var pts = new[] { p, p + n * (r * 0.6f), p + n * (r * 1.05f) };
            var rad = new[] { r, r * 0.8f, r * 0.55f };
            var cols = new[] { shell * 0.85f, shell, Color.Lerp(shell, Color.white, 0.3f) };
            CreatureTube(b, pts, rad, rad, cols, Vector3.Cross(n, Vector3.right).sqrMagnitude > 1e-4f ? Vector3.Cross(n, Vector3.right) : Vector3.forward, 7, 0f, 0f, false, false);
            CreatureBall(b, p + n * (r * 0.95f), new Vector3(r * 0.46f, r * 0.2f, r * 0.46f), Quaternion.FromToRotation(Vector3.up, n), hole, hole, 7, 4, 0f);
        }

        /// <summary>
        /// A branching coral antler: a curving tube that splits into two or three smaller branches 'depth' times,
        /// ending in pale bulbs with soft glows (into glow).
        /// </summary>
        private static void CreatureCoralTree(B b, B glow, Vector3 start, Vector3 dir, float len, float rad, int depth, int maxDepth,
            Color c0, Color c1, Color bulb, CreatureRng rng)
        {
            dir.Normalize();
            Vector3 perp = Vector3.Cross(dir, new Vector3(rng.Range(-1f, 1f), rng.Range(-1f, 1f), rng.Range(-1f, 1f)));
            if (perp.sqrMagnitude < 1e-4f) perp = Vector3.Cross(dir, Vector3.right);
            if (perp.sqrMagnitude < 1e-4f) perp = Vector3.Cross(dir, Vector3.forward);
            perp.Normalize();
            float l0 = (maxDepth - depth) / (float)(maxDepth + 1), l1 = (maxDepth - depth + 1) / (float)(maxDepth + 1);
            const int n = 6;
            var pts = new Vector3[n]; var rads = new float[n]; var cols = new Color[n];
            for (int k = 0; k < n; k++)
            {
                float t = k / (n - 1f);
                pts[k] = start + dir * (len * t) + perp * (0.12f * len * t * t) + Vector3.up * (0.1f * len * t * t);
                rads[k] = Mathf.Lerp(rad, rad * 0.7f, t);
                cols[k] = Color.Lerp(c0, c1, Mathf.Lerp(l0, l1, t));
            }
            CreatureTube(b, pts, rads, rads, cols, perp, 10, 0f, 0f, false, true);
            Vector3 end = pts[n - 1];
            Vector3 ed = (pts[n - 1] - pts[n - 2]).normalized;
            if (depth <= 0)
            {
                CreatureBall(b, end + ed * (rad * 0.35f), Vector3.one * (rad * 1.05f), Quaternion.identity, bulb, Color.Lerp(c1, bulb, 0.5f), 8, 5, 0f);
                CreatureBall(glow, end + ed * (rad * 0.5f), Vector3.one * Mathf.Max(rad * 2.2f, 0.016f), Quaternion.identity, Color.white, Color.white, 7, 4, 1f);
                return;
            }
            int kids = 2 + (rng.Next() < 0.4f ? 1 : 0);
            float spin = rng.Range(0f, 360f);
            for (int c = 0; c < kids; c++)
            {
                Vector3 axis = Quaternion.AngleAxis(spin + c * 360f / kids, ed) * perp;
                Vector3 cd = Quaternion.AngleAxis(rng.Range(28f, 48f), axis) * ed;
                cd = (cd + Vector3.up * 0.25f).normalized;
                CreatureCoralTree(b, glow, end - ed * (rad * 0.3f), cd, len * rng.Range(0.6f, 0.75f), rad * 0.7f, depth - 1, maxDepth, c0, c1, bulb, rng);
            }
            if (depth >= 2 && rng.Next() < 0.7f)
            {
                Vector3 axis = Vector3.Cross(dir, Vector3.up).sqrMagnitude > 1e-4f ? Vector3.Cross(dir, Vector3.up).normalized : perp;
                Vector3 sd = (Quaternion.AngleAxis(rng.Range(-60f, 60f), axis) * dir + Vector3.up * 0.3f).normalized;
                CreatureCoralTree(b, glow, pts[2], sd, len * 0.45f, rad * 0.6f, 0, maxDepth, c0, c1, bulb, rng);
            }
        }

        /// <summary>
        /// A feather: a flat, leaf-shaped tube from root along dir, lying in the plane facing nrm, curling along
        /// nrm by 'curl'. If glow is given, its gold outline (both faces) is added there.
        /// </summary>
        private static void CreatureFeather(B b, B glow, Vector3 root, Vector3 dir, Vector3 nrm, float len, float wid, Color c0, Color c1, float alpha1, float curl)
        {
            dir.Normalize();
            Vector3 side = Vector3.Cross(nrm, dir);
            if (side.sqrMagnitude < 1e-8f) side = Vector3.Cross(dir, Vector3.up);
            if (side.sqrMagnitude < 1e-8f) side = Vector3.Cross(dir, Vector3.right);
            side.Normalize();
            Vector3 fn = Vector3.Cross(dir, side).normalized;
            const int n = 7;
            var pts = new Vector3[n]; var wd = new float[n]; var th = new float[n]; var cols = new Color[n];
            for (int k = 0; k < n; k++)
            {
                float t = k / (n - 1f);
                pts[k] = root + dir * (len * t) + fn * (curl * len * t * t);
                wd[k] = wid * Mathf.Pow(Mathf.Max(0f, Mathf.Sin(Mathf.PI * (0.12f + 0.88f * t))), 0.6f) + 0.002f;
                th[k] = Mathf.Max(0.004f, wd[k] * 0.16f);
                cols[k] = Color.Lerp(c0, c1, Mathf.Pow(t, 1.5f));
            }
            CreatureTube(b, pts, wd, th, cols, side, 6, 0f, alpha1, false, true);
            if (glow == null) return;
            for (int f = 0; f < 2; f++)
            {
                float fs = f == 0 ? 1f : -1f;
                var edge = new List<Vector3>();
                for (int k = 2; k < n; k++) edge.Add(pts[k] - side * (wd[k] * 0.92f) + fn * fs * (th[k] + 0.0015f));
                edge.Add(pts[n - 1] + dir * 0.004f + fn * fs * 0.003f);
                for (int k = n - 1; k >= 2; k--) edge.Add(pts[k] + side * (wd[k] * 0.92f) + fn * fs * (th[k] + 0.0015f));
                CreatureGlowLine(glow, edge, 0.0028f, 4, 2);
            }
        }

        /// <summary>A tube like CreatureTube but with an explicit width direction per ring (for twisting ribbons).</summary>
        private static void CreatureTubeSides(B b, Vector3[] pts, Vector3[] sidesIn, float[] width, float[] thick, Color[] cols, int sides, float alpha0, float alpha1, bool capEnd)
        {
            int n = pts.Length;
            if (n < 2) return;
            int start = b.V.Count;
            for (int i = 0; i < n; i++)
            {
                Vector3 tan = pts[Mathf.Min(i + 1, n - 1)] - pts[Mathf.Max(i - 1, 0)];
                tan = tan.sqrMagnitude > 1e-12f ? tan.normalized : Vector3.up;
                Vector3 side = sidesIn[i] - tan * Vector3.Dot(sidesIn[i], tan);
                if (side.sqrMagnitude < 1e-8f) side = Vector3.Cross(tan, Mathf.Abs(tan.y) < 0.9f ? Vector3.up : Vector3.right);
                side.Normalize();
                Vector3 up = Vector3.Cross(tan, side).normalized;
                float w = Mathf.Max(width[i], 1e-4f), th = Mathf.Max(thick[i], 1e-4f);
                Color c = cols[i];
                c.a = Mathf.Lerp(alpha0, alpha1, i / (float)(n - 1));
                for (int j = 0; j < sides; j++)
                {
                    float ang = j / (float)sides * Mathf.PI * 2f;
                    float cs = Mathf.Cos(ang), sn = Mathf.Sin(ang);
                    b.Add(pts[i] + side * (cs * w) + up * (sn * th), (side * (cs / w) + up * (sn / th)).normalized, c);
                }
            }
            for (int i = 0; i < n - 1; i++)
                for (int j = 0; j < sides; j++)
                {
                    int a0 = start + i * sides + j, a1 = start + i * sides + (j + 1) % sides;
                    CreatureTri(b, a0, a1, a1 + sides);
                    CreatureTri(b, a0, a1 + sides, a0 + sides);
                }
            if (capEnd)
            {
                Color c = cols[n - 1]; c.a = alpha1;
                Vector3 tan = (pts[n - 1] - pts[n - 2]).normalized;
                int ring = start + (n - 1) * sides;
                int tip = b.Add(pts[n - 1] + tan * (Mathf.Min(width[n - 1], thick[n - 1]) * 0.8f), tan, c);
                for (int j = 0; j < sides; j++) CreatureTri(b, ring + j, ring + (j + 1) % sides, tip);
            }
        }

        /// <summary>A flat leather strap wound in a helix round the Y axis from y0 to y1.</summary>
        private static void CreatureStrapSpiral(B b, float y0, float y1, float radius, float turns, float halfWidth, float thick, Color c0, Color c1)
        {
            int n = Mathf.CeilToInt(turns * 18f);
            var pts = new Vector3[n + 1]; var wd = new float[n + 1]; var th = new float[n + 1]; var cols = new Color[n + 1];
            for (int i = 0; i <= n; i++)
            {
                float t = i / (float)n, a = t * turns * Mathf.PI * 2f;
                pts[i] = new Vector3(Mathf.Cos(a) * radius, Mathf.Lerp(y0, y1, t), Mathf.Sin(a) * radius);
                wd[i] = halfWidth; th[i] = thick;
                cols[i] = Color.Lerp(c0, c1, 0.5f + 0.5f * Mathf.Sin(a * 3f));
            }
            CreatureTube(b, pts, wd, th, cols, Vector3.up, 6, 0f, 0f, true, true);
        }

        /// <summary>Faceted armour: a solid convex polyhedron (outer planes) hollowed by a smaller one (inner planes).</summary>
        private sealed class CreatureFacets
        {
            public Vector3 C;
            public Vector3[] NOut, NIn;
            public float[] DOut, DIn;

            private static float Poly(Vector3 p, Vector3[] n, float[] d)
            {
                float m = -1e4f;
                for (int i = 0; i < n.Length; i++) m = Mathf.Max(m, Vector3.Dot(p, n[i]) - d[i]);
                return m;
            }

            public float Outer(Vector3 q) => Poly(q - C, NOut, DOut);
            public float Inner(Vector3 q) => Poly(q - C, NIn, DIn);
            public float Shell(Vector3 q) => Mathf.Max(Outer(q), -Inner(q));
        }

        private static System.Func<Vector3, float> CreatureSupportEll(Vector3 r) =>
            n => Mathf.Sqrt(r.x * r.x * n.x * n.x + r.y * r.y * n.y * n.y + r.z * r.z * n.z * n.z);

        /// <summary>Facets round a convex core given by its support function: each plane sits margin (inner) or margin + thick (outer) clear of it.</summary>
        private static CreatureFacets CreatureFacetsAround(Vector3 c, System.Func<Vector3, float> support, Vector3[] outDirs, Vector3[] inDirs, float margin, float thick)
        {
            if (inDirs == null) inDirs = outDirs;
            var f = new CreatureFacets { C = c, NOut = new Vector3[outDirs.Length], DOut = new float[outDirs.Length], NIn = new Vector3[inDirs.Length], DIn = new float[inDirs.Length] };
            for (int i = 0; i < outDirs.Length; i++) { f.NOut[i] = outDirs[i].normalized; f.DOut[i] = support(f.NOut[i]) + margin + thick; }
            for (int i = 0; i < inDirs.Length; i++) { f.NIn[i] = inDirs[i].normalized; f.DIn[i] = support(f.NIn[i]) + margin; }
            return f;
        }

        /// <summary>
        /// A hollow faceted sleeve round an axis (centre c, axis ax, basis u/v): 'sides' faces starting at angle
        /// offset*step from u, closed at +/-halfLen outside, open inside.
        /// </summary>
        private static CreatureFacets CreatureFacetsPrism(Vector3 c, Vector3 ax, Vector3 u, Vector3 v, int sides, float offset, float rad, float halfLen, float margin, float thick)
        {
            var f = new CreatureFacets { C = c, NOut = new Vector3[sides + 2], DOut = new float[sides + 2], NIn = new Vector3[sides], DIn = new float[sides] };
            for (int k = 0; k < sides; k++)
            {
                float a = (k + offset) / sides * Mathf.PI * 2f;
                Vector3 n = (u * Mathf.Cos(a) + v * Mathf.Sin(a)).normalized;
                f.NOut[k] = n; f.DOut[k] = rad + margin + thick;
                f.NIn[k] = n; f.DIn[k] = rad + margin;
            }
            f.NOut[sides] = ax.normalized; f.DOut[sides] = halfLen;
            f.NOut[sides + 1] = -ax.normalized; f.DOut[sides + 1] = halfLen;
            return f;
        }

        private static float CreatureFrac(float x) => x - Mathf.Floor(x);

        private static Vector3 CreatureHash3(int x, int y, int z, float seed)
        {
            float n = x * 127.1f + y * 311.7f + z * 74.7f + seed * 19.19f;
            return new Vector3(CreatureFrac(Mathf.Sin(n) * 43758.5453f), CreatureFrac(Mathf.Sin(n + 1.7f) * 22578.1459f), CreatureFrac(Mathf.Sin(n + 3.1f) * 19642.349f));
        }

        /// <summary>
        /// 3D Voronoi tiles: returns (distance to the cell edge in cell units, the cell's random value). Used to
        /// cut carved stone into blocks.
        /// </summary>
        private static Vector2 CreatureVoronoi(Vector3 q, float cellSize, float seed)
        {
            Vector3 p = q / cellSize;
            int ix = Mathf.FloorToInt(p.x), iy = Mathf.FloorToInt(p.y), iz = Mathf.FloorToInt(p.z);
            float d1 = 1e9f, d2 = 1e9f, v1 = 0f;
            for (int dz = -1; dz <= 1; dz++)
                for (int dy = -1; dy <= 1; dy++)
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        Vector3 h = CreatureHash3(ix + dx, iy + dy, iz + dz, seed);
                        Vector3 fp = new Vector3(ix + dx, iy + dy, iz + dz) + h * 0.8f + Vector3.one * 0.1f;
                        float d = (p - fp).magnitude;
                        if (d < d1) { d2 = d1; d1 = d; v1 = h.x; }
                        else if (d < d2) d2 = d;
                    }
            return new Vector2(d2 - d1, v1);
        }

        /// <summary>1 inside a carved stone block, falling to 0 on the grout line between blocks.</summary>
        private static float CreatureSlateEdge(Vector3 q, float cellSize, float seed) => CreatureSmooth(0.02f, 0.09f, CreatureVoronoi(q, cellSize, seed).x);

        /// <summary>Carved slate: blocks of varied tone with dark grout lines between them.</summary>
        private static Color CreatureSlate(Vector3 q, float cellSize, float seed, Color light, Color dark, Color grout)
        {
            Vector2 vo = CreatureVoronoi(q, cellSize, seed);
            Color c = Color.Lerp(dark, light, Mathf.Clamp01(0.25f + 0.6f * vo.y + 0.15f * CreatureNoise(q * 14f, seed)));
            return Color.Lerp(grout, c, CreatureSmooth(0.02f, 0.09f, vo.x));
        }


        // =====================================================================
        // Shared parts: hands, feet, coral, cracks
        // =====================================================================

        /// <summary>
        /// A chunky cartoon hand (palm, three fingers, thumb, pale nails) at the wrist, pointing along 'along';
        /// sx mirrors it for the left side. Returns the middle of the palm (where a held weapon goes).
        /// </summary>
        private static Vector3 CreatureHand(CreatureShape hs, Vector3 wrist, Vector3 along, float sx, float sc, Color skin, Color nail, bool fist)
        {
            Quaternion r = Quaternion.FromToRotation(Vector3.down, along.normalized);
            Vector3 H(float x, float y, float z) => wrist + r * (new Vector3(sx * x, y, z) * sc);
            hs.Capsule(H(0f, 0.04f, 0f), H(0.01f, -0.05f, 0.01f), 0.065f * sc, 0.06f * sc, skin, 0.02f * sc);
            hs.Ellipsoid(H(0.012f, -0.1f, 0.015f), new Vector3(0.055f, 0.08f, 0.075f) * sc, r, skin, 0.03f * sc);
            for (int f = 0; f < 3; f++)
            {
                float zo = (f - 1) * 0.045f;
                Vector3 k0 = H(0.015f, -0.16f, zo);
                Vector3 k1 = fist ? H(-0.025f, -0.205f, zo) : H(0f, -0.215f, zo + 0.005f);
                Vector3 k2 = fist ? H(-0.065f, -0.175f, zo) : H(-0.03f, -0.255f, zo + 0.01f);
                hs.Capsule(k0, k1, 0.03f * sc, 0.026f * sc, skin, 0.012f * sc);
                hs.Capsule(k1, k2, 0.026f * sc, 0.021f * sc, skin, 0.01f * sc);
                hs.PaintSphere(k2 + (k2 - k1).normalized * (0.014f * sc), 0.02f * sc, nail, 0.005f * sc);
            }
            Vector3 t0 = H(-0.02f, -0.07f, 0.065f), t1 = H(-0.035f, -0.13f, 0.09f);
            Vector3 t2 = fist ? H(-0.06f, -0.16f, 0.06f) : H(-0.05f, -0.17f, 0.085f);
            hs.Capsule(t0, t1, 0.03f * sc, 0.026f * sc, skin, 0.015f * sc);
            hs.Capsule(t1, t2, 0.026f * sc, 0.02f * sc, skin, 0.01f * sc);
            hs.PaintSphere(t2 + (t2 - t1).normalized * (0.012f * sc), 0.018f * sc, nail, 0.005f * sc);
            return H(-0.015f, -0.15f, 0.015f);
        }

        /// <summary>A rounded three-toed foot under the ankle (call ClipPlane afterwards for a flat sole).</summary>
        private static void CreatureFoot(CreatureShape fs, Vector3 ankle, float sc, Color skin, Color nail)
        {
            fs.Capsule(ankle + Vector3.up * (0.05f * sc), new Vector3(ankle.x, 0.075f * sc, ankle.z + 0.02f * sc), 0.075f * sc, 0.07f * sc, skin, 0.02f * sc);
            fs.Ellipsoid(new Vector3(ankle.x, 0.055f * sc, ankle.z + 0.07f * sc), new Vector3(0.1f, 0.06f, 0.14f) * sc, Quaternion.identity, skin, 0.035f * sc);
            fs.Sphere(new Vector3(ankle.x, 0.055f * sc, ankle.z - 0.03f * sc), 0.06f * sc, skin, 0.03f * sc);
            for (int t = -1; t <= 1; t++)
            {
                Vector3 toe = new Vector3(ankle.x + t * 0.055f * sc, 0.045f * sc, ankle.z + (0.195f - Mathf.Abs(t) * 0.02f) * sc);
                fs.Sphere(toe, 0.043f * sc, skin, 0.025f * sc);
                fs.PaintSphere(toe + new Vector3(0f, 0.005f, 0.04f) * sc, 0.022f * sc, nail, 0.005f * sc);
            }
        }

        /// <summary>A branching coral spine growing out of the body surface along dir. Returns the main tip.</summary>
        private static Vector3 CreatureCoral(B b, CreatureShape body, Vector3 origin, Vector3 dir, float len, float rad, Color coral, Color tip, float seed)
        {
            dir.Normalize();
            Vector3 hit = CreatureSurface(body, origin, dir);
            Vector3 bend = Vector3.Cross(dir, Vector3.right);
            if (bend.sqrMagnitude < 1e-4f) bend = Vector3.Cross(dir, Vector3.forward);
            bend.Normalize();
            Vector3 rise = (dir + Vector3.up * 0.5f).normalized;
            const int n = 7;
            var pts = new Vector3[n]; var w = new float[n]; var cols = new Color[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (n - 1f);
                pts[i] = hit - dir * 0.03f + Vector3.Lerp(dir, rise, t) * (len * t) + bend * (Mathf.Sin(t * 3f + seed) * 0.02f * t);
                w[i] = Mathf.Lerp(rad, rad * 0.4f, t);
                cols[i] = Color.Lerp(coral, tip, t * t);
            }
            CreatureTube(b, pts, w, w, cols, bend, 7, 0f, 0f, false, true);
            CreatureBall(b, pts[n - 1], Vector3.one * (rad * 0.62f), Quaternion.identity, tip, Color.Lerp(coral, tip, 0.7f), 8, 5, 0f);
            for (int k = 0; k < 2; k++)
            {
                int at = k == 0 ? 2 : 4;
                float side = k == 0 ? 1f : -1f;
                Vector3 bd = (dir * 0.5f + bend * (side * 0.85f) + Vector3.up * 0.35f).normalized;
                float l2 = len * (k == 0 ? 0.5f : 0.38f);
                const int n2 = 5;
                var p2 = new Vector3[n2]; var w2 = new float[n2]; var c2 = new Color[n2];
                for (int i = 0; i < n2; i++)
                {
                    float t = i / (n2 - 1f);
                    p2[i] = pts[at] - bd * (rad * 0.3f) + bd * (l2 * t) + Vector3.up * (l2 * 0.25f * t * t);
                    w2[i] = Mathf.Lerp(w[at] * 0.75f, rad * 0.32f, t);
                    c2[i] = Color.Lerp(cols[at], tip, t);
                }
                CreatureTube(b, p2, w2, w2, c2, dir, 6, 0f, 0f, false, true);
                CreatureBall(b, p2[n2 - 1], Vector3.one * (rad * 0.5f), Quaternion.identity, tip, tip, 7, 4, 0f);
            }
            return pts[n - 1];
        }

        /// <summary>
        /// A jagged crack across a shape's surface: painted into its colours (call before meshing it) and
        /// traced with thin glowing seams into 'glow' (transformed by toGlow), lifted 'lift' off the surface so a
        /// displaced or noisy mesh does not bury them. (Seams carry vertex alpha 1: HelixGlow multiplies by it.)
        /// </summary>
        private static void CreatureCrack(CreatureShape s, B glow, Matrix4x4 toGlow, Vector3 a, Vector3 b, Vector3 outward, int segs, float jag, Color ember, float width, float lift = 0f)
        {
            Vector3 liftV = outward.normalized * lift;
            Vector3 axis = (b - a).normalized;
            Vector3 perp = Vector3.Cross(axis, outward.normalized);
            if (perp.sqrMagnitude < 1e-6f) perp = Vector3.Cross(axis, Vector3.up);
            perp.Normalize();
            Vector3 prev = Vector3.zero;
            for (int i = 0; i <= segs; i++)
            {
                float t = i / (float)segs;
                float zig = (i == 0 || i == segs) ? 0f : ((i & 1) == 0 ? jag : -jag);
                Vector3 hit = CreatureSurface(s, Vector3.Lerp(a, b, t) + perp * zig, outward);
                if (i > 0)
                {
                    s.PaintCapsule(prev, hit, width, width * 0.8f, ember, width * 0.4f);
                    Vector3 seg = hit - prev;
                    if (seg.sqrMagnitude > 1e-6f)
                    {
                        Vector3 sd = seg.normalized;
                        Quaternion r = toGlow.rotation * Quaternion.LookRotation(sd, Mathf.Abs(sd.y) > 0.98f ? Vector3.right : Vector3.up);
                        CreatureBall(glow, toGlow.MultiplyPoint3x4((prev + hit) * 0.5f + liftV), new Vector3(width * 0.9f, width * 0.9f, seg.magnitude * 0.55f), r,
                            Color.white, Color.white, 6, 4, 1f);
                    }
                }
                prev = hit;
            }
        }

        // =====================================================================
        // Materials and small helpers
        // =====================================================================

        private static Vector3 CV(float x, float y, float z) => new Vector3(x, y, z);

        private static bool CreatureMeshAlive(Mesh mesh) => mesh != null && AssetDatabase.Contains(mesh);

        private static void CreatureNoShadow(Transform t)
        {
            var r = t != null ? t.GetComponent<Renderer>() : null;
            if (r != null) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        /// <summary>The creature toon look plus wind flutter (vertex alpha = how much a part flutters).</summary>
        private static Material CreatureFlutterMaterial()
        {
            var mat = Mats.Toon("CreatureFlutter", Color.white, vertexColor: true);
            Mats.SetColor(mat, "_ShadeColor", new Color(0.62f, 0.6f, 0.82f));
            Mats.SetColor(mat, "_OutlineColor", new Color(0.12f, 0.07f, 0.18f));
            Mats.SetFloat(mat, "_RimStrength", 0.35f);
            Mats.SetFloat(mat, "_AmbientStrength", 0.3f);
            Mats.SetFloat(mat, "_WindAmount", 0.16f);
            Mats.SetFloat(mat, "_WindSpeed", 5.5f);
            return mat;
        }

        /// <summary>An additive pulsing glow (HelixGlow) for embers and song motes.</summary>
        private static Material CreatureGlowMaterial(string name, Color c, float intensity, float pulse, float speed)
        {
            var mat = Mats.Make(name, "GodsRhythm/HelixGlow", "Universal Render Pipeline/Unlit", c);
            Mats.SetFloat(mat, "_Intensity", intensity);
            Mats.SetFloat(mat, "_PulseAmount", pulse);
            Mats.SetFloat(mat, "_PulseSpeed", speed);
            Mats.SetFloat(mat, "_FresnelStrength", 0.3f);
            return mat;
        }

        private static float CreatureNoise(Vector3 p, float seed)
        {
            float a = Mathf.PerlinNoise(p.x + seed * 1.37f, p.y + seed * 0.71f);
            float b = Mathf.PerlinNoise(p.y + seed * 2.11f, p.z - seed * 1.93f);
            float c = Mathf.PerlinNoise(p.z - seed * 0.53f, p.x + seed * 2.77f);
            return (a + b + c) / 3f * 2f - 1f;
        }

        // =====================================================================
        // Signed-distance modelling
        // =====================================================================

        private static float CreatureSMin(float a, float b, float k)
        {
            if (k <= 1e-6f) return Mathf.Min(a, b);
            float h = Mathf.Max(k - Mathf.Abs(a - b), 0f) / k;
            return Mathf.Min(a, b) - h * h * k * 0.25f;
        }

        private static float CreatureSMax(float a, float b, float k) => -CreatureSMin(-a, -b, k);

        private static float CreatureSmooth(float e0, float e1, float x)
        {
            float t = Mathf.Clamp01((x - e0) / (e1 - e0));
            return t * t * (3f - 2f * t);
        }

        /// <summary>Approximate distance to an axis-aligned ellipsoid at the origin (q is local).</summary>
        private static float CreatureSdEll(Vector3 q, Vector3 r)
        {
            float k0 = new Vector3(q.x / r.x, q.y / r.y, q.z / r.z).magnitude;
            float k1 = new Vector3(q.x / (r.x * r.x), q.y / (r.y * r.y), q.z / (r.z * r.z)).magnitude;
            if (k1 < 1e-6f) return -Mathf.Min(r.x, Mathf.Min(r.y, r.z));
            return k0 * (k0 - 1f) / k1;
        }

        /// <summary>Tapered capsule from a (radius r0) to b (radius r1).</summary>
        private static float CreatureSdCap(Vector3 p, Vector3 a, Vector3 b, float r0, float r1)
        {
            Vector3 ba = b - a;
            float t = Mathf.Clamp01(Vector3.Dot(p - a, ba) / Mathf.Max(ba.sqrMagnitude, 1e-8f));
            return (p - (a + ba * t)).magnitude - Mathf.Lerp(r0, r1, t);
        }

        /// <summary>Rounded box at the origin: inner half-extents plus a rounding radius (q is local).</summary>
        private static float CreatureSdBoxLocal(Vector3 q, Vector3 inner, float rad)
        {
            Vector3 d = new Vector3(Mathf.Abs(q.x) - inner.x, Mathf.Abs(q.y) - inner.y, Mathf.Abs(q.z) - inner.z);
            Vector3 o = Vector3.Max(d, Vector3.zero);
            return o.magnitude + Mathf.Min(Mathf.Max(d.x, Mathf.Max(d.y, d.z)), 0f) - rad;
        }

        /// <summary>
        /// A creature sculpt: primitives applied in order (smooth add, smooth carve, flat clip), plus colour
        /// zones. Colour comes from the nearest added primitives (blended) and then the paint volumes in order.
        /// </summary>
        private sealed class CreatureShape
        {
            private const int KSphere = 0, KEll = 1, KCap = 2, KBox = 3, KPlane = 4;
            private const int MAdd = 0, MCut = 1, MPaint = 2, MClip = 3;

            private struct Op
            {
                public int Kind, Mode;
                public Vector3 A, B, R;
                public float R0, R1, K;
                public Quaternion Inv;
                public Color Col;
                public Vector3 C;
                public float Rad;
                public Vector3 Min, Max;
            }

            private readonly List<Op> _ops = new List<Op>();
            private Op[] _arr;
            private readonly float _soft;
            /// <summary>Optional final colour tweak (grain, stripes...): (position, normal, colour) => colour.</summary>
            public System.Func<Vector3, Vector3, Color, Color> Post;

            public CreatureShape(float colourSoftness) { _soft = Mathf.Max(0.002f, colourSoftness); }

            private void Push(int kind, int mode, Vector3 a, Vector3 b, Vector3 r, float r0, float r1, Quaternion rot, Color col, float k)
            {
                var o = new Op { Kind = kind, Mode = mode, A = a, B = b, R = r, R0 = r0, R1 = r1, K = k, Inv = Quaternion.Inverse(rot), Col = col };
                switch (kind)
                {
                    case KSphere: o.C = a; o.Rad = r0; break;
                    case KEll: o.C = a; o.Rad = Mathf.Max(r.x, Mathf.Max(r.y, r.z)); break;
                    case KCap: o.C = (a + b) * 0.5f; o.Rad = (b - a).magnitude * 0.5f + Mathf.Max(r0, r1); break;
                    case KBox: o.C = a; o.Rad = (r + Vector3.one * r0).magnitude; break;
                    default: o.C = a; o.Rad = float.PositiveInfinity; break;
                }
                if (kind == KCap)
                {
                    float mr = Mathf.Max(r0, r1);
                    o.Min = Vector3.Min(a, b) - Vector3.one * mr;
                    o.Max = Vector3.Max(a, b) + Vector3.one * mr;
                }
                else if (kind != KPlane)
                {
                    o.Min = o.C - Vector3.one * o.Rad;
                    o.Max = o.C + Vector3.one * o.Rad;
                }
                _ops.Add(o);
                _arr = null;
            }

            public void Sphere(Vector3 c, float r, Color col, float k) => Push(KSphere, MAdd, c, c, Vector3.zero, r, r, Quaternion.identity, col, k);
            public void Ellipsoid(Vector3 c, Vector3 r, Quaternion rot, Color col, float k) => Push(KEll, MAdd, c, c, r, 0f, 0f, rot, col, k);
            public void Capsule(Vector3 a, Vector3 b, float r0, float r1, Color col, float k) => Push(KCap, MAdd, a, b, Vector3.zero, r0, r1, Quaternion.identity, col, k);
            /// <summary>Rounded box: centre, half-extents, rotation, corner radius.</summary>
            public void Box(Vector3 c, Vector3 half, Quaternion rot, float radius, Color col, float k) =>
                Push(KBox, MAdd, c, c, half - Vector3.one * radius, radius, 0f, rot, col, k);
            public void CutSphere(Vector3 c, float r, float k) => Push(KSphere, MCut, c, c, Vector3.zero, r, r, Quaternion.identity, Color.clear, k);
            public void CutEllipsoid(Vector3 c, Vector3 r, Quaternion rot, float k) => Push(KEll, MCut, c, c, r, 0f, 0f, rot, Color.clear, k);
            public void PaintSphere(Vector3 c, float r, Color col, float feather) => Push(KSphere, MPaint, c, c, Vector3.zero, r, r, Quaternion.identity, col, feather);
            public void PaintEllipsoid(Vector3 c, Vector3 r, Quaternion rot, Color col, float feather) => Push(KEll, MPaint, c, c, r, 0f, 0f, rot, col, feather);
            public void PaintCapsule(Vector3 a, Vector3 b, float r0, float r1, Color col, float feather) =>
                Push(KCap, MPaint, a, b, Vector3.zero, r0, r1, Quaternion.identity, col, feather);
            /// <summary>Keeps only the side of the plane opposite 'outward' (e.g. a flat sole: point at y=0, outward down).</summary>
            public void ClipPlane(Vector3 point, Vector3 outward, float k) => Push(KPlane, MClip, point, outward.normalized, Vector3.zero, 0f, 0f, Quaternion.identity, Color.clear, k);

            private Op[] Arr() => _arr ?? (_arr = _ops.ToArray());

            private static float Dist(ref Op o, Vector3 p)
            {
                switch (o.Kind)
                {
                    case KSphere: return (p - o.A).magnitude - o.R0;
                    case KEll: return CreatureSdEll(o.Inv * (p - o.A), o.R);
                    case KCap: return CreatureSdCap(p, o.A, o.B, o.R0, o.R1);
                    case KBox: return CreatureSdBoxLocal(o.Inv * (p - o.A), o.R, o.R0);
                    default: return Vector3.Dot(p - o.A, o.B);
                }
            }

            public float Eval(Vector3 p)
            {
                var a = Arr();
                float d = 1e4f;
                for (int i = 0; i < a.Length; i++)
                {
                    int mode = a[i].Mode;
                    if (mode == MPaint) continue;
                    if (mode == MClip) { d = CreatureSMax(d, Dist(ref a[i], p), a[i].K); continue; }
                    float lb = (p - a[i].C).magnitude - a[i].Rad; // the primitive is at least this far away
                    if (mode == MAdd)
                    {
                        if (lb - d >= a[i].K + 0.001f) continue;
                        d = CreatureSMin(d, Dist(ref a[i], p), a[i].K);
                    }
                    else
                    {
                        if (lb + d >= a[i].K + 0.001f) continue;
                        d = CreatureSMax(d, -Dist(ref a[i], p), a[i].K);
                    }
                }
                return d;
            }

            public Color ColourAt(Vector3 p, Vector3 n)
            {
                var a = Arr();
                float best = float.MaxValue;
                for (int i = 0; i < a.Length; i++)
                    if (a[i].Mode == MAdd) best = Mathf.Min(best, Dist(ref a[i], p));
                Color sum = new Color(0f, 0f, 0f, 0f);
                float ws = 0f;
                for (int i = 0; i < a.Length; i++)
                {
                    if (a[i].Mode != MAdd) continue;
                    float w = Mathf.Exp(-(Dist(ref a[i], p) - best) / _soft);
                    if (w < 1e-4f) continue;
                    sum += a[i].Col * w;
                    ws += w;
                }
                Color c = ws > 0f ? sum / ws : Color.white;
                for (int i = 0; i < a.Length; i++)
                {
                    if (a[i].Mode != MPaint) continue;
                    float f = Mathf.Max(a[i].K, 1e-4f);
                    float t = 1f - CreatureSmooth(-f, f, Dist(ref a[i], p));
                    if (t > 0f) c = Color.Lerp(c, a[i].Col, t * a[i].Col.a);
                }
                c.a = 1f;
                if (Post != null) c = Post(p, n, c);
                return c;
            }

            public bool Bounds(out Vector3 min, out Vector3 max)
            {
                min = Vector3.one * float.MaxValue;
                max = Vector3.one * float.MinValue;
                bool any = false;
                foreach (var o in _ops)
                {
                    if (o.Mode != MAdd) continue;
                    min = Vector3.Min(min, o.Min);
                    max = Vector3.Max(max, o.Max);
                    any = true;
                }
                return any;
            }

            /// <summary>Polygonises the shape into b (smooth shared vertices, baked colour and soft occlusion).</summary>
            public void Mesh(B b, float cell, float aoDist, float aoStrength, float alpha = 0f)
            {
                if (!Bounds(out var mn, out var mx)) return;
                CreatureNets(b, Eval, ColourAt, mn, mx, cell, aoDist, aoStrength, alpha);
            }

            /// <summary>Like Mesh, but polygonises a custom field (e.g. Eval plus a small displacement) over the shape's bounds.</summary>
            public void MeshWith(B b, System.Func<Vector3, float> field, float cell, float aoDist, float aoStrength, float alpha = 0f)
            {
                if (!Bounds(out var mn, out var mx)) return;
                mn -= Vector3.one * 0.03f;
                mx += Vector3.one * 0.03f;
                CreatureNets(b, field, ColourAt, mn, mx, cell, aoDist, aoStrength, alpha);
            }
        }

        private static readonly int[] CreatureEdges = { 0, 1, 2, 3, 4, 5, 6, 7, 0, 2, 1, 3, 4, 6, 5, 7, 0, 4, 1, 5, 2, 6, 3, 7 };

        private static Vector3 CreatureGrad(System.Func<Vector3, float> f, Vector3 p, float h)
        {
            float dx = f(new Vector3(p.x + h, p.y, p.z)) - f(new Vector3(p.x - h, p.y, p.z));
            float dy = f(new Vector3(p.x, p.y + h, p.z)) - f(new Vector3(p.x, p.y - h, p.z));
            float dz = f(new Vector3(p.x, p.y, p.z + h)) - f(new Vector3(p.x, p.y, p.z - h));
            return new Vector3(dx, dy, dz) / (2f * h);
        }

        /// <summary>
        /// Surface nets: one vertex per grid cell the surface passes through (projected onto the surface),
        /// one quad per grid edge it crosses. Smooth shared normals from the field gradient; vertex colour from
        /// 'colour', darkened in creases (aoDist/aoStrength) and lifted on top-facing parts.
        /// </summary>
        private static void CreatureNets(B b, System.Func<Vector3, float> sdf, System.Func<Vector3, Vector3, Color> colour,
            Vector3 min, Vector3 max, float cell, float aoDist, float aoStrength, float alpha)
        {
            min -= Vector3.one * (cell * 2f);
            max += Vector3.one * (cell * 2f);
            Vector3 size = max - min;
            while ((size.x / cell + 2f) * (size.y / cell + 2f) * (size.z / cell + 2f) > 3.0e6f) cell *= 1.15f;
            int nx = Mathf.CeilToInt(size.x / cell) + 1, ny = Mathf.CeilToInt(size.y / cell) + 1, nz = Mathf.CeilToInt(size.z / cell) + 1;
            var val = new float[nx * ny * nz];
            for (int z = 0; z < nz; z++)
                for (int y = 0; y < ny; y++)
                    for (int x = 0; x < nx; x++)
                    {
                        float s = sdf(new Vector3(min.x + x * cell, min.y + y * cell, min.z + z * cell));
                        if (s > -1e-6f && s < 1e-6f) s = 1e-6f;
                        val[x + nx * (y + ny * z)] = s;
                    }

            int cx = nx - 1, cy = ny - 1, cz = nz - 1;
            var cubeVert = new int[cx * cy * cz];
            var corner = new float[8];
            float h = cell * 0.5f;
            for (int z = 0; z < cz; z++)
                for (int y = 0; y < cy; y++)
                    for (int x = 0; x < cx; x++)
                    {
                        int ci = x + cx * (y + cy * z);
                        cubeVert[ci] = -1;
                        int inside = 0;
                        for (int c = 0; c < 8; c++)
                        {
                            float s = val[(x + (c & 1)) + nx * ((y + ((c >> 1) & 1)) + ny * (z + ((c >> 2) & 1)))];
                            corner[c] = s;
                            if (s < 0f) inside++;
                        }
                        if (inside == 0 || inside == 8) continue;
                        Vector3 sum = Vector3.zero;
                        int cnt = 0;
                        for (int e = 0; e < 12; e++)
                        {
                            int ia = CreatureEdges[e * 2], ib = CreatureEdges[e * 2 + 1];
                            float va = corner[ia], vb = corner[ib];
                            if ((va < 0f) == (vb < 0f)) continue;
                            float t = va / (va - vb);
                            var pa = new Vector3(ia & 1, (ia >> 1) & 1, (ia >> 2) & 1);
                            var pb = new Vector3(ib & 1, (ib >> 1) & 1, (ib >> 2) & 1);
                            sum += pa + (pb - pa) * t;
                            cnt++;
                        }
                        Vector3 p0 = min + (new Vector3(x, y, z) + sum / cnt) * cell;
                        Vector3 p = p0;
                        for (int it = 0; it < 3; it++)
                        {
                            float d = sdf(p);
                            Vector3 g = CreatureGrad(sdf, p, h);
                            float gg = g.sqrMagnitude;
                            if (gg < 1e-10f) break;
                            p -= g * (d / gg);
                        }
                        if ((p - p0).sqrMagnitude > cell * cell) p = p0 + (p - p0).normalized * cell;
                        Vector3 n = CreatureGrad(sdf, p, h);
                        n = n.sqrMagnitude > 1e-12f ? n.normalized : Vector3.up;
                        Color col = colour(p, n);
                        float k = 1f;
                        if (aoStrength > 0f && aoDist > 0f)
                            k = Mathf.Lerp(1f - aoStrength, 1f, Mathf.Clamp01(sdf(p + n * aoDist) / aoDist));
                        k *= Mathf.Lerp(0.9f, 1.04f, n.y * 0.5f + 0.5f);
                        col = new Color(col.r * k, col.g * k, col.b * k, alpha);
                        cubeVert[ci] = b.Add(p, n, col);
                    }

            int C(int x, int y, int z) => cubeVert[x + cx * (y + cy * z)];
            void Quad(int q0, int q1, int q2, int q3)
            {
                if (q0 < 0 || q1 < 0 || q2 < 0 || q3 < 0) return;
                // Split along the shorter diagonal.
                if ((b.V[q0] - b.V[q2]).sqrMagnitude <= (b.V[q1] - b.V[q3]).sqrMagnitude)
                {
                    CreatureTri(b, q0, q1, q2);
                    CreatureTri(b, q0, q2, q3);
                }
                else
                {
                    CreatureTri(b, q1, q2, q3);
                    CreatureTri(b, q1, q3, q0);
                }
            }
            for (int z = 0; z < nz; z++)
                for (int y = 0; y < ny; y++)
                    for (int x = 0; x < nx; x++)
                    {
                        int idx = x + nx * (y + ny * z);
                        bool in0 = val[idx] < 0f;
                        if (x < cx && y > 0 && z > 0 && y < cy && z < cz && in0 != (val[idx + 1] < 0f))
                            Quad(C(x, y - 1, z - 1), C(x, y, z - 1), C(x, y, z), C(x, y - 1, z));
                        if (y < cy && x > 0 && z > 0 && x < cx && z < cz && in0 != (val[idx + nx] < 0f))
                            Quad(C(x - 1, y, z - 1), C(x, y, z - 1), C(x, y, z), C(x - 1, y, z));
                        if (z < cz && x > 0 && y > 0 && x < cx && y < cy && in0 != (val[idx + nx * ny] < 0f))
                            Quad(C(x - 1, y - 1, z), C(x, y - 1, z), C(x, y, z), C(x - 1, y, z));
                    }
        }

        /// <summary>Adds a triangle wound to face along its vertex normals (Unity front faces: Cross(b-a, c-a) points out).</summary>
        private static void CreatureTri(B b, int i0, int i1, int i2)
        {
            if (i0 == i1 || i1 == i2 || i0 == i2) return;
            Vector3 a = b.V[i0];
            Vector3 fn = Vector3.Cross(b.V[i1] - a, b.V[i2] - a);
            if (fn.sqrMagnitude < 1e-14f) return;
            if (Vector3.Dot(fn, b.N[i0] + b.N[i1] + b.N[i2]) < 0f) b.Tri(i0, i2, i1);
            else b.Tri(i0, i1, i2);
        }

        /// <summary>Marches from a point inside the shape along dir to its surface.</summary>
        private static Vector3 CreatureSurface(CreatureShape s, Vector3 from, Vector3 dir, float maxDist = 1.5f)
        {
            dir.Normalize();
            if (s.Eval(from) >= 0f) return from;
            float t = 0f;
            for (int i = 0; i < 600 && t < maxDist; i++)
            {
                float step = Mathf.Max(0.003f, -s.Eval(from + dir * t) * 0.7f);
                float nt = t + step;
                if (s.Eval(from + dir * nt) >= 0f)
                {
                    float lo = t, hi = nt;
                    for (int k = 0; k < 8; k++)
                    {
                        float mid = (lo + hi) * 0.5f;
                        if (s.Eval(from + dir * mid) >= 0f) hi = mid; else lo = mid;
                    }
                    return from + dir * hi;
                }
                t = nt;
            }
            return from + dir * t;
        }

        /// <summary>
        /// A swept tube along pts with an elliptical cross-section (width along widthHint, thick across it),
        /// coloured per ring; vertex alpha runs alpha0 -> alpha1 along it (the flutter weight).
        /// </summary>
        private static void CreatureTube(B b, Vector3[] pts, float[] width, float[] thick, Color[] cols, Vector3 widthHint, int sides,
            float alpha0, float alpha1, bool capStart, bool capEnd)
        {
            int n = pts.Length;
            if (n < 2) return;
            var tan = new Vector3[n];
            for (int i = 0; i < n; i++)
            {
                Vector3 d = pts[Mathf.Min(i + 1, n - 1)] - pts[Mathf.Max(i - 1, 0)];
                tan[i] = d.sqrMagnitude > 1e-12f ? d.normalized : Vector3.up;
            }
            Vector3 side = widthHint - tan[0] * Vector3.Dot(widthHint, tan[0]);
            if (side.sqrMagnitude < 1e-8f) side = Vector3.Cross(tan[0], Mathf.Abs(tan[0].y) < 0.9f ? Vector3.up : Vector3.right);
            side.Normalize();
            int start = b.V.Count;
            for (int i = 0; i < n; i++)
            {
                if (i > 0)
                {
                    side -= tan[i] * Vector3.Dot(side, tan[i]);
                    if (side.sqrMagnitude < 1e-8f) side = Vector3.Cross(tan[i], Mathf.Abs(tan[i].y) < 0.9f ? Vector3.up : Vector3.right);
                    side.Normalize();
                }
                Vector3 up = Vector3.Cross(tan[i], side).normalized;
                float w = Mathf.Max(width[i], 1e-4f), th = Mathf.Max(thick[i], 1e-4f);
                Color c = cols[i];
                c.a = Mathf.Lerp(alpha0, alpha1, i / (float)(n - 1));
                for (int j = 0; j < sides; j++)
                {
                    float ang = j / (float)sides * Mathf.PI * 2f;
                    float cs = Mathf.Cos(ang), sn = Mathf.Sin(ang);
                    Vector3 off = side * (cs * w) + up * (sn * th);
                    Vector3 nrm = (side * (cs / w) + up * (sn / th)).normalized;
                    b.Add(pts[i] + off, nrm, c);
                }
            }
            for (int i = 0; i < n - 1; i++)
                for (int j = 0; j < sides; j++)
                {
                    int a0 = start + i * sides + j, a1 = start + i * sides + (j + 1) % sides;
                    int b0 = a0 + sides, b1 = a1 + sides;
                    CreatureTri(b, a0, a1, b1);
                    CreatureTri(b, a0, b1, b0);
                }
            if (capEnd)
            {
                Color c = cols[n - 1]; c.a = alpha1;
                int ring = start + (n - 1) * sides;
                int tip = b.Add(pts[n - 1] + tan[n - 1] * (Mathf.Min(width[n - 1], thick[n - 1]) * 0.8f), tan[n - 1], c);
                for (int j = 0; j < sides; j++) CreatureTri(b, ring + j, ring + (j + 1) % sides, tip);
            }
            if (capStart)
            {
                Color c = cols[0]; c.a = alpha0;
                int tip = b.Add(pts[0] - tan[0] * (Mathf.Min(width[0], thick[0]) * 0.8f), -tan[0], c);
                for (int j = 0; j < sides; j++) CreatureTri(b, start + j, start + (j + 1) % sides, tip);
            }
        }

        /// <summary>A smooth (UV) ellipsoid, top-to-bottom colour gradient.</summary>
        private static void CreatureBall(B b, Vector3 c, Vector3 r, Quaternion rot, Color top, Color bottom, int seg, int rings, float alpha)
        {
            int start = b.V.Count;
            for (int i = 0; i <= rings; i++)
            {
                float th = i / (float)rings * Mathf.PI;
                float y = Mathf.Cos(th), rr = Mathf.Sin(th);
                for (int j = 0; j < seg; j++)
                {
                    float ph = j / (float)seg * Mathf.PI * 2f;
                    var u = new Vector3(rr * Mathf.Cos(ph), y, rr * Mathf.Sin(ph));
                    Vector3 p = c + rot * Vector3.Scale(u, r);
                    Vector3 n = (rot * new Vector3(u.x / r.x, u.y / r.y, u.z / r.z)).normalized;
                    Color col = Color.Lerp(bottom, top, y * 0.5f + 0.5f);
                    col.a = alpha;
                    b.Add(p, n, col);
                }
            }
            for (int i = 0; i < rings; i++)
                for (int j = 0; j < seg; j++)
                {
                    int a0 = start + i * seg + j, a1 = start + i * seg + (j + 1) % seg;
                    int b0 = a0 + seg, b1 = a1 + seg;
                    CreatureTri(b, a0, a1, b1);
                    CreatureTri(b, a0, b1, b0);
                }
        }
    }
}

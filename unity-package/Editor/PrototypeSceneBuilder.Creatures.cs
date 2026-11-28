using System.Collections.Generic;
using GodsRhythm.Game;
using UnityEditor;
using UnityEngine;
using B = GodsRhythm.EditorTools.ProceduralMeshes.Builder;
using PM = GodsRhythm.EditorTools.ProceduralMeshes;

namespace GodsRhythm.EditorTools
{
    // Stylised enemy models (round 3): the Silent Husk, the Mute Wisp and the Grey Warden, rebuilt as smooth,
    // sculpted cel-shaded creatures. Bodies are modelled as signed-distance fields (smoothly blended spheres,
    // ellipsoids and tapered capsules, with carved sockets and painted colour zones) and polygonised with
    // surface nets, so limbs, necks and heads flow into one another like a subdivided sculpt. Thin parts
    // (coral, feathers, ribbons, spines) are swept tubes. Every colour is vivid on purpose: the runtime draws
    // enemies grey (_Saturation) while silenced and floods the colour back when they are freed.
    //
    // BuildHuskV2 / BuildWispV2 / BuildWardenV2 keep the exact contracts of BuildHusk / BuildWisp / BuildWarden
    // in the main builder (components, fields, child names, colliders, lock-on heights).
    public static partial class PrototypeSceneBuilder
    {
        // =====================================================================
        // Silent Husk
        // =====================================================================

        /// <summary>
        /// A Silent Husk: a hunched, long-armed, sad lost creature with big hollow glowing eyes, a little
        /// mouth, coral spines (its lost song) and a driftwood club. Same contract as BuildHusk.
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

        /// <summary>
        /// The husk's visual parts under its Body: "Torso" (one smooth mesh: body, head, hands, feet, coral),
        /// "EyeL"/"EyeR" sockets with a glowing "Glint" each (the runtime flares these), "Mouth", "Club" and
        /// soft "SongGlow" motes on the coral tips. Shield husks (sea-green, broad, horned) hold the left arm
        /// forward behind where the shield goes (-0.42, 0.82, 0.5).
        /// </summary>
        private static void CreatureHuskVisual(Mats m, Transform body, bool shield)
        {
            var kit = CreatureGetHuskKit(shield);
            MeshObj("Torso", body, kit.Torso, m.Creature, Vector3.zero, Quaternion.identity, Vector3.one, isStatic: false);
            foreach (float sx in new[] { -1f, 1f })
            {
                // Dark eyes set deep in carved sockets (the outer corners droop: sad, not angry)...
                Prim(PrimitiveType.Sphere, sx < 0 ? "EyeL" : "EyeR", body, new Vector3(sx * 0.12f, 1.35f, 0.43f), new Vector3(0.18f, 0.2f, 0.1f), m.Eye)
                    .localRotation = Quaternion.Euler(0f, 0f, -sx * 12f);
                // ...with a big soft glow in each.
                CreatureNoShadow(Prim(PrimitiveType.Sphere, "Glint", body, new Vector3(sx * 0.115f, 1.352f, 0.485f), Vector3.one * 0.072f, m.Glow));
            }
            Prim(PrimitiveType.Sphere, "Mouth", body, new Vector3(0f, 1.18f, 0.49f), new Vector3(0.085f, 0.045f, 0.04f), m.Eye);
            MeshObj("Club", body, kit.Club, m.Creature, kit.Grip, kit.ClubRot, Vector3.one, isStatic: false);
            var glow = CreatureGlowMaterial("CreatureSongGlow", new Color(1f, 0.55f, 0.6f), 0.9f, 0.5f, 3f);
            foreach (var tip in kit.SongTips)
                CreatureNoShadow(Prim(PrimitiveType.Sphere, "SongGlow", body, tip, Vector3.one * 0.075f, glow));
        }

        private sealed class CreatureHuskKit
        {
            public Mesh Torso, Club;
            public Vector3 Grip;
            public Quaternion ClubRot;
            public Vector3[] SongTips;
        }

        private static readonly Dictionary<string, CreatureHuskKit> CreatureHuskKits = new Dictionary<string, CreatureHuskKit>();

        private static CreatureHuskKit CreatureGetHuskKit(bool shield)
        {
            string key = shield ? "HuskV2Shield" : "HuskV2";
            if (CreatureHuskKits.TryGetValue(key, out var cached) && CreatureMeshAlive(cached.Torso) && CreatureMeshAlive(cached.Club))
                return cached;

            Color hide, hideDark, belly, coral, coralTip, spot, cord;
            if (shield)
            {
                hide = new Color(0.30f, 0.74f, 0.62f); hideDark = new Color(0.10f, 0.36f, 0.42f);
                belly = new Color(0.86f, 0.97f, 0.84f); coral = new Color(1f, 0.70f, 0.26f);
                coralTip = new Color(1f, 0.95f, 0.70f); spot = new Color(1f, 0.56f, 0.62f);
                cord = new Color(0.95f, 0.45f, 0.40f);
            }
            else
            {
                hide = new Color(0.62f, 0.46f, 0.92f); hideDark = new Color(0.30f, 0.18f, 0.54f);
                belly = new Color(0.95f, 0.85f, 0.98f); coral = new Color(1f, 0.44f, 0.40f);
                coralTip = new Color(1f, 0.86f, 0.58f); spot = new Color(0.45f, 0.92f, 0.96f);
                cord = new Color(0.30f, 0.78f, 0.74f);
            }
            Color face = Color.Lerp(hide, belly, 0.3f);
            Color limb = Color.Lerp(hide, hideDark, 0.22f);
            Color brow = Color.Lerp(hide, hideDark, 0.45f);
            Color socket = Color.Lerp(hideDark, Color.black, 0.35f);
            Color nail = Color.Lerp(belly, coral, 0.35f);
            float sh = shield ? 1.15f : 1f; // shield husks are broad in the shoulder
            var id = Quaternion.identity;

            // ---------------- Body and head (one smooth sculpt)
            var s = new CreatureShape(0.035f);
            s.Ellipsoid(CV(0f, 0.58f, 0f), CV(0.30f, 0.27f, 0.27f), id, hide, 0f);                         // pelvis
            s.Ellipsoid(CV(0f, 0.74f, 0.07f), CV(0.33f, 0.32f, 0.30f), id, hide, 0.12f);                  // round belly
            s.Ellipsoid(CV(0f, 0.98f, -0.04f), CV(0.36f * sh, 0.30f, 0.31f), Quaternion.Euler(25f, 0f, 0f), hide, 0.14f); // hunched chest
            s.Sphere(CV(0f, 1.1f, -0.2f), 0.22f, Color.Lerp(hide, hideDark, 0.3f), 0.12f);                 // hump
            s.Capsule(CV(0f, 1.06f, 0.02f), CV(0f, 1.2f, 0.16f), 0.17f, 0.16f, hide, 0.1f);               // neck, thrust forward
            s.Ellipsoid(CV(0f, 1.31f, 0.24f), CV(0.29f, 0.26f, 0.27f), id, hide, 0.08f);                   // big round head
            s.Ellipsoid(CV(0f, 1.2f, 0.36f), CV(0.2f, 0.12f, 0.15f), id, face, 0.08f);                     // soft muzzle
            foreach (float sx in new[] { -1f, 1f })
            {
                s.Sphere(CV(sx * 0.15f, 1.24f, 0.37f), 0.09f, face, 0.06f);                                  // cheeks
                s.Capsule(CV(sx * 0.22f, 1.4f, 0.38f), CV(sx * 0.05f, 1.46f, 0.46f), 0.045f, 0.04f, brow, 0.05f); // sad brows (inner ends up)
                s.Ellipsoid(CV(sx * 0.27f, 1.37f, 0.17f), CV(0.04f, 0.11f, 0.08f), Quaternion.Euler(0f, sx * 20f, sx * -40f),
                    Color.Lerp(hide, coral, 0.35f), 0.04f);                                                   // little ear fins
            }
            // Carved eye sockets and a small mouth.
            foreach (float sx in new[] { -1f, 1f })
                s.CutEllipsoid(CV(sx * 0.12f, 1.35f, 0.52f), CV(0.09f, 0.1f, 0.07f), Quaternion.Euler(0f, 0f, -sx * 12f), 0.03f);
            s.CutEllipsoid(CV(0f, 1.18f, 0.525f), CV(0.045f, 0.025f, 0.035f), id, 0.015f);

            // Long arms: the right one hangs with the club, the left hangs (or braces the shield).
            Vector3 elbowR = CV(0.5f, 0.74f, 0.1f), wristR = CV(0.555f, 0.43f, 0.18f);
            Vector3 elbowL, wristL, alongL;
            if (shield) { elbowL = CV(-0.56f, 0.86f, 0.1f); wristL = CV(-0.6f, 0.82f, 0.34f); alongL = CV(0.9f, -0.05f, 0.25f); }
            else { elbowL = CV(-0.5f, 0.74f, 0.1f); wristL = CV(-0.555f, 0.43f, 0.18f); alongL = wristL - elbowL; }
            void Arm(float side, Vector3 elbow, Vector3 wrist)
            {
                s.Sphere(CV(side * 0.33f * sh, 1.05f, 0f), 0.14f * sh, hide, 0.08f);
                s.Capsule(CV(side * 0.36f * sh, 1.03f, 0.02f), elbow, 0.1f, 0.08f, hide, 0.06f);
                s.Sphere(elbow, 0.082f, limb, 0.04f);
                s.Capsule(elbow, wrist, 0.08f, 0.085f, limb, 0.04f);
            }
            Arm(-1f, elbowL, wristL);
            Arm(1f, elbowR, wristR);
            // Short stubby legs.
            foreach (float sx in new[] { -1f, 1f })
            {
                s.Capsule(CV(sx * 0.15f, 0.5f, 0f), CV(sx * 0.2f, 0.28f, 0.06f), 0.13f, 0.1f, hide, 0.08f);
                s.Capsule(CV(sx * 0.2f, 0.28f, 0.06f), CV(sx * 0.21f, 0.13f, 0.04f), 0.095f, 0.08f, limb, 0.05f);
            }

            // Colour zones: pale belly and face, darker socket rims, a hint of blush, glowing spots on the back.
            s.PaintEllipsoid(CV(0f, 0.72f, 0.32f), CV(0.24f, 0.3f, 0.14f), id, belly, 0.03f);
            s.PaintEllipsoid(CV(0f, 1.25f, 0.5f), CV(0.22f, 0.17f, 0.1f), id, face, 0.04f);
            foreach (float sx in new[] { -1f, 1f })
            {
                s.PaintEllipsoid(CV(sx * 0.12f, 1.35f, 0.5f), CV(0.115f, 0.125f, 0.07f), Quaternion.Euler(0f, 0f, -sx * 12f), socket, 0.012f);
                s.PaintSphere(CV(sx * 0.17f, 1.23f, 0.43f), 0.06f, Color.Lerp(face, coral, 0.4f), 0.03f);
            }
            s.PaintEllipsoid(CV(0f, 1.18f, 0.51f), CV(0.06f, 0.04f, 0.04f), id, socket, 0.008f);
            float[] spots = { 0.16f, 1.02f, -0.12f, 0.9f, 0.2f, 0.8f, -0.2f, 1.12f, 0.04f, 0.66f, -0.06f, 1.22f, 0.26f, 1.0f };
            for (int i = 0; i < spots.Length; i += 2)
                s.PaintCapsule(CV(spots[i] * 0.3f, spots[i + 1], -0.05f), CV(spots[i] * 1.8f, spots[i + 1] + 0.05f, -0.9f), 0.034f, 0.034f, spot, 0.008f);

            var b = new B();
            s.Mesh(b, 0.022f, 0.05f, 0.35f);

            // ---------------- Real hands and feet (finer detail, same skin)
            var hs = new CreatureShape(0.02f);
            Vector3 grip = CreatureHand(hs, wristR, wristR - elbowR, 1f, 1f, limb, nail, true);
            CreatureHand(hs, wristL, alongL, -1f, 1f, limb, nail, false);
            hs.Mesh(b, 0.0105f, 0.02f, 0.35f);
            var fs = new CreatureShape(0.02f);
            foreach (float sx in new[] { -1f, 1f }) CreatureFoot(fs, CV(sx * 0.21f, 0.16f, 0.04f), 1f, limb, nail);
            fs.ClipPlane(CV(0f, 0.004f, 0f), Vector3.down, 0.01f);
            fs.Mesh(b, 0.011f, 0.02f, 0.3f);

            // ---------------- Coral spines: its lost song, branching down the back
            var tips = new List<Vector3>();
            for (int i = 0; i < 6; i++)
            {
                float t = i / 5f;
                float x = (i % 2 == 0 ? 0.06f : -0.06f) * (1f - t * 0.3f);
                Vector3 origin = CV(x * 0.5f, Mathf.Lerp(1.36f, 0.7f, t), t < 0.1f ? 0.16f : -0.02f);
                Vector3 dir = CV(x * 2.5f, Mathf.Lerp(0.95f, 0.05f, t), -1f);
                Vector3 tip = CreatureCoral(b, s, origin, dir, Mathf.Lerp(0.3f, 0.16f, t), Mathf.Lerp(0.05f, 0.035f, t), coral, coralTip, i * 1.7f);
                if (i < 3) tips.Add(tip);
            }
            CreatureCoral(b, s, CV(-0.3f, 1.04f, 0f), CV(-0.45f, 1f, -0.3f), 0.15f, 0.032f, coral, coralTip, 9f);
            CreatureCoral(b, s, CV(0.51f, 0.62f, 0.13f), CV(1f, 0.25f, -0.45f), 0.11f, 0.026f, coral, coralTip, 4f);
            if (shield)
            {
                // Two swept horns: a readable silhouette difference from the plain husk.
                foreach (float sx in new[] { -1f, 1f })
                {
                    var hp = new[] { CV(sx * 0.13f, 1.49f, 0.2f), CV(sx * 0.21f, 1.6f, 0.16f), CV(sx * 0.29f, 1.68f, 0.07f), CV(sx * 0.33f, 1.71f, -0.04f) };
                    var hr = new[] { 0.055f, 0.045f, 0.03f, 0.012f };
                    var hc = new[] { hideDark, Color.Lerp(hideDark, coral, 0.4f), coral, coralTip };
                    CreatureTube(b, hp, hr, hr, hc, Vector3.forward, 8, 0f, 0f, false, true);
                }
            }

            var kit = new CreatureHuskKit
            {
                Torso = SaveMesh(b.ToMesh(key), key),
                Club = SaveMesh(CreatureClub(cord).ToMesh(key + "Club"), key + "Club"),
                Grip = grip,
                ClubRot = Quaternion.FromToRotation(Vector3.up, CV(0.12f, -0.22f, 0.97f).normalized),
                SongTips = tips.ToArray(),
            };
            CreatureHuskKits[key] = kit;
            return kit;
        }

        /// <summary>A knotted, barnacled driftwood club along +Y (grip at the origin), cord-wrapped at the grip.</summary>
        private static B CreatureClub(Color cord)
        {
            var wood = new Color(0.68f, 0.52f, 0.37f); var woodDark = new Color(0.44f, 0.31f, 0.22f);
            var bleached = new Color(0.88f, 0.82f, 0.70f); var barnacle = new Color(0.94f, 0.91f, 0.85f);
            var cs = new CreatureShape(0.03f);
            Vector3[] path = { CV(0f, -0.1f, 0f), CV(0.01f, 0.15f, 0f), CV(0.025f, 0.4f, 0.015f), CV(0f, 0.62f, 0.035f), CV(-0.02f, 0.8f, 0.03f), CV(0f, 0.9f, 0f) };
            float[] rad = { 0.045f, 0.042f, 0.055f, 0.08f, 0.1f, 0.085f };
            for (int i = 0; i < path.Length - 1; i++)
                cs.Capsule(path[i], path[i + 1], rad[i], rad[i + 1], Color.Lerp(woodDark, wood, i / 4f), 0.03f);
            cs.Sphere(CV(0.07f, 0.76f, 0.03f), 0.06f, wood, 0.04f);
            cs.Sphere(CV(-0.06f, 0.84f, -0.04f), 0.055f, wood, 0.04f);
            cs.Sphere(CV(0.02f, 0.93f, 0.05f), 0.065f, wood, 0.04f);
            cs.Sphere(CV(-0.01f, 0.68f, -0.07f), 0.05f, wood, 0.04f);
            cs.Sphere(CV(0.05f, 0.5f, -0.03f), 0.035f, woodDark, 0.03f);
            // Barnacles: little cones with open tops.
            Vector3[] bDirs = { CV(1f, 0.2f, 0.3f), CV(-0.6f, 0.4f, 0.8f), CV(-0.2f, 0.1f, -1f), CV(0.5f, 0.6f, -0.5f) };
            for (int i = 0; i < bDirs.Length; i++)
            {
                Vector3 c = CV(0f, 0.78f + i * 0.035f, 0f);
                Vector3 hit = CreatureSurface(cs, c, bDirs[i]);
                Vector3 d = bDirs[i].normalized;
                cs.Sphere(hit + d * 0.005f, 0.028f, barnacle, 0.012f);
                cs.CutSphere(hit + d * 0.03f, 0.014f, 0.006f);
            }
            cs.Post = (p, n, c) =>
            {
                float grain = CreatureNoise(new Vector3(p.x * 30f, p.y * 4f, p.z * 30f), 3f);
                c *= 0.88f + 0.2f * grain;
                c = Color.Lerp(c, bleached, Mathf.Clamp01((p.y - 0.6f) * 1.5f) * Mathf.Clamp01(n.y + 0.3f) * 0.45f);
                // Cord lashing round the grip.
                if (p.y > 0.06f && p.y < 0.26f && Mathf.Repeat(p.y * 45f + Mathf.Atan2(p.z, p.x) * 0.32f, 1f) < 0.62f) c = cord;
                return c;
            };
            var b = new B();
            cs.Mesh(b, 0.013f, 0.04f, 0.3f);
            return b;
        }

        // =====================================================================
        // Mute Wisp
        // =====================================================================

        private static readonly Vector3 CreatureWispHead = new Vector3(0f, 0.17f, 0.11f);
        private const float CreatureWispHeadR = 0.245f;
        private static Vector3 CreatureWispEyeDir(float sx) => new Vector3(sx * 0.5f, 0.18f, 0.85f).normalized;

        /// <summary>
        /// A Mute Wisp: a floating songbird spirit with a round body, flapping feather-tuft wings, a fan of
        /// ribbon streamers for a tail ("Tail", swayed by the runtime), big eyes and a small round "O" of a
        /// beak that makes no sound. Same contract as BuildWisp. The root floats at hover height.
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

            var kit = CreatureGetWispKit();
            var flutter = CreatureFlutterMaterial();
            MeshObj("Head", body, kit.Body, m.Creature, Vector3.zero, Quaternion.identity, Vector3.one, isStatic: false);

            // Big glossy eyes (with sparkling catch-lights) and the dark hollow of the "O" beak.
            foreach (float sx in new[] { -1f, 1f })
            {
                Vector3 dir = CreatureWispEyeDir(sx);
                Vector3 pt = CreatureWispHead + dir * CreatureWispHeadR;
                var eye = Prim(PrimitiveType.Sphere, sx < 0 ? "EyeL" : "EyeR", body, pt - dir * 0.022f, CV(0.125f, 0.145f, 0.07f), m.Eye);
                eye.localRotation = Quaternion.LookRotation(dir);
                Vector3 outer = Vector3.Cross(Vector3.up, dir).normalized * -sx; // towards the outer corner
                CreatureNoShadow(Prim(PrimitiveType.Sphere, "Glint", body, pt + dir * 0.008f + Vector3.up * 0.03f + outer * 0.012f, Vector3.one * 0.04f, m.Glow));
                CreatureNoShadow(Prim(PrimitiveType.Sphere, "Glint", body, pt + dir * 0.006f - Vector3.up * 0.028f - outer * 0.016f, Vector3.one * 0.018f, m.Glow));
            }
            Prim(PrimitiveType.Sphere, "Mouth", body, CV(0f, 0.1f, 0.442f), Vector3.one * 0.05f, m.Eye);

            // Feather-tuft wings, pivoting at the shoulders.
            var wingL = MeshObj("WingL", body, kit.WingL, flutter, CV(-0.25f, 0f, -0.05f), Quaternion.Euler(0f, 0f, -14f), Vector3.one, isStatic: false);
            var wingR = MeshObj("WingR", body, kit.WingR, flutter, CV(0.25f, 0f, -0.05f), Quaternion.Euler(0f, 0f, 14f), Vector3.one, isStatic: false);

            // The ribbon tail (MuteWisp sways body.Find("Tail")).
            var tailT = new GameObject("Tail").transform;
            tailT.SetParent(body, false);
            tailT.localPosition = CV(0f, -0.1f, -0.28f);
            MeshObj("TailMesh", tailT, kit.Tail, flutter, Vector3.zero, Quaternion.identity, Vector3.one, isStatic: false);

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

        private sealed class CreatureWispKit { public Mesh Body, WingL, WingR, Tail; }
        private static CreatureWispKit _creatureWisp;

        private static CreatureWispKit CreatureGetWispKit()
        {
            var k = _creatureWisp;
            if (k != null && CreatureMeshAlive(k.Body) && CreatureMeshAlive(k.WingL) && CreatureMeshAlive(k.WingR) && CreatureMeshAlive(k.Tail)) return k;

            var plume = new Color(0.30f, 0.64f, 0.98f); var back = new Color(0.22f, 0.34f, 0.84f); var crown = new Color(0.62f, 0.36f, 0.96f);
            var chest = new Color(1f, 0.88f, 0.70f); var blush = new Color(1f, 0.52f, 0.62f); var beak = new Color(1f, 0.76f, 0.28f);
            var ring = new Color(0.96f, 0.97f, 1f);
            var crestA = new Color(0.98f, 0.40f, 0.70f); var crestB = new Color(1f, 0.86f, 0.42f);

            var s = new CreatureShape(0.02f);
            s.Ellipsoid(CV(0f, -0.04f, -0.05f), CV(0.29f, 0.28f, 0.32f), Quaternion.Euler(-12f, 0f, 0f), plume, 0f); // round body
            s.Sphere(CreatureWispHead, CreatureWispHeadR, plume, 0.12f);                                              // big head
            s.Ellipsoid(CV(0f, -0.03f, 0.13f), CV(0.21f, 0.23f, 0.17f), Quaternion.identity, chest, 0.08f);          // puffed chest
            for (int i = 0; i < 7; i++)
            {
                // A fluffy hem under the body, like down feathers.
                float a = i / 7f * Mathf.PI * 2f;
                s.Sphere(CV(Mathf.Cos(a) * 0.14f, -0.27f - 0.02f * (i % 2), Mathf.Sin(a) * 0.13f - 0.05f), 0.07f, Color.Lerp(chest, plume, 0.35f), 0.05f);
            }
            foreach (float sx in new[] { -1f, 1f })
            {
                s.Sphere(CV(sx * 0.15f, 0.07f, 0.23f), 0.075f, plume, 0.05f); // cheek fluff
                s.Sphere(CV(sx * 0.08f, -0.31f, 0.1f), 0.032f, beak, 0.015f); // little tucked feet
            }
            // The small round beak, open in a soundless "O".
            s.Capsule(CV(0f, 0.11f, 0.3f), CV(0f, 0.1f, 0.42f), 0.06f, 0.045f, beak, 0.025f);
            s.CutSphere(CV(0f, 0.1f, 0.47f), 0.032f, 0.01f);
            // Soft drooping eyelids: melancholy, not menace.
            foreach (float sx in new[] { -1f, 1f })
            {
                Vector3 dir = CreatureWispEyeDir(sx);
                Vector3 pt = CreatureWispHead + dir * CreatureWispHeadR;
                s.Ellipsoid(pt + Vector3.up * 0.062f - dir * 0.004f, CV(0.074f, 0.026f, 0.05f),
                    Quaternion.LookRotation(dir) * Quaternion.Euler(0f, 0f, -sx * 16f), back, 0.018f);
            }
            s.PaintEllipsoid(CV(0f, 0.12f, -0.3f), CV(0.4f, 0.42f, 0.3f), Quaternion.identity, back, 0.08f); // deeper blue back
            s.PaintSphere(CV(0f, 0.45f, 0.06f), 0.17f, crown, 0.03f);                                         // violet crown
            foreach (float sx in new[] { -1f, 1f })
            {
                s.PaintSphere(CreatureWispHead + CreatureWispEyeDir(sx) * CreatureWispHeadR, 0.088f, ring, 0.006f); // pale eye rings
                s.PaintCapsule(CV(sx * 0.05f, 0.06f, 0.1f), CV(sx * 0.32f, 0.04f, 0.42f), 0.045f, 0.045f, blush, 0.02f);
            }
            var bb = new B();
            s.Mesh(bb, 0.014f, 0.03f, 0.3f);
            // A crest of three plumes.
            for (int i = -1; i <= 1; i++)
            {
                float xo = i * 0.05f, len = i == 0 ? 1f : 0.8f;
                const int n = 8;
                var pts = new Vector3[n]; var w = new float[n]; var th = new float[n]; var cols = new Color[n];
                for (int k2 = 0; k2 < n; k2++)
                {
                    float t = k2 / (n - 1f);
                    pts[k2] = CV(xo + xo * 0.9f * t, 0.37f + (0.2f * t - 0.05f * t * t) * len, 0.07f - 0.22f * t * t * len);
                    w[k2] = 0.032f * Mathf.Sin(Mathf.Lerp(0.5f, 2.9f, t)) * len + 0.004f;
                    th[k2] = Mathf.Max(0.006f, w[k2] * 0.4f);
                    cols[k2] = Color.Lerp(crestA, crestB, t);
                }
                CreatureTube(bb, pts, w, th, cols, Vector3.right, 8, 0f, 0f, false, true);
            }

            k = new CreatureWispKit
            {
                Body = SaveMesh(bb.ToMesh("WispV2Body"), "WispV2Body"),
                WingL = SaveMesh(CreatureWispWing(-1f, plume, back).ToMesh("WispV2WingL"), "WispV2WingL"),
                WingR = SaveMesh(CreatureWispWing(1f, plume, back).ToMesh("WispV2WingR"), "WispV2WingR"),
                Tail = SaveMesh(CreatureWispTail(back, crown).ToMesh("WispV2Tail"), "WispV2Tail"),
            };
            _creatureWisp = k;
            return k;
        }

        /// <summary>One feather-tuft wing in its own space (pivot at the shoulder, spreading out along sx).</summary>
        private static B CreatureWispWing(float sx, Color plume, Color back)
        {
            var wingRoot = new Color(0.38f, 0.80f, 0.98f); var wingTip = new Color(0.54f, 0.36f, 0.94f);
            var b = new B();
            for (int i = 0; i < 5; i++)
            {
                float a = Mathf.Lerp(12f, 78f, i / 4f) * Mathf.Deg2Rad;
                Vector3 dir = new Vector3(sx * Mathf.Cos(a), -0.15f, -Mathf.Sin(a)).normalized;
                float len = 0.24f + 0.07f * Mathf.Sin(i / 4f * Mathf.PI);
                Vector3 root = CV(sx * 0.07f, 0f, -0.02f - i * 0.012f);
                Vector3 wd = Vector3.Cross(Vector3.up, dir).normalized;
                const int n = 8;
                var pts = new Vector3[n]; var w = new float[n]; var th = new float[n]; var cols = new Color[n];
                for (int k = 0; k < n; k++)
                {
                    float t = k / (n - 1f);
                    pts[k] = root + dir * (len * t) + Vector3.down * (0.035f * t * t);
                    w[k] = 0.05f * Mathf.Sin(Mathf.Lerp(0.35f, 3.0f, t)) + 0.003f;
                    th[k] = Mathf.Max(0.008f, w[k] * 0.28f);
                    cols[k] = Color.Lerp(wingRoot, wingTip, t * t) * (i % 2 == 0 ? 1f : 0.93f);
                }
                CreatureTube(b, pts, w, th, cols, wd, 8, 0f, 0.7f, true, true);
            }
            // Downy coverts over the feather roots.
            CreatureBall(b, CV(sx * 0.06f, 0.01f, -0.01f), CV(0.09f, 0.05f, 0.1f), Quaternion.Euler(0f, sx * -25f, sx * -10f), plume, back, 12, 8, 0.05f);
            for (int i = 0; i < 3; i++)
                CreatureBall(b, CV(sx * (0.1f + i * 0.035f), 0.025f, -0.03f - i * 0.02f), CV(0.05f, 0.022f, 0.04f),
                    Quaternion.Euler(0f, sx * (-20f - i * 15f), 0f), plume, Color.Lerp(plume, wingRoot, 0.5f), 8, 5, 0.15f);
            return b;
        }

        /// <summary>The wisp's tail: a short feather fan and five long ribbon streamers in the Helix colours.</summary>
        private static B CreatureWispTail(Color back, Color crown)
        {
            Color[] pal =
            {
                new Color(0.98f, 0.42f, 0.42f), new Color(1f, 0.80f, 0.30f), new Color(0.22f, 0.80f, 0.68f),
                new Color(0.32f, 0.52f, 0.98f), new Color(0.72f, 0.42f, 0.96f),
            };
            var b = new B();
            for (int i = -1; i <= 1; i++)
            {
                Vector3 dir = new Vector3(i * 0.45f, -0.25f, -1f).normalized;
                Vector3 wd = Vector3.Cross(Vector3.up, dir).normalized;
                const int n = 6;
                var pts = new Vector3[n]; var w = new float[n]; var th = new float[n]; var cols = new Color[n];
                for (int k = 0; k < n; k++)
                {
                    float t = k / (n - 1f);
                    pts[k] = CV(i * 0.03f, 0f, 0f) + dir * (0.24f * t);
                    w[k] = 0.05f * Mathf.Sin(Mathf.Lerp(0.5f, 2.9f, t)) + 0.004f;
                    th[k] = Mathf.Max(0.008f, w[k] * 0.3f);
                    cols[k] = Color.Lerp(back, crown, t);
                }
                CreatureTube(b, pts, w, th, cols, wd, 8, 0.1f, 0.4f, true, true);
            }
            for (int i = 0; i < 5; i++)
            {
                float a = Mathf.Lerp(-38f, 38f, i / 4f) * Mathf.Deg2Rad;
                Vector3 dir = new Vector3(Mathf.Sin(a) * 0.6f, -0.55f, -Mathf.Cos(a)).normalized;
                Vector3 side = Vector3.Cross(Vector3.up, dir).normalized;
                Vector3 up2 = Vector3.Cross(dir, side).normalized;
                float len = 0.72f + 0.18f * (1f - Mathf.Abs(i - 2) / 2f);
                const int n = 14;
                var pts = new Vector3[n]; var w = new float[n]; var th = new float[n]; var cols = new Color[n];
                for (int k = 0; k < n; k++)
                {
                    float t = k / (n - 1f);
                    pts[k] = CV(0f, -0.02f, 0f) + dir * (len * t) + side * (Mathf.Sin(t * 7f + i * 1.3f) * 0.05f * t) + up2 * (Mathf.Sin(t * 5f + i) * 0.035f * t);
                    w[k] = 0.038f * (0.6f + 0.4f * Mathf.Sin(t * Mathf.PI)) * (t > 0.88f ? Mathf.Max(0.1f, (1f - t) / 0.12f) : 1f);
                    th[k] = 0.008f;
                    cols[k] = Color.Lerp(pal[i], Color.Lerp(pal[i], Color.white, 0.55f), t * t);
                }
                CreatureTube(b, pts, w, th, cols, side, 6, 0.05f, 1f, true, true);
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
        /// The Grey Warden: a big guardian (twice Asa's height) in stone armour shaped to its body - helm with
        /// an eye slit and horns, pauldrons, chest and back plates, bracers - as separate "Plate ..." objects
        /// that fly off in phase 2, with ember-glowing cracks and spines and a heavy stone maul. Same contract
        /// as BuildWarden.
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
            var model = new GameObject("Model").transform;
            model.SetParent(body, false);
            model.localScale = Vector3.one * 2.4f;

            var hide = new Color(0.40f, 0.46f, 0.86f); var hideDark = new Color(0.16f, 0.18f, 0.42f);
            var belly = new Color(0.80f, 0.84f, 0.98f); var ember = new Color(1f, 0.50f, 0.16f); var emberHot = new Color(1f, 0.86f, 0.45f);
            var limb = Color.Lerp(hide, hideDark, 0.25f); var bone = new Color(0.96f, 0.91f, 0.78f);
            var stoneL = new Color(0.80f, 0.76f, 0.70f); var stoneD = new Color(0.46f, 0.44f, 0.50f);
            var moss = new Color(0.34f, 0.64f, 0.46f); var bronze = new Color(0.88f, 0.62f, 0.30f);
            var id = Quaternion.identity;

            // ---------------- The body (model space; the model is scaled 2.4x)
            var s = new CreatureShape(0.04f);
            s.Ellipsoid(CV(0f, 0.6f, 0f), CV(0.36f, 0.28f, 0.3f), id, hide, 0f);
            s.Ellipsoid(CV(0f, 0.92f, 0f), CV(0.48f, 0.42f, 0.38f), Quaternion.Euler(18f, 0f, 0f), hide, 0.14f);
            s.Ellipsoid(CV(0f, 1.13f, -0.1f), CV(0.58f, 0.27f, 0.33f), Quaternion.Euler(10f, 0f, 0f), Color.Lerp(hide, hideDark, 0.2f), 0.14f);
            s.Capsule(CV(0f, 1.1f, 0.06f), CV(0f, 1.27f, 0.2f), 0.2f, 0.18f, hide, 0.1f);
            s.Ellipsoid(CV(0f, 1.36f, 0.26f), CV(0.22f, 0.21f, 0.22f), id, hide, 0.08f);
            s.Ellipsoid(CV(0f, 1.26f, 0.34f), CV(0.19f, 0.1f, 0.15f), id, Color.Lerp(hide, belly, 0.25f), 0.06f); // heavy jaw
            Vector3 elbowR = CV(0.7f, 0.78f, 0.08f), wristR = CV(0.76f, 0.46f, 0.18f);
            foreach (float sx in new[] { -1f, 1f })
            {
                s.Sphere(CV(sx * 0.52f, 1.12f, 0f), 0.22f, hide, 0.1f);
                s.Capsule(CV(sx * 0.56f, 1.1f, 0.02f), CV(sx * 0.7f, 0.78f, 0.08f), 0.16f, 0.13f, hide, 0.08f);
                s.Sphere(CV(sx * 0.7f, 0.78f, 0.08f), 0.13f, limb, 0.05f);
                s.Capsule(CV(sx * 0.7f, 0.78f, 0.08f), CV(sx * 0.76f, 0.46f, 0.18f), 0.14f, 0.15f, limb, 0.06f);
                s.Capsule(CV(sx * 0.22f, 0.56f, 0f), CV(sx * 0.28f, 0.3f, 0.08f), 0.17f, 0.14f, hide, 0.1f);
                s.Capsule(CV(sx * 0.28f, 0.3f, 0.08f), CV(sx * 0.29f, 0.14f, 0.05f), 0.13f, 0.11f, limb, 0.06f);
            }
            s.PaintEllipsoid(CV(0f, 0.66f, 0.3f), CV(0.3f, 0.24f, 0.16f), id, belly, 0.03f);
            s.PaintEllipsoid(CV(0f, 1.24f, 0.45f), CV(0.16f, 0.08f, 0.08f), id, Color.Lerp(hide, belly, 0.5f), 0.02f);

            // Ember cracks: painted into the hide, with glowing seams (one additive "Embers" mesh).
            var eb = new B();
            var none = Matrix4x4.identity;
            foreach (float sx in new[] { -1f, 1f })
            {
                CreatureCrack(s, eb, none, CV(sx * 0.6f, 1.02f, 0.04f), CV(sx * 0.69f, 0.82f, 0.08f), CV(sx, 0f, 0.35f), 4, 0.025f, ember, 0.016f);
                CreatureCrack(s, eb, none, CV(sx * 0.23f, 0.52f, 0.02f), CV(sx * 0.28f, 0.32f, 0.09f), CV(sx * 0.6f, 0f, 1f), 4, 0.025f, ember, 0.016f);
                CreatureCrack(s, eb, none, CV(sx * 0.3f, 0.68f, -0.05f), CV(sx * 0.28f, 0.5f, -0.12f), CV(sx, 0f, -0.4f), 3, 0.02f, ember, 0.015f);
                CreatureCrack(s, eb, none, CV(sx * 0.05f, 1.25f, -0.2f), CV(sx * 0.05f, 0.7f, -0.2f), CV(0f, 0.2f, -1f), 6, 0.015f, ember, 0.014f);
            }

            var tb = new B();
            s.Mesh(tb, 0.024f, 0.06f, 0.35f);
            // Huge hands (the right one gripping the maul) and three-toed feet.
            var hs = new CreatureShape(0.02f);
            Vector3 grip = CreatureHand(hs, wristR, wristR - elbowR, 1f, 1.65f, limb, bone, true);
            Vector3 wristL = CV(-wristR.x, wristR.y, wristR.z), elbowL = CV(-elbowR.x, elbowR.y, elbowR.z);
            CreatureHand(hs, wristL, wristL - elbowL, -1f, 1.65f, limb, bone, false);
            hs.Mesh(tb, 0.013f, 0.03f, 0.35f);
            var fs = new CreatureShape(0.02f);
            foreach (float sx in new[] { -1f, 1f }) CreatureFoot(fs, CV(sx * 0.29f, 0.14f, 0.05f), 1.7f, limb, bone);
            fs.ClipPlane(CV(0f, 0.004f, 0f), Vector3.down, 0.01f);
            fs.Mesh(tb, 0.014f, 0.03f, 0.3f);
            // Ember spines rising through a channel between the back plates, glowing at the tips.
            for (int i = 0; i < 7; i++)
            {
                float t = i / 6f;
                Vector3 origin = CV(0f, Mathf.Lerp(1.32f, 0.66f, t), Mathf.Lerp(0.05f, -0.05f, t));
                Vector3 dir = CV(0f, Mathf.Lerp(0.75f, -0.1f, t), -1f).normalized;
                Vector3 hit = CreatureSurface(s, origin, dir);
                float len = Mathf.Lerp(0.36f, 0.2f, t) * (i == 1 || i == 2 ? 1.15f : 1f);
                Vector3 up2 = (dir + Vector3.up * 0.7f).normalized;
                const int n = 6;
                var pts = new Vector3[n]; var w = new float[n]; var th = new float[n]; var cols = new Color[n];
                for (int k = 0; k < n; k++)
                {
                    float u = k / (n - 1f);
                    pts[k] = hit - dir * 0.05f + dir * (len * u) + up2 * (len * 0.3f * u * u);
                    th[k] = Mathf.Lerp(0.075f, 0.006f, u);
                    w[k] = th[k] * 0.55f;
                    cols[k] = u < 0.35f ? Color.Lerp(hideDark, ember, u / 0.35f) : Color.Lerp(ember, emberHot, (u - 0.35f) / 0.65f);
                }
                CreatureTube(tb, pts, w, th, cols, Vector3.right, 8, 0f, 0f, false, true);
                CreatureBall(eb, Vector3.Lerp(pts[3], pts[5], 0.4f), CV(0.045f, 0.045f, len * 0.32f), Quaternion.LookRotation((pts[5] - pts[2]).normalized),
                    Color.white, Color.white, 8, 5, 0f);
            }
            // Ivory tusks jutting from under the helm.
            foreach (float sx in new[] { -1f, 1f })
            {
                var tp = new[] { CV(sx * 0.11f, 1.22f, 0.43f), CV(sx * 0.14f, 1.24f, 0.52f), CV(sx * 0.16f, 1.29f, 0.56f) };
                var tr = new[] { 0.032f, 0.022f, 0.006f };
                CreatureTube(tb, tp, tr, tr, new[] { bone, bone, Color.Lerp(bone, Color.white, 0.5f) }, Vector3.right, 8, 0f, 0f, false, true);
            }
            MeshObj("Torso", model, SaveMesh(tb.ToMesh("WardenV2"), "WardenV2"), m.Creature, Vector3.zero, Quaternion.identity, Vector3.one, isStatic: false);

            // Eyes deep under the helm, glowering through its slit.
            foreach (float sx in new[] { -1f, 1f })
            {
                Prim(PrimitiveType.Sphere, sx < 0 ? "EyeL" : "EyeR", model, CV(sx * 0.09f, 1.37f, 0.445f), CV(0.12f, 0.065f, 0.05f), m.Eye)
                    .localRotation = Quaternion.Euler(0f, 0f, sx * 14f);
                CreatureNoShadow(Prim(PrimitiveType.Sphere, "Glint", model, CV(sx * 0.088f, 1.37f, 0.468f), Vector3.one * 0.05f, m.Glow));
            }

            // ---------------- Armour plates: shells offset from the body surface, cut to shape
            var plates = new List<Transform>();
            float Shell(Vector3 q, float gap, float thick) => Mathf.Abs(s.Eval(q) - gap - thick * 0.5f) - thick * 0.5f;
            Color Stone(Vector3 q, Vector3 nrm, float seed)
            {
                float g = CreatureNoise(q * 6f, seed) * 0.6f + CreatureNoise(q * 17f, seed + 4f) * 0.3f;
                Color c = Color.Lerp(stoneD, stoneL, Mathf.Clamp01(0.6f + g));
                float mossT = Mathf.Clamp01((nrm.y - 0.4f) * 3f) * Mathf.Clamp01(CreatureNoise(q * 4f, seed + 9f) * 2.5f + 0.35f);
                return Color.Lerp(c, moss, mossT * 0.8f);
            }

            // Helm: a domed cap with cheek guards, a horizontal eye slit, a crest ridge, a brow guard and swept horns.
            float HelmExtras(Vector3 q)
            {
                float d = CreatureSdCap(q, CV(0f, 1.6f, 0.42f), CV(0f, 1.665f, 0.22f), 0.028f, 0.034f);
                d = Mathf.Min(d, CreatureSdCap(q, CV(0f, 1.665f, 0.22f), CV(0f, 1.62f, -0.04f), 0.034f, 0.022f));
                for (int k = 0; k < 2; k++)
                {
                    float hx = k == 0 ? -1f : 1f;
                    d = Mathf.Min(d, CreatureSdCap(q, CV(hx * 0.2f, 1.49f, 0.2f), CV(hx * 0.31f, 1.6f, 0.14f), 0.05f, 0.04f));
                    d = Mathf.Min(d, CreatureSdCap(q, CV(hx * 0.31f, 1.6f, 0.14f), CV(hx * 0.39f, 1.72f, 0.04f), 0.04f, 0.022f));
                    d = Mathf.Min(d, CreatureSdCap(q, CV(hx * 0.39f, 1.72f, 0.04f), CV(hx * 0.41f, 1.83f, -0.05f), 0.022f, 0.007f));
                    d = Mathf.Min(d, CreatureSdCap(q, CV(hx * 0.17f, 1.415f, 0.45f), CV(0f, 1.425f, 0.54f), 0.026f, 0.03f));
                }
                return d;
            }
            float Helm(Vector3 q)
            {
                float ex = HelmExtras(q);
                float reg = CreatureSMax(CreatureSdEll(q - CV(0f, 1.42f, 0.25f), CV(0.34f, 0.27f, 0.34f)), 1.255f - q.y, 0.02f);
                if (reg > 0.07f) return Mathf.Min(reg, ex);
                float d = CreatureSMax(Shell(q, 0.012f, 0.05f), reg, 0.015f);
                d = CreatureSMax(d, -CreatureSdBoxLocal(q - CV(0f, 1.37f, 0.47f), CV(0.16f, 0.016f, 0.11f), 0.008f), 0.008f);
                return CreatureSMin(d, ex, 0.02f);
            }
            CreatureWardenPlate(m, model, "Helm", Helm, (q, nrm) =>
            {
                if (HelmExtras(q) < 0.006f) return Color.Lerp(stoneL, bone, 0.4f);
                if (Mathf.Abs(q.x) < 0.014f && q.y > 1.45f && q.y < 1.58f && nrm.z > 0.2f) return ember; // rune on the brow
                return Stone(q, nrm, 1f);
            }, CV(-0.5f, 1.2f, -0.2f), CV(0.5f, 1.9f, 0.66f), 0.016f, plates);

            // Chest plate with a raised keel and an ember emblem (a ring round a dot).
            float Chest(Vector3 q)
            {
                float reg = CreatureSMax(CreatureSdEll(q - CV(0f, 0.93f, 0.3f), CV(0.44f, 0.3f, 0.42f)), 0.07f - q.z, 0.03f);
                if (reg > 0.07f) return reg;
                float d = CreatureSMax(Shell(q, 0.012f, 0.055f), reg, 0.015f);
                float keel = CreatureSMax(CreatureSMax(Shell(q, 0.03f, 0.06f), Mathf.Abs(q.x) - 0.03f, 0.01f), reg + 0.04f, 0.01f);
                return Mathf.Min(d, keel);
            }
            CreatureWardenPlate(m, model, "Chest", Chest, (q, nrm) =>
            {
                float r = new Vector2(q.x, q.y - 0.95f).magnitude;
                if (nrm.z > 0.25f && (Mathf.Abs(r - 0.11f) < 0.013f || r < 0.035f)) return ember;
                return Stone(q, nrm, 2f);
            }, CV(-0.55f, 0.58f, 0f), CV(0.55f, 1.28f, 0.66f), 0.017f, plates);

            // Back plate in two halves either side of the spine channel.
            float Back(Vector3 q)
            {
                float reg = CreatureSMax(CreatureSdEll(q - CV(0f, 1.02f, -0.25f), CV(0.54f, 0.33f, 0.38f)), q.z + 0.03f, 0.03f);
                reg = CreatureSMax(reg, 0.085f - Mathf.Abs(q.x), 0.01f);
                if (reg > 0.07f) return reg;
                return CreatureSMax(Shell(q, 0.012f, 0.055f), reg, 0.015f);
            }
            CreatureWardenPlate(m, model, "Back", Back, (q, nrm) => Stone(q, nrm, 3f), CV(-0.66f, 0.62f, -0.58f), CV(0.66f, 1.42f, 0.05f), 0.017f, plates);

            foreach (float sx in new[] { -1f, 1f })
            {
                float side = sx;
                // Pauldron: a domed cap over the shoulder with a bronze-rimmed lame below it.
                float PauldronCap(Vector3 q, out float band)
                {
                    Vector3 nrm = new Vector3(side * 0.45f, 1f, 0f).normalized;
                    float hgt = Vector3.Dot(q - CV(side * 0.58f, 1.0f, 0f), nrm);
                    float capReg = CreatureSMax((q - CV(side * 0.6f, 1.18f, 0f)).magnitude - 0.3f, -hgt, 0.02f);
                    float bandReg = CreatureSMax(CreatureSMax((q - CV(side * 0.62f, 1.1f, 0f)).magnitude - 0.31f, -(hgt + 0.08f), 0.01f), hgt - 0.035f, 0.01f);
                    float reg = Mathf.Min(capReg, bandReg);
                    if (reg > 0.09f) { band = reg; return reg; }
                    band = CreatureSMax(Shell(q, 0.058f, 0.032f), bandReg, 0.012f);
                    return CreatureSMax(Shell(q, 0.012f, 0.05f), capReg, 0.015f);
                }
                float Pauldron(Vector3 q) { float a = PauldronCap(q, out float bnd); return Mathf.Min(a, bnd); }
                Vector3 pc = CV(side * 0.62f, 1.18f, 0f);
                CreatureWardenPlate(m, model, side < 0 ? "ShoulderL" : "ShoulderR", Pauldron, (q, nrm) =>
                {
                    float a = PauldronCap(q, out float bnd);
                    return bnd < a ? bronze : Stone(q, nrm, 4f + side);
                }, pc - CV(0.45f, 0.36f, 0.42f), pc + CV(0.45f, 0.36f, 0.42f), 0.017f, plates);

                // Bracer: a stone sleeve round the forearm with bronze rings at both ends.
                Vector3 e = CV(side * 0.7f, 0.78f, 0.08f), wr = CV(side * 0.76f, 0.46f, 0.18f);
                Vector3 ax = (wr - e).normalized;
                Vector3 a0 = Vector3.Lerp(e, wr, 0.24f);
                float blen = Vector3.Distance(a0, Vector3.Lerp(e, wr, 0.86f));
                float BracerParts(Vector3 q, out float ring)
                {
                    float t0 = Vector3.Dot(q - a0, ax);
                    float cyl = ((q - a0) - ax * t0).magnitude - 0.215f;
                    float reg = CreatureSMax(cyl, Mathf.Max(-t0, t0 - blen), 0.015f);
                    if (reg > 0.08f) { ring = reg; return reg; }
                    float ends = Mathf.Min(Mathf.Max(-t0, t0 - 0.05f), Mathf.Max(-(t0 - (blen - 0.05f)), t0 - blen));
                    ring = CreatureSMax(CreatureSMax(Shell(q, 0.045f, 0.03f), cyl - 0.035f, 0.01f), ends, 0.01f);
                    return CreatureSMax(Shell(q, 0.012f, 0.045f), reg, 0.012f);
                }
                float Bracer(Vector3 q) { float a = BracerParts(q, out float rg); return Mathf.Min(a, rg); }
                Vector3 outward = CV(side, 0f, 0.3f).normalized;
                CreatureWardenPlate(m, model, side < 0 ? "ArmL" : "ArmR", Bracer, (q, nrm) =>
                {
                    float a = BracerParts(q, out float rg);
                    if (rg < a) return bronze;
                    float t0 = Vector3.Dot(q - a0, ax);
                    Vector3 radial = ((q - a0) - ax * t0).normalized;
                    if (t0 > 0.08f && t0 < blen - 0.08f && Vector3.Dot(radial, outward) > 0.975f) return ember; // rune line
                    return Stone(q, nrm, 6f + side);
                }, Vector3.Min(e, wr) - Vector3.one * 0.3f, Vector3.Max(e, wr) + Vector3.one * 0.3f, 0.017f, plates);
            }

            // ---------------- The maul: a bound haft and a great banded block of song-stone
            Vector3 dirM = CV(0.03f, 0.05f, 1f).normalized; // held forward, the head resting just above the ground
            Quaternion rotM = Quaternion.FromToRotation(Vector3.up, dirM);
            var haft = new B();
            {
                var woodC = new Color(0.56f, 0.40f, 0.28f); var leather = new Color(0.62f, 0.30f, 0.22f); var leatherD = new Color(0.42f, 0.2f, 0.16f);
                const int n = 34;
                var pts = new Vector3[n]; var w = new float[n]; var cols = new Color[n];
                for (int k = 0; k < n; k++)
                {
                    float y = Mathf.Lerp(-0.2f, 1.08f, k / (n - 1f));
                    pts[k] = CV(0f, y, 0f);
                    bool collar = Mathf.Abs(y - 0.36f) < 0.03f || Mathf.Abs(y - 0.98f) < 0.04f;
                    w[k] = collar ? 0.062f : 0.05f;
                    if (collar) cols[k] = bronze;
                    else if (y > -0.14f && y < 0.3f) cols[k] = (k % 2 == 0) ? leather : leatherD;
                    else cols[k] = woodC * (0.92f + 0.12f * CreatureNoise(CV(0f, y * 6f, 0f), 2f));
                }
                CreatureTube(haft, pts, w, w, cols, Vector3.right, 10, 0f, 0f, true, true);
                CreatureBall(haft, CV(0f, -0.22f, 0f), Vector3.one * 0.075f, id, bronze, bronze * 0.7f, 12, 8, 0f);
            }
            MeshObj("Haft", model, SaveMesh(haft.ToMesh("WardenV2Haft"), "WardenV2Haft"), m.Creature, grip, rotM, Vector3.one, isStatic: false);
            var ms = new CreatureShape(0.015f);
            ms.Box(CV(0f, 1.2f, 0f), CV(0.17f, 0.15f, 0.27f), id, 0.05f, stoneL, 0f);
            foreach (float sz in new[] { -1f, 1f })
            {
                ms.Box(CV(0f, 1.2f, sz * 0.19f), CV(0.185f, 0.165f, 0.035f), id, 0.02f, bronze, 0.01f);
                ms.Box(CV(0f, 1.2f, sz * 0.27f), CV(0.15f, 0.13f, 0.025f), id, 0.02f, bronze, 0.015f);
                foreach (float sxx in new[] { -1f, 1f })
                {
                    ms.Sphere(CV(sxx * 0.19f, 1.2f, sz * 0.19f), 0.026f, bronze, 0.006f);
                    ms.Sphere(CV(0f, 1.2f + sxx * 0.168f, sz * 0.19f), 0.024f, bronze, 0.006f);
                }
            }
            ms.Capsule(CV(0f, 1.02f, 0f), CV(0f, 1.08f, 0f), 0.075f, 0.07f, bronze, 0.02f);
            var toModel = Matrix4x4.TRS(grip, rotM, Vector3.one);
            foreach (float sxx in new[] { -1f, 1f })
                CreatureCrack(ms, eb, toModel, CV(0f, 1.1f, -0.13f), CV(0f, 1.3f, 0.12f), CV(sxx, 0f, 0f), 5, 0.02f, ember, 0.014f);
            CreatureCrack(ms, eb, toModel, CV(-0.1f, 1.12f, 0f), CV(0.1f, 1.29f, 0f), CV(0f, 0f, -1f), 4, 0.02f, ember, 0.014f);
            ms.Post = (q, nrm, c) => c * (0.9f + 0.16f * CreatureNoise(q * 9f, 12f));
            var mb = new B();
            ms.Mesh(mb, 0.014f, 0.04f, 0.35f);
            MeshObj("MaulHead", model, SaveMesh(mb.ToMesh("WardenV2Maul"), "WardenV2Maul"), m.RockMat, grip, rotM, Vector3.one, isStatic: false);

            // Glowing embers: crack seams, spine tips, the maul's cracks (they glow faintly even while silenced).
            var embers = MeshObj("Embers", model, SaveMesh(eb.ToMesh("WardenV2Embers"), "WardenV2Embers"),
                CreatureGlowMaterial("CreatureEmber", new Color(1.5f, 0.55f, 0.18f), 1.3f, 0.35f, 2.4f), Vector3.zero, Quaternion.identity, Vector3.one, isStatic: false);
            CreatureNoShadow(embers);

            var wd = go.AddComponent<GreyWarden>();
            wd.body = body;
            wd.bodyRenderers = body.GetComponentsInChildren<Renderer>();
            wd.armorPlates = plates.ToArray();
            wd.shockMaterial = m.Shock;
            go.AddComponent<LockOnTarget>().markerHeight = 4.3f;
        }

        /// <summary>
        /// Polygonises one armour plate, re-centres it on its own pivot and normalises it to roughly unit size
        /// (the transform carries the size), so GreyWarden's 0.9-unit box collider fits it when it flies off.
        /// </summary>
        private static void CreatureWardenPlate(Mats m, Transform model, string pn, System.Func<Vector3, float> sdf, System.Func<Vector3, Vector3, Color> colour,
            Vector3 min, Vector3 max, float cell, List<Transform> plates)
        {
            var b = new B();
            CreatureNets(b, sdf, colour, min, max, cell, 0.03f, 0.3f, 0f);
            if (b.V.Count == 0) { Debug.LogWarning("[God's Rhythm] Creatures: Warden plate " + pn + " came out empty."); return; }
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
            var mesh = SaveMesh(b.ToMesh("WardenV2Plate" + pn), "WardenV2Plate" + pn);
            plates.Add(MeshObj("Plate " + pn, model, mesh, m.RockMat, c, Quaternion.identity, sz, isStatic: false));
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
        /// traced with thin glowing seams into 'glow' (transformed by toGlow).
        /// </summary>
        private static void CreatureCrack(CreatureShape s, B glow, Matrix4x4 toGlow, Vector3 a, Vector3 b, Vector3 outward, int segs, float jag, Color ember, float width)
        {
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
                        Quaternion r = toGlow.rotation * Quaternion.LookRotation(seg.normalized);
                        CreatureBall(glow, toGlow.MultiplyPoint3x4((prev + hit) * 0.5f), new Vector3(width * 0.9f, width * 0.9f, seg.magnitude * 0.55f), r,
                            Color.white, Color.white, 6, 4, 0f);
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

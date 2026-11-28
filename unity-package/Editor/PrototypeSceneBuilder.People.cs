using GodsRhythm.Game;
using UnityEngine;
using B = GodsRhythm.EditorTools.ProceduralMeshes.Builder;

namespace GodsRhythm.EditorTools
{
    // Villagers and dialogue: the dialogue box and context prompt systems, and three villagers in and
    // around the village (old Teodor the fisherman, Pip the kid, Marigold the baker), sculpted with the
    // character kit in PrototypeSceneBuilder.Characters.cs to match Asa: smooth bodies, conformed faces
    // with blinking lids, brows and a mouth that flaps while their words type out (see Villager).
    public static partial class PrototypeSceneBuilder
    {
        static partial void BuildPeople(IslandGenerator gen, Transform island, Mats m, GameObject systems)
        {
            if (systems.GetComponent<DialogueBox>() == null) systems.AddComponent<DialogueBox>();
            if (systems.GetComponent<ContextPrompt>() == null) systems.AddComponent<ContextPrompt>();

            var parent = new GameObject("Villagers").transform;

            // All three stand on village paths (trees and rocks keep off the paths): the baker between the
            // west cottages, the kid just up the hill path from where Asa wakes, the fisherman on the
            // east path that leads towards the shore and the boat.
            Vector3 square = Ground(gen, island, new Vector3(-1f, 0f, -28f));
            Vector3 spawn = Ground(gen, island, new Vector3(0f, 0f, -24f));

            Vector3 bakerAt = Ground(gen, island, new Vector3(-6.5f, 0f, -27.2f));
            BuildBaker(parent, bakerAt, PeopleYaw(bakerAt, square), m);

            Vector3 kidAt = Ground(gen, island, new Vector3(0.7f, 0f, -20.6f));
            BuildKid(parent, kidAt, PeopleYaw(kidAt, spawn), m);

            Vector3 fisherAt = Ground(gen, island, new Vector3(6.6f, 0f, -22.6f));
            BuildFisherman(parent, fisherAt, PeopleYaw(fisherAt, spawn), m);
        }

        private static float PeopleYaw(Vector3 from, Vector3 to)
        {
            Vector3 d = to - from;
            d.y = 0f;
            return d.sqrMagnitude > 0.001f ? Quaternion.LookRotation(d).eulerAngles.y : 0f;
        }

        // ------------------------------------------------------------------ shared pieces

        /// <summary>Root with collider, kinematic body and Villager; returns the animated Body child.</summary>
        private static Villager PeopleRoot(Transform parent, string name, Vector3 pos, float yaw, float height, float radius, out Transform body)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, true);
            go.transform.position = pos;
            go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            var col = go.AddComponent<CapsuleCollider>();
            col.height = height;
            col.radius = radius;
            col.center = new Vector3(0f, height * 0.5f, 0f);
            var rb = go.AddComponent<Rigidbody>(); // kinematic, so moving the collider around is cheap
            rb.isKinematic = true;
            rb.useGravity = false;
            body = new GameObject("Body").transform;
            body.SetParent(go.transform, false);
            return go.AddComponent<Villager>();
        }

        /// <summary>A "Head" pivot on the body with the sculpted face, ears and nose, wired into the Villager
        /// (eyes, lids, brows, closed / talking mouths, nodding head).</summary>
        private static Transform PeopleHead(Transform body, Vector3 at, CharHead hs, CharFaceStyle st, Material skin, Villager v,
            string closedShape, Vector3 noseSize, Vector2 noseAt, Material noseMat, Vector3 earSize)
        {
            var head = new GameObject("Head").transform;
            head.SetParent(body, false);
            head.localPosition = at;
            CharObj("Face", head, CharSurface((u, w) => hs.Surface(CharSphereDir(u, w)), (u, w) => hs.C, 48, 36), skin, Vector3.zero, Quaternion.identity);
            Vector3 nd = hs.FaceDir(noseAt.x, noseAt.y);
            CharObj("Nose", head, CharEllipsoid(noseSize, 18, 12), noseMat != null ? noseMat : skin,
                hs.OnDir(nd, noseSize.z * 0.3f), Quaternion.LookRotation(hs.Normal(nd), Vector3.up));
            foreach (float sx in new[] { -1f, 1f })
            {
                float ey = earSize.y;
                CharObj(sx < 0f ? "EarL" : "EarR", head, CharEllipsoid(earSize, 18, 12, 1f, p => new Vector3(p.x, p.y, p.z - 0.008f * (p.y / ey) * (p.y / ey))),
                    skin, hs.OnDir(new Vector3(sx, -0.05f, 0.05f), -0.006f), Quaternion.Euler(0f, -sx * 12f, -sx * 8f));
            }

            var face = CharBuildFace(head, hs, st, new[] { new[] { "MouthClosed", closedShape }, new[] { "MouthOpen", "Talk" } });
            face.Mouths["MouthOpen"].SetActive(false);
            v.head = head;
            v.eyes = new[] { face.Whites[0], face.Whites[1] };
            v.lids = new[] { face.Lids[0], face.Lids[1] };
            v.brows = new[] { face.Brows[0], face.Brows[1] };
            v.lidDrop = face.LidDrop;
            v.lidForward = face.LidForward;
            v.mouthClosed = face.Mouths["MouthClosed"];
            v.mouthOpen = face.Mouths["MouthOpen"];
            return head;
        }

        private static void PeopleBlush(Transform head, CharHead hs, Material blush, float x, float y, Vector2 r)
        {
            foreach (float sx in new[] { -1f, 1f })
                CharObj(sx < 0f ? "CheekL" : "CheekR", head, CharFaceDecal(hs, new Vector2(sx * x, y), r, 0.0012f, 0.0016f), blush, Vector3.zero, Quaternion.identity, false);
        }

        /// <summary>(radiusX, radiusZ) of a lathe profile at height y, scanning down from the top (for laying panels on it).</summary>
        private static Vector2 PeopleProfileAt(Vector3[] keys, float y)
        {
            const int steps = 400;
            Vector3 prev = CharSpline(keys, 1f);
            for (int i = steps - 1; i >= 0; i--)
            {
                Vector3 k = CharSpline(keys, i / (float)steps);
                if (k.x <= y && prev.x > k.x)
                {
                    float t = Mathf.InverseLerp(k.x, prev.x, y);
                    return new Vector2(Mathf.Lerp(k.y, prev.y, t), Mathf.Lerp(k.z, prev.z, t));
                }
                prev = k;
            }
            return new Vector2(prev.y, prev.z);
        }

        private static CharFaceStyle PeopleStyle(Mats m, Material iris, Material brow)
        {
            return new CharFaceStyle
            {
                White = m.EyeWhite, Iris = iris, Pupil = m.Eye, Shine = CharShineMat(),
                Lash = CharLashMat("VillagerLash", new Color(0.18f, 0.1f, 0.08f)), Brow = brow, Mouth = CharMouthMat(),
            };
        }

        // ------------------------------------------------------------------ Teodor, the old fisherman

        private static void BuildFisherman(Transform parent, Vector3 pos, float yaw, Mats m)
        {
            var v = PeopleRoot(parent, "Villager - Teodor (fisherman)", pos, yaw, 1.6f, 0.38f, out var body);
            var sweater = Mats.Toon("VillagerSweater", new Color(0.22f, 0.30f, 0.50f));
            var ribbing = Mats.Toon("VillagerSweaterRib", new Color(0.30f, 0.40f, 0.62f));
            var oilskin = Mats.Toon("VillagerOilskin", new Color(1f, 0.80f, 0.20f));
            var trousers = Mats.Toon("VillagerTrousers", new Color(0.50f, 0.42f, 0.32f));
            var boots = Mats.Toon("VillagerBoots", new Color(0.22f, 0.40f, 0.32f));
            var beard = Mats.Toon("VillagerBeard", new Color(0.96f, 0.95f, 0.92f));
            var weathered = Mats.Toon("VillagerSkinWeathered", new Color(0.90f, 0.68f, 0.54f));
            var nose = Mats.Toon("VillagerNoseRuddy", new Color(0.94f, 0.58f, 0.50f));
            var blush = Mats.Toon("VillagerBlush", new Color(1f, 0.6f, 0.6f), outline: false);
            var cork = Mats.Toon("VillagerCork", new Color(0.82f, 0.66f, 0.45f));

            // A slight stoop: the whole body leans forward a touch (the Villager keeps it while animating).
            body.localRotation = Quaternion.Euler(6f, 0f, 0f);

            // Wellington boots and trouser legs.
            foreach (float sx in new[] { -1f, 1f })
            {
                string side = sx < 0f ? "L" : "R";
                float x = sx * 0.13f;
                CharObj("Leg" + side, body, CharLimb(new[] { new Vector3(x, 0.52f, 0f), new Vector3(x, 0.38f, 0.01f), new Vector3(x, 0.24f, 0f) }, 0.09f, 0.08f, Vector3.forward, 0.1f),
                    trousers, Vector3.zero, Quaternion.identity);
                var boot = new B();
                boot.Append(CharLimb(new[] { new Vector3(x, 0.31f, 0f), new Vector3(x, 0.18f, 0.01f), new Vector3(x, 0.07f, 0.02f) }, 0.088f, 0.085f, Vector3.forward, 0.08f),
                    Matrix4x4.identity, Color.white);
                boot.Append(CharEllipsoid(new Vector3(0.085f, 0.06f, 0.13f), 24, 14, 0.6f, p => { if (p.y < -0.04f) p.y = Mathf.Lerp(p.y, -0.045f, 0.6f); return p; }),
                    Matrix4x4.Translate(new Vector3(x, 0.06f, 0.06f)), Color.white);
                boot.Append(CharRing(new Vector3(x, 0.30f, 0f), Vector3.up, 0.094f, 0.094f, 0.024f, 0.013f, 20), Matrix4x4.identity, Color.white);
                CharObj("Boot" + side, body, boot, boots, Vector3.zero, Quaternion.identity);
            }

            // Barrel chest in a cable-knit sweater, ribbed hem and roll collar.
            Vector3[] sweaterKeys =
            {
                new Vector3(0.42f, 0f, 0f), new Vector3(0.44f, 0.27f, 0.24f), new Vector3(0.47f, 0.30f, 0.26f), new Vector3(0.55f, 0.32f, 0.27f),
                new Vector3(0.72f, 0.34f, 0.28f), new Vector3(0.88f, 0.31f, 0.255f), new Vector3(0.97f, 0.22f, 0.18f), new Vector3(1.02f, 0.12f, 0.10f),
                new Vector3(1.04f, 0f, 0f),
            };
            System.Func<float, float, float> cables = (th, y) =>
            {
                float ridge = 0f;
                for (int k = -1; k <= 1; k++)
                {
                    float d = Mathf.DeltaAngle(th * Mathf.Rad2Deg, 90f + k * 24f) * Mathf.Deg2Rad;
                    ridge += Mathf.Exp(-(d / 0.09f) * (d / 0.09f));
                }
                float band = CharSmooth(0.46f, 0.52f, y) * (1f - CharSmooth(0.9f, 0.98f, y));
                return 1f + band * (0.03f * ridge * (0.7f + 0.3f * Mathf.Sin(y * 70f)) + 0.005f * Mathf.Sin(th * 40f));
            };
            CharObj("Torso", body, CharLathe(sweaterKeys, 72, 64, cables), sweater, Vector3.zero, Quaternion.identity);
            CharObj("Hem", body, CharRing(new Vector3(0f, 0.455f, 0f), Vector3.up, 0.29f, 0.256f, 0.035f, 0.02f, 32, null, th => 1f + 0.12f * Mathf.Sin(th * 24f)),
                ribbing, Vector3.zero, Quaternion.identity);
            CharObj("Collar", body, CharRing(new Vector3(0f, 1.01f, 0f), Vector3.up, 0.15f, 0.135f, 0.045f, 0.035f, 24), ribbing, Vector3.zero, Quaternion.identity);

            foreach (float sx in new[] { -1f, 1f })
            {
                string side = sx < 0f ? "L" : "R";
                CharObj("Arm" + side, body, CharLimb(new[] { new Vector3(sx * 0.27f, 0.93f, 0f), new Vector3(sx * 0.36f, 0.76f, 0.03f), new Vector3(sx * 0.40f, 0.58f, 0.05f) },
                    0.085f, 0.07f, Vector3.forward, 0.15f), sweater, Vector3.zero, Quaternion.identity);
                CharObj("Cuff" + side, body, CharRing(new Vector3(sx * 0.405f, 0.555f, 0.052f), new Vector3(sx * 0.2f, -1f, 0.1f), 0.068f, 0.068f, 0.03f, 0.016f, 20),
                    ribbing, Vector3.zero, Quaternion.identity);
                CharObj("Hand" + side, body, CharHand(new Vector3(sx * 0.41f, 0.49f, 0.06f), -sx, 1.35f), weathered, Vector3.zero, Quaternion.identity);
            }

            // Head: weathered face, big ruddy nose, small squinting eyes under bushy white brows, a huge beard.
            var hs = new CharHead { C = new Vector3(0f, 0.15f, 0f), R = new Vector3(0.22f, 0.215f, 0.21f), Jaw = 0.1f, Chin = 0.01f, Cheek = 0.02f, CheekY = -0.25f, Back = 0.02f };
            var st = PeopleStyle(m, CharIrisMat("VillagerIrisGrey", new Color(0.35f, 0.45f, 0.55f)), beard);
            st.EyeX = 0.08f; st.EyeY = 0.005f; st.EyeA = 0.034f; st.EyeB = 0.03f; st.EyeDepth = 0.009f; st.EyeRoll = -8f;
            st.IrisW = 0.78f; st.IrisH = 0.86f; st.IrisY = -0.04f; st.LashW = 0.004f; st.LashFlick = 0.004f;
            st.BrowY = 0.055f; st.BrowIn = 0.025f; st.BrowOut = 0.13f; st.BrowW = 0.026f; st.BrowArch = 0.012f; st.BrowThick = 0.012f;
            st.MouthY = -0.115f; st.MouthScale = 0.85f; st.MouthOff = 0.044f; // the mouth sits on the beard
            var head = PeopleHead(body, new Vector3(0f, 1.06f, 0.02f), hs, st, weathered, v, "Smile",
                new Vector3(0.055f, 0.048f, 0.05f), new Vector2(0f, -0.03f), nose, new Vector3(0.03f, 0.055f, 0.04f));
            PeopleBlush(head, hs, blush, 0.11f, -0.045f, new Vector2(0.03f, 0.018f));

            System.Func<Vector3, Vector3> lumpy = p => p * (1f + 0.06f * Mathf.Sin(p.x * 40f) * Mathf.Sin(p.y * 35f + 1f));
            var beardMesh = new B();
            beardMesh.Append(CharEllipsoid(new Vector3(0.21f, 0.17f, 0.15f), 32, 22, 1f, lumpy), Matrix4x4.Translate(hs.C + new Vector3(0f, -0.15f, 0.06f)), Color.white);
            beardMesh.Append(CharEllipsoid(new Vector3(0.12f, 0.11f, 0.1f), 24, 16, 1f, lumpy), Matrix4x4.Translate(hs.C + new Vector3(0f, -0.29f, 0.1f)), Color.white);
            CharObj("Beard", head, beardMesh, beard, Vector3.zero, Quaternion.identity);
            var tache = new B();
            foreach (float sx in new[] { -1f, 1f })
            {
                var pts = new[] { hs.On(sx * 0.012f, -0.075f, 0.03f), hs.On(sx * 0.06f, -0.088f, 0.04f), hs.On(sx * 0.105f, -0.12f, 0.035f) };
                var ups = new[] { hs.NormalAt(sx * 0.012f, -0.075f), hs.NormalAt(sx * 0.06f, -0.088f), hs.NormalAt(sx * 0.105f, -0.12f) };
                tache.Append(CharTube(pts, ups, w => 0.022f * Mathf.Lerp(1f, 0.3f, w) * CharCap(w, 0.15f), w => 0.014f * CharCap(w, 0.15f), 20, 10), Matrix4x4.identity, Color.white);
                // White tufts poking out under the hat.
                tache.Append(CharLock(hs, new[] { new Vector3(sx * 0.9f, 0.2f, -0.15f), new Vector3(sx * 1f, 0f, -0.2f), new Vector3(sx * 1.05f, -0.12f, -0.12f) },
                    new[] { 0.01f, 0.03f, 0.04f }, 0.07f, 0.03f), Matrix4x4.identity, Color.white);
            }
            CharObj("Moustache", head, tache, beard, Vector3.zero, Quaternion.identity);

            // Sou'wester: a yellow oilskin dome with a wide brim, longer and drooping at the back.
            var hat = new GameObject("Hat").transform;
            hat.SetParent(head, false);
            hat.localPosition = new Vector3(0f, 0f, -0.02f);
            hat.localRotation = Quaternion.Euler(-9f, 0f, 0f);
            float cy = hs.C.y;
            Vector3[] crown =
            {
                new Vector3(cy + 0.07f, 0f, 0f), new Vector3(cy + 0.075f, 0.2f, 0.2f), new Vector3(cy + 0.13f, 0.215f, 0.215f),
                new Vector3(cy + 0.2f, 0.19f, 0.19f), new Vector3(cy + 0.245f, 0.12f, 0.12f), new Vector3(cy + 0.26f, 0f, 0f),
            };
            CharObj("HatCrown", hat, CharLathe(crown, 40, 36), oilskin, Vector3.zero, Quaternion.identity);
            Vector3[] brim =
            {
                new Vector3(cy + 0.085f, 0.19f, 0.19f), new Vector3(cy + 0.08f, 0.28f, 0.28f), new Vector3(cy + 0.065f, 0.34f, 0.35f), new Vector3(cy + 0.055f, 0.355f, 0.365f),
                new Vector3(cy + 0.062f, 0.335f, 0.345f), new Vector3(cy + 0.075f, 0.27f, 0.27f), new Vector3(cy + 0.08f, 0.19f, 0.19f),
            };
            System.Func<float, float, float> brimBack = (th, y) => 1f + 0.25f * Mathf.Pow(Mathf.Max(0f, -Mathf.Sin(th)), 1.5f) * CharSmooth(cy + 0.08f, cy + 0.062f, y);
            System.Func<float, float, float> brimDroop = (th, y) => -0.04f * Mathf.Pow(Mathf.Max(0f, -Mathf.Sin(th)), 1.5f) * CharSmooth(cy + 0.08f, cy + 0.062f, y);
            CharObj("HatBrim", hat, CharLathe(brim, 48, 42, brimBack, brimDroop), oilskin, Vector3.zero, Quaternion.identity);

            // Fishing rod over his right shoulder, the line hanging from the tip to a red-and-white float.
            var rod = new GameObject("Rod").transform;
            rod.SetParent(body, false);
            rod.localPosition = new Vector3(0.41f, 0.47f, 0.08f);
            rod.localRotation = Quaternion.Euler(-35f, 0f, -14f);
            Vector3[] pole = { new Vector3(-0.06f, 0f, 0f), new Vector3(-0.05f, 0.024f, 0.024f), new Vector3(0.3f, 0.02f, 0.02f), new Vector3(1.2f, 0.013f, 0.013f), new Vector3(1.85f, 0.007f, 0.007f), new Vector3(1.86f, 0f, 0f) };
            CharObj("Pole", rod, CharLathe(pole, 12, 48), m.WoodDark, Vector3.zero, Quaternion.identity);
            Vector3[] grip = { new Vector3(-0.005f, 0f, 0f), new Vector3(0f, 0.03f, 0.03f), new Vector3(0.24f, 0.028f, 0.028f), new Vector3(0.245f, 0f, 0f) };
            CharObj("Grip", rod, CharLathe(grip, 14, 20), cork, Vector3.zero, Quaternion.identity);
            Vector3[] reel = { new Vector3(-0.025f, 0f, 0f), new Vector3(-0.024f, 0.05f, 0.05f), new Vector3(0.024f, 0.05f, 0.05f), new Vector3(0.025f, 0f, 0f) };
            CharObj("Reel", rod, CharLathe(reel, 20, 16), m.Stone, new Vector3(0f, 0.18f, 0.05f), Quaternion.Euler(0f, 0f, 90f));
            Vector3 tip = new Vector3(0f, 1.85f, 0f);
            Vector3 down = Quaternion.Inverse(body.localRotation * rod.localRotation) * Vector3.down;
            Vector3 side2 = Vector3.Cross(down, Vector3.right).normalized;
            Vector3 floatAt = tip + down * 0.38f;
            CharObj("Line", rod, CharLimb(new[] { tip, tip + down * 0.19f + side2 * 0.01f, floatAt }, 0.0025f, 0.0025f, Vector3.forward, 0.05f, -1f, 12, 6),
                m.Sail, Vector3.zero, Quaternion.identity);
            CharObj("Float", rod, CharEllipsoid(new Vector3(0.035f, 0.04f, 0.035f), 16, 12), m.Scarf, floatAt + down * 0.03f, Quaternion.FromToRotation(Vector3.down, down));
            CharObj("FloatBase", rod, CharEllipsoid(new Vector3(0.033f, 0.03f, 0.033f), 16, 10), m.Sail, floatAt + down * 0.065f, Quaternion.FromToRotation(Vector3.down, down));

            v.displayName = "Old Teodor";
            v.nameColor = new Color(1f, 0.80f, 0.22f);
            v.body = body;
            v.voicePitch = 1.25f;
            v.wanderRadius = 1.2f;
            v.walkSpeed = 0.55f;
            v.idleSeconds = new Vector2(4f, 9f);
            v.breathRate = 0.25f;
            v.breathAmount = 0.03f;
            v.stepBounce = 0.03f;
            v.lines = new[]
            {
                "Ahoy, young Asa. Forty years I've fished these waters, and I've never once heard 'em go this quiet.",
                "My little boat's tied up off the east shore, past the cliffs. Walk right up to her and press {interact} to climb aboard.",
                "Mind, a sail's no use if the wind's against you. Play the Song of Breath on that Helix of yours - G A C, C A G - and the wind will swing round to fill her.",
                "Once you're out, {sail} raises the sail and {hop} gives her a little hop over the swell. Steer gentle. The sea forgives, but she doesn't forget.",
            };
            v.linesAfterStone = new[]
            {
                "Did you hear that? The old stone up the hill is humming again. Gave me goosebumps right through my sweater.",
                "If a stone can remember its song, maybe the sea can too. Take the boat out, Asa. Bring an old man back a tune.",
                "And don't forget: G A C, C A G. Wind at your back, or you're rowing with your hands.",
            };
            v.linesAfterWarden = new[]
            {
                "They say the Grey Warden's kneeling in the north clearing, singing like a ship's bell. Never thought I'd live to hear it.",
                "The island's breathing again, Asa. Go on, the sea's waiting. {sail} for the sail, and mind the gulls.",
            };
        }

        // ------------------------------------------------------------------ Pip, the kid

        private static void BuildKid(Transform parent, Vector3 pos, float yaw, Mats m)
        {
            var v = PeopleRoot(parent, "Villager - Pip (kid)", pos, yaw, 1.05f, 0.28f, out var body);
            var shirt = Mats.Toon("VillagerShirtOrange", new Color(1f, 0.56f, 0.22f));
            var stripe = Mats.Toon("VillagerShirtStripe", new Color(1f, 0.93f, 0.78f));
            var shorts = Mats.Toon("VillagerShortsGreen", new Color(0.36f, 0.66f, 0.38f));
            var shoes = Mats.Toon("VillagerShoesRed", new Color(0.88f, 0.26f, 0.24f));
            var ginger = Mats.Toon("VillagerHairGinger", new Color(0.92f, 0.46f, 0.18f));
            var cap = Mats.Toon("VillagerCapBlue", new Color(0.28f, 0.56f, 0.92f));
            var blush = Mats.Toon("VillagerBlush", new Color(1f, 0.6f, 0.6f), outline: false);
            var freckle = Mats.Toon("VillagerFreckle", new Color(0.86f, 0.52f, 0.34f), outline: false);

            // Short, with a big head: about two thirds of Asa's height.
            foreach (float sx in new[] { -1f, 1f })
            {
                string side = sx < 0f ? "L" : "R";
                float x = sx * 0.088f;
                CharObj("Leg" + side, body, CharLimb(new[] { new Vector3(x, 0.27f, 0f), new Vector3(x, 0.16f, 0.01f), new Vector3(x, 0.07f, 0f) }, 0.042f, 0.037f, Vector3.forward, 0.15f),
                    m.Skin, Vector3.zero, Quaternion.identity);
                CharObj("Sock" + side, body, CharLimb(new[] { new Vector3(x, 0.115f, 0.002f), new Vector3(x, 0.06f, 0.01f) }, 0.044f, 0.043f, Vector3.forward, 0.2f),
                    stripe, Vector3.zero, Quaternion.identity);
                System.Func<Vector3, Vector3> toe = p => { if (p.y < -0.03f) p.y = Mathf.Lerp(p.y, -0.034f, 0.6f); p.y += 0.008f * CharSmooth(0.02f, 0.08f, p.z); return p; };
                var shoe = CharObj("Shoe" + side, body, CharEllipsoid(new Vector3(0.06f, 0.045f, 0.088f), 22, 14, 0.6f, toe), shoes, new Vector3(x, 0.045f, 0.03f), Quaternion.identity);
                CharObj("Sole" + side, shoe, CharEllipsoid(new Vector3(0.062f, 0.01f, 0.09f), 22, 8, 0.6f, p => { p.y += 0.008f * CharSmooth(0.02f, 0.08f, p.z); return p; }),
                    stripe, new Vector3(0f, -0.036f, 0f), Quaternion.identity);
            }
            Vector3[] shortsKeys =
            {
                new Vector3(0.2f, 0f, 0f), new Vector3(0.205f, 0.17f, 0.14f), new Vector3(0.24f, 0.185f, 0.15f), new Vector3(0.31f, 0.175f, 0.145f),
                new Vector3(0.35f, 0.16f, 0.135f), new Vector3(0.36f, 0f, 0f),
            };
            CharObj("Shorts", body, CharLathe(shortsKeys, 40, 30, (th, y) => 1f + 0.03f * CharSmooth(0.28f, 0.21f, y) * Mathf.Sin(th * 6f)), shorts, Vector3.zero, Quaternion.identity);
            Vector3[] shirtKeys =
            {
                new Vector3(0.31f, 0f, 0f), new Vector3(0.32f, 0.17f, 0.145f), new Vector3(0.36f, 0.185f, 0.155f), new Vector3(0.46f, 0.18f, 0.15f),
                new Vector3(0.55f, 0.165f, 0.14f), new Vector3(0.6f, 0.12f, 0.1f), new Vector3(0.63f, 0.06f, 0.05f), new Vector3(0.64f, 0f, 0f),
            };
            CharObj("Shirt", body, CharLathe(shirtKeys, 40, 42, (th, y) => 1f + 0.02f * CharSmooth(0.36f, 0.32f, y) * Mathf.Sin(th * 7f)), shirt, Vector3.zero, Quaternion.identity);
            foreach (float y in new[] { 0.40f, 0.48f })
            {
                Vector2 r = PeopleProfileAt(shirtKeys, y);
                CharObj("Stripe", body, CharRing(new Vector3(0f, y, 0f), Vector3.up, r.x + 0.004f, r.y + 0.004f, 0.018f, 0.006f, 28), stripe, Vector3.zero, Quaternion.identity);
            }
            foreach (float sx in new[] { -1f, 1f })
            {
                string side = sx < 0f ? "L" : "R";
                CharObj("Sleeve" + side, body, CharEllipsoid(new Vector3(0.07f, 0.065f, 0.065f), 20, 14), shirt, new Vector3(sx * 0.165f, 0.55f, 0f), Quaternion.Euler(0f, 0f, sx * 30f));
                // Arms flung out a little: an excitable kid.
                CharObj("Arm" + side, body, CharLimb(new[] { new Vector3(sx * 0.18f, 0.53f, 0f), new Vector3(sx * 0.24f, 0.46f, 0.02f), new Vector3(sx * 0.28f, 0.38f, 0.03f) },
                    0.032f, 0.028f, Vector3.forward, 0.15f), m.Skin, Vector3.zero, Quaternion.identity);
                CharObj("Hand" + side, body, CharHand(new Vector3(sx * 0.295f, 0.345f, 0.035f), -sx, 0.95f), m.Skin, Vector3.zero, Quaternion.identity);
            }

            // Head: big round eyes, a wide grin, freckles and rosy cheeks.
            var hs = new CharHead { C = new Vector3(0f, 0.18f, 0f), R = new Vector3(0.245f, 0.235f, 0.228f), Jaw = 0.16f, Chin = 0.008f, Cheek = 0.016f, Back = 0.02f };
            var st = PeopleStyle(m, CharIrisMat("VillagerIrisGreen", new Color(0.32f, 0.55f, 0.25f)), ginger);
            st.EyeX = 0.09f; st.EyeY = -0.012f; st.EyeA = 0.052f; st.EyeB = 0.068f; st.EyeDepth = 0.012f; st.EyeRoll = 4f;
            st.IrisW = 0.68f; st.IrisH = 0.68f;
            st.BrowY = 0.078f; st.BrowIn = 0.04f; st.BrowOut = 0.128f; st.BrowW = 0.01f; st.BrowArch = 0.016f; st.BrowThick = 0.0035f;
            st.MouthY = -0.118f; st.MouthScale = 1.15f;
            var head = PeopleHead(body, new Vector3(0f, 0.62f, 0f), hs, st, m.Skin, v, "Smile",
                new Vector3(0.024f, 0.02f, 0.022f), new Vector2(0f, -0.07f), null, new Vector3(0.03f, 0.05f, 0.038f));
            PeopleBlush(head, hs, blush, 0.125f, -0.08f, new Vector2(0.03f, 0.016f));
            var dots = new B();
            foreach (float sx in new[] { -1f, 1f })
                foreach (var o in new[] { new Vector2(0f, 0f), new Vector2(0.018f, 0.008f), new Vector2(-0.012f, 0.012f), new Vector2(0.008f, -0.012f) })
                    dots.Append(CharFaceDecal(hs, new Vector2(sx * (0.11f + o.x), -0.055f + o.y), new Vector2(0.0045f, 0.0045f), 0.0008f, 0.0022f, 10, 4), Matrix4x4.identity, Color.white);
            CharObj("Freckles", head, dots, freckle, Vector3.zero, Quaternion.identity, false);

            // Ginger mop with tufts sticking out, under a cap worn backwards.
            CharObj("Hair", head, CharHairCap(hs, 0.62f, 0.05f, -0.5f, 0.028f, 10, 0.012f), ginger, Vector3.zero, Quaternion.identity);
            var tufts = new B();
            for (int k = 0; k < 4; k++)
            {
                float x0 = -0.12f + k * 0.075f;
                tufts.Append(CharLock(hs, new[] { hs.FaceDir(x0, 0.2f), hs.FaceDir(x0 + (k % 2 == 0 ? -0.02f : 0.02f), 0.14f), hs.FaceDir(x0 + (k % 2 == 0 ? -0.035f : 0.04f), 0.105f) },
                    new[] { 0.02f, 0.02f, 0.014f }, 0.05f, 0.02f), Matrix4x4.identity, Color.white);
            }
            foreach (float sx in new[] { -1f, 1f })
            {
                tufts.Append(CharLock(hs, new[] { new Vector3(sx * 0.9f, 0.3f, -0.3f), new Vector3(sx * 1.1f, 0.05f, -0.4f), new Vector3(sx * 1.25f, -0.05f, -0.35f) },
                    new[] { 0.02f, 0.05f, 0.08f }, 0.08f, 0.028f), Matrix4x4.identity, Color.white);
                tufts.Append(CharLock(hs, new[] { new Vector3(sx * 0.95f, 0.25f, 0.2f), new Vector3(sx * 1f, 0f, 0.25f), new Vector3(sx * 0.98f, -0.18f, 0.32f) },
                    new[] { 0.02f, 0.02f, 0.016f }, 0.045f, 0.018f), Matrix4x4.identity, Color.white);
            }
            CharObj("HairTufts", head, tufts, ginger, Vector3.zero, Quaternion.identity);
            var capT = new GameObject("Cap").transform;
            capT.SetParent(head, false);
            capT.localPosition = hs.C + new Vector3(0f, 0.06f, -0.01f);
            capT.localRotation = Quaternion.Euler(-8f, 0f, 0f);
            Vector3[] capKeys =
            {
                new Vector3(0f, 0f, 0f), new Vector3(0.005f, 0.245f, 0.245f), new Vector3(0.07f, 0.232f, 0.232f), new Vector3(0.14f, 0.175f, 0.175f),
                new Vector3(0.18f, 0.08f, 0.08f), new Vector3(0.19f, 0f, 0f),
            };
            CharObj("CapCrown", capT, CharLathe(capKeys, 48, 30, (th, y) => 1f + 0.015f * Mathf.Abs(Mathf.Sin(th * 3f))), cap, Vector3.zero, Quaternion.identity);
            CharObj("CapBill", capT, CharEllipsoid(new Vector3(0.15f, 0.012f, 0.12f), 24, 10, 0.7f), cap, new Vector3(0f, 0.01f, -0.235f), Quaternion.Euler(-6f, 0f, 0f));
            CharObj("CapButton", capT, CharEllipsoid(new Vector3(0.025f, 0.015f, 0.025f), 12, 8), stripe, new Vector3(0f, 0.19f, 0f), Quaternion.identity);

            // A pinwheel in the right hand, in the Helix colours; it spins faster when the wind is strong.
            CharObj("PinwheelStick", body, CharLimb(new[] { new Vector3(0.3f, 0.33f, 0.05f), new Vector3(0.3f, 0.66f, 0.07f) }, 0.01f, 0.009f, Vector3.forward, 0.08f),
                m.Wood, Vector3.zero, Quaternion.identity);
            var wheel = new GameObject("Pinwheel").transform;
            wheel.SetParent(body, false);
            wheel.localPosition = new Vector3(0.3f, 0.66f, 0.09f);
            Material[] bladeMats = { m.Butterfly[0], m.Butterfly[1], m.Butterfly[2], m.Scarf };
            var bladePts = new[] { new Vector3(0f, 0.008f, 0f), new Vector3(0.012f, 0.05f, 0.008f), new Vector3(0.03f, 0.1f, 0.022f) };
            var blade = CharTube(bladePts, CharFill(Vector3.forward, 3), w => 0.036f * Mathf.Sin(Mathf.PI * (0.15f + 0.8f * w)) * CharCap(w, 0.08f), w => 0.003f * CharCap(w, 0.08f), 16, 8);
            for (int i = 0; i < 4; i++)
                CharObj("Blade", wheel, blade, bladeMats[i], Vector3.zero, Quaternion.Euler(0f, 0f, i * 90f));
            CharObj("Hub", wheel, CharEllipsoid(new Vector3(0.018f, 0.018f, 0.014f), 12, 8), stripe, new Vector3(0f, 0f, 0.012f), Quaternion.identity);

            v.displayName = "Pip";
            v.nameColor = new Color(0.45f, 0.78f, 1f);
            v.body = body;
            v.spinner = wheel;
            v.voicePitch = 2.4f;
            v.wanderRadius = 2.6f;
            v.walkSpeed = 1.5f;
            v.idleSeconds = new Vector2(1.2f, 3.5f);
            v.noticeRange = 6.5f;
            v.breathRate = 0.5f;
            v.breathAmount = 0.02f;
            v.stepBounce = 0.08f;
            v.lines = new[]
            {
                "Asa! Asa! Did you see the wisps? Floaty grey things that spit little balls of quiet at you!",
                "But you can hit the balls right back at 'em! Swing {attack} when one gets close. If you swing on the beat it goes WHOOSH, extra fast!",
                "Grandpa Teodor says the Singing Stone up the hill hums half a tune, and you have to sing the other half back. A goes with T, C goes with G. I think.",
                "Hold {helix} to get your Helix out! ...Can I hold it? No? Okay. Maybe later. Maybe tomorrow?",
            };
            v.linesAfterStone = new[]
            {
                "The stone sang back! I heard it all the way down here! Teach me, teach me, teach me!",
                "I'm practising the wind one: G A C, C A G. I keep blowing my own cap off. That's why it's backwards. On purpose.",
                "The wisps are still grumpy, though. Remember, hit their quiet-balls back on the beat. WHOOSH!",
            };
            v.linesAfterWarden = new[]
            {
                "You beat the big grey stone guy?! No way. NO WAY. You're the bravest person on the whole island. Except me. I'm second.",
                "When I grow up I'm gonna carry a Helix too. I've been practising my sword face. Grrrr! ...Was that scary?",
            };
        }

        // ------------------------------------------------------------------ Marigold, the baker

        private static void BuildBaker(Transform parent, Vector3 pos, float yaw, Mats m)
        {
            var v = PeopleRoot(parent, "Villager - Marigold (baker)", pos, yaw, 1.45f, 0.42f, out var body);
            var dress = Mats.Toon("VillagerDressRose", new Color(0.88f, 0.46f, 0.52f));
            var apron = Mats.Toon("VillagerApron", new Color(0.99f, 0.97f, 0.92f));
            var hair = Mats.Toon("VillagerHairAuburn", new Color(0.55f, 0.25f, 0.16f));
            var skin = Mats.Toon("VillagerSkinRosy", new Color(0.97f, 0.77f, 0.64f));
            var blush = Mats.Toon("VillagerBlush", new Color(1f, 0.6f, 0.6f), outline: false);
            var shoes = Mats.Toon("VillagerShoesBrown", new Color(0.42f, 0.28f, 0.2f));
            var crust = Mats.Toon("VillagerBreadCrust", new Color(0.88f, 0.58f, 0.28f));
            var flour = Mats.Toon("VillagerFlour", new Color(1f, 0.99f, 0.95f), outline: false);

            // Round and short: one dress from a wide bell of a skirt up over a big soft middle.
            foreach (float sx in new[] { -1f, 1f })
                CharObj(sx < 0f ? "ShoeL" : "ShoeR", body, CharEllipsoid(new Vector3(0.075f, 0.05f, 0.11f), 22, 14, 0.6f, p => { if (p.y < -0.035f) p.y = Mathf.Lerp(p.y, -0.04f, 0.6f); return p; }),
                    shoes, new Vector3(sx * 0.13f, 0.045f, 0.26f), Quaternion.Euler(0f, sx * 10f, 0f));
            Vector3[] dressKeys =
            {
                new Vector3(0.07f, 0f, 0f), new Vector3(0.05f, 0.33f, 0.30f), new Vector3(0.045f, 0.365f, 0.335f), new Vector3(0.09f, 0.37f, 0.34f),
                new Vector3(0.25f, 0.345f, 0.315f), new Vector3(0.42f, 0.33f, 0.30f), new Vector3(0.58f, 0.365f, 0.33f), new Vector3(0.72f, 0.34f, 0.30f),
                new Vector3(0.84f, 0.27f, 0.24f), new Vector3(0.93f, 0.17f, 0.15f), new Vector3(0.98f, 0.08f, 0.07f), new Vector3(0.99f, 0f, 0f),
            };
            System.Func<float, float, float> skirtFolds = (th, y) =>
            {
                float hem = CharSmooth(0.3f, 0.06f, y);
                return 1f + hem * (0.04f * Mathf.Sin(th * 9f + 0.3f) + 0.02f * Mathf.Sin(th * 15f));
            };
            CharObj("Dress", body, CharLathe(dressKeys, 64, 88, skirtFolds), dress, Vector3.zero, Quaternion.identity);

            // Apron, bib and pocket laid on the dress front, a dusting of flour, a tie and a bow at the back.
            System.Func<float, float, Vector3> onDress = (x, y) =>
            {
                Vector2 r = PeopleProfileAt(dressKeys, y);
                float cx = Mathf.Clamp(x / r.x, -0.97f, 0.97f);
                return new Vector3(x, y, r.y * Mathf.Sqrt(1f - cx * cx));
            };
            System.Func<float, float, Vector3> dressN = (x, y) => CharMapNormal(onDress, x, y);
            CharObj("Apron", body, CharPanel(onDress, dressN, new Vector2(0f, 0.5f),
                th => new Vector2((0.19f - 0.03f * Mathf.Sin(th)) * CharSPow(Mathf.Cos(th), 0.45f), 0.25f * CharSPow(Mathf.Sin(th), 0.45f)), 0.005f, 0.008f, 48, 12),
                apron, Vector3.zero, Quaternion.identity);
            CharObj("ApronBib", body, CharPanel(onDress, dressN, new Vector2(0f, 0.82f),
                th => new Vector2((0.12f - 0.01f * Mathf.Sin(th)) * CharSPow(Mathf.Cos(th), 0.5f), 0.08f * CharSPow(Mathf.Sin(th), 0.5f)), 0.005f, 0.008f, 40, 12),
                apron, Vector3.zero, Quaternion.identity);
            CharObj("Pocket", body, CharPanel(onDress, dressN, new Vector2(0.08f, 0.42f), CharEllipseOutline(0.07f, 0.05f, 0.5f), 0.003f, 0.022f, 32, 10),
                dress, Vector3.zero, Quaternion.identity);
            CharObj("FlourSmudge", body, CharPanel(onDress, dressN, new Vector2(-0.1f, 0.62f), CharEllipseOutline(0.05f, 0.03f), 0.0015f, 0.02f, 20, 8),
                flour, Vector3.zero, Quaternion.identity, false);
            {
                Vector2 r = PeopleProfileAt(dressKeys, 0.745f);
                var tie = CharRing(new Vector3(0f, 0.745f, 0f), Vector3.up, r.x * 1.03f, r.y * 1.03f, 0.022f, 0.008f, 32);
                Vector3 back = new Vector3(0f, 0.745f, -r.y * 1.05f);
                foreach (float sx in new[] { -1f, 1f })
                {
                    tie.Append(CharEllipsoid(new Vector3(0.06f, 0.035f, 0.018f), 16, 10), Matrix4x4.TRS(back + new Vector3(sx * 0.06f, 0.01f, -0.01f), Quaternion.Euler(0f, 0f, sx * 20f), Vector3.one), Color.white);
                    tie.Append(CharLimb(new[] { back + new Vector3(sx * 0.01f, -0.01f, -0.015f), back + new Vector3(sx * 0.04f, -0.12f, -0.03f) }, 0.016f, 0.012f, Vector3.forward, 0.15f),
                        Matrix4x4.identity, Color.white);
                }
                tie.Append(CharEllipsoid(new Vector3(0.025f, 0.025f, 0.018f), 12, 8), Matrix4x4.Translate(back + new Vector3(0f, 0f, -0.015f)), Color.white);
                CharObj("ApronTie", body, tie, apron, Vector3.zero, Quaternion.identity);
            }

            // Arms bent forward, holding a fresh loaf against her apron.
            foreach (float sx in new[] { -1f, 1f })
            {
                string side = sx < 0f ? "L" : "R";
                CharObj("UpperArm" + side, body, CharLimb(new[] { new Vector3(sx * 0.28f, 0.86f, 0f), new Vector3(sx * 0.37f, 0.76f, 0.05f), new Vector3(sx * 0.38f, 0.66f, 0.1f) },
                    0.085f, 0.07f, Vector3.forward, 0.15f), dress, Vector3.zero, Quaternion.identity);
                CharObj("Forearm" + side, body, CharLimb(new[] { new Vector3(sx * 0.37f, 0.66f, 0.11f), new Vector3(sx * 0.3f, 0.635f, 0.24f), new Vector3(sx * 0.19f, 0.625f, 0.36f) },
                    0.055f, 0.045f, Vector3.forward, 0.15f), skin, Vector3.zero, Quaternion.identity);
                CharObj("Hand" + side, body, CharHand(new Vector3(sx * 0.16f, 0.63f, 0.39f), -sx, 1.3f), skin, Vector3.zero, Quaternion.identity);
            }
            CharObj("Loaf", body, CharEllipsoid(new Vector3(0.19f, 0.085f, 0.09f), 32, 16, 1f, p => new Vector3(p.x, p.y * (p.y > 0f ? 1.1f : 0.8f), p.z) * (1f + 0.04f * Mathf.Sin(p.x * 30f))),
                crust, new Vector3(0f, 0.66f, 0.44f), Quaternion.identity);
            var scores = new B();
            for (int i = -1; i <= 1; i++)
            {
                float x = i * 0.09f;
                scores.Append(CharLimb(new[] { new Vector3(x - 0.02f, 0.749f, 0.41f), new Vector3(x + 0.02f, 0.751f, 0.47f) }, 0.008f, 0.008f, Vector3.up, 0.25f, -1f, 10, 8),
                    Matrix4x4.identity, Color.white);
            }
            CharObj("LoafScore", body, scores, flour, Vector3.zero, Quaternion.identity, false);

            // Head: rosy round face, kind eyes, auburn hair swept back into a bun, tall pleated baker's hat.
            var hs = new CharHead { C = new Vector3(0f, 0.14f, 0f), R = new Vector3(0.225f, 0.215f, 0.212f), Jaw = 0.06f, Chin = 0.015f, Cheek = 0.022f, CheekY = -0.28f, Back = 0.02f };
            var st = PeopleStyle(m, CharIrisMat("VillagerIrisBrown", new Color(0.42f, 0.26f, 0.15f)), hair);
            st.EyeX = 0.082f; st.EyeY = 0f; st.EyeA = 0.04f; st.EyeB = 0.046f; st.EyeDepth = 0.01f; st.EyeRoll = -3f;
            st.IrisW = 0.7f; st.IrisH = 0.72f; st.LashW = 0.0045f; st.LashFlick = 0.009f;
            st.BrowY = 0.075f; st.BrowIn = 0.035f; st.BrowOut = 0.12f; st.BrowW = 0.008f; st.BrowArch = 0.016f; st.BrowThick = 0.003f;
            st.MouthY = -0.105f; st.MouthScale = 1f;
            var head = PeopleHead(body, new Vector3(0f, 0.98f, 0.02f), hs, st, skin, v, "Smile",
                new Vector3(0.03f, 0.026f, 0.028f), new Vector2(0f, -0.05f), null, new Vector3(0.028f, 0.046f, 0.036f));
            PeopleBlush(head, hs, blush, 0.115f, -0.06f, new Vector2(0.034f, 0.02f));

            CharObj("Hair", head, CharHairCap(hs, 0.6f, 0f, -0.45f, 0.026f, 6, 0.01f), hair, Vector3.zero, Quaternion.identity);
            var swoops = new B();
            foreach (float sx in new[] { -1f, 1f })
                swoops.Append(CharLock(hs, new[] { new Vector3(sx * 0.15f, 0.9f, 0.35f), new Vector3(sx * 0.6f, 0.62f, 0.45f), new Vector3(sx * 0.88f, 0.3f, 0.25f), new Vector3(sx * 0.9f, 0f, -0.1f) },
                    new[] { 0.02f, 0.022f, 0.02f, 0.015f }, 0.09f, 0.025f, 22), Matrix4x4.identity, Color.white);
            swoops.Append(CharEllipsoid(new Vector3(0.1f, 0.095f, 0.09f), 24, 16, 1f, p => p * (1f + 0.05f * Mathf.Sin(Mathf.Atan2(p.y, p.x) * 5f))),
                Matrix4x4.Translate(hs.C + new Vector3(0f, 0f, -0.24f)), Color.white);
            CharObj("HairSwoops", head, swoops, hair, Vector3.zero, Quaternion.identity);
            float cy = hs.C.y;
            Vector3[] band = { new Vector3(cy + 0.10f, 0f, 0f), new Vector3(cy + 0.105f, 0.2f, 0.2f), new Vector3(cy + 0.19f, 0.205f, 0.205f), new Vector3(cy + 0.2f, 0f, 0f) };
            CharObj("HatBand", head, CharLathe(band, 40, 18), apron, Vector3.zero, Quaternion.identity);
            Vector3[] puff =
            {
                new Vector3(cy + 0.17f, 0f, 0f), new Vector3(cy + 0.175f, 0.2f, 0.2f), new Vector3(cy + 0.24f, 0.27f, 0.27f), new Vector3(cy + 0.33f, 0.28f, 0.28f),
                new Vector3(cy + 0.4f, 0.22f, 0.22f), new Vector3(cy + 0.43f, 0.1f, 0.1f), new Vector3(cy + 0.435f, 0f, 0f),
            };
            CharObj("HatPuff", head, CharLathe(puff, 60, 42, (th, y) => 1f + 0.06f * Mathf.Pow(Mathf.Abs(Mathf.Sin(th * 5f)), 0.7f) * CharSmooth(cy + 0.19f, cy + 0.24f, y)),
                apron, Vector3.zero, Quaternion.identity);

            v.displayName = "Marigold";
            v.nameColor = new Color(1f, 0.62f, 0.66f);
            v.body = body;
            v.voicePitch = 1.65f;
            v.wanderRadius = 1.8f;
            v.walkSpeed = 0.7f;
            v.idleSeconds = new Vector2(3f, 7f);
            v.breathRate = 0.3f;
            v.breathAmount = 0.035f;
            v.stepBounce = 0.04f;
            v.lines = new[]
            {
                "Oh, Asa, dear! Come here, let me look at you. Too thin. Always too thin.",
                "My bread won't rise since the silence came. Dough needs a song, you know. Everything does.",
                "If you're going north past the meadow, there's something big kneeling in the clearing up there. Grey as old flour, and twice as stubborn.",
                "When it swings that great arm round, don't run. Meet it with your blade - {attack} right as the swing comes, on the beat - and it'll stagger. Same as kneading, really. It's all in the timing.",
            };
            v.linesAfterStone = new[]
            {
                "The stone's singing! And would you believe it, my loaves came up golden this morning. Golden!",
                "Here, take a crust. No arguing. Heroes need crusts.",
                "Now, that grey brute in the north clearing. Remember: when it sweeps, you swing. On the beat. Like kneading.",
            };
            v.linesAfterWarden = new[]
            {
                "The Warden's free! Oh, I could cry into my dough. I won't, mind. Salt's expensive.",
                "Come by later, I'm baking a loaf shaped like your Helix. It's mostly a twisty roll, but don't tell anyone.",
            };
        }
    }
}

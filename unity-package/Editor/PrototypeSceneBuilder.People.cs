using System.Collections.Generic;
using GodsRhythm.Game;
using UnityEngine;
using UnityEngine.Rendering;

namespace GodsRhythm.EditorTools
{
    // Villagers and dialogue: the dialogue box and context prompt systems, and three villagers in and
    // around the village (old Teodor the fisherman, Pip the kid, Marigold the baker), built from chunky
    // toon primitives in the same style as Asa.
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

        /// <summary>A primitive part, local to its parent, with an optional local rotation.</summary>
        private static Transform PeoplePart(Transform parent, PrimitiveType type, string name, Vector3 pos, Vector3 scale, Material mat, Vector3 euler = default)
        {
            var t = Prim(type, name, parent, pos, scale, mat);
            t.localRotation = Quaternion.Euler(euler);
            var r = t.GetComponent<Renderer>();
            if (r != null) r.shadowCastingMode = ShadowCastingMode.On;
            return t;
        }

        /// <summary>Two eyes (white + pupil) and brows; returns the blinkable parts.</summary>
        private static Transform[] PeopleEyes(Transform body, Mats m, float y, float z, float spacing, Vector2 whiteSize, Vector2 pupilSize, Material browMat, float browTilt, float browThick = 0.025f)
        {
            var list = new List<Transform>();
            foreach (float sx in new[] { -1f, 1f })
            {
                string side = sx < 0 ? "L" : "R";
                list.Add(PeoplePart(body, PrimitiveType.Sphere, "EyeWhite" + side, new Vector3(sx * spacing, y, z), new Vector3(whiteSize.x, whiteSize.y, 0.05f), m.EyeWhite));
                list.Add(PeoplePart(body, PrimitiveType.Sphere, "Eye" + side, new Vector3(sx * spacing * 0.98f, y + 0.005f, z + 0.022f), new Vector3(pupilSize.x, pupilSize.y, 0.035f), m.Eye));
                if (browMat != null)
                    PeoplePart(body, PrimitiveType.Cube, "Brow" + side, new Vector3(sx * spacing, y + whiteSize.y * 0.5f + 0.035f, z + 0.005f),
                        new Vector3(whiteSize.x * 0.95f, browThick, 0.025f), browMat, new Vector3(0f, 0f, -sx * browTilt));
            }
            return list.ToArray();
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

            // A slight stoop: the whole body leans forward a touch (the Villager keeps it while animating).
            body.localRotation = Quaternion.Euler(6f, 0f, 0f);

            foreach (float sx in new[] { -1f, 1f })
            {
                string side = sx < 0 ? "L" : "R";
                PeoplePart(body, PrimitiveType.Capsule, "Boot" + side, new Vector3(sx * 0.13f, 0.1f, 0.03f), new Vector3(0.19f, 0.12f, 0.24f), boots, new Vector3(90f, 0f, 0f));
                PeoplePart(body, PrimitiveType.Cylinder, "BootTop" + side, new Vector3(sx * 0.13f, 0.22f, 0f), new Vector3(0.2f, 0.06f, 0.2f), boots);
                PeoplePart(body, PrimitiveType.Capsule, "Leg" + side, new Vector3(sx * 0.13f, 0.34f, 0f), new Vector3(0.17f, 0.16f, 0.17f), trousers);
            }
            // Big barrel chest in a cable-knit sweater, with a ribbed hem and roll collar.
            PeoplePart(body, PrimitiveType.Sphere, "Torso", new Vector3(0f, 0.74f, 0f), new Vector3(0.66f, 0.62f, 0.54f), sweater);
            PeoplePart(body, PrimitiveType.Cylinder, "Hem", new Vector3(0f, 0.5f, 0f), new Vector3(0.6f, 0.06f, 0.5f), ribbing);
            PeoplePart(body, PrimitiveType.Capsule, "Collar", new Vector3(0f, 1.0f, 0f), new Vector3(0.36f, 0.06f, 0.32f), ribbing, new Vector3(0f, 0f, 90f));
            for (int i = -1; i <= 1; i++) // cable-knit stripes down the front
                PeoplePart(body, PrimitiveType.Capsule, "Cable", new Vector3(i * 0.12f, 0.75f, 0.255f), new Vector3(0.05f, 0.2f, 0.04f), ribbing, new Vector3(8f, 0f, 0f));
            foreach (float sx in new[] { -1f, 1f })
            {
                string side = sx < 0 ? "L" : "R";
                PeoplePart(body, PrimitiveType.Sphere, "Shoulder" + side, new Vector3(sx * 0.3f, 0.9f, 0f), Vector3.one * 0.2f, sweater);
                PeoplePart(body, PrimitiveType.Capsule, "Arm" + side, new Vector3(sx * 0.37f, 0.7f, 0.04f), new Vector3(0.15f, 0.2f, 0.15f), sweater, new Vector3(0f, 0f, sx * 10f));
                PeoplePart(body, PrimitiveType.Cylinder, "Cuff" + side, new Vector3(sx * 0.4f, 0.53f, 0.05f), new Vector3(0.15f, 0.04f, 0.15f), ribbing);
                PeoplePart(body, PrimitiveType.Sphere, "Hand" + side, new Vector3(sx * 0.41f, 0.46f, 0.06f), Vector3.one * 0.13f, weathered);
            }

            // Head: weathered face, big ruddy nose, squinting eyes under bushy white brows, a huge beard.
            PeoplePart(body, PrimitiveType.Sphere, "Head", new Vector3(0f, 1.2f, 0.02f), new Vector3(0.44f, 0.44f, 0.42f), weathered);
            foreach (float sx in new[] { -1f, 1f })
                PeoplePart(body, PrimitiveType.Sphere, sx < 0 ? "EarL" : "EarR", new Vector3(sx * 0.22f, 1.2f, 0.01f), new Vector3(0.07f, 0.12f, 0.06f), weathered);
            var eyes = PeopleEyes(body, m, 1.25f, 0.2f, 0.09f, new Vector2(0.09f, 0.06f), new Vector2(0.06f, 0.05f), beard, -12f, 0.05f);
            PeoplePart(body, PrimitiveType.Sphere, "Nose", new Vector3(0f, 1.17f, 0.24f), new Vector3(0.13f, 0.11f, 0.12f), nose);
            PeoplePart(body, PrimitiveType.Sphere, "Beard", new Vector3(0f, 1.02f, 0.13f), new Vector3(0.44f, 0.4f, 0.32f), beard);
            PeoplePart(body, PrimitiveType.Sphere, "BeardTip", new Vector3(0f, 0.86f, 0.2f), new Vector3(0.26f, 0.22f, 0.2f), beard);
            foreach (float sx in new[] { -1f, 1f })
                PeoplePart(body, PrimitiveType.Capsule, sx < 0 ? "MoustacheL" : "MoustacheR", new Vector3(sx * 0.09f, 1.11f, 0.24f), new Vector3(0.07f, 0.1f, 0.07f), beard, new Vector3(0f, 0f, sx * 70f));

            // Sou'wester: a yellow oilskin dome with a wide brim, longer at the back.
            PeoplePart(body, PrimitiveType.Sphere, "HatCrown", new Vector3(0f, 1.38f, -0.02f), new Vector3(0.48f, 0.3f, 0.48f), oilskin);
            PeoplePart(body, PrimitiveType.Cylinder, "HatBrim", new Vector3(0f, 1.33f, -0.05f), new Vector3(0.68f, 0.018f, 0.74f), oilskin, new Vector3(-9f, 0f, 0f));

            // Fishing rod over his right shoulder, with a red float dangling from the tip.
            var rod = new GameObject("Rod").transform;
            rod.SetParent(body, false);
            rod.localPosition = new Vector3(0.41f, 0.47f, 0.08f);
            rod.localRotation = Quaternion.Euler(-35f, 0f, -14f);
            PeoplePart(rod, PrimitiveType.Cylinder, "Pole", new Vector3(0f, 0.9f, 0f), new Vector3(0.035f, 0.95f, 0.035f), m.WoodDark);
            PeoplePart(rod, PrimitiveType.Cylinder, "Reel", new Vector3(0f, 0.18f, 0.04f), new Vector3(0.09f, 0.025f, 0.09f), m.Stone, new Vector3(0f, 0f, 90f));
            PeoplePart(rod, PrimitiveType.Sphere, "Float", new Vector3(0f, 1.82f, 0.08f), Vector3.one * 0.07f, m.Scarf);

            v.displayName = "Old Teodor";
            v.nameColor = new Color(1f, 0.80f, 0.22f);
            v.body = body;
            v.eyes = eyes;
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

            // Short, with a big head: about two thirds of Asa's height.
            foreach (float sx in new[] { -1f, 1f })
            {
                string side = sx < 0 ? "L" : "R";
                PeoplePart(body, PrimitiveType.Sphere, "Shoe" + side, new Vector3(sx * 0.09f, 0.05f, 0.03f), new Vector3(0.13f, 0.1f, 0.18f), shoes);
                PeoplePart(body, PrimitiveType.Capsule, "Leg" + side, new Vector3(sx * 0.09f, 0.17f, 0f), new Vector3(0.09f, 0.1f, 0.09f), m.Skin);
            }
            PeoplePart(body, PrimitiveType.Cylinder, "Shorts", new Vector3(0f, 0.29f, 0f), new Vector3(0.34f, 0.07f, 0.28f), shorts);
            PeoplePart(body, PrimitiveType.Capsule, "Shirt", new Vector3(0f, 0.44f, 0f), new Vector3(0.36f, 0.2f, 0.3f), shirt);
            PeoplePart(body, PrimitiveType.Cylinder, "Stripe", new Vector3(0f, 0.4f, 0f), new Vector3(0.37f, 0.018f, 0.31f), stripe);
            PeoplePart(body, PrimitiveType.Cylinder, "Stripe", new Vector3(0f, 0.48f, 0f), new Vector3(0.36f, 0.018f, 0.3f), stripe);
            foreach (float sx in new[] { -1f, 1f })
            {
                string side = sx < 0 ? "L" : "R";
                PeoplePart(body, PrimitiveType.Sphere, "Sleeve" + side, new Vector3(sx * 0.18f, 0.52f, 0f), Vector3.one * 0.13f, shirt);
                // Arms flung out a little: an excitable kid.
                PeoplePart(body, PrimitiveType.Capsule, "Arm" + side, new Vector3(sx * 0.24f, 0.43f, 0.02f), new Vector3(0.075f, 0.1f, 0.075f), m.Skin, new Vector3(0f, 0f, sx * 28f));
                PeoplePart(body, PrimitiveType.Sphere, "Hand" + side, new Vector3(sx * 0.29f, 0.34f, 0.03f), Vector3.one * 0.085f, m.Skin);
            }

            PeoplePart(body, PrimitiveType.Sphere, "Head", new Vector3(0f, 0.8f, 0f), new Vector3(0.5f, 0.48f, 0.46f), m.Skin);
            PeoplePart(body, PrimitiveType.Sphere, "Nose", new Vector3(0f, 0.77f, 0.23f), new Vector3(0.06f, 0.05f, 0.05f), m.Skin);
            foreach (float sx in new[] { -1f, 1f })
            {
                PeoplePart(body, PrimitiveType.Sphere, sx < 0 ? "EarL" : "EarR", new Vector3(sx * 0.245f, 0.8f, 0f), new Vector3(0.08f, 0.11f, 0.06f), m.Skin);
                PeoplePart(body, PrimitiveType.Sphere, sx < 0 ? "CheekL" : "CheekR", new Vector3(sx * 0.14f, 0.74f, 0.2f), new Vector3(0.08f, 0.045f, 0.03f), blush);
            }
            // Big round eyes.
            var eyes = PeopleEyes(body, m, 0.83f, 0.2f, 0.095f, new Vector2(0.12f, 0.16f), new Vector2(0.075f, 0.11f), ginger, 10f);
            PeoplePart(body, PrimitiveType.Sphere, "Grin", new Vector3(0f, 0.7f, 0.215f), new Vector3(0.1f, 0.035f, 0.03f), m.Eye);

            // Ginger mop and two bunches, under a cap worn backwards.
            PeoplePart(body, PrimitiveType.Sphere, "Hair", new Vector3(0f, 0.88f, -0.05f), new Vector3(0.53f, 0.38f, 0.5f), ginger);
            foreach (float sx in new[] { -1f, 1f })
                PeoplePart(body, PrimitiveType.Sphere, sx < 0 ? "BunchL" : "BunchR", new Vector3(sx * 0.27f, 0.84f, -0.12f), Vector3.one * 0.15f, ginger);
            for (int i = -1; i <= 1; i++)
                PeoplePart(body, PrimitiveType.Sphere, "Fringe", new Vector3(i * 0.1f, 0.99f - Mathf.Abs(i) * 0.02f, 0.17f), new Vector3(0.13f, 0.08f, 0.1f), ginger);
            PeoplePart(body, PrimitiveType.Sphere, "Cap", new Vector3(0f, 1.0f, -0.03f), new Vector3(0.5f, 0.24f, 0.5f), cap);
            PeoplePart(body, PrimitiveType.Cube, "CapBill", new Vector3(0f, 0.95f, -0.29f), new Vector3(0.28f, 0.03f, 0.2f), cap, new Vector3(-12f, 0f, 0f));
            PeoplePart(body, PrimitiveType.Sphere, "CapButton", new Vector3(0f, 1.12f, -0.03f), Vector3.one * 0.05f, stripe);

            // A pinwheel in the right hand, in the Helix colours; it spins faster when the wind is strong.
            var stick = PeoplePart(body, PrimitiveType.Cylinder, "PinwheelStick", new Vector3(0.3f, 0.48f, 0.05f), new Vector3(0.02f, 0.16f, 0.02f), m.Wood);
            var wheel = new GameObject("Pinwheel").transform;
            wheel.SetParent(body, false);
            wheel.localPosition = new Vector3(0.3f, 0.65f, 0.09f);
            Material[] bladeMats = { m.Butterfly[0], m.Butterfly[1], m.Butterfly[2], m.Scarf };
            for (int i = 0; i < 4; i++)
            {
                var blade = PeoplePart(wheel, PrimitiveType.Cube, "Blade", Vector3.zero, new Vector3(0.05f, 0.11f, 0.01f), bladeMats[i], new Vector3(0f, 25f, i * 90f));
                blade.localPosition = blade.localRotation * new Vector3(0f, 0.055f, 0f);
            }
            PeoplePart(wheel, PrimitiveType.Sphere, "Hub", new Vector3(0f, 0f, 0.012f), Vector3.one * 0.03f, stripe);
            stick.name = "PinwheelStick";

            v.displayName = "Pip";
            v.nameColor = new Color(0.45f, 0.78f, 1f);
            v.body = body;
            v.eyes = eyes;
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

            // Round and short: a wide bell of a skirt and a big soft middle.
            foreach (float sx in new[] { -1f, 1f })
                PeoplePart(body, PrimitiveType.Sphere, sx < 0 ? "ShoeL" : "ShoeR", new Vector3(sx * 0.13f, 0.05f, 0.08f), new Vector3(0.15f, 0.1f, 0.2f), shoes);
            PeoplePart(body, PrimitiveType.Cylinder, "Skirt", new Vector3(0f, 0.3f, 0f), new Vector3(0.78f, 0.22f, 0.72f), dress);
            PeoplePart(body, PrimitiveType.Sphere, "Middle", new Vector3(0f, 0.66f, 0f), new Vector3(0.74f, 0.66f, 0.64f), dress);
            // Apron with a pocket and a dusting of flour.
            PeoplePart(body, PrimitiveType.Cube, "Apron", new Vector3(0f, 0.52f, 0.33f), new Vector3(0.46f, 0.58f, 0.04f), apron, new Vector3(-8f, 0f, 0f));
            PeoplePart(body, PrimitiveType.Cube, "ApronBib", new Vector3(0f, 0.86f, 0.3f), new Vector3(0.3f, 0.2f, 0.04f), apron, new Vector3(14f, 0f, 0f));
            PeoplePart(body, PrimitiveType.Cube, "Pocket", new Vector3(0.08f, 0.42f, 0.36f), new Vector3(0.16f, 0.12f, 0.02f), dress, new Vector3(-8f, 0f, 0f));
            PeoplePart(body, PrimitiveType.Cylinder, "ApronTie", new Vector3(0f, 0.72f, 0f), new Vector3(0.7f, 0.025f, 0.62f), apron);
            PeoplePart(body, PrimitiveType.Sphere, "FlourSmudge", new Vector3(-0.12f, 0.64f, 0.36f), new Vector3(0.1f, 0.06f, 0.02f), flour);

            // Arms bent forward, holding a fresh loaf against her apron.
            foreach (float sx in new[] { -1f, 1f })
            {
                string side = sx < 0 ? "L" : "R";
                PeoplePart(body, PrimitiveType.Sphere, "Shoulder" + side, new Vector3(sx * 0.33f, 0.86f, 0f), Vector3.one * 0.2f, dress);
                PeoplePart(body, PrimitiveType.Capsule, "UpperArm" + side, new Vector3(sx * 0.38f, 0.72f, 0.07f), new Vector3(0.16f, 0.15f, 0.16f), dress, new Vector3(-25f, 0f, sx * 12f));
                PeoplePart(body, PrimitiveType.Capsule, "Forearm" + side, new Vector3(sx * 0.27f, 0.62f, 0.27f), new Vector3(0.12f, 0.13f, 0.12f), skin, new Vector3(-75f, sx * -35f, 0f));
                PeoplePart(body, PrimitiveType.Sphere, "Hand" + side, new Vector3(sx * 0.17f, 0.62f, 0.4f), Vector3.one * 0.11f, skin);
            }
            PeoplePart(body, PrimitiveType.Sphere, "Loaf", new Vector3(0f, 0.66f, 0.43f), new Vector3(0.36f, 0.16f, 0.17f), crust);
            for (int i = -1; i <= 1; i++)
                PeoplePart(body, PrimitiveType.Cube, "LoafScore", new Vector3(i * 0.09f, 0.735f, 0.45f), new Vector3(0.025f, 0.012f, 0.1f), flour, new Vector3(0f, 30f, 0f));

            // Head: rosy round face, auburn bun, tall puffy baker's hat.
            PeoplePart(body, PrimitiveType.Sphere, "Head", new Vector3(0f, 1.12f, 0.02f), new Vector3(0.46f, 0.44f, 0.44f), skin);
            PeoplePart(body, PrimitiveType.Sphere, "Chin", new Vector3(0f, 0.98f, 0.06f), new Vector3(0.3f, 0.14f, 0.3f), skin);
            PeoplePart(body, PrimitiveType.Sphere, "Nose", new Vector3(0f, 1.1f, 0.24f), new Vector3(0.08f, 0.07f, 0.07f), skin);
            foreach (float sx in new[] { -1f, 1f })
                PeoplePart(body, PrimitiveType.Sphere, sx < 0 ? "CheekL" : "CheekR", new Vector3(sx * 0.13f, 1.06f, 0.2f), new Vector3(0.1f, 0.06f, 0.03f), blush);
            var eyes = PeopleEyes(body, m, 1.16f, 0.2f, 0.09f, new Vector2(0.1f, 0.11f), new Vector2(0.065f, 0.08f), hair, 8f);
            PeoplePart(body, PrimitiveType.Sphere, "Smile", new Vector3(0f, 1.02f, 0.215f), new Vector3(0.1f, 0.03f, 0.03f), m.Eye);
            PeoplePart(body, PrimitiveType.Sphere, "Hair", new Vector3(0f, 1.18f, -0.06f), new Vector3(0.5f, 0.4f, 0.46f), hair);
            PeoplePart(body, PrimitiveType.Sphere, "Bun", new Vector3(0f, 1.14f, -0.27f), Vector3.one * 0.2f, hair);
            PeoplePart(body, PrimitiveType.Cylinder, "HatBand", new Vector3(0f, 1.34f, -0.01f), new Vector3(0.4f, 0.08f, 0.4f), apron);
            PeoplePart(body, PrimitiveType.Sphere, "HatPuff", new Vector3(0f, 1.52f, -0.02f), new Vector3(0.52f, 0.34f, 0.52f), apron);
            PeoplePart(body, PrimitiveType.Sphere, "HatPuffTop", new Vector3(0.05f, 1.64f, 0f), new Vector3(0.34f, 0.2f, 0.34f), apron);

            v.displayName = "Marigold";
            v.nameColor = new Color(1f, 0.62f, 0.66f);
            v.body = body;
            v.eyes = eyes;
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

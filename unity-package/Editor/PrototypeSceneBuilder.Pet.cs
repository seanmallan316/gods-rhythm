using System.Collections.Generic;
using GodsRhythm.Game;
using UnityEngine;
using B = GodsRhythm.EditorTools.ProceduralMeshes.Builder;

namespace GodsRhythm.EditorTools
{
    // Pet module: Starlight Purr, Asa's cosmic kitten (docs/concept-art/characters/starlight_purr_pet.png), and the
    // starfall crater she is born from in the north woods.
    //
    // She is sculpted with the Char kit as separate, animatable parts under one root, so StarlightPurr.cs can pose her
    // procedurally: Body (torso, haunches and the cream chest ruff), Head (fur with cheek tufts, big glossy eyes with
    // star catch-lights, pink nose, mouth, whiskers, ears with warm glowing insides), four legs (Leg/Knee/Paw pivots,
    // driven by two-bone IK at runtime) and a seven-segment tail ending in a glowing star tuft. Gold sparkle speckles
    // are vertex colours in the fur; the star marks and the brighter sparkles are slightly raised additive glow decals.
    // The model root's name contains "NPC" so BuildLighting shades her materials as a character.
    // Only the body and head cast shadows. She starts hidden (StarlightPurr hides her until she is adopted).
    public static partial class PrototypeSceneBuilder
    {
        static partial void BuildPet(IslandGenerator gen, Transform island, Mats m, GameObject systems);

        // ------------------------------------------------------------------ palette
        private static readonly Color PetNavy = new Color(0.16f, 0.18f, 0.50f, 0f);
        private static readonly Color PetNavyDeep = new Color(0.08f, 0.09f, 0.29f, 0f);
        private static readonly Color PetIndigo = new Color(0.28f, 0.26f, 0.64f, 0f);
        private static readonly Color PetCream = new Color(0.99f, 0.95f, 0.86f, 0f);
        private static readonly Color PetCreamShade = new Color(0.92f, 0.86f, 0.74f, 0f);
        private static readonly Color PetGoldFleck = new Color(1f, 0.83f, 0.42f, 0f);
        private static readonly Color PetGlowGold = new Color(1f, 0.8f, 0.4f, 1f); // glow meshes need alpha 1

        private static int _petTris;

        private sealed class PetMats
        {
            public Material Fur, Eye, Nose, Mouth, Whisker, Star, Sparkle, Ear, Shine, FX, Ground, CraterGlow, Ball;
        }

        static partial void BuildPet(IslandGenerator gen, Transform island, Mats m, GameObject systems)
        {
            _petTris = 0;
            var rng = new System.Random(5150); // own stream: doesn't reshuffle other modules
            var k = PetMakeMaterials();

            // Where the star falls: a clearing in the north woods, north-west of the Grey Warden's arena (4, 28) and
            // away from the cage of silence (10, 29.5) and Pip's walk home (south). PurrStarfall re-checks the spot at
            // runtime (raycasts for open ground) and falls back to the Warden-relative candidates if it is blocked.
            Vector3 site = Ground(gen, island, new Vector3(-3f, 0f, 33f));

            var root = new GameObject("Starlight Purr");
            root.transform.position = site;
            root.transform.rotation = Quaternion.Euler(0f, 160f, 0f);
            var pet = root.AddComponent<StarlightPurr>();
            PetBuildModel(root.transform, pet, rng, k);
            ScRepaint("purr", root.transform); // repainted to its concept sheet (StylisedCreatures.cs); left as built on failure
            pet.sparkleMaterial = k.FX;
            int modelTris = _petTris;

            var crater = PetBuildCrater(site, rng, k);
            var fall = root.AddComponent<PurrStarfall>();
            fall.pet = pet;
            fall.crater = crater.Root;
            fall.craterGlow = crater.Glow;
            fall.starBall = crater.Ball;
            fall.trailMaterial = k.FX;
            fall.fallbackSite = site;

            Debug.Log($"[God's Rhythm] Pet: Starlight Purr built ({modelTris} triangles; crater {_petTris - modelTris}). " +
                      $"The starfall crater waits at {site} (north woods).");
        }

        private static PetMats PetMakeMaterials()
        {
            var k = new PetMats();
            k.Fur = Mats.Toon("PurrFur", Color.white, vertexColor: true);
            Mats.SetColor(k.Fur, "_ShadeColor", new Color(0.62f, 0.6f, 0.84f));
            Mats.SetColor(k.Fur, "_OutlineColor", new Color(0.05f, 0.05f, 0.16f));
            Mats.SetFloat(k.Fur, "_OutlineWidth", 0.9f);
            Mats.SetFloat(k.Fur, "_RimStrength", 0.35f);
            Mats.SetFloat(k.Fur, "_AmbientStrength", 0.3f);

            k.Eye = Mats.Toon("PurrEye", Color.white, vertexColor: true, outline: false);
            Mats.SetColor(k.Eye, "_ShadeColor", new Color(0.75f, 0.78f, 0.95f));
            Mats.SetColor(k.Eye, "_SpecColor", new Color(0.85f, 0.9f, 1f));
            Mats.SetFloat(k.Eye, "_SpecSize", 0.035f);

            k.Nose = Mats.Toon("PurrNose", new Color(0.97f, 0.6f, 0.66f), outline: false);
            k.Mouth = Mats.Toon("PurrMouth", new Color(0.42f, 0.22f, 0.28f), outline: false);
            k.Whisker = Mats.Toon("PurrWhisker", new Color(0.98f, 0.96f, 0.9f), outline: false);

            // Additive glows, kept low (no bloom blobs): StarlightPurr raises them a little at night.
            k.Star = CreatureGlowMaterial("PurrStarGlow", new Color(1f, 0.8f, 0.4f), 1.35f, 0.1f, 1.4f);
            Mats.SetFloat(k.Star, "_FresnelStrength", 0f);
            k.Sparkle = CreatureGlowMaterial("PurrSparkleGlow", new Color(1f, 0.88f, 0.55f), 1.3f, 0.35f, 2.6f);
            Mats.SetFloat(k.Sparkle, "_FresnelStrength", 0f);
            k.Ear = CreatureGlowMaterial("PurrEarGlow", new Color(1f, 0.64f, 0.32f), 1.1f, 0.05f, 1.1f);
            Mats.SetFloat(k.Ear, "_FresnelStrength", 0f);
            k.Shine = CreatureGlowMaterial("PurrEyeShine", Color.white, 0.85f, 0f, 1f);
            Mats.SetFloat(k.Shine, "_FresnelStrength", 0f);
            // Particles and the shooting star's trail (StarlightPurr adds a soft star texture at runtime).
            k.FX = CreatureGlowMaterial("PurrFXGlow", Color.white, 1f, 0f, 1f);
            Mats.SetFloat(k.FX, "_FresnelStrength", 0f);

            k.Ground = Mats.Toon("PurrCraterGround", Color.white, vertexColor: true, outline: false);
            Mats.SetColor(k.Ground, "_ShadeColor", new Color(0.62f, 0.62f, 0.78f));
            k.CraterGlow = CreatureGlowMaterial("PurrCraterGlow", new Color(1f, 0.8f, 0.42f), 1.1f, 0.25f, 2.2f);
            Mats.SetFloat(k.CraterGlow, "_FresnelStrength", 0f);
            k.Ball = CreatureGlowMaterial("PurrStarBall", new Color(1f, 0.86f, 0.58f), 0.95f, 0.18f, 3f);
            Mats.SetColor(k.Ball, "_FresnelColor", new Color(1f, 0.8f, 0.45f));
            Mats.SetFloat(k.Ball, "_FresnelStrength", 0.6f);
            return k;
        }

        // ================================================================== the kitten

        private static void PetBuildModel(Transform root, StarlightPurr pet, System.Random rng, PetMats k)
        {
            var id = Quaternion.identity;
            var glows = new List<Renderer>();

            // "NPC" in the name: BuildLighting / Optimize treat everything below as a character.
            var model = new GameObject("Pet NPC Model").transform;
            model.SetParent(root, false);
            var body = new GameObject("Body").transform;
            body.SetParent(model, false);
            body.localPosition = new Vector3(0f, 0.135f, 0f);

            // ---------------------------------------------------------- torso, haunches, chest ruff
            var torso = new PetBlob
            {
                C = Vector3.zero, R = new Vector3(0.064f, 0.066f, 0.152f), Axis = 2,
                Tuft = 0.07f, TuftWidth = 0.92f, TuftDirs = PetTufts(rng, 30, null),
            };
            torso.Extra = d => 0.010f * PetBump(d, new Vector3(0f, -0.45f, 0.9f), 0.55f)   // a deep chest
                             - 0.006f * PetBump(d, new Vector3(0f, -0.8f, -0.6f), 0.6f)    // tucked belly
                             + 0.004f * PetBump(d, new Vector3(0f, 0.9f, 0.4f), 0.5f);     // shoulders
            System.Func<Vector3, float> torsoCream = d => Mathf.Clamp01(PetBump(d, new Vector3(0f, -0.25f, 1f), 0.5f) * 1.2f +
                                                                        PetBump(d, new Vector3(0f, -1f, 0.1f), 0.45f) * 0.9f);
            var fur = PetSurface(torso, 40, 26, (p, d) => PetFur(p, torsoCream(d), 1));

            var haunch = new PetBlob[2];
            for (int s = 0; s < 2; s++)
            {
                float side = s == 0 ? -1f : 1f;
                haunch[s] = new PetBlob
                {
                    C = new Vector3(0.045f * side, -0.012f, -0.085f), R = new Vector3(0.04f, 0.056f, 0.062f), Axis = 1,
                    Tuft = 0.08f, TuftWidth = 0.9f, TuftDirs = PetTufts(rng, 12, null),
                };
                int salt = 2 + s;
                fur.Append(PetSurface(haunch[s], 18, 12,(p, d) => PetFur(p, PetBump(d, new Vector3(0f, -1f, 0.4f), 0.35f) * 0.6f, salt)),
                    Matrix4x4.identity, Color.white);
            }

            var ruff = new PetBlob
            {
                C = new Vector3(0f, 0.028f, 0.105f), R = new Vector3(0.058f, 0.06f, 0.042f), Axis = 2,
                Tuft = 0.15f, TuftWidth = 0.88f, TuftDirs = PetTufts(rng, 22, d => d.z > -0.2f),
            };
            fur.Append(PetSurface(ruff, 30, 10,(p, d) => PetFur(p, 1f, 4)), Matrix4x4.identity, Color.white);
            PetObj("Fur Body", body, fur, k.Fur, Vector3.zero, id, true);

            // Star marks: the big chest star on the ruff, stars on the back, flanks and haunches.
            var stars = new B();
            stars.Append(PetStarDecal(ruff, new Vector3(0f, -0.05f, 1f), 0.027f, 0.0032f, Mathf.PI * 0.5f, 60), Matrix4x4.identity, Color.white);
            stars.Append(PetStarDecal(torso, new Vector3(0.22f, 1f, -0.25f), 0.016f, 0.0024f, 1.9f, 44), Matrix4x4.identity, Color.white);
            stars.Append(PetStarDecal(torso, new Vector3(-0.3f, 1f, 0.22f), 0.013f, 0.0022f, 1.2f, 44), Matrix4x4.identity, Color.white);
            stars.Append(PetStarDecal(torso, new Vector3(0.95f, 0.3f, 0.3f), 0.014f, 0.0022f, 0.6f, 44), Matrix4x4.identity, Color.white);
            stars.Append(PetStarDecal(torso, new Vector3(-0.95f, 0.15f, 0.12f), 0.012f, 0.0022f, 2.2f, 40), Matrix4x4.identity, Color.white);
            stars.Append(PetStarDecal(haunch[0], new Vector3(-1f, 0.25f, -0.1f), 0.019f, 0.0026f, 1.57f, 48), Matrix4x4.identity, Color.white);
            stars.Append(PetStarDecal(haunch[1], new Vector3(1f, 0.2f, 0.05f), 0.017f, 0.0026f, 1.3f, 48), Matrix4x4.identity, Color.white);
            glows.Add(PetObj("Star Marks", body, stars, k.Star, Vector3.zero, id, false).GetComponent<Renderer>());

            var sparks = new B();
            PetDots(sparks, torso, rng, 36,d => torsoCream(d) < 0.25f && d.y > -0.4f, 0.0024f);
            PetDots(sparks, haunch[0], rng, 8, d => d.x < 0.2f && d.y > -0.3f, 0.0024f);
            PetDots(sparks, haunch[1], rng, 8, d => d.x > -0.2f && d.y > -0.3f, 0.0024f);
            PetDots(sparks, ruff, rng, 6, d => d.z > 0.3f, 0.002f);
            glows.Add(PetObj("Sparkles", body, sparks, k.Sparkle, Vector3.zero, id, false).GetComponent<Renderer>());

            // ---------------------------------------------------------- head
            var head = new GameObject("Head").transform;
            head.SetParent(body, false);
            head.localPosition = new Vector3(0f, 0.058f, 0.118f);
            var headTufts = new List<Vector3>();
            for (int s = -1; s <= 1; s += 2)
            {
                headTufts.Add(new Vector3(0.9f * s, -0.25f, 0.25f).normalized);   // cheek fluff
                headTufts.Add(new Vector3(0.95f * s, -0.05f, -0.05f).normalized);
                headTufts.Add(new Vector3(0.8f * s, -0.5f, 0f).normalized);
                headTufts.Add(new Vector3(0.85f * s, 0.15f, -0.3f).normalized);
            }
            headTufts.Add(new Vector3(0.2f, 1f, 0f).normalized);                    // a soft crown
            headTufts.Add(new Vector3(-0.2f, 1f, -0.2f).normalized);
            headTufts.Add(new Vector3(0f, 0.9f, -0.5f).normalized);
            var hb = new PetBlob
            {
                C = new Vector3(0f, 0.046f, 0.036f), R = new Vector3(0.075f, 0.064f, 0.065f), Axis = 0,
                Tuft = 0.12f, TuftWidth = 0.9f, TuftDirs = headTufts.ToArray(),
            };
            hb.Extra = d => 0.008f * PetBump(d, new Vector3(0f, -0.45f, 0.9f), 0.32f)    // the muzzle
                          - 0.004f * PetBump(d, new Vector3(0f, 0.55f, 0.83f), 0.4f);    // a flatter forehead
            System.Func<Vector3, float> headCream = d =>
            {
                float face = CharSmooth(0.1f, 0.45f, d.z) * CharSmooth(0.22f, -0.05f, d.y);
                float cheeks = CharSmooth(0.55f, 0.85f, Mathf.Abs(d.x)) * CharSmooth(0.05f, -0.35f, d.y);
                float chin = CharSmooth(-0.4f, -0.75f, d.y) * CharSmooth(-0.2f, 0.3f, d.z);
                return Mathf.Clamp01(Mathf.Max(face, Mathf.Max(cheeks, chin)));
            };
            var hf = PetSurface(hb, 36, 24,(p, d) => PetFur(p, headCream(d), 7));
            for (int s = -1; s <= 1; s += 2)
            {
                // Whisker pads either side of the nose.
                Vector3 pd = new Vector3(0.2f * s, -0.38f, 0.9f).normalized;
                Vector3 ps = hb.SurfaceAt(pd), pn = hb.NormalAt(pd);
                var pad = CharEllipsoid(new Vector3(0.0135f, 0.0105f, 0.009f), 16, 10, 1f, null, (u, v) => PetCream);
                hf.Append(pad, Matrix4x4.TRS(ps - pn * 0.0055f, Quaternion.LookRotation(pn, Vector3.up), Vector3.one), Color.white);
            }
            PetObj("Fur Head", head, hf, k.Fur, Vector3.zero, id, true);

            // Nose: a soft pink rounded triangle.
            Vector3 nd = new Vector3(0f, -0.15f, 1f).normalized;
            Vector3 ns = hb.SurfaceAt(nd), nn = hb.NormalAt(nd);
            var nose = CharEllipsoid(new Vector3(0.0085f, 0.0062f, 0.0058f), 14, 10, 1f,
                p => new Vector3(p.x * (1f + Mathf.Clamp(p.y / 0.0062f, -1f, 1f) * 0.35f), p.y, p.z), (u, v) => new Color(1f, 1f, 1f, 0f));
            PetObj("Nose", head, nose, k.Nose, ns + nn * 0.0015f, Quaternion.LookRotation(nn, Vector3.up), false);

            // Mouth: a small "w" under the nose, laid on the muzzle.
            Vector3 t1 = Vector3.Cross(Vector3.up, nn).normalized;
            Vector3 t2 = Vector3.Cross(nn, t1).normalized;
            System.Func<float, float, Vector3> onFace = (x, y) =>
            {
                Vector3 q = hb.Project(ns + t1 * x + t2 * y);
                return q + hb.NormalAt(q - hb.C) * 0.0034f;
            };
            var mouth = new B();
            mouth.Append(PetLine(new[] { onFace(0f, -0.0045f), onFace(0f, -0.0075f), onFace(0f, -0.0104f) }, nn, 0.00105f), Matrix4x4.identity, Color.white);
            for (int s = -1; s <= 1; s += 2)
                mouth.Append(PetLine(new[] { onFace(0f, -0.0104f), onFace(0.0045f * s, -0.0137f), onFace(0.0095f * s, -0.013f), onFace(0.0128f * s, -0.0099f) }, nn, 0.00105f),
                    Matrix4x4.identity, Color.white);
            PetObj("Mouth", head, mouth, k.Mouth, Vector3.zero, id, false);

            // Whiskers: three a side, fanned and drooping a little, with rounded tips.
            var wh = new B();
            for (int s = -1; s <= 1; s += 2)
                for (int i = 0; i < 3; i++)
                {
                    Vector3 r0 = onFace(0.016f * s, -0.0095f + i * 0.0032f);
                    Vector3 outDir = (t1 * s + nn * 0.25f).normalized;
                    float lift = (1 - i) * -0.35f + 0.1f;
                    Vector3 p1 = r0 + outDir * 0.03f + t2 * (lift * 0.012f);
                    Vector3 p2 = r0 + outDir * 0.064f + t2 * (lift * 0.022f - 0.008f) - nn * 0.012f;
                    wh.Append(CharTube(new[] { r0, p1, p2 }, CharFill(t2, 3), v => Mathf.Lerp(0.0009f, 0.00035f, v) * CharCapEnd(v, 0.15f),
                        v => Mathf.Lerp(0.0009f, 0.00035f, v) * CharCapEnd(v, 0.15f), 10, 5), Matrix4x4.identity, Color.white);
                }
            PetObj("Whiskers", head, wh, k.Whisker, Vector3.zero, id, false);

            // Eyes: huge glossy deep-blue irises with a four-point star catch-light (a soft unlit white, no halo).
            var eyes = new Transform[2];
            for (int s = 0; s < 2; s++)
            {
                float side = s == 0 ? -1f : 1f;
                Vector3 ed = new Vector3(0.42f * side, 0.06f, 0.9f).normalized;
                Vector3 es = hb.SurfaceAt(ed), en = hb.NormalAt(ed);
                var eye = new GameObject(s == 0 ? "EyeL" : "EyeR").transform;
                eye.SetParent(head, false);
                eye.localPosition = es - en * 0.005f;
                eye.localRotation = Quaternion.LookRotation(en, Vector3.up);
                eyes[s] = eye;

                var ball = CharEllipsoid(new Vector3(0.021f, 0.025f, 0.0115f), 24, 16, 1f,null, (u, v) =>
                {
                    float th = u * Mathf.PI * 2f, ph = v * Mathf.PI;
                    return PetIrisColour(Mathf.Sin(ph) * Mathf.Cos(th), -Mathf.Cos(ph), Mathf.Sin(ph) * Mathf.Sin(th));
                });
                var lidPts = new Vector3[7];
                for (int i = 0; i < 7; i++)
                {
                    float a = Mathf.Lerp(0.12f, 0.88f, i / 6f) * Mathf.PI;
                    lidPts[i] = new Vector3(Mathf.Cos(a) * 0.0215f * 0.93f, Mathf.Sin(a) * 0.0255f * 0.93f + 0.0006f, 0.0058f);
                }
                ball.Append(CharTube(lidPts, CharFill(Vector3.forward, 7), v => 0.0019f * CharCap(v, 0.2f), v => 0.0012f * CharCap(v, 0.2f), 18, 6,
                    false, (u, v) => PetNavyDeep), Matrix4x4.identity, Color.white);
                PetObj("EyeBall", eye, ball, k.Eye, Vector3.zero, id, false);

                var shine = new B();
                Vector3 sp = new Vector3(0.0072f, 0.0098f, 0f);
                sp.z = PetEyeZ(sp.x, sp.y) + 0.0005f;
                shine.Append(PetFlatStar(sp, Vector3.right, Vector3.up, 0.0062f, 4, 0.22f, 3f, 0.0005f, 32, Color.white), Matrix4x4.identity, Color.white);
                Vector3 dp = new Vector3(-0.0062f, -0.0085f, 0f);
                dp.z = PetEyeZ(dp.x, dp.y) + 0.0005f;
                shine.Append(CharEllipsoid(new Vector3(0.0022f, 0.0022f, 0.0006f), 10, 6, 1f, null, (u, v) => Color.white), Matrix4x4.Translate(dp), Color.white);
                PetObj("EyeShine", eye, shine, k.Shine, Vector3.zero, id, false);
            }

            // Ears: big soft cones with a warm glowing inside and a cream tuft at the base.
            var ears = new Transform[2];
            var earKeys = new[]
            {
                new Vector3(0f, 0f, 0f), new Vector3(0.002f, 0.02f, 0.01f), new Vector3(0.012f, 0.027f, 0.0125f), new Vector3(0.03f, 0.021f, 0.0105f),
                new Vector3(0.046f, 0.012f, 0.0075f), new Vector3(0.057f, 0.005f, 0.0042f), new Vector3(0.0615f, 0.0005f, 0.0005f),
            };
            var innerKeys = new[]
            {
                new Vector3(0.005f, 0f, 0f), new Vector3(0.007f, 0.012f, 0.0022f), new Vector3(0.016f, 0.0185f, 0.0026f), new Vector3(0.031f, 0.0145f, 0.0024f),
                new Vector3(0.045f, 0.0075f, 0.002f), new Vector3(0.052f, 0.002f, 0.0012f), new Vector3(0.054f, 0f, 0f),
            };
            for (int s = 0; s < 2; s++)
            {
                float side = s == 0 ? -1f : 1f;
                Vector3 ad = new Vector3(0.55f * side, 0.8f, 0.05f).normalized;
                Vector3 aS = hb.SurfaceAt(ad), aN = hb.NormalAt(ad);
                var ear = new GameObject(s == 0 ? "EarL" : "EarR").transform;
                ear.SetParent(head, false);
                ear.localPosition = aS - aN * 0.009f;
                Vector3 up = Vector3.Lerp(aN, Vector3.up, 0.4f).normalized;
                Vector3 fwd = new Vector3(0.22f * side, 0f, 1f);
                fwd = (fwd - up * Vector3.Dot(fwd, up)).normalized;
                ear.localRotation = Quaternion.LookRotation(fwd, up);
                ears[s] = ear;

                int salt = 50 + s;
                var outer = PetLathe(earKeys, 18, 12, null, null);
                PetRecolour(outer, p => PetFur(p * 1.7f, 0f, salt));
                var tuft = new PetBlob
                {
                    C = new Vector3(0f, 0.013f, 0.011f), R = new Vector3(0.011f, 0.015f, 0.0065f), Axis = 1,
                    Tuft = 0.25f, TuftWidth = 0.85f, TuftDirs = PetTufts(rng, 6, d => d.z > -0.2f),
                };
                outer.Append(PetSurface(tuft, 14, 10, (p, d) => PetFur(p, 1f, salt)), Matrix4x4.identity, Color.white);
                PetObj("Fur Ear", ear, outer, k.Fur, Vector3.zero, id, false);

                var inner = PetLathe(innerKeys, 18, 10, (u, v) =>
                {
                    float y = CharSpline(innerKeys, v).x;
                    return new Vector3(0f, 0f, Mathf.Lerp(0.0108f, 0.0035f, Mathf.Clamp01((y - 0.01f) / 0.045f)));
                }, (u, v) =>
                {
                    float b = 0.55f + 0.6f * (1f - v);
                    return new Color(1f * b, 0.66f * b, 0.34f * b, 1f);
                });
                glows.Add(PetObj("Ear Glow", ear, inner, k.Ear, Vector3.zero, id, false).GetComponent<Renderer>());
            }

            // A little star on the forehead and sparkles over the crown.
            var headStars = new B();
            headStars.Append(PetStarDecal(hb, new Vector3(0f, 0.75f, 0.66f), 0.0085f, 0.002f, Mathf.PI * 0.5f, 40), Matrix4x4.identity, Color.white);
            glows.Add(PetObj("Head Stars", head, headStars, k.Star, Vector3.zero, id, false).GetComponent<Renderer>());
            var headSparks = new B();
            PetDots(headSparks, hb, rng, 16, d => headCream(d) < 0.2f && d.y > 0.1f, 0.0021f);
            glows.Add(PetObj("Head Sparkles", head, headSparks, k.Sparkle, Vector3.zero, id, false).GetComponent<Renderer>());

            // ---------------------------------------------------------- legs (Leg = shoulder / hip, Knee, Paw pivots)
            string[] ln = { "FL", "FR", "BL", "BR" };
            var legs = new Transform[4];
            var knees = new Transform[4];
            var paws = new Transform[4];
            for (int i = 0; i < 4; i++)
            {
                bool front = i < 2;
                float side = i % 2 == 0 ? -1f : 1f;
                Vector3 pivot = front ? new Vector3(0.036f * side, -0.016f, 0.09f) : new Vector3(0.044f * side, -0.008f, -0.095f);
                float l1 = 0.064f, l2 = front ? 0.056f : 0.068f;
                var leg = new GameObject("Leg" + ln[i]).transform;
                leg.SetParent(body, false);
                leg.localPosition = pivot;
                var knee = new GameObject("Knee" + ln[i]).transform;
                knee.SetParent(leg, false);
                knee.localPosition = new Vector3(0f, -l1, 0f);
                var paw = new GameObject("Paw" + ln[i]).transform;
                paw.SetParent(knee, false);
                paw.localPosition = new Vector3(0f, -l2, 0f);
                legs[i] = leg; knees[i] = knee; paws[i] = paw;

                int salt = 20 + i;
                PetObj("Fur Upper " + ln[i], leg, PetLimb(new Vector3(0f, 0.012f, 0f), new Vector3(0f, -l1, 0f), front ? 0.021f : 0.024f,
                    front ? 0.016f : 0.017f, v => 0f, salt), k.Fur, Vector3.zero, id, false);
                PetObj("Fur Lower " + ln[i], knee, PetLimb(new Vector3(0f, 0.006f, 0f), new Vector3(0f, -l2 - 0.002f, 0f), front ? 0.0155f : 0.016f,
                    front ? 0.013f : 0.0125f, v => CharSmooth(0.45f, 0.85f, v), salt), k.Fur, Vector3.zero, id, false);
                var pawBlob = new PetBlob
                {
                    C = new Vector3(0f, -0.004f, 0.009f), R = new Vector3(0.0175f, 0.0115f, front ? 0.022f : 0.025f), Axis = 1,
                    Tuft = 0.05f, TuftWidth = 0.85f,
                    TuftDirs = new[] { new Vector3(-0.4f, 0.2f, 1f).normalized, new Vector3(0f, 0.25f, 1f).normalized, new Vector3(0.4f, 0.2f, 1f).normalized },
                };
                pawBlob.Extra = d => -0.004f * Mathf.Max(0f, -d.y); // a flat soft sole
                PetObj("Fur Paw " + ln[i], paw, PetSurface(pawBlob, 16, 10,(p, d) => PetFur(p, 1f, salt)), k.Fur, Vector3.zero, id, false);
            }

            // ---------------------------------------------------------- tail: seven chained segments and the star tuft
            const int Segs = 7;
            const float Seg = 0.05f;
            float[] radius = { 0.02f, 0.021f, 0.022f, 0.023f, 0.025f, 0.027f, 0.028f };
            var tail = new Transform[Segs];
            Transform parent = body;
            for (int i = 0; i < Segs; i++)
            {
                var t = new GameObject("Tail" + i).transform;
                t.SetParent(parent, false);
                t.localPosition = i == 0 ? new Vector3(0f, 0.032f, -0.142f) : new Vector3(0f, 0f, -Seg);
                tail[i] = t;
                parent = t;

                var blob = new PetBlob
                {
                    C = new Vector3(0f, 0f, -Seg * 0.5f), R = new Vector3(radius[i], radius[i] * 0.95f, Seg * 0.68f), Axis = 2,
                    Tuft = 0.1f, TuftWidth = 0.88f, TuftDirs = PetTufts(rng, 7, d => Mathf.Abs(d.z) < 0.8f),
                };
                float cream = i >= 5 ? (i - 4) * 0.18f : 0f;
                int salt = 30 + i;
                Vector3 shift = new Vector3(0f, 0f, -i * Seg);
                PetObj("Fur Tail " + i, t, PetSurface(blob, 16, 10,(p, d) => PetFur(p + shift, cream, salt)), k.Fur, Vector3.zero, id, false);

                var ts = new B();
                PetDots(ts, blob, rng, 3, d => d.y > -0.2f, 0.0022f);
                if (i == 2 || i == 4)
                    ts.Append(PetStarDecal(blob, new Vector3(i == 2 ? 0.7f : -0.7f, 0.7f, 0f), 0.011f, 0.002f, 0.4f * i, 40), Matrix4x4.identity, Color.white);
                glows.Add(PetObj("Tail Stars " + i, t, ts, k.Star, Vector3.zero, id, false).GetComponent<Renderer>());
            }
            var tip = new GameObject("TailTip").transform;
            tip.SetParent(tail[Segs - 1], false);
            tip.localPosition = new Vector3(0f, 0f, -Seg);
            var tuftBlob = new PetBlob
            {
                C = new Vector3(0f, 0f, -0.012f), R = new Vector3(0.032f, 0.032f, 0.034f), Axis = 2,
                Tuft = 0.22f, TuftWidth = 0.86f, TuftDirs = PetTufts(rng, 14, d => d.z < 0.5f),
            };
            PetObj("Fur Tail Tuft", tip, PetSurface(tuftBlob, 22, 14, (p, d) =>
            {
                var c = Color.Lerp(PetFur(p, 1f, 40), PetGoldFleck, 0.35f);
                c.a = 0f;
                return c;
            }), k.Fur, Vector3.zero, id, false);
            var tipStar = new B();
            Vector3 sc = new Vector3(0f, 0f, -0.03f);
            tipStar.Append(PetFlatStar(sc, Vector3.forward, Vector3.up, 0.046f, 5, 0.42f, 2.2f, 0.008f, 50, PetGlowGold), Matrix4x4.identity, Color.white);
            tipStar.Append(PetFlatStar(sc, Vector3.right, Vector3.forward, 0.04f, 5, 0.42f, 2.2f, 0.007f, 46, PetGlowGold), Matrix4x4.identity, Color.white);
            glows.Add(PetObj("Tail Star", tip, tipStar, k.Star, Vector3.zero, id, false).GetComponent<Renderer>());

            // ---------------------------------------------------------- hand the rig to the runtime
            pet.model = model;
            pet.body = body;
            pet.head = head;
            pet.earL = ears[0];
            pet.earR = ears[1];
            pet.eyeL = eyes[0];
            pet.eyeR = eyes[1];
            pet.legs = legs;
            pet.knees = knees;
            pet.paws = paws;
            pet.tail = tail;
            pet.tailTip = tip;
            pet.glowRenderers = glows.ToArray();
        }

        // ================================================================== the starfall crater

        private struct PetCraterParts
        {
            public GameObject Root;
            public Transform Glow, Ball;
        }

        private static PetCraterParts PetBuildCrater(Vector3 site, System.Random rng, PetMats k)
        {
            var id = Quaternion.identity;
            var go = new GameObject("Starfall Crater");
            go.transform.position = site;

            // A soft scorched dip with a raised rim, sinking into the grass at its edge.
            System.Func<float, float, float> H = (r, a) =>
                -0.055f * (1f - CharSmooth(0f, 0.55f, r)) +
                0.085f * Mathf.Exp(-((r - 0.72f) / 0.2f) * ((r - 0.72f) / 0.2f)) * (1f + 0.15f * Mathf.Sin(a * 5f + 1.3f)) -
                0.03f * CharSmooth(1.1f, 1.5f, r);
            var ground = PetPolar(1.5f, 12, 40, H, 0f, (r, a, p) =>
            {
                Color scorch = new Color(0.12f, 0.11f, 0.2f, 0f), soil = new Color(0.33f, 0.27f, 0.22f, 0f), grass = new Color(0.3f, 0.42f, 0.2f, 0f);
                Color c = Color.Lerp(scorch, soil, CharSmooth(0.3f, 0.7f, r));
                c = Color.Lerp(c, grass, CharSmooth(0.95f, 1.35f, r));
                if (r < 0.9f && PetHash(p, 0.03f, 77) > 0.93f) c = Color.Lerp(c, PetGoldFleck, 0.8f);
                c.a = 0f;
                return c;
            });
            PetObj("Crater Ground", go.transform, ground, k.Ground, Vector3.zero, id, false);

            // The glow: a soft disc in the dip (fading to nothing at its edge) and a few rounded embers on the rim.
            var glow = PetPolar(0.8f, 8, 32, H, 0.012f, (r, a, p) =>
            {
                float f = 1f - r / 0.8f;
                f *= f;
                return new Color(1f * f, 0.8f * f, 0.42f * f, 1f);
            });
            for (int i = 0; i < 7; i++)
            {
                float a = i / 7f * Mathf.PI * 2f + (float)rng.NextDouble() * 0.5f;
                float r = 0.55f + (float)rng.NextDouble() * 0.3f;
                var ember = CharEllipsoid(new Vector3(0.028f, 0.02f, 0.026f), 10, 7, 1f, null, (u, v) => PetGlowGold);
                glow.Append(ember, Matrix4x4.TRS(new Vector3(Mathf.Cos(a) * r, H(r, a) + 0.01f, Mathf.Sin(a) * r), Quaternion.Euler(0f, a * 57f, 0f), Vector3.one), Color.white);
            }
            var glowT = PetObj("Crater Glow", go.transform, glow, k.CraterGlow, Vector3.zero, id, false);

            // The ball of starlight the kitten uncurls from.
            var ballPivot = new GameObject("Star Ball").transform;
            ballPivot.SetParent(go.transform, false);
            ballPivot.localPosition = new Vector3(0f, 0.2f, 0f);
            PetObj("Star Ball Glow", ballPivot, CharEllipsoid(new Vector3(0.13f, 0.12f, 0.13f), 24, 16, 1f, null, (u, v) => new Color(1f, 1f, 1f, 1f)),
                k.Ball, Vector3.zero, id, false);

            go.SetActive(false); // PurrStarfall shows it when the star falls
            return new PetCraterParts { Root = go, Glow = glowT, Ball = ballPivot };
        }

        // ================================================================== kit

        /// <summary>A star-shaped (radial) blob: an ellipsoid with soft rounded fur tufts and optional extra bulges. Its
        /// surface can be sampled by direction, so decals and dots project straight onto it.</summary>
        private sealed class PetBlob
        {
            public Vector3 C, R;
            public int Axis = 1;          // pole axis: 0 = x, 1 = y, 2 = z
            public float Tuft;            // tuft height (fraction of the radius)
            public float TuftWidth = 0.9f; // cos of a tuft's angular radius
            public Vector3[] TuftDirs;
            public System.Func<Vector3, float> Extra;

            public Vector3 Dir(float u, float v)
            {
                float th = u * Mathf.PI * 2f, ph = Mathf.Clamp01(v) * Mathf.PI;
                float a = -Mathf.Cos(ph), s = Mathf.Sin(ph);
                float b = s * Mathf.Cos(th), c = s * Mathf.Sin(th);
                switch (Axis)
                {
                    case 0: return new Vector3(a, b, c);
                    case 2: return new Vector3(b, c, a);
                    default: return new Vector3(b, a, c);
                }
            }

            public float Radius(Vector3 d)
            {
                float k = (d.x / R.x) * (d.x / R.x) + (d.y / R.y) * (d.y / R.y) + (d.z / R.z) * (d.z / R.z);
                float r = 1f / Mathf.Sqrt(Mathf.Max(k, 1e-8f));
                if (Tuft > 0f && TuftDirs != null)
                {
                    float t = 0f;
                    for (int i = 0; i < TuftDirs.Length; i++)
                    {
                        float x = (Vector3.Dot(d, TuftDirs[i]) - TuftWidth) / (1f - TuftWidth);
                        if (x > 0f) { x = Mathf.Min(x, 1f); t += x * x * (3f - 2f * x); }
                    }
                    r *= 1f + Tuft * Mathf.Min(t, 1.3f);
                }
                if (Extra != null) r += Extra(d);
                return Mathf.Max(r, 0.0005f);
            }

            public Vector3 P(float u, float v)
            {
                Vector3 d = Dir(u, v);
                return C + d * Radius(d);
            }

            public Vector3 SurfaceAt(Vector3 dir)
            {
                dir = dir.sqrMagnitude > 1e-12f ? dir.normalized : Vector3.up;
                return C + dir * Radius(dir);
            }

            public Vector3 Project(Vector3 q) => SurfaceAt(q - C);

            public Vector3 NormalAt(Vector3 dir)
            {
                dir = dir.sqrMagnitude > 1e-12f ? dir.normalized : Vector3.up;
                Vector3 a = Vector3.Cross(dir, Mathf.Abs(dir.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
                Vector3 b = Vector3.Cross(dir, a);
                const float e = 0.01f;
                Vector3 da = SurfaceAt(dir + a * e) - SurfaceAt(dir - a * e);
                Vector3 db = SurfaceAt(dir + b * e) - SurfaceAt(dir - b * e);
                Vector3 n = Vector3.Cross(da, db);
                n = n.sqrMagnitude > 1e-16f ? n.normalized : dir;
                if (Vector3.Dot(n, dir) < 0f) n = -n;
                return n;
            }
        }

        private static Transform PetObj(string name, Transform parent, B b, Material mat, Vector3 pos, Quaternion rot, bool shadows)
        {
            _petTris += b.T.Count / 3;
            var t = CharObj(name, parent, b, mat, pos, rot, shadows);
            var r = t.GetComponent<MeshRenderer>();
            if (r != null && !shadows) r.receiveShadows = mat != null && mat.shader != null && mat.shader.name == "GodsRhythm/Toon";
            return t;
        }

        private static B PetSurface(PetBlob b, int nu, int nv, System.Func<Vector3, Vector3, Color> col)
        {
            return CharSurface((u, v) => b.P(u, v), (u, v) => b.C, nu, nv, (u, v) =>
            {
                Vector3 d = b.Dir(u, v);
                return col(b.C + d * b.Radius(d), d);
            });
        }

        private static Vector3[] PetTufts(System.Random rng, int n, System.Func<Vector3, bool> keep)
        {
            var list = new List<Vector3>(n);
            int guard = 0;
            while (list.Count < n && guard++ < n * 60)
            {
                var d = new Vector3((float)rng.NextDouble() * 2f - 1f, (float)rng.NextDouble() * 2f - 1f, (float)rng.NextDouble() * 2f - 1f);
                float m = d.sqrMagnitude;
                if (m < 0.01f || m > 1f) continue;
                d /= Mathf.Sqrt(m);
                if (keep != null && !keep(d)) continue;
                list.Add(d);
            }
            return list.ToArray();
        }

        /// <summary>A smooth bump (0..1) around direction c; width is how far (in cos) it reaches.</summary>
        private static float PetBump(Vector3 d, Vector3 c, float width)
        {
            float x = (Vector3.Dot(d, c.normalized) - (1f - width)) / width;
            if (x <= 0f) return 0f;
            x = Mathf.Min(x, 1f);
            return x * x * (3f - 2f * x);
        }

        private static float PetHash(Vector3 p, float cell, int salt)
        {
            unchecked
            {
                int x = Mathf.FloorToInt(p.x / cell), y = Mathf.FloorToInt(p.y / cell), z = Mathf.FloorToInt(p.z / cell);
                uint h = (uint)(x * 73856093) ^ (uint)(y * 19349663) ^ (uint)(z * 83492791) ^ (uint)(salt * 668265263);
                h ^= h >> 13;
                h *= 0x5bd1e995;
                h ^= h >> 15;
                return (h & 0xFFFFFF) / 16777215f;
            }
        }

        /// <summary>Navy fur with a soft deep/light variation and indigo sheen, blended to cream, with gold sparkle flecks.</summary>
        private static Color PetFur(Vector3 p, float cream, int salt)
        {
            float n = Mathf.PerlinNoise(p.x * 31f + 3.1f + salt * 0.37f, p.y * 27f + p.z * 19f + 7.7f);
            Color c = Color.Lerp(PetNavyDeep, PetNavy, CharSmooth(0.15f, 0.85f, n));
            float s = Mathf.PerlinNoise(p.z * 55f + salt * 1.3f, p.x * 55f + p.y * 40f);
            if (s > 0.62f) c = Color.Lerp(c, PetIndigo, Mathf.Clamp01((s - 0.62f) * 1.6f));
            c = Color.Lerp(c, Color.Lerp(PetCreamShade, PetCream, n), Mathf.Clamp01(cream));
            if (PetHash(p, 0.0065f, salt) > 0.962f) c = Color.Lerp(c, PetGoldFleck, cream < 0.5f ? 0.9f : 0.45f);
            c.a = 0f;
            return c;
        }

        private static Color PetIrisColour(float x, float y, float z)
        {
            Color pupil = new Color(0.02f, 0.03f, 0.12f, 0f), deep = new Color(0.05f, 0.12f, 0.45f, 0f);
            Color bright = new Color(0.28f, 0.58f, 1f, 0f), rim = new Color(0.03f, 0.04f, 0.16f, 0f);
            if (z < 0.05f) return rim;
            float rr = Mathf.Sqrt(x * x + y * y);
            Color c = Color.Lerp(deep, bright, CharSmooth(0.5f, -0.75f, y) * 0.85f);
            if (rr > 0.45f && PetHash(new Vector3(x, y, z), 0.09f, 11) > 0.93f) c = Color.Lerp(c, new Color(0.7f, 0.85f, 1f, 0f), 0.6f);
            c = Color.Lerp(c, pupil, CharSmooth(0.46f, 0.36f, rr));
            c = Color.Lerp(c, rim, CharSmooth(0.82f, 0.95f, rr));
            c.a = 0f;
            return c;
        }

        /// <summary>Height of the iris surface (eye-local z) over (x, y).</summary>
        private static float PetEyeZ(float x, float y)
        {
            float q = 1f - (x / 0.021f) * (x / 0.021f) - (y / 0.025f) * (y / 0.025f);
            return 0.0115f * Mathf.Sqrt(Mathf.Max(0.02f, q));
        }

        private static System.Func<float, Vector2> PetStarOutline(float r, float spin, int points, float inner, float sharp) => th =>
        {
            float k = 0.5f + 0.5f * Mathf.Cos(points * (th - spin));
            float rr = r * (inner + (1f - inner) * Mathf.Pow(k, sharp));
            return new Vector2(Mathf.Cos(th) * rr, Mathf.Sin(th) * rr);
        };

        /// <summary>A puffy five-point star with rounded points laid on a blob's surface, slightly raised (glow colours).</summary>
        private static B PetStarDecal(PetBlob b, Vector3 dir, float r, float thick, float spin, int nu)
        {
            dir.Normalize();
            Vector3 s0 = b.SurfaceAt(dir);
            Vector3 n = b.NormalAt(dir);
            Vector3 refUp = Mathf.Abs(Vector3.Dot(n, Vector3.up)) > 0.9f ? Vector3.forward : Vector3.up;
            Vector3 t2 = (refUp - n * Vector3.Dot(refUp, n)).normalized;
            Vector3 t1 = Vector3.Cross(t2, n);
            System.Func<float, float, Vector3> mapP = (x, y) => b.Project(s0 + t1 * x + t2 * y);
            System.Func<float, float, Vector3> mapN = (x, y) =>
            {
                Vector3 m = CharMapNormal(mapP, x, y);
                if (m.sqrMagnitude < 1e-8f) return n;
                return Vector3.Dot(m, n) < 0f ? -m : m;
            };
            return CharPanel(mapP, mapN, Vector2.zero, PetStarOutline(r, spin, 5, 0.44f, 2.4f), thick, thick * 0.9f, nu, 4, (u, v) =>
            {
                // A touch brighter in the middle.
                float f = 0.8f + 0.2f * Mathf.Sin(Mathf.Clamp01(v) * Mathf.PI);
                return new Color(PetGlowGold.r * f, PetGlowGold.g * f, PetGlowGold.b * f, 1f);
            });
        }

        /// <summary>A flat, two-sided puffy star (lens profile) in the plane of ax / ay.</summary>
        private static B PetFlatStar(Vector3 centre, Vector3 ax, Vector3 ay, float r, int points, float inner, float sharp, float thick, int nu, Color col)
        {
            Vector3 n = Vector3.Cross(ax, ay).normalized;
            col.a = 1f;
            return CharPanel((x, y) => centre + ax * x + ay * y, (x, y) => n, Vector2.zero, PetStarOutline(r, Mathf.PI * 0.5f, points, inner, sharp),
                thick, 0f, nu, 4, (u, v) => col);
        }

        /// <summary>Tiny glowing sparkle dots scattered over a blob (where keep(direction) allows).</summary>
        private static void PetDots(B dst, PetBlob b, System.Random rng, int count, System.Func<Vector3, bool> keep, float size)
        {
            var dot = CharEllipsoid(new Vector3(size, size, size * 0.45f), 4, 3, 1f, null, (u, v) => PetGlowGold);
            int placed = 0, guard = 0;
            while (placed < count && guard++ < count * 60)
            {
                var d = new Vector3((float)rng.NextDouble() * 2f - 1f, (float)rng.NextDouble() * 2f - 1f, (float)rng.NextDouble() * 2f - 1f);
                float m = d.sqrMagnitude;
                if (m < 0.01f || m > 1f) continue;
                d /= Mathf.Sqrt(m);
                if (keep != null && !keep(d)) continue;
                Vector3 s = b.SurfaceAt(d), n = b.NormalAt(d);
                float scale = 0.7f + 0.6f * (float)rng.NextDouble();
                dst.Append(dot, Matrix4x4.TRS(s + n * size * 0.2f, Quaternion.LookRotation(n), Vector3.one * scale), Color.white);
                placed++;
            }
        }

        /// <summary>A soft tapered limb from a to b with rounded ends, coloured by fur (cream mixed in along its length).</summary>
        private static B PetLimb(Vector3 a, Vector3 b, float r0, float r1, System.Func<float, float> cream, int salt)
        {
            var pts = new[] { a, Vector3.Lerp(a, b, 0.5f), b };
            System.Func<float, float> w = v => Mathf.Lerp(r0, r1, v) * CharCap(v, 0.18f) * (1f + 0.05f * Mathf.Sin(v * 17f));
            return CharTube(pts, CharFill(Vector3.forward, 3), w, w, 10, 12, false, (u, v) =>
            {
                float th = u * Mathf.PI * 2f;
                var p = new Vector3(Mathf.Cos(th) * 0.018f, Mathf.Lerp(a.y, b.y, v), Mathf.Sin(th) * 0.018f);
                return PetFur(p, cream(v), salt);
            });
        }

        /// <summary>A thin round line (mouth) with rounded ends.</summary>
        private static B PetLine(Vector3[] pts, Vector3 up, float r)
        {
            System.Func<float, float> w = v => r * Mathf.Max(0.35f, CharCap(v, 0.2f));
            return CharTube(pts, CharFill(up, pts.Length), w, w, 10, 6, false, (u, v) => new Color(1f, 1f, 1f, 0f));
        }

        /// <summary>Surface of revolution through (y, radiusX, radiusZ) keys with an optional offset and colours.</summary>
        private static B PetLathe(Vector3[] keys, int nu, int nv, System.Func<float, float, Vector3> offset, System.Func<float, float, Color> col)
        {
            System.Func<float, float, Vector3> P = (u, v) =>
            {
                Vector3 kk = CharSpline(keys, v);
                float th = u * Mathf.PI * 2f;
                var p = new Vector3(Mathf.Cos(th) * Mathf.Max(0f, kk.y), kk.x, Mathf.Sin(th) * Mathf.Max(0f, kk.z));
                return offset != null ? p + offset(u, v) : p;
            };
            System.Func<float, float, Vector3> inside = (u, v) =>
            {
                var c = new Vector3(0f, CharSpline(keys, v).x, 0f);
                return offset != null ? c + offset(u, v) : c;
            };
            return CharSurface(P, inside, nu, nv, col ?? ((u, v) => new Color(1f, 1f, 1f, 0f)));
        }

        /// <summary>Recolours a built mesh by vertex position.</summary>
        private static void PetRecolour(B b, System.Func<Vector3, Color> col)
        {
            for (int i = 0; i < b.V.Count && i < b.C.Count; i++) b.C[i] = col(b.V[i]);
        }

        /// <summary>A polar grid (disc) of radius rMax with height h(r, angle) + lift, normals from the height field.</summary>
        private static B PetPolar(float rMax, int rings, int around, System.Func<float, float, float> h, float lift, System.Func<float, float, Vector3, Color> col)
        {
            var b = new B();
            System.Func<float, float, float> hx = (x, z) => h(Mathf.Sqrt(x * x + z * z), Mathf.Atan2(z, x)) + lift;
            for (int j = 0; j <= rings; j++)
            {
                float r = rMax * j / rings;
                for (int i = 0; i <= around; i++)
                {
                    float a = i / (float)around * Mathf.PI * 2f;
                    float x = Mathf.Cos(a) * r, z = Mathf.Sin(a) * r;
                    var p = new Vector3(x, hx(x, z), z);
                    const float e = 0.01f;
                    float dx = (hx(x + e, z) - hx(x - e, z)) / (2f * e), dz = (hx(x, z + e) - hx(x, z - e)) / (2f * e);
                    b.Add(p, new Vector3(-dx, 1f, -dz).normalized, col(r, a, p));
                }
            }
            int row = around + 1;
            for (int j = 0; j < rings; j++)
                for (int i = 0; i < around; i++)
                {
                    int a00 = j * row + i, a01 = a00 + 1, a10 = a00 + row, a11 = a10 + 1;
                    b.Tri(a00, a01, a10); // wound so the face points up
                    b.Tri(a01, a11, a10);
                }
            return b;
        }
    }
}

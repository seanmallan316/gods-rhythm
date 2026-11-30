using System.Collections.Generic;
using GodsRhythm.Game;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using B = GodsRhythm.EditorTools.ProceduralMeshes.Builder;
using PM = GodsRhythm.EditorTools.ProceduralMeshes;

namespace GodsRhythm.EditorTools
{
    // Cast module: the story characters from the creator's concept sheets (docs/concept-art/characters):
    //  - The Sea Elder: a ~3.5 m blue sea spirit standing in the shallows off Shrine Isle (talks about the
    //    songs of the sea).
    //  - The Song Spirit: the voice of the Singing Stone, who appears beside it in light once it is restored.
    //  - The Maestro: the villain, on the Hush Fortress keep roof behind the song jar, conducting the silence;
    //    when the jar is opened he says one line and vanishes in fog.
    // (The Hush Sentries are rebuilt in Fortress.cs with the same kit.) Everything is sculpted: signed-distance
    // bodies (CreatureShape), parametric heads and faces (CharHead / CharBuildFace), swept ribbons for hair,
    // kelp, feathers and tatters (vertex alpha = wind sway), and additive glow lines for markings and helixes.
    // Runtime behaviour is CastPresence (idle, face Asa, talk, appear / vanish, conduct, fog).
    // Must run after BuildStory and BuildFortress (it looks up the Singing Stone, Shrine Isle and the fortress).
    public static partial class PrototypeSceneBuilder
    {
        static partial void BuildCast(IslandGenerator gen, Transform island, Mats m, GameObject systems);

        static partial void BuildCast(IslandGenerator gen, Transform island, Mats m, GameObject systems)
        {
            // Own random stream (restored afterwards), so this module doesn't reshuffle the ones after it.
            var savedRng = _rng;
            _rng = new System.Random(6161);
            try
            {
                var fx = CastAlphaMaterial("CastMist", 3100);
                var root = new GameObject("Cast").transform;
                CastPlaceSeaElder(m, fx, root);
                CastPlaceSongSpirit(gen, island, m, fx, root);
                CastPlaceMaestro(m, fx);
            }
            finally
            {
                _rng = savedRng;
            }
        }

        // =====================================================================
        // Placement
        // =====================================================================

        private static void CastPlaceSeaElder(Mats m, Material fx, Transform parent)
        {
            var isle = GameObject.Find("Shrine Isle");
            var gen2 = isle != null ? isle.GetComponent<IslandGenerator>() : null;
            if (gen2 == null) { Debug.LogWarning("[God's Rhythm] Cast: no Shrine Isle found; the Sea Elder was not placed."); return; }

            // Off the beach a little round from the dock (so the moored boat doesn't take the Interact press),
            // standing in water about 0.75 m deep.
            Vector3 centre = isle.transform.position;
            Vector3 toHome = new Vector3(-centre.x, 0f, -centre.z);
            toHome = toHome.sqrMagnitude > 0.01f ? toHome.normalized : Vector3.back;
            Vector3 dir = Quaternion.Euler(0f, -38f, 0f) * toHome;
            Vector3 local = dir * (gen2.radius * 1.15f);
            for (float r = gen2.radius * 0.4f; r < gen2.radius * 2f; r += 0.25f)
            {
                if (gen2.HeightAt(dir.x * r, dir.z * r) < -0.75f) { local = dir * r; break; }
            }
            float h = Mathf.Clamp(gen2.HeightAt(local.x, local.z), -1.1f, -0.3f);
            Vector3 pos = isle.transform.TransformPoint(new Vector3(local.x, h, local.z));

            Vector3 dockShore = FindShore(gen2, isle.transform, toHome);
            Vector3 toDock = dockShore - pos; toDock.y = 0f;
            Vector3 toCentre = centre - pos; toCentre.y = 0f;
            Vector3 face = (toDock.normalized * 0.6f + toCentre.normalized * 0.4f);
            if (face.sqrMagnitude < 0.01f) face = -dir;

            var elder = CastBuildSeaElder(m, fx);
            elder.transform.SetParent(parent, true);
            elder.transform.position = pos;
            elder.transform.rotation = Quaternion.LookRotation(face.normalized, Vector3.up);
            Debug.Log($"[God's Rhythm] Cast: the Sea Elder stands in the shallows off Shrine Isle at {pos}.");
        }

        private static void CastPlaceSongSpirit(IslandGenerator gen, Transform island, Mats m, Material fx, Transform parent)
        {
            SongStone stone = null;
            foreach (var st in Object.FindObjectsByType<SongStone>(FindObjectsSortMode.None))
                if (st != null && st.name == "Singing Stone") { stone = st; break; }
            if (stone == null) stone = Object.FindFirstObjectByType<SongStone>();
            if (stone == null) { Debug.LogWarning("[God's Rhythm] Cast: no Singing Stone found; the Song Spirit was not placed."); return; }

            // Beside the stone, on its rune side.
            Vector3 world = stone.transform.position + stone.transform.rotation * new Vector3(1.9f, 0f, -0.6f);
            Vector3 lp = island.InverseTransformPoint(world);
            Vector3 pos = Ground(gen, island, new Vector3(lp.x, 0f, lp.z));
            Vector3 face = stone.transform.rotation * Vector3.back;
            Vector3 toStone = stone.transform.position - pos; toStone.y = 0f;
            face.y = 0f;
            face = face.normalized * 0.75f + toStone.normalized * 0.25f;
            if (face.sqrMagnitude < 0.01f) face = Vector3.back;

            var spirit = CastBuildSongSpirit(m, fx, stone);
            spirit.transform.SetParent(parent, true);
            spirit.transform.position = pos;
            spirit.transform.rotation = Quaternion.LookRotation(face.normalized, Vector3.up);
        }

        private static void CastPlaceMaestro(Mats m, Material fx)
        {
            var fort = GameObject.Find("Hush Fortress");
            if (fort == null) { Debug.LogWarning("[God's Rhythm] Cast: no Hush Fortress found; the Maestro was not placed."); return; }
            // On the keep roof's back parapet, behind the song jar and its beacon, looking down at the jar
            // and the way Asa comes up (fortress-local -Z). Out of the roof sentry's patrol.
            var maestro = CastBuildMaestro(m, fx);
            maestro.transform.SetParent(fort.transform, false);
            maestro.transform.localPosition = new Vector3(2.6f, FortT2 + 0.9f, 23.8f);
            maestro.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
        }

        // =====================================================================
        // The Sea Elder
        // =====================================================================

        // true = the painted figure built from the concept sheet (AsaRealisticTrial.BuildCastBody), false = the sculpted model.
        // (The Maestro stays sculpted: MaestroBoss drives his mantle, pipes and baton part by part.)
        private static readonly bool UseStylisedSeaElder = true, UseStylisedSongSpirit = true;

        private static GameObject CastBuildSeaElder(Mats m, Material fx)
        {
            var id = Quaternion.identity;
            var go = new GameObject("The Sea Elder");
            var body = new GameObject("Body").transform;
            body.SetParent(go.transform, false);

            Color skin = new Color(0.2f, 0.36f, 0.74f), skinL = new Color(0.29f, 0.48f, 0.86f), skinD = new Color(0.13f, 0.23f, 0.52f);
            Color nail = new Color(0.45f, 0.58f, 0.78f), kelp = new Color(0.17f, 0.5f, 0.42f), kelpD = new Color(0.1f, 0.34f, 0.32f);

            // ---------------------------------------------------------- body sculpt
            var s = new CreatureShape(0.05f);
            for (int k = 0; k < 2; k++)
            {
                float sx = k == 0 ? -1f : 1f;
                float fx0 = sx * 0.42f;
                // Big bare feet with five toes.
                s.Ellipsoid(CV(fx0, 0.13f, 0.2f), CV(0.21f, 0.13f, 0.34f), id, skin, 0.06f);
                s.Sphere(CV(fx0, 0.16f, -0.06f), 0.17f, skin, 0.06f);
                for (int t = 0; t < 5; t++)
                {
                    float u = t / 4f;
                    float x = fx0 - sx * 0.13f + sx * u * 0.27f;
                    float r = Mathf.Lerp(0.075f, 0.045f, u);
                    float z = 0.5f - u * u * 0.1f;
                    s.Sphere(CV(x, 0.07f, z), r, skin, 0.03f);
                    s.PaintSphere(CV(x, 0.095f, z + r * 0.75f), r * 0.55f, nail, 0.01f);
                }
                // Short, thick legs (mostly under the kelp robe).
                s.Capsule(CV(fx0, 0.3f, 0.02f), CV(sx * 0.38f, 1.12f, 0f), 0.2f, 0.25f, skin, 0.08f);
                s.Ellipsoid(CV(sx * 0.41f, 0.62f, -0.03f), CV(0.22f, 0.3f, 0.22f), id, skin, 0.08f);
            }
            s.Ellipsoid(CV(0f, 1.25f, 0f), CV(0.55f, 0.38f, 0.42f), id, skin, 0.15f);                 // pelvis
            s.Ellipsoid(CV(0f, 1.75f, 0.06f), CV(0.66f, 0.58f, 0.5f), id, skin, 0.2f);                // belly
            s.Ellipsoid(CV(0f, 2.2f, 0.04f), CV(0.78f, 0.5f, 0.52f), id, skin, 0.2f);                 // chest
            s.Ellipsoid(CV(0f, 2.6f, -0.05f), CV(0.45f, 0.22f, 0.35f), id, skin, 0.15f);              // traps
            s.Capsule(CV(0f, 2.55f, 0f), CV(0f, 2.85f, 0.08f), 0.22f, 0.2f, skin, 0.1f);               // neck
            var armA = new Vector3[2];
            var armB = new Vector3[2];
            for (int k = 0; k < 2; k++)
            {
                float sx = k == 0 ? -1f : 1f;
                s.Ellipsoid(CV(sx * 0.3f, 2.25f, 0.3f), CV(0.3f, 0.22f, 0.2f), id, skin, 0.1f);       // pecs
                s.Ellipsoid(CV(sx * 0.78f, 2.5f, 0f), CV(0.36f, 0.32f, 0.36f), id, skin, 0.15f);      // shoulders
                Vector3 sh = CV(sx * 0.95f, 2.45f, 0f), el = CV(sx * 1.12f, 1.78f, 0.06f), wr = CV(sx * 1.16f, 1.2f, 0.22f);
                s.Capsule(sh, el, 0.3f, 0.25f, skin, 0.08f);
                s.Ellipsoid(CV(sx * 1.02f, 2.15f, 0.08f), CV(0.27f, 0.36f, 0.27f), id, skin, 0.08f);  // biceps
                s.Capsule(el, wr, 0.25f, 0.22f, skin, 0.06f);
                s.Ellipsoid(CV(sx * 1.15f, 1.62f, 0.1f), CV(0.25f, 0.3f, 0.25f), id, skin, 0.06f);    // forearm
                CreatureHand(s, wr + CV(0f, -0.03f, 0.01f), new Vector3(sx * 0.1f, -1f, 0.25f), sx, 2.2f, skin, nail, false);
                // Kelp pads on the shoulders (under the shells and barnacles).
                s.Ellipsoid(CV(sx * 0.8f, 2.8f, 0f), CV(0.42f, 0.11f, 0.42f), Quaternion.Euler(0f, 0f, -sx * 22f), kelp, 0.04f);
                armA[k] = sh;
                armB[k] = wr;
            }
            s.ClipPlane(CV(0f, 0.005f, 0f), Vector3.down, 0.02f);
            s.PaintEllipsoid(CV(0f, 1.95f, 0.5f), CV(0.42f, 0.55f, 0.25f), id, skinL, 0.2f);            // lighter chest and belly
            s.PaintEllipsoid(CV(0f, 0.02f, 0.15f), CV(1f, 0.04f, 0.7f), id, skinD, 0.04f);              // soles
            for (int k = 0; k < 2; k++)
            {
                float sx = k == 0 ? -1f : 1f;
                s.PaintEllipsoid(CV(sx * 0.8f, 2.8f, 0f), CV(0.44f, 0.04f, 0.44f), Quaternion.Euler(0f, 0f, -sx * 22f), kelpD, 0.03f);
            }
            var sb = new B();
            s.Mesh(sb, 0.035f, 0.08f, 0.35f);
            var skinMat = Mats.Toon("SeaElderSkin", Color.white, vertexColor: true);
            Mats.SetColor(skinMat, "_ShadeColor", new Color(0.5f, 0.58f, 0.86f));
            Mats.SetColor(skinMat, "_OutlineColor", new Color(0.04f, 0.08f, 0.22f));
            Mats.SetColor(skinMat, "_RimColor", new Color(0.6f, 1f, 1f));
            Mats.SetFloat(skinMat, "_RimStrength", 0.45f);
            Mats.SetFloat(skinMat, "_AmbientStrength", 0.32f);
            Mats.SetFloat(skinMat, "_BandSoftness", 0.1f);
            Mats.Paint(skinMat, 0.12f, 2.5f);
            CharObj("SeaElderSkin", body, sb, skinMat, Vector3.zero, id);

            // ---------------------------------------------------------- glowing current markings and the helix
            var glow = new B();
            for (int k = 0; k < 2; k++)
            {
                float sx = k == 0 ? -1f : 1f;
                Vector3 A = armA[k], Bp = armB[k];
                Vector3 d = (Bp - A).normalized;
                Vector3 e1 = Vector3.Cross(d, Vector3.forward).normalized, e2 = Vector3.Cross(d, e1).normalized;
                for (int L = 0; L < 3; L++)
                {
                    float ph = L * 2.1f + (sx > 0f ? 0.6f : 0f);
                    var pts = new Vector3[24];
                    for (int i = 0; i < pts.Length; i++)
                    {
                        float t = Mathf.Lerp(0.05f, 0.93f, i / (pts.Length - 1f));
                        float ang = ph + t * 3.2f + 0.6f * Mathf.Sin(t * 9f + L);
                        Vector3 dir = e1 * Mathf.Cos(ang) + e2 * Mathf.Sin(ang);
                        pts[i] = CreatureSurface(s, Vector3.Lerp(A, Bp, t), dir, 0.8f) + dir * 0.006f;
                    }
                    CastGlowLine(glow, pts, 0.011f);
                }
                // Rows of glowing dots down the backs of the arms.
                for (int i = 0; i < 14; i++)
                {
                    float t = Mathf.Lerp(0.08f, 0.9f, i / 13f);
                    Vector3 dir = (e1 * Mathf.Cos(2.6f) + e2 * Mathf.Sin(2.6f) + Vector3.back * 0.3f).normalized;
                    Vector3 p = CreatureSurface(s, Vector3.Lerp(A, Bp, t), dir, 0.8f) + dir * 0.004f;
                    CreatureBall(glow, p, Vector3.one * Mathf.Lerp(0.02f, 0.013f, t), id, Color.white, Color.white, 8, 5, 1f);
                }
                // Swirls over the shoulders and the sides of the chest.
                CastSurfaceSpiral(glow, s, CV(sx * 0.78f, 2.5f, 0f), new Vector3(sx, 0.55f, 0.25f), 0.6f, 1.6f, 0.01f);
                CastSurfaceSpiral(glow, s, CV(sx * 0.3f, 2.0f, 0f), new Vector3(sx * 0.8f, -0.1f, 0.6f), 0.5f, 1.3f, 0.009f);
                CastSurfaceSpiral(glow, s, CV(sx * 0.38f, 0.75f, 0f), new Vector3(sx * 0.3f, 0f, 1f), 0.45f, 1.2f, 0.008f);
            }
            var currents = CreatureGlowMaterial("SeaElderCurrents", new Color(0.3f, 1f, 0.92f), 1.7f, 0.2f, 1.4f);
            var currentsR = CharObj("SeaElderCurrents", body, glow, currents, Vector3.zero, id, false).GetComponent<Renderer>();

            var helix = new B();
            CastHelixGlyph(helix, (x, t) => CreatureSurface(s, CV(x, Mathf.Lerp(1.5f, 2.32f, t), 0.1f), Vector3.forward) + Vector3.forward * 0.012f,
                0.1f, 2.5f, 0.016f, 48, 12, Color.white, 1f);
            var helixMat = CreatureGlowMaterial("SeaElderHelix", new Color(0.32f, 1f, 0.95f), 2.6f, 0.25f, 2.2f);
            var helixR = CharObj("SeaElderHelix", body, helix, helixMat, Vector3.zero, id, false).GetComponent<Renderer>();

            // ---------------------------------------------------------- kelp robe, drapes, cape and hanging kelp
            var kelpMat = Mats.Toon("SeaElderKelp", new Color(0.15f, 0.48f, 0.42f));
            Mats.SetColor(kelpMat, "_ShadeColor", new Color(0.08f, 0.27f, 0.32f));
            Mats.SetFloat(kelpMat, "_BandSoftness", 0.12f);
            Mats.SetFloat(kelpMat, "_AmbientStrength", 0.32f);
            Mats.SetFloat(kelpMat, "_Translucency", 0.3f);
            Mats.Paint(kelpMat, 0.18f, 4f);
            Vector3[] skirtKeys =
            {
                new Vector3(0.32f, 0.84f, 0.68f), new Vector3(0.6f, 0.8f, 0.64f), new Vector3(0.9f, 0.7f, 0.58f),
                new Vector3(1.15f, 0.65f, 0.55f), new Vector3(1.35f, 0.64f, 0.55f), new Vector3(1.45f, 0.62f, 0.53f),
            };
            System.Func<float, float, float> skirtFolds = (th, y) =>
                1f + CharSmooth(1.2f, 0.4f, y) * (0.06f * Mathf.Sin(th * 9f + 0.3f) + 0.035f * Mathf.Sin(th * 17f + 1.1f));
            System.Func<float, float, float> skirtHem = (th, y) =>
                CharSmooth(0.8f, 0.32f, y) * (0.07f * Mathf.Sin(th * 5f) + 0.04f * Mathf.Sin(th * 13f + 0.7f));
            CharObj("SeaElderRobe", body, CharLathe(skirtKeys, 56, 40, skirtFolds, skirtHem), kelpMat, Vector3.zero, id);

            // Glowing veins down the robe.
            var veins = new B();
            for (int i = 0; i < 7; i++)
            {
                float th0 = (i + 0.3f) / 7f * Mathf.PI * 2f;
                var pts = new Vector3[18];
                for (int j = 0; j < pts.Length; j++)
                {
                    float v = Mathf.Lerp(0.05f, 0.85f, j / (pts.Length - 1f));
                    float th = th0 + 0.25f * Mathf.Sin(v * 8f + i);
                    Vector3 p = CastLatheAt(skirtKeys, skirtFolds, skirtHem, th, v);
                    pts[j] = p + new Vector3(p.x, 0f, p.z).normalized * 0.008f;
                }
                CastGlowLine(veins, pts, 0.007f);
            }
            var veinR = CharObj("SeaElderRobeVeins", body, veins, currents, Vector3.zero, id, false).GetComponent<Renderer>();

            var flutter = Mats.Toon("SeaElderSeaweed", Color.white, vertexColor: true, outline: false);
            Mats.SetColor(flutter, "_ShadeColor", new Color(0.52f, 0.62f, 0.78f));
            Mats.SetFloat(flutter, "_BandSoftness", 0.14f);
            Mats.SetFloat(flutter, "_AmbientStrength", 0.34f);
            Mats.SetFloat(flutter, "_Translucency", 0.35f);
            Mats.SetFloat(flutter, "_WindAmount", 0.12f);
            Mats.SetFloat(flutter, "_WindSpeed", 1.3f);

            var cloth = new B();
            Color drapeA = new Color(0.17f, 0.52f, 0.44f), drapeB = new Color(0.42f, 0.63f, 0.33f);
            for (int k = 0; k < 2; k++)
            {
                float sx = k == 0 ? -1f : 1f;
                // Kelp drapes from over each shoulder down to the belt, opening a V over the glowing helix.
                CastRibbon(cloth, new[] { CV(sx * 0.55f, 2.86f, -0.24f), CV(sx * 0.58f, 2.9f, 0.12f), CV(sx * 0.5f, 2.52f, 0.66f), CV(sx * 0.31f, 1.95f, 0.75f), CV(sx * 0.15f, 1.45f, 0.7f) },
                    0.13f, 0.1f, 0.022f, drapeA, drapeB, Vector3.up, 0f, 0.15f, 18, 0f, 0f, false);
            }
            // A wide kelp cape down the back.
            CastRibbon(cloth, new[] { CV(0f, 2.74f, -0.43f), CV(0f, 2.2f, -0.7f), CV(0f, 1.5f, -0.74f), CV(0f, 0.9f, -0.84f), CV(0f, 0.36f, -0.92f) },
                0.44f, 0.5f, 0.022f, kelpD, drapeA, Vector3.back, 0f, 0.6f, 20, 0.04f, 0.7f, true);
            // Kelp leaves hanging from the belt all round the robe.
            for (int i = 0; i < 20; i++)
            {
                float th = (i + RRange(-0.3f, 0.3f)) / 20f * Mathf.PI * 2f;
                float len = RRange(0.55f, 1.0f);
                var ctrl = new Vector3[4];
                for (int j = 0; j < 4; j++)
                {
                    float y = 1.38f - len * j / 3f;
                    float rx = CastKeyRadius(skirtKeys, y, true) * 1.1f + 0.035f, rz = CastKeyRadius(skirtKeys, y, false) * 1.1f + 0.035f;
                    ctrl[j] = new Vector3(Mathf.Cos(th) * rx, y, Mathf.Sin(th) * rz);
                }
                Color c1 = Color.Lerp(new Color(0.42f, 0.64f, 0.27f), new Color(0.66f, 0.68f, 0.28f), RRange(0f, 1f));
                CastRibbon(cloth, ctrl, 0.065f, 0.05f, 0.008f, new Color(0.2f, 0.5f, 0.36f), c1, new Vector3(Mathf.Cos(th), 0f, Mathf.Sin(th)), 0f, 0.85f, 12, 0.03f, RRange(0f, 6f), true);
            }
            CharObj("SeaElderSeaweed", body, cloth, flutter, Vector3.zero, id);

            // ---------------------------------------------------------- rope belt, knot, net floats, shells
            var ropeMat = Mats.Toon("SeaElderRope", new Color(0.72f, 0.57f, 0.35f));
            Mats.Paint(ropeMat, 0.15f, 9f);
            var rope = new B();
            rope.Append(CharRing(CV(0f, 1.4f, 0.02f), Vector3.up, 0.67f, 0.58f, 0.05f, 0.045f, 36, th => 0.02f * Mathf.Sin(th * 3f), th => 1f + 0.2f * Mathf.Sin(th * 26f)), Matrix4x4.identity, Color.white);
            rope.Append(CharRing(CV(0f, 1.32f, 0.02f), Vector3.up, 0.68f, 0.59f, 0.028f, 0.03f, 36, th => 0.015f * Mathf.Sin(th * 2f + 1f), th => 1f + 0.2f * Mathf.Sin(th * 30f)), Matrix4x4.identity, Color.white);
            rope.Append(CharEllipsoid(new Vector3(0.09f, 0.08f, 0.07f), 18, 12, 1f, p => p * (1f + 0.12f * Mathf.Sin(p.x * 70f) * Mathf.Cos(p.y * 60f))),
                Matrix4x4.Translate(CV(0.14f, 1.37f, 0.62f)), Color.white);
            rope.Append(CharLimb(new[] { CV(0.15f, 1.33f, 0.66f), CV(0.17f, 1.1f, 0.7f), CV(0.14f, 0.92f, 0.72f) }, 0.024f, 0.022f, Vector3.forward, 0.1f), Matrix4x4.identity, Color.white);
            rope.Append(CharLimb(new[] { CV(0.09f, 1.33f, 0.65f), CV(0.06f, 1.0f, 0.71f), CV(0.05f, 0.7f, 0.74f) }, 0.022f, 0.02f, Vector3.forward, 0.1f), Matrix4x4.identity, Color.white);
            var shellParts = new B();
            Color shellA = new Color(0.98f, 0.9f, 0.8f, 0f), shellB = new Color(0.9f, 0.68f, 0.56f, 0f);
            // A nautilus and a cone shell on the rope ends.
            shellParts.Append(CastNautilus(0.085f, new Color(0.9f, 0.76f, 0.54f, 0f), new Color(0.62f, 0.44f, 0.28f, 0f)), Matrix4x4.TRS(CV(0.14f, 0.84f, 0.74f), Quaternion.Euler(0f, 0f, 90f), Vector3.one), Color.white);
            shellParts.Append(CastCone(0.05f, 0.14f), Matrix4x4.TRS(CV(0.05f, 0.62f, 0.75f), Quaternion.Euler(180f, 0f, 0f), Vector3.one), Color.white);
            for (int k = 0; k < 2; k++)
            {
                float sx = k == 0 ? -1f : 1f;
                // Glass net floats hanging at the back hips.
                Vector3 fc = CV(sx * 0.42f, 1.1f, -0.66f);
                rope.Append(CharLimb(new[] { CV(sx * 0.4f, 1.38f, -0.6f), CV(sx * 0.42f, 1.28f, -0.66f), fc + Vector3.up * 0.1f }, 0.014f, 0.013f, Vector3.forward, 0.2f), Matrix4x4.identity, Color.white);
                rope.Append(CharRing(fc, Vector3.up, 0.104f, 0.104f, 0.007f, 0.007f, 24), Matrix4x4.identity, Color.white);
                rope.Append(CharRing(fc, new Vector3(1f, 0.3f, 0f), 0.104f, 0.104f, 0.007f, 0.007f, 24), Matrix4x4.identity, Color.white);
                rope.Append(CharRing(fc, new Vector3(0f, 0.3f, 1f), 0.104f, 0.104f, 0.007f, 0.007f, 24), Matrix4x4.identity, Color.white);
                // Scallops tied on at the sides.
                shellParts.Append(CastScallop(0.08f, shellA, shellB), Matrix4x4.TRS(CV(sx * 0.7f, 1.22f, 0.15f), Quaternion.LookRotation(new Vector3(sx * 0.3f, -1f, 0.2f), new Vector3(sx, 0f, 0.3f)), Vector3.one), Color.white);
                // Rope wraps round the forearms, each with a little shell.
                Vector3 el = CV(sx * 1.12f, 1.78f, 0.06f), wr = armB[k];
                Vector3 ad = (wr - el).normalized;
                Vector3 e1 = Vector3.Cross(ad, Vector3.forward).normalized;
                for (int j = 0; j < 3; j++)
                {
                    Vector3 c = Vector3.Lerp(el, wr, 0.38f + j * 0.15f);
                    float rr = Mathf.Clamp((CreatureSurface(s, c, e1, 0.8f) - c).magnitude, 0.12f, 0.4f) + 0.012f;
                    rope.Append(CharRing(c, ad, rr, rr, 0.022f, 0.016f, 28, th => 0.01f * Mathf.Sin(th + j), th => 1f + 0.25f * Mathf.Sin(th * 22f)), Matrix4x4.identity, Color.white);
                }
                Vector3 sc = Vector3.Lerp(el, wr, 0.53f);
                Vector3 outDir = new Vector3(sx, 0f, 0.4f).normalized;
                Vector3 shellAt = CreatureSurface(s, sc, outDir, 0.8f) + outDir * 0.02f;
                shellParts.Append(CastScallop(0.07f, shellA, shellB), Matrix4x4.TRS(shellAt, Quaternion.LookRotation(Vector3.down, outDir), Vector3.one), Color.white);
            }
            CharObj("SeaElderRope", body, rope, ropeMat, Vector3.zero, id);
            var glassMat = Mats.Toon("SeaElderGlassFloat", new Color(0.36f, 0.78f, 0.62f));
            Mats.SetColor(glassMat, "_SpecColor", Color.white);
            Mats.SetFloat(glassMat, "_SpecSize", 0.16f);
            Mats.SetFloat(glassMat, "_RimStrength", 0.9f);
            Mats.SetColor(glassMat, "_EmissionColor", new Color(0.05f, 0.22f, 0.16f));
            var floats = new B();
            floats.Append(CharEllipsoid(Vector3.one * 0.1f, 20, 14), Matrix4x4.Translate(CV(-0.42f, 1.1f, -0.66f)), Color.white);
            floats.Append(CharEllipsoid(Vector3.one * 0.1f, 20, 14), Matrix4x4.Translate(CV(0.42f, 1.1f, -0.66f)), Color.white);
            CharObj("SeaElderNetFloats", body, floats, glassMat, Vector3.zero, id);

            // Shell and barnacle epaulettes, with a starfish on the right shoulder.
            var barn = new B();
            for (int k = 0; k < 2; k++)
            {
                float sx = k == 0 ? -1f : 1f;
                Vector3 sc = CV(sx * 0.8f, 2.6f, 0f);
                Vector3 bigAt = CreatureSurface(s, sc, new Vector3(sx * 0.4f, 1f, 0.25f), 1f);
                shellParts.Append(CastScallop(0.22f, shellA, shellB), Matrix4x4.TRS(bigAt + Vector3.up * 0.02f, Quaternion.LookRotation(new Vector3(sx * 0.75f, -0.25f, 0.6f), new Vector3(sx * 0.45f, 1f, 0f)), Vector3.one), Color.white);
                Vector3 smallAt = CreatureSurface(s, sc, new Vector3(sx * 0.35f, 1f, -0.5f), 1f);
                shellParts.Append(CastScallop(0.14f, new Color(0.86f, 0.84f, 0.92f, 0f), new Color(0.66f, 0.62f, 0.78f, 0f)),
                    Matrix4x4.TRS(smallAt + Vector3.up * 0.02f, Quaternion.LookRotation(new Vector3(sx * 0.5f, -0.2f, -0.8f), new Vector3(sx * 0.3f, 1f, 0f)), Vector3.one), Color.white);
                for (int i = 0; i < 8; i++)
                {
                    Vector3 dir = new Vector3(sx * RRange(0.15f, 0.9f), RRange(0.6f, 1f), RRange(-0.6f, 0.6f)).normalized;
                    Vector3 at = CreatureSurface(s, sc, dir, 1f);
                    barn.Append(CastBarnacle(RRange(0.025f, 0.042f)), Matrix4x4.TRS(at - dir * 0.006f, Quaternion.FromToRotation(Vector3.up, dir), Vector3.one), Color.white);
                }
            }
            var starAt = CreatureSurface(s, CV(0.72f, 2.6f, -0.05f), new Vector3(0.3f, 0.8f, -0.6f).normalized, 1f);
            var starMat = Mats.Toon("SeaElderStarfish", new Color(0.92f, 0.46f, 0.52f));
            Mats.Paint(starMat, 0.2f, 20f);
            CharObj("SeaElderStarfish", body, CastStarfish(0.13f), starMat, starAt, Quaternion.FromToRotation(Vector3.up, new Vector3(0.3f, 0.8f, -0.6f).normalized));
            var shellMat = Mats.Toon("SeaElderShell", Color.white, vertexColor: true);
            Mats.SetColor(shellMat, "_ShadeColor", new Color(0.78f, 0.72f, 0.82f));
            Mats.SetColor(shellMat, "_SpecColor", new Color(1f, 0.95f, 0.9f));
            Mats.SetFloat(shellMat, "_SpecSize", 0.06f);
            CharObj("SeaElderShells", body, shellParts, shellMat, Vector3.zero, id);
            var barnMat = Mats.Toon("SeaElderBarnacle", new Color(0.86f, 0.83f, 0.74f));
            Mats.Paint(barnMat, 0.2f, 30f);
            CharObj("SeaElderBarnacles", body, barn, barnMat, Vector3.zero, id);

            // ---------------------------------------------------------- head: face, fin ears, brows, beard and seaweed hair
            var faceSkin = Mats.Toon("SeaElderFaceSkin", new Color(0.21f, 0.37f, 0.76f));
            Mats.SetColor(faceSkin, "_ShadeColor", new Color(0.12f, 0.22f, 0.55f));
            Mats.SetColor(faceSkin, "_RimColor", new Color(0.6f, 1f, 1f));
            Mats.SetFloat(faceSkin, "_RimStrength", 0.4f);
            var beardSolid = Mats.Toon("SeaElderBeard", new Color(0.26f, 0.6f, 0.55f));
            Mats.SetColor(beardSolid, "_ShadeColor", new Color(0.12f, 0.36f, 0.4f));
            var hairSolid = Mats.Toon("SeaElderHairCap", new Color(0.12f, 0.44f, 0.5f));
            Mats.SetColor(hairSolid, "_ShadeColor", new Color(0.06f, 0.26f, 0.34f));
            var hs = new CharHead { C = new Vector3(0f, 0.1f, 0f), R = new Vector3(0.26f, 0.27f, 0.25f), Jaw = 0.1f, Chin = 0.02f, Cheek = 0.03f, Back = 0.02f };
            var st = new CharFaceStyle
            {
                EyeX = 0.085f, EyeY = 0.005f, EyeA = 0.034f, EyeB = 0.036f, EyeDepth = 0.01f, EyeRoll = 3f,
                IrisW = 0.7f, IrisH = 0.72f, IrisY = -0.02f, LashW = 0.004f,
                BrowY = 0.07f, BrowIn = 0.03f, BrowOut = 0.155f, BrowW = 0.03f, BrowArch = 0.018f, BrowThick = 0.018f,
                MouthY = -0.12f, MouthScale = 1.1f,
                White = m.EyeWhite, Iris = CharIrisMat("SeaElderIris", new Color(0.18f, 0.6f, 0.62f)), Pupil = m.Eye, Shine = CharShineMat(),
                Lash = CharLashMat("SeaElderLash", new Color(0.06f, 0.12f, 0.26f)), Brow = beardSolid, Mouth = CharMouthMat(),
            };
            var hr = CastHead(body, "SeaElder", new Vector3(0f, 2.95f, 0.14f), 1.25f, hs, st, faceSkin, "Smile");
            var head = hr.Head;
            {
                Vector3 nd = hs.FaceDir(0f, -0.045f);
                CharObj("SeaElderNose", head, CharEllipsoid(new Vector3(0.058f, 0.05f, 0.055f), 18, 12), faceSkin, hs.OnDir(nd, 0.022f), Quaternion.LookRotation(hs.Normal(nd), Vector3.up));
                var finMat = Mats.Toon("SeaElderFin", new Color(0.24f, 0.62f, 0.68f));
                Mats.SetFloat(finMat, "_Translucency", 0.5f);
                Mats.SetFloat(finMat, "_RimStrength", 0.5f);
                foreach (float sx in new[] { -1f, 1f })
                {
                    System.Func<Vector3, Vector3> fin = p =>
                    {
                        float back = Mathf.Max(0f, -p.z) / 0.075f;
                        return new Vector3(p.x, p.y * (1f + 0.7f * back) + 0.02f * back, p.z * 1.2f + 0.012f * Mathf.Sin(p.y * 90f));
                    };
                    CharObj(sx < 0f ? "SeaElderFinL" : "SeaElderFinR", head, CharEllipsoid(new Vector3(0.012f, 0.06f, 0.075f), 16, 12, 1f, fin), finMat,
                        hs.OnDir(new Vector3(sx, 0.02f, -0.1f), -0.012f), Quaternion.Euler(0f, -sx * 18f, -sx * 8f));
                }
                // A big curling moustache.
                var mous = new B();
                foreach (float sx in new[] { -1f, 1f })
                {
                    var pts = new[] { hs.On(sx * 0.012f, -0.09f, 0.016f), hs.On(sx * 0.08f, -0.105f, 0.018f), hs.On(sx * 0.14f, -0.15f, 0.016f), hs.On(sx * 0.15f, -0.21f, 0.03f) };
                    mous.Append(CharTube(pts, CharFill(Vector3.forward, 4), v => 0.022f * Mathf.Lerp(1f, 0.35f, v) * CharCapEnd(v, 0.15f), v => 0.016f * Mathf.Lerp(1f, 0.4f, v) * CharCapEnd(v, 0.15f), 18, 10),
                        Matrix4x4.identity, Color.white);
                }
                CharObj("SeaElderMoustache", head, mous, beardSolid, Vector3.zero, id);
            }
            CharObj("SeaElderHairCap", head, CharHairCap(hs, 0.5f, 0.05f, -0.55f, 0.035f, 10, 0.014f), hairSolid, Vector3.zero, id);
            var hair = new B();
            Color hairRoot = new Color(0.1f, 0.42f, 0.5f);
            // Seaweed hair flowing down the back over the cape (head space; the head is scaled 1.25).
            for (int row = 0; row < 2; row++)
            {
                int count = row == 0 ? 10 : 13;
                float yRow = row == 0 ? 0.72f : 0.25f;
                for (int i = 0; i < count; i++)
                {
                    float x = Mathf.Lerp(row == 0 ? -0.6f : -0.85f, row == 0 ? 0.6f : 0.85f, i / (count - 1f)) + RRange(-0.04f, 0.04f);
                    Vector3 dir = new Vector3(x, yRow, -Mathf.Sqrt(Mathf.Max(0.05f, 1f - x * x - yRow * yRow)));
                    Vector3 root = hs.Surface(dir) + hs.Normal(dir) * 0.01f;
                    float w1 = RRange(-0.08f, 0.08f), w2 = RRange(-0.1f, 0.1f);
                    var ctrl = new[]
                    {
                        root, root + hs.Normal(dir) * 0.06f + new Vector3(0f, 0.02f, -0.12f),
                        new Vector3(root.x * 1.25f, -0.38f, -0.68f), new Vector3(root.x * 1.2f + w1, -0.85f, -0.76f),
                        new Vector3(root.x * 1.05f + w2, -1.22f - RRange(0f, 0.18f), -0.78f),
                    };
                    Color tip = Color.Lerp(new Color(0.3f, 0.6f, 0.32f), new Color(0.56f, 0.66f, 0.28f), RRange(0f, 1f));
                    CastRibbon(hair, ctrl, 0.06f, 0.05f, 0.018f, hairRoot, tip, hs.Normal(dir), 0f, 1f, 16, 0.04f, RRange(0f, 6f), true);
                }
            }
            // Long wavy beard over the chest.
            for (int i = 0; i < 14; i++)
            {
                float x = Mathf.Lerp(-0.85f, 0.85f, i / 13f);
                Vector3 dir = new Vector3(x * 0.9f, -0.55f - 0.1f * (1f - Mathf.Abs(x)), 0.55f * (1f - Mathf.Abs(x) * 0.5f));
                Vector3 root = hs.Surface(dir) + hs.Normal(dir) * 0.006f;
                float centre = 1f - Mathf.Abs(x);
                var ctrl = new[]
                {
                    root, root + new Vector3(0f, -0.12f, 0.1f),
                    new Vector3(root.x * 0.9f, -0.5f, 0.41f + 0.04f * centre), new Vector3(root.x * 0.75f + RRange(-0.04f, 0.04f), -0.66f - 0.08f * centre, 0.42f),
                    new Vector3(root.x * 0.65f, -0.78f - 0.12f * centre - RRange(0f, 0.06f), 0.41f),
                };
                CastRibbon(hair, ctrl, 0.055f, 0.045f, 0.02f, new Color(0.2f, 0.55f, 0.55f), new Color(0.45f, 0.76f, 0.56f), hs.Normal(dir), 0f, 0.7f, 14, 0.035f, RRange(0f, 6f), true);
            }
            var hairMat = Mats.Toon("SeaElderHair", Color.white, vertexColor: true, outline: false);
            Mats.SetColor(hairMat, "_ShadeColor", new Color(0.5f, 0.6f, 0.8f));
            Mats.SetFloat(hairMat, "_BandSoftness", 0.12f);
            Mats.SetFloat(hairMat, "_AmbientStrength", 0.34f);
            Mats.SetFloat(hairMat, "_Translucency", 0.3f);
            Mats.SetFloat(hairMat, "_WindAmount", 0.14f);
            Mats.SetFloat(hairMat, "_WindSpeed", 1.2f);
            CharObj("SeaElderSeaweedHair", head, hair, hairMat, Vector3.zero, id);
            // A few shells in the hair.
            var hairShells = new B();
            foreach (var hd in new[] { new Vector3(-0.5f, 0.75f, 0.2f), new Vector3(0.6f, 0.55f, 0.1f), new Vector3(0.2f, 0.9f, -0.3f) })
            {
                Vector3 n = hs.Normal(hd);
                hairShells.Append(CastScallop(0.05f, shellA, shellB), Matrix4x4.TRS(hs.Surface(hd) + n * 0.04f, Quaternion.LookRotation(Vector3.Cross(n, Vector3.right).normalized, n), Vector3.one), Color.white);
            }
            CharObj("SeaElderHairShells", head, hairShells, shellMat, Vector3.zero, id);

            // ---------------------------------------------------------- a soft cyan light from the helix
            var lightGo = new GameObject("Helix Light");
            lightGo.transform.SetParent(body, false);
            lightGo.transform.localPosition = CV(0f, 1.95f, 0.95f);
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = new Color(0.4f, 1f, 0.95f);
            light.range = 5f;
            light.intensity = 1.4f;
            light.shadows = LightShadows.None;

            var col = go.AddComponent<CapsuleCollider>();
            col.center = new Vector3(0f, 1.7f, 0f);
            col.height = 3.4f;
            col.radius = 0.75f;

            var cp = go.AddComponent<CastPresence>();
            cp.displayName = "The Sea Elder";
            cp.nameColor = new Color(0.38f, 0.86f, 0.9f);
            cp.voicePitch = 0.65f;
            cp.lines = new[]
            {
                "Hrrmm... a small one, carrying a Helix. Sit, sit. The tide is in no hurry, and neither am I.",
                "Every wave is a note, child. The sea has sung since before the first island rose, and it has never sung the same song twice.",
                "The hush has stolen the songs of the land, but listen beneath it. Down in the deep currents the old music still hums, where the silence cannot reach.",
                "When your own song falters, sing with the tide. The sea always answers one who truly listens.",
            };
            cp.talkRange = 7f;
            cp.talkHeight = 3.5f;
            cp.body = body;
            cp.head = head;
            cp.faceRange = 14f;
            cp.turnSpeed = 0.8f;
            cp.bobHeight = 0.012f;
            cp.bobSpeed = 0.5f;
            cp.swayDegrees = 0.8f;
            cp.breathAmount = 0.012f;
            cp.glows = new[] { currentsR, helixR, veinR };
            cp.glowPulse = 0.22f;
            cp.glowSpeed = 1.3f;
            cp.lights = new[] { light };
            CastWireFace(cp, hr);
            if (UseStylisedSeaElder) AsaRealisticTrial.BuildCastBody("elder", body, cp); // painted figure from the concept sheet
            return go;
        }

        // =====================================================================
        // The Song Spirit
        // =====================================================================

        private static GameObject CastBuildSongSpirit(Mats m, Material fx, SongStone stone)
        {
            var id = Quaternion.identity;
            var go = new GameObject("The Song Spirit");
            var body = new GameObject("Body").transform;
            body.SetParent(go.transform, false);
            body.localPosition = new Vector3(0f, 0.12f, 0f); // she floats a hand's breadth above the grass

            Color blue = new Color(0.6f, 0.76f, 0.95f), cream = new Color(0.97f, 0.93f, 0.85f), skinC = new Color(0.93f, 0.75f, 0.62f);
            Color gold = new Color(0.96f, 0.78f, 0.4f), nail = new Color(0.95f, 0.72f, 0.66f);

            // ---------------------------------------------------------- bodice, arms and hands
            var s = new CreatureShape(0.012f);
            s.Ellipsoid(CV(0f, 0.98f, 0f), CV(0.15f, 0.1f, 0.12f), id, blue, 0f);
            s.Capsule(CV(0f, 1.0f, 0f), CV(0f, 1.3f, 0f), 0.11f, 0.13f, blue, 0.05f);
            s.Ellipsoid(CV(0f, 1.36f, 0.02f), CV(0.15f, 0.11f, 0.1f), id, blue, 0.05f);
            s.Capsule(CV(0f, 1.44f, 0f), CV(0f, 1.66f, 0.012f), 0.045f, 0.038f, skinC, 0.03f);
            for (int k = 0; k < 2; k++)
            {
                float sx = k == 0 ? -1f : 1f;
                s.Ellipsoid(CV(sx * 0.06f, 1.355f, 0.07f), CV(0.062f, 0.058f, 0.05f), id, blue, 0.03f);
                s.Ellipsoid(CV(sx * 0.15f, 1.47f, -0.005f), CV(0.07f, 0.055f, 0.065f), id, blue, 0.04f);
                Vector3 sh = CV(sx * 0.17f, 1.46f, 0f), el = CV(sx * 0.38f, 1.25f, 0.07f), wr = CV(sx * 0.58f, 1.1f, 0.16f);
                s.Capsule(sh, el, 0.045f, 0.038f, blue, 0.03f);
                s.Capsule(el, wr, 0.038f, 0.03f, blue, 0.02f);
                s.PaintCapsule(Vector3.Lerp(el, wr, 0.6f), wr, 0.046f, 0.038f, gold, 0.006f);
                Vector3 d = (wr - el).normalized;
                CreatureHand(s, wr + d * 0.012f, new Vector3(sx * 0.55f, -0.45f, 0.45f), sx, 0.62f, skinC, nail, false);
            }
            s.PaintEllipsoid(CV(0f, 1.48f, 0.08f), CV(0.075f, 0.07f, 0.06f), id, skinC, 0.012f);   // the V of the neckline
            s.PaintEllipsoid(CV(0f, 1.24f, 0.1f), CV(0.05f, 0.2f, 0.06f), id, cream, 0.015f);      // cream front panel
            var sb = new B();
            s.Mesh(sb, 0.011f, 0.03f, 0.3f);
            var bodyMat = Mats.Toon("SongSpiritBody", Color.white, vertexColor: true);
            Mats.SetColor(bodyMat, "_ShadeColor", new Color(0.72f, 0.74f, 0.9f));
            Mats.SetColor(bodyMat, "_OutlineColor", new Color(0.3f, 0.3f, 0.45f));
            Mats.SetColor(bodyMat, "_RimColor", new Color(1f, 0.92f, 0.7f));
            Mats.SetFloat(bodyMat, "_RimStrength", 0.55f);
            Mats.SetFloat(bodyMat, "_AmbientStrength", 0.42f);
            Mats.SetFloat(bodyMat, "_BandSoftness", 0.16f);
            Mats.SetFloat(bodyMat, "_OutlineWidth", 1f);
            CharObj("SongSpiritBody", body, sb, bodyMat, Vector3.zero, id);

            // ---------------------------------------------------------- the golden helix down her bodice
            var helix = new B();
            CastHelixGlyph(helix, (x, t) => CreatureSurface(s, CV(x, Mathf.Lerp(1.08f, 1.42f, t), 0f), Vector3.forward) + Vector3.forward * 0.006f,
                0.028f, 2.2f, 0.0065f, 40, 9, Color.white, 1f);
            var goldGlow = CreatureGlowMaterial("SongSpiritGold", new Color(1f, 0.82f, 0.42f), 2.4f, 0.2f, 2f);
            var helixR = CharObj("SongSpiritHelix", body, helix, goldGlow, Vector3.zero, id, false).GetComponent<Renderer>();

            // ---------------------------------------------------------- skirts: a cream underskirt, a sky-blue overskirt open at the front
            var silk = Mats.Toon("SongSpiritSkyBlue", blue);
            Mats.SetColor(silk, "_ShadeColor", new Color(0.5f, 0.6f, 0.86f));
            Mats.SetFloat(silk, "_BandSoftness", 0.18f);
            Mats.SetFloat(silk, "_AmbientStrength", 0.42f);
            Mats.SetFloat(silk, "_RimStrength", 0.5f);
            Mats.SetColor(silk, "_RimColor", new Color(1f, 0.95f, 0.8f));
            var creamMat = Mats.Toon("SongSpiritCream", cream);
            Mats.SetColor(creamMat, "_ShadeColor", new Color(0.82f, 0.78f, 0.82f));
            Mats.SetFloat(creamMat, "_BandSoftness", 0.18f);
            Mats.SetFloat(creamMat, "_AmbientStrength", 0.42f);
            Vector3[] underKeys =
            {
                new Vector3(0f, 0.6f, 0.55f), new Vector3(0.25f, 0.47f, 0.43f), new Vector3(0.55f, 0.32f, 0.29f),
                new Vector3(0.8f, 0.2f, 0.18f), new Vector3(0.95f, 0.15f, 0.13f), new Vector3(1.02f, 0.12f, 0.1f),
            };
            System.Func<float, float, float> underFold = (th, y) => 1f + CharSmooth(0.9f, 0.1f, y) * (0.035f * Mathf.Sin(th * 11f) + 0.02f * Mathf.Sin(th * 19f + 1f));
            System.Func<float, float, float> underHem = (th, y) => CharSmooth(0.4f, 0f, y) * 0.02f * Mathf.Sin(th * 7f);
            CharObj("SongSpiritUnderskirt", body, CharLathe(underKeys, 56, 40, underFold, underHem), creamMat, Vector3.zero, id);
            Vector3[] overKeys =
            {
                new Vector3(0.12f, 0.62f, 0.57f), new Vector3(0.35f, 0.5f, 0.46f), new Vector3(0.6f, 0.35f, 0.32f),
                new Vector3(0.82f, 0.22f, 0.2f), new Vector3(0.97f, 0.165f, 0.145f), new Vector3(1.06f, 0.13f, 0.115f),
            };
            System.Func<float, float, float> overFold = (th, y) => 1.08f + CharSmooth(0.95f, 0.15f, y) * (0.05f * Mathf.Sin(th * 9f + 0.4f) + 0.025f * Mathf.Sin(th * 15f));
            System.Func<float, float, float> overLift = (th, y) => CharSmooth(0.95f, 0.12f, y) * 0.32f * Mathf.Pow(Mathf.Max(0f, Mathf.Sin(th)), 4f);
            CharObj("SongSpiritOverskirt", body, CharLathe(overKeys, 64, 44, overFold, overLift), silk, Vector3.zero, id);

            var goldMat = Mats.Toon("SongSpiritGoldTrim", gold);
            Mats.SetColor(goldMat, "_SpecColor", new Color(1f, 0.95f, 0.75f));
            Mats.SetFloat(goldMat, "_SpecSize", 0.12f);
            Mats.SetFloat(goldMat, "_RimStrength", 0.6f);
            var trim = new B();
            {
                // Gold trim along the overskirt hem (it follows the folds and the front opening).
                const int n = 72;
                var pts = new Vector3[n];
                var ups = new Vector3[n];
                for (int i = 0; i < n; i++)
                {
                    float th = i / (float)n * Mathf.PI * 2f;
                    Vector3 p = CastLatheAt(overKeys, overFold, overLift, th, 0f);
                    pts[i] = new Vector3(p.x * 1.01f, p.y + 0.005f, p.z * 1.01f);
                    ups[i] = new Vector3(Mathf.Cos(th), 0f, Mathf.Sin(th));
                }
                trim.Append(CharTube(pts, ups, v => 0.012f, v => 0.006f, n * 3, 8, true), Matrix4x4.identity, Color.white);
            }
            // Gold belt with a blue gem, and a fine gold chain hanging from it.
            trim.Append(CharRing(CV(0f, 1.06f, 0f), Vector3.up, 0.155f, 0.135f, 0.022f, 0.012f, 28), Matrix4x4.identity, Color.white);
            trim.Append(CharLimb(new[] { CV(0f, 1.04f, 0.14f), CV(0f, 0.9f, 0.17f), CV(0.005f, 0.74f, 0.21f) }, 0.004f, 0.004f, Vector3.forward, 0.2f), Matrix4x4.identity, Color.white);
            trim.Append(CharEllipsoid(new Vector3(0.012f, 0.03f, 0.012f), 12, 10), Matrix4x4.Translate(CV(0.005f, 0.71f, 0.21f)), Color.white);
            var gemMat = Mats.Toon("SongSpiritGem", new Color(0.35f, 0.75f, 1f));
            Mats.SetColor(gemMat, "_SpecColor", Color.white);
            Mats.SetFloat(gemMat, "_SpecSize", 0.2f);
            Mats.SetFloat(gemMat, "_RimStrength", 0.8f);
            Mats.SetColor(gemMat, "_EmissionColor", new Color(0.1f, 0.3f, 0.5f));
            CharObj("SongSpiritBeltGem", body, CharEllipsoid(new Vector3(0.022f, 0.032f, 0.012f), 16, 10, 0.55f), gemMat, CV(0f, 1.055f, 0.142f), id);

            // ---------------------------------------------------------- layered white feathers and the great sleeves
            var feathers = new B();
            Color fRoot = new Color(0.98f, 0.97f, 0.95f), fTip = new Color(0.82f, 0.86f, 0.95f), fGold = new Color(0.95f, 0.8f, 0.48f);
            for (int k = 0; k < 2; k++)
            {
                float sx = k == 0 ? -1f : 1f;
                // Down the front of the gown, either side of the opening.
                for (int c = 0; c < 3; c++)
                    for (int r = 0; r < 6; r++)
                    {
                        float th = Mathf.PI * 0.5f - sx * (0.4f + c * 0.27f + r * 0.02f);
                        float v = 0.9f - r * 0.1f - c * 0.02f;
                        Vector3 p = CastLatheAt(overKeys, overFold, overLift, th, v);
                        Vector3 o = new Vector3(p.x, 0f, p.z).normalized;
                        Vector3 along = (Vector3.down + o * 0.28f + new Vector3(sx * 0.12f, 0f, 0f)).normalized;
                        CastFeather(feathers, p + o * 0.012f, along, o, RRange(0.16f, 0.21f), 0.032f, fRoot, fTip, 0.6f);
                    }
                // The feathered capelet on the shoulders (gold at the roots).
                for (int r = 0; r < 2; r++)
                    for (int i = 0; i < 7; i++)
                    {
                        float a = Mathf.Lerp(-70f, 70f, i / 6f) * Mathf.Deg2Rad;
                        float e = (r == 0 ? 40f : 12f) * Mathf.Deg2Rad;
                        Vector3 dir = new Vector3(sx * Mathf.Cos(e) * Mathf.Cos(a), Mathf.Sin(e), Mathf.Cos(e) * Mathf.Sin(a)).normalized;
                        Vector3 at = CreatureSurface(s, CV(sx * 0.15f, 1.46f, 0f), dir, 0.4f);
                        Vector3 along = (Vector3.down * 1f + dir * 0.6f).normalized;
                        CastFeather(feathers, at + dir * 0.006f, along, dir, r == 0 ? 0.12f : 0.16f, 0.03f, fGold, fRoot, 0.3f);
                    }
            }
            var featherMat = Mats.Toon("SongSpiritFeathers", Color.white, vertexColor: true, outline: false);
            Mats.SetColor(featherMat, "_ShadeColor", new Color(0.78f, 0.8f, 0.92f));
            Mats.SetFloat(featherMat, "_BandSoftness", 0.16f);
            Mats.SetFloat(featherMat, "_AmbientStrength", 0.45f);
            Mats.SetFloat(featherMat, "_WindAmount", 0.03f);
            Mats.SetFloat(featherMat, "_WindSpeed", 2f);
            CharObj("SongSpiritFeathers", body, feathers, featherMat, Vector3.zero, id);

            var sleeves = new B();
            for (int k = 0; k < 2; k++)
            {
                float sx = k == 0 ? -1f : 1f;
                Vector3 sh = CV(sx * 0.2f, 1.43f, -0.02f), wr = CV(sx * 0.58f, 1.07f, 0.14f);
                System.Func<float, Vector3> top = u => Vector3.Lerp(sh, wr, u) + Vector3.down * 0.035f;
                System.Func<float, Vector3> bottom = u => new Vector3(sx * (0.62f + 0.12f * u), 0.34f + 0.12f * u * u, -0.06f + 0.16f * u);
                System.Func<float, float, Vector3> P = (u, t) =>
                {
                    Vector3 a = top(u), bb = bottom(u);
                    Vector3 q = Vector3.Lerp(a, bb, t);
                    q += new Vector3(sx, 0f, 0.15f).normalized * (0.03f * Mathf.Sin(u * 10f + t * 4f) * t);
                    q += Vector3.back * (0.07f * t * t);
                    return q;
                };
                CastSheet(sleeves, P, 12, 16, (u, t) => { var c = Color.Lerp(blue, new Color(0.9f, 0.93f, 0.99f), t * 0.85f); c.a = t * 0.8f; return c; }, 0.006f);
                // Gold trim along the sleeve's hanging edge.
                var edge = new Vector3[14];
                for (int i = 0; i < edge.Length; i++) edge[i] = P(i / (edge.Length - 1f), 1f);
                trim.Append(CharTube(edge, CharFill(new Vector3(sx, 0f, 0f), edge.Length), v => 0.008f, v => 0.006f, 40, 6), Matrix4x4.identity, Color.white);
            }
            var sleeveMat = Mats.Toon("SongSpiritSleeves", Color.white, vertexColor: true, outline: false);
            Mats.SetColor(sleeveMat, "_ShadeColor", new Color(0.62f, 0.7f, 0.9f));
            Mats.SetFloat(sleeveMat, "_BandSoftness", 0.22f);
            Mats.SetFloat(sleeveMat, "_AmbientStrength", 0.45f);
            Mats.SetFloat(sleeveMat, "_Translucency", 0.6f);
            Mats.SetFloat(sleeveMat, "_WindAmount", 0.1f);
            Mats.SetFloat(sleeveMat, "_WindSpeed", 1.3f);
            CharObj("SongSpiritSleeves", body, sleeves, sleeveMat, Vector3.zero, id);
            CharObj("SongSpiritTrim", body, trim, goldMat, Vector3.zero, id);

            // ---------------------------------------------------------- head: serene face, braided crown, long white-gold hair
            var skinMat = Mats.Toon("SongSpiritSkin", skinC);
            Mats.SetColor(skinMat, "_ShadeColor", new Color(0.84f, 0.6f, 0.56f));
            Mats.SetColor(skinMat, "_RimColor", new Color(1f, 0.92f, 0.7f));
            Mats.SetFloat(skinMat, "_RimStrength", 0.45f);
            var hairSolid = Mats.Toon("SongSpiritHair", new Color(0.97f, 0.92f, 0.8f));
            Mats.SetColor(hairSolid, "_ShadeColor", new Color(0.84f, 0.74f, 0.62f));
            Mats.SetColor(hairSolid, "_SpecColor", new Color(1f, 0.95f, 0.8f));
            Mats.SetFloat(hairSolid, "_SpecSize", 0.04f);
            var hs = new CharHead { C = new Vector3(0f, 0.12f, 0f), R = new Vector3(0.215f, 0.25f, 0.22f), Jaw = 0.2f, Chin = 0.01f, Cheek = 0.006f, Back = 0.02f };
            var st = new CharFaceStyle
            {
                EyeX = 0.088f, EyeY = 0f, EyeA = 0.044f, EyeB = 0.048f, EyeDepth = 0.011f, EyeRoll = 4f,
                IrisW = 0.66f, IrisH = 0.7f, IrisY = -0.04f, LashW = 0.005f,
                BrowY = 0.085f, BrowIn = 0.035f, BrowOut = 0.14f, BrowW = 0.008f, BrowArch = 0.012f, BrowThick = 0.004f,
                MouthY = -0.125f, MouthScale = 0.85f,
                White = m.EyeWhite, Iris = CharIrisMat("SongSpiritIris", new Color(0.86f, 0.62f, 0.24f)), Pupil = m.Eye, Shine = CharShineMat(),
                Lash = CharLashMat("SongSpiritLash", new Color(0.45f, 0.32f, 0.2f)), Brow = hairSolid, Mouth = CharMouthMat(),
            };
            var hr = CastHead(body, "SongSpirit", new Vector3(0f, 1.635f, 0.012f), 0.5f, hs, st, skinMat, "Smile");
            var head = hr.Head;
            {
                Vector3 nd = hs.FaceDir(0f, -0.05f);
                CharObj("SongSpiritNose", head, CharEllipsoid(new Vector3(0.02f, 0.022f, 0.022f), 14, 10), skinMat, hs.OnDir(nd, 0.006f), Quaternion.LookRotation(hs.Normal(nd), Vector3.up));
                foreach (float sx in new[] { -1f, 1f })
                    CharObj(sx < 0f ? "SongSpiritEarL" : "SongSpiritEarR", head, CharEllipsoid(new Vector3(0.022f, 0.04f, 0.03f), 14, 10), skinMat,
                        hs.OnDir(new Vector3(sx, -0.05f, 0.05f), -0.006f), Quaternion.Euler(0f, -sx * 12f, 0f));
                var blush = Mats.Toon("SongSpiritBlush", new Color(1f, 0.7f, 0.64f), outline: false);
                Mats.SetColor(blush, "_ShadeColor", new Color(0.94f, 0.6f, 0.58f));
                foreach (float sx in new[] { -1f, 1f })
                    CharObj(sx < 0f ? "SongSpiritCheekL" : "SongSpiritCheekR", head, CharFaceDecal(hs, new Vector2(sx * 0.12f, -0.07f), new Vector2(0.03f, 0.016f), 0.0012f, 0.0016f), blush, Vector3.zero, id, false);
            }
            CharObj("SongSpiritHairCap", head, CharHairCap(hs, 0.62f, 0.05f, -0.75f, 0.026f, 10, 0.01f), hairSolid, Vector3.zero, id);
            var crown = new B();
            crown.Append(CharRing(hs.C + new Vector3(0f, 0.12f, -0.03f), new Vector3(0f, 1f, 0.25f), 0.205f, 0.2f, 0.028f, 0.026f, 40, null, th => 0.75f + 0.35f * Mathf.Abs(Mathf.Sin(th * 14f))),
                Matrix4x4.identity, Color.white);
            CharObj("SongSpiritBraids", head, crown, hairSolid, Vector3.zero, id);
            var tiara = new B();
            tiara.Append(CharRing(hs.C + new Vector3(0f, 0.15f, 0f), new Vector3(0f, 1f, 0.35f), 0.2f, 0.2f, 0.01f, 0.006f, 36), Matrix4x4.identity, Color.white);
            {
                Vector3 gd = hs.FaceDir(0f, 0.2f);
                Vector3 gn = hs.Normal(gd);
                Vector3 gp = hs.OnDir(gd, 0.035f);
                foreach (float sx in new[] { -1f, 1f })
                    tiara.Append(CharEllipsoid(new Vector3(0.032f, 0.012f, 0.006f), 12, 8), Matrix4x4.TRS(gp + new Vector3(sx * 0.03f, 0.008f, -0.004f), Quaternion.LookRotation(gn, Vector3.up) * Quaternion.Euler(0f, 0f, sx * 35f), Vector3.one), Color.white);
                foreach (float sx in new[] { -1f, 1f })
                    tiara.Append(CharEllipsoid(new Vector3(0.01f, 0.022f, 0.01f), 10, 8), Matrix4x4.Translate(hs.OnDir(new Vector3(sx, -0.38f, 0.1f), 0.002f)), Color.white);
                CharObj("SongSpiritTiaraGem", head, CharEllipsoid(new Vector3(0.024f, 0.036f, 0.012f), 16, 10, 0.55f), gemMat, gp + gn * 0.006f, Quaternion.LookRotation(gn, Vector3.up));
            }
            CharObj("SongSpiritTiara", head, tiara, goldMat, Vector3.zero, id);

            var hair = new B();
            Color hRoot = new Color(0.97f, 0.94f, 0.84f);
            float[] rows = { 0.7f, 0.3f, -0.1f };
            int[] counts = { 8, 9, 9 };
            for (int row = 0; row < rows.Length; row++)
                for (int i = 0; i < counts[row]; i++)
                {
                    float spread = row == 0 ? 0.55f : 0.85f;
                    float x = Mathf.Lerp(-spread, spread, i / (counts[row] - 1f)) + RRange(-0.03f, 0.03f);
                    float y = rows[row];
                    Vector3 dir = new Vector3(x, y, -Mathf.Sqrt(Mathf.Max(0.05f, 1f - x * x - y * y)));
                    Vector3 n = hs.Normal(dir);
                    Vector3 root = hs.Surface(dir) + n * 0.008f;
                    float w1 = RRange(-0.08f, 0.08f), w2 = RRange(-0.08f, 0.08f), w3 = RRange(-0.08f, 0.08f);
                    var ctrl = new[]
                    {
                        root, root + n * 0.05f + new Vector3(0f, -0.05f, -0.05f),
                        new Vector3(root.x * 1.3f, -0.4f, -0.46f), new Vector3(root.x * 1.35f + w1, -1.0f, -0.62f),
                        new Vector3(root.x * 1.25f + w2, -1.6f, -0.78f), new Vector3(root.x * 1.1f + w3, -2.0f - RRange(0f, 0.2f), -0.9f),
                    };
                    Color tip = Color.Lerp(new Color(0.97f, 0.88f, 0.62f), new Color(0.93f, 0.8f, 0.52f), RRange(0f, 1f));
                    CastRibbon(hair, ctrl, 0.07f, 0.06f, 0.022f, hRoot, tip, n, 0f, 0.8f, 22, 0.06f, RRange(0f, 6f), true);
                }
            foreach (float sx in new[] { -1f, 1f })
                for (int j = 0; j < 2; j++)
                {
                    Vector3 dir = new Vector3(sx * 0.95f, 0.1f - j * 0.15f, 0.1f - j * 0.15f);
                    Vector3 n = hs.Normal(dir);
                    Vector3 root = hs.Surface(dir) + n * 0.008f;
                    var ctrl = new[] { root, root + n * 0.04f + Vector3.down * 0.1f, new Vector3(sx * 1.05f, -0.5f, -0.25f), new Vector3(sx * (1.0f + j * 0.08f), -1.3f, -0.36f), new Vector3(sx * 0.92f, -1.75f, -0.5f) };
                    CastRibbon(hair, ctrl, 0.065f, 0.055f, 0.02f, hRoot, new Color(0.95f, 0.85f, 0.6f), n, 0f, 0.8f, 18, 0.06f, j * 2.3f + sx, true);
                }
            var hairMat = Mats.Toon("SongSpiritHairLocks", Color.white, vertexColor: true, outline: false);
            Mats.SetColor(hairMat, "_ShadeColor", new Color(0.86f, 0.78f, 0.7f));
            Mats.SetColor(hairMat, "_SpecColor", new Color(1f, 0.95f, 0.8f));
            Mats.SetFloat(hairMat, "_SpecSize", 0.04f);
            Mats.SetFloat(hairMat, "_BandSoftness", 0.14f);
            Mats.SetFloat(hairMat, "_AmbientStrength", 0.45f);
            Mats.SetFloat(hairMat, "_WindAmount", 0.08f);
            Mats.SetFloat(hairMat, "_WindSpeed", 1f);
            CharObj("SongSpiritHairLocks", head, hair, hairMat, Vector3.zero, id);

            // ---------------------------------------------------------- the halo: a glowing gold ring with star points
            var halo = new GameObject("Halo").transform;
            halo.SetParent(body, false);
            halo.localPosition = CV(0f, 1.76f, -0.17f);
            var ring = new B();
            ring.Append(CharRing(Vector3.zero, Vector3.forward, 0.34f, 0.34f, 0.016f, 0.012f, 64), Matrix4x4.identity, Color.white);
            for (int i = 0; i < 8; i++)
            {
                float a = i * Mathf.PI * 0.25f + Mathf.PI * 0.5f;
                float len = (i & 1) == 0 ? 0.26f : 0.13f;
                Vector3 d = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f);
                var pts = new[] { d * 0.3f, d * (0.34f + len * 0.3f), d * (0.34f + len) };
                // Star points with soft rounded tips (storybook, not needles).
                ring.Append(CharTube(pts, CharFill(Vector3.forward, 3), v => 0.022f * (0.25f + 0.75f * Mathf.Pow(1f - v, 1.3f)) * CharCapStart(v, 0.2f) * CharCapEnd(v, 0.12f),
                    v => 0.006f * (1f - v * 0.6f) * CharCapEnd(v, 0.12f), 16, 8), Matrix4x4.identity, Color.white);
            }
            CastWhite(ring);
            var haloR = CharObj("SongSpiritHaloRing", halo, ring, goldGlow, Vector3.zero, id, false).GetComponent<Renderer>();
            var soft = new B();
            soft.Append(CharRing(Vector3.zero, Vector3.forward, 0.34f, 0.34f, 0.05f, 0.03f, 48), Matrix4x4.identity, Color.white);
            soft.Append(CharEllipsoid(new Vector3(0.3f, 0.3f, 0.01f), 32, 12), Matrix4x4.Translate(CV(0f, 0f, -0.02f)), Color.white);
            CastWhite(soft);
            var softGlow = CreatureGlowMaterial("SongSpiritHaloSoft", new Color(1f, 0.86f, 0.55f), 0.28f, 0.15f, 1.2f);
            Mats.SetFloat(softGlow, "_FresnelStrength", 0f);
            var softR = CharObj("SongSpiritHaloSoft", halo, soft, softGlow, Vector3.zero, id, false).GetComponent<Renderer>();

            var lights = new List<Light>();
            foreach (var (at, range, inten) in new[] { (CV(0f, 1.76f, -0.1f), 6f, 1.8f), (CV(0f, 1.25f, 0.3f), 3f, 0.8f) })
            {
                var lg = new GameObject("Spirit Light");
                lg.transform.SetParent(body, false);
                lg.transform.localPosition = at;
                var l = lg.AddComponent<Light>();
                l.type = LightType.Point;
                l.color = new Color(1f, 0.86f, 0.58f);
                l.range = range;
                l.intensity = inten;
                l.shadows = LightShadows.None;
                lights.Add(l);
            }

            var cp = go.AddComponent<CastPresence>();
            cp.displayName = "The Song Spirit";
            cp.nameColor = new Color(1f, 0.86f, 0.52f);
            cp.voicePitch = 1.55f;
            cp.lines = new[]
            {
                "You heard me... After so long in the silence, someone answered.",
                "I am the voice that sleeps in this stone. Every song on this island once passed through me, and the hush has stolen all but a whisper.",
                "Carry the Helix to the singing places, Asa. Wake each one, and the island will remember its music. I will be listening.",
            };
            cp.appearance = CastPresence.Appearance.AfterStoneRestored;
            cp.stone = stone;
            cp.speakOnAppear = true;
            cp.appearSeconds = 2f;
            cp.talkRange = 3f;
            cp.talkHeight = 2.5f;
            cp.body = body;
            cp.head = head;
            cp.faceRange = 9f;
            cp.turnSpeed = 1.8f;
            cp.bobHeight = 0.05f;
            cp.bobSpeed = 0.5f;
            cp.swayDegrees = 1.4f;
            cp.breathAmount = 0.008f;
            cp.spinner = halo;
            cp.spinAxis = Vector3.forward;
            cp.spinSpeed = 6f;
            cp.glows = new[] { helixR, haloR, softR };
            cp.glowPulse = 0.18f;
            cp.glowSpeed = 1.1f;
            cp.lights = lights.ToArray();
            CastWireFace(cp, hr);
            if (UseStylisedSongSpirit) AsaRealisticTrial.BuildCastBody("spirit", body, cp);
            return go;
        }

        // =====================================================================
        // The Maestro
        // =====================================================================

        private static GameObject CastBuildMaestro(Mats m, Material fx)
        {
            var id = Quaternion.identity;
            var go = new GameObject("The Maestro");
            var body = new GameObject("Body").transform;
            body.SetParent(go.transform, false);
            body.localScale = Vector3.one * 1.08f; // tall and gaunt: ~2.3 m

            Color black = new Color(0.085f, 0.075f, 0.1f), blackL = new Color(0.17f, 0.15f, 0.2f), vio = new Color(0.36f, 0.17f, 0.48f), vioD = new Color(0.21f, 0.1f, 0.29f);
            Color skinG = new Color(0.73f, 0.73f, 0.77f), leather = new Color(0.12f, 0.1f, 0.11f), nail = new Color(0.55f, 0.55f, 0.6f);

            // ---------------------------------------------------------- body sculpt (the baton arm is separate, so it can conduct)
            var s = new CreatureShape(0.012f);
            for (int k = 0; k < 2; k++)
            {
                float sx = k == 0 ? -1f : 1f;
                s.Capsule(CV(sx * 0.095f, 0.12f, 0.01f), CV(sx * 0.105f, 0.95f, 0f), 0.055f, 0.072f, black, 0.02f);
                s.Capsule(CV(sx * 0.095f, 0.08f, 0.02f), CV(sx * 0.1f, 0.55f, 0.01f), 0.062f, 0.068f, leather, 0.02f); // tall boots
                s.Ellipsoid(CV(sx * 0.095f, 0.055f, 0.1f), CV(0.062f, 0.055f, 0.15f), id, leather, 0.03f);
                s.Sphere(CV(sx * 0.095f, 0.06f, -0.03f), 0.055f, leather, 0.02f);
                s.Ellipsoid(CV(sx * 0.1f, 0.56f, 0.035f), CV(0.075f, 0.06f, 0.07f), id, leather, 0.02f);           // folded cuffs
                s.Ellipsoid(CV(sx * 0.21f, 1.72f, 0f), CV(0.1f, 0.075f, 0.1f), id, black, 0.04f);                   // shoulders
                s.Ellipsoid(CV(sx * 0.25f, 1.76f, -0.01f), CV(0.14f, 0.05f, 0.13f), Quaternion.Euler(0f, 0f, -sx * 18f), vioD, 0.02f); // pauldron
            }
            s.Ellipsoid(CV(0f, 0.98f, 0f), CV(0.16f, 0.11f, 0.11f), id, black, 0.04f);
            s.Capsule(CV(0f, 1.0f, 0f), CV(0f, 1.62f, 0f), 0.13f, 0.155f, black, 0.05f);
            s.Ellipsoid(CV(0f, 1.56f, 0.02f), CV(0.19f, 0.15f, 0.12f), id, black, 0.05f);
            s.Capsule(CV(0f, 1.7f, 0f), CV(0f, 1.9f, 0.015f), 0.048f, 0.042f, skinG, 0.02f);
            {
                // Left arm, held out with the palm open.
                Vector3 sh = CV(-0.24f, 1.72f, 0f), el = CV(-0.47f, 1.5f, 0.12f), wr = CV(-0.68f, 1.38f, 0.3f);
                s.Capsule(sh, el, 0.05f, 0.044f, black, 0.02f);
                s.Capsule(el, wr, 0.044f, 0.037f, black, 0.015f);
                s.PaintCapsule(Vector3.Lerp(el, wr, 0.75f), wr, 0.05f, 0.043f, vio, 0.006f);
                CreatureHand(s, wr + (wr - el).normalized * 0.012f, new Vector3(-0.55f, -0.25f, 0.8f), -1f, 0.82f, skinG, nail, false);
            }
            s.ClipPlane(CV(0f, 0.003f, 0f), Vector3.down, 0.01f);
            var sb = new B();
            s.Mesh(sb, 0.012f, 0.03f, 0.35f);
            var bodyMat = Mats.Toon("MaestroBody", Color.white, vertexColor: true);
            Mats.SetColor(bodyMat, "_ShadeColor", new Color(0.55f, 0.5f, 0.72f));
            Mats.SetColor(bodyMat, "_OutlineColor", new Color(0.03f, 0.02f, 0.05f));
            Mats.SetColor(bodyMat, "_RimColor", new Color(0.72f, 0.55f, 1f));
            Mats.SetFloat(bodyMat, "_RimStrength", 0.5f);
            Mats.SetFloat(bodyMat, "_AmbientStrength", 0.3f);
            Mats.SetFloat(bodyMat, "_BandSoftness", 0.1f);
            Mats.SetColor(bodyMat, "_SpecColor", new Color(0.4f, 0.38f, 0.45f));
            Mats.SetFloat(bodyMat, "_SpecSize", 0.04f);
            CharObj("MaestroBody", body, sb, bodyMat, Vector3.zero, id);

            // ---------------------------------------------------------- the long black coat
            var coatMat = Mats.Toon("MaestroCoat", new Color(0.1f, 0.09f, 0.12f));
            Mats.SetColor(coatMat, "_ShadeColor", new Color(0.05f, 0.04f, 0.08f));
            Mats.SetColor(coatMat, "_RimColor", new Color(0.7f, 0.55f, 0.95f));
            Mats.SetFloat(coatMat, "_RimStrength", 0.45f);
            Mats.SetFloat(coatMat, "_AmbientStrength", 0.3f);
            Mats.Paint(coatMat, 0.1f, 5f);
            Vector3[] coatKeys =
            {
                new Vector3(0.7f, 0.3f, 0.26f), new Vector3(0.9f, 0.25f, 0.21f), new Vector3(1.05f, 0.205f, 0.17f), new Vector3(1.3f, 0.205f, 0.17f),
                new Vector3(1.52f, 0.235f, 0.185f), new Vector3(1.68f, 0.245f, 0.18f), new Vector3(1.78f, 0.2f, 0.14f),
            };
            System.Func<float, float, float> coatFold = (th, y) => 1f + CharSmooth(1.0f, 0.7f, y) * (0.06f * Mathf.Sin(th * 9f) + 0.04f * Mathf.Sin(th * 17f + 1f));
            System.Func<float, float, float> coatHem = (th, y) => CharSmooth(1.0f, 0.7f, y) * (0.1f * Mathf.Pow(Mathf.Max(0f, Mathf.Sin(th)), 2f) + 0.03f * Mathf.Sin(th * 11f));
            CharObj("MaestroCoat", body, CharLathe(coatKeys, 56, 48, coatFold, coatHem), coatMat, Vector3.zero, id);

            // ---------------------------------------------------------- tattered black and violet robes, sleeves and banners
            var cloth = new B();
            System.Func<float, float, float, float, float, System.Func<float, float, Vector3>> robeLayer = (th0, th1, rTop, rBot, yJag) => (u, t) =>
            {
                float th = Mathf.Lerp(th0, th1, u);
                float yb = 0.03f + yJag * (Mathf.Abs(Mathf.Sin(u * 21f)) * 0.6f + Mathf.Abs(Mathf.Sin(u * 47f + 1f)) * 0.4f);
                float rr = Mathf.Lerp(rTop, rBot, Mathf.Sqrt(Mathf.Clamp01(t)));
                float y = Mathf.Lerp(1.04f, yb, t);
                float wave = 0.025f * Mathf.Sin(u * 15f + t * 3f) * t;
                return new Vector3(Mathf.Cos(th) * (rr + wave), y, Mathf.Sin(th) * (rr + wave) * 0.88f);
            };
            float d2r = Mathf.Deg2Rad;
            CastSheet(cloth, robeLayer(160f * d2r, 380f * d2r, 0.22f, 0.48f, 0.05f), 40, 18,
                (u, t) => { var c = Color.Lerp(vioD, vio, t); c.a = t * 0.6f; return c; }, 0.006f);
            CastSheet(cloth, robeLayer(150f * d2r, 390f * d2r, 0.235f, 0.53f, 0.22f), 44, 18,
                (u, t) => { var c = Color.Lerp(black, blackL, t * 0.6f); c.a = t * 0.6f; return c; }, 0.006f);
            // Strips at the front sides of the waist.
            foreach (float sx in new[] { -1f, 1f })
                for (int i = 0; i < 3; i++)
                {
                    float th = (sx > 0f ? 35f : 145f) * d2r + i * 0.12f * sx;
                    Vector3 o = new Vector3(Mathf.Cos(th), 0f, Mathf.Sin(th));
                    Vector3 root = new Vector3(o.x * 0.26f, 1.02f, o.z * 0.23f);
                    CastStrip(cloth, root, (Vector3.down + o * 0.25f).normalized, o, RRange(0.45f, 0.65f), 0.045f, 0.035f, 0.006f, (i & 1) == 0 ? black : vioD, vio, 0.03f, RRange(0f, 6f), 0f, 0.7f, 0.05f);
                }
            // Wide tattered sleeve hanging from the left arm.
            {
                Vector3 el = CV(-0.47f, 1.5f, 0.12f), wr = CV(-0.68f, 1.38f, 0.3f);
                CastSheet(cloth, CastSleeveSheet(Vector3.Lerp(CV(-0.24f, 1.72f, 0f), el, 0.6f), wr - (wr - el).normalized * 0.03f), 14, 12,
                    (u, t) => { var c = Color.Lerp(black, vio, t * t); c.a = t * 0.8f; return c; }, 0.006f);
            }
            var clothMat = Mats.Toon("MaestroRobes", Color.white, vertexColor: true, outline: false);
            Mats.SetColor(clothMat, "_ShadeColor", new Color(0.5f, 0.45f, 0.66f));
            Mats.SetFloat(clothMat, "_BandSoftness", 0.14f);
            Mats.SetFloat(clothMat, "_AmbientStrength", 0.32f);
            Mats.SetColor(clothMat, "_RimColor", new Color(0.7f, 0.55f, 0.95f));
            Mats.SetFloat(clothMat, "_RimStrength", 0.35f);
            Mats.SetFloat(clothMat, "_WindAmount", 0.08f);
            Mats.SetFloat(clothMat, "_WindSpeed", 1.7f);
            CharObj("MaestroRobes", body, cloth, clothMat, Vector3.zero, id);

            // ---------------------------------------------------------- stoles with musical staves and treble clefs
            var stole = new B();
            var ink = new B();
            Color parchment = new Color(0.66f, 0.64f, 0.66f), parchmentD = new Color(0.5f, 0.48f, 0.52f);
            foreach (float sx in new[] { -1f, 1f })
            {
                float x = sx * 0.085f;
                var path = new List<Vector3>();
                for (int i = 0; i <= 12; i++)
                {
                    float v = 1f - i / 12f;
                    Vector3 k = CharSpline(coatKeys, v);
                    float th = Mathf.Acos(Mathf.Clamp(x / Mathf.Max(0.02f, k.y * coatFold(1.2f, k.x)), -1f, 1f));
                    Vector3 p = CastLatheAt(coatKeys, coatFold, coatHem, th, v);
                    path.Add(new Vector3(x, p.y, p.z + 0.016f));
                }
                Vector3 last = path[path.Count - 1];
                path.Add(last + new Vector3(0f, -0.08f, 0.015f));
                path.Add(last + new Vector3(0f, -0.18f, 0.02f));
                var ctrl = path.ToArray();
                CastRibbon(stole, ctrl, 0.05f, 0.05f, 0.006f, parchment, parchmentD, Vector3.forward, 0f, 0.3f, 30, 0f, 0f, true);
                // The five lines of a stave down the stole.
                for (int j = 0; j < 5; j++)
                {
                    var line = new Vector3[26];
                    var w = new float[line.Length]; var th = new float[line.Length]; var cols = new Color[line.Length];
                    for (int i = 0; i < line.Length; i++)
                    {
                        float t = Mathf.Lerp(0.04f, 0.78f, i / (line.Length - 1f));
                        CastFrameOn(ctrl, t, out Vector3 p, out Vector3 side, out Vector3 nrm);
                        line[i] = p + side * ((j - 2) * 0.016f) + nrm * 0.0065f;
                        w[i] = 0.0016f; th[i] = 0.0012f; cols[i] = Color.white;
                    }
                    CreatureTube(ink, line, w, th, cols, Vector3.up, 4, 0f, 0f, true, true);
                }
                foreach (float t in new[] { 0.3f, 0.62f })
                {
                    CastFrameOn(ctrl, t, out Vector3 p, out Vector3 side, out Vector3 nrm);
                    CastTrebleClef(ink, p + nrm * 0.008f, side, Vector3.Cross(nrm, side).normalized, 0.09f);
                }
            }
            CharObj("MaestroStoles", body, stole, clothMat, Vector3.zero, id);
            var inkMat = Mats.Toon("MaestroInk", new Color(0.12f, 0.1f, 0.15f), outline: false);
            Mats.SetColor(inkMat, "_ShadeColor", new Color(0.08f, 0.07f, 0.1f));
            CharObj("MaestroStaves", body, ink, inkMat, Vector3.zero, id, false);

            // ---------------------------------------------------------- belts, high collar, gothic mantle and organ pipes
            var silverMat = Mats.Toon("MaestroSilver", new Color(0.62f, 0.6f, 0.64f));
            Mats.SetColor(silverMat, "_SpecColor", new Color(0.95f, 0.95f, 1f));
            Mats.SetFloat(silverMat, "_SpecSize", 0.12f);
            Mats.SetFloat(silverMat, "_RimStrength", 0.5f);
            var bronzeMat = Mats.Toon("MaestroBronze", new Color(0.62f, 0.47f, 0.27f));
            Mats.SetColor(bronzeMat, "_SpecColor", new Color(1f, 0.85f, 0.6f));
            Mats.SetFloat(bronzeMat, "_SpecSize", 0.1f);
            var metal = new B();
            metal.Append(CharRing(CV(0f, 1.12f, 0f), Vector3.up, 0.218f, 0.183f, 0.018f, 0.008f, 32), Matrix4x4.identity, Color.white);
            metal.Append(CharRing(CV(0f, 1.2f, 0f), Vector3.up, 0.216f, 0.181f, 0.016f, 0.008f, 32), Matrix4x4.identity, Color.white);
            metal.Append(CharEllipsoid(new Vector3(0.022f, 0.028f, 0.008f), 12, 8, 0.5f), Matrix4x4.Translate(CV(0f, 1.12f, 0.19f)), Color.white);
            metal.Append(CharEllipsoid(new Vector3(0.018f, 0.022f, 0.008f), 12, 8, 0.5f), Matrix4x4.Translate(CV(0f, 1.2f, 0.188f)), Color.white);
            // The rail of the shoulder mantle, arching behind the shoulders, with pointed gothic arches and finials.
            var rail = new[] { CV(-0.37f, 1.8f, 0.06f), CV(-0.36f, 1.82f, -0.04f), CV(-0.3f, 1.85f, -0.13f), CV(-0.15f, 1.865f, -0.175f), CV(0f, 1.87f, -0.185f),
                               CV(0.15f, 1.865f, -0.175f), CV(0.3f, 1.85f, -0.13f), CV(0.36f, 1.82f, -0.04f), CV(0.37f, 1.8f, 0.06f) };
            metal.Append(CharTube(rail, CharFill(Vector3.up, rail.Length), v => 0.012f, v => 0.012f, 80, 8), Matrix4x4.identity, Color.white);
            const int archN = 16;
            for (int i = 0; i < archN; i++)
            {
                Vector3 a = CharSpline(rail, i / (float)archN), bb = CharSpline(rail, (i + 1f) / archN);
                Vector3 mid = (a + bb) * 0.5f + Vector3.down * 0.065f;
                metal.Append(CharTube(new[] { a, Vector3.Lerp(a, mid, 0.6f) + Vector3.down * 0.01f, mid, Vector3.Lerp(bb, mid, 0.6f) + Vector3.down * 0.01f, bb },
                    CharFill(Vector3.up, 5), v => 0.0055f, v => 0.0055f, 20, 6), Matrix4x4.identity, Color.white);
                metal.Append(CharLimb(new[] { a, a + Vector3.down * 0.05f }, 0.008f, 0.0015f, Vector3.forward, 0.15f, -1f, 8, 6), Matrix4x4.identity, Color.white);
            }
            var collar = CharRing(CV(0f, 1.93f, -0.005f), Vector3.up, 0.086f, 0.081f, 0.075f, 0.018f, 28, th => 0.025f * Mathf.Max(0f, -Mathf.Sin(th)));
            CharObj("MaestroCollar", body, collar, coatMat, Vector3.zero, id);

            var pipes = new B();
            var pipeDark = new B();
            var bands = new B();
            var mistPoints = new List<Transform>();
            var mistRoot = new GameObject("Pipe Mouths").transform;
            mistRoot.SetParent(body, false);
            for (int k = 0; k < 2; k++)
            {
                float sx = k == 0 ? -1f : 1f;
                for (int i = 0; i < 9; i++)
                {
                    float f = i / 8f;
                    float x = sx * (0.1f + i * 0.033f);
                    Vector3 basePos = CV(x, CharSpline(rail, Mathf.Clamp01(0.5f + x / 0.74f)).y - 0.005f, -0.15f - 0.025f * (i & 1) - 0.02f * f);
                    float h = 0.28f + 0.62f * Mathf.Pow(f, 1.1f) + RRange(0f, 0.06f);
                    float r = Mathf.Lerp(0.015f, 0.024f, f);
                    var rot = Quaternion.Euler(0f, 0f, -sx * (3f + i * 1.4f));
                    var mtx = Matrix4x4.TRS(basePos, rot, Vector3.one);
                    pipes.Append(CharLathe(new[] { CV(0f, r * 0.5f, r * 0.5f), CV(0.035f, r * 0.8f, r * 0.8f), CV(0.08f, r, r), CV(h - 0.03f, r, r), CV(h - 0.012f, r * 1.18f, r * 1.18f), CV(h, r * 1.16f, r * 1.16f) }, 14, 24), mtx, Color.white);
                    pipeDark.Append(CharEllipsoid(new Vector3(r * 0.95f, 0.002f, r * 0.95f), 12, 6), mtx * Matrix4x4.Translate(CV(0f, h - 0.012f, 0f)), Color.white);
                    pipeDark.Append(CharEllipsoid(new Vector3(r * 0.6f, r * 0.9f, 0.004f), 10, 8), mtx * Matrix4x4.Translate(CV(0f, 0.13f + f * 0.05f, r * 0.98f)), Color.white);
                    bands.Append(CharRing(CV(0f, 0.06f, 0f), Vector3.up, r * 1.08f, r * 1.08f, 0.008f, 0.004f, 16), mtx, Color.white);
                    var mp = new GameObject("Pipe Mouth").transform;
                    mp.SetParent(mistRoot, false);
                    mp.localPosition = mtx.MultiplyPoint3x4(CV(0f, h, 0f));
                    mp.localRotation = rot;
                    mistPoints.Add(mp);
                }
            }
            var pewter = Mats.Toon("MaestroPipes", new Color(0.64f, 0.64f, 0.68f));
            Mats.SetColor(pewter, "_SpecColor", new Color(0.95f, 0.95f, 1f));
            Mats.SetFloat(pewter, "_SpecSize", 0.12f);
            Mats.SetFloat(pewter, "_RimStrength", 0.4f);
            Mats.Paint(pewter, 0.12f, 12f);
            CharObj("MaestroOrganPipes", body, pipes, pewter, Vector3.zero, id);
            CharObj("MaestroPipeMouths", body, pipeDark, inkMat, Vector3.zero, id, false);
            CharObj("MaestroPipeBands", body, bands, bronzeMat, Vector3.zero, id);
            CharObj("MaestroMantle", body, metal, silverMat, Vector3.zero, id);
            // Little banners with clefs hanging from the mantle at the shoulders.
            var banners = new B();
            var bannerInk = new B();
            foreach (float sx in new[] { -1f, 1f })
                for (int i = 0; i < 3; i++)
                {
                    Vector3 root = CharSpline(rail, sx < 0f ? 0.06f + i * 0.07f : 0.94f - i * 0.07f) + Vector3.down * 0.02f;
                    Vector3 o = new Vector3(sx, 0f, -0.3f).normalized;
                    var ctrl = new[] { root, root + Vector3.down * 0.1f + o * 0.02f, root + Vector3.down * 0.2f + o * 0.04f, root + Vector3.down * 0.26f + o * 0.05f };
                    CastRibbon(banners, ctrl, 0.032f, 0.03f, 0.004f, new Color(0.76f, 0.73f, 0.7f), new Color(0.6f, 0.56f, 0.6f), o, 0f, 0.6f, 12, 0.01f, i * 1.7f, true);
                    CastFrameOn(ctrl, 0.4f, out Vector3 p, out Vector3 side, out Vector3 nrm);
                    if (Vector3.Dot(nrm, o) < 0f) nrm = -nrm;
                    CastTrebleClef(bannerInk, p + nrm * 0.006f, side, Vector3.up, 0.05f);
                }
            CharObj("MaestroBanners", body, banners, clothMat, Vector3.zero, id);
            CharObj("MaestroBannerClefs", body, bannerInk, inkMat, Vector3.zero, id, false);

            // ---------------------------------------------------------- the glowing violet helix on his chest
            var helix = new B();
            CastHelixGlyph(helix, (hx, t) =>
            {
                float v = Mathf.Lerp(0.55f, 0.82f, t);
                Vector3 k = CharSpline(coatKeys, v);
                float th = Mathf.Acos(Mathf.Clamp(hx / Mathf.Max(0.02f, k.y), -1f, 1f));
                Vector3 p = CastLatheAt(coatKeys, coatFold, coatHem, th, v);
                return new Vector3(hx, p.y, p.z + 0.012f);
            }, 0.026f, 2f, 0.0055f, 36, 8, Color.white, 1f);
            var violet = CreatureGlowMaterial("MaestroHelix", new Color(0.78f, 0.45f, 1f), 2.6f, 0.3f, 2.4f);
            var helixR = CharObj("MaestroHelix", body, helix, violet, Vector3.zero, id, false).GetComponent<Renderer>();

            // ---------------------------------------------------------- the baton arm (conducts on the beat)
            var arm = new GameObject("Baton Arm").transform;
            arm.SetParent(body, false);
            arm.localPosition = CV(0.24f, 1.72f, 0f);
            {
                var a = new CreatureShape(0.012f);
                Vector3 el = CV(0.22f, -0.24f, 0.12f), wr = CV(0.4f, -0.38f, 0.3f);
                a.Capsule(Vector3.zero, el, 0.05f, 0.044f, black, 0.02f);
                a.Capsule(el, wr, 0.044f, 0.037f, black, 0.015f);
                a.PaintCapsule(Vector3.Lerp(el, wr, 0.75f), wr, 0.05f, 0.043f, vio, 0.006f);
                Vector3 palm = CreatureHand(a, wr + (wr - el).normalized * 0.012f, new Vector3(0.35f, -0.5f, 0.8f), 1f, 0.82f, skinG, nail, true);
                var ab = new B();
                a.Mesh(ab, 0.011f, 0.03f, 0.35f);
                CharObj("MaestroBatonArm", arm, ab, bodyMat, Vector3.zero, id);
                Vector3 bd = new Vector3(0.45f, -0.35f, 0.82f).normalized;
                var batonMat = Mats.Toon("MaestroBaton", new Color(0.06f, 0.05f, 0.07f));
                Mats.SetColor(batonMat, "_SpecColor", new Color(0.8f, 0.8f, 0.9f));
                Mats.SetFloat(batonMat, "_SpecSize", 0.08f);
                CharObj("MaestroBaton", arm, CharLathe(new[] { CV(-0.045f, 0f, 0f), CV(-0.04f, 0.014f, 0.014f), CV(-0.012f, 0.017f, 0.017f), CV(0.02f, 0.012f, 0.012f), CV(0.035f, 0.006f, 0.006f), CV(0.42f, 0.0028f, 0.0028f), CV(0.43f, 0f, 0f) }, 10, 32),
                    batonMat, palm, Quaternion.FromToRotation(Vector3.up, bd));
                var sleeve = new B();
                CastSheet(sleeve, CastSleeveSheet(el * 0.55f, wr - (wr - el).normalized * 0.03f), 14, 12,
                    (u, t) => { var c = Color.Lerp(black, vio, t * t); c.a = t * 0.8f; return c; }, 0.006f);
                CharObj("MaestroBatonSleeve", arm, sleeve, clothMat, Vector3.zero, id);
            }

            // ---------------------------------------------------------- head: gaunt grey face, swept grey hair
            var faceSkin = Mats.Toon("MaestroSkin", skinG);
            Mats.SetColor(faceSkin, "_ShadeColor", new Color(0.5f, 0.48f, 0.6f));
            Mats.SetColor(faceSkin, "_RimColor", new Color(0.75f, 0.6f, 1f));
            Mats.SetFloat(faceSkin, "_RimStrength", 0.4f);
            var hairMat = Mats.Toon("MaestroHair", new Color(0.64f, 0.64f, 0.68f));
            Mats.SetColor(hairMat, "_ShadeColor", new Color(0.4f, 0.4f, 0.5f));
            Mats.SetColor(hairMat, "_SpecColor", new Color(0.9f, 0.9f, 1f));
            Mats.SetFloat(hairMat, "_SpecSize", 0.03f);
            var hs = new CharHead { C = new Vector3(0f, 0.12f, 0f), R = new Vector3(0.2f, 0.255f, 0.215f), Jaw = 0.3f, Chin = 0.02f, Cheek = -0.012f, Back = 0.02f };
            var st = new CharFaceStyle
            {
                EyeX = 0.082f, EyeY = 0.005f, EyeA = 0.042f, EyeB = 0.03f, EyeDepth = 0.01f, EyeRoll = -9f,
                IrisW = 0.62f, IrisH = 0.85f, IrisY = 0f, LashW = 0.006f,
                BrowY = 0.06f, BrowIn = 0.025f, BrowOut = 0.14f, BrowW = 0.011f, BrowArch = 0.008f, BrowThick = 0.005f,
                MouthY = -0.135f, MouthScale = 0.9f,
                White = m.EyeWhite, Iris = CharIrisMat("MaestroIris", new Color(0.6f, 0.52f, 0.78f)), Pupil = m.Eye, Shine = CharShineMat(),
                Lash = CharLashMat("MaestroLash", new Color(0.15f, 0.13f, 0.18f)), Brow = hairMat, Mouth = CharMouthMat(),
            };
            var hr = CastHead(body, "Maestro", new Vector3(0f, 1.88f, 0.025f), 0.5f, hs, st, faceSkin, "Frown");
            var head = hr.Head;
            {
                Vector3 nd = hs.FaceDir(0f, -0.035f);
                CharObj("MaestroNose", head, CharEllipsoid(new Vector3(0.022f, 0.05f, 0.03f), 14, 12), faceSkin, hs.OnDir(nd, 0.012f), Quaternion.LookRotation(hs.Normal(nd), Vector3.up));
                foreach (float sx in new[] { -1f, 1f })
                {
                    System.Func<Vector3, Vector3> point = p => new Vector3(p.x, p.y * (p.y > 0f ? 1.5f : 1f), p.z - Mathf.Max(0f, p.y) * 0.4f);
                    CharObj(sx < 0f ? "MaestroEarL" : "MaestroEarR", head, CharEllipsoid(new Vector3(0.02f, 0.05f, 0.03f), 14, 10, 1f, point), faceSkin,
                        hs.OnDir(new Vector3(sx, -0.02f, 0.02f), -0.006f), Quaternion.Euler(0f, -sx * 14f, 0f));
                }
                var mark = Mats.Toon("MaestroMark", new Color(0.62f, 0.36f, 0.85f), outline: false);
                Mats.SetColor(mark, "_EmissionColor", new Color(0.35f, 0.12f, 0.55f));
                CharObj("MaestroMark", head, CharFaceDecal(hs, new Vector2(-0.1f, -0.065f), new Vector2(0.006f, 0.032f), 0.001f, 0.0016f), mark, Vector3.zero, id, false);
            }
            CharObj("MaestroHairCap", head, CharHairCap(hs, 0.66f, 0.2f, -0.45f, 0.04f, 9, 0.016f), hairMat, Vector3.zero, id);
            var locks = new B();
            for (int i = 0; i < 9; i++) // swept back from the brow over the crown
            {
                float x0 = Mathf.Lerp(-0.16f, 0.16f, i / 8f);
                locks.Append(CharLock(hs, new[] { hs.FaceDir(x0, 0.2f), new Vector3(x0 * 1.3f, 0.95f, -0.1f), new Vector3(x0 * 1.4f, 0.6f, -0.75f) },
                    new[] { 0.02f, 0.05f, 0.04f }, 0.065f, 0.022f), Matrix4x4.identity, Color.white);
            }
            foreach (float sx in new[] { -1f, 1f })
            {
                locks.Append(CharLock(hs, new[] { new Vector3(sx * 0.85f, 0.45f, 0.35f), new Vector3(sx * 0.95f, 0.3f, -0.2f), new Vector3(sx * 0.8f, 0f, -0.6f) },
                    new[] { 0.02f, 0.03f, 0.035f }, 0.06f, 0.022f), Matrix4x4.identity, Color.white);
                locks.Append(CharLock(hs, new[] { new Vector3(sx * 0.6f, 0.75f, 0.1f), new Vector3(sx * 0.9f, 0.55f, -0.3f), new Vector3(sx * 0.95f, 0.2f, -0.55f) },
                    new[] { 0.02f, 0.045f, 0.045f }, 0.06f, 0.024f), Matrix4x4.identity, Color.white);
            }
            for (int i = 0; i < 5; i++) // nape curls
            {
                float a = Mathf.Lerp(-0.6f, 0.6f, i / 4f);
                locks.Append(CharLock(hs, new[] { new Vector3(a, -0.2f, -1f), new Vector3(a * 1.1f, -0.5f, -0.9f), new Vector3(a * 1.25f, -0.62f, -0.7f) },
                    new[] { 0.02f, 0.03f, 0.04f }, 0.06f, 0.02f), Matrix4x4.identity, Color.white);
            }
            locks.Append(CharLock(hs, new[] { new Vector3(0.1f, 0.9f, 0.3f), new Vector3(0.15f, 0.6f, 0.7f), new Vector3(0.22f, 0.35f, 0.85f) },
                new[] { 0.03f, 0.03f, 0.02f }, 0.04f, 0.016f), Matrix4x4.identity, Color.white); // a lock falling over the brow
            CharObj("MaestroHairLocks", head, locks, hairMat, Vector3.zero, id);

            var lightGo = new GameObject("Helix Light");
            lightGo.transform.SetParent(body, false);
            lightGo.transform.localPosition = CV(0f, 1.58f, 0.4f);
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = new Color(0.72f, 0.45f, 1f);
            light.range = 3.2f;
            light.intensity = 1.3f;
            light.shadows = LightShadows.None;

            var cp = go.AddComponent<CastPresence>();
            cp.displayName = "The Maestro";
            cp.nameColor = new Color(0.62f, 0.4f, 0.86f);
            cp.voicePitch = 0.75f;
            cp.talkable = false;
            cp.appearance = CastPresence.Appearance.UntilJarOpened;
            cp.farewellLines = new[]
            {
                "Enjoy your little song, Helix-bearer. Every song must end... and when it does, I will conduct the silence that follows. We shall meet again.",
            };
            cp.farewellDelay = 1.4f;
            cp.farewellCameraStart = new Vector3(2.4f, 1.4f, 6.5f);
            cp.farewellCameraEnd = new Vector3(1.1f, 1.8f, 4.2f);
            cp.body = body;
            cp.head = head;
            cp.faceRange = 18f;
            cp.turnSpeed = 1.2f;
            cp.bobHeight = 0.01f;
            cp.bobSpeed = 0.4f;
            cp.swayDegrees = 0.6f;
            cp.breathAmount = 0.006f;
            cp.glows = new[] { helixR };
            cp.glowPulse = 0.3f;
            cp.glowSpeed = 2.2f;
            cp.lights = new[] { light };
            cp.baton = arm;
            cp.batonSwing = 14f;
            cp.mistPoints = mistPoints.ToArray();
            cp.mistColour = new Color(0.7f, 0.7f, 0.75f, 0.5f);
            cp.fxMaterial = fx;
            cp.fogRadius = 1.3f;
            cp.fogColour = new Color(0.6f, 0.58f, 0.66f, 0.38f);
            cp.fogRate = 8f;
            cp.fogSize = new Vector2(1f, 2.2f);
            CastWireFace(cp, hr);
            SeMaestro(body, cp); // stylised Maestro from the concept sheets (StylisedMaestro.cs); keeps the sculpted one on failure
            return go;
        }

        // =====================================================================
        // Heads
        // =====================================================================

        private sealed class CastHeadRig
        {
            public Transform Head;
            public CharFaceRig Face;
            public GameObject MouthClosed, MouthOpen;
        }

        /// <summary>A sculpted head with a rigged face (built at Asa's head scale, then scaled to fit).</summary>
        private static CastHeadRig CastHead(Transform parent, string prefix, Vector3 pos, float scale, CharHead hs, CharFaceStyle st, Material skin, string closedShape)
        {
            var head = new GameObject("Head").transform;
            head.SetParent(parent, false);
            head.localPosition = pos;
            head.localScale = Vector3.one * scale;
            CharObj(prefix + "Face", head, CharSurface((u, v) => hs.Surface(CharSphereDir(u, v)), (u, v) => hs.C, 56, 40), skin, Vector3.zero, Quaternion.identity);
            var face = CharBuildFace(head, hs, st, new[] { new[] { "MouthClosed", closedShape }, new[] { "MouthOpen", "Talk" } });
            face.Mouths.TryGetValue("MouthClosed", out var closed);
            face.Mouths.TryGetValue("MouthOpen", out var open);
            if (open != null) open.SetActive(false);
            return new CastHeadRig { Head = head, Face = face, MouthClosed = closed, MouthOpen = open };
        }

        private static void CastWireFace(CastPresence cp, CastHeadRig hr)
        {
            cp.eyes = hr.Face.Whites;
            cp.lids = hr.Face.Lids;
            cp.lidDrop = hr.Face.LidDrop;
            cp.lidForward = hr.Face.LidForward;
            cp.mouthClosed = hr.MouthClosed;
            cp.mouthOpen = hr.MouthOpen;
        }

        // =====================================================================
        // Shared sculpting helpers (also used by the Hush Sentry in Fortress.cs)
        // =====================================================================

        /// <summary>An alpha-blended, unlit, vertex-coloured URP Particles/Unlit material (fog, smoke, mist).</summary>
        private static Material CastAlphaMaterial(string name, int queue)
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
            mat.renderQueue = queue;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        /// <summary>Sets every vertex colour to opaque white: additive glow (HelixGlow) multiplies by vertex alpha,
        /// and the Char* surfaces default to alpha 0.</summary>
        private static void CastWhite(B b)
        {
            for (int i = 0; i < b.C.Count; i++) b.C[i] = Color.white;
        }

        /// <summary>
        /// A flat ribbon along a Catmull-Rom curve through the control points: width w0 -> w1 (pointed at the end
        /// if asked), thin across, its broad side facing <paramref name="faceHint"/>. Vertex alpha a0 -> a1 is the
        /// wind sway weight (keep it 1 for glow meshes).
        /// </summary>
        private static void CastRibbon(B b, Vector3[] ctrl, float w0, float w1, float thick, Color c0, Color c1, Vector3 faceHint,
            float a0, float a1, int n, float wave, float seed, bool pointed)
        {
            if (ctrl == null || ctrl.Length < 2) return;
            n = Mathf.Max(3, n);
            Vector3 t0 = CharSpline(ctrl, 0.03f) - CharSpline(ctrl, 0f);
            if (t0.sqrMagnitude < 1e-10f) t0 = ctrl[ctrl.Length - 1] - ctrl[0];
            if (t0.sqrMagnitude < 1e-10f) t0 = Vector3.down;
            Vector3 side = Vector3.Cross(t0, faceHint);
            if (side.sqrMagnitude < 1e-10f) side = Vector3.Cross(t0, Vector3.right);
            if (side.sqrMagnitude < 1e-10f) side = Vector3.Cross(t0, Vector3.forward);
            side.Normalize();
            var pts = new Vector3[n];
            var w = new float[n];
            var th = new float[n];
            var cols = new Color[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (n - 1f);
                Vector3 p = CharSpline(ctrl, t);
                if (wave != 0f) p += side * (Mathf.Sin(t * Mathf.PI * 2.2f + seed) * wave * t);
                pts[i] = p;
                float width = pointed
                    ? (t < 0.72f ? Mathf.Lerp(w0, w1, t / 0.72f) : w1 * Mathf.Lerp(1f, 0.35f, Mathf.Sin((t - 0.72f) / 0.28f * Mathf.PI * 0.5f))) // soft, rounded point
                    : Mathf.Lerp(w0, w1, t);
                w[i] = Mathf.Max(0.0015f, width);
                th[i] = Mathf.Max(0.0012f, thick * Mathf.Lerp(1f, 0.6f, t));
                cols[i] = Color.Lerp(c0, c1, t);
            }
            CreatureTube(b, pts, w, th, cols, side, 8, a0, a1, true, true);
        }

        /// <summary>A pointed cloth strip (tatter, kelp leaf) hanging from a root along a direction, curling out along face.</summary>
        private static void CastStrip(B b, Vector3 root, Vector3 along, Vector3 face, float len, float w0, float w1, float thick,
            Color c0, Color c1, float wave, float seed, float a0, float a1, float curl)
        {
            along.Normalize();
            if (face.sqrMagnitude < 1e-8f) face = Vector3.forward;
            face.Normalize();
            var ctrl = new[]
            {
                root, root + along * (len * 0.33f) + face * (curl * 0.1f),
                root + along * (len * 0.66f) + face * (curl * 0.45f), root + along * len + face * curl,
            };
            CastRibbon(b, ctrl, w0, w1, thick, c0, c1, face, a0, a1, 9, wave, seed, true);
        }

        /// <summary>A feather: a slim blade pointed at both ends with a slight curl, broad side facing out.</summary>
        private static void CastFeather(B b, Vector3 root, Vector3 along, Vector3 face, float len, float width, Color c0, Color c1, float sway)
        {
            along.Normalize();
            const int n = 9;
            var pts = new Vector3[n];
            var w = new float[n];
            var th = new float[n];
            var cols = new Color[n];
            Vector3 side = Vector3.Cross(along, face);
            if (side.sqrMagnitude < 1e-8f) side = Vector3.Cross(along, Vector3.right);
            side.Normalize();
            Vector3 nrm = Vector3.Cross(side, along).normalized;
            for (int i = 0; i < n; i++)
            {
                float t = i / (n - 1f);
                pts[i] = root + along * (len * t) + nrm * (0.012f * t * t);
                w[i] = Mathf.Max(0.0012f, width * Mathf.Pow(Mathf.Sin(Mathf.PI * Mathf.Lerp(0.1f, 1f, t)), 0.6f));
                th[i] = Mathf.Max(0.001f, 0.0045f * (1f - 0.6f * t));
                cols[i] = Color.Lerp(c0, c1, t * t);
            }
            CreatureTube(b, pts, w, th, cols, side, 6, 0f, sway, true, true);
        }

        /// <summary>A thin round glowing line through points (vertex colour opaque white).</summary>
        private static void CastGlowLine(B b, Vector3[] pts, float w)
        {
            if (pts == null || pts.Length < 2) return;
            var ws = new float[pts.Length];
            var ts = new float[pts.Length];
            var cs = new Color[pts.Length];
            for (int i = 0; i < pts.Length; i++)
            {
                float t = i / (pts.Length - 1f);
                float taper = Mathf.Lerp(0.35f, 1f, Mathf.Sin(t * Mathf.PI));
                ws[i] = w * taper;
                ts[i] = w * 0.75f * taper;
                cs[i] = Color.white;
            }
            CreatureTube(b, pts, ws, ts, cs, Vector3.up, 6, 1f, 1f, true, true);
        }

        /// <summary>A glowing spiral marking on a sculpt, marched onto its surface from a point inside.</summary>
        private static void CastSurfaceSpiral(B b, CreatureShape s, Vector3 inside, Vector3 axis, float spread, float turns, float w)
        {
            axis.Normalize();
            Vector3 e1 = Vector3.Cross(axis, Mathf.Abs(axis.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
            Vector3 e2 = Vector3.Cross(axis, e1).normalized;
            var pts = new Vector3[22];
            for (int i = 0; i < pts.Length; i++)
            {
                float t = i / (pts.Length - 1f);
                float a = t * turns * Mathf.PI * 2f;
                Vector3 dir = (axis + (e1 * Mathf.Cos(a) + e2 * Mathf.Sin(a)) * (spread * (0.12f + t))).normalized;
                pts[i] = CreatureSurface(s, inside, dir, 1.2f) + dir * 0.006f;
            }
            CastGlowLine(b, pts, w);
        }

        /// <summary>
        /// A double-helix glyph: two strands weaving across a strip and rungs between them. map(x, t) gives the
        /// point x across (±halfWidth) and t along (0..1), already lifted off whatever surface it sits on.
        /// </summary>
        private static void CastHelixGlyph(B b, System.Func<float, float, Vector3> map, float halfWidth, float turns, float strand, int samples, int rungs, Color col, float alpha)
        {
            samples = Mathf.Max(4, samples);
            for (int k = 0; k < 2; k++)
            {
                var pts = new Vector3[samples];
                var w = new float[samples];
                var th = new float[samples];
                var cols = new Color[samples];
                for (int i = 0; i < samples; i++)
                {
                    float t = i / (samples - 1f);
                    float x = halfWidth * Mathf.Sin(t * turns * Mathf.PI * 2f + k * Mathf.PI);
                    pts[i] = map(x, t);
                    w[i] = strand;
                    th[i] = strand * 0.75f;
                    cols[i] = col;
                }
                CreatureTube(b, pts, w, th, cols, Vector3.right, 6, alpha, alpha, true, true);
            }
            for (int r = 0; r < rungs; r++)
            {
                float t = (r + 0.5f) / rungs;
                float x = halfWidth * Mathf.Sin(t * turns * Mathf.PI * 2f) * 0.9f;
                if (Mathf.Abs(x) < halfWidth * 0.3f) continue;
                var rp = new[] { map(x, t), map(0f, t), map(-x, t) };
                var rw = new[] { strand * 0.55f, strand * 0.55f, strand * 0.55f };
                var rt = new[] { strand * 0.45f, strand * 0.45f, strand * 0.45f };
                var rc = new[] { col, col, col };
                CreatureTube(b, rp, rw, rt, rc, Vector3.up, 5, alpha, alpha, true, true);
            }
        }

        /// <summary>
        /// A double-sided cloth sheet P(u, t) (u across, t down to the hanging edge), smooth normals from finite
        /// differences; colour (and wind-sway alpha) from col(u, t).
        /// </summary>
        private static void CastSheet(B b, System.Func<float, float, Vector3> P, int nu, int nt, System.Func<float, float, Color> col, float thick)
        {
            int row = nu + 1;
            for (int side = 0; side < 2; side++)
            {
                int start = b.V.Count;
                float sign = side == 0 ? 1f : -1f;
                for (int j = 0; j <= nt; j++)
                {
                    float t = j / (float)nt;
                    for (int i = 0; i <= nu; i++)
                    {
                        float u = i / (float)nu;
                        Vector3 n = CastSheetNormal(P, u, t);
                        b.Add(P(u, t) + n * (thick * 0.5f * sign), n * sign, col(u, t));
                    }
                }
                for (int j = 0; j < nt; j++)
                    for (int i = 0; i < nu; i++)
                    {
                        int a = start + j * row + i, bb = a + 1, c = a + row, d = c + 1;
                        CreatureTri(b, a, bb, d);
                        CreatureTri(b, a, d, c);
                    }
            }
        }

        private static Vector3 CastSheetNormal(System.Func<float, float, Vector3> P, float u, float t)
        {
            const float h = 0.003f;
            Vector3 du = P(Mathf.Min(1f, u + h), t) - P(Mathf.Max(0f, u - h), t);
            Vector3 dt = P(u, Mathf.Min(1f, t + h)) - P(u, Mathf.Max(0f, t - h));
            Vector3 n = Vector3.Cross(dt, du);
            if (n.sqrMagnitude < 1e-16f) n = Vector3.Cross(dt, Vector3.right);
            if (n.sqrMagnitude < 1e-16f) n = Vector3.forward;
            return n.normalized;
        }

        /// <summary>A wide sleeve hanging from an arm line (shoulder-side point a to wrist b): a sheet whose
        /// hanging edge is ragged (each column a different length).</summary>
        private static System.Func<float, float, Vector3> CastSleeveSheet(Vector3 a, Vector3 b)
        {
            return (u, t) =>
            {
                Vector3 top = Vector3.Lerp(a, b, u) + Vector3.down * 0.03f;
                float len = 0.34f + 0.14f * u + 0.07f * Mathf.Abs(Mathf.Sin(u * 17f)) + 0.04f * Mathf.Abs(Mathf.Sin(u * 41f + 0.6f));
                Vector3 p = top + Vector3.down * (len * t) + Vector3.back * (0.08f * t * t);
                p += Vector3.right * (Mathf.Sign(a.x + b.x) * 0.03f * Mathf.Sin(u * 9f + t * 3f) * t);
                return p;
            };
        }

        /// <summary>A point on a CharLathe surface (the same mapping CharLathe uses).</summary>
        private static Vector3 CastLatheAt(Vector3[] keys, System.Func<float, float, float> radial, System.Func<float, float, float> lift, float th, float v)
        {
            Vector3 k = CharSpline(keys, v);
            float mm = radial != null ? radial(th, k.x) : 1f;
            float y = k.x + (lift != null ? lift(th, k.x) : 0f);
            return new Vector3(Mathf.Cos(th) * k.y * mm, y, Mathf.Sin(th) * k.z * mm);
        }

        /// <summary>Lathe key radius at a height (x radius, or z radius), linear between keys.</summary>
        private static float CastKeyRadius(Vector3[] keys, float y, bool xRadius)
        {
            if (y <= keys[0].x) return xRadius ? keys[0].y : keys[0].z;
            for (int i = 0; i + 1 < keys.Length; i++)
                if (y <= keys[i + 1].x)
                {
                    float t = Mathf.InverseLerp(keys[i].x, keys[i + 1].x, y);
                    return xRadius ? Mathf.Lerp(keys[i].y, keys[i + 1].y, t) : Mathf.Lerp(keys[i].z, keys[i + 1].z, t);
                }
            var last = keys[keys.Length - 1];
            return xRadius ? last.y : last.z;
        }

        /// <summary>A frame on a ribbon's path at t: the point, the across direction (close to world X, at right
        /// angles to the path) and the normal (the side the ribbon faces).</summary>
        private static void CastFrameOn(Vector3[] ctrl, float t, out Vector3 p, out Vector3 side, out Vector3 nrm)
        {
            p = CharSpline(ctrl, t);
            Vector3 tan = CharSpline(ctrl, Mathf.Min(1f, t + 0.01f)) - CharSpline(ctrl, Mathf.Max(0f, t - 0.01f));
            if (tan.sqrMagnitude < 1e-10f) tan = Vector3.down;
            tan.Normalize();
            side = Vector3.right - tan * Vector3.Dot(Vector3.right, tan);
            if (side.sqrMagnitude < 1e-6f) side = Vector3.Cross(tan, Vector3.forward);
            side.Normalize();
            nrm = Vector3.Cross(tan, side).normalized;
        }

        /// <summary>A treble clef drawn as a thin tube, centred at c in the plane of right / up, h tall.</summary>
        private static void CastTrebleClef(B b, Vector3 c, Vector3 right, Vector3 up, float h)
        {
            Vector2[] q =
            {
                new Vector2(-0.07f, -0.4f), new Vector2(0f, -0.47f), new Vector2(0.05f, -0.38f), new Vector2(0.03f, -0.1f), new Vector2(0.01f, 0.25f),
                new Vector2(0.05f, 0.45f), new Vector2(0.02f, 0.56f), new Vector2(-0.05f, 0.42f), new Vector2(-0.02f, 0.2f), new Vector2(0.11f, 0.02f),
                new Vector2(0.12f, -0.14f), new Vector2(0.01f, -0.2f), new Vector2(-0.1f, -0.1f), new Vector2(-0.07f, 0.02f), new Vector2(0.03f, 0.01f),
            };
            var pts = new Vector3[q.Length];
            for (int i = 0; i < q.Length; i++) pts[i] = c + right * (q[i].x * h) + up * (q[i].y * h);
            const int n = 60;
            var sp = new Vector3[n];
            var w = new float[n];
            var th = new float[n];
            var cols = new Color[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (n - 1f);
                sp[i] = CharSpline(pts, t);
                w[i] = h * 0.035f * Mathf.Lerp(0.6f, 1f, Mathf.Sin(t * Mathf.PI));
                th[i] = h * 0.02f;
                cols[i] = Color.white;
            }
            CreatureTube(b, sp, w, th, cols, Vector3.Cross(right, up), 5, 0f, 0f, true, true);
            // The dot at the bottom of the tail.
            CreatureBall(b, c + right * (-0.08f * h) + up * (-0.38f * h), Vector3.one * (h * 0.05f), Quaternion.identity, Color.white, Color.white, 8, 5, 0f);
        }

        /// <summary>A scallop shell: a ribbed fan with its hinge at the origin, fanning out along +Z, dome up +Y.</summary>
        private static B CastScallop(float size, Color inner, Color outer)
        {
            System.Func<Vector3, Vector3> deform = p =>
            {
                float ang = Mathf.Atan2(p.x, p.z);
                float rr = Mathf.Sqrt(p.x * p.x + p.z * p.z) / Mathf.Max(1e-4f, size);
                Vector3 q = p;
                q.z += size * 0.8f;
                float back = Mathf.Clamp01(1f - q.z / (size * 0.7f));
                q.x *= Mathf.Lerp(1f, 0.35f, back);
                if (q.y > 0f) q.y += size * 0.07f * Mathf.Abs(Mathf.Sin(ang * 9f)) * rr;
                else q.y *= 0.4f;
                return q;
            };
            return CharEllipsoid(new Vector3(size, size * 0.28f, size * 0.85f), 30, 14, 1f, deform, (u, v) => Color.Lerp(outer, inner, Mathf.Abs(Mathf.Sin(u * Mathf.PI * 9f)) * 0.5f + v * 0.3f));
        }

        /// <summary>A nautilus-like coiled shell (striped).</summary>
        private static B CastNautilus(float size, Color pale, Color stripe)
        {
            System.Func<Vector3, Vector3> coil = p => new Vector3(p.x, p.y, p.z + 0.25f * size * Mathf.Sin(Mathf.Atan2(p.y, p.x)));
            return CharEllipsoid(new Vector3(size, size, size * 0.55f), 26, 16, 1f, coil, (u, v) => Mathf.Sin(u * Mathf.PI * 2f * 6f + v * 8f) > 0.3f ? stripe : pale);
        }

        /// <summary>A small cone shell (tip at the top).</summary>
        private static B CastCone(float r, float h)
        {
            var b = CharLathe(new[] { new Vector3(0f, 0f, 0f), new Vector3(h * 0.08f, r, r), new Vector3(h * 0.3f, r * 0.85f, r * 0.85f), new Vector3(h * 0.7f, r * 0.4f, r * 0.4f), new Vector3(h, 0f, 0f) }, 14, 20);
            for (int i = 0; i < b.C.Count; i++) b.C[i] = new Color(0.92f, 0.82f, 0.68f, 0f);
            return b;
        }

        /// <summary>A barnacle: a little crater-topped cone.</summary>
        private static B CastBarnacle(float r)
        {
            return CharLathe(new[] { new Vector3(-0.01f, r * 1.05f, r * 1.05f), new Vector3(r * 0.35f, r, r), new Vector3(r * 0.95f, r * 0.55f, r * 0.55f), new Vector3(r * 1.05f, r * 0.42f, r * 0.42f), new Vector3(r * 0.7f, r * 0.25f, r * 0.25f) }, 12, 12,
                (th, y) => 1f + 0.08f * Mathf.Sin(th * 6f));
        }

        /// <summary>A five-armed starfish lying in the XZ plane.</summary>
        private static B CastStarfish(float size)
        {
            var b = new B();
            b.Append(CharEllipsoid(new Vector3(size * 0.24f, size * 0.1f, size * 0.24f), 18, 10), Matrix4x4.identity, Color.white);
            for (int i = 0; i < 5; i++)
            {
                float a = i * Mathf.PI * 2f / 5f;
                Vector3 d = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
                var pts = new[] { d * (size * 0.05f), d * (size * 0.55f) + Vector3.up * (size * 0.02f), d * size + Vector3.down * (size * 0.02f) };
                b.Append(CharTube(pts, CharFill(Vector3.up, 3), v => size * 0.2f * (1f - 0.8f * v) * CharCapEnd(v, 0.15f), v => size * 0.085f * (1f - 0.6f * v) * CharCapEnd(v, 0.15f), 14, 8),
                    Matrix4x4.identity, Color.white);
            }
            return b;
        }
    }
}

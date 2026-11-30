using System.Collections.Generic;
using GodsRhythm.Game;
using UnityEditor;
using UnityEngine;
using B = GodsRhythm.EditorTools.ProceduralMeshes.Builder;
using PM = GodsRhythm.EditorTools.ProceduralMeshes;

namespace GodsRhythm.EditorTools
{
    /// <summary>
    /// The Moralith, "Ancient Sea Dragon, Guardian of Deep Truths" (docs/concept-art/characters/moralith_sheet.png):
    /// a colossal sea serpent in a deep spot about 260 m south-west of home. ONE continuous body, 82 m from the
    /// back of the skull to the tail fan, tapering from a thick neck to a whip of a tail: dark blue-green armour
    /// of overlapping gold-edged scales (vertex colour + the toon shader) with moss patches and barnacles, a
    /// cream ridged belly band the full length, a dorsal ridge of torn teal fin-sails on bony spines with gold
    /// spikes between them, fin-wings on the neck, side flippers and a fan fin at the tail. The head: a long
    /// crocodilian snout, swept gold horns and brow spikes, glowing cyan eyes, fanged jaws, whisker barbels,
    /// frilled teal fin-ears and seaweed.
    ///
    /// Rig: Body > Spine 0..53 (flat; posed in world space by <see cref="Moralith"/>, head to tail along the
    /// rest line local -z). One SkinnedMeshRenderer ("Body (skinned)": hide, horn and fin submeshes) and a
    /// detail one (barnacles, draped seaweed) follow them. Spine 0 > Head (pivot) > Head Frame (scaled) > Jaw.
    /// No colliders anywhere (boat, map and ashore raycasts ignore it). Runs after BuildSailing.
    /// </summary>
    public static partial class PrototypeSceneBuilder
    {
        /// <summary>The Moralith, the sea dragon of the deep south-west.</summary>
        static partial void BuildMoralith(IslandGenerator gen, Transform island, Mats m, GameObject systems);

        // ~520 m at a bearing of 215 degrees (from +x towards +z) from the island origin (Layout, the old spot
        // spread 2x). Clear by ~220 m+ of the sea stacks (Palm Islet ~350 m, Far Spire ~395 m), the sunken
        // treasures (far-deep ~225 m, south-ledge ~315 m), the home coast (~370 m), Shrine Isle (north-east) and
        // the Hush Fortress (north-west, ~670 m). The Drowned Choir (Underwater module) follows this spot.
        private static Vector2 MoralithSpotOffset => LayoutMoralithSpot;
        private const int MoralithBones = 54;
        private const float MoralithLength = 82f;
        private const float MoralithHeadScale = 1.3f;
        // Body radius (m) at distances (m) back from the skull.
        private static readonly float[] MoralithRadT = { 0f, 4f, 10f, 20f, 32f, 46f, 58f, 68f, 76f, 82f };
        private static readonly float[] MoralithRadR = { 1.38f, 1.75f, 2.15f, 2.5f, 2.62f, 2.45f, 2.0f, 1.4f, 0.8f, 0.32f };

        private sealed class MoralithKit
        {
            public Material Hide, Horn, Fin, Weed, Pupil, Eye, Halo, Foam;
        }

        private sealed class MoralithCtx
        {
            public MoralithKit Kit;
            public Mats M;
            public System.Random Rng;
            public Transform Root, Body;
            public readonly List<GameObject> Detail = new List<GameObject>();
            public readonly List<Transform> Fins = new List<Transform>();
            public readonly List<Transform> Weeds = new List<Transform>();
            public int Tris;
            public float R(float a, float b) => a + (b - a) * (float)Rng.NextDouble();
            public float Seed() => R(0f, 100f);
        }

        /// <summary>An arc-length parametrised Catmull-Rom path with a side/dorsal frame (for planar curves).</summary>
        private sealed class MoralithPath
        {
            public readonly Vector3[] P, T, S, D;
            public readonly float[] L;
            public readonly float Length;

            public MoralithPath(Vector3[] ctrl, Vector3 side, Vector3 dorsalHint, int samples = 320)
            {
                P = new Vector3[samples]; T = new Vector3[samples]; S = new Vector3[samples]; D = new Vector3[samples];
                L = new float[samples];
                for (int i = 0; i < samples; i++) P[i] = CharSpline(ctrl, i / (samples - 1f));
                for (int i = 1; i < samples; i++) L[i] = L[i - 1] + Vector3.Distance(P[i], P[i - 1]);
                Length = Mathf.Max(1e-3f, L[samples - 1]);
                for (int i = 0; i < samples; i++)
                {
                    Vector3 t = P[Mathf.Min(i + 1, samples - 1)] - P[Mathf.Max(i - 1, 0)];
                    if (t.sqrMagnitude < 1e-10f) t = i > 0 ? T[i - 1] : Vector3.forward;
                    t.Normalize();
                    T[i] = t;
                    Vector3 s = side - t * Vector3.Dot(side, t);
                    if (s.sqrMagnitude < 1e-6f) s = i > 0 ? S[i - 1] : Vector3.Cross(t, Vector3.up);
                    if (s.sqrMagnitude < 1e-6f) s = Vector3.Cross(t, Vector3.forward);
                    S[i] = s.normalized;
                    D[i] = Vector3.Cross(t, S[i]).normalized;
                }
                if (Vector3.Dot(D[samples / 2], dorsalHint) < 0f)
                    for (int i = 0; i < samples; i++) { S[i] = -S[i]; D[i] = -D[i]; }
            }

            public void Eval(float s, out Vector3 p, out Vector3 t, out Vector3 side, out Vector3 dorsal)
            {
                float target = Mathf.Clamp01(s) * Length;
                int lo = 0, hi = L.Length - 1;
                while (hi - lo > 1)
                {
                    int mid = (lo + hi) / 2;
                    if (L[mid] < target) lo = mid; else hi = mid;
                }
                float seg = L[hi] - L[lo];
                float u = seg > 1e-6f ? Mathf.Clamp01((target - L[lo]) / seg) : 0f;
                p = Vector3.Lerp(P[lo], P[hi], u);
                t = Vector3.Lerp(T[lo], T[hi], u).normalized;
                side = Vector3.Lerp(S[lo], S[hi], u).normalized;
                dorsal = Vector3.Lerp(D[lo], D[hi], u).normalized;
            }

            /// <summary>Arc fraction of the first sample where y crosses <paramref name="level"/> (-1 if none).</summary>
            public float CrossingY(float level, float offsetY, int startFrom = 0)
            {
                for (int i = Mathf.Max(1, startFrom); i < P.Length; i++)
                {
                    float a = P[i - 1].y + offsetY - level, b = P[i].y + offsetY - level;
                    if ((a < 0f) != (b < 0f)) return L[i] / Length;
                }
                return -1f;
            }

            public int IndexOf(float s)
            {
                float target = Mathf.Clamp01(s) * Length;
                for (int i = 0; i < L.Length; i++) if (L[i] >= target) return i;
                return L.Length - 1;
            }
        }

        static partial void BuildMoralith(IslandGenerator gen, Transform island, Mats m, GameObject systems)
        {
            var ctx = new MoralithCtx { M = m, Rng = new System.Random(5151), Kit = MoralithMaterials(m) };
            Vector3 centre = island != null ? island.position : Vector3.zero;
            Vector3 spot = new Vector3(centre.x + MoralithSpotOffset.x, 0f, centre.z + MoralithSpotOffset.y);

            var root = new GameObject("The Moralith (sea dragon)").transform;
            root.position = spot;
            Vector3 toHome = centre - spot; toHome.y = 0f;
            root.rotation = Quaternion.LookRotation(toHome.sqrMagnitude > 1f ? toHome.normalized : Vector3.forward);
            var body = new GameObject("Body").transform;
            body.SetParent(root, false);
            ctx.Root = root;
            ctx.Body = body;

            // The bone chain, head (0) to tail, straight down local -z at rest (each bone's +z faces the head).
            // The runtime poses them in world space along the head's trail.
            int N = MoralithBones;
            float seg = MoralithLength / (N - 1);
            var bones = new Transform[N];
            var radius = new float[N];
            for (int i = 0; i < N; i++)
            {
                var j = new GameObject("Spine " + i).transform;
                j.SetParent(body, false);
                j.localPosition = new Vector3(0f, 0f, -i * seg);
                j.localRotation = Quaternion.identity;
                bones[i] = j;
                radius[i] = MoralithBodyRadius(i * seg);
            }

            // One continuous skinned serpent (hide, armour, belly, spikes, sails, fins and the tail fan).
            MoralithBody(ctx, body, bones, seg);

            // The head: a pivot at the back of the skull on bone 0, and the (scaled) skull frame in front of it.
            var headT = new GameObject("Head").transform;
            headT.SetParent(bones[0], false);
            headT.localPosition = Vector3.zero;
            headT.localRotation = Quaternion.identity;
            var frame = new GameObject("Head Frame").transform;
            frame.SetParent(headT, false);
            frame.localPosition = new Vector3(0f, 0.25f, 1.2f); // the rounded front of the neck sits inside the skull
            frame.localRotation = Quaternion.identity;
            frame.localScale = Vector3.one * MoralithHeadScale;
            var jaw = new GameObject("Jaw").transform;
            jaw.SetParent(frame, false);
            jaw.localPosition = MoralithJawPivot;
            jaw.localRotation = Quaternion.identity;
            var eyes = new List<Renderer>();
            var halos = new List<Transform>();
            MoralithHead(ctx, frame, jaw, eyes, halos, out var eyeLight);

            // Foam rings on the water (wake, breaching humps, rearing and diving).
            var rippleMesh = MoralithRippleMesh(ctx);
            var rippleRoot = new GameObject("Ripples").transform;
            rippleRoot.SetParent(root, false);
            var ripples = new Transform[16];
            for (int i = 0; i < ripples.Length; i++)
            {
                ripples[i] = MeshObj("Ripple " + i, rippleRoot, rippleMesh, ctx.Kit.Foam, Vector3.up * 0.35f, Quaternion.identity, Vector3.one * 8f, isStatic: false);
                CreatureNoShadow(ripples[i]);
            }

            var cine = new GameObject("Cine Anchor").transform;
            cine.SetParent(root, false);

            var mor = root.gameObject.AddComponent<Moralith>();
            mor.body = body;
            mor.spine = bones;
            mor.boneSpacing = seg;
            mor.boneRadius = radius;
            mor.head = headT;
            mor.jaw = jaw;
            mor.fins = ctx.Fins.ToArray();
            mor.seaweed = ctx.Weeds.ToArray();
            mor.eyes = eyes.ToArray();
            mor.eyeHalos = halos.ToArray();
            mor.eyeLight = eyeLight;
            mor.cineAnchor = cine;
            mor.ripples = ripples;
            mor.detail = ctx.Detail.ToArray();

            ScRepaint("moralith", root); // repainted to its concept sheet (StylisedCreatures.cs); left as built on failure
            Debug.Log($"[God's Rhythm] The Moralith circles at ({spot.x:0}, {spot.z:0}): {MoralithLength:0} m, {N} bones, {ctx.Tris} triangles, {ctx.Detail.Count} detail parts.");
        }

        // =====================================================================
        // Materials
        // =====================================================================

        private static MoralithKit MoralithMaterials(Mats m)
        {
            var k = new MoralithKit();
            k.Hide = Mats.Toon("MoralithHide", Color.white, vertexColor: true);
            Mats.SetColor(k.Hide, "_ShadeColor", new Color(0.5f, 0.58f, 0.74f));
            Mats.SetColor(k.Hide, "_OutlineColor", new Color(0.02f, 0.07f, 0.08f));
            Mats.SetFloat(k.Hide, "_OutlineWidth", 1.0f);
            Mats.SetFloat(k.Hide, "_RimStrength", 0.3f);
            Mats.SetColor(k.Hide, "_RimColor", new Color(0.75f, 1f, 0.95f));
            Mats.SetFloat(k.Hide, "_AmbientStrength", 0.32f);
            Mats.SetFloat(k.Hide, "_BandSoftness", 0.14f);
            Mats.SetFloat(k.Hide, "_ShadingStyle", 0.6f);
            Mats.SetFloat(k.Hide, "_Smoothness", 0.55f); // wet from the sea
            Mats.SetFloat(k.Hide, "_Specular", 1.2f);
            Mats.SetColor(k.Hide, "_SpecColor", new Color(0.55f, 0.62f, 0.6f));
            Mats.SetFloat(k.Hide, "_SpecSize", 0.04f);
            Mats.SetFloat(k.Hide, "_CavityAO", 0.5f);
            Mats.SetFloat(k.Hide, "_MossAmount", 0.2f);
            Mats.SetColor(k.Hide, "_MossColor", new Color(0.3f, 0.4f, 0.15f));
            Mats.SetFloat(k.Hide, "_MossThreshold", 0.74f);
            Mats.Paint(k.Hide, 0.08f, 0.6f);

            k.Horn = Mats.Toon("MoralithHorn", Color.white, vertexColor: true);
            Mats.SetColor(k.Horn, "_ShadeColor", new Color(0.56f, 0.5f, 0.62f));
            Mats.SetColor(k.Horn, "_OutlineColor", new Color(0.12f, 0.08f, 0.03f));
            Mats.SetFloat(k.Horn, "_OutlineWidth", 0.8f);
            Mats.SetFloat(k.Horn, "_ShadingStyle", 0.55f);
            Mats.SetFloat(k.Horn, "_Smoothness", 0.5f);
            Mats.SetColor(k.Horn, "_SpecColor", new Color(1f, 0.9f, 0.6f));
            Mats.SetFloat(k.Horn, "_SpecSize", 0.06f);
            Mats.SetFloat(k.Horn, "_RimStrength", 0.3f);

            // Thin membranes go black with an outline at a distance: none, and a little light through them.
            k.Fin = Mats.Toon("MoralithFin", Color.white, vertexColor: true, outline: false);
            Mats.SetColor(k.Fin, "_ShadeColor", new Color(0.52f, 0.66f, 0.76f));
            Mats.SetFloat(k.Fin, "_BandSoftness", 0.2f);
            Mats.SetFloat(k.Fin, "_AmbientStrength", 0.4f);
            Mats.SetFloat(k.Fin, "_ShadingStyle", 0.45f);
            Mats.SetFloat(k.Fin, "_Translucency", 0.65f);
            Mats.SetColor(k.Fin, "_TranslucencyColor", new Color(0.35f, 1f, 0.85f));
            Mats.SetFloat(k.Fin, "_WindAmount", 0.16f);
            Mats.SetFloat(k.Fin, "_WindSpeed", 2.4f);
            Mats.SetFloat(k.Fin, "_RimStrength", 0.2f);

            k.Weed = Mats.Toon("MoralithSeaweed", Color.white, vertexColor: true, outline: false);
            Mats.SetColor(k.Weed, "_ShadeColor", new Color(0.55f, 0.6f, 0.62f));
            Mats.SetFloat(k.Weed, "_BandSoftness", 0.2f);
            Mats.SetFloat(k.Weed, "_AmbientStrength", 0.35f);
            Mats.SetFloat(k.Weed, "_ShadingStyle", 0.4f);
            Mats.SetFloat(k.Weed, "_Translucency", 0.4f);
            Mats.SetColor(k.Weed, "_TranslucencyColor", new Color(0.6f, 0.9f, 0.3f));
            Mats.SetFloat(k.Weed, "_WindAmount", 0.3f);
            Mats.SetFloat(k.Weed, "_WindSpeed", 1.7f);

            k.Pupil = Mats.Toon("MoralithPupil", new Color(0.02f, 0.03f, 0.04f), outline: false);
            Mats.SetColor(k.Pupil, "_SpecColor", new Color(0.8f, 1f, 1f));
            Mats.SetFloat(k.Pupil, "_SpecSize", 0.05f);

            k.Eye = CreatureGlowMaterial("MoralithEyeGlow", new Color(0.3f, 0.92f, 1f), 1.6f, 0.12f, 1.4f);
            k.Halo = CreatureGlowMaterial("MoralithEyeHalo", new Color(0.12f, 0.55f, 0.85f), 0.3f, 0.18f, 1.1f);
            Mats.SetFloat(k.Halo, "_FresnelStrength", 0f);
            k.Foam = MoralithAlphaMaterial("MoralithFoam", 3012);
            return k;
        }

        /// <summary>Alpha-blended, vertex-coloured URP particle material drawn after the ocean.</summary>
        private static Material MoralithAlphaMaterial(string name, int queue)
        {
            var mat = Mats.Make(name, "Universal Render Pipeline/Particles/Unlit", "Universal Render Pipeline/Unlit", Color.white);
            Mats.SetFloat(mat, "_Surface", 1f);
            Mats.SetFloat(mat, "_Blend", 0f);
            Mats.SetFloat(mat, "_ColorMode", 0f);
            Mats.SetFloat(mat, "_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            Mats.SetFloat(mat, "_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            Mats.SetFloat(mat, "_SrcBlendAlpha", (float)UnityEngine.Rendering.BlendMode.One);
            Mats.SetFloat(mat, "_DstBlendAlpha", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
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

        // =====================================================================
        // Body: one skinned serpent, head to tail
        // =====================================================================

        private static float MoralithBodyRadius(float metres) => MoralithKeys(metres, MoralithRadT, MoralithRadR);

        /// <summary>Geometry for one submesh plus, per vertex, the body distance (0..1, head to tail) it is skinned at.</summary>
        private sealed class MoralithSkin
        {
            public readonly B Geo = new B();
            public readonly List<float> Track = new List<float>();

            /// <summary>Gives every vertex added since the last call the body distance s (a rigid part).</summary>
            public void Pin(float s)
            {
                while (Track.Count < Geo.V.Count) Track.Add(s);
            }
        }

        private static void MoralithBody(MoralithCtx ctx, Transform body, Transform[] bones, float seg)
        {
            float L = MoralithLength;
            var ctrl = new Vector3[9];
            for (int k = 0; k < ctrl.Length; k++) ctrl[k] = new Vector3(0f, 0f, -L * k / (ctrl.Length - 1f));
            var path = new MoralithPath(ctrl, Vector3.right, Vector3.up, 600);
            // Rounded shut inside the skull at the front and at the very tip of the tail.
            System.Func<float, float> rad = s => MoralithBodyRadius(Mathf.Clamp01(s) * L) * CharCapStart(s, 0.012f) * CharCapEnd(s, 0.004f);
            const float plate = 0.85f;
            float seed = ctx.Seed();
            System.Func<float, float, Vector3> F = (s, th) => MoralithTubeAt(path, rad, s, th, plate);
            System.Func<float, Vector3> inside = s => MoralithCentre(path, s);

            var hide = new MoralithSkin();
            var horn = new MoralithSkin();
            var fin = new MoralithSkin();
            var bits = new MoralithSkin(); // barnacles (detail)
            var weed = new MoralithSkin(); // draped seaweed (detail)
            const float top = Mathf.PI * 0.5f;

            // ---- Hide: the tube with its ridged cream belly band, and rows of gold-edged armour scales
            // overlapping towards the tail over the back and flanks.
            MoralithGrid(hide.Geo, F, inside, 480, 64, (s, th, p) => MoralithHideColour(s, th, p, plate, L, seed), hide.Track); // was 360 x 48 (faceted)
            MoralithScatterScales(hide.Geo, hide.Track, path, rad, F, inside, 0.5f, 0.52f, 1f, 0.02f, 0.975f, ctx.Rng, 0.12f);
            hide.Pin(0.5f);

            // ---- The dorsal ridge: torn teal fin-sails on bony spines the whole length of the back, swept towards
            // the tail, with a gold spike between each pair.
            Color spikeRoot = new Color(0.4f, 0.28f, 0.12f), spikeTip = new Color(0.95f, 0.85f, 0.55f);
            int k2 = 0;
            // Fewer, chunkier sails and spikes (4.2 m apart): a friendlier, less jagged ridge.
            for (float sm = 2.6f; sm < L - 5f; sm += 4.2f, k2++)
            {
                float s = sm / L;
                float r = MoralithBodyRadius(sm);
                Vector3 p = F(s, top);
                Vector3 n = MoralithNormal(F, s, top, p, inside(s));
                path.Eval(s, out _, out var t, out _, out var d); // t runs towards the tail
                float len = (1.0f + 0.78f * r) * ctx.R(0.9f, 1.1f);
                MoralithFin(fin.Geo, p - n * 0.2f, d * 0.8f + t * 0.6f, t, len, 78f, 5, ctx.Rng, 0.06f, 0.05f + 0.02f * r);
                fin.Pin(s);

                float sm2 = sm + 2.1f;
                float s2 = sm2 / L;
                float r2 = MoralithBodyRadius(sm2);
                Vector3 p2 = F(s2, top);
                Vector3 n2 = MoralithNormal(F, s2, top, p2, inside(s2));
                path.Eval(s2, out _, out var t2, out _, out var d2);
                float sl = (0.45f + 0.38f * r2) * ((k2 & 1) == 0 ? 1f : 0.75f) * ctx.R(0.9f, 1.1f);
                MoralithPolyTube(horn.Geo, MoralithCurve(p2 - n2 * 0.12f, (d2 * 0.75f + t2 * 0.66f).normalized, t2 * 0.22f, sl, 6),
                    0.13f + 0.09f * r2, 0.045f + 0.03f * r2, 7, spikeRoot, spikeTip, 0f, 0f, 3f, 0.05f);
                horn.Pin(s2);
            }

            // ---- Fin-wings up both sides of the neck, growing towards the body.
            float[] wingS = { 3.5f, 8f, 13f };
            float[] wingL = { 2.8f, 3.5f, 3.9f };
            for (int w = 0; w < wingS.Length; w++)
                for (int sx = -1; sx <= 1; sx += 2)
                {
                    float s = wingS[w] / L;
                    path.Eval(s, out _, out var t, out var side, out var d);
                    float th = sx > 0 ? 0.62f : Mathf.PI - 0.62f; // upper flank (cos > 0 is the +side flank)
                    Vector3 p = F(s, th);
                    Vector3 n = MoralithNormal(F, s, th, p, inside(s));
                    Vector3 outDir = side * (sx * 0.75f) + d * 0.4f + t * 0.55f;
                    MoralithFin(fin.Geo, p - n * 0.2f, outDir, t, wingL[w] * ctx.R(0.92f, 1.08f), 95f, 6, ctx.Rng, 0.07f, 0.07f);
                    fin.Pin(s);
                }

            // ---- Side flippers low on the flanks.
            float[] flipS = { 24f, 50f };
            float[] flipL = { 3.8f, 2.6f };
            for (int w = 0; w < flipS.Length; w++)
                for (int sx = -1; sx <= 1; sx += 2)
                {
                    float s = flipS[w] / L;
                    path.Eval(s, out _, out var t, out var side, out var d);
                    float th = sx > 0 ? -0.2f : Mathf.PI + 0.2f;
                    Vector3 p = F(s, th);
                    Vector3 n = MoralithNormal(F, s, th, p, inside(s));
                    Vector3 outDir = side * (sx * 0.8f) - d * 0.25f + t * 0.5f;
                    MoralithFin(fin.Geo, p - n * 0.2f, outDir, t, flipL[w], 110f, 6, ctx.Rng, 0.06f, 0.08f);
                    fin.Pin(s);
                }

            // ---- The tail ends in a tall fan fin with bony spines (in the dorsal plane).
            {
                float s = 1f - 1.2f / L;
                path.Eval(s, out var c, out var t, out _, out var d);
                MoralithFin(fin.Geo, c, t, d, 6.5f, 150f, 9, ctx.Rng, 0.05f, 0.09f);
                fin.Pin(1f);
            }

            // ---- Barnacle clusters on the flanks.
            for (int c = 0; c < 46; c++)
            {
                float s = ctx.R(0.04f, 0.9f);
                float th = ctx.R(0f, 1f) < 0.5f ? ctx.R(-0.7f, 0.5f) : ctx.R(Mathf.PI - 0.5f, Mathf.PI + 0.7f);
                float r = MoralithBodyRadius(s * L);
                int count = 2 + ctx.Rng.Next(4);
                for (int q = 0; q < count; q++)
                {
                    float ss = Mathf.Clamp01(s + ctx.R(-0.3f, 0.3f) / L), tt = th + ctx.R(-0.18f, 0.18f);
                    Vector3 p = F(ss, tt);
                    MoralithBarnacle(bits.Geo, p, MoralithNormal(F, ss, tt, p, inside(ss)), ctx.R(0.08f, 0.2f) * Mathf.Clamp(r / 2f, 0.5f, 1.2f), ctx.Rng);
                    bits.Pin(ss);
                }
            }

            // ---- Seaweed draped over the back and down the flanks (it sways through the material).
            for (int w = 0; w < 34; w++)
            {
                float s = ctx.R(0.03f, 0.85f);
                float r = Mathf.Max(0.5f, MoralithBodyRadius(s * L));
                float sideK = ctx.R(0f, 1f) < 0.5f ? 1f : -1f;
                float th0 = top - sideK * ctx.R(0.25f, 0.6f);
                float len = ctx.R(1.4f, 3.2f), ph = ctx.R(0f, 6.28f);
                const int K = 8;
                var cs = new Vector3[K];
                var ns = new Vector3[K];
                for (int q = 0; q < K; q++)
                {
                    float u = q / (K - 1f);
                    float tq = th0 - sideK * (u * len / r);
                    float sq = Mathf.Clamp01(s + 0.12f * Mathf.Sin(u * 3f + ph) / L);
                    Vector3 p = F(sq, tq);
                    Vector3 n = MoralithNormal(F, sq, tq, p, inside(sq));
                    cs[q] = p + n * 0.07f;
                    ns[q] = n;
                }
                MoralithRibbon(weed.Geo, cs, ns, ctx.R(0.18f, 0.34f), ph);
                weed.Pin(s);
            }

            var mainMesh = MoralithSkinnedMesh("MoralithBody", new[] { hide, horn, fin }, seg, bones.Length);
            MoralithSkinned(ctx, "Body (skinned)", body, bones, mainMesh, new[] { ctx.Kit.Hide, ctx.Kit.Horn, ctx.Kit.Fin }, true);
            var detailMesh = MoralithSkinnedMesh("MoralithBodyDetail", new[] { bits, weed }, seg, bones.Length);
            var det = MoralithSkinned(ctx, "Body Detail (skinned)", body, bones, detailMesh, new[] { ctx.Kit.Horn, ctx.Kit.Weed }, false);
            ctx.Detail.Add(det.gameObject);
        }

        /// <summary>
        /// One mesh with a submesh per part, every vertex skinned to the two bones either side of its body
        /// distance (smoothstep blend), for a straight rest chain of bones <paramref name="seg"/> apart.
        /// </summary>
        private static Mesh MoralithSkinnedMesh(string name, MoralithSkin[] parts, float seg, int boneCount)
        {
            var v = new List<Vector3>();
            var nn = new List<Vector3>();
            var c = new List<Color>();
            var w = new List<BoneWeight>();
            var tris = new List<int>[parts.Length];
            float L = seg * (boneCount - 1);
            for (int k = 0; k < parts.Length; k++)
            {
                var g = parts[k].Geo;
                parts[k].Pin(1f); // (any vertex not given a distance rides the tail)
                int start = v.Count;
                v.AddRange(g.V);
                nn.AddRange(g.N);
                c.AddRange(g.C);
                for (int i = 0; i < g.V.Count; i++)
                {
                    float f = Mathf.Clamp01(parts[k].Track[i]) * L / seg;
                    int i0 = Mathf.Clamp(Mathf.FloorToInt(f), 0, boneCount - 2);
                    float x = Mathf.Clamp01(f - i0);
                    x = x * x * (3f - 2f * x);
                    // Heaviest weight first.
                    w.Add(x <= 0.5f
                        ? new BoneWeight { boneIndex0 = i0, weight0 = 1f - x, boneIndex1 = i0 + 1, weight1 = x }
                        : new BoneWeight { boneIndex0 = i0 + 1, weight0 = x, boneIndex1 = i0, weight1 = 1f - x });
                }
                var t = new List<int>(g.T.Count);
                foreach (int idx in g.T) t.Add(start + idx);
                tris[k] = t;
            }
            var mesh = new Mesh { name = name };
            if (v.Count > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(v);
            mesh.SetNormals(nn);
            mesh.SetColors(c);
            mesh.subMeshCount = parts.Length;
            for (int k = 0; k < parts.Length; k++) mesh.SetTriangles(tris[k], k);
            mesh.boneWeights = w.ToArray();
            mesh.RecalculateBounds();
            SmoothNormalsWelded(mesh, 65f); // smooth across the body's closed ends and any coincident seams
            return mesh;
        }

        private static SkinnedMeshRenderer MoralithSkinned(MoralithCtx ctx, string name, Transform body, Transform[] bones, Mesh mesh, Material[] mats, bool shadows)
        {
            var go = new GameObject(name);
            go.transform.SetParent(body, false);
            go.isStatic = false;
            var bind = new Matrix4x4[bones.Length];
            for (int i = 0; i < bones.Length; i++) bind[i] = bones[i].worldToLocalMatrix * go.transform.localToWorldMatrix;
            mesh.bindposes = bind;
            for (int k = 0; k < mesh.subMeshCount; k++) ctx.Tris += (int)(mesh.GetIndexCount(k) / 3);
            SaveMesh(mesh, mesh.name);
            var smr = go.AddComponent<SkinnedMeshRenderer>();
            smr.sharedMesh = mesh;
            smr.bones = bones;
            smr.rootBone = bones[bones.Length / 2];
            smr.sharedMaterials = mats;
            smr.quality = SkinQuality.Bone2;
            smr.updateWhenOffscreen = false;
            // Root bone space: big enough for the whole body however it is curled or reared.
            smr.localBounds = new Bounds(Vector3.zero, Vector3.one * 130f);
            if (!shadows) smr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return smr;
        }

        // =====================================================================
        // Head
        // =====================================================================

        private const float MoralithHZ0 = -1.6f, MoralithHZ1 = 5.4f, MoralithJZ1 = 5.15f; // a long crocodilian snout
        private static readonly Vector3 MoralithJawPivot = new Vector3(0f, -0.05f, -0.95f);
        private static readonly float[] MoralithHT = { 0f, 0.12f, 0.24f, 0.33f, 0.5f, 0.75f, 0.9f, 1f };
        private static readonly float[] MoralithHW = { 1.2f, 1.42f, 1.36f, 1.05f, 0.88f, 0.7f, 0.58f, 0.46f };
        private static readonly float[] MoralithHH = { 1.45f, 1.56f, 1.38f, 1.12f, 0.95f, 0.84f, 0.7f, 0.46f };
        private static readonly float[] MoralithJT = { 0f, 0.15f, 0.4f, 0.7f, 0.9f, 1f };
        private static readonly float[] MoralithJW = { 1.0f, 1.15f, 0.9f, 0.68f, 0.54f, 0.44f };
        private static readonly float[] MoralithJD = { 0.95f, 0.92f, 0.72f, 0.52f, 0.42f, 0.36f };

        /// <summary>The upper head (cranium and upper jaw) in head space: t along (back to snout), phi round.</summary>
        private static Vector3 MoralithSkull(float t, float phi)
        {
            float cap = CharCapStart(t, 0.07f) * CharCapEnd(t, 0.05f);
            float z = Mathf.Lerp(MoralithHZ0, MoralithHZ1, t);
            float w = MoralithKeys(t, MoralithHT, MoralithHW) * cap;
            float h = MoralithKeys(t, MoralithHT, MoralithHH) * cap;
            float hb = 0.26f * cap;
            float cs = Mathf.Cos(phi), sn = Mathf.Sin(phi);
            float x = CharSPow(cs, 0.72f) * w;
            float y = sn >= 0f ? CharSPow(sn, 0.8f) * h : sn * hb;
            float topK = CharSmooth(0.05f, 0.35f, sn);
            float brow = MoralithGauss(t, 0.2f, 0.055f) * MoralithGauss(Mathf.Abs(cs), 0.6f, 0.15f) * topK * 0.24f;
            float sock = MoralithGauss(t, 0.215f, 0.032f) * MoralithGauss(Mathf.Abs(cs), 0.81f, 0.09f) * topK * 0.16f;
            float ridge = MoralithGauss(cs, 0f, 0.16f) * topK * (0.07f + 0.04f * Mathf.Sin(t * 55f)) * CharSmooth(0.3f, 0.5f, t);
            float nose = MoralithGauss(t, 0.93f, 0.02f) * MoralithGauss(Mathf.Abs(cs), 0.35f, 0.1f) * topK * 0.08f;
            float plates = topK * (1f - Mathf.Pow(MoralithPlateEdge(t * 20f, phi * 5f / Mathf.PI), 5f)) * 0.03f;
            Vector3 dir = new Vector3(cs, sn * 0.8f, 0f).normalized;
            return new Vector3(x, y, z) + dir * ((brow - sock + ridge - nose + plates) * cap);
        }

        /// <summary>The lower jaw in head space (subtract <see cref="MoralithJawPivot"/> for jaw space).</summary>
        private static Vector3 MoralithJawShape(float t, float phi)
        {
            float cap = CharCapStart(t, 0.08f) * CharCapEnd(t, 0.05f);
            float z = Mathf.Lerp(-1.3f, MoralithJZ1, t);
            float w = MoralithKeys(t, MoralithJT, MoralithJW) * cap;
            float d = MoralithKeys(t, MoralithJT, MoralithJD) * cap;
            float cs = Mathf.Cos(phi), sn = Mathf.Sin(phi);
            float x = CharSPow(cs, 0.8f) * w;
            float y = sn >= 0f ? sn * 0.13f * cap : -CharSPow(-sn, 0.85f) * d;
            float under = CharSmooth(0.5f, 0.85f, -sn);
            float q = t * 14f;
            float fr = q - Mathf.Floor(q);
            float ridge = under * 0.04f * fr * fr;
            Vector3 dir = new Vector3(cs, sn, 0f);
            return new Vector3(x, y - 0.04f, z) + dir * (ridge * cap);
        }

        private static float MoralithPlateEdge(float u, float v)
        {
            float row = Mathf.Floor(u);
            float fu = u - row;
            float vv = v + (Mathf.Abs(row) % 2f) * 0.5f;
            float fv = vv - Mathf.Floor(vv);
            return Mathf.Max(Mathf.Abs(2f * fu - 1f), Mathf.Abs(2f * fv - 1f));
        }

        private static Color MoralithSkullColour(float t, float phi, Vector3 p, float seed)
        {
            float sn = Mathf.Sin(phi), cs = Mathf.Cos(phi);
            float nz = CreatureNoise(p * 0.9f, seed);
            Color c;
            if (sn < -0.2f)
            {
                c = Color.Lerp(new Color(0.42f, 0.16f, 0.18f), new Color(0.6f, 0.28f, 0.3f), 0.5f + 0.5f * nz);
                float q = t * 14f;
                if (q - Mathf.Floor(q) < 0.22f) c *= 0.72f; // ridges on the palate
            }
            else if (sn < 0.1f) c = Color.Lerp(new Color(0.42f, 0.31f, 0.16f), new Color(0.6f, 0.47f, 0.24f), 0.5f + 0.5f * nz);
            else
            {
                c = Color.Lerp(new Color(0.06f, 0.17f, 0.2f), new Color(0.14f, 0.3f, 0.29f), 0.5f + 0.5f * nz);
                float e = MoralithPlateEdge(t * 20f, phi * 5f / Mathf.PI);
                c = Color.Lerp(c, new Color(0.62f, 0.5f, 0.24f), CharSmooth(0.8f, 0.96f, e) * 0.85f);
                float brow = MoralithGauss(t, 0.2f, 0.05f) * MoralithGauss(Mathf.Abs(cs), 0.6f, 0.14f);
                c = Color.Lerp(c, new Color(0.5f, 0.42f, 0.22f), brow * 0.6f);
                float sock = MoralithGauss(t, 0.215f, 0.04f) * MoralithGauss(Mathf.Abs(cs), 0.81f, 0.11f);
                c = Color.Lerp(c, new Color(0.03f, 0.08f, 0.1f), sock * 0.85f);
                float moss = CharSmooth(0.35f, 0.6f, CreatureNoise(p * 0.5f, seed + 3f)) * CharSmooth(0.4f, 0.8f, sn);
                c = Color.Lerp(c, new Color(0.27f, 0.35f, 0.12f), moss * 0.6f);
            }
            c.a = 0f;
            return c;
        }

        private static Color MoralithJawColour(float t, float phi, Vector3 p, float seed)
        {
            float sn = Mathf.Sin(phi);
            float nz = CreatureNoise(p * 0.9f, seed);
            Color c;
            if (sn > 0.35f) c = Color.Lerp(new Color(0.5f, 0.2f, 0.23f), new Color(0.64f, 0.31f, 0.33f), 0.5f + 0.5f * nz);
            else if (sn > -0.12f) c = Color.Lerp(new Color(0.42f, 0.31f, 0.16f), new Color(0.6f, 0.47f, 0.24f), 0.5f + 0.5f * nz);
            else if (sn < -0.62f)
            {
                c = Color.Lerp(new Color(0.86f, 0.8f, 0.62f), new Color(0.74f, 0.67f, 0.5f), 0.5f + 0.5f * nz);
                float q = t * 14f;
                if (q - Mathf.Floor(q) < 0.16f) c = Color.Lerp(c, new Color(0.48f, 0.42f, 0.3f), 0.7f);
            }
            else
            {
                c = Color.Lerp(new Color(0.06f, 0.17f, 0.2f), new Color(0.14f, 0.3f, 0.29f), 0.5f + 0.5f * nz);
                float e = MoralithPlateEdge(t * 16f, phi * 4f / Mathf.PI);
                c = Color.Lerp(c, new Color(0.62f, 0.5f, 0.24f), CharSmooth(0.8f, 0.96f, e) * 0.8f);
            }
            c.a = 0f;
            return c;
        }

        private static void MoralithHead(MoralithCtx ctx, Transform head, Transform jaw, List<Renderer> eyes, List<Transform> halos, out Light eyeLight)
        {
            var kit = ctx.Kit;
            float seed = ctx.Seed();
            Vector3 pivot = MoralithJawPivot;
            System.Func<float, float, Vector3> skull = MoralithSkull;
            // "Inside" points half way between the top and bottom of each section, so normals turn the right way to the tips.
            System.Func<float, Vector3> skullIn = t =>
            {
                Vector3 top = MoralithSkull(t, Mathf.PI * 0.5f), bottom = MoralithSkull(t, -Mathf.PI * 0.5f);
                return new Vector3(0f, (top.y + bottom.y) * 0.5f, Mathf.Lerp(MoralithHZ0, MoralithHZ1, t));
            };
            System.Func<float, float, Vector3> jawF = (t, ph) => MoralithJawShape(t, ph) - pivot;
            System.Func<float, Vector3> jawIn = t =>
            {
                Vector3 top = MoralithJawShape(t, Mathf.PI * 0.5f), bottom = MoralithJawShape(t, -Mathf.PI * 0.5f);
                return new Vector3(0f, (top.y + bottom.y) * 0.5f, Mathf.Lerp(-1.3f, MoralithJZ1, t)) - pivot;
            };

            // ---- Skull, with a dark throat behind the teeth.
            var sb = new B();
            MoralithGrid(sb, skull, skullIn, 140, 90, (t, ph, p) => MoralithSkullColour(t, ph, p, seed), null); // was 110 x 72
            MoralithEllipsoid(sb, new Vector3(0f, -0.2f, -0.7f), new Vector3(0.9f, 0f, 0f), new Vector3(0f, 0.55f, 0f), new Vector3(0f, 0f, 1.0f),
                new Color(0.2f, 0.06f, 0.07f, 0f), 20, 10);
            MoralithPart(ctx, "Skull", head, sb, kit.Hide, false);

            // ---- Lower jaw with its tongue.
            var jb = new B();
            if (jaw != null)
            {
                MoralithGrid(jb, jawF, jawIn, 110, 72, (t, ph, p) => MoralithJawColour(t, ph, p + pivot, seed + 5f), null); // was 90 x 56
                MoralithEllipsoid(jb, new Vector3(0f, 0.02f, 1.9f) - pivot, new Vector3(0.5f, 0f, 0f), new Vector3(0f, 0.14f, 0f), new Vector3(0f, 0f, 1.7f),
                    new Color(0.56f, 0.24f, 0.27f, 0f), 20, 10);
                MoralithPart(ctx, "Jaw", jaw, jb, kit.Hide, false);
            }

            // ---- Horns and spikes (gold, swept back).
            Color hornRoot = new Color(0.4f, 0.28f, 0.12f), hornTip = new Color(0.97f, 0.88f, 0.58f);
            var horns = new B();
            var teeth = new B();
            var jawDetail = new B();
            for (int sx = -1; sx <= 1; sx += 2)
            {
                float side = sx;
                float right = sx > 0 ? 0f : Mathf.PI; // phi of this side's mouth line
                // The great horns from the back of the skull, curving up at the tips.
                Vector3 r0 = skull(0.1f, Mathf.PI * 0.5f - side * 0.55f) + Vector3.down * 0.12f;
                MoralithPolyTube(horns, MoralithCurve(r0, new Vector3(side * 0.38f, 0.42f, -1f).normalized, new Vector3(side * 0.12f, 0.38f, 0.05f), 3.7f, 12),
                    0.38f, 0.02f, 9, hornRoot, hornTip, 0f, 0f, 10f, 0.05f);
                // A second, lower pair swept out over the jaw hinge.
                Vector3 r1 = skull(0.06f, sx > 0 ? 0.3f : Mathf.PI - 0.3f) - new Vector3(side * 0.1f, 0f, 0f);
                MoralithPolyTube(horns, MoralithCurve(r1, new Vector3(side * 0.75f, 0.05f, -1f).normalized, new Vector3(side * 0.1f, 0.3f, 0f), 2.4f, 10),
                    0.24f, 0.015f, 8, hornRoot, hornTip, 0f, 0f, 7f, 0.05f);
                // Brow spikes.
                float[] bt = { 0.15f, 0.21f, 0.27f };
                float[] bl = { 0.75f, 0.6f, 0.45f };
                for (int i = 0; i < bt.Length; i++)
                {
                    Vector3 p = skull(bt[i], sx > 0 ? 0.95f : Mathf.PI - 0.95f) + Vector3.down * 0.05f;
                    MoralithPolyTube(horns, MoralithCurve(p, new Vector3(side * 0.45f, 0.85f, -0.5f).normalized, new Vector3(0f, 0f, -0.15f), bl[i], 5),
                        0.11f, 0.01f, 6, hornRoot, hornTip, 0f, 0f, 0f, 0f);
                }
                // Cheek spikes behind the eyes.
                float[] ct = { 0.0f, 0.06f };
                float[] cl = { 1.1f, 0.85f };
                for (int i = 0; i < ct.Length; i++)
                {
                    Vector3 p = skull(ct[i] + 0.03f, sx > 0 ? 0.12f : Mathf.PI - 0.12f) - new Vector3(side * 0.08f, 0f, 0f);
                    MoralithPolyTube(horns, MoralithCurve(p, new Vector3(side * 0.9f, 0.05f, -0.55f).normalized, new Vector3(0f, 0.1f, -0.1f), cl[i], 5),
                        0.15f, 0.012f, 6, hornRoot, hornTip, 0f, 0f, 0f, 0f);
                }
                // Jaw spikes.
                float[] jt = { 0.04f, 0.11f, 0.19f };
                float[] jl = { 1.25f, 1.0f, 0.75f };
                if (jaw != null)
                    for (int i = 0; i < jt.Length; i++)
                    {
                        Vector3 p = jawF(jt[i] + 0.03f, sx > 0 ? -0.5f : Mathf.PI + 0.5f) - new Vector3(side * 0.08f, 0f, 0f);
                        MoralithPolyTube(jawDetail, MoralithCurve(p, new Vector3(side * 0.75f, -0.35f, -0.7f).normalized, new Vector3(0f, -0.1f, -0.1f), jl[i], 5),
                            0.15f, 0.012f, 6, hornRoot, hornTip, 0f, 0f, 0f, 0f);
                    }

                // Teeth: upper fangs hang down, lower ones point up; the longest near the front.
                Color toothRoot = new Color(0.84f, 0.78f, 0.62f), toothTip = new Color(0.98f, 0.96f, 0.88f);
                for (int i = 0; i <= 10; i++)
                {
                    float f = i / 10f;
                    float t = Mathf.Lerp(0.3f, 0.95f, f);
                    Vector3 p = skull(t, right);
                    p.x *= 0.9f;
                    float len = 0.22f + 0.32f * MoralithGauss(f, 0.62f, 0.12f) + 0.22f * MoralithGauss(f, 1f, 0.08f);
                    MoralithPolyTube(teeth, MoralithCurve(p + Vector3.up * 0.08f, new Vector3(-side * 0.12f, -1f, 0.1f).normalized, new Vector3(0f, 0f, -0.12f), len + 0.08f, 3),
                        0.06f + len * 0.17f, 0.008f, 5, toothRoot, toothTip, 0f, 0f, 0f, 0f);
                    if (jaw == null) continue;
                    float tj = Mathf.Lerp(0.3f, 0.93f, f);
                    Vector3 q = jawF(tj, right);
                    q.x *= 0.88f;
                    float lj = 0.18f + 0.26f * MoralithGauss(f, 0.55f, 0.14f) + 0.18f * MoralithGauss(f, 1f, 0.08f);
                    MoralithPolyTube(jawDetail, MoralithCurve(q - Vector3.up * 0.04f, new Vector3(-side * 0.1f, 1f, 0.12f).normalized, new Vector3(0f, 0f, -0.1f), lj + 0.08f, 3),
                        0.05f + lj * 0.17f, 0.008f, 5, toothRoot, toothTip, 0f, 0f, 0f, 0f);
                }
                // Nostrils.
                Vector3 ns = skull(0.935f, Mathf.PI * 0.5f - side * 0.45f);
                MoralithEllipsoid(teeth, ns, new Vector3(0.09f, 0f, 0f), new Vector3(0f, 0.05f, 0f), new Vector3(0f, 0f, 0.14f), new Color(0.04f, 0.05f, 0.05f), 12, 7);
            }
            // The crest down the middle of the skull, leading into the neck spikes.
            float[] crT = { 0.02f, 0.09f, 0.16f, 0.24f };
            float[] crL = { 1.05f, 1.2f, 0.95f, 0.7f };
            float[] crR = { 0.2f, 0.22f, 0.18f, 0.14f };
            for (int i = 0; i < crT.Length; i++)
            {
                Vector3 p = skull(crT[i] + 0.02f, Mathf.PI * 0.5f) + Vector3.down * 0.1f;
                MoralithPolyTube(horns, MoralithCurve(p, new Vector3(0f, 0.75f, -1f).normalized, new Vector3(0f, 0.15f, 0f), crL[i], 6),
                    crR[i], 0.012f, 7, hornRoot, hornTip, 0f, 0f, 4f, 0.04f);
            }
            // Barnacles on the jaw and cheeks.
            for (int i = 0; i < 10; i++)
            {
                bool onJaw = jaw != null && i < 6;
                float t = ctx.R(0.1f, 0.75f);
                float ph = onJaw ? (ctx.R(0f, 1f) < 0.5f ? ctx.R(-0.9f, -0.3f) : ctx.R(Mathf.PI + 0.3f, Mathf.PI + 0.9f))
                                 : (ctx.R(0f, 1f) < 0.5f ? ctx.R(0.2f, 0.5f) : ctx.R(Mathf.PI - 0.5f, Mathf.PI - 0.2f));
                if (onJaw)
                {
                    Vector3 p = jawF(t, ph);
                    MoralithBarnacle(jawDetail, p, MoralithNormal(jawF, t, ph, p, jawIn(t)), ctx.R(0.07f, 0.14f), ctx.Rng);
                }
                else
                {
                    Vector3 p = skull(t, ph);
                    MoralithBarnacle(teeth, p, MoralithNormal(skull, t, ph, p, skullIn(t)), ctx.R(0.07f, 0.13f), ctx.Rng);
                }
            }
            MoralithPart(ctx, "Horns", head, horns, kit.Horn, false);
            MoralithPart(ctx, "Teeth and Nostrils", head, teeth, kit.Horn, true);
            if (jaw != null) MoralithPart(ctx, "Lower Teeth and Spikes", jaw, jawDetail, kit.Horn, true);

            // ---- Eyes: a glowing cyan eye in each socket with a slit pupil, and a soft halo for the flare.
            var pupils = new B();
            for (int sx = -1; sx <= 1; sx += 2)
            {
                float t = 0.215f, ph = sx > 0 ? 0.62f : Mathf.PI - 0.62f;
                Vector3 p = skull(t, ph);
                Vector3 n = MoralithNormal(skull, t, ph, p, skullIn(t));
                Vector3 f = Vector3.forward - n * Vector3.Dot(Vector3.forward, n);
                if (f.sqrMagnitude < 1e-4f) f = Vector3.up;
                f.Normalize();
                Vector3 u = Vector3.Cross(n, f).normalized;
                string nm = sx < 0 ? "L" : "R";

                var eb = new B();
                MoralithEllipsoid(eb, Vector3.zero, f * 0.3f, u * 0.19f, n * 0.14f, Color.white, 24, 14);
                var eye = MeshObj("Eye " + nm, head, MoralithSave(ctx, eb, "MoralithEye"), kit.Eye, p - n * 0.06f, Quaternion.identity, Vector3.one, isStatic: false);
                CreatureNoShadow(eye);
                eyes.Add(eye.GetComponent<Renderer>());

                var hb = new B();
                // Kept just a little larger than the eye: a big halo plus bloom read as one huge glowing eye.
                MoralithEllipsoid(hb, Vector3.zero, f * 0.34f, u * 0.22f, n * 0.16f, Color.white, 22, 12);
                var halo = MeshObj("Eye Halo " + nm, head, MoralithSave(ctx, hb, "MoralithEyeHalo"), kit.Halo, p + n * 0.02f, Quaternion.identity, Vector3.one, isStatic: false);
                CreatureNoShadow(halo);
                halos.Add(halo);

                MoralithEllipsoid(pupils, p + n * 0.1f, f * 0.045f, u * 0.17f, n * 0.03f, Color.white, 16, 10);
            }
            var pupilT = MoralithPart(ctx, "Pupils", head, pupils, kit.Pupil, false, false);

            var lightGo = new GameObject("Eye Light");
            lightGo.transform.SetParent(head, false);
            lightGo.transform.localPosition = new Vector3(0f, 1.2f, 1.2f);
            eyeLight = lightGo.AddComponent<Light>();
            eyeLight.type = LightType.Point;
            eyeLight.color = new Color(0.35f, 0.95f, 1f);
            eyeLight.range = 16f;
            eyeLight.intensity = 0f;
            eyeLight.shadows = LightShadows.None;
            eyeLight.enabled = false;

            // ---- Frills: torn teal fin-wings behind the jaw and the skull.
            for (int sx = -1; sx <= 1; sx += 2)
            {
                float side = sx;
                string nm = sx < 0 ? "L" : "R";
                MoralithFinPivot(ctx, "Jaw Frill " + nm, head, head, new Vector3(side * 1.1f, 0.05f, -1.25f),
                    new Vector3(side * 0.85f, -0.15f, -0.55f), new Vector3(0f, 1f, 0.1f), 2.9f, 125f, 6, 0.08f, 0.075f, true);
                MoralithFinPivot(ctx, "Crown Frill " + nm, head, head, new Vector3(side * 0.85f, 1.05f, -1.45f),
                    new Vector3(side * 0.65f, 0.35f, -0.85f), new Vector3(0f, 0.7f, 0.3f), 2.5f, 90f, 5, 0.08f, 0.065f, true);
                // The great frilled fin-ears, fanned out sideways and back from behind the eyes.
                MoralithFinPivot(ctx, "Ear Fin " + nm, head, head, skull(0.08f, sx > 0 ? 0.55f : Mathf.PI - 0.55f) - new Vector3(side * 0.1f, 0f, 0f),
                    new Vector3(side * 0.9f, 0.45f, -0.7f), new Vector3(0f, 1f, -0.2f), 3.4f, 115f, 7, 0.07f, 0.07f, true);
            }

            // ---- Whisker barbels: long fleshy feelers drooping from the sides of the snout and the chin
            // (vertex alpha lets them sway in the seaweed material).
            var barbels = new B();
            Color barbRoot = new Color(0.14f, 0.3f, 0.27f), barbTip = new Color(0.72f, 0.62f, 0.34f);
            for (int sx = -1; sx <= 1; sx += 2)
            {
                float side = sx;
                Vector3 bp = skull(0.86f, sx > 0 ? 0.25f : Mathf.PI - 0.25f);
                MoralithPolyTube(barbels, MoralithCurve(bp, new Vector3(side * 0.55f, -0.45f, -0.6f).normalized, new Vector3(side * 0.05f, -0.35f, -0.3f), 3.6f, 12),
                    0.085f, 0.012f, 6, barbRoot, barbTip, 0f, 0.9f, 0f, 0f);
                Vector3 bp2 = skull(0.72f, sx > 0 ? 0.1f : Mathf.PI - 0.1f);
                MoralithPolyTube(barbels, MoralithCurve(bp2, new Vector3(side * 0.7f, -0.3f, -0.55f).normalized, new Vector3(0f, -0.3f, -0.2f), 2.2f, 9),
                    0.06f, 0.01f, 6, barbRoot, barbTip, 0f, 0.9f, 0f, 0f);
            }
            MoralithPart(ctx, "Barbels", head, barbels, kit.Weed, false, false);

            // ---- Seaweed dripping from the jaws (sway pivots) and from the upper lip.
            Vector3 down = head.InverseTransformDirection(Vector3.down);
            if (jaw != null)
            {
                float[] wt = { 0.35f, 0.62f };
                for (int sx = -1; sx <= 1; sx += 2)
                    for (int i = 0; i < wt.Length; i++)
                    {
                        Vector3 rootP = jawF(wt[i], sx > 0 ? -0.25f : Mathf.PI + 0.25f);
                        MoralithWeedPivot(ctx, "Jaw Seaweed " + (sx < 0 ? "L" : "R") + i, jaw, jaw, rootP, down, 3, 1.2f, 2.6f);
                    }
                MoralithWeedPivot(ctx, "Chin Seaweed", jaw, jaw, jawF(0.82f, -Mathf.PI * 0.5f), down, 2, 1.4f, 2.4f);
            }
            for (int sx = -1; sx <= 1; sx += 2)
                MoralithWeedPivot(ctx, "Lip Seaweed " + (sx < 0 ? "L" : "R"), head, head, skull(0.5f, sx > 0 ? -0.05f : Mathf.PI + 0.05f), down, 2, 1.5f, 2.3f);
        }

        // =====================================================================
        // Ripples
        // =====================================================================

        private static Mesh MoralithRippleMesh(MoralithCtx ctx)
        {
            var b = new B();
            const int seg = 56;
            float[] radii = { 0.55f, 0.84f, 1f };
            float[] alpha = { 0f, 0.9f, 0f };
            for (int r = 0; r < radii.Length; r++)
                for (int i = 0; i < seg; i++)
                {
                    float a = i / (float)seg * Mathf.PI * 2f;
                    b.Add(new Vector3(Mathf.Cos(a) * radii[r], 0f, Mathf.Sin(a) * radii[r]), Vector3.up, new Color(1f, 1f, 1f, alpha[r]));
                }
            for (int r = 0; r < radii.Length - 1; r++)
                for (int i = 0; i < seg; i++)
                {
                    int i0 = r * seg + i, i1 = r * seg + (i + 1) % seg, i2 = i1 + seg, i3 = i0 + seg;
                    MoralithTri(b, i0, i1, i2, Vector3.up);
                    MoralithTri(b, i0, i2, i3, Vector3.up);
                }
            return MoralithSave(ctx, b, "MoralithRipple");
        }

        // =====================================================================
        // Surfaces
        // =====================================================================

        private static Vector3 MoralithCentre(MoralithPath path, float s)
        {
            path.Eval(s, out var c, out _, out _, out _);
            return c;
        }

        /// <summary>A point on a body tube: slightly flattened belly with overlapping transverse plates.</summary>
        private static Vector3 MoralithTubeAt(MoralithPath path, System.Func<float, float> rad, float s, float th, float plateLen)
        {
            path.Eval(s, out var c, out _, out var side, out var d);
            float r = rad(s);
            float sn = Mathf.Sin(th), cs = Mathf.Cos(th);
            float ry = sn < 0f ? 0.86f : 0.97f;
            float bel = CharSmooth(0.42f, 0.7f, -sn);
            float q = s * path.Length / plateLen;
            float fr = q - Mathf.Floor(q);
            float ridge = bel * (0.05f * fr * fr - 0.02f);
            Vector3 dir = side * cs + d * (sn * ry);
            return c + dir * (r * (1f + ridge));
        }

        private static Color MoralithHideColour(float s, float th, Vector3 p, float plateLen, float length, float seed)
        {
            float sn = Mathf.Sin(th);
            float nz = CreatureNoise(p * 0.35f, seed);
            float nz2 = CreatureNoise(p * 1.3f, seed + 7f);
            Color hide = Color.Lerp(new Color(0.06f, 0.17f, 0.2f), new Color(0.13f, 0.29f, 0.28f), 0.5f + 0.5f * nz);
            hide = Color.Lerp(hide, new Color(0.1f, 0.2f, 0.3f), Mathf.Clamp01(nz2) * 0.35f); // blue patches
            float moss = CharSmooth(0.25f, 0.55f, CreatureNoise(p * 0.18f, seed + 3f)) * CharSmooth(-0.1f, 0.4f, sn);
            hide = Color.Lerp(hide, new Color(0.27f, 0.35f, 0.12f), moss * 0.75f);
            float bel = CharSmooth(0.45f, 0.62f, -sn);
            float q = s * length / plateLen;
            float fr = q - Mathf.Floor(q);
            Color belly = Color.Lerp(new Color(0.88f, 0.82f, 0.64f), new Color(0.74f, 0.67f, 0.5f), 0.5f + 0.5f * nz2);
            if (fr < 0.16f) belly = Color.Lerp(new Color(0.48f, 0.42f, 0.3f), belly, fr / 0.16f);
            float goldLine = 1f - Mathf.Clamp01(Mathf.Abs(-sn - 0.45f) / 0.07f);
            Color c = Color.Lerp(hide, belly, bel);
            c = Color.Lerp(c, new Color(0.62f, 0.48f, 0.22f), goldLine * 0.8f);
            c.a = 0f; // no wind sway
            return c;
        }

        /// <summary>
        /// A closed parametric surface F(a, b): a in 0..1 along (rows), b in 0..2pi round (periodic). Normals from
        /// finite differences, turned away from inside(a); winding follows the normals. Records a per vertex in track.
        /// </summary>
        private static void MoralithGrid(B b, System.Func<float, float, Vector3> F, System.Func<float, Vector3> inside, int na, int nb,
            System.Func<float, float, Vector3, Color> col, List<float> track)
        {
            int start = b.V.Count;
            for (int j = 0; j <= na; j++)
            {
                float a = j / (float)na;
                Vector3 ins = inside(a);
                for (int i = 0; i < nb; i++)
                {
                    float th = i / (float)nb * Mathf.PI * 2f;
                    Vector3 p = F(a, th);
                    b.Add(p, MoralithNormal(F, a, th, p, ins), col(a, th, p));
                    track?.Add(a);
                }
            }
            for (int j = 0; j < na; j++)
                for (int i = 0; i < nb; i++)
                {
                    int i0 = start + j * nb + i, i1 = start + j * nb + (i + 1) % nb, i2 = i1 + nb, i3 = i0 + nb;
                    Vector3 hint = b.N[i0] + b.N[i1] + b.N[i2] + b.N[i3];
                    MoralithTri(b, i0, i1, i2, hint);
                    MoralithTri(b, i0, i2, i3, hint);
                }
        }

        private static Vector3 MoralithNormal(System.Func<float, float, Vector3> F, float a, float th, Vector3 p, Vector3 inside)
        {
            const float e = 0.0025f, eb = 0.01f;
            float a0 = Mathf.Max(0f, a - e), a1 = Mathf.Min(1f, a + e);
            Vector3 da = F(a1, th) - F(a0, th);
            Vector3 db = F(a, th + eb) - F(a, th - eb);
            Vector3 n = Vector3.Cross(da, db);
            Vector3 o = p - inside;
            if (n.sqrMagnitude < 1e-12f)
            {
                // A pole (a closed end): point along the axis, away from the body.
                n = p - F(a > 0.5f ? Mathf.Max(0f, a - 0.03f) : Mathf.Min(1f, a + 0.03f), th);
                if (n.sqrMagnitude < 1e-12f) n = o;
                if (n.sqrMagnitude < 1e-12f) n = Vector3.up;
                return n.normalized;
            }
            n.Normalize();
            if (Vector3.Dot(n, o) < 0f) n = -n;
            return n;
        }

        private static void MoralithTri(B b, int i0, int i1, int i2, Vector3 outward)
        {
            Vector3 n = Vector3.Cross(b.V[i1] - b.V[i0], b.V[i2] - b.V[i0]);
            if (Vector3.Dot(n, outward) >= 0f) b.Tri(i0, i1, i2);
            else b.Tri(i0, i2, i1);
        }

        // =====================================================================
        // Scales
        // =====================================================================

        /// <summary>Rows of overlapping armour scales over the back and flanks of a tube (the belly is left as plates).</summary>
        private static void MoralithScatterScales(B b, List<float> track, MoralithPath path, System.Func<float, float> rad,
            System.Func<float, float, Vector3> F, System.Func<float, Vector3> inside, float rowLen, float colW, float tipSign,
            float s0, float s1, System.Random rng, float mossChance)
        {
            float L = path.Length;
            int rows = Mathf.Max(1, Mathf.FloorToInt((s1 - s0) * L / rowLen));
            const float th0 = -0.5f, th1 = Mathf.PI + 0.5f;
            for (int k = 0; k < rows; k++)
            {
                float s = s0 + (k + 0.5f) / rows * (s1 - s0);
                float r = rad(s);
                if (r < 0.25f) continue;
                float arc = r * (th1 - th0);
                float cw = colW * Mathf.Lerp(0.7f, 1f, Mathf.Clamp01(r / 2.4f));
                int cols = Mathf.Max(4, Mathf.RoundToInt(arc / cw));
                float off = (k & 1) * 0.5f;
                for (int c = 0; c < cols; c++)
                {
                    float th = th0 + (c + 0.5f + off) / cols * (th1 - th0) + ((float)rng.NextDouble() - 0.5f) * 0.04f;
                    float rnd = (float)rng.NextDouble();
                    Color edge = Color.Lerp(new Color(0.46f, 0.34f, 0.14f), new Color(0.8f, 0.64f, 0.32f), rnd);
                    Color inner = Color.Lerp(new Color(0.05f, 0.16f, 0.19f), new Color(0.12f, 0.27f, 0.27f), (float)rng.NextDouble());
                    if (rng.NextDouble() < 0.3) inner = Color.Lerp(inner, new Color(0.08f, 0.18f, 0.28f), 0.6f);
                    if (rng.NextDouble() < mossChance)
                    {
                        inner = new Color(0.26f, 0.34f, 0.12f);
                        edge = Color.Lerp(edge, inner, 0.5f);
                    }
                    Color mid = inner * 1.3f;
                    edge.a = inner.a = mid.a = 0f;
                    MoralithScale(b, track, F, inside, s, th, L, r, rowLen * 1.7f, arc / cols * 1.12f, tipSign, edge, inner, mid, Mathf.Clamp(r / 2f, 0.4f, 1f));
                }
            }
        }

        /// <summary>One kite-shaped armour scale lying on the surface: a gold rim around a dark, ridged centre, tip lifted.</summary>
        private static void MoralithScale(B b, List<float> track, System.Func<float, float, Vector3> F, System.Func<float, Vector3> inside,
            float a, float th, float metresA, float metresB, float len, float wid, float tipSign, Color edge, Color inner, Color centre, float liftK)
        {
            int start = b.V.Count;
            void AddP(float along, float across, float lift, Color c)
            {
                float aa = Mathf.Clamp01(a + tipSign * along / metresA);
                float tt = th + across / Mathf.Max(0.05f, metresB);
                Vector3 p = F(aa, tt);
                Vector3 n = MoralithNormal(F, aa, tt, p, inside(aa));
                b.Add(p + n * (lift * liftK), n, c);
                track?.Add(aa);
            }
            // Outer rim: root, one side, tip, other side.
            float[] oa = { -0.38f * len, 0.04f * len, 0.64f * len, 0.04f * len };
            float[] oc = { 0f, -0.5f * wid, 0f, 0.5f * wid };
            float[] ol = { -0.02f, 0.04f, 0.13f, 0.04f };
            float ka = 0.12f * len;
            for (int i = 0; i < 4; i++) AddP(oa[i], oc[i], ol[i], edge);
            for (int i = 0; i < 4; i++) AddP(ka + (oa[i] - ka) * 0.62f, oc[i] * 0.62f, ol[i] * 0.7f + 0.03f, inner);
            AddP(ka, 0f, 0.1f, centre);
            Vector3 hint = b.N[start + 8];
            for (int i = 0; i < 4; i++)
            {
                int o0 = start + i, o1 = start + (i + 1) % 4, n0 = start + 4 + i, n1 = start + 4 + (i + 1) % 4;
                MoralithTri(b, o0, o1, n1, hint);
                MoralithTri(b, o0, n1, n0, hint);
                MoralithTri(b, n0, n1, start + 8, hint);
            }
        }

        // =====================================================================
        // Small parts
        // =====================================================================

        /// <summary>Points on a gently bent curve: root + dir*len*u + bend*len*u^2.</summary>
        private static Vector3[] MoralithCurve(Vector3 root, Vector3 dir, Vector3 bend, float length, int segs)
        {
            var pts = new Vector3[Mathf.Max(2, segs + 1)];
            for (int i = 0; i < pts.Length; i++)
            {
                float u = i / (pts.Length - 1f);
                pts[i] = root + dir * (length * u) + bend * (length * u * u);
            }
            return pts;
        }

        /// <summary>
        /// A tapered tube along a polyline (horns, spikes, teeth, fin spines). Storybook-soft: the base stays thick
        /// for longer (a gentle, bulging taper), the end is never thinner than ~30% of the base, and it closes with
        /// a rounded dome instead of a needle point.
        /// </summary>
        private static void MoralithPolyTube(B b, Vector3[] pts, float r0, float r1, int sides, Color c0, Color c1, float alpha0, float alpha1,
            float ridges, float ridgeAmt)
        {
            int n = pts.Length;
            if (n < 2) return;
            sides = Mathf.Max(6, Mathf.RoundToInt(sides * 1.4f)); // rounder cross-sections
            r1 = Mathf.Max(r1, r0 * 0.3f);                         // chunky, blunt ends
            int start = b.V.Count;
            Vector3 t0 = (pts[1] - pts[0]).normalized;
            Vector3 refV = Mathf.Abs(Vector3.Dot(t0, Vector3.up)) < 0.85f ? Vector3.up : Vector3.right;
            Vector3 lastT = t0, lastS = Vector3.right, lastD = Vector3.up;
            float lastR = r1;
            for (int k = 0; k < n; k++)
            {
                Vector3 t = pts[Mathf.Min(k + 1, n - 1)] - pts[Mathf.Max(k - 1, 0)];
                t = t.sqrMagnitude > 1e-10f ? t.normalized : lastT;
                lastT = t;
                Vector3 s = Vector3.Cross(t, refV);
                if (s.sqrMagnitude < 1e-6f) s = Vector3.Cross(t, Vector3.forward);
                s.Normalize();
                Vector3 d = Vector3.Cross(s, t).normalized;
                float u = k / (n - 1f);
                float r = (r1 + (r0 - r1) * (1f - Mathf.Pow(u, 1.35f))) * (1f + ridgeAmt * Mathf.Sin(u * Mathf.PI * ridges));
                lastS = s; lastD = d; lastR = r;
                Color c = Color.Lerp(c0, c1, u);
                c.a = Mathf.Lerp(alpha0, alpha1, u);
                for (int i = 0; i < sides; i++)
                {
                    float a = i / (float)sides * Mathf.PI * 2f;
                    Vector3 nn = s * Mathf.Cos(a) + d * Mathf.Sin(a);
                    b.Add(pts[k] + nn * r, nn, c);
                }
            }
            // A rounded dome over the end: two shrinking rings, then the tip.
            Color tc = c1; tc.a = alpha1;
            const int capRings = 2;
            Vector3 endP = pts[n - 1];
            for (int q = 1; q <= capRings; q++)
            {
                float phi = q / (capRings + 1f) * Mathf.PI * 0.5f;
                float cr = Mathf.Cos(phi), sr = Mathf.Sin(phi);
                for (int i = 0; i < sides; i++)
                {
                    float a = i / (float)sides * Mathf.PI * 2f;
                    Vector3 nn = lastS * Mathf.Cos(a) + lastD * Mathf.Sin(a);
                    b.Add(endP + lastT * (lastR * sr) + nn * (lastR * cr), (nn * cr + lastT * sr).normalized, tc);
                }
            }
            int rings = n + capRings;
            for (int k = 0; k < rings - 1; k++)
                for (int i = 0; i < sides; i++)
                {
                    int i0 = start + k * sides + i, i1 = start + k * sides + (i + 1) % sides, i2 = i1 + sides, i3 = i0 + sides;
                    Vector3 hint = b.N[i0] + b.N[i1];
                    MoralithTri(b, i0, i1, i2, hint);
                    MoralithTri(b, i0, i2, i3, hint);
                }
            int tip = b.Add(endP + lastT * lastR, lastT, tc);
            int lastRing = start + (rings - 1) * sides;
            for (int i = 0; i < sides; i++)
                MoralithTri(b, lastRing + i, lastRing + (i + 1) % sides, tip, b.N[lastRing + i] + lastT);
        }

        /// <summary>A barnacle: a little volcano of shell with a dark opening.</summary>
        private static void MoralithBarnacle(B b, Vector3 p, Vector3 n, float size, System.Random rng)
        {
            n = n.sqrMagnitude > 1e-8f ? n.normalized : Vector3.up;
            Vector3 refV = Mathf.Abs(n.y) < 0.9f ? Vector3.up : Vector3.right;
            Vector3 s = Vector3.Cross(n, refV).normalized;
            Vector3 d = Vector3.Cross(s, n).normalized;
            const int seg = 7;
            int start = b.V.Count;
            float k = 0.9f + 0.15f * (float)rng.NextDouble();
            Color shell = new Color(0.78f * k, 0.75f * k, 0.66f * k, 0f), rim = new Color(0.9f, 0.88f, 0.8f, 0f), hole = new Color(0.18f, 0.16f, 0.15f, 0f);
            for (int i = 0; i < seg; i++)
            {
                float a = i / (float)seg * Mathf.PI * 2f;
                Vector3 dir = s * Mathf.Cos(a) + d * Mathf.Sin(a);
                b.Add(p + dir * size - n * 0.03f, (dir + n * 0.3f).normalized, shell);
                b.Add(p + dir * (size * 0.45f) + n * (size * 0.8f), (dir * 0.6f + n).normalized, rim);
            }
            int centre = b.Add(p + n * (size * 0.55f), n, hole);
            for (int i = 0; i < seg; i++)
            {
                int i0 = start + 2 * i, i1 = i0 + 1, j0 = start + 2 * ((i + 1) % seg), j1 = j0 + 1;
                Vector3 side = b.V[i0] - p + n * 0.2f;
                MoralithTri(b, i0, j0, j1, side);
                MoralithTri(b, i0, j1, i1, side);
                MoralithTri(b, i1, j1, centre, n);
            }
        }

        /// <summary>An ellipsoid with orthogonal semi-axes ax, ay, az.</summary>
        private static void MoralithEllipsoid(B b, Vector3 c, Vector3 ax, Vector3 ay, Vector3 az, Color col, int seg, int rings)
        {
            int start = b.V.Count;
            float lx = Mathf.Max(1e-4f, ax.sqrMagnitude), ly = Mathf.Max(1e-4f, ay.sqrMagnitude), lz = Mathf.Max(1e-4f, az.sqrMagnitude);
            for (int j = 0; j <= rings; j++)
            {
                float v = j / (float)rings * Mathf.PI;
                for (int i = 0; i < seg; i++)
                {
                    float u = i / (float)seg * Mathf.PI * 2f;
                    float x = Mathf.Cos(u) * Mathf.Sin(v), y = Mathf.Cos(v), z = Mathf.Sin(u) * Mathf.Sin(v);
                    Vector3 p = c + ax * x + ay * y + az * z;
                    Vector3 n = ax * (x / lx) + ay * (y / ly) + az * (z / lz);
                    if (n.sqrMagnitude < 1e-10f) n = ay;
                    b.Add(p, n.normalized, col);
                }
            }
            for (int j = 0; j < rings; j++)
                for (int i = 0; i < seg; i++)
                {
                    int i0 = start + j * seg + i, i1 = start + j * seg + (i + 1) % seg, i2 = i1 + seg, i3 = i0 + seg;
                    Vector3 hint = b.N[i0] + b.N[i1] + b.N[i2] + b.N[i3];
                    MoralithTri(b, i0, i1, i2, hint);
                    MoralithTri(b, i0, i2, i3, hint);
                }
        }

        /// <summary>A double-sided ribbon of seaweed along centre points (n = the way it faces); vertex alpha = sway.</summary>
        private static void MoralithRibbon(B b, Vector3[] c, Vector3[] n, float width, float phase)
        {
            int K = c.Length;
            if (K < 2) return;
            int start = b.V.Count;
            float tone = 0.85f + 0.25f * Mathf.Repeat(phase * 0.37f, 1f);
            Color c0 = new Color(0.2f * tone, 0.3f * tone, 0.08f * tone), c1 = new Color(0.42f * tone, 0.5f * tone, 0.16f * tone);
            for (int k = 0; k < K; k++)
            {
                float u = k / (K - 1f);
                Vector3 t = c[Mathf.Min(k + 1, K - 1)] - c[Mathf.Max(k - 1, 0)];
                t = t.sqrMagnitude > 1e-10f ? t.normalized : Vector3.down;
                Vector3 nn = n[k] - t * Vector3.Dot(n[k], t);
                if (nn.sqrMagnitude < 1e-8f) nn = Vector3.Cross(t, Vector3.right);
                if (nn.sqrMagnitude < 1e-8f) nn = Vector3.Cross(t, Vector3.forward);
                nn.Normalize();
                Vector3 side = Vector3.Cross(t, nn).normalized;
                float w = width * (1f - 0.55f * u) * (0.8f + 0.35f * Mathf.Sin(u * 8f + phase));
                Color col = Color.Lerp(c0, c1, u);
                col.a = Mathf.Clamp01(u * 1.1f);
                b.Add(c[k] - side * (w * 0.5f), nn, col);
                b.Add(c[k] + side * (w * 0.5f), nn, col);
                b.Add(c[k] - side * (w * 0.5f), -nn, col);
                b.Add(c[k] + side * (w * 0.5f), -nn, col);
            }
            for (int k = 0; k < K - 1; k++)
            {
                int i = start + k * 4, j = i + 4;
                MoralithTri(b, i, i + 1, j + 1, b.N[i]);
                MoralithTri(b, i, j + 1, j, b.N[i]);
                MoralithTri(b, i + 2, i + 3, j + 3, b.N[i + 2]);
                MoralithTri(b, i + 2, j + 3, j + 2, b.N[i + 2]);
            }
        }

        /// <summary>A strand of seaweed hanging from a point, waving a little along its length.</summary>
        private static void MoralithHangingWeed(B b, Vector3 root, Vector3 down, Vector3 side, float length, float width, float phase)
        {
            const int K = 8;
            down = down.normalized;
            side = (side - down * Vector3.Dot(side, down));
            if (side.sqrMagnitude < 1e-6f) side = Vector3.Cross(down, Vector3.forward);
            side.Normalize();
            Vector3 nrm = Vector3.Cross(down, side).normalized;
            var cs = new Vector3[K];
            var ns = new Vector3[K];
            for (int k = 0; k < K; k++)
            {
                float u = k / (K - 1f);
                cs[k] = root + down * (length * u) + side * (Mathf.Sin(u * 2.5f + phase) * 0.12f * length * u) + nrm * (Mathf.Cos(u * 2f + phase) * 0.08f * length * u);
                ns[k] = nrm;
            }
            MoralithRibbon(b, cs, ns, width, phase);
        }

        /// <summary>
        /// A webbed fin-wing: bony, round-tipped spines fanning out from the root with a teal membrane between
        /// them, softly scalloped at the edge and worn through here and there. Double-sided; vertex alpha = flutter.
        /// </summary>
        private static void MoralithFin(B b, Vector3 root, Vector3 outDir, Vector3 spreadDir, float length, float spanDeg, int spines,
            System.Random rng, float holes, float spineR)
        {
            outDir = outDir.sqrMagnitude > 1e-8f ? outDir.normalized : Vector3.forward;
            spreadDir = spreadDir - outDir * Vector3.Dot(spreadDir, outDir);
            if (spreadDir.sqrMagnitude < 1e-6f) spreadDir = Vector3.Cross(outDir, Vector3.up);
            if (spreadDir.sqrMagnitude < 1e-6f) spreadDir = Vector3.Cross(outDir, Vector3.right);
            spreadDir.Normalize();
            Vector3 nrm = Vector3.Cross(outDir, spreadDir).normalized;
            const int K = 7;
            // Soft scalloped edge: each gap between two spines is SUB rays wide and its edge dips in a smooth
            // sin^2 wave (rounded peaks at the spines, rounded hollows between) instead of a jagged sawtooth.
            const int SUB = 4;
            int gaps = Mathf.Max(1, spines - 1);
            int rays = gaps * SUB + 1;
            var spineK = new float[gaps + 1];
            for (int g = 0; g <= gaps; g++) spineK[g] = 0.94f + 0.12f * (float)rng.NextDouble();
            var dip = new float[gaps];
            for (int g = 0; g < gaps; g++) dip[g] = 0.14f + 0.1f * (float)rng.NextDouble();
            var pts = new Vector3[rays, K + 1];
            float half = spanDeg * 0.5f * Mathf.Deg2Rad;
            float cup = (float)rng.NextDouble() < 0.5 ? 1f : -1f;
            for (int r = 0; r < rays; r++)
            {
                float f = r / (rays - 1f);
                float al = Mathf.Lerp(-half, half, f);
                Vector3 dir = outDir * Mathf.Cos(al) + spreadDir * Mathf.Sin(al);
                int gi = Mathf.Min(r / SUB, gaps - 1);
                float lt = (r - gi * SUB) / (float)SUB; // 0 at this gap's first spine, 1 at its second
                float wave = Mathf.Sin(lt * Mathf.PI);
                float L = length * Mathf.Lerp(1f, 0.62f, Mathf.Abs(f * 2f - 1f));
                L *= Mathf.Lerp(spineK[gi], spineK[gi + 1], lt) * (1f - dip[gi] * wave * wave);
                for (int k = 0; k <= K; k++)
                {
                    float u = k / (float)K;
                    pts[r, k] = root + dir * (L * u) + nrm * (Mathf.Sin(u * Mathf.PI) * 0.07f * length * Mathf.Sin(f * Mathf.PI * 2f + 0.5f) * cup)
                                - spreadDir * (u * u * 0.06f * L);
                }
            }

            Color rootC = new Color(0.04f, 0.3f, 0.33f), midC = new Color(0.1f, 0.62f, 0.62f), edgeC = new Color(0.45f, 0.86f, 0.66f);
            var front = new int[rays, K + 1];
            var back = new int[rays, K + 1];
            for (int r = 0; r < rays; r++)
                for (int k = 0; k <= K; k++)
                {
                    float u = k / (float)K;
                    Color c = u < 0.6f ? Color.Lerp(rootC, midC, u / 0.6f) : Color.Lerp(midC, edgeC, (u - 0.6f) / 0.4f);
                    if (r % SUB == 0) c *= 1.12f; // lighter along the spines, like veins
                    c.a = u * 0.9f;
                    front[r, k] = b.Add(pts[r, k], nrm, c);
                    back[r, k] = b.Add(pts[r, k], -nrm, c);
                }
            for (int r = 0; r < rays - 1; r++)
                for (int k = 0; k < K; k++)
                {
                    if (k >= 2 && k <= K - 2 && rng.NextDouble() < holes * 0.35) continue; // an occasional small hole worn through
                    MoralithTri(b, front[r, k], front[r, k + 1], front[r + 1, k + 1], nrm);
                    MoralithTri(b, front[r, k], front[r + 1, k + 1], front[r + 1, k], nrm);
                    MoralithTri(b, back[r, k], back[r, k + 1], back[r + 1, k + 1], -nrm);
                    MoralithTri(b, back[r, k], back[r + 1, k + 1], back[r + 1, k], -nrm);
                }
            var row = new Vector3[K + 1];
            for (int r = 0; r < rays; r += SUB)
            {
                for (int k = 0; k <= K; k++) row[k] = pts[r, k];
                MoralithPolyTube(b, row, spineR, spineR * 0.4f, 5, new Color(0.62f, 0.52f, 0.32f), new Color(0.88f, 0.78f, 0.52f), 0f, 0.45f, 0f, 0f);
            }
        }

        /// <summary>A fin on its own pivot (at the root) under parent; root and directions are in space's local frame.</summary>
        private static Transform MoralithFinPivot(MoralithCtx ctx, string name, Transform parent, Transform space, Vector3 root, Vector3 outDir, Vector3 spread,
            float length, float span, int spines, float holes, float spineR, bool register)
        {
            var b = new B();
            MoralithFin(b, root, outDir, spread, length, span, spines, ctx.Rng, holes, spineR);
            var pivot = new GameObject(name).transform;
            pivot.SetParent(parent, false);
            pivot.position = space.TransformPoint(root);
            Vector3 fwd = space.TransformDirection(outDir.normalized);
            Vector3 up = space.TransformDirection(Vector3.Cross(outDir, spread));
            if (up.sqrMagnitude < 1e-6f || Vector3.Cross(fwd, up).sqrMagnitude < 1e-6f) up = Vector3.up;
            if (Vector3.Cross(fwd, up).sqrMagnitude < 1e-6f) up = Vector3.right;
            pivot.rotation = Quaternion.LookRotation(fwd, up);
            MoralithPart(ctx, "Fin", pivot, MoralithLocalize(b, space, pivot), ctx.Kit.Fin, false);
            if (register) ctx.Fins.Add(pivot);
            return pivot;
        }

        /// <summary>A few strands of seaweed hanging from a sway pivot (root and down in space's local frame).</summary>
        private static void MoralithWeedPivot(MoralithCtx ctx, string name, Transform parent, Transform space, Vector3 root, Vector3 down, int strands, float minLen, float maxLen)
        {
            var b = new B();
            Vector3 dn = down.sqrMagnitude > 1e-6f ? down.normalized : Vector3.down;
            for (int i = 0; i < strands; i++)
            {
                Vector3 at = root + new Vector3(ctx.R(-0.12f, 0.12f), 0f, ctx.R(-0.35f, 0.35f));
                MoralithHangingWeed(b, at, dn, Vector3.forward, ctx.R(minLen, maxLen), ctx.R(0.16f, 0.28f), ctx.R(0f, 6.28f));
            }
            var pivot = new GameObject(name).transform;
            pivot.SetParent(parent, false);
            pivot.position = space.TransformPoint(root);
            pivot.rotation = space.rotation;
            MoralithPart(ctx, "Strands", pivot, MoralithLocalize(b, space, pivot), ctx.Kit.Weed, true, false);
            ctx.Weeds.Add(pivot);
        }

        // =====================================================================
        // Helpers
        // =====================================================================

        private static float MoralithGauss(float x, float mu, float sigma)
        {
            float d = (x - mu) / Mathf.Max(1e-4f, sigma);
            return Mathf.Exp(-d * d);
        }

        private static float MoralithKeys(float t, float[] ts, float[] vs)
        {
            if (t <= ts[0]) return vs[0];
            for (int i = 0; i < ts.Length - 1; i++)
            {
                if (t > ts[i + 1]) continue;
                float u = (t - ts[i]) / Mathf.Max(1e-5f, ts[i + 1] - ts[i]);
                u = u * u * (3f - 2f * u);
                return Mathf.Lerp(vs[i], vs[i + 1], u);
            }
            return vs[vs.Length - 1];
        }

        /// <summary>Geometry built in from's local space, re-expressed in to's local space (rest pose).</summary>
        private static B MoralithLocalize(B src, Transform from, Transform to)
        {
            var o = new B();
            if (src.V.Count > 0) o.Append(src, to.worldToLocalMatrix * from.localToWorldMatrix, Color.white);
            return o;
        }

        private static Mesh MoralithSave(MoralithCtx ctx, B b, string name)
        {
            ctx.Tris += b.T.Count / 3;
            var mesh = b.ToMesh(name);
            SmoothNormalsWelded(mesh, 65f); // no split normals at poles / seams (double-sided fins stay two-sided)
            return SaveMesh(mesh, name);
        }

        /// <summary>A mesh child at identity under parent. Detail parts are switched off beyond the LOD distance.</summary>
        private static Transform MoralithPart(MoralithCtx ctx, string name, Transform parent, B b, Material mat, bool detail, bool shadows = true)
        {
            if (b == null || b.V.Count == 0 || b.T.Count == 0) return null;
            var t = MeshObj(name, parent, MoralithSave(ctx, b, "Moralith" + name.Replace(" ", "")), mat, Vector3.zero, Quaternion.identity, Vector3.one, isStatic: false);
            if (!shadows) CreatureNoShadow(t);
            if (detail) ctx.Detail.Add(t.gameObject);
            return t;
        }
    }
}

using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;

namespace GodsRhythm.EditorTools
{
    /// <summary>
    /// Everything that differs between stylised characters built from a four-view concept sheet: where the
    /// pictures are, how tall the character is, where the face sits in the front picture, and the painted palette.
    /// Landmarks are in front-picture pixels of the 1024x1536 sheet (x right, y down).
    /// </summary>
    internal sealed class StylisedSpec
    {
        public string key, label;              // "pip", "Pip" (assets, material names)
        public string front, back, side;       // file names in the concept-art folder
        public float lumThr = 28f;             // background key: 28 for the grey studio backdrop, higher for white sheets with soft ground shadows
        public float height = 1.2f;            // metres, soles to the top of the figure
        public float top = 8f, sole = 1505f;   // rows of the top of the figure and of the soles
        public float cx = 512f;                // face centre line
        public float eyeY = 150f, chinY = 260f;
        public float headBoxHalfW = 160f;      // the head (rebuilt in 3D) is cut out of the body silhouette inside this half-width
        public float headEnlarge = 1.05f;      // stylisation: head a little larger than in the picture
        public float headZ = 0f;               // head forward of the body's mid-plane (pixels)
        public float depthRatio = 0.8f;        // body depth as a share of its width (bounded by the profile picture)
        public Color hoodColor = new Color(0.3f, 0.38f, 0.52f);
        public Color skin, hairMid, hairLight, hairShadow, iris, brow;
        // 0 = curls, 1 = curls + bun, 2 = hood + beard; 3 / 4 = the picture's own hat and hair stay part of the body shell and
        // only the face is rebuilt in 3D (3 with a beard, 4 without); 5 = no human head at all (the whole picture is the body)
        public int hair;
        // Painted-face characters (hair mode 5): the picture's own face stays. Blinks are skin-coloured lids that pop out over
        // each eye and talking is a dark mouth patch, both lying on the body shell. Front-picture pixels.
        public float[] eyes;                   // per eye: x, y, half-width, half-height
        public float[] mouth;                  // x, y, half-width, half-height
        public Color lidColor = new Color(0.8f, 0.6f, 0.5f);
        // A hand-drawn profile for characters whose profile picture is too ragged to use directly: triples of
        // (row in the front picture, back limit, front limit), the limits in profile-picture pixels from the body
        // axis (profileAxis = the axis' x in the profile picture). Smoothly interpolated between the keys.
        public float[] profile;
        public float profileAxis;
        public float hullSmooth = 5f;          // rows of smoothing of the profile outline (more for busy, ragged profiles)
        public bool hull = true;               // body = two-view hull (front x profile silhouettes); false = the inflated front shell
        public int flankMode;                  // 0 = paint the flanks from the profile picture, 1 = "calm": a smooth colour band (busy characters)
        public float flankFrontFade = 0.78f;   // where the profile picture starts fading into the front edge colour (raise for big snouts/faces near the front)
        public bool sideFacesRight = true;     // which way the character faces in the profile picture
        public bool keepGround;                // pale hems reach the ground: do not filter neutral greys at the feet
        public float glow;                     // > 0: the brightest painted areas (glowing markings) also emit
        /// <summary>For hair modes 3 and 4: rows above this stay in the body silhouette (hat, hair); the face box below it is cut out.</summary>
        public float TopKeepY { get { return eyeY - 33f * HeadK; } }
        public int locks = 100;
        public int mouthClosed = 1, mouthOpen = 2; // indices into AsaFace.MouthNames
        public float blush = 0.4f, freckles = 0f, flour = 0f;
        // head shape and hair style, relative to the shared head rig
        public float cheekFull, jawWide, chinOut, cheekPuff, noseSmall, browDeep, cheekHollow, wrinkles;
        public float hairCurl = 1f, hairLength = 1f, hairRadius = 1f, hairReach = 30f; public bool hairSpiky;
        public float paintBrightness = 1f;     // lift for dark sheets (1 = as painted)
        public bool liftSkin = false;          // even the body's skin out to the fair target (off for weathered skin)

        /// <summary>Character pixels per Asa-head pixel: the head rig is Asa's, scaled to this face (eye line to chin).</summary>
        public float HeadK { get { return (chinY - eyeY) / (AsaHead.ChinY - AsaHead.EyeL.y); } }
        public float MetresPerPx { get { return height / (sole - top); } }
        public float CutY { get { return chinY + 12f * HeadK; } }
        public float NeckY { get { return chinY + (AsaHead.NeckY - AsaHead.ChinY) * HeadK; } }

        public static StylisedSpec Pip()
        {
            return new StylisedSpec
            {
                key = "pip", label = "Pip", front = "pip_front.png", back = "pip_back.png", side = "pip_side_a.png",
                lumThr = 70f, height = 1.05f, top = 6f, sole = 1502f, cx = 515f, eyeY = 185f, chinY = 318f,
                headBoxHalfW = 190f, headEnlarge = 1.18f, depthRatio = 0.72f,
                skin = new Color(0.97f, 0.78f, 0.66f), hairMid = new Color(0.72f, 0.31f, 0.11f), hairLight = new Color(0.92f, 0.52f, 0.22f),
                hairShadow = new Color(0.44f, 0.17f, 0.07f), iris = new Color(0.40f, 0.58f, 0.22f), brow = new Color(0.55f, 0.27f, 0.12f),
                hair = 0, locks = 170, mouthClosed = 2, mouthOpen = 3, blush = 0.5f, freckles = 1f,
                cheekFull = 0.10f, chinOut = -4f, cheekPuff = 4f, noseSmall = 4f,
                hairCurl = 0.45f, hairLength = 1.0f, hairRadius = 1.05f, hairReach = 36f, hairSpiky = true,
            };
        }

        public static StylisedSpec Marigold()
        {
            return new StylisedSpec
            {
                key = "marigold", label = "Marigold", front = "marigold_front.png", back = "marigold_back.png", side = "marigold_side_a.png",
                lumThr = 95f, height = 1.45f, top = 12f, sole = 1506f, cx = 482f, eyeY = 150f, chinY = 275f,
                headBoxHalfW = 185f, headEnlarge = 1.22f, depthRatio = 0.85f,
                skin = new Color(0.96f, 0.76f, 0.64f), hairMid = new Color(0.58f, 0.25f, 0.12f), hairLight = new Color(0.80f, 0.44f, 0.22f),
                hairShadow = new Color(0.33f, 0.13f, 0.08f), iris = new Color(0.50f, 0.32f, 0.12f), brow = new Color(0.45f, 0.22f, 0.12f),
                hair = 1, locks = 140, mouthClosed = 1, mouthOpen = 2, blush = 0.62f, freckles = 0.35f, flour = 1f,
                cheekFull = 0.16f, jawWide = 0.18f, cheekPuff = 5f, noseSmall = 2f, hairReach = 30f,
            };
        }

        // ---- the Tidecallers. White sheets; the hats, bandana and beanie stay as painted (hair modes 3 / 4).
        public static StylisedSpec Captain()
        {
            return new StylisedSpec
            {
                key = "captain", label = "Captain", front = "captain_front.png", back = "captain_back.png", side = "captain_side_a.png", sideFacesRight = false,
                lumThr = 80f, height = 1.98f, sole = -1f, cx = 492f, eyeY = 147f, chinY = 203f, headBoxHalfW = 52f, headEnlarge = 1.1f, headZ = 18f, depthRatio = 0.85f,
                skin = new Color(0.88f, 0.66f, 0.52f), hairMid = new Color(0.74f, 0.73f, 0.71f), hairLight = new Color(0.93f, 0.93f, 0.91f), hairShadow = new Color(0.50f, 0.49f, 0.50f),
                iris = new Color(0.38f, 0.55f, 0.70f), brow = new Color(0.70f, 0.69f, 0.67f),
                hair = 5, eyes = new float[] { 472f, 121f, 10f, 5.5f, 522f, 114f, 10f, 5.5f }, mouth = new float[] { 503f, 164f, 15f, 6f }, lidColor = new Color(0.72f, 0.45f, 0.30f),
            };
        }

        public static StylisedSpec Tamsin()
        {
            return new StylisedSpec
            {
                key = "tamsin", label = "Tamsin", front = "drummer_front.png", back = "drummer_back.png", side = "drummer_side_a.png",
                lumThr = 80f, height = 1.85f, sole = -1f, cx = 485f, eyeY = 139f, chinY = 200f, headBoxHalfW = 58f, headEnlarge = 1.1f, headZ = 20f, depthRatio = 0.95f,
                skin = new Color(0.66f, 0.43f, 0.30f), hairMid = new Color(0.14f, 0.11f, 0.10f), hairLight = new Color(0.30f, 0.26f, 0.24f), hairShadow = new Color(0.05f, 0.04f, 0.04f),
                iris = new Color(0.26f, 0.16f, 0.08f), brow = new Color(0.12f, 0.09f, 0.08f),
                hair = 5, eyes = new float[] { 463f, 82f, 13f, 5f, 523f, 81f, 13f, 5f }, mouth = new float[] { 496f, 129f, 24f, 9f }, lidColor = new Color(0.52f, 0.30f, 0.19f),
            };
        }

        public static StylisedSpec Wick()
        {
            return new StylisedSpec
            {
                key = "wick", label = "Wick", front = "lookout_front.png", back = "lookout_back.png", side = "lookout_side_a.png",
                lumThr = 80f, height = 1.95f, sole = -1f, cx = 512f, eyeY = 123f, chinY = 219f, headBoxHalfW = 84f, headEnlarge = 1.02f, headZ = 10f, depthRatio = 0.85f,
                skin = new Color(0.97f, 0.80f, 0.68f), hairMid = new Color(0.86f, 0.66f, 0.30f), hairLight = new Color(0.97f, 0.84f, 0.50f), hairShadow = new Color(0.60f, 0.42f, 0.16f),
                iris = new Color(0.36f, 0.56f, 0.82f), brow = new Color(0.72f, 0.52f, 0.24f),
                hair = 5, eyes = new float[] { 491f, 117f, 15f, 13f, 546f, 117f, 15f, 13f }, mouth = new float[] { 529f, 187f, 17f, 8f }, lidColor = new Color(0.90f, 0.62f, 0.45f),
            };
        }

        public static StylisedSpec Oyo()
        {
            return new StylisedSpec
            {
                key = "oyo", label = "Oyo", front = "accordionist_front.png", back = "accordionist_back.png", side = "accordionist_side_a.png",
                lumThr = 80f, height = 1.45f, sole = -1f, cx = 512f, eyeY = 230f, chinY = 420f, depthRatio = 1.0f, hair = 5, profileAxis = 450f,
                profile = new float[] { 25,-60,70,  100,-250,320,  230,-300,410,  330,-315,380,  420,-320,260,  520,-305,330,  700,-280,380,  860,-250,370,  950,-220,215,  1100,-200,200,  1200,-165,170,  1300,-120,120,  1420,-110,285,  1505,-105,285 },
                eyes = new float[] { 523f, 217f, 40f, 38f, 708f, 230f, 24f, 36f }, mouth = new float[] { 613f, 380f, 85f, 42f }, lidColor = new Color(0.50f, 0.64f, 0.82f),
                skin = new Color(0.6f, 0.7f, 0.85f), flankFrontFade = 0.95f, // his face fills the front of the profile: keep it
            };
        }

        // ---- the cast (CastPresence). Painted figures like the crew, with their glowing markings emitting.
        public static StylisedSpec SeaElder()
        {
            return new StylisedSpec
            {
                key = "elder", label = "SeaElder", front = "sea_elder_front.png", back = "sea_elder_back.png", side = "sea_elder_side_a.png",
                lumThr = 60f, height = 3.5f, sole = -1f, cx = 512f, depthRatio = 0.95f, hair = 5, glow = 1f, hullSmooth = 14f,
                eyes = new float[] { 486f, 100f, 13f, 7f, 566f, 100f, 13f, 7f }, mouth = new float[] { 526f, 160f, 20f, 8f }, lidColor = new Color(0.20f, 0.36f, 0.70f),
            };
        }

        public static StylisedSpec SongSpirit()
        {
            return new StylisedSpec
            {
                key = "spirit", label = "SongSpirit", front = "song_spirit_front.png", back = "song_spirit_back.png", side = "song_spirit_side_a.png",
                lumThr = 26f, height = 1.9f, sole = -1f, cx = 512f, depthRatio = 0.7f, hair = 5, glow = 0.7f, keepGround = true, profileAxis = 250f,
                profile = new float[] { 45,-45,45,  130,-100,60,  220,-110,50,  300,-150,70,  450,-170,90,  600,-180,100,  800,-170,100,  1000,-170,110,  1200,-200,120,  1400,-160,150,  1512,-170,150 },
                eyes = new float[] { 490f, 140f, 10f, 5f, 536f, 140f, 10f, 5f }, mouth = new float[] { 512f, 184f, 10f, 4.5f }, lidColor = new Color(0.86f, 0.62f, 0.46f),
            };
        }

        public static StylisedSpec Teodor()
        {
            return new StylisedSpec
            {
                key = "teodor", label = "Teodor", front = "teodor_front.png", back = "teodor_back.png", side = "teodor_side_a.png",
                lumThr = 28f, height = 1.6f, top = 8f, sole = 1510f, cx = 505f, eyeY = 105f, chinY = 200f,
                headBoxHalfW = 140f, headEnlarge = 1.3f, headZ = 25f, hoodColor = new Color(0.30f, 0.38f, 0.52f), depthRatio = 0.8f,
                skin = new Color(0.84f, 0.60f, 0.46f), hairMid = new Color(0.80f, 0.79f, 0.76f), hairLight = new Color(0.96f, 0.96f, 0.94f),
                hairShadow = new Color(0.56f, 0.55f, 0.56f), iris = new Color(0.40f, 0.54f, 0.66f), brow = new Color(0.78f, 0.77f, 0.74f),
                hair = 2, locks = 0, mouthClosed = 0, mouthOpen = 2, blush = 0.22f, paintBrightness = 1.2f, profileAxis = 420f,
                profile = new float[] { 215,-110,50,  300,-170,60,  400,-200,50,  500,-270,60,  650,-275,60,  800,-235,80,  950,-230,80,  1050,-200,60,  1150,-170,50,  1250,-150,30,  1350,-130,-35,  1440,-160,55,  1512,-160,60 },
                cheekFull = -0.07f, browDeep = 3f, cheekHollow = 2.5f, wrinkles = 1f,
            };
        }
    }

    /// <summary>
    /// The body of a stylised character that is not limb-animated (villagers sway and breathe as a whole): the
    /// front picture's silhouette, with the head cut out, inflated into a rounded two-sided shell. Each row's runs
    /// become elliptical cross-sections (as deep as the profile picture allows), so arms held away from the body,
    /// skirts, props and legs all come out as separate rounded volumes. The front face shows the front picture
    /// pixel for pixel; the back face shows the back picture warped run by run onto the same outline.
    /// </summary>
    internal static class StylisedBody
    {
        public const int W = 1024, H = 1536;

        private static List<Vector2> RowRuns(Func<int, bool> at, int minLen, int gap)
        {
            var runs = new List<Vector2>();
            int x = 0;
            while (x < W)
            {
                if (!at(x)) { x++; continue; }
                int s = x, e = x, miss = 0;
                while (x < W && miss < gap) { if (at(x)) { e = x; miss = 0; } else miss++; x++; }
                if (e - s + 1 >= minLen) runs.Add(new Vector2(s, e));
            }
            return runs;
        }

        /// <summary>Grid step (pixels) that gives a body of roughly 38k triangles whatever the size of the silhouette.</summary>
        public static int GridStep(bool[] m)
        {
            int area = 0;
            for (int i = 0; i < m.Length; i++) if (m[i]) area++;
            return Mathf.Clamp(Mathf.CeilToInt(Mathf.Sqrt(area * 4f / 38000f)), 5, 11);
        }

        public static bool[] BodyMask(StylisedSpec sp, AsaRefView front)
        {
            var m = new bool[W * H];
            float cut = sp.CutY;
            for (int y = 0; y < H; y++)
            {
                if (y > sp.sole) break;
                for (int x = 0; x < W; x++)
                {
                    if (!front.Fg(x, y)) continue;
                    if (sp.hair < 5 && y < cut && Mathf.Abs(x - sp.cx) < sp.headBoxHalfW && (sp.hair < 3 || y > sp.TopKeepY)) continue;
                    if (!sp.keepGround && y > sp.sole - 80f)
                    {
                        // the picture's soft ground shadow is neutral grey: nothing of the character down here is
                        Color32 c = front.px[Mathf.Min((int)(y * front.sy), front.h - 1) * front.w + Mathf.Min((int)(x * front.sx), front.w - 1)];
                        int mx = Mathf.Max(c.r, Mathf.Max(c.g, c.b)), mn = Mathf.Min(c.r, Mathf.Min(c.g, c.b));
                        if (mx - mn < 22 && mx > 85) continue;
                    }
                    m[y * W + x] = true;
                }
            }
            return m;
        }

        /// <summary>Half-depth (pixels) of the inflated body at every pixel of the mask.</summary>
        public static float[] Inflate(StylisedSpec sp, bool[] m, AsaRefView front, AsaRefView side)
        {
            var z = new float[W * H];
            float fh = Mathf.Max(1f, front.bottom - front.top), shh = side != null ? side.bottom - side.top : fh;
            // the profile's half-depth per row, smoothed down the figure (props and folds must not ripple the whole shell)
            var sideRaw = new float[H]; var sideSm = new float[H];
            for (int y = 0; y < H; y++)
                sideRaw[y] = side != null && side.RowExtent(side.top + (y - front.top) * shh / fh, 0f, W - 1, out float l0, out float r0) ? (r0 - l0) * 0.5f : -1f;
            for (int y = 0; y < H; y++)
            {
                float s = 0f; int n = 0;
                for (int q = -28; q <= 28; q++) { int k = y + q; if (k < 0 || k >= H || sideRaw[k] <= 0f) continue; s += sideRaw[k]; n++; }
                sideSm[y] = n > 0 ? s / n : -1f;
            }
            // the main run's depth per row, then smoothed down the figure so a ragged outline does not ripple the profile
            var mainRaw = new float[H]; var mainD = new float[H];
            for (int y = 0; y < H; y++)
            {
                int yy = y;
                var runs = RowRuns(x => m[yy * W + x], 2, 1);
                mainRaw[y] = -1f;
                if (runs.Count == 0) continue;
                float rr = 0f;
                for (int i = 0; i < runs.Count; i++) rr = Mathf.Max(rr, (runs[i].y - runs[i].x + 1f) * 0.5f);
                mainRaw[y] = Mathf.Clamp(sideSm[y] > 0f ? sideSm[y] * 0.94f : rr, 0.5f * rr, sp.depthRatio * rr);
            }
            for (int y = 0; y < H; y++)
            {
                float s = 0f; int n = 0;
                float ws = 0f;
                for (int q = -44; q <= 44; q++) { int k = y + q; if (k < 0 || k >= H || mainRaw[k] <= 0f) continue; float g = Mathf.Exp(-q * q / (2f * 20f * 20f)); s += mainRaw[k] * g; ws += g; n++; }
                mainD[y] = n > 0 ? s / ws : 0f;
            }
            for (int y = 0; y < H; y++)
            {
                int yy = y;
                var runs = RowRuns(x => m[yy * W + x], 2, 1);
                if (runs.Count == 0) continue;
                int main = 0;
                for (int i = 1; i < runs.Count; i++) if (runs[i].y - runs[i].x > runs[main].y - runs[main].x) main = i;
                for (int i = 0; i < runs.Count; i++)
                {
                    float l = runs[i].x, r = runs[i].y, rr = (r - l + 1f) * 0.5f;
                    // the main run takes its depth from the profile picture (which also holds props carried in front or behind,
                    // so it is capped against the width); limbs beside it are round
                    float d = i == main ? Mathf.Min(mainD[y], 1.6f * rr) : Mathf.Min(rr, 70f); // the smoothed profile: no row-by-row ripple
                    for (int x = (int)l; x <= (int)r; x++)
                    {
                        float t = (x + 0.5f - l) / (2f * rr) * 2f - 1f;
                        z[y * W + x] = d * Mathf.Sqrt(Mathf.Max(0f, 1f - t * t));
                    }
                }
            }
            // smooth (inside the mask only), so rows and neighbouring runs flow into each other
            var tmp = new float[W * H];
            const int rad = 9;
            for (int pass = 0; pass < 3; pass++)
            {
                Parallel.For(0, H, y =>
                {
                    for (int x = 0; x < W; x++)
                    {
                        if (!m[y * W + x]) { tmp[y * W + x] = 0f; continue; }
                        float s = 0f; int c = 0;
                        for (int k = -rad; k <= rad; k++) { int xx = x + k; if (xx < 0 || xx >= W || !m[y * W + xx]) continue; s += z[y * W + xx]; c++; }
                        tmp[y * W + x] = s / c;
                    }
                });
                Parallel.For(0, H, y =>
                {
                    for (int x = 0; x < W; x++)
                    {
                        if (!m[y * W + x]) { z[y * W + x] = 0f; continue; }
                        float s = 0f; int c = 0;
                        for (int k = -rad; k <= rad; k++) { int yy = y + k; if (yy < 0 || yy >= H || !m[yy * W + x]) continue; s += tmp[yy * W + x]; c++; }
                        z[y * W + x] = s / c;
                    }
                });
            }
            // round every edge off (tops of shoulders, hems, fingertips): depth falls to zero at the outline
            var dt = new float[W * H];
            for (int i = 0; i < dt.Length; i++) dt[i] = m[i] ? 1e6f : 0f;
            for (int y = 1; y < H - 1; y++)
                for (int x = 1; x < W - 1; x++)
                {
                    int i = y * W + x; if (!m[i]) continue;
                    dt[i] = Mathf.Min(dt[i], Mathf.Min(Mathf.Min(dt[i - 1] + 1f, dt[i - W] + 1f), Mathf.Min(dt[i - W - 1] + 1.4f, dt[i - W + 1] + 1.4f)));
                }
            for (int y = H - 2; y > 0; y--)
                for (int x = W - 2; x > 0; x--)
                {
                    int i = y * W + x; if (!m[i]) continue;
                    dt[i] = Mathf.Min(dt[i], Mathf.Min(Mathf.Min(dt[i + 1] + 1f, dt[i + W] + 1f), Mathf.Min(dt[i + W + 1] + 1.4f, dt[i + W - 1] + 1.4f)));
                }
            for (int i = 0; i < z.Length; i++) if (m[i]) z[i] *= Mathf.Sqrt(Mathf.Min(1f, dt[i] / 9f));
            return z;
        }

        /// <summary>The shell's half-depth per picture row (its deepest point, smoothed down the figure): the flank chart's scale.</summary>
        public static float[] RowDepth(float[] z)
        {
            var raw = new float[H]; var o = new float[H];
            for (int y = 0; y < H; y++) { float mx = 0f; for (int x = 0; x < W; x++) if (z[y * W + x] > mx) mx = z[y * W + x]; raw[y] = mx; }
            for (int y = 0; y < H; y++)
            {
                float s = 0f; int n = 0;
                for (int q = -22; q <= 22; q++) { int k = y + q; if (k < 0 || k >= H) continue; s += raw[k]; n++; }
                o[y] = Mathf.Max(1f, s / n);
            }
            return o;
        }

        /// <summary>True if picture b shows the figure facing the opposite way to picture a (its mask matches a's mirror image better than a itself).</summary>
        public static bool FacesOpposite(AsaRefView a, AsaRefView b)
        {
            int same = 0, mirrored = 0;
            float aw = Mathf.Max(1f, a.right - a.left), ah = Mathf.Max(1f, a.bottom - a.top), bw = Mathf.Max(1f, b.right - b.left), bh = Mathf.Max(1f, b.bottom - b.top);
            for (int j = 0; j < 96; j++)
                for (int i = 0; i < 48; i++)
                {
                    float u = (i + 0.5f) / 48f, v = (j + 0.5f) / 96f;
                    bool fa = a.Fg(a.left + u * aw, a.top + v * ah);
                    if (fa == b.Fg(b.left + u * bw, b.top + v * bh)) same++;
                    if (fa == b.Fg(b.left + (1f - u) * bw, b.top + v * bh)) mirrored++;
                }
            return mirrored > same + 40;
        }

        private static void SmoothRows(Vector3[] c, bool[] ok, int rad)
        {
            // fill gaps from the nearest row, then box-blur down the figure
            int last = -1;
            for (int y = 0; y < H; y++) { if (ok[y]) last = y; else if (last >= 0) c[y] = c[last]; }
            last = -1;
            for (int y = H - 1; y >= 0; y--) { if (ok[y]) last = y; else if (last >= 0) c[y] = c[last]; }
            var o = new Vector3[H];
            for (int y = 0; y < H; y++)
            {
                Vector3 s = new Vector3(0f, 0f, 0f); int n = 0;
                for (int q = -rad; q <= rad; q++) { int k = y + q; if (k < 0 || k >= H) continue; s += c[k]; n++; }
                o[y] = s / n;
            }
            Array.Copy(o, c, H);
        }

        /// <summary>The colour just inside one edge of the figure on a row of a picture.</summary>
        private static bool EdgeColour(AsaRefView v, float y, bool fromLeft, out Vector3 c)
        {
            c = new Vector3(0f, 0f, 0f);
            if (!v.RowExtent(y, 0f, W - 1, out float l, out float r)) return false;
            for (float inset = 16f; inset < 70f; inset += 6f)
            {
                float x = fromLeft ? l + inset : r - inset;
                if (x <= l || x >= r) break;
                if (v.Sample(x, y, out float cr, out float cg, out float cb)) { c = new Vector3(cr, cg, cb); return true; }
            }
            return false;
        }

        /// <summary>
        /// The flank texture (bottom-up rows). Left half = the flank facing picture-left in the front view (his right
        /// side), right half = his left side; within each half u runs from the back of the shell (0) to the front (1).
        /// "Profile" mode paints the profile picture warped row by row onto the shell's depth range (the second profile
        /// picture for the far flank when it faces the other way, otherwise the first one mirrored). "Calm" mode (busy
        /// characters) paints a smooth band between the colours at the back and front edges. Either way the chart
        /// feathers into the front / back edge colours so there is no hard seam.
        /// </summary>
        public static Color32[] BuildSideAtlas(StylisedSpec sp, AsaRefView front, AsaRefView back, AsaRefView side, AsaRefView sideB, int SW, int SH,
            float[] rowBack = null, float[] rowFront = null)
        {
            // with a hand-drawn profile the profile picture is projected straight on (no row-by-row stretching)
            bool ortho = sp.profile != null && sp.profileAxis > 0f && rowBack != null && rowFront != null;
            float kSide = Mathf.Max(1f, front.bottom - front.top) / Mathf.Max(1f, side.bottom - side.top);
            var o = new Color32[SW * SH]; var valid = new bool[SW * SH];
            float fh = Mathf.Max(1f, front.bottom - front.top), bh = back.bottom - back.top;
            bool useB = sideB != null && FacesOpposite(side, sideB);
            // profile extents per row, for both flank pictures
            var views = new[] { side, useB ? sideB : side };
            var faceRight = new[] { sp.sideFacesRight, useB ? !sp.sideFacesRight : sp.sideFacesRight };
            var sl = new float[2][]; var sr = new float[2][]; var has = new bool[2][]; var vy = new float[2][];
            for (int k = 0; k < 2; k++)
            {
                var v = views[k];
                float vh = v.bottom - v.top;
                var l = new float[H]; var r = new float[H]; var hs = new bool[H];
                sl[k] = new float[H]; sr[k] = new float[H]; has[k] = hs; vy[k] = new float[H];
                for (int y = 0; y < H; y++) { vy[k][y] = v.top + (y - front.top) * vh / fh; hs[y] = v.RowExtent(vy[k][y], 0f, W - 1, out l[y], out r[y]); }
                for (int y = 0; y < H; y++)
                {
                    float a = 0f, b = 0f; int n = 0;
                    for (int q = -10; q <= 10; q++) { int kk = y + q; if (kk < 0 || kk >= H || !hs[kk]) continue; a += l[kk]; b += r[kk]; n++; }
                    if (n > 0) { sl[k][y] = a / n + 2f; sr[k][y] = b / n - 2f; }
                }
            }
            // edge colours per row: [chart][0 = back edge, 1 = front edge]
            bool calm = sp.flankMode == 1;
            var edge = new Vector3[2][][];
            for (int k = 0; k < 2; k++)
            {
                edge[k] = new Vector3[2][];
                for (int e = 0; e < 2; e++)
                {
                    var col = new Vector3[H]; var ok = new bool[H];
                    for (int y = 0; y < H; y++)
                    {
                        // his right side (chart 0) is picture-left in the front view and picture-right in the back view
                        ok[y] = e == 1 ? EdgeColour(front, y, k == 0, out col[y]) : EdgeColour(back, back.top + (y - front.top) * bh / fh, k != 0, out col[y]);
                    }
                    SmoothRows(col, ok, calm ? 24 : 7);
                    edge[k][e] = col;
                }
            }
            int half = SW / 2;
            Parallel.For(0, SH, j =>
            {
                float y = (1f - (j + 0.5f) / SH) * H;
                int yi = Mathf.Clamp((int)y, 0, H - 1);
                for (int i = 0; i < SW; i++)
                {
                    int k = i < half ? 0 : 1;
                    float t = ((i - k * half) + 0.5f) / half;
                    Vector3 eb = edge[k][0][yi], ef = edge[k][1][yi];
                    Vector3 band = Vector3.Lerp(eb, ef, AsaImg.Smooth(0.15f, 0.85f, t));
                    Vector3 c = band;
                    if (!calm && (ortho || has[k][yi]))
                    {
                        float xs = Mathf.Lerp(sl[k][yi], sr[k][yi], faceRight[k] ? t : 1f - t);
                        if (ortho)
                        {
                            float zz = Mathf.Lerp(rowBack[yi], rowFront[yi], t) / kSide;
                            // the far flank shows the same picture mirrored
                            xs = sp.profileAxis + (sp.sideFacesRight ? zz : -zz);
                        }
                        if ((ortho ? side : views[k]).Sample(xs, ortho ? side.top + (y - front.top) / kSide : vy[k][yi], out float pr, out float pg, out float pb))
                        {
                            // feather into the neighbouring picture's edge colour at both ends of the chart
                            float ff = Mathf.Clamp(sp.flankFrontFade, 0.5f, 0.97f);
                            float w = AsaImg.Smooth(0.04f, 0.22f, t) * (1f - AsaImg.Smooth(ff, Mathf.Max(ff + 0.02f, 0.96f + (ff - 0.78f) * 0.15f), t));
                            c = Vector3.Lerp(band, new Vector3(pr, pg, pb), w);
                        }
                    }
                    o[j * SW + i] = new Color32((byte)Mathf.Clamp(c.x, 0f, 255f), (byte)Mathf.Clamp(c.y, 0f, 255f), (byte)Mathf.Clamp(c.z, 0f, 255f), 255);
                    valid[j * SW + i] = true;
                }
            });
            return o;
        }
        /// <summary>
        /// Two-view hull: the body as the intersection of the front silhouette (x, y) and the profile silhouette
        /// (z, y), as a front and a back depth map over the front mask. Per row the profile picture gives how far
        /// forward and back the figure reaches (so the side view shows the profile's own outline, not a guess), and
        /// each run of the front silhouette is rounded between those limits. Returns false if the profile is unusable.
        /// rowBack / rowFront are the profile's limits per row (front-picture pixels, z = 0 on the body axis).
        /// </summary>
        public static bool HullDepth(StylisedSpec sp, bool[] m, AsaRefView front, AsaRefView side, out float[] zF, out float[] zB, out float[] rowBack, out float[] rowFront)
        {
            zF = zB = rowBack = rowFront = null;
            if (side == null) return false;
            float fh = Mathf.Max(1f, front.bottom - front.top), shh = side.bottom - side.top;
            if (shh < 200f) return false;
            float k = fh / shh; // profile pixels -> front pixels
            if (sp.profile != null && sp.profile.Length >= 6)
            {
                int nk = sp.profile.Length / 3;
                var ky = new float[nk]; var kb = new float[nk]; var kf = new float[nk];
                for (int i = 0; i < nk; i++) { ky[i] = sp.profile[i * 3]; kb[i] = sp.profile[i * 3 + 1] * k; kf[i] = sp.profile[i * 3 + 2] * k; }
                rowBack = new float[H]; rowFront = new float[H];
                for (int y = 0; y < H; y++) { rowBack[y] = AsaRig.Curve(ky, kb, y); rowFront[y] = Mathf.Max(rowBack[y] + 6f, AsaRig.Curve(ky, kf, y)); }
                HullFill(sp, m, rowBack, rowFront, 0.4f, 12, out zF, out zB);
                return true;
            }
            var l = new float[H]; var r = new float[H]; var has = new bool[H];
            double sc = 0; int nc = 0;
            for (int y = 0; y < H; y++)
            {
                has[y] = side.RowExtent(side.top + (y - front.top) / k, 0f, W - 1, out l[y], out r[y]);
                if (has[y] && y > front.top + 0.35f * fh && y < front.top + 0.7f * fh) { sc += (l[y] + r[y]) * 0.5; nc++; }
            }
            if (nc < 50) return false;
            float xc = (float)(sc / nc); // the body axis in the profile picture
            var rb = new float[H]; var rf = new float[H];
            int last = -1;
            for (int y = 0; y < H; y++)
            {
                if (has[y])
                {
                    rf[y] = (sp.sideFacesRight ? r[y] - xc : xc - l[y]) * k;
                    rb[y] = (sp.sideFacesRight ? l[y] - xc : xc - r[y]) * k;
                    last = y;
                }
                else if (last >= 0) { rf[y] = rf[last]; rb[y] = rb[last]; }
            }
            last = -1;
            for (int y = H - 1; y >= 0; y--) { if (has[y]) last = y; else if (last >= 0) { rf[y] = rf[last]; rb[y] = rb[last]; } }
            // A median down the figure drops what sticks out for only a few rows (a rod, a fin, a strand of hair),
            // then a Gaussian rounds the rest: the busier the profile, the more of both (spec.hullSmooth).
            rowBack = new float[H]; rowFront = new float[H];
            int mw = Mathf.Max(1, Mathf.RoundToInt(sp.hullSmooth * 1.5f));
            var mb = new float[H]; var mf = new float[H];
            var win = new float[2 * mw + 1];
            for (int pass = 0; pass < 2; pass++)
            {
                var src = pass == 0 ? rb : rf; var dst = pass == 0 ? mb : mf;
                for (int y = 0; y < H; y++)
                {
                    int n = 0;
                    for (int q = -mw; q <= mw; q++) { int kk = y + q; if (kk < 0 || kk >= H) continue; win[n++] = src[kk]; }
                    Array.Sort(win, 0, n);
                    dst[y] = win[n / 2];
                }
            }
            float sig = Mathf.Max(1f, sp.hullSmooth);
            int gr = Mathf.CeilToInt(sig * 2.5f);
            for (int y = 0; y < H; y++)
            {
                float a = 0f, b = 0f, ws = 0f;
                for (int q = -gr; q <= gr; q++) { int kk = y + q; if (kk < 0 || kk >= H) continue; float g = Mathf.Exp(-q * q / (2f * sig * sig)); a += mb[kk] * g; b += mf[kk] * g; ws += g; }
                rowBack[y] = a / ws; rowFront[y] = Mathf.Max(a / ws + 6f, b / ws);
            }

            HullFill(sp, m, rowBack, rowFront, 0.6f, Mathf.Max(6, Mathf.RoundToInt(sp.hullSmooth * 1.4f)), out zF, out zB);
            return true;
        }

        /// <summary>Rounds every run of the front silhouette between the profile's back and front limits.</summary>
        private static void HullFill(StylisedSpec sp, bool[] m, float[] rowBack, float[] rowFront, float bodyShare, int blurPx, out float[] zF, out float[] zB)
        {
            var cen = new float[W * H]; var hal = new float[W * H];
            const float p = 2.6f; // rounder than a box, squarer than an ellipse
            for (int y = 0; y < H; y++)
            {
                int yy = y;
                var runs = RowRuns(x => m[yy * W + x], 2, 1);
                if (runs.Count == 0) continue;
                float widest = 0f;
                for (int i = 0; i < runs.Count; i++) widest = Mathf.Max(widest, runs[i].y - runs[i].x + 1f);
                float zc = (rowFront[y] + rowBack[y]) * 0.5f, zh = (rowFront[y] - rowBack[y]) * 0.5f;
                for (int i = 0; i < runs.Count; i++)
                {
                    float xl = runs[i].x, xr = runs[i].y, rr = (xr - xl + 1f) * 0.5f;
                    bool body = xr - xl + 1f >= bodyShare * widest; // the trunk, or a pair of legs: they span the whole profile
                    float h = body ? Mathf.Min(zh, 1.8f * rr) : Mathf.Min(zh, Mathf.Min(rr, 70f)); // a limb beside the body is round; nothing is far deeper than it is wide
                    float c = body ? zc : Mathf.Clamp(0f, rowBack[y] + h, Mathf.Max(rowBack[y] + h, rowFront[y] - h));
                    for (int x = (int)xl; x <= (int)xr; x++)
                    {
                        float t = Mathf.Abs((x + 0.5f - xl) / (2f * rr) * 2f - 1f);
                        cen[y * W + x] = c;
                        hal[y * W + x] = h * Mathf.Pow(Mathf.Max(0f, 1f - Mathf.Pow(t, p)), 1f / p);
                    }
                }
            }
            // busy profiles get a wider blur, so ledges between rows melt into one rounded body
            int blur = blurPx;
            SmoothInMask(cen, m, blur, 2);
            SmoothInMask(hal, m, blur, 2);
            // round every edge off: thickness falls to zero at the outline
            var dt = new float[W * H];
            for (int i = 0; i < dt.Length; i++) dt[i] = m[i] ? 1e6f : 0f;
            for (int y = 1; y < H - 1; y++)
                for (int x = 1; x < W - 1; x++)
                {
                    int i = y * W + x; if (!m[i]) continue;
                    dt[i] = Mathf.Min(dt[i], Mathf.Min(Mathf.Min(dt[i - 1] + 1f, dt[i - W] + 1f), Mathf.Min(dt[i - W - 1] + 1.4f, dt[i - W + 1] + 1.4f)));
                }
            for (int y = H - 2; y > 0; y--)
                for (int x = W - 2; x > 0; x--)
                {
                    int i = y * W + x; if (!m[i]) continue;
                    dt[i] = Mathf.Min(dt[i], Mathf.Min(Mathf.Min(dt[i + 1] + 1f, dt[i + W] + 1f), Mathf.Min(dt[i + W + 1] + 1.4f, dt[i + W - 1] + 1.4f)));
                }
            zF = new float[W * H]; zB = new float[W * H];
            for (int i = 0; i < zF.Length; i++)
            {
                if (!m[i]) continue;
                float h = hal[i] * Mathf.Sqrt(Mathf.Min(1f, dt[i] / 9f));
                zF[i] = cen[i] + h; zB[i] = cen[i] - h;
            }
        }


        private static void SmoothInMask(float[] a, bool[] m, int rad, int passes)
        {
            var tmp = new float[W * H];
            for (int pass = 0; pass < passes; pass++)
            {
                Parallel.For(0, H, y =>
                {
                    for (int x = 0; x < W; x++)
                    {
                        if (!m[y * W + x]) { tmp[y * W + x] = 0f; continue; }
                        float s = 0f; int c = 0;
                        for (int q = -rad; q <= rad; q++) { int xx = x + q; if (xx < 0 || xx >= W || !m[y * W + xx]) continue; s += a[y * W + xx]; c++; }
                        tmp[y * W + x] = s / c;
                    }
                });
                Parallel.For(0, H, y =>
                {
                    for (int x = 0; x < W; x++)
                    {
                        if (!m[y * W + x]) { a[y * W + x] = 0f; continue; }
                        float s = 0f; int c = 0;
                        for (int q = -rad; q <= rad; q++) { int yy = y + q; if (yy < 0 || yy >= H || !m[yy * W + x]) continue; s += tmp[yy * W + x]; c++; }
                        a[y * W + x] = s / c;
                    }
                });
            }
        }

        /// <summary>The body's depth maps: the two-view hull when the spec asks for it and the profile allows, else the inflated shell.</summary>
        public static void Shape(StylisedSpec sp, bool[] m, AsaRefView front, AsaRefView side, out float[] zF, out float[] zB, out float[] rowBack, out float[] rowFront)
        {
            if (sp.hull && HullDepth(sp, m, front, side, out zF, out zB, out rowBack, out rowFront)) return;
            zF = Inflate(sp, m, front, side);
            zB = null; rowBack = null; rowFront = null;
        }

        /// <summary>
        /// The two-sided body mesh (metres, soles at y = 0, facing +Z) from a front and a back depth map (zB null = the
        /// mirror of zF). Sub-mesh 0: the faces turned to the front or back (UV: left half = front picture, right half =
        /// back). Sub-mesh 1: the flanks, with their own chart (u across the depth, v down the figure) so the profile
        /// picture can cover them at full texel density.
        /// </summary>
        public static Mesh BuildMesh(StylisedSpec sp, bool[] m, float[] zF, int g, float[] zB = null, float[] rowBack = null, float[] rowFront = null)
        {
            if (zB == null) { zB = new float[zF.Length]; for (int i = 0; i < zB.Length; i++) zB[i] = -zF[i]; }
            if (rowBack == null || rowFront == null)
            {
                rowFront = RowDepth(zF);
                rowBack = new float[H];
                for (int y = 0; y < H; y++) rowBack[y] = -rowFront[y];
            }
            var sideTris = new List<int>();
            float cs = sp.MetresPerPx;
            int nx = W / g + 1, ny = H / g + 1;
            var kind = new byte[nx * ny];
            var px = new int[nx * ny]; var py = new int[nx * ny];
            for (int j = 0; j < ny; j++)
                for (int i = 0; i < nx; i++)
                {
                    int x = Mathf.Min(i * g, W - 1), y = Mathf.Min(j * g, H - 1), n = j * nx + i;
                    px[n] = x; py[n] = y;
                    if (m[y * W + x]) kind[n] = 1;
                }
            for (int j = 0; j < ny; j++)
                for (int i = 0; i < nx; i++)
                {
                    int n = j * nx + i;
                    if (kind[n] == 1) continue;
                    bool near = false;
                    for (int dj = -1; dj <= 1 && !near; dj++)
                        for (int di = -1; di <= 1; di++)
                        {
                            int ii = i + di, jj = j + dj;
                            if (ii < 0 || jj < 0 || ii >= nx || jj >= ny) continue;
                            if (kind[jj * nx + ii] == 1) { near = true; break; }
                        }
                    if (!near) continue;
                    int bx = -1, by = -1, best = int.MaxValue;
                    for (int dy = -g; dy <= g; dy++)
                        for (int dx = -g; dx <= g; dx++)
                        {
                            int x = px[n] + dx, y = py[n] + dy;
                            if (x < 0 || y < 0 || x >= W || y >= H || !m[y * W + x]) continue;
                            int d2 = dx * dx + dy * dy;
                            if (d2 < best) { best = d2; bx = x; by = y; }
                        }
                    if (bx < 0) continue;
                    kind[n] = 2; px[n] = bx; py[n] = by; // on the outline: the rim both faces share
                }

            var vs = new List<Vector3>(); var ns = new List<Vector3>(); var uv = new List<Vector2>(); var tris = new List<int>();
            var vf = new int[nx * ny]; var vb = new int[nx * ny];
            // per node and face (0 front, 1 back): how squarely it faces sideways, which way, and its depth
            var flank = new float[2][]; var sgn = new float[2][]; var nodeZ = new float[2][];
            for (int f = 0; f < 2; f++) { flank[f] = new float[nx * ny]; sgn[f] = new float[nx * ny]; nodeZ[f] = new float[nx * ny]; }
            Func<float[], int, int, float, float> Z = (arr, x, y, fallback) => (x < 0 || y < 0 || x >= W || y >= H || !m[y * W + x]) ? fallback : arr[y * W + x];
            for (int n = 0; n < kind.Length; n++)
            {
                vf[n] = vb[n] = -1;
                if (kind[n] == 0) continue;
                int x = px[n], y = py[n];
                float mid = (zF[y * W + x] + zB[y * W + x]) * 0.5f;
                float zf = mid, zb = mid;
                if (kind[n] == 1) { zf = Mathf.Max(zF[y * W + x], mid + 0.6f); zb = Mathf.Min(zB[y * W + x], mid - 0.6f); }
                float fxF = (Z(zF, x + 3, y, mid) - Z(zF, x - 3, y, mid)) / 6f, fyF = (Z(zF, x, y + 3, mid) - Z(zF, x, y - 3, mid)) / 6f;
                float fxB = (Z(zB, x + 3, y, mid) - Z(zB, x - 3, y, mid)) / 6f, fyB = (Z(zB, x, y + 3, mid) - Z(zB, x, y - 3, mid)) / 6f;
                Vector3 nf, nb;
                if (kind[n] == 2)
                {
                    var o = new Vector3(-fxF + fxB, -fyF + fyB, 0f);
                    nf = nb = o.sqrMagnitude > 1e-6f ? o.normalized : new Vector3(0f, 0f, 1f);
                    if (o.sqrMagnitude <= 1e-6f) nb = new Vector3(0f, 0f, -1f);
                }
                else { nf = new Vector3(-fxF, -fyF, 1f).normalized; nb = new Vector3(fxB, fyB, -1f).normalized; }
                float X = -(x - sp.cx) * cs, Y = (sp.sole - y) * cs;
                flank[0][n] = Mathf.Abs(fxF) / Mathf.Sqrt(fxF * fxF + fyF * fyF + 1f); sgn[0][n] = fxF; nodeZ[0][n] = zf;
                flank[1][n] = Mathf.Abs(fxB) / Mathf.Sqrt(fxB * fxB + fyB * fyB + 1f); sgn[1][n] = -fxB; nodeZ[1][n] = zb;
                vf[n] = vs.Count; vs.Add(new Vector3(X, Y, zf * cs)); ns.Add(new Vector3(-nf.x, -nf.y, nf.z)); uv.Add(new Vector2(x / (float)W * 0.5f, 1f - y / (float)H));
                vb[n] = vs.Count; vs.Add(new Vector3(X, Y, zb * cs)); ns.Add(new Vector3(-nb.x, -nb.y, nb.z)); uv.Add(new Vector2(0.5f + x / (float)W * 0.5f, 1f - y / (float)H));
            }
            float flankAt = sp.flankMode == 1 ? 0.84f : 0.68f; // calm bands stay out of the front view
            for (int j = 0; j < ny - 1; j++)
                for (int i = 0; i < nx - 1; i++)
                {
                    int a = j * nx + i, b = a + 1, c = a + nx + 1, d = a + nx;
                    if (kind[a] == 0 || kind[b] == 0 || kind[c] == 0 || kind[d] == 0) continue;
                    if (kind[a] != 1 && kind[b] != 1 && kind[c] != 1 && kind[d] != 1) continue;
                    for (int face = 0; face < 2; face++)
                    {
                        var vi = face == 0 ? vf : vb;
                        var fl = flank[face]; var sg = sgn[face];
                        if ((fl[a] + fl[b] + fl[c] + fl[d]) * 0.25f < flankAt)
                        {
                            AsaRig.Quad(tris, vs, ns, vi[a], vi[b], vi[c], vi[d]);
                            continue;
                        }
                        // a flank quad: its own vertices, mapped into the flank chart (left half: facing picture-left; right half: picture-right)
                        float chartU = sg[a] + sg[b] + sg[c] + sg[d] >= 0f ? 0f : 0.5f;
                        int b0 = vs.Count;
                        foreach (int node in new[] { a, b, c, d })
                        {
                            int row = Mathf.Clamp(py[node], 0, H - 1);
                            float span = Mathf.Max(1f, rowFront[row] - rowBack[row]);
                            vs.Add(vs[vi[node]]); ns.Add(ns[vi[node]]);
                            uv.Add(new Vector2(chartU + 0.5f * Mathf.Clamp((nodeZ[face][node] - rowBack[row]) / span, 0.01f, 0.99f), 1f - py[node] / (float)H));
                        }
                        AsaRig.Quad(sideTris, vs, ns, b0, b0 + 1, b0 + 2, b0 + 3);
                    }
                }
            return AsaRig.ListMesh(sp.label + "Body", vs, ns, uv, tris, sideTris);
        }
        /// <summary>
        /// A small elliptical patch lying on the front of the body shell (a blink lid or a talking mouth), lifted by
        /// <paramref name="lift"/> pixels. The mesh is relative to <paramref name="pivot"/>, the patch centre on the shell.
        /// </summary>
        public static Mesh Patch(StylisedSpec sp, float[] z, string name, float cxp, float cyp, float hw, float hh, float lift, out Vector3 pivot)
        {
            float cs = sp.MetresPerPx;
            Func<float, float, Vector3> at = (x, y) =>
            {
                int xi = Mathf.Clamp((int)x, 0, W - 1), yi = Mathf.Clamp((int)y, 0, H - 1);
                return new Vector3(-(x - sp.cx) * cs, (sp.sole - y) * cs, (z[yi * W + xi] + lift) * cs);
            };
            pivot = at(cxp, cyp);
            pivot.z -= lift * cs;
            var vs = new List<Vector3>(); var ns = new List<Vector3>(); var uv = new List<Vector2>(); var tris = new List<int>();
            const int rings = 5, seg = 20;
            vs.Add(at(cxp, cyp) - pivot); ns.Add(new Vector3(0f, 0f, 1f)); uv.Add(new Vector2(0.5f, 0.5f));
            for (int r = 1; r <= rings; r++)
                for (int k = 0; k < seg; k++)
                {
                    float a = k / (float)seg * 6.2831853f, rr = r / (float)rings;
                    vs.Add(at(cxp + Mathf.Cos(a) * hw * rr, cyp + Mathf.Sin(a) * hh * rr) - pivot);
                    ns.Add(new Vector3(-Mathf.Cos(a) * 0.3f * rr, -Mathf.Sin(a) * -0.3f * rr, 1f).normalized);
                    uv.Add(new Vector2(0.5f + 0.5f * Mathf.Cos(a) * rr, 0.5f - 0.5f * Mathf.Sin(a) * rr));
                }
            for (int k = 0; k < seg; k++)
            {
                int a = 1 + k, b = 1 + (k + 1) % seg;
                Vector3 n = Vector3.Cross(vs[a] - vs[0], vs[b] - vs[0]);
                if (n.z >= 0f) { tris.Add(0); tris.Add(a); tris.Add(b); } else { tris.Add(0); tris.Add(b); tris.Add(a); }
            }
            for (int r = 1; r < rings; r++)
                for (int k = 0; k < seg; k++)
                {
                    int a = 1 + (r - 1) * seg + k, b = 1 + (r - 1) * seg + (k + 1) % seg;
                    AsaRig.Quad(tris, vs, ns, a, b, b + seg, a + seg);
                }
            return AsaRig.ListMesh(name, vs, ns, uv, tris);
        }

        /// <summary>The body atlas (AW x AH, bottom-up rows): front picture on the left half, back picture warped onto the front outline on the right.</summary>
        public static Color32[] BuildAtlas(StylisedSpec sp, AsaRefView front, AsaRefView back, int AW, int AH,
            bool[] mk = null, float[] zf = null, AsaRefView side = null)
        {
            // Flanks: where the shell turns sideways the front / back pictures have nothing to offer, so the profile
            // picture is projected there: per row, the shell's depth range maps onto the profile's silhouette.
            float[] dmax = null, sL = null, sR = null, sY = null; bool[] sHas = null;
            if (mk != null && zf != null && side != null)
            {
                dmax = new float[H]; sL = new float[H]; sR = new float[H]; sY = new float[H]; sHas = new bool[H];
                var rawL = new float[H]; var rawR = new float[H]; var rawD = new float[H];
                float fh0 = Mathf.Max(1f, front.bottom - front.top), sh0 = side.bottom - side.top;
                for (int y = 0; y < H; y++)
                {
                    float mxz = 0f;
                    for (int x = 0; x < W; x++) if (zf[y * W + x] > mxz) mxz = zf[y * W + x];
                    rawD[y] = mxz;
                    sY[y] = side.top + (y - front.top) * sh0 / fh0;
                    sHas[y] = side.RowExtent(sY[y], 0f, W - 1, out rawL[y], out rawR[y]);
                }
                for (int y = 0; y < H; y++)
                {
                    float a = 0f, b = 0f, dsum = 0f; int n = 0, nd = 0;
                    for (int q = -22; q <= 22; q++)
                    {
                        int yy = y + q; if (yy < 0 || yy >= H) continue;
                        dsum += rawD[yy]; nd++;
                        if (sHas[yy]) { a += rawL[yy]; b += rawR[yy]; n++; }
                    }
                    dmax[y] = dsum / nd;
                    if (n > 0) { sL[y] = a / n + 3f; sR[y] = b / n - 3f; } else sHas[y] = false;
                }
            }
            // Per row: the outline extents of the figure in both pictures, smoothed down the figure so the warp never jitters.
            var ext = new float[4][];
            for (int k = 0; k < 4; k++) ext[k] = new float[H];
            var has = new bool[H];
            float fh = Mathf.Max(1f, front.bottom - front.top), bh = back.bottom - back.top;
            for (int y = 0; y < H; y++)
            {
                float yb0 = back.top + (y - front.top) * bh / fh;
                has[y] = front.RowExtent(y, 0f, W - 1, out float a0, out float a1) & back.RowExtent(yb0, 0f, W - 1, out float b0, out float b1);
                ext[0][y] = a0; ext[1][y] = a1; ext[2][y] = b0; ext[3][y] = b1;
            }
            var sm = new float[4][];
            for (int k = 0; k < 4; k++)
            {
                sm[k] = new float[H];
                for (int y = 0; y < H; y++)
                {
                    float s = 0f; int c = 0;
                    for (int q = -8; q <= 8; q++) { int yy = y + q; if (yy < 0 || yy >= H || !has[yy]) continue; s += ext[k][yy]; c++; }
                    sm[k][y] = c > 0 ? s / c : ext[k][y];
                }
            }
            var atlas = new Color32[AW * AH];
            var valid = new bool[AW * AH];
            int half = AW / 2;
            Parallel.For(0, AH, j =>
            {
                float y = (1f - (j + 0.5f) / AH) * H;
                int yi = Mathf.Clamp((int)y, 0, H - 1);
                for (int i = 0; i < AW; i++)
                {
                    bool isBack = i >= half;
                    float x = ((isBack ? i - half : i) + 0.5f) / half * W;
                    float r, g, b; bool ok;
                    if (!isBack) ok = front.Sample(x, y, out r, out g, out b);
                    else
                    {
                        r = g = b = 0f; ok = false;
                        if (has[yi])
                        {
                            float fl = sm[0][yi], fr = sm[1][yi], bl = sm[2][yi], br = sm[3][yi];
                            float t = Mathf.Clamp01((x - fl) / Mathf.Max(1f, fr - fl));
                            float yb = back.top + (y - front.top) * bh / fh;
                            ok = back.Sample(br - t * (br - bl), yb, out r, out g, out b);
                        }
                    }
                    if (dmax != null)
                    {
                        int xq = Mathf.Clamp((int)x, 3, W - 4), yq = Mathf.Clamp(yi, 3, H - 4), qi = yq * W + xq;
                        if (mk[qi] && sHas[yq] && dmax[yq] > 4f)
                        {
                            float fx = (zf[qi + 3] - zf[qi - 3]) / 6f, fy = (zf[qi + 3 * W] - zf[qi - 3 * W]) / 6f;
                            float nx3 = Mathf.Abs(fx) / Mathf.Sqrt(fx * fx + fy * fy + 1f);   // how squarely this bit of shell faces sideways
                            float ws = AsaImg.Smooth(0.80f, 0.95f, nx3); // only where the shell is nearly edge-on: the front view stays as painted
                            if (ws > 0f)
                            {
                                float zc = isBack ? -zf[qi] : zf[qi];
                                float t = Mathf.Clamp01((zc + dmax[yq]) / (2f * dmax[yq]));
                                float xs = Mathf.Lerp(sL[yq], sR[yq], sp.sideFacesRight ? t : 1f - t);
                                if (side.Sample(xs, sY[yq], out float pr, out float pg, out float pb))
                                {
                                    if (ok)
                                    {
                                        // where the views disagree badly (a prop held differently), keep the front / back colour
                                        float dist = Mathf.Abs(pr - r) + Mathf.Abs(pg - g) + Mathf.Abs(pb - b);
                                        ws *= 1f - 0.75f * AsaImg.Smooth(200f, 380f, dist);
                                        r = Mathf.Lerp(r, pr, ws); g = Mathf.Lerp(g, pg, ws); b = Mathf.Lerp(b, pb, ws);
                                    }
                                    else { r = pr; g = pg; b = pb; ok = true; }
                                }
                            }
                        }
                    }
                    if (ok) { atlas[j * AW + i] = new Color32((byte)r, (byte)g, (byte)b, 255); valid[j * AW + i] = true; }
                    else atlas[j * AW + i] = new Color32(0, 0, 0, 255);
                }
            });
            AsaImg.Inpaint(atlas, valid, AW, AH, false);
            return atlas;
        }
    }

    /// <summary>The shared head rig reshaped for one character: fuller or leaner cheeks and jaw, chin, brow, nose.</summary>
    internal sealed class StylisedFaceHead : AsaHead
    {
        private readonly StylisedSpec sp;

        public StylisedFaceHead(StylisedSpec spec)
        {
            sp = spec;
            for (int i = 0; i < KY.Length; i++)
            {
                if (KY[i] > 250f) continue; // the neck stays
                float a = (KY[i] - 195f) / 38f, j = (KY[i] - 226f) / 18f, c = (KY[i] - 215f) / 15f;
                KW[i] *= 1f + sp.cheekFull * Mathf.Exp(-0.5f * a * a) + sp.jawWide * Mathf.Exp(-0.5f * j * j);
                KF[i] += sp.chinOut * Mathf.Exp(-0.5f * c * c);
            }
            Init();
        }

        protected override float Relief(float xo, float y, float d)
        {
            float r = base.Relief(xo, y, d);
            float f = AsaImg.Smooth(0f, 0.4f, d);
            if (f <= 0f) return r;
            float ax = Mathf.Abs(xo);
            r += f * (sp.cheekPuff * AsaImg.Gauss(ax - 40f, y - 172f, 20f, 18f)
                      - sp.noseSmall * AsaImg.Gauss(xo, y - 150f, 11f, 16f)
                      + sp.browDeep * (AsaImg.Gauss(ax - 30f, y - 113f, 26f, 8f) - 0.8f * AsaImg.Gauss(ax - 31.5f, y - 133f, 20f, 12f))
                      - sp.cheekHollow * AsaImg.Gauss(ax - 40f, y - 186f, 14f, 16f));
            return r;
        }
    }

    /// <summary>
    /// A soft cloth hood: a loose shell round the head that frames the face, hangs down over the neck onto the
    /// shoulders (so there is no gap to the shawl), with draped folds and a ragged hem. Asa pixel space.
    /// </summary>
    internal sealed class StylisedHood : AsaHead
    {
        public StylisedHood()
        {
            KY = new float[] { 2, 6, 16, 32, 56, 84, 112, 142, 172, 202, 232, 262, 300, 345 };
            KW = new float[] { 0.5f, 26, 52, 74, 90, 98, 102, 102, 100, 98, 100, 110, 128, 152 };
            KF = new float[] { 0.5f, 26, 58, 90, 112, 121, 121, 114, 106, 96, 90, 92, 104, 122 };
            KB = new float[] { 0.5f, 26, 58, 92, 112, 120, 124, 124, 120, 114, 110, 114, 128, 146 };
            Init();
        }

        protected override float Relief(float xo, float y, float d) { return 0f; }
        protected override bool HasEars { get { return false; } }

        /// <summary>The hem: high over the forehead, sweeping down beside the cheeks to the shoulders; ragged.</summary>
        public float Low(float u)
        {
            AsaTube.Lat(u, Expo, out float a, out float d);
            float open = d > 0f ? AsaImg.Smooth(0.5f, 0.86f, Mathf.Abs(a)) : 1f;
            return Mathf.Lerp(76f, 336f, open) + 7f * Mathf.Sin(u * 6.2832f * 11f) + 4f * Mathf.Sin(u * 6.2832f * 29f + 1f);
        }

        protected override float VScale(float u) { return InvYL(Low(u)); }

        /// <summary>The hood surface with its draped folds (deeper toward the shoulders).</summary>
        public Vector3 Folded(float u, float v)
        {
            Vector3 p = P(u, v), o = p - Centre(u, v);
            o.y = 0f;
            if (o.sqrMagnitude < 1e-6f) return p;
            float yl = YLof(u, v);
            float f = 5f * Mathf.Sin(u * 6.2832f * 9f + yl * 0.03f) * AsaImg.Smooth(40f, 170f, yl)
                    + 4f * Mathf.Sin(u * 6.2832f * 17f + 1f - yl * 0.02f) * AsaImg.Smooth(150f, 320f, yl);
            return p + o.normalized * f + new Vector3(0f, 0f, -8f * AsaImg.Smooth(60f, 200f, yl)); // sits back off the face a little
        }
    }
    /// <summary>Painted head texture and the extra hair pieces of the stylised villagers (the head itself is Asa's rig, in Asa's pixel space).</summary>
    internal static class StylisedHead
    {
        /// <summary>Fair even skin with a soft blush, gentle nose shading, optional freckles and flour: no photo pixels at all.</summary>
        public static AsaTexelShader FacePaint(StylisedSpec sp)
        {
            return (float u, float v, Vector3 p, Vector3 n, ref AsaTexel o) =>
            {
                float r = sp.skin.r * 255f, g = sp.skin.g * 255f, b = sp.skin.b * 255f;
                if (n.z > 0f)
                {
                    float xo = p.x - AsaHead.CXH, ax = Mathf.Abs(xo), y = p.y;
                    float blush = sp.blush * AsaImg.Gauss(ax - 41f, y - 169f, 18f, 12f);
                    r = Mathf.Lerp(r, 240f, blush); g = Mathf.Lerp(g, 138f, blush); b = Mathf.Lerp(b, 128f, blush);
                    float sh = 0.24f * AsaImg.Gauss(ax, y - 165f, 9f, 3.2f) + 0.12f * AsaImg.Gauss(ax - 10.5f, y - 150f, 3.2f, 11f);
                    r *= 1f - sh * 0.8f; g *= 1f - sh; b *= 1f - sh;
                    if (sp.freckles > 0f && y > 142f && y < 180f && ax < 62f)
                    {
                        float cxr = Mathf.Floor(xo / 6.5f), cyr = Mathf.Floor(y / 6.5f);
                        if (AsaImg.Hash(cxr, cyr) < 0.42f)
                        {
                            float fx = (cxr + 0.25f + 0.5f * AsaImg.Hash(cyr, cxr + 7f)) * 6.5f, fy = (cyr + 0.25f + 0.5f * AsaImg.Hash(cxr + 3f, cyr)) * 6.5f;
                            float d = Mathf.Sqrt((xo - fx) * (xo - fx) + (y - fy) * (y - fy));
                            float f = (1f - AsaImg.Smooth(0.7f, 1.7f, d)) * 0.6f * sp.freckles * (1f - AsaImg.Smooth(40f, 62f, ax) * 0.5f);
                            r = Mathf.Lerp(r, 196f, f); g = Mathf.Lerp(g, 112f, f); b = Mathf.Lerp(b, 70f, f);
                        }
                    }
                    if (sp.wrinkles > 0f)
                    {
                        float w = 0f;
                        foreach (float fy in new[] { 86f, 95f, 104f }) w += Mathf.Exp(-(y - fy - 0.02f * ax) * (y - fy - 0.02f * ax) / 2.2f) * (1f - AsaImg.Smooth(34f, 50f, ax));
                        w += Seg(ax, y, 57f, 133f, 70f, 125f) + Seg(ax, y, 58f, 135f, 71f, 135f) + Seg(ax, y, 57f, 137f, 69f, 144f); // crow's feet
                        w += 0.8f * Seg(ax, y, 14f, 147f, 44f, 149f) + Seg(ax, y, 15f, 160f, 27f, 188f);                           // under the eyes, beside the nose
                        w = Mathf.Min(1f, w) * 0.3f * sp.wrinkles;
                        r *= 1f - w * 0.7f; g *= 1f - w * 0.85f; b *= 1f - w * 0.9f;
                    }
                    if (sp.flour > 0f)
                    {
                        float fl = sp.flour * 0.7f * (AsaImg.Gauss(xo + 46f, y - 182f, 9f, 13f) + 0.8f * AsaImg.Gauss(xo - 52f, y - 160f, 6f, 9f))
                                   * (0.6f + 0.4f * AsaImg.Noise(xo * 0.4f, y * 0.4f));
                        r = Mathf.Lerp(r, 250f, fl); g = Mathf.Lerp(g, 246f, fl); b = Mathf.Lerp(b, 238f, fl);
                    }
                }
                o.r += r; o.g += g; o.b += b; o.w += 1f;
            };
        }

        private static float Seg(float px, float py, float ax, float ay, float bx, float by)
        {
            float vx = bx - ax, vy = by - ay, t = Mathf.Clamp01(((px - ax) * vx + (py - ay) * vy) / (vx * vx + vy * vy));
            float dx = px - (ax + vx * t), dy = py - (ay + vy * t);
            return Mathf.Exp(-(dx * dx + dy * dy) / 2f);
        }

        /// <summary>A flat-coloured atlas for a cloth hood (soft painted variation), from a colour sampled off the picture.</summary>
        public static Color32[] ClothTexture(Color c, int size)
        {
            var o = new Color32[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    // soft painted blotches, a fine weave, darker in the folds (they follow u) and worn pale toward the hem (low v)
                    float k = 0.84f + 0.3f * AsaImg.Noise(x * 0.05f, y * 0.05f) + 0.07f * AsaImg.Noise(x * 0.4f, y * 0.4f)
                              + 0.05f * Mathf.Sin(x * 6.2832f * 9f / size) + 0.12f * (1f - AsaImg.Smooth(0f, 0.3f, y / (float)size));
                    o[y * size + x] = new Color32((byte)Mathf.Clamp(c.r * k * 255f, 0f, 255f), (byte)Mathf.Clamp(c.g * k * 255f, 0f, 255f), (byte)Mathf.Clamp(c.b * k * 255f, 0f, 255f), 255);
                }
            return o;
        }

        /// <summary>A round bun of hair at the back of the crown (a closed ellipsoid), Asa pixel space.</summary>
        public static Mesh BuildBun(Vector3 pivot)
        {
            Vector3 c = new Vector3(AsaHead.CXH, 30f, AsaHead.ZH - 78f);
            Vector3 rad = new Vector3(50f, 46f, 46f);
            Func<float, float, Vector3> P = (u, v) =>
            {
                float th = u * 6.2831853f, ph = Mathf.Lerp(0.02f, 0.98f, v) * Mathf.PI;
                float bump = 1f + 0.07f * Mathf.Sin(th * 5f + ph * 4f);
                return c + new Vector3(Mathf.Sin(ph) * Mathf.Cos(th) * rad.x, -Mathf.Cos(ph) * rad.y, Mathf.Sin(ph) * Mathf.Sin(th) * rad.z) * bump;
            };
            return AsaRig.SurfaceMesh("HairBun", P, (u, v) => c, 28, 18, true, pivot);
        }

        /// <summary>A full beard and moustache of soft tapering locks hanging from the cheeks, lip and chin (Asa pixel space).</summary>
        public static Mesh BuildBeard(AsaHead head, Vector3 pivot)
        {
            var vs = new List<Vector3>(); var ns = new List<Vector3>(); var uv = new List<Vector2>(); var tris = new List<int>();
            var rng = new System.Random(77);
            Func<float, float, float> R = (a, b) => a + (b - a) * (float)rng.NextDouble();
            Action<Vector3, Vector3, float, float> lockTube = (root, dir, len, rad) =>
            {
                const int n = 8;
                var path = new Vector3[n];
                float ph = R(0f, 6.28f), amp = R(2f, 5f);
                Vector3 sideDir = Vector3.Cross(dir, new Vector3(0f, 0f, 1f));
                sideDir = sideDir.sqrMagnitude > 1e-4f ? sideDir.normalized : new Vector3(1f, 0f, 0f);
                for (int i = 0; i < n; i++)
                {
                    float t = i / (float)(n - 1);
                    path[i] = root + dir * (len * t) + sideDir * (amp * Mathf.Sin(ph + t * 5f) * t) + new Vector3(0f, 0f, 5f * Mathf.Sin(t * 3.1416f));
                }
                AsaStaff.PathTube(vs, ns, uv, tris, path, t => rad * Mathf.Sqrt(Mathf.Max(0.03f, 1f - t * t * t)) * Mathf.Min(1f, 0.6f + t * 3f), 6, 1f, 1f / Mathf.Max(1f, len), pivot);
            };
            // rows down the cheeks and chin
            float[] rowY = { 172f, 186f, 198f, 210f, 220f };
            for (int row = 0; row < rowY.Length; row++)
            {
                float y = rowY[row];
                float halfW = Mathf.Max(20f, head.HalfWidth(y) - 6f);
                int count = 7 + row;
                for (int i = 0; i < count; i++)
                {
                    float xo = Mathf.Lerp(-halfW, halfW, (i + R(0.2f, 0.8f)) / count);
                    if (row < 2 && Mathf.Abs(xo) < 24f) continue; // leave the mouth clear
                    Vector3 root = head.FrontPoint(AsaHead.CXH + xo, y, -2f);
                    Vector3 dir = new Vector3(xo * 0.006f + R(-0.12f, 0.12f), 1f, 0.12f).normalized;
                    lockTube(root, dir, R(34f, 52f) + row * 6f, R(7.5f, 10.5f));
                }
            }
            // moustache: two sweeps out and down from under the nose
            for (int s = -1; s <= 1; s += 2)
                for (int i = 0; i < 3; i++)
                {
                    Vector3 root = head.FrontPoint(AsaHead.CXH + s * (4f + i * 7f), 174f + i * 1.5f, -1f);
                    lockTube(root, new Vector3(s * 0.75f, 0.62f, 0.1f).normalized, R(24f, 32f), R(5.5f, 7.5f));
                }
            return AsaRig.ListMesh("Beard", vs, ns, uv, tris);
        }
    }
}

using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using GodsRhythm.Game;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace GodsRhythm.EditorTools
{
    /// <summary>
    /// Stylised enemies built from their concept sheets with the same recipe as the stylised hero and villagers
    /// (AsaRealisticTrial / StylisedCharacter / StylisedVillagers): the front picture's silhouette is inflated into
    /// rounded two-sided shells (the back face painted from the back picture, warped row by row onto the same
    /// outline), the projected colour is repainted into soft painted tones (baked light flattened, photo grain
    /// wiped by a Kuwahara pass, an edge-aware blur that keeps design lines crisp) and everything is lit and outlined
    /// by the game's own GodsRhythm/Toon shader. Glowing details on the sheet (coral bulbs, molten cracks, gold
    /// swirls, the lantern glass) become a thin additive HelixGlow skin over just those spots, and the eyes the
    /// runtime flares are small soft cross-quad glints.
    ///
    /// The enemies are animated as whole bodies plus a few named parts, so each is cut into exactly the parts its
    /// script drives: the Silent Husk "Torso" + two "Glint" eyes (SilentHusk flares renderers named "Glint"; the
    /// shield is still added by Enemies.cs), the Mute Wisp "Head", "WingL" / "WingR" (beaten by the legacy wing
    /// clip) and "Tail" (MuteWisp sways body.Find("Tail")), the Grey Warden "Torso" + eight "Plate ..." armour
    /// plates (GreyWarden.armorPlates, unit-sized meshes scaled by their transform as its 0.9 box collider expects)
    /// + two "Glint" eyes, and the Hush Sentry "Robe", a swinging "Lantern" (HushSentry.lantern, pivoted at its belt
    /// ring, with its light) and two eye glows (HushSentry.eyeGlows). Components, colliders and fields are set
    /// exactly as the cartoon builders did.
    ///
    /// Each enemy has a switch below; if its build throws, the original sculpted build runs instead. A kit
    /// (meshes, textures, materials) is built once per editor session and shared by every instance. Materials carry
    /// "Tint" in their names so the scene builder's lighting pass keeps the hand-set look. Assets go under
    /// Assets/GodsRhythm/Trials/Enemy*.
    /// </summary>
    public static partial class PrototypeSceneBuilder
    {
        // ------------------------------------------------------------------ switches (false = the sculpted V2 enemy)
        private static readonly bool UseStylisedHusk = true;
        private static readonly bool UseStylisedWisp = true;
        private static readonly bool UseStylisedWarden = true;
        private static readonly bool UseStylisedSentry = true;

        private const string SeRoot = "Assets/GodsRhythm/Trials";

        // ================================================================== picture views

        /// <summary>One figure cut out of a concept sheet: top-down pixels (cropped, optionally mirrored) and a foreground mask.</summary>
        private sealed class SeView
        {
            public int W, H;
            public Color32[] px;
            public bool[] mask, safe;
            public int top, bottom, left, right;

            public bool Fg(int x, int y) { return x >= 0 && y >= 0 && x < W && y < H && mask[y * W + x]; }

            /// <summary>Bilinear colour (0..255) over the safe (eroded) foreground only. False when nothing usable is there.</summary>
            public bool Sample(float xf, float yf, out float r, out float g, out float b)
            {
                r = g = b = 0f;
                if (xf < 0f || yf < 0f) return false;
                int x = (int)xf, y = (int)yf;
                if (x >= W - 1 || y >= H - 1) return false;
                float tx = xf - x, ty = yf - y, sw = 0f;
                for (int k = 0; k < 4; k++)
                {
                    int xx = x + (k & 1), yy = y + (k >> 1);
                    int i = yy * W + xx;
                    if (!safe[i]) continue;
                    float w = ((k & 1) == 0 ? 1f - tx : tx) * ((k >> 1) == 0 ? 1f - ty : ty) + 1e-4f;
                    Color32 c = px[i];
                    r += c.r * w; g += c.g * w; b += c.b * w; sw += w;
                }
                if (sw <= 0f || !safe[y * W + x] && sw < 0.25f) return false;
                r /= sw; g /= sw; b /= sw;
                return true;
            }

            public bool RowExtent(int y, out float l, out float r)
            {
                l = r = 0f;
                if (y < 0 || y >= H) return false;
                int first = -1, last = -1;
                for (int x = 0; x < W; x++)
                    if (mask[y * W + x]) { if (first < 0) first = x; last = x; }
                if (first < 0) return false;
                l = first; r = last;
                return true;
            }
        }

        private static SeView SeLoad(string file, RectInt crop, bool flip, int maxY, RectInt[] protect, Func<int, int, Color32, bool> extraBg = null)
        {
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            try
            {
                if (!tex.LoadImage(File.ReadAllBytes(file), false)) throw new IOException("could not decode " + file);
                int iw = tex.width, ih = tex.height;
                var src = tex.GetPixels32();
                int x0 = Mathf.Clamp(crop.x, 0, iw - 1), y0 = Mathf.Clamp(crop.y, 0, ih - 1);
                int w = crop.width > 0 ? Mathf.Min(crop.width, iw - x0) : iw - x0;
                int h = crop.height > 0 ? Mathf.Min(crop.height, ih - y0) : ih - y0;
                var v = new SeView { W = w, H = h, px = new Color32[w * h] };
                for (int y = 0; y < h; y++)
                {
                    int sr = (ih - 1 - (y0 + y)) * iw; // texture rows are bottom-up
                    for (int x = 0; x < w; x++) v.px[y * w + x] = src[sr + x0 + (flip ? w - 1 - x : x)];
                }
                SeMask(v, maxY, protect, extraBg);
                return v;
            }
            finally { UnityEngine.Object.DestroyImmediate(tex); }
        }

        private static bool[] SeMorph(bool[] a, int w, int h, bool erode)
        {
            var b = new bool[w * h];
            Parallel.For(1, h - 1, y =>
            {
                for (int x = 1; x < w - 1; x++)
                {
                    int i = y * w + x;
                    b[i] = erode ? (a[i] && a[i - 1] && a[i + 1] && a[i - w] && a[i + w])
                                 : (a[i] || a[i - 1] || a[i + 1] || a[i - w] || a[i + w]);
                }
            });
            return b;
        }

        /// <summary>
        /// White-sheet key: near-white, colourless pixels flooded in from the border are backdrop; big enclosed
        /// backdrop pockets (between the legs, inside a staff's crook) are backdrop too unless they touch a protected
        /// rectangle (pure-white eye highlights); rows below maxY (ground shadows) are dropped; specks are opened away.
        /// </summary>
        private static void SeMask(SeView v, int maxY, RectInt[] protect, Func<int, int, Color32, bool> extraBg = null)
        {
            int w = v.W, h = v.H, n = w * h;
            var cand = new bool[n];
            for (int i = 0; i < n; i++)
            {
                Color32 c = v.px[i];
                int mn = Math.Min(c.r, Math.Min(c.g, c.b)), mx = Math.Max(c.r, Math.Max(c.g, c.b));
                cand[i] = (mn > 222 && mx - mn < 22) || i / w > maxY || (extraBg != null && extraBg(i % w, i / w, c));
            }
            var bg = new bool[n];
            var st = new Stack<int>(1 << 16);
            for (int x = 0; x < w; x++) { st.Push(x); st.Push((h - 1) * w + x); }
            for (int y = 0; y < h; y++) { st.Push(y * w); st.Push(y * w + w - 1); }
            while (st.Count > 0)
            {
                int i = st.Pop();
                if (bg[i] || !cand[i]) continue;
                bg[i] = true;
                int x = i % w, y = i / w;
                if (x > 0) st.Push(i - 1);
                if (x < w - 1) st.Push(i + 1);
                if (y > 0) st.Push(i - w);
                if (y < h - 1) st.Push(i + w);
            }
            int holeMin = Mathf.Max(600, n / 1000);
            var lab = new int[n];
            var list = new List<int>(4096);
            int cur = 0;
            for (int s = 0; s < n; s++)
            {
                if (!cand[s] || bg[s] || lab[s] != 0) continue;
                cur++; list.Clear(); st.Push(s); lab[s] = cur;
                bool prot = false;
                while (st.Count > 0)
                {
                    int i = st.Pop(); list.Add(i);
                    int x = i % w, y = i / w;
                    if (protect != null && !prot)
                        foreach (var r in protect) if (x >= r.x && x < r.x + r.width && y >= r.y && y < r.y + r.height) { prot = true; break; }
                    if (x > 0 && cand[i - 1] && !bg[i - 1] && lab[i - 1] == 0) { lab[i - 1] = cur; st.Push(i - 1); }
                    if (x < w - 1 && cand[i + 1] && !bg[i + 1] && lab[i + 1] == 0) { lab[i + 1] = cur; st.Push(i + 1); }
                    if (y > 0 && cand[i - w] && !bg[i - w] && lab[i - w] == 0) { lab[i - w] = cur; st.Push(i - w); }
                    if (y < h - 1 && cand[i + w] && !bg[i + w] && lab[i + w] == 0) { lab[i + w] = cur; st.Push(i + w); }
                }
                if (list.Count >= holeMin && !prot) for (int k = 0; k < list.Count; k++) bg[list[k]] = true;
            }
            var m = new bool[n];
            for (int i = 0; i < n; i++) m[i] = !bg[i] && i / w <= maxY;
            var o = SeMorph(SeMorph(m, w, h, true), w, h, false);
            // drop specks (stray bloom, dust)
            Array.Clear(lab, 0, n);
            int minBlob = Mathf.Max(150, n / 4000);
            cur = 0;
            for (int s = 0; s < n; s++)
            {
                if (!o[s] || lab[s] != 0) continue;
                cur++; list.Clear(); st.Push(s); lab[s] = cur;
                while (st.Count > 0)
                {
                    int i = st.Pop(); list.Add(i);
                    int x = i % w, y = i / w;
                    if (x > 0 && o[i - 1] && lab[i - 1] == 0) { lab[i - 1] = cur; st.Push(i - 1); }
                    if (x < w - 1 && o[i + 1] && lab[i + 1] == 0) { lab[i + 1] = cur; st.Push(i + 1); }
                    if (y > 0 && o[i - w] && lab[i - w] == 0) { lab[i - w] = cur; st.Push(i - w); }
                    if (y < h - 1 && o[i + w] && lab[i + w] == 0) { lab[i + w] = cur; st.Push(i + w); }
                }
                if (list.Count < minBlob) for (int k = 0; k < list.Count; k++) o[list[k]] = false;
            }
            int x0 = w, x1 = 0, y0 = h, y1 = 0;
            for (int i = 0; i < n; i++)
            {
                if (!o[i]) continue;
                int x = i % w, y = i / w;
                if (x < x0) x0 = x; if (x > x1) x1 = x; if (y < y0) y0 = y; if (y > y1) y1 = y;
            }
            v.mask = o;
            v.safe = SeMorph(SeMorph(SeMorph(o, w, h, true), w, h, true), w, h, true);
            v.left = x0; v.right = x1; v.top = y0; v.bottom = y1;
        }

        // ================================================================== specs

        /// <summary>One named part of an enemy, cut out of the front picture.</summary>
        private sealed class SePart
        {
            public string name;
            public Func<float, float, bool> region;   // front-picture pixels; null = everything not yet taken
            public int mode;                          // 0 = own shell (takes its pixels), 1 = armour plate on the main surface, 2 = detached shell hanging in front of it
            public float depthRatio = 0.8f, minHalf = 4f, maxHalf = 150f;
            public float lift = 12f, inner = 24f, gap = 3f; // plates (proud of / sunk into the body) and detached parts (clearance)
            public bool hasPivot; public Vector2 pivot;      // front pixels; the part's transform sits here
            public bool shadow, glow = true, backFromFront, unit;
            public string glowName = "Glow";
            public bool lead;                         // an empty first submesh with the kit's plain "lead" material (what runtime shards copy)
            public bool tops;                         // record the part's top points (pipe mouths)
            public Func<float, float, float> zc;      // own mid-plane offset (mode 0 parts); null = the spec's
            public float thin;                        // > 0: only pixels of structures thinner than 2 x thin (coral branches), so cuts fall at their narrow roots
        }

        private sealed class SeSpec
        {
            public string key, label;
            public string front, back;
            public RectInt frontCrop, backCrop;
            public bool flipFront, flipBack = true;
            public int maxY = 100000;
            public RectInt[] protect;
            public float cx, sole, s;                 // centre column, the row model y = 0 sits on, metres per pixel
            public Vector3 offset;
            public Func<float, float, float> zc;      // forward offset (pixels) of the figure's mid-plane at a front pixel
            public Func<float, float, float> shear;   // pixels added to x before placing (straightens a leaning pose)
            public Func<float, float, float> depthMul;
            public Func<float, float, float, float> glow; // picture colour (0..1) -> glow weight
            public Color glowTint = Color.white;
            public float glowIntensity = 1f;
            public SePart[] parts;
            public int tris = 30000, atlasW = 2048, atlasH = 1024;
            public float delight = 0.4f, saturation = 1.05f, brightness = 1.12f;
            public Color shade = new Color(0.80f, 0.79f, 0.90f);
            public Color underColor = new Color(0.55f, 0.52f, 0.52f);
            public Vector2[] eyes;
            public RectInt[] eyeSearch;
            public float eyeSize = 0.04f, eyeLift = 3f, eyeIntensity = 1f;
            public Vector3 eyeScale = Vector3.one;
            public Color eyeColor = Color.white;
            public float smoothRad = 9f, edgeRad = 9f;
            public Func<int, int, Color32, bool> bgKey; // extra backdrop pixels (painted fog), keyed out with the white
            public Vector2[] points;                   // anchor pixels placed on the front surface (lights)
            public Func<float, float, bool> drop;      // front pixels removed from the figure (a painted prop rebuilt in 3D)
            public float warpPct = 0f, warpSmooth = 8f; // back warp: row extents at these percentiles (0 = outermost) and smoothing (rows)
            public Color leadColor = new Color(0.62f, 0.62f, 0.66f);
            public Func<float, float, bool> backFront; // front pixels whose back is painted from the front picture (props the back picture lacks)
        }

        private sealed class SePartOut
        {
            public string name, glowName;
            public Mesh mesh, glowMesh;
            public Vector3 pos, scale = Vector3.one;
            public bool shadow, plate, under, lead;
        }

        private sealed class SeKit
        {
            public string label;
            public readonly List<SePartOut> parts = new List<SePartOut>();
            public Material body, under, glow, glint, lead;
            public Vector3[] points = new Vector3[0];
            public readonly Dictionary<string, List<Vector3>> tops = new Dictionary<string, List<Vector3>>();
            public Mesh glintMesh;
            public Vector3[] eyes = new Vector3[0];
            public Vector3 eyeScale = Vector3.one;
            public readonly Dictionary<string, Vector3> centre = new Dictionary<string, Vector3>();
            public int tris;

            public bool Alive()
            {
                if (body == null || glow == null) return false;
                foreach (var p in parts) if (p.mesh == null || (p.under && under == null) || (p.lead && lead == null)) return false;
                if (eyes.Length > 0 && (glintMesh == null || glint == null)) return false;
                return true;
            }
        }

        private static float SeS(float a, float b, float x) { return AsaImg.Smooth(a, b, x); }

        private static Func<float, float, bool> SeEll(float cx, float cy, float rx, float ry)
        {
            return (x, y) => { float a = (x - cx) / rx, b = (y - cy) / ry; return a * a + b * b <= 1f; };
        }

        private static Vector3 SeModel(SeSpec sp, float x, float y, float z)
        {
            float xs = x + (sp.shear != null ? sp.shear(x, y) : 0f);
            return new Vector3(-(xs - sp.cx) * sp.s, (sp.sole - y) * sp.s, z * sp.s) + sp.offset;
        }

        // ================================================================== the four enemies

        /// <summary>
        /// Silent Husk (silent_husk_front_back: front on the left, back on the right). Hunched as in the profile
        /// sheets: the head and shoulders lean forward of the hips (a smooth lean by row, so no part of the shell is
        /// sheared sideways), the head is straightened part of the way over the feet, and the coral antlers (the thin
        /// branches above the shoulders) are their own shell, set back behind the head.
        /// </summary>
        private static SeSpec SeHuskSpec()
        {
            Func<float, float> hc = y => Mathf.Lerp(300f, 500f, SeS(560f, 200f, y));          // head / spine column per row
            Func<float, float> zBody = y => 250f * SeS(620f, 250f, y) + 40f * SeS(300f, 180f, y);
            return new SeSpec
            {
                key = "husk", label = "Husk",
                front = "silent_husk_front_back.png", back = "silent_husk_front_back.png",
                frontCrop = new RectInt(0, 0, 800, 1024), backCrop = new RectInt(800, 0, 736, 1024),
                maxY = 996, cx = 330f, sole = 990f, s = 1.72f / 978f,
                shear = (x, y) => -110f * SeS(560f, 200f, y),
                zc = (x, y) => zBody(y),
                depthMul = (x, y) => 1f + 0.25f * SeS(150f, 110f, Mathf.Abs(x - hc(y))) * SeS(320f, 260f, y),
                glow = (r, g, b) => SeS(0.80f, 0.93f, 0.3f * r + 0.59f * g + 0.11f * b) * SeS(-0.02f, 0.06f, r - b),
                glowTint = new Color(1f, 0.86f, 0.68f), glowIntensity = 0.6f,
                parts = new[]
                {
                    new SePart { name = "Coral", region = (x, y) => y < 330f && Mathf.Abs(x - hc(y)) > 120f, thin = 14f, depthRatio = 0.6f, maxHalf = 26f, minHalf = 3f,
                                 zc = (x, y) => zBody(y) * 0.45f - 10f, glowName = "SongGlow" },
                    new SePart { name = "Torso", shadow = true, depthRatio = 0.85f, maxHalf = 150f, minHalf = 5f, glowName = "SongGlow" },
                },
                tris = 27500, atlasW = 2048, atlasH = 1024,
                eyes = new[] { new Vector2(446f, 180f), new Vector2(554f, 200f) },
                eyeSize = 0.045f, eyeColor = new Color(1f, 0.95f, 0.8f), eyeIntensity = 0.9f,
            };
        }

        /// <summary>
        /// The hooded elder (shield) husk: silent_husk_elder_front, mirrored so its staff is in its right hand and
        /// the left arm is free behind the shield; there is no elder back view, so the plain husk's back is warped on.
        /// The coral crown is its own shell.
        /// </summary>
        private static SeSpec SeHuskElderSpec()
        {
            Func<float, float> hc = y => Mathf.Lerp(690f, 522f, SeS(800f, 400f, y));
            Func<float, float> zBody = y => 170f * SeS(850f, 420f, y) + 30f * SeS(450f, 300f, y);
            return new SeSpec
            {
                key = "huskElder", label = "HuskElder",
                front = "silent_husk_elder_front.png", back = "silent_husk_front_back.png",
                frontCrop = new RectInt(0, 0, 0, 0), backCrop = new RectInt(800, 0, 736, 1024), flipFront = true,
                maxY = 1266, cx = 690f, sole = 1262f, s = 1.9f / 1246f,
                protect = new[] { new RectInt(555, 295, 56, 50), new RectInt(432, 315, 56, 50) },
                shear = (x, y) => 100f * SeS(800f, 400f, y),
                zc = (x, y) => zBody(y),
                backFront = (x, y) => x < 375f || y < 175f || (y < 470f && Mathf.Abs(x - hc(y)) > 200f),
                depthMul = (x, y) => 1f + 0.2f * SeS(170f, 120f, Mathf.Abs(x - hc(y))) * SeS(480f, 400f, y),
                glow = (r, g, b) => SeS(0.80f, 0.93f, 0.3f * r + 0.59f * g + 0.11f * b) * SeS(-0.02f, 0.06f, r - b),
                glowTint = new Color(1f, 0.86f, 0.68f), glowIntensity = 0.6f,
                parts = new[]
                {
                    new SePart { name = "Coral", region = (x, y) => x >= 375f && (y < 175f || (y < 470f && Mathf.Abs(x - hc(y)) > 100f)), thin = 24f,
                                 depthRatio = 0.6f, maxHalf = 30f, minHalf = 3f, zc = (x, y) => zBody(y) * 0.45f - 10f, glowName = "SongGlow" },
                    new SePart { name = "Torso", shadow = true, depthRatio = 0.85f, maxHalf = 170f, minHalf = 5f, glowName = "SongGlow" },
                },
                tris = 27500, atlasW = 2048, atlasH = 1024,
                eyes = new[] { new Vector2(583f, 320f), new Vector2(460f, 340f) },
                eyeSize = 0.05f, eyeColor = new Color(1f, 0.95f, 0.8f), eyeIntensity = 0.9f,
            };
        }

        /// <summary>
        /// Mute Wisp (mute_wisp_front_back): the round head-body ball, two wings cut off at the ball and swept back,
        /// and the tail fan with its four ribbons streaming back and down (one part, swayed by the runtime).
        /// </summary>
        private static SeSpec SeWispSpec()
        {
            Func<float, float, bool> inHead = (x, y) =>
            {
                float a = (x - 400f) / 138f, b = (y - 298f) / 162f;
                return a * a + b * b <= 1f || (y > 12f && y < 150f && Mathf.Abs(x - 400f) < 105f);
            };
            return new SeSpec
            {
                key = "wisp", label = "Wisp",
                front = "mute_wisp_front_back.png", back = "mute_wisp_front_back.png",
                frontCrop = new RectInt(0, 0, 780, 1024), backCrop = new RectInt(780, 0, 756, 1024),
                cx = 400f, sole = 300f, s = 0.0016f, offset = new Vector3(0f, 0.05f, 0f),
                zc = (x, y) => -0.4f * Mathf.Max(0f, Mathf.Abs(x - 400f) - 110f) * SeS(445f, 400f, y) - 0.5f * Mathf.Max(0f, y - 440f),
                glow = (r, g, b) => SeS(0.70f, 0.85f, 0.3f * r + 0.59f * g + 0.11f * b) * SeS(0.10f, 0.22f, r - b) * SeS(0.75f, 0.88f, r),
                glowTint = new Color(1f, 0.82f, 0.5f), glowIntensity = 0.9f,
                parts = new[]
                {
                    new SePart { name = "Head", region = inHead, shadow = true, depthRatio = 1f, maxHalf = 190f, minHalf = 6f, glowName = "Swirls" },
                    new SePart { name = "WingL", region = (x, y) => x > 400f && y < 430f, depthRatio = 0.3f, maxHalf = 28f, minHalf = 3f,
                                 hasPivot = true, pivot = new Vector2(515f, 270f), glowName = "WingGlow" },
                    new SePart { name = "WingR", region = (x, y) => x <= 400f && y < 430f, depthRatio = 0.3f, maxHalf = 28f, minHalf = 3f,
                                 hasPivot = true, pivot = new Vector2(285f, 270f), glowName = "WingGlow" },
                    new SePart { name = "Tail", depthRatio = 0.4f, maxHalf = 30f, minHalf = 3f, hasPivot = true, pivot = new Vector2(400f, 440f), glowName = "TailGlow" },
                },
                tris = 28000, atlasW = 2048, atlasH = 1024,
            };
        }

        /// <summary>
        /// The Grey Warden (grey_warden_front_back): one rock-and-armour shell (maul included), eight armour plates
        /// laid proud of it that fly off in phase 2 (the body under them is drawn darker), molten cracks and runes
        /// as glow, and the helm's glowing eyes as glints.
        /// </summary>
        private static SeSpec SeWardenSpec()
        {
            Func<string, Func<float, float, bool>, SePart> plate = (n, r) => new SePart
            {
                name = "Plate " + n, region = r, mode = 1, unit = true, lift = 12f, inner = 26f, glowName = "Glow",
            };
            return new SeSpec
            {
                key = "warden", label = "Warden",
                front = "grey_warden_front_back.png", back = "grey_warden_front_back.png",
                frontCrop = new RectInt(0, 0, 780, 1024), backCrop = new RectInt(780, 0, 756, 1024),
                maxY = 975, cx = 445f, sole = 972f, s = 4.1f / 962f,
                zc = (x, y) => 25f * SeS(520f, 160f, y) + 70f * SeS(250f, 225f, x) + 30f * SeS(615f, 640f, x) * SeS(300f, 340f, y) * SeS(680f, 640f, y),
                depthMul = (x, y) => 1f + 0.15f * SeS(110f, 80f, Mathf.Abs(x - 445f)) * SeS(210f, 170f, y),
                glow = (r, g, b) => SeS(0.78f, 0.92f, r) * SeS(0.35f, 0.55f, r - b) * SeS(0.35f, 0.5f, 0.3f * r + 0.59f * g + 0.11f * b),
                glowTint = new Color(1f, 0.9f, 0.8f), glowIntensity = 1.1f,
                parts = new[]
                {
                    new SePart { name = "Torso", shadow = true, depthRatio = 0.78f, maxHalf = 190f, minHalf = 8f, glowName = "Embers" },
                    plate("PauldronR", SeEll(292f, 210f, 60f, 92f)),
                    plate("PauldronL", SeEll(620f, 215f, 88f, 92f)),
                    plate("Chest", SeEll(452f, 282f, 108f, 96f)),
                    plate("Belt", SeEll(452f, 414f, 128f, 30f)),
                    plate("Tabard", SeEll(440f, 552f, 46f, 125f)),
                    plate("BracerL", SeEll(684f, 398f, 64f, 78f)),
                    plate("GreaveR", SeEll(322f, 735f, 70f, 100f)),
                    plate("GreaveL", SeEll(568f, 735f, 80f, 100f)),
                },
                tris = 50000, atlasW = 2048, atlasH = 1024,
                eyes = new[] { new Vector2(428f, 170f), new Vector2(472f, 170f) },
                eyeSearch = new[] { new RectInt(395, 140, 55, 65), new RectInt(450, 140, 55, 65) },
                eyeSize = 0.09f, eyeColor = new Color(0.5f, 0.45f, 0.4f), eyeIntensity = 1f,
                underColor = new Color(0.5f, 0.46f, 0.47f),
            };
        }

        /// <summary>
        /// The Hush Sentry (hush_sentry_front / _back): the hooded robe with its sleeves, clawed hands and ragged
        /// trailing hem in one shell (the hem streams back), the lantern as its own little shell hanging in front of
        /// the hip from its belt ring, and two almond eye glows in the void of the hood.
        /// </summary>
        private static SeSpec SeSentrySpec()
        {
            return new SeSpec
            {
                key = "sentry", label = "Sentry",
                front = "hush_sentry_front.png", back = "hush_sentry_back.png",
                frontCrop = new RectInt(0, 0, 0, 0), backCrop = new RectInt(0, 0, 0, 0),
                maxY = 1446, cx = 512f, sole = 1440f, s = 1.72f / 1282f,
                backFront = SeEll(398f, 755f, 78f, 150f), // the back sheet hangs its lantern on the other hip: paint robe there
                protect = new[] { new RectInt(452, 135, 50, 45), new RectInt(514, 135, 50, 45) },
                zc = (x, y) => 15f * SeS(320f, 200f, y) + 70f * SeS(300f, 340f, Mathf.Abs(x - 512f)) * SeS(480f, 540f, y) * SeS(900f, 840f, y)
                               - 0.25f * Mathf.Max(0f, y - 1050f),
                glow = (r, g, b) => SeS(0.62f, 0.82f, 0.3f * r + 0.59f * g + 0.11f * b) * SeS(0.08f, 0.2f, r - b),
                glowTint = new Color(1f, 0.8f, 0.55f), glowIntensity = 1.2f,
                parts = new[]
                {
                    new SePart { name = "Robe", shadow = true, depthRatio = 0.8f, maxHalf = 170f, minHalf = 5f, glow = false },
                    new SePart { name = "Lantern", region = SeEll(592f, 690f, 44f, 118f), mode = 2, depthRatio = 0.9f, maxHalf = 45f, minHalf = 4f,
                                 hasPivot = true, pivot = new Vector2(585f, 578f), backFromFront = true, glowName = "Lantern Glass" },
                },
                tris = 60000, atlasW = 2048, atlasH = 2048,
                eyes = new[] { new Vector2(476f, 158f), new Vector2(538f, 158f) },
                eyeSize = 0.034f, eyeScale = new Vector3(1f, 0.5f, 1f), eyeColor = new Color(0.93f, 0.95f, 1f), eyeIntensity = 1.1f, eyeLift = 2f,
                shade = new Color(0.74f, 0.70f, 0.88f),
            };
        }

        // ================================================================== hooks (called from Creatures.cs / Fortress.cs)

        private static readonly Dictionary<string, SeKit> SeKits = new Dictionary<string, SeKit>();
        private static readonly HashSet<string> SeFailed = new HashSet<string>();

        private static SeKit SeGetKit(string key, Func<SeSpec> spec)
        {
            if (SeKits.TryGetValue(key, out var k) && k != null && k.Alive()) return k;
            if (SeFailed.Contains(key)) return null; // failed once this session: keep using the sculpted enemy
            try
            {
                k = SeBuildKit(spec());
                SeKits[key] = k;
                return k;
            }
            catch (Exception e)
            {
                Debug.LogError("[God's Rhythm] Stylised enemy \"" + key + "\" FAILED at step \"" + _seStep + "\"; using the sculpted model instead: " + e);
                SeFailed.Add(key);
                return null;
            }
            finally { EditorUtility.ClearProgressBar(); }
        }

        /// <summary>Silent Husk visual under its Body (CreatureHuskVisual's contract). False = build the sculpted husk.</summary>
        private static bool SeHuskVisual(Transform body, bool elder)
        {
            if (!UseStylisedHusk || body == null) return false;
            var kit = elder ? SeGetKit("huskElder", SeHuskElderSpec) : SeGetKit("husk", SeHuskSpec);
            if (kit == null) return false;
            var made = new List<GameObject>();
            try
            {
                SeSpawn(kit, body, made, new[] { "Glint", "Glint" }, out _);
                return true;
            }
            catch (Exception e)
            {
                Debug.LogError("[God's Rhythm] Stylised husk: placing it failed; using the sculpted husk: " + e);
                SeUndo(made);
                return false;
            }
        }

        /// <summary>A whole Mute Wisp (BuildWispV2's contract) on an existing root and Body. False = build the sculpted wisp.</summary>
        private static bool SeWisp(Mats m, GameObject go, Transform body, string name)
        {
            if (!UseStylisedWisp || go == null || body == null) return false;
            var kit = SeGetKit("wisp", SeWispSpec);
            if (kit == null) return false;
            var made = new List<GameObject>();
            Animation anim = null;
            try
            {
                var map = SeSpawn(kit, body, made, null, out _);
                int h = Mathf.Abs(name.GetHashCode() % 1000);
                CreatureAddWingFlap(body, map["WingL"], map["WingR"], 0.36f + (h % 7) * 0.015f, "WispStylFlap_" + h + "_" + (_meshCount++));
                anim = body.GetComponent<Animation>();
                var wisp = go.AddComponent<MuteWisp>();
                wisp.body = body;
                wisp.bodyRenderers = body.GetComponentsInChildren<Renderer>();
                wisp.orbMaterial = m.OrbCore;
                wisp.orbHaloMaterial = m.OrbHalo;
                go.AddComponent<LockOnTarget>().markerHeight = 0.85f;
                return true;
            }
            catch (Exception e)
            {
                Debug.LogError("[God's Rhythm] Stylised wisp: placing it failed; using the sculpted wisp: " + e);
                SeUndo(made);
                if (anim == null) anim = body.GetComponent<Animation>();
                if (anim != null) UnityEngine.Object.DestroyImmediate(anim);
                var w = go.GetComponent<MuteWisp>(); if (w != null) UnityEngine.Object.DestroyImmediate(w);
                var l = go.GetComponent<LockOnTarget>(); if (l != null) UnityEngine.Object.DestroyImmediate(l);
                return false;
            }
        }

        /// <summary>The whole Grey Warden (BuildWardenV2's contract) on an existing root and Body. False = build the sculpted Warden.</summary>
        private static bool SeWarden(Mats m, GameObject go, Transform body)
        {
            if (!UseStylisedWarden || go == null || body == null) return false;
            var kit = SeGetKit("warden", SeWardenSpec);
            if (kit == null) return false;
            var made = new List<GameObject>();
            try
            {
                SeSpawn(kit, body, made, new[] { "Glint", "Glint" }, out var plates);
                if (plates.Count == 0) throw new InvalidOperationException("no armour plates came out");
                var wd = go.AddComponent<GreyWarden>();
                wd.body = body;
                wd.bodyRenderers = body.GetComponentsInChildren<Renderer>();
                wd.armorPlates = plates.ToArray();
                wd.shockMaterial = m.Shock;
                go.AddComponent<LockOnTarget>().markerHeight = 4.3f;
                return true;
            }
            catch (Exception e)
            {
                Debug.LogError("[God's Rhythm] Stylised Warden: placing it failed; using the sculpted Warden: " + e);
                SeUndo(made);
                var w = go.GetComponent<GreyWarden>(); if (w != null) UnityEngine.Object.DestroyImmediate(w);
                var l = go.GetComponent<LockOnTarget>(); if (l != null) UnityEngine.Object.DestroyImmediate(l);
                return false;
            }
        }

        /// <summary>
        /// The whole Hush Sentry visual and component (FortressSentry's contract after its Body exists: robe, lantern
        /// with its light, smoke anchor, eye glows, eye light, icon anchor, HushSentry fields). False = the sculpted sentry.
        /// </summary>
        private static bool SeSentry(GameObject go, Transform body, Material smoke, Vector3[] patrol, bool pingPong, float sight, float halfAngle)
        {
            if (!UseStylisedSentry || go == null || body == null) return false;
            var kit = SeGetKit("sentry", SeSentrySpec);
            if (kit == null) return false;
            var made = new List<GameObject>();
            try
            {
                var map = SeSpawn(kit, body, made, new[] { "EyeL", "EyeR" }, out _);
                var lantern = map["Lantern"];
                var llGo = new GameObject("Lantern Light");
                llGo.transform.SetParent(lantern, false);
                llGo.transform.localPosition = kit.centre.TryGetValue("Lantern", out var lc) ? lc - lantern.localPosition : new Vector3(0f, -0.15f, 0.03f);
                var lanternLight = llGo.AddComponent<Light>();
                lanternLight.type = LightType.Point;
                lanternLight.color = new Color(1f, 0.72f, 0.4f);
                lanternLight.intensity = 1.3f;
                lanternLight.range = 3.2f;
                lanternLight.shadows = LightShadows.None;

                var smokeAnchor = new GameObject("Smoke Anchor").transform;
                made.Add(smokeAnchor.gameObject);
                smokeAnchor.SetParent(body, false);
                smokeAnchor.localPosition = new Vector3(0f, 0.18f, -0.05f);

                var eyes = new List<Renderer>();
                Vector3 eyeMid = Vector3.zero;
                foreach (var n in new[] { "EyeL", "EyeR" })
                {
                    var t = body.Find(n);
                    if (t == null) continue;
                    eyes.Add(t.GetComponent<Renderer>());
                    eyeMid += t.localPosition * 0.5f;
                }
                if (eyes.Count == 0) eyeMid = new Vector3(0f, 1.72f, 0.22f);

                var eyeLightGo = new GameObject("Eye Light");
                made.Add(eyeLightGo);
                eyeLightGo.transform.SetParent(body, false);
                eyeLightGo.transform.localPosition = eyeMid + new Vector3(0f, 0f, 0.08f);
                eyeLightGo.transform.localRotation = Quaternion.Euler(20f, 0f, 0f);
                var eyeLight = eyeLightGo.AddComponent<Light>();
                eyeLight.type = LightType.Spot;
                eyeLight.range = sight * 1.1f;
                eyeLight.spotAngle = Mathf.Min(120f, halfAngle * 2f);
                eyeLight.innerSpotAngle = halfAngle;
                eyeLight.intensity = 2.5f;
                eyeLight.color = new Color(0.72f, 0.82f, 1f);
                eyeLight.shadows = LightShadows.None;

                var icon = new GameObject("Icon Anchor").transform;
                made.Add(icon.gameObject);
                icon.SetParent(go.transform, false);
                icon.localPosition = new Vector3(0f, 2.55f, 0f);

                var s = go.AddComponent<HushSentry>();
                s.patrol = patrol;
                s.pingPong = pingPong;
                s.sightRange = sight;
                s.sightHalfAngle = halfAngle;
                s.body = body;
                s.eyeLight = eyeLight;
                s.eyeGlows = eyes.ToArray();
                s.iconAnchor = icon;
                s.calmEye = new Color(0.93f, 0.95f, 1f);
                s.lantern = lantern;
                s.lanternLight = lanternLight;
                s.smokeMaterial = smoke;
                s.smokeAnchor = smokeAnchor;
                return true;
            }
            catch (Exception e)
            {
                Debug.LogError("[God's Rhythm] Stylised sentry: placing it failed; using the sculpted sentry: " + e);
                SeUndo(made);
                var hs = go.GetComponent<HushSentry>(); if (hs != null) UnityEngine.Object.DestroyImmediate(hs);
                return false;
            }
        }

        private static void SeUndo(List<GameObject> made)
        {
            for (int i = made.Count - 1; i >= 0; i--) if (made[i] != null) UnityEngine.Object.DestroyImmediate(made[i]);
            made.Clear();
        }

        /// <summary>Instantiates a kit's parts (and its eye glints, named eyeNames) under the body. Returns the parts by name.</summary>
        private static Dictionary<string, Transform> SeSpawn(SeKit kit, Transform body, List<GameObject> made, string[] eyeNames, out List<Transform> plates)
        {
            var map = new Dictionary<string, Transform>();
            plates = new List<Transform>();
            foreach (var p in kit.parts)
            {
                var mats = p.under ? new[] { kit.body, kit.under } : p.lead ? new[] { kit.lead, kit.body } : new[] { kit.body };
                var go = SeObj(p.name, body, p.pos, p.mesh, mats, p.shadow);
                made.Add(go);
                go.transform.localScale = p.scale;
                if (p.glowMesh != null) SeObj(p.glowName, go.transform, Vector3.zero, p.glowMesh, new[] { kit.glow }, false);
                map[p.name] = go.transform;
                if (p.plate) plates.Add(go.transform);
            }
            if (eyeNames != null && kit.glintMesh != null)
                for (int i = 0; i < kit.eyes.Length && i < eyeNames.Length; i++)
                {
                    var e = SeObj(eyeNames[i], body, kit.eyes[i], kit.glintMesh, new[] { kit.glint }, false);
                    e.transform.localScale = kit.eyeScale;
                    made.Add(e);
                }
            return map;
        }

        private static GameObject SeObj(string name, Transform parent, Vector3 pos, Mesh mesh, Material[] mats, bool shadow)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.isStatic = false;
            if (mesh != null)
            {
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterials = mats;
                mr.shadowCastingMode = shadow ? ShadowCastingMode.On : ShadowCastingMode.Off;
            }
            return go;
        }

        // ================================================================== building a kit

        private static string _seStep = "start";

        private static void SeStep(string title, string what, float p)
        {
            _seStep = what;
            EditorUtility.DisplayProgressBar(title, what, p);
        }

        /// <summary>Everything a kit needs that is pure computation (no Unity assets): part geometry, eye points, painted atlases.</summary>
        private sealed class SeGeoPart
        {
            public string name, glowName;
            public bool shadow, plate, under, lead;
            public Vector3 pos, scale = Vector3.one;
            public SeGeo geo;
        }

        private sealed class SeGeoResult
        {
            public readonly List<SeGeoPart> parts = new List<SeGeoPart>();
            public Vector3[] eyes = new Vector3[0], points = new Vector3[0];
            public readonly Dictionary<string, List<Vector3>> tops = new Dictionary<string, List<Vector3>>();
            public readonly Dictionary<string, Vector3> centre = new Dictionary<string, Vector3>();
            public Color32[] albedo, glow;
            public int AW, AH, GW, GH;
            public bool anyPlate;
            public readonly List<string> notes = new List<string>();
        }

        private static SeKit SeBuildKit(SeSpec sp)
        {
            var clock = System.Diagnostics.Stopwatch.StartNew();
            string title = "God's Rhythm: stylised " + sp.label;
            string dir = SeRoot + "/Enemy" + sp.label;

            SeStep(title, sp.label + ": load the pictures", 0.02f);
            string refDir = SeRefDir(sp.front, sp.back);
            var fv = SeLoad(Path.Combine(refDir, sp.front), sp.frontCrop, sp.flipFront, sp.maxY, sp.protect, sp.bgKey);
            SeView bv = sp.back != null ? SeLoad(Path.Combine(refDir, sp.back), sp.backCrop, sp.flipBack, sp.maxY, null, sp.bgKey) : null;
            SeStep(title, sp.label + ": shape, project and repaint", 0.1f);
            var res = SeMakeGeometry(sp, fv, bv);
            foreach (var n in res.notes) Debug.LogWarning("[God's Rhythm] Stylised " + sp.label + ": " + n);
            SePrepare(dir);

            // ---- meshes
            SeStep(title, sp.label + ": build the meshes", 0.6f);
            var kit = new SeKit { label = sp.label, eyeScale = sp.eyeScale, eyes = res.eyes, points = res.points };
            foreach (var kv in res.centre) kit.centre[kv.Key] = kv.Value;
            foreach (var kv in res.tops) kit.tops[kv.Key] = kv.Value;
            var meshes = new List<Mesh>();
            foreach (var gp in res.parts)
            {
                var po = new SePartOut { name = gp.name, glowName = gp.glowName, shadow = gp.shadow, plate = gp.plate, under = gp.under, lead = gp.lead, pos = gp.pos, scale = gp.scale };
                string mname = sp.label + gp.name.Replace(" ", "");
                po.mesh = SeMesh(mname, gp.geo.v, gp.geo.n, gp.geo.uv, false, gp.under ? new[] { gp.geo.t0, gp.geo.t1 } : gp.lead ? new[] { new List<int>(), gp.geo.t0 } : new[] { gp.geo.t0 });
                meshes.Add(po.mesh);
                if (gp.geo.gt.Count > 0)
                {
                    po.glowMesh = SeMesh(mname + "Glow", gp.geo.gv, gp.geo.gn, gp.geo.guv, true, gp.geo.gt);
                    meshes.Add(po.glowMesh);
                }
                kit.parts.Add(po);
            }
            if (kit.eyes.Length > 0)
            {
                kit.glintMesh = SeGlintMesh(sp.label + "Glint", sp.eyeSize);
                meshes.Add(kit.glintMesh);
            }

            // ---- write and import the textures
            SeStep(title, sp.label + ": import the textures", 0.7f);
            string pAlb = dir + "/Textures/" + sp.label + "_Albedo.png";
            string pGlow = dir + "/Textures/" + sp.label + "_Glow.png";
            string pDot = dir + "/Textures/" + sp.label + "_Glint.png";
            AsaImg.WritePng(pAlb, res.albedo, res.AW, res.AH);
            AsaImg.WritePng(pGlow, res.glow, res.GW, res.GH);
            AsaImg.WritePng(pDot, SeDotTexture(64), 64, 64);
            AssetDatabase.Refresh();
            var tAlb = AsaImg.Import(pAlb, false, false, false, TextureWrapMode.Clamp, TextureWrapMode.Clamp, 2048, true);
            var tGlow = AsaImg.Import(pGlow, false, false, false, TextureWrapMode.Clamp, TextureWrapMode.Clamp, 1024, false);
            var tDot = AsaImg.Import(pDot, false, false, false, TextureWrapMode.Clamp, TextureWrapMode.Clamp, 64, false);

            // ---- materials ("Tint" keeps the lighting pass away from them)
            SeStep(title, sp.label + ": create the materials", 0.85f);
            string md = dir + "/Materials";
            kit.body = SeToon(md, sp.label + "TintBody", Color.white, tAlb, sp.shade, true);
            if (res.anyPlate) kit.under = SeToon(md, sp.label + "TintUnder", sp.underColor, tAlb, sp.shade, true);
            foreach (var gp in res.parts) if (gp.lead && kit.lead == null) kit.lead = SeToon(md, sp.label + "TintLead", sp.leadColor, null, sp.shade, true);
            kit.glow = SeGlowMat(md, sp.label + "TintGlow", tGlow, sp.glowTint, sp.glowIntensity, 0.2f, 2f);
            if (kit.glintMesh != null) kit.glint = SeGlowMat(md, sp.label + "TintGlint", tDot, sp.eyeColor, sp.eyeIntensity, 0.1f, 0f);

            SeStep(title, sp.label + ": save", 0.95f);
            foreach (var mesh in meshes)
            {
                int t = 0;
                for (int i = 0; i < mesh.subMeshCount; i++) t += (int)(mesh.GetIndexCount(i) / 3);
                kit.tris += mesh == kit.glintMesh ? t * kit.eyes.Length : t;
                AssetDatabase.CreateAsset(mesh, dir + "/Meshes/" + mesh.name + ".asset");
            }
            AssetDatabase.SaveAssets();
            var sb = new System.Text.StringBuilder();
            foreach (var po in kit.parts)
                sb.Append(po.name).Append(' ').Append(po.mesh.GetIndexCount(0) / 3 + (po.mesh.subMeshCount > 1 ? po.mesh.GetIndexCount(1) / 3 : 0))
                  .Append(po.glowMesh != null ? "+" + po.glowMesh.GetIndexCount(0) / 3 + " glow" : "").Append("; ");
            Debug.Log(string.Format("[God's Rhythm] Stylised {0}: {1} triangles per instance ({2}eyes {3}), {4:0.0}s; front mask x{5}-{6} y{7}-{8}; toon shader {9}; assets in {10}",
                sp.label, kit.tris, sb, kit.eyes.Length, clock.Elapsed.TotalSeconds, fv.left, fv.right, fv.top, fv.bottom,
                kit.body.shader != null ? kit.body.shader.name : "none", dir));
            return kit;
        }

        /// <summary>The pure part of a kit: part masks, thickness fields, shell geometry, eye points and the painted atlases.</summary>
        private static SeGeoResult SeMakeGeometry(SeSpec sp, SeView fv, SeView bv)
        {
            var res = new SeGeoResult();
            if (fv.bottom - fv.top < 200 || fv.right - fv.left < 100)
                throw new InvalidOperationException(sp.label + ": the front picture's mask looks wrong (x" + fv.left + "-" + fv.right + " y" + fv.top + "-" + fv.bottom + ")");
            int W = fv.W, H = fv.H, N = W * H, P = sp.parts.Length;
            if (sp.drop != null)
                for (int i = 0; i < N; i++)
                    if (fv.mask[i] && sp.drop(i % W, i / W)) { fv.mask[i] = false; fv.safe[i] = false; }

            // ---- part ownership, then mid-plane offsets (a part may carry its own)
            var zcF = new float[N];
            var owner = new int[N];
            var plateOwner = new int[N];
            var thinSet = new bool[P][];
            for (int p = 0; p < P; p++)
            {
                int r = Mathf.RoundToInt(sp.parts[p].thin);
                if (r <= 0) continue;
                var open = fv.mask;
                for (int k = 0; k < r; k++) open = SeMorph(open, W, H, true);
                for (int k = 0; k < r + 2; k++) open = SeMorph(open, W, H, false);
                var th = new bool[N];
                for (int i = 0; i < N; i++) th[i] = fv.mask[i] && !open[i];
                thinSet[p] = th;
            }
            for (int i = 0; i < N; i++)
            {
                owner[i] = plateOwner[i] = -1;
                if (!fv.mask[i]) continue;
                int x = i % W, y = i / W;
                for (int p = 0; p < P; p++)
                {
                    var part = sp.parts[p];
                    if (part.mode == 0 && owner[i] < 0 && (part.region == null || part.region(x, y)) && (thinSet[p] == null || thinSet[p][i])) owner[i] = p;
                    if (part.mode == 1 && plateOwner[i] < 0 && part.region != null && part.region(x, y)) plateOwner[i] = p;
                }
            }
            // thin parts: crumbs along a thick outline (ear tips, ragged edges) go back to the catch-all part
            int rest = -1;
            for (int p = 0; p < P; p++) if (sp.parts[p].mode == 0 && sp.parts[p].region == null && sp.parts[p].thin <= 0f) rest = p;
            if (rest >= 0)
                for (int p = 0; p < P; p++)
                {
                    if (thinSet[p] == null) continue;
                    var seen = new bool[N];
                    var st = new Stack<int>();
                    var comp = new List<int>();
                    int minComp = Mathf.Max(300, N / 2500);
                    for (int s0 = 0; s0 < N; s0++)
                    {
                        if (owner[s0] != p || seen[s0]) continue;
                        comp.Clear(); st.Push(s0); seen[s0] = true;
                        while (st.Count > 0)
                        {
                            int i = st.Pop(); comp.Add(i);
                            int x = i % W, y = i / W;
                            if (x > 0 && owner[i - 1] == p && !seen[i - 1]) { seen[i - 1] = true; st.Push(i - 1); }
                            if (x < W - 1 && owner[i + 1] == p && !seen[i + 1]) { seen[i + 1] = true; st.Push(i + 1); }
                            if (y > 0 && owner[i - W] == p && !seen[i - W]) { seen[i - W] = true; st.Push(i - W); }
                            if (y < H - 1 && owner[i + W] == p && !seen[i + W]) { seen[i + W] = true; st.Push(i + W); }
                        }
                        if (comp.Count < minComp) foreach (int i in comp) owner[i] = rest;
                    }
                }
            Parallel.For(0, H, y =>
            {
                for (int x = 0; x < W; x++)
                {
                    int i = y * W + x, o = owner[i];
                    var f = o >= 0 && sp.parts[o].zc != null ? sp.parts[o].zc : sp.zc;
                    zcF[i] = f != null ? f(x, y) : 0f;
                }
            });

            // ---- thickness of every part
            var tf = new float[P][]; var tb = new float[P][]; var bz = new float[P][]; var pm = new bool[P][];
            var area = new int[P];
            var mainT = new float[N];
            for (int p = 0; p < P; p++)
            {
                var part = sp.parts[p];
                if (part.mode != 0) continue;
                pm[p] = new bool[N];
                for (int i = 0; i < N; i++) if (owner[i] == p) { pm[p][i] = true; area[p]++; }
                if (area[p] == 0) { res.notes.Add("part " + part.name + " is empty"); continue; }
                var t = SeInflate(pm[p], W, H, part.depthRatio, part.minHalf, part.maxHalf, sp.smoothRad, sp.edgeRad);
                if (sp.depthMul != null) Parallel.For(0, H, y => { for (int x = 0; x < W; x++) { int i = y * W + x; if (t[i] > 0f) t[i] *= sp.depthMul(x, y); } });
                for (int i = 0; i < N; i++) mainT[i] += t[i];
                tf[p] = t; tb[p] = t; bz[p] = zcF;
            }
            bool[] under = null;
            for (int p = 0; p < P; p++)
            {
                var part = sp.parts[p];
                if (part.mode == 0) continue;
                pm[p] = new bool[N];
                for (int i = 0; i < N; i++)
                {
                    if (!fv.mask[i]) continue;
                    bool inside = part.mode == 1 ? plateOwner[i] == p : part.region != null && part.region(i % W, i / W);
                    if (inside) { pm[p][i] = true; area[p]++; }
                }
                if (area[p] < 300) { res.notes.Add("part " + part.name + " covers only " + area[p] + " pixels; skipped"); area[p] = 0; continue; }
                if (part.mode == 1)
                {
                    var shape = SeInflate(pm[p], W, H, 1f, 1f, 1e4f, sp.smoothRad * 0.5f, sp.edgeRad * 0.7f);
                    float mx = 1e-3f;
                    for (int i = 0; i < N; i++) if (shape[i] > mx) mx = shape[i];
                    var f = new float[N]; var k = new float[N]; var b0 = new float[N];
                    for (int i = 0; i < N; i++)
                    {
                        b0[i] = zcF[i] + mainT[i];
                        if (!pm[p][i]) continue;
                        float sh = Mathf.Sqrt(Mathf.Clamp01(shape[i] / mx));
                        f[i] = part.lift * sh; k[i] = part.inner * sh;
                    }
                    tf[p] = f; tb[p] = k; bz[p] = b0;
                    res.anyPlate = true;
                    if (under == null) under = new bool[N];
                    var er = SeMorph(SeMorph(pm[p], W, H, true), W, H, true);
                    for (int i = 0; i < N; i++) if (er[i]) under[i] = true;
                }
                else
                {
                    var t = SeInflate(pm[p], W, H, part.depthRatio, part.minHalf, part.maxHalf, sp.smoothRad * 0.6f, sp.edgeRad * 0.6f);
                    float mx = 0f;
                    for (int i = 0; i < N; i++) if (t[i] > mx) mx = t[i];
                    int pi = Mathf.Clamp((int)part.pivot.y, 0, H - 1) * W + Mathf.Clamp((int)part.pivot.x, 0, W - 1);
                    float c = zcF[pi] + mainT[pi] + mx + part.gap;
                    var b0 = new float[N];
                    for (int i = 0; i < N; i++) b0[i] = c;
                    tf[p] = t; tb[p] = t; bz[p] = b0;
                }
            }

            // ---- textures: projected pictures, repainted soft; glow picked out of the pictures
            int AW = sp.atlasW, AH = sp.atlasH, GW = AW / 2, GH = AH / 2;
            res.AW = AW; res.AH = AH; res.GW = GW; res.GH = GH;
            var raw = SeAtlas(fv, bv, AW, AH, sp.backFront, sp.warpPct, sp.warpSmooth);
            var glowW = new float[GW * GH];
            var glowC = new Color32[GW * GH];
            if (sp.glow != null)
            {
                Parallel.For(0, GH, j =>
                {
                    for (int i = 0; i < GW; i++)
                    {
                        float r = 0f, g = 0f, b = 0f;
                        for (int q = 0; q < 4; q++) { Color32 c = raw[(j * 2 + (q >> 1)) * AW + i * 2 + (q & 1)]; r += c.r; g += c.g; b += c.b; }
                        r /= 1020f; g /= 1020f; b /= 1020f;
                        glowW[j * GW + i] = Mathf.Clamp01(sp.glow(r, g, b));
                        float mxc = Mathf.Max(0.05f, Mathf.Max(r, Mathf.Max(g, b)));
                        glowC[j * GW + i] = new Color32((byte)Mathf.Clamp(r / mxc * 255f, 0f, 255f), (byte)Mathf.Clamp(g / mxc * 255f, 0f, 255f), (byte)Mathf.Clamp(b / mxc * 255f, 0f, 255f), 255);
                    }
                });
                for (int pass = 0; pass < 2; pass++) glowW = SeBlur3(glowW, GW, GH);
                for (int i = 0; i < glowC.Length; i++)
                {
                    float w = glowW[i];
                    Color32 c = glowC[i];
                    glowC[i] = new Color32((byte)(c.r * w), (byte)(c.g * w), (byte)(c.b * w), 255);
                }
            }
            else for (int i = 0; i < glowC.Length; i++) glowC[i] = new Color32(0, 0, 0, 255);
            var albedo = raw;
            AsaImg.Delight(albedo, AW, AH, sp.delight);
            AsaImg.Painterly(albedo, AW, AH, 3, 3, 26f, 8f, 0f, sp.saturation, sp.brightness, false);
            res.albedo = albedo;
            res.glow = glowC;
            Func<float, float, float> glowAt = (u, v) =>
            {
                int gi = Mathf.Clamp((int)(u * GW), 0, GW - 1), gj = Mathf.Clamp((int)(v * GH), 0, GH - 1);
                return glowW[gj * GW + gi];
            };

            // ---- shells
            long sumA = 0;
            for (int p = 0; p < P; p++) sumA += area[p];
            float glowOff = sp.s * 2.5f;
            for (int p = 0; p < P; p++)
            {
                if (area[p] == 0) continue;
                var part = sp.parts[p];
                float share = sp.tris * 0.9f * area[p] / Mathf.Max(1f, sumA);
                int g = Mathf.Clamp(Mathf.RoundToInt(Mathf.Sqrt(4f * area[p] / Mathf.Max(200f, share))), 3, 16);
                Vector3 pivot = Vector3.zero;
                if (part.hasPivot)
                {
                    int pi = Mathf.Clamp((int)part.pivot.y, 0, H - 1) * W + Mathf.Clamp((int)part.pivot.x, 0, W - 1);
                    pivot = SeModel(sp, part.pivot.x, part.pivot.y, bz[p][pi]);
                }
                bool hasUnder = part.mode == 0 && res.anyPlate && part.region == null; // the catch-all body under the plates
                var geo = SeShell(sp, W, H, pm[p], bz[p], tf[p], tb[p], g, pivot, hasUnder ? under : null, part.backFromFront || part.mode == 1,
                    part.glow && sp.glow != null ? glowAt : null, glowOff);
                if (geo.t0.Count + geo.t1.Count == 0) { res.notes.Add("part " + part.name + " made no triangles"); continue; }
                var gp = new SeGeoPart { name = part.name, glowName = part.glowName, shadow = part.shadow, plate = part.mode == 1, under = hasUnder, lead = part.lead, pos = pivot, geo = geo };
                if (part.tops)
                {
                    // the top of each 16-pixel column of the part (a pipe's mouth), on its mid-plane, in model space
                    var list = new List<Vector3>();
                    for (int x0 = 0; x0 < W; x0 += 16)
                    {
                        int bx = -1, by = H;
                        for (int x = x0; x < Mathf.Min(W, x0 + 16); x++)
                            for (int y = 0; y < by; y++) if (pm[p][y * W + x]) { by = y; bx = x; break; }
                        if (bx < 0) continue;
                        int yy = Mathf.Min(H - 1, by + 2);
                        list.Add(SeModel(sp, bx, yy, bz[p][yy * W + bx]));
                    }
                    res.tops[part.name] = list;
                }
                if (part.unit)
                {
                    Vector3 lo = Vector3.one * 1e9f, hi = -lo;
                    foreach (var v in geo.v) { lo = Vector3.Min(lo, v); hi = Vector3.Max(hi, v); }
                    Vector3 c = (lo + hi) * 0.5f, sz = Vector3.Max(hi - lo, Vector3.one * 0.05f);
                    SeNormalise(geo.v, geo.n, c, sz);
                    SeNormalise(geo.gv, geo.gn, c, sz);
                    gp.pos = pivot + c;
                    gp.scale = sz;
                }
                res.parts.Add(gp);
                // the part's centre on its front surface (for lights and anchors)
                double cxs = 0, cys = 0; int cn = 0;
                for (int i = 0; i < N; i++) if (pm[p][i]) { cxs += i % W; cys += i / W; cn++; }
                if (cn > 0)
                {
                    int ci = Mathf.Clamp((int)(cys / cn), 0, H - 1) * W + Mathf.Clamp((int)(cxs / cn), 0, W - 1);
                    res.centre[part.name] = SeModel(sp, (float)(cxs / cn), (float)(cys / cn), bz[p][ci] + tf[p][ci] * 0.3f);
                }
            }
            if (res.parts.Count == 0) throw new InvalidOperationException(sp.label + ": no part came out");

            if (sp.points != null)
            {
                res.points = new Vector3[sp.points.Length];
                for (int e = 0; e < sp.points.Length; e++)
                {
                    int ei = Mathf.Clamp((int)sp.points[e].y, 0, H - 1) * W + Mathf.Clamp((int)sp.points[e].x, 0, W - 1);
                    res.points[e] = SeModel(sp, sp.points[e].x, sp.points[e].y, zcF[ei] + mainT[ei]);
                }
            }

            // ---- eyes: on the front surface (a hair in front of it)
            if (sp.eyes != null && sp.eyes.Length > 0)
            {
                res.eyes = new Vector3[sp.eyes.Length];
                for (int e = 0; e < sp.eyes.Length; e++)
                {
                    Vector2 ep = sp.eyes[e];
                    if (sp.eyeSearch != null && e < sp.eyeSearch.Length && sp.glow != null) ep = SeCentroid(fv, sp.eyeSearch[e], sp.glow, ep);
                    int ei = Mathf.Clamp((int)ep.y, 0, H - 1) * W + Mathf.Clamp((int)ep.x, 0, W - 1);
                    res.eyes[e] = SeModel(sp, ep.x, ep.y, zcF[ei] + mainT[ei] + sp.eyeLift);
                }
            }
            return res;
        }

        private static void SeNormalise(List<Vector3> v, List<Vector3> n, Vector3 c, Vector3 sz)
        {
            for (int i = 0; i < v.Count; i++)
            {
                Vector3 d = v[i] - c;
                v[i] = new Vector3(d.x / sz.x, d.y / sz.y, d.z / sz.z);
                n[i] = Vector3.Scale(n[i], sz).normalized; // normals under the inverse scale
            }
        }

        /// <summary>Glow-weighted centroid of the picture inside a rectangle (the glowing eye slit), or the fallback.</summary>
        private static Vector2 SeCentroid(SeView v, RectInt r, Func<float, float, float, float> glow, Vector2 fallback)
        {
            double sx = 0, sy = 0, sw = 0;
            for (int y = Mathf.Max(0, r.y); y < Mathf.Min(v.H, r.y + r.height); y++)
                for (int x = Mathf.Max(0, r.x); x < Mathf.Min(v.W, r.x + r.width); x++)
                {
                    Color32 c = v.px[y * v.W + x];
                    float w = glow(c.r / 255f, c.g / 255f, c.b / 255f);
                    if (w <= 0.05f) continue;
                    sx += x * w; sy += y * w; sw += w;
                }
            return sw > 20 ? new Vector2((float)(sx / sw), (float)(sy / sw)) : fallback;
        }

        private static float[] SeBlur3(float[] a, int w, int h)
        {
            var o = new float[a.Length];
            Parallel.For(0, h, y =>
            {
                for (int x = 0; x < w; x++)
                {
                    float s = 0f; int c = 0;
                    for (int dy = -1; dy <= 1; dy++)
                    {
                        int yy = y + dy; if (yy < 0 || yy >= h) continue;
                        for (int dx = -1; dx <= 1; dx++) { int xx = x + dx; if (xx < 0 || xx >= w) continue; s += a[yy * w + xx]; c++; }
                    }
                    o[y * w + x] = s / c;
                }
            });
            return o;
        }

        // ================================================================== inflation

        /// <summary>
        /// Half-thickness (pixels) of a part at every pixel of its mask: each row run and each column run becomes an
        /// elliptical cross-section and the thinner of the two wins (so upright limbs take their width from the rows
        /// and outstretched ones from the columns), then it is smoothed inside the mask and rounded off at the outline.
        /// </summary>
        private static float[] SeInflate(bool[] m, int W, int H, float ratio, float minHalf, float maxHalf, float smoothRad, float edgeRad)
        {
            var z = new float[W * H];
            int x0 = W, x1 = -1, y0 = H, y1 = -1;
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                    if (m[y * W + x]) { if (x < x0) x0 = x; if (x > x1) x1 = x; if (y < y0) y0 = y; if (y > y1) y1 = y; }
            if (x1 < 0) return z;
            var zr = new float[W * H]; var zcl = new float[W * H];
            Parallel.For(y0, y1 + 1, y =>
            {
                int x = x0;
                while (x <= x1)
                {
                    if (!m[y * W + x]) { x++; continue; }
                    int s = x;
                    while (x <= x1 && m[y * W + x]) x++;
                    float rr = (x - s) * 0.5f;
                    float d = Mathf.Min(Mathf.Max(rr * ratio, Mathf.Min(minHalf, rr)), maxHalf);
                    for (int k = s; k < x; k++) { float t = (k + 0.5f - s) / rr - 1f; zr[y * W + k] = d * Mathf.Sqrt(Mathf.Max(0f, 1f - t * t)); }
                }
            });
            Parallel.For(x0, x1 + 1, x =>
            {
                int y = y0;
                while (y <= y1)
                {
                    if (!m[y * W + x]) { y++; continue; }
                    int s = y;
                    while (y <= y1 && m[y * W + x]) y++;
                    float rr = (y - s) * 0.5f;
                    float d = Mathf.Min(Mathf.Max(rr * ratio, Mathf.Min(minHalf, rr)), maxHalf);
                    for (int k = s; k < y; k++) { float t = (k + 0.5f - s) / rr - 1f; zcl[k * W + x] = d * Mathf.Sqrt(Mathf.Max(0f, 1f - t * t)); }
                }
            });
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++) { int i = y * W + x; if (m[i]) z[i] = Mathf.Min(zr[i], zcl[i]); }
            // smooth inside the mask, so rows, columns and neighbouring runs flow into each other
            int rad = Mathf.Max(1, Mathf.RoundToInt(smoothRad));
            var tmp = new float[W * H];
            for (int pass = 0; pass < 3; pass++)
            {
                Parallel.For(y0, y1 + 1, y =>
                {
                    for (int x = x0; x <= x1; x++)
                    {
                        int i = y * W + x;
                        if (!m[i]) { tmp[i] = 0f; continue; }
                        float s = 0f; int c = 0;
                        for (int k = -rad; k <= rad; k++) { int xx = x + k; if (xx < x0 || xx > x1 || !m[y * W + xx]) continue; s += z[y * W + xx]; c++; }
                        tmp[i] = s / c;
                    }
                });
                Parallel.For(y0, y1 + 1, y =>
                {
                    for (int x = x0; x <= x1; x++)
                    {
                        int i = y * W + x;
                        if (!m[i]) { z[i] = 0f; continue; }
                        float s = 0f; int c = 0;
                        for (int k = -rad; k <= rad; k++) { int yy = y + k; if (yy < y0 || yy > y1 || !m[yy * W + x]) continue; s += tmp[yy * W + x]; c++; }
                        z[i] = s / c;
                    }
                });
            }
            // round every edge off: thickness falls to zero at the outline
            var dt = new float[W * H];
            for (int y = y0; y <= y1; y++) for (int x = x0; x <= x1; x++) { int i = y * W + x; dt[i] = m[i] ? 1e6f : 0f; }
            for (int y = Mathf.Max(1, y0); y <= Mathf.Min(H - 2, y1); y++)
                for (int x = Mathf.Max(1, x0); x <= Mathf.Min(W - 2, x1); x++)
                {
                    int i = y * W + x; if (!m[i]) continue;
                    dt[i] = Mathf.Min(dt[i], Mathf.Min(Mathf.Min(dt[i - 1] + 1f, dt[i - W] + 1f), Mathf.Min(dt[i - W - 1] + 1.4f, dt[i - W + 1] + 1.4f)));
                }
            for (int y = Mathf.Min(H - 2, y1); y >= Mathf.Max(1, y0); y--)
                for (int x = Mathf.Min(W - 2, x1); x >= Mathf.Max(1, x0); x--)
                {
                    int i = y * W + x; if (!m[i]) continue;
                    dt[i] = Mathf.Min(dt[i], Mathf.Min(Mathf.Min(dt[i + 1] + 1f, dt[i + W] + 1f), Mathf.Min(dt[i + W + 1] + 1.4f, dt[i + W - 1] + 1.4f)));
                }
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    int i = y * W + x;
                    if (m[i]) z[i] *= Mathf.Sqrt(Mathf.Min(1f, Mathf.Min(dt[i], 1e5f) / Mathf.Max(1f, edgeRad)));
                }
            return z;
        }

        // ================================================================== the shell mesh

        private sealed class SeGeo
        {
            public readonly List<Vector3> v = new List<Vector3>(), n = new List<Vector3>(), gv = new List<Vector3>(), gn = new List<Vector3>();
            public readonly List<Vector2> uv = new List<Vector2>(), guv = new List<Vector2>();
            public readonly List<int> t0 = new List<int>(), t1 = new List<int>(), gt = new List<int>();
        }

        /// <summary>
        /// A closed two-sided shell over a part's mask on a pixel grid: the front surface at bz + tf, the back at
        /// bz - tb, meeting on the outline. UV: left half of the atlas = front picture, right half = back picture
        /// (or the front again). Front quads inside 'under' go to submesh 1. Quads with glow on them are repeated a
        /// hair outside the surface into the glow lists.
        /// </summary>
        private static SeGeo SeShell(SeSpec sp, int W, int H, bool[] m, float[] bz, float[] tf, float[] tb, int g, Vector3 pivot, bool[] under,
            bool backFromFront, Func<float, float, float> glowAt, float glowOff)
        {
            var geo = new SeGeo();
            int nx = W / g + 1, ny = H / g + 1;
            var kind = new byte[nx * ny];
            var px = new int[nx * ny]; var py = new int[nx * ny];
            for (int j = 0; j < ny; j++)
                for (int i = 0; i < nx; i++)
                {
                    int x = Mathf.Min(i * g, W - 1), y = Mathf.Min(j * g, H - 1), k = j * nx + i;
                    px[k] = x; py[k] = y;
                    if (m[y * W + x]) kind[k] = 1;
                }
            for (int j = 0; j < ny; j++)
                for (int i = 0; i < nx; i++)
                {
                    int k = j * nx + i;
                    if (kind[k] == 1) continue;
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
                            int x = px[k] + dx, y = py[k] + dy;
                            if (x < 0 || y < 0 || x >= W || y >= H || !m[y * W + x]) continue;
                            int d2 = dx * dx + dy * dy;
                            if (d2 < best) { best = d2; bx = x; by = y; }
                        }
                    if (bx < 0) continue;
                    kind[k] = 2; px[k] = bx; py[k] = by; // on the outline: the rim both faces share
                }

            Func<int, int, float> TF = (x, y) => (x < 0 || y < 0 || x >= W || y >= H) ? 0f : tf[y * W + x];
            Func<int, int, float> TB = (x, y) => (x < 0 || y < 0 || x >= W || y >= H) ? 0f : tb[y * W + x];
            Func<int, int, float> BZ = (x, y) => bz[Mathf.Clamp(y, 0, H - 1) * W + Mathf.Clamp(x, 0, W - 1)];
            float insetMax = 16f * W / 1024f;
            var vf = new int[nx * ny]; var vb = new int[nx * ny];
            for (int k = 0; k < kind.Length; k++)
            {
                vf[k] = vb[k] = -1;
                if (kind[k] == 0) continue;
                int x = px[k], y = py[k];
                float b0 = BZ(x, y), f0 = TF(x, y), k0 = TB(x, y);
                float Fx = (BZ(x + 3, y) + TF(x + 3, y) - BZ(x - 3, y) - TF(x - 3, y)) / 6f;
                float Fy = (BZ(x, y + 3) + TF(x, y + 3) - BZ(x, y - 3) - TF(x, y - 3)) / 6f;
                float Gx = (BZ(x + 3, y) - TB(x + 3, y) - BZ(x - 3, y) + TB(x - 3, y)) / 6f;
                float Gy = (BZ(x, y + 3) - TB(x, y + 3) - BZ(x, y - 3) + TB(x, y - 3)) / 6f;
                float Dx = (TF(x + 3, y) + TB(x + 3, y) - TF(x - 3, y) - TB(x - 3, y)) / 6f;
                float Dy = (TF(x, y + 3) + TB(x, y + 3) - TF(x, y - 3) - TB(x, y - 3)) / 6f;
                Vector3 nf, nb; float zF, zB;
                if (kind[k] == 2)
                {
                    var o = new Vector3(-Dx, -Dy, 0f);
                    if (o.sqrMagnitude > 1e-6f) nf = nb = o.normalized;
                    else { nf = new Vector3(0f, 0f, 1f); nb = new Vector3(0f, 0f, -1f); }
                    zF = zB = b0 + 0.5f * (f0 - k0);
                }
                else
                {
                    nf = new Vector3(-Fx, -Fy, 1f).normalized;
                    nb = new Vector3(Gx, Gy, -1f).normalized;
                    zF = b0 + Mathf.Max(f0, 0.5f);
                    zB = b0 - Mathf.Max(k0, 0.5f);
                }
                // Where the shell turns edge-on the picture only has its outline pixels: sample a little inside instead.
                float gl = Mathf.Sqrt(Dx * Dx + Dy * Dy);
                float inset = insetMax * (kind[k] == 2 ? 1f : 1f - 1f / Mathf.Sqrt(gl * gl * 0.25f + 1f));
                float ux = x, uy = y;
                if (gl > 1e-4f) { ux += Dx / gl * inset; uy += Dy / gl * inset; } // (Dx, Dy) points uphill = into the part
                ux = Mathf.Clamp(ux, 0f, W - 1f); uy = Mathf.Clamp(uy, 0f, H - 1f);
                Vector2 uvF = new Vector2(ux / W * 0.5f, 1f - uy / H);
                Vector2 uvB = backFromFront ? uvF : new Vector2(0.5f + ux / W * 0.5f, 1f - uy / H);
                vf[k] = geo.v.Count; geo.v.Add(SeModel(sp, x, y, zF) - pivot); geo.n.Add(new Vector3(-nf.x, -nf.y, nf.z)); geo.uv.Add(uvF);
                vb[k] = geo.v.Count; geo.v.Add(SeModel(sp, x, y, zB) - pivot); geo.n.Add(new Vector3(-nb.x, -nb.y, nb.z)); geo.uv.Add(uvB);
            }
            for (int j = 0; j < ny - 1; j++)
                for (int i = 0; i < nx - 1; i++)
                {
                    int a = j * nx + i, b = a + 1, c = a + nx + 1, d = a + nx;
                    if (kind[a] == 0 || kind[b] == 0 || kind[c] == 0 || kind[d] == 0) continue;
                    if (kind[a] != 1 && kind[b] != 1 && kind[c] != 1 && kind[d] != 1) continue;
                    int cxp = Mathf.Min(i * g + g / 2, W - 1), cyp = Mathf.Min(j * g + g / 2, H - 1);
                    bool und = under != null && under[cyp * W + cxp];
                    AsaRig.Quad(und ? geo.t1 : geo.t0, geo.v, geo.n, vf[a], vf[b], vf[c], vf[d]);
                    AsaRig.Quad(geo.t0, geo.v, geo.n, vb[a], vb[b], vb[c], vb[d]);
                    if (glowAt == null) continue;
                    SeGlowQuad(geo, glowAt, glowOff, vf[a], vf[b], vf[c], vf[d]);
                    SeGlowQuad(geo, glowAt, glowOff, vb[a], vb[b], vb[c], vb[d]);
                }
            return geo;
        }

        /// <summary>Repeats a shell quad just outside the surface when the glow texture lights anything inside it.</summary>
        private static void SeGlowQuad(SeGeo geo, Func<float, float, float> glowAt, float off, int a, int b, int c, int d)
        {
            // only where the surface faces the picture: on edge-on flanks the projection streaks and so would the glow
            float nz = (Mathf.Abs(geo.n[a].z) + Mathf.Abs(geo.n[b].z) + Mathf.Abs(geo.n[c].z) + Mathf.Abs(geo.n[d].z)) * 0.25f;
            if (nz < 0.4f) return;
            Vector2 ua = geo.uv[a], ub = geo.uv[b], uc = geo.uv[c], ud = geo.uv[d];
            float w = 0f;
            for (int sj = 0; sj <= 2 && w < 0.035f; sj++)
                for (int si = 0; si <= 2; si++)
                {
                    float s = si * 0.5f, t = sj * 0.5f;
                    Vector2 u = Vector2.Lerp(Vector2.Lerp(ua, ub, s), Vector2.Lerp(ud, uc, s), t);
                    w = Mathf.Max(w, glowAt(u.x, u.y));
                }
            if (w < 0.035f) return;
            int o = geo.gv.Count;
            foreach (int k in new[] { a, b, c, d })
            {
                geo.gv.Add(geo.v[k] + geo.n[k] * off);
                geo.gn.Add(geo.n[k]);
                geo.guv.Add(geo.uv[k]);
            }
            AsaRig.Quad(geo.gt, geo.gv, geo.gn, o, o + 1, o + 2, o + 3);
        }

        private static Mesh SeMesh(string name, List<Vector3> v, List<Vector3> n, List<Vector2> uv, bool white, params List<int>[] subs)
        {
            var mesh = new Mesh { name = name };
            if (v.Count > 65000) mesh.indexFormat = IndexFormat.UInt32;
            mesh.SetVertices(v);
            mesh.SetNormals(n);
            mesh.SetUVs(0, uv);
            if (white)
            {
                var c = new List<Color32>(v.Count);
                for (int i = 0; i < v.Count; i++) c.Add(new Color32(255, 255, 255, 255));
                mesh.SetColors(c);
            }
            mesh.subMeshCount = subs.Length;
            for (int i = 0; i < subs.Length; i++) mesh.SetTriangles(subs[i], i);
            mesh.RecalculateBounds();
            if (!white) mesh.RecalculateTangents();
            return mesh;
        }

        /// <summary>A soft glow ball for an eye: three crossed quads with a radial fade (reads round from any side, no hard edge).</summary>
        private static Mesh SeGlintMesh(string name, float r)
        {
            var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
            Vector3[][] axes = { new[] { Vector3.right, Vector3.up }, new[] { Vector3.right, Vector3.forward }, new[] { Vector3.forward, Vector3.up } };
            foreach (var ax in axes)
            {
                int o = v.Count;
                for (int k = 0; k < 4; k++)
                {
                    float sx = (k == 1 || k == 2) ? 1f : -1f, sy = k >= 2 ? 1f : -1f;
                    v.Add((ax[0] * sx + ax[1] * sy) * r);
                    n.Add(Vector3.zero); // HelixGlow skips its edge glow without normals
                    uv.Add(new Vector2(sx * 0.5f + 0.5f, sy * 0.5f + 0.5f));
                }
                t.Add(o); t.Add(o + 1); t.Add(o + 2); t.Add(o); t.Add(o + 2); t.Add(o + 3);
            }
            return SeMesh(name, v, n, uv, true, t);
        }

        private static Color32[] SeDotTexture(int size)
        {
            var o = new Color32[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dx = (x + 0.5f) / size * 2f - 1f, dy = (y + 0.5f) / size * 2f - 1f;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Pow(1f - SeS(0f, 1f, d), 1.6f);
                    byte b = (byte)Mathf.Clamp(a * 255f, 0f, 255f);
                    o[y * size + x] = new Color32(b, b, b, 255);
                }
            return o;
        }

        // ================================================================== atlas

        /// <summary>The atlas (AW x AH, bottom-up rows): front picture on the left half, the back picture warped row by row onto the front outline on the right.</summary>
        private static Color32[] SeAtlas(SeView f, SeView b, int AW, int AH, Func<float, float, bool> backFront, float warpPct = 0f, float warpSmooth = 8f)
        {
            int W = f.W, H = f.H, half = AW / 2;
            var ext = new float[4][];
            for (int k = 0; k < 4; k++) ext[k] = new float[H];
            var has = new bool[H];
            float fh = Mathf.Max(1f, f.bottom - f.top), bh = b != null ? Mathf.Max(1f, b.bottom - b.top) : 1f;
            for (int y = 0; y < H; y++)
            {
                if (backFront == null) has[y] = f.RowExtent(y, out ext[0][y], out ext[1][y]);
                else
                {
                    // the warp only spans what the back picture really shows (not the parts painted from the front)
                    int first = -1, last = -1;
                    for (int x = 0; x < W; x++) if (f.mask[y * W + x] && !backFront(x, y)) { if (first < 0) first = x; last = x; }
                    has[y] = first >= 0;
                    ext[0][y] = first; ext[1][y] = last;
                }
                if (b != null && has[y])
                {
                    int yb = Mathf.RoundToInt(b.top + (y - f.top) * bh / fh);
                    has[y] = b.RowExtent(yb, out ext[2][y], out ext[3][y]);
                    if (has[y] && warpPct > 0f)
                    {
                        // robust extents: ignore the outermost scraps (tatter tips, a baton) on both pictures
                        SePctExtent(f.mask, W, y, warpPct, backFront, ref ext[0][y], ref ext[1][y]);
                        if (yb >= 0 && yb < b.H) SePctExtent(b.mask, b.W, yb, warpPct, null, ref ext[2][y], ref ext[3][y]);
                    }
                }
            }
            var sm = new float[4][];
            for (int k = 0; k < 4; k++)
            {
                sm[k] = new float[H];
                for (int y = 0; y < H; y++)
                {
                    float s = 0f; int c = 0;
                    int sr = Mathf.Max(1, Mathf.RoundToInt(warpSmooth));
                    for (int q = -sr; q <= sr; q++) { int yy = y + q; if (yy < 0 || yy >= H || !has[yy]) continue; s += ext[k][yy]; c++; }
                    sm[k][y] = c > 0 ? s / c : ext[k][y];
                }
            }
            var atlas = new Color32[AW * AH];
            var valid = new bool[AW * AH];
            Parallel.For(0, AH, j =>
            {
                float y = (1f - (j + 0.5f) / AH) * H;
                int yi = Mathf.Clamp((int)y, 0, H - 1);
                for (int i = 0; i < AW; i++)
                {
                    bool isBack = i >= half;
                    float x = ((isBack ? i - half : i) + 0.5f) / half * W;
                    float r, g, bl; bool ok;
                    if (!isBack || b == null || (backFront != null && backFront(x, y))) ok = f.Sample(x, y, out r, out g, out bl);
                    else
                    {
                        r = g = bl = 0f; ok = false;
                        if (has[yi])
                        {
                            float t = Mathf.Clamp01((x - sm[0][yi]) / Mathf.Max(1f, sm[1][yi] - sm[0][yi]));
                            float xb = sm[2][yi] + t * (sm[3][yi] - sm[2][yi]);
                            float yb = b.top + (y - f.top) * bh / fh;
                            ok = b.Sample(xb, yb, out r, out g, out bl);
                        }
                    }
                    if (ok) { atlas[j * AW + i] = new Color32((byte)Mathf.Clamp(r, 0f, 255f), (byte)Mathf.Clamp(g, 0f, 255f), (byte)Mathf.Clamp(bl, 0f, 255f), 255); valid[j * AW + i] = true; }
                    else atlas[j * AW + i] = new Color32(0, 0, 0, 255);
                }
            });
            AsaImg.Inpaint(atlas, valid, AW, AH, false);
            return atlas;
        }

        private static void SePctExtent(bool[] mask, int W, int y, float pct, Func<float, float, bool> skip, ref float l, ref float r)
        {
            int cnt = 0;
            for (int x = 0; x < W; x++) if (mask[y * W + x] && (skip == null || !skip(x, y))) cnt++;
            if (cnt < 8) return;
            int k0 = Mathf.FloorToInt(cnt * pct), k1 = Mathf.Max(k0, cnt - 1 - Mathf.FloorToInt(cnt * pct)), k = 0;
            for (int x = 0; x < W; x++)
            {
                if (!mask[y * W + x] || (skip != null && skip(x, y))) continue;
                if (k == k0) l = x;
                if (k == k1) { r = x; break; }
                k++;
            }
        }

        // ================================================================== assets

        private static string SeRefDir(params string[] files)
        {
            var tried = new List<string>();
            try
            {
                var pkg = UnityEditor.PackageManager.PackageInfo.FindForAssembly(typeof(PrototypeSceneBuilder).Assembly);
                if (pkg != null && !string.IsNullOrEmpty(pkg.resolvedPath))
                {
                    tried.Add(Path.Combine(pkg.resolvedPath, "Editor", "TrialRefs"));
                    tried.Add(Path.Combine(pkg.resolvedPath, "..", "docs", "concept-art", "characters"));
                }
            }
            catch (Exception) { /* fall through to the other guesses */ }
            string project = Directory.GetParent(Application.dataPath).FullName;
            tried.Add(Path.Combine(project, "docs", "concept-art", "characters"));
            tried.Add(Path.Combine(project, "..", "docs", "concept-art", "characters"));
            tried.Add(Path.Combine(project, "..", "gods-rhythm", "docs", "concept-art", "characters"));
            tried.Add(Path.Combine(project, "..", "GitHub", "gods-rhythm", "docs", "concept-art", "characters"));
            foreach (var t in tried)
            {
                if (!Directory.Exists(t)) continue;
                bool all = true;
                foreach (var f in files) if (f != null && !File.Exists(Path.Combine(t, f))) { all = false; break; }
                if (all) return Path.GetFullPath(t);
            }
            throw new FileNotFoundException("the concept pictures (" + string.Join(", ", files) + ") were not found. Looked in:\n  " + string.Join("\n  ", tried));
        }

        private static void SePrepare(string dir)
        {
            if (AssetDatabase.IsValidFolder(dir)) AssetDatabase.DeleteAsset(dir);
            if (!AssetDatabase.IsValidFolder("Assets/GodsRhythm")) AssetDatabase.CreateFolder("Assets", "GodsRhythm");
            if (!AssetDatabase.IsValidFolder(SeRoot)) AssetDatabase.CreateFolder("Assets/GodsRhythm", "Trials");
            AssetDatabase.CreateFolder(SeRoot, dir.Substring(dir.LastIndexOf('/') + 1));
            foreach (var sub in new[] { "Textures", "Meshes", "Materials" }) AssetDatabase.CreateFolder(dir, sub);
            Directory.CreateDirectory(AsaImg.ProjectPath(dir + "/Textures"));
        }

        private static void SeSetF(Material m, string p, float v) { if (m.HasProperty(p)) m.SetFloat(p, v); }
        private static void SeSetC(Material m, string p, Color v) { if (m.HasProperty(p)) m.SetColor(p, v); }

        /// <summary>The game's cel shader with the approved stylised settings (soft terminator, gentle rim, thin soft-brown outline).</summary>
        private static Material SeToon(string dir, string name, Color baseColor, Texture2D albedo, Color shade, bool outline)
        {
            var sh = Shader.Find("GodsRhythm/Toon");
            if (sh == null || ShaderUtil.ShaderHasError(sh))
            {
                Debug.LogWarning("[God's Rhythm] Stylised enemies: shader \"GodsRhythm/Toon\" missing or has errors; using URP Lit for " + name + ".");
                sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            }
            var m = new Material(sh) { name = name };
            SeSetC(m, "_BaseColor", baseColor);
            SeSetC(m, "_Color", baseColor);
            if (albedo != null)
            {
                if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", albedo);
                if (m.HasProperty("_MainTex")) m.SetTexture("_MainTex", albedo);
            }
            SeSetC(m, "_ShadeColor", new Color(baseColor.r * shade.r, baseColor.g * shade.g, baseColor.b * shade.b, 1f));
            SeSetF(m, "_UseVertexColor", 0f);
            SeSetF(m, "_BandThreshold", 0.5f);
            SeSetF(m, "_BandSoftness", 0.32f);
            SeSetF(m, "_OutlineEnabled", outline ? 1f : 0f);
            SeSetC(m, "_OutlineColor", new Color(0.30f, 0.19f, 0.14f, 1f));
            SeSetF(m, "_OutlineWidth", 0.75f);
            SeSetF(m, "_RimStrength", 0.12f);
            SeSetF(m, "_SkyRim", 0.2f);
            SeSetF(m, "_AmbientStrength", 0.5f);
            SeSetC(m, "_SpecColor", Color.black);
            SeSetF(m, "_PaintStrength", 0f);
            SeSetF(m, "_ShadingStyle", 0f);
            SeSetC(m, "_EmissionColor", Color.black);
            SeSetF(m, "_Smoothness", 0.05f);
            SeSetF(m, "_Metallic", 0f);
            AssetDatabase.CreateAsset(m, dir + "/" + name + ".mat");
            return m;
        }

        /// <summary>A soft additive HelixGlow (no edge glow, a slow faint pulse). cull 0 = two-sided.</summary>
        private static Material SeGlowMat(string dir, string name, Texture2D tex, Color col, float intensity, float pulse, float cull)
        {
            var sh = Shader.Find("GodsRhythm/HelixGlow");
            if (sh == null) throw new InvalidOperationException("shader GodsRhythm/HelixGlow not found");
            var m = new Material(sh) { name = name };
            if (tex != null && m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", tex);
            SeSetC(m, "_Color", col);
            SeSetF(m, "_Intensity", intensity);
            SeSetF(m, "_PulseAmount", pulse);
            SeSetF(m, "_PulseSpeed", 2.2f);
            SeSetF(m, "_PulseSpread", 1f);
            SeSetC(m, "_FresnelColor", Color.black);
            SeSetF(m, "_FresnelStrength", 0f);
            SeSetF(m, "_Cull", cull);
            AssetDatabase.CreateAsset(m, dir + "/" + name + ".mat");
            return m;
        }
    }
}

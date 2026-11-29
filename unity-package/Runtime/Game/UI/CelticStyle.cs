using System.Collections.Generic;
using UnityEngine;

namespace GodsRhythm.Game
{
    /// <summary>Which typeface a piece of UI text uses (see <see cref="CelticStyle.GetFont"/>).</summary>
    public enum CelticFont
    {
        /// <summary>Uncial Antiqua: titles, character name tags, chapter cards.</summary>
        Title,
        /// <summary>Cinzel Regular: headings, HUD labels.</summary>
        Heading,
        /// <summary>Cinzel Bold: buttons, key glyphs, strong HUD labels.</summary>
        HeadingBold,
        /// <summary>Cormorant Garamond Medium: body text, dialogue.</summary>
        Body,
        /// <summary>Cormorant Garamond SemiBold: captions, settings rows, objectives.</summary>
        BodySemi,
        /// <summary>Cormorant Garamond Italic: subtitles, hints, flavour lines.</summary>
        Italic,
    }

    /// <summary>The enamel plaques behind buttons, prompts and HUD pills.</summary>
    public enum CelticPlate { Normal, Accent, Focus, Urgent }

    /// <summary>The cut jewels set into focused buttons, slider knobs and switches.</summary>
    public enum CelticGem { Sapphire, Emerald, Ruby }

    /// <summary>
    /// The game's "ancient, Celtic, luxurious" UI look, drawn with IMGUI and procedurally generated textures
    /// (made once, lazily, on the main thread from inside OnGUI, cached for the session; no image files):
    /// a dark indigo-to-teal vellum panel with an interlaced gold knotwork border and triquetra corner
    /// medallions, a parchment variant with gold rules, cut gems, a gold ribbon banner, a spinning triskele,
    /// knot-line dividers, Celtic-knot hearts, a bronze astrolabe strip and bronze coin key glyphs.
    /// Fonts come from Resources/GRFonts when present (see the README there) and fall back to the built-in
    /// font. Every draw helper multiplies by <see cref="GUI.color"/>, so a caller can fade a whole page.
    /// </summary>
    public static class CelticStyle
    {
        // ------------------------------------------------------------ palette

        public static readonly Color Gold = new Color(0.94f, 0.75f, 0.38f, 1f);
        public static readonly Color GoldLight = new Color(1f, 0.91f, 0.64f, 1f);
        public static readonly Color GoldDeep = new Color(0.58f, 0.38f, 0.14f, 1f);
        public static readonly Color Bronze = new Color(0.52f, 0.33f, 0.16f, 1f);
        public static readonly Color Ink = new Color(0.06f, 0.04f, 0.03f, 1f);
        public static readonly Color Abyss = new Color(0.01f, 0.01f, 0.04f, 1f);
        public static readonly Color Indigo = new Color(0.07f, 0.08f, 0.21f, 1f);
        public static readonly Color Teal = new Color(0.04f, 0.19f, 0.23f, 1f);
        public static readonly Color Cream = new Color(1f, 0.95f, 0.84f, 1f);
        public static readonly Color SeaMist = new Color(0.76f, 0.89f, 0.98f, 1f);
        public static readonly Color Vellum = new Color(0.95f, 0.89f, 0.74f, 1f);
        /// <summary>Dark brown ink for text on parchment and on gold.</summary>
        public static readonly Color ParchInk = new Color(0.19f, 0.12f, 0.07f, 1f);
        public static readonly Color Sapphire = new Color(0.22f, 0.45f, 1f, 1f);
        public static readonly Color Emerald = new Color(0.16f, 0.80f, 0.52f, 1f);
        public static readonly Color Ruby = new Color(0.90f, 0.12f, 0.22f, 1f);

        private static readonly Color Clear = new Color(0f, 0f, 0f, 0f);

        // ------------------------------------------------------------ fonts

        /// <summary>Resources sub-folder the fonts are loaded from.</summary>
        public const string FontFolder = "GRFonts/";

        private static bool _fontsTried;
        private static Font _uncial, _cinzel, _cinzelBold, _cormMedium, _cormSemi, _cormItalic;

        private static void LoadFonts()
        {
            if (_fontsTried) return;
            _fontsTried = true;
            _uncial = Resources.Load<Font>(FontFolder + "UncialAntiqua-Regular");
            _cinzel = Resources.Load<Font>(FontFolder + "Cinzel-Regular");
            _cinzelBold = Resources.Load<Font>(FontFolder + "Cinzel-Bold");
            _cormMedium = Resources.Load<Font>(FontFolder + "CormorantGaramond-Medium");
            _cormSemi = Resources.Load<Font>(FontFolder + "CormorantGaramond-SemiBold");
            _cormItalic = Resources.Load<Font>(FontFolder + "CormorantGaramond-Italic");
        }

        private static Font Pick(Font a, Font b, Font c = null)
        {
            if (a != null) return a;
            if (b != null) return b;
            return c;
        }

        /// <summary>The font for a role, or null when none of its files are present (= the built-in font).</summary>
        public static Font GetFont(CelticFont role)
        {
            LoadFonts();
            switch (role)
            {
                case CelticFont.Title: return Pick(_uncial, _cinzelBold, _cinzel);
                case CelticFont.Heading: return Pick(_cinzel, _cinzelBold);
                case CelticFont.HeadingBold: return Pick(_cinzelBold, _cinzel);
                case CelticFont.Body: return Pick(_cormMedium, _cormSemi);
                case CelticFont.BodySemi: return Pick(_cormSemi, _cormMedium);
                default: return Pick(_cormItalic, _cormMedium, _cormSemi);
            }
        }

        /// <summary>True when at least one of the GRFonts files was found.</summary>
        public static bool HasCustomFonts
        {
            get
            {
                LoadFonts();
                return _uncial != null || _cinzel != null || _cinzelBold != null || _cormMedium != null || _cormSemi != null || _cormItalic != null;
            }
        }

        /// <summary>Sets a style's font (and a matching font style) for a role; falls back to the built-in font.</summary>
        public static void ApplyFont(GUIStyle st, CelticFont role)
        {
            if (st == null) return;
            Font f = GetFont(role);
            st.font = f;
            switch (role)
            {
                case CelticFont.Title:
                    st.fontStyle = f == null || (f != _uncial && f != _cinzelBold) ? FontStyle.Bold : FontStyle.Normal;
                    break;
                case CelticFont.HeadingBold:
                    st.fontStyle = f == null || f != _cinzelBold ? FontStyle.Bold : FontStyle.Normal;
                    break;
                case CelticFont.Heading:
                    st.fontStyle = f == null ? FontStyle.Bold : FontStyle.Normal;
                    break;
                case CelticFont.BodySemi:
                    st.fontStyle = f == null || f != _cormSemi ? FontStyle.Bold : FontStyle.Normal;
                    break;
                case CelticFont.Body:
                    st.fontStyle = FontStyle.Normal;
                    break;
                default:
                    st.fontStyle = f != null && f == _cormItalic ? FontStyle.Normal : FontStyle.Italic;
                    break;
            }
        }

        /// <summary>
        /// A pixel size for a role, corrected for the typeface's proportions (Cormorant runs small, Cinzel
        /// large) so the custom fonts read at the same size as the built-in font did.
        /// </summary>
        public static int FontPx(CelticFont role, float px, int min = 9)
        {
            Font f = GetFont(role);
            float k = 1f;
            if (f != null)
            {
                if (f == _cormMedium || f == _cormSemi || f == _cormItalic) k = 1.14f;
                else if (f == _cinzel || f == _cinzelBold) k = 0.93f;
            }
            return Mathf.Max(min, Mathf.RoundToInt(px * k));
        }

        /// <summary>A new label style using a role's font. Call from OnGUI only (it reads GUI.skin).</summary>
        public static GUIStyle NewStyle(CelticFont role, TextAnchor align, bool wrap = false, bool rich = false)
        {
            var st = new GUIStyle(GUI.skin.label) { alignment = align, wordWrap = wrap, richText = rich, clipping = TextClipping.Overflow };
            ApplyFont(st, role);
            return st;
        }

        /// <summary>The accessibility text size, softened: 1 at k = 0, the full setting at k = 1.</summary>
        public static float SoftScale(float k = 0.6f) => Mathf.Lerp(1f, GameSettings.TextScale, k);

        private static readonly GUIContent _gc = new GUIContent();

        /// <summary>A shared GUIContent (no allocation). Use it at once; the next call overwrites it.</summary>
        public static GUIContent Temp(string text)
        {
            _gc.text = text;
            _gc.image = null;
            _gc.tooltip = string.Empty;
            return _gc;
        }

        /// <summary>Shrinks a style's font size so one line of text fits a width.</summary>
        public static void FitWidth(GUIStyle st, string text, float maxW, int min = 8)
        {
            if (st == null || string.IsNullOrEmpty(text) || maxW <= 1f || st.fontSize <= min) return;
            float w = st.CalcSize(Temp(text)).x;
            if (w <= maxW) return;
            st.fontSize = Mathf.Max(min, Mathf.FloorToInt(st.fontSize * maxW / w));
        }

        /// <summary>Shrinks a word-wrapped style's font size so text fits a box.</summary>
        public static void FitHeight(GUIStyle st, string text, float width, float maxH, int min = 8)
        {
            if (st == null || string.IsNullOrEmpty(text) || maxH <= 1f || st.fontSize <= min) return;
            float h = st.CalcHeight(Temp(text), width);
            if (h <= maxH) return;
            st.fontSize = Mathf.Max(min, Mathf.FloorToInt(st.fontSize * Mathf.Sqrt(maxH / h)));
            h = st.CalcHeight(Temp(text), width);
            if (h > maxH) st.fontSize = Mathf.Max(min, Mathf.FloorToInt(st.fontSize * maxH / h));
        }

        // ------------------------------------------------------------ shared styles

        private static GUIStyle _key, _plaque;

        /// <summary>Creates the shared styles. Called by the helpers; must run inside OnGUI.</summary>
        public static void EnsureStyles()
        {
            if (_key != null) return;
            _key = NewStyle(CelticFont.HeadingBold, TextAnchor.MiddleCenter);
            _plaque = NewStyle(CelticFont.Heading, TextAnchor.MiddleLeft);
        }

        // ------------------------------------------------------------ rect helpers

        public static Rect Expand(Rect r, float d) => new Rect(r.x - d, r.y - d, r.width + 2f * d, r.height + 2f * d);
        public static Rect Inset(Rect r, float d) => new Rect(r.x + d, r.y + d, Mathf.Max(0f, r.width - 2f * d), Mathf.Max(0f, r.height - 2f * d));
        public static Rect Offset(Rect r, float dx, float dy) => new Rect(r.x + dx, r.y + dy, r.width, r.height);

        private static bool IsRepaint => Event.current != null && Event.current.type == EventType.Repaint;

        private static Color Tint(Color c)
        {
            var g = GUI.color;
            return new Color(c.r * g.r, c.g * g.g, c.b * g.b, c.a * g.a);
        }

        // ------------------------------------------------------------ primitive drawing

        /// <summary>A texture stretched over a rect, tinted (and multiplied by GUI.color).</summary>
        public static void Tex(Rect r, Texture t, Color c, float radius = 0f)
        {
            if (t == null || r.width <= 0f || r.height <= 0f) return;
            c = Tint(c);
            if (c.a <= 0.002f) return;
            radius = Mathf.Clamp(radius, 0f, Mathf.Min(r.width, r.height) * 0.5f);
            GUI.DrawTexture(r, t, ScaleMode.StretchToFill, true, 0f, c, 0f, radius);
        }

        /// <summary>A texture with explicit texture coordinates (for tiling and partial fills).</summary>
        public static void TexUV(Rect r, Texture t, Rect uv, Color c)
        {
            if (!IsRepaint || t == null || r.width <= 0f || r.height <= 0f) return;
            var prev = GUI.color;
            var tc = new Color(c.r * prev.r, c.g * prev.g, c.b * prev.b, c.a * prev.a);
            if (tc.a <= 0.002f) return;
            GUI.color = tc;
            GUI.DrawTextureWithTexCoords(r, t, uv, true);
            GUI.color = prev;
        }

        /// <summary>A filled rounded rectangle (GUI.color aware, unlike <see cref="PromptDraw.Round"/>).</summary>
        public static void Round(Rect r, Color c, float radius)
        {
            if (r.width <= 0f || r.height <= 0f) return;
            c = Tint(c);
            if (c.a <= 0.002f) return;
            radius = Mathf.Clamp(radius, 0f, Mathf.Min(r.width, r.height) * 0.5f);
            GUI.DrawTexture(r, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, c, 0f, radius);
        }

        /// <summary>A rounded-rectangle outline.</summary>
        public static void Outline(Rect r, Color c, float width, float radius)
        {
            if (r.width <= 0f || r.height <= 0f || width <= 0f) return;
            c = Tint(c);
            if (c.a <= 0.002f) return;
            radius = Mathf.Clamp(radius, 0f, Mathf.Min(r.width, r.height) * 0.5f);
            GUI.DrawTexture(r, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, c, width, radius);
        }

        /// <summary>
        /// Nine-slice: <paramref name="texBorder"/> is (left, right, top, bottom) in texture pixels and
        /// <paramref name="screenBorder"/> the same edges on screen. Repaint only.
        /// </summary>
        public static void Sliced(Rect r, Texture2D tex, Vector4 texBorder, Vector4 screenBorder, Color c)
        {
            if (!IsRepaint || tex == null || r.width <= 0.5f || r.height <= 0.5f) return;
            var prev = GUI.color;
            var tc = new Color(c.r * prev.r, c.g * prev.g, c.b * prev.b, c.a * prev.a);
            if (tc.a <= 0.002f) return;
            float tw = tex.width, th = tex.height;
            float l = Mathf.Min(screenBorder.x, r.width * 0.5f), rr = Mathf.Min(screenBorder.y, r.width * 0.5f);
            float t = Mathf.Min(screenBorder.z, r.height * 0.5f), b = Mathf.Min(screenBorder.w, r.height * 0.5f);
            float u0 = 0f, u1 = texBorder.x / tw, u2 = 1f - texBorder.y / tw, u3 = 1f;
            float v0 = 0f, v1 = texBorder.w / th, v2 = 1f - texBorder.z / th, v3 = 1f;
            float x0 = r.x, x1 = r.x + l, x2 = r.xMax - rr, x3 = r.xMax;
            float y0 = r.y, y1 = r.y + t, y2 = r.yMax - b, y3 = r.yMax;
            GUI.color = tc;
            for (int row = 0; row < 3; row++)
            {
                float ya = row == 0 ? y0 : row == 1 ? y1 : y2;
                float yb = row == 0 ? y1 : row == 1 ? y2 : y3;
                float va = row == 0 ? v2 : row == 1 ? v1 : v0; // screen top = texture top
                float vb = row == 0 ? v3 : row == 1 ? v2 : v1;
                if (yb - ya <= 0.01f) continue;
                for (int col = 0; col < 3; col++)
                {
                    float xa = col == 0 ? x0 : col == 1 ? x1 : x2;
                    float xb = col == 0 ? x1 : col == 1 ? x2 : x3;
                    float ua = col == 0 ? u0 : col == 1 ? u1 : u2;
                    float ub = col == 0 ? u1 : col == 1 ? u2 : u3;
                    if (xb - xa <= 0.01f) continue;
                    GUI.DrawTextureWithTexCoords(new Rect(xa, ya, xb - xa, yb - ya), tex, new Rect(ua, va, ub - ua, vb - va), true);
                }
            }
            GUI.color = prev;
        }

        // ------------------------------------------------------------ text

        /// <summary>A label with a soft dark drop shadow.</summary>
        public static void ShadowText(Rect r, string text, GUIStyle st, Color c, float off)
        {
            if (st == null || string.IsNullOrEmpty(text) || c.a <= 0.002f) return;
            var old = st.normal.textColor;
            st.normal.textColor = new Color(0.01f, 0.01f, 0.04f, 0.65f * c.a);
            GUI.Label(new Rect(r.x + off, r.y + off, r.width, r.height), text, st);
            st.normal.textColor = c;
            GUI.Label(r, text, st);
            st.normal.textColor = old;
        }

        /// <summary>Ink text pressed into parchment or gold: a faint light line under dark letters.</summary>
        public static void InkText(Rect r, string text, GUIStyle st, Color c, float off)
        {
            if (st == null || string.IsNullOrEmpty(text) || c.a <= 0.002f) return;
            var old = st.normal.textColor;
            st.normal.textColor = new Color(1f, 0.97f, 0.86f, 0.45f * c.a);
            GUI.Label(new Rect(r.x, r.y + off, r.width, r.height), text, st);
            st.normal.textColor = c;
            GUI.Label(r, text, st);
            st.normal.textColor = old;
        }

        private sealed class Run
        {
            public string[] Chars;
            public float[] Widths;
            public float Total;
        }

        private static readonly Dictionary<(string, int, int), Run> _runs = new Dictionary<(string, int, int), Run>();

        // Per-character advances for letter-spaced titles, measured once per text/size/font and cached.
        private static Run GetRun(string text, GUIStyle st)
        {
            int fid = st.font != null ? st.font.GetInstanceID() : 0;
            var key = (text, st.fontSize, fid * 4 + (int)st.fontStyle);
            if (_runs.TryGetValue(key, out var run)) return run;
            if (_runs.Count > 96) _runs.Clear();
            run = new Run { Chars = new string[text.Length], Widths = new float[text.Length] };
            float pad = st.padding.horizontal;
            for (int i = 0; i < text.Length; i++)
            {
                string ch = text[i].ToString();
                run.Chars[i] = ch;
                float w = Mathf.Max(0f, st.CalcSize(Temp(ch)).x - pad);
                run.Widths[i] = w;
                run.Total += w;
            }
            _runs[key] = run;
            return run;
        }

        private static void DrawRun(Rect r, string text, Run run, GUIStyle st, float x0, float tracking, float dx, float dy, Color c)
        {
            if (c.a <= 0.002f) return;
            st.normal.textColor = c;
            if (run == null)
            {
                GUI.Label(new Rect(r.x + dx, r.y + dy, r.width, r.height), text, st);
                return;
            }
            float x = x0 + dx - st.padding.left;
            float extra = st.padding.horizontal + 4f + st.fontSize * 0.3f;
            for (int i = 0; i < run.Chars.Length; i++)
            {
                GUI.Label(new Rect(x, r.y + dy, run.Widths[i] + extra, r.height), run.Chars[i], st);
                x += run.Widths[i] + tracking;
            }
        }

        /// <summary>Gold engraved title text (letter-spaced when <paramref name="tracking"/> &gt; 0), with a glow.</summary>
        public static void TitleText(Rect r, string text, GUIStyle st, float s, float alpha, float tracking = 0f, bool glow = true)
        {
            TitleText(r, text, st, s, alpha, tracking, glow, GoldLight, Gold);
        }

        /// <summary>
        /// Engraved metal title text: a soft outer glow, a drop shadow, a dark lower bevel and a light upper
        /// bevel, the face in <paramref name="bottom"/> with its upper half in <paramref name="top"/>.
        /// The style should be centred (MiddleCenter). Tracking is extra pixels between letters.
        /// </summary>
        public static void TitleText(Rect r, string text, GUIStyle st, float s, float alpha, float tracking, bool glow, Color top, Color bottom)
        {
            if (st == null || string.IsNullOrEmpty(text) || alpha <= 0.002f) return;
            var oldAlign = st.alignment;
            var oldCol = st.normal.textColor;
            Run run = tracking > 0.01f ? GetRun(text, st) : null;
            float total = run != null ? run.Total + tracking * (run.Chars.Length - 1) : st.CalcSize(Temp(text)).x;
            float x0 = r.center.x - total * 0.5f;
            if (run != null) st.alignment = TextAnchor.MiddleLeft;

            if (glow)
                Tex(new Rect(r.center.x - total * 0.62f, r.center.y - st.fontSize * 0.85f, total * 1.24f, st.fontSize * 1.7f), GlowTexture,
                    new Color(GoldLight.r, GoldLight.g, GoldLight.b, 0.17f * alpha));

            float o = Mathf.Max(1f, 1.3f * s);
            DrawRun(r, text, run, st, x0, tracking, 2.6f * s, 3.4f * s, new Color(0.01f, 0.01f, 0.04f, 0.72f * alpha));
            DrawRun(r, text, run, st, x0, tracking, o, o, new Color(0.17f, 0.09f, 0.03f, 0.95f * alpha));
            DrawRun(r, text, run, st, x0, tracking, -o * 0.75f, -o * 0.75f, new Color(1f, 0.98f, 0.88f, 0.5f * alpha));
            DrawRun(r, text, run, st, x0, tracking, 0f, 0f, new Color(bottom.r, bottom.g, bottom.b, bottom.a * alpha));

            // The upper half of the letters in the lighter gold: a cheap two-tone metal face.
            float gx = Mathf.Min(r.x, x0 - 20f * s);
            float gw = Mathf.Max(r.xMax, x0 + total + 20f * s) - gx;
            float clipH = r.height * 0.5f - st.fontSize * 0.04f;
            if (clipH > 1f)
            {
                GUI.BeginGroup(new Rect(gx, r.y, gw, clipH));
                DrawRun(new Rect(r.x - gx, 0f, r.width, r.height), text, run, st, x0 - gx, tracking, 0f, 0f, new Color(top.r, top.g, top.b, top.a * alpha));
                GUI.EndGroup();
            }
            st.alignment = oldAlign;
            st.normal.textColor = oldCol;
        }

        // ------------------------------------------------------------ composite pieces

        /// <summary>The knotwork band thickness that suits a panel.</summary>
        public static float BandWidth(Rect r, float s) => Mathf.Clamp(Mathf.Min(r.width, r.height) * 0.09f, 10f * s, 22f * s);

        /// <summary>A soft shadow under a rect.</summary>
        public static void SoftShadow(Rect r, float s, float alpha)
        {
            float b = 26f * s;
            Sliced(new Rect(r.x - b * 0.7f, r.y - b * 0.35f, r.width + b * 1.4f, r.height + b * 1.3f), GlowTexture,
                new Vector4(32f, 32f, 32f, 32f), new Vector4(b, b, b, b), new Color(0f, 0f, 0.02f, 0.6f * alpha));
        }

        /// <summary>A soft coloured glow around a rect.</summary>
        public static void Halo(Rect r, float spread, Color c)
        {
            if (spread <= 0.5f) return;
            float b = spread * 2f;
            Sliced(Expand(r, spread), GlowTexture, new Vector4(32f, 32f, 32f, 32f), new Vector4(b, b, b, b), c);
        }

        /// <summary>
        /// The dark luxurious panel: indigo-to-teal vellum body, a gold hairline and the interlaced knotwork
        /// border with triquetra corners. <paramref name="open"/> &lt; 1 unfolds it (scale and fade).
        /// <paramref name="band"/> &lt;= 0 picks a border width to suit the size.
        /// </summary>
        public static void Panel(Rect r, float s, float alpha = 1f, float open = 1f, float band = -1f)
        {
            if (open < 1f)
            {
                open = Mathf.Clamp01(open);
                float e = 1f - (1f - open) * (1f - open) * (1f - open);
                float hh = r.height * Mathf.Lerp(0.6f, 1f, e), ww = r.width * Mathf.Lerp(0.92f, 1f, e);
                r = new Rect(r.center.x - ww * 0.5f, r.center.y - hh * 0.5f, ww, hh);
                alpha *= Mathf.Clamp01(open * 2f);
            }
            if (alpha <= 0.002f || r.width < 4f || r.height < 4f) return;
            if (band <= 0f) band = BandWidth(r, s);
            SoftShadow(r, s, alpha);
            Tex(Inset(r, band * 0.4f), PanelTexture, new Color(1f, 1f, 1f, alpha), 4f * s);
            Outline(Inset(r, band + 5f * s), new Color(Gold.r, Gold.g, Gold.b, 0.32f * alpha), Mathf.Max(1f, 1.2f * s), 3f * s);
            KnotFrame(r, band, alpha);
        }

        /// <summary>The interlaced knotwork border (tiled along each edge) with corner medallions.</summary>
        public static void KnotFrame(Rect r, float band, float alpha)
        {
            if (alpha <= 0.002f || band <= 0.5f) return;
            var w = new Color(1f, 1f, 1f, alpha);
            float lenH = r.width - 2f * band, lenV = r.height - 2f * band;
            if (lenH > 0.5f)
            {
                float n = Mathf.Max(1f, Mathf.Round(lenH / (band * 2f)));
                TexUV(new Rect(r.x + band, r.y, lenH, band), BandHTexture, new Rect(0f, 0f, n, 1f), w);
                TexUV(new Rect(r.x + band, r.yMax - band, lenH, band), BandHTexture, new Rect(0f, 0f, n, 1f), w);
            }
            if (lenV > 0.5f)
            {
                float n = Mathf.Max(1f, Mathf.Round(lenV / (band * 2f)));
                TexUV(new Rect(r.x, r.y + band, band, lenV), BandVTexture, new Rect(0f, 0f, 1f, n), w);
                TexUV(new Rect(r.xMax - band, r.y + band, band, lenV), BandVTexture, new Rect(0f, 0f, 1f, n), w);
            }
            float m = band * 1.95f, h = band * 0.5f;
            Medallion(new Rect(r.x + h - m * 0.5f, r.y + h - m * 0.5f, m, m), alpha);
            Medallion(new Rect(r.xMax - h - m * 0.5f, r.y + h - m * 0.5f, m, m), alpha);
            Medallion(new Rect(r.x + h - m * 0.5f, r.yMax - h - m * 0.5f, m, m), alpha);
            Medallion(new Rect(r.xMax - h - m * 0.5f, r.yMax - h - m * 0.5f, m, m), alpha);
        }

        /// <summary>Warm parchment with fibres and darkened edges, double gold rules and small corner knots.</summary>
        public static void ParchmentPanel(Rect r, float s, float alpha = 1f, bool corners = true)
        {
            if (alpha <= 0.002f || r.width < 4f || r.height < 4f) return;
            SoftShadow(r, s, alpha * 0.9f);
            Tex(r, ParchmentTexture, new Color(1f, 1f, 1f, alpha), 10f * s);
            Outline(Inset(r, 7f * s), new Color(GoldDeep.r, GoldDeep.g, GoldDeep.b, 0.95f * alpha), Mathf.Max(1f, 2.4f * s), 6f * s);
            Outline(Inset(r, 12.5f * s), new Color(GoldDeep.r, GoldDeep.g, GoldDeep.b, 0.6f * alpha), Mathf.Max(1f, 1.1f * s), 4f * s);
            if (!corners) return;
            float m = Mathf.Min(36f * s, Mathf.Min(r.width, r.height) * 0.3f), k = 8f * s;
            Medallion(new Rect(r.x + k - m * 0.5f + m * 0.2f, r.y + k - m * 0.5f + m * 0.2f, m, m), alpha);
            Medallion(new Rect(r.xMax - k - m * 0.5f - m * 0.2f, r.y + k - m * 0.5f + m * 0.2f, m, m), alpha);
            Medallion(new Rect(r.x + k - m * 0.5f + m * 0.2f, r.yMax - k - m * 0.5f - m * 0.2f, m, m), alpha);
            Medallion(new Rect(r.xMax - k - m * 0.5f - m * 0.2f, r.yMax - k - m * 0.5f - m * 0.2f, m, m), alpha);
        }

        /// <summary>An enamel plaque with a gold rule (buttons, prompts, HUD pills).</summary>
        public static void Plate(Rect r, CelticPlate kind, float s, float alpha)
        {
            float b = Mathf.Min(18f * s, Mathf.Min(r.height * 0.5f, r.width * 0.5f));
            Sliced(r, PlateTexture(kind), new Vector4(20f, 20f, 20f, 20f), new Vector4(b, b, b, b), new Color(1f, 1f, 1f, alpha));
        }

        /// <summary>A gold swallowtail ribbon banner. Its tails take <see cref="RibbonTail"/> of each end.</summary>
        public static void Ribbon(Rect r, float alpha)
        {
            float b = RibbonTail(r.height);
            Sliced(r, RibbonTexture, new Vector4(28f, 28f, 0f, 0f), new Vector4(b, b, 0f, 0f), new Color(1f, 1f, 1f, alpha));
        }

        /// <summary>Screen width of one ribbon tail for a ribbon of this height.</summary>
        public static float RibbonTail(float height) => height * (28f / 48f);

        /// <summary>The bronze astrolabe strip behind the compass.</summary>
        public static void CompassStrip(Rect r, float alpha)
        {
            float b = r.height * 0.5f;
            Sliced(r, StripTexture, new Vector4(32f, 32f, 0f, 0f), new Vector4(b, b, 0f, 0f), new Color(1f, 1f, 1f, alpha));
        }

        /// <summary>A bronze dial (the wind gauge face).</summary>
        public static void Dial(Rect r, float alpha) => Tex(r, DialTexture, new Color(1f, 1f, 1f, alpha));

        /// <summary>A gold triquetra medallion.</summary>
        public static void Medallion(Rect r, float alpha) => Tex(r, MedallionTexture, new Color(1f, 1f, 1f, alpha));

        /// <summary>A triskele whirl, rotated by <paramref name="degrees"/>.</summary>
        public static void Triskele(Rect r, float degrees, Color c)
        {
            if (Mathf.Abs(degrees) < 0.01f) { Tex(r, TriskeleTexture, c); return; }
            var mat = GUI.matrix;
            GUIUtility.RotateAroundPivot(degrees, r.center);
            Tex(r, TriskeleTexture, c);
            GUI.matrix = mat;
        }

        /// <summary>A small gold lozenge (end caps, bullets).</summary>
        public static void Diamond(Vector2 c, float size, float alpha)
        {
            var mat = GUI.matrix;
            GUIUtility.RotateAroundPivot(45f, c);
            float k = size * 0.7071f, o = Mathf.Max(1f, size * 0.14f);
            Round(new Rect(c.x - k * 0.5f - o, c.y - k * 0.5f - o, k + 2f * o, k + 2f * o), new Color(Ink.r, Ink.g, Ink.b, 0.9f * alpha), k * 0.2f);
            Round(new Rect(c.x - k * 0.5f, c.y - k * 0.5f, k, k), new Color(Gold.r, Gold.g, Gold.b, alpha), k * 0.15f);
            Round(new Rect(c.x - k * 0.5f, c.y - k * 0.5f, k * 0.5f, k * 0.5f), new Color(GoldLight.r, GoldLight.g, GoldLight.b, 0.8f * alpha), k * 0.1f);
            GUI.matrix = mat;
        }

        /// <summary>An ornamental divider: a twisted gold cord either side of a triskele, lozenge ends.</summary>
        public static void Divider(float cx, float cy, float width, float s, float alpha)
        {
            if (alpha <= 0.002f || width < 24f * s) return;
            float ch = 12f * s, m = 28f * s, gap = 3f * s, tip = 8f * s;
            float seg = width * 0.5f - m * 0.5f - gap - tip;
            var w = new Color(1f, 1f, 1f, alpha);
            if (seg > 2f)
            {
                float n = Mathf.Max(1f, Mathf.Round(seg / (ch * (64f / 24f))));
                TexUV(new Rect(cx - m * 0.5f - gap - seg, cy - ch * 0.5f, seg, ch), CordTexture, new Rect(0f, 0f, n, 1f), w);
                TexUV(new Rect(cx + m * 0.5f + gap, cy - ch * 0.5f, seg, ch), CordTexture, new Rect(0f, 0f, n, 1f), w);
                Diamond(new Vector2(cx - m * 0.5f - gap - seg - tip * 0.45f, cy), tip, alpha);
                Diamond(new Vector2(cx + m * 0.5f + gap + seg + tip * 0.45f, cy), tip, alpha);
            }
            Tex(new Rect(cx - m, cy - m, m * 2f, m * 2f), GlowTexture, new Color(GoldLight.r, GoldLight.g, GoldLight.b, 0.2f * alpha));
            Tex(new Rect(cx - m * 0.5f, cy - m * 0.5f, m, m), TriskeleTexture, w);
        }

        public static Color GemColor(CelticGem g) => g == CelticGem.Emerald ? Emerald : g == CelticGem.Ruby ? Ruby : Sapphire;

        /// <summary>A cut gem in a gold bezel; <paramref name="glow"/> (0..1) adds a coloured halo.</summary>
        public static void Gem(Rect r, CelticGem g, float alpha, float glow = 0f) => Gem(r, g, new Color(1f, 1f, 1f, alpha), glow);

        /// <summary>A gem with a tint (e.g. greyed for "off").</summary>
        public static void Gem(Rect r, CelticGem g, Color tint, float glow)
        {
            if (glow > 0.01f)
            {
                Color gc = GemColor(g);
                Tex(Expand(r, r.width * 0.65f), GlowTexture, new Color(gc.r, gc.g, gc.b, Mathf.Clamp01(glow) * 0.75f * tint.a));
            }
            Tex(r, GemTexture(g), tint);
        }

        /// <summary>
        /// A Celtic-knot heart: a dark socket, the ruby fill revealed left to right by <paramref name="fill01"/>,
        /// and the twisted gold rim on top.
        /// </summary>
        public static void Heart(Rect r, float fill01, float alpha)
        {
            Tex(r, HeartFillTexture, new Color(0.22f, 0.06f, 0.09f, 0.92f * alpha));
            float f = Mathf.Clamp01(fill01);
            if (f > 0.001f && f < 0.999f) f = Mathf.Lerp(0.04f, 0.96f, f); // the heart spans ~4%..96% of its texture
            if (f > 0.001f)
                TexUV(new Rect(r.x, r.y, r.width * f, r.height), HeartFillTexture, new Rect(0f, 0f, f, 1f), new Color(1f, 1f, 1f, alpha));
            Tex(r, HeartRimTexture, new Color(1f, 1f, 1f, alpha));
        }

        /// <summary>A soft gold sheen sweeping across a rect; <paramref name="phase"/> runs 0..1.6 (it rests past 1).</summary>
        public static void Shimmer(Rect r, float phase, float alpha)
        {
            float t = Mathf.Repeat(phase, 1.6f);
            if (t > 1f || alpha <= 0.002f) return;
            float sw = Mathf.Max(r.height * 1.5f, 24f);
            float xs = r.x - sw + (r.width + sw) * t;
            float x0 = Mathf.Max(r.x, xs), x1 = Mathf.Min(r.xMax, xs + sw);
            if (x1 <= x0) return;
            float u0 = (x0 - xs) / sw, u1 = (x1 - xs) / sw;
            TexUV(new Rect(x0, r.y, x1 - x0, r.height), ShimmerTexture, new Rect(u0, 0f, u1 - u0, 1f), new Color(GoldLight.r, GoldLight.g, GoldLight.b, alpha));
        }

        /// <summary>
        /// A round bronze coin with the key's letter engraved (a pill-shaped coin for longer names such as
        /// "Space"). <paramref name="fontPx"/> is the letter size; it shrinks to fit.
        /// </summary>
        public static void KeyCoin(Rect r, string text, float alpha, int fontPx)
        {
            EnsureStyles();
            var w = new Color(1f, 1f, 1f, alpha);
            if (r.width <= r.height * 1.12f)
            {
                float d = r.height;
                Tex(new Rect(r.center.x - d * 0.5f, r.y, d, d), CoinTexture, w);
            }
            else Sliced(r, CoinTexture, new Vector4(32f, 32f, 0f, 0f), new Vector4(r.height * 0.5f, r.height * 0.5f, 0f, 0f), w);
            if (string.IsNullOrEmpty(text)) return;
            _key.fontSize = Mathf.Max(8, fontPx);
            FitWidth(_key, text, Mathf.Max(r.width, r.height) - r.height * 0.42f, 8);
            InkText(r, text, _key, new Color(0.20f, 0.11f, 0.04f, alpha), Mathf.Max(1f, r.height * 0.035f));
        }

        /// <summary>Height of one button-prompt row (follows the text-size setting).</summary>
        public static float PromptRowHeight(float s) => 50f * s * SoftScale(0.5f);

        private static void SetPromptFonts(float s)
        {
            float k = SoftScale(0.5f);
            _key.fontSize = FontPx(CelticFont.HeadingBold, 20f * s * k, 9);
            _plaque.fontSize = FontPx(CelticFont.Heading, 24f * s * k, 10);
        }

        /// <summary>The width a <see cref="PromptBadge"/> would take.</summary>
        public static float MeasurePrompt(string keyText, string label, float s)
        {
            EnsureStyles();
            SetPromptFonts(s);
            float h = PromptRowHeight(s), pad = 6f * s, kh = h - 2f * pad;
            float keyW = Mathf.Max(kh, _key.CalcSize(Temp(keyText)).x + kh * 0.55f);
            float lw = _plaque.CalcSize(Temp(label)).x;
            return pad + keyW + 14f * s + lw + 26f * s;
        }

        /// <summary>
        /// A button prompt: an enamel plaque ending at <paramref name="right"/> with a bronze key coin and the
        /// action in Cinzel. <paramref name="pop"/> scales it about its centre. Returns the drawn width.
        /// </summary>
        public static float PromptBadge(float right, float y, string keyText, string label, bool urgent, float alpha, float pop, float s)
        {
            if (alpha <= 0.002f) return 0f;
            EnsureStyles();
            SetPromptFonts(s);
            float h = PromptRowHeight(s), pad = 6f * s, kh = h - 2f * pad;
            float keyW = Mathf.Max(kh, _key.CalcSize(Temp(keyText)).x + kh * 0.55f);
            float lw = _plaque.CalcSize(Temp(label)).x;
            float w = pad + keyW + 14f * s + lw + 26f * s;
            float hh = h * pop, ww = w * pop;
            var r = new Rect(right - ww, y - (hh - h) * 0.5f, ww, hh);
            if (urgent)
            {
                float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 6f);
                Halo(r, 9f * s, new Color(Gold.r, Gold.g, Gold.b, (0.25f + 0.3f * pulse) * alpha));
            }
            Plate(r, urgent ? CelticPlate.Urgent : CelticPlate.Normal, s, 0.94f * alpha);
            var keyR = new Rect(r.x + pad * pop, r.y + pad * pop, keyW * pop, kh * pop);
            KeyCoin(keyR, keyText, alpha, Mathf.RoundToInt(_key.fontSize * pop));
            SetPromptFonts(s); // KeyCoin may have shrunk the shared key style
            var lr = new Rect(keyR.xMax + 14f * s, r.y, lw + 12f * s, r.height);
            ShadowText(lr, label, _plaque, urgent ? new Color(GoldLight.r, GoldLight.g, GoldLight.b, alpha) : new Color(Cream.r, Cream.g, Cream.b, alpha), Mathf.Max(1f, 2f * s));
            return ww;
        }

        // ------------------------------------------------------------ textures (lazy, cached)

        private static Texture2D _panelTex, _parchTex, _bandH, _bandV, _cord, _medal, _dial, _triskele, _glow, _shimmer;
        private static Texture2D _coin, _ribbon, _strip, _heartRim, _heartFill;
        private static Texture2D _gemS, _gemE, _gemR, _plateN, _plateA, _plateF, _plateU;

        public static Texture2D PanelTexture => _panelTex != null ? _panelTex : (_panelTex = MakePanel(256));
        public static Texture2D ParchmentTexture => _parchTex != null ? _parchTex : (_parchTex = MakeParchment(256));
        public static Texture2D BandHTexture { get { if (_bandH == null || _bandV == null) MakeBands(); return _bandH; } }
        public static Texture2D BandVTexture { get { if (_bandH == null || _bandV == null) MakeBands(); return _bandV; } }
        public static Texture2D CordTexture => _cord != null ? _cord : (_cord = Build("Celtic Cord", 64, 24, KnotStripPixels(64, 24, false), true, TextureWrapMode.Repeat, TextureWrapMode.Clamp));
        public static Texture2D MedallionTexture => _medal != null ? _medal : (_medal = MakeMedallion("Celtic Medallion", 96, true, false));
        public static Texture2D DialTexture => _dial != null ? _dial : (_dial = MakeMedallion("Celtic Dial", 128, false, true));
        public static Texture2D TriskeleTexture => _triskele != null ? _triskele : (_triskele = MakeTriskele(64));
        public static Texture2D GlowTexture => _glow != null ? _glow : (_glow = MakeGlow(64));
        public static Texture2D ShimmerTexture => _shimmer != null ? _shimmer : (_shimmer = MakeShimmer(64));
        public static Texture2D CoinTexture => _coin != null ? _coin : (_coin = MakeCoin(64));
        public static Texture2D RibbonTexture => _ribbon != null ? _ribbon : (_ribbon = MakeRibbon(128, 48));
        public static Texture2D StripTexture => _strip != null ? _strip : (_strip = MakeStrip(128, 64));
        public static Texture2D HeartRimTexture { get { if (_heartRim == null || _heartFill == null) MakeHeart(64); return _heartRim; } }
        public static Texture2D HeartFillTexture { get { if (_heartRim == null || _heartFill == null) MakeHeart(64); return _heartFill; } }

        public static Texture2D GemTexture(CelticGem g)
        {
            switch (g)
            {
                case CelticGem.Emerald: return _gemE != null ? _gemE : (_gemE = MakeGem("Celtic Emerald", 64, Emerald));
                case CelticGem.Ruby: return _gemR != null ? _gemR : (_gemR = MakeGem("Celtic Ruby", 64, Ruby));
                default: return _gemS != null ? _gemS : (_gemS = MakeGem("Celtic Sapphire", 64, Sapphire));
            }
        }

        public static Texture2D PlateTexture(CelticPlate k)
        {
            switch (k)
            {
                case CelticPlate.Accent:
                    return _plateA != null ? _plateA : (_plateA = MakePlate("Celtic Plate Accent", new Color(0.08f, 0.31f, 0.35f), new Color(0.02f, 0.13f, 0.17f)));
                case CelticPlate.Focus:
                    return _plateF != null ? _plateF : (_plateF = MakePlate("Celtic Plate Focus", new Color(0.20f, 0.27f, 0.47f), new Color(0.08f, 0.13f, 0.27f)));
                case CelticPlate.Urgent:
                    return _plateU != null ? _plateU : (_plateU = MakePlate("Celtic Plate Urgent", new Color(0.46f, 0.11f, 0.20f), new Color(0.22f, 0.04f, 0.10f)));
                default:
                    return _plateN != null ? _plateN : (_plateN = MakePlate("Celtic Plate", new Color(0.11f, 0.15f, 0.30f), new Color(0.04f, 0.07f, 0.16f)));
            }
        }

        // ------------------------------------------------------------ generation helpers

        private static Texture2D Build(string name, int w, int h, Color[] px, bool mips, TextureWrapMode wu, TextureWrapMode wv)
        {
            var t = new Texture2D(w, h, TextureFormat.RGBA32, mips)
            {
                name = name,
                hideFlags = HideFlags.DontSave,
                wrapModeU = wu,
                wrapModeV = wv,
                filterMode = mips ? FilterMode.Trilinear : FilterMode.Bilinear,
            };
            t.SetPixels(px);
            t.Apply(mips, true);
            return t;
        }

        // Coverage of an edge: e = signed distance inside (same units as aa).
        private static float Cov(float e, float aa) => Mathf.Clamp01(e / aa + 0.5f);

        private static float Smooth(float e0, float e1, float x)
        {
            float t = Mathf.Clamp01((x - e0) / (e1 - e0));
            return t * t * (3f - 2f * t);
        }

        // "src over dst" with straight (non-premultiplied) alpha.
        private static Color Over(Color dst, Color src, float cov)
        {
            float sa = src.a * cov;
            if (sa <= 0.0001f) return dst;
            float k = dst.a * (1f - sa);
            float oa = sa + k;
            if (oa <= 0.00001f) return Clear;
            return new Color((src.r * sa + dst.r * k) / oa, (src.g * sa + dst.g * k) / oa, (src.b * sa + dst.b * k) / oa, oa);
        }

        private static float Hash(int x, int y)
        {
            uint h = (uint)x * 374761393u + (uint)y * 668265263u;
            h = (h ^ (h >> 13)) * 1274126177u;
            h ^= h >> 16;
            return (h & 0xFFFFFFu) / 16777215f;
        }

        private static float Fbm(float x, float y, int oct)
        {
            float sum = 0f, amp = 0.5f, norm = 0f;
            for (int i = 0; i < oct; i++)
            {
                sum += Mathf.PerlinNoise(x, y) * amp;
                norm += amp;
                x = x * 2.03f + 17.1f;
                y = y * 2.03f + 9.3f;
                amp *= 0.5f;
            }
            return sum / norm;
        }

        private static float WrapPi(float a) => Mathf.Repeat(a + Mathf.PI, Mathf.PI * 2f) - Mathf.PI;

        private static Color Gray(Color c, float k) => new Color(c.r * k, c.g * k, c.b * k, c.a);

        // ------------------------------------------------------------ generators

        private static Texture2D MakePanel(int n)
        {
            var px = new Color[n * n];
            Color top = new Color(0.075f, 0.085f, 0.215f), bottom = new Color(0.035f, 0.165f, 0.205f);
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float u = (x + 0.5f) / n, v = (y + 0.5f) / n;
                    Color c = Color.Lerp(bottom, top, Smooth(0f, 1f, v * 0.85f + u * 0.15f));
                    float cloud = Fbm(u * 5f + 3.1f, v * 5f + 7.7f, 4) - 0.5f;
                    float fibre = Mathf.PerlinNoise(u * 70f + 11f, v * 9f + 5f) - 0.5f;
                    float grain = Hash(x, y) - 0.5f;
                    float k = 1f + cloud * 0.24f + fibre * 0.07f + grain * 0.035f;
                    float dx = u * 2f - 1f, dy = v * 2f - 1f;
                    float vig = Smooth(0.35f, 1.3f, Mathf.Sqrt(dx * dx * 0.8f + dy * dy * 1.1f));
                    k *= 1f - vig * 0.55f;
                    float glow = Mathf.Exp(-(dx * dx * 2.2f + (dy - 0.45f) * (dy - 0.45f) * 5f)) * 0.06f; // a faint sea-glow up top
                    px[y * n + x] = new Color(c.r * k + glow * 0.5f, c.g * k + glow * 0.8f, c.b * k + glow, 1f);
                }
            return Build("Celtic Panel", n, n, px, false, TextureWrapMode.Clamp, TextureWrapMode.Clamp);
        }

        private static Texture2D MakeParchment(int n)
        {
            var px = new Color[n * n];
            Color baseCol = new Color(0.95f, 0.89f, 0.75f), stain = new Color(0.82f, 0.69f, 0.48f), burnt = new Color(0.52f, 0.36f, 0.19f);
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float u = (x + 0.5f) / n, v = (y + 0.5f) / n;
                    float blot = Fbm(u * 4f + 1.3f, v * 4f + 2.1f, 4);
                    float fib = Mathf.PerlinNoise(u * 6f + 2f, v * 110f) * 0.6f + Mathf.PerlinNoise(u * 140f, v * 7f + 3f) * 0.4f;
                    Color c = Color.Lerp(baseCol, stain, Mathf.Clamp01((blot - 0.45f) * 1.7f));
                    float k = 0.97f + (fib - 0.5f) * 0.11f + (Hash(x, y) - 0.5f) * 0.045f;
                    c = Gray(c, k);
                    float ex = Mathf.Abs(u * 2f - 1f), ey = Mathf.Abs(v * 2f - 1f);
                    float ed = Mathf.Max(ex, ey) + (Fbm(u * 9f + 5f, v * 9f + 1f, 3) - 0.5f) * 0.14f;
                    float burn = Smooth(0.74f, 1.03f, ed);
                    c = Color.Lerp(c, burnt, burn * 0.75f);
                    float soft = Smooth(0.2f, 1.4f, Mathf.Sqrt(ex * ex + ey * ey));
                    c = Gray(c, 1f - soft * 0.12f);
                    c.a = 1f;
                    px[y * n + x] = c;
                }
            return Build("Celtic Parchment", n, n, px, false, TextureWrapMode.Clamp, TextureWrapMode.Clamp);
        }

        private static void MakeBands()
        {
            const int W = 96, H = 48;
            var px = KnotStripPixels(W, H, true);
            if (_bandH != null) UnityEngine.Object.Destroy(_bandH);
            if (_bandV != null) UnityEngine.Object.Destroy(_bandV);
            _bandH = Build("Celtic Knot Band H", W, H, px, true, TextureWrapMode.Repeat, TextureWrapMode.Clamp);
            // The same band turned on its side for the left and right edges.
            var pv = new Color[W * H];
            for (int row = 0; row < H; row++)
                for (int col = 0; col < W; col++)
                    pv[col * H + row] = px[row * W + col];
            _bandV = Build("Celtic Knot Band V", H, W, pv, true, TextureWrapMode.Clamp, TextureWrapMode.Repeat);
        }

        // Paints one strand of interlace: a dark outline, then a gold tube.
        private static Color Strand(Color c, float d, float hw, float ow)
        {
            if (d > hw + ow + 1f) return c;
            c = Over(c, Ink, Cov(hw + ow - d, 1f));
            float t = Mathf.Clamp01(d / hw);
            float tube = Mathf.Sqrt(Mathf.Max(0f, 1f - t * t));
            Color g = Color.Lerp(GoldDeep, GoldLight, tube * 0.9f);
            if (tube > 0.9f) g = Color.Lerp(g, new Color(1f, 0.97f, 0.85f), (tube - 0.9f) * 4f);
            return Over(c, g, Cov(hw - d, 1f));
        }

        /// <summary>
        /// One seamless period of a two-strand over-under interlace (horizontal). With
        /// <paramref name="channel"/> it sits in a dark channel between two gold rules (the frame band);
        /// without, it is just the twisted cord on transparent (the divider).
        /// </summary>
        private static Color[] KnotStripPixels(int W, int H, bool channel)
        {
            var px = new Color[W * H];
            float amp = (channel ? 0.17f : 0.21f) * H;
            float hw = (channel ? 0.085f : 0.12f) * H;
            float ow = Mathf.Max(1.2f, (channel ? 0.035f : 0.05f) * H);
            float k2 = 2f * Mathf.PI / W;
            float mid = H * 0.5f;
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    float fx = x + 0.5f, fy = y + 0.5f;
                    Color c = Clear;
                    if (channel)
                    {
                        float v = fy / H;
                        float chan = Mathf.Min(v - 0.11f, 0.89f - v) * H;
                        Color chanCol = Color.Lerp(new Color(0.03f, 0.04f, 0.10f), new Color(0.05f, 0.10f, 0.15f), 0.5f + 0.5f * Mathf.Cos((v - 0.5f) * Mathf.PI));
                        chanCol.a = 0.97f;
                        c = Over(c, chanCol, Cov(chan, 1f));
                        for (int i = 0; i < 2; i++)
                        {
                            float rc = (i == 0 ? 0.062f : 0.938f) * H;
                            float d = Mathf.Abs(fy - rc);
                            float rw = 0.048f * H;
                            c = Over(c, Ink, Cov(rw + ow - d, 1f));
                            float t = Mathf.Clamp01(1f - d / rw);
                            c = Over(c, Color.Lerp(GoldDeep, GoldLight, t * t), Cov(rw - d, 1f));
                        }
                    }
                    float sn = Mathf.Sin(fx * k2), cs = Mathf.Cos(fx * k2);
                    float slope = amp * k2 * cs;
                    float norm = Mathf.Sqrt(1f + slope * slope);
                    float da = Mathf.Abs(fy - (mid + amp * sn)) / norm;
                    float db = Mathf.Abs(fy - (mid - amp * sn)) / norm;
                    // Strands cross every half period; which one passes over alternates.
                    int cross = Mathf.RoundToInt(fx / (W * 0.5f));
                    bool aTop = (cross & 1) == 0;
                    c = Strand(c, aTop ? db : da, hw, ow);
                    c = Strand(c, aTop ? da : db, hw, ow);
                    px[y * W + x] = c;
                }
            return px;
        }

        private static Texture2D MakeMedallion(string name, int n, bool knot, bool ticks)
        {
            var px = new Color[n * n];
            float aa = 2f / n;
            var light = new Vector2(-0.6f, 0.8f);
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float qx = (x + 0.5f) / n * 2f - 1f, qy = (y + 0.5f) / n * 2f - 1f;
                    float r = Mathf.Sqrt(qx * qx + qy * qy);
                    float th = Mathf.Atan2(qy, qx);
                    Color c = Over(Clear, Ink, Cov(0.98f - r, aa));
                    // The gold ring, beaded.
                    float dr = Mathf.Abs(r - 0.825f), rhw = 0.095f;
                    float tube = Mathf.Sqrt(Mathf.Max(0f, 1f - (dr / rhw) * (dr / rhw)));
                    float lit = r > 0.001f ? 0.5f + 0.5f * (qx * light.x + qy * light.y) / r : 0.5f;
                    float bead = Mathf.Clamp01((Mathf.Cos(th * 16f) - 0.55f) * 2.2f) * tube;
                    Color ring = Color.Lerp(Gray(GoldDeep, 0.9f), GoldLight, Mathf.Clamp01(tube * 0.6f + lit * 0.35f + bead * 0.25f));
                    c = Over(c, ring, Cov(rhw - dr, aa));
                    // The deep sea-blue well.
                    Color well = Color.Lerp(new Color(0.06f, 0.20f, 0.26f), new Color(0.03f, 0.04f, 0.13f), Mathf.Clamp01(r / 0.7f));
                    c = Over(c, well, Cov(0.70f - r, aa));
                    if (knot)
                    {
                        for (int i = 0; i < 3; i++)
                        {
                            float ai = Mathf.PI * 0.5f + i * Mathf.PI * 2f / 3f;
                            float cx = Mathf.Cos(ai) * 0.21f, cy = Mathf.Sin(ai) * 0.21f;
                            float di = Mathf.Abs(Mathf.Sqrt((qx - cx) * (qx - cx) + (qy - cy) * (qy - cy)) - 0.33f);
                            if (di > 0.12f) continue;
                            bool inOther = false;
                            for (int j = 0; j < 3; j++)
                            {
                                if (j == i) continue;
                                float aj = Mathf.PI * 0.5f + j * Mathf.PI * 2f / 3f;
                                float jx = Mathf.Cos(aj) * 0.21f, jy = Mathf.Sin(aj) * 0.21f;
                                if ((qx - jx) * (qx - jx) + (qy - jy) * (qy - jy) < 0.35f * 0.35f) inOther = true;
                            }
                            if (!inOther) continue;
                            c = Over(c, Ink, Cov(0.085f - di, aa));
                            float t = Mathf.Clamp01(di / 0.05f);
                            c = Over(c, Color.Lerp(GoldDeep, GoldLight, Mathf.Sqrt(Mathf.Max(0f, 1f - t * t))), Cov(0.05f - di, aa));
                        }
                    }
                    if (ticks && r > 0.46f && r < 0.69f)
                    {
                        float step = Mathf.PI * 2f / 16f;
                        float near = Mathf.Round(th / step) * step;
                        int idx = Mathf.RoundToInt(th / step);
                        bool major = (idx & 3) == 0;
                        if (major || r > 0.56f)
                        {
                            float d = Mathf.Abs(WrapPi(th - near)) * r;
                            float hw = major ? 0.022f : 0.013f;
                            c = Over(c, new Color(GoldLight.r, GoldLight.g, GoldLight.b, major ? 0.95f : 0.6f), Cov(hw - d, aa) * Cov(0.68f - r, aa));
                        }
                    }
                    px[y * n + x] = c;
                }
            return Build(name, n, n, px, true, TextureWrapMode.Clamp, TextureWrapMode.Clamp);
        }

        private static Texture2D MakeTriskele(int n)
        {
            var px = new Color[n * n];
            float aa = 2f / n;
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float qx = (x + 0.5f) / n * 2f - 1f, qy = (y + 0.5f) / n * 2f - 1f;
                    float r = Mathf.Sqrt(qx * qx + qy * qy);
                    float th = Mathf.Atan2(qy, qx);
                    float best = 10f;
                    for (int k = 0; k < 3; k++)
                    {
                        float target = k * Mathf.PI * 2f / 3f + 4.2f * r;
                        float d = Mathf.Abs(WrapPi(th - target)) * Mathf.Max(r, 0.12f);
                        if (d < best) best = d;
                    }
                    float hw = Mathf.Lerp(0.05f, 0.13f, Mathf.Clamp01(r));
                    float armEnd = 0.84f - r;
                    float ringD = Mathf.Abs(r - 0.91f);
                    float outline = Mathf.Max(Mathf.Max(Cov(hw + 0.05f - best, aa) * Cov(armEnd + 0.05f, aa), Cov(0.21f - r, aa)), Cov(0.095f - ringD, aa));
                    float body = Mathf.Max(Mathf.Max(Cov(hw - best, aa) * Cov(armEnd, aa), Cov(0.16f - r, aa)), Cov(0.05f - ringD, aa));
                    Color c = Over(Clear, Ink, outline);
                    Color g = Color.Lerp(GoldLight, GoldDeep, Mathf.Clamp01(r * 0.9f));
                    c = Over(c, g, body);
                    px[y * n + x] = c;
                }
            return Build("Celtic Triskele", n, n, px, true, TextureWrapMode.Clamp, TextureWrapMode.Clamp);
        }

        private static Texture2D MakeGlow(int n)
        {
            var px = new Color[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float qx = (x + 0.5f) / n * 2f - 1f, qy = (y + 0.5f) / n * 2f - 1f;
                    float t = Mathf.Clamp01(1f - Mathf.Sqrt(qx * qx + qy * qy));
                    t = t * t * (3f - 2f * t);
                    px[y * n + x] = new Color(1f, 1f, 1f, t * t);
                }
            return Build("Celtic Glow", n, n, px, false, TextureWrapMode.Clamp, TextureWrapMode.Clamp);
        }

        private static Texture2D MakeShimmer(int n)
        {
            const int h = 4;
            var px = new Color[n * h];
            for (int x = 0; x < n; x++)
            {
                float u = (x + 0.5f) / n;
                float sn = Mathf.Sin(u * Mathf.PI);
                for (int y = 0; y < h; y++) px[y * n + x] = new Color(1f, 1f, 1f, sn * sn * 0.85f);
            }
            return Build("Celtic Shimmer", n, h, px, false, TextureWrapMode.Clamp, TextureWrapMode.Clamp);
        }

        private static readonly float[] Facets = { 1f, 0.78f, 0.93f, 0.68f, 0.86f, 0.62f, 0.9f, 0.74f };

        private static Texture2D MakeGem(string name, int n, Color baseCol)
        {
            var px = new Color[n * n];
            float aa = 2f / n;
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float qx = (x + 0.5f) / n * 2f - 1f, qy = (y + 0.5f) / n * 2f - 1f;
                    float r = Mathf.Sqrt(qx * qx + qy * qy);
                    float th = Mathf.Atan2(qy, qx);
                    Color c = Over(Clear, Ink, Cov(0.98f - r, aa));
                    float dr = Mathf.Abs(r - 0.865f), bhw = 0.07f;
                    float tube = Mathf.Sqrt(Mathf.Max(0f, 1f - (dr / bhw) * (dr / bhw)));
                    float lit = r > 0.001f ? 0.5f + 0.5f * (-0.6f * qx + 0.8f * qy) / r : 0.5f;
                    c = Over(c, Color.Lerp(GoldDeep, GoldLight, Mathf.Clamp01(tube * 0.6f + lit * 0.4f)), Cov(bhw - dr, aa));
                    // The stone: eight facets around a flat table, lit from the upper left.
                    int sector = Mathf.FloorToInt(Mathf.Repeat(th + Mathf.PI / 8f, Mathf.PI * 2f) / (Mathf.PI / 4f)) & 7;
                    float shade = r < 0.36f ? 1.06f : Facets[sector];
                    float light = Mathf.Clamp01(0.5f + 0.5f * (-0.55f * qx + 0.75f * qy) / 0.78f);
                    float k = Mathf.Lerp(0.32f, 1.3f, light * 0.55f + shade * 0.45f);
                    k *= Mathf.Lerp(1f, 0.6f, Smooth(0.5f, 0.78f, r));
                    Color g = new Color(baseCol.r * k, baseCol.g * k, baseCol.b * k, 1f);
                    float sx = qx + 0.28f, sy = qy - 0.34f;
                    float spec = Mathf.Clamp01(1f - Mathf.Sqrt(sx * sx + sy * sy) / 0.17f);
                    g = Color.Lerp(g, Color.white, spec * spec * 0.9f);
                    float s2x = qx - 0.3f, s2y = qy + 0.28f;
                    float spec2 = Mathf.Clamp01(1f - Mathf.Sqrt(s2x * s2x + s2y * s2y) / 0.08f);
                    g = Color.Lerp(g, Color.white, spec2 * 0.5f);
                    g.a = 1f;
                    c = Over(c, g, Cov(0.78f - r, aa));
                    px[y * n + x] = c;
                }
            return Build(name, n, n, px, true, TextureWrapMode.Clamp, TextureWrapMode.Clamp);
        }

        // The classic heart curve: inside where F <= 0.
        private static float HeartF(float x, float y)
        {
            float a = x * x + y * y - 1f;
            return a * a * a - x * x * y * y * y;
        }

        // The scale at which the heart's edge passes through (x, y): < 1 inside, > 1 outside.
        private static float HeartSigma(float x, float y)
        {
            float lo = 0.05f, hi = 2f;
            if (HeartF(x / hi, y / hi) > 0f) return hi;
            for (int i = 0; i < 14; i++)
            {
                float m = (lo + hi) * 0.5f;
                if (HeartF(x / m, y / m) <= 0f) hi = m; else lo = m;
            }
            return hi;
        }

        private static void MakeHeart(int n)
        {
            var rim = new Color[n * n];
            var fill = new Color[n * n];
            const int ss = 3;
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float rr = 0f, rg = 0f, rb = 0f, ra = 0f, fr = 0f, fg = 0f, fb = 0f, fa = 0f;
                    for (int sy = 0; sy < ss; sy++)
                        for (int sx = 0; sx < ss; sx++)
                        {
                            float qx = (x + (sx + 0.5f) / ss) / n * 2f - 1f, qy = (y + (sy + 0.5f) / ss) / n * 2f - 1f;
                            float hx = qx * 1.22f, hy = qy * 1.22f + 0.08f;
                            float sg = HeartSigma(hx, hy);
                            // Rim: dark outline, twisted gold cord, inner dark line.
                            Color rc = Clear;
                            if (sg <= 1f)
                            {
                                if (sg > 0.93f || (sg > 0.745f && sg <= 0.80f)) rc = Ink;
                                else if (sg > 0.80f)
                                {
                                    float t = (sg - 0.80f) / 0.13f;
                                    float tube = Mathf.Sin(t * Mathf.PI);
                                    float phi = Mathf.Atan2(hy, hx);
                                    float cord = 0.5f + 0.5f * Mathf.Sin(phi * 11f + t * 3.4f);
                                    rc = Color.Lerp(GoldDeep, GoldLight, Mathf.Clamp01(tube * 0.6f + cord * 0.45f));
                                }
                            }
                            rr += rc.r * rc.a; rg += rc.g * rc.a; rb += rc.b * rc.a; ra += rc.a;
                            // Fill: a ruby with a highlight on the upper-left lobe.
                            if (sg <= 0.80f)
                            {
                                float light = Mathf.Clamp01(0.5f + 0.5f * (-0.5f * qx + 0.8f * qy));
                                float k = Mathf.Lerp(0.45f, 1.25f, light);
                                k *= Mathf.Lerp(1f, 0.62f, Smooth(0.55f, 0.8f, sg));
                                Color fc = new Color(Ruby.r * k, Ruby.g * k, Ruby.b * k, 1f);
                                float spx = qx + 0.40f, spy = qy - 0.36f;
                                float spec = Mathf.Clamp01(1f - Mathf.Sqrt(spx * spx + spy * spy) / 0.17f);
                                fc = Color.Lerp(fc, new Color(1f, 0.9f, 0.9f), spec * spec * 0.85f);
                                fr += fc.r; fg += fc.g; fb += fc.b; fa += 1f;
                            }
                        }
                    float inv = 1f / (ss * ss);
                    rim[y * n + x] = ra > 0.0001f ? new Color(rr / ra, rg / ra, rb / ra, ra * inv) : Clear;
                    fill[y * n + x] = fa > 0.0001f ? new Color(fr / fa, fg / fa, fb / fa, fa * inv) : Clear;
                }
            if (_heartRim != null) UnityEngine.Object.Destroy(_heartRim);
            if (_heartFill != null) UnityEngine.Object.Destroy(_heartFill);
            _heartRim = Build("Celtic Heart Rim", n, n, rim, true, TextureWrapMode.Clamp, TextureWrapMode.Clamp);
            _heartFill = Build("Celtic Heart Fill", n, n, fill, true, TextureWrapMode.Clamp, TextureWrapMode.Clamp);
        }

        private static Texture2D MakeCoin(int n)
        {
            var px = new Color[n * n];
            float aa = 2f / n;
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float qx = (x + 0.5f) / n * 2f - 1f, qy = (y + 0.5f) / n * 2f - 1f;
                    float r = Mathf.Sqrt(qx * qx + qy * qy);
                    float th = Mathf.Atan2(qy, qx);
                    Color c = Over(Clear, Ink, Cov(0.98f - r, aa));
                    float dr = Mathf.Abs(r - 0.83f), rhw = 0.09f;
                    float tube = Mathf.Sqrt(Mathf.Max(0f, 1f - (dr / rhw) * (dr / rhw)));
                    float lit = r > 0.001f ? 0.5f + 0.5f * (-0.6f * qx + 0.8f * qy) / r : 0.5f;
                    float step = Mathf.PI * 2f / 16f;
                    float bd = Mathf.Abs(WrapPi(th - Mathf.Round(th / step) * step)) * 0.83f;
                    float bead = Mathf.Clamp01(1f - Mathf.Sqrt(bd * bd + dr * dr) / 0.045f);
                    Color rimC = Color.Lerp(Bronze, GoldLight, Mathf.Clamp01(tube * 0.45f + lit * 0.45f + bead * 0.35f));
                    c = Over(c, rimC, Cov(rhw - dr, aa));
                    // The struck field: light gold so the engraved letter reads dark on it.
                    float fl = Mathf.Clamp01(0.5f + 0.5f * (-0.6f * qx + 0.8f * qy) / 0.7f);
                    Color field = Color.Lerp(new Color(0.74f, 0.55f, 0.29f), new Color(0.97f, 0.82f, 0.52f), fl);
                    field = Gray(field, 0.97f + (Hash(x, y) - 0.5f) * 0.05f);
                    field.a = 1f;
                    c = Over(c, field, Cov(0.715f - r, aa));
                    px[y * n + x] = c;
                }
            return Build("Celtic Coin", n, n, px, true, TextureWrapMode.Clamp, TextureWrapMode.Clamp);
        }

        private static Texture2D MakePlate(string name, Color top, Color bottom)
        {
            const int n = 64;
            const float rad = 18f;
            var px = new Color[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float fx = x + 0.5f, fy = y + 0.5f;
                    float qx = Mathf.Abs(fx - n * 0.5f) - (n * 0.5f - rad), qy = Mathf.Abs(fy - n * 0.5f) - (n * 0.5f - rad);
                    float mx = Mathf.Max(qx, 0f), my = Mathf.Max(qy, 0f);
                    float outside = Mathf.Sqrt(mx * mx + my * my) + Mathf.Min(Mathf.Max(qx, qy), 0f) - rad;
                    float e = -outside;
                    float v = fy / n;
                    Color c = Over(Clear, Ink, Cov(e - 0.2f, 1f));
                    float dr = Mathf.Abs(e - 3.2f);
                    float tube = Mathf.Sqrt(Mathf.Max(0f, 1f - (dr / 1.6f) * (dr / 1.6f)));
                    Color g = Color.Lerp(GoldDeep, GoldLight, Mathf.Clamp01(tube * 0.55f + v * 0.5f));
                    c = Over(c, g, Cov(1.6f - dr, 1f));
                    Color en = Color.Lerp(bottom, top, Smooth(0f, 1f, v));
                    float sheen = Mathf.Clamp01((v - 0.55f) * 2.2f) * 0.06f;
                    en = new Color(en.r + sheen, en.g + sheen, en.b + sheen, 1f);
                    c = Over(c, en, Cov(e - 5.6f, 1f));
                    px[y * n + x] = c;
                }
            return Build(name, n, n, px, false, TextureWrapMode.Clamp, TextureWrapMode.Clamp);
        }

        private static Texture2D MakeRibbon(int W, int H)
        {
            var px = new Color[W * H];
            const float tail = 24f, notch = 12f;
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    float fx = x + 0.5f, fy = y + 0.5f;
                    float xe = Mathf.Min(fx, W - fx); // distance from the nearer end
                    float ev = Mathf.Min(fy - 0.14f * H, 0.86f * H - fy);
                    float cut = xe - notch * (1f - Mathf.Abs(fy - H * 0.5f) / (0.36f * H));
                    float e = Mathf.Min(ev, cut);
                    Color c = Over(Clear, Ink, Cov(e + 1.5f, 1f));
                    float v = fy / H;
                    float lightV = Mathf.Clamp01(1f - Mathf.Abs(v - 0.62f) * 2.4f);
                    Color g = Color.Lerp(GoldDeep, GoldLight, lightV);
                    if (xe < tail) g = Gray(g, 0.72f); // the tails fold behind
                    else
                    {
                        float l1 = Mathf.Abs(fy - 0.27f * H), l2 = Mathf.Abs(fy - 0.73f * H);
                        float stitch = Mathf.Max(Cov(0.6f - l1, 1f), Cov(0.6f - l2, 1f));
                        g = Color.Lerp(g, Gray(GoldDeep, 0.75f), stitch * 0.8f);
                    }
                    g.a = 1f;
                    c = Over(c, g, Cov(e - 0.5f, 1f));
                    float fold = Mathf.Abs(xe - tail);
                    c = Over(c, new Color(Ink.r, Ink.g, Ink.b, 0.75f), Cov(0.7f - fold, 1f) * Cov(e - 0.5f, 1f));
                    px[y * W + x] = c;
                }
            return Build("Celtic Ribbon", W, H, px, false, TextureWrapMode.Clamp, TextureWrapMode.Clamp);
        }

        private static Texture2D MakeStrip(int W, int H)
        {
            var px = new Color[W * H];
            float rad = H * 0.5f - 2f;
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    float fx = x + 0.5f, fy = y + 0.5f;
                    float cx = Mathf.Clamp(fx, H * 0.5f, W - H * 0.5f);
                    float dx = fx - cx, dy = fy - H * 0.5f;
                    float e = rad - Mathf.Sqrt(dx * dx + dy * dy);
                    float v = fy / H;
                    Color c = Over(Clear, Ink, Cov(e, 1f));
                    float dr = Mathf.Abs(e - 4.5f);
                    float tube = Mathf.Sqrt(Mathf.Max(0f, 1f - (dr / 3f) * (dr / 3f)));
                    Color bronze = Color.Lerp(new Color(0.40f, 0.25f, 0.11f), new Color(0.92f, 0.70f, 0.40f), Mathf.Clamp01(tube * 0.65f + v * 0.35f));
                    bronze = Color.Lerp(bronze, Gray(bronze, 0.55f), Cov(0.5f - Mathf.Abs(e - 4.5f), 1f) * 0.7f); // engraved line
                    c = Over(c, bronze, Cov(3f - dr, 1f));
                    Color chan = Color.Lerp(new Color(0.025f, 0.03f, 0.08f), new Color(0.07f, 0.09f, 0.17f), Smooth(0f, 1f, v));
                    c = Over(c, chan, Cov(e - 8.5f, 1f));
                    // Rivets at the ends.
                    for (int i = 0; i < 2; i++)
                    {
                        float rx = i == 0 ? 15f : W - 15f;
                        float d = Mathf.Sqrt((fx - rx) * (fx - rx) + dy * dy);
                        c = Over(c, Ink, Cov(4.6f - d, 1f));
                        c = Over(c, Color.Lerp(GoldDeep, GoldLight, Mathf.Clamp01(1f - d / 3.4f + (fy - H * 0.5f) * 0.08f)), Cov(3.4f - d, 1f));
                    }
                    px[y * W + x] = c;
                }
            return Build("Celtic Astrolabe Strip", W, H, px, false, TextureWrapMode.Clamp, TextureWrapMode.Clamp);
        }
    }
}

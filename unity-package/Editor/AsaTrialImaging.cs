using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;

namespace GodsRhythm.EditorTools
{
    /// <summary>
    /// One reference picture of the Asa turnaround sheet, decoded to a top-down Color32 array with a
    /// foreground mask. All coordinates passed in are "reference pixels" of the 1024x1536 sheet
    /// (x right, y DOWN), so the numbers in the trial code can be read straight off the pictures.
    /// </summary>
    internal sealed class AsaRefView
    {
        public const float RefW = 1024f, RefH = 1536f;
        public string name;
        public int w, h;
        public Color32[] px;     // row 0 = top of the picture
        public bool[] mask;      // foreground
        public bool[] safe;      // foreground eroded 3 px (no grey halo)
        public float sx = 1f, sy = 1f;
        public int top, bottom, left, right; // mask bounding box, reference pixels

        public bool Fg(float xr, float yr)
        {
            int x = (int)(xr * sx + 0.5f), y = (int)(yr * sy + 0.5f);
            if (x < 0 || y < 0 || x >= w || y >= h) return false;
            return mask[y * w + x];
        }

        /// <summary>Bilinear colour (0..255 floats). False when the pixel is background or off the picture.</summary>
        public bool Sample(float xr, float yr, out float r, out float g, out float b)
        {
            float fx = xr * sx, fy = yr * sy;
            int x = (int)fx, y = (int)fy;
            r = g = b = 0f;
            if (x < 0 || y < 0 || x >= w - 1 || y >= h - 1) return false;
            int i = y * w + x;
            if (!safe[i]) return false;
            float tx = fx - x, ty = fy - y;
            Color32 a = px[i], c = px[i + 1], d = px[i + w], e = px[i + w + 1];
            float w00 = (1f - tx) * (1f - ty), w10 = tx * (1f - ty), w01 = (1f - tx) * ty, w11 = tx * ty;
            r = a.r * w00 + c.r * w10 + d.r * w01 + e.r * w11;
            g = a.g * w00 + c.g * w10 + d.g * w01 + e.g * w11;
            b = a.b * w00 + c.b * w10 + d.b * w01 + e.b * w11;
            return true;
        }

        /// <summary>Bilinear colour ignoring the mask (clamped to the picture).</summary>
        public void SampleRaw(float xr, float yr, out float r, out float g, out float b)
        {
            float fx = Mathf.Clamp(xr * sx, 0f, w - 1.001f), fy = Mathf.Clamp(yr * sy, 0f, h - 1.001f);
            int x = (int)fx, y = (int)fy;
            int i = y * w + x;
            float tx = fx - x, ty = fy - y;
            Color32 a = px[i], c = px[i + 1], d = px[i + w], e = px[i + w + 1];
            float w00 = (1f - tx) * (1f - ty), w10 = tx * (1f - ty), w01 = (1f - tx) * ty, w11 = tx * ty;
            r = a.r * w00 + c.r * w10 + d.r * w01 + e.r * w11;
            g = a.g * w00 + c.g * w10 + d.g * w01 + e.g * w11;
            b = a.b * w00 + c.b * w10 + d.b * w01 + e.b * w11;
        }

        /// <summary>First and last foreground column on a reference row inside [x0,x1]. False when the row is empty there.</summary>
        public bool RowExtent(float yr, float x0, float x1, out float xl, out float xrr)
        {
            xl = xrr = 0f;
            int y = (int)(yr * sy + 0.5f);
            if (y < 0 || y >= h) return false;
            int a = Mathf.Clamp((int)(x0 * sx), 0, w - 1), b = Mathf.Clamp((int)(x1 * sx), 0, w - 1);
            int first = -1, last = -1;
            for (int x = a; x <= b; x++)
                if (mask[y * w + x]) { if (first < 0) first = x; last = x; }
            if (first < 0) return false;
            xl = first / sx; xrr = last / sx;
            return true;
        }
    }

    internal struct AsaTexel
    {
        public float r, g, b, w;   // weighted colour sum (0..255) and weight
        public float emit;         // weighted emission strength
        public float alpha;        // 0..1 coverage (starts at 1)
    }

    internal delegate void AsaTexelShader(float u, float v, Vector3 p, Vector3 n, ref AsaTexel o);

    internal sealed class AsaAtlas
    {
        public int w, h;
        public Color32[] albedo; // alpha = coverage
        public float[] emit;     // 0..1
    }

    /// <summary>Image analysis and texture baking for the realistic Asa trial (pure managed code, editor only).</summary>
    internal static class AsaImg
    {
        // ------------------------------------------------------------------ loading and masks

        public static AsaRefView Load(string file, string name, float lumThr = 28f)
        {
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            try
            {
                if (!tex.LoadImage(File.ReadAllBytes(file), false)) throw new IOException("could not decode " + file);
                var v = new AsaRefView { name = name, w = tex.width, h = tex.height };
                var src = tex.GetPixels32();
                v.px = new Color32[src.Length];
                for (int y = 0; y < v.h; y++) Array.Copy(src, (v.h - 1 - y) * v.w, v.px, y * v.w, v.w);
                v.sx = v.w / AsaRefView.RefW;
                v.sy = v.h / AsaRefView.RefH;
                BuildMask(v, lumThr);
                return v;
            }
            finally { UnityEngine.Object.DestroyImmediate(tex); }
        }

        private static bool[] Morph(bool[] a, int w, int h, bool erode)
        {
            var b = new bool[w * h];
            for (int y = 1; y < h - 1; y++)
                for (int x = 1; x < w - 1; x++)
                {
                    int i = y * w + x;
                    b[i] = erode ? (a[i] && a[i - 1] && a[i + 1] && a[i - w] && a[i + w])
                                 : (a[i] || a[i - 1] || a[i + 1] || a[i - w] || a[i + w]);
                }
            return b;
        }

        /// <summary>
        /// Keys out the studio grey: the background colour of each row is interpolated between the row's left
        /// and right picture edges (the backdrop has a soft vignette), anything further than a threshold is
        /// foreground; background is then flooded in from the border, big enclosed backdrop holes (between the
        /// legs, between staff and body) are removed, the result is opened and the largest blob kept.
        /// </summary>
        private static void BuildMask(AsaRefView v, float lumThr)
        {
            int w = v.w, h = v.h, n = w * h;
            var p = v.px;
            // The backdrop is a neutral grey that gets darker close to the figure (soft shadow), so brightness
            // alone is a poor key: a pixel is foreground when it is clearly more colourful than the backdrop or
            // clearly brighter / darker than it.
            const float chromaThr = 16f;
            var fg = new bool[n];
            for (int y = 0; y < h; y++)
            {
                float lr = 0, lg = 0, lb = 0, rr = 0, rg = 0, rb = 0;
                for (int k = 0; k < 12; k++)
                {
                    Color32 a = p[y * w + k], b = p[y * w + w - 1 - k];
                    lr += a.r; lg += a.g; lb += a.b; rr += b.r; rg += b.g; rb += b.b;
                }
                lr /= 12f; lg /= 12f; lb /= 12f; rr /= 12f; rg /= 12f; rb /= 12f;
                for (int x = 0; x < w; x++)
                {
                    float t = x / (float)(w - 1);
                    Color32 c = p[y * w + x];
                    float br = lr + (rr - lr) * t, bgc = lg + (rg - lg) * t, bb = lb + (rb - lb) * t;
                    float chromaBg = Mathf.Max(br, Mathf.Max(bgc, bb)) - Mathf.Min(br, Mathf.Min(bgc, bb));
                    float chroma = Mathf.Max(c.r, Mathf.Max(c.g, c.b)) - Mathf.Min(c.r, Mathf.Min(c.g, c.b));
                    float lumDiff = Mathf.Abs((c.r + c.g + c.b) - (br + bgc + bb)) / 3f;
                    fg[y * w + x] = chroma > chromaBg + chromaThr || lumDiff > lumThr;
                }
            }
            var dl = Morph(fg, w, h, false);
            var bg = new bool[n];
            var st = new Stack<int>(4096);
            for (int x = 0; x < w; x++) { st.Push(x); st.Push((h - 1) * w + x); }
            for (int y = 0; y < h; y++) { st.Push(y * w); st.Push(y * w + w - 1); }
            while (st.Count > 0)
            {
                int i = st.Pop();
                if (bg[i] || dl[i]) continue;
                bg[i] = true;
                int x = i % w, y = i / w;
                if (x > 0) st.Push(i - 1);
                if (x < w - 1) st.Push(i + 1);
                if (y > 0) st.Push(i - w);
                if (y < h - 1) st.Push(i + w);
            }
            // Enclosed backdrop-coloured regions: large ones are real gaps, small ones are grey cloth.
            int holeMin = Mathf.Max(64, (int)(900f * v.sx * v.sy));
            var lab = new int[n];
            var list = new List<int>(4096);
            int cur = 0;
            for (int s = 0; s < n; s++)
            {
                if (dl[s] || bg[s] || lab[s] != 0) continue;
                cur++; list.Clear(); st.Push(s); lab[s] = cur;
                while (st.Count > 0)
                {
                    int i = st.Pop(); list.Add(i);
                    int x = i % w, y = i / w;
                    if (x > 0 && !dl[i - 1] && !bg[i - 1] && lab[i - 1] == 0) { lab[i - 1] = cur; st.Push(i - 1); }
                    if (x < w - 1 && !dl[i + 1] && !bg[i + 1] && lab[i + 1] == 0) { lab[i + 1] = cur; st.Push(i + 1); }
                    if (y > 0 && !dl[i - w] && !bg[i - w] && lab[i - w] == 0) { lab[i - w] = cur; st.Push(i - w); }
                    if (y < h - 1 && !dl[i + w] && !bg[i + w] && lab[i + w] == 0) { lab[i + w] = cur; st.Push(i + w); }
                }
                if (list.Count >= holeMin) for (int k = 0; k < list.Count; k++) bg[list[k]] = true;
            }
            var m = new bool[n];
            for (int i = 0; i < n; i++) m[i] = !bg[i];
            var er = Morph(m, w, h, true);
            var o = Morph(Morph(er, w, h, true), w, h, true);
            o = Morph(Morph(o, w, h, false), w, h, false);
            for (int i = 0; i < n; i++) o[i] = o[i] && er[i];
            // largest connected component
            Array.Clear(lab, 0, n);
            int best = 0, bestN = 0; cur = 0;
            for (int s = 0; s < n; s++)
            {
                if (!o[s] || lab[s] != 0) continue;
                cur++; int cnt = 0; st.Push(s); lab[s] = cur;
                while (st.Count > 0)
                {
                    int i = st.Pop(); cnt++;
                    int x = i % w, y = i / w;
                    if (x > 0 && o[i - 1] && lab[i - 1] == 0) { lab[i - 1] = cur; st.Push(i - 1); }
                    if (x < w - 1 && o[i + 1] && lab[i + 1] == 0) { lab[i + 1] = cur; st.Push(i + 1); }
                    if (y > 0 && o[i - w] && lab[i - w] == 0) { lab[i - w] = cur; st.Push(i - w); }
                    if (y < h - 1 && o[i + w] && lab[i + w] == 0) { lab[i + w] = cur; st.Push(i + w); }
                }
                if (cnt > bestN) { bestN = cnt; best = cur; }
            }
            int x0 = w, x1 = 0, y0 = h, y1 = 0;
            for (int i = 0; i < n; i++)
            {
                o[i] = lab[i] == best && best != 0;
                if (!o[i]) continue;
                int x = i % w, y = i / w;
                if (x < x0) x0 = x; if (x > x1) x1 = x; if (y < y0) y0 = y; if (y > y1) y1 = y;
            }
            v.mask = o;
            v.safe = Morph(Morph(Morph(o, w, h, true), w, h, true), w, h, true);
            v.left = (int)(x0 / v.sx); v.right = (int)(x1 / v.sx); v.top = (int)(y0 / v.sy); v.bottom = (int)(y1 / v.sy);
        }

        /// <summary>Mean colour of the foreground pixels in a reference rectangle (fallback when empty).</summary>
        public static Color MeanColor(AsaRefView v, float x0, float y0, float x1, float y1, Color fallback)
        {
            double r = 0, g = 0, b = 0; int n = 0;
            for (float y = y0; y <= y1; y += 1f)
                for (float x = x0; x <= x1; x += 1f)
                    if (v.Sample(x, y, out float cr, out float cg, out float cb)) { r += cr; g += cg; b += cb; n++; }
            if (n < 16) return fallback;
            return new Color((float)(r / n) / 255f, (float)(g / n) / 255f, (float)(b / n) / 255f, 1f);
        }

        // ------------------------------------------------------------------ surface helpers

        /// <summary>Outward unit normal of a parametric surface (reference-pixel space), by central differences.</summary>
        public static Vector3 SurfNormal(Func<float, float, Vector3> P, Func<float, float, Vector3> centre, float u, float v, bool wrapU)
        {
            const float e = 0.004f;
            v = Mathf.Clamp(v, 0.003f, 0.997f);
            float u0 = u - e, u1 = u + e;
            if (wrapU) { if (u0 < 0f) u0 += 1f; if (u1 > 1f) u1 -= 1f; }
            else { u0 = Mathf.Max(0f, u0); u1 = Mathf.Min(1f, u1); }
            float v0 = v - e * 0.7f, v1 = v + e * 0.7f;
            Vector3 du = P(u1, v) - P(u0, v);
            Vector3 dv = P(u, v1) - P(u, v0);
            Vector3 n = Vector3.Cross(du, dv);
            Vector3 o = P(u, v) - centre(u, v);
            if (n.sqrMagnitude < 1e-10f) n = o.sqrMagnitude > 1e-8f ? o : new Vector3(0f, 0f, 1f);
            else if (Vector3.Dot(n, o) < 0f) n = -n;
            return n.normalized;
        }

        // ------------------------------------------------------------------ atlas baking

        /// <summary>
        /// Bakes a texture atlas for a parametric surface whose UVs are (u, v): for every texel the surface
        /// position and normal (reference-pixel space) are handed to the part's shader, which blends the
        /// reference pictures. Texels no picture covers are filled from their nearest covered neighbour.
        /// </summary>
        public static AsaAtlas Bake(int W, int H, Func<float, float, Vector3> P, Func<float, float, Vector3> centre, bool wrapU, AsaTexelShader shade)
        {
            const int gw = 320, gh = 448;
            int gs = gw + 1;
            var gp = new Vector3[gs * (gh + 1)];
            var gn = new Vector3[gs * (gh + 1)];
            Parallel.For(0, gh + 1, j =>
            {
                float v = j / (float)gh;
                for (int i = 0; i <= gw; i++)
                {
                    float u = i / (float)gw;
                    gp[j * gs + i] = P(u, v);
                    gn[j * gs + i] = SurfNormal(P, centre, u, v, wrapU);
                }
            });

            var atlas = new AsaAtlas { w = W, h = H, albedo = new Color32[W * H], emit = new float[W * H] };
            var valid = new bool[W * H];
            Parallel.For(0, H, j =>
            {
                float v = (j + 0.5f) / H;
                float gy = v * gh; int y0 = Mathf.Min((int)gy, gh - 1); float ty = gy - y0;
                for (int i = 0; i < W; i++)
                {
                    float u = (i + 0.5f) / W;
                    float gx = u * gw; int x0 = Mathf.Min((int)gx, gw - 1); float tx = gx - x0;
                    int a = y0 * gs + x0;
                    float w00 = (1f - tx) * (1f - ty), w10 = tx * (1f - ty), w01 = (1f - tx) * ty, w11 = tx * ty;
                    Vector3 p = gp[a] * w00 + gp[a + 1] * w10 + gp[a + gs] * w01 + gp[a + gs + 1] * w11;
                    Vector3 n = gn[a] * w00 + gn[a + 1] * w10 + gn[a + gs] * w01 + gn[a + gs + 1] * w11;
                    float nm = n.magnitude;
                    n = nm > 1e-5f ? n / nm : new Vector3(0f, 0f, 1f);
                    var o = new AsaTexel { alpha = 1f };
                    shade(u, v, p, n, ref o);
                    int idx = j * W + i;
                    byte al = (byte)Mathf.Clamp(o.alpha * 255f + 0.5f, 0f, 255f);
                    if (o.w > 1e-4f)
                    {
                        float k = 1f / o.w;
                        atlas.albedo[idx] = new Color32(B(o.r * k), B(o.g * k), B(o.b * k), al);
                        atlas.emit[idx] = Mathf.Clamp01(o.emit * k);
                        valid[idx] = true;
                    }
                    else atlas.albedo[idx] = new Color32(0, 0, 0, al);
                }
            });
            Inpaint(atlas.albedo, valid, W, H, wrapU);
            return atlas;
        }

        private static byte B(float f) { return (byte)(f < 0f ? 0f : (f > 255f ? 255f : f + 0.5f)); }

        /// <summary>Multi-source flood: every uncovered texel takes the colour of its nearest covered texel.</summary>
        internal static void Inpaint(Color32[] c, bool[] valid, int W, int H, bool wrapU)
        {
            int n = W * H;
            var q = new int[n];
            int head = 0, tail = 0;
            for (int i = 0; i < n; i++) if (valid[i]) q[tail++] = i;
            if (tail == 0)
            {
                for (int i = 0; i < n; i++) c[i] = new Color32(128, 128, 128, c[i].a);
                return;
            }
            while (head < tail)
            {
                int i = q[head++];
                int x = i % W, y = i / W;
                Color32 src = c[i];
                for (int k = 0; k < 4; k++)
                {
                    int nx = x, ny = y;
                    if (k == 0) nx--; else if (k == 1) nx++; else if (k == 2) ny--; else ny++;
                    if (ny < 0 || ny >= H) continue;
                    if (nx < 0) { if (!wrapU) continue; nx = W - 1; }
                    else if (nx >= W) { if (!wrapU) continue; nx = 0; }
                    int ni = ny * W + nx;
                    if (valid[ni]) continue;
                    valid[ni] = true;
                    c[ni] = new Color32(src.r, src.g, src.b, c[ni].a);
                    q[tail++] = ni;
                }
            }
        }

        // ------------------------------------------------------------------ post-processing

        private static float Lum(Color32 c) { return (c.r * 0.299f + c.g * 0.587f + c.b * 0.114f) / 255f; }

        /// <summary>Gently flattens the lighting already painted into the pictures (divide by a wide luminance blur).</summary>
        public static void Delight(Color32[] c, int W, int H, float amount)
        {
            const int div = 8;
            int w = Mathf.Max(1, W / div), h = Mathf.Max(1, H / div);
            var lo = new float[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float s = 0f; int cnt = 0;
                    for (int yy = 0; yy < div; yy += 2)
                        for (int xx = 0; xx < div; xx += 2)
                        {
                            int sx = x * div + xx, sy = y * div + yy;
                            if (sx < W && sy < H) { s += Lum(c[sy * W + sx]); cnt++; }
                        }
                    lo[y * w + x] = cnt > 0 ? s / cnt : 0.5f;
                }
            var tmp = new float[w * h];
            int rad = Mathf.Max(2, w / 14);
            for (int pass = 0; pass < 2; pass++)
            {
                for (int y = 0; y < h; y++)
                    for (int x = 0; x < w; x++)
                    {
                        float s = 0f; int cnt = 0;
                        for (int k = -rad; k <= rad; k++) { int xx = x + k; if (xx < 0 || xx >= w) continue; s += lo[y * w + xx]; cnt++; }
                        tmp[y * w + x] = s / cnt;
                    }
                for (int y = 0; y < h; y++)
                    for (int x = 0; x < w; x++)
                    {
                        float s = 0f; int cnt = 0;
                        for (int k = -rad; k <= rad; k++) { int yy = y + k; if (yy < 0 || yy >= h) continue; s += tmp[yy * w + x]; cnt++; }
                        lo[y * w + x] = s / cnt;
                    }
            }
            double mean = 0; for (int i = 0; i < lo.Length; i++) mean += lo[i];
            float m = (float)(mean / lo.Length);
            Parallel.For(0, H, y =>
            {
                float fy = Mathf.Clamp((y + 0.5f) / div - 0.5f, 0f, h - 1.001f); int y0 = (int)fy; float ty = fy - y0; int y1 = Mathf.Min(y0 + 1, h - 1);
                for (int x = 0; x < W; x++)
                {
                    float fx = Mathf.Clamp((x + 0.5f) / div - 0.5f, 0f, w - 1.001f); int x0 = (int)fx; float tx = fx - x0; int x1 = Mathf.Min(x0 + 1, w - 1);
                    float l = Mathf.Lerp(Mathf.Lerp(lo[y0 * w + x0], lo[y0 * w + x1], tx), Mathf.Lerp(lo[y1 * w + x0], lo[y1 * w + x1], tx), ty);
                    float gain = Mathf.Clamp(Mathf.Lerp(1f, m / Mathf.Max(l, 0.04f), amount), 0.72f, 1.45f);
                    Color32 s = c[y * W + x];
                    c[y * W + x] = new Color32(B(s.r * gain), B(s.g * gain), B(s.b * gain), s.a);
                }
            });
        }

        // ------------------------------------------------------------------ painterly look

        /// <summary>
        /// Turns a photo-projected atlas into soft painted colour: a small Kuwahara pass wipes photo grain, an
        /// edge-aware (bilateral) blur then melts the tones inside each region into smooth gradients while strong
        /// design lines (trim, straps, plaid) stay crisp; finally an optional very light posterise, a saturation
        /// change and a brightness lift.
        /// </summary>
        public static void Painterly(Color32[] c, int W, int H, int kuwahara, int blurRadius, float rangeSigma,
            float levels, float posterise, float saturation, float brightness, bool wrapU)
        {
            if (kuwahara > 0)
            {
                var src = (Color32[])c.Clone();
                int r = kuwahara;
                Parallel.For(0, H, y =>
                {
                    for (int x = 0; x < W; x++)
                    {
                        float bestVar = float.MaxValue, br = 0f, bg = 0f, bb = 0f;
                        for (int q = 0; q < 4; q++)
                        {
                            int x0 = (q & 1) == 0 ? -r : 0, y0 = (q & 2) == 0 ? -r : 0;
                            float sr = 0f, sg = 0f, sb = 0f, sl = 0f, sl2 = 0f; int n = 0;
                            for (int dy = y0; dy <= y0 + r; dy++)
                            {
                                int yy = y + dy; if (yy < 0) yy = 0; else if (yy >= H) yy = H - 1;
                                for (int dx = x0; dx <= x0 + r; dx++)
                                {
                                    int xx = x + dx;
                                    if (xx < 0) xx = wrapU ? xx + W : 0; else if (xx >= W) xx = wrapU ? xx - W : W - 1;
                                    Color32 s = src[yy * W + xx];
                                    float l = s.r * 0.299f + s.g * 0.587f + s.b * 0.114f;
                                    sr += s.r; sg += s.g; sb += s.b; sl += l; sl2 += l * l; n++;
                                }
                            }
                            float mean = sl / n, vr = sl2 / n - mean * mean;
                            if (vr < bestVar) { bestVar = vr; br = sr / n; bg = sg / n; bb = sb / n; }
                        }
                        c[y * W + x] = new Color32(B(br), B(bg), B(bb), src[y * W + x].a);
                    }
                });
            }
            // edge-aware blur, two passes on a sparse stencil (every other texel) to reach far cheaply
            for (int pass = 0; pass < 2 && blurRadius > 0; pass++)
            {
                var src = (Color32[])c.Clone();
                int step = pass == 0 ? 2 : 1;
                // range weight looked up from a table (squared colour distance, capped where the weight is ~0)
                float maxD2 = 12f * rangeSigma * rangeSigma;
                var lut = new float[1024];
                for (int k = 0; k < lut.Length; k++) lut[k] = Mathf.Exp(-(k / 1023f * maxD2) / (2f * rangeSigma * rangeSigma));
                float lutScale = 1023f / maxD2;
                Parallel.For(0, H, y =>
                {
                    for (int x = 0; x < W; x++)
                    {
                        Color32 c0 = src[y * W + x];
                        float sr = 0f, sg = 0f, sb = 0f, sw = 0f;
                        for (int dy = -blurRadius; dy <= blurRadius; dy++)
                        {
                            int yy = y + dy * step; if (yy < 0) yy = 0; else if (yy >= H) yy = H - 1;
                            for (int dx = -blurRadius; dx <= blurRadius; dx++)
                            {
                                int xx = x + dx * step;
                                if (xx < 0) xx = wrapU ? xx + W : 0; else if (xx >= W) xx = wrapU ? xx - W : W - 1;
                                Color32 s = src[yy * W + xx];
                                float dr = s.r - c0.r, dg = s.g - c0.g, db = s.b - c0.b;
                                float d2 = (dr * dr + dg * dg + db * db) * lutScale;
                                if (d2 >= 1023f) continue;
                                float w = lut[(int)d2];
                                sr += s.r * w; sg += s.g * w; sb += s.b * w; sw += w;
                            }
                        }
                        c[y * W + x] = new Color32(B(sr / sw), B(sg / sw), B(sb / sw), c0.a);
                    }
                });
            }
            Parallel.For(0, H, y =>
            {
                for (int x = 0; x < W; x++)
                {
                    Color32 s = c[y * W + x];
                    float l = (s.r * 0.299f + s.g * 0.587f + s.b * 0.114f) / 255f;
                    if (l <= 0.004f) continue;
                    float l2 = l;
                    if (posterise > 0f)
                    {
                        float t = l * levels, fl = Mathf.Floor(t), fr = t - fl;
                        l2 = Mathf.Lerp(l, (fl + Smooth(0.15f, 0.85f, fr)) / levels, posterise);
                    }
                    // brightness as a soft shoulder curve: lifts mid tones without clipping the lights
                    float lb = 1f - Mathf.Pow(1f - Mathf.Clamp01(l2), brightness);
                    float k = lb / l;
                    float r2 = s.r * k, g2 = s.g * k, b2 = s.b * k;
                    float grey = r2 * 0.299f + g2 * 0.587f + b2 * 0.114f;
                    c[y * W + x] = new Color32(B(grey + (r2 - grey) * saturation), B(grey + (g2 - grey) * saturation), B(grey + (b2 - grey) * saturation), s.a);
                }
            });
        }

        private static float SkinWeight(Color32 s, float minR)
        {
            if (!(s.r > s.g && s.g > s.b) || s.r < minR) return 0f;
            float gr = s.g / (float)s.r, brr = s.b / (float)s.r;
            // warm, moderately saturated: excludes auburn hair and brown leather (too red / too dark) and cream cloth (too grey)
            float w = Smooth(0.56f, 0.64f, gr) * (1f - Smooth(0.84f, 0.9f, gr)) * Smooth(0.36f, 0.46f, brr) * (1f - Smooth(0.76f, 0.84f, brr));
            return w * Smooth(minR, minR + 35f, s.r);
        }

        /// <summary>
        /// Lifts the skin tones of an atlas so their average matches a target colour (a fair, soft peach) and pulls
        /// their saturation down a little. On the head the iridescent scale marks are re-tinted a soft blue-teal.
        /// Returns the share of texels treated.
        /// </summary>
        public static float LiftSkin(Color32[] c, Color target, float desaturate, bool tintMarks)
        {
            // on the face, shadowed skin (under the nose, round the eyes, under the jaw) counts as skin too and is evened out
            float minR = tintMarks ? 58f : 95f, evenMax = tintMarks ? 2.3f : 1.5f, evenAmt = tintMarks ? 0.62f : 0.45f;
            double sr = 0, sg = 0, sb = 0, sw = 0;
            for (int i = 0; i < c.Length; i += 3)
            {
                float w = SkinWeight(c[i], 95f);
                if (w <= 0f) continue;
                sr += c[i].r * w; sg += c[i].g * w; sb += c[i].b * w; sw += w;
            }
            if (sw < 200) return 0f;
            float gr = Mathf.Clamp(target.r * 255f / (float)(sr / sw), 0.85f, 1.9f);
            float gg = Mathf.Clamp(target.g * 255f / (float)(sg / sw), 0.85f, 1.9f);
            float gb = Mathf.Clamp(target.b * 255f / (float)(sb / sw), 0.85f, 1.9f);
            float targetLum = (target.r * 0.299f + target.g * 0.587f + target.b * 0.114f) * 255f;
            Parallel.For(0, c.Length, i =>
            {
                Color32 s = c[i];
                float w = SkinWeight(s, minR);
                if (w <= 0f)
                {
                    if (!tintMarks || s.b < s.r + 12 || s.b < 55) return;
                    // scale mark: a soft blue-teal, about as light as the skin around it
                    float l = (s.r + s.g + s.b) / 3f;
                    float k = Mathf.Clamp(l / 140f, 1f, 1.28f);
                    c[i] = new Color32(B(Mathf.Lerp(s.r, 118f * k, 0.75f)), B(Mathf.Lerp(s.g, 190f * k, 0.75f)), B(Mathf.Lerp(s.b, 204f * k, 0.75f)), s.a);
                    return;
                }
                float r2 = s.r * Mathf.Lerp(1f, gr, w), g2 = s.g * Mathf.Lerp(1f, gg, w), b2 = s.b * Mathf.Lerp(1f, gb, w);
                // even the skin out: pull each texel part of the way to the target brightness (the toon ramp does the shading)
                float ls = r2 * 0.299f + g2 * 0.587f + b2 * 0.114f;
                float even = Mathf.Lerp(1f, Mathf.Clamp(targetLum / Mathf.Max(ls, 20f), 0.8f, evenMax), evenAmt * w);
                r2 *= even; g2 *= even; b2 *= even;
                float grey = r2 * 0.299f + g2 * 0.587f + b2 * 0.114f, ds = desaturate * w;
                c[i] = new Color32(B(r2 + (grey - r2) * ds), B(g2 + (grey - g2) * ds), B(b2 + (grey - b2) * ds), s.a);
            });
            return (float)(sw * 3 / c.Length);
        }

        /// <summary>Scales an atlas so its mean colour becomes the target (used to bring the photo hair up to the painted auburn).</summary>
        public static void MatchMean(Color32[] c, Color target, float strength)
        {
            double sr = 0, sg = 0, sb = 0; int n = 0;
            for (int i = 0; i < c.Length; i += 5) { sr += c[i].r; sg += c[i].g; sb += c[i].b; n++; }
            if (n == 0) return;
            float gr = Mathf.Lerp(1f, Mathf.Clamp(target.r * 255f / Mathf.Max(1f, (float)(sr / n)), 0.6f, 2.4f), strength);
            float gg = Mathf.Lerp(1f, Mathf.Clamp(target.g * 255f / Mathf.Max(1f, (float)(sg / n)), 0.6f, 2.4f), strength);
            float gb = Mathf.Lerp(1f, Mathf.Clamp(target.b * 255f / Mathf.Max(1f, (float)(sb / n)), 0.6f, 2.4f), strength);
            for (int i = 0; i < c.Length; i++) { Color32 s = c[i]; c[i] = new Color32(B(s.r * gr), B(s.g * gg), B(s.b * gb), s.a); }
        }
        /// <summary>Tangent-space normal map from the albedo's luminance (bright = raised), lightly pre-blurred.</summary>
        public static Color32[] NormalFromAlbedo(Color32[] c, int W, int H, float strength, bool wrapU)
        {
            var hgt = new float[W * H];
            Parallel.For(0, H, y =>
            {
                for (int x = 0; x < W; x++)
                {
                    float s = 0f, ws = 0f;
                    float centre = Lum(c[y * W + x]);
                    for (int dy = -1; dy <= 1; dy++)
                    {
                        int yy = Mathf.Clamp(y + dy, 0, H - 1);
                        for (int dx = -1; dx <= 1; dx++)
                        {
                            int xx = x + dx;
                            if (xx < 0) xx = wrapU ? W - 1 : 0; else if (xx >= W) xx = wrapU ? 0 : W - 1;
                            float l = Lum(c[yy * W + xx]);
                            // bilateral-ish: neighbours with a very different brightness count less, so edges stay crisp
                            float wgt = 1f / (1f + 40f * (l - centre) * (l - centre));
                            s += l * wgt; ws += wgt;
                        }
                    }
                    hgt[y * W + x] = s / ws;
                }
            });
            // two more soft passes: fine picture grain must not turn into sparkle under a hard sun
            for (int pass = 0; pass < 2; pass++)
            {
                var src = hgt; var dst = new float[W * H];
                Parallel.For(0, H, y =>
                {
                    int y0 = Mathf.Max(y - 1, 0), y1 = Mathf.Min(y + 1, H - 1);
                    for (int x = 0; x < W; x++)
                    {
                        int x0 = x - 1, x1 = x + 1;
                        if (x0 < 0) x0 = wrapU ? W - 1 : 0;
                        if (x1 >= W) x1 = wrapU ? 0 : W - 1;
                        dst[y * W + x] = (src[y0 * W + x0] + src[y0 * W + x] + src[y0 * W + x1] + src[y * W + x0] + src[y * W + x] + src[y * W + x1]
                            + src[y1 * W + x0] + src[y1 * W + x] + src[y1 * W + x1]) / 9f;
                    }
                });
                hgt = dst;
            }
            var o = new Color32[W * H];
            Parallel.For(0, H, y =>
            {
                int ya = Mathf.Max(y - 1, 0), yb = Mathf.Min(y + 1, H - 1);
                for (int x = 0; x < W; x++)
                {
                    int xa = x - 1, xb = x + 1;
                    if (xa < 0) xa = wrapU ? W - 1 : 0;
                    if (xb >= W) xb = wrapU ? 0 : W - 1;
                    float gx = (hgt[ya * W + xb] + 2f * hgt[y * W + xb] + hgt[yb * W + xb]) - (hgt[ya * W + xa] + 2f * hgt[y * W + xa] + hgt[yb * W + xa]);
                    float gy = (hgt[yb * W + xa] + 2f * hgt[yb * W + x] + hgt[yb * W + xb]) - (hgt[ya * W + xa] + 2f * hgt[ya * W + x] + hgt[ya * W + xb]);
                    float nx = -gx * strength, ny = -gy * strength, nz = 1f;
                    float inv = 1f / Mathf.Sqrt(nx * nx + ny * ny + nz * nz);
                    o[y * W + x] = new Color32(B((nx * inv * 0.5f + 0.5f) * 255f), B((ny * inv * 0.5f + 0.5f) * 255f), B((nz * inv * 0.5f + 0.5f) * 255f), 255);
                }
            });
            return o;
        }

        /// <summary>
        /// URP Lit metallic/smoothness map (R = metallic, A = smoothness) guessed from colour: brown = leather
        /// (a bit glossy), bright saturated yellow-brown = bronze (metal, only where allowed), bright warm = skin,
        /// everything else = matte cloth.
        /// </summary>
        public static Color32[] MaskFromAlbedo(Color32[] c, int W, int H, bool allowMetal, bool hasSkin)
        {
            var o = new Color32[W * H];
            Parallel.For(0, H, y =>
            {
                for (int x = 0; x < W; x++)
                {
                    Color32 s = c[y * W + x];
                    float mx = Mathf.Max(s.r, Mathf.Max(s.g, s.b)), mn = Mathf.Min(s.r, Mathf.Min(s.g, s.b));
                    float sat = mx > 1f ? (mx - mn) / mx : 0f;
                    bool warm = s.r > s.g && s.g >= s.b;
                    float smooth = 0.06f, metal = 0f; // cloth: matte
                    if (warm && sat > 0.28f)
                    {
                        if (mx < 172f) smooth = Mathf.Lerp(0.18f, 0.32f, Mathf.Clamp01((sat - 0.28f) / 0.3f)); // leather
                        else if (allowMetal && sat > 0.45f && s.r - s.b > 80) { metal = 0.35f; smooth = 0.5f; } // bronze
                        else if (hasSkin) smooth = 0.1f; // skin
                        else smooth = 0.12f;
                    }
                    o[y * W + x] = new Color32((byte)(metal * 255f), 255, 0, (byte)(smooth * 255f));
                }
            });
            return o;
        }

        /// <summary>Emission map = albedo scaled by the baked emission strength (plus an optional constant tint of the albedo).</summary>
        public static Color32[] EmissionFromAtlas(AsaAtlas a, float gain, Color baseTint)
        {
            var o = new Color32[a.w * a.h];
            for (int i = 0; i < o.Length; i++)
            {
                Color32 s = a.albedo[i];
                float e = a.emit[i] * gain;
                o[i] = new Color32(B(s.r * (e + baseTint.r)), B(s.g * (e + baseTint.g)), B(s.b * (e + baseTint.b)), 255);
            }
            return o;
        }

        // ------------------------------------------------------------------ PNG assets

        public static string ProjectPath(string assetPath)
        {
            return Path.Combine(Directory.GetParent(Application.dataPath).FullName, assetPath).Replace('\\', '/');
        }

        public static void WritePng(string assetPath, Color32[] data, int W, int H)
        {
            var tex = new Texture2D(W, H, TextureFormat.RGBA32, false);
            try
            {
                tex.SetPixels32(data);
                tex.Apply(false, false);
                File.WriteAllBytes(ProjectPath(assetPath), tex.EncodeToPNG());
            }
            finally { UnityEngine.Object.DestroyImmediate(tex); }
        }

        public static Texture2D Import(string assetPath, bool normalMap, bool linear, bool alphaClip, TextureWrapMode wrapU, TextureWrapMode wrapV, int maxSize, bool highQuality)
        {
            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceSynchronousImport);
            var imp = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (imp != null)
            {
                imp.textureType = normalMap ? TextureImporterType.NormalMap : TextureImporterType.Default;
                if (!normalMap) imp.sRGBTexture = !linear;
                imp.maxTextureSize = maxSize;
                imp.mipmapEnabled = true;
                imp.wrapModeU = wrapU;
                imp.wrapModeV = wrapV;
                imp.anisoLevel = 4;
                imp.alphaIsTransparency = false;
                imp.isReadable = false;
                if (alphaClip) { imp.mipMapsPreserveCoverage = true; imp.alphaTestReferenceValue = 0.4f; }
                imp.textureCompression = highQuality ? TextureImporterCompression.CompressedHQ : TextureImporterCompression.Compressed;
                imp.SaveAndReimport();
            }
            var t = AssetDatabase.LoadAssetAtPath<Texture2D>(assetPath);
            if (t == null) throw new IOException("texture did not import: " + assetPath);
            return t;
        }

        // ------------------------------------------------------------------ small maths

        public static float Hash(float x, float y)
        {
            float s = Mathf.Sin(x * 127.1f + y * 311.7f) * 43758.5453f;
            return s - Mathf.Floor(s);
        }

        public static float Noise(float x, float y)
        {
            float xi = Mathf.Floor(x), yi = Mathf.Floor(y);
            float tx = x - xi, ty = y - yi;
            tx = tx * tx * (3f - 2f * tx); ty = ty * ty * (3f - 2f * ty);
            float a = Hash(xi, yi), b = Hash(xi + 1f, yi), c = Hash(xi, yi + 1f), d = Hash(xi + 1f, yi + 1f);
            return Mathf.Lerp(Mathf.Lerp(a, b, tx), Mathf.Lerp(c, d, tx), ty);
        }

        public static float Smooth(float a, float b, float x)
        {
            float t = Mathf.Clamp01((x - a) / (b - a));
            return t * t * (3f - 2f * t);
        }

        public static float Gauss(float dx, float dy, float sx, float sy)
        {
            return Mathf.Exp(-0.5f * (dx * dx / (sx * sx) + dy * dy / (sy * sy)));
        }
    }
}

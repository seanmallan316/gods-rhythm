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
        public int hair;                       // 0 = curls, 1 = curls + bun, 2 = hood + beard
        public int locks = 100;
        public int mouthClosed = 1, mouthOpen = 2; // indices into AsaFace.MouthNames
        public float blush = 0.4f, freckles = 0f, flour = 0f;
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
                hair = 0, locks = 110, mouthClosed = 1, mouthOpen = 2, blush = 0.5f, freckles = 1f,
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
                hair = 1, locks = 100, mouthClosed = 1, mouthOpen = 2, blush = 0.55f, freckles = 0.35f, flour = 1f,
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
                hair = 2, locks = 0, mouthClosed = 0, mouthOpen = 2, blush = 0.22f, paintBrightness = 1.2f,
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
                    if (y < cut && Mathf.Abs(x - sp.cx) < sp.headBoxHalfW) continue;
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
            for (int y = 0; y < H; y++)
            {
                int yy = y;
                var runs = RowRuns(x => m[yy * W + x], 2, 1);
                if (runs.Count == 0) continue;
                int main = 0;
                for (int i = 1; i < runs.Count; i++) if (runs[i].y - runs[i].x > runs[main].y - runs[main].x) main = i;
                float sideHalf = -1f;
                if (side != null && side.RowExtent(side.top + (y - front.top) * shh / fh, 0f, W - 1, out float sl, out float sr)) sideHalf = (sr - sl) * 0.5f;
                for (int i = 0; i < runs.Count; i++)
                {
                    float l = runs[i].x, r = runs[i].y, rr = (r - l + 1f) * 0.5f;
                    float d = i == main ? Mathf.Clamp(sideHalf > 0f ? sideHalf : rr, 0.5f * rr, sp.depthRatio * rr) : Mathf.Min(rr, 70f);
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

        /// <summary>The two-sided shell mesh (metres, soles at y = 0, facing +Z). UV: left half = front, right half = back.</summary>
        public static Mesh BuildMesh(StylisedSpec sp, bool[] m, float[] z, int g)
        {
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
                    kind[n] = 2; px[n] = bx; py[n] = by; // on the outline, depth 0: the rim both faces share
                }

            var vs = new List<Vector3>(); var ns = new List<Vector3>(); var uv = new List<Vector2>(); var tris = new List<int>();
            var vf = new int[nx * ny]; var vb = new int[nx * ny];
            Func<int, int, float> Z = (x, y) => (x < 0 || y < 0 || x >= W || y >= H) ? 0f : z[y * W + x];
            for (int n = 0; n < kind.Length; n++)
            {
                vf[n] = vb[n] = -1;
                if (kind[n] == 0) continue;
                int x = px[n], y = py[n];
                float zz = kind[n] == 1 ? Mathf.Max(z[y * W + x], 0.6f) : 0f;
                float fx = (Z(x + 3, y) - Z(x - 3, y)) / 6f, fy = (Z(x, y + 3) - Z(x, y - 3)) / 6f;
                Vector3 nf, nb;
                if (kind[n] == 2)
                {
                    var o = new Vector3(-fx, -fy, 0f);
                    nf = nb = o.sqrMagnitude > 1e-6f ? o.normalized : new Vector3(0f, 0f, 1f);
                    if (o.sqrMagnitude <= 1e-6f) nb = new Vector3(0f, 0f, -1f);
                }
                else { nf = new Vector3(-fx, -fy, 1f).normalized; nb = new Vector3(-fx, -fy, -1f).normalized; }
                float X = -(x - sp.cx) * cs, Y = (sp.sole - y) * cs;
                // Where the shell turns edge-on the picture has only its outline pixel to offer, which smears into
                // streaks down the flank: sample a little inside the outline there instead (up to 16 px).
                float gl = Mathf.Sqrt(fx * fx + fy * fy);
                float inset = 16f * (kind[n] == 2 ? 1f : 1f - 1f / Mathf.Sqrt(gl * gl + 1f));
                float ux = x, uy = y;
                if (gl > 1e-4f) { ux += fx / gl * inset; uy += fy / gl * inset; } // (fx, fy) points uphill = into the body
                ux = Mathf.Clamp(ux, 0f, W - 1f); uy = Mathf.Clamp(uy, 0f, H - 1f);
                vf[n] = vs.Count; vs.Add(new Vector3(X, Y, zz * cs)); ns.Add(new Vector3(-nf.x, -nf.y, nf.z)); uv.Add(new Vector2(ux / W * 0.5f, 1f - uy / H));
                vb[n] = vs.Count; vs.Add(new Vector3(X, Y, -zz * cs)); ns.Add(new Vector3(-nb.x, -nb.y, nb.z)); uv.Add(new Vector2(0.5f + ux / W * 0.5f, 1f - uy / H));
            }
            for (int j = 0; j < ny - 1; j++)
                for (int i = 0; i < nx - 1; i++)
                {
                    int a = j * nx + i, b = a + 1, c = a + nx + 1, d = a + nx;
                    if (kind[a] == 0 || kind[b] == 0 || kind[c] == 0 || kind[d] == 0) continue;
                    if (kind[a] != 1 && kind[b] != 1 && kind[c] != 1 && kind[d] != 1) continue;
                    AsaRig.Quad(tris, vs, ns, vf[a], vf[b], vf[c], vf[d]);
                    AsaRig.Quad(tris, vs, ns, vb[a], vb[b], vb[c], vb[d]);
                }
            return AsaRig.ListMesh(sp.label + "Body", vs, ns, uv, tris);
        }

        /// <summary>The body atlas (AW x AH, bottom-up rows): front picture on the left half, back picture warped onto the front outline on the right.</summary>
        public static Color32[] BuildAtlas(StylisedSpec sp, AsaRefView front, AsaRefView back, int AW, int AH)
        {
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
                    if (ok) { atlas[j * AW + i] = new Color32((byte)r, (byte)g, (byte)b, 255); valid[j * AW + i] = true; }
                    else atlas[j * AW + i] = new Color32(0, 0, 0, 255);
                }
            });
            AsaImg.Inpaint(atlas, valid, AW, AH, false);
            return atlas;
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

        /// <summary>A flat-coloured atlas for a cloth hood (soft painted variation), from a colour sampled off the picture.</summary>
        public static Color32[] ClothTexture(Color c, int size)
        {
            var o = new Color32[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float k = 0.86f + 0.28f * AsaImg.Noise(x * 0.05f, y * 0.05f) + 0.06f * AsaImg.Noise(x * 0.4f, y * 0.4f);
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

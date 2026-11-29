using System;
using System.Collections.Generic;
using UnityEngine;

namespace GodsRhythm.EditorTools
{
    /// <summary>
    /// The twisted vine staff from the character sheet: a core with three vines wound round it, a thin glowing
    /// strand, a cage of four prongs holding the crystal, and a few leaves. Authored in front-picture pixels
    /// like the body. Sub-meshes: 0 bark, 1 glowing strand, 2 crystal, 3 leaves.
    /// </summary>
    internal static class AsaStaff
    {
        public const float ZS = 126f;                 // depth of the staff (in his forward-reaching right hand)
        public const float YBottom = 1506f, YShaftTop = 262f, YTip = 30f, GripY = 452f;
        public static readonly Vector3 CrystalPx = new Vector3(213f, 140f, ZS);

        public static float AxisX(float y) { return 213f + (y - 140f) * 0.0155f; }

        private static void PathTube(List<Vector3> vs, List<Vector3> ns, List<Vector2> uv, List<int> tris,
            Vector3[] path, Func<float, float> radius, int sides, float uRepeat, float vPerPx, Vector3 pivot)
        {
            int n = path.Length, b0 = vs.Count;
            Vector3 t0 = (path[1] - path[0]).normalized;
            Vector3 nrm = Vector3.Cross(t0, Mathf.Abs(t0.z) < 0.9f ? Vector3.forward : Vector3.right).normalized;
            float len = 0f;
            for (int i = 0; i < n; i++)
            {
                Vector3 tan = (path[Mathf.Min(i + 1, n - 1)] - path[Mathf.Max(i - 1, 0)]).normalized;
                Vector3 pn = nrm - tan * Vector3.Dot(nrm, tan);
                nrm = pn.sqrMagnitude > 1e-8f ? pn.normalized : nrm;
                Vector3 bin = Vector3.Cross(tan, nrm).normalized;
                if (i > 0) len += (path[i] - path[i - 1]).magnitude;
                float r = Mathf.Max(0.05f, radius(i / (float)(n - 1)));
                for (int s = 0; s <= sides; s++)
                {
                    float ang = s / (float)sides * 6.2831853f;
                    Vector3 dir = nrm * Mathf.Cos(ang) + bin * Mathf.Sin(ang);
                    vs.Add(AsaRig.W(path[i] + dir * r) - pivot);
                    ns.Add(AsaRig.WN(dir));
                    uv.Add(new Vector2(s / (float)sides * uRepeat, len * vPerPx));
                }
            }
            for (int i = 0; i < n - 1; i++)
                for (int s = 0; s < sides; s++)
                {
                    int a = b0 + i * (sides + 1) + s, b = a + 1, c = a + sides + 1, d = c + 1;
                    AsaRig.Quad(tris, vs, ns, a, b, d, c);
                }
        }

        public static Mesh Build(Vector3 pivot)
        {
            var vs = new List<Vector3>(); var ns = new List<Vector3>(); var uv = new List<Vector2>();
            var bark = new List<int>(); var strand = new List<int>(); var glow = new List<int>(); var leaves = new List<int>();
            const float vPerPx = 1f / 150f;

            // core
            int coreN = 90;
            var core = new Vector3[coreN];
            for (int i = 0; i < coreN; i++)
            {
                float y = Mathf.Lerp(YBottom, YShaftTop, i / (float)(coreN - 1));
                core[i] = new Vector3(AxisX(y) + 1.5f * Mathf.Sin(y * 0.021f), y, ZS + 1.5f * Mathf.Cos(y * 0.017f));
            }
            PathTube(vs, ns, uv, bark, core, t => 13.5f * Mathf.Min(1f, 0.35f + t * 25f), 10, 2f, vPerPx, pivot);

            // three vines wound round the core
            for (int k = 0; k < 3; k++)
            {
                int n = 200;
                var path = new Vector3[n];
                float phase = k * 2.094f, pitch = 240f + k * 22f;
                for (int i = 0; i < n; i++)
                {
                    float y = Mathf.Lerp(YBottom - 4f, YShaftTop - 6f, i / (float)(n - 1));
                    float ang = phase + (YBottom - y) / pitch * 6.2832f;
                    float rr = 12.5f + 2.2f * Mathf.Sin(y * 0.02f + k * 1.7f);
                    path[i] = new Vector3(AxisX(y) + Mathf.Cos(ang) * rr, y, ZS + Mathf.Sin(ang) * rr);
                }
                float baseR = k == 0 ? 10f : (k == 1 ? 9f : 7.5f);
                int kk = k;
                PathTube(vs, ns, uv, bark, path, t => baseR * (0.82f + 0.36f * AsaImg.Noise(t * 37f, kk * 5.3f)) * Mathf.Min(1f, 0.3f + t * 30f), 9, 2f, vPerPx, pivot);
            }

            // cage of four prongs round the crystal, twisting up to the tip
            for (int k = 0; k < 4; k++)
            {
                int n = 48;
                var path = new Vector3[n];
                for (int i = 0; i < n; i++)
                {
                    float t = i / (float)(n - 1);
                    float y = Mathf.Lerp(YShaftTop + 6f, YTip + k * 5f, t);
                    float bulge = Mathf.Lerp(12f, 3f, t) + 46f * Mathf.Pow(Mathf.Sin(Mathf.PI * t), 0.85f);
                    float ang = k * 1.5708f + 0.6f + t * 2.3f;
                    path[i] = new Vector3(AxisX(y) + Mathf.Cos(ang) * bulge, y, ZS + Mathf.Sin(ang) * bulge);
                }
                PathTube(vs, ns, uv, bark, path, t => Mathf.Lerp(11f, 4f, t), 9, 2f, vPerPx, pivot);
            }

            // thin glowing strand winding the other way up the shaft
            {
                int n = 220;
                var path = new Vector3[n];
                for (int i = 0; i < n; i++)
                {
                    float y = Mathf.Lerp(1380f, YShaftTop - 20f, i / (float)(n - 1));
                    float ang = 1f - (YBottom - y) / 300f * 6.2832f;
                    path[i] = new Vector3(AxisX(y) + Mathf.Cos(ang) * 21.5f, y, ZS + Mathf.Sin(ang) * 21.5f);
                }
                PathTube(vs, ns, uv, strand, path, t => 2.4f * Mathf.Min(1f, Mathf.Min(t, 1f - t) * 12f + 0.15f), 6, 1f, vPerPx, pivot);
            }

            // crystal: a six-sided double pyramid, flat faces
            {
                const int sides = 6; const float rad = 22f, halfH = 44f;
                Vector3 c = CrystalPx;
                for (int s = 0; s < sides; s++)
                {
                    float a0 = s / (float)sides * 6.2832f, a1 = (s + 1) / (float)sides * 6.2832f;
                    Vector3 p0 = c + new Vector3(Mathf.Cos(a0) * rad, 0f, Mathf.Sin(a0) * rad);
                    Vector3 p1 = c + new Vector3(Mathf.Cos(a1) * rad, 0f, Mathf.Sin(a1) * rad);
                    for (int half = 0; half < 2; half++)
                    {
                        Vector3 apex = c + new Vector3(0f, half == 0 ? -halfH : halfH * 0.8f, 0f);
                        Vector3 w0 = AsaRig.W(p0) - pivot, w1 = AsaRig.W(p1) - pivot, wa = AsaRig.W(apex) - pivot;
                        Vector3 centreW = AsaRig.W(c) - pivot;
                        Vector3 fn = Vector3.Cross(w1 - w0, wa - w0).normalized;
                        if (Vector3.Dot(fn, (w0 + w1 + wa) / 3f - centreW) < 0f) fn = -fn;
                        int b0 = vs.Count;
                        vs.Add(w0); vs.Add(w1); vs.Add(wa);
                        ns.Add(fn); ns.Add(fn); ns.Add(fn);
                        uv.Add(new Vector2(0.2f, 0.2f)); uv.Add(new Vector2(0.8f, 0.2f)); uv.Add(new Vector2(0.5f, 0.9f));
                        if (Vector3.Dot(Vector3.Cross(w1 - w0, wa - w0), fn) >= 0f) { glow.Add(b0); glow.Add(b0 + 1); glow.Add(b0 + 2); }
                        else { glow.Add(b0); glow.Add(b0 + 2); glow.Add(b0 + 1); }
                    }
                }
            }

            // leaves (flat diamonds; the material is double-sided)
            float[] leafData =
            {
                // x, y, size
                148, 224, 26,   132, 208, 22,   262, 66, 28,   288, 88, 30,   248, 82, 18,   300, 114, 16,
            };
            for (int i = 0; i < leafData.Length / 3; i++)
            {
                Vector3 c = new Vector3(leafData[i * 3], leafData[i * 3 + 1], ZS + 6f - i * 3f);
                float size = leafData[i * 3 + 2];
                Vector2 d2 = new Vector2(c.x - 213f, c.y - 150f).normalized;
                Vector3 dir = new Vector3(d2.x, d2.y, 0.15f * (i % 2 == 0 ? 1f : -1f)).normalized;
                Vector3 perp = new Vector3(-d2.y, d2.x, 0f);
                Vector3 tip = c + dir * size, baseP = c - dir * size * 0.6f, l = c + perp * size * 0.42f, r = c - perp * size * 0.42f;
                int b0 = vs.Count;
                Vector3 nw = AsaRig.WN(Vector3.Cross(dir, perp).normalized);
                if (nw.z < 0f) nw = -nw;
                vs.Add(AsaRig.W(baseP) - pivot); vs.Add(AsaRig.W(l) - pivot); vs.Add(AsaRig.W(tip) - pivot); vs.Add(AsaRig.W(r) - pivot);
                ns.Add(nw); ns.Add(nw); ns.Add(nw); ns.Add(nw);
                uv.Add(new Vector2(0.5f, 0f)); uv.Add(new Vector2(0f, 0.5f)); uv.Add(new Vector2(0.5f, 1f)); uv.Add(new Vector2(1f, 0.5f));
                AsaRig.Quad(leaves, vs, ns, b0, b0 + 1, b0 + 2, b0 + 3);
                // the other face (single-sided toon surface): same corners, opposite normal
                int b1 = vs.Count;
                for (int k = 0; k < 4; k++) { vs.Add(vs[b0 + k]); ns.Add(-nw); uv.Add(uv[b0 + k]); }
                AsaRig.Quad(leaves, vs, ns, b1, b1 + 1, b1 + 2, b1 + 3);
            }

            return AsaRig.ListMesh("AsaStaff", vs, ns, uv, bark, strand, glow, leaves);
        }

        /// <summary>
        /// Bark texture cut from the clean lower stretch of the staff in the front picture (the cylinder shading
        /// across it is divided out). Tiled with mirror wrapping, so it has no seam.
        /// </summary>
        public static Color32[] BarkTexture(AsaRefView front, int W, int H)
        {
            var o = new Color32[W * H];
            var lum = new float[W];
            var acc = new float[W * H * 3];
            for (int y = 0; y < H; y++)
            {
                float py = Mathf.Lerp(1200f, 1495f, y / (float)(H - 1));
                for (int x = 0; x < W; x++)
                {
                    float px = AxisX(py) + 4f + Mathf.Lerp(-14f, 14f, x / (float)(W - 1));
                    front.SampleRaw(px, py, out float r, out float g, out float b);
                    int k = (y * W + x) * 3;
                    acc[k] = r; acc[k + 1] = g; acc[k + 2] = b;
                    lum[x] += r * 0.299f + g * 0.587f + b * 0.114f;
                }
            }
            float mean = 0f;
            for (int x = 0; x < W; x++) { lum[x] /= H; mean += lum[x]; }
            mean /= W;
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    float gain = Mathf.Clamp(mean / Mathf.Max(lum[x], 8f), 0.6f, 1.8f);
                    int k = (y * W + x) * 3;
                    o[y * W + x] = new Color32((byte)Mathf.Clamp(acc[k] * gain, 0f, 255f), (byte)Mathf.Clamp(acc[k + 1] * gain, 0f, 255f), (byte)Mathf.Clamp(acc[k + 2] * gain, 0f, 255f), 255);
                }
            return o;
        }

        /// <summary>A small round stone plinth: top surface at +topY, skirt sunk below the ground for slopes.</summary>
        public static Mesh BuildPlinth(float topY)
        {
            float[] prof = { 0f, topY, 0.39f, topY, 0.425f, topY - 0.02f, 0.44f, 0.03f, 0.475f, 0.0f, 0.48f, -0.3f };
            const int sides = 40;
            var vs = new List<Vector3>(); var uv = new List<Vector2>(); var tris = new List<int>();
            int rings = prof.Length / 2;
            for (int k = 0; k < rings; k++)
                for (int s = 0; s <= sides; s++)
                {
                    float ang = s / (float)sides * 6.2831853f;
                    vs.Add(new Vector3(Mathf.Cos(ang) * prof[k * 2], prof[k * 2 + 1], Mathf.Sin(ang) * prof[k * 2]));
                    uv.Add(new Vector2(s / (float)sides * 4f, k / (float)(rings - 1) * 2f));
                }
            for (int k = 0; k < rings - 1; k++)
                for (int s = 0; s < sides; s++)
                {
                    int a = k * (sides + 1) + s, b = a + 1, c = a + sides + 1, d = c + 1;
                    // outward/upward faces: ring k is inside/above ring k+1
                    tris.Add(a); tris.Add(b); tris.Add(c);
                    tris.Add(b); tris.Add(d); tris.Add(c);
                }
            return AsaRig.ListMesh("AsaPlinth", vs, null, uv, tris);
        }
    }
}

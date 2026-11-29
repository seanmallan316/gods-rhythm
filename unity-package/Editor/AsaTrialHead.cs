using System;
using System.Collections.Generic;
using UnityEngine;

namespace GodsRhythm.EditorTools
{
    /// <summary>
    /// Asa's head and neck: stacked superellipse rings fitted to the front picture (width) and the two profile
    /// pictures (front and back depth), with smooth facial relief (brow, eye sockets, nose, lips, chin, cheeks,
    /// ears) placed where the features sit in the front picture. The front picture looks slightly up at him, so
    /// the head is authored level (matching the profiles) and then sheared back ~8 degrees to match the front.
    /// </summary>
    internal class AsaHead
    {
        public const float CXH = 508f;   // face centre line in the front picture
        public const float ZH = -20f;    // head axis (just in front of the ear) relative to the body axis
        public const float Expo = 2.25f;
        public const float ShearK = 0.14f, ShearPivot = 95f;
        public const float NeckY = 258f;

        // level-head height (front-picture pixels at the face plane), half-width, front depth, back depth
        protected float[] KY = { 26, 28, 36, 50, 70, 90, 110, 135, 160, 185, 205, 220, 230, 245, 265, 300 };
        protected float[] KW = { 0.5f, 22, 40, 54, 64, 69, 71, 70, 64, 55, 45, 36, 40, 44, 45, 47 };
        protected float[] KF = { 0.5f, 30, 55, 78, 96, 102, 104, 100, 101, 103, 101, 92, 66, 52, 50, 50 };
        protected float[] KB = { 0.5f, 30, 58, 78, 90, 94, 94, 90, 80, 66, 56, 52, 52, 48, 48, 50 };
        private float[] ty;

        // features, front-picture pixels
        public static readonly Vector2 EyeR = new Vector2(478f, 133f); // his right eye (picture-left)
        public static readonly Vector2 EyeL = new Vector2(540f, 133f);
        public const float NoseTipY = 158f, MouthY = 187.5f, ChinY = 228f;

        protected void Init() { ty = AsaRig.BakeCR(KY, AsaRig.TabN); }
        public AsaHead() { Init(); }

        /// <summary>Smooth interpolation of a key table as a function of level height.</summary>
        protected static float Herm(float[] xs, float[] ys, float x)
        {
            int n = xs.Length;
            if (x <= xs[0]) return ys[0];
            if (x >= xs[n - 1]) return ys[n - 1];
            int i = 0;
            while (i < n - 2 && x > xs[i + 1]) i++;
            float h = xs[i + 1] - xs[i];
            float t = (x - xs[i]) / h;
            float m0 = (ys[i + 1] - ys[Mathf.Max(i - 1, 0)]) / (xs[i + 1] - xs[Mathf.Max(i - 1, 0)]);
            float m1 = (ys[Mathf.Min(i + 2, n - 1)] - ys[i]) / (xs[Mathf.Min(i + 2, n - 1)] - xs[i]);
            float t2 = t * t, t3 = t2 * t;
            return (2f * t3 - 3f * t2 + 1f) * ys[i] + (t3 - 2f * t2 + t) * h * m0 + (-2f * t3 + 3f * t2) * ys[i + 1] + (t3 - t2) * h * m1;
        }

        public float YL(float v) { return AsaRig.Tab(ty, v); }
        public float HalfWidth(float yl) { return Herm(KY, KW, yl); }
        protected static float ShearAt(float yl) { return ShearK * (1f - AsaImg.Smooth(212f, 262f, yl)); }

        /// <summary>Facial relief in pixels of forward displacement at an offset from the face centre line.</summary>
        protected virtual float Relief(float xo, float y, float d)
        {
            float f = AsaImg.Smooth(0f, 0.4f, d);
            if (f <= 0f) return 0f;
            float ax = Mathf.Abs(xo);
            float r = 0f;
            // nose: bridge rising to the tip, then a sharp drop under it
            float hN, sN = Mathf.Lerp(8f, 12.5f, Mathf.Clamp01((y - 118f) / 40f));
            if (y < 118f) hN = 5f * Mathf.Exp(-(118f - y) * (118f - y) / 81f);
            else if (y <= NoseTipY) hN = Mathf.Lerp(5f, 21f, Mathf.Pow((y - 118f) / 40f, 1.3f));
            else hN = 21f * Mathf.Exp(-(y - NoseTipY) * (y - NoseTipY) / 30f);
            r += hN * Mathf.Exp(-0.5f * xo * xo / (sN * sN));
            r += 7f * AsaImg.Gauss(ax - 12f, y - 160f, 6.5f, 6f);            // nostril wings
            r -= 7f * AsaImg.Gauss(ax - 31.5f, y - 133f, 17f, 10f);          // eye sockets
            r += 3.5f * AsaImg.Gauss(ax - 31.5f, y - 133f, 10f, 6f);         // lids over the eyeballs
            r += 3.5f * AsaImg.Gauss(ax - 30f, y - 114f, 22f, 6f);           // brow ridge
            r += 3f * AsaImg.Gauss(ax - 44f, y - 158f, 18f, 16f);            // cheekbones
            r -= 2f * AsaImg.Gauss(xo, y - 171f, 10f, 4f);                   // under the nose
            r += 4.5f * AsaImg.Gauss(xo, y - 183f, 20f, 4f);                 // upper lip
            r += 4.5f * AsaImg.Gauss(xo, y - 192f, 17f, 4.5f);               // lower lip
            r -= 3f * AsaImg.Gauss(xo, y - MouthY, 24f, 2.2f);               // mouth line
            r -= 2.5f * AsaImg.Gauss(xo, y - 201f, 16f, 4f);                 // dip above the chin
            r += 5f * AsaImg.Gauss(xo, y - 212f, 17f, 11f);                  // chin
            return r * f;
        }

        protected virtual bool HasEars { get { return true; } }

        public Vector3 P(float u, float v)
        {
            float yl = YL(v);
            AsaTube.Lat(u, Expo, out float a, out float d);
            float hw = Herm(KY, KW, yl);
            float depth = d >= 0f ? Herm(KY, KF, yl) : Herm(KY, KB, yl);
            float xo = hw * a;
            float zr = depth * d + Relief(xo, yl, d);
            if (HasEars)
            {
                float ear = AsaImg.Gauss(d + 0.12f, yl - 165f, 0.17f, 17f) * AsaImg.Smooth(0.55f, 0.9f, Mathf.Abs(a));
                xo += Mathf.Sign(a) * 16f * ear;
                zr -= 7f * ear;
            }
            return new Vector3(CXH + xo, yl + ShearAt(yl) * (ShearPivot - zr), ZH + zr);
        }

        public Vector3 Centre(float u, float v)
        {
            float yl = YL(v);
            return new Vector3(CXH, yl + ShearAt(yl) * ShearPivot, ZH);
        }

        private float FrontZ(float xo, float yl)
        {
            float hw = Mathf.Max(1f, Herm(KY, KW, yl));
            float a = Mathf.Clamp(xo / hw, -0.999f, 0.999f);
            float d = Mathf.Pow(Mathf.Max(0f, 1f - Mathf.Pow(Mathf.Abs(a), Expo)), 1f / Expo);
            return Herm(KY, KF, yl) * d + Relief(xo, yl, d);
        }

        /// <summary>The point on the face seen at a front-picture pixel, pushed out of the skin by <paramref name="lift"/> pixels.</summary>
        public Vector3 FrontPoint(float x, float y, float lift)
        {
            float xo = x - CXH, yl = y, zr = 0f;
            for (int i = 0; i < 5; i++)
            {
                zr = FrontZ(xo, yl);
                yl = y - ShearAt(yl) * (ShearPivot - zr);
            }
            zr = FrontZ(xo, yl);
            return new Vector3(x, y, ZH + zr + lift);
        }

        protected static float FaceEmit(float x, float y, float r, float g, float b)
        {
            // the iridescent scale marks glow a little; the eyes must not
            if (Mathf.Abs(y - 133f) < 11f && (Mathf.Abs(x - EyeR.x) < 21f || Mathf.Abs(x - EyeL.x) < 21f)) return 0f;
            return AsaRig.Glow(r, g, b) * 0.8f;
        }

        /// <summary>Front, both profiles and the back picture projected orthographically (each with its own offsets).</summary>
        protected void ShadeViews(float yl, Vector3 p, Vector3 n, ref AsaTexel o, bool emit)
        {
            float zr = p.z - ZH;
            if (n.z > 0f) AsaRig.Acc(ref o, AsaRig.Front, p.x, p.y, n.z * n.z * 1.5f, emit ? (Func<float, float, float, float, float, float>)FaceEmit : null);
            float sx = Mathf.Abs(n.x), ws = sx * sx * sx * sx * sx;
            if (n.x > 0f) AsaRig.Acc(ref o, AsaRig.SideL, 535f - zr, yl - 15f, ws);        // his left side: profile facing picture-left
            else if (n.x < 0f) AsaRig.Acc(ref o, AsaRig.SideR, 470f + zr, yl - 3f, ws);    // his right side: profile facing picture-right
            if (n.z < 0f) AsaRig.Acc(ref o, AsaRig.Back, 477f - (p.x - CXH) * 0.963f, 13f + (yl - 10f) * 0.963f, n.z * n.z);
        }

        public virtual void Shade(float u, float v, Vector3 p, Vector3 n, ref AsaTexel o)
        {
            ShadeViews(YL(v), p, n, ref o, true);
            if (o.w < 0.03f) AsaRig.Acc(ref o, AsaRig.Front, p.x, p.y, 0.03f);
        }
    }

    /// <summary>The scalp cap: the head's hair volume as a shell just outside the skull, textured from the hair in the pictures and cut off (alpha) along the hairline.</summary>
    internal sealed class AsaHairCap : AsaHead
    {
        public AsaHairCap()
        {
            KY = new float[] { 12, 15, 22, 34, 56, 80, 110, 140, 170, 200, 228, 250 };
            KW = new float[] { 0.5f, 20, 44, 62, 76, 82, 82, 79, 72, 62, 54, 50 };
            KF = new float[] { 0.5f, 22, 52, 84, 106, 113, 113, 106, 98, 84, 70, 58 };
            KB = new float[] { 0.5f, 22, 52, 86, 104, 110, 112, 110, 104, 92, 76, 62 };
            Init();
        }

        protected override float Relief(float xo, float y, float d) { return 0f; }
        protected override bool HasEars { get { return false; } }

        /// <summary>Lowest level height the hair reaches at a given place round the head (forehead high, sideburns, nape low).</summary>
        public float Low(float u)
        {
            AsaTube.Lat(u, Expo, out float a, out float d);
            float y = d > 0f ? Mathf.Lerp(160f, 88f, AsaImg.Smooth(0.1f, 0.8f, d)) : Mathf.Lerp(160f, 246f, AsaImg.Smooth(-0.05f, -0.5f, d));
            return y + (AsaImg.Noise(u * 60f, 1.3f) - 0.5f) * 16f;
        }

        public override void Shade(float u, float v, Vector3 p, Vector3 n, ref AsaTexel o)
        {
            float yl = YL(v);
            if (yl > Low(u)) o.alpha = 0f;
            ShadeViews(yl, p, n, ref o, false);
            if (n.y < 0f)
            {
                // crown: seen edge-on in every picture, so lay the front picture's hair over it like a top-down map
                float zr = p.z - ZH;
                AsaRig.Acc(ref o, AsaRig.Front, CXH + (p.x - CXH) * 0.85f, 20f + Mathf.Clamp01((zr + 110f) / 220f) * 40f, n.y * n.y * 0.8f);
            }
            if (o.w < 0.03f) AsaRig.Acc(ref o, AsaRig.Front, CXH + (p.x - CXH) * 0.6f, 45f, 0.03f);
        }
    }

    /// <summary>Hair strands, brows, lashes, eyes: the small card geometry that sits on the head.</summary>
    internal static class AsaHairWork
    {
        /// <summary>How far (pixels) the curls stand out beyond the scalp cap at each picture row, read from the front silhouette.</summary>
        public static float[] HairReach(AsaRefView front, AsaHairCap cap)
        {
            var reach = new float[260];
            for (int y = 0; y < reach.Length; y++)
            {
                float r = 26f;
                if (front != null && front.RowExtent(y, 340f, 680f, out float xl, out float xr) && xr - xl > 60f)
                    r = (xr - xl) * 0.5f - cap.HalfWidth(y);
                reach[y] = Mathf.Clamp(r, 14f, 55f);
            }
            var sm = new float[reach.Length];
            for (int y = 0; y < reach.Length; y++)
            {
                float s = 0f; int c = 0;
                for (int k = -6; k <= 6; k++) { int j = Mathf.Clamp(y + k, 0, reach.Length - 1); s += reach[j]; c++; }
                sm[y] = s / c;
            }
            return sm;
        }

        /// <summary>
        /// Several hundred curled ribbon strands rooted in the scalp cap: each follows a helix that leaves the head
        /// along the surface normal and droops, sized so the curls fill the hair silhouette of the front picture.
        /// </summary>
        public static Mesh BuildStrands(AsaHairCap cap, float[] reach, Vector3 pivot, int strands, int segs)
        {
            var rng = new System.Random(4711);
            Func<float, float, float> R = (lo, hi) => lo + (hi - lo) * (float)rng.NextDouble();
            var vs = new List<Vector3>(strands * (segs + 1) * 2);
            var ns = new List<Vector3>(vs.Capacity);
            var uv = new List<Vector2>(vs.Capacity);
            var tris = new List<int>(strands * segs * 6);
            Func<float, float, Vector3> P = cap.P, C = cap.Centre;
            Vector3 down = new Vector3(0f, 1f, 0f); // picture space: y grows downward
            var pts = new Vector3[segs + 1];
            int made = 0;
            for (int attempt = 0; attempt < strands * 12 && made < strands; attempt++)
            {
                float u = R(0f, 1f), v = R(0.03f, 1f);
                float yl = cap.YL(v);
                if (yl > cap.Low(u) - 5f) continue;
                Vector3 nrm = AsaImg.SurfNormal(P, C, u, v, true);
                Vector3 root = P(u, v) - nrm * 7f;
                AsaTube.Lat(u, AsaHead.Expo, out float la, out float ld);
                bool fringe = ld > 0.35f && yl > 40f;  // over the forehead: short locks falling forward
                bool lockStrand = rng.Next(10) < 8;    // thick curl clumps; the rest are fine flyaway strands
                float rc = reach[Mathf.Clamp((int)root.y, 0, reach.Length - 1)];
                bool temple = !fringe && ld > -0.2f && yl > 105f; // beside the face: keep the cheek and ear clear
                float len = Mathf.Min(92f, (rc * 1.1f + 12f) / 0.55f * R(0.75f, 1.1f)) * (fringe ? 0.3f : (temple ? 0.5f : 1f));
                if (fringe && yl > 72f) continue;      // nothing rooted low on the forehead: the brows stay clear
                Vector3 tang = Vector3.Cross(nrm, down);
                tang = tang.sqrMagnitude > 1e-4f ? tang.normalized : new Vector3(1f, 0f, 0f);
                Vector3 dir;
                if (fringe) dir = nrm * 0.25f + down * R(0.6f, 1f) + tang * R(-0.6f, 0.6f);
                else if (lockStrand) dir = nrm * R(0.3f, 0.6f) + down * R(0.2f, 0.8f) + tang * R(-0.7f, 0.7f);
                else dir = nrm * 0.8f + down * R(0.1f, 0.6f) + tang * R(-0.5f, 0.5f);
                if (temple) dir += new Vector3(0f, 0f, -0.7f); // sweep back, away from the face
                dir = dir.normalized;
                Vector3 e1 = Vector3.Cross(dir, tang);
                e1 = e1.sqrMagnitude > 1e-4f ? e1.normalized : new Vector3(0f, 0f, 1f);
                Vector3 e2 = Vector3.Cross(dir, e1).normalized;
                float rad = lockStrand ? R(9f, 16f) : R(4f, 8f);
                float turns = (lockStrand ? R(0.9f, 1.5f) : R(1f, 1.8f)) * (rng.Next(2) == 0 ? 1f : -1f);
                float phase = R(0f, 6.283f), width = lockStrand ? R(18f, 28f) : R(8f, 12f);
                int column = lockStrand ? rng.Next(2) : 2 + rng.Next(2);
                for (int s = 0; s <= segs; s++)
                {
                    float t = s / (float)segs;
                    float ang = phase + 6.2832f * turns * t;
                    pts[s] = root + dir * (len * t) + (e1 * Mathf.Cos(ang) + e2 * Mathf.Sin(ang)) * (rad * Mathf.Min(1f, t * 3.5f)) + down * (6f * t * t);
                }
                int b0 = vs.Count;
                for (int s = 0; s <= segs; s++)
                {
                    float t = s / (float)segs;
                    Vector3 tan = (pts[Mathf.Min(s + 1, segs)] - pts[Mathf.Max(s - 1, 0)]).normalized;
                    Vector3 outw = pts[s] - C(u, v);
                    outw = outw.sqrMagnitude > 1e-4f ? outw.normalized : nrm;
                    Vector3 side = Vector3.Cross(tan, outw);
                    side = side.sqrMagnitude > 1e-5f ? side.normalized : e1;
                    Vector3 fn = Vector3.Cross(side, tan).normalized;
                    if (Vector3.Dot(fn, outw) < 0f) fn = -fn;
                    float w = width * (1f - 0.55f * t * t) * 0.5f;
                    Vector3 nw = AsaRig.WN((fn + outw * 0.6f).normalized);
                    vs.Add(AsaRig.W(pts[s] - side * w) - pivot); ns.Add(nw); uv.Add(new Vector2((column + 0.04f) / 4f, t));
                    vs.Add(AsaRig.W(pts[s] + side * w) - pivot); ns.Add(nw); uv.Add(new Vector2((column + 0.96f) / 4f, t));
                }
                for (int s = 0; s < segs; s++)
                {
                    int a = b0 + s * 2;
                    AsaRig.Quad(tris, vs, ns, a, a + 1, a + 3, a + 2);
                }
                made++;
            }
            return AsaRig.ListMesh("AsaHairStrands", vs, ns, uv, tris);
        }

        /// <summary>
        /// Procedural hair-card texture: four columns, each a lock of about nine fine wavy fibres (opaque fibres,
        /// clear gaps, thinning to the tips), dark at the root and lighter at the tip, in the auburn sampled from
        /// the picture. Also returns the matching normal map (round fibres) so highlights run along the hair.
        /// </summary>
        public static void StrandTexture(Color baseCol, int size, out Color32[] albedo, out Color32[] normal)
        {
            albedo = new Color32[size * size];
            normal = new Color32[size * size];
            var height = new float[size * size];
            int cw = size / 4;
            var rng = new System.Random(99);
            byte br = (byte)(Mathf.Clamp01(baseCol.r) * 255f), bg = (byte)(Mathf.Clamp01(baseCol.g) * 255f), bb = (byte)(Mathf.Clamp01(baseCol.b) * 255f);
            for (int i = 0; i < albedo.Length; i++) albedo[i] = new Color32(br, bg, bb, 0);
            for (int col = 0; col < 4; col++)
            {
                // columns 0-1: dense locks (curl clumps); columns 2-3: a few fine separate hairs (flyaways)
                bool dense = col < 2;
                int fibres = dense ? 14 : 7;
                for (int f = 0; f < fibres; f++)
                {
                    float x0 = cw * (0.08f + 0.84f * (f + (float)rng.NextDouble() * 0.7f) / fibres);
                    float th = cw * (dense ? 0.040f + 0.035f * (float)rng.NextDouble() : 0.022f + 0.02f * (float)rng.NextDouble());
                    float amp = cw * (0.012f + 0.025f * (float)rng.NextDouble());
                    float freq = 5f + 9f * (float)rng.NextDouble(), ph = 6.28f * (float)rng.NextDouble();
                    float vEnd = (dense ? 0.8f : 0.7f) + (dense ? 0.2f : 0.3f) * (float)rng.NextDouble();
                    float tone = 0.72f + 0.5f * (float)rng.NextDouble();
                    for (int y = 0; y < size; y++)
                    {
                        float v = y / (float)(size - 1);
                        if (v > vEnd) break;
                        float xc = x0 + amp * Mathf.Sin(v * freq + ph);
                        xc = Mathf.Lerp(xc, cw * 0.5f, v * v * 0.45f);
                        float thv = th * Mathf.Lerp(1.15f, 0.45f, v / vEnd) * (v > vEnd - 0.08f ? (vEnd - v) / 0.08f : 1f);
                        if (thv < 0.3f) continue;
                        int xa = Mathf.Max(0, Mathf.FloorToInt(xc - thv - 1f)), xb = Mathf.Min(cw - 1, Mathf.CeilToInt(xc + thv + 1f));
                        float shade = Mathf.Lerp(0.5f, 1.08f, v) * tone * (1f + 0.3f * Mathf.Exp(-(v - 0.45f) * (v - 0.45f) / 0.012f));
                        for (int x = xa; x <= xb; x++)
                        {
                            float dx = Mathf.Abs(x + 0.5f - xc) / thv;
                            float al = Mathf.Clamp01((1.15f - dx) * 2.2f);
                            if (al <= 0f) continue;
                            int idx = y * size + col * cw + x;
                            float hgt = Mathf.Sqrt(Mathf.Max(0f, 1f - Mathf.Min(1f, dx) * Mathf.Min(1f, dx)));
                            if (al * 255f < albedo[idx].a && hgt < height[idx]) continue;
                            height[idx] = Mathf.Max(height[idx], hgt);
                            float sh = shade * (0.8f + 0.2f * hgt);
                            albedo[idx] = new Color32(
                                (byte)Mathf.Clamp(baseCol.r * sh * 255f, 0f, 255f),
                                (byte)Mathf.Clamp(baseCol.g * sh * 255f, 0f, 255f),
                                (byte)Mathf.Clamp(baseCol.b * sh * 255f, 0f, 255f),
                                (byte)Mathf.Max(albedo[idx].a, al * 255f));
                        }
                    }
                }
            }
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float l = height[y * size + Mathf.Max(x - 1, 0)], r = height[y * size + Mathf.Min(x + 1, size - 1)];
                    float nx = (l - r) * 1.6f, nz = 1f;
                    float inv = 1f / Mathf.Sqrt(nx * nx + nz * nz);
                    normal[y * size + x] = new Color32((byte)((nx * inv * 0.5f + 0.5f) * 255f), 128, (byte)((nz * inv * 0.5f + 0.5f) * 255f), 255);
                }
        }

        private static void Strip(AsaHead head, Vector2[] line, int steps, float up, float downAmt, float liftTop, float liftBottom,
            bool uvAlong, Vector3 pivot, List<Vector3> vs, List<Vector3> ns, List<Vector2> uv, List<int> tris)
        {
            int b0 = vs.Count;
            for (int s = 0; s <= steps; s++)
            {
                float f = s / (float)steps * (line.Length - 1);
                int i = Mathf.Min((int)f, line.Length - 2);
                Vector2 q = Vector2.Lerp(line[i], line[i + 1], f - i);
                float t = s / (float)steps;
                vs.Add(AsaRig.W(head.FrontPoint(q.x, q.y - up, liftTop)) - pivot);
                vs.Add(AsaRig.W(head.FrontPoint(q.x, q.y + downAmt, liftBottom)) - pivot);
                ns.Add(new Vector3(0f, 0f, 1f)); ns.Add(new Vector3(0f, 0f, 1f)); // the face looks down +Z
                if (uvAlong) { uv.Add(new Vector2(0.52f, 0.1f + t * 0.5f)); uv.Add(new Vector2(0.73f, 0.1f + t * 0.5f)); } // fine fibres run along the strip
                else { uv.Add(new Vector2(t, 0.55f)); uv.Add(new Vector2(t, 0.05f)); }                                     // fibres stand up from the strip
            }
            for (int s = 0; s < steps; s++)
            {
                int a = b0 + s * 2;
                AsaRig.Quad(tris, vs, ns, a, a + 1, a + 3, a + 2); // the material is double-sided
            }
        }

        /// <summary>Eyebrow and upper-lash card strips laid on the face exactly where the front picture has them.</summary>
        public static Mesh BuildBrowsAndLashes(AsaHead head, Vector3 pivot)
        {
            var vs = new List<Vector3>(); var ns = new List<Vector3>(); var uv = new List<Vector2>(); var tris = new List<int>();
            var browR = new[] { new Vector2(452f, 119.5f), new Vector2(464f, 114.5f), new Vector2(477f, 112.5f), new Vector2(489f, 113f), new Vector2(498f, 114.5f) };
            var browL = new[] { new Vector2(520f, 114.5f), new Vector2(530f, 113f), new Vector2(543f, 112.5f), new Vector2(556f, 115f), new Vector2(566f, 121f) };
            Strip(head, browR, 10, 3f, 3f, 1.3f, 1.3f, true, pivot, vs, ns, uv, tris);
            Strip(head, browL, 10, 3f, 3f, 1.3f, 1.3f, true, pivot, vs, ns, uv, tris);
            var lashR = new[] { new Vector2(461f, 133f), new Vector2(468f, 128.5f), new Vector2(478f, 126.8f), new Vector2(488f, 128.3f), new Vector2(496f, 133f) };
            var lashL = new[] { new Vector2(523f, 133f), new Vector2(531f, 128.3f), new Vector2(541f, 126.8f), new Vector2(551f, 128.5f), new Vector2(558f, 133f) };
            Strip(head, lashR, 10, 3.2f, 0.4f, 4.2f, 1.2f, false, pivot, vs, ns, uv, tris);
            Strip(head, lashL, 10, 3.2f, 0.4f, 4.2f, 1.2f, false, pivot, vs, ns, uv, tris);
            return AsaRig.ListMesh("AsaBrowsLashes", vs, ns, uv, tris);
        }

        public const float EyeHalfW = 18f, EyeHalfH = 8.5f;

        /// <summary>Two glossy lens patches bulging slightly out of the eye openings (wet-looking eyes with a real highlight).</summary>
        public static Mesh BuildEyes(AsaHead head, Vector3 pivot)
        {
            var vs = new List<Vector3>(); var ns = new List<Vector3>(); var uv = new List<Vector2>(); var tris = new List<int>();
            const int nx = 16, ny = 10;
            for (int eye = 0; eye < 2; eye++)
            {
                Vector2 c = eye == 0 ? AsaHead.EyeR : AsaHead.EyeL;
                int b0 = vs.Count;
                for (int j = 0; j <= ny; j++)
                    for (int i = 0; i <= nx; i++)
                    {
                        float ex = i / (float)nx * 2f - 1f, ey = j / (float)ny * 2f - 1f;
                        float bulge = 0.7f + 1.5f * (1f - ex * ex) * (1f - ey * ey);
                        vs.Add(AsaRig.W(head.FrontPoint(c.x + ex * EyeHalfW, c.y + ey * EyeHalfH, bulge)) - pivot);
                        ns.Add(new Vector3(-ex * 0.35f, ey * -0.25f, 1f).normalized);
                        uv.Add(new Vector2((eye + (ex * 0.5f + 0.5f)) * 0.5f, 0.5f - ey * 0.5f));
                    }
                for (int j = 0; j < ny; j++)
                    for (int i = 0; i < nx; i++)
                    {
                        int a = b0 + j * (nx + 1) + i;
                        AsaRig.Quad(tris, vs, ns, a, a + 1, a + nx + 2, a + nx + 1);
                    }
            }
            return AsaRig.ListMesh("AsaEyes", vs, ns, uv, tris);
        }

        /// <summary>The eye texture: both eyes cut out of the front picture side by side, alpha-masked to the almond opening.</summary>
        public static Color32[] EyeTexture(AsaRefView front, int W, int H)
        {
            var o = new Color32[W * H];
            int half = W / 2;
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    int eye = x < half ? 0 : 1;
                    Vector2 c = eye == 0 ? AsaHead.EyeR : AsaHead.EyeL;
                    float ex = ((x - eye * half) + 0.5f) / half * 2f - 1f;
                    float ey = 1f - (y + 0.5f) / H * 2f; // matches BuildEyes: uv.y = 0.5 - ey / 2, ey > 0 = lower in the picture
                    front.SampleRaw(c.x + ex * EyeHalfW, c.y + ey * EyeHalfH, out float r, out float g, out float b);
                    float lim = 0.74f * Mathf.Pow(Mathf.Max(0f, 1f - ex * ex * 1.04f), 0.6f);
                    float al = Mathf.Clamp01((lim - Mathf.Abs(ey + 0.04f)) * 7f + 0.5f);
                    o[y * W + x] = new Color32((byte)Mathf.Clamp(r * 1.06f, 0f, 255f), (byte)Mathf.Clamp(g * 1.06f, 0f, 255f), (byte)Mathf.Clamp(b * 1.08f, 0f, 255f), (byte)(al * 255f));
                }
            return o;
        }
    }
}

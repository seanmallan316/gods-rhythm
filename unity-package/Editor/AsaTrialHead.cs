using System;
using System.Collections.Generic;
using UnityEngine;

namespace GodsRhythm.EditorTools
{
    /// <summary>
    /// Asa's head and neck: stacked superellipse rings fitted to the front picture (width) and the two profile
    /// pictures (front and back depth), with smooth, slightly simplified facial relief (brow, eye sockets, small
    /// nose, clear lips, chin, ears) placed where the features sit in the front picture. The front picture looks
    /// slightly up at him, so the head is authored level (matching the profiles) and then sheared back ~8 degrees.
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

        /// <summary>Fraction of the ring stack used at this place round the head (the hair cap stops at the hairline).</summary>
        protected virtual float VScale(float u) { return 1f; }

        /// <summary>Level height of the surface point (u, v).</summary>
        public float YLof(float u, float v) { return AsaRig.Tab(ty, v * VScale(u)); }

        /// <summary>The v (0..1 down the whole ring stack) whose level height is y.</summary>
        protected float InvYL(float y)
        {
            float lo = 0f, hi = 1f;
            for (int i = 0; i < 18; i++)
            {
                float mid = (lo + hi) * 0.5f;
                if (AsaRig.Tab(ty, mid) < y) lo = mid; else hi = mid;
            }
            return (lo + hi) * 0.5f;
        }

        public float HalfWidth(float yl) { return Herm(KY, KW, yl); }
        protected static float ShearAt(float yl) { return ShearK * (1f - AsaImg.Smooth(212f, 262f, yl)); }

        /// <summary>Facial relief in pixels of forward displacement at an offset from the face centre line.</summary>
        protected virtual float Relief(float xo, float y, float d)
        {
            float f = AsaImg.Smooth(0f, 0.4f, d);
            if (f <= 0f) return 0f;
            float ax = Mathf.Abs(xo);
            float r = 0f;
            // nose: a small one; bridge rising gently to the tip, then a soft drop under it
            float hN, sN = Mathf.Lerp(8f, 11.5f, Mathf.Clamp01((y - 118f) / 40f));
            if (y < 118f) hN = 4f * Mathf.Exp(-(118f - y) * (118f - y) / 81f);
            else if (y <= NoseTipY) hN = Mathf.Lerp(4f, 16f, Mathf.Pow((y - 118f) / 40f, 1.3f));
            else hN = 16f * Mathf.Exp(-(y - NoseTipY) * (y - NoseTipY) / 40f);
            r += hN * Mathf.Exp(-0.5f * xo * xo / (sN * sN));
            r += 3.5f * AsaImg.Gauss(ax - 11f, y - 160f, 7f, 6f);            // nostril wings (soft)
            r -= 6f * AsaImg.Gauss(ax - 31.5f, y - 133f, 19f, 11f);          // eye sockets
            r += 2.5f * AsaImg.Gauss(ax - 30f, y - 114f, 24f, 7f);           // brow ridge
            r += 1.5f * AsaImg.Gauss(ax - 44f, y - 160f, 22f, 20f);          // smooth cheeks
            r += 3.5f * AsaImg.Gauss(xo, y - 183f, 20f, 4.5f);               // upper lip
            r += 3.5f * AsaImg.Gauss(xo, y - 192f, 17f, 5f);                 // lower lip
            r -= 1.8f * AsaImg.Gauss(xo, y - MouthY, 24f, 2.6f);             // mouth line
            r -= 1.5f * AsaImg.Gauss(xo, y - 201f, 16f, 5f);                 // dip above the chin
            r += 4.5f * AsaImg.Gauss(xo, y - 212f, 18f, 12f);                // chin
            return r * f;
        }

        protected virtual bool HasEars { get { return true; } }

        public Vector3 P(float u, float v)
        {
            float yl = YLof(u, v);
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
            float yl = YLof(u, v);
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
            // the iridescent scale marks glint a little; the eyes and the hair must not
            if (Mathf.Abs(y - 133f) < 12f && (Mathf.Abs(x - EyeR.x) < 24f || Mathf.Abs(x - EyeL.x) < 24f)) return 0f;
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
            ShadeViews(YLof(u, v), p, n, ref o, true);
            if (o.w < 0.03f) AsaRig.Acc(ref o, AsaRig.Front, p.x, p.y, 0.03f);
        }
    }

    /// <summary>The scalp cap: the hair volume as a solid shell just outside the skull, ending along the hairline, textured from the hair in the pictures.</summary>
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
            return y + 6f * Mathf.Sin(u * 6.2832f * 9f) + 4f * Mathf.Sin(u * 6.2832f * 23f + 1f); // scalloped edge (periodic in u)
        }

        protected override float VScale(float u) { return InvYL(Low(u)); }

        public override void Shade(float u, float v, Vector3 p, Vector3 n, ref AsaTexel o)
        {
            float yl = YLof(u, v);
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

    /// <summary>Hair locks, brows and eyes: the small solid geometry that sits on the head.</summary>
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
        /// Chunky curl locks: a few hundred solid, flattened, tapering tubes that leave the scalp cap, curl in a
        /// helix and droop, sized so together they fill the hair silhouette of the front picture. Solid (not alpha
        /// cards), so they toon-light and outline like the rest of the world.
        /// </summary>
        public static Mesh BuildLocks(AsaHairCap cap, float[] reach, Vector3 pivot, int locks, int segs, int sides)
        {
            var rng = new System.Random(4711);
            Func<float, float, float> R = (lo, hi) => lo + (hi - lo) * (float)rng.NextDouble();
            var vs = new List<Vector3>(locks * (segs + 1) * (sides + 1));
            var ns = new List<Vector3>(vs.Capacity);
            var uv = new List<Vector2>(vs.Capacity);
            var tris = new List<int>(locks * segs * sides * 6);
            Func<float, float, Vector3> P = cap.P, C = cap.Centre;
            Vector3 down = new Vector3(0f, 1f, 0f); // picture space: y grows downward
            var pts = new Vector3[segs + 1];
            int made = 0;
            for (int attempt = 0; attempt < locks * 12 && made < locks; attempt++)
            {
                float u = R(0f, 1f), v = R(0.04f, 0.97f);
                float yl = cap.YLof(u, v);
                AsaTube.Lat(u, AsaHead.Expo, out float la, out float ld);
                bool fringe = ld > 0.35f && yl > 40f;               // over the forehead: short locks falling forward
                if (fringe && yl > 74f) continue;                   // nothing rooted low on the forehead: brows stay clear
                bool temple = !fringe && ld > -0.2f && yl > 105f;   // beside the face: keep the cheek and ear clear
                Vector3 nrm = AsaImg.SurfNormal(P, C, u, v, true);
                Vector3 root = P(u, v) - nrm * 9f;
                float rc = reach[Mathf.Clamp((int)root.y, 0, reach.Length - 1)];
                float len = Mathf.Min(96f, (rc * 1.1f + 14f) / 0.55f * R(0.8f, 1.15f)) * (fringe ? 0.36f : (temple ? 0.5f : 1f));
                Vector3 tang = Vector3.Cross(nrm, down);
                tang = tang.sqrMagnitude > 1e-4f ? tang.normalized : new Vector3(1f, 0f, 0f);
                Vector3 dir = fringe ? nrm * 0.3f + down * R(0.6f, 1f) + tang * R(-0.6f, 0.6f)
                                     : nrm * R(0.35f, 0.65f) + down * R(0.2f, 0.8f) + tang * R(-0.7f, 0.7f);
                if (temple) dir += new Vector3(0f, 0f, -0.7f); // sweep back, away from the face
                dir = dir.normalized;
                Vector3 e1 = Vector3.Cross(dir, tang);
                e1 = e1.sqrMagnitude > 1e-4f ? e1.normalized : new Vector3(0f, 0f, 1f);
                Vector3 e2 = Vector3.Cross(dir, e1).normalized;
                float rad = R(9f, 16f) * (fringe ? 0.6f : 1f);
                float turns = R(0.65f, 1.1f) * (rng.Next(2) == 0 ? 1f : -1f);
                float phase = R(0f, 6.283f), width = R(24f, 34f) * (fringe ? 0.8f : 1f), thick = R(15f, 21f);
                for (int s = 0; s <= segs; s++)
                {
                    float t = s / (float)segs;
                    float ang = phase + 6.2832f * turns * t;
                    pts[s] = root + dir * (len * t) + (e1 * Mathf.Cos(ang) + e2 * Mathf.Sin(ang)) * (rad * Mathf.Min(1f, t * 3f)) + down * (7f * t * t);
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
                    // plump in the middle, a blunt point at the tip
                    float taper = s == segs ? 0.02f : Mathf.Sqrt(Mathf.Max(0f, 1f - t * t * t * 0.8f)) * Mathf.Min(1f, 0.55f + t * 3f);
                    float w = width * 0.5f * taper, th = thick * 0.5f * taper;
                    for (int k = 0; k <= sides; k++)
                    {
                        float a = k / (float)sides * 6.2831853f;
                        float ca = Mathf.Cos(a), sa = Mathf.Sin(a);
                        Vector3 nn = (side * (ca * thick) + fn * (sa * width)).normalized; // ellipse normal
                        vs.Add(AsaRig.W(pts[s] + side * (w * ca) + fn * (th * sa)) - pivot);
                        ns.Add(AsaRig.WN(nn));
                        uv.Add(new Vector2(k / (float)sides, 0.02f + 0.96f * t));
                    }
                }
                for (int s = 0; s < segs; s++)
                    for (int k = 0; k < sides; k++)
                    {
                        int a = b0 + s * (sides + 1) + k;
                        AsaRig.Quad(tris, vs, ns, a, a + 1, a + sides + 2, a + sides + 1);
                    }
                made++;
            }
            return AsaRig.ListMesh("AsaHairStrands", vs, ns, uv, tris);
        }

        /// <summary>
        /// Painted lock texture (u round the lock, v root to tip): a dark-to-light auburn gradient in a few flat
        /// tones, a soft highlight band on the outward face, and a handful of darker strand lines.
        /// </summary>
        public static Color32[] LockTexture(Color baseCol, int W, int H)
        {
            var o = new Color32[W * H];
            float[] lineU = { 0.07f, 0.19f, 0.33f, 0.46f, 0.62f, 0.78f, 0.9f };
            for (int y = 0; y < H; y++)
            {
                float v = y / (float)(H - 1);
                for (int x = 0; x < W; x++)
                {
                    float u = x / (float)W;
                    float shade = Mathf.Lerp(0.62f, 1.12f, AsaImg.Smooth(0f, 0.85f, v));
                    float face = Mathf.Sin(u * 6.2832f);                       // +1 on the outward face (u = .25)
                    shade *= 0.9f + 0.1f * face;
                    shade += 0.2f * Mathf.Exp(-(v - 0.5f) * (v - 0.5f) / 0.012f) * Mathf.Clamp01(face); // highlight band
                    shade = Mathf.Floor(shade * 6f + 0.5f) / 6f;               // a few painted tones
                    float line = 0f;
                    for (int k = 0; k < lineU.Length; k++)
                    {
                        float lu = lineU[k] + 0.012f * Mathf.Sin(v * (9f + k * 2f) + k);
                        float du = Mathf.Abs(u - lu); du = Mathf.Min(du, 1f - du);
                        line = Mathf.Max(line, 1f - AsaImg.Smooth(0.006f, 0.016f, du));
                    }
                    shade *= 1f - 0.14f * line;
                    o[y * W + x] = new Color32(
                        (byte)Mathf.Clamp(baseCol.r * shade * 255f, 0f, 255f),
                        (byte)Mathf.Clamp(baseCol.g * shade * 255f, 0f, 255f),
                        (byte)Mathf.Clamp(baseCol.b * shade * 255f, 0f, 255f), 255);
                }
            }
            return o;
        }

        /// <summary>Solid, tapered eyebrow strips laid on the face where the front picture has them (clean painted shapes).</summary>
        public static Mesh BuildBrows(AsaHead head, Vector3 pivot)
        {
            var vs = new List<Vector3>(); var ns = new List<Vector3>(); var uv = new List<Vector2>(); var tris = new List<int>();
            var browR = new[] { new Vector2(451f, 120f), new Vector2(464f, 114.5f), new Vector2(477f, 112.5f), new Vector2(489f, 113f), new Vector2(499f, 115f) };
            var browL = new[] { new Vector2(519f, 115f), new Vector2(530f, 113f), new Vector2(543f, 112.5f), new Vector2(556f, 115f), new Vector2(567f, 121.5f) };
            for (int side = 0; side < 2; side++)
            {
                var line = side == 0 ? browR : browL;
                const int steps = 12;
                int b0 = vs.Count;
                for (int s = 0; s <= steps; s++)
                {
                    float t = s / (float)steps;
                    float f = t * (line.Length - 1);
                    int i = Mathf.Min((int)f, line.Length - 2);
                    Vector2 q = Vector2.Lerp(line[i], line[i + 1], f - i);
                    // thick toward the nose, tapering to the temple
                    float inner = side == 0 ? t : 1f - t;
                    float half = 0.4f + 3.6f * Mathf.Sqrt(Mathf.Sin(Mathf.PI * Mathf.Clamp01(0.08f + inner * 0.8f)));
                    vs.Add(AsaRig.W(head.FrontPoint(q.x, q.y - half, 1.4f)) - pivot);
                    vs.Add(AsaRig.W(head.FrontPoint(q.x, q.y + half, 1.4f)) - pivot);
                    ns.Add(new Vector3(0f, 0f, 1f)); ns.Add(new Vector3(0f, 0f, 1f));
                    uv.Add(new Vector2(t, 1f)); uv.Add(new Vector2(t, 0f));
                }
                for (int s = 0; s < steps; s++)
                {
                    int a = b0 + s * 2;
                    AsaRig.Quad(tris, vs, ns, a, a + 1, a + 3, a + 2);
                }
            }
            return AsaRig.ListMesh("AsaBrowsLashes", vs, ns, uv, tris);
        }

        // Stylised eyes: about a quarter larger than in the picture.
        public const float EyeHalfW = 20f, EyeHalfH = 9.2f;

        private static float EyeLim(float ex) { return 0.82f * Mathf.Pow(Mathf.Max(0f, 1f - ex * ex), 0.55f); }

        /// <summary>Two almond-shaped solid patches over the eye openings (the almond is geometry, so no alpha is needed).</summary>
        public static Mesh BuildEyes(AsaHead head, Vector3 pivot)
        {
            var vs = new List<Vector3>(); var ns = new List<Vector3>(); var uv = new List<Vector2>(); var tris = new List<int>();
            const int nx = 20, ny = 8;
            for (int eye = 0; eye < 2; eye++)
            {
                Vector2 c = eye == 0 ? AsaHead.EyeR : AsaHead.EyeL;
                int b0 = vs.Count;
                for (int j = 0; j <= ny; j++)
                    for (int i = 0; i <= nx; i++)
                    {
                        float ex = i / (float)nx * 2f - 1f, ey = j / (float)ny * 2f - 1f;
                        float lift = 1.1f + 1.3f * (1f - ex * ex) * (1f - ey * ey);
                        vs.Add(AsaRig.W(head.FrontPoint(c.x + ex * EyeHalfW, c.y + 0.6f + ey * EyeLim(ex) * EyeHalfH, lift)) - pivot);
                        ns.Add(new Vector3(-ex * 0.25f, ey * -0.2f, 1f).normalized);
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

        /// <summary>
        /// Painted eyes (both side by side): clean white, a large blue iris with a dark rim and lighter lower half,
        /// pupil, a bright catchlight, and a dark upper lash line. Texture rows follow the almond (see BuildEyes).
        /// </summary>
        public static Color32[] EyeTexture(Color iris, int W, int H)
        {
            var o = new Color32[W * H];
            int half = W / 2;
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    int eye = x < half ? 0 : 1;
                    float ex = ((x - eye * half) + 0.5f) / half * 2f - 1f;
                    float ey = 1f - (y + 0.5f) / H * 2f;            // matches BuildEyes: uv.y = 0.5 - ey / 2 (ey > 0 = lower)
                    float lim = EyeLim(ex);
                    float px = ex * EyeHalfW, py = ey * lim * EyeHalfH; // picture pixels from the eye centre
                    // sclera, shaded a little toward the corners and under the upper lid
                    float sh = 1f - 0.16f * ex * ex - 0.12f * Mathf.Clamp01(-ey);
                    Vector3 col = new Vector3(0.97f, 0.96f, 0.94f) * sh;
                    // iris: slightly tucked under the upper lid
                    float ir = Mathf.Sqrt(px * px + (py + 1.6f) * (py + 1.6f));
                    const float R = 8.7f;
                    if (ir < R + 0.8f)
                    {
                        float k = Mathf.Lerp(0.72f, 1.2f, Mathf.Clamp01((py + R) / (2f * R)));      // lighter toward the bottom
                        Vector3 ic = new Vector3(iris.r, iris.g, iris.b) * k;
                        ic = Vector3.Lerp(ic, ic * 0.35f, AsaImg.Smooth(R - 1.6f, R, ir));           // dark rim
                        if (ir < 3.6f) ic = new Vector3(0.05f, 0.05f, 0.08f);                        // pupil
                        col = Vector3.Lerp(ic, col, AsaImg.Smooth(R, R + 0.8f, ir));
                    }
                    // catchlights
                    float c1 = Mathf.Sqrt((px + 2.9f) * (px + 2.9f) + (py + 3.6f) * (py + 3.6f));
                    float c2 = Mathf.Sqrt((px - 2.8f) * (px - 2.8f) + (py - 2.4f) * (py - 2.4f));
                    col = Vector3.Lerp(col, new Vector3(1f, 1f, 1f), 1f - AsaImg.Smooth(1.5f, 2.1f, c1));
                    col = Vector3.Lerp(col, new Vector3(0.9f, 0.96f, 1f), (1f - AsaImg.Smooth(0.7f, 1.2f, c2)) * 0.8f);
                    // lash line along the upper edge, thin dark line along the lower
                    col = Vector3.Lerp(col, new Vector3(0.16f, 0.09f, 0.07f), AsaImg.Smooth(-0.62f, -0.82f, ey));
                    col = Vector3.Lerp(col, new Vector3(0.45f, 0.28f, 0.22f), AsaImg.Smooth(0.86f, 0.97f, ey) * 0.8f);
                    o[y * W + x] = new Color32((byte)Mathf.Clamp(col.x * 255f, 0f, 255f), (byte)Mathf.Clamp(col.y * 255f, 0f, 255f), (byte)Mathf.Clamp(col.z * 255f, 0f, 255f), 255);
                }
            return o;
        }
    }
}

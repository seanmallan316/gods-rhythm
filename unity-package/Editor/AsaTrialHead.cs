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
        public const float Expo = 2.15f;
        public const float ShearK = 0.14f, ShearPivot = 95f;
        public const float NeckY = 258f;

        // level-head height (front-picture pixels at the face plane), half-width, front depth, back depth
        protected float[] KY = { 26, 28, 36, 50, 70, 90, 110, 135, 160, 185, 205, 220, 230, 245, 265, 300 };
        protected float[] KW = { 0.5f, 22, 40, 54, 64, 69, 71, 70, 65, 57, 48, 40, 41, 44, 45, 47 }; // rounder jaw and chin
        protected float[] KF = { 0.5f, 30, 55, 78, 96, 102, 104, 100, 101, 103, 101, 92, 66, 52, 50, 50 };
        protected float[] KB = { 0.5f, 30, 58, 78, 90, 94, 94, 90, 80, 66, 56, 52, 52, 48, 48, 50 };
        private float[] ty;

        // features, front-picture pixels
        public static readonly Vector2 EyeR = new Vector2(478f, 133f); // his right eye (picture-left)
        public static readonly Vector2 EyeL = new Vector2(540f, 133f);
        public const float NoseTipY = 158f, MouthY = 187.5f, ChinY = 228f;

        /// <summary>Playable face: only fair skin and a few scale marks (cheekbones, throat) are taken from the pictures; shadows, halos, painted eyes and brows are dropped.</summary>
        public bool cleanSkin;
        /// <summary>The picture's lit skin colour: what rejected face pixels are replaced with.</summary>
        public Color skinRef = new Color(0.77f, 0.55f, 0.44f, 1f);

        /// <summary>Whether a front-picture pixel inside the face may go into the cleaned head texture.</summary>
        private bool KeepFacePixel(float xo, float y, float r, float g, float b)
        {
            float ax = Mathf.Abs(xo);
            // outside the face proper (hair, ears, lower neck): keep everything
            bool inFace = y > 98f && y < 300f && ax < Herm(KY, KW, y) + 4f;
            if (!inFace) return true;
            // fair, lit skin
            if (r > g && g > b && r > 158f && g > r * 0.62f && b > r * 0.42f) return true;
            return false; // shadows, halos, the picture's own scale clusters, painted eyes and brows
        }

        // (offset from the centre line, y, radius) of the painted scale marks: cheekbones (mirrored) and throat
        private static readonly float[] Marks =
        {
            40f, 154f, 3.0f,  47f, 158.5f, 3.4f,  54f, 155f, 2.8f,  44f, 164f, 2.6f,  51.5f, 165.5f, 2.3f,  58f, 162f, 2.0f,
            0f, 246f, 3.2f,   6.5f, 252f, 2.7f,   0f, 258.5f, 2.4f,
        };

        private static float ScaleMark(float ax, float y)
        {
            float m = 0f;
            for (int i = 0; i < Marks.Length; i += 3)
            {
                float dx = ax - Marks[i], dy = y - Marks[i + 1], r = Marks[i + 2];
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                if (d < r) m = Mathf.Max(m, 1f - AsaImg.Smooth(r * 0.45f, r, d));
            }
            return m * 0.95f;
        }

        /// <summary>Playable face: the painted lips are painted out to skin (rigged mouth shapes sit there instead).</summary>
        public bool paintOutMouth;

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
        /// <summary>The v (0..1 down the ring stack) at level height y.</summary>
        public float VAt(float y) { return InvYL(y); }
        protected static float ShearAt(float yl) { return ShearK * (1f - AsaImg.Smooth(212f, 262f, yl)); }

        /// <summary>Facial relief in pixels of forward displacement at an offset from the face centre line.</summary>
        protected virtual float Relief(float xo, float y, float d)
        {
            float f = AsaImg.Smooth(0f, 0.4f, d);
            if (f <= 0f) return 0f;
            float ax = Mathf.Abs(xo);
            float r = 0f;
            // nose: a small one; bridge rising gently to the tip, then a soft drop under it
            // everything here is a broad, soft bump: no creases, so the toon terminator stays smooth
            float hN, sN = Mathf.Lerp(10f, 13.5f, Mathf.Clamp01((y - 118f) / 40f));
            if (y < 118f) hN = 3f * Mathf.Exp(-(118f - y) * (118f - y) / 140f);
            else if (y <= NoseTipY) hN = Mathf.Lerp(3f, 14f, AsaImg.Smooth(118f, NoseTipY, y));
            else hN = 14f * Mathf.Exp(-(y - NoseTipY) * (y - NoseTipY) / 70f);
            r += hN * Mathf.Exp(-0.5f * xo * xo / (sN * sN));
            r += 2f * AsaImg.Gauss(ax - 10f, y - 160f, 8f, 7f);              // nostril wings (very soft)
            r -= 5f * AsaImg.Gauss(ax - 31.5f, y - 133f, 21f, 13f);          // eye sockets
            r += 2f * AsaImg.Gauss(ax - 30f, y - 113f, 26f, 9f);             // brow ridge
            r += 2f * AsaImg.Gauss(ax - 42f, y - 162f, 24f, 22f);            // round cheeks
            r += 3.2f * AsaImg.Gauss(xo, y - 187f, 21f, 8f);                 // lips as one soft mound
            r -= 0.9f * AsaImg.Gauss(xo, y - MouthY, 24f, 3.2f);             // a hint of the mouth line
            r += 4f * AsaImg.Gauss(xo, y - 212f, 20f, 14f);                  // round chin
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
                float ear = AsaImg.Gauss(d + 0.12f, yl - 165f, 0.22f, 19f) * AsaImg.Smooth(0.45f, 0.9f, Mathf.Abs(a)); // soft rounded ears
                xo += Mathf.Sign(a) * 14f * ear;
                zr -= 6f * ear;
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

        /// <summary>The head-atlas UV of the face point seen at a front-picture pixel (so overlays can reuse the head texture seamlessly).</summary>
        public Vector2 FrontUV(float x, float y)
        {
            float xo = x - CXH, yl = y;
            for (int i = 0; i < 5; i++) yl = y - ShearAt(yl) * (ShearPivot - FrontZ(xo, yl));
            float hw = Mathf.Max(1f, Herm(KY, KW, yl));
            float a = Mathf.Clamp(xo / hw, -0.999f, 0.999f);
            float cosT = Mathf.Sign(a) * Mathf.Pow(Mathf.Abs(a), Expo * 0.5f);
            float theta = Mathf.Acos(Mathf.Clamp(cosT, -1f, 1f));       // front half: 0..pi
            return new Vector2((theta + Mathf.PI * 0.5f) / (2f * Mathf.PI), InvYL(yl));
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
            if (n.z > 0f && AsaRig.Front != null && AsaRig.Front.Sample(p.x, p.y, out float fr, out float fg, out float fb))
            {
                // The picture has a row of pale scale dots across the forehead; the stylised face keeps marks only on
                // the cheekbones and throat, so cool / white specks above the brows are dropped (skin fills in).
                bool foreheadDot = emit && p.y < 124f && p.y > 70f && fr - fb < 40f && fr + fg + fb > 330f;
                if (emit && cleanSkin && !KeepFacePixel(p.x - CXH, p.y, fr, fg, fb)) { fr = skinRef.r * 255f; fg = skinRef.g * 255f; fb = skinRef.b * 255f; foreheadDot = false; }
                if (emit && cleanSkin)
                {
                    // painted shading the toon light cannot give: a soft blush and gentle nose shadows
                    float axp = Mathf.Abs(p.x - CXH);
                    float blush = 0.38f * AsaImg.Gauss(axp - 41f, p.y - 169f, 17f, 11f);
                    fr = Mathf.Lerp(fr, 238f, blush); fg = Mathf.Lerp(fg, 140f, blush); fb = Mathf.Lerp(fb, 132f, blush);
                    float noseSh = 0.24f * AsaImg.Gauss(axp, p.y - 165f, 9f, 3.2f)                                        // under the tip
                                 + 0.12f * AsaImg.Gauss(axp - 10.5f, p.y - 150f, 3.2f, 11f);                              // down each side
                    fr *= 1f - noseSh * 0.8f; fg *= 1f - noseSh; fb *= 1f - noseSh;
                    // a few small, soft blue-teal scale marks, painted where the picture has its clusters
                    float mk = ScaleMark(Mathf.Abs(p.x - CXH), p.y);
                    if (mk > 0f) { fr = Mathf.Lerp(fr, 84f, mk); fg = Mathf.Lerp(fg, 196f, mk); fb = Mathf.Lerp(fb, 226f, mk); foreheadDot = false; }
                }
                if (emit && paintOutMouth)
                {
                    // lips -> skin: clone the smooth skin just below the mouth over the painted lips, feathered at the edge
                    float ex = (p.x - CXH) / 34f, ey = (p.y - MouthY) / 13f, e = ex * ex + ey * ey;
                    if (e < 1f && AsaRig.Front.Sample(p.x * 0.6f + CXH * 0.4f, p.y + 22f, out float cr, out float cg, out float cb))
                    {
                        float k = 1f - AsaImg.Smooth(0.55f, 1f, e);
                        fr = Mathf.Lerp(fr, cr, k); fg = Mathf.Lerp(fg, cg, k); fb = Mathf.Lerp(fb, cb, k);
                    }
                }
                if (!foreheadDot)
                {
                    float wf = n.z * n.z * 1.5f;
                    o.r += fr * wf; o.g += fg * wf; o.b += fb * wf; o.w += wf;
                    if (emit) o.emit += FaceEmit(p.x, p.y, fr, fg, fb) * wf;
                }
            }
            float sx = Mathf.Abs(n.x), ws = sx * sx * sx * sx * sx;
            AsaRefView sv = n.x > 0f ? AsaRig.SideL : AsaRig.SideR;                         // left side: profile facing picture-left
            float svx = n.x > 0f ? 535f - zr : 470f + zr, svy = n.x > 0f ? yl - 15f : yl - 3f;
            if (ws > 0f && sv != null && sv.Sample(svx, svy, out float sr, out float sg, out float sb))
            {
                // clean face: in front of the ear only fair skin is taken from the profiles (no marks, no shadows)
                bool keep = !(emit && cleanSkin) || zr < -30f || yl < 100f || yl > 262f || (sr > sg && sg > sb && sr > 160f && sg > sr * 0.62f && sb > sr * 0.42f);
                if (!keep) { sr = skinRef.r * 255f; sg = skinRef.g * 255f; sb = skinRef.b * 255f; }
                o.r += sr * ws; o.g += sg * ws; o.b += sb * ws; o.w += ws;
            }
            if (n.z < 0f) AsaRig.Acc(ref o, AsaRig.Back, 477f - (p.x - CXH) * 0.963f, 13f + (yl - 10f) * 0.963f, n.z * n.z);
        }

        public virtual void Shade(float u, float v, Vector3 p, Vector3 n, ref AsaTexel o)
        {
            ShadeViews(YLof(u, v), p, n, ref o, true);
            // (texels left empty, such as dropped forehead dots, are filled from their neighbours by the baker)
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
        /// Soft round curls: a couple of hundred smooth fat tubes with a round cross-section and a rounded tip,
        /// each leaving the scalp cap in a gentle spiral and drooping. They overlap in layers and are sized so
        /// together they fill the hair silhouette of the front picture, with extra cover on the crown.
        /// </summary>
        public static Mesh BuildLocks(AsaHairCap cap, float[] reach, Vector3 pivot, int locks, int segs, int sides,
            float curl = 1f, float lengthMul = 1f, float radiusMul = 1f, bool spiky = false)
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
                // the first third of the locks is reserved for the crown so the top is never sparse
                bool crownLock = made < locks / 3;
                float u = R(0f, 1f), v = crownLock ? R(0.03f, 0.42f) : R(0.3f, 0.97f);
                float yl = cap.YLof(u, v);
                AsaTube.Lat(u, AsaHead.Expo, out float la, out float ld);
                bool fringe = ld > 0.35f && yl > 40f;               // over the forehead: short curls falling forward
                if (fringe && yl > 74f) continue;                   // nothing rooted low on the forehead: brows stay clear
                bool temple = !fringe && ld > -0.2f && yl > 105f;   // beside the face: keep the cheek and ear clear
                Vector3 nrm = AsaImg.SurfNormal(P, C, u, v, true);
                Vector3 root = P(u, v) - nrm * 10f;
                float rc = reach[Mathf.Clamp((int)root.y, 0, reach.Length - 1)];
                float len = Mathf.Min(92f, (rc * 1.1f + 14f) / 0.55f * R(0.8f, 1.1f)) * lengthMul;
                if (crownLock) len = Mathf.Max(len, 52f);
                len *= fringe ? 0.42f : (temple ? 0.5f : 1f);
                Vector3 tang = Vector3.Cross(nrm, down);
                tang = tang.sqrMagnitude > 1e-4f ? tang.normalized : new Vector3(1f, 0f, 0f);
                Vector3 dir;
                if (fringe) dir = nrm * 0.3f + down * R(0.6f, 1f) + tang * R(-0.6f, 0.6f);
                else if (crownLock) dir = nrm * R(0.1f, 0.25f) + down * 0.15f + tang * R(-1f, 1f) + new Vector3(0f, 0f, R(-1f, 0.4f)); // lie across the crown
                else dir = nrm * R(0.35f, 0.6f) + down * R(0.3f, 0.8f) + tang * R(-0.6f, 0.6f);
                if (temple) dir += new Vector3(0f, 0f, -0.7f); // sweep back, away from the face
                dir = dir.normalized;
                Vector3 e1 = Vector3.Cross(dir, tang);
                e1 = e1.sqrMagnitude > 1e-4f ? e1.normalized : new Vector3(0f, 0f, 1f);
                Vector3 e2 = Vector3.Cross(dir, e1).normalized;
                float rad = R(8f, 14f) * (fringe ? 0.6f : 1f) * curl;
                float turns = R(0.55f, 0.95f) * (rng.Next(2) == 0 ? 1f : -1f) * curl; // a gentle spiral, not a corkscrew
                float phase = R(0f, 6.283f), radius = R(10.5f, 14.5f) * (fringe ? 0.8f : 1f) * radiusMul;
                for (int s = 0; s <= segs; s++)
                {
                    float t = s / (float)segs;
                    float ang = phase + 6.2832f * turns * t;
                    float grow = AsaImg.Smooth(0f, 0.4f, t);
                    pts[s] = root + dir * (len * t) + (e1 * Mathf.Cos(ang) + e2 * Mathf.Sin(ang)) * (rad * grow) + down * (8f * t * t);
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
                    // a full round body that slims a little, then a hemispherical tip over the last fifth
                    float body = Mathf.Lerp(1f, 0.72f, t) * Mathf.Min(1f, 0.6f + t * 3f) * (spiky ? 1f - 0.72f * t : 1f);
                    float tipT = Mathf.Clamp01((t - 0.8f) / 0.2f);
                    float rr = radius * body * Mathf.Sqrt(Mathf.Max(0.0004f, 1f - tipT * tipT));
                    for (int k = 0; k <= sides; k++)
                    {
                        float a = k / (float)sides * 6.2831853f;
                        Vector3 ring = side * Mathf.Cos(a) + fn * Mathf.Sin(a);
                        // on the tip the normal leans along the lock, like a dome
                        Vector3 nn = (ring * Mathf.Sqrt(Mathf.Max(0f, 1f - tipT * tipT)) + tan * tipT).normalized;
                        vs.Add(AsaRig.W(pts[s] + ring * rr) - pivot);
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
        /// Painted curl texture (u round the lock, v root to tip): a smooth warm auburn gradient from a soft shadow
        /// at the root to a lighter tip, two soft highlight bands on the outward face, and very faint strand lines.
        /// </summary>
        public static Color32[] LockTexture(Color mid, Color shadow, Color light, int W, int H)
        {
            var o = new Color32[W * H];
            float[] lineU = { 0.08f, 0.21f, 0.36f, 0.5f, 0.66f, 0.82f };
            for (int y = 0; y < H; y++)
            {
                float v = y / (float)(H - 1);
                for (int x = 0; x < W; x++)
                {
                    float u = x / (float)W;
                    float face = Mathf.Sin(u * 6.2832f) * 0.5f + 0.5f;         // 1 on the outward face (u = .25)
                    // tone: -1 = shadow, 0 = mid, +1 = light
                    float tone = Mathf.Lerp(-0.75f, 0.25f, AsaImg.Smooth(0f, 0.7f, v)) + (face - 0.5f) * 0.5f;
                    float band = Mathf.Exp(-(v - 0.38f) * (v - 0.38f) / 0.02f) + 0.7f * Mathf.Exp(-(v - 0.78f) * (v - 0.78f) / 0.015f);
                    tone += band * 0.75f * AsaImg.Smooth(0.35f, 0.9f, face);
                    float line = 0f;
                    for (int k = 0; k < lineU.Length; k++)
                    {
                        float lu = lineU[k] + 0.012f * Mathf.Sin(v * (7f + k * 2f) + k);
                        float du = Mathf.Abs(u - lu); du = Mathf.Min(du, 1f - du);
                        line = Mathf.Max(line, 1f - AsaImg.Smooth(0.004f, 0.022f, du));
                    }
                    tone -= 0.14f * line;
                    tone = Mathf.Clamp(tone, -1f, 1f);
                    Color c = tone < 0f ? Color.Lerp(mid, shadow, -tone) : Color.Lerp(mid, light, tone);
                    o[y * W + x] = new Color32((byte)Mathf.Clamp(c.r * 255f, 0f, 255f), (byte)Mathf.Clamp(c.g * 255f, 0f, 255f), (byte)Mathf.Clamp(c.b * 255f, 0f, 255f), 255);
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
        public const float EyeHalfW = 18.5f, EyeHalfH = 8.6f;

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
                        float lid = ey > 0f ? 0.84f : 1f; // lower lid raised a touch: a soft, friendly eye
                        vs.Add(AsaRig.W(head.FrontPoint(c.x + ex * EyeHalfW, c.y + 0.4f + ey * lid * EyeLim(ex) * EyeHalfH, lift)) - pivot);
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
                    float px = ex * EyeHalfW, py = ey * (ey > 0f ? 0.84f : 1f) * lim * EyeHalfH; // picture pixels from the eye centre
                    // sclera, shaded a little toward the corners and under the upper lid
                    float sh = 1f - 0.16f * ex * ex - 0.12f * Mathf.Clamp01(-ey);
                    Vector3 col = new Vector3(0.97f, 0.96f, 0.94f) * sh;
                    // iris: slightly tucked under the upper lid
                    float ir = Mathf.Sqrt(px * px + (py + 1.2f) * (py + 1.2f));
                    const float R = 7.9f;
                    if (ir < R + 0.8f)
                    {
                        float k = Mathf.Lerp(0.7f, 1.25f, AsaImg.Smooth(-R, R, py));                 // soft gradient, lighter toward the bottom
                        Vector3 ic = new Vector3(iris.r, iris.g, iris.b) * k;
                        ic = Vector3.Lerp(ic, ic * 0.5f, AsaImg.Smooth(R - 2.6f, R, ir));            // soft darker rim
                        ic = Vector3.Lerp(new Vector3(0.06f, 0.06f, 0.1f), ic, AsaImg.Smooth(2.9f, 3.9f, ir)); // soft-edged pupil
                        col = Vector3.Lerp(ic, col, AsaImg.Smooth(R, R + 0.8f, ir));
                    }
                    // catchlights
                    float c1 = Mathf.Sqrt((px + 2.9f) * (px + 2.9f) + (py + 3.6f) * (py + 3.6f));
                    float c2 = Mathf.Sqrt((px - 2.8f) * (px - 2.8f) + (py - 2.4f) * (py - 2.4f));
                    col = Vector3.Lerp(col, new Vector3(1f, 1f, 1f), 1f - AsaImg.Smooth(1.5f, 2.1f, c1));
                    col = Vector3.Lerp(col, new Vector3(0.9f, 0.96f, 1f), (1f - AsaImg.Smooth(0.7f, 1.2f, c2)) * 0.8f);
                    // lash line along the upper edge, thin dark line along the lower
                    col = Vector3.Lerp(col, new Vector3(0.30f, 0.18f, 0.14f), AsaImg.Smooth(-0.66f, -0.96f, ey) * 0.9f); // soft lash line
                    col = Vector3.Lerp(col, new Vector3(0.62f, 0.42f, 0.36f), AsaImg.Smooth(0.86f, 1f, ey) * 0.6f);
                    o[y * W + x] = new Color32((byte)Mathf.Clamp(col.x * 255f, 0f, 255f), (byte)Mathf.Clamp(col.y * 255f, 0f, 255f), (byte)Mathf.Clamp(col.z * 255f, 0f, 255f), 255);
                }
            return o;
        }
    }
}

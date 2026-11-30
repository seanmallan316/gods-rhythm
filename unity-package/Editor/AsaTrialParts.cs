using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace GodsRhythm.EditorTools
{
    /// <summary>
    /// Shared frame of the realistic Asa trial. Geometry is authored in the FRONT picture's pixel space
    /// (x right, y down, z toward the camera, all in reference pixels) and converted to metres at the end:
    /// the model faces +Z, his left is -X, the soles sit on y = 0.
    /// </summary>
    internal static class AsaRig
    {
        public const float CX = 508f;     // body centre line in the front picture
        public const float TOP = 10f;     // top of the hair
        public const float SOLE = 1512f;  // bottom of the boot soles
        /// <summary>Model height in metres from soles to hair top (before the head enlargement). 1.45 for the trial statue; the playable body sets its own.</summary>
        public static float Height = 1.45f;
        public static float S { get { return Height / (SOLE - TOP); } }

        public static AsaRefView Front, Back, SideL, SideR;

        public static Vector3 W(Vector3 p) { return new Vector3(-(p.x - CX) * S, (SOLE - p.y) * S, p.z * S); }
        public static Vector3 WN(Vector3 n) { return new Vector3(-n.x, -n.y, n.z); }

        public const int TabN = 512;

        /// <summary>Catmull-Rom through evenly spaced keys, baked to a table of n+1 samples.</summary>
        public static float[] BakeCR(float[] k, int n)
        {
            var t = new float[n + 1];
            int m = k.Length;
            for (int i = 0; i <= n; i++)
            {
                float f = i / (float)n * (m - 1);
                int s = Mathf.Min((int)f, m - 2);
                float x = f - s;
                float p0 = k[Mathf.Max(s - 1, 0)], p1 = k[s], p2 = k[s + 1], p3 = k[Mathf.Min(s + 2, m - 1)];
                t[i] = 0.5f * (2f * p1 + (-p0 + p2) * x + (2f * p0 - 5f * p1 + 4f * p2 - p3) * x * x + (-p0 + 3f * p1 - 3f * p2 + p3) * x * x * x);
            }
            return t;
        }

        public static float Tab(float[] t, float v)
        {
            float f = Mathf.Clamp01(v) * (t.Length - 1);
            int i = Mathf.Min((int)f, t.Length - 2);
            return t[i] + (t[i + 1] - t[i]) * (f - i);
        }

        /// <summary>Smooth (Hermite) lookup through (x, y) pairs sorted by x: no kinks at the keys.</summary>
        public static float Curve(float[] xs, float[] ys, float x)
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

        /// <summary>Piecewise-linear lookup through (x, y) pairs sorted by x.</summary>
        public static float Lin(float[] xs, float[] ys, float x)
        {
            if (x <= xs[0]) return ys[0];
            for (int i = 1; i < xs.Length; i++)
                if (x <= xs[i]) return Mathf.Lerp(ys[i - 1], ys[i], (x - xs[i - 1]) / Mathf.Max(1e-5f, xs[i] - xs[i - 1]));
            return ys[ys.Length - 1];
        }

        public static void Acc(ref AsaTexel o, AsaRefView view, float x, float y, float w, Func<float, float, float, float, float, float> emit = null)
        {
            if (w <= 0f || view == null) return;
            if (!view.Sample(x, y, out float r, out float g, out float b)) return;
            o.r += r * w; o.g += g * w; o.b += b * w; o.w += w;
            if (emit != null) o.emit += emit(x, y, r, g, b) * w;
        }

        /// <summary>How "glowing teal" a picture pixel is (the helix emblem, the scale marks).</summary>
        public static float Glow(float r, float g, float b)
        {
            float mx = Mathf.Max(g, b);
            return Mathf.Clamp01((mx - 165f) / 50f) * Mathf.Clamp01(((g + b) * 0.5f - r - 10f) / 30f);
        }

        // ------------------------------------------------------------------ meshes

        public static void Quad(List<int> t, IList<Vector3> vs, IList<Vector3> ns, int a, int b, int c, int d)
        {
            Vector3 fn = Vector3.Cross(vs[b] - vs[a], vs[c] - vs[a]);
            if (fn.sqrMagnitude < 1e-18f) fn = Vector3.Cross(vs[c] - vs[a], vs[d] - vs[a]);
            Vector3 nn = ns[a] + ns[b] + ns[c] + ns[d];
            if (Vector3.Dot(fn, nn) >= 0f) { t.Add(a); t.Add(b); t.Add(c); t.Add(a); t.Add(c); t.Add(d); }
            else { t.Add(a); t.Add(c); t.Add(b); t.Add(a); t.Add(d); t.Add(c); }
        }

        /// <summary>Dense grid mesh of a parametric surface given in reference pixels; UV = (u, v); smooth analytic normals.</summary>
        public static Mesh SurfaceMesh(string name, Func<float, float, Vector3> P, Func<float, float, Vector3> centre, int nu, int nv, bool wrapU, Vector3 pivot,
            float vMin = 0f, float vMax = 1f)
        {
            int cols = nu + 1, rows = nv + 1;
            var vs = new Vector3[cols * rows];
            var ns = new Vector3[cols * rows];
            var uv = new Vector2[cols * rows];
            for (int j = 0; j < rows; j++)
            {
                float v = Mathf.Lerp(vMin, vMax, j / (float)nv); // a band of the surface keeps the whole surface's UVs
                for (int i = 0; i < cols; i++)
                {
                    float u = i / (float)nu;
                    int k = j * cols + i;
                    vs[k] = W(P(u, v)) - pivot;
                    ns[k] = WN(AsaImg.SurfNormal(P, centre, u, v, wrapU));
                    uv[k] = new Vector2(u, v);
                }
            }
            var tris = new List<int>(nu * nv * 6);
            for (int j = 0; j < nv; j++)
                for (int i = 0; i < nu; i++)
                {
                    int a = j * cols + i, b = a + 1, c = a + cols, d = c + 1;
                    Quad(tris, vs, ns, a, b, d, c);
                }
            var mesh = new Mesh { name = name };
            if (vs.Length > 65000) mesh.indexFormat = IndexFormat.UInt32;
            mesh.vertices = vs;
            mesh.normals = ns;
            mesh.uv = uv;
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            mesh.RecalculateTangents();
            return mesh;
        }

        public static Mesh ListMesh(string name, List<Vector3> vs, List<Vector3> ns, List<Vector2> uv, params List<int>[] subs)
        {
            var mesh = new Mesh { name = name };
            if (vs.Count > 65000) mesh.indexFormat = IndexFormat.UInt32;
            mesh.SetVertices(vs);
            if (ns != null) mesh.SetNormals(ns);
            mesh.SetUVs(0, uv);
            mesh.subMeshCount = subs.Length;
            for (int i = 0; i < subs.Length; i++) mesh.SetTriangles(subs[i], i);
            if (ns == null) mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            mesh.RecalculateTangents();
            return mesh;
        }
    }

    /// <summary>
    /// A part's footprint in one picture: a centre line with a half-width, sampled along v in [0,1]
    /// (keys are evenly spaced in v, so the same key index means the same place on the part in every view).
    /// </summary>
    internal sealed class AsaRibbon
    {
        public float[] x, y, hw, sx, sy;
        public bool vertical;

        private AsaRibbon(float[] kx, float[] ky, float[] kh, bool vertical)
        {
            int n = AsaRig.TabN;
            this.vertical = vertical;
            x = AsaRig.BakeCR(kx, n); y = AsaRig.BakeCR(ky, n); hw = AsaRig.BakeCR(kh, n);
            sx = new float[n + 1]; sy = new float[n + 1];
            for (int i = 0; i <= n; i++)
            {
                if (vertical) { sx[i] = 1f; sy[i] = 0f; continue; }
                int a = Mathf.Max(i - 2, 0), b = Mathf.Min(i + 2, n);
                float tx = x[b] - x[a], ty = y[b] - y[a];
                float l = Mathf.Sqrt(tx * tx + ty * ty);
                if (l < 1e-5f) { sx[i] = 1f; sy[i] = 0f; }
                else { sx[i] = ty / l; sy[i] = -tx / l; } // axis pointing down the picture gives "picture right"
            }
        }

        /// <summary>Keys as triples (x, y, halfWidth) along an arbitrary centre line.</summary>
        public static AsaRibbon Axis(params float[] xyh)
        {
            int n = xyh.Length / 3;
            var kx = new float[n]; var ky = new float[n]; var kh = new float[n];
            for (int i = 0; i < n; i++) { kx[i] = xyh[i * 3]; ky[i] = xyh[i * 3 + 1]; kh[i] = xyh[i * 3 + 2]; }
            return new AsaRibbon(kx, ky, kh, false);
        }

        /// <summary>Keys as triples (y, xLeft, xRight) for an upright part.</summary>
        public static AsaRibbon Edges(params float[] ylr)
        {
            int n = ylr.Length / 3;
            var kx = new float[n]; var ky = new float[n]; var kh = new float[n];
            for (int i = 0; i < n; i++) { ky[i] = ylr[i * 3]; kx[i] = (ylr[i * 3 + 1] + ylr[i * 3 + 2]) * 0.5f; kh[i] = (ylr[i * 3 + 2] - ylr[i * 3 + 1]) * 0.5f; }
            return new AsaRibbon(kx, ky, kh, true);
        }

        public void Eval(float v, out float cx, out float cy, out float ax, out float ay, out float h)
        {
            float f = Mathf.Clamp01(v) * (x.Length - 1);
            int i = Mathf.Min((int)f, x.Length - 2);
            float t = f - i;
            cx = x[i] + (x[i + 1] - x[i]) * t;
            cy = y[i] + (y[i + 1] - y[i]) * t;
            ax = sx[i] + (sx[i + 1] - sx[i]) * t;
            ay = sy[i] + (sy[i + 1] - sy[i]) * t;
            h = hw[i] + (hw[i + 1] - hw[i]) * t;
        }

        private static float FindEdge(AsaRefView view, float yy, float xe, int win, bool leftEdge)
        {
            for (int d = 0; d <= win; d++)
                for (int s = -1; s <= 1; s += 2)
                {
                    float xx = xe + s * d;
                    if (leftEdge) { if (!view.Fg(xx - 1f, yy) && view.Fg(xx, yy)) return xx; }
                    else { if (view.Fg(xx, yy) && !view.Fg(xx + 1f, yy)) return xx; }
                    if (d == 0) break;
                }
            return xe;
        }

        /// <summary>
        /// Shape from silhouette: pulls both edges of an upright ribbon onto the picture's real outline where one
        /// lies within <paramref name="win"/> pixels (rows between y0 and y1), then smooths along the part.
        /// Returns how many rows were snapped.
        /// </summary>
        public int SnapToMask(AsaRefView view, float y0, float y1, int win)
        {
            if (!vertical || view == null) return 0;
            int n = x.Length, hits = 0;
            var nl = new float[n]; var nr = new float[n];
            for (int i = 0; i < n; i++)
            {
                float l = x[i] - hw[i], r = x[i] + hw[i];
                if (y[i] >= y0 && y[i] <= y1)
                {
                    float l2 = FindEdge(view, y[i], l, win, true), r2 = FindEdge(view, y[i], r, win, false);
                    if (l2 != l || r2 != r) hits++;
                    if (r2 - l2 > 12f) { l = l2; r = r2; }
                }
                nl[i] = l; nr[i] = r;
            }
            for (int pass = 0; pass < 2; pass++)
            {
                var sl = new float[n]; var sr = new float[n];
                for (int i = 0; i < n; i++)
                {
                    float a = 0f, b = 0f; int c = 0;
                    for (int k = -3; k <= 3; k++) { int j = Mathf.Clamp(i + k, 0, n - 1); a += nl[j]; b += nr[j]; c++; }
                    sl[i] = a / c; sr[i] = b / c;
                }
                nl = sl; nr = sr;
            }
            for (int i = 0; i < n; i++) { x[i] = (nl[i] + nr[i]) * 0.5f; hw[i] = (nr[i] - nl[i]) * 0.5f; }
            return hits;
        }
    }

    /// <summary>
    /// A body part as a tube of superellipse cross-sections swept along its front-picture ribbon: the width
    /// comes from the front silhouette, the depth from the side pictures, so the part's outline matches the
    /// front picture exactly and the front photo projects onto it without sliding.
    /// </summary>
    internal sealed class AsaTube
    {
        public string name;
        public AsaRibbon front, back, sideL, sideR;
        public bool backMirror;
        public float[] dz, zc;
        public float expo = 2.12f, capStart, capEnd; // close to 2 = round cross-sections
        public Func<float, float, float, float, float, float> frontEmit, backEmit;
        public Func<float, float, float> hemY; // optional: lowest picture row the part reaches at lateral position a, depth side d (the mesh is cut there)

        public static void Lat(float u, float expo, out float a, out float d)
        {
            float th = u * 2f * Mathf.PI - Mathf.PI * 0.5f; // u=0 back, .25 picture-right, .5 front, .75 picture-left
            float c = Mathf.Cos(th), s = Mathf.Sin(th);
            float e = 2f / expo;
            a = Mathf.Sign(c) * Mathf.Pow(Mathf.Abs(c), e);
            d = Mathf.Sign(s) * Mathf.Pow(Mathf.Abs(s), e);
        }

        public float Cap(float v)
        {
            float k = 1f;
            if (capStart > 0f && v < capStart) { float t = 1f - v / capStart; k = Mathf.Sqrt(Mathf.Max(0f, 1f - t * t)); }
            if (capEnd > 0f && v > 1f - capEnd) { float t = 1f - (1f - v) / capEnd; k = Mathf.Min(k, Mathf.Sqrt(Mathf.Max(0f, 1f - t * t))); }
            return k;
        }

        public Vector3 P(float u, float v)
        {
            Lat(u, expo, out float a, out float d);
            float k = Cap(v);
            front.Eval(v, out float cx, out float cy, out float ax, out float ay, out float h);
            h *= k;
            float py = cy + ay * h * a;
            if (hemY != null) py = Mathf.Min(py, hemY(a, d));
            return new Vector3(cx + ax * h * a, py, AsaRig.Tab(zc, v) + AsaRig.Tab(dz, v) * k * d);
        }

        public Vector3 Centre(float u, float v)
        {
            front.Eval(v, out float cx, out float cy, out float ax, out float ay, out float h);
            return new Vector3(cx, cy, AsaRig.Tab(zc, v));
        }

        /// <summary>Blends the four pictures by which way the surface faces; each picture is sampled through the part's own ribbon in that picture.</summary>
        public void Shade(float u, float v, Vector3 p, Vector3 n, ref AsaTexel o)
        {
            Lat(u, expo, out float a, out float d);
            float k = Cap(v);
            // Where the surface turns edge-on to the camera a straight projection smears the outline pixels into
            // streaks; pull those samples in toward the part's centre line instead, so the flank continues the
            // texture just inside the outline. Texels facing the camera keep the exact projection.
            float inset = Mathf.Lerp(0.45f, 1f, Mathf.Clamp01(Mathf.Abs(n.z) * 1.7f));
            // A profile picture (where the part has one) takes over near the outline; elsewhere the front and
            // back pictures cross-fade across the flank.
            float sx5 = n.x * n.x * n.x * n.x * Mathf.Abs(n.x);
            float ws = (n.x > 0f ? sideL != null : sideR != null) ? sx5 : 0f;
            float tf = back != null ? AsaImg.Smooth(-0.3f, 0.3f, n.z) : 1f;
            float wf = tf * (1f - ws), wb = (1f - tf) * (1f - ws);
            if (wf > 0.001f)
            {
                front.Eval(v, out float fx, out float fy, out float fax, out float fay, out float fh);
                float fl = a * k * fh * inset;
                AsaRig.Acc(ref o, AsaRig.Front, fx + fax * fl, fy + fay * fl, wf, frontEmit);
            }
            if (wb > 0.001f)
            {
                back.Eval(v, out float cx, out float cy, out float ax, out float ay, out float h);
                float la = (backMirror ? a : -a) * k * h * inset;
                AsaRig.Acc(ref o, AsaRig.Back, cx + ax * la, cy + ay * la, wb, backEmit);
            }
            if (ws > 0.001f && n.x > 0f)
            {
                sideL.Eval(v, out float cx, out float cy, out float ax, out float ay, out float h);
                float la = -d * k * h;
                AsaRig.Acc(ref o, AsaRig.SideL, cx + ax * la, cy + ay * la, ws * 1.5f);
            }
            else if (ws > 0.001f)
            {
                sideR.Eval(v, out float cx, out float cy, out float ax, out float ay, out float h);
                float la = d * k * h;
                AsaRig.Acc(ref o, AsaRig.SideR, cx + ax * la, cy + ay * la, ws * 1.5f);
            }
            if (o.w < 0.03f)
            {
                // nothing usable (pure flank with no profile picture, or a picture gap): borrow the front picture a little inside the outline
                front.Eval(v, out float fx, out float fy, out float fax, out float fay, out float fh);
                float fl = a * k * fh * 0.45f;
                AsaRig.Acc(ref o, AsaRig.Front, fx + fax * fl, fy + fay * fl, 0.03f);
            }
        }

        /// <summary>Upright part. f = rows of (y, xLeft, xRight, halfDepth, depthCentre); b = rows of (y, xLeft, xRight) in the back picture or null.</summary>
        public static AsaTube Upright(string name, float[] f, float[] b)
        {
            int n = f.Length / 5;
            var e = new float[n * 3]; var kd = new float[n]; var kz = new float[n];
            for (int i = 0; i < n; i++)
            {
                e[i * 3] = f[i * 5]; e[i * 3 + 1] = f[i * 5 + 1]; e[i * 3 + 2] = f[i * 5 + 2];
                kd[i] = f[i * 5 + 3]; kz[i] = f[i * 5 + 4];
            }
            var t = new AsaTube { name = name, front = AsaRibbon.Edges(e), dz = AsaRig.BakeCR(kd, AsaRig.TabN), zc = AsaRig.BakeCR(kz, AsaRig.TabN) };
            if (b != null)
            {
                if (b.Length / 3 != n) throw new InvalidOperationException(name + ": back keys do not match front keys");
                t.back = AsaRibbon.Edges(b);
            }
            return t;
        }

        /// <summary>Limb along a centre line. f = rows of (x, y, halfWidth, halfDepth, depthCentre); b = rows of (x, y, halfWidth) in the back picture or null.</summary>
        public static AsaTube Limb(string name, float[] f, float[] b)
        {
            int n = f.Length / 5;
            var e = new float[n * 3]; var kd = new float[n]; var kz = new float[n];
            for (int i = 0; i < n; i++)
            {
                e[i * 3] = f[i * 5]; e[i * 3 + 1] = f[i * 5 + 1]; e[i * 3 + 2] = f[i * 5 + 2];
                kd[i] = f[i * 5 + 3]; kz[i] = f[i * 5 + 4];
            }
            var t = new AsaTube { name = name, front = AsaRibbon.Axis(e), dz = AsaRig.BakeCR(kd, AsaRig.TabN), zc = AsaRig.BakeCR(kz, AsaRig.TabN) };
            if (b != null)
            {
                if (b.Length / 3 != n) throw new InvalidOperationException(name + ": back keys do not match front keys");
                t.back = AsaRibbon.Axis(b);
            }
            return t;
        }
    }

    /// <summary>The measured footprints of Asa's body parts in the four pictures (reference pixels, read off the sheet).</summary>
    internal static class AsaBody
    {
        public static AsaTube Torso()
        {
            var t = AsaTube.Upright("Torso", new float[]
            {
                // y, xL, xR, halfDepth, depthCentre   (tunic: neck base to hem, belt pouches included in the outline)
                300, 430, 585, 72, -8,
                345, 392, 628, 94, -8,
                400, 385, 635, 102, -6,
                460, 390, 630, 102, -4,
                520, 392, 628, 100, -2,
                565, 395, 624, 98, 0,
                620, 372, 642, 106, 2,
                680, 366, 655, 110, 2,
                740, 368, 657, 112, 0,
                820, 357, 665, 116, -2,
                900, 350, 674, 120, -4,
                950, 349, 680, 122, -4,
                985, 352, 682, 123, -4,
            }, new float[]
            {
                265, 425, 545,
                300, 345, 640,
                345, 335, 650,
                400, 335, 653,
                450, 338, 655,
                500, 342, 655,
                540, 348, 652,
                590, 340, 670,
                650, 325, 685,
                720, 322, 684,
                790, 320, 672,
                850, 318, 668,
                895, 316, 665,
            });
            t.capStart = 0.06f;
            t.capEnd = 0.05f; // the hem rolls under in a rounded edge and closes the tunic underneath
            // the hem hangs lower on his left (picture-right) and ripples a little
            t.hemY = (a, d) => Mathf.Lerp(947f, 988f, AsaImg.Smooth(-0.3f, 0.9f, a)) + 4f * Mathf.Sin(a * 9f);
            t.backMirror = true; // puts the back picture's plaid on his right, under the cape (the front picture's side)
            // No profile ribbons here on purpose: in both profile pictures an arm hangs across the tunic's flank,
            // and projecting them paints a flat extra arm onto the torso. The flanks borrow from front/back instead.
            t.frontEmit = (x, y, r, g, b) =>
            {
                float ex = (x - 531f) / 44f, ey = (y - 676f) / 88f, q = ex * ex + ey * ey;
                return q > 1f ? 0f : AsaRig.Glow(r, g, b) * (1f - q * q);
            };
            t.backEmit = (x, y, r, g, b) =>
            {
                float ex = (x - 490f) / 30f, ey = (y - 395f) / 40f, q = ex * ex + ey * ey;
                return q > 1f ? 0f : AsaRig.Glow(r, g, b) * (1f - q * q);
            };
            return t;
        }

        /// <summary>The blue hood / cowl lying round the shoulders (a short wide shell over the top of the torso and arms).</summary>
        public static AsaTube Cowl()
        {
            var t = AsaTube.Upright("Cowl", new float[]
            {
                262, 456, 560, 58, -20,
                285, 398, 612, 92, -22,
                310, 362, 646, 110, -24,
                340, 338, 666, 120, -22,
                370, 318, 679, 122, -18,
                400, 303, 690, 120, -12,
                426, 296, 694, 116, -8,
            }, new float[]
            {
                255, 432, 545,
                275, 372, 590,
                295, 337, 625,
                318, 322, 642,
                338, 316, 650,
                355, 314, 652,
                372, 312, 654,
            });
            t.expo = 2.05f;
            t.capStart = 0.12f; t.capEnd = 0.12f; // a closed solid collar (the neck passes through the top)
            // in front the cowl dips only to the brooch at the centre and hangs lower over the shoulders, as in the picture
            t.hemY = (a, d) => Mathf.Lerp(428f, Mathf.Lerp(352f, 428f, AsaImg.Smooth(0.12f, 0.7f, Mathf.Abs(a))), AsaImg.Smooth(0f, 0.35f, d));
            t.backMirror = true;
            t.sideL = AsaRibbon.Edges(262, 472, 600, 285, 452, 650, 310, 441, 685, 340, 430, 693, 370, 423, 694, 400, 417, 690, 426, 412, 688);
            t.sideR = AsaRibbon.Edges(262, 400, 520, 285, 360, 525, 310, 332, 548, 340, 322, 565, 370, 321, 572, 400, 322, 571, 426, 319, 578);
            return t;
        }

        private static readonly float[] LegDepth =
        {
            // halfDepth, depthCentre per leg key (boot foot reaches forward: measured on the side pictures)
            50, 0,  54, 0,  58, 2,  62, 2,  66, 2,  56, 0,  56, 0,  50, 0,  50, 2,  58, 10,  84, 30,  112, 48,  118, 52,  112, 52,
        };

        private static float[] LegRows(float[] ylr)
        {
            int n = ylr.Length / 3;
            var f = new float[n * 5];
            for (int i = 0; i < n; i++)
            {
                f[i * 5] = ylr[i * 3]; f[i * 5 + 1] = ylr[i * 3 + 1]; f[i * 5 + 2] = ylr[i * 3 + 2];
                f[i * 5 + 3] = LegDepth[i * 2]; f[i * 5 + 4] = LegDepth[i * 2 + 1];
            }
            return f;
        }

        private static AsaRibbon LegSideL()
        {
            return AsaRibbon.Edges(
                900, 420, 600, 990, 418, 602, 1060, 414, 615, 1120, 416, 628, 1165, 425, 630, 1195, 480, 612, 1235, 482, 612,
                1295, 486, 606, 1350, 480, 600, 1400, 452, 605, 1435, 380, 610, 1460, 360, 612, 1480, 358, 612, 1490, 362, 608);
        }

        private static AsaRibbon LegSideR()
        {
            return AsaRibbon.Edges(
                900, 350, 560, 990, 345, 562, 1060, 342, 568, 1120, 345, 565, 1165, 352, 525, 1200, 350, 512, 1245, 352, 505,
                1300, 362, 496, 1360, 366, 494, 1410, 356, 520, 1445, 358, 585, 1475, 362, 606, 1495, 365, 610, 1508, 368, 606);
        }

        /// <summary>His right leg (picture-left in the front view): cream trousers into the tall buckled boot.</summary>
        public static AsaTube LegR()
        {
            var t = AsaTube.Upright("LegR", LegRows(new float[]
            {
                880, 400, 492,   985, 394, 492,   1060, 380, 490,  1120, 370, 486,  1165, 356, 491,  1200, 375, 483,  1240, 364, 474,
                1300, 373, 460,  1360, 375, 459,  1410, 356, 452,  1445, 342, 455,  1475, 318, 459,  1500, 312, 457,  1512, 318, 452,
            }), new float[]
            {
                875, 500, 640,   940, 502, 640,   1000, 506, 634,  1040, 512, 652,  1075, 525, 640,  1105, 533, 640,  1135, 532, 650,
                1200, 544, 653,  1280, 558, 649,  1350, 558, 660,  1395, 562, 676,  1425, 560, 686,  1450, 558, 690,  1462, 562, 686,
            });
            t.capStart = 0.03f; t.capEnd = 0.045f; t.expo = 2.2f; // rounded toes and soles
            t.sideL = LegSideL(); t.sideR = LegSideR();
            return t;
        }

        /// <summary>His left leg (picture-right in the front view).</summary>
        public static AsaTube LegL()
        {
            var t = AsaTube.Upright("LegL", LegRows(new float[]
            {
                880, 522, 612,   985, 526, 648,   1060, 532, 654,  1120, 533, 664,  1165, 529, 664,  1200, 541, 652,  1240, 546, 658,
                1300, 560, 643,  1360, 565, 640,  1410, 566, 665,  1445, 561, 680,  1475, 560, 708,  1500, 560, 716,  1512, 566, 708,
            }), new float[]
            {
                875, 348, 478,   940, 345, 480,   1000, 340, 472,  1040, 334, 476,  1075, 340, 462,  1105, 330, 447,  1135, 323, 447,
                1200, 325, 436,  1280, 330, 418,  1350, 315, 414,  1395, 295, 412,  1425, 284, 414,  1450, 280, 414,  1462, 285, 410,
            });
            t.capStart = 0.03f; t.capEnd = 0.045f; t.expo = 2.2f; // rounded toes and soles
            t.sideL = LegSideL(); t.sideR = LegSideR();
            return t;
        }

        /// <summary>His left arm (picture-right): hangs at his side; short tunic sleeve, bare upper arm, leather bracer, open hand.</summary>
        public static AsaTube ArmL()
        {
            var t = AsaTube.Limb("ArmL", new float[]
            {
                // x, y, halfWidth, halfDepth, depthCentre
                652, 392, 36, 46, -4,
                667, 450, 45, 56, -4,
                675, 508, 44, 54, -2,
                673, 545, 28, 34, 0,
                682, 600, 27, 33, 2,
                694, 650, 40, 44, 6,
                697, 700, 38, 42, 10,
                700, 752, 32, 34, 14,
                701, 800, 36, 24, 18,
                697, 852, 33, 21, 20,
                692, 894, 15, 11, 20,
            }, new float[]
            {
                345, 330, 35,
                318, 410, 38,
                306, 520, 40,
                303, 565, 36,
                298, 598, 26,
                292, 640, 38,
                290, 690, 37,
                287, 735, 33,
                276, 785, 28,
                272, 830, 22,
                270, 852, 8,
            });
            t.capStart = 0.06f; t.capEnd = 0.07f; // rounded shoulder and fingertips
            t.sideL = AsaRibbon.Axis(
                560, 400, 45, 565, 450, 50, 562, 505, 48, 570, 545, 28, 575, 600, 28, 560, 650, 40,
                535, 700, 42, 515, 750, 38, 500, 800, 34, 495, 850, 30, 492, 880, 12);
            return t;
        }

        /// <summary>His right arm (picture-left): bent at the elbow, forearm reaching forward to grip the staff.</summary>
        public static AsaTube ArmR()
        {
            var t = AsaTube.Limb("ArmR", new float[]
            {
                356, 392, 38, 46, -4,
                332, 452, 50, 56, 0,
                318, 506, 44, 50, 10,
                302, 538, 38, 42, 32,   // elbow, rounded with two keys so the tube does not pinch
                274, 538, 36, 36, 64,
                241, 500, 30, 31, 97,
                213, 452, 38, 37, 122,
                206, 416, 27, 30, 124,
            }, new float[]
            {
                640, 330, 36,
                668, 420, 40,
                684, 505, 42,
                698, 552, 40,
                730, 556, 34,
                760, 548, 32,
                788, 540, 36,
                808, 535, 20,
            });
            t.capStart = 0.07f; t.capEnd = 0.1f;
            return t;
        }
    }

    /// <summary>
    /// The plaid cape: a thin two-faced sheet hanging from his shoulders down his back and out past his right
    /// side (where the front picture shows it). Its front face repeats the clean plaid visible beside the body
    /// in the front picture; its back face is the plaid from the back picture.
    /// </summary>
    internal sealed class AsaCape
    {
        public const float Y0 = 300f, Y1 = 1190f, XIn = 545f;
        private static readonly float[] OutY = { 300, 360, 420, 480, 560, 700, 900, 960, 1000, 1050, 1190 };
        private static readonly float[] OutX = { 420, 360, 330, 315, 302, 275, 225, 205, 190, 170, 168 };
        private static readonly float[] SpY = { 300, 400, 560, 700, 985, 1190 };
        private static readonly float[] SpZ = { -95, -128, -130, -142, -168, -180 };
        private readonly AsaRibbon sash = AsaRibbon.Axis(
            400, 270, 62, 398, 400, 55, 408, 500, 58, 400, 600, 66, 395, 700, 72, 385, 800, 80, 365, 900, 72, 345, 990, 68);

        private static void Lat(float u, out float a, out float d)
        {
            // front face over u in [0, .5] (outer edge to inner edge), back face over [.5, 1]
            float e;
            if (u < 0.5f) { a = 4f * u - 1f; e = 1f; } else { a = 3f - 4f * u; e = -1f; }
            float a2 = a * a, a4 = a2 * a2;
            d = e * Mathf.Sqrt(Mathf.Max(0f, 1f - a4)); // rounded (rolled) side edges
        }

        private static float Mid(float s, float y)
        {
            float wing = Mathf.Lerp(-64f, -22f, AsaImg.Smooth(540f, 680f, y));
            float z = Mathf.Lerp(wing, AsaRig.Curve(SpY, SpZ, y), AsaImg.Smooth(0f, 0.75f, s));
            // hanging folds: two wavelengths, deepening toward the hem
            float fold = AsaImg.Smooth(360f, 760f, y);
            return z + (12f * Mathf.Sin(s * 15f + y * 0.006f) + 3f * Mathf.Sin(s * 31f + 1.7f - y * 0.004f)) * fold; // soft broad folds
        }

        /// <summary>The hem: lower toward the inner edge, as in the front picture, with a scalloped ragged edge.</summary>
        private static float Hem(float a) { return Mathf.Min(1176f, 1062f + (a + 1f) * 115f); }

        /// <summary>Picture row of the sheet at (a, v): straight rows down to the hem, whose last stretch is scalloped (ragged edge).</summary>
        private static float RowY(float a, float v)
        {
            float scallop = 9f * Mathf.Sin(a * 17f) + 3f * Mathf.Sin(a * 37f + 1f); // broad rounded scallops
            return Mathf.Lerp(Y0, Hem(a), v) + scallop * AsaImg.Smooth(0.9f, 1f, v);
        }

        public Vector3 P(float u, float v)
        {
            Lat(u, out float a, out float d);
            float y = RowY(a, v);
            float xo = AsaRig.Curve(OutY, OutX, y);
            float xc = (xo + XIn) * 0.5f, h = (XIn - xo) * 0.5f;
            return new Vector3(xc + h * a, y, Mid((a + 1f) * 0.5f, y) + 11f * d);
        }

        public Vector3 Centre(float u, float v)
        {
            Lat(u, out float a, out float d);
            float y = RowY(a, v);
            float xo = AsaRig.Curve(OutY, OutX, y);
            float xc = (xo + XIn) * 0.5f, h = (XIn - xo) * 0.5f;
            return new Vector3(xc + h * a * 0.98f, y, Mid((a + 1f) * 0.5f, y));
        }

        public void Shade(float u, float v, Vector3 p, Vector3 n, ref AsaTexel o)
        {
            Lat(u, out float a, out float d);
            if (n.z > 0f)
            {
                // the clean plaid band beside the body in the front picture, mirror-repeated across the sheet
                float yy = p.y;
                if (yy < 566f) yy = 566f + (566f - yy) * 0.6f;
                if (yy > 1085f) yy = 1085f - (yy - 1085f) * 0.6f;
                const float xb = 372f;
                float xa = Mathf.Max(262f, AsaRig.Curve(OutY, OutX, yy) + 12f); // right of the staff and of the sheet's own edge
                float t = Mathf.PingPong((p.x - xa) / (xb - xa), 1f);
                AsaRig.Acc(ref o, AsaRig.Front, xa + t * (xb - xa), yy, n.z);
                if (o.w <= 0f) AsaRig.Acc(ref o, AsaRig.Front, xa + (1f - t) * (xb - xa), yy, n.z);
            }
            else if (n.z < 0f)
            {
                sash.Eval(v, out float cx, out float cy, out float ax, out float ay, out float h);
                float la = a * 0.9f * h;
                AsaRig.Acc(ref o, AsaRig.Back, cx + ax * la, cy + ay * la, -n.z);
            }
            if (o.w < 0.02f) AsaRig.Acc(ref o, AsaRig.Front, 315f, Mathf.Clamp(p.y, 580f, 1000f), 0.02f);
        }
    }
}
